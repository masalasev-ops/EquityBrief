using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Report;

namespace EquityBrief.Web.Marks;

// The ninety days after the night a name's calendar draws, as the core read them: each dated event in order and each
// kind of the market events table that ends inside the days.
public sealed record CalendarView(DateOnly Night, DateOnly Through, IReadOnlyList<CalendarItem> Items, IReadOnlyList<string> PastTheTable)
{
    // The last day of the trade a family picked or holds the stock on, which the next report is placed against; none where
    // no family picked or holds it.
    public DateOnly? HoldThrough { get; init; }

    // Whether that day is the last a trade would have were its order, which still waits for its price, filled on the next trading day.
    public bool HoldIfBought { get; init; }

    // Whether a trade is held that nothing sets a last day for.
    public bool HoldOpen { get; init; }

    // The next report against the hold: whether it falls inside it, none where there is no hold to place it against, with the words
    // the calendar's row says it in and those the plan's block closes on.
    // see: The calendar and the plan's block around the next report list it declared or estimated and place it against the hold
    public (bool Inside, string Row, string Closes)? AgainstTheHold(DateOnly report)
    {
        if (HoldThrough is not { } through)
        {
            return HoldOpen ? (true, ", with no last day set for its trade, so it may be held then", ", with no last day set for its trade, so it may be held through it.") : null;
        }

        return (report <= through, HoldIfBought) switch
        {
            (true, false) => (true, FormattableString.Invariant($", inside the hold, which ends about {through:d MMM yyyy}"), FormattableString.Invariant($", inside the hold, which ends about {through:d MMM yyyy}, so the trade is held through it.")),
            (false, false) => (false, FormattableString.Invariant($", after the hold's last day of about {through:d MMM yyyy}"), FormattableString.Invariant($", after the hold's last day of about {through:d MMM yyyy}, so it falls outside the hold.")),
            (true, true) => (true, FormattableString.Invariant($", inside the hold if its order buys on the next trading day, which would end about {through:d MMM yyyy}"), FormattableString.Invariant($", inside the hold if its order buys on the next trading day, which would end about {through:d MMM yyyy}.")),
            (false, true) => (false, FormattableString.Invariant($", after about {through:d MMM yyyy}, the hold's last day if its order buys on the next trading day"), FormattableString.Invariant($", after about {through:d MMM yyyy}, the hold's last day if its order buys on the next trading day.")),
        };
    }

    // The next report estimated from the company's own report of the same quarter a year before, which a date the calendar
    // carries is read beside where the two differ.
    public (DateOnly From, DateOnly Estimated)? Estimate { get; init; }

    // Whether the page is for an earlier night, whose dated events are the calendar's as it holds them today.
    // see: A page for an earlier night draws the next report and the calendar as the calendar holds them today, and says so
    public bool EarlierNight { get; init; }

    // The estimate's words beside a next report the calendar dates on another day, none where they agree or none is held.
    public string EstimateBeside(CalendarItem next) =>
        next.Declared && Estimate is { } estimate && estimate.Estimated != next.Date
            ? FormattableString.Invariant($"; the company's own report of {estimate.From:d MMM yyyy} a year on estimates about {estimate.Estimated:d MMM yyyy}")
            : string.Empty;

    // The next report the calendar lists, declared or estimated, none where it lists none.
    public CalendarItem? NextReport => Items.FirstOrDefault(item => item.Kind == CalendarItem.Results);
}

// The calendar and the sources, the two regions before where the research stands: the next ninety days' dated events as a
// table and a timeline beside the dated items the research read, and every document the written regions cite with the
// figures two sources state differently and the line naming what is computed.
// see: The calendar draws a name's next ninety days of results, ex-dividend dates and the Fed's and the CPI's dates beside the dated items the research read
// see: A figure the filing and the provider's fetch state differently beyond rounding is listed under the sources with the filing first, and the page draws the filing's
public sealed partial class MarkRenderer
{
    // The lanes the timeline draws, top to bottom, each a kind of event with its name at the lane's start.
    static readonly (string Kind, string Name)[] Lanes =
    [
        (CalendarItem.Results, "Results"),
        (CalendarItem.ExDividend, "Ex-dividend"),
        ("fomc", "FOMC"),
        ("cpi", "CPI"),
    ];

    const double LaneHigh = 30;

