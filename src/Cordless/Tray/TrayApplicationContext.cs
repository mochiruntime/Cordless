using System.Diagnostics;
using System.Runtime.InteropServices;
using Cordless.Audio;
using Cordless.Configuration;
using Cordless.Infrastructure;
using Microsoft.Win32;

namespace Cordless.Tray;

internal sealed partial class TrayApplicationContext : ApplicationContext
{
    private readonly AudioSyncCoordinator _coordinator;
    private readonly SettingsStore _settingsStore;
    private readonly StartupRegistryManager _startupManager;
    private readonly FileLogger _logger;
    private readonly string _appDataDirectory;
    private readonly SynchronizationContext? _uiContext;

    private readonly NotifyIcon _notifyIcon;
    private readonly Font _menuFont;
    private readonly Icon _activeIcon;
    private readonly Icon _pausedIcon;
    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _syncPlaybackItem;
    private readonly ToolStripMenuItem _syncRecordingItem;
    private readonly ToolStripMenuItem _startupItem;
    private bool _exiting;

    public TrayApplicationContext(
        AudioSyncCoordinator coordinator,
        SettingsStore settingsStore,
        StartupRegistryManager startupManager,
        FileLogger logger,
        string appDataDirectory)
    {
        _coordinator = coordinator;
        _settingsStore = settingsStore;
        _startupManager = startupManager;
        _logger = logger;
        _appDataDirectory = appDataDirectory;
        _uiContext = SynchronizationContext.Current;

        var isLightTheme = ModernMenuTheme.IsSystemLightTheme();
        _activeIcon = CreateTrayIcon(paused: false, isLightTheme);
        _pausedIcon = CreateTrayIcon(paused: true, isLightTheme);
        _menuFont = ModernMenuTheme.CreateMenuFont();

        var settings = _coordinator.Settings;
        _enabledItem = new ToolStripMenuItem("Enabled", null, OnToggleEnabled)
        {
            Checked = settings.Enabled,
            Padding = new Padding(0, 4, 16, 4),
        };
        _syncPlaybackItem = new ToolStripMenuItem("Sync Playback", null, OnTogglePlayback)
        {
            Checked = settings.SyncPlayback,
            Padding = new Padding(0, 4, 16, 4),
        };
        _syncRecordingItem = new ToolStripMenuItem("Sync Recording", null, OnToggleRecording)
        {
            Checked = settings.SyncRecording,
            Padding = new Padding(0, 4, 16, 4),
        };
        _startupItem = new ToolStripMenuItem("Start with Windows", null, OnToggleStartup)
        {
            Checked = _startupManager.IsEnabled(),
            Padding = new Padding(0, 4, 16, 4),
        };

        var menu = new ContextMenuStrip
        {
            Font = _menuFont,
            Padding = new Padding(0, 6, 0, 6),
            ShowImageMargin = true,
            DropShadowEnabled = true,
            Renderer = new ModernMenuRenderer(isLightTheme),
        };
        menu.Opening += OnMenuOpening;
        _ = menu.Items.Add(_enabledItem);
        _ = menu.Items.Add(new ToolStripSeparator());
        _ = menu.Items.Add(_syncPlaybackItem);
        _ = menu.Items.Add(_syncRecordingItem);
        _ = menu.Items.Add(new ToolStripSeparator());
        _ = menu.Items.Add(new ToolStripMenuItem("Sync Now", null, OnSyncNow) { Padding = new Padding(0, 4, 16, 4) });
        _ = menu.Items.Add(_startupItem);
        _ = menu.Items.Add(new ToolStripMenuItem("Open Log Folder", null, OnOpenLogFolder) { Padding = new Padding(0, 4, 16, 4) });
        _ = menu.Items.Add(new ToolStripSeparator());
        _ = menu.Items.Add(new ToolStripMenuItem("Exit", null, OnExit) { Padding = new Padding(0, 4, 16, 4) });

        _notifyIcon = new NotifyIcon
        {
            Icon = settings.Enabled ? _activeIcon : _pausedIcon,
            Text = settings.Enabled ? "Cordless (Active)" : "Cordless (Paused)",
            ContextMenuStrip = menu,
            Visible = true,
        };

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _logger.Log("Cordless started.");
        _coordinator.Start();
    }

    private void OnToggleEnabled(object? sender, EventArgs e)
    {
        var updated = _coordinator.Settings with { Enabled = !_coordinator.Settings.Enabled };
        ApplySettings(updated);
        if (updated.Enabled)
        {
            _ = Task.Run(() => _coordinator.SyncNowAsync());
        }
    }

    private void OnTogglePlayback(object? sender, EventArgs e)
    {
        var updated = _coordinator.Settings with { SyncPlayback = !_coordinator.Settings.SyncPlayback };
        ApplySettings(updated);
        if (updated.Enabled && updated.SyncPlayback)
        {
            _ = Task.Run(() => _coordinator.SyncNowAsync());
        }
    }

    private void OnToggleRecording(object? sender, EventArgs e)
    {
        var updated = _coordinator.Settings with { SyncRecording = !_coordinator.Settings.SyncRecording };
        ApplySettings(updated);
        if (updated.Enabled && updated.SyncRecording)
        {
            _ = Task.Run(() => _coordinator.SyncNowAsync());
        }
    }

