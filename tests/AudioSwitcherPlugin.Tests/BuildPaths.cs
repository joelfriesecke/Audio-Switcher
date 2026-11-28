using System.Reflection;

namespace AudioSwitcherPlugin.Tests;

internal static class BuildPaths
{
    public static string PluginPackageDirectory => Read(nameof(PluginPackageDirectory));

    public static string LogiPluginToolDirectory => Read(nameof(LogiPluginToolDirectory));

    private static string Read(string key) =>
        typeof(BuildPaths).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == key)
            .Value
        ?? throw new InvalidOperationException($"The build did not embed '{key}'.");
}
