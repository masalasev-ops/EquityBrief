using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// Where a strategy stands beside the run drawn: the revision trading now, the one that was running when the run started, and
// whether the run left out the plan the trading revision buys and sells by.
// see: A monthly test measures the rule trading at its start and the page names the revision it measured
public sealed record LoopStanding(RevisionView? Trading, RevisionView? Measured, bool WithoutPlan = false)
{
    // What the run measured where it is not the rule trading now, none where it is.
    public string? Differs =>
        Trading is not { } now || Measured is not { } then ? null
        : then.Number != now.Number ? $"The test measured {then.Name.ToLowerInvariant()}. {now.Name} is the one trading now."
        : WithoutPlan ? $"The test measured {now.Name.ToLowerInvariant()} without the buy and sell plan it trades, so its results are not those of {now.Name.ToLowerInvariant()} as it trades now."
        : null;
}

// The change nearest the bar a run tried for a strategy, none where every search of the run found nothing better.
public sealed record LoopNearest(string Month, LoopProposalRow? Proposal, LoopRunRow? Run = null);

// What the Improvement loop's pages draw of a month for a researcher: the month's changes as a funnel, each strategy's nearest
// change on one scale of odds, every real change placed by its odds and its lead, and a strategy's nearest change month by month.
// Each figure is one the tester stored; the marks count stored rows and place stored figures and work out none.
// see: No page of the Improvement loop works out a figure beyond counting stored rows
public sealed partial class MarkRenderer
{
    // The scale of odds every loop page reads: from even at the left to 1 in 1,000 at the right, each step ten times less likely.
    const double OddsRight = 3;

    // A change's stored row and the figures a page draws of it, carried beside them for the sweep.
    static string ChangeMark(LoopRunRow? run, LoopProposalRow? proposal) =>
        run is null || proposal is null ? string.Empty
        : StoredFigures.Mark(StoredFigures.Row(StoredFigures.Change, run.RunId, run.Index, proposal.Family, proposal.Proposal), ("adjusted", proposal.Adjusted), ("trimmed", proposal.Trimmed));

    static double OddsAt(double chance) => Math.Clamp(-Math.Log10(Math.Max(chance, 0.000001)) / OddsRight, 0, 1) * 100;

    // Whether a search proposed a change: one that found nothing better than today's rule tested none.
    public static bool Changes(LoopProposalRow proposal) => proposal.Words is not null;

    public static LoopProposalRow? NearestOf(IEnumerable<LoopProposalRow> proposals) =>
        NearestTheBar(proposals.Where(proposal => Changes(proposal) && proposal.Adjusted is not null)).FirstOrDefault();

    // A change's chance of luck beside the odds it needs; a search that tested no change has none.
    public static string ChangeLuck(LoopProposalRow? proposal) =>
        proposal is null || !Changes(proposal) || proposal.Adjusted is not { } chance
            ? "<span class=\"muted\" data-chance=\"none\">no change tested</span>"
            : ChanceMark.Draw(chance, LoopGate.Bar);

    // The four checks as a letter each, met or missed, the key beneath the table saying what each stands for.
    public static string CheckLetters(LoopProposalRow? proposal) =>
        proposal is null || !Changes(proposal)
            ? string.Empty
            : "<span class=\"lp-checks\">" + string.Concat(new (string Letter, string Name, bool Met)[]
            {
                ("L", RuleVerdict.UnlikelyLuck, proposal.Gate),
                ("Y", RuleVerdict.MostYears, proposal.Stable),
                ("T", RuleVerdict.NotAFew, proposal.Trimmed > 0),
                ("C", RuleVerdict.EnoughHistory, proposal.Counts),
            }.Select(check => $"<i data-check=\"{check.Letter}\" data-met=\"{Flag(check.Met)}\" title=\"{check.Name}: {(check.Met ? "met" : "not met")}\">{check.Letter}</i>")) + "</span>";

