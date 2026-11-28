using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class AudioInputAdjustment() : DeviceDialAdjustment(AudioDeviceKind.Input, "Audio Input (Dial)", "Cycle audio input device with a dial");
