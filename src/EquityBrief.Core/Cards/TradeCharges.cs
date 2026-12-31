using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// What a finished swing trade was charged to be bought and sold. Its own table stores its round trip in multiples of the risk that
// row put up, its price less its own stop, so the multiple comes to dollars over that distance alone. The stop its plan placed
// stands nearer or further, and until the first night below every account read the multiple over that one. What a trade was charged
// then stays beside its right round trip, so a buy decided on the cash that left keeps its shares.
// see: A finished trade is charged its stored round trip over its own rule's risk and no share already bought changes
public static class TradeCharges
{
    // The first night whose accounts charge it so. A buy after it is decided on the cash the right round trips leave.
    public static DateOnly FirstNight { get; } = new(2026, 12, 31);

    public static bool PayFor(DateOnly bought) => bought > FirstNight;

    // What a trade was charged before that night where its round trip was known by then and came to other money; none otherwise.
    public static decimal? Before(decimal? charged, decimal? right, DateOnly? closed) =>
        closed < FirstNight && charged is { } was && right is { } now && was != now ? was : null;

    // What a number of a trade's shares were charged past their half of its round trip as they were bought, or as they were sold,
    // less than nothing where they were charged too little.
    public static decimal Over(PaperTrade trade, long shares) =>
        trade is { ChargedBefore: { } was, RoundTrip: { } now } ? shares * (was - now) / 2m : 0m;

    // How far a stored round trip of a row's risk was over the right one in dollars a share, by the stop the account sold by; none
    // where the row put up no risk, where that stop stood at the row's price or over it, and where the two stops are one.
    public static decimal OverAShare(double? risks, decimal entry, decimal? own, decimal? placed) =>
        risks is { } multiple && own is { } stop && placed is { } sells && entry > stop && entry > sells ? Statistic.ToPrice(multiple) * (stop - sells) : 0m;
}
