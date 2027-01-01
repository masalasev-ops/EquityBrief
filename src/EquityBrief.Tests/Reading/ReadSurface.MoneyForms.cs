using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Moves;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Report;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// What the sweep of every page found after the one form of each figure was put, each worked by hand: a price of a thousand dollars or more that
// a sentence says bare is given its sign and its thousands commas, "7 shares at 1305.96" read "7 shares at $1,305.96"; an
// index's level is in points and keeps no dollar sign; a figure of nought keeps no loss's sign, "-$0.00" and "-0%" read "$0.00"
// and "0%", where "-$0.001" and "-0.5%" stand; an insider's price is drawn with its sign; a print missing its estimate by less
// than half a cent is in line, "$0.00" to the cent; and the long view's scale reads "$1,000".
// see: Every date and price on a page reads in one form, put there as the page is sent
// see: A signed figure that rounds to nought is written with no sign and the sweep fails a page drawing a signed nought in dollars
public partial class ReadSurface
{
    [Fact]
    public void APriceOfAThousandOrMoreTakesItsCommasAndAnIndexLevelAndANoughtTakeNoSign()
    {
        Assert.Equal("On the example account: 7 shares at $1,305.96, a position of $9,141.71", MoneyWords.Read("On the example account: 7 shares at 1305.96, a position of $9,141.71"));
        Assert.Equal("the stop at $48.00", MoneyWords.Read("the stop at 48.00"));

        const string Index = "the index closed 6893.46 at or below the average of its 200 closes to the night, 6801.2";

        Assert.Equal(Index, MoneyWords.Read(Index));

        Assert.Equal("Missed $0.00 and 0% against it, then -$0.001, -0.5% and -$0.25", MoneyWords.Read("Missed -$0.00 and -0% against it, then -$0.001, -0.5% and -$0.25"));

        foreach (var wrong in new[] { "-0%", "-0.0%", "−$0", "-$0.00" })
        {
            Assert.Contains("a nought with a loss's sign", Assert.Single(SiteSweep.Leftovers($"<td>{wrong} against it</td>")), StringComparison.Ordinal);
        }

        Assert.Empty(SiteSweep.Leftovers("<td>0%, -0.5%, -$0.001 and a fall of -0 points</td>"));

        // A unit the page's step cannot put, the figure carrying its sign already, is found as a unit written out.
        Assert.Contains(SiteSweep.WordsApart("<p>It cost $5 dollars a share</p>"), found => found.Words.EndsWith("a figure with its unit written out", StringComparison.Ordinal));
        Assert.DoesNotContain(SiteSweep.WordsApart("<p>It cost $5 a share</p>"), found => found.Words.EndsWith("a figure with its unit written out", StringComparison.Ordinal));
    }

    // A result counted in R is found on any page, and a resistance a chart labels so is none. A revision's reason quoting the decision,
    // the entry or the approval it came from by its heading is found too, each as the store holds it, and the words alone are none.
    [Fact]
    public void ThePageCheckFindsAResultInRAndTheRecordQuotedByItsHeading()
    {
        static string[] Found(string text) => [.. SiteSweep.WordsApart($"<p>{WebUtility.HtmlEncode(text)}</p>").Where(one => one.Kind == SiteSweepResult.Words).Select(one => one.Words)];

        Assert.All(["made +0.10 R", "made -2 R after costs", "+0.15R"], said => Assert.EndsWith("a result in R, which every page says as dollars for each $1 risked", Assert.Single(Found(said)), StringComparison.Ordinal));
        Assert.All(["2.5 R", "+$0.10", "up +5 Ratings"], said => Assert.Empty(Found(said)));

        Assert.All(
            [RevisionReasons.Decision("The news stops a buy"), RevisionReasons.Entry("The second restart"), RevisionReasons.Approval("a wider stop", "S&P 400", "Dec 2026")],
            said => Assert.EndsWith("the build's own record quoted by its heading", Assert.Single(Found("From " + said + ".")), StringComparison.Ordinal));
        Assert.Empty(Found("Your decision is kept, and the entry price is the one it paid."));
    }

    // A price said after the day it was paid or closed on takes its sign as one said straight after its own word does.
    [Fact]
    public void APriceSaidAfterTheDayItWasPaidOrClosedOnTakesItsSign()
    {
        Assert.Equal("The trade below was bought on 25 Nov at $631.00 and sells by its own stop.", MoneyWords.Read("The trade below was bought on 25 Nov at 631.00 and sells by its own stop."));
        Assert.Equal("Bounce in an uptrend bought it on 25 Nov 2026 at $1,631.00 and still holds it.", MoneyWords.Read("Bounce in an uptrend bought it on 25 Nov 2026 at 1631.00 and still holds it."));
        Assert.Equal("Its reward against the risk from the close of 10 Nov of $259.44.", MoneyWords.Read("Its reward against the risk from the close of 10 Nov of 259.44."));
        Assert.Equal("It was bought on 25 Nov and made 1.25 times its risk.", MoneyWords.Read("It was bought on 25 Nov and made 1.25 times its risk."));
    }

