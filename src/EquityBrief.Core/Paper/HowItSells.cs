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

// How an account sells once a close stands past a trade's stop or its take-profit, told whether the account is a book: a book
// sells at that close, and every other account at the next session's open. Every page, message and order line that states an
// exit reads its words here, so no two of them state it differently.
// see: One function states how an account sells and every page states an exit by it
public static class HowItSells
{
    // Whether a family's account is a book; a family never named is not one.
    public static bool IsBook(string? family) => family is not null && SetupNames.Books.Contains(family);

    // What opens an exit before its price, "at the next open after a close" below or at or above it.
    public static string Once(bool book) => book ? "at the close of a day that closes" : "at the next open after a close";

    public static string Once(string? family) => Once(IsBook(family));

    // The same opening a sentence.
    public static string AsOpening(bool book) => book ? "At the close of a day that closes" : "At the next open after a close";

    // When it sells once a day's close has decided it: as a check's row, an order line and a trade's state end.
    public static string Then(bool book) => book ? "sells at that close" : "sells at the next open";

    public static string Short(bool book) => book ? "at that close" : "at the next open";

    // A sale a close under a stop or a trailing stop decided, as a sentence says it after its price: at what it sold and the level
    // the close was under, its price where the reader holds it.
    public static string SoldUnder(bool book, string stop, decimal? level = null) =>
        (book ? "at the close of the day it closed under " : "at the next open after closing under ") + stop
        + (level is { } at ? " of $" + OrderChanges.Price(at) : string.Empty);

    // How each account sells, in one sentence for a page drawing both kinds.
    public const string EveryAccount = "The sector heavyweights, quality and fundamentals sell at that close, and every other account at the next open.";

    // How the trades of a list are sold, in place of telling the reader to place their exits as orders: a list of books' trades
    // alone, one holding none, or one holding both.
    public static string ToTradeAsItDoes(bool books, bool others) =>
        (books, others) switch
        {
            (true, false) => "This account sells at the close of the day that closes past the stop or the take-profit. To trade as it does, watch the price into the close and sell at the close; ",
            (true, true) => "Each account sells after a close past the stop or the take-profit. " + EveryAccount + " To trade as they do, watch the close; ",
            _ => "This account sells at the next open after a close past the stop or the take-profit. To trade as it does, watch the close and sell at the next open; ",
        }
        + "a sell order placed at these prices would fill during the day and trade differently from the account.";
}
