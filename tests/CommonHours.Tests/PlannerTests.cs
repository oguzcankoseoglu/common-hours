using CommonHours.Core;
using NodaTime;

namespace CommonHours.Tests;

public class PlannerTests
{
    private static readonly int[] EveryDay = [1, 2, 3, 4, 5, 6, 7];
    private static Office NineToFive(string id) => new(id, new(9, 0), new(17, 0), [1, 2, 3, 4, 5]);

    [Fact]
    public void Intersects_local_hours_and_includes_an_exact_finish()
    {
        var day = Planner.Plan(new(new(2026, 1, 12), 30, [NineToFive("Europe/Berlin"), NineToFive("America/New_York")]));
        var shared = day.Slots.Where(s => s.FitsEveryone).ToArray();

        Assert.Equal(7, day.SharedStarts);
        Assert.Equal(new TimeOnly(15, 0), TimeOnly.FromDateTime(shared[0].Local[0].Start.DateTime));
        Assert.Equal(new TimeOnly(17, 0), TimeOnly.FromDateTime(shared[^1].Local[0].End.DateTime));
        Assert.Equal(new TimeOnly(9, 0), TimeOnly.FromDateTime(shared[0].Local[1].Start.DateTime));
        Assert.Equal(15, day.Slots.Single(s => s.Local[0].Start.TimeOfDay == new TimeSpan(16, 45, 0)).WorstOutsideMinutes);
        Assert.Equal(new TimeOnly(15, 45), TimeOnly.FromDateTime(day.Slots[day.BestIndex].Local[0].Start.DateTime));
    }

    [Theory]
    [InlineData(2, 23, 7)]
    [InlineData(3, 16, 11)]
    [InlineData(3, 30, 7)]
    public void Us_and_Europe_switch_on_different_dates(int month, int date, int count)
    {
        var plan = Planner.Plan(new(new(2026, month, date), 30,
            [NineToFive("Europe/Berlin"), NineToFive("America/New_York")]));
        Assert.Equal(count, plan.SharedStarts);
    }

    [Theory]
    [InlineData("America/New_York", 3, 8, 92)]
    [InlineData("America/New_York", 11, 1, 100)]
    [InlineData("Australia/Lord_Howe", 4, 5, 98)]
    [InlineData("Australia/Lord_Howe", 10, 4, 94)]
    public void Enumerates_real_quarters_on_short_long_and_half_hour_clock_days(string zone, int month, int day, int count)
    {
        var result = Planner.Plan(new(new(2026, month, day), 45, [NineToFive(zone), NineToFive("Asia/Kathmandu")]));
        Assert.Equal(count, result.Slots.Length);
        Assert.Equal(count * 15, result.DayMinutes);
        Assert.Equal(count, result.Slots.DistinctBy(s => s.StartUtc).Count());
        Assert.All(result.Slots, slot =>
        {
            Assert.Equal(TimeSpan.FromMinutes(45), slot.EndUtc - slot.StartUtc);
            Assert.Equal(TimeSpan.FromMinutes(345), slot.Local[1].Start.Offset);
            Assert.Equal(new DateOnly(2026, month, day), DateOnly.FromDateTime(slot.Local[0].Start.DateTime));
        });
    }

    [Fact]
    public void Covers_both_copies_of_a_partial_repeated_hour_without_inventing_the_gap_between()
    {
        var shift = new Office("America/New_York", new(1, 15), new(1, 45), [7]);
        var plan = Planner.Plan(new(new(2026, 11, 1), 30, [shift, shift]));
        Assert.Equal([new WorkSpan(75, 105), new WorkSpan(135, 165)], plan.Timelines[0].Work);
        var matches = plan.Slots.Where(slot => slot.FitsEveryone).ToArray();
        Assert.Equal(2, matches.Length);
        Assert.Equal(TimeSpan.FromHours(-4), matches[0].Local[0].Start.Offset);
        Assert.Equal(TimeSpan.FromHours(-5), matches[1].Local[0].Start.Offset);
    }

