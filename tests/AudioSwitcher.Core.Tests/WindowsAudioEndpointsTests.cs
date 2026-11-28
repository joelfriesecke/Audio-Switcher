using System.Runtime.Versioning;
using AudioSwitcher.Core.Windows;

namespace AudioSwitcher.Core.Tests;

[SupportedOSPlatform("windows")]
public sealed class WindowsAudioEndpointsTests
{
    [Theory]
    [InlineData(AudioDeviceKind.Output)]
    [InlineData(AudioDeviceKind.Input)]
    public void Lists_devices_with_unique_ids_and_names(AudioDeviceKind kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Requires the Windows audio service.");
        using var endpoints = new WindowsAudioEndpoints();

        var devices = endpoints.GetDevices(kind);

        Assert.All(devices, device => Assert.False(string.IsNullOrWhiteSpace(device.Name)));
        Assert.Equal(devices.Count, devices.Select(device => device.Id).Distinct().Count());
    }

    [Theory]
    [InlineData(AudioDeviceKind.Output)]
    [InlineData(AudioDeviceKind.Input)]
    public void Reports_a_default_device_that_is_listed(AudioDeviceKind kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Requires the Windows audio service.");
        using var endpoints = new WindowsAudioEndpoints();

        var defaultId = endpoints.GetDefaultDeviceId(kind);

        Assert.SkipWhen(defaultId is null, $"This machine has no default {kind} device.");
        Assert.Contains(endpoints.GetDevices(kind), device => device.Id == defaultId);
    }

    [Fact]
    public void Rejects_an_unknown_device()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Requires the Windows audio service.");
        using var endpoints = new WindowsAudioEndpoints();

        Assert.Throws<AudioEndpointException>(() => endpoints.SetDefaultDevice(AudioDeviceKind.Output, Guid.NewGuid().ToString()));
    }
}
