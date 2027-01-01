using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using StatementTrade = EquityBrief.Core.Paper.StatementTrade;

namespace EquityBrief.Web.Marks;

// Paper trading by revisions: a tile for each rule's running revision with the line
// of every running revision together against the index's fund; the running revision with its running box, its plan in five
// plain rows, what it changed, its tiles and its lists; how it has done, its record since it started and the test that chose
// it never added together; and its variants, each a row that opens a page of its own. Every list draws at most ten rows a page
// in a stated order.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
// see: Every list of stocks on Paper trading draws at most ten rows a page in a stated order, with the rows it shows counted above its pager
public sealed partial class MarkRenderer
{
    public const int RowsAPage = 10;

    public const string OpenTab = "open";

    public const string WaitingTab = "waiting";

    public const string ClosedTab = "closed";

    public const string LeftTab = "left";

    // From the operator's correction of 2026-11-25, every rule's and revision's moves on the index in the last five trading
    // days, on the running revision's card alone.
    // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
    public const string RecentTab = "recent";

    public const string RecentTabName = "Last 5 trading days";

    // From 24.57 the picks a rule's account placed no order for, each with the account's reason.
    public const string NotPlacedTab = "not-placed";

    public static IReadOnlyList<string> RevisionTabs { get; } = [OpenTab, WaitingTab, ClosedTab, LeftTab, RecentTab, NotPlacedTab];

    public const string RunningWords = "Running now";

