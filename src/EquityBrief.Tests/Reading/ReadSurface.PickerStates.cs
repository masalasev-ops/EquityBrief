using System.Globalization;
using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From 24.54 the AI stock picker's page draws its earlier versions' and its fixed 5's cards in the states the one read answers
// for them, as it draws the running version's and the trained partner's: the read holds each as an account of its own, worked
// by the function that works the running version's, and the order changes list none of them, since none places an order.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public partial class ReadSurface
{
    static readonly DateOnly EarlierPromptNight = new(2026, 11, 18);

    static readonly DateOnly FixedFiveNight = new(2026, 11, 19);

    // The picker's store of 24.24 with an earlier S&P 500 version under the earlier prompt: DDD picked on 18 Nov, in its best
    // quarter, standing at 100 throughout; and the night of 27 Nov listed, the newest night the page reads its states as of.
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
    public async Task ThePickersEarlierVersionAndItsFixedFiveDrawTheStatesTheOneReadAnswers()
    {
        using var store = PickerStatesStore();
        var night = new DateOnly(2026, 11, 27);
        var settings = AccountFile.Read(store.Root)!;
        var book = await new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", night, settings);
        var earlierWho = OrderChanges.EarlierWho(JudgePrompt.Earlier[^1], "S&P 500");
        var fiveWho = OrderChanges.FixedFiveWho(JudgePrompt.Version, "S&P 500");

        // The read answers DDD under the earlier version's account and CCC, which the version's quarter left out, under the
        // fixed 5's; the running version's account holds neither. DDD bought at 100 on 19 Nov and, held its week at 100, sold
        // on its time on 26 Nov, the fifth session after; CCC bought at 100 on 20 Nov and sold on 27 Nov.
        var ddd = book.Of(earlierWho, "DDD", EarlierPromptNight)!;
        var ccc = book.Of(fiveWho, "CCC", FixedFiveNight)!;

        Assert.Equal((OrderStatus.Sold, FixedFiveNight, 100m), (ddd.Kind, ddd.BoughtOn!.Value, ddd.Paid!.Value));
        Assert.Equal((OrderStatus.Sold, new DateOnly(2026, 11, 20), 100m), (ccc.Kind, ccc.BoughtOn!.Value, ccc.Paid!.Value));
        Assert.NotNull(book.Of(fiveWho, "AAA", FixedFiveNight));
        Assert.Null(book.Of(OrderChanges.Picker + " on the S&P 500", "CCC", FixedFiveNight));
        Assert.Null(book.Of(OrderChanges.Picker + " on the S&P 500", "DDD", EarlierPromptNight));

        // The order changes list none of the page's own accounts: the worked index holds them apart from the picker's accounts.
        var (orders, _) = await AccountOrderWork.IndexAsync(new EquityBrief.Data.PaperReads(store.DatabaseFile), "GSPC", night, settings);

        Assert.Equal([earlierWho, fiveWho], orders.PageAccounts.Select(account => account.Who));
        Assert.DoesNotContain(orders.PickerAccounts ?? [], account => account.Who == earlierWho || account.Who == fiveWho);

        // The picks tab and the trades tab mark each of the two accounts' cards with the read's key, and the picks proof finds
        // no card drawn in a state the read does not answer.
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var picks = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500"));
        var trades = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));
        // The version across all 1,500 stocks is version 1, so the S&P 500's earlier version is version 2.
        var earlier = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?universe=500&{EquityBrief.Web.App.JudgeTradesLink.AccountKey}=version-2"));
        var five = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?universe=500&{EquityBrief.Web.App.JudgeTradesLink.AccountKey}=fixed-five"));
        var both = earlier + five;

        Assert.Contains($"data-key=\"{OrderStatuses.Key(earlierWho, "DDD", EarlierPromptNight)}\"", both, StringComparison.Ordinal);
        Assert.Contains($"data-key=\"{OrderStatuses.Key(fiveWho, "CCC", FixedFiveNight)}\"", both, StringComparison.Ordinal);
        Assert.Contains($"data-key=\"{OrderStatuses.Key(OrderChanges.Picker + " on the S&P 500", "AAA", FixedFiveNight)}\"", trades, StringComparison.Ordinal);

        // Each closed trade's row on the trades tab carries the state the read answers and its key, as a card does.
        Assert.Contains($"<tr data-row data-row-of=\"picker-closed\" data-state=\"{OrderStatus.Sold}\" data-key=\"{OrderStatuses.Key(earlierWho,"DDD", EarlierPromptNight)}\">", earlier, StringComparison.Ordinal);
        Assert.Contains($"<tr data-row data-row-of=\"picker-closed\" data-state=\"{OrderStatus.Sold}\" data-key=\"{OrderStatuses.Key(fiveWho,"CCC", FixedFiveNight)}\">", five, StringComparison.Ordinal);
        Assert.Empty(PicksProof.States("GSPC", [("The picker's picks", picks), ("The picker's trades", trades), ("The earlier version's trades", earlier), ("The fixed 5's trades", five)], book));
        Assert.Equal(DateOnly.Parse("2026-11-27", CultureInfo.InvariantCulture), book.Day);
    }
}
