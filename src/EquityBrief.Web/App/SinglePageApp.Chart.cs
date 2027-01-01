using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One figure of the chart page's grid: its label, the figure as the page writes it, the stored value whole on its element
// where it has one, its hue where it is signed, the page it opens where it opens one, and where it names several stocks
// the page each opens.
public sealed record GridFigure(string Label, string Shown, string? Value = null, string? Hue = null, string? Href = null, IReadOnlyList<(string Text, string Href)>? Links = null);

// One group of the chart page's grid, its heading and its figures in order.
public sealed record GridGroup(string Key, string Heading, IReadOnlyList<GridFigure> Figures);

// One route the read surface answered since it started: its pattern, how many of its times are read, and their median
// and slowest in milliseconds.
public sealed record RouteTime(string Route, int Requests, double Median, double Slowest);

// A stretch of the weekly or monthly chart holding no daily row, between the candles either side of it.
public sealed record ChartGap(DateOnly After, DateOnly Before);

// A real event the chart check confirmed: its session, its kind and what happened in words.
public sealed record ChartNote(DateOnly Session, string Kind, string Says);

// From 20.12 what the chart page's graphs draw, each from a figure the report reads: the newest prints' earnings a share
// against their estimates and the quarter to report next, the newest quarters' revenue and net income with the net
// margin in the currency the filings state, and the analysts' figures with the price the target is set against; and
// from 20.13 the newest answers Yahoo and TipRanks gave for the stock, whether the page asks Yahoo again on this New
// York day, the month's TipRanks calls as last read and the instant the page is drawn at.
public sealed record ChartGraphs(
    IReadOnlyList<EquityBrief.Core.Report.EarningsPrint> Prints,
    (DateOnly Ends, decimal Eps)? Next,
    IReadOnlyList<EquityBrief.Core.Report.QuarterIncome> Income,
    string Currency,
    EquityBrief.Core.Report.AnalystReading? Analysts,
    decimal? Price,
    EquityBrief.Core.Analysts.YahooAnalystView? Yahoo = null,
    bool AsksYahoo = false,
    EquityBrief.Core.Analysts.TipRanksView? TipRanks = null,
    EquityBrief.Core.Analysts.TipRanksCalls? Calls = null,
    DateTimeOffset? Now = null)
{
    // The newest report, which the analysts' targets and actions are read against.
    public DateOnly? NewestReport { get; init; }
}


// The chart page as the shell draws it: the stock, the interval shown, its candles with the averages at each, the night's
// bands, a listing rule's plan as lines, the report and ex-dividend marks, the stretches holding no daily row, the line
// naming what the weekly and monthly charts read before the store's year, the grid's groups, the day the stock's
// report was written, none where none is, and the written report's standing with the controls that write it again; from
// 20.12 its graphs; from 22.4 its brief read; and from 22.8 its fundamentals card.
public sealed record ChartPageView(
    string Ticker,
    string Interval,
    IReadOnlyList<ChartCandle> Candles,
    IReadOnlyList<ChartBand> Bands,
    IReadOnlyList<ChartPlan> Plans,
    IReadOnlyList<ChartEvent> Events,
    IReadOnlyList<ChartGap> Gaps,
    string? Before,
    IReadOnlyList<GridGroup> Grid,
    DateOnly? ReportWritten,
    ReportStandingView? Standing = null,
    ChartGraphs? Graphs = null,
    BriefView? Brief = null,
    FundamentalsView? Fundamentals = null,
    IReadOnlyList<ChartNote>? Notes = null)
{
    // From 24.58 the stock's plans and trades in every account and every time it was picked, none on the read-only copy; and where
    // the page was opened from.
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    public StockPlansView? Stock { get; init; }

    // What is due over the next ten trading days for its open trades and waiting orders, none where it has neither.
    // see: What is coming up for the open trades and waiting orders is worked by one function that Accounts and a stock's page both draw
    public ComingUpView? Coming { get; init; }

    public string? From { get; init; }
}

// The chart page, which every link opening a stock opens first, and the masthead it shares with the name page.
// see: Every link that opens a stock opens its chart page first, and the chart page links to its report with the controls that write it again
public sealed partial class SinglePageApp
{
    public const string ChartRoute = MarkRenderer.ChartRoute;

    // How many of a chart's real events its lines name.
    public const int NotesShown = 6;

    static string ComingCard(ChartPageView view) =>
        view.Coming is not { } coming ? string.Empty
        : Cards.Computed("Coming up", MarkRenderer.ComingUpOwn(coming), title: MarkRenderer.ComingUpOwnHeading, stamp: Cards.Night(coming.Night), id: "coming-up", region: "chart-page-coming");

