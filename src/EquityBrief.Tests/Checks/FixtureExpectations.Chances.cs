using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, 26.4: a chance of luck said as about 1 in so many beside the odds it needs and placed on one small scale,
// worked by hand for a chance that meets the odds it needs, one that does not and one too small to state; every page drawing a
// chance drawing it through the one piece; and the sweep finding a chance drawn as a decimal.
// see: Every chance is drawn as about 1 in N beside the odds it needs
public partial class FixtureExpectations
{
    // The scale runs from one in one at 4 to one in ten thousand at 92, so a tenfold is 22 and the odds a change needs, 0.05 over
    // twelve runs a year or one in 240, stand at 4 + 22 x log10(240) = 4 + 22 x 2.38021 = 56.36.
    const string NeedsLine = "<line class=\"ch-needs\" x1=\"56.36\" y1=\"0\" x2=\"56.36\" y2=\"12\"></line>";

    [Fact]
    public void AChanceMeetingTheOddsItNeedsReadsAndStandsPastThemWorkedByHand()
    {
        // One in four hundred, rarer than one in 240: 4 + 22 x log10(400) = 4 + 22 x 2.60206 = 61.25.
        var drawn = ChanceMark.Draw(0.0025, LoopGate.Bar);

        Assert.Equal("about 1 in 400, needs about 1 in 240", ChanceWords.Said(0.0025, LoopGate.Bar));
        Assert.Equal("about 1 in 400, and it needs about 1 in 240", ChanceWords.Told(0.0025, LoopGate.Bar));
        Assert.Contains("data-chance=\"0.0025\"", drawn, StringComparison.Ordinal);
        Assert.Contains("data-met=\"1\"", drawn, StringComparison.Ordinal);
        Assert.Contains(NeedsLine, drawn, StringComparison.Ordinal);
        Assert.Contains("<circle class=\"ch-dot met\" cx=\"61.25\" cy=\"6\" r=\"4\"></circle>", drawn, StringComparison.Ordinal);
        Assert.Contains("<span class=\"chance-said\">about 1 in 400, needs about 1 in 240</span>", drawn, StringComparison.Ordinal);

        // At the odds themselves it meets them, and reads as them.
        Assert.True(ChanceWords.Meets(LoopGate.Bar, LoopGate.Bar));
        Assert.Equal("about 1 in 240, needs about 1 in 240", ChanceWords.Said(LoopGate.Bar, LoopGate.Bar));
    }

    [Fact]
    public void AChanceShortOfTheOddsItNeedsReadsAndStandsShortOfThemWorkedByHand()
    {
        // One in twelve: 4 + 22 x log10(12) = 4 + 22 x 1.07918 = 27.74.
        var drawn = ChanceMark.Draw(1.0 / 12, LoopGate.Bar);

        Assert.Equal("about 1 in 12, needs about 1 in 240", ChanceWords.Said(1.0 / 12, LoopGate.Bar));
        Assert.Contains("data-met=\"0\"", drawn, StringComparison.Ordinal);
        Assert.Contains(NeedsLine, drawn, StringComparison.Ordinal);
        Assert.Contains("<circle class=\"ch-dot unmet\" cx=\"27.74\" cy=\"6\" r=\"4\"></circle>", drawn, StringComparison.Ordinal);

        // One in 239.8 rounds to the 240 it needs and falls short of it, so it reads 239; one in 239.6 and the odds it needs at
        // one in 239.8 both round to 240, and it reads as short of them too. With no odds beside it, it rounds as any figure does.
        Assert.Equal("about 1 in 239, needs about 1 in 240", ChanceWords.Said(1 / 239.8, LoopGate.Bar));
        Assert.Equal("about 1 in 239, needs about 1 in 240", ChanceWords.Said(1 / 239.6, 1 / 239.8));
        Assert.Equal("about 1 in 240", ChanceWords.Odds(1 / 239.8));

        // Even and worse: one in 1.43 is more likely than not, and the one in two itself is said.
        Assert.Equal("more than 1 in 2, needs about 1 in 240", ChanceWords.Said(0.7, LoopGate.Bar));
        Assert.Equal("more than 1 in 2", ChanceWords.Odds(1));
        Assert.Equal("about 1 in 2", ChanceWords.Odds(0.5));
        Assert.Contains("cx=\"4\"", ChanceMark.Draw(1, LoopGate.Bar), StringComparison.Ordinal);
    }

