using System.Text;
using EquityBrief.Core.History;

namespace EquityBrief.Web.App;

// The History page as a page per part: the opening lists each part with where it stands, and each part stands at the page's
// address naming it, its long lists paged fifty rows at a time.
// see: The History page opens on a list of its parts and each part stands on a page of its own with its long lists paged
public sealed partial class SinglePageApp
{
    public const string HistoryCheckPart = "check";

    public const string HistoryMembersPart = "members";

    public const string HistoryPricesPart = "prices";

    public const string HistoryFamiliesPart = "families";

    public const string HistorySessionsPart = "sessions";

    public const string HistoryWordsPart = "words";

    public const string HistoryMoodPart = "mood";

    public const int HistoryPageRows = 50;

    // The parts in the order the opening lists them, each with its name and what it holds.
    public static IReadOnlyList<(string Part, string Name, string Holds)> HistoryPages { get; } =
    [
        (HistoryCheckPart, "The data check", "Every stock's pulled sessions sorted by fixed rules, and the findings to read against the filings"),
        (HistoryMembersPart, "Members back to 2005", "Each index's members as its fund filed them, matched, matched by hand and left out"),
        (HistoryPricesPart, "Prices back to 2004", "Every stock ever a member priced from 2004, and the ends no filing settles"),
        (HistoryFamiliesPart, "Each family by year", "Every stock near each strategy's pattern, by year from 2005 on each index and the three together"),
        (HistorySessionsPart, "Every member on every session", "The readings of every member on every session from 2005"),
        (HistoryWordsPart, "How much the reports' words changed", "Each quarterly and annual report against the same quarter's report a year before"),
        (HistoryMoodPart, "Labels for the industry news mood", "How far each index stands from the labels the news mood split waits for"),
    ];

    public static bool IsHistoryPage(string? part) => part is not null && HistoryPages.Any(page => page.Part == part);

    static string HistoryAddress(string part, string? more = null) => $"{HistoryRoute}?part={part}{more}";

    // The opening: each part, what it holds and where it stands, linking to its page.
    string HistoryParts(DataCheckView view, LongMembershipView? membership, LongPricesView? prices, LongYearsView? years, IReadOnlyList<NewsMoodRow>? mood, IReadOnlyList<SessionCoverageRow>? coverage, IReadOnlyList<FilingWordsRow>? words)
    {
        string Stands(string part) => part switch
        {
            HistoryCheckPart => view.RunId is null ? "Not run yet" : Invariant($"Run of {view.RanAt}: {view.ToRead.Count:N0} finding(s) to read"),
            HistoryMembersPart => membership is not { RunId: not null } held || held.Years.Count == 0 ? "Not written yet" : Invariant($"{held.Years.Min(year => year.Year)} to {held.Years.Max(year => year.Year)}, {held.Named.Count:N0} left out by name"),
            HistoryPricesPart => prices is not { RunId: not null } priced ? "Not written yet" : Invariant($"{priced.Priced:N0} of {priced.Codes:N0} codes priced, {priced.Unsettled.Count:N0} end(s) to the operator"),
            HistoryFamiliesPart => years is not { Rows.Count: > 0 } ledger ? OldResults.WaitsByHand() ? "No new results yet" : "Not written yet" : Invariant($"{ledger.Rows.Select(row => row.Family).Distinct(StringComparer.Ordinal).Count()} families{(ledger.ReadThrough is { } through ? $", read through {through}" : string.Empty)}"),
            HistorySessionsPart => coverage is not { Count: > 0 } built ? "Not built yet" : Invariant($"{built.Sum(row => row.Rows):N0} rows"),
            HistoryWordsPart => words is not { Count: > 0 } read ? "Not read yet" : Invariant($"{read.Sum(row => row.Quarterly + row.Annual):N0} reports"),
            _ => mood is not { Count: > 0 } labelled ? "Nothing labelled yet" : Invariant($"{labelled.Count(row => row.LabelledFrom is not null && row.SessionsAfter >= NewsMoodSessions)} of {labelled.Count} indices ready"),
        };

        var body = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"history-table\" data-table=\"history-parts\"><thead><tr><th>Part</th><th>What it holds</th><th>Where it stands</th></tr></thead><tbody>");

        foreach (var (part, name, holds) in HistoryPages)
        {
            body.Append(Invariant($"<tr data-part=\"{part}\"><td><a href=\"{HistoryAddress(part)}\">{Escaped(name)}</a></td><td class=\"says\">{Escaped(holds)}</td><td>{Escaped(Stands(part))}</td></tr>"));
        }

        body.Append("</tbody></table></div>");

        return Cards.Computed("History", body.ToString(), title: "The parts of the history", lede: "Each part of the history the store holds before its own year, on a page of its own.", region: "history-parts");
    }

    // One list paged: the rows of the page asked for, and the line saying which rows are shown with the way to the pages either
    // side, the asked page held to the pages there are.
    static (IReadOnlyList<T> Shown, string Line) Paged<T>(IReadOnlyList<T> rows, string key, int page, Func<int, string> address)
    {
        var pages = Math.Max(1, (rows.Count + HistoryPageRows - 1) / HistoryPageRows);
        var at = Math.Clamp(page, 1, pages);
        var shown = rows.Skip((at - 1) * HistoryPageRows).Take(HistoryPageRows).ToArray();
        var first = shown.Length == 0 ? 0 : ((at - 1) * HistoryPageRows) + 1;
        var line = new StringBuilder(Invariant($"<p class=\"card-note\"><span data-count-of=\"{key}\" data-count=\"{rows.Count}\" data-count-shown=\"{shown.Length}\">Showing {first:N0} to {first + shown.Length - (shown.Length == 0 ? 0 : 1):N0} of {rows.Count:N0}</span>"));

        if (pages > 1)
        {
            line.Append(Invariant($", {HistoryPageRows} a page. <span class=\"history-paging\" data-paging=\"{key}\">"));
            line.Append(at > 1 ? Invariant($"<a href=\"{address(at - 1)}\" data-page=\"{at - 1}\">Previous {HistoryPageRows}</a>") : string.Empty);
            line.Append(at > 1 && at < pages ? " · " : string.Empty);
            line.Append(at < pages ? Invariant($"<a href=\"{address(at + 1)}\" data-page=\"{at + 1}\">Next {HistoryPageRows}</a>") : string.Empty);
            line.Append("</span>");
        }

        return (shown, line.Append("</p>").ToString());
    }

    // A part's own page: its name at the top, the way back to the opening and its cards.
    static string HistoryPartPage(string part, string cards)
    {
        var name = HistoryPages.First(page => page.Part == part).Name;

        return Invariant($"<section class=\"history\" data-shown=\"{part}\">")
            + Cards.Masthead("History: " + name, $"<span class=\"m-screen\">History: {Escaped(name)}</span>", Escaped(HistoryPages.First(page => page.Part == part).Holds))
            + $"<p class=\"cu-back\"><a href=\"{HistoryRoute}\" data-back>Back to History</a></p>"
            + cards
            + "</section>";
    }
}
