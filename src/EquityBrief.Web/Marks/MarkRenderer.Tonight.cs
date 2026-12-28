using System.Text;
using EquityBrief.Core.Cards;

namespace EquityBrief.Web.Marks;

// What Tonight in one minute reads: the market line, tonight's picks by setup, the trades from earlier nights still open
// with those that sell at the next open, and the stocks one step from qualifying with the link opening them.
public sealed record OneMinuteView(MarketLineView Line, IReadOnlyList<SetupTileView> Tiles, string? PicksHref, DateOnly? Night = null, TradeGroupsView? Groups = null, int? Fundamentals = null)
{
    // The accounts' own trades whose exit fired by the night and which the next open sells, the trades the open count reads;
    // none where no account is read.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    public IReadOnlyList<SellingTradeView>? Selling => (Groups ?? Line.Groups)?.SellingAtOpen;

    // From the operator's order of 2026-11-14 the stocks a setup's rules met again tonight while a trade holds them, each with
    // the setup that matched.
    public IReadOnlyList<(string Ticker, string Family)> HeldAgain { get; init; } = [];

    // From the operator's correction of 2026-11-23 those of them whose earlier order is not yet filled, never said as held.
    public IReadOnlySet<string> NotFilled { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    // From the operator's answers of 2026-11-16 how many of tonight's new picks are bought only if the price dips to the buy price.
    public int OnDip { get; init; }

    // The strategy of each stock its own rule ordered tonight while another trade kept it off the night's list, each one of tonight's
    // new picks.
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    public IReadOnlyList<string> AlsoOrdered { get; init; } = [];

    // Whether a strategy found a pick tonight, listed or ordered by its own rule all the same.
    public bool Found(SetupTileView tile) => tile.Count > 0 || AlsoOrdered.Contains(tile.Family);

    // The strategies whose running settings began after the night, whose older settings' picks and trades no page draws: each
    // sentence that would say there were none counts the settings running now and says so.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public IReadOnlyCollection<string> Newer { get; init; } = [];
}

// One setup in the reader's words: the line its tile states what it looks for in, and the two sentences its card's header
// describes it with.
public sealed record SetupWordsView(string Plain, string About)
{
    // The first sentence of its line: what it looks for, without how it buys.
    public string Looks => Plain.Split(". ")[0].TrimEnd('.') + ".";
}

// Tonight, redesigned from 22.6: every card opens on one sentence built from tonight's numbers saying what it shows, every
// count is a sentence, detail sits behind folds, and the words are the reader's, as section 15.23 lists them.
// see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
public sealed partial class MarkRenderer
{
    // Each setup in the reader's words, by its family's word.
    public const string DriftPlain = "A stock jumps after beating earnings. It is bought only if it pulls back to the buy price within 20 trading days, so most signals are never bought.";

    public const string BreakoutPlain = "A stock breaks above its recent high on heavy volume. It is bought only if it pulls back to the buy price within 20 trading days, so most signals are never bought.";

    public static IReadOnlyDictionary<string, SetupWordsView> SetupWords { get; } = new Dictionary<string, SetupWordsView>(StringComparer.Ordinal)
    {
        [EquityBrief.Core.Families.SetupFamilies.Pullback] = new(
            "A strong stock dips to a price where it has bounced before.",
            "A strong stock in an uptrend dips to a price where it has bounced before, and turns back up. It is sold at its target, at its stop or when its time runs out."),
        // On the operator's ruling of 2026-11-15 on the review of PR 699 the drift's and the breakout's lines say what their plans do.
        // see: The drift and the breakout buy only on a pullback to their buy price within 20 trading days, and their record says it reads high
        [EquityBrief.Core.Families.BreakoutRule.Name] = new(
            BreakoutPlain,
            "A stock closes above its highest price of recent months on heavy volume, after a quiet spell. It is bought only if it pulls back to the buy price within 20 trading days, so most signals are never bought."),
        [EquityBrief.Core.Families.DriftRule.Name] = new(
            DriftPlain,
            "A stock just beat its earnings estimate and jumped on heavy volume. It is bought only if it pulls back to the buy price within 20 trading days, so most signals are never bought."),
        [EquityBrief.Core.Families.FundamentalsRule.Name] = new(
            "A growing, profitable company dips in an uptrend.",
            "A growing, profitable company whose cash backs its earnings, bought when it dips in an uptrend. It buys at the pullback's buy point."),
        [EquityBrief.Core.Families.ImprovingRule.Name] = new(
            EquityBrief.Core.Families.ImprovingRule.Looks,
            EquityBrief.Core.Families.ImprovingRule.Description),
        [EquityBrief.Core.Families.DipRule.Name] = new(
            "A rising stock falls hard for a few days; bought for the bounce.",
            "A stock in a long uptrend falls hard for a few days with no earnings news, bought for the bounce. It is sold within days, once it closes back above its short average."),
        [EquityBrief.Core.Families.HeavyweightRule.Name] = new(
            "Holds the biggest companies beating their sector; reshuffled monthly.",
            "Holds the biggest companies that are beating their own sector over the past year. It is reshuffled on the first trading day of each month. On the S&P 500 a stock is sold there when it stops leading, and on the S&P 400 and 600 when it closes under its 200-day average. " + BookExitSaid),
        [EquityBrief.Core.Families.QualityRule.Name] = new(
            "Holds companies with strong fundamentals at a fair price; reshuffled monthly.",
            "Holds the companies whose filings score strongest on nine checks and whose price over earnings is no higher than its own usual. It is reshuffled on the first trading day of each month, and a stock is sold when it no longer qualifies. " + BookExitSaid),
    };

    // Why a pick is here as a row draws it: the night's stored words in the reader's words, or on the read-only copy what its setup
    // looks for, which carries no reading, window or threshold and nothing of how the setup buys, which one index's rule can do
    // otherwise than another's.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    string WhyWords(string family, string why) =>
        Copying ? WordsOf(family, family).Looks : ReaderWords.Plain(StoredWords(why));

    // A setup's words, its own label's where the list holds none for it.
    public static SetupWordsView WordsOf(string family, string label) =>
        SetupWords.TryGetValue(family, out var words) ? words : new SetupWordsView(label + ".", label + ".");

    // The session whose open a night's picks are bought at, in the reader's words: tomorrow's where the exchange trades the
    // day after the night, that session's weekday where a weekend or a closure comes between, and the next trading day's
    // where the closure table cannot place a day, rather than a guess.
    // see: Tonight names the session its picks are bought at, tomorrow only where the exchange trades the next day
    public static string OpenDay(DateOnly? night)
    {
        if (night is not { } after)
        {
            return "the next trading day's";
        }

        var day = after.AddDays(1);

        try
        {
            while (!EquityBrief.Core.Bars.ExchangeClosures.IsSession(day))
            {
                day = day.AddDays(1);
            }
        }
        catch (InvalidOperationException)
        {
            return "the next trading day's";
        }

        return day == after.AddDays(1) ? "tomorrow's" : day.DayOfWeek + "'s";
    }

