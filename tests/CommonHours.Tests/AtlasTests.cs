using CommonHours.Web;

namespace CommonHours.Tests;

public sealed class AtlasTests
{
    // Independent fixtures from D3's Winkel Tripel projection in tools/atlas.
    [Theory]
    [InlineData(0, 0, 430, 260)]
    [InlineData(13.3833, 52.5167, 455.02, 113.22)]
    [InlineData(-74.006, 40.7128, 279.8, 142.8)]
    [InlineData(180, 90, 590, 8.67)]
    [InlineData(85.316667, 27.716667, 614.82, 179.05)]
    public void Pins_align_with_the_base_map(double lon, double lat, double x, double y)
    {
        var location = Atlas.Project(lon, lat);
        Assert.Equal(x, location.X, 2);
        Assert.Equal(y, location.Y, 2);
    }

    [Fact]
    public void Zones_resolve_without_inventing_a_location_for_a_fixed_offset()
    {
        Assert.NotNull(Atlas.Locate("Europe/Berlin"));
        Assert.Equal(Atlas.Locate("America/New_York"), Atlas.Locate("US/Eastern"));
        Assert.Null(Atlas.Locate("Etc/GMT+7"));
        Assert.Null(Atlas.Locate("No such zone"));
    }

    [Fact]
    public void Shading_tracks_the_instant_across_solstices_and_offsets()
    {
        var noon = new DateTimeOffset(2027, 6, 21, 12, 0, 0, TimeSpan.Zero);
        Assert.InRange(Atlas.Sun(noon).Declination, 23.2, 23.6);
        Assert.InRange(Atlas.Sun(noon.AddMonths(6)).Declination, -23.6, -23.2);
        Assert.InRange(Atlas.Sun(noon).Longitude, -1.0, 1.0);
        Assert.InRange(Atlas.Sun(noon.AddHours(-6)).Longitude, 89.0, 91.0);
        var path = Atlas.NightPath(noon);
        Assert.Equal(path, Atlas.NightPath(noon.ToOffset(TimeSpan.FromMinutes(345))));
        Assert.NotEqual(path, Atlas.NightPath(noon.AddMinutes(15)));
        Assert.StartsWith("M", path);
        Assert.EndsWith("Z", path);
        Assert.DoesNotContain("NaN", path);
    }
}
