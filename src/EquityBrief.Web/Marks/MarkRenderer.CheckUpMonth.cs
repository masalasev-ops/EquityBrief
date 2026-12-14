using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// The month's changes on the Improvement loop, grouped by strategy under one row of pills: each change tested a row, what it
// changes in plain words, its chance of being luck against the chance it needed, the full years it was better in and its
// verdict, a change missing one of the four checks a near miss; and the searches that found nothing named in one line.
// see: The month's changes stand grouped by strategy under its pills and a search that found nothing is a name in its strategy's one line
public sealed partial class MarkRenderer
{
    // A near miss in the words every page names it by.
    // see: A near miss is exactly one check short, read off the stored checks and worded alike on every page
    public const string NearMissWords = OneCheckShort.Words;

    // How many of the four checks a change met, as its four checks are drawn.
    public static int ChecksMet(LoopProposalRow proposal) =>
        new[] { proposal.Gate, proposal.Stable, proposal.Trimmed > 0, proposal.Counts }.Count(met => met);

    // A learned score's change whose own side held no trade: every stock dropped for a reading its score weighs left blank, so
    // nothing was compared, and the change is tested again at the monthly run after those readings are refilled. One that held
    // trades was tested, whether or not any year held enough of them to count.
    // see: A learned score's change is said to be no real test only where its own side held no trade
    public const string BlankReadingsWords = "Not a real test: its readings were blank";

    public const string BlankReadingsAgain = "It is tested again at the monthly run after its readings are refilled.";

    public static bool BlankTest(LoopProposalRow proposal) =>
        !proposal.Passed && proposal.Units == 0 && LoopPass.HooksOf(proposal.Change).Keys.Any(key => key.StartsWith(RuleHooks.ScorePrefix, StringComparison.Ordinal) && key != RuleHooks.ScoreFloorParameter && key != RuleHooks.TreesParameter);

    // Why a test counted no year where it held trades: a year counts only once it is full and holds enough trades on each side.
    public static string? NoYearCounted(LoopProposalRow proposal) =>
        proposal.Words is not null && proposal.Counted == 0 && proposal.Units > 0 && proposal.Unit != LoopPoints
            ? Formatted($"No full year held {LoopScreens.YearTrades} trades on each side, so no year could be counted.")
            : null;

    // The verdict a tested change's row draws: passed; no real test, its readings blank; one check short naming the check it
    // missed; or failed with how many it met.
    public static string MonthVerdict(LoopProposalRow proposal)
    {
        if (proposal.Passed)
        {
            return "Passed";
        }

        if (BlankTest(proposal))
        {
            return BlankReadingsWords;
        }

        var missed = new (bool Met, string Words)[]
        {
            (proposal.Gate, "too likely to be luck"),
            (proposal.Stable, "not better in enough years"),
            (proposal.Trimmed > 0, "down to a few lucky trades"),
            (proposal.Counts, "too little history"),
        }.Where(check => !check.Met).Select(check => check.Words).ToArray();

        return missed.Length switch
        {
            0 => "Failed",
            1 => NearMissWords + ": " + missed[0],
            _ => Formatted($"Failed: {4 - missed.Length} of 4 checks met"),
        };
    }

    // The changes in order: those that passed, then by how near their chance of luck stands to the bar, then by the checks
    // they met; a change with no chance measured last.
    public static IReadOnlyList<LoopProposalRow> NearestTheBar(IEnumerable<LoopProposalRow> proposals) =>
        [.. proposals.OrderByDescending(proposal => proposal.Passed).ThenBy(proposal => proposal.Adjusted ?? double.MaxValue).ThenByDescending(ChecksMet)];

    // What the card's rows and counts are named by for the sweep, the whole run's and one strategy's.
    const string MonthRows = "loop-month";

    static string MonthRowsOf(string family) => MonthRows + "-" + family;

    // The families in the order of how near their nearest change stands to the bar, then those whose every search found
    // nothing, then those nothing was tried for, each of the last two in the order every page lists them in.
    public static IReadOnlyList<string> NearestFamilies(IReadOnlyList<LoopProposalRow> proposals)
    {
        var tested = NearestTheBar(proposals.Where(Changes)).Select(proposal => proposal.Family);
        var searched = LoopDecisions.LoopFamilies.Where(family => proposals.Any(proposal => proposal.Family == family));

        return [.. tested.Concat(searched).Concat(LoopDecisions.LoopFamilies).Distinct(StringComparer.Ordinal)];
    }