    // The real events the chart shows, each what happened on its date, the newest few with how many more are on file.
    // see: A real event the chart check confirms is a line beneath the chart saying what happened on that date
    public static string ChartNotes(IReadOnlyList<ChartNote> notes)
    {
        if (notes.Count == 0)
        {
            return string.Empty;
        }

        var lines = new StringBuilder("<ul class=\"chart-notes\">");

        foreach (var note in notes.Take(NotesShown))
        {
            lines.Append(FormattableString.Invariant($"<li class=\"chart-note\" data-kind=\"{Escaped(note.Kind)}\" data-on=\"{note.Session:yyyy-MM-dd}\">{Escaped(note.Says)}</li>"));
        }

        lines.Append(notes.Count > NotesShown ? FormattableString.Invariant($"<li class=\"chart-note muted\">And {notes.Count - NotesShown} earlier.</li>") : string.Empty);

        return lines.Append("</ul>").ToString();
    }

    // The intervals the chart page offers, each by the word its link carries.
    public static IReadOnlyList<(string Word, string Label)> Intervals { get; } =
    [
        ("daily", "Daily"),
        ("weekly", "Weekly"),
        ("monthly", "Monthly"),
    ];

    // The line the masthead carries: the ticker, the company, the index that holds it and its sector, and the price
    // now. In the regular session that is the provider's delayed quote with its own time and its change on the
    // previous close, which the worker's quote job asked for and the page's script asks for again at most every
    // five minutes while the page is open, marked LIVE; once the session closes, its last quote marked CLOSED until the
    // bars hold the session's close, and then the last stored close with its change on the day and the session it is
    // from, marked CLOSED, or LAST CLOSE inside the session before a quote is stored. Levels and the plan are read from
    // completed sessions whichever is shown, and say so.
    // The name page and the chart page draw it alike, each with its own link after the sector.
    // see: The masthead marks its price LIVE while the session is open and CLOSED outside it, the session's last quote standing until the bars hold its close
    // see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
    public static string Masthead(
        string ticker,
        IReadOnlyList<ChartBar> bars,
        NameMast? mast,
        LiveQuoteView? quote,
        QuoteSession? quoteSession,
        bool asksForQuotes,
        DateOnly? night,
        SuspectPrices? suspect,
        bool? watched,
        string link)
    {
        var session = bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null;
        var identity = new StringBuilder();
        var drawnQuote = QuoteDrawn(quote, quoteSession, night, session);
        var closed = night is not null || quoteSession is not { IsOpen: true };
        var live = closed ? null : drawnQuote;

        identity.Append(FormattableString.Invariant($"<span class=\"m-tk\">{Escaped(ticker)}</span>"));
        identity.Append(Marks.CompanyName.Drawn(mast?.Company, "m-co"));
        identity.Append(mast?.Index is { Length: > 0 } || mast?.Sector is { Length: > 0 }
            ? FormattableString.Invariant($"<span class=\"m-ix\">{string.Join(" · ", new[] { mast?.Index, mast?.Sector }.Where(part => part is { Length: > 0 }).Select(part => Escaped(part!)))}</span>")
            : string.Empty);
        identity.Append(FormattableString.Invariant($"<span class=\"m-price\" data-live=\"{(live is null ? "no" : "yes")}\">{PriceNow(bars, mast, drawnQuote, closed)}</span>"));
        identity.Append(watched is { } held ? WatchControl(ticker, held) : string.Empty);

        var asOf = "<span class=\"m-when\">" + (drawnQuote is { } quoted
            ? QuoteAsOf(quoted, session, closed)
            : session is { } last
                ? FormattableString.Invariant($"As of the close of {last:yyyy-MM-dd}, the last stored price{(suspect is null ? string.Empty : ". Prices may be out of date; see below")}. Levels and the plan come from completed sessions to {last:yyyy-MM-dd}")
                : "No session is stored for this name") + "</span>";

        asOf += mast?.Sector is { Length: > 0 } sector
            ? FormattableString.Invariant($" · <a href=\"#/universe?sector={Uri.EscapeDataString(sector)}\">{Escaped(sector)}</a>{(mast.Industry is { Length: > 0 } industry ? FormattableString.Invariant($", {Escaped(industry)}") : string.Empty)}")
            : string.Empty;

        asOf += link;

        // Where the page asks for its quote: its route, and the session's open and close, so the shell's script asks
        // only inside it, while the page is shown, and no more often than the interval. A page about an earlier night
        // and the exported file ask for none.
        var asks = night is null && quoteSession is { } window && asksForQuotes
            ? FormattableString.Invariant($" data-quote-route=\"{QuoteRoute}{Escaped(ticker)}\" data-session-open=\"{window.Open.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\" data-session-close=\"{window.Close.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\" data-interval-minutes=\"{EquityBrief.Core.Quotes.QuoteLimits.IntervalMinutes}\" data-asked=\"{(quote is { } stored ? FormattableString.Invariant($"{stored.AskedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}") : string.Empty)}\"")
            : string.Empty;

        return Cards.Masthead(ticker, identity.ToString(), asOf, asks);
    }

