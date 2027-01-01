using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// What a change that reached the operator draws on the Monthly check-up: the change, its record year by year, its four
// checks and the word given or the presses asking for it, and the verdict across the three indexes beside them.
public sealed record CheckUpChange(LoopProposalRow Proposal, IReadOnlyList<LoopTestRow> Years, string Presses, LoopDecisionRow? Word, LoopPooledRow? Pooled, bool RunsBeside)
{
    // What it has done on paper since it started, drawn beneath its years; nothing where the page read no account.
    public string Paper { get; init; } = string.Empty;

    // The verdict sums' table beside its four checks, drawn beneath them; nothing where the page read no sums.
    public string Sums { get; init; } = string.Empty;

    // The line its card opens on, whether anything is needed from the operator and when; nothing where the card holds the presses.
    public ChangeNeed? Need { get; init; }

    // Where the word is given, for a card asking for it.
    public string NeedHref { get; init; } = string.Empty;

    // Each later run's test of it, the newest first, above the one that put it to the operator; none where that is the newest.
    public IReadOnlyList<ChangeTest> Later { get; init; } = [];

    // The month of the run that put it, where its tests are drawn under their months, with that run and its index.
    public string? Month { get; init; }

    public string? Run { get; init; }

    public string? Index { get; init; }

    // The account each year's difference is put into dollars on.
    public AccountSettings Account { get; init; } = AccountSettings.Example;

    // Whether its block says what its years' figures are, where the list it stands in does not say it once for them all.
    public bool Notes { get; init; } = true;

    // The revision of its strategy trading now, which the entry of an approval the operator did not give names.
    public EquityBrief.Core.Paper.RevisionView? Trading { get; init; }
}

// The page's opening: what the month tested and searched, and how many changes each state holds, read off the run and the words
// given on it.
public sealed record CheckUpState(LoopTries Tries, int Put, int Waiting, IReadOnlyList<LoopDecisionRow> Words, DateOnly Next);

// The Monthly check-up's opening card, a change that reached the operator and a strategy's page of the changes tried. The
// marks draw what the tester stored; the one working here is a stored chance read as one in so many.
// see: The Monthly check-up opens on what needs the reader and draws each setup's changes on a page of its own
public sealed partial class MarkRenderer
{
    public const string CheckUpName = LoopPlain.PageName;

    // A run's month as words, or the month as stored where it cannot be read.
    public static string FittedMonth(string month) => FittedIn(month) ?? month;

