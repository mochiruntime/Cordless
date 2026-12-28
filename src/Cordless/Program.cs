using Cordless.Audio;
using Cordless.Configuration;
using Cordless.Infrastructure;
using Cordless.Tray;

namespace Cordless;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        ApplicationConfiguration.Initialize();

        using var singleInstance = new SingleInstanceGuard();
        if (!singleInstance.IsPrimaryInstance)
        {
            return;
        }

        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Cordless");

        var logger = new FileLogger(Path.Combine(appDataDir, "cordless.log"));
        Application.ThreadException += (_, e) =>
            logger.Log($"Unhandled UI exception: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            logger.Log($"Unhandled domain exception: {e.ExceptionObject}");

        var settingsStore = new SettingsStore(Path.Combine(appDataDir, "settings.json"));
        var settings = settingsStore.Load(logger.Log);
        var startupManager = new StartupRegistryManager();

        using var audioService = new WindowsAudioDeviceService();
        var coordinator = new AudioSyncCoordinator(audioService, settings, logger.Log);

        try
        {
            using var context = new TrayApplicationContext(
                coordinator,
                settingsStore,
                startupManager,
                logger,
                appDataDir);
            Application.Run(context);
        }
        finally
        {
            coordinator.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
