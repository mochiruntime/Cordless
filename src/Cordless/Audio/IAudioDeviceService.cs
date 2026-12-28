using Cordless.Interop;

namespace Cordless.Audio;

public readonly record struct DefaultDeviceChangedEvent(
    EDataFlow Flow,
    ERole Role,
    string? DeviceId);

public interface IAudioDeviceService : IDisposable
{
    event EventHandler<DefaultDeviceChangedEvent>? DefaultDeviceChanged;

    string? GetDefaultEndpointId(EDataFlow flow, ERole role);

    string? GetDeviceFriendlyName(string deviceId);

    void SetDefaultEndpoint(string deviceId, ERole role);
}
