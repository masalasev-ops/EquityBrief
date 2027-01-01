using EquityBrief.Core.Candidates;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A strategy running on an index as the register holds it: the settings its newest live registration states, and the key of each test's
// account.
public sealed record HeldRule(string Strategy, string Index, IReadOnlyDictionary<string, double> Settings, IReadOnlyList<string> Tests);

// The AI stock picker on an index as the store holds it: what the version it runs was made from, none for the first, and the key of each
// account it is compared with.
public sealed record HeldPicker(string Index, string? RunsFrom, IReadOnlyList<string> Tests);

// What the store holds of what runs on paper, counted row by row and never through the code the page of it counts with, which the sweep
// holds that page to.
// see: Everything running lists each test as what its rule does and what the test does instead
public sealed record RunningHeld(IReadOnlyList<HeldRule> Rules, IReadOnlyList<HeldPicker> Pickers, IReadOnlyList<(string Strategy, string Index)> Waiting, IReadOnlyList<string> Shared)
{
    public int Accounts => Rules.Count + Pickers.Count;

    public int Tests => Rules.Sum(rule => rule.Tests.Count) + Pickers.Sum(picker => picker.Tests.Count);

    // What the picker's running version was made from, in the words its row states it by.
    public const string FromARule = PickerVersions.FromRule;

    public static RunningHeld Of(IReadOnlyList<CandidateRow> register, DateTimeOffset at, PickerVersionsRead versions, IReadOnlyCollection<string> picked, IReadOnlyCollection<string> partnered, IReadOnlyList<WaitingVariantRow> waiting)
    {
        // Each name stands by the last row naming it.
        var standing = new Dictionary<string, CandidateRow>(StringComparer.Ordinal);

        foreach (var row in register.Where(row => row.RegisteredAt <= at).OrderBy(row => row.RegisteredAt).ThenBy(row => row.Id))
        {
            if (row.Event == CandidateFamily.Registered)
            {
                standing[row.Candidate] = row;
            }
            else if (row.Retires is { } retired)
            {
                standing.Remove(retired);
            }
        }

        CandidateRow[] stands = [.. standing.Values.Where(row => !FamilyRecords.IsBackground(row.Candidate))];
        var rules = new List<HeldRule>();
        var waits = new List<(string Strategy, string Index)>();

        foreach (var index in Universes.Offered)
        {
            foreach (var strategy in LoopDecisions.LoopFamilies)
            {
                var own = RuleRegister.Registrations(strategy, index == Universes.Large, index.Name, stands);

                if (own.Where(row => FamilyRecords.IsLive(row.Candidate)).OrderBy(row => row.RegisteredAt).ThenBy(row => row.Id).LastOrDefault() is not { } live)
                {
                    continue;
                }

                rules.Add(new HeldRule(strategy, index.Code, CandidateEvaluator.Read(live.Parameters), [.. own.Where(row => row.Candidate != live.Candidate).Select(row => RuleRegister.Slug(row.Candidate))]));
                waits.AddRange(waiting.Where(row => !row.Registered && row.Live == live.Candidate).Select(_ => (strategy, index.Code)));
            }
        }

        return new RunningHeld(
            rules,
            [.. Universes.Offered.Where(index => picked.Contains(index.Code)).Select(index => PickerOn(index.Code, versions, partnered.Contains(index.Code)))],
            waits,
            [.. Universes.Offered.Select(index => index.Code).Where(SharedPaper.RunsOn)]);
    }

    static HeldPicker PickerOn(string index, PickerVersionsRead versions, bool partnered)
    {
        string? running = null;
        List<string> tests = partnered ? [SinglePageApp.PartnerKey] : [];

        foreach (var version in versions.Versions.Where(one => one.Index == index))
        {
            var stands = versions.Standings.LastOrDefault(one => one.Index == index && one.Made == version.Made && one.From <= versions.Today)?.Standing;

            if (stands == "running")
            {
                running = version.RuleLine is not null ? FromARule : version.MadeFrom;
            }
            else if (stands is "paper" or "replaced")
            {
                tests.Add(SinglePageApp.PaperKey(version.Made));
            }
        }

        return new HeldPicker(index, running, tests);
    }
}

public sealed partial class ReadApi
{
    // What the store holds of what runs on paper now, for the sweep.
    public async Task<RunningHeld> RunningHeldAsync(DateOnly night)
    {
        var (picked, partnered) = (new List<string>(), new List<string>());

        foreach (var index in Universes.Offered)
        {
            if ((await Paper.PickerPicksAsync(index.Code, DateOnly.MinValue, night, null, partner: false)).Count > 0)
            {
                picked.Add(index.Code);
            }

            if ((await Paper.PickerPicksAsync(index.Code, DateOnly.MinValue, night, null, partner: true)).Count > 0)
            {
                partnered.Add(index.Code);
            }
        }

        return RunningHeld.Of(await Paper.RegisteredCandidatesAsync(), clock.UtcNow, await PickerVersionsAsync(), picked, partnered, await WaitingVariantsAsync());
    }
}
