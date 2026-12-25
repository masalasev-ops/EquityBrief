using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// The picks a stopped buy cost its account. A strategy's own record goes on holding a stock the news kept its account from, so its
// rule picks that stock on no later night until the trade it missed has ended, and an account holding nothing goes without each
// pick its rule would have made in that time. This part finds those nights, lays each pick's order as the rule standing live that
// night places it, and walks it over the stored bars with no news read for it, one at a time for a stock.
// see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
public sealed partial class AccountFiller
{
    // The S&P 500's own list, which its three price strategies share: a stock it set aside for the trade missed, with the plan its
    // card stored, where fewer stood listed ahead of it than a strategy lists a night.
    const string PageMetAgain = @"
        SELECT 'GSPC', p.family, p.session_date, c.entry, c.stop, c.target, c.trail, c.cap
        FROM family_pick p
        JOIN decision_card c ON c.index_code = 'GSPC' AND c.session_date = p.session_date AND c.family = p.family AND c.ticker = p.ticker
        WHERE p.session_date IN (SELECT value FROM json_each($days)) AND p.ticker = $ticker AND p.state = 'open trade'
            AND p.held_family = $family AND p.held_night = $listed AND COALESCE(p.held_index, 'GSPC') = $index
            AND c.entry IS NOT NULL AND c.stop IS NOT NULL AND c.cap IS NOT NULL
            AND (SELECT COUNT(*) FROM family_pick a WHERE a.session_date = p.session_date AND a.family = p.family AND a.state = 'listed' AND a.rowid < p.rowid) < $most;";

    // A rule of the S&P 400's or 600's keeps a list of its own, so a stock that passed it is set aside by its own open trade alone.
    const string RuleMetAgain = @"
        SELECT p.index_code, p.family, p.session_date, r.entry, r.stop, r.target, r.trail, r.cap
        FROM index_family_pick p
        JOIN index_family_result r ON r.index_code = p.index_code AND r.session_date = p.session_date AND r.ticker = p.ticker AND r.family = p.family
        WHERE p.index_code = $index AND p.session_date IN (SELECT value FROM json_each($days)) AND p.ticker = $ticker AND p.family = $family
            AND r.entry IS NOT NULL AND r.stop IS NOT NULL AND r.cap IS NOT NULL
            AND EXISTS (
                SELECT 1 FROM index_rule_trade h
                WHERE h.candidate = $owner AND h.ticker = p.ticker AND h.session_date = $listed AND (h.ended_on IS NULL OR h.ended_on >= p.session_date))
            AND (
                SELECT COUNT(*) FROM index_rule_trade t
                JOIN index_family_pick a ON a.index_code = t.index_code AND a.session_date = t.session_date AND a.ticker = t.ticker AND a.family = t.family
                WHERE t.candidate = $owner AND t.session_date = p.session_date AND a.rowid < p.rowid) < $most;";

    // The dip gives way to every other strategy's open trade and to its own, on every index.
    const string DipMetAgain = @"
        SELECT p.index_code, 'dip', p.session_date, r.entry, r.stop, NULL, NULL, r.time_limit
        FROM dip_pick p
        JOIN dip_result r ON r.index_code = p.index_code AND r.session_date = p.session_date AND r.ticker = p.ticker
        WHERE p.index_code IN ('GSPC', 'MID', 'SML') AND p.session_date IN (SELECT value FROM json_each($days)) AND p.ticker = $ticker AND p.state = 'open trade'
            AND p.held_family = $family AND p.held_night = $listed AND p.held_index = $index
            AND r.entry IS NOT NULL AND r.stop IS NOT NULL AND r.time_limit IS NOT NULL
            AND (SELECT COUNT(*) FROM dip_pick a WHERE a.index_code = p.index_code AND a.session_date = p.session_date AND a.state = 'listed' AND a.rowid < p.rowid) < $most;";

    // A filing newly read that would have bought a stock its book held already.
    const string ImprovingMetAgain = @"
        SELECT session_date FROM improving_result
        WHERE rule = $owner AND index_code = $index AND ticker = $ticker AND status = 'held' AND session_date IN (SELECT value FROM json_each($days));";

    // A night a strategy's rule would have picked a stock had the missed trade not held it: the close it was met at, its rule's
    // stop, its target, the distance its stop trails by and its time limit, none of them on a book's.
    sealed record MetAgain(string Index, string Family, DateOnly Night, decimal Entry, decimal Stop, decimal? Target, decimal? Trail, int Cap);

