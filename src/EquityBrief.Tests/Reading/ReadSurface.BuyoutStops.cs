using System.Net;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A made-up buyout over the picker's constructed store: AAA and BBB picked on 19 November by the running version, a paper version and
// Statistics only, and DDD by an earlier version the night before. From the morning a deal is told each of the four accounts stops
// buying its stock, every trade bought by then is left as it was, and the pages say why the stock was not bought.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public partial class ReadSurface
{
    static string DealRow(string ticker, string from, bool stands = true) =>
        "INSERT INTO stock_deal (ticker, from_day, stands, accession, published_at, title, link, sentence, read_at, run_id) VALUES "
        + (stands
            ? $"('{ticker}', '{from}', 1, '0000900001-26-000001', '2026-10-06T20:30:00Z', '{ticker} files a report', 'https://example.invalid/{ticker}', '{ticker} has agreed to be bought.', '{from}T13:30:00Z', 'told-{from}');"
            : $"('{ticker}', '{from}', 0, NULL, NULL, NULL, NULL, NULL, '{from}T13:30:00Z', 'told-{from}');");

    static TemporaryStore BuyoutStore()
    {
        var store = PickerStatesStore();

        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('pick-19-500-paper-7', '2026-11-19', 'w', 2, 20261119, 'picked', '2026-11-20T01:40:00Z', '2026-11-20T01:50:00Z', 5, 2, 2, 0, '', 'GSPC', 'paper');");
        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + $"('2026-11-19', 1, 'pick-19-500-paper-7', 'GSPC', 'AAA', '1 week', '{JudgeMenu.Whole}', 'On paper.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1), "
            + $"('2026-11-19', 2, 'pick-19-500-paper-7', 'GSPC', 'BBB', '1 week', '{JudgeMenu.Whole}', 'On paper.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1);");
        store.Execute(
            "INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES "
            + "('2026-11-19', 'GSPC', 1, 'AAA', 2.0, '100', 2.0, 'fit', 'partner-account', '2026-11-19T23:20:00Z'), ('2026-11-19', 'GSPC', 2, 'BBB', 1.0, '100', 2.0, 'fit', 'partner-account', '2026-11-19T23:20:00Z');");

        return store;
    }

    // Each account's picks of the index as it stands on a night, 27 November's where none is given: what was bought and when, or why
    // it was not.
    static async Task<string[]> PickedBy(TemporaryStore store, DateOnly? on = null)
    {
        var night = on ?? new DateOnly(2026, 11, 27);
        var (orders, _) = await AccountOrderWork.IndexAsync(new PaperReads(store.DatabaseFile), "GSPC", night, AccountFile.Read(store.Root)!);

        return
        [
            .. orders.PickerAccounts!.Concat(orders.PageAccounts).SelectMany(account => account.Orders.OrderBy(order => order.Ticker, StringComparer.Ordinal).Select(order =>
                $"{OrderChanges.AsDrawn(account.Who)} | {order.Ticker} | "
                + (order.Trade is { } trade
                    ? FormattableString.Invariant($"bought {trade.Bought:d MMM} at {trade.Buy:0.00}, {(trade.Ended is { } ended ? $"sold {ended:d MMM} at {trade.Sale:0.00}" : "open")}, {order.Shares} shares")
                    : FormattableString.Invariant($"{order.NotBought} {order.NotBoughtOn:d MMM}")))),
        ];
    }

    [Fact]
    public async Task ABuyoutStopsTheBuyInEveryAccountOfThePickersAndLeavesWhatWasBoughtAlone()
    {
        using var before = BuyoutStore();
        using var told = BuyoutStore();

        // AAA's deal is told on the morning each of the three would buy it and DDD's on the morning the earlier version would; BBB's is
        // told the morning after its buys, and one of AAA's told and ended a month before says nothing of the 20th.
        told.Execute(DealRow("AAA", "2026-10-19") + DealRow("AAA", "2026-10-26", stands: false) + DealRow("AAA", "2026-11-20") + DealRow("BBB", "2026-11-23") + DealRow("DDD", "2026-11-19"));

        var (was, now) = (await PickedBy(before), await PickedBy(told));
        var accounts = was.Select(line => line.Split(" | ")[0]).Distinct(StringComparer.Ordinal).ToArray();

        Assert.Equal(4, accounts.Length);
        Assert.Equal(7, was.Length);
        Assert.All(was, line => Assert.Contains("| bought ", line, StringComparison.Ordinal));
        Assert.Equal(
            was.Select(line => line.Split(" | ") is var parts && parts[1] switch { "AAA" => "20 Nov", "DDD" => "19 Nov", _ => null } is { } morning
                ? $"{parts[0]} | {parts[1]} | {PickerNotBought.Buyout} {morning}"
                : line),
            now,
            StringComparer.Ordinal);
        Assert.Equal(4, now.Count(line => line.Contains(PickerNotBought.Buyout, StringComparison.Ordinal)));

        // The one read of the accounts answers each as not bought, and none of BBB's three.
        var book = await new EquityBrief.Api.Reading.ReadApi(told.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", new DateOnly(2026, 11, 27), AccountFile.Read(told.Root)!);

        Assert.Equal(
            Enumerable.Repeat((OrderStatus.NotBought, PickerNotBought.BuyoutOrder), 4),
            book.States.Where(state => state.Ticker is "AAA" or "DDD").Select(state => (state.Kind, state.Reason!)));
        Assert.All(book.States.Where(state => state.Ticker == "BBB"), state => Assert.NotEqual(OrderStatus.NotBought, state.Kind));

        // The picker's picks say so on the stock's card and draw no trade of it, and its trades page holds BBB and not AAA.
        using var host = new Host(told.Root);
        using var client = host.CreateClient();

        var picks = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500"));
        var trades = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));

        Assert.Matches("AAA<span>1, not bought: being bought out</span>", picks);
        Assert.Matches("data-buyout-skip>[^<]*its company is being bought out", picks);
        Assert.Equal(["BBB"], Blocks(trades, "data-pk-line=\"[a-z]+\"[^>]*data-key=\"[^\"]*\"").Select(line => System.Text.RegularExpressions.Regex.Match(line, "\\b(AAA|BBB|CCC|DDD)\\b").Value).Distinct());
        Assert.Contains("its company is being bought out", trades, StringComparison.Ordinal);
    }
}
