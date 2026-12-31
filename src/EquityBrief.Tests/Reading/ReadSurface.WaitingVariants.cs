using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The Run page's background variants waiting for the operator's yes, read back over a constructed store: each with the session its live
// rule's orders are walked after, the orders that ended, those its floor kept out of a fill and its result over those it bought
// beside the live rule's over the same orders, a registered one saying so, one stopped drawn no more, and none drawn where none was
// entered.
// see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public partial class ReadSurface
{
    internal static string[] WaitingVariantRunRows => [CheckReach.Key("15.10 Run", "Background variants waiting for a slot")];

    [Fact]
    public async Task TheRunPageDrawsEachWaitingVariantWithItsRecordBesideItsLiveRules()
    {
        using var store = new TemporaryStore().Migrated();

        Assert.Equal(string.Empty, MarkRenderer.WaitingVariants(await ApiOf(store).WaitingVariantsAsync()));

        store.Execute(
            "INSERT INTO waiting_variant (candidate, live, evaluator, moves, walked_from, entered_at, evidence, run_id) VALUES "
            + "('the drift rule, not bought on an open more than 2 typical days under its price', 'the live drift rule', 'drift', '{\"plan_range_floor\":2}', '2026-11-25', '2026-11-27T20:00:00Z', 'e', 'r'), "
            + "('the breakout rule, not bought on an open more than 2 typical days under its price', 'the live breakout rule', 'breakout', '{\"plan_range_floor\":2}', '2026-11-25', '2026-11-27T20:00:00Z', 'e', 'r');");

        // The drift's three orders by hand: AAA kept out by the floor, the live rule making +1.0 on it; BBB bought by both at
        // +2.0; CCC bought by both at -1.0. The variant: (2.0 - 1.0) / 2 = 0.50 over its 2; the live rule (1.0 + 2.0 - 1.0) / 3
        // = 0.67 over its 3.
        store.Execute(
            "INSERT INTO waiting_variant_trade (waiting_id, session_date, ticker, ended_on, filled_on, fill, result, live_result, under_floor, run_id) VALUES "
            + "(1, '2026-11-26', 'AAA', '2026-11-27', NULL, NULL, NULL, 1.0, 1, 'r'), "
            + "(1, '2026-11-26', 'BBB', '2026-12-01', '2026-11-27', '50', 2.0, 2.0, 0, 'r'), "
            + "(1, '2026-11-27', 'CCC', '2026-12-02', '2026-11-30', '30', -1.0, -1.0, 0, 'r');");

        // Each one's live rule stands, and the breakout's variant has registered since.
        store.Execute(
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
            + "(1, 'the live drift rule', 'r', 't', 'drift', '{}', 'v', 'registered', NULL, '2026-11-16T13:00:00Z', NULL), "
            + "(2, 'the live breakout rule', 'r', 't', 'breakout', '{}', 'v', 'registered', NULL, '2026-11-16T13:00:00Z', NULL), "
            + "(3, 'the breakout rule, not bought on an open more than 2 typical days under its price', 'r', 't', 'breakout', '{}', 'v', 'registered', NULL, '2026-12-03T23:00:00Z', 'a slot freed');");

        var rows = await ApiOf(store).WaitingVariantsAsync();
        var drawn = MarkRenderer.WaitingVariants(rows);

        Assert.Equal(2, rows.Count);
        Assert.Equal((3, 1, 2, 0.5, 3), (rows[0].Ended, rows[0].UnderFloor, rows[0].Filled, rows[0].Result!.Value, rows[0].LiveFilled));
        Assert.Equal(0.67, Math.Round(rows[0].LiveResult!.Value, 2));
        Assert.Contains("orders ended, 1 not bought on an open under its floor; 0.50 risks a trade over the 2 it bought, the live rule 0.67 over the 3 it bought of the same orders", drawn, StringComparison.Ordinal);
        Assert.Contains(">3 of its live rule", drawn, StringComparison.Ordinal);
        Assert.Contains("walked from the orders after 25 Nov 2026", drawn, StringComparison.Ordinal);
        Assert.Contains("data-waiting=\"1\"", drawn, StringComparison.Ordinal);
        Assert.Contains("data-registered=\"1\"", drawn, StringComparison.Ordinal);
        Assert.Contains("registered in a slot that freed", drawn, StringComparison.Ordinal);
        Assert.Contains("none it bought has ended, the live rule none ended of the same orders", drawn, StringComparison.Ordinal);
        Assert.Contains("<h3>Tests waiting for your yes</h3><p>", drawn, StringComparison.Ordinal);
        Assert.Contains("None of them starts as a test until you say yes, and no test is stopped to make room for one.</p>", drawn, StringComparison.Ordinal);

        // Stopped as it waited, the drift rule's is drawn no more, and its row and its three orders stand as they were walked.
        store.Execute("INSERT INTO waiting_variant_stop (waiting_id, stopped_at, by_itself, why, run_id) VALUES (1, '2026-12-31T21:00:00Z', 0, 'It changes almost nothing.', 'r');");

        var left = await ApiOf(store).WaitingVariantsAsync();

        Assert.Equal(["the breakout rule, not bought on an open more than 2 typical days under its price"], left.Select(row => row.Candidate));
        Assert.Contains("data-waiting=\"0\"", MarkRenderer.WaitingVariants(left), StringComparison.Ordinal);
        Assert.Equal(["2|3"], Query(store, "SELECT (SELECT COUNT(*) FROM waiting_variant) || '|' || COUNT(*) FROM waiting_variant_trade;"));
    }

    // Two ideas of the drift rule and one of the breakout, on the night a new version takes the drift rule's place: its two are drawn no
    // more, the one that registered among them, and the breakout's stands.
    // see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
    [Fact]
    public async Task AVariantWaitingBesideAVersionReplacedIsDrawnNoMore()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO waiting_variant (candidate, live, evaluator, moves, walked_from, entered_at, evidence, run_id) VALUES "
            + string.Join(", ", new[] { ("the drift rule, one idea", "drift"), ("the drift rule, another idea", "drift"), ("the breakout rule, one idea", "breakout") }
                .Select(idea => $"('{idea.Item1}', 'the live {idea.Item2} rule', '{idea.Item2}', '{{\"plan_range_floor\":2}}', '2026-11-25', '2026-11-27T20:00:00Z', 'e', 'r')")) + ";");

        void Registered(int id, string candidate, string kind, string at) =>
            store.Execute(
                "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
                + $"({id}, '{candidate}', 'r', 't', 'drift', '{{}}', 'v', '{kind}', {(kind == "retired" ? "1" : "NULL")}, '{at}', 'e');");

        Registered(1, "the live drift rule", "registered", "2026-11-16T13:00:00Z");
        Registered(2, "the live breakout rule", "registered", "2026-11-16T13:00:00Z");
        Registered(3, "the drift rule, another idea", "registered", "2026-12-03T23:00:00Z");

        async Task<string[]> Drawn() => [.. (await ApiOf(store).WaitingVariantsAsync()).Select(row => row.Candidate)];

        Assert.Equal(["the drift rule, one idea", "the drift rule, another idea", "the breakout rule, one idea"], await Drawn());

        Registered(4, "the live drift rule", "retired", "2026-12-28T14:03:00Z");
        Registered(5, "the live drift rule, from 2026-12-28", "registered", "2026-12-28T14:03:00Z");

        Assert.Equal(["the breakout rule, one idea"], await Drawn());
    }
}
