using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace AudioSwitcher.Core.Windows;

[SupportedOSPlatform("windows")]
internal sealed class WindowsAudioEndpoints : IAudioEndpoints
{
    private static readonly ERole[] SwitchedRoles = [ERole.Console, ERole.Multimedia, ERole.Communications];

    private readonly ComThread _comThread = new("Audio Switcher COM");
    private readonly EndpointNotificationClient _notificationClient;
    private readonly IMMDeviceEnumerator _enumerator;
    private bool _disposed;

    public WindowsAudioEndpoints()
    {
        _notificationClient = new EndpointNotificationClient(() => Changed?.Invoke(this, EventArgs.Empty));
        try
        {
            _enumerator = _comThread.Invoke(CreateRegisteredEnumerator);
        }
        catch
        {
            _comThread.Dispose();
            throw;
        }
    }

    public event EventHandler? Changed;

    public IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind) =>
        _comThread.Invoke(() => EnumerateActiveEndpoints(ToDataFlow(kind))
            .Select(endpoint => new AudioDevice(endpoint.DeviceId, endpoint.Name))
            .ToArray());

    public string? GetDefaultDeviceId(AudioDeviceKind kind) =>
        _comThread.Invoke(() => ReadDefaultEndpoint(ToDataFlow(kind))?.DeviceId);

    public void SetDefaultDevice(AudioDeviceKind kind, string deviceId) =>
        _comThread.Invoke(() =>
        {
            var endpoint = EnumerateActiveEndpoints(ToDataFlow(kind))
                .FirstOrDefault(candidate => string.Equals(candidate.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                ?? throw new AudioEndpointException($"No active audio endpoint has the id '{deviceId}'.");

            SetDefaultEndpointForAllRoles(endpoint.EndpointId);
        });

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _comThread.Invoke(() =>
            {
                _ = _enumerator.UnregisterEndpointNotificationCallback(_notificationClient);
                CoreAudioCom.Release(_enumerator);
            });
        }
        catch (Exception)
        {
        }
        finally
        {
            _comThread.Dispose();
        }
    }

    private static EDataFlow ToDataFlow(AudioDeviceKind kind) =>
        kind == AudioDeviceKind.Output ? EDataFlow.Render : EDataFlow.Capture;

    private static void SetDefaultEndpointForAllRoles(string endpointId)
    {
        var policyConfig = CoreAudioCom.CreateComObject<IPolicyConfig>(CoreAudioCom.PolicyConfigClientClassId);
        try
        {
            foreach (var role in SwitchedRoles)
            {
                Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(endpointId, role));
            }
        }
        finally
        {
            CoreAudioCom.Release(policyConfig);
        }
    }

    private static Endpoint? ReadEndpoint(IMMDevice device)
    {
        Marshal.ThrowExceptionForHR(device.GetId(out var endpointId));
        var deviceId = EndpointDeviceId.FromEndpointId(endpointId);
        return deviceId is null ? null : new Endpoint(endpointId, deviceId, ReadFriendlyName(device) ?? endpointId);
    }

    private static string? ReadFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(CoreAudioCom.StgmRead, out var store) != CoreAudioCom.SOk)
        {
            return null;
        }

        try
        {
            var key = CoreAudioCom.DeviceFriendlyName;
            if (store.GetValue(ref key, out var value) != CoreAudioCom.SOk)
            {
                return null;
            }

            try
            {
                return value.AsString();
            }
            finally
            {
                _ = CoreAudioCom.PropVariantClear(ref value);
            }
        }
        finally
        {
            CoreAudioCom.Release(store);
        }
    }

    private IMMDeviceEnumerator CreateRegisteredEnumerator()
    {
        var enumerator = CoreAudioCom.CreateComObject<IMMDeviceEnumerator>(CoreAudioCom.MMDeviceEnumeratorClassId);
        Marshal.ThrowExceptionForHR(enumerator.RegisterEndpointNotificationCallback(_notificationClient));
        return enumerator;
    }

    private List<Endpoint> EnumerateActiveEndpoints(EDataFlow dataFlow)
    {
        Marshal.ThrowExceptionForHR(_enumerator.EnumAudioEndpoints(dataFlow, CoreAudioCom.DeviceStateActive, out var collection));
        try
        {
            Marshal.ThrowExceptionForHR(collection.GetCount(out var count));
            var endpoints = new List<Endpoint>((int)count);
            for (uint index = 0; index < count; index++)
            {
                Marshal.ThrowExceptionForHR(collection.Item(index, out var device));
                try
                {
                    if (ReadEndpoint(device) is { } endpoint)
                    {
                        endpoints.Add(endpoint);
                    }
                }
                finally
                {
                    CoreAudioCom.Release(device);
                }
            }

            return endpoints;
        }
        finally
        {
            CoreAudioCom.Release(collection);
        }
    }

    private Endpoint? ReadDefaultEndpoint(EDataFlow dataFlow)
    {
        var result = _enumerator.GetDefaultAudioEndpoint(dataFlow, ERole.Console, out var device);
        try
        {
            if (result == CoreAudioCom.ENotFound)
            {
                return null;
            }

            Marshal.ThrowExceptionForHR(result);
            return device is null
                ? throw new AudioEndpointException("Windows reported a default audio endpoint but returned none.")
                : ReadEndpoint(device);
        }
        finally
        {
            CoreAudioCom.Release(device);
        }
    }

    private sealed record Endpoint(string EndpointId, string DeviceId, string Name);
}
