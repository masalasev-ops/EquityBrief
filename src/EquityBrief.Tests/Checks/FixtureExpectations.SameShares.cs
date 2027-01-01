using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// One order, one count of shares: the constructed store's orders of every strategy, three of them one strategy's, read on every page
// that draws them on the night they wait and the night after one is bought. Every count a page says of an order is its account's own,
// on its plan, in the plan's fold, on Home, on its strategy's page, on Orders and on its stock's page with the short version, and
// a page that says another count of it is named by the nightly check or the sweep.
// see: Every page gives an order the shares its strategy's own account buys
public partial class FixtureExpectations
{
    static readonly string[] OrderedStocks = ["BROB", "BROD", "BROE", "DIPB", "DRIB", "HEVB", "IMPB", "PULB", "QUAB"];

    static async Task<Dictionary<string, string>> OrderPagesAt(TemporaryStore store, DateTimeOffset at)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, route) in new[] { ("Plans", "tonight"), ("Home", "home"), ("Orders", "paper/orders"), ("Accounts", "paper/accounts") }
            .Concat(EveryStrategy.Select(family => (StrategyNames.Of(family), "paper/rule/" + family)))
            .Concat(OrderedStocks.Select(stock => (stock, "chart/" + stock))))
        {
            pages[name] = await client.GetStringAsync($"/screens/{route}?universe=400");
        }

        return pages;
    }

    // Each order or trade a page marks a count of shares of, by its stock, with every count it says of it.
    static string SharesMarked(string page) => string.Join(", ", SiteSweep.FactsDrawn(page).Where(fact => SiteSweep.SharesIn(fact) is not null)
        .GroupBy(fact => fact.Key.Split('|')[1], StringComparer.Ordinal).OrderBy(order => order.Key, StringComparer.Ordinal)
        .Select(order => order.Key + " " + string.Join(" and ", order.Select(SiteSweep.SharesIn).Distinct())));

    // Every count of shares a stretch of markup says in its own words, marked or not, but for the million that change hands on each
    // constructed day.
    static string SharesWorded(string markup) => string.Join(", ", Regex.Matches(WebUtility.HtmlDecode(Regex.Replace(markup, "<[^>]+>", " ")), @"\b(\d[\d,]*) shares?\b").Select(said => said.Groups[1].Value).Where(count => count != "1,000,000").Distinct().Order(StringComparer.Ordinal));

    [Fact]
    public async Task EveryPageThatDrawsAnOrderStatesTheSharesItsStrategysOwnAccountBuys()
    {
        using var store = await ThreeOrdersOfOneStrategy();

        await ChangesOf(store, OrderReadNight);

        // The evening of 4 January: a tenth of each account at $50.00, a hundredth of it at risk for BROD, whose stop is $8.00 under its
        // $40.00, and a 22nd of a book's at the $101.00 its range allows at most. Home's new idea waiting for a price draws its prices
        // alone, and Orders the night's own orders.
        var pages = await OrderPagesAt(store, InNewYork(OrderReadNight, 21, 30));

        Assert.Equal(
            """
            Plans: BROB 200, BROD 125, BROE 200, DIPB 200, DRIB 200, HEVB 45, IMPB 45, PULB 200, QUAB 45
            Home: BROB 200, BROD 125, DIPB 200, DRIB 200, HEVB 45, IMPB 45, PULB 200, QUAB 45
            Orders: BROE 200, HEVB 45, IMPB 45, QUAB 45
            Accounts: 
            Bounce in an uptrend: PULB 200
            Breakout: BROB 200, BROD 125, BROE 200
            Strong earnings: DRIB 200
            Short-term dip: DIPB 200
            Sector heavyweights: HEVB 45
            Quality at a fair price: QUAB 45
            Fundamentals: IMPB 45
            BROB: BROB 200
            BROD: BROD 125
            BROE: BROE 200
            DIPB: DIPB 200
            DRIB: DRIB 200
            HEVB: HEVB 45
            IMPB: IMPB 45
            PULB: PULB 200
            QUAB: QUAB 45
            """.ReplaceLineEndings("\n"),
            string.Join("\n", pages.Select(page => page.Key + ": " + SharesMarked(page.Value))));

        SaysNoOtherCount(pages);

        // What an order comes to is said to be the most it can where it buys anywhere in a range, and the sum itself where it waits at a
        // price, in the plan's fold and in the short version beside it.
        static string[] ComesTo(string page) => [.. Regex.Matches(WebUtility.HtmlDecode(Regex.Replace(page, "<[^>]+>", string.Empty)), @"\b\d+ shares(?: at (?:up to )?\$[\d.]+)?, (?:a position of )?(?:up to )?\$\d+(?:,\d{3})*").Select(said => said.Value).Distinct()];

        Assert.Equal(["45 shares at up to $101.00, a position of up to $4,545"], ComesTo(pages["HEVB"]));
        Assert.Equal(["200 shares at $50.00, a position of $10,000", "200 shares, $10,000"], ComesTo(pages["BROE"]));

        // The night of the 5th: BROB opened at $49.00 and its account bought 204 shares, a tenth of it. What the account is worth now
        // sizes its other two orders at 124 shares and 199, and each book bought its 45 at $100.00.
        NextNight(store, ("BROB", 49m));
        store.Execute(string.Join("\n", MoreBreakouts.SelectMany(order => new[] { BarOf(order.Ticker, OrderReadDay, order.Close), MoveOf(order.Ticker, OrderReadDay) })));
        await NightWorked(store, OrderReadDay);

        var after = await OrderPagesAt(store, InNewYork(OrderReadDay, 21, 30));

        Assert.Equal(
            """
            Plans: BROB 204, BROD 124, BROE 199, DIPB 200, DRIB 200, HEVB 45, IMPB 45, PULB 200, QUAB 45
            Home: BROB 204, BROD 124, BROE 199, DIPB 200, DRIB 200, HEVB 45, IMPB 45, PULB 200, QUAB 45
            Orders: BROB 204, HEVB 45, IMPB 45, QUAB 45
            Accounts: BROB 204, HEVB 45, IMPB 45, QUAB 45
            Bounce in an uptrend: PULB 200
            Breakout: BROB 204, BROD 124, BROE 199
            Strong earnings: DRIB 200
            Short-term dip: DIPB 200
            Sector heavyweights: HEVB 45
            Quality at a fair price: QUAB 45
            Fundamentals: IMPB 45
            BROB: BROB 204
            BROD: BROD 124
            BROE: BROE 199
            DIPB: DIPB 200
            DRIB: DRIB 200
            HEVB: HEVB 45
            IMPB: IMPB 45
            PULB: PULB 200
            QUAB: QUAB 45
            """.ReplaceLineEndings("\n"),
            string.Join("\n", after.Select(page => page.Key + ": " + SharesMarked(page.Value))));
        SaysNoOtherCount(after);

        // Another count, drawn in the fold of a plan, is named by the nightly check on Plans, and by the sweep on a stock's own page, in
        // its card's fold and in the short version beside it.
        static string Planted(string page, string mark, string count) => Regex.Replace(page, mark, match => match.Value.Replace(count + " shares", "333 shares", StringComparison.Ordinal));

        (string Page, string Html)[] listed = [.. new[] { "Breakout", "Home", "Plans" }.Select(name => (name, after[name]))];

        Assert.Equal([], FiguresProof.Shares("MID", listed));
        Assert.Equal(
            ["BROE, New high on the S&P 400, placed 4 Jan: Breakout, Home and Plans say 199 shares; Plans says 333 shares"],
            FiguresProof.Shares("MID", [.. listed[..2], ("Plans", Planted(after["Plans"], "<p class=\"card-money\"[^>]*data-key=\"[^\"]*\\|BROE\\|.*?</p>", "199"))]).Select(line => line.Words.TrimEnd('.')));

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderReadDay, 21, 30), SessionZones.UnitedStates));
        var placed = await read.OrderStatusesAsync("MID", OrderReadNight, AccountSettings.Example);
        var told = "the waiting order BROE of 2027-01-04, New high on the S&P 400 is drawn with its shares at 333, and its account says 200";

        Assert.Equal([], SiteSweep.TradeFacts(pages["BROE"], placed));
        Assert.Equal([told], SiteSweep.TradeFacts(Planted(pages["BROE"], "<li data-line=\"size\".*?</li>", "200"), placed));
        Assert.Equal([told], SiteSweep.TradeFacts(Planted(pages["BROE"], "<p class=\"card-money\".*?</p>", "200"), placed));

        // A line of the shares names its order and is no plan of it, so a page that lost the plan is told it is not drawn.
        Assert.Equal([], SiteSweep.PlansDrawn("BROE", pages["BROE"], placed));
        Assert.Contains("New high on the S&P 400's plan placed 4 Jan is not drawn", Assert.Single(SiteSweep.PlansDrawn("BROE", Regex.Replace(pages["BROE"], "<article class=\"sk-plan.*?</article>", string.Empty, RegexOptions.Singleline), placed)), StringComparison.Ordinal);
    }

    // A night whose list of what filled says another count of BROB's shares than its account bought, which Orders draws: the check the night
    // runs counts it once, names it with what each page says, and tells the phone.
    [Fact]
    public async Task TheNightsCheckCountsAnOrderTwoPagesGiveOtherSharesAndTellsIt()
    {
        using var store = await ThreeOrdersOfOneStrategy();

        await ChangesOf(store, OrderReadNight);
        NextNight(store, ("BROB", 49m));
        store.Execute(string.Join("\n", MoreBreakouts.SelectMany(order => new[] { BarOf(order.Ticker, OrderReadDay, order.Close), MoveOf(order.Ticker, OrderReadDay) })));
        await NightWorked(store, OrderReadDay);

        foreach (var trigger in FamilyRows(store, "SELECT name FROM sqlite_master WHERE type = 'trigger' AND tbl_name = 'order_change';"))
        {
            store.Execute($"DROP TRIGGER {trigger};");
        }

        store.Execute("UPDATE order_change SET row = json_set(row, '$.Shares', 333) WHERE session_date = '2027-01-05' AND ticker = 'BROB';");

        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(OrderReadDay, 21, 30), SessionZones.UnitedStates));
        using var client = host.CreateClient();
        using var said = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(PicksProof.Route + "?format=both"));
        var (text, result) = (said.RootElement.GetProperty("text").GetString()!, PicksProofResult.Read(said.RootElement.GetProperty("result").GetString()!)!);

        const string Told = "BROB, New high on the S&P 400, placed 21 Dec: Accounts, its own page, Home and Plans say 204 shares; Orders says 333 shares";

        Assert.Equal([Told], text.Split('\n').Select(line => line.Trim()).Where(line => line.Contains(" shares", StringComparison.Ordinal)));
        Assert.EndsWith("picks-proof mismatches: 1", text.TrimEnd(), StringComparison.Ordinal);
        Assert.Equal([new PicksProofLine("MID", "BROB", Told)], result.Lines);
        Assert.Contains("- " + Told, result.Message(), StringComparison.Ordinal);
    }

    // Every count of shares a page says is the count it marks of one of its orders, in a fold as beside its plan.
    static void SaysNoOtherCount(Dictionary<string, string> pages) => Assert.All(pages, page => Assert.True(
        SharesWorded(page.Value).Split(", ", StringSplitOptions.RemoveEmptyEntries).All(count => SharesMarked(page.Value).Split(", ").Any(order => order.EndsWith(" " + count, StringComparison.Ordinal))),
        page.Key + " says " + SharesWorded(page.Value) + " shares, and marks " + SharesMarked(page.Value)));

    // An account of $95,000 on a plan buying at $100.00: with a stop $5.00 under it a hundredth of the account is $950, 190 shares, and
    // a tenth of it 95; with one $20.00 under it 47 shares, $940 at risk. A 22nd of it is 43 shares, whatever stop the book's exit
    // places. An order's own 65 shares stand whatever the account would buy now.
    [Fact]
    public void APlanIsSizedAsItsStrategysOwnAccountBuysItAndAnOrderKeepsItsOwnShares()
    {
        var accounts = new RuleAccounts(new AccountSettings(100_000m, 1m, 0.5m), new Dictionary<string, decimal>(StringComparer.Ordinal) { ["pullback"] = 95_000m, [QualityRule.Name] = 95_000m, [DriftRule.Name] = 0m });
        var order = Waiting("AWK", new DateOnly(2026, 12, 23), 100m, 65);

        Assert.Equal(new PositionPlan(95, 475m, 9_500m, 0.1m, 9.5m, true, false), accounts.SizeOf("pullback", null, 100m, 95m, null, 0.1m));
        Assert.Equal(new PositionPlan(47, 940m, 4_700m, 4_700m / 95_000m, null, false, false), accounts.SizeOf("pullback", null, 100m, 80m, null));
        Assert.Equal(new PositionPlan(43, 4_300m, 4_300m, 4_300m / 95_000m, null, false, true), accounts.SizeOf(QualityRule.Name, null, 100m, 80m, 22));
        Assert.Equal(new PositionPlan(65, 325m, 6_500m, 6_500m / 95_000m, 6.5m, true, false), accounts.SizeOf("pullback", order, 100m, 95m, null, 0.1m));
        Assert.Equal(new PositionPlan(65, 6_500m, 6_500m, 6_500m / 95_000m, null, false, true), accounts.SizeOf(QualityRule.Name, order, 100m, 80m, 22));

        // A strategy that runs no account, one whose account is worth nothing, a plan with no price, and one under a single share.
        Assert.Null(accounts.SizeOf(BreakoutRule.Name, order, 100m, 95m, null));
        Assert.Null(accounts.SizeOf(DriftRule.Name, null, 100m, 95m, null));
        Assert.Null(accounts.SizeOf("pullback", order, null, 95m, null));
        Assert.Null(accounts.SizeOf("pullback", null, 9_600m, 9_500m, null));
    }

    // Two accounts of $100,000 over the first three days of January, both begun on the 5th: the bounce's bought 350 shares at $100.00 and
    // holds $60,000 of cash beside $35,000 of them, and the breakout's bought nothing. The fund closed at $50.00, $100.00 and $110.00, so it
    // made 10% from the day the two began and 120% from the day before.
    // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
    [Fact]
    public void AnIndexsAccountsAreReadAtWhatTheyHoldAndSetBesideTheFundFromTheDayTheFirstBegan()
    {
        DateOnly first = new(2027, 1, 4), began = new(2027, 1, 5), night = new(2027, 1, 6);
        var trade = new PaperTrade("AAA", began, 100m, 90m, null, null, 0m, 1, Listed: first);

        PaperAccountView View(string family, string standing, PaperWalk? walk) =>
            new(standing + "-" + family, family, standing, standing, "words", "not tested", null, "risks", [], walk, walk?.Trades.Count ?? 0, 0, null, began);

        PaperWalk Walk(decimal cash, decimal invested, params PaperTaken[] taken) =>
            new([(began, 100_000m), (night, cash + invested)], taken, taken.Length, 0, 0, null, null, null, null, null, []) { Cash = cash, Invested = invested };

        var worked = new PaperWorked(
            new PaperSources([], [], [], [], null),
            [],
            [
                View(SetupFamilies.Pullback, PaperAccountView.Variant, Walk(1m, 1m)),
                View(SetupFamilies.Pullback, PaperAccountView.Live, Walk(60_000m, 35_000m, new PaperTaken(trade, 350, null))),
                View(BreakoutRule.Name, PaperAccountView.Live, Walk(100_000m, 0m)),
                View(DriftRule.Name, PaperAccountView.Live, null),
            ],
            new Dictionary<(string, DateOnly), decimal> { [("AAA", began)] = 100m, [("AAA", night)] = 100m },
            new Dictionary<DateOnly, decimal> { [first] = 50m, [began] = 100m, [night] = 110m },
            [first, began, night],
            new Dictionary<string, PaperStockRow>(StringComparer.Ordinal));

        Assert.Equal(
            [("breakout", 100_000m), ("drift", 100_000m), ("pullback", 95_000m)],
            RuleAccounts.Of(worked, AccountSettings.Example).Worth.OrderBy(account => account.Key, StringComparer.Ordinal).Select(account => (account.Key, account.Value)));

        var standings = IndexStandings.Of("GSPC", night, worked, AccountSettings.Example, TradesCaused.Of([], worked.Sessions, (_, _) => null));

        Assert.Equal((began, 0.10), (standings.From, double.Round(standings.Together.Fund!.Value, 9)));
        Assert.All(standings.Strategies, strategy => Assert.Null(strategy.Account.StocksAgainst));
    }

    // The plan of a pick its account placed no order on says what the account would buy, and one that reached its price or is never
    // placed what it would have. A trade the account holds, drawn with no record of its shares, states none.
    [Theory]
    [InlineData(PlanEntryView.New, false, "On the rule's account 95 shares, $9,500, risking $475, before trading costs if it is bought")]
    [InlineData(PlanEntryView.Waiting, false, "On the rule's account 95 shares, $9,500, risking $475, before trading costs if it is bought")]
    [InlineData(PlanEntryView.New, true, "On the rule's account 95 shares, $9,500, risking $475, before trading costs had it been bought")]
    [InlineData(PlanEntryView.Reached, false, "On the rule's account 95 shares, $9,500, risking $475, before trading costs had it been bought")]
    [InlineData(PlanEntryView.Held, false, "")]
    [InlineData(PlanEntryView.BoughtToday, false, "")]
    public void APlanWithNoOrderSaysWhatItsAccountWouldBuy(string group, bool neverPlaced, string said)
    {
        var night = new DateOnly(2026, 12, 23);
        var accounts = new RuleAccounts(AccountSettings.Example, new Dictionary<string, decimal>(StringComparer.Ordinal) { ["pullback"] = 95_000m });
        var card = new DecisionCardView("GSPC", night, "pullback", "AWK", "The pullback", 100m, 95m, 110m, [], null, Cap: 20) { NotPlaced = neverPlaced ? OrderGates.TooClose : null };
        var plan = new MarkRenderer().PlanArticle(new PlanEntryView(group, "pullback", "AWK") { Card = card, Close = 100m }, night, shown: true, accounts: accounts);
        var figure = Regex.Match(plan, "<div data-figure=\"rule-account\">.*?</div>", RegexOptions.Singleline).Value;

        Assert.Equal(said, Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(figure, "<[^>]+>", " ")), "\\s+", " ").Trim());
        Assert.DoesNotContain("data-fact", figure, StringComparison.Ordinal);

        // With no account to read, no figure is drawn at all.
        Assert.DoesNotContain("rule-account", new MarkRenderer().PlanArticle(new PlanEntryView(group, "pullback", "AWK") { Card = card, Close = 100m }, night, shown: true), StringComparison.Ordinal);
    }
}
