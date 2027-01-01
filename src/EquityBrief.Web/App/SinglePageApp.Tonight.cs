using System.Text;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// Tonight redesigned, from 22.6: on a night the families drew its list, the page opens on its links, then tonight in one
// minute, tomorrow's buys, the stocks one step from qualifying, the six setups, each setup's card, the sector heavyweights'
// card and the page's words at its foot, every card opening on one sentence from tonight's numbers in the reader's words.
// see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
public sealed partial class SinglePageApp
{
    // The cards of a night the families drew, top to bottom, on every index.
    static string TonightCards(
        MarkRenderer marks,
        DateOnly night,
        MarketLineView line,
        IReadOnlyList<FamilyCardView> families,
        HeavyweightCardView? heavyweights,
        IReadOnlyList<CloseToBuyRow>? closeToBuy,
        bool closeOpen,
        bool newest,
        string universe,
        string? open,
        IReadOnlyDictionary<string, string>? links = null,
        IReadOnlyDictionary<string, string>? plans = null,
        QualityCardView? quality = null,
        ImprovingCardView? improving = null,
        SetupRecords? longRecords = null,
        TonightExtras? extras = null)
    {
        var region = new StringBuilder();

        // The fundamentals-first family's card, tile, buy points and stocks one step short are drawn no more, its rule
        // running out of sight; the Fundamentals family's tile stands in its slot and its card in its place.
        // see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
        families = [.. families.Where(card => card.Family != EquityBrief.Core.Families.FundamentalsRule.Name).Select(card => card.WithWaiting(line.Groups?.StillWaitingOrders))];
        closeToBuy = closeToBuy is null ? null : [.. closeToBuy.Where(row => row.Cell.Family != EquityBrief.Core.Families.FundamentalsRule.Name)];

        // From 22.17 the read-only copy draws no stock one step short, on its card or in a tile's line.
        // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
        closeToBuy = marks.Copying ? null : closeToBuy;

        // The strategies whose running settings began after the night. What their older ones read, picked and held is drawn by nothing
        // here: the page says so once at its top, their rows and panels say from which day the new ones run, and where the setups that
        // stop one step short are all among them no line counts those stocks. A family that has become a setting of one of them since has
        // no row of its own.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        var index = Universes.Of(universe).Code;
        var newer = RunningSettings.NewSince(index, night).ToDictionary(one => one.Strategy, one => one.From, StringComparer.Ordinal);

        families = [.. families.Where(card => newer.ContainsKey(card.Family) || RunningSettings.NewSince(index, card.Family, night) is null)];

        var readsNoStep = families.Count > 0 && families.All(card => newer.ContainsKey(card.Family));

        region.Append(MarkRenderer.NewSettingsLine(index, night));

        var (tiles, points) = TopOf(families, heavyweights, line.Open, night, line.Checks, line.DipOpen);
        IReadOnlyList<PlanlessBuyView> planless =
        [
            .. PlanlessBuys(universe, improving, heavyweights, quality, longRecords, line.Groups?.StillWaitingOrders)
                .Select(buy => buy.Ranged(night, extras?.TypicalOf?.Invoke(buy.Ticker)))
                .Select(buy => extras?.OddsOf is { } oddsOf ? buy with { Odds = oddsOf(buy) } : buy),
        ];

        // From the operator's order of 2026-11-26 Tonight redesigned: five tiles at a glance, the markets in one strip, every plan
        // in one list beside the plan chosen, the setups one table row each with one opened beneath its row, and the page's
        // words in a fold.
        // see: Tonight lists every plan the rules hold on the night in one place, each at its own address in one design
        var metAgain = families.SelectMany(family => family.HeldAgain).ToLookup(card => card.HeldAgain is { Ordered: true });
        var view = new OneMinuteView(line, tiles, null, night, line.Groups, improving?.Bought)
        {
            HeldAgain = [.. metAgain[false].Select(card => (card.Ticker, card.Family))],
            NotFilled = metAgain[false].Where(card => card.HeldAgain is { Waiting: true }).Select(card => card.Ticker).ToHashSet(StringComparer.Ordinal),
            AlsoOrdered = [.. metAgain[true].Select(card => card.Family)],
            OnDip = points.Count(point => MarkRenderer.WaitsForAPrice(point, line.Groups)) + metAgain[true].Count(card => card.HeldAgain!.OrderedOnADip),
            Newer = newer.Keys,
        };
        var entries = PlanEntries(families, points, planless, line.Groups, extras?.Placed);
        var newIdeas = entries.Count(entry => entry.Group == PlanEntryView.New);

        // A book's holding bought on an earlier night keeps its card at its own address, opened from its row on the book's panel.
        // see: A stock's full card is drawn only in its plan view on Tonight, and every other page shows it as one line that opens the plan
        // One chosen tonight and listed among the new ideas carries its card on that plan.
        var booked = (heavyweights?.Holdings ?? []).Where(holding => holding.Card is not null).ToArray();

        entries = [.. entries.Select(entry => entry is { Planless: not null, Card: null, Family: EquityBrief.Core.Families.HeavyweightRule.Name } && booked.FirstOrDefault(holding => holding.Ticker == entry.Ticker) is { } chosen ? entry with { Card = chosen.Card } : entry)];

        PlanEntryView[] addressed = [.. booked.Where(holding => !entries.Any(entry => entry.Ticker == holding.Ticker)).Select(holding => new PlanEntryView(PlanEntryView.Held, EquityBrief.Core.Families.HeavyweightRule.Name, holding.Ticker) { Company = holding.Company, Card = holding.Card, Since = holding.HeldSince, Close = holding.Close, Holding = true })];

        // A held trade's card reads the trade its account holds, held since the day it was bought. A card of a stock met again names
        // that trade by itself, whichever setup holds it, and a book's holding takes it here.
        // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
        PlanEntryView Traded(PlanEntryView entry) =>
            entry.Group == PlanEntryView.Held && (entry.Card?.Trade ?? extras?.HeldOf?.Invoke(entry.Family, entry.Ticker)) is { } held
                ? entry with
                {
                    Trade = held,
                    Since = held.BoughtOn ?? entry.Since,
                    Card = entry.Card is { Trade: null } card ? card.AsHeld(held) : entry.Card,
                }
                : entry.Group == PlanEntryView.New && extras?.PlacedOn?.Invoke(entry.Family, entry.Ticker) is { } placed
                    ? entry with { Placed = placed, News = extras.NewsOf?.Invoke(placed) }
                    : entry;

        entries = [.. entries.Select(Traded)];
        addressed = [.. addressed.Select(Traded)];

        region.Append("<div class=\"tn\" data-redesigned=\"2026-11-26\">");
        region.Append(marks.Glance(view, newIdeas, entries, (new PaperLink(universe) { Tab = MarkRenderer.RecentTab }).Href));
        region.Append(extras?.Strip);
        region.Append(marks.EveryPlan(entries, night, universe, extras?.Plan, open, plans, addressed, extras?.Accounts, extras?.Asked, MarkRenderer.WaitingCashLines(extras?.WaitingCash ?? [], Universes.Of(universe).Code, past: extras?.Asked?.Past is not null)));

        // The setups: each tile's badge from its card's standing, and its line from tonight's picks, its holdings or the
        // stock closest to it; from 22.9 Quality at a fair price's tile after the sector heavyweights', the card's title
        // counting the tiles in words.
        var liveSince = families.ToDictionary(card => card.Family, card => card.LiveSince, StringComparer.Ordinal);
        var tonight = families.ToDictionary(card => card.Family, card => TileLine(card, closeToBuy, line), StringComparer.Ordinal);

        if (heavyweights is not null)
        {
            liveSince[EquityBrief.Core.Families.HeavyweightRule.Name] = heavyweights.LiveSince;
            tonight[EquityBrief.Core.Families.HeavyweightRule.Name] = HeavyweightTileLine(heavyweights, night);
        }

        IReadOnlyList<SetupTileView> shown = tiles;

        // The Fundamentals family's tile in the fundamentals-first family's slot, after the drift's and before the dip's.
        // see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better
        if (improving is not null)
        {
            var slot = tiles.TakeWhile(tile => tile.Family != EquityBrief.Core.Families.DipRule.Name && tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name).Count();

            shown = [.. tiles.Take(slot), new SetupTileView(EquityBrief.Core.Families.ImprovingRule.Name, EquityBrief.Core.Families.ImprovingRule.Label, improving.Bought, improving.Bought == 1 ? "pick" : "picks", improving.Fault is null ? "read nightly" : "not computed tonight"), .. tiles.Skip(slot)];
            liveSince[EquityBrief.Core.Families.ImprovingRule.Name] = improving.LiveSince;
            tonight[EquityBrief.Core.Families.ImprovingRule.Name] = ImprovingTileLine(improving);
        }

        if (quality is not null)
        {
            shown = [.. shown, new SetupTileView(EquityBrief.Core.Families.QualityRule.Name, EquityBrief.Core.Families.QualityRule.Label, quality.Bought, quality.Bought == 1 ? "holding" : "holdings", quality.Fault is null ? "kept monthly" : "not computed tonight")];
            liveSince[EquityBrief.Core.Families.QualityRule.Name] = quality.LiveSince;
            tonight[EquityBrief.Core.Families.QualityRule.Name] = QualityTileLine(quality, night);
        }

        // From the 22.6 correction of 2026-11-09 each tile ends on its setup's record over the long history on the index.
        shown = [.. shown.Select(tile => tile with { LongRecord = longRecords?.Of(index, tile.Family) })];

        // A setup whose running settings began later says from which day, in the place of its line and its quiet nights.
        foreach (var (strategy, from) in newer)
        {
            tonight[strategy] = RunningSettings.NewWords(from);
        }

        shown = [.. shown.Select(tile => newer.TryGetValue(tile.Family, out var from) ? tile with { State = RunningSettings.NewWords(from), Quiet = null } : tile)];

        // From the operator's order of 2026-11-28 each setup's panel beneath its row of the setups' table, in place of its card:
        // the row names the setup, its revision and what it does, so the panel draws no heading of its own.
        // see: Tonight's setup rows start closed and each opens a panel of its own on a click
        var panels = new Dictionary<string, string>(StringComparer.Ordinal);
        var word = Universes.Of(universe).Word;

        void Panel(string family, string kind, Func<string> body) =>
            panels[family] = BookPanel(family, kind, night, newer.TryGetValue(family, out var from) ? NewSettingsPanel(family, from) : body());

        foreach (var card in families)
        {
            Panel(card.Family, "family", () => marks.SetupPanel(card, word));
        }

        if (improving is not null)
        {
            Panel(EquityBrief.Core.Families.ImprovingRule.Name, EquityBrief.Core.Families.ImprovingRule.Name, () => marks.ImprovingCard(improving));
        }

        if (heavyweights is not null)
        {
            Panel(EquityBrief.Core.Families.HeavyweightRule.Name, "heavyweights", () => (heavyweights.RuleChoice is { } rule && !marks.Copying ? MarkRenderer.ShowingOf(EquityBrief.Core.Families.HeavyweightRule.Name, rule) : string.Empty) + marks.HeavyweightCard(heavyweights));
        }

        if (quality is not null)
        {
            Panel(EquityBrief.Core.Families.QualityRule.Name, "quality", () => marks.QualityCard(quality));
        }

        region.Append(SetupsTable(marks, shown, liveSince, tonight, line.FirstLive, panels, extras?.Setup, view, readsNoStep ? null : line, index));
        region.Append(marks.Copying ? string.Empty : OnTestRegion(Universes.Of(universe), extras?.OnTest ?? []));
        region.Append(marks.Copying || readsNoStep ? string.Empty : marks.CloseToBuy(line.CloseRead ? closeToBuy ?? [] : null, closeOpen, newest, universe));
        region.Append(Invariant($"<section class=\"card tn-words\" id=\"words\" data-card=\"words\"><details><summary><h2>Words used on this page ({marks.WordsCount(night, universe)})</h2></summary><div class=\"card-b\">{marks.WordsOnThisPage(night, universe)}</div></details></section>"));
        region.Append("</div>");

        return region.ToString();
    }

