using System.Text;
using NodaTime.TimeZones;

namespace CommonHours.Web;

/// <summary>Project the representative city of a TZDB zone, without requesting device coordinates.</summary>
public static class Atlas
{
    private static readonly TzdbDateTimeZoneSource Source = TzdbDateTimeZoneSource.Default;
    private static readonly Dictionary<string, Point> Locations = (Source.ZoneLocations ?? [])
        .ToDictionary(item => item.ZoneId, item => Project(item.Longitude, item.Latitude));
    private const double Radians = Math.PI / 180;
    public readonly record struct Point(double X, double Y)
    {
        public string Coordinates => FormattableString.Invariant($"{X:0.##},{Y:0.##}");
    }

    public static Point? Locate(string zone)
    {
        if (Locations.TryGetValue(zone, out var direct)) return direct;
        return Source.CanonicalIdMap.TryGetValue(zone, out var id) && Locations.TryGetValue(id, out var position)
            ? position : null;
    }

    // Winkel Tripel, same scale and origin as tools/atlas/draw.mjs. Average the Aitoff
    // and equirectangular coordinates. Use the limit at the central meridian.
    public static Point Project(double longitude, double latitude)
    {
        var half = longitude * Radians / 2;
        var phi = latitude * Radians;
        var alpha = Math.Acos(Math.Clamp(Math.Cos(phi) * Math.Cos(half), -1, 1));
        var inverseSinc = alpha == 0 ? 1 : alpha / Math.Sin(alpha);
        var x = Math.Cos(phi) * Math.Sin(half) * inverseSinc + longitude / 180;
        var y = (Math.Sin(phi) * inverseSinc + phi) / 2;
        return new Point(430 + x * 160, 260 - y * 160);
    }

    /// <summary>Approximate solar declination and subsolar longitude. For display only.</summary>
    public static (double Declination, double Longitude) Sun(DateTimeOffset instant)
    {
        // NOAA's fractional-year approximation. No correction for refraction or terrain.
        var utc = instant.ToUniversalTime();
        var yearLength = DateTime.IsLeapYear(utc.Year) ? 366 : 365;
        var hour = utc.TimeOfDay.TotalHours;
        var a = Math.Tau / yearLength * (utc.DayOfYear - 1 + (hour - 12) / 24);
        var equation = 229.18 * (0.000075 + 0.001868 * Math.Cos(a) - 0.032077 * Math.Sin(a)
            - 0.014615 * Math.Cos(2 * a) - 0.040849 * Math.Sin(2 * a));
        var dec = 0.006918 - 0.399912 * Math.Cos(a) + 0.070257 * Math.Sin(a)
            - 0.006758 * Math.Cos(2 * a) + 0.000907 * Math.Sin(2 * a)
            - 0.002697 * Math.Cos(3 * a) + 0.00148 * Math.Sin(3 * a);
        var longitude = (180 - 15 * hour - equation / 4 + 540) % 360 - 180;
        return (dec / Radians, longitude);
    }

    public static string NightPath(DateTimeOffset instant)
    {
        var (dec, meridian) = Sun(instant);
        var polarNight = dec >= 0 ? -90 : 90;
        var slope = Math.Tan(dec * Radians);
        if (slope == 0) slope = 1e-10;
        var path = new StringBuilder(8000);
        // Follow the terminator, then the far edge and the pole in continuous longitude.
        for (int lon = -180; lon <= 180; lon += 2)
        {
            var lat = Math.Atan(-Math.Cos((lon - meridian) * Radians) / slope) / Radians;
            path.Append(lon == -180 ? 'M' : 'L').Append(Project(lon, lat).Coordinates);
        }
        var edge = Math.Atan(-Math.Cos((180 - meridian) * Radians) / slope) / Radians;
        for (int i = 1; i <= 45; i++)
            path.Append('L').Append(Project(180, edge + (polarNight - edge) * i / 45).Coordinates);
        for (int i = 0; i <= 45; i++)
            path.Append('L').Append(Project(-180, polarNight + (edge - polarNight) * i / 45).Coordinates);
        return path.Append('Z').ToString();
    }
}
