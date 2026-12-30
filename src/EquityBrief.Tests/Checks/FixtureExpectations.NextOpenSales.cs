using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Data;
using EquityBrief.Worker.Fills;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Paper;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: Fundamentals sells at the next open after the close that decides it, each case worked by hand. The week is the
// books' own: bought at $101.00 on 6 January from a close of $100.00, the stop $95.00 and the take-profit $110.00, closing at $110.50 on
// the 11th and opening at $110.00 on the 12th.
// see: Fundamentals sells at the next open after the close that decides it
public partial class FixtureExpectations
{
    const string NextOpenBuy = "held 01-05 to 01-05; bought 01-06 at 101.00; stop 95.00, take-profit 110.00";

    // What its account did with the week's order, with the close that decided each sale. A session opening at nought never opened.
    static string OfFundamentals(
        IEnumerable<(double Open, double Low, double Close)> sessions, DateOnly? night = null, bool half = false, Func<DateOnly, DateOnly, (DateOnly On, string Why)?>? sells = null)
    {
        var bars = HeldBars(sessions);
        var stand = HeldOrders.OfBook(
            new BookOrder(ImprovingRule.Name, [OrderReadNight], _ => new BuyRange(101, 96), (_, paid) => new BookPlaces(paid - 6, paid + 9, half), sells ?? ((_, _) => null)) { Night = night ?? bars.Sessions[^1] },
            Jan(5),
            null,
            bars,
            HeldBut(Jan(6)))!;

        return SaidOf(stand)
            + (stand.HalfFiredOn is { } first ? "; half decided " + Day(first)[5..] + (stand.HalfSale is { } price ? " at " + AtTwo(Statistic.ToPrice(price)) : string.Empty) : string.Empty)
            + (stand.FiredOn is { } fired ? "; decided " + Day(fired)[5..] : string.Empty);
    }

