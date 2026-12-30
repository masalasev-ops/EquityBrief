using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A rule's own page held to the newest finished sums run's rows: each of its four cards drawn, each half's state and figures
// as its row stores them, each half headed by the year its first trade was bought in, its live line's weeks and weeks to go adding
// to the wait, its year rows summing to its sides and to the stored years, no revision reading that no reason was recorded, and
// each revision's closed trades compared and still to be as its row counts them.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: A revision's reason is a committed line citing the decision, entry or approval it came from
public static partial class SiteSweep
{
    // The four cards a rule's own page draws off the sums, each by its card's mark and its title in words.
    public static readonly IReadOnlyList<(string Card, string Words)> SumsCards =
    [
        ("paper-history", "the rule's history"),
        ("paper-sums-account", MarkRenderer.AccountTitle),
        ("paper-sums-years", MarkRenderer.YearsTitle),
        ("paper-sums-sources", MarkRenderer.SourcesTitle),
    ];

    // The assertions one rule's own page makes.
    public const int SumsAssertions = 8;

    static string Whole(int count) => count.ToString(CultureInfo.InvariantCulture);

    // A rule's own page: its running revision drawn, and no variant's page, which links back to it.
    public static bool IsRulePage(string html) =>
        html.Contains("data-card=\"paper-revision\"", StringComparison.Ordinal) && !html.Contains("class=\"rule-back\"", StringComparison.Ordinal);

