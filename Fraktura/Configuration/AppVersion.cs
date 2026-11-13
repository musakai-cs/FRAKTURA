using System.Reflection;

namespace Fraktura.Configuration;

public static class AppVersion
{
    public static string Full { get; } = ResolveInformationalVersion();

    public static string Numeric { get; } = ResolveNumericVersion();

    private static string ResolveInformationalVersion()
    {
        var infoVersion = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(infoVersion))
            return "0.1.0-alpha.1";

        int plusIndex = infoVersion.IndexOf('+');
        return plusIndex > 0 ? infoVersion[..plusIndex] : infoVersion;
    }

    private static string ResolveNumericVersion()
    {
        var version = typeof(AppVersion).Assembly.GetName().Version;
        return version is not null
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "0.1.0";
    }
}