using System.Globalization;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Winners;

// What happened to one of a month's ten in a sentence or two, from its stored row alone. Each sentence holds the day or the price of
// its own stock, so ten of them on a page never say the same one again.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static class WinnerWords
{
    public const string NoPrice = ", but no order could be placed: its chart gave no price to buy at, or its stop would have stood too close.";

    public const string EndedUnbought = ", and its order ended with nothing bought.";

    public const string OneShare = "one share cost more than it puts into one stock";

    public const string StillHeld = " and still held it at the end of the month.";

    // None for a stock no strategy did anything about, whose reason says it all.
    public static string? Said(MonthWinner row)
    {
        if (row.Family is not { } family)
        {
            return null;
        }

        var who = StrategyNames.Of(family);

        return row.Reason switch
        {
            WinnerReasons.NotReached => $"{who} picked it on {Day(row.PickedOn!.Value, row)}{NotReached(row)}",
            WinnerReasons.NoCash => $"{who} picked it on {Day(row.PickedOn!.Value, row)}. When it could have bought on {Day(row.StoppedOn!.Value)}, "
                + (row.CashLeft is { } left ? $"its account had {Dollars(left)} left, too little for the trade." : OneShare + "."),
            WinnerReasons.HeldBack => $"{who} was set to buy it{At(row)}. The 8:30 check stopped the order on {Day(row.StoppedOn!.Value)}: {Held(row.HeldWhy)}.",
            _ => Traded(row, who),
        };
    }

    // What the AI stock picker did with it, none where its running account never held it in the month.
    public static string? Picker(MonthWinner row) =>
        row.PickerBoughtOn is not { } on ? null
        : on < row.Month ? $"The AI stock picker had held it since {Day(on, row)}."
        : $"The AI stock picker bought it on {Day(on)}.";

    // Why a morning's read stopped the order, its reasons as that morning stored them, joined by commas.
    public static string Held(string? reasons)
    {
        string[] said =
        [
            .. (reasons ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(reason => reason switch
            {
                OrderMorning.YourWordReason => "you held it back",
                OrderMorning.NotReadReason => "its news could not be read",
                OrderMorning.BoughtOutReason => "its company was being bought out",
                OrderMorning.BadNewsReason => "bad news of its company",
                OrderMorning.NotSettledReason => "its news had not settled yet",
                OrderMorning.BadIndustryReason => "bad news of its industry",
                OrderMorning.ResultsReason => "its results were due",
                _ => throw new ArgumentException($"No morning stores the reason '{reason}'.", nameof(reasons)),
            }),
        ];

        return said switch
        {
            [] => "its news",
            [var one] => one,
            _ => string.Join(", ", said[..^1]) + " and " + said[^1],
        };
    }

    static string NotReached(MonthWinner row)
    {
        if (row.Price is not { } price)
        {
            return row.UpTo ? EndedUnbought : NoPrice;
        }

        if (row is { OpenedUnder: true, Floor: { } floor, Nearest: { } opened, NearestOn: { } on })
        {
            return $" and would pay {Dollars(floor)} to {Dollars(price)}. It opened at {Dollars(opened)} on {Day(on)}, under the least it would pay.";
        }

        return (row.UpTo ? $" and would pay up to {Dollars(price)}" : $" and waited for {Dollars(price)}")
            + (row is { Nearest: { } lowest, NearestOn: { } day } ? $". {(row.PickedOn < row.Month ? "Its lowest price that month, while the order stood," : "The lowest it fell")} was {Dollars(lowest)}, on {Day(day)}." : EndedUnbought);
    }

    static string Traded(MonthWinner row, string who)
    {
        var (bought, paid) = (row.BoughtOn!.Value, row.Paid!.Value);
        var beside = bought < row.Month ? $", from {Dollars(paid)}" : Risen(row, paid);
        var said = bought < row.Month
            ? $"{who} had held it since {Day(bought, row)}{beside}"
            : $"{who} bought it on {Day(bought)} at {Dollars(paid)}{beside}";

        said += row switch
        {
            { PartOn: { } part, PartAt: { } at, SoldOn: { } rest, SoldAt: { } final } => $". It sold part of it on {Day(part)} at {Dollars(at)} and the rest on {Day(rest)} at {Dollars(final)}.",
            { PartOn: { } part, PartAt: { } at } => $". It sold part of it on {Day(part)} at {Dollars(at)} and still held the rest at the end of the month.",
            { SoldOn: { } sold, SoldAt: { } at } => $". It sold it on {Day(sold)} at {Dollars(at)}.",
            _ => (beside.Length > 0 ? "," : string.Empty) + StillHeld,
        };

        if (row is { Reason: WinnerReasons.TooEarly, SoldAt: { } ended } && Percent(row.ToClose, ended) is >= 1 and var more)
        {
            said += $" It rose another {more}% after that.";
        }

        return row.Trades > 1 ? said + $" It traded {row.Ticker} {row.Trades} times that month." : said;
    }

    // How far it had risen from the close the month is counted from as it was bought.
    static string Risen(MonthWinner row, decimal paid) =>
        Percent(paid, row.FromClose) switch
        {
            > 0 and var risen => $", when it had risen {risen}%",
            < 0 and var fallen => $", when it was {-fallen}% lower than where it began the month",
            _ => string.Empty,
        };

    static int Percent(decimal to, decimal from) => (int)Math.Round(((to / from) - 1m) * 100m, MidpointRounding.AwayFromZero);

    static string At(MonthWinner row) => row.Price is not { } price ? string.Empty : row.UpTo ? $" at up to {Dollars(price)}" : $" at {Dollars(price)}";

    public static string Dollars(decimal price) => (price < 0m ? "-$" : "$") + Math.Abs(price).ToString("#,##0.00", CultureInfo.InvariantCulture);

    public static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    // A day of another year than the month's names its year.
    static string Day(DateOnly day, MonthWinner row) => day.Year == row.Month.Year ? Day(day) : day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}
