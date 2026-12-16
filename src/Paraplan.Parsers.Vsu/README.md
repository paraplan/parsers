# VSU

Schedule parser for [Vitebsk State University named after P. M. Masherov](https://www.vsu.by) (VSU, ВГУ).
How to build, test and run parsers in general, and the CI that checks them, is in the [repository README](../../README.md).

## Source

Schedules are published as Excel files on faculty pages:
`https://www.vsu.by/universitet/fakultety/<slug>/raspisanie.html`.
The list of faculties is not hard-coded: it is read from
[`/studentam/raspisanie-zanyatij.html`](https://www.vsu.by/studentam/raspisanie-zanyatij.html),
which links to every faculty schedule page. Master's programmes are not on that list: their schedules live on
[a page of their own](https://www.vsu.by/magistrantam-i-aspirantam/magistrantam/raspisanie.html), laid out the same way.

## Stages

All requests go through `Http`, which retries transient failures (HTTP 5xx, 408, 429, network errors, timeouts)
up to three times with growing delays, so a single hiccup of the site does not fail a run.


1. **Discovery** — `Crawler` reads the faculty list, crawls faculty pages and the master's page, and collects links to `.xlsx`/`.xls` files,
   guessing the document kind by link text. The guess only skips calendars: the parser is chosen by the file
   itself. The form of study is *not* taken from the page either: faculties put
   part-time files into the full-time column and back.
2. **Fetch** — downloads the files into `raw/vsu/`, skipping unchanged ones:
   - requests carry `If-None-Match`, so an unchanged file costs a bodiless `304`;
   - files are stored once under their SHA-256 (`raw/vsu/objects/ab/ab12….xlsx`);
   - `raw/vsu/manifest.json` keeps each URL's ETag, its `Last-Modified` date (which of two files is newer) and the history
     of its content hashes.
3. **Parse** — one parser per layout, which `Layouts` tells by the file's content (a «Дата» / «Date» header or a title with
   a week), since link texts mislead: «Расписание сессии» may be a week of classes. Every faculty exports both
   layouts from the same system:
   - `TimetableSheet` — weekly class schedules: groups and lessons with time, type, teacher and room,
     including part-time and the English-language schedules of the Faculty for Foreign Citizens. The type is
     found by `LessonTypes` in any spelling («Лек», «лек», «lecture») and given as a language-neutral `LessonType`;
     other parentheses stay in the subject, «Иностранный язык (англ. яз.)». A class may be
     for a part of the group only, «Иностранный язык (ПЗ, нем)», or several parts may share one cell with «/»
     between them, «Иностранный язык (ПЗ, англ1 / фр)»: `ClassCell` splits such a cell into a class per part,
     each with its own teacher and room, and names the part as the lesson's `Audience` («нем», «подгр. 3»);
   - `AssessmentSheet` — credit, exam and coursework defense schedules: one cell per entry with
     subject, teachers, room, start time and an optional note; consultations before exams are marked.
     The Faculty for Foreign Citizens writes the same layout in English for its `_АНГЛ` groups
     («EXAMINATION SCHEDULE», «Philosophy (consultation)», «Golubev V.A.», «Academic building No. 1, room 208»).

   Each file names its faculty and form of study in the header, and each group has its own form of study,
   taken from its name (`26ДО1д` — full-time, `23ПИнж1з`, `26Пр1зс` — part-time), since headers are sometimes wrong.
   All text goes through `Text`: escaping left over in the source is removed, quotes become «», Latin look-alikes
   inside Cyrillic words are fixed, and people are written as «Фамилия И. О.».

4. **Merge** — files overlap, so the parser merges them before handing anything over (`Merger`):
   - **classes:** a day of a group is never assembled from two files. Of the files covering it, the one with the
     **narrower period** wins (a weekly change beats a monthly schedule), then the **newer version**. Identical files,
     like one export uploaded under several names, simply merge; two different files that cannot be told apart are
     flagged as `AMBIGUOUS`;
   - **foreign students** of a group may have a file of their own («ИнГр», «Ин. гражд.»): the group's classes with
     Russian as a foreign language in place of some. Such a group becomes a group of its own, «Юриспруденция_ВЭД (ИнГр)»,
     instead of competing with the group's schedule;
   - **groups named like their subgroups:** a file may call a group the way its subgroups begin — «25РФ1д_2» in a
     practice credit schedule, where the class schedule has «25РФ1д» with subgroups «25РФ1д_2_1», «25РФ1д_2_2».
     Such a name, of the same course and specialty, in a file that does not list the group itself, gets the group's name;
   - **sessions:** entries from all files are combined without duplicates. Class schedules list exams and credit tests
     too, and when the session is rescheduled the two disagree, so the **newer file** wins: a newer session schedule
     drops the class schedule's exams, credit tests and consultations of the same subject on other days. An entry at
     the same time as a class of the same group is the same event if the subject matches; otherwise the newer file stays;
   - **the past** is dropped by default: the output starts yesterday, a day of margin so that today is never cut off,
     whatever the time zone (`--include-past` keeps everything).

   Every choice is printed and written to the JSON as `decisions`: each says which `decision` it is
   (`dayChoice`, `rescheduled`, `clash`, …), carries its own fields and the same `text` as in the log.
   Choices the rules cannot make are flagged with `isAmbiguous` and printed in yellow.

## Running

```bash
dotnet test                                          # tests against saved pages and files, no network
dotnet run --project src/Paraplan.Parsers.Cli -- vsu # crawl the site, fetch new files and parse everything
```

The run is shown by `RunView` from [Paraplan.Parsers.Terminal](../Paraplan.Parsers.Terminal), the same way for
every parser; `VsuView` turns what `Pipeline` reports into its stages and details. `Pipeline` itself never writes to
the console. How it looks depends on where it runs:

- **At a terminal**: the logo, then each stage with a spinner, a progress bar, its speed and the time left, the stages
  still to come below. When a stage ends, one line with its result stays, followed by a table of files per page and
  the merge decisions grouped by what needs a look first. The run ends with a card: the result, where the time went
  and a link to the output.
- **In GitHub Actions**: every stage is a collapsible group in the log, ambiguous merges and errors are annotations
  on the run's page, and the job summary gets a table of stages.
- **In a plain log** (pipes, `NO_COLOR`, `--plain`): the same lines with no colors and nothing redrawn.

Everywhere but at a terminal errors end the run as `ERROR …` lines on stderr: the Source check collects them by that
prefix. Ctrl+C stops the run with exit code 130, keeping the files downloaded so far and the manifest.

Options (`dotnet run --project src/Paraplan.Parsers.Cli -- vsu --help`):

| Option | Description |
|---|---|
| `-d`, `--data <dir>` | Directory with downloaded files and the manifest. Default: `raw/vsu/` in the repository root. |
| `--offline` | Parse the files downloaded by the last run, without going online. Handy when working on a parser. |
| `--include-past` | Keep the past. By default the output starts yesterday, so today is never cut off. |
| `-o`, `--output <file>` | Write the merged schedule (and where it came from) to a JSON file. |
| `--plain` | A plain log: no colors, no progress redrawn in place. The default when the output is not a terminal or `NO_COLOR` is set. |

```bash
dotnet run --project src/Paraplan.Parsers.Cli -- vsu --offline --output parsed.json
```

Exit code `1` means at least one page failed to download or parse, the parsed data is implausible, or nothing was found.

## Testing

Tests run against **fixtures**: frozen copies of real pages and files from the site in
`tests/Paraplan.Parsers.Vsu.Tests/Fixtures/`. They never touch the network.

- **Rule tests** check specific cases: a lesson for the whole group, a day spanning two rows, a legacy `.xls`, …
- **Snapshot tests** compare the *whole* parse result of every fixture with an approved snapshot in
  `tests/Paraplan.Parsers.Vsu.Tests/Snapshots/`. `MergeSnapshotTests` does the same for the merge: real files that
  overlap in every way the site has, written as one line per decision, day and lesson.

**Adding a fixture:** copy the file from `raw/vsu/objects/…` into `Fixtures/`, add it to `SnapshotTests`, run the tests,
review the received snapshot and accept it.

Live data has no expected result, so instead of snapshots the program runs **plausibility checks**
(`Plausibility`: lessons inside the week, start before end, non-empty schedules, …). Implausible data fails the run.
