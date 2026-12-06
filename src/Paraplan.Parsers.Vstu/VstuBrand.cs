using Paraplan.Parsers.Terminal;
using Spectre.Console;

namespace Paraplan.Parsers.Vstu;

/// <summary>How the VSTU parser presents itself: its logo in the terminal's own cyan.</summary>
internal static class VstuBrand
{
    /// <summary>Font "ANSI Shadow" of figlet, the same as the other parsers' logos.</summary>
    private const string Logo = """
        ██╗   ██╗███████╗████████╗██╗   ██╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝╚══██╔══╝██║   ██║    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗   ██║   ██║   ██║    ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║   ██║   ██║   ██║    ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║   ██║   ╚██████╔╝    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝   ╚═╝    ╚═════╝     ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    public static readonly Brand Brand =
        new("vstu", "VSTU", "Vitebsk State Technological University", Logo, Color.Aqua, ParserInfo.VersionOf(typeof(VstuBrand).Assembly));
}
