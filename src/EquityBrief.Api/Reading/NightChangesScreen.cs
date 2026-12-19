using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Home's card of what changed on a night, from what that night and the one stored before it hold: its lines with the account each
// happened in, an order several of the picker's accounts placed alike a line once with the others named, the operator's own trades
// beside them, and the day's money off the rules' and the picker's own walks.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
public static class NightChangesScreen
{
    // An account's name on a page of one index: that index, which the page names, left off it, and a capital where it opens.
    public static string Named(string account, string index)
    {
        var name = account.Replace(" on the " + index, string.Empty, StringComparison.Ordinal);

        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }

    public static IReadOnlyList<NightChangeLine> Lines(
        IReadOnlyList<NightChange> changes,
        Func<OrderStatus, string> account,
        IReadOnlyDictionary<string, string?> companies)
    {
        var lines = new List<NightChangeLine>();

        foreach (var group in changes.GroupBy(AsOne))
        {
            var first = group.First();

            lines.Add(new NightChangeLine(first, account(first.State), companies.GetValueOrDefault(first.State.Ticker), [.. group.Skip(1).Select(same => account(same.State))])
            {
                AlsoKeys = [.. group.Skip(1).Select(same => OrderStatuses.Key(same.State.Who, same.State.Ticker, same.State.Listed))],
            });
        }

        return lines;
    }

    // What makes two of the picker's accounts' lines one: the same thing on the same order at the same prices. A rule's is its own.
    static (string, string, DateOnly, string, decimal?, decimal?, decimal?, decimal?, string?) AsOne(NightChange change) =>
        (change.Kind, change.State.Ticker, change.State.Listed, change.State.Family is null && change.State.Who != MarkRenderer.YourOwnTrade ? string.Empty : change.State.Who, change.State.Price, change.State.Paid, change.State.SoldAt, change.State.Stop, change.State.Reason);

    // The operator's own trades on an index as of a night, each as an order the card's one function reads beside the accounts'.
    public static IReadOnlyList<OrderStatus> Yours(IReadOnlyList<TakenTradeRow> taken, string index, DateOnly night) =>
    [
        .. taken.Where(row => row.Index == index && row.FillDate <= night).Select(row =>
        {
            var ended = row.ExitDate ?? row.EndedOn;
            var sold = ended is { } on && on <= night;

            return new OrderStatus(index, MarkRenderer.YourOwnTrade, row.Ticker, row.Night, sold ? OrderStatus.Sold : OrderStatus.Bought)
            {
                BoughtOn = row.FillDate,
                Paid = row.Fill,
                Stop = row.Stop,
                TakeProfit = row.Target,
                On = sold ? ended : row.FillDate,
                SoldAt = sold ? row.ExitPrice ?? row.EndPrice : null,
                Reason = sold ? row.EndReason : null,
            };
        }),
    ];
}
