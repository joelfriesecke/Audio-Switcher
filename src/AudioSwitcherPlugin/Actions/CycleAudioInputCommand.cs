using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class CycleAudioInputCommand() : CycleDeviceCommand(AudioDeviceKind.Input, "Cycle Audio Input", "Switch to the next audio input device");
