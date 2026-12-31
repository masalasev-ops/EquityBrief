using System.Globalization;
using System.Text.RegularExpressions;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Replay;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The trades and orders a strategy's replaced settings still hold, closed at the first open after they were replaced: each kind of row by
// hand, held, half sold, waiting, never bought, ended by its own plan or of a stock that did not open; the rows of settings running
// still, left as they stood; those of a setting replaced a day later, closed at the open after it; those of a version that ran on beside
// the one in its place, closed at the open after it was stopped; no row gone and none changed but in how it ended; the nights before
// and after it; a failure, named and made good; what the accounts say of each; and a stock an older setting held, bought by the rule on
// the same night.
// see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
public partial class FixtureExpectations
{
    const string ClosedForIt = ReplacedTrades.Closed;

    static readonly string[] ClosedTables =
    [
        "family_trade", "heavyweight_holding", "heavyweight_rule_holding", "improving_trade", "index_family_trade", "index_heavyweight_holding", "index_heavyweight_rule_holding",
        "index_rule_trade", "quality_holding", "rule_pick",
    ];

    // What a row's end is written in, and nothing else of it.
    static readonly string[] EndColumns = ["ended_on", "reason", "end_reason", "sold_on", "sale", "result", "edge", "filled_at"];

    // The order every price strategy waits with, half of it sold once it has made what it risks.
    static string HalfAtItsRisk => (PlanOrder.FromJson(WaitingPlan(20))! with { TakeProfit = 1, Placing = TakeProfitPlacing.Risk, Half = true }).Json();

    static string PricedAt(string ticker, DateOnly on, decimal price, decimal? close = null) => FormattableString.Invariant(
        $"UPDATE bar SET open = '{price:0.00}', high = '{Math.Max(price, close ?? price):0.00}', low = '{price:0.00}', close = '{close ?? price:0.00}', raw_close = '{close ?? price:0.00}' WHERE ticker = '{ticker}' AND session_date = '{Day(on)}';");

    // Each stock's price for the whole of a session, none where it did not trade.
    static void OpenedAt(TemporaryStore store, DateOnly on, params (string Ticker, decimal? Price)[] others) =>
        store.Execute(string.Join("\n", EveryNewsOrder
            .Select(order => (order.Ticker, Price: others.Where(other => other.Ticker == order.Ticker).Append((order.Ticker, order.Close)).First().Item2))
            .Where(one => one.Price is not null)
            .Select(one => BarOf(one.Ticker, on, one.Price!.Value))));

    // DRIC at $49.00 on the 4th, the day before the version that waited for it was replaced, and the buy its night wrote.
    static string[] DricBoughtTheDayBefore =>
    [
        PricedAt("DRIC", OrderReadNight, 49m),
        RowOf(
            "trade_fill",
            ("source", "index_rule_trade"), ("index_code", "SML"), ("owner", LiveRuleOf(BoughtInFull.Single(order => order.Ticker == "DRIC"))), ("ticker", "DRIC"), ("session_date", Day(OrderPickNight)),
            ("filled_on", Day(OrderReadNight)), ("fill", "49"), ("filled_at", "2027-01-05T00:00:00Z")),
    ];

