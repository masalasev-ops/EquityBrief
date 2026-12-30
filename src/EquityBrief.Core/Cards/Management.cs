using System.Globalization;

namespace EquityBrief.Core.Cards;

// How a taken trade is managed, in the rule's own terms and no others, written from the family and the plan the card
// stored: each stop a close below it, since every rule here sells on a close through its stop and never on a price
// touched during a session; a target a close at or above it; a trailing stop raised to the highest close less the plan's
// distance and never lowered; and the cap a count of sessions from the buy. From 21.14 a swing trade a close through its
// stop, at its target or under its trail ends is sold at the next session's open, as the short-term dip sells after its
// stop's close or its exit's; each sells at its last session's close. No step a rule lacks is named.
// The terms are said in the reader's words: a session a trading day, the cap a time limit and a rebalance a reshuffle.
// see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
// see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close
// see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
// see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
public static class Management
{
    // What a pick whose take-profit is not priced until its buy says of it.
    public const string SetFromTheBuy = "Take profit at a price set from the buy: the nearest price above it where the stock turned down before, or a multiple of the risk above it.";

    // What a trade that has sold part of itself says where its plan names no price for the rest.
    public const string NoPriceOnTheRest = "Part of it has sold, and the rest has no price to sell at.";

    // A short-term dip pick's management: sold at the next session's open after a close under its stop or one its exit
    // reads, by its dial's level, above its exit's average of closes, from 22.3 its 2-session RSI closing above its level
    // or a close above the close before, and at the close of its last session where neither came.
    public static IReadOnlyList<string> ForDip(decimal? stop, int exitLevel, int? timeLimit, decimal? takeProfit = null)
    {
        var words = new List<string>();

        if (stop is { } floor)
        {
            words.Add($"Sell at the next trading day's open after a day that closes below {Price(floor)}.");
        }

        words.Add(exitLevel switch
        {
            Families.DipRule.RsiExit => FormattableString.Invariant($"Sell at the next trading day's open after a day its {Families.DipRule.RsiSessions}-day RSI closes above {exitLevel}."),
            Families.DipRule.UpCloseExit => "Sell at the next trading day's open after a day that closes above the day before.",
            _ => FormattableString.Invariant($"Sell at the next trading day's open after a day that closes above its {exitLevel}-day average close."),
        });
        words.Add(takeProfit is { } aim
            ? $"Sell at the next trading day's open after a day that closes at or above {Price(aim)}."
            : SetFromTheBuy);

        if (timeLimit is { } most)
        {
            words.Add(FormattableString.Invariant($"Otherwise sell at the close {most} trading days after the buy."));
        }

        return words;
    }

    // From the operator's order of 2026-11-14 every pick takes profit at a price, so no card says it has none: a sale naming no
    // target of its own sells at its take-profit price, and the heavyweights' book sells at the night's close under its stop or
    // at its take-profit beside the sale its registration states, named by no one way where a page hands none.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    // see: One function states how an account sells and every page states an exit by it
    //
    // The night the pick was listed on says how its strategy sold then, asked with none as it sells now.
    // see: Fundamentals sells at the next open after the close that decides it
    public static IReadOnlyList<string> For(decimal? stop, decimal? target, decimal? trail, int? cap, bool heavyweights, decimal? takeProfit = null, Paper.BookSales? sales = null, bool half = false, string? family = null, DateOnly? listed = null)
    {
        if (heavyweights)
        {
            return
            [
                .. HeavyweightSale(sales),
                "Sell at its last close as a member if it leaves the index.",
                .. BookExit(stop, takeProfit ?? target, half),
            ];
        }

        if (Paper.HowItSells.IsBook(family) && !Paper.HowItSells.AtThatClose(family, listed))
        {
            return
            [
                .. BookExit(stop, takeProfit ?? target, half, atThatClose: false),
                "Sell at the next trading day's open after the night a new filing drops its score below what it is kept at.",
                "Sell at the next trading day's open if it leaves the index, or at its last close if it no longer trades.",
                .. cap is { } days ? new[] { NextOpenAfter(days) } : [],
            ];
        }

        // The other monthly strategy, and Fundamentals before it sold at the next open, sell at that close, and by their own rule at
        // a close.
        // see: A page states the settings its strategy runs with, and a check reads each beside its rule
        if (Paper.HowItSells.IsBook(family))
        {
            return
            [
                .. BookExit(stop, takeProfit ?? target, half),
                family == Families.ImprovingRule.Name
                    ? "Sell at the close of the night a new filing drops its score below what it is kept at."
                    : "Sell at the close of a month's reshuffle that drops it.",
                "Sell at its last close as a member if it leaves the index.",
                .. cap is { } longest ? new[] { FormattableString.Invariant($"Otherwise sell at the close {longest} trading days after the buy.") } : [],
            ];
        }

        var words = new List<string>();

        if (stop is { } floor)
        {
            words.Add(trail is { } distance
                ? $"Sell at the next trading day's open after a day that closes below the stop, {Price(floor)} at the buy, raised after each close to that close less {Price(distance)} and never lowered."
                : $"Sell at the next trading day's open after a day that closes below {Price(floor)}.");
        }

        words.Add((target ?? takeProfit) is { } goal
            ? $"Sell at the next trading day's open after a day that closes at or above {Price(goal)}."
            : SetFromTheBuy);

        if (cap is { } most)
        {
            words.Add(FormattableString.Invariant($"Otherwise sell at the close {most} trading days after the buy."));
        }

        return words;
    }