    // The sentence the page opens on and the line beneath it, by what the run holds for the operator.
    public static (string Headline, string Beneath, string State) CheckUpOpening(CheckUpState state)
    {
        if (state.Waiting > 0)
        {
            return (
                state.Waiting == 1 ? "One change is waiting for you." : Formatted($"{state.Waiting} changes are waiting for you."),
                state.Waiting == 1 ? "It passed all four checks below. Approve it or decline it." : "Each passed all four checks below. Approve or decline each one.",
                "waiting");
        }

        if (state.Words.Count == 0)
        {
            return (
                "Nothing needs you this month.",
                state.Tries switch
                {
                    { Searches: 0 } => "Nothing was tried this month.",
                    { Tested: 0 } => "No search found anything better than today's rules, so every strategy stays as it is.",
                    { Tested: 1 } => "The one change tested is not put to you, so every strategy stays as it is.",
                    { Tested: var tested } => Formatted($"None of the {tested} changes tested is put to you, so every strategy stays as it is."),
                },
                "quiet");
        }

        var newest = state.Words.OrderByDescending(word => word.DecidedAt, StringComparer.Ordinal).First();
        var day = LongDay(DateOnly.ParseExact(DayOf(newest.DecidedAt), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        var what = state.Words.Count == 1 ? "one change" : Formatted($"{state.Words.Count} changes");
        var approved = state.Words.Where(word => word.Decision == LoopDecisions.Approved && word.Withdrawal is null).ToArray();
        var withdrawn = state.Words.Where(word => word.Withdrawal is not null).ToArray();

        return (
            "Nothing needs you this month.",
            approved.Length == 0 && withdrawn.Length > 0
                ? Formatted($"An approval recorded on {day} was not yours, and it was undone on your word of {LongDay(withdrawn.Max(word => word.Withdrawal!.On))}.")
            : approved.Length == 0
                ? Formatted($"You declined {what} on {day}, so every strategy stays as it is.")
                : approved.Any(word => word.Outcome is null)
                    ? Formatted($"You approved {what} on {day}. {(approved.Length == 1 ? "It runs" : "They run")} from the next night.")
                    : Formatted($"You decided on {what}, the last on {day}. Your decisions below say what was applied."),
            "decided");
    }

    // A date as every page of the loop writes one in a sentence, "2 Jan 2027".
    static string LongDay(DateOnly day) => day.ToString("d MMM yyyy", Invariant);

    // The opening card's body: the sentence, the line beneath it and the month's counts.
    public static string CheckUpHeadline(CheckUpState state)
    {
        var (headline, beneath, kind) = CheckUpOpening(state);
        var html = new StringBuilder();

        html.Append(Formatted($"<div class=\"cu-open\" data-state=\"{kind}\" data-waiting=\"{state.Waiting}\"><h3 class=\"cu-head\" data-summary>{Escaped(headline)}</h3><p class=\"cu-beneath\">{Escaped(beneath)}</p></div>"));
        html.Append(Formatted($"<p class=\"lm-small\" data-month-counts data-tested=\"{state.Tries.Tested}\" data-searches=\"{state.Tries.Quiet}\" data-put=\"{state.Put}\" data-strategies=\"{state.Tries.Strategies}\">{Counted(state.Tries.Tested, "change", "changes")} tested, {state.Put} put to you, {Counted(state.Tries.Strategies, "strategy", "strategies")} looked at.{state.Tries.QuietSaid} The next check-up is on {LongDay(state.Next)}.</p>"));

        return html.ToString();
    }

    // What the operator's word on a change has become, as a short state for its heading and its row.
    // An approval the operator did not give reads as not approved by them, wherever it is drawn.
    // see: An approval the operator did not give is never counted as theirs and its entry says so
    public const string NotApproved = "Not approved by you";

    // An approval the operator did not give, said whole: when it was recorded, that it was not theirs, the day they had it undone
    // and what their strategy runs now.
    public static string NotYours(LoopDecisionRow word, EquityBrief.Core.Paper.RevisionView? trading)
    {
        var undone = word.Withdrawal!.On;
        var said = $"Recorded as approved on {DaySaid(word.DecidedAt)}, though you did not approve it. Undone on your word of {ShortDay(undone)}";

        return trading is not { } now ? said + "."
            : now.From >= undone ? said + $" and reversed at the next restart of the rules; {FamilyName(word.Family)} runs {now.Name.ToLowerInvariant()}, trading since {EquityBrief.Core.Paper.RevisionView.Day(now.From)}, without it."
            : said + $"; {FamilyName(word.Family)} still runs it in {now.Name.ToLowerInvariant()} until the rules next restart, when the earlier rule runs again.";
    }

    static (string Words, string Kind) WordState(LoopDecisionRow? word) => word switch
    {
        null => ("Waiting for you", "waiting"),
        { Decision: LoopDecisions.Declined } => ("Declined", "declined"),
        { Withdrawal: not null } => (NotApproved, "withdrawn"),
        { Outcome: LoopDecisions.Applied } => ("Approved and running", "applied"),
        { Outcome: LoopDecisions.Refused } => ("Approved, not applied", "refused"),
        _ => ("Approved, runs from the next night", "approved"),
    };

    // A change that reached the operator: what it does, its years against today's rule, its four checks, what the three
    // indexes together said, and its presses or the word given.
    public string CheckUpChangeBlock(CheckUpChange change)
    {
        var proposal = change.Proposal;
        var (state, kind) = change.Need is { } need ? NeedState(need, change.Word) : WordState(change.Word);
        var html = new StringBuilder();

        html.Append(Formatted($"<div class=\"cu-change\" data-family=\"{Escaped(proposal.Family)}\" data-proposal=\"{Escaped(proposal.Proposal)}\" data-state=\"{kind}\">"));
        html.Append(NeedLine(change.Need, change.NeedHref));
        html.Append(Formatted($"<div class=\"cu-change-head\">{FamilyMark(proposal.Family)}<span class=\"pill cu-state\" data-state=\"{kind}\">{Escaped(state)}</span></div>"));
        html.Append($"<p class=\"cu-what\">{Escaped(LoopPlain.Explained(proposal))}</p>");
        html.Append(change.Need is not null && change.Word?.Withdrawal is not null ? $"<p class=\"cu-beside\" data-not-yours>{Escaped(NotYours(change.Word, change.Trading))}</p>" : string.Empty);
        html.Append(ScoreReadsOfChange((change.Later.Count > 0 ? change.Later[0].Proposal : proposal).Change));

        // see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
        for (var at = 0; at < change.Later.Count; at++)
        {
            var (later, before) = (change.Later[at], at + 1 < change.Later.Count ? (change.Later[at + 1].Run.Month, change.Later[at + 1].Proposal) : (change.Month ?? string.Empty, proposal));

            html.Append(OneTest(
                PastResult.Of(later.Run.Index, proposal.Family, later.Run.RunId),
                TestHeading(later.Run.Month, later.Proposal),
                TestParts(later.Proposal, later.Years, change.Account, change.Notes && at == 0, newest: at == 0)
                    + (before.Item2.TestLeftOut ? string.Empty : $"<p class=\"cu-between\" data-between=\"{Escaped(before.Item1)}|{Escaped(later.Run.Month)}\"><b>What changed since the {Escaped(FittedMonth(before.Item1))} run.</b> {Between(before.Item1, before.Item2, later.Run.Month, later.Proposal)}</p>")));
        }

        html.Append(proposal.TestLeftOut ? string.Empty : OneTest(
            change.Month is not null && change.Index is { } index ? PastResult.Of(index, proposal.Family, change.Run) : null,
            change.Month is { } putIn ? TestHeading(putIn, proposal) : string.Empty,
            TestParts(proposal, change.Years, change.Account, change.Notes && change.Later.Count == 0, newest: change.Later.Count == 0)));
        html.Append(change.Sums);
        html.Append(change.Paper);

        if (change.Pooled is { Passed: false } pooled)
        {
            html.Append($"<p class=\"cu-weigh\" data-pooled=\"did not pass\"><b>One thing to weigh.</b> Today's rules for this strategy, added up across {Escaped(IndicesSaid(pooled.Indices))} together, did not beat luck: {ChanceWords.Said(pooled.Adjusted, LoopGate.Bar)}, better in {pooled.Better} of {Counted(pooled.Counted, "year", "years")}. That is a test of today's rules, not of this change, and it cannot stop a change, so it is shown here for you to judge.</p>");
        }

        html.Append(change.Notes ? $"<p class=\"cu-beside\">{HeadStart}</p>" : string.Empty);

        if (change.RunsBeside)
        {
            html.Append(Formatted($"<p class=\"cu-beside\">Today's rule keeps running beside the new one for {LoopDecisions.ReplacedSessions} trading days, so you can compare them.</p>"));
        }

        html.Append(change.Presses);
        html.Append("</div>");

        return html.ToString();
    }

    // The line a change's card opens on, and for one asking for the operator's word the place it is given.
    public static string NeedLine(ChangeNeed? need, string href) => need is not { } held ? string.Empty
        : $"<p class=\"cu-need\" data-need=\"{held.State}\">{(held.Asks ? $"<a href=\"{href}\">{Escaped(held.Words)}</a>" : Escaped(held.Words))}</p>";

