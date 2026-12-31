using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's page draws its earlier versions' trades in the states the one read answers for them, as it draws the running
// version's and Statistics only's: the read holds each as an account of its own, worked by the function that works the running
// version's, and the order changes list none of them, since none places an order. The stopped fixed 5 is on none of them.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public partial class ReadSurface
{
    static readonly DateOnly EarlierPromptNight = new(2026, 11, 18);

    static readonly DateOnly RunningPromptNight = new(2026, 11, 19);

    // The picker's store with an earlier S&P 500 version under the earlier prompt: DDD picked on 18 Nov, in its best quarter,
    // standing at 100 throughout; and the night of 27 Nov listed, the newest night the page reads its states as of.
    static TemporaryStore PickerStatesStore()
    {
        var store = PickerIndexStore();

        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('pick-18-500', '2026-11-18', 'v', 1, 20261118, 'picked', '2026-11-19T00:30:00Z', '2026-11-19T00:40:00Z', 4, 1, 2, 0, '', 'GSPC', 'running');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + $"('2026-11-18', 1, 'pick-18-500', 'GSPC', 'DDD', '1 week', '{JudgeMenu.Whole}', 'An earlier prompt.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1);");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('DDD', '2026-11-18', 'atr14', 2.0, 14);");
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-11-27', '[]', 0, '{}', '[]');");

        return store;
    }

    [Fact]
    public async Task ThePickersEarlierVersionDrawsTheStatesTheOneReadAnswers()
    {
        using var store = PickerStatesStore();
        var night = new DateOnly(2026, 11, 27);
        var settings = AccountFile.Read(store.Root)!;
        var book = await new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", night, settings);
        var earlierWho = OrderChanges.EarlierWho(JudgePrompt.Earlier[^1], "S&P 500");

        // The read answers DDD under the earlier version's account and not under the running version's. DDD bought at 100 on 19 Nov
        // and, held its week at 100, sold on its time on 26 Nov, the fifth session after.
        var ddd = book.Of(earlierWho, "DDD", EarlierPromptNight)!;

        Assert.Equal((OrderStatus.Sold, RunningPromptNight, 100m), (ddd.Kind, ddd.BoughtOn!.Value, ddd.Paid!.Value));
        Assert.Null(book.Of(OrderChanges.Picker + " on the S&P 500", "DDD", EarlierPromptNight));

        // The order changes do not list the page's own account: the worked index holds it apart from the picker's accounts.
        var (orders, _) = await AccountOrderWork.IndexAsync(new EquityBrief.Data.PaperReads(store.DatabaseFile), "GSPC", night, settings);

        Assert.Equal([earlierWho], orders.PageAccounts.Select(account => account.Who));
        Assert.DoesNotContain(orders.PickerAccounts ?? [], account => account.Who == earlierWho);

        // The trades page marks the account's trade with the read's key and state, and the picks proof finds nothing drawn in a state
        // the read does not answer.
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var picks = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500"));
        var trades = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));
        // The version across all 1,500 stocks is version 1, so the S&P 500's earlier version is version 2.
        var earlier = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?universe=500&{EquityBrief.Web.App.JudgeTradesLink.AccountKey}=version-2"));

        Assert.Contains($"data-key=\"{OrderStatuses.Key(OrderChanges.Picker + " on the S&P 500", "AAA", RunningPromptNight)}\"", trades, StringComparison.Ordinal);
        Assert.Contains($"data-row-of=\"picker-closed\" data-pk-line=\"sold\" data-state=\"{OrderStatus.Sold}\" data-key=\"{OrderStatuses.Key(earlierWho, "DDD", EarlierPromptNight)}\">", earlier, StringComparison.Ordinal);
        Assert.Contains("data-not-its-own>These are not the AI stock picker's own trades. You are looking at: <b>Version 2, replaced by version 3</b>.", earlier, StringComparison.Ordinal);
        Assert.DoesNotContain("data-not-its-own", trades, StringComparison.Ordinal);
        Assert.Empty(PicksProof.States("GSPC", [("The picker's picks", picks), ("The picker's trades", trades), ("The earlier version's trades", earlier)], book));
        Assert.Equal(DateOnly.Parse("2026-11-27", CultureInfo.InvariantCulture), book.Day);
    }

    // CCC, which the version's best quarter left out and the fixed 5 alone took on 19 Nov: no account the pages read holds it, no page
    // of the picker's names it or the account, and an address naming the account opens the picker's own.
    // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
    [Fact]
    public async Task TheStoppedFixedFiveIsInNoReadOfTheAccountsAndOnNoPage()
    {
        using var store = PickerStatesStore();
        var night = new DateOnly(2026, 11, 27);
        var settings = AccountFile.Read(store.Root)!;
        var book = await new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", night, settings);

        Assert.NotEmpty(book.States);
        Assert.DoesNotContain(book.States, state => state.Who.Contains("a fixed 5", StringComparison.Ordinal) || state.Ticker == "CCC");

        // The night's own check of every account still works it, so its last trades are held to the rules like any other's.
        var audited = Assert.Single(await AccountAudit.AccountsAsync(new EquityBrief.Data.PaperReads(store.DatabaseFile), night, settings), account => account.Index == "GSPC" && account.Who.Contains("a fixed 5", StringComparison.Ordinal));

        Assert.Contains("CCC", audited.Walked.Select(taken => taken.Trade.Ticker));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var own = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));

        foreach (var address in new[] { "/screens/judge?universe=500", "/screens/judge-trades?universe=500", "/screens/judge-nights?universe=500", "/screens/picker-learns?universe=500" })
        {
            var page = WebUtility.HtmlDecode(await client.GetStringAsync(address));

            Assert.DoesNotMatch("(?i)fixed[- ](?:5|five)", page);
            Assert.DoesNotMatch("(?:>|data-ticker=\")CCC[<\"]", page);
        }

        Assert.Equal(own, WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?universe=500&{EquityBrief.Web.App.JudgeTradesLink.AccountKey}=fixed-five")));

        // Its picks stay stored as they were.
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM judge_pick WHERE ticker = 'CCC';";

        Assert.Equal(1L, command.ExecuteScalar());
    }
}