    // From the operator's answers of 2026-11-16 the next trading session's name from the calendar, its weekday and never
    // "tomorrow", owned: "Tuesday's"; the next trading day's where the closure table cannot place it.
    public static string NextSessionOwned(DateOnly? night)
    {
        if (night is not { } after)
        {
            return "the next trading day's";
        }

        var day = after.AddDays(1);

        try
        {
            while (!EquityBrief.Core.Bars.ExchangeClosures.IsSession(day))
            {
                day = day.AddDays(1);
            }
        }
        catch (InvalidOperationException)
        {
            return "the next trading day's";
        }

        return day.DayOfWeek + "'s";
    }

    // Whether one of tonight's picks is bought only on a dip: its card's plan waits for a price, or its live rule's own order
    // placed tonight does. One bought in a range buys at the next open and waits for no dip.
    public static bool WaitsForAPrice(BuyPointView point, TradeGroupsView? groups) =>
        point.Pick.Card?.Zone is { } zone ? !zone.Ranged : groups?.PlacedTonight.Contains((point.Family, point.Pick.Row.Ticker)) == true;

    // On the operator's answers of 2026-11-16, item 1a: a count of tonight's new picks to buy, those bought at the next
    // session's open and those bought only if the price dips to the buy price counted apart, in their words; none where
    // neither holds one. A waiting order from an earlier night is in neither.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    public static string? ToBuyCounted(int atOpen, int onDip, DateOnly? night) =>
        (atOpen, onDip) switch
        {
            (0, 0) => null,
            (_, 0) => Counted(atOpen, "stock", "stocks") + " to buy at " + NextSessionOwned(night) + " open",
            (0, _) => FormattableString.Invariant($"{onDip} new, each bought only if its price dips to the buy price"),
            _ => FormattableString.Invariant($"{atOpen} to buy at {NextSessionOwned(night)} open, {onDip} more bought only on a dip"),
        };

    // A count as a sentence says it, one noun and its plural.
    static string Counted(int count, string one, string many) => Formatted($"{count} {(count == 1 ? one : many)}");

    // A whole number as a place in a run, 1st, 2nd, 3rd, 4th and on, 11th to 13th among them.
    static string Ordinal(int number) =>
        number.ToString(Invariant) + ((number % 100) is 11 or 12 or 13 ? "th" : (number % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    // Dollars made for every $100 risked, from an average result in multiples of the risk, signed.
    static string PerHundred(double average) =>
        EquityBrief.Core.SignedFigure.Loss(average * 100, EquityBrief.Core.SignedFigure.Cents);

    // The record of a setup's rule over every stock it bought, as a pick's card read it, in sentences: a record in per
    // cent of the buy, the sector heavyweights', said as each holding's average return.
    // see: A rule's record is drawn under the rule's own heading, beside its reason or on a pick's card and never as the stock's own
    static string RecordSentence(CardRecordView record, string setup)
    {
        var said = FormattableString.Invariant($"From {record.From:yyyy} to {record.Through:yyyy} the {setup.ToLowerInvariant()} made {record.Trades:#,0} {(record.Trades == 1 ? "trade" : "trades")}");

        said += record.Won is { } won ? Formatted($"; {won * 100:0}% reached their target") : string.Empty;
        said += record.Average is not { } average
            ? string.Empty
            : record.Unit == "percent"
                ? Formatted($", and on average each returned {average.ToString("+0.0;-0.0;0.0", Invariant)}% of its buy, after costs")
                : Formatted($", and on average it made about {PerHundred(average)} for every $100 risked, after costs");
        said += ".";
        said += record.MedianSessions is { } held ? Formatted($" A trade was usually over in {held} trading {(held == 1 ? "day" : "days")}.") : string.Empty;

        return Formatted($"<p class=\"record-said\" data-trades=\"{record.Trades}\" data-won=\"{(record.Won is { } share ? share.ToString("R", Invariant) : "none")}\" data-average=\"{(record.Average is { } mean ? mean.ToString("R", Invariant) : "none")}\">{WithSignedFigures(said)}</p>");
    }

    // What a fixed card's search stated over the history its settings were tested on, in one sentence.
    static string FrozenRecordSaid(FrozenSweepView frozen)
    {
        var figures = frozen.Figures;
        var years = figures.YearEdges.Count;
        var above = EquityBrief.Core.Sweep.SweepLine.YearsAbove(figures);

        return frozen.Points
            ? Formatted($"Over the history its settings were tested on, its {figures.Trades:#,0} holdings came to {(figures.Edge is { } points ? (points * 100).ToString("+0.00;-0.00;0.00", Invariant) + " percentage points against the same companies by size" : "no stated result")}, ahead in {above} of the {years} years.")
            : Formatted($"Over the history its settings were tested on, its {figures.Trades:#,0} trades made about {(figures.Edge is { } risks ? PerHundred(risks) : "nothing stated")} for every $100 risked beyond the same plan on every stock, after costs, and came out ahead in {above} of the {years} years.");
    }

    // A share as a whole per cent with one place, as the page reads it.
    static string Percent(double share) => (share * 100).ToString("0.#", Invariant) + "%";

    // Tonight in one minute: four lines, each a bold sentence from tonight's numbers with one line beneath. The first,
    // the market, is the card's summary: whether the market check left the setups open, the share of the index above its
    // 200-day average against the floor with why the check exists and a bar marking the floor, on an S&P 400 or 600 night
    // each setup's own check, and the short-term dip's own setting named. Then tonight's picks and the setups they came
    // from, the trades from earlier nights still open with those that ended tonight, and the stocks one step from
    // qualifying, linking to them. The market line keeps every figure it states whole on its element.
    public string OneMinute(OneMinuteView view)
    {
        var line = view.Line;
        var body = new StringBuilder();

        body.Append(Invariant, $"<div class=\"one-minute\" data-picks=\"{line.BuyPoints}\" data-open-trades=\"{line.OpenTrades}\" data-ended=\"{view.Selling?.Count.ToString(Invariant) ?? "none"}\" data-one-step=\"{(line.CloseRead ? line.Close.ToString(Invariant) : "none")}\">");

        // The market, the card's summary.
        body.Append("<div class=\"minute-line\" data-line=\"market\" data-summary>");
        body.Append(MarketLine(line));
        body.Append(MarketBar(line));
        body.Append("</div>");

        var (picks, said) = PicksWords(view);

        body.Append(Invariant, $"<div class=\"minute-line\" data-line=\"picks\"><p class=\"minute-head\"><b>{Escaped(picks)}</b></p><p class=\"minute-said\">{Escaped(said)}</p></div>");

        var (open, why) = OpenWords(view);
        var paper = OpenLinks(view);

        body.Append(Invariant, $"<div class=\"minute-line\" data-line=\"open\"><p class=\"minute-head\"><b>{Escaped(open)} {why}</b></p><p class=\"minute-said\">{paper}</p></div>");

        // The orders earlier nights placed still waiting for their price, a group of their own, in none of the counts above,
        // drawn as Home draws them.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        if ((view.Groups ?? line.Groups) is { } waiting && (waiting.StillWaitingOrders.Count > 0 || waiting.BoughtTodayOrders.Count > 0 || waiting.LeftOrders.Count > 0))
        {
            // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
            body.Append(Invariant, $"<div class=\"minute-line\" data-line=\"still-waiting\">{BoughtGroup(waiting.BoughtTodayOrders, line.Index, view.Night, plain: Copying)}{WaitingCarousel(waiting.StillWaitingOrders, line.Index, view.Night, waiting.LeftOrders, plain: Copying)}</div>");
        }

        body.Append(OneStepLine(line));
        body.Append("</div>");

        return body.ToString();
    }

    // The way to the open trades, on Paper trading's Accounts.
    public static string OpenLinks(OneMinuteView view)
    {
        var line = view.Line;

        return Formatted($"See them on <a href=\"{App.SinglePageApp.PaperAccountsRoute}{(line.Universe is { } chosen ? "?universe=" + Uri.EscapeDataString(chosen) : string.Empty)}\">Paper trading's Accounts</a>");
    }

    // The open trades in a sentence beneath the tiles, with the way to them; those that ended tonight stand on the tile.
    public static string OpenLine(OneMinuteView view)
    {
        var (open, _) = OpenWords(view);

        return Formatted($"<p class=\"tn-open\" data-line=\"open\">{Escaped(open)} {OpenLinks(view)}</p>");
    }

    // How many setups found a pick tonight, in a sentence: of those whose running settings had begun by the night where some began
    // later, and nothing where none had.
    public static string FindingWords(int finding, int setups, int newer = 0)
    {
        var begun = setups - newer;
        var already = newer == 0 ? string.Empty : " already on today's settings";

        return begun switch
        {
            <= 0 => string.Empty,
            1 when newer > 0 => Formatted($"The one setup{already} found {(finding == 0 ? "no" : "a")} pick tonight."),
            _ => finding == 0
                ? Formatted($"None of the {begun} setups{already} found a pick tonight.")
                : Formatted($"{finding} of the {begun} setups{already} found {(finding == 1 ? "a pick" : "picks")} tonight."),
        };
    }

    // The setups that found nothing tonight, or the stocks met again, as the one-minute card's line beneath the picks said it.
    public static string QuietWords(OneMinuteView view) => PicksWords(view).Said;

    // The words the page's fold holds, the read-only copy's leaving out a variant and a stock one step short, which it draws
    // none of.
    (string Term, string Meaning)[] WordsOf(DateOnly night, string universe) =>
        [.. TonightWords(night, universe).Where(word => !Copying || word.Term is not ("Variant" or "One step short"))];

    public int WordsCount(DateOnly night, string universe) => WordsOf(night, universe).Length;

    // The stocks one step from qualifying in a sentence, which the read-only copy draws none of; those of the settings running now
    // where a strategy's began after the night.
    public string OneStepLine(MarketLineView line, bool newer = false)
    {
        if (Copying)
        {
            return string.Empty;
        }

        if (!line.CloseRead)
        {
            return "<div class=\"minute-line\" data-line=\"one-step\"><p class=\"minute-head\"><b>Which stocks are one step from qualifying is not read tonight.</b></p><p class=\"minute-said\">This index's night stores only the first step each stock missed.</p></div>";
        }

        var near = line.Close == 0
            ? newer ? "No stock is one step from qualifying by the settings running now." : "No stock is one step from qualifying."
            : line.Close == 1 ? "1 stock is one step from qualifying." : Formatted($"{line.Close} stocks are one step from qualifying.");
        var see = line.Close > 0 && line.CloseHref is { } href
            ? Formatted($" <a class=\"close-open\" href=\"{Escaped(href)}\">See which, and the step each is missing</a>")
            : string.Empty;

        var beneath = (line.Close > 0 ? "They could become picks in the next few nights." : newer ? string.Empty : "None is close tonight.") + see;

        return Formatted($"<div class=\"minute-line\" data-line=\"one-step\"><p class=\"minute-head\"><b>{Escaped(near)}</b></p>{(beneath.Length == 0 ? string.Empty : Formatted($"<p class=\"minute-said\">{beneath}</p>"))}</div>");
    }

