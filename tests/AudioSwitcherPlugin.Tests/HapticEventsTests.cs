using System.Text.RegularExpressions;
using AudioSwitcher.Core;
using Loupedeck.AudioSwitcherPlugin;

namespace AudioSwitcherPlugin.Tests;

public sealed partial class HapticEventsTests
{
    private static readonly string[] DocumentedWaveforms =
    [
        "sharp_state_change", "damp_state_change", "sharp_collision", "damp_collision", "subtle_collision",
        "happy_alert", "angry_alert", "completed", "square", "wave", "firework", "mad", "knock", "jingle", "ringing",
    ];

    [Theory]
    [InlineData(AudioDeviceKind.Output, SwitchResult.Switched, HapticEvents.OutputSwitched)]
    [InlineData(AudioDeviceKind.Input, SwitchResult.Switched, HapticEvents.InputSwitched)]
    [InlineData(AudioDeviceKind.Output, SwitchResult.Failed, HapticEvents.SwitchFailed)]
    [InlineData(AudioDeviceKind.Input, SwitchResult.Failed, HapticEvents.SwitchFailed)]
    [InlineData(AudioDeviceKind.Output, SwitchResult.Unchanged, null)]
    [InlineData(AudioDeviceKind.Input, SwitchResult.Unchanged, null)]
    public void Plays_an_event_only_for_a_switch_or_a_failure(AudioDeviceKind kind, SwitchResult result, string? expected) =>
        Assert.Equal(expected, HapticEvents.For(kind, result));

    [Fact]
    public void Event_source_file_declares_exactly_the_events_raised_in_code()
    {
        var yaml = ReadPackageFile("events", "DefaultEventSource.yaml");

        var declared = EventNamePattern().Matches(yaml).Select(match => match.Groups[1].Value);

        Assert.Equal(HapticEvents.All.Select(e => e.Name).Order(), declared.Order());
    }

    [Fact]
    public void Every_event_maps_to_a_documented_default_waveform()
    {
        var yaml = ReadPackageFile("events", "extra", "eventMapping.yaml");

        var defaults = EventMappingPattern().Matches(yaml)
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        Assert.Equal(HapticEvents.All.Select(e => e.Name).Order(), defaults.Keys.Order());
        Assert.All(defaults.Values, waveform => Assert.Contains(waveform, DocumentedWaveforms));
    }

    private static string ReadPackageFile(params string[] relativePath) =>
        File.ReadAllText(Path.Combine([BuildPaths.PluginPackageDirectory, .. relativePath]));

    [GeneratedRegex(@"^\s*-\s*name:\s*(\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex EventNamePattern();

    [GeneratedRegex(@"^\s+(\w+):\s*\r?\n\s+DEFAULT:\s*(\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex EventMappingPattern();
}
