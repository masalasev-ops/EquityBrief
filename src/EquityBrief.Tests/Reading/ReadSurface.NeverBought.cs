using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Returns;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-04: a pick its account never bought is in no count of open or closed trades, no total and
// no return on any page, and is drawn apart with the account's reason; and a stock an account bought again while it held it keeps
// both trades, the second saying so on every page that draws it.
// see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
// see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
public partial class ReadSurface
{
    static readonly DateOnly UntakenNight = new(2026, 11, 30);

    static OrderStatus Untaken(string family, string ticker, DateOnly listed, string why) =>
        new("GSPC", SetupNames.WhoOf(family, "S&P 500"), ticker, listed, OrderStatus.NotBought) { Family = family, Untaken = why };

    // Eleven trades of 100 shares at 100 want 10,000 each of an account of 100,000: the eleventh finds no cash. Walked with it and
    // without it the account's cash, worth each session, return and its ten trades are the same to the cent, the stock it never
    // bought doubling by the last session and moving none of them.
    [Fact]
    public void AnAccountsWorthReturnAndCashNeverCountAPickItNeverBought()
    {
        DateOnly[] days = [.. Enumerable.Range(2, 13).Select(day => new DateOnly(2026, 11, day))];
        PaperTrade Trade(int at) => new("T" + at, days[at - 1], 100m, 99.9m, null, null, null, 1, Listed: days[at - 1].AddDays(-1));
        PaperWalk Walked(int trades) =>
            PaperAccount.Walk(AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, [.. Enumerable.Range(1, trades).Select(Trade)], days, (ticker, session) => ticker == "T11" && session == days[^1] ? 200m : session == days[^1] ? 101m : 100m);

        var with = Walked(11);
        var without = Walked(10);

        Assert.Equal((0L, PaperAccount.UnderTheCash), with.Trades.Where(one => one.Trade.Ticker == "T11").Select(one => (one.Shares, one.Skipped)).Single());
        Assert.Equal(without.Values, with.Values);
        Assert.Equal((without.Cash, without.Invested, without.Return), (with.Cash, with.Invested, with.Return));
        Assert.Equal(PaperAccount.Held(without, days[^1]), PaperAccount.Held(with, days[^1]));

        // Ten stocks of 100 shares up a dollar: 1,000 on 100,000.
        Assert.Equal(101_000m, with.Values[^1].Value);
    }

    // Five of the S&P 500's pullback's trades, one open, one at its target and one stopped out that the account bought, and an open
    // one and one at its target it had no cash for: the counts hold the three, the two stand apart with no end, sale, sessions or
    // result, and the rule's own record still reads the target both reached.
    [Fact]
    public void PastPicksCountsWhatTheAccountBoughtAndDrawsTheRestAsNotBought()
    {
        PickCell Cell(string ticker, string status, double? result = null) =>
            new(ticker, null, new DateOnly(2026, 11, 20), "plan", 100m, 95m, 110m, status, 4, result, 1.05, result is null ? null : UntakenNight, result is null ? null : 10, UntakenNight, 105m, 40);

        PickCell[] cells =
        [
            Cell("HELD", PickStatus.Open),
            Cell("WON", PickStatus.Target, 2),
            Cell("LOST", PickStatus.Stopped, -1),
            Cell("CASH", PickStatus.Open),
            Cell("CASHWON", PickStatus.Target, 2),
        ];
        var listed = new DateOnly(2026, 11, 20);
        var book = new OrderStatusBook(UntakenNight, true, [Untaken("pullback", "CASH", listed, PaperAccount.UnderTheCash), Untaken("pullback", "CASHWON", listed, PaperAccount.UnderTheCash), Untaken("drift", "HELD", listed, PaperAccount.UnderTheCash)]);
        var taken = PickCells.AsTaken(cells, book);
        var summary = PicksScreen.Summary(taken, UntakenNight);

        Assert.Equal([PickStatus.Open, PickStatus.Target, PickStatus.Stopped, PickStatus.NotBought, PickStatus.NotBought], taken.Select(cell => cell.Status));
        Assert.Equal((5, 1, 1, 1, 2, 3, 2), (summary.Listed, summary.Open, summary.Target, summary.Stopped, summary.Finished, summary.Bought, summary.NotBought));
        Assert.Equal((3, 2), (summary.Decided, summary.DecidedAtTarget));
        Assert.All(taken.Where(cell => cell.NotTaken is not null), cell => Assert.Equal((null, null, null, OrderStatuses.NoFreeCash), (cell.EndedOn, cell.Along, cell.Sessions, cell.NotTaken)));
        Assert.Single(PicksScreen.Filtered(taken, PickStatus.Open));

        var table = WebUtility.HtmlDecode(new MarkRenderer().PicksTable(taken, named: true, UntakenNight));
        var row = Assert.Single(Blocks(table, "<tr data-ticker=\"CASHWON\".*?</tr>"));

        Assert.Contains("<td class=\"status\">Not bought: " + OrderStatuses.NoFreeCash + "</td>", row, StringComparison.Ordinal);
        Assert.Contains("data-result=\"none\"", row, StringComparison.Ordinal);
        Assert.Contains("data-result=\"2\"", Assert.Single(Blocks(table, "<tr data-ticker=\"WON\".*?</tr>")), StringComparison.Ordinal);
    }