    // Tonight's new picks in a sentence, and beneath it the setups that found nothing or the stocks met again.
    static (string Picks, string Said) PicksWords(OneMinuteView view)
    {
        var line = view.Line;

        // Tonight's picks and the setups they came from.
        var listing = view.Tiles.Where(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name && view.Found(tile)).Select(tile => FamilyName(tile.Family)).ToList();
        var setups = view.Tiles.Count(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name) + (view.Fundamentals is null ? 0 : 1);

        if (view.Fundamentals > 0)
        {
            listing.Add(FamilyName(EquityBrief.Core.Families.ImprovingRule.Name));
        }

        var from = listing.Count switch
        {
            0 => string.Empty,
            1 => ", all from " + listing[0],
            _ => ", from " + Listed(listing),
        };
        var opens = OpenDay(view.Night);
        var newPicks = line.BuyPoints + (view.Fundamentals ?? 0) + view.AlsoOrdered.Count;
        var reshuffled = (view.Groups ?? line.Groups)?.ToBuyFromReshuffles ?? 0;

        // On the operator's answers of 2026-11-16, item 1a: the picks bought at the next session's open and those bought only on
        // a dip counted apart, the session named from the calendar.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        var onDip = Math.Min(view.OnDip, newPicks);
        var atOpen = newPicks - onDip;
        var picks = (newPicks == 0
            ? "No new picks to buy at " + opens + " open" + (view.Newer.Count == 0 ? string.Empty : " from the settings running now") + "."
            : onDip == 0
                ? Counted(newPicks, "new pick", "new picks") + " to buy at " + opens + " open" + from + "."
                : atOpen == 0
                    ? Counted(onDip, "new pick", "new picks") + ", each bought only if its price dips to the buy price" + from + "."
                    : Counted(atOpen, "new pick", "new picks") + " to buy at " + opens + " open, " + Formatted($"{onDip} more bought only on a dip") + from + ".")
            + (reshuffled == 0 ? string.Empty : Formatted($" The monthly books' reshuffle adds {reshuffled} more."));

        // From the operator's order of 2026-11-14 the line beneath in their words: on a night with picks the setups that found
        // nothing named; on one without, a stock its setup's rules met again while held named with where its card is, or that
        // no stock met all the rules of any setup.
        // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
        var quietSetups = view.Tiles
            .Where(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name && tile.Family != EquityBrief.Core.Families.QualityRule.Name && !view.Found(tile) && !view.Newer.Contains(tile.Family))
            .Select(tile => FamilyName(tile.Family))
            .ToList();
        var said = newPicks > 0
            ? quietSetups.Count == 0
                ? view.Newer.Count == 0 ? "Every setup found something new tonight." : string.Empty
                : Listed(quietSetups) + " found nothing tonight."
            : view.HeldAgain.Count > 0
                ? "No new picks. " + string.Join(" ", view.HeldAgain.Select(held => FormattableString.Invariant($"{held.Ticker} met the {FamilyName(held.Family)} rules again but {(view.NotFilled.Contains(held.Ticker) ? "its earlier order has not been filled" : "is already held")}; its card is below.")))
                : view.Newer.Count > 0
                    ? string.Empty
                    : line.Passed is 0
                        ? Formatted($"No {line.Index} stock met all the rules of any of the {setups} setups tonight.")
                        : "No setup found anything new.";

        return (picks, said);
    }