    // The markets' card, which the market check's box presses to: the strip's own card named so.
    // see: Every top-level box starts its text the same distance in and draws the same top border, as the five tiles do
    public static string MarketsBox(string strip)
    {
        const string Opens = "<section class=\"card\"";

        return "<section class=\"card tn-markets\" id=\"mk\" aria-label=\"The markets\"" + strip[Opens.Length..];
    }

    // What stands at the right of Plans' date line: what ran that night, with when it finished once it has; the watch list with how many
    // it holds; and the place the line saying when the page was drawn moves into.
    // see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
    static string HeadLinks(string runHref, int? watching, DateTimeOffset? finished) =>
        $"<span class=\"m-links\"><span><a class=\"market-run\" href=\"{Escaped(runHref)}\">What ran tonight</a>"
            + (finished is { } at ? $"<span data-finished=\"{at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture)}\">, finished at {DateWords.Clock(at)}</span>" : string.Empty)
            + "</span>"
            + (watching is { } held ? Invariant($"<a class=\"market-watch\" data-watching=\"{held}\" href=\"{WatchRoute}\">Your watch list ({held})</a>") : string.Empty)
            + "<span data-drawn-here></span></span>";

    // What a page reading Tonight hands it beyond its cards: the market strip, drawn beneath the tiles; the card each waiting
    // order's night stored for it, by its setup, stock and night; the plan its address names; and the setup its link opens.
    public sealed record TonightExtras(string Strip, IReadOnlyDictionary<string, DecisionCardView> Placed, string? Plan = null, string? Setup = null)
    {
        // How many stocks the watch list holds, and when the night the page draws finished, none where it has not.
        public int? Watching { get; init; }

