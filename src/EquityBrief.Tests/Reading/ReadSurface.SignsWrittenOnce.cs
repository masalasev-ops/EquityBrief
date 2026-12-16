using System.Text.RegularExpressions;
using EquityBrief.Core;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A sign before dollars is written by two functions, the one that writes a signed figure and the one that reads money in its
// scale, and by no other line of the shipped source, so a nought drawn with a sign cannot come back at a place nobody read.
// see: A sign before dollars is written by the one signed-figure function or the one scaled-money function and by no other line of the source
public partial class ReadSurface
{
    // A sign standing straight before a dollar sign in a string, and not a pattern's end.
    static readonly Regex SignBeforeDollars = new(@"(?<![\w)\]*}?])[-+−]\$(?!"")", RegexOptions.CultureInvariant);

    // A sign chosen by a value's own sign, written as a string of its own.
    static readonly Regex SignChosen = new("\\? *\"[-+−]\" *: *(?:string\\.Empty|\"\"|\"[-+−]\"|[^\"\\n]{1,40}\\? *\"[-+−]\")", RegexOptions.CultureInvariant);

    static int SignsBeforeDollars(string source) => SignBeforeDollars.Matches(SourceStatements.WithoutComments(source)).Count;

    static int SignsChosen(string source) => SignChosen.Matches(SourceStatements.WithoutComments(source)).Count;

    [Fact]
    public void ASignBeforeDollarsIsWrittenInTwoPlacesAndByNoOtherLineOfTheSource()
    {
        var sources = Repository.SourceFiles()
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file)))
            .ToArray();

        Assert.True(sources.Length > 500, $"only {sources.Length} sources were read");

        // The one literal is the stored sentence's nought the signed-figure function reads back.
        Assert.Equal(["SignedFigure.cs"], sources.Where(source => SignsBeforeDollars(source.Text) > 0).Select(source => source.Name));

        // Every sign chosen by hand, each read: the page's figures' own, a price's change and a correlation beside it, a share in
        // per cent, and a change the model's facts state in per cent. None stands before dollars.
        Assert.Equal(
            [("Directions.cs", 2), ("Figures.cs", 5), ("HomeSince.cs", 1), ("JudgeFacts.cs", 1), ("MarkRenderer.Chart.cs", 2), ("MarkRenderer.Ledger.cs", 1), ("NameScreen.cs", 1)],
            sources.Select(source => (source.Name, Signs: SignsChosen(source.Text))).Where(source => source.Signs > 0).OrderBy(source => source.Name, StringComparer.Ordinal));
    }

    [Fact]
    public void TheReaderOfSignsFindsEachFormAndLeavesAPatternsEndAndACommentAlone()
    {
        Assert.Equal((1, 1), (SignsBeforeDollars("var line = $\"lost -${sum:0.00}\";"), SignsBeforeDollars("const string Cents = \"+$0.00;-$0.00\";") - 1));
        Assert.Equal(0, SignsBeforeDollars("// a loss reads -$0.40\nstatic Regex End = new(@\"^\\w+$\"); static Regex Any = new(\"(?:a|b)*$\");"));
        Assert.Equal((1, 1), (SignsChosen("(value > 0 ? \"+\" : string.Empty) + Money(value)"), SignsChosen("{(amount > 0 ? \"+\" : amount < 0 ? \"-\" : string.Empty)}{drawn}")));
        Assert.Equal(0, SignsChosen("var mark = held ? \"-held\" : string.Empty; // up ? \"+\" : \"-\""));
    }

    // A sale worth nothing, a random pick's mean of -0.004 a dollar risked and a surprise that rounds to nothing are each a nought
    // with no sign, and a figure beside them keeps its own.
    [Fact]
    public void AnAmountThatReadsAsNoughtCarriesNoSignWhereverItIsWritten()
    {
        Assert.Equal(("$0", "-$96,200", "+$1.2M"), (Figures.SignedMoney(0m), Figures.SignedMoney(-96_200m), Figures.SignedMoney(1_200_000m)));
        Assert.Equal(("$0", "$0", "$0", "-$1"), (Figures.SignedMoney(-0.4m), Figures.SignedMoney(0.4m), Figures.Money(-0.4m), Figures.Money(-0.6m)));
        Assert.Equal("$0.00", SignedFigure.Of(-0.004, SignedFigure.Cents));
        Assert.Equal(("$0.00", "-$0.41", "+$0.41", "$0.00"), (Figures.Signed(-0.004m, "$0.00"), Figures.Signed(-0.41m, "$0.41"), Figures.Signed(0.41m, "$0.41"), Figures.Signed(0m, "$0.00")));
    }
}