    const double LaneLeft = 96;

    // The next ninety days as a timeline: a lane a kind of event, each event a dot on the day it falls on, its words beneath
    // the pointer, the days counted from the night along the axis, and an estimated date drawn hollow.
    public string CalendarTimeline(string ticker, CalendarView view)
    {
        if (view.Items.Count == 0)
        {
            return Formatted($"<p class=\"mark-short\" data-mark=\"calendar-timeline\" data-items=\"0\">No dated event of {Escaped(ticker)}'s or the market's falls in the {PageCalendar.Days} days after {DayOf(view.Night)}, so no timeline is drawn.</p>");
        }

        var high = ChartTop + (Lanes.Length * LaneHigh) + ChartBottom;
        var span = view.Through.DayNumber - view.Night.DayNumber;
        double X(DateOnly day) => LaneLeft + ((day.DayNumber - view.Night.DayNumber) * (ChartWide - LaneLeft - ChartRight) / span);
        var svg = new StringBuilder();

        svg.Append(Formatted($"<svg class=\"calendar-timeline\" viewBox=\"0 0 {Number(ChartWide)} {Number(high)}\" role=\"img\" data-mark=\"calendar-timeline\" data-items=\"{view.Items.Count}\" aria-label=\"The {PageCalendar.Days} days after {DayOf(view.Night)} for {Escaped(ticker)}\">"));

        for (var lane = 0; lane < Lanes.Length; lane++)
        {
            var y = ChartTop + (lane * LaneHigh) + (LaneHigh / 2);

            svg.Append(Formatted($"<text class=\"m-cap\" x=\"{Number(LaneLeft - 8)}\" y=\"{Number(y + 4)}\" text-anchor=\"end\">{Lanes[lane].Name}</text>"));
            svg.Append(Formatted($"<line class=\"m-gridline\" x1=\"{Number(LaneLeft)}\" x2=\"{Number(ChartWide - ChartRight)}\" y1=\"{Number(y)}\" y2=\"{Number(y)}\"/>"));
        }

        foreach (var days in new[] { 0, 30, 60, 90 })
        {
            var x = X(view.Night.AddDays(days));

            // The last day's words end at its rule, since words centred on the plot's right edge run past the figure.
            var anchor = days == PageCalendar.Days ? "end" : "middle";

            svg.Append(Formatted($"<line class=\"m-axisline\" x1=\"{Number(x)}\" x2=\"{Number(x)}\" y1=\"{Number(ChartTop)}\" y2=\"{Number(high - ChartBottom)}\"/>"));
            svg.Append(Formatted($"<text class=\"m-tick\" x=\"{Number(x)}\" y=\"{Number(high - 10)}\" text-anchor=\"{anchor}\">{(days == 0 ? "the night" : "+" + days.ToString(Invariant) + " days")}</text>"));
        }

        foreach (var item in view.Items)
        {
            var lane = Array.FindIndex(Lanes, one => one.Kind == item.Kind);

            // An estimated report after the days drawn is listed in the table alone.
            if (lane < 0 || item.Date > view.Through)
            {
                continue;
            }

            var y = ChartTop + (lane * LaneHigh) + (LaneHigh / 2);

            svg.Append(Formatted($"<circle class=\"ct-dot ct-{Escaped(item.Kind)}{(item.Declared ? string.Empty : " ct-estimated")}\" cx=\"{Number(X(item.Date))}\" cy=\"{Number(y)}\" r=\"6\" data-date=\"{DayOf(item.Date)}\" data-kind=\"{Escaped(item.Kind)}\" data-declared=\"{(item.Declared ? "yes" : "no")}\"><title>{DayOf(item.Date)}: {Escaped(item.Words)}</title></circle>"));
        }

        return svg.Append("</svg>").ToString();
    }

    // The calendar region: the timeline, the table of the next ninety days' events with each one's days after the night, a
    // line for each kind of the market events table that ends inside them, and the dated items the research read.
    public const string CalendarToday = "as the calendar holds it today";

