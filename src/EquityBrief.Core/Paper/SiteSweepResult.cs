using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquityBrief.Core.Paper;

// One thing the site sweep found on one page, in plain words: the page as its address names it, the index, the filter or
// tab it was drawn under, the kind of assertion that failed and what disagreed.
public sealed record SiteSweepFinding(string Page, string Index, string Filter, string Kind, string Words);

// The findings of one kind: its heading and what it means in plain words, and its count on each index, a page reading no
// index counted under none.
public sealed record SiteSweepGroup(string Kind, string Heading, string Means, IReadOnlyList<SiteSweepFinding> Findings)
{
    public const string NoIndex = "no index";

    public IReadOnlyList<(string Index, int Count)> PerIndex() =>
        [.. Findings.GroupBy(finding => finding.Index.Length == 0 ? NoIndex : finding.Index, StringComparer.Ordinal).Select(index => (index.Key, index.Count()))];

    public string Counted() => string.Join(", ", PerIndex().Select(index => string.Create(CultureInfo.InvariantCulture, $"{index.Count:N0} on {index.Index}")));
}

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

    // The flag the job of its own on Sunday starts the sweep with, drawing each of the twenty nights before the newest as well.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public const string NightsFlag = "--nights";

    // The kinds of assertion, each named on its finding.
    public const string Counts = "count";

    public const string States = "state";

    public const string Money = "money";

    public const string Tokens = "token";

    public const string Links = "link";

    public const string Slow = "time";

    // A page answering with a drawing made before the last job finished, and how long Run and each Home took to draw in the
    // background after the night and a page took first drawn where it answered within the limit with nothing else running, which
    // is information and never a fault.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    // see: A page is held to 3 seconds as timed with nothing else running, its time first drawn after the night kept beside it
    public const string Stale = "stale";

    public const string Drawn = "drawn";

    public static IReadOnlyList<string> Kinds { get; } = [Counts, States, Money, Tokens, Links, Stale, Slow, Drawn];

    // Every finding but the background drawing times, which are information.
    public IReadOnlyList<SiteSweepFinding> Raised => [.. Findings.Where(finding => finding.Kind != Drawn)];

    // Clean where every finding is a background drawing's time.
    public static string OutcomeOf(IReadOnlyList<SiteSweepFinding> findings) => findings.Any(finding => finding.Kind != Drawn) ? Found : Clean;

    // The file under the data root the read surface keeps the worked sweep in, which the worker's step stores.
    public const string KeptFile = "site-sweep.json";

    // The nights the Run page lists, newest first.
    public const int RunNights = 20;

    // The findings the banner names before it points to the Run page.
    public const int BannerLines = 3;

    // A page past its time to answer is slow and never wrong, and is worded and counted apart from a page that drew a fault.
    public const string DrewWrong = "Some pages drew something wrong after last night's run.";

    public const string WereSlow = "Some pages were slow after last night's run.";

    public const string NotSwept = "The pages were not checked after last night's run.";

    public const string NotAllSwept = "Not every page was checked after last night's run.";

    // The page a finding of the sweep itself names, that it stopped short of every page, which no page drew wrong.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public const string Itself = "the sweep";

    public const string PhoneTitle = "The site sweep";

    public bool Warns => Outcome != Clean;

    IReadOnlyList<SiteSweepFinding> Faults => [.. Raised.Where(finding => finding.Kind != Slow && finding.Page != Itself)];

    bool StoppedShort => Findings.Any(finding => finding.Page == Itself);

    // The opening: that pages drew something wrong, where one did; that not every page was checked, where the sweep stopped
    // short; that pages were slow, where that is all it found; or that the sweep did not run.
    public string Opening => Outcome == NotRun ? NotSwept : Faults.Count > 0 ? DrewWrong : StoppedShort ? NotAllSwept : WereSlow;

    // The sentence after the opening: how many faults on how many pages and how many slow pages, or that the sweep did not run.
    public string Lead
    {
        get
        {
            if (Outcome == NotRun)
            {
                return "Last night's sweep of the pages did not run, so nothing says whether every page drew its counts, states and links right.";
            }

            static string Of(int count, string one) => string.Create(CultureInfo.InvariantCulture, $"{count:N0} {one}{(count == 1 ? string.Empty : "s")}");

            var (wrong, slow) = (PagesOf(Faults), PagesOf([.. Findings.Where(finding => finding.Kind == Slow)]));
            var found = new[] { wrong > 0 ? Of(Faults.Count, "thing") + " wrong on " + Of(wrong, "page") : null, slow > 0 ? Of(slow, "slow page") : null }.OfType<string>().ToArray();

            if (found.Length == 0)
            {
                return string.Create(CultureInfo.InvariantCulture, $"The sweep stopped short after drawing {Screens:N0} pages and found nothing wrong on them:");
            }

            return string.Create(CultureInfo.InvariantCulture, $"The sweep found {string.Join(" and ", found)} of the {Screens:N0} it drew:");
        }
    }

    // The pages named, each counted once.
    static int PagesOf(IReadOnlyList<SiteSweepFinding> findings) => findings.Select(finding => finding.Page).Distinct(StringComparer.Ordinal).Count();

    // The night's row on the Run page.
    public string Result => Outcome switch
    {
        Clean => "Every page held",
        NotRun => "The sweep did not run",
        _ => Faults.Count > 0 ? "Pages drew something wrong" : StoppedShort ? "Stopped short" : "Slow pages",
    };

    // The lines the banner draws, each finding as one line naming the page, the index, the filter and what disagreed, the faults
    // before the slow pages.
    public IReadOnlyList<string> Shown => [.. Raised.OrderBy(finding => finding.Kind == Slow).Select(Line).Distinct(StringComparer.Ordinal).Take(BannerLines)];

    // The kind a finding of the sweep stopping short is grouped under.
    public const string Stopped = "stopped";

    // Each kind's heading and the sentence saying what it means, as the Run page and the banner draw its group.
    public static IReadOnlyList<(string Kind, string Heading, string Means)> GroupWords { get; } =
    [
        (Counts, "A count that does not match its rows", "A page says a number, and the rows drawn beneath it come to a different number."),
        (States, "An order or trade shown in another state", "A page shows an order or a trade waiting, bought or sold where the accounts hold it otherwise."),
        (Money, "A sum that does not add up", "A statement's rows or totals do not add up to the cent."),
        (Tokens, "A name from the code shown in place of words", "A page shows a name the code or the store uses where a reader should see plain words."),
        (Links, "A link that leads nowhere", "A link on a page opens no answer."),
        (Stale, "A page drawn before the last job finished", "A page answered with a drawing made before the last job that wrote the store finished, so it may show figures that have changed since."),
        (Stopped, "The sweep stopped short", "The sweep stopped before drawing every page, so the pages after it were not checked."),
        (Slow, "A page slower than 3 seconds", "A page took more than 3 seconds to draw; it drew nothing wrong."),
        (Drawn, "How long pages took to draw after the night", "Run and each Home are drawn in the background once a job finishes, and the page opened answers from that drawing at once; a page past 3 seconds as first drawn after the night is timed again once nothing else runs, and held to 3 seconds by that time. This is information, not a fault."),
    ];

    // The findings grouped by kind in the order of the words above.
    public IReadOnlyList<SiteSweepGroup> Grouped() =>
    [
        .. GroupWords
            .Select(words => new SiteSweepGroup(words.Kind, words.Heading, words.Means, [.. Findings.Where(finding => (finding.Page == Itself ? Stopped : finding.Kind) == words.Kind)]))
            .Where(group => group.Findings.Count > 0),
    ];

    // A finding as one line in page words: the page's name without its address, the index, the view it was drawn under in the
    // page's own words, and what disagreed. The address stays on the finding, and the Run page draws it as the line's link.
    // see: The Run page names each page and view the sweep found in plain words, and the sweep fails a page drawing an address or a key with its value
    public static string Line(SiteSweepFinding finding) =>
        NameOf(finding.Page)
        + (finding.Index.Length > 0 ? ", " + finding.Index : string.Empty)
        + (ViewOf(finding.Filter) is { Length: > 0 } view ? ", " + view : string.Empty)
        + ": " + finding.Words;

    // The page a finding names, without the address after it.
    public static string NameOf(string page) => AddressOf(page) is { } address ? page[..^(address.Length + 3)] : page;

    // The address a finding's page carries after its name, to open it from the Run page.
    public static string? AddressOf(string page)
    {
        var cut = page.LastIndexOf(" (", StringComparison.Ordinal);

        if (cut < 0 || !page.EndsWith(')'))
        {
            return null;
        }

        var address = page[(cut + 2)..^1];

        return address.StartsWith("#/", StringComparison.Ordinal) || address.StartsWith('/') ? address : null;
    }

    // The tab, account, page or other view a page was drawn under, each part of its address said as the page says it.
    public static string ViewOf(string filter) =>
        filter.Length == 0
            ? string.Empty
            : string.Join(", ", filter.Split(", ").Select(pair => pair.Split('=', 2) is [var key, var value] ? ViewPart(key, value) : Spoken(pair)));

    static string ViewPart(string key, string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on)
            ? "the night of " + on.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
            : key switch
            {
                "page" => "page " + value,
                "tab" => "the " + Spoken(value) + " tab",
                "account" => "the " + Spoken(value) + " account",
                _ => Spoken(key) + " " + Spoken(value),
            };

    static string Spoken(string word) => word.Replace('-', ' ').Replace('_', ' ');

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