        public DateTimeOffset? Finished { get; init; }

        // The filter and the entry the address names, and the earlier night whose page it is.
        // see: A plan opens on the filter that holds it with its row marked and its place said, and every filter and plan has an address of its own
        public PlansAsked? Asked { get; init; }

        // A book's buy's odds, where its stop and a time limit set one; none handed to the read-only copy or an export.
        public Func<PlanlessBuyView, PlanOddsView?>? OddsOf { get; init; }

        // What each rule's account was worth that night, which a plan its account placed no order on is sized on; none where a page hands
        // none, whose plans state an order's own shares alone.
        // see: Every page gives an order the shares its strategy's own account buys
        public EquityBrief.Core.Paper.RuleAccounts? Accounts { get; init; }

        // Each stock's typical daily move on the night, which a live book's buy reads its range from.
        public Func<string, double?>? TypicalOf { get; init; }

        // The setups on test on the index, each with what it picked on the night and its record.
        public IReadOnlyList<OnTestView> OnTest { get; init; } = [];

        // The trade an account holds in a stock under a family on the night, from the one read of each order's state.
        // see: A held trade's plan card reads the trade its account holds, and sells as its account sells
        public Func<string, string, EquityBrief.Core.Paper.OrderStatus?>? HeldOf { get; init; }

