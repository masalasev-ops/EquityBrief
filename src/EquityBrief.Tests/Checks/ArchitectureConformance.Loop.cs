using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Rules;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Candidates;

namespace EquityBrief.Tests.Checks;

// How a mapped test names the code its clause is enforced by: a shipped member,
// named in the test's code, or a stored or drawn name, named in one of its literals.
internal enum Named
{
    Member,
    Stored,
}

// One clause of a guardrail, the subject it is mapped for where its cell lists
// several, and what holds it: a test naming its mechanism, or the carried
// obligation that owes it.
internal sealed record GuardrailPair(
    string Guardrail,
    string Subject,
    string Clause,
    string Test,
    string Mechanism,
    Named Kind,
    string Owed);

// What a mapping is read against, so the constructed proof can hand the reader a
// world of its own.
internal sealed record MappingWorld(
    IReadOnlyDictionary<string, string> Cells,
    IReadOnlyDictionary<string, bool> Tests,
    IReadOnlyList<string> Sources,
    Func<string, bool> MemberShipped,
    Func<string, bool> StoredShipped,
    IReadOnlyDictionary<string, bool> Obligations);

// A test method's body as what runs and what it says: its code with every
// comment and literal blanked, and the text of its literals.
internal sealed record TestBody(string Code, string Literals);

// architecture-conformance: section 13.2 and 13.3, the loop's own two tables.
public partial class ArchitectureConformance
{
    static GuardrailPair Held(string guardrail, string clause, string test, string mechanism, Named kind = Named.Member, string subject = "") =>
        new(guardrail, subject, clause, test, mechanism, kind, string.Empty);

    static GuardrailPair Owed(string guardrail, string clause, string obligation, string subject = "") =>
        new(guardrail, subject, clause, string.Empty, string.Empty, Named.Member, obligation);

    const string PromotionOwed = "A candidate's shadow record computed, and a promotion written against it";

    // Whether each test's assertions hold its clause is a reading, recorded clause by
    // clause in the entry that last changed this table.
    static readonly GuardrailPair[] HeldBy =
    [
        Held("Registered in advance", "every candidate condition is written to the append-only register",
            "AnUpdateAndADeleteAreBothRefusedByTheTableItself", "append only", Named.Stored),
        Held("Registered in advance", "with its rule, its test and the date",
            "ARegistrationIsStoredWithTheRuleTheTestAndTheInstantItWasGiven", "RegisterRow.RegisteredAt"),
        Held("Registered in advance", "before it is scored",
            "ACandidateRegisteredAfterTheNightStartedIsNotEvaluatedByIt", "ShadowColumn.StandingAt"),
        Held("Registered in advance", "The family has a stated maximum size",
            "AnEvaluatorNobodyCarriesAndAFamilyAtItsMaximumAreBothRefusedAtTheWrite", "CandidateFamily.Maximum"),
        Held("Corrected for the family", "the significance threshold is divided by the number of registered candidates",
            "TheDivisorCountsTheRowsRegisteredBeforeTheWindowOpenedAndNoOthers", "CandidateFamily.Divisor"),
        Held("Corrected for the family", "the divisor is recorded with the verdict",
            "TheShareAndTheBarAreDrawnWithTheVerdictAndItsDivisorFromEightFive", "data-divisor", Named.Stored),
        Held("Minimum resolved setups", "no verdict of any kind below the stated minimum",
            "ARecordEarnsAVerdictExactlyWhereTheTestRanAndAWithheldOneIsNeverDrawnAsFailing", "ReasonRecord.HasEarnedAVerdict"),
        Held("Minimum resolved setups", "a higher minimum before a live condition may be retired",
            "ALiveReasonIsNeitherRegisteredNorRetiredThroughTheRegister", "CandidateRegistrar.LiveReasonRefusal"),
        Held("Unresolved is never a win", "a setup that has neither hit its target nor its stop within the time cap",
            "ASetupIsScoredFromItsEntryAndATargetReachedBeforeItIsNeverAWin", "ForwardReturnSeries.OverSetup"),
        Held("Unresolved is never a win", "is reported in its own column",
            "TheReasonTrackDrawsThreeStatesOutOfOneDenominatorAndOutlinesTheUnresolved", "MarkRenderer.ReasonTrack"),
        Held("Unresolved is never a win", "excluded from the rate",
            "AnUnresolvedSetupIsCountedInItsOwnColumnAndInNoFloorNoShareAndNoTail", "ForwardReturnSeries.IsScored"),
        Held("Shadow before live", "no condition appears on the list",
            "ACandidateThatFiresOnEveryMemberReachesNoRowsReasons", "ShortlistSeries.Reasons"),
        Held("Shadow before live", "until its record has crossed the boundary of a look",
            "AFirstLookAtEightBlocksCannotCrossAtTheLevelTheFamilyIsTestedAt", "Looks.CrossedAt"),
        Held("Shadow before live", "no candidate's pick of a name is shown anywhere but the Run page's comparison of tonight's picks",
            "ACandidatesPickOfANameIsDrawnInTheRunPagesComparisonAlone", "ReadApi.ShadowPicksAsync"),
        Held("Shadow before live", "A candidate's own record is drawn on the run page, beside the candidate and never beside a name",
            "TheRecordRegionStatesEachLooksPowerAndTheNumbersTheCandidateWasRegisteredWith", "MarkRenderer.CandidateRecords"),
        Held("Shadow before live", "with the nightly figure labelled as monitoring and the verdict field changed only by a look",
            "ALookReadsOnlyTheSetupsWhoseWholeWindowHasClosedAndANightlyReadingNeverMovesTheVerdictField", "CandidateRecord.For"),
        Held("Frozen windows", "is not changed during a window it is being measured over",
            "ALiveRuleThatMovedInsideAnOpenWindowIsFoundAndOneThatHasNotIsNot", "RuleVersions.Drifted", subject: "a rule"),
        Held("Frozen windows", "is not changed during a window it is being measured over",
            "AReasonsRecordCountsOnlyTheRowsWrittenUnderTheThresholdTheCodeCarries", "ShortlistSeries.MeasuredUnderAnotherThreshold", subject: "threshold"),
        Held("Frozen windows", "A change starts a new window and the old one is kept",
            "AVersionChangeOpensANewWindowAndKeepsThePreviousOne", "RuleVersionScorer.ReplaceAsync", subject: "a rule"),
        Held("Frozen windows", "A change starts a new window and the old one is kept",
            "EveryThresholdAReasonCarriesIsWrittenOnItsRowsUnderItsOwnName", "ShortlistSeries.Thresholds", subject: "threshold"),
        Held("Adding restarts the clock", "registering a new candidate after the family is set inflates the family",
            "TheShadowRegionStatesHowManyAreRegisteredAndTheDivisorThatNumberSets", "RunScreen.Shadow"),
        Held("Adding restarts the clock", "the correction changes and the affected verdicts are recomputed",
            "AFamilyThatGrowsCorrectsEveryVerdictReadFromItAgain", "ReasonVerdict.For"),
        Held("Every change is recorded", "is written with the evidence that produced it",
            "ARetirementStatesTheEvidenceItWasGivenAndOneGivenNoneIsRefused", "RegisterRow.Evidence", subject: "a retirement"),
        Held("Every change is recorded", "the version it replaced",
            "ARetirementIsANewRowNamingWhatItRetiresAndTheOriginalStands", "RegisterRow.EvaluatorVersion", subject: "a retirement"),
        Held("Every change is recorded", "is written with the evidence that produced it",
            "AVersionIsReplacedInOneWriteThatClosesItWithItsEvidenceAndOpensTheVersionReplacingIt", "RuleVersionRow.Evidence", subject: "a rule version change"),
        Held("Every change is recorded", "the version it replaced",
            "TheVersionVerbOpensAWindowBesideItsLiveOneListsThemAndClosesOneNamingWhatReplacedIt", "RuleVersionRow.ReplacedBy", subject: "a rule version change"),
        Held("Every change is recorded", "is written with the evidence that produced it",
            "APromotedCandidateLeavesTheFamilyByARetirementWhoseEvidenceSaysSo",
            "CandidateFamily.PromotedBy", subject: "a promotion"),
        Held("Every change is recorded", "the version it replaced",
            "ARetirementNamesTheRegistrationItRetiresAndOnlyAPromotedOnesLevelPasses",
            "CandidateRow.Retires", subject: "a promotion"),
    ];

    // The words a cell may join its clauses with, which no clause need hold.
    static readonly string[] Joiners = ["and", "or", "so"];

