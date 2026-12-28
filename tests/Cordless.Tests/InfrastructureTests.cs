using Cordless.Infrastructure;
using Xunit;

namespace Cordless.Tests;

public sealed class InfrastructureTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"CordlessInfraTests_{Guid.NewGuid():N}");

    [Theory]
    [InlineData(@"C:\Program Files\Cordless\Cordless.exe", "\"C:\\Program Files\\Cordless\\Cordless.exe\"")]
    [InlineData("\"C:\\Cordless\\Cordless.exe\"", "\"C:\\Cordless\\Cordless.exe\"")]
    public void QuoteExecutablePath_QuotesSafelyWithoutDoubleQuoting(string input, string expected)
    {
        Assert.Equal(expected, StartupRegistryManager.QuoteExecutablePath(input));
    }

    [Fact]
    public async Task SingleInstanceGuard_RejectsSecondInstance()
    {
        var mutexName = $@"Local\Cordless.Test.{Guid.NewGuid():N}";
        using var first = new SingleInstanceGuard(mutexName);
        Assert.True(first.IsPrimaryInstance);

        var secondIsPrimary = await Task.Run(() =>
        {
            using var second = new SingleInstanceGuard(mutexName);
            return second.IsPrimaryInstance;
        });

        Assert.False(secondIsPrimary);
    }

    [Fact]
    public void FileLogger_WritesAndRotatesWhenMaxBytesExceeded()
    {
        var logPath = Path.Combine(_tempDir, "cordless.log");
        var logger = new FileLogger(logPath, maxBytes: 80);

        logger.Log("First message that is long enough to exceed the rotation threshold soon.");
        logger.Log("Second message that triggers rotation to backup file.");

        Assert.True(File.Exists(logPath));
        Assert.True(File.Exists($"{logPath}.bak"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
