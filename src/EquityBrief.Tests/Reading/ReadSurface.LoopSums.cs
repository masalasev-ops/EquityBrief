using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// The Improvement loop draws, beneath each passed change's four checks, one table off the newest finished sums run: the change
// as it runs on paper beside today's rule, each row as its stored line gives it, a side not walked saying why, and no check's
// verdict, gate or count moving with any of its figures; the sweep holds each figure to its row.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public partial class ReadSurface
{
    internal static string[] LoopSumsRows =>
    [
        CheckReach.Key("15.20 The Loop page", "Beside the four checks"),
    ];

    const string LoopSumsChange = "winners against losers, ranked 1";

    static string LoopSumsKey => VerdictChangeKeys.Of("pullback", OctoberRun, LoopSumsChange);

    // The check-up store, its October pass on the pullback put to the operator, and a finished sums run on the S&P 400 holding
    // the change's line and today's rule's over 2019 to 2025, each figure scaled by `scale` so two stores differ in every one.
    static TemporaryStore LoopSumsStore(bool run = true, double scale = 1.0)
    {
        var store = CheckUpStore();

        if (!run)
        {
            return store;
        }

        const string Started = "2026-10-10T14:00:00Z";

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{SumsRun}', 'verdict-sums', '{Started}', '{Started}', 'ok', 2, 0, 0, '0', NULL);");

        const string Columns = "run_id, index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge, taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back, fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back, fund_fall_weeks, worked_at, beta, beta_picks, no_beta, after_beta, after_beta_picks, sector_picks, sector_lone, no_sector, sector_edge, every_edge, sector_why, picking_picks, picking_beat, picking_share";

        string Row(string family, double sharpe, double fall, double beta, double after, double sector) => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"('{SumsRun}', 'MID', '{family}', 'recent', 'walked', NULL, '2019-01-02', '2025-12-31', 40, 40, 0.3, 40, 0, 0, 0, 365, '100000', '140000', {sharpe * scale}, {fall * scale}, '2020-02-19', '2020-03-23', '2020-08-10', 20, 'IJH', '150000', 0.7, 0.2, NULL, NULL, NULL, 30, '{Started}', {beta * scale}, 40, 0, {after * scale}, 40, 40, 0, 0, {sector * scale}, 0.3, NULL, 40, 20, 0.5)");

        store.Execute(
            $"INSERT INTO verdict_account ({Columns}) VALUES " +
            Row(LoopSumsKey, 1.1, 0.08, 1.3, 0.4, 0.2) + ", " +
            Row(LoopSumsKey + VerdictChangeKeys.TodaySuffix, 0.9, 0.12, 1.1, 0.25, 0.1) + ";");

        return store;
    }

    static async Task<string> LoopOver(TemporaryStore store)
    {
        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        return await client.GetStringAsync("/screens/loop?universe=400");
    }

    static string LoopTable(string page) =>
        Regex.Match(WebUtility.HtmlDecode(page), "<div class=\"cu-sums\".*?</p></div>", RegexOptions.Singleline).Value;

    [Fact]
    public async Task APassedChangeDrawsItsTableBesideTheFourChecksFromTheNewestSumsRunsRows()
    {
        using var store = LoopSumsStore();

        var page = await LoopOver(store);
        var decoded = WebUtility.HtmlDecode(page);
        var table = LoopTable(page);

        // Beneath the four checks of the change put this month, and above its presses.
        var change = Assert.Single(Blocks(decoded, "<div class=\"cu-change\" data-family=\"pullback\".*?</form><form.*?</form>"));

        Assert.True(change.IndexOf("<div class=\"cu-checks\">", StringComparison.Ordinal) < change.IndexOf("<div class=\"cu-sums\"", StringComparison.Ordinal));
        Assert.True(change.IndexOf("<div class=\"cu-sums\"", StringComparison.Ordinal) < change.IndexOf("name=\"decision\"", StringComparison.Ordinal));

        Assert.Contains("data-key=\"" + LoopSumsKey + "\"", table, StringComparison.Ordinal);
        Assert.Contains("<h4>Beside the four checks: not checks a change has to pass</h4>", table, StringComparison.Ordinal);
        Assert.Contains("<th></th><th>This change</th><th>Today's rule</th>", table, StringComparison.Ordinal);
        Assert.Contains("<td>How jumpy its picks are (beta)</td><td>1.30</td><td>1.10</td>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Result per $1 risked after allowing for that</td><td>$0.40 more</td><td>$0.25 more</td>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Against the same sector, per $1 risked</td><td>$0.20 more</td><td>$0.10 more</td>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Followed as an account: Sharpe ratio against Treasury bills</td><td>1.10</td><td>0.90</td>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Worst fall from a high</td><td>-8.0%</td><td>-12.0%</td>", table, StringComparison.Ordinal);
        Assert.Contains("Each figure is over the same test years as the four checks, 2019 to 2025, with the change walked as it runs on paper now and today's rule beside it.", table, StringComparison.Ordinal);
        Assert.Contains("Worked out on 10 Oct 2026 from the store as it stood that day.", table, StringComparison.Ordinal);

        Assert.Empty(SiteSweep.LoopSumsFaults(page, await Api(store).VerdictSumsAsync("MID")));
    }

    [Fact]
    public async Task ALoopTableBeforeAnySumsRunOrWithoutALineOrASideWalkedSaysSo()
    {
        using var store = LoopSumsStore(run: false);

        var none = LoopTable(await LoopOver(store));

        Assert.Contains("data-sums-run=\"none\"", none, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.NotWorkedOut, none, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", none, StringComparison.Ordinal);

        // A change still being judged whose today's rule the sums do not walk, and one holding no line in the run.
        var proposal = new LoopProposalRow("pullback", LoopSumsChange, "the change", "the pullback rule today", "risks", 400, 19, 0.0001, true, true, 4, 3, 1.5, true, 0.1, 3, true);
        VerdictAccountView Half(string state, string? why) =>
            new(VerdictHalves.Recent, state, why, new DateOnly(2019, 1, 2), new DateOnly(2025, 12, 31), 40, 0.3, 40, 0, 365, 1.1, 0.08, null, null, null, 20, "IJH", 0.7, 0.2, 30, 1.3, 0, 0.4, 40, 0, 0.2, 0.3, null, 40, 0.5);
        VerdictFamilyView Family(VerdictAccountView half) => new([half], [], [], []);
        var sums = new VerdictSumsView(SumsRun, new DateOnly(2026, 10, 10), new Dictionary<string, VerdictFamilyView>(StringComparer.Ordinal)
        {
            [LoopSumsKey] = Family(Half(VerdictHalves.Walked, null)),
            [LoopSumsKey + VerdictChangeKeys.TodaySuffix] = Family(Half("unwalked", "no live or provisional rule of its family stands on the index")),
        });

        string Still(string run) => WebUtility.HtmlDecode(new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Mid, [new StillJudged(proposal, [], "2026-10", null, null, run)], new DateOnly(2026, 11, 20), true, sums));

        var walked = Still(OctoberRun);

        Assert.Contains("<td>How jumpy its picks are (beta)</td><td>1.30</td><td>Not walked</td>", walked, StringComparison.Ordinal);
        Assert.Contains("data-row=\"beta\" data-change=\"1.3\" data-today=\"none\"", walked, StringComparison.Ordinal);
        Assert.Contains("Today's rule is not walked: no live or provisional rule of its family stands on the index.", walked, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.LoopNotWalked, Still("loop-test-MID-20260911T120000Z"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-loop-sums", WebUtility.HtmlDecode(new SinglePageApp().StillJudgedCard(new MarkRenderer(), Universes.Mid, [new StillJudged(proposal, [], "2026-10", null, null, OctoberRun)], new DateOnly(2026, 11, 20))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoChecksVerdictGateOrCountMovesWithTheLoopTablesFigures()
    {
        using var one = LoopSumsStore();
        using var other = LoopSumsStore(scale: 2.0);

        static string Without(string page) =>
            Regex.Replace(WebUtility.HtmlDecode(page), "<div class=\"cu-sums\".*?</p></div>", string.Empty, RegexOptions.Singleline);

        var first = await LoopOver(one);
        var second = await LoopOver(other);

        // The two tables differ in every figure, and the rest of the page, every check, verdict, gate and count, is the same.
        Assert.NotEqual(LoopTable(first), LoopTable(second));
        Assert.Contains("<td>1.30</td><td>1.10</td>", LoopTable(first), StringComparison.Ordinal);
        Assert.Contains("<td>2.60</td><td>2.20</td>", LoopTable(second), StringComparison.Ordinal);
        Assert.Equal(Without(first), Without(second));
        Assert.Contains("<li data-part=\"gate\" data-met=\"true\"", Without(first), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSweepFindsAPlantedFigureOnALoopTable()
    {
        using var store = LoopSumsStore();

        var page = await LoopOver(store);
        var stored = await Api(store).VerdictSumsAsync("MID");

        IReadOnlyList<string> Found(string planted) => [.. SiteSweep.LoopSumsFaults(planted, stored).Select(fault => fault.Words)];

        string Planted(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return page.Replace(from, to, StringComparison.Ordinal);
        }

        Assert.Empty(Found(page));
        Assert.Equal(
            ["the loop's table for " + LoopSumsKey + " draws the change's beta line as 1.2 where its stored row holds 1.3"],
            Found(Planted("data-row=\"beta\" data-change=\"1.3\"", "data-row=\"beta\" data-change=\"1.2\"")));
        Assert.Equal(
            ["the loop's table for " + LoopSumsKey + " draws today's rule's fall line as 0.1 where its stored row holds 0.12"],
            Found(Planted("data-today=\"0.12\"", "data-today=\"0.1\"")));

        var drawn = new SiteSweep.Drawn(SinglePageApp.LoopRoute, "S&P 400", string.Empty, 200, Planted("data-row=\"beta\" data-change=\"1.3\"", "data-row=\"beta\" data-change=\"1.2\""), TimeSpan.FromSeconds(1), false);
        var (found, _) = await SiteSweep.CheckAsync(drawn, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), sums: _ => Task.FromResult(stored));

        Assert.Single(found, finding => finding.Kind == SiteSweepResult.Money && finding.Words.StartsWith("the loop's table", StringComparison.Ordinal));
    }
}
