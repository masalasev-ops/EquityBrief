using System.Globalization;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// A setup's record over the long history on an index, as a pick's card, Home and Tonight's tiles draw it: the traded plan's
// mean edge a pick offered against the ruled benchmark from 2019 through the newest session its run read, in dollars for each
// dollar risked, with the picks it is over; or, for a setup the test of the buy and sell points does not read, the year the
// filings it reads reach back to. The traded plan is whichever plan the setup trades.
// see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen
public sealed record SetupLongRecord(string Index, string Family, double? EdgePerPick, int? Picks, int From, int Through, int? ReachesBack = null)
{
    // From the 23.10 correction of 2026-11-13 the plan its live rule states, walked over its setups from 2019: its fills' mean
    // move from the fill to the sale as a fraction of the fill, the share that sold above the fill and over how many fills; none
    // before the test has written them.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public double? LiveMove { get; init; }

    public double? LiveUp { get; init; }

    public int? LiveFills { get; init; }

    // On the operator's ruling of 2026-11-15 on the shapes a live book's record: its mean month at the exit it trades, in
    // percentage points over what it is held against, and the months it is over; none for any other setup.
    // see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen
    public double? Points { get; init; }

    public int? Months { get; init; }

    // On the operator's decision of 2026-11-18 the correction to the history the record is read over, drawn beneath the figure
    // for a month after its day with the trades it added and removed under the record's rule; none at any other time.
    // see: A record the history was corrected under says for a month how many of its rule's trades the correction added and removed, or that none changed
    public RecordCorrection? Correction { get; init; }

    // From the operator's order of 2026-11-24, item 5, the long test's figure for the rule on the index over its years to 2018:
    // the live rule's mean result per $1 risked against its benchmark and its trades, from the newest per-rule run over the long
    // history that followed a build of the long ledger through the 24.19 correction; none until one has, the box then saying
    // the long test is being rebuilt.
    // see: A price family's record box draws the long test's years to 2018 beside its record from 2019, the long box saying it is being rebuilt until the long ledger is
    public double? LongEdge { get; init; }

    public int? LongPicks { get; init; }

    // The day the corrections to the long history's reader landed, on or after which a build of the long ledger counts as
    // built through them.
    public static DateOnly LongRebuiltOn => EquityBrief.Core.History.LongLedger.RebuiltOn;

    // A price family's record, of a figure or of too few picks, which the box draws in its two periods side by side.
    public bool Periods => BookLine is null && ReachesBack is null && EdgePerPick is not null;

    // A book's months rounding to nothing, said as about the same.
    public bool Same => Points is { } points && Math.Round(Math.Abs(points), 2) == 0;

    // A record of a figure: an edge over at least the picks a record needs.
    public bool Measured => ReachesBack is null && EdgePerPick is not null && Picks >= EquityBrief.Core.Cards.TakenWalk.RecordMinimum;

    public bool Made => (Measured && EdgePerPick > 0) || (Points > 0 && !Same);

    public bool Lost => (Measured && EdgePerPick <= 0) || (Points < 0 && !Same);

    // A record of an edge over fewer picks than a record needs, drawn as its count against the minimum alone.
    public bool Short => ReachesBack is null && EdgePerPick is not null && Picks is { } picks && picks < EquityBrief.Core.Cards.TakenWalk.RecordMinimum;

    // What the record says, as the page marks it.
    public string State => Made ? "made" : Lost ? "lost" : Same ? "same" : Short ? "short" : ReachesBack is not null ? "none" : "unread";

    // What a book is held against, in the operator's words: each sector's 10 largest stocks for the heavyweights, the index's
    // stocks for the others, each in equal amounts.
    public string HeldAgainst => Family == EquityBrief.Core.Families.HeavyweightRule.Name ? "each sector's 10 largest stocks" : "the index's stocks";

    // The book's box line, on the operator's ruling of 2026-11-15 on the shapes; none for any other setup.
    public string? BookLine => Points is not { } points
        ? null
        : Same
            ? FormattableString.Invariant($"From {From} to {Through}, this book made about the same as holding {HeldAgainst} in equal amounts.")
            : FormattableString.Invariant($"From {From} to {Through}, this book made {Math.Abs(points):0.00} percentage points a month {(points < 0 ? "less" : "more")} than holding {HeldAgainst} in equal amounts, about {Math.Abs(points) * 12:0.0}% a year.");

