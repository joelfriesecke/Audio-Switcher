using System.Runtime.Versioning;

namespace AudioSwitcher.Core.Windows;

[SupportedOSPlatform("windows")]
internal sealed class EndpointNotificationClient(Action onEndpointsChanged) : IMMNotificationClient
{
    public int OnDeviceStateChanged(string deviceId, uint newState) => Notify();

    public int OnDeviceAdded(string deviceId) => Notify();

    public int OnDeviceRemoved(string deviceId) => Notify();

    public int OnDefaultDeviceChanged(EDataFlow dataFlow, ERole role, string? defaultDeviceId) => Notify();

    public int OnPropertyValueChanged(string deviceId, PropertyKey key) =>
        key == CoreAudioCom.DeviceFriendlyName ? Notify() : CoreAudioCom.SOk;

    private int Notify()
    {
        onEndpointsChanged();
        return CoreAudioCom.SOk;
    }
}
