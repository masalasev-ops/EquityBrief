using System.Text.RegularExpressions;
using EquityBrief.Core.Research;
using Xunit;

namespace EquityBrief.Tests.Checks;

// Every call in the shipped code that can put a test on paper, by the file it stands in and what it calls, each of them either a
// command typed by hand or the answer to a press the operator made. A call added anywhere else, a scheduled job's among them, fails
// here until it is stated and its reason with it.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public partial class FixtureExpectations
{
    static readonly (string File, string Why, string[] Calls)[] TestStarts =
    [
        ("RegisterVerb.cs", "the register command, typed by hand",
        [
            "RegisterAsync", "RegisterBackgroundAsync", "RegisterMovedAgainAsync", "RegisterOnThePlanAsync", "RegisterPlannedAsync", "RegisterTheFamilyAgainAsync", "RegisterTheFamilyAsync",
            "RegisterTheIndexVariantsAgainAsync", "RegisterTheSetupFamilyAgainAsync", "RegisterTogetherAsync", "ReplaceLiveAsync", "ReplaceTogetherAsync",
        ]),
        ("ShapeCommand.cs", "the shape command, typed by hand or answering a move approved on the page", ["CorrectTheFamilyAsync", "ReplaceAsync"]),
        ("LoopApply.cs", "a change approved on the page", ["RegisterTheChangeAsync"]),
        ("PromotionSwap.cs", "a press of the promote button or of its undo", ["ReplaceTogetherAsync"]),
        ("SurvivorDesk.cs", "an idea started by hand", ["RegisterAsync"]),
        ("Program.cs", "the commands that start an idea and the picker's versions, and a copy's own register",
            ["MakeHeldDroppedAsync", "MakePastCasesAsync", "RegisterAsTheCodeIsOnACopyAsync", "StartAsync", "StartLessonsAsync", "StartRuleAsync"]),
    ];

    // The commands that can start a test, which no script a scheduler calls may name.
    static readonly string[] StartingVerbs = ["register", "shape", "survivor-start", "picker-start", "picker-past-cases", "picker-held-dropped"];

    static readonly string[] ScheduledScripts = ["nightly", "offpeak", "localrun", "monthly", "verdict-sums", "site-sweep", "backup", "publish-site", "scheduled", "schedule", "ledger-build"];

    [GeneratedRegex(@"(?:\bregistrar|Registrar\((?:[^()]|\([^()]*\))*\)(?:\s*\{[^{}]*\})?)\s*\.(?<call>(?:Register|Replace|Correct)\w*Async)\(|\.(?<call>MakePastCasesAsync|MakeHeldDroppedAsync|StartLessonsAsync|StartRuleAsync)\(|SurvivorDesk\((?:[^()]|\([^()]*\))*\)\s*\.(?<call>StartAsync)\(", RegexOptions.CultureInvariant)]
    private static partial Regex CallThatStarts();

    [GeneratedRegex(@"INSERT INTO (?<table>candidate_register|waiting_variant|picker_version|picker_version_event)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex RowThatStarts();

    static string[] FoundIn(IEnumerable<(string File, string Text)> sources, Regex found, string group) =>
    [
        .. sources
            .SelectMany(source => found.Matches(source.Text).Select(call => $"{source.File} {call.Groups[group].Value}"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    static bool NamesAStart(string script) =>
        StartingVerbs.Any(verb => Regex.IsMatch(script, $@"(?<![\w-]){Regex.Escape(verb)}(?![\w-])", RegexOptions.CultureInvariant));

    [Fact]
    public void EveryPlaceThatCanStartATestIsOneOfThoseStatedAndNoScheduledJobIsAmongThem()
    {
        var shipped = Repository.SourceFiles()
            .Where(path => !path.Contains("EquityBrief.Tests", StringComparison.Ordinal))
            .Select(path => (File: Path.GetFileName(path), Text: File.ReadAllText(path)))
            .ToArray();

        string[] stated = [.. TestStarts.SelectMany(one => one.Calls.Select(call => $"{one.File} {call}")).Order(StringComparer.Ordinal)];

        Assert.Equal(stated, FoundIn(shipped, CallThatStarts(), "call"));

        // The rows that put a test on paper or let it wait are written by three files, each reached through a call above, and a picker's
        // version is moved by the picker alone.
        Assert.Equal(
            ["CandidateRegistrar.cs candidate_register", "CandidateRegistrar.cs waiting_variant", "JudgePicker.cs picker_version_event", "JudgeVersionDesk.cs picker_version"],
            FoundIn(shipped, RowThatStarts(), "table"));

        // A call planted where a weekly test reads its ideas, and one where the month's lessons are written, are each found.
        Assert.Equal(
            ["BookTestRun.cs StartAsync", "IdeaTestRun.cs RegisterAsync", "PickerLessonDesk.cs StartLessonsAsync"],
            FoundIn(
                [
                    ("BookTestRun.cs", "await new SurvivorDesk(clock, databaseFile).StartAsync(id, output);"),
                    ("IdeaTestRun.cs", "var outcome = await new CandidateRegistrar(SystemClock.ForUnitedStatesSessions(), databaseFile).RegisterAsync(name, rule);"),
                    ("PickerLessonDesk.cs", "await desk.StartLessonsAsync(month, true, output);"),
                    ("WaitingVariants.cs", "var rows = await new CandidateRegistrar(clock, databaseFile).RowsAsync(cancellation);"),
                ],
                CallThatStarts(),
                "call"));

        // The two that start a new test beside a rule ask for its result on past prices. The others move a live rule on the operator's
        // approval, or start one of the AI stock picker's versions, which can have none.
        foreach (var file in new[] { "RegisterVerb.cs", "SurvivorDesk.cs" })
        {
            var made = Regex.Matches(shipped.Single(source => source.File == file).Text, @"new CandidateRegistrar\([^()]*\)(?<asks> \{ AsksForThePast = true \})?");

            Assert.NotEmpty(made);
            Assert.All(made, one => Assert.True(one.Groups["asks"].Success, $"{file} starts a test without asking for its past result."));
        }

        // No script a scheduler calls names a command that starts one, nor does a step of the off-peak run.
        foreach (var script in ScheduledScripts)
        {
            Assert.False(NamesAStart(File.ReadAllText(Path.Combine(Repository.Root, "tools", script))), $"tools/{script} names a command that starts a test.");
        }

        Assert.DoesNotContain(OffPeakSteps.All, step => NamesAStart(string.Join(' ', step.Arguments)));
        Assert.True(NamesAStart("run_step survivor-start --id 4 --word"));
        Assert.False(NamesAStart("tools/register-tasks reads the scheduler"));
    }
}
