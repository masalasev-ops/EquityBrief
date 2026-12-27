using System.Text;

namespace EquityBrief.Web.Marks;

// One holding on the sector heavyweights' card: the stock and its company, its sector, the session it was bought on,
// its lead over its sector at the last rebalance that read it, or the words saying why none is drawn, and tonight's close
// beside its 200-session average with whether the book's own rule reads the close as under it.
// see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
public sealed record HeavyweightHoldingCell(
    string Ticker,
    string? Company,
    string Sector,
    DateOnly HeldSince,
    double? Lead,
    DateOnly? LeadOn,
    decimal? Close,
    double? Average200,
    bool Under,
    DecisionCardView? Card = null,
    string? NoLead = null,
    double? SinceBought = null,
    EquityBrief.Core.Families.HeavyweightStanding? Standing = null)
{
    // On the operator's review of PR 699, item 6, the live book's stop and take-profit for this holding, its take-profit saying
    // the rules restart it was added at where it was; not read for a variant's book.
    public bool ExitsRead { get; init; }

    public decimal? Stop { get; init; }

    public TakeProfitView? TakeProfit { get; init; }

    // Whether its account has still to buy it, as the accounts say it; none where the card reads no account's, as a variant's does.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public bool? ToBuy { get; init; }

    // The last morning its news kept its account from it, and what was read of its news for the next.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public DateOnly? HeldOn { get; init; }

    public EquityBrief.Core.OrderNews.OrderNewsSaid? News { get; init; }
}

// The four tiles a heavyweights card opens on: the holdings its account bought, the sectors holding one of the eleven, its return
// since its last rebalance beside the equal-weighted return of the funds of the sectors it holds over the same sessions, and the
// sessions to its next rebalance, each none where it cannot be read.
public sealed record HeavyweightTilesView(int Holdings, int Sectors, int Of, double? BookSince, double? FundsSince, IReadOnlyList<string> Funds, int? SessionsToNext)
{
    // The stocks chosen that its account has still to buy, which the tile counts apart from its holdings.
    public int ToBuy { get; init; }
}

// One sector on a heavyweights card: its name, its fund and the fund's return over the look-back to the night, and for a
// sector holding none, why, read off the book's own rows of its last rebalance. The card's holdings are drawn under the
// sector each was bought in.
public sealed record HeavyweightSectorView(string Sector, string? Fund, double? FundReturn, string? Reason);

// A holding the book ended, as the card names it: the stock, the session it ended on and why.
public sealed record HeavyweightEndedCell(string Ticker, DateOnly EndedOn, string Reason);

// The sector heavyweights' card on a night: the family's words, the sessions its returns are read over, its last
// rebalance on or before the night and the next one, the holdings open at the night's close in sector order, what the
// last rebalance bought, what ended at it or since, why it holds nothing where it holds nothing, the day its live
// rule registered with the variants standing beside it, none where no freeze has registered it, why the month's
// rebalance waits where it has not been read, and what a column's key says, by its heading, where the card's book reads
// that column otherwise than the S&P 500's.
public sealed record HeavyweightCardView(
    string Heading,
    string Eyebrow,
    string Rule,
    int LookBack,
    DateOnly? LastRebalance,
    DateOnly? NextRebalance,
    IReadOnlyList<HeavyweightHoldingCell> Holdings,
    IReadOnlyList<string> Entered,
    IReadOnlyList<HeavyweightEndedCell> Ended,
    string? Empty,
    DateOnly? LiveSince = null,
    int Variants = 0,
    bool SweepFoundNone = false,
    string? Waits = null,
    IReadOnlyDictionary<string, string>? Says = null,
    RuleView? RuleChoice = null,
    HeavyweightTilesView? Tiles = null,
    IReadOnlyList<HeavyweightSectorView>? Sectors = null,
    IReadOnlyList<int>? SweepLost = null,
    FrozenSweepView? Frozen = null)
{
    // The day its settings were fixed, where the figures of the search that found them are left out; none beside Frozen.
    public SettingsFixedView? SettingsFixed { get; init; }

    // On the operator's ruling of 2026-11-16 the book's own exit beside it, a record only; none without a live rule.
    public OwnExitView? OwnExit { get; init; }

    // How the rule the card draws sells beside its stop and its take-profit, as its registration states it.
    public EquityBrief.Core.Paper.BookSales Sales { get; init; } = new();

    // The night drawn where the book's holdings are carried to a later night, whose return since bought is stored for that
    // later night alone; none where they are carried to the night drawn.
    // see: An earlier night's pages draw a monthly book's buys as the stocks it chose that night, and every other holding as held
    public DateOnly? CarriedPast { get; init; }

    // The night drawn, whose next open the stocks still to buy are bought at.
    public DateOnly? Night { get; init; }

    // The stocks the last reshuffle chose that its account's order ended without buying, each with why.
    public IReadOnlyList<(string Ticker, string Why)> NeverBought { get; init; } = [];

    // The stocks chosen that its account has still to buy, which nothing holds yet: those the accounts say, else those chosen on the
    // night drawn.
    // see: Every count of trades names its group and one function works the four groups
    public IReadOnlyList<HeavyweightHoldingCell> ToBuy => [.. Holdings.Where(IsToBuy)];

    public bool IsToBuy(HeavyweightHoldingCell holding) => holding.ToBuy ?? App.SinglePageApp.ChosenOnTheNight(holding.HeldSince, holding.SinceBought, CarriedPast);
}

