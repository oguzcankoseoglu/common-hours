using System.Globalization;

namespace CommonHours.Core;

/// <summary>Compact, versioned URL fragment. It contains only the visible scheduling inputs.</summary>
public static class PlanLink
{
    public static string Encode(PlanRequest request, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= Planner.Plan(request).Slots.Length)
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        var offices = request.Offices.Select(o =>
            FormattableString.Invariant($"{o.Zone},{o.Opens:HHmm},{o.Closes:HHmm},{string.Concat(o.WorkingDays.Order())}"));
        return FormattableString.Invariant($"#v1;{request.Date:yyyy-MM-dd};{request.DurationMinutes};{slotIndex};{string.Join(';', offices)}");
    }

    public static bool TryDecode(string fragment, out PlanRequest? request, out int slotIndex)
    {
        request = null;
        slotIndex = 0;
        if (fragment.Length > 1500 || !fragment.StartsWith("#v1;", StringComparison.Ordinal)) return false;
        var parts = Uri.UnescapeDataString(fragment).Split(';');
        var culture = CultureInfo.InvariantCulture;
        if (parts.Length < 6 || parts.Length > 4 + Planner.MaximumOffices ||
            !DateOnly.TryParseExact(parts[1], "yyyy-MM-dd", culture, DateTimeStyles.None, out var date) ||
            !int.TryParse(parts[2], NumberStyles.None, culture, out var duration) ||
            !int.TryParse(parts[3], NumberStyles.None, culture, out var index)) return false;

        var offices = new List<Office>();
        foreach (var item in parts[4..])
        {
            var fields = item.Split(',');
            if (fields.Length != 4 ||
                !TimeOnly.TryParseExact(fields[1], "HHmm", culture, DateTimeStyles.None, out var opens) ||
                !TimeOnly.TryParseExact(fields[2], "HHmm", culture, DateTimeStyles.None, out var closes) ||
                fields[3].Length is < 1 or > 7 || fields[3].Any(c => c is < '1' or > '7')) return false;
            offices.Add(new Office(fields[0], opens, closes, fields[3].Select(c => c - '0').ToArray()));
        }

        var candidate = new PlanRequest(date, duration, offices.ToArray());
        try
        {
            if (index >= Planner.Plan(candidate).Slots.Length) return false;
        }
        catch (PlanException) { return false; }
        request = candidate;
        slotIndex = index;
        return true;
    }
}