        // The order an account placed in a stock under a family on the night drawn, from the same read, and what was read of its news
        // for the next morning.
        public Func<string, string, EquityBrief.Core.Paper.OrderStatus?>? PlacedOn { get; init; }

        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        public Func<EquityBrief.Core.Paper.OrderStatus, EquityBrief.Core.OrderNews.OrderNewsSaid?>? NewsOf { get; init; }

        // Each strategy's free cash beside what every order it has waiting would cost.
        public IReadOnlyList<EquityBrief.Core.Paper.WaitingCash> WaitingCash { get; init; } = [];

        public static string Key(string family, string ticker, DateOnly night) =>
            family + "|" + ticker + "|" + night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    // Every plan the rules hold on the night, in the list's order: tonight's new ideas in the order the page draws the setups,
    // the books' buys among them; the orders waiting from earlier nights nearest their buy price first, each drawn from the card
    // the night it was placed stored and marked where its stock met the rules again; then the stocks held that met the rules
    // again.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    public static IReadOnlyList<PlanEntryView> PlanEntries(IReadOnlyList<FamilyCardView> families, IReadOnlyList<BuyPointView> points, IReadOnlyList<PlanlessBuyView> planless, TradeGroupsView? groups, IReadOnlyDictionary<string, DecisionCardView>? placed)
    {
        var entries = new List<PlanEntryView>();

        foreach (var (point, book) in MarkRenderer.BuysInOrder(points, planless))
        {
            if (point is { } drawn)
            {
                entries.Add(new PlanEntryView(PlanEntryView.New, drawn.Family, drawn.Pick.Row.Ticker)
                {
                    Company = drawn.Pick.Row.Distance?.Name,
                    Card = drawn.Pick.Card,
                    Pick = drawn.Pick,
                    Close = drawn.Pick.Card?.Zone?.Close ?? drawn.Pick.Card?.Entry ?? drawn.Pick.Buy,
                    OnDip = MarkRenderer.WaitsForAPrice(drawn, groups),
                });
            }
            else if (book is { } bought)
            {
                entries.Add(new PlanEntryView(PlanEntryView.New, bought.Family, bought.Ticker) { Company = bought.Company, Planless = bought, Close = bought.Close, Odds = bought.Odds });
            }
        }

        var again = families.SelectMany(family => family.HeldAgain).Where(card => card.HeldAgain is not null).ToArray();

        // A stock another setup holds whose own setup's rule ordered it tonight is one of tonight's new ideas, marked also held.
        // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
        entries.AddRange(again
            .Where(card => card.HeldAgain is { Ordered: true })
            .Select(card => new PlanEntryView(PlanEntryView.New, card.Family, card.Ticker)
            {
                Card = card,
                Listed = card.Night,
                Close = card.HeldAgain!.LastClose ?? card.Zone?.Close ?? card.Entry,
                OnDip = card.HeldAgain.OrderedOnADip,
            }));

        // An order the account bought on the latest trading day stands under "Bought today" and never under the orders still
        // waiting, each group read from the one read of each order's state.
        // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
        var orders = (groups?.StillWaitingOrders ?? []).Select(order => (Group: PlanEntryView.Waiting, Order: order))
            .Concat((groups?.BoughtTodayOrders ?? []).Select(order => (Group: PlanEntryView.BoughtToday, Order: order)))
            .Concat((groups?.ReachedTodayOrders ?? []).Select(order => (Group: PlanEntryView.Reached, Order: order)))
            .Select(one => new PlanEntryView(one.Group, one.Order.Family, one.Order.Ticker)
            {
                Company = one.Order.Company,
                // A book's order is drawn as its own night drew it: its plan on every book's, and its card's tabs on the sector
                // heavyweights' alone.
                Card = one.Order.IsBook && one.Order.Family != EquityBrief.Core.Families.HeavyweightRule.Name ? null : placed?.GetValueOrDefault(TonightExtras.Key(one.Order.Family, one.Order.Ticker, one.Order.Listed)),
                Planless = one.Order.Book,
                Odds = one.Order.Book?.Odds,
                News = one.Order.News,
                Order = one.Order,
                Since = one.Order.Listed,
                Listed = one.Order.Listed,
                // A stock another strategy ordered for itself tonight is that strategy's own new plan, and its waiting order says nothing of it.
                MetAgain = again.Any(card => card.Ticker == one.Order.Ticker && card.HeldAgain is { Waiting: true, Ordered: false }),
                Again = again.FirstOrDefault(card => card.Ticker == one.Order.Ticker && card.HeldAgain is { Waiting: true, Ordered: false }),
                Close = one.Order.LastClose,
            })
            .OrderBy(entry => entry.Gap ?? decimal.MaxValue)
            .ThenBy(entry => entry.Ticker, StringComparer.Ordinal)
            .ToArray();

        entries.AddRange(orders);

        // A stock met again while its order waits with no waiting order drawn for it stands in the waiting group on its own card.
        entries.AddRange(again
            .Where(card => card.HeldAgain is { Waiting: true, Ordered: false } && !orders.Any(order => order.Ticker == card.Ticker))
            .Select(card => new PlanEntryView(PlanEntryView.Waiting, card.HeldAgain!.Family, card.Ticker) { Card = card, Since = card.HeldAgain.Night, Listed = card.HeldAgain.Night, MetAgain = true, Close = card.HeldAgain.LastClose }));

        entries.AddRange(again
            .Where(card => card.HeldAgain is { Bought: true, Ordered: false })
            .Select(card => new PlanEntryView(PlanEntryView.Held, card.Family, card.Ticker) { Card = card, Since = card.HeldAgain!.BoughtOn ?? card.HeldAgain.Night, Listed = card.HeldAgain.Night, MetAgain = true, Close = card.HeldAgain.LastClose }));

        return entries;
    }