public sealed partial class MarkRenderer
{
    // The headings of the columns drawing a holding's sector and its lead, whose keys a card may state in its own words.
    public const string SectorHeading = "Sector";

    public const string LeadHeading = "Lead over its sector";

    // What each column of the sector heavyweights' card holds, in the order the columns are drawn.
    public static IReadOnlyList<(string Heading, string Says)> HeavyweightHeadings(EquityBrief.Core.Paper.BookSales sales) =>
    [
        ("#", "The holding's place on the card, the sectors in alphabetical order. The day it was chosen on is under the pointer."),
        ("Stock", "The ticker opens the stock's chart, with the company beneath."),
        (LeadHeading, "How far its return over the year beat its sector fund's when it was last checked, in percentage points, as a bar."),
        ("Against its 200-day", "Tonight's close above or below its 200-day average, in per cent of the average."),
        ("Since bought", "Its return from its buy to tonight's close, in per cent of the buy."),
        ("Stop and take profit", "A close under its stop, or at or above its take-profit price, sells it at that close before the next reshuffle."),
        ("Tonight", $"Whether it still leads its sector tonight, read off tonight's closes. This sells nothing: a stock is sold when {sales.When}, or on its stop or its take-profit."),
    ];

    // The sector heavyweights' card's header, as a setup card's: its name, whether it is live, tonight's holdings, the two
    // sentences describing it and the Showing list.
    public string HeavyweightCardHead(HeavyweightCardView card)
    {
        var view = new FamilyCardView(
            EquityBrief.Core.Families.HeavyweightRule.Name,
            card.Heading,
            card.Heading,
            card.Eyebrow,
            card.Rule,
            0,
            0,
            card.LiveSince,
            card.Variants,
            [],
            [],
            null,
            RuleChoice: card.RuleChoice);
        return FamilyCardHead(view, count: card.Holdings.Count == 1 ? "1 holding" : Formatted($"{card.Holdings.Count} holdings"));
    }