    // The trades from earlier nights still open in a sentence, and those that sell at the next open with why, its names marked.
    static (string Open, string Why) OpenWords(OneMinuteView view)
    {
        var line = view.Line;
        var opens = OpenDay(view.Night);

        // The system's trades still open on the index, every setup's live or provisional rule under any version, how many of
        // them the current rules bought since they started, and those that ended tonight, each named, selling at the next
        // session's open, in the operator's words of 2026-11-14.
        // see: Every count of trades names its group and one function works the four groups
        var open = (view.Groups ?? line.Groups) is { } groups
            ? groups.OpenLine(line.Index)
            : line.OpenTrades == 0
                ? "No trade from an earlier night is still open."
                : Counted(line.OpenTrades, "trade from an earlier night is still open.", "trades from earlier nights are still open.");
        var why = view.Selling is { Count: > 0 } selling ? SellingWords(selling, opens) : view.Newer.Count == 0 ? "None ended tonight." : "None of them ended tonight.";

        return view.Newer.Count == 0 ? (open, why) : (open + " Older settings' trades are not counted.", "Bought by the settings running now. " + why);
    }

    // From the operator's order of 2026-11-26 Tonight's five tiles at a glance, each a sentence and one press: the market check
    // with its gauge, tonight's new ideas, the orders waiting to buy, the open trades, each opening its group of the plans, and
    // the last five trading days, opening Paper trading's tab.
    // see: Tonight lists every plan the rules hold on the night in one place, each at its own address in one design
    public string Glance(OneMinuteView view, int newIdeas, IReadOnlyList<PlanEntryView> plans, string recentHref)
    {
        var line = view.Line;
        var groups = view.Groups ?? line.Groups;
        var body = new StringBuilder(Formatted($"<section class=\"tn-glance\" aria-label=\"Tonight at a glance\" data-card=\"one-minute\" data-picks=\"{line.BuyPoints}\" data-open-trades=\"{line.OpenTrades}\" data-ended=\"{view.Selling?.Count.ToString(Invariant) ?? "none"}\" data-one-step=\"{(line.CloseRead ? line.Close.ToString(Invariant) : "none")}\">"));
        var share = line.Breadth is { } breadth && line.Floor is { } floor
            ? Formatted($"{Percent(breadth)} of stocks above their 200-day average; the rules need {Percent(floor)}.")
            : "Each setup reads its own market check; their states are under the markets.";

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-scroll=\"mk\" data-glance=\"market\" data-open=\"{Flag(line.Open)}\"><span class=\"g-k\">The market check</span><span class=\"g-v {(line.Open ? "ok" : "no")}\">{(line.Open ? "Healthy: the rules buy" : "Weak: no new pick of the rules it closed")}</span>{GlanceGauge(line)}<span class=\"g-s\">{Escaped(share)}</span></button>");

        // Beside each count of orders to buy, how many of them the news of the next morning holds back.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        string HeldBackOf(string group, int of) =>
            EquityBrief.Core.OrderNews.HeldWords.OfThem(plans.Where(plan => plan.Group == group).Select(plan => plan.News), of) is { } held ? " " + held : string.Empty;

        var (picks, _) = PicksWords(view);

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-ld-list=\"{PlanEntryView.New}\" data-glance=\"new\"><span class=\"g-k\">New ideas</span><span class=\"g-v\">{newIdeas}</span><span class=\"g-s\">{Escaped(picks + HeldBackOf(PlanEntryView.New, newIdeas))}</span></button>");

