using System.Globalization;
using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One family's newest search over the long history on an index: the history it read through, its first test year, the
// setting it would run now or none, the rule today, its trades, the adjusted p, its years better of those counted, its
// searches and whether it passed.
public sealed record LongSearchRow(string Family, string Through, int FirstTestYear, string? Words, string Current, int Units, double? Adjusted, int Better, int Counted, int Searches, bool Passed)
{
    // From the 23.8 correction the second line: the chosen settings' trades and the rule today's against the index's own
    // fund held over the same sessions, a trade on average.
    public double? FundEdge { get; init; }

    public double? CurrentFundEdge { get; init; }

    // How many trades the rule's walk and the change's left out because the paper accounts would refuse them, none on a search
    // that counts such trades.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public EquityBrief.Core.Loop.LeftOutCounts? LeftOut { get; init; }

    // When the search started, and from it the revision it measured beside the one trading now.
    // see: A monthly test measures the rule trading at its start and the page names the revision it measured
    public DateTimeOffset? StartedAt { get; init; }

    public Marks.LoopStanding? Standing { get; init; }

    // The search that worked it.
    public string? Run { get; init; }
}

// One price family's newest recommended buy and sell points on an index beside the traded plan's, over the years no setting
// was chosen on.
public sealed record PlanPointRow(string Family, string Through, int Setups, string? Combination, int? Fills, double? FillRate, double? EdgePerPick, int? TradedFills, double? TradedEdgePerPick, double? LaterEdgePerPick = null, double? TradedLaterEdgePerPick = null)
{
    // From the 23.8 correction the second line beside each edge over the benchmark: the same picks against the index's own
    // fund held over the same sessions.
    public double? FundEdgePerPick { get; init; }

    public double? TradedFundEdgePerPick { get; init; }

    public double? LaterFundEdgePerPick { get; init; }

    public double? TradedLaterFundEdgePerPick { get; init; }

    // The test that worked it.
    public string? Run { get; init; }
}

// From 23.8 the Loop page's row of the long history: each family's starting setting searched again over 2005 onward and each
// price family's buy and sell points, each a proposal that changes nothing until the operator says so.
// see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index
public sealed partial class SinglePageApp
{
    public const string LongSearchLede =
        "Using prices back to 2005, the system looks again for each strategy's best settings and tests each price strategy's ways of buying and selling. None of it changes anything until you say so.";

    public const string PlanPointsNote =
        "The best way found to buy and sell each price strategy on 2005 to 2018, beside the plan traded today. It was picked as the best there, so its gain there looks high. On 10 November 2026 its gains from 2019 were also used to choose how far under the close it buys and how far under the buy it gives up, so they look high too: each plan's own record from the day it started trading is its real test. Gains are per $1 risked, over the same plan bought on every stock in the index that day and sold the same way. The last column is the gain over holding the index's own fund for the same days.";

    static string Edge(double? figure) => figure is { } held ? Marks.Figures.PerRisked(held) : "none";

    // What the long history came to in a sentence, on its own card and in the opening page's link to it.
    static string LongSearchSaid(UniverseChoice reading, IReadOnlyList<LongSearchRow> searches, IReadOnlyList<PlanPointRow> points) =>
        searches.Count == 0 && points.Count == 0
            ? OldResults.NoneByHandSaid("Nothing has been searched over the long history on this index yet.", reading.Code)
            : Invariant($"{searches.Count(row => row.Passed)} of {searches.Count} searches over the long history passed, and {points.Count(row => row.Combination is not null)} of {points.Count} strategies have a recommended way to buy and sell. None of it changes anything until you say so.");

    // Every search and test of the buy and sell points a sentence counts, by the runs that worked them.
    static PastResult? LongTested(UniverseChoice reading, IReadOnlyList<LongSearchRow> searches, IReadOnlyList<PlanPointRow> points) =>
        searches.Count + points.Count == 0
            ? null
            : PastResult.Of(
                reading.Code,
                [.. searches.Select(row => row.Family).Concat(points.Select(row => row.Family)).Distinct(StringComparer.Ordinal)],
                [.. searches.Select(row => row.Run).Concat(points.Select(row => row.Run))]);

