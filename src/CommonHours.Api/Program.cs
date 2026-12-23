using System.Text;
using CommonHours.Core;
using Microsoft.AspNetCore.Http.HttpResults;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.RespectRequiredConstructorParameters = true);
// Use the same 400 response for JSON binding errors in development and production.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32 * 1024);

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseBlazorFrameworkFiles();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).ExcludeFromDescription();

var api = app.MapGroup("/api/v1");
api.MapGet("/zones", () => new { version = Planner.DatabaseVersion, zones = Planner.ZoneIds })
    .WithSummary("List available IANA zone IDs and the bundled TZDB version.");
api.MapPost("/plan", GetPlan)
    .WithSummary("Rank meeting starts on the first office's local date.")
    .WithDescription("ISO weekdays start at 1 for Monday. A closing time before opening means an overnight shift. " +
                     "Slots are ordered by UTC, with a zero-based bestIndex. Work spans are elapsed minutes since dayStartUtc.");
api.MapPost("/calendar", GetCalendar)
    .WithSummary("Download the selected start as a one-off iCalendar event.")
    .Produces(StatusCodes.Status200OK, contentType: "text/calendar");
app.Run();

static Results<Ok<DayPlan>, ValidationProblem> GetPlan(PlanRequest request)
{
    try { return TypedResults.Ok(Planner.Plan(request)); }
    catch (PlanException ex) { return TypedResults.ValidationProblem(new Dictionary<string, string[]>(ex.Errors)); }
}

static Results<FileContentHttpResult, ValidationProblem> GetCalendar(CalendarRequest input, TimeProvider clock)
{
    if (input.Plan is null)
        return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["plan"] = ["Supply a plan."] });
    try
    {
        var plan = Planner.Plan(input.Plan);
        if (input.SlotIndex is not int index || index < 0 || index >= plan.Slots.Length)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["slotIndex"] = ["Choose an existing slot."] });
        var content = CalendarFile.Render(plan.Slots[index], input.Title, clock.GetUtcNow(), Guid.NewGuid());
        return TypedResults.File(Encoding.UTF8.GetBytes(content), "text/calendar; charset=utf-8", "meeting.ics");
    }
    catch (PlanException ex) { return TypedResults.ValidationProblem(new Dictionary<string, string[]>(ex.Errors)); }
    catch (ArgumentException)
    {
        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            { ["title"] = ["Use a single-line title of 1–120 characters."] });
    }
}

public sealed record CalendarRequest(PlanRequest Plan, int? SlotIndex, string Title);

public partial class Program;