    // Every strategy's settings replaced from 6 January but two: Strong earnings on the S&P 400 and 600, whose older version the register's
    // own command replaced on the evening of the 5th, and Breakout on the S&P 600, whose settings run on. Every order was listed before
    // the 6th but QUAC's, which the settings running now chose on it.
    //
    // The price strategies' orders wait at $50.00 with a risk of $3.00 a share. PULA, PULC, BROA, BROB and BROC opened at $49.00 on the
    // 5th and were bought there, and DRIC on the 4th, the day before its version was replaced; BROA closed on the 5th at $52.50, over the
    // $52.00 at which half of it is sold. PULB, DRIA and DRIB never came down to $50.00. On the 6th PULC closes at $45.00, under its stop
    // of $46.00. Beside them stand an idea's trade in DRIB, bought at $55.00 with $4.00 at risk; the page's own list's trade in PULB,
    // bought at $61.00 with $4.00 at risk; and HEVB, which Strong earnings on the S&P 400 bought at $100.00 with $6.00 at risk, none of
    // the three with a plan. The S&P 500's Quality still waits with an order for DRIA, and an idea on each of the two larger indices
    // waits as the rules did, one for PULB and one for DRIA: no step has cancelled these two, as the fill step cancelled the rules' own.
    static async Task<TemporaryStore> OlderTradesHeld()
    {
        var store = await InFullFromTheFifth();
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        var (picked, chosen, before) = (Day(OrderPickNight), Day(OrderReadNight), Day(OrderSecondDay));
        var replaced = NewsOrders.Where(order => order.Family != DipRule.Name && order.Ticker is not ("BROC" or "DRIB" or "DRIC")).ToArray();

        store.Execute(string.Join("\n",
        [
            .. replaced.Select((order, at) => ReplacedAt(order, 960 + (2 * at), "2027-01-06T02:00:00Z", """{"floor": 6}""")),
            .. replaced.Select((order, at) => (order, at)).Where(one => IndexRuleOf(one.order) is { Evaluator: IndexHeavyweightCandidate }).Select(one => FormattableString.Invariant(
                $"UPDATE candidate_register SET parameters = '{CandidateEvaluator.Write(Moved(IndexRuleOf(one.order)!.Parameters, (IndexHeavyweightCandidate.MembersParameter, 77)))}' WHERE id = {961 + (2 * one.at)};")),

            "DELETE FROM family_trade WHERE ticker = 'PULA';",
            RowOf(
                "rule_pick",
                ("index_code", "GSPC"), ("rule", LiveRuleOf(orders["PULA"])), ("ticker", "PULA"), ("session_date", picked), ("family", SetupFamilies.Pullback), ("place", 1), ("entry", "50.00"), ("stop", "47.00"),
                ("cap", 63), ("why", "constructed"), ("plan", WaitingPlan(20))),
            RowOf(
                "index_rule_trade",
                ("candidate", "an idea on the S&P 400"), ("index_code", "MID"), ("family", DriftRule.Name), ("ticker", "DRIB"), ("session_date", picked), ("place", 1), ("entry", "55.00"), ("stop", "51.00"),
                ("cap", 63), ("risk_moves", 2.0)),
            RowOf(
                "index_rule_trade",
                ("candidate", LiveRuleOf(orders["DRIB"])), ("index_code", "MID"), ("family", DriftRule.Name), ("ticker", "HEVB"), ("session_date", "2026-11-13"), ("place", 1), ("entry", "100.00"), ("stop", "94.00"),
                ("cap", 63), ("risk_moves", 2.0)),
            RowOf(
                "trade_fill",
                ("source", "index_rule_trade"), ("index_code", "MID"), ("owner", LiveRuleOf(orders["DRIB"])), ("ticker", "HEVB"), ("session_date", "2026-11-13"), ("filled_on", "2026-11-16"), ("fill", "100"),
                ("filled_at", "2026-11-17T00:00:00Z")),
            .. DricBoughtTheDayBefore,
            RowOf(
                "quality_holding",
                ("rule", LiveRuleOf(orders["QUAA"])), ("index_code", "GSPC"), ("ticker", "DRIA"), ("chosen_on", chosen), ("buy_close", "60.00"), ("growth", 1.0), ("through", before), ("end_reason", "open")),
            RowOf(
                "family_trade",
                ("candidate", "an idea on the S&P 500"), ("ticker", "DRIA"), ("session_date", picked), ("family", DriftRule.Name), ("place", 1), ("entry", "50.00"), ("stop", "47.00"), ("cap", 63), ("risk_moves", 2.0),
                ("plan", WaitingPlan(20))),
            RowOf(
                "index_rule_trade",
                ("candidate", "an idea on the S&P 400"), ("index_code", "MID"), ("family", SetupFamilies.Pullback), ("ticker", "PULB"), ("session_date", picked), ("place", 1), ("entry", "50.00"), ("stop", "47.00"),
                ("cap", 63), ("risk_moves", 2.0), ("plan", WaitingPlan(20))),
            RowOf(
                "index_family_trade",
                ("index_code", "MID"), ("family", SetupFamilies.Pullback), ("ticker", "PULB"), ("session_date", chosen), ("place", 1), ("entry", "61.00"), ("stop", "57.00"), ("cap", 63), ("risk_moves", 2.0)),
            RowOf(
                "heavyweight_rule_holding",
                ("candidate", "an idea on the S&P 500"), ("ticker", "HEVA"), ("entered_on", chosen), ("sector", orders["HEVA"].Sector), ("company", orders["HEVA"].Company), ("entry_close", "100.00"), ("growth", 1.10),
                ("cut", "[]"), ("through", before)),
            RowOf(
                "index_heavyweight_holding",
                ("index_code", "MID"), ("ticker", "HEVB"), ("entered_on", chosen), ("sector", orders["HEVB"].Sector), ("entry_close", "100.00"), ("growth", 1.0), ("cut", "[]"), ("through", before)),
            $"UPDATE family_trade SET plan = '{HalfAtItsRisk}' WHERE ticker = 'BROA';",

            .. new[] { "PULA", "PULC", "BROB", "BROC" }.Select(ticker => PricedAt(ticker, OrderReadDay, 49m)),
            PricedAt("BROA", OrderReadDay, 49m, 52.50m),
            PricedAt("HEVA", OrderReadDay, 100.50m),
            PricedAt("HEVB", OrderReadDay, 100.50m),
            PricedAt("HEVC", OrderReadDay, 103m),

            // Each book's holding as its own step carried it to the night of the 6th: IMPA bought at $102.00, two per cent over the $100.00
            // it was chosen at, and IMPB, HEVA and none else with half sold at their take-profit; IMPC's price never came into its range.
            $"UPDATE improving_trade SET fill = '102.00', gap = 0.02, growth = 1.03, through = '{before}' WHERE ticker = 'IMPA';",
            $"UPDATE improving_trade SET fill = '100.00', gap = 0.0, growth = 1.08, through = '{before}', take_profit = '110.00', half_sold_on = '{before}' WHERE ticker = 'IMPB';",
            $"UPDATE improving_trade SET fill = NULL, bought_on = NULL, gap = NULL, through = '{before}' WHERE ticker = 'IMPC';",
            $"UPDATE quality_holding SET fill = '100.00', gap = 0.0, growth = 0.97, through = '{before}' WHERE ticker = 'QUAA';",
            $"UPDATE quality_holding SET fill = '100.00', gap = 0.0, growth = 1.0, through = '{before}' WHERE ticker = 'QUAB';",
            $"UPDATE quality_holding SET chosen_on = '{before}', fill = NULL, bought_on = NULL, through = '{before}' WHERE ticker = 'QUAC';",
            $"UPDATE heavyweight_holding SET growth = 1.10, through = '{before}', take_profit = '108.00', half_sold_on = '{before}' WHERE ticker = 'HEVA';",
            $"UPDATE index_heavyweight_rule_holding SET growth = 1.0, through = '{before}';",
        ]));

        await FillsOf(store, OrderReadDay);
        OpenedAt(
            store, OrderSecondDay,
            ("PULA", 50m), ("PULC", 45m), ("BROA", 52.80m), ("BROB", 51m), ("BROC", 51m), ("DRIB", 57m), ("DRIC", 50m), ("IMPA", 103m), ("IMPB", 108m), ("HEVA", 110m), ("HEVC", 103m), ("QUAA", 97m));
        await FillsOf(store, OrderSecondDay);

        return store;
    }

    // The 7th, the day they are closed at the open of. BROB did not trade, and DRIA came under the $50.00 its order had waited for.
    static void OpenedOnTheSeventh(TemporaryStore store) => OpenedAt(
        store, OrderThirdDay,
        ("PULA", 53.50m), ("PULB", 59m), ("PULC", 44m), ("BROA", 53m), ("BROB", null), ("BROC", 52m), ("DRIA", 49m), ("DRIB", 57m), ("DRIC", 51m),
        ("IMPA", 105m), ("IMPB", 106m), ("HEVA", 112m), ("HEVB", 103m), ("HEVC", 103m), ("QUAA", 95m), ("QUAB", 104m));

    static Task<ReplacedClosed> ClosedOn(TemporaryStore store, DateOnly night) =>
        new ReplacedClosing(EveningOf(night), store.DatabaseFile, OrderThirdDay).RunAsync("closing-" + Day(night));

    // How a trade kept in a table of its strategy's ended, with what the fill step's own row holds of its buy and its sale.
    static string EndOf(TemporaryStore store, string table, string ticker, string where = "1 = 1")
    {
        var (owner, listed, index) = table switch
        {
            "family_trade" => ("t.candidate", "t.session_date", "'GSPC'"),
            "rule_pick" => ("t.rule", "t.session_date", "t.index_code"),
            "index_family_trade" => ("t.family", "t.session_date", "t.index_code"),
            "heavyweight_holding" => ("''", "t.entered_on", "'GSPC'"),
            "heavyweight_rule_holding" => ("t.candidate", "t.entered_on", "'GSPC'"),
            "index_heavyweight_holding" => ("''", "t.entered_on", "t.index_code"),
            "index_heavyweight_rule_holding" => ("t.candidate", "t.entered_on", "t.index_code"),
            _ => ("t.candidate", "t.session_date", "t.index_code"),
        };

        return FamilyRows(
            store,
            $"SELECT t.ended_on, f.filled_on, f.fill, f.sold_on, f.sale, round(f.result, 9), f.reason, t.result FROM {table} t LEFT JOIN trade_fill f ON f.source = '{table}' AND f.index_code = {index} AND f.owner = {owner} AND f.ticker = t.ticker AND f.session_date = {listed} "
            + $"WHERE t.ticker = '{ticker}' AND {where};").Single();
    }

    static string BookEndOf(TemporaryStore store, string table, string ticker) =>
        FamilyRows(store, $"SELECT ended_on, bought_on, fill, sold_on, sale, round(result, 9), end_reason FROM {table} WHERE ticker = '{ticker}';").Single();