    // The setups whose filings the test of the buy and sell points cannot read, none of them selling at a price set in advance.
    public static IReadOnlyList<string> FilingFamilies { get; } =
    [
        EquityBrief.Core.Families.ImprovingRule.Name,
        EquityBrief.Core.Families.FundamentalsRule.Name,
        EquityBrief.Core.Families.HeavyweightRule.Name,
        EquityBrief.Core.Families.QualityRule.Name,
    ];

    // A filing-based setup's record: the first year 90 in every 100 of the index's members read its score, three learning years
    // before its first test year; none for a price family or an index with no year measured.
    public static SetupLongRecord? Filings(string index, string family) =>
        FilingFamilies.Contains(family) && EquityBrief.Core.Loop.LongTest.Measured.TryGetValue((family, index), out var tested)
            ? new SetupLongRecord(index, family, null, null, EquityBrief.Core.History.LongLedger.StandingFrom.Year, EquityBrief.Core.History.LongLedger.StandingFrom.Year, tested - EquityBrief.Core.History.LongFirstYears.LearningYears)
            : null;
}

// Every setup's record over the long history the store holds, on each index: the price families' newest run of the test of
// the buy and sell points, and each filing-based family's year its filings reach back to.
public sealed record SetupRecords(IReadOnlyList<SetupLongRecord> Records)
{
    public static SetupRecords None { get; } = new([]);

    public SetupLongRecord? Of(string index, string family) =>
        Records.FirstOrDefault(record => record.Index == index && record.Family == family);
}

// A correction to the history the records are read over: its day, what it fixed, and the trades it added and removed under each
// rule it changed any of, by index and family.
public sealed record RecordCorrection(DateOnly On, string Cause, IReadOnlyDictionary<(string Index, string Family), (int Added, int Removed)> Trades);

// From the 22.16 correction of 2026-11-09 a traded plan that buys at a zone: the price it waits for, the trading days it waits,
// tonight's close and, where it sets no target, the trading days after which it sells. No plan buys at a zone before 23.10. From
// the 23.10 correction of 2026-11-10 one whose stock's levels set no price tonight places no buy, its price and stop drawn as none.
// see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
public sealed record ZoneBuy(decimal Price, int Within, decimal Close, int? Sessions = null, bool NoBuy = false)
{
    // From the 23.10 correction of 2026-11-13 the sale the plan was registered with, worked from the price it waits for.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public PlanSaleView? Sale { get; init; }

    // The close of the night the page is drawn for and the night the order was placed, where a page draws an order of an earlier
    // night, whose price that page holds to its own close.
    public decimal? Now { get; init; }

    public DateOnly? PlacedOn { get; init; }

    public decimal LastClose => Now ?? Close;

    // An order in a range, which buys at the next open at its price or under, else waits at that price for its days, and buys nothing
    // where the stock opens under its floor. Every page says it in the words of a book's order.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public bool Ranged { get; init; }

    public decimal? Floor { get; init; }

    public string BuyLabel => Ranged ? MarkRenderer.UpTo : "Buy if it dips to about";

    // Its last day, counted from the night that placed it. The night that places one names no day but where the news holds it back.
    DateOnly EndsOn(DateOnly? night) => (PlacedOn ?? night) is { } on ? PlanOrderWords.LastDay(on, Within) : DateOnly.MaxValue;

    public string RangeWords(DateOnly? night = null, EquityBrief.Core.OrderNews.OrderNewsSaid? news = null) =>
        BookOrderWords.Buys(Price, Floor, EndsOn(night), PlacedOn is null, heldFirst: false, news);

    // How long it waits: "within 20 trading days", and for an order of an earlier night "within 20 trading days of 4 Dec"; for one in
    // a range when it buys.
    public string WithinWords => Ranged
        ? BookOrderWords.When(Floor, EndsOn(null), PlacedOn is null, heldFirst: false, news: null)
        : FormattableString.Invariant($"within {Within} trading days") + (PlacedOn is { } on ? FormattableString.Invariant($" of {on:d MMM}") : string.Empty);
}

public sealed partial class MarkRenderer
{
    // What a card says in its plan's place where the plan its rule trades sets no buy price tonight.
    public const string NoBuyTonight = "No buy tonight: the plan its rule trades buys only at a lower price set from the stock's own levels, and tonight those levels set none, so there is no trade.";