    [Fact]
    public void AChanceTooSmallToStateReadsAsUnderTheRarestAndStandsAtTheScalesEnd()
    {
        // Four in a million is one in 250,000, rarer than the one in 100,000 any page states; one in 100,000 itself is stated.
        Assert.Equal("under 1 in 100,000, needs about 1 in 240", ChanceWords.Said(0.000004, LoopGate.Bar));
        Assert.Equal("under 1 in 100,000", ChanceWords.Odds(0));
        Assert.Equal("about 1 in 50,000", ChanceWords.Odds(0.00002));
        Assert.Equal("about 1 in 100,000", ChanceWords.Odds(0.00001));

        // The scale's end is one in ten thousand, 4 + 22 x 4 = 92, where every rarer chance stands.
        Assert.All(
            (double[])[0.0001, 0.000004, 0],
            chance => Assert.Contains("<circle class=\"ch-dot met\" cx=\"92\" cy=\"6\" r=\"4\"></circle>", ChanceMark.Draw(chance, LoopGate.Bar), StringComparison.Ordinal));

        // A chance nothing measured is said so, its scale drawn with the odds it needs and no dot.
        var none = ChanceMark.Draw(null, LoopGate.Bar);

        Assert.Contains("<span class=\"chance\" data-chance=\"none\"", none, StringComparison.Ordinal);
        Assert.Contains("<span class=\"chance-said\">not measured, needs about 1 in 240</span>", none, StringComparison.Ordinal);
        Assert.Contains(NeedsLine, none, StringComparison.Ordinal);
        Assert.DoesNotContain("ch-dot", none, StringComparison.Ordinal);
        Assert.DoesNotContain("data-met", none, StringComparison.Ordinal);

        // A set level is no measured chance and is said without the word about.
        Assert.Equal("1 in 20", ChanceWords.Level(0.05));
    }

    [Fact]
    public void ARulesScorecardDrawsItsThreeZonesOnTheSameScaleWorkedByHand()
    {
        // On the wide scale, 300 across, the level of one in twenty stands at 75 x log10(20) = 97.58 and the odds of one in 240 at
        // 75 x 2.38021 = 178.52, two left between each pair of zones; one in 54 at 75 x log10(54) = 75 x 1.73239 = 129.93.
        var drawn = ChanceMark.Zoned(PaperAccount.Luck(1.0 / 54));

        Assert.Contains("data-met=\"0\"", drawn, StringComparison.Ordinal);
        Assert.Contains("<rect class=\"ls-easily\" x=\"0\" y=\"7\" width=\"95.58\"", drawn, StringComparison.Ordinal);
        Assert.Contains("<rect class=\"ls-maybe\" x=\"97.58\" y=\"7\" width=\"78.94\"", drawn, StringComparison.Ordinal);
        Assert.Contains("<rect class=\"ls-real\" x=\"178.52\" y=\"7\" width=\"121.48\"", drawn, StringComparison.Ordinal);
        Assert.Contains("<circle class=\"ls-mark\" cx=\"129.93\" cy=\"12\" r=\"7\"></circle>", drawn, StringComparison.Ordinal);
        Assert.Equal([PaperAccount.EasilyLuck, PaperAccount.MaybeLuck, PaperAccount.Real], Regex.Matches(drawn, "<text class=\"ls-word\"[^>]*>([^<]+)</text>").Select(word => word.Groups[1].Value));
    }