    // A change running on paper by what it needs today, and one whose approval was not the operator's as that.
    static (string Words, string Kind) NeedState(ChangeNeed need, LoopDecisionRow? word) =>
        word?.Withdrawal is not null ? (NotApproved, "withdrawn")
        : need.State switch
        {
            ChangeNeeds.Word => ("Waiting for you", "waiting"),
            ChangeNeeds.Passed => ("Passed", "approved"),
            _ => ("On paper", "paper"),
        };

    // A run's test of a change with its heading, under the run it names, which the sweep reads; none for the run the page draws,
    // whose card names it.
    static string OneTest(PastResult? past, string heading, string parts) =>
        past is null ? heading + parts : $"<div class=\"cu-tested\"{past.Attributes}>{heading}{parts}</div>";

    // One run's test of a change under its own month: whether it passed, and for a run that counted them, that it counted trades
    // the paper accounts would refuse.
    static string TestHeading(string month, LoopProposalRow test) =>
        $"<h4 class=\"cu-test\" data-test=\"{Escaped(month)}\" data-passed=\"{(test.Passed ? 1 : 0)}\">{(test.Passed ? "Passed" : "Did not pass")} the {Escaped(FittedMonth(month))} run{(test.LeftOut is null ? ", counting trades the paper accounts would refuse" : string.Empty)}</h4>";

