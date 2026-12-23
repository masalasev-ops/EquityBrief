using System.Globalization;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Judge;

// One pick measured on its own: its trade bought at a fixed size of a tenth of the example account, whatever its account's
// cash, its own exits walked; its shares, what it cost, its money at risk at its stop, its result in dollars after its round
// trip, and per $1 risked; the dollars none while it is open.
public sealed record PickOnItsOwn(long Shares, decimal Cost, decimal? Risk, decimal? Dollars, double? PerDollar)
{
    // Whether its dollars have a round trip taken off, which they have not where none was priced.
    public bool Charged { get; init; }
}

// Every AI stock picker account, each variant's and the trained partner's, walked from its first night as one record under
// the account's own cap of a tenth of the account in one stock, the cap every rule's account uses, and holding no stock
// twice, from the stored picks, plans, ranges and day bars, the picks never changed; the earlier walk, on the account
// settings' cap with a stock held twice allowed, kept to its last night and drawn on the account's page alone; and every
// pick measured on its own at a fixed tenth of the example account, which every comparison reads.
// see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
public static class PickerAccounts
{
    // The last night the walk as it stood before the correction is kept to.
    public static DateOnly BeforeThrough { get; } = new(2026, 11, 30);

    public const string BeforeHeading = "Before the cap correction (to 30 Nov)";

    public const string OnItsOwnHeading = "Measured on its own";

    public const string YourAccount = "Your account, with its cash";

    // What a pick its account had no cash for reads on its card, and in the order changes and Reached today's record.
    public const string NoCash = "Not bought in your account: no cash at the open. Measured on its own below.";

    public const string NoCashOrder = "Not bought in your account: no cash at the open";

    // What a pick of a stock its account already holds reads.
    public const string HeldAlreadyWords = "Not bought in your account: it holds this stock already. Measured on its own below.";

    public const string HeldAlreadyOrder = "Not bought in your account: it holds this stock already";

    // What an account's page says where the 24.57 correction of 2026-12-04 walked it again without a pick it had never ordered,
    // a second one of a stock it held when it was picked: the record's and its fixed 5's on the S&P 400 and the S&P 600, the one
    // index where neither changed being the S&P 500. The pick's own row stands in the store as the picker wrote it.
    // see: An account walked again without a pick it never bought says so on its page, and the change stays in the store
    public static string? CorrectedOn(string index, bool pickers) => (index, pickers) switch
    {
        ("MID", true) => CorrectedWords("BILL", "GXO"),
        ("SML", true) => CorrectedWords("VCEL", "AIN"),
        _ => null,
    };

    static string CorrectedWords(string counted, string instead) =>
        $"Corrected on 4 Dec 2026: a second pick of {counted}, which the account held already and never ordered, had been counted as bought; {instead} was bought in its place.";

    // The size a pick is measured at on its own: a tenth of the example account.
    public static decimal OnItsOwnSize => AccountSettings.Example.Size * PaperAccount.AccountCap;

    // The account's settings under the correction: its own size and risk, a tenth of it at most in one stock.
    public static AccountSettings Capped(AccountSettings settings) => settings with { PositionCap = PaperAccount.AccountCap };

    // The record: the account's trades walked from its first night under the capped settings, a stock held twice never, and from
    // the first night the rule binds only a stock it ordered, read with its picks no range bought.
    public static PaperWalk Walk(AccountSettings settings, IReadOnlyList<PaperTrade> trades, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, IReadOnlyList<PaperOrder>? unbought = null) =>
        PaperAccount.Walk(Capped(settings), trades, sessions, close, oneHoldingFrom: DateOnly.MinValue, unbought: unbought);

    // A pick's order where no trade came of it, to the session that decided it or its last while it waits; none where it was
    // bought.
    public static PaperOrder? Unbought(string ticker, DateOnly night, JudgePlaced placed, DateOnly? buysFrom = null) =>
        placed.Trade is not null ? null : new PaperOrder(ticker, night, placed.DecidedOn ?? LastDay(night, JudgeAccounts.WidthsOn(night) is not null, buysFrom));

    // The last session a pick's order waits: a ranged one's order sessions, and the next open's alone for one with no range,
    // counted from the first open after its run stored it where that is given.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    public static DateOnly LastDay(DateOnly night, bool ranged, DateOnly? buysFrom = null) =>
        Paper.PlanOrderWords.LastDay(buysFrom is { } from && from.AddDays(-1) > night ? from.AddDays(-1) : night, ranged ? Loop.BuyRanges.OrderSessions : 1);

    // The walk as it stood before the correction, to the night of 30 Nov: the settings' own cap, a stock held twice allowed.
    public static PaperWalk Before(AccountSettings settings, IReadOnlyList<PaperTrade> trades, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close) =>
        PaperAccount.Walk(settings, [.. trades.Where(trade => trade.Bought <= BeforeThrough)], [.. sessions.Where(session => session <= BeforeThrough)], close);

    // The mean result per $1 risked over every closed pick of a walk, each measured on its own, a pick its account had no cash
    // for or already held among them; none where none closed.
    public static double? PerPickMean(PaperWalk walk) =>
        walk.Trades.Select(one => one.Trade.Sale is null ? null : JudgeAccounts.ResultOf(one.Trade)).OfType<double>().ToArray() is { Length: > 0 } results ? results.Average() : null;

    // A pick's trade measured on its own at a tenth of the example account: the shares that tenth buys at its price, rounded
    // down; its cost; its risk at its stop; and once sold its result in dollars after its round trip and per $1 risked.
    public static PickOnItsOwn? OnItsOwn(PaperTrade trade)
    {
        if (trade.Buy <= 0m)
        {
            return null;
        }

        var shares = (long)Math.Floor(OnItsOwnSize / trade.Buy);
        var cost = shares * trade.Buy;
        var risk = trade.Stop is { } stop ? Paper.DrawnPrices.Risk(shares, trade.Buy, stop) : null;

        return new PickOnItsOwn(shares, cost, risk, PartSales.Made(trade, shares), trade.Sale is null ? null : JudgeAccounts.ResultOf(trade)) { Charged = trade.RoundTrip is not null };
    }

    // The words of a pick's own measure: its shares and cost; its risk, which is at the stop it was bought with and says so while it
    // is open, since its account's line beside it reads the stop it stands at now; and its result once sold.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    public static string OnItsOwnWords(PickOnItsOwn own) =>
        string.Create(CultureInfo.InvariantCulture, $"{own.Shares:#,0} shares, ${own.Cost:#,0}")
        + (own.Risk is { } risk ? string.Create(CultureInfo.InvariantCulture, $", risking ${risk:#,0}{(own.Dollars is null ? " when bought" : string.Empty)}") : string.Empty)
        + (own.Dollars is { } made ? "; " + MadeWords(made, own.PerDollar, own.Charged) : string.Empty);

    // What a sold pick made in dollars, saying whether its trading costs are taken off, and its result per $1 risked beside it.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    public static string MadeWords(decimal made, double? result, bool charged) =>
        SignedFigure.Of(made, SignedFigure.Money) + (charged ? " after" : " before") + " trading costs" + PerRisked(result, charged);

    // A sold pick's result per $1 risked beside its money: worked from its prices alone on every page, so beside money its trading
    // costs are taken off it says it is before them.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public static string PerRisked(double? result, bool charged) =>
        result is { } per ? string.Create(CultureInfo.InvariantCulture, $",{(charged ? " and" : string.Empty)} {per:+0.00;-0.00;0.00} per $1 risked{(charged ? " before them" : string.Empty)}") : string.Empty;
}