    // The chart page: the name page's masthead, the line opening the report or saying none is written with the name
    // page's own request, the chart full width above everything else with its interval links, its bands' toggle and
    // the line the pointer reads, then the grid of stored figures in groups. The index the page was opened under is kept
    // in every link the page draws.
    public string ChartRegion(
        MarkRenderer marks,
        ChartPageView view,
        IReadOnlyList<ChartBar> bars,
        NameMast? mast,
        LiveQuoteView? quote,
        QuoteSession? quoteSession,
        SuspectPrices? suspect,
        bool? watched,
        string? universe,
        IReadOnlyList<DividendWait>? dividendWaits = null,
        // What the page's region under "If you want in" draws of a stock a family lists on the night.
        string? entryCheck = null,
        // The report's sections by tab and the rest of its region, where the page is the stock's one page, and the tab the
        // address names.
        IReadOnlyDictionary<string, string>? report = null,
        string? reportRest = null,
        string? tab = null)
    {
        if (report is not null)
        {
            return TabbedStock(marks, view, bars, mast, quote, quoteSession, suspect, watched, universe, dividendWaits, entryCheck, report, reportRest, tab);
        }

        var ticker = view.Ticker;
        var kept = (universe is { Length: > 0 } index ? "&universe=" + Uri.EscapeDataString(index) : string.Empty)
            + (view.From is { Length: > 0 } opened ? "&" + MarkRenderer.FromKey + "=" + Uri.EscapeDataString(opened) : string.Empty);
        var region = new StringBuilder();

        region.Append(FormattableString.Invariant($"<section class=\"chart-page\" data-ticker=\"{Escaped(ticker)}\" data-interval=\"{Escaped(view.Interval)}\">"));
        region.Append(marks.PricesSuspect(ticker, suspect));
        region.Append(marks.DividendWaits(ticker, dividendWaits));
        region.Append(MarkRenderer.StockTrail(ticker, view.From));
        region.Append(Masthead(ticker, bars, mast, quote, quoteSession, asksForQuotes: true, night: null, suspect, watched, string.Empty));

        // From 24.58 the stock's plans and trades in every account first, the chart drawing the one chosen, and every time it was
        // picked beneath it; its own provisional plan beside them only where none is live. Everything else keeps its order below.
        // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
        var brief = view.Brief;
        var opening = string.Empty;

        if (view.Stock is { } stock)
        {
            region.Append(Cards.Computed("Its plans and trades", marks.StockPlans(stock), title: "Its plans and trades now", stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: "stock-plans", region: "chart-page-plans"));
            region.Append(ComingCard(view));

            // The panel of a way in stays where it reads a plan or a trade whose card stands above, or where no card does and it reads a
            // rule's; the page's own leaves it, for a card of its own where no plan is live and for none where one is.
            var own = brief?.Panels.FirstOrDefault(panel => panel.Key == "way-in");

            if (own is not null && (brief!.OwnPlan || (stock.Live.Count > 0 && !stock.Live.Any(plan => brief.Reads is { } read && plan.Family == read.Family && plan.Listed == read.Listed))))
            {
                brief = brief with { Panels = [.. brief.Panels.Where(panel => panel != own)] };
            }

            region.Append(stock.Live.Count == 0 && own is not null && brief!.OwnPlan ? Cards.Computed("A plan of its own", marks.OwnPlan(own), title: MarkRenderer.OwnPlanHeading, stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: "own-plan", region: "chart-page-own-plan") : string.Empty);
            region.Append(ChartCard(marks, view, bars, ticker, kept));
            region.Append(Cards.Computed("Every time it qualified", marks.EveryTimeItQualified(stock), title: "Every time it qualified", stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: "qualified", region: "chart-page-qualified"));
        }
        else
        {
            opening = ChartCard(marks, view, bars, ticker, kept);
        }

        // The report: a link to it with the day it was written, its standing and the controls that write it again, or that
        // none is written and the name page's request.
        region.Append(view.ReportWritten is { } written
            ? FormattableString.Invariant($"<p class=\"report-line\" data-report=\"written\" data-written=\"{written:yyyy-MM-dd}\"><a class=\"btn open-report\" href=\"{NameRoute}{Uri.EscapeDataString(ticker)}\">Open the report</a> <span class=\"muted\">written {written:yyyy-MM-dd}</span></p>") + marks.ReportStanding(ticker, view.Standing, namesTheDay: false)
            : FormattableString.Invariant($"<div class=\"report-line\" data-report=\"none\"><p>No report is written yet for {Escaped(ticker)}. <a href=\"{NameRoute}{Uri.EscapeDataString(ticker)}\">Its page</a> holds every computed figure meanwhile.</p>{MarkRenderer.AskForAReport(ticker)}</div>"));

        // From 22.4 the brief read under the report line and above the chart, every line written by code.
        // see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
        if (brief is { } read)
        {
            region.Append(entryCheck ?? string.Empty);
            region.Append(Cards.Computed("In brief", marks.BriefRead(ticker, read), title: FormattableString.Invariant($"{Escaped(ticker)} in brief"), stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: "brief", region: "chart-page-brief"));
        }

        // From 22.8 the fundamentals card beneath the brief read, every line written by code from the stored scorecard.
        // see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
        if (view.Fundamentals is { } fundamentals)
        {
            region.Append(Cards.Computed("Fundamentals", marks.Fundamentals(ticker, fundamentals), title: FormattableString.Invariant($"{Escaped(ticker)}'s fundamentals"), stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: "fundamentals", region: "chart-page-fundamentals"));
        }

        region.Append(opening);

        var last = bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null;

        region.Append(GraphsCard(marks, view, ticker, last));
        region.Append(FiguresCard(view, kept, last));
        region.Append("</section>");

        return region.ToString();
    }

