using Cordless.Audio;
using Cordless.Interop;
using Xunit;

namespace Cordless.Tests;

public sealed class WindowsAudioDeviceServiceTests
{
    [Fact]
    public void LiveReadOnlyProbe_CanQueryDefaultsAndDisposeCleanly()
    {
        using var service = new WindowsAudioDeviceService();

        var renderConsole = service.GetDefaultEndpointId(EDataFlow.Render, ERole.Console);
        var renderComm = service.GetDefaultEndpointId(EDataFlow.Render, ERole.Communications);
        var captureConsole = service.GetDefaultEndpointId(EDataFlow.Capture, ERole.Console);

        if (renderConsole is not null)
        {
            var friendlyName = service.GetDeviceFriendlyName(renderConsole);
            Assert.False(string.IsNullOrWhiteSpace(friendlyName));
        }

        // Non-mutating smoke check: endpoints are either null (no device) or non-empty IDs.
        Assert.True(renderComm is null || !string.IsNullOrWhiteSpace(renderComm));
        Assert.True(captureConsole is null || !string.IsNullOrWhiteSpace(captureConsole));
    }
}
