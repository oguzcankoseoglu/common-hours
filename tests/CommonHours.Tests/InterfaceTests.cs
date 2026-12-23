using CommonHours.Web;

namespace CommonHours.Tests;

public sealed class InterfaceTests
{
    [Theory]
    [InlineData("Munich", "Europe/Berlin")]
    [InlineData("München", "Europe/Berlin")]
    [InlineData("İstanbul", "Europe/Istanbul")]
    [InlineData("Calcutta", "Asia/Kolkata")]
    [InlineData("San Francisco", "America/Los_Angeles")]
    [InlineData("Sao Paulo", "America/Sao_Paulo")]
    [InlineData("New York", "America/New_York")]
    [InlineData("Tokyo", "Asia/Tokyo")]
    public void Search_shows_the_expected_zone_first(string text, string expected) =>
        Assert.Equal(expected, PlaceNames.Find(text).First());

    [Fact]
    public void Localized_day_names_follow_iso_order()
    {
        Assert.Equal("Mon–Fri", new Words("en", false).WorkDays([2, 1, 4, 3, 5]));
        Assert.Equal("Mo–Fr", new Words("de", false).WorkDays([1, 2, 3, 4, 5]));
        Assert.Equal("Pzt–Cum", new Words("tr", false).WorkDays([1, 2, 3, 4, 5]));
        Assert.Equal("UTC+5:45", Words.Offset(TimeSpan.FromMinutes(345)));
        Assert.Equal("UTC−3:30", Words.Offset(TimeSpan.FromMinutes(-210)));
    }

    [Fact]
    public void Clock_style_and_language_are_independent()
    {
        var words = new Words("de", true);
        Assert.Equal("10:00 PM–6:00 AM (+1)", words.Hours(new(22, 0), new(6, 0)));
        Assert.Equal("22:00–06:00 (+1)", (words with { TwelveHour = false }).Hours(new(22, 0), new(6, 0)));
    }
}
