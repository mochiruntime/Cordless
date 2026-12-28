using Microsoft.Win32;

namespace Cordless.Infrastructure;

public sealed class StartupRegistryManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly string _valueName;

    public StartupRegistryManager(string valueName = "Cordless")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        _valueName = valueName;
    }

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        var value = key?.GetValue(_valueName) as string;
        return !string.IsNullOrWhiteSpace(value);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (enabled)
        {
            var exePath = Environment.ProcessPath
                ?? throw new InvalidOperationException("Unable to determine executable path.");
            key.SetValue(_valueName, QuoteExecutablePath(exePath), RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(_valueName, throwOnMissingValue: false);
        }
    }

    public static string QuoteExecutablePath(string exePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exePath);
        var trimmed = exePath.Trim().Trim('"');
        return $"\"{trimmed}\"";
    }
}
