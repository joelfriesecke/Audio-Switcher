using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class SwitchAudioInputCommand() : SelectDeviceCommand(AudioDeviceKind.Input, "Audio Input", "Switch audio input device");
