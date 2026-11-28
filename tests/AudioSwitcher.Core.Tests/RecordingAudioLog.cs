namespace AudioSwitcher.Core.Tests;

internal sealed class RecordingAudioLog : IAudioLog
{
    public List<string> Infos { get; } = [];

    public List<string> Warnings { get; } = [];

    public List<string> Errors { get; } = [];

    public void Info(string message) => Infos.Add(message);

    public void Warning(string message) => Warnings.Add(message);

    public void Error(Exception exception, string message) => Errors.Add(message);
}
