using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What a stock's page draws of the shared account: a tab of its own beside the strategies', while it waits for the stock, while it holds it
// and once it has sold it, and none for an order it passed over.
// see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
public partial class FixtureExpectations
{
    const string SharedTab = "the-shared-account-on-the-s-p-400";

    // Each tab of a stock's page by its name and the small words beneath it, the open one starred.
    static string[] TabsOf(string page) =>
        [.. Regex.Matches(page, "data-acct-tab=\"[^\"]+\" aria-pressed=\"(true|false)\">.*?<span>([^<]+)<small>([^<]+)</small>", RegexOptions.Singleline)
            .Select(tab => (tab.Groups[1].Value == "true" ? "* " : string.Empty) + tab.Groups[2].Value + " | " + tab.Groups[3].Value)];

    // Each card under an account's tab: its name, its line of who placed it, and each of its rows.
    static string[][] CardsUnder(string page, string account)
    {
        var from = page.IndexOf("<div class=\"sk-acct\" data-acct=\"" + account + "\"", StringComparison.Ordinal);

        if (from < 0)
        {
            return [];
        }

        var next = page.IndexOf("<div class=\"sk-acct\"", from + 1, StringComparison.Ordinal);
        var own = next < 0 ? page[from..] : page[from..next];

        return
        [
            .. Regex.Matches(own, "<article class=\"sk-plan.*?</article>", RegexOptions.Singleline).Select(card => (string[])
            [
                InWords(Regex.Match(card.Value, "<h3>.*?</h3>").Value),
                InWords(Regex.Match(card.Value, "<p class=\"sk-placed\".*?</p>").Value),
                .. Regex.Matches(card.Value, "<dt>(.*?)</dt><dd[^>]*>(.*?)</dd>", RegexOptions.Singleline).Select(row => InWords(row.Groups[1].Value) + ": " + InWords(row.Groups[2].Value)),
            ]),
        ];
    }

    // PULB, XDDD, XEEE and others through the account's first three nights. Its shares and money are its own: on the 5th it has 203 of XDDD,
    // bought once it was worth under $99,960, where Bounce's own account has 204.
    [Fact]
    public async Task AStocksPageGivesTheSharedAccountATabWhileItWaitsForItHoldsItAndOnceItHasSoldIt()
    {
        using var store = await SharedStore();
        var opening = await SharedPagesOn(store, OrderReadNight, "chart/PULB?universe=400", "chart/HEVB?universe=400", "chart/XAAA?universe=400");

        Assert.Equal(["* Bounce in an uptrend | waiting to buy", "The shared account | one lot of cash for all six strategies, waiting to buy"], TabsOf(opening[0]));

        var waits = Assert.Single(CardsUnder(opening[0], SharedTab));

        Assert.Equal(["The shared account", "Waiting since 4 Jan · placed by Bounce in an uptrend", "Buy limit: $50.00 until 2 Feb"], waits[..3]);
        Assert.Contains("On its account: 200 shares, $10,000, risking $600, before trading costs", waits);
        Assert.Contains("On its account: 45 shares, $4,545, before trading costs", Assert.Single(CardsUnder(opening[1], SharedTab)));

        // Two strategies ordered XAAA, so the shared account waits for it under both.
        Assert.Equal(["Waiting since 4 Jan · placed by Bounce in an uptrend", "Waiting since 4 Jan · placed by Breakout"], CardsUnder(opening[2], SharedTab).Select(card => card[1]));
        Assert.All(
            new[] { "Bounce in an uptrend", "New high" },
            strategy => Assert.Contains($"the shared account on the S&P 400, an order of {strategy}|XAAA|2027-01-04", WebUtility.HtmlDecode(opening[2]), StringComparison.Ordinal));

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);

        var bought = await SharedPagesOn(store, OrderReadDay, "chart/XDDD?universe=400", "chart/XAAA?universe=400", "chart/XEEE?universe=400", "paper/shared?universe=400");
        var holds = Assert.Single(CardsUnder(bought[0], SharedTab));

        Assert.Equal(["* Bounce in an uptrend | still held", "The shared account | one lot of cash for all six strategies, still held"], TabsOf(bought[0]));
        Assert.Equal(["The shared account", "Bought 5 Jan on an order of Bounce in an uptrend · still held"], holds[..2]);
        Assert.Contains(holds, row => row.StartsWith("On its account: 203 shares, $9,947, risking $609, before trading costs", StringComparison.Ordinal));
        Assert.Contains(Assert.Single(CardsUnder(bought[0], "bounce-in-an-uptrend-on-the-s-p-400")), row => row.StartsWith("On the rule's account: 204 shares, $9,996, risking $612, before trading costs", StringComparison.Ordinal));
        Assert.Contains(holds, row => row.StartsWith("So far: -$6 ", StringComparison.Ordinal));

