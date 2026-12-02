using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquityBrief.Core.Paper;

// One thing the site sweep found on one page, in plain words: the page as its address names it, the index, the filter or
// tab it was drawn under, the kind of assertion that failed and what disagreed.
public sealed record SiteSweepFinding(string Page, string Index, string Filter, string Kind, string Words);

// A night's site sweep as the read surface worked it and the worker keeps it: the night it read, when it was worked, whether it
// was clean, found something or did not run, the screens it drew and the assertions it made, and each finding. The banner Home
// and the Run page draw while the newest night's sweep is not clean, and the phone message, are worded here alone.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed record SiteSweepResult(DateOnly Night, DateTimeOffset WorkedAt, string Outcome, int Screens, int Assertions, IReadOnlyList<SiteSweepFinding> Findings)
{
    public const string Clean = "clean";

    public const string Found = "found";

    public const string NotRun = "not run";

    public static IReadOnlyList<string> Outcomes { get; } = [Clean, Found, NotRun];

    // The kinds of assertion, each named on its finding.
    public const string Counts = "count";

    public const string States = "state";

    public const string Tokens = "token";

    public const string Links = "link";

    public const string Slow = "time";

    public static IReadOnlyList<string> Kinds { get; } = [Counts, States, Tokens, Links, Slow];

    // The file under the data root the read surface keeps the worked sweep in, which the worker's step stores.
    public const string KeptFile = "site-sweep.json";

    // The nights the Run page lists, newest first.
    public const int RunNights = 20;

    // The findings the banner names before it points to the Run page.
    public const int BannerLines = 3;

    public const string Opening = "Some pages drew something wrong after last night's run.";

    public const string PhoneTitle = "The site sweep";

    public bool Warns => Outcome != Clean;

    // The sentence after the opening: how many findings on how many pages, or that the sweep did not run.
    public string Lead => Outcome == NotRun
        ? "Last night's sweep of the pages did not run, so nothing says whether every page drew its counts, states and links right."
        : string.Create(CultureInfo.InvariantCulture, $"The sweep found {Findings.Count:N0} {(Findings.Count == 1 ? "thing" : "things")} wrong on {Pages:N0} {(Pages == 1 ? "page" : "pages")} of the {Screens:N0} it drew:");

    // The pages named, each counted once.
    public int Pages => Findings.Select(finding => finding.Page).Distinct(StringComparer.Ordinal).Count();

    // The lines the banner draws, each finding as one line naming the page, the index, the filter and what disagreed.
    public IReadOnlyList<string> Shown => [.. Findings.Select(Line).Distinct(StringComparer.Ordinal).Take(BannerLines)];

    public static string Line(SiteSweepFinding finding) =>
        finding.Page
        + (finding.Index.Length > 0 ? ", " + finding.Index : string.Empty)
        + (finding.Filter.Length > 0 ? ", " + finding.Filter : string.Empty)
        + ": " + finding.Words;

    // The phone message: the banner's words as plain lines.
    public string Message() =>
        string.Join("\n", new[] { Opening, Lead }.Concat(Shown.Select(line => "- " + line)).Append("See the Run page for the full list."));

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string Json() => JsonSerializer.Serialize(this, Options);

    public static SiteSweepResult? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<SiteSweepResult>(json, Options) is { } read && Outcomes.Contains(read.Outcome) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The findings as the store keeps them, and read back.
    public static string FindingsJson(IReadOnlyList<SiteSweepFinding> findings) => JsonSerializer.Serialize(findings, Options);

    public static IReadOnlyList<SiteSweepFinding> FindingsOf(string json) => JsonSerializer.Deserialize<SiteSweepFinding[]>(json, Options) ?? [];
}
