using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

public sealed class AudioOutputAdjustment() : DeviceDialAdjustment(AudioDeviceKind.Output, "Audio Output (Dial)", "Cycle audio output device with a dial");
