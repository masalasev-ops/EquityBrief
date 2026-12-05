using System.Net;
using EquityBrief.Core.Cards;

namespace EquityBrief.Tests.Reading;

// read-surface, the operator's correction of 2026-11-30, item 6, carried from 24.53: an open trade on Reached today states its
// shares, what it cost and its money at risk at the stop before the night has written the day, from the account as the newest
// night it recorded left it, as its Recorded column states them once the night has.
// see: Each rule's account states its cash in its header, and Reached today states an open trade's shares before the night writes the day
public partial class ReadSurface
{
    // The S&P 400's night of 2 Oct as PlanTradesStore lists it, its order changes written that night, and an account of 10,000
    // risking one per cent: M3, bought on 29 Sep at 48.20 with its stop at 45.20, closing at 48.20 each session to the night,
    // read by the 10 am check of 5 Oct under its stop before any bar of 5 Oct is stored. Its risk of 100 at 3.00 a share buys
    // 33, cut by the cap of a tenth of the account, about 1,000, to 20 at 48.20: $964, risking $60. Once the night has written
    // 5 Oct, M3 closing at 46.00 above its stop, the Recorded column states the same and the row's own line is gone.
    [Fact]
    public async Task AnOpenTradeOnReachedTodayStatesItsSharesAndMoneyBeforeTheNightWritesTheDay()
    {
        using var store = PlanTradesStore();
        var who = EquityBrief.Core.Paper.SetupNames.WhoOf("breakout", "S&P 400");
        const string held = "20 shares, $964, risking $60";

        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row) VALUES ('order-changes-20261002', '2026-10-02', 'new', -1, '', '', '', 'None tonight', 0, '2026-10-03T02:00:00Z', NULL);");
        store.Execute(
            "INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, held_since, price, floor_price, open, low, high, last, quoted_at, state, asked, checked_at) VALUES " +
            $"('fill-check-1', '{StatesDay}', '10:00', 'MID', 'stop', '{who}', 'M3', '2026-09-28', '2026-09-29', '45.2', NULL, '45.5', '45.0', '45.6', '45.1', '2026-10-05T14:00:00Z', 'below', 1, '2026-10-05T14:01:00Z');");

        foreach (var session in new[] { "2026-09-29", "2026-09-30", "2026-10-01", IndexNight })
        {
            store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M3', '{session}', '48.2', '48.4', '48', '48.2', '48.2', 1000, 'eod', '{session}T22:00:00Z');");
        }

        AccountFile.Write(store.Root, new AccountSettings(10_000m, 1m, 1m));

        async Task<string> RowOfM3()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();
            var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/reached?universe=400&{EquityBrief.Web.App.SinglePageApp.ReachedDayKey}={StatesDay}"));

            return Assert.Single(Blocks(page, "<tr data-ticker=\"M3\"[^>]*>.*?</tr>"));
        }

        var before = await RowOfM3();

        Assert.Contains($"<td>29 Sep · New high<small class=\"rt-holding\" data-holding>{held}</small></td>", before, StringComparison.Ordinal);
        Assert.DoesNotContain("rt-rec", before, StringComparison.Ordinal);

        store.Execute($"INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES ('M3', '{StatesDay}', '45.5', '46.2', '45.0', '46', '46', 1000, 'eod', '2026-10-05T22:00:00Z');");
        WriteTheNight(store);

        var after = await RowOfM3();

        Assert.DoesNotContain("data-holding", after, StringComparison.Ordinal);
        Assert.Contains($"{EquityBrief.Core.Quotes.ReachRecords.AboveItsStop}: {held}", after, StringComparison.Ordinal);
    }
}
