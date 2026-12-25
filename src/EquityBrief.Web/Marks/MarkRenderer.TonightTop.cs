namespace EquityBrief.Web.Marks;

// One setup's tile at the top of tonight's page: the family's word and label, tonight's count, what that count is of,
// and its state in words, in the family's tint and edge.
public sealed record SetupTileView(string Family, string Label, int Count, string Counted, string State, string? Quiet = null)
{
    // From the 22.6 correction of 2026-11-09 its setup's record over the long history on the index, at the tile's foot.
    public SetupLongRecord? LongRecord { get; init; }
}

// One of tonight's buy points as the table across every setup draws it: the setup's word and label and its pick.
public sealed record BuyPointView(string Family, string Label, FamilyPickCell Pick);

// A buy that no plan with a stop and a target sells, the Fundamentals family's and a monthly book's, as the table across
// every setup draws it: the setup's word and label, the stock and its company, why it qualified and its business in the
// reader's words, tonight's close it is bought at about, how it sells, the link to its row on its own card, and its entry
// check's reading.
// see: Tonight's buys name every buy on the index, a book's buy drawn with its stop and take-profit where its card placed them
public sealed record PlanlessBuyView(string Family, string Label, string Ticker, string? Company, string Why, string Business, decimal? Close, string Sells, string Href, EquityBrief.Core.EntryCheck.EntryReading? EntryCheck = null, SetupLongRecord? LongRecord = null)
{
    // On the operator's ruling of 2026-11-15 on the review of PR 699 the stop and the take-profit its book's exit placed from
    // the close it was chosen at, as its card stored them; none on a night before its card held them.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public decimal? Stop { get; init; }

    public TakeProfitView? TakeProfit { get; init; }

    // How its rule sells it beside the two, as its registration states it; at a reshuffle where none is given.
    public EquityBrief.Core.Paper.BookSales Sales { get; init; } = new();

    public string SellsWhen => Sales.When;

    // The most sessions its index's live Fundamentals rule holds it; none for a book with no time limit.
    public int? TimeLimit { get; init; }

    // How its plan tends to end, where its stop and a time limit set one: the Fundamentals family's over the rule's most
    // sessions held; none for a book selling at its reshuffle.
    // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
    public PlanOddsView? Odds { get; init; }

    // From a live book's first ranged night the range it buys in from its close: the most it pays and the open under which it
    // buys nothing, its stop and take-profit then drawn from the most it pays, the same distances its card placed them at. The
    // sector heavyweights' are set from the close a stock was chosen at, whatever is paid for it, so theirs stay where its card
    // placed them.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    // see: One function states how an account sells and every page states an exit by it
    public decimal? Ceiling { get; init; }

    public decimal? Floor { get; init; }

    // The holdings its book's account sizes a holding across, where its night stored a count of its own.
    // see: A book's card states the shares its account buys, an equal share of its book whatever stop its exit places
    public int? Holdings { get; init; }

    // The price its plan is worked from: the most it pays where it buys in a range, its close otherwise.
    public decimal? Buy => Ceiling ?? Close;

    // The buy kept on a night with its range from its typical daily move that night, its stop and take-profit moved up to the
    // most it pays by the same distance; unchanged before the first ranged night or with no move or close read.
    public PlanlessBuyView Ranged(DateOnly night, double? typicalMove) =>
        !EquityBrief.Core.Loop.BookRanges.RangedFamily(Family, night) || Close is not { } close || typicalMove is not { } move
            || EquityBrief.Core.Loop.BookRanges.Of(EquityBrief.Core.Prices.Statistic.FromPrice(close), move) is not { } range
            ? this
            : Within(range);

    // The same buy in the range given.
    public PlanlessBuyView Within(EquityBrief.Core.Loop.BuyRange range)
    {
        var ceiling = EquityBrief.Core.Prices.Statistic.ToPrice(range.Ceiling);
        var shift = Family == EquityBrief.Core.Families.HeavyweightRule.Name ? 0 : ceiling - Close;

        return this with
        {
            Ceiling = ceiling,
            Floor = range.Floor is { } floor ? EquityBrief.Core.Prices.Statistic.ToPrice(floor) : null,
            Stop = Stop + shift,
            TakeProfit = TakeProfit is { } take && shift is { } up ? take with { Price = take.Price + up, Buy = take.Buy + up, Stop = take.Stop + up } : TakeProfit,
        };
    }
}

// The parts tomorrow's buys shares with a setup's card: each row's fold and the control opening it, and the reward
// against the risk as the plan states it.
// see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
// see: Each setup family has a hue of its own drawn as a mark and a tint beside its word, the Fundamentals family's among them
public sealed partial class MarkRenderer
{
    // The id a buy point's fold and the control opening it share, the setup in it so a stock under two setups folds twice.
    public static string FoldId(string family, string ticker) =>
        $"fold-{family}-{ticker}".ToLowerInvariant().Replace('.', '-').Replace(' ', '-');

    // The control in a buy point's name cell opening and closing its fold, read by the page's script as a card's control is.
    static string FoldToggle(string fold, bool opened) =>
        Formatted($" <button type=\"button\" class=\"card-toggle fold-toggle\" aria-expanded=\"{(opened ? "true" : "false")}\" aria-controls=\"{Escaped(fold)}\" title=\"open this pick's plan and checks\">Open plan</button>");

    // A pick's reward to risk as its plan states it, and where its setup sets no target why: its stop rising with the
    // price, or its exit in words.
    static string RewardCell(FamilyPickCell pick) =>
        pick.RewardToRisk is { } ratio
            ? Formatted($"<td class=\"r num\" data-reward-to-risk=\"{ratio.ToString(Invariant)}\">${Figures.Ratio(ratio)}</td>")
            // From the operator's order of 2026-11-14 what it risks for its take-profit, where its card holds one.
            // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
            : pick.Card?.TakeProfit is { Buy: { } buy, Stop: { } stop } taking && buy > stop && taking.Price > buy
                ? Formatted($"<td class=\"r num\" data-reward-to-risk=\"{((taking.Price - buy) / (buy - stop)).ToString(Invariant)}\">${Figures.Ratio((taking.Price - buy) / (buy - stop))}</td>")
            : $"<td class=\"r num\" data-reward-to-risk=\"none\">{(pick.Trailing ? NoTargetRising : pick.Exit is not null ? NoTargetExit : pick.Stop is not null && pick.Target is not null ? "<span class=\"degraded\">not stored</span>" : "<span class=\"degraded\">none</span>")}</td>";

    // What a pick's risk line says where its setup sets no target.
    const string NoTargetRising = "No target: it sells on a rising stop";

    const string NoTargetExit = "No target: it sells on its exit signal";
}
