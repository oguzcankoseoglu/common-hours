using System.Globalization;
using CommonHours.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using NodaTime;

namespace CommonHours.Web;

public partial class App : ComponentBase
{
    [Inject] private IJSRuntime Browser { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private Words words = new("en", false);
    private LocationEditor editor = null!;
    private PlanRequest request = null!;
    private DayPlan day = null!;
    private int selected;
    private string? notice;
    private string? manualLink;
    private string eventTitle = "";
    private string? eventError;
    private bool ready;
    private bool showWorld;
    private bool revealStart;
    private int[] starts = [];
    private HashSet<DateTime> folds = [];
    private Slot Meeting => day.Slots[selected];
    private IReadOnlyList<Office> Offices => request.Offices;
    private string Reference => PlaceNames.City(request.Offices[0].Zone);
    private DateOnly Today => LocalDateOf(DateTimeOffset.UtcNow, request.Offices[0].Zone);

    private string T(string en, string de, string tr) => words.T(en, de, tr);

    protected override async Task OnInitializedAsync()
    {
        var language = (await Browser.InvokeAsync<string>("commonHours.language")).Split('-')[0];
        await ChangeLanguage(language);
        var zone = await Browser.InvokeAsync<string?>("commonHours.zone");
        var fragment = new Uri(Navigation.Uri).Fragment;
        if (PlanLink.TryDecode(fragment, out var saved, out var index) && saved is not null)
        {
            Apply(saved);
            Select(index);
        }
        else
        {
            // Use an example with real overlap even when the browser reports UTC.
            string home = zone is not (null or "UTC" or "Etc/UTC" or "GMT") && Planner.ZoneIds.Contains(zone)
                ? zone : "Europe/Berlin";
            var start = LocalDateOf(DateTimeOffset.UtcNow, home);
            var zones = new[] { home, "America/New_York", "Europe/London", "Europe/Berlin" }.Distinct().Take(3);
            var offices = zones.Select(z => new Office(z, new(9, 0), new(17, 0), [1, 2, 3, 4, 5])).ToArray();
            Apply(new(start, 30, offices));
            if (!day.Slots.Any(s => s.FitsEveryone && s.StartUtc >= DateTimeOffset.UtcNow))
                FindNextDay(silent: true);
            if (fragment.Length > 0)
                notice = T("This link is incomplete. Showing a new plan.", "Der Link ist unvollständig. Neuer Plan geöffnet.",
                    "Bağlantı eksik. Yeni bir plan açıldı.");
        }
        ready = true;
    }

    private static DateOnly LocalDateOf(DateTimeOffset instant, string zone) =>
        Instant.FromDateTimeOffset(instant).InZone(DateTimeZoneProviders.Tzdb[zone]).Date.ToDateOnly();

    private async Task ChangeLanguage(string? language)
    {
        words = words with { Code = language is "tr" or "de" ? language : "en" };
        notice = null;
        await Browser.InvokeVoidAsync("commonHours.setLanguage", words.Code);
    }

    private bool Apply(PlanRequest next, bool preserveMeeting = false)
    {
        try
        {
            var nextDay = Planner.Plan(next);
            var index = preserveMeeting ? Array.FindIndex(nextDay.Slots, s => s.StartUtc == Meeting.StartUtc) : -1;
            request = next;
            day = nextDay;
            starts = Enumerable.Range(0, day.Slots.Length).Where(i => day.Slots[i].FitsEveryone).ToArray();
            folds = day.Slots.GroupBy(s => s.Local[0].Start.DateTime)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
            Select(index < 0 ? RecommendedIndex : index);
            return true;
        }
        catch (PlanException)
        {
            notice = T("Check the date and working hours. This local date may have been skipped.",
                "Datum und Arbeitszeiten prüfen. Der Tag kann lokal übersprungen worden sein.",
                "Tarihi ve çalışma saatlerini kontrol edin. Bu yerel tarih atlanmış olabilir.");
            return false;
        }
    }

    private int RecommendedIndex
    {
        get
        {
            if (request.Date == Today && day.Slots[day.BestIndex].StartUtc < DateTimeOffset.UtcNow)
            {
                var next = Array.FindIndex(day.Slots, slot => slot.FitsEveryone && slot.StartUtc >= DateTimeOffset.UtcNow);
                if (next >= 0) return next;
            }
            return day.BestIndex;
        }
    }

    private void Select(int index)
    {
        selected = Math.Clamp(index, 0, day.Slots.Length - 1);
        revealStart = true;
        notice = manualLink = null;
    }

    private void Move(int delta) => Select(selected + delta);
    private void ResetTime() => Select(RecommendedIndex);
    private void Scrub(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out int value)) Select(value);
    }

    private void SetDate(ChangeEventArgs args)
    {
        if (DateOnly.TryParseExact(args.Value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) && date.Year is >= 2000 and <= 2099)
            Apply(request with { Date = date });
        else
            notice = T("Use a date from 2000 to 2099.", "Ein Datum von 2000 bis 2099 wählen.", "2000–2099 arasında bir tarih seçin.");
    }

    private void MoveDay(int direction)
    {
        var date = request.Date.AddDays(direction);
        if (date.Year is < 2000 or > 2099) return;
        // Civil dates can disappear at the international date line.
        if (!Apply(request with { Date = date })) Apply(request with { Date = date.AddDays(direction) });
    }

    private void UpdateOffices(Office[] offices)
    {
        bool changedReference = offices[0].Zone != Offices[0].Zone;
        var date = changedReference ? LocalDateOf(Meeting.StartUtc, offices[0].Zone) : request.Date;
        Apply(request with { Offices = offices, Date = date }, preserveMeeting: changedReference);
    }

    private void FindNextDay(bool silent = false)
    {
        for (int i = 1; i <= 14; i++)
        {
            var date = request.Date.AddDays(i);
            if (date.Year > 2099) break;
            var next = request with { Date = date };
            try
            {
                if (Planner.Plan(next).SharedStarts > 0)
                {
                    Apply(next);
                    return;
                }
            }
            catch (PlanException) { /* A day can be absent in the reference zone. */ }
        }
        if (!silent)
            notice = T("No shared time in the next 14 days. Try a shorter meeting or change a shift.",
                "In den nächsten 14 Tagen gibt es keine Überschneidung. Termin verkürzen oder Arbeitszeiten ändern.",
                "Önümüzdeki 14 günde ortak zaman yok. Süreyi kısaltın veya çalışma saatlerini değiştirin.");
    }

    private string DisplayRange(LocalMeeting local) => words.Format(local.Start) + " – " + words.Format(local.End);
    private string DayLabel(LocalMeeting local)
    {
        var label = words.ShortDate(local.Start) + " · " + Words.Offset(local.Start.Offset);
        if (local.Start.Date != local.End.Date)
            label += " → " + words.ShortDate(local.End);
        if (local.Start.Offset != local.End.Offset)
            label += " → " + Words.Offset(local.End.Offset);
        return label;
    }

    private static string Percent(double value) => (value * 100).ToString("0.####", CultureInfo.InvariantCulture) + "%";
    private string Track(int start, int end) =>
        $"left:{Percent((double)start / day.DayMinutes)};width:{Percent((double)(end - start) / day.DayMinutes)}";
    private string CursorStyle => Track(selected * Planner.StepMinutes,
        Math.Min(day.DayMinutes, selected * Planner.StepMinutes + request.DurationMinutes));

    private IEnumerable<(double Fraction, string Label, bool Open, bool Secondary)> HourMarks(int row)
    {
        // Every third elapsed hour, even on a short day. Read the local clock at the
        // sampled instant so half-hour offsets and daylight-saving transitions survive.
        for (int i = 0; i < day.Slots.Length - 5; i += 12)
        {
            var time = day.Slots[i].Local[row].Start;
            var minute = i * Planner.StepMinutes;
            var open = day.Timelines[row].Work.Any(w => minute >= w.From && minute < w.Until);
            var pattern = (words.TwelveHour ? "h" : "HH") + (time.Minute == 0 ? "" : ":mm") + (words.TwelveHour ? "tt" : "");
            var label = time.ToString(pattern, CultureInfo.InvariantCulture).Replace("AM", "a").Replace("PM", "p");
            yield return ((double)minute / day.DayMinutes, label, open, i % 24 != 0);
        }
    }

    private string Summary(Slot slot) => string.Join(" · ", Offices.Select((office, index) =>
        PlaceNames.City(office.Zone) + " " + words.Format(slot.Local[index].Start) + " " + Words.Offset(slot.Local[index].Start.Offset)));

    private void Jump(int direction)
    {
        int position = direction > 0 ? Array.FindIndex(starts, n => n > selected)
            : Array.FindLastIndex(starts, n => n < selected);
        if (position >= 0) Select(starts[position]);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!revealStart || !ready) return;
        revealStart = false;
        if (starts.Length > 0 && Meeting.FitsEveryone)
            await Browser.InvokeVoidAsync("commonHours.revealStart");
    }

    private async Task OpenWorld()
    {
        showWorld = true;
        await Browser.InvokeVoidAsync("commonHours.show", "world");
    }

    private async Task CloseWorld()
    {
        showWorld = false;
        await Browser.InvokeVoidAsync("commonHours.close", "world");
    }

    private async Task Copy()
    {
        var url = Navigation.Uri.Split('#')[0] + PlanLink.Encode(request, selected);
        try
        {
            await Browser.InvokeVoidAsync("commonHours.copy", url);
            notice = T("Link copied. It includes the date, locations and hours.",
                "Link mit Datum, Orten und Zeiten kopiert.", "Tarih, konum ve saatleri içeren bağlantı kopyalandı.");
        }
        catch (JSException)
        {
            manualLink = url;
            notice = T("Copy this link to share the plan.", "Diesen Link zum Teilen kopieren.", "Planı paylaşmak için bu bağlantıyı kopyalayın.");
        }
    }

    private async Task Calendar()
    {
        eventTitle = T("Team meeting", "Teambesprechung", "Ekip toplantısı");
        eventError = null;
        await Browser.InvokeVoidAsync("commonHours.show", "calendar");
    }

    private async Task Download()
    {
        try
        {
            string ics = CalendarFile.Render(Meeting, eventTitle, DateTimeOffset.UtcNow, Guid.NewGuid());
            await Browser.InvokeVoidAsync("commonHours.download", ics);
            await Browser.InvokeVoidAsync("commonHours.close", "calendar");
            notice = T("Calendar file ready. Open it to add the meeting.",
                "Kalenderdatei zum Import öffnen.", "Toplantıyı eklemek için takvim dosyasını açın.");
        }
        catch (ArgumentException)
        {
            eventError = T("Enter a title of 1–120 characters.", "Titel mit 1–120 Zeichen eingeben.", "1–120 karakterlik bir başlık girin.");
        }
    }

    private async Task CloseCalendar() => await Browser.InvokeVoidAsync("commonHours.close", "calendar");
}
