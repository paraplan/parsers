# VSCE

Schedule parser for [Vitebsk State College of Electrical Engineering](https://vgke.by) (VSCE, ВГКЭ).
How to build, test and run parsers in general, and the CI that checks them, is in the [repository README](../../README.md).

## Source

The college keeps its schedule in a system of its own («Schedule Control Software»), whose export gives one day
of the whole college per request:

```
https://178.124.219.74:32500/modules/scheduleeditor/export.php?actdate=now&date=2026-12-07&apikey=…
```

- **The API key is a secret.** The parser reads it from the `VSCE_API_KEY` environment variable, never from the
  repository or the command line; the Source check gets it from the repository secret of the same name.
  The API takes the key in the query of a GET request only (a POST or a header is refused), so the parser never shows
  request URLs: days are named by their date, and retry messages leave the query out.
- **The certificate is self-signed** (CN «Schedule Control Software», issued by «VGKE») and expired in January 2025,
  and the server is reached by IP address, so no usual check can pass. The parser trusts the server by the SHA-256 of
  its public key (`CertificatePin`); if the key changes, every request fails with a message giving the new key,
  and fetching stops. Check the new certificate before updating the pin.
- `actdate` is required; «now» is what the college's own Telegram bot sent, and other values give the same answer.
- The answer is JSON, though the server calls it `text/html`. A day without a schedule is HTTP 400 with
  `{"code":0,"message":"Расписание не найдено"}`: Sundays, holidays, days not published yet. A refused key is
  code −5 or −6, a date the system has no year for is HTTP 500.

The college's site has a schedule page of its own, over a WordPress route (`https://vgke.by/?rest_route=/vgkeschedule/…`)
that needs no key. The parser does not use it: it covers two days back and five ahead only, and it loses classes —
where the halves of a group have different subjects at once, such as German and French, it keeps one of them for
the whole group.

### A day

```json
{"date": "2026-12-07",
 "bells": {"name": "Основное", "hours": [{"start": "08:00:00", "end": "08:45:00"}, …]},
 "areas": [{"area": {"value": "1", "name": "ССО"},
            "groups": [{"group": {"value": "43", "name": "ПА-1", "fullname": "9ПА-1"}, "extramural": false, "course": 4,
                        "hours": {"1": [{"occupation": "Конструир. приборов", "room": {"value": "11", "name": "2.9"}, "subgroups": "1"}], …}}],
            "lecturers": [{"lecturer": {"value": "54", "name": "Шульженко С.В."},
                           "hours": {"1": [{"group": "ПА-1", "room": {"value": "11", "name": "2.9"}}], …}}]}]}
```

- **Departments** (`areas`): «ССО», secondary specialized education, and «ПТО», vocational. They are published apart:
  «ПТО» several days ahead of «ССО», so a day can have one department only. A department that is not listed has
  nothing published that day.
- **Groups** are listed only on days they have classes. A group not listed on a day its department has is free that day.
- **Hours** are academic hours of 45 minutes, numbered from 0: hour `n` is at `bells.hours[n]`. The bells differ by day:
  «Основное» on weekdays, «Суббота» on most Saturdays, and shortened ones on some days («Пара 1 час»). Shortened bells
  can stop before the day's last classes: on 2 and 13 October 2026 «Пара 1 час» has hours 0 to 8, and some groups have
  classes in hours 9 and 10. The college's site shows them without a time.
- **Subgroups**: within an hour, 0 is the whole group, 1, 2, 3 its parts. `subgroups` says how many parts the group is
  split into; it is a number rather than a string where the parts join sections of several groups.
- **Maps keyed by number are PHP arrays**: an object, or an array when the keys run 0, 1, 2… (a group with a class in
  hour 0 has its hours as an array). `PhpArrayConverter` reads both.
- **Teachers** are not in the groups' classes: each teacher lists the group and room of each of their hours.
  A section that joins several groups, «Н-2-2026», is listed under its own name, once per group in it.
- **No class types**: a class is its subject, abbreviated as on the site, «Конструир. приборов», or an activity,
  «Практика Т», «Произв. обучение», «Самост. обучение», «Диплом».

## Stages

All requests go through `Http`, which retries transient failures (HTTP 5xx, 408, 429, network errors, timeouts)
up to three times with growing delays.

1. **Days** — every day from the start of the output (yesterday by default; with `--include-past`, 1 September)
   to `--days-ahead` days after today, one request at a time with a pause between them (`--delay`, 300 ms by default):
   16 requests by default, about 20 seconds. Days without a schedule cost a fraction of a second.
   The API sends no ETag and forbids caching, so every day is downloaded, but each distinct answer is stored once,
   under its SHA-256 (`raw/vsce/objects/ab/ab12….json`), and `raw/vsce/manifest.json` keeps the history of every day.
   A request that fails is an error, and the last run's answer stands in for it. A refusal that holds for every request,
   a refused key or a changed certificate, ends the stage: the other days are not asked for.
2. **Parse** — `Snapshot` reads the answers, `Parser` turns them into classes:
   - hours in a row with the same subject, teacher and room become one class, as on the college's site:
     a class has the number of its first hour and how many `hours` it lasts, «#1–2 09:00–10:40»;
     each part of a group is merged on its own;
   - the part becomes the class's `audience`: 0 → the whole group, 1 → «подгр. 1»;
   - the teacher (`Teachers`) is whoever has the group in that hour; when the group is split, the one in the part's room.
     A section's class has the teacher of the section in that room at that hour. Two teachers in one room for two parts,
     such as physical education in the gym, both go to each part: the API does not tell who takes which.
     On the 2026 autumn semester every class with a room has a teacher but curator hours and assemblies, and every
     teacher's hour has its class;
   - the time is the day's bells from the first hour's start to the last hour's end, and none where the bells stop short;
   - the type is set only where the name is one: «Консультация», «Кв. экзамен», «Экзамен», «Зачёт» (`LessonTypes`);
   - each group gets every day its department has a schedule for: a day without classes is in the output, empty;
     a day its department is not published is not;
   - **the past** is dropped by default: the output starts yesterday (`--include-past` keeps everything).

**Problems** fail the run. They mean the parser needs a look: a request failed, an answer is not the JSON expected
or is for another date, the API refused the key, or a day has no bells.

**Warnings** do not fail the run. They are printed and written to the JSON: two classes at the same time for the same
students (likely a slip on the site); classes past the day's bells, which are kept without a time (`start` and `end`
are left out); and a run where no day has a schedule at all — the holidays: the API answered for every day that it
has none, which is not a fault.

