using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Api.Cloudflare;
using Xunit;

namespace EquityBrief.Tests.Reading;

// By strategy's full workings in the one layout every search has, its readings as ten bars each, the buy range's plans as one
// table with a choice, and what the Improvement loop draws as lists.
public partial class ReadSurface
{
    const string SearchFinding = "rsi at or above 61.5 kept 300 of the 1200 finished listings";

    // Three searches of one run on the S&P 400: the drift's, which put a change with a finding, its three test years one that
    // counts, one too thin to count and one still running; the breakout's, which found nothing and whose odds were not read; and
    // the heavyweights', read in points over months.
    static TemporaryStore SearchesStore()
    {
        var store = new TemporaryStore().Migrated();

        store.Execute($"INSERT INTO loop_run (run_id, month, index_code, through, started_at, ended_at, folds) VALUES ('{OctoberRun}', '2026-10', 'MID', '2026-10-08', '2026-10-09T12:00:00Z', '2026-10-09T12:01:00Z', 5);");
        LoopProposalRow(store, "drift", "the grid", "the drift rule within 3 sessions", "the drift rule today", "risks", 1181, "0.1752", 0, 1, 4, 3, "12.5", 1, "0.09", 2, SearchFinding);
        LoopProposalRow(store, "drift", "winners against losers, ranked 1", "also requires rsi at or above 61.5", "the drift rule today", "risks", 290, "0.02", 0, 0, 4, 1, "-3.25", 0, "0.11", 1);
        LoopProposalRow(store, "breakout", "the grid", null, "the breakout rule today", "risks", 351, null, 0, 0, 2, 0, "0", 1, "0.141", 0);
        LoopProposalRow(store, "heavyweight", "the six settings, design (a)", "design (a), the profit gate", "the heavyweights rule today", "points", 57, "0.9", 0, 1, 5, 4, "0.012", 1, "0.0042", 1);
        LoopTestRow(store, "drift", "the grid", 2024, 1, "a stop of 2 typical days", 234, 1181, 36.0, 1503.95);
        LoopTestRow(store, "drift", "the grid", 2025, 1, null, 40, 55, -2.5, 4.25);
        LoopTestRow(store, "drift", "the grid", 2026, 0, "a stop of 3 typical days", 61, 62, 7.5, -1.75);
        LoopTestRow(store, "drift", "winners against losers, ranked 1", 2024, 1, "b", 234, 250, 36.0, 35.5);
        LoopTestRow(store, "breakout", "the grid", 2024, 1, null, 70, 71, 3.0, 2.0);
        LoopTestRow(store, "heavyweight", "the six settings, design (a)", 2024, 1, "design (a)", 12, 11, 0.124, 0.131);

        return store;
    }

    // A search's markup off a strategy's page, and its words with the markup taken out.
    static string SearchOf(string page, string family, string proposal) =>
        Regex.Match(page, $"<details class=\"loop-row\" data-family=\"{family}\" data-proposal=\"{Regex.Escape(proposal)}\">.*?(?=<details class=\"loop-row\"|</details><details class=\"loop-readings\"|</div></section>)", RegexOptions.Singleline).Value;

    static string SearchWords(string markup) => Regex.Replace(Regex.Replace(markup, "<title>.*?</title>|<[^>]+>", " "), @"\s+", " ");

    // Each of the words in the order given, each after the one before it, named where one is missing or out of its place.
    static void StandInOrder(string text, params string[] said)
    {
        var at = 0;

        foreach (var words in said)
        {
            var found = text.IndexOf(words, at, StringComparison.Ordinal);

            Assert.True(found >= 0, $"'{words}' does not stand after what comes before it in: {text[Math.Max(0, at - 60)..]}");
            at = found + words.Length;
        }
    }

    // A page with the words a phone draws above each cell taken out, for a test reading the cells alone.
    static string WithoutPhoneHeads(string page) => Regex.Replace(page, " data-h=\"[^\"]*\"", string.Empty);

