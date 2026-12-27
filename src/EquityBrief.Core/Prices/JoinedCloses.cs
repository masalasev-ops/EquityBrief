namespace EquityBrief.Core.Prices;

// A fund's or an index's closes off two stored tables as one series: the long pull's to its last session, then the nights' own after
// it. The provider moves a fund's past closes at each dividend, so the nights' own are moved to the long pull's scale at the newest
// session both hold, and a return over the join is the fund's own. Closes that share no session follow as they are stored, and where
// one table holds none the other stands alone.
public static class JoinedCloses
{
    public static IReadOnlyList<(DateOnly Session, decimal Close)> Of(
        IReadOnlyList<(DateOnly Session, decimal Close)> older,
        IReadOnlyList<(DateOnly Session, decimal Close)> newer)
    {
        if (older.Count == 0 || newer.Count == 0)
        {
            return older.Count == 0 ? newer : older;
        }

        var last = older[^1].Session;
        var held = older.ToDictionary(one => one.Session, one => one.Close);
        var both = newer.Where(one => one.Close > 0m && held.GetValueOrDefault(one.Session) > 0m).OrderBy(one => one.Session).ToArray();
        var scale = both.Length == 0 ? 1m : held[both[^1].Session] / both[^1].Close;

        return [.. older, .. newer.Where(one => one.Session > last).Select(one => (one.Session, one.Close * scale))];
    }
}
