using System.Globalization;
using System.Text;

namespace EquityBrief.Web.App;

// One idea of the notebook as the page draws it: the day it was tested or entered, its source, its index where it names one,
// its plain words and its grammar line where the grammar writes it, its edge per $1 risked over 2005 to 2018 and from 2019,
// its verdict and why; a book's edges in points a month against the index's members held equally.
public sealed record NotebookRow(string Day, string Source, string? Index, string Words, string? Line, double? Early, double? Late, string Verdict, string Why)
{
    public string? Family { get; init; }
}

// The notebook for one index: a page of its ideas, newest first, the count of each verdict over all of them, how many of the
// operator's own name no index yet, and the passes on the index by their source.
public sealed record NotebookView(IReadOnlyList<NotebookRow> Rows, IReadOnlyDictionary<string, int> Counts)
{
    public int Total => Counts.Values.Sum();

    public int Page { get; init; } = 1;

    public int Unindexed { get; init; }

    public IReadOnlyDictionary<string, int> PassedBySource { get; init; } = new Dictionary<string, int>();
}

// The notebook on the Improvement loop page: every idea ever tested on the index the page reads, and the operator's own that
// name no index yet, folded under the count of each verdict and what its passes are, twenty a page newest first, each in plain
// words with its grammar line closed beneath, its figures on the years it was chosen on and from 2019, and its verdict and why.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
// see: The notebook opens folded under its counts, its rows paged twenty at a time
public sealed partial class SinglePageApp
{
    public const int NotebookPage = 20;

    // The sources whose passes run by themselves as survivors, the one tester's ideas on an event a setup walks.
    // see: A passed idea registers by itself as its setup's variant where it has room or a variant past its minimum makes room, and queues where none can go
    public static IReadOnlyList<string> SurvivorSources { get; } = ["the researcher", "a search over the long history", "the operator"];

    public const string NotebookLede = "From every source: the monthly run's engines, the searches over the long history, the tests of the buy and sell points and your own ideas, each tested the one way. Nothing is ever deleted from it.";

    public const string NotebookFigures = "Per $1 risked after costs, against the easy alternative: the same plan bought on every stock in the index that day. A ranked group of stocks is in points a month. Each idea is chosen on 2005 to 2018 alone and judged from 2019.";

    // The verdicts in the order the count names them, each in its page's word.
    public static IReadOnlyList<(string Verdict, string Words)> NotebookVerdicts { get; } =
    [
        ("passed", "passed"),
        ("near miss", "near misses"),
        ("failed", "failed"),
        ("waiting", "waiting"),
    ];

