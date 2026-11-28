using System.Reflection;

namespace AudioSwitcherPlugin.Tests;

internal sealed class LogiPluginLoader
{
    private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Lazy<LogiPluginLoader> Shared = new(() => new LogiPluginLoader(BuildPaths.LogiPluginToolDirectory));

    private readonly object _loader;
    private readonly MethodInfo _loadFromDirectory;

    private LogiPluginLoader(string toolDirectory)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var candidate = Path.Combine(toolDirectory, new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
        };

        var loaderType = Assembly.LoadFrom(Path.Combine(toolDirectory, "LoupedeckShared.dll"))
            .GetType("Loupedeck.Service.PluginAssemblyLoader", throwOnError: true)!;
        _loader = Activator.CreateInstance(loaderType, AnyInstance, binder: null, args: [null], culture: null)!;
        _loadFromDirectory = loaderType.GetMethods()
            .Single(method => method.Name == "TryLoadPluginFromDirectory" && method.GetParameters().Length == 5);
    }

    public static LogiPluginLoader Instance => Shared.Value;

    public LoadedPlugin LoadFromDirectory(string pluginDirectory)
    {
        object?[] arguments = [pluginDirectory, false, null, null, null];
        var succeeded = (bool)_loadFromDirectory.Invoke(_loader, arguments)!;
        var context = arguments[3];
        var plugin = context?.GetType().GetProperty("Plugin")?.GetValue(context);

        return new LoadedPlugin(
            succeeded,
            context?.GetType().GetProperty("Name")?.GetValue(context) as string,
            plugin?.GetType().FullName,
            (arguments[4] as Exception)?.ToString());
    }
}

internal sealed record LoadedPlugin(bool Succeeded, string? Name, string? PluginTypeName, string? Error);
