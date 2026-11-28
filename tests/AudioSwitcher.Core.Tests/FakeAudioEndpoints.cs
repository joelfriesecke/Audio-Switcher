namespace AudioSwitcher.Core.Tests;

internal sealed class FakeAudioEndpoints : IAudioEndpoints
{
    private readonly Dictionary<AudioDeviceKind, List<AudioDevice>> _devices = new()
    {
        [AudioDeviceKind.Output] = [],
        [AudioDeviceKind.Input] = [],
    };

    private readonly Dictionary<AudioDeviceKind, string?> _defaults = new()
    {
        [AudioDeviceKind.Output] = null,
        [AudioDeviceKind.Input] = null,
    };

    public event EventHandler? Changed;

    public int ReadCount { get; private set; }

    public Exception? ReadFailure { get; set; }

    public Dictionary<AudioDeviceKind, Exception> ReadFailures { get; } = [];

    public Action? DuringRead { get; set; }

    public Exception? WriteFailure { get; set; }

    public bool IsDisposed { get; private set; }

    public FakeAudioEndpoints WithDevices(AudioDeviceKind kind, params string[] names)
    {
        _devices[kind].AddRange(names.Select(name => new AudioDevice($"{kind}:{name}", name)));
        return this;
    }

    public FakeAudioEndpoints WithDefault(AudioDeviceKind kind, string? name)
    {
        _defaults[kind] = name is null ? null : $"{kind}:{name}";
        return this;
    }

    public void ChangeExternally(Action<FakeAudioEndpoints> change)
    {
        change(this);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public string? DefaultName(AudioDeviceKind kind) =>
        _devices[kind].FirstOrDefault(device => device.Id == _defaults[kind])?.Name;

    public IReadOnlyList<AudioDevice> GetDevices(AudioDeviceKind kind)
    {
        ReadCount++;
        DuringRead?.Invoke();
        return FailureFor(kind) is { } failure ? throw failure : _devices[kind].ToArray();
    }

    public string? GetDefaultDeviceId(AudioDeviceKind kind) =>
        FailureFor(kind) is { } failure ? throw failure : _defaults[kind];

    public void SetDefaultDevice(AudioDeviceKind kind, string deviceId)
    {
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        _defaults[kind] = deviceId;
    }

    public void Dispose() => IsDisposed = true;

    private Exception? FailureFor(AudioDeviceKind kind) => ReadFailures.GetValueOrDefault(kind) ?? ReadFailure;
}