    public const string HeadStart = "Today's rule was picked on these same years, so it had a head start in this comparison.";

    // What the years' figures of every change in a list are, said once above it: a book's and any other strategy's apart.
    public static string YearsNotes(IReadOnlyList<LoopProposalRow> changes, AccountSettings account) =>
        $"<p class=\"cu-note\" data-years-notes>{string.Join(" ", new[] { true, false }.Where(book => changes.Any(one => one.Unit == LoopPoints == book)).Select(book => Escaped(YearsSaid(book, account))))} A year still running does not count. {HeadStart}</p>";

    static string TestParts(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years, AccountSettings account, bool notes, bool newest) =>
        "<div class=\"cu-grid\"><div class=\"cu-years\"><h4>How it would have done, year by year</h4>"
        + CheckUpYears(proposal, years, account, notes)
        + "</div><div class=\"cu-checks\"><h4>The four checks every change must pass</h4>"
        + CheckUpChecks(proposal)
        + (newest || proposal.LeftOut is not null ? LeftOutLine(proposal.LeftOut) : string.Empty)
        + "</div></div>";

    // What changed from one run's test of a change to the next's, each figure the two runs': its chance of luck, its better years,
    // its total without its biggest results and how much history stood behind it, and whether the runs counted the same trades.
    static string Between(string month, LoopProposalRow before, string laterMonth, LoopProposalRow later)
    {
        static string Luck(LoopProposalRow test) => test.Adjusted is { } chance ? ChanceWords.Odds(chance, LoopGate.Bar) : ChanceWords.Unread;
        static string Total(LoopProposalRow test) => test.Trimmed is { } trimmed ? LoopAmount(test.Unit, trimmed) + (test.Unit == LoopPoints ? " points" : string.Empty) : "none";

        var parts = new List<string>();

        void Moved(string what, string from, string to) => parts.Add(from == to ? $"{what} stayed at {to}" : $"{what} went from {from} to {to}");

        Moved("the chance it is luck", Luck(before), Luck(later));
        Moved("its better years", Formatted($"{before.Better} of {before.Counted}"), Formatted($"{later.Better} of {later.Counted}"));
        Moved("its lead without its biggest results", Total(before), Total(later));
        Moved("the history behind it", before.Units.ToString("#,##0", Invariant), LoopCount(later.Unit, later.Units));

        var counted = (before.LeftOut, later.LeftOut) switch
        {
            (null, not null) => $" The {FittedMonth(laterMonth)} run leaves out the trades the paper accounts would refuse, which the {FittedMonth(month)} run counted.",
            (not null, null) => $" The {FittedMonth(laterMonth)} run counts trades the paper accounts would refuse, which the {FittedMonth(month)} run left out.",
            _ => string.Empty,
        };

        return Escaped(Capitalised(string.Join(", ", parts[..^1]) + " and " + parts[^1]) + "." + counted);
    }