    // A setup's panel beneath its row, a book's its card's body: no head, the row naming the setup, its revision and what it does.
    static string BookPanel(string family, string kind, DateOnly night, string body) =>
        FormattableString.Invariant($"<section class=\"card setup-card\" id=\"setup-{family}\" data-card=\"{kind}\" data-night=\"{night:yyyy-MM-dd}\"><div class=\"card-b\">{body}</div></section>");

    // The panel of a setup whose running settings began after the night: which day they run from, and that nothing of the older ones is
    // shown, the setup named in the sentence.
    static string NewSettingsPanel(string family, DateOnly from) =>
        FormattableString.Invariant($"<p class=\"card-summary\" data-summary data-new-from=\"{Cards.Day(from)}\">{Escaped(MarkRenderer.FamilyName(family))} runs new settings from {from:d MMM yyyy}, and what its older ones read, picked and held on this night is not shown.</p>");

    // The setups' table: a row a setup, its plain words and its rule's name, its revision, tonight's line, its quiet nights and
    // its record from 2019, or that it has no new one yet, one row opened at a time with its card beneath it, the one the link names
    // or the first. The market line is handed where the page counts the stocks one step short.
    static string SetupsTable(MarkRenderer marks, IReadOnlyList<SetupTileView> shown, IReadOnlyDictionary<string, DateOnly?> liveSince, IReadOnlyDictionary<string, string> tonight, IReadOnlyDictionary<string, DateOnly?>? firstLive, IReadOnlyDictionary<string, string> panels, string? named, OneMinuteView view, MarketLineView? line, string index)
    {
        var html = new StringBuilder();
        var finding = shown.Count(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name && tile.Family != EquityBrief.Core.Families.QualityRule.Name && view.Found(tile));
        // Every row starts closed; only a link naming a setup, which a click on a book's buy follows, opens its row.
        var opened = named is not null && panels.ContainsKey(named) ? named : null;

        html.Append(Invariant($"<section class=\"card tn-setups\" id=\"setups\" data-card=\"setups\"><div class=\"card-h\"><div><h2>{Escaped(SetupsTitle(shown.Count))} tonight</h2></div></div><div class=\"card-b\">"));
        string[] said = [MarkRenderer.FindingWords(finding, shown.Count, shown.Count(tile => view.Newer.Contains(tile.Family))), MarkRenderer.QuietWords(view), "Open a setup for its rule, how the stocks it read were narrowed, its variants and its record."];

        html.Append(Invariant($"<p class=\"tn-sub card-summary\" data-summary>{Escaped(string.Join(' ', said.Where(one => one.Length > 0)))}</p>"));
        html.Append(line is null ? string.Empty : marks.OneStepLine(line, view.Newer.Count > 0));
        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table st-tbl\"><thead><tr><th>Setup</th><th>Running</th><th>Tonight</th><th>Quiet nights</th>" + Meanings.Short("From 2019", "From 2019, against the index's stocks") + "<th></th></tr></thead><tbody>");