    [Fact]
    public void FundamentalsSellsAtTheNextOpenAfterTheCloseThatDecidesIt()
    {
        (DateOnly On, string Why)? NoLonger(DateOnly day, DateOnly bought) => day == Jan(11) ? (day, ImprovingRule.ScoreFell) : null;

        // Out of the index after its session of the 7th, as the night of the 8th reads it, or as its rule's own record ended it that day.
        (DateOnly On, string Why)? Left(DateOnly day, DateOnly bought) => day >= Jan(8) ? (Jan(7), RuleWording.IndexFamilies.LeftTheIndex) : null;

        (DateOnly On, string Why)? EndedThen(DateOnly day, DateOnly bought) => day >= Jan(7) ? (Jan(7), RuleWording.IndexFamilies.LeftTheIndex) : null;

        (DateOnly On, string Why)? LeftThatNight(DateOnly day, DateOnly bought) => day == Jan(7) ? (day, RuleWording.IndexFamilies.LeftTheIndex) : null;

        (DateOnly On, string Why)? Replaced(DateOnly day, DateOnly bought) => day == Jan(8) ? (day, ReplacedTrades.Closed) : null;

        (DateOnly On, string Why)? LeftLater(DateOnly day, DateOnly bought) => day >= Jan(12) ? (Jan(11), RuleWording.IndexFamilies.LeftTheIndex) : null;

        (double, double, double)[] longer = [.. BookWeek, (100.2, 99, 100)];

        (string Case, string Said, string Worked)[] cases =
        [
            // (110 - 101) / 100, and held with why it sells while that open has not come.
            ("took profit", "sold, " + NextOpenBuy + "; ended 01-12 at 110.00 for 0.0900; took profit; decided 01-11", OfFundamentals(BookWeek)),
            ("took profit, its open to come", "bought, " + NextOpenBuy + "; took profit; decided 01-11", OfFundamentals(BookWeek.Take(6))),

            // Closed at $94.99 and opened at $93.00: (93 - 101) / 100.
            ("a cent under its stop", "sold, " + NextOpenBuy + "; ended 01-11 at 93.00 for -0.0800; a close under its stop; decided 01-08", OfFundamentals(With(With(BookWeek, 4, 104, 94, 94.99), 5, 93, 92, 92.5))),
            ("at its stop", "bought, " + NextOpenBuy, OfFundamentals(With(BookWeek, 4, 104, 94, 95).Take(5))),

            // Half at the open of the 12th, its stop then at the $101.00 paid: closed at $100.90, the rest at the $100.20 of the 13th,
            // (110 / 101 - 1) / 2 + (100.20 - 101) / 100 / 2, and with the half at $112.00 its own open and not the $110.00 aimed at.
            ("half, then the buy", "sold, " + NextOpenBuy + "; half 01-12; ended 01-13 at 100.20 for 0.0406; a close under its stop; half decided 01-11 at 110.00; decided 01-12", OfFundamentals(longer, half: true)),
            ("half, over its take-profit", "sold, " + NextOpenBuy + "; half 01-12; ended 01-13 at 100.20 for 0.0505; a close under its stop; half decided 01-11 at 112.00; decided 01-12", OfFundamentals(With(longer, 6, 112, 100, 100.9), half: true)),
            ("half, its open to come", "bought, " + NextOpenBuy + "; half decided 01-11", OfFundamentals(BookWeek.Take(6), half: true)),
            ("half sold, the rest's open to come", "bought, " + NextOpenBuy + "; half 01-12; a close under its stop; half decided 01-11 at 110.00; decided 01-12", OfFundamentals(BookWeek, half: true)),

            // A reason that is no price waits for the next open too.
            ("its score fell", "sold, " + NextOpenBuy + "; ended 01-12 at 110.00 for 0.0900; " + ImprovingRule.ScoreFell + "; decided 01-11", OfFundamentals(BookWeek, sells: NoLonger)),

            // Out of the index it sells at the open after its last session, or at that session's close where it never opened again; and a
            // stock halted while still a member waits.
            ("left the index", "sold, " + NextOpenBuy + "; ended 01-08 at 104.00 for 0.0300; left the index; decided 01-07", OfFundamentals(BookWeek, sells: Left)),
            ("left the index and never opened", "sold, " + NextOpenBuy + "; ended 01-07 at 103.00 for 0.0200; left the index; decided 01-07", OfFundamentals(BookWeek.Take(4), Jan(8), sells: EndedThen)),
            ("left the index tonight", "bought, " + NextOpenBuy + "; left the index; decided 01-07", OfFundamentals(BookWeek.Take(4), Jan(7), sells: EndedThen)),
            ("said to have left on that night alone", "sold, " + NextOpenBuy + "; ended 01-07 at 103.00 for 0.0200; left the index; decided 01-07", OfFundamentals(BookWeek.Take(4), Jan(8), sells: LeftThatNight)),

            // Closed because its version was replaced it sells at that day's own open, and no close decided it.
            ("its version replaced", "sold, " + NextOpenBuy + "; ended 01-08 at 104.00 for 0.0300; " + ReplacedTrades.Closed, OfFundamentals(BookWeek, sells: Replaced)),
            ("took profit at its last close ever", "sold, " + NextOpenBuy + "; ended 01-11 at 110.50 for 0.0950; took profit; decided 01-11", OfFundamentals(BookWeek.Take(6), Jan(13), sells: LeftLater)),
            ("took profit and halted since", "bought, " + NextOpenBuy + "; took profit; decided 01-11", OfFundamentals(BookWeek.Take(6), Jan(13))),
            ("the next day without an open", "sold, " + NextOpenBuy + "; ended 01-13 at 100.20 for -0.0080; took profit; decided 01-11", OfFundamentals(With(longer, 6, 0, 0, 100.9))),
        ];

        Assert.Equal(cases.Select(one => (one.Case, one.Said)), cases.Select(one => (one.Case, one.Worked)));
    }

