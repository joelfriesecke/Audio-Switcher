using AudioSwitcher.Core.MacOS;
using AudioSwitcher.Core.Windows;

namespace AudioSwitcher.Core;

public sealed class AudioDeviceSwitcher : IDisposable
{
    internal static readonly TimeSpan ChangeNotificationDelay = TimeSpan.FromMilliseconds(150);
    internal static readonly TimeSpan RetryDelayAfterFailure = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan MaximumSnapshotAge = TimeSpan.FromSeconds(30);

    private readonly IAudioEndpoints _endpoints;
    private readonly IAudioLog _log;
    private readonly TimeProvider _timeProvider;
    private readonly ITimer _changeNotificationTimer;
    private readonly ITimer _retryTimer;
    private readonly Lock _snapshotLock = new();
    private readonly Lock _readStatusLock = new();
    private readonly Dictionary<AudioDeviceKind, DeviceSnapshot> _snapshots = [];
    private readonly Dictionary<AudioDeviceKind, string> _reportedFailures = [];
    private int _endpointGeneration;
    private bool _publishedCanReadDevices = true;
    private volatile bool _disposed;

    internal AudioDeviceSwitcher(IAudioEndpoints endpoints, IAudioLog log, TimeProvider timeProvider)
    {
        _endpoints = endpoints;
        _log = log;
        _timeProvider = timeProvider;
        _changeNotificationTimer = timeProvider.CreateTimer(
            _ => RaiseChanged(),
            state: null,
            dueTime: Timeout.InfiniteTimeSpan,
            period: Timeout.InfiniteTimeSpan);
        _retryTimer = timeProvider.CreateTimer(
            _ => RetryFailedReads(),
            state: null,
            dueTime: Timeout.InfiniteTimeSpan,
            period: Timeout.InfiniteTimeSpan);
        _endpoints.Changed += OnEndpointsChanged;
    }

    public event EventHandler? Changed;

    public event EventHandler<ReadStatusChangedEventArgs>? ReadStatusChanged;

    public bool CanReadDevices
    {
        get
        {
            lock (_snapshotLock)
            {
                return _reportedFailures.Count == 0;
            }
        }
    }

    public static AudioDeviceSwitcher CreateForCurrentPlatform(IAudioLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return new AudioDeviceSwitcher(CreatePlatformEndpoints(), log, TimeProvider.System);
    }

