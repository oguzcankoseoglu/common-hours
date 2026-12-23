// Offline production asset. No JavaScript mapping libraries ship with the planner.
import { readFile, writeFile } from 'node:fs/promises';
import { geoGraticule, geoPath } from 'd3-geo';
import { geoWinkel3 } from 'd3-geo-projection';
import { feature } from 'topojson-client';

const data = JSON.parse(await readFile('node_modules/world-atlas/land-110m.json', 'utf8'));
const land = feature(data, data.objects.land);
// These parameters also position the city markers and daylight overlay in Atlas.cs.
const projection = geoWinkel3().translate([430, 260]).scale(160).precision(0.35);
const path = geoPath(projection).digits(1);
const grid = geoGraticule().step([30, 30]);
const outline = path({ type: 'Sphere' });
const svg = [
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 860 520">',
  '<title>Natural Earth land, Winkel Tripel projection</title>',
  '<path fill="#f2f6ff" d="' + outline + '"/>',
  '<path fill="#2450c2" d="' + path(land) + '"/>',
  '<path fill="none" stroke="#9bb5f1" stroke-width="1.25" opacity=".8" d="' + path(grid()) + '"/>',
  '<path fill="none" stroke="#2450c2" stroke-width="2.4" d="' + outline + '"/>',
  '</svg>'
];
await writeFile('../../src/CommonHours.Web/wwwroot/atlas.svg', svg.join('\n') + '\n');
for (const point of [[0,0],[13.3833,52.5167],[-74.006,40.7128],[180,90],[85.316667,27.716667]]) {
  console.log(point.join(', '), projection(point).map(n => n.toFixed(2)).join(', '));
}
