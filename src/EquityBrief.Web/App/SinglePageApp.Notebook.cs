using System.Globalization;
using System.Text;

namespace EquityBrief.Web.App;

// One idea of the notebook as the page draws it: the day it was tested or entered, its source, its index where it names one,
// its plain words and its grammar line where the grammar writes it, its edge per $1 risked over 2005 to 2018 and from 2019,
// its verdict and why; a book's edges in points a month against the index's members held equally.
public sealed record NotebookRow(string Day, string Source, string? Index, string Words, string? Line, double? Early, double? Late, string Verdict, string Why)
{
    public string? Family { get; init; }

    public long Id { get; init; }

    // Its chance of luck and the bar it was held to, none where its test read none.
    public double? Adjusted { get; init; }

    public double? Bar { get; init; }

    // The run that tested it.
    public string? Ran { get; init; }

    // Its result by the strategy it is for and the run that tested it, none for one no test has read.
    public EquityBrief.Web.Marks.PastResult? Past(string index) => Verdict == "waiting" ? null : EquityBrief.Web.Marks.PastResult.Of(Index ?? index, Family ?? "none named", Ran);
}

// What a reader asked the notebook for: words its ideas hold, one verdict, one strategy, one source and the order its rows
// stand in, newest first where none is asked.
public sealed record NotebookAsk(string? Words = null, string? Verdict = null, string? Strategy = null, string? Source = null, string Sort = NotebookAsk.ByDay)
{
    public const string WordsKey = "words";
    public const string VerdictKey = "verdict";
    public const string StrategyKey = "of";
    public const string SourceKey = "from";
    public const string SortKey = "sort";
    public const string PageKey = "page";

    public const string ByDay = "newest";
    public const string ByEarly = "early";
    public const string ByLate = "late";
    public const string ByOdds = "odds";

    public static NotebookAsk Everything { get; } = new();

    public bool Narrowed => Words is not null || Verdict is not null || Strategy is not null || Source is not null;

    // An address's own words for it, a value the page offers none of read as not asked.
    public static NotebookAsk Read(Func<string, string?> query)
    {
        static string? Held(string? value, IEnumerable<string> offered) => value is not null && offered.Contains(value, StringComparer.Ordinal) ? value : null;

        return new NotebookAsk(
            query(WordsKey)?.Trim() is { Length: > 0 } words ? words : null,
            Held(query(VerdictKey), SinglePageApp.NotebookVerdicts.Select(one => one.Verdict)),
            Held(query(StrategyKey), SinglePageApp.NotebookStrategies.Select(one => one.Strategy)),
            Held(query(SourceKey), SinglePageApp.NotebookSources.Select(one => one.Source)),
            Held(query(SortKey), [ByEarly, ByLate, ByOdds]) ?? ByDay);
    }

    // The query of a link asking for it, after the page's own.
    public string Query(int page = 1)
    {
        static string Pair(string key, string? value) => value is null ? string.Empty : "&amp;" + key + "=" + Uri.EscapeDataString(value);

        return Pair(WordsKey, Words) + Pair(VerdictKey, Verdict) + Pair(StrategyKey, Strategy) + Pair(SourceKey, Source)
            + Pair(SortKey, Sort == ByDay ? null : Sort) + Pair(PageKey, page > 1 ? page.ToString(CultureInfo.InvariantCulture) : null);
    }
}

// The notebook for one index: a page of its ideas, newest first, the count of each verdict over all of them, how many of the
// operator's own name no index yet, and the passes on the index by their source.
public sealed record NotebookView(IReadOnlyList<NotebookRow> Rows, IReadOnlyDictionary<string, int> Counts)
{
    // Every row on the index: the ideas, each verdict counted, and the searches that tested no change.
    public int Total => Counts.Values.Sum() + Nothing;

    // How many of the monthly run's searches found nothing better than today's rule, so tested no change, counted apart from the
    // ideas.
    public int Nothing { get; init; }

    public int Page { get; init; } = 1;

    public int Unindexed { get; init; }

    public NotebookAsk Ask { get; init; } = NotebookAsk.Everything;

    // How many of them what the reader asked for leaves, every one where none was asked.
    public int? Matched { get; init; }

