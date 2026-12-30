using System.Globalization;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Reading;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Every page of the site over the constructed store's 21 orders, one of each strategy on each index, each of them and each strategy
// holding a result of every past test worked before the tests traded as the live orders do: on its card, beside its order, on its
// strategy's page and in every list and count.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public partial class FixtureExpectations
{
    // The runs of November and December that worked them, named for the test and the index.
    static string RanInDecember(string test, string? index = null) => $"{test}{(index is null ? string.Empty : "-" + index)}-20261205T120000Z";

    // The sums' run of 19 December, and the odds and the reviewer's line of the night that placed each order, which count past setups worked
    // before the correction whatever day they were written on.
    const string SumsOfDecember = "verdict-sums-20261219T140000Z";

    internal static void EveryPastTestOf(TemporaryStore store)
    {
        const string Record = """{"rule":"its rule","trades":723,"won":0.38,"average":0.23,"unit":"risks","medianSessions":8,"heldSessions":15,"heldShare":0.75,"worstClose":-1.07,"from":"2019-01-02","through":"2026-10-30","membership":"as it stood"}""";
        const string Alternative = """{"combination":"the third zone within 20 sessions, 4 typical days under the buy, the rule's sale","close":"50.00","buy":"49.00","window":20,"stop":"47.00","target":"55.00","staged":[],"trail":null,"bounce":false,"cap":63,"from":2019,"through":2026,"fills":435,"edge":0.53,"traded":0.49,"run":"plan-points"}""";
        const string Similar = """{"readings":["close_over_long","vix"],"count":250,"distance":0.68,"mean":0.26,"low":0.02,"high":0.49,"rule_mean":0.09,"rule_setups":1132,"form":"target","with_result":250,"won":96,"result_mean":0.13,"result_low":-0.11,"result_high":0.38,"Distinguishable":false}""";

        foreach (var trigger in FamilyRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name <> 'candidate_register';"))
        {
            store.Execute($"DROP TRIGGER \"{trigger}\";");
        }

        static string Quoted(string words) => "'" + words.Replace("'", "''", StringComparison.Ordinal) + "'";

        List<string> rows =
        [
            RowOf("run_log", ("run_id", SumsOfDecember), ("stage", "verdict-sums"), ("started_at", "2026-12-19T14:00:00Z"), ("ended_at", "2026-12-19T22:00:00Z"), ("outcome", "ok"), ("rows_written", 1), ("model_calls", 0), ("network_requests", 0), ("spend", "0")),
            $"UPDATE decision_card SET record = {Quoted(Record)}, score_rank = 1, similar = {Quoted(Similar)};",
            $"UPDATE decision_card SET alternative = {Quoted(Alternative)} WHERE family IN ('pullback', 'breakout', 'drift', 'dip');",
        ];

        foreach (var order in NewsOrders)
        {
            var (index, family, rule, unit) = (order.Index, order.Family, LiveRuleOf(order), order.Monthly ? "points" : "risks");
            var night = Day(order.Monthly ? OrderReadNight : OrderPickNight);
            var written = Day(DateOnly.ParseExact(night, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1)).Replace("-", string.Empty, StringComparison.Ordinal) + "T030000Z";
            (string, object)[] named = [("index_code", index), ("family", family)];
            (string, object)[] judged = [("against", "its benchmark"), ("unit", unit), ("units", 600), ("blocks", 40), ("adjusted", 0.2), ("gate", 0), ("stable", 1), ("counted", 7), ("better", 5), ("trimmed", 1.5), ("counts", 1), ("passed", 0)];

            rows.Add(RowOf("rule_record", [.. named, ("rule", rule), ("settings", "{}"), ("recorded_at", "2026-10-31T20:00:00Z"), ("first_session", "2019-01-02"), ("last_session", "2026-10-30"), ("membership", "as it stood"), ("unit", unit), ("trades", 723), ("won", 0.38), ("average", 0.23), ("median_sessions", 8), ("ended_by", "[]"), ("worst_close", -1.07)]));
            rows.Add(RowOf("loop_model", [("run_id", RanInDecember("loop-test", index)), .. named, ("kind", "ridge"), ("year", 2026), ("learned_from", "2019-01-02"), ("learned_before", "2026-01-02"), ("setups", 900), ("readings", "vix"), ("parameters", "vix=1"), ("hash", "h"), ("pin", "p"), ("words", "the score")]));
            rows.Add(RowOf("ledger_summary", [.. named, ("year", 2024), ("setups", 700), ("live_passes", 200), ("night_rows", 0), ("picked", 0), ("settled", 690), ("result_mean", 0.1), ("edge_mean", 0.05), ("result_deciles", "-1,-0.5,0,0.25,0.5,1,1.5,2,3"), ("edge_deciles", "-1,-0.5,0,0.25,0.5,1,1.5,2,3"), ("refreshed_at", "2026-12-25T00:57:26.581Z")]));
            rows.AddRange(new[] { "as ruled", "last price" }.Select(reading => RowOf("long_reading", [.. named, ("year", 2009), ("reading", reading), ("setups", 700), ("settled", 690), ("targets", 90), ("edge_mean", 0.02), ("edge_after_cost_mean", 0.01), ("crossing", 12), ("edge_after_cost_without", 0.01), ("read_through", "2026-11-27"), ("run_id", $"ledger-build-long-{index}-20261128T031204Z")])));

            foreach (var (run, history) in new[] { (RanInDecember("loop-rules", index), "standing"), (RanInDecember("loop-rules-long", index), LongTest.Long) })
            {
                rows.Add(RowOf("loop_rule", [("run_id", run), ("month", "2026-12"), .. named, ("rule", rule), ("standing", "live"), ("words", "the live rule"), .. judged, ("history", history)]));
                rows.AddRange(new[] { 2015, 2020 }.Select(year => RowOf("loop_rule_year", [("run_id", run), .. named, ("rule", rule), ("year", year), ("complete", 1), ("units", 300), ("total", 30.0), ("compared_units", 300), ("compared_total", 0.0)])));
                rows.Add(RowOf("take_profit_day", [("run_id", SumsOfDecember), .. named, ("half", history == LongTest.Long ? "long" : "recent"), ("level", 0), ("multiple", 2.0), ("counted", 600), ("close_edge", 0.12), ("day_edge", 0.10), ("in_the_day", 300), ("held_both", 11), ("left_out", 37), ("unread", 0)]));
                rows.AddRange(new[] { (0, "today's", "today"), (19, "today's", "day"), (21, "3%", "day") }.Select(setting => RowOf("stop_day", [("run_id", SumsOfDecember), .. named, ("half", history == LongTest.Long ? "long" : "recent"), ("setting", setting.Item1), ("trail", setting.Item2), ("begins", "the buy"), ("sells", setting.Item3), ("takes", "close"), ("counted", 600), ("edge", 0.12 + (setting.Item1 * 0.001)), ("in_the_day", 0), ("held_both", 0), ("read_as_calm", 0), ("left_out", 37), ("unread", 0), ("calm_sessions", 0), ("no_beta", 0)])));
            }

            foreach (var half in new[] { "long", "recent" })
            {
                rows.Add(RowOf(
                    "verdict_account",
                    [
                        ("run_id", SumsOfDecember), .. named, ("half", half), ("state", "walked"), ("first_session", half == "long" ? "2016-01-04" : "2019-01-02"), ("last_session", half == "long" ? "2018-12-31" : "2026-12-18"), ("picks", 60), ("counted", 60), ("record_edge", 0.25),
                        ("taken", 40), ("no_cash", 2), ("skipped", 0), ("no_trade", 0), ("weeks", 150), ("start_value", "100000"), ("end_value", "131000"), ("sharpe", 1.2), ("fall", 0.12), ("fall_high", "2017-03-01"), ("fall_low", "2017-06-01"), ("fall_back", "2017-09-01"), ("fall_weeks", 13),
                        ("fund", PaperBooks.Fund(index)), ("fund_end_value", "180000"), ("fund_sharpe", 0.8), ("fund_fall", 0.05), ("fund_fall_high", "2017-02-01"), ("fund_fall_low", "2017-03-01"), ("fund_fall_back", "2017-04-03"), ("fund_fall_weeks", 4), ("worked_at", "2026-12-19T14:00:00Z"),
                    ]));
                rows.Add(RowOf("verdict_year", [("run_id", SumsOfDecember), .. named, ("half", half), ("year", half == "long" ? 2017 : 2024), ("picks", 30), ("edge", 0.5), ("call", "better"), ("complete", 1)]));
                rows.Add(RowOf("verdict_market", [("run_id", SumsOfDecember), .. named, ("half", half), ("side", "above"), ("series", index), ("picks", 40), ("edge", 0.4)]));
            }

            rows.Add(RowOf("verdict_account", [("run_id", SumsOfDecember), .. named, ("half", "live"), ("state", "walked"), ("first_session", "2026-11-16"), ("last_session", "2026-12-18"), ("picks", 2), ("counted", 2), ("taken", 2), ("no_cash", 0), ("skipped", 0), ("no_trade", 0), ("weeks", 5), ("start_value", "100000"), ("end_value", "100500"), ("fund", PaperBooks.Fund(index)), ("fund_end_value", "101000"), ("worked_at", "2026-12-19T14:00:00Z")]));
            rows.Add(RowOf("verdict_revision", [("run_id", SumsOfDecember), .. named, ("number", 1), ("first_session", "2026-11-16"), ("changed", "Its first settings"), ("why", "Its first settings came from the long test of its rule."), ("why_from", "the decision"), ("trades", 0), ("closed", 0), ("altered", "first"), ("altered_words", "Its first revision"), ("compared", 1), ("never_compared", "{}")]));

            if (order.Index != "GSPC")
            {
                rows.Add(RowOf("sweep_answer", [("run", FormattableString.Invariant($"20261006T05{Array.IndexOf(NewsOrders, order):0000}Z")), .. named, ("answer", "none passed"), ("recorded_at", "2026-10-06T06:10:39Z"), ("setting", "high=251"), ("trades", 1033), ("edge", 0.023), ("year_edges", """{"2019":0.091,"2020":0.054}"""), ("without_largest", -0.01), ("settings_read", 378), ("meeting", 0), ("luck", 54.6), ("tester_run", "20261020T062626Z"), ("adjusted", 0.1798), ("tester_passed", 0)]));
            }

            if (order.Monthly)
            {
                rows.Add(RowOf("book_record", [("run_id", RanInDecember("loop-books", index)), .. named, ("rule", rule), ("exit_words", "a stop 4 typical days under the buy"), ("from_year", 2019), ("through", "2026-11-13"), ("months", 94), ("points", 0.3)]));

                continue;
            }

            rows.Add(RowOf("plan_odds", [("session_date", night), .. named, ("ticker", order.Ticker), ("typical_move", 2.0), ("stop_moves", 1.5), ("take_moves", 2.5), ("sessions", 63), ("cases", 250), ("took", 100), ("timed", 50), ("stopped", 100), ("mean", 0.1), ("end_median", 0.2), ("end_low", -1.0), ("end_high", 2.0), ("run_id", $"plan-odds-{index}-{written}"), ("written_at", night + "T23:30:00Z")]));
            rows.Add(RowOf("review", [("night", night), .. named, ("kind", "pick"), ("ticker", order.Ticker), ("pass", 1), ("cases", 250), ("reached", 100), ("mean", 0.12), ("matched_on", "close_over_long,vix"), ("run_id", $"review-{index}-{written}")]));
            rows.Add($"INSERT INTO fill_odds (run_id, index_code, family, band, days_left, orders, filled) VALUES {string.Join(", ", Enumerable.Range(0, 12).SelectMany(band => Enumerable.Range(1, 20).Select(left => FormattableString.Invariant($"('{RanInDecember("fill-odds", index)}', '{index}', '{family}', {band}, {left}, 900, 500)"))))};");
            rows.Add(RowOf(
                "plan_point",
                [
                    ("run_id", RanInDecember("plan-points", index)), .. named, ("through", "2026-11-06"), ("setups", 900), ("combination", "the second zone within 20 sessions, 2 typical days under the buy, the time limit alone"), ("picks", 700), ("fills", 500), ("fill_rate", 0.7), ("hit_rate", 0.45), ("result_per_pick", 0.5),
                    ("edge_per_pick", 0.2), ("edge_per_fill", 0.4), ("days_held", 39.0), ("worst_drawdown", 45.0), ("traded_fills", 600), ("traded_edge_per_pick", 0.1), ("later_fills", 300), ("later_edge_per_pick", 0.2), ("traded_later_edge_per_pick", family == BreakoutRule.Name ? -0.15 : 0.15), ("traded_later_picks", 600), ("live_later_move", 3.0),
                    ("live_later_up", 55.0), ("live_later_fills", 400),
                ]));
            rows.Add(RowOf("release_answer_edge", [("run_id", RanInDecember("loop-links", index)), ("month", "2026-12"), .. named, ("question", "results"), ("answer", "better"), ("side", "before"), ("cutoff", "2025-01-31"), ("setups", 1484), ("winners", 674), ("mean_result", 0.14), ("mean_edge", 0.02)]));
            rows.Add(RowOf("loop_link", [("run_id", RanInDecember("loop-links", index)), ("month", "2026-12"), .. named, ("reading", "vix"), ("setups", 1660), ("years", 5), ("correlation", 0.02), ("same_way", 0.8), ("shuffled", 0.02), ("words", "goes with winners")]));
        }

        foreach (var (family, orders) in NewsOrders.GroupBy(order => order.Family).Select(group => (group.Key, group.ToArray())))
        {
            rows.AddRange(new[] { "standing", LongTest.Long }.Select(history => RowOf(
                "loop_pooled",
                ("run_id", RanInDecember(history == LongTest.Long ? "loop-pooled-long" : "loop-pooled")), ("month", "2026-12"), ("family", family), ("kind", PooledJudge.Own), ("indices", "GSPC MID SML"), ("rules", "[]"), ("unit", orders[0].Monthly ? "points" : "risks"), ("units", 900), ("blocks", 50),
                ("adjusted", 0.5), ("gate", 0), ("stable", 0), ("counted", 4), ("better", 2), ("trimmed", 1.0), ("counts", 1), ("passed", 0), ("history", history))));
        }

        store.Execute(string.Join("\n", rows));
    }

    [Fact]
    public async Task EveryPageReadsAsIfNoPastTestHadEverBeenWorkedAndTheStoreKeepsEveryOne()
    {
        using var store = await PagedOrderStore();

        await ChangesOf(store, OrderReadNight);
        EveryPastTestOf(store);

        string[] stocks = ["PULA", "PULB", "BROC", "QUAA"];
        string[] routes =
        [
            .. from index in new[] { "500", "400", "600" }
               from page in new[] { "home", "tonight", "reached", "paper/orders", "paper/accounts", "paper/shared", "paper/closed", "paper/mine", "paper/changed", "paper/worth", "ledger" }.Concat(NewsOrders.Select(order => "paper/rule/" + order.Family).Distinct())
               select $"/screens/{page}?universe={index}",
            .. NewsOrders.Where(order => stocks.Contains(order.Ticker, StringComparer.Ordinal)).SelectMany(order => new[] { "chart/", "name/" }.Select(page => $"/screens/{page}{order.Ticker}?universe={Web.App.Universes.ByCode(order.Index)!.Word}")),
            "/screens/history?part=families", "/screens/history", "/screens/run",
        ];

        // The rest draw what was ordered, bought and sold, and a price strategy's stock of its own page no card.
        string[] drawNone = [.. routes.Where(route => new[] { "/shared?", "/reached?", "/orders?", "/closed?", "/mine?", "/changed?", "/worth?", "/name/PULA?", "/name/PULB?", "/name/BROC?" }.Any(part => route.Contains(part, StringComparison.Ordinal)))];

        await ReadSurface.DrawsNoOldResult(store, FixedClock.At(InNewYork(OrderReadNight, 20, 55), SessionZones.UnitedStates), routes, drawNone);
    }
}