        foreach (var tile in shown)
        {
            var since = liveSince.GetValueOrDefault(tile.Family);
            var first = since is null ? null : RevisionTags.FirstRan(tile.Family) ?? firstLive?.GetValueOrDefault(tile.Family) ?? since;
            // The row alone names the revision, the panel drawing no line of its own.
            var running = RevisionTags.ForThen(tile.Family) is { Length: > 0 } tag
                ? tag
                : Invariant($"<span class=\"status-pill {(since is null ? "provisional" : "live")}\">{Escaped(first is { } live ? "First ran " + live.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) : "Not yet tested")}</span>");
            var on = tile.Family == opened;

            html.Append(Invariant($"<tr class=\"st-row{(on ? " on" : string.Empty)}\" data-setup=\"{Escaped(tile.Family)}\" data-count=\"{tile.Count}\" data-state=\"{Escaped(tile.State)}\">"));
            html.Append(Invariant($"<td><i class=\"fam-swatch\" data-family=\"{Escaped(tile.Family)}\"></i> <b>{Escaped(MarkRenderer.FamilyName(tile.Family))}</b></td>"));
            html.Append(Invariant($"<td>{running}</td><td>{Escaped(tonight.GetValueOrDefault(tile.Family) ?? tile.State)}</td><td>{Escaped(tile.Quiet ?? string.Empty)}</td><td>{(MarkRenderer.TileRecordLine(tile.LongRecord) is { Length: > 0 } record ? record : OldResults.NoneYetSaid(string.Empty))}</td>"));
            html.Append(Invariant($"<td>{(panels.ContainsKey(tile.Family) ? Invariant($"<button type=\"button\" class=\"btn-2\" data-setup-toggle=\"{Escaped(tile.Family)}\" aria-expanded=\"{(on ? "true" : "false")}\">{(on ? "Close" : "Open")}</button>") : string.Empty)}</td></tr>"));

            if (panels.GetValueOrDefault(tile.Family) is { } panel)
            {
                html.Append(Invariant($"<tr class=\"st-open\" data-for=\"{Escaped(tile.Family)}\"{(on ? string.Empty : " hidden")}><td colspan=\"6\"><div class=\"st-panel fam-edge\" data-family=\"{Escaped(tile.Family)}\">{panel}</div></td></tr>"));
            }
        }

