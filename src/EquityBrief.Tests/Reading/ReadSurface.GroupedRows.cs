using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Analysts;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Providers;
using EquityBrief.Api.Passes;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From 26.8 rows sharing a key stand in one group with its count, every row inside as it stood before, the groups in the order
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
        var rows = Regex.Matches(notBought, "<tr data-row data-row-of=\"" + SinglePageApp.UnboughtCounted + "\"[^>]*><td><b><a href=\"[^\"]*\">([A-Z]+)</a>").Select(row => row.Groups[1].Value).ToArray();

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
    }
}