    // The line of every running revision together against the index's fund over the same days, both from the first day any of them
    // began, as the last row of the statement counts them.
    // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
    public static string RunningLine(PaperCombinedView? combined, PaperFundView? fund, string universe)
    {
        if (combined is not { } all)
        {
            return string.Empty;
        }

        var index = SameFigures.IndexOf(universe);

        string Same(string figure, string drawn) => SameFigures.Of(index, SameFigures.Together, figure, drawn);

        return FormattableString.Invariant($"<p class=\"running-line\" data-as-worded data-open=\"{all.Open}\">Following every running revision at once: {(all.Walk.Return is { } made ? Same(SameFigures.Return, PaperPercent(made)) : "no return yet")} since {SameFigures.SinceDay(index, SameFigures.Together, all.Since)}, with {Same(SameFigures.Open, FormattableString.Invariant($"{all.Open} {(all.Open == 1 ? "trade" : "trades")} open"))}. {Escaped(fund?.Fund ?? "The index's fund")} over the same days: {(all.Walk.FundReturn is { } fundMade ? Same(SameFigures.Fund, PaperPercent(fundMade)) : "not read")}.</p>");
    }

    // How many things a test changes from the running revision, as its line counts them.
    // see: Everything running lists each test as what its rule does and what the test does instead
    public static int ChangesOf(PaperAccountView variant) =>
        variant.Line is { } line ? line.Changes : variant.Differences.Count > 0 ? variant.Differences.Count : (variant.Changes ?? string.Empty).Split(" · ", StringSplitOptions.RemoveEmptyEntries).Length;

    // The take-profit a trade's row draws, as a mark the checks read to find one trade drawn with two exits on a page.
    public static string TakeProfitMark(decimal? price) => price is { } at ? at.ToString("0.00", Invariant) : "none";

    // The one change a variant is named by, its name and the settings it differs in beside it, worked in the core.
    public static ChangeLine? NamedChange(PaperAccountView variant) => PaperNames.NamedChange(variant);

    public static string VariantName(PaperAccountView variant) => PaperNames.VariantName(variant);

    // A variant from a change the monthly run passed named as that change, and where its change orders by a learned score the
    // readings the score weighs in plain words behind a closed line.
    // see: A variant that came from a change the monthly run passed is named as such, with the run's result where no per-rule test reads it
    public static string PassedNotes(PaperAccountView variant)
    {
        var html = new StringBuilder();

        if (variant.Passed is { } pass)
        {
            html.Append(FormattableString.Invariant($"<span class=\"row-note\" data-passed=\"{Escaped(pass.Run)}\">The change that passed{(pass.Tested is { } day ? " in " + day.ToString("MMMM yyyy", Invariant) : string.Empty)}.</span>"));
        }

        html.Append(ScoreReads(string.Join("; ", variant.Differences.Select(change => change.Words).Append(variant.Words))));

        return html.ToString();
    }

    // The readings a learned score weighs, each by its plain name, behind a closed "What the score reads" line; nothing where the
    // words order by no score.
    public static string ScoreReads(string words) => ScoreReadsOf(RuleSentences.ScoreReadings(words));

    // The same line from a stored change's weights, each a reading the score weighs.
    public static string ScoreReadsOfChange(string? change) =>
        ScoreReadsOf([.. LoopPass.HooksOf(change).Keys
            .Where(key => key.StartsWith(RuleHooks.ScorePrefix, StringComparison.Ordinal) && key != RuleHooks.ScoreFloorParameter && key != RuleHooks.TreesParameter)
            .Select(key => key[RuleHooks.ScorePrefix.Length..])
            .Order(StringComparer.Ordinal)]);

    static string ScoreReadsOf(IReadOnlyList<string> readings)
    {
        return readings.Count == 0
            ? string.Empty
            : FormattableString.Invariant($"<details class=\"fold score-reads\" data-score-reads=\"{readings.Count}\"><summary>What the score reads</summary><div class=\"fold-b\"><p class=\"record-said\">It weighs {readings.Count} readings of each stock and of the market, its weights learned from past results:</p>{ReadingsList(readings.Select(EquityBrief.Core.Ledger.ReadingNames.Of))}</div></details>");
    }

    // The readings a score weighs, one to a line of a list.
    static string ReadingsList(IEnumerable<string> readings) =>
        "<ul class=\"readings-list\">" + string.Concat(readings.Select(reading => $"<li>{Escaped(reading)}</li>")) + "</ul>";

    // Stored words naming a score's readings in one run of commas, said with their count and the readings a list behind a closed
    // line; any other words as they are.
    static string ListedReadings(string words)
    {
        var readings = RuleSentences.ScoreReadings(words[Math.Max(0, words.IndexOf(EquityBrief.Core.Families.RuleWording.RuleHooks.OrderedByAScoreOver, StringComparison.Ordinal))..]);

        if (readings.Count < ReadingsListedFrom)
        {
            return Escaped(words);
        }

        var run = string.Join(", ", readings);
        var at = words.IndexOf(run, StringComparison.Ordinal);
        var last = readings[^1].TrimEnd('\'', '.');

        return FormattableString.Invariant($"{Escaped(words[..at])}{readings.Count} readings{Escaped(words[(at + run.Length - (readings[^1].Length - last.Length))..])}<details class=\"fold score-reads\" data-score-reads=\"{readings.Count}\"><summary>The {readings.Count} readings</summary><div class=\"fold-b\">{ReadingsList([.. readings.Take(readings.Count - 1), last])}</div></details>");
    }

    // From how many readings a run of them is drawn as a list.
    const int ReadingsListedFrom = 5;

    // The verdict a variant's past years read as: the per-rule test's, or where none has read it and it came from a change the
    // monthly run passed, that run's. A per-rule test that could not walk it, or walked
    // it as the rule it varies in every year, read nothing of its change, so the monthly run's result is its one result.
    public static string PastCell(PaperAccountView variant) =>
        ReadByTheMonthlyRun(variant) && variant.Passed is { } pass
            ? FormattableString.Invariant($"<span class=\"pill\" data-past=\"monthly run\">passed the monthly run</span><span class=\"row-note\">{Escaped(pass.Said())} {(variant.Verdict == RuleVerdict.NotTested ? "The per-rule test has not read it yet." : "The per-rule test cannot walk what it changes, so it has not read it.")}</span>")
            : FormattableString.Invariant($"<span class=\"pill\">{Escaped(VerdictWord(variant.Verdict))}</span>{(variant.Adjusted is { } adjusted ? ChanceMark.Draw(adjusted, LoopGate.Bar) : string.Empty)}{(variant.Better is { } better && variant.Counted is { } counted ? FormattableString.Invariant($"<span class=\"row-note\">better in {better} of {counted} years</span>") : string.Empty)}");

    // Whether a variant's one result over past years is the monthly run's that passed its change.
    static bool ReadByTheMonthlyRun(PaperAccountView variant) =>
        variant.Passed is not null && (variant.Verdict == RuleVerdict.NotTested || variant.Verdict.StartsWith(RuleVerdict.NotTestablePrefix, StringComparison.Ordinal) || WalkedAsItsRule(variant));

    // Whether the per-rule test read a variant as the rule it varies: every year it read the same total as that rule's.
    public static bool WalkedAsItsRule(PaperAccountView variant) =>
        variant.Boxes is { Count: > 0 } years && years.All(year => year.Units > 0 && year.Word == PaperAccount.Even);

    public static IReadOnlyList<ChangeLine> AlsoDiffers(PaperAccountView variant) => PaperNames.AlsoDiffers(variant);

    // Whether the price a trade is bought at moves its stop and its take-profit: it does not where both are measured from the close it
    // was chosen at, and a price band read on its night stays where it was read.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string MeasuredWords(string family) =>
        EquityBrief.Core.Paper.HowItSells.MeasuredFrom(family) is var from && from != EquityBrief.Core.Paper.HowItSells.MeasuredFrom(null)
            ? "Its stop and take-profit are worked from " + from + ", so they are the same whatever price it pays."
            : "Until a stock is bought, its stop and any take-profit counted in times the risk are worked from the price it waits for. Once bought, they are worked again from the price it actually paid.";

    // How many of a strategy's trades and orders took each part of its take-profit row, from the note each row draws: at the band above,
    // at the multiple of the risk where its night read none, or half first. None where no note names a band or its absence.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    public static string? TakesProfitFrom(IReadOnlyList<string?> notes)
    {
        const string NoBand = ": no band above on its night";
        var multiples = notes.Where(note => note?.EndsWith(NoBand, StringComparison.Ordinal) == true).ToArray();
        var band = notes.Count(note => note == "the band above, read on its night");
        var halves = notes.Count(note => note?.StartsWith("half ", StringComparison.Ordinal) == true);

        if (multiples.Length + band == 0)
        {
            return null;
        }

        static string Take(int count) => count == 1 ? "takes" : "take";

        string[] parts =
        [
            .. band > 0 ? [FormattableString.Invariant($"{band} {Take(band)} profit at the band above read on its night")] : Array.Empty<string>(),
            .. multiples.Length > 0 ? [FormattableString.Invariant($"{multiples.Length} {(band > 0 ? string.Empty : Take(multiples.Length) + " profit ")}at {multiples[0]!.Split(':')[0]}, its night having read no band above")] : Array.Empty<string>(),
            .. halves > 0 ? [FormattableString.Invariant($"{halves} {(halves == 1 ? "sells" : "sell")} half first")] : Array.Empty<string>(),
        ];

        return "Of its trades and orders below, " + (parts.Length == 1 ? parts[0] : string.Join(", ", parts[..^1]) + ", and " + parts[^1]) + ". Each row says which.";
    }

    // The running revision's card: the running box, the plan, its tiles and its lists. What changed going into it is the card above's to say.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public string RevisionCard(PaperPageView page, PaperAccountView head, PaperLink link)
    {
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"revision-card\" data-as-worded data-sells-at=\"{(EquityBrief.Core.Paper.HowItSells.AtThatClose(head.Family, head.Revision?.From) ? "close" : "open")}\" data-family=\"{Escaped(head.Family)}\">"));
        var revision = head.Revision;
        var key = head.Key;
        var before = revision is null ? null : head.Revisions.LastOrDefault(one => one.Number < revision.Number);

        // Each trade marked with the account's state from the one read.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        IReadOnlyList<PaperBoughtView> trades = [.. (page.Traded.GetValueOrDefault(key) ?? []).Select(trade => Stated(page, trade))];
        var waiting = page.Waiting.GetValueOrDefault(key) ?? [];
        var left = page.Left.GetValueOrDefault(key) ?? [];

        html.Append(FormattableString.Invariant($"<div class=\"running\" data-account=\"{Escaped(head.Key)}\" data-standing=\"{head.Standing}\" data-revision=\"{revision?.Number.ToString(Invariant) ?? "none"}\"><span class=\"vstate run\">{RunningWords}</span><span class=\"big\">{Escaped(revision is null ? "Its starting settings" : revision.Name + ", since " + RevisionView.Day(revision.From))}</span>"));
        html.Append(FormattableString.Invariant($"<span class=\"was\">Its picks are the ones on Home and Plans.{(before is { Until: { } until } ? FormattableString.Invariant($" Before it: {before.Name.ToLowerInvariant()}, from {RevisionView.Ran(before.From, until)}.") : string.Empty)} No other revision of {Escaped(FamilyName(head.Family))} is trading.</span></div>"));

        if (page.Plans.GetValueOrDefault(key) is { } plan)
        {
            html.Append(PlanBox(plan, null, running: true));
            html.Append("<p class=\"plan-foot\">" + Escaped(MeasuredWords(head.Family)) + "</p>");

            // Which part of the take-profit row each of its trades and orders took, counted, so the row and the prices agree.
            string?[] notes = [.. waiting.Select(row => row.TakeProfitFrom), .. trades.Where(trade => trade.Open is not null).Select(trade => page.ProfitFrom.GetValueOrDefault(PaperPageView.ProfitKey(key, trade.Ticker, trade.Listed)))];

            if (TakesProfitFrom(notes) is { } from)
            {
                html.Append(FormattableString.Invariant($"<p class=\"plan-foot\" data-take-profit-from>{Escaped(from)}</p>"));
            }
        }

        html.Append(RevisionTiles(head, trades, waiting, revision?.Name.ToLowerInvariant(), page.Standings?.Of(head.Family) is { } account ? (SameFigures.IndexOf(link.Universe), account) : null));
        html.Append(HeldTwice(HeldNow(page, head)) is { } twice ? FormattableString.Invariant($"<p class=\"plan-foot\" data-held-twice{ReaderText.AsWordedMark}>{Escaped(twice)}. {Escaped(EquityBrief.Core.Paper.OrderStatuses.AgainLeftOut)}.</p>") : string.Empty);

        using var tags = RevisionTags.Use(link.Universe, page.Revisions);

        html.Append(Lists(trades, waiting, left, link, null, null, (ticker, listed) => page.ProfitFrom.GetValueOrDefault(PaperPageView.ProfitKey(key, ticker, listed)), page.Recent, page.IndexName, page.Unbought.FirstOrDefault(one => one.Family == head.Family)?.NotBought ?? new PaperNotBought([]), trade => StatementOf(page, trade.Family, trade.Ticker, trade.Bought), row => SoldOf(page, row), WaitingCashLines(page.WaitingCash.Where(one => one.Strategy == head.Family), SameFigures.IndexOf(link.Universe), ownPage: true)));

        return html.Append("</div>").ToString();
    }

    static string Uncapitalised(string words) =>
        words.Length == 0 || (words.Length > 1 && char.IsUpper(words[1])) ? words : char.ToLowerInvariant(words[0]) + words[1..];

    // A plan's five rows, the one a variant changes marked; and for the running revision how its account sizes a trade and the two
    // gates every order passes, each with the night it began.
    // see: No order is placed whose stop sits under half a typical day below its buy price, and a buy opening at or under its stop buys nothing
    public static string PlanBox(PlanRowsView plan, string? changed, bool running = false)
    {
        var html = new StringBuilder("<div class=\"plan-box\" data-plan>");

        void Row(string name, string words) =>
            html.Append(FormattableString.Invariant($"<div class=\"k\">{Escaped(name)}</div><div class=\"v\">{Escaped(words)}</div>"));

        Row("What it looks for", plan.LooksFor);
        Row("How it buys", plan.Buys);

        if (plan.Sizes is { } sizes)
        {
            Row("How it sizes a trade", sizes);
        }

        Row("When it sells at a loss", plan.Loss);
        Row("When it takes profit", plan.Profit);
        Row("Time limit", plan.Limit);

        if (running)
        {
            Row("When it places an order", EquityBrief.Core.Paper.OrderGates.TooCloseWords);
            Row("At the open", EquityBrief.Core.Paper.OrderGates.OpenedUnderWords);
        }

        html.Append("</div>");

        return html.ToString();
    }

    // The trades a rule's results count: every one but those its account bought while it held the stock.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    static IEnumerable<PaperBoughtView> Counted(IEnumerable<PaperBoughtView> trades) => trades.Where(trade => !trade.LeftOut);

    // What each closed trade a rule's results count made, in multiples of its own risk.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    static IEnumerable<double> ResultsOf(IEnumerable<PaperBoughtView> trades) =>
        Counted(trades).Select(trade => trade.Closed?.Risks).OfType<double>();

    // A revision's tiles: its account now and the index's fund over the same days where it runs, with its two comparisons with the
    // fund, its open, waiting and closed trades with how the closed ended, what its closed trades made per dollar risked, and the
    // count a verdict needs. Its counts and cash name the revision they cover. The running revision's figures are the ones every page
    // draws of it, each under the mark the night's check reads.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    static string RevisionTiles(PaperAccountView? head, IReadOnlyList<PaperBoughtView> trades, IReadOnlyList<WaitingRowView> waiting, string? named = null, (string Index, EquityBrief.Core.Paper.PaperStatement Account)? stands = null)
    {
        var under = named is null ? string.Empty : " under " + named;
        var html = new StringBuilder("<div class=\"tiles\">");
        var closed = trades.Where(trade => trade.Closed is not null).ToArray();
        var open = trades.Count(trade => trade.Open is not null);

        string Same(string figure, string drawn) => stands is { } one && head is not null ? SameFigures.Of(one.Index, head.Family, figure, drawn) : drawn;

        // The list draws every closed trade and the results count all but those bought while the account held the stock, which
        // the tile says where there is one.
        // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
        var counted = closed.Where(trade => !trade.LeftOut).ToArray();
        var leftOut = closed.Length - counted.Length;
        var endings = TradeEndings.Words([.. counted.Select(trade => trade.Closed!.Ending)]);
        double[] risks = [.. ResultsOf(closed)];

        var walk = head?.Walk is { Values.Count: > 0 } reached ? reached : null;

        // An account that has walked no session yet stands at what it started with, as every other page draws it.
        if (head is not null && (walk is not null || stands is not null))
        {
            var (now, cash, invested, holds) = walk is null
                ? (stands!.Value.Account.Now, stands.Value.Account.Cash, 0m, 0)
                : (walk.Held ?? walk.Values[^1].Value, walk.Cash, walk.Invested, walk.Open);

            // Its return is its money over what it started with, the rule's own result named beneath it where its account holds a
            // trade left out of it.
            // see: An account's return is its money over what it started with, and its rule's own result is named beside it
            var made = stands is { } drawn ? SameFigures.MadeOf(drawn.Index, head.Family, drawn.Account) + " or " + SameFigures.ReturnOf(drawn.Index, head.Family, drawn.Account) : walk?.Return is { } moved ? PaperPercent(moved) : "no return yet";
            var own = stands is { } ruled ? SameFigures.RuleSaid(ruled.Index, head.Family, ruled.Account) : head.RuleReturn is { } without ? "The rule's own result, leaving out what it bought of a stock it already held: " + PaperPercent(without) : null;

            html.Append(FormattableString.Invariant($"<div data-tile=\"account\"><b>{Same(SameFigures.Now, FormattableString.Invariant($"${now:#,0}"))}</b><span>Account now, {made}{(head.Since is { } since ? " since " + Same(SameFigures.Since, FormattableString.Invariant($"{since:d MMM}")) : string.Empty)}</span>{(own is null ? string.Empty : FormattableString.Invariant($"<span data-rule-result>{own}</span>"))}</div>"));
            html.Append(FormattableString.Invariant($"<div data-tile=\"fund\"><b>{(walk?.FundReturn is { } fund ? Same(SameFigures.Fund, PaperPercent(fund)) : "not read")}</b><span>The index's fund over the same days</span></div>"));

            if (stands is { } against)
            {
                html.Append(FormattableString.Invariant($"<div data-tile=\"stocks-against\"><b>{SameFigures.Stocks(against.Index, head.Family, against.Account)}</b><span>{Escaped(EquityBrief.Core.Paper.PaperStatement.StocksAgainstWords)}</span></div>"));
                html.Append(FormattableString.Invariant($"<div data-tile=\"account-against\"><b>{SameFigures.Account(against.Index, head.Family, against.Account)}</b><span>{Escaped(EquityBrief.Core.Paper.PaperStatement.AccountAgainstWords)}</span></div>"));
            }

            // The account as its last session left it, as each picker account's header states it.
            // see: Each rule's account states its cash in its header, and Reached today states an open trade's shares before the night writes the day
            html.Append(FormattableString.Invariant($"<div data-tile=\"cash\" data-account-head data-cash=\"{cash:0.00}\" data-invested=\"{invested:0.00}\" data-open=\"{holds}\"><b>{Same(SameFigures.Cash, FormattableString.Invariant($"${cash:#,0}"))}</b><span>Cash, beside ${invested:#,0} invested in {(named is null ? "its" : Escaped(named) + "'s")} open trades</span></div>"));
        }

        html.Append(FormattableString.Invariant($"<div data-tile=\"counts\"><b>{Same(SameFigures.Open, App.SinglePageApp.CountSame(TabCount(OpenTab), open, FormattableString.Invariant($"{open} open")))}{Escaped(under)} · {Same(SameFigures.Waiting, App.SinglePageApp.CountSame(TabCount(WaitingTab), waiting.Count, FormattableString.Invariant($"{waiting.Count} waiting")))}</b> <span>{Same(SameFigures.Closed, App.SinglePageApp.CountSame(TabCount(ClosedTab), closed.Length, FormattableString.Invariant($"{closed.Length} closed")))}: {endings}{(leftOut > 0 ? FormattableString.Invariant($", {leftOut} {EquityBrief.Core.Paper.OrderStatuses.LeftOutWords}") : string.Empty)}</span></div>"));
        html.Append(FormattableString.Invariant($"<div data-tile=\"made\"><b>{(risks.Length > 0 ? EquityBrief.Core.SignedFigure.Of(risks.Average(), EquityBrief.Core.SignedFigure.Cents) : "none yet")}</b><span>made per $1 risked, closed trades</span></div>"));

        if (head?.CountLine is { } count)
        {
            html.Append(FormattableString.Invariant($"<div data-tile=\"needed\"><b>{(head.Progress is { } progress ? FormattableString.Invariant($"{progress.Counted} of {progress.Needed}") : counted.Length.ToString(Invariant))}</b><span>{Escaped(head.Progress is null ? count : EquityBrief.Core.Paper.HowItSells.IsBook(head.Family) ? "months of its record needed to judge it" : "closed trades needed to judge it")}</span></div>"));
        }

        html.Append("</div>");

        return html.ToString();
    }

    // The "Last 5 trading days" tab's rows: the session, the stock, what happened, its price, its result, its rule and the
    // revision that placed it.
    public static string RecentRows(IReadOnlyList<LeftOrderView> rows, string counted, Func<LeftOrderView, StatementTrade?>? sold = null)
    {
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"paper-bought paper-recent\" data-tab=\"{RecentTab}\" data-rows=\"{rows.Count}\"><thead><tr>"));

        html.Append(TippedHeading("Date", "the session it was bought, sold or left the waiting list on"));
        html.Append(TippedHeading("Stock", "the stock, opening its chart"));
        html.Append(TippedHeading("What happened", "bought, sold, cancelled, or an order its plan placed no price for"));
        html.Append(TippedHeading("Price", "the price it was bought or sold at, or the price its cancelled order waited for", "r"));
        html.Append(TippedHeading("Result", "how it was bought, what the sale made on its buy, or why its order left unbought"));
        html.Append(TippedHeading("Rule", "the rule whose own account placed it"));
        html.Append(TippedHeading("Revision", "the revision of the rule that placed it"));
        html.Append("</tr></thead>");

        // Rows of a page that say the same but for their days, stocks and figures stand once as a group with its count, from as many
        // as the repeated rows' check allows; fewer stand each on its own.
        string[] drawn = [.. rows.Select(Row)];
        string[] said = [.. drawn.Select(RepeatedRows.Said)];
        var alike = said.GroupBy(words => words, StringComparer.Ordinal).Where(words => words.Count() >= RepeatedRows.Rows).Select(words => words.Key).ToHashSet(StringComparer.Ordinal);

        html.Append(RepeatedRows.Grouped(drawn.Select((row, at) => (alike.Contains(said[at]) ? said[at] : at.ToString(Invariant), row)), 7, Head));

        return html.Append("</table></div>").ToString();

        string Head(string words, int count)
        {
            var first = rows[Array.IndexOf(said, words)];
            var named = first.Family is { } family ? ", " + FamilyName(family) : string.Empty;

            return Escaped(first.KindWords + named) + FormattableString.Invariant($" <span class=\"group-count\">{count} {(first.Sold || first.Bought ? "trades" : "orders")}</span>");
        }

        string Row(LeftOrderView row)
        {
            var html = new StringBuilder();

            html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\" data-kind=\"{row.Kind}\" data-family=\"{Escaped(row.Family ?? string.Empty)}\" data-on=\"{DayOf(row.On)}\"{(row.Under is { } under ? FormattableString.Invariant($" data-under=\"{Escaped(under)}\"") : string.Empty)}{App.SinglePageApp.StateMarks(row.Sold ? EquityBrief.Core.Paper.OrderStatus.Sold : row.Bought ? EquityBrief.Core.Paper.OrderStatus.Bought : EquityBrief.Core.Paper.OrderStatuses.Unbought(row.Status), row.Status)} data-event data-row-of=\"{counted}\">"));
            html.Append(FormattableString.Invariant($"<td class=\"num\">{row.On:d MMM}</td>"));
            html.Append(StockCell(row.Ticker, null, null));
            html.Append(FormattableString.Invariant($"<td><span class=\"recent-kind\" data-kind=\"{row.Kind}\">{Escaped(row.KindWords)}</span></td>"));
            html.Append(row.Price is { } price ? FormattableString.Invariant($"<td class=\"r num\">{Figures.Price(price)}</td>") : row.Unplaced ? "<td class=\"r\"><span class=\"degraded\">none placed</span></td>" : "<td class=\"r\">the next open</td>");
            // A sale draws its account's money and per cent of cost, keyed; its price's move alone where no statement holds it.
            // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
            html.Append(row.Sold && sold?.Invoke(row) is { Fraction: not null } stated
                ? FormattableString.Invariant($"<td>{MoneyOfCost(stated, OfCostKey(row.Status))}, on its buy of ${Figures.Price(stated.Trade.Buy)}.</td>")
                : FormattableString.Invariant($"<td>{WithSignedFigures(row.Result)}</td>"));
            html.Append(row.Family is { } family ? FamilyCell(family) : "<td></td>");
            html.Append(FormattableString.Invariant($"<td>{(row.Unregistered ? Escaped(Capitalised(row.Under!)) : row.Family is { } tagged && row.Listed is { } listed ? RevisionTags.For(tagged, listed) : Escaped(row.Revision))}</td>"));

            return html.Append("</tr>").ToString();
        }
    }

    // A sale in the last five days as its account's statement holds it, by its stock and its listing night.
    static StatementTrade? SoldOf(PaperPageView page, LeftOrderView row) =>
        row.Family is { } family && row.Listed is { } listed
            ? page.Statement.Where(held => held.Family == family)
                .SelectMany(held => held.Statement.Trades)
                .FirstOrDefault(trade => !trade.Open && trade.Trade.Ticker == row.Ticker && trade.Trade.ListedOn == listed)
            : null;

    static string PerRisk(double risks) => EquityBrief.Core.SignedFigure.Of(risks, EquityBrief.Core.SignedFigure.Cents) + " per $1";

    // A rule's, a variant's or an earlier revision's lists as its page draws them from 24.57: Open, Waiting to buy and Closed a
    // section each with its count, then what left its waiting list, the last five trading days across every rule and its picks
    // not placed and why, each closed until a click or where the link names it. Each list draws ten rows a page in its stated
    // order, the link naming the list whose page it turns. A variant's rows each say what the running revision did with the
    // same stock.
    // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
    static string Lists(
        IReadOnlyList<PaperBoughtView> trades,
        IReadOnlyList<WaitingRowView> waiting,
        IReadOnlyList<LeftOrderView> left,
        PaperLink link,
        Func<string, DateOnly, string>? against,
        string? revisionName,
        Func<string, DateOnly, string?>? placedBy = null,
        IReadOnlyList<LeftOrderView>? recent = null,
        string? indexName = null,
        PaperNotBought? notPlaced = null,
        Func<PaperBoughtView, StatementTrade?>? stated = null,
        Func<LeftOrderView, StatementTrade?>? sold = null,
        string freeCash = "")
    {
        PaperBoughtView[] open = [.. trades.Where(trade => trade.Open is not null).OrderBy(NearestSale).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];
        PaperBoughtView[] closed = [.. trades.Where(trade => trade.Closed is not null).OrderByDescending(trade => trade.Ended).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)];
        var html = new StringBuilder();

        // The page of a list drawn: the one holding the order the address names, else the one it names of this list, else the first.
        // see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
        int At<T>(string name, IReadOnlyList<T> rows) =>
            App.SinglePageApp.PageHolding(rows, row => row is WaitingRowView order ? order.Status : row is PaperBoughtView trade ? trade.Status : null, link.Trade, RowsAPage) ?? (link.Tab == name ? link.Page : 1);

        string List<T>(string name, IReadOnlyList<T> rows, string order, Func<IReadOnlyList<T>, string> draw) =>
            Paged(rows, At(name, rows), order, number => link with { Tab = name, Page = number }, TabCount(name), draw);

        // A list's count, held to the rows its page draws.
        // see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
        string Count<T>(string name, IReadOnlyList<T> rows) =>
            FormattableString.Invariant($"<em class=\"count\" data-count-of=\"{TabCount(name)}\" data-count=\"{rows.Count}\" data-count-shown=\"{Shown(rows.Count, At(name, rows))}\">{rows.Count}</em>");

        void Section<T>(string name, string words, string said, IReadOnlyList<T> rows, string order, Func<IReadOnlyList<T>, string> draw, string beneath = "") =>
            html.Append(FormattableString.Invariant($"<section class=\"rule-list\" data-list=\"{name}\"><div class=\"rule-list-h\"><h3>{words}</h3>{Count(name, rows)}</div><p class=\"sub-l\">{said}</p>{beneath}{List(name, rows, order, draw)}</section>"));

        void Fold<T>(string name, string words, string said, IReadOnlyList<T> rows, string order, Func<IReadOnlyList<T>, string> draw) =>
            html.Append(FormattableString.Invariant($"<details class=\"rule-list\" data-list=\"{name}\"{(link.Tab == name ? " open" : string.Empty)}><summary><b>{words}</b> ({Count(name, rows)})</summary><p class=\"sub-l\">{said}</p>{List(name, rows, order, draw)}</details>"));

        Section(OpenTab, "Open", "Bought and still held, each selling by the plan above. Nearest to its stop or its take-profit first.", open, "nearest to a sale first", rows => OpenRows(rows, against, revisionName, placedBy, TabCount(OpenTab), stated));
        Section(WaitingTab, "Waiting to buy", "Placed on earlier nights and not bought yet. Nearest to its buy price first.", waiting, "nearest to its buy price first", rows => WaitingRows(rows, against, revisionName, TabCount(WaitingTab)), freeCash);
        Section(ClosedTab, "Closed", "Newest first.", closed, "newest first", rows => ClosedRows(rows, against, revisionName, TabCount(ClosedTab), stated));

        if (recent is not null)
        {
            Fold(RecentTab, RecentTabName, FormattableString.Invariant($"Every buy, sale, cancelled order and order not placed in the last {LeftOrderView.Sessions} trading days, across every rule on the {Escaped(indexName is { Length: > 0 } index ? index : "index")}. Newest first."), recent, "newest first", rows => RecentRows(rows, TabCount(RecentTab), sold));
        }

        Fold(LeftTab, "Left the waiting list", FormattableString.Invariant($"Orders that left the waiting list in the last {LeftOrderView.Sessions} trading days."), left, "newest first", rows => "<ul class=\"left-list\">" + string.Concat(rows.Select(row => FormattableString.Invariant($"<li class=\"{(row.Bought ? "bt" : "cx")}\" data-ticker=\"{Escaped(row.Ticker)}\" data-row-of=\"{TabCount(LeftTab)}\">{Escaped(row.Words)}</li>"))) + "</ul>");

        // The picks its account did not place an order for or buy, each with the account's own reason, newest first.
        if (notPlaced is { } unbought)
        {
            (string Ticker, DateOnly Listed, string Why)[] picks =
            [
                .. unbought.Reasons.Where(reason => !PlanOrderWords.IsWaiting(reason.Why))
                    .SelectMany(reason => reason.Stocks.Select(stock => (stock.Ticker, stock.Listed, reason.Why)))
                    .OrderByDescending(pick => pick.Listed).ThenBy(pick => pick.Ticker, StringComparer.Ordinal),
            ];

            Fold(NotPlacedTab, "Picks not placed, and why", "Every pick of this revision its account did not buy or place an order for, with the account's own reason. Newest first.", picks, "newest first", rows =>
                "<div class=\"tbl-wrap\"><table class=\"list-table not-placed\"><thead><tr><th>Stock</th><th>Picked</th><th>Why it was not placed</th></tr></thead>"
                + RepeatedRows.Grouped(
                    rows.Select(pick => (Capitalised(pick.Why), FormattableString.Invariant($"<tr data-ticker=\"{Escaped(pick.Ticker)}\" data-listed=\"{pick.Listed:yyyy-MM-dd}\" data-row-of=\"{TabCount(NotPlacedTab)}\">{StockTd(pick.Ticker, null)}<td>{pick.Listed:d MMM}</td><td>{Escaped(Capitalised(pick.Why))}</td></tr>"))),
                    3,
                    (why, count) => Escaped(why) + FormattableString.Invariant($" <span class=\"group-count\">{count} picks</span>"))
                + "</table></div>");
        }

        return html.ToString();
    }

    // How many rows a page of a list draws, its page held within the pages it has.
    static int Shown(int rows, int page) =>
        Math.Max(0, Math.Min(RowsAPage, rows - ((Math.Clamp(page, 1, Math.Max(1, (rows + RowsAPage - 1) / RowsAPage)) - 1) * RowsAPage)));

    // How near an open trade stands to a sale: the smaller of its distance above its stop and below its take-profit as a share
    // of its last close; none read last.
    static double NearestSale(PaperBoughtView trade)
    {
        if (trade.Open?.Now is not { } now || now <= 0m)
        {
            return double.MaxValue;
        }

        var near = double.MaxValue;

        if (trade.Stop is { } stop)
        {
            near = Math.Min(near, EquityBrief.Core.Prices.Statistic.FromRatio((now - stop) / now));
        }

        if (trade.Target is { } target)
        {
            near = Math.Min(near, EquityBrief.Core.Prices.Statistic.FromRatio((target - now) / now));
        }

        return near;
    }

    // A list's page of at most ten rows, the rows it shows counted above its Previous and Next; one with none says so.
    // The name a tab's figure and its rows are counted under.
    static string TabCount(string tab) => "paper-" + tab;

    static string Paged<T>(IReadOnlyList<T> rows, int page, string order, Func<int, PaperLink> pageLink, string counted, Func<IReadOnlyList<T>, string> draw)
    {
        if (rows.Count == 0)
        {
            return FormattableString.Invariant($"<p class=\"degraded\" data-rows=\"0\" data-none-of=\"{counted}\">None.</p>");
        }

        var pages = (rows.Count + RowsAPage - 1) / RowsAPage;
        var at = Math.Clamp(page, 1, pages);
        T[] shown = [.. rows.Skip((at - 1) * RowsAPage).Take(RowsAPage)];
        var first = ((at - 1) * RowsAPage) + 1;
        var html = new StringBuilder(draw(shown));

        html.Append(FormattableString.Invariant($"<div class=\"pager\" data-rows=\"{shown.Length}\" data-of=\"{rows.Count}\"><span data-count-of=\"{counted}\" data-count=\"{rows.Count}\" data-count-shown=\"{shown.Length}\">Showing {first} to {first + shown.Length - 1} of {rows.Count}, {Escaped(order)}</span><span class=\"pg\">"));
        html.Append(at > 1 ? FormattableString.Invariant($"<a class=\"pg-btn\" href=\"{Escaped(pageLink(at - 1).Href)}\">‹ Previous</a>") : "<span class=\"pg-btn\" aria-disabled=\"true\">‹ Previous</span>");
        html.Append(FormattableString.Invariant($"<b>Page {at} of {pages}</b>"));
        html.Append(at < pages ? FormattableString.Invariant($"<a class=\"pg-btn\" href=\"{Escaped(pageLink(at + 1).Href)}\">Next ›</a>") : "<span class=\"pg-btn\" aria-disabled=\"true\">Next ›</span>");
        html.Append("</span></div>");

        return html.ToString();
    }

    static string StockTd(string ticker, string? company, Core.Paper.OrderStatus? trade = null) =>
        FormattableString.Invariant($"<td class=\"c-nm\"><a class=\"name-link\" href=\"{Escaped(ChartAt(ticker, trade))}\">{Escaped(ticker)}</a>{CompanyName.Drawn(company, "co")}</td>");

    static string MoneyTd(decimal? price, string? note = null, string? fact = null) =>
        price is { } at ? FormattableString.Invariant($"<td class=\"r num\"{(fact is null ? string.Empty : App.SinglePageApp.FactMark(fact))}>${Figures.Price(at)}{(note is null ? string.Empty : FormattableString.Invariant($"<span class=\"row-note\">{Escaped(note)}</span>"))}</td>") : FormattableString.Invariant($"<td class=\"r\"{(fact is null ? string.Empty : App.SinglePageApp.FactMark(fact))}><span class=\"degraded\">{Escaped(note ?? "none")}</span></td>");

    // How an open or ended trade takes profit where it names no price: the half or the parts it sold already, a rising stop, how
    // a book sells it, or its time limit.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    static string TakesProfitTd(PaperBoughtView trade, string? placedBy = null) =>
        trade.Target is { } target ? MoneyTd(target, placedBy, App.SinglePageApp.TakeProfitFact)
        : EquityBrief.Core.Paper.OrderStatuses.HalfTaken(trade.HalfSold) is { } half ? FormattableString.Invariant($"<td class=\"half-taken\" data-half-taken>{Escaped(half)}</td>")
        : trade.Trails ? $"<td class=\"r\"{App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact)}>rising stop, no price</td>"
        : trade.Sells is { } sells ? FormattableString.Invariant($"<td>{Escaped(sells)}</td>")
        : FormattableString.Invariant($"<td{App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact)}>none: sells after {trade.Cap?.ToString(Invariant) ?? "its"} trading days</td>");

    static string AgainstTd(Func<string, DateOnly, string>? against, string ticker, DateOnly listed) =>
        against is null ? string.Empty : FormattableString.Invariant($"<td class=\"against\">{Escaped(against(ticker, listed))}</td>");

    static string AgainstTh(string? revisionName) =>
        revisionName is null ? string.Empty : FormattableString.Invariant($"<th>{Escaped(revisionName)}</th>");

    // Its rows are one rule's, so its stop's heading says how that rule's account sells.
    // see: One function states how an account sells and every page states an exit by it
    static string OpenRows(IReadOnlyList<PaperBoughtView> rows, Func<string, DateOnly, string>? against, string? revisionName, Func<string, DateOnly, string?>? placedBy, string counted, Func<PaperBoughtView, StatementTrade?>? stated = null)
    {
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table revision-open\"><thead><tr><th>Stock</th><th class=\"r\">Bought at</th><th class=\"r\">Shares</th><th class=\"r\">At risk if sold at its stop</th>" + Meanings.Short("Stop", "Sells " + EquityBrief.Core.Paper.HowItSells.Once(rows.FirstOrDefault()?.Family, rows.FirstOrDefault()?.Listed) + " below", "r") + Meanings.Short("Take-profit", TakesProfitAt, "r") + "<th class=\"r\">Last close</th><th class=\"r\">So far</th><th class=\"r\">Trading days used</th><th>Where it stands</th>" + AgainstTh(revisionName) + "</tr></thead><tbody>");

        foreach (var trade in rows)
        {
            var position = trade.Open!;

            var unwritten = trade.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded };

            html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(trade.Ticker)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-take-profit=\"{TakeProfitMark(trade.Target)}\"{App.SinglePageApp.StateMarks(unwritten ? EquityBrief.Core.Paper.OrderStatus.NotRecorded : EquityBrief.Core.Paper.OrderStatus.Bought, trade.Status)}{(trade.Status is { } walked ? App.SinglePageApp.ExitMarks(App.SinglePageApp.StateKey(walked.Who, walked.Ticker, walked.Listed), trade.Stop, trade.Target) : string.Empty)} data-row-of=\"{counted}\">"));
            html.Append(StockTd(trade.Ticker, trade.Company));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">${Figures.Price(trade.Buy)}<span class=\"row-note\">{(unwritten ? Escaped(EquityBrief.Core.Paper.OrderStatuses.NotRecordedLabel) : FormattableString.Invariant($"{trade.Bought:d MMM yyyy}"))}</span></td>"));
            html.Append(SharesTd(SharesOf(trade), LeftOf(trade)) + AtRiskTd(LeftOf(trade), trade.Buy, trade.Stop));
            html.Append(trade.Stop is { } stop ? MoneyTd(stop, fact: App.SinglePageApp.StopFact) :FormattableString.Invariant($"<td>{Escaped(trade.Sells ?? "no price stop")}</td>"));
            html.Append(TakesProfitTd(trade, placedBy?.Invoke(trade.Ticker, trade.Listed)));
            html.Append(MoneyTd(position.Now));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(position.Risks is { } risks ? Escaped(PerRisk(risks)) + " risked" : string.Empty)}{ResultNote(trade, stated, position.Fraction, true)}</td>"));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(position.Held is { } held ? held.ToString(Invariant) : "-")}{(trade.Cap is { } cap ? FormattableString.Invariant($" of {cap}") : string.Empty)}</td>"));
            html.Append(FormattableString.Invariant($"<td{(PaperAccount.IsClosedUnder(position.Standing) ? " class=\"loss\"" : string.Empty)}>{Escaped(trade.Reached ?? Capitalised(position.Standing))}{(trade.Past is not null ? "<span class=\"row-note\">It opened past its own price.</span>" : string.Empty)}{(trade.HalfSold is { } half ? $"<span class=\"row-note\" data-half-sold>{Escaped(half)}</span>" : string.Empty)}{(trade.Broker is { } broker ? $"<span class=\"row-note\" data-broker>{Escaped(broker)}</span>" : string.Empty)}{AgainNote(trade.Status?.AgainNote)}</td>"));
            html.Append(AgainstTd(against, trade.Ticker, trade.Listed));
            html.Append("</tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    static string WaitingRows(IReadOnlyList<WaitingRowView> rows, Func<string, DateOnly, string>? against, string? revisionName, string counted)
    {
        // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
        var buys = rows.All(row => row.Ranged) ? "Buys at up to" : "Buys if it falls to";
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table revision-waiting\"><thead><tr><th>Stock</th><th class=\"r\">Placed</th><th class=\"r\">" + buys + "</th><th class=\"r\">Shares</th><th class=\"r\">Last close</th><th class=\"r\">Would sell if it closes below</th><th class=\"r\">Would take profit at</th><th class=\"r\">Cancelled if not bought by</th>" + AgainstTh(revisionName) + "</tr></thead><tbody>");

        foreach (var row in rows)
        {
            html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(row.Ticker)}\" data-placed=\"{row.Placed:yyyy-MM-dd}\" data-take-profit=\"{TakeProfitMark(row.TakeProfit)}\"{App.SinglePageApp.WaitingMarks(row.Status)} data-row-of=\"{counted}\">"));
            html.Append(StockTd(row.Ticker, row.Company));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{row.Placed:d MMM}</td>"));

            // An order the night has not finished writing says so in its price's cell, its price beneath.
            // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
            html.Append(row.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.NotRecorded }
                ? FormattableString.Invariant($"<td class=\"r\" data-not-recorded>{Escaped(EquityBrief.Core.Paper.OrderStatuses.NotRecordedLabel)}{(row.BuyPrice is { } waiting ? FormattableString.Invariant($"<span class=\"row-note\">{Escaped(Dollars(waiting))}</span>") : string.Empty)}</td>")
                : row.BuyPrice is { } buy ? MoneyTd(buy) : FormattableString.Invariant($"<td>{Escaped(row.Words ?? "the next open")}</td>"));
            html.Append(row.Status?.Shares is { } shares ? SharesTd(shares) : "<td class=\"r\">-</td>");
            html.Append(MoneyTd(row.LastClose, row.AboveBuy is { } above ? FormattableString.Invariant($"{Math.Abs(above) * 100:0.0}% {(above >= 0 ? "above" : "below")}") : null));
            html.Append(MoneyTd(row.Stop, row.Stop is null ? row.NotPlaced : null, App.SinglePageApp.StopFact));
            html.Append(row.TakeProfit is { } profit ? MoneyTd(profit, row.TakeProfitFrom ?? (row.TakeProfitIsPart ? "on part of it" : null), App.SinglePageApp.TakeProfitFact) : MoneyTd(null, row.BuyPrice is null || row.SetAsItBuys ? row.NotPlaced : "none: sells on its time limit", App.SinglePageApp.TakeProfitFact));
            html.Append(row.LastDay is { } last ? FormattableString.Invariant($"<td class=\"r num\">{last:d MMM}{(row.DaysLeft is { } days ? FormattableString.Invariant($"<span class=\"row-note\">{days} trading {(days == 1 ? "day" : "days")} left</span>") : string.Empty)}</td>") : "<td class=\"r\">-</td>");
            html.Append(AgainstTd(against, row.Ticker, row.Placed));
            html.Append("</tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // A list row's money and per cent of cost beneath its result in risks, as its account's statement holds them and keyed;
    // its price's move, named so, where no statement holds it, as on a variant's page.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string ResultNote(PaperBoughtView trade, Func<PaperBoughtView, StatementTrade?>? stated, double? fraction, bool open) =>
        stated?.Invoke(trade) is { Fraction: not null } held
            ? FormattableString.Invariant($"<span class=\"row-note\">{MoneyOfCost(held, OfCostKey(trade.Status))}</span>")
            : fraction is { } share ? FormattableString.Invariant($"<span class=\"row-note\">{InPrice(share, open)}</span>") : string.Empty;

    static string ClosedRows(IReadOnlyList<PaperBoughtView> rows, Func<string, DateOnly, string>? against, string? revisionName, string counted, Func<PaperBoughtView, StatementTrade?>? stated = null)
    {
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table revision-closed\"><thead><tr><th>Stock</th><th class=\"r\">Bought</th><th class=\"r\">Sold</th><th>How it ended</th><th class=\"r\">Result</th>" + AgainstTh(revisionName) + "</tr></thead><tbody>");

        foreach (var trade in rows)
        {
            var ended = trade.Closed!;

            html.Append(FormattableString.Invariant($"<tr data-ticker=\"{Escaped(trade.Ticker)}\" data-listed=\"{trade.Listed:yyyy-MM-dd}\" data-row-of=\"{counted}\">"));
            html.Append(StockTd(trade.Ticker, trade.Company));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">${Figures.Price(trade.Buy)}<span class=\"row-note\">{trade.Bought:d MMM}</span></td>"));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(ended.Sale is { } sale ? "$" + Figures.Price(sale) : "-")}<span class=\"row-note\">{(trade.Ended is { } end ? end.ToString("d MMM", Invariant) : string.Empty)}</span></td>"));
            html.Append(FormattableString.Invariant($"<td>{Escaped(Capitalised(ended.Said))}{AgainNote(trade.Status?.AgainNote)}</td>"));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(ended.Risks is { } risks ? Escaped(PerRisk(risks)) + " risked" : string.Empty)}{ResultNote(trade, stated, ended.Fraction, false)}</td>"));
            html.Append(AgainstTd(against, trade.Ticker, trade.Listed));
            html.Append("</tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    // How the revision has done: since it started running, and the monthly test over past years that judges it, never added
    // together. Where no test of it stands, its half says when one comes, once.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public string HowItHasDone(PaperPageView page, PaperAccountView head, PaperLink link)
    {
        var html = new StringBuilder();

        var longOwn = PaperLongVerdict.RunningOf(page.Long, head.Family);
        var pooled = page.Pooled.FirstOrDefault(row => row.Own && row.Family == head.Family);
        var longPooled = page.LongPooled.FirstOrDefault(row => row.Own && row.Family == head.Family);
        var index = SameFigures.IndexOf(link.Universe);

        PastResult? Ran(params string?[] runs) => runs.OfType<string>().ToArray() is { Length: > 0 } worked ? PastResult.Of(index, head.Family, worked) : null;

        html.Append(FormattableString.Invariant($"<div class=\"score\" data-family=\"{Escaped(head.Family)}\" data-standing=\"{head.Standing}\" data-verdict=\"{Escaped(head.Verdict)}\">"));
        html.Append(ChosenTimeline(head.Family, [.. (head.Boxes ?? []).Select(box => box.Year)], longOwn, (page.Statement.SelectMany(row => row.Statement.Trades).Select(trade => (int?)trade.Trade.Bought.Year).Max() ?? head.Since?.Year) ?? EquityBrief.Core.History.LongLedger.StandingFrom.Year));
        html.Append("<div class=\"score-halves\">");
        html.Append(RunningRecord(head));
        html.Append(TestRecord(head, Ran(head.TestRun)));
        html.Append("</div>");
        html.Append(PooledPart(pooled, PooledSetups(page.Pooled), Ran(pooled?.RunId)));
        html.Append(LongRecord(longOwn, longPooled, longOwn is null ? null : Ran(longOwn.Run, longPooled?.RunId)));
        html.Append("</div>");

        return html.ToString();
    }

    // The years each test behind a revision read, each test with its own: the sweeps chose its settings on the standing years
    // from 2019, the plan test its take-profit on the long ledger's years before them, a book's own test its stop and
    // take-profit on the years before 2019 or the heavyweights' on 2019 to 2022, and the monthly test judges it over its test
    // years; the long history named only where its long test walked a trade before 2019.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    // The years the heavyweights' books' test chose their stop and take-profit on, their history holding no month before 2019,
    // as `BookExits` states them.
    public const int HeavyweightsExitFrom = 2019;

    public const int HeavyweightsExitThrough = 2022;

    public static string SettingsChosenOn { get; } = FormattableString.Invariant($"Its settings were chosen on the years from {EquityBrief.Core.History.LongLedger.StandingFrom.Year}.");

    // The years a strategy's own test chose its stop and take-profit on, or its take-profit alone, said the same on its page
    // and on History's table by year.
    public static string ExitChosenOn(string family) =>
        family == HeavyweightRule.Name
            ? FormattableString.Invariant($"Its stop and take-profit were chosen on {HeavyweightsExitFrom} to {HeavyweightsExitThrough}.")
            : family is QualityRule.Name or ImprovingRule.Name
                ? FormattableString.Invariant($"Its stop and take-profit were chosen on the years before {EquityBrief.Core.History.LongLedger.StandingFrom.Year}.")
                : FormattableString.Invariant($"Its take-profit was chosen on {EquityBrief.Core.History.LongLedger.From.Year} to {EquityBrief.Core.History.LongLedger.Through.Year}.");

    public static string ChosenOn(string family, IReadOnlyList<int> testYears, PaperLongVerdict? longRecord)
    {
        var standingFrom = EquityBrief.Core.History.LongLedger.StandingFrom.Year;
        var settings = testYears.Count > 0 ? FormattableString.Invariant($"Its settings were chosen on {standingFrom} to {testYears.Max()}.") : SettingsChosenOn;
        var exit = " " + ExitChosenOn(family);
        var monthly = testYears.Count > 0
            ? FormattableString.Invariant($" The monthly test judges it over {testYears.Min()} to {testYears.Max()}")
            : NotJudgedYet;
        var tested = longRecord is { Why: null, NeverSeenUnits: > 0 } walked ? FormattableString.Invariant($", and it was tested over the long history from {walked.FirstTestYear}") : string.Empty;

        return monthly.Length + tested.Length == 0 ? settings + exit : settings + exit + monthly + tested + ".";
    }

    // Said of a rule no monthly test has judged, and not while its older tests stand on no page: it has been judged, and its own
    // part of the card says when a new one comes.
    static string NotJudgedYet => OldResults.Waits() ? string.Empty : " No monthly test has judged it yet";

    // What a rule not yet tested keeps in its record's place.
    public const string NotYetTestedRecord = "A rule not yet tested keeps no record: it starts one when its family is frozen or a setting is approved, and its account counts every trade from its first meanwhile.";

    // The record since the revision started running: the trades decided of the count a verdict needs, as a bar with where it
    // counts from, and what its decided trades made against the same plan bought on every stock, each said in a sentence.
    static string RunningRecord(PaperAccountView head)
    {
        var html = new StringBuilder();
        var book = head.Unit == LoopPoints;
        var started = head.Since is { } since ? "Since it started running, " + RevisionView.Day(since)
            : head.NewFrom is { } newer ? "Its new settings run from " + RevisionView.Day(newer)
            : "Since it started running";

        html.Append(FormattableString.Invariant($"<div class=\"score-half live\"><div class=\"sh-h\"><span class=\"sh-lbl\">{Escaped(started)}</span>{(head.Standing == PaperAccountView.Provisional ? string.Empty : head.TooFew is null ? " <span class=\"pill\">enough to judge</span>" : " <span class=\"pill\">too early to judge</span>")}</div>"));

        if (head.TooFew is { } few)
        {
            html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-too-few><span class=\"too-few\">{Escaped(few)}</span></p>"));
        }

        if (head.Standing == PaperAccountView.Provisional || head.Progress is not { } progress)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-record=\"none\">{Escaped(NotYetTestedRecord)}</p></div>")).ToString();
        }

        var unit = book ? "months held" : "trades decided";

        html.Append(FormattableString.Invariant($"<p class=\"sh-count\" data-counted=\"{progress.Counted}\" data-needed=\"{progress.Needed}\">{progress.Counted} of {progress.Needed} {unit}</p>"));
        html.Append(FormattableString.Invariant($"<svg class=\"sh-progress\" viewBox=\"0 0 300 10\" role=\"img\" aria-label=\"{progress.Counted} of {progress.Needed}\" data-share=\"{progress.Share.ToString("R", Invariant)}\"><rect class=\"sp-track\" x=\"0\" y=\"0\" width=\"300\" height=\"10\" rx=\"5\"></rect><rect class=\"sp-fill\" x=\"0\" y=\"0\" width=\"{Number(300 * progress.Share)}\" height=\"10\" rx=\"5\"></rect></svg>"));
        html.Append(FormattableString.Invariant($"<div class=\"sh-ends\"><span>{((head.Since ?? head.NewFrom) is { } from ? FormattableString.Invariant($"counting from <span class=\"day\">{DayOf(from)}</span>") : "counting from its first trade")}</span><span>{progress.Needed} {(book ? "months" : "decided trades")} for a verdict</span></div>"));
        html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-needs>{(head.TooFew is null ? FormattableString.Invariant($"It has the {progress.Needed} {(book ? "months" : "decided trades")} a verdict needs, so its record can be judged.") : FormattableString.Invariant($"A verdict needs {progress.Needed} {(book ? "months held" : "decided trades")}, and {progress.Counted} {(progress.Counted == 1 ? "is" : "are")} in, so it is too early to judge it on its own trades."))}</p>"));
        html.Append(progress.MeanEdge is { } edge
            ? FormattableString.Invariant($"<p class=\"sh-line\" data-edge=\"{edge.ToString("R", Invariant)}\">So far its decided {(book ? "holdings" : "trades")} made {(book ? PerHolding(edge) + " than " + BookAgainst(head.Family, "its") : Compared(edge, "per $1 risked") + " than the same plan bought on every stock that night")}, over the {progress.Edged} whose comparison is read{(progress.NeverSaid is { } rest ? ", " + Escaped(rest) : string.Empty)}.</p>")
            : progress.NeverSaid is { } never
            ? FormattableString.Invariant($"<p class=\"sh-line\" data-edge=\"none\">None of its ended trades holds a comparison with the same plan bought on every stock: {Escaped(never)}.</p>")
            : "<p class=\"sh-line\" data-edge=\"none\">None of its trades has ended and been compared with the same plan bought on every stock yet, so there is no result to read.</p>");

        return html.Append("</div>").ToString();
    }

    // The test over past years that chose the revision: each test year as a box, better or worse than the easy alternative by
    // how much, and how often luck alone would do as well, each said in a sentence.
    static string TestRecord(PaperAccountView head, PastResult? past)
    {
        var html = new StringBuilder();
        var boxes = head.Boxes ?? [];
        var book = head.Unit == LoopPoints;
        var years = boxes.Count > 0 ? FormattableString.Invariant($", {boxes.Min(box => box.Year)} to {boxes.Max(box => box.Year)}") : string.Empty;

        html.Append(FormattableString.Invariant($"<div class=\"score-half history\"{past?.Attributes}><div class=\"sh-h\"><span class=\"sh-lbl\">The monthly test{years}</span> {VerdictMeant(head.Verdict, VerdictWord(head.Verdict), "pill verdict")}</div>"));
        html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-verdict-said>{Escaped(VerdictSaid(head.Verdict))}</p>"));

        if (boxes.Count == 0 && head.Verdict == EquityBrief.Core.Loop.RuleVerdict.NotTested && OldResults.Waits())
        {
            return html.Append("</div>").ToString();
        }

        if (boxes.Count == 0)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-history=\"none\">{(head.Verdict == EquityBrief.Core.Loop.RuleVerdict.NotTested ? "No monthly test has read this rule on this index yet." : "The test could not walk this rule over the history, so it holds no year and no chance of luck to draw.")}</p></div>")).ToString();
        }

        html.Append("<h4>Did it beat the easy alternative?</h4>");
        html.Append(FormattableString.Invariant($"<p class=\"sh-line\">{(head.Better is { } better && head.Counted is { } counted and > 0 ? FormattableString.Invariant($"Better in {better} of {counted} complete {(counted == 1 ? "year" : "years")}. ") : string.Empty)}Each bar is a test year: right of the line where its {(book ? "holdings" : "trades")} beat {(book ? BookAgainst(head.Family, "their") : "the same plan bought on every stock that night")}, left where they did not, and as long as the difference, {(book ? "in points a month" : "per $1 risked a trade")}.</p>"));

        if (head.JudgedFrom is { } judgedFrom)
        {
            html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-judged-from=\"{judgedFrom}\">Its verdict reads the years from {judgedFrom} alone. The years before are shown beside them, {Escaped(CutoffLabel)}.</p>"));
        }

        var bars = new List<YearBar>();

        foreach (var stored in boxes)
        {
            var box = stored with { Word = YearWord(stored.Word, book ? stored.Edge * 100 : stored.Edge) };
            var before = head.JudgedFrom is { } judged && box.Year < judged;
            var year = head.Years.FirstOrDefault(row => row.Year == box.Year);
            var said = year is null ? string.Empty : FormattableString.Invariant($" title=\"{box.Year}: {year.Units} {(book ? (year.Units == 1 ? "month" : "months") : (year.Units == 1 ? "trade" : "trades"))}, {Escaped(YearTotals(head.Unit, year.Total, year.ComparedTotal))}{(before ? ", " + Escaped(CutoffLabel) : string.Empty)}\"");

            bars.Add(new YearBar(
                box.Year,
                box.Complete,
                year is null ? "-" : year.Units.ToString("#,0", Invariant),
                book ? box.Edge * 100 : box.Edge,
                box.Edge is { } edge ? book ? SignedTwo(edge * 100) : SignedCents(edge) : Escaped(box.Word),
                FormattableString.Invariant($" data-word=\"{Escaped(box.Word)}\" data-edge=\"{(box.Edge is { } held ? held.ToString("R", Invariant) : "none")}\"{(before ? " data-before-cutoff=\"1\"" : string.Empty)}{said}")));
        }

        html.Append(YearBars(" data-test-years", book ? "Months" : "Trades", Meanings.Short("Against the others", book ? "Against " + BookAgainst(head.Family, "their") + ", in points a month" : "Against the same plan bought on every stock that night, per $1 risked a trade", "r"), bars));
        html.Append("<h4>Could that just be luck?</h4>");

        if (head.Luck is { } luck)
        {
            html.Append(LuckSaid(luck));
        }
        else
        {
            html.Append("<p class=\"degraded\" data-luck=\"none\">Too few blocks of sessions were read to say how often luck alone would do as well.</p>");
        }

        if (head.Head)
        {
            html.Append(FormattableString.Invariant($"<p class=\"sh-warn\">{Escaped(TunedLine)}</p>"));
        }

        return html.Append("</div>").ToString();
    }

    // A verdict's word with its sentence behind it, opened where the word stands.
    static string VerdictMeant(string verdict, string shown, string classes) =>
        FormattableString.Invariant($"<span class=\"{classes}\" data-verdict=\"{Escaped(verdict)}\" title=\"{Escaped(VerdictSaid(verdict))}\" tabindex=\"0\">{Escaped(shown)}</span>");

    // A verdict's word as drawn: of a rule no test has read, that no new result is in while the older ones stand on no page.
    static string VerdictWord(string verdict) =>
        verdict == EquityBrief.Core.Loop.RuleVerdict.NotTested ? OldResults.NoneYetOr(verdict) : verdict;

    // A test's verdict in a plain sentence beside its word.
    static string VerdictSaid(string verdict) =>
        verdict == EquityBrief.Core.Loop.RuleVerdict.Passed ? "Passed: over its test years it beat the easy alternative by more than luck alone would."
        : verdict == EquityBrief.Core.Loop.RuleVerdict.WithinLuck ? "Within luck: over its test years it did better than the easy alternative, but not by more than a rule picking at random could have."
        : verdict == EquityBrief.Core.Loop.RuleVerdict.Chosen ? "Its settings were chosen on these years, so they cannot judge it; its own trades will."
        : verdict == EquityBrief.Core.Loop.RuleVerdict.NotTested ? OldResults.Or("No monthly test has read it yet.")
        : verdict.StartsWith(EquityBrief.Core.Loop.RuleVerdict.NotTestablePrefix, StringComparison.Ordinal) ? "The past years cannot test it, because the store does not hold what it reads for them; its own trades will judge it."
        : "It failed one of the test's checks, so the test does not judge it better than the easy alternative.";

    // The S&P 500's heavyweights over the long history, whose fund holdings the long members' run reads from October 2018.
    public const string HeavyweightHoldingsLine = "The long history holds heavyweight picks only from October 2018, when the fund-holdings data begins.";

    // The rule over the long history from its family's first test year: whether it passed, the years better and its trades,
    // how often luck would do as well, the years it was chosen on and, where it holds any, the years before them; and the rules
    // of every index summed over the same history. Every figure is the long step's row, each said in a sentence.
    public static string LongRecord(PaperLongVerdict? own, LoopPooledRow? pooled, PastResult? past = null)
    {
        var html = new StringBuilder();
        var book = own?.Book ?? false;
        var unit = book ? "months" : "trades";

        html.Append(FormattableString.Invariant($"<div class=\"score-long\" data-long=\"{(own is null ? "none" : own.Why is not null ? "not walked" : own.Passed ? "passed" : "did not pass")}\"{past?.Attributes}><h4>{LongHeading}</h4>"));

        if (own is null)
        {
            return html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-long-line=\"none\">{OldResults.NoneYetSaid("No monthly run has tested this rule over the long history yet.")}</p></div>")).ToString();
        }

        if (own.Why is { } why)
        {
            html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-long-line=\"why\">{Escaped(Capitalised(why))}.</p>"));
        }
        else
        {
            var standingFrom = EquityBrief.Core.History.LongLedger.StandingFrom.Year;
            var none = own.FirstTestYear < standingFrom && own.NeverSeenUnits == 0;

            // Where the long test holds none of the years before 2019 it says why, and its verdict names the years it read; a
            // heavyweight book on an index whose fund holdings begin in October 2018 says that its history does.
            html.Append(own.NoneBefore is { } before ? FormattableString.Invariant($"<p data-long-years=\"none before\">{Escaped(before)}</p>") : string.Empty);

            html.Append(FormattableString.Invariant($"<p data-long-line=\"verdict\">From {own.NeverSeenFrom ?? (none ? own.ChosenFrom ?? standingFrom : own.FirstTestYear)} on, it {(own.Passed ? "passed" : "did not pass")}: better than the easy alternative in {own.Better ?? 0} of {own.Counted ?? 0} years, over {(own.Units ?? 0).ToString("N0", Invariant)} {unit}. {LongLuck(own.Adjusted)}</p>"));
            html.Append(MissedLine(own));

            if (own.NeverSeenUnits > 0)
            {
                html.Append(FormattableString.Invariant($"<p data-long-years=\"never seen\">From {own.NeverSeenFrom ?? own.FirstTestYear} to {standingFrom - 1}, years its settings were not chosen on: {Escaped(UnitsWithLead(own.Family, own.NeverSeenUnits, own.NeverSeenLead, book))}.</p>"));
            }

            html.Append(FormattableString.Invariant($"<p data-long-years=\"chosen on\">From {own.ChosenFrom ?? standingFrom} on: {Escaped(UnitsWithLead(own.Family, own.ChosenUnits, own.ChosenLead, book))}. Its settings were chosen on these years, so they read better than it is likely to do from here.</p>"));
        }

        if (pooled is not null)
        {
            html.Append(FormattableString.Invariant($"<p data-long-pooled=\"{(pooled.Passed ? "passed" : "did not pass")}\">{PooledHeading} over the long history: it {(pooled.Passed ? "passed" : "did not pass")}, better in {pooled.Better} of {pooled.Counted} years over {PooledUnits(pooled)} on {Escaped(IndicesSaid(pooled.Indices))}. {LongLuck(pooled.Adjusted)}</p>"));
        }
        else
        {
            html.Append(FormattableString.Invariant($"<p data-long-pooled=\"none\">{PooledHeading}: not summed yet.</p>"));
        }

        return html.Append("</div>").ToString();
    }

    static string LongLuck(double? adjusted) =>
        "The chance that a rule picking at random would do as well: " + ChanceMark.Draw(adjusted, LoopGate.Bar);

    // The running revision's variants, a row each that unfolds to its one change, its tiles and its own tabs, every row
    // saying what the running revision did with the same stock.
    public string VariantsOf(PaperPageView page, PaperAccountView head, PaperLink link)
    {
        var variants = page.Accounts.Where(account => account.Family == head.Family && account.Standing == PaperAccountView.Variant).ToArray();
        var coming = (page.Coming ?? []).Where(one => one.Family == head.Family).ToArray();
        var name = head.Revision?.Name ?? "The rule";

        if (variants.Length == 0 && coming.Length == 0)
        {
            return "<p class=\"degraded\" data-variants=\"0\">No variant is registered for this rule.</p>";
        }

        // A rule whose revision and every variant have made no trade since its record began says why in one line.
        var none = NoTradeLine([head, .. variants], coming.Length, head.Family) is { } said
            ? FormattableString.Invariant($"<p class=\"paper-no-trade\" data-no-trade=\"{variants.Length}\">{Escaped(said)}</p>")
            : string.Empty;

        var headTrades = page.Traded.GetValueOrDefault(head.Key) ?? [];
        var stopped = StoppedByTheNews(page, head);
        var checkedByNews = page.News is { From: not null };
        var html = new StringBuilder("<div class=\"revision-variants\" data-as-worded>");

        // The past test each variant's last column reads, none where no test has read it; the record beside it is its own on paper.
        PastResult? Past(PaperAccountView variant) =>
            (ReadByTheMonthlyRun(variant) ? variant.Passed!.Run : variant.TestRun) is { } ran ? PastResult.Of(SameFigures.IndexOf(link.Universe), head.Family, ran) : null;

        html.Append(none);
        html.Append(FormattableString.Invariant($"<p class=\"sub-l\">Each variant is a copy of {Escaped(name.ToLowerInvariant())} with something changed, traded only on paper and never as picks. One that changes more than one thing says so. A variant that does better can become the next revision, but only on your word. Each opens on a page of its own.{(checkedByNews ? " " + Escaped(VariantsUnread(name.ToLowerInvariant())) : string.Empty)}</p>"));

        if (variants.Length > 0 && variants.All(variant => Past(variant) is null) && OldResults.Waits())
        {
            html.Append(FormattableString.Invariant($"<p class=\"sub-l\" data-none-yet>No variant has a result on past years for now. {Escaped(OldResults.Or(string.Empty))}</p>"));
        }

        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table vtable\" data-variants=\"{variants.Length}\"><thead><tr>{Meanings.Short("Variant", "Variant, named by how it differs from " + name.ToLowerInvariant())}<th class=\"r\">Trades</th>{Meanings.Short("Not shared", "Trades " + name.ToLowerInvariant() + " did not take" + (checkedByNews ? ", less those the news stopped" : string.Empty), "r")}<th class=\"r vres\">Result so far</th><th class=\"vpast\">On past years</th></tr></thead><tbody>"));

        foreach (var variant in variants)
        {
            PaperBoughtView[] trades = [.. Counted(page.Traded.GetValueOrDefault(variant.Key) ?? [])];
            // A stock the running revision only waits for, or never listed, it has not taken; one whose buy the news stopped it picked too.
            var alone = trades.Count(trade => !headTrades.Any(same => same.Ticker == trade.Ticker && same.Listed == trade.Listed) && !stopped.Contains((trade.Ticker, trade.Listed)));
            double[] ended = [.. ResultsOf(trades)];
            var own = link with { Rule = head.Family, Pick = variant.Key, Tab = null, Page = 1 };

            html.Append(FormattableString.Invariant($"<tr class=\"vrow\" data-account=\"{Escaped(variant.Key)}\" data-standing=\"{variant.Standing}\" data-trades=\"{trades.Length}\" data-changes=\"{ChangesOf(variant)}\" id=\"variant-{Escaped(variant.Key)}\">"));
            html.Append(FormattableString.Invariant($"<td><a class=\"vbtn\" title=\"{Escaped(variant.Words)}\" href=\"{Escaped(own.Href)}\"><b>{Escaped(VariantName(variant))}</b></a>{(variant.Since is { } since ? FormattableString.Invariant($"<span class=\"row-note\">since {since:d MMM yyyy}</span>") : string.Empty)}{TestNotes(variant.Line, name)}{PassedNotes(variant)}{AccountNote(variant)}</td>"));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{trades.Length}</td><td class=\"r num\">{alone}</td>"));
            html.Append(FormattableString.Invariant($"<td class=\"r num vres\" data-return=\"{(variant.Walk?.Return is { } held ? held.ToString("R", Invariant) : "none")}\"><span class=\"vres-line\">{(ended.Length > 0 ? Escaped(PerRisk(ended.Average())) + " risked" : "none closed")}</span>{(variant.Walk?.Return is { } made ? FormattableString.Invariant($"<span class=\"row-note\">{PaperPercent(made)} on the account</span>") : string.Empty)}{(variant.TooFew is { } few ? FormattableString.Invariant($"<span class=\"too-few\">{Escaped(few)}</span>") : string.Empty)}</td>"));

            html.Append(FormattableString.Invariant($"<td class=\"vpast\"{Past(variant)?.Attributes}>{PastCell(variant)}</td>"));
            html.Append("</tr>");
        }

        // A variant registered after the newest night, which no night has read yet: its change and its first night.
        foreach (var one in coming)
        {
            html.Append(FormattableString.Invariant($"<tr class=\"vrow coming\" data-standing=\"coming\" data-registered=\"{DayOf(one.Registered)}\" data-first-night=\"{(one.FirstNight is { } first ? DayOf(first) : "none")}\"><td><b>{Escaped(one.Line?.Name ?? Capitalised(one.Changes ?? one.Short))}</b>{TestNotes(one.Line, name)}<span class=\"pv-note\" data-note=\"coming\">{Escaped(ComingLine(one))}</span></td><td class=\"r num\">0</td><td class=\"r num\">0</td><td class=\"r num\" data-return=\"none\">none yet</td><td></td></tr>"));
        }

        html.Append("</tbody></table></div></div>");

        return html.ToString();
    }

    // What a test does beside its rule, under its name: the rule's side, the test's, what that moves, and that it changes more than one
    // thing where it does. The variants of a revision share what it does, so each side is one line and no sentence said again on each.
    // see: Everything running lists each test as what its rule does and what the test does instead
    static string TestNotes(TestLine? told, string rule)
    {
        static string Said(IReadOnlyList<string> each) => Escaped(string.Join("; ", each.Select(Uncapitalised)));

        return told is not { } line ? string.Empty
            : FormattableString.Invariant($"{(line.ChangesMore ? FormattableString.Invariant($"<span class=\"row-note\" data-more>{TestLine.MoreThanOne}</span>") : string.Empty)}<span class=\"row-note\" data-rule-does>{Escaped(rule)}: {Said(line.RuleSays)}</span><span class=\"row-note\" data-test-does>This variant: {Said(line.TestSays)}</span><span class=\"pv-reach\" data-effect>{Escaped(line.Effect)}</span>");
    }

    // A variant's own page: what it changes from the running revision, its tiles and its lists, every row saying what the running
    // revision did with the same stock.
    // see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
    public string VariantCard(PaperPageView page, PaperAccountView head, PaperAccountView variant, PaperLink link)
    {
        var headTrades = page.Traded.GetValueOrDefault(head.Key) ?? [];
        var headWaiting = page.Waiting.GetValueOrDefault(head.Key) ?? [];
        var trades = page.Traded.GetValueOrDefault(variant.Key) ?? [];
        var waiting = page.Waiting.GetValueOrDefault(variant.Key) ?? [];
        var name = head.Revision?.Name ?? "The rule";
        var lower = Escaped(name.ToLowerInvariant());
        var stopped = StoppedByTheNews(page, head);

        string Against(string ticker, DateOnly listed) =>
            headTrades.FirstOrDefault(trade => trade.Ticker == ticker && trade.Listed == listed) is { } same
                ? same.Open is not null ? "Holds it too" : FormattableString.Invariant($"Took it too, sold {same.Ended:d MMM}")
                : headWaiting.FirstOrDefault(order => order.Ticker == ticker && order.Placed == listed) is { } order
                    ? order.BuyPrice is { } buy ? FormattableString.Invariant($"{(order.Ranged ? "Buys it at up to" : "Waits to buy it at")} ${Figures.Price(buy)}") : "Buys it at the next open"
                    : stopped.Contains((ticker, listed)) ? "Picked it too, and the news stopped its buy" : "Did not take it";

        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"revision-card variant-card\" data-as-worded data-account=\"{Escaped(variant.Key)}\" data-standing=\"{variant.Standing}\" data-changes=\"{ChangesOf(variant)}\">"));

        html.Append(FormattableString.Invariant($"<div class=\"plan-box\" data-plan=\"changed\"><div class=\"k chg\">Its change<span class=\"chg-tag\">Changed</span></div><div class=\"v chg\">{Escaped(VariantName(variant))}.{PassedNotes(variant)}{(variant.Passed is { } pass ? FormattableString.Invariant($"<span class=\"row-note\" data-passed-said>{Escaped(pass.Said())}</span>") : string.Empty)}</div>"));

        if (variant.Line is { } line)
        {
            html.Append(FormattableString.Invariant($"<div class=\"k\">{Escaped(name)} does this</div><div class=\"v\" data-rule-does>{Escaped(line.Rule)}.</div>"));
            html.Append(FormattableString.Invariant($"<div class=\"k chg\">This variant does this instead<span class=\"chg-tag\">Changed</span></div><div class=\"v chg\" data-test-does>{Escaped(line.Test)}.</div>"));
            html.Append(FormattableString.Invariant($"<div class=\"k\">What that moves</div><div class=\"v\" data-effect>{Escaped(line.Effect)}.{(line.ChangesMore ? FormattableString.Invariant($"<span class=\"row-note\" data-more>{TestLine.MoreThanOne}, so a good or a bad result can't be put down to one of them.</span>") : string.Empty)}</div>"));
        }

        html.Append(FormattableString.Invariant($"<div class=\"k\">Everything else</div><div class=\"v\">Same as {lower}.</div></div>"));

        html.Append(RevisionTiles(variant, trades, waiting));
        html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">Every row says what {lower} did with the same stock.</p>"));
        html.Append(Lists(trades, waiting, page.Left.GetValueOrDefault(variant.Key) ?? [], link, Against, name, (ticker, listed) => page.ProfitFrom.GetValueOrDefault(PaperPageView.ProfitKey(variant.Key, ticker, listed))));

        return html.Append("</div>").ToString();
    }

    // The rules running on an index, live or provisional, in the order the pages name them: those a rule's page links, and those
    // whose own page the sweep after each night draws.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public static IReadOnlyList<PaperAccountView> RunningRules(IReadOnlyList<PaperAccountView> accounts) =>
        [.. accounts.Where(account => account.Head).OrderBy(account => SetupFamilies.OrderOf(account.Family))];

    // The rules as links in place of a choice, each opening its own page, the one drawn marked.
    public static string RuleLinks(IReadOnlyList<PaperAccountView> accounts, string chosen, PaperLink link) =>
        "<nav class=\"rule-links\" aria-label=\"The rules\" data-as-worded>"
        + string.Concat(RunningRules(accounts).Select(head =>
            FormattableString.Invariant($"<a class=\"rule-link\" data-family=\"{Escaped(head.Family)}\" href=\"{Escaped((link with { Rule = head.Family, Pick = null, Tab = null, Page = 1 }).Href)}\"{(head.Family == chosen ? " aria-current=\"page\"" : string.Empty)}>{Escaped(FamilyName(head.Family))}</a>")))
        + "</nav>";

    // The top of a stock's own page: each open trade and waiting order the rules' revisions hold on it, the revision, when it
    // was bought or placed, its price, stop and one take-profit, its days left and where it stands; nothing where none holds it.
    public static string NameTradesCard(string ticker, IReadOnlyList<NameTradeView> trades)
    {
        if (trades.Count == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder(FormattableString.Invariant($"<section class=\"card name-trades\" data-card=\"name-trades\" data-ticker=\"{Escaped(ticker)}\" data-trades=\"{trades.Count}\" data-as-worded><div class=\"card-b\"><h3 class=\"card-t\">{Escaped(ticker)} on the rules' paper trades</h3>"));

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table\"><thead><tr><th>Setup</th><th>State</th><th class=\"r\">Price</th><th class=\"r\">Sells on a close below</th>" + Meanings.Short("Take-profit", TakesProfitAt, "r") + "<th class=\"r\">Days left</th><th>Where it stands</th></tr></thead><tbody>");

        foreach (var trade in trades)
        {
            html.Append(FormattableString.Invariant($"<tr data-family=\"{Escaped(trade.Family)}\" data-waiting=\"{Flag(trade.Waiting)}\" data-ticker=\"{Escaped(ticker)}\" data-placed=\"{trade.Placed:yyyy-MM-dd}\" data-take-profit=\"{TakeProfitMark(trade.TakeProfit)}\"{App.SinglePageApp.StateMarks(trade.Status?.Kind ?? string.Empty, trade.Status)}><td><span class=\"tag-stack\"><span class=\"fam-tag\" data-family=\"{Escaped(trade.Family)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(trade.Family)}\"></span>{Escaped(FamilyName(trade.Family))}</span><span class=\"vtag\">{Escaped(trade.Revision)}</span></span></td>"));
            html.Append(FormattableString.Invariant($"<td data-words>{(trade.Status is { } status ? Escaped(status.Words) : trade.Waiting ? FormattableString.Invariant($"Waiting to buy, placed {trade.Placed:d MMM}") : FormattableString.Invariant($"Bought {trade.Bought:d MMM yyyy}"))}</td>"));
            html.Append(MoneyTd(trade.Price, trade.Waiting ? "its buy price" : "paid"));
            html.Append(MoneyTd(trade.Stop, trade.Stop is null ? null : EquityBrief.Core.Paper.HowItSells.Short(EquityBrief.Core.Paper.HowItSells.AtThatClose(trade.Family, trade.Placed)), App.SinglePageApp.StopFact));
            html.Append(MoneyTd(trade.TakeProfit, trade.TakeProfit is null ? "none: sells on its time limit" : trade.TakeProfitNote, App.SinglePageApp.TakeProfitFact));
            html.Append(FormattableString.Invariant($"<td class=\"r num\">{(trade.DaysLeft is { } days ? days.ToString(Invariant) : "-")}</td><td>{Escaped(trade.Standing)}</td></tr>"));
        }

        return html.Append("</tbody></table></div></div></section>").ToString();
    }

    public const string StartingTonight = "If you were starting tonight";
}