    // Two lines of one card stand in two marks with nothing between them, so the second is read as opening on its own word: a reward
    // drawn twice in one cell, and a stock's name over what it closed at. A word a mark parts from its own punctuation is read whole.
    [Fact]
    public void APriceInTheSecondOfTwoLinesTakesItsSignAsTheFirstsDoes()
    {
        Assert.Equal(
            "<div><b>Reward to risk to $174.30</b><span>Reward to risk to $174.30.</span></div>",
            PageWords.Sent("<div><b>Reward to risk to 174.30</b><span>Reward to risk to 174.30.</span></div>"));
        Assert.Equal(
            "<div><b>Godaddy Inc</b><span>Closed at $117.24, above its 126-day high</span></div>",
            PageWords.Sent("<div><b>Godaddy Inc</b><span>Closed at 117.24, above its 126-day high</span></div>"));

        // The same where the line above and the words beside the figure stand in marks of their own, on either side of it.
        Assert.Equal(
            "<div><b>Godaddy Inc</b><span>Closed at</span><i>$117.24</i></div>",
            PageWords.Sent("<div><b>Godaddy Inc</b><span>Closed at</span><i>117.24</i></div>"));
        Assert.Equal(
            "<div>It made <b>$0.25</b><span>per $1</span><span>risked</span></div>",
            PageWords.Sent("<div>It made <b>0.25</b><span>per $1</span><span>risked</span></div>"));

        // The trade a near miss states, on its own line beneath how far short it stands.
        Assert.Equal(
            "<td>the chart reads a range, needs an uptrend; 50% short<span>entry $88.08, stop $85.06, target $96.29</span></td>",
            PageWords.Sent("<td>the chart reads a range, needs an uptrend; 50% short<span>entry 88.08, stop 85.06, target 96.29</span></td>"));
        Assert.Equal("its stop 1.46 typical moves below the entry, inside 0.75 to 4.25", MoneyWords.Read("its stop 1.46 typical moves below the entry, inside 0.75 to 4.25"));
        Assert.Equal(
            ("a stop", "a stop", "a.b", "a $1", string.Empty, "a", "7 days"),
            (MoneyWords.Joined("a", "stop"), MoneyWords.Joined("a ", "stop"), MoneyWords.Joined("a", ".b"), MoneyWords.Joined("a ", "$1"), MoneyWords.Joined(string.Empty, string.Empty), MoneyWords.Joined("a", string.Empty), MoneyWords.Joined("7", "days")));
    }

    // What a figure's words, its row, its column or its fact's label say is a reading or a count is no price left without its sign,
    // on a page drawing the same figure as a price beside it: a relative strength, an index's level, the VIX's, the averages'
    // momentum, a reward to risk, a dip's depth and a filer's shares. Nor is a percentage whose sign stands outside its mark, or a
    // multiple.
    [Theory]
    [InlineData("<p>Relative strength: 55.53 at the last session drawn</p>")]
    [InlineData("<p>its relative strength 55.53 that night</p>")]
    [InlineData("<p>Relative strength over 14 sessions: 55.53 at the last session drawn</p>")]
    [InlineData("<dl><div><dt>Relative strength</dt><dd>55.53</dd></div></dl>")]
    [InlineData("<table><tr><td>Relative strength</td><td>55.53</td></tr></table>")]
    [InlineData("<table><tr><th>Stock</th><th>Relative strength</th></tr><tr><td>AAPL</td><td>55.53</td></tr></table>")]
    [InlineData("<dl><div><dt>Trend momentum</dt><dd>55.53</dd></div></dl>")]
    [InlineData("<p>the line -55.53 at the close</p>")]
    [InlineData("<p>its signal line +55.53 at the close</p>")]
    [InlineData("<p>and the gap +55.53</p>")]
    [InlineData("<p>VIX<b>55.53</b></p>")]
    [InlineData("<p><b>Fear</b><span>VIX 55.53</span></p>")]
    [InlineData("<p>Dollar<b>55.53</b></p>")]
    [InlineData("<p>the index closed 55.53 on the night</p>")]
    [InlineData("<p>the index closed at 55.53 on the night</p>")]
    [InlineData("<svg><text>+55.53</text><text>-55.53</text></svg>")]
    [InlineData("<p>these holdings would have made 55.53 points a month against 55.53 as they trade now</p>")]
    [InlineData("<p>the best of the day was 55.5312</p>")]
    [InlineData("<table><tr><th>Who</th><th>Shares</th></tr><tr><td>A Person</td><td>55.53</td></tr></table>")]
    [InlineData("<p>no pullback: depth 55.53 outside 1 to 5 typical moves</p>")]
    [InlineData("<svg><rect><title>where the trail begins, a reward to risk of 55.53</title></rect></svg>")]
    [InlineData("<table><tr><th>Plan</th><th>Reward to risk</th></tr><tr><td>The first tranche</td><td>55.53</td></tr></table>")]
    [InlineData("<table><tr><th>Tranche</th><th>Reward to risk to $459.84</th></tr><tr><td>Tranche 1</td><td>55.53 on $98.23</td></tr></table>")]
    [InlineData("<svg><text>55.53, past the axis's end</text></svg>")]
    [InlineData("<p>S&amp;P 500<b>55.53</b></p>")]
    [InlineData("<p>the VIX closed 55.53 on the night</p>")]
    [InlineData("<p>at or above its close 10 sessions before, 55.53; the release readings</p>")]
    [InlineData("<p>above the average of its 200 closes to the night, 55.53</p>")]
    [InlineData("<p>up <span>55.53</span>% over the year</p>")]
    [InlineData("<p>55.53 times the usual</p>")]
    public void AFigureItsWordsOrItsLabelSayIsAReadingIsNoPriceLeftWithoutItsSign(string markup)
    {
        const string Signed = "<p>The stop is at $55.53.</p>";

        Assert.Empty(PageWords.ReadOf(Signed + markup).Bare);
        Assert.Equal(["55.53"], PageWords.ReadOf(Signed + "<p>The best of the day was 55.53</p>").Bare.Select(one => one.Figure));
    }

