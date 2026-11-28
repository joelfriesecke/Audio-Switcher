namespace AudioSwitcher.Core;

internal interface IAudioEndpoints : IDisposable
{
    event EventHandler? Changed;

    IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind);

    string? GetDefaultDeviceId(AudioDeviceKind kind);

    void SetDefaultDevice(AudioDeviceKind kind, string deviceId);
}