    // The same prices from the night of 30 December and from the night after it. The first night's order was listed by the version that
    // sells at the close, bought at $100.40 and sold at $110.50; the next one's sells at the open after it, at $110.00. Of the three
    // strategies that pick once a month only Fundamentals changed, and none of the others on any night.
    [Fact]
    public void AnOrderListedBeforeTheChangeSellsAtTheCloseStillAndNoOtherStrategyChanged()
    {
        var before = NextOpenSales.From.AddDays(-1);

        string Listed(DateOnly night, string family)
        {
            var bars = HeldBars(BookWeek) with { Sessions = [.. Enumerable.Range(0, BookWeek.Length).Select(step => OrderNewsDays.Step(night, step))] };
            var stand = HeldOrders.Lost(new BookOrder(family, [night], _ => new BuyRange(101, 96), (_, paid) => new BookPlaces(paid - 6, paid + 9, false), (_, _) => null), bars, Stopped(family))!;

            return FormattableString.Invariant($"{stand.State} on session {bars.IndexOf(stand.EndedOn!.Value)} at {stand.Sale:0.00} for {stand.Result:0.0000}");
        }

        Assert.Equal(new DateOnly(2026, 12, 31), NextOpenSales.From);
        Assert.Equal("sold on session 5 at 110.50 for 0.1010", Listed(before, ImprovingRule.Name));
        Assert.Equal("sold on session 6 at 110.00 for 0.0960", Listed(NextOpenSales.From, ImprovingRule.Name));
        Assert.All([QualityRule.Name, HeavyweightRule.Name], family => Assert.Equal("sold on session 5 at 110.50 for 0.1010", Listed(NextOpenSales.From, family)));
        Assert.False(NextOpenSales.Of(null, NextOpenSales.From));

        Assert.Equal(
            [(ImprovingRule.Name, false), (QualityRule.Name, true), (HeavyweightRule.Name, true), (DriftRule.Name, false)],
            new[] { ImprovingRule.Name, QualityRule.Name, HeavyweightRule.Name, DriftRule.Name }.Select(family => (family, HowItSells.AtThatClose(family, NextOpenSales.From))));
        Assert.True(HowItSells.AtThatClose(ImprovingRule.Name, before));
    }

    // The change is a version of its own on each index from the session of 31 December: that session runs the new one, the session before
    // it the one of 1 December, and what the older one holds is sold at the open of the 31st and its orders cancelled then.
    [Fact]
    public void FundamentalsRunsANewVersionFromTheFirstSessionItSellsAtTheNextOpen()
    {
        CandidateRow[] register =
        [
            .. NewsOrders.Where(order => order.Family is ImprovingRule.Name or QualityRule.Name)
                .Select((order, at) => new CandidateRow(at + 1, LiveRuleOf(order), EvaluatorOf(order), "registered", null, new DateTimeOffset(2026, 11, 15, 20, 0, 0, TimeSpan.Zero), "{}")),
        ];

        DateOnly[] From(string family, DateTimeOffset at) => [.. RunningSettings.Of(register, at).Where(one => one.Strategy == family).Select(one => one.From)];

        var (ranged, changed) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal([ranged, ranged, ranged], From(ImprovingRule.Name, InNewYork(new(2026, 12, 30), 16, 0)));
        Assert.Equal([changed, changed, changed], From(ImprovingRule.Name, InNewYork(changed, 16, 0)));
        Assert.Equal([ranged, ranged, ranged], From(QualityRule.Name, InNewYork(changed, 16, 0)));

        var running = RunningSettings.Of(register, InNewYork(changed, 16, 0));

        Assert.All(NewsOrders.Where(order => order.Family == ImprovingRule.Name), order =>
        {
            var now = ReplacedTrades.ReplacedBy(running, order.Index, ImprovingRule.Name, LiveRuleOf(order), new(2026, 12, 30));

            Assert.NotNull(now);
            Assert.Equal(changed, ReplacedTrades.ClosesOn(now, LiveRuleOf(order), new(2026, 12, 30)));
            Assert.Null(ReplacedTrades.ReplacedBy(running, order.Index, ImprovingRule.Name, LiveRuleOf(order), changed));

            var newest = CodeRevisions.Of(EvaluatorOf(order))[^1];

            Assert.Equal((changed, CodeRevisions.ExitNow(EvaluatorOf(order))), (newest.From!.Value, newest.Exit));
        });
    }

    // Its account is paid at the open: all $10,000 in one holding sold there at $120.00 pays for 120 shares of the day's buy, and a half
    // of it for 110, as every price strategy's sale does. Sold at the close, where its stock never opened again, it pays for nothing that
    // day; and the audit works the cash the same way.
    // see: A sale at the close pays for no buy of its own day
    [Fact]
    public void AMonthlySaleAtTheNextOpenPaysForTheBuysOfThatDay()
    {
        PaperTrade AtTheOpen(DateOnly fired) => AllIn(ClosesNext, 120m) with { BookHoldings = 1, AtTheNextOpen = true, FiredOn = fired };

        Assert.Equal((120L, (string?)null, 6_000m), BoughtOn(ClosesNext, AtTheOpen(ClosesFirst)));
        Assert.Equal((0L, PaperAccount.UnderTheCash, 12_000m), BoughtOn(ClosesNext, AtTheOpen(ClosesNext)));
        Assert.Equal((110L, (string?)null, 500m), BoughtOn(ClosesNext, AllIn() with { BookHoldings = 1, AtTheNextOpen = true, HalfSoldOn = ClosesNext, HalfSale = 120m }));

        string[] Lines(DateOnly fired) => AuditLines(AuditAccount(
            AccountAudit.RuleAccount,
            [Took(AuditTrade("HELD", new(2026, 11, 1), new(2026, 11, 2), 100m, null) with { BookHoldings = 1, AtTheNextOpen = true, FiredOn = fired, Ended = ClosesNext, Sale = 110m }, 100), Took(AuditTrade("NEXT", ClosesFirst, ClosesNext, 50m, null), 20)],
            settings: AuditSettings(10_000m)));

        var none = FormattableString.Invariant($"{Audited} | NEXT | {ClosesNext:yyyy-MM-dd} | No buy without the cash (from its first day) | cost $1,000 with $0 in cash");

        Assert.DoesNotContain(none, Lines(ClosesFirst));
        Assert.Contains(none, Lines(ClosesNext));
    }

