using System.Text;

namespace EquityBrief.Web.Marks;

// One line of a pick's card as the night stored it: its place, its name, its verdict, being a tick, a note or a
// warning, and its reason in words.
public sealed record CardLineView(int Number, string Name, string Verdict, string Words);

// A plan's size on its strategy's own account, as the card's one function worked it: the shares, the dollars at risk, the
// position's value and its share of the account, the round trip in dollars, whether the account's limit on one stock sized
// it, whether the whole position is at risk for a holding with no stop, and whether the account started with the example's money.
public sealed record CardMoneyView(long Shares, decimal AtRisk, decimal Value, decimal ShareOfAccount, decimal? RoundTrip, bool Capped, bool WholeAtRisk, decimal RiskPercent, decimal? ToTarget = null, bool Example = false)
{
    // The price it is sized at, the most it pays where it buys in a range.
    public decimal? At { get; init; }

    public bool AtMost { get; init; }

    // The key of the order its account placed, whose own shares these are; none where the account placed none, and the shares are the
    // ones it would buy.
    // see: Every page gives an order the shares its strategy's own account buys
    public string? Order { get; init; }
}

// A trade the operator took from the card: when, at what fill and for which session, whether the fill is still the
// plan's buy, and its exit where one is recorded; removable only before a night has followed it.
public sealed record CardTakenView(string TakenAt, decimal Fill, DateOnly FillDate, bool Provisional, decimal? ExitPrice, DateOnly? ExitDate, bool Followed, DateOnly? EndedOn = null, string? EndReason = null, decimal? EndPrice = null)
{
    public bool Ended => ExitPrice is not null || EndedOn is not null;

    // How many shares were bought, none where the trade was recorded without them.
    public decimal? Shares { get; init; }
}

// What could hit the trade as the night stored it: the hold's last session, the stock's reactions, the next ex-dividend
// date inside the hold and the market events inside it, with each kind whose table ends before the hold does.
public sealed record CardHitsView(
    DateOnly Through,
    int Reactions,
    double? MedianTypical,
    double? MedianRisks,
    int PastTheStop,
    DateOnly? DividendDate,
    bool DividendDeclared,
    decimal? DividendAmount,
    double? DividendRisks,
    double? DividendPercent,
    IReadOnlyList<(DateOnly Date, string Name)> Events,
    IReadOnlyList<string> PastTheTable,
    bool DividendUnread = false)
{
    // An ex-dividend date its night stored that has passed by the night drawn, whose dividend is no longer ahead.
    public DateOnly? DividendPassed { get; init; }
}

// The operator's own record of the card's family on its index, as the night's follower wrote it.
public sealed record CardOperatorRecordView(string Unit, int Won, int Lost, int Ended, int Open, double? Average, int Minimum, bool Trailing, CardSameNightsView? SameNights = null);

// The rule's own picks listed on the nights the operator took one, each bought at the next session's open: how many nights,
// how many picks, won, lost and ended, and the average once enough have ended.
public sealed record CardSameNightsView(int Nights, int Listed, int Won, int Lost, int Ended, double? Average);

// The learned score's part of a pick's card as the night stored it: the pick's rank among the setups the score learned on
// on the card's index, none until the score passed the tester there, and the setups like the pick under its rule.
public sealed record CardScoreView(int? Rank, EquityBrief.Core.Cards.CardSimilar Similar);

// A pick's card on a night: the index, the night, the family that listed it and the stock, the rule the card names, the
// plan's prices, the checklist's lines and the rule's record as its own page draws it, none where no test of it is stored; and,
// where the page draws them, the plan in the operator's money or that the account is not set, the rule's management of the trade,
// the trades taken from it and whether its presses are drawn, which an export never does; for a family a learned score
// reaches, the score's part; the words of a change an approval set on the rule, whose record is not worked yet; the plan's time
// limit and its rising stop's distance, as the night stored them; and from 22.18 its rule's winning trades, which a plan selling
// on a rising stop draws.
// see: A card draws its rule's record through the one piece its rule's page reads
public sealed partial record DecisionCardView(
    string Index,
    DateOnly Night,
    string Family,
    string Ticker,
    string Rule,
    decimal? Entry,
    decimal? Stop,
    decimal? Target,
    IReadOnlyList<CardLineView> Lines,
    SetupLongRecord? LongRecord,
    IReadOnlyList<string>? Management = null,
    CardMoneyView? Money = null,
    IReadOnlyList<CardTakenView>? Taken = null,
    bool Pressable = false,
    CardHitsView? Hits = null,
    CardOperatorRecordView? OperatorRecord = null,
    CardScoreView? Score = null,
    string? Approved = null,
    BehindItView? Behind = null,
    int? Cap = null,
    decimal? Trail = null,
    string? Fill = null,
    CardOpenFloorView? OpenFloor = null,
    EquityBrief.Core.Cards.PaperWinners? Winners = null)
{
    // The id the card's row and the control opening it share.
    // The entry check's reading of the stock on the night, which the card's line of flags reads and nothing the card decides.
    public EquityBrief.Core.EntryCheck.EntryReading? EntryCheck { get; init; }

    // The arithmetic the plan's own numbers raise, as information beside it.
    public IReadOnlyList<string>? PlanFlags { get; init; }

    // What the reviewer stored for the pick, the past cases like it that closed before its night, and its own result
    // once it closed.
    public PickReviewView? Reviewed { get; init; }

    // How the card's plan tends to end, as the plan odds step wrote it.
    public PlanOddsView? Odds { get; init; }

    // How a monthly setup's rule sells it beside its stop and its take-profit; none for a setup with a time limit, and for a
    // sector heavyweights card handed no register.
    public EquityBrief.Core.Paper.BookSales? Sales { get; init; }

    // The most sessions the Fundamentals rule live on the card's index holds a trade, which its plan's last exit draws; none for
    // every other setup.
    public int? TimeLimit { get; init; }

    // From the 22.16 correction of 2026-11-09 the zone its traded plan buys at, none before 23.10.
    public ZoneBuy? Zone { get; init; }

    // From the operator's order of 2026-11-14 the price it takes profit at and where it came from, and for a setup with no
    // stop of its own the stop the order added, in typical daily moves under the buy.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    public TakeProfitView? TakeProfit { get; init; }

    // From the operator's order of 2026-11-14 the trade holding a stock its setup's rules met again tonight, which the card is
    // drawn under; none for any other card.
    // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
    public HeldAgainView? HeldAgain { get; init; }

    // Why no order is placed for it, where its stop sits too close under its buy price; none where its order is placed.
    // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
    public string? NotPlaced { get; init; }

    public string Id => $"card-{Index}-{Family}-{Ticker}".ToLowerInvariant().Replace('.', '-').Replace(' ', '-');
}

// From the operator's order of 2026-11-14 the trade holding a stock its setup's rules met again: the setup that bought it, the
// night its list made it and the index, and where the page holds them its fill, its stop, the price it takes profit at and the
// last close; the card's label and its line in the operator's words.
public sealed record HeldAgainView(string Family, DateOnly? Night, string Index)
{
    // "Already held" names a bought trade alone, on the operator's correction of 2026-11-23.
    public const string Label = "Already held, not bought again";

    public const string WaitingLabel = "Its order still waits, not placed again";

    public const string Group = "Met the rules again, already held";

    // The group as the note beneath a setup's picks names it, in the operator's words of 2026-11-14.
    public const string NoteGroup = "Met the rules again";

    // The mark a waiting order's chip and card carry where its stock met the rules again.
    public const string AgainMark = "Met the rules again";

    public decimal? Fill { get; init; }

    public DateOnly? BoughtOn { get; init; }

    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    public decimal? LastClose { get; init; }

    // The price tonight's rules would have placed an order at where one of an earlier night still waits, whose own plan the card
    // draws; none where they would have bought at the next open.
    public decimal? TonightAt { get; init; }

    // Why the account's order of that night bought nothing where the fill step ended it, as a revision's replacement
    // cancelling it: such an order waits for nothing, and the stock is held back by its setup's own list alone.
    // see: An order a fill step ended unfilled is drawn as ended on every page and never as waiting
    public string? Ended { get; init; }

    // Bought where the store holds its fill; an order not yet filled otherwise, which no page calls bought or held.
    public bool Bought => Fill is not null;

    // An order still waiting: not bought and not ended by its fill step.
    public bool Waiting => !Bought && Ended is null && !Alone;

    // Ordered by its own rule on a night the page's list left it out, for a trade of older settings, for an order of this rule's own
    // since over, or because another setup listed it that night: one of the rule's ideas, no holder named.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    // see: The S&P 500's Bounce orders a stock whatever another strategy's trade or an older setting's holds, and its three price accounts buy every order their rule places
    public bool Alone { get; init; }

    // Whether Plans holds a plan for it: its setup's own order of tonight, the trade bought or the order still waiting. An order
    // that ended left none.
    public bool OnPlans => Ordered || Bought || Waiting;

    public const string EndedLabel = "Held back by its setup's list; its order was ended";

    public string Labelled => Ordered ? AlsoWords ?? OrderedAloneLabel : Bought ? Label : Ended is not null ? EndedLabel : WaitingLabel;

    // From the operator's ruling of 2026-12-05 a stock another setup holds, which this setup's own rule ordered, is one of its
    // ideas, and names the other setup by what its account did: "Also held by Strong earnings" where it bought the stock, "Also
    // ordered by Strong earnings, not bought yet" where its order still waits, and nothing where that order bought nothing.
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    public string? AlsoWords => !Ordered ? null
        : Bought ? "Also held by " + MarkRenderer.FamilyName(Family)
        : Waiting ? "Also ordered by " + MarkRenderer.FamilyName(Family) +", not bought yet"
        : null;

    public const string OrderedAloneLabel = "Ordered by its own rule";

    static string Setup(string family) => MarkRenderer.SetupOf(family);

    static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    static string Day(DateOnly? day) => day?.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture) ?? "an earlier night";

    // "ROP met the earnings drift rules again tonight. Earnings drift bought it on 27 Oct and that trade is still open, so paper
    // trading will not buy it again until it ends." and for an order not yet filled "AVY met the pullback rules again tonight.
    // Pullback placed its order on 19 Nov and it has not been filled, so paper trading places no second one."
    // A card of an earlier night, which a later night's page draws for its order, says each thing as it stood on the night given.
    public string Line(string ticker, string matched, DateOnly? night = null)
    {
        var (when, then) = night is { } on ? ("on the night of " + Day(on), true) : ("tonight", false);
        var open = "bought it on " + Day(BoughtOn ?? Night) + " and that trade " + (then ? "was" : "is") + " still open";
        var unfilled = "placed its order on " + Day(Night) + " and it " + (then ? "had" : "has") + " not been filled";

        return Alone
            ? FormattableString.Invariant($"{ticker} met the {Setup(matched)} rules {when} and its order was placed") + (OrderedWords is { } alone ? $": it {alone}." : ".")
        : Ordered && matched != Family
            ? FormattableString.Invariant($"{ticker} met the {Setup(matched)} rules {when}. {Capital(Setup(Family))} {(Bought ? open : Ended is { } endedWhy ? "listed it on " + Day(Night) + " and its order bought nothing: " + endedWhy : unfilled)}; the {Setup(matched)}'s own account {(then ? "held" : "holds")} no trade in it, so its rule placed its order {(then ? "that night" : when)}") + (OrderedWords is { } at ? $": it {at}." : ".")
        : Bought
            ? FormattableString.Invariant($"{ticker} met the {Setup(matched)} rules again {when}. {Capital(Setup(Family))} {open}, so paper trading {(then ? "would not buy it again until it ended" : "will not buy it again until it ends")}.")
            : Ended is { } why
            ? FormattableString.Invariant($"{ticker} met the {Setup(matched)} rules again {when}. {Capital(Setup(Family))} listed it on {Day(Night)} and its list still {(then ? "held" : "holds")} it, so the night held it back; its account's order of that night bought nothing: {why}. No order {(then ? "waited" : "waits")} for it.")
            : FormattableString.Invariant($"{ticker} met the {Setup(matched)} rules again {when}. {Capital(Setup(Family))} {unfilled}, so paper trading {(then ? "placed" : "places")} no second one.");
    }

    // From the operator's correction of 2026-11-24 a stock another setup holds, which this setup's live rule ordered anyway on
    // the night, its own account holding none: the order and the price it buys at, none for one buying at the next open.
    // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
    public bool Ordered { get; init; }

    public decimal? OrderedAt { get; init; }

    // Whether that order buys in a range, its price the most it pays, and what it says of its buy; none for one with no price.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public bool OrderedInRange { get; init; }

    public string? OrderedWords => OrderedAt is not { } price ? null
        : OrderedInRange ? FormattableString.Invariant($"buys at up to ${price:N2}, at the next open or within {EquityBrief.Core.Loop.BuyRanges.OrderSessions} days")
        : FormattableString.Invariant($"buys if it falls to ${price:N2}");

    // Whether it is bought only on a dip.
    public bool OrderedOnADip => OrderedAt is not null && !OrderedInRange;

    // On a waiting order's card: "Met the pullback rules again on the night of 20 Nov. Its order of 19 Nov at $178.10 stands;
    // tonight's rules would have placed it at $176.02."
    public static string WaitingLine(string matched, DateOnly night, DateOnly listed, decimal? price, decimal? tonight)
    {
        static string Dollars(decimal value) => "$" + value.ToString("#,##0.00", System.Globalization.CultureInfo.InvariantCulture);

        return FormattableString.Invariant($"Met the {Setup(matched)} rules again on the night of {Day(night)}. Its order of {Day(listed)}")
            + (price is { } at ? " at " + Dollars(at) : string.Empty)
            + (tonight is { } placed ? " stands; tonight's rules would have placed it at " + Dollars(placed) + "." : " stands.");
    }

    public static HeldAgainView? Of(string? stored)
    {
        if (stored is null)
        {
            return null;
        }

        using var document = System.Text.Json.JsonDocument.Parse(stored);
        var root = document.RootElement;

        return new HeldAgainView(
            root.GetProperty("family").GetString() ?? string.Empty,
            root.TryGetProperty("night", out var night) && night.GetString() is { } day ? DateOnly.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null,
            root.TryGetProperty("index", out var index) ? index.GetString() ?? string.Empty : string.Empty)
        {
            Ordered = root.TryGetProperty(OrderedKey, out _),
            OrderedAt = root.TryGetProperty(OrderedKey, out var ordered) && ordered.GetString() is { Length: > 0 } price ? decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) : null,
            OrderedInRange = root.TryGetProperty(InRangeKey, out _),
            Alone = root.TryGetProperty(AloneKey, out _),
        };
    }

    // The key the read adds to a card whose own rule ordered it while an older setting's trade held it.
    public const string AloneKey = "alone";

    // The key the read adds to a held card's trade where its own setup's live rule ordered it anyway, its value the price.
    public const string OrderedKey = "ordered";

    // The key it adds beside that price where the order buys in a range.
    public const string InRangeKey = "inRange";
}

