# Paraplan parsers

Schedule parsers for Paraplan, written in C#. Each parser downloads the schedules of one institution,
parses them and merges them into one schedule per group, ready for the backend.

| Parser | Institution | Source | Project |
|---|---|---|---|
| VSU | [Vitebsk State University named after P. M. Masherov](https://www.vsu.by) (ВГУ) | Excel files on faculty pages | [`src/Paraplan.Parsers.Vsu`](src/Paraplan.Parsers.Vsu/README.md) |
| VSTU | [Vitebsk State Technological University](https://vstu.by) (ВГТУ) | JSON API of [schedule.vstu.by](https://schedule.vstu.by) | [`src/Paraplan.Parsers.Vstu`](src/Paraplan.Parsers.Vstu/README.md) |
| VSCE | [Vitebsk State College of Electrical Engineering](https://vgke.by) (ВГКЭ) | JSON export of the college's schedule system, with an API key | [`src/Paraplan.Parsers.Vsce`](src/Paraplan.Parsers.Vsce/README.md) |

Parsers are named after the English abbreviation of the institution: VSU (ВГУ), VSTU (ВГТУ), VSCE (ВГКЭ).
The same short name in lowercase is the parser's slug: `vsu` for folders, labels and artifacts.

## Layout

```
Directory.Build.props               settings every project shares: target framework, nullable, invariant globalization
src/Paraplan.Parsers.Cli/           the `paraplan` command: every parser behind one entry point, with a menu
src/Paraplan.Parsers.Common/        code more than one parser needs: HTTP with retries, the archive, text cleanup, shared enums
src/Paraplan.Parsers.Terminal/      how a run starts and looks: its command line, at a terminal, in GitHub Actions and in a plain log
src/Paraplan.Parsers.<Name>/        one library per parser, with its `paraplan <slug>` command and a README on its source and rules
tests/Directory.Build.props         settings and packages every test project shares: xUnit, Verify, fixtures
tests/Shared/                       helpers compiled into every test project, such as the Verify settings
tests/Paraplan.Parsers.Common.Tests/
tests/Paraplan.Parsers.Terminal.Tests/
tests/Paraplan.Parsers.<Name>.Tests/
raw/<slug>/                         downloaded files and the manifest of each parser; not committed
```

A project file keeps only what is its own: its packages, references and, for a parser, its `Version`.

## Running

```bash
dotnet test                                          # every parser's tests, against saved pages and files, no network
dotnet run --project src/Paraplan.Parsers.Cli        # a menu: pick a parser and its options
dotnet run --project src/Paraplan.Parsers.Cli -- vsu # crawl the site, fetch new files and parse everything
dotnet run --project src/Paraplan.Parsers.Cli -- vstu --offline --output parsed.json
dotnet run --project src/Paraplan.Parsers.Cli -- all --offline
```

Every parser runs through one command, `paraplan`: `paraplan <slug>` runs one parser, `paraplan all` runs them
one after another and ends with a line for each. Started with nothing at a terminal, it asks which parser to run and
with which options, then shows the command line it ran. Each parser's README describes its options and exit codes;
`paraplan <slug> --help` lists them too.

Each parser keeps its downloads in `raw/<slug>/` in the repository root, so a run fetches only what has changed.
Options and the exit code are described in each parser's README.

## Testing

Tests run against **fixtures**: frozen copies of real pages and files. They never touch the network.
**Snapshot tests** ([Verify](https://github.com/VerifyTests/Verify)) compare the *whole* parse result of every fixture
with an approved snapshot. Fixtures never change, so a snapshot changes only when the parser does — and the change
is visible as a diff in the pull request.

When a snapshot test fails, Verify writes a `*.received.txt` next to the `*.verified.txt` (and opens a diff tool
locally). If the new result is right, accept it by renaming `.received.txt` to `.verified.txt`:

```bash
find tests -name "*.received.txt" -exec sh -c 'mv "$1" "${1%.received.txt}.verified.txt"' _ {} \;
```

Review every changed snapshot before committing: an unexpected change in a fixture you did not touch is a regression.

## CI

- **CI** (`.github/workflows/ci.yml`) — builds and runs the tests of every parser on every push to `master`/`dev`
  and on pull requests; on failure, uploads the received snapshots as an artifact.
- **Source check** (`.github/workflows/source-check.yml`) — runs every parser against its live source daily and on demand,
  each in a job of its own, and uploads the parsed data as the `parsed-<slug>` artifact.
  A failed job means the source is unreachable, its layout has changed, or the parsed data is implausible.
  While a parser fails, one issue labeled `source-check:<slug>` stays open: the first failure opens it with the errors,
  later failures add comments, and the first successful run closes it. To try it, run the workflow by hand
  with **Fail on purpose, to try the issue reporting** checked. VSCE needs the repository secret `VSCE_API_KEY`;
  only its job gets it. `raw/<slug>/` is kept between runs in the Actions cache, so unchanged files are
  not downloaded again and a file that fails to download is read from the archive.
- **Dependabot** (`.github/dependabot.yml`) — twice a year (1 February and 1 August, between sessions), one pull request for the actions and one for the NuGet packages, majors included.

The SDK version comes from `global.json` (.NET 10, any feature band). Package versions are exact in every
`PackageReference`, with no ranges or wildcards, so a restore resolves the same packages everywhere.

## Adding a parser

1. Create `src/Paraplan.Parsers.<Name>` and `tests/Paraplan.Parsers.<Name>.Tests`, and add both to `Paraplan.Parsers.slnx`.
   The `Directory.Build.props` files supply the shared settings, so the test project needs only a reference to the parser.
2. Keep downloads in `raw/<slug>/` and write a README on the source and its rules.
3. Add the parser to the `parser` matrix in `.github/workflows/source-check.yml` and to the table above.

Code that another parser needs as well moves to `Paraplan.Parsers.Common` then, not in advance.
