using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.Time;

using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every page that says how a trade sells, read for a pick of Fundamentals and one of Quality at a fair price
// chosen on the same night at the same prices: the first sells at the next open and the second at that close.
// see: Fundamentals sells at the next open after the close that decides it
// see: One function states how an account sells and every page states an exit by it
public partial class FixtureExpectations
{
    [Fact]
    public async Task EveryPageSaysFundamentalsSellsAtTheNextOpenAndQualityAtThatClose()
    {
        using var store = await PagedOrderStore();

        await ChangesOf(store, OrderReadNight);

        // The night both are chosen: Plans, each stock's page, the setups' own cards and each strategy's page.
        await Says(
            OrderReadNight,
            [
                ("tonight", ["Sell if it closes below $97.00 sold at the next day's open", "Sell if it closes below $93.00 sold at that close", "Sold at the next open after a new filing drops it below", "It sells at the next open after a close under its stop, or at or above its take profit"]),
                ("name/IMPA", ["its trade is sold at the next open after a close at or above 106.00 for half of it or at the next open after a close below 96.00"]),
                ("name/QUAA", ["its trade is sold at the close of a day that closes at or above 124.00 for half of it or at the close of a day that closes below 92.00"]),
                ("paper/rule/improving", ["data-sells-at=\"open\" data-family=\"improving\""]),
                ("paper/rule/quality", ["data-sells-at=\"close\" data-family=\"quality\""]),
            ]);

        // The evening each is bought at $100.50, on its second day: the stop and the take-profit its own buy placed, on Orders and on
        // its stock's page.
        NextNight(store);
        SixTraded(store, OrderReadDay, (102.00m, 101.50m, 101.80m));
        await NightWorked(store, OrderReadDay);
        TradedAt(store, OrderSecondDay, 55m, 100m);
        SixTraded(store, OrderSecondDay, (100.50m, 100.10m, 100.40m));
        await NightWorked(store, OrderSecondDay);
        await Says(
            OrderSecondDay,
            [
                ("paper/orders", ["$100.50 45 $96.50 at the next open half at $106.50 at the next open", "$100.50 45 $92.50 at that close half at $124.50 at that close"]),
                ("chart/IMPA", ["Sells at the next open after a close below its stop"]),
                ("chart/QUAA", ["Sells at the close of a day that closes below its stop"]),
            ]);

        async Task Says(DateOnly day, (string Page, string[] Words)[] pages)
        {
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(day, 21, 30), SessionZones.UnitedStates));
            using var client = host.CreateClient();

            foreach (var (page, words) in pages)
            {
                var drawn = await client.GetStringAsync($"/screens/{page}?universe=500");
                var read = drawn + Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(drawn, "<[^>]+>", " ")), "\\s+", " ");

                Assert.All(words, one => Assert.True(read.Contains(one, StringComparison.Ordinal), $"{page} of {Day(day)} does not say: {one}"));
            }
        }
    }
}