    // How a trade already bought is sold, from the stop and the take-profit its account sells it by: at the night's close, or at the
    // next open as every swing trade and every trade of a book that does, no price it does not hold among them, and where part of it
    // has sold and nothing sells the rest at a price, that it has none. The dip's own signal is said in the words given.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public static IReadOnlyList<string> Held(decimal? stop, decimal? takeProfit, decimal? trail, int? cap, bool book, bool partSold, bool heavyweights, Paper.BookSales? sales = null, bool half = false, string? signal = null, bool atThatClose = true)
    {
        var words = new List<string>();

        if (heavyweights)
        {
            words.AddRange(HeavyweightSale(sales));
            words.Add("Sell at its last close as a member if it leaves the index.");
        }

        if (stop is { } floor)
        {
            words.Add(book && atThatClose ? $"Sell at the close of a day that closes below {Price(floor)}."
                : trail is { } distance ? $"Sell at the next trading day's open after a day that closes below the stop, {Price(floor)} now, raised after each close to that close less {Price(distance)} and never lowered."
                : $"Sell at the next trading day's open after a day that closes below {Price(floor)}.");
        }

        if (signal is not null)
        {
            words.Add(signal);
        }

        if (takeProfit is { } aim)
        {
            words.Add(book
                ? TakesProfit(aim, half, atThatClose)
                : $"Sell at the next trading day's open after a day that closes at or above {Price(aim)}.");
        }
        else if (partSold)
        {
            words.Add(NoPriceOnTheRest);
        }

        if (cap is { } most)
        {
            words.Add(book && !atThatClose ? NextOpenAfter(most) : FormattableString.Invariant($"Otherwise sell at the close {most} trading days after the buy."));
        }

        return words;
    }

    // How the heavyweights' rule sells beside the stop and the take-profit, a line for each way its registration states.
    static IEnumerable<string> HeavyweightSale(Paper.BookSales? sales)
    {
        if (sales is null)
        {
            yield return "Kept until its setup's own rule sells it, as its setup's card states.";

            yield break;
        }

        var reshuffled = sales.AtTheReshuffle || !sales.UnderItsAverage;

        if (reshuffled)
        {
            yield return "Kept while it leads its sector: sell at the close of a month's reshuffle, its first trading day or the first after it whose stored year holds the closes the rule reads, where the rule would no longer buy it.";
        }

        if (sales.UnderItsAverage)
        {
            yield return reshuffled
                ? "Sell at the close of a day that closes under its 200-day average."
                : "Kept through every reshuffle: sell at the close of a day that closes under its 200-day average.";
        }
    }

    // A book's holding's stop and take-profit, each sold at the night's close or at the next open as its strategy sells; where neither
    // is stored, that each is set as it is bought, with no figure of an exit the strategy may not run. One selling half of it at its
    // take-profit says so.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static IReadOnlyList<string> BookExit(decimal? stop, decimal? takeProfit, bool half = false, bool atThatClose = true) =>
    [
        stop is { } floor
            ? $"Sell {AfterADay(atThatClose)} below {Price(floor)}."
            : $"Its stop is set when it is bought, and it sells {AfterADay(atThatClose)} below it.",
        takeProfit is { } aim
            ? TakesProfit(aim, half, atThatClose)
            : $"Its take profit is set with its stop, and it sells {AfterADay(atThatClose)} at or above it.",
    ];

    static string TakesProfit(decimal aim, bool half, bool atThatClose) =>
        $"Take profit{(half ? " on half" : string.Empty)} {AfterADay(atThatClose)} at or above {Price(aim)}{(half && atThatClose ? Paper.HowItSells.HalfCounted : string.Empty)}.";

    static string AfterADay(bool atThatClose) => atThatClose ? "at the close of a day that closes" : "at the next trading day's open after a day that closes";

    // The time limit of a trade its last day's close decides and the next open sells.
    static string NextOpenAfter(int days) => FormattableString.Invariant($"Otherwise sell at the next trading day's open once it has been held {days} trading days.");

    static string Price(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);
}