        // A book's order on its second morning may already stand at the most it pays or under it, with nothing left to fall.
        var waiting = plans.Where(plan => plan.Group == PlanEntryView.Waiting).ToArray();
        decimal[] gaps = [.. waiting.Select(plan => plan.Gap).OfType<decimal>()];
        var there = gaps.Count(gap => gap <= 0m);
        var waits = waiting.Length == 0
            ? view.Newer.Count == 0 ? "No order from an earlier night waits for its price." : "No order of the settings running now waits for its price."
            : "Orders from earlier nights."
                + (there > 0 ? Formatted($" {there} of them {(there == 1 ? "stands" : "stand")} at or below {(there == 1 ? "its" : "their")} buy price now.")
                    : gaps.Length > 0 ? Formatted($" The nearest needs to fall {gaps.Min() * 100:0.0}% from its last close to reach its buy price.") : string.Empty)
                + HeldBackOf(PlanEntryView.Waiting, waiting.Length);

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-ld-list=\"{PlanEntryView.Waiting}\" data-glance=\"waiting\"><span class=\"g-k\">Waiting to buy</span><span class=\"g-v\">{waiting.Length}</span><span class=\"g-s\">{Escaped(waits)}</span></button>");

        var (_, why) = OpenWords(view);
        var again = plans.Count(plan => plan.Group == PlanEntryView.Held);

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-ld-list=\"{PlanEntryView.Held}\" data-glance=\"open\"><span class=\"g-k\">Open trades</span><span class=\"g-v\">{groups?.System.Open ?? line.OpenTrades}</span><span class=\"g-s\">{why}{Escaped(again == 0 ? string.Empty : " " + Counted(again, "met the rules again.", "met the rules again."))}</span></button>");

        var left = groups?.LeftOrders ?? [];
        var counts = LeftOrderView.Kinds.ToDictionary(kind => kind, kind => left.Count(row => row.Kind == kind), StringComparer.Ordinal);

        body.Append(Invariant, $"<a class=\"g-tile\" href=\"{Escaped(recentHref)}\" data-glance=\"recent\" data-bought=\"{counts[LeftOrderView.BoughtKind]}\" data-sold=\"{counts[LeftOrderView.SoldKind]}\" data-cancelled=\"{counts[LeftOrderView.CancelledKind]}\" data-not-placed=\"{counts[LeftOrderView.NotPlacedKind]}\"><span class=\"g-k\">Last {LeftOrderView.Sessions} trading days</span><span class=\"g-v\">{counts[LeftOrderView.BoughtKind]} {LeftOrderView.BoughtKind}, {counts[LeftOrderView.SoldKind]} {LeftOrderView.SoldKind}</span><span class=\"g-s\">{counts[LeftOrderView.CancelledKind]} {LeftOrderView.CancelledKind}, {counts[LeftOrderView.NotPlacedKind]} {LeftOrderView.NotPlacedKind}. Listed on Paper trading.</span></a>");

        // On a night the market check closed, what still buys and what does not, as Home says it.
        if (!line.Open)
        {
            body.Append(App.SinglePageApp.StillBuysLine(newIdeas, waiting.Length, [.. plans.Where(plan => plan.Group is PlanEntryView.New or PlanEntryView.Waiting).Select(plan => plan.News)]));
        }

        return body.Append("</section>").ToString();
    }

    // The market tile's gauge: the share above the 200-day average filled, the floor marked; none where either is unread.
    static string GlanceGauge(MarketLineView line) =>
        line.Breadth is { } share && line.Floor is { } floor
            ? Formatted($"<span class=\"g-gauge\" data-share=\"{share.ToString("R", Invariant)}\" data-floor=\"{floor.ToString("R", Invariant)}\"><i class=\"{(line.Open ? "open" : "closed")}\" style=\"width:{(Math.Clamp(share, 0, 1) * 100).ToString("0.#", Invariant)}%\"></i><b style=\"left:{(Math.Clamp(floor, 0, 1) * 100).ToString("0.#", Invariant)}%\"></b></span>")
            : string.Empty;

    // The market check's sentence as the one-minute card states it, each index's setups' own checks among it, beneath the
    // markets.
    public string MarketCheckLine(MarketLineView line) =>
        Formatted($"<div class=\"tn-check\" data-line=\"market\">{MarketLine(line)}{MarketBar(line)}</div>");

    // Why the trades the next open sells are sold, each group's stocks named off the account's own trades: "2 reached their target
    // and sell at Monday's open: TTWO and ROP." Two rules' trades of one stock are each named with their rule, and each name
    // carries the key of its account's trade, which the sweep holds to that account.
    // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
    static string SellingWords(IReadOnlyList<SellingTradeView> selling, string opens)
    {
        var said = new List<string>();

        string Named(SellingTradeView trade) =>
            Formatted($"<span data-selling-of=\"{Escaped(App.SinglePageApp.StateKey(trade.Who, trade.Ticker, trade.Listed))}\">{Escaped(selling.Count(one => one.Ticker == trade.Ticker) > 1 ? Formatted($"{trade.Ticker} ({EquityBrief.Core.Paper.SetupNames.ShortOf(trade.Family)})") : trade.Ticker)}</span>");

        void Add(string kind, string one, string many)
        {
            SellingTradeView[] trades = [.. selling.Where(trade => TradeEndings.Of(trade.Why) == kind)];

            if (trades.Length > 0)
            {
                said.Add(Formatted($"{Escaped(Counted(trades.Length, one + " and sells", many + " and sell"))} at {Escaped(opens)} open: {Listed([.. trades.Select(Named)])}."));
            }
        }

        Add(TradeEndings.TookProfit, "reached its target", "reached their target");
        Add(TradeEndings.Stopped, "hit its stop", "hit their stop");
        Add(TradeEndings.RanOut, "ran out of time", "ran out of time");
        Add(TradeEndings.AnotherWay, "ended by its setup's own exit", "ended by their setups' own exits");

        return string.Join(" ", said);
    }

    // Names joined as a sentence reads them: "A", "A and B", "A, B and C".
    static string Listed(IReadOnlyList<string> names) =>
        names.Count switch
        {
            0 => string.Empty,
            1 => names[0],
            _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
        };

    // The market check's bar: the share of the index above its 200-day average drawn against the floor the setups need,
    // the floor marked; none where the night read no share or no floor.
    static string MarketBar(MarketLineView line)
    {
        if (line.Breadth is not { } share || line.Floor is not { } floor)
        {
            return string.Empty;
        }

        var filled = Math.Clamp(share, 0, 1) * 100;
        var marked = Math.Clamp(floor, 0, 1) * 100;

        return Formatted($"<div class=\"market-bar\"><svg viewBox=\"0 0 100 6\" preserveAspectRatio=\"none\" role=\"img\" aria-label=\"{Escaped(Percent(share))} above their 200-day average; the setups need {Escaped(Percent(floor))}\"><rect class=\"bar-track\" x=\"0\" y=\"1\" width=\"100\" height=\"4\" rx=\"2\"/><rect class=\"bar-fill{(line.Open ? " open" : " closed")}\" x=\"0\" y=\"1\" width=\"{filled.ToString("0.##", Invariant)}\" height=\"4\" rx=\"2\"/><rect class=\"bar-floor\" x=\"{marked.ToString("0.##", Invariant)}\" y=\"0\" width=\"0.6\" height=\"6\"/></svg><p class=\"bar-labels\"><span>0%</span><span>needs {Escaped(Percent(floor))}</span><span>100%</span></p></div>");
    }

    // The six setups: a tile each, its name, whether it is live and since when or not yet tested, a line on what it looks
    // for, and tonight's line, opening the setup's card.
    public string SixSetups(IReadOnlyList<SetupTileView> tiles, IReadOnlyDictionary<string, DateOnly?> liveSince, IReadOnlyDictionary<string, string> tonight, IReadOnlyDictionary<string, DateOnly?>? firstLive = null)
    {
        var body = new StringBuilder();
        var setups = tiles.Count;
        var finding = tiles.Count(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name && tile.Family != EquityBrief.Core.Families.QualityRule.Name && tile.Count > 0);
        var summary = finding == 0
            ? Formatted($"None of the {setups} setups found a pick tonight; each tile says how close it came.")
            : Formatted($"{finding} of the {setups} setups found {(finding == 1 ? "a pick" : "picks")} tonight; each tile says what it looks for.");

        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>{Escaped(summary)}</p>");
        body.Append(Invariant, $"<nav class=\"setup-tiles\" aria-label=\"Tonight's setups\" data-tiles=\"{tiles.Count}\">");

        foreach (var tile in tiles)
        {
            var words = WordsOf(tile.Family, tile.Label);
            var since = liveSince.GetValueOrDefault(tile.Family);
            var first = since is null ? null : firstLive?.GetValueOrDefault(tile.Family) ?? since;
            var badge = first is { } live ? FormattableString.Invariant($"First ran {live:d MMM yyyy}") : "Not yet tested";
            var version = since is { } registered && first != since ? FormattableString.Invariant($"<span class=\"tile-version\">{RevisionTags.RunningThen(tile.Family, registered)}; earlier revisions' trades kept.</span>") : string.Empty;

            body.Append(Invariant, $"<button type=\"button\" class=\"setup-tile fam-edge\" data-family=\"{Escaped(tile.Family)}\" data-card=\"{Escaped(tile.Family)}\" data-count=\"{tile.Count}\" data-state=\"{Escaped(tile.State)}\">");
            body.Append(Invariant, $"<span class=\"tile-top\">{FamilyMark(tile.Family)}<span class=\"status-pill {(since is null ? "provisional" : "live")}\">{Escaped(badge)}</span></span>");
            body.Append(version);
            body.Append(Invariant, $"<span class=\"tile-plain\">{Escaped(words.Plain)}</span>");
            body.Append(Invariant, $"<span class=\"tile-tonight\">{Escaped(tonight.GetValueOrDefault(tile.Family) ?? tile.State)}</span>{(tile.Quiet is { } quiet ? Formatted($"<span class=\"tile-quiet\">{Escaped(quiet)}</span>") : string.Empty)}{TileRecordLine(tile.LongRecord)}</button>");
        }

        body.Append("</nav>");

        return body.ToString();
    }

    // What each column of tomorrow's buys holds, in the order the columns are drawn.
    public static IReadOnlyList<(string Heading, string Says)> TomorrowHeadings =>
    [
        ("Stock", "The ticker opens the stock's chart. Open plan opens the pick's own plan beneath the row; Report opens its written report, or asks for one where none is written."),
        ("Setup", "The setup that picked the stock tonight."),
        ("Why it qualified", "What the stock did that its setup buys, from the figures the night stored."),
        ("The business", "How the company's reported quarters read: improving, steady or getting worse, with what its numbers say under the pointer. It removes no pick."),
        ("Buy about", "Tonight's close. The pick is bought at the next trading day's open."),
        ("Stop", "A close below it sells the trade at a loss, at the next day's open."),
        ("Target", "A close at or above it sells the trade at a gain, at the next day's open. A breakout has a stop that rises with the price and no target" + (DipStopped ? "." : "; the short-term dip names its exit.")),
        ("Risk $1 to make", "How far the target is against the stop: $2.00 means the target is twice as far away as the stop. It is a fact about the chart and not a chance of anything."),
        ("News, 30 days", "The stories of the last 30 days the labeller read as good or bad for the company."),
    ];

    // Every buy on the index in the order the page draws its setups: the setups' buy points, the Fundamentals family's buys
    // in its slot after the drift's and before the dip's, the dip's, then the monthly books', each set in its own order.
    // see: Tonight's buys name every buy on the index, a book's buy drawn with its stop and take-profit where its card placed them
    public static IReadOnlyList<(BuyPointView? Point, PlanlessBuyView? Planless)> BuysInOrder(IReadOnlyList<BuyPointView> points, IReadOnlyList<PlanlessBuyView> planless) =>
    [
        .. points.Where(point => point.Family != EquityBrief.Core.Families.DipRule.Name).Select(point => ((BuyPointView?)point, (PlanlessBuyView?)null)),
        .. planless.Where(buy => buy.Family == EquityBrief.Core.Families.ImprovingRule.Name).Select(buy => ((BuyPointView?)null, (PlanlessBuyView?)buy)),
        .. points.Where(point => point.Family == EquityBrief.Core.Families.DipRule.Name).Select(point => ((BuyPointView?)point, (PlanlessBuyView?)null)),
        .. planless.Where(buy => buy.Family != EquityBrief.Core.Families.ImprovingRule.Name).Select(buy => ((BuyPointView?)null, (PlanlessBuyView?)buy)),
    ];

    // What a buy no plan sells shows in its stop's and target's place: the Fundamentals family's filings, a book's reshuffle.
    public const string SellsOnFilings = "Sells when its filings weaken";

    public static string SellsAtAReshuffle { get; } = "Sells when " + new EquityBrief.Core.Paper.BookSales().When;

    // Tomorrow's buys: one table across every setup, each row whose night wrote its pick's card folding the card beneath it
    // with, where the page hands one, the stock's entry and exit plan drawn inside it beneath its setup's own plan, closed
    // until a press on the row or its Open plan opens it, the row the link names open; a buy no plan sells drawn as a row
    // saying how it sells and linking to its row on its own card; and one line on how to read it.
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    public string TomorrowsBuys(IReadOnlyList<BuyPointView> points, string? open, IReadOnlyDictionary<string, string>? links = null, IReadOnlyDictionary<string, string>? plans = null, DateOnly? night = null, IReadOnlyList<PlanlessBuyView>? planless = null, TradeGroupsView? groups = null)
    {
        var body = new StringBuilder();
        var opens = OpenDay(night);
        var rows = BuysInOrder(points, planless ?? []);

        // One count across the pages, the new picks, every buy a row of the table and the monthly books' reshuffle said apart.
        // see: Every count of trades names its group and one function works the four groups
        var reshuffled = rows.Count(row => row.Planless is { } buy && buy.Family != EquityBrief.Core.Families.ImprovingRule.Name);
        var picked = rows.Count - reshuffled;

        // On the operator's answers of 2026-11-16, item 1a: the picks bought at the next session's open and those bought only on
        // a dip counted apart, the session named from the calendar.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        var onDip = rows.Count(row => row.Point is { } point && WaitsForAPrice(point, groups));
        var atOpen = picked - onDip;
        var summary = (picked == 0
                ? "No stock to buy at " + opens + " open: no setup picked one tonight."
                : onDip == 0
                    ? Counted(picked, "stock", "stocks") + " to buy at " + opens + " open, at whatever price each opens."
                    : atOpen == 0
                        ? Formatted($"{onDip} new, each bought only if its price dips to the buy price.")
                        : Formatted($"{atOpen} to buy at {opens} open, at whatever price each opens, {onDip} more bought only on a dip."))
            + (reshuffled == 0 ? string.Empty : Formatted($" The monthly books' reshuffle adds {reshuffled} more, each a row below."));

        body.Append(Invariant, $"<p class=\"card-summary\" data-summary data-buy-points=\"{rows.Count}\">{Escaped(summary)}</p>");

        if (rows.Count == 0)
        {
            return body.ToString();
        }

        body.Append(Invariant, $"<div class=\"tbl-wrap opens-rows\"><table class=\"list-table buy-points\" data-rows=\"{rows.Count}\"><thead><tr>");

        foreach (var (heading, says) in TomorrowHeadings)
        {
            body.Append(TippedHeading(heading, says, heading is "Buy about" or "Stop" or "Target" or "Risk $1 to make" ? "r" : null));
        }

        body.Append("</tr></thead><tbody>");

        foreach (var ((drawn, buy), number) in rows.Select((row, at) => (row, at + 1)))
        {
            if (buy is not null)
            {
                body.Append(PlanlessRow(buy, number));
                continue;
            }

            var point = drawn!;
            var pick = point.Pick;
            var row = pick.Row;
            var folds = pick.Card is not null;
            var fold = FoldId(point.Family, row.Ticker);
            var opened = folds && string.Equals(row.Ticker, open, StringComparison.Ordinal);

            body.Append(Invariant, $"<tr data-ticker=\"{Escaped(row.Ticker)}\" data-family=\"{Escaped(point.Family)}\" data-place=\"{number}\"{(folds ? Formatted($" data-fold=\"{Escaped(fold)}\"") : string.Empty)}{(opened ? " class=\"sel\"" : string.Empty)}>");
            body.Append(PickNameCell(pick, (folds ? FoldToggle(fold, opened) : string.Empty) + (links?.GetValueOrDefault(row.Ticker) ?? string.Empty)));
            body.Append(Invariant, $"<td class=\"setup\"><span class=\"tag-stack\">{FamilyMark(point.Family)}{RevisionTags.ForThen(point.Family)}</span></td>");
            body.Append(Invariant, $"<td class=\"why\">{Escaped(WhyWords(point.Family, pick.Why))}</td>");
            body.Append(PickBusinessCell(pick));

            // From the 23.10 correction of 2026-11-13 a pick its live rule's plan buys at a price draws the price it waits for, the
            // stop and the sale that plan was registered with, and what it risks for what that sale aims at.
            // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
            if (pick.Card?.Zone is { NoBuy: false, Sale: { } sale } zone)
            {
                body.Append(PriceCell("buy", zone.Price, null));
                body.Append(PriceCell("stop", pick.Card.Stop, null));
                body.Append(SaleCell(sale));
                body.Append(sale.RewardPerRisk is { } ratio
                    ? Formatted($"<td class=\"r num\" data-reward-to-risk=\"{ratio.ToString(Invariant)}\">${Figures.Ratio(ratio)}</td>")
                    : Formatted($"<td class=\"r num\" data-reward-to-risk=\"none\">{(sale.OnTimeAlone ? "No target: it sells on its time limit" : sale.HoldsToItsLimit ? "No price above tonight's close: it holds to its time limit" : "<span class=\"degraded\">none above the buy</span>")}</td>"));
            }
            else
            {
                body.Append(PriceCell("buy", pick.Buy, null));
                body.Append(PriceCell("stop", pick.Stop, null));

                // From the operator's order of 2026-11-14 the price its plan takes profit at, where its card holds one.
                // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
                body.Append(pick.Card?.TakeProfit is { } taking
                    ? PriceCell("target", taking.Price, null)
                    : PriceCell("target", pick.Target, pick.Trailing ? "rising stop, no target" : pick.Exit is { } exit ? ReaderWords.Plain(exit) : null));
                body.Append(RewardCell(pick));
            }

            body.Append(PickNewsCell(pick));
            body.Append("</tr>");

            if (folds)
            {
                body.Append(Invariant, $"<tr class=\"fold-row\" id=\"{Escaped(fold)}\" data-fold-for=\"{Escaped(row.Ticker)}\"{(opened ? string.Empty : " hidden")}><td colspan=\"{TomorrowHeadings.Count}\"><div class=\"row-open\">{DecisionCard(pick.Card!, pick, linked: true, levels: plans?.GetValueOrDefault(row.Ticker))}</div></td></tr>");
            }
        }

        body.Append("</tbody></table></div>");
        body.Append("<p class=\"buys-read\">The business is how the company's reported quarters read: improving, steady or getting worse. News counts the stories of the last 30 days the labeller read as good or bad for the company. Open a row for its full plan, what could go wrong and how its setup has done. Each pick is bought at ");
        body.Append(opens);
        body.Append(rows.Any(row => row.Planless is { Stop: null })
            ? " open, with its stop and target where tonight's close set them; a Fundamentals buy and a monthly book's set none, and How it sells opens its row on its own card."
            : rows.Any(row => row.Planless is not null)
                ? " open, with its stop and target where tonight's close set them; a Fundamentals buy's and a monthly book's are placed again from the price it is bought at, and How it sells opens its row on its own card."
                : " open, with its stop and target where tonight's close set them.");

        // On the operator's answers of 2026-11-16 a pick whose plan waits for a price is said apart: it is bought only if the price
        // dips to its buy price, never at the open.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        body.Append(onDip == 0 ? "</p>" : onDip == picked
            ? " Tonight's are not: each waits for its price, and is bought only if the price dips to its buy price within its trading days.</p>"
            : " A pick whose plan waits for a price is not: it is bought only if the price dips to its buy price within its trading days.</p>");

        return body.ToString();
    }

    // The target's column of a row whose plan buys at a price: the sale it was registered with in a few words, its target, its
    // staged levels, or what sells it where it names no price above the buy.
    static string SaleCell(PlanSaleView sale)
    {
        var after = Formatted($"{sale.Cap} trading days");

        // On the operator's answer of 2026-11-17 on item 5 a plan staging its sales with a take-profit on half names each part's
        // share of the whole in the order its price is reached.
        if (sale.StagesAndHalves)
        {
            var parts = string.Join(", ", sale.Parts().Select(part => part.Price is { } price ? part.Words + " at " + Figures.Price(price) : part.LastWords + " after " + after));

            return Formatted($"<td class=\"r num plan-target\" data-target=\"staged\" data-sale=\"{Escaped(sale.Kind)}\">{Escaped(parts)}</td>");
        }

        return sale.Kind == EquityBrief.Core.Loop.PlanPoints.StagedSales && sale.Stages.Count > 0
            ? Formatted($"<td class=\"r num plan-target\" data-target=\"staged\" data-sale=\"{Escaped(sale.Kind)}\">{Escaped(PlanSaleView.SharesOf(sale.Stages.Count).Each)} at each of {Escaped(string.Join(", ", sale.Stages.Select(Figures.Price)))}{(sale.TakeProfit is { } rest ? Formatted($", the rest at {Figures.Price(rest.Price)}") : string.Empty)}</td>")
            // From the operator's order of 2026-11-14 the price it takes profit at where its sale names none of its own.
            : sale.TakeProfit is { } taking && (sale.Target is null || sale.OnTimeAlone)
                ? Formatted($"<td class=\"r num plan-target\" data-target=\"{taking.Price.ToString(Invariant)}\" data-sale=\"{Escaped(sale.Kind)}\">{Figures.Price(taking.Price)}</td>")
            : sale.Target is { } target && !sale.OnTimeAlone
                ? Formatted($"<td class=\"r num plan-target\" data-target=\"{target.ToString(Invariant)}\" data-sale=\"{Escaped(sale.Kind)}\">{Figures.Price(target)}</td>")
                : Formatted($"<td class=\"r num plan-target\" data-target=\"none\" data-sale=\"{Escaped(sale.Kind)}\">{Escaped(sale.OnTimeAlone ? "none: sells after " + after : sale.Trail is not null ? "rising stop, no target" : sale.RsiAbove is not null ? "sells on a bounce" : "none above tonight's close: holds for " + after)}</td>");
    }

    // A book's buy, as a row of tomorrow's buys: its stock with the link to its row on its own card, its setup, why it
    // qualified with its entry check's line, its business, tonight's close, its stop, its take-profit and what it risks for
    // what that aims at where its card placed them and how it sells across the stop's and the target's columns where none
    // did, and no news count of its own.
    string PlanlessRow(PlanlessBuyView buy, int number)
    {
        var row = new StringBuilder();

        row.Append(Invariant, $"<tr data-ticker=\"{Escaped(buy.Ticker)}\" data-family=\"{Escaped(buy.Family)}\" data-place=\"{number}\" data-planless>");
        row.Append(Invariant, $"<td class=\"c-nm\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(buy.Ticker)}\">{Escaped(buy.Ticker)}</a> <a class=\"how-sells\" href=\"{buy.Href}\">How it sells</a>{CompanyName.Drawn(buy.Company, "co")}</td>");
        row.Append(Invariant, $"<td class=\"setup\"><span class=\"tag-stack\">{FamilyMark(buy.Family)}{RevisionTags.ForThen(buy.Family)}</span></td>");
        row.Append(Invariant, $"<td class=\"why\">{Escaped(buy.Why)}{EntryCheckLine(buy.EntryCheck, buy.Ticker)}{SetupRecordBox(buy.LongRecord)}</td>");
        row.Append(Invariant, $"<td class=\"business-cell\">{Escaped(buy.Business)}</td>");
        row.Append(PriceCell("buy", buy.Close, null));

        // On the operator's ruling of 2026-11-15 on the review of PR 699 its stop and its take-profit where its card placed them.
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        if (buy is { Stop: { } stop, TakeProfit: { } taking })
        {
            row.Append(PriceCell("stop", stop, null));
            row.Append(PriceCell("target", taking.Price, null));
            row.Append(buy.Close is { } close && close > stop && taking.Price > close
                ? Formatted($"<td class=\"r num\" data-reward-to-risk=\"{((taking.Price - close) / (close - stop)).ToString(Invariant)}\">${Figures.Ratio((taking.Price - close) / (close - stop))}</td>")
                : "<td class=\"r num\" data-reward-to-risk=\"none\"><span class=\"degraded\">none above the buy</span></td>");
        }
        else
        {
            row.Append(Invariant, $"<td class=\"r plan-sells\" colspan=\"2\" data-sells>{Escaped(buy.Sells)}</td>");
            row.Append("<td class=\"r num\" data-reward-to-risk=\"none\"><span class=\"degraded\">no stop or target</span></td>");
        }
        row.Append("<td class=\"news-counts\" data-positive=\"none\" data-negative=\"none\"><span class=\"degraded\">not counted</span></td>");

        return row.Append("</tr>").ToString();
    }

    // The words this page uses, each with what it means on the night drawn: what each card's guide said, in one place at the
    // page's foot. A night before the restart that gave every rule an account, a stop and a take-profit reads as the rules stood,
    // and one before every account was held to one holding a stock leaves that rule out.
    // see: One function states how an account sells and every page states an exit by it
    // see: No account holds one stock twice or places an order for a stock it holds or waits on
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    public static IReadOnlyList<(string Term, string Meaning)> TonightWords(DateOnly night, string universe) =>
    [
        ("Stop", night < RuleFreeze.From
            ? "The price that says the idea was wrong. If the stock closes below it, the trade is sold at the next day's open. The sector heavyweights, quality and fundamentals placed none on this night."
            : "The price that says the idea was wrong. If the stock closes below it, the trade is sold. " + EquityBrief.Core.Paper.HowItSells.EveryAccount),
        ("Target", night < RuleFreeze.From
            ? "The price that says the idea worked. If the stock closes at or above it, the trade is sold at the next day's open. A breakout had none on this night: its stop rose as the price climbed. The sector heavyweights, quality and fundamentals had none either."
            : "The price that says the idea worked. If the stock closes at or above it, the trade is sold, or the part of it its plan names. " + EquityBrief.Core.Paper.HowItSells.EveryAccount),
        ("Risk $1 to make", "How far the target is compared with the stop. $2.50 means the target is 2.5 times as far away as the stop. It is a fact about the chart and not a chance of anything."),
        ("Typical day's move", "How much this stock usually moves in a day. Measuring jumps and distances in these units makes calm and jumpy stocks comparable."),
        ("Running", "The revision whose settings were chosen from years of history and fixed; its record counts only the nights from the day it started running."),
        ("Not yet tested", "Running on starting settings while its history test is done. Its picks count toward nothing yet."),
        ("Revision", "A rule changes only through a new revision, numbered, one running at a time, each with the dates it ran."),
        ("Variant", "The revision running now with one thing changed, traded on paper beside it so the two can be compared fairly. A variant is never tonight's pick."),
        ("One stock, one trade", night < RuleFreeze.From
            ? "A stock already bought on an earlier night is not bought again until that trade ends, across every setup on every index."
            : "Each strategy buys into an account of its own"
                + (night < EquityBrief.Core.Paper.OrderChanges.OneHoldingFrom ? "." : ", and an account never buys a stock it holds or is waiting to buy.")
                + " Another strategy's account may hold the same stock, and its card then says so."
                + (App.Universes.Of(universe) == App.Universes.Large ? " On the S&P 500, Bounce in an uptrend, Breakout and Strong earnings share one list, so a stock one of them holds is not listed by the other two." : string.Empty)
                + (DipStopped ? string.Empty : " Short-term dip lists no stock that Bounce in an uptrend, Breakout or Strong earnings holds or waits to buy, on any index.")),
        ("The business", "How the company's reported quarters read: improving, steady or getting worse, from sales and margins. It orders nothing and removes no pick."),
        ("Quiet night", "A night a setup finds nothing. Each setup shows how long its quiet runs usually last, so a long one stands out."),
        ("One step short", "A stock that passed every step of its setup but one. It is not a pick and is counted as none."),
        ("The market check", "The share of the index's stocks above their 200-day average, against the floor the setups need before they buy." + (DipStopped ? string.Empty : " The short-term dip reads a setting of its own.")),
    ];

    // Whether the operator has stopped the short-term dip, which no sentence of a page names from then on.
    // see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
    static bool DipStopped => EquityBrief.Core.Candidates.StoppedStrategies.Is(EquityBrief.Core.Families.DipRule.Name);

    // The page's words at its foot, as a glossary.
    public string WordsOnThisPage(DateOnly night, string universe)
    {
        var body = new StringBuilder();
        var words = WordsOf(night, universe);

        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>The {words.Length} words this page uses most, each with what it means here.</p>");
        body.Append(Invariant, $"<dl class=\"gloss tonight-words\" {Meanings.Glossary}>");

        foreach (var (term, meaning) in words)
        {
            body.Append(Invariant, $"<div class=\"gloss-row\">{Meanings.Entry(Escaped(term), Escaped(meaning))}</div>");
        }

        body.Append("</dl>");

        return body.ToString();
    }
}