    [Fact]
    public void EveryGuardrailIsMappedClauseByClauseToATestThatNamesItsMechanismOrTheObligationThatOwesIt()
    {
        var table = ArchitectureTables.In(File.ReadAllText(Repository.Architecture))
            .Single(one => one.Heading == "13.3 The guardrails");

        var cells = table.Body
            .Where(row => row.Count > 1 && row[0].Length > 0)
            .ToDictionary(row => row[0], row => row[1], StringComparer.Ordinal);

        Assert.True(cells.Count >= 8, $"Read {cells.Count} guardrail(s) from 13.3, expected at least 8.");

        var tests = Assembly.GetExecutingAssembly().GetTypes()
            .SelectMany(type => type.GetMethods())
            .Select(method => (method.Name, Fact: method.GetCustomAttribute<FactAttribute>(inherit: true)))
            .Where(method => method.Fact is not null)
            .GroupBy(method => method.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Any(method => method.Fact!.Skip is not null), StringComparer.Ordinal);

        var separator = Path.DirectorySeparatorChar;

        var sources = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "EquityBrief.Tests"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{separator}bin{separator}", StringComparison.Ordinal)
                && !path.Contains($"{separator}obj{separator}", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToArray();

        var shippedTypes = new[]
            {
                typeof(Core.Returns.ReasonVerdict).Assembly,
                typeof(Data.Migrations.SchemaMigrations).Assembly,
                typeof(CandidateRegistrar).Assembly,
                typeof(Api.Reading.RunScreen).Assembly,
                typeof(Web.Marks.MarkRenderer).Assembly,
            }
            .SelectMany(assembly => assembly.GetTypes())
            .ToArray();

        var shippedText = Repository.SourceFiles()
            .Where(path => !path.Contains($"{separator}EquityBrief.Tests{separator}", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToArray();

        var obligations = ObligationReconciles.In(Corpus.Read("docs/BUILD_PLAN.md"))
            .ToDictionary(row => row.Name, row => !row.Discharged, StringComparer.Ordinal);

        var world = new MappingWorld(
            cells,
            tests,
            sources,
            mechanism => mechanism.Split('.') is [var type, var member]
                && shippedTypes.Any(candidate => candidate.Name == type
                    && candidate.GetMember(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance).Length > 0),
            name => shippedText.Any(text => text.Contains(name, StringComparison.Ordinal)),
            obligations);

        Assert.Empty(MappingFaults(HeldBy, world));

        // The reader, over a constructed table, suite, source and plan, so none of the
        // faults it reports can be absent by being unreadable.
        var constructed = new MappingWorld(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["A rule"] = "a thing is refused at the write, and shown nowhere (" + "see" + ": A decision)",
                ["Another rule"] = "a thing nobody holds",
                ["A listed rule"] = "a draft or a copy is kept and dated",
                ["A wider rule"] = "a thing is refused and it is priced",
            },
            new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                ["TheWriteRefusesIt"] = false,
                ["ANameThatSoundsRight"] = false,
                ["ANameThatSoundsRightOnThePage"] = false,
                ["AStoredNameInAComment"] = false,
                ["ASkippedTest"] = true,
                ["TheDraftIsKept"] = false,
                ["TheDraftIsDated"] = false,
                ["TheCopyIsKept"] = false,
            },
            [
                "public class Held\n{\n" +
                "    [Fact]\n    public void ANameThatSoundsRightOnThePage()\n    {\n        Assert.NotNull(Registrar.Refusal(rows));\n    }\n\n" +
                "    public void ANameThatSoundsRight(int times)\n    {\n        Assert.NotNull(Registrar.Refusal(rows));\n    }\n\n" +
                "    [Fact]\n    public void TheWriteRefusesIt()\n    {\n        // Registrar.Refusal is named in a comment too.\n        Assert.NotNull(Registrar.Refusal(rows));\n    }\n\n" +
                "    [Fact]\n    public void ANameThatSoundsRight()\n    {\n        var said = \"Registrar.Refusal { would be the thing\"; /* Registrar.Refusal */ Assert.True(true); // Registrar.Refusal\n        var RegistrarRefusalCount = '{';\n    }\n\n" +
                "    [Fact]\n    public void AStoredNameInAComment()\n    {\n        // refused_at\n        Assert.Equal(1, Refused.At);\n    }\n\n" +
                "    [Fact]\n    public void ASkippedTest()\n    {\n        Assert.NotNull(Registrar.Refusal(rows));\n    }\n\n" +
                "    [Fact]\n    public void TheDraftIsKept()\n    {\n        Assert.NotNull(Drafts.Keep(rows));\n    }\n\n" +
                "    [Fact]\n    public void TheDraftIsDated()\n    {\n        Assert.NotNull(Drafts.Keep(rows));\n    }\n\n" +
                "    [Fact]\n    public void TheCopyIsKept()\n    {\n        Assert.NotNull(Drafts.Keep(rows));\n    }\n}\n",
            ],
            mechanism => mechanism is "Registrar.Refusal" or "Drafts.Keep",
            name => name is "refused_at",
            new Dictionary<string, bool>(StringComparer.Ordinal) { ["An owed row"] = true, ["A discharged row"] = false });

        Assert.Equal(
            [
                "A rule's clause 'shown nowhere' names ANameThatSoundsRight, whose code does not name Registrar.Refusal",
                "A rule's clause 'a clause the cell does not carry' is not in its cell",
                "A rule's clause 'refused at the write' names ATestTheSuiteDoesNotCarry, which the suite does not carry",
                "A rule's clause 'refused at the write' names ASkippedTest, which the suite skips",
                "A rule's clause 'refused at the write' names TheWriteRefusesIt, whose mechanism Registrar.Missing the shipped code does not carry",
                "A rule's clause 'refused at the write' names AStoredNameInAComment, whose literals do not name refused_at",
                "Another rule's clause 'a thing nobody holds' is owed by 'A discharged row', which is discharged",
                "Another rule's clause 'a thing nobody holds' is owed by 'A row nobody wrote', which the carried obligations table does not hold",
                "A listed rule's clause 'is kept' is mapped for a draft and not for a copy",
                "A wider rule carries 'it is priced', which no mapped clause or subject covers",
                "TheWriteRefusesIt holds more than one clause",
            ],
            MappingFaults(
                [
                    Held("A rule", "refused at the write", "TheWriteRefusesIt", "Registrar.Refusal"),
                    Held("A rule", "shown nowhere", "ANameThatSoundsRight", "Registrar.Refusal"),
                    Held("A rule", "a clause the cell does not carry", "TheWriteRefusesIt", "Registrar.Refusal"),
                    Held("A rule", "refused at the write", "ATestTheSuiteDoesNotCarry", "Registrar.Refusal"),
                    Held("A rule", "refused at the write", "ASkippedTest", "Registrar.Refusal"),
                    Held("A rule", "refused at the write", "TheWriteRefusesIt", "Registrar.Missing"),
                    Held("A rule", "refused at the write", "AStoredNameInAComment", "refused_at", Named.Stored),
                    Held("A rule", "a thing is", "TheWriteRefusesIt", "Registrar.Refusal"),
                    Owed("Another rule", "a thing nobody holds", "A discharged row"),
                    Owed("Another rule", "a thing nobody holds", "A row nobody wrote"),
                    Held("A listed rule", "is kept", "TheDraftIsKept", "Drafts.Keep", subject: "a draft"),
                    Held("A listed rule", "and dated", "TheDraftIsDated", "Drafts.Keep", subject: "a draft"),
                    Held("A listed rule", "and dated", "TheCopyIsKept", "Drafts.Keep", subject: "a copy"),
                    Held("A wider rule", "a thing is refused", "TheWriteRefusesIt", "Registrar.Refusal"),
                ],
                constructed));

        // Each half on its own, so the list above is not the only thing that says the
        // reader stays quiet over a mapping it should accept.
        Assert.Empty(MappingFaults(
            [
                Held("A listed rule", "is kept", "TheDraftIsKept", "Drafts.Keep", subject: "a draft"),
                Held("A listed rule", "is kept", "TheCopyIsKept", "Drafts.Keep", subject: "a copy"),
                Held("A listed rule", "and dated", "TheDraftIsDated", "Drafts.Keep", subject: "a draft"),
                Owed("A listed rule", "and dated", "An owed row", subject: "a copy"),
            ],
            constructed with { Cells = new Dictionary<string, string>(StringComparer.Ordinal) { ["A listed rule"] = constructed.Cells["A listed rule"] } }));
    }

    internal static IReadOnlyList<string> MappingFaults(IReadOnlyList<GuardrailPair> mapping, MappingWorld world)
    {
        var faults = new List<string>();

        foreach (var pair in mapping)
        {
            if (!world.Cells.TryGetValue(pair.Guardrail, out var cell))
            {
                faults.Add($"{pair.Guardrail} is mapped and the table carries no such guardrail");
                continue;
            }

            if (!Uncited(cell).Contains(pair.Clause, StringComparison.Ordinal))
            {
                faults.Add($"{pair.Guardrail}'s clause '{pair.Clause}' is not in its cell");
                continue;
            }

            if (pair.Subject.Length > 0 && !Uncited(cell).Contains(pair.Subject, StringComparison.Ordinal))
            {
                faults.Add($"{pair.Guardrail}'s subject '{pair.Subject}' is not in its cell");
                continue;
            }

            var where = $"{pair.Guardrail}'s clause '{pair.Clause}'";

            if (pair.Owed.Length > 0)
            {
                if (!world.Obligations.TryGetValue(pair.Owed, out var open))
                {
                    faults.Add($"{where} is owed by '{pair.Owed}', which the carried obligations table does not hold");
                }
                else if (!open)
                {
                    faults.Add($"{where} is owed by '{pair.Owed}', which is discharged");
                }

                continue;
            }

            if (!world.Tests.TryGetValue(pair.Test, out var skipped))
            {
                faults.Add($"{where} names {pair.Test}, which the suite does not carry");
                continue;
            }

            if (skipped)
            {
                faults.Add($"{where} names {pair.Test}, which the suite skips");
                continue;
            }

            if (pair.Kind == Named.Member ? !world.MemberShipped(pair.Mechanism) : !world.StoredShipped(pair.Mechanism))
            {
                faults.Add($"{where} names {pair.Test}, whose mechanism {pair.Mechanism} the shipped code does not carry");
                continue;
            }

            var body = BodyOf(pair.Test, world.Sources);

            if (pair.Kind == Named.Member
                && (body is null || !NamesWhole(body.Code, pair.Mechanism[(pair.Mechanism.LastIndexOf('.') + 1)..], "_")))
            {
                faults.Add($"{where} names {pair.Test}, whose code does not name {pair.Mechanism}");
            }

            if (pair.Kind == Named.Stored && (body is null || !NamesWhole(body.Literals, pair.Mechanism, "_-")))
            {
                faults.Add($"{where} names {pair.Test}, whose literals do not name {pair.Mechanism}");
            }
        }

        foreach (var (guardrail, cell) in world.Cells)
        {
            var pairs = mapping.Where(pair => pair.Guardrail == guardrail).ToArray();

            if (pairs.Length == 0)
            {
                faults.Add($"{guardrail} has no clause mapped");
                continue;
            }

            // A clause mapped by subject is mapped for every subject its guardrail lists.
            var subjects = pairs.Where(pair => pair.Subject.Length > 0).Select(pair => pair.Subject).Distinct(StringComparer.Ordinal).ToArray();

            foreach (var clause in pairs.Where(pair => pair.Subject.Length > 0).Select(pair => pair.Clause).Distinct(StringComparer.Ordinal))
            {
                var missing = subjects
                    .Where(subject => !pairs.Any(pair => pair.Clause == clause && pair.Subject == subject))
                    .ToArray();

                if (missing.Length > 0)
                {
                    var mapped = subjects.Except(missing, StringComparer.Ordinal);
                    faults.Add($"{guardrail}'s clause '{clause}' is mapped for {string.Join(", ", mapped)} and not for {string.Join(", ", missing)}");
                }
            }

            var text = Uncited(cell);
            var covered = new bool[text.Length];

            foreach (var span in pairs.SelectMany(pair => new[] { pair.Clause, pair.Subject }).Where(span => span.Length > 0))
            {
                var at = text.IndexOf(span, StringComparison.Ordinal);

                for (var index = at; at >= 0 && index < at + span.Length; index++)
                {
                    covered[index] = true;
                }
            }

            var uncovered = Regex.Matches(
                    new string([.. text.Select((character, index) => covered[index] ? ' ' : character)]),
                    @"[A-Za-z][A-Za-z'-]*")
                .Select(word => word.Value)
                .Where(word => !Joiners.Contains(word, StringComparer.Ordinal))
                .ToArray();

            if (uncovered.Length > 0)
            {
                faults.Add($"{guardrail} carries '{string.Join(" ", uncovered)}', which no mapped clause or subject covers");
            }
        }

        faults.AddRange(mapping
            .Where(pair => pair.Test.Length > 0)
            .GroupBy(pair => pair.Test, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} holds more than one clause"));

        return faults;
    }

    static string Uncited(string cell) =>
        Regex.Replace(cell, @"\s*\((?:see|owes): [^)]*\)", string.Empty);

    static bool NamesWhole(string text, string name, string joined) =>
        Regex.IsMatch(
            text,
            $"(?<![A-Za-z0-9{Regex.Escape(joined)}]){Regex.Escape(name)}(?![A-Za-z0-9{Regex.Escape(joined)}])");

    // The parameterless test method of exactly this name, lexed, or null where no
    // source declares one.
    internal static TestBody? BodyOf(string test, IReadOnlyList<string> sources)
    {
        foreach (var source in sources)
        {
            var declared = Regex.Match(source, @"public (?:async Task|void) " + Regex.Escape(test) + @"\(\)\s*\{");

            if (!declared.Success)
            {
                continue;
            }

            var lexer = new BodyLexer(source, declared.Index + declared.Length);

            return lexer.Body()
                ? new TestBody(lexer.Code.ToString(), lexer.Literals.ToString())
                : throw new InvalidOperationException($"{test}'s body does not close, so it was not read.");
        }

        return null;
    }

    sealed class BodyLexer(string source, int at)
    {
        int index = at;

        internal StringBuilder Code { get; } = new();

        internal StringBuilder Literals { get; } = new();

        char Peek(int ahead = 0) => index + ahead < source.Length ? source[index + ahead] : '\0';

        internal bool Body()
        {
            var depth = 1;

            while (index < source.Length)
            {
                var here = Peek();

                if (here == '}' && --depth == 0)
                {
                    index++;
                    return true;
                }

                if (here == '{')
                {
                    depth++;
                }

                if (!Token())
                {
                    Code.Append(here);
                    index++;
                }
            }

            return false;
        }

        bool Token()
        {
            var here = Peek();
            var next = Peek(1);

            if (here == '/' && next == '/')
            {
                while (index < source.Length && Peek() != '\n')
                {
                    index++;
                }

                Code.Append(' ');
                return true;
            }

            if (here == '/' && next == '*')
            {
                var close = source.IndexOf("*/", index + 2, StringComparison.Ordinal);
                index = close < 0 ? source.Length : close + 2;
                Code.Append(' ');
                return true;
            }

            if (here == '\'')
            {
                var end = index + (next == '\\' ? 3 : 2);

                while (end < source.Length && source[end] != '\'')
                {
                    end++;
                }

                Literals.Append(source, index + 1, end - index - 1).Append('\n');
                index = end + 1;
                Code.Append(' ');
                return true;
            }

            var prefix = Regex.Match(source[index..Math.Min(index + 12, source.Length)], "^(\\$*)(@?)(\\$*)(\"+)");

            if (!prefix.Success || (here != '$' && here != '@' && here != '"'))
            {
                return false;
            }

            var interpolated = prefix.Groups[1].Length + prefix.Groups[3].Length > 0;
            var verbatim = prefix.Groups[2].Length > 0;
            var quotes = prefix.Groups[4].Length;

            if (quotes >= 3 && !verbatim)
            {
                index += prefix.Length;
                var close = source.IndexOf(new string('"', quotes), index, StringComparison.Ordinal);

                if (close < 0)
                {
                    return false;
                }

                Literals.Append(source, index, close - index).Append('\n');
                index = close + quotes;
                Code.Append(' ');
                return true;
            }

            if (quotes == 2 && !verbatim && !interpolated)
            {
                index += prefix.Length;
                Code.Append(' ');
                return true;
            }

            index += prefix.Length - quotes + 1;
            Quoted(interpolated, verbatim);
            Code.Append(' ');
            return true;
        }

        void Quoted(bool interpolated, bool verbatim)
        {
            while (index < source.Length)
            {
                var here = Peek();

                if (verbatim && here == '"' && Peek(1) == '"')
                {
                    Literals.Append('"');
                    index += 2;
                    continue;
                }

                if (here == '"')
                {
                    index++;
                    break;
                }

                if (!verbatim && here == '\\')
                {
                    Literals.Append(source, index, Math.Min(2, source.Length - index));
                    index += 2;
                    continue;
                }

                if (interpolated && (here is '{' or '}') && Peek(1) == here)
                {
                    Literals.Append(here);
                    index += 2;
                    continue;
                }

                if (interpolated && here == '{')
                {
                    index++;
                    var depth = 1;

                    while (index < source.Length)
                    {
                        var inside = Peek();

                        if (inside == '}' && --depth == 0)
                        {
                            index++;
                            break;
                        }

                        if (inside == '{')
                        {
                            depth++;
                        }

                        if (!Token())
                        {
                            Code.Append(inside);
                            index++;
                        }
                    }

                    Code.Append(' ');
                    Literals.Append(' ');
                    continue;
                }

                Literals.Append(here);
                index++;
            }

            Literals.Append('\n');
        }
    }

    // What each of 13.2's rows resolves to: the checkpoints its Phase cell names, or the
    // operating obligation it cites where it names none.
    static readonly (string Row, string[] Checkpoints, string Obligation)[] WhatCanImprove =
    [
        ("Condition thresholds", [], "The swing filter's shape calibrated from its ordinary nights"),
        ("Which conditions exist", ["8.3", "8.4"], ""),
        ("The ladder rules", ["8.6"], ""),
    ];

    [Fact]
    public void EveryRowOfWhatCanImproveIsReadAgainstTheCheckpointsItNamesOrTheObligationItCites()
    {
        var table = ArchitectureTables.In(File.ReadAllText(Repository.Architecture))
            .Single(one => one.Heading == "13.2 Three things that can improve, shallowest first");

        var cells = table.Body
            .Where(row => row.Count > 2 && row[0].Length > 0)
            .ToDictionary(row => row[0], row => row[2], StringComparer.Ordinal);

        Assert.Empty(WhatCanImproveFaults(
            WhatCanImprove,
            cells,
            PlanCheckpoints.All(),
            ObligationReconciles.In(Corpus.Read("docs/BUILD_PLAN.md")),
            Corpus.Read("docs/PROGRESS.md")));

        // The reader over a constructed table, plan, obligation and record.
        PlanCheckpoint[] plan =
        [
            new("9.1", "### 9.1 The widget register\nBuilds it.\n"),
            new("9.2", "### 9.2 The sprocket column\nBuilds it.\n"),
            new("9.3", "### 9.3 Another register of sprockets\nBuilds it.\n"),
        ];

        var obligations = ObligationReconciles.In(
            "## Carried obligations\n\n| Obligation | Created at | Due at | What produces the evidence |\n|---|---|---|---|\n" +
            "| **Widgets counted from nights** | 9.0 | operating | 30 nights of widgets, read on the run page, which 9.1 builds |\n",
            floor: 1);

        const string Record = "### 9.1 - the widget register   2026-10-01\nBuilt:      it.\n\n";

        var constructed = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Widgets"] = "9, at the widget register and the sprocket column",
            ["Counts"] = "none. It waits on 30 nights, read on the run page (" + "owes" + ": Widgets counted from nights)",
            ["Cogs"] = "9, at the cog table",
            ["Sprockets"] = "9, at the register",
            ["Late"] = "none. It waits on 60 nights, read on the run page (" + "owes" + ": Widgets counted from nights)",
            ["Unread"] = "9, at the widget register",
        };

        Assert.Equal(
            [
                "Widgets names 9.2, which the record does not show built",
                "Cogs names 'cog table', which no checkpoint of phase 9 is titled for",
                "Sprockets names 'register', which 2 checkpoints of phase 9 are titled for",
                "Sprockets resolves to nothing, and its reading says 9.3",
                "Late cites 'Widgets counted from nights', whose trigger of 30 its cell does not state",
                "Missing is read and the table carries no such row",
                "Unread is in the table and no reading names it",
            ],
            WhatCanImproveFaults(
                [
                    ("Widgets", ["9.1", "9.2"], ""),
                    ("Counts", [], "Widgets counted from nights"),
                    ("Cogs", [], ""),
                    ("Sprockets", ["9.3"], ""),
                    ("Late", [], "Widgets counted from nights"),
                    ("Missing", ["9.1"], ""),
                ],
                constructed,
                plan,
                obligations,
                Record));
    }

    internal static IReadOnlyList<string> WhatCanImproveFaults(
        IReadOnlyList<(string Row, string[] Checkpoints, string Obligation)> reading,
        IReadOnlyDictionary<string, string> cells,
        IReadOnlyList<PlanCheckpoint> plan,
        IReadOnlyList<Obligation> obligations,
        string progress)
    {
        var faults = new List<string>();

        foreach (var (row, checkpoints, obligation) in reading)
        {
            if (!cells.TryGetValue(row, out var cell))
            {
                faults.Add($"{row} is read and the table carries no such row");
                continue;
            }

            var phase = Regex.Match(cell, @"^(\d+), at (.+)$");

            if (phase.Success)
            {
                var named = new List<string>();

                foreach (var part in phase.Groups[2].Value.Split(" and ").Select(part => Regex.Replace(part.Trim(), "^the ", string.Empty)))
                {
                    var titled = plan
                        .Where(point => DuePoints.PhaseOf(point.Id) == phase.Groups[1].Value
                            && point.Text.Split('\n')[0].Contains(part, StringComparison.OrdinalIgnoreCase))
                        .ToArray();

                    if (titled.Length == 1)
                    {
                        named.Add(titled[0].Id);
                        continue;
                    }

                    faults.Add(titled.Length == 0
                        ? $"{row} names '{part}', which no checkpoint of phase {phase.Groups[1].Value} is titled for"
                        : $"{row} names '{part}', which {titled.Length} checkpoints of phase {phase.Groups[1].Value} are titled for");
                }

                if (!named.SequenceEqual(checkpoints, StringComparer.Ordinal) && named.Count > 0)
                {
                    faults.Add($"{row} resolves to {string.Join(", ", named)}, and its reading says {string.Join(", ", checkpoints)}");
                }
                else if (named.Count == 0 && checkpoints.Length > 0)
                {
                    faults.Add($"{row} resolves to nothing, and its reading says {string.Join(", ", checkpoints)}");
                }

                faults.AddRange(named
                    .Where(id => !DuePoints.HasLanded(id, progress))
                    .Select(id => $"{row} names {id}, which the record does not show built"));

                continue;
            }

            var cited = Corpus.Citations(Corpus.Obligation, cell, "docs/ARCHITECTURE.html").Select(citation => citation.Detail).ToArray();

            if (cited.Length != 1 || cited[0] != obligation)
            {
                faults.Add($"{row} names no phase and cites {(cited.Length == 0 ? "no obligation" : string.Join(", ", cited))}, and its reading says '{obligation}'");
                continue;
            }

            var owed = obligations.SingleOrDefault(candidate => candidate.Name == obligation);

            if (owed is null || !owed.SaysOperating || owed.Discharged)
            {
                faults.Add($"{row} cites '{obligation}', which is not an open operating row");
                continue;
            }

            var trigger = Regex.Match(owed.Producer, @"^\s*(\d+) (\w+)");
            var surface = Regex.Match(owed.Producer, @"read on the ([^,]+)");

            if (!cell.Contains($"{trigger.Groups[1].Value} {trigger.Groups[2].Value}", StringComparison.Ordinal))
            {
                faults.Add($"{row} cites '{obligation}', whose trigger of {trigger.Groups[1].Value} its cell does not state");
            }

            if (!cell.Contains($"read on the {surface.Groups[1].Value}", StringComparison.Ordinal))
            {
                faults.Add($"{row} cites '{obligation}', whose surface its cell does not name");
            }
        }

        faults.AddRange(cells.Keys
            .Where(row => !reading.Any(read => read.Row == row))
            .Select(row => $"{row} is in the table and no reading names it"));

        return faults;
    }

    [Fact]
    public async Task TheLoopHasChangedNothingOnEvidenceBelowItsStatedMinimum()
    {
        // The done condition that is about the world rather than about the code,
        // asserted over the register's rows and the version windows a whole night
        // ran over. A candidate retired or a version's window closed is a change
        // the loop made, and a night is the one part of the loop that runs with
        // nobody deciding: so the store holds a registered candidate and a version
        // open beside its live window, the night runs over evidence far below the
        // minimum, and the rows are read before and after it.
        //
        // Asked of a store the suite built rather than of the operator's, because
        // a check that reads the live store is a check whose result depends on
        // last night.
        using var store = new TemporaryStore().Migrated();

        var night = new DateTimeOffset(2026, 9, 8, 21, 10, 0, TimeSpan.Zero);
        var before = FixedClock.At(night.AddHours(-1), SessionZones.UnitedStates);

        var registrar = new CandidateRegistrar(before, store.DatabaseFile);
        var scorer = new Worker.Rules.RuleVersionScorer(before, store.DatabaseFile);

        Assert.Equal(CandidateRegistrar.Registered, (await registrar.RegisterAsync(
            "momentum index at thirty",
            "the relative strength index at or below thirty",
            "the share of its setups that beat their own break-even",
            MomentumIndexReading.EvaluatorName,
            new Dictionary<string, double>(StringComparer.Ordinal) { [MomentumIndexReading.Level] = 30 },
            "report-register")).Outcome);

        Assert.Null(await scorer.OpenLiveAsync(LadderRules.NearExitSkip, "report-live"));
        Assert.Null(await scorer.OpenAsync(
            LadderRules.NearExitSkip,
            "three typical days",
            new Dictionary<string, double>(StringComparer.Ordinal) { ["nearExitInTypicalDays"] = 3 },
            "report-version"));

        var registerBefore = await registrar.RowsAsync();
        var windowsBefore = await scorer.VersionsAsync();

        var code = await Worker.Nightly.RunAsync(
            new Core.Configuration.StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            Path.Combine(Repository.Root, "fixtures", "membership-2026-09-05"),
            "GSPC",
            FixedClock.At(night, SessionZones.UnitedStates),
            new StringWriter(),
            new StringWriter(),
            "report-night");

        Assert.Equal(0, code);

        long Count(string sql)
        {
            using var connection = store.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }

        // The night evaluated the candidate on every listing row it wrote and scored the
        // version on every one, skipping neither.
        var listed = Count("SELECT COUNT(*) FROM listing;");

        Assert.True(listed >= 4, $"The night wrote {listed} listing row(s), expected at least 4.");

        Assert.Equal(
            (listed, 0L, listed),
            (
                Count("SELECT COUNT(*) FROM listing, json_each(listing.shadow_reasons, '$.candidates') AS evaluated WHERE json_extract(evaluated.value, '$.candidate') = 'momentum index at thirty';"),
                Count("SELECT COUNT(*) FROM listing, json_each(listing.shadow_reasons, '$.skipped') AS skipped WHERE json_extract(skipped.value, '$.candidate') = 'momentum index at thirty';"),
                Count("SELECT COUNT(*) FROM version_score WHERE version = 'three typical days';")));

        // On evidence below the minimum, stated rather than assumed.
        var resolved = Count(
            $"SELECT COUNT(*) FROM forward_return WHERE outcome IN ('{Core.Returns.ForwardReturnSeries.Win}', '{Core.Returns.ForwardReturnSeries.Loss}');");

        Assert.True(
            resolved < Core.Returns.ReasonVerdict.MinimumResolved,
            $"The night's store holds {resolved} resolved setups, which is not the evidence below the minimum this is about.");

        // And the rows the loop's changes would be are as they were, row for row.
        var registerAfter = await registrar.RowsAsync();
        var windowsAfter = await scorer.VersionsAsync();

        Assert.Equal(registerBefore, registerAfter);
        Assert.Equal(windowsBefore, windowsAfter);
        Assert.Empty(ChangesMadeOnEvidence(registerAfter, windowsAfter));

        // What makes that more than a reader that cannot find anything: the same
        // reader finds a retirement, finds a closed window, and does not read an
        // open window as a change.
        var withdrawn = await new CandidateRegistrar(FixedClock.At(night.AddDays(1), SessionZones.UnitedStates), store.DatabaseFile)
            .RetireAsync("momentum index at thirty", "0 resolved setups of a minimum of 250", "report-retire");

        Assert.Equal(CandidateRegistrar.Retired, withdrawn.Outcome);
        Assert.Contains("momentum index at thirty", Assert.Single(ChangesMadeOnEvidence(await registrar.RowsAsync(), windowsAfter)), StringComparison.Ordinal);

        var closed = new RuleVersionRow(
            LadderRules.NearExitSkip,
            "three typical days",
            "{}",
            "000000000000",
            "8.6",
            new DateTimeOffset(2026, 9, 16, 21, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 9, 17, 21, 0, 0, TimeSpan.Zero),
            "four typical days");

        Assert.Single(ChangesMadeOnEvidence([], [closed]));
        Assert.Empty(ChangesMadeOnEvidence([], [closed with { ClosedAt = null, ReplacedBy = null }]));
    }

    // What counts as the loop having changed something: a candidate retired, or a
    // rule version's window closed. Named apart from the fact so the proof above
    // runs this reader rather than a copy of it.
    internal static IReadOnlyList<string> ChangesMadeOnEvidence(
        IReadOnlyList<RegisterRow> register,
        IReadOnlyList<RuleVersionRow> versions)
    {
        var changes = new List<string>();

        changes.AddRange(register
            .Where(row => row.Event == CandidateFamily.Retired)
            .Select(row => $"'{row.Retires}' was retired on the evidence: {row.Evidence}"));

        changes.AddRange(versions
            .Where(row => row.ClosedAt is not null)
            .Select(row => $"'{row.Version}' of '{row.Rule}' had its window closed, replaced by '{row.ReplacedBy}'"));

        return changes;
    }

    // 8.0's pair. A plan or a correction that moves the claims names the move here.
    const int PredictedClaims = 361;

    const int PredictedOutOfScope = 0;

    // Rows the harness reads as the parts they state where the prediction counted one claim.
    static readonly string[] ReadAsItsParts =
    [
        CheckReach.Key("15.10 Run", "Shadow candidates"),
        CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum"),
        CheckReach.Key(Scope.LimitsTable, "Frozen measurement windows"),
    ];

    // Phase 9's own rows, added when the phase opened and out of scope until its
    // checkpoints land. Held apart from the rows above because those are claims the
    // prediction missed and these are claims it could not have made: 8.0 predicted
    // the corpus at the end of phase 8, and a phase opened after it is not a miss.
    static readonly string[] PhaseNineRows =
    [
        CheckReach.Key("15.7 Tonight", "Research, per row"),
        CheckReach.Key("15.7 Tonight", "Ask for a report"),
        CheckReach.Key("15.15 Queue", "Outstanding"),
        CheckReach.Key("15.15 Queue", "Being written"),
        CheckReach.Key("15.15 Queue", "Settled"),
        CheckReach.Key("15.15 Queue", "Take it out"),
        CheckReach.Key("15.15 Queue", "Which lane would write one"),
    ];

    // The ones a checkpoint has since drawn, which carry a verdict and no longer read as
    // out of scope. A row moves here in the commit that builds it, so the out-of-scope
    // figure below is stated rather than followed: a row that stopped being drawn would
    // read as unexamined and fail rather than quietly rejoining the count above.
    static readonly string[] PhaseNineDrawn =
    [
        CheckReach.Key("15.7 Tonight", "Research, per row"),
        CheckReach.Key("15.7 Tonight", "Ask for a report"),
        CheckReach.Key("15.15 Queue", "Outstanding"),
        CheckReach.Key("15.15 Queue", "Being written"),
        CheckReach.Key("15.15 Queue", "Settled"),
        CheckReach.Key("15.15 Queue", "Take it out"),
        CheckReach.Key("15.15 Queue", "Which lane would write one"),
    ];

    // Phase 10's rows, each drawn by the checkpoint that added it, so none reads as out of scope:
    // 10.1's reward to risk on tonight's list, the run page's measure of the list's order as the
    // six parts its row states, and the blocks section 17 pins; 10.2's record region as the ten
    // parts its own row states, with the looks, the calibrated bar and the power section 17 pins.
    static readonly string[] PhaseTenRows =
    [
        CheckReach.Key("15.7 Tonight", "The list, the reward to risk or the plan's reason for none"),
        CheckReach.Key("15.10 Run", "Tonight's order, the three orders of tonight's list over the twenty each would draw"),
        CheckReach.Key("15.10 Run", "Tonight's order, the old order named as the benchmark"),
        CheckReach.Key("15.10 Run", "Tonight's order, the setups each order drew"),
        CheckReach.Key("15.10 Run", "Tonight's order, the setups whose whole window has closed"),
        CheckReach.Key("15.10 Run", "Tonight's order, the blocks holding one against the floor"),
        CheckReach.Key("15.10 Run", "Tonight's order, no comparison drawn before every order reaches it"),
        CheckReach.Key(Scope.LimitsTable, "Blocks a record is judged over"),
        CheckReach.Key("15.10 Run", "Candidates' records, the verdict field stating what the last look read and what triggers the next"),
        CheckReach.Key("15.10 Run", "Candidates' records, the nightly figure beside it labelled as monitoring"),
        CheckReach.Key("15.10 Run", "Candidates' records, the Poisson-binomial tail labelled and deciding nothing"),
        CheckReach.Key("15.10 Run", "Candidates' records, each look's setups and the share they won against the bar the calibration set"),
        CheckReach.Key("15.10 Run", "Candidates' records, the level that look spent and whether it crossed its boundary"),
        CheckReach.Key("15.10 Run", "Candidates' records, the smallest excess that look could have detected"),
        CheckReach.Key("15.10 Run", "Candidates' records, the design effect and what a loss cost in multiples of the planned risk"),
        CheckReach.Key("15.10 Run", "Candidates' records, the setups entered and stopped on one session and those stopped out on a session the name reported on"),
        CheckReach.Key("15.10 Run", "Candidates' records, the step the graph stands at with its level and the count of distinct trials"),
        CheckReach.Key("15.10 Run", "Candidates' records, no name anywhere in it"),
        CheckReach.Key(Scope.LimitsTable, "Looks a candidate's verdict is read at"),
        CheckReach.Key(Scope.LimitsTable, "The calibrated bar"),
        CheckReach.Key(Scope.LimitsTable, "Power stated at a look"),

        // The 10.4 correction, which gave a version's record a store of its own because the two
        // tables it was read from are dropped a year back.
        CheckReach.Key(Scope.StoresTable, "Version blocks"),
    ];

    // Phase 11's rows, written by the document pass at 11.0 before any of them is drawn, each
    // placed at the checkpoint that builds it and read as out of scope until that one lands.
    static readonly string[] PhaseElevenRows =
    [
        CheckReach.Key("15.9 Name", "Each move beside its group"),
        // 11.6 read the Peers row as its parts, each a claim of its own.
        CheckReach.Key("15.9 Name", "Peers, beneath the table of the biggest moves"),
        CheckReach.Key("15.9 Name", "Peers, every member of the name's group by price alone"),
        CheckReach.Key("15.9 Name", "Peers, in ticker order with the name's own row marked"),
        CheckReach.Key("15.9 Name", "Peers, ranking none"),
        CheckReach.Key("15.9 Name", "Peers, each row carrying the close"),
        CheckReach.Key("15.9 Name", "Peers, how far it sits below the stored year's high"),
        CheckReach.Key("15.9 Name", "Peers, its return over sixty sessions"),
        CheckReach.Key("15.9 Name", "Peers, its trend state"),
        CheckReach.Key("15.9 Name", "Peers, the distance row mark"),
        CheckReach.Key("15.9 Name", "Peers, a key saying how to read it"),
        // 11.7 read the Earnings reactions row as its parts, each a claim of its own.
        CheckReach.Key("15.9 Name", "Earnings reactions, beside the earnings setups"),
        CheckReach.Key("15.9 Name", "Earnings reactions, one row per print over the calendar's year behind"),
        CheckReach.Key("15.9 Name", "Earnings reactions, each row carrying its report date"),
        CheckReach.Key("15.9 Name", "Earnings reactions, its timing"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the session it moved on"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the estimate"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the actual"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the provider's surprise"),
        CheckReach.Key("15.9 Name", "Earnings reactions, that session's move"),
        CheckReach.Key("15.9 Name", "Earnings reactions, a print with no filed estimate saying none was filed"),
        CheckReach.Key("15.9 Name", "Earnings reactions, a key saying how to read it"),
        // 11.8 read the Dividend row as its parts, each a claim of its own.
        CheckReach.Key("15.9 Name", "Dividend, in the numbers section"),
        CheckReach.Key("15.9 Name", "Dividend, from the newest filing alone"),
        CheckReach.Key("15.9 Name", "Dividend, the forward annual rate"),
        CheckReach.Key("15.9 Name", "Dividend, the forward yield as the provider states it"),
        CheckReach.Key("15.9 Name", "Dividend, the payout ratio"),
        CheckReach.Key("15.9 Name", "Dividend, the ex-dividend date and the pay date"),
        CheckReach.Key("15.9 Name", "Dividend, nothing where the provider files none"),

        // 11.2, the queue page's row stating when each request will be written, which
        // arrives drawn.
        CheckReach.Key("15.15 Queue", "When each will be written"),

        // 11.3, tonight's row and the selected name stating the report's state, drawn here.
        CheckReach.Key("15.7 Tonight", "The report's state"),

        // 11.4, section 14's step writing the night's own request and section 17's count of one.
        CheckReach.Key(NightlyRunSteps.Heading, "Ask for six reports taken in turn across the S&P 500's, 400's and 600's pages, one name at a time in that order and each page's own order across its families, a sector heavyweight on the night it is bought and never on a night it is carried, a page with no name left passing its turn, one request a name marked as asked by the night unless that name has one outstanding or being written and none on a night no page lists a stock, and leave them queued, starting no drain: the off-peak run starts the drain five minutes after each peak window ends, whose passes are its own runs at the off-peak rate with their calls and their requests on their own rows (see: The six reports a night are taken in turn across the three indices, one at a time in the page's order) (see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends)."),
        CheckReach.Key(Scope.LimitsTable, "Reports the night asks for"),

        // 11.5, section 17's floor for a name's industry to be its group.
        CheckReach.Key(Scope.LimitsTable, "Group floor"),

        // 11.6, section 17's window for a peer's return, the peer readings' own store and
        // their fixture row.
        CheckReach.Key(Scope.LimitsTable, "Peer return window"),
        CheckReach.Key(Scope.StoresTable, "Peer readings"),
        CheckReach.Key(Scope.FixtureTable, "peers"),

        // 11.7, the reaction record's own store and its fixture row.
        CheckReach.Key(Scope.StoresTable, "Earnings reactions"),
        CheckReach.Key(Scope.FixtureTable, "reactions"),

        // 11.9, on the operator's addendum of 2026-09-23: the run page's region stating each
        // reason's share of the index against its target, read as its six parts, and section 17's
        // two targets and the event share.
        CheckReach.Key("15.10 Run", "Reasons against their targets, each reason's share of the index tonight"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its median share over the ordinary nights"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the share firing any reason with its median and its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the ordinary nights counted against the sixty the calibration waits on"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, every event session marked with the reason that made it one"),
        CheckReach.Key(Scope.LimitsTable, "Reason share target"),
        CheckReach.Key(Scope.LimitsTable, "Any-reason share target"),
        CheckReach.Key(Scope.LimitsTable, "Event session share"),
    ];

    // The ones a phase 11 checkpoint has since drawn. A row moves here in the commit that
    // builds it, for the reason the phase 9 list above says.
    static readonly string[] PhaseElevenDrawn =
    [
        CheckReach.Key("15.15 Queue", "When each will be written"),
        CheckReach.Key("15.7 Tonight", "The report's state"),
        CheckReach.Key(NightlyRunSteps.Heading, "Ask for six reports taken in turn across the S&P 500's, 400's and 600's pages, one name at a time in that order and each page's own order across its families, a sector heavyweight on the night it is bought and never on a night it is carried, a page with no name left passing its turn, one request a name marked as asked by the night unless that name has one outstanding or being written and none on a night no page lists a stock, and leave them queued, starting no drain: the off-peak run starts the drain five minutes after each peak window ends, whose passes are its own runs at the off-peak rate with their calls and their requests on their own rows (see: The six reports a night are taken in turn across the three indices, one at a time in the page's order) (see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends)."),
        CheckReach.Key(Scope.LimitsTable, "Reports the night asks for"),
        CheckReach.Key("15.9 Name", "Each move beside its group"),
        CheckReach.Key(Scope.LimitsTable, "Group floor"),
        CheckReach.Key("15.9 Name", "Peers, beneath the table of the biggest moves"),
        CheckReach.Key("15.9 Name", "Peers, every member of the name's group by price alone"),
        CheckReach.Key("15.9 Name", "Peers, in ticker order with the name's own row marked"),
        CheckReach.Key("15.9 Name", "Peers, ranking none"),
        CheckReach.Key("15.9 Name", "Peers, each row carrying the close"),
        CheckReach.Key("15.9 Name", "Peers, how far it sits below the stored year's high"),
        CheckReach.Key("15.9 Name", "Peers, its return over sixty sessions"),
        CheckReach.Key("15.9 Name", "Peers, its trend state"),
        CheckReach.Key("15.9 Name", "Peers, the distance row mark"),
        CheckReach.Key("15.9 Name", "Peers, a key saying how to read it"),
        CheckReach.Key(Scope.LimitsTable, "Peer return window"),
        CheckReach.Key(Scope.StoresTable, "Peer readings"),
        CheckReach.Key(Scope.FixtureTable, "peers"),
        CheckReach.Key("15.9 Name", "Earnings reactions, beside the earnings setups"),
        CheckReach.Key("15.9 Name", "Earnings reactions, one row per print over the calendar's year behind"),
        CheckReach.Key("15.9 Name", "Earnings reactions, each row carrying its report date"),
        CheckReach.Key("15.9 Name", "Earnings reactions, its timing"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the session it moved on"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the estimate"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the actual"),
        CheckReach.Key("15.9 Name", "Earnings reactions, the provider's surprise"),
        CheckReach.Key("15.9 Name", "Earnings reactions, that session's move"),
        CheckReach.Key("15.9 Name", "Earnings reactions, a print with no filed estimate saying none was filed"),
        CheckReach.Key("15.9 Name", "Earnings reactions, a key saying how to read it"),
        CheckReach.Key(Scope.StoresTable, "Earnings reactions"),
        CheckReach.Key(Scope.FixtureTable, "reactions"),
        CheckReach.Key("15.9 Name", "Dividend, in the numbers section"),
        CheckReach.Key("15.9 Name", "Dividend, from the newest filing alone"),
        CheckReach.Key("15.9 Name", "Dividend, the forward annual rate"),
        CheckReach.Key("15.9 Name", "Dividend, the forward yield as the provider states it"),
        CheckReach.Key("15.9 Name", "Dividend, the payout ratio"),
        CheckReach.Key("15.9 Name", "Dividend, the ex-dividend date and the pay date"),
        CheckReach.Key("15.9 Name", "Dividend, nothing where the provider files none"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, each reason's share of the index tonight"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its median share over the ordinary nights"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the share firing any reason with its median and its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the ordinary nights counted against the sixty the calibration waits on"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, every event session marked with the reason that made it one"),
        CheckReach.Key(Scope.LimitsTable, "Reason share target"),
        CheckReach.Key(Scope.LimitsTable, "Any-reason share target"),
        CheckReach.Key(Scope.LimitsTable, "Event session share"),
    ];

    // 11.6's correction on the operator's ruling of 2026-09-27: the peers row's six parts naming the ten it
    // draws, their order, the likeness, the industry mark, the close and the link with its year line, the year
    // line as the ninth mark, and section 17's two rows for how many are drawn and the likeness's floor.
    // Declared before the lists that take it in, which are built in the order they are written.
    static readonly string[] GroupOfTenClaims =
    [
        CheckReach.Key("15.9 Name", "Peers, the name's own row marked and then at most ten members of its group by price alone"),
        CheckReach.Key("15.9 Name", "Peers, those sharing its industry first and then by how closely each one's daily moves followed the name's"),
        CheckReach.Key("15.9 Name", "Peers, each row carrying how closely it moved with the name"),
        CheckReach.Key("15.9 Name", "Peers, whether it shares the name's industry"),
        CheckReach.Key("15.9 Name", "Peers, the close"),
        CheckReach.Key("15.9 Name", "Peers, each ticker a link to its own page that draws its year line while the pointer is over it"),
        CheckReach.Key("15.5 The mark vocabulary", "Year line"),
        CheckReach.Key(Scope.LimitsTable, "Peers drawn"),
        CheckReach.Key(Scope.LimitsTable, "Peer likeness floor"),
    ];

    // 5.8's corrections on the operator's asks of 2026-09-28: the universe table's part drawing each ticker's
    // year line while the pointer is over it, and the part of the universe table, tonight's list, the peers
    // table and Past picks' table saying in each column heading what the column holds. Declared before the
    // lists that take them in.
    static readonly string[] UniverseYearClaims =
    [
        CheckReach.Key("15.8 Universe", "The table, each ticker a link to its own page that draws its year line while the pointer is over it"),
        CheckReach.Key("15.8 Universe", "The table, each column heading saying what its column holds while the pointer is over it"),
        CheckReach.Key("15.7 Tonight", "The list, each column heading saying what its column holds while the pointer is over it"),
        CheckReach.Key("15.9 Name", "Peers, each column heading saying what its column holds while the pointer is over it"),
        CheckReach.Key("15.17 Past picks", "Every trade, each column heading saying what its column holds while the pointer is over it"),
    ];

    // 12.6's correction on the operator's brief of 2026-09-28 and the corrections of 2026-09-29: section 17's
    // model profiles, their retirement warning and a report named for its cost, the checklist's two items drawing
    // the last two, and section 18's row about a key the secrets file does not hold as its two halves. Declared
    // before the lists that take them in.
    static readonly string[] ModelProfileClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "Paid model profiles"),
        CheckReach.Key(Scope.LimitsTable, "Paid model retirement warning"),
        CheckReach.Key(Scope.LimitsTable, "A report named for its cost"),
        CheckReach.Key("15.10 Run", "Anything to worry about, no paid model a job uses within thirty days of its retirement date, and where one is its profile named with its job and date"),
        CheckReach.Key("15.10 Run", "Anything to worry about, no report whose pass ran on the night's session costing more than section 17 names, and where one did its stock named with its cost"),
        CheckReach.Key(Scope.FailureTable, "A paid job's profile names a key the secrets file does not hold, the job stops before it fetches or asks anything and no other profile answers for it; a research pass writes the plain line saying which profile and which key as its own run log row, which the drain settles the request under as refused"),
        CheckReach.Key(Scope.FailureTable, "A paid job's profile names a key the secrets file does not hold, the run page's stages that failed name the pass in the line's own words"),
    ];

    // 12.6's corrections on the research template of 2026-09-29: section 17's seven kinds an event risk is given,
    // which the correction returning the risks as fields adds, the page a sector's site returns to join the
    // list, which the correction naming a declined cycle adds, the reports a trial runs over with the trial's
    // catalogue and matrix rows, which the correction giving each section a profile adds, the run page's two regions
    // on how each report did with section 17's window, which the correction drawing them adds, the reports a
    // review runs over, which the correction refining the research prompt adds, and the comparison files' catalogue
    // and matrix rows, which the correction writing the comparisons to files adds where it takes the section trials
    // region's three parts off the run page.
    static readonly string[] ResearchTemplateClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "Risk kinds"),
        CheckReach.Key(Scope.LimitsTable, "Sector sites"),
        CheckReach.Key(Scope.LimitsTable, "Section trial"),
        CheckReach.Key(Scope.CatalogueTable, "Section trial"),
        CheckReach.Key(Scope.MatrixTable, "Section trial"),
        .. Reading.ReadSurface.ReportClaims,
        CheckReach.Key(Scope.LimitsTable, "Section review"),
        CheckReach.Key(Scope.CatalogueTable, "Comparison files"),
        CheckReach.Key(Scope.MatrixTable, "Comparison files"),
    ];

