using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface, the operator's review of PR 699, item 6: the sector heavyweights' card draws each open holding's stop and
// take-profit, and for a holding bought before the rules restart the line saying its take-profit was added at it, as the
// Quality and Fundamentals cards do. Worked by hand: F1 bought at 98.00 takes its stop at 94.00 and half at 110.00, 3 times
// the risk of 4.00, both added at the restart of the night; X3 bought at 31.00 placed its stop at 29.00 and half at 37.00 with
// its buy; Y3 stores none.
// see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
public partial class ReadSurface
{
    [Fact]
    public async Task TheHeavyweightsCardDrawsEachHoldingsExitAndTheRestartLineWhereItWasAddedThere()
    {
        using var store = await FamilyNightStore();

        HeavyweightBookOn(store);
        store.Execute($"UPDATE heavyweight_holding SET stop = '94', take_profit = '110', take_profit_from = 'half 3', exit_added_on = '{TheSwitch}' WHERE ticker = 'F1';");

        // It paid $99.50 for F1, a dollar and a half over the close its book measures from.
        store.Execute("UPDATE trade_fill SET fill = '99.5' WHERE source = 'heavyweight_holding' AND ticker = 'F1';");
        store.Execute("UPDATE heavyweight_holding SET stop = '29', take_profit = '37', take_profit_from = 'half 3' WHERE ticker = 'X3';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = HeavyweightCardOf(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{TheSwitch}")));

        string Row(string ticker)
        {
            var row = card[card.IndexOf($"<tr data-ticker=\"{ticker}\"", StringComparison.Ordinal)..];

            return Read(row[..row.IndexOf("</tr>", StringComparison.Ordinal)]);
        }

        var restart = DateOnly.ParseExact(TheSwitch, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        Assert.Contains("Stop and take profit", MarkRendererHeadings());
        Assert.Contains("Sell if it closes below 94.002 typical daily moves under the close it was chosen at.", Row("F1"), StringComparison.Ordinal);
        Assert.Contains($"Take profit on half at 110.003 times the risk from the close it was chosen at: $12.00 up for $4.00 down. Take-profit added at the rules restart of {restart}.", Row("F1"), StringComparison.Ordinal);
        Assert.Contains("Sell the other half if it leaves the book at the monthly reshuffleIts stop moves up to the close it was chosen at, $98.00, once the first half sells.", Row("F1"), StringComparison.Ordinal);

        Assert.Contains("Take profit on half at 37.003 times the risk from the close it was chosen at: $6.00 up for $2.00 down.", Row("X3"), StringComparison.Ordinal);
        Assert.DoesNotContain("rules restart", Row("X3"), StringComparison.Ordinal);

        Assert.Contains("bought before a stop and a take-profit were set", Row("Y3"), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(card, Regex.Escape("Take-profit added at the rules restart of")));
        Assert.DoesNotContain("sold only at a reshuffle", card, StringComparison.Ordinal);
    }

    // The S&P 400's holding M2, chosen at a close of $50.00 and bought at $51.00: its stop 4 typical daily moves under $50.00 at $42.00
    // and its take-profit 3 times the risk above it at $74.00, $24.00 up for $8.00 down.
    [Fact]
    public async Task AMidCapHeavyweightsStopAndRiskAreStatedFromTheCloseItWasChosenAt()
    {
        using var store = UniversesStore();

        store.Execute("UPDATE index_heavyweight_holding SET stop = '42', take_profit = '74', take_profit_from = 'risk 3' WHERE ticker = 'M2';");
        store.Execute("UPDATE trade_fill SET fill = '51' WHERE source = 'index_heavyweight_holding' AND ticker = 'M2';");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var card = Read(HeavyweightCardOf(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"))));

        Assert.Contains("Sell if it closes below 42.004 typical daily moves under the close it was chosen at.", card, StringComparison.Ordinal);
        Assert.Contains("No earlier high 3 times the risk or more above the close it was chosen at, so it aims for 3 times the risk: $24.00 up for $8.00 down.", card, StringComparison.Ordinal);
    }

    // A pick chosen at $50.00 and held from $51.00 whose stop has moved: what its risk came to and where its stop moves stay on the
    // $50.00 it was chosen at, where Quality's, measured from the price paid, move to the $51.00.
    [Fact]
    public void AHeldHeavyweightKeepsTheCloseItWasChosenAtAndAHeldQualityTakesThePricePaid()
    {
        TakeProfitView Held(string family)
        {
            var row = HeavyweightsPick("GSPC") with { Family = family, Stop = 46m, Target = 62m, TakeProfitFrom = "half 3" };

            return CardScreen.AsHeld(CardScreen.View(row, CardContext.None), row, new OrderStatus("GSPC", "its account", row.Ticker, row.Night, OrderStatus.Bought)
            {
                Family = family, Paid = 51m, BoughtOn = row.Night.AddDays(3), Stop = 47m, TakeProfit = 62m,
            }).TakeProfit!;
        }

        var chosen = Held(HeavyweightRule.Name);
        var paid = Held(QualityRule.Name);

        Assert.Equal(
            ("3 times the risk from the close it was chosen at: $12.00 up for $3.00 down.", "Its stop moves up to the close it was chosen at, $50.00, once the first half sells."),
            (chosen.From, chosen.OtherHalfLine));
        Assert.Equal(
            ("3 times the risk: $11.00 up for $4.00 down.", "Its stop moves up to the buy, $51.00, once the first half sells."),
            (paid.From, paid.OtherHalfLine));
    }
}
