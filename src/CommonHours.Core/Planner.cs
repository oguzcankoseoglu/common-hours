using NodaTime;
using NodaTime.TimeZones;

namespace CommonHours.Core;

/// <summary>Compares real instants. No calculation depends on the computer's time zone.</summary>
public static class Planner
{
    public const int StepMinutes = 15;
    public const int MaximumOffices = 8;
    public static string DatabaseVersion => TzdbDateTimeZoneSource.Default.TzdbVersion;
    public static IReadOnlyCollection<string> ZoneIds => DateTimeZoneProviders.Tzdb.Ids;

    public static DayPlan Plan(PlanRequest request)
    {
        Validate(request);
        var zones = request.Offices.Select(office => DateTimeZoneProviders.Tzdb[office.Zone]).ToArray();
        var date = LocalDate.FromDateOnly(request.Date);
        var origin = DayBoundary(date, zones[0]);
        var tomorrow = DayBoundary(date.PlusDays(1), zones[0]);

        // Some international date line changes erase an entire civil day, e.g. Apia in 2011.
        if (tomorrow <= origin)
            throw new PlanException(new() { ["date"] = ["This date does not exist in the first time zone."] });

        int dayMinutes = Minutes(tomorrow - origin);
        var duration = Duration.FromMinutes(request.DurationMinutes);
        var coverage = zones.Select((zone, i) =>
            WorkingTimes(zone, request.Offices[i], origin, tomorrow + duration)).ToArray();
        var timelines = zones.Select((zone, i) => new OfficeTimeline(zone.Id,
            coverage[i].Where(s => s.From < dayMinutes)
                .Select(s => s with { Until = Math.Min(dayMinutes, s.Until) }).ToArray())).ToArray();

        var slots = new List<Slot>();
        for (int minute = 0; minute < dayMinutes; minute += StepMinutes)
        {
            var start = origin + Duration.FromMinutes(minute);
            var end = start + duration;
            var meetings = new LocalMeeting[zones.Length];
            for (int i = 0; i < zones.Length; i++)
            {
                var inside = 0;
                foreach (var span in coverage[i])
                    inside += Math.Max(0, Math.Min(minute + request.DurationMinutes, span.Until)
                                          - Math.Max(minute, span.From));
                meetings[i] = new LocalMeeting(
                    start.InZone(zones[i]).ToDateTimeOffset(),
                    end.InZone(zones[i]).ToDateTimeOffset(),
                    request.DurationMinutes - inside);
            }
            slots.Add(new Slot(start.ToDateTimeOffset(), end.ToDateTimeOffset(), meetings));
        }

        // Stable time order breaks exact ties. The worst individual burden comes first.
        var best = Enumerable.Range(0, slots.Count)
            .OrderBy(i => slots[i].WorstOutsideMinutes)
            .ThenBy(i => slots[i].TotalOutsideMinutes)
            .ThenBy(i => MidpointDistance(request, slots[i]))
            .First();
        return new DayPlan(origin.ToDateTimeOffset(), dayMinutes, timelines, slots.ToArray(), best);
    }

    private static Instant DayBoundary(LocalDate date, DateTimeZone zone)
    {
        try { return date.AtStartOfDayInZone(zone).ToInstant(); }
        catch (SkippedTimeException) { return date.PlusDays(1).AtStartOfDayInZone(zone).ToInstant(); }
    }

    private static int Minutes(Duration value) => (int)value.TotalMinutes;

    // Project the same wall-clock shift through each period of constant UTC offset.
    // Intersecting with that period drops missing times and includes both copies of a
    // repeated time, even when only part of the repeated hour is inside a shift.
    private static List<WorkSpan> WorkingTimes(DateTimeZone zone, Office office,
                                               Instant origin, Instant limit)
    {
        var spans = new List<WorkSpan>();
        var opens = LocalTime.FromTimeOnly(office.Opens);
        var closes = LocalTime.FromTimeOnly(office.Closes);
        foreach (var segment in zone.GetZoneIntervals(origin, limit))
        {
            var start = segment.HasStart && segment.Start > origin ? segment.Start : origin;
            var end = segment.HasEnd && segment.End < limit ? segment.End : limit;
            var offset = segment.WallOffset;
            var firstDate = start.WithOffset(offset).Date.PlusDays(-1);
            var lastDate = end.WithOffset(offset).Date;

            for (var date = firstDate; date <= lastDate; date = date.PlusDays(1))
            {
                if (!office.WorkingDays.Contains((int)date.DayOfWeek)) continue;
                var endDate = closes < opens ? date.PlusDays(1) : date;
                var from = Instant.Max(start, date.At(opens).WithOffset(offset).ToInstant());
                var until = Instant.Min(end, endDate.At(closes).WithOffset(offset).ToInstant());
                if (until <= from) continue;

                var span = new WorkSpan(Minutes(from - origin), Minutes(until - origin));
                if (spans.Count > 0 && spans[^1].Until == span.From)
                    spans[^1] = spans[^1] with { Until = span.Until };
                else
                    spans.Add(span);
            }
        }
        return spans;
    }

    // Use real elapsed time to find the meeting midpoint, then compare local clock
    // positions on a circle so 23:55 and 00:05 are ten minutes apart.
    private static double MidpointDistance(PlanRequest request, Slot slot)
    {
        var instant = Instant.FromDateTimeOffset(slot.StartUtc) +
                      Duration.FromMinutes(request.DurationMinutes / 2.0);
        double total = 0;
        for (int i = 0; i < request.Offices.Length; i++)
        {
            var office = request.Offices[i];
            var midpoint = office.Opens.AddMinutes((office.Closes - office.Opens).TotalMinutes / 2);
            var local = instant.InZone(DateTimeZoneProviders.Tzdb[office.Zone]).TimeOfDay.ToTimeOnly();
            var distance = Math.Min((local - midpoint).TotalMinutes, (midpoint - local).TotalMinutes);
            total += distance * distance;
        }
        return total;
    }

    public static void Validate(PlanRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Dictionary<string, string[]> errors = [];
        if (request.Date.Year is < 2000 or > 2099)
            errors["date"] = ["Choose a date between 2000 and 2099."];
        if (request.DurationMinutes is < 15 or > 240 || request.DurationMinutes % StepMinutes != 0)
            errors["durationMinutes"] = ["Choose 15 to 240 minutes in 15-minute steps."];
        if (request.Offices is not { Length: >= 2 and <= MaximumOffices })
            errors["offices"] = ["Include two to eight offices."];
        else
        {
            for (int i = 0; i < request.Offices.Length; i++)
            {
                var office = request.Offices[i];
                var key = $"offices[{i}]";
                if (office is null)
                {
                    errors[key] = ["Supply an office."];
                    continue;
                }

                if (string.IsNullOrWhiteSpace(office.Zone) || !ZoneIds.Contains(office.Zone))
                    errors[key + ".zone"] = ["Use an IANA time zone such as Europe/Berlin."];
                if (office.Opens == office.Closes || office.Opens.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    office.Closes.Ticks % TimeSpan.TicksPerMinute != 0)
                    errors[key + ".hours"] = ["Use distinct opening and closing times with whole minutes."];
                var days = office.WorkingDays;
                if (days is not { Length: >= 1 and <= 7 } || days.Any(day => day is < 1 or > 7) ||
                    days.Distinct().Count() != days.Length)
                    errors[key + ".workingDays"] = ["Choose distinct ISO weekdays from 1 (Monday) to 7 (Sunday)."];
            }
        }
        if (errors.Count != 0) throw new PlanException(errors);
    }
}
