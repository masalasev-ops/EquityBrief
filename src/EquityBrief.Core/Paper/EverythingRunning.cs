using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// One test as the page of everything running draws it: its account's key, what it is told in, the day its present account began, what
// that account made and what that is beside its rule's over the days both ran. A test that has walked no session yet has neither figure.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed record RunningTest(string Key, TestLine Line, DateOnly? Since)
{
    public PaperStatement? Account { get; init; }

    public decimal? AgainstItsRule { get; init; }

    // Whether its rule's account held or had traded something before this one began, so the two did not start alike.
    public bool AfterItsRule { get; init; }
}

// A rule on one index: the version it runs and since when, its account, and its tests. A version that starts after the night drawn has
// no account yet.
public sealed record RuleWithTests(string Index, string? Version, DateOnly? Since, IReadOnlyList<RunningTest> Tests)
{
    public PaperStatement? Account { get; init; }

    // What its fund made over the same days: handed in for the AI stock picker, whose pages draw its fund as a line of its own, and off
    // the account's figure beside its fund for every other; none where the fund's closes were not read.
    public decimal? Fund { get; init; }

    public decimal? FundMade => Fund ?? (Account is { AccountAgainst: { } apart } account ? account.Made - apart : null);
}

// A strategy, or the AI stock picker, on each index it runs on.
public sealed record RunningStrategy(string Strategy, IReadOnlyList<RuleWithTests> Rules)
{
    public int Tests => Rules.Sum(rule => rule.Tests.Count);
}

// A test that waits for a place among its rule's and holds no account, by the name it would be registered under, and the session it is
// followed from.
public sealed record WaitingTest(string Strategy, string Index, TestLine Line, DateOnly From, string Candidate);

// What could become a test and waits for the operator's yes: a key of its own, the strategy and the index it would run on, what it would
// do in the order it is said, and the day it began to wait.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public sealed record WaitingIdea(string Key, string Strategy, string Index, IReadOnlyList<string> Says, DateOnly Since)
{
    // What a version made from the AI stock picker's lessons of a month would do, said before the lessons themselves.
    public const string WithLessons = "Picks as the running version does, with what the model learned from its own closed picks added to what it reads:";

    // The idea's line where it is one of a strategy's own, and that line told beside the rule it would be a test of.
    public IdeaLine? Idea { get; init; }

    public TestLine? Line { get; init; }

    // A group of stocks' line where it is one, and the cut points either line's readings are held to.
    public BookLine? Book { get; init; }

    public IReadOnlyDictionary<string, double[]> Cuts { get; init; } = new Dictionary<string, double[]>(StringComparer.Ordinal);

    // What it made on past prices as the test it would be, beside its rule as it runs now; none where that is not worked.
    public IReadOnlyList<TestPastHalf> Past { get; init; } = [];

    // Why no test can do what it asks; none where one can.
    public string? NeverRuns => Idea is { } line ? Survivors.CannotRunYet(line) : null;

    // The settings it would run at beside a rule; none where its line cannot be stated as settings.
    public IReadOnlyDictionary<string, double>? SettingsBeside(IReadOnlyDictionary<string, double> running)
    {
        try
        {
            return Idea is { } line && NeverRuns is null ? Survivors.Parameters(line, running, Cuts)
                : Book is { } book ? Survivors.BookParameters(book, running, Cuts)
                : null;
        }
        catch (Exception unstated) when (unstated is ArgumentException or KeyNotFoundException)
        {
            return null;
        }
    }
}

// What runs on paper now, read off the register as it stands and nowhere else, so a test added, changed or stopped is listed so at once.
// Its money is each account's own, read off the accounts every other page draws.
// see: Everything running lists each test as what its rule does and what the test does instead
public static class EverythingRunning
{
    // The AI stock picker among the strategies.
    public const string Picker = "picker";

    // The tests a rule has room for beside itself.
    public const int Places = CandidateFamily.Maximum - 1;

    // Every strategy running as of an instant with its tests on each index, in the pages' order.
    public static IReadOnlyList<RunningStrategy> Of(IReadOnlyList<CandidateRow> register, DateTimeOffset at) =>
    [
        .. RunningSettings.Of(register, at)
            .GroupBy(one => one.Strategy, StringComparer.Ordinal)
            .OrderBy(group => SetupFamilies.OrderOf(group.Key))
            .Select(group => new RunningStrategy(group.Key, [.. group.Select(one => RuleOf(register, at, one)).OfType<RuleWithTests>()])),
    ];