    // 12.6's correction, the news labeller on the ruling of 2026-09-29: its catalogue and matrix rows, its two
    // stores, section 14's step, section 17's five rows and section 18's eight. Declared before the lists that take
    // them in.
    internal static readonly string[] NewsLabellerClaims =
    [
        CheckReach.Key(Scope.CatalogueTable, "News labeller"),
        CheckReach.Key(Scope.MatrixTable, "News labeller"),
        CheckReach.Key(Scope.StoresTable, "News articles"),
        CheckReach.Key(Scope.StoresTable, "News labels"),
        CheckReach.Key(NightlyRunSteps.Heading, "Start no news labeller, writing the night's row saying the off-peak run labels tonight's list five minutes after each peak window ends, a process of its own that labels the stored admitted articles of the names on the newest night's list, of every name a report is written for and then of every other member holding one it has not labelled, each name's own newest first and every one of them over the thirty days before the night, through the local model one article at a time under a pin of its own, with every call on the labeller's own run and never the night's, bounded by its own time and month limits, the row saying on a night run again for an earlier session that its list is not tonight's (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own) (see: The news labeller labels the S&P 500's list, every name a report is written for and then every other member holding a story it has not labelled)."),
        CheckReach.Key(Scope.LimitsTable, "News labelling window"),
        CheckReach.Key(Scope.LimitsTable, "News labeller time limit"),
        CheckReach.Key(Scope.LimitsTable, "News labeller month limit"),
        CheckReach.Key(Scope.LimitsTable, "Unreadable answers for a digit"),
        CheckReach.Key(Scope.LimitsTable, "News article retention"),
        CheckReach.Key(Scope.FailureTable, "The local model does not answer"),
        CheckReach.Key(Scope.FailureTable, "An answer the labeller cannot read"),
        CheckReach.Key(Scope.FailureTable, "The labeller's month limit reached"),
        CheckReach.Key(Scope.FailureTable, "No label pin is written, or the run differs from the newest one"),
        CheckReach.Key(Scope.FailureTable, "The labeller's time limit passes"),
        CheckReach.Key(Scope.FailureTable, "Another local process holds the local model's lock when the labeller would ask"),
        CheckReach.Key(Scope.FailureTable, "An article refused by admissibility"),
        CheckReach.Key(Scope.FailureTable, "The labeller fails"),
    ];