    // The line beneath a zone plan's prices: tonight's close, the price the buy waits for and for how long, and that no dip is no
    // trade.
    // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
    public static string ZoneWaitLine(ZoneBuy zone) =>
        Formatted($"Tonight's close was ${zone.LastClose:N2}. ")
        + (zone.Ranged ? zone.RangeWords() : Formatted($"The buy waits for the price to dip to about ${zone.Price:N2} {zone.WithinWords}; if it never does, there is no trade."));

    // The line beneath the box of an order in a range, whose stop and take-profit a card draws at the most it pays.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public static string RangePaysLine(ZoneBuy zone) =>
        Formatted($"The stop and take-profit here are for a buy at ${zone.Price:N2}; both are set again from the price it pays.");

    public const string RecordNote = "The rule's record over every stock it bought, not this stock's chance.";

    // The index a record is on, by its name.
    static string IndexNamed(string index) => Universes.ByCode(index)?.Name ?? index;

    // A dollar figure of a record, its sign left to the words around it.
    static string RecordDollars(double edge) => "$" + Math.Abs(edge).ToString("0.00", CultureInfo.InvariantCulture);

    // Whether a record holds nothing to draw: unread, or holding no figure where the older results were taken off, the page then
    // saying once when new ones come and not why this setup's filings hold none.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    static bool Unread(SetupLongRecord? record) =>
        record is null || record.State == "unread" || record.State == "none" && OldResults.WaitsByHand(record.Index);

