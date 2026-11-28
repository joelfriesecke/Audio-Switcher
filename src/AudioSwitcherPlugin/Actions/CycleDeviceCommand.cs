using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public abstract class CycleDeviceCommand(AudioDeviceKind kind, string displayName, string description)
    : PluginDynamicCommand(displayName, description, ActionGroups.Audio)
{
    private AudioSwitcherPlugin? Host => Plugin as AudioSwitcherPlugin;

    protected override bool OnLoad()
    {
        Host?.AudioDevicesChanged += OnAudioDevicesChanged;
        return true;
    }

    protected override bool OnUnload()
    {
        Host?.AudioDevicesChanged -= OnAudioDevicesChanged;
        return true;
    }

    protected override void RunCommand(string actionParameter)
    {
        if (Host?.Step(kind, 1) == true)
        {
            ActionImageChanged();
        }
    }

    protected override string GetCommandDisplayName(string actionParameter, PluginImageSize imageSize) =>
        Host?.GetDefaultDevice(kind)?.Name ?? base.GetCommandDisplayName(actionParameter, imageSize);

    private void OnAudioDevicesChanged(object? sender, EventArgs e) => ActionImageChanged();
}
