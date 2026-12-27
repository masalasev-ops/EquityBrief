using System.Text;
using EquityBrief.Core.Families;

namespace EquityBrief.Web.Marks;

// A rule's years as bars and the years behind its record on one line, on its page of Paper trading: the monthly test's years and
// the years of its record each a bar from a middle line, right and green where the rule beat the easy alternative and left and red
// where it did not, with the figure and its sign beside it, and each span of years a test read drawn where it falls.
// see: A rule's years are bars with their sign and colour, and the years each test behind it read stand on one line
public sealed partial class MarkRenderer
{
    // One year of a rule's record: the year, whether it is whole, how many trades or months it holds, how far the rule stood above
    // or below the easy alternative, none where it read none, that figure as drawn, and the marks and words its row carries.
    sealed record YearBar(int Year, bool Complete, string Counted, double? Edge, string Figure, string Marks = "", string Note = "");

    const int YearBarHalf = 100;

    // The years as one table: the year, what it holds, its bar and its figure, every bar drawn to the list's widest.
    static string YearBars(string marks, string counted, string measured, IReadOnlyCollection<YearBar> years)
    {
        var widest = years.Select(year => Math.Abs(year.Edge ?? 0)).DefaultIfEmpty(0).Max();
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl year-bars\"{RepeatedRows.Records(RepeatedRows.Years)}{marks}><thead><tr><th>Year</th><th class=\"r\">{Escaped(counted)}</th><th aria-hidden=\"true\"></th>{measured}</tr></thead><tbody>"));

        foreach (var year in years)
        {
            html.Append(FormattableString.Invariant($"<tr data-year=\"{year.Year}\"{year.Marks}><td>{year.Year}{(year.Complete ? string.Empty : ", so far")}{year.Note}</td><td class=\"r num\">{year.Counted}</td><td class=\"yb-cell\" aria-hidden=\"true\">{Bar(year.Edge, widest)}</td><td class=\"r num\">{year.Figure}</td></tr>"));
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // A year's bar from the middle line, its length its figure's share of the widest, and none where its figure rounds to nought.
    static string Bar(double? edge, double widest)
    {
        var svg = new StringBuilder(FormattableString.Invariant($"<svg class=\"yb\" viewBox=\"0 0 {2 * YearBarHalf} 12\" preserveAspectRatio=\"none\">"));

        if (edge is { } figure && widest > 0 && Unsigned(figure, 2) != 0)
        {
            var length = Math.Max(1.5, YearBarHalf * Math.Abs(figure) / widest);

            svg.Append(FormattableString.Invariant($"<rect class=\"{(figure > 0 ? "yb-up" : "yb-down")}\" x=\"{Number(figure > 0 ? YearBarHalf : YearBarHalf - length)}\" y=\"1\" width=\"{Number(length)}\" height=\"10\"></rect>"));
        }

        return svg.Append(FormattableString.Invariant($"<line class=\"yb-mid\" x1=\"{YearBarHalf}\" y1=\"0\" x2=\"{YearBarHalf}\" y2=\"12\"></line></svg>")).ToString();
    }

    // One span of years a test behind a rule read.
    sealed record YearSpan(string Name, int From, int Through, string Words);

    // The spans a rule's page draws, each from the same years its sentence states.
    static IReadOnlyList<YearSpan> SpansOf(string family, IReadOnlyList<int> testYears, PaperLongVerdict? longRecord, int now)
    {
        var standing = Core.History.LongLedger.StandingFrom.Year;
        var (longFrom, longThrough) = (Core.History.LongLedger.From.Year, Core.History.LongLedger.Through.Year);
        var spans = new List<YearSpan> { new("Settings chosen", standing, testYears.Count > 0 ? testYears.Max() : now, testYears.Count > 0 ? string.Empty : "from") };

        spans.Add(family == HeavyweightRule.Name ? new("Stop and take-profit chosen", HeavyweightsExitFrom, HeavyweightsExitThrough, string.Empty)
            : family is QualityRule.Name or ImprovingRule.Name ? new("Stop and take-profit chosen", longFrom, standing - 1, "before")
            : new("Take-profit chosen", longFrom, longThrough, string.Empty));

        if (testYears.Count > 0)
        {
            spans.Add(new("Monthly test", testYears.Min(), testYears.Max(), string.Empty));
        }

        if (longRecord is { Why: null, NeverSeenUnits: > 0 } walked)
        {
            spans.Add(new("Long history", walked.FirstTestYear, Math.Max(now, walked.FirstTestYear), "from"));
        }

        return spans;
    }

    // The years each test behind the rule read, a line a test, drawn to one scale of years, the sentence that states them its name.
    static string ChosenTimeline(string family, IReadOnlyList<int> testYears, PaperLongVerdict? longRecord, int now)
    {
        var spans = SpansOf(family, testYears, longRecord, now);
        var said = ChosenOn(family, testYears, longRecord);
        var (first, last) = (spans.Min(span => span.From), spans.Max(span => span.Through));
        var across = last - first + 1;
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"yt\" data-chosen-on data-spans=\"{spans.Count}\" data-from=\"{first}\" data-through=\"{last}\" role=\"img\" aria-label=\"{Escaped(said)}\">"));

        foreach (var span in spans)
        {
            var left = 100.0 * (span.From - first) / across;
            var wide = 100.0 * (span.Through - span.From + 1) / across;
            var years = span.Words switch
            {
                "from" => "from " + span.From.ToString(Invariant),
                "before" => "before " + (span.Through + 1).ToString(Invariant),
                _ => FormattableString.Invariant($"{span.From} to {span.Through}"),
            };

            html.Append(FormattableString.Invariant($"<div class=\"yt-row\" data-span=\"{Escaped(span.Name)}\" data-span-from=\"{span.From}\" data-span-through=\"{span.Through}\"><span class=\"yt-name\">{Escaped(span.Name)}</span><span class=\"yt-track\"><i style=\"left:{Number(left)}%;width:{Number(wide)}%\"></i></span><span class=\"yt-years\">{Escaped(years)}</span></div>"));
        }

        html.Append("</div>");

        return testYears.Count > 0 || OldResults.Waits() ? html.ToString() : html.Append("<p class=\"sh-line\" data-not-judged>No monthly test has judged it yet.</p>").ToString();
    }
}