    // A phone draws each cell of a wide table under its column's own heading, so every row of the table carries them in order.
    static void PhoneHeadsAreTheColumns(string page, string table)
    {
        var drawn = Regex.Match(WebUtility.HtmlDecode(page), $"<table class=\"{table}\".*?</table>", RegexOptions.Singleline).Value;
        var columns = Regex.Matches(drawn, "<th[ >].*?</th>", RegexOptions.Singleline).Select(column => SearchWords(column.Value).Trim()).ToArray();
        var rows = Regex.Matches(drawn, "<tr data-.*?</tr>", RegexOptions.Singleline);

        Assert.Equal(5, columns.Length);
        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            var heads = Regex.Matches(row.Value, " data-h=\"([^\"]*)\"").Select(cell => cell.Groups[1].Value).ToArray();

            Assert.Equal(columns.Length, heads.Length);
            Assert.All(columns.Zip(heads), pair => Assert.StartsWith(pair.Second + " ", pair.First + " ", StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task EachFigureASearchDrewStandsInTheOneLayoutEverySearchHas()
    {
        using var store = SearchesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var drift = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400&strategy=drift"));
        var search = SearchOf(drift, "drift", "the grid");

        // What it proposed and why, its four checks with each one's figures, its years and what its test can tell, in that order.
        StandInOrder(
            SearchWords(search),
            "did not pass",
            "Proposed, run on all finished data.", "The drift rule within 3 trading days",
            "Why.", "300 of the 1200 finished",
            "The four checks",
            RuleVerdict.UnlikelyLuck, "Not met", EquityBrief.Core.Cards.ChanceWords.Said(0.1752, LoopGate.Bar), "over 19 runs of 63 trading days",
            RuleVerdict.MostYears, "Met", "better in 3 of the 4 complete years holding 50 trades a side; it needed 3 in 5, with the latest complete year counted and better",
            RuleVerdict.NotAFew, "Met", "+$12.50 in all, risking $1 on each trade, the change's total less the rule's with the 5 largest results by size left out of each side; it needed above nothing",
            RuleVerdict.EnoughHistory, "Met", "1,181 trades over the test years; it needed the 300 trades",
            "The test years", "Today's rule", "The chosen setting",
            "2024", "A stop of 2 typical days", "+$36.00 in all, risking $1 on each of 234 trades", "+$1,503.95 in all, risking $1 on each of 1,181 trades", "yes",
            "2025", "none had enough trades and good years, so the year reads today's rule", "-$2.50 in all, risking $1 on each of 40 trades", "+$4.25 in all, risking $1 on each of 55 trades", "not counted, too few",
            "2026 to date", "A stop of 3 typical days", "+$7.50 in all, risking $1 on each of 61 trades", "-$1.75 in all, risking $1 on each of 62 trades", "not counted, the year is still running",
            "What its test can tell", "a difference of about $0.09 per $1 risked a trade", "2 of the 3 years it had never seen chose within a grid step of the change tried");

        PhoneHeadsAreTheColumns(drift, "loop-years");

        // Each stored figure beside them, the checks ticked where met and crossed where not.
        Assert.Equal(
            [("gate", "0.1752", "false", "\u2717"), ("stable", "4", "true", "\u2713"), ("trimmed", "12.5", "true", "\u2713"), ("counts", "1181", "true", "\u2713")],
            Regex.Matches(search, "<li data-part=\"([a-z]+)\" data-[a-z]+=\"([^\"]+)\"[^>]* data-met=\"([a-z]+)\"><span class=\"cu-tick\" aria-hidden=\"true\">(.)</span>").Select(check => (check.Groups[1].Value, check.Groups[2].Value, check.Groups[3].Value, check.Groups[4].Value)));
        Assert.Equal(
            ["2024 36 1503.95", "2025 -2.5 4.25", "2026 7.5 -1.75"],
            Regex.Matches(search, "<g data-year=\"([0-9]+)\" data-current=\"([^\"]+)\" data-proposed=\"([^\"]+)\">").Select(year => $"{year.Groups[1].Value} {year.Groups[2].Value} {year.Groups[3].Value}"));
        Assert.Contains("data-detectable=\"0.09\"", search, StringComparison.Ordinal);
        Assert.Contains("data-stable-folds=\"2\" data-folds=\"3\"", search, StringComparison.Ordinal);
        Assert.Contains("data-left-out=\"counted\"", search, StringComparison.Ordinal);

        // A check missed is crossed with what it came to.
        StandInOrder(
            SearchWords(SearchOf(drift, "drift", "winners against losers, ranked 1")),
            "better in 1 of the 4 complete years", RuleVerdict.NotAFew, "Not met", "-$3.25 in all", RuleVerdict.EnoughHistory, "Not met", "290 trades over the test years", "2024", "+$35.50 in all, risking $1 on each of 250 trades", "no", "1 of the 1 years");

        // The strongest of a strategy's searches first.
        Assert.Equal(
            ["winners against losers, ranked 1", "the grid"],
            Regex.Matches(drift, "<details class=\"loop-row\" data-family=\"drift\" data-proposal=\"([^\"]+)\"").Select(row => row.Groups[1].Value));

        // A search that found nothing in the same layout, its odds not read.
        StandInOrder(
            SearchWords(SearchOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400&strategy=breakout")), "breakout", "the grid")),
            "Proposed, run on all finished data: no change.", "No setting had enough trades and enough good years behind it, so nothing is proposed",
            "The four checks", "not read: 19 runs of 63 trading days, under the", "$0.00 in all", "351 trades over the test years", "The test years", "2024", "What its test can tell", "a difference of about $0.14 per $1 risked a trade", "0 of the 1 years");

        // A holdings' search in points and months.
        StandInOrder(
            SearchWords(SearchOf(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400&strategy=heavyweight")), "heavyweight", "the six settings, design (a)")),
            "better in 4 of the 5 complete years holding", "months a side", "+1.20 points in all", "57 months over the test years; it needed the 36 months", "+12.40 points in all over 12 months", "+13.10 points in all over 11 months", "a difference of about 0.42 points a month", "the same setting as");
    }

    // "Today's rule" heads one card of a strategy's page and nothing else on it, on each of the seven.
    [Fact]
    public async Task TodaysRuleIsHeadedOnceOnEachStrategysPage()
    {
        using var store = await LoopRedesignStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var family in LoopDecisions.LoopFamilies)
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/loop?universe=500&strategy={family}"));

            Assert.True(1 == Regex.Count(page, "<h[1-6][^>]*>Today's rule</h[1-6]>"), $"{family}'s page heads today's rule {Regex.Count(page, "<h[1-6][^>]*>Today's rule</h[1-6]>")} times");
        }
    }

    // A reading's ten tenths are ten figures each under a bar of its own sign, one that rounds to nought drawn as nought under no bar, and a tenth no listing holds reading none under no bar.
    [Fact]
    public void AReadingsTenthsAreTenBarsEachWithItsOwnFigureBeneathIt()
    {
        double?[] tenths = [-0.2, -0.1, -0.004, 0.05, 0.1, 0.1, 0.15, 0.2, null, 0.4];
        var row = new MarkRenderer().LoopReadings("drift", [new LoopReadingRow("drift", "rsi", 1200, 560, 640, 63.1, 58.4, tenths)]);

        Assert.Equal(
            ["loss -$0.20", "loss -$0.10", "nought $0.00", "gain +$0.05", "gain +$0.10", "gain +$0.10", "gain +$0.15", "gain +$0.20", "none none", "gain +$0.40"],
            TenthsSaid(row));

        // The longest bar is the furthest tenth's and the rest are in proportion to it, a loss hanging beneath the line.
        Assert.Equal(
            ["loss 9 15 7", "loss 45 15 3.5", "gain 117 13.25 1.75", "gain 153 11.5 3.5", "gain 189 11.5 3.5", "gain 225 9.75 5.25", "gain 261 8 7", "gain 333 1 14"],
            Regex.Matches(row, "<rect class=\"([a-z]+)\" x=\"([0-9.]+)\" y=\"([0-9.]+)\" width=\"18\" height=\"([0-9.]+)\"/>").Select(bar => string.Join(' ', bar.Groups.Cast<Group>().Skip(1).Select(part => part.Value))));
        Assert.Empty(Unpainted.Of(row));
        Assert.DoesNotContain("lp-tenths-said", row, StringComparison.Ordinal);
        Assert.Contains("<span class=\"th-t\">Gain by tenth</span><span class=\"head-tip\" role=\"tooltip\">Edge by tenth: the mean edge after costs, per $1 risked, of each tenth", WebUtility.HtmlDecode(row), StringComparison.Ordinal);
        Assert.Contains("data-h=\"Gain by tenth\"", row, StringComparison.Ordinal);
    }

    // A tenth's class and the figure drawn under its bar.
    static IEnumerable<string> TenthsSaid(string row) =>
        Regex.Matches(row, "<text class=\"([a-z]+)\" x=\"[0-9]+\" y=\"41\" text-anchor=\"middle\">([^<]+)</text>").Select(text => text.Groups[1].Value + " " + text.Groups[2].Value);

    // A strategy that holds companies has no risk to divide by: the run stores its tenths as shares of the buy, 0.025 of it
    // worked by hand into 2.50 points, and one under half a hundredth of a point drawn as nought under no bar.
    [Fact]
    public void AReadingsTenthsForAStrategyThatHoldsCompaniesAreInPointsAndNoDollars()
    {
        double?[] tenths = [-0.025, -0.01, -0.00004, 0.005, 0.0125, 0.02, 0.0225, 0.03, null, 0.05];

        foreach (var family in new[] { "quality", "improving", "heavyweight" })
        {
            var row = new MarkRenderer().LoopReadings(family, [new LoopReadingRow(family, "rsi", 27879, 12631, 15248, 63.1, 58.4, tenths)]);

            Assert.Equal(["loss -2.50", "loss -1.00", "nought 0.00", "gain +0.50", "gain +1.25", "gain +2.00", "gain +2.25", "gain +3.00", "none none", "gain +5.00"], TenthsSaid(row));
            Assert.Equal(["7", "2.8", "1.4", "3.5", "5.6", "6.3", "8.4", "14"], Regex.Matches(row, "<rect class=\"[a-z]+\" x=\"[0-9.]+\" y=\"[0-9.]+\" width=\"18\" height=\"([0-9.]+)\"/>").Select(bar => bar.Groups[1].Value));
            Assert.Contains("<span class=\"th-t\">Gain by tenth, points</span><span class=\"head-tip\" role=\"tooltip\">Edge by tenth, in points: the mean edge after costs, in points of the buy, of each tenth", WebUtility.HtmlDecode(row), StringComparison.Ordinal);
            Assert.Contains("data-h=\"Gain by tenth, points\"", row, StringComparison.Ordinal);
            Assert.DoesNotContain("$", row, StringComparison.Ordinal);
            Assert.DoesNotContain("$", PageWords.Sent(row), StringComparison.Ordinal);
        }
    }

    // The widths test's plans stand as one table with a choice of plan: each choice draws its own plan's stored figures and no
    // other's, the first drawn as the page opens.
    [Fact]
    public void EachChoiceOfPlanDrawsItsOwnTablesFigures()
    {
        var wide = new RangeWidths(1, 2);
        var plans = new[] { EquityBrief.Core.Judge.JudgeMenu.Whole, EquityBrief.Core.Judge.JudgeMenu.HalfThenGiveUp }.Select(way => BuyRanges.PickerFamily("1 week", way)).ToArray();

        RangeWidthRow Row(string family, RangeWidths? widths, string years, int bought) =>
            new("GSPC", family, widths, years, new RangeTally(1000, bought, 1000 - bought, 0, bought - 600, 10, 20), false);

        RangeWidthRow[] rows =
        [
            Row(BuyRanges.AllSetups, wide, BuyRanges.Early, 900), Row(BuyRanges.AllSetups, wide, BuyRanges.Late, 800),
            Row(plans[0], null, BuyRanges.Early, 701), Row(plans[0], wide, BuyRanges.Early, 702),
            Row(plans[1], null, BuyRanges.Early, 603), Row(plans[1], wide, BuyRanges.Early, 604),
            Row(plans[1], wide, BuyRanges.Late, 505),
        ];
        var card = WebUtility.HtmlDecode(new SinglePageApp().BuyRangeRegion(Universes.Large, new BuyRangeTableView("2026-12-01", rows) { EveryMember = true }));
        var choices = Regex.Match(card, "<div class=\"setup-switch range-choices\" data-range-choices=\"2\">.*?</details>", RegexOptions.Singleline).Value;
        var options = Regex.Matches(choices, "<option value=\"([^\"]+)\">([^<]+)</option>").Select(option => (Key: option.Groups[1].Value, Words: option.Groups[2].Value)).ToArray();

        Assert.Single(Regex.Matches(choices, "<select class=\"setup-switch-select\">"));
        Assert.Equal(plans.Select(plan => plan[BuyRanges.PickerPlan.Length..]), options.Select(option => option.Words), StringComparer.OrdinalIgnoreCase);

        foreach (var ((key, _), plan, (bought, gained)) in options.Zip(plans, new (string[], string[])[] { (["701", "702"], ["+$0.101", "+$0.102"]), (["603", "604"], ["+$0.003", "+$0.004"]) }))
        {
            var panel = Assert.Single(Regex.Matches(choices, $"<div class=\"setup-switch-panel\" data-setup=\"{key}\" data-range-of=\"{Regex.Escape(plan)}\"( hidden)?>(.*?)</table></div></div>", RegexOptions.Singleline));

            Assert.Equal(plan != plans[0], panel.Groups[1].Success);
            Assert.Equal(bought, Regex.Matches(panel.Groups[2].Value, "data-h=\"Bought\" class=\"r num\">([0-9]+) of 1,000<").Select(cell => cell.Groups[1].Value));
            Assert.Equal(gained, Regex.Matches(panel.Groups[2].Value, "data-h=\"Gain per pick\" class=\"r num\">([^<]+)<").Select(cell => cell.Groups[1].Value));
        }

        // The choice is wired by the page's one script.
        Assert.Contains(".setup-switch-input, .setup-switch-select", new SinglePageApp().Shell("T"), StringComparison.Ordinal);
    }

    // Your decisions as a list, each with its strategy, the word, the change and what came of it, and a run of readings in the
    // stored words set out one to a line behind its count; and what a score reads, the same list.
    [Fact]
    public void YourDecisionsAreAListAndAScoresReadingsStandOneToALine()
    {
        string[] readings = ["the close against its 20-day average", "relative strength", "tightness", "liquidity", "depth", "beta"];
        var words = $"the family's live rule stands from tonight as 'the live rule; ordered by a score over {string.Join(", ", readings)}'";
        var list = WebUtility.HtmlDecode(new MarkRenderer().LoopHistory(new LoopDecided(
            [
                new LoopDecisionRow("loop-test-MID-20261009T120000Z", "quality", "the learned score, ranked", LoopDecisions.Approved, null, "2026-11-09T12:00:00Z", LoopDecisions.Applied, words, "2026-11-10T12:00:00Z", 19),
                new LoopDecisionRow("loop-test-MID-20261009T120000Z", "drift", "the grid", LoopDecisions.Declined, "too young", "2026-11-08T12:00:00Z", null, null, null, 19),
                new LoopDecisionRow("loop-test-MID-20261009T120000Z", "breakout", "the grid", LoopDecisions.Approved, null, "2026-11-07T12:00:00Z", null, null, null, 19),
            ],
            [],
            [],
            null)));
        var items = Regex.Matches(list, "<li data-run=\"[^\"]+\" data-family=\"([a-z]+)\" data-decision=\"([a-z]+)\" data-outcome=\"([a-z]+)\">(.*?)</dl></li>", RegexOptions.Singleline);

        Assert.DoesNotContain("<table", list, StringComparison.Ordinal);
        Assert.Equal(["quality approved applied", "drift declined waiting", "breakout approved waiting"], items.Select(item => $"{item.Groups[1].Value} {item.Groups[2].Value} {item.Groups[3].Value}"));
        StandInOrder(SearchWords(items[0].Value), "9 Nov 2026", "Approved", "Change tried", "The learned score, ranked, the run of 9 Oct 2026", "What came of it", "Applied on 10 Nov 2026: ", "ordered by a score over 6 readings'", "The 6 readings");
        StandInOrder(SearchWords(items[1].Value), "8 Nov 2026", "Declined", "Why you declined it", "too young", "What came of it", "Nothing, as declined");
        StandInOrder(SearchWords(items[2].Value), "7 Nov 2026", "Approved", "What came of it", "Waiting for the next night");
        Assert.Equal(readings, Regex.Matches(items[0].Value, "<li>([^<]+)</li>").Select(line => line.Groups[1].Value));
        Assert.DoesNotContain("relative strength, tightness", list, StringComparison.Ordinal);

        var reads = WebUtility.HtmlDecode(MarkRenderer.ScoreReads($"another score; ordered by a score over {string.Join(", ", readings)}, a score under 0.1"));

        Assert.Contains($"data-score-reads=\"{readings.Length}\"", reads, StringComparison.Ordinal);
        Assert.Equal(readings.Length, Regex.Count(reads, "<li>[^<]+</li>"));
        Assert.DoesNotContain("relative strength, ", reads, StringComparison.Ordinal);
    }

    // A change the operator gave their word on by itself stands among their decisions at the day it began, counted as approved: what it
    // changed and the nights it runs, or ran where they took it back. An approval they never gave is still none of theirs beside it.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    [Fact]
    public void AChangeTheOperatorGaveTheirWordOnByItselfStandsAmongTheirDecisions()
    {
        const string Withdrawn = "loop-test-GSPC-20261107T192031Z";
        const string Score = "the learned score, ordering the list";
        const string Applied = "Nothing for you to do. It was applied on your word.";
        const string Bought = "What it changed It buys every pick at the next open, inside a price range, and no longer waits for a lower price.";

        static LoopOwnWord Own(int number, DateOnly from, DateOnly? until, string why) =>
            new("drift", new RevisionView(number, from, until, "constructed") { Reason = new RevisionReason("drift-400", from, why + ", on the operator's word.", "the decision \"constructed\"") });

        static LoopDecisionRow Declined(string day) =>
            new("loop-test-MID-20261009T120000Z", "breakout", "the grid", LoopDecisions.Declined, "too young", day + "T12:00:00Z", null, null, null, 19);

        static (string Said, string[] Rows) Drawn(LoopDecided decided) => (
            MarkRenderer.LoopDecisionsSaid(decided),
            [.. Regex.Matches(WebUtility.HtmlDecode(new MarkRenderer().LoopHistory(decided)), "<li data-[a-z-]+=\"[^\"]*\" data-family=.*?</li>", RegexOptions.Singleline).Select(row => SearchWords(row.Value).Trim())]);

        var none = new LoopDecided([], [], [], null);
        var began = Own(5, new(2026, 12, 28), null, "It buys every pick at the next open, inside a price range, and no longer waits for a lower price");
        var ended = Own(5, new(2026, 12, 28), new DateOnly(2027, 1, 4), "It buys every pick at the next open, inside a price range, and no longer waits for a lower price");
        var back = Own(6, new(2027, 1, 5), null, "It went back to the settings of revision 4");
        var row = $"{Applied} 28 Dec 2026 Strong earnings Approved {Bought} What came of it Strong earnings runs it as revision 5 from the night of 28 Dec 2026.";

        Assert.Equal(("You have not yet given your word on any change on this index.", 0), (Drawn(none).Said, Drawn(none).Rows.Length));
        Assert.Contains("No proposal on this index holds your word yet", new MarkRenderer().LoopHistory(none), StringComparison.Ordinal);

        var (said, rows) = Drawn(none with { Own = [began] });

        Assert.Equal("You gave your word on 1 change on this index: 1 approved and 0 declined.", said);
        Assert.Equal([row], rows);

        // Taken back a week later, it is two words given, each with its own nights.
        (said, rows) = Drawn(none with { Own = [back, ended] });

        Assert.Equal("You gave your word on 2 changes on this index: 2 approved and 0 declined.", said);
        Assert.Equal(
            [
                $"{Applied} 5 Jan 2027 Strong earnings Approved What it changed It went back to the settings of revision 4. What came of it Strong earnings runs it as revision 6 from the night of 5 Jan 2027.",
                $"{Applied} 28 Dec 2026 Strong earnings Approved {Bought} What came of it Strong earnings ran it as revision 5 from 28 Dec 2026 to 4 Jan 2027.",
            ],
            rows);

        // Between a change a monthly run put to them after it and one before it, in the order of their days.
        (said, rows) = Drawn(new LoopDecided([Declined("2027-01-09"), Declined("2026-11-08")], [], [], null) { Own = [began] });

        Assert.Equal("You gave your word on 3 changes on this index: 1 approved and 2 declined.", said);
        Assert.Equal(3, rows.Length);
        Assert.Contains("9 Jan 2027 Breakout Declined", rows[0], StringComparison.Ordinal);
        Assert.Equal(row, rows[1]);
        Assert.Contains("8 Nov 2026 Breakout Declined", rows[2], StringComparison.Ordinal);

        // Beside an approval they did not give, which alone leaves no change approved.
        var recorded = new LoopDecisionRow(Withdrawn, "quality", Score, LoopDecisions.Approved, null, "2026-11-09T19:46:39Z", LoopDecisions.Applied, "the running revision", "2026-11-10T21:43:50Z", 19)
        {
            Withdrawal = LoopDecisions.WithdrawalOf("GSPC", Withdrawn, "quality", Score),
        };

        Assert.Equal("No change approved by you on this index.", Drawn(new LoopDecided([recorded], [], [], null)).Said);
        Assert.Equal("You gave your word on 1 change on this index: 1 approved and 0 declined.", Drawn(new LoopDecided([recorded], [], [], null) { Own = [began] }).Said);
    }

    // A search whose largest results left out come to nothing at all misses that check; two that found nothing say why once at the
    // top; the bars' key names the darker bar today's rule; and a change still judged is a row of a list.
    [Fact]
    public async Task ASearchThatComesToNothingMissesItsCheckAndSearchesThatFoundNothingSayWhyOnce()
    {
        using var store = SearchesStore();

        LoopProposalRow(store, "breakout", "winners against losers, ranked 1", null, "the breakout rule today", "risks", 350, null, 0, 0, 2, 0, "0", 1, "0.141", 0);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=400&strategy=breakout"));

        Assert.Equal(2, Regex.Count(page, "<li data-part=\"trimmed\" data-trimmed=\"0\"[^>]* data-met=\"false\"><span class=\"cu-tick\" aria-hidden=\"true\">\u2717</span>"));
        Assert.Contains("How its test years were run", PageWords.Sent(page), StringComparison.Ordinal);
        Assert.Empty(RepeatedSentences.Past(PageWords.Sent(page)));
        Assert.Contains("<span class=\"cu-key cu-key-rule\"></span>Today's rule <span class=\"cu-key cu-key-change\"></span>The chosen setting", page, StringComparison.Ordinal);
        Assert.Equal("No setting had enough trades and good years", ReaderText.Page("<p>No setting met the floors</p>")[3..^4]);

        var proposal = new LoopProposalRow("pullback", "the grid", "the change", "the pullback rule today", "risks", 400, 19, 0.0001, true, true, 4, 3, 1.5, true, 0.1, 3, true);
        var still = new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Mid, [new StillJudged(proposal, [], "2026-10", null, null), new StillJudged(proposal with { Proposal = "another" }, [], "2026-10", null, null)], new DateOnly(2026, 11, 20));

        Assert.Equal(2, Regex.Count(still, "<li class=\"cu-still\" data-still=[^>]*>.*?</li>", RegexOptions.Singleline));
    }

    // On a phone a wide table of the workings draws no row of headings and each figure under its own.
    [Fact]
    public async Task OnAPhoneEachFigureOfTheYearsStandsUnderItsOwnHeading()
    {
        using var store = SearchesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the years went undrawn");

        const string Read = """
            (async () => {
              for (let tries = 0; tries < 300 && !document.querySelector('.loop-years'); tries++) { await new Promise((done) => setTimeout(done, 50)); }
              document.querySelectorAll('details').forEach((one) => { one.open = true; });
              const table = document.querySelector('.loop-years');
              const cells = [...table.querySelectorAll('td[data-h]')];
              return JSON.stringify({ heads: table.querySelector('thead').getBoundingClientRect().height, cells: cells.length, named: cells.filter((cell) => getComputedStyle(cell, '::before').content === '"' + cell.getAttribute('data-h') + '"').length });
            })()
            """;

        using var driven = System.Text.Json.JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/#/loop?universe=400&strategy=drift", EquityBrief.Web.Cloudflare.SiteCopy.Windows.OrderBy(window => window.Width).First(), Read));

        Assert.Equal(0, driven.RootElement.GetProperty("heads").GetDouble());
        Assert.True(driven.RootElement.GetProperty("cells").GetInt32() > 0, "the years drew no cell");
        Assert.Equal(driven.RootElement.GetProperty("cells").GetInt32(), driven.RootElement.GetProperty("named").GetInt32());
    }
}