    // From 20.12 the graphs beneath the chart, each from a figure the report reads, and from 20.13 the analysts as Yahoo
    // answered when the page opened and TipRanks on its press; none where the page reads no graph.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    static string GraphsCard(MarkRenderer marks, ChartPageView view, string ticker, DateOnly? last)
    {
        var region = new StringBuilder();

        if (view.Graphs is { } graphs)
        {
            var drawn = new StringBuilder("<div class=\"chart-graphs\">");

            drawn.Append("<section class=\"chart-graph\" data-graph=\"earnings\"><h3>Earnings a share against the estimate</h3>").Append(graphs.Next is null ? string.Empty : MarkRenderer.SetBefore(graphs.Analysts?.FetchedOn, graphs.NewestReport)).Append("<div class=\"fig\">").Append(marks.EarningsDots(ticker, graphs.Prints, graphs.Next)).Append("</div></section>");
            drawn.Append("<section class=\"chart-graph\" data-graph=\"income\"><h3>Revenue against net income</h3><div class=\"fig\">").Append(marks.IncomeBars(ticker, graphs.Income, graphs.Currency)).Append("</div></section>");
            drawn.Append(AnalystsSection(marks, ticker, graphs));
            drawn.Append(RatingsSection(marks, ticker, graphs.TipRanks, graphs.Calls, graphs.Now ?? DateTimeOffset.MinValue));
            drawn.Append("</div>");
            drawn.Append(Cards.Key(
                "How to read it.",
                "Each print's estimate before its report is the hollow dot and the earnings a share it reported the filled one, green where it beat the estimate and red where it missed, with the difference beneath; the dashed dot after them is the analysts' consensus for the quarter to report next. The bars are each quarter's revenue and net income as filed, net income green where it was a profit and red where it was a loss, and the line is the net margin, read on the axis at the right. The analysts' targets are drawn as Yahoo answered when the page was opened, once a New York day: the band runs from the lowest target to the highest, the bar is their mean and the diamond their median, set against the price drawn with how far the mean stands above or below it; until Yahoo answers, the provider's mean target alone is drawn. Beneath it the analysts' rating counts are stacked a month at a time, Yahoo's four months where it answered and the provider's twelve where it did not, a month no fetch fell in dashed, and each firm's rating action follows, newest first. The press asks TipRanks for each analyst's newest rating with the analyst's record, one of the month's calls, and closes for 15 days once TipRanks has answered for the stock.",
                "These are the report's own figures and the analysts' as Yahoo and TipRanks answered, drawn as pictures and tables, and no rule reads them from this page."));

            region.Append(Cards.Computed("The earnings and the analysts", drawn.ToString(), title: "Earnings, revenue and the analysts", stamp: Cards.Night(last), id: "graphs", region: "chart-page-graphs"));
        }

        return region.ToString();
    }