    // Beside the index's other stocks, each bought at the same open and sold at the same next open. IMPA's own record made (80 - 102) /
    // 100 at the close and stood 0.201 behind them; its account paid $101.00 and sold at $78.00, a point worse. Of the three members its
    // night answered, one up a tenth by that close opened 2% under it, one down a tenth never opened, and one up a fifth opened 2.5%
    // over it: they moved by -2.2, nought and 3 points, 0.27 on average, which the lead gives back. The row reads back as it was written.
    [Fact]
    public async Task ATradeSoldAtTheNextOpenIsComparedWithTheOtherStocksSoldThereToo()
    {
        using var store = await TradedOrderStore();
        var order = NewsOrders.Single(one => one.Ticker == "IMPA");

        await FifthOf(store, (102.00m, 100.80m, 101.50m));
        await SixthOf(store, (100.90m, 100.50m, 101.10m));
        TradedAt(store, OrderThirdDay, 40m, 80m);

        static string AtTheOpenOf(string ticker, decimal open) => $"UPDATE bar SET open = '{AtTwo(open)}' WHERE ticker = '{ticker}' AND session_date = '{Day(OrderFourthDay)}';";

        string Member(string ticker, DateOnly on, double carried) => RowOf(
            "improving_result",
            ("rule", LiveRuleOf(order)), ("index_code", "GSPC"), ("session_date", Day(on)), ("ticker", ticker), ("passed_checks", 5), ("applied", 9), ("first_read", 0), ("flagged", 0), ("carried", carried));

        store.Execute(string.Join(
            "\n",
            "UPDATE improving_trade SET gap = 0.02, bench_gap = 0.01, ended_on = '2027-01-07', sale = '80.00', end_reason = 'a close under its stop', result = -0.22, benchmark = -0.02, cost = 0.1, edge = -20.1;",
            Member("MEMA", OrderReadNight, 1.0), Member("MEMA", OrderThirdDay, 1.1), BarOf("MEMA", OrderThirdDay, 50m),
            Member("MEMB", OrderReadNight, 1.0), Member("MEMB", OrderThirdDay, 0.9), BarOf("MEMB", OrderThirdDay, 30m),
            Member("MEMC", OrderReadNight, 2.0), Member("MEMC", OrderThirdDay, 2.4), BarOf("MEMC", OrderThirdDay, 40m)));

        await FillsOf(store, OrderThirdDay);
        await AccountsOf(store, OrderThirdDay);

        var waits = Assert.Single(await new PaperReads(store.DatabaseFile).PaperRowsAsync("GSPC", OrderThirdDay), row => row.Ticker == "IMPA" && row.Account == LiveRuleOf(order));

        Assert.Equal((null, null, null, OrderThirdDay, "closed under its stop"), (waits.Ended, waits.Result, waits.Edge, waits.FiredOn, waits.FiredWhy));

        TradedAt(store, OrderFourthDay, 40m, 78m);
        store.Execute(string.Join("\n", BarOf("MEMA", OrderFourthDay, 60m), AtTheOpenOf("MEMA", 49m), BarOf("MEMC", OrderFourthDay, 50m), AtTheOpenOf("MEMC", 41m)));
        await FillsOf(store, OrderFourthDay);

        var written = Assert.Single((await AccountsOf(store, OrderFourthDay)).Ranged, row => row.Ticker == "IMPA");
        var sold = Assert.Single(await new PaperReads(store.DatabaseFile).PaperRowsAsync("GSPC", OrderFourthDay), row => row.Ticker == "IMPA" && row.Account == LiveRuleOf(order));

        Assert.Equal((OrderFourthDay, 78m, -0.23, OrderThirdDay), (sold.Ended!.Value, written.Sale!.Value, Math.Round(sold.Result!.Value, 9), sold.FiredOn!.Value));
        Assert.Equal(-0.201 - 0.01 - ((-0.022 + 0 + 0.03) / 3), sold.Edge!.Value, 9);
        Assert.Equal(written, (await new PaperReads(store.DatabaseFile).RangeFillsAsync()).Last(row => row.Ticker == "IMPA"));

        // A night later nothing is written again.
        Assert.Empty((await AccountsOf(store, OrderFourthDay, "again")).Ranged);
    }

