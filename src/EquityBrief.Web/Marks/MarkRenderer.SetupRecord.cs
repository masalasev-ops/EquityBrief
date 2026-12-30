using System.Globalization;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// A setup's record over past years on an index, as a pick's card, Home and Tonight's tiles draw it, which is the record its rule's
// own page draws: how many trades its long test counts from the first year since 2019 that holds one, and how much more or less each
// made than the stocks the test compares it with, for each dollar risked; a book's months, in points a month.
// see: A card draws its rule's record through the one piece its rule's page reads
public sealed record SetupLongRecord(string Index, string Family, double? Lead, int? Units, int From, int Through)
{
    public static SetupLongRecord Of(string index, PaperLongVerdict own, HeldTradesView? held)
    {
        var standing = EquityBrief.Core.History.LongLedger.StandingFrom.Year;

        return new SetupLongRecord(index, own.Family, own.ChosenLead, own.Why is null ? own.ChosenUnits : null, own.ChosenFrom ?? standing, own.Through ?? standing)
        {
            LongLead = own.NeverSeenLead,
            LongUnits = own.NeverSeenUnits,
            LongFrom = own.NeverSeenFrom,
            NoneBefore = own.NoneBefore,
            Why = own.Why,
            Words = own.Words,
            Held = held,
        };
    }

    // Whether its test counts a book's months and not a rule's trades.
    public bool Book => EquityBrief.Core.Ledger.BookSetups.IsBook(Family);

    // The same of its years to 2018, the first of them holding a trade, and why they hold none where they do.
    public double? LongLead { get; init; }

    public int? LongUnits { get; init; }

    public int? LongFrom { get; init; }

    public string? NoneBefore { get; init; }

    // Why its test did not walk it, none where it did.
    public string? Why { get; init; }

    // The rule in words, as its test stores it.
    public string? Words { get; init; }

    // How the trades counted since 2019 were held, none until the job that follows the monthly run has worked it.
    public HeldTradesView? Held { get; init; }

    // From the 23.10 correction of 2026-11-13 the plan its live rule states, walked over its setups from 2019: its fills' mean
    // move from the fill to the sale as a fraction of the fill, the share that sold above the fill and over how many fills; none
    // before the test has written them.
    // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
    public double? LiveMove { get; init; }

    public double? LiveUp { get; init; }

    public int? LiveFills { get; init; }

    // The newest year that walk read, from 2019.
    public int? LiveThrough { get; init; }

    // On the operator's decision of 2026-11-18 the correction to the history the record is read over, drawn beneath the figure
    // for a month after its day with the trades it added and removed under the record's rule; none at any other time.
    // see: A record the history was corrected under says for a month how many of its rule's trades the correction added and removed, or that none changed
    public RecordCorrection? Correction { get; init; }

    // Its lead as every page rounds it, drawn as nothing either way.
    public bool Same => !Few && Lead is { } lead && LeadWords.Way(lead, Book ? LeadWords.Points : LeadWords.TenthOfACent) == LeadWords.Level;

    // Fewer trades than a record needs, drawn as their count against that many alone; a book's months need none but the first.
    public bool Few => Units is { } units && units < FewestUnits(Book);

    public static int FewestUnits(bool book) => book ? 1 : EquityBrief.Core.Cards.TakenWalk.RecordMinimum;

    public bool Made => !Few && !Same && Lead > 0;

    public bool Lost => !Few && !Same && Lead < 0;

    // What the record says, as the page marks it.
    public string State => Made ? "made" : Lost ? "lost" : Same ? "same" : Few ? "short" : Why is not null ? "none" : "unread";
}

