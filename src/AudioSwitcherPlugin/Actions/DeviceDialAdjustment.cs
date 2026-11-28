using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public abstract class DeviceDialAdjustment(AudioDeviceKind kind, string displayName, string description)
    : PluginDynamicAdjustment(displayName, description, ActionGroups.Audio, hasReset: false)
{
    private const string NoDeviceLabel = "—";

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

    protected override void ApplyAdjustment(string actionParameter, int diff)
    {
        if (Host?.Step(kind, diff) == true)
        {
            AdjustmentValueChanged();
        }
    }

    protected override string GetAdjustmentValue(string actionParameter) =>
        Host?.GetDefaultDevice(kind)?.Name ?? NoDeviceLabel;

    private void OnAudioDevicesChanged(object? sender, EventArgs e) => AdjustmentValueChanged();
}
