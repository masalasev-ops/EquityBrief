using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The sector heavyweights and quality sell at the close past a price and every other account at the next open, fundamentals among
// them for what it listed from the night it began to, one function writing both; a holding a book has sold half of is read off the
// row it is stored on; and what a rule's results count leaves out a trade its account bought while it held the stock.
// see: One function states how an account sells and every page states an exit by it
// see: Fundamentals sells at the next open after the close that decides it
// see: A book's half sale is read by every page, check and order off the holding it is stored on
public partial class ReadSurface
{
    [Fact]
    public void OneFunctionSaysWhichAccountsSellAtThatCloseAndWhichAtTheNextOpen()
    {
        string[] books = [HeavyweightRule.Name, QualityRule.Name, ImprovingRule.Name];
        string[] others = [SetupFamilies.Pullback, BreakoutRule.Name, DriftRule.Name, DipRule.Name];
        var before = new DateOnly(2026, 12, 30);
        var from = new DateOnly(2026, 12, 31);

        // By the night a trade was listed: fundamentals' orders of 30 December sell at that close, and those of the 31st on at the next open.
        (string Family, DateOnly Listed, bool AtThatClose)[] cases =
        [
            .. books[..2].SelectMany(family => new[] { (family, before, true), (family, from, true) }),
            (ImprovingRule.Name, before, true),
            (ImprovingRule.Name, from, false),
            .. others.SelectMany(family => new[] { (family, before, false), (family, from, false) }),
        ];

        Assert.All(books, family => Assert.True(HowItSells.IsBook(family)));
        Assert.All(others, family => Assert.False(HowItSells.IsBook(family)));
        Assert.Equal([true, true, false], books.Select(family => HowItSells.AtThatClose(family)));
        Assert.Equal(("sells at that close", "sells at the next open"), (HowItSells.Then(true), HowItSells.Then(false)));
        Assert.All(cases, one =>
        {
            Assert.Equal(one.AtThatClose ? "at the close of a day that closes" : "at the next open after a close", HowItSells.Once(one.Family, one.Listed));
            Assert.All(new[] { "S&P 500", "S&P 400", "S&P 600" }, index => Assert.Equal(one.AtThatClose, HowItSells.WhoAtThatClose(SetupNames.WhoOf(one.Family, index), one.Listed)));
        });

        // Who sells at that close, as a page of each night says it.
        Assert.StartsWith("The sector heavyweights, quality and fundamentals sell at that close", HowItSells.EveryAccount(before), StringComparison.Ordinal);
        Assert.StartsWith("The sector heavyweights and quality sell at that close, and every other account at the next open.", HowItSells.EveryAccount(from), StringComparison.Ordinal);

        // Each strategy's plan on every index says when it sells, by the night its running version started.
        foreach (var index in new[] { "GSPC", "MID", "SML" })
        {
            foreach (var one in cases)
            {
                var plan = RevisionScreen.PlanRows(one.Family, index, null, one.Listed);
                var (said, never) = one.AtThatClose ? ("close of a day that closes", "next open after a close") : ("next open after a close", "close of a day that closes");

                Assert.Contains(said, plan.Loss, StringComparison.Ordinal);
                Assert.DoesNotContain(never, plan.Loss + plan.Profit, StringComparison.Ordinal);

                // A half sold at that close is counted at its price, and one sold at the next open is what that open pays.
                Assert.Equal(one.AtThatClose && plan.Profit!.StartsWith("Half ", StringComparison.Ordinal), plan.Profit!.Contains("counted at that price", StringComparison.Ordinal));
            }
        }

        Assert.StartsWith("Half ", RevisionScreen.PlanRows(ImprovingRule.Name, "GSPC", null, from).Profit, StringComparison.Ordinal);

        // The card of a stock's page says it by the rule that holds the trade.
        Assert.Equal("Sells at the close of a day that closes below its stop · at or above its take-profit", MarkRenderer.StockCardExits(true));
        Assert.Equal("Sells at the next open after a close below its stop · at or above its take-profit", MarkRenderer.StockCardExits(false));

        // A row of Reached today and a stock's own table say it by the night the trade was listed on.
        ReachedRowView Reached(string family, DateOnly listed) => new(ReachChecks.Stop, SetupNames.WhoOf(family, "S&P 400"), "FND", null, listed, listed.AddDays(1), 95m, 94m, new TimeOnly(10, 0), true);
        string Table(string family, DateOnly listed) =>
            MarkRenderer.NameTradesCard("FND", [new NameTradeView(family, "Revision 3", false, listed, listed.AddDays(1), 101m, 95m, 110m, null, 100m, "The last close stands 1.0% under its buy price.")]);

        Assert.All(cases, one =>
        {
            Assert.Equal(one.AtThatClose, Reached(one.Family, one.Listed).AtThatClose);
            Assert.Contains(one.AtThatClose ? "at that close" : "at the next open", Table(one.Family, one.Listed), StringComparison.Ordinal);
            Assert.DoesNotContain(one.AtThatClose ? "at the next open" : "at that close", Table(one.Family, one.Listed), StringComparison.Ordinal);
        });

        // Reached today's row of a stop closed under.
        Assert.EndsWith("sells at that close", ReachRecords.UnderItsStop(true), StringComparison.Ordinal);
        Assert.EndsWith("sells at the next open", ReachRecords.UnderItsStop(false), StringComparison.Ordinal);

        // A book's revision that started on or after its first ranged night buys in its range, and one before it at the open.
        Assert.Equal(RevisionScreen.RangedBuy, RevisionScreen.PlanRows(QualityRule.Name, "GSPC", null, BookRanges.From).Buys);
        Assert.Equal("At the open the day after it is chosen.", RevisionScreen.PlanRows(QualityRule.Name, "GSPC", null, BookRanges.From.AddDays(-1)).Buys);
        Assert.Contains("no more than 0.5 typical daily moves above that night's close", RevisionScreen.RangedBuy, StringComparison.Ordinal);
    }