    // The box beneath a pick's entry check line, headed with the setup and its index: what picks like it made or lost for each
    // dollar risked against the index's other stocks bought the same way, over how many, or that it has no long record yet;
    // and beneath it that this is the rule's record and not the stock's chance. None where the record is unread.
    // see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen
    public static string SetupRecordBox(SetupLongRecord? record)
    {
        if (record is null || Unread(record))
        {
            return string.Empty;
        }

        // From the operator's order of 2026-11-24, item 9, a card standing alone keeps the full box, a price family's record in
        // its two periods.
        // see: A price family's record box draws the long test's years to 2018 beside its record from 2019, the long box saying it is being rebuilt until the long ledger is
        if (record.Periods)
        {
            return PeriodsBox(record, "This setup's record on the " + IndexNamed(record.Index), RecordNote);
        }

        var line = record switch
        {
            { BookLine: { } book } => Escaped(book),
            { Made: true } => Formatted($"From {record.From} to {record.Through}, picks like this made about <b class=\"made\">{Escaped(RecordDollars(record.EdgePerPick!.Value))}</b> more for every $1 risked than buying the index's other stocks the same way, over {record.Picks!.Value.ToString("N0", CultureInfo.InvariantCulture)} picks."),
            { Lost: true } => Formatted($"From {record.From} to {record.Through}, picks like this lost about <b class=\"lost\">{Escaped(RecordDollars(record.EdgePerPick!.Value))}</b> for every $1 risked, compared with buying the index's other stocks the same way, over {record.Picks!.Value.ToString("N0", CultureInfo.InvariantCulture)} picks."),
            { Short: true } => Formatted($"From {record.From} to {record.Through}, {record.Picks!.Value} picks like this, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs."),
            _ => Formatted($"<b class=\"none\">No long record yet:</b> {Escaped(FilingsUntested(record))}"),
        };

        // On the operator's ruling of 2026-11-15 on the review of PR 699 a drift's or a breakout's figure says that its plan's buy
        // price and stop were set partly from the years it reads.
        // see: The drift and the breakout buy only on a pullback to their buy price within 20 trading days, and their record says it reads high
        var high = record is { Made: true } or { Lost: true } && ReadsHigh(record.Family)
            ? Formatted($"<span class=\"rec-sub\" data-reads-high>{Escaped(ReadsHighLine)}</span>")
            : string.Empty;

        return Formatted($"<div class=\"setup-record\" data-record=\"{record.State}\" data-family=\"{Escaped(record.Family)}\" data-index=\"{Escaped(record.Index)}\"><span class=\"rec-h\">{Escaped("This setup's record on the " + IndexNamed(record.Index))}</span><span>{line}</span>{high}{CorrectedLine(record)}<span class=\"rec-sub\">{Escaped(RecordNote)}</span></div>");
    }

    // The long test's years, from the long ledger's first to its last, as the box heads them.
    public static string LongTestYears => FormattableString.Invariant($"{EquityBrief.Core.History.LongLedger.From.Year} to {EquityBrief.Core.History.LongLedger.Through.Year}, the long test");

    // What the long test's box reads until a run over the long ledger built through the 24.19 correction gives its figure.
    public const string BeingRebuilt = "Being rebuilt";

    // The line beneath Home's setup header, in the operator's words.
    public const string HeaderRecordNote = "The rule's record over every stock it bought, not any one stock's chance.";

    // A price family's record in its two periods side by side under the heading given, against buying the index's other stocks
    // the same way: the long test's years to 2018 and the years from 2019, each its figure per $1 risked and its picks; then
    // that its figure reads high where it does, the correction's line and the note given.
    // see: A price family's record box draws the long test's years to 2018 beside its record from 2019, the long box saying it is being rebuilt until the long ledger is
    public static string PeriodsBox(SetupLongRecord record, string heading, string note)
    {
        var high = record is { Made: true } or { Lost: true } && ReadsHigh(record.Family)
            ? Formatted($"<span class=\"rec-sub\" data-reads-high>{Escaped(ReadsHighLine)}</span>")
            : string.Empty;
        var longer = record.LongEdge is { } edge && record.LongPicks is { } picks ? PeriodWords(edge, picks) : Formatted($"<b class=\"none\">{OldResults.NoneYetSaid(BeingRebuilt)}</b>");

        return Formatted($"<div class=\"setup-record\" data-record=\"{record.State}\" data-family=\"{Escaped(record.Family)}\" data-index=\"{Escaped(record.Index)}\" data-periods><span class=\"rec-h\">{Escaped(heading)}</span>")
            + Formatted($"<div class=\"rec-periods\"><div class=\"rec-period\" data-period=\"long\" data-long=\"{(record.LongEdge is null ? "rebuilt" : "read")}\"><span class=\"rec-ph\">{Escaped(LongTestYears)}</span><span>{longer}</span></div>")
            + Formatted($"<div class=\"rec-period\" data-period=\"standing\"><span class=\"rec-ph\">{record.From} to {record.Through}</span><span>{PeriodWords(record.EdgePerPick!.Value, record.Picks ?? 0)}</span></div></div>")
            + Formatted($"{high}{CorrectedLine(record)}<span class=\"rec-sub\">{Escaped(note)}</span></div>");
    }

    // One period's figure: about how much more or less a pick made for every $1 risked over its picks, or its picks short of
    // the count a record needs.
    public static string PeriodWords(double edge, int picks) =>
        picks < EquityBrief.Core.Cards.TakenWalk.RecordMinimum
            ? Formatted($"{picks.ToString("N0", CultureInfo.InvariantCulture)} picks, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs.")
            : Formatted($"About <b class=\"{(edge > 0 ? "made" : "lost")}\">{Escaped(RecordDollars(edge))}</b> {(edge > 0 ? "more" : "less")} for every $1 risked, over {picks.ToString("N0", CultureInfo.InvariantCulture)} picks.");

    // A card's one line under its setup's header on Home: the record from 2019 in short, and the way up to the header.
    public static string SetupRecordShort(SetupLongRecord? record, string header)
    {
        if (record is null || Unread(record))
        {
            return string.Empty;
        }

        var said = record switch
        {
            { Periods: true, Picks: { } picks, EdgePerPick: { } edge } when picks >= EquityBrief.Core.Cards.TakenWalk.RecordMinimum =>
                FormattableString.Invariant($"Its setup's record: {RecordDollars(edge)} {(edge > 0 ? "more" : "less")} per $1 risked from {record.From}, {picks.ToString("N0", CultureInfo.InvariantCulture)} picks."),
            { Periods: true, Picks: { } picks } => FormattableString.Invariant($"Its setup's record: {picks} picks from {record.From}, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs."),
            _ => "Its setup's record is above.",
        };

        return Formatted($"<p class=\"setup-record-short\" data-record=\"{record?.State ?? "unread"}\">{Escaped(said)} <button type=\"button\" class=\"jump\" data-jump=\"{Escaped(header)}\">See it</button></p>");
    }

    // The corrections to the history the records are read over, the newest last: each one's day, what it fixed in the operator's
    // words, and for each rule whose trades from 2019 it changed, by index and family, the trades it added and removed, counted
    // by comparing the ledgers before and after it. The correction of 18 Nov 2026 is the operator's item 2 of 2026-11-17, the
    // counts its report's of 2026-11-18.
    // see: A record the history was corrected under says for a month how many of its rule's trades the correction added and removed, or that none changed
    public static IReadOnlyList<RecordCorrection> RecordCorrections { get; } =
    [
        new(new(2026, 11, 18), "a fix to how dollar volume was read", new Dictionary<(string Index, string Family), (int Added, int Removed)>
        {
            [("MID", EquityBrief.Core.Families.DipRule.Name)] = (169, 0),
            [("SML", EquityBrief.Core.Families.DipRule.Name)] = (1018, 23),
        }),
    ];

    // Beneath a record's figure for a month after a correction, in the operator's words: the trades it added and removed under the
    // record's rule where it changed any, and that it was checked and changed none otherwise; none outside the month.
    public static string CorrectedLine(SetupLongRecord record)
    {
        if (record.Correction is not { } correction)
        {
            return string.Empty;
        }

        var text = correction.Trades.TryGetValue((record.Index, record.Family), out var changed) && (changed.Added > 0 || changed.Removed > 0)
            ? FormattableString.Invariant($"Corrected on {correction.On:d MMM yyyy}: {changed.Added} {(changed.Added == 1 ? "trade" : "trades")} added, {changed.Removed} removed, from {correction.Cause}.")
            : FormattableString.Invariant($"Checked on {correction.On:d MMM yyyy} after a data correction: no trade changed.");

        return Formatted($"<span class=\"rec-sub\" data-corrected=\"{correction.On.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\">{Escaped(text)}</span>");
    }

    // The line a drift's and a breakout's record box says beneath its figure, in the operator's words.
    public const string ReadsHighLine = "The buy price and stop were set partly from these same years, so this figure reads high.";

    public static bool ReadsHigh(string family) => family is EquityBrief.Core.Families.DriftRule.Name or EquityBrief.Core.Families.BreakoutRule.Name;

    // The line at the foot of a setup's tile on Tonight: what its plan as it stands made or lost for each dollar risked on the
    // index from 2019, or that it has no long record yet; none where the record is unread.
    // see: Each setup's tile on Tonight ends on its record over the long history with its plan as it stands
    public static string TileRecordLine(SetupLongRecord? record)
    {
        if (record is null || Unread(record))
        {
            return string.Empty;
        }

        var line = record switch
        {
            { BookLine: { } book } => Formatted($"{record.From} to {record.Through} on the {Escaped(IndexNamed(record.Index))}, with its exit as it stands: {Escaped(book[(book.IndexOf(", ", StringComparison.Ordinal) + 2)..])}"),
            { Made: true } or { Lost: true } => Formatted($"{record.From} to {record.Through} on the {Escaped(IndexNamed(record.Index))}, with its plan as it stands: <b class=\"{record.State}\">{record.State} {Escaped(RecordDollars(record.EdgePerPick!.Value))}</b> per $1 risked against the index's stocks bought the same way."),
            { Short: true } => Formatted($"{record.From} to {record.Through} on the {Escaped(IndexNamed(record.Index))}: {record.Picks!.Value} picks, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs."),
            _ => Formatted($"<b class=\"none\">No long record yet:</b> {Escaped(FilingsUntestedShort(record))}"),
        };

        return Formatted($"<span class=\"tile-record\" data-record=\"{record.State}\">{line}</span>");
    }

    // From the operator's order of 2026-11-14 why a setup reading filings has no record here from 2019: the walk that gives the
    // other setups theirs replays prices alone, and its filings reach back only so far; its own per-rule test over the long
    // history judges it from its first test year on the index, three learning years after its filings cover the index, on the
    // Improvement loop.
    public static string FilingsUntested(SetupLongRecord record) => FormattableString.Invariant(
        $"the walk that gives the other setups their record from {EquityBrief.Core.History.LongLedger.StandingFrom.Year} replays prices alone, and this setup buys on filings, which reach back only to {record.ReachesBack}. Its own test over the long history judges it from {EquityBrief.Core.Loop.LongTest.FirstTestYear(record.Family, record.Index)}, on the Improvement loop.");

    public static string FilingsUntestedShort(SetupLongRecord record) => FormattableString.Invariant(
        $"the walk from {EquityBrief.Core.History.LongLedger.StandingFrom.Year} replays prices alone, and this setup buys on filings; its own test over the long history judges it from {EquityBrief.Core.Loop.LongTest.FirstTestYear(record.Family, record.Index)}.");
}
