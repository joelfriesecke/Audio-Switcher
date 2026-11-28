using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class SwitchAudioOutputCommand() : SelectDeviceCommand(AudioDeviceKind.Output, "Audio Output", "Switch audio output device");