    // The grid of stored figures in groups, the index the page was opened under kept in each link.
    static string FiguresCard(ChartPageView view, string kept, DateOnly? last)
    {
        var grid = new StringBuilder();

        grid.Append("<div class=\"chart-grid\">");

        foreach (var group in view.Grid)
        {
            grid.Append(FormattableString.Invariant($"<section class=\"grid-group\" data-group=\"{Escaped(group.Key)}\"><h3>{Escaped(group.Heading)}</h3><dl>"));

            foreach (var figure in group.Figures)
            {
                var shown = figure.Links is { Count: > 0 } links
                    ? string.Join(", ", links.Select(link => FormattableString.Invariant($"<a href=\"{Escaped(link.Href)}{kept.Replace("&", "?", StringComparison.Ordinal)}\">{Escaped(link.Text)}</a>")))
                    : figure.Href is { } href
                        ? FormattableString.Invariant($"<a href=\"{Escaped(href)}\">{Whole(Escaped(figure.Shown))}</a>")
                        : Whole(Escaped(figure.Shown));
                var classes = string.Join(' ', new[] { figure.Hue, figure.Shown == NotStored || figure.Shown.StartsWith(NotStoredBecause(string.Empty), StringComparison.Ordinal) ? "degraded" : null }.Where(part => part is not null));

                grid.Append(FormattableString.Invariant($"<dt>{Escaped(figure.Label)}</dt><dd{(classes.Length > 0 ? FormattableString.Invariant($" class=\"{classes}\"") : string.Empty)}{(figure.Value is { } value ? FormattableString.Invariant($" data-value=\"{Escaped(value)}\"") : string.Empty)}>{shown}</dd>"));
            }

            grid.Append("</dl></section>");
        }

        grid.Append("</div>");
        grid.Append(Cards.Key(
            "How to read it.",
            "Every figure is read from what the store holds for the stock, worked by the same function the stock's report page uses for it. A figure EquityBrief fetches and holds none of for this stock says not stored. Where no dividend is kept in the year and the company's fetch files a dividend rate of nought, or no rate beside dividends kept from before the year, each dividend figure says pays none, but its last whole year's still draws what it paid where it paid in that year. The returns are the newest close over the close the span reaches back to, over the stored year and, for the longer spans, the month-end closes of the history pulled before it.",
            "A figure here is context for the chart and no rule reads it from this page."));

