using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-02, Stage E, item 17: a stock has one page, its chart page, opening on every plan and trade of
// it in every account off the one read of every order's state, the chart drawing the one chosen and a flag on each night it was
// picked, every time it qualified beneath; its own provisional plan only where none is live; and a trail saying where it was opened
// from. The mockup's three cases, worked by hand.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
public partial class ReadSurface
{
    internal static string[] StockPageRows =>
    [
        CheckReach.Key("15.22 Chart", "Its plans and trades now"),
        CheckReach.Key("15.22 Chart", "Its flags"),
        CheckReach.Key("15.22 Chart", "Every time it qualified"),
        CheckReach.Key("15.7 Tonight", "A plan's place in its list"),
    ];

    static readonly DateOnly StockNight = new(2026, 12, 2);

    static OrderStatus StockState(string who, DateOnly listed, string kind, string? family) => new("GSPC", who, "COP", listed, kind) { Family = family };

    // COP on 2 Dec: the pullback's order of 27 Nov waiting at 117.27, met again on 1 Dec as its card said and on 2 Dec as its account
    // held the place; the picker's pick of 25 Nov bought at 110 and up a tenth; and three ended: an order of 12 Nov that never filled,
    // a drift order of 10 Nov never placed, and a pullback trade of 3 Nov bought at 100 with its stop at 95 and sold at 112.
    static OrderStatusBook StockBook()
    {
        var pullback = SetupNames.WhoOf("pullback", "S&P 500");
        var drift = SetupNames.WhoOf("drift", "S&P 500");

        return new OrderStatusBook(StockNight, true,
        [
            StockState(pullback, new(2026, 11, 27), OrderStatus.Waiting, "pullback") with { Revision = "Revision 7", Price = 117.27m, LastDay = new(2026, 12, 26), Stop = 109.10m, TakeProfit = 131.40m, Shares = 85, Money = "85 shares, $9,968, risking $694" },
            StockState(pullback, StockNight, OrderStatus.NotBought, "pullback") with { RawReason = Core.Cards.PaperAccount.HeldAlready, Reason = "the account holds this stock already", On = StockNight },
            StockState(OrderChanges.Picker + " on the S&P 500", new(2026, 11, 25), OrderStatus.Bought, null) with { BoughtOn = new(2026, 11, 27), Paid = 110m, Shares = 45, Stop = 104m, TakeProfit = 125m, On = new(2026, 11, 27), Money = "45 shares, $4,950, risking $270" },
            StockState(pullback, new(2026, 11, 12), OrderStatus.NotBought, "pullback") with { Reason = "its price never came down to it", RawReason = "its price never came down to it", On = new(2026, 11, 20) },
            StockState(drift, new(2026, 11, 10), OrderStatus.NotBought, "drift") with { Reason = "its stop was too close to its buy price, so it was not placed", RawReason = OrderGates.TooClose, On = new(2026, 11, 10) },
            StockState(pullback, new(2026, 11, 3), OrderStatus.Sold, "pullback") with { BoughtOn = new(2026, 11, 4), Paid = 100m, Shares = 100, Stop = 95m, TakeProfit = 112m, On = new(2026, 11, 9), SoldAt = 112m, Reason = "its take-profit" },
            new OrderStatus("GSPC", pullback, "PSX", new(2026, 11, 27), OrderStatus.Waiting) { Family = "pullback", Price = 50m },
        ]);
    }

    static StockPlansView StockOf(OrderStatusBook book, string? chosen = null, NearestNight? nearest = null) =>
        StockPlans.Of("COP", book, 121m, [new MetAgainNight("pullback", new(2026, 12, 1), "GSPC")], nearest, chosen, state => state.Kind == OrderStatus.Waiting ? "Past orders like it filled 62% of the time." : null, "500");

