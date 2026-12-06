using Paraplan.Parsers.Terminal;
using Spectre.Console;

namespace Paraplan.Parsers.Vsu;

/// <summary>How the VSU parser presents itself: its logo in the terminal's own blue.</summary>
internal static class VsuBrand
{
    /// <summary>Generated once with figlet (font "ANSI Shadow").</summary>
    private const string Logo = """
        ██╗   ██╗███████╗██╗   ██╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝██║   ██║    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗██║   ██║    ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║██║   ██║    ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║╚██████╔╝    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝ ╚═════╝     ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    public static readonly Brand Brand = new("vsu", "VSU", "Vitebsk State University", Logo, Color.Blue, ParserInfo.VersionOf(typeof(VsuBrand).Assembly));
}
