using System.Text;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Returns;

namespace EquityBrief.Web.Marks;

// From 21.10 one version-choosing procedure as the newest per-rule test on an index walked it: its family and name, what
// it does with the version it would run now, its trades over the test years, its adjusted p, whether it passed, and why
// the history could not walk it where it could not.
public sealed record LoopChoiceView(string Family, string Rule, string Words, int? Units, double? Adjusted, bool Passed, string? Why)
{
    // The test that walked it.
    public string? Run { get; init; }
}

// What a Loop page draws of the operator's word: every decision on the index with what the apply step did, the settings
// approvals stored, the live alarm's periods, and the index's newest run, the one whose proposals are put to the operator;
// from 20.8 the local model's cutoff, and from its correction of 2026-10-19 the run's test years, which a proposal reading a
// release reading is held back by; and whether every change of a strategy is refused, which offers no approval.
public sealed record LoopDecided(
    IReadOnlyList<LoopDecisionRow> Decisions,
    IReadOnlyList<LoopSettingRow> Settings,
    IReadOnlyList<LoopAlarmRow> Alarms,
    string? Newest,
    DateOnly? Cutoff = null,
    IReadOnlyList<LoopTestRow>? Tests = null,
    IReadOnlySet<string>? Registered = null,
    bool Refused = false)
{
    // The changes the operator gave their word on by themselves.
    public IReadOnlyList<LoopOwnWord> Own { get; init; } = [];
}

// A change the operator gave their word on by itself, where no monthly run put it to them: its strategy and the revision it started.
public sealed record LoopOwnWord(string Family, Core.Paper.RevisionView Revision);

// The Loop page's marks: a family's rule today in the words its run stored, and each proposal tested against it, its
// change, its verdict part by part and its test years with the setting each fold's learning years chose. Every figure
// is read off the tester's rows; the marks draw and compute none.
// see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs
// see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year
public sealed partial class MarkRenderer
{
    public const string LoopPoints = "points";

    // A figure a trade or a month makes, in its unit: a book's in points of the buy, a swing family's in risks. A total is
    // never drawn this way, since "per $1 risked" over many trades reads as a rate.
    static string LoopFigure(string unit, double? value) =>
        value is not { } held
            ? "<span class=\"degraded\">none</span>"
            : unit == LoopPoints
                ? SignedTwo(held * 100) + " points"
                : SignedTwo(held) + " risks";

    // The size of a difference a test can find, which has no direction, and one under the smallest figure drawn said as under it.
    static string Detected(string unit, double size)
    {
        var drawn = Unsigned(Math.Abs(unit == LoopPoints ? size * 100 : size), 2);

        return drawn == 0 ? "under " + LoopSize(unit, 0.01) : "about " + LoopSize(unit, drawn);
    }

    static string LoopSize(string unit, double size) => Formatted($"{size:0.00}") + (unit == LoopPoints ? " points" : " risks");

    // A total or the difference of two, said as a total: a swing family's as the money made with $1 risked on each trade,
    // a book's as its points added over its months.
    static string LoopTotal(string unit, double? total, int? units = null) =>
        total is not { } held
            ? "<span class=\"degraded\">none</span>"
            : SignedFigure(unit == LoopPoints ? held * 100 : held, 2, LoopAmount(unit, held)) + (unit == LoopPoints ? " points" : string.Empty) + LoopOver(unit, units);

    // The same total with no markup, for a title or a tooltip.
    static string LoopTotalSaid(string unit, double total, int? units) =>
        LoopAmount(unit, total) + (unit == LoopPoints ? " points" : string.Empty) + LoopOver(unit, units);

    // What a change's lead over today's rule is drawn without, said wherever a lead is drawn.
    public static string LoopLeavesOut => Formatted($"with the {LoopScreens.LeftOut} biggest results on each side left out");

    // The columns a lead stands in are headed short on a wide screen, the whole wording opened by the heading and drawn on a phone.
    static string LoopLeadShort => Formatted($"Ahead, {LoopScreens.LeftOut} biggest left out");

    static string LoopLeadHeading => "Ahead of today's rule, " + LoopLeavesOut;

    // A change's lead over today's rule as the tester stores it, its biggest results left out, so it is never said to be in all.
    static string LoopLead(string unit, double? lead) =>
        lead is not { } held
            ? "<span class=\"degraded\">none</span>"
            : SignedFigure(unit == LoopPoints ? held * 100 : held, 2, LoopAmount(unit, held)) + LeadUnit(unit);

    static string LoopLeadSaid(string unit, double lead) =>
        LoopAmount(unit, lead) + LeadUnit(unit) + " against today's rule " + LoopLeavesOut;

    static string LeadUnit(string unit) => unit == LoopPoints ? " points" : " risking $1 on each trade";

    static string LoopAmount(string unit, double total) =>
        unit == LoopPoints
            ? Unsigned(total * 100, 2).ToString("+#,##0.00;-#,##0.00;0.00", Invariant)
            : EquityBrief.Core.SignedFigure.Of(total, EquityBrief.Core.SignedFigure.Money);

    static string LoopOver(string unit, int? units) => (unit == LoopPoints, units) switch
    {
        (true, null) => " in all",
        (true, 0) => " in all, with no month",
        (true, { } held) => " in all over " + LoopCount(unit, held),
        (false, null) => " in all, risking $1 on each trade",
        (false, 0) => " in all, with no trade",
        (false, 1) => " in all, risking $1 on 1 trade",
        (false, { } held) => " in all, risking $1 on each of " + LoopCount(unit, held),
    };

    // How many trades a swing family's result ran over, or months a book's.
    static string LoopCount(string unit, int count) =>
        count.ToString("#,##0", Invariant) + (unit == LoopPoints ? (count == 1 ? " month" : " months") : (count == 1 ? " trade" : " trades"));

    // The rule a family's proposals were tested against, in the words the run stored.
    public string LoopRule(string family, string? current) =>
        current is null
            ? $"<p class=\"degraded\" data-loop-rule=\"none\" data-family=\"{Escaped(family)}\">No procedure was tested for this family in this run, so no rule is read here.</p>"
            : $"<p class=\"loop-rule\" data-family=\"{Escaped(family)}\" data-rule=\"{Escaped(current)}\"><b>The rule the test measured.</b> {WithSignedFigures(Capitalised(RuleMeasured(current)))}</p>";

