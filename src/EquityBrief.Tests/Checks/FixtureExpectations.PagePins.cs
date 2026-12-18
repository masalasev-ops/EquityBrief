using EquityBrief.Core.Candidates;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the pages' own code is no part of any rule. No rule's version pins a file that draws a page, and none of the
// files outside the read surface that a change to the pages writes is one a rule pins, so drawing a page otherwise moves no rule's
// version and no account's.
public partial class FixtureExpectations
{
    // Where the pages are drawn and read: any file beneath either may change without a rule's version moving.
    static readonly string[] PageFolders = ["src/EquityBrief.Web/", "src/EquityBrief.Api/"];

    // The files outside those two that the pages' work writes: what they read off the machine and the checks, and the copy's own check.
    static readonly string[] PageSources =
    [
        "src/EquityBrief.Core/Configuration/ScheduledTasks.cs",
        "src/EquityBrief.Core/Paper/PicksProofResult.cs",
        "src/EquityBrief.Core/Paper/SiteSweepResult.cs",
        "src/EquityBrief.Core/Providers/PhoneMessageFeed.cs",
        "src/EquityBrief.Worker/Cloudflare/SiteChecks.cs",
    ];

    [Fact]
    public void NoFileThatDrawsAPageIsOneARulesVersionPins()
    {
        string[] pinned =
        [
            .. CandidateEvaluators.All.SelectMany(evaluator => evaluator.OwnSources)
                .Concat(CandidateEvaluator.EvaluationSources)
                .Concat(Core.Loop.RuleHooks.Sources)
                .Distinct(StringComparer.Ordinal),
        ];

        Assert.True(pinned.Length >= 30, $"Read {pinned.Length} pinned source(s), expected at least 30.");
        Assert.All(pinned.Concat(PageSources), path => Assert.True(File.Exists(Path.Combine(Repository.Root, path)), path));
        Assert.All(PageFolders, folder => Assert.True(Directory.Exists(Path.Combine(Repository.Root, folder)), folder));
        Assert.Equal([], pinned.Where(path => PageFolders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal))));
        Assert.Equal([], PageSources.Intersect(pinned, StringComparer.Ordinal));

        // The reader finds a source a rule pins where one is named among them.
        Assert.Equal(["src/EquityBrief.Core/Families/SetupFamilies.cs"], PageSources.Append("src/EquityBrief.Core/Families/SetupFamilies.cs").Intersect(pinned, StringComparer.Ordinal));
    }
}