    // The sweep reads a strategy's own page and a monthly strategy's card on a stock's page, and fails either where it says the other
    // way its account sells; a price strategy's card says the next open, which is its own.
    [Fact]
    public void TheSweepFailsAPageSayingATradeSellsTheOtherWayItsAccountDoes()
    {
        const string NextOpen = "<p>Sells at the next open after a close below $40.00</p>";
        const string AtTheClose = "<p>Sells at the close of a day that closes below $40.00</p>";
        var book = SetupNames.WhoOf(HeavyweightRule.Name, "S&P 400");
        var fundamentals = SetupNames.WhoOf(ImprovingRule.Name, "S&P 400");
        var rule = SetupNames.WhoOf(SetupFamilies.Pullback, "S&P 400");
        string Card(string who, string words, string listed = "2026-12-01") => $"<article class=\"c\" data-key=\"{WebUtility.HtmlEncode(who)}|HL|{listed}\">{words}</article>";

        Assert.Single(SiteSweep.BookExits($"<div data-sells-at=\"close\">{NextOpen}</div>"));
        Assert.Empty(SiteSweep.BookExits($"<div data-sells-at=\"open\">{NextOpen}</div>"));
        Assert.Empty(SiteSweep.BookExits($"<div data-sells-at=\"close\">{AtTheClose}</div>"));
        Assert.Single(SiteSweep.BookExits($"<div data-sells-at=\"open\">{AtTheClose}</div>"));
        Assert.Contains(book, Assert.Single(SiteSweep.BookExits(Card(rule, NextOpen) + Card(book, NextOpen))), StringComparison.Ordinal);
        Assert.Empty(SiteSweep.BookExits(Card(rule, NextOpen) + Card(book, AtTheClose)));

        // Fundamentals' cards by the night each was listed.
        Assert.Empty(SiteSweep.BookExits(Card(fundamentals, AtTheClose, "2026-12-30") + Card(fundamentals, NextOpen, "2026-12-31")));
        Assert.Equal(
            [
                $"the card of {fundamentals}'s trade says it sells at the next open, and its account sells at the close",
                $"the card of {fundamentals}'s trade says it sells at that close, and its account sells at the next open",
            ],
            SiteSweep.BookExits(Card(fundamentals, NextOpen, "2026-12-30") + Card(fundamentals, AtTheClose, "2026-12-31")));
    }