        // It bought XAAA on Bounce's order and passed over Breakout's, and it had no cash for XEEE, whose page says nothing of it.
        Assert.Equal("Bought 5 Jan on an order of Bounce in an uptrend · still held", Assert.Single(CardsUnder(bought[1], SharedTab))[1]);
        Assert.Equal(["* Bounce in an uptrend", "Breakout", "The shared account"], TabsOf(bought[1]).Select(tab => tab.Split(" | ")[0]));
        Assert.Empty(CardsUnder(bought[2], SharedTab));
        Assert.DoesNotContain("shared account", InWords(bought[2]), StringComparison.OrdinalIgnoreCase);

        // Its own page's line of a trade opens that tab, and a line of an order it did not buy opens the plain page.
        var line = Regex.Match(bought[3], "data-shared-row=\"open\"[^>]*data-ticker=\"XDDD\".*?href=\"(#/chart/XDDD[^\"]*)\"", RegexOptions.Singleline).Groups[1].Value;

        Assert.StartsWith("#/chart/XDDD?plan=", line, StringComparison.Ordinal);
        Assert.Equal(["Bounce in an uptrend | still held", "* The shared account | one lot of cash for all six strategies, still held"], TabsOf(Assert.Single(await SharedPagesAt(store, OrderReadDay, 22, line["#/".Length..] + "&universe=400"))));
        Assert.Contains("href=\"#/chart/XEEE\"", bought[3], StringComparison.Ordinal);

        await TwoDaysOn(store);

        var after = await SharedPagesOn(store, OrderThirdDay, "chart/PULB?universe=400", "chart/BROB?universe=400", "chart/XLLL?universe=400");
        var sold = Assert.Single(CardsUnder(after[0], SharedTab));

        Assert.Equal(["* Bounce in an uptrend | sold", "The shared account | one lot of cash for all six strategies, sold"], TabsOf(after[0]));
        Assert.Equal("Bought 5 Jan on an order of Bounce in an uptrend · sold 7 Jan", sold[1]);
        Assert.Contains(sold, row => row.StartsWith("Result on its account: 204 shares, -$625, after trading costs", StringComparison.Ordinal));

