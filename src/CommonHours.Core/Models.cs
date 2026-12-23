namespace CommonHours.Core;

/// <summary>A recurring local shift. ISO weekdays 1–7 apply to the day a shift starts.</summary>
public sealed record Office(string Zone, TimeOnly Opens, TimeOnly Closes, int[] WorkingDays);

/// <summary>Candidate starts lie on Date in the first office. Duration is elapsed time.</summary>
public sealed record PlanRequest(DateOnly Date, int DurationMinutes, Office[] Offices);

/// <summary>Half-open range of elapsed minutes since the start of the reference day.</summary>
public readonly record struct WorkSpan(int From, int Until);

public sealed record OfficeTimeline(string Zone, WorkSpan[] Work);

public sealed record LocalMeeting(DateTimeOffset Start, DateTimeOffset End, int OutsideMinutes);

public sealed record Slot(DateTimeOffset StartUtc, DateTimeOffset EndUtc, LocalMeeting[] Local)
{
    public int WorstOutsideMinutes => Local.Max(item => item.OutsideMinutes);
    public int TotalOutsideMinutes => Local.Sum(item => item.OutsideMinutes);
    public bool FitsEveryone => WorstOutsideMinutes == 0;
}

public sealed record DayPlan(
    DateTimeOffset DayStartUtc,
    int DayMinutes,
    OfficeTimeline[] Timelines,
    Slot[] Slots,
    int BestIndex)
{
    public int SharedStarts => Slots.Count(slot => slot.FitsEveryone);
}

public sealed class PlanException(Dictionary<string, string[]> errors)
    : ArgumentException("Check the date, duration and office hours.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