    [Fact]
    public void EachPlanAndTradeOfAStockIsACardAndEveryTimeItWasPickedARow()
    {
        var stock = StockOf(StockBook());
        const string Order = "bounce-in-an-uptrend-on-the-s-p-500-2026-11-27";
        const string Pick = "the-ai-stock-picker-on-the-s-p-500-2026-11-25";

        // The rule's order first and chosen, the picker's own account after it; no other stock's.
        Assert.Equal([Order, Pick], stock.Live.Select(plan => plan.Key));
        Assert.Equal(Order, stock.Chosen);
        Assert.Equal(Pick, StockOf(StockBook(), Pick).Chosen);
        Assert.Equal(Order, StockOf(StockBook(), "a-plan-no-longer-live").Chosen);
        Assert.Null(stock.Closest);

        var cards = WebUtility.HtmlDecode(new MarkRenderer().StockPlans(stock));
        var order = Regex.Match(cards, "<article class=\"sk-plan on.*?</article>").Value;
        var pick = Regex.Match(cards, "<article class=\"sk-plan\".*?</article>").Value;

        Assert.Contains($"data-plan-set=\"{Order}\" role=\"button\" tabindex=\"0\" aria-pressed=\"true\" data-state=\"waiting\" data-key=\"Bounce in an uptrend on the S&P 500|COP|2026-11-27\"", order, StringComparison.Ordinal);
        Assert.Contains("<p class=\"sk-state\" data-kind=\"waiting\">Waiting to buy</p><h3>Bounce in an uptrend</h3><p class=\"sk-placed\" data-placed>Waiting since 27 Nov · placed by Bounce in an uptrend revision 7 · met the rules again 1 Dec, no second order</p>", order, StringComparison.Ordinal);
        Assert.DoesNotContain("sk-note", order, StringComparison.Ordinal);
        Assert.Contains("<dt>Buy limit</dt><dd>$117.27 until 26 Dec</dd><dt>On the rule's account</dt><dd><span data-fact=\"money\">85 shares, $9,968, risking $694, before trading costs</span></dd><dt>Sells at the next open after a close below its stop · at or above its take-profit</dt><dd data-exits-of=\"Bounce in an uptrend on the S&P 500|COP|2026-11-27\" data-exit-stop=\"109.10\" data-exit-take-profit=\"131.40\"><span class=\"loss\" data-fact=\"stop\">$109.10</span> · <span class=\"gain\" data-fact=\"take-profit\">$131.40</span></dd>", order, StringComparison.Ordinal);

        // The label naming both exits is wider than the card, so the column of values keeps its own width and the label wraps.
        var columns = Assert.Single(Regex.Matches(EquityBrief.Web.App.Stylesheet.Css, @"\.sk-plan dl\{[^}]*grid-template-columns:([^;]+);")).Groups[1].Value;

        Assert.Equal("minmax(36%,1fr) fit-content(60%)", columns);
        Assert.Contains("Past orders like it filled 62% of the time.", order, StringComparison.Ordinal);
        Assert.Contains("Shown on the chart</span> · <a href=\"#/plans/COP?universe=500\">The full plan</a>", order, StringComparison.Ordinal);
        Assert.DoesNotContain("Price now", order, StringComparison.Ordinal);
        Assert.DoesNotContain("<dt>Bought</dt>", order, StringComparison.Ordinal);

        Assert.Contains("data-kind=\"bought\">Still held</p><h3>The AI stock picker</h3><p class=\"sk-placed\" data-placed>Bought 27 Nov in its own account · still held</p>", pick, StringComparison.Ordinal);

        // 121 over 110 is a tenth up, and 45 shares at $11.00 each $495; held 27 and 30 Nov and 1 and 2 Dec.
        Assert.Contains("<dt>Price now</dt><dd data-now>$121.00 · +10.0% in price since it was bought · +$495 before trading costs</dd><dt>On its account</dt><dd><span data-fact=\"money\">45 shares, $4,950, risking $270, before trading costs</span></dd><dt>Held</dt><dd data-held>4 trading days</dd>", pick, StringComparison.Ordinal);
        Assert.Contains("Press to show it on the chart", pick, StringComparison.Ordinal);

        // Every time it was picked, the newest first, the rest than five folded: (112 - 100) / (100 - 95) is 2.40 for each $1 risked.
        Assert.Equal(
            [
                "2 Dec | Bounce in an uptrend | Met the rules again; its order of 27 Nov still waiting | open",
                "1 Dec | Bounce in an uptrend | Met the rules again; its order of 27 Nov still waiting | open",
                "27 Nov | Bounce in an uptrend | Waiting to buy at $117.27 | open",
                "25 Nov | The AI stock picker | Bought 27 Nov at $110.00 | +10.0% in price, so far",
                "12 Nov | Bounce in an uptrend | Not bought by 20 Nov: its price never came down to it | no trade",
                "10 Nov | Strong earnings | Not placed: its stop was too close to its buy price | no trade",
                "3 Nov | Bounce in an uptrend | Bought 4 Nov at $100.00, sold 9 Nov at $112.00 on its take-profit | +$2.40 per $1 risked",
            ],
            stock.Every.Select(plan => $"{plan.Listed:d MMM} | {plan.Rule} | {plan.What} | {plan.Result}"));

        var history = WebUtility.HtmlDecode(new MarkRenderer().EveryTimeItQualified(stock));

        Assert.Contains("data-qualified=\"7\">7 times since 3 Nov.</p>", history, StringComparison.Ordinal);
        Assert.Equal(5, Regex.Matches(history[..history.IndexOf("<details", StringComparison.Ordinal)], "<tr data-plan-of=").Count);
        Assert.Contains("<details class=\"qualified-more\"><summary>2 earlier</summary>", history, StringComparison.Ordinal);
    }

