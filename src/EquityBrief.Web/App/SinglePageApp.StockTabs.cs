using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The stock's one page: its masthead, then six tabs, its plans and trades first, its chart and figures, and the report's
// sections split under The business, Analysts and insiders, Value and technicals, and News and risks. Each section of the
// report stands under exactly one tab, and an address naming a tab opens on it.
// see: A stock has one page at both of its addresses with its plans and trades first and the report's sections under four tabs
// see: A stock's one page holds its plans and trades alone under the first tab and every link to the stock's name opens it
public sealed partial class SinglePageApp
{
    public const string PlansTab = "plans";

    public const string ChartTab = "chart";

    public const string BusinessTab = "business";

    public const string AnalystsTab = "analysts";

    public const string ValueTab = "value";

    public const string NewsTab = "news";

    public const string TabKey = "tab";

    public static IReadOnlyList<(string Key, string Name)> StockTabs { get; } =
    [
        (PlansTab, "Plans and trades"),
        (ChartTab, "Chart"),
        (BusinessTab, "The business"),
        (AnalystsTab, "Analysts and insiders"),
        (ValueTab, "Value and technicals"),
        (NewsTab, "News and risks"),
    ];

    // The pick's own card, which stands beside the stock's plans and trades and above how to read the page.
    const string PlanCardPart = "plan-card";

    // The entry check, which opens Value and technicals.
    const string EntryCheckPart = "entry-check";

    // What marks an element the page asks Yahoo for by itself as it opens.
    const string AsksByItself = "data-ask=\"yes\"";

    // The tab each of the report's places stands under.
    public static string TabOf(string place) => place switch
    {
        "how-to-read" => PlansTab,
        "card" => PlanCardPart,
        "short" or "quarter" or "management" or "segments" or "margins" or "fundamentals" or "dividend" => BusinessTab,
        "analysts" or "insiders" or "reactions" => AnalystsTab,
        "valuation" or "chart" or "long-view" or "how-it-got-here" or "levels" or "plan" or "rules" or "peers" => ValueTab,
        _ => NewsTab,
    };

    static StringBuilder Tab(IDictionary<string, StringBuilder> tabs, string key)
    {
        if (!tabs.TryGetValue(key, out var held))
        {
            held = new StringBuilder();
            tabs[key] = held;
        }

        return held;
    }

