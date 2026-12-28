using System.Globalization;

namespace Cordless.Infrastructure;

public sealed class FileLogger
{
    private const long DefaultMaxBytes = 512 * 1024;
    private readonly Lock _lock = new();
    private readonly string _logPath;
    private readonly long _maxBytes;

    public FileLogger(string logPath, long maxBytes = DefaultMaxBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logPath);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxBytes, 0);
        _logPath = logPath;
        _maxBytes = maxBytes;
    }

    public string LogPath => _logPath;

    public void Log(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var line = $"[{timestamp}] {message}{Environment.NewLine}";

        lock (_lock)
        {
            try
            {
                var directory = Path.GetDirectoryName(_logPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    _ = Directory.CreateDirectory(directory);
                }

                RotateIfNeeded();
                File.AppendAllText(_logPath, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Never crash the tray application due to a logging error.
            }
        }
    }

    private void RotateIfNeeded()
    {
        if (!File.Exists(_logPath))
        {
            return;
        }

        var length = new FileInfo(_logPath).Length;
        if (length < _maxBytes)
        {
            return;
        }

        var backupPath = $"{_logPath}.bak";
        File.Move(_logPath, backupPath, overwrite: true);
    }
}
