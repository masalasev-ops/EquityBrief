using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A night's site sweep that was not clean is said at the top of Home and the Run page until a later night's sweep is clean,
// each group of its findings by heading and count, and the way to the Run page's full list; and the Run page lists the last
// 20 nights' sweeps and the newest's findings a group a kind.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The Run page draws the sweep's findings grouped by kind with whether a change has merged since, and its banner only each group's heading and counts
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

        var html = new StringBuilder(Formatted($"<section class=\"proof-banner\" role=\"alert\" data-sweep-banner data-night=\"{DayOf(newest.Night)}\" data-outcome=\"{Escaped(newest.Outcome)}\" data-found=\"{newest.Raised.Count}\">"));

        html.Append(Formatted($"<p><b>{Escaped(newest.Opening)}</b> {Escaped(newest.Lead)}</p>"));

        if (newest.Grouped().Where(group => group.Kind != SiteSweepResult.Drawn).ToArray() is { Length: > 0 } groups)
        {
            html.Append("<ul>");

            foreach (var group in groups)
            {
                html.Append(Formatted($"<li data-kind=\"{Escaped(group.Kind)}\">{Escaped(group.Heading)}: {Escaped(group.Counted())}</li>"));
            }

            html.Append("</ul>");
        }

        return html.Append(Formatted($"<p><a href=\"{Escaped(runRoute)}\">See the Run page for the full list.</a></p></section>")).ToString();
    }

    // The Run page's card: the last 20 nights' sweeps, newest first, and the newest's every finding where it was not clean,
    // grouped by kind, each group closed until opened, with whether a change has merged since the build the sweep drew.
    public static string SweepCard(IReadOnlyList<SiteSweepResult> sweeps, string? mergedSince = null)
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
            html.Append(Formatted($"<tr data-sweep-night=\"{DayOf(sweep.Night)}\" data-outcome=\"{Escaped(sweep.Outcome)}\"><td class=\"num\">{sweep.Night.ToString("d MMM yyyy", Invariant)}</td><td>{Escaped(sweep.Result)}</td><td class=\"r num\">{sweep.Screens.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Assertions.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Raised.Count.ToString("N0", Invariant)}</td></tr>"));
        }

        html.Append("</tbody></table></div>");

        // The newest sweep's findings where it was not clean, and how long Run and each Home took to draw after the night whether
        // it was or not.
        if (sweeps[0] is { Findings.Count: > 0 } newest && (newest.Warns || newest.Findings.Any(finding => finding.Kind == SiteSweepResult.Drawn)))
        {
            html.Append(newest.Warns ? Formatted($"<h3 class=\"proof-list-h\">Everything the sweep of {newest.Night.ToString("d MMM", Invariant)} found</h3>") : string.Empty);

            if (newest.Warns && mergedSince is { Length: > 0 })
            {
                html.Append(Formatted($"<p class=\"sweep-since\" data-merged-since>{Escaped(mergedSince)}</p>"));
            }

            html.Append(Formatted($"<div class=\"sweep-groups\" data-findings=\"{newest.Raised.Count}\">"));

            foreach (var group in newest.Grouped())
            {
                html.Append(Formatted($"<details class=\"sweep-group\" data-kind=\"{Escaped(group.Kind)}\" data-found=\"{group.Findings.Count}\"><summary><b>{Escaped(group.Heading)}</b> <span class=\"muted\">{Escaped(group.Counted())}</span></summary>"));
                html.Append(Formatted($"<p>{Escaped(group.Means)}</p><ol class=\"proof-list\">"));

                foreach (var finding in group.Findings)
                {
                    var open = SiteSweepResult.AddressOf(finding.Page) is { } address ? Formatted($" <a href=\"{Escaped(address)}\">Open the page</a>") : string.Empty;

                    html.Append(Formatted($"<li data-kind=\"{Escaped(finding.Kind)}\" data-index=\"{Escaped(finding.Index)}\">{Escaped(SiteSweepResult.Line(finding))}{open}</li>"));
                }

                html.Append("</ol></details>");
            }

            html.Append("</div>");
        }

        return html.Append("</div></section>").ToString();
    }
}
