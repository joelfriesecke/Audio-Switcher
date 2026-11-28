namespace AudioSwitcher.Core;

public sealed class ReadStatusChangedEventArgs(bool canReadDevices) : EventArgs
{
    public bool CanReadDevices { get; } = canReadDevices;
}