    // What the long history's page opens on: what it asks, a link to each of its cards and what its searches came to.
    static string LongOpening(UniverseChoice reading, IReadOnlyList<LongSearchRow> searches, IReadOnlyList<PlanPointRow> points)
    {
        var tested = LongTested(reading, searches, points);
        (string Card, string Name)[] cards =
        [
            ("loop-long", "Settings searched again"),
            ("loop-plans", "How each strategy buys and sells"),
            ("loop-ranges", "Buy ranges"),
            ("loop-pullbacks", "Pullback at other settings"),
            ("loop-recipes", "New readings on test"),
        ];

        var links = string.Join(" · ", cards.Select(one => $"<a href=\"{LoopRoute}?universe={reading.Word}&amp;part={LoopLongPart}&amp;{OpensAtKey}={one.Card}\">{one.Name}</a>"));

        return $"<div class=\"lp-opening\" data-loop-opening><p>The monthly run tests small changes on recent years. This page goes back to 2005 to ask bigger questions: would a fresh search choose different settings, how should each strategy buy and sell, how far from the close may a buy open, and are the new readings worth anything.</p><p data-contents>On this page: {links}</p><p{tested?.Attributes}><b data-long-said>{Escaped(LongSearchSaid(reading, searches, points))}</b></p></div>";
    }

    // A card of tests a run by hand alone works, with the old ones left out and no new one stored.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    static string NoneByHand(string asks, string title, string region, string? lede = null) =>
        Cards.Computed(asks, $"<p class=\"degraded\" data-summary data-none-yet>{Escaped(OldResults.ByHandAlone)}</p>", title: title, lede: lede, region: region);

    string LongSearchCard(UniverseChoice reading, IReadOnlyList<LongSearchRow> searches, IReadOnlyList<PlanPointRow> points)
    {
        if (searches.Count == 0 && points.Count == 0 && !OldResults.WaitsByHand(reading.Code))
        {
            return Cards.Computed(
                "Would a fresh search choose differently?",
                Marks.MarkRenderer.CardSummary(LongSearchSaid(reading, searches, points)) + "<p class=\"degraded\" data-long-search=\"none\">No search over the long history and no test of the buy and sell points is stored for this index. Each runs by hand with 'loop-search --long' and 'plan-points'.</p>",
                title: "Settings searched again",
                lede: LongSearchLede,
                region: "loop-long");
        }

        return SearchesCard(reading, searches) + PlansCard(reading, points);
    }