    static RuleWithTests? RuleOf(IReadOnlyList<CandidateRow> register, DateTimeOffset at, RunningSetting setting)
    {
        var (large, name) = (setting.Index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(setting.Index));
        CandidateRow[] registrations = [.. RuleRegister.Registrations(setting.Strategy, large, name, register).Where(row => row.RegisteredAt <= at)];
        var (live, tests) = RuleRegister.LiveAndVariants(RuleRegister.Standing(setting.Strategy, large, name, register, DateOnly.FromDateTime(at.UtcDateTime), at));

        if (live is null)
        {
            return null;
        }

        var version = PaperBooks.RevisionsOf([.. registrations.Where(row => FamilyRecords.IsLive(row.Candidate) && row.RegisteredAt <= live.RegisteredAt)]).LastOrDefault(one => one.From == setting.From);
        var lines = PaperBooks.LinesOf(setting.Strategy, live, tests, registrations);

        return new RuleWithTests(
            setting.Index,
            version is null ? null : FormattableString.Invariant($"Version {version.Number}"),
            setting.From,
            [.. tests.Select((row, place) => new RunningTest(RuleRegister.Slug(row.Candidate), lines[place] ?? TestWords.SameAsItsRule, SinceOf(registrations, row)))]);
    }

    // The first session a test's settings ran.
    public static DateOnly SinceOf(IReadOnlyList<CandidateRow> registrations, CandidateRow row) =>
        PaperBooks.RevisionsOf([.. registrations.Where(one => one.Candidate == row.Candidate && one.RegisteredAt <= row.RegisteredAt)]).LastOrDefault()?.From ?? PaperBooks.StartOf(row);

    // A rule with what its account and each of its tests' made, off an index's accounts as every other page reads them.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    public static RuleWithTests WithAccounts(this RuleWithTests rule, string strategy, PaperWorked worked, AccountSettings settings)
    {
        var own = OwnOf(worked, strategy);

        return rule with
        {
            Account = own is null ? null : PaperStatement.OfAccount(own.Walk, settings.Size, worked.Close),
            Tests =
            [
                .. rule.Tests.Select(test => worked.Views.FirstOrDefault(view => view.Standing == PaperAccountView.Variant && view.Key == test.Key) is { } view
                    ? WithAccount(test with { Since = view.Since ?? test.Since }, view.Walk)
                    : test),
            ],
        };

        RunningTest WithAccount(RunningTest test, PaperWalk? walk) =>
            walk is { Values.Count: > 0 }
                ? test with { Account = PaperStatement.Of(walk, settings.Size, worked.Close), AgainstItsRule = Against(walk, own?.Walk, settings.Size), AfterItsRule = BeganAfter(walk, own?.Walk) }
                : test;
    }

    // Whether an account began after another that had bought something by then.
    public static bool BeganAfter(PaperWalk? test, PaperWalk? rule) =>
        test is { Values: [var (began, _), ..] } && rule is not null && rule.Trades.Any(taken => taken.Skipped is null && taken.Trade.Bought < began);

    static PaperAccountView? OwnOf(PaperWorked worked, string strategy) =>
        worked.Views.FirstOrDefault(view => view.Head && view.Family == strategy && view.NewFrom is null);

    // A strategy's own account day by day, and a test's; none where it has walked no session.
    public static PaperWalk? WalkOf(PaperWorked worked, string strategy) => OwnOf(worked, strategy)?.Walk;

    public static PaperWalk? WalkOf(PaperWorked worked, RunningTest test) =>
        worked.Views.FirstOrDefault(view => view.Standing == PaperAccountView.Variant && view.Key == test.Key)?.Walk is { Values.Count: > 0 } walk ? walk : null;

    // What one account made more than another over the days both ran, each counted from what it was worth as the later of the two began;
    // none where either has walked no session.
    public static decimal? Against(PaperWalk? test, PaperWalk? rule, decimal started)
    {
        if (test is not { Values.Count: > 0 } || rule is not { Values.Count: > 0 })
        {
            return null;
        }

        var from = test.Values[0].Session > rule.Values[0].Session ? test.Values[0].Session : rule.Values[0].Session;

        return MadeFrom(test, from, started) - MadeFrom(rule, from, started);
    }

