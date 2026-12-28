using System.Runtime.InteropServices;
using Cordless.Interop;

namespace Cordless.Audio;

public sealed class WindowsAudioDeviceService : IAudioDeviceService, IMMNotificationClient
{
    private readonly IMMDeviceEnumerator? _notificationEnumerator;
    private bool _disposed;

    public event EventHandler<DefaultDeviceChangedEvent>? DefaultDeviceChanged;

    public WindowsAudioDeviceService()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        var hr = enumerator.RegisterEndpointNotificationCallback(this);
        if (hr != NativeMethods.S_OK)
        {
            Marshal.ReleaseComObject(enumerator);
            Marshal.ThrowExceptionForHR(hr);
        }

        _notificationEnumerator = enumerator;
    }

    public string? GetDefaultEndpointId(EDataFlow flow, ERole role)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            var hr = enumerator.GetDefaultAudioEndpoint(flow, role, out device);
            if (hr == NativeMethods.HResultElementNotFound || device is null)
            {
                return null;
            }

            if (hr != NativeMethods.S_OK)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            hr = device.GetId(out var id);
            if (hr != NativeMethods.S_OK)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            return string.IsNullOrWhiteSpace(id) ? null : id;
        }
        finally
        {
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    public string? GetDeviceFriendlyName(string deviceId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return null;
        }

        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IPropertyStore? store = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            var hr = enumerator.GetDevice(deviceId, out device);
            if (hr == NativeMethods.HResultElementNotFound || device is null)
            {
                return null;
            }

            if (hr != NativeMethods.S_OK)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            hr = device.OpenPropertyStore(StorageAccessMode.Read, out store);
            if (hr != NativeMethods.S_OK || store is null)
            {
                return null;
            }

            var key = PropertyKey.DeviceFriendlyName;
            hr = store.GetValue(ref key, out var value);
            using (value)
            {
                return hr == NativeMethods.S_OK ? value.GetStringValue() : null;
            }
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            ReleaseCom(store);
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    public void SetDefaultEndpoint(string deviceId, ERole role)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        IPolicyConfig? policyConfig = null;
        try
        {
            policyConfig = (IPolicyConfig)new PolicyConfigClientComObject();
            var hr = policyConfig.SetDefaultEndpoint(deviceId, role);
            if (hr != NativeMethods.S_OK)
            {
                Marshal.ThrowExceptionForHR(hr);
            }
        }
        finally
        {
            ReleaseCom(policyConfig);
        }
    }

    int IMMNotificationClient.OnDeviceStateChanged(string? pwstrDeviceId, DeviceState dwNewState) => NativeMethods.S_OK;

    int IMMNotificationClient.OnDeviceAdded(string? pwstrDeviceId) => NativeMethods.S_OK;

    int IMMNotificationClient.OnDeviceRemoved(string? pwstrDeviceId) => NativeMethods.S_OK;

    int IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? pwstrDefaultDeviceId)
    {
        if (!_disposed)
        {
            DefaultDeviceChanged?.Invoke(this, new DefaultDeviceChangedEvent(flow, role, pwstrDefaultDeviceId));
        }

        return NativeMethods.S_OK;
    }

    int IMMNotificationClient.OnPropertyValueChanged(string? pwstrDeviceId, PropertyKey key) => NativeMethods.S_OK;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_notificationEnumerator is not null)
        {
            try
            {
                _ = _notificationEnumerator.UnregisterEndpointNotificationCallback(this);
            }
            catch (COMException)
            {
                // Ignore shutdown errors if the audio service is stopping.
            }
            finally
            {
                ReleaseCom(_notificationEnumerator);
            }
        }
    }

    private static void ReleaseCom(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            _ = Marshal.ReleaseComObject(comObject);
        }
    }
}
