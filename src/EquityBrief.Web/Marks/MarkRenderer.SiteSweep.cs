using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A night's site sweep that was not clean is said at the top of Home and the Run page until a later night's sweep is clean,
// its first three findings in plain words naming the page, the index, the filter and what disagreed, and the way to the Run
// page's full list; and the Run page lists the last 20 nights' sweeps.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed partial class MarkRenderer
{
    public const string SweepCardId = "site-sweep";

    public const string SweepHeading = "Every page swept";

    // The banner, drawn while the newest night's sweep is not clean, and nothing once a later night's sweep is.
    public static string SweepBanner(IReadOnlyList<SiteSweepResult> sweeps, string runRoute)
    {
        if (sweeps.Count == 0 || sweeps[0] is not { Warns: true } newest)
        {
            return string.Empty;
        }

        var html = new StringBuilder(Formatted($"<section class=\"proof-banner\" role=\"alert\" data-sweep-banner data-night=\"{DayOf(newest.Night)}\" data-outcome=\"{Escaped(newest.Outcome)}\" data-found=\"{newest.Findings.Count}\">"));

        html.Append(Formatted($"<p><b>{Escaped(SiteSweepResult.Opening)}</b> {Escaped(newest.Lead)}</p>"));

        if (newest.Shown.Count > 0)
        {
            html.Append("<ul>");

            foreach (var line in newest.Shown)
            {
                html.Append(Formatted($"<li>{Escaped(line)}</li>"));
            }

            html.Append("</ul>");
        }

        return html.Append(Formatted($"<p><a href=\"{Escaped(runRoute)}\">See the Run page for the full list.</a></p></section>")).ToString();
    }

    // The Run page's card: the last 20 nights' sweeps, newest first, and the newest's every finding where it was not clean.
    public static string SweepCard(IReadOnlyList<SiteSweepResult> sweeps)
    {
        var html = new StringBuilder(Formatted($"<section class=\"card proof-card\" id=\"{SweepCardId}\" data-card=\"{SweepCardId}\" data-nights=\"{sweeps.Count}\"><div class=\"card-h\"><div><h2>{SweepHeading}</h2></div></div><div class=\"card-b\">"));

        html.Append("<p class=\"card-summary\">After each night and the AI stock picker a sweep draws every screen on every index, each tab, filter, account, version and page, and holds every count to the rows under it, every order's state to the accounts, every link to an answer and every page to 3 seconds.</p>");

        if (sweeps.Count == 0)
        {
            return html.Append("<p class=\"degraded\" data-sweeps=\"none\">No night's sweep is stored yet.</p></div></section>").ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"proof-nights\"><caption>The last {Counted(sweeps.Count, "night", "nights")}</caption><thead><tr><th>Night</th><th>Result</th><th class=\"r\">Pages</th><th class=\"r\">Checks</th><th class=\"r\">Found</th></tr></thead><tbody>"));

        foreach (var sweep in sweeps)
        {
            var said = sweep.Outcome switch
            {
                SiteSweepResult.Clean => "Every page held",
                SiteSweepResult.NotRun => "The sweep did not run",
                _ => "Pages drew something wrong",
            };

            html.Append(Formatted($"<tr data-sweep-night=\"{DayOf(sweep.Night)}\" data-outcome=\"{Escaped(sweep.Outcome)}\"><td class=\"num\">{sweep.Night.ToString("d MMM yyyy", Invariant)}</td><td>{Escaped(said)}</td><td class=\"r num\">{sweep.Screens.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Assertions.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Findings.Count.ToString("N0", Invariant)}</td></tr>"));
        }

        html.Append("</tbody></table></div>");

        if (sweeps[0] is { Warns: true, Findings.Count: > 0 } newest)
        {
            html.Append(Formatted($"<h3 class=\"proof-list-h\">Everything the sweep of {newest.Night.ToString("d MMM", Invariant)} found</h3><ol class=\"proof-list\" data-findings=\"{newest.Findings.Count}\">"));

            foreach (var finding in newest.Findings)
            {
                html.Append(Formatted($"<li data-kind=\"{Escaped(finding.Kind)}\" data-index=\"{Escaped(finding.Index)}\">{Escaped(SiteSweepResult.Line(finding))}</li>"));
            }

            html.Append("</ol>");
        }

        return html.Append("</div></section>").ToString();
    }
}
