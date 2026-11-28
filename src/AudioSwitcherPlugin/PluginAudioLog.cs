using AudioSwitcher.Core;

namespace Loupedeck.AudioSwitcherPlugin;

internal sealed class PluginAudioLog(PluginLogFile log) : IAudioLog
{
    public void Info(string message) => log.Info(message);

    public void Warning(string message) => log.Warning(message);

    public void Error(Exception exception, string message) => log.Error(exception, message);
}
