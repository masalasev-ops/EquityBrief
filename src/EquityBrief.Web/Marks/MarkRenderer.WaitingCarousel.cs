using System.Globalization;
using System.Text;

namespace EquityBrief.Web.Marks;

// On the operator's answers of 2026-11-16, item 1: the orders earlier nights placed still waiting for their price, drawn on
// Home and Tonight as one row of cards nearest its buy price first, each card carrying every fact the list carried and the
// rows of its plan; a strip of chips above them, one an order, and the arrows and the counter beside the heading; three
// orders or fewer drawn as the ordinary grid with no arrows and no chips. A stock's own page keeps its lines.
// see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
public sealed partial class MarkRenderer
{
    // More orders than this draw the row that scrolls, with its arrows and its chips; this many or fewer the plain grid.
    public const int WaitingGridAtMost = 3;

    // A chip whose order stands this share or less above its buy price is filled in the waiting colour.
    public const decimal WaitingNear = 0.03m;

    // The cards a wide screen shows at once, the counter's first reading before the page measures what is in view.
    public const int WaitingInView = 4;

    public const string WaitingLine = "Placed on earlier nights. Each buys only if its price falls to the buy price. If it does not get there by its last day, nothing is bought. Nearest to its buy price first.";

    // The same line where an order in a range is among them, which buys at an open in it; a book's may be of the night's own reshuffle.
    // see: On a night the monthly books reshuffle Home names their buys apart from the new picks and says they come from the reshuffle
    public static string WaitingSaid(IReadOnlyList<WaitingOrderView> orders, DateOnly? night)
    {
        if (!orders.Any(order => order.Ranged))
        {
            return WaitingLine;
        }

        var tonight = orders.Count(order => order.Listed == night);

        return (tonight == 0 ? "Placed on earlier nights." : tonight == orders.Count ? "Placed at tonight's monthly reshuffle." : "Placed at tonight's monthly reshuffle or on earlier nights.")
            + " Each buys only at its buy price or under. If it does not get there by its last day, nothing is bought. Nearest to its buy price first.";
    }

    public const string WaitingState = "Waiting to buy";

    // What a waiting order's card and chip say in its place where the news of the next morning it could buy on holds it back.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public static readonly string HeldBackState = Capital(EquityBrief.Core.OrderNews.HeldWords.Opening);

    public const string BoughtState = "Bought";

    // The heading of tonight's checklist on the card of a stock met the rules again while its order waits.
    public const string AgainHeading = "Why it qualified again";

    // From the operator's correction of 2026-11-25, item 5, in their words: "Its order of 23 Nov at $320.04 stands; no second order
    // was placed. Tonight's rules would have placed it at $318.13.", the second sentence none where tonight's plan buys at the
    // open and so places no price.
    // see: A stock its setup's rules met again while its order waits stands among tonight's ideas, its waiting card keeping only its mark
    public static string AgainLine(WaitingOrderView order, DecisionCardView again) =>
        FormattableString.Invariant($"Its order of {order.Listed:d MMM}") + (order.Price is { } price ? (order.Ranged ? " at up to " : " at ") + Dollars(price) : string.Empty)
        + " stands; no second order was placed."
        + (TonightsPrice(again) is { } tonight ? " Tonight's rules would have placed it at " + (order.Ranged ? "up to " : string.Empty) + Dollars(tonight) + "." : string.Empty);

    // The price tonight's rules set for a stock met the rules again, whose card draws its waiting order's plan where one waits; none
    // where they buy at the next open.
    static decimal? TonightsPrice(DecisionCardView again) =>
        again.Waits is not null ? again.HeldAgain?.TonightAt : again.Zone is { NoBuy: false } zone ? zone.Price : null;

    // Tonight's checks folded under one line, "Why it qualified again on 24 Nov (5 checks)", the count read off the card's
    // checklist; none where the card holds no checklist. An idea's own fold says "Why it qualified".
    public static string AgainFold(DecisionCardView again, string said = AgainHeading)
    {
        var checks = AgainChecks(again);
        var heading = said + FormattableString.Invariant($" on {again.Night:d MMM}");
        var drawn = WhyItQualified(again, heading).Replace("<h5>" + Escaped(heading) + "</h5>", string.Empty, StringComparison.Ordinal);

        return drawn.Length == 0
            ? string.Empty
            : Formatted($"<details class=\"again-fold\" data-checks=\"{checks}\"><summary>{Escaped(said)} on {again.Night:d MMM} ({checks} {(checks == 1 ? "check" : "checks")})</summary>{drawn}</details>");
    }

    public const string QualifiedHeading = "Why it qualified";

    // The checks a card's setup passed, read from its first line as its checklist draws them.
    public static int AgainChecks(DecisionCardView card) =>
        card.Lines.FirstOrDefault(line => line.Name == EquityBrief.Core.Cards.CardLines.TrendName) is { } passed ? PassedSteps(card.Family, passed.Words).Count : 0;

