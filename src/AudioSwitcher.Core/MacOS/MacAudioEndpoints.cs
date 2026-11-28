using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace AudioSwitcher.Core.MacOS;

[SupportedOSPlatform("macos")]
internal sealed unsafe class MacAudioEndpoints : IAudioEndpoints
{
    private static readonly uint[] ObservedSystemProperties =
    [
        CoreAudioNative.HardwareDevices,
        CoreAudioNative.HardwareDefaultOutputDevice,
        CoreAudioNative.HardwareDefaultInputDevice,
        CoreAudioNative.HardwareDefaultSystemOutputDevice,
        CoreAudioNative.HardwareServiceRestarted,
    ];

    private readonly GCHandle _selfHandle;
    private bool _disposed;

    public MacAudioEndpoints()
    {
        _selfHandle = GCHandle.Alloc(this);
        foreach (var selector in ObservedSystemProperties)
        {
            AudioObject.ThrowIfFailed(
                CoreAudioNative.AudioObjectAddPropertyListener(
                    CoreAudioNative.SystemObject,
                    AudioObject.Address(selector),
                    &OnSystemPropertyChanged,
                    GCHandle.ToIntPtr(_selfHandle)),
                selector);
        }
    }

    public event EventHandler? Changed;

    public IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind)
    {
        var scope = ToScope(kind);
        var devices = new List<AudioDevice>();
        foreach (var objectId in AudioObject.ReadObjectIds(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDevices))
        {
            if (!CanBeDefault(objectId, scope))
            {
                continue;
            }

            if (AudioObject.ReadString(objectId, CoreAudioNative.DeviceUid) is { } uid)
            {
                devices.Add(new AudioDevice(uid, AudioObject.ReadString(objectId, CoreAudioNative.ObjectName) ?? uid));
            }
        }

        return devices;
    }

    public string? GetDefaultDeviceId(AudioDeviceKind kind)
    {
        var objectId = AudioObject.ReadObjectId(CoreAudioNative.SystemObject, DefaultDeviceSelector(kind));
        return objectId == CoreAudioNative.UnknownObject
            ? null
            : AudioObject.ReadString(objectId, CoreAudioNative.DeviceUid);
    }

    public void SetDefaultDevice(AudioDeviceKind kind, string deviceId)
    {
        var target = FindObjectId(deviceId, ToScope(kind))
            ?? throw new AudioEndpointException($"No {kind.ToString().ToLowerInvariant()} device has the UID '{deviceId}'.");

        if (kind == AudioDeviceKind.Output)
        {
            SetDefaultOutput(target);
        }
        else
        {
            AudioObject.WriteObjectId(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDefaultInputDevice, target);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var selector in ObservedSystemProperties)
        {
            _ = CoreAudioNative.AudioObjectRemovePropertyListener(
                CoreAudioNative.SystemObject,
                AudioObject.Address(selector),
                &OnSystemPropertyChanged,
                GCHandle.ToIntPtr(_selfHandle));
        }

        _selfHandle.Free();
    }

    [UnmanagedCallersOnly]
    private static int OnSystemPropertyChanged(uint objectId, uint addressCount, AudioObjectPropertyAddress* addresses, nint clientData)
    {
        try
        {
            if (GCHandle.FromIntPtr(clientData).Target is MacAudioEndpoints endpoints)
            {
                endpoints.Changed?.Invoke(endpoints, EventArgs.Empty);
            }
        }
        catch (Exception)
        {
        }

        return 0;
    }

    private static uint ToScope(AudioDeviceKind kind) =>
        kind == AudioDeviceKind.Output ? CoreAudioNative.ScopeOutput : CoreAudioNative.ScopeInput;

    private static uint DefaultDeviceSelector(AudioDeviceKind kind) =>
        kind == AudioDeviceKind.Output
            ? CoreAudioNative.HardwareDefaultOutputDevice
            : CoreAudioNative.HardwareDefaultInputDevice;

    private static bool CanBeDefault(uint objectId, uint scope) =>
        AudioObject.HasData(objectId, CoreAudioNative.DeviceStreams, scope)
        && AudioObject.ReadFlag(objectId, CoreAudioNative.DeviceCanBeDefaultDevice, scope);

    private static uint? FindObjectId(string deviceUid, uint scope)
    {
        foreach (var objectId in AudioObject.ReadObjectIds(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDevices))
        {
            if (CanBeDefault(objectId, scope)
                && string.Equals(AudioObject.ReadString(objectId, CoreAudioNative.DeviceUid), deviceUid, StringComparison.Ordinal))
            {
                return objectId;
            }
        }

        return null;
    }

    private static void SetDefaultOutput(uint target)
    {
        var previousOutput = AudioObject.ReadObjectId(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDefaultOutputDevice);
        var systemOutput = AudioObject.ReadObjectId(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDefaultSystemOutputDevice);

        AudioObject.WriteObjectId(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDefaultOutputDevice, target);

        var systemOutputFollowsDefault = systemOutput == previousOutput;
        if (systemOutputFollowsDefault
            && AudioObject.ReadFlag(target, CoreAudioNative.DeviceCanBeDefaultSystemDevice, CoreAudioNative.ScopeOutput))
        {
            _ = AudioObject.TryWriteObjectId(CoreAudioNative.SystemObject, CoreAudioNative.HardwareDefaultSystemOutputDevice, target);
        }
    }
}
