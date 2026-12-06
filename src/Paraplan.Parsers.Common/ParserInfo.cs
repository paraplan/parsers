using System.Reflection;

namespace Paraplan.Parsers.Common;

/// <summary>What every parser needs to know about itself and where it runs.</summary>
public static class ParserInfo
{
    /// <summary>The running parser's version, without the commit hash that the SDK appends after '+'.</summary>
    public static string Version =>
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];

    /// <summary>
    /// The directory with the .slnx file, so Rider and <c>dotnet run</c> share one <c>raw/&lt;slug&gt;/</c>
    /// no matter where they start. The current directory when the parser runs outside the repository.
    /// </summary>
    public static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (dir.EnumerateFiles("*.slnx").Any())
                return dir.FullName;
        }

        return Environment.CurrentDirectory;
    }
}