    // Every row of a table by its key, each column's value by its name.
    static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RowsByKey(TemporaryStore store, string table)
    {
        var columns = FamilyRows(store, $"SELECT name, pk FROM pragma_table_info('{table}');").Select(row => row.Split('|')).ToArray();
        var key = columns.Where(column => column[1] != "0").Select(column => column[0]).ToArray();

        return FamilyRows(store, $"SELECT {string.Join(" || '\u001f' || ", columns.Select(column => $"COALESCE(CAST({column[0]} AS TEXT), 'null')"))} FROM {table};")
            .Select(row => (IReadOnlyDictionary<string, string>)row.Split('\u001f').Zip(columns).ToDictionary(cell => cell.Second[0], cell => cell.First, StringComparer.Ordinal))
            .ToDictionary(row => string.Join('|', key.Select(column => row[column])), StringComparer.Ordinal);
    }

    [Fact]
    public async Task EveryTradeAndOrderOfAReplacedSettingIsClosedAtTheNextOpenAndMarkedAsClosedForItWorkedByHand()
    {
        using var store = await OlderTradesHeld();

        // The night before the day: nothing is closed, and the run log says nothing of it.
        Assert.Equal(ReplacedClosed.Nothing, await ClosedOn(store, OrderSecondDay));
        Assert.Empty(FamilyRows(store, $"SELECT detail FROM run_log WHERE stage = '{ReplacedClosing.Stage}';"));

        OpenedOnTheSeventh(store);

        var stood = ClosedTables.Append("trade_fill").ToDictionary(table => table, table => RowsByKey(store, table), StringComparer.Ordinal);
        var closed = await ClosedOn(store, OrderThirdDay);

        // Bought at $49.00 and sold at $53.50, $4.50 on $3.00; half of BROA at $52.80 on the 6th and the rest at $53.00; and in DRIB, which
        // an idea bought at $55.00, $2.00 on its $4.00. The page's list lost $2.00 on $4.00 in PULB. DRIC, which the version replaced by the
        // register's own command bought at $49.00, is sold at $51.00, $2.00 on $3.00.
        Assert.Equal($"2027-01-06|2027-01-04|49|2027-01-07|51|0.666666667|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "DRIC"));
        Assert.Equal($"2027-01-06|2026-11-16|100|2027-01-07|103|0.5|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "HEVB"));
        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|53.5|1.5|{ClosedForIt}|null", EndOf(store, "rule_pick", "PULA"));
        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|52.90|1.3|{ClosedForIt}|null", EndOf(store, "family_trade", "BROA"));
        Assert.Equal($"2027-01-06|2026-12-22|55|2027-01-07|57|0.5|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "DRIB", "t.candidate = 'an idea on the S&P 400'"));
        Assert.Equal($"2027-01-06|2027-01-05|61|2027-01-07|59|-0.5|{ClosedForIt}|null", EndOf(store, "index_family_trade", "PULB"));

        // The five orders still waiting, cancelled in the words of any order whose version was replaced: the rules' own, which held those
        // words from the night before, and the two ideas', DRIA's though its price came that day.
        const string Cancelled = "2027-01-06|null|null|null|null|null|cancelled: its revision was replaced on 6 Jan|null";

        Assert.Equal(Cancelled.Replace("on 6 Jan", "on 5 Jan", StringComparison.Ordinal), EndOf(store, "index_rule_trade", "DRIB", "t.candidate <> 'an idea on the S&P 400'"));

        Assert.All(new[] { "LIKE", "NOT LIKE" }, like => Assert.Equal(
            (Cancelled, Cancelled),
            (EndOf(store, "index_rule_trade", "PULB", $"t.candidate {like} 'an idea%'"), EndOf(store, "family_trade", "DRIA", $"t.candidate {like} 'an idea%'"))));

        // Sector heavyweights at a buy of $100.50, half a per cent over the close it was chosen at: HEVA's half at $108.00 and the rest at
        // $112.00 made ten per cent from that close, its idea's whole twelve, and HEVB three. HEVC opened above its range on both its
        // mornings and keeps those words.
        Assert.Equal($"2027-01-06|2027-01-05|100.5|2027-01-07|112|0.095|{ClosedForIt}|null", EndOf(store, "heavyweight_holding", "HEVA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.5|2027-01-07|112|0.115|{ClosedForIt}|null", EndOf(store, "heavyweight_rule_holding", "HEVA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.5|2027-01-07|103|0.025|{ClosedForIt}|null", EndOf(store, "index_heavyweight_rule_holding", "HEVB"));
        Assert.Equal($"2027-01-06|2027-01-05|100.5|2027-01-07|103|0.025|{ClosedForIt}|null", EndOf(store, "index_heavyweight_holding", "HEVB"));
        Assert.Equal($"2027-01-06|null|null|null|null|null|{BuyRanges.NotBoughtWords(BuyRanges.Above)}|null", EndOf(store, "index_heavyweight_rule_holding", "HEVC"));

        // Fundamentals and Quality, whose own rows say it: IMPA from $102.00 to $105.00 is five per cent over its $100.00 less the two it was
        // bought over it; half of IMPB made ten and the rest six; IMPC and Quality's DRIA were never bought.
        Assert.Equal($"2027-01-06|2027-01-05|102.00|2027-01-07|105|0.03|{ClosedForIt}", BookEndOf(store, "improving_trade", "IMPA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.00|2027-01-07|106|0.08|{ClosedForIt}", BookEndOf(store, "improving_trade", "IMPB"));
        Assert.Equal($"2027-01-06|null|null|null|null|null|{ClosedForIt}", BookEndOf(store, "improving_trade", "IMPC"));
        Assert.Equal($"2027-01-06|2027-01-05|100.00|2027-01-07|95|-0.05|{ClosedForIt}", BookEndOf(store, "quality_holding", "QUAA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.00|2027-01-07|104|0.04|{ClosedForIt}", BookEndOf(store, "quality_holding", "QUAB"));
        Assert.Equal($"2027-01-06|null|null|null|null|null|{ClosedForIt}", BookEndOf(store, "quality_holding", "DRIA"));

        // PULC's own plan sells it at that open, and BROB waits for its stock's next.
        Assert.Equal((OrderThirdDay, 1, 1, (string?)null), (closed.At, closed.Ending, closed.Held, closed.Fault));
        Assert.Equal(
            [
                new("GSPC", BreakoutRule.Name, 1, 0, 0, 0), new("GSPC", DriftRule.Name, 0, 1, 0, 1), new("GSPC", HeavyweightRule.Name, 1, 0, 1, 0), new("GSPC", ImprovingRule.Name, 1, 0, 0, 0),
                new("GSPC", SetupFamilies.Pullback, 1, 0, 0, 0), new("GSPC", QualityRule.Name, 1, 1, 0, 0),
                new("MID", DriftRule.Name, 1, 1, 1, 0), new("MID", HeavyweightRule.Name, 1, 0, 1, 0), new("MID", ImprovingRule.Name, 1, 0, 0, 0), new("MID", SetupFamilies.Pullback, 0, 1, 1, 1),
                new("MID", QualityRule.Name, 1, 0, 0, 0),
                new("SML", DriftRule.Name, 1, 0, 0, 0), new("SML", HeavyweightRule.Name, 0, 1, 0, 0), new("SML", ImprovingRule.Name, 0, 1, 0, 0),
            ],
            closed.Counts.OrderBy(one => one.Index, StringComparer.Ordinal).ThenBy(one => one.Family, StringComparer.Ordinal));

        // No row is gone and none changed but in how it ended. The settings still running, the dips and what is left for its own plan or its
        // next open are each as they stood.
        string[] left = ["BROB", "BROC", "DIPA", "DIPB", "DIPC", "PULC", "QUAC"];

        foreach (var (table, before) in stood)
        {
            var after = RowsByKey(store, table);

            Assert.True(before.Keys.Order(StringComparer.Ordinal).SequenceEqual(after.Keys.Where(key => table != "trade_fill" || before.ContainsKey(key)).Order(StringComparer.Ordinal)), table);
            Assert.All(before, row => Assert.All(row.Value, cell => Assert.True(
                cell.Value == after[row.Key][cell.Key] || (EndColumns.Contains(cell.Key) && !left.Contains(row.Value["ticker"])),
                $"{table} {row.Key}: {cell.Key} was {cell.Value} and is {after[row.Key][cell.Key]}")));
        }

        // Its row on the run log says what was closed, by strategy and index, and the night's own step says the same.
        Assert.Equal(("; " + ReplacedClosing.Detail(closed), string.Empty), (ReplacedClosing.Said(closed), ReplacedClosing.Said(ReplacedClosed.Nothing)));
        Assert.Equal(
            ["ok|22|of the settings since replaced, sold at the first open from 2027-01-07: "],
            FamilyRows(store, $"SELECT outcome, rows_written, substr(detail, 1, 72) FROM run_log WHERE stage = '{ReplacedClosing.Stage}';"));
        Assert.Equal(ReplacedClosing.Detail(closed), FamilyRows(store, $"SELECT detail FROM run_log WHERE stage = '{ReplacedClosing.Stage}';").Single());
        Assert.EndsWith("; of their ideas and of the pages' lists 4 sold and 2 cancelled; 1 left to their own plans, which sell them at that open; 1 still held with no open stored since", ReplacedClosing.Detail(closed), StringComparison.Ordinal);
    }

    // The night after sells what had no open and what a setting replaced since the closing held, each at that day's open, and writes nothing
    // the night after that; the fill step, on its own nights and run again over everything, moves no trade closed so.
    [Fact]
    public async Task WhatTheClosingLeftAndWhatASettingReplacedSinceHoldsAreClosedAtTheNextOpen()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);
        await ClosedOn(store, OrderThirdDay);

        // Breakout on the S&P 600 is replaced on the evening of the 7th, after the night that closed the others began.
        store.Execute(ReplacedAt(NewsOrders.Single(order => order.Ticker == "BROC"), 990, "2027-01-08T01:30:00Z", """{"floor": 6}"""));

        string[] Fills() => [.. FamilyRows(store, $"SELECT * FROM trade_fill WHERE reason = '{ClosedForIt}' OR reason LIKE 'cancelled%' ORDER BY source, index_code, owner, ticker, session_date;")];

        var written = Fills();

        // Ten sold and five cancelled.
        Assert.Equal(15, written.Length);

        await FillsOf(store, OrderThirdDay);
        await new TradeFiller(EveningOf(OrderThirdDay), store.DatabaseFile).RunAsync("fills-again", again: true);

        Assert.Equal(written, Fills());

        OpenedAt(store, OrderFourthDay, ("BROB", 47.50m), ("BROC", 52m), ("PULC", 44m));

        var closed = await ClosedOn(store, OrderFourthDay);

        // BROC, held by the setting replaced on the evening before, is sold at $52.00, $3.00 on $3.00, though it opened on the 7th as well.
        Assert.Equal((2, 1, 0), (closed.Closed, closed.Ending, closed.Held));
        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-08|47.5|-0.5|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "BROB"));
        Assert.Equal($"2027-01-07|2027-01-05|49|2027-01-08|52|1|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "BROC"));

        var rows = Scalar(store, "SELECT COUNT(*) FROM run_log;");

        OpenedAt(store, OrderFourthDay.AddDays(3));

        var none = await ClosedOn(store, OrderFourthDay.AddDays(3));

        Assert.Equal((0, 1, 0), (none.Closed, none.Ending, none.Held));
        Assert.Equal(rows, Scalar(store, "SELECT COUNT(*) FROM run_log;"));
    }

    // The session a version is closed at the open of is the first to open after the instant it stopped: the same day before half past nine
    // in New York, the next one after it, and over a weekend and a holiday the first after them; and none before the day the closing began.
    [Fact]
    public void AVersionReplacedIsClosedAtTheFirstOpenAfterItStopped()
    {
        static DateTimeOffset There(int day, int hour, int minute) => InNewYork(new DateOnly(2026, 12, day), hour, minute);

        Assert.Equal(
            ["2026-12-29", "2026-12-29", "2026-12-30", "2026-12-30", "2026-12-28", "2026-12-28"],
            new[] { There(28, 17, 0), There(29, 9, 29), There(29, 9, 30), There(29, 20, 30), There(24, 14, 0), There(26, 12, 0) }.Select(at => Day(ReplacedTrades.NextOpen(at))));

        var running = new RunningSetting("MID", DriftRule.Name, new DateOnly(2026, 12, 28), There(28, 9, 3));
        var beside = running with { RanOn = new RanOnRule("as revision 4 ran", "the rule", new DateOnly(2026, 11, 16), There(29, 8, 0)) };

        DateOnly? Closes(RunningSetting now, string owner, int month, int day) => ReplacedTrades.ClosesOn(now, owner, new DateOnly(2026, month, day));

        Assert.Equal(new DateOnly(2026, 12, 28), ReplacedTrades.ClosesFrom);
        Assert.Equal(ReplacedTrades.ClosesFrom, Closes(running, "the rule", 12, 1));
        Assert.Equal(ReplacedTrades.ClosesFrom, Closes(running with { Registered = There(1, 9, 3) }, "the rule", 11, 20));

        // One that ran on beside it: its own rows, and those its live rule's name held from its first session, at the open after it was
        // stopped; what that name held before it, at the open after it was replaced; and nothing of it while it runs.
        Assert.Equal(
            [new DateOnly(2026, 12, 29), new DateOnly(2026, 12, 29), new DateOnly(2026, 12, 29), new DateOnly(2026, 12, 28)],
            [Closes(beside, "as revision 4 ran", 12, 1), Closes(beside, "as revision 4 ran", 12, 28), Closes(beside, "the rule", 11, 16), Closes(beside, "the rule", 11, 13)]);
        Assert.Null(Closes(beside with { RanOn = beside.RanOn! with { Stopped = null } }, "as revision 4 ran", 12, 1));
        Assert.Null(Closes(beside with { RanOn = beside.RanOn! with { Stopped = null } }, "the rule", 12, 1));
    }

    // A version left running beside the new one, as the register held it before any was closed at its change: DRIC held and DRIB waited for,
    // each under the rule's old name and its own. While it runs nothing of it is closed. Stopped before the open of the 7th, both its
    // copies are closed at that open and counted once, under the strategy; stopped at half past nine or after, at the open of the 8th.
    [Theory]
    [InlineData(9, 29, "2027-01-06", "2027-01-07", "51", "0.666666667")]
    [InlineData(9, 30, "2027-01-07", "2027-01-08", "52", "1")]
    public async Task AVersionThatRanOnBesideTheNewOneIsClosedAtTheFirstOpenAfterItWasStopped(int hour, int minute, string ended, string sold, string sale, string result)
    {
        using var store = await InFullFromTheFifth();

        store.Execute(string.Join("\n", DricBoughtTheDayBefore));

        var left = BoughtInFull.ToDictionary(order => order.Ticker, order => LeftBeside(store, LiveRuleOf(order), 1, Day(OrderPickNight), new DateTimeOffset(2027, 1, 5, 22, 0, 5, TimeSpan.Zero)), StringComparer.Ordinal);

        await FillsOf(store, OrderReadDay);
        OpenedAt(store, OrderSecondDay, ("DRIC", 50m));
        await FillsOf(store, OrderSecondDay);
        OpenedAt(store, OrderThirdDay, ("DRIC", 51m));

        string[] OfTheTwo() => [.. BoughtInFull.SelectMany(order => FamilyRows(store, $"SELECT * FROM index_rule_trade WHERE ticker = '{order.Ticker}' ORDER BY candidate;").Concat(FamilyRows(store, $"SELECT * FROM trade_fill WHERE ticker = '{order.Ticker}' ORDER BY owner;")))];

        var stood = OfTheTwo();

        Assert.Equal(0, (await ClosedOn(store, OrderThirdDay)).Closed);
        Assert.Equal(stood, OfTheTwo());

        foreach (var name in left.Values)
        {
            var (code, said) = await RegisterVerbAt(store, InNewYork(OrderThirdDay, hour, minute).AddSeconds(name == left["DRIC"] ? 1 : 0), "--retire", name, "--evidence", "the operator's word");

            Assert.True(code == 0, said);
        }

        if (sold == Day(OrderFourthDay))
        {
            Assert.Equal(0, (await ClosedOn(store, OrderThirdDay)).Closed);
            OpenedAt(store, OrderFourthDay, ("DRIC", 52m));
        }

        var closed = await ClosedOn(store, DateOnly.ParseExact(sold, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.All(new[] { "=", "<>" }, like =>
        {
            Assert.Equal($"{ended}|2027-01-04|49|{sold}|{sale}|{result}|{ClosedForIt}|null", EndOf(store, "index_rule_trade", "DRIC", $"t.candidate {like} '{left["DRIC"]}'"));
            Assert.Equal($"{ended}|null|null|null|null|null|cancelled: its revision was replaced on 5 Jan|null", EndOf(store, "index_rule_trade", "DRIB", $"t.candidate {like} '{left["DRIB"]}'"));
        });
        Assert.Equal([new("MID", DriftRule.Name, 0, 1, 0, 1), new("SML", DriftRule.Name, 1, 0, 1, 0)], closed.Counts.OrderBy(one => one.Index, StringComparer.Ordinal));
    }

    // PULA's stock splits two for one on the day it is closed, which stores every session before at half its price. Sold at $26.75 a share,
    // which is $53.50 on the shares it was picked at, it ends as it does with no split.
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    [Fact]
    public async Task ATradeWhoseStockSplitBeforeItIsClosedIsSoldAtWhatItsOwnSharesCameTo()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);
        store.Execute(
            "UPDATE bar SET open = CAST(open AS REAL) / 2, high = CAST(high AS REAL) / 2, low = CAST(low AS REAL) / 2, close = CAST(close AS REAL) / 2 WHERE ticker = 'PULA';"
            + $"UPDATE bar SET raw_close = close WHERE ticker = 'PULA' AND session_date = '{Day(OrderThirdDay)}';");
        await ClosedOn(store, OrderThirdDay);

        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|53.5|1.5|{ClosedForIt}|null", EndOf(store, "rule_pick", "PULA"));
    }

    // A copy of the store taken back to an evening before the closing holds each trade open again, its fill holding its buy alone, so nights
    // worked on it from there find what those nights found. One taken back to the closing's own evening keeps them closed.
    // see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
    [Fact]
    public async Task ACopyTakenBackToBeforeTheClosingHoldsEachTradeOpenAgain()
    {
        using var before = await OlderTradesHeld();

        OpenedOnTheSeventh(before);
        await ClosedOn(before, OrderThirdDay);

        using var after = before.Copy();

        static void TakenBack(TemporaryStore copy, DateOnly first, DateOnly evening) => copy.Execute(string.Join("\n", ReplayCopy.Rewind)
            .Replace("$first", $"'{Day(first)}'", StringComparison.Ordinal)
            .Replace("$before", $"'{Day(evening)}'", StringComparison.Ordinal));

        TakenBack(before, OrderSecondDay, OrderReadDay);
        TakenBack(after, OrderThirdDay, OrderSecondDay);

        Assert.Equal("null|2027-01-05|49|null|null|null|null|null", EndOf(before, "rule_pick", "PULA"));
        Assert.Equal("null|2027-01-05|49|null|null|null|null|null", EndOf(before, "family_trade", "BROA"));
        Assert.Equal("null|2027-01-05|100.5|null|null|null|null|null", EndOf(before, "index_heavyweight_rule_holding", "HEVB"));
        Assert.Equal("null|2027-01-05|102.00|null|null|null|open", BookEndOf(before, "improving_trade", "IMPA"));
        Assert.Equal("null|2027-01-05|100.00|null|null|null|open", BookEndOf(before, "quality_holding", "QUAA"));

        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|53.5|1.5|{ClosedForIt}|null", EndOf(after, "rule_pick", "PULA"));
        Assert.Equal($"2027-01-06|2027-01-05|102.00|2027-01-07|105|0.03|{ClosedForIt}", BookEndOf(after, "improving_trade", "IMPA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.00|2027-01-07|95|-0.05|{ClosedForIt}", BookEndOf(after, "quality_holding", "QUAA"));
    }

    // A failure closes nothing, whether in what it reads or half way through what it writes, is named on the run log and never thrown, and
    // the next night closes every trade at the price the failed one would have.
    [Fact]
    public async Task AFailedClosingLeavesEveryTradeAsItStoodAndTheNextNightClosesThemAtTheSameOpen()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);
        store.Execute("UPDATE bar SET open = 'unreadable' WHERE ticker = 'BROA' AND session_date = '2027-01-06';");

        string[] Rows() => [.. ClosedTables.Append("trade_fill").SelectMany(table => FamilyRows(store, $"SELECT * FROM {table};").Select(row => table + "|" + row))];

        var before = Rows();
        var failed = await ClosedOn(store, OrderThirdDay);

        Assert.Equal("; the open trades of the settings since replaced not closed tonight, " + failed.Fault, ReplacedClosing.Said(failed));
        Assert.NotNull(failed.Fault);
        Assert.Equal(before, Rows());
        Assert.StartsWith(
            "not computed|0|the open trades of the settings since replaced are not closed tonight, ",
            FamilyRows(store, $"SELECT outcome, rows_written, detail FROM run_log WHERE stage = '{ReplacedClosing.Stage}';").Single(),
            StringComparison.Ordinal);

        store.Execute(
            "UPDATE bar SET open = '52.80' WHERE ticker = 'BROA' AND session_date = '2027-01-06';"
            + "CREATE TRIGGER refused BEFORE UPDATE ON quality_holding BEGIN SELECT RAISE(ABORT, 'refused'); END;");

        Assert.NotNull((await new ReplacedClosing(EveningOf(OrderThirdDay), store.DatabaseFile, OrderThirdDay).RunAsync("closing-again")).Fault);
        Assert.Equal(before, Rows());

        store.Execute("DROP TRIGGER refused;");
        OpenedAt(store, OrderFourthDay, ("PULA", 90m), ("BROA", 90m), ("QUAA", 190m));

        Assert.Null((await ClosedOn(store, OrderFourthDay)).Fault);
        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|53.5|1.5|{ClosedForIt}|null", EndOf(store, "rule_pick", "PULA"));
        Assert.Equal($"2027-01-06|2027-01-05|49|2027-01-07|52.90|1.3|{ClosedForIt}|null", EndOf(store, "family_trade", "BROA"));
        Assert.Equal($"2027-01-06|2027-01-05|100.00|2027-01-07|95|-0.05|{ClosedForIt}", BookEndOf(store, "quality_holding", "QUAA"));
    }

    // Every account that bought one says it was sold at that open for the price it came to, in the words of the closing and never as a sale
    // of its rule's own; no comparison is said to be on its way; no account buys an order that was cancelled; and the audit of the accounts
    // names nothing it did not name before.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    [Fact]
    public async Task EveryAccountSaysATradeClosedForItsVersionWasClosedForItAndNeverAsItsRulesOwnSale()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);

        async Task<string[]> Breaches() =>
            [.. AccountAudit.Check(await AccountAudit.AccountsAsync(new PaperReads(store.DatabaseFile), OrderThirdDay, AccountSettings.Example), []).Select(breach => breach.ToString()).Order(StringComparer.Ordinal)];

        var before = await Breaches();

        await ClosedOn(store, OrderThirdDay);
        await FillsOf(store, OrderThirdDay);

        Assert.Empty((await Breaches()).Except(before));

        var said = new List<string>();
        var bought = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (index, name, large) in new[] { ("GSPC", "S&P 500", true), ("MID", "S&P 400", false), ("SML", "S&P 600", false) })
        {
            var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), index, name, large, OrderThirdDay, AccountSettings.Example, yours: false);

