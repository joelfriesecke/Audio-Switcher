using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public class AudioSwitcherPlugin : Plugin
{
    private const string SupportUrl = "https://github.com/joelfriesecke/Audio-Switcher/issues";

    private AudioDeviceSwitcher? _audioDevices;
    private HapticFeedback? _hapticFeedback;

    public override bool UsesApplicationApiOnly => true;

    public override bool HasNoApplication => true;

    internal event EventHandler? AudioDevicesChanged;

    public override void Load()
    {
        _hapticFeedback = new HapticFeedback(PluginEvents, Log);
        _hapticFeedback.Register();

        try
        {
            _audioDevices = AudioDeviceSwitcher.CreateForCurrentPlatform(new PluginAudioLog(Log));
            _audioDevices.Changed += OnAudioDevicesChanged;
            _audioDevices.ReadStatusChanged += OnReadStatusChanged;
            OnPluginStatusChanged(Loupedeck.PluginStatus.Normal, null);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Audio Switcher could not access the audio system.");
            OnPluginStatusChanged(
                Loupedeck.PluginStatus.Error,
                $"Audio devices are unavailable: {exception.Message}",
                SupportUrl,
                "Report a problem");
        }

        AudioDevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public override void Unload()
    {
        if (_audioDevices is { } audioDevices)
        {
            audioDevices.Changed -= OnAudioDevicesChanged;
            audioDevices.ReadStatusChanged -= OnReadStatusChanged;
            audioDevices.Dispose();
            _audioDevices = null;
        }
    }

    internal IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind) => _audioDevices?.GetDevices(kind) ?? [];

    internal AudioDevice? GetDefaultDevice(AudioDeviceKind kind) => _audioDevices?.GetDefaultDevice(kind);

    internal AudioDevice? GetDevice(AudioDeviceKind kind, string deviceId) => _audioDevices?.GetDevice(kind, deviceId);

    internal bool SwitchTo(AudioDeviceKind kind, string deviceId) =>
        Report(kind, _audioDevices?.SwitchTo(kind, deviceId) ?? SwitchResult.Failed);

    internal bool Step(AudioDeviceKind kind, int direction) =>
        Report(kind, _audioDevices?.Step(kind, direction) ?? SwitchResult.Failed);

    private bool Report(AudioDeviceKind kind, SwitchResult result)
    {
        _hapticFeedback?.Report(kind, result);
        return result == SwitchResult.Switched;
    }

    private void OnReadStatusChanged(object? sender, ReadStatusChangedEventArgs e)
    {
        if (!e.CanReadDevices)
        {
            OnPluginStatusChanged(
                Loupedeck.PluginStatus.Warning,
                "Audio devices cannot be read at the moment. Audio Switcher keeps retrying.",
                SupportUrl,
                "Report a problem");
            return;
        }

        OnPluginStatusChanged(Loupedeck.PluginStatus.Normal, null);
    }

    private void OnAudioDevicesChanged(object? sender, EventArgs e) => AudioDevicesChanged?.Invoke(this, EventArgs.Empty);
}
