namespace Loupedeck.AudioSwitcherPlugin;

public sealed class AudioSwitcherApplication : ClientApplication
{
    public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;

    protected override string GetProcessName() => string.Empty;

    protected override string GetBundleName() => string.Empty;
}