    public string TheCalendar(string ticker, CalendarView view, WrittenCell? items, IReadOnlyList<SourceCell> documents, Func<SourceCell, bool>? relevant = null)
    {
        var region = new StringBuilder();

        region.Append(Formatted($"<section class=\"page-calendar\" data-ticker=\"{Escaped(ticker)}\" data-night=\"{DayOf(view.Night)}\" data-through=\"{DayOf(view.Through)}\" data-events=\"{view.Items.Count}\">"));
        region.Append(view.EarlierNight ? Formatted($"<p class=\"calendar-today\" data-night=\"{DayOf(view.Night)}\">The dates here are {CalendarToday}, which keeps no record of what it held on {DayOf(view.Night)}.</p>") : string.Empty);
        region.Append("<div class=\"fig\">").Append(CalendarTimeline(ticker, view)).Append("</div>");

        if (view.Items.Count > 0)
        {
            region.Append("<div class=\"tbl-wrap\"><table class=\"calendar-dates\"><tr><th>Date</th><th>Event</th><th>Days after the night</th></tr>");

            foreach (var item in view.Items)
            {
                var words = item.Amount is { } each ? item.Words + ", " + Figures.Price(each) + " a share" : item.Words;

                // The next report is placed against the hold of a trade a family picked or holds the stock on, and a date the
                // calendar carries is read beside the company's own estimate where the two differ.
                words += item.Kind == CalendarItem.Results ? view.EstimateBeside(item) + view.AgainstTheHold(item.Date)?.Row : string.Empty;
                words += item.Date > view.Through ? FormattableString.Invariant($", after the {PageCalendar.Days} days the timeline draws") : string.Empty;

                region.Append(Formatted($"<tr data-date=\"{DayOf(item.Date)}\" data-kind=\"{Escaped(item.Kind)}\" data-declared=\"{(item.Declared ? "yes" : "no")}\"{InsideTheHold(item, view)}><td>{DayOf(item.Date)}{(item.Declared || item.Kind != CalendarItem.Results ? string.Empty : " <small class=\"estimated\">estimated</small>")}</td><td>{Escaped(words)}</td><td class=\"num\">{(item.Date.DayNumber - view.Night.DayNumber).ToString(Invariant)}</td></tr>"));
            }

