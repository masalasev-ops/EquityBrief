using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's trades page draws, beneath its statement, the chosen account's card off the newest finished sums run:
// its beta, its result after it, its same-sector line and picking against trading as its row stores them, its weeks until a
// Sharpe ratio stands, an account the sums do not walk saying so, and the sweep holding the card to its row.
// see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public partial class ReadSurface
{
    internal static string[] PickerSumsRows =>
    [
        CheckReach.Key("15.26 The AI stock picker", "Where each account's result came from"),
    ];

    static string EarlierFamily => PickerWalked.EarlierKey(JudgePrompt.Earlier[^1]);

    // The picker's store with an earlier version, the trained partner's pick of DDD on 18 Nov, and a finished sums run on the
    // S&P 500 holding a live row for the running version, the earlier version and the partner: the running version three weeks
    // in, the earlier version thirty, past the wait, and the partner one.
    static TemporaryStore PickerSumsStore(bool run = true)
    {
        var store = PickerStatesStore();

        store.Execute("INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('2026-11-18', 'GSPC', 1, 'DDD', 2.0, '100', 2.0, 'fit', 'partner-account', '2026-11-18T23:20:00Z');");

        if (!run)
        {
            return store;
        }

        const string Started = "2026-12-05T14:00:00Z";

        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{SumsRun}', 'verdict-sums', '{Started}', '{Started}', 'ok', 3, 0, 0, '0', NULL);");

        const string Columns = "run_id, index_code, family, half, state, why, first_session, last_session, picks, counted, record_edge, taken, no_cash, skipped, no_trade, weeks, start_value, end_value, sharpe, fall, fall_high, fall_low, fall_back, fall_weeks, fund, fund_end_value, fund_sharpe, fund_fall, fund_fall_high, fund_fall_low, fund_fall_back, fund_fall_weeks, worked_at, beta, beta_picks, no_beta, after_beta, after_beta_picks, sector_picks, sector_lone, no_sector, sector_edge, every_edge, sector_why, picking_picks, picking_beat, picking_share";

        string Row(string family, int weeks, string figures) =>
            $"('{SumsRun}', 'GSPC', '{family}', 'live', 'walked', NULL, '2026-11-19', '2026-12-04', 2, 2, 1.2, 2, 0, 0, 0, {weeks}, '100000', '100500', {figures}, 'SPY', '101000', {(weeks >= 26 ? "0.7, 0.03, NULL, NULL, NULL, NULL" : "NULL, NULL, NULL, NULL, NULL, NULL")}, '{Started}', ";

        store.Execute(
            $"INSERT INTO verdict_account ({Columns}) VALUES " +
            Row(PickerWalked.Running, 3, "NULL, NULL, NULL, NULL, NULL, NULL") + "1.5, 1, 1, 1.25, 1, 2, 1, 0, 1.5, 1.2, NULL, 2, 1, 0.5), " +
            Row(EarlierFamily, 30, "0.9, 0.04, '2026-11-20', '2026-11-25', NULL, NULL") + "0.8, 2, 0, 0.3, 2, 2, 0, 0, 0.4, 0.6, NULL, 2, 2, 1), " +
            Row(PickerWalked.PartnerKey, 1, "NULL, NULL, NULL, NULL, NULL, NULL") + "1, 1, 0, -0.5, 1, 1, 0, 0, -0.25, -0.1, NULL, 1, 0, 0);");

        return store;
    }

    static async Task<string> PickerTradesOver(TemporaryStore store, string? account = null)
    {
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        return await client.GetStringAsync("/screens/judge-trades?universe=500" + (account is null ? string.Empty : $"&{JudgeTradesLink.AccountKey}={account}"));
    }

    static string PickerCard(string page) =>
        Regex.Match(WebUtility.HtmlDecode(page), "<section class=\"card\" data-card=\"picker-sums\".*?</section>", RegexOptions.Singleline).Value;

    [Fact]
    public async Task EachPickerAccountDrawsItsCardFromTheNewestSumsRunsRow()
    {
        using var store = PickerSumsStore();

        var record = PickerCard(await PickerTradesOver(store));
        var earlier = PickerCard(await PickerTradesOver(store, "version-2"));
        var partner = PickerCard(await PickerTradesOver(store, SinglePageApp.PartnerKey));
        var across = PickerCard(await PickerTradesOver(store, "across"));

        // The running version three weeks in: its four lines as its row gives them, each saying how many of its two trades it is over,
        // and its weeks to go to the wait of 26.
        Assert.Contains("data-family=\"picker\"", record, StringComparison.Ordinal);
        Assert.Contains("<td>How jumpy its picks are (beta)</td><td>1.50: its picks moved 1.50 times as much as the S&P 500 on average. The index itself is 1.</td>", record, StringComparison.Ordinal);
        Assert.Contains("<td>$1.25 more per $1 risked than SPY made over the same days at that jumpiness, over 1 of its 2 trades. Its record is $1.20 more per $1 risked than the index's other stocks bought the same way, over all 2 of its trades.</td>", record, StringComparison.Ordinal);
        Assert.Contains("<td>$1.50 more per $1 risked than the index's other stocks in the same sector, bought and sold the same way on the same days, against $1.20 more than every other stock. Both are over all 2 of its trades.</td>", record, StringComparison.Ordinal);
        Assert.Contains("<td>50% of its picks rose more than the S&P 500's middle stock over the days they were owned, over all 2 of its trades. Its record is $1.20 more per $1 risked than the index's other stocks bought the same way, over all 2 of its trades.</td>", record, StringComparison.Ordinal);
        Assert.Contains("data-live-weeks=\"3\" data-live-to-go=\"23\">A Sharpe ratio and a worst fall need 26 weeks of results; this account has 3, so they show in 23 more weeks.", record, StringComparison.Ordinal);
        Assert.Contains("1 pick holds no beta reading and is left out of the beta lines.", record, StringComparison.Ordinal);
        Assert.Contains("1 pick was the only stock of its sector that night and is left out of the same-sector line.", record, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.PickerSumsFoot, record, StringComparison.Ordinal);
        Assert.Contains("Worked out on 5 Dec 2026 from the store as it stood that day.", record, StringComparison.Ordinal);

        // The earlier version, keyed by its prompt, past the wait: its Sharpe ratio and worst fall beside SPY's.
        Assert.Contains("<h2>Version 2, replaced by version 3: where its result came from</h2>", earlier, StringComparison.Ordinal);
        Assert.Contains("data-family=\"" + EarlierFamily + "\"", earlier, StringComparison.Ordinal);
        Assert.Contains("since its first night, 18 Nov 2026,", earlier, StringComparison.Ordinal);
        Assert.Contains("Over its 30 weeks: Sharpe ratio 0.90 against Treasury bills (SPY: 0.70); worst fall -4.0% (SPY: -3.0%).", earlier, StringComparison.Ordinal);

        // The trained partner, half a dollar a pick behind.
        Assert.Contains("data-family=\"" + PickerWalked.PartnerKey + "\"", partner, StringComparison.Ordinal);
        Assert.Contains("<td>$0.50 less per $1 risked than SPY made over the same days at that jumpiness, over 1 of its 2 trades. Its record is $1.20 more per $1 risked than the index's other stocks bought the same way, over all 2 of its trades.</td>", partner, StringComparison.Ordinal);

        // The first picker, all 1,500 stocks, which the sums do not walk, says so.
        Assert.Contains("<h2>The first picker, all 1,500 stocks: where its result came from</h2>", across, StringComparison.Ordinal);
        Assert.Contains("data-family=\"none\"", across, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.PickerNotWalked, across, StringComparison.Ordinal);
        Assert.DoesNotContain("Worked out on", across, StringComparison.Ordinal);

        var stored = await Api(store).VerdictSumsAsync("GSPC");

        Assert.All(
            new[] { record, earlier, partner, across },
            card => Assert.Empty(SiteSweep.PickerSumsFaults("<section class=\"judge-trades\" data-region=\"picker-statement\">" + card, stored)));
    }

    // An account none of whose picks holds a reading says so in the reading's place and counts both picks left out.
    [Fact]
    public async Task APickerAccountWithNoPickHoldingABetaReadingSaysSo()
    {
        using var store = PickerSumsStore();

        store.Execute($"UPDATE verdict_account SET beta = NULL, beta_picks = 0, no_beta = 2, after_beta = NULL, after_beta_picks = 0 WHERE family = '{PickerWalked.Running}';");

        var record = PickerCard(await PickerTradesOver(store));

        Assert.Contains("<td>No pick holds a beta reading</td>", record, StringComparison.Ordinal);
        Assert.Contains("2 picks hold no beta reading and are left out of the beta lines.", record, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.PickerSumsFaults("<section class=\"judge-trades\" data-region=\"picker-statement\">" + record, await Api(store).VerdictSumsAsync("GSPC")));
    }

    [Fact]
    public async Task APickerAccountsCardBeforeAnySumsRunSaysNoneIsWorkedOutYet()
    {
        using var store = PickerSumsStore(run: false);

        var card = PickerCard(await PickerTradesOver(store));

        Assert.Contains("data-sums-run=\"none\"", card, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.NotWorkedOut, card, StringComparison.Ordinal);
        Assert.DoesNotContain("data-picker-sums", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSweepFindsAPlantedFaultOnAPickerAccountsCard()
    {
        using var store = PickerSumsStore();

        var page = await PickerTradesOver(store);
        var stored = await Api(store).VerdictSumsAsync("GSPC");

        IReadOnlyList<string> Found(string planted) => [.. SiteSweep.PickerSumsFaults(planted, stored).Select(fault => fault.Words)];

        string Planted(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return page.Replace(from, to, StringComparison.Ordinal);
        }

        Assert.Empty(Found(page));
        Assert.Equal(
            ["the picker's card draws its beta line as 1.4 where its stored row holds 1.5"],
            Found(Planted("data-row=\"beta\" data-figure=\"1.5\"", "data-row=\"beta\" data-figure=\"1.4\"")));
        Assert.Equal(
            ["the picker's card draws 3 weeks of results and 22 still to go where the 26 weeks a Sharpe ratio waits for and its stored row's 3 do not agree"],
            Found(Planted("data-live-to-go=\"23\"", "data-live-to-go=\"22\"")));
        Assert.Equal(
            ["the picker's card draws 4 weeks of results and 22 still to go where the 26 weeks a Sharpe ratio waits for and its stored row's 3 do not agree"],
            Found(Planted("data-live-weeks=\"3\" data-live-to-go=\"23\"", "data-live-weeks=\"4\" data-live-to-go=\"22\"")));
        Assert.Equal(
            ["the picker's trades page draws no card \"its account: where its result came from\""],
            Found(Planted("data-card=\"picker-sums\"", "data-card=\"picker-other\"")));

        var drawn = new SiteSweep.Drawn(SinglePageApp.PickerTradesRoute, "S&P 500", string.Empty, 200, Planted("data-row=\"beta\" data-figure=\"1.5\"", "data-row=\"beta\" data-figure=\"1.4\""), TimeSpan.FromSeconds(1), false);
        var (found, _) = await SiteSweep.CheckAsync(drawn, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), sums: _ => Task.FromResult(stored));

        Assert.Single(found, finding => finding.Kind == SiteSweepResult.Money && finding.Words.StartsWith("the picker's card", StringComparison.Ordinal));
    }
}