    [Fact]
    public void Overnight_work_belongs_to_the_day_on_which_it_starts()
    {
        var night = new Office("Etc/UTC", new(22, 0), new(6, 0), [1]);
        var monday = Planner.Plan(new(new(2026, 1, 12), 90, [night, night]));
        var tuesday = Planner.Plan(new(new(2026, 1, 13), 90, [night, night]));
        Assert.True(monday.Slots[^1].FitsEveryone);
        Assert.Equal(8, monday.SharedStarts);
        Assert.Equal(19, tuesday.SharedStarts);
        Assert.False(tuesday.Slots[^1].FitsEveryone);
    }

    [Fact]
    public void Does_not_offer_an_erased_civil_date()
    {
        var office = NineToFive("Pacific/Apia");
        var ex = Assert.Throws<PlanException>(() => Planner.Plan(new(new(2011, 12, 30), 30, [office, office])));
        Assert.Contains("date", ex.Errors.Keys);
        Assert.Equal(1440, Planner.Plan(new(new(2011, 12, 29), 30, [office, office])).DayMinutes);
    }

    [Fact]
    public void Splits_an_unavoidable_half_hour_burden_evenly()
    {
        var morning = NineToFive("Etc/UTC") with { Closes = new(12, 0) };
        var afternoon = NineToFive("Etc/UTC") with { Opens = new(12, 0) };
        var request = new PlanRequest(new(2026, 1, 12), 30, [morning, afternoon]);
        var plan = Planner.Plan(request);
        Assert.Equal(0, plan.SharedStarts);
        Assert.Equal([15, 15], plan.Slots[plan.BestIndex].Local.Select(item => item.OutsideMinutes));
        Assert.Equal(new TimeSpan(11, 45, 0), plan.Slots[plan.BestIndex].StartUtc.TimeOfDay);
    }

    [Fact]
    public void Reports_invalid_fields_together()
    {
        var bad = new Office("Wrong/Place", new(8, 1, 10), new(9, 0), [0, 3, 3]);
        var ex = Assert.Throws<PlanException>(() => Planner.Plan(new(default, 29, [bad, null!])));
        Assert.Equal(6, ex.Errors.Count);
        Assert.Contains("offices[0].zone", ex.Errors.Keys);
        Assert.Contains("offices[1]", ex.Errors.Keys);
        Assert.Throws<PlanException>(() => Planner.Plan(new(new(2026, 1, 1), 30, [])));
    }

    // Independent oracle: check membership of every real minute in the local
    // schedule, rather than projecting intervals as the production planner does.
    [Theory]
    [InlineData(2026, 3, 8, "America/New_York")]
    [InlineData(2026, 11, 1, "America/New_York")]
    [InlineData(2026, 10, 4, "Australia/Lord_Howe")]
    [InlineData(2011, 12, 29, "Pacific/Apia")]
    [InlineData(2024, 2, 29, "Asia/Kathmandu")]
    public void Agrees_with_a_minute_by_minute_reference(int year, int month, int day, string zone)
    {
        Office[] offices =
        [
            new(zone, new(1, 17), new(3, 12), EveryDay),
            new("Asia/Kathmandu", new(22, 5), new(6, 7), [1, 2, 3, 4, 5, 6]),
            new("America/St_Johns", new(16, 5), new(1, 29), EveryDay),
            new("Pacific/Chatham", new(7, 45), new(17, 15), [2, 4, 6, 7])
        ];
        var plan = Planner.Plan(new(new(year, month, day), 90, offices));
        foreach (var slot in plan.Slots)
        {
            for (var index = 0; index < offices.Length; index++)
            {
                var office = offices[index];
                var tz = DateTimeZoneProviders.Tzdb[office.Zone];
                int outside = 0;
                for (var minute = slot.StartUtc; minute < slot.EndUtc; minute = minute.AddMinutes(1))
                {
                    var local = Instant.FromDateTimeOffset(minute).InZone(tz);
                    var time = local.TimeOfDay.ToTimeOnly();
                    var shiftDay = office.Opens > office.Closes && time < office.Closes
                        ? local.Date.PlusDays(-1) : local.Date;
                    if (!time.IsBetween(office.Opens, office.Closes) ||
                        !office.WorkingDays.Contains((int)shiftDay.DayOfWeek)) outside++;
                }
                Assert.Equal(outside, slot.Local[index].OutsideMinutes);
            }
        }
    }
}