            foreach (var trade in worked.Sources.SelectMany(source => source.Trades.Select(one => one.Trade).Concat((source.Earlier ?? []).Select(one => one.Trade))).Distinct())
            {
                bought.Add(trade.Ticker);

                if (ReplacedTrades.Is(trade.Outcome))
                {
                    said.Add(FormattableString.Invariant($"{trade.Ticker} {trade.Ended:yyyy-MM-dd} {trade.Sale:0.##} {PaperAccount.Ended(trade, null).Said}"));
                    Assert.Null(trade.Edge);
                    Assert.Contains(ReplacedTrades.Why, OrderChanges.SoldOn(OrderChanges.SoldWhy(trade, trade.BookHoldings is not null), trade.Stop, trade.BookHoldings is not null), StringComparison.Ordinal);
                }
            }
        }

        Assert.Equal(
            [
                "BROA 2027-01-07 52.9", "DRIC 2027-01-07 51", "HEVA 2027-01-07 110", "HEVB 2027-01-07 103", "IMPA 2027-01-07 105", "IMPB 2027-01-07 108", "PULA 2027-01-07 53.5", "QUAA 2027-01-07 95", "QUAB 2027-01-07 104",
            ],
            said.Select(line => line[..line.IndexOf(" closed", StringComparison.Ordinal)]).Distinct().Order(StringComparer.Ordinal));
        Assert.All(said, line => Assert.EndsWith(ClosedForIt, line, StringComparison.Ordinal));
        Assert.All(new[] { "IMPC", "HEVC", "DRIA" }, ticker => Assert.DoesNotContain(ticker, bought));
    }

    // Each row as every account, audit and sum is handed it: a trade that was closed says so in the closing's words, on the day it was sold,
    // with no comparison to come and never that it bought nothing; an order that was cancelled says why it bought nothing and no more.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    [Fact]
    public async Task EachRowOfATradeClosedForItsVersionSaysSoAndOneOfACancelledOrderOnlyWhyItBoughtNothing()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);
        await ClosedOn(store, OrderThirdDay);

        async Task<string[]> Read(string index) =>
        [
            .. (await new PaperReads(store.DatabaseFile).PaperRowsAsync(index, OrderThirdDay))
                .Where(row => row.Family != DipRule.Name && row.Ended is not null)
                .Select(row => $"{row.Family} {row.Ticker} {Day(row.Bought)} {Day(row.Ended!.Value)}|{row.Ending ?? row.Reason}|{row.Unfilled}|{row.Uncompared}")
                .Order(StringComparer.Ordinal),
        ];

        static string Sold(string trade) => $"{trade} 2027-01-07|{ClosedForIt}||{Uncompared.Replaced}";

        static string Cancelled(string order) => $"{order} 2027-01-06||cancelled: its revision was replaced on 6 Jan|";

        // An order of Quality or Fundamentals that never bought says the closing's words of both.
        static string NeverBought(string order) => $"{order} 2027-01-06|{ClosedForIt}|{ClosedForIt}|{Uncompared.Replaced}";

        Assert.Equal(
            [
                Sold("breakout BROA 2026-12-21"), Cancelled("drift DRIA 2026-12-21"), Cancelled("drift DRIA 2026-12-21"), Sold("heavyweight HEVA 2027-01-04"), Sold("heavyweight HEVA 2027-01-04"),
                Sold("improving IMPA 2027-01-04"), Sold("pullback PULA 2026-12-21"), NeverBought("quality DRIA 2027-01-04"), Sold("quality QUAA 2027-01-04"),
            ],
            await Read("GSPC"));
        Assert.Equal(
            [
                Cancelled("drift DRIB 2026-12-21").Replace("on 6 Jan", "on 5 Jan", StringComparison.Ordinal), Sold("drift DRIB 2026-12-21"), Sold("drift HEVB 2026-11-13"), Sold("heavyweight HEVB 2027-01-04"), Sold("heavyweight HEVB 2027-01-04"), Sold("improving IMPB 2027-01-04"),
                Cancelled("pullback PULB 2026-12-21"), Cancelled("pullback PULB 2026-12-21"), Sold("pullback PULB 2027-01-04"), Sold("quality QUAB 2027-01-04"),
            ],
            await Read("MID"));
        Assert.Equal(
            [Sold("drift DRIC 2026-12-21"), $"heavyweight HEVC 2027-01-04 2027-01-06|{ClosedForIt}|{BuyRanges.NotBoughtWords(BuyRanges.Above)}|{Uncompared.NoStock}", NeverBought("improving IMPC 2027-01-04")],
            await Read("SML"));
    }

    // The same of each trade kept under a plan, whose own exits had not sold it: its row says it was closed and names no close of its own.
    // BROA's sale at $52.90 is over the $52.00 its plan takes a profit at, and neither its account's trade nor its cell says it took one. A
    // list's own trade says what it bought at and gives no reason it did not; and a sale's words give the closing alone as its reason.
    [Fact]
    public async Task ATradeUnderAPlanClosedForItsVersionNamesNoCloseOfItsOwnAndNoTakeProfit()
    {
        using var store = await OlderTradesHeld();

        OpenedOnTheSeventh(store);
        await ClosedOn(store, OrderThirdDay);
        await FillsOf(store, OrderThirdDay);
        OpenedAt(store, OrderFourthDay, ("BROB", 47.50m), ("BROC", 52m), ("PULC", 44m));
        await ClosedOn(store, OrderFourthDay);

        var reads = new PaperReads(store.DatabaseFile);

        async Task<IReadOnlyList<PlannedTradeRow>> Planned(string index) => [.. (await reads.PlannedTradesAsync(index, OrderFourthDay)).Where(row => row.EndedOn is not null && row.Family != DipRule.Name)];

        static string[] Said(IEnumerable<PlannedTradeRow> rows) =>
            [.. rows.Select(row => FormattableString.Invariant($"{row.Ticker} {row.EndedOn:yyyy-MM-dd}|{row.ClosedAs}|{row.FiredOn:yyyy-MM-dd}|{row.FiredAs}")).Order(StringComparer.Ordinal)];

        var large = await Planned("GSPC");

        Assert.Equal([$"BROA 2027-01-07|{ClosedForIt}||", $"PULA 2027-01-07|{ClosedForIt}||"], Said(large));
        Assert.Equal([$"BROB 2027-01-08|{ClosedForIt}||"], Said(await Planned("MID")));
        Assert.Equal([$"DRIC 2027-01-07|{ClosedForIt}||"], Said(await Planned("SML")));

        var broa = large.Single(row => row.Ticker == "BROA");
        PickCell picked = new("BROA", null, broa.Listed, string.Empty, broa.Entry, broa.Stop, null, PickStates.Open, 1, null, null, null, null, null, null, null, Family: broa.Family, Setup: "Breakout");
        PaperTrade bought = new("BROA", broa.FilledOn!.Value, broa.Fill!.Value, broa.Stop, broa.EndedOn, broa.Sale, null, 1, Listed: broa.Listed);
        PaperAccountSource account = new("live", broa.Family, "live", broa.Owner, string.Empty, null, false, [(bought, broa.Result)], null, Listed: broa.Owner);

        // Sold between its stop and its take-profit, under the one and over the other, it reads the same.
        Assert.All(
            new[] { broa.Sale, 40m, 90m },
            sale => Assert.Equal((PickStates.Time, ClosedForIt), PlannedTrades.Cells([picked], [broa with { Sale = sale }], OrderFourthDay) is [var cell] ? (cell.Status, cell.ClosedAs) : default));

        // An account's trade that says nothing of its end takes it off its plan's row, where the plan trails no stop.
        var trailsNone = broa with { Trail = null, Order = broa.Order with { Trail = null } };

        Assert.Equal(ClosedForIt, PlannedTrades.Accounts([account], [trailsNone])[0].Trades[0].Trade.Outcome);

        var listed = Assert.Single(await reads.IndexTradesAsync("MID", OrderFourthDay), row => row is { Ticker: "PULB", EndedOn: not null });

        Assert.Equal((61m, null, 59m), (listed.Fill, listed.Unfilled, listed.Sale));
        Assert.All(new[] { true, false }, book => Assert.Equal(ReplacedTrades.Why, OrderChanges.SoldOn(ClosedForIt, 47m, book)));
    }

    // IE, which the S&P 400's Breakout bought on 25 September and holds, and MV, which it waits for, both under settings it replaced on
    // Friday morning before the open. With the two closed at Friday's open the rule lists both that same night as it would any stock;
    // with them left open it passes over both.
    [Fact]
    public async Task AStockAReplacedSettingHeldOrWaitedForIsListedByTheRuleOnTheNightItIsClosed()
    {
        var friday = new DateOnly(2026, 10, 2);

        async Task<IReadOnlyList<string>> Listed(bool closing)
        {
            using var store = await OldVersionHoldingTwo();
            var breakout = IndexEvaluator("breakout-400");

            store.Execute(string.Join("\n",
                Laid(
                    "candidate_register",
                    ("id", 2), ("candidate", OldBreakout), ("rule", "the breakout rule"), ("test", "its record"), ("evaluator", breakout.Name), ("parameters", "{}"), ("evaluator_version", breakout.Version),
                    ("event", CandidateFamily.Retired), ("retires", OldBreakout), ("registered_at", "2026-10-02T12:00:00Z")),
                Laid(
                    "candidate_register",
                    ("id", 3), ("candidate", OldBreakout), ("rule", "the breakout rule"), ("test", "its record"), ("evaluator", breakout.Name),
                    ("parameters", CandidateEvaluator.Write(Moved(IndexRules.Provisional(breakout), [.. PlanHook.ParametersOf(AtTheNextOpen).Select(pair => (pair.Key, pair.Value))]))),
                    ("evaluator_version", breakout.Version), ("event", CandidateFamily.Registered), ("registered_at", "2026-10-02T12:00:00Z"))));

            if (closing)
            {
                var closed = await new ReplacedClosing(FixedClock.At(new DateTimeOffset(2026, 10, 2, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, friday).RunAsync("closing");

                Assert.Equal([new ReplacedCount("MID", BreakoutRule.Name, 1, 1, 0, 0)], closed.Counts);
            }

            await IndexNightWorked(store, friday, closing: false);

            return ListOn(store, OldBreakout, Day(friday));
        }

        var (freed, held) = (await Listed(closing: true), await Listed(closing: false));

        Assert.Equal(["PN", "IA", "IC", "ID", "IB"], held);
        Assert.Equal(["IE", "MV"], freed.Except(held).Order(StringComparer.Ordinal));
        Assert.Equal(5, freed.Count);
    }

    // The night closes what the replaced settings hold once, before the first of its steps that draws a list, walks a trade, reshuffles a
    // book or writes a card or a fill, and says so among its words. It is the night from which the S&P 500's accounts buy what their own
    // rules order.
    [Fact]
    public void TheNightClosesWhatReplacedSettingsHoldBeforeAnyStepThatReadsAListOrATrade()
    {
        Assert.Equal((new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 28)), (ReplacedTrades.ClosesFrom, PaperBooks.RuleOrdersFrom));

        var night = SourceStatements.WithoutComments(File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Nightly.cs")));
        var closing = night.IndexOf(nameof(ReplacedClosing) + "(clock, store.DatabaseFile).RunAsync(runId", StringComparison.Ordinal);

        Assert.True(closing > 0, "The night never closes what the replaced settings hold.");
        Assert.Contains("replaced +", night, StringComparison.Ordinal);
        Assert.All(
            new[] { "SwingFilter", "FamilyEvaluator", "FamilyLister", "FamilyRecorder", "HeavyweightBook", "IndexFamilies", "DecisionCards", "RuleCards", "TakenFollower", "TradeFiller", "QualityFamily", "ImprovingFamily" },
            step => Assert.True(Regex.Match(night, $@"new (?:[\w.]+\.)?{step}\(") is { Success: true } first && first.Index > closing, $"{step} does not come after the closing."));
    }

    // A closing's own row names settings no page draws, so it is handed to no page and the night counts no step for it. A closing that failed
    // is handed on, and stands among the night's steps in its own words. Whoever reads with no settings held reads both.
    [Fact]
    public async Task AClosingsOwnRowIsOnNoPageAndOneThatFailedStandsAmongTheNightsSteps()
    {
        using var store = new TemporaryStore().Migrated();
        var (worked, failed) = (new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 28));

        void Ran(DateOnly night, string stage, string outcome) => store.Execute(RowOf(
            "run_log",
            ("run_id", "night-" + Day(night)), ("stage", stage), ("started_at", Day(night.AddDays(1)) + "T00:10:00Z"), ("ended_at", Day(night.AddDays(1)) + "T00:11:00Z"), ("outcome", outcome), ("rows_written", 1),
            ("model_calls", 0), ("network_requests", 0), ("spend", "0"), ("detail", "constructed")));

        Ran(worked, "loop-apply", "ok");
        Ran(worked, ReplacedClosing.Stage, ReplacedClosing.Ok);
        Ran(failed, "loop-apply", "ok");
        Ran(failed, ReplacedClosing.Stage, ReplacedClosing.NotComputed);

        var surface = new Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 29, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        async Task<(string Stages, int Steps, int Reached)> Of(DateOnly night)
        {
            var rows = await surface.RunLogAsync(night);
            var group = Api.Reading.RunScreen.Night(rows, night, new DateTimeOffset(2026, 12, 29, 1, 0, 0, TimeSpan.Zero), TimeSpan.FromMinutes(15)).Groups.Single(one => one.Name == "Readings and the list");

            return (string.Join(", ", rows.Select(row => row.Stage).Order(StringComparer.Ordinal)), group.Steps, group.Reached);
        }

        const string Both = "loop-apply, replaced-closing";

        Assert.Equal((Both, 23, 2), await Of(worked));

        using var held = RunningSettings.Use(EverySetting);

        Assert.Equal(("loop-apply", 22, 1), await Of(worked));
        Assert.Equal((Both, 23, 2), await Of(failed));
        Assert.Equal("The closing of what replaced settings still held", Web.Marks.StageWords.Of(ReplacedClosing.Stage));
    }

    public partial class OrderNewsPages
    {
        // The evening the three settings were replaced worked over two stores alike, one of which closes what they still held: QUAB sold at
        // that session's open and PULB's order cancelled. No page reads otherwise for it that evening or the next, the operator's own trade
        // in QUAB among them, nor does the night's own page; and the checks of the pages find nothing.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        [Fact]
        public async Task ClosingWhatReplacedSettingsHoldChangesNoPageAndNothingTheOperatorBought()
        {
            using var open = await ReplacedOnTheSixth();
            using var shut = open.Copy();

            await ReplacedAndWorked(open);
            await ReplacedAndWorked(shut, closing: true);

            Assert.StartsWith("null|", BookEndOf(open, "quality_holding", "QUAB"), StringComparison.Ordinal);
            Assert.Equal($"2027-01-06|2027-01-05|100|2027-01-07|100|0|{ClosedForIt}", BookEndOf(shut, "quality_holding", "QUAB"));
            Assert.All(new[] { open, shut }, store => Assert.Equal(
                [PlanOrderWords.Replaced(OrderThirdDay)],
                FamilyRows(store, "SELECT reason FROM trade_fill WHERE ticker = 'PULB' AND reason IS NOT NULL;")));

            // The night stores the sale in its own words, and neither its message nor its count of changes tells the operator of it.
            var sold = FamilyRows(shut, "SELECT list, words FROM order_change WHERE ticker = 'QUAB' AND session_date = '2027-01-07';").Single();

            Assert.True(sold.StartsWith("sold|QUAB, Quality at a fair price on the S&P 400: sold under revision 2 at $100.00 because its version was replaced", StringComparison.Ordinal), sold);

            const string Mine = "SELECT * FROM taken_trade;";

            async Task ReadsTheSame(DateOnly night)
            {
                var at = InNewYork(night, 21, 30);
                var (drawnOpen, drawnShut) = (await EveryPageAt(open, at), await EveryPageAt(shut, at));
                var (one, other) = (ButTheSharedAccount(drawnOpen), ButTheSharedAccount(drawnShut));

                // The shared account's own cash bought QUAB, so its page says it sold with the setting it came from, and QUAB's page
                // draws that account and no strategy's.
                // see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
                Assert.All(new[] { drawnOpen, drawnShut }, pages => Assert.StartsWith("the-shared-account", Assert.Single(TabKeysOf(pages["chart/QUAB?universe=400"])), StringComparison.Ordinal));
                Assert.NotEqual(drawnOpen["paper/shared?universe=400"], drawnShut["paper/shared?universe=400"]);
                Assert.Equal(drawnOpen["paper/shared?universe=600"], drawnShut["paper/shared?universe=600"]);

                Assert.True(one.Count > 50, $"{one.Count} pages read, expected over 50.");
                Assert.All(one, page => Assert.True(page.Value == other[page.Key], $"{page.Key} on {Day(night)} reads otherwise: {FirstApart(page.Value, other[page.Key])}"));

                // Two rows of the night count what the step itself did and stored: the fill step passes over an order already cancelled, and
                // the changes of the night store QUAB's sale, which their words leave out. How long each page took to draw is no part of it.
                async Task<string[]> Run(TemporaryStore store) =>
                [
                    .. (await PagesAt(store, "run/" + Day(night), at.AddMinutes(1), asSent: true)).Values
                        .Select(page => Regex.Replace(page, "<tr data-(?:stage=\"fills\"|route=).*?</tr>", string.Empty, RegexOptions.Singleline))
                        .Select(page => Regex.Replace(page, "(<tr data-stage=\"order-changes\"[^>]*) data-rows=\"[0-9]+\"([^>]*>.*? s</td>)<td>[0-9]+</td>", "$1$2", RegexOptions.Singleline)),
                ];

                Assert.All((await Run(open)).Zip(await Run(shut)), page => Assert.True(page.First == page.Second, $"The run page of {Day(night)} reads otherwise: {FirstApart(page.First, page.Second)}"));
                Assert.Equal(FamilyRows(open, Mine), FamilyRows(shut, Mine));
                await TheProofsAgree(shut, at.AddMinutes(2));
            }

            await ReadsTheSame(OrderThirdDay);

            foreach (var store in new[] { open, shut })
            {
                TradedAt(store, OrderFourthDay, 55m, 100m);
                await NightWorked(store, OrderFourthDay);
            }

            await ReadsTheSame(OrderFourthDay);
        }
    }
}