// From the operator's order of 2026-11-14 a pick's take-profit price as a card draws it: the price, where it came from, the
// month the stock turned down at it where it did, the multiple of the risk and the buy and stop it was worked from where it
// came from the risk, and for a setup with no stop of its own the typical daily moves the stop added stands under the buy.
// see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
public sealed record TakeProfitView(decimal Price, EquityBrief.Core.Loop.TakeProfitSource Source, DateOnly? TurnedDownOn = null, double? Multiple = null, decimal? Buy = null, decimal? Stop = null, double? AddedStopMoves = null)
{
    public const string Label = "Take profit at";

    // On the operator's rulings of 2026-11-14 a take-profit on half, and the line saying how the other half sells.
    public const string HalfLabel = "Take profit on half at";

    public const string OtherHalfLabel = "Sell the other half";

    public const string AddedStopLabel = "Sell if it closes below";

    // On the operator's ruling of 2026-11-15 on the shapes whether half sells at the price, and how a whole sale's price is
    // placed: today's nearest price above the buy it turned down at, the multiple of the risk alone, or the first price it turned
    // down at that far above the buy or more.
    public bool Half { get; init; }

    public EquityBrief.Core.Loop.TakeProfitPlacing Placing { get; init; }

    // How the other half of a take-profit on half sells, in the operator's words: after its trading days, when its filings
    // weaken, or if it leaves the book at the monthly reshuffle; none for a whole sale.
    public string? OtherHalf { get; init; }

    public string LabelText => Half ? HalfLabel : Label;

    // The price its stop and its risk are measured from, in the words its lines say it in: the buy, or for the sector heavyweights
    // the close the stock was chosen at, which Buy then holds.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string TheBuy = "the buy";

    public string Measured { get; init; } = TheBuy;

    public static string MeasuredOf(string? family) =>
        family == EquityBrief.Core.Families.HeavyweightRule.Name ? EquityBrief.Core.Paper.HowItSells.MeasuredFrom(family) : TheBuy;

    string TimesTheRisk(double times) => FormattableString.Invariant($"{times:0.##} times the risk") + (Measured == TheBuy ? string.Empty : " from " + Measured);

    // On the operator's ruling of 2026-11-14, clause 5, the rules restart a take-profit was added at to a trade or an order placed
    // before it; none for one placed with it.
    public DateOnly? AddedOn { get; init; }

    // Where it takes profit in more than one step, each step lowest price first as the walk sells it, the price above being the
    // first; none where it sells whole at one price.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public string? Steps { get; init; }

    // The price half of it sells at where its steps say more than one, which Price is not where a staged level stands under it, and
    // the price the other half sells at where its plan names one.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public decimal? HalfAt { get; init; }

    public decimal? RestAt { get; init; }

    // Whether its stop moves up to what was paid once half of it sells.
    public bool MovesTheStop => Half || HalfAt is not null;

    // The line beneath the price: its steps where it takes profit in more than one, else where it came from, and where the
    // take-profit was added at the rules restart, that it was.
    public string? Line => Steps is { } steps
        ? char.ToUpperInvariant(steps[0]) + steps[1..] + "."
        : AddedOn is { } added
        ? FormattableString.Invariant($"{(From is { } said ? said + " " : string.Empty)}Take-profit added at the rules restart of {added.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}.")
        : From;

    // Where a held trade's price came from, in its plan's own words, none for a price said from its source.
    public string? Said { get; init; }

    // Where the price came from, in the operator's words; none for the setup's own sale.
    public string? From => Said is { Length: > 0 } said ? char.ToUpperInvariant(said[0]) + said[1..] + "." : Source switch
    {
        EquityBrief.Core.Loop.TakeProfitSource.TurnedDown when TurnedDownOn is { } on =>
            FormattableString.Invariant($"A price where it turned down before, in {on.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}."),
        EquityBrief.Core.Loop.TakeProfitSource.Risk when Multiple is { } times && Buy is { } buy && Stop is { } stop && buy > stop =>
            Half || Placing == EquityBrief.Core.Loop.TakeProfitPlacing.Risk
                ? $"{TimesTheRisk(times)}: {Usd(Price - buy)} up for {Usd(buy - stop)} down."
                : Placing == EquityBrief.Core.Loop.TakeProfitPlacing.Beyond
                    ? FormattableString.Invariant($"No earlier high {times:0.##} times the risk or more above {Measured}, so it aims for {times:0.##} times the risk: {Usd(Price - buy)} up for {Usd(buy - stop)} down.")
                    : FormattableString.Invariant($"No earlier high above {Measured}, so it aims for {times:0.##} times the risk: {Usd(Price - buy)} up for {Usd(buy - stop)} down."),
        _ => null,
    };

    // On the operator's review of PR 699 the other half of a plan that trails, in their words: on a close under its give-up price
    // as it stands once the first half sells at the take-profit, the take-profit less the trail's distance and never under the
    // buy, with the line saying the price rises; and, as the walk sells it, the give-up price trails the whole from the fill
    // above the plan's own stop, never under the buy once the first half sells.
    // see: A trailing other half says its give-up price never stands under the buy once the first half sells
    public const string TrailingHalfLine = "A give-up price that rises behind its highest close. Once the first half sells it never stands under the buy.";

    public static string TrailingHalf(decimal takeProfit, decimal buy, decimal distance) => "on a close under " + Usd(Math.Max(buy, takeProfit - distance));

    public bool OtherHalfTrails { get; init; }

    // The line beneath how the other half sells.
    public string? OtherHalfLine => !Half ? null
        : OtherHalfTrails ? TrailingHalfLine
        : Buy is { } held ? $"Its stop moves up to {Measured}, {Usd(held)}, once the first half sells." : null;

    // The other half's words for a book, by its family, on the operator's ruling of 2026-11-14 on the books.
    public static string BookOtherHalf(string family) =>
        family == EquityBrief.Core.Families.ImprovingRule.Name ? "when its filings weaken" : "if it leaves the book at the monthly reshuffle";

    // The line beneath a stop the order added for a setup with none of its own.
    public string? AddedStopLine => AddedStopMoves is { } moves ? FormattableString.Invariant($"{moves:0.##} typical daily moves under {Measured}.") : null;

    static string Usd(decimal amount) => "$" + amount.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
}

// The S&P 500's live drift rule replayed beside the same rule skipping a fill whose reward to risk at the open is under the
// floor, registered as no rule: the floor, the sessions replayed, the session followed forward from, each walk's trades,
// share won and average result in multiples of the risk, the trades listed after the session followed forward from and
// their average, and how many listings the variant skipped.
public sealed record CardOpenFloorView(
    double Floor,
    DateOnly From,
    DateOnly Through,
    DateOnly ForwardFrom,
    string Variant,
    int Trades,
    double? Won,
    double? Average,
    int ForwardTrades,
    double? ForwardAverage,
    int LiveTrades,
    double? LiveWon,
    double? LiveAverage,
    int LiveForwardTrades,
    double? LiveForwardAverage,
    int Skipped);

// The trade a family holds a stock on where the page's night lists it under none: the card the trade's own night stored,
// with its fill, and the trade as the nights since walked it to the page's night.
public sealed record HeldTradeView(DecisionCardView Card, PickCell Pick)
{
    // Whether its stop and take-profit are its account's own, read from the trade the account holds.
    public bool AccountExits { get; init; }

    // What its account has sold of it while it holds the rest, and what stands in its target's place where no price is left to
    // take profit at; none of either for one held whole.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public string? SoldSoFar { get; init; }

    public string? NoPriceLeft { get; init; }

    // The key of the trade its account holds, which the sweep holds the box's exits to; none where no account holds it.
    public string? ExitsKey { get; init; }

    // Every other trade the same account holds in the stock, newest first.
    public IReadOnlyList<EquityBrief.Core.Paper.OrderStatus> AlsoHeld { get; init; } = [];

    // The take-profits and stops the day's checks saw for the account's trades in the stock, until the night records the day.
    public IReadOnlyList<EquityBrief.Web.App.ReachedRowView> Today { get; init; } = [];

    public string? TodayOf(DateOnly listed) => Today.FirstOrDefault(row => row.Listed == listed)?.TradeWords;

    // What a sell order at a broker would have done on the newest stored session whose high reached the trade's take-profit
    // while its account held on; none where no session did.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    public string? Broker { get; init; }

    // The last day its own limit gives it, counted from the day it was bought.
    public DateOnly? LastDay =>
        Card.Cap is { } cap && (Card.Trade?.BoughtOn ?? Pick.FilledOn) is { } bought ? EquityBrief.Core.Paper.ComingUp.LimitEnds(bought, cap) : Card.HoldEnds;

    // The reward against the risk at the fill: the target's distance above it over the stop's below, none where the fill is
    // not stored yet or stands outside the two.
    public decimal? RewardToRisk =>
        Pick.Buy is { } fill && Card.Stop is { } stop && Card.Target is { } target && fill > stop && target > fill ? (target - fill) / (fill - stop) : null;

    // The reward against the risk the plan was struck at, the close its night set it at: the target's distance above that
    // close over the stop's below, none for a plan with no target.
    // A plan that places its stop and take-profit from the price it paid was struck at no close, so it has none.
    // see: A held trade's card states the reward to risk its plan was struck at beside the one at its fill
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public decimal? PlannedRewardToRisk =>
        !Pick.UnderPlan && Card.Entry is { } close && Card.Stop is { } stop && Card.Target is { } target && close > stop && target > close ? (target - close) / (close - stop) : null;
}

// see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
// see: A rule's record is drawn under the rule's own heading, beside its reason or on a pick's card and never as the stock's own
// see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
// see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
public sealed partial class MarkRenderer
{
    // The sentences the setup's record is drawn under, which a reader of the card reads first.
    public const string RecordIsTheRules = "This is the setup's record over every stock it bought, not this stock's chance.";

    public const string RecordReadsHigh = "Its settings were chosen on these same years, so the figures are optimistic.";

    // What the card says beneath its plan: that its trade is sold by the setup's own exits alone, and where the stock's
    // entry and exit plan, worked separately from its support and resistance levels, stands: below it where a buy point's
    // fold draws it, on the stock's full page where the card is drawn without it, and nowhere for a stock of an index the
    // night works no such plan for.
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    public static string OnePlanSays(string setup, bool below = false, string? index = null) =>
        $"This is the {setup}'s own plan, and its trade is sold by these exits alone. " + (
            below ? "The entry and exit plan below it is another way in, worked separately from the stock's support and resistance levels, and is not traded."
            : index is { } other ? $"No entry and exit plan is worked for the {other}'s stocks; it is read for the S&P 500's alone."
            : "The entry and exit plan on the stock's full page is another way in, worked separately from its support and resistance levels, and is not traded.");

    // A plan's arithmetic flags as a list beneath it, said to change nothing; none drawn where none applies.
    // see: A plan's arithmetic is flagged beside it as information and changes nothing the plan does
    public const string FlagsLead = "Worth knowing from the plan's own numbers, which changes nothing it does:";

    public static string FlagsOf(IReadOnlyList<string>? flags) =>
        flags is { Count: > 0 } said
            ? $"<div class=\"plan-flags\" data-flags=\"{said.Count.ToString(Invariant)}\"><p>{Escaped(FlagsLead)}</p><ul>{string.Concat(said.Select(flag => $"<li>{Escaped(flag)}</li>"))}</ul></div>"
            : string.Empty;

    // The staged plan's flags, read for its first tranche: carried at the middle of its zone, its stop and the lowest exit
    // it trades at.
    public static IReadOnlyList<string> StagedFlags(IReadOnlyList<PlanRow> rows, IReadOnlyList<EquityBrief.Core.Cards.FlagBand> bands)
    {
        if (rows.Where(row => row.Kind == PlanKind.Tranche && row.Stop is not null).OrderByDescending(row => row.LowEdge).FirstOrDefault() is not { Stop: { } stop } first)
        {
            return [];
        }

        var exits = rows.Where(row => row.Kind == PlanKind.Exit && row.Traded).Select(row => row.LowEdge).ToArray();
        decimal? exit = exits.Length == 0 ? null : exits.Min();

        return EquityBrief.Core.Cards.PlanFlags.Of((first.LowEdge + first.HighEdge) / 2, stop, exit, bands, "the first exit");
    }

    // The bands a level summary draws, as the plan flags read them.
    public static IReadOnlyList<EquityBrief.Core.Cards.FlagBand> FlagBandsOf(IEnumerable<SummaryBand> bands) =>
        [.. bands.Select(band => EquityBrief.Core.Cards.FlagBand.Of(band.LowEdge, band.HighEdge, [.. band.Members.Select(member => (member.Kind, member.Date))]))];

    // The control on a pick's row that opens its card in place beneath the row.
    public static string CardToggle(DecisionCardView card) =>
        $" <button type=\"button\" class=\"card-toggle\" aria-expanded=\"false\" aria-controls=\"{Escaped(card.Id)}\" title=\"open this pick's plan and checks\">Open plan</button>";

    // The link on a row that opens its stock's plan on Tonight, where its full card is drawn, on the index the card was stored on.
    // see: A stock's full card is drawn only in its plan view on Tonight, and every other page shows it as one line that opens the plan
    public static string PlanLink(DecisionCardView card) =>
        Formatted($" <a class=\"card-toggle plan-open\" data-plan-line href=\"{Escaped(PlanHref(card.Ticker, (App.Universes.ByCode(card.Index) ?? App.Universes.Of(card.Index)).Word))}\">Open plan</a>");