    // What a rule's own page draws against the newest finished sums run's rows on its index, each fault in words with its kind.
    public static IEnumerable<(string Kind, string Words)> SumsFaults(string html, VerdictSumsView? stored)
    {
        if (!IsRulePage(html))
        {
            yield break;
        }

        foreach (var (card, words) in SumsCards)
        {
            if (!html.Contains("data-card=\"" + card + "\"", StringComparison.Ordinal))
            {
                yield return (SiteSweepResult.States, "the rule's page draws no card \"" + words + "\"");
            }
        }

        var sums = FamilyMark().Match(html) is { Success: true } family ? stored?.Of(WebUtility.HtmlDecode(family.Groups["family"].Value)) : null;

        foreach (Match row in AccountRowMark().Matches(html))
        {
            foreach (Match cell in HalfCellMark().Matches(row.Groups["cells"].Value))
            {
                if (HalfFault(row.Groups["row"].Value, cell.Groups["half"].Value, cell.Groups["state"].Value, WebUtility.HtmlDecode(cell.Groups["text"].Value), sums) is { } fault)
                {
                    yield return fault;
                }
            }
        }

        // Each half of the account and of where its result came from opens on the year its first trade was bought in, and each table of
        // its years on the first year that holds a pick.
        foreach (Match heading in HalfYearsMark().Matches(html))
        {
            var half = heading.Groups["half"].Value;
            var first = heading.Groups["tag"].Value == "th"
                ? sums?.Half(half)?.FirstBought?.Year
                : sums?.Years.Where(year => year.Half == half && year.Picks > 0).Min(year => (int?)year.Year);

            if (first is { } from && !heading.Groups["said"].Value.StartsWith(from.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            {
                yield return (SiteSweepResult.States, string.Create(CultureInfo.InvariantCulture, $"a part headed \"{heading.Groups["said"].Value}\" holds its first trade in {from}"));
            }
        }

        if (LiveMark().Match(html) is { Success: true } live)
        {
            var weeks = int.Parse(live.Groups["weeks"].Value, CultureInfo.InvariantCulture);
            var toGo = int.Parse(live.Groups["togo"].Value, CultureInfo.InvariantCulture);
            var wait = VerdictArithmetic.LiveLineWait;

            if (weeks < wait ? weeks + toGo != wait : toGo != 0)
            {
                yield return (SiteSweepResult.Counts, string.Create(CultureInfo.InvariantCulture, $"its live line draws {weeks} weeks of results and {toGo} still to go, which do not add to the {wait} weeks a Sharpe ratio waits for"));
            }

            if (sums?.Half(VerdictHalves.Live) is { } account && account.Weeks != weeks)
            {
                yield return (SiteSweepResult.Counts, string.Create(CultureInfo.InvariantCulture, $"its live line draws {weeks} weeks of results where its stored row holds {account.Weeks}"));
            }
        }

        foreach (Match years in YearsMark().Matches(html))
        {
            var half = years.Groups["half"].Value;
            var drawn = YearRowMark().Matches(years.Groups["rows"].Value).Sum(year => int.Parse(year.Groups["picks"].Value, CultureInfo.InvariantCulture));
            var storedYears = sums?.Years.Where(year => year.Half == half).Sum(year => year.Picks);

            if (SidesMark(half).Match(html) is { Success: true } sides
                && SideRowMark().Matches(sides.Groups["rows"].Value).Sum(side => int.Parse(side.Groups["picks"].Value, CultureInfo.InvariantCulture)) is var split
                && split != drawn)
            {
                yield return (SiteSweepResult.Counts, string.Create(CultureInfo.InvariantCulture, $"\"{HalfSaid(half, sums)}\" draws year rows summing to {drawn} and a split by the 200-day average summing to {split}"));
            }

            if (storedYears is { } total && total != drawn)
            {
                yield return (SiteSweepResult.Counts, string.Create(CultureInfo.InvariantCulture, $"\"{HalfSaid(half, sums)}\" draws year rows summing to {drawn} where its stored years sum to {total}"));
            }
        }

        foreach (Match revision in RevisionRowMark().Matches(html))
        {
            var number = int.Parse(revision.Groups["number"].Value, CultureInfo.InvariantCulture);

            if (WebUtility.HtmlDecode(revision.Groups["why"].Value) == RevisionReasons.NoReason || revision.Groups["cells"].Value.Contains(RevisionReasons.NoReason, StringComparison.Ordinal))
            {
                yield return (SiteSweepResult.States, string.Create(CultureInfo.InvariantCulture, $"revision {number} reads \"{RevisionReasons.NoReason}\""));
            }
        }

        // The running revision's result and its trades compared stand in a row of their own beneath the revisions.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        if (RunningRevisionMark().Match(html) is { Success: true } running)
        {
            var number = int.Parse(running.Groups["number"].Value, CultureInfo.InvariantCulture);
            var cells = running.Groups["cells"].Value;

            if (EdgeMark().Match(cells) is { Success: true } edge
                && sums?.Revisions.FirstOrDefault(one => one.Number == number) is { } row
                && edge.Groups["edge"].Value != (row.Edge is { } figure ? figure.ToString("R", CultureInfo.InvariantCulture) : "none"))
            {
                yield return (SiteSweepResult.Money, string.Create(CultureInfo.InvariantCulture, $"revision {number} draws its result against the other stocks as {edge.Groups["edge"].Value} where its stored row holds {(row.Edge is { } held ? held.ToString("R", CultureInfo.InvariantCulture) : "none")}"));
            }

            if (ComparedMark().Match(cells) is { Success: true } count
                && sums?.Revisions.FirstOrDefault(one => one.Number == number)?.Compared is { } counted
                && (count.Groups["closed"].Value, count.Groups["compared"].Value, count.Groups["waiting"].Value) is var drawnCount
                && drawnCount != (Whole(counted.Closed), Whole(counted.Compared), Whole(counted.Waiting)))
            {
                yield return (SiteSweepResult.Counts, $"revision {Whole(number)} draws {drawnCount.Item2} of {drawnCount.Item1} closed trades compared and {drawnCount.Item3} still to be, where its stored row holds {Whole(counted.Compared)} of {Whole(counted.Closed)} and {Whole(counted.Waiting)}");
            }
        }
    }

    // The assertions the picker's trades page makes of its account's card.
    public const int PickerSumsAssertions = 3;

    // The picker's trades page, and not its page of nights.
    public static bool IsPickerTradesPage(string html) =>
        html.Contains("<section class=\"judge-trades\"", StringComparison.Ordinal) && !html.Contains("data-page=\"nights\"", StringComparison.Ordinal);

    // The chosen account's card against the newest finished sums run's row of it: drawn beneath a statement, each figure as its
    // row stores it, and its live line's weeks and weeks to go adding to the wait and its weeks as the row holds them.
    public static IEnumerable<(string Kind, string Words)> PickerSumsFaults(string html, VerdictSumsView? stored)
    {
        if (!IsPickerTradesPage(html))
        {
            yield break;
        }

        if (PickerCardMark().Match(html) is not { Success: true } card)
        {
            if (html.Contains("data-region=\"picker-statement\"", StringComparison.Ordinal))
            {
                yield return (SiteSweepResult.States, "the picker's trades page draws no card \"" + MarkRenderer.PickerSumsTitle("its account") + "\"");
            }

            yield break;
        }

        var drawn = card.Groups["card"].Value;
        var account = stored?.Of(WebUtility.HtmlDecode(card.Groups["family"].Value))?.Half(VerdictHalves.Live);

        foreach (Match row in PickerRowMark().Matches(drawn))
        {
            var figure = row.Groups["row"].Value switch
            {
                "beta" => account?.Beta,
                "after" => account?.AfterBeta,
                "sector" => account?.SectorEdge,
                "picking" => account?.PickingShare,
                _ => null,
            };
            var expected = figure is { } value ? value.ToString("R", CultureInfo.InvariantCulture) : "none";

            if (account is not null && row.Groups["figure"].Value != expected)
            {
                yield return (SiteSweepResult.Money, string.Create(CultureInfo.InvariantCulture, $"the picker's card draws its {row.Groups["row"].Value} line as {row.Groups["figure"].Value} where its stored row holds {expected}"));
            }
        }

        if (LiveMark().Match(drawn) is { Success: true } live)
        {
            var weeks = int.Parse(live.Groups["weeks"].Value, CultureInfo.InvariantCulture);
            var toGo = int.Parse(live.Groups["togo"].Value, CultureInfo.InvariantCulture);
            var wait = VerdictArithmetic.LiveLineWait;

            if ((weeks < wait ? weeks + toGo != wait : toGo != 0) || (account is not null && account.Weeks != weeks))
            {
                yield return (SiteSweepResult.Counts, string.Create(CultureInfo.InvariantCulture, $"the picker's card draws {weeks} weeks of results and {toGo} still to go where the {wait} weeks a Sharpe ratio waits for and its stored row's {account?.Weeks.ToString(CultureInfo.InvariantCulture) ?? "none"} do not agree"));
            }
        }
    }

    [GeneratedRegex("<section class=\"card\" data-card=\"picker-sums\" data-region=\"picker-sums\" data-family=\"(?<family>[^\"]*)\"(?<card>.*?)</section>", RegexOptions.Singleline)]
    private static partial Regex PickerCardMark();

    [GeneratedRegex("<tr data-row=\"(?<row>[a-z]+)\" data-figure=\"(?<figure>[^\"]*)\">")]
    private static partial Regex PickerRowMark();

    // One half's cell of the account card against its stored row: drawn where none is stored, its state, "Being rebuilt"
    // read against the rebuild its row records, and a walked half's figure against its row's.
    static (string Kind, string Words)? HalfFault(string row, string half, string state, string text, VerdictFamilyView? sums)
    {
        var said = HalfSaid(half, sums);

        if (sums?.Half(half) is not { } account)
        {
            return state == "none" ? null : (SiteSweepResult.States, $"\"{said}\" is drawn as {state} where the newest sums run stores no row of it");
        }

        if (state != account.State)
        {
            return (SiteSweepResult.States, $"\"{said}\" is drawn as {state} where its stored row is {account.State}");
        }

        var rebuilding = text == MarkRenderer.BeingRebuilt;

        if (account.State == VerdictHalves.Rebuilding && !rebuilding)
        {
            return (SiteSweepResult.States, $"\"{said}\" draws a figure where its index's long ledger is being rebuilt");
        }

        if (account.State != VerdictHalves.Rebuilding && rebuilding)
        {
            return (SiteSweepResult.States, $"\"{said}\" reads being rebuilt where the newest sums run walked it");
        }

        return account.State == VerdictHalves.Walked && Expected(row, account) is { } expected && !text.StartsWith(expected, StringComparison.Ordinal)
            ? (SiteSweepResult.Money, $"\"{said}\" draws \"{text}\" where its stored row gives \"{expected}\"")
            : null;
    }

    // How a walked half's figure opens, as its stored row gives it.
    static string? Expected(string row, VerdictAccountView account) => row switch
    {
        "sharpe" => MarkRenderer.Ratio(account.Sharpe) + " (",
        "fall" => account.Fall is { } fall ? string.Create(CultureInfo.InvariantCulture, $"-{fall * 100:0.0}%") : "It never fell",
        "taken" => string.Create(CultureInfo.InvariantCulture, $"{account.Taken}, and {account.NoCash} "),
        _ => null,
    };

    static string HalfSaid(string half, VerdictFamilyView? sums) =>
        half is VerdictHalves.Long or VerdictHalves.Recent ? MarkRenderer.HalfYears(sums ?? new([], [], [], []), half) : half;

    [GeneratedRegex("data-(?:history|account-card|years) data-family=\"(?<family>[^\"]*)\"")]
    private static partial Regex FamilyMark();

    [GeneratedRegex("<tr data-row=\"(?<row>[a-z]+)\"><td>[^<]*</td>(?<cells>.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex AccountRowMark();

    [GeneratedRegex("<td data-h=\"[^\"]*\" data-half=\"(?<half>[a-z]+)\" data-state=\"(?<state>[a-z ]+)\">(?<text>.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex HalfCellMark();

    [GeneratedRegex("<(?<tag>th|h4)(?: class=\"[^\"]*\")? data-half-years=\"(?<half>[a-z]+)\">(?<said>[^<]*)</")]
    private static partial Regex HalfYearsMark();

    [GeneratedRegex("data-live-weeks=\"(?<weeks>\\d+)\" data-live-to-go=\"(?<togo>\\d+)\"")]
    private static partial Regex LiveMark();

    [GeneratedRegex("data-years data-family=\"[^\"]*\" data-half=\"(?<half>[a-z]+)\">(?<rows>.*?)</table>", RegexOptions.Singleline)]
    private static partial Regex YearsMark();

    [GeneratedRegex("<tr data-year=\"\\d+\"><td>[^<]*</td><td class=\"r num\">(?<picks>\\d+)</td>")]
    private static partial Regex YearRowMark();

    static Regex SidesMark(string half) => new("data-sides data-half=\"" + Regex.Escape(half) + "\"><tbody>(?<rows>.*?)</tbody>", RegexOptions.Singleline);

    [GeneratedRegex("<tr data-side=\"[^\"]*\"><td>[^<]*</td><td class=\"r num\">(?<picks>\\d+) ")]
    private static partial Regex SideRowMark();

    [GeneratedRegex("<tr data-revision=\"(?<number>\\d+)\" data-running=\"[a-z]+\" data-why=\"(?<why>[^\"]*)\">(?<cells>.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex RevisionRowMark();

    [GeneratedRegex("data-running-revision=\"(?<number>\\d+)\">.*?<tbody><tr>(?<cells>.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex RunningRevisionMark();

    [GeneratedRegex("data-edge=\"(?<edge>[^\"]*)\"")]
    private static partial Regex EdgeMark();

    [GeneratedRegex("data-closed=\"(?<closed>[^\"]*)\" data-compared=\"(?<compared>[^\"]*)\" data-waiting=\"(?<waiting>[^\"]*)\"")]
    private static partial Regex ComparedMark();
}