    // K1, a stock two indexes hold plans for: the S&P 500's pullback listed it on 19 Nov and bought it on 24 Nov and the S&P 400's
    // ordered it on 24 Nov, and the rules met it again, the 400's on 25 Nov and the 500's on 20 and 27 Nov. Each of those rows
    // names its own index, as the rows beside it do, and reads its own index's order or trade as the one standing, the order on a
    // night before it bought and the trade after; each card names the nights its own index's rule met it again and not the
    // other's. On a page of one index no row names it.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void ANightTheRulesWereMetAgainNamesItsIndexOnAPageOfTwoAndReadsThatIndexsOwnPlan()
    {
        OrderStatus Of(string index, string name, DateOnly listed, string kind) => new(index, SetupNames.WhoOf("pullback", name), "K1", listed, kind) { Family = "pullback" };
        var large = Of("GSPC", "S&P 500", new(2026, 11, 19), OrderStatus.Bought) with { BoughtOn = new(2026, 11, 24), Paid = 200m, Shares = 10 };
        var middle = Of("MID", "S&P 400", new(2026, 11, 24), OrderStatus.Waiting) with { Price = 190m };
        MetAgainNight[] again = [new("pullback", new(2026, 11, 20), "GSPC"), new("pullback", new(2026, 11, 25), "MID"), new("pullback", new(2026, 11, 27), "GSPC")];

        StockPlansView Page(params OrderStatus[] states) => StockPlans.Of("K1", new OrderStatusBook(StockNight, true, states), 205m, [.. again.Where(night => states.Any(state => state.Index == night.Index))], null, null, _ => null, "400");
        string[] Again(StockPlansView page) => [.. page.Every.Where(plan => plan.Flag == "met again").Select(plan => $"{plan.Rule} | {plan.What}")];

        var both = Page(large, middle);

        Assert.Equal(
            [
                "Bounce in an uptrend on the S&P 500 | Met the rules again while its trade of 24 Nov was held",
                "Bounce in an uptrend on the S&P 400 | Met the rules again; its order of 24 Nov still waiting",
                "Bounce in an uptrend on the S&P 500 | Met the rules again; its order of 19 Nov still waiting",
            ],
            Again(both));
        Assert.Contains("met the rules again 27 Nov", both.Live.Single(plan => plan.Kind == OrderStatus.Bought).Placed, StringComparison.Ordinal);
        Assert.Contains("met the rules again 25 Nov", both.Live.Single(plan => plan.Kind == OrderStatus.Waiting).Placed, StringComparison.Ordinal);
        Assert.Equal(both.Every.Count, both.Every.Select(plan => plan.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(["Bounce in an uptrend | Met the rules again; its order of 24 Nov still waiting"], Again(Page(middle)));
    }

    // COP on the S&P 500's pullback, whose revision 6 ran 1 to 20 Nov and revision 7 runs from 21 Nov: revision 6 bought it on 19
    // Nov at 100 on an order at 101.50 with its stop placed from the fill 0.15 under, half a typical day of 2.00 being 1.00, as
    // MO's second trade was bought, and earlier bought on 6 Nov at 90 and sold on 12 Nov at 95; revision 7 bought it on 27 Nov at
    // 101 while revision 6 held it, and again on 1 Dec at 103 while it held its own. Each card names the revision that bought it
    // and its state; the replaced revision's trades say they run, or ran, to their own exits in its record; of revision 7's two the
    // second alone says it was bought again, since what revision 6 holds is in another account; and only the first, listed before
    // 1 Dec, says how close its stop sits under its buy, the order's price above it read for none of it.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void EachCardNamesTheRevisionThatBoughtItAndAReplacedRevisionsTradeRunsToItsOwnExit()
    {
        var night = new DateOnly(2026, 12, 4);
        PaperTrade[] trades =
        [
            new PaperTrade("COP", new DateOnly(2026, 11, 6), 90m, 85m, new DateOnly(2026, 11, 12), 95m, null, 1, Listed: new DateOnly(2026, 11, 5), Target: 95m) { TypicalDay = 2.0 },
            new PaperTrade("COP", new DateOnly(2026, 11, 19), 100m, 99.85m, null, null, null, 1, Listed: new DateOnly(2026, 11, 18), Target: 110m) { TypicalDay = 2.0, OrderPrice = 101.50m },
            new PaperTrade("COP", new DateOnly(2026, 11, 27), 101m, 95m, null, null, null, 1, Listed: new DateOnly(2026, 11, 25), Target: 112m) { TypicalDay = 2.0 },
            new PaperTrade("COP", new DateOnly(2026, 12, 1), 103m, 97m, null, null, null, 1, Listed: new DateOnly(2026, 11, 30), Target: 114m) { TypicalDay = 2.0 },
        ];
        var rules = new AccountOrders(SetupNames.WhoOf("pullback", "S&P 500"), false, trades, [], "pullback")
        {
            Walked = [.. trades.Select(trade => new PaperTaken(trade, 10, null))],
            Revisions = [new RevisionView(6, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 20), null), new RevisionView(7, new DateOnly(2026, 11, 21), null, null)],
        };
        var states = OrderStatuses.Of(new IndexOrders("GSPC", "S&P 500", [], [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal)), night, true);
        var stock = StockPlans.Of("COP", new OrderStatusBook(night, true, states), 102m, [], null, null, _ => null, "500");
        StockPlanView Live(int listed) => stock.Live.Single(plan => plan.Listed == new DateOnly(2026, 11, listed));

        Assert.Equal(("Revision 6", true, 0.15m), states.Where(state => state.Listed == new DateOnly(2026, 11, 18)).Select(state => (state.Revision, state.Replaced, state.CloseStop)).Single());
        Assert.Equal(("Revision 7", false, (decimal?)null), states.Where(state => state.Listed == new DateOnly(2026, 11, 25)).Select(state => (state.Revision, state.Replaced, state.CloseStop)).Single());

        Assert.Equal("Bought 19 Nov by Bounce in an uptrend revision 6 · still held", Live(18).Placed);
        Assert.Equal(
            [
                "Bought by Bounce in an uptrend revision 6, which a later revision has replaced; it runs to its own exit and counts in Bounce in an uptrend revision 6's record.",
                "Its stop is only $0.15 under its buy; orders placed from 1 Dec refuse a stop this close.",
            ],
            Live(18).Notes);

        Assert.Equal("Bought 27 Nov by Bounce in an uptrend revision 7 · still held", Live(25).Placed);
        Assert.Empty(Live(25).Notes);
        Assert.Equal("Bought 1 Dec by Bounce in an uptrend revision 7 · still held", Live(30).Placed);
        Assert.Equal([OrderStatuses.AgainLeftOut + "."], Live(30).Notes);

        var sold = Assert.Single(Assert.Single(stock.Accounts).Sold);

        Assert.Equal("Bought 6 Nov by Bounce in an uptrend revision 6 · sold 12 Nov", sold.Placed);
        Assert.Equal(["Bought by Bounce in an uptrend revision 6, which a later revision has replaced; it ran to its own exit and counts in Bounce in an uptrend revision 6's record."], sold.Notes);

        // Drawn as worded beneath each card, and the sold trade beneath the live ones under its own heading.
        var cards = WebUtility.HtmlDecode(new MarkRenderer().StockPlans(stock));

        Assert.Contains("<p class=\"sk-note\" data-note data-as-worded>Its stop is only $0.15 under its buy; orders placed from 1 Dec refuse a stop this close.</p>", cards, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"sk-note\" data-note data-as-worded>{OrderStatuses.AgainLeftOut}.</p>", cards, StringComparison.Ordinal);
        Assert.True(cards.IndexOf("revision 6 · sold 12 Nov", StringComparison.Ordinal) > cards.IndexOf("Bought 27 Nov by Bounce in an uptrend revision 7", StringComparison.Ordinal));
        Assert.Contains("Bought again while the account already held this stock", ReaderText.Page(cards), StringComparison.Ordinal);
    }

    // MTN as its state of 11 Dec stored it, bought at $145.00 under a stop of $149.06, and the same trade bought on its stop, each
    // listed before 1 Dec with half a typical day of 1.00: neither says how close its stop sits under its buy, since no stop sits
    // under either buy, and one bought $0.50 over its stop still does.
    [Fact]
    public void ATradeBoughtAtOrUnderItsStopNamesNoDistanceFromItsStopToItsBuy()
    {
        var night = new DateOnly(2026, 12, 11);
        PaperTrade Bought(decimal buy, DateOnly listed) =>
            new("MTN", listed.AddDays(1), buy, 149.06m, null, null, null, 1, Listed: listed, Target: 170m) { TypicalDay = 2.0 };
        PaperTrade[] trades = [Bought(145m, new DateOnly(2026, 11, 18)), Bought(149.06m, new DateOnly(2026, 11, 20)), Bought(149.56m, new DateOnly(2026, 11, 24))];

        Assert.Equal([null, null, 0.50m], trades.Select(OrderStatuses.CloseStopOf));

        var rules = new AccountOrders(SetupNames.WhoOf("pullback", "S&P 400"), false, trades, [], "pullback") { Walked = [.. trades.Select(trade => new PaperTaken(trade, 10, null))] };
        var states = OrderStatuses.Of(new IndexOrders("MID", "S&P 400", [], [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal)), night, true);
        var notes = StockPlans.Of("MTN", new OrderStatusBook(night, true, states), 126.10m, [], null, null, _ => null, "400").Live.SelectMany(plan => plan.Notes).ToArray();

        Assert.Equal(["Its stop is only $0.50 under its buy; orders placed from 1 Dec refuse a stop this close."], notes.Where(note => note.StartsWith("Its stop is only", StringComparison.Ordinal)));
        Assert.DoesNotContain(notes, note => note.Contains("$-", StringComparison.Ordinal));
    }

    // No plan live: the line saying so with the closest it came, by how many checks, on which night and which check; or that none is
    // stored. The provisional plan of the page's own stands in its own card, labelled, and only here.
    [Fact]
    public void AStockWithNoLivePlanSaysTheClosestItCameAndLabelsItsOwn()
    {
        var empty = new OrderStatusBook(StockNight, true, []);
        var near = StockPlans.Of("COP", empty, 121m, [], new NearestNight("breakout", new(2026, 11, 14), 1, Core.Families.BreakoutRule.Volume, "volume 0.8 times its average, under 1.5"), null, _ => null, "500");
        var missed = ReaderWords.Missed("breakout", Core.Families.BreakoutRule.Volume)!;

        Assert.Equal($"Closest it came in the last 60 nights: one check short of Breakout on 14 Nov. {char.ToUpperInvariant(missed[0])}{missed[1..]}.", near.Closest);
        Assert.Contains("data-live=\"0\"><b>No plan or trade on any account.</b> Closest it came", new MarkRenderer().StockPlans(near), StringComparison.Ordinal);
        Assert.Contains("2 checks short of", StockPlans.Closest(new NearestNight("breakout", new(2026, 11, 14), 2, "a step with no words", "its own reason")), StringComparison.Ordinal);
        Assert.EndsWith("Its own reason.", StockPlans.Closest(new NearestNight("breakout", new(2026, 11, 14), 2, "a step with no words", "its own reason")), StringComparison.Ordinal);
        Assert.Equal("No night of the last 60 stored how close it came to a setup.", StockPlans.Closest(null));
        Assert.Contains("data-qualified=\"0\">No strategy at the settings running now has picked it, and neither has the AI stock picker.</p>",new MarkRenderer().EveryTimeItQualified(near), StringComparison.Ordinal);
        Assert.Equal("If you want in: a plan of its own, not a rule's", MarkRenderer.OwnPlanHeading);
    }

    // COP as it stood on 2 Dec 2026, its order waiting, no rule listing it and no trade held: the page's own plan, which its brief
    // worked, stands nowhere on the page; and with nothing live it stands in its own card and not in the brief.
    [Fact]
    public void ThePagesOwnPlanNeverStandsBesideALiveOne()
    {
        var brief = new BriefView("Summary.", [new BriefPanel("chart", "The chart says", [new BriefLine("trend", "Trend.")]), new BriefPanel("way-in", "If you want in", [new BriefLine("stop", "Its stop: a daily close below 122.65.")])], [], null) { OwnPlan = true };

        string Page(StockPlansView stock) => WebUtility.HtmlDecode(new SinglePageApp().ChartRegion(
            new MarkRenderer(), new ChartPageView("COP", "daily", [], [], [], [], [], null, [], null, Brief: brief) { Stock = stock }, [], null, null, null, null, null, null));

        var live = Page(StockOf(StockBook()));

        Assert.DoesNotContain("122.65", live, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"own-plan\"", live, StringComparison.Ordinal);
        Assert.Contains("data-panel=\"chart\"", live, StringComparison.Ordinal);

        var none = Page(StockPlans.Of("COP", new OrderStatusBook(StockNight, true, []), 121m, [], null, null, _ => null, "500"));

        Assert.Single(Regex.Matches(none, "122\\.65"));
        Assert.Contains("122.65", Regex.Match(none, "<ul class=\"own-plan\".*?</ul>").Value, StringComparison.Ordinal);
    }

    // The closest a stock came, read off the answers its index's families stored: the fewest checks missed, the newest of those, no
    // night past the one drawn, no other stock's, no answer that passed and none of a rule no page names.
    [Fact]
    public async Task TheClosestAStockCameIsTheFewestChecksMissedOnTheNewestNight()
    {
        using var store = new TemporaryStore().Migrated();

        static string Gates(params (string Name, bool Passed)[] gates) =>
            Core.Families.FamilyRule.GatesJson([.. gates.Select(gate => new Core.Filter.Gate(gate.Name, gate.Passed, gate.Passed ? string.Empty : "why " + gate.Name, new Dictionary<string, string>()))]).Replace("'", "''", StringComparison.Ordinal);

        void Night(string night) => store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '{night}', '[]', 0, '[]', '[]');");
        void Answer(string night, string ticker, string family, bool passed, string gates) =>
            store.Execute($"INSERT INTO index_family_result (index_code, session_date, ticker, family, passed, gates) VALUES ('MID', '{night}', '{ticker}', '{family}', {(passed ? 1 : 0)}, '{gates}');");

        foreach (var night in new[] { "2026-11-27", "2026-11-30", "2026-12-01", "2026-12-02", "2026-12-03" })
        {
            Night(night);
        }

        Answer("2026-11-27", "M1", "breakout", false, Gates(("market", true), ("volume", false)));
        Answer("2026-11-30", "M1", "breakout", false, Gates(("market", true), ("high", false)));
        Answer("2026-12-01", "M1", "breakout", false, Gates(("market", false), ("volume", false)));
        Answer("2026-12-01", "M1", "pullback", true, Gates(("market", true)));
        Answer("2026-12-01", "M1", Core.Families.FundamentalsRule.Name, false, Gates(("growth", false)));
        Answer("2026-12-02", "M2", "breakout", false, Gates(("volume", false)));
        Answer("2026-12-03", "M1", "breakout", false, Gates(("volume", false)));

        var read = new ReadApi(store.DatabaseFile, Core.Time.SystemClock.ForUnitedStatesSessions());

        Assert.Equal(new NearestNight("breakout", new(2026, 11, 30), 1, "high", "why high"), await read.NearestSetupAsync("MID", "M1", new(2026, 12, 2)));
        Assert.Equal(new NearestNight("breakout", new(2026, 12, 3), 1, "volume", "why volume"), await read.NearestSetupAsync("MID", "M1", new(2026, 12, 3)));
        Assert.Null(await read.NearestSetupAsync("SML", "M1", new(2026, 12, 3)));

        // Read a few nights at a time from the newest: one that missed two lately and one on a night before those is that night's,
        // and the newest of two nights missing one is, whichever is read first.
        foreach (var day in Enumerable.Range(9, 12))
        {
            Night(FormattableString.Invariant($"2026-11-{day:00}"));
        }

        Answer("2026-12-02", "M3", "breakout", false, Gates(("market", false), ("volume", false)));
        Answer("2026-11-18", "M3", "drift", false, Gates(("market", true), ("report", false)));
        Answer("2026-11-10", "M3", "breakout", false, Gates(("market", true), ("volume", false)));
        Assert.Equal(new NearestNight("drift", new(2026, 11, 18), 1, "report", "why report"), await read.NearestSetupAsync("MID", "M3", new(2026, 12, 3)));

        // The S&P 500's are the swing filter's and the other families' own tables.
        store.Execute($"INSERT INTO family_result (session_date, ticker, family, passed, missed, exclusions, gates) VALUES ('2026-12-01', 'AAA', 'drift', 0, 1, '[]', '{Gates(("report", true), ("revenue", false))}');");
        Assert.Equal(new NearestNight("drift", new(2026, 12, 1), 1, "revenue", "why revenue"), await read.NearestSetupAsync("GSPC", "AAA", new(2026, 12, 3)));
    }