    // A pick's card in the reader's words: a sentence saying which setup picked the stock, when, and at about what price;
    // a ticked sentence for each step it passed, from the steps and values the night stored; the setup's own plan, the
    // one its trade follows, with the reward against the risk where the pick's row states it; where a buy point's fold
    // hands it, the stock's entry and exit plan beneath it; the card's other checks, each advising and removing no pick;
    // what could go wrong before the trade ends; the setup's record under the setup's own heading and never the stock's;
    // the setups most like it; how the stock compares with its index's stocks tonight; the operator's own trades of the
    // setup; and, where the card opens beneath a row, the link to the stock's full page. The control recording a trade bought
    // stands straight beneath the plan it was bought on.
    public string DecisionCard(DecisionCardView card, FamilyPickCell? pick = null, bool linked = false, string? levels = null)
    {
        if (Copying)
        {
            return PlainCard(card, pick, linked);
        }

        var body = new StringBuilder();
        var setup = SetupOf(card.Family);

        body.Append(Invariant, $"<div class=\"decision-card\" data-index=\"{Escaped(card.Index)}\" data-family=\"{Escaped(card.Family)}\" data-ticker=\"{Escaped(card.Ticker)}\" data-night=\"{DayOf(card.Night)}\"{(card.Unplaced ? NoOrderMark : string.Empty)}>");
        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>{Escaped(CardSummary(card, setup))}</p>");
        body.Append(ChecksAndPlanApart(card));
        body.Append(ThePlan(card, setup, pick, levels is not null));
        body.Append(card.NotPlaced is { } notPlaced ? Formatted($"<p class=\"card-not-placed\" data-not-placed>{Escaped(notPlaced)}</p>") : string.Empty);
        // see: A trade is recorded beside the plan it was bought on
        body.Append(Taken(card));
        body.Append(EntryCheckLine(card.EntryCheck, card.Ticker));
        body.Append(SetupRecordBox(card.LongRecord));
        body.Append(card.Fill is { } fill ? Formatted($"<p class=\"card-fill\" data-fill>{Escaped(fill)}</p>") : string.Empty);
        body.Append(levels ?? string.Empty);
        body.Append(OtherChecks(card));
        body.Append(Hits(card));
        body.Append(RuleRecord(card));
        body.Append(ScorePart(card, setup));
        body.Append(card.Behind is { } behind ? Compares(behind) : string.Empty);
        body.Append(OperatorRecord(card));
        body.Append(linked ? Formatted($"<p class=\"card-full\"><a href=\"{ChartRoute}{Uri.EscapeDataString(card.Ticker)}\">The stock's full page</a></p>") : string.Empty);
        body.Append("</div>");

        return body.ToString();
    }

    // From 22.17 a pick's card on the read-only copy: its sentence and its three prices, the buy, the close that sells it at
    // a loss and the target or why it has none, with no tick, reading, floor or threshold; and beneath a row the link to the
    // stock's full page.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    string PlainCard(DecisionCardView card, FamilyPickCell? pick, bool linked)
    {
        var body = new StringBuilder();

        body.Append(Invariant, $"<div class=\"decision-card plain\" data-index=\"{Escaped(card.Index)}\" data-family=\"{Escaped(card.Family)}\" data-ticker=\"{Escaped(card.Ticker)}\" data-night=\"{DayOf(card.Night)}\"{(card.Unplaced ? NoOrderMark : string.Empty)}>");
        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>{Escaped(CardSummary(card, SetupOf(card.Family)))}</p>");
        body.Append(Invariant, $"<section class=\"card-plan\" data-entry=\"{StoredPrice(card.Entry)}\" data-stop=\"{StoredPrice(card.Stop)}\" data-target=\"{StoredPrice(card.Target)}\"><h5>The plan</h5><div class=\"plan-tiles\">");
        if (card.Unplaced || card.Zone is { NoBuy: true })
        {
            body.Append("</div>");
            body.Append(card.Unplaced ? NoOrderLine(card) : Formatted($"<p class=\"zone-wait\" data-no-buy=\"true\">{Escaped(NoBuyTonight)}</p>"));
            body.Append("</section>");
            body.Append(EntryCheckLine(card.EntryCheck, card.Ticker));
            body.Append(SetupRecordBox(card.LongRecord));
            body.Append(linked ? Formatted($"<p class=\"card-full\"><a href=\"{ChartRoute}{Uri.EscapeDataString(card.Ticker)}\">The stock's full page</a></p>") : string.Empty);

            return body.Append("</div>").ToString();
        }

        body.Append(card.Trade is { } held ? BoughtTile(held)
            : card.Zone is { } zone
            ? PlanTile("buy", zone.BuyLabel, zone.Ranged ? Figures.Dollars(zone.Price) : Price(zone.Price), zone.WithinWords)
            : card.Entry is { } ranged && BuysInItsRange(card)
            ? PlanTile("buy", "Buy", "In a range", InItsRange(ranged))
            : PlanTile("buy", "Last close", card.Entry is { } entry ? Price(entry) : "Not stored", BuysAtTheOpen));
        body.Append(card.Stop is { } stop && TrailOf(card, pick) is null ? PlanTile("stop", "Sell if it closes below", Price(stop), card.Trail is null || card.Sale is not null ? StaysUnlessChanged(card) : null, "loss") : StopTile(card, pick));

        // From the 23.10 correction of 2026-11-13 a plan buying at a price draws the sale it was registered with, as the app does.
        // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
        body.Append(card.Sale is { } sale ? SaleTiles(sale, card)
            : card.Target is { } target ? PlanTile("target", TakeProfitView.Label, Price(target), null, "gain")
            : TargetTile(card, pick));
        body.Append("</div>");
        body.Append(TrailLines(card, pick));
        body.Append(card.Zone is { NoBuy: false } boxed ? Formatted($"<p class=\"wo-box\" data-zone-box>{Escaped(ZoneBox(boxed, card.Night))}</p>") : string.Empty);
        body.Append(card.Zone is { } waits ? Formatted($"<p class=\"zone-wait\">{Escaped(waits.Ranged ? RangePaysLine(waits) : ZoneWaitLine(waits))}</p>") : string.Empty);
        body.Append(card.Sale is { HoldsToItsLimit: true } ? TimeLimitRecord(card.LongRecord) : string.Empty);
        body.Append("</section>");
        body.Append(EntryCheckLine(card.EntryCheck, card.Ticker));
        body.Append(SetupRecordBox(card.LongRecord));
        body.Append(linked ? Formatted($"<p class=\"card-full\"><a href=\"{ChartRoute}{Uri.EscapeDataString(card.Ticker)}\">The stock's full page</a></p>") : string.Empty);

        return body.Append("</div>").ToString();
    }

    // A setup's name as a sentence carries it: the earnings drift, the sector heavyweights.
    public static string SetupOf(string family) =>
        family == EquityBrief.Core.Families.HeavyweightRule.Name
            ? "sector heavyweights"
            : family == EquityBrief.Core.Families.QualityRule.Name ? EquityBrief.Core.Families.QualityRule.Label.ToLowerInvariant()
            : family == EquityBrief.Core.Families.ImprovingRule.Name ? EquityBrief.Core.Families.ImprovingRule.Label.ToLowerInvariant()
            : (EquityBrief.Core.Families.SetupFamilies.Named(family)?.Label ?? family).ToLowerInvariant();

    // A live book's buy from its first ranged night, read from the close it was chosen at in the stock's typical daily moves,
    // never at whatever price it opens.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    static string InItsRange(decimal close) =>
        Formatted($"in a range from its close of {Price(close)}: at the next open at up to {RangeMoves(EquityBrief.Core.Loop.BookRanges.Widths.Ceiling)} above it, or by an order waiting there {EquityBrief.Core.Loop.BuyRanges.OrderSessions} days") + (EquityBrief.Core.Loop.BookRanges.Widths.Floor is { } floor ? ", and never under " + RangeMoves(floor) + " below it" : string.Empty);

    static bool BuysInItsRange(DecisionCardView card) =>
        EquityBrief.Core.Loop.BookRanges.RangedFamily(card.PlanFamily, card.Waits?.Listed ?? card.Night);

    // How a new pick is bought, after the strategy that picked it: at up to its range's top, only where the price dips to the price
    // its plan waits for, inside a monthly strategy's range, or at the next open where nothing holds it to a price.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    static string HowItsTradeBuys(DecisionCardView card) =>
        card.Zone is { NoBuy: true } ? ", with no price to buy at from its levels tonight"
        : card.Zone is { Ranged: true } most ? Formatted($", bought at up to {Figures.Dollars(most.Price)} at the next open or within {most.Within} days, its last close {Price(most.LastClose)}")
        : card.Zone is { } dip ? Formatted($", bought only if the price dips to about {Figures.Dollars(dip.Price)} {dip.WithinWords}, its last close {Figures.Dollars(dip.LastClose)}")
        : card.Entry is { } ranged && BuysInItsRange(card) ? ", bought " + InItsRange(ranged)
        : card.Entry is { } price ? Formatted($", bought at the next open at whatever price it opens, its last close {Price(price)}")
        : string.Empty;

    static string RangeMoves(double widths) => widths == 0.5 ? "half a typical day" : Formatted($"{widths:0.##} typical days");

    // The buy of a card drawing a trade its account holds: what was paid and the day.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    static string BoughtTile(EquityBrief.Core.Paper.OrderStatus held) =>
        PlanTile("buy", "Bought at", held.Paid is { } paid ? Price(paid) : "Not stored", held.BoughtOn is { } on ? FormattableString.Invariant($"on {on:d MMM yyyy}") : null);

    // The mark of a card whose night placed no order on it and which has neither a trade nor an order behind it to draw, and its line
    // in its plan's place.
    // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
    public const string NoOrderMark = " data-no-order=\"true\"";

    static string NoOrderLine(DecisionCardView card) =>
        Formatted($"<p class=\"zone-wait\">{(card.Drawn > card.Night ? FormattableString.Invariant($"No order was placed for it on the night of {card.Night:d MMM}") : "No order was placed for it tonight")}, so no plan is drawn.</p>");

    // The card's opening sentence: the setup that picked the stock and the night, the buy at the next trading day's open at
    // about the plan's price, and what the setup buys, in a line.
    static string CardSummary(DecisionCardView card, string setup)
    {
        if (card is { Unplaced: true, HeldAgain: { } mark })
        {
            return mark.Line(card.Ticker, card.Family, card.Drawn > card.Night ? card.Night : null);
        }

        // A stock met the rules again opens on the trade or the order behind it and names no buy of its own, and one bought on an
        // earlier night on what it paid.
        // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
        // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
        if (card.Trade is { } held)
        {
            var paid = "bought it" + (held.BoughtOn is { } on ? FormattableString.Invariant($" on {on:d MMM yyyy}") : string.Empty) + (held.Paid is { } at ? " at " + Price(at) : string.Empty);

            return card.HeldAgain is null
                ? FormattableString.Invariant($"Picked by the {setup} on {card.Night:d MMM yyyy}, whose account {paid} and holds it.")
                : FormattableString.Invariant($"{card.Ticker} met the {setup} rules again on {card.Night:d MMM yyyy}. The {SetupOf(card.PlanFamily)} {paid} and still holds it, so nothing buys it again until that trade ends.");
        }

        if (card.Waits is { } waiting)
        {
            return FormattableString.Invariant($"{card.Ticker} met the {setup} rules again on {card.Night:d MMM yyyy}. The {SetupOf(card.PlanFamily)}'s order of {waiting.Listed:d MMM yyyy}") + (card.Zone is { NoBuy: false } stands ? (stands.Ranged ? ", to buy at up to " + Figures.Dollars(stands.Price) : ", to buy if the price dips to about " + Price(stands.Price)) + "," : string.Empty) + " still waits, so no second one was placed.";
        }

        // On the operator's answers of 2026-11-16 a pick whose plan waits for a price is bought only if the price dips to it, and
        // never at the next open.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        var bought = card.Zone is { NoBuy: false } zone
            ? zone.Ranged ? Formatted($" and bought at up to {Figures.Dollars(zone.Price)}, {zone.WithinWords}") : Formatted($", bought only if the price dips to about {Price(zone.Price)} {zone.WithinWords}")
            : card.Zone is { NoBuy: true }
            ? ", with no price to buy at from its levels tonight"
            : card.Entry is { } ranged && EquityBrief.Core.Loop.BookRanges.RangedFamily(card.Family, card.Night)
            ? " and bought " + InItsRange(ranged)
            : card.Entry is { } entry
            ? Formatted($" and bought at the next trading day's open, at whatever price it opens, its last close {Price(entry)}")
            : ", with no buy price stored for it";
        // One bought in a range waits for no pullback, so what its strategy looks for stands without how the others buy.
        var words = SetupWords.ContainsKey(card.Family) ? WordsOf(card.Family, card.Family, card.Index) : null;
        var buys = words is null ? string.Empty : " " + (card.Zone is { Ranged: true } ? words.Looks : words.Plain);

        return FormattableString.Invariant($"Picked by the {setup} on {card.Night:d MMM yyyy}{bought}.{buys}");
    }

    // A step's sentence on the card's first line, the step's name before it.
    sealed record PassedStep(string Step, string Reason);

    // The names an S&P 400 or 600 card's first line gives its steps beside those its setup's list holds, as its night's
    // settings state them.
    static readonly HashSet<string> IndexSteps = new(StringComparer.Ordinal)
    {
        "its rule",
        "its setting",
        "the business",
        "profit in the index's form",
        "its change approved on the Loop page",
    };

    // The steps a card's first line names, each with its sentence: the line's words after its colon split at each
    // semicolon, a piece opening on no step its setup's list or an index's settings name joined back to the step before
    // it, and each step's name before its first comma. A step the list holds opens on what a stock that passed it did,
    // and its stored values follow, said plainly; another is said plainly whole.
    static IReadOnlyList<(string Step, string Said)> PassedSteps(string family, string words)
    {
        var colon = words.IndexOf(": ", StringComparison.Ordinal);

        if (colon < 0)
        {
            return [(string.Empty, Capital(Said(words)))];
        }

        var steps = new List<PassedStep>();

        foreach (var piece in words[(colon + 2)..].TrimEnd('.').Split("; "))
        {
            var comma = piece.IndexOf(", ", StringComparison.Ordinal);
            var name = comma < 0 ? piece : piece[..comma];

            if (steps.Count > 0 && ReaderWords.Passed(family, name) is null && !IndexSteps.Contains(name))
            {
                steps[^1] = steps[^1] with { Reason = steps[^1].Reason + "; " + piece };

                continue;
            }

            steps.Add(new PassedStep(name, comma < 0 ? string.Empty : piece[(comma + 2)..]));
        }

        return
        [
            .. steps.Select(step => (step.Step, ReaderWords.Passed(family, step.Step) is { } passed
                ? Capital(passed) + (step.Reason.Length > 0 ? ": " + Said(step.Reason) : string.Empty) + "."
                : Capital(Said(step.Reason.Length > 0 ? step.Step + ", " + step.Reason : step.Step)) + ".")),
        ];
    }

