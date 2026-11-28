namespace AudioSwitcherPlugin.Tests;

public sealed class LogiPluginLoaderTests
{
    [Fact]
    public void Logi_plugin_service_loader_accepts_the_built_plugin_package()
    {
        var plugin = LogiPluginLoader.Instance.LoadFromDirectory(BuildPaths.PluginPackageDirectory);

        Assert.True(plugin.Succeeded, plugin.Error);
        Assert.Equal("AudioSwitcher", plugin.Name);
        Assert.Equal("Loupedeck.AudioSwitcherPlugin.AudioSwitcherPlugin", plugin.PluginTypeName);
    }
}