    // A flag stands over the candle of the night it was picked, its faint lines running from that candle to the one its plan ended on,
    // or the chart's edge where it has not; and a night the chart does not hold draws none.
    [Fact]
    public void AFlagsLinesRunFromItsNightToTheDayItsPlanEnded()
    {
        var first = new DateOnly(2026, 11, 2);
        var candles = Enumerable.Range(0, 10).Select(at => new ChartCandle(first.AddDays(at), first.AddDays(at), 100m, 110m, 90m, 105m, 1000, null, null, null)).ToArray();
        var svg = new MarkRenderer().CandleChart("COP", "daily", candles, [], [], [],
        [
            new ChartFlag("ended", first.AddDays(2), "bought", "sold", 100m, 95m, 108m, first.AddDays(6)),
            new ChartFlag("open", first.AddDays(8), "waiting", "waiting", 99m, 94m, null, null),
            new ChartFlag("before", first.AddDays(-5), "bought", "sold", 100m, 95m, 108m, first),
        ]);
        double At(int candle) => double.Parse(Regex.Match(svg, $"<g class=\"candle\" data-at=\"{candle}\".*? data-x=\"([0-9.]+)\"").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        (double From, double To)[] Lines(string key) =>
            [.. Regex.Matches(Regex.Match(svg, $"<g class=\"pick-faint\" data-flag-lines=\"{key}\".*?</g>").Value, " x1=\"([0-9.]+)\" y1=\"[0-9.]+\" x2=\"([0-9.]+)\"").Select(line => (double.Parse(line.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), double.Parse(line.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)))];

        Assert.Equal([(At(2), At(6)), (At(2), At(6)), (At(2), At(6))], Lines("ended"));
        Assert.Equal(2, Lines("open").Length);
        Assert.All(Lines("open"), line => Assert.True(line.From == At(8) && line.To > At(9), $"{line}"));
        Assert.Empty(Lines("before"));
        Assert.Equal(["open", "ended"], Regex.Matches(svg, "<g class=\"pick-flag\" data-flag=\"([a-z]+)\"").Select(flag => flag.Groups[1].Value));
        Assert.Contains("<title>4 Nov · bought. Press to draw its plan faintly.</title>", svg, StringComparison.Ordinal);
    }

    // The trail by where each address was opened from, worked from the menu by hand; nothing for an address naming none or another site's.
    [Theory]
    [InlineData("#/", "Home|#/")]
    [InlineData("#/home/2026-12-01?universe=400", "Home|#/home/2026-12-01?universe=400")]
    [InlineData("#/plans/COP?list=waiting", "Plans|#/plans;Waiting to buy|#/plans/COP?list=waiting")]
    [InlineData("#/plans/M2?universe=400&list=held", "Plans|#/plans?universe=400;Already held|#/plans/M2?universe=400&list=held")]
    [InlineData("#/plans?list=all", "Plans|#/plans")]
    [InlineData("#/night/2026-12-01?plan=COP", "Plans|#/plans;2026-12-01|#/night/2026-12-01?plan=COP")]
    [InlineData("#/universe?sector=Energy", "Universe|#/universe;Energy|#/universe?sector=Energy")]
    [InlineData("#/universe", "Universe|#/universe")]
    [InlineData("#/reached", "Reached today|#/reached")]
    [InlineData("#/paper/rule/breakout?universe=400", "Paper trading|#/paper/accounts?universe=400;Breakout|#/paper/rule/breakout?universe=400")]
    [InlineData("#/paper/mine", "Paper trading|#/paper/accounts;Your trades|#/paper/mine")]
    [InlineData("#/picker", "AI stock picker|#/picker")]
    [InlineData("#/picker/trades?universe=600", "AI stock picker|#/picker?universe=600;Trades|#/picker/trades?universe=600")]
    [InlineData("#/chart/PSX?from=%23%2F", "PSX|#/chart/PSX")]
    [InlineData("#/watch", "Watch list|#/watch")]
    [InlineData("#/nowhere", "")]
    [InlineData("https://elsewhere.invalid/", "")]
    [InlineData("", "")]
    public void AStocksTrailNamesWhereItsPageWasOpenedFrom(string from, string steps)
    {
        Assert.Equal(steps, string.Join(";", StockTrails.Of(from).Select(step => step.Words + "|" + step.Href)));
        Assert.Equal(steps.Length == 0, MarkRenderer.StockTrail("COP", from).Length == 0);
    }

    // Every plan's address reads the one drawing of its index's plans, keeping the index alone.
    // see: Every plan's address shares one drawing of the plans on its index, the plan named marked in the browser
    [Theory]
    [InlineData("#/plans/M2?universe=400&list=held", "/screens/tonight?universe=400")]
    [InlineData("#/plans/COP?list=waiting", "/screens/tonight")]
    [InlineData("#/plans/COP", "/screens/tonight")]
    [InlineData("#/plans/S1?list=all&universe=600", "/screens/tonight?universe=600")]
    public void EveryPlansAddressReadsTheOneDrawingOfItsIndexsPlans(string address, string route) =>
        Assert.Equal(route, SinglePageApp.ServerRouteOf(address));

    // The S&P 400's night of 2 Oct with the nine sessions before it stored for every member, each between 49 and 51, over every order's
    // price: M2's breakout order of 30 Sep waiting and met again that night, its sector heavyweights' holding of the night beside it;
    // M1 picked once, that night; and the S&P 600's S1 never.
    static TemporaryStore StockPageStore()
    {
        var store = PlanTradesStore();

        MetAgainCard(store);

        foreach (var session in new[] { "2026-09-21", "2026-09-22", "2026-09-23", "2026-09-24", "2026-09-25", "2026-09-28", "2026-09-29", "2026-09-30", "2026-10-01" })
        {
            store.Execute(
                "INSERT OR IGNORE INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
                $"SELECT ticker, '{session}', '50', '51', '49', '50', 900000, 'test', '{session}T21:00:00Z', '50' FROM membership;");
        }

        return store;
    }

    // The three cases over that night. Each card, its lines on the chart, its flags and its rows; and the page's own plan on S1's alone.
    [Fact]
    public async Task TheStocksPageIsReadBackForAStockPickedSeveralTimesOnceAndNever()
    {
        using var store = StockPageStore();

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        const string key = "new-high-on-the-s-p-400-2026-09-30";
        var m2 = await Page("#/chart/M2?plan=" + key + "&from=" + Uri.EscapeDataString("#/plans/M2?universe=400&list=waiting"));

        // The order's state itself carries its stop and its size, which every page reads off the one read.
        var waiting = (await new ReadApi(store.DatabaseFile, Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("MID", new(2026, 10, 2), Core.Cards.AccountSettings.Example)).OfFamily("breakout", "M2", new(2026, 9, 30))!;

        Assert.Equal((OrderStatus.Waiting, 47.50m, 44.50m, 210L), (waiting.Kind, waiting.Price!.Value, waiting.Stop!.Value, waiting.Shares!.Value));

        // Two accounts hold it, so each has a tab, in the strategies' order: the one whose order the address names open, and with none
        // named the first.
        string[] Tabs(string page) => [.. Regex.Matches(page, "data-acct-tab=\"([^\"]+)\" aria-pressed=\"true\"").Select(tab => tab.Groups[1].Value)];

        Assert.Contains("data-accounts=\"2\"", m2, StringComparison.Ordinal);
        Assert.Equal(["new-high-on-the-s-p-400", "sector-heavyweights-on-the-s-p-400"], Regex.Matches(m2, "data-acct-tab=\"([^\"]+)\"").Select(tab => tab.Groups[1].Value));
        Assert.Equal(["new-high-on-the-s-p-400"], Tabs(m2));
        Assert.Equal(["new-high-on-the-s-p-400"], Tabs(await Page("#/chart/M2")));
        Assert.Equal(["sector-heavyweights-on-the-s-p-400"], Tabs(await Page("#/chart/M2?plan=sector-heavyweights-on-the-s-p-400-2026-10-02")));
        Assert.Contains("<div class=\"sk-acct\" data-acct=\"sector-heavyweights-on-the-s-p-400\" hidden><div class=\"sk-plans\" data-live=\"1\">", m2, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/plans?universe=400\">Plans</a> › <a href=\"#/plans/M2?universe=400&list=waiting\">Waiting to buy</a> › <b>M2</b>", m2, StringComparison.Ordinal);
        Assert.Contains($"<article class=\"sk-plan on fam-edge\" data-family=\"breakout\" data-plan-card=\"{key}\" data-plan-set=\"{key}\"", m2, StringComparison.Ordinal);
        // Sized on the example account of $100,000 risking 1% with a tenth of it at most in one stock: $10,000 at $47.50 is 210 shares,
        // $9,975, and 210 x (47.50 - 44.50) is $630, its plan's stop 1.5 typical days of 2.00 under the buy.
        Assert.Contains("<dt>Buy limit</dt><dd>$47.50 until 14 Oct</dd><dt>On the rule's account</dt><dd><span data-fact=\"money\">210 shares, $9,975, risking $630, before trading costs</span></dd><dt>Sells at the next open after a close below its stop · at or above its take-profit</dt><dd data-exits-of=", m2, StringComparison.Ordinal);
        Assert.Contains("data-exit-stop=\"44.50\"", m2, StringComparison.Ordinal);
        Assert.Matches("<p class=\"sk-placed\" data-placed>Waiting since 30 Sep · placed by [A-Za-z ]+ revision [0-9]+ · met the rules again 2 Oct, no second order</p>", m2);
        Assert.Matches($"<g class=\"plan-set on\" data-plan-lines=\"{key}\"><line class=\"plan-line plan-buy\" data-rule=\"New high\" data-kind=\"buy\" data-price=\"47.5\"", m2);
        Assert.Matches("<g class=\"pick-flag\" data-flag=\"" + key + "\" data-flag-acct=\"new-high-on-the-s-p-400\" data-kind=\"waiting\" data-session=\"2026-09-30\"", m2);

        // The chart marks the open account's trade and no other's.
        Assert.Matches("<g class=\"pick-flag off\" data-flag=\"sector-heavyweights-on-the-s-p-400-2026-10-02\" data-flag-acct=\"sector-heavyweights-on-the-s-p-400\"", m2);
        Assert.Matches("<g class=\"plan-set\" data-plan-lines=\"sector-heavyweights-on-the-s-p-400-2026-10-02\"", m2);
        Assert.Contains("Met the rules again; its order of 30 Sep still waiting", m2, StringComparison.Ordinal);

        // No plan beside a live one but the live ones': neither the page's own nor a trade no card stands for, the rule's own trade of
        // 10 Sep that its account never took.
        Assert.DoesNotContain("id=\"own-plan\"", m2, StringComparison.Ordinal);
        Assert.DoesNotContain("data-panel=\"way-in\"", m2, StringComparison.Ordinal);

        // The plans and trades first and every time it qualified under the same tab, then the chart and the brief under their own,
        // and the report's chart of its levels under Value and technicals with an id of its own.
        // see: A stock's one page holds its plans and trades alone under the first tab and every link to the stock's name opens it
        Assert.Equal(
            ["stock-plans", "qualified", "candles", "brief", "chart"],
            Regex.Matches(m2, "<section class=\"card[^\"]*\"[^>]* id=\"(stock-plans|own-plan|candles|chart|qualified|brief)\"").Select(match => match.Groups[1].Value));

        var m1 = await Page("#/chart/M1");

        Assert.Contains("data-live=\"1\"", m1, StringComparison.Ordinal);
        Assert.Contains("<dt>Buy limit</dt><dd>$48.00 until 9 Oct</dd>", m1, StringComparison.Ordinal);
        Assert.DoesNotContain("sk-trail", m1, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"own-plan\"", m1, StringComparison.Ordinal);

        var none = await Page("#/chart/S1?from=" + Uri.EscapeDataString("#/universe?sector=Energy"));

        Assert.Contains("<b>No plan or trade on any account.</b>", none, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/universe\">Universe</a> › <a href=\"#/universe?sector=Energy\">Energy</a> › <b>S1</b>", none, StringComparison.Ordinal);
        Assert.Contains("data-qualified=\"0\"", none, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.OwnPlanHeading, none, StringComparison.Ordinal);
        Assert.DoesNotContain("<g class=\"pick-flag\"", none, StringComparison.Ordinal);
        Assert.DoesNotContain("<g class=\"plan-set", none, StringComparison.Ordinal);
    }

    // In a browser: a plan opened on Plans opens its stock's page with that plan shown and its trail and its place in the list it came
    // from; a step opens the list's next stock and keeps the trail; a flag's press draws its plan faintly and another takes it away;
    // and back returns to the plan. A second card's press swaps the lines and the address.
    [Fact]
    public async Task AStocksPageOpenedFromItsPlanCarriesItsTrailItsStepsAndItsLines()
    {
        using var store = StockPageStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the stock's page went undriven");

        const string Drive = """
            (async () => {
              const until = async (what, ready) => { for (let tries = 0; tries < 300; tries++) { if (ready()) { return; } await new Promise((done) => setTimeout(done, 50)); } throw new Error('waited for ' + what); };
              const page = (ticker) => until(ticker, () => document.querySelector('.chart-page[data-ticker="' + ticker + '"]') && !document.querySelector('[data-ld]'));
              const trail = () => document.querySelector('.sk-steps').textContent;
              const place = () => { const at = document.querySelector('[data-trail-at]'); return at ? at.textContent : ''; };
              await until('the plan', () => document.querySelector('.pl-plan.on .open-stock'));
              const planAt = location.hash;
              const listed = [...document.querySelectorAll('[data-ld-row]')].filter((row) => !row.hidden).map((row) => row.getAttribute('data-ticker'));
              document.querySelector('.pl-plan.on .open-stock').click();
              await page('M2');
              const first = { hash: location.hash, trail: trail(), place: place(), listed: listed, on: document.querySelector('[data-plan-set].on').getAttribute('data-plan-set') };
              const flag = document.querySelector('.pick-flag:not(.off)');
              const faint = () => getComputedStyle(document.querySelector('[data-flag-lines="' + flag.getAttribute('data-flag') + '"]')).display;
              const before = faint();
              flag.dispatchEvent(new MouseEvent('click', { bubbles: true }));
              const drawn = faint();
              flag.dispatchEvent(new MouseEvent('click', { bubbles: true }));
              const gone = faint();
              history.back();
              await until('the plan again', () => location.hash === planAt && document.querySelector('.pl-plan.on'));
              document.querySelector('[data-ld-list="all"]').click();
              document.querySelector('.pl-plan.on .open-stock').click();
              await until('a stock', () => document.querySelector('.chart-page') && document.querySelector('[data-trail-at]'));
              const every = { ticker: document.querySelector('.chart-page').getAttribute('data-ticker'), trail: trail(), place: place(), steps: [...document.querySelectorAll('[data-trail-list] a')].map((step) => step.textContent).join() };
              document.querySelectorAll('[data-trail-list] a')[0].click();
              await until('the next', () => document.querySelector('.chart-page') && document.querySelector('.chart-page').getAttribute('data-ticker') !== every.ticker && document.querySelector('[data-trail-at]'));
              const next = { ticker: document.querySelector('.chart-page').getAttribute('data-ticker'), trail: trail(), place: place() };
              return JSON.stringify({ first: first, before: before, drawn: drawn, gone: gone, every: every, next: next });
            })()
            """;

        foreach (var window in SiteCopy.Windows)
        {
            using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/#/plans/M2?universe=400", window, Drive));
            var root = driven.RootElement;
            string Of(string step, string name) => root.GetProperty(step).GetProperty(name).ToString();
            var listed = root.GetProperty("first").GetProperty("listed").GetArrayLength();

            Assert.Equal("#/chart/M2?plan=new-high-on-the-s-p-400-2026-09-30&from=" + Uri.EscapeDataString("#/plans/M2?universe=400&list=waiting"), Of("first", "hash"));
            Assert.Equal(("Plans › Waiting to buy › M2", "new-high-on-the-s-p-400-2026-09-30"), (Of("first", "trail"), Of("first", "on")));
            Assert.Equal(listed < 2 ? string.Empty : $"1 of {listed}", Of("first", "place"));
            Assert.Equal(("none", "inline", "none"), (root.GetProperty("before").GetString(), root.GetProperty("drawn").GetString(), root.GetProperty("gone").GetString()));
            Assert.Equal("Plans › " + Of("every", "ticker"), Of("every", "trail"));
            Assert.StartsWith("1 of ", Of("every", "place"), StringComparison.Ordinal);

            // The first of the list steps on alone.
            Assert.Equal("Next ›", Of("every", "steps"));
            Assert.Equal("Plans › " + Of("next", "ticker"), Of("next", "trail"));
            Assert.Equal("2" + Of("every", "place")[1..], Of("next", "place"));
        }
    }

    // Two accounts hold M2: a press on the second's tab puts its cards in the first's place, marks its trade on the chart and no
    // other, and names it in the address, in the browser alone.
    // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
    [Fact]
    public async Task ATabsPressDrawsThatAccountsCardsAndMarksItsTradeAlone()
    {
        using var store = StockPageStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        string[] live = ["new-high-on-the-s-p-400-2026-09-30", "sector-heavyweights-on-the-s-p-400-2026-10-02"];

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the cards went unpressed");

        const string Drive = """
            (async () => {
              const until = async (ready) => { for (let tries = 0; tries < 300; tries++) { if (ready()) { return; } await new Promise((done) => setTimeout(done, 50)); } throw new Error('the page was not drawn'); };
              await until(() => document.querySelectorAll('[data-plan-set]').length === 2);
              const shown = () => [...document.querySelectorAll('[data-plan-lines]')].filter((lines) => getComputedStyle(lines).display !== 'none').map((lines) => lines.getAttribute('data-plan-lines'));
              const flags = () => [...document.querySelectorAll('.pick-flag')].filter((flag) => getComputedStyle(flag).display !== 'none').map((flag) => flag.getAttribute('data-flag-acct'));
              const open = () => [...document.querySelectorAll('[data-acct]')].filter((panel) => !panel.hidden).map((panel) => panel.getAttribute('data-acct'));
              const before = [...new Set(shown())];
              const flagged = [...new Set(flags())];
              document.querySelectorAll('[data-acct-tab]')[1].click();
              const after = [...new Set(shown())];
              return JSON.stringify({ before: before, after: after, flagged: flagged, flaggedAfter: [...new Set(flags())], open: open(), hash: location.hash, weekly: document.querySelector('.intervals a[data-interval="weekly"]').getAttribute('href'), words: [...document.querySelectorAll('[data-shown-words]')].map((one) => one.textContent), pressed: [...document.querySelectorAll('[data-plan-set]')].map((one) => one.getAttribute('aria-pressed')) });
            })()
            """;

        using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/#/chart/M2", SiteCopy.Windows[0], Drive));
        string Said(string name) => driven.RootElement.GetProperty(name).ToString();

        Assert.Equal($"[\"{live[0]}\"]", Said("before"));
        Assert.Equal($"[\"{live[1]}\"]", Said("after"));
        Assert.Equal("[\"new-high-on-the-s-p-400\"]", Said("flagged"));
        Assert.Equal("[\"sector-heavyweights-on-the-s-p-400\"]", Said("flaggedAfter"));
        Assert.Equal("[\"sector-heavyweights-on-the-s-p-400\"]", Said("open"));
        Assert.Equal("#/chart/M2?plan=" + live[1], Said("hash"));
        Assert.Equal("#/chart/M2?interval=weekly&plan=" + live[1], Said("weekly"));
        Assert.Equal("[\"Press to show it on the chart\",\"Shown on the chart\"]", Said("words"));
        Assert.Equal("[\"false\",\"true\"]", Said("pressed"));
    }
}
