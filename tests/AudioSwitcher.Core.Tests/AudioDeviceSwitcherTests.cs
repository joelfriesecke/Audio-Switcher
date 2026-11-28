using Microsoft.Extensions.Time.Testing;

namespace AudioSwitcher.Core.Tests;

public sealed class AudioDeviceSwitcherTests : IDisposable
{
    private const AudioDeviceKind Output = AudioDeviceKind.Output;
    private const AudioDeviceKind Input = AudioDeviceKind.Input;

    private readonly FakeAudioEndpoints _endpoints = new();
    private readonly RecordingAudioLog _log = new();
    private readonly FakeTimeProvider _time = new();
    private readonly AudioDeviceSwitcher _switcher;

    public AudioDeviceSwitcherTests()
    {
        _switcher = new AudioDeviceSwitcher(_endpoints, _log, _time);
    }

    public void Dispose() => _switcher.Dispose();

    [Fact]
    public void Lists_devices_alphabetically()
    {
        _endpoints.WithDevices(Output, "Speakers", "headphones", "Monitor");

        var names = _switcher.GetDevices(Output).Select(device => device.Name);

        Assert.Equal(["headphones", "Monitor", "Speakers"], names);
    }

    [Fact]
    public void Keeps_output_and_input_devices_apart()
    {
        _endpoints.WithDevices(Output, "Speakers").WithDevices(Input, "Microphone");

        Assert.Equal("Speakers", Assert.Single(_switcher.GetDevices(Output)).Name);
        Assert.Equal("Microphone", Assert.Single(_switcher.GetDevices(Input)).Name);
    }

    [Fact]
    public void Reports_the_current_default_device()
    {
        _endpoints.WithDevices(Output, "Speakers", "Headphones").WithDefault(Output, "Headphones");

        Assert.Equal("Headphones", _switcher.GetDefaultDevice(Output)?.Name);
    }

    [Fact]
    public void Reports_no_default_device_when_none_is_set()
    {
        _endpoints.WithDevices(Output, "Speakers");

        Assert.Null(_switcher.GetDefaultDevice(Output));
    }

    [Fact]
    public void Switches_to_a_listed_device()
    {
        _endpoints.WithDevices(Output, "Speakers", "Headphones").WithDefault(Output, "Speakers");
        var headphones = _switcher.GetDevices(Output).Single(device => device.Name == "Headphones");

        Assert.Equal(SwitchResult.Switched, _switcher.SwitchTo(Output, headphones.Id));

        Assert.Equal("Headphones", _endpoints.DefaultName(Output));
        Assert.Equal("Headphones", _switcher.GetDefaultDevice(Output)?.Name);
    }

    [Fact]
    public void Matches_device_ids_case_insensitively()
    {
        _endpoints.WithDevices(Output, "Speakers");

        Assert.Equal(SwitchResult.Switched, _switcher.SwitchTo(Output, "OUTPUT:SPEAKERS"));
    }

    [Fact]
    public void Refuses_to_switch_to_an_unknown_device()
    {
        _endpoints.WithDevices(Output, "Speakers").WithDefault(Output, "Speakers");

        Assert.Equal(SwitchResult.Failed, _switcher.SwitchTo(Output, "Output:Gone"));

        Assert.Equal("Speakers", _endpoints.DefaultName(Output));
        Assert.Single(_log.Warnings);
    }

    [Fact]
    public void Finds_a_device_that_appeared_after_the_last_read()
    {
        _endpoints.WithDevices(Output, "Speakers");
        _ = _switcher.GetDevices(Output);
        _endpoints.WithDevices(Output, "Headphones");

        Assert.Equal(SwitchResult.Switched, _switcher.SwitchTo(Output, "Output:Headphones"));
    }

