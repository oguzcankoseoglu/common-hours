# How scheduling works

## Local dates and elapsed time

An office supplies an IANA zone, two local clock times and the ISO weekdays on which shifts begin. A Monday shift from 22:00 to 06:00 includes the early hours of Tuesday. Closing time is exclusive. Opening and closing at the same time is invalid.

The first office defines the search date. The planner converts the start of that date and the next date into UTC instants using Noda Time. A 23-hour date has 92 candidate starts and a 25-hour date has 100. Only the start must fall on that day. A meeting can end after midnight.

For each zone, the engine enumerates periods with a constant UTC offset. Inside a period it maps each applicable local shift to UTC, clips the result to the period and joins adjacent spans. A spring gap vanishes. A repeated hour can contribute two distinct spans. The search extends past midnight by the meeting duration so the final start has a complete cost.

For an independent check, [PlannerTests](../tests/CommonHours.Tests/PlannerTests.cs) walks individual UTC minutes, converts each to the local clock and compares working-time membership with the interval result. This covers New York, Lord Howe Island, a skipped day near the date line and quarter-hour offsets.

## Choosing a time

For each candidate, subtract the minutes that intersect each office's working spans from the meeting duration. Sort by

1. The largest number of outside minutes for any office.
2. The sum of outside minutes across offices.
3. The sum of squared circular distances from each shift midpoint to the meeting midpoint, measured on the local clock.
4. The earliest UTC start.

This ranks each office equally. If a meeting cannot fit, you can still inspect the cost of the best compromise. The browser prefers a remaining shared start when today's suggestion has passed. The API result for a given input is independent of the current time. A different version of the time-zone database can change a future result.

## HTTP contract

The [HTTP file](../CommonHours.http) contains runnable requests. Launch the ASP.NET Core project to try them.

| Method | Route | Response |
| --- | --- | --- |
| GET | `/health` | Process readiness |
| GET | `/openapi/v1.json` | OpenAPI schema |
| GET | `/api/v1/zones` | Accepted zone IDs and TZDB version |
| POST | `/api/v1/plan` | UTC slots, per-office local start and end times, work spans, shared start count and recommended index |
| POST | `/api/v1/calendar` | One iCalendar event for a selected plan, slot index and title |

Use ISO dates between 2000 and 2099, 2–8 locations and durations from 15 to 240 minutes in 15-minute steps. Local shift endpoints can have minute precision. ISO weekday 1 is Monday. The service caps a request body at 32 KiB.

Submitted JSON is restricted to the documented fields with no duplicate properties. The planner and calendar share a per-process limit of 32 concurrent requests. Excess requests return HTTP 429 without queuing. Use an edge proxy for TLS, deployment-specific traffic limits and logging controls when exposing the API to the public. POST responses use `Cache-Control: no-store`.

The static client loads scripts, fonts and network resources from its own origin. Its content security policy permits WebAssembly compilation and inline track positions. The server edition adds response headers for frame restrictions and browser permissions. The static GitHub Pages host controls its own response headers.

A slot index counts 15-minute steps from the start of the reference day. Use the returned `bestIndex` or the zero-based index of another returned slot. Multiplying the local clock hour by four fails during a daylight saving transition. Validation errors use HTTP 400 and identify invalid fields. The calendar writer escapes text, uses UTC time, emits CRLF endings and folds long lines at UTF-8 character boundaries.

## Publishing

The [check script](../scripts/check.sh) restores the pinned dependencies, builds, tests and publishes both targets. Run it from a POSIX shell with `./scripts/check.sh`. With a different SDK patch, review any NuGet lock-file changes before checking them in.

- `artifacts/server` contains the browser client and the ASP.NET service. Start it with `dotnet CommonHours.Api.dll` from that directory.
- `artifacts/client/wwwroot` is the static edition. It uses a relative base URL, a local copy of TZDB and local font files. GitHub Pages serves the files on the `gh-pages` branch. Keep `.nojekyll` so the `_framework` directory is served. If a host cannot negotiate precompressed assets, omit the `.br` and `.gz` sidecars.
- The [Docker image](../Dockerfile) runs as the non-root .NET user on port 8080. For a build behind a private certificate authority, pass a trusted public CA bundle with `docker build --secret id=ca-bundle,src=/path/to/ca-bundle.crt -t common-hours .`.

The browser does not need the API. Times, working hours and the event title stay on the device unless someone copies a sharing link or exports a calendar file. The API accepts schedule data in a POST body and stores no calendars. The planner does not consult mailboxes, holidays or individual availability.