        return Cards.Computed("The figures", grid.ToString(), title: "The stock in figures", stamp: Cards.Night(last), id: "figures", region: "chart-page-figures");
    }

    // The chart's card: its interval links, its levels' toggle, the line the pointer reads, the chart with the plan shown and a flag
    // on each night the stock was picked, the real events and the holes beneath it, and how to read it.
    // The stock's one page names it apart from the report's own chart of its levels and momentum, which the page also draws.
    static string ChartCard(MarkRenderer marks, ChartPageView view, IReadOnlyList<ChartBar> bars, string ticker, string kept, string id = "chart")
    {
        var chart = new StringBuilder();

        // A page opened at one trade keeps that trade chosen as the interval changes.
        kept += view.Stock is { Named: true, Chosen: { } named } ? "&" + MarkRenderer.PlanKey + "=" + Uri.EscapeDataString(named) : string.Empty;

        chart.Append("<div class=\"chart-controls\"><nav class=\"intervals\" aria-label=\"The chart's interval\">");

        foreach (var (word, label) in Intervals)
        {
            var current = string.Equals(word, view.Interval, StringComparison.Ordinal);

            chart.Append(FormattableString.Invariant($"<a class=\"interval{(current ? " on" : string.Empty)}\" data-interval=\"{word}\" href=\"{ChartRoute}{Uri.EscapeDataString(ticker)}?interval={word}{kept}\"{(current ? " aria-current=\"page\"" : string.Empty)}>{label}</a>"));
        }

        chart.Append("</nav>");
        chart.Append(view.Bands.Count > 0
            ? "<button type=\"button\" class=\"btn-2 bands-toggle\" data-bands-toggle aria-pressed=\"false\">Show the night's levels</button>"
            : "<span class=\"muted bands-none\">No level stored for the night</span>");
        chart.Append("</div>");

        chart.Append(view.Candles.Count > 0
            ? FormattableString.Invariant($"<p class=\"chart-reading\" aria-live=\"polite\">{MarkRenderer.ChartReading(view.Candles, view.Candles.Count - 1)}</p>")
            : string.Empty);

        // The flags of one account at a time, the one whose tab is open, and a sold trade it opens on with its lines drawn.
        // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
        var tabbed = view.Stock is { Accounts.Count: > 0 } held ? held : null;
        ChartFlag[] flags =
        [
            .. (view.Stock?.Flagged ?? []).Select(plan => new ChartFlag(plan.Key, plan.Listed, plan.Flag, plan.Kind, plan.Buy, plan.Stop, plan.TakeProfit, plan.Until)
            {
                Account = tabbed is null ? null : plan.Account,
                Shown = tabbed is null || plan.Account == tabbed.Open,
                Drawn = tabbed is not null && !plan.Live && plan.Key == tabbed.Chosen,
            }),
        ];

        chart.Append(flags.Length > 0 ? "<p class=\"chart-flags-said muted\">Flags: each time it was picked. Press one to draw that plan faintly.</p>" : string.Empty);
        chart.Append("<div class=\"chart-wrap\"><div class=\"fig chart-fig\">").Append(marks.CandleChart(ticker, view.Interval, view.Candles, view.Bands, view.Plans, view.Events, flags)).Append("</div><div class=\"chart-box\" hidden></div></div>");

        chart.Append(ChartNotes(view.Notes ?? []));

        foreach (var gap in view.Gaps)
        {
            chart.Append(FormattableString.Invariant($"<p class=\"chart-gap\" data-after=\"{gap.After:yyyy-MM-dd}\" data-before=\"{gap.Before:yyyy-MM-dd}\">No daily row is stored between {gap.After:yyyy-MM-dd} and {gap.Before:yyyy-MM-dd}, so the chart draws no candle there.</p>"));
        }

        chart.Append(view.Before is { } before ? FormattableString.Invariant($"<p class=\"chart-before\">{Escaped(before)}</p>") : string.Empty);

        var planned = view.Stock is null
            ? "Where a rule lists the stock tonight, its buy at the next open, its stop and its target are drawn across the chart with the rule's name."
            : tabbed is null
                ? "A flag stands on each night a strategy or the AI stock picker picked the stock."
                : "The trade or order chosen under Plans and trades is drawn across the chart: the price it buys or bought at, its stop and its take-profit. A flag stands on each night that account picked the stock, and no other account's is drawn.";

        chart.Append(Cards.Key(
            "How to read it.",
            "A candle is a session on the daily chart, a week from Monday to Friday on the weekly one and a calendar month on the monthly one: its body runs from the first session's open to the last session's close, hollow where it closed up and filled where it closed down, and its line from the highest high to the lowest low. The three lines are the 20, 50 and 200 session averages, named above the chart with their values at the candle under the pointer. Beneath, each bar is the volume traded, green where the candle closed above the one before and red where it closed below. R marks a report, D an ex-dividend date and ! a session marked a bad print. " + planned + " The toggle shows the levels the night computed, green for support below the price and orange for resistance above it. The weekly and monthly charts read the history pulled before the stored year at the stored prices.",
            "The chart draws what the store holds and decides nothing. Open the report for what the rules made of the stock."));

        return Cards.Computed("The chart", chart.ToString(), title: FormattableString.Invariant($"{Escaped(ticker)}, {view.Interval}"), stamp: Cards.Night(bars.Count > 0 ? bars[^1].SessionDate : null), id: id, region: "chart-page-chart");
    }

    // From 20.13 the routes a chart page asks for its analysts on, Yahoo's when it opens and TipRanks' on its press, each
    // taking a press with the page's own header and answering the newest stored answer drawn.
    public const string AnalystsRoute = "/analysts/";

    public const string RatingsRoute = "/analyst-ratings/";

    // The analysts' graph of the chart page: Yahoo's targets as a range against the price drawn, its counts by month and
    // each firm's action where Yahoo has answered, and the report's own mean target and rating bars where it has not, with
    // a line saying which. Where no answer of this New York day is stored the section carries its route, so the page's
    // script asks Yahoo and draws the answer once it is stored; the route's own reply is this section drawn again.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    public static string AnalystsSection(MarkRenderer marks, string ticker, ChartGraphs graphs)
    {
        var section = new StringBuilder();
        var asks = graphs.AsksYahoo
            ? FormattableString.Invariant($" data-analysts-route=\"{AnalystsRoute}{Uri.EscapeDataString(ticker)}\" data-ask=\"yes\"")
            : FormattableString.Invariant($" data-analysts-route=\"{AnalystsRoute}{Uri.EscapeDataString(ticker)}\" data-ask=\"no\"");
        var answered = graphs.Yahoo is { } yahoo ? FormattableString.Invariant($" data-answered=\"{yahoo.AskedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\"") : string.Empty;

        section.Append(FormattableString.Invariant($"<section class=\"chart-graph\" data-graph=\"analysts\"{asks}{answered}><h3>The analysts</h3>"));

        if (graphs.Yahoo is { } answer)
        {
            section.Append(MarkRenderer.SetBefore(answer.Answer.Actions.Select(action => (DateTimeOffset?)action.GradedAt).DefaultIfEmpty(answer.AskedAt).Max() is { } newestAction ? DateOnly.FromDateTime(newestAction.UtcDateTime) : null, graphs.NewestReport));
            section.Append("<div class=\"fig\">").Append(marks.TargetRange(ticker, answer, graphs.Price)).Append("</div>").Append(MarkRenderer.NewerTarget(graphs.Analysts, answer));
            section.Append("<div class=\"fig\">").Append(marks.RatingBars(MarkRenderer.YahooMonths(answer))).Append("</div>");
            section.Append("<div class=\"fig\">").Append(marks.FirmActions(ticker, answer)).Append("</div>");
        }
        else
        {
            section.Append(MarkRenderer.SetBefore(graphs.Analysts?.FetchedOn, graphs.NewestReport));
            section.Append("<div class=\"fig\">").Append(marks.TargetMarker(ticker, graphs.Analysts, graphs.Price)).Append("</div><div class=\"fig\">");
            section.Append(graphs.Analysts is { } analysts
                ? marks.RatingBars(analysts)
                : "<p class=\"mark-short\" data-mark=\"rating-bars\">No fetch in the last twelve months filed the analysts' rating counts, so none is drawn.</p>");
            section.Append("</div>");
            section.Append(graphs.AsksYahoo
                ? FormattableString.Invariant($"<p class=\"mark-note analysts-said\" data-yahoo=\"asking\">Yahoo is asked for {Escaped(ticker)}'s targets, counts by month and firm actions as the page opens, and they are drawn here once it answers.</p>")
                : FormattableString.Invariant($"<p class=\"mark-note analysts-said\" data-yahoo=\"none\">Yahoo has answered nothing for {Escaped(ticker)}, so the provider's own figures are drawn.</p>"));
        }

        return section.Append("</section>").ToString();
    }

    // TipRanks' graph of the chart page: the press asking TipRanks for each analyst's newest rating, closed with the day it
    // opens again for 15 days after TipRanks last answered for the stock, the month's calls used and left beside it, and the
    // newest answer stored for the stock beneath; the route's own reply is this section drawn again.
    // see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
    public static string RatingsSection(MarkRenderer marks, string ticker, EquityBrief.Core.Analysts.TipRanksView? tipranks, EquityBrief.Core.Analysts.TipRanksCalls? calls, DateTimeOffset now)
    {
        var route = RatingsRoute + Uri.EscapeDataString(ticker);
        var section = new StringBuilder();
        var opens = tipranks is { } answered && now < EquityBrief.Core.Analysts.AnalystLimits.RatingsOpenAt(answered.AskedAt)
            ? EquityBrief.Core.Analysts.AnalystLimits.RatingsOpenAt(answered.AskedAt)
            : (DateTimeOffset?)null;
        var press = opens is { } open
            ? FormattableString.Invariant($"<button type=\"submit\" class=\"btn-2\" disabled data-opens=\"{open.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\">Get analyst ratings</button> <span class=\"ratings-wait\">TipRanks answered on {tipranks!.AskedAt.UtcDateTime:yyyy-MM-dd}; the press opens again on {open.UtcDateTime:yyyy-MM-dd}.</span> ")
            : "<button type=\"submit\" class=\"btn-2\">Get analyst ratings</button> ";

        section.Append(FormattableString.Invariant($"<section class=\"chart-graph\" data-graph=\"ratings\" data-ratings-route=\"{route}\"{(tipranks is { } held ? FormattableString.Invariant($" data-answered=\"{held.AskedAt.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\"") : string.Empty)}><h3>The analysts by name</h3>"));
        section.Append(FormattableString.Invariant($"<form class=\"ratings-press\" action=\"{route}\" method=\"post\">{press}{MarkRenderer.TipRanksCallsLine(calls, now)}<span class=\"ratings-said\" aria-live=\"polite\"></span></form>"));
        section.Append(marks.TipRanksRatings(ticker, tipranks));

        return section.Append("</section>").ToString();
    }

    // What a figure EquityBrief fetches and holds none of for a stock says.
    public const string NotStored = "not stored";

    public static string NotStoredBecause(string reason) => NotStored + ": " + reason;

    // What each dividend figure says for a company paying none.
    // see: A company filing a dividend rate of nought with no dividend kept in the year is drawn as paying none, and one storing neither as not stored
    public const string PaysNone = "pays none";

    // A figure's text with each date in it held on one line, since a browser breaks a line at a date's hyphens.
    static string Whole(string escaped) =>
        System.Text.RegularExpressions.Regex.Replace(escaped, @"\b\d{4}-\d{2}-\d{2}\b", date => "<span class=\"nw\">" + date.Value + "</span>");

    // Every page's time on the Run page, from 19.11: the slowest routes since the read surface started, each with how
    // many of its times are read, their median and their slowest, kept in memory and read off no store.
    // see: Each request's route and server time is kept in memory for the read surface's life and drawn on the Run page, and no store holds it
    static string RouteTimesRegion(IReadOnlyList<RouteTime>? times, DateTimeOffset? since)
    {
        if (times is null)
        {
            return string.Empty;
        }

        var body = new StringBuilder();
        var started = since is { } at ? " since the app started at " + TimeZoneInfo.ConvertTime(at, NewYork).ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture).ToLowerInvariant() + " ET on " + TimeZoneInfo.ConvertTime(at, NewYork).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

        if (times.Count == 0)
        {
            body.Append(FormattableString.Invariant($"<p class=\"degraded\" data-route-times=\"0\">No request is timed yet{started}.</p>"));
        }
        else
        {
            body.Append(started.Length == 0 ? string.Empty : $"<p class=\"card-summary\" data-route-times-since>Every page asked for{started}.</p>");
            body.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table route-times\" data-route-times=\"{times.Count}\"><thead><tr><th>Page or request</th><th class=\"r\">Requests</th><th class=\"r\">Median</th><th class=\"r\">Slowest</th></tr></thead><tbody>"));

            foreach (var time in times)
            {
                body.Append(FormattableString.Invariant($"<tr data-route=\"{Escaped(time.Route)}\" data-requests=\"{time.Requests}\" data-median=\"{time.Median.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}\" data-slowest=\"{time.Slowest.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}\">"));
                body.Append(FormattableString.Invariant($"<td>{Escaped(RouteName(time.Route))}</td><td class=\"r num\">{time.Requests}</td><td class=\"r num\">{time.Median.ToString("#,##0", System.Globalization.CultureInfo.InvariantCulture)} ms</td><td class=\"r num\">{time.Slowest.ToString("#,##0", System.Globalization.CultureInfo.InvariantCulture)} ms</td></tr>"));
            }

            body.Append("</tbody></table></div>");
        }

        body.Append(Cards.Key(
            "How to read it.",
            FormattableString.Invariant($"Each row is a page or a request the read surface answered{started}, the slowest first: how many of its times are read, the newest {EquityBrief.Web.App.SinglePageApp.RouteTimesKept} at most, and the median and slowest time the server took to answer it, in milliseconds. A stock's chart is named with its interval, since each reads its own rows. The times are kept in memory alone, so a restart starts them again."),
            "A slow route is a finding for a ruling of its own; this region changes no page."));

        return Cards.Computed("Every page's time", body.ToString(), title: "Every page's time", region: "route-times");
    }

    // A route as the Run page names it: the page it draws, or for a request drawing no page the words of its address with what
    // it is asked for, and a chart's interval beside it.
    // see: The Run page names each page and view the sweep found in plain words, and the sweep fails a page drawing an address or a key with its value
    public static string RouteName(string route)
    {
        var space = route.IndexOf(' ', StringComparison.Ordinal);
        var (path, interval) = space < 0 ? (route, null) : (route[..space], route[(space + 1)..]);
        var name = RoutePages.TryGetValue(path, out var page) ? page : RouteWords(path);

        return interval is null ? name : name + ", " + interval;
    }

    static readonly Dictionary<string, string> RoutePages = new(StringComparer.Ordinal)
    {
        ["/"] = "The app itself",
        ["/screens/home/{night?}"] = "Home",
        ["/screens/tonight/{night?}"] = "Plans",
        ["/screens/run/{night?}"] = "Run",
        ["/screens/reached"] = "Reached today",
        [PaperServerPattern] = "Paper trading",
        ["/screens/account"] = "Your account",
        ["/screens/judge/{night?}"] = "The AI stock picker",
        ["/screens/judge-trades"] = "The AI stock picker's trades",
        ["/screens/judge-nights"] = "The AI stock picker's nights",
        [PaperChangedScreen] = "What changed since yesterday, under Paper trading",
        [WorthScreen] = WorthEntry,
        [SharedScreen] = SharedEntry,
        [RunningScreen] = RunningEntry,
        [OlderScreen] = OlderEntry,
        [PickerChangedScreen] = "What changed since yesterday, under the AI stock picker",
        ["/screens/picker-learns"] = "What the AI stock picker learns",
        ["/screens/chart/{ticker}"] = "A stock's chart",
        ["/screens/name/{ticker}"] = "A stock's page",
        ["/screens/name/{ticker}/{date}"] = "A stock's page on an earlier night",
        ["/screens/loop/case"] = "The case",
        ["/screens/loop/review"] = "The review",
        ["/screens/loop"] = "Loop",
        ["/screens/ledger"] = "Ledger",
        ["/screens/universe"] = "Universe",
        ["/screens/researched"] = "Researched",
        ["/screens/queue"] = "Queue",
        ["/screens/watch"] = "Watch list",
        ["/screens/history"] = "History",
        [WinnersScreen] = WinnersEntry,
        ["/screens/marking"] = "Marking",
        [FindRoute] = "Find",
        [LightRoute] = "The light in the bar",
    };

    static string RouteWords(string path)
    {
        var words = string.Join(' ', path.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(part => part != "screens").Select(part =>
            part.StartsWith('{')
                ? "for its " + System.Text.RegularExpressions.Regex.Replace(part.Trim('{', '}').TrimEnd('?').Split(':')[0], "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant()
                : part.Replace('-', ' ').Replace('_', ' ')));

        return words.Length == 0 ? "The app itself" : char.ToUpperInvariant(words[0]) + words[1..];
    }

    // The most times a route keeps, which the Run page's key states and the read surface's record keeps to.
    public const int RouteTimesKept = 1000;
}