    // The long tests' account sells the same way: 6 under and 12 over the $100.50 paid, a round trip a tenth of a per cent for each day
    // after the night it was chosen. Closed at $94.40 and opened at $93.00; half at the $111.00 opened at after a close of $112.60, the
    // stop then at the buy, closed at $100.40 and the rest at $99.00: (111 + 99) / 2 over 100.50, less 0.5.
    [Fact]
    public void AFundamentalsPastHoldingIsSoldAtTheNextOpenAsItsLiveOneIs()
    {
        (double, double, double, double) bought = (100.5, 101, 99.5, 100);
        static (double, double, double, double) At(double price) => (price, price, price, price);

        (int? Decided, int? Sold, double? Price, string? Reason, double? Result) Of(BookExit exit, (double, double, double, double)[] after, int? leaves = null)
        {
            var fill = BookHeld(ImprovingRule.Name, exit, after, leaves, atTheNextOpen: true);

            return (fill.Decided - BookOrderNight, fill.Sold?.Session - BookOrderNight, fill.Sold?.Price, fill.Reason, fill.Result is { } result ? Math.Round(result, 9) : null);
        }

        Assert.Equal((2, 3, 93, RuleWording.TakeProfit.UnderItsStop, -0.077626866), Of(SoldWhole, [bought, At(94.4), At(93)]));
        Assert.Equal((2, 3, 111, RuleWording.TakeProfit.TookProfit, 0.101477612), Of(SoldWhole, [bought, At(112.6), At(111)]));
        Assert.Equal((null, null, null, null, null), Of(SoldWhole, [bought, At(94.4)]));

        var halved = BookHeld(ImprovingRule.Name, SoldByHalves, [bought, At(112.6), At(111), At(100.4), At(99)], atTheNextOpen: true);

        Assert.Equal((3, 111), (halved.Half!.Value.Session - BookOrderNight, Math.Round(halved.Half.Value.Price, 9)));
        Assert.Equal((4, 5, 99, RuleWording.TakeProfit.UnderItsStop, 0.039776119), Of(SoldByHalves, [bought, At(112.6), At(111), At(100.4), At(99)]));
        Assert.Null(BookHeld(ImprovingRule.Name, SoldByHalves, [bought, At(112.6)], atTheNextOpen: true).Half);

        // Out of the index after its second day: at the third's open, or at the second's close where it never opened again.
        Assert.Equal((2, 3, 104, RuleWording.IndexFamilies.LeftTheIndex, 0.031825871), Of(SoldWhole, [bought, At(103), At(104)], leaves: 2));
        Assert.Equal((2, 2, 103, RuleWording.IndexFamilies.LeftTheIndex, 0.022875622), Of(SoldWhole, [bought, At(103), (0, 104, 104, 104)], leaves: 2));
    }