    // A change's four checks, each ticked or crossed with its figure against what it needed, each figure the tester's.
    static string CheckUpChecks(LoopProposalRow proposal)
    {
        var book = proposal.Unit == LoopPoints;
        var ahead = proposal.Trimmed is { } trimmed ? LoopTotal(proposal.Unit, trimmed) + ", ahead of today's rule with" : "No total is held against today's rule with";
        // The years' line stands as a label, without its full stop, since two changes can read the same figures.
        // see: A fact many cards state alike stays on each card as a label without its full stop
        var checks = new (string Part, bool Met, string Title, string Said)[]
        {
            ("gate", proposal.Gate, RuleVerdict.UnlikelyLuck, ChanceMark.Draw(proposal.Adjusted, LoopGate.Bar)),
            ("stable", proposal.Stable, RuleVerdict.MostYears, Formatted($"Better in {proposal.Better} of {Counted(proposal.Counted, "full year", "full years")}, where it needed {LoopScreens.StableOf} of {LoopScreens.StableIn} with the latest one better")),
            ("trimmed", proposal.Trimmed > 0, RuleVerdict.NotAFew, Formatted($"{ahead} the {LoopScreens.LeftOut} biggest results on each side taken out.")),
            ("counts", proposal.Counts, RuleVerdict.EnoughHistory, book
                ? Formatted($"{Counted(proposal.Units, "month", "months")} of results. It needed {LoopScreens.BookMonths}.")
                : Formatted($"{Counted(proposal.Units, "trade", "trades")} in all. It needed {LoopScreens.SwingTrades}.")),
        };
        var html = new StringBuilder("<ul class=\"cu-check-list\">");

        foreach (var (part, met, title, said) in checks)
        {
            html.Append(Formatted($"<li data-part=\"{part}\" data-met=\"{Flag(met)}\"><span class=\"cu-tick\" aria-hidden=\"true\">{(met ? "&#10003;" : "&#10007;")}</span><div><b>{Escaped(title)}</b> <span class=\"cu-met\">{(met ? "Met" : "Not met")}</span><p>{said}</p></div></li>"));
        }

        html.Append("</ul>");

        return html.ToString();
    }

    // What a year's difference comes to on an account: a point of a monthly strategy as 1% of the account, and a gain for each $1
    // risked as what the account risks on one trade.
    // see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
    public static decimal YearMoney(LoopProposalRow proposal, LoopTestRow year, AccountSettings account) =>
        decimal.Round(Core.Prices.Statistic.ToPrice((year.ProposedTotal - year.CurrentTotal) * (proposal.Unit == LoopPoints ? 100 : 1)) * CountedAs(proposal.Unit == LoopPoints, account), 0, MidpointRounding.AwayFromZero);

    static decimal CountedAs(bool points, AccountSettings account) => account.Size * (points ? 1m : account.RiskPercent) / 100m;

    static string WholeDollars(decimal amount) => (amount < 0m ? "-$" : amount > 0m ? "+$" : "$") + Math.Abs(amount).ToString("#,##0", Invariant);

    // Each test year as a pair of bars from one line, today's rule above and the change beneath with both figures beside
    // them and what the change adds in dollars, the year still running marked as not counted.
    static string CheckUpYears(LoopProposalRow proposal, IReadOnlyList<LoopTestRow> years, AccountSettings account, bool notes)
    {
        if (years.Count == 0)
        {
            return "<p class=\"degraded\">No test year is stored for this change.</p>";
        }

        const int Width = 510;
        const int Dollared = 90;
        const int Label = 86;
        const int Figures = 78;
        const int Row = 34;
        var book = proposal.Unit == LoopPoints;
        double Shown(double total) => book ? total * 100 : total;
        var low = Math.Min(0, years.Min(year => Math.Min(Shown(year.CurrentTotal), Shown(year.ProposedTotal))));
        var high = Math.Max(0, years.Max(year => Math.Max(Shown(year.CurrentTotal), Shown(year.ProposedTotal))));
        var span = high - low > 0 ? high - low : 1;
        var track = Width - Dollared - Label - Figures - 8;
        double X(double value) => Label + ((value - low) / span * track);
        var zero = X(0);
        var height = years.Count * Row;
        var html = new StringBuilder();

        html.Append("<p class=\"cu-legend\"><span class=\"cu-key cu-key-rule\"></span>Today's rule <span class=\"cu-key cu-key-change\"></span>With the change</p>");
        html.Append(Formatted($"<svg class=\"cu-bars\" viewBox=\"0 0 {Width} {height}\" role=\"img\" aria-label=\"Each test year, today's rule above and the change beneath\">"));
        html.Append(Formatted($"<line class=\"cu-axis\" x1=\"{Number(zero)}\" y1=\"0\" x2=\"{Number(zero)}\" y2=\"{height}\"/>"));

        foreach (var (year, at) in years.Select((year, at) => (year, at)))
        {
            var y = at * Row;

            string Bar(double value, int top, string kind) =>
                Formatted($"<rect class=\"{kind}\" x=\"{Number(Math.Min(X(value), zero))}\" y=\"{top}\" width=\"{Number(Math.Abs(X(value) - zero))}\" height=\"11\" rx=\"2\"/>");

            html.Append(Formatted($"<g data-year=\"{year.Year}\" data-complete=\"{(year.Complete ? 1 : 0)}\">"));
            html.Append(Formatted($"<text class=\"cu-year\" x=\"0\" y=\"{y + 20}\">{year.Year}{(year.Complete ? string.Empty : " so far")}</text>"));
            html.Append(Bar(Shown(year.CurrentTotal), y + 4, "cu-rule"));
            html.Append(Bar(Shown(year.ProposedTotal), y + 17, "cu-new"));
            html.Append(Formatted($"<text class=\"cu-fig\" x=\"{Width - Dollared}\" y=\"{y + 13}\" text-anchor=\"end\">{LoopAmount(proposal.Unit, year.CurrentTotal)}</text>"));
            html.Append(Formatted($"<text class=\"cu-fig cu-fig-new\" x=\"{Width - Dollared}\" y=\"{y + 27}\" text-anchor=\"end\">{LoopAmount(proposal.Unit, year.ProposedTotal)}</text>"));

            var money = YearMoney(proposal, year, account);

            html.Append(Formatted($"<text class=\"cu-money {(money < 0m ? "loss" : money > 0m ? "gain" : string.Empty)}\" data-dollars=\"{money.ToString(Invariant)}\" x=\"{Width}\" y=\"{y + 20}\" text-anchor=\"end\">{WholeDollars(money)}</text>"));
            html.Append("</g>");
        }

        html.Append("</svg>");
        html.Append(notes ? $"<p class=\"cu-note\">{Escaped(YearsSaid(book, account))}{(years.Any(year => !year.Complete) ? " A year still running does not count." : string.Empty)}</p>" : string.Empty);

        return html.ToString();
    }

    // What a year's figures are, which leave no result out as a change's lead does, what a point is, and what the dollars beside
    // them are worked from.
    static string YearsSaid(bool book, AccountSettings account) =>
        (book ? "Each year's total points ahead of the easy alternative, with no result left out, one point being 1% of the money put into a holding. " : "Each year's total gain over the easy alternative, risking $1 on each trade, with no result left out. ")
        + $"The dollars are what the change adds to a year, {(book ? "each point" : "each $1")} counted as {(book ? $"${CountedAs(true, account).ToString("#,##0.##", Invariant)}, 1% of" : $"the ${CountedAs(false, account).ToString("#,##0.##", Invariant)} one trade puts at risk on")} your account of ${account.Size.ToString("#,##0", Invariant)}.";

    // The changes tested for a strategy, under each kind of change, every row its own plain words and the tester's figures; and
    // beneath them one line naming every search that found nothing to change, as the month's page names them.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    public string CheckUpGroups(IReadOnlyList<LoopProposalRow> proposals, LoopProposalRow? put, IReadOnlyList<LoopDecisionRow> words, LoopRunRow run, string family, Func<string, string?, string> route)
    {
        var html = new StringBuilder();

        foreach (var group in LoopPlain.Groups)
        {
            var drawn = proposals.Where(proposal => LoopPlain.GroupOf(proposal.Proposal) == group && Changes(proposal)).OrderByDescending(proposal => proposal.Passed).ThenBy(proposal => proposal.Adjusted ?? 1).ToArray();

            if (drawn.Length == 0)
            {
                continue;
            }

            var passed = drawn.Count(proposal => proposal.Passed);

            html.Append(Formatted($"<details class=\"cu-group\" data-group=\"{Escaped(group)}\" data-tested=\"{drawn.Length}\" data-passed=\"{passed}\"{(passed > 0 ? " open" : string.Empty)}><summary><b>{Escaped(group)}</b> <span class=\"cu-count\">{drawn.Length} tested, {(passed == 0 ? "none" : passed.ToString(Invariant))} passed</span></summary>"));
            html.Append($"<div class=\"tbl-wrap\"><table class=\"cu-tried\"><thead><tr><th>What it tried</th><th>Chance it is luck</th><th>Better years</th>{Meanings.Short(LoopLeadShort, LoopLeadHeading, "r")}<th>Result</th></tr></thead><tbody>");

            foreach (var proposal in drawn)
            {
                var result = ResultOf(proposal, put, words);

                html.Append($"<tr data-proposal=\"{Escaped(proposal.Proposal)}\" data-passed=\"{(proposal.Passed ? 1 : 0)}\"><td>{Escaped(LoopPlain.Tried(proposal))}</td><td>{ChanceMark.Draw(proposal.Adjusted, LoopGate.Bar)}</td><td class=\"num\">{proposal.Better.ToString(Invariant)} of {proposal.Counted.ToString(Invariant)}</td><td class=\"r num\">{LoopLead(proposal.Unit, proposal.Trimmed)}</td><td class=\"cu-result\" data-result=\"{Escaped(result)}\">{Escaped(result)}</td></tr>");
            }

            html.Append("</tbody></table></div></details>");
        }

        var quietAll = proposals.Where(proposal => proposal.Words is null).ToArray();

        if (quietAll.Length > 0)
        {
            html.Append(QuietSearches(run, family, quietAll, route));
        }

        return html.ToString();

        static string ResultOf(LoopProposalRow proposal, LoopProposalRow? put, IReadOnlyList<LoopDecisionRow> words)
        {
            if (!proposal.Passed)
            {
                return "Did not pass";
            }

            if (put?.Proposal != proposal.Proposal)
            {
                return "Passed";
            }

            return words.FirstOrDefault(word => word.Family == proposal.Family && word.Proposal == proposal.Proposal) switch
            {
                null => "Passed, waiting for you",
                { Decision: LoopDecisions.Declined } => "Passed, declined",
                { Withdrawal: not null } => "Passed, not approved by you",
                _ => "Passed, approved",
            };
        }
    }

    // What a strategy's month came to, for its line on the opening page.
    public static (string Words, string Kind) CheckUpResult(LoopSummaryRow row, LoopDecisionRow? word)
    {
        if (row.Tries.Searches == 0)
        {
            return (row.Before ? "Nothing yet" : "Nothing tried", "none");
        }

        if (row.Put is null)
        {
            return ("No change", "none");
        }

        return word switch
        {
            null => ("Waiting for you", "waiting"),
            { Decision: LoopDecisions.Declined } => ("No change, you declined", "none"),
            { Withdrawal: not null } => ("No change, not approved by you", "none"),
            { Outcome: LoopDecisions.Refused } => ("No change, not applied", "none"),
            _ => ("Changed", "changed"),
        };
    }

    // The strongest change's chance against the bar and what the three indexes said, in a strategy's full workings.
    public static string CheckUpStrongest(LoopSummaryRow row)
    {
        var html = new StringBuilder("<div class=\"cu-strongest\">");

        html.Append(row.Strongest is { } strongest
            ? Formatted($"<p><b>The strongest change tried.</b> {ChanceMark.Draw(strongest.Adjusted, LoopGate.Bar)} <span class=\"loop-better\" data-better=\"{strongest.Better}\" data-counted=\"{strongest.Counted}\">better in {strongest.Better} of {Counted(strongest.Counted, "year", "years")}</span></p>")
            : "<p class=\"degraded\">No change was tried.</p>");
        html.Append(Formatted($"<p><b>{PooledHeading}.</b> {PooledCell(row.Pooled)}</p><p class=\"loop-understated\">The rule today was chosen on these same test years, so a proposal reads understated against it.</p></div>"));

        return html.ToString();
    }
}
