using System.Globalization;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// From 24.15, on the operator's word of 2026-11-21: Home drawn for a past night adds to each card one line on what has
// happened to its trade since, read from the one read of each order's state as of the newest night: bought on a day at its
// price and open with its return so far; took profit; stopped out; sold; not bought, by the account's own reason; still
// waiting; or not recorded yet while the night writes.
// see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public static class HomeSince
{
    // The key Home's view holds a card's line under: its family and its stock.
    public static string Key(string family, string ticker) => family + "|" + ticker;

    // Each live rule's pick listed on the night drawn, its line worked from its state as of the newest night and the newest
    // close of each stock still held.
    public static IReadOnlyDictionary<string, string> Of(IReadOnlyList<PlannedTradeRow> planned, DateOnly night, OrderStatusBook statuses, IReadOnlyDictionary<string, decimal> closes) =>
        planned
            .Where(row => row.Live && row.Listed == night)
            .GroupBy(row => Key(row.Family, row.Ticker), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => Words(group.First(), statuses.OfFamily(group.First().Family, group.First().Ticker, night), closes.TryGetValue(group.First().Ticker, out var close) ? close : null), StringComparer.Ordinal);

    public static string Words(PlannedTradeRow row, OrderStatus? status, decimal? close)
    {
        switch (status)
        {
            case { Kind: OrderStatus.Waiting }:
                return PlannedTrades.BuysAtAPrice(row) ? "Still waiting for its price, until " + Day(status.LastDay ?? PlannedTrades.LastDay(row.Listed, row.Order.Window)) + "." : "Not bought yet.";
            case { Kind: OrderStatus.NotBought }:
                return "Not bought: " + status.Reason + ".";
            case { Kind: OrderStatus.Expired or OrderStatus.Cancelled }:
                return status.Words + ".";
            case { Kind: OrderStatus.Bought, BoughtOn: { } bought, Paid: { } fill }:
                var head = "Bought on " + Day(bought) + " at " + Price(fill);

                return close is { } held ? head + " and open, " + Change(fill, held) + MarkRenderer.SoFarWords + "." : head + " and open.";
            case { Kind: OrderStatus.Sold, BoughtOn: { } on, Paid: { } paid, On: { } sold, SoldAt: { } sale }:
                var how = status.Reason == "its take-profit" ? "took profit"
                    : status.Reason is { } why && why.StartsWith("its stop", StringComparison.Ordinal) ? "stopped out"
                    : status.Reason is { } trail && trail.StartsWith("its trailing stop", StringComparison.Ordinal) ? "stopped out"
                    : "sold";

                return "Bought on " + Day(on) + " at " + Price(paid) + "; " + how + " on " + Day(sold) + " at " + Price(sale) + ", " + Change(paid, sale) + ".";
            default:
                return OrderStatuses.NotRecordedLabel + ".";
        }
    }

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Price(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    // The move from what it paid as a signed percent to one place, worked in decimal and named a move in price, since no money
    // stands beside it.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string Change(decimal paid, decimal now)
    {
        var move = paid > 0 ? Math.Round((now / paid - 1m) * 100m, 1, MidpointRounding.AwayFromZero) : 0m;

        return (move > 0 ? "+" : string.Empty) + move.ToString("0.0", CultureInfo.InvariantCulture) + "% in price";
    }
}