// Every setup's record over past years on each index, each its running rule's own.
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

    // Whether there is no record to draw.
    static bool Unread(SetupLongRecord? record) => record is null || record.State == "unread";

    // The box beneath a pick's entry check line, headed with the setup and its index: its rule's record in its two periods, or why its
    // test did not walk it; and beneath it that this is the rule's record and not the stock's chance. None where there is no record.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public static string SetupRecordBox(SetupLongRecord? record) =>
        record is null || Unread(record) ? string.Empty : PeriodsBox(record, "This setup's record on the " + IndexNamed(record.Index), RecordNote);

    // Years as a period's heading says them, one alone where it starts and ends in it.
    static string YearsSaid(int from, int through) => from >= through ? FormattableString.Invariant($"{through}") : FormattableString.Invariant($"{from} to {through}");

    // What a half of the verdict sums reads while its index's long history is being built again.
    public const string BeingRebuilt = "Being rebuilt";

    // The line beneath Home's setup header, in the operator's words.
    public const string HeaderRecordNote = "The rule's record over every stock it bought, not any one stock's chance.";

    // A record in its two periods side by side under the heading given, its years to 2018 and its years since, each opening on the
    // first year that holds a trade and each in the sentence its rule's page says; then that its figure reads high where it does,
    // the correction's line and the note given. One its test did not walk says why in their place.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public static string PeriodsBox(SetupLongRecord record, string heading, string note)
    {
        var high = record is { Made: true } or { Lost: true } && ReadsHigh(record.Family)
            ? Formatted($"<span class=\"rec-sub\" data-reads-high>{Escaped(ReadsHighLine)}</span>")
            : string.Empty;
        var last = EquityBrief.Core.History.LongLedger.Through.Year;
        var (longYears, longSaid) = record.LongFrom is { } first && record.LongUnits is { } units
            ? (YearsSaid(first, last), PeriodWords(record.Family, units, record.LongLead))
            : (FormattableString.Invariant($"To {last}"), Formatted($"<b class=\"none\">{Escaped(record.NoneBefore ?? "No trade of it before " + (last + 1).ToString(Invariant) + ".")}</b>"));

        return Formatted($"<div class=\"setup-record\" data-record=\"{record.State}\" data-family=\"{Escaped(record.Family)}\" data-index=\"{Escaped(record.Index)}\"{(record.Why is null ? " data-periods" : string.Empty)}><span class=\"rec-h\">{Escaped(heading)}</span>")
            + (record.Why is { } why
                ? Formatted($"<span>{Escaped(Capitalised(why))}.</span>")
                : Formatted($"<div class=\"rec-periods\"><div class=\"rec-period\" data-period=\"long\" data-units=\"{record.LongUnits ?? 0}\"><span class=\"rec-ph\">{Escaped(longYears)}, the long test</span><span>{longSaid}</span></div>")
                    + Formatted($"<div class=\"rec-period\" data-period=\"standing\" data-units=\"{record.Units ?? 0}\"><span class=\"rec-ph\">{Escaped(YearsSaid(record.From, record.Through))}</span><span>{PeriodWords(record.Family, record.Units ?? 0, record.Lead)}</span></div></div>"))
            + Formatted($"{high}{CorrectedLine(record)}<span class=\"rec-sub\">{Escaped(note)}</span></div>");
    }

    // One period's trades and what each made against the stocks its test compares them with, in the words of its rule's own page, its
    // lead marked; a book's with what its months come to over a year; or its trades short of the count a record needs.
    public static string PeriodWords(string family, int units, double? lead)
    {
        var book = EquityBrief.Core.Ledger.BookSetups.IsBook(family);

        if (units < SetupLongRecord.FewestUnits(book))
        {
            return Escaped(book
                ? "It has held no month yet."
                : FormattableString.Invariant($"{units:N0} {(units == 1 ? "trade" : "trades")}, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs."));
        }

        var (counted, made, against) = UnitsParts(family, units, lead, book);
        var level = made.StartsWith(LeadWords.Level, StringComparison.Ordinal);
        var year = book && !level && lead is { } month ? FormattableString.Invariant($" That comes to about {Math.Abs(month) * 12:0.0} points a year.") : string.Empty;

        return Formatted($"{Escaped(counted)}<b class=\"{(level ? "none" : lead > 0 ? "made" : "lost")}\">{Escaped(made)}</b>{Escaped(against)}.{Escaped(year)}");
    }

    // How the trades of a record from its first year on went: how many, the share that sold at their take-profit where any names one
    // and, where no tiles say it, how long one usually lasted. A book's months hold holdings, counted as those. Where the job that
    // reads them has not run since the test, what it waits for.
    public static string HeldSaid(SetupLongRecord record, bool lasted = false)
    {
        if (record.Held is not { } held)
        {
            return "How its trades went is worked by the job that follows each monthly run.";
        }

        var (one, many) = record.Book ? ("holding", "holdings") : ("trade", "trades");
        var counted = FormattableString.Invariant($"{held.Trades:N0} {(held.Trades == 1 ? one : many)}");
        var years = YearsSaid(record.From, record.Through);

        if (held.Trades == 0)
        {
            return Formatted($"It has finished no {one} in {years} yet.");
        }

        var said = held.ReachedTarget is { } reached
            ? Formatted($"Of its {counted} in {years}, {reached * 100:0}% sold at their take-profit.")
            : Formatted($"It finished {counted} in {years}.");

        return said + (lasted && HeldCounted(held) && held.MedianSessions is { } median
            ? Formatted($" A {one} was usually over in {median} trading {(median == 1 ? "day" : "days")}.")
            : string.Empty);
    }

    // Whether enough trades are counted for how long they lasted and how low they went to be drawn.
    static bool HeldCounted(HeldTradesView held) => held.Trades >= EquityBrief.Core.Returns.ReasonVerdict.MinimumResolved;

    // How long the trades of a record usually lasted and how low they typically went, as a card's tiles; under the count those are
    // drawn from, that count alone; none before they are worked and where none has finished.
    static string HeldTiles(SetupLongRecord record)
    {
        if (record.Held is not { Trades: > 0 } held)
        {
            return string.Empty;
        }

        if (!HeldCounted(held))
        {
            var minimum = EquityBrief.Core.Returns.ReasonVerdict.MinimumResolved;

            return Formatted($"<p class=\"degraded\" data-against=\"{minimum}\">How long they lasted and how low they went are drawn once it has {minimum} of them.</p>");
        }

        var lasted = Formatted($" data-median=\"{held.MedianSessions?.ToString(Invariant) ?? "none"}\" data-held=\"{held.EndedWithin?.ToString(Invariant) ?? "none"}\"");
        var lowest = Formatted($" data-worst=\"{held.WorstClose?.ToString("R", Invariant) ?? "none"}\"");

        return "<div class=\"plan-tiles record-tiles\">"
            + PlanTile(
                "held",
                "Usually over in",
                held.MedianSessions is { } median ? Formatted($"{median} trading {(median == 1 ? "day" : "days")}") : "Not read",
                held.EndedWithin is { } by ? Formatted($"{EquityBrief.Core.Cards.CardLines.Share(EquityBrief.Core.Cards.CardSettings.DefaultHeldShare)} over within {by}") : null,
                extra: lasted)
            + (held.WorstClose is { } worst
                ? PlanTile(
                    "worst",
                    "Typical worst close",
                    record.Book ? Formatted($"{worst.ToString("+0.0;-0.0;0.0", Invariant)}% from the buy") : worst < 0 ? Formatted($"{Math.Abs(worst) * 100:0}% of the way to the stop") : "Never below the buy",
                    record.Book ? "the median of each holding's lowest close before it ended" : "the median of each trade's lowest close before it ended",
                    extra: lowest)
                : PlanTile("worst", "Typical worst close", "Not read", null, extra: lowest))
            + "</div>";
    }

    // A card's one line under its setup's header on Home: the record since 2019 in short, and the way up to the header.
    public static string SetupRecordShort(SetupLongRecord? record, string header)
    {
        if (record is null || Unread(record))
        {
            return string.Empty;
        }

        var units = record.Units ?? 0;
        var said = record switch
        {
            { Why: not null } => "Its setup's record is above.",
            { Few: true, Book: true } => "Its setup has held no month yet.",
            { Few: true } => FormattableString.Invariant($"Its setup's record: {units} {(units == 1 ? "trade" : "trades")} from {record.From}, short of the {EquityBrief.Core.Cards.TakenWalk.RecordMinimum} a record needs."),
            { Book: true } => FormattableString.Invariant($"Its setup's record: {LeadWords.Said(true, record.Lead)} from {record.From}, {units:N0} {(units == 1 ? "month" : "months")}."),
            _ => FormattableString.Invariant($"Its setup's record: {UnitsParts(record.Family, units, record.Lead, false).Lead} from {record.From}, {units:N0} trades."),
        };

        return Formatted($"<p class=\"setup-record-short\" data-record=\"{record.State}\">{Escaped(said)} <button type=\"button\" class=\"jump\" data-jump=\"{Escaped(header)}\">See it</button></p>");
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

    // The line at the foot of a setup's tile on Tonight: its record since 2019 on the index in the words its rule's page says, or why
    // its test did not walk it; none where there is no record.
    // see: Each setup's tile on Tonight ends on its record over the long history with its plan as it stands
    public static string TileRecordLine(SetupLongRecord? record) =>
        record is null || Unread(record)
            ? string.Empty
            : Formatted($"<span class=\"tile-record\" data-record=\"{record.State}\">")
                + (record.Why is { } why
                    ? Formatted($"<b class=\"none\">No record yet:</b> {Escaped(why)}.")
                    : Formatted($"{Escaped(YearsSaid(record.From, record.Through))} on the {Escaped(IndexNamed(record.Index))}: {PeriodWords(record.Family, record.Units ?? 0, record.Lead)}"))
                + "</span>";
}
