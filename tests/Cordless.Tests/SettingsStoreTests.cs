using Cordless.Configuration;
using Xunit;

namespace Cordless.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"CordlessTests_{Guid.NewGuid():N}");

    [Fact]
    public void Load_WhenMissing_ReturnsDefaults()
    {
        var store = new SettingsStore(Path.Combine(_tempDir, "settings.json"));
        var settings = store.Load();

        Assert.True(settings.Enabled);
        Assert.True(settings.SyncPlayback);
        Assert.True(settings.SyncRecording);
        Assert.Equal(AppSettings.DefaultDebounceMs, settings.DebounceMs);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAndClampsDebounce()
    {
        var store = new SettingsStore(Path.Combine(_tempDir, "settings.json"));
        store.Save(new AppSettings
        {
            Enabled = false,
            SyncPlayback = true,
            SyncRecording = false,
            DebounceMs = 99999,
        });

        var loaded = store.Load();
        Assert.False(loaded.Enabled);
        Assert.True(loaded.SyncPlayback);
        Assert.False(loaded.SyncRecording);
        Assert.Equal(AppSettings.MaxDebounceMs, loaded.DebounceMs);
    }

    [Fact]
    public void Load_WhenCorruptJson_BacksUpAndReturnsDefaults()
    {
        _ = Directory.CreateDirectory(_tempDir);
        var path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, "{ not valid json");

        var logs = new List<string>();
        var store = new SettingsStore(path);
        var loaded = store.Load(logs.Add);

        Assert.True(loaded.Enabled);
        Assert.True(File.Exists($"{path}.corrupt"));
        Assert.Single(logs);
    }

    [Fact]
    public void Normalized_ClampsLowDebounce()
    {
        var settings = new AppSettings { DebounceMs = 1 }.Normalized();
        Assert.Equal(AppSettings.MinDebounceMs, settings.DebounceMs);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