    public static string ChecksKey() =>
        Formatted($"<p class=\"lm-small\" data-checks-key>Checks: <b>L</b> unlikely to be luck ({ChanceWords.Odds(LoopGate.Bar, LoopGate.Bar)} or rarer) · <b>Y</b> better in at least {LoopScreens.StableOf} of {LoopScreens.StableIn} full test years, the latest among them · <b>T</b> still ahead with the {LoopScreens.LeftOut} biggest results on each side taken out · <b>C</b> enough history ({LoopScreens.SwingTrades} trades, or {LoopScreens.BookMonths} months for a strategy that holds companies).</p>");

    // The month's work from every search it ran to the changes that passed, each step a count of the run's stored rows.
    public static string LoopFunnel(IReadOnlyList<LoopProposalRow> tried)
    {
        var tries = LoopTries.Of(tried);

        static string Step(string key, int count, string words) =>
            Formatted($"<div class=\"lp-step\" data-step=\"{key}\" data-count=\"{count}\"><b>{count}</b><span>{words}</span></div>");

        return "<div class=\"lp-funnel\" data-funnel>"
            + Step("tried", tries.Searches, Formatted($"{(tries.Searches == 1 ? "search" : "searches")} across {Counted(tries.Strategies, "strategy", "strategies")}"))
            + Step("nothing", tries.Quiet, "found nothing better than today's rule, so tested no change")
            + Step("real", tries.Tested, tries.Tested == 1 ? "change tested" : "changes tested")
            + Step("short", tried.Count(one => Changes(one) && OneCheckShort.Change(one)), "one check short")
            + Step("passed", tried.Count(one => one.Passed), "passed all four checks")
            + "</div>";
    }

