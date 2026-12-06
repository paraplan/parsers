# VSTU

Schedule parser for [Vitebsk State Technological University](https://vstu.by) (VSTU, ВГТУ).
How to build, test and run parsers in general, and the CI that checks them, is in the [repository README](../../README.md).

## Source

The schedule site, [schedule.vstu.by](https://schedule.vstu.by), is a single-page app over a JSON API:
`https://schedule.vstu.by/api/v1/schedule/…`. The site itself is behind a bot check
([Anubis](https://anubis.techaro.lol)), but the API is not: plain requests with any User-Agent get JSON.
If that changes, responses stop being `application/json` and the run fails with an error saying so.

| Endpoint | What it gives |
|---|---|
| `week` | The current week of the four-week cycle: `{"numberOfWeek":"2","nameOfWeek":"Знаменатель","date":"2026-12-06"}` |
| `group/daytime`, `group/correspondence`, `group/mag`, `group/fpk` | Group lists: full-time, part-time, master's, retraining |
| `group/{id}` | The group's schedule as rules (below) |
| `group/exam/{id}` | The group's session, in the same shape; repeats the schedule for part-time groups |

The site also has `teacher/all`, `teacher/{id}`, `disciplines/{id}` and `notifications/?group=…`; the parser
does not need them.

## Rules, not dates

The API does not list classes by date. Each record is a **rule**: a day of the week (`lessonDay`, 0 is Monday),
a class number (`lessonNumber`), the weeks it runs in (`weekType`) and the dates it is in force
(`startDate`–`endDate`). Full-time groups have rules for the whole semester; part-time groups have one-day rules.
Exams, credit tests and consultations are rules too.

Weeks run in a cycle of four, and `weekType` names which of them:

| `weekType` | Weeks |
|---|---|
| `Всегда` | all |
| `Числитель` | 1 and 3 |
| `Знаменатель` | 2 and 4 |
| `Первая`, `Вторая`, `Третья`, `Четвертая` | that one |

The API gives only the current week's number, so `WeekCycle` counts every other week from it. Part-time rules
name their week as well, so they check the count: if more than one in ten of them falls in a week its type excludes,
the cycle is miscounted and the run fails. On real data, every one of them matches.

## Stages

All requests go through `Http`, which retries transient failures (HTTP 5xx, 408, 429, network errors, timeouts)
up to three times with growing delays.

1. **Fetch** — `week` and the group lists, then `group/{id}` and `group/exam/{id}` of every group, one request at a time
   with a pause between them (`--delay`, 200 ms by default): about 200 requests a run.
   The API sends no ETag and forbids caching, so every response is downloaded, but each distinct one is stored once,
   under its SHA-256 (`raw/vstu/objects/ab/ab12….json`), and `raw/vstu/manifest.json` keeps the history of every endpoint.
   A request that fails is an error, and the last run's response stands in for it.
2. **Parse** — `Snapshot` reads the responses, `Parser` turns rules into classes on dates:
   - a rule's dates are the days from its start to its end that fall on its day of the week, in a week it names;
   - class times come from `Bells`: the API does not give them, the site's page has them built in (8:00–9:35 … 19:15–20:50),
     moved by `timeOffset` minutes;
   - rules for the same class with another teacher or room become one class: «Иванов И. И., Петров П. П.».
     The subject counts by name, not by id, as on the site: a group split into language sections has
     «Иностранный язык» under several discipline ids at the same time;
   - the subgroup becomes the class's `audience`: «Все» → the whole group, «1» → «подгр. 1», «Швейники» stays;
   - the type comes from `typeClassName` (`LessonTypes`): «Лекция», «Практическая работа», «Семинар», «Лабораторная работа»,
     «Зачёт», «Дифференцированный зачёт», «Экзамен», «Экзаменационный просмотр», «Консультация», «Консультация. Экзамен».
     A new one is an error, so it gets mapped;
   - each group gets every day from its first rule to its last: a day without classes is in the output, empty.
   - **the past** is dropped by default: the output starts yesterday (`--include-past` keeps everything).

**Problems** fail the run. They mean the parser needs a look: a request failed, a response is not the JSON expected,
the API has a value the parser does not know (a week type, a class number, a class type), or the week cycle is miscounted.

**Warnings** do not fail the run: they are slips in single rules, the site's to fix, while the rest of the schedule
is still right. They are printed and written to the JSON: a rule that ends before it starts or falls on no date
(left out), two classes at the same time for the same students, a rule that differs between the schedule and
the session, a group without classes.

## Running

```bash
dotnet run --project src/Paraplan.Parsers.Vstu                                  # fetch everything and parse
dotnet run --project src/Paraplan.Parsers.Vstu -- --offline --output parsed.json
```

| Option | Description |
|---|---|
| `-d`, `--data <dir>` | Directory with fetched responses and the manifest. Default: `raw/vstu/` in the repository root. |
| `--offline` | Parse the responses fetched by the last run, without going online. |
| `--include-past` | Keep the past. By default the output starts yesterday, so today is never cut off. |
| `-o`, `--output <file>` | Write the parsed schedule (and the responses it came from) to a JSON file. |
| `--delay <ms>` | Milliseconds to wait between requests. Default: 200. |
| `--plain` | A plain log: no colors, no progress redrawn in place. The default when the output is not a terminal or `NO_COLOR` is set. |

The run is shown by `RunView` from [Paraplan.Parsers.Terminal](../Paraplan.Parsers.Terminal), the same way as
the other parsers' runs; `VstuView` turns what `Pipeline` reports into its stages: **Lists** (the week and the group
lists), **Groups** (each group's schedule and session) and **Parse**. At a terminal each stage shows its progress, speed
and the time left; in GitHub Actions stages are log groups, warnings are annotations and the run writes a job summary;
pipes and `NO_COLOR` get a plain log. Errors end the run as `ERROR …` lines on stderr everywhere but at a terminal.

Exit code `1` means a request failed, the data has problems, or no group was found; `130` means the run was stopped
with Ctrl+C, after saving what was fetched so far.

## Testing

Tests run against **fixtures**: real API responses in `tests/Paraplan.Parsers.Vstu.Tests/Fixtures/`, named after their
endpoint with «/» as «-» (`group-exam-338.json`). They never touch the network.
They hold the week of 6 December 2026, the group lists, Ит-13 (full-time), ЗИт-4в and ЗАтп-2 (part-time).

- **Rule tests** check the week cycle, bells, types and how rules become classes, on rules written in the tests.
- **Snapshot tests** compare the whole parse of the fixtures with an approved snapshot in `Snapshots/`.

**Adding a fixture:** save the response, `curl -o tests/Paraplan.Parsers.Vstu.Tests/Fixtures/group-123.json
https://schedule.vstu.by/api/v1/schedule/group/123`, add the group to `SnapshotTests`, run the tests,
review the received snapshot and accept it.