    static string SearchesCard(UniverseChoice reading, IReadOnlyList<LongSearchRow> searches)
    {
        if (searches.Count == 0)
        {
            return OldResults.WaitsByHand(reading.Code) ? NoneByHand("Would a fresh search choose differently?", "Settings searched again", "loop-long", LongSearchLede) : string.Empty;
        }

        var body = new StringBuilder(Marks.MarkRenderer.CardSummary(Invariant($"{searches.Count(row => row.Passed)} of {searches.Count} fresh searches beat the rule they were measured against on every check.")));

        body.Append("<p class=\"card-note\">Would a fresh search choose different settings? Each row sets the rule the search was measured against beside what the search would use. The last figures are the gain per trade over simply holding the index's own fund for the same days.</p>");
        body.Append("<div class=\"tbl-wrap\"><table class=\"loop-table\" data-table=\"long-search\"><thead><tr><th>Strategy</th><th>First test year</th><th>The rule it measured</th><th>The search would use</th><th class=\"r\">Trades</th><th>Chance it is luck</th><th class=\"r\">Full years better</th><th class=\"r\">Against the fund</th><th>Verdict</th></tr></thead><tbody>");

        foreach (var row in searches)
        {
            var would = row.Words is null ? "no setting was good enough" : row.Words.Contains('=', StringComparison.Ordinal) ? "a different combination of this strategy's settings" : row.Words;

            body.Append(Invariant($"<tr data-family=\"{Escaped(row.Family)}\" data-passed=\"{(row.Passed ? "yes" : "no")}\"{PastResult.Of(reading.Code, row.Family, row.Run).Attributes}{Marks.StoredFigures.Mark(Marks.StoredFigures.Row(Marks.StoredFigures.LongSearch, reading.Code, row.Family), ("adjusted", row.Adjusted), ("fund_edge", row.FundEdge), ("current_fund_edge", row.CurrentFundEdge), ("units", row.Units))}><td>{FamilyTag(row.Family)}</td><td class=\"n\">{row.FirstTestYear}</td><td>{Escaped(row.Current)}{Marks.MarkRenderer.MeasuredNote(row.Standing)}</td><td{(row.Words is { } stored && stored.Contains('=', StringComparison.Ordinal) ? $" title=\"{Escaped(stored)}\"" : string.Empty)}>{Escaped(would)}{(row.Words is null ? string.Empty : Marks.MarkRenderer.LeftOutLine(row.LeftOut))}</td><td class=\"n\">{row.Units:N0}</td><td>{Marks.ChanceMark.Draw(row.Adjusted, Core.Loop.LoopGate.Bar)}</td><td class=\"n\">{row.Better} of {row.Counted}</td><td class=\"n\">{Edge(row.FundEdge)}<br><span class=\"muted\">the rule {Edge(row.CurrentFundEdge)}</span></td><td>{(row.Passed ? "Passed" : "Did not pass")}</td></tr>"));
        }

        body.Append("</tbody></table></div>");

        return Cards.Computed("Would a fresh search choose differently?", body.ToString(), title: "Settings searched again", lede: LongSearchLede, region: "loop-long");
    }

    // The recommended plan beside today's, each span's two stored figures drawn as two bars on the table's one scale.
    static string PlansCard(UniverseChoice reading, IReadOnlyList<PlanPointRow> points)
    {
        if (points.Count == 0)
        {
            return OldResults.WaitsByHand(reading.Code) ? NoneByHand("How each strategy buys and sells", "The recommended plan beside today's", "loop-plans") : string.Empty;
        }

        var body = new StringBuilder(Marks.MarkRenderer.CardSummary(Invariant($"{points.Count(row => row.Combination is not null)} of {points.Count} strategies have a recommended way to buy and sell, per $1 risked beside the plan traded today.")));
        var widest = points.SelectMany(row => new[] { row.EdgePerPick, row.TradedEdgePerPick, row.LaterEdgePerPick, row.TradedLaterEdgePerPick }).Max(figure => Math.Abs(figure ?? 0));

        string Bar(double? figure, bool today) => figure is not { } held || widest <= 0 ? string.Empty
            : Invariant($"<i class=\"lp-hbar\"{(today ? " data-today" : string.Empty)}{(held < 0 ? " data-loss" : string.Empty)} style=\"width:{Math.Abs(held) / widest * 90:0.#}px\"></i>");

        string Pair(double? it, double? today) => $"{Bar(it, false)}{Bar(today, true)}<span class=\"lp-pairsaid\"><b>{Edge(it)}</b> · today {Edge(today)}</span>";

        body.Append("<div class=\"tbl-wrap\"><table class=\"loop-table\" data-table=\"plan-points\"><thead><tr><th>Strategy</th>" + Meanings.Short("Recommended plan", "Recommended way to buy and sell") + "<th class=\"r\">Times bought</th><th class=\"r\">Share of picks bought</th>" + Meanings.Short("Gain, 2005 to 2018", "Gain per pick, 2005 to 2018: it and today's plan") + Meanings.Short("Gain, from 2019", "Gain per pick, from 2019: it and today's plan") + "<th class=\"r\">Against the fund</th></tr></thead><tbody>");

        foreach (var row in points)
        {
            var rate = row.FillRate is { } held ? held.ToString("0%", CultureInfo.InvariantCulture) : "none";

            body.Append(Invariant($"<tr data-family=\"{Escaped(row.Family)}\"{PastResult.Of(reading.Code, row.Family, row.Run).Attributes}{Marks.StoredFigures.Mark(Marks.StoredFigures.Row(Marks.StoredFigures.PlanPoint, reading.Code, row.Family), ("edge_per_pick", row.EdgePerPick), ("traded_edge_per_pick", row.TradedEdgePerPick), ("later_edge_per_pick", row.LaterEdgePerPick), ("traded_later_edge_per_pick", row.TradedLaterEdgePerPick))}><td>{FamilyTag(row.Family)}</td><td>{Escaped(row.Combination ?? "none was bought often enough to judge")}</td><td class=\"n\">{(row.Fills is { } fills ? fills.ToString("N0", CultureInfo.InvariantCulture) : "none")}</td><td class=\"n\">{rate}</td><td data-span=\"early\">{Pair(row.EdgePerPick, row.TradedEdgePerPick)}</td><td data-span=\"late\">{Pair(row.LaterEdgePerPick, row.TradedLaterEdgePerPick)}</td><td class=\"n\">{Edge(row.FundEdgePerPick)}<br><span class=\"muted\">from 2019 {Edge(row.LaterFundEdgePerPick)}</span></td></tr>"));
        }

        // The figures from 2019 were read in choosing the plans too: the stop's width and the entry's distance were chosen on them,
        // so they read high as well, and a plan's own record from the day it started trading is its test.
        body.Append("</tbody></table></div>").Append(Invariant($"<p class=\"card-note\" data-long-note=\"chosen\">{Escaped(PlanPointsNote)}</p>"));

        return Cards.Computed("How each strategy buys and sells", body.ToString(), title: "The recommended plan beside today's", region: "loop-plans");
    }
}
