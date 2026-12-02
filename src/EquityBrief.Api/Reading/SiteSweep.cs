using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Api.Reading;

// From the operator's order of 2026-12-02, Stage C: every screen the operator opens drawn as the shell asks for it, each index's
// screens and every view each links of itself, a tab, a filter, an account, a version, a page of a list and each day Reached
// today's picker offers, and every link any of them draws asked once; each page held to five rules: every count drawn equals
// the rows drawn under it, every order's and trade's state is the one read's, no leftover token, every link answers 200 and every
// page answers within 3 seconds. It writes nothing to the store.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public static partial class SiteSweep
{
    public const string Verb = "site-sweep";

    // The exit code of a sweep that found something.
    public const int Found = 5;

    // The longest a page may take to answer.
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);

    // The trading days before the newest that the sweep draws of each view of an earlier night, Reached today's picker's days
    // and Home's, Plans', the Run page's and the picker's nights alike.
    public const int ReachedDays = 20;

    // The most pages the sweep draws; past it, the addresses not drawn are said as one finding.
    public const int Bound = 6000;

    // The most keys of a view's address beside its index, its page and its day that the sweep draws together.
    public const int Combined = 2;

    static readonly string[] Unfiltered = [Universes.Query, "page", SinglePageApp.ReachedDayKey];

    static int FilterKeys(string address) =>
        address.IndexOf('?', StringComparison.Ordinal) is var cut and >= 0
            ? address[(cut + 1)..].Split('&').Count(pair => !Unfiltered.Contains(pair.Split('=')[0], StringComparer.Ordinal))
            : 0;

    // The screens of each index the sweep starts from, as first drawn.
    public static readonly IReadOnlyList<string> IndexScreens =
    [
        SinglePageApp.HomeRoute, SinglePageApp.TonightRoute, SinglePageApp.ReachedRoute, SinglePageApp.PicksRoute, SinglePageApp.PaperRoute,
        SinglePageApp.ResearchedRoute, SinglePageApp.UniverseRoute, SinglePageApp.PickerTabRoute, SinglePageApp.PickerTradesRoute, SinglePageApp.PickerLearnsRoute,
    ];

    // The screens drawn once for all three indices.
    public static readonly IReadOnlyList<string> SharedScreens =
    [
        SinglePageApp.RunRoute, SinglePageApp.QueueRoute, SinglePageApp.WatchRoute, SinglePageApp.HistoryRoute, SinglePageApp.LedgerRoute,
        SinglePageApp.LoopRoute, SinglePageApp.ReviewRoute, SinglePageApp.CaseRoute, SinglePageApp.MarkingRoute,
    ];

    // The screens whose links to other views of themselves the sweep follows, every one: tabs, filters, accounts, versions and
    // pages. A stock's own pages are asked once each for their answer and their tokens and followed no further.
    static bool Followed(string path) =>
        IndexScreens.Contains(path) || path == SinglePageApp.LoopRoute || path == SinglePageApp.LedgerRoute
        || path.StartsWith(Web.Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal)
        || path.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal);

    // A page as the sweep drew it: its address, the index and filter it was drawn under, its answer and how long it took.
    public sealed record Drawn(string Address, string Index, string Filter, int Status, string Html, TimeSpan Took, bool Newest);

    public sealed record Sweep(IReadOnlyList<Drawn> Pages, IReadOnlyList<SiteSweepFinding> Findings, int Assertions);

    public static async Task<Sweep> RunAsync(
        Func<string, Task<(int Status, string Body)>> surface,
        Func<string, Task<OrderStatusBook?>> statuses,
        Action<string> say)
    {
        var drawn = new Dictionary<string, Drawn>(StringComparer.Ordinal);
        var order = new List<Drawn>();
        var queue = new Queue<(string Address, string Index)>();
        var waiting = new HashSet<string>(StringComparer.Ordinal);
        var skipped = 0;

        void Enqueue(string address, string index)
        {
            // Every value of every key is reached with at most two keys beside the index and the page, so filters that combine
            // freely, a family shown with a tab with a span, are each drawn and their every combination is not.
            if (FilterKeys(address) > Combined || !waiting.Add(address))
            {
                return;
            }

            if (waiting.Count > Bound)
            {
                skipped++;

                return;
            }

            queue.Enqueue((address, index));
        }

        foreach (var index in Universes.Offered)
        {
            foreach (var screen in IndexScreens)
            {
                Enqueue(OnIndex(screen, index), index.Name);
            }
        }

        foreach (var screen in SharedScreens)
        {
            Enqueue(SiteCopy.Canonical(screen), string.Empty);
        }

        var findings = new List<SiteSweepFinding>();
        var assertions = 0;
        var nights = new Dictionary<(string Family, string Index), HashSet<string>>();

        // A dated view drawn where its kind has drawn fewer than 20 nights on its index, or this night already.
        bool Within(string day, string link, string index)
        {
            var family = (DatedFamily(link), IndexOf(link, index));

            if (!nights.TryGetValue(family, out var held))
            {
                nights[family] = held = new HashSet<string>(StringComparer.Ordinal);
            }

            return held.Contains(day) || (held.Count < ReachedDays && held.Add(day));
        }

        // Each page held to its rules as soon as it is drawn, every finding said as it is found, so a sweep stopped short still
        // names what it found; a count whose rows its link opens is held once every page is drawn.
        void Found(IEnumerable<SiteSweepFinding> found)
        {
            foreach (var finding in found)
            {
                findings.Add(finding);
                say(finding.Kind + ": " + SiteSweepResult.Line(finding));
            }
        }

        while (queue.Count > 0)
        {
            var (address, index) = queue.Dequeue();

            if (SinglePageApp.ServerRouteOf(address) is not { } server)
            {
                continue;
            }

            var timer = Stopwatch.StartNew();
            int status;
            string body;

            try
            {
                (status, body) = await surface(server);
            }
            catch (Exception failed) when (failed is not OutOfMemoryException)
            {
                (status, body) = (500, failed.GetType().Name + ": " + failed.Message);
            }

            timer.Stop();

            var path = SiteCopy.PathOf(address);
            var page = new Drawn(address, IndexOf(address, index), FilterOf(address), status, body, timer.Elapsed, Newest(address));

            drawn[address] = page;
            order.Add(page);

            var (onPage, made) = await CheckAsync(page, drawn, statuses, away: false);

            Found(onPage);
            assertions += made;

            if (order.Count % 100 == 0)
            {
                say($"{order.Count} pages drawn, {queue.Count} waiting, {findings.Count} found");
            }

            if (status != 200 || !Followed(path))
            {
                continue;
            }

            foreach (var link in SiteCopy.LinksIn(body))
            {
                var linked = SiteCopy.PathOf(link);

                // Each view of an earlier night, Reached today's days, Home's and Plans' nights, the Run page's and the picker's,
                // as many as a picker offers within the 20 trading days before the newest: each earlier night was swept on its own.
                if (DatedView(link) is { } dated && !Within(dated, link, page.Index))
                {
                    continue;
                }

                // A sort of the universe list draws the same rows in another order and is left out, as the copy leaves it.
                if (linked == SinglePageApp.UniverseRoute && link.Contains("sort=", StringComparison.Ordinal))
                {
                    continue;
                }

                Enqueue(link, page.Index);
            }
        }

        say($"{order.Count} pages drawn");

        foreach (var page in order.Where(page => page.Status == 200))
        {
            var away = Counts(page.Html).Where(count => count.Away is not null).ToArray();

            Found(Away(page, away, drawn).Select(words => new SiteSweepFinding(NameOf(page.Address), page.Index, page.Filter, SiteSweepResult.Counts, words)));
            assertions += away.Length;
        }

        if (skipped > 0)
        {
            findings.Add(new SiteSweepFinding("the sweep", string.Empty, string.Empty, SiteSweepResult.Links,
                string.Create(CultureInfo.InvariantCulture, $"it stopped at {Bound} pages, so {skipped} more {(skipped == 1 ? "address was" : "addresses were")} not drawn")));
        }

        return new Sweep(order, findings, assertions);
    }

    // Each rule held on one page: its answer, its time, its counts, its states and its tokens.
    public static async Task<(IReadOnlyList<SiteSweepFinding> Found, int Made)> CheckAsync(Drawn page, IReadOnlyDictionary<string, Drawn> drawn, Func<string, Task<OrderStatusBook?>> statuses, bool away = true)
    {
        var found = new List<SiteSweepFinding>();
        var made = 2;

        void Say(string kind, string words) => found.Add(new SiteSweepFinding(NameOf(page.Address), page.Index, page.Filter, kind, words));

        if (page.Status != 200)
        {
            Say(SiteSweepResult.Links, string.Create(CultureInfo.InvariantCulture, $"it answered {page.Status}, not 200"));

            return (found, made);
        }

        if (page.Took > Limit)
        {
            Say(SiteSweepResult.Slow, string.Create(CultureInfo.InvariantCulture, $"it took {page.Took.TotalSeconds:0.0} seconds to answer, past the {Limit.TotalSeconds:0} allowed"));
        }

        foreach (var (kind, words) in Counted(page.Html, page.Address, drawn, away))
        {
            Say(kind, words);
        }

        made += CountMarks(page.Html);

        foreach (var token in Leftovers(page.Html))
        {
            Say(SiteSweepResult.Tokens, token);
        }

        made++;

        if (page.Newest && Universes.Offered.FirstOrDefault(one => one.Name == page.Index) is { } index && StateMark().IsMatch(page.Html) && await statuses(index.Code) is { } book)
        {
            foreach (var line in PicksProof.States(index.Code, [(NameOf(page.Address), page.Html)], book))
            {
                Say(SiteSweepResult.States, line.Words);
            }

            made++;
        }

        return (found, made);
    }

    // The counts a page draws, held to the rows it draws under each: a count marks what it counts with data-count-of and its
    // figure with data-count, and where the rows of one page of them are drawn here, how many with data-count-shown; each row
    // it counts marks the same name with data-row-of, and a line saying there are none marks it with data-none-of. A count
    // whose rows are drawn at its link marks itself data-count-away, and the page it links must draw the same count. A figure
    // drawn in a count's place with no mark is named, so no count goes unheld.
    // A count whose rows its link opens, held to the count the page it opens draws: the same figure, no line saying none under a
    // figure above nought, and a count or a line saying none drawn there at all.
    static string? AwayWords(CountMark count, IReadOnlyDictionary<string, Drawn> drawn)
    {
        if (count.Away is not { } link || !drawn.TryGetValue(SiteCopy.Canonical(WebUtility.HtmlDecode(link)), out var there) || there.Status != 200)
        {
            return null;
        }

        var stated = Counts(there.Html).FirstOrDefault(other => other.Of == count.Of && other.Away is null);
        var saysNone = VisibleNones(there.Html).Contains(count.Of);

        return stated is not null && stated.Figure != count.Figure ? $"\"{count.Words}\" counts {count.Figure}, and the page it opens counts {stated.Figure}"
            : stated is null && count.Figure > 0 && saysNone ? $"\"{count.Words}\" counts {count.Figure}, and the page it opens says there are none"
            : stated is null && !saysNone ? $"\"{count.Words}\" counts {count.Figure}, and the page it opens draws no count of it and no line saying none"
            : null;
    }

    static IEnumerable<string> Away(Drawn page, IEnumerable<CountMark> counts, IReadOnlyDictionary<string, Drawn> drawn) =>
        counts.Select(count => AwayWords(count, drawn)).OfType<string>();

    public static IEnumerable<(string Kind, string Words)> Counted(string html, string address, IReadOnlyDictionary<string, Drawn> drawn, bool away = true)
    {
        var counts = Counts(html);
        var rows = Rows(html);
        var nones = VisibleNones(html);

        foreach (var count in counts)
        {
            var all = rows.GetValueOrDefault(count.Of);

            // A count on one index, held to the rows of that index; and a count naming its figure on each index, each held so.
            foreach (var (code, figure) in count.ByIndex)
            {
                var onIndex = all?.Count(row => row.Index == code) ?? 0;

                if (onIndex != figure)
                {
                    yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {figure} on the {Universes.ByCode(code)?.Name ?? code}, and {onIndex} {(onIndex == 1 ? "row of it is" : "rows of it are")} drawn under it");
                }
            }

            if (count.Where is { } only)
            {
                continue;
            }

            var under = all?.Select(row => row.Key).ToList();
            var drawnRows = under?.Count ?? 0;

            if (count.Away is not null)
            {
                if (away && AwayWords(count, drawn) is { } words)
                {
                    yield return (SiteSweepResult.Counts, words);
                }

                continue;
            }

            var expected = count.Shown ?? count.Figure;

            if (count.Figure > 0 && drawnRows == 0 && nones.Contains(count.Of))
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {count.Figure} over a line saying there are none");
            }
            else if (count.Figure > 0 && drawnRows == 0)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {count.Figure} over an empty table");
            }
            else if (drawnRows != expected)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" counts {expected}{(count.Shown is null ? string.Empty : " on this page")}, and {drawnRows} {(drawnRows == 1 ? "row is" : "rows are")} drawn under it");
            }

            if (count.Shown is { } shown && shown > count.Figure)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" shows {shown} of {count.Figure}");
            }

            if (under is not null && under.GroupBy(key => key, StringComparer.Ordinal).Where(group => group.Key.Length > 0 && group.Count() > 1).Select(group => group.Key).FirstOrDefault() is { } twice)
            {
                yield return (SiteSweepResult.Counts, $"\"{count.Words}\" draws {twice} twice");
            }
        }

        foreach (var none in nones.Where(rows.ContainsKey))
        {
            yield return (SiteSweepResult.Counts, $"a line saying there are none sits over {rows[none].Count} {(rows[none].Count == 1 ? "row" : "rows")} of {none}");
        }

        foreach (var unheld in Unmarked(html))
        {
            yield return (SiteSweepResult.Counts, $"\"{unheld}\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts");
        }
    }

    // The names of the lines a page draws saying there are none, those it draws hidden left out.
    static HashSet<string> VisibleNones(string html) =>
        NoneMarks().Matches(html)
            .Where(match => !Regex.IsMatch(match.Groups["attrs"].Value, "\\shidden(?:[\\s=]|$)", RegexOptions.CultureInvariant))
            .Select(match => WebUtility.HtmlDecode(match.Groups["of"].Value))
            .ToHashSet(StringComparer.Ordinal);

    // A count as a page marks it: what it counts, its figure, how many of them this page shows where it shows one page of them,
    // the link it opens where its rows are drawn there, the index it counts alone, its figure on each index where it names them,
    // and its words.
    public sealed record CountMark(string Of, int Figure, int? Shown, string? Away, string? Where, IReadOnlyList<(string Code, int Figure)> ByIndex, string Words);

    public static IReadOnlyList<CountMark> Counts(string html) =>
    [
        .. CountElement().Matches(html).Select(match =>
        {
            var attributes = match.Groups["attrs"].Value;
            var of = Attribute(attributes, "data-count-of") ?? string.Empty;
            var figure = int.TryParse(Attribute(attributes, "data-count"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var counted) ? counted : -1;
            int? shown = int.TryParse(Attribute(attributes, "data-count-shown"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var some) ? some : null;
            var away = attributes.Contains("data-count-away", StringComparison.Ordinal) ? Attribute(attributes, "href") : null;
            var where = Attribute(attributes, "data-count-where");
            var byIndex = where is { } code
                ? (IReadOnlyList<(string, int)>)[(code, figure)]
                : [.. Universes.Offered.Select(index => (index.Code, Attribute(attributes, "data-" + index.Code.ToLowerInvariant())))
                    .Where(pair => pair.Item2 is not null)
                    .Select(pair => (pair.Code, int.TryParse(pair.Item2, NumberStyles.Integer, CultureInfo.InvariantCulture, out var on) ? on : -1))];

            return new CountMark(of, figure, shown, away, where, byIndex, Plain(match.Groups["text"].Value));
        }),
    ];

    // The rows of each name a page draws, a row counted under each name it carries, by the key and the index each row carries.
    static Dictionary<string, List<(string Key, string? Index)>> Rows(string html)
    {
        var rows = new Dictionary<string, List<(string Key, string? Index)>>(StringComparer.Ordinal);

        foreach (Match match in RowMark().Matches(html))
        {
            var attributes = match.Groups["attrs"].Value;
            var row = (Attribute(attributes, "data-row-key") ?? string.Empty, Attribute(attributes, "data-index"));

            foreach (var of in WebUtility.HtmlDecode(match.Groups["of"].Value).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!rows.TryGetValue(of, out var list))
                {
                    rows[of] = list = [];
                }

                list.Add(row);
            }
        }

        return rows;
    }

    static int CountMarks(string html) => CountElement().Count(html);

    // A figure drawn as a count with no mark: a tab's or a chip's figure after a middle dot or in brackets, a badge, and "N of M".
    static IEnumerable<string> Unmarked(string html)
    {
        foreach (Match match in TabOrChip().Matches(html))
        {
            if (!match.Groups["attrs"].Value.Contains("data-count-of", StringComparison.Ordinal) && Plain(match.Groups["text"].Value) is var text && CountWords().IsMatch(text))
            {
                yield return text;
            }
        }

        foreach (Match match in OfWords().Matches(Visible(CountElement().Replace(html, " "))))
        {
            yield return match.Value;
        }
    }

    // The words a page draws that no page should: "not sized" on an order, a plus or minus doubled, NaN, undefined, null, a
    // dollar sign with no figure and a dollar figure of four digits or more without its thousands comma.
    public static IEnumerable<string> Leftovers(string html)
    {
        var text = Visible(html);

        foreach (var (pattern, said) in TokenRules)
        {
            if (pattern.Match(text) is { Success: true } match)
            {
                yield return $"it draws \"{Around(text, match)}\": {said}";
            }
        }
    }

    static readonly (Regex Pattern, string Said)[] TokenRules =
    [
        (new Regex(@"\bnot sized\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "an order left not sized"),
        (new Regex(@"-\+|\+-", RegexOptions.CultureInvariant), "a sign doubled"),
        (new Regex(@"\bNaN\b", RegexOptions.CultureInvariant), "a figure that is not a number"),
        // A value standing where a figure or a word should, and not the word in a sentence, "still undefined" in a report or
        // "the within-night null's" percentile on the Loop page.
        (new Regex(@"(?<![A-Za-z][A-Za-z'’-]*\s)\bundefined\b(?!['’]s)", RegexOptions.CultureInvariant), "a script's undefined"),
        (new Regex(@"(?<![A-Za-z][A-Za-z'’-]*\s)\bnull\b(?!['’]s)", RegexOptions.CultureInvariant), "a value never filled in"),
        (new Regex(@"\$(?![\d(]|\s*\d)", RegexOptions.CultureInvariant), "a dollar sign with no figure"),
        (new Regex(@"\$\d{4,}(?![\d,])", RegexOptions.CultureInvariant), "a dollar figure without its thousands comma"),
    ];

    // The text a reader sees: no style, no script, no tag, entities read.
    public static string Visible(string html) =>
        WebUtility.HtmlDecode(Spaces().Replace(Tags().Replace(Hidden().Replace(html, " "), " "), " "));

    static string Plain(string fragment) => WebUtility.HtmlDecode(Spaces().Replace(Tags().Replace(fragment, " "), " ")).Trim();

    static string Around(string text, Match match)
    {
        var from = Math.Max(0, match.Index - 30);
        var to = Math.Min(text.Length, match.Index + match.Length + 30);

        return text[from..to].Trim();
    }

    static string? Attribute(string attributes, string name) =>
        Regex.Match(attributes, "\\b" + Regex.Escape(name) + "=\"(?<value>[^\"]*)\"", RegexOptions.CultureInvariant) is { Success: true } found
            ? WebUtility.HtmlDecode(found.Groups["value"].Value)
            : null;

    static string OnIndex(string screen, UniverseChoice index) =>
        SiteCopy.Canonical(index == Universes.Large ? screen : screen + "?" + Universes.Query + "=" + index.Word);

    static string IndexOf(string address, string fallback) =>
        Regex.Match(address, Universes.Query + "=(?<word>[0-9]+)", RegexOptions.CultureInvariant) is { Success: true } found
            ? Universes.Of(found.Groups["word"].Value).Name
            : fallback.Length > 0 || !Followed(SiteCopy.PathOf(address)) ? fallback : Universes.Large.Name;

    // The filter, tab, account, version or page a view was drawn under, every key of its address but the index.
    static string FilterOf(string address)
    {
        var cut = address.IndexOf('?', StringComparison.Ordinal);

        return cut < 0
            ? string.Empty
            : string.Join(", ", address[(cut + 1)..].Split('&').Where(pair => !pair.StartsWith(Universes.Query + "=", StringComparison.Ordinal)).Select(Uri.UnescapeDataString));
    }

    // The night a view of an earlier night names, in its path or its query, and none for a view of the newest.
    static string? DatedView(string address)
    {
        if (Newest(address) && !(address.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal) && NightIn().IsMatch(address)))
        {
            return null;
        }

        var keyed = FilterOf(address).Split(", ").FirstOrDefault(pair => NightIn().IsMatch(pair));

        return keyed is not null ? NightIn().Match(keyed).Value : NightIn().Match(SiteCopy.PathOf(address)) is { Success: true } found ? found.Value : null;
    }

    // The kind of dated view an address is: its screen, the first part of its path, with its query's keys less the night's.
    static string DatedFamily(string address)
    {
        var path = SiteCopy.PathOf(address);
        var screen = path.IndexOf('/', 2) is var cut and > 0 ? path[..cut] : path;

        return screen + "?" + string.Join("&", FilterOf(address).Split(", ").Where(pair => !NightIn().IsMatch(pair)));
    }

    [GeneratedRegex("\\d{4}-\\d{2}-\\d{2}", RegexOptions.CultureInvariant)]
    private static partial Regex NightIn();

    // Whether a view is of the newest night, whose states the one read answers: no earlier night's Home, Plans or Reached today.
    static bool Newest(string address) =>
        !address.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal)
        && !address.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal)
        && !address.Contains(SinglePageApp.ReachedDayKey + "=", StringComparison.Ordinal)
        && !address.Contains(JudgeTradesLink.NightKey + "=", StringComparison.Ordinal);

    // A page's name as the findings say it: the screen's own name, with the address after it.
    public static string NameOf(string address)
    {
        var path = SiteCopy.PathOf(address);
        var name = path switch
        {
            SinglePageApp.HomeRoute => "Home",
            SinglePageApp.TonightRoute => "Plans",
            SinglePageApp.ReachedRoute => "Reached today",
            SinglePageApp.PicksRoute => "Past picks",
            SinglePageApp.PaperRoute => "Paper trading",
            SinglePageApp.ResearchedRoute => "Researched",
            SinglePageApp.UniverseRoute => "Universe",
            SinglePageApp.PickerTabRoute => "The AI stock picker",
            SinglePageApp.PickerTradesRoute => "The AI stock picker's trades",
            SinglePageApp.PickerLearnsRoute => "What the AI stock picker learns",
            SinglePageApp.QueueRoute => "Queue",
            SinglePageApp.WatchRoute => "Watch list",
            SinglePageApp.HistoryRoute => "History",
            SinglePageApp.LedgerRoute => "Ledger",
            SinglePageApp.LoopRoute => "Loop",
            SinglePageApp.ReviewRoute => "The review",
            SinglePageApp.CaseRoute => "The case",
            SinglePageApp.MarkingRoute => "Marking",
            _ when path.StartsWith(SinglePageApp.RunRoute, StringComparison.Ordinal) => "Run",
            _ when path.StartsWith(Web.Marks.MarkRenderer.PlanRoute, StringComparison.Ordinal) => "A plan",
            _ when path.StartsWith(SinglePageApp.HomeNightRoute, StringComparison.Ordinal) => "An earlier night's Home",
            _ when path.StartsWith(SinglePageApp.NightRoute, StringComparison.Ordinal) => "An earlier night's Plans",
            _ when path.StartsWith(SinglePageApp.ChartRoute, StringComparison.Ordinal) => "A stock's chart",
            _ when path.StartsWith(SinglePageApp.NameRoute, StringComparison.Ordinal) => "A stock's page",
            _ => "A page",
        };

        return name + " (" + address + ")";
    }

    [GeneratedRegex("<(?<tag>[a-z0-9]+)\\b(?<attrs>[^>]*\\bdata-count-of=\"[^\"]*\"[^>]*)>(?<text>.*?)</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex CountElement();

    [GeneratedRegex("<[a-z0-9]+\\b(?<attrs>[^>]*\\bdata-row-of=\"(?<of>[^\"]*)\"[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex RowMark();

    [GeneratedRegex("<[a-z0-9]+\\b(?<attrs>[^>]*\\bdata-none-of=\"(?<of>[^\"]*)\"[^>]*)>", RegexOptions.CultureInvariant)]
    private static partial Regex NoneMarks();

    [GeneratedRegex("data-state=\"[^\"]+\" data-key=\"", RegexOptions.CultureInvariant)]
    private static partial Regex StateMark();

    [GeneratedRegex("<(?<tag>a|button|span|li)\\b(?<attrs>[^>]*\\b(?:role=\"tab\"|class=\"[^\"]*\\b(?:chip|badge|count|tab)\\b[^\"]*\")[^>]*)>(?<text>.*?)</\\k<tag>>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex TabOrChip();

    [GeneratedRegex("(?:·\\s*\\d[\\d,]*|\\(\\d[\\d,]*\\))\\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CountWords();

    [GeneratedRegex("\\bShowing\\s+(?:\\d[\\d,]*\\s+to\\s+)?\\d[\\d,]*\\s+of\\s+(?:the\\s+)?\\d[\\d,]*\\b", RegexOptions.CultureInvariant)]
    private static partial Regex OfWords();

    [GeneratedRegex("<(?:style|script)\\b.*?</(?:style|script)>|<template\\b.*?</template>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Hidden();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();
}
