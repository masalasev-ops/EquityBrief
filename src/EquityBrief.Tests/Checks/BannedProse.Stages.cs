using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Tests.Checks;

// banned-prose, a stage's number in the code. A comment says what the code does now, and the number of the stage that wrote it says
// nothing of that. The comments of every source and script that name a stage of the plan or a phase by its number are counted, and
// the count only falls: the ones that stood as the rule was first held stay until someone rewords them, and none is added.
public partial class BannedProse
{
    // The comments that name one, among them the few whose figure is written as a stage's number is. A smaller count found is written
    // here in the change that made it smaller.
    const int NamingAStage = 6454;

    internal sealed record StageNamed(string File, int Line, string Stage, string Said)
    {
        // Where it stands among the plan's stages, a phase before its own first.
        public (int Phase, int Stage, string Letter) Place =>
            Stage.Split('.') is [var phase, var rest]
                ? (Whole(phase), Whole(rest.TrimEnd([.. "abcdefghijklmnopqrstuvwxyz"])), rest.TrimStart([.. "0123456789"]))
                : (Whole(Stage), -1, string.Empty);

        static int Whole(string digits) => int.Parse(digits, CultureInfo.InvariantCulture);
    }

    static readonly Regex SourceComment = new(@"(?:^|\s)//\s?(?<said>.+)$", RegexOptions.CultureInvariant);

    static readonly Regex ScriptComment = new(@"(?:^|\s)#\s?(?<said>.+)$", RegexOptions.CultureInvariant);

    // A number standing by itself, no price, per cent, part of a longer number or of a name; and a phase by its number.
    static readonly Regex Numbered = new(
        @"(?<![\w$.,:+/#-])(?<stage>\d{1,2}\.\d{1,2}[a-z]?)(?![\w%]|[.,]\d)|\b[Pp]hases? (?<stage>\d{1,2})\b",
        RegexOptions.CultureInvariant);

    static readonly Regex StageHeading = new(@"^### (\d+\.\d+[a-z]?)\b", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static IReadOnlyList<StageNamed> StagesNamed(string file, string text, bool script, IReadOnlySet<string> stages) =>
    [
        .. text.Split('\n').SelectMany((line, at) =>
            (script ? ScriptComment : SourceComment).Match(line) is { Success: true } comment
            && Numbered.Matches(comment.Groups["said"].Value).Select(named => named.Groups["stage"].Value).FirstOrDefault(named => !named.Contains('.') || stages.Contains(named)) is { } stage
                ? [new StageNamed(file, at + 1, stage, comment.Groups["said"].Value.Trim())]
                : Array.Empty<StageNamed>()),
    ];

    static bool IsAScript(string file) =>
        Path.GetRelativePath(Repository.Root, file).Replace('\\', '/').StartsWith("tools/", StringComparison.Ordinal) && Path.GetExtension(file) is "" or ".ps1" or ".sh";

    [Fact]
    public void NoCommentIsAddedToTheCodeThatNamesAStageOrAPhase()
    {
        var stages = StageHeading.Matches(Corpus.Read("docs/BUILD_PLAN.md")).Select(heading => heading.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var sources = Repository.SourceFiles();
        var scripts = Repository.TrackedFiles().Where(IsAScript).ToArray();

        Assert.True(stages.Count >= 300, $"Read {stages.Count} stages off the plan, expected at least 300.");
        Assert.True(sources.Count >= 1000, $"Read {sources.Count} sources, expected at least 1,000.");
        Assert.True(scripts.Length >= 40, $"Read {scripts.Length} scripts, expected at least 40.");

        StageNamed[] named =
        [
            .. sources.SelectMany(file => StagesNamed(Path.GetRelativePath(Repository.Root, file), File.ReadAllText(file), script: false, stages)),
            .. scripts.SelectMany(file => StagesNamed(Path.GetRelativePath(Repository.Root, file), File.ReadAllText(file), script: true, stages)),
        ];

        Assert.True(
            named.Length == NamingAStage,
            $"{named.Length} comments in the code name a stage or a phase, where {NamingAStage} did. One added says what the code does now instead; where some were reworded, the count here falls with them. The newest stages named: "
                + string.Join(" | ", named.OrderByDescending(one => one.Place).Take(8).Select(one => $"{one.File}:{one.Line} \"{one.Said}\"")));
    }

    [Fact]
    public void ACommentNamingAStageOrAPhaseIsFoundWhereverItIsPlantedAndAFigureIsNot()
    {
        // Numbers no plan holds, so what is planted names no stage of this one.
        HashSet<string> stages = new(["91.4", "97.2d"], StringComparer.Ordinal);

        const string Planted = "// From 97.2d the filings a sale is told from.\nvar rows = 3;\t// the count at 91.4\n// What the review of phase 96 found.\n";
        const string Figures = "// Bought at $97.20 and sold 91.4% higher, 97.2 typical days on.\nvar link = \"http://91.4\";\nvar stage = \"97.2d\";\n// A lead of 191.4, 91.45 and 1.91.4.\n";

        Assert.Equal([(1, "97.2d"), (2, "91.4"), (3, "96")], StagesNamed("Planted.cs", Planted, script: false, stages).Select(one => (one.Line, one.Stage)));
        Assert.Empty(StagesNamed("Figures.cs", Figures, script: false, stages));
        Assert.Equal([(1, "91.4")], StagesNamed("planted", "# At 91.4 the store is dropped.\n// 97.2d\n", script: true, stages).Select(one => (one.Line, one.Stage)));
        Assert.Equal(["97.2d", "96", "91.4"], StagesNamed("Planted.cs", Planted, script: false, stages).OrderByDescending(one => one.Place).Select(one => one.Stage));
    }
}
