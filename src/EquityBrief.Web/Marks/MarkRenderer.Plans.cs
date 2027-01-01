using System.Text;

namespace EquityBrief.Web.Marks;

// One stock the rules hold a plan for on a night, as Tonight's list of every plan draws it: its group, new tonight, waiting
// to buy or already held; its setup and stock; the card its plan is drawn from, tonight's for a new idea or a held stock and
// the card stored on the night its order was placed for a waiting order, none where the store holds none; tonight's pick
// row for a new idea, the order for a waiting one, a book's buy for one its card's plan holds no card of; when it was
// placed or bought; whether its setup's rules met it again tonight; and tonight's close.
public sealed record PlanEntryView(string Group, string Family, string Ticker)
{
    public const string New = "new";

    public const string Waiting = "waiting";

    public const string Held = "held";

    // An order bought on the night drawn.
    // see: A stock bought on the night is drawn as bought on every page that night and never as waiting
    public const string BoughtToday = "bought";

    // An order of an earlier night that reached its price on the night drawn and that its account did not buy.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public const string Reached = "reached";

    public string? Company { get; init; }

    public DecisionCardView? Card { get; init; }

    // How the plan tends to end, as the plan odds step wrote it for the card's night.
    public PlanOddsView? Odds { get; init; }

    public FamilyPickCell? Pick { get; init; }

    public WaitingOrderView? Order { get; init; }

    public PlanlessBuyView? Planless { get; init; }

    public DateOnly? Since { get; init; }

    public bool MetAgain { get; init; }

    // A new idea bought only if its price dips to its buy price, as tonight's counts read it.
    public bool OnDip { get; init; }

    public decimal? Close { get; init; }

    // A book's holding bought on an earlier night, drawn at its own address and never listed or counted among the plans.
    public bool Holding { get; init; }

    // A held trade as its account holds it, from the one read of each order's state: what it paid and on which day, the stop and
    // take-profit it stands at and the night it was listed, which names the revision that placed it.
    // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
    public EquityBrief.Core.Paper.OrderStatus? Trade { get; init; }

    // A new idea's order as the rule's account holds it, placed on the night drawn; none where its account placed none.
    public EquityBrief.Core.Paper.OrderStatus? Placed { get; init; }

    // The one record of the order or trade it draws, whichever group it stands in.
    public EquityBrief.Core.Paper.OrderStatus? Status => Trade ?? Order?.Status ?? Placed;

    // What was read of the order's news for the next morning it could buy on, on a new plan's and a waiting one's alone.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public EquityBrief.Core.OrderNews.OrderNewsSaid? News { get; init; }

    // The card tonight's rules stored for a waiting order's stock they met again, whose line its plan states.
    public DecisionCardView? Again { get; init; }

    // The night its plan was placed: a waiting order's night, a held trade's
    // order's night; a new idea's is the night drawn.
    public DateOnly? Listed { get; init; }

    // The id the list's row and the plan it opens share, unique on the page.
    public string Id => ("plan-" + Group + "-" + Family + "-" + Ticker).ToLowerInvariant().Replace('.', '-').Replace(' ', '-');

    // A waiting order's fall to its buy price as a share of its last close, the one measure every page says.
    public decimal? Gap => EquityBrief.Core.Paper.PlanOrderWords.Gap(Order?.Price, Order?.LastClose);
}

// What of the list an address names: the filter, the entry of a stock the list holds more than once, and the earlier night whose
// page the list stands on, none on the newest night's, with the first session whose news the store still holds.
public sealed record PlansAsked(string? List = null, string? Of = null, DateOnly? Past = null, DateOnly? NewsFrom = null);

// From the operator's order of 2026-11-26 Tonight holds one list of every stock the rules hold a plan for, in three groups,
// and one plan design for every kind, each plan at its own address.
// see: Tonight lists every plan the rules hold on the night in one place, each at its own address in one design
public sealed partial class MarkRenderer
{
    // The address of one plan on Plans, on the index shown, and its old address on Tonight, which opens it.
    // see: The menu of the latest ideas holds Plans and Reached today, and Tonight's old addresses open Plans
    public const string PlanRoute = "#/plans/";

    public const string OldPlanRoute = "#/tonight/plan/";

    // A plan the newest night picked, which its header follows with the night it was picked.
    public const string NewWords = "New";

    public static string PlanHref(string ticker, string universeWord) =>
        PlanRoute + Uri.EscapeDataString(ticker) + "?" + App.Universes.Query + "=" + Uri.EscapeDataString(universeWord);

    // The groups' headings and filter words, in the list's order.
    static readonly (string Group, string Filter, string Heading)[] PlanGroups =
    [
        (PlanEntryView.New, NewWords, NewWords),
        (PlanEntryView.Waiting, "Waiting to buy", "Waiting to buy, nearest its buy price first"),
        (PlanEntryView.Held, "Already held", "Already held, met the rules again"),
        (PlanEntryView.BoughtToday, "Bought today", "Bought today"),
        (PlanEntryView.Reached, "Reached, not bought", "Reached its price today, not bought"),
    ];

    // What a stock bought on the night's stop and take-profit boxes say: they are set on the trade it bought.
    public const string SetOnTheTrade = "set on the trade";

    // The waiting orders the list shows before the rest are folded behind one line.
    public const int WaitingShown = 5;

    // An entry's word in its address, its group and its setup.
    static string EntryWord(PlanEntryView entry) => entry.Group + "-" + entry.Family;

    // The entry a plan's address names: the first in the list's order holding the ticker, or the list's first.
    public static PlanEntryView? Chosen(IReadOnlyList<PlanEntryView> entries, string? ticker) =>
        entries.FirstOrDefault(entry => string.Equals(entry.Ticker, ticker, StringComparison.OrdinalIgnoreCase)) ?? entries.FirstOrDefault();