    [Fact]
    public void AChanceDrawnAsADecimalIsFoundByTheSweepAndAResultBesideTheWordLuckIsNot()
    {
        static IReadOnlyList<string> Found(string text) => [.. SiteSweep.WordsApart($"<p>{WebUtility.HtmlEncode(text)}</p>").Where(one => one.Kind == SiteSweepResult.Chances).Select(one => one.Words)];

        // Each form a page has drawn a chance in.
        Assert.All(
            (string[])
            [
                "p 0.0561, better in 3 of 4 years",
                "an adjusted p of 0.8635 against the bar of 0.0042",
                "Could this be luck: a chance of 0.1752 over 19 runs of 63 trading days",
                "the tester put its search's chance of being luck at 0.3736",
                "on an exact one-sided p of 0.0189",
                "its looks read at a level of 0.0063",
                "the sign-flip figure is 0.031",
            ],
            text => Assert.Single(Found(text)));

        // A result in points beside the word luck, a count of passes, a ticker of one letter and the words every page now says.
        Assert.All(
            (string[])
            [
                "Likely luck, 0.00 points in all. Failed: 1 of 4",
                "a total of +3.06 points against 0.00 points",
                "these holdings would have made 0.00 points a month against 0.00 as they trade now, since 1 Dec 2026",
                "Judged on the three indexes together, luck alone would bring about 0.35 passes a year across the 7 strategies",
                "P: 0.6 typical days to support",
                "about 1 in 12, needs about 1 in 240",
                "more than 1 in 2, and it needs about 1 in 240 to count as real",
            ],
            text => Assert.Empty(Found(text)));

        // What someone else wrote is theirs, and a chance a finding quotes is drawn on Run as the page drew it and found on none.
        Assert.DoesNotContain(
            SiteSweep.WordsApart($"<div class=\"written-section\"><p>The trial reported a p-value of 0.03.</p></div><p{ReaderText.AsFiledMark}>a p of 0.04</p>"),
            one => one.Kind == SiteSweepResult.Chances);

        var card = PageWords.Sent(MarkRenderer.SweepCard([new SiteSweepResult(new DateOnly(2026, 12, 4), new DateTimeOffset(2026, 12, 5, 5, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1204, 31877, [new("The improvement loop (#/loop)", "S&P 400", string.Empty, SiteSweepResult.Chances, "it draws \"p 0.0561\", a chance as a figure")])]));

        Assert.Contains("p 0.0561", card, StringComparison.Ordinal);
        Assert.DoesNotContain(SiteSweep.WordsApart(card), one => one.Kind == SiteSweepResult.Chances);
    }

    // No page's code words a chance, or writes one's decimal into words, itself: each is said through ChanceWords and drawn by
    // ChanceMark, whose files alone hold the words.
    [Fact]
    public void NoFileThatDrawsAPageWordsAChanceItself()
    {
        string[] own = ["ChanceWords.cs", "ChanceMark.cs", "SiteSweep.Words.cs"];
        string[] drawing = ["src/EquityBrief.Core", "src/EquityBrief.Web", "src/EquityBrief.Api"];
        Regex worded = new(@"""[^""]*\b(?:about|under|over) 1 in (?:\d|\{)|\btimes? in 100\b|\badjusted p \{|\bp \{[^}]*0\.0000");
        var files = drawing
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine([Repository.Root, .. folder.Split('/')]), "*.cs", SearchOption.AllDirectories))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj") && !own.Contains(Path.GetFileName(file)))
            .ToArray();

        Assert.True(files.Length > 300, $"Only {files.Length} files were read.");
        Assert.Empty(files.SelectMany(file => File.ReadLines(file)
            .Select((line, at) => (Line: line.TrimStart(), At: at + 1))
            .Where(one => !one.Line.StartsWith("//", StringComparison.Ordinal) && worded.IsMatch(one.Line))
            .Select(one => $"{Path.GetFileName(file)}:{one.At} {one.Line}")));
    }
}
