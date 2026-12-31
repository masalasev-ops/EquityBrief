using System.Globalization;
using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// Everything running, under Paper trading: one strategy at a time and one index at a time inside it, each test beside what its rule does,
// with the shared accounts and what waits for the operator's yes among the choices. Each choice is an address of the page, so its index and
// the one in the bar's menu are one.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed partial class SinglePageApp
{
    public const string RunningEntry = "Everything running";

    public const string RunningRoute = "#/paper/running";

    public const string RunningScreen = "/screens/paper/running";

    // The page on an index with a strategy, the shared accounts or the waiting tests picked.
    public static string RunningAddress(UniverseChoice chosen, string? picked = null) =>
        RunningRoute + "?" + Universes.Query + "=" + chosen.Word + (picked is null ? string.Empty : "&" + OlderOfKey + "=" + picked);

    // The address the bar's index menu opens the page at with an index after it, what is picked kept.
    public static string RunningIndexRoute(string picked) => RunningRoute + "?" + OlderOfKey + "=" + picked;

    // One sentence of what each strategy does.
    static readonly Dictionary<string, string> RunningSays = new(StringComparer.Ordinal)
    {
        [SetupFamilies.Pullback] = "Buys a stock in an uptrend after a dip, once it turns back up.",
        [BreakoutRule.Name] = "Buys a stock that closes at a new high on heavy volume.",
        [DriftRule.Name] = "Buys a stock that jumps after beating its earnings estimate.",
        [HeavyweightRule.Name] = "Holds the strongest large companies of each sector, chosen once a month.",
        [QualityRule.Name] = "Holds good companies priced no higher than their own usual, chosen once a month.",
        [ImprovingRule.Name] = "Buys a company when a new filing shows its business improving.",
        [EverythingRunning.Picker] = "The AI model on your computer picks stocks from the facts stored about each.",
    };

    static string RunningName(string strategy) => strategy == EverythingRunning.Picker ? PickerMenu : MarkRenderer.FamilyName(strategy);

    static string RunningColour(string picked) => picked switch
    {
        EverythingRunning.Picker => "var(--research)",
        EverythingRunningView.TheShared or EverythingRunningView.TheWaiting => "var(--accent)",
        _ => $"var(--fam-{picked})",
    };

    static string RunningTests(int count) => MarkRenderer.Many(count, "test", "tests");

    public static string RunningRegion(EverythingRunningView view, UniverseChoice chosen, decimal started, string selector = "")
    {
        var html = new StringBuilder();
        var heading = PaperMenu + ", " + RunningEntry;

        html.Append(Invariant($"<section class=\"everything-running\" data-index=\"{Escaped(chosen.Code)}\" data-running-of=\"{Escaped(view.Picked)}\" data-running-paper=\"{view.OnPaper}\" data-running-accounts=\"{view.Accounts}\" data-running-shared=\"{view.Shared.Count}\" data-running-tests=\"{view.Tests}\" data-running-waiting=\"{view.Waits}\">"));
        html.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", view.Night is { } on ? "What runs on paper now, its money at the close of " + on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "No night is stored yet"));
        html.Append(selector);
        html.Append(Invariant($"<div class=\"ap-title\"><div><div class=\"lbl\">{PaperMenu}</div><h1>{RunningEntry}</h1><p class=\"er-sum\"><b>{view.OnPaper:#,0} on paper:</b> {MarkRenderer.Many(view.Accounts, "main account", "main accounts")}, {MarkRenderer.Many(view.Shared.Count, "shared account", "shared accounts")}, {RunningTests(view.Tests)} and {view.Waits:#,0} waiting. A test is a copy of a rule with something changed. It has its own paper money, starts only when you say yes and replaces the rule only on your word.</p></div></div>"));
        html.Append("<div class=\"er-lay\"><nav class=\"er-rail\" aria-label=\"Choose a strategy\">");

        foreach (var strategy in view.Strategies)
        {
            html.Append(RunningPick(view, chosen, strategy.Strategy, RunningName(strategy.Strategy), RunningTests(strategy.Tests)));
        }

        html.Append(RunningPick(view, chosen, EverythingRunningView.TheShared, "Shared accounts", view.Night >= SharedPaper.Opens ? MarkRenderer.Many(view.Shared.Count, "account", "accounts") : Invariant($"open {SharedPaper.Opens:d MMM}")));
        html.Append(view.Waits == 0 ? string.Empty : RunningPick(view, chosen, EverythingRunningView.TheWaiting, RunningWaits, RunningTests(view.Waits)));
        html.Append(Invariant($"</nav><section class=\"er-panel\" style=\"--f:{RunningColour(view.Picked)}\">"));
        html.Append(view.Picked switch
        {
            EverythingRunningView.TheShared => RunningSharedPanel(view, started),
            EverythingRunningView.TheWaiting => RunningWaitingPanel(view),
            _ when view.Strategies.FirstOrDefault(one => one.Strategy == view.Picked) is { } strategy => RunningStrategyPanel(strategy, chosen),
            _ => string.Empty,
        });

        return html.Append("</section></div></section>").ToString();
    }

    static string RunningPick(EverythingRunningView view, UniverseChoice chosen, string key, string name, string count) =>
        Invariant($"<a class=\"er-pick\" data-running-pick=\"{Escaped(key)}\" style=\"--f:{RunningColour(key)}\" href=\"{Escaped(RunningAddress(chosen, key))}\"{(view.Picked == key ? " aria-current=\"true\"" : string.Empty)}><b>{Escaped(name)}</b><span>{Escaped(count)}</span></a>");

    static string RunningStrategyPanel(RunningStrategy strategy, UniverseChoice chosen)
    {
        var html = new StringBuilder(Invariant($"<h2>{Escaped(RunningName(strategy.Strategy))}</h2><p class=\"er-say\">{Escaped(RunningSays.GetValueOrDefault(strategy.Strategy, string.Empty))}</p><div class=\"er-its\" role=\"group\" aria-label=\"Choose an index\">"));

        foreach (var index in Universes.Offered)
        {
            var rule = strategy.Rules.FirstOrDefault(one => one.Index == index.Code);

            html.Append(Invariant($"<a class=\"er-it\" data-running-index=\"{Escaped(index.Code)}\" data-tests=\"{rule?.Tests.Count ?? 0}\" href=\"{Escaped(RunningAddress(index, strategy.Strategy))}\"{(index == chosen ? " aria-current=\"true\"" : string.Empty)}><span class=\"er-itn\"><b>{Escaped(index.Name)}</b> {Escaped(index.Cap)}</span>{(rule is null ? "<span class=\"er-itv\">Not running here</span>" : RunningOnIndex(rule))}</a>"));
        }

        return html.Append("</div>").Append(RunningTable(strategy.Strategy, strategy.Rules.FirstOrDefault(one => one.Index == chosen.Code), chosen)).ToString();
    }

    static string RunningOnIndex(RuleWithTests rule)
    {
        var version = Invariant($"<span class=\"er-itv\">{Escaped(rule.Version ?? "The settings it runs")}{(rule.Since is { } since ? Invariant($", since {since:d MMM}") : string.Empty)}</span>");

        return version + (rule.Account is { } account
            ? Invariant($"<span class=\"er-itm\" data-running-made=\"{account.Made:0.00}\">Made <b>{MarkRenderer.SignedMoney(account.Made)}</b>{(rule.FundMade is { } fund ? " · its fund " + MarkRenderer.SignedPlain(fund) : string.Empty)}</span><span class=\"er-itv\">{account.OpenCount:#,0} open, {account.ClosedCount:#,0} sold · {RunningTests(rule.Tests.Count)}</span>")
            : Invariant($"<span class=\"er-itm\">Has not traded yet</span><span class=\"er-itv\">{RunningTests(rule.Tests.Count)}</span>"));
    }

    static string RunningTable(string strategy, RuleWithTests? rule, UniverseChoice chosen)
    {
        if (rule is null || rule.Tests.Count == 0)
        {
            return "<p class=\"er-none\" data-running-rows=\"0\">No tests run on this index.</p>";
        }

        var html = new StringBuilder(Invariant($"<table class=\"er-table\" data-running-rows=\"{rule.Tests.Count}\"><thead><tr><th class=\"er-name\">Test</th><th class=\"er-does\">The rule does this</th><th class=\"er-does\">The test does this instead</th><th>Effect</th><th>Since</th><th class=\"r\">Made</th><th class=\"r\">Against the rule</th></tr></thead><tbody>"));

        foreach (var test in rule.Tests)
        {
            var link = strategy == EverythingRunning.Picker ? new JudgeTradesLink(chosen.Word, test.Key).Href() : Escaped(Invariant($"{PaperRuleRoute}{strategy}/{test.Key}?{Universes.Query}={chosen.Word}"));

            html.Append(Invariant($"<tr data-running-test=\"{Escaped(test.Key)}\" data-changes=\"{test.Line.Changes}\"{(test.Account is { } held ? Invariant($" data-running-made=\"{held.Made:0.00}\"") : string.Empty)}{(test.AgainstItsRule is { } apart ? Invariant($" data-running-against=\"{apart:0.00}\"") : string.Empty)}><td class=\"nm\"><a href=\"{link}\">{Escaped(test.Line.Name)}</a>{RunningMoreThanOne(test.Line)}</td>"));
            html.Append(RunningTwoSides(test.Line));
            html.Append(Invariant($"<td data-l=\"Effect\">{Escaped(test.Line.Effect)}</td><td class=\"nw\" data-l=\"Since\">{(test.Since is { } since ? since.ToString("d MMM", CultureInfo.InvariantCulture) : "Not started")}</td>"));
            html.Append(test.Account is { } account
                ? Invariant($"<td class=\"r num\" data-l=\"Made\">{MarkRenderer.SignedMoney(account.Made)}</td><td class=\"r num\" data-l=\"Against the rule\">{RunningAgainst(test.AgainstItsRule)}</td></tr>")
                : "<td class=\"r\" data-l=\"Made\">Not yet</td><td class=\"r\" data-l=\"Against the rule\">Not yet</td></tr>");
        }

        return html.Append(Invariant($"</tbody></table><p class=\"er-note\">Against the rule counts only the days both have run.{RunningBegan(rule.Tests)}</p>")).ToString();
    }

    // Why a gap may not be the change's own doing, where a test on the table began with its rule's trades already running.
    static string RunningBegan(IReadOnlyList<RunningTest> tests)
    {
        var after = tests.Count(test => test.AfterItsRule);

        return after == 0 ? string.Empty
            : tests.Count == 1 ? " This test began after its rule, which already held trades, so part of its gap can come from the start date and not from the change."
            : after * 2 > tests.Count ? " Most tests began after their rule, which already held trades, so part of the gap can come from the start date and not from the change."
            : Invariant($" {(after == 1 ? "One of these tests began after its rule" : Invariant($"{after:#,0} of these {tests.Count:#,0} tests began after their rule"))}, which already held trades, so part of {(after == 1 ? "its" : "their")} gap can come from the start date and not from the change.");
    }

    static string RunningTwoSides(TestLine line) =>
        Invariant($"<td data-l=\"The rule\" data-rule-does>{RunningSaid(line.RuleSays)}</td><td class=\"ch\" data-l=\"This test\" data-test-does>{RunningSaid(line.TestSays)}</td>");

    // Each thing said on a line of its own, since many tests of one strategy share what it does.
    static string RunningSaid(IReadOnlyList<string> said) =>
        said.Count == 1 ? Escaped(said[0]) : string.Concat(said.Select((one, at) => at == 0 ? $"<span>{Escaped(one)}</span>" : $"<div>{Escaped(one)}</div>"));

    static string RunningMoreThanOne(TestLine line) => line.ChangesMore ? Invariant($"<small data-more>{TestLine.MoreThanOne}</small>") : string.Empty;

    // What a test made beside its rule, over the days both ran.
    static string RunningAgainst(decimal? apart) =>
        apart is not { } by ? "Not yet"
        : Math.Round(by, 0, MidpointRounding.AwayFromZero) is var whole && whole == 0m ? "The same"
        : MarkRenderer.Whole(Math.Abs(whole)) + (whole > 0m ? " better" : " worse");

    static string RunningSharedPanel(EverythingRunningView view, decimal started)
    {
        var strategies = MarkRenderer.SmallCounts[view.Strategies.Count(one => one.Strategy != EverythingRunning.Picker)];
        var opens = view.Night >= SharedPaper.Opens ? "Opened" : "Opens";
        var html = new StringBuilder(Invariant($"<h2>Shared accounts</h2><p class=\"er-say\">One ${started:#,0} for all {strategies} strategies' orders, in place of {strategies} separate accounts. When cash runs short, the biggest 6-month riser buys first.</p><table class=\"er-table\" data-running-rows=\"{view.Shared.Count}\"><thead><tr><th>Account</th><th>{opens}</th><th class=\"r\">Made</th><th class=\"r\">Its fund, same days</th><th>Trades</th></tr></thead><tbody>"));

        foreach (var shared in view.Shared)
        {
            var index = Universes.ByCode(shared.Index) ?? Universes.Large;
            var made = shared.Account?.Made ?? 0m;
            decimal? fund = shared.Account is not { } account ? 0m : account.AccountAgainst is { } apart ? account.Made - apart : null;
            var trades = shared.Account is { Trades.Count: > 0 } traded ? Invariant($"{traded.OpenCount:#,0} open, {traded.ClosedCount:#,0} sold") : "none yet";

            html.Append(Invariant($"<tr data-running-shared-of=\"{Escaped(shared.Index)}\"><td class=\"nm\"><a href=\"{Escaped(SharedAddress(index, new SharedPages()))}\">{Escaped(index.Name)}, {Escaped(index.Cap)}</a></td><td data-l=\"{opens}\">{SharedPaper.Opens:d MMM}</td><td class=\"r num\" data-l=\"Made\">{MarkRenderer.SignedMoney(made)}</td><td class=\"r num\" data-l=\"Its fund\">{(fund is { } same ? MarkRenderer.SignedMoney(same) : "Not read")}</td><td data-l=\"Trades\">{trades}</td></tr>"));
        }

        return html.Append("</tbody></table>").ToString();
    }

    public const string RunningWaits = "Waiting for your yes";

    // What waits for the operator's yes: the tests followed beside a rule, each told against it, and what else could become a test.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    static string RunningWaitingPanel(EverythingRunningView view)
    {
        var html = new StringBuilder(Invariant($"<h2>{RunningWaits}</h2><p class=\"er-say\">No test starts by itself. Each one here is only followed until you say yes, and holds no account. A strategy has room for {EverythingRunning.Places} tests on an index.</p>"));

        if (view.Waiting.Count > 0)
        {
            html.Append(Invariant($"<table class=\"er-table\" data-running-rows=\"{view.Waiting.Count}\"><thead><tr><th class=\"er-does\">Strategy and index</th><th class=\"er-does\">The rule does this</th><th class=\"er-does\">The test does this instead</th><th>Followed since</th></tr></thead><tbody>"));

            foreach (var test in view.Waiting)
            {
                html.Append(Invariant($"<tr data-running-waits=\"{Escaped(test.Strategy)} {Escaped(test.Index)}\" data-changes=\"{test.Line.Changes}\"><td class=\"nm\">{RunningWhere(test.Strategy, test.Index)}<small>{Escaped(test.Line.Name)}</small>{RunningMoreThanOne(test.Line)}</td>{RunningTwoSides(test.Line)}<td class=\"nw\" data-l=\"Followed since\">{test.From:d MMM}</td></tr>"));
            }

            html.Append("</tbody></table>");
        }

        WaitingIdea[] told = [.. view.Ideas.Where(idea => idea.Line is not null)];
        WaitingIdea[] others = [.. view.Ideas.Where(idea => idea.Line is null)];

        html.Append(RunningNotYet(view.Ideas));

        if (told.Length > 0)
        {
            html.Append(Invariant($"<table class=\"er-table\" data-running-ideas=\"{told.Length}\"><thead><tr><th class=\"er-does\">Strategy and index</th><th class=\"er-does\">The rule does this</th><th class=\"er-does\">The test does this instead</th><th>Waiting since</th></tr></thead><tbody>"));

            foreach (var idea in told)
            {
                html.Append(Invariant($"<tr data-running-waits=\"{Escaped(idea.Key)}\" data-idea-of=\"{Escaped(idea.Strategy)} {Escaped(idea.Index)}\" data-changes=\"{idea.Line!.Changes}\"><td class=\"nm\">{RunningWhere(idea.Strategy, idea.Index)}<small>{Escaped(idea.Line.Name)}</small>{RunningMoreThanOne(idea.Line)}</td>{RunningTwoSides(idea.Line)}<td class=\"nw\" data-l=\"Waiting since\">{idea.Since:d MMM}</td></tr>"));
            }

            html.Append("</tbody></table>");
        }

        if (others.Length > 0)
        {
            html.Append(Invariant($"<table class=\"er-table\" data-running-ideas=\"{others.Length}\"><thead><tr><th class=\"er-does\">Strategy and index</th><th class=\"er-does\">What it would do</th><th>Waiting since</th></tr></thead><tbody>"));

            foreach (var idea in others)
            {
                html.Append(Invariant($"<tr data-running-waits=\"{Escaped(idea.Key)}\"><td class=\"nm\">{RunningWhere(idea.Strategy, idea.Index)}</td><td class=\"ch\" data-l=\"What it would do\">{RunningSaid(idea.Says)}</td><td class=\"nw\" data-l=\"Waiting since\">{idea.Since:d MMM}</td></tr>"));
            }

            html.Append("</tbody></table>");
        }

        return html.ToString();
    }

    // How many of the ideas waiting could not start even on a yes, and why, those whose result leaves out checks their rule makes told
    // apart from those asking what no test does.
    static string RunningNotYet(IReadOnlyList<WaitingIdea> ideas)
    {
        IdeaLine[] held = [.. ideas.Select(idea => idea.Idea).OfType<IdeaLine>().Where(line => Survivors.CannotRunYet(line) is not null)];
        var without = held.Count(Survivors.LeavesChecksOut);

        string Said(int count, string one, string many) => count == 0 ? string.Empty
            : Invariant($"<p class=\"er-note\" data-running-not-yet=\"{count}\">{count:#,0} of these can't start yet, even with your yes. {(count == 1 ? one : many)}</p>");

        return Said(without, "Its result on past prices leaves out checks its rule makes, and a test can't leave those out yet.", "Their results on past prices leave out checks their rule makes, and a test can't leave those out yet.")
            + Said(held.Length - without, "It asks for something a test can't do yet.", "They ask for something a test can't do yet.");
    }

    static string RunningWhere(string strategy, string index) =>
        $"<b>{Escaped(RunningName(strategy))}, {Escaped((Universes.ByCode(index) ?? Universes.Large).Name)}</b>";
}
