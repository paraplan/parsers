namespace Paraplan.Parsers.Terminal;

/// <summary>Where a run is shown, which decides how.</summary>
public enum OutputMode
{
    /// <summary>A terminal a person watches: the plan of the run, spinners, progress with speed and time left.</summary>
    Live,

    /// <summary>
    /// A GitHub Actions log: colors, but every line printed once; each stage a collapsible group, errors and
    /// warnings as annotations, and a summary on the run's page.
    /// </summary>
    GitHubActions,

    /// <summary>A pipe, a file or <c>NO_COLOR</c>: plain text and nothing else.</summary>
    Plain,
}

public static class OutputModes
{
    /// <param name="plain">The user asked for plain output.</param>
    public static OutputMode Detect(bool plain) =>
        plain ? OutputMode.Plain
        : Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" ? OutputMode.GitHubActions
        : NoColor || Console.IsOutputRedirected ? OutputMode.Plain
        : OutputMode.Live;

    /// <summary>The user turned colors off, see <see href="https://no-color.org"/>.</summary>
    public static bool NoColor => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));
}
