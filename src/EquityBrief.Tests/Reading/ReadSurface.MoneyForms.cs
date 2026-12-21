using EquityBrief.Api.Reading;
using EquityBrief.Core.Moves;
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
