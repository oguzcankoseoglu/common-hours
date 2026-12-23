# Common Hours

Find half an hour when everyone is at work, even across overnight shifts and clock changes. Compare two to eight locations, then share a link or save a calendar event. The planner runs in English, German and Turkish.

[**Try the four-city example**](https://oguzcankoseoglu.github.io/common-hours/?v=a9b0b43#v1;2027-03-16;30;60;Europe/Berlin,0900,1700,12345;America/New_York,0900,1700,12345;Europe/London,0900,1700,12345;America/Sao_Paulo,0900,1700,12345) · [Start a new plan](https://oguzcankoseoglu.github.io/common-hours/?v=a9b0b43) · [Try the API](CommonHours.http) · [Read the C# scheduling logic](src/CommonHours.Core/Planner.cs)

<a href="https://oguzcankoseoglu.github.io/common-hours/?v=a9b0b43#v1;2027-03-16;30;60;Europe/Berlin,0900,1700,12345;America/New_York,0900,1700,12345;Europe/London,0900,1700,12345;America/Sao_Paulo,0900,1700,12345">
<picture>
  <source media="(max-width: 640px)" srcset="docs/timetable-mobile.webp">
  <img src="docs/timetable.webp" width="100%" alt="The same meeting starts at 15:00 in Berlin, 10:00 in New York, 14:00 in London and 11:00 in São Paulo.">
</picture>
</a>

On **16 March 2027**, New York has already moved its clocks forward and Berlin has yet to switch. Drag the orange line or choose one of the 11 shared starts. The [Blazor app](src/CommonHours.Web) and [ASP.NET Core API](src/CommonHours.Api) use the same .NET 10 scheduling code and Noda Time rules.

## Reading the timetable

- Choose a city to change the shift or make that time zone the reference for the date. Blue bands mark working hours. Each row shows the clock in that location.
- **Shared starts** lists 15-minute increments that fit every shift. A line through a time means it has passed. On a day when clocks repeat an hour, the two identical local times include their UTC offsets.
- Open the map for a larger world clock. Use **−** and **+** to move the meeting. Shading approximates night. A dot represents a time zone’s reference city, so zones without geographic coordinates have no marker.
- Copy a link to send the same plan to a colleague, or download a calendar event. The link carries the time zones and schedules. Saving a calendar file does not invite anyone.

<details>
<summary>See all four cities on the world clock</summary>

[![At 14:00 UTC on 16 March 2027 the clocks read 15:00 in Berlin, 10:00 in New York, 14:00 in London and 11:00 in São Paulo.](docs/world-clock.webp)](https://oguzcankoseoglu.github.io/common-hours/?v=a9b0b43#v1;2027-03-16;30;60;Europe/Berlin,0900,1700,12345;America/New_York,0900,1700,12345;Europe/London,0900,1700,12345;America/Sao_Paulo,0900,1700,12345)

</details>

## When the clocks change

New York and Berlin normally sit six hours apart. In March the US changes clocks before Europe does. For two teams working 09:00–17:00 on weekdays, that gap changes how many 30-minute slots they share.

| Local date in New York | Berlin is ahead by | Valid starts in New York | Count |
| --- | ---: | --- | ---: |
| 23 February 2026 | 6 hours | 09:00–10:30 | 7 |
| 10 March 2026 | 5 hours | 09:00–11:30 | 11 |
| 30 March 2026 | 6 hours | 09:00–10:30 | 7 |

Those three cases run in [the test suite](tests/CommonHours.Tests/PlannerTests.cs). The planner also handles overnight shifts, half-hour clock changes, repeated hours and skipped calendar dates.

## Run locally

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The tested SDK is 10.0.405. From the repository root, run

```sh
dotnet restore --locked-mode
dotnet test --configuration Release --no-restore
dotnet run --project src/CommonHours.Api --urls http://localhost:5182
```

Open [the planner](http://localhost:5182/) or [the OpenAPI document](http://localhost:5182/openapi/v1.json). The same app runs in a container.

```sh
docker build -t common-hours .
docker run --rm -p 127.0.0.1:5182:8080 common-hours
```

## Plan a meeting

- Select a city to change its hours, weekdays or time zone. The first location sets the date and scale. Any shift that ends earlier than it starts runs overnight.
- Drag a row or use the arrow keys to move in 15-minute steps. The number beside each city shows how much of the meeting falls outside its shift.
- **Copy link** shares a snapshot. The part after `#` contains the date, locations, shifts, duration and start index. Anyone with the link can see that information. The browser does the calculations locally.
- **Add to calendar** creates a single UTC event with a title you choose. Open the `.ics` file in a calendar app. No invitations are sent.

## Code guide

| Area | What to look at |
| --- | --- |
| [CommonHours.Core](src/CommonHours.Core/Planner.cs) | Noda Time projects local shifts onto the UTC timeline. The ranking first minimizes the longest individual overrun, then the total overrun. |
| [CommonHours.Web](src/CommonHours.Web) | Blazor WebAssembly runs the same C# engine locally. JavaScript handles browser capabilities such as the clipboard. |
| [CommonHours.Api](src/CommonHours.Api/Program.cs) | ASP.NET Core Minimal APIs expose a stateless JSON interface, structured validation errors and calendar downloads. |
| [Tests](tests/CommonHours.Tests) | xUnit checks the interval algorithm against a minute-by-minute reference and exercises the HTTP pipeline with WebApplicationFactory. |

[API examples](CommonHours.http) · [Scheduling and deployment notes](docs/design.md) · [Run all checks](scripts/check.sh)

The planner uses [Noda Time](https://nodatime.org/) and its bundled time-zone data. The interface serves [Archivo](src/CommonHours.Web/wwwroot/fonts/archivo-OFL.txt) and [Public Sans](src/CommonHours.Web/wwwroot/fonts/public-sans-OFL.txt) locally. The [world map](tools/atlas) uses Natural Earth data and the D3 projection plugin. The [original console exercise](https://github.com/oguzcankoseoglu/common-hours/tree/8891699bf42f99311ed03c01112063f46a973f56) remains in the project history.
