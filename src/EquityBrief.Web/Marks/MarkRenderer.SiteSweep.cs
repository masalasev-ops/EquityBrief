using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A site sweep that was not clean is said at the top of Home and the Run page while its findings stand, each group of its
// findings by heading and count, and the way to the Run page's full list; and the Run page lists the last 20 sweeps of the main
// pages and of every page, each under its own row, with the findings that stand a group a kind.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The Run page draws the sweep's findings grouped by kind with whether a change has merged since, and its banner only each group's heading and counts
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
public sealed partial class MarkRenderer
{
    public const string SweepCardId = "site-sweep";

    public const string MainSweepCardId = "site-sweep-main";

    public const string MainSweepHeading = "Main pages, checked after last night";

    // A row's heading: the main pages', or every page's naming the day its sweep ran, Sunday where none has.
    public static string SweepHeading(SiteSweepResult? newest, string reach) =>
        reach == SiteSweepResult.MainPages ? MainSweepHeading : "Every page, checked on " + (newest?.RanOn.DayOfWeek ?? DayOfWeek.Sunday).ToString();

    // The banner, one for each sweep whose findings stand, each leading to its own row of the Run page, and nothing where none does.
    public static string SweepBanner(IReadOnlyList<SiteSweepResult> sweeps, Func<string, string> rowOf) =>
        string.Concat(SiteSweepResult.Standing(sweeps).Select(sweep => SweepBannerOf(sweep, rowOf(sweep.Reach))));

    static string SweepBannerOf(SiteSweepResult newest, string runRoute)
    {
        var html = new StringBuilder(Formatted($"<section class=\"proof-banner\" role=\"alert\" data-sweep-banner data-reach=\"{Escaped(newest.Reach)}\" data-night=\"{DayOf(newest.Night)}\" data-outcome=\"{Escaped(newest.Outcome)}\" data-found=\"{newest.Raised.Count}\">"));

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

    const string SweepRules = " and holds every count to the rows under it, every order's state to the accounts, every link to an answer and every page to 3 seconds.";

    // One reach's card on the Run page: its last 20 sweeps, newest first by when each ran, what the newest did not check, and
    // every finding of each whose findings stand, grouped by kind, each group closed until opened, with whether a change has
    // merged since the build the sweep drew.
    public static string SweepCard(IReadOnlyList<SiteSweepResult> sweeps, string reach = SiteSweepResult.EveryPage, IReadOnlyDictionary<SiteSweepResult, string>? mergedSince = null)
    {
        var main = reach == SiteSweepResult.MainPages;
        var id = main ? MainSweepCardId : SweepCardId;
        var html = new StringBuilder(Formatted($"<section class=\"card proof-card\" id=\"{id}\" data-card=\"{id}\" data-nights=\"{sweeps.Count}\"><div class=\"card-h\"><div><h2>{Escaped(SweepHeading(sweeps.FirstOrDefault(), reach))}</h2></div></div><div class=\"card-b\">"));

        html.Append("<p class=\"card-summary\">").Append(main
            ? "After each night and the AI stock picker a sweep draws the main pages: each index's screens as first opened, the screens all three share and each running rule's own page," + SweepRules + " It opens no tab, filter, earlier night, plan or chart; the sweep of every page does."
            : "On Sunday evening, and when it is run by hand, a sweep draws every page on every index, each tab, filter, account, version, plan and chart, over the newest night and the twenty before it," + SweepRules).Append("</p>");

        if (sweeps.Count == 0)
        {
            return html.Append(main ? "<p class=\"degraded\" data-sweeps=\"none\">No sweep of the main pages is stored yet.</p></div></section>" : "<p class=\"degraded\" data-sweeps=\"none\">No sweep of every page is stored yet.</p></div></section>").ToString();
        }

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"proof-nights\"><caption>The last {Counted(sweeps.Count, "sweep", "sweeps")}</caption><thead><tr><th>Night</th><th>Ran on</th><th>Result</th><th class=\"r\">Pages</th><th class=\"r\">Checks</th><th class=\"r\">Found</th></tr></thead><tbody>"));

        foreach (var sweep in sweeps)
        {
            html.Append(Formatted($"<tr data-sweep-night=\"{DayOf(sweep.Night)}\" data-outcome=\"{Escaped(sweep.Outcome)}\"><td class=\"num\">{sweep.Night.ToString("d MMM yyyy", Invariant)}</td><td class=\"num\">{sweep.RanOn.ToString("d MMM yyyy", Invariant)}</td><td>{Escaped(sweep.Result)}</td><td class=\"r num\">{sweep.Screens.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Assertions.ToString("N0", Invariant)}</td><td class=\"r num\">{sweep.Raised.Count.ToString("N0", Invariant)}</td></tr>"));
        }

        html.Append("</tbody></table></div>");

        if (sweeps[0].NotCheckedTonight is { } left)
        {
            html.Append(Formatted($"<p class=\"sweep-since\" data-not-checked>{Escaped(left)}</p>"));
        }

        // The findings of each sweep that stand, and how long the newest's pages took to draw after the night whether it was
        // clean or not.
        var standing = SiteSweepResult.StandingOf(sweeps, reach);
        IReadOnlyList<SiteSweepResult> listed = sweeps[0].Warns ? standing : [sweeps[0], .. standing];

        foreach (var newest in listed.Where(sweep => sweep.Grouped().Count > 0))
        {
            html.Append(newest.Warns ? Formatted($"<h3 class=\"proof-list-h\">Everything the sweep of {(main ? newest.Night.ToString("d MMM", Invariant) : newest.Ran)} found</h3>") : string.Empty);

            if (newest.Warns && mergedSince?.GetValueOrDefault(newest) is { Length: > 0 } since)
            {
                html.Append(Formatted($"<p class=\"sweep-since\" data-merged-since>{Escaped(since)}</p>"));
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
