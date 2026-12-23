using System.Globalization;

namespace CommonHours.Web;

/// <summary>Keep text, clock notation and the local calendar independent of the scheduling engine.</summary>
public sealed record Words(string Code, bool TwelveHour)
{
    public CultureInfo Culture => CultureInfo.GetCultureInfo(Code switch
    {
        "de" => "de-DE",
        "tr" => "tr-TR",
        _ => "en-GB"
    });

    public string T(string en, string de, string tr) => Code switch { "de" => de, "tr" => tr, _ => en };

    public string Format(TimeOnly time) => time.ToString(TwelveHour ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture);
    public string Format(DateTimeOffset time) => Format(TimeOnly.FromTimeSpan(time.TimeOfDay));
    public string Date(DateOnly date) => date.ToString("ddd, d MMM yyyy", Culture);
    public string ShortDate(DateTimeOffset date) => date.ToString("ddd, d MMM", Culture);
    public string Day(int iso) => Culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(iso % 7)).TrimEnd('.');
    public string Duration(int minutes) => $"{minutes} " + T("min", "Min.", "dk");
    public string Hours(TimeOnly opens, TimeOnly closes) => $"{Format(opens)}–{Format(closes)}" +
        (closes < opens ? " (+1)" : "");
    public string WorkDays(int[] days) => days.Order().ToArray() switch
    {
        [1, 2, 3, 4, 5] => Day(1) + "–" + Day(5),
        [1, 2, 3, 4, 5, 6, 7] => T("Every day", "Täglich", "Her gün"),
        var selected => string.Join(", ", selected.Select(Day))
    };
    public static string Offset(TimeSpan offset)
    {
        if (offset == TimeSpan.Zero) return "UTC";
        return $"UTC{(offset < TimeSpan.Zero ? "−" : "+")}{offset.Duration().Hours}" +
            (offset.Minutes == 0 ? "" : $":{Math.Abs(offset.Minutes):00}");
    }
}
