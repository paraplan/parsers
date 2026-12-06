using Paraplan.Parsers.Terminal;
using Spectre.Console;

namespace Paraplan.Parsers.Vsce;

/// <summary>How the VSCE parser presents itself: its logo in the terminal's own bright green.</summary>
/// <remarks>Bright, not standard green: that one marks success, «✓» and «+ new».</remarks>
internal static class VsceBrand
{
    /// <summary>Font "ANSI Shadow" of figlet, the same as the other parsers' logos.</summary>
    private const string Logo = """
        ██╗   ██╗███████╗ ██████╗███████╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝██╔════╝██╔════╝    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗██║     █████╗      ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║██║     ██╔══╝      ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║╚██████╗███████╗    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝ ╚═════╝╚══════╝    ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    public static readonly Brand Brand =
        new("vsce", "VSCE", "Vitebsk State College of Electrical Engineering", Logo, Color.Lime, ParserInfo.VersionOf(typeof(VsceBrand).Assembly));
}