    // Words the night stored, said as the reader reads them: its counts in words and its long figures as prices are, then
    // its phrasings in the reader's words.
    static string Said(string stored) => ReaderWords.Plain(StoredWords(stored)).Replace("the Loop page", "the " + CheckUpName, StringComparison.Ordinal);

    // From the operator's correction of 2026-11-24, item 8: where the plan a rule trades buys below tonight's close, the checks
    // the rule passed read its own stop and target from that close, and the card says so under its own label; the plan it
    // trades states its own reward against its own risk beneath its prices.
    // see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
    public const string RulesChecksHeading = "The rule's checks, at tonight's close";

    static string ChecksAndPlanApart(DecisionCardView card)
    {
        if (card.Zone is not { NoBuy: false } && card.Trade is null && !card.Unplaced)
        {
            return WhyItQualified(card);
        }

        // On a page of a later night the checks are said as those of the night they were read on.
        // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
        var onItsNight = card.Drawn == card.Night;
        var checks = WhyItQualified(card, onItsNight ? RulesChecksHeading : FormattableString.Invariant($"The rule's checks, at the close of {card.Night:d MMM}"));

        return checks.Length == 0
            ? checks
            : checks + Formatted($"<p class=\"card-why-basis\" data-checks-basis>These checks read the rule's own stop and its reward against the risk from {(onItsNight ? "tonight's close" : FormattableString.Invariant($"the close of {card.Night:d MMM}"))}{((card.Zone?.Close ?? card.Entry) is { } close ? " of " + Price(close) : string.Empty)}. {(card.Trade is { } held
                ? FormattableString.Invariant($"The trade below was bought{(held.BoughtOn is { } on ? FormattableString.Invariant($" on {on:d MMM}") : string.Empty)}{(held.Paid is { } paid ? " at " + Price(paid) : string.Empty)} and sells by its own stop and take-profit.")
                : card.Unplaced
                ? "No order was placed on them."
                : card.Zone is { Ranged: true } range
                ? $"The {(card.Waits is null ? "plan it trades" : "order that waits")}, below, buys at up to {Figures.Dollars(range.Price)}, and places its own stop and take-profit from the price it pays."
                : card.Waits is not null
                ? $"The order that waits, below, buys at {Price(card.Zone!.Price)}, and places its own stop and take-profit from that price."
                : $"The plan it trades, below, buys lower, at {Price(card.Zone!.Price)}, and places its own stop and take-profit from that price.")}</p>");
    }

    // The traded plan's reward against its own risk: from the price it buys at or bought at to its take-profit, over the same
    // price to its stop; none where a figure is missing, or for a trade whose stop has moved or part of which has sold.
    public static (decimal Reward, decimal Risk)? PlanRewardAndRisk(DecisionCardView card) =>
        (card.Zone is { NoBuy: false } || card is { Trade: not null, StopRaised: false, PartSold: false }) && card.Buys is { } buy && card.Stop is { } stop && (card.Target ?? card.Sale?.TakeProfit?.Price) is { } target && buy > stop && target > buy
            ? (target - buy, buy - stop)
            : null;

    static string PlanRewardLine(DecisionCardView card) =>
        PlanRewardAndRisk(card) is { } worked
            ? Formatted($"<p class=\"card-plan-rr\" data-plan-reward-to-risk=\"{(worked.Reward / worked.Risk).ToString("0.00", Invariant)}\">The plan it trades: {Price(worked.Reward)} up to its take-profit for {Price(worked.Risk)} down to its stop from its buy, a reward of {(worked.Reward / worked.Risk).ToString("0.00", Invariant)} times its risk.</p>")
            : string.Empty;

    // Why it qualified: a ticked sentence for each step the setup passed, read from the card's first line, under the heading
    // given.
    static string WhyItQualified(DecisionCardView card, string heading = "Why it qualified")
    {
        if (card.Lines.FirstOrDefault(line => line.Name == EquityBrief.Core.Cards.CardLines.TrendName) is not { } passed)
        {
            return string.Empty;
        }

        var body = new StringBuilder(Formatted($"<section class=\"card-why\" data-line=\"{passed.Number}\" data-verdict=\"{Escaped(passed.Verdict)}\"><h5>{Escaped(heading)}</h5><ul class=\"card-ticks\">"));

        foreach (var (step, said) in PassedSteps(card.Family, passed.Words))
        {
            body.Append(Invariant, $"<li class=\"card-tick\" data-step=\"{Escaped(step)}\">{CardMark(passed.Verdict)} <span class=\"card-words\">{CheckWords.Drawn(said)}</span></li>");
        }

        return body.Append("</ul></section>").ToString();
    }

    // What a trade holding part of itself says in place of a reward against its risk, its stop and take-profit no longer the ones
    // its plan was struck at.
    const string PartHasSold = "not stated, part of it has sold";

    // The two rows a held trade's reward to risk is drawn under: at the close where its stop and target were struck there, and from
    // the price it paid where its plan places them from that price.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string RewardAtTheClose = "Reward to risk planned at the close";

    public const string RewardFromThePricePaid = "Reward to risk from the price it paid";

    // The short card of the trade a family holds the stock on: the setup and the night it picked it, the fill, the stop, the
    // target, the last day its own limit gives it, where the trade stands and its reward against the risk at the fill.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    public string HeldCard(HeldTradeView held)
    {
        var card = held.Card;
        var pick = held.Pick;
        (string Key, string Value)[] rows =
        [
            ("Setup", FamilyName(card.Family) + FormattableString.Invariant($", picked on {pick.Night:d MMM yyyy}")),
            ("Fill", pick.Buy is { } fill ? Price(fill) + (pick.FilledOn is { } on ? pick.UnderPlan ? FormattableString.Invariant($", its plan's price traded on {on:d MMM yyyy}") : FormattableString.Invariant($", the open of {on:d MMM yyyy}") : string.Empty) : "it buys at the next open"),
            // see: One function states how an account sells and every page states an exit by it
            ("Stop", card.Stop is { } stop ? "sells " + EquityBrief.Core.Paper.HowItSells.Once(card.Family, pick.Night) + " below " + Price(stop) : "none"),
            ("Target", card.Target is { } target ? "sells " + EquityBrief.Core.Paper.HowItSells.Once(card.Family, pick.Night) + " at or above " + Price(target) : held.NoPriceLeft is { } sold ? sold : DipExit(card) is { } exit ? "none, it sells " + exit : "none, its stop trails the price"),
            ("Last day", card.Cap is { } cap ? Formatted($"after {cap} trading days") + (held.LastDay is { } last ? FormattableString.Invariant($", about {last:d MMM yyyy}") : string.Empty) : "its setup states no limit"),
            ("Status", PickStatus.Words(pick.Status, pick.Night) +(pick.Sessions is { } sessions ? Formatted($", {sessions} {(sessions == 1 ? "session" : "sessions")} held") : string.Empty) + (pick.Again is { } twice ? ". " + twice : string.Empty)),
            .. pick.UnderPlan ? Array.Empty<(string, string)>() : [(RewardAtTheClose, held.PlannedRewardToRisk is { } planned ? planned.ToString("0.00", Invariant) + (card.Entry is { } close ? ", struck at the close of " + Price(close) : string.Empty) : held.SoldSoFar is not null ? PartHasSold : "not stated, its plan names no target")],
            (pick.UnderPlan ? RewardFromThePricePaid : "Reward to risk at the fill", held.RewardToRisk is { } ratio ? ratio.ToString("0.00", Invariant) + (ratio < 1m ? pick.UnderPlan ? ", under 1: less reward than risk" : ", under 1: the open left less reward than risk" : string.Empty) : held.SoldSoFar is not null ? PartHasSold : "not stated, the fill not stored or outside the stop and the target"),
            .. held.SoldSoFar is { } part ? [("Sold so far", part)] : Array.Empty<(string, string)>(),
            .. held.TodayOf(pick.Night) is { } today ? [("Today", today)] : Array.Empty<(string, string)>(),
            .. held.Broker is { } broker ? [("At a broker", broker)] : Array.Empty<(string, string)>(),
            .. held.AlsoHeld.Select(other => ("Also held", AlsoHeldWords(other) + (held.TodayOf(other.Listed) is { } seen ? ". " + seen : string.Empty))),
        ];

        var drawn = new StringBuilder(Formatted($"<section class=\"held-card\" data-family=\"{Escaped(card.Family)}\" data-night=\"{DayOf(pick.Night)}\" data-status=\"{Escaped(pick.Status)}\" data-cap=\"{(card.Cap is { } limit ? limit.ToString(Invariant) : "none")}\" data-planned-reward=\"{(held.PlannedRewardToRisk is { } plannedAt ? Math.Round(plannedAt, 2).ToString(Invariant) : "none")}\" data-fill-reward=\"{(held.RewardToRisk is { } filledAt ? Math.Round(filledAt, 2).ToString(Invariant) : "none")}\"{(held.ExitsKey is { } exitsOf ? App.SinglePageApp.ExitMarks(exitsOf, card.Stop, card.Target) : string.Empty)}><h4>The trade it is held on</h4><dl class=\"held-lines\">"));

        foreach (var (key, value) in rows)
        {
            drawn.Append(Formatted($"<div><dt>{Escaped(key)}</dt><dd>{Escaped(value)}</dd></div>"));
        }

        return drawn.Append("</dl></section>").ToString();
    }

    // Another trade the same account holds in the stock: the day it bought, its price and the exits the account sells it by.
    static string AlsoHeldWords(EquityBrief.Core.Paper.OrderStatus other)
    {
        var exits = new List<string>();

        if (other.Stop is { } stop)
        {
            exits.Add("below " + Price(stop));
        }

        if (other.TakeProfit is { } target)
        {
            exits.Add("at or above " + Price(target));
        }

        return FormattableString.Invariant($"listed {other.Listed:d MMM yyyy}, bought {other.BoughtOn:d MMM yyyy}")
            + (other.Paid is { } paid ? " at " + Price(paid) : string.Empty)
            + (exits.Count > 0 ? "; sells " + EquityBrief.Core.Paper.HowItSells.Once(other.Family, other.Listed) + " " + string.Join(" or ", exits) : string.Empty);
    }

    // A pick's own exit as the plan region opens on it: the family's target, its stop as a close below it and its time
    // limit, whichever comes first, and that the levels' plan beneath is a buyer's without the pick; for a stock a family
    // holds a trade in, that trade's own exits in the same words.
    public string PicksOwnExit(DecisionCardView card, PickCell? held = null)
    {
        var strategy = FamilyName(card.PlanFamily);
        var sold = SoldBy(card);

        // A stock its rules met again with no trade or order behind it is sold by nothing, and one whose order waits is a trade only
        // once that order buys.
        if (card.Unplaced || card.Waits is not null)
        {
            var stands = card.Waits is { } waits
                ? FormattableString.Invariant($"The order {strategy} placed on {waits.Listed:d MMM yyyy} still waits to buy this stock, and its trade would be sold {sold}, whichever comes first. The plan beneath is another way in, worked from its support and resistance levels for a buyer without that order, and is not traded.")
                : $"This stock met the {strategy} rules again and no order was placed for it. The plan beneath is a way in worked from its support and resistance levels, and is not traded.";

            return Formatted($"<p class=\"picks-exit\" data-family=\"{Escaped(card.PlanFamily)}\">{Escaped(stands)}</p>");
        }

        return (held?.Night ?? card.Trade?.Listed) is { } picked
            ? FormattableString.Invariant($"<p class=\"picks-exit\" data-family=\"{Escaped(card.PlanFamily)}\" data-held=\"{DayOf(picked)}\">This stock is held on the trade {Escaped(strategy)} picked it for on {picked:d MMM yyyy}, sold {Escaped(sold)}, whichever comes first. The plan beneath is another way in, worked from its support and resistance levels for a buyer without that trade, and is not traded.</p>")
            : Formatted($"<p class=\"picks-exit\" data-family=\"{Escaped(card.PlanFamily)}\">This stock is a pick of {Escaped(strategy)}, and its trade is sold {Escaped(sold)}, whichever comes first. The plan beneath is another way in, worked from its support and resistance levels for a buyer without the pick, and is not traded.</p>");
    }

    // A trade's own exits in words: at the next open after a close at its target or below its stop, or at that close as its account
    // sells, and after its limit, as many as it has.
    // see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
    static string SoldBy(DecisionCardView card)
    {
        var exits = new List<string>();
        var once = EquityBrief.Core.Paper.HowItSells.Once(card.AtThatClose);

        foreach (var (share, price) in card.SellsAbove)
        {
            exits.Add(Formatted($"{once} at or above {Price(price)}{(share is null ? string.Empty : " for " + share + " of it")}"));
        }

        if (card.Stop is { } stop)
        {
            exits.Add(Formatted($"{once} below {Price(stop)}"));
        }

        if (DipExit(card) is { } exit)
        {
            exits.Add(exit);
        }

        if (card.Cap is { } cap)
        {
            exits.Add(Formatted($"after {cap} trading days"));
        }

        return exits.Count == 0 ? "by its own exits" : exits.Count == 1 ? exits[0] : string.Join(", ", exits.Take(exits.Count - 1)) + " or " + exits[^1];
    }

    // From the 22.1 correction of 2026-11-11 a short-term dip's exit as its own card's management states it, which sells it
    // at the next open after a close its dial reads above its exit's level and sets no target; none for any other setup.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    static string? DipExit(DecisionCardView card) =>
        card.PlanFamily == EquityBrief.Core.Families.DipRule.Name
        && card.Management?.FirstOrDefault(line => line.StartsWith("Sell ", StringComparison.Ordinal) && line.Contains(" closes above ", StringComparison.Ordinal)) is { } sell
            ? sell[5..].TrimEnd('.')
            : null;

    // Where the levels' plan places no exit, the line saying so names the exits of the pick or the held trade the page opens
    // on, so the plan never reads as selling nowhere.
    // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
    public static string NoPlanExitLine(DecisionCardView? trade, bool held) =>
        trade is { Unplaced: true }
            ? "<p class=\"degraded\" data-exits=\"no-trade\">The levels' plan places no exit of its own, and no trade or order stands in the stock.</p>"
        : trade is { } card
            ? Formatted($"<p class=\"degraded\" data-exits=\"trade\">The levels' plan places no exit of its own; {(held || card.Trade is not null ? "the held trade is" : card.Waits is not null ? "the trade of the order that waits would be" : "the pick is")} sold {Escaped(SoldBy(card))}, whichever comes first.</p>")
            : "<p class=\"degraded\" data-exits=\"none\">The plan places no exit.</p>";

    // How the rules read a stock a setup family picked, first: that family's sentence naming it and its night, and each
    // check it passed as its card draws them.
    // see: How the rules read it opens on the checks of the family that picked the stock, and every input that failed is named in plain words
    public string PickedBy(DecisionCardView card)
    {
        var setup = SetupOf(card.Family);

        return Formatted($"<section class=\"picked-by\" data-family=\"{Escaped(card.Family)}\"><h4>Why the {Escaped(setup)} picked it</h4>")
            + Formatted($"<p class=\"card-summary\">{Escaped(CardSummary(card, setup))}</p>")
            + WhyItQualified(card)
            + "</section>";
    }

    // A checklist line's mark drawn as a tick, a note's sign or a warning's sign, the verdict's word its label and its
    // title; a verdict none of the three is drawn as its word.
    static string CardMark(string verdict) =>
        Formatted($"<span class=\"card-mark\" data-verdict=\"{Escaped(verdict)}\" role=\"img\" aria-label=\"{Escaped(verdict)}\" title=\"{Escaped(verdict)}\">") + verdict switch
        {
            "tick" => "<svg viewBox=\"0 0 16 16\" aria-hidden=\"true\"><path d=\"M3.2 8.6l3 3 6.6-7\"/></svg>",
            "note" => "<svg viewBox=\"0 0 16 16\" aria-hidden=\"true\"><circle cx=\"8\" cy=\"8\" r=\"6.2\"/><path d=\"M8 7.3v4.2\"/><circle class=\"dot\" cx=\"8\" cy=\"4.9\" r=\"1\"/></svg>",
            "warning" => "<svg viewBox=\"0 0 16 16\" aria-hidden=\"true\"><path d=\"M8 1.9l6.6 11.6H1.4z\"/><path d=\"M8 6.4v3.6\"/><circle class=\"dot\" cx=\"8\" cy=\"11.7\" r=\"1\"/></svg>",
            _ => Escaped(verdict),
        } + "</span>";

    // The route of the settings page the plan links to where the account is not set.
    public const string AccountRoute = "#/account";

    // From the 24.0 correction of 2026-11-20, what a pick bought at the open says beside its last close.
    // see: No line states or implies the price a stock will open at, and a buy at the open buys at whatever price it opens
    public const string BuysAtTheOpen = "Buys at the next open, at whatever price it opens";

    // One tile of the plan or the record: what it says, the figure and the line beneath, with any attributes it carries.
    static string PlanTile(string tile, string label, string figure, string? beneath, string? figureClass = null, string? extra = null) =>
        Formatted($"<div class=\"plan-tile\" data-tile=\"{tile}\"{extra}><span class=\"tile-label\">{Escaped(label)}</span><b{(figureClass is null ? string.Empty : Formatted($" class=\"{figureClass}\""))}>{Escaped(figure)}</b>{(beneath is null ? string.Empty : Formatted($"<span class=\"tile-under\">{Escaped(beneath)}</span>"))}</div>");

    // The plan: the setup's own, the one its trade follows. The buy at the next trading day's open, the stop as a close
    // below it and the target as a close at or above it, each sold at the next trading day's open from 21.14, or the
    // rising stop or the exit that ends a trade with none, and the time limit with the hold's last day; the reward against the risk where the pick's row states it; the plan in the operator's money where the
    // account is set and the link to the settings page where it is not; the setup's management of the trade, each stop a
    // close below it; and the line saying the trade is sold by these exits alone and where the stock's entry and exit plan
    // stands.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    // From 21.18 whether a rule stands at the target as a sell order, read off the words its name carries.
    public static bool StandsAtTheTarget(string? rule) =>
        rule is not null && rule.Contains(EquityBrief.Core.Loop.ExitMenu.Swing.Single(choice => choice.Kind == EquityBrief.Core.Loop.ExitKind.Standing).Words, StringComparison.Ordinal);


    public const string RunsWords = "Breakouts earn most from the few that keep running, so the rule lets a winner run and sells only when the price closes below a give-up price that rises behind it.";

    public const string RisingWords = "rising as the stock makes new highs; it never moves down.";

    // What a plan says under a give-up price its family's rule never moves.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public const string StaysWords = "The give-up price stays where it is.";

    // What it says instead under the stop of a plan selling half first, which moves up once that half sells.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public const string MovesWithTheHalf = "The stop moves up to the buy once half sells.";

    public const string NotTheStocksChance = "That is the rule's record, not this stock's chance.";

    // Whether a card's plan was changed on the Loop page to an exit that moves its give-up price, read off the words the
    // change carries, as the target standing as a sell order is.
    public static bool ApprovedExitMovesTheStop(string? approved) =>
        approved is not null && EquityBrief.Core.Loop.ExitMenu.Swing.Any(choice =>
            choice.Kind is EquityBrief.Core.Loop.ExitKind.BreakEven or EquityBrief.Core.Loop.ExitKind.HalfBreakEven or EquityBrief.Core.Loop.ExitKind.Trail or EquityBrief.Core.Loop.ExitKind.HalfTarget
            && approved.Contains(choice.Words, StringComparison.Ordinal));

    // The cards of a page whose line under the sell price contradicts their family's own exit rule: a line of a rising
    // give-up price on a family whose rule sets one that never moves or none, a line of one staying put on a family whose rule
    // raises it or sets none, and a price to fall to on the Fundamentals family, which sets none. Each is named by its family,
    // its stock and the line.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public static IReadOnlyList<string> SellLinesContradictingTheirRule(string page)
    {
        string[] rising = ["The give-up price rises as the stock climbs", "rising as the stock makes new highs"];
        var found = new List<string>();
        var cards = System.Text.RegularExpressions.Regex.Matches(page, "<(?:article class=\"home-idea[^\"]*\"|div class=\"decision-card[^\"]*\"(?: data-index=\"[^\"]*\")?) data-family=\"([^\"]+)\" data-ticker=\"([^\"]+)\"");

        for (var at = 0; at < cards.Count; at++)
        {
            var family = cards[at].Groups[1].Value;
            var ticker = cards[at].Groups[2].Value;
            var card = page[cards[at].Index..(at + 1 < cards.Count ? cards[at + 1].Index : page.Length)];
            var trails = EquityBrief.Core.Families.SetupFamilies.Named(family) is { Trails: true };
            var setsAPrice = EquityBrief.Core.Families.SetupFamilies.Named(family) is { } && !trails;

            foreach (var line in rising.Where(line => !trails && card.Contains(line, StringComparison.Ordinal)))
            {
                found.Add($"{family} {ticker}: {line}");
            }

            if (!setsAPrice && card.Contains(StaysWords, StringComparison.Ordinal))
            {
                found.Add($"{family} {ticker}: {StaysWords}");
            }

            // A plan selling half first moves its stop up once that half sells, and sells the whole at that price nowhere.
            // see: A page states the settings its strategy runs with, and a check reads each beside its rule
            foreach (System.Text.RegularExpressions.Match half in System.Text.RegularExpressions.Regex.Matches(card, "[Hh]alf at \\$([\\d,]+\\.\\d\\d), the (?:<[^>]*>)?stop"))
            {
                if (card.Contains(StaysWords, StringComparison.Ordinal))
                {
                    found.Add($"{family} {ticker}: {StaysWords}");
                }

                if (System.Text.RegularExpressions.Regex.IsMatch(card, "Sell at the next trading day(?:'|&#39;)s open after a day that closes at or above \\$?" + System.Text.RegularExpressions.Regex.Escape(half.Groups[1].Value) + "\\."))
                {
                    found.Add($"{family} {ticker}: it sells half at ${half.Groups[1].Value} and a line sells the whole there");
                }
            }

            if (family == EquityBrief.Core.Families.ImprovingRule.Name && card.Contains("Sell if it falls to", StringComparison.Ordinal))
            {
                found.Add($"{family} {ticker}: Sell if it falls to");
            }
        }

        return [.. found.Distinct(StringComparer.Ordinal)];
    }

    // A price as the operator's sentences name it, in dollars.
    public static string Usd(decimal price) => "$" + Figures.Price(price);

    // The line naming the close at which the trade can no longer lose, worked from the buy and the rule's own trail.
    public static string NoLossLine(decimal buy, decimal trail) =>
        $"The trade can no longer lose once the stock reaches about {Usd(EquityBrief.Core.Families.TrailingExit.NoLossAt(buy, trail))}.";

    // The rule's record under its own name: below the count its record needs only how many have finished, and once it holds
    // them what its winning trades made for each dollar risked, said to be the rule's and not the stock's.
    public static string WinnersLine(string family, EquityBrief.Core.Cards.PaperWinners winners)
    {
        var rule = "The " + FamilyName(family) + " rule";

        return winners.Finished < winners.Needed
            ? FormattableString.Invariant($"{rule} has {winners.Finished:#,0} of the {winners.Needed:#,0} finished trades its record needs.")
            : winners.Average is { } made
                ? FormattableString.Invariant($"{rule}'s winning trades have made about ${made:0.00} per $1 risked so far, over its {winners.Finished:#,0} finished trades. {NotTheStocksChance}")
                : FormattableString.Invariant($"{rule} has made no winning trade over its {winners.Finished:#,0} finished trades. {NotTheStocksChance}");
    }

    // Whether a card's plan sells on a rising give-up price with no target, and the distance it rises behind the highest
    // close at, the night's stored distance or the buy less the stop.
    // From the 23.10 correction of 2026-11-13 a plan buying at a price trails only where the sale it was registered with does.
    static decimal? TrailOf(DecisionCardView card, FamilyPickCell? pick) =>
        card.Sale is { } sale
            ? sale.Target is null && sale.Trail is { } planTrail ? planTrail : null
            : card.Target is null && (card.Trail is not null || pick?.Trailing == true) && card.Entry is { } entry && card.Stop is { } stop && entry > stop
                ? card.Trail ?? entry - stop
                : null;

    // From the 23.10 correction of 2026-11-13 the tiles of the sale a plan buying at a price was registered with, the time
    // limit's carrying the hold's last day.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    static string SaleTiles(PlanSaleView sale, DecisionCardView card) =>
        SalePartsMark(sale) + string.Concat(PlanSaleLines(sale).Select(line => PlanTile(
            line.Key,
            line.Label,
            line.Value,
            line.Note ?? (line.Key == "limit" ? LimitNote(card, line.Value.EndsWith('.')) : null),
            line.Key is "target" or "stage" && line.Value.StartsWith('$') ? "gain" : null,
            Formatted($" data-sale=\"{Escaped(sale.Kind)}\""))));

    // What a time limit says beneath it: the last day of the hold, counted from the buy, or for an order still waiting for its
    // price that the count starts at a buy which has no day yet. Under a limit said in a whole sentence it is a sentence too.
    static string? LimitNote(DecisionCardView card, bool afterASentence = false) =>
        card.HoldEnds is { } ends ? FormattableString.Invariant($"{(afterASentence ? "Its last day is about" : "about")} {ends:d MMM yyyy}") + (afterASentence ? "." : string.Empty)
        : card.Zone is { NoBuy: false } ? afterASentence ? "The days are counted from the day it buys." : "counted from the day it buys"
        : null;

    // A plan's reward against its risk and the share of the time it must reach its sale to break even, worked from the price
    // it buys at; none for a sale naming no price above the buy.
    static string SaleReward(PlanSaleView sale) =>
        sale.RewardPerRisk is { } ratio
            ? Formatted($"<p class=\"card-reward\" data-reward=\"{ratio.ToString(Invariant)}\">You risk $1 to make ${Figures.Ratio(ratio)}.</p>")
                + Formatted($"<p class=\"card-break-even\" data-break-even=\"{EquityBrief.Core.Cards.PlanWords.BreakEven(ratio).ToString("0.000", Invariant)}\">{Escaped(EquityBrief.Core.Cards.PlanWords.BreakEvenSaid(ratio, sale.Kind == EquityBrief.Core.Loop.PlanPoints.StagedSales ? "its staged sales" : "its target"))}</p>")
            : string.Empty;

    // From 22.18 the lines beneath the tiles of a plan selling on a rising give-up price: the close past which it can no
    // longer lose, and its rule's record under the rule's name.
    static string TrailLines(DecisionCardView card, FamilyPickCell? pick)
    {
        if (TrailOf(card, pick) is not { } trail || card.Buys is not { } entry)
        {
            return string.Empty;
        }

        var noLoss = EquityBrief.Core.Families.TrailingExit.NoLossAt(entry, trail);
        var lines = Formatted($"<p class=\"card-noloss\" data-no-loss=\"{noLoss.ToString(Invariant)}\">{Escaped(NoLossLine(entry, trail))}</p>");

        return lines + (card.Winners is { } winners
            ? Formatted($"<p class=\"card-winners\" data-finished=\"{winners.Finished}\" data-needed=\"{winners.Needed}\">{Escaped(WinnersLine(card.Family, winners))}</p>")
            : string.Empty);
    }

    // The plan's stop tile: a close below the stop, from 22.18 a rising give-up price in the operator's words where the plan
    // sells on one with no target, or none.
    static string StopTile(DecisionCardView card, FamilyPickCell? pick = null) =>
        // From the operator's order of 2026-11-14 a stop the order added for a setup with none of its own, and how far under the buy.
        card.TakeProfit is { AddedStopLine: { } added } && card.Stop is { } addedStop
            ? PlanTile("stop", TakeProfitView.AddedStopLabel, Price(addedStop), added, "loss")
        : card.Stop is { } stop
            ? TrailOf(card, pick) is not null && TrailsByItsRule(card)
                ? PlanTile("stop", "Sell if it falls to", Usd(stop), RisingWords, "loss")
                : PlanTile("stop", "Sell if it closes below", Price(stop), card.Trail is not null && card.Sale is null ? "raised after each higher close, never lowered, and sold at the next day's open" : StaysUnlessChanged(card) is { } stays ? stays + " " + Capital(SoldAfter(card.AtThatClose)) + "." : SoldAfter(card.AtThatClose), "loss")
            : PlanTile("stop", "Stop", "None", card.PlanFamily == EquityBrief.Core.Families.HeavyweightRule.Name ? "nothing sells it at a price set in advance" : "no stop stored");

    // Whether a card's plan sells on a rising give-up price by its family's own rule, the breakout today.
    static bool TrailsByItsRule(DecisionCardView card) => EquityBrief.Core.Families.SetupFamilies.Named(card.PlanFamily) is { Trails: true };

    // The line of a give-up price that stays where it is, none where an exit changed on the Loop page moves it.
    static string? StaysUnlessChanged(DecisionCardView card) =>
        ApprovedExitMovesTheStop(card.Approved) ? null
        : card.TakeProfit is { MovesTheStop: true } || card.Sale?.TakeProfit is { MovesTheStop: true } ? MovesWithTheHalf
        : StaysWords;

    // The plan's target tile: the target, or from 22.18 no fixed target and why for a plan selling on a rising give-up price,
    // the dip's exit or the heavyweights' reshuffle where the rule sets none.
    static string TargetTile(DecisionCardView card, FamilyPickCell? pick) =>
        // From the operator's order of 2026-11-14 every pick takes profit at a price, and the card says where it came from.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        card.TakeProfit is { } taking
            ? PlanTile("target", taking.LabelText, Price(taking.Price), taking.Line ?? (StandsAtTheTarget(card.Rule) ? EquityBrief.Core.Loop.ExitMenu.StandingWords : "on a close at or above it, " + SoldAfter(card.AtThatClose)), "gain")
                // On the operator's ruling of 2026-11-14 on the books how the other half of a take-profit on half sells.
                + (taking is { Half: true, OtherHalf: { } other } ? PlanTile("other-half", TakeProfitView.OtherHalfLabel, other, taking.OtherHalfLine) : string.Empty)
        // From 21.18 a pick of a rule at the target standing as a sell order says how that order sells, in the operator's words.
        // see: The target as a sell order standing from the buy is an exit of the menu, and its variant registers where its family has room
        : card.Target is { } target
            ? PlanTile("target", TakeProfitView.Label, Price(target), StandsAtTheTarget(card.Rule) ? EquityBrief.Core.Loop.ExitMenu.StandingWords : "on a close at or above it, " + SoldAfter(card.AtThatClose), "gain")
            : card is { PartSold: true, Trail: null }
                ? PlanTile("target", TakeProfitView.Label, "None left", EquityBrief.Core.Cards.Management.NoPriceOnTheRest)
            : card.Trail is not null || pick?.Trailing == true
                ? PlanTile("target", TrailLabel, TrailValue, TrailsByItsRule(card) ? RunsWords : "The rule lets a winner run and sells only when the price closes below a give-up price that rises behind it.")
                : card.PlanFamily == EquityBrief.Core.Families.DipRule.Name
                    ? PlanTile("target", "No target", "Its exit", pick?.Exit is { } exit ? ReaderWords.Plain(exit) : "a close back above its short average")
                    : card.PlanFamily == EquityBrief.Core.Families.HeavyweightRule.Name
                        ? PlanTile("target", "No target", "Its own exit", "sold as its setup's card says")
                        : PlanTile("target", "Target", "None", "no target stored");

    static string ThePlan(DecisionCardView card, string setup, FamilyPickCell? pick, bool levelsBelow = false, bool rewardLines = true)
    {
        if (card.Unplaced)
        {
            return $"<section class=\"card-plan\"><h5>The plan</h5>{NoOrderLine(card)}</section>";
        }

        var body = new StringBuilder();

        body.Append(Invariant, $"<section class=\"card-plan\" data-entry=\"{StoredPrice(card.Entry)}\" data-stop=\"{StoredPrice(card.Stop)}\" data-target=\"{StoredPrice(card.Target)}\" data-traded=\"true\"><h5>{Escaped(EquityBrief.Core.Cards.PlanWords.AsTraded)}</h5><div class=\"plan-tiles\">");

        // From the 23.10 correction of 2026-11-10 a plan whose stock's levels set no buy price tonight draws no prices, only why.
        // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
        if (card.Zone is { NoBuy: true })
        {
            body.Append("</div>");
            body.Append(Formatted($"<p class=\"zone-wait\" data-no-buy=\"true\">{Escaped(NoBuyTonight)}</p>"));

            return body.Append("</section>").ToString();
        }

        body.Append(card.Trade is { } held ? BoughtTile(held)
            : card.Zone is { } zone
            ? PlanTile("buy", zone.BuyLabel, zone.Ranged ? Figures.Dollars(zone.Price) : Price(zone.Price), zone.WithinWords)
            : card.Entry is { } ranged && EquityBrief.Core.Loop.BookRanges.RangedFamily(card.Family, card.Night)
            ? PlanTile("buy", "Buy", "In a range", InItsRange(ranged))
            : PlanTile("buy", "Buy", "At the next open", card.Entry is { } entry ? Formatted($"at whatever price it opens; last close {Price(entry)}") : "at whatever price it opens"));
        body.Append(StopTile(card, pick));

        // From the 23.10 correction of 2026-11-13 a plan buying at a price draws the sale it was registered with in the target's
        // and the time limit's place, worked from the price it waits for, and on its time limit alone its rule's record beneath.
        // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
        if (card.Sale is { } sale)
        {
            body.Append(SaleTiles(sale, card));
        }
        else
        {
            body.Append(TargetTile(card, pick));

            if (card.Cap is { } cap)
            {
                body.Append(PlanTile("limit", "Otherwise sell after", Formatted($"{cap} trading days"), LimitNote(card)));
            }
        }

        body.Append("</div>");
        body.Append(rewardLines ? PlanRewardLine(card) : string.Empty);
        body.Append(card.Zone is { NoBuy: false } boxed ? Formatted($"<p class=\"wo-box\" data-zone-box>{Escaped(ZoneBox(boxed, card.Night))}</p>") : string.Empty);
        body.Append(card.Zone is { } waits ? Formatted($"<p class=\"zone-wait\">{Escaped(waits.Ranged ? RangePaysLine(waits) : ZoneWaitLine(waits))}</p>") : string.Empty);
        body.Append(card.Sale is { HoldsToItsLimit: true } ? TimeLimitRecord(card.LongRecord) : string.Empty);

        // In a plan the price line's caption says the reward against the risk and the share to break even, so they are not said
        // again here.
        var restates = rewardLines && card is { StopRaised: false, PartSold: false };

        if (restates && card.Sale is { } sold)
        {
            body.Append(SaleReward(sold));
        }
        else if (restates)
        {
            // The share of the time the plan must reach its target before its stop to break even, beside its reward to risk.
            // see: Each plan states the share of the time it must reach its exit before its stop to break even, and whether its shares are the whole position
            // A held trade's reads its own prices and never the reward the pick of a later night states.
            var stated = card.Trade is null ? pick?.RewardToRisk : null;

            if (stated is { } reward && card.Target is not null)
            {
                body.Append(Invariant, $"<p class=\"card-reward\" data-reward=\"{reward.ToString(Invariant)}\">You risk $1 to make ${Figures.Ratio(reward)}.</p>");
            }

            // A card drawn with no pick beside it, the stock's full page's, works the ratio from its own buy, stop and target.
            if ((stated ?? (card is { Buys: { } buy, Stop: { } floor, Target: { } aim } && buy > floor && aim > buy ? (aim - buy) / (buy - floor) : null)) is { } ratio && card.Target is not null)
            {
                body.Append(Invariant, $"<p class=\"card-break-even\" data-break-even=\"{EquityBrief.Core.Cards.PlanWords.BreakEven(ratio).ToString("0.000", Invariant)}\">{Escaped(EquityBrief.Core.Cards.PlanWords.BreakEvenSaid(ratio, "its target"))}</p>");
            }
        }

        body.Append(FlagsOf(card.PlanFlags));

        body.Append(TrailLines(card, pick));

        // A trade already bought is drawn at its account's own shares and cost, and no second count of shares is worked beside it.
        // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
        if (card.Trade is { Money: { Length: > 0 } spent } bought)
        {
            body.Append(Formatted($"<p class=\"card-money\" data-rule-account>{Escaped(App.SinglePageApp.RuleAccountLabel)}: {Escaped(App.SinglePageApp.MoneySaid(spent, bought.Kind))}.</p>"));
        }

        if (card.Money is { } money)
        {
            body.Append(Invariant, $"<p class=\"card-money\" data-shares=\"{money.Shares}\" data-at-risk=\"{money.AtRisk.ToString("0.00", Invariant)}\"{(money.ToTarget is { } reach ? $" data-to-target=\"{reach.ToString("0.00", Invariant)}\"" : string.Empty)}{(money.Example ? " data-account=\"example\"" : string.Empty)}{(money.Order is { } key ? $" data-key=\"{Escaped(key)}\"" : string.Empty)}>");
            body.Append(OnItsRulesAccount(money));
            body.Append(money.WholeAtRisk
                ? card.Stop is null
                    ? ". The whole position is at risk: nothing sells it at a price set in advance."
                    : $". It buys a fixed share of the account in each stock, so the stop at {Figures.Dollars(card.Stop.Value)} does not change how many shares it buys."
                : Formatted($", with {EquityBrief.Core.Paper.OrderChanges.Dollars(money.AtRisk)} at risk to the stop{(card.Stop is { } floor ? " at " + Figures.Dollars(floor) : string.Empty)}{(money.Capped ? string.Empty : Formatted($", its {money.RiskPercent:0.##}% a trade"))}{(money.ToTarget is { } toTarget ? Formatted($", and {EquityBrief.Core.Paper.OrderChanges.Dollars(toTarget)} to the target{(card.Target is { } aimed ? " at " + Figures.Dollars(aimed) : string.Empty)}") : string.Empty)}."));

            if (money.Capped)
            {
                body.Append(' ').Append(Escaped(App.SinglePageApp.HeldToItsLimit));
            }

            if (money.RoundTrip is { } trip)
            {
                body.Append(Invariant, $" Buying and selling costs about ${trip.ToString("N2", Invariant)} at the published rates.");
            }

            body.Append(' ').Append(Escaped(EquityBrief.Core.Cards.PlanWords.WholePosition(money.Shares)));
            body.Append("</p>");

            if (money.Example)
            {
                body.Append(Invariant, $"<p class=\"card-note\" data-account=\"example\">{Escaped(EquityBrief.Core.Cards.AccountSettings.ExampleStarts)} <a href=\"{AccountRoute}\">set your account's size and risk</a>.</p>");
            }
        }

        if (card.Management is { Count: > 0 } steps)
        {
            body.Append("<ul class=\"card-management\">");

            foreach (var step in steps)
            {
                body.Append(Invariant, $"<li>{Escaped(ReaderWords.Plain(step))}</li>");
            }

            body.Append("</ul>");
        }

        body.Append(Invariant, $"<p class=\"card-note\">{Escaped(OnePlanSays(card.PlanFamily == card.Family ? setup : SetupOf(card.PlanFamily), levelsBelow, card.Index == "GSPC" ? null : new IndexMembers(card.Index, 0).Named))}</p>");

        return body.Append("</section>").ToString();
    }

    // What each checklist line the card draws among its other checks is called on the card.
    static readonly IReadOnlyDictionary<string, string> CheckNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [EquityBrief.Core.Cards.CardLines.BusinessName] = "The business",
        [EquityBrief.Core.Cards.CardLines.MarketName] = "Market and sector",
        [EquityBrief.Core.Cards.CardLines.CostName] = "Cost to trade",
        [EquityBrief.Core.Cards.CardLines.ConcentrationName] = "Your other trades",
    };

    // A plan's shares on its strategy's own account and what they come to, an order's own marked as its record's.
    // see: Every page gives an order the shares its strategy's own account buys
    static string OnItsRulesAccount(CardMoneyView money)
    {
        var most = money.AtMost ? "up to " : string.Empty;

        string Marked(string fact, string words) => money.Order is null ? words : $"<span{App.SinglePageApp.FactMark(fact)}>{words}</span>";

        return App.SinglePageApp.RuleAccountLabel + (money.Order is null ? " it would be " : ": ")
            + Marked(App.SinglePageApp.SharesFact, Formatted($"{money.Shares:#,0} {(money.Shares == 1 ? "share" : "shares")}"))
            + (money.At is { } price ? " at " + most + Figures.Dollars(price) : string.Empty)
            + ", a position of " + most + Marked(App.SinglePageApp.CostFact, EquityBrief.Core.Paper.OrderChanges.Dollars(money.Value))
            + Formatted($", {money.ShareOfAccount:0.0%} of the account");
    }

    // Other checks: every checklist line but the steps it passed and its report's, each with its mark and the night's
    // words said plainly, none of them removing the pick.
    static string OtherChecks(DecisionCardView card)
    {
        var lines = card.Lines.Where(line => line.Name != EquityBrief.Core.Cards.CardLines.TrendName && line.Name != EquityBrief.Core.Cards.CardLines.EarningsName).Select(card.Checked).ToArray();

        if (lines.Length == 0)
        {
            return string.Empty;
        }

        var body = new StringBuilder("<section class=\"card-checks\"><h5>Other checks</h5><ul class=\"card-lines\">");

        foreach (var line in lines)
        {
            body.Append(Invariant, $"<li class=\"card-line\" data-line=\"{line.Number}\" data-verdict=\"{Escaped(line.Verdict)}\">");
            body.Append(CardMark(line.Verdict)).Append(' ');
            body.Append(Invariant, $"<b class=\"card-name\">{Escaped(CheckNames.GetValueOrDefault(line.Name) ?? ReaderWords.Plain(line.Name))}</b> ");
            body.Append(Invariant, $"<span class=\"card-words\">{WithSignedFigures(Said(line.Words))}</span></li>");
        }

        return body.Append("</ul><p class=\"card-note\">These advise and never remove a pick.</p></section>").ToString();
    }

    // What the control taking a trade records, said above it, since a fill box and a date box alone do not say that the
    // trade is the operator's own, that each night follows it, or what an empty box means.
    public const string TakenSays =
        "Bought this stock? Record it here, and each night follows your trade by the setup's own exits above and adds it to " +
        "your record. Leave Fill empty to use the next trading day's opening price once it is stored, and the date empty for " +
        "the trading day after this pick's night. Shares may be parts of a share, or left empty and added later: without them " +
        "no dollars are worked.";

    // The trades taken from the card and, where the page draws its presses, the control taking one, each taken trade
    // removable before a night has followed it and its exit recordable after.
    // see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then
    static string Taken(DecisionCardView card)
    {
        var taken = card.Taken ?? [];

        // A stock met the rules again draws the trade or the order behind it, whose exits are not the ones each night would follow a
        // trade recorded here by, or no plan at all, so its card records no new one.
        var records = card.Pressable && card.HeldAgain is not { Ordered: false };

        if (!records && taken.Count == 0)
        {
            return string.Empty;
        }

        var body = new StringBuilder("<section class=\"card-taken\"><h5>Your trade</h5>");

        foreach (var trade in taken)
        {
            body.Append(Invariant, $"<p class=\"card-taken-line\" data-taken-at=\"{Escaped(trade.TakenAt)}\" data-provisional=\"{(trade.Provisional ? "yes" : "no")}\">");
            body.Append(Invariant, $"You bought {(trade.Shares is { } shares ? OwnShares(shares) + " " : string.Empty)}at {trade.Fill.ToString("0.00", Invariant)} for {DayOf(trade.FillDate)}");
            body.Append(trade.Provisional ? ", the plan's buy price until the next trading day's open is stored" : string.Empty);
            body.Append(trade.ExitPrice is { } exit && trade.ExitDate is { } on
                ? Formatted($"; you sold at {exit.ToString("0.00", Invariant)} on {DayOf(on)}.")
                : trade.EndedOn is { } ended && trade.EndPrice is { } sold
                    ? Formatted($"; the setup's own exit, its {Escaped(ReaderWords.Plain(trade.EndReason ?? "end"))}, ended it on {DayOf(ended)} at {sold.ToString("0.00", Invariant)}.")
                    : ".");
            body.Append(trade.Shares is null ? " " + SharesNotRecorded + "." : string.Empty);
            body.Append("</p>");

            if (card.Pressable)
            {
                body.Append(SharesPress(card.Ticker, trade.TakenAt, trade.Shares));
            }

            if (card.Pressable && !trade.Ended)
            {
                var path = $"{Escaped(card.Ticker)}/{Escaped(trade.TakenAt)}";

                if (!trade.Followed)
                {
                    body.Append(Invariant, $"<form class=\"card-press\" method=\"post\" action=\"/taken/remove/{path}\"><button type=\"submit\">Not taken</button></form>");
                }

                body.Append(Invariant, $"<form class=\"card-press\" method=\"post\" action=\"/taken/exit/{path}\"><label>Exit price <input name=\"price\" inputmode=\"decimal\" required></label> <label>on <input name=\"date\" type=\"date\" required></label> <button type=\"submit\">Record exit</button></form>");
            }
        }

        if (records && taken.All(trade => trade.Ended))
        {
            body.Append(Formatted($"<p class=\"card-taken-says\">{TakenSays}</p>"));
            body.Append(Invariant, $"<form class=\"card-press\" method=\"post\" action=\"/taken/{Escaped(card.Index)}/{DayOf(card.Night)}/{Escaped(card.Family)}/{Escaped(card.Ticker)}\">");
            body.Append("<label>Fill <input name=\"price\" inputmode=\"decimal\" placeholder=\"the next open\"></label> <label>on <input name=\"date\" type=\"date\"></label> <label>Shares <input name=\"shares\" inputmode=\"decimal\"></label> <button type=\"submit\">I bought this</button></form>");
        }

        return body.Append("<p class=\"card-said\" aria-live=\"polite\"></p></section>").ToString();
    }

    // Said by every card that names no ex-dividend date ahead, so it names what it means where a list says it once at its top.
    const string AnotherExDividend = "An ex-dividend date inside the trade is not ruled out.";

    // What opens the line under a thing that could go wrong, drawn on a line of its own.
    internal const string HitWhy = "<span class=\"hit-why\">";

    // One thing that could go wrong before the trade ends: when, what, and why it matters, with its checklist line's mark
    // where one stored it.
    static string Risk(string hit, string when, string what, string? why, string? extra = null, string? mark = null) =>
        Formatted($"<li data-hit=\"{hit}\"{extra}>{mark}<span class=\"hit-when\">{Escaped(when)}</span><span class=\"hit-what\">{WithSignedFigures(what)}{(why is null ? string.Empty : HitWhy + Escaped(why) + "</span>")}</span></li>");

    // A market event's name in the reader's words, opening a line or inside a sentence.
    static string EventWords(string name, bool inSentence = false) => name switch
    {
        "FOMC decision" => "Fed rate decision",
        "CPI release" => inSentence ? "inflation report (CPI)" : "Inflation report (CPI)",
        _ => name,
    };

    // What could go wrong before the trade ends, each as the night stored it: the next report or that none is on file,
    // the stock's earlier reports' moves, the next ex-dividend date declared or estimated, and each market event inside the
    // hold, with a kind whose table ends first said to end. A card with no time limit is read over a month, which its heading
    // says, since its trade does not end there.
    // see: Market events inside a hold are read from a committed table of the Fed's and the BLS's own dates, and asked of no provider
    static string Hits(DecisionCardView card)
    {
        var report = card.Lines.Where(line => line.Name == EquityBrief.Core.Cards.CardLines.EarningsName).Select(card.Checked).FirstOrDefault();
        var ahead = card.Ahead;

        if (card.Unplaced || (ahead is null && report is null))
        {
            return string.Empty;
        }

        // The heading names a day it ends only for a trade with one: an order waiting for its price has no buy to count its days from,
        // so what it is read to is said and no end.
        var body = new StringBuilder(ahead is { } through
            ? FormattableString.Invariant($"<section class=\"card-hits\" data-through=\"{DayOf(through.Through)}\"><h5>What could go wrong {(card.HoldEnds is not null ? "before it ends, about" : card.Zone is { NoBuy: false } ? "up to" : "over the next month, to")} {through.Through:d MMM yyyy}</h5><ul>")
            : "<section class=\"card-hits\"><h5>What could go wrong before it ends</h5><ul>");

        if (report is not null)
        {
            body.Append(Risk("report", "Next report", Said(report.Words), "Reports can move a stock past its stop in a day.", Formatted($" data-line=\"{report.Number}\" data-verdict=\"{Escaped(report.Verdict)}\""), CardMark(report.Verdict)));
        }

        if (ahead is { } held)
        {
            body.Append(held.Reactions == 0
                ? Risk("reactions", "Past reports", "No move of the stock on an earlier report is stored.", null)
                : Risk("reactions", "Past reports", Formatted($"Its last {Counted(held.Reactions, "report", "reports")} moved it a median {Figure(held.MedianTypical)} typical days' moves{(held.MedianRisks is { } risks ? Formatted($", {risks.ToString("0.0#", Invariant)} times the plan's risk") : string.Empty)}; {held.PastTheStop} moved it further than the stop is from the buy."), null));

            body.Append(held.DividendDate is { } paid
                ? Risk("dividend", FormattableString.Invariant($"{paid:d MMM}"), Formatted($"Ex-dividend, {(held.DividendDeclared ? "declared" : "estimated from the company's last declared date and its usual interval")}{Paid(held)}"), "The price drops by the dividend that morning.", Formatted($" data-declared=\"{(held.DividendDeclared ? "yes" : "no")}\""))
                : held.DividendPassed is { } passed
                    ? Risk("dividend", "Passed", FormattableString.Invariant($"Its ex-dividend date of {passed:d MMM} has passed, and this card holds no later one."), AnotherExDividend, " data-declared=\"passed\"")
                : held.DividendUnread
                    ? Risk("dividend", "No date", "No ex-dividend date is declared for the days the calendar is asked for, and none of the company's is stored to estimate one from.", AnotherExDividend, " data-declared=\"unread\"")
                : card.Drawn > card.Night
                    ? Risk("dividend", "None", FormattableString.Invariant($"The night of {card.Night:d MMM} held no ex-dividend date for it, declared or estimated."), AnotherExDividend)
                    : Risk("dividend", "None", "No ex-dividend date inside the trade, declared or estimated.", null));

            foreach (var (date, name) in held.Events)
            {
                body.Append(Risk("event", FormattableString.Invariant($"{date:d MMM}"), EventWords(name), "Market-wide moves are common on these days."));
            }

            if (held.Events.Count == 0)
            {
                body.Append(Risk("event", "None", "No Fed rate decision or inflation report inside the trade.", null));
            }

            foreach (var kind in held.PastTheTable)
            {
                body.Append(Risk("past", "Later", Formatted($"The trade runs past the last {EventWords(kind, inSentence: true)} date on file, so a later one is not ruled out."), null));
            }
        }

        return body.Append("</ul></section>").ToString();

        static string Figure(double? value) => value is { } read ? read.ToString("0.0#", Invariant) : "not read";

        static string Paid(CardHitsView hits) =>
            hits.DividendAmount is not { } amount ? string.Empty
            : hits.DividendRisks is { } risks ? Formatted($", about ${amount.ToString("0.00##", Invariant)} a share, {risks.ToString("0.00", Invariant)} of the plan's risk")
            : hits.DividendPercent is { } percent ? Formatted($", about ${amount.ToString("0.00##", Invariant)} a share, {percent.ToString("0.00", Invariant)}% of the buy")
            : Formatted($", about ${amount.ToString("0.00##", Invariant)} a share");
    }

    // The operator's own record of the card's family on its index, under the setup's heading and never the stock's:
    // won, lost and open, or ended for a rule setting no target, and the average result once enough have ended, a dashed
    // outline saying how many have before. Beneath it the rule's own picks listed on the same nights, bought at the next
    // session's open as a taken trade's fill is and counted the same way, so what differs between the two is the
    // operator's choices and fills.
    // see: The operator's own record states its average result once twenty of its trades in a family and index have ended
    static string OperatorRecord(DecisionCardView card)
    {
        if (card.OperatorRecord is not { } mine)
        {
            return string.Empty;
        }

        var counts = mine.Trailing
            ? Formatted($"{mine.Ended} ended and {mine.Open} open")
            : Formatted($"{mine.Won} won, {mine.Lost} lost, {mine.Ended - mine.Won - mine.Lost} ended otherwise and {mine.Open} open");
        var average = mine.Average is { } read
            ? Formatted($"<p data-average=\"{read.ToString("0.00", Invariant)}\">An average of {read.ToString("0.00", Invariant)} {(mine.Unit == "percent" ? "per cent" : "of the risk")} a trade over the {mine.Ended} that ended.</p>")
            : Formatted($"<p class=\"degraded\" data-average=\"none\">{mine.Ended} of {mine.Minimum} ended: the average is drawn once {mine.Minimum} have.</p>");

        return Formatted($"<section class=\"card-mine{(mine.Average is null ? " outline" : string.Empty)}\"><h5>Your own trades of {Escaped(InASentence(card.Rule))}</h5><p>{counts}.</p>{average}{SameNights(mine)}</section>");
    }

    static string SameNights(CardOperatorRecordView mine)
    {
        if (mine.SameNights is not { } rule)
        {
            return string.Empty;
        }

        var open = rule.Listed - rule.Ended;
        var counts = mine.Trailing
            ? Formatted($"{rule.Ended} ended and {open} open")
            : Formatted($"{rule.Won} won, {rule.Lost} lost, {rule.Ended - rule.Won - rule.Lost} ended otherwise and {open} open");
        var nights = rule.Nights == 1 ? "night" : "nights";
        var picks = rule.Listed == 1 ? "pick" : "picks";
        var average = rule.Average is { } read
            ? Formatted($" An average of {read.ToString("0.00", Invariant)} {(mine.Unit == "percent" ? "per cent" : "of the risk")} a trade over the {rule.Ended} that ended.")
            : Formatted($" {rule.Ended} of {mine.Minimum} ended: the average is drawn once {mine.Minimum} have.");

        return Formatted($"<p class=\"card-same-nights\" data-nights=\"{rule.Nights}\" data-listed=\"{rule.Listed}\" data-average=\"{(rule.Average is { } shown ? shown.ToString("0.00", Invariant) : "none")}\">The setup's own {rule.Listed} {picks} on the same {rule.Nights} {nights}, each bought at the next trading day's open: {counts}.{average}</p>");
    }

    // Setups most like this one, under the setup's heading and never as the stock's own: a plain verdict on how the setups
    // like the pick under its setup did against the setup's usual, with their figures and the readings they were matched
    // on, or why none were matched; and the learned score's rank of the pick where the score passed its test on the card's
    // index, and the words saying it has not where it has not.
    // see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index
    // Why no past setups were matched, the reason as the night stored it put into the reader's words.
    // see: A page draws every field in the reader's words, and the proof fails a page drawing a field's code name
    public static string NoPastSetups(string? unmatched) =>
        Formatted($"<p class=\"degraded\" data-similar=\"none\">No past setups were matched: {Escaped(ReaderWords.Plain(FieldWords.Words(unmatched ?? "the part holds no figure")))}.</p>");

    static string ScorePart(DecisionCardView card, string setup)
    {
        var named = new IndexMembers(card.Index, 0).Named;

        // The sector heavyweights' past holdings are stored nowhere a holding could be matched among, so their card says so
        // where the reviewer's line would be, never a blank.
        // see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
        var noHoldings = card.Family == EquityBrief.Core.Families.HeavyweightRule.Name
            ? Formatted($"<p class=\"card-review\" data-cases=\"none\" data-book=\"none\">{Escaped(EquityBrief.Core.Loop.Reviewer.NoHoldings)}</p>")
            : string.Empty;

        if (card.Score is not { } score)
        {
            return card.Reviewed is { } alone
                ? Formatted($"<section class=\"card-score\" data-rank=\"none\"><h5>Setups most like this one</h5>") + ReviewedPart(alone, named) + "</section>"
                : noHoldings.Length > 0 ? "<section class=\"card-score\" data-rank=\"none\"><h5>Setups most like this one</h5>" + noHoldings + "</section>" : string.Empty;
        }

        var similar = score.Similar;
        var body = new StringBuilder();

        body.Append(Invariant, $"<section class=\"card-score\" data-rank=\"{(score.Rank is { } held ? held.ToString(Invariant) : "none")}\">");
        body.Append("<h5>Setups most like this one</h5>");

        if (card.Reviewed is { } reviewed)
        {
            body.Append(ReviewedPart(reviewed, named));
        }
        else
        {
            body.Append(noHoldings);
        }
        body.Append(Chance(similar));

        if (similar.Unmatched is { } why || similar.Count is not { } count || similar.Mean is not { } mean || similar.Low is not { } low || similar.High is not { } high || similar.RuleMean is not { } ruleMean)
        {
            body.Append(NoPastSetups(similar.Unmatched));
        }
        else
        {
            var readings = similar.Readings ?? [];
            var verdict = !similar.Distinguishable
                ? "did about the same as the setup's usual"
                : mean > ruleMean ? "did better than the setup's usual" : "did worse than the setup's usual";

            body.Append(Invariant, $"<p class=\"card-similar\" data-similar=\"{count}\" data-distance=\"{(similar.Distance ?? 0).ToString("R", Invariant)}\" data-readings=\"{Escaped(string.Join(",", readings))}\" data-mean=\"{mean.ToString("R", Invariant)}\" data-low=\"{low.ToString("R", Invariant)}\" data-high=\"{high.ToString("R", Invariant)}\" data-rule-mean=\"{ruleMean.ToString("R", Invariant)}\">");
            body.Append(Invariant, $"The {count:N0} past {Escaped(setup)} setups on the {Escaped(named)} most like this one {verdict}: they came to {PerHundred(mean)} for every $100 risked beyond the same plan on every stock that day, before costs, against {PerHundred(ruleMean)} for all {similar.RuleSetups ?? 0:N0} of its finished setups. Nine times in ten the figure for setups like these falls between {PerHundred(low)} and {PerHundred(high)}.</p>");
            body.Append(Invariant, $"<p class=\"card-verdict\" data-distinguishable=\"{(similar.Distinguishable ? "true" : "false")}\">{(similar.Distinguishable ? "That range leaves out the setup's usual, so these setups are told apart from its record." : "That range holds the setup's usual, so nothing here says this pick is better or worse than an average one.")}</p>");
            body.Append(Invariant, $"<p class=\"card-note\">Matched on {Counted(readings.Count, "reading", "readings")}: {Escaped(ReadingWords.Of(readings))}.</p>");
        }

        body.Append(score.Rank is { } rank
            ? Formatted($"<p class=\"card-rank\" data-rank=\"{rank}\">The score fitted to past setups by code, which passed its test on this index, ranks it {rank} of 100 among the past cases it learned from here.</p>")
            : "<p class=\"card-rank degraded\" data-rank=\"none\">The score fitted to past setups by code has not passed its test on this index yet, so it ranks nothing here.</p>");
        body.Append(Invariant, $"<p class=\"card-caution\">These are setups like this one under the same setup on the {Escaped(named)}, not this stock's chance.</p>");

        return body.Append("</section>").ToString();
    }

    // From 21.7 how often the setups like the pick under its setup won and what they made after costs, in the reader's
    // words and under the setup's heading, never as the stock's own: the share that reached their target before their
    // stop, ended above their buy for a trailing setup or above the equal-weight hold for a book, and their mean result
    // after costs with the range it falls in nine times in ten; nothing where the card holds no chance, the part beneath
    // saying why where none was matched.
    // see: Each pick's card says how often the setups like it won and what they made after costs, under the rule's heading
    public static string Chance(EquityBrief.Core.Cards.CardSimilar similar)
    {
        if (similar.WithResult is not { } count || similar.Won is not { } won || similar.ResultMean is not { } mean || similar.ResultLow is not { } low || similar.ResultHigh is not { } high)
        {
            return string.Empty;
        }

        var book = similar.Form == "book";
        var share = count == 0 ? 0 : (int)Math.Round(100.0 * won / count, MidpointRounding.AwayFromZero);
        var reached = similar.Form switch
        {
            "trailing" => "ended above their buy",
            "book" => "ended above the easy alternative, the same money spread across every stock of the index",
            _ => "reached their target before their stop",
        };

        static string Dollars(double value) => EquityBrief.Core.SignedFigure.Loss(value, EquityBrief.Core.SignedFigure.Cents);

        static string Points(double value) => Formatted($"{value:+0.0;-0.0;0.0} points");

        var made = book
            ? Formatted($"On average they returned {Points(mean)} of their buying price after costs, and nine times in ten that average falls between {Points(low)} and {Points(high)}.")
            : Formatted($"On average they {(mean < 0 ? "lost" : "made")} {Dollars(Math.Abs(mean))} per $1 risked after costs, and nine times in ten that average falls between {Dollars(low)} and {Dollars(high)}.");

        return Formatted($"<p class=\"card-chance\" data-form=\"{Escaped(similar.Form ?? "target")}\" data-with-result=\"{count}\" data-won=\"{won}\" data-result-mean=\"{mean.ToString("R", Invariant)}\" data-result-low=\"{low.ToString("R", Invariant)}\" data-result-high=\"{high.ToString("R", Invariant)}\">Of the {count:N0} past setups most like this one under this setup since {EquityBrief.Core.History.LongLedger.StandingFrom.Year}, {won:N0} ({share}%) {reached}. {made} This is those setups' record, not this stock's chance.</p>");
    }

    // What a card says in place of the record of a rule standing at a change an approval set.
    public static string ApprovedRecord(string approved) =>
        $"No record yet: it stands at a change approved on the Improvement loop, {approved}, and no monthly run has tested it over the past years since, so none is drawn as this setup's.";

    // Beneath the drift's record on the S&P 500, the same rule replayed skipping a fill whose reward to risk at the open is
    // under the floor, beside the rule's own walk over the same sessions, each followed forward from the first replay's last
    // session, under the rule's heading; nothing for any other card or where no replay is stored.
    // see: The drift's open floor is replayed beside its live rule unregistered, skipping a fill whose reward to risk at the open is under 1
    public static string OpenFloorBeside(CardOpenFloorView? floor)
    {
        if (floor is not { } replay)
        {
            return string.Empty;
        }

        static string Average(double? average) => average is { } mean ? mean.ToString("+0.00;-0.00;0.00", Invariant) + " of the risk a trade" : "no average yet";

        static string Won(double? won) => won is { } share ? Formatted($", {share * 100:0}% won") : string.Empty;

        return Formatted($"<p class=\"open-floor\" data-floor=\"{replay.Floor.ToString(Invariant)}\" data-trades=\"{replay.Trades}\" data-live-trades=\"{replay.LiveTrades}\" data-skipped=\"{replay.Skipped}\" data-forward-from=\"{DayOf(replay.ForwardFrom)}\" data-forward-trades=\"{replay.ForwardTrades}\">")
            + Escaped(FormattableString.Invariant($"Beside it, the same rule replayed skipping a fill where risking $1 at the open would make under ${replay.Floor:0.#}, registered as no rule: over {replay.From:d MMM yyyy} to {replay.Through:d MMM yyyy} it kept {replay.Trades} trades at {Average(replay.Average)} after costs{Won(replay.Won)}, where the rule's own walk kept {replay.LiveTrades} at {Average(replay.LiveAverage)}{Won(replay.LiveWon)}, and it skipped {replay.Skipped} picks the rule bought. Followed forward from {replay.ForwardFrom:d MMM yyyy}: {replay.ForwardTrades} trades at {Average(replay.ForwardAverage)}, against the rule's {replay.LiveForwardTrades} at {Average(replay.LiveForwardAverage)}."))
            + "</p>";
    }

    // How the trades of this setup's record went, under the setup's own heading and never the stock's, over the trades its record box
    // counts: the share that sold at their take-profit as a sentence, how long they usually lasted and their typical worst close as
    // tiles once enough of them are counted, and the setup's settings; a dashed outline saying why where no test of it is stored or
    // its test did not walk it.
    // see: A card draws its rule's record through the one piece its rule's page reads
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    static string RuleRecord(DecisionCardView card)
    {
        const string Heading = "<h5>How this setup has done</h5>";

        if (card.LongRecord is not { } record || Unread(record))
        {
            return card.Approved is { } approved
                ? $"<section class=\"card-record outline\" data-trades=\"none\" data-approved=\"{Escaped(approved)}\">{Heading}<p class=\"degraded\">{Escaped(ReaderWords.Plain(ApprovedRecord(approved)))}</p></section>"
                : $"<section class=\"card-record outline\" data-trades=\"none\">{Heading}<p class=\"degraded\">{Escaped(OldResults.Or("No record yet: the setup's record is drawn once a monthly run has tested it over the past years."))}</p></section>";
        }

        if (record.Why is { } why)
        {
            return $"<section class=\"card-record outline\" data-trades=\"none\">{Heading}<p class=\"degraded\">{Escaped(Capitalised(why))}.</p></section>";
        }

        var body = new StringBuilder();
        var tiles = HeldTiles(record);

        body.Append(Invariant, $"<section class=\"card-record{(tiles.Length == 0 ? " outline" : string.Empty)}\" data-trades=\"{record.Held?.Trades.ToString(Invariant) ?? "none"}\" data-units=\"{record.Units ?? 0}\">{Heading}");
        body.Append(Invariant, $"<p class=\"{(record.Held is null ? "degraded" : "record-said")}\" data-reached=\"{(record.Held?.ReachedTarget is { } reached ? reached.ToString("R", Invariant) : "none")}\">{Escaped(HeldSaid(record))}</p>");
        body.Append(tiles);
        body.Append(OpenFloorBeside(card.OpenFloor));
        body.Append(Invariant, $"<p class=\"card-caution\">{Escaped(RecordIsTheRules)} {Escaped(RecordReadsHigh)}</p>");
        body.Append(record.Words is { } words ? $"<p class=\"card-rule\">The setup's settings: {Escaped(ReaderWords.Plain(words))}.</p>" : string.Empty);

        return body.Append("</section>").ToString();
    }

    // How the stock compares with its index's stocks tonight: a bar a heading of where it ranks among them, out of 100,
    // with words saying what higher means under that heading as the reader's words declare it, a heading with no stored
    // reading said to be not read; and, where the learned score passed its test on the index, each heading's push on the
    // score, folded.
    // see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
    string Compares(BehindItView view)
    {
        var body = new StringBuilder();
        var pushed = view.Centre is not null && view.Score is not null;

        body.Append(Invariant, $"<section class=\"behind-it card-compares\" data-index=\"{Escaped(view.Index)}\" data-push=\"{(pushed ? "drawn" : "none")}\"><h5>How it compares with other {Escaped(view.Index)} stocks tonight</h5>");
        body.Append("<ul class=\"behind-readings\">");

        foreach (var heading in view.Headings)
        {
            var (named, higher) = ReaderWords.Headings.FirstOrDefault(one => one.Heading == heading.Heading) is { Heading: not null } words
                ? (words.Named, words.Higher)
                : (heading.Heading, (string?)null);

            if (heading.Percentile is { } share)
            {
                var hundredths = (int)Math.Round(share * 100);

                body.Append(Invariant, $"<li data-heading=\"{Escaped(heading.Heading)}\" data-percentile=\"{share.ToString("0.####", Invariant)}\"><span class=\"bh-name\">{Escaped(named)}</span>");
                body.Append(Invariant, $"<svg class=\"bh-bar\" viewBox=\"0 0 {BehindWidth} 8\" width=\"{BehindWidth}\" height=\"8\" aria-hidden=\"true\"><rect class=\"bh-track\" width=\"{BehindWidth}\" height=\"8\"></rect><rect class=\"bh-fill\" width=\"{hundredths}\" height=\"8\"></rect></svg>");
                body.Append(Invariant, $"<span class=\"bh-words\"><b class=\"bh-figure\">{hundredths}</b> of 100{(higher is null ? string.Empty : Formatted($"; higher means {Escaped(higher)}"))}</span></li>");
            }
            else
            {
                body.Append(Invariant, $"<li data-heading=\"{Escaped(heading.Heading)}\" data-percentile=\"none\"><span class=\"bh-name\">{Escaped(named)}</span><span class=\"degraded\">not read</span></li>");
            }
        }

        body.Append("</ul>");
        body.Append(Invariant, $"<p class=\"card-note\">Each bar is where the stock ranks among the {Escaped(view.Index)}'s stocks tonight, out of 100. Further right means higher, which is not always better: higher volatility means a jumpier stock.</p>");

        if (view.Centre is { } centre && view.Score is { } score)
        {
            var largest = Math.Max(view.Headings.Max(heading => Math.Abs(heading.Push ?? 0)), 1e-9);

            body.Append("<details class=\"fold card-push\"><summary>How each heading moved the score fitted to past setups</summary><div class=\"fold-b\">");
            body.Append("<p class=\"card-note\">The score fitted to past setups by code passed its test on this index. Each heading's push is its weight times how far the stock's readings sit from the average of the past cases it learned from, in typical days' moves.</p>");
            body.Append(Invariant, $"<ul class=\"behind-push\" data-centre=\"{centre.ToString("R", Invariant)}\" data-score=\"{score.ToString("R", Invariant)}\">");

            foreach (var heading in view.Headings)
            {
                var push = heading.Push ?? 0;
                var length = (int)Math.Round(Math.Abs(push) / largest * (BehindWidth / 2));
                var side = push >= 0 ? "gain" : "loss";
                var from = push >= 0 ? BehindWidth / 2 : (BehindWidth / 2) - length;
                var named = ReaderWords.Headings.FirstOrDefault(one => one.Heading == heading.Heading).Named ?? heading.Heading;

                body.Append(Invariant, $"<li data-heading=\"{Escaped(heading.Heading)}\" data-push=\"{push.ToString("R", Invariant)}\"><span class=\"bh-name\">{Escaped(named)}</span>");
                body.Append(Invariant, $"<svg class=\"bh-bar\" viewBox=\"0 0 {BehindWidth} 8\" width=\"{BehindWidth}\" height=\"8\" aria-hidden=\"true\"><rect class=\"bh-track\" width=\"{BehindWidth}\" height=\"8\"></rect><rect class=\"bh-{side}\" x=\"{from}\" width=\"{length}\" height=\"8\"></rect><line class=\"bh-zero\" x1=\"{BehindWidth / 2}\" x2=\"{BehindWidth / 2}\" y1=\"0\" y2=\"8\"></line></svg>");
                body.Append(Invariant, $"<b class=\"{BySign("bh-figure", push)}\">{push.ToString("+0.00;-0.00;0.00", Invariant)}</b></li>");
            }

            var together = score - centre;

            body.Append(Invariant, $"</ul><p class=\"behind-total\">An average setup scores {centre.ToString("0.00", Invariant)}; the pushes together, <b class=\"{BySign("bh-total", together)}\">{together.ToString("+0.00;-0.00;0.00", Invariant)}</b>, take it to this stock's {score.ToString("0.00", Invariant)}. It is the score's reading, not this stock's chance.</p></div></details>");
        }

        if (view.Unread is { } why)
        {
            body.Append(Invariant, $"<p class=\"degraded\" data-push=\"unread\">The score fitted to past setups passed on this index, and its pushes are not drawn: its stored text could not be read: {Escaped(why)}</p>");
        }

        return body.Append("</section>").ToString();
    }

    // A rule's name inside a sentence: its first letter lowered and the index it names left as it is written.
    static string InASentence(string rule) => rule.Length == 0 ? rule : char.ToLowerInvariant(rule[0]) + rule[1..];
}
