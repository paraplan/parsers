using System.Reflection;

namespace Paraplan.Parsers.Common;

/// <summary>What every parser needs to know about itself and where it runs.</summary>
public static class ParserInfo
{
    /// <summary>
    /// The version of the parser in <paramref name="assembly"/>, without the commit hash that the SDK appends after '+'.
    /// Not the entry assembly's: every parser runs inside the one <c>paraplan</c> command.
    /// </summary>
    public static string VersionOf(Assembly assembly) =>
        (assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    /// <summary>
    /// The directory with the .slnx file, so every way of running a parser shares one <c>raw/&lt;slug&gt;/</c>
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
