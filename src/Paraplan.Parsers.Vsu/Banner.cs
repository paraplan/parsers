namespace Paraplan.Parsers.Vsu;

/// <summary>The logo and the version. Generated once with figlet (font "ANSI Shadow").</summary>
internal static class Banner
{
    public const string Logo = """
        ██╗   ██╗███████╗██╗   ██╗    ██████╗  █████╗ ██████╗ ███████╗███████╗██████╗
        ██║   ██║██╔════╝██║   ██║    ██╔══██╗██╔══██╗██╔══██╗██╔════╝██╔════╝██╔══██╗
        ██║   ██║███████╗██║   ██║    ██████╔╝███████║██████╔╝███████╗█████╗  ██████╔╝
        ╚██╗ ██╔╝╚════██║██║   ██║    ██╔═══╝ ██╔══██║██╔══██╗╚════██║██╔══╝  ██╔══██╗
         ╚████╔╝ ███████║╚██████╔╝    ██║     ██║  ██║██║  ██║███████║███████╗██║  ██║
          ╚═══╝  ╚══════╝ ╚═════╝     ╚═╝     ╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝╚═╝  ╚═╝
        """;

    public static string Version => ParserInfo.Version;
}