    public IReadOnlyDictionary<string, int> PassedBySource { get; init; } = new Dictionary<string, int>();

    // Whether no test has read any idea it holds, so it draws no verdict but a wait.
    public bool Untested => Nothing == 0 && Counts.All(one => one.Key == "waiting" || one.Value == 0);
}

// The notebook's page of the Improvement loop: every idea ever tested on the index the page reads, and the operator's own that
// name no index yet, under what the page is for, the count of each verdict and what its passes are; four questions to start
// with, a search and three choices that read as one sentence; twenty ideas a page, each in plain words with its line as tested
// closed beneath, its strategy, its figures on the years it was chosen on and from 2019, its chance of luck, its verdict and why.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
// see: Every idea ever tested stands open on its own page, its counts first and a search and three choices narrowing it
public sealed partial class SinglePageApp
{
    public const int NotebookPage = 20;

    // The sources whose passes are followed as survivors and could become tests, the one tester's ideas on an event a setup walks.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    public static IReadOnlyList<string> SurvivorSources { get; } = ["the researcher", "a search over the long history", "the operator"];

    public const string NotebookLede = "Every change to a rule that anything has ever suggested, and what the test made of it: the monthly run, the AI researcher, the searches over the long history, the tests of the buy and sell points and your own ideas. Each is tested the one way, on years it was not chosen on. Use it to see what has been tried before trying it again, and which ideas keep coming close. Nothing is ever deleted from it.";

    public const string NotebookFigures = "Per $1 risked after costs, against the easy alternative: the same plan bought on every stock in the index that day. A ranked group of stocks is in points a month. Each idea is chosen on 2005 to 2018 alone and judged from 2019.";

    // The verdicts in the order the count names them, each in its page's word.
    public static IReadOnlyList<(string Verdict, string Words, string Choice)> NotebookVerdicts { get; } =
    [
        ("passed", "passed", "passed: met every check"),
        ("near miss", "came one check short", "came close: one check short"),
        ("failed", "failed", "failed: two or more checks short"),
        ("waiting", "waiting to be tested", "waiting: not tested yet"),
    ];

    // The strategies an idea can be for, as the page's choice offers them: the loop's own, and a ranked group of stocks to hold.
    public static IReadOnlyList<(string Strategy, string Words)> NotebookStrategies { get; } =
        [.. LoopFamilies.Select(family => (family, EquityBrief.Web.Marks.MarkRenderer.FamilyName(family))), (BookFamily, "A ranked group of stocks")];

    public static IReadOnlyList<(string Source, string Words)> NotebookSources { get; } =
    [
        ("the monthly run", "the monthly run"),
        ("the researcher", "the AI researcher"),
        ("a search over the long history", "a search over the long history"),
        ("a plan test", "a test of the buy and sell points"),
        (EquityBrief.Core.Loop.PickerRules.Source, "the AI stock picker"),
        ("the operator", "you"),
    ];

