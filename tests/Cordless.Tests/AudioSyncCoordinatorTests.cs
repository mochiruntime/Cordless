using System.Runtime.InteropServices;
using Cordless.Audio;
using Cordless.Configuration;
using Cordless.Interop;
using Xunit;

namespace Cordless.Tests;

public sealed class AudioSyncCoordinatorTests
{
    [Fact]
    public async Task SyncNowAsync_WhenBothEnabled_MirrorsRenderAndCapture()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "render-new");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "render-old");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Console, "capture-new");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Communications, "capture-old");

        var logs = new List<string>();
        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = true, SyncPlayback = true, SyncRecording = true },
            logs.Add);

        await coordinator.SyncNowAsync();

        Assert.Equal("render-new", audio.GetDefaultEndpointId(EDataFlow.Render, ERole.Communications));
        Assert.Equal("capture-new", audio.GetDefaultEndpointId(EDataFlow.Capture, ERole.Communications));
        Assert.Equal(2, audio.SetCalls.Count);
        Assert.Equal(2, logs.Count);
    }

    [Fact]
    public async Task SyncNowAsync_WhenOnlyPlaybackEnabled_DoesNotTouchRecording()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "render-new");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "render-old");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Console, "capture-new");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Communications, "capture-old");

        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = true, SyncPlayback = true, SyncRecording = false },
            _ => { });

        await coordinator.SyncNowAsync();

        Assert.Equal("render-new", audio.GetDefaultEndpointId(EDataFlow.Render, ERole.Communications));
        Assert.Equal("capture-old", audio.GetDefaultEndpointId(EDataFlow.Capture, ERole.Communications));
        Assert.Single(audio.SetCalls);
    }

    [Fact]
    public async Task SyncNowAsync_WhenDisabled_DoesNotChangeAnything()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "render-new");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "render-old");

        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = false },
            _ => { });

        await coordinator.SyncNowAsync();

        Assert.Empty(audio.SetCalls);
        Assert.Equal("render-old", audio.GetDefaultEndpointId(EDataFlow.Render, ERole.Communications));
    }

    [Fact]
    public async Task SyncNowAsync_WhenAlreadySyncedIgnoringCase_IsNoOp()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "{DEVICE-ID-1}");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "{device-id-1}");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Console, null);

        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = true, SyncPlayback = true, SyncRecording = true },
            _ => { });

        await coordinator.SyncNowAsync();

        Assert.Empty(audio.SetCalls);
    }

    [Fact]
    public async Task OnDefaultDeviceChanged_IgnoresNonConsoleRoles()
    {
        using var audio = new FakeAudioDeviceService();
        var timeProvider = new ManualTimeProvider();
        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { DebounceMs = 100 },
            _ => { },
            timeProvider);

        coordinator.Start();
        await WaitForAsync(() => true);

        audio.RaiseChanged(EDataFlow.Render, ERole.Communications, "comm-device");
        audio.RaiseChanged(EDataFlow.Render, ERole.Multimedia, "media-device");
        timeProvider.Advance(TimeSpan.FromMilliseconds(500));
        await Task.Delay(50);

        Assert.Empty(audio.SetCalls);
    }

    [Fact]
    public async Task OnDefaultDeviceChanged_DebouncesRapidBurstToFinalDevice()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "initial");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "initial");

        var timeProvider = new ManualTimeProvider();
        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = true, SyncPlayback = true, SyncRecording = false, DebounceMs = 200 },
            _ => { },
            timeProvider);

        coordinator.Start();

        // Burst of 3 rapid switches within the debounce window.
        audio.RaiseChanged(EDataFlow.Render, ERole.Console, "dev-1");
        await Task.Delay(30);
        audio.RaiseChanged(EDataFlow.Render, ERole.Console, "dev-2");
        await Task.Delay(30);
        audio.RaiseChanged(EDataFlow.Render, ERole.Console, "dev-3");
        await Task.Delay(30);

        // Before debounce window expires, no write should have happened.
        Assert.Empty(audio.SetCalls);

        timeProvider.Advance(TimeSpan.FromMilliseconds(200));

        await WaitForAsync(() => audio.SetCalls.Count == 1);
        Assert.Single(audio.SetCalls);
        Assert.Equal(("dev-3", ERole.Communications), audio.SetCalls[0]);
    }

    [Fact]
    public async Task SyncNowAsync_WhenSetThrowsComException_LogsAndContinues()
    {
        using var audio = new FakeAudioDeviceService();
        audio.SetEndpoint(EDataFlow.Render, ERole.Console, "render-new");
        audio.SetEndpoint(EDataFlow.Render, ERole.Communications, "render-old");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Console, "capture-new");
        audio.SetEndpoint(EDataFlow.Capture, ERole.Communications, "capture-old");
        audio.FailOnceForDeviceId = "render-new";

        var logs = new List<string>();
        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { Enabled = true, SyncPlayback = true, SyncRecording = true },
            logs.Add);

        await coordinator.SyncNowAsync();

        Assert.Equal("capture-new", audio.GetDefaultEndpointId(EDataFlow.Capture, ERole.Communications));
        Assert.Contains(logs, l => l.Contains("COM error", StringComparison.Ordinal));

        // Second sync recovers cleanly.
        await coordinator.SyncNowAsync();
        Assert.Equal("render-new", audio.GetDefaultEndpointId(EDataFlow.Render, ERole.Communications));
    }

    [Fact]
    public async Task OnDefaultDeviceChanged_NullDeviceId_DoesNotThrowOrSet()
    {
        using var audio = new FakeAudioDeviceService();
        var timeProvider = new ManualTimeProvider();
        await using var coordinator = new AudioSyncCoordinator(
            audio,
            new AppSettings { DebounceMs = 50 },
            _ => { },
            timeProvider);

        coordinator.Start();
        audio.RaiseChanged(EDataFlow.Render, ERole.Console, null);
        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        await Task.Delay(50);

        Assert.Empty(audio.SetCalls);
    }

    private static async Task WaitForAsync(Func<bool> predicate, int timeoutMs = 1000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!predicate())
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new TimeoutException("Condition was not met within timeout.");
            }

            await Task.Delay(10);
        }
    }

    private sealed class FakeAudioDeviceService : IAudioDeviceService
    {
        private readonly Dictionary<(EDataFlow, ERole), string?> _endpoints = [];
        private readonly Lock _lock = new();

        public event EventHandler<DefaultDeviceChangedEvent>? DefaultDeviceChanged;

        public List<(string DeviceId, ERole Role)> SetCalls { get; } = [];

        public string? FailOnceForDeviceId { get; set; }

        public void SetEndpoint(EDataFlow flow, ERole role, string? deviceId)
        {
            lock (_lock)
            {
                _endpoints[(flow, role)] = deviceId;
            }
        }

        public string? GetDefaultEndpointId(EDataFlow flow, ERole role)
        {
            lock (_lock)
            {
                return _endpoints.GetValueOrDefault((flow, role));
            }
        }

        public string? GetDeviceFriendlyName(string deviceId) => $"Friendly({deviceId})";

        public void SetDefaultEndpoint(string deviceId, ERole role)
        {
            lock (_lock)
            {
                if (FailOnceForDeviceId == deviceId)
                {
                    FailOnceForDeviceId = null;
                    Marshal.ThrowExceptionForHR(unchecked((int)0x88890004));
                }

                SetCalls.Add((deviceId, role));
                var flow = deviceId.StartsWith("capture", StringComparison.OrdinalIgnoreCase)
                    ? EDataFlow.Capture
                    : EDataFlow.Render;
                _endpoints[(flow, role)] = deviceId;
            }
        }

        public void RaiseChanged(EDataFlow flow, ERole role, string? deviceId)
        {
            DefaultDeviceChanged?.Invoke(this, new DefaultDeviceChangedEvent(flow, role, deviceId));
        }

        public void Dispose()
        {
        }
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly Lock _lock = new();
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            lock (_lock)
            {
                return _now;
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            lock (_lock)
            {
                _timers.Add(timer);
            }

            return timer;
        }

        public void Advance(TimeSpan delta)
        {
            List<ManualTimer> toFire = [];
            lock (_lock)
            {
                _now += delta;
                foreach (var timer in _timers)
                {
                    if (timer.DueTime.HasValue && timer.DueTime.Value <= _now)
                    {
                        timer.DueTime = null;
                        toFire.Add(timer);
                    }
                }
            }

            foreach (var timer in toFire)
            {
                timer.Fire();
            }
        }

        private void Remove(ManualTimer timer)
        {
            lock (_lock)
            {
                _ = _timers.Remove(timer);
            }
        }

        private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
        {
            public DateTimeOffset? DueTime { get; set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                DueTime = dueTime == Timeout.InfiniteTimeSpan ? null : owner.GetUtcNow() + dueTime;
                return true;
            }

            public void Fire() => callback(state);

            public void Dispose() => owner.Remove(this);

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
