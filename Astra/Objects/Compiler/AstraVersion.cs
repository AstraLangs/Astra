using System.Reflection;

namespace Astra.Objects.Compiler;

public static class AstraVersion
{
    private static readonly Assembly Assembly = Assembly.GetExecutingAssembly();

    public static string Version => Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public static string Channel => Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(x => x.Key == "Channel")?.Value ?? "unknown";
}