    // What a waiting order's take-profit row says before the night places its price.
    public const string TakeProfitNextNight = "added at the next night";

    public static string WaitingHeading(int orders) => FormattableString.Invariant($"Waiting to buy ({orders})");

    // The orders nearest their buy price first, by how far the last close stands above it; an order with no price or no close
    // after every one with both, then by stock and the night that placed it.
    public static IReadOnlyList<WaitingOrderView> NearestFirst(IReadOnlyList<WaitingOrderView> orders) =>
    [
        .. orders
            .OrderBy(order => PlanOrderWords.Gap(order.Price, order.LastClose) is null ? 1 : 0)
            .ThenBy(order => PlanOrderWords.Gap(order.Price, order.LastClose) ?? 0m)
            .ThenBy(order => order.Ticker, StringComparer.Ordinal)
            .ThenBy(order => order.Listed),
    ];

    // The waiting orders' group on Home and Tonight; nothing where none waits. From the operator's correction of 2026-11-23 an
    // order whose stock its setup's rules met again tonight, given as that night's card, carries the mark on its chip and its
    // card, the line saying its order stands and the price tonight's rules would have placed, and tonight's checklist.
    // From the operator's correction of 2026-11-24 the setups are named as the page given words them, Home's own names on Home,
    // each setup's label where none is given.
    // Drawn plain for the read-only copy, a card's checks row stands empty, since the checks of the night that placed it are
    // the method.
    // Each strategy's free cash beside what its orders would cost stands beneath the heading, and by itself where every order waiting was
    // placed on the night and is drawn above among its ideas.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    public static string WaitingCarousel(IReadOnlyList<WaitingOrderView> orders, string index, DateOnly? night, IReadOnlyList<LeftOrderView>? left = null, IReadOnlyList<DecisionCardView>? again = null, bool plain = false, string freeCash = "")
    {
        if (orders.Count == 0)
        {
            return freeCash + LeftNotes(left);
        }

        return Carousel(orders, index, night, again ?? [], plain, freeCash) + LeftNotes(left);
    }

    public static string BoughtHeading(DateOnly day, int bought) => FormattableString.Invariant($"Bought on {day:d MMM} ({bought})");

    // A bought stock's chip in the operator's words, "ELV bought at $375.74", with no distance to fall.
    public static string BoughtChip(WaitingOrderView order) =>
        order.Ticker + " bought at " + (order.Paid is { } paid ? Dollars(paid) : "its fill");

    // From the operator's correction of 2026-12-01, item 9: the stocks the rules' accounts bought on the latest trading day from
    // orders earlier nights placed, in a group of their own above the waiting orders, with their own chips and cards; none
    // where the day bought none. Earlier buys stand on Paper trading. Each card says once, in its box, the day and the price it
    // was bought at, and then its shares and the exits set on the trade, with no bar to its buy price and no fill odds.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public static string BoughtGroup(IReadOnlyList<WaitingOrderView> bought, string index, DateOnly? night, bool plain = false)
    {
        if (bought.Count == 0 || night is not { } day)
        {
            return string.Empty;
        }

        var universeWord = App.Universes.Offered.FirstOrDefault(choice => choice.Name == index)?.Word ?? App.Universes.Large.Word;
        var body = new StringBuilder();

        body.Append(Invariant, $"<div class=\"bought-today wo\" data-group=\"bought-today\" data-bought-today=\"{bought.Count}\" data-index=\"{Escaped(index)}\">");
        body.Append(Invariant, $"<div class=\"wo-head\"><p class=\"list-count wo-title\">{Escaped(BoughtHeading(day, bought.Count))}</p></div>");
        body.Append("<div class=\"bt-chips\" role=\"list\">");

        foreach (var order in bought)
        {
            body.Append(Invariant, $"<span role=\"listitem\" class=\"bt-chip\" data-ticker=\"{Escaped(order.Ticker)}\" data-family=\"{Escaped(order.Family)}\">{Escaped(BoughtChip(order))}</span>");
        }

        body.Append("</div><div class=\"bt-grid\">");

        foreach (var order in bought)
        {
            body.Append(BoughtCard(order, universeWord, plain));
        }

        return body.Append("</div></div>").ToString();
    }