    // What an account made from a session it had walked to, counted from what it was worth the session before, and from its start where
    // that session is its first.
    public static decimal MadeFrom(PaperWalk walk, DateOnly from, decimal started) =>
        walk.Values[0].Session < from
            ? walk.Values[^1].Value - walk.Values.Last(one => one.Session < from).Value
            : (walk.Held ?? walk.Values[^1].Value) - started;

    // The tests waiting for a place as of an instant: each entered beside a rule that still runs and not registered since, told beside
    // that rule as it would be registered, its own moves over the rule's settings.
    // see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees
    public static IReadOnlyList<WaitingTest> Waiting(IReadOnlyList<(string Candidate, string Rule, IReadOnlyDictionary<string, double> Moves, DateOnly From)> entered, IReadOnlyList<CandidateRow> register, DateTimeOffset at)
    {
        var waiting = new List<WaitingTest>();

        foreach (var strategy in RunningSettings.Of(register, at))
        {
            var (large, name) = (strategy.Index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(strategy.Index));
            var live = RuleRegister.LiveAndVariants(RuleRegister.Standing(strategy.Strategy, large, name, register, DateOnly.FromDateTime(at.UtcDateTime), at)).Live;

            foreach (var (candidate, _, moves, from) in entered.Where(one => one.Rule == live?.Candidate))
            {
                var moved = new Dictionary<string, double>(CandidateEvaluator.Read(live!.Parameters), StringComparer.Ordinal);

                foreach (var (key, value) in moves)
                {
                    moved[key] = value;
                }

                var row = live with { Parameters = CandidateEvaluator.Write(moved) };

                waiting.Add(new WaitingTest(strategy.Strategy, strategy.Index, PaperBooks.LinesOf(strategy.Strategy, live, [row], [live])[0] ?? TestWords.SameAsItsRule, from, candidate));
            }
        }

        return [.. waiting.OrderBy(one => SetupFamilies.OrderOf(one.Strategy)).ThenBy(one => one.Index switch { QualityRule.LargeIndex => 0, _ => 1 }).ThenBy(one => one.Index, StringComparer.Ordinal).ThenBy(one => one.From)];
    }

    // What could become a test, each idea that moves a rule's settings alone told beside the rule running now on its index, two named
    // alike told apart. One that also chooses by a reading, one of a group of stocks and one of the AI stock picker's keep the words
    // they came with.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    public static IReadOnlyList<WaitingIdea> Told(IReadOnlyList<WaitingIdea> ideas, IReadOnlyList<CandidateRow> register, DateTimeOffset at, IReadOnlyList<TestPastRow>? pasts = null)
    {
        var told = ideas.ToArray();

        foreach (var strategy in RunningSettings.Of(register, at))
        {
            var (large, name) = (strategy.Index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(strategy.Index));
            var live = RuleRegister.LiveAndVariants(RuleRegister.Standing(strategy.Strategy, large, name, register, DateOnly.FromDateTime(at.UtcDateTime), at)).Live;

            if (live is null)
            {
                continue;
            }

            var running = CandidateEvaluator.Read(live.Parameters);
            var moved = new List<(int At, CandidateRow Row)>();

            for (var place = 0; place < told.Length; place++)
            {
                if (told[place] is { Idea: { Conditions.Count: 0, OrderBy: null } line } idea && idea.Strategy == strategy.Strategy && idea.Index == strategy.Index
                    && Survivors.Parameters(line, running, new Dictionary<string, double[]>()) is var settings && settings.Values.All(double.IsFinite))
                {
                    moved.Add((place, live with { Candidate = idea.Key, Parameters = CandidateEvaluator.Write(settings) }));
                }
            }

            var lines = PaperBooks.LinesOf(strategy.Strategy, live, [.. moved.Select(one => one.Row)], [live]);

            for (var place = 0; place < moved.Count; place++)
            {
                told[moved[place].At] = told[moved[place].At] with { Line = lines[place] ?? TestWords.SameAsItsRule };
            }

            for (var place = 0; place < told.Length; place++)
            {
                if (pasts is not null && told[place] is var waits && waits.Strategy == strategy.Strategy && waits.Index == strategy.Index && waits.SettingsBeside(running) is { } beside)
                {
                    told[place] = waits with { Past = TestPasts.Of(pasts, NewTest.Of(strategy.Index, strategy.Strategy, live, beside)) };
                }
            }
        }

        return told;
    }
}
