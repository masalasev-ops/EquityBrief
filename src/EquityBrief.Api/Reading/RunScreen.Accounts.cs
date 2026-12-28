using EquityBrief.Core.Families;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What the Run page counts of the strategies' trades, off their accounts and the one record of each order and nowhere else, so that it
// gives each strategy the day, the trades and the holdings Accounts gives it.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public static partial class RunScreen
{
    // Whether a family's rows on an index are of the rule Fundamentals replaced, which no strategy runs: it has no row and is in no count.
    public static bool OfTheEarlierRule(string index, string family) =>
        family == FundamentalsRule.Name && RunningSettings.From(index, ImprovingRule.Name) is not null;

    // Each running strategy's row as its account stands, one whose settings began after the night listing nothing and counting nothing;
    // a provisional setup's as its list counts it.
    public static IReadOnlyList<FamilyRunRow> OfTheAccounts(IReadOnlyList<FamilyRunRow> rows, string index, DateOnly night, IndexStandings? standings) =>
    [
        .. rows.Where(row => !OfTheEarlierRule(index, row.Family)).Select(row =>
        {
            if (RunningSettings.NewSince(index, row.Family, night) is { } from)
            {
                return row with { NewFrom = from, ListedTonight = 0, Trades = 0, Open = 0, Finished = 0, Record = "starts with its new settings" };
            }

            return RunningSettings.From(index, row.Family) is not null && standings?.Of(row.Family) is { } account
                ? row with
                {
                    Account = account,
                    Since = standings.Strategies.First(one => one.Family == row.Family).Since,
                    Trades = account.Trades.Count,
                    Open = account.OpenCount,
                    Finished = account.ClosedCount,
                    Record = row.Family == ImprovingRule.Name ? FormattableString.Invariant($"{account.ClosedCount} closed since its settings began") : row.Record,
                }
                : row;
        }),
    ];

    // An index's night with the orders its strategies' accounts placed on it and the trades they sold on it, off the record of each, and
    // what its sector heavyweights' account holds; and whether anything the night listed is of settings running now.
    public static IndexRunView OfTheAccounts(IndexRunView run, string index, DateOnly night, IndexStandings? standings, OrderStatusBook book)
    {
        var running = RunningSettings.Now.Where(one => one.Index == index).ToArray();

        if (running.Length == 0)
        {
            return run;
        }

        var began = running.Where(one => one.From <= night).Select(one => one.Strategy).ToHashSet(StringComparer.Ordinal);
        var own = book.States.Where(state => state.Family is not null).ToArray();

        return run with
        {
            Kept = own.Count(state => state.Listed == night && book.StillWaited(state)),
            Ended = own.Count(state => state.Kind == OrderStatus.Sold && state.EndedOn == night),
            Holdings = standings?.Of(HeavyweightRule.Name)?.OpenCount ?? run.Holdings,
            AnyRunning = began.Count > 0,
            ListedByRunning = SetupFamilies.OnEveryIndex.Any(family => began.Contains(family.Name)),
            HeavyweightsRunning = began.Contains(HeavyweightRule.Name),
        };
    }

    // The registered rules' records of the strategies that ran on the night what they run now: an older setting's rules are named by none,
    // nor is the version a change replaced, and a record a replay carried over from before the running settings began counts their picks
    // alone, so it says it counts from their first day.
    public static IReadOnlyList<FamilyRecordRow> OfTheRunningSettings(IReadOnlyList<FamilyRecordRow> records, string index, DateOnly night) =>
    [
        .. records
            .Where(record => RunningSettings.NewSince(index, record.Family, night) is null && !RunningSettings.IsBeside(record.Rule))
            .Select(record => RunningSettings.From(index, record.Family) is { } began && record.From < began ? record with { From = began } : record),
    ];

    // The candidates still running and those a look has read, which are the trials the region counts: one retired before any look is a
    // setting the family no longer runs, its rows kept in the register and in the store and its record drawn on no page.
    public static CandidateRegion WithoutTheReplaced(CandidateRegion region) =>
        region with { Candidates = [.. region.Candidates.Where(candidate => candidate.Standing || candidate.Record.Looks.Count > 0)] };
}