    // Four holdings whose books sold half at the close of 8 Dec. Quality and fundamentals bought at 40 with the stop at 36 and the
    // take-profit at 48: what is left sells at a stop of 40, the buy. The sector heavyweights chose theirs at 41 and bought at 40:
    // the stop on the rest is the 41 it chose them at. None has a take-profit left. Read as of 7 Dec each still holds the whole.
    [Fact]
    public async Task AHoldingABookSoldHalfOfIsReadOffItsStoredDayWithTheStopOnTheRestAndNoTakeProfit()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, growth, through, end_reason, stop, take_profit, half_sold_on, fill, bought_on) VALUES " +
            "('the live S&P 500 quality rule', 'GSPC', 'QQ', '2026-12-01', '41', 1.0, '2026-12-14', 'open', '36', '48', '2026-12-08', '40', '2026-12-02');");
        store.Execute(
            "INSERT INTO heavyweight_holding (ticker, entered_on, sector, company, entry_close, growth, cut, through, stop, take_profit, half_sold_on) VALUES " +
            "('HH', '2026-12-01', 'Energy', 'CIK HH', '41', 1.0, '[]', '2026-12-14', '36', '48', '2026-12-08');");

        var rows = await new PaperReads(store.DatabaseFile).PaperRowsAsync("GSPC");
        PaperRow Of(string ticker) => Assert.Single(rows, row => row.Ticker == ticker);

        Assert.Equal((new DateOnly(2026, 12, 8), 48m, 36m), (Of("QQ").HalfSoldOn, Of("QQ").Target, Of("QQ").ExitStop));
        Assert.Equal(new DateOnly(2026, 12, 8), Of("HH").HalfSoldOn);
        Assert.Null(Of("QQ").AsOf(new DateOnly(2026, 12, 7)).HalfSoldOn);
        Assert.Equal(new DateOnly(2026, 12, 8), Of("QQ").AsOf(new DateOnly(2026, 12, 8)).HalfSoldOn);
        Assert.Equal((40m, 40m, 41m), (PaperRow.StopAfterHalf(QualityRule.Name, 41m, 40m), PaperRow.StopAfterHalf(ImprovingRule.Name, 41m, 40m), PaperRow.StopAfterHalf(HeavyweightRule.Name, 41m, 40m)));
    }

    // The same holding as each page states it once its half sold at 48 on Tue 8 Dec, 50 of its 101 shares: the order line and the
    // state say the half, its day and its price, and the rest sells at the stop of 40 alone. A fill check watches that stop and no
    // take-profit, and a close that sold the half is no difference, where one that sold nothing is.
    [Fact]
    public void AHalfSoldHoldingSaysSoOnItsOrderLineAndItsStateAndIsWatchedAtTheStopOnTheRestAlone()
    {
        var night = new DateOnly(2026, 12, 9);
        var half = new DateOnly(2026, 12, 8);
        var listed = new DateOnly(2026, 12, 1);
        var who = SetupNames.WhoOf(QualityRule.Name, "S&P 400");
        var whole = new PaperTrade("QQ", new DateOnly(2026, 12, 2), 40m, null, null, null, 0m, 0, 20, Listed: listed) { Target = 48m, ExitStop = 36m };
        var left = whole with { Target = null, ExitStop = 40m, FirstStop = 36m, HalfSoldOn = half, HalfSale = 48m };

        Assert.Equal("half sold on Tue 8 Dec; the rest sells at the close of a day that closes below $40.00", OrderChanges.Exits(left));
        Assert.Equal("Half sold on 8 Dec at $48.00, 51 shares left", OrderStatuses.HalfSoldNote(left, 101));
        Assert.Null(OrderStatuses.HalfSoldNote(whole, 101));
        Assert.Equal([(ReachChecks.Stop, 40m)], Worker.Paper.FillCheck.RuleTradeWatched("MID", who, left, null, []).Select(one => (one.Kind, one.Price)));

        ReachedRow[] reached = [new("MID", ReachChecks.TakeProfit, who, "QQ", listed, 48m, 48.6m, new TimeOnly(10, 0))];
        OrderSummary At(DateOnly on, PaperTrade trade) =>
            OrderChanges.Of(on, on.AddDays(-1), [new IndexOrders("MID", "S&P 400", [], [new(who, true, [trade], [], QualityRule.Name) { Walked = [new PaperTaken(trade, 101, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["QQ"] = 48.2m })], [], reached);

        Assert.EndsWith("at or over it: half sold at that close, the rest still held", Assert.Single(At(half, left).Of(OrderChanges.RoseOver)).Words, StringComparison.Ordinal);
        Assert.Empty(At(half, left).Of(OrderChanges.Differs));
        Assert.EndsWith(OrderChanges.NotSoldAtThatClose, Assert.Single(At(night, whole).Of(OrderChanges.Differs)).Words, StringComparison.Ordinal);
    }

    // Three closed trades, the second bought while the account held the stock: the account draws three rows, its results count two,
    // and the mean, the count toward a verdict, the winners and the closed count leave the second out.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    [Fact]
    public void ATradeBoughtWhileItsStockWasHeldIsInNoCountAndNoAverageOfItsRulesResults()
    {
        var (first, again, third) = (HeldTwice[0] with { Ended = LeftOutDays[6], Sale = 90m }, HeldTwice[1], HeldTwice[2] with { Ticker = "MSCI", Ended = LeftOutDays[6], Sale = 110m });
        (PaperTrade Trade, double? Result)[] trades = [(first, -2.0), (again, 1.0), (third, 4.0)];
        var night = LeftOutDays[^1];
        var source = new PaperAccountSource("list-pullback", SetupFamilies.Pullback, PaperAccountView.Live, "Live", "the live rule", null, false, trades, LeftOutDays[0]);
        var view = Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, LeftOutDays, night, LeftOutClose, _ => null));

        Assert.Equal([false, true, false], view.Walk!.Trades.Select(one => one.LeftOut));
        Assert.Equal([first, third], PaperAccount.InResults(trades, view.Walk).Select(one => one.Trade));
        Assert.Same(trades, PaperAccount.InResults(trades, null));
        Assert.Equal((2, 2), (view.Closed, PaperAccount.Held(view.Walk, night).Closed));
        Assert.Equal(2, view.Progress!.Counted);
        Assert.Equal(PaperAccount.Winners([(first, -2.0), (third, 4.0)], night), view.Winners);
        Assert.Equal(RuleVerdict.CountLine(false, 2, 2, RuleVerdict.MonthsBetween(LeftOutDays[0], night), yours: false), view.CountLine);

        // On the rule's page its list draws all three, the tile says one is left out, and what a closed trade made is the mean of
        // the first's loss of 100 risks and the third's gain of 100, where the second's gain would draw +$33.33.
        var drawn = PaperScreen.Page([source], [view], night, LeftOutDays, LeftOutClose, new Dictionary<string, PaperStockRow>(StringComparer.Ordinal), _ => null, SetupFamilies.Pullback, "SPY", _ => null, null);
        var page = WebUtility.HtmlDecode(new MarkRenderer().RevisionCard(drawn, view, new PaperLink("500")));

        Assert.Equal(3, drawn.Traded[view.Key].Count(trade => trade.Closed is not null));
        Assert.Contains(", 1 " + OrderStatuses.LeftOutWords, page, StringComparison.Ordinal);
        Assert.Contains("<div data-tile=\"made\"><b>$0.00</b>", page, StringComparison.Ordinal);
    }

    // The case for promotion reads its running revision's two results and says its account closed one more or two, so that its count and
    // the one Accounts gives add up. A trade of the same stock bought again and still open is closed in neither. An account skips a stock
    // it holds from 1 December, so each is bought before it.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    [Fact]
    public void TheCasePageSaysHowManyOfItsRunningRevisionsClosedTradesItsResultLeavesOut()
    {
        DateOnly[] days = [new(2026, 11, 16), new(2026, 11, 17), new(2026, 11, 18), new(2026, 11, 19), new(2026, 11, 20), new(2026, 11, 23), new(2026, 11, 24)];
        var night = days[^1];

        PaperTrade Bought(string ticker, int on, int? sold = null) =>
            new(ticker, days[on], 100m, 99.9m, sold is { } at ? days[at] : null, sold is null ? null : 110m, null, 1, Listed: days[on - 1]);

        string Running(params (PaperTrade Trade, double? Result)[] trades)
        {
            var source = new PaperAccountSource("list-pullback", SetupFamilies.Pullback, PaperAccountView.Live, "Live", "the live rule", null, false, trades, days[0]);
            var view = Assert.Single(PaperBooks.Views([source], [], [], AccountSettings.Example, days, night, (_, _) => 100m, _ => null)) with { Revisions = [new RevisionView(7, new DateOnly(2026, 11, 16), null, null)] };
            var page = new SinglePageApp().CaseRegion(new PromotionPageView(night, false, PromotionCases.Rows("GSPC", "S&P 500", [source], [view], days, [], night), 0, 0));

            return WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(page, "<table class=\"lm-table\" data-index=.*?<td data-h=\"Running revision\">(.*?)</td>").Groups[1].Value);
        }

        var (mo, again, stillHeld) = ((Bought("MO", 1, 5), (double?)-1.0), (Bought("MO", 2, 4), (double?)8.0), (Bought("MO", 3), (double?)null));
        var (msci, msciAgain) = ((Bought("MSCI", 2, 5), (double?)4.0), (Bought("MSCI", 3, 4), (double?)8.0));

        Assert.Equal("Revision 7, running since 16 Nov 2026: +$1.50 over 2 closed", Running(mo, msci, stillHeld));
        Assert.Equal("Revision 7, running since 16 Nov 2026: +$1.50 over 2 closed, leaving out 1 more it bought of a stock it already held", Running(mo, again, msci, stillHeld));
        Assert.Equal("Revision 7, running since 16 Nov 2026: +$1.50 over 2 closed, leaving out 2 more it bought of stocks it already held", Running(mo, again, msci, msciAgain));
    }

    // A check that asked about 250 of the 300 stocks it watches says so in its own words, on the Run page with the stocks' count
    // and the next check, and one that asked about every stock says nothing.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    [Fact]
    public async Task ACheckThatAskedAboutFewerStocksThanItWatchesSaysSoOnTheRunPage()
    {
        Assert.Equal("It asked about 250 of the 300 stocks it watches, the day's 1,500 quotes spent", ReachChecks.ShortWords(new DateOnly(2026, 12, 16), 300, 250));
        Assert.Null(ReachChecks.ShortWords(new DateOnly(2026, 12, 16), 300, 300));
        Assert.Equal(1500, ReachChecks.DayCap);

        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        // Three stocks watched at 4:30 pm on 15 Dec and one asked, after a 3 pm check that asked about all three; and a day before
        // whose check was short too, which the newest day's checks replace.
        void Check(string day, string slot, string ticker, int asked) =>
            store.Execute($"INSERT INTO reach_check (run_id, session_date, slot, index_code, kind, who, ticker, listed, price, state, asked, checked_at) VALUES ('{day}-{slot}', '{day}', '{slot}', 'GSPC', 'buy', 'New high on the S&P 500', '{ticker}', '2026-12-01', '10', 'no-quote', {asked}, '{day}T21:30:00Z');");

        foreach (var ticker in new[] { "AA", "BB", "CC" })
        {
            Check("2026-12-14", "16:30", ticker, 0);
            Check("2026-12-15", "15:00", ticker, 1);
            Check("2026-12-15", "16:30", ticker, ticker == "AA" ? 1 : 0);
        }

        var read = await new ReadApi(store.DatabaseFile, clock).ShortChecksAsync();
        var one = Assert.Single(read);

        Assert.Equal((new DateOnly(2026, 12, 15), new TimeOnly(16, 30), "It asked about 1 of the 3 stocks it watches, the day's 500 quotes spent"), (one.Day, one.Slot, one.Words));

        var zone = TimeZoneInfo.FindSystemTimeZoneById(SessionZones.UnitedStates);
        var row = Assert.Single(StatusScreen.Rows(null, [], [], [], clock.UtcNow, zone, shortChecks: read), row => row.Key == StatusScreen.ShortChecksKey);

        Assert.Equal((one.Words, true), (row.Found, row.Warns));
        Assert.DoesNotContain(StatusScreen.Rows(null, [], [], [], clock.UtcNow, zone, shortChecks: []), row => row.Key == StatusScreen.ShortChecksKey);
    }

    // The 4:30 pm check watched QQ's order and read no quote for it, so the night's fill of it is no difference; and watching
    // none of it at all still is.
    // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
    [Fact]
    public void AnOrderTheLastCheckReadNoQuoteForIsNoDifferenceFromTheNight()
    {
        const string Who = "Bounce in an uptrend on the S&P 500";
        var night = new DateOnly(2026, 12, 15);
        var listed = new DateOnly(2026, 12, 11);
        var order = new PlanOrder("the average within 3 sessions", PlanPoints.Average, 106.40, 10, PlanPoints.TypicalStop(2), 100, null, 7.5, null, [], null, null, 10);
        var index = new IndexOrders("GSPC", "S&P 500", [new("the live " + Who, "GSPC", "pullback", "QQ", listed, 1, 110m, 100m, null, null, 10, order, night, 106.40m, false, null, null, null)], [], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        IReadOnlyList<OrderChange> Differs(params FillCheckRow[] checks) => OrderChanges.Of(night, new DateOnly(2026, 12, 14), [index], checks).Of(OrderChanges.Differs);

        Assert.Empty(Differs(new FillCheckRow("GSPC", Who, "QQ", listed, 106.40m, null)));
        Assert.Single(Differs());
    }

    // An earlier night's Plans says how many the picker picked that night with the way to that night's picks, none where it picked none,
    // and that it did not pick on a night it did not; it never says the picker has yet to pick.
    // see: An earlier night's Plans says how many the AI stock picker picked that night and never that it has yet to pick
    [Fact]
    public void AnEarlierNightsPlansSaysHowManyThePickerPickedThatNight()
    {
        var night = new DateOnly(2026, 12, 3);

        static string Box(string href, string marks, string figure, string words) =>
            $"<a class=\"g-tile g-ai\" href=\"{href}\" data-glance=\"picker\" {marks}><span class=\"g-k\">AI stock picker</span><span class=\"g-v small\">{figure}</span><span class=\"g-s\">{words}</span></a>";

        Assert.Equal(Box("#/picker/2026-12-03?universe=400", "data-picker-box=\"night\" data-picked=\"3\"", "3 picks", "On the night of 3 Dec. See its picks."), SinglePageApp.PickerNightBox(3, night, Universes.Mid));
        Assert.Equal(Box("#/picker/2026-12-03?universe=400", "data-picker-box=\"night\" data-picked=\"0\"", "No picks", "None on the night of 3 Dec. See that night."), SinglePageApp.PickerNightBox(0, night, Universes.Mid));
        Assert.Equal(Box("#/picker?universe=400", "data-picker-box=\"none\"", "No picks", "It did not pick on this night. See its last picks."), SinglePageApp.PickerNightBox(null, night, Universes.Mid));
    }

    // A small loss in dollars reads as the nought it rounds to, however it was stored, and the sweep fails a page drawing one with
    // a sign.
    // see: A signed figure that rounds to nought is written with no sign and the sweep fails a page drawing a signed nought in dollars
    [Fact]
    public void ANoughtInDollarsCarriesNoSignAndTheSweepFailsAPageDrawingOneThatDoes()
    {
        Assert.Equal(("$0.00", "$0.00", "-$0.01", "$0.01"), (SignedFigure.Loss(-0.004, SignedFigure.Cents), SignedFigure.Loss(0, SignedFigure.Cents), SignedFigure.Loss(-0.006, SignedFigure.Cents), SignedFigure.Loss(0.006, SignedFigure.Cents)));
        Assert.Equal(("$0.00", "+$1,250.00", "-$0.40"), (SignedFigure.Of(-0.004m, SignedFigure.Money), SignedFigure.Of(1250m, SignedFigure.Money), SignedFigure.Of(-0.4m, SignedFigure.Money)));
        Assert.Equal("on average $0.00 made, then -$0.001 and -$0.50", SignedFigure.AsRead("on average -$0.00 made, then -$0.001 and -$0.50"));

        foreach (var wrong in new[] { "-$0.00", "−$0.00", "-$0" })
        {
            Assert.Contains("a nought with a loss's sign", Assert.Single(SiteSweep.Leftovers($"<td>{wrong} per $1 risked</td>")), StringComparison.Ordinal);
        }

        Assert.Empty(SiteSweep.Leftovers("<td>$0.00, -$0.01, -$0.50 and -$0.001</td>"));
    }

    // A sweep that found nothing wrong leads with what it drew and opens saying every page held.
    [Fact]
    public void ACleanSweepLeadsWithWhatItDrewAndSaysNothingWasWrong()
    {
        var clean = new SiteSweepResult(new DateOnly(2026, 12, 14), new DateTimeOffset(2026, 12, 16, 2, 18, 0, TimeSpan.Zero), SiteSweepResult.Clean, 3880, 100_000, []);

        Assert.Equal("The sweep of every page drew 3,880 pages and found nothing wrong on them.", clean.Lead);
        Assert.StartsWith("Every page held when every page was checked on ", clean.Opening, StringComparison.Ordinal);
        Assert.StartsWith("Every main page held after the night of 14 Dec", (clean with { Reach = SiteSweepResult.MainPages }).Opening, StringComparison.Ordinal);
        Assert.EndsWith("drew 1 page and found nothing wrong on it.", (clean with { Screens = 1 }).Lead, StringComparison.Ordinal);
    }

    // A rule's plan sentence says every clause its plan buys and sells by: the open it buys nothing under, its range and the days
    // it holds; and the plan read back off a rule's stored words keeps its clauses with it, so no clause is drawn as a part of
    // its own.
    [Fact]
    public void APlansSentenceSaysItsFloorItsRangeAndTheDaysItHolds()
    {
        var plan = new PlanCombination(PlanPoints.DistanceEntry(1), 5, PlanPoints.TypicalStop(2), PlanPoints.RuleSale) { LevelFloor = 1, Sessions = 12 };
        var sentence = RuleSentences.PlanSentence(plan);

        Assert.Contains("buys nothing on an open more than 1 typical daily move under that price", sentence, StringComparison.Ordinal);
        Assert.EndsWith(", selling what it still holds after 12 trading days", sentence, StringComparison.Ordinal);

        var ranged = RuleSentences.PlanSentence(new PlanCombination(PlanPoints.NextOpen, 0, PlanPoints.TypicalStop(2), PlanPoints.RuleSale) { Range = new RangeWidths(0.5, 2) });

        Assert.Contains("buys at the next open, in its range: " + new RangeWidths(0.5, 2).Words, ranged, StringComparison.Ordinal);
        Assert.DoesNotContain("trading days", ranged, StringComparison.Ordinal);
    }
}
