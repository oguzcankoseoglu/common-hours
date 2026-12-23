using System.Globalization;
using System.Text;

namespace CommonHours.Core;

/// <summary>A single UTC VEVENT. Consumers render it in their own time zone.</summary>
public static class CalendarFile
{
    public static string Render(Slot slot, string title, DateTimeOffset created, Guid id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (title.Length > 120 || title.Any(InvalidTitleCharacter))
            throw new ArgumentException("Use a single-line title of at most 120 characters.", nameof(title));

        var escaped = title.Trim().Replace("\\", "\\\\").Replace(",", "\\,").Replace(";", "\\;");
        return string.Join("\r\n",
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//Common Hours//Time Planner//EN",
            "CALSCALE:GREGORIAN",
            "BEGIN:VEVENT",
            $"UID:{id:D}@commonhours.local",
            $"DTSTAMP:{Stamp(created)}",
            $"DTSTART:{Stamp(slot.StartUtc)}",
            $"DTEND:{Stamp(slot.EndUtc)}",
            Fold("SUMMARY:" + escaped),
            "END:VEVENT",
            "END:VCALENDAR", "");
    }

    // A title remains one logical line. Keep international scripts, emoji and
    // normal right-to-left text while rejecting explicit bidi overrides.
    private static bool InvalidTitleCharacter(char c) => char.IsControl(c) ||
        c is '\u2028' or '\u2029' or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069';

    private static string Stamp(DateTimeOffset date) =>
        date.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    // RFC 5545 limits physical lines to 75 octets, including continuation whitespace.
    private static string Fold(string line)
    {
        var result = new StringBuilder();
        var bytes = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (bytes + rune.Utf8SequenceLength > 75)
            {
                result.Append("\r\n ");
                bytes = 1;
            }
            result.Append(rune.ToString());
            bytes += rune.Utf8SequenceLength;
        }
        return result.ToString();
    }
}
