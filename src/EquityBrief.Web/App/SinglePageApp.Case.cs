using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One answer of the local model's over a case's figures: the case for, the case against, the model that wrote them and the
// day it did.
public sealed record CaseWordsLine(string For, string Against, string Model, DateOnly Written);

// A variant's words: the newest answer, and the earlier ones kept as the case's history, newest first.
public sealed record CaseWordsView(CaseWordsLine Newest, IReadOnlyList<CaseWordsLine> Earlier);

// The decision on selling at the take-profit during the day: each account's long test and paper records, the operator's newest
// word, and whether a press counts today.
public sealed record TakeProfitEntryView(IReadOnlyList<TakeProfitAccount> Accounts, TakeProfitWord? Word, bool CanBeDecided)
{
    // Each account's stops tested another way beside it.
    public IReadOnlyList<StopAccount> Stops { get; init; } = [];
}

// The case for promotion's page: the night it is read for, whether every change of a strategy is refused, every
// running revision with its variants, the ideas the monthly runs have tested to date with those that passed, and the local
// model's words over each stored case by its variant, and from 24.23 each Promote pressed with its state.
public sealed record PromotionPageView(DateOnly? Night, bool Refused, IReadOnlyList<PromotionRowView> Rows, int Tested, int Passed, IReadOnlyDictionary<string, CaseWordsView>? Words = null, IReadOnlyList<EquityBrief.Core.Paper.PromotionState>? Promotions = null)
{
    // What the decision due at the monthly run is read from, none given drawing every account as not tested and not trading.
    public TakeProfitEntryView TakeProfit { get; init; } = new([], null, false);

    // Whether the rows are read without the news check while the running revisions' accounts trade with it, which the page says.
    public bool NewsUnread { get; init; }

    // The night a press waiting now runs from: the session after the newest night, named again each time the page is read.
    public DateOnly? NextNight => Night is { } night ? EquityBrief.Core.Paper.PromotionSwaps.NextNight(night) : null;

    public IReadOnlyList<PromotionCaseView> Cases => [.. Rows.SelectMany(row => row.Variants).Where(one => one.Conditions.Meets)];

    // The variants nearest to meeting the rule, the three nearest, more conditions met first, then the share of the count
    // held, then the lead over the same nights.
    public IReadOnlyList<PromotionCaseView> Nearest =>
    [
        .. Rows.SelectMany(row => row.Variants)
            .Where(one => !one.Conditions.Meets)
            .OrderByDescending(one => PromotionRule.Nearness(one.Book, one.Conditions, one.Same, one.RunningSame))
            .Take(3),
    ];
}

// The case for promotion, under the Improvement loop. For each variant meeting the rule a case read in two minutes: what
// changes, the figures over the same nights and over the long history, what its picks looked like, the case for and the case
// against, its counted part code's, and what would change on Tonight's cards, with Promote and Keep, a press refused while
// every change of a strategy is. Under the cases every running revision against its variants over the same nights, a book's own
// exit beside it; and with no case why none stands and the nearest misses.
// see: A background version replaces a live rule at a monthly run only where it beat it over the same nights and over the long history and closed 50 trades or a book's 12 months
// see: The Improvement loop names a setup's revision and its variants in Paper trading's words
public sealed partial class SinglePageApp
{
    public const string CaseRoute = "#/loop/case";

    public const string CasePostRoute = "/loop/promote/";

    public const string CaseName = "The case for promotion";

    public const string CaseLede = "A variant can become its setup's running revision only where it beat that revision over the same nights and over the long history, and closed 50 trades, or 12 months for a book. You decide; nothing changes without your click.";

    // What stands in place of a press while every change of a strategy is refused: once above the buttons, and beside each of them.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    public static string RefusedNote =>
        "<p class=\"lm-refused\" data-changes=\"refused\"><b>No press here changes a strategy.</b> "
        + Escaped(char.ToUpperInvariant(Core.Candidates.RuleFreezeDates.ChangeRefused[0]) + Core.Candidates.RuleFreezeDates.ChangeRefused[1..])
        + ". The buttons are drawn, and a press is refused.</p>";

    public const string RefusedAsSaid = "Refused, as said above.";

    // The case for and the case against in code's own words, until the local model's are written; each holds no figure.
    public const string CodeFor = "It did better than the running revision over the same nights, and over the later years of the long history it was not chosen on.";

    public const string CodeAgainst = "Its lead was measured over few nights and could still be luck: a run of bad weeks would close it.";

    public const string CodeWords = "In code's words. The local model's words take their place once written, and may hold no figure and no name.";

