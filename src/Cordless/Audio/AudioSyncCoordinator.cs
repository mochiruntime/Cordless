using System.Runtime.InteropServices;
using System.Threading.Channels;
using Cordless.Configuration;
using Cordless.Interop;

namespace Cordless.Audio;

public sealed class AudioSyncCoordinator : IAsyncDisposable
{
    private readonly IAudioDeviceService _audioService;
    private readonly Action<string> _log;
    private readonly TimeProvider _timeProvider;
    private readonly Channel<DefaultDeviceChangedEvent> _eventChannel;
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly Lock _stateLock = new();
    private readonly Dictionary<EDataFlow, CancellationTokenSource> _pendingDebounces = [];
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    private AppSettings _settings;
    private Task? _readerTask;
    private bool _started;
    private bool _disposed;

    public AudioSyncCoordinator(
        IAudioDeviceService audioService,
        AppSettings initialSettings,
        Action<string> log,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(audioService);
        ArgumentNullException.ThrowIfNull(initialSettings);
        ArgumentNullException.ThrowIfNull(log);

        _audioService = audioService;
        _settings = initialSettings.Normalized();
        _log = log;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _eventChannel = Channel.CreateBounded<DefaultDeviceChangedEvent>(
            new BoundedChannelOptions(64)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest,
            });
    }

    public AppSettings Settings
    {
        get
        {
            lock (_stateLock)
            {
                return _settings;
            }
        }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_stateLock)
        {
            if (_started)
            {
                return;
            }

            _started = true;
        }

        _audioService.DefaultDeviceChanged += OnDefaultDeviceChanged;
        _readerTask = Task.Run(() => ProcessEventsAsync(_shutdownCts.Token));
        _ = Task.Run(() => SyncNowAsync(_shutdownCts.Token));
    }

    public void UpdateSettings(AppSettings newSettings)
    {
        ArgumentNullException.ThrowIfNull(newSettings);
        var normalized = newSettings.Normalized();
        lock (_stateLock)
        {
            _settings = normalized;
        }
    }

    public async Task SyncNowAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var snapshot = Settings;
        if (!snapshot.Enabled)
        {
            return;
        }

        if (snapshot.SyncPlayback)
        {
            await SyncFlowAsync(EDataFlow.Render, null, cancellationToken).ConfigureAwait(false);
        }

        if (snapshot.SyncRecording)
        {
            await SyncFlowAsync(EDataFlow.Capture, null, cancellationToken).ConfigureAwait(false);
        }
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEvent e)
    {
        if (_disposed)
        {
            return;
        }

        // Only mirror user-selected console default changes; ignore communications/multimedia echoes.
        if (e.Role != ERole.Console)
        {
            return;
        }

        if (e.Flow is not (EDataFlow.Render or EDataFlow.Capture))
        {
            return;
        }

        _ = _eventChannel.Writer.TryWrite(e);
    }

    private async Task ProcessEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var evt in _eventChannel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                ScheduleDebouncedSync(evt.Flow, evt.DeviceId);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private void ScheduleDebouncedSync(EDataFlow flow, string? deviceId)
    {
        var snapshot = Settings;
        if (!snapshot.Enabled || !IsFlowEnabled(flow, snapshot))
        {
            return;
        }

        CancellationTokenSource debounceCts;
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            if (_pendingDebounces.TryGetValue(flow, out var existing))
            {
                existing.Cancel();
                existing.Dispose();
            }

            debounceCts = CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token);
            _pendingDebounces[flow] = debounceCts;
        }

        var delay = TimeSpan.FromMilliseconds(snapshot.DebounceMs);
        _ = RunDebouncedSyncAsync(flow, deviceId, delay, debounceCts);
    }

    private async Task RunDebouncedSyncAsync(
        EDataFlow flow,
        string? deviceId,
        TimeSpan delay,
        CancellationTokenSource debounceCts)
    {
        try
        {
            await Task.Delay(delay, _timeProvider, debounceCts.Token).ConfigureAwait(false);
            await SyncFlowAsync(flow, deviceId, debounceCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Replaced by a newer event or shutting down.
        }
        finally
        {
            lock (_stateLock)
            {
                if (_pendingDebounces.TryGetValue(flow, out var current) && ReferenceEquals(current, debounceCts))
                {
                    _ = _pendingDebounces.Remove(flow);
                }
            }

            debounceCts.Dispose();
        }
    }

    private async Task SyncFlowAsync(EDataFlow flow, string? hintedDeviceId, CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var snapshot = Settings;
            if (!snapshot.Enabled || !IsFlowEnabled(flow, snapshot))
            {
                return;
            }

            var targetId = !string.IsNullOrWhiteSpace(hintedDeviceId)
                ? hintedDeviceId
                : _audioService.GetDefaultEndpointId(flow, ERole.Console);

            if (string.IsNullOrWhiteSpace(targetId))
            {
                return;
            }

            var currentCommId = _audioService.GetDefaultEndpointId(flow, ERole.Communications);
            if (string.Equals(targetId, currentCommId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _audioService.SetDefaultEndpoint(targetId, ERole.Communications);
            var friendlyName = _audioService.GetDeviceFriendlyName(targetId) ?? targetId;
            _log($"Synced {flow} Communications device to \"{friendlyName}\".");
        }
        catch (COMException ex)
        {
            _log($"COM error syncing {flow} (0x{ex.HResult:X8}): {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation.
        }
#pragma warning disable CA1031 // Keep tray app alive on transient device errors.
        catch (Exception ex)
        {
            _log($"Unexpected error syncing {flow}: {ex.Message}");
        }
#pragma warning restore CA1031
        finally
        {
            _ = _syncLock.Release();
        }
    }

    private static bool IsFlowEnabled(EDataFlow flow, AppSettings settings) => flow switch
    {
        EDataFlow.Render => settings.SyncPlayback,
        EDataFlow.Capture => settings.SyncRecording,
        _ => false,
    };

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _audioService.DefaultDeviceChanged -= OnDefaultDeviceChanged;
        _ = _eventChannel.Writer.TryComplete();
        await _shutdownCts.CancelAsync().ConfigureAwait(false);

        List<CancellationTokenSource> toCancel;
        lock (_stateLock)
        {
            toCancel = [.. _pendingDebounces.Values];
            _pendingDebounces.Clear();
        }

        foreach (var cts in toCancel)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (_readerTask is not null)
        {
            try
            {
                await _readerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected during shutdown.
            }
        }

        _shutdownCts.Dispose();
        _syncLock.Dispose();
    }
}