            region.Append("</table></div>");
        }

        foreach (var past in view.PastTheTable)
        {
            region.Append(Formatted($"<p class=\"calendar-past\" data-past=\"{Escaped(past)}\">The table of each {Escaped(past)} ends inside these days, so a later one is not ruled out.</p>"));
        }

        if (items is not null)
        {
            region.Append(WrittenSection(ticker, items, documents, relevant: relevant));
        }

        return region.Append("</section>").ToString();
    }

    // Whether the next report falls inside the hold, on its row, none for any other event or where no family holds the stock.
    static string InsideTheHold(CalendarItem item, CalendarView view) =>
        item.Kind == CalendarItem.Results && view.AgainstTheHold(item.Date) is { } against
            ? Formatted($" data-inside-hold=\"{(against.Inside ? "yes" : "no")}\" data-hold-through=\"{(view.HoldThrough is { } through ? DayOf(through) : "none")}\"")
            : string.Empty;

    // The next report as the plan's block around it opens on: its day, declared or estimated and from which report, and
    // where a family picked or holds the stock whether it falls inside the hold; nothing where the calendar lists none.
    // see: The calendar and the plan's block around the next report list it declared or estimated and place it against the hold
    public static string NextReportAroundThePlan(CalendarView? view)
    {
        if (view?.NextReport is not { } next)
        {
            return string.Empty;
        }

        var said = next.Declared
            ? FormattableString.Invariant($"The next report is on {next.Date:d MMM yyyy}, {(view.EarlierNight ? CalendarToday : "as the calendar dates it")}{view.EstimateBeside(next)}")
            : FormattableString.Invariant($"The next report is not announced: it is estimated about {next.Date:d MMM yyyy}, {next.Words.Replace("Results, estimated ", string.Empty, StringComparison.Ordinal)}");

        return Formatted($"<p class=\"next-report-around\" data-date=\"{DayOf(next.Date)}\" data-declared=\"{(next.Declared ? "yes" : "no")}\"{InsideTheHold(next, view)}>{Escaped(said + (view.AgainstTheHold(next.Date)?.Closes ?? "."))}</p>");
    }

    // The sources region: every document the written regions cite with its date and link, those naming neither the company
    // nor its industry folded apart beneath and the list saying where fewer than two remain; the latest quarter's lines the
    // filing and the provider's fetch state differently beyond rounding, the filing first; and the one line naming what is
    // computed rather than sourced.
    // see: Every written section's sources and the page's are held to documents naming the company or its industry in their whole text
    public string Sources(string ticker, IReadOnlyList<SourceCell> documents, IReadOnlyList<FigureConflict> conflicts, bool filedFactsHeld, Func<SourceCell, bool>? relevant = null)
    {
        var region = new StringBuilder();
        var kept = documents.Where(document => relevant?.Invoke(document) ?? true).ToArray();
        var leftOut = documents.Except(kept).ToArray();

        region.Append(Formatted($"<section class=\"sources-region\" data-ticker=\"{Escaped(ticker)}\" data-documents=\"{kept.Length}\" data-left-out=\"{leftOut.Length}\" data-relevance=\"{(relevant is null ? "untested" : "tested")}\" data-conflicts=\"{conflicts.Count}\">"));
        region.Append("<div class=\"sub\">Every document the written regions cite</div>");

        if (documents.Count == 0)
        {
            region.Append("<p class=\"degraded\" data-documents=\"none\">no written section cites a document</p>");
        }
        else
        {
            if (kept.Length < EquityBrief.Core.Report.IndustryCheck.FewestSources)
            {
                region.Append(Formatted($"<p class=\"degraded\" data-documents=\"few\">Not enough relevant sources: {kept.Length} of the {documents.Count} documents the written regions cite name the company or its industry.</p>"));
            }

            if (kept.Length > 0)
            {
                region.Append("<ol class=\"sources\">");

                foreach (var document in kept)
                {
                    region.Append(Formatted($"<li data-document=\"{Escaped(document.Id)}\" data-published-on=\"{Published(document)}\" data-url=\"{Sent(document.Url)}\">"));
                    region.Append(Link(document)).Append("</li>");
                }

                region.Append("</ol>");
            }

            if (leftOut.Length > 0)
            {
                region.Append(Formatted($"<details class=\"sources-left-out\" data-left-out=\"{leftOut.Length}\"><summary>{leftOut.Length} {(leftOut.Length == 1 ? "document names" : "documents name")} neither the company nor its industry, left out of the list</summary><ol class=\"sources\">"));

                foreach (var document in leftOut)
                {
                    region.Append(Formatted($"<li data-document=\"{Escaped(document.Id)}\" data-published-on=\"{Published(document)}\" data-url=\"{Sent(document.Url)}\" data-relevant=\"no\">"));
                    region.Append(Link(document)).Append("</li>");
                }

                region.Append("</ol></details>");
            }
        }

        region.Append("<div class=\"sub\">The provider's figures checked and not used</div>");

        if (conflicts.Count > 0)
        {
            region.Append("<div class=\"tbl-wrap\"><table class=\"figures-checked\"><tr><th>Line</th><th>Quarter to</th><th>The filing states</th><th>The provider's fetch states</th><th>The page draws</th></tr>");

            foreach (var conflict in conflicts)
            {
                region.Append(Formatted($"<tr data-line=\"{Escaped(conflict.Line)}\" data-concept=\"{Escaped(conflict.Concept)}\" data-filed=\"{conflict.Filed.ToString(Invariant)}\" data-fetched=\"{conflict.Fetched.ToString(Invariant)}\"><td>{Escaped(conflict.Line)}</td><td>{DayOf(conflict.PeriodEnd)}</td>"));
                region.Append(Formatted($"<td class=\"num\">{Figures.Money(conflict.Filed)}, first filed {DayOf(conflict.FiledOn)}</td><td class=\"num\">{Figures.Money(conflict.Fetched)}</td><td>the filing's</td></tr>"));
            }

            region.Append("</table></div>");
        }
        else
        {
            region.Append(filedFactsHeld
                ? "<p class=\"degraded\" data-conflicts=\"none\">The latest quarter's lines the filing states agree with the provider's fetch within rounding.</p>"
                : "<p class=\"degraded\" data-conflicts=\"unread\">No filing's facts are stored for the latest quarter, so its lines are checked against no second source.</p>");
        }

        region.Append("<p class=\"computed-line\">Computed by code from stored figures and sourced from no document: the levels and every distance in typical days, the plan and its shares, the typical moves, the margins and the growth, the payouts, the multiples, the long view, the tiles and the calendar's estimated dates.</p>");

        return region.Append("</section>").ToString();
    }
}
