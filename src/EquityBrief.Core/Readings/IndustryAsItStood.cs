namespace EquityBrief.Core.Readings;

// One industry a stock stood in from a day until the next one named.
public sealed record IndustryFrom(DateOnly From, string Industry);

// Each stock's industry as it stood on a session. To the last of the funds' older schedules, 2018-09-30, it is the heading the
// stock was filed under at each quarter end; from the day after it the GICS industry the provider files; and from the nights
// that store one, the industry each night stored, so a stock moved between industries reads each on its own days.
// see: A stock's industry as it stood is the funds' schedules' heading to 2018-09-30 and the provider's GICS industry after it
public static class IndustryAsItStood
{
    // The last quarter end a fund's schedule named an industry at.
    public static DateOnly SchedulesEnd { get; } = new(2018, 9, 30);

    // A stock's industries in order of the day each began, a name standing once while it does not change.
    public static IReadOnlyList<IndustryFrom> Of(IEnumerable<(DateOnly Period, string Heading)> schedules, string? filed, IEnumerable<(DateOnly Night, string Industry)> nights)
    {
        var rows = schedules.Select(one => new IndustryFrom(one.Period, one.Heading))
            .Concat(filed is null ? [] : [new IndustryFrom(SchedulesEnd.AddDays(1), filed)])
            .Concat(nights.Select(one => new IndustryFrom(one.Night, one.Industry)))
            .OrderBy(one => one.From);
        var kept = new List<IndustryFrom>();

        foreach (var row in rows)
        {
            if (kept.Count == 0 || !string.Equals(kept[^1].Industry, row.Industry, StringComparison.Ordinal))
            {
                kept.Add(row);
            }
        }

        return kept;
    }

    // The industry a stock stood in on a session: the last that had begun, or its first before any had, since the first
    // schedule after a stock joined names it; none where none is held.
    public static string? On(IReadOnlyList<IndustryFrom> industries, DateOnly session)
    {
        var stood = industries.Count > 0 ? industries[0].Industry : null;

        foreach (var row in industries)
        {
            if (row.From > session)
            {
                break;
            }

            stood = row.Industry;
        }

        return stood;
    }
}
