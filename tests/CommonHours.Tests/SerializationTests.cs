using System.Text;
using CommonHours.Core;

namespace CommonHours.Tests;

public sealed class SerializationTests
{
    private static PlanRequest Request() => new(new(2026, 11, 1), 45, [
        new("America/New_York", new(1, 0), new(3, 0), [7]),
        new("Asia/Kathmandu", new(8, 0), new(19, 0), [1, 5, 6, 7])
    ]);

    [Fact]
    public void Shared_link_keeps_the_second_appearance_of_the_same_local_time()
    {
        var request = Request();
        var plan = Planner.Plan(request);
        var index = Array.FindLastIndex(plan.Slots, slot => slot.Local[0].Start.TimeOfDay == TimeSpan.FromHours(1.5));
        var fragment = PlanLink.Encode(request, index);
        Assert.True(PlanLink.TryDecode(fragment, out var decoded, out var slotIndex));
        Assert.NotNull(decoded);
        var result = Planner.Plan(decoded);
        Assert.Equal(index, slotIndex);
        Assert.Equal(plan.Slots[index].StartUtc, result.Slots[slotIndex].StartUtc);
        Assert.Equal(TimeSpan.FromHours(-5), result.Slots[slotIndex].Local[0].Start.Offset);
        Assert.Equal(fragment, PlanLink.Encode(decoded, slotIndex));
    }

    [Theory]
    [InlineData("#v2;2026-08-03;30;1;UTC,0800,1700,12345;Etc/UTC,0800,1700,12345")]
    [InlineData("#v1;2026-08-03;30;1;UTC,0800,1700,12345")]
    [InlineData("#v1;2026-08-03;30;-5;UTC,0800,1700,12345;Etc/UTC,0800,1700,12345")]
    [InlineData("#v1;2026-08-03;30;96;UTC,0800,1700,12345;Etc/UTC,0800,1700,12345")]
    [InlineData("#v1;2026-08-03;30;10;UTC,0800,1700,12345;Unknown/Zone,0800,1700,12345")]
    [InlineData("#v1;2026-08-03;30;10;UTC,0800,1700,12345;UTC,1234,1234,1")]
    [InlineData("#v1;2026-08-03;30;10;UTC,0800,1700,11;UTC,0900,1530,6")]
    [InlineData("#v1;2026-08-03;30;10;UTC,0800,1700,12345;UTC,0900,1530,0")]
    public void Invalid_links_never_produce_a_partial_plan(string fragment)
    {
        Assert.False(PlanLink.TryDecode(fragment, out var plan, out var index));
        Assert.Null(plan);
        Assert.Equal(0, index);
    }

    [Fact]
    public void Calendar_lines_fold_by_utf8_bytes_and_preserve_turkish_and_japanese_text()
    {
        var slot = Planner.Plan(Request()).Slots[10];
        var title = "İstanbul; 東京, München\\New York " + string.Concat(Enumerable.Repeat("🎻", 33));
        var text = CalendarFile.Render(slot, title, DateTimeOffset.UnixEpoch, Guid.Empty);
        var unfolded = text.Replace("\r\n ", "");
        Assert.Contains("DTSTAMP:19700101T000000Z\r\n", unfolded);
        Assert.Contains("SUMMARY:İstanbul\\; 東京\\, München\\\\New York " + string.Concat(Enumerable.Repeat("🎻", 33)), unfolded);
        Assert.EndsWith("END:VCALENDAR\r\n", text);
        Assert.All(text.Split("\r\n"), line => Assert.InRange(Encoding.UTF8.GetByteCount(line), 0, 75));
    }
}
