using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Analysts;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Api.Passes;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Rows sharing a key stand in one group with its count, every row inside as it stood before, the groups in the order
// of each one's newest row and each group's rows newest first: a stock's firm actions by firm, the queue's settled days by
// what they came to, and the picker's picks not bought by why. Every idea tested counts the monthly run's searches that tested
// nothing apart from its ideas, the two adding to the rows the notebook stores on the index.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public partial class ReadSurface
{
    // Each group a table draws by its key, with the rows it holds, read off the markup.
    static IReadOnlyList<(string Key, int Count, int Rows)> GroupsDrawn(string markup) =>
    [
        .. Regex.Matches(markup, "<tbody class=\"row-group\" data-grouped data-group=\"([^\"]*)\" data-count=\"(\\d+)\">(.*?)</tbody>", RegexOptions.Singleline)
            .Select(group => (WebUtility.HtmlDecode(group.Groups[1].Value), int.Parse(group.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), Regex.Count(group.Groups[3].Value, "<tr\\b(?![^>]*group-head)"))),
    ];

    [Fact]
    public void AStocksFirmActionsStandByFirmEveryActionOnceAndNewestFirst()
    {
        static YahooAction Action(string firm, int day) =>
            new(new DateTimeOffset(2026, 10, day, 14, 0, 0, TimeSpan.Zero), firm, "main", "Buy", "Buy", 20m, 21m, "Raises");

        // As Yahoo answers them, newest first.
        YahooAction[] actions = [Action("Firm A", 12), Action("Firm B", 11), Action("Firm A", 10), Action("Firm C", 9), Action("Firm A", 8), Action("Firm C", 7)];
        var drawn = new MarkRenderer().FirmActions("AAA", new YahooAnalystView(new DateTimeOffset(2026, 10, 13, 14, 0, 0, TimeSpan.Zero), new YahooAnalystAnswer(null, null, null, null, null, null, null, [], actions)));
        var rows = Regex.Matches(drawn, "<tr data-graded=\"([^\"]+)\" data-firm=\"([^\"]+)\"").Select(row => (Day: row.Groups[1].Value, Firm: row.Groups[2].Value)).ToArray();

        // Every action drawn once, as it stood before it was grouped.
        Assert.Equal(actions.Select(action => (action.GradedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), action.Firm)).Order(), rows.Order());

        // Firm A first, its newest the newest of all; then Firm B's one; then Firm C; each firm's newest first.
        Assert.Equal(["Firm A", "Firm A", "Firm A", "Firm B", "Firm C", "Firm C"], rows.Select(row => row.Firm));
        Assert.Equal(["2026-10-12", "2026-10-10", "2026-10-08", "2026-10-11", "2026-10-09", "2026-10-07"], rows.Select(row => row.Day));
        Assert.Equal([("Firm A", 3, 3), ("Firm C", 2, 2)], GroupsDrawn(drawn));
        Assert.Contains("Firm A <span class=\"group-count\">3 actions</span>", drawn, StringComparison.Ordinal);
        Assert.Empty(RepeatedRows.Past(drawn));
    }

    [Fact]
    public void TheQueuesSettledDaysStandByWhatTheyCameToEveryRowOnce()
    {
        QueuedCell[] held =
        [
            Queued("AAPL", "2026-09-20T10:00:00Z", ResearchRequests.Written),
            Queued("MSFT", "2026-09-20T11:00:00Z", ResearchRequests.Withdrawn, "taken out of the queue before it was written"),
            Queued("KEYS", "2026-09-20T12:00:00Z", ResearchRequests.Written),
            Queued("INCY", "2026-09-20T13:00:00Z", ResearchRequests.Withdrawn, "taken out of the queue before it was written"),
            Queued("SPGI", "2026-09-20T14:00:00Z", ResearchRequests.Refused, "the pass came to unavailable"),
            Queued("CHYM", "2026-09-20T15:00:00Z", ResearchRequests.Written),
        ];

        var page = QueuePage(held);
        var settled = DrawnRequests(page).Where(row => row.Region == "settled").Select(row => row.Ticker).ToArray();

        // Every request drawn once, as it stood before it was grouped.
        Assert.Equal(held.Select(cell => cell.Ticker).Order(), settled.Order());

        // The written three first, their newest the newest of all; the refused one alone; then the two withdrawn.
        Assert.Equal(["CHYM", "KEYS", "AAPL", "SPGI", "INCY", "MSFT"], settled);
        Assert.Equal([(ResearchRequests.Written + "\n", 3, 3), (ResearchRequests.Withdrawn + "\ntaken out of the queue before it was written", 2, 2)], GroupsDrawn(page));
        Assert.Contains("withdrawn: taken out of the queue before it was written <span class=\"group-count\">2 stocks and days</span>", page, StringComparison.Ordinal);

        // Why is said once, by the group: each row keeps its stock, its day and its time, and the one row alone in its outcome says its own.
        Assert.Single(Regex.Matches(Regex.Replace(page, "<[^>]+>", " "), "taken out of the queue before it was written"));
        Assert.Contains("<td>the pass came to unavailable</td></tr>", page, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePickersPicksNotBoughtStandByWhyEveryPickOnce()
    {
        static JudgeCardView Pick(string ticker, int day, string why) =>
            new JudgeCardView(1, 1, ticker, null, null, null, "r", 100m, 98m, 104m, null, "1 week", JudgeMenu.Whole)
            {
                Night = new DateOnly(2026, 12, day),
                Held = new JudgeHeld(new DateOnly(2026, 12, day), 0m, null, null, null, null, null, null, why),
            };

        JudgeCardView[] picks = [Pick("CCC", 3, PaperAccount.UnderTheCash), Pick("BBB", 2, PaperAccount.HeldAlready), Pick("AAA", 1, PaperAccount.UnderTheCash), Pick("DDD", 4, "its order ended unfilled"), Pick("EEE", 5, PaperAccount.UnderTheCash)];
        var drawn = SinglePageApp.WaitingTrades(new JudgeVersionView(1, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), picks, new JudgeScoreboard(0, 0, null, null, 300), []), new JudgeTradesLink("500"));
        var notBought = Regex.Match(drawn, "<details class=\"ap-notbought\".*?</details>", RegexOptions.Singleline).Value;
        var rows = Regex.Matches(notBought, "<tr data-row data-row-of=\"" + SinglePageApp.UnboughtCounted + "\"[^>]*><td[^>]*><span class=\"cell\"><b><a href=\"[^\"]*\">([A-Z]+)</a>").Select(row => row.Groups[1].Value).ToArray();

        // Every pick its account bought nothing of drawn once, as it stood before it was grouped.
        Assert.Equal(picks.Select(pick => pick.Ticker).Order(), rows.Order());

        // The three with no cash first, their newest the newest of all; then the order that ended; then the one held already.
        Assert.Equal(["EEE", "CCC", "AAA", "DDD", "BBB"], rows);
        Assert.Equal([3], GroupsDrawn(notBought).Select(group => group.Rows));
        Assert.Equal(3, GroupsDrawn(notBought).Single().Count);
        Assert.Contains("<span class=\"group-count\">3 picks</span>", notBought, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryIdeaTestedCountsTheSearchesThatTestedNothingApartAndTheTwoAddToTheStoredRows()
    {
        using var store = new TemporaryStore().Migrated();
        var nothing = EquityBrief.Core.Loop.IdeaTester.ChoseNothing.Replace("'", "''", StringComparison.Ordinal);

        store.Execute(
            "INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id) VALUES "
            + "('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'dip', 'the exits menu: take profit at 1.5 times the risk, against the rule today.', NULL, NULL, NULL, NULL, NULL, 12, 0.2, 0.004167, 'failed', 'Fell short on its gate.', '2026-11-07', 'fill-1'), "
            + "('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'pullback', 'the entries menu: buy a day later, against the rule today.', NULL, NULL, NULL, NULL, NULL, 12, 0.3, 0.004167, 'failed', 'Fell short on its gate.', '2026-11-07', 'fill-1'), "
            + $"('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'dip', 'the settings menu, against the rule today.', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'failed', '{nothing}', '2026-11-07', 'fill-1'), "
            + $"('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'breakout', 'the settings menu, against the rule today.', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'failed', '{nothing}', '2026-11-07', 'fill-1'), "
            + $"('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'earnings', 'the settings menu, against the rule today.', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'failed', '{nothing}', '2026-11-07', 'fill-1');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600&part=notebook"));
        var ideas = int.Parse(Regex.Match(page, "data-notebook=\"count\">(\\d+) idea").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var searches = int.Parse(Regex.Match(page, "Beside them, (\\d+) searches of the monthly run found nothing better than today's rule, so tested no change\\.").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var tab = int.Parse(Regex.Match(page, "class=\"lt-count\"[^>]*>(\\d+)<").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var stored = int.Parse(Rows(store, "SELECT COUNT(*) FROM notebook WHERE index_code = 'SML';").Single()[0], System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal((2, 3, 2), (ideas, searches, tab));
        Assert.Equal(stored, ideas + searches);

        // A search that tested no change stands under no verdict: two of one strategy's are a group of searches, and the page narrowed
        // to the failed ideas holds the two real ones alone.
        store.Execute(
            "INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id) VALUES "
            + $"('2026-11-15T10:00:00Z', 'the monthly run', 'SML', 'breakout', 'the exits menu, against the rule today.', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'failed', '{nothing}', '2026-11-07', 'fill-1');");

        page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600&part=notebook"));

        Assert.Contains("The monthly run, Breakout: " + SinglePageApp.SearchesFoundNothing + " <span class=\"group-count\">2 searches</span>", page, StringComparison.Ordinal);
        Assert.Equal(4, Regex.Matches(page, "<td data-h=\"Verdict and why\"><b>Tested no change</b>").Count);
        Assert.Equal(2, Regex.Matches(page, "<td data-h=\"Verdict and why\"><b>Failed</b>").Count);

        var failed = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600&part=notebook&verdict=failed"));

        Assert.Equal(2, Regex.Matches(failed, "<td data-h=\"Verdict and why\">").Count);
        Assert.DoesNotContain("Tested no change", failed, StringComparison.Ordinal);
    }

    // see: A table of records is named in section 17 and passes over the repeated-rows check alone
    [Fact]
    public void ATableOfRecordsTheRowNamesPassesTheRepeatedRowsCheckAndNoOtherTableDoes()
    {
        var rows = string.Concat(Enumerable.Range(1, RepeatedRows.Rows).Select(day => $"<tr><td>{day} Dec</td><td>cost of sales by its segment</td></tr>"));
        string Table(string mark) => $"<table class=\"numbers-segments\"{mark}><tbody>{rows}</tbody></table>";

        Assert.Single(RepeatedRows.Past(Table(string.Empty)));
        Assert.Single(RepeatedRows.Past(Table(" data-records=\"a table the row does not name\"")));
        Assert.Single(RepeatedRows.Past("<div data-records=\"" + RepeatedRows.FilingSegments + "\">" + Table(string.Empty) + "</div>"));
        Assert.Empty(RepeatedRows.Past(Table(RepeatedRows.Records(RepeatedRows.FilingSegments))));

        // The row lists every table of records the code marks, each once and in the code's order.
        var limit = Regex.Match(EquityBrief.Tests.Checks.Corpus.Read("docs/ARCHITECTURE.html"), "<tr><td>A table's repeated rows</td><td>(.*?)</td>", RegexOptions.Singleline).Groups[1].Value;
        var listed = Regex.Match(limit, "which every other check still holds: (.*?) \\(see:").Groups[1].Value.Split("; ");

        Assert.Equal(RepeatedRows.RecordTables, listed);
    }

    [Fact]
    public void AStocksBigMovesStandByTheirCauseEveryMoveOnceAndLargestFirst()
    {
        static MoveCell Move(int rank, EquityBrief.Core.Moves.MoveCause cause) =>
            new(new DateOnly(2026, 6, rank), 5, 20 - rank, rank, Taken: cause);

        var none = new EquityBrief.Core.Moves.MoveCause(EquityBrief.Core.Moves.MoveCauses.Neither, null, [], [], []);
        var printed = new EquityBrief.Core.Moves.MoveCause(EquityBrief.Core.Moves.MoveCauses.Filed, null, [], [new EquityBrief.Core.Moves.CausePrint(new DateOnly(2026, 5, 27), "after", new DateOnly(2026, 5, 28))], []);
        var written = new EquityBrief.Core.Moves.MoveCause(EquityBrief.Core.Moves.MoveCauses.Research, "The company raised its outlook.", [], [], []);
        MoveCell[] moves = [Move(1, printed), Move(2, none), Move(3, written), Move(4, none), Move(5, printed), Move(6, none), Move(7, none), Move(8, none)];

        var drawn = new MarkRenderer().MovesTable("AAA", moves);
        var ranks = Regex.Matches(drawn, "<tr id=\"move-AAA-(\\d+)\"").Select(row => int.Parse(row.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

        // Every move drawn once; the results reported inside the move first, as its largest is; then those with no cause
        // found; then the one research explains, each group's largest first.
        Assert.Equal([1, 5, 2, 4, 6, 7, 8, 3], ranks);
        Assert.Equal([("filed, the earnings calendar", 2, 2), ("no cause found", 5, 5)], GroupsDrawn(drawn));
        Assert.Contains("No cause found in the stored news or filings <span class=\"group-count\">5 moves</span>", drawn, StringComparison.Ordinal);
        Assert.Empty(RepeatedRows.Past(drawn));
    }

    [Fact]
    public void AStocksInsiderTradesStandByInsiderEveryTradeOnceAndNewestFirst()
    {
        static EquityBrief.Core.Insiders.InsiderTradeLine Line(string who, int day) =>
            new(who, "General Manager, Home Power Gen.", new DateOnly(2026, 10, day), new DateOnly(2026, 10, day), false, 100m, 10m, 1_000m, true);

        // As the view gives them, newest first.
        EquityBrief.Core.Insiders.InsiderTradeLine[] lines = [Line("Smith Ann", 12), Line("Jones Bo", 11), Line("Smith Ann", 10), Line("Lee Cy", 9), Line("Smith Ann", 8), Line("Lee Cy", 7)];
        var totals = new EquityBrief.Core.Insiders.InsiderTotals(0m, 6_000m, 0, 3);
        var drawn = new MarkRenderer().InsiderTrades(new EquityBrief.Core.Insiders.InsiderView(lines, totals, totals, 0, 0, 0, 0, null));
        var rows = Regex.Matches(drawn, "data-traded=\"([^\"]+)\" data-filed=\"[^\"]+\"><td data-as-filed>([^<]+)</td>").Select(row => (Who: row.Groups[2].Value, Day: row.Groups[1].Value)).ToArray();

        Assert.Equal(["Smith Ann", "Smith Ann", "Smith Ann", "Jones Bo", "Lee Cy", "Lee Cy"], rows.Select(row => row.Who));
        Assert.Equal(["2026-10-12", "2026-10-10", "2026-10-08", "2026-10-11", "2026-10-09", "2026-10-07"], rows.Select(row => row.Day));
        Assert.Equal([("Smith Ann", 3, 3), ("Lee Cy", 2, 2)], GroupsDrawn(drawn));
        Assert.Empty(RepeatedRows.Past(drawn));

        // A title as the company filed it, its short words ending in points, is no sentence the page says.
        Assert.Equal(6, Regex.Count(drawn, "<td data-as-filed>General Manager, Home Power Gen\\.</td>"));
        Assert.Empty(RepeatedSentences.Past(drawn));
    }

    [Fact]
    public void TheRunPagesStepsStandByStepAndItsChecksOfThePicksByWhatEachCameTo()
    {
        static StageRow Stage(string stage, int minute) =>
            new(stage, new DateTimeOffset(2026, 12, 15, 5, minute, 0, TimeSpan.Zero), 1, 0, 0, 1, "0", "answered", "answered the ticker asked at the detail");

        // The replays each name the rule they ran, which differ by their figures alone, and stand by the kind of step.
        StageRow[] stages =
        [
            Stage("analysts", 1), Stage("read-api", 2), Stage("analysts", 3), Stage("analysts", 4), Stage("analysts", 5), Stage("analysts", 6), Stage("analysts", 7),
            .. Enumerable.Range(1, 5).Select(rank => Stage($"family-replay: the rule at buy at {rank} in 9", 10 + rank)),
        ];
        var header = new MarkRenderer().OperationalHeader(new DateOnly(2026, 12, 15), stages);

        Assert.Equal(stages.Length, Regex.Count(header, "<tr data-stage="));
        Assert.Equal([("A stock's analysts read", 6, 6), ("A strategy replayed over past nights", 5, 5)], GroupsDrawn(header));
        Assert.Contains("A stock's analysts read <span class=\"group-count\">ran 6 times</span>", header, StringComparison.Ordinal);
        Assert.Empty(RepeatedRows.Past(header));

        static PicksProofResult Proof(int day, string outcome) =>
            new(new DateOnly(2026, 12, day), new DateTimeOffset(2026, 12, day + 1, 6, 0, 0, TimeSpan.Zero), outcome, outcome == PicksProofResult.Passed ? 0 : 1, []);

        PicksProofResult[] proofs = [Proof(16, PicksProofResult.Failed), .. Enumerable.Range(10, 6).Reverse().Select(day => Proof(day, PicksProofResult.Passed))];
        var card = MarkRenderer.ProofCard(proofs);
        var nights = Regex.Matches(card, "data-proof-night=\"([^\"]+)\"").Select(night => night.Groups[1].Value).ToArray();

        Assert.Equal(["2026-12-16", "2026-12-15", "2026-12-14", "2026-12-13", "2026-12-12", "2026-12-11", "2026-12-10"], nights);
        Assert.Equal([("Every page matched", 6, 6)], GroupsDrawn(card));
        Assert.Empty(RepeatedRows.Past(card));
    }
}
