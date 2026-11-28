using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public abstract class SelectDeviceCommand : ActionEditorCommand
{
    private const string DeviceControlName = "Device";

    private readonly AudioDeviceKind _kind;

    protected SelectDeviceCommand(AudioDeviceKind kind, string displayName, string description)
    {
        _kind = kind;
        DisplayName = displayName;
        Description = description;
        GroupName = ActionGroups.Audio;

        ActionEditor.AddControlEx(new ActionEditorListbox(DeviceControlName, "Select Device:"));
        ActionEditor.ListboxItemsRequested += OnListboxItemsRequested;
    }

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

    protected override bool RunCommand(ActionEditorActionParameters actionParameters) =>
        TryGetDeviceId(actionParameters, out var deviceId) && Host?.SwitchTo(_kind, deviceId) == true;

    protected override string GetCommandDisplayName(ActionEditorActionParameters actionParameters) =>
        TryGetDeviceId(actionParameters, out var deviceId) && Host?.GetDevice(_kind, deviceId) is { } device
            ? device.Name
            : base.GetCommandDisplayName(actionParameters);

    private static bool TryGetDeviceId(ActionEditorActionParameters actionParameters, out string deviceId) =>
        actionParameters.TryGetString(DeviceControlName, out deviceId) && !string.IsNullOrEmpty(deviceId);

    private void OnListboxItemsRequested(object? sender, ActionEditorListboxItemsRequestedEventArgs e)
    {
        if (!e.ControlName.Equals(DeviceControlName, StringComparison.OrdinalIgnoreCase) || Host is not { } host)
        {
            return;
        }

        foreach (var device in host.GetDevices(_kind))
        {
            e.AddItem(device.Id, device.Name, device.Name);
        }
    }

    private void OnAudioDevicesChanged(object? sender, EventArgs e) => ActionImageChanged();
}