    // What a stopped buy's account went without, a row for each pick the store does not hold as it now stands. The next counts only
    // on a night after the one before it has ended, bought or not, and the first after the account's own order has.
    async Task<IReadOnlyList<HeldFill>> LostAsync(
        SqliteConnection connection, HeldFill to, PaperRow? book, DateOnly? sold, DateOnly night, IReadOnlyList<CandidateRow> register,
        IReadOnlyDictionary<(string Index, string Owner, string Ticker, DateOnly Listed), HeldFill> stored, bool again, CancellationToken cancellation)
    {
        // A monthly book places its order again at its next reshuffle, so it misses none.
        // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
        if (to.EndedOn is not { } free || to.Family is HeavyweightRule.Name or QualityRule.Name || sold <= free)
        {
            return [];
        }

        var bars = await PlanTrades.BarsAsync(connection, null, to.Ticker, night, cancellation);
        DateOnly[] days = [.. bars.Select(bar => bar.Session).Where(day => day > free && !(day > sold))];
        var due = new List<HeldFill>();

        foreach (var met in days.Length == 0 ? [] : await MetAgainAsync(connection, to, days, cancellation))
        {
            if (met.Night <= free || RuleRegister.Accounts(met.Family, met.Index == TradeFiller.LargeIndex, OwnStepCandidate.NameOf(met.Index), register, met.Night).Live is not { } live)
            {
                continue;
            }

            var last = stored.GetValueOrDefault((met.Index, live.Candidate, to.Ticker, met.Night));
            var now = !again && last is { State: HeldFill.Sold or HeldFill.Ended } ? last
                : await LaidAsync(connection, met, live, to, book, bars, night, register, cancellation) is { } stand
                    ? RowOf(met.Index, live.Candidate, met.Family, to.Ticker, met.Night, night, stand) with { LostTo = to.Listed }
                    : null;

            if (now is null)
            {
                continue;
            }

            if (last is null || last with { Night = night } != now with { Night = night })
            {
                due.Add(now);
            }

            if (now.EndedOn is not { } ended)
            {
                break;
            }

            free = ended;
        }

        return due;
    }

    // The nights a stock was met again under the missed trade, oldest first and a night's in the page's order of strategies, since a
    // stock is listed once a night under the first that takes it.
    // see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order
    static async Task<IReadOnlyList<MetAgain>> MetAgainAsync(SqliteConnection connection, HeldFill to, IReadOnlyList<DateOnly> days, CancellationToken cancellation)
    {
        var asked = new (string Name, object Value)[]
        {
            ("$index", to.Index), ("$owner", to.Owner), ("$family", to.Family), ("$ticker", to.Ticker), ("$listed", Stamp(to.Listed)),
            ("$days", JsonSerializer.Serialize(days.Select(Stamp))), ("$most", SetupFamilies.ListedANight),
        };
        var met = new List<MetAgain>();

        if (to.Family == ImprovingRule.Name)
        {
            foreach (var on in (await DaysAsync(connection, ImprovingMetAgain, asked, cancellation)).Order())
            {
                met.Add(new MetAgain(to.Index, to.Family, on, 0m, 0m, null, null, 0));
            }

            return met;
        }

        foreach (var sql in new[] { PageMetAgain, RuleMetAgain, DipMetAgain })
        {
            await foreach (var row in RowsAsync(connection, sql, asked, cancellation))
            {
                met.Add(new MetAgain(
                    row.GetString(0), row.GetString(1), Date(row.GetString(2)), Money.FromStorage(row.GetString(3)), Money.FromStorage(row.GetString(4)),
                    row.IsDBNull(5) ? null : Money.FromStorage(row.GetString(5)), row.IsDBNull(6) ? null : Money.FromStorage(row.GetString(6)), row.GetInt32(7)));
            }
        }

        return [.. met.OrderBy(one => one.Night).ThenBy(one => SetupFamilies.PageOrder.TakeWhile(family => family != one.Family).Count())];
    }

    // Where such a pick stands by the night: its order laid as its live rule's plan places it from the bars through its own night,
    // or a book's from its own answers. None for a rule stating no plan, which places no order.
    static async Task<HeldStand?> LaidAsync(
        SqliteConnection connection, MetAgain met, CandidateRow live, HeldFill to, PaperRow? book, IReadOnlyList<Core.Sweep.SweepBar> bars, DateOnly night, IReadOnlyList<CandidateRow> register, CancellationToken cancellation)
    {
        if (book is not null)
        {
            return HeldOrders.Lost(await BookOf(connection, met.Index, book with { Account = live.Candidate, Bought = met.Night, Ended = null, Reason = null }, bars, night, register, cancellation), PlanBars.Of(bars), to);
        }

        var parameters = CandidateEvaluator.Read(live.Parameters);
        var hooks = RuleHooks.Of(parameters);

        if (PlanHook.Of(parameters) is not { } plan)
        {
            return null;
        }

        var order = await PlanTrades.OrderAsync(connection, null, plan, met.Family, to.Ticker, met.Night, met.Stop, met.Target, met.Trail, hooks.HeldAtMost(met.Cap), cancellation);

        return hooks.TradedPasses(order, Statistic.FromPrice(met.Entry)) ? HeldOrders.Lost(order, met.Entry, met.Stop, met.Night, PlanBars.Of(bars), to) : null;
    }
}
