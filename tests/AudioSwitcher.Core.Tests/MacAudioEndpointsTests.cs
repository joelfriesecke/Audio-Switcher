using System.Runtime.Versioning;
using AudioSwitcher.Core.MacOS;

namespace AudioSwitcher.Core.Tests;

[SupportedOSPlatform("macos")]
public sealed class MacAudioEndpointsTests
{
    [Theory]
    [InlineData(AudioDeviceKind.Output)]
    [InlineData(AudioDeviceKind.Input)]
    public void Lists_devices_with_unique_ids_and_names(AudioDeviceKind kind)
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Requires macOS CoreAudio.");
        using var endpoints = new MacAudioEndpoints();

        var devices = endpoints.GetDevices(kind);

        Assert.All(devices, device => Assert.False(string.IsNullOrWhiteSpace(device.Name)));
        Assert.Equal(devices.Count, devices.Select(device => device.Id).Distinct().Count());
    }

    [Theory]
    [InlineData(AudioDeviceKind.Output)]
    [InlineData(AudioDeviceKind.Input)]
    public void Reports_a_default_device_that_is_listed(AudioDeviceKind kind)
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Requires macOS CoreAudio.");
        using var endpoints = new MacAudioEndpoints();

        var defaultId = endpoints.GetDefaultDeviceId(kind);

        Assert.SkipWhen(defaultId is null, $"This Mac has no default {kind} device.");
        Assert.Contains(endpoints.GetDevices(kind), device => device.Id == defaultId);
    }

    [Theory]
    [InlineData(AudioDeviceKind.Output)]
    [InlineData(AudioDeviceKind.Input)]
    public void Reapplies_the_current_default_without_changing_it(AudioDeviceKind kind)
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Requires macOS CoreAudio.");
        using var endpoints = new MacAudioEndpoints();
        var defaultId = endpoints.GetDefaultDeviceId(kind);
        Assert.SkipWhen(defaultId is null, $"This Mac has no default {kind} device.");

        endpoints.SetDefaultDevice(kind, defaultId!);

        Assert.Equal(defaultId, endpoints.GetDefaultDeviceId(kind));
    }

    [Fact]
    public void Rejects_an_unknown_device()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Requires macOS CoreAudio.");
        using var endpoints = new MacAudioEndpoints();

        Assert.Throws<AudioEndpointException>(() => endpoints.SetDefaultDevice(AudioDeviceKind.Output, "missing-device-uid"));
    }
}
