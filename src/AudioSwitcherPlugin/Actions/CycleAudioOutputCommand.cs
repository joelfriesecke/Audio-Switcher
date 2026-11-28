using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class CycleAudioOutputCommand() : CycleDeviceCommand(AudioDeviceKind.Output, "Cycle Audio Output", "Switch to the next audio output device");