    // 12.6's correction drawing the news on the pages: the name page's News row, and the parts tonight's list,
    // the Run page's research and spend and its count of what waits gain. Declared before the lists that take
    // them in.
    internal static readonly string[] NewsScreenClaims =
    [
        .. Reading.ReadSurface.NewsSurfaceClaims,
    ];

    // 12.3's build of the night from a clean copy of the committed code, on the ruling of 2026-09-29: the refusal
    // on tonight's notice, the commit on the Run page, and section 18's row about a checkout refused. Declared
    // before the lists that take them in.
    internal static readonly string[] NightBuildClaims =
    [
        .. Reading.ReadSurface.NightBuildClaims,
        CheckReach.Key(Scope.FailureTable, "The night's checkout is off main or holds a commit the remote's main lacks"),
    ];

    // 12.5's correction on the operator's rulings of 2026-09-29: the sweep history as a component with its
    // catalogue and matrix rows, section 17's four sweep rows and section 18's row about a chunk that fails twice.
    // Declared before the lists that take them in.
    internal static readonly string[] SweepClaims =
    [
        CheckReach.Key(Scope.CatalogueTable, "Sweep history"),
        CheckReach.Key(Scope.MatrixTable, "Sweep history"),
        CheckReach.Key(Scope.LimitsTable, "Sweep grid"),
        CheckReach.Key(Scope.LimitsTable, "Sweep starting point"),
        CheckReach.Key(Scope.LimitsTable, "Sweep variants"),
        CheckReach.Key(Scope.LimitsTable, "Sweep run"),
        CheckReach.Key(Scope.FailureTable, "A chunk of the sweep fails twice"),
        // The rerun's claims, on the operator's rulings of 2026-09-30.
        CheckReach.Key(Scope.CatalogueTable, "Sweep point in time"),
        CheckReach.Key(Scope.MatrixTable, "Sweep point in time"),
        CheckReach.Key(Scope.LimitsTable, "Sweep edge"),
        CheckReach.Key(Scope.LimitsTable, "Sweep conditions"),
        CheckReach.Key(Scope.LimitsTable, "Sweep point in time"),
        CheckReach.Key(Scope.LimitsTable, "Sweep search"),
        CheckReach.Key(Scope.FailureTable, "The point-in-time check finds a difference"),
        CheckReach.Key(Scope.FailureTable, "A sweep candidate with no sector label"),
        // The stepped plan's risk, on the operator's ruling of 2026-10-01.
        CheckReach.Key(Scope.FailureTable, "A stepped plan filled nearer its stop than the stop setting's floor"),
        // The ideas' run, on the operator's rulings of 2026-10-01, built once phase 13 was finished.
        .. FixtureExpectations.IdeasClaims,
    ];

