namespace AudioSwitcher.Core;

public interface IAudioLog
{
    void Info(string message);

    void Warning(string message);

    void Error(Exception exception, string message);
}