        // It holds BROB, so Strong earnings' order for it is none of its own; and XLLL waits.
        Assert.Equal("Bought 5 Jan on an order of Breakout · still held", Assert.Single(CardsUnder(after[1], SharedTab))[1]);
        Assert.Contains("On its account: 198 shares, $9,900, risking $594, before trading costs", Assert.Single(CardsUnder(after[2], SharedTab)));
    }

    // Bounce has sold the stock and Breakout waits for it: the page opens on Breakout, the first account with a card still live, though
    // Bounce's tab stands before it. Bounce met the stock again on a night the shared account placed an order of its own: the shared
    // account's counts for none of Bounce's, so the night keeps its row and its card says it placed no second order.
    [Fact]
    public void AStocksPageOpensOnAnAccountThatHasItNowAndASharedOrderHidesNoNightAStrategyMetItAgain()
    {
        var (bounce, breakout) = (SetupNames.WhoOf(SetupFamilies.Pullback, "S&P 400"), SetupNames.WhoOf(BreakoutRule.Name, "S&P 400"));
        var sold = new OrderStatus("MID", bounce, "TWO", SharedDays[0], OrderStatus.Sold)
        {
            Family = SetupFamilies.Pullback, BoughtOn = SharedDays[1], On = SharedDays[2], Paid = 50m, SoldAt = 47m, Stop = 47m, Shares = 10, Reason = "its stop",
        };
        var waits = new OrderStatus("MID", breakout, "TWO", SharedDays[3], OrderStatus.Waiting) { Family = BreakoutRule.Name, Price = 50m, Stop = 47m, Shares = 10 };
        var shared = waits with { Who = SharedPaper.WhoOf(SetupFamilies.Pullback, "S&P 400"), Family = SetupFamilies.Pullback, Listed = SharedDays[4] };

        StockPlansView Page(params MetAgainNight[] again) =>
            StockPlans.Of("TWO", new OrderStatusBook(SharedLast, true, [sold, waits]) { Shared = [shared] }, 50m, again, null, null, _ => null, "400");

        Assert.Equal(["Bounce in an uptrend | sold", "* New high | waiting to buy", "The shared account | one lot of cash for all six strategies, waiting to buy"], TabsOf(new MarkRenderer().StockPlans(Page())));
        Assert.Equal(2, Page().Every.Count);

        var met = Assert.Single(Page(new MetAgainNight(SetupFamilies.Pullback, SharedDays[4], "MID")).Every, plan => plan.Listed == SharedDays[4]);

        Assert.Equal(("Bounce in an uptrend", "met again"), (met.Rule, met.Flag));
    }

    // Strong earnings' settings replaced on the evening of the 6th: its own page draws nothing of DRIB, and the shared account, which
    // sells it at the next open, keeps its tab. The page says no strategy holds the stock, and counts none of the times it was picked.
    [Fact]
    public async Task ATradeNoStrategyHoldsAnyMoreKeepsItsTabUnderTheSharedAccountAlone()
    {
        using var store = await SharedStore();

        AllBoughtOnTheFifth(store);
        await SharedNightWorked(store, OrderReadDay);
        SharedDayAt(store, OrderSecondDay, 49m);
        await SharedNightWorked(store, OrderSecondDay);
        ReplacedAtNine(store);
        SharedDayAt(store, OrderThirdDay, 51m);
        await ClosedOn(store, OrderThirdDay);
        await SharedNightWorked(store, OrderThirdDay);

        var page = Assert.Single(await SharedPagesOn(store, OrderThirdDay, "chart/DRIB?universe=400"));

        Assert.Contains(MarkRenderer.NotOfItsOwn, InWords(page), StringComparison.Ordinal);
        Assert.Contains("data-qualified=\"0\"", page, StringComparison.Ordinal);
        Assert.Equal("Bought 5 Jan on an order of Strong earnings · sold 7 Jan", Assert.Single(CardsUnder(page, SharedTab))[1]);
        Assert.Single(Regex.Matches(page, "<div class=\"sk-acct\""));
    }

    // The account of a made-up week, whose states a stock's page and the sweep read: AAA held, LLL sold, and of the orders waiting the two
    // it would buy, each with its own shares and money. The sweep finds nothing missing on the pages drawn from them, and says which plan
    // of the shared account's a page leaves out.
    [Fact]
    public async Task TheSweepSaysWhereAStocksPageLeavesOutThePlanTheSharedAccountHasOfIt()
    {
        var worked = SharedWorkedOf(SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA"), null), (SharedOrderOf("LLL", 2) with { Ended = SharedDays[3], Sale = 40m }, null)));
        var shared = SharedPaper.Of("MID", await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast), worked, AccountSettings.Example, SharedLast);

        OrderStatus Waits(string ticker) => new("MID", SetupNames.WhoOf(SetupFamilies.Pullback, "S&P 400"), ticker, SharedDays[4], OrderStatus.Waiting) { Family = SetupFamilies.Pullback, Price = 50m, Stop = 47m, Shares = 10, Money = "10 shares, $500, risking $30" };

        var book = new OrderStatusBook(SharedLast, true, [Waits("AAA"), Waits("BBB")]);

        shared = shared.WithWaiting(book, worked, AccountSettings.Example, _ => null, new Dictionary<(string Ticker, DateOnly Before), double?>());

        const string Bounces = "the shared account on the S&P 400, an order of Bounce in an uptrend";

        // It is worth $98,000 once LLL has lost $2,000 before costs, a tenth of which buys 195 or 196 of BBB; it holds AAA and waits for no more.
        Assert.Equal([("AAA", OrderStatus.Bought), ("LLL", OrderStatus.Sold), ("BBB", OrderStatus.Waiting)], shared.States.Select(state => (state.Ticker, state.Kind)));
        Assert.All(shared.States, state => Assert.Equal(Bounces, state.Who));
        Assert.Equal(shared.Waiting.Single(order => order.Ticker == "BBB").Shares, shared.States[^1].Shares);
        Assert.Equal(shared.StatedOf(shared.States[0])!.Shares, shared.States[0].Shares);

        var beside = new OrderStatusBook(book.Day, book.Recorded, book.States) { Shared = shared.States };

        Assert.Equal(2, beside.States.Count);

        foreach (var (ticker, tabs) in new[] { ("AAA", 2), ("BBB", 2), ("LLL", 1) })
        {
            var view = StockPlans.Of(ticker, beside, 50m, [], null, null, _ => null, "400", _ => null, statedOf: shared.StatedOf);
            var html = new MarkRenderer().StockPlans(view);

            Assert.Equal((tabs, 1), (view.Accounts.Count, view.Accounts.Count(account => account.Shared)));
            Assert.DoesNotContain(view.Every, plan => plan.Shared);
            Assert.DoesNotContain(view.Live, plan => plan.Shared);
            Assert.Empty(SiteSweep.PlansDrawn(ticker, html, beside));

            if (shared.States.First(state => state.Ticker == ticker) is { Kind: not OrderStatus.Sold } live)
            {
                var without = html.Replace(WebUtility.HtmlEncode(OrderStatuses.Key(live.Who, ticker, live.Listed)), string.Empty, StringComparison.Ordinal);

                Assert.NotEqual(html, without);
                Assert.StartsWith($"{ticker}: {Bounces}'s plan placed ", Assert.Single(SiteSweep.PlansDrawn(ticker, without, beside)), StringComparison.Ordinal);
            }
        }

        // A stock the shared account alone has is swept as any other.
        Assert.Equal(["AAA", "BBB", "LLL"], SiteSweep.RecordedStocks([beside]));
    }
}
