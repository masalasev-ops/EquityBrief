using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// A rule's own page draws the newest finished sums run's rows on four cards, works none of them, and says before any run
// that none is worked out yet; the sweep holds each card to its stored row and finds each planted fault of its kinds.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public partial class ReadSurface
{
    internal static string[] VerdictPageRows =>
    [
        CheckReach.Key("15.21 Paper trading", "How a rule reached its revision"),
        CheckReach.Key("15.21 Paper trading", "If you had followed it as an account"),
        CheckReach.Key("15.21 Paper trading", "Year by year, and in rising and falling markets"),
        CheckReach.Key("15.21 Paper trading", "Where its result came from"),
    ];

    const string SumsRun = "verdict-sums-20261205T140000Z";

    const string RulePageRoute = "/screens/paper/rule/breakout";

    const string FirstWhy = "Its first settings came from the long test of its rule.";

    const string SecondWhy = "Its market switch reads the index against its 200-day average.";

    // A finished sums run on the S&P 500 for the breakout: its long half being rebuilt; its half from 2019 walked, with its
    // fall back to its high, three years and two sides of the 200-day average; its live line ten weeks in; and its first two
    // revisions, each with its reason. Its half from 2019 says when its first trade was bought where one is given, as a run
    // since that day was stored does.
    internal static void SumsRows(TemporaryStore store, string run = SumsRun, string started = "2026-12-05T14:00:00Z", string? firstBought = null)
    {
        var bought = firstBought is null ? "NULL" : "'" + firstBought + "'";

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{run}', 'verdict-sums', '{started}', '{started}', 'ok', 12, 0, 0, '0', NULL);");

        const string Columns = "run_id, index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge, taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back, fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back, fund_fall_weeks, worked_at, beta, beta_picks, no_beta, after_beta, after_beta_picks, sector_picks, sector_lone, no_sector, sector_edge, every_edge, sector_why, picking_picks, picking_beat, picking_share, first_bought";

        store.Execute(
            $"INSERT INTO verdict_account ({Columns}) VALUES " +
            $"('{run}', 'GSPC', 'breakout', 'long', 'rebuilding', 'the long ledger is being rebuilt', NULL, NULL, 0, 0, NULL, 0, 0, 0, 0, 0, '100000', NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'SPY', NULL, NULL, NULL, NULL, NULL, NULL, NULL, '{started}', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL), " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 'walked', NULL, '2019-01-02', '2026-12-04', 6, 6, 0.25, 40, 2, 0, 0, 413, '100000', '131000', 1.2345, 0.123, '2023-03-01', '2023-06-01', '2023-09-01', 13, 'SPY', '180000', 0.8, 0.05, '2023-02-01', '2023-03-01', '2023-04-03', 4, '{started}', 1.3, 6, 1, 0.1, 5, 6, 1, 0, 0.2, 0.3, NULL, 6, 4, 0.6667, {bought}), " +
            $"('{run}', 'GSPC', 'breakout', 'live', 'walked', NULL, '2026-09-28', '2026-12-04', 2, 2, NULL, 2, 0, 0, 0, 10, '100000', '100500', NULL, NULL, NULL, NULL, NULL, NULL, 'SPY', '101000', NULL, NULL, NULL, NULL, NULL, NULL, '{started}', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL);");
        store.Execute(
            "INSERT INTO verdict_year (run_id, index_code, family, half, year, picks, edge, call, complete) VALUES " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 2023, 3, 0.5, 'better', 1), " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 2024, 2, -0.25, 'worse', 1), " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 2026, 1, 0.1, 'better', 0);");
        store.Execute(
            "INSERT INTO verdict_market (run_id, index_code, family, half, side, series, picks, edge) VALUES " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 'above', 'GSPC', 4, 0.4), " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 'below', 'GSPC', 2, -0.05), " +
            $"('{run}', 'GSPC', 'breakout', 'recent', 'no average', 'GSPC', 0, NULL);");
        store.Execute(
            "INSERT INTO verdict_revision (run_id, index_code, family, number, first_session, last_session, changed, why, why_from, next_changed, trades, closed, result, edge, altered, walked, differing, altered_words, compared, never_compared) VALUES " +
            $"('{run}', 'GSPC', 'breakout', 1, '2026-01-02', '2026-09-25', 'Its first settings', '{FirstWhy}', 'the entry \"18.3 - the breakout\"', NULL, 3, 2, 0.5, 0.125, 'first', NULL, NULL, 'Its first revision', 1, '{{\"no plan\":1}}'), " +
            $"('{run}', 'GSPC', 'breakout', 2, '2026-09-28', NULL, 'Its market switch', '{SecondWhy}', 'the decision \"The breakout and the earnings drift each register a variant listing only on nights its market switch is open, each family registered again whole and its records replayed\"', NULL, 2, 1, 1.0, -0.375, 'differs', 3, 1, 'Yes: 1 of its 3 trades are ones revision 1 would not have bought', 1, '{{}}');");
    }

    static async Task<string> RulePageOver(TemporaryStore store)
    {
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        return await client.GetStringAsync(RulePageRoute);
    }

    static Task<VerdictSumsView?> StoredSums(TemporaryStore store) => Api(store).VerdictSumsAsync("GSPC");

    // The four cards over the stored rows: the long half being rebuilt in each card that draws it, the half from 2019 as its
    // rows give it beside SPY, the live line ten weeks in with sixteen to go, the years with one of two complete years
    // better, the sides summing to the years, and the rule's first settings, which changed nothing and so give no reason.
    [Fact]
    public async Task ARulesPageDrawsItsFourCardsFromTheNewestSumsRunsRows()
    {
        using var store = await PaperVariantsStore();

        SumsRows(store);

        var page = await RulePageOver(store);
        var words = WebUtility.HtmlDecode(page);

        foreach (var (card, _) in SiteSweep.SumsCards)
        {
            Assert.Contains("data-card=\"" + card + "\"", page, StringComparison.Ordinal);
        }

        Assert.Contains("<td data-h=\"To 2018, the long test\" data-half=\"long\" data-state=\"rebuilding\">Being rebuilt</td>", page, StringComparison.Ordinal);
        Assert.Contains("<td data-h=\"2023 to now\" data-half=\"recent\" data-state=\"walked\">1.23 (SPY: 0.80)</td>", page, StringComparison.Ordinal);
        Assert.Contains("-12.3%, from its high on 1 Mar 2023 to its low on 1 Jun 2023 (SPY: -5.0%)", words, StringComparison.Ordinal);
        Assert.Contains("13 weeks after the low (SPY: 4 weeks)", words, StringComparison.Ordinal);
        Assert.Contains("40, and 2 it had no cash for", words, StringComparison.Ordinal);
        Assert.Contains("Both count dividends: the past prices of the stocks and of the fund already have every dividend in them.", words, StringComparison.Ordinal);
        Assert.Contains("Since it started running on 28 Sep 2026: 10 weeks of results. A Sharpe ratio and a worst fall need 26 weeks, so they show here in 16 more weeks.", words, StringComparison.Ordinal);
        Assert.Contains("Better in 1 of 2 complete years.", words, StringComparison.Ordinal);
        Assert.Contains("<tr data-year=\"2026\"><td>2026, so far</td>", page, StringComparison.Ordinal);
        Assert.Contains("$0.40 more per $1 risked", words, StringComparison.Ordinal);
        Assert.Contains("1.30: its picks moved 1.30 times as much as the S&P 500 on average. The index itself is 1.", words, StringComparison.Ordinal);
        Assert.Contains("$0.10 more per $1 risked than SPY made over the same days at that jumpiness, over 5 of its 6 trades. Its record is $0.25 more per $1 risked than the index's other stocks bought the same way, over all 6 of its trades.", words, StringComparison.Ordinal);
        Assert.Contains("$0.20 more per $1 risked than the index's other stocks in the same sector, bought and sold the same way on the same days, against $0.30 more than every other stock. Both are over all 6 of its trades.", words, StringComparison.Ordinal);
        Assert.DoesNotContain(SiteSweep.Counted(page, SinglePageApp.PaperRuleRoute + "breakout", new Dictionary<string, SiteSweep.Drawn>(), away: false), found => found.Words.Contains("is a count the sweep cannot hold to rows", StringComparison.Ordinal));
        Assert.Contains("<th>Year</th><th class=\"r\">Picks</th>", page, StringComparison.Ordinal);
        Assert.Contains("data-picks-counted>" + MarkRenderer.EveryPickCounted, words, StringComparison.Ordinal);
        Assert.Contains("<td data-edge=\"0.125\"><span data-record-count data-closed=\"2\" data-compared=\"1\" data-waiting=\"0\">$0.13 more per $1 risked than the index's other stocks bought the same way, over 1 of 2 closed trades, 1 not compared because it was bought before the rule had a plan to compare with</span></td><td data-altered=\"first\">Its first revision</td>", page, StringComparison.Ordinal);
        Assert.Contains("67% of its picks rose more than the S&P 500's middle stock over the days they were owned, over all 6 of its trades. Its record is $0.25 more per $1 risked", words, StringComparison.Ordinal);
        Assert.Contains("2023 to now: 1 pick was the only stock of its sector that night and is left out of the same-sector line.", words, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.SourcesFoot, words, StringComparison.Ordinal);
        Assert.Contains("Worked out on 5 Dec 2026 from the store as it stood that day.", words, StringComparison.Ordinal);
        Assert.Contains("<tr data-revision=\"1\" data-running=\"yes\" data-why=\"none\"><td>Revision 1</td><td>Since 2 Jan 2026</td><td>Its first settings</td><td>-</td></tr>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(FirstWhy, words, StringComparison.Ordinal);
        Assert.DoesNotContain("18.3", words, StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.NotWorkedOut, words, StringComparison.Ordinal);
        Assert.DoesNotContain(RevisionReasons.NoReason, words, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.SumsFaults(page, await StoredSums(store)));
    }

    // The same rows from a run worked since the years from 2019 are the long test's own trades: the year table counts trades and
    // says a pick that never filled is in none of them, where a run worked the day before that counts every pick.
    [Theory]
    [InlineData("2026-12-26T14:00:00Z", "Picks", MarkRenderer.EveryPickCounted, MarkRenderer.TradesCounted)]
    [InlineData("2026-12-27T14:00:00Z", "Trades closed", MarkRenderer.TradesCounted, MarkRenderer.EveryPickCounted)]
    public async Task AYearTableSaysWhatItsRunCounted(string worked, string heading, string said, string other)
    {
        using var store = await PaperVariantsStore();

        SumsRows(store, started: worked);

        var page = await RulePageOver(store);
        var words = WebUtility.HtmlDecode(page);

        Assert.Contains($"<th>Year</th><th class=\"r\">{heading}</th>", page, StringComparison.Ordinal);
        Assert.Contains("data-picks-counted>" + said, words, StringComparison.Ordinal);
        Assert.DoesNotContain(other, words, StringComparison.Ordinal);
        Assert.Contains($"4 {(heading == "Picks" ? "picks" : "trades")}</td>", page, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.SumsFaults(page, await StoredSums(store)));
    }

    // A rule at its second revision: the history card says when that one started, what the rule did before it and does now and why, in
    // the words written for a reader and none of the register's, and draws no row of the first, naming it only by the way to the page
    // the versions before it stand on. Beneath, the running one's own trades, result and comparison, and whether its change altered a
    // trade. An address naming the first draws the rule's page as it stands.
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    [Fact]
    public void TheHistoryCardSaysWhatTheRunningRevisionChangedAndWhyAndDrawsNoneBeforeIt()
    {
        var night = new DateOnly(2026, 12, 2);
        var improving = new PaperAccountView("list-improving", "improving", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16))
        {
            Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), null), new RevisionView(2, new DateOnly(2026, 11, 16), null, "Its stop sits two typical moves under")],
        };
        var closed = new PaperBoughtView("list-improving", "improving", "C01", null, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6), 10m, 9m, 12m, false, 63, new DateOnly(2026, 10, 20), null, new PaperEnded(12m, 2, 0.2, "took profit", 5, null), [], null) { Shares = 10 };
        const string Older = "#/paper/older?universe=500&of=improving";
        var stored = new VerdictSumsView("verdict-sums-20261205T140000Z", new DateOnly(2026, 12, 5), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
        {
            ["improving"] = new([], [], [],
            [
                new VerdictRevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), "Its first settings", FirstWhy, "the entry \"21.5 - improving businesses\"", "Its stop sits two typical moves under", 1, 1, 2, 0.5, "first", "Its first revision"),
                new VerdictRevisionView(2, new DateOnly(2026, 11, 16), null, "A change in how it trades: its stop sits two typical moves under", SecondWhy, null, null, 0, 0, null, null, "same", "No: revision 1 would have bought the same 0 trades on the same days"),
            ]),
        });
        var page = new PaperPageView([improving], [], [], new PaperNotBought([]), [], null)
        {
            Sums = stored,
            Changed = new Dictionary<string, PlainChange>(StringComparer.Ordinal) { ["list-improving"] = new("improving", new DateOnly(2026, 11, 16), "It had no stop.", "It has a stop 2 typical daily moves under the price paid.", "You asked for a stop.") },
        };
        var history = WebUtility.HtmlDecode(MarkRenderer.HistoryCard(page, improving, Older));
        var row = Assert.Single(Regex.Matches(history, "<tr data-revision=.*?</tr>", RegexOptions.Singleline)).Value;

        Assert.StartsWith("<tr data-revision=\"2\" data-running=\"yes\"", row, StringComparison.Ordinal);
        Assert.Equal(
            ["Revision 2", "Since 16 Nov 2026", "Before: It had no stop. Now: It has a stop 2 typical daily moves under the price paid.", "You asked for a stop."],
            Regex.Matches(row, "<td>(.*?)</td>", RegexOptions.Singleline).Select(cell => Words(cell.Groups[1].Value).Trim()));
        Assert.Contains(PlainChanges.TypicalMove, history, StringComparison.Ordinal);
        Assert.DoesNotContain(PlainChanges.TheRisk, history, StringComparison.Ordinal);

        // None of the register's words and nothing of the first revision: only the way to the page that draws it.
        Assert.All(new[] { FirstWhy, SecondWhy, "21.5", "two typical moves under", "1 Oct", "13 Nov" }, said => Assert.DoesNotContain(said, history, StringComparison.Ordinal));
        Assert.Contains($"<p class=\"sh-line\">The revisions before it are on <a href=\"{Older}\">Older versions</a>.</p>", history, StringComparison.Ordinal);
        Assert.DoesNotContain("Older versions", MarkRenderer.HistoryCard(page, improving with { Revisions = [improving.Revisions[1]] }, Older), StringComparison.Ordinal);
        static string RunningRow(string card) => Words(Regex.Match(card, "data-running-revision=\"2\">.*?<tbody>(?<row>.*?)</tbody>", RegexOptions.Singleline).Groups["row"].Value).Trim();

        Assert.Equal("0 none closed None closed yet No: revision 1 would have bought the same 0 trades on the same days", RunningRow(history));

        // Its trades count without one it bought of a stock it held, which is counted beside them and is in no result.
        var bought = closed with { Listed = new DateOnly(2026, 11, 16), Bought = new DateOnly(2026, 11, 17), Ended = new DateOnly(2026, 11, 24), Past = null };
        var again = bought with { Closed = new PaperEnded(9m, -1, -0.1, "stopped", 5, null), LeftOut = true };

        Assert.StartsWith(
            "1 and 1 more of a stock it held +$2.00 per $1 risked None closed yet",
            RunningRow(WebUtility.HtmlDecode(MarkRenderer.HistoryCard(page with { Closed = [bought, again] }, improving))),
            StringComparison.Ordinal);
        Assert.Single(Regex.Matches(history, "data-running-revision="));
        Assert.DoesNotContain("Its first revision", history, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(history, "<a "));

        string Drawn(PaperLink link) => WebUtility.HtmlDecode(new EquityBrief.Web.App.SinglePageApp().PaperRegion(new MarkRenderer(), EquityBrief.Web.App.Universes.Large, night, page, link, "improving", "improving", (100_000m, 1m, 10m), 10m, part: EquityBrief.Web.App.SinglePageApp.RulePartName));

        var link = new PaperLink("500", Rule: "improving");
        var drawn = Drawn(link);

        Assert.True(drawn.IndexOf("data-card=\"paper-history\"", StringComparison.Ordinal) < drawn.IndexOf("data-card=\"paper-revision\"", StringComparison.Ordinal));
        Assert.Contains($"<a href=\"{Older}\">Older versions</a>", drawn, StringComparison.Ordinal);
        Assert.Equal(drawn, Drawn(link with { Pick = "revision-1" }));
    }

    // What the running revision changed and why is the committed line written for it, whether the sums' newest run holds the revision,
    // was made before it began or never ran; one with no line says it is not written down yet, which the sweep reads as a fault; and a
    // rule at its first settings changed nothing.
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    [Fact]
    public void WhatTheRunningRevisionChangedIsItsCommittedLineWhateverTheSumsHold()
    {
        var (first, second) = (new DateOnly(2026, 11, 16), new DateOnly(2026, 12, 28));
        var drift = new PaperAccountView("list-drift", "drift", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, first)
        {
            Revisions =
            [
                new RevisionView(1, first, new DateOnly(2026, 12, 24), null) { Reason = new("drift-400", first, "Off the list", "the entry \"first\"") },
                new RevisionView(2, second, null, "it buys at the next open") { Reason = new("drift-400", second, SecondWhy, "the decision \"second\"") },
            ],
        };
        var sums = new VerdictSumsView("verdict-sums-20261219T140000Z", new DateOnly(2026, 12, 19), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
        {
            ["drift"] = new([], [], [], [new VerdictRevisionView(1, first, null, "Its first settings", FirstWhy, null, null, 0, 0, null, null, "first", "Its first revision")]),
        });

        (string Why, string[] Cells) Row(VerdictSumsView? held, PaperAccountView head, params PlainChange[] changes)
        {
            var page = new PaperPageView([head], [], [], new PaperNotBought([]), [], null) { Sums = held, Changed = changes.ToDictionary(_ => head.Key, change => change, StringComparer.Ordinal) };
            var row = Assert.Single(Regex.Matches(WebUtility.HtmlDecode(MarkRenderer.HistoryCard(page, head)), "<tr data-revision=\"[0-9]+\" data-running=\"yes\" data-why=\"(?<why>[^\"]*)\">.*?</tr>", RegexOptions.Singleline));

            return (row.Groups["why"].Value, [.. Regex.Matches(row.Value, "<td>(.*?)</td>", RegexOptions.Singleline).Select(cell => Words(cell.Groups[1].Value).Trim())]);
        }

        var written = new PlainChange("drift-400", second, "It waited for a lower price.", "It buys at the next open.", "Waiting missed the best ones.");
        var later = sums with { Families = new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal) { ["drift"] = new([], [], [], [new VerdictRevisionView(2, second, null, "it buys at the next open", SecondWhy, null, null, 0, 0, null, null, "same", "No")]) } };

        Assert.All(new[] { sums, null, later }, held =>
        {
            var (why, cells) = Row(held, drift, written);

            Assert.Equal("Waiting missed the best ones.", why);
            Assert.Equal(["Revision 2", "Since 28 Dec 2026", "Before: It waited for a lower price. Now: It buys at the next open.", "Waiting missed the best ones."], cells);
        });

        var unwritten = Row(sums, drift);

        Assert.Equal((RevisionReasons.NoReason, MarkRenderer.NotWrittenDown, MarkRenderer.NotWrittenDown), (unwritten.Why, unwritten.Cells[2], unwritten.Cells[3]));

        var starting = Row(sums, drift with { Revisions = [new RevisionView(1, first, null, null)] });

        Assert.Equal(("none", "Its first settings", "-"), (starting.Why, starting.Cells[2], starting.Cells[3]));
    }

    // A revision whose closed trades the night has not compared yet says so with its count marked as its record's, one whose
    // trades never will be says why and never yet, and only a revision with no closed trade reads none closed.
    [Fact]
    public void TheHistoryCardSaysClosedTradesAreNotComparedYetRatherThanNoneClosed()
    {
        string Against(int closed, Core.Paper.ComparedCount? compared)
        {
            var improving = new PaperAccountView("list-improving", "improving", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 0, 0, null, new DateOnly(2026, 11, 16))
            {
                Revisions = [new RevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), null), new RevisionView(2, new DateOnly(2026, 11, 16), null, "Its stop sits two typical moves under")],
            };
            var stored = new VerdictSumsView("verdict-sums-20261205T140000Z", new DateOnly(2026, 12, 5), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
            {
                ["improving"] = new([], [], [],
                [
                    new VerdictRevisionView(1, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 13), "Its first settings", FirstWhy, null, "Its stop sits two typical moves under", 0, 0, null, null, "first", "Its first revision"),
                    new VerdictRevisionView(2, new DateOnly(2026, 11, 16), null, "A change in how it trades: its stop sits two typical moves under", SecondWhy, null, null, closed, closed, closed > 0 ? -1.5 : null, null, "same", "No: revision 1 would have bought the same 0 trades on the same days", compared),
                ]),
            });
            var page = new PaperPageView([improving], [], [], new PaperNotBought([]), [], null) { Sums = stored };
            var history = MarkRenderer.HistoryCard(page, improving);

            Assert.DoesNotContain(SiteSweep.Counted(history, SinglePageApp.PaperRuleRoute + "improving", new Dictionary<string, SiteSweep.Drawn>(), away: false), found => found.Words.Contains("is a count the sweep cannot hold to rows", StringComparison.Ordinal));

            return Regex.Match(history, "data-running-revision=\"2\".*?<td data-edge=\"none\">(?<cell>.*?)</td>", RegexOptions.Singleline).Groups["cell"].Value;
        }

        var none = new Dictionary<string, int>();
        var planless = new Dictionary<string, int> { [Core.Paper.Uncompared.NoPlan] = 7 };

        Assert.Equal("<span data-record-count data-closed=\"7\" data-compared=\"0\" data-waiting=\"7\">None of its 7 closed trades is compared yet</span>", Against(7, new(7, 0, none)));
        Assert.Equal("<span data-record-count data-closed=\"1\" data-compared=\"0\" data-waiting=\"1\">Its one closed trade is not compared yet</span>", Against(1, new(1, 0, none)));
        Assert.Equal("<span data-record-count data-closed=\"7\" data-compared=\"0\" data-waiting=\"0\">None of its 7 closed trades is compared, because they were bought before the rule had a plan to compare with</span>", Against(7, new(7, 0, planless)));
        Assert.Equal("None closed yet", Against(0, new(0, 0, none)));

        // A row a run wrote before it counted them says the next run says why, and never yet.
        Assert.Equal("<span data-record-count data-closed=\"7\" data-compared=\"none\" data-waiting=\"none\">None of its 7 closed trades holds a comparison in this run. The next run says why</span>", Against(7, null));
        Assert.Equal("<span data-record-count data-closed=\"1\" data-compared=\"none\" data-waiting=\"none\">Its one closed trade holds no comparison in this run. The next run says why</span>", Against(1, null));
    }

    // A book's figures are stored two ways, its holdings' as a share of each one's buy and its months' in percentage points a
    // month, and each is drawn in its own words beside the stocks that book is compared with. Worked by hand: -0.056345 of a
    // buy is 5.63 points, 0.0675 is 6.75, -0.0151 is 1.51, 0.0204 is 2.04, and -0.3568 is points a month as it stands.
    [Theory]
    [InlineData("quality", "the index's stocks")]
    [InlineData("improving", "the index's stocks")]
    [InlineData("heavyweight", "its own sector's largest stocks")]
    public void ABooksFiguresOverItsHoldingsAreDrawnInPointsAHoldingAndItsMonthsInPointsAMonth(string family, string stocks)
    {
        var head = new PaperAccountView("list-" + family, family, PaperAccountView.Live, "Live", "words", "not tested", null, "points", [], null, 0, 0, null, new DateOnly(2026, 11, 16), Progress: new PaperProgress(1, 36, 1 / 36.0, -0.0151, 1))
        {
            Revisions = [new RevisionView(1, new DateOnly(2026, 11, 16), null, null)],
        };
        var walked = new VerdictAccountView("recent", "walked", null, new DateOnly(2019, 1, 2), new DateOnly(2026, 12, 4), 8, -0.3568, 5, 0, 413, 0.31, 0.277, new DateOnly(2020, 1, 17), new DateOnly(2020, 3, 16), new DateOnly(2020, 3, 23), 1, "SPY", 0.72, 0.337, 20, 0.93, 0, 0.0675, 5, 0, -0.0151, 0.0204, null, 5, 0.34) { AfterBetaPicks = 4 };
        var sums = new VerdictSumsView("verdict-sums-20261205T140000Z", new DateOnly(2026, 12, 5), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
        {
            [family] = new(
                [walked with { Half = "long", State = "not walked", AfterBeta = null, Beta = null }, walked],
                [new VerdictYearView("recent", 2023, 12, -0.25, "worse", true)],
                [],
                [new VerdictRevisionView(1, new DateOnly(2026, 11, 16), null, "Its first settings", FirstWhy, null, null, 7, 3, -1.5, -0.056345, "first", "Its first revision", new(3, 3, new Dictionary<string, int>()))]),
        });
        var page = new PaperPageView([head], [], [], new PaperNotBought([]), [], null) { Sums = sums };

        Assert.Contains($"5.63 percentage points a holding less than {stocks} over the same days, over 3 of 3 closed trades", Words(MarkRenderer.HistoryCard(page, head)), StringComparison.Ordinal);

        var sources = Words(MarkRenderer.SourcesCard(page, head));

        Assert.Contains("6.75 percentage points a holding more than SPY made over the same days at that jumpiness, over 4 holdings. Its record is 0.36 percentage points a month less than " + stocks + ", over 8 months.", sources, StringComparison.Ordinal);
        Assert.Contains("1.51 percentage points a holding less than the index's other stocks in the same sector over the same days, against 2.04 percentage points a holding more than " + stocks + ". Both are over 5 holdings.", sources, StringComparison.Ordinal);
        Assert.Contains("34% of its picks rose more than the S&P 500's middle stock over the days they were owned, over 5 holdings. Its record is 0.36 percentage points a month less than " + stocks + ", over 8 months.", sources, StringComparison.Ordinal);
        Assert.DoesNotContain("No pick holds a beta reading", sources, StringComparison.Ordinal);
        Assert.Contains("Not walked as an account", sources, StringComparison.Ordinal);

        var years = Words(MarkRenderer.YearsCard(page, head));

        Assert.Contains($"Each year's months against {stocks} over the same days, in percentage points a month", years, StringComparison.Ordinal);
        Assert.Contains("-0.25", years, StringComparison.Ordinal);
        Assert.DoesNotContain("per $1 risked", years, StringComparison.Ordinal);

        var account = Words(MarkRenderer.AccountCard(page, head));

        Assert.Contains("an equal amount in each stock, whatever its stop, and no buy without the cash for it.", account, StringComparison.Ordinal);
        Assert.DoesNotContain("1% of the account risked", account, StringComparison.Ordinal);
        Assert.Contains("1 week after the low (SPY: 20 weeks)", account, StringComparison.Ordinal);
        Assert.Contains("1.51 percentage points a holding less than " + (family == "heavyweight" ? "its size cut" : "the index's stocks over the same days"), Words(new MarkRenderer().HowItHasDone(page, head, new PaperLink("500"))), StringComparison.Ordinal);

        // Settings no night has run yet hold no account in the sums, and their card names their own index's fund all the same.
        var early = page with { Sums = sums with { Families = new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal) { [family] = new([], [], [], []) } }, Fund = new PaperFundView("IJR", null, null, null) };

        Assert.Contains("Beside it, IJR, the S&P 600's fund, bought and kept over the same weeks.", Words(MarkRenderer.AccountCard(early, head)), StringComparison.Ordinal);
    }

    // A book's closed trade draws its comparison in points though its own exit placed it a stop, and a swing rule's in risks.
    [Theory]
    [InlineData("heavyweight", "-1.51 points")]
    [InlineData("improving", "-1.51 points")]
    [InlineData("breakout", "-0.02 risks")]
    public void TheClosedTradesDrawABooksComparisonInPointsThoughItHasAStop(string family, string said)
    {
        var trade = new PaperBoughtView("list-" + family, family, "T1", "T One", new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 17), 100m, 95m, 110m, false, 63, new DateOnly(2026, 11, 20), null, new PaperEnded(94m, -1.2, -0.06, "closed under its stop", 3, -0.0151), [], null);
        var page = new PaperPageView([], [], [trade], new PaperNotBought([]), [], null);

        var row = Regex.Match(new MarkRenderer().PaperBought(page, new PaperLink("500", Closed: true)), "<tr data-ticker=\"T1\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.EndsWith(" " + said + " ", Words(row), StringComparison.Ordinal);
    }

    // What a fragment says with its markup taken out.
    static string Words(string html) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), "\\s+", " ");

    // The sums have no task of their own and run after each monthly run alone: the Run page draws
    // their row with the start the monthly script wrote down and the monthly run's next time, saying nothing of a week or a
    // Saturday and needing no look; with the monthly task switched off on the Friday morning, the monthly run's row needs one and
    // the sums' row says why it waits, and Home says neither.
    // see: Every scheduled task the system needs is listed on the Run page, and Home says the first morning one is off or missed its run
    // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
    [Fact]
    public async Task TheSumsRowFollowsTheMonthlyRunOnTheRunPageAndHomeSaysNeither()
    {
        using var store = SweptNight();

        async Task<(string Home, string Run)> Pages(string now)
        {
            using var host = new Host(store.Root, FixedClock.At(UtcAt(now), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            return (WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home")), WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run")));
        }

        static string SumsRow(string run) => Blocks(run, "<details class=\"sb-row[^\"]*\" id=\"status-task-equitybrief-verdict-sums\".*?</details>").Single();

        Tools.ScheduledTasksTests.Written(store.Root, Tools.ScheduledTasksTests.Tasks, Tools.ScheduledTasksTests.Changes, Tools.ScheduledTasksTests.Starts);

        var (home, run) = await Pages("2026-12-04T13:00:00Z");

        Assert.Contains("<tr data-task=\"EquityBrief verdict sums\" data-state=\"on\" data-warns=\"false\"><td>The verdict sums, after each monthly run</td><td>Starts as each monthly run ends</td>", run, StringComparison.Ordinal);
        Assert.Contains("<td>After the monthly run at 7:00 am ET on 5 Dec</td></tr>", Regex.Match(run, "<tr data-task=\"EquityBrief verdict sums\".*?</tr>").Value, StringComparison.Ordinal);
        Assert.DoesNotContain("sb-warns", SumsRow(run)[..SumsRow(run).IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.DoesNotMatch("(?i)saturday|weekly|each week", Words(SumsRow(run)));
        Assert.DoesNotContain("verdict sums", home, StringComparison.Ordinal);

        Tools.ScheduledTasksTests.Written(
            store.Root,
            [.. Tools.ScheduledTasksTests.Tasks.Select(line => line.Replace("EquityBrief monthly\ton", "EquityBrief monthly\toff", StringComparison.Ordinal))],
            [.. Tools.ScheduledTasksTests.Changes, "2026-12-04T09:00:00Z\tEquityBrief monthly\toff"],
            Tools.ScheduledTasksTests.Starts);

        (home, run) = await Pages("2026-12-04T13:05:00Z");

        Assert.Contains("<tr data-task=\"EquityBrief monthly\" data-state=\"off\" data-warns=\"true\">", run, StringComparison.Ordinal);
        Assert.Contains("<tr data-task=\"EquityBrief verdict sums\" data-state=\"off\" data-warns=\"false\"><td>The verdict sums, after each monthly run</td><td>Waits on the monthly run, whose task is switched off</td>", run, StringComparison.Ordinal);
        Assert.DoesNotContain("verdict sums", home, StringComparison.Ordinal);
    }

    // Before any sums run each card says no figure is worked out yet, the four still drawn and the sweep finding nothing.
    [Fact]
    public async Task ARulesPageBeforeAnySumsRunSaysNoneIsWorkedOutYet()
    {
        using var store = await PaperVariantsStore();

        var page = await RulePageOver(store);

        foreach (var (card, _) in SiteSweep.SumsCards)
        {
            Assert.Contains("data-card=\"" + card + "\"", page, StringComparison.Ordinal);
        }

        Assert.Equal(4, WebUtility.HtmlDecode(page).Split(MarkRenderer.NotWorkedOut).Length - 1);
        Assert.Null(await StoredSums(store));
        Assert.Empty(SiteSweep.SumsFaults(page, null));
    }

    // A run that failed is never read: the page draws the newest run that finished.
    [Fact]
    public async Task ARulesPageReadsTheNewestFinishedSumsRunAlone()
    {
        using var store = await PaperVariantsStore();

        SumsRows(store);
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            "('verdict-sums-20261206T140000Z', 'verdict-sums', '2026-12-06T14:00:00Z', '2026-12-06T14:00:01Z', 'failed', 0, 0, 0, '0', NULL);");

        Assert.Equal(SumsRun, (await StoredSums(store))!.RunId);
        Assert.Contains("data-sums-run=\"" + SumsRun + "\"", await RulePageOver(store), StringComparison.Ordinal);
    }

    // Each fault of the sweep's new kinds planted in a rule's page drawn over the stored rows, and each found in its words.
    [Fact]
    public async Task TheSweepFindsEachPlantedFaultOnARulesPage()
    {
        using var store = await PaperVariantsStore();

        SumsRows(store, firstBought: "2023-02-14");

        var page = await RulePageOver(store);
        var stored = await StoredSums(store);

        IReadOnlyList<string> Found(string planted) => [.. SiteSweep.SumsFaults(planted, stored).Select(fault => fault.Words)];

        string Planted(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return page.Replace(from, to, StringComparison.Ordinal);
        }

        Assert.Empty(Found(page));
        Assert.Equal(
            ["the rule's page draws no card \"" + MarkRenderer.YearsTitle + "\""],
            Found(Planted("data-card=\"paper-sums-years\"", "data-card=\"paper-other\"")));
        const string LongCell = "<td data-h=\"To 2018, the long test\" data-half=\"long\" data-state=\"rebuilding\">";
        const string RecentCell = "<td data-h=\"2023 to now\" data-half=\"recent\" data-state=\"walked\">";

        Assert.Equal(
            ["\"To 2018, the long test\" draws a figure where its index's long ledger is being rebuilt"],
            Found(Planted(LongCell + "Being rebuilt</td>" + RecentCell + "1.23", LongCell + "0.90 (SPY: 0.80)</td>" + RecentCell + "1.23")));
        Assert.Equal(
            ["\"2023 to now\" reads being rebuilt where the newest sums run walked it"],
            Found(Planted(RecentCell + "1.23 (SPY: 0.80)</td>", RecentCell + "Being rebuilt</td>")));
        Assert.Equal(
            ["\"2023 to now\" draws \"1.24 (SPY: 0.80)\" where its stored row gives \"1.23 (\""],
            Found(Planted(RecentCell + "1.23 (SPY: 0.80)</td>", RecentCell + "1.24 (SPY: 0.80)</td>")));

        // A part headed with a year before its first trade's: the head of the account's table and of where its result came from, one
        // each, and the heading of its years.
        const string Early = "a part headed \"2019 to now\" holds its first trade in 2023";

        Assert.Equal([Early, Early], Found(Planted("<th data-half-years=\"recent\">2023 to now</th>", "<th data-half-years=\"recent\">2019 to now</th>")));
        Assert.Equal([Early], Found(Planted("<h4 class=\"sh-lbl\" data-half-years=\"recent\">2023 to now</h4>", "<h4 class=\"sh-lbl\" data-half-years=\"recent\">2019 to now</h4>")));
        Assert.Equal(
            ["its live line draws 10 weeks of results and 15 still to go, which do not add to the 26 weeks a Sharpe ratio waits for"],
            Found(Planted("data-live-to-go=\"16\"", "data-live-to-go=\"15\"")));
        Assert.Equal(
            ["its live line draws 11 weeks of results where its stored row holds 10"],
            Found(Planted("data-live-weeks=\"10\" data-live-to-go=\"16\"", "data-live-weeks=\"11\" data-live-to-go=\"15\"")));
        Assert.Equal(
            [
                "\"2023 to now\" draws year rows summing to 7 and a split by the 200-day average summing to 6",
                "\"2023 to now\" draws year rows summing to 7 where its stored years sum to 6",
            ],
            Found(Planted("<td>2024</td><td class=\"r num\">2</td>", "<td>2024</td><td class=\"r num\">3</td>")));
        Assert.Equal(
            ["revision 1 reads \"" + RevisionReasons.NoReason + "\""],
            Found(Planted("data-why=\"none\"", "data-why=\"" + RevisionReasons.NoReason + "\"")));
        Assert.Equal(
            ["revision 1 draws its result against the other stocks as 0.25 where its stored row holds 0.125"],
            Found(Planted("data-edge=\"0.125\"", "data-edge=\"0.25\"")));
        Assert.Equal(
            ["revision 1 draws 1 of 2 closed trades compared and 1 still to be, where its stored row holds 1 of 2 and 0"],
            Found(Planted("data-closed=\"2\" data-compared=\"1\" data-waiting=\"0\"", "data-closed=\"2\" data-compared=\"1\" data-waiting=\"1\"")));

        var drawn = new SiteSweep.Drawn(RulePageRoute, "S&P 500", string.Empty, 200, Planted("data-live-to-go=\"16\"", "data-live-to-go=\"15\""), TimeSpan.FromSeconds(1), false);
        var (found, _) = await SiteSweep.CheckAsync(drawn, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), sums: _ => Task.FromResult(stored));

        Assert.Single(found, finding => finding.Kind == SiteSweepResult.Counts && finding.Words.StartsWith("its live line", StringComparison.Ordinal));
    }
}
