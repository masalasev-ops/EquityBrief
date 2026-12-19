using System.Globalization;
using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Never stuck on the Improvement loop page: since the monthly run before the newest, how many ideas passed, or that none did
// with the three nearest misses, each with what the researcher tried next on its setup; and the researcher's weeks since, those
// that failed counted, beside the day the next runs regardless. Its counts stand as tiles, and each near miss as a chain: what
// was tried and its chance of luck against the bar, what the researcher tried next and why, and the next Sunday.
// see: A month with no idea passed names its nearest misses and what the researcher tried next, and a failed week is counted and never stops the next
public sealed partial class SinglePageApp
{
    public const string StuckLede = "Whether the loop is finding anything. Where no idea has passed since the monthly run before the newest, the ideas that came closest to the bar are named, with what the researcher tried next from each. A week the model answered nothing is asked once more, counted here, and the next week runs regardless.";

    static string PlacedWords(string line) => IdeaWords.OfLine(line);

    public string NeverStuckRegion(StuckView view, int? ideas = null)
    {
        var next = view.NextWeek.ToString("ddd d MMM", CultureInfo.InvariantCulture);

        if (view.Since is not { } since)
        {
            return Cards.Computed("Is it finding anything", Invariant($"<p class=\"empty\" data-stuck=\"none\" data-summary>No monthly run has been stored yet, so there is no month to read. The researcher's next week runs {Escaped(next)}.</p>"), title: "Is the loop finding anything", lede: Escaped(StuckLede), region: "loop-stuck");
        }

        var day = since.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        var html = new StringBuilder(view.Passed > 0
            ? MarkRenderer.CountsInWords(Invariant($"<p data-summary data-stuck=\"passed\">{view.Passed} idea(s) passed since the monthly run of {Escaped(day)}, each running as its setup's variant or queued for a slot.</p>"))
            : Invariant($"<p data-summary data-stuck=\"stuck\">No idea of the kind that runs by itself has passed since the monthly run of {Escaped(day)}.</p>"));

        void Tile(string key, string figure, string label) =>
            html.Append($"<div class=\"cu-tile\" data-tile=\"{key}\"><b class=\"cu-figure\">{Escaped(figure)}</b><span class=\"cu-label\">{Escaped(label)}</span></div>");

        html.Append("<div class=\"cu-tiles\">");

        if (ideas is { } placed)
        {
            Tile("ideas", Number(placed), "ideas this week");
        }

        Tile("misses", Number(view.Misses), "one check short since then");
        Tile("passed", Number(view.Passed), "passed since then, of the kind that runs by itself");
        Tile("since-pass", view.WeeksSincePass is { } weeks ? Number(weeks) : "None yet", view.WeeksSincePass is null ? "no idea of the kind that runs by itself has ever passed on this index" : "weeks since one that runs by itself last passed");

        if (view.Bar is { } bar && bar > 0)
        {
            Tile("bar", ChanceWords.Level(bar), "the bar at the last test, raised by the number tried");
        }

        Tile("failed", Number(view.FailedWeeks), "weeks the model answered nothing");
        html.Append("</div>");

        html.Append(MarkRenderer.CountsInWords(view.FailedWeeks > 0
            ? Invariant($"<p class=\"lm-small\" data-stuck=\"failed\">{view.FailedWeeks} of the researcher's {view.Weeks} week(s) since failed: each was asked once more before it was counted. The next week runs {Escaped(next)} regardless.</p>")
            : Invariant($"<p class=\"lm-small\" data-stuck=\"weeks\">The researcher has run {view.Weeks} week(s) since, none failed. The next week runs {Escaped(next)}.</p>")));

        return Cards.Computed("Is it finding anything", html.ToString(), title: "Is the loop finding anything", lede: Escaped(StuckLede), region: "loop-stuck")
            + (view.Passed == 0 ? NearMissChains(view, next) : string.Empty);
    }

    // Each near miss as a chain: the idea tried and its chance of luck against the bar, what the researcher tried next from it
    // and why, and the next Sunday, each setting a chip of its own and each idea's grammar line kept closed beneath.
    string NearMissChains(StuckView view, string next)
    {
        if (view.Nearest.Count == 0)
        {
            return Cards.Computed("The nearest misses", "<p data-summary data-stuck=\"no-miss\">No idea was one check short since then either.</p>", title: "The nearest misses, and what it tried next", region: "loop-misses");
        }

        var html = new StringBuilder("<p data-summary>Each idea as a chain: what was tried, how far its result was from the bar, and what the researcher tried from it.</p><ol class=\"stuck-misses\">");

        foreach (var (miss, tried) in view.Nearest)
        {
            html.Append(Invariant($"<li class=\"lp-chain\" data-miss=\"{miss.Id}\"{StoredFigures.Mark(StoredFigures.Row(StoredFigures.Notebook, miss.Id.ToString(CultureInfo.InvariantCulture)), ("adjusted", miss.Adjusted))}><div class=\"lp-link\" data-chain=\"tried\"><p class=\"lp-label\">Tried, one check short</p><dl class=\"lp-parts\"><dt>Strategy</dt><dd data-part=\"strategy\">{FamilyTag(miss.Family)} on the {Escaped(IdeaGrammar.IndexWords(miss.Index))}</dd><dt>What it tried</dt><dd data-part=\"tried\">{MarkRenderer.LoopChips(IdeaWords.Chips(IdeaWords.Plain(miss.Words)))}{(miss.Line is { } missed ? IdeaWords.AsTested(LineCode(missed)) : string.Empty)}</dd><dt>The chance its result is luck</dt><dd data-part=\"luck\" data-luck>{ChanceMark.Draw(miss.Adjusted, miss.Bar)}</dd></dl></div><span class=\"lp-arrow\" aria-hidden=\"true\">&rarr;</span>"));
            html.Append(tried is { } idea
                ? Invariant($"<div class=\"lp-link\" data-chain=\"next\" data-next=\"tried\"><p class=\"lp-label\">What the researcher tried next</p><dl class=\"lp-parts\"><dt>What it tried</dt><dd data-part=\"next\">{MarkRenderer.LoopChips(IdeaWords.Chips(PlacedWords(idea.Line)))}{IdeaWords.AsTested(LineCode(idea.Line))}</dd><dt>Why</dt><dd data-part=\"why\" data-why-tried>{ReaderText.AsWritten(Escaped(idea.Reason))}</dd></dl></div>")
                : Invariant($"<div class=\"lp-link\" data-chain=\"next\" data-next=\"waiting\"><p class=\"lp-label\">What the researcher tried next</p><p class=\"lm-small\">Nothing yet.</p></div>"));
            html.Append(Invariant($"<span class=\"lp-arrow\" aria-hidden=\"true\">&rarr;</span><div class=\"lp-link\" data-chain=\"sunday\"><p class=\"lp-label\">Next Sunday</p><p class=\"lm-small\">On {Escaped(next)} the researcher reads {(tried is null ? "it" : "both")} among the strategy's tested ideas and proposes again.</p></div></li>"));
        }

        html.Append("</ol>");

        return Cards.Computed("The nearest misses", html.ToString(), title: "The nearest misses, and what it tried next", region: "loop-misses");
    }
}
