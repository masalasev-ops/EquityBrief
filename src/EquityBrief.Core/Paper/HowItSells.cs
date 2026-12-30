namespace EquityBrief.Core.Paper;

// Which ways a monthly book sells beside its stop and its take-profit: at a reshuffle, and at a close under its stock's 200-day
// average.
public sealed record BookSales(bool AtTheReshuffle = true, bool UnderItsAverage = false)
{
    // The same after "sells when", for every page that states them.
    // see: One function states how an account sells and every page states an exit by it
    public string When =>
        !AtTheReshuffle && UnderItsAverage ? "it closes under its 200-day average"
        : "a monthly reshuffle drops it" + (UnderItsAverage ? " or it closes under its 200-day average" : string.Empty);

    // The same as a plan's last exit, beside "Otherwise sell after".
    public string After =>
        !AtTheReshuffle && UnderItsAverage ? "A close under its 200-day average"
        : "Its next reshuffle" + (UnderItsAverage ? " or a close under its 200-day average" : string.Empty);
}

// How an account sells once a close stands past a trade's stop or its take-profit, told whether it sells at that close: the sector
// heavyweights and Quality do, and every other account sells at the next session's open, Fundamentals among them for every order
// listed from the night it began to. Every page, message and order line that states an exit reads its words here, so no two of them
// state it differently.
// see: One function states how an account sells and every page states an exit by it
// see: Fundamentals sells at the next open after the close that decides it
public static class HowItSells
{
    // Whether a family's account is a book, which holds equal parts and buys at a month's reshuffle or on a filing; a family never
    // named is not one.
    public static bool IsBook(string? family) => family is not null && SetupNames.Books.Contains(family);

    // Whether an account sells a trade at the close that decides it, by its family and the night the trade was listed on; asked with
    // no night, as the family sells now.
    public static bool AtThatClose(string? family, DateOnly? listed = null) => IsBook(family) && !NextOpenSales.Of(family, listed ?? DateOnly.MaxValue);

    // The same by who an account is, "fundamentals on the S&P 500", for a line that carries no family. A line of a night reads that
    // night: every order an earlier night listed ended as the family began to sell so.
    public static bool WhoAtThatClose(string who, DateOnly on) =>
        SetupNames.IsBook(who) && !(on >= NextOpenSales.From && who.StartsWith(SetupNames.WhoOf(EquityBrief.Core.Families.ImprovingRule.Name, string.Empty), StringComparison.Ordinal));

    // What opens an exit before its price, "at the next open after a close" below or at or above it.
    public static string Once(bool atThatClose) => atThatClose ? "at the close of a day that closes" : "at the next open after a close";

    public static string Once(string? family, DateOnly? listed = null) => Once(AtThatClose(family, listed));

    // The same opening a sentence.
    public static string AsOpening(bool atThatClose) => atThatClose ? "At the close of a day that closes" : "At the next open after a close";

    // When it sells once a day's close has decided it: as a check's row, an order line and a trade's state end.
    public static string Then(bool atThatClose) => atThatClose ? "sells at that close" : "sells at the next open";

    public static string Short(bool atThatClose) => atThatClose ? "at that close" : "at the next open";

    // What a monthly strategy's order says of its stop and its take-profit before it buys: both are placed on the trade as it is bought.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string SetOnceBought = "set once it buys";

    // What a monthly strategy's half sale comes to: its take-profit price, though the close that day decides it on may stand higher.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string HalfCounted = ", counted at that price and not at a higher close";

    // The price an account measures a trade's stop and take-profit from: the sector heavyweights from the close a stock was chosen
    // at, the evening before it buys, and every other account from the price it paid.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string MeasuredFrom(string? family) =>
        family == EquityBrief.Core.Families.HeavyweightRule.Name ? "the close it was chosen at" : "the price it paid";

    // A sale a close under a stop or a trailing stop decided, as a sentence says it after its price: at what it sold and the level
    // the close was under, its price where the reader holds it.
    public static string SoldUnder(bool atThatClose, string stop, decimal? level = null) =>
        (atThatClose ? "at the close of the day it closed under " : "at the next open after closing under ") + stop
        + (level is { } at ? " of $" + OrderChanges.Price(at) : string.Empty);

    // Which accounts sell at that close on a night, as a sentence names them before "sell at that close".
    public static string ThoseAtThatClose(DateOnly night) =>
        night < NextOpenSales.From ? "the sector heavyweights, quality and fundamentals" : "the sector heavyweights and quality";

    // How each account sells on a night, in one sentence for a page drawing both kinds.
    public static string EveryAccount(DateOnly night) =>
        "T" + ThoseAtThatClose(night)[1..] + " sell at that close, and every other account at the next open.";

    // How the trades of a night's list are sold, in place of telling the reader to place their exits as orders: a list of trades sold
    // at that close alone, one holding none, or one holding both.
    public static string ToTradeAsItDoes(bool atThatClose, bool others, DateOnly night) =>
        (atThatClose, others) switch
        {
            (true, false) => "This account sells at the close of the day that closes past the stop or the take-profit. To trade as it does, watch the price into the close and sell at the close; ",
            (true, true) => "Each account sells after a close past the stop or the take-profit. " + EveryAccount(night) + " To trade as they do, watch the close; ",
            _ => "This account sells at the next open after a close past the stop or the take-profit. To trade as it does, watch the close and sell at the next open; ",
        }
        + "a sell order placed at these prices would fill during the day and trade differently from the account.";
}