    // Each strategy's row: the rule it runs, how many changes the month tested for it and how many searches found nothing, the
    // nearest change with its odds, its lead and its checks, what the month came to, and its nearest change of each of the last
    // runs on the same scale.
    public string LoopStrategies(LoopRunRow run, IReadOnlyList<LoopSummaryRow> rows, IReadOnlyDictionary<string, IReadOnlyList<LoopProposalRow>> tried, IReadOnlyDictionary<string, LoopStanding> standings, IReadOnlyDictionary<string, IReadOnlyList<LoopNearest>> runs, Func<string, string?, string> route)
    {
        var html = new StringBuilder();

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"loop-summary lp-strategies\" data-families=\"{rows.Count}\"><thead><tr><th>Strategy</th><th>Today's rule</th><th class=\"r\">Changes tested</th><th class=\"r\">Searches that found nothing</th><th>Nearest change</th><th>Chance it is luck</th>{Meanings.Short(LoopLeadShort, LoopLeadHeading, "r")}<th>Checks</th><th>This month</th><th>Nearest, last {RunsDrawn} runs</th></tr></thead><tbody>"));

        foreach (var row in rows)
        {
            var own = tried.GetValueOrDefault(row.Family) ?? [];
            var nearest = NearestOf(own);
            var (result, kind) = CheckUpResult(row, row.Word);
            var standing = standings.GetValueOrDefault(row.Family) is { } stood && row.Before ? stood with { Measured = null } : standings.GetValueOrDefault(row.Family);

            html.Append(Invariant, $"<tr data-family=\"{Escaped(row.Family)}\" data-tested=\"{row.Tries.Tested}\" data-strongest=\"{Escaped(nearest?.Proposal ?? "none")}\" data-put=\"{Escaped(row.Put?.Proposal ?? "none")}\"{ChangeMark(run, nearest)}>");
            html.Append(TodaysRule(row.Family, standing, route));
            html.Append(Invariant, $"<td class=\"r num\" data-h=\"Changes tested\">{row.Tries.Tested}</td><td class=\"r num\" data-h=\"Searches that found nothing\">{row.Tries.Quiet}</td>");
            html.Append(nearest is null
                ? $"<td data-h=\"Nearest change\"><span class=\"muted\">{(own.Count > 0 ? "Every search found nothing better than today's rule." : row.Before ? OldResults.OfNewSettings : "Nothing was tried.")}</span></td>"
                : $"<td data-h=\"Nearest change\"><a href=\"{route(row.Family, nearest.Proposal)}\">{Escaped(LoopPlain.Tried(nearest))}</a></td>");
            html.Append($"<td data-h=\"Chance it is luck\">{ChangeLuck(nearest)}</td>");
            html.Append($"<td class=\"r num\" data-h=\"{LoopLeadHeading}\">{(nearest is null ? "none" : LoopLead(nearest.Unit, nearest.Trimmed))}</td>");
            html.Append($"<td data-h=\"Checks\">{CheckLetters(nearest)}{(nearest is null ? string.Empty : $"<div class=\"lp-verdict\">{Escaped(MonthVerdict(nearest))}</div>")}</td>");
            html.Append($"<td class=\"cu-result\" data-h=\"This month\" data-result=\"{kind}\">{Escaped(result)}</td>");
            html.Append($"<td data-h=\"Nearest, last runs\">{RunsLine(runs.GetValueOrDefault(row.Family) ?? [])}</td></tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // A strategy linked to its page and the rule it runs, the first two cells of its row.
    static string TodaysRule(string family, LoopStanding? standing, Func<string, string?, string> route) =>
        Formatted($"<td data-h=\"Strategy\"><a class=\"cu-open-link\" href=\"{route(family, null)}\" data-family-page=\"{Escaped(family)}\">{FamilyMark(family)}</a></td>")
        + $"<td data-h=\"Today's rule\">{(standing?.Trading is { } trading ? $"<b data-revision=\"{trading.Number.ToString(Invariant)}\">{Escaped(trading.Name)}</b>, since {Escaped(RevisionView.Day(trading.From))}<br>" : string.Empty)}<span class=\"muted\">{Escaped(LoopPlain.Does(family))}</span>{MeasuredNote(standing)}</td>";

    // What each strategy runs today with its settings, where no run's tests are drawn beside it.
    public static string LoopToday(IReadOnlyList<string> families, IReadOnlyDictionary<string, LoopStanding> standings, IReadOnlyDictionary<string, IReadOnlyList<string>> chips, Func<string, string?, string> route) =>
        Formatted($"<div class=\"tbl-wrap\"><table class=\"loop-summary lp-strategies\" data-families=\"{families.Count}\"><thead><tr><th>Strategy</th><th>Today's rule</th><th>Its settings</th></tr></thead><tbody>")
        + string.Concat(families.Select(family => $"<tr data-family=\"{Escaped(family)}\">{TodaysRule(family, standings.GetValueOrDefault(family), route)}<td data-h=\"Its settings\">{LoopChips(chips.GetValueOrDefault(family) ?? [])}</td></tr>"))
        + "</tbody></table></div>";

    public const int RunsDrawn = 6;

    // A strategy's nearest change of each run drawn, oldest first, each stored chance on the scale of odds, the bar dashed across.
    public static string RunsLine(IReadOnlyList<LoopNearest> runs)
    {
        var held = runs.Where(run => run.Proposal?.Adjusted is not null).ToArray();

        if (held.Length == 0)
        {
            return "<span class=\"muted\">no run tested a change</span>";
        }

        const double Width = 110;
        const double Height = 34;

        double Y(double chance) => Height - 4 - (OddsAt(chance) / 100 * (Height - 8));
        double X(int at) => held.Length == 1 ? Width / 2 : 5 + (at * (Width - 10) / (held.Length - 1));

        var html = new StringBuilder(Formatted($"<svg class=\"lp-runs\" data-runs=\"{held.Length}\" viewBox=\"0 0 {Width} {Height}\" width=\"{Width}\" height=\"{Height}\" role=\"img\" aria-label=\"The nearest change's chance of luck in each run, higher is less likely luck, the dashed line the bar\"><line class=\"lp-runs-bar\" x1=\"0\" y1=\"{Number(Y(LoopGate.Bar))}\" x2=\"{Width}\" y2=\"{Number(Y(LoopGate.Bar))}\"/>"));

        html.Append(Formatted($"<polyline points=\"{string.Join(" ", held.Select((run, at) => Formatted($"{Number(X(at))},{Number(Y(run.Proposal!.Adjusted!.Value))}")))}\"/>"));

        foreach (var (run, at) in held.Select((run, at) => (run, at)))
        {
            html.Append(Formatted($"<circle cx=\"{Number(X(at))}\" cy=\"{Number(Y(run.Proposal!.Adjusted!.Value))}\" r=\"3\" data-month=\"{Escaped(run.Month)}\" data-adjusted=\"{run.Proposal.Adjusted.Value.ToString("R", Invariant)}\"><title>{Escaped(FittedMonth(run.Month))}: {ChanceWords.Said(run.Proposal.Adjusted, LoopGate.Bar)}</title></circle>"));
        }

        return html.Append("</svg>").ToString();
    }

    // What the run measured where it is not the rule trading now, in the colour of a fault.
    // see: A monthly test measures the rule trading at its start and the page names the revision it measured
    public static string MeasuredNote(LoopStanding? standing) =>
        standing?.Differs is { } differs ? $"<p class=\"lp-differs\" data-measured=\"{standing.Measured!.Number.ToString(Invariant)}\" data-trading=\"{standing.Trading!.Number.ToString(Invariant)}\">{Escaped(differs)}</p>" : string.Empty;

    public static string FamilyMark(string family) =>
        $"<span class=\"fam-tag\" data-family=\"{Escaped(family)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(family)}\"></span>{Escaped(FamilyName(family))}</span>";

    // Every change the month tested placed by its chance of luck and its lead over today's rule, a swing strategy's in money per
    // $1 risked and a holding one's in points, each kind on a scale of its own since the two are not one unit.
    public string LoopScatter(LoopRunRow run, IReadOnlyList<LoopProposalRow> proposals, Func<string, string?, string> route)
    {
        var real = proposals.Where(one => Changes(one) && one.Adjusted is not null && one.Trimmed is not null).ToArray();

        if (real.Length == 0)
        {
            return "<p class=\"empty\" data-summary>No change was tested this month, so there is none to place.</p>";
        }

        var html = new StringBuilder(Formatted($"<p class=\"lm-small\" data-summary><span data-count=\"{real.Length}\">{Counted(real.Length, "change", "changes")}</span> tested, each a dot, placed by how likely it is to be luck and how far ahead of today's rule it was. Only the shaded corner, past the bar and above the line, can pass.</p><div class=\"lp-plots\">"));

        foreach (var (book, kind) in new[] { (false, "Strategies that trade in and out: how far ahead, risking $1 on each trade, "), (true, "Strategies that hold companies: how far ahead, in points, ") })
        {
            var own = real.Where(one => one.Unit == LoopPoints == book).ToArray();
            var title = kind + LoopLeavesOut;

            if (own.Length > 0)
            {
                html.Append($"<figure><figcaption>{title}</figcaption>{Plot(own, book, title)}</figure>");
            }
        }

        return html.Append("</div><p class=\"lm-small\">Hover a dot for its change and click it to open it. A search that found nothing better than today's rule tested no change, so it is no dot.</p>").ToString();

        string Plot(LoopProposalRow[] own, bool book, string title)
        {
            const double Left = 56;
            const double Top = 10;
            const double Wide = 484;
            const double High = 210;

            double Lead(LoopProposalRow one) => book ? one.Trimmed!.Value * 100 : one.Trimmed!.Value;

            var most = Math.Max(own.Max(one => Math.Abs(Lead(one))), 0.01);

            double X(double chance) => Left + (OddsAt(chance) / 100 * (Wide - 14)) + 7;
            double Y(double lead) => Top + (High / 2) - (lead / most * ((High / 2) - 12));

            var bar = X(LoopGate.Bar);
            var svg = new StringBuilder(Formatted($"<svg class=\"lp-scatter\" data-kind=\"{(book ? "holding" : "swing")}\" viewBox=\"0 0 560 252\" role=\"img\" aria-label=\"{title}, by the chance it is luck\"><rect class=\"lp-plot\" x=\"{Left}\" y=\"{Top}\" width=\"{Wide}\" height=\"{High}\"/><rect class=\"lp-passes\" x=\"{Number(bar)}\" y=\"{Top}\" width=\"{Number(Left + Wide - bar)}\" height=\"{High / 2}\"/><line class=\"lp-zero\" x1=\"{Left}\" y1=\"{Top + (High / 2)}\" x2=\"{Left + Wide}\" y2=\"{Top + (High / 2)}\"/><line class=\"lp-line\" x1=\"{Number(bar)}\" y1=\"{Top}\" x2=\"{Number(bar)}\" y2=\"{Top + High}\"/>"));

            foreach (var (chance, words) in new[] { (1.0, "even"), (0.1, "1 in 10"), (0.01, "1 in 100") })
            {
                svg.Append(Formatted($"<text x=\"{Number(X(chance))}\" y=\"236\" text-anchor=\"{(chance == 1.0 ? "start" : "middle")}\">{words}</text>"));
            }

            svg.Append(Formatted($"<text class=\"lp-bar-said\" x=\"{Number(bar + 4)}\" y=\"236\">the bar</text><text x=\"{Left - 6}\" y=\"24\" text-anchor=\"end\">ahead</text><text x=\"{Left - 6}\" y=\"{Top + (High / 2) + 4}\" text-anchor=\"end\">level</text><text x=\"{Left - 6}\" y=\"{Top + High - 4}\" text-anchor=\"end\">behind</text><text x=\"{Left + (Wide / 2)}\" y=\"250\" text-anchor=\"middle\">the chance that luck alone did this, less likely to the right</text>"));

            foreach (var one in own)
            {
                svg.Append(Formatted($"<a href=\"{route(one.Family, one.Proposal)}\"><circle class=\"lp-mark\" data-family=\"{Escaped(one.Family)}\" data-proposal=\"{Escaped(one.Proposal)}\" data-adjusted=\"{one.Adjusted!.Value.ToString("R", Invariant)}\" data-trimmed=\"{one.Trimmed!.Value.ToString("R", Invariant)}\"{ChangeMark(run, one)} cx=\"{Number(X(one.Adjusted.Value))}\" cy=\"{Number(Y(Lead(one)))}\" r=\"5.5\"><title>{Escaped(FamilyName(one.Family))}: {Escaped(LoopPlain.Tried(one))}. The chance it is luck: {ChanceWords.Said(one.Adjusted, LoopGate.Bar)}. {Escaped(LoopLeadSaid(one.Unit, one.Trimmed.Value))}. {Escaped(MonthVerdict(one))}.</title></circle></a>"));
            }

            return svg.Append("</svg>").ToString();
        }
    }

    // A strategy's nearest change of each stored run, newest first, each under the run that tested it. A run worked before the settings it
    // runs today is no row of it: what that run found of them is drawn nowhere.
    public string LoopByRun(IReadOnlyList<LoopNearest> runs, string? index = null, string family = "")
    {
        var html = new StringBuilder("<p class=\"lm-small\" data-summary>The nearest change of each month's run, so one that keeps coming close can be seen and given more history.</p><div class=\"tbl-wrap\"><table class=\"lm-table lp-by-run\"><thead><tr><th>Run</th><th>Nearest change</th><th>Chance it is luck</th><th>Verdict</th></tr></thead><tbody>");

        foreach (var run in runs.Where(run => index is null || run.Run is not { } worked || !OldResults.Old(worked.RunId, index, family)).OrderByDescending(run => run.Month, StringComparer.Ordinal))
        {
            var tested = index is null || run.Proposal is null ? null : PastResult.Of(index, family, run.Run?.RunId);

            html.Append(run.Proposal is { } nearest
                ? $"<tr data-month=\"{Escaped(run.Month)}\" data-adjusted=\"{nearest.Adjusted?.ToString("R", Invariant) ?? "none"}\"{tested?.Attributes}{ChangeMark(run.Run, nearest)}><td data-h=\"Run\">{Escaped(FittedMonth(run.Month))}</td><td data-h=\"Nearest change\">{Escaped(LoopPlain.Tried(nearest))}</td><td data-h=\"Chance it is luck\">{ChangeLuck(nearest)}</td><td data-h=\"Verdict\">{Escaped(MonthVerdict(nearest))}</td></tr>"
                : $"<tr data-month=\"{Escaped(run.Month)}\" data-adjusted=\"none\"><td data-h=\"Run\">{Escaped(FittedMonth(run.Month))}</td><td data-h=\"Nearest change\" class=\"muted\" colspan=\"3\">No change was tested: every search found nothing better than the rule of the day, or none ran.</td></tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // A change's test years beside today's rule, the same marks its card draws where it passed.
    public string LoopNearestYears(LoopProposalRow nearest, IReadOnlyList<LoopTestRow> years, Core.Cards.AccountSettings account) =>
        $"<p class=\"lm-small\" data-summary>{Escaped(LoopPlain.Tried(nearest))}, against today's rule on each test year.</p>" + CheckUpYears(nearest, years, account, notes: true);

    // The mean gain of each tenth of a reading's picks as ten small bars from one zero line, lowest tenth first: a swing rule's per
    // $1 risked, and a book's in points of the buy, which the run stores as shares of it.
    static string TenthBars(IReadOnlyList<double?> stored, bool book)
    {
        double?[] tenths = [.. stored.Select(tenth => book ? tenth * 100 : tenth)];
        const int Each = 36;
        const int Bars = 30;
        const int Height = 44;
        var width = tenths.Length * Each;
        var most = tenths.Where(tenth => tenth is not null).Select(tenth => Math.Abs(tenth!.Value)).DefaultIfEmpty(0).Max();
        var html = new StringBuilder(Formatted($"<svg class=\"lp-tenths\" viewBox=\"0 0 {width} {Height}\" width=\"{width}\" height=\"{Height}\" role=\"img\" aria-label=\"Ten bars, the lowest tenth first\"><line x1=\"0\" y1=\"{Bars / 2}\" x2=\"{width}\" y2=\"{Bars / 2}\"/>"));

        // see: A difference that rounds to nought is drawn with no sign and called neither less nor worse
        foreach (var (tenth, at) in tenths.Select((tenth, at) => (tenth is { } read && Unsigned(read, 2) == 0 ? 0 : tenth, at)))
        {
            var kind = tenth switch { null => "none", < 0 => "loss", > 0 => "gain", _ => "nought" };

            if (tenth is { } held and not 0 && most > 0)
            {
                var length = Math.Abs(held) / most * ((Bars / 2) - 1);

                html.Append(Formatted($"<rect class=\"{kind}\" x=\"{(at * Each) + 9}\" y=\"{Number(held < 0 ? Bars / 2.0 : (Bars / 2.0) - length)}\" width=\"18\" height=\"{Number(length)}\"/>"));
            }

            html.Append(Formatted($"<text class=\"{kind}\" x=\"{(at * Each) + (Each / 2)}\" y=\"{Height - 3}\" text-anchor=\"middle\">{(tenth is not { } said ? "none" : book ? said.ToString("+0.00;-0.00;0.00", Invariant) : EquityBrief.Core.SignedFigure.Of(said, EquityBrief.Core.SignedFigure.Cents))}</text>"));
        }

        return html.Append("</svg>").ToString();
    }
}
