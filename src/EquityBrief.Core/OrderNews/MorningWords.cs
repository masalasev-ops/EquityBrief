using System.Globalization;
using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.OrderNews;

// What a morning's read says once it has ended, in its one phone message and in its own row on the Run page, off the one list the
// order changes draw: each order the news keeps from buying that day with why in a few words, each clear again, and how many could
// not be read. Every other order stands as it was placed and neither names it, and the picker's are named only where a buyout ends
// them and in no count of how many were read.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class MorningWords
{
    public const string Title = "News before the open";

    // The orders a list of the message draws on a line each before it names the rest by their stocks alone, which keeps the whole
    // inside what the phone's service takes as a message and not as a file.
    public const int Lines = 20;

    public static string Message(MorningOrders orders)
    {
        var text = new StringBuilder();
        MorningOrder[] unread = [.. orders.Held.Where(UnreadAlone)];

        text.Append(Title).Append(", ").Append(OrderChanges.Day(orders.News.Day)).Append('\n');
        text.Append("Held back by the news").Append(orders.Held.Count == 0 ? ": none\n" : Counted(orders.Held) + ", so cancel any of these you have placed:\n");
        Each(text, [.. orders.Held.Except(unread)], one => Named(one) + ": " + OrderNewsWords.Briefly(one.News.Morning!));

        if (unread.Length > 0)
        {
            text.Append("- News not read: ").Append(Stocks(unread)).Append('\n');
        }

        text.Append("Clear again").Append(orders.ClearAgain.Count == 0 ? ": none\n" : Counted(orders.ClearAgain) + ", so place these again:\n");
        Each(text, orders.ClearAgain, one => Named(one) + (OrderNewsWords.Restarted(one.News.Morning!) is { } again ? ": " + again : string.Empty));

        return text.Append(Read(orders)).Append('\n').ToString();
    }

    // The same in one line, the orders by their stocks alone.
    public static string Row(MorningOrders orders) =>
        "Held back by the news: " + Stocks(orders.Held) + ". Clear again: " + Stocks(orders.ClearAgain) + ". " + Read(orders);

    static bool UnreadAlone(MorningOrder one) => one.News.Morning!.Reasons is [OrderMorning.NotReadReason];

    static void Each(StringBuilder text, IReadOnlyList<MorningOrder> orders, Func<MorningOrder, string> said)
    {
        foreach (var one in orders.Take(Lines))
        {
            text.Append("- ").Append(said(one)).Append('\n');
        }

        if (orders.Count > Lines)
        {
            text.Append("- and ").Append(Number(orders.Count - Lines)).Append(" more: ").Append(Stocks([.. orders.Skip(Lines)])).Append('\n');
        }
    }

    // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
    static string Named(MorningOrder one) => one.Order.Ticker + ", " + StrategyNames.Read(OrderChanges.AsDrawn(one.Order.Who));

    static string Counted(IReadOnlyList<MorningOrder> orders) => " (" + Number(orders.Count) + ")";

    static string Stocks(IReadOnlyList<MorningOrder> orders) => orders.Count == 0 ? "none" : string.Join(", ", orders.Select(one => one.Order.Ticker).Distinct(StringComparer.Ordinal));

    static string Read(MorningOrders orders) => (orders.Orders, orders.Held.Count(one => OrdersToRead.Stopped(one.Order.Who) && one.News.Morning!.NotRead.Count > 0)) switch
    {
        (0, _) => "No order could buy today",
        (1, 0) => "The one order's news was read",
        (1, _) => "The one order's news could not be read",
        (var all, 0) => "All " + Number(all) + " orders' news was read",
        var (all, unread) => "The news of " + Number(unread) + " of " + Number(all) + " orders could not be read",
    };

    static string Number(int count) => count.ToString(CultureInfo.InvariantCulture);
}
