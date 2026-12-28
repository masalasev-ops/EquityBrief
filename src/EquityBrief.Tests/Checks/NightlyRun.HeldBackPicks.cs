using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Cards;

using Xunit;

namespace EquityBrief.Tests.Checks;

// nightly-run, the stocks the S&P 500's Bounce orders though the page's list held them back for a trade that is none of its own: UPS,
// which its rule passed on 21 and 22 December, was kept from it by a listing of Strong earnings' older settings.
// see: The S&P 500's Bounce orders a stock whatever another strategy's trade or an older setting's holds, and its three price accounts buy every order their rule places
public partial class NightlyRun
{
    // Seven stocks held back beside those the page lists. OWNO waits in an order of the rule's own; NOST's plan places no stop under its
    // buy; IMPR, held by a trade of Breakout's, is an improving business and so stands before OLDH, held by a listing of Strong earnings'
    // older settings, and LSTH, whose own order of 1 December ended with nothing bought; SIXT and LAST come after them. The list held IMPR
    // back under Breakout as well, which is no pick of this rule's.
    static async Task<string[]> OrderedOn(string night, params string[] listed)
    {
        using var store = new TemporaryStore().Migrated();
        var combination = PlanPrices.Named("0.84 typical days under the close within 5 sessions, 4 typical days under the buy, the rule's sale")!;
        var clock = FixedClock.At(DateTimeOffset.Parse(night + "T23:50:00Z", System.Globalization.CultureInfo.InvariantCulture), SessionZones.UnitedStates);
        string[] heldBack = ["OWNO", "NOST", "OLDH", "LSTH", "SIXT", "LAST", "IMPR"];

        foreach (var (ticker, at) in listed.Concat(heldBack).Select((ticker, at) => (ticker, at)))
        {
            Bar(store, ticker, night, "100");
            FilterRow(store, ticker, night, live: true, variant: false, 0.5, 5, "100", ticker == "NOST" ? "100" : "96", "108", 2.0);
            store.Execute($"UPDATE gate_result SET rank = {at + 1} WHERE ticker = '{ticker}';");
        }

        store.Execute(string.Join("\n",
        [
            $"INSERT INTO family_night (session_date, families) VALUES ('{night}', '[\"pullback\",\"breakout\",\"drift\"]');",
            $"INSERT INTO fundamental_reading (ticker, session_date, state, readings) VALUES ('IMPR', '{night}', 'improving', '{{}}'), ('OLDH', '{night}', 'deteriorating', '{{}}'), ('LSTH', '{night}', 'deteriorating', '{{}}'), ('SIXT', '{night}', 'deteriorating', '{{}}'), ('LAST', '{night}', 'deteriorating', '{{}}');",
            .. listed.Select((ticker, at) => $"INSERT INTO family_pick (session_date, ticker, family, state, place, also) VALUES ('{night}', '{ticker}', 'pullback', 'listed', {at + 1}, '[]');"),
            .. heldBack.Select(ticker => $"INSERT INTO family_pick (session_date, ticker, family, state, also, held_family, held_night) VALUES ('{night}', '{ticker}', 'pullback', 'open trade', '[]', '{(ticker switch { "IMPR" => "breakout", "OLDH" => "drift", _ => "pullback" })}', '2026-12-01');"),
            $"INSERT INTO family_pick (session_date, ticker, family, state, also, held_family, held_night) VALUES ('{night}', 'IMPR', 'breakout', 'open trade', '[]', 'breakout', '2026-12-01');",
            "INSERT INTO rule_pick (index_code, rule, ticker, session_date, family, place, entry, stop, target, reward_to_risk, cap, why, ended_on) VALUES "
            + $"('GSPC', '{LiveFilter}', 'OWNO', '2026-12-21', 'pullback', 1, '100', '95', '110', 2.0, 20, '{{}}', NULL), "
            + $"('GSPC', '{LiveFilter}', 'LSTH', '2026-12-01', 'pullback', 1, '100', '95', '110', 2.0, 20, '{{}}', '2026-12-08');",
        ]));

        var planned = new Dictionary<string, double>(SwingFilterRule.ParametersOf(Core.Filter.FilterSettings.Proposed), StringComparer.Ordinal);

        foreach (var (name, value) in PlanHook.ParametersOf(combination))
        {
            planned[name] = value;
        }

        RegisterRow live = new(1, LiveFilter, "rule", "test", SwingFilterRule.EvaluatorName, CandidateEvaluator.Write(planned), "v", CandidateFamily.Registered, null, new DateTimeOffset(2026, 11, 15, 16, 0, 0, TimeSpan.Zero), null);
        var outcome = await new RuleCards(clock, store.DatabaseFile).RunAsync("night-rule-cards", [live], DateTimeOffset.Parse(night + "T21:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var kept = Texts(store, $"SELECT ticker || ' ' || place FROM rule_pick WHERE session_date = '{night}' AND plan IS NOT NULL ORDER BY place, ticker;");

        Assert.Equal(kept.Count, outcome.Indices[0].Picks);

        return [.. kept, "listed " + Texts(store, $"SELECT listed FROM rule_night WHERE session_date = '{night}' AND rule = '{LiveFilter}';").Single()];
    }

    [Fact]
    public async Task TheLiveSwingFilterOrdersWhatTheListHeldBackForNoTradeOfItsOwnAfterTheListedOnesWithinFiveANight()
    {
        Assert.Equal(new DateOnly(2026, 12, 28), PaperBooks.RuleOrdersFrom);

        // The night before it began, those the list drew alone.
        Assert.Equal(["LISA 1", "LISB 2", "listed 2"], await OrderedOn("2026-12-24", "LISA", "LISB"));

        // From the 28th the held back too, in the list's own order, three beside the two listed.
        Assert.Equal(["LISA 1", "LISB 2", "IMPR 3", "OLDH 4", "LSTH 5", "listed 5"], await OrderedOn("2026-12-28", "LISA", "LISB"));

        // Beside five listed ones there is room for none.
        Assert.Equal(["LISA 1", "LISB 2", "LISC 3", "LISD 4", "LISE 5", "listed 5"], await OrderedOn("2026-12-28", "LISA", "LISB", "LISC", "LISD", "LISE"));
    }
}