    // The stock's one page: the chart page's notices and masthead, then its plans and trades alone under the first tab, the
    // chart, the brief read, the graphs and the figures under the second, and the report's sections under the other four, its
    // standing opening The business; the rest of the report's region, the lines naming where a setup holds it and the walk,
    // beneath.
    string TabbedStock(
        MarkRenderer marks,
        ChartPageView view,
        IReadOnlyList<ChartBar> bars,
        NameMast? mast,
        LiveQuoteView? quote,
        QuoteSession? quoteSession,
        SuspectPrices? suspect,
        bool? watched,
        string? universe,
        IReadOnlyList<DividendWait>? dividendWaits,
        string? entryCheck,
        IReadOnlyDictionary<string, string> report,
        string? reportRest,
        string? tab)
    {
        var ticker = view.Ticker;
        var kept = (universe is { Length: > 0 } index ? "&universe=" + Uri.EscapeDataString(index) : string.Empty)
            + (view.From is { Length: > 0 } opened ? "&" + MarkRenderer.FromKey + "=" + Uri.EscapeDataString(opened) : string.Empty);
        var last = bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null;
        var region = new StringBuilder();
        var plans = new StringBuilder();
        var brief = view.Brief;

        region.Append(Invariant($"<section class=\"chart-page stock-page\" data-ticker=\"{Escaped(ticker)}\" data-interval=\"{Escaped(view.Interval)}\">"));
        region.Append(marks.PricesSuspect(ticker, suspect));
        region.Append(marks.DividendWaits(ticker, dividendWaits));
        region.Append(MarkRenderer.StockTrail(ticker, view.From));
        region.Append(Masthead(ticker, bars, mast, quote, quoteSession, asksForQuotes: true, night: null, suspect, watched, string.Empty));

        // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
        if (view.Stock is { } stock)
        {
            plans.Append(Cards.Computed("Its plans and trades", marks.StockPlans(stock), title: "Its plans and trades now", stamp: Cards.Night(last), id: "stock-plans", region: "chart-page-plans") + report.GetValueOrDefault(PlanCardPart) + ComingCard(view));

            var own = brief?.Panels.FirstOrDefault(panel => panel.Key == "way-in");

            if (own is not null && (brief!.OwnPlan || (stock.Live.Count > 0 && !stock.Live.Any(plan => brief.Reads is { } read && plan.Family == read.Family && plan.Listed == read.Listed))))
            {
                brief = brief with { Panels = [.. brief.Panels.Where(panel => panel != own)] };
            }

            plans.Append(stock.Live.Count == 0 && own is not null && brief!.OwnPlan ? Cards.Computed("A plan of its own", marks.OwnPlan(own), title: MarkRenderer.OwnPlanHeading, stamp: Cards.Night(last), id: "own-plan", region: "chart-page-own-plan") : string.Empty);
            plans.Append(Cards.Computed("Every time it qualified", marks.EveryTimeItQualified(stock), title: "Every time it qualified", stamp: Cards.Night(last), id: "qualified", region: "chart-page-qualified"));
        }

        plans.Append(view.Stock is null ? report.GetValueOrDefault(PlanCardPart) : null).Append(report.GetValueOrDefault(PlansTab));

        // The report opens The business: its standing and the controls that write it again, or that none is written with the
        // request, then its short version and the business's sections. The brief read stands under the chart, and the entry
        // check opens Value and technicals.
        // see: A stock has one page at both of its addresses with its plans and trades first and the report's sections under four tabs
        var standing = view.ReportWritten is not null
            ? marks.ReportStanding(ticker, view.Standing, namesTheDay: true)
            : Invariant($"<div class=\"report-line\" data-report=\"none\"><p>No report is written yet for {Escaped(ticker)}. Every computed figure stands under the tabs meanwhile.</p>{MarkRenderer.AskForAReport(ticker)}</div>");

        // see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
        var briefCard = brief is { } briefRead
            ? Cards.Computed("In brief", marks.BriefRead(ticker, briefRead), title: Invariant($"{Escaped(ticker)} in brief"), stamp: Cards.Night(last), id: "brief", region: "chart-page-brief")
            : string.Empty;

        // The candles are most of the chart's tab. That tab stands in a page opened on another where its graphs ask Yahoo by
        // themselves, and the candles are then sent when the tab is pressed.
        // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
        var candles = ChartCard(marks, view, bars, ticker, kept, id: "candles");
        var graphs = GraphsCard(marks, view, ticker, last);

        if (tab != ChartTab && graphs.Contains(AsksByItself, StringComparison.Ordinal))
        {
            candles = $"<div{OpenedParts.On("candles")}>{candles}</div>";
        }

        var panels = new Dictionary<string, string>(report, StringComparer.Ordinal)
        {
            [PlansTab] = plans.ToString(),
            [ChartTab] = candles + briefCard + graphs + FiguresCard(view, kept, last),
            [BusinessTab] = standing + report.GetValueOrDefault(BusinessTab),
            [ValueTab] = (report.GetValueOrDefault(EntryCheckPart) is { Length: > 0 } checkedAtEntry ? checkedAtEntry : brief is null ? string.Empty : entryCheck ?? string.Empty) + report.GetValueOrDefault(ValueTab),
        };

        region.Append(TabbedPanels(ticker, panels, tab));
        region.Append(reportRest ?? string.Empty);

        return region.Append("</section>").ToString();
    }

    // The six tabs over their panels, the one the address names open and otherwise the plans and trades.
    static string TabbedPanels(string ticker, IReadOnlyDictionary<string, string> panels, string? shown)
    {
        var open = StockTabs.Any(tab => tab.Key == shown) ? shown! : PlansTab;
        var html = new StringBuilder("<div class=\"stock-tabs\" data-stock-tabs>");

        foreach (var (key, _) in StockTabs)
        {
            html.Append(Invariant($"<input type=\"radio\" class=\"sp-tab\" name=\"sp-tab\" id=\"sp-tab-{key}\" value=\"{key}\"{(key == open ? " checked" : string.Empty)}>"));
        }

        html.Append("<nav class=\"sp-tabs\" aria-label=\"" + Escaped(ticker) + "'s parts\">");
        html.Append(string.Concat(StockTabs.Select(tab => Invariant($"<label for=\"sp-tab-{tab.Key}\" data-tab=\"{tab.Key}\">{Escaped(tab.Name)}</label>"))));
        html.Append("</nav>");

        foreach (var (key, name) in StockTabs)
        {
            var panel = panels.GetValueOrDefault(key) is { Length: > 0 } held ? held : Invariant($"<p class=\"empty\">Nothing is stored for {Escaped(ticker)} under {Escaped(name)} yet.</p>");

            // A tab stands in the page as it opens where it is the one open, or holds what the page asks Yahoo for by itself; any other
            // is sent when it is pressed.
            // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
            html.Append(Invariant($"<div class=\"sp-panel\" data-tab=\"{key}\"{(key == open || panel.Contains(AsksByItself, StringComparison.Ordinal) ? string.Empty : OpenedParts.On("tab-" + key))}>{panel}</div>"));
        }

        return html.Append("</div>").ToString();
    }
}
