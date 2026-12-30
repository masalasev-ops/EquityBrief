using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The Run page's counts of the strategies' trades: each the one Accounts gives, over the constructed store's 21 orders of the seven
// strategies on all three indexes, from the evening the books' are placed to the one that sold what the price strategies had bought;
// and each planted difference named by the night's check.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public partial class FixtureExpectations
{
    // The page's table of strategies as a reader reads its rows, a cell apart from the next, each without its record's words.
    static IReadOnlyDictionary<string, string> StrategyRowsOf(string run) =>
        Regex.Matches(Regex.Match(run, "<table class=\"list-table family-run\".*?</table>", RegexOptions.Singleline).Value, "<tr data-family=\"([a-z]+)\"[^>]*>(.*?)<td class=\"family-record\">", RegexOptions.Singleline)
            .ToDictionary(row => row.Groups[1].Value, row => string.Join(" | ", row.Groups[2].Value.Split("</td>", StringSplitOptions.RemoveEmptyEntries).Select(TextOf)), StringComparer.Ordinal);

    // How the night of an S&P 400's or 600's page went, a line each, less the members it read and their breadth.
    static string[] NightLinesOf(string run) =>
        [.. Regex.Matches(Regex.Match(run, "<ul class=\"index-night\".*?</ul>", RegexOptions.Singleline).Value, "<li[^>]*>(.*?)</li>", RegexOptions.Singleline).Select(line => TextOf(line.Groups[1].Value)).Skip(2)];

    static string TradesLineOf(string run) => TextOf(Regex.Match(run, "<p class=\"run-trades\".*?</p>", RegexOptions.Singleline).Value);

    static async Task<IReadOnlyDictionary<string, string>> DrawnAt(TemporaryStore store, DateTimeOffset at, params string[] addresses)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var address in addresses)
        {
            pages[address] = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + address));
        }

        return pages;
    }

    [Fact]
    public async Task TheRunPageGivesEachStrategyTheDayAndTheTradesAndTheHoldingsAccountsGivesIt()
    {
        using var store = await PagedOrderStore();
        (string Word, string Code)[] indexes = [("500", "GSPC"), ("400", "MID"), ("600", "SML")];

        await ChangesOf(store, OrderReadNight);

        // The evening of 4 January: each index's three books have placed an order, and nothing is bought.
        var placed = (await DrawnAt(store, InNewYork(OrderReadNight, 21, 30), "run/2027-01-04?universe=400")).Values.Single();

        Assert.Equal(
            [
                "pullback: Bounce in an uptrend | running since 16 Nov | 0 | 0 | no trades yet",
                "breakout: Breakout | running since 16 Nov | 0 | 0 | no trades yet",
                "drift: Strong earnings | running since 16 Nov | 0 | 0 | no trades yet",
                "improving: Fundamentals | running since 31 Dec | 0 | 1 | no trades yet",
                "heavyweight: Sector heavyweights | running since 1 Dec | 0 | 0 | no trades yet",
            ],
            StrategyRowsOf(placed).Select(row => row.Key + ": " + row.Value));
        Assert.Equal(
            [
                "0 of 7 S&P 400 members passed a setup, 0 listed and 0 held back by a trade still open on any index's list",
                "the S&P 400's strategies placed 3 orders tonight and sold 0 trades",
                "the S&P 400's sector heavyweights rebalanced tonight and hold 0",
            ],
            NightLinesOf(placed));

        // All 21 bought on the 5th, the price strategies' at $49.00 with a stop $3.00 under it. The S&P 500's Bounce, the S&P 400's Breakout
        // and Strong earnings and the S&P 600's Strong earnings close under theirs on the 6th, and each is sold at the open of the 7th.
        string[] fell = ["PULA", "BROB", "DRIB", "DRIC"];
        var waited = NewsOrders.Where(order => !order.Monthly).Select(order => order.Ticker).ToHashSet(StringComparer.Ordinal);

        AllBoughtOnTheFifth(store);
        await NightWorked(store, OrderReadDay);

        foreach (var day in new[] { OrderSecondDay, OrderThirdDay })
        {
            TradedEach(store, day, ticker => fell.Contains(ticker) ? 40m : waited.Contains(ticker) ? 55m : 100m);
            store.Execute(string.Join("\n", new[] { "index_rule_trade", "family_trade" }.Select(table => $"UPDATE {table} SET ended_on = '2027-01-06', result = -3.0 WHERE ticker IN ('{string.Join("', '", fell)}');")));
            await NightWorked(store, day);
        }

        // The rule Fundamentals replaced is still worked on the S&P 400 each night: it passes a stock here, lists it and holds a trade.
        (string, object)[] earlier = [("index_code", "MID"), ("session_date", "2027-01-07"), ("ticker", "BROB"), ("family", FundamentalsRule.Name)];

        store.Execute(string.Join("\n",
            RowOf("index_family_result", [.. earlier, ("passed", 1), ("place", 1), ("entry", "50.00"), ("stop", "47.00"), ("gates", """{"gates":[]}""")]),
            RowOf("index_family_pick", [.. earlier, ("state", FamilyList.Listed), ("place", 1), ("also", "[]")]),
            RowOf("index_family_trade", [.. earlier, ("place", 1), ("entry", "50.00"), ("stop", "47.00"), ("cap", 63)])));

        var evening = InNewYork(OrderThirdDay, 21, 30);
        var pages = await DrawnAt(store, evening, [.. indexes.SelectMany(index => new[] { $"run/2027-01-07?universe={index.Word}", $"paper/accounts?universe={index.Word}" })]);

        string RunOf(string word) => pages[$"run/2027-01-07?universe={word}"];

        // The pullback's line counts its trades as its account does. No outcome of a pick stands in the store, so none counts toward the record.
        Assert.Equal(
            """
            500
              pullback: Bounce in an uptrend | running since 16 Nov | 0 | 0 | 1 trade, 0 open and 1 closed
              breakout: Breakout | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed
              drift: Strong earnings | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed
              improving: Fundamentals | running since 31 Dec | 0 | 0 | 1 trade, 1 open and 0 closed
              The pullback's trades under the settings running now, part of the system's trades: 1 bought, 0 still open, 1 closed. 0 of its picks, bought or not, have reached a take-profit or a stop, of the 250 a share waits on. Every rule's trades, open and closed, are on Paper trading's Accounts.
            400
              pullback: Bounce in an uptrend | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed
              breakout: Breakout | running since 16 Nov | 0 | 0 | 1 trade, 0 open and 1 closed
              drift: Strong earnings | running since 16 Nov | 0 | 0 | 1 trade, 0 open and 1 closed
              improving: Fundamentals | running since 31 Dec | 0 | 0 | 1 trade, 1 open and 0 closed
              heavyweight: Sector heavyweights | running since 1 Dec | 0 | 0 | 1 trade, 1 open and 0 closed
              0 of 7 S&P 400 members passed a setup, 0 listed and 0 held back by a trade still open on any index's list
              the S&P 400's strategies placed 0 orders tonight and sold 2 trades
              the S&P 400's sector heavyweights carried their holdings tonight and hold 1
            600
              pullback: Bounce in an uptrend | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed
              breakout: Breakout | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed
              drift: Strong earnings | running since 16 Nov | 0 | 0 | 1 trade, 0 open and 1 closed
              improving: Fundamentals | running since 31 Dec | 0 | 0 | 1 trade, 1 open and 0 closed
              heavyweight: Sector heavyweights | running since 1 Dec | 0 | 0 | 1 trade, 1 open and 0 closed
              0 of 7 S&P 600 members passed a setup, 0 listed and 0 held back by a trade still open on any index's list
              the S&P 600's strategies placed 0 orders tonight and sold 1 trade
              the S&P 600's sector heavyweights carried their holdings tonight and hold 1
            """.ReplaceLineEndings("\n"),
            string.Join("\n", indexes.Select(index => index.Word + "\n  " + string.Join("\n  ",
                StrategyRowsOf(RunOf(index.Word)).Select(row => row.Key + ": " + row.Value)
                    .Concat(NightLinesOf(RunOf(index.Word)))
                    .Append(TradesLineOf(RunOf(index.Word)))
                    .Where(line => line.Length > 0)))));

        // Every figure it marks is the one Accounts marks, on each index.
        foreach (var (word, code) in indexes)
        {
            var accounts = FiguresProof.Read(FiguresProof.Accounts, pages[$"paper/accounts?universe={word}"]).Figures;
            var run = FiguresProof.Read(FiguresProof.Run, RunOf(word)).Figures.Where(figure => figure.Name != SameFigures.Trades).ToArray();

            Assert.Equal(new[] { SameFigures.Closed, SameFigures.Open, SameFigures.Since }, run.Select(figure => figure.Name).Distinct().Order(StringComparer.Ordinal));
            Assert.All(run, figure => Assert.Equal((code, figure.Drawn), (figure.Index, accounts.Single(one => (one.Strategy, one.Name) == (figure.Strategy, figure.Name)).Drawn)));

            // A row says the same to a program that reads it as to its reader, and Fundamentals' record counts what its account has closed.
            foreach (var (family, said) in StrategyRowsOf(RunOf(word)))
            {
                var counts = Regex.Match(said, @"(\d+) trades?, (\d+) open and (\d+) closed$").Groups;

                Assert.StartsWith($"live, 0 listed, {counts[1].Value} trades, {counts[2].Value} open, {counts[3].Value} finished: ", RowMarkedOf(RunOf(word), family), StringComparison.Ordinal);
            }

            Assert.EndsWith(" finished: 0 closed since its settings began", RowMarkedOf(RunOf(word), ImprovingRule.Name), StringComparison.Ordinal);
        }

        // The night's check names the page where a figure of its is drawn otherwise, and a figure it does not draw is owed by it nowhere.
        var drawn = await PagesOfTheMidCaps(store, evening.AddMinutes(10));

        string[] Apart(string run) => [.. FiguresProof.Of("MID", EveryStrategy, drawn with { Run = run }).Select(line => line.Words)];

        Assert.Equal([], Apart(drawn.Run));
        Assert.Equal([], Apart(Regex.Replace(drawn.Run, " data-same=\"[^\"]*\"", string.Empty)));
        Assert.Equal(
            ["Breakout on the S&P 400, closed trades: Accounts, its own page and Home say 1; the Run page says 2."],
            Apart(Reading.ReadSurface.Redrawn(drawn.Run, "MID breakout closed", "2 closed")));
        Assert.Equal(
            ["Sector heavyweights on the S&P 400, open trades: Accounts, its own page and Home say 1; the Run page says 4."],
            Apart(Reading.ReadSurface.Redrawn(drawn.Run, "MID heavyweight open", "4 open")));
        Assert.Equal(
            ["Bounce in an uptrend on the S&P 400, the day it counts from: Accounts, its own page and Home say 16 Nov; the Run page says 10 Dec."],
            Apart(Reading.ReadSurface.Redrawn(drawn.Run, "MID pullback since", "10 Dec")));
        Assert.Equal(
            ["Bounce in an uptrend on the S&P 400, trades in all: Accounts, its own page, Home and \"Is each strategy worth running?\" say 1; the Run page says 22."],
            Apart(Reading.ReadSurface.Redrawn(drawn.Run, "MID pullback trades", "22 trades")));
    }

    // A record a replay carried over from 2 October counts, on a page that leaves the older settings out, from the day the running ones
    // began; one that began after them keeps its own day.
    [Fact]
    public async Task TheRunPageSaysARecordCountsFromTheDayItsRunningSettingsBegan()
    {
        using var store = await PagedOrderStore();
        var breakout = LiveRuleOf(NewsOrders.Single(order => order.Index == "GSPC" && order.Family == BreakoutRule.Name));

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES "
            + $"('replay-20261115T195900.0000000Z', '{FamilyRecords.ReplayStageOf(breakout)}', '2026-11-15T19:59:00Z', '2026-11-15T19:59:30Z', '{FamilyRecords.ReplayReproduced}', 0, 0, 0, '0', "
            + $"'{FamilyRecords.ReplayDetail(breakout, "v", new DateOnly(2026, 10, 2), 31, 0, 0, "reproduced")}');");

        static string[] DaysOf(string run) =>
            [.. Regex.Matches(run, "<tr data-family=\"(\\w+)\"[^>]*data-from=\"([0-9-]+)\"[^>]*><td class=\"fam-edge\"[^>]* title=\"[^\"]*?Its record counts from ([^\".]+)\\.", RegexOptions.Singleline)
                .Select(row => string.Join(" | ", row.Groups.Values.Skip(1).Select(cell => cell.Value)))];

        var run = (await DrawnAt(store, InNewYork(OrderReadNight, 21, 30), "run/2027-01-04?universe=500")).Values.Single();

        Assert.Equal(
            ["breakout | 2026-11-16 | 2026-11-16", "drift | 2026-11-16 | 2026-11-16", "heavyweight | 2026-12-01 | 2026-12-01"],
            DaysOf(run));

        FamilyRecordRow Row(string family, DateOnly from) => new(family, family, "the live rule", true, 3, 1, 0.1, 0, 8, 0.05, "3 picks", from);

        // A strategy whose settings began after the night has no record on that night's page.
        using (RunningSettings.Use([new RunningSetting("GSPC", BreakoutRule.Name, new DateOnly(2026, 11, 16)), new RunningSetting("GSPC", SetupFamilies.Pullback, OrderReadDay)]))
        {
            Assert.Equal(
                [new DateOnly(2026, 11, 16), new DateOnly(2026, 12, 10), new DateOnly(2026, 10, 2)],
                RunScreen.OfTheRunningSettings([Row(BreakoutRule.Name, new(2026, 10, 2)), Row(SetupFamilies.Pullback, new(2026, 11, 20)), Row(BreakoutRule.Name, new(2026, 12, 10)), Row(DriftRule.Name, new(2026, 10, 2))], "GSPC", OrderReadNight).Select(row => row.From!.Value));
        }
    }

    // The S&P 500's Run page of a night whose list an older setting of its Bounce made: what was new on that list, how it carried over
    // and what a variant would have picked beside it are drawn nowhere.
    [Fact]
    public async Task TheRunPageOfANightAnOlderSettingListedDrawsNothingOfItsList()
    {
        using var store = await PagedOrderStore();

        AllBoughtOnTheFifth(store);
        await NightWorked(store, OrderReadDay);

        // A setting of the family registered and retired before any look read a case of it.
        store.Execute(string.Join("\n", new[] { ("950", "registered", "NULL", "2026-12-01"), ("951", "retired", "'the price checks at another setting'", "2026-12-20") }.Select(row =>
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
            + $"({row.Item1}, 'the price checks at another setting', 'rule', 'test', '{SwingFilterRule.EvaluatorName}', '{{}}', 'v', '{row.Item2}', {row.Item3}, '{row.Item4}T20:00:00Z', NULL);")));

        static string[] CardsOf(string run) => [.. Regex.Matches(run, "data-card=\"([^\"]+)\"").Select(card => card.Groups[1].Value).Distinct(StringComparer.Ordinal)];

        var before = (await DrawnAt(store, InNewYork(OrderReadDay, 21, 30), "run/2027-01-05?universe=500")).Values.Single();

        store.Execute(ReplacedAt(NewsOrders.Single(order => order.Ticker == "PULA"), 970, "2027-01-06T03:00:00Z", CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn))));

        var after = (await DrawnAt(store, InNewYork(OrderSecondDay, 12, 0), "run/2027-01-05?universe=500")).Values.Single();

        Assert.Equal(["fresh-picture", "overlap", "compare-picture"], CardsOf(before).Except(CardsOf(after)));
        Assert.Empty(CardsOf(after).Except(CardsOf(before)));
        Assert.DoesNotContain("data-new-settings", before, StringComparison.Ordinal);
        Assert.Contains("<p class=\"home-past-night\" data-new-settings=\"2027-01-05\">New settings run from 6 Jan for Bounce in an uptrend. What its older settings picked and bought is not shown.</p>", after, StringComparison.Ordinal);
        Assert.StartsWith("The pullback's trades under its new settings, which run from 2027-01-06, part of the system's trades: 0 bought, 0 still open, 0 closed.", TradesLineOf(after), StringComparison.Ordinal);
        Assert.Equal(
            [
                "Bounce in an uptrend | New settings from 6 Jan | 0 | not shown | no trades yet",
                "Breakout | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed",
                "Strong earnings | running since 16 Nov | 0 | 0 | 1 trade, 1 open and 0 closed",
                "Fundamentals | running since 31 Dec | 0 | 0 | 1 trade, 1 open and 0 closed",
            ],
            StrategyRowsOf(after).Values);

        // The setting retired unread is named on neither, and is one of those ever registered.
        Assert.All(new[] { before, after }, page =>
        {
            Assert.DoesNotContain("the price checks at another setting", page, StringComparison.Ordinal);
            Assert.Contains("2 candidate condition(s) have ever been registered", page, StringComparison.Ordinal);
            Assert.Contains("Those retired before any look read them are not listed.", page, StringComparison.Ordinal);
        });

        // The strategy whose settings are new counts nothing of the night, whoever reads its row.
        Assert.Equal("new, 0 listed, 0 trades, 0 open, 0 finished: starts with its new settings", RowMarkedOf(after, SetupFamilies.Pullback));
    }

    // A strategy's row as a program reads it, with its record's words.
    static string RowMarkedOf(string run, string family)
    {
        var row = Regex.Match(run, $"<tr data-family=\"{family}\" data-state=\"(?<state>[a-z]+)\".*?</tr>", RegexOptions.Singleline);

        string Of(string mark) => Regex.Match(row.Value, $"data-{mark}=\"([^\"]*)\"").Groups[1].Value;

        return $"{row.Groups["state"].Value}, {Of("listed")} listed, {Of("trades")} trades, {Of("open")} open, {Of("finished")} finished: " + TextOf(Regex.Match(row.Value, "<td class=\"family-record\">(.*?)</td>", RegexOptions.Singleline).Groups[1].Value);
    }

    // Two evenings after such a change the list is read from night to night, and what a variant would have picked beside it, over the 6th
    // and the 7th alone: PULA was on the older setting's list of the 5th and is on tonight's, and the variant picked it on both.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public async Task TheRunPageReadsTheListFromNightToNightSinceTheSettingsThatListItBegan()
    {
        const string Variant = "the price checks at another setting";

        using var store = await PagedOrderStore();

        static string Listed(DateOnly night) =>
            RowOf("family_pick", ("session_date", Day(night)), ("ticker", "PULA"), ("family", SetupFamilies.Pullback), ("state", FamilyList.Listed), ("place", 1), ("also", "[]")) + "\n"
            + RowOf(
                "gate_result",
                ("ticker", "PULA"), ("session_date", Day(night)), ("version", "1"), ("code", "code"), ("market", 1), ("trend", 1), ("setup", 1), ("trigger_pass", 1), ("trade", 1), ("exclusions", "[]"), ("passed", 1),
                ("gates", """{"gates":[],"notes":[]}"""), ("shadow", $$$"""{"candidates":[{"candidate":"{{{Variant}}}","fired":true,"values":{}}]}"""));

        store.Execute(string.Join("\n",
            "INSERT INTO candidate_register (id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence) VALUES "
                + $"(950, '{Variant}', 'rule', 'test', '{SwingFilterRule.EvaluatorName}', '{{}}', 'v', 'registered', NULL, '2026-12-01T20:00:00Z', NULL);",
            Listed(OrderReadDay),
            Listed(OrderThirdDay)));
        AllBoughtOnTheFifth(store);
        await NightWorked(store, OrderReadDay);
        store.Execute(ReplacedAt(NewsOrders.Single(order => order.Ticker == "PULA"), 970, "2027-01-06T03:00:00Z", CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn))));

        foreach (var day in new[] { OrderSecondDay, OrderThirdDay })
        {
            TradedAt(store, day, 52m, 100m);
            await NightWorked(store, day);
        }

        var run = (await DrawnAt(store, InNewYork(OrderThirdDay, 21, 30), "run/2027-01-07?universe=500")).Values.Single();

        Assert.Equal(
            [
                "<div class=\"fresh-picture\" data-evenings=\"2\">",
                "<section class=\"overlap\" data-names=\"1\" data-last-night=\"0\" data-five=\"0\" data-twenty=\"0\">",
                "<div class=\"tile\" data-figure=\"picked\"><b>1</b><span>stocks this variant picked over the last 1 evening(s)</span></div>",
            ],
            new[] { "<div class=\"fresh-picture\"[^>]*>", "<section class=\"overlap\"[^>]*>", "<div class=\"tile\" data-figure=\"picked\">.*?</div>" }.Select(drawn => Regex.Match(run, drawn).Value));
    }

    // Which of an S&P 400's or 600's lines count anything of the settings running now, on nights before and after two strategies' began.
    [Fact]
    public void ASmallerIndexsNightSaysWhichOfItsStrategiesHadBegun()
    {
        static (bool Any, bool Listed, bool Heavyweights) On(DateOnly night)
        {
            var run = RunScreen.OfTheAccounts(new IndexRunView(7, 0.6, 0.45, true, 3, 2, 1, 5, 4, true, 9, null, null), "MID", night, null, new OrderStatusBook(night, true, []));

            Assert.Equal((0, 0, 9), (run.Kept, run.Ended, run.Holdings));

            return (run.AnyRunning, run.ListedByRunning, run.HeavyweightsRunning);
        }

        DateOnly before = new(2026, 11, 13), between = new(2026, 11, 20), since = new(2026, 12, 1);

        using (RunningSettings.Use([new("MID", HeavyweightRule.Name, new DateOnly(2026, 11, 16)), new("MID", BreakoutRule.Name, since), new("SML", BreakoutRule.Name, before)]))
        {
            Assert.Equal([(false, false, false), (true, false, true), (true, true, true)], new[] { before, between, since }.Select(On));
        }

        using (RunningSettings.Use([new("MID", HeavyweightRule.Name, since), new("MID", BreakoutRule.Name, new DateOnly(2026, 11, 16))]))
        {
            Assert.Equal((true, true, false), On(between));
        }
    }

    // A night's own line states how many Fundamentals bought on it and names no setting, so the row of a night before the running
    // settings began is emptied whatever counts it was given.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public void AStrategysRowOfANightBeforeItsRunningSettingsBeganCountsNothingItWasGiven()
    {
        DateOnly night = new(2026, 11, 27), began = new(2026, 12, 1);

        var given = new FamilyRunRow(ImprovingRule.Name, "Fundamentals", new DateOnly(2026, 12, 10), 3, 2, 5, 4, 1, "1 finished since its freeze");

        FamilyRunRow On(string index, DateOnly drawn) => RunScreen.OfTheAccounts([given], index, drawn, null).Single();

        using (RunningSettings.Use([new("MID", ImprovingRule.Name, began)]))
        {
            Assert.Equal(new FamilyRunRow(ImprovingRule.Name, "Fundamentals", new DateOnly(2026, 12, 10), 3, 0, 0, 0, 0, "starts with its new settings") { NewFrom = began }, On("MID", night));
            Assert.Equal(given, On("MID", began));
            Assert.Equal(given, On("SML", night));
        }
    }
}
