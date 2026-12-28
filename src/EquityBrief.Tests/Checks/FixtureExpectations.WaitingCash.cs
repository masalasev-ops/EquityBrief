using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What an account has free beside what every order it has waiting would cost. The sum and the words are worked by hand; then the
// constructed store's orders, three of them one strategy's, are drawn on every page that lists them, before one of the three is bought
// and after it; and the nightly check names each of the three figures where one page draws it otherwise or stops drawing it.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public partial class FixtureExpectations
{
    // An order waiting for a price, or one that buys at whatever price its stock opens at.
    static OrderStatus Waiting(string ticker, DateOnly listed, decimal? price, long shares) =>
        new("GSPC", "Bounce in an uptrend on the S&P 500", ticker, listed, OrderStatus.Waiting) { Family = SetupFamilies.Pullback, Price = price, Shares = shares };

    static string WaitingSaid(WaitingCash one) => MarkRenderer.WaitingCashSaid(one, words => words, (_, drawn) => drawn);

    [Fact]
    public void AnAccountsFreeCashIsSaidBesideWhatEveryOrderItHasWaitingWouldCost()
    {
        DateOnly night = new(2026, 12, 24), before = new(2026, 12, 21);

        // 65 shares at $149.89 are $9,742.85, 36 at $131.40 are $4,730.40 and 250 at $19.99 are $4,997.50: $19,470.75 together.
        OrderStatus[] three = [Waiting("AWK", before, 149.89m, 65), Waiting("ABNB", night, 131.40m, 36), Waiting("GEN", night, 19.99m, 250)];
        var together = WaitingCash.Of(SetupFamilies.Pullback, night, 5_942.10m, three);

        Assert.Equal(new WaitingCash(SetupFamilies.Pullback, night, 5_942.10m, 3, 2, 19_470.75m), together);
        Assert.Equal("has $5,942 free cash. Its 3 waiting orders, 2 of them placed on 24 Dec, would cost up to $19,471 if all were bought.", WaitingSaid(together));

        // None of them the night's own, every one of them, one order alone, and one alone placed that night.
        Assert.Equal("has $5,942 free cash. Its 3 waiting orders would cost up to $19,471 if all were bought.", WaitingSaid(together with { Placed = 0 }));
        Assert.Equal("has $5,942 free cash. Its 3 waiting orders, all placed on 24 Dec, would cost up to $19,471 if all were bought.", WaitingSaid(together with { Placed = 3 }));
        Assert.Equal("has $5,942 free cash. Its 1 waiting order would cost up to $9,743 if it was bought.", WaitingSaid(WaitingCash.Of(SetupFamilies.Pullback, night, 5_942.10m, three[..1])));
        Assert.Equal("has $5,942 free cash. Its 1 waiting order, placed on 24 Dec, would cost up to $4,730 if it was bought.", WaitingSaid(WaitingCash.Of(SetupFamilies.Pullback, night, 5_942.10m, three[1..2])));

        // An order that buys at whatever price its stock opens at leaves no sum to state, for all of them.
        var atTheOpen = WaitingCash.Of(SetupFamilies.Pullback, night, 5_942.10m, [.. three, Waiting("YUM", before, null, 61)]);

        Assert.Null(atTheOpen.Cost);
        Assert.Equal("has $5,942 free cash. Its 4 waiting orders, 2 of them placed on 24 Dec, buy at the next open, so what they would cost is not known yet.", WaitingSaid(atTheOpen));
        Assert.Equal("has $5,942 free cash. Its 1 waiting order buys at the next open, so what it would cost is not known yet.", WaitingSaid(WaitingCash.Of(SetupFamilies.Pullback, night, 5_942.10m, [Waiting("YUM", before, null, 61)])));

        // A line a strategy, what follows where the cash runs out said once beneath them, and nothing at all where none waits.
        var lines = MarkRenderer.WaitingCashLines([together, together with { Strategy = BreakoutRule.Name }], "GSPC");

        Assert.Equal(
            ["Bounce in an uptrend has $5,942 free cash. Its 3 waiting orders, 2 of them placed on 24 Dec, would cost up to $19,471 if all were bought.", "Breakout has $5,942 free cash. Its 3 waiting orders, 2 of them placed on 24 Dec, would cost up to $19,471 if all were bought."],
            Regex.Matches(lines, "<li[^>]*>(.*?)</li>").Select(line => TextOf(line.Groups[1].Value)));
        Assert.Single(Regex.Matches(lines, Regex.Escape(MarkRenderer.NoCashLeft)));
        Assert.EndsWith("<p>An order with no free cash left for it is not bought.</p></div>", lines, StringComparison.Ordinal);
        Assert.Empty(MarkRenderer.WaitingCashLines([], "GSPC"));

        // Its count opens the strategy's own page, is that page's own list's count on it, and leads nowhere from a past night's page.
        string[] marks = [.. new[] { lines, MarkRenderer.WaitingCashLines([together], "GSPC", ownPage: true), MarkRenderer.WaitingCashLines([together], "GSPC", past: true) }.Select(drawn => Regex.Match(drawn, "(<span data-count[^>]*>)?3 waiting orders").Value)];

        Assert.Equal(
            ["<span data-count-of=\"paper-waiting\" data-count=\"3\" data-count-at=\"#/paper/rule/pullback?universe=500\">3 waiting orders", "<span data-count-of=\"paper-waiting\" data-count=\"3\" data-count-same>3 waiting orders", "3 waiting orders"],
            marks);
    }

    // Two orders more of the S&P 400's Breakout beside BROB's 200 shares at $50.00: BROD's at $40.00 with its stop four typical days
    // of $2.00 under it, 125 shares that risk a hundredth of the account, placed on the same night; and BROE's as BROB's, placed on the
    // newest.
    static async Task<TemporaryStore> ThreeOrdersOfOneStrategy()
    {
        var store = await PagedOrderStore();
        var plan = PlanOrder.FromJson(WaitingPlan(20))!;

        static string Stored(PlanOrder plan) => plan.Json().Replace("'", "''", StringComparison.Ordinal);

        IEnumerable<string> RowsOfOne(NewsOrder order, DateOnly listed) =>
        [
            RowOf("membership", ("index_code", order.Index), ("ticker", order.Ticker), ("joined", "2020-01-02"), ("observed_at", "2026-12-01T22:00:00Z"), ("sector", order.Sector), ("industry", "Constructed"), ("name", order.Company)),
            RowOf("listed_name", ("ticker", order.Ticker), ("name", order.Company), ("read_on", "2026-12-01"), ("run_id", "constructed")),
            .. Enumerable.Range(0, 8).Select(step => OrderNewsDays.Step(OrderPickNight, step)).Append(OrderReadNight).Where(day => day >= listed).SelectMany(day => new[] { BarOf(order.Ticker, day, order.Close), MoveOf(order.Ticker, day) }),
            .. new[] { PlacedRow(order), CardOf(order) }.Concat(PassedOn(order)).Select(row => row.Replace(Day(OrderPickNight), Day(listed), StringComparison.Ordinal)),
        ];

        store.Execute(string.Join("\n",
        [
            .. RowsOfOne(MoreBreakouts[0], OrderPickNight).Select(row => row.Replace(Stored(plan), Stored(plan with { Level = 40, Stop = PlanPoints.TypicalStop(4), RuleStop = 32 }), StringComparison.Ordinal).Replace("'50.00'", "'40.00'", StringComparison.Ordinal).Replace("'47.00'", "'32.00'", StringComparison.Ordinal)),
            .. RowsOfOne(MoreBreakouts[1], OrderReadNight),
        ]));

        return store;
    }

    static readonly NewsOrder[] MoreBreakouts = [new("MID", BreakoutRule.Name, "BROD", "Brodie Inc", 58m, 20), new("MID", BreakoutRule.Name, "BROE", "Broeland Inc", 58m, 20)];

    // Each strategy's line on a page, in the page's order.
    static string CashLines(string page) => string.Join("\n", Regex.Matches(page, "<div class=\"wait-cash\"><ul>(.*?)</ul>", RegexOptions.Singleline)
        .SelectMany(box => Regex.Matches(box.Groups[1].Value, "<li[^>]*>(.*?)</li>", RegexOptions.Singleline)).Select(line => TextOf(line.Groups[1].Value)));

    static readonly string[] EveryStrategy = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, DipRule.Name, HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];

    static async Task<FiguresProof.DrawnPages> PagesOfTheMidCaps(TemporaryStore store, DateTimeOffset at)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var own = new List<string>();

        foreach (var family in EveryStrategy)
        {
            own.Add(await client.GetStringAsync($"/screens/paper/rule/{family}?universe=400"));
        }

        return new(
            await client.GetStringAsync("/screens/paper/accounts?universe=400"),
            own,
            await client.GetStringAsync("/screens/home?universe=400"),
            await client.GetStringAsync(SinglePageApp.WorthScreen),
            await client.GetStringAsync("/screens/paper/orders?universe=400"),
            await client.GetStringAsync("/screens/tonight?universe=400"),
            await client.GetStringAsync("/screens/paper/closed?universe=400"),
            await client.GetStringAsync($"/screens/run/{Day(SessionZones.NewYorkDay(at))}?universe=400"));
    }

    [Fact]
    public async Task EveryPageThatListsWaitingOrdersSetsEachStrategysFreeCashBesideWhatTheyWouldAllCost()
    {
        using var store = await ThreeOrdersOfOneStrategy();

        static string[] Apart(FiguresProof.DrawnPages pages) => [.. FiguresProof.Of("MID", EveryStrategy, pages).Select(line => line.Words)];

        // The evening of 4 January. A price strategy's order is 200 shares at $50.00, a tenth of the account, but for BROD's 125 at $40.00, $5,000; a
        // book's is a 22nd of it, 45 shares at the $101.00 its range allows at most.
        var lines = """
            Bounce in an uptrend has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            Breakout has $100,000 free cash. Its 3 waiting orders, 1 of them placed on 4 Jan, would cost up to $25,000 if all were bought.
            Strong earnings has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            Short-term dip has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            Sector heavyweights has $100,000 free cash. Its 1 waiting order, placed on 4 Jan, would cost up to $4,545 if it was bought.
            Quality at a fair price has $100,000 free cash. Its 1 waiting order, placed on 4 Jan, would cost up to $4,545 if it was bought.
            Fundamentals has $100,000 free cash. Its 1 waiting order, placed on 4 Jan, would cost up to $4,545 if it was bought.
            """.ReplaceLineEndings("\n");

        // Before the night's order changes are written Orders lists nothing, and the check asks it for none of it.
        var early = await PagesOfTheMidCaps(store, InNewYork(OrderReadNight, 21, 20));

        Assert.All([early.Home, early.Plans], page => Assert.True(CashLines(page) == lines, CashLines(page)));
        Assert.Equal(string.Empty, CashLines(early.Orders));
        Assert.Equal([], Apart(early));

        await ChangesOf(store, OrderReadNight);

        var drawn = await PagesOfTheMidCaps(store, InNewYork(OrderReadNight, 21, 30));

        Assert.All([drawn.Home, drawn.Plans, drawn.Orders, string.Concat(drawn.Own)], page => Assert.True(CashLines(page) == lines, CashLines(page)));
        Assert.All([drawn.Home, drawn.Plans, drawn.Orders, .. drawn.Own], page => Assert.Single(Regex.Matches(page, Regex.Escape(MarkRenderer.NoCashLeft))));
        Assert.DoesNotContain("wait-cash", drawn.Accounts, StringComparison.Ordinal);
        Assert.Equal([], Apart(drawn));

        // Each of the three figures drawn otherwise on one page.
        string Breakout(string figure) => $"MID {BreakoutRule.Name} {figure}";

        Assert.Equal(
            ["Breakout on the S&P 400, what its waiting orders would all cost: its own page, Orders and Plans say $25,000; Home says $1."],
            Apart(drawn with { Home = Reading.ReadSurface.Redrawn(drawn.Home, Breakout(SameFigures.WaitingCost), "$1") }));
        Assert.Equal(
            ["Breakout on the S&P 400, free cash: Accounts, its own page, Home and Orders say $100,000; Plans says $2."],
            Apart(drawn with { Plans = Reading.ReadSurface.Redrawn(drawn.Plans, Breakout(SameFigures.Cash), "$2") }));
        Assert.Equal(
            ["Breakout on the S&P 400, orders waiting: Accounts, its own page, Home and Plans say 3; Orders says 9."],
            Apart(drawn with { Orders = Reading.ReadSurface.Redrawn(drawn.Orders, Breakout(SameFigures.Waiting), "9 waiting orders") }));

        // A strategy's line gone from one page, and every line gone from one that still lists its orders.
        Assert.Equal(
            [
                "Breakout on the S&P 400, orders waiting: Accounts, its own page, Home and Plans say 3; Orders does not say.",
                "Breakout on the S&P 400, free cash: Accounts, its own page, Home and Plans say $100,000; Orders does not say.",
                "Breakout on the S&P 400, what its waiting orders would all cost: its own page, Home and Plans say $25,000; Orders does not say.",
            ],
            Apart(drawn with { Orders = Regex.Replace(drawn.Orders, $"<li data-strategy=\"{BreakoutRule.Name}\">.*?</li>", string.Empty) }));
        Assert.Equal(3 * EveryStrategy.Length, Apart(drawn with { Plans = Regex.Replace(drawn.Plans, "<div class=\"wait-cash\">.*?</div>", string.Empty) }).Length);

        // Plans of a night that kept no strategy's card lists no plan, and owes nothing.
        Assert.Equal([], Apart(drawn with { Plans = "<section class=\"card\" data-card=\"one-minute\"></section>" }));

        // The night of the 5th: BROB opened at $49.00 and its account bought 204 shares, a tenth of it, for $9,996.00 and $6.45 of its
        // 0.129% round trip. What it is worth now sizes the other two at 124 shares and 199. The three books' orders were bought, so no
        // line is left of theirs.
        NextNight(store, ("BROB", 49m));
        store.Execute(string.Join("\n", MoreBreakouts.SelectMany(order => new[] { BarOf(order.Ticker, OrderReadDay, order.Close), MoveOf(order.Ticker, OrderReadDay) })));
        await NightWorked(store, OrderReadDay);

        var after = await PagesOfTheMidCaps(store, InNewYork(OrderReadDay, 21, 30));

        // The night before, opened again, keeps what its own orders were and would have cost, and its counts lead to no page of tonight.
        using (var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(OrderReadDay, 21, 40), SessionZones.UnitedStates)))
        {
            using var client = host.CreateClient();

            foreach (var page in new[] { "home", "tonight" })
            {
                var before = await client.GetStringAsync($"/screens/{page}/{Day(OrderReadNight)}?universe=400");

                Assert.True(CashLines(before) == lines, CashLines(before));
                Assert.DoesNotContain("data-count", Regex.Match(before, "<div class=\"wait-cash\">.*?</div>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
            }
        }

        lines = """
            Bounce in an uptrend has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            Breakout has $89,998 free cash. Its 2 waiting orders would cost up to $14,910 if all were bought.
            Strong earnings has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            Short-term dip has $100,000 free cash. Its 1 waiting order would cost up to $10,000 if it was bought.
            """.ReplaceLineEndings("\n");

        Assert.All([after.Home, after.Plans, after.Orders, string.Concat(after.Own)], page => Assert.True(CashLines(page) == lines, CashLines(page)));
        Assert.Equal([], Apart(after));

        var apart = Apart(after with { Accounts = Reading.ReadSurface.Redrawn(after.Accounts, Breakout(SameFigures.Cash), "$100,000") });

        Assert.True(
            apart.SequenceEqual(
            [
                "Breakout on the S&P 400, free cash: Accounts says $100,000; its own page, Home, Orders and Plans say $89,998.",
                "The strategies together on the S&P 400, free cash: the total on Accounts says $676,489, and its rows come to $686,491.",
            ]),
            string.Join("\n", apart));
    }

    // The AI stock picker's order and its trained partner's, each placed on the night: 99 shares at the $101.00 it pays at most.
    [Fact]
    public async Task ThePickersAccountAndItsPartnersEachSetTheirFreeCashBesideWhatTheirOrderWouldCost()
    {
        using var store = await PagedOrderStore();

        await ChangesOf(store, OrderReadNight);

        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(OrderReadNight, 21, 30), SessionZones.UnitedStates));
        using var client = host.CreateClient();

        async Task<string> Said(string account) => PartOf(await client.GetStringAsync("/screens/judge-trades?universe=500" + account), "<div class=\"wait-cash\">.*?</div>");

        const string Line = "This account has $100,000 free cash. Its 1 waiting order, placed on 4 Jan, would cost up to $9,999 if it was bought.";

        Assert.Equal((Line + MarkRenderer.NoCashLeft, Line + MarkRenderer.NoCashLeft), (await Said(string.Empty), await Said("&account=partner")));
    }
}