    // Phase 12's rows, each written by the checkpoint that draws or asserts it, so none reads as out
    // of scope: 12.1's swing reader and its two stores, its night step, the readings drawn on
    // tonight's header, the universe table, the name page and the run page, section 17's four
    // limits and the fixture's row.
    static readonly string[] PhaseTwelveRows =
    [
        CheckReach.Key(Scope.CatalogueTable, "Swing reader"),
        CheckReach.Key(Scope.MatrixTable, "Swing reader"),
        CheckReach.Key(Scope.StoresTable, "Swing readings"),
        CheckReach.Key(Scope.StoresTable, "Market readings"),
        CheckReach.Key(NightlyRunSteps.Heading, "Compute the swing readings for every member and the night's breadth: each return over 63 and over 126 sessions with its place among the members' returns, the highest high of the last 20 sessions and the pullback from it in typical days' moves, the volume while it came down, the tightness of the range, and the share of the members closing above their own 200-day average, a member read over nothing keeping its row with the reason."),
        CheckReach.Key("15.7 Tonight", "Night header, the night's breadth with the share above the 50-day average beside it as context"),
        CheckReach.Key("15.8 Universe", "The table, relative strength"),
        CheckReach.Key("15.8 Universe", "The table, the pullback from the recent high in typical days"),
        CheckReach.Key("15.8 Universe", "The table, the volume while it came down"),
        CheckReach.Key("15.8 Universe", "The table, the tightness of the range"),
        CheckReach.Key("15.9 Name", "Swing readings, the return over 63 sessions and over 126 sessions with each one's place among the members' returns"),
        CheckReach.Key("15.9 Name", "Swing readings, the highest high of the last 20 sessions and how far the close sits below it in typical days' moves"),
        CheckReach.Key("15.9 Name", "Swing readings, the median volume of the sessions since that high against the fifty-day average"),
        CheckReach.Key("15.9 Name", "Swing readings, the mean true range of the last ten sessions against the last fifty"),
        CheckReach.Key("15.9 Name", "Swing readings, a key saying how to read it"),
        CheckReach.Key("15.10 Run", "Market reading, the night's breadth with how many members it was counted over"),
        CheckReach.Key("15.10 Run", "Market reading, the share above the 50-day average beside it as context"),
        CheckReach.Key("15.10 Run", "Market reading, the index's median volume against its fifty-day average"),
        CheckReach.Key(Scope.LimitsTable, "Relative strength windows"),
        CheckReach.Key(Scope.LimitsTable, "Recent high window"),
        CheckReach.Key(Scope.LimitsTable, "Range tightness windows"),
        CheckReach.Key(Scope.LimitsTable, "Breadth"),
        CheckReach.Key(Scope.FixtureTable, "swing readings"),

        // 12.2's: the swing filter and the counts, their stores and step, the name's gates and the
        // run page's funnel, section 17's nine proposed thresholds, section 18's two rows and the
        // fixture's row.
        CheckReach.Key("15.9 Name", "Gates, each of the five gates with whether it passed and why"),
        CheckReach.Key("15.9 Name", "Gates, the setup's family and whether the trigger's event happened"),
        CheckReach.Key("15.9 Name", "Gates, the trade read from the ladder's first tranche and from the one swing plan that night's live rule used with that plan marked and no candidate's plan drawn whichever filter version the night ran under"),
        CheckReach.Key("15.9 Name", "Gates, the exclusions with a key saying how to read it"),
        CheckReach.Key("15.10 Run", "Swing filter funnel, how many members each gate passed in order and how many it removed"),
        CheckReach.Key("15.10 Run", "Swing filter funnel, the setup's families on a night that held a breakout"),
        CheckReach.Key("15.10 Run", "Swing filter funnel, what each exclusion removed and how many pass"),
        CheckReach.Key("15.10 Run", "Swing filter funnel, the version the night ran under"),
        CheckReach.Key(Scope.CatalogueTable, "Swing filter"),
        CheckReach.Key(Scope.MatrixTable, "Swing filter"),
        CheckReach.Key(Scope.CatalogueTable, "Filter counts"),
        CheckReach.Key(Scope.MatrixTable, "Filter counts"),
        CheckReach.Key(Scope.StoresTable, "Gate results"),
        CheckReach.Key(Scope.StoresTable, "Filter versions"),
        CheckReach.Key(NightlyRunSteps.Heading, "Evaluate every member through the swing filter, having first applied each change the operator approved on the Loop page that no apply has answered, an S&P 400 or 600 provisional swing family's written as the setting the family reads from tonight on that index alone, from 19.9 to 21.4 the fundamentals-first family's on any index written so with no registration, from 17.13 an S&P 500 breakout's or drift's written so and registered as the family's live rule, from 21.5 every other family's whose live rule stands registered on its index, a frozen S&P 400 or 600 swing or heavyweights family's and the short-term dip's, Quality at a fair price's and the Fundamentals family's on any index, registered as the family's live rule again at the change, and from 17.14 an S&P 500 pullback's hook change written so with no registration and a shape move opening the swing filter's next version with the swing family registered again under it, the rule a change replaced kept beside it, or in the background where its family holds nine, and retired once the block after the change is reached, every other refused with why, the fundamentals-first family's among them from 21.5, and a failure named on the step's row while the families read the settings as they stood, the step reading the rules standing when the night started with that registration and retirement (see: An approved change is applied by the night's own build on the index it was approved on alone) (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine) (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night), and from 27.3h, on the night of 28 December, from 27.3k on the first night after a change replaces a version, and on a later one for a stock with no open by then, having closed before anything reads a list or a trade each one a setting since replaced still held, on a row of its own on the run log (see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced): the market gate on the night's breadth, the trend and strength gate, the pullback, the trigger where it first fired within the arrival window, the trade read from the ladder's first tranche, from the swing trade at the nearest bands and from section 10's plan for it, and the exclusions, storing every answer with the values that decided it and ranking the names passing, which are the pullback family's, the estimates of each member a registered rule reading them passes on everything else asked for once a member before any verdict is written (see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night), from 21.4 each member's business state off the SEC's facts as first filed read once through the ledger's catalogue where a registered rule reads it and handed to that rule's verdict (see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records), from 21.6 the estimate trend of every member of the three indices asked once a night, a page of symbols a request, and kept for the ledger, a failure named on the step's row while the step goes on (see: The night asks every member's estimate trend once a night in requests of a page of symbols), and record the night's session as listed by the swing filter once the rows are stored (see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it); then evaluate every member under each other setup family, on the market check the filter stored, storing every answer with the values that decided it and, from 17.13, keeping and ordering the S&P 500's breakout's and drift's passing members by the hooks an approval stored for the family, with the exit it names beside each pick (see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none), and from 20.4 handing each drift setup's print its release under every reading version a standing rule names, read through the one reader of the release readings and none under a version whose history read is not complete, so the night reads the local model's stored readings and calls no model (see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn); then draw the page's list from what each setup family passed, the families in the page's order and each family's names in its own, from 17.14 the pullback's kept and ordered by the hooks an approval stored for it with the exit they name beside each pick (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources), at most five a family, a stock once and none whose trade from any family of any index is still open, and record the session as one the families drew (see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night) (see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order); then end each registered family rule's earlier trades whose closes reached their stop, their target or their cap, write the benchmark of each whose cap's sessions have passed, and list tonight's for each rule, at most five, none it holds a trade on still open (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end); then carry each sector heavyweight held to tonight's close, in the page's book and in each registered rule's own, sell one whose stock left the index at its last close as a member and, where the setting reads it, one closing under its 200-day average, and on the first night of a month read each sector's largest companies by their values as they stood, their returns against the sector's and their betas, sell each holding the rule would no longer buy and buy each leader it does not hold, reading no market check and waiting for a night the store holds the closes a rebalance reads, and sell each holding of a retired rule's own book at the close of the session it was retired on (see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need) (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut); then, from 21.4, read the S&P 500 for the fundamentals-first family only while a page trade of the family's stands open on it, walking that trade to its end, no member answering under the family on any index (see: Business first leaves the night at the one move of the pins, its rows and record kept and its one open trade run out under its own plan); then, from 23.10's second part, ask the provider for the reported quarters of the members due, one request for a member's fundamentals and one for three years of its closes where the answer is stored: every member once at the start, at most 260 a night; a member on the first night after it reports; a member whose new quarter the answer does not yet carry on each of the five nights after and weekly after that; and a member joining the index on its first night; bounded by its own limit and by the day's allowance and never by the night's deadline, on its own row, and asking nothing on a night run again for an earlier session (see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted) (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest); then read the S&P 400's and 600's provisional rules by the sweep's own code over each index's own members, its swing lists closed together on its own breadth, storing every member's answer, drawing each index's list with none whose trade on any index's list is still open, ending and keeping its trades, and carrying and rebalancing its sector heavyweights, and read each rule registered on an index at its own settings the same way, its list closed on the breadth and at the floor it states, a drift rule naming a reading version handed its setups' releases as the S&P 500's are, a drift rule stating the entry bought on its first close below the close before it within ten sessions of its reaction and one stating the revenue level reading its quarters as first filed before the session before the night, a family's live rule drawing its list in the provisional rule's place and the rule its freeze kept in the background drawing none, each swing rule keeping its own list and trades and each heavyweights rule its own book, a retired rule's open trades walked to their own exits and a retired book's holdings sold at the close of the session it was retired on (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own) (see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose) (see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone) (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step) (see: A retired rule's open positions are ended on every index, a book's holdings sold at the close of the session it was retired on and a swing rule's trades walked to their own exits); then read the short-term dip over every member of the S&P 500, 400 and 600 holding a bar on the night, by its own functions over their stored bars and at its own market setting, storing every member's answer with the values that decided it, drawing each index's list last among the swing families with none another family listed tonight on that index nor one whose trade from any family of any index is still open, and keeping its trades and walking each to its exit at the next open, or from 27.2b, once the operator has stopped the strategy, doing none of it and ending each trade and order it still holds at the first open after the stop, a failure in an index's part named on its own row while the night goes on (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on) (see: The short-term dip buys a stock in an uptrend after a sharp drop no report caused and sells the bounce within days) (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades) (see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close); then write a card for each stock every index's families listed and each stock its books bought, the checklist's lines read from the rows the step stored with the rule's record and the card's values and what could hit the trade, a failure in an index's cards named on its own row while the night goes on (see: A pick's card advises on the trade and removes no pick, and code computes every figure on it); then write every standing rule's night on each index, live or variant, its listed count, its funnel and its empty stretch against its mark, the swing filter variants' own picks walked and kept, and the members forming a breakout under each breakout rule, a failure in an index's part named on the stage's row while the night goes on (see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight) (see: The forming list advises and never lists a stock); then read each live rule's periods that have closed with every unit in them settled against the reference of the newest tester run on its index, writing each once and flagging a rule two counted periods running under its floor, a failure named on the step's row while the night goes on (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running); then follow each trade the operator took over the stored closes under its rule's own management and write the operator's record, a failure named on the follower's own row (see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then)."),
        CheckReach.Key(Scope.LimitsTable, "Market gate"),
        CheckReach.Key(Scope.LimitsTable, "Strength gate"),
        CheckReach.Key(Scope.LimitsTable, "Pullback depth"),
        CheckReach.Key(Scope.LimitsTable, "Volume dry-up"),
        CheckReach.Key(Scope.LimitsTable, "Trade reward to risk"),
        CheckReach.Key(Scope.LimitsTable, "Trade stop distance"),
        CheckReach.Key(Scope.LimitsTable, "Earnings exclusion"),
        CheckReach.Key(Scope.FailureTable, "Breadth not available on a night"),
        CheckReach.Key(Scope.FailureTable, "A gate's reading is absent for a name"),
        CheckReach.Key(Scope.FixtureTable, "gate results"),

        // 12.3's: the Calibration region's shape clock, its sentence and its trigger lines, and section 17's
        // four rows for the event volume ratio, the sixty nights and the two bands.
        CheckReach.Key("15.10 Run", "The shape clock, the ordinary nights under the open filter version against the sixty the calibration waits on"),
        CheckReach.Key("15.10 Run", "The shape clock, every event night with what made it one"),
        CheckReach.Key("15.10 Run", "The shape clock, each gate's median count through it against its band"),
        CheckReach.Key("15.10 Run", "The shape clock, the list's median size against its band"),
        CheckReach.Key("15.10 Run", "The shape clock, drawn as not yet measured until the trigger"),
        CheckReach.Key("15.10 Run", "The shape clock, said at the top of the page once the trigger is crossed"),
        CheckReach.Key("15.10 Run", "The shape clock, each reason's share of the index as context"),
        CheckReach.Key("15.10 Run", "What the two clocks can do"),
        CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights run for the session the clock fell on against five"),
        CheckReach.Key("15.10 Run", "What else is waiting on a count, the research passes carrying a recorded cost against twenty"),
        CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights the version step replayed both kinds against five"),
        CheckReach.Key("15.10 Run", "What else is waiting on a count, the resolved event-book setups against 250"),
        CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights of trend labels under the third trend version against sixty"),
        CheckReach.Key(Scope.LimitsTable, "Event volume ratio"),
        CheckReach.Key(Scope.LimitsTable, "Shape calibration nights"),
        CheckReach.Key(Scope.LimitsTable, "Gate bands"),
        CheckReach.Key(Scope.LimitsTable, "List band"),

        // 12.4's: the proposer and the command, their store and step, the run page's proposal as its three
        // parts, section 17's lever ranges and acceptance bound, and section 18's rejected proposal.
        CheckReach.Key("15.10 Run", "The shape proposal, each gate's setting held and proposed with its median count and the list's under each against their bands"),
        CheckReach.Key("15.10 Run", "The shape proposal, every gate no value in its range brings inside its band named as a finding"),
        CheckReach.Key("15.10 Run", "The shape proposal, beside it the non-empty blocks approving one of its moves on the Loop page would restart"),
        CheckReach.Key(Scope.CatalogueTable, "Shape proposer"),
        CheckReach.Key(Scope.MatrixTable, "Shape proposer"),
        CheckReach.Key(Scope.CatalogueTable, "Shape command"),
        CheckReach.Key(Scope.MatrixTable, "Shape command"),
        CheckReach.Key(Scope.StoresTable, "Shape proposals"),
        CheckReach.Key(NightlyRunSteps.Heading, "Count the ordinary nights stored under the open filter version and, once they reach sixty, propose for each gate the one setting that brings its median count inside its band, writing one proposal for the version and stating the crossed trigger on the night's run log; nothing proposed is applied until the operator's command accepts it."),
        CheckReach.Key(Scope.LimitsTable, "Shape lever ranges"),
        CheckReach.Key(Scope.LimitsTable, "Shape acceptance bound"),
        CheckReach.Key(Scope.FailureTable, "A shape proposal rejected"),

        // The 12.4 ruling's: section 17's arrival window, set before the family registers.
        CheckReach.Key(Scope.LimitsTable, "Trigger arrival window"),

        // 12.5's: section 17's family.
        CheckReach.Key(Scope.LimitsTable, "The swing family"),

        // 12.6's: tonight's list switched to the filter, its header's count, the list's four new parts and
        // the evening before the switch, the rule's store, the run page's overlap as its three counts, and
        // section 18's two rows. The list's two parts that read the reasons' order moved to the evening
        // before the switch with their verdicts, and two follow the row's words, so they add nothing.
        CheckReach.Key("15.7 Tonight", "Night header, names the swing filter listed"),
        CheckReach.Key("15.7 Tonight", "The list, one row per name on the list"),
        CheckReach.Key("15.7 Tonight", "The list, ordered by the state its reported quarters give it and within a state by the swing filter's reward to risk then strength then band strength"),
        CheckReach.Key("15.7 Tonight", "The list, a line naming the rule that listed the evening"),
        CheckReach.Key("15.7 Tonight", "The list, the gates with the values that decided them"),
        CheckReach.Key("15.7 Tonight", "An evening before the switch, drawn as it was listed"),
        CheckReach.Key(Scope.StoresTable, "List rules"),
        CheckReach.Key("15.10 Run", "The list from night to night, how many of the night's names were on the list the evening before"),
        CheckReach.Key("15.10 Run", "The list from night to night, how many at least once over the five evenings before"),
        CheckReach.Key("15.10 Run", "The list from night to night, how many over the twenty evenings before"),
        CheckReach.Key(Scope.FailureTable, "The market gate closed on a night"),
        CheckReach.Key(Scope.FailureTable, "No name passed the swing filter on a night"),

        // 12.7's: the edge half as its six parts and the near misses as their four, and section 17's two
        // outcomes of the swing plan.
        CheckReach.Key("15.10 Run", "The edge clock, each swing family candidate's non-empty blocks against the 8 its first look is read at"),
        CheckReach.Key("15.10 Run", "The edge clock, its resolved setups"),
        CheckReach.Key("15.10 Run", "The edge clock, its share against its planned break-even and calibrated null from the floor on and nothing below it"),
        CheckReach.Key("15.10 Run", "The edge clock, that the first look can retire or leave a candidate and never promote one"),
        CheckReach.Key("15.10 Run", "The edge clock, when the earliest promotion can come"),
        CheckReach.Key("15.10 Run", "The edge clock, each variant with the filter version it was defined against and the settings the live filter has since moved"),
        CheckReach.Key("15.10 Run", "Near misses, the setups the filter admitted"),
        CheckReach.Key("15.10 Run", "Near misses, beside each gate and each exclusion the setups it alone rejected with every other gate passing"),
        CheckReach.Key("15.10 Run", "Near misses, each group against its own planned break-even and calibrated null"),
        CheckReach.Key("15.10 Run", "Near misses, every figure withheld below the block floor"),
        CheckReach.Key(Scope.LimitsTable, "Swing plan outcome"),
        CheckReach.Key(Scope.LimitsTable, "Twenty-session outcome"),
        CheckReach.Key(Scope.CatalogueTable, "Filter history"),
        CheckReach.Key(Scope.MatrixTable, "Filter history"),
        CheckReach.Key("15.16 Watch list", "Add a name, a box offering the names of the index"),
        CheckReach.Key("15.16 Watch list", "Add a name, which adds one while the list holds fewer than twenty and otherwise gives way to a line saying the limit is reached"),
        CheckReach.Key("15.16 Watch list", "Add a name, the same press beside a name on its own page"),
        CheckReach.Key("15.16 Watch list", "Add a name, a refusal with the line saying why for a name not of the index tonight or already watched or a twenty-first"),
        CheckReach.Key("15.16 Watch list", "Each name watched, in the order it was added"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its company"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its close and the day's change"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its trend in a word"),
        CheckReach.Key("15.16 Watch list", "Each name watched, the reward to risk of its trade"),
        CheckReach.Key("15.16 Watch list", "Each name watched, the day it was added and a link to its page"),
        CheckReach.Key("15.16 Watch list", "Each name watched, drawn for the newest night whether or not the list holds it"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, listed and its number"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, the first gate that stopped it with that gate's reason"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, what excluded it"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, that no answer is stored for the night"),
        CheckReach.Key("15.16 Watch list", "Take it out"),
        CheckReach.Key("15.9 Name", "Level evidence"),
        CheckReach.Key(Scope.LimitsTable, "Band width"),
        CheckReach.Key("15.9 Name", "The numbers snapshot"),
        CheckReach.Key("15.9 Name", "Regenerate Report"),
        CheckReach.Key(Scope.CatalogueTable, "History pull"),
        CheckReach.Key(Scope.MatrixTable, "History pull"),
        CheckReach.Key(Scope.StoresTable, "Pulled history"),
        CheckReach.Key(Scope.LimitsTable, "Swing trade plan"),
        .. Reading.ReadSurface.PastPicksClaims,
        .. Reading.ReadSurface.OpenTradeClaims,
        CheckReach.Key("15.10 Run", "Shadow candidates, the count of distinct trials and the level each starts at beside it"),
        CheckReach.Key(Scope.LimitsTable, "Distinct trials"),
        .. FundamentalsClaims,
        .. GroupOfTenClaims,
        .. UniverseYearClaims,
        .. Reading.ReadSurface.RunPageClaims,
        .. Reading.ReadSurface.RunMiddleClaims,
        .. Reading.ReadSurface.RunBottomClaims,
        .. Reading.ReadSurface.NightNoticeClaims,
        .. Reading.ReadSurface.CloseToABuyPointClaims,
        .. ModelProfileClaims,
        .. ResearchTemplateClaims,
        .. SweepClaims,
        .. NightBuildClaims,
        .. NewsLabellerClaims,
        .. NewsScreenClaims,
    ];

    // Rows taken out of the document after phase 12's prediction, which counted each: the name page's
    // listing history, which 5.8's correction took off the page on the operator's ruling of 2026-09-26, and
    // the four parts the peers row no longer states, every member in ticker order ranking none and the
    // close as the first of each row's figures, which 11.6's correction replaced on the operator's ruling
    // of 2026-09-27.
    static readonly string[] TakenOutAfterPhaseTwelve =
    [
        CheckReach.Key("15.9 Name", "Listing history"),
        CheckReach.Key("15.9 Name", "Peers, every member of the name's group by price alone"),
        CheckReach.Key("15.9 Name", "Peers, in ticker order with the name's own row marked"),
        CheckReach.Key("15.9 Name", "Peers, ranking none"),
        CheckReach.Key("15.9 Name", "Peers, each row carrying the close"),
    ];

    // Rows phase 12 added and its prediction counted that a later correction took out again: the base's
    // tightness and the breakout's volume, section 17's two thresholds for the breakout the filter read beside
    // the pullback, taken out with the family on the operator's ruling of 2026-09-26. They are in neither
    // list above, so only phase 12's own pair, whose prediction counted them, subtracts them.
    static readonly string[] PhaseTwelveAddedThenTakenOut =
    [
        CheckReach.Key(Scope.LimitsTable, "Base tightness"),
        CheckReach.Key(Scope.LimitsTable, "Breakout volume"),
    ];

    // Rows phase 12 took out of the document: 11.9's region stating each reason's share against its
    // target, read as its six parts, and section 17's two targets, which 12.3 replaced with the Calibration
    // region when the reasons stopped choosing the list.
    static readonly string[] PhaseTwelveRemoved =
    [
        CheckReach.Key("15.10 Run", "Reasons against their targets, each reason's share of the index tonight"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its median share over the ordinary nights"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the share firing any reason with its median and its target"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, the ordinary nights counted against the sixty the calibration waits on"),
        CheckReach.Key("15.10 Run", "Reasons against their targets, every event session marked with the reason that made it one"),
        CheckReach.Key(Scope.LimitsTable, "Reason share target"),
        CheckReach.Key(Scope.LimitsTable, "Any-reason share target"),
    ];

    // The claims phase 12 landed beyond each checkpoint's prediction, each named: 12.1's market reading read as
    // three parts where the plan counted two, 12.2's counts as a component with its catalogue and matrix rows
    // and the filter versions as a store of their own, the 12.4 ruling's arrival window, 12.6's list rules,
    // 12.7's near misses read as four parts where the plan counted three, and the filter history 12.6's
    // correction built on the operator's ruling of 2026-09-25, a component with its catalogue and matrix rows,
    // and the watch list page 5.8's correction built on the operator's ruling of the same day, its four rows
    // as the sixteen parts they state, and the level summary's evidence and the band width 3.4's correction
    // built on the operator's rulings of 2026-09-26, and the numbers' snapshot and Regenerate Report 5.8's
    // correction built on the operator's rulings of the same day, and the history pull 12.2's correction
    // built on the operator's ruling of the same day, a component with its catalogue and matrix rows and its
    // two tables a store of their own, and section 17's plan clear of the noise, which a later 12.2
    // correction built on the operator's ruling of 2026-09-26 that the live trade gate reads it, and the
    // Past picks screen a 12.2 correction built on the operator's ruling of 2026-09-27, its three rows as
    // the twenty clauses they state, the name page's region, the eighth mark and section 18's two rows, and
    // the count of distinct trials a 12.5 correction built on the operator's ruling of the same day, beside
    // the family's divisor and as a row of section 17, and the fundamentals item a 12.2 correction built on
    // the operator's ruling of the same day, its 35 claims each named in its own list, and the peers table
    // of ten 11.6's correction built on the operator's ruling of the same day, its nine claims named in theirs,
    // and the universe table's year line and the headings' accounts of their columns on four tables, which
    // three 5.8 corrections built on the operator's asks of 2026-09-28, and the Run page opened on its pictures,
    // which the 12.3 correction built on the operator's ruling of the same day, its fifteen claims named in their
    // own list, and its trades, freshness, research and checklist, which the next 12.3 correction built, its
    // eighteen named in theirs, and close to a buy point, which the 12.7 correction built on the operator's
    // specification of 2026-09-29, its twelve named in theirs, and the model profiles a 12.6 correction built on
    // the operator's brief of 2026-09-28, its seven claims named in their own list, and the research template's
    // rows the 12.6 corrections of 2026-09-30 add, named in theirs, and the sweep a 12.5
    // correction built on the operator's rulings of 2026-09-29, its seven claims named in theirs.
    static readonly string[] PhaseTwelveBeyondThePrediction =
    [
        CheckReach.Key("15.10 Run", "Market reading, the index's median volume against its fifty-day average"),
        CheckReach.Key(Scope.CatalogueTable, "Filter counts"),
        CheckReach.Key(Scope.MatrixTable, "Filter counts"),
        CheckReach.Key(Scope.StoresTable, "Filter versions"),
        CheckReach.Key(Scope.LimitsTable, "Trigger arrival window"),
        CheckReach.Key(Scope.StoresTable, "List rules"),
        CheckReach.Key("15.10 Run", "Near misses, every figure withheld below the block floor"),
        CheckReach.Key(Scope.CatalogueTable, "Filter history"),
        CheckReach.Key(Scope.MatrixTable, "Filter history"),
        CheckReach.Key("15.16 Watch list", "Add a name, a box offering the names of the index"),
        CheckReach.Key("15.16 Watch list", "Add a name, which adds one while the list holds fewer than twenty and otherwise gives way to a line saying the limit is reached"),
        CheckReach.Key("15.16 Watch list", "Add a name, the same press beside a name on its own page"),
        CheckReach.Key("15.16 Watch list", "Add a name, a refusal with the line saying why for a name not of the index tonight or already watched or a twenty-first"),
        CheckReach.Key("15.16 Watch list", "Each name watched, in the order it was added"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its company"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its close and the day's change"),
        CheckReach.Key("15.16 Watch list", "Each name watched, its trend in a word"),
        CheckReach.Key("15.16 Watch list", "Each name watched, the reward to risk of its trade"),
        CheckReach.Key("15.16 Watch list", "Each name watched, the day it was added and a link to its page"),
        CheckReach.Key("15.16 Watch list", "Each name watched, drawn for the newest night whether or not the list holds it"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, listed and its number"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, the first gate that stopped it with that gate's reason"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, what excluded it"),
        CheckReach.Key("15.16 Watch list", "What the swing filter said of it, that no answer is stored for the night"),
        CheckReach.Key("15.16 Watch list", "Take it out"),
        CheckReach.Key("15.9 Name", "Level evidence"),
        CheckReach.Key(Scope.LimitsTable, "Band width"),
        CheckReach.Key("15.9 Name", "The numbers snapshot"),
        CheckReach.Key("15.9 Name", "Regenerate Report"),
        CheckReach.Key(Scope.CatalogueTable, "History pull"),
        CheckReach.Key(Scope.MatrixTable, "History pull"),
        CheckReach.Key(Scope.StoresTable, "Pulled history"),
        CheckReach.Key(Scope.LimitsTable, "Swing trade plan"),
        .. Reading.ReadSurface.PastPicksClaims,
        .. Reading.ReadSurface.OpenTradeClaims,
        CheckReach.Key("15.10 Run", "Shadow candidates, the count of distinct trials and the level each starts at beside it"),
        CheckReach.Key(Scope.LimitsTable, "Distinct trials"),
        .. FundamentalsClaims,
        .. GroupOfTenClaims,
        .. UniverseYearClaims,
        .. Reading.ReadSurface.RunPageClaims,
        .. Reading.ReadSurface.RunMiddleClaims,
        .. Reading.ReadSurface.RunBottomClaims,
        .. Reading.ReadSurface.NightNoticeClaims,
        .. Reading.ReadSurface.CloseToABuyPointClaims,
        .. ModelProfileClaims,
        .. ResearchTemplateClaims,
        .. SweepClaims,
        .. NightBuildClaims,
        .. NewsLabellerClaims,
        .. NewsScreenClaims,
    ];

    // The claims the plan predicted and phase 12 did not land, all at 12.6: tonight's list read as six new parts
    // where the plan counted eight, and the name page's why read as the one claim it was where the plan counted
    // a second part.
    const int PhaseTwelveNotLanded = 3;

    [Fact]
    public void ThePhaseTwelvePairIsCheckedAgainstTheActualWithEveryClaimThatMovedNamed()
    {
        // The pair the plan states for the swing trade's plan, which the 12.4 ruling chose, read off the plan so
        // the figure checked is the one the plan carries.
        var plan = Corpus.Read("docs/BUILD_PLAN.md");
        var stated = Regex.Match(plan, @"(\d+) and \1 if it reads the swing trade's own plan");

        Assert.True(stated.Success, "The plan states no pair for the swing trade's plan.");

        var predicted = int.Parse(stated.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var report = Report();

        Assert.All(PhaseTwelveBeyondThePrediction, key => Assert.Contains(key, PhaseTwelveRows));
        Assert.All(PhaseTwelveBeyondThePrediction.Except(TakenOutAfterPhaseSeventeen), key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        Assert.All([.. TakenOutAfterPhaseTwelve, .. PhaseTwelveAddedThenTakenOut], key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        var actual = predicted + PhaseTwelveBeyondThePrediction.Length - PhaseTwelveNotLanded - TakenOutAfterPhaseTwelve.Length - PhaseTwelveAddedThenTakenOut.Length;

        // Phase 13's rows came after the phase this pair is about, each named where it was added, and
        // the ones its record does not yet reach are out of scope, beside this pair's figures; and the store's
        // copy's, the market switches', a drain's stop's, 14.1's replay's, 14.2's pulls', 14.3's heavyweights', 14.4's
        // context checks', 14.5's heavyweights' sweep's and 14.6's registrations' after phase 13's report, and those after
        // phase 14's.
        var now = actual + PhaseThirteenRows.Length + FixtureExpectations.StoreCopyRows.Length + FixtureExpectations.MarketSwitchRows.Length + Reading.ReadSurface.DrainStopRows.Length + FixtureExpectations.FamilyReplayRows.Length + FixtureExpectations.CompanyPullRows.Length + HeavyweightRows.Length + FixtureExpectations.ContextClaims.Length + FixtureExpectations.HeavyweightSweepClaims.Length + RegistrationRows.Length + AfterPhaseFourteen.Length - TakenOutAfterPhaseSeventeen.Length;
        var pending = PhaseThirteenPending(report);

        Assert.All(PhaseThirteenRows.Except(TakenOutAfterPhaseSeventeen), key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        Assert.Equal(
            (now, pending, 0, now - pending),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum. 725 from the
        // 12.6 correction that brings the model profiles, its seven claims named in their own list, 723 from
        // the 12.2 correction that takes the breakout's two thresholds out with the family, 724 from the 12.6
        // correction that returns the risks as fields, with section 17's seven kinds an event risk is given, 725
        // from the 12.6 correction naming a declined cycle, with section 17's page a sector's site joins by, and
        // 728 from the 12.6 correction giving each section a profile, with section 17's reports a trial runs over
        // and the trial's rows in the catalogue and the matrix, and 736 from the 12.6 correction drawing how each
        // report did, with its two regions' seven parts and section 17's window, 737 from the 12.6 correction
        // refining the research prompt, with section 17's reports a review runs over, and 736 from the 12.6
        // correction writing the comparisons to files, the section trials row's three parts gone and the comparison
        // files' rows in the catalogue and the matrix come, and 748 from the 12.2 correction reading one open
        // trade per stock on the pages, with tonight's Still open row as its nine parts, Past picks' two parts
        // and section 18's row, 755 from the 12.5 correction that brings the sweep, its seven claims named
        // in theirs, and 763 from the 12.5 correction that reruns it on the edge, its eight more: the
        // point-in-time check's catalogue and matrix rows, section 17's edge, conditions, point in time and
        // search rows, and section 18's two, and 766 from the 12.3 build of the night from a clean copy of the
        // committed code, its three: the refusal on tonight's notice, the commit on the Run page and section 18's
        // row about a checkout refused, and 784 from the 12.6 correction that brings the news labeller, its
        // eighteen: its catalogue and matrix rows, its two stores, section 14's step, section 17's five rows and
        // section 18's eight, and 788 from the 12.6 correction drawing the news on the pages, its four: the name
        // page's News row and the parts tonight's list, the Run page's research and spend and its count of what
        // waits gain, and 789 from the 12.5 correction counting the stepped plan's result on the risk its plan
        // stated, its one: section 18's row about a fill nearer the stop than the stop setting's floor, and 793
        // from the 12.5 correction that brings the ideas' run once phase 13 was finished, its four: section 17's
        // rows for the ideas' settings and their test, and section 18's rows for a run no idea passes and a market
        // series missing a session.
        Assert.Equal((550, 793), (predicted, actual));
    }

    // A sentence the scan reads as describing tonight's list chosen by a reason firing, the live rule before
    // phase 12, and the words that say a sentence is about the evenings before the switch, the reasons as
    // context, the gates choosing, or a candidate condition before its record crosses a look.
    static readonly Regex AReason = new(@"\b(fir(e|es|ed|ing)|reasons?|conditions?)\b", RegexOptions.IgnoreCase);
    static readonly Regex TheList = new(@"(tonight's list|on the list|the list)", RegexOptions.IgnoreCase);
    static readonly Regex Choosing = new(@"\b(appears?|is on|are on|reach(es)?|puts?|decides?|chooses?|selects?|listed when|a name is|so the name)\b", RegexOptions.IgnoreCase);
    static readonly Regex NotLive = new(@"(before the switch|before the swing filter|as context|reasons listed|chose tonight's list before|stopped choosing|evening the reasons|the reasons chose|swing filter|\bgates?\b|record has crossed|promot|candidate)", RegexOptions.IgnoreCase);

    internal static bool DescribesTheReasonsChoosing(string sentence) =>
        AReason.IsMatch(sentence) && TheList.IsMatch(sentence) && Choosing.IsMatch(sentence) && !NotLive.IsMatch(sentence);

    [Fact]
    public void NoSentenceDescribesAListChosenByAReasonFiringAsTheLiveOne()
    {
        var document = File.ReadAllText(Repository.Architecture);
        var body = document[document.IndexOf("<body", StringComparison.Ordinal)..];

        body = Regex.Replace(body, "<svg.*?</svg>", " ", RegexOptions.Singleline);
        body = Regex.Replace(body, "</(td|th|p|li|figcaption|div|h[1-4])>", " |. ");

        var text = System.Net.WebUtility.HtmlDecode(Regex.Replace(body, "<[^>]+>", " "));

        text = Regex.Replace(text, @"\((see|owes): [^)]*\)", " ");
        text = Regex.Replace(text, @"\s+", " ");

        var sentences = Regex.Split(text, @"(?<=[.;])\s+");

        Assert.True(sentences.Length > 1000, $"Read {sentences.Length} sentences, expected more than 1000.");
        Assert.DoesNotContain(sentences, DescribesTheReasonsChoosing);

        // The scan is shown to find what it looks for: section 8.1's sentence as it stood before the switch
        // is caught, and the sentence that replaced it is not.
        Assert.True(DescribesTheReasonsChoosing("Two reasons, so the name appears on tonight's list, and the list row shows both."));
        Assert.False(DescribesTheReasonsChoosing("Whether the name is on tonight's list is the swing filter's answer, and where it is, its row shows the two reasons beside the name as context."));
    }

    // The words phase 12 uses, each a row of section 3 whose meaning is one sentence: the words it added and
    // the four it restated.
    static readonly string[] PhaseTwelveWords =
    [
        "Swing filter", "Gate", "Breadth", "Relative strength", "Pullback, depth", "Dry-up", "Tight base, tightness", "Breakout",
        "Trigger, arrival", "Swing plan", "Exclusion", "Filter version", "Shape clock", "Event night, ordinary night", "Gate band",
        "Edge clock", "Swing family", "Near miss", "List rule", "Reward to risk", "Block", "Tonight's list", "Reason",
    ];

    [Fact]
    public void SectionThreeCarriesEveryWordPhaseTwelveUsesInOneSentence()
    {
        var architecture = File.ReadAllText(Repository.Architecture);
        var table = Assert.Single(ArchitectureTables.In(architecture), candidate => candidate.Heading == "3. Vocabulary");
        var meanings = table.Body
            .Where(row => row.Count > 1)
            .ToDictionary(row => row[0], row => row[1], StringComparer.Ordinal);

        foreach (var word in PhaseTwelveWords)
        {
            Assert.True(meanings.TryGetValue(word, out var meaning), $"Section 3 carries no row for '{word}'.");
            Assert.EndsWith(".", meaning, StringComparison.Ordinal);
            Assert.DoesNotMatch(@"\.\s+[A-Z]", meaning);
        }

        // The reader is shown to find what it looks for: a meaning of two sentences is caught.
        Assert.Matches(@"\.\s+[A-Z]", "One sentence. Another sentence.");
    }

    // Rows the document gained after the prediction, each one claim.
    static readonly string[] AddedAfterThePrediction =
    [
        CheckReach.Key(Scope.LimitsTable, "The three candidates' numbers"),
        CheckReach.Key(Scope.FailureTable, "A ticker the index feed stops listing"),
        CheckReach.Key(Scope.FailureTable, "The provider serves no year for a name the backfill asks for"),
        CheckReach.Key(Scope.LimitsTable, "Waiting on another writer"),
        CheckReach.Key("15.8 Universe", "Researched"),
        CheckReach.Key("15.9 Name", "Listing history"),
        CheckReach.Key("15.9 Name", "A pass as it runs"),
        CheckReach.Key("15.9 Name", "Sections left out"),
        CheckReach.Key("15.9 Name", "Contents"),
        CheckReach.Key("15.9 Name", "How far each band is"),
        CheckReach.Key("15.9 Name", "The case for and the case against"),
        CheckReach.Key("15.9 Name", "The risks as parts"),

        // The 5.8 correction that numbered tonight's list, whose row gains two parts: the rows'
        // places and the line counting them.
        CheckReach.Key("15.7 Tonight", "The list, each numbered by its place in that order"),
        CheckReach.Key("15.7 Tonight", "The list, a line above them stating how many are drawn of how many are listed"),

        // 9.2, the worker's half of the request store, which is a component of its own
        // rather than the runner's: the pass writes the research and this moves the
        // request beside it.
        CheckReach.Key(Scope.CatalogueTable, "Request drain"),
        CheckReach.Key(Scope.MatrixTable, "Request drain"),
        .. PhaseNineRows,
        .. PhaseTenRows,
        .. PhaseElevenRows,
        .. PhaseTwelveRows,
        .. PhaseThirteenRows,
        .. FixtureExpectations.StoreCopyRows,
        .. FixtureExpectations.MarketSwitchRows,
        .. Reading.ReadSurface.DrainStopRows,
        .. FixtureExpectations.FamilyReplayRows,
        .. FixtureExpectations.CompanyPullRows,
        .. HeavyweightRows,
        .. FixtureExpectations.ContextClaims,
        .. FixtureExpectations.HeavyweightSweepClaims,
        .. RegistrationRows,
        .. AfterPhaseFourteen,
    ];


    // Rows the document lost after the prediction. The provenance footer went at the 5.8
    // correction that stopped the page drawing a refused draft: every line of it restated
    // a date already stamped on the card it described, and that promise is now held there.
    static readonly string[] RemovedAfterThePrediction =
    [
        CheckReach.Key("15.9 Name", "Provenance footer, computed tonight"),
        CheckReach.Key("15.9 Name", "Provenance footer, fundamentals as of a filing date"),
        CheckReach.Key("15.9 Name", "Provenance footer, research as of the date it was written"),
    ];

    // 11.0's document pass predicted 421 claims and 421 PASS after 11.9, within 419 to 425, with none
    // out of scope. The actual is that prediction and every claim that moved from it, each named:
    // the name screen's three rows read as their parts where the prediction counted each as one, at
    // 11.6, 11.7 and 11.8; the peers' readings and the reaction record each arriving with a row of
    // their own in section 19.1's fixture table, which the range's high end named; and the claims
    // the operator's addendum of 2026-09-23 brought to 11.9 after the prediction was made, the run
    // page's region stating each reason's share against its target, read as its six parts, and
    // section 17's two targets and the event share.
    [Fact]
    public void ThePairElevenZeroPredictedIsCheckedAgainstTheActual()
    {
        const int Predicted = 421;

        var report = Report();

        string[] readAsParts =
        [
            CheckReach.Key("15.9 Name", "Peers"),
            CheckReach.Key("15.9 Name", "Earnings reactions"),
            CheckReach.Key("15.9 Name", "Dividend"),
        ];

        string[] fixtureRows =
        [
            CheckReach.Key(Scope.FixtureTable, "peers"),
            CheckReach.Key(Scope.FixtureTable, "reactions"),
        ];

        string[] addendum =
        [
            CheckReach.Key("15.10 Run", "Reasons against their targets, each reason's share of the index tonight"),
            CheckReach.Key("15.10 Run", "Reasons against their targets, its median share over the ordinary nights"),
            CheckReach.Key("15.10 Run", "Reasons against their targets, its target"),
            CheckReach.Key("15.10 Run", "Reasons against their targets, the share firing any reason with its median and its target"),
            CheckReach.Key("15.10 Run", "Reasons against their targets, the ordinary nights counted against the sixty the calibration waits on"),
            CheckReach.Key("15.10 Run", "Reasons against their targets, every event session marked with the reason that made it one"),
            CheckReach.Key(Scope.LimitsTable, "Reason share target"),
            CheckReach.Key(Scope.LimitsTable, "Any-reason share target"),
            CheckReach.Key(Scope.LimitsTable, "Event session share"),
        ];

        Assert.All([.. fixtureRows, .. addendum.Except(PhaseTwelveRemoved)], key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        // A row's parts are counted as they stood at phase 11: those it states now that phase 12 and phase 18 did not add,
        // and those phase 12 and the rows after phase 17's report took out of it.
        var expected = Predicted
            + readAsParts.Sum(key =>
                Scope.ElementsOf(key).Count(element => !PhaseTwelveRows.Contains(key + ", " + element) && !PhaseEighteenRows.Contains(key + ", " + element))
                + TakenOutAfterPhaseTwelve.Count(taken => taken.StartsWith(key + ", ", StringComparison.Ordinal))
                + TakenOutAfterPhaseSeventeen.Count(taken => taken.StartsWith(key + ", ", StringComparison.Ordinal))
                - 1)
            + fixtureRows.Length
            + addendum.Length;

        // Phase 12's rows came after the phase this pair is about, each named where it was added, and
        // the rows it took out are named too, 11.9's region among them.
        // And phase 13's after phase 12's, the ones its record does not yet reach out of scope, and the store's
        // copy's, the market switches', a drain's stop's, 14.1's replay's, 14.2's pulls', 14.3's heavyweights', 14.4's
        // context checks', 14.5's heavyweights' sweep's and 14.6's registrations' after phase 13's report, and those after
        // phase 14's.
        var now = expected + PhaseTwelveRows.Length - PhaseTwelveRemoved.Length - TakenOutAfterPhaseTwelve.Length + PhaseThirteenRows.Length + FixtureExpectations.StoreCopyRows.Length + FixtureExpectations.MarketSwitchRows.Length + Reading.ReadSurface.DrainStopRows.Length + FixtureExpectations.FamilyReplayRows.Length + FixtureExpectations.CompanyPullRows.Length + HeavyweightRows.Length + FixtureExpectations.ContextClaims.Length + FixtureExpectations.HeavyweightSweepClaims.Length + RegistrationRows.Length + AfterPhaseFourteen.Length - TakenOutAfterPhaseSeventeen.Length;
        var pending = PhaseThirteenPending(report);

        Assert.All(PhaseTwelveRemoved, key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
        Assert.All(TakenOutAfterPhaseTwelve, key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        Assert.All(PhaseTwelveRows.Except(TakenOutAfterPhaseSeventeen), key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        Assert.Equal(
            (now, pending, 0, now - pending),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));

        // Stated, so a claim added or lost without being named here moves this rather than the sum.
        Assert.Equal(457, expected);
    }

    [Fact]
    public void ThePairEightZeroPredictedIsCheckedAgainstTheActual()
    {
        // The verdicts the corpus declares; whether each PASS held in a run is the phase report's figure.
        var report = Report();

        // A part a row gained after the prediction is counted once, among the rows added after it, and not
        // again as one of the parts the prediction read as one claim.
        var expected = PredictedClaims
            + ReadAsItsParts.Sum(key => Scope.ElementsOf(key).Count(element => !AddedAfterThePrediction.Contains(key + ", " + element)) - 1)
            + AddedAfterThePrediction.Length
            - RemovedAfterThePrediction.Length
            - PhaseTwelveRemoved.Length
            - TakenOutAfterPhaseTwelve.Length
            - TakenOutAfterPhaseSeventeen.Length;

        Assert.All(AddedAfterThePrediction.Except([.. PhaseTwelveRemoved, .. TakenOutAfterPhaseTwelve, .. TakenOutAfterPhaseSeventeen]), key => Assert.Contains(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));
        Assert.All([.. RemovedAfterThePrediction, .. PhaseTwelveRemoved, .. TakenOutAfterPhaseTwelve, .. TakenOutAfterPhaseSeventeen], key => Assert.DoesNotContain(report.Claims, claim => CheckReach.Key(claim.Table, claim.Subject) == key));

        // Out of scope was zero while phase 8 was the last phase. Phase 9's rows are
        // placed at checkpoints the record does not carry, so each reads as out of scope
        // and none of them passes, which is what the pass figure is short by. Phase 11's
        // are the same, from the document pass that wrote them to the checkpoint that
        // draws each.
        var outOfScope = PredictedOutOfScope
            + PhaseNineRows.Length - PhaseNineDrawn.Length
            + PhaseElevenRows.Length - PhaseElevenDrawn.Length
            + PhaseThirteenPending(report);

        Assert.All(PhaseNineDrawn, key => Assert.Contains(PhaseNineRows, row => row == key));
        Assert.All(PhaseElevenDrawn, key => Assert.Contains(PhaseElevenRows, row => row == key));

        Assert.Equal(
            (expected, outOfScope, 0, expected - outOfScope),
            (report.Claims.Count, report.Count(Verdict.OutOfScope), report.Count(Verdict.Unexamined), report.Count(Verdict.Pass)));
    }
}