    // Every group's count and the line of an earlier version's holding, over a drift account
    // whose running revision bought one of its two trades and whose earlier revision bought one of its two: two of the system's four
    // stand, one of each revision, at the mean return of the two it bought.
    [Fact]
    public void EveryGroupsCountHoldsOnlyWhatTheAccountsBought()
    {
        var bought = new DateOnly(2026, 11, 20);
        PaperTrade Trade(string ticker) => new(ticker, bought, 100m, 95m, null, null, null, 1, Listed: bought.AddDays(-1), Target: 110m);
        var account = new PaperAccountSource("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "words", null, false, [(Trade("NEW"), null), (Trade("NEWCASH"), null)], bought)
        {
            Earlier = [(Trade("OLD"), null, "Revision 1"), (Trade("OLDCASH"), null, "Revision 1")],
        };
        var view = new PaperAccountView("list-drift", DriftRule.Name, PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 2, 0, null, bought);
        var book = new OrderStatusBook(UntakenNight, true, [.. new[] { "NEWCASH", "OLDCASH" }.Select(ticker => Untaken(DriftRule.Name, ticker, bought.AddDays(-1), PaperAccount.UnderTheCash))]);
        var sources = PaperBooks.WithUntaken([account], [view], book);
        decimal? Close(string ticker, DateOnly session) => ticker.EndsWith("CASH", StringComparison.Ordinal) ? 200m : ticker == "NEW" ? 110m : 120m;

        var all = TradeGroups.Of([account], UntakenNight, Close, [], "GSPC");
        var groups = TradeGroups.Of(sources, UntakenNight, Close, [], "GSPC");

        Assert.Equal((4, 2, 2), (all.System.Open, all.ThisVersion.Open, all.EarlierVersions.Open));
        Assert.Equal((2, 1, 1), (groups.System.Open, groups.ThisVersion.Open, groups.EarlierVersions.Open));
        Assert.Equal(0.15, groups.System.MeanReturn!.Value, 10);
        Assert.Single(TradeGroups.EarlierHoldings(sources, "OLD", UntakenNight));
        Assert.Empty(TradeGroups.EarlierHoldings(sources, "OLDCASH", UntakenNight));
    }

    // MTN as the S&P 400's pullback, revision 2, listed it on 13 Nov at a close of $152.61 with a stored stop of $149.06, its
    // plan bought on 23 Nov at $145.00 and placing its stop 4 typical days of $4.4375 under that fill: $127.25, worked by hand.
    // Its earlier revision's account, the walk Accounts draws its open trade from, holds it on $127.25 and never $149.06.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void AnEarlierRevisionsPlanTradeSellsByTheStopItsPlanPlacedFromItsFill()
    {
        var listed = new DateOnly(2026, 11, 13);
        var bought = new DateOnly(2026, 11, 23);
        var mtn = new PaperTrade("MTN", bought, 145.00m, 149.06m, null, null, null, 1, Listed: listed, Target: 163.99m);
        var order = new EquityBrief.Core.Loop.PlanOrder("words", "1.13 typical days under the close", 147.5, 10, EquityBrief.Core.Loop.PlanPoints.TypicalStop(4), 140, null, 4.4375, null, [], null, null, 63);
        var row = new PlannedTradeRow("the live pullback rule, revision 2", "MID", "pullback", "MTN", listed, 1, 152.61m, 149.06m, null, null, 10, order, bought, 145.00m, false, null, null, null);
        var account = new PaperAccountSource("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", null, false, [], bought, Listed: "the live pullback rule, revision 3")
        {
            Earlier = [(mtn, null, "Revision 2")],
        };

        var held = Assert.Single(Assert.Single(PlannedTrades.Accounts([account], [row])).Earlier!);

        Assert.Equal((145.00m, 127.25m, "Revision 2"), (held.Trade.Buy, held.Trade.Stop!.Value, held.Version));

        DateOnly[] sessions = [bought, new(2026, 11, 24), new(2026, 12, 10)];
        var walk = Assert.Single(PaperBooks.EarlierWalks(Assert.Single(PlannedTrades.Accounts([account], [row])), AccountSettings.Example, sessions, sessions[^1], (_, _) => 135m)).Walk;

        Assert.Equal(127.25m, Assert.Single(walk.Trades).Trade.Stop!.Value);
    }

    // APD on the S&P 500's pullback, its order of 24 Nov reaching its price on 10 Dec while its account held no free cash: its
    // Picked before row reads "Reached its price on 10 Dec, not bought: no free cash in the account", the words its state carries
    // and its page's heading says, with no result; beside it a pick its account bought none of whose order never reached its
    // price still reads "Not bought: " with why, the row's own words where its stored record says it in others.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    [Fact]
    public void APickedBeforeRowOfAnOrderReachedAndNotBoughtSaysTheDayItReachedItsPriceAndWhy()
    {
        var listed = new DateOnly(2026, 11, 24);
        var night = new DateOnly(2026, 12, 11);
        var reached = Untaken("pullback", "APD", listed, PaperAccount.UnderTheCash) with { Reason = OrderStatuses.ReasonOf(PaperAccount.UnderTheCash), ReachedOn = new DateOnly(2026, 12, 10) };
        var never = Untaken("pullback", "NVR", listed, PaperAccount.UnderTheCash) with { Reason = OrderStatuses.ReasonOf(PaperAccount.UnderTheCash) };
        var earlier = never with { Ticker = "MAA", StoredWords = "Not bought: no cash at the open" };
        var book = new OrderStatusBook(night, true, [reached, never, earlier]);
        PickCell Cell(string ticker) => new(ticker, null, listed, "plan", 262m, 251m, 284m, PickStatus.Open, 12, null, 1.0, null, null, night, 262m, 40);
        var table = WebUtility.HtmlDecode(new MarkRenderer().PicksTable(PickCells.AsTaken([Cell("APD"), Cell("NVR"), Cell("MAA")], book), named: false, night));
        var apd = Assert.Single(Blocks(table, "<tr data-ticker=\"APD\".*?</tr>"));

        Assert.Contains("<td class=\"status\">Reached its price on 10 Dec, not bought: no free cash in the account</td>", apd, StringComparison.Ordinal);
        Assert.Contains("data-result=\"none\"", apd, StringComparison.Ordinal);
        Assert.Contains("<td class=\"status\">Not bought: no free cash in the account</td>", Assert.Single(Blocks(table, "<tr data-ticker=\"NVR\".*?</tr>")), StringComparison.Ordinal);
        Assert.Contains("<td class=\"status\">Not bought: no free cash in the account</td>", Assert.Single(Blocks(table, "<tr data-ticker=\"MAA\".*?</tr>")), StringComparison.Ordinal);
    }

    // The same MTN where a replay under revision 2 reproduced it, so the account keeps it in the trades its revision's replay
    // carried rather than its earlier revisions' own: Paper trading's page for revision 2 draws it from that list, and its walk
    // holds it on $127.25 there too, never on the $149.06 its listing stored.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void AReplayedEarlierRevisionsPlanTradeSellsByTheStopItsPlanPlacedFromItsFill()
    {
        var listed = new DateOnly(2026, 11, 13);
        var bought = new DateOnly(2026, 11, 23);
        var mtn = new PaperTrade("MTN", bought, 145.00m, 149.06m, null, null, null, 1, Listed: listed, Target: 163.99m);
        var order = new EquityBrief.Core.Loop.PlanOrder("words", "1.13 typical days under the close", 147.5, 10, EquityBrief.Core.Loop.PlanPoints.TypicalStop(4), 140, null, 4.4375, null, [], null, null, 63);
        var row = new PlannedTradeRow("the live pullback rule, revision 2", "MID", "pullback", "MTN", listed, 1, 152.61m, 149.06m, null, null, 10, order, bought, 145.00m, false, null, null, null);
        var account = new PaperAccountSource("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", null, false, [], bought, Listed: "the live pullback rule, revision 3")
        {
            Same = [(mtn, null)],
        };

        var held = Assert.Single(Assert.Single(PlannedTrades.Accounts([account], [row])).Same);

        Assert.Equal((145.00m, 127.25m), (held.Trade.Buy, held.Trade.Stop!.Value));

        DateOnly[] sessions = [bought, new(2026, 11, 24), new(2026, 12, 10)];
        var walk = Assert.Single(PaperBooks.EarlierWalks(Assert.Single(PlannedTrades.Accounts([account], [row])), AccountSettings.Example, sessions, sessions[^1], (_, _) => 135m)).Walk;
        var walked = Assert.Single(walk.Trades);

        Assert.Equal((127.25m, (DateOnly?)null), (walked.Trade.Stop!.Value, walked.Trade.Ended));
    }

    // The same MTN where a variant of the pullback filled it from the same night at the same $145.00 under a plan of its own placing
    // its stop 3 typical days under the fill, $131.6875, and its row is read first: revision 2's trade on the running revision's
    // account still sells by its live rule's $127.25, and the variant's own earlier trade by its own $131.6875, worked by hand. The
    // states every page reads hold revision 2's trade on $127.25 where its live rule's order bought at the next open, which leaves
    // it to the earlier revisions' walk, and say no stop sat too close under its buy.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    [Fact]
    public void AnEarlierRevisionsPlanTradeSellsByItsOwnAccountsPlanAndNeverAVariantsOfTheSameNight()
    {
        const string Variant = "pullback on the S&P 400, a stop 3 typical days under";
        var listed = new DateOnly(2026, 11, 13);
        var bought = new DateOnly(2026, 11, 23);
        var mtn = new PaperTrade("MTN", bought, 145.00m, 149.06m, null, null, null, 1, Planned: 152.61m, Listed: listed, Target: 163.99m);
        EquityBrief.Core.Loop.PlanOrder Order(string entry, int stop) => new("words", entry, entry == EquityBrief.Core.Loop.PlanPoints.NextOpen ? null : 147.5, 10, EquityBrief.Core.Loop.PlanPoints.TypicalStop(stop), 140, null, 4.4375, null, [], null, null, 63);
        PlannedTradeRow Row(string owner, string entry, int stop) => new(owner, "MID", "pullback", "MTN", listed, 1, 152.61m, 149.06m, null, null, 10, Order(entry, stop), bought, 145.00m, false, null, null, null);
        PlannedTradeRow[] rows = [Row(Variant, "1.13 typical days under the close", 3), Row("the live pullback rule, revision 2", "1.13 typical days under the close", 4)];
        var head = new PaperAccountSource("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", null, false, [], bought, Listed: "the live pullback rule, revision 3")
        {
            Earlier = [(mtn, null, "Revision 2")],
        };
        var variant = new PaperAccountSource("variant", "pullback", PaperAccountView.Variant, "Variant", Variant, null, false, [], bought, Listed: Variant)
        {
            Earlier = [(mtn, null, PaperBooks.BeforeRevision)],
        };

        var accounts = PlannedTrades.Accounts([head, variant], rows);

        Assert.Equal(127.25m, Assert.Single(accounts[0].Earlier!).Trade.Stop!.Value);
        Assert.Equal(131.6875m, Assert.Single(accounts[1].Earlier!).Trade.Stop!.Value);

        // Waiting at $147.50, its order carries that price and the stop its plan places from it, 4 typical days under, $129.75.
        Assert.Equal((147.50m, 129.75m), (Assert.Single(accounts[0].Earlier!).Trade.OrderPrice!.Value, Assert.Single(accounts[0].Earlier!).Trade.OrderStop!.Value));

        PlannedTradeRow[] atTheOpen = [Row(Variant, "1.13 typical days under the close", 3), Row("the live pullback rule, revision 2", EquityBrief.Core.Loop.PlanPoints.NextOpen, 4)];
        var walked = Assert.Single(PlannedTrades.Accounts([head], atTheOpen)[0].Earlier!).Trade;

        // Bought at the open, it names no price on its night, whatever its night closed at.
        // see: An account reads a stop for being too close from the price it pays, and an order waiting at a price is also read from that price before it is placed
        Assert.Equal(((decimal?)null, (decimal?)null), (walked.OrderPrice, walked.OrderStop));

        var rules = new AccountOrders(SetupNames.WhoOf("pullback", "S&P 400"), false, [], [], "pullback") { EarlierWalked = [new PaperTaken(walked, 65, null)] };
        var state = Assert.Single(OrderStatuses.Of(new IndexOrders("MID", "S&P 400", atTheOpen, [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal)), UntakenNight, true), one => one.Ticker == "MTN");

        Assert.Equal((OrderStatus.Bought, 127.25m, (decimal?)null), (state.Kind, state.Stop!.Value, state.CloseStop));
    }

    // MSCI and MO on the S&P 500's pullback as the account bought them in November, each a second time while it held the first, and
    // beside them a stock sold before it was bought again and one held once: the second trades of the two alone say so, on the states
    // every page reads, on the stock's plans, on Past picks and on Accounts, whose header says the account holds two stocks twice. A
    // second trade listed from the night the check binds is bought by no walk and says why instead.
    [Fact]
    public void AStockBoughtAgainWhileHeldKeepsBothTradesAndTheSecondSaysSo()
    {
        const string Says = "Bought again while the account already held this stock";

        PaperTrade Trade(string ticker, int listed, int bought, decimal at, int? ended = null) =>
            new(ticker, new DateOnly(2026, 11, bought), at, at * 0.9m, ended is { } day ? new DateOnly(2026, 11, day) : null, ended is null ? null : at * 1.1m, null, 1, Listed: new DateOnly(2026, 11, listed), Target: at * 1.2m);
        PaperTrade[] trades =
        [
            Trade("MO", 18, 19, 74.44m), Trade("MO", 25, 27, 74.95m),
            Trade("MSCI", 17, 20, 618.47m), Trade("MSCI", 24, 25, 631m),
            Trade("SOLD", 10, 11, 50m, 18), Trade("SOLD", 19, 20, 55m),
            Trade("ONCE", 19, 20, 40m),
        ];
        var who = SetupNames.WhoOf("pullback", "S&P 500");
        var rules = new AccountOrders(who, false, trades, [], "pullback") { Walked = [.. trades.Select((trade, at) => new PaperTaken(trade, 10 + at, null))] };
        var index = new IndexOrders("GSPC", "S&P 500", [], [rules], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var states = OrderStatuses.Of(index, UntakenNight, true);

        Assert.Equal(Says, OrderStatuses.AgainWords);
        Assert.Equal([("MO", new DateOnly(2026, 11, 25)), ("MSCI", new DateOnly(2026, 11, 24))], states.Where(state => state.AgainNote == OrderStatuses.AgainLeftOut).Select(state => (state.Ticker, state.Listed)).Order());
        Assert.Equal(7, states.Count(state => state.Kind is OrderStatus.Bought or OrderStatus.Sold));

        // The night still being written keeps the mark on a trade an earlier night recorded.
        Assert.Equal(2, OrderStatuses.Of(index, UntakenNight, false).Count(state => state.BoughtAgain));

        // Past picks' row of each.
        var book = new OrderStatusBook(UntakenNight, true, states);
        PickCell Cell(int listed) => new("MSCI", null, new DateOnly(2026, 11, listed), "plan", 620m, 555m, 700m, PickStatus.Open, 4, null, 1.0, null, null, UntakenNight, 620m, 40);
        var table = WebUtility.HtmlDecode(new MarkRenderer().PicksTable(PickCells.AsTaken([Cell(24), Cell(17)], book), named: true, UntakenNight));

        Assert.Contains(Says, Assert.Single(Blocks(table, "<tr data-ticker=\"MSCI\" data-night=\"2026-11-24\".*?</tr>")), StringComparison.Ordinal);
        Assert.DoesNotContain(Says, Assert.Single(Blocks(table, "<tr data-ticker=\"MSCI\" data-night=\"2026-11-17\".*?</tr>")), StringComparison.Ordinal);

        // Accounts' rows and header, and the rule's own page's.
        var head = new PaperAccountView("list-pullback", "pullback", PaperAccountView.Live, "Live", "words", "not tested", null, "risks", [], null, 7, 1, null, new DateOnly(2026, 11, 16));
        PaperTrade[] held = [.. trades.Where(trade => trade.Ended is null)];
        var walk = new PaperWalk([(UntakenNight, 0m)], [.. held.Select(trade => new PaperTaken(trade, 10, null))], held.Length, 0, 0, null, null, null, null, null, []) { Cash = 0m };
        var page = new PaperPageView([head], [], [], [], new PaperNotBought([]), [], null)
        {
            Statement = [new PaperStatementRow("pullback", "list-pullback", "revision 1", false, EquityBrief.Core.Paper.PaperStatement.Of(walk, 10_000m, (_, _) => null))],
            Statuses = book,
            Traded = new Dictionary<string, IReadOnlyList<PaperBoughtView>>(StringComparer.Ordinal)
            {
                ["list-pullback"] =
                [
                    .. trades.Where(trade => trade.Ended is null).Select(trade => new PaperBoughtView("list-pullback", "pullback", trade.Ticker, null, trade.ListedOn, trade.Bought, trade.Buy, trade.Stop, trade.Target, false, 63, null, new PaperPosition(trade.Buy, trade.Buy, trade.Stop, 0, 0, 5, "on track"), null, [], null) { Shares = 10 }),
                ],
            },
        };
        var accounts = WebUtility.HtmlDecode(MarkRenderer.StatementSummary(page, new PaperLink("500")) + MarkRenderer.StatementOpen(page));
        var rule = WebUtility.HtmlDecode(new MarkRenderer().RevisionCard(page, head, null, new PaperLink("500")));

        Assert.Contains("<span class=\"row-note\" data-held-twice data-as-worded>Holds two stocks twice: MO and MSCI</span>", accounts, StringComparison.Ordinal);
        Assert.Contains("data-held-twice data-as-worded>Holds two stocks twice: MO and MSCI", rule, StringComparison.Ordinal);

        // What each open trade risks is said as what it loses sold at its stop.
        Assert.Contains("<th class=\"r\">At risk if sold at its stop</th>", rule, StringComparison.Ordinal);

        // The page's words for the reader leave the line as worded: it never reads "already kept" on Accounts or the rule's page.
        // see: A second trade an account bought of a stock it held keeps both trades, and every page says it was bought while held
        foreach (var drawn in new[] { accounts, rule })
        {
            var read = ReaderText.Page(drawn);

            Assert.Contains(Says, read, StringComparison.Ordinal);
            Assert.Contains("Holds two stocks twice: MO and MSCI", read, StringComparison.Ordinal);
            Assert.DoesNotContain("already kept", read, StringComparison.Ordinal);
        }
        Assert.Equal(["MO 2026-11-25", "MSCI 2026-11-24"], Blocks(accounts, "<tr class=\"st-trade\".*?</tr>").Where(row => row.Contains(Says, StringComparison.Ordinal)).Select(TickerAndNight).Order(StringComparer.Ordinal));
        Assert.Equal(["MO 2026-11-25", "MSCI 2026-11-24"], Blocks(rule, "<tr data-ticker=.*?</tr>").Where(row => row.Contains(Says, StringComparison.Ordinal)).Select(TickerAndNight).Order(StringComparer.Ordinal));
        Assert.Null(MarkRenderer.HeldTwice([]));

        // The stock's own plans.
        var plans = StockPlans.Of("MSCI", book, 620m, [], null, null, _ => null, "500").Every;

        Assert.Contains(plans, plan => plan.Listed == new DateOnly(2026, 11, 24) && plan.What!.EndsWith(". " + OrderStatuses.AgainLeftOut, StringComparison.Ordinal));
        Assert.DoesNotContain(plans, plan => plan.Listed == new DateOnly(2026, 11, 17) && plan.What!.Contains(Says, StringComparison.Ordinal));
    }

    static string TickerAndNight(string row)
    {
        var found = System.Text.RegularExpressions.Regex.Match(row, "data-ticker=\"([A-Z]+)\".*?data-listed=\"([0-9-]+)\"");

        return found.Groups[1].Value + " " + found.Groups[2].Value;
    }
}