    [Theory]
    [InlineData("A", 1, "B")]
    [InlineData("B", 1, "C")]
    [InlineData("C", 1, "A")]
    [InlineData("A", -1, "C")]
    [InlineData("C", -1, "B")]
    [InlineData("B", 5, "C")]
    [InlineData("B", -3, "A")]
    public void Steps_through_devices_one_at_a_time_and_wraps_around(string current, int direction, string expected)
    {
        _endpoints.WithDevices(Output, "C", "A", "B").WithDefault(Output, current);

        Assert.Equal(SwitchResult.Switched, _switcher.Step(Output, direction));

        Assert.Equal(expected, _endpoints.DefaultName(Output));
    }

    [Theory]
    [InlineData(1, "A")]
    [InlineData(-1, "C")]
    public void Steps_to_an_end_of_the_list_when_the_default_is_not_listed(int direction, string expected)
    {
        _endpoints.WithDevices(Output, "A", "B", "C").WithDefault(Output, "Unlisted");

        Assert.Equal(SwitchResult.Switched, _switcher.Step(Output, direction));

        Assert.Equal(expected, _endpoints.DefaultName(Output));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Does_not_step_when_the_default_is_the_only_device(int direction)
    {
        _endpoints.WithDevices(Output, "A").WithDefault(Output, "A");
        _endpoints.WriteFailure = new InvalidOperationException("The default must not be written again.");

        Assert.Equal(SwitchResult.Unchanged, _switcher.Step(Output, direction));

        Assert.Equal("A", _endpoints.DefaultName(Output));
        Assert.Empty(_log.Errors);
        Assert.Empty(_log.Infos);
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void Ignores_a_step_without_direction()
    {
        _endpoints.WithDevices(Output, "A", "B").WithDefault(Output, "A");

        Assert.Equal(SwitchResult.Unchanged, _switcher.Step(Output, 0));

        Assert.Equal("A", _endpoints.DefaultName(Output));
    }

    [Fact]
    public void Cannot_step_without_devices()
    {
        Assert.Equal(SwitchResult.Failed, _switcher.Step(Output, 1));
        Assert.Single(_log.Warnings);
    }

    [Fact]
    public void Reports_a_failed_switch_without_throwing()
    {
        _endpoints.WithDevices(Output, "A", "B").WithDefault(Output, "A");
        _endpoints.WriteFailure = new AudioEndpointException("denied");

        Assert.Equal(SwitchResult.Failed, _switcher.Step(Output, 1));

        Assert.Single(_log.Errors);
    }

    [Fact]
    public void Serves_repeated_reads_from_the_cache()
    {
        _endpoints.WithDevices(Output, "A");

        _ = _switcher.GetDevices(Output);
        _ = _switcher.GetDefaultDevice(Output);
        _ = _switcher.GetDevices(Output);

        Assert.Equal(1, _endpoints.ReadCount);
    }

    [Fact]
    public void Rereads_devices_after_an_external_change()
    {
        _endpoints.WithDevices(Output, "A", "B").WithDefault(Output, "A");
        _ = _switcher.GetDefaultDevice(Output);

        _endpoints.ChangeExternally(endpoints => endpoints.WithDefault(Output, "B"));

        Assert.Equal("B", _switcher.GetDefaultDevice(Output)?.Name);
    }

    [Fact]
    public void Coalesces_bursts_of_changes_into_one_notification()
    {
        var notifications = 0;
        _switcher.Changed += (_, _) => notifications++;

        _endpoints.ChangeExternally(_ => { });
        _endpoints.ChangeExternally(_ => { });
        _endpoints.ChangeExternally(_ => { });
        Assert.Equal(0, notifications);

        _time.Advance(AudioDeviceSwitcher.ChangeNotificationDelay);

        Assert.Equal(1, notifications);
    }

    [Fact]
    public void Notifies_after_its_own_switch()
    {
        var notifications = 0;
        _switcher.Changed += (_, _) => notifications++;
        _endpoints.WithDevices(Output, "A", "B").WithDefault(Output, "A");

        _ = _switcher.Step(Output, 1);
        _time.Advance(AudioDeviceSwitcher.ChangeNotificationDelay);

        Assert.Equal(1, notifications);
    }

    [Fact]
    public void Logs_a_persistent_read_failure_only_once()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");

        for (var attempt = 0; attempt < 10; attempt++)
        {
            Assert.Empty(_switcher.GetDevices(Output));
            _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        }

        Assert.Single(_log.Errors);
    }

    [Fact]
    public void Waits_before_retrying_a_failed_read()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _ = _switcher.GetDevices(Output);
        _endpoints.ReadFailure = null;
        _endpoints.WithDevices(Output, "A");

        Assert.Empty(_switcher.GetDevices(Output));

        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        Assert.Single(_switcher.GetDevices(Output));
        Assert.Single(_log.Infos);
    }