    // The run's changes under a row of pills, every strategy's group or the chosen one's alone: its tested changes as rows, the
    // nearest the bar first, and beneath them one line naming each search that found nothing better than today's rule.
    // see: The month's changes stand grouped by strategy under its pills and a search that found nothing is a name in its strategy's one line
    public string CheckUpMonthTable(LoopRunRow run, IReadOnlyList<LoopProposalRow> proposals, Func<string, string?, string> route, Func<string?, string> pick, string? chosen = null)
    {
        var html = new StringBuilder();
        var month = FittedMonth(run.Month);
        var tested = proposals.Count(Changes);
        var quiet = proposals.Count - tested;
        var bar = LoopPlain.Luck(LoopGate.Bar).ToLowerInvariant();

        html.Append($"<p class=\"card-summary\" data-summary data-tested=\"{tested.ToString(Invariant)}\" data-searches=\"{quiet.ToString(Invariant)}\"{MonthMark(run, StoredFigures.WholeRun, ("tested", tested), ("searches", quiet))}>");
        html.Append($"<span{(chosen is null ? Formatted($" data-count-of=\"{MonthRows}\" data-count=\"{tested}\"") : string.Empty)}>{Counted(tested, "change was", "changes were")}</span> tested in the {Escaped(month)} run, {(chosen is null ? "every one listed" : $"{Escaped(TheirOwn(FamilyName(chosen)))} {proposals.Count(one => one.Family == chosen && Changes(one)).ToString(Invariant)} listed here")}. ");

        if (quiet > 0)
        {
            html.Append(quiet == 1
                ? "Another search looked for something better than today's rule and found nothing, so it tested no change; "
                : Formatted($"Another {quiet} searches looked for something better than today's rule and found nothing, so they tested no change; "));
            html.Append(chosen is null ? "each strategy names its own below. " : "each strategy names its own under its pill. ");
        }

        html.Append($"A change needed a chance of luck {Escaped(bar)} or less and all four checks.</p>");
        html.Append(MonthPills(run, proposals, tested, pick, chosen));

        foreach (var family in NearestFamilies(proposals).Where(family => chosen is null || family == chosen))
        {
            html.Append(MonthGroup(run, family, [.. proposals.Where(proposal => proposal.Family == family)], route));
        }

        return html.ToString();
    }

    static string MonthMark(LoopRunRow run, string family, params (string Column, double? Figure)[] figures) =>
        StoredFigures.Mark(StoredFigures.Row(StoredFigures.RunChanges, run.RunId, run.Index, family), figures);

    // Every strategy's pill in its own colour with its count of changes tested, nought among them, the whole run's first and the
    // one chosen marked.
    static string MonthPills(LoopRunRow run, IReadOnlyList<LoopProposalRow> proposals, int tested, Func<string?, string> pick, string? chosen)
    {
        var html = new StringBuilder("<nav class=\"strategy-pills month-pills\" aria-label=\"Strategy\" data-month-pills>");

        // A pill whose rows stand on the page it opens is held to that page's count, and one whose rows stand here to them.
        static string Here(bool chosen) => chosen ? " aria-current=\"true\"" : string.Empty;

        html.Append($"<a href=\"{pick(null)}\" data-pill=\"all\" data-count-of=\"{MonthRows}\" data-count=\"{tested.ToString(Invariant)}\"{(chosen is null ? " data-count-same" : " data-count-away")}{Here(chosen is null)}{MonthMark(run, StoredFigures.WholeRun, ("tested", tested))}>All {tested.ToString(Invariant)}</a>");

        foreach (var family in LoopDecisions.LoopFamilies)
        {
            var own = proposals.Count(proposal => proposal.Family == family && Changes(proposal));

            html.Append($"<a href=\"{pick(family)}\" data-pill=\"{Escaped(family)}\" data-family=\"{Escaped(family)}\" data-count-of=\"{MonthRowsOf(family)}\" data-count=\"{own.ToString(Invariant)}\"{(chosen is null || chosen == family ? string.Empty : " data-count-away")}{Here(chosen == family)}{MonthMark(run, family, ("tested", own))}><span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>{Escaped(FamilyName(family))} {own.ToString(Invariant)}</a>");
        }

        return html.Append("</nav>").ToString();
    }

    // A strategy's name as the owner of what follows, the apostrophe alone after a name that ends in s.
    static string TheirOwn(string name) => name.EndsWith('s') ? name + "'" : name + "'s";

    static string MonthGroup(LoopRunRow run, string family, IReadOnlyList<LoopProposalRow> proposals, Func<string, string?, string> route)
    {
        var tested = NearestTheBar(proposals.Where(Changes));
        var quiet = proposals.Where(proposal => !Changes(proposal)).ToArray();
        var passed = tested.Count(proposal => proposal.Passed);
        var name = FamilyName(family);
        var html = new StringBuilder($"<section class=\"month-group\" data-month-group=\"{Escaped(family)}\" data-tested=\"{tested.Count.ToString(Invariant)}\" data-searches=\"{quiet.Length.ToString(Invariant)}\">");

        html.Append($"<p class=\"month-group-head\"{MonthMark(run, family, ("tested", tested.Count), ("passed", passed))}>{FamilyMark(family)} <span><span data-count-of=\"{MonthRowsOf(family)}\" data-count=\"{tested.Count.ToString(Invariant)}\" data-count-same>{Counted(tested.Count, "change", "changes")} tested</span>");

        if (tested.Count > 0)
        {
            html.Append($" · nearest {Escaped(LoopPlain.Luck(NearestOf(tested)?.Adjusted).ToLowerInvariant())} · <span data-passed=\"{passed.ToString(Invariant)}\">{(passed == 0 ? "none" : passed.ToString(Invariant))} passed</span>");
        }

        html.Append($"</span> <a class=\"month-open\" href=\"{route(family, null)}\">Open {Escaped(TheirOwn(name))} page</a></p>");

        if (tested.Count > 0)
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"lm-table loop-month\"><thead><tr><th>The change, in plain words</th><th class=\"r\">Chance it is luck</th><th class=\"r\">Needed</th><th class=\"r\">Better in</th><th>Verdict</th></tr></thead><tbody>");

            foreach (var proposal in tested)
            {
                html.Append(MonthRow(proposal, route));
            }

            html.Append("</tbody></table></div>");
        }

        if (quiet.Length > 0)
        {
            html.Append(QuietSearches(run, family, quiet, route));
        }

        if (proposals.Count == 0)
        {
            html.Append($"<p class=\"month-quiet\" data-untried>Nothing was tried for {Escaped(name)} this month.</p>");
        }

        return html.Append("</section>").ToString();
    }

    static string MonthRow(LoopProposalRow proposal, Func<string, string?, string> route)
    {
        var verdict = MonthVerdict(proposal);
        var blank = BlankTest(proposal);
        var why = NoYearCounted(proposal);
        var kind = proposal.Passed ? "passed" : blank ? "not-tested" : verdict.StartsWith(NearMissWords, StringComparison.Ordinal) ? "near" : "failed";

        return Formatted($"<tr data-row-of=\"{MonthRows} {MonthRowsOf(proposal.Family)}\" data-row-key=\"{Escaped(proposal.Family)} {Escaped(proposal.Proposal)}\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\" data-verdict=\"{kind}\">")
            + $"<td data-h=\"The change\"><a href=\"{route(proposal.Family, proposal.Proposal)}\">{Escaped(LoopPlain.Explained(proposal))}</a></td>"
            + $"<td data-h=\"Chance it is luck\" class=\"r num\">{Escaped(LoopPlain.Luck(proposal.Adjusted))}</td>"
            + $"<td data-h=\"Needed\" class=\"r num\">{Escaped(LoopPlain.Luck(LoopGate.Bar))}</td>"
            + Formatted($"<td data-h=\"Better in\" class=\"r num\">{proposal.Better} of {Counted(proposal.Counted, "year", "years")}</td>")
            + $"<td data-h=\"Verdict\"><b class=\"cu-verdict\" data-verdict=\"{kind}\">{Escaped(verdict)}</b>{(blank ? $" <span class=\"row-note\">{BlankReadingsAgain}</span>" : why is not null ? $" <span class=\"row-note\">{Escaped(why)}</span>" : string.Empty)}</td></tr>";
    }

    // The searches of a strategy that found nothing, each kind named once with its ranks and opening every search it names on the
    // strategy's page.
    static string QuietSearches(LoopRunRow run, string family, IReadOnlyList<LoopProposalRow> quiet, Func<string, string?, string> route)
    {
        var named = quiet
            .Select(proposal => (proposal.Proposal, Search: LoopPlain.SearchOf(proposal.Proposal)))
            .OrderBy(one => LoopPlain.Groups.ToList().IndexOf(LoopPlain.GroupOf(one.Proposal)))
            .ThenBy(one => one.Search.Name, StringComparer.Ordinal)
            .ThenBy(one => one.Search.Rank)
            .GroupBy(one => one.Search.Name, StringComparer.Ordinal)
            .Select(kind =>
            {
                var ranks = kind.Select(one => one.Search.Rank).OfType<int>().ToArray();
                var first = kind.First().Proposal;
                var opened = route(family, first) + string.Concat(kind.Skip(1).Select(one => $"&amp;{App.SinglePageApp.ChangeKey}={Uri.EscapeDataString(one.Proposal)}"));

                return $"<span class=\"month-search\" data-search=\"{Escaped(string.Join('|', kind.Select(one => one.Proposal)))}\"><a href=\"{opened}\">{Escaped(kind.Key)}</a>{(ranks.Length == 0 ? string.Empty : $" (ranked {LoopPlain.Ranks(ranks)})")}</span>";
            });

        return $"<p class=\"month-quiet\" data-quiet=\"{quiet.Count.ToString(Invariant)}\"{StoredFigures.MarkHeld(StoredFigures.Row(StoredFigures.RunChanges, run.RunId, run.Index, family), ("searches", StoredFigures.Held(quiet.Count)), ("found_nothing", StoredFigures.Names(quiet.Select(one => one.Proposal))))}>"
            + $"{Counted(quiet.Count, "search", "searches")} found nothing better than today's rule, so tested no change: {string.Join(" · ", named)}</p>";
    }
}