    // The rule a run measured in its stored words, without the swing filter's own count of its changes, which is no revision
    // any page names.
    static string RuleMeasured(string current) => StoredFilterVersion().Replace(current, string.Empty);

    [System.Text.RegularExpressions.GeneratedRegex(@" at version \d+")]
    private static partial System.Text.RegularExpressions.Regex StoredFilterVersion();

    // What the autopsy read of a family's finished trades in the run, a line a figure, none where it read none.
    public string LoopFindings(string family, IReadOnlyList<LoopFindingRow> findings) =>
        findings.Count == 0
            ? string.Empty
            : $"<div class=\"loop-findings\" data-family=\"{Escaped(family)}\" data-figures=\"{findings.Count}\"><p><b>What the rule's finished trades did.</b></p><ul>"
                + string.Concat(findings.Select(finding => $"<li data-figure=\"{Escaped(finding.Figure)}\" data-value=\"{(finding.Value is { } value ? value.ToString("R", Invariant) : "none")}\" data-trades=\"{finding.Trades}\">{WithSignedFigures(Capitalised(finding.Words))}.</li>"))
                + "</ul></div>";

    // Each reading's spread over a family's finished listings in the run, in a section folded shut, a row a reading;
    // none where the run stored none for the family.
    // see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search
    public string LoopReadings(string family, IReadOnlyList<LoopReadingRow> spreads)
    {
        if (spreads.Count == 0)
        {
            return string.Empty;
        }

        static string Figure(double? value, string format) => value is { } held ? held.ToString(format, Invariant) : "none";

        var html = new StringBuilder();
        var book = IsBook(family);
        var tenths = book ? "Gain by tenth, points" : "Gain by tenth";

        html.Append(Invariant, $"<details class=\"loop-readings\" data-family=\"{Escaped(family)}\" data-readings=\"{spreads.Count}\"><summary>Each reading, winners against losers</summary>");
        html.Append("<div class=\"tbl-wrap\"><table class=\"loop-reading-table\"" + RepeatedRows.Records(RepeatedRows.Readings) + "><thead><tr>");
        html.Append(TippedHeading("Reading", "the reading of the ledger's catalogue, read on each listing's session as the night reads it"));
        html.Append(TippedHeading("Listings", "the finished listings holding the reading, those that beat the same plan on every member that night and those that did not", "r"));
        html.Append(TippedHeading("Winners' median", "the median of the reading among the listings that beat the same plan on every member", "r"));
        html.Append(TippedHeading("Losers' median", "the median of the reading among the others", "r"));
        html.Append(Meanings.Short(tenths, book ? "Edge by tenth, in points" : "Edge by tenth", null, "the mean edge after costs, " + (book ? "in points of the buy" : "per $1 risked") + ", of each tenth of the listings in the reading's order, lowest first"));
        html.Append("</tr></thead><tbody>");

        foreach (var spread in spreads)
        {
            var deciles = string.Join(" ", spread.Deciles.Select(decile => Figure(decile, "+0.00;-0.00;0.00")));

            html.Append(Invariant, $"<tr data-reading=\"{Escaped(spread.Reading)}\" data-units=\"{spread.Units}\" data-winners=\"{spread.Winners}\" data-losers=\"{spread.Losers}\">");
            html.Append(Invariant, $"<td data-h=\"Reading\">{Escaped(spread.Reading)}</td>");
            html.Append(Invariant, $"<td class=\"r num\" data-h=\"Picks\">{spread.Units}: {spread.Winners} won, {spread.Losers} did not</td>");
            html.Append(Invariant, $"<td class=\"r num\" data-h=\"Winners' median\">{Figure(spread.WinnersMedian, "0.####")}</td><td class=\"r num\" data-h=\"Losers' median\">{Figure(spread.LosersMedian, "0.####")}</td>");
            html.Append(Invariant, $"<td class=\"num\" data-h=\"{tenths}\" data-deciles=\"{Escaped(deciles)}\">{TenthBars(spread.Deciles, book)}</td></tr>");
        }

        html.Append("</tbody></table></div></details>");

        return html.ToString();
    }

    // A family's learned score in the run, drawn only where the run brought the score's proposals for it: its weight in
    // words with its hash, the words saying it has not passed the tester on this index until one of its proposals did,
    // and from then the rank each of tonight's cards carries under it, read off the cards and never worked out here.
    // see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index
    // From 21.10 a family's versions chosen by their recent record, as the newest per-rule test on the index walked them:
    // a row a window with what it does in words, the version it would run now and the months it switched among them, its
    // trades over the test years, its chance of luck and whether it passed against staying with the live rule; and that an
    // approval of one waits on the operator's word. Nothing where the test walked none for the family.
    // see: A family's version is chosen each month by its recent record as a procedure judged against staying with the live rule, and an approval of it waits on the operator's word
    public string LoopChoices(string family, IReadOnlyList<LoopChoiceView> choices)
    {
        var own = choices.Where(choice => choice.Family == family).ToArray();

        if (own.Length == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder();

        html.Append(Invariant, $"<div class=\"loop-choices\" data-family=\"{Escaped(family)}\" data-choices=\"{own.Length}\"><h5>Choosing a variant by its recent record</h5>");
        html.Append("<div class=\"tbl-wrap\"><table class=\"loop-choices-table\"><thead><tr><th>Procedure</th><th>What it does</th><th class=\"r\">Trades</th><th>Could this be luck</th><th>Beat staying put</th></tr></thead><tbody>");

        foreach (var choice in own)
        {
            html.Append(Invariant, $"<tr data-choice=\"{Escaped(choice.Rule)}\" data-passed=\"{Flag(choice.Passed)}\"><td>{Escaped(ProcedureWords(choice.Rule))}</td><td>{Escaped(EquityBrief.Web.Marks.ReaderWords.Plain(CountsInWords(choice.Words)))}</td>");
            html.Append(Invariant, $"<td class=\"r num\">{(choice.Units is { } units ? units.ToString(Invariant) : "none")}</td><td>{ChanceMark.Draw(choice.Adjusted, LoopGate.Bar)}</td><td>{(choice.Why is { } why ? Escaped(CountsInWords(why)) : choice.Passed ? "yes" : "no")}</td></tr>");
        }

        html.Append("</tbody></table></div><p class=\"loop-choices-note\">Each walks the setup's own variants and switches to the one with the best recent record each month. Making one the way the setup runs waits on your word; there is no press for it here.</p></div>");

        return html.ToString();
    }

    // A procedure's name as the per-rule test stores it, drawn in the page's words of a variant; the stored name stands in
    // the row's data.
    // see: The Improvement loop names a setup's revision and its variants in Paper trading's words
    public static string ProcedureWords(string rule) =>
        rule.StartsWith(VersionChoices.Prefix, StringComparison.Ordinal) ? "choosing a variant by its record over " + rule[VersionChoices.Prefix.Length..] : rule;

    public string LoopScore(string family, IReadOnlyList<LoopProposalRow> proposals, LoopModelRow? model, IReadOnlyList<LoopRankRow> ranks, string? month = null)
    {
        var scored = proposals.Where(proposal => proposal.Proposal.StartsWith(RidgeScore.Proposal, StringComparison.Ordinal)).ToArray();

        if (scored.Length == 0)
        {
            return string.Empty;
        }

        var validated = scored.Any(proposal => proposal.Passed);
        var html = new StringBuilder();

        html.Append(Invariant, $"<div class=\"loop-score\" data-family=\"{Escaped(family)}\" data-validated=\"{(validated ? 1 : 0)}\" data-hash=\"{Escaped(model?.Hash ?? "none")}\">");
        // The score is named by the month it was fitted in, its stored hash on the line's attribute alone.
        html.Append(model is { } held
            ? Formatted($"<p class=\"loop-model\" data-setups=\"{held.Setups}\" data-hash=\"{Escaped(held.Hash)}\"><b>The learned score{(FittedIn(month) is { } fitted ? ", fitted " + fitted : string.Empty)}.</b> {WithSignedFigures(Capitalised(held.Words))}; fitted on the setups that ended before {held.LearnedBefore.ToString("yyyy-MM-dd", Invariant)}.</p>")
            : "<p class=\"loop-model degraded\" data-setups=\"none\"><b>The learned score.</b> No score was fitted on all finished data in this run: too few of the ledger's finished setups held every reading it weighs.</p>");

        if (!validated)
        {
            html.Append(Invariant, $"<p class=\"loop-rank degraded\" data-rank=\"none\">{Escaped(EquityBrief.Core.Cards.CardSimilar.NotValidated)}.</p></div>");

            return html.ToString();
        }

        var ranked = ranks.Where(rank => rank.Rank is not null).ToArray();

        html.Append(ranked.Length == 0
            ? "<p class=\"loop-rank\" data-ranks=\"0\">Passed the tester on this index in this run; no card tonight carries a rank under it.</p>"
            : Formatted($"<p class=\"loop-rank\" data-ranks=\"{ranked.Length}\">Passed the tester on this index in this run; tonight's cards rank at ")
                + string.Join(", ", ranked.Select(rank => Formatted($"<span data-ticker=\"{Escaped(rank.Ticker)}\" data-rank=\"{rank.Rank}\">{Escaped(rank.Ticker)}, hundredth {rank.Rank}</span>")))
                + ".</p>");
        html.Append("</div>");

        return html.ToString();
    }

    // A run's month as words, 2026-10 as October 2026; none where the month cannot be read.
    static string? FittedIn(string? month) =>
        month is not null && DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var first)
            ? first.ToString("MMMM yyyy", Invariant)
            : null;

    // The Loop page's two presses, which the read surface maps.
    public const string LoopDecideRoute = "/loop/decide/";

    public const string LoopRestoreRoute = "/loop/restore/";

    // The day an instant fell on in New York; a day stored alone is that day.
    static string DayOf(string instant) =>
        instant.Length > 10 && DateTimeOffset.TryParse(instant, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var at)
            ? EquityBrief.Core.Time.SessionZones.NewYorkDay(at).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            : instant.Length >= 10 ? instant[..10] : instant;

    // An instant's day as a page says it, "13 Nov 2026"; the instant as it stands where it names no day.
    static string DaySaid(string instant) =>
        DateOnly.TryParseExact(DayOf(instant), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) ? LongDay(day) : instant;

    // A run in the reader's words: the day its identifier says it started, or the identifier where it says none.
    static string RunSaid(string run) =>
        DateTime.TryParseExact(run.Split('-')[^1], "yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var started)
            ? "the run of " + started.ToString("d MMM yyyy", Invariant)
            : run;

    // The operator's word on one proposal: what was decided and what the apply step did with it; for a proposal of the
    // index's newest run that passed and states a change, the Approve and Decline presses, or why none is offered; and
    // a proposal declined before over fewer blocks put again with the line that says so.
    // see: An approved change is applied by the night's own build on the index it was approved on alone
    // see: A declined proposal is put again once a new complete block has been added since the decline and it passes with that block
    public string LoopDecision(string index, LoopRunRow run, LoopProposalRow proposal, LoopDecided decided, LoopProposalRow? put = null, EquityBrief.Core.Paper.RevisionView? trading = null)
    {
        var key = proposal.Family + "|" + proposal.Proposal;
        var mine = decided.Decisions.FirstOrDefault(one => one.Run == run.RunId && one.Family == proposal.Family && one.Proposal == proposal.Proposal);

        if (mine is null && (!proposal.Passed || proposal.Change is null))
        {
            return string.Empty;
        }

        var html = new StringBuilder();

        html.Append(Invariant, $"<div class=\"loop-decision\" data-loop-key=\"{Escaped(key)}\">");

        // see: An approval the operator did not give is never counted as theirs and its entry says so
        if (mine?.Withdrawal is not null)
        {
            html.Append($"<p class=\"loop-decided\" data-decision=\"withdrawn\"><b>{NotApproved}.</b> {Escaped(NotYours(mine, trading))}</p>");
        }
        else if (mine is not null)
        {
            html.Append(mine.Decision == LoopDecisions.Declined
                ? $"<p class=\"loop-decided\" data-decision=\"declined\"><b>Declined</b> on {Escaped(DaySaid(mine.DecidedAt))}: {Escaped(mine.Reason ?? string.Empty)}. It changes nothing.</p>"
                : $"<p class=\"loop-decided\" data-decision=\"approved\" data-outcome=\"{Escaped(mine.Outcome ?? "waiting")}\"><b>Approved</b> on {Escaped(DaySaid(mine.DecidedAt))}. "
                    + (mine.Outcome switch
                    {
                        LoopDecisions.Applied => $"Applied on {Escaped(DaySaid(mine.AppliedAt ?? string.Empty))}: {Escaped(App.IdeaWords.WithoutCode(mine.Words ?? string.Empty))}.",
                        LoopDecisions.Refused => $"Not applied: {Escaped(App.IdeaWords.WithoutCode(mine.Words ?? string.Empty))}.",
                        _ when decided.Refused => $"It is refused before the next night: {Escaped(EquityBrief.Core.Candidates.RuleFreezeDates.ChangeRefused)}.",
                        _ => "It is applied before the next night.",
                    })
                    + "</p>");
        }
        else if (run.RunId != decided.Newest)
        {
            html.Append("<p class=\"degraded\" data-decision=\"older-run\">A newer run stands for this index, and its proposals are the ones put to you.</p>");
        }
        else if (LoopDecisions.Refusal(index, proposal.Family, decided.Registered?.Contains(proposal.Family) == true) is { } refused)
        {
            html.Append($"<p class=\"degraded\" data-decision=\"not-offered\">Approve is not offered here: {Escaped(refused)}.</p>");
        }
        else
        {
            var before = decided.Decisions
                .Where(one => one.Run != run.RunId && one.Family == proposal.Family && one.Proposal == proposal.Proposal && one.Decision == LoopDecisions.Declined && one.Change == proposal.Change)
                .OrderByDescending(one => one.Blocks ?? 0)
                .FirstOrDefault();
            var approvedInRun = decided.Decisions.Any(one => one.Run == run.RunId && one.Family == proposal.Family && one.Decision == LoopDecisions.Approved);

            if (before is not null && !LoopDecisions.PutAgain(before.Blocks ?? 0, proposal.Blocks, passedNow: true))
            {
                html.Append(Formatted($"<p class=\"loop-decided\" data-decision=\"declined-before\"><b>Declined</b> on {Escaped(DaySaid(before.DecidedAt))} over {before.Blocks ?? 0} blocks: {Escaped(before.Reason ?? string.Empty)}. It is put to you again once a later run reads a new complete block and it passes with that block.</p>"));
            }
            else if (HeldByCutoff(proposal, decided) && decided.Cutoff is { } cutoff)
            {
                html.Append($"<p class=\"degraded\" data-decision=\"held-cutoff\">{Escaped(LoopDecisions.HeldByCutoffWords(cutoff))}</p>");
            }
            else if (approvedInRun)
            {
                html.Append("<p class=\"degraded\" data-decision=\"one-a-run\">Another change to this family was approved in this run, and one change a family a run is applied.</p>");
            }
            else if (put is not null && put.Proposal != proposal.Proposal)
            {
                html.Append($"<p class=\"degraded\" data-decision=\"not-put\">Not put to you: this run puts the family's strongest proposal that passed to you, {Escaped(put.Proposal)}.</p>");
            }
            else
            {
                if (before is not null)
                {
                    html.Append(Formatted($"<p class=\"loop-decided\" data-decision=\"put-again\"><b>Put to you again:</b> declined on {Escaped(DaySaid(before.DecidedAt))} over {before.Blocks ?? 0} blocks, and this run reads {proposal.Blocks}.</p>"));
                }

                var action = $"{LoopDecideRoute}{Uri.EscapeDataString(index)}/{Uri.EscapeDataString(run.RunId)}/{Uri.EscapeDataString(proposal.Family)}";
                var hidden = $"<input type=\"hidden\" name=\"proposal\" value=\"{Escaped(proposal.Proposal)}\">";

                // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
                if (proposal.LeftOut is null)
                {
                    html.Append($"<p class=\"degraded\" data-decision=\"counts-refused\">Approve is not offered. {Escaped(LeftOutCounts.CountsThem)}. Decline to record why not; it changes nothing.</p>");
                }

                // see: An approval inside the rule freeze is refused and replaces no live rule
                // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
                else if (decided.Refused)
                {
                    html.Append($"<p class=\"degraded\" data-decision=\"changes-refused\">Approve is not offered: {Escaped(EquityBrief.Core.Candidates.RuleFreezeDates.ChangeRefused)}. Decline to record why not; it changes nothing.</p>");
                }
                else
                {
                    html.Append($"<p class=\"loop-ask\">Approve to apply this change before the next night, on this index alone; decline to leave the rule as it stands.</p>");
                    html.Append($"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\">{hidden}<input type=\"hidden\" name=\"decision\" value=\"approve\"><button type=\"submit\">Approve</button></form>");
                }

                html.Append($"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\">{hidden}<input type=\"hidden\" name=\"decision\" value=\"decline\"><label>Reason <input name=\"reason\" required></label> <button type=\"submit\">Decline</button></form>");
            }
        }

        html.Append("<p class=\"loop-said\" aria-live=\"polite\"></p></div>");

        return html.ToString();
    }

    // Whether a proposal is held back from being put on this run: by an earlier run's decline, or from the 20.8 correction
    // of 2026-10-19 by the local model's cutoff.
    public static bool HeldBack(LoopRunRow run, LoopProposalRow proposal, LoopDecided decided) =>
        Declined(run, proposal, decided) || HeldByCutoff(proposal, decided);

    // Whether an earlier run's decline of the same proposal and change holds it back on this run: it was declined over
    // at least as many blocks as this run reads.
    // see: A declined proposal is put again once a new complete block has been added since the decline and it passes with that block
    public static bool Declined(LoopRunRow run, LoopProposalRow proposal, LoopDecided decided) =>
        decided.Decisions
            .Where(one => one.Run != run.RunId && one.Family == proposal.Family && one.Proposal == proposal.Proposal && one.Decision == LoopDecisions.Declined && one.Change == proposal.Change)
            .Select(one => one.Blocks ?? 0)
            .DefaultIfEmpty(-1)
            .Max() is var declined && declined >= 0 && !LoopDecisions.PutAgain(declined, proposal.Blocks, passedNow: true);

    // Whether the local model's cutoff holds a proposal back, read over the run's own test years for it.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    public static bool HeldByCutoff(LoopProposalRow proposal, LoopDecided decided) =>
        LoopDecisions.HeldByCutoff(proposal.Words, YearsOf(proposal, decided.Tests ?? []), decided.Cutoff);

    static IEnumerable<(int Year, int Units, double Proposed, double Current)> YearsOf(LoopProposalRow proposal, IEnumerable<LoopTestRow> years) =>
        years.Where(year => year.Family == proposal.Family && year.Proposal == proposal.Proposal).Select(year => (year.Year, year.ProposedUnits, year.ProposedTotal, year.CurrentTotal));

    // Every decision on the index and every change the operator gave their word on by itself, newest first, with what came of each, and
    // every setting approvals stored, each family's newest first; none where none of them holds a row.
    public string LoopHistory(LoopDecided decided, IReadOnlyDictionary<string, LoopStanding>? standings = null, IReadOnlyDictionary<string, (ChangeNeed Need, string Href)>? needs = null)
    {
        if (decided.Decisions.Count == 0 && decided.Settings.Count == 0 && decided.Own.Count == 0)
        {
            return "<p class=\"degraded\" data-loop-history=\"none\">No proposal on this index holds your word yet, and no approval has changed a rule here.</p>";
        }

        var html = new StringBuilder();

        if (decided.Settings.Count > 0)
        {
            html.Append(Invariant, $"<div class=\"loop-settings\" data-settings=\"{decided.Settings.Count}\"><p><b>The settings approvals stored.</b> Each family stands at its newest.</p><ul>");

            foreach (var setting in decided.Settings)
            {
                html.Append(Invariant, $"<li data-setting=\"{setting.Id}\" data-family=\"{Escaped(setting.Family)}\">The {Escaped(setting.Family)}, change {setting.Id} on {Escaped(DaySaid(setting.SetAt))}: {Escaped(setting.Words)}, from {Escaped(setting.Proposal)} of run {Escaped(setting.Run)}.</li>");
            }

            html.Append("</ul></div>");
        }

        if (decided.Decisions.Count > 0 || decided.Own.Count > 0)
        {
            var rows = decided.Own.Select(one => (Day: DayOf(one.Revision.From), Row: OwnWordRow(one))).ToList();

            html.Append(Invariant, $"<ul class=\"loop-decisions\" data-decisions=\"{decided.Decisions.Count}\" data-own=\"{decided.Own.Count}\">");

            foreach (var one in decided.Decisions)
            {
                var row = new StringBuilder();
                var (word, kind) = one.Decision == LoopDecisions.Declined ? ("Declined", "declined")
                    : one.Withdrawal is not null ? (NotApproved, "withdrawn")
                    : ("Approved", "approved");
                var (need, href) = one.Withdrawal is not null && needs is not null && needs.TryGetValue(App.SinglePageApp.PaperSinceKey(one.Family, one.Proposal), out var waits) ? waits : (ChangeNeeds.Given(one), string.Empty);
                var came = one.Decision == LoopDecisions.Declined ? "Nothing, as declined"
                    : one.Outcome switch
                    {
                        LoopDecisions.Applied when one.Withdrawal is not null => NotYours(one, standings?.GetValueOrDefault(one.Family)?.Trading),
                        LoopDecisions.Applied => $"Applied on {DaySaid(one.AppliedAt ?? string.Empty)}: {App.IdeaWords.WithoutCode(one.Words ?? string.Empty)}",
                        LoopDecisions.Refused => $"Not applied: {App.IdeaWords.WithoutCode(one.Words ?? string.Empty)}",
                        _ => "Waiting for the next night",
                    };

                row.Append($"<li data-run=\"{Escaped(one.Run)}\" data-family=\"{Escaped(one.Family)}\" data-decision=\"{Escaped(one.Withdrawal is null ? one.Decision : "withdrawn")}\" data-outcome=\"{Escaped(one.Outcome ?? "waiting")}\">");
                row.Append(NeedLine(need, href));
                row.Append($"<p class=\"ld-head\"><span class=\"num\" data-part=\"decided\">{Escaped(DaySaid(one.DecidedAt))}</span>{FamilyMark(one.Family)}<span class=\"pill cu-state\" data-state=\"{kind}\" data-part=\"word\">{word}</span></p><dl>");
                row.Append($"<dt>Change tried</dt><dd data-part=\"change\">{Escaped(Capitalised(one.Proposal))}, {Escaped(RunSaid(one.Run))}</dd>");
                row.Append(one.Decision == LoopDecisions.Declined ? $"<dt>Why you declined it</dt><dd data-part=\"reason\">{Escaped(one.Reason ?? "no reason was recorded")}</dd>"
                    : string.Empty);
                row.Append($"<dt>What came of it</dt><dd data-part=\"came\">{ListedReadings(came)}</dd></dl></li>");
                rows.Add((one.DecidedAt[..DayLength], row.ToString()));
            }

            html.AppendJoin(string.Empty, rows.OrderByDescending(one => one.Day, StringComparer.Ordinal).Select(one => one.Row)).Append("</ul>");
        }

        return html.ToString();
    }

    // The day at the head of a stored instant.
    const int DayLength = 10;

    // A change the operator gave their word on by itself: what it changed, off the committed reason of the revision it started, and the
    // nights it runs or ran as that revision.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    static string OwnWordRow(LoopOwnWord one)
    {
        var revision = one.Revision;
        var changed = (revision.Reason?.Why ?? string.Empty).Replace(", on the operator's word", string.Empty, StringComparison.Ordinal);
        var came = $"{FamilyName(one.Family)} "
            + (revision.Until is { } until
                ? $"ran it as {revision.Name.ToLowerInvariant()} from {Core.Paper.RevisionView.Ran(revision.From, until)}."
                : $"runs it as {revision.Name.ToLowerInvariant()} from the night of {Core.Paper.RevisionView.Day(revision.From)}.");

        return $"<li data-own-word=\"{DayOf(revision.From)}\" data-family=\"{Escaped(one.Family)}\" data-decision=\"{LoopDecisions.Approved}\" data-outcome=\"{LoopDecisions.Applied}\">"
            + NeedLine(ChangeNeeds.OnTheirWord, string.Empty)
            + $"<p class=\"ld-head\"><span class=\"num\" data-part=\"decided\">{Core.Paper.RevisionView.Day(revision.From)}</span>{FamilyMark(one.Family)}<span class=\"pill cu-state\" data-state=\"approved\" data-part=\"word\">Approved</span></p>"
            + $"<dl><dt>What it changed</dt><dd data-part=\"change\">{Escaped(changed)}</dd><dt>What came of it</dt><dd data-part=\"came\">{Escaped(came)}</dd></dl></li>";
    }

    // The live alarm on the index: each family's periods against the low its reference gives at their own count, the
    // newest first in the line above them, a family flagged on its newest period with the restore waiting for approval
    // where an approval changed it and saying nothing is to restore where none did. A swing family's mean edge is in
    // risks and a book's in points. The page draws the alarm's rows and computes none of them.
    // see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running
    public string LoopAlarm(string index, LoopDecided decided)
    {
        if (decided.Alarms.Count == 0)
        {
            return "<p class=\"degraded\" data-loop-alarm=\"none\">The safety alarm has read no period on this index yet: a month, or a book's quarter, is read once it has closed with every trade that ended in it holding its edge, against the newest tester run's reference.</p>";
        }

        var html = new StringBuilder();

        foreach (var family in decided.Alarms.GroupBy(one => one.Family).OrderBy(family => LoopDecisions.LoopOrderOf(family.Key)))
        {
            var periods = family.OrderByDescending(one => one.Period).ToArray();
            var newest = periods[0];
            var book = family.Key == EquityBrief.Core.Families.HeavyweightRule.Name;

            string Figure(double? value) => value is not { } held ? "none" : book
                ? SignedTwo(held * 100) + " points"
                : SignedTwo(held) + " risks";

            html.Append(Invariant, $"<div class=\"loop-alarm\" data-family=\"{Escaped(family.Key)}\" data-flagged=\"{(newest.Flagged ? 1 : 0)}\" data-periods=\"{periods.Length}\">");
            html.Append(newest.Flagged
                ? Formatted($"<p class=\"loop-flag\"><b>The {Escaped(family.Key)} rule is flagged.</b> Its edge after costs stood under its reference's low in {newest.Streak} counted {(book ? "quarters" : "months")} running, the newest {newest.Period.ToString("yyyy-MM", Invariant)}. The flag changes nothing by itself.</p>")
                : $"<p class=\"loop-flag-none\"><b>The {Escaped(family.Key)} rule is not flagged.</b></p>");

            if (newest.Flagged)
            {
                html.Append(Restore(index, family.Key, decided));
            }

            html.Append("<div class=\"tbl-wrap\"><table class=\"loop-periods\"><thead><tr>");
            html.Append(TippedHeading(book ? "Quarter" : "Month", "the period the units ended in"));
            html.Append(TippedHeading("Units", book ? "the holdings sold in the quarter" : "the trades that ended in the month", "r"));
            html.Append(TippedHeading("Mean edge", "their mean edge after costs against the same plan on every member, or a holding's against its size cut", "r"));
            html.Append(TippedHeading("Low", "the fifth percentile of the means of as many of the reference's units, drawn ten thousand times in weekly blocks", "r"));
            html.Append(TippedHeading("Read", "whether the period counted, under five units it does not, and whether it stood under the low"));
            html.Append("</tr></thead><tbody>");

            foreach (var period in periods)
            {
                var read = !period.Counted ? "not counted, too few units" : period.Under ? $"under the low, {period.Streak} running" : "at or above the low";

                html.Append(Invariant, $"<tr data-period=\"{period.Period.ToString("yyyy-MM-dd", Invariant)}\" data-units=\"{period.Units}\" data-counted=\"{(period.Counted ? 1 : 0)}\" data-under=\"{(period.Under ? 1 : 0)}\" data-streak=\"{period.Streak}\" data-reference=\"{Escaped(period.Reference)}\">");
                html.Append(Invariant, $"<td class=\"num\">{period.Period.ToString("yyyy-MM", Invariant)}</td><td class=\"r num\">{period.Units}</td><td class=\"r num\">{Figure(period.Edge)}</td><td class=\"r num\"{PastResult.Of(index, family.Key, period.Reference).Attributes}>{Figure(period.Low)}</td><td>{Escaped(read)}</td></tr>");
            }

            html.Append("</tbody></table></div></div>");
        }

        return html.ToString();
    }

    // The restore a flagged family's alarm puts: the setting before the newest change an approval stored, its press or its
    // state, or why there is nothing to restore.
    static string Restore(string index, string family, LoopDecided decided)
    {
        if (LoopDecisions.Refusal(index, family) is { } refused)
        {
            return $"<p class=\"degraded\" data-restore=\"not-offered\">No restore is offered here: {Escaped(refused)}.</p>";
        }

        if (decided.Settings.Where(one => one.Family == family).OrderByDescending(one => one.Id).FirstOrDefault() is not { } newest)
        {
            return "<p class=\"degraded\" data-restore=\"none\">Nothing to restore: no approval has changed this rule, so it stands at its own setting.</p>";
        }

        var proposal = LoopDecisions.RestoreProposal(newest.Id);

        if (decided.Decisions.FirstOrDefault(one => one.Run == LoopDecisions.RestoreRun && one.Family == family && one.Proposal == proposal) is { } restored)
        {
            return $"<p class=\"loop-decided\" data-restore=\"{Escaped(restored.Outcome ?? "waiting")}\"><b>Restore approved</b> on {Escaped(DaySaid(restored.DecidedAt))}: {Escaped(restored.Outcome is null ? "it is applied before the next night" : restored.Words ?? string.Empty)}.</p>";
        }

        // see: An approval inside the rule freeze is refused and replaces no live rule
        // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
        if (decided.Refused)
        {
            return $"<p class=\"degraded\" data-restore=\"changes-refused\">No restore is offered: {Escaped(EquityBrief.Core.Candidates.RuleFreezeDates.ChangeRefused)}.</p>";
        }

        var key = family + "|" + proposal;
        var action = $"{LoopRestoreRoute}{Uri.EscapeDataString(index)}/{Uri.EscapeDataString(family)}/{newest.Id.ToString(Invariant)}";

        return $"<div class=\"loop-decision\" data-loop-key=\"{Escaped(key)}\" data-restore=\"offered\"><p class=\"loop-ask\">A restore waits for your approval: the setting before change {newest.Id.ToString(Invariant)}, {Escaped(newest.Words)}.</p>"
            + $"<form class=\"loop-press\" method=\"post\" action=\"{Escaped(action)}\" data-loop-key=\"{Escaped(key)}\"><button type=\"submit\">Approve the restore</button></form><p class=\"loop-said\" aria-live=\"polite\"></p></div>";
    }

    // From 20.8 a change or a rule reading a release reading on each side of the local model's cutoff: from 21.17 the
    // total less the rule's over the test years from the cutoff's year, which its verdict is judged on alone, and beside it
    // over the years before, read by a model trained after them.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    // see: A rule or a change reading a release reading is judged on the test years from the model's cutoff's year alone, the earlier years printed beside it
    public string CutoffSplit(CutoffSides sides, DateOnly cutoff, string unit)
    {
        string Side(IReadOnlyList<int> years, int units, double proposed, double current) =>
            years.Count == 0
                ? "no test year"
                : Formatted($"{(years.Count == 1 ? years[0].ToString(Invariant) : $"{years.Min()} to {years.Max()}")}, {LoopTotal(unit, proposed - current, units)}");

        var before = sides.BeforeProposed - sides.BeforeCurrent;
        var after = sides.AfterProposed - sides.AfterCurrent;
        var day = cutoff.ToString("yyyy-MM-dd", Invariant);

        return Formatted($"<p class=\"loop-cutoff\" data-cutoff=\"{day}\" data-before=\"{before.ToString("R", Invariant)}\" data-after=\"{after.ToString("R", Invariant)}\"><b>Judged from the local model's cutoff of {LongDay(cutoff)}.</b> ")
            + $"It reads what the local model read of the results releases, so its verdict reads the test years from {cutoff.Year.ToString(Invariant)} alone. The total less the rule's in those years: {Side(sides.AfterYears, sides.AfterUnits, sides.AfterProposed, sides.AfterCurrent)}. "
            + $"Beside it, the years before, {ReleaseJudging.TrainedAfter}: {Side(sides.BeforeYears, sides.BeforeUnits, sides.BeforeProposed, sides.BeforeCurrent)}.</p>";
    }

    // How many trades a change's test left out of each side because the paper accounts would refuse them, or that it counts
    // such trades.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    public static string LeftOutLine(LeftOutCounts? counts) =>
        $"<p class=\"loop-left-out{(counts is null ? " degraded" : string.Empty)}\" data-left-out=\"{(counts is { } held ? Formatted($"{held.Rule} {held.Change}") : "counted")}\">{Escaped(LeftOutCounts.Said(counts))}.</p>";

    // One search in full, in the one layout every search has: what it proposed, run on all finished data, and why; its four checks
    // ticked or crossed, each with its figures against what it needed; its test years as bars and a table, each with the setting
    // chosen on the years before it; what its test can find and how steady its choice was; and, where its change reads a
    // release reading, its test years before the local model's cutoff and after it, side by side, the years after it the ones
    // relied on.
    // see: The Improvement loop stands on one row of tabs and opens on the month in one line, one strategy at a time by its pill
    public string LoopProposal(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years, DateOnly? cutoff = null, string? index = null)
    {
        var book = proposal.Unit == LoopPoints;
        var fewest = LoopScreens.Fewest(book);
        var html = new StringBuilder();

        html.Append(Invariant, $"<div class=\"loop-proposal\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\" data-passed=\"{(proposal.Passed ? 1 : 0)}\" data-years=\"{years.Count}\">");
        html.Append(proposal.Words is { } words
            ? $"<p class=\"loop-change\" data-words=\"{Escaped(words)}\"><b>Proposed, run on all finished data.</b> {WithSignedFigures(Capitalised(App.IdeaWords.DipKeys(words, index)))}</p>"
            : "<p class=\"loop-change degraded\" data-words=\"none\"><b>Proposed, run on all finished data: no change.</b> No setting had enough trades and enough good years behind it, so nothing is proposed; the test years below are what it chose year by year.</p>");

        if (proposal.Finding is { } finding)
        {
            html.Append($"<p class=\"loop-finding\" data-finding=\"{Escaped(finding)}\"><b>Why.</b> {WithSignedFigures(Capitalised(App.IdeaWords.Plain(finding)))}.</p>");
        }

        html.Append("<h5>The four checks</h5>").Append(SearchChecks(proposal, fewest));
        html.Append(proposal.Words is null ? string.Empty : LeftOutLine(proposal.LeftOut));
        html.Append("<h5>The test years</h5>").Append(LoopYearBars(proposal, years));
        html.Append(SearchYears(proposal, years, fewest, index));
        html.Append("<h5>What its test can tell</h5>");
        html.Append(proposal.Detectable is { } detectable
            ? Formatted($"<p class=\"loop-power\" data-detectable=\"{detectable.ToString("R", Invariant)}\">At this bar the gate detects a difference of {Detected(proposal.Unit, detectable)} {(book ? "a month" : "a trade")}. It finds a difference that size four times in five, worked out from how much its own results varied, and a smaller one less often.</p>")
            : "<p class=\"loop-power degraded\" data-detectable=\"none\">The blocks are too few for the gate's power to be read.</p>");
        html.Append(Steadiness(proposal, years.Count));

        if (cutoff is { } day && ReleaseJudging.Reads(proposal.Words))
        {
            html.Append(CutoffSplit(LedgerReleases.Split(YearsOf(proposal, years), day), day, proposal.Unit));

            // From the 20.8 correction of 2026-10-19 a passing proposal stating a change that the cutoff holds back says so.
            if (proposal.Passed && proposal.Change is not null && LoopDecisions.HeldByCutoff(proposal.Words, YearsOf(proposal, years), day))
            {
                html.Append($"<p class=\"loop-held-cutoff\" data-held=\"cutoff\">{Escaped(LoopDecisions.HeldByCutoffWords(day))}</p>");
            }
        }

        html.Append("</div>");

        return html.ToString();
    }

    // A search's four checks under the names every check of the loop goes by, each ticked or crossed with its figures, no line of
    // them a sentence, since every search states its own.
    static string SearchChecks(LoopProposalRow proposal, int fewest)
    {
        var book = proposal.Unit == LoopPoints;
        var trimmed = proposal.Trimmed > 0;
        var html = new StringBuilder("<ul class=\"cu-check-list loop-verdict\">");

        void Check(string part, string attributes, bool met, string title, string said) =>
            html.Append($"<li data-part=\"{part}\" {attributes} data-held=\"{(met ? 1 : 0)}\" data-met=\"{Flag(met)}\"><span class=\"cu-tick\" aria-hidden=\"true\">{(met ? "&#10003;" : "&#10007;")}</span><div><b>{Escaped(title)}</b> <span class=\"cu-met\">{(met ? "Met" : "Not met")}</span><p>{said}</p></div></li>");

        Check(
            "gate",
            $"data-adjusted=\"{(proposal.Adjusted is { } p ? p.ToString("R", Invariant) : "none")}\"",
            proposal.Gate,
            RuleVerdict.UnlikelyLuck,
            proposal.Adjusted is { } luck
                ? Formatted($"{ChanceMark.Draw(luck, LoopGate.Bar)} over {Counted(proposal.Blocks, "block", "blocks")} of 63 sessions")
                : Formatted($"not read: {Counted(proposal.Blocks, "block", "blocks")} of 63 sessions, under the {Blocks.Floor} it needs"));
        Check(
            "stable",
            Formatted($"data-counted=\"{proposal.Counted}\" data-better=\"{proposal.Better}\""),
            proposal.Stable,
            RuleVerdict.MostYears,
            Formatted($"better in {proposal.Better} of the {Counted(proposal.Counted, "complete year", "complete years")} holding {fewest} {(book ? "months" : "trades")} a side; it needed {LoopScreens.StableOf} in {LoopScreens.StableIn}, with the latest complete year counted and better"));
        Check(
            "trimmed",
            $"data-trimmed=\"{(proposal.Trimmed is { } t ? t.ToString("R", Invariant) : "none")}\"",
            trimmed,
            RuleVerdict.NotAFew,
            Formatted($"{LoopTotal(proposal.Unit, proposal.Trimmed)}, the proposal's total less the rule's with the {LoopScreens.LeftOut} largest results by size left out of each side; it needed above nothing"));
        Check(
            "counts",
            Formatted($"data-units=\"{proposal.Units}\""),
            proposal.Counts,
            RuleVerdict.EnoughHistory,
            Formatted($"{LoopCount(proposal.Unit, proposal.Units)} over the test years; it needed the {(book ? LoopScreens.BookMonths : LoopScreens.SwingTrades)} {(book ? "months a book is" : "trades a swing family is")} judged on"));

        return html.Append("</ul>").ToString();
    }

    // A search's test years, each with the setting chosen on the years before it, today's rule and the chosen setting, and whether
    // it was better in a year that counts.
    static string SearchYears(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years, int fewest, string? index)
    {
        var html = new StringBuilder();

        html.Append(Invariant, $"<div class=\"tbl-wrap\"><table class=\"loop-years\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\"><thead><tr>");
        html.Append(TippedHeading("Test year", "the test year, the newest the months since the latest complete year"));
        html.Append(TippedHeading("Chosen on the years before", "the setting the search chose on the trades that ended before the year began"));
        html.Append(TippedHeading("Today's rule", "its total edge after costs over the units it entered in the year", "r"));
        html.Append(TippedHeading("The chosen setting", "the chosen setting's total edge after costs over the units it entered in the year", "r"));
        html.Append(TippedHeading("Better?", "whether the chosen setting's total stood above today's rule's, in a year the second check counts", "r"));
        html.Append("</tr></thead><tbody>");

        foreach (var year in years)
        {
            var counted = year.Complete && year.CurrentUnits >= fewest && year.ProposedUnits >= fewest;
            var better = counted ? (year.ProposedTotal > year.CurrentTotal ? "yes" : "no") : year.Complete ? "not counted, too few" : "not counted, the year is still running";

            html.Append(Invariant, $"<tr data-year=\"{year.Year}\" data-complete=\"{(year.Complete ? 1 : 0)}\" data-current-units=\"{year.CurrentUnits}\" data-proposed-units=\"{year.ProposedUnits}\" data-current-total=\"{year.CurrentTotal.ToString("R", Invariant)}\" data-proposed-total=\"{year.ProposedTotal.ToString("R", Invariant)}\">");
            html.Append(Invariant, $"<td class=\"num\" data-h=\"Test year\">{year.Year}{(year.Complete ? string.Empty : " to date")}</td>");
            html.Append(year.Chosen is { } chosen
                ? $"<td data-h=\"Chosen on the years before\" data-chosen=\"{Escaped(chosen)}\">{WithSignedFigures(Capitalised(App.IdeaWords.DipKeys(chosen, index)))}</td>"
                : "<td data-h=\"Chosen on the years before\" data-chosen=\"none\" class=\"degraded\">none had enough trades and good years, so the year reads today's rule</td>");
            html.Append(Invariant, $"<td class=\"r num\" data-h=\"Today's rule\">{LoopTotal(proposal.Unit, year.CurrentTotal, year.CurrentUnits)}</td>");
            html.Append(Invariant, $"<td class=\"r num\" data-h=\"The chosen setting\">{LoopTotal(proposal.Unit, year.ProposedTotal, year.ProposedUnits)}</td>");
            html.Append(Invariant, $"<td class=\"r\" data-h=\"Better?\" data-better=\"{better}\">{better}</td></tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // How steady a search's choice was over the years it had never seen, by the kind of search.
    static string Steadiness(LoopProposalRow proposal, int folds)
    {
        var book = proposal.Unit == LoopPoints;
        var said = proposal.Proposal.StartsWith(RidgeScore.Proposal, StringComparison.Ordinal) || proposal.Proposal.StartsWith(TreeScore.Proposal, StringComparison.Ordinal)
            ? Formatted($"{proposal.StableFolds} of the {folds} folds held enough finished setups to fit the score on their own years before.")
            : proposal.Proposal.StartsWith(RankingChoice.Proposal, StringComparison.Ordinal)
            ? Formatted($"{proposal.StableFolds} of the {folds} folds held a score fitted on their own years before to rank by.")
            : proposal.Proposal == ExposureVariant.Proposal
            ? Formatted($"The exposure reads no setting a fold chooses, so each of the {folds} folds walks it as it stands.")
            : Formatted($"{proposal.StableFolds} of the {folds} folds chose {(book ? "the same setting as" : "within a grid step of")} the proposal on their own years before.");

        return Formatted($"<p class=\"loop-folds\" data-stable-folds=\"{proposal.StableFolds}\" data-folds=\"{folds}\">{said}</p>");
    }
}