## Running

```bash
export VSCE_API_KEY=…                                  # the key, from whoever keeps the secrets
dotnet run --project src/Paraplan.Parsers.Cli -- vsce # fetch the days and parse
dotnet run --project src/Paraplan.Parsers.Cli -- vsce --offline --output parsed.json
```

| Option | Description |
|---|---|
| `-d`, `--data <dir>` | Directory with fetched days and the manifest. Default: `raw/vsce/` in the repository root. |
| `--offline` | Parse the days fetched by the last run, without going online; needs no key. |
| `--include-past` | Keep the past, from 1 September: about 100 more requests. By default the output starts yesterday. |
| `-o`, `--output <file>` | Write the parsed schedule (and the days it came from) to a JSON file. |
| `--delay <ms>` | Milliseconds to wait between requests. Default: 300. |
| `--days-ahead <n>` | How many days after today to ask for. Default: 14; the college publishes about five ahead. |
| `--plain` | A plain log: no colors, no progress redrawn in place. The default when the output is not a terminal or `NO_COLOR` is set. |

The run is shown by `RunView` from [Paraplan.Parsers.Terminal](../Paraplan.Parsers.Terminal), the same way as
the other parsers' runs; `VsceView` turns what `Pipeline` reports into its stages: **Days** and **Parse**,
and lists which departments each day has.

Exit code `1` means a request failed, the key is missing or refused, or the data has problems; `130` means the run was
stopped with Ctrl+C, after saving what was fetched so far. No schedule on any day is exit code `0`, with a warning.

## Testing

Tests run against **fixtures**: real API answers in `tests/Paraplan.Parsers.Vsce.Tests/Fixtures/`, named after their
day. They never touch the network. They hold Monday 7 December 2026 (both departments), Saturday 28 November
(«ССО», Saturday bells), Wednesday 9 December («ПТО» only, published ahead) and Sunday 6 December (no schedule).

- **Fixture tests** check facts read off the college's site: merged hours, halves with their own teachers,
  language sections, the gym, hour 0, Saturday bells, departments published apart.
- **Parser tests** check the rules on days written in the tests; **source tests** check answers and refusals
  against a fake server, and the certificate pin against a generated certificate.
- **Snapshot tests** compare the whole parse of the fixtures with an approved snapshot in `Snapshots/`.

**Adding a fixture:** save the answer, `curl -k -o tests/Paraplan.Parsers.Vsce.Tests/Fixtures/2026-12-08.json
"https://178.124.219.74:32500/modules/scheduleeditor/export.php?actdate=now&date=2026-12-08&apikey=$VSCE_API_KEY"`,
check that it holds no key, run the tests, review the received snapshot and accept it.
