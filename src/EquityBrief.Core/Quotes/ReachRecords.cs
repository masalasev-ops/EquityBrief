using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Quotes;

// One line of a night's order changes for one stock under one who on one index: its list and its words.
public sealed record NightLine(string List, string Words);

// What the night's run recorded for one row of Reached today: its words, the price it bought or sold at where it traded,
// whether a trade was sold, and where the night read the row otherwise than the checks, the words saying so.
public sealed record ReachRecord(string Words, decimal? Price, bool Sold, string? Otherwise);

// What the night recorded for each order and trade the day's checks read, from that night's own order changes: a fill as
// "Bought at $x", a sale as "Sold at $x", an order the night did not fill by the night's reason, a trade under its stop that
// closed above it as still open, and where the night and the checks differ, the row says so as the order changes do. The
// night's run stays the record; the checks' rows are never rewritten to agree with it.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
public static class ReachRecords
{
    public const string Heading = "Recorded";

    public const string StillWaiting = "Not bought: still waiting";

    public const string UnderFloor = "Not bought: it opened under its floor";

    public const string StillOpen = "Still open";

    public const string AboveItsStop = "Still open: closed above its stop";

    const string NotBought = "Not bought: ";

    public static ReachRecord Of(string kind, string state, bool outside, decimal price, decimal? seen, TimeOnly slot, string ticker, string who, IReadOnlyList<NightLine> lines)
    {
        if (kind == ReachChecks.Buy)
        {
            var fill = lines.FirstOrDefault(line => line.List == OrderChanges.Filled);
            var filled = fill is null ? null : PriceAfter(fill.Words, OrderChanges.BoughtAt);

            if (fill is not null && filled is { } bought)
            {
                var otherwise = state == ReachChecks.Reached ? null
                    : outside ? "The checks read it opening under its floor, and the night's bars bought it."
                    : "No check read its buy price reached, and the night's bars bought it.";

                return new ReachRecord("Bought at $" + OrderChanges.Price(bought) + MoneyAfter(fill.Words, OrderChanges.BoughtAt), bought, false, otherwise);
            }

            var words = lines.FirstOrDefault(line => line.List == OrderChanges.Ended) is { } ended ? NotBoughtWords(ReasonOf(ended.Words, ticker, who))
                : outside ? UnderFloor
                : StillWaiting;

            return new ReachRecord(
                words,
                null,
                false,
                state == ReachChecks.Reached && seen is { } low
                    ? $"The {ReachChecks.Words(slot)} check read its day's low at ${OrderChanges.Price(low)}, at or under its buy price of ${OrderChanges.Price(price)}, and the night's bars did not fill it."
                    : null);
        }

        var sale = lines.FirstOrDefault(line => line.List == OrderChanges.Sold);

        if (sale is not null && PriceAfter(sale.Words, OrderChanges.SoldAt) is { } sold)
        {
            var onTarget = sale.Words.Contains(" on its take-profit,", StringComparison.Ordinal);
            var onStop = sale.Words.Contains(" on its stop,", StringComparison.Ordinal);
            var otherwise = state is ReachChecks.Reached or ReachChecks.Below ? null
                : onTarget ? "No check read its take-profit reached, and the night's bars sold it there."
                : onStop ? "No check read it under its stop, and the night's close sold it there."
                : null;

            // A trade the night sold under its stop reads so, and never as still below it.
            // see: A trade the night sold is drawn as sold on every page and never as below its stop
            return new ReachRecord((onStop ? "Closed under its stop, sold at $" : "Sold at $") + OrderChanges.Price(sold) + MoneyAfter(sale.Words, OrderChanges.SoldAt), sold, true, otherwise);
        }

        if (kind == ReachChecks.Stop && state == ReachChecks.Below)
        {
            return new ReachRecord(AboveItsStop, null, false, null);
        }

        return new ReachRecord(
            StillOpen,
            null,
            false,
            kind == ReachChecks.TakeProfit && state == ReachChecks.Reached && seen is { } high
                ? $"The {ReachChecks.Words(slot)} check read its day's high at ${OrderChanges.Price(high)}, at or over its take-profit of ${OrderChanges.Price(price)}, and the night's bars did not sell it."
                : null);
    }

    // The price a fill's or a sale's line names after its words, as the order changes write it.
    public static decimal? PriceAfter(string words, string named)
    {
        var at = words.IndexOf(named, StringComparison.Ordinal);

        if (at < 0)
        {
            return null;
        }

        var start = at + named.Length;
        var end = start;

        while (end < words.Length && (char.IsDigit(words[end]) || words[end] is ',' or '.'))
        {
            end++;
        }

        return decimal.TryParse(words[start..end].TrimEnd('.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ? price : null;
    }

    // The shares and money a fill's or a sale's line names after its price, as the order changes write them: ": 66 shares,
    // $7,348, risking $996"; empty where the line names none.
    // see: Every order and trade states its shares and money, and each account's header its cash, what is invested and its open trades
    public static string MoneyAfter(string words, string named)
    {
        var at = words.IndexOf(named, StringComparison.Ordinal);
        var money = at < 0 ? null : words[at..].Split("; ", StringSplitOptions.None).FirstOrDefault(part => part.Contains(" shares, ", StringComparison.Ordinal));

        return money is null ? string.Empty : ": " + money;
    }

    // A line's reason after its stock and who, as the order changes write it.
    static string ReasonOf(string words, string ticker, string who)
    {
        var opening = ticker + ", " + who + ": ";

        return words.StartsWith(opening, StringComparison.Ordinal) ? words[opening.Length..]
            : words.IndexOf(": ", StringComparison.Ordinal) is var cut and >= 0 ? words[(cut + 2)..]
            : words;
    }

    // A reason in the column's words: one already saying it was not bought keeps its words, others are said after it.
    static string NotBoughtWords(string reason) =>
        reason.StartsWith("not bought", StringComparison.OrdinalIgnoreCase)
            ? char.ToUpperInvariant(reason[0]) + reason[1..]
            : NotBought + reason;
}
