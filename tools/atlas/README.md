# Map artwork

The timetable uses the Winkel Tripel projection, drawn once at build time with [D3 Geo Projection](https://github.com/d3/d3-geo-projection). Land at 1:110m comes from [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/) via [world-atlas](https://github.com/topojson/world-atlas). There are no map tiles or external requests at runtime.

The .NET solution includes the generated [atlas.svg](../../src/CommonHours.Web/wwwroot/atlas.svg). Node is only needed to redraw it. From this directory run the following commands with Node.js 24 and npm 11.

```sh
npm ci
npm run build
```

[Atlas.cs](../../src/CommonHours.Web/Atlas.cs) maps Noda Time’s representative city coordinates to the same projection. It uses the [NOAA fractional-year equations](https://gml.noaa.gov/grad/solcalc/solareqns.PDF) to estimate the solar declination and longitude. The shaded region is a visual approximation of night. It ignores twilight, refraction and terrain. Schedules use TZDB and actual elapsed time, independently of these display calculations.

Changing the projection, scale or origin requires updating both implementations. The build prints five reference points used by the [alignment tests](../../tests/CommonHours.Tests/AtlasTests.cs).
