using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

internal static class HapticEvents
{
    public const string OutputSwitched = "outputSwitched";
    public const string InputSwitched = "inputSwitched";
    public const string SwitchFailed = "switchFailed";

    public static IReadOnlyList<(string Name, string DisplayName, string Description)> All { get; } =
    [
        (OutputSwitched, "Audio output switched", "Played when an action sets the default output device"),
        (InputSwitched, "Audio input switched", "Played when an action sets the default input device"),
        (SwitchFailed, "Audio switch failed", "Played when an action could not switch the default device"),
    ];

    public static string? For(AudioDeviceKind kind, SwitchResult result) => result switch
    {
        SwitchResult.Switched => kind == AudioDeviceKind.Output ? OutputSwitched : InputSwitched,
        SwitchResult.Failed => SwitchFailed,
        _ => null,
    };
}
