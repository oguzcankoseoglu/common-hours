using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CommonHours.Core;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CommonHours.Tests;

public sealed class ApiTests(WebApplicationFactory<Program> host) : IClassFixture<WebApplicationFactory<Program>>
{
    private static PlanRequest Request() => new(new(2026, 3, 10), 30, [
        new("America/New_York", new(9, 0), new(17, 0), [1, 2, 3, 4, 5]),
        new("Europe/Berlin", new(9, 0), new(17, 0), [1, 2, 3, 4, 5])
    ]);

    [Fact]
    public async Task Plan_and_calendar_refer_to_the_same_instant_across_a_partial_DST_change()
    {
        using var client = host.CreateClient();
        var request = Request();
        using var response = await client.PostAsJsonAsync("/api/v1/plan", request);
        response.EnsureSuccessStatusCode();
        var plan = await response.Content.ReadFromJsonAsync<DayPlan>();
        Assert.NotNull(plan);
        Assert.Equal(11, plan.SharedStarts);
        var selected = plan.Slots[plan.BestIndex];
        Assert.Equal(TimeSpan.FromHours(-4), selected.Local[0].Start.Offset);
        Assert.Equal(TimeSpan.FromHours(1), selected.Local[1].Start.Offset);

        using var calendar = await client.PostAsJsonAsync("/api/v1/calendar",
            new { plan = request, slotIndex = plan.BestIndex, title = "Berlin, New York" });
        calendar.EnsureSuccessStatusCode();
        Assert.Equal("text/calendar", calendar.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", calendar.Content.Headers.ContentDisposition!.DispositionType);
        var ics = await calendar.Content.ReadAsStringAsync();
        Assert.Contains($"DTSTART:{selected.StartUtc:yyyyMMdd'T'HHmmss'Z'}\r\n", ics);
        Assert.Contains($"DTEND:{selected.EndUtc:yyyyMMdd'T'HHmmss'Z'}\r\n", ics);
        Assert.Contains("SUMMARY:Berlin\\, New York\r\n", ics);
    }

    [Fact]
    public async Task Validation_returns_all_bad_fields_as_problem_details()
    {
        var request = Request() with { DurationMinutes = 19 };
        request.Offices[1] = request.Offices[1] with { Zone = "Berlin", WorkingDays = [3, 3] };
        using var client = host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/plan", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        foreach (var key in new[] { "durationMinutes", "offices[1].zone", "offices[1].workingDays" })
            Assert.True(errors.TryGetProperty(key, out _), key);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("""{"date":"2026-03-10","durationMinutes":15,"offices":[null,null]}""")]
    [InlineData("""{"date":"2026-03-10","durationMinutes":15,"offices":null}""")]
    public async Task Missing_or_malformed_requests_do_not_reach_the_scheduler(string body)
    {
        using var client = host.CreateClient();
        using var response = await client.PostAsync("/api/v1/plan",
            new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(-1, "Review")]
    [InlineData(96, "Review")]
    [InlineData(null, "Review")]
    [InlineData(1, "Meeting\r\nATTENDEE:example")]
    [InlineData(0, " ")]
    [InlineData(0, "Two\u2028lines")]
    [InlineData(0, "Meeting\u202Etitle")]
    public async Task Calendar_rejects_nonexistent_slots_and_invalid_event_titles(int? index, string title)
    {
        using var client = host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/calendar", new { plan = Request(), slotIndex = index, title });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData("durationMinutes")]
    [InlineData("unlisted")]
    public async Task Duplicate_and_unknown_JSON_fields_are_rejected(string field)
    {
        var request = JsonSerializer.Serialize(Request(), JsonSerializerOptions.Web);
        var body = request[..^1] + ",\"" + field + "\": 60}";
        using var client = host.CreateClient();
        using var response = await client.PostAsync("/api/v1/plan",
            new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Calendar_output_is_private_and_the_client_only_loads_its_own_code()
    {
        using var client = host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/calendar",
            new { plan = Request(), slotIndex = 0, title = "打ち合わせ · لقاء · Köln" });
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        string policy = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Contains("script-src 'self' 'wasm-unsafe-eval';", policy);
        Assert.DoesNotContain("'unsafe-eval'", policy);
    }

    [Fact]
    public async Task Discovery_endpoints_describe_the_planner()
    {
        using var client = host.CreateClient();
        var health = await client.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        var zones = await client.GetFromJsonAsync<JsonElement>("/api/v1/zones");
        Assert.Equal(Planner.DatabaseVersion, zones.GetProperty("version").GetString());
        Assert.Contains("Asia/Kathmandu", zones.GetProperty("zones").Deserialize<string[]>()!);
        var spec = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = spec.GetProperty("paths");
        foreach (var endpoint in new[] { "plan", "calendar", "zones" })
            Assert.True(paths.TryGetProperty("/api/v1/" + endpoint, out _));
    }
}