    // One bought stock's card: the stock, its company, its setup's tag and that it was bought, its revision, the box saying the
    // day and the price it was bought at, its shares and money, the stop and the take-profit set on the trade from the price
    // paid, when and by which setup it was placed, the checks of the night that placed it folded, and the way to its plan.
    static string BoughtCard(WaitingOrderView order, string universeWord, bool plain)
    {
        var card = new StringBuilder();
        var family = Escaped(order.Family);
        var status = order.Status;

        card.Append(Invariant, $"<article class=\"bt-card fam-edge\" data-family=\"{family}\" data-ticker=\"{Escaped(order.Ticker)}\" data-listed=\"{DayOf(order.Listed)}\" data-paid=\"{(order.Paid is { } paid ? paid.ToString("0.00", CultureInfo.InvariantCulture) : "none")}\"{App.SinglePageApp.StateMarks(EquityBrief.Core.Paper.OrderStatus.Bought, status)}>");
        card.Append(Invariant, $"<a class=\"home-ticker name-link\" href=\"#/chart/{Uri.EscapeDataString(order.Ticker)}\">{Escaped(order.Ticker)}</a>");
        card.Append(order.Company is { Length: > 0 } company ? CompanyName.Drawn(company, "home-co wo-co", "div", CompanyName.Whole(company)) : string.Empty);
        card.Append(Invariant, $"<div class=\"wo-badge\">{FamilyMark(order.Family)}<span class=\"bt-state\">{Escaped(BoughtState)}</span></div>");
        card.Append(Invariant, $"<div class=\"wo-rev\">{RevisionTags.Short(order.Family, order.Listed)}</div>");
        card.Append(Invariant, $"<p class=\"bt-box\" data-bought>{Escaped(BoughtBox(order))}</p>");

        if (status?.Money is { } money)
        {
            card.Append(Invariant, $"<p class=\"bt-money\"{App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact)}>{Escaped(App.SinglePageApp.MoneySaid(char.ToUpperInvariant(money[0]) + money[1..], status.Kind, order.Stated))}.</p>");
        }

        card.Append("<div class=\"home-prices wo-plan\">");

        if (status?.Stop is { } stop)
        {
            card.Append(Invariant, $"<div data-plan=\"stop\"><span>Sell if it closes below</span><b class=\"stop\"{App.SinglePageApp.FactMark(App.SinglePageApp.StopFact)}>{Escaped(Dollars(stop))}</b></div>");
        }

        if (status?.TakeProfit is { } target)
        {
            card.Append(Invariant, $"<div data-plan=\"target\"><span>{Escaped(TakeProfitView.Label)}</span><b class=\"aim\"{App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact)}>{Escaped(Dollars(target))}</b></div>");
        }

        card.Append("</div>");
        card.Append(Invariant, $"<p class=\"wo-placed\">{Escaped(FormattableString.Invariant($"Placed {order.Listed:d MMM} by {FamilyName(order.Family)}."))}</p>");
        card.Append(plain ? string.Empty : Formatted($"<div class=\"wo-why\">{ChecksFold(order)}</div>"));
        card.Append(Invariant, $"<a class=\"home-plan\" href=\"{Escaped(PlanHref(order.Ticker, universeWord))}\">See the plan</a>");

        return card.Append("</article>").ToString();
    }

    // The bought card's box, once: "Bought on 1 Dec at $375.74", and where the account sold it the same day, the sale after it.
    public static string BoughtBox(WaitingOrderView order) =>
        order.Status is { BoughtOn: { } on, Paid: { } paid } status
            ? FormattableString.Invariant($"Bought on {on:d MMM} at {Dollars(paid)}")
                + (status is { Kind: EquityBrief.Core.Paper.OrderStatus.Sold, On: { } sold, SoldAt: { } at } ? FormattableString.Invariant($"; sold on {sold:d MMM} at {Dollars(at)}") : string.Empty)
            : order.Bought ?? BoughtState;

    // The rows every waiting card draws, in this order, so the cards stand one height with their rows lined up.
    public static readonly string[] WaitingCardRows = ["ticker", "company", "setup", "revision", "buy", "news", "money", "bar", "odds", "plan", "plan-odds", "placed", "checks", "see-plan"];

    // The card of tonight's whose stock met its setup's rules again while this order waits: the same stock, the setup that
    // placed the order and the night it placed it.
    public static DecisionCardView? AgainOf(WaitingOrderView order, IReadOnlyList<DecisionCardView> again) =>
        again.FirstOrDefault(card => card.Ticker == order.Ticker && card.HeldAgain is { Bought: false } held && held.Family == order.Family && held.Night == order.Listed);

    public const string LeftHeading = "Bought, sold or left the waiting list";

    // From the operator's correction of 2026-11-25, in their words: "In the last 5 trading days: 2 bought, 31 sold, 2
    // cancelled, 1 not placed. See them on Paper trading", each kind counted off the rows Paper trading's tab draws, a kind
    // with none left out, and nothing where none moved.
    // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
    public static string RecentLine(IReadOnlyList<LeftOrderView>? left, string href)
    {
        if (left is not { Count: > 0 })
        {
            return string.Empty;
        }

        var counts = LeftOrderView.Kinds.ToDictionary(kind => kind, kind => left.Count(row => row.Kind == kind), StringComparer.Ordinal);
        var said = string.Join(", ", LeftOrderView.Kinds.Where(kind => counts[kind] > 0).Select(kind => FormattableString.Invariant($"{counts[kind]} {kind}")));

        return FormattableString.Invariant($"<p class=\"recent-line\" data-bought=\"{counts[LeftOrderView.BoughtKind]}\" data-sold=\"{counts[LeftOrderView.SoldKind]}\" data-cancelled=\"{counts[LeftOrderView.CancelledKind]}\" data-not-placed=\"{counts[LeftOrderView.NotPlacedKind]}\">In the last {LeftOrderView.Sessions} trading days: {said}. <a href=\"{Escaped(href)}\">See them on Paper trading</a></p>");
    }

