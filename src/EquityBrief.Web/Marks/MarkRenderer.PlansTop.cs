using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// The top of Plans: six boxes in one row, each a count with what it means and one press. The market check, tonight's new ideas, the
// orders waiting for their price, the open trades, the last five trading days, and the AI stock picker's picks, whose box the page sets
// in last. Each fact stands in one box and nowhere else above the list.
// see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
public sealed partial class MarkRenderer
{
    public const string GlanceClass = "tn-glance";

    // The box of the AI stock picker, set into the row by the page that reads its picks.
    public const string PickerBoxAt = "<!--picker-box-->";

    public string Glance(OneMinuteView view, int newIdeas, IReadOnlyList<PlanEntryView> plans, string recentHref)
    {
        var line = view.Line;
        var groups = view.Groups ?? line.Groups;
        var body = new StringBuilder(Formatted($"<section class=\"{GlanceClass}\" aria-label=\"Tonight at a glance\" data-card=\"one-minute\" data-picks=\"{line.BuyPoints}\" data-open-trades=\"{line.OpenTrades}\" data-ended=\"{view.Selling?.Count.ToString(Invariant) ?? "none"}\" data-one-step=\"{(line.CloseRead ? line.Close.ToString(Invariant) : "none")}\">"));

        // Beside each count of orders to buy, how many of them the news of the next morning holds back.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        string HeldBackOf(string group, int of) =>
            EquityBrief.Core.OrderNews.HeldWords.OfThem(plans.Where(plan => plan.Group == group).Select(plan => plan.News), of) is { } held ? " " + held : string.Empty;

        body.Append(MarketBox(line));
        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-ld-list=\"{PlanEntryView.New}\" data-glance=\"new\"><span class=\"g-k\">New ideas</span><span class=\"g-v\">{newIdeas}</span><span class=\"g-s\">{Escaped(NewIdeasWords(view) + HeldBackOf(PlanEntryView.New, newIdeas))}</span></button>");