    // Every plan from the latest night: the filter with each group's count, the list in its three groups, and beside it the plan chosen,
    // each other plan drawn and hidden until its row is chosen; full screen on a phone where the address names one.
    public string EveryPlan(IReadOnlyList<PlanEntryView> entries, DateOnly night, string universeWord, string? named, string? fallback = null, IReadOnlyDictionary<string, string>? levels = null, IReadOnlyList<PlanEntryView>? addressed = null, EquityBrief.Core.Paper.RuleAccounts? accounts = null, PlansAsked? asked = null, string freeCash = "")
    {
        var body = new StringBuilder();
        addressed ??= [];

        // The filter the address names, or the one that holds the plan it names; every plan where it names neither.
        // see: A plan opens on the filter that holds it with its row marked and its place said, and every filter and plan has an address of its own
        var filter = asked?.List is { } word && (word == EveryList || PlanGroups.Any(group => group.Group == word)) ? word : null;
        var within = filter is null or EveryList ? entries : [.. entries.Where(entry => entry.Group == filter)];

        // A plan the address names among the books' holdings, drawn at its address alone, where no listed plan holds the stock.
        var chosen = (named is not null && !entries.Any(entry => string.Equals(entry.Ticker, named, StringComparison.OrdinalIgnoreCase))
            ? addressed.FirstOrDefault(entry => string.Equals(entry.Ticker, named, StringComparison.OrdinalIgnoreCase))
            : null)
            ?? (asked?.Of is { } of ? entries.FirstOrDefault(entry => EntryWord(entry) == of && string.Equals(entry.Ticker, named, StringComparison.OrdinalIgnoreCase)) : null)
            ?? (named is null && filter is not (null or EveryList) ? within.FirstOrDefault() : Chosen(within.Any(entry => string.Equals(entry.Ticker, named, StringComparison.OrdinalIgnoreCase)) ? within : entries, named ?? fallback));
        var shownList = filter ?? (named is not null && chosen is not null && entries.Contains(chosen) ? chosen.Group : EveryList);

        // A stock the list holds twice names its entry beside its ticker from the second on, so each plan has an address of its own.
        var first = entries.GroupBy(entry => entry.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        string AddressOf(PlanEntryView entry)
        {
            var href = asked?.Past is { } past
                ? WithQuery(App.SinglePageApp.NightRoute + past.ToString("yyyy-MM-dd", Invariant) + "?" + App.Universes.Query + "=" + Uri.EscapeDataString(universeWord), "plan", entry.Ticker)
                : PlanHref(entry.Ticker, universeWord);

            return first[entry.Ticker] == entry ? href : WithQuery(href, EntryKey, EntryWord(entry));
        }

        // The list's own address, and a filter's.
        var baseHref = (asked?.Past is { } pastNight ? App.SinglePageApp.NightRoute + pastNight.ToString("yyyy-MM-dd", Invariant) : App.SinglePageApp.TonightRoute)
            + "?" + App.Universes.Query + "=" + Uri.EscapeDataString(universeWord);

        // The stock's one page with this plan shown on it, the plain page on the read-only copy and for a plan its night named no
        // night of.
        // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
        var indexName = App.Universes.Offered.FirstOrDefault(index => index.Word == universeWord)?.Name ?? App.Universes.Large.Name;

        string StockPage(PlanEntryView entry) =>
            !Copying && (entry.Listed ?? (entry.Group == PlanEntryView.New ? night : null)) is { } placed
                ? WithQuery(ChartOf(entry.Ticker), PlanKey, EquityBrief.Core.Paper.OrderStatuses.PlanWord(EquityBrief.Core.Paper.SetupNames.WhoOf(entry.Family, indexName), placed))
                : ChartOf(entry.Ticker);

        // Where a plan sits in the list shown, for the plan opened, and in its own group for each other.
        ListPlace? PlaceOf(PlanEntryView entry)
        {
            if (!entries.Contains(entry))
            {
                return null;
            }

            var list = entry == chosen ? shownList : entry.Group;
            var rows = entries.Where(one => list == EveryList || one.Group == list).ToArray();
            var at = Array.IndexOf(rows, entry);
            string Step(PlanEntryView one) => list == EveryList && !Copying ? WithQuery(AddressOf(one), ListKey, EveryList) : AddressOf(one);

            return at < 0 ? null : new ListPlace(list == EveryList ? "All" : PlanGroups.First(group => group.Group == list).Filter, at + 1, rows.Length, at > 0 ? Step(rows[at - 1]) : null, at + 1 < rows.Length ? Step(rows[at + 1]) : null);
        }

        var counts = PlanGroups.ToDictionary(group => group.Group, group => entries.Count(entry => entry.Group == group.Group), StringComparer.Ordinal);

        body.Append(Invariant, $"<section class=\"card tn-plans{(named is not null && chosen is not null ? " sheet" : string.Empty)}\" id=\"plans\" data-card=\"plans\" data-plans=\"{entries.Count}\" data-new=\"{counts[PlanEntryView.New]}\" data-waiting=\"{counts[PlanEntryView.Waiting]}\" data-held=\"{counts[PlanEntryView.Held]}\" data-bought=\"{counts[PlanEntryView.BoughtToday]}\" data-reached=\"{counts[PlanEntryView.Reached]}\" data-chosen=\"{Escaped(chosen?.Ticker ?? "none")}\" data-ld=\"{Escaped(baseHref)}\" data-ld-shown=\"{shownList}\">");
        body.Append(Invariant, $"<div class=\"card-h\"><div><h2>Every plan from {(asked?.Past is { } earlier ? "the night of " + earlier.ToString("d MMM yyyy", Invariant) : "the latest night")}</h2></div></div><div class=\"card-b\">");
        var reshuffled = entries.Count(entry => entry is { Group: PlanEntryView.New, Planless: not null, Family: EquityBrief.Core.Families.HeavyweightRule.Name or EquityBrief.Core.Families.QualityRule.Name });

        body.Append(Invariant, $"<p class=\"card-summary\" data-summary>{Escaped(PlansSaid(counts, reshuffled, RunningSettings.NewSince(App.Universes.Of(universeWord).Code, night).Count > 0))}</p>");
        body.Append("<p class=\"tn-sub\">Every stock the rules have a plan for: tonight's new ideas, orders still waiting from earlier nights, and trades already held that met the rules again. Pick one to see its full plan. Home's \"See the plan\" opens the same view.</p>").Append(freeCash);

        if (entries.Count == 0 && chosen is null)
        {
            return body.Append("</div></section>").ToString();
        }

        body.Append("<div class=\"pl-filter\" role=\"tablist\">");

        // Each filter a link to its own address; on the read-only copy, which holds no filtered page of its own, a button the same
        // script answers. A filter holding nothing is neither.
        foreach (var (list, words, count) in PlanGroups.Select(group => (group.Group, group.Filter, counts[group.Group])).Prepend((EveryList, "All", entries.Count)))
        {
            var on = list == shownList ? " class=\"on\" aria-selected=\"true\"" : string.Empty;
            var said = Formatted($"{Escaped(words)} <span class=\"n\">{count}</span>");

            body.Append(Copying || count == 0
                ? Formatted($"<button type=\"button\" role=\"tab\"{on} data-ld-list=\"{list}\" data-ld-words=\"{Escaped(words)}\"{(count == 0 ? " disabled" : string.Empty)}>{said}</button>")
                : Formatted($"<a role=\"tab\"{on} data-ld-list=\"{list}\" data-ld-words=\"{Escaped(words)}\" href=\"{Escaped(list == EveryList ? baseHref : WithQuery(baseHref, ListKey, list))}\">{said}</a>"));
        }

        var long_ = shownList == PlanEntryView.Waiting || (chosen is not null && entries.Where(entry => entry.Group == PlanEntryView.Waiting).Skip(WaitingShown).Contains(chosen));

        body.Append(Invariant, $"</div><div class=\"pl-grid\"><div class=\"pl-list{(long_ ? " all" : string.Empty)}\" aria-label=\"Plans\" data-ld-rows>");

        foreach (var (group, _, heading) in PlanGroups)
        {
            var rows = entries.Where(entry => entry.Group == group).ToArray();

            if (rows.Length == 0)
            {
                continue;
            }

            var onDip = group == PlanEntryView.New && rows.All(entry => entry.OnDip);

            var hidden = shownList == EveryList || shownList == group ? string.Empty : " hidden";

            body.Append(Invariant, $"<div class=\"pl-g\" data-g=\"{group}\"{hidden}>{Escaped(heading + (onDip ? ", bought only on a dip" : string.Empty))}</div>");

            foreach (var (entry, at) in rows.Select((entry, at) => (entry, at)))
            {
                var extra = group == PlanEntryView.Waiting && at >= WaitingShown;

                body.Append(PlanRow(entry, AddressOf(entry), night, entry == chosen, extra, hidden));
            }

            if (group == PlanEntryView.Waiting && rows.Length > WaitingShown)
            {
                body.Append(Invariant, $"<button type=\"button\" class=\"pl-more\" data-g=\"waiting\"{hidden}>and {rows.Length - WaitingShown} more, in the same order</button>");
            }
        }

        body.Append("</div>");

        foreach (var entry in entries.Concat(addressed.Where(held => !entries.Any(entry => entry.Ticker == held.Ticker))))
        {
            body.Append(PlanArticle(entry, night, entry == chosen, levels?.GetValueOrDefault(entry.Ticker), PlaceOf(entry), StockPage(entry), asked?.NewsFrom, accounts));
        }

        return body.Append("</div></div></section>").ToString();
    }

    // The plans counted in a sentence, each group apart; where none is held, those of the settings running now alone where a strategy's
    // began after the night, whose older ones' plans no page draws.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    static string PlansSaid(IReadOnlyDictionary<string, int> counts, int reshuffled, bool newer = false)
    {
        var all = counts.Values.Sum();

        return all == 0
            ? newer
                ? "No stock holds a plan tonight from the settings running now."
                : "No stock holds a plan tonight: no setup found a new idea, no order waits for its price and no stock already held met the rules again."
            : Formatted($"{Counted(all, "plan", "plans")}: {counts[PlanEntryView.New]} new{(reshuffled == 0 ? string.Empty : Formatted($", {reshuffled} of them from the monthly books' reshuffle"))}, {counts[PlanEntryView.Waiting]} waiting to buy, {counts[PlanEntryView.BoughtToday]} bought today and {counts[PlanEntryView.Held]} already held that met the rules again.")
                + (counts[PlanEntryView.Reached] is var reached and > 0 ? Formatted($" {reached} {(reached == 1 ? "order reached its price today and was" : "orders reached their price today and were")} not bought.") : string.Empty);
    }

    // A row of the list: the ticker, the company, the setup with its swatch, and its figure: the price a new idea buys at, how
    // far a waiting order is from its price and its days left, a held trade's move since it was bought; and the night its plan
    // was placed, which the picks proof reads it by.
    // see: Plans' rows each carry the night their plan was placed, and the picks proof reads them by it
    static string PlanRow(PlanEntryView entry, string href, DateOnly night, bool on, bool extra, string hidden)
    {
        var figure = entry.Group switch
        {
            // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
            PlanEntryView.Waiting when entry.Order?.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded } => Escaped(EquityBrief.Core.Paper.OrderStatuses.NotRecordedLabel),
            PlanEntryView.Waiting => WaitingFigure(entry, night),
            PlanEntryView.Held => HeldFigure(entry),
            PlanEntryView.BoughtToday => Formatted($"Bought on {night.ToString("d MMM", Invariant)}<br><small>{(entry.Order?.Paid is { } paid ? "at $" + Price(paid) : "its fill not stored")}</small>"),
            PlanEntryView.Reached => Formatted($"Reached on {night.ToString("d MMM", Invariant)}<br><small>not bought</small>"),
            _ => NewFigure(entry),
        };
        var company = entry.Company is { Length: > 0 } named ? CompanyWords.Short(named) : string.Empty;
        var listed = entry.Listed ?? (entry.Group == PlanEntryView.New ? night : null);

        return Formatted($"<a class=\"pl-row{(on ? " on" : string.Empty)}{(extra ? " pl-extra" : string.Empty)}\" href=\"{Escaped(href)}\" data-plan-id=\"{Escaped(entry.Id)}\" data-g=\"{entry.Group}\" data-ticker=\"{Escaped(entry.Ticker)}\" data-family=\"{Escaped(entry.Family)}\" data-listed=\"{(listed is { } placed ? DayOf(placed) : "none")}\"{(entry.Group == PlanEntryView.BoughtToday ? App.SinglePageApp.StateMarks(EquityBrief.Core.Paper.OrderStatus.Bought, entry.Order?.Status) : entry.Group == PlanEntryView.Waiting ? App.SinglePageApp.WaitingMarks(entry.Order?.Status) : string.Empty)} data-ld-row=\"{Escaped(entry.Id)}\"{(on ? " aria-current=\"true\"" : string.Empty)}{hidden}><span class=\"r-t\">{Escaped(entry.Ticker)}</span>{CompanyName.Drawn(company, "r-co")}<span class=\"r-fam\"><i class=\"fam-swatch\" data-family=\"{Escaped(entry.Family)}\"></i>{Escaped(FamilyName(entry.Family))}{(entry.MetAgain ? " <span class=\"r-again\">met again</span>" : string.Empty)}{AlsoHeldMark(entry, "r-again r-also")}{(entry.News is { Held: true } ? Formatted($" <span class=\"r-again r-back\" data-held-back>{Escaped(EquityBrief.Core.OrderNews.HeldWords.Opening)}</span>") : string.Empty)}</span><span class=\"r-fig\">{figure}</span></a>");
    }

    // From the operator's ruling of 2026-12-05 a new idea another setup's account holds or has ordered names that setup.
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    static string AlsoHeldMark(PlanEntryView entry, string kind) =>
        entry.Group == PlanEntryView.New && entry.Card?.HeldAgain is { AlsoWords: { } words } held
            ? Formatted($" <span class=\"{kind}\" data-also-held=\"{Escaped(held.Family)}\">{Escaped(words)}</span>")
            : string.Empty;

    static string NewFigure(PlanEntryView entry)
    {
        if (entry.Card?.Zone is { Ranged: true } range)
        {
            return Formatted($"{EquityBrief.Core.Loop.BookRanges.ListWords(range.Price)}<br><small>last close ${Price(range.Close)}</small>");
        }

        if (entry.Card?.Zone is { NoBuy: false } zone)
        {
            var below = zone.Close > 0 ? (zone.Close - zone.Price) / zone.Close : 0m;

            return Formatted($"Buys at ${Price(zone.Price)}<br><small>{Math.Abs(below * 100):0.0}% {(below >= 0 ? "below" : "above")} the close</small>");
        }

        if (entry.Card?.Zone is { NoBuy: true })
        {
            return "No buy tonight<br><small>its levels set no price</small>";
        }

        var last = entry.Close ?? entry.Card?.Entry ?? entry.Planless?.Close;

        // A live book's buy in its range says the most it pays.
        // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
        if (entry.Planless?.Ceiling is { } ceiling)
        {
            return Formatted($"{EquityBrief.Core.Loop.BookRanges.ListWords(ceiling)}<br><small>{(last is { } closed ? "last close $" + Price(closed) : string.Empty)}</small>");
        }

        return Formatted($"Buys at the next open<br><small>{(last is { } close ? "last close $" + Price(close) : "at whatever price it opens")}</small>");
    }

    static string WaitingFigure(PlanEntryView entry, DateOnly night)
    {
        var left = DaysLeft(entry, night);

        return Formatted($"{Escaped(EquityBrief.Core.Paper.PlanOrderWords.ToFallShort(entry.Gap))}<br><small>{(left is { } days ? Counted(days, "trading day left", "trading days left") : "its last day not read")}</small>");
    }

    static string HeldFigure(PlanEntryView entry)
    {
        if (entry.Card?.HeldAgain is { Fill: { } fill } held && (held.LastClose ?? entry.Close) is { } close && fill > 0)
        {
            var moved = (close - fill) / fill;

            return Formatted($"<span class=\"{(moved >= 0 ? "gain" : "loss")}\">{EquityBrief.Core.SignedFigure.Of(moved * 100, "0.0").Replace('-', '−')}%</span><br><small>in price since bought</small>");
        }

        return "Bought<br><small>its fill not stored</small>";
    }

    // A waiting order's fill odds on its plan, whose sentence before them already says how far above its price it stands and
    // the days it has left: the odds alone where it does.
    public static string OddsAfterTheDistance(string odds, bool said) =>
        said && odds.IndexOf(". ", StringComparison.Ordinal) is var at and >= 0 ? odds[(at + 2)..] : odds;

    // The trading days a waiting order has left after tonight, its last day among them.
    static int? DaysLeft(PlanEntryView entry, DateOnly night) =>
        entry.Order is { } order ? EquityBrief.Core.Bars.ExchangeClosures.SessionsUntil(night, order.LastDay) : null;

    // One plan, the same design for every kind: its header, its buy condition, the price line, the four plan figures, why it is
    // here, and tabs for sizing and exits, why it qualified, what could go wrong, its setup's record and the operator's trade.
    public string PlanArticle(PlanEntryView entry, DateOnly night, bool shown, string? levels = null, ListPlace? place = null, string? stockHref = null, DateOnly? newsFrom = null, EquityBrief.Core.Paper.RuleAccounts? accounts = null)
    {
        var body = new StringBuilder();
        var card = entry.Card;
        var setup = SetupOf(entry.Family);
        var company = entry.Company ?? entry.Pick?.Row.Distance?.Name ?? entry.Planless?.Company;
        // Every card names the revision that placed its order: a new idea's the one running on the night drawn, and every other's
        // the one running on the night its order was listed, a book's holding with no order drawn by the day it was bought.
        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        var fresh = entry.Group == PlanEntryView.New;
        var revision = RevisionTags.For(entry.Family, fresh ? night : entry.Trade?.Listed ?? entry.Listed ?? entry.Since ?? night, order: !fresh);

        body.Append(Invariant, $"<article class=\"pl-plan fam-edge{(shown ? " on" : string.Empty)}\" id=\"{Escaped(entry.Id)}\" data-plan=\"{Escaped(entry.Ticker)}\" data-g=\"{entry.Group}\" data-family=\"{Escaped(entry.Family)}\" data-card-night=\"{(card is null ? "none" : DayOf(card.Night))}\"{StatusMarks(entry)}{(shown ? string.Empty : " hidden" + OpenedParts.On("plan-" + entry.Id))}>");
        body.Append("<button type=\"button\" class=\"pl-back\" data-ld-back>← All plans</button>");
        body.Append(place is { } sits ? PlaceNav(sits) : string.Empty);
        body.Append("<header class=\"pp-h\"><div>");
        body.Append(Invariant, $"<h3><span class=\"pp-t\">{Escaped(entry.Ticker)}</span> {CompanyName.Drawn(company, "pp-co")}</h3>");
        // A stock another setup passed as well carries that setup's label, as its row of tomorrow's buys did.
        var also = string.Concat((entry.Pick?.Also ?? []).Select(label => Formatted($" <span class=\"also-family\" data-also=\"{Escaped(label)}\">{Escaped(AlsoWords(label))}</span>"))) + AlsoHeldMark(entry, "also-family");

        body.Append(Invariant, $"<p class=\"pp-meta\"><span class=\"pp-fam\"><i class=\"fam-swatch\" data-family=\"{Escaped(entry.Family)}\"></i>{Escaped(FamilyName(entry.Family))}</span>{also}{revision}<span class=\"pp-st\" data-state=\"{entry.Group}\">{Escaped(StateWords(entry, night))}</span>{(entry.Pick?.Row.Suspect is { } suspect ? SuspectMark(suspect) : string.Empty)}</p>");
        body.Append(Invariant, $"</div><div class=\"pp-links\"><a class=\"open-stock\" href=\"{Escaped(stockHref ?? ChartOf(entry.Ticker))}\">Open {Escaped(entry.Ticker)}'s page</a>{(entry.Pick is { } chosenPick && !Copying ? ReportPart(chosenPick.Row) : string.Empty)}</div></header>");

        if (entry is { Group: PlanEntryView.Waiting, Planless: null } && card is null)
        {
            body.Append(Invariant, $"<p class=\"pp-none\" data-no-placed-plan>The store holds no plan from the night this order was placed, {(entry.Order?.Listed is { } listed ? listed.ToString("d MMM yyyy", Invariant) : "an earlier night")}. What is drawn here is the order as it was stored; nothing is worked out again from tonight's figures.</p>");
        }

        body.Append(Invariant, $"<p class=\"pp-cond\">{Escaped(Condition(entry, night))}</p>");
        body.Append(entry.News is { } itsNews ? OrderNewsLine.Drawn(itsNews) : string.Empty);
        body.Append(entry.Again is { HeldAgain: { } metAgain } metTonight ? Formatted($"<p class=\"pp-note pp-again\">{Escaped(metAgain.Line(entry.Ticker, metTonight.Family, OtherNight(metTonight, night)))}</p>") : string.Empty);

        // An earlier night's page draws the exits the plan had that night, and says apart what it was given since.
        // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
        body.Append(entry.Status?.AddedLater is { } added ? Formatted($"<p class=\"pp-note\" data-since><b>Since then:</b> {Escaped(added.Words)}</p>") : string.Empty);
        var ladder = Ladder(entry);
        var captioned = ladder.Contains("<figcaption", StringComparison.Ordinal);

        body.Append(ladder);
        body.Append(FourFigures(entry, night, accounts));
        body.Append(WhyHere(entry, night, newsFrom));

        if (Copying)
        {
            body.Append(card is null ? string.Empty : PlainCard(card, entry.Pick, linked: false));

            return body.Append("</article>").ToString();
        }

        if (entry.Planless is { } book)
        {
            body.Append(Invariant, $"<section class=\"pp-book\"><p>{Escaped(book.Sells)}. Its book's holdings and how it is reshuffled are on its setup's row below. <a href=\"{book.Href}\">Open its row</a></p>{SetupRecordBox(book.LongRecord)}</section>");

            if (card is null)
            {
                return body.Append("</article>").ToString();
            }
        }

        if (card is null)
        {
            body.Append(entry.Group == PlanEntryView.Waiting ? string.Empty : "<p class=\"pp-note\">Its night stored no card for it, so its checks and its record are not drawn.</p>");

            return body.Append("</article>").ToString();
        }

        // A waiting order's checks are those of the night it was placed and a book's holding's those of its pick's night, each said as
        // that night's.
        var thatNight = OtherNight(card, night);
        var checks = ChecksAndPlanApart(card) + OtherChecks(card);

        if (thatNight is not null)
        {
            checks = AsThatNight(checks);
        }

        var checkedOn = thatNight is { } on
            ? "The rule's checks on the night of " + on.ToString("d MMM yyyy", Invariant) + (entry.Holding ? ", when it was picked" : ", when its order was placed") + ", each against its floor."
            : "The rule's checks at tonight's close, each against its floor.";

        var panels = new (string Key, string Tab, string Html)[]
        {
            ("size", "Sizing and exits", ThePlan(card, setup, entry.Pick, levels is not null, rewardLines: !captioned) + (levels ?? string.Empty) + (card.HeldAgain is { } held ? Formatted($"<p class=\"pp-note\">{Escaped(held.Line(entry.Ticker, card.Family, thatNight))}</p>") : string.Empty)),
            ("checks", "Why it qualified", Formatted($"<p class=\"pp-note\" data-checks-when=\"{(thatNight is { } read ? DayOf(read) : "tonight")}\">{Escaped(checkedOn)}</p>") + (checks.Length > 0 ? checks : "<p class=\"pp-note\">Its card holds no line of checks.</p>")),
            ("risks", "What could go wrong", card.Unplaced ? NoOrderLine(card) : Hits(card) is { Length: > 0 } hits ? hits : "<p class=\"pp-note\">Nothing the store holds falls inside this trade's hold.</p>"),
            ("record", "Its setup's record", RuleRecord(card) + SetupRecordBox(card.LongRecord) + ScorePart(card, setup) + (card.Behind is { } behind ? Compares(behind) : string.Empty) + Formatted($"<p class=\"pp-note\">{Escaped(RecordNote)}</p>")),
            ("mine", "Your trade", OperatorRecord(card) + Taken(card) + (card.Fill is { } fill ? Formatted($"<p class=\"card-fill\" data-fill>{Escaped(fill)}</p>") : string.Empty) is { Length: > 0 } mine ? mine : "<p class=\"pp-note\">Bought this stock? Record it on the stock's full page, and each night follows your trade by the setup's own exits.</p>"),
        };

        // The tabs hold the card's own parts, under the card its night stored. From the operator's order of 2026-11-28 the card's
        // sentence is not drawn here, the header, the buy condition and why it is here saying each of its facts; nor, where the
        // price line's caption says them, the traded plan's reward line, its risk of $1 against what it makes and the share it
        // must reach its take-profit first.
        // see: A plan view says each thing once, the card's sentence and the traded plan's reward line left to the parts above that say them
        body.Append(Invariant, $"<div class=\"decision-card\" data-index=\"{Escaped(card.Index)}\" data-family=\"{Escaped(card.Family)}\" data-ticker=\"{Escaped(card.Ticker)}\" data-night=\"{DayOf(card.Night)}\"{(card.Unplaced ? NoOrderMark : string.Empty)}>");
        body.Append("<nav class=\"pp-tabs\" role=\"tablist\">");

        foreach (var (key, tab, _) in panels)
        {
            body.Append(Invariant, $"<button type=\"button\" data-p=\"{key}\"{(key == "size" ? " class=\"on\"" : string.Empty)}>{Escaped(tab)}</button>");
        }

        body.Append("</nav>");

        foreach (var (key, _, html) in panels)
        {
            body.Append(Invariant, $"<section class=\"pp-panel{(key == "size" ? " on" : string.Empty)}\" data-p=\"{key}\">{html}</section>");
        }

        return body.Append("</div></article>").ToString();
    }

    // The night a card is of where that is not the night drawn.
    static DateOnly? OtherNight(DecisionCardView card, DateOnly night) => card.Night == night ? null : card.Night;

    // Words a card stored on an earlier night, said as that night's.
    public static string AsThatNight(string html) =>
        html.Replace("tonight's", "that night's", StringComparison.Ordinal)
            .Replace("Tonight's", "That night's", StringComparison.Ordinal)
            .Replace(" tonight", " that night", StringComparison.Ordinal)
            .Replace("Tonight ", "That night ", StringComparison.Ordinal);

    // The plan's state on its header: new with the night that picked it, waiting since the night its order was placed, held since it was bought, and
    // that its setup's rules met it again tonight where they did.
    // see: The menu of the latest ideas holds Plans and Reached today, and Tonight's old addresses open Plans
    static string StateWords(PlanEntryView entry, DateOnly night)
    {
        var state = entry.Group switch
        {
            PlanEntryView.Waiting => entry.Since is { } placed ? "Waiting since " + placed.ToString("d MMM", Invariant) : "Waiting",
            PlanEntryView.Held => entry.Since is { } bought ? "Held since " + bought.ToString("d MMM", Invariant) : "Bought on an earlier night",
            PlanEntryView.BoughtToday => "Bought on " + night.ToString("d MMM", Invariant),
            PlanEntryView.Reached => "Reached its price on " + night.ToString("d MMM", Invariant) + ", not bought",
            _ => NewWords + " · picked " + night.ToString("d MMM", Invariant),
        };

        state = entry.MetAgain || entry.Group == PlanEntryView.Held && !entry.Holding ? state + " · met the rules again tonight" : state;

        return entry.News is { Held: true } ? state + " · " + EquityBrief.Core.OrderNews.HeldWords.Opening : state;
    }

    const string NotYetFilled = "Its order has not been filled, so nothing is bought yet and no second order is placed.";

    // The buy condition in one sentence: the price a plan waits for and its last day with tonight's close, a buy at the next
    // open at whatever price it opens, a held trade's fill and where tonight's close stands from it.
    static string Condition(PlanEntryView entry, DateOnly night)
    {
        if (entry.Holding)
        {
            // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
            return Formatted($"{(entry.Trade is { BoughtOn: { } on, Paid: { } paid } trade ? Formatted($"Bought on {on.ToString("d MMM", Invariant)} at ${Price(paid)}, chosen at the reshuffle of {trade.Listed.ToString("d MMM", Invariant)}") : Formatted($"Held since {entry.Since?.ToString("d MMM", Invariant) ?? "an earlier night"}, chosen at a reshuffle"))}.{(entry.Close is { } close ? Formatted($" Tonight's close was ${Price(close)}.") : string.Empty)} It is sold by its book's own exits.");
        }

        if (entry.Group == PlanEntryView.Held && entry.Card?.HeldAgain is { } held)
        {
            return held.Fill is { } fill
                ? Formatted($"Bought on {(held.BoughtOn ?? held.Night)?.ToString("d MMM", Invariant) ?? "an earlier night"} at ${Price(fill)}.{((held.LastClose ?? entry.Close) is { } close ? Formatted($" Tonight's close was ${Price(close)}.") : string.Empty)} It is sold by its own exits; nothing buys it again until that trade ends.")
                : NotYetFilled;
        }

        // From the operator's order of 2026-11-28 an order filled on the night says it was bought, and one still waiting how often
        // its rule's past orders this far away with as long left filled.
        // see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
        if (entry.Order is { Bought: { } bought })
        {
            return bought + ". It is sold by its own exits from here.";
        }

        // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
        if (entry.Group == PlanEntryView.Reached && entry.Order?.Status is { } reached)
        {
            return reached.Words + ". Nothing was bought, and the order waits no longer.";
        }

        // An order the news holds back on its last day buys nothing, whatever price it waits for.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        if ((entry.Order?.HeldAtTheEnd ?? (entry.News is { Held: true } told && entry.Placed is { LastDay: { } ends } && told.Day >= ends ? EquityBrief.Core.OrderNews.HeldWords.OnItsLastDay(told.Day) : null)) is { } nothing)
        {
            return nothing;
        }

        // An order in a range says what is left of it.
        // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
        if (entry.Order is { Ranged: true } booked)
        {
            return booked.BookCondition(night);
        }

        if (entry.Order is { } order)
        {
            var left = DaysLeft(entry, night);

            return (order.Price is { } price
                ? Formatted($"Bought only if the price falls to ${Price(price)} by {order.LastDay.ToString("d MMM", Invariant)}.{(order.LastClose is { } close ? " " + EquityBrief.Core.Paper.PlanOrderWords.ToFall(price, close) : string.Empty)}{(left is { } days ? " " + Capitalised(Counted(days, "trading day is left.", "trading days are left.")) : string.Empty)} If it never gets there, nothing is bought.")
                : Formatted($"Bought only if the price falls to a set level, which its plan could not place; cancelled if not filled by {order.LastDay.ToString("d MMM", Invariant)}.")) + (order.Odds is { } odds ? " " + OddsAfterTheDistance(odds, order.Price is not null) : string.Empty);
        }

        if (entry.Card?.Zone is { NoBuy: false } zone)
        {
            return ZoneBox(zone, entry.Card.Night, entry.News) + (zone.Ranged ? string.Empty : " If it never gets there, nothing is bought.");
        }

        if (entry.Card?.Zone is { NoBuy: true })
        {
            return NoBuyTonight;
        }

        // A stock met again on an order no account's record holds is bought by nothing tonight.
        if (entry.Card is { Unplaced: true })
        {
            return NotYetFilled;
        }

        var last = entry.Close ?? entry.Card?.Entry ?? entry.Pick?.Buy ?? entry.Planless?.Close;

        // A live book's buy in its range states its price in the operator's words.
        // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
        if (entry.Planless is { Ceiling: { } ceiling } ranged)
        {
            return BookOrderWords.Buys(ceiling, ranged.Floor, LastDayOf(entry, night), onItsNight: true, heldFirst: false, entry.News) + (last is { } closed ? Formatted($" Tonight's close was ${Price(closed)}.") : string.Empty);
        }

        return EquityBrief.Core.Loop.BookRanges.AtAnyOpen + (last is { } at ? Formatted($" Tonight's close was ${Price(at)}.") : string.Empty);
    }

    // The last day a book's buy of the night waits, its order's own where its account placed one.
    static DateOnly LastDayOf(PlanEntryView entry, DateOnly night) =>
        entry.Placed?.LastDay ?? PlanOrderWords.LastDay(night, EquityBrief.Core.Loop.BuyRanges.OrderSessions);

    // The plan's four prices as the price line draws them: its stop, its buy, the last close and its take-profit.
    static (decimal? Stop, decimal? Buy, decimal? Close, decimal? TakeProfit) Prices(PlanEntryView entry)
    {
        var card = entry.Card;

        // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
        if (entry.Group == PlanEntryView.Held && entry.Trade is { } trade)
        {
            return (trade.Stop, trade.Paid, card?.HeldAgain?.LastClose ?? entry.Close, trade.TakeProfit);
        }

        if (entry.Group == PlanEntryView.Held && card?.HeldAgain is { } held)
        {
            return (held.Stop ?? card.Stop, held.Fill, held.LastClose ?? entry.Close, held.TakeProfit ?? card.TakeProfit?.Price ?? card.Target);
        }

        // One bought on the night stands at the exits its account set from the price it paid, as the stock's page and Accounts draw it.
        if (entry.Group == PlanEntryView.BoughtToday && entry.Order is { Status: { Kind: EquityBrief.Core.Paper.OrderStatus.Bought } bought } filled)
        {
            return (bought.Stop, bought.Paid ?? filled.Price, filled.LastClose, bought.TakeProfit);
        }

        if (entry.Order is { IsBook: true } booked)
        {
            return (booked.PlanStop, booked.Price, booked.LastClose, booked.PlanTakes);
        }

        if (entry.Order is { } order)
        {
            return (order.Stop ?? order.Sale?.Stop ?? card?.Stop, order.Price, order.LastClose, SellsAt(order.Sale ?? card?.Sale, card?.TakeProfit?.Price));
        }

        if (entry.Planless is { } book)
        {
            return (book.Stop, book.Ceiling, book.Close, book.TakeProfit?.Price);
        }

        var sale = card?.Sale;
        decimal? buy = card?.Zone is { NoBuy: false } zone ? zone.Price : null;

        // A new idea its account placed an order for stands at that order's exits, which Orders and Home draw.
        return (
            entry.Placed?.Stop ?? sale?.Stop ?? card?.Stop ?? entry.Pick?.Stop,
            buy,
            entry.Close ?? card?.Entry ?? entry.Pick?.Buy,
            entry.Placed?.TakeProfit ?? SellsAt(sale, card?.TakeProfit?.Price ?? card?.Target ?? entry.Pick?.Target));
    }

    // The price a plan takes profit at: its order's own, and none where that order takes none, whatever price its rule names. A plan
    // holding no order is read as given.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    static decimal? SellsAt(PlanSaleView? sale, decimal? named) => sale is { } own ? own.TakeProfit?.Price ?? own.Aim : named;

    // The price line: where the stop, the buy, the last close and the take-profit sit against one another, and beneath it the
    // reward against the risk from the buy and the share of the time it must reach its take-profit first to break even.
    static string Ladder(PlanEntryView entry)
    {
        var (stop, buy, close, take) = Prices(entry);
        var marks = new List<(string Kind, string Label, decimal Price)>();

        if (stop is { } s) { marks.Add(("stop", "Stop", s)); }
        if (buy is { } b) { marks.Add(("buy", entry.Group == PlanEntryView.Held ? "Bought" : "Buy", b)); }
        if (close is { } c) { marks.Add(("now", "Last close", c)); }
        if (take is { } t) { marks.Add(("tp", "Take profit", t)); }

        if (marks.Count < 2)
        {
            return string.Empty;
        }

        var low = marks.Min(mark => mark.Price);
        var high = marks.Max(mark => mark.Price);
        var html = new StringBuilder("<figure class=\"pp-ladder\" aria-label=\"Where the plan's prices sit\"><div class=\"lad\"><span class=\"lad-bar\"></span>");

        foreach (var (kind, label, price) in marks)
        {
            var at = high == low ? 50m : 4m + (92m * (price - low) / (high - low));

            html.Append(Invariant, $"<span class=\"lad-m {kind}\" data-{kind}=\"{price.ToString(Invariant)}\" style=\"left:calc(var(--lad-in) + (100% - 2 * var(--lad-in)) * {(at / 100m).ToString("0.###", Invariant)})\"><i></i><b>{label}</b><em>${Price(price)}</em></span>");
        }

        html.Append("</div>");

        var from = buy ?? close;

        if (from is { } start && stop is { } floor && take is { } aim && start > floor && aim > start)
        {
            var ratio = (aim - start) / (start - floor);

            html.Append(Invariant, $"<figcaption data-reward-to-risk=\"{ratio.ToString("0.00", Invariant)}\">From the {(buy is null ? "last close" : entry.Group == PlanEntryView.Held ? "fill" : "buy")}, the stop is ${Price(start - floor)} down and the take-profit ${Price(aim - start)} up: {ratio.ToString("0.00", Invariant)} times the risk. {Escaped(EquityBrief.Core.Cards.PlanWords.BreakEvenSaid(ratio, "its take-profit"))}</figcaption>");
        }

        return html.Append("</figure>").ToString();
    }

    // When a close past a plan's stop or take-profit sells it, as its account sells: at that close or at the next day's open.
    // see: One function states how an account sells and every page states an exit by it
    public static string SoldAfter(bool atThatClose) => atThatClose ? "sold " + EquityBrief.Core.Paper.HowItSells.Short(true) : "sold at the next day's open";

    // The state a plan is drawn in by its group, with its record's key; none where no account holds an order or trade of it, a trade
    // its rule's own list alone keeps among them.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    static string StatusMarks(PlanEntryView entry)
    {
        if (entry.Status is not { Who.Length: > 0 } held)
        {
            return string.Empty;
        }

        return entry.Group switch
        {
            PlanEntryView.Held or PlanEntryView.BoughtToday => App.SinglePageApp.StateMarks(held.Kind == EquityBrief.Core.Paper.OrderStatus.NotRecorded ? held.Kind : EquityBrief.Core.Paper.OrderStatus.Bought, held),
            PlanEntryView.Reached => App.SinglePageApp.StateMarks(held.Kind == EquityBrief.Core.Paper.OrderStatus.NotRecorded ? held.Kind : EquityBrief.Core.Paper.OrderStatuses.Unbought(held), held),
            _ => App.SinglePageApp.WaitingMarks(held),
        };
    }

    // What a buy in a range is headed: the most it pays.
    public const string UpTo = "Buy at up to";

    // The four plan figures: what it buys at, the close that sells it at a loss, the price it takes profit at, and how long it
    // is held otherwise.
    static string FourFigures(PlanEntryView entry, DateOnly night, EquityBrief.Core.Paper.RuleAccounts? accounts)
    {
        var card = entry.Card;
        var (stop, buy, _, take) = Prices(entry);
        var html = new StringBuilder("<dl class=\"pp-plan\">");

        void Figure(string kind, string term, string value, string? note, string? fact = null) =>
            html.Append(Invariant, $"<div data-figure=\"{kind}\"><dt>{Escaped(term)}</dt><dd class=\"{kind}\"{(fact is null ? string.Empty : App.SinglePageApp.FactMark(fact))}>{Escaped(value)}</dd>{(note is null ? string.Empty : Formatted($"<small>{Escaped(note)}</small>"))}</div>");

        // A stock met again on an order no account's record holds has no plan of its own to state a figure of.
        // see: A stock its rule's live account already holds is drawn as met again on every page and never ordered twice
        if (entry is { Order: null, Trade: null, Card.Unplaced: true })
        {
            Figure("buy", "Buy", "Not bought yet", entry.Since is { } listed ? "its order of " + listed.ToString("d MMM", Invariant) + " has not been filled" : "its order has not been filled");

            return html.Append("</dl>").ToString();
        }

        if (entry.Group == PlanEntryView.Held)
        {
            Figure("buy", "Bought at", buy is { } fill ? "$" + Price(fill) : "not stored", (entry.Trade?.BoughtOn ?? card?.HeldAgain?.BoughtOn) is { } on ? "on " + on.ToString("d MMM", Invariant) : null);
        }
        else if (entry.Group == PlanEntryView.BoughtToday && entry.Order is { } boughtOrder)
        {
            Figure("buy", "Bought at", (boughtOrder.Paid ?? buy) is { } paid ? "$" + Price(paid) : "not stored", "on " + night.ToString("d MMM", Invariant));
        }
        else if (entry.Group == PlanEntryView.Reached)
        {
            Figure("buy", "Reached its buy at", buy is { } reachedAt ? "$" + Price(reachedAt) : "a set level", "on " + night.ToString("d MMM", Invariant) + ", not bought");
        }
        else if (entry.Order is { Ranged: true, Price: { } top } booked)
        {
            Figure("buy", UpTo, "$" + Price(top), booked.BookWhen(night));
        }
        else if (entry.Order is { } order)
        {
            Figure("buy", "Buy if it dips to", buy is { } price ? "$" + Price(price) : "a set level", "by " + order.LastDay.ToString("d MMM", Invariant));
        }
        else if (card?.Zone is { Ranged: true, PlacedOn: null } within)
        {
            Figure("buy", UpTo, "$" + Price(within.Price), BookOrderWords.When(within.Floor, LastDayOf(entry, card.Night), onItsNight: true, heldFirst: false, entry.News));
        }
        else if (card?.Zone is { Ranged: true } stands)
        {
            Figure("buy", UpTo, "$" + Price(stands.Price), stands.WithinWords);
        }
        else if (card?.Zone is { NoBuy: false } zone)
        {
            Figure("buy", "Buy if it dips to", "$" + Price(zone.Price), Formatted($"within {zone.Within} trading days, by ") + PlanOrderWords.LastDay(zone.PlacedOn ?? card.Night, zone.Within).ToString("d MMM", Invariant));
        }
        else if (entry.Planless is { Ceiling: { } ceiling } ranged)
        {
            Figure("buy", UpTo, "$" + Price(ceiling), BookOrderWords.When(ranged.Floor, LastDayOf(entry, night), onItsNight: true, heldFirst: false, entry.News));
        }
        else
        {
            Figure("buy", "Buy", "At the next open", "at whatever price it opens");
        }

        var trailing = stop is null && (card?.Trail is not null || entry.Pick?.Trailing == true);

        // From the plan the buy's distance to each price, as a percentage and in typical daily moves.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        var from = buy ?? entry.Close;
        var odds = entry.Odds ?? entry.Card?.Odds;
        string? Distance(decimal price) => from is { } start && odds is { } held ? EquityBrief.Core.Loop.PlanOdds.DistanceWords(start, price, held.TypicalMove) : null;

        var onTheTrade = entry.Group == PlanEntryView.BoughtToday;
        var soldAfter = SoldAfter(EquityBrief.Core.Paper.HowItSells.AtThatClose(entry.Family, (entry.Trade ?? entry.Placed)?.Listed ?? card?.Night ?? night));

        Figure("stop", "Sell if it closes below", stop is { } floor ? "$" + Price(floor) : trailing ? "A rising stop" : "None", onTheTrade ? SetOnTheTrade : stop is null && entry.Planless is { } sells ? sells.Sells : stop is { } placed && Distance(placed) is { } away ? away + "; " + soldAfter : stop is null && !trailing ? null : soldAfter, App.SinglePageApp.StopFact);

        // How its order or its trade sells, the one its own plan states, and its take-profit as a multiple of what that plan risks,
        // the sector heavyweights' risk counted from the close a stock was chosen at and never from the price it is bought at.
        // see: One function states how an account sells and every page states an exit by it
        var sale = entry.Order?.Sale ?? card?.Sale;
        var multiple = (sale is { } registered ? registered.TakeProfit : card?.TakeProfit)?.Multiple;
        var risked = entry.Family == EquityBrief.Core.Families.HeavyweightRule.Name ? "times the risk from the close it was chosen at" : "times the risk";

        // From the operator's correction of 2026-11-24, item 4, a waiting order's notes on how it takes profit leave its card on
        // Home for its plan here, under its take-profit.
        // see: Home's waiting orders are chosen by setup from a row of chips, each card one height with its checks folded
        Figure("target", "Take profit at", take is { } aim ? "$" + Price(aim) : "None", onTheTrade ? SetOnTheTrade : entry.Group == PlanEntryView.Waiting && WaitingTargetNote(entry.Order) is { } said ? said : take is null ? (trailing ? "its stop rises with the price" : sale is { OnTimeAlone: true } ? "it sells on its time limit" : entry.Pick?.Exit is { } exit ? ReaderWords.Plain(exit) : null) : string.Join("; ", new[] { take is { } aimed ? Distance(aimed) : null, multiple is { } times ? Formatted($"{times:0.##} {risked}") : null }.OfType<string>()) is { Length: > 0 } notes ? notes : null, App.SinglePageApp.TakeProfitFact);

        // The probable price at the time limit, right under the take-profit, its value in the take-profit's or the stop's colour.
        // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
        if (entry.Group != PlanEntryView.Held && from is { } probableFrom && PlanOddsMark.Probable(probableFrom, odds) is { } probable)
        {
            html.Append(Invariant, $"<div data-figure=\"probable\" data-probable=\"{(probable.Past ? "past" : "too-few")}\"><dt>{Escaped(probable.Label)}</dt><dd class=\"{(probable.Kind == "aim" ? "target" : probable.Kind)}\">{Escaped(probable.Value)}</dd><small data-probable-line>{Escaped(probable.Line)}</small></div>");
        }

        // A Fundamentals buy sells after the rule's most sessions held, never at a reshuffle.
        // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
        var cap = sale?.Cap ?? card?.Cap ?? entry.Planless?.TimeLimit ?? card?.TimeLimit;

        // A monthly setup with no time limit sells as its rule was registered. The day it names is the last of a hold counted from
        // its buy, or of a next reshuffle where that is how it sells, and none for an order still waiting for its price.
        // see: One function states how an account sells and every page states an exit by it
        var sales = entry.Planless?.Sales ?? card?.Sales;
        var last = entry.Group == PlanEntryView.BoughtToday && card is not null && cap is { } held ? EquityBrief.Core.Paper.ComingUp.LimitEnds(night, held)
            : cap is not null || sales is not { AtTheReshuffle: false } ? card?.LastExit
            : null;

        Figure("limit", "Otherwise sell after", cap is { } days ? Formatted($"{days} trading days") : sales?.After ?? "No limit stated", entry.Group != PlanEntryView.Waiting && last is { } ends ? "about " + ends.ToString("d MMM", Invariant) : null);

        // Its shares and money on the rule's own account: those its order or its trade holds, as its stock's page, Orders and Accounts state
        // them, and for a plan that account placed no order on, or an order that reached its price and was not bought, what it would buy,
        // at the close where the plan names no price and buys at the next open.
        // see: Every page gives an order the shares its strategy's own account buys
        // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
        if (entry.Status is { Shares: > 0, Money: { Length: > 0 } money, Kind: var kind } && entry.Group != PlanEntryView.Reached)
        {
            Figure("rule-account", App.SinglePageApp.RuleAccountLabel, App.SinglePageApp.MoneySaid(money, kind, entry.Order?.Stated), null, App.SinglePageApp.MoneyFact);
        }
        else if (entry.Group is not (PlanEntryView.Held or PlanEntryView.BoughtToday)
            && accounts?.SizeOf(entry.Family, null, buy ?? (card is { Zone: null } ? entry.Close : null), stop, EquityBrief.Core.Paper.PaperBooks.HoldingsOf(entry.Family, entry.Planless?.Holdings)) is { } would)
        {
            Figure(
                "rule-account",
                App.SinglePageApp.RuleAccountLabel,
                App.SinglePageApp.MoneySaid(EquityBrief.Core.Paper.OrderStatuses.MoneyOf(would), null),
                entry.Group == PlanEntryView.Reached || card?.NotPlaced is not null ? App.SinglePageApp.HadItBought : App.SinglePageApp.IfBought);
        }

        // A card that can hold no odds says why in their place: a book's, and one with a stop whose time limit is not stored.
        // see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
        var none = entry.Planless is not null || EquityBrief.Core.Loop.PlanOdds.SellsWithNoTimeLimit(entry.Family) || card is { Stop: not null }
            ? EquityBrief.Core.Loop.PlanOdds.WhyNone(entry.Family, cap, sales?.When)
            : null;

        return html.Append("</dl>").Append(entry.Group == PlanEntryView.Held ? string.Empty : odds is { } plan ? PlanOddsMark.Block(plan) : none is { } why ? PlanOddsMark.None(why) : string.Empty).ToString();
    }

    // The note a waiting order's take-profit row carries, as its card drew it before the operator's correction of 2026-11-24;
    // none where its sale holds no take-profit or the row no note.
    public static string? WaitingTargetNote(WaitingOrderView? order) =>
        order?.Sale is { } sale ? PlanSaleLines(sale).Where(line => line.Key == "target").Select(line => line.Note).FirstOrDefault(note => note is { Length: > 0 }) : null;

    // Why an order that waits no longer is here: the setup that picked its stock, the night it did and what that setup looks for,
    // then its state in its own words; a waiting order alone is said to wait for its price and to be cancelled by a day.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    static string SettledWhy(WaitingOrderView order)
    {
        var looks = SetupWords.TryGetValue(order.Family, out var words) ? " " + words.Looks : string.Empty;
        var state = order.Bought ?? order.Status?.Words;

        return FormattableString.Invariant($"Picked by {FamilyName(order.Family)} on {order.Listed:d MMM yyyy}.{looks}{(state is null ? string.Empty : " " + state.TrimEnd('.') + ".")}");
    }

    // Why it is here, with the business, the news and the entry check where the night stored them.
    string WhyHere(PlanEntryView entry, DateOnly night, DateOnly? newsFrom)
    {
        var why = entry.Pick is { } pick ? WhyWords(entry.Family, pick.Why)
            : entry.Planless is { } book ? book.Why
            : entry.Card is { HeldAgain: { } held } again ? held.Line(entry.Ticker, entry.Family, OtherNight(again, night))
            : entry.Order is { } settled && entry.Group is PlanEntryView.BoughtToday or PlanEntryView.Reached ? SettledWhy(settled)
            : entry.Card is { } card ? CardSummary(card, SetupOf(entry.Family))
            : entry.Order is { } order ? order.Row(SetupOf(entry.Family))
            : string.Empty;
        var facts = new List<string>();

        if (entry.Pick is { } row)
        {
            facts.Add("<span class=\"pp-business\">The business: " + (row.Row.Business is null ? "<span class=\"degraded\" data-state=\"none\">not read</span>" : BusinessWord(row.Row.Business)) + "</span>");
            // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
            // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
            var shown = EquityBrief.Core.News.NewsReach.Of(night, newsFrom);
            var over = shown == EquityBrief.Core.News.NewsHeld.Part ? "News since " + newsFrom!.Value.ToString("d MMM", Invariant) : "News, 30 days";

            facts.Add(row.Row.NewsPositive is { } good && row.Row.NewsNegative is { } bad
                ? Formatted($"<span class=\"pp-news\" data-positive=\"{good}\" data-negative=\"{bad}\">{over}: {good} good, {bad} bad</span>")
                : $"<span class=\"pp-news\" data-positive=\"none\" data-negative=\"none\">{over}: {(shown == EquityBrief.Core.News.NewsHeld.None ? "no longer shown" : "no label")}</span>");
        }
        else if (entry.Planless is { } bought)
        {
            facts.Add("<span class=\"pp-business\">The business: " + Escaped(bought.Business) + "</span>");
        }

        var check = entry.Card?.EntryCheck ?? entry.Planless?.EntryCheck;

        return Formatted($"<div class=\"pp-why\"><p><b>Why it's here.</b> {Escaped(why)}{(facts.Count > 0 ? Formatted($"<span class=\"pp-facts\">{string.Join(" · ", facts)}</span>") : string.Empty)}</p>{EntryCheckLine(check, entry.Ticker)}</div>");
    }
}