    [Fact]
    public void Contains_failures_of_change_handlers()
    {
        _switcher.Changed += (_, _) => throw new InvalidOperationException("handler bug");

        _endpoints.ChangeExternally(_ => { });
        _time.Advance(AudioDeviceSwitcher.ChangeNotificationDelay);

        Assert.Single(_log.Errors);
    }

    [Fact]
    public void Looks_up_a_listed_device_by_id_case_insensitively()
    {
        _endpoints.WithDevices(Output, "Speakers");

        Assert.Equal("Speakers", _switcher.GetDevice(Output, "output:speakers")?.Name);
        Assert.Null(_switcher.GetDevice(Output, "Output:Gone"));
    }

    [Fact]
    public void Logs_a_failure_once_per_device_kind_while_both_kinds_fail()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            _ = _switcher.GetDevices(Output);
            _ = _switcher.GetDevices(Input);
            _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        }

        Assert.Equal(2, _log.Errors.Count);
        Assert.Empty(_log.Infos);
    }

    [Fact]
    public void Reports_recovery_only_for_the_kind_that_recovered()
    {
        _endpoints.WithDevices(Output, "Speakers");
        _endpoints.ReadFailures[Input] = new AudioEndpointException("microphones unavailable");

        for (var attempt = 0; attempt < 3; attempt++)
        {
            _endpoints.ChangeExternally(_ => { });
            _ = _switcher.GetDevices(Output);
            _ = _switcher.GetDevices(Input);
        }

        Assert.Single(_log.Errors);
        Assert.Empty(_log.Infos);
    }

    [Fact]
    public void Measures_the_retry_delay_from_the_end_of_a_slow_failing_read()
    {
        _endpoints.ReadFailure = new AudioEndpointException("timed out");
        _endpoints.DuringRead = () => _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);

        _ = _switcher.GetDevices(Output);
        _ = _switcher.GetDevices(Output);

        Assert.Equal(1, _endpoints.ReadCount);
    }

    [Fact]
    public void Does_not_reread_on_switch_while_reads_are_failing()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _ = _switcher.GetDevices(Output);

        Assert.Equal(SwitchResult.Failed, _switcher.SwitchTo(Output, "Output:Speakers"));
        Assert.Equal(SwitchResult.Failed, _switcher.SwitchTo(Output, "Output:Speakers"));

        Assert.Equal(1, _endpoints.ReadCount);
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void Reports_when_devices_become_unreadable_and_readable_again()
    {
        var notifications = new List<bool>();
        _switcher.ReadStatusChanged += (_, e) => notifications.Add(e.CanReadDevices);
        _endpoints.WithDevices(Output, "Speakers").WithDefault(Output, "Speakers");
        _endpoints.ReadFailure = new AudioEndpointException("service down");

        _ = _switcher.GetDevices(Output);
        _ = _switcher.GetDevices(Output);
        _endpoints.ReadFailure = null;
        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        _ = _switcher.GetDevices(Output);

        Assert.Equal([false, true], notifications);
        Assert.True(_switcher.CanReadDevices);
    }

    [Fact]
    public void Retries_failed_reads_on_its_own_and_announces_the_recovery()
    {
        var notifications = new List<bool>();
        var changes = 0;
        _switcher.ReadStatusChanged += (_, e) => notifications.Add(e.CanReadDevices);
        _switcher.Changed += (_, _) => changes++;
        _endpoints.WithDevices(Output, "Speakers").WithDefault(Output, "Speakers");
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _ = _switcher.GetDevices(Output);

        _endpoints.ReadFailure = null;
        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        _time.Advance(AudioDeviceSwitcher.ChangeNotificationDelay);

        Assert.Equal([false, true], notifications);
        Assert.True(_switcher.CanReadDevices);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Keeps_retrying_while_reads_fail()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _ = _switcher.GetDevices(Output);

        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);
        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);

        Assert.Equal(3, _endpoints.ReadCount);
        Assert.False(_switcher.CanReadDevices);
        Assert.Single(_log.Errors);
    }

    [Fact]
    public void Stops_retrying_after_dispose()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _ = _switcher.GetDevices(Output);

        _switcher.Dispose();
        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);

        Assert.Equal(1, _endpoints.ReadCount);
    }

    [Fact]
    public void Stays_unreadable_until_every_kind_has_recovered()
    {
        var notifications = 0;
        _switcher.ReadStatusChanged += (_, _) => notifications++;
        _endpoints.ReadFailures[Output] = new AudioEndpointException("output down");
        _endpoints.ReadFailures[Input] = new AudioEndpointException("input down");

        _ = _switcher.GetDevices(Output);
        _ = _switcher.GetDevices(Input);
        _endpoints.ReadFailures.Remove(Output);
        _time.Advance(AudioDeviceSwitcher.RetryDelayAfterFailure);

        Assert.False(_switcher.CanReadDevices);
        Assert.Equal(1, notifications);
    }

    [Fact]
    public async Task Publishes_the_current_read_status_when_notifications_overlap()
    {
        var published = new List<bool>();
        var recovery = Task.CompletedTask;
        _endpoints.WithDevices(Output, "Speakers").WithDefault(Output, "Speakers");
        _endpoints.ReadFailure = new AudioEndpointException("service down");
        _switcher.ReadStatusChanged += (_, e) =>
        {
            published.Add(e.CanReadDevices);
            if (!e.CanReadDevices)
            {
                _endpoints.ReadFailure = null;
                _endpoints.ChangeExternally(_ => { });
                recovery = Task.Run(() => _switcher.GetDevices(Output));
                Thread.Sleep(50);
            }
        };

        _ = _switcher.GetDevices(Output);
        await recovery;

        Assert.Equal([false, true], published);
        Assert.True(_switcher.CanReadDevices);
    }

    [Fact]
    public void Does_not_blame_missing_devices_while_reads_are_failing()
    {
        _endpoints.ReadFailure = new AudioEndpointException("service down");

        Assert.Equal(SwitchResult.Failed, _switcher.Step(Output, 1));
        Assert.Equal(SwitchResult.Failed, _switcher.Step(Output, 1));

        Assert.Empty(_log.Warnings);
        Assert.Single(_log.Errors);
    }

    [Fact]
    public void Keeps_the_other_kind_cached_when_switching()
    {
        _endpoints.WithDevices(Output, "A", "B").WithDefault(Output, "A").WithDevices(Input, "Mic");
        _ = _switcher.GetDevices(Input);
        var readsBefore = _endpoints.ReadCount;

        _ = _switcher.Step(Output, 1);
        _ = _switcher.GetDevices(Input);

        Assert.Equal(readsBefore + 1, _endpoints.ReadCount);
    }

    [Fact]
    public void Rereads_devices_once_the_cache_is_too_old()
    {
        _endpoints.WithDevices(Output, "A");
        _ = _switcher.GetDevices(Output);

        _time.Advance(AudioDeviceSwitcher.MaximumSnapshotAge);
        _ = _switcher.GetDevices(Output);

        Assert.Equal(2, _endpoints.ReadCount);
    }

    [Fact]
    public void Does_not_notify_after_dispose()
    {
        var notifications = 0;
        _switcher.Changed += (_, _) => notifications++;
        _endpoints.ChangeExternally(_ => { });

        _switcher.Dispose();
        _time.Advance(AudioDeviceSwitcher.ChangeNotificationDelay);

        Assert.Equal(0, notifications);
    }

    [Fact]
    public void Releases_the_platform_endpoints_on_dispose()
    {
        _switcher.Dispose();

        Assert.True(_endpoints.IsDisposed);
    }
}