    public IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind) => GetSnapshot(kind).Devices;

    public AudioDevice? GetDefaultDevice(AudioDeviceKind kind) => GetSnapshot(kind).DefaultDevice;

    public AudioDevice? GetDevice(AudioDeviceKind kind, string deviceId) => GetSnapshot(kind).Find(deviceId);

    public SwitchResult SwitchTo(AudioDeviceKind kind, string deviceId)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceId);

        var snapshot = GetSnapshot(kind);
        if (!snapshot.IsReadFailure && snapshot.Find(deviceId) is null)
        {
            snapshot = ReloadSnapshot(kind);
        }

        if (snapshot.IsReadFailure)
        {
            return SwitchResult.Failed;
        }

        if (snapshot.Find(deviceId) is not { } target)
        {
            _log.Warning($"The {Describe(kind)} device '{deviceId}' is not available.");
            return SwitchResult.Failed;
        }

        return Apply(kind, target);
    }

    public SwitchResult Step(AudioDeviceKind kind, int direction)
    {
        if (direction == 0)
        {
            return SwitchResult.Unchanged;
        }

        var snapshot = GetSnapshot(kind);
        if (snapshot.IsReadFailure)
        {
            return SwitchResult.Failed;
        }

        if (snapshot.Devices.Count == 0)
        {
            _log.Warning($"There is no {Describe(kind)} device to switch to.");
            return SwitchResult.Failed;
        }

        var target = snapshot.Neighbour(Math.Sign(direction));
        return ReferenceEquals(target, snapshot.DefaultDevice) ? SwitchResult.Unchanged : Apply(kind, target);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _endpoints.Changed -= OnEndpointsChanged;
        _changeNotificationTimer.Dispose();
        _retryTimer.Dispose();
        _endpoints.Dispose();
    }

    private static IAudioEndpoints CreatePlatformEndpoints()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsAudioEndpoints();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacAudioEndpoints();
        }

        throw new PlatformNotSupportedException("Audio Switcher supports Windows and macOS only.");
    }

    private static string Describe(AudioDeviceKind kind) => kind == AudioDeviceKind.Output ? "output" : "input";

    private SwitchResult Apply(AudioDeviceKind kind, AudioDevice target)
    {
        try
        {
            _endpoints.SetDefaultDevice(kind, target.Id);
            _log.Info($"Switched the default {Describe(kind)} device to '{target.Name}'.");
            return SwitchResult.Switched;
        }
        catch (Exception exception)
        {
            _log.Error(exception, $"Could not switch the default {Describe(kind)} device to '{target.Name}'.");
            return SwitchResult.Failed;
        }
        finally
        {
            ForgetSnapshot(kind);
            ScheduleChangedNotification();
        }
    }

    private DeviceSnapshot GetSnapshot(AudioDeviceKind kind) => ReadSnapshot(kind, reuseValidSnapshot: true);

    private DeviceSnapshot ReloadSnapshot(AudioDeviceKind kind) => ReadSnapshot(kind, reuseValidSnapshot: false);

    private DeviceSnapshot ReadSnapshot(AudioDeviceKind kind, bool reuseValidSnapshot)
    {
        DeviceSnapshot snapshot;
        bool readStatusChanged;
        lock (_snapshotLock)
        {
            if (reuseValidSnapshot
                && _snapshots.TryGetValue(kind, out var cached)
                && cached.IsValid(Volatile.Read(ref _endpointGeneration), _timeProvider.GetUtcNow()))
            {
                return cached;
            }

            var couldReadDevices = _reportedFailures.Count == 0;
            snapshot = LoadSnapshot(kind);
            readStatusChanged = couldReadDevices != (_reportedFailures.Count == 0);
        }

        if (snapshot.IsReadFailure)
        {
            ScheduleRetry();
        }

        if (readStatusChanged)
        {
            PublishReadStatus();
        }

        return snapshot;
    }

    private void ForgetSnapshot(AudioDeviceKind kind)
    {
        lock (_snapshotLock)
        {
            _snapshots.Remove(kind);
        }
    }

    private DeviceSnapshot LoadSnapshot(AudioDeviceKind kind)
    {
        var generation = Volatile.Read(ref _endpointGeneration);
        DeviceSnapshot snapshot;
        try
        {
            var devices = _endpoints.GetDevices(kind)
                .OrderBy(device => device.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(device => device.Id, StringComparer.Ordinal)
                .ToArray();
            var defaultId = _endpoints.GetDefaultDeviceId(kind);
            var defaultDevice = defaultId is null ? null : DeviceSnapshot.Find(devices, defaultId);

            snapshot = DeviceSnapshot.Loaded(devices, defaultDevice, generation, _timeProvider.GetUtcNow() + MaximumSnapshotAge);
            ReportRecovery(kind);
        }
        catch (Exception exception)
        {
            snapshot = DeviceSnapshot.Failed(generation, _timeProvider.GetUtcNow() + RetryDelayAfterFailure);
            ReportFailure(kind, exception);
        }

        _snapshots[kind] = snapshot;
        return snapshot;
    }

    private void ReportFailure(AudioDeviceKind kind, Exception exception)
    {
        var signature = $"{exception.GetType().FullName}: {exception.Message}";
        if (_reportedFailures.TryGetValue(kind, out var reported) && reported == signature)
        {
            return;
        }

        _reportedFailures[kind] = signature;
        _log.Error(exception, $"Could not read the {Describe(kind)} devices.");
    }

    private void ReportRecovery(AudioDeviceKind kind)
    {
        if (_reportedFailures.Remove(kind))
        {
            _log.Info($"The {Describe(kind)} devices are readable again.");
        }
    }

    private void OnEndpointsChanged(object? sender, EventArgs e)
    {
        Interlocked.Increment(ref _endpointGeneration);
        ScheduleChangedNotification();
    }

    private void ScheduleRetry()
    {
        if (!_disposed)
        {
            _retryTimer.Change(RetryDelayAfterFailure, Timeout.InfiniteTimeSpan);
        }
    }

    private void RetryFailedReads()
    {
        AudioDeviceKind[] failedKinds;
        lock (_snapshotLock)
        {
            failedKinds = [.. _reportedFailures.Keys];
        }

        var anyRecovered = false;
        foreach (var kind in failedKinds)
        {
            if (_disposed)
            {
                return;
            }

            anyRecovered |= !ReloadSnapshot(kind).IsReadFailure;
        }

        if (anyRecovered)
        {
            ScheduleChangedNotification();
        }
    }

    private void ScheduleChangedNotification()
    {
        if (!_disposed)
        {
            _changeNotificationTimer.Change(ChangeNotificationDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void PublishReadStatus()
    {
        lock (_readStatusLock)
        {
            var canReadDevices = CanReadDevices;
            if (_disposed || canReadDevices == _publishedCanReadDevices)
            {
                return;
            }

            _publishedCanReadDevices = canReadDevices;
            try
            {
                ReadStatusChanged?.Invoke(this, new ReadStatusChangedEventArgs(canReadDevices));
            }
            catch (Exception exception)
            {
                _log.Error(exception, "A handler of the device read status notification failed.");
            }
        }
    }

    private void RaiseChanged()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            _log.Error(exception, "A handler of the audio device change notification failed.");
        }
    }

    private sealed class DeviceSnapshot
    {
        private DeviceSnapshot(
            IReadOnlyList<AudioDevice> devices,
            AudioDevice? defaultDevice,
            int generation,
            DateTimeOffset expiresAt,
            bool isReadFailure)
        {
            Devices = devices;
            DefaultDevice = defaultDevice;
            Generation = generation;
            ExpiresAt = expiresAt;
            IsReadFailure = isReadFailure;
        }

        public IReadOnlyList<AudioDevice> Devices { get; }

        public AudioDevice? DefaultDevice { get; }

        public bool IsReadFailure { get; }

        private int Generation { get; }

        private DateTimeOffset ExpiresAt { get; }

        public static DeviceSnapshot Loaded(
            IReadOnlyList<AudioDevice> devices,
            AudioDevice? defaultDevice,
            int generation,
            DateTimeOffset expiresAt) =>
            new(devices, defaultDevice, generation, expiresAt, isReadFailure: false);

        public static DeviceSnapshot Failed(int generation, DateTimeOffset retryAt) =>
            new([], defaultDevice: null, generation, retryAt, isReadFailure: true);

        public static AudioDevice? Find(IReadOnlyList<AudioDevice> devices, string deviceId)
        {
            foreach (var device in devices)
            {
                if (string.Equals(device.Id, deviceId, StringComparison.OrdinalIgnoreCase))
                {
                    return device;
                }
            }

            return null;
        }

        public bool IsValid(int currentGeneration, DateTimeOffset now) =>
            Generation == currentGeneration && now < ExpiresAt;

        public AudioDevice? Find(string deviceId) => Find(Devices, deviceId);

        public AudioDevice Neighbour(int step)
        {
            var count = Devices.Count;
            var currentIndex = DefaultDevice is null ? -1 : IndexOf(DefaultDevice);
            if (currentIndex < 0)
            {
                return Devices[step > 0 ? 0 : count - 1];
            }

            return Devices[(((currentIndex + step) % count) + count) % count];
        }

        private int IndexOf(AudioDevice device)
        {
            for (var index = 0; index < Devices.Count; index++)
            {
                if (ReferenceEquals(Devices[index], device))
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