    // The history test walks it so itself: a score of 8 in 9 buys it, 6 in 9 two days later drops it, and it sells at the $104.00 the day
    // after opened at; and the past account the sums walk off those orders says it sells at that open, where Quality's does not.
    [Fact]
    public void ItsHistoryTestAndItsPastAccountSellAtTheNextOpen()
    {
        static (double, double, double, double) At(double price) => (price, price, price, price);

        var (tape, _) = BookStock([(100.5, 101, 99.5, 100), At(103), At(104)]);
        var companies = new HeavyweightHistory(new Dictionary<string, (string? Cik, string? Sector)>(), new Dictionary<string, IReadOnlyList<FiledCount>>(), new Dictionary<string, IReadOnlyList<FiledSplit>>(), [], []);
        var read = new LoopRead("MID", null!, [tape.Series![0].Value], [], null!, companies, new Dictionary<string, IReadOnlyList<FiledIncome>>(), tape.Calendar, 0, []);
        var lay = new ImprovingLay(
            read,
            tape,
            [],
            [[new(BookOrderNight, 8, 9, 6, 9, 0.02, false), new(BookOrderNight + 2, 6, 9, 8, 9, 0.01, false)]],
            [new Dictionary<int, ImprovingScore> { [BookOrderNight] = new(8, 9), [BookOrderNight + 2] = new(6, 9) }]);
        var fill = Assert.Single(lay.Book(ImprovingGrid.Starting).Fills!());

        Assert.Equal((BookOrderNight + 2, (BookOrderNight + 3, 104.0), ImprovingRule.ScoreFell), (fill.Decided!.Value, fill.Sold!.Value, fill.Reason));

        var calendar = RulesCalendar();
        var (walked, book) = RulesBook(calendar);

        Assert.All(new[] { (ImprovingRule.Name, true), (QualityRule.Name, false) }, one =>
            Assert.Equal([one.Item2], VerdictWalks.BookHalves(RulesRead("MID", calendar), one.Item1, walked, book, 20, rebuilt: true, _ => { }).Recent.Picks.Where(pick => pick.Bought is not null).Select(pick => pick.AtTheNextOpen).Distinct()));
    }

    // Its paper version taking profit during the day sells at its stop as its account does, at the next open: bought at $50.00 with its
    // stop at $46.00, a close of $45.00 sells it at the $48.00 opened at after it; and with half gone at $56.00 the rest, closed at $49.00
    // under the $50.00 paid, at $53.00. With that open still to come it is held.
    // see: A book's paper variant selling during the day ends at the close its book sells at and never at the next open
    [Fact]
    public void ItsPaperVersionSellingDuringTheDaySellsAtItsStopAtTheNextOpen()
    {
        DateOnly[] days = [.. Enumerable.Range(4, 4).Select(Jan)];

        SweepBar Bar(int at, decimal open, decimal high, decimal low, decimal close) => new(days[at], high, low, close, 1000, open, close);

        var trade = new PaperTrade("M", days[0], 50m, 46m, null, null, null, 1, Planned: 50m, Target: 56m) { AtTheNextOpen = true };
        SweepBar[] under = [Bar(0, 50, 51, 49, 50), Bar(1, 49, 50, 44, 45), Bar(2, 48, 49, 47, 48)];
        var stopped = TakeProfitPaper.OfHolding(trade, half: true, 50m, under)!;

        Assert.Equal((days[1], days[2], 48m, -0.04), (stopped.On, stopped.SoldOn, stopped.Sale, Math.Round(stopped.Result, 9)));
        Assert.Null(TakeProfitPaper.OfHolding(trade, half: true, 50m, under[..2]));

        SweepBar[] halved = [Bar(0, 50, 51, 49, 50), Bar(1, 51, 56, 50, 52), Bar(2, 52, 52, 48, 49), Bar(3, 53, 54, 52, 53)];
        var rest = TakeProfitPaper.OfHolding(trade, half: true, 50m, halved)!;

        Assert.Equal((days[2], days[3], 0.09), (rest.On, rest.SoldOn, Math.Round(rest.Result, 9)));
    }

    // The long test of its stop was made on sales at the close, and says so beside its figures; Quality's says what it still does.
    [Fact]
    public void ItsLongTestSaysItSoldAtTheCloseBefore()
    {
        string Said(string family)
        {
            var account = new StopAccount("MID", family, RankedHalf(true, (StopSetting.AsToday, 0.9, 0), (StopsSaid.NextOpen, 0.8, 0)), null, []);

            return StopsSaid.BothWays(account) + "\n" + StopsSaid.Long(account, StopsSaid.NextOpen)[0];
        }

        Assert.StartsWith("Since 31 Dec 2026 its stop sells at the next open; before, it sold at the close that closed under it, a price known only once the market has shut. 2005 to 2018, ", Said(ImprovingRule.Name), StringComparison.Ordinal);
        Assert.Contains(" as it sold before 31 Dec 2026, over ", Said(ImprovingRule.Name), StringComparison.Ordinal);
        Assert.StartsWith("Its stop today sells at the close that closed under it, a price known only once the market has shut. 2005 to 2018, ", Said(QualityRule.Name), StringComparison.Ordinal);
        Assert.Contains(" as it sells today, over ", Said(QualityRule.Name), StringComparison.Ordinal);
    }
}