    private void ApplySettings(AppSettings updated)
    {
        _coordinator.UpdateSettings(updated);
        try
        {
            _settingsStore.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Log($"Failed to save settings: {ex.Message}");
        }

        _enabledItem.Checked = updated.Enabled;
        _syncPlaybackItem.Checked = updated.SyncPlayback;
        _syncRecordingItem.Checked = updated.SyncRecording;
        _notifyIcon.Icon = updated.Enabled ? _activeIcon : _pausedIcon;
        _notifyIcon.Text = updated.Enabled ? "Cordless (Active)" : "Cordless (Paused)";
    }

    private void OnSyncNow(object? sender, EventArgs e)
    {
        _ = Task.Run(() => _coordinator.SyncNowAsync());
    }

    private void OnToggleStartup(object? sender, EventArgs e)
    {
        var targetState = !_startupItem.Checked;
        try
        {
            _startupManager.SetEnabled(targetState);
            _startupItem.Checked = targetState;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException)
        {
            _logger.Log($"Failed to update startup setting: {ex.Message}");
        }
    }

    private void OnOpenLogFolder(object? sender, EventArgs e)
    {
        try
        {
            _ = Directory.CreateDirectory(_appDataDirectory);
            _ = Process.Start(new ProcessStartInfo
            {
                FileName = _appDataDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _logger.Log($"Failed to open log folder: {ex.Message}");
        }
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            _logger.Log("System resumed; triggering audio sync.");
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                await _coordinator.SyncNowAsync().ConfigureAwait(false);
            });
        }
    }

    private void OnExit(object? sender, EventArgs e)
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _logger.Log("Cordless exiting.");
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _notifyIcon.Visible = false;

        if (_uiContext is not null)
        {
            _uiContext.Post(_ => ExitThread(), null);
        }
        else
        {
            ExitThread();
        }
    }

    private static void OnMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (sender is ContextMenuStrip menu)
        {
            var isLight = ModernMenuTheme.IsSystemLightTheme();
            menu.Renderer = new ModernMenuRenderer(isLight);
            ModernMenuTheme.ApplyRoundedCorners(menu.Handle);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _notifyIcon.Visible = false;
            _notifyIcon.ContextMenuStrip?.Dispose();
            _notifyIcon.Dispose();
            _activeIcon.Dispose();
            _pausedIcon.Dispose();
            _menuFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private static Icon CreateTrayIcon(bool paused, bool isLightTaskbar)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var bg = paused ? Color.FromArgb(107, 114, 128) : Color.FromArgb(88, 101, 242);
            var badgeBg = paused ? Color.FromArgb(75, 85, 99) : Color.FromArgb(16, 185, 129);
            var ringColor = isLightTaskbar ? Color.FromArgb(243, 244, 246) : Color.FromArgb(31, 31, 35);

            // Rounded square background.
            using (var bgPath = CreateRoundedRect(new Rectangle(2, 2, 28, 28), 8))
            using (var bgBrush = new SolidBrush(bg))
            {
                g.FillPath(bgBrush, bgPath);
            }

            // Speaker cone.
            PointF[] speaker =
            [
                new(7.5f, 13f),
                new(11f, 13f),
                new(16.5f, 8.5f),
                new(16.5f, 23.5f),
                new(11f, 19f),
                new(7.5f, 19f),
            ];
            using (var speakerBrush = new SolidBrush(Color.White))
            {
                g.FillPolygon(speakerBrush, speaker);
            }

            // Sound wave arc.
            using (var wavePen = new Pen(Color.White, 2.2f)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round,
            })
            {
                g.DrawArc(wavePen, 13f, 11.5f, 8f, 9f, -50, 100);
            }

            // Corner sync badge cutout ring + fill.
            using (var ringBrush = new SolidBrush(ringColor))
            {
                g.FillEllipse(ringBrush, 14.5f, 14.5f, 17f, 17f);
            }

            using (var badgeBrush = new SolidBrush(badgeBg))
            {
                g.FillEllipse(badgeBrush, 16.3f, 16.3f, 13.4f, 13.4f);
            }

            if (paused)
            {
                using var barBrush = new SolidBrush(Color.White);
                g.FillRectangle(barBrush, 20.4f, 20.1f, 2f, 6f);
                g.FillRectangle(barBrush, 23.8f, 20.1f, 2f, 6f);
            }
            else
            {
                using var syncPen = new Pen(Color.White, 1.8f)
                {
                    StartCap = System.Drawing.Drawing2D.LineCap.Round,
                    EndCap = System.Drawing.Drawing2D.LineCap.Round,
                };
                g.DrawArc(syncPen, 19.6f, 19.6f, 6.8f, 6.8f, 200, 135);
                g.DrawArc(syncPen, 19.6f, 19.6f, 6.8f, 6.8f, 20, 135);

                using var arrowBrush = new SolidBrush(Color.White);
                g.FillPolygon(arrowBrush, [new PointF(24.6f, 19.9f), new PointF(27.0f, 21.7f), new PointF(24.5f, 22.8f)]);
                g.FillPolygon(arrowBrush, [new PointF(21.4f, 26.1f), new PointF(19.0f, 24.3f), new PointF(21.5f, 23.2f)]);
            }
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            _ = DestroyIcon(hIcon);
        }
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr hIcon);
}
