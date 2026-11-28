using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

internal sealed class HapticFeedback(PluginEventSender events, PluginLogFile log)
{
    public void Register()
    {
        foreach (var (name, displayName, description) in HapticEvents.All)
        {
            events.AddEvent(name, displayName, description);
        }
    }

    public void Report(AudioDeviceKind kind, SwitchResult result)
    {
        if (HapticEvents.For(kind, result) is not { } eventName)
        {
            return;
        }

        try
        {
            events.RaiseEvent(eventName);
        }
        catch (Exception exception)
        {
            log.Warning(exception, $"Could not raise the haptic event '{eventName}'.");
        }
    }
}