    // The sector heavyweights' card from 22.6: its summary, a chosen version's band, the three tiles, its holdings grouped
    // by sector under each fund's return, what the last reshuffle bought and what ended, then the sectors holding nothing
    // and the full rule with how its settings were chosen behind folds.
    // see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
    // see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none
    // see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
    public string HeavyweightCard(HeavyweightCardView card)
    {
        var body = new StringBuilder();
        var variant = card.RuleChoice is { Chosen.Live: false } chosen ? chosen : null;
        var toBuy = variant is null ? card.ToBuy : [];
        HeavyweightHoldingCell[] owned = [.. card.Holdings.Where(holding => !toBuy.Contains(holding))];

        body.Append(Invariant, $"<section class=\"family-card heavyweight-card\" data-family=\"{EquityBrief.Core.Families.HeavyweightRule.Name}\" data-holdings=\"{owned.Length}\" data-state=\"{(card.LiveSince is null ? "provisional" : "live")}\" ");
        body.Append(Invariant, $"data-live-since=\"{(card.LiveSince is { } since ? DayOf(since) : "none")}\" data-variants=\"{card.Variants}\" ");
        body.Append(Invariant, $"data-last-rebalance=\"{(card.LastRebalance is { } last ? DayOf(last) : "none")}\" data-next-rebalance=\"{(card.NextRebalance is { } next ? DayOf(next) : "none")}\" data-look-back=\"{card.LookBack}\" data-to-buy=\"{toBuy.Count}\">");

        // The summary: what it holds and in how many sectors, what its account has still to buy with how much of it the news holds back,
        // and when it next reshuffles. A variant's stocks are those it would hold.
        var sectorsHeld = owned.Select(holding => holding.Sector).Distinct(StringComparer.Ordinal).Count();
        var reshuffle = card.Tiles?.SessionsToNext is { } days ? Formatted($"; it reshuffles next in {days} trading {(days == 1 ? "day" : "days")}") : string.Empty;
        var waits = StillToBuy(toBuy.Select(holding => holding.News), toBuy.Count, card.Night);
        var summary = owned.Length == 0
            ? (variant is null ? toBuy.Count > 0 ? "It holds nothing yet" : "It holds nothing tonight" : "This variant would hold nothing tonight") + waits + reshuffle + "."
            : (variant is null ? "It holds " : "This variant would hold ") + (owned.Length == 1 ? "1 stock" : Formatted($"{owned.Length} stocks")) + Formatted($" in {sectorsHeld} of {card.Tiles?.Of ?? 11} sectors") + waits + reshuffle + ".";

        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>{Escaped(summary)}</p>");

        // A registered version's own holdings drawn under its band, with what it shares with the live holdings, adds and
        // drops.
        // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
        if (card.RuleChoice is { } rule)
        {
            body.Append(Invariant, $"<div class=\"heavyweight-rule\" data-rule=\"{Escaped(rule.Chosen.Slug)}\" data-variant=\"{(variant is null ? "none" : variant.Chosen.Variant!.Value.ToString(Invariant))}\">");

            if (variant is not null)
            {
                body.Append(Invariant, $"<div class=\"variant-band\" role=\"status\" data-variant=\"{variant.Chosen.Variant}\"><p class=\"band-head\">A variant being tested, not tonight's holdings</p><p>{Escaped(VersionName(variant.Chosen))}</p><p class=\"band-note\">It runs every night beside the revision running now, on paper only. It becomes the next revision only if it proves better and you approve it on the Improvement loop.</p></div>");

                // A version registered before its setup's settings were fixed says how the tester judged its design.
                // see: An index family's variants may stand registered before its freeze, its provisional rule staying the live one
                if (variant.Untested is { } untested)
                {
                    body.Append(Invariant, $"<p class=\"variant-untested\" data-adjusted=\"{(untested.Adjusted is { } p ? p.ToString("R", Invariant) : "none")}\">{Escaped(ReaderWords.Plain(untested.Line))}</p>");
                }

                body.Append(ShareLine(variant.Share, "holdings"));
            }

            body.Append("</div>");
        }

        if (card.Waits is { } unread)
        {
            body.Append(Invariant, $"<p class=\"family-note heavyweight-waits\">{Escaped(ReaderWords.Plain(unread))}</p>");
        }

        body.Append(HeavyweightTiles(card));

        if (card.Holdings.Count == 0)
        {
            body.Append(Invariant, $"<p class=\"degraded family-empty\" data-holdings=\"0\">{Escaped(ReaderWords.Plain(card.Empty ?? "The sector heavyweights hold nothing tonight."))}</p>");
        }

        // The sectors holding a stock first, a table of their holdings; then, once a rebalance has been read, the sectors
        // holding none behind one expander, a line each with its fund's return and why; before it, the line above alone.
        var sectors = card.Sectors ?? [.. card.Holdings.Select(holding => holding.Sector).Distinct(StringComparer.Ordinal).Select(name => new HeavyweightSectorView(name, null, null, null))];
        HeavyweightSectorView[] empties = card.LastRebalance is null ? [] : [.. sectors.Where(sector => card.Holdings.All(holding => holding.Sector != sector.Sector))];

        if (card.Holdings.Count > 0)
        {
            body.Append(Invariant, $"<div class=\"tbl-wrap opens-rows\"><table class=\"list-table heavyweight-table\" data-rows=\"{card.Holdings.Count}\"><thead><tr>");

            var headings = HeavyweightHeadings(card.Sales);

            foreach (var (heading, says) in headings)
            {
                body.Append(TippedHeading(heading, card.Says?.GetValueOrDefault(heading) ?? says, heading switch
                {
                    "#" => "place",
                    LeadHeading or "Against its 200-day" or "Since bought" => "r",
                    _ => null,
                }));
            }

            body.Append("</tr></thead><tbody>");

            var place = 0;
            var top = card.Holdings.Select(holding => Math.Abs(holding.Lead ?? 0)).DefaultIfEmpty(0).Max();

            foreach (var sector in sectors.Where(sector => card.Holdings.Any(holding => holding.Sector == sector.Sector)))
            {
                HeavyweightHoldingCell[] held = [.. card.Holdings.Where(holding => holding.Sector == sector.Sector)];

                body.Append(Invariant, $"<tr class=\"hw-sector\" data-sector=\"{Escaped(sector.Sector)}\" data-holdings=\"{held.Length}\"><th scope=\"rowgroup\" colspan=\"2\">{Escaped(sector.Sector)}</th><td colspan=\"{headings.Count - 2}\">");
                body.Append(FundReturnSpan(sector, card.LookBack));
                body.Append("</td></tr>");

                foreach (var holding in held)
                {
                    place++;
                    body.Append(HeavyweightRow(holding, place, card.LookBack, top, card.Sales, toBuy.Contains(holding)));
                }
            }

            body.Append("</tbody></table></div>");
        }

        if (card.LastRebalance is { } rebalance)
        {
            body.Append(Invariant, $"<p class=\"family-note heavyweight-entered\" data-entered=\"{Escaped(string.Join(",", card.Entered))}\">");
            body.Append(card.Entered.Count == 0
                ? FormattableString.Invariant($"The last reshuffle, on {rebalance:d MMM yyyy}, chose nothing new.")
                : FormattableString.Invariant($"The last reshuffle, on {rebalance:d MMM yyyy}, chose {Escaped(string.Join(", ", card.Entered))}."));
            body.Append("</p>");
        }

        body.Append(NeverBoughtLines(card.NeverBought));

        foreach (var ended in card.Ended)
        {
            body.Append(Invariant, $"<p class=\"family-note heavyweight-ended\" data-ticker=\"{Escaped(ended.Ticker)}\" data-ended-on=\"{DayOf(ended.EndedOn)}\" data-reason=\"{Escaped(ended.Reason)}\">");
            body.Append(Invariant, $"{Escaped(ended.Ticker)} was sold at the close of {ended.EndedOn:d MMM yyyy}: {Escaped(ReaderWords.Plain(ended.Reason))}.</p>");
        }

        // From 22.17 the read-only copy keeps the record's line alone: no sector's reading, rule, setting or version.
        // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
        if (Copying)
        {
            body.Append(Invariant, $"<p class=\"record-said\">{(card.LiveSince is { } went ? FormattableString.Invariant($"{Escaped(RevisionTags.StartedRunning(EquityBrief.Core.Families.HeavyweightRule.Name, went))}; its holdings since then are on <a href=\"#/paper\">Paper trading</a>.") :"It has not been tested yet; its holdings are on <a href=\"#/paper\">Paper trading</a>.")}</p>");

