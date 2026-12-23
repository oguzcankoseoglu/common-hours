using System.Globalization;
using System.Text;
using CommonHours.Core;

namespace CommonHours.Web;

/// <summary>Local aliases are search hints. The shared link always uses an IANA zone ID.</summary>
public static class PlaceNames
{
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["Europe/Berlin"] = "Germany Deutschland Munich München Hamburg Frankfurt Cologne Köln Stuttgart Düsseldorf",
        ["Europe/Istanbul"] = "İstanbul Türkiye Turkey Ankara İzmir Antalya Bursa",
        ["Europe/London"] = "England Londra UK United Kingdom Edinburgh Manchester Cardiff Belfast",
        ["Europe/Lisbon"] = "Portugal Porto",
        ["Europe/Madrid"] = "Spain España Barcelona Valencia",
        ["Europe/Paris"] = "France Lyon Marseille",
        ["Europe/Rome"] = "Italy Italia Milan Milano Roma",
        ["Europe/Kyiv"] = "Kiev Ukraine",
        ["Europe/Zurich"] = "Switzerland Zürich Geneva",
        ["Europe/Amsterdam"] = "Netherlands Rotterdam",
        ["Europe/Warsaw"] = "Poland Warsaw Warszawa Kraków",
        ["Asia/Tokyo"] = "Japan Tokio Osaka Kyoto 東京",
        ["Asia/Kolkata"] = "India Bangalore Bengaluru New Delhi Mumbai Chennai Hyderabad Pune Calcutta",
        ["Asia/Shanghai"] = "China Beijing Shenzhen Guangzhou",
        ["Asia/Taipei"] = "Taiwan",
        ["Asia/Seoul"] = "South Korea 서울",
        ["Asia/Dubai"] = "UAE Abu Dhabi",
        ["Asia/Kathmandu"] = "Nepal Katmandu",
        ["Asia/Bangkok"] = "Thailand",
        ["America/New_York"] = "US USA Eastern ET NYC Boston Washington DC Miami Atlanta Philadelphia",
        ["America/Los_Angeles"] = "US USA Pacific PT San Francisco Seattle Las Vegas San Diego Portland California",
        ["America/Chicago"] = "US USA Central CT Dallas Houston Austin Minneapolis",
        ["America/Denver"] = "US USA Mountain MT Salt Lake City",
        ["America/Toronto"] = "Canada Montréal Ottawa",
        ["America/Vancouver"] = "Canada British Columbia",
        ["America/Sao_Paulo"] = "Brasil Brazil São Paulo Rio de Janeiro",
        ["America/Mexico_City"] = "México Ciudad de México",
        ["Australia/Sydney"] = "Australia NSW Canberra",
        ["Pacific/Auckland"] = "New Zealand Wellington"
    };

    private static readonly string[] Popular =
    [
        "UTC", "Europe/London", "Europe/Berlin", "Europe/Istanbul", "America/New_York",
        "America/Los_Angeles", "America/Sao_Paulo", "Asia/Kolkata", "Asia/Tokyo", "Australia/Sydney"
    ];

    private static readonly (string Zone, string Search)[] Index = Planner.ZoneIds
        .Select(zone => (zone, Normalized(zone + " " + Aliases.GetValueOrDefault(zone))))
        .ToArray();

    public static string City(string zone) => zone switch
    {
        "Europe/Istanbul" or "Asia/Istanbul" => "İstanbul",
        "America/Sao_Paulo" => "São Paulo",
        "Europe/Zurich" => "Zürich",
        _ => zone.Split('/')[^1].Replace('_', ' ')
    };

    public static IEnumerable<string> Find(string query)
    {
        var key = Normalized(query.Trim());
        if (key.Length == 0) return Popular;
        return Index.Where(item => item.Search.Contains(key, StringComparison.Ordinal))
            .OrderByDescending(item => Aliases.ContainsKey(item.Zone))
            .ThenByDescending(item => string.Equals(item.Zone, query, StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => item.Zone, StringComparer.Ordinal).Select(item => item.Zone);
    }

    private static string Normalized(string value) =>
        new(value.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
            .Select(char.ToLowerInvariant).ToArray());
}