    // Under the waiting cards for five trading days, each order that left the waiting list and why, with the revision that
    // placed it; nothing where none left.
    public static string LeftNotes(IReadOnlyList<LeftOrderView>? left)
    {
        if (left is not { Count: > 0 })
        {
            return string.Empty;
        }

        // From the operator's correction of 2026-11-24 every live rule's buy and sale stands here beside the orders that left.
        var html = new StringBuilder(Formatted($"<div class=\"left-notes\" data-left=\"{left.Count}\"><p class=\"list-count\">{LeftHeading} in the last {LeftOrderView.Sessions} trading days ({left.Count})</p><ul class=\"left-list\">"));

        foreach (var row in left)
        {
            html.Append(Formatted($"<li class=\"{(row.Sold ? "sd" : row.Bought ? "bt" : "cx")}\" data-ticker=\"{Escaped(row.Ticker)}\"{(row.Family is { } tagged ? Formatted($" data-family=\"{Escaped(tagged)}\"") : string.Empty)} data-on=\"{DayOf(row.On)}\">{WithSignedFigures(row.Words)}{(row.Family is { } family && row.Listed is { } listed ? RevisionTags.For(family, listed) : string.Empty)}</li>"));
        }

        return html.Append("</ul></div>").ToString();
    }

    static string Carousel(IReadOnlyList<WaitingOrderView> orders, string index, DateOnly? night, IReadOnlyList<DecisionCardView> again, bool plain, string freeCash)
    {
        var sorted = NearestFirst(orders);
        var rolling = sorted.Count > WaitingGridAtMost;
        var widest = sorted.Select(order => PlanOrderWords.Gap(order.Price, order.LastClose) ?? 0m).DefaultIfEmpty(0m).Max();
        var universeWord = App.Universes.Offered.FirstOrDefault(choice => choice.Name == index)?.Word ?? App.Universes.Large.Word;
        var body = new StringBuilder();

        body.Append(Invariant, $"<div class=\"waiting-orders wo\" data-group=\"still-waiting\" data-still-waiting=\"{sorted.Count}\" data-index=\"{Escaped(index)}\" data-carousel=\"{(rolling ? "true" : "false")}\">");
        body.Append(Invariant, $"<div class=\"wo-head\"><p class=\"list-count wo-title\" data-wo-title>{Escaped(WaitingHeading(sorted.Count))}</p>");

        if (rolling)
        {
            body.Append(Invariant, $"<div class=\"wo-nav\"><span class=\"wo-count\" aria-live=\"polite\" data-wo-count>1 to {Math.Min(WaitingInView, sorted.Count)} of {sorted.Count}</span><button type=\"button\" class=\"wo-arrow\" data-wo-step=\"-1\" aria-label=\"Show the orders before these\" disabled>&#8249;</button><button type=\"button\" class=\"wo-arrow\" data-wo-step=\"1\" aria-label=\"Show the orders after these\">&#8250;</button></div>");
        }

        body.Append("</div>").Append(freeCash);
        body.Append(SetupRow(sorted, index));
        body.Append(Invariant, $"<p class=\"wo-said\">{Escaped(WaitingSaid(sorted, night))}</p>");

        if (rolling)
        {
            body.Append("<div class=\"wo-chips\" role=\"list\">");

            foreach (var (order, at) in sorted.Select((order, at) => (order, at)))
            {
                var gap = PlanOrderWords.Gap(order.Price, order.LastClose);
                var near = gap is { } apart && apart <= WaitingNear;
                var metAgain = AgainOf(order, again) is not null;

                body.Append(Invariant, $"<button type=\"button\" role=\"listitem\" class=\"wo-chip{(near ? " near" : string.Empty)}{(at < WaitingInView ? " in-view" : string.Empty)}\" data-at=\"{at}\" data-ticker=\"{Escaped(order.Ticker)}\" data-family=\"{Escaped(order.Family)}\" data-near=\"{(near ? "true" : "false")}\" data-met-again=\"{(metAgain ? "true" : "false")}\" data-held-back=\"{(order.HeldBack ? "true" : "false")}\" aria-label=\"{Escaped(order.Ticker)}, {Escaped(FarFrom(gap))}{(metAgain ? ", " + Escaped(HeldAgainView.AgainMark.ToLowerInvariant()) : string.Empty)}{(order.HeldBack ? ", " + Escaped(EquityBrief.Core.OrderNews.HeldWords.Opening) : string.Empty)}\">{Escaped(order.Ticker)}<span>{Escaped(Share(gap))}</span>{(metAgain ? Formatted($"<b class=\"wo-again\" title=\"{Escaped(HeldAgainView.AgainMark)}\">{Escaped(HeldAgainView.AgainMark)}</b>") : string.Empty)}{(order.HeldBack ? HeldBackMark() : string.Empty)}</button>");
            }

            body.Append("</div>");
        }

        body.Append(rolling
            ? "<div class=\"wo-track\" tabindex=\"0\" role=\"group\" aria-label=\"Orders waiting to buy, nearest to its buy price first\" data-wo-track>"
            : "<div class=\"wo-grid\">");

        foreach (var order in sorted)
        {
            body.Append(WaitingCard(order, night, widest, AgainOf(order, again), universeWord, plain));
        }

        return body.Append("</div></div>").ToString();
    }

    // From the operator's correction of 2026-11-24 a row of setup chips under the heading: "All" with every waiting order's
    // count, chosen when the page opens, then each setup present in the order its first order stands nearest its buy price,
    // with its colour, its name and its count. Choosing one narrows the ticker chips and the cards to that setup.
    // see: Home's waiting orders are chosen by setup from a row of chips, each card one height with its checks folded
    public static string SetupRow(IReadOnlyList<WaitingOrderView> sorted, string index)
    {
        var group = "wo-setup-" + System.Text.RegularExpressions.Regex.Replace(index, "[^A-Za-z0-9]", string.Empty).ToLowerInvariant();
        var html = new StringBuilder("<div class=\"wo-setup-bar\" role=\"radiogroup\" aria-label=\"Show the orders of one setup\">");

        void Chip(string key, string? family, string name, int count, bool chosen)
        {
            html.Append(Invariant, $"<input type=\"radio\" class=\"wo-setup-input\" name=\"{group}\" id=\"{group}-{Escaped(key)}\" value=\"{Escaped(key)}\"{(chosen ? " checked" : string.Empty)}>");
            html.Append(Invariant, $"<label class=\"wo-setup-chip\" for=\"{group}-{Escaped(key)}\" data-setup=\"{Escaped(key)}\"{(family is null ? string.Empty : Formatted($" data-family=\"{Escaped(family)}\""))}>{(family is null ? string.Empty : Formatted($"<span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>"))}{Escaped(name)}<span class=\"wo-setup-count\">{count}</span></label>");
        }

        Chip("all", null, "All", sorted.Count, chosen: true);

        foreach (var family in sorted.Select(order => order.Family).Distinct(StringComparer.Ordinal))
        {
            Chip(family, family, FamilyName(family), sorted.Count(order => order.Family == family), chosen: false);
        }

        return html.Append("</div>").ToString();
    }

    // The mark of an order the news holds back, on its chip and on a new idea's card.
    public static string HeldBackMark() => Formatted($"<b class=\"wo-again wo-back\" data-held-mark>{Escaped(HeldBackState)}</b>");

    // One waiting order's card, from the operator's correction of 2026-11-24 the same rows in the same places on every card,
    // each a row of the track's grid so the cards stand one height with their rows lined up: the stock; its company on one
    // line; its setup's tag and that it waits, or that the news holds it back; its revision as one short chip; the line saying what it
    // buys at; what was read of its news for the next morning it could buy on; its shares and money; the bar to its
    // buy price; the rows of its plan, their notes on its plan on Tonight; when and by which setup it was placed and when it is
    // cancelled; the checks of the night that placed it, folded; and the way to its plan. Where its stock met the rules again
    // tonight its mark stands beside its tag, the sentence and tonight's checks standing on its card among tonight's ideas.
    static string WaitingCard(WaitingOrderView order, DateOnly? night, decimal widest, DecisionCardView? again, string universeWord, bool plain)
    {
        var card = new StringBuilder();
        var family = Escaped(order.Family);
        var setup = FamilyName(order.Family);
        var gap = PlanOrderWords.Gap(order.Price, order.LastClose);
        var price = order.Price is { } at ? at.ToString("0.00", CultureInfo.InvariantCulture) : "none";
        var close = order.LastClose is { } last ? last.ToString("0.00", CultureInfo.InvariantCulture) : "none";

        card.Append(Invariant, $"<article class=\"wo-card fam-edge\" data-family=\"{family}\" data-ticker=\"{Escaped(order.Ticker)}\" data-listed=\"{DayOf(order.Listed)}\" data-price=\"{price}\" data-close=\"{close}\" data-last-day=\"{DayOf(order.LastDay)}\" data-gap=\"{(gap is { } apart ? apart.ToString("0.0000", CultureInfo.InvariantCulture) : "none")}\" data-met-again=\"{(again is null ? "false" : "true")}\" data-held-back=\"{(order.HeldBack ? "true" : "false")}\"{App.SinglePageApp.WaitingMarks(order.Status)}>");
        card.Append(Invariant, $"<a class=\"home-ticker name-link\" data-row=\"ticker\" href=\"#/chart/{Uri.EscapeDataString(order.Ticker)}\">{Escaped(order.Ticker)}</a>");
        card.Append(order.Company is { Length: > 0 } company
            ? CompanyName.Drawn(company, "home-co wo-co", "div", " data-row=\"company\"" + CompanyName.Whole(company))
            : "<div class=\"home-co wo-co\" data-row=\"company\">&#160;</div>");
        card.Append(Invariant, $"<div class=\"wo-badge\" data-row=\"setup\">{FamilyMark(order.Family)}{(order.HeldBack ? Formatted($"<span class=\"wo-state wo-stopped\">{Escaped(HeldBackState)}</span>") : Formatted($"<span class=\"wo-state\">{(order.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } ? EquityBrief.Core.Paper.OrderStatuses.NotRecordedLabel : WaitingState)}</span>"))}{(again is null ? string.Empty : Formatted($"<b class=\"wo-again\">{Escaped(HeldAgainView.AgainMark)}</b>"))}</div>");
        card.Append(Invariant, $"<div class=\"wo-rev\" data-row=\"revision\">{RevisionTags.Short(order.Family, order.Listed)}</div>");
        card.Append(Invariant, $"<p class=\"wo-cond\" data-row=\"buy\">{Escaped(WaitingCondition(order, night))}</p>");
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        card.Append(Invariant, $"<div class=\"wo-news\" data-row=\"news\">{(order.News is { } told ? OrderNewsLine.Drawn(told) : string.Empty)}</div>");
        // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
        card.Append(Invariant, $"<p class=\"bt-money\" data-row=\"money\"{App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact)}>{Escaped(App.SinglePageApp.WaitingMoney(order.Status) ?? "Its account sized none.")}</p>");

        if (order.Price is { } buy)
        {
            var filled = widest > 0m && gap is { } share ? Math.Clamp(share / widest, 0.02m, 1m) * 100m : 2m;

            card.Append(Invariant, $"<div class=\"wo-bar\" data-row=\"bar\" role=\"img\" aria-label=\"{Escaped(FarFrom(gap))} of {Escaped(Dollars(buy))}\"><div class=\"wo-bar-track\"><div class=\"wo-fill\" style=\"width:{filled.ToString("0.#", CultureInfo.InvariantCulture)}%\"></div></div><p class=\"wo-bar-labels\"><span>{(order.Ranged ? "Up to" : "Buy price")} {Escaped(Dollars(buy))}</span><span>{Escaped(gap is <= 0m ? AtItNow : ToGo(gap))}</span></p></div>");
        }
        else
        {
            card.Append("<div class=\"wo-bar\" data-row=\"bar\"></div>");
        }

        card.Append(OddsRow(order));
        card.Append("<div class=\"home-prices wo-plan\" data-row=\"plan\">");
        card.Append(order.Sale is { } parted ? SalePartsMark(parted) : string.Empty);

        // Each stop and take-profit's distance from the buy price, and beneath the plan how it tends to end, a row on every card.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        var odds = order.PlanOdds;
        var taking = order.PlanTakes;
        var probable = order.Price is { } probableFrom ? PlanOddsMark.ProbableRow(probableFrom, odds, " data-plan=\"probable\"") : string.Empty;

        foreach (var (key, label, value, _) in WaitingPlanRows(order))
        {
            var away = order.Price is { } from
                ? key == "stop" && order.PlanStop is { } under ? PlanOddsMark.Distance(from, under, odds)
                : key == "target" && taking is { } aim ? PlanOddsMark.Distance(from, aim, odds)
                : string.Empty
                : string.Empty;

            // The probable price stands right under the take-profit, or where the plan takes none before its time limit.
            // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
            if (key == "limit" && probable.Length > 0)
            {
                (card, probable) = (card.Append(probable), string.Empty);
            }

            card.Append(Invariant, $"<div data-plan=\"{key}\"><span>{Escaped(label)}</span><b class=\"{(key == "stop" ? "stop" : key == "buy" ? "buy" : "aim")}\"{(key switch { "stop" => App.SinglePageApp.FactMark(App.SinglePageApp.StopFact), "target" => App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact), _ => string.Empty })}>{Escaped(value)}</b>{away}</div>");

            if (key == "target" && probable.Length > 0)
            {
                (card, probable) = (card.Append(probable), string.Empty);
            }
        }

        card.Append(probable);

        card.Append("</div>");
        // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
        card.Append(Invariant, $"<div class=\"wo-plan-odds\" data-row=\"plan-odds\">{(odds is { } plan && order.Price is not null ? PlanOddsMark.Block(plan) : EquityBrief.Core.Loop.PlanOdds.SellsWithNoTimeLimit(order.Family) ? PlanOddsMark.None(EquityBrief.Core.Loop.PlanOdds.NoTimeLimit(order.Book?.SellsWhen)) : string.Empty)}</div>");
        card.Append(Invariant, $"<p class=\"wo-placed\" data-row=\"placed\">{Escaped(PlacedLine(order, setup, night))}</p>");
        // From the operator's correction of 2026-11-25, item 7, a stock met again keeps only its mark here: the sentence saying its
        // order stands and tonight's checks stand on its card among tonight's ideas.
        // see: A stock its setup's rules met again while its order waits stands among tonight's ideas, its waiting card keeping only its mark
        card.Append(Invariant, $"<div class=\"wo-why\" data-row=\"checks\">{(plain ? string.Empty : ChecksFold(order))}</div>");
        // From the operator's order of 2026-11-26 its plan on Tonight at its own address, the one its order's night stored.
        // see: See the plan opens the stock's plan on Tonight at its own address
        card.Append(Invariant, $"<a class=\"home-plan\" data-row=\"see-plan\" href=\"{Escaped(PlanHref(order.Ticker, universeWord))}\">See the plan</a>");

        return card.Append("</article>").ToString();
    }

    // The checks of the night that placed the order, folded under one line, "Why it qualified on 20 Nov (5 checks)", the count
    // read off the card that night stored; opened, they stand in a panel over the card's lower half. A night that stored no
    // checks for the order says so. A book's says why its night chose the stock, in the words that night's pages do.
    public static string ChecksFold(WaitingOrderView order)
    {
        if (order.Book is { } book)
        {
            return Fold(0, FormattableString.Invariant($"Why it was chosen on {order.Listed:d MMM}"), Formatted($"<p class=\"wo-none\">{Escaped(book.Why)}</p>"));
        }

        var count = order.Placing is { } placing ? AgainChecks(placing) : 0;
        var placed = order.Placing is { } stored && WhyItQualified(stored, FormattableString.Invariant($"On {order.Listed:d MMM}, when its order was placed")) is { Length: > 0 } drawn
            ? drawn
            : Formatted($"<p class=\"wo-none\">The night of {order.Listed:d MMM} stored no checks for this order.</p>");

        return Fold(count, FormattableString.Invariant($"Why it qualified on {order.Listed:d MMM}") + (count > 0 ? FormattableString.Invariant($" ({count} {(count == 1 ? "check" : "checks")})") : string.Empty), placed);
    }

    static string Fold(int checks, string summary, string opened) =>
        Formatted($"<details class=\"wo-fold\" data-checks=\"{checks}\"><summary>{Escaped(summary)}</summary><div class=\"wo-panel\"><button type=\"button\" class=\"wo-close\" aria-label=\"Close the checks\">Close</button>{opened}</div></details>");

    // From the operator's order of 2026-11-28 how often its rule's past orders this far away with as long left filled; empty
    // where none is read, so every card keeps the row.
    // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
    public static string OddsRow(WaitingOrderView order) =>
        Formatted($"<p class=\"wo-odds\" data-row=\"odds\">{Escaped(order.Odds ?? string.Empty)}</p>");

    // The highlighted line in the operator's words: "Buys only if it falls to $x." and, from their answers of 2026-11-28, item 5,
    // "Needs to fall x.x% from its last close of $x to reach its buy price of $x."
    // see: A waiting order's distance is said in one measure everywhere, the fall from its last close to its buy price
    // One in a range says the range it buys in or what is left of it on the night drawn, and one the news holds back on its last day
    // that nothing is bought.
    public static string WaitingCondition(WaitingOrderView order, DateOnly? night = null)
    {
        if (order.HeldAtTheEnd is { } nothing)
        {
            return nothing;
        }

        if (order.Ranged)
        {
            return order.BookCondition(night ?? order.Listed);
        }

        var buys = order.Price is { } price
            ? "Buys only if it falls to " + Dollars(price) + "."
            : "Buys only if it falls to a set level, which its plan could not place tonight.";

        return order.LastClose is { } last
            ? buys + (order.Price is { } at ? " " + PlanOrderWords.ToFall(at, last) : " Last close " + Dollars(last) + ".")
            : buys;
    }

    // "Placed <date> by <setup>. Cancelled if not filled by <date>, x trading days left."
    public static string PlacedLine(WaitingOrderView order, string setup, DateOnly? night)
    {
        var left = night is { } on ? PlanOrderWords.SessionsLeft(on, order.LastDay) : (int?)null;

        return FormattableString.Invariant($"Placed {order.Listed:d MMM} by {setup}. Cancelled if not filled by {order.LastDay:d MMM}")
            + (left is { } days ? FormattableString.Invariant($", {days} trading {(days == 1 ? "day" : "days")} left.") : ".");
    }

    // The rows of a waiting order's plan as a pick's card draws them: what it buys at, the close that sells it at a loss, and
    // its sale, the take-profit or the half exit's two rows and its time limit; a take-profit row in every card, saying it is
    // added at the next night where the plan holds none yet.
    public static IReadOnlyList<(string Key, string Label, string Value, string? Note)> WaitingPlanRows(WaitingOrderView order)
    {
        if (order.IsBook)
        {
            return BookPlanRows(order);
        }

        var rows = new List<(string Key, string Label, string Value, string? Note)>
        {
            ("buy", order.Ranged ? UpTo : "Buy if it dips to", order.Price is { } price ? Dollars(price) : "no price placed tonight", null),
            ("stop", "Sell if it closes below", order.Stop is { } stop ? Dollars(stop) : "placed from its buy price", null),
        };
        var sale = order.Sale is { } sold ? PlanSaleLines(sold) : [];

        foreach (var line in sale)
        {
            rows.Add((line.Key, line.Label, line.Value, line.Note));
        }

        if (!sale.Any(line => line.Key == "target"))
        {
            var limit = rows.FindIndex(row => row.Key == "limit");

            rows.Insert(limit < 0 ? rows.Count : limit, ("target", TakeProfitView.Label, TakeProfitNextNight, null));
        }

        return rows;
    }

    // What a book's order says of a stop or a take-profit no card of the night that placed it holds.
    const string SetWhenBought = "set when it is bought";

    // The same rows of a book's order: the most it pays, the exits its book places from that price or from the close it was chosen at,
    // and when its rule sells it otherwise.
    // see: One function states how an account sells and every page states an exit by it
    static IReadOnlyList<(string Key, string Label, string Value, string? Note)> BookPlanRows(WaitingOrderView order)
    {
        var taking = order.Book?.TakeProfit;
        var rows = new List<(string Key, string Label, string Value, string? Note)>
        {
            order.Price is { } top ? ("buy", UpTo, Dollars(top), null) : ("buy", "Buy", "at the next open", null),
            ("stop", TakeProfitView.AddedStopLabel, order.PlanStop is { } stop ? Dollars(stop) : SetWhenBought, null),
            ("target", taking?.LabelText ?? TakeProfitView.Label, taking is { } aim ? Dollars(aim.Price) : SetWhenBought, null),
        };

        if (taking is { Half: true, OtherHalf: { } other })
        {
            rows.Add(("other-half", TakeProfitView.OtherHalfLabel, other, null));
        }

        if (order.Book is { } book)
        {
            rows.Add(("limit", "Otherwise sell after", book.TimeLimit is { } days ? FormattableString.Invariant($"{days} trading days") : book.Sales.After, null));
        }

        return rows;
    }

    // The cards of a page's waiting orders lacking a buy price, a stop or a take-profit row, by stock.
    public static IReadOnlyList<string> WaitingCardsLackingARow(string page) =>
    [
        .. System.Text.RegularExpressions.Regex.Matches(page, "<article class=\"wo-card[^\"]*\"[^>]*data-ticker=\"([^\"]+)\".*?</article>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Where(card => !card.Value.Contains("data-plan=\"buy\"", StringComparison.Ordinal)
                || !card.Value.Contains("data-plan=\"stop\"", StringComparison.Ordinal)
                || !card.Value.Contains("data-plan=\"target\"", StringComparison.Ordinal))
            .Select(card => card.Groups[1].Value),
    ];

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Share(decimal? gap) => gap is { } apart ? FormattableString.Invariant($"{Math.Max(apart, 0m) * 100:0.0}%") : "no price";

    static string ToGo(decimal? gap) => PlanOrderWords.ToFallShort(gap);

    // An order whose last close stands at its price or under it, a book's most nights and any the news held back while its price came.
    const string AtItNow = "at or below it now";

    static string FarFrom(decimal? gap) => gap is <= 0m ? "at or below its buy price" : ToGo(gap) + " to its buy price";

    // From the operator's answers of 2026-11-16, item 1b: the box on a new pick that waits for a price, in their words, its
    // distance from their answers of 2026-11-28, item 5. One in a range says the range it buys in, or what is left of it, and where the
    // news given holds it back when it may still buy.
    public static string ZoneBox(ZoneBuy zone, DateOnly night, EquityBrief.Core.OrderNews.OrderNewsSaid? news = null)
    {
        if (zone.Ranged)
        {
            return zone.RangeWords(night, news) + " " + PlanOrderWords.ToFall(zone.Price, zone.LastClose);
        }

        var last = PlanOrderWords.LastDay(zone.PlacedOn ?? night, zone.Within);

        return FormattableString.Invariant($"Not bought unless the price falls to {Dollars(zone.Price)} by {last:d MMM yyyy}. {PlanOrderWords.ToFall(zone.Price, zone.LastClose)} If it rises from here, there is no trade.");
    }
}