        return html.Append("</tbody></table></div></div></section>").ToString();
    }

    // The books' buys: the Fundamentals family's in its card's order, then the sector heavyweights' and Quality at a fair
    // price's holdings chosen and not yet bought, each linking to its row on its card, with the stop and take-profit its card
    // placed where it holds them.
    // see: Tonight's buys name every buy on the index, a book's buy drawn with its stop and take-profit where its card placed them
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    // An order the news held on its first morning stands among the orders given as waiting on its last, and is no longer one of these.
    // see: A book buys at its next reshuffle a stock the news kept out on both its mornings
    public static IReadOnlyList<PlanlessBuyView> PlanlessBuys(string universe, ImprovingCardView? improving, HeavyweightCardView? heavyweights, QualityCardView? quality, SetupRecords? records = null, IReadOnlyList<WaitingOrderView>? waiting = null) =>
    [
        .. PlanlessOf(universe, improving, heavyweights, quality)
            .Where(buy => waiting is null || !waiting.Any(order => order.IsBook && order.Family == buy.Family && order.Ticker == buy.Ticker))
            .Select(buy => buy with { LongRecord = records?.Of(Universes.Of(universe).Code, buy.Family) }),
    ];

    // A sector heavyweights' holding bought on the night drawn: where the book's holdings are carried past that night, one
    // chosen that night, since a holding's return since bought is stored for the later night alone and the night drawn reads
    // none for a stock held since before it; otherwise one with no return since bought.
    // see: An earlier night's pages draw a monthly book's buys as the stocks it chose that night, and every other holding as held
    public static bool ChosenOnTheNight(DateOnly chosen, double? sinceBought, DateOnly? carriedPast) =>
        carriedPast is { } shown ? chosen >= shown : sinceBought is null;

    static IReadOnlyList<PlanlessBuyView> PlanlessOf(string universe, ImprovingCardView? improving, HeavyweightCardView? heavyweights, QualityCardView? quality) =>
    [
        .. (improving?.Improving ?? []).Where(row => row.Status == MarkRenderer.BoughtWords)
            .Select(row => FundamentalsBuy(universe, row.Ticker, row.Company, row.Close, row.Passed, row.Applied, row.BeforePassed, improving!.Setting ?? EquityBrief.Core.Families.ImprovingGrid.Starting) with { EntryCheck = row.EntryCheck, Stop = row.Stop, TakeProfit = row.TakeProfit }),
        .. (heavyweights?.ToBuy ?? [])
            .Select(holding => HeavyweightBuy(universe, holding.Ticker, holding.Company, holding.Close, holding.Sector, heavyweights!.Sales) with { Stop = holding.Stop ?? holding.Card?.Stop, TakeProfit = holding.TakeProfit ?? holding.Card?.TakeProfit }),
        .. (quality?.ToBuy ?? [])
            .Select(cell => QualityBuy(universe, cell.Ticker, cell.Company, cell.Close, cell.Passed, cell.Applied) with { Stop = cell.Stop, TakeProfit = cell.TakeProfit, Holdings = quality!.Holdings }),
    ];

    // Each book's buy of a stock from what its own night stored, which that night's pages draw and its order's on the mornings after.
    // see: A waiting order's plan is the one stored on the night it was placed, its checks said as that night's
    public static PlanlessBuyView FundamentalsBuy(string universe, string ticker, string? company, decimal? close, int passed, int applied, int? before, EquityBrief.Core.Families.ImprovingSweepSetting setting) =>
        new(
            EquityBrief.Core.Families.ImprovingRule.Name,
            EquityBrief.Core.Families.ImprovingRule.Label,
            ticker,
            company,
            FundamentalsWhy(passed, applied, before, setting.BuyInNine),
            MarkRenderer.ChecksApply(passed, applied),
            close,
            MarkRenderer.SellsOnFilings,
            TonightHref(universe, EquityBrief.Core.Families.ImprovingRule.Name, ticker)) { TimeLimit = setting.Sessions };

    public static PlanlessBuyView HeavyweightBuy(string universe, string ticker, string? company, decimal? close, string sector, EquityBrief.Core.Paper.BookSales sales) =>
        new(
            EquityBrief.Core.Families.HeavyweightRule.Name,
            "Sector heavyweights",
            ticker,
            company,
            Invariant($"Chosen at the reshuffle as one of the largest companies leading {sector}."),
            "not read",
            close,
            "Sells when " + sales.When,
            TonightHref(universe, EquityBrief.Core.Families.HeavyweightRule.Name, ticker)) { Sales = sales };

    public static PlanlessBuyView QualityBuy(string universe, string ticker, string? company, decimal? close, int? passed, int? applied) =>
        new(
            EquityBrief.Core.Families.QualityRule.Name,
            EquityBrief.Core.Families.QualityRule.Label,
            ticker,
            company,
            "Chosen at the reshuffle: a strong business at a price below its own usual one.",
            passed is { } passes && applied is { } apply ? MarkRenderer.ChecksApply(passes, apply) : "not read",
            close,
            MarkRenderer.SellsAtAReshuffle,
            TonightHref(universe, EquityBrief.Core.Families.QualityRule.Name, ticker));

    // Why the Fundamentals family chose a stock, in the reader's words: its rule and the checks its newest filing passes. Its order may
    // still buy nothing, so the words name no buy.
    public static string FundamentalsWhy(ImprovingRowCell row, int buyInNine) => FundamentalsWhy(row.Passed, row.Applied, row.BeforePassed, buyInNine);

    static string FundamentalsWhy(int passed, int applied, int? passedBefore, int buyInNine) =>
        Invariant($"Chosen because its newest filing passes {MarkRenderer.InEveryNine(buyInNine, atLeast: true)} to the company: {MarkRenderer.ChecksApply(passed, applied)}{(passedBefore is { } before ? Invariant($", up from {before}") : string.Empty)}.");

    // The setups card's title, its tiles counted in words.
    static string SetupsTitle(int tiles) =>
        "The " + (tiles switch { 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", _ => tiles.ToString(System.Globalization.CultureInfo.InvariantCulture) }) + " setups";

    // The Fundamentals family's card as a setup card, its press from the tile scrolling to it.
    static string ImprovingSection(MarkRenderer marks, ImprovingCardView improving, DateOnly night) =>
        FormattableString.Invariant($"<section class=\"card setup-card\" id=\"setup-{EquityBrief.Core.Families.ImprovingRule.Name}\" data-card=\"{EquityBrief.Core.Families.ImprovingRule.Name}\" data-night=\"{night:yyyy-MM-dd}\"><div class=\"card-h\"><div>{marks.ImprovingCardHead(improving)}</div>{(improving.Read ? Cards.Night(night) : string.Empty)}</div><div class=\"card-b\">{marks.ImprovingCard(improving)}</div></section>");

    // The Fundamentals family's tile line: tonight's picks and the stocks flagged and waiting for their filing.
    static string ImprovingTileLine(ImprovingCardView improving)
    {
        if (improving.Fault is not null)
        {
            return "Not computed tonight.";
        }

        if (!improving.Read)
        {
            return "Its first night has not run yet.";
        }

        var picks = improving.Improving.Where(row => row.Status == MarkRenderer.BoughtWords).Select(row => row.News);

        return Invariant($"{improving.Bought} {(improving.Bought == 1 ? "pick" : "picks")} tonight{EquityBrief.Core.OrderNews.HeldWords.Among(picks, improving.Bought)}.")
            + (improving.Flagged == 1 ? " 1 flagged, waiting for the filing." : Invariant($" {improving.Flagged} flagged, waiting for the filing."))
            + (improving.Earlier.Count == 0 ? string.Empty : Invariant($" {improving.Earlier.Count} chosen earlier {(improving.Earlier.Count == 1 ? "is" : "are")} still to buy{EquityBrief.Core.OrderNews.HeldWords.Among(improving.Earlier.Select(order => order.News), improving.Earlier.Count)}."));
    }

    // Quality at a fair price's tile line: its holdings and when it next reshuffles.
    static string QualityTileLine(QualityCardView quality, DateOnly night)
    {
        if (quality.Fault is not null)
        {
            return "Not computed tonight.";
        }

        if (!quality.Read)
        {
            return "Its first holdings are chosen on its first night.";
        }

        var held = TradeGroupsView.HoldingsWords(quality.Cells.Count, quality.ToBuy.Count, night, quality.ToBuy.Select(cell => cell.News));

        if (quality.LastReshuffle == night)
        {
            return held + " Reshuffled tonight.";
        }

        return quality.DaysToNext is { } days
            ? held + Invariant($" Next reshuffle in {days} trading {(days == 1 ? "day" : "days")}.")
            : held + " Its next reshuffle is not read.";
    }

    // A setup's tile line tonight: its picks, or that its part of the night was not computed, or that the market check
    // closed its list, or that it found none with the stock closest to it and the step that stock missed.
    static string TileLine(FamilyCardView card, IReadOnlyList<CloseToBuyRow>? closeToBuy, MarketLineView line)
    {
        // A stock its own rule ordered tonight off the night's list is a pick of the night, as the count above the table takes it.
        var picks = card.Picks.Count + card.HeldAgain.Count(one => one.HeldAgain is { Ordered: true });

        if (picks > 0)
        {
            return picks == 1 ? "1 pick tonight." : Invariant($"{picks} picks tonight.");
        }

        if (card.NotComputed)
        {
            return "No picks: its part of the night was not computed.";
        }

        var closed = card.Family == EquityBrief.Core.Families.DipRule.Name
            ? !line.DipOpen && line.Dip is not null
            : line.Checks?.FirstOrDefault(check => check.Family == card.Family) is { } own ? !own.Open : !line.Open;

        if (closed)
        {
            return "No picks: the market check closed its list.";
        }

        return closeToBuy?.FirstOrDefault(row => row.Cell.Family == card.Family) is { } nearest
            ? Invariant($"No picks. Closest: {nearest.Cell.Ticker}, {ReaderWords.MissedBy(card.Family, nearest.Cell.Gate, nearest.Cell.Words) ?? "one step short"}.")
            : "No picks tonight.";
    }

    // The sector heavyweights' tile line: its holdings and when it next reshuffles.
    static string HeavyweightTileLine(HeavyweightCardView heavyweights, DateOnly night)
    {
        var held = TradeGroupsView.HoldingsWords(heavyweights.Holdings.Count, heavyweights.ToBuy.Count, night, heavyweights.ToBuy.Select(holding => holding.News));

        if (heavyweights.LastRebalance == night)
        {
            return held + " Reshuffled tonight.";
        }

        return heavyweights.NextRebalance is { } next && EquityBrief.Core.Bars.ExchangeClosures.SessionsUntil(night, next) is { } days
            ? held + Invariant($" Next reshuffle in {days} trading {(days == 1 ? "day" : "days")}.")
            : held + " Its next reshuffle is not read.";
    }
}