    public string NotebookRegion(UniverseChoice chosen, NotebookView view)
    {
        var title = LoopPages.First(page => page.Part == LoopNotebookPart).Name;

        if (view.Total == 0)
        {
            return Cards.Computed("The notebook", $"<p class=\"empty\" data-notebook=\"empty\" data-summary>{Escaped(OldResults.Or($"No idea on the {chosen.Name} is in the notebook yet."))}</p>", title: title, lede: Escaped(NotebookLede), region: "loop-notebook");
        }

        // The passes counted with how many of them are the kind that could become a test, so the count agrees with the survivors' at
        // a glance.
        // see: The notebook's count of passes says how many of them run by themselves, as the survivors above count them
        var survivors = SurvivorSources.Sum(source => view.PassedBySource.GetValueOrDefault(source));
        var counts = string.Join(", ", NotebookVerdicts.Where(one => view.Counts.GetValueOrDefault(one.Verdict) > 0).Select(one => string.Create(CultureInfo.InvariantCulture, $"{view.Counts[one.Verdict]:N0} {one.Words}")
            + (one.Verdict == "passed" ? string.Create(CultureInfo.InvariantCulture, $" ({(survivors == 0 ? "none" : survivors.ToString("N0", CultureInfo.InvariantCulture))} of them the kind that could become a test)") : string.Empty)));
        var indexed = view.Total - view.Unindexed - view.Nothing;
        var own = view.Unindexed == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" and {view.Unindexed:N0} of your own that name no index yet");
        var nothing = view.Nothing == 0 ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $" Beside them, {view.Nothing:N0} {(view.Nothing == 1 ? "search" : "searches")} of the monthly run found nothing better than today's rule, so tested no change.");
        var matched = view.Matched ?? view.Total;
        var pages = Math.Max(1, (matched + NotebookPage - 1) / NotebookPage);
        var from = ((view.Page - 1) * NotebookPage) + 1;
        var to = from + view.Rows.Count - 1;
        var html = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"<p data-summary data-notebook=\"count\">{indexed:N0} idea{(indexed == 1 ? string.Empty : "s")} on the {Escaped(chosen.Name)}{own}{(counts.Length == 0 ? string.Empty : ": " + counts)}.{nothing}</p>"));

        // With no result to draw it says when new ones come, and nothing of what passed.
        html.Append(view.Untested && OldResults.Waits()
            ? $"<p class=\"lm-small\" data-none-yet>{Escaped(OldResults.Or(string.Empty))}</p>"
            : $"<p class=\"lm-small\" data-notebook=\"passes\">{Escaped(PassesWords(chosen, view.PassedBySource))}</p>");
        html.Append(NotebookQuestions(chosen));
        html.Append(NotebookChoices(view.Ask));
        html.Append(string.Create(CultureInfo.InvariantCulture, $"<p class=\"lm-small\"><span data-count-of=\"notebook\" data-count=\"{matched}\" data-count-shown=\"{view.Rows.Count}\">Showing {(view.Rows.Count == 0 ? 0 : from):N0} to {Math.Max(to, 0):N0} of {matched:N0}</span>, {SortWords(view.Ask.Sort)}, {NotebookPage} a page.{(view.Ask.Narrowed ? $" <a href=\"{NotebookAddress(chosen, NotebookAsk.Everything)}\" data-notebook=\"every\">Show every idea</a>." : string.Empty)}</p>"));

        string Head(string words, string sort, string align = "") => view.Ask.Sort == sort
            ? $"<th{align} aria-sort=\"{(sort == NotebookAsk.ByOdds ? "ascending" : "descending")}\">{words}</th>"
            : $"<th{align}><a href=\"{NotebookAddress(chosen, view.Ask with { Sort = sort })}\" data-sort=\"{sort}\">{words}</a></th>";

        html.Append($"<div class=\"tbl-wrap\"><table class=\"lm-table notebook-table\"><thead><tr>{Head("Tested", NotebookAsk.ByDay)}<th>From</th><th>Strategy</th><th>The idea</th>{Head("2005 to 2018", NotebookAsk.ByEarly, " class=\"r\"")}{Head("From 2019", NotebookAsk.ByLate, " class=\"r\"")}{Head("Chance it is luck", NotebookAsk.ByOdds)}<th>Verdict and why</th></tr></thead>");

        if (view.Rows.Count == 0)
        {
            html.Append("<tbody><tr><td colspan=\"8\" class=\"empty\" data-notebook=\"none-matched\">No idea matches what you asked for.</td></tr></tbody>");
        }

        var rows = new List<(string Key, string Row)>();
        var all = html;

        foreach (var row in view.Rows)
        {
            var waiting = row.Verdict == "waiting";

            html = new StringBuilder();
            html.Append(CultureInfo.InvariantCulture, $"<tr data-verdict=\"{Escaped(row.Verdict)}\" data-row-of=\"notebook\"{row.Past(chosen.Code)?.Attributes}{EquityBrief.Web.Marks.StoredFigures.Mark(EquityBrief.Web.Marks.StoredFigures.Row(EquityBrief.Web.Marks.StoredFigures.Notebook, row.Id.ToString(CultureInfo.InvariantCulture)), ("early_edge", row.Early), ("late_edge", row.Late), ("adjusted", row.Adjusted))}><td data-h=\"Tested\" class=\"num\">{Escaped(DayWords(row.Day))}</td><td data-h=\"From\">{Escaped(SourceWords(row.Source))}</td>");
            html.Append(CultureInfo.InvariantCulture, $"<td data-h=\"Strategy\">{StrategyCell(row)}</td>");
            var idea = Escaped(IdeaWords.Plain(IdeaWords.DipKeys(row.Words, row.Index ?? chosen.Code)));

            // An idea of the operator's that no rule has been written from yet is their own sentence.
            html.Append($"<td data-h=\"The idea\">{(row.Source == "the operator" && row.Line is null ? EquityBrief.Web.Marks.ReaderText.AsWritten(idea) : idea)}{(row.Line is { } line ? IdeaWords.AsTested(LineCode(line)) : string.Empty)}</td>");
            var book = row.Family == BookFamily;

            html.Append($"<td data-h=\"2005 to 2018\" class=\"r num\">{Escaped(book ? Points(row.Early, waiting) : Edge(row.Early, waiting))}</td><td data-h=\"From 2019\" class=\"r num\">{Escaped(book ? Points(row.Late, waiting) : Edge(row.Late, waiting))}</td>");
            html.Append($"<td data-h=\"Chance it is luck\">{(waiting ? "not yet" : row.Bar is { } bar ? EquityBrief.Web.Marks.ChanceMark.Draw(row.Adjusted, bar) : row.Adjusted is { } alone ? EquityBrief.Core.Cards.ChanceWords.Odds(alone) : "-")}</td>");
            html.Append($"<td data-h=\"Verdict and why\"><b>{Escaped(TestedNothing(row) ? "Tested no change" : VerdictWords(row.Verdict))}</b> {Escaped(EquityBrief.Web.Marks.ReaderText.Words(IdeaWords.Why(row.Why)))}</td></tr>");
            rows.Add((GroupWords(row), html.ToString()));
        }

        // The ideas of one page that came from one place for one strategy and reached one verdict stand together with their count,
        // in the order the page is sorted by.
        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        html = all;
        html.Append(EquityBrief.Web.Marks.RepeatedRows.Grouped(rows, 8, (words, count) => Escaped(words) + string.Create(CultureInfo.InvariantCulture, $" <span class=\"group-count\">{count:N0} {(words.EndsWith(SearchesFoundNothing, StringComparison.Ordinal) ? "searches" : "ideas")}</span>")));
        html.Append("</table></div>");
        html.Append(NotebookPager(chosen, view.Ask, view.Page, pages));
        html.Append($"<p class=\"lm-small\">{Escaped(NotebookFigures)}</p>{NotebookColumns}");

        return Cards.Computed("The notebook", html.ToString(), title: title, lede: Escaped(NotebookLede), region: "loop-notebook");
    }

    // Where an idea came from, the strategy it is for and its verdict, as the head of the group it stands in.
    static string GroupWords(NotebookRow row)
    {
        var from = SourceWords(row.Source);
        var strategy = row.Family is not { } family ? "no strategy named"
            : family == BookFamily ? "a ranked group of stocks"
            : EquityBrief.Web.Marks.MarkRenderer.FamilyName(family);

        return char.ToUpperInvariant(from[0]) + from[1..] + ", " + strategy + ": " + (TestedNothing(row) ? SearchesFoundNothing : VerdictWords(row.Verdict));
    }

    // A search of the monthly run that found nothing better than today's rule and so tested no change, which is no idea and stands
    // under no verdict.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    static bool TestedNothing(NotebookRow row) => row.Why == EquityBrief.Core.Loop.IdeaTester.ChoseNothing;

    public const string SearchesFoundNothing = "searches that found nothing better than today's rule";

    static string NotebookAddress(UniverseChoice chosen, NotebookAsk ask, int page = 1) =>
        $"{LoopRoute}?universe={chosen.Word}&amp;part={LoopNotebookPart}{ask.Query(page)}";

    static string SortWords(string sort) => sort switch
    {
        NotebookAsk.ByEarly => "the most made on 2005 to 2018 first",
        NotebookAsk.ByLate => "the most made from 2019 first",
        NotebookAsk.ByOdds => "the least likely to be luck first",
        _ => "newest first",
    };

    // The strategy an idea is for, opening its own page where the loop draws one.
    static string StrategyCell(NotebookRow row) =>
        row.Family is not { } family ? "<span class=\"lm-small\">none named</span>"
        : family == BookFamily || LoopFamilies.Contains(family, StringComparer.Ordinal) ? FamilyTag(family)
        : Escaped(EquityBrief.Web.Marks.MarkRenderer.FamilyName(family));

    // A strategy's name in its own colour, as every page marks it, and a ranked group of stocks, which is no strategy of the
    // loop's and has no colour, in words.
    static string FamilyTag(string family) =>
        family == BookFamily ? "A ranked group of stocks" : EquityBrief.Web.Marks.MarkRenderer.FamilyMark(family);

    // The four questions a reader comes with, each opening the notebook narrowed to its answer.
    static string NotebookQuestions(UniverseChoice chosen)
    {
        string One(string key, NotebookAsk ask, string title, string words) =>
            $"<a class=\"cu-tile nb-ask\" data-question=\"{key}\" href=\"{NotebookAddress(chosen, ask)}\"><b>{title}</b><span>{words}</span></a>";

        return "<h4>Start with a question</h4><div class=\"cu-tiles nb-asks\">"
            + One("passed", new NotebookAsk(Verdict: "passed"), "What passed?", "The ideas that met every check of their test.")
            + One("closest", new NotebookAsk(Verdict: "near miss", Sort: NotebookAsk.ByOdds), "What came closest?", "The ideas one check short, the least likely to be luck first. An idea that keeps coming close may only need more history.")
            + "<a class=\"cu-tile nb-ask\" data-question=\"tried\" data-focus-words href=\"" + NotebookAddress(chosen, NotebookAsk.Everything) + "\"><b>Has this been tried?</b><span>Search the ideas below by a word, such as earnings, volume or stop, before suggesting one.</span></a>"
            + One("own", new NotebookAsk(Source: "the operator"), "Your own ideas", "The ideas you put in, and how each one did.")
            + "</div>";
    }

    // The search and the three choices, read across as one sentence, each kept in the page's address.
    static string NotebookChoices(NotebookAsk ask)
    {
        static string Choice(string key, string lead, string label, string every, string? held, IEnumerable<(string Value, string Words)> offered) =>
            $"<label>{lead} <select data-merge-key=\"{key}\" data-first-page aria-label=\"{label}\"><option value=\"\"{(held is null ? " selected" : string.Empty)}>{every}</option>"
            + string.Concat(offered.Select(one => $"<option value=\"{Escaped(one.Value)}\"{(one.Value == held ? " selected" : string.Empty)}>{Escaped(one.Words)}</option>"))
            + "</select></label>";

        return "<div class=\"nb-choices\"><form data-merge-key=\"" + NotebookAsk.WordsKey + "\" role=\"search\"><input type=\"search\" name=\"" + NotebookAsk.WordsKey + "\" value=\"" + Escaped(ask.Words ?? string.Empty) + "\" aria-label=\"Search the ideas\" placeholder=\"Search, e.g. earnings, volume, stop\"><button type=\"submit\">Search</button></form>"
            + Choice(NotebookAsk.VerdictKey, "Showing", "Verdict", "every verdict", ask.Verdict, NotebookVerdicts.Select(one => (one.Verdict, one.Choice)))
            + Choice(NotebookAsk.StrategyKey, "for", "Strategy", "every strategy", ask.Strategy, NotebookStrategies)
            + Choice(NotebookAsk.SourceKey, "suggested by", "Source", "anyone", ask.Source, NotebookSources)
            + "</div>";
    }

    static readonly string NotebookColumns =
        "<details class=\"guide\" data-columns><summary>What the columns mean</summary>"
        + Cards.Words(
            ("2005 to 2018", "How much more the idea made than the easy alternative on the years it was chosen on."),
            ("From 2019", "How much more it made on the years after them, which it is judged on."),
            ("Chance it is luck", "How likely it is that luck alone gave a result this good, after allowing for every idea tested beside it. Each verdict says the chance it needed."),
            ("Verdict and why", "Passed means every check was met. One check short means one was missed, which the words after it name. Failed means two or more were missed."),
            ("As tested", "The line exactly as the test read it, under each idea in plain words."))
        + "</details>";

    // What the notebook's passes on the index are: those that could become tests, from the researcher, the searches
    // over the long history and the operator, and the rest, the tests of the buy and sell points and the monthly run's changes,
    // which do not.
    public static string PassesWords(UniverseChoice chosen, IReadOnlyDictionary<string, int> passed)
    {
        var survivors = SurvivorSources.Sum(source => passed.GetValueOrDefault(source));
        var plans = passed.GetValueOrDefault("a plan test");
        var monthly = passed.GetValueOrDefault("the monthly run");
        var other = passed.Values.Sum() - survivors - plans - monthly;
        var parts = new List<string>();

        if (plans > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{plans:N0} {(plans == 1 ? "is a test" : "are tests")} of the buy and sell points, which the long view recommends and you decide on"));
        }

        if (monthly > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{monthly:N0} {(monthly == 1 ? "is a change" : "are changes")} from the monthly run, put to you on this page"));
        }

        if (other > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{other:N0} from the AI stock picker's tests"));
        }

        var runs = survivors == 0
            ? $"None is an idea from the researcher, the searches over the long history or your own, the only passes that could become tests, so none waits for your yes on the {chosen.Name}."
            : string.Create(CultureInfo.InvariantCulture, $"{survivors:N0} {(survivors == 1 ? "is an idea" : "are ideas")} from the researcher, the searches over the long history or your own, followed on the Improvement loop's own page and started as {(survivors == 1 ? "a test" : "tests")} only when you say yes.");

        return passed.Values.Sum() == 0
            ? $"No idea has passed on the {chosen.Name}."
            : string.Create(CultureInfo.InvariantCulture, $"Of the {passed.Values.Sum():N0} passed on the {chosen.Name}, ") + (parts.Count == 0 ? string.Empty : string.Join("; ", parts) + ". ") + runs;
    }

    // The notebook's pager: the page of how many, with the page before and after as links on the same index.
    static string NotebookPager(UniverseChoice chosen, NotebookAsk ask, int page, int pages)
    {
        if (pages <= 1)
        {
            return string.Empty;
        }

        string Link(int to, string words, string rel) => to < 1 || to > pages
            ? $"<span class=\"page degraded\" data-page=\"none\" rel=\"{rel}\">{words}</span>"
            : string.Create(CultureInfo.InvariantCulture, $"<a class=\"page\" rel=\"{rel}\" data-page=\"{to}\" href=\"{NotebookAddress(chosen, ask, to)}\">{words}</a>");

        return string.Create(CultureInfo.InvariantCulture, $"<nav class=\"notebook-paging\" data-page=\"{page}\" data-pages=\"{pages}\">")
            + Link(page - 1, "previous", "prev")
            + string.Create(CultureInfo.InvariantCulture, $"<span class=\"page-of\">page {page} of {pages}</span>")
            + Link(page + 1, "next", "next")
            + "</nav>";
    }

    public static string SourceWords(string source) => source == "the operator" ? "You" : char.ToUpperInvariant(source[0]) + source[1..];

    public static string VerdictWords(string verdict) => verdict switch
    {
        "near miss" => EquityBrief.Core.Loop.OneCheckShort.Words,
        "waiting" => "Waiting",
        _ => char.ToUpperInvariant(verdict[0]) + verdict[1..],
    };

    // An edge per $1 risked, "not yet" on an idea waiting to be tested and a dash where its test reads none.
    // A book's family in the notebook, whose figures are points a month.
    // see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
    public const string BookFamily = "book";

    public static string Points(double? points, bool waiting) =>
        points is { } held ? Core.SignedFigure.Of(held, "0.00") + " points a month" : waiting ? "not yet" : "-";

    public static string Edge(double? edge, bool waiting) =>
        edge is { } held ? Core.SignedFigure.Of(held, Core.SignedFigure.Cents) : waiting ? "not yet" : "-";

    static string DayWords(string day) =>
        DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : day;
}
