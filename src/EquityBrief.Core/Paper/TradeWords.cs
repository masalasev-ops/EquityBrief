using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// What a trade's card says of it, in the order it happened: when it was bought and at what price, when it was sold, at what price
// and why, what it made, and how long it was held. The stock's page, the accounts' trades and the picker's trades read these words
// off the trade's one record, so the same trade never reads one way on one page and another way on the next.
// see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
public static class TradeWords
{
    const string BoughtOpening = "Bought ";

    const string SoldOpening = "Sold ";

    // Its buy after the word "Bought": the night's own words for an open trade, with its shares and any part it has sold, and the
    // day and the price alone for one sold since.
    public static string? Bought(OrderStatus state) =>
        state is not { BoughtOn: { } on, Paid: { } paid } ? null
        : state.Kind == OrderStatus.Bought && After(BoughtOpening, state.Words) is { } said ? said
        : "on " + Day(on) + " at $" + Dollars(paid);

    // Its sale after the word "Sold": the day, the price, its shares and what it sold on, in the night's own words.
    public static string? Sold(OrderStatus state) =>
        state is not { Kind: OrderStatus.Sold, On: { } on, SoldAt: { } at } ? null
        : After(SoldOpening, state.Words) ?? "on " + Day(on) + " at $" + Dollars(at) + (state.SoldOn is { } why ? ", " + why : string.Empty);

    // Why it sold, opening a cell of its own; none for a trade not sold and for a record keeping no reason.
    public static string? Why(OrderStatus? state) =>
        state is { Kind: OrderStatus.Sold, SoldOn: { Length: > 0 } why } ? char.ToUpperInvariant(why[0]) + why[1..] : null;

    // How far its price moved from its buy to its sale or to the last close, the parts it sold counted at their own prices.
    public static double? Moved(OrderStatus state, decimal? close) =>
        state.Paid is not { } paid || paid <= 0m ? null
        : state is { Kind: OrderStatus.Sold, SoldAt: { } sold } ? Statistic.FromRatio((sold / paid) - 1m)
        : state.Kind == OrderStatus.Bought && close is { } now ? Statistic.FromRatio((OrderStatuses.AtClose(state, now) / paid) - 1m)
        : null;

    // What a sale made after its trading costs, as its account's own words end on it; none where they state no money.
    public static string? Made(OrderStatus state) =>
        state is { Kind: OrderStatus.Sold, Money: { } money } && money.LastIndexOf(", ", StringComparison.Ordinal) is >= 0 and var at ? money[(at + 2)..] : null;

    // What it made for each dollar its own plan put at risk; none for a book's, whose rule's page and replay read it off its account.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public static double? PerDollar(OrderStatus state) =>
        state is { Kind: OrderStatus.Sold, Books: false } ? PaperAccount.PerDollar(state.Paid, state.Stop, state.SoldAt) : null;

    // What an open trade stands to have made at the last close, before any trading cost.
    public static decimal? SoFar(OrderStatus state, decimal? close) =>
        state is { Kind: OrderStatus.Bought, Paid: { } paid, Shares: { } shares } && close is { } now ? shares * (OrderStatuses.AtClose(state, now) - paid) : null;

    // The trading days it was held, the day it was bought the first: to its sale, or to the night for one still open.
    public static int? Days(OrderStatus state, DateOnly night) =>
        state.BoughtOn is not { } bought ? null
        : state is { Kind: OrderStatus.Sold, On: { } sold } ? PaperAccount.HeldDays(bought, sold)
        : state.Kind == OrderStatus.Bought ? PaperAccount.HeldDays(bought, night)
        : null;

    public static string? Held(OrderStatus? state, DateOnly night, int? limit = null) =>
        state is null || Days(state, night) is not { } days ? null
        : limit is { } most && state.Kind == OrderStatus.Bought ? $"{Count(days)} of {Count(most)} trading days"
        : Count(days) + (days == 1 ? " trading day" : " trading days");

    static string? After(string opening, string words) => words.StartsWith(opening, StringComparison.Ordinal) ? words[opening.Length..] : null;

    static string Count(int days) => days.ToString("#,0", CultureInfo.InvariantCulture);

    static string Dollars(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}
