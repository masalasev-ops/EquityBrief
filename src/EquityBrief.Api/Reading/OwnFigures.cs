using System.Globalization;
using System.Net;
using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Microsoft.AspNetCore.WebUtilities;

namespace EquityBrief.Api.Reading;

// The one line a page draws where its own figures may be wrong, on that page alone: the newest picks proof says the page draws an
// order or trade otherwise than the night's records hold it, a sweep whose findings stand found a count, a state, a sum or a sign
// wrong on it, or the newest night's order changes were not stored and it draws an order's state. The line leads to the Run page's
// row, which says what was found. The Run page and the read-only copy draw none.
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public sealed record OwnFigures(PicksProofResult? Proof, IReadOnlyList<SiteSweepResult> Sweeps, OrderChangesFailure? Orders)
{
    const string Screens = "/screens/";

    // What stands in doubt over the pages, none for an address that is no page of figures or where nothing does.
    public static async Task<OwnFigures?> OfAsync(ReadApi read, string path)
    {
        if (!path.StartsWith(Screens, StringComparison.Ordinal) || path is SinglePageApp.FindRoute or SinglePageApp.LightRoute || path.StartsWith(Screens + "run", StringComparison.Ordinal))
        {
            return null;
        }

        var proof = (await read.PicksProofsAsync(1)).FirstOrDefault(one => one.Warns && one.Lines.Count > 0);
        SiteSweepResult[] sweeps = [.. SiteSweepResult.Standing(await read.SiteSweepsAsync()).Where(sweep => sweep.Findings.Any(OfFigures))];
        var orders = await read.OrderChangesFailedAsync();

        return proof is null && sweeps.Length == 0 && orders is null ? null : new OwnFigures(proof, sweeps, orders);
    }

    // A finding that says a figure or a state on its page is wrong, and not that the page was slow, stale or badly worded.
    static bool OfFigures(SiteSweepFinding finding) =>
        finding.Kind is SiteSweepResult.Counts or SiteSweepResult.States or SiteSweepResult.Money or SiteSweepResult.Signs;

    // The line for a page, nothing where none of what stands in doubt is its own.
    public string Line(string path, string? query, string html)
    {
        var said = new List<(string Kind, string Words, string Link, string Row)>();

        // A page of an earlier night draws what that night recorded, which the newest night's failure left as it was.
        if (Orders is { } changes && !OfAnEarlierNight(path) && SiteSweep.DrawsAState(html))
        {
            said.Add(("orders", $"An order here may show an earlier state: the order changes of the night of {Day(changes.Night)} were not stored.", "See why on Run", MorningNotices.OrderChangesFailed));
        }

        var index = Universes.Of(QueryHelpers.ParseQuery(query).GetValueOrDefault(Universes.Query).FirstOrDefault()).Code;

        if (Proof is { } proof && proof.Lines.Any(line => line.Index == index && PicksProof.Blames(line, path.TrimEnd('/'))))
        {
            said.Add(("proof", $"An order or trade here may be shown wrong: the check after the night of {Day(proof.Night)} found one drawn otherwise than the night's records hold it.", "See which on Run", StatusScreen.ProofKey));
        }

        if (Sweeps.FirstOrDefault(sweep => sweep.Findings.Any(finding => OfFigures(finding) && Draws(finding, path, query))) is { } sweep)
        {
            said.Add(("sweep", $"A figure here may be wrong: the check of the pages on {sweep.Ran} found one that does not hold.", "See which on Run", StatusScreen.SweepKeyOf(sweep.Reach)));
        }

        return said.Count == 0
            ? string.Empty
            : $"<p class=\"own-figures\" role=\"note\" data-own-figures=\"{string.Join(' ', said.Select(one => one.Kind))}\">"
                + string.Join(' ', said.Select(one => $"{WebUtility.HtmlEncode(one.Words)} <a href=\"{WebUtility.HtmlEncode(MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, one.Row))}\">{one.Link}</a>."))
                + "</p>";
    }

    // The page with its line at its top, and as it was drawn where it has none.
    public byte[] Marked(string path, string? query, byte[] page) =>
        Line(path, query, Encoding.UTF8.GetString(page)) is { Length: > 0 } line ? [.. Encoding.UTF8.GetBytes(line), .. page] : page;

    // Whether a finding's page is the one asked for: the same screen under the same keys, whichever order each lists them in.
    static bool Draws(SiteSweepFinding finding, string path, string? query)
    {
        if (SiteSweepResult.AddressOf(finding.Page) is not { } address || SinglePageApp.ServerRouteOf(address) is not { } route)
        {
            return false;
        }

        var parts = route.Split('?', 2);

        return Asked(parts[0], parts.Length > 1 ? parts[1] : null) == Asked(path, query);
    }

    static string Asked(string path, string? query)
    {
        var parts = MainScreens.KeyOf(path, query).Split('?', 2);

        return parts.Length == 1 ? parts[0] : parts[0] + "?" + string.Join('&', parts[1].Split('&').Order(StringComparer.Ordinal));
    }

    bool OfAnEarlierNight(string path) =>
        DateOnly.TryParseExact(path[(path.LastIndexOf('/') + 1)..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var named) && named < Orders?.Night;

    static string Day(DateOnly night) => night.ToString("d MMM", CultureInfo.InvariantCulture);
}
