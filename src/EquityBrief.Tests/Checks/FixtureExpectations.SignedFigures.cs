using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// A figure written with its sign: one helper writes it, a figure rounding to nought carries no sign, every other figure reads as a
// format of two sections wrote it, and no format of two sections stands in the shipped source to double a sign again. What a page
// draws of a sentence stored before then is the nought it stands for.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public partial class FixtureExpectations
{
    // A format of two sections whose second carries a sign, as a literal or in an interpolation; one of three says how its nought
    // reads and is none.
    static readonly Regex TwoSections = new(@"(?<=["":])[-+$£€#0.,%' ]*[#0][-+$£€#0.,%' ]*;[-(][-+$£€#0.,%'() ]*[#0][-+$£€#0.,%'() ]*(?=[""}])", RegexOptions.CultureInvariant);

    static string[] TwoSectionFormats(string source) =>
        [.. TwoSections.Matches(SourceStatements.WithoutComments(source)).Select(format => format.Value)];

    [Fact]
    public void NoFormatOfTwoSignedSectionsStandsInTheShippedSource()
    {
        // Each shape a format is written in is found, and one of three sections is not.
        Assert.Equal(["+0.000;-0.000"], TwoSectionFormats("$\"{held:+0.000;-0.000} risks\""));
        Assert.Equal(["+0.00%;-0.00%"], TwoSectionFormats("made.ToString(\"+0.00%;-0.00%\", Invariant)"));
        Assert.Equal(["0.00;-0.00"], TwoSectionFormats("value.ToString(\"0.00;-0.00\", Invariant)"));
        Assert.Equal(["+$#,##0.00;-$#,##0.00"], TwoSectionFormats("$\"{sum:+$#,##0.00;-$#,##0.00}\""));
        Assert.Empty(TwoSectionFormats("$\"{held:+0.000;-0.000;0.000} risks\" + share.ToString(\"#,##0.0;-#,##0.0;0.0\", Invariant)"));

        var files = Repository.SourceFiles().Where(file => !file.Contains("EquityBrief.Tests", StringComparison.Ordinal)).ToArray();

        Assert.True(files.Length >= 400, $"Read {files.Length} shipped source files, expected at least 400.");

        // The ridge score's source is its version's pin, so its three formats stand and its words are read as the pages read them
        // before they are stored.
        Assert.Equal(
            ["RidgeScore.cs: +0.000;-0.000", "RidgeScore.cs: +0.00;-0.00", "RidgeScore.cs: +0.00;-0.00"],
            files.SelectMany(file => TwoSectionFormats(File.ReadAllText(file)).Select(format => Path.GetFileName(file) + ": " + format)).Order(StringComparer.Ordinal));

        var model = new EquityBrief.Core.Loop.RidgeModel([0, 1, 2], [0, 0, 0], [1, 1, 1], [0.5, -0.25, -0.0004], [], 0, 400, -3, 3, new Dictionary<string, IReadOnlyList<double>>());
        var score = new EquityBrief.Worker.Loop.FittedScore("breakout", 2026, new DateOnly(2021, 1, 4), new DateOnly(2026, 1, 2), model);

        Assert.Contains("lower (-+0.000)", EquityBrief.Core.Loop.RidgeScore.Words(model), StringComparison.Ordinal);
        Assert.Contains("lower (0.000)", score.Words, StringComparison.Ordinal);
        Assert.Equal(EquityBrief.Core.Loop.RidgeScore.Words(model).Replace("-+", string.Empty, StringComparison.Ordinal), score.Words);
    }

    [Fact]
    public void ASignedFigureRoundingToNoughtCarriesNoSignAndEveryOtherReadsAsItDid()
    {
        foreach (var places in new[] { "0.0", "0.00", "0.000", "0.##", "0.00%" })
        {
            string Before(double value) => value.ToString("+" + places + ";-" + places, CultureInfo.InvariantCulture);

            foreach (var value in new[] { 1503.95, 36.0, 2.5, 0.05, 0.0105, -0.0105, -0.05, -2.5, -223.27, 12345.678, -12345.678 })
            {
                var shown = SignedFigure.Of(value, places);

                if (shown.Any(digit => digit is >= '1' and <= '9'))
                {
                    Assert.Equal(Before(value), shown);
                    Assert.Equal(shown, SignedFigure.Of((decimal)value, places));
                }
            }

            foreach (var nought in new[] { 0, -0.0, 0.00000004, -0.00000004 })
            {
                Assert.Equal(0.0.ToString(places, CultureInfo.InvariantCulture), SignedFigure.Of(nought, places));
            }
        }

        // What a format of two sections wrote of a small loss, and of a figure never read.
        Assert.Equal("-+0.000", (-0.0004).ToString("+0.000;-0.000", CultureInfo.InvariantCulture));
        Assert.Equal(("0.000", "-0.001", string.Empty), (SignedFigure.Of(-0.0004, "0.000"), SignedFigure.Of(-0.0006, "0.000"), SignedFigure.Of((double?)null, "0.000")));
    }

    [Fact]
    public void ADoubledSignBeforeANoughtIsReadAsTheNoughtAndOneBeforeAnyOtherFigureStands()
    {
        Assert.Equal("at 0.000 risks against 0.00.", SignedFigure.AsRead("at -+0.000 risks against -+0.00."));
        Assert.Equal("-+0.001 and -+0.0010 and -+1.5 and +0.000 and -0.02", SignedFigure.AsRead("-+0.001 and -+0.0010 and -+1.5 and +0.000 and -0.02"));

        // As the Loop, Paper trading and the Ledger draw it, in a sentence, in a cell of its own and under the revision words alone;
        // a filer's own words and an attribute stand as stored.
        Assert.Equal("<p data-finding=\"-+0.000\">the top fifth&#39;s 40 at $0.000 per $1 risked</p><td>0.000</td>", ReaderText.Page("<p data-finding=\"-+0.000\">the top fifth&#39;s 40 at -+0.000 risks</p><td>-+0.000</td>"));
        Assert.Equal("<p>0.00% a month</p>", ReaderText.Revisions("<p>-+0.00% a month</p>"));
        Assert.Equal("<p " + ReaderText.AsFiled + ">-+0.000 as filed</p>", ReaderText.Page("<p " + ReaderText.AsFiled + ">-+0.000 as filed</p>"));
        Assert.Equal("<p>-+$1.500 per $1 risked</p>", ReaderText.Page("<p>-+1.500 risks</p>"));

        // A run's line on the Run page.
        Assert.Equal("a spread of 0.0000", MarkRenderer.PlainDetail("a spread of -+0.0000"));
    }
}