    // The page under the loop's frame, its revisions and their variants those of the index the bar reads; a caller naming none
    // reads every index.
    public string CaseRegion(PromotionPageView view, UniverseChoice? reading = null, string selector = "", LoopFrame? frame = null)
    {
        var region = new StringBuilder("<section class=\"case-page\">");

        region.Append(Cards.Masthead(CaseName, $"<span class=\"m-screen\">{CaseName}</span>", view.Night is { } night ? "Computed for " + Cards.Day(night) : "No night stored yet"));
        region.Append(selector);
        region.Append(LoopTop(reading ?? Universes.Large, LoopCaseTab, frame ?? new LoopFrame([], [])));
        region.Append(reading is { } index && view.Night is { } on ? MarkRenderer.NewSettingsLine(index.Code, on) : string.Empty);

        // Said on the first card with buttons alone.
        var refused = view.Refused ? RefusedNote : string.Empty;

        // The decision due at the monthly run stands first, until it is decided.
        // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
        region.Append(Cards.Computed(
            "Improvement loop · " + CaseName,
            TakeProfitDueBody(view.Rows, view.TakeProfit, view.Night),
            title: Escaped(EquityBrief.Core.Paper.TakeProfitDue.Title),
            lede: Escaped(TakeProfitDueLede(view.Night ?? DateOnly.MaxValue)),
            region: "take-profit-due",
            id: "take-profit-due"));

        if (PromotionsRegion(view) is { Length: > 0 } promotions)
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + CaseName,
                promotions,
                title: "Your presses",
                lede: "A promotion is written by the night's own build at its start, so it runs from the next night that runs; until then it can be undone.",
                region: "case-presses"));
        }

        foreach (var one in view.Cases)
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + CaseName,
                refused + CaseBody(one, view),
                title: Escaped(CaseTitle(one)),
                lede: Escaped(CaseLede),
                region: "case",
                id: "case-" + one.Index + "-" + one.Family));
            refused = string.Empty;
        }

        if (view.Cases.Count == 0)
        {
            region.Append(Cards.Computed(
                "Improvement loop · " + CaseName,
                refused + NoCase(view),
                title: "No variant meets the rule",
                lede: Escaped(CaseLede),
                region: "case-none"));
        }

        region.Append(Cards.Computed(
            "Improvement loop · " + CaseName,
            string.Concat(view.Rows.Where(row => reading is null || row.Index == reading.Code).GroupBy(row => row.IndexName).Select(index => RevisionsTable(index.Key, [.. index]))),
            title: "Every running revision against its variants, over the same nights",
            lede: "Each variant is read from its own first night, or from 15 Nov 2026 where it started then, beside the running revision over the same nights. " + (view.NewsUnread ? MarkRenderer.BothUnread + " " : string.Empty) + "The index is the one chosen at the top of the page.",
            region: "case-table"));
        region.Append("</section>");

        return region.ToString();
    }

    // From 24.23 each Promote pressed and not undone: waiting, with the night it runs from and Undo; or applied, with the
    // revision it made and Undo, which swaps it back from the next night; a promotion undone before it ran is drawn as undone.
    // see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record
    public static string PromotionsRegion(PromotionPageView view)
    {
        if (view.Promotions is not { Count: > 0 } states || view.NextNight is not { } next)
        {
            return string.Empty;
        }

        var html = new StringBuilder("<ul class=\"lm-presses\">");

        foreach (var state in states.OrderByDescending(one => one.Press.Id))
        {
            var named = $"{MarkRenderer.FamilyName(state.Press.Family)}, {EquityBrief.Core.Candidates.OwnStepCandidate.NameOf(state.Press.Index)}";
            var line = state switch
            {
                { UndoneBy: not null, Answer: null or { Applied: false } } => PromotionSwaps.UndoWaiting(next),
                { UndoneBy: not null } => PromotionSwaps.UndoApplied(next),
                { Answer: { Applied: true, Revision: { } revision } answer } => PromotionSwaps.Applied(revision, revision - 1, answer.Night),
                { Answer: { } refused } => refused.Words,
                _ => PromotionSwaps.Waiting(WaitingRevision(view, state), next),
            };
            var undo = state.UndoneBy is null && (state.Answer is null || state.Answer.Applied)
                ? $"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(CasePostRoute + Uri.EscapeDataString(state.Press.Index) + "/" + Uri.EscapeDataString(state.Press.Family))}\" data-loop-key=\"press|{state.Press.Id.ToString(CultureInfo.InvariantCulture)}\"><input type=\"hidden\" name=\"variant\" value=\"{Escaped(state.Press.Variant)}\"><input type=\"hidden\" name=\"press\" value=\"undo\"><input type=\"hidden\" name=\"undoes\" value=\"{state.Press.Id.ToString(CultureInfo.InvariantCulture)}\"><button type=\"submit\" class=\"btn-2\">Undo</button></form>"
                : string.Empty;

            html.Append($"<li data-press=\"{state.Press.Id.ToString(CultureInfo.InvariantCulture)}\"><b>{Escaped(named)}</b>: {Escaped(line)}{undo}<p class=\"loop-said\" aria-live=\"polite\"></p></li>");
        }

        return html.Append("</ul>").ToString();
    }

    // The revision a waiting press would make: the one after its variant's running revision, read off the rows drawn.
    static int WaitingRevision(PromotionPageView view, PromotionState state) =>
        (view.Rows.FirstOrDefault(row => row.Index == state.Press.Index && row.Family == state.Press.Family)?.Revision ?? 0) + 1;

    public static string CaseTitle(PromotionCaseView one) =>
        $"{MarkRenderer.FamilyName(one.Family)}, {one.IndexName}: the variant '{Lowered(one.VariantName)}' against {RevisionView.Named(one.Revision).ToLowerInvariant()}";

    static string CaseBody(PromotionCaseView one, PromotionPageView view)
    {
        var html = new StringBuilder("<div class=\"lm-case\">");
        var revision = RevisionView.Named(one.Revision).ToLowerInvariant();

        html.Append($"<div data-part=\"changes\"><h4>What changes</h4><p>{Escaped(string.Join(" ", one.Changes.Select(Sentence)))} Everything else stays as {revision} has it.</p></div>");
        html.Append("<div class=\"lm-wide\" data-part=\"figures\"><h4>The figures</h4>");
        html.Append($"<div class=\"tbl-wrap\"><table class=\"lm-table lm-narrow\"><thead><tr><th></th><th class=\"r\">The variant</th><th class=\"r\">{Escaped(RevisionView.Named(one.Revision))}, running since {Day(one.RevisionFrom)}</th></tr></thead><tbody>");
        html.Append($"<tr data-row=\"same\"><td>Same nights since {Day(one.Same.From)}, {(one.Book ? "what its holdings made, in points a month" : "what each trade made per $1 risked")}</td><td class=\"r num\" data-h=\"The variant\">{Escaped(Record(one.Book, one.Same))}</td><td class=\"r num\" data-h=\"{Escaped(RevisionView.Named(one.Revision))}\">{Escaped(Record(one.Book, one.RunningSame))}</td></tr>");
        html.Append($"<tr data-row=\"long\"{LongRead(one)?.Attributes}><td>Long history, chosen on 2005 to 2018, judged from 2019, how much more or less it made than {LeadWords.Stocks(one.Family)}{(LongTestLine(one) is { } test ? $"<br><small data-part=\"long-test\">{Escaped(test)}</small>" : string.Empty)}</td><td class=\"r num\" data-h=\"The variant\">{Escaped(LongFigure(one.Book, one.Long))}</td><td class=\"r num\" data-h=\"{Escaped(RevisionView.Named(one.Revision))}\">{Escaped(LongFigure(one.Book, one.RunningLong))}</td></tr>");
        html.Append($"</tbody></table></div><p class=\"lm-small\" data-part=\"conditions\">{Escaped(ConditionsLine(one))}</p>{MarkRenderer.LeftOutLine(one.LeftOut)}</div>");
        html.Append($"<div data-part=\"picks\"><h4>What its picks looked like</h4><p>{Escaped(PicksLine(one))}</p></div>");
        var words = view.Words is not null && view.Words.TryGetValue(CaseKey(one.Index, one.Family, one.Variant), out var written) ? written : null;

        html.Append($"<div data-part=\"for\"><h4>The case for</h4>{Quote(words?.Newest.For, CodeFor, words?.Newest)}</div>");
        html.Append($"<div data-part=\"against\"><h4>The case against</h4><p data-counted><b>Counted by code:</b> {Escaped(CountedAgainst(one, view.Tested, view.Passed))}</p>{Quote(words?.Newest.Against, CodeAgainst, words?.Newest)}</div>");

        if (words is { Earlier.Count: > 0 })
        {
            html.Append("<details class=\"lm-small\" data-part=\"earlier-words\"><summary>Earlier words, over the figures of an earlier monthly run</summary><ul>");

            foreach (var earlier in words.Earlier)
            {
                html.Append($"<li>{Escaped(Written(earlier))}: for, {ReaderText.AsWritten(Escaped(earlier.For))} Against, {ReaderText.AsWritten(Escaped(earlier.Against))}</li>");
            }

            html.Append("</ul></details>");
        }
        html.Append($"<div data-part=\"tonight\"><h4>What would change on tonight's cards</h4><p>{Escaped(TonightLine(one))}</p></div>");
        html.Append("</div>");

        var disabled = view.Refused ? " disabled" : string.Empty;
        var action = $"{CasePostRoute}{Uri.EscapeDataString(one.Index)}/{Uri.EscapeDataString(one.Family)}";
        var key = "case|" + one.Index + "|" + one.Family;

        html.Append($"<div class=\"loop-decision\" data-loop-key=\"{Escaped(key)}\"><div class=\"lm-buttons\">");

        // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
        if (one.LeftOut is not null)
        {
            html.Append($"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\"><input type=\"hidden\" name=\"variant\" value=\"{Escaped(one.Variant)}\"><input type=\"hidden\" name=\"press\" value=\"promote\"><button type=\"submit\"{disabled}>Promote</button></form>");
        }

        html.Append($"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\"><input type=\"hidden\" name=\"variant\" value=\"{Escaped(one.Variant)}\"><input type=\"hidden\" name=\"press\" value=\"keep\"><button type=\"submit\" class=\"btn-2\"{disabled}>Keep {Escaped(revision)}</button></form>");
        html.Append($"</div><p class=\"lm-small\"{(one.LeftOut is null ? " data-decision=\"counts-refused\"" : string.Empty)}>{Escaped(one.LeftOut is null ? $"Promote is not offered. {EquityBrief.Core.Loop.LeftOutCounts.CountsThem}." : (view.Refused ? RefusedAsSaid + " " : string.Empty) + PromoteLine(one.Revision))}</p><p class=\"loop-said\" aria-live=\"polite\"></p></div>");

        return html.ToString();
    }

    // The long test a case reads its figures over past years from; none where none has judged the variant.
    static PastResult? LongRead(PromotionCaseView one) =>
        one.Long?.Figure is null && one.RunningLong?.Figure is null ? null : PastResult.Of(one.Index, one.Family, one.LongTestRun ?? one.Long?.Run ?? one.RunningLong?.Run);

    // The same where whether a variant meets the rule was settled by that test: it had enough trades and led over the same nights.
    static PastResult? SettledByTheLong(PromotionCaseView one) => one.Conditions is { Enough: true, SameNights: true } ? LongRead(one) : null;

    // The key a case's words are read under: its index, its setup and its variant.
    public static string CaseKey(string index, string family, string variant) => index + "|" + family + "|" + variant;

    // A case's words as the page draws them: the local model's with the day it wrote them and the model, or code's own
    // sentence where none is written.
    static string Quote(string? model, string code, CaseWordsLine? line) =>
        model is { } said && line is { } by
            ? $"<p class=\"ai-quote\" data-words=\"model\">{ReaderText.AsWritten(Escaped(said))}<small>{Escaped(Written(by))}</small></p>"
            : $"<p class=\"ai-quote\" data-words=\"code\">{Escaped(code)}<small>{Escaped(CodeWords)}</small></p>";

    public static string Written(CaseWordsLine line) => $"Written on {Day(line.Written)} by {line.Model}";

    // Which long test the long history's figures come from: its month, and the day its run started where the run's name
    // carries it, none where no long test judged the variant.
    public static string? LongTestLine(PromotionCaseView one)
    {
        if (one.LongTestMonth is not { } month
            || !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
        {
            return null;
        }

        var stamp = one.LongTestRun?.Split('-')[^1];
        var ran = stamp is { Length: >= 8 } && DateOnly.TryParseExact(stamp[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? $", run on {Day(day)}" : string.Empty;

        return $"From the long test of {first.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}{ran}";
    }

    public static string PromoteLine(int revision) =>
        $"This variant becomes {RevisionView.Named(revision + 1).ToLowerInvariant()}; {RevisionView.Named(revision).ToLowerInvariant()} runs on as a variant, each keeping its own record.";

    // Each condition met or not, the count with it.
    public static string ConditionsLine(PromotionCaseView one)
    {
        var revision = RevisionView.Named(one.Revision).ToLowerInvariant();
        var count = one.Book
            ? $"{PromotionRule.Months} months, {Yes(one.Conditions.Enough)}, {one.Same.Months}"
            : $"{PromotionRule.Trades} closed trades, {Yes(one.Conditions.Enough)}, {one.Same.Closed}";

        return $"Each condition: beat {revision} over the same nights, {Yes(one.Conditions.SameNights)}; over the long history, {(LongTestLeftOut(one) ? OldResults.NoneYet : Yes(one.Conditions.LongHistory))}; {count}.";
    }

    // Whether a variant or the revision it is read against has no long test to read because the old ones are left out.
    static bool LongTestLeftOut(PromotionCaseView one) => (one.Long?.Figure is null || one.RunningLong?.Figure is null) && OldResults.Waits();

    public static string PicksLine(PromotionCaseView one)
    {
        var nights = Math.Max(1, one.Sessions);
        var own = one.Same.Listed * 1.0 / nights;
        var ran = one.RunningSame.Listed * 1.0 / nights;
        var more = own < ran ? "Fewer" : own > ran ? "More" : "As many";
        var revision = RevisionView.Named(one.Revision).ToLowerInvariant();

        return string.Create(CultureInfo.InvariantCulture, $"{more} picks, {own:0.0} a night against {ran:0.0} over the same {nights} nights. {one.Shared} of its {one.Same.Listed} picks were {revision}'s picks too.");
    }

    public static string CountedAgainst(PromotionCaseView one, int tested, int passed)
    {
        var past = one.Book ? $"{one.Same.Months - PromotionRule.Months} months past the {PromotionRule.Months}" : $"{one.Same.Closed - PromotionRule.Trades} trades past the {PromotionRule.Trades}";

        return string.Create(CultureInfo.InvariantCulture, $"{tested:#,0} ideas tested to date, {passed:#,0} passed. The chance that an idea with no edge passes is {Core.Cards.ChanceWords.Odds(LoopGate.Bar, LoopGate.Bar)}, the bar each is held to, so luck alone would pass about {PromotionRule.LuckyPasses(tested):0.0} of them. It is {past}.");
    }

    // The stocks the variant would keep of the running revision's picks tonight, those it would leave out and those it would add.
    public static string TonightLine(PromotionCaseView one)
    {
        var revision = RevisionView.Named(one.Revision).ToLowerInvariant();
        var kept = one.RunningTonight.Where(ticker => one.Tonight.Contains(ticker, StringComparer.Ordinal)).ToArray();
        var left = one.RunningTonight.Where(ticker => !one.Tonight.Contains(ticker, StringComparer.Ordinal)).ToArray();
        var added = one.Tonight.Where(ticker => !one.RunningTonight.Contains(ticker, StringComparer.Ordinal)).ToArray();

        if (one.RunningTonight.Count == 0 && one.Tonight.Count == 0)
        {
            return "Neither picked a stock tonight, so tonight's cards would read the same.";
        }

        var said = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"Tonight it would have kept {kept.Length} of {revision}'s {one.RunningTonight.Count} pick{(one.RunningTonight.Count == 1 ? string.Empty : "s")}"));

        said.Append(kept.Length > 0 ? ", " + string.Join(", ", kept) : string.Empty);
        said.Append(left.Length > 0 ? ", and left out " + string.Join(", ", left) : string.Empty);
        said.Append(added.Length > 0 ? ", and added " + string.Join(", ", added) : string.Empty);
        said.Append('.');

        return said.ToString();
    }

    static string NoCase(PromotionPageView view)
    {
        var nearest = view.Nearest;
        var html = new StringBuilder();

        html.Append(nearest.Count == 0
            ? "<p class=\"lm-p\" data-none=\"no-variant\">No variant meets the rule this month, and no variant runs beside a running revision to come near it.</p>"
            : $"<p class=\"lm-p\" data-none=\"nearest\">No variant meets the rule this month. The nearest {(nearest.Count == 1 ? "is" : nearest.Count.ToString(CultureInfo.InvariantCulture) + " are")}:</p>");

        if (nearest.Count > 0)
        {
            html.Append("<ol class=\"lm-p\" data-nearest>");

            foreach (var one in nearest)
            {
                html.Append($"<li data-index=\"{Escaped(one.Index)}\" data-family=\"{Escaped(one.Family)}\">{Escaped(NearLine(one))} <button type=\"button\" class=\"btn-2\" disabled data-promote=\"refused\">Promote</button> <span class=\"lm-small\">{Escaped(NotYetPromoted(view))}</span></li>");
            }

            html.Append("</ol>");
        }

        return html.ToString();
    }

    // Why a variant that does not meet the rule cannot be promoted, its button drawn and refused.
    static string NotYetPromoted(PromotionPageView view) => view.Refused ? RefusedAsSaid : "Refused until it meets the rule.";

    // A near miss in the operator's words: the setup, the index, the variant of its revision and its change, its count and
    // whether it is ahead over the same nights.
    public static string NearLine(PromotionCaseView one)
    {
        var revision = RevisionView.Named(one.Revision).ToLowerInvariant();
        var count = one.Book ? $"{one.Same.Months} of its {PromotionRule.Months} months" : $"{one.Same.Closed} of its {PromotionRule.Trades} trades closed";
        var ahead = one.Conditions.SameNights ? $"ahead of {revision} over the same nights" : $"not ahead of {revision} over the same nights";

        return $"{MarkRenderer.FamilyName(one.Family)}, {one.IndexName}, variant of {revision}: {Lowered(one.VariantName)}, {count}, {ahead}.";
    }

    static string RevisionsTable(string index, IReadOnlyList<PromotionRowView> rows)
    {
        var html = new StringBuilder($"<h3 class=\"lm-h\">{Escaped(index)}</h3><div class=\"tbl-wrap\"><table class=\"lm-table\" data-index=\"{Escaped(index)}\"><thead><tr><th>Setup</th><th>Running revision</th><th>Its best variant</th><th>Meets the rule?</th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            var best = row.Variants.OrderByDescending(one => one.Conditions.Meets).ThenByDescending(one => PromotionRule.Nearness(one.Book, one.Conditions, one.Same, one.RunningSame)).FirstOrDefault();
            var running = row.Revision is { } number && row.RevisionFrom is { } from
                ? $"{RevisionView.Named(number)}, running since {Day(from)}: {(row.Running is { } record ? Record(row.Book, record) : "none yet")}{LeavingOut(row.LeftOut)}"
                : "No registered revision";

            html.Append($"<tr data-family=\"{Escaped(row.Family)}\"><td data-h=\"Setup\">{Escaped(MarkRenderer.FamilyName(row.Family))}</td><td data-h=\"Running revision\">{Escaped(running)}</td>");
            html.Append(best is null
                ? "<td data-h=\"Its best variant\">No variant runs beside it</td><td data-h=\"Meets the rule?\">No variant to read</td></tr>"
                : $"<td data-h=\"Its best variant\">{Escaped(VariantWords(best))}: {Escaped(Record(best.Book, best.Same))}</td>{MeetsCell(best)}</tr>");

            // Under the best variant every other one, each on a row of its own with its count, the one from a change the monthly run
            // passed named as such; none is folded away.
            // see: The case page draws every variant of each running revision on a row of its own and folds none
            foreach (var passed in row.Variants.Where(one => !ReferenceEquals(one, best)).OrderByDescending(one => one.Passed is not null).ThenByDescending(one => PromotionRule.Nearness(one.Book, one.Conditions, one.Same, one.RunningSame)))
            {
                html.Append($"<tr data-family=\"{Escaped(row.Family)}\" data-variant=\"{Escaped(passed.Variant)}\"{(passed.Passed is null ? string.Empty : " data-passed-variant")}><td data-h=\"Setup\"></td><td data-h=\"Running revision\"></td><td data-h=\"Its best variant\">{Escaped(VariantWords(passed))}: {Escaped(Record(passed.Book, passed.Same))}</td>{MeetsCell(passed)}</tr>");
            }

            if (row.OwnExit is { } own)
            {
                html.Append(string.Create(CultureInfo.InvariantCulture, $"<tr data-family=\"{Escaped(row.Family)}\" data-own-exit><td data-h=\"Setup\">{Escaped(MarkRenderer.FamilyName(row.Family))}, sold the old way</td><td colspan=\"3\" data-h=\"What it is\">{Escaped(OwnExitWords(own))}</td></tr>"));
            }
        }

        html.Append("</tbody></table></div>");

        return html.ToString();
    }

    static string MeetsCell(PromotionCaseView one) =>
        $"<td data-h=\"Meets the rule?\" data-meets=\"{(one.Conditions.Meets ? "yes" : "no")}\"{SettledByTheLong(one)?.Attributes}>{Escaped(Meets(one))}</td>";

    // A variant's name, and for one from a change the monthly run passed, that it is that change.
    public static string VariantWords(PromotionCaseView one) =>
        one.Passed is { } pass
            ? $"{one.VariantName}, the change that passed{(pass.Tested is { } day ? " in " + day.ToString("MMMM yyyy", CultureInfo.InvariantCulture) : string.Empty)}"
            : one.VariantName;

    // A book's own exit in one sentence: what it is, its one figure and what that figure is read against.
    public static string OwnExitWords((double Own, double Book) own) =>
        $"Sold the old way, with no stop and no take-profit, the book's holdings would have made {Points(own.Own)} against {Points(own.Book)} as the book trades now, over the same nights. It is a record kept beside the book, not a variant, and it is brought to you after its first {PromotionRule.Months.ToString(CultureInfo.InvariantCulture)} months if it leads.";

    // Whether a variant meets the rule, and where not the first condition it falls short of.
    public static string Meets(PromotionCaseView one) =>
        one.Conditions.Meets ? "Yes. Its case is above."
        : !one.Conditions.Enough ? (one.Book ? $"Not yet: {one.Same.Months} of {PromotionRule.Months} months." : $"Not yet: {one.Same.Closed} of {PromotionRule.Trades} trades.")
        : !one.Conditions.SameNights ? "Not yet: not ahead over the same nights."
        : LongTestLeftOut(one) ? $"Not yet: {OldResults.NoneYet} over the long history."
        : "Not yet: not ahead over the long history.";

    public static string Record(bool book, PromotionRecord record) =>
        record.Figure is not { } figure
            ? (book ? "none yet" : $"none yet, {record.Closed} closed")
            : book && record.Months == 0 ? FirstMonth(figure)
            : book ? string.Create(CultureInfo.InvariantCulture, $"{Points(figure)} over {record.Months} month{(record.Months == 1 ? string.Empty : "s")}")
            : string.Create(CultureInfo.InvariantCulture, $"{Signed(figure)} over {record.Closed} closed");

    // What its result leaves out of the trades its account closed, so that its count and the one Accounts gives add up.
    public static string LeavingOut(int trades) => trades switch
    {
        0 => string.Empty,
        1 => ", leaving out 1 more it bought of a stock it already held",
        _ => FormattableString.Invariant($", leaving out {trades} more it bought of stocks it already held"),
    };

    // What the decision due at the monthly run is, said over its entry.
    public static string TakeProfitDueLede(DateOnly night) => "Today every account sells after a close at or above its take-profit. " + Core.Paper.HowItSells.EveryAccount(night) + " At the run of 6 Feb 2027 you decide whether every account, the AI stock picker's among them, sells at the take-profit during the day instead, as a sell order at a broker would. Beside each running revision stand its long test and its paper record both ways. A day whose range held both the stop and the take-profit counts as the stop, and the stop itself still sells after a close.";

    public const string TakeProfitPostRoute = "/loop/take-profit";

    // What a paper variant's record is read with, so neither is read as the whole of its account's.
    public const string TakeProfitPaperReads = "Both long test columns are read over the same picks: how much more or less they made than the stocks named beside them, after what each trade would have cost. Selling after a close is the long test's own record. The paper figures are what the trades made themselves, before costs, over the trades listed since the variant started, its account's beside it. A book's variant buys a stock again only when its book does, and the AI stock picker has no long test because its picks begin in November 2026.";

    // Each index's accounts, its running revisions and the AI stock picker: each one's long test and paper record selling after a
    // close, beside selling at the take-profit during the day; then the one control that decides it for every account.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    public static string TakeProfitDueBody(IReadOnlyList<PromotionRowView> rows, TakeProfitEntryView? entry = null, DateOnly? night = null)
    {
        var read = entry ?? new TakeProfitEntryView([], null, false);
        var on = night ?? DateOnly.MaxValue;
        var html = new StringBuilder();

        TakeProfitAccount AccountOf(string index, string account) =>
            read.Accounts.FirstOrDefault(one => one.Index == index && one.Account == account) ?? new TakeProfitAccount(index, account, [], [], null);

        foreach (var index in rows.Where(row => row.Revision is not null).GroupBy(row => (row.Index, row.IndexName)))
        {
            html.Append($"<h3 class=\"lm-h\">{Escaped(index.Key.IndexName)}</h3><div class=\"tbl-wrap\"><table class=\"lm-table tp-due\" data-index=\"{Escaped(index.Key.IndexName)}\"><thead><tr><th>Setup</th><th>Running revision</th>{Meanings.Short("Long test, after a close", "Long test, selling after a close")}{Meanings.Short("Paper record, after a close", "Paper record, selling after a close")}{Meanings.Short("Long test, during the day", "Long test, selling during the day")}{Meanings.Short("Paper record, during the day", "Paper record, selling during the day")}</tr></thead><tbody>");

            foreach (var row in index)
            {
                var account = AccountOf(row.Index, row.Family);

                var untested = account.Long.Count + account.Recent.Count == 0;
                var past = LongTested(row, account);

                html.Append($"<tr data-family=\"{Escaped(row.Family)}\"{(untested ? StoredFigures.Mark(StoredFigures.Row(StoredFigures.LongTest, row.Index, row.Family), ("running", row.Long?.Figure)) : string.Empty)}><td data-h=\"Setup\">{Escaped(MarkRenderer.FamilyName(row.Family))}</td><td data-h=\"Running revision\">{Escaped(RevisionView.Named(row.Revision!.Value))}</td>");
                html.Append($"<td data-h=\"Long test, selling after a close\"{past?.Attributes}>{Escaped(untested ? LongTestAlone(row) : string.Join(" ", TakeProfitSaid.AfterAClose(account)))}</td><td data-h=\"Paper record, selling after a close\">{TakeProfitAfterAClose(account, row.Book, row.Running, on)}</td>");
                html.Append($"<td data-h=\"Long test, selling during the day\"{TakeProfitTested(account)}{(untested ? null : past?.Attributes)}>{(untested ? OldResults.NoneYetSaid(TakeProfitDue.NotTested) : $"<b>{TakeProfitVariants.Label}.</b> {TakeProfitLong(account)}")}</td><td data-h=\"Paper record, selling during the day\"{TakeProfitTrading(account)}>{TakeProfitPaper(account, on)}</td></tr>");
            }

            var picker = AccountOf(index.Key.Index, TakeProfitVariants.Picker);

            html.Append($"<tr data-family=\"{TakeProfitVariants.Picker}\"><td data-h=\"Setup\">The AI stock picker</td><td data-h=\"Running revision\">As it picks now</td><td data-h=\"Long test, selling after a close\">{Escaped(TakeProfitDue.NoLongTest)}</td>");
            html.Append($"<td data-h=\"Paper record, selling after a close\">{TakeProfitAfterAClose(picker, false, null, on)}</td>");
            html.Append($"<td data-h=\"Long test, selling during the day\" data-during=\"no-long-test\">{Escaped(TakeProfitDue.NoLongTest)}</td><td data-h=\"Paper record, selling during the day\"{TakeProfitTrading(picker)}>{TakeProfitPaper(picker, on)}</td></tr>");
            html.Append("</tbody></table></div>");
        }

        var stops = StopsTables(
            [.. rows.Where(row => row.Revision is not null).GroupBy(row => (row.Index, row.IndexName)).Select(index => (index.Key.Index, index.Key.IndexName, (IReadOnlyList<string>)[.. index.Select(row => row.Family)]))],
            read.Stops,
            on);

        // Said once over every index's tables while no long test of any of them is drawn.
        var none = OldResults.Waits() && rows.All(row => row.Revision is null || LongTested(row, AccountOf(row.Index, row.Family)) is null)
            ? $"<p data-none-yet>{Escaped(OldResults.Or(string.Empty))}</p>"
            : string.Empty;

        return html.Length > 0
            ? $"{none}{html}<p class=\"lm-small\">{Escaped(TakeProfitPaperReads)}</p>{TakeProfitControl(read)}{stops}"
            : "<p class=\"degraded\">No running revision is stored yet.</p>";
    }

    // An account's long test by the run that worked it: the sums' study of its take-profit, or its rule's own long test where that
    // study read no pick of it; none where neither has walked it.
    static PastResult? LongTested(PromotionRowView row, TakeProfitAccount account) =>
        account.Long.Count + account.Recent.Count > 0 ? PastResult.Of(row.Index, row.Family, account.Run)
        : row.Long?.Figure is not null ? PastResult.Of(row.Index, row.Family, row.Long.Run)
        : null;

    static string TakeProfitTested(TakeProfitAccount account) => $" data-during=\"{(account.Long.Count + account.Recent.Count == 0 ? "untested" : "tested")}\"";

    static string TakeProfitTrading(TakeProfitAccount account) => $" data-during=\"{(account.Paper is null ? "not-trading" : "trading")}\"";

    // The long test selling during the day: each half's sentence against its close-based figure, and its counts beneath.
    static string TakeProfitLong(TakeProfitAccount account)
    {
        var marks = string.Concat(new[] { ("long", account.Long), ("recent", account.Recent) }.Select(half =>
            half.Item2.FirstOrDefault(level => level.Level == 0) is { } own
                ? $"<span{StoredFigures.Mark(StoredFigures.Row(StoredFigures.TakeProfitDay, account.Index, account.Account, half.Item1), ("day_edge", own.Day), ("close_edge", own.Close))}></span>"
                : string.Empty));

        return $"{marks}{Escaped(string.Join(" ", TakeProfitSaid.Long(account)))}<small class=\"tp-counts\">{Escaped(string.Join(" ", TakeProfitSaid.Counts(account)))}</small>";
    }

    // The same as a strategy's own tab draws it, in a paragraph of its own.
    static string TakeProfitTestedOnce(TakeProfitAccount account)
    {
        var past = account.Long.Count + account.Recent.Count > 0 ? PastResult.Of(account.Index, account.Account, account.Run) : null;

        return $"<p{past?.Attributes}>{TakeProfitLong(account)}</p>";
    }

    // An account's paper record selling after a close, with the day it counts from: over the trades listed since its variant started,
    // the same ones the variant's record beside it is read over; and the running revision's own while no variant is entered.
    static string TakeProfitAfterAClose(TakeProfitAccount account, bool book, PromotionRecord? running, DateOnly night) =>
        (account.Paper is { } kept ? PromotionRule.Record(book, kept.Close, kept.Starts, night) : running) is { } record && (record.Figure is not null || record.Closed > 0)
            ? Escaped($"{Record(book, record)}, since {Day(record.From)}")
            : "none yet";

    static string TakeProfitPaper(TakeProfitAccount account, DateOnly night) =>
        account.Paper is null ? TakeProfitDue.NotTrading : $"<b>{TakeProfitVariants.Label}.</b> {Escaped(TakeProfitSaid.Paper(account, night))}";

    // The one press the decision takes, for every account at once: refused until the monthly run that decides it, and the word
    // given stated over it.
    static string TakeProfitControl(TakeProfitEntryView entry)
    {
        var disabled = entry.CanBeDecided ? string.Empty : " disabled";
        var due = TakeProfitDue.DecidedAt;
        var word = entry.Word is { } given
            ? $"<p data-take-profit-word=\"{(given.DuringTheDay ? TakeProfitVariants.DuringTheDay : TakeProfitVariants.AfterAClose)}\"><b>Pressed on {Day(EquityBrief.Core.Time.SessionZones.NewYorkDay(given.At))}.</b> {Escaped(given.DuringTheDay ? TakeProfitDue.Chosen : TakeProfitDue.KeptAsItIs)}</p>"
            : string.Empty;

        string Form(string press, string words, string look) =>
            $"<form class=\"loop-press\" method=\"post\" action=\"{TakeProfitPostRoute}\" data-loop-key=\"take-profit\"><input type=\"hidden\" name=\"press\" value=\"{press}\"><button type=\"submit\"{look}{disabled}>{words}</button></form>";

        return $"<div class=\"loop-decision\" data-loop-key=\"take-profit\" data-take-profit-control=\"{(entry.CanBeDecided ? "open" : "refused")}\">{word}<div class=\"lm-buttons\">"
            + Form(TakeProfitVariants.DuringTheDay, "Sell at the take-profit during the day", string.Empty)
            + Form(TakeProfitVariants.AfterAClose, "Keep selling after a close", " class=\"btn-2\"")
            + $"</div><p class=\"lm-small\">{Escaped(entry.CanBeDecided ? "One press decides it for every account, the AI stock picker's among them. Your newest press is the one that stands." : $"Refused until the monthly run of {Day(due)}. One press then decides it for every account, the AI stock picker's among them.")}</p><p class=\"loop-said\" aria-live=\"polite\"></p></div>";
    }

    // The long test's figure is its lead over the stocks it compares the rule's with, never what the rule's own trades made.
    static string LongFigure(bool book, PromotionLong? figure) =>
        figure?.Figure is { } made ? LeadWords.Said(book, made) : OldResults.NoneYetOr("not tested yet");

    // The rule's long test alone, where the study of its take-profit has read no pick of it.
    static string LongTestAlone(PromotionRowView row) =>
        row.Long?.Figure is { } made
            ? string.Create(CultureInfo.InvariantCulture, $"From 2019: {LeadWords.Said(row.Book, made)} {LeadWords.Than(row.Family)}, over {row.Long.Units:#,0} {(row.Book ? "months" : "trades")}.")
            : OldResults.NoneYetSaid(LongFigure(row.Book, row.Long));

    static string Points(double points) => Core.SignedFigure.Of(points, "0.00") + " points a month";

    // A book's record before a whole month has passed: its change so far, never a rate over no months.
    public static string FirstMonth(double points) => Core.SignedFigure.Of(points, "0.00") + " points so far, in its first month";

    static string Signed(double risks) => Core.SignedFigure.Of(risks, Core.SignedFigure.Cents);

    static string Yes(bool met) => met ? "yes" : "no";

    static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    static string Lowered(string words) => words.Length == 0 ? words : char.ToLowerInvariant(words[0]) + words[1..];

    static string Sentence(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..] + (words.EndsWith('.') ? string.Empty : ".");
}