        // A book's order on its second morning may already stand at the most it pays or under it, with nothing left to fall.
        var waiting = plans.Where(plan => plan.Group == PlanEntryView.Waiting).ToArray();
        decimal[] gaps = [.. waiting.Select(plan => plan.Gap).OfType<decimal>()];
        var there = gaps.Count(gap => gap <= 0m);
        var waits = waiting.Length == 0
            ? view.Newer.Count == 0 ? "No order from an earlier night waits for its price." : "No order of the settings running now waits for its price."
            : "From earlier nights."
                + (there > 0 ? Formatted($" {there} of them {(there == 1 ? "stands" : "stand")} at or below {(there == 1 ? "its" : "their")} buy price now.")
                    : gaps.Length > 0 ? Formatted($" The nearest needs to fall {gaps.Min() * 100:0.0}% to reach its price.") : string.Empty)
                + (line.Open ? string.Empty : waiting.Length == 1 ? " It still fills if the price comes to it." : " They still fill if the price comes to them.")
                + HeldBackOf(PlanEntryView.Waiting, waiting.Length);

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile\" data-ld-list=\"{PlanEntryView.Waiting}\" data-glance=\"waiting\"><span class=\"g-k\">Waiting to buy</span><span class=\"g-v\">{waiting.Length}</span><span class=\"g-s\">{Escaped(waits)}</span></button>");
        body.Append(OpenBox(view, groups, plans.Count(plan => plan.Group == PlanEntryView.Held)));

        var left = groups?.LeftOrders ?? [];
        var counts = LeftOrderView.Kinds.ToDictionary(kind => kind, kind => left.Count(row => row.Kind == kind), StringComparer.Ordinal);

        body.Append(Invariant, $"<a class=\"g-tile\" href=\"{Escaped(recentHref)}\" data-glance=\"recent\" data-bought=\"{counts[LeftOrderView.BoughtKind]}\" data-sold=\"{counts[LeftOrderView.SoldKind]}\" data-cancelled=\"{counts[LeftOrderView.CancelledKind]}\" data-not-placed=\"{counts[LeftOrderView.NotPlacedKind]}\"><span class=\"g-k\">Last {LeftOrderView.Sessions} trading days</span><span class=\"g-v small\">{counts[LeftOrderView.BoughtKind]} {LeftOrderView.BoughtKind}, {counts[LeftOrderView.SoldKind]} {LeftOrderView.SoldKind}</span><span class=\"g-s\">{counts[LeftOrderView.CancelledKind]} {LeftOrderView.CancelledKind}, {counts[LeftOrderView.NotPlacedKind]} {LeftOrderView.NotPlacedKind}.</span></a>");

        return body.Append(PickerBoxAt).Append("</section>").ToString();
    }

    // The strategies that check the market on the night: each one's own check where the index's read it apart, one whose rule reads none
    // left out, and otherwise the three that read one level.
    public static IReadOnlyList<StrategyCheck> ChecksOf(MarketLineView line) =>
        line.Checks is { } own
            ? [.. own.Where(check => check.Reads && MarketCheckWords.Families.Contains(check.Family)).Select(check => new StrategyCheck(check.Family, check.Open, check.Floor))]
            : [.. MarketCheckWords.Families.Select(family => new StrategyCheck(family, line.Open, line.Floor))];

    public static MarketCheckSaid ChecksSaid(MarketLineView line) =>
        MarketCheckSaid.Of(line.Index, line.Breadth, ChecksOf(line), SharedPaper.Turns.Count);

    // The market check's box: how many of the strategies that check can buy and which can't, over a gauge of the share of stocks above
    // their 200-day average with a tick at the level. Every figure the night's line holds stands whole on its sentence.
    string MarketBox(MarketLineView line)
    {
        var said = ChecksSaid(line);

        // The read-only copy says nothing of the market setting the dip reads, which states its threshold.
        var dip = line.Dip is { } read && !Copying ? ReaderWords.Plain(read) : null;
        var words = said.Said + (dip is { Length: > 0 } ? " " + char.ToUpperInvariant(dip[0]) + dip[1..] + "." : string.Empty);
        var body = new StringBuilder();

        body.Append(Invariant, $"<button type=\"button\" class=\"g-tile g-wide\" data-scroll=\"mk\" data-glance=\"market\" data-open=\"{Flag(line.Open)}\" data-state=\"{said.State}\"><span class=\"g-k\">The market check</span><span class=\"g-v {said.State}\">{Escaped(said.Head)}</span>{GlanceGauge(line.Breadth, said)}");
        body.Append(Invariant, $"<span class=\"g-s market-line\" data-index=\"{Escaped(line.Index)}\" data-open=\"{Flag(line.Open)}\" data-breadth=\"{(line.Breadth is { } held ? held.ToString("R", Invariant) : "none")}\" data-floor=\"{(line.Floor is { } bar ? bar.ToString("R", Invariant) : "none")}\" ");
        body.Append(Invariant, $"data-passed=\"{(line.Passed is { } passed ? passed.ToString(Invariant) : "none")}\" data-members=\"{(line.Members is { } members ? members.ToString(Invariant) : "none")}\" ");
        body.Append(Invariant, $"data-buy-points=\"{line.BuyPoints}\" data-setups-listing=\"{line.SetupsListing}\" data-setups=\"{line.Setups}\" data-close=\"{(line.CloseRead ? line.Close.ToString(Invariant) : "none")}\" data-open-trades=\"{line.OpenTrades}\"");
        body.Append(line.Dip is null ? string.Empty : Formatted($" data-dip=\"{(line.DipOpen ? "open" : "closed")}\""));
        body.Append(line.Checks is { } closed ? Formatted($" data-closed=\"{Escaped(string.Join(" ", closed.Where(one => !one.Open).Select(one => one.Family)))}\">") : ">");

        return body.Append(Invariant, $"{Escaped(words)}</span></button>").ToString();
    }

    // The gauge: the share above the 200-day average filled and the level marked; none where the share is unread, and no mark where no
    // strategy's check names a level.
    static string GlanceGauge(double? share, MarketCheckSaid said) =>
        share is { } read
            ? Formatted($"<span class=\"g-gauge\" data-share=\"{read.ToString("R", Invariant)}\" data-floor=\"{(said.Level is { } floor ? floor.ToString("R", Invariant) : "none")}\"><i class=\"{said.State}\" style=\"width:{(Math.Clamp(read, 0, 1) * 100).ToString("0.#", Invariant)}%\"></i>{(said.Level is { } at ? Formatted($"<b style=\"left:{(Math.Clamp(at, 0, 1) * 100).ToString("0.#", Invariant)}%\"></b>") : string.Empty)}</span>")
            : string.Empty;

    // Where tonight's new ideas come from and how they are bought: on a dip alone, at the next session's open, or some of each; and what
    // the monthly books add. On a night the market check closed, one still bought is of a strategy whose own check let it buy.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    static string NewIdeasWords(OneMinuteView view)
    {
        var (from, found, onDip, reshuffled) = FoundTonight(view);
        var open = OpenDay(view.Night);
        var atOpen = found - onDip;
        var said = found == 0
            ? $"No new picks to buy at {open} open{(view.Newer.Count == 0 ? string.Empty : " from the settings running now")}."
            : (from.Count == 0 ? string.Empty : $"From {Listed(from)}. ")
                + (atOpen == 0 ? "Bought only if the price dips to the buy price."
                    : onDip == 0 ? $"Bought at {open} open."
                    : Formatted($"{atOpen} bought at {open} open, {onDip} only if the price dips to the buy price."))
                + (view.Line.Open ? string.Empty : found == 1 ? " Its strategy's own market check let it buy." : " Their strategies' own market checks let them buy.");

        return said + (reshuffled == 0 ? string.Empty : Formatted($" The monthly books' reshuffle adds {reshuffled} more."));
    }

    // The strategies that found a pick tonight, how many new picks they make, how many of those are bought on a dip alone, and how many
    // the monthly books' reshuffle adds.
    static (IReadOnlyList<string> From, int Found, int OnDip, int Reshuffled) FoundTonight(OneMinuteView view)
    {
        var from = view.Tiles.Where(tile => tile.Family != EquityBrief.Core.Families.HeavyweightRule.Name && view.Found(tile)).Select(tile => FamilyName(tile.Family)).ToList();

        if (view.Fundamentals > 0)
        {
            from.Add(FamilyName(EquityBrief.Core.Families.ImprovingRule.Name));
        }

        var found = view.Line.BuyPoints + (view.Fundamentals ?? 0) + view.AlsoOrdered.Count;

        return (from, found, Math.Min(view.OnDip, found), (view.Groups ?? view.Line.Groups)?.ToBuyFromReshuffles ?? 0);
    }

    // The open trades' box: what ended tonight and why, how many met the rules again, and under which rules and since when they were
    // bought. The box presses its group of the list open, and its last line goes to Paper trading's Accounts.
    string OpenBox(OneMinuteView view, TradeGroupsView? groups, int again)
    {
        var line = view.Line;
        var open = groups?.System.Open ?? line.OpenTrades;
        var ended = view.Selling is { Count: > 0 } selling ? SellingWords(selling, OpenDay(view.Night)) : "None ended tonight.";
        var more = again == 0 ? string.Empty : Formatted($" {again} met the rules again.");
        var bought = view.Newer.Count > 0 ? " Bought by the settings running now; older settings' trades are not counted."
            : groups?.BoughtUnderWords is { Length: > 0 } under ? " " + under : string.Empty;

        return Formatted($"<div class=\"g-tile g-two\" data-glance=\"open\"><button type=\"button\" class=\"g-press\" data-ld-list=\"{PlanEntryView.Held}\"><span class=\"g-k\">Open trades</span><span class=\"g-v\">{open}</span><span class=\"g-s\">{ended}{Escaped(more + bought)}</span></button><a class=\"g-more\" href=\"{App.SinglePageApp.PaperAccountsRoute}{(line.Universe is { } chosen ? "?universe=" + Uri.EscapeDataString(chosen) : string.Empty)}\">See them on Paper trading</a></div>");
    }
}