    // A price in a sentence written since the step's words were listed is found by the page itself, which draws the same figure with
    // its sign elsewhere: in a text, in a hover, and across a mark, each with no more than the words about it. A figure under ten, one
    // the page draws with no sign everywhere, and what someone else wrote is none.
    [Fact]
    public void AFigureAPageDrawsWithItsSignInOnePlaceAndWithoutItInAnotherIsFound()
    {
        static string[] Found(string markup) => [.. PageWords.ReadOf("<p>The stop is at $55.53, and the next at $9.99, $10.00 and $1,204.10.</p>" + markup).Bare.Select(one => one.Figure + " | " + one.About)];

        Assert.Equal(["55.53 | The best of the day was 55.53, seen twice"], Found("<p>The best of the day was 55.53, seen twice</p>"));
        Assert.Equal(["55.53 | The best of the day was 55.53"], Found("<p>The best of the day was <b>55.53</b></p>"));
        Assert.Equal(["55.53 | The best of the day, over 7.25, was 55.53"], Found("<p>The best of the day, over 7.25, was <b>55.53</b></p>"));
        Assert.Equal(["55.53 | The best of the day was 55.53"], Found("<td title=\"The best of the day was 55.53\">seen</td>"));
        Assert.Equal(["1,204.10 | the best was 1,204.10"], Found("<p>the best was 1,204.10</p>"));
        Assert.Equal(["1,204.10 | the best was 1204.10"], Found("<p>the best was 1204.10</p>"));
        Assert.Equal(["10.00 | the best was 10.00"], Found("<p>the best was 10.00</p>"));
        Assert.Equal(["1,204.10"], PageWords.ReadOf("<p>The stop is at $1204.10</p><p>the best was 1,204.10</p>").Bare.Select(one => one.Figure));
        Assert.Equal(
            ["55.53 | of trading days the best of the day was 55.53 and it has never been as high"],
            Found("<p>Over the whole of the last year of trading days the best of the day was 55.53 and it has never been as high again since</p>"));

        Assert.Empty(Found("<p>The best of the day was 9.99</p>"));
        Assert.Empty(Found("<p>The worst of the day was 47.10</p>"));
        Assert.Empty(Found($"<p{ReaderText.AsFiledMark}>The best of the day was 55.53</p>"));
    }

    [Fact]
    public void AnInsidersPriceAPrintInLineToTheCentAndTheLongViewsScaleAreDrawnInTheirForms()
    {
        var marks = new MarkRenderer();
        var day = new DateOnly(2026, 10, 1);
        var totals = new EquityBrief.Core.Insiders.InsiderTotals(0m, 1000m, 0, 1);
        var trades = marks.InsiderTrades(new EquityBrief.Core.Insiders.InsiderView([new EquityBrief.Core.Insiders.InsiderTradeLine("A Person", "Director", day, day, false, 100m, 81.76m, 8176m, false)], totals, totals, 0, 0, 0, 0, null));

        Assert.Contains("<td data-price=\"81.76\">$81.76</td>", trades, StringComparison.Ordinal);

        var dots = marks.EarningsDots(
            "MSFT",
            [new EarningsPrint(new DateOnly(2026, 1, 29), 2.35m, 2.40m), new EarningsPrint(new DateOnly(2026, 4, 30), 0.474m, 0.47m), new EarningsPrint(new DateOnly(2026, 7, 31), null, 1.70m)],
            (new DateOnly(2026, 9, 30), 1.66m));

        Assert.Contains("data-difference=\"-0.004\">In line</text>", dots, StringComparison.Ordinal);
        Assert.Contains(", in line with the estimate of $0.47", dots, StringComparison.Ordinal);
        Assert.DoesNotContain("-$0.00", dots, StringComparison.Ordinal);

        var view = marks.LongView("BIG", [new MonthEnd(new DateOnly(2026, 9, 30), 950m), new MonthEnd(new DateOnly(2026, 10, 30), 1200m)], []);

        Assert.Contains(">$1,000</text>", view, StringComparison.Ordinal);
        Assert.DoesNotContain(">$1000</text>", view, StringComparison.Ordinal);
    }
}