            return body.Append("</section>").ToString();
        }

        // The folds, closed: why each sector holding nothing holds nothing, and the full rule with how its settings were
        // chosen, its versions and its record.
        if (empties.Length > 0)
        {
            body.Append(Invariant, $"<details class=\"hw-empties\" data-empty=\"{empties.Length}\"><summary>Why {(empties.Length == 1 ? "1 sector holds" : Formatted($"{empties.Length} sectors hold"))} nothing</summary><ul class=\"hw-empty-list\">");

            foreach (var sector in empties)
            {
                body.Append(Invariant, $"<li class=\"hw-empty\" data-sector=\"{Escaped(sector.Sector)}\"><b>{Escaped(sector.Sector)}</b>{FundReturnSpan(sector, card.LookBack)} <span class=\"hw-why\">{Escaped(ReaderWords.Plain(sector.Reason ?? "It holds nothing tonight."))}</span></li>");
            }

            body.Append("</ul></details>");
        }

        body.Append(OwnExitFold(card.OwnExit));
        body.Append("<details class=\"fold fam-rule\"><summary>The full rule, how its settings were chosen, and its record</summary><div class=\"fold-b\">");

        if (card.RuleChoice is { } chips)
        {
            body.Append(RuleChipsLine(chips));
        }

        body.Append(SweepFoundNoneLine(card.SweepFoundNone, card.SweepLost));
        body.Append(variant is null ? FrozenSweepLine(card.Frozen) + SettingsFixedLine(card.SettingsFixed) : string.Empty);
        body.Append(card.Frozen is { } frozen && variant is null ? Formatted($"<p class=\"record-said\">{Escaped(FrozenRecordSaid(frozen))}</p>") : string.Empty);
        body.Append(card.RuleChoice?.NoVariantLine is { } none ? Formatted($"<p class=\"no-variant\" data-no-variant=\"true\">{Escaped(ReaderWords.Plain(none))}</p>") : string.Empty);
        body.Append(Invariant, $"<p class=\"record-said\">{(card.LiveSince is { } live ? FormattableString.Invariant($"{Escaped(RevisionTags.StartedRunning(EquityBrief.Core.Families.HeavyweightRule.Name, live))}; its holdings since then are on <a href=\"#/paper\">Paper trading</a>.") :"It has not been tested yet, so its holdings count toward nothing; they are on <a href=\"#/paper\">Paper trading</a>.")}</p>");
        body.Append("</div></details>");

        if (card.RuleChoice is { Choices.Count: > 1 } versions)
        {
            body.Append(VersionsSideBySide(versions));
        }

        body.Append("</section>");

        return body.ToString();
    }

    // A sector's fund and its return over the card's look-back, signed in the gain's or the loss's hue, none where the
    // sector names no fund.
    static string FundReturnSpan(HeavyweightSectorView sector, int lookBack) =>
        sector.Fund is { } fund
            ? Formatted($" <span class=\"hw-fund\" data-fund=\"{Escaped(fund)}\" data-return=\"{(sector.FundReturn is { } fundReturn ? fundReturn.ToString("R", Invariant) : "none")}\">{Escaped(fund)} {(sector.FundReturn is { } over ? SignedFigure(over * 100, 1, Formatted($"{Unsigned(over * 100, 1):+0.0;-0.0;0.0}%")) : "<span class=\"degraded\">not read</span>")} over {lookBack} trading days</span>")
            : string.Empty;

    // What a book's holding tile adds where its account has still to buy a stock, with how many the next morning's news holds back.
    static string ToBuyBeside(IEnumerable<EquityBrief.Core.OrderNews.OrderNewsSaid?> news, int toBuy, DateOnly? night) =>
        toBuy == 0 ? string.Empty : Escaped(Formatted($", {toBuy} {TradeGroupsView.ToBuyWords(night)}{EquityBrief.Core.OrderNews.HeldWords.Among(news, toBuy)}"));

    // The four tiles a heavyweights card opens on.
    static string HeavyweightTiles(HeavyweightCardView card)
    {
        if (card.Tiles is not { } tiles)
        {
            return string.Empty;
        }

        static string Percent(double? figure) =>
            figure is { } held ? SignedFigure(held * 100, 1, Formatted($"{Unsigned(held * 100, 1):+0.0;-0.0;0.0}%")) : "<span class=\"degraded\">not read</span>";

        var body = new StringBuilder();

        body.Append(Invariant, $"<div class=\"hw-tiles\" data-holdings=\"{tiles.Holdings}\" data-sectors=\"{tiles.Sectors}\" data-of=\"{tiles.Of}\" data-book-since=\"{(tiles.BookSince is { } book ? book.ToString("R", Invariant) : "none")}\" data-funds-since=\"{(tiles.FundsSince is { } funds ? funds.ToString("R", Invariant) : "none")}\" data-sessions-to-next=\"{(tiles.SessionsToNext is { } next ? next.ToString(Invariant) : "none")}\">");
        body.Append(Invariant, $"<div class=\"hw-tile\"><span class=\"tile-label\">Holding</span><b>{(tiles.Holdings == 1 ? "1 stock" : Formatted($"{tiles.Holdings} stocks"))}</b><span>in {tiles.Sectors} of {tiles.Of} sectors{ToBuyBeside(card.ToBuy.Select(holding => holding.News), tiles.ToBuy, card.Night)}</span></div>");
        body.Append(card.LastRebalance is { } last
            ? FormattableString.Invariant($"<div class=\"hw-tile\" title=\"{Escaped(tiles.Funds.Count == 0 ? "no fund held" : "the funds: " + string.Join(", ", tiles.Funds))}\"><span class=\"tile-label\">Since the last reshuffle, {last:d MMM}</span><b>{Percent(tiles.BookSince)}</b><span>their sector funds {Percent(tiles.FundsSince)}</span></div>")
            : "<div class=\"hw-tile\"><span class=\"tile-label\">Since the last reshuffle</span><b>none</b><span>no reshuffle read yet</span></div>");
        body.Append(Invariant, $"<div class=\"hw-tile\"><span class=\"tile-label\">Next reshuffle</span><b>{(card.NextRebalance is { } coming ? FormattableString.Invariant($"{coming:d MMM}") : "not read")}</b><span>{(tiles.SessionsToNext is { } sessions ? Formatted($"in {sessions} trading {(sessions == 1 ? "day" : "days")}") : "past the exchange calendar's table")}</span></div>");
        body.Append("</div>");

        return body.ToString();
    }

    // What a reshuffling book's sentence adds of the stocks its account has still to buy, with how many the next morning's news holds back.
    static string StillToBuy(IEnumerable<EquityBrief.Core.OrderNews.OrderNewsSaid?> news, int toBuy, DateOnly? night) =>
        toBuy == 0 ? string.Empty : Formatted($", with {toBuy} {TradeGroupsView.ToBuyWords(night)}{EquityBrief.Core.OrderNews.HeldWords.Among(news, toBuy)}");

    // Each stock a book chose that its account's order ended without buying, with why.
    static string NeverBoughtLines(IReadOnlyList<(string Ticker, string Why)> never) =>
        string.Concat(never.Select(one => Formatted($"<p class=\"family-note book-never-bought\" data-ticker=\"{Escaped(one.Ticker)}\">{Escaped(EquityBrief.Core.OrderNews.HeldWords.NeverBought(one.Ticker, one.Why))}</p>")));

    // One holding as a row of the card: its lead at the last rebalance as a bar against the card's largest, its close
    // against its 200-day average and its return since bought in per cent, and tonight's standing as a pill, the session
    // it was bought on under the pointer. One its account has still to buy says so in place of a return, and that the news keeps it
    // from buying where it does.
    string HeavyweightRow(HeavyweightHoldingCell holding, int place, int lookBack, double top, EquityBrief.Core.Paper.BookSales sales, bool toBuy)
    {
        var cells = new StringBuilder();
        var standing = holding.Standing;

        cells.Append(Invariant, $"<tr data-ticker=\"{Escaped(holding.Ticker)}\" data-sector=\"{Escaped(holding.Sector)}\" data-to-buy=\"{Flag(toBuy)}\" data-held-since=\"{DayOf(holding.HeldSince)}\" title=\"{(toBuy ? "chosen on" : "held since")} {DayOf(holding.HeldSince)}\" ");
        cells.Append(Invariant, $"data-lead=\"{(holding.Lead is { } stored ? stored.ToString("R", Invariant) : "none")}\" data-close=\"{(holding.Close is { } close ? close.ToString(Invariant) : "none")}\" data-average=\"{(holding.Average200 is { } average ? average.ToString("R", Invariant) : "none")}\" ");
        cells.Append(Invariant, $"data-since-bought=\"{(holding.SinceBought is { } since ? since.ToString("R", Invariant) : "none")}\" data-standing=\"{Escaped(standing?.Word ?? EquityBrief.Core.Families.HeavyweightStandings.NotRead)}\">");
        cells.Append(Invariant, $"<td class=\"place\">{place}</td>");
        cells.Append(Invariant, $"<td class=\"c-nm\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(holding.Ticker)}\">{Escaped(holding.Ticker)}</a>{(holding.Card is { } decision ? PlanLink(decision) : string.Empty)}{CompanyName.Drawn(holding.Company, "co")}</td>");
        cells.Append(holding.Lead is { } lead
            ? Formatted($"<td class=\"r num heavyweight-lead\" title=\"over {lookBack} sessions{(holding.LeadOn is { } on ? Formatted($", at the rebalance of {DayOf(on)}") : string.Empty)}\"><span class=\"hw-bar\"><span class=\"hw-fill {(lead >= 0 ? "gain" : "loss")}\" style=\"width:{(top > 0 ? Math.Abs(lead) / top * 100 : 0).ToString("0.#", Invariant)}%\"></span></span> {SignedTenth(lead * 100)} points</td>")
            : Formatted($"<td class=\"r num heavyweight-lead\"><span class=\"degraded\">{Escaped(ReaderWords.Plain(holding.NoLead ?? "not read"))}</span></td>"));
        cells.Append(standing?.OverAverage is { } over
            ? Formatted($"<td class=\"r num heavyweight-average\" data-under=\"{Flag(holding.Under)}\">{SignedFigure(over * 100, 1, Formatted($"{Unsigned(over * 100, 1):+0.0;-0.0;0.0}%"))}</td>")
            : "<td class=\"r num heavyweight-average\"><span class=\"degraded\">no close or average stored tonight</span></td>");
        cells.Append(holding.SinceBought is { } bought
            ? Formatted($"<td class=\"r num heavyweight-since\">{SignedFigure(bought * 100, 1, Formatted($"{Unsigned(bought * 100, 1):+0.0;-0.0;0.0}%"))} in price</td>")
            : Formatted($"<td class=\"r num heavyweight-since\"><span class=\"degraded\">{(toBuy ? NotBoughtYet : "not read")}</span></td>"));
        cells.Append(holding.ExitsRead ? BookExitCell(holding.Stop, holding.TakeProfit, toBuy) : "<td class=\"book-exit\"><span class=\"degraded\">not read for this book</span></td>");
        cells.Append(Invariant, $"<td class=\"heavyweight-standing\"><span class=\"hw-pill\" data-standing=\"{Escaped(standing?.Word ?? EquityBrief.Core.Families.HeavyweightStandings.NotRead)}\" title=\"information only: a stock is sold when {Escaped(sales.When)}, or on its stop or its take-profit\">{Escaped(StandingWords(standing?.Word, sales))}</span>{(toBuy ? NotBoughtNote(holding.News, holding.HeldOn) : string.Empty)}</td></tr>");

        return cells.ToString();
    }

    // What a book's row says in place of a return where its account has still to buy the stock.
    public const string NotBoughtYet = "not bought yet";

    // Beneath it, that a morning's news holds it back or held it back.
    static string NotBoughtNote(EquityBrief.Core.OrderNews.OrderNewsSaid? news, DateOnly? heldOn) =>
        EquityBrief.Core.OrderNews.HeldWords.NotBought(news, heldOn) is { } said ? Formatted($" <span class=\"exit-note\" data-not-bought>{Escaped(said)}</span>") : string.Empty;

    // A holding's standing tonight in a sentence: still leading, or what it fell short of and what that means at the next
    // reshuffle, or at that close where its rule sells on it.
    static string StandingWords(string? word, EquityBrief.Core.Paper.BookSales sales) => word switch
    {
        EquityBrief.Core.Families.HeavyweightStandings.LostItsLead when !sales.AtTheReshuffle => "Lost its lead; kept until it closes under its 200-day average",
        EquityBrief.Core.Families.HeavyweightStandings.BelowItsAverage when sales.UnderItsAverage => "Fell below its 200-day average; sold at a close under it",
        EquityBrief.Core.Families.HeavyweightStandings.StillLeading => "Still leading its sector",
        EquityBrief.Core.Families.HeavyweightStandings.LostItsLead => "Lost its lead; sold at the next reshuffle if it is not leading then",
        EquityBrief.Core.Families.HeavyweightStandings.BelowItsAverage => "Fell below its 200-day average; sold at the next reshuffle if it stops leading",
        EquityBrief.Core.Families.HeavyweightStandings.NotForThisDesign => "Not read for this variant",
        _ => "Not read tonight",
    };

}