    public string NotebookRegion(UniverseChoice chosen, NotebookView view)
    {
        if (view.Total == 0)
        {
            return Cards.Computed("The notebook", $"<p class=\"empty\" data-notebook=\"empty\" data-summary>No idea on the {Escaped(chosen.Name)} is in the notebook yet.</p>", title: "Every idea ever tested", lede: Escaped(NotebookLede), region: "loop-notebook");
        }

        // The passes counted with how many of them are the kind that runs by itself, so the count agrees with the survivors' at
        // a glance.
        // see: The notebook's count of passes says how many of them run by themselves, as the survivors above count them
        var survivors = SurvivorSources.Sum(source => view.PassedBySource.GetValueOrDefault(source));
        var counts = string.Join(", ", NotebookVerdicts.Where(one => view.Counts.GetValueOrDefault(one.Verdict) > 0).Select(one => string.Create(CultureInfo.InvariantCulture, $"{view.Counts[one.Verdict]:N0} {one.Words}")
            + (one.Verdict == "passed" ? string.Create(CultureInfo.InvariantCulture, $" ({(survivors == 0 ? "none" : survivors.ToString("N0", CultureInfo.InvariantCulture))} of them the kind that runs by itself)") : string.Empty)));
        var indexed = view.Total - view.Unindexed;
        var own = view.Unindexed == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" and {view.Unindexed:N0} of your own that name no index yet");
        var pages = Math.Max(1, (view.Total + NotebookPage - 1) / NotebookPage);
        var from = ((view.Page - 1) * NotebookPage) + 1;
        var to = from + view.Rows.Count - 1;
        var html = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"<details class=\"fold notebook-fold\" data-notebook-fold{(view.Page > 1 ? " open" : string.Empty)}><summary><span data-summary data-notebook=\"count\">{indexed:N0} idea{(indexed == 1 ? string.Empty : "s")} on the {Escaped(chosen.Name)}{own}: {counts}.</span></summary><div class=\"fold-b\">"));

        html.Append($"<p class=\"lm-small\" data-notebook=\"passes\">{Escaped(PassesWords(chosen, view.PassedBySource))}</p>");
        html.Append(string.Create(CultureInfo.InvariantCulture, $"<p class=\"lm-small\"><span data-count-of=\"notebook\" data-count=\"{view.Total}\" data-count-shown=\"{view.Rows.Count}\">Showing {(view.Rows.Count == 0 ? 0 : from):N0} to {Math.Max(to, 0):N0} of {view.Total:N0}</span>, newest first, {NotebookPage} a page.</p>"));
        html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table notebook-table\"><thead><tr><th>Tested</th><th>From</th><th>The idea</th><th class=\"r\">2005 to 2018</th><th class=\"r\">From 2019</th><th>Verdict and why</th></tr></thead><tbody>");

        foreach (var row in view.Rows)
        {
            var waiting = row.Verdict == "waiting";

            html.Append(CultureInfo.InvariantCulture, $"<tr data-verdict=\"{Escaped(row.Verdict)}\" data-row-of=\"notebook\"><td data-h=\"Tested\" class=\"num\">{Escaped(DayWords(row.Day))}</td><td data-h=\"From\">{Escaped(SourceWords(row.Source))}</td>");
            html.Append($"<td data-h=\"The idea\">{Escaped(IdeaWords.Plain(IdeaWords.DipKeys(row.Words, row.Index ?? chosen.Code)))}{(row.Line is { } line ? IdeaWords.AsTested(LineCode(line)) : string.Empty)}</td>");
            var book = row.Family == BookFamily;

            html.Append($"<td data-h=\"2005 to 2018\" class=\"r num\">{Escaped(book ? Points(row.Early, waiting) : Edge(row.Early, waiting))}</td><td data-h=\"From 2019\" class=\"r num\">{Escaped(book ? Points(row.Late, waiting) : Edge(row.Late, waiting))}</td>");
            html.Append($"<td data-h=\"Verdict and why\"><b>{Escaped(VerdictWords(row.Verdict))}</b> {Escaped(EquityBrief.Web.Marks.ReaderText.Words(IdeaWords.Why(row.Why)))}</td></tr>");
        }

        html.Append("</tbody></table></div>");
        html.Append(NotebookPager(chosen, view.Page, pages));
        html.Append($"<p class=\"lm-small\">{Escaped(NotebookFigures)}</p></div></details>");

        return Cards.Computed("The notebook", html.ToString(), title: "Every idea ever tested", lede: Escaped(NotebookLede), region: "loop-notebook");
    }

    // What the notebook's passes on the index are: those that run by themselves as survivors, from the researcher, the searches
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
            ? $"None is an idea from the researcher, the searches over the long history or your own, the only passes that run by themselves as survivors, so none runs by itself on the {chosen.Name}."
            : string.Create(CultureInfo.InvariantCulture, $"{survivors:N0} {(survivors == 1 ? "is an idea" : "are ideas")} from the researcher, the searches over the long history or your own, which run by themselves as survivors on the Improvement loop's own page.");

        return passed.Values.Sum() == 0
            ? $"No idea has passed on the {chosen.Name}."
            : string.Create(CultureInfo.InvariantCulture, $"Of the {passed.Values.Sum():N0} passed on the {chosen.Name}, ") + (parts.Count == 0 ? string.Empty : string.Join("; ", parts) + ". ") + runs;
    }

    // The notebook's pager: the page of how many, with the page before and after as links on the same index.
    static string NotebookPager(UniverseChoice chosen, int page, int pages)
    {
        if (pages <= 1)
        {
            return string.Empty;
        }

        string Link(int to, string words, string rel) => to < 1 || to > pages
            ? $"<span class=\"page degraded\" data-page=\"none\" rel=\"{rel}\">{words}</span>"
            : string.Create(CultureInfo.InvariantCulture, $"<a class=\"page\" rel=\"{rel}\" data-page=\"{to}\" href=\"{LoopRoute}?universe={chosen.Word}&amp;part={LoopNotebookPart}&amp;notebook={to}\">{words}</a>");

        return string.Create(CultureInfo.InvariantCulture, $"<nav class=\"notebook-paging\" data-page=\"{page}\" data-pages=\"{pages}\">")
            + Link(page - 1, "previous", "prev")
            + string.Create(CultureInfo.InvariantCulture, $"<span class=\"page-of\">page {page} of {pages}</span>")
            + Link(page + 1, "next", "next")
            + "</nav>";
    }

    public static string SourceWords(string source) => source == "the operator" ? "You" : char.ToUpperInvariant(source[0]) + source[1..];

    public static string VerdictWords(string verdict) => verdict switch
    {
        "near miss" => "Near miss",
        "waiting" => "Waiting",
        _ => char.ToUpperInvariant(verdict[0]) + verdict[1..],
    };

    // An edge per $1 risked, "not yet" on an idea waiting to be tested and a dash where its test reads none.
    // A book's family in the notebook, whose figures are points a month.
    // see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
    public const string BookFamily = "book";

    public static string Points(double? points, bool waiting) =>
        points is { } held ? (held < 0 ? "-" : "+") + Math.Abs(held).ToString("0.00", CultureInfo.InvariantCulture) + " points a month" : waiting ? "not yet" : "-";

    public static string Edge(double? edge, bool waiting) =>
        edge is { } held ? (held < 0 ? "-$" : "+$") + Math.Abs(held).ToString("0.00", CultureInfo.InvariantCulture) : waiting ? "not yet" : "-";

    static string DayWords(string day) =>
        DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : day;
}
