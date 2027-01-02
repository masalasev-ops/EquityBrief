using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What runs on paper now: the strategies and their tests as the register stands, the AI stock picker's accounts as its own pages read
// them, the shared accounts and what waits for the operator's yes.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed partial class ReadApi
{
    public async Task<EverythingRunningView> EverythingRunningAsync(string? asked, DateOnly? night, AccountSettings settings, Func<UniverseChoice, Task<JudgeView>> picker, bool yours)
    {
        var (register, now) = (await Paper.RegisteredCandidatesAsync(), clock.UtcNow);
        var entered = (await WaitingVariantsAsync()).Where(row => !row.Registered).Select(row => (row.Candidate, row.Live, row.Moves, row.WalkedFrom)).ToArray();
        var picks = new List<RuleWithTests>();

        foreach (var index in Universes.Offered)
        {
            if (PickerRule(await picker(index)) is { } rule)
            {
                picks.Add(rule);
            }
        }

        IReadOnlyList<RunningStrategy> strategies = [.. EverythingRunning.Of(register, now), .. picks.Count == 0 ? [] : new[] { new RunningStrategy(EverythingRunning.Picker, picks) }];
        var (waiting, ideas) = (EverythingRunning.Waiting(entered, register, now), EverythingRunning.Told(await WaitingIdeasAsync(), register, now, await Paper.TestPastsAsync()));
        var picked = EverythingRunningView.Pick(asked, strategies, waiting.Count + ideas.Count);
        var shared = new List<RunningShared>();

        foreach (var index in Universes.Offered.Where(index => SharedPaper.RunsOn(index.Code)))
        {
            shared.Add(new RunningShared(index.Code, picked == EverythingRunningView.TheShared && night is { } on ? (await SharedAsync(index, on, settings))?.Statement : null));
        }

        return new EverythingRunningView(
            night,
            picked,
            [.. await Task.WhenAll(strategies.Select(one => one.Strategy == picked && picked != EverythingRunning.Picker && night is { } on ? WithAccountsAsync(one, on, settings, yours) : Task.FromResult(one)))],
            shared,
            waiting) { Ideas = ideas };
    }

    async Task<RunningStrategy> WithAccountsAsync(RunningStrategy strategy, DateOnly night, AccountSettings settings, bool yours)
    {
        var rules = new List<RuleWithTests>();

        foreach (var rule in strategy.Rules)
        {
            rules.Add(Universes.ByCode(rule.Index) is { } index
                ? rule.WithAccounts(strategy.Strategy, await PaperWorkedAsync(index.Code, index.Name, index == Universes.Large, night, settings, yours), settings)
                : rule);
        }

        return strategy with { Rules = rules };
    }

    // The AI stock picker on an index as a rule with its tests: Statistics only and then each version kept on paper, the newest first; none
    // where it has not run there. Its stopped account of the first five picks is none of them.
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    static RuleWithTests? PickerRule(JudgeView view)
    {
        if (view.Record is null && view.RunningVersion is null)
        {
            return null;
        }

        var (own, started) = (view.Record?.Walk, view.Record?.Statement?.Started ?? 0m);

        RunningTest Test(string key, TestLine line, JudgeVersionView? account) => new(key, line, account?.First)
        {
            Account = account?.Statement,
            AgainstItsRule = EverythingRunning.Against(account?.Walk, own, account?.Statement?.Started ?? started),
            AfterItsRule = EverythingRunning.BeganAfter(account?.Walk, own),
        };

        var tests = new List<RunningTest>();

        if (view.Partner is { } partner)
        {
            tests.Add(Test(SinglePageApp.PartnerKey, PickerTests.Statistics, partner));
        }

        tests.AddRange(view.OnPaper.OrderByDescending(version => version.Made).Select(version => Test(SinglePageApp.PaperKey(version.Made), version.Line, version.Account)));

        return new RuleWithTests(view.Index, view.RunningVersion?.Name ?? (view.Record is { } record ? SinglePageApp.NumberedVersion(record.Number) : null), view.RunningVersion?.Since, tests)
        {
            Account = view.Record?.Statement,
            Fund = SinglePageApp.FundSince(view, view.Record?.Values ?? []) is { } moved ? started * moved : null,
        };
    }
}
