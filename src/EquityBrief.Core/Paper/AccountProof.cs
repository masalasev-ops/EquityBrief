using System.Globalization;
using EquityBrief.Core.Quotes;

namespace EquityBrief.Core.Paper;

// The picks proof's account part: the night's order changes as stored and Reached today's Recorded column held to each
// account's own walk, account by account, with every share count. A fill the walk bought is a fill line with the walk's
// shares; a pick or trade the walk bought none of is never a fill line and is a line saying it was not bought; a picker's
// pick its account holds or waits on places no new order; every fill line stands for a buy the walk made; and Reached today
// records a buy only where the walk bought it. Each mismatch comes back in plain words with its index and stock.
// see: The picks proof holds the order changes and Reached today to each account's walk, account by account with every share count
public static class AccountProof
{
    // One buy row of Reached today on the night, as its Recorded column reads it.
    public sealed record ReachedBuy(string Index, string Who, string Ticker, string Recorded);

    public static IReadOnlyList<(string Index, string Ticker, string Words)> Check(
        DateOnly night,
        IReadOnlyList<IndexOrders> indices,
        IReadOnlyList<OrderChange> stored,
        IReadOnlyList<ReachedBuy> reached)
    {
        var lines = new List<(string, string, string)>();
        var bought = new HashSet<(string Index, string Who, string Ticker)>();
        var unbought = new HashSet<(string Index, string Who, string Ticker)>();

        OrderChange? Line(string list, string index, string who, string ticker) =>
            stored.FirstOrDefault(change => change.List == list && change.Index == index && change.Who == who && change.Ticker == ticker);

        void Bought(string index, string who, string ticker, long shares)
        {
            bought.Add((index, who, ticker));

            if (Line(OrderChanges.Filled, index, who, ticker) is not { } filled)
            {
                lines.Add((index, ticker, $"{who}: the account bought {Shares(shares)} and the order changes name no fill"));
            }
            else if (filled.Row?.Shares is { } said && said != shares)
            {
                lines.Add((index, ticker, $"{who}: the account bought {Shares(shares)} and the order changes say {Shares(said)}"));
            }
        }

        void NotBought(string index, string who, string ticker)
        {
            unbought.Add((index, who, ticker));

            if (Line(OrderChanges.Filled, index, who, ticker) is not null)
            {
                lines.Add((index, ticker, $"{who}: the order changes name a fill the account bought none of"));
            }
        }

        foreach (var index in indices)
        {
            foreach (var account in index.Accounts)
            {
                foreach (var one in account.Walked.Where(one => one.Trade.Bought == night))
                {
                    if (one.Skipped is null)
                    {
                        Bought(index.Index, account.Who, one.Trade.Ticker, one.Shares);
                    }
                    else
                    {
                        NotBought(index.Index, account.Who, one.Trade.Ticker);
                    }
                }
            }

            foreach (var picker in index.PickerAccounts ?? [])
            {
                foreach (var pick in picker.Orders)
                {
                    if (pick.Night == night && OrderChanges.PlacesNoOrder(picker.Orders, pick, night) && Line(OrderChanges.NewOrders, index.Index, picker.Who, pick.Ticker) is not null)
                    {
                        lines.Add((index.Index, pick.Ticker, $"{picker.Who}: a new order for a stock its account holds or waits on"));
                    }

                    if (pick.NotBought is null && pick.Trade is { } trade && trade.Bought == night && !OrderChanges.PlacesNoOrder(picker.Orders, pick, pick.Night))
                    {
                        if (pick.Skipped is null && pick.Shares is { } shares)
                        {
                            Bought(index.Index, picker.Who, pick.Ticker, shares);
                        }
                        else
                        {
                            NotBought(index.Index, picker.Who, pick.Ticker);
                        }
                    }
                }
            }
        }

        // Every fill line stands for a buy its account's walk made.
        foreach (var filled in stored.Where(change => change.List == OrderChanges.Filled && !bought.Contains((change.Index, change.Who, change.Ticker))))
        {
            lines.Add((filled.Index, filled.Ticker, $"{filled.Who}: the order changes name a fill no account's walk made"));
        }

        // Reached today records a buy only where the account's walk bought it.
        foreach (var row in reached)
        {
            var recordedBought = row.Recorded.StartsWith("Bought at", StringComparison.Ordinal);

            if (recordedBought && unbought.Contains((row.Index, row.Who, row.Ticker)))
            {
                lines.Add((row.Index, row.Ticker, $"{row.Who}: Reached today records it bought and the account bought none of it"));
            }
            else if (!recordedBought && bought.Contains((row.Index, row.Who, row.Ticker)))
            {
                lines.Add((row.Index, row.Ticker, $"{row.Who}: Reached today records \"{row.Recorded}\" and the account bought it"));
            }
        }

        return lines;
    }

    static string Shares(long shares) => shares.ToString("#,0", CultureInfo.InvariantCulture) + (shares == 1 ? " share" : " shares");

    // Reached today's Recorded words for a buy row, as its page reads them from the night's lines.
    public static string RecordedOf(string state, decimal price, TimeOnly slot, string ticker, string who, IReadOnlyList<OrderChange> stored) =>
        ReachRecords.Of(ReachChecks.Buy, state, false, price, null, slot, ticker, who, [.. stored.Where(change => change.Who == who && change.Ticker == ticker).Select(change => new NightLine(change.List, change.Shown))]).Words;
}
