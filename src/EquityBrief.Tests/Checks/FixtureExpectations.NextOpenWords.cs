using System.Globalization;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Data;
using EquityBrief.Tests.Reading;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what each page says of a trade Fundamentals sells at the next open, beside Quality's of the same trade at that
// close; what an earlier night saw of it; and which of its rule's own trades its account sells again at that open.
// see: Fundamentals sells at the next open after the close that decides it
// see: One function states how an account sells and every page states an exit by it
public partial class FixtureExpectations
{
    static readonly string FundamentalsOnMid = SetupNames.WhoOf(ImprovingRule.Name, "S&P 400");

    // Listed on 5 January and bought on the 6th at $101.00 over a stop of $95.00, its take-profit $110.00.
    static PaperTrade SoldAtTheOpen { get; } = new("FND", Jan(6), 101m, null, null, null, null, 1, BookHoldings: 20, Planned: 100m, Listed: Jan(5))
    {
        AtTheNextOpen = true, ExitStop = 95m, Target = 110m,
    };

    // Half gone at the $112.00 opened at on the 12th, the stop on the rest then the $101.00 paid.
    static PaperTrade HalfAtTheOpen { get; } = SoldAtTheOpen with
    {
        Target = null, FirstStop = 95m, ExitStop = 101m, HalfFiredOn = Jan(11), HalfSoldOn = Jan(12), HalfSale = 112m, HalfAim = 110m,
    };

    static IndexOrders OrdersOf(PaperTrade trade, decimal close = 110.5m) => new(
        "MID", "S&P 400", [], [new(FundamentalsOnMid, true, [trade], [], ImprovingRule.Name) { Walked = [new PaperTaken(trade, 101, null)] }], [], new Dictionary<string, decimal>(StringComparer.Ordinal) { ["FND"] = close });

    static string LineOf(PaperTrade trade, DateOnly night, string list, IReadOnlyList<ReachedRow>? reached = null) =>
        Assert.Single(OrderChanges.Of(night, night.AddDays(-1), [OrdersOf(trade)], [], reached ?? []).Of(list)).Words;

    [Fact]
    public void AnOrderLineAndAStateSayFundamentalsSellsAtTheNextOpen()
    {
        ReachedRow[] reached = [new("MID", ReachChecks.TakeProfit, FundamentalsOnMid, "FND", Jan(5), 110m, 111m, new TimeOnly(10, 0))];

        // The close of the 11th sells half at an open still to come, and from the 12th that half has gone.
        Assert.EndsWith("at or over it: half of it sells at tomorrow's open", LineOf(SoldAtTheOpen with { HalfFiredOn = Jan(11) }, Jan(11), OrderChanges.RoseOver, reached), StringComparison.Ordinal);
        Assert.EndsWith("at or over it: half sold on Tue 12 Jan, the rest still held", LineOf(HalfAtTheOpen, Jan(12), OrderChanges.RoseOver, reached), StringComparison.Ordinal);

        Assert.Equal("sells at the next open after a close below $95.00 or at or above $110.00", OrderChanges.Exits(SoldAtTheOpen));
        Assert.Equal("half sold on Tue 12 Jan; the rest sells at the next open after a close below $101.00", OrderChanges.Exits(HalfAtTheOpen));

        // Closed under its stop of $95.00 on the 11th and opened at $96.00, over it: its stop sold it all the same.
        var stopped = SoldAtTheOpen with { FiredOn = Jan(11), Ended = Jan(12), Sale = 96m, Outcome = RuleWording.TakeProfit.UnderItsStop };

        Assert.StartsWith($"FND, {FundamentalsOnMid}: sold at $96.00 at the next open after closing under its stop of $95.00", LineOf(stopped, Jan(12), OrderChanges.Sold), StringComparison.Ordinal);
        Assert.Equal("its stop", OrderChanges.SoldWhy(stopped, true));
        Assert.Equal("its take-profit", OrderChanges.SoldWhy(stopped with { Sale = 109m, Outcome = RuleWording.TakeProfit.TookProfit }, true));

        // The rest, sold at $100.20: the half is named at the price it got, and the state keeps the take-profit it was bought with.
        var rest = HalfAtTheOpen with { FiredOn = Jan(12), Ended = Jan(13), Sale = 106.1m, RestSale = 100.2m, Outcome = RuleWording.TakeProfit.UnderItsStop };

        Assert.Equal("its take-profit for half, at $112.00 on Tue 12 Jan, and the rest at the next open after closing under its stop of $101.00, at $100.20", OrderChanges.SoldWhy(rest, true));

        var state = Assert.Single(OrderStatuses.Of(OrdersOf(rest), Jan(13), true));

        Assert.Equal((OrderStatus.Sold, 95m, 110m, false), (state.Kind, state.Stop!.Value, state.TakeProfit!.Value, state.AtThatClose));
    }

    [Fact]
    public void ReachedTodayAReplayATradedPriceAndTheAuditReadItsSaleAtTheNextOpen()
    {
        OrderStatus Of(string family) => new("MID", SetupNames.WhoOf(family, "S&P 400"), "FND", Jan(5), OrderStatus.Bought) { Family = family, BoughtOn = Jan(6), Paid = 101m };
        string Under(string family) => ReachRecords.Of(ReachChecks.Stop, ReachChecks.Below, false, 95m, 94m, new TimeOnly(10, 0), Of(family), 94.5m).Words;

        Assert.Equal("Still open: closed under its stop, sells at the next open", Under(ImprovingRule.Name));
        Assert.Equal("Still open: closed under its stop, sells at that close", Under(QualityRule.Name));

        // The replayed trade sixteen weeks on: closed at $49.20 under $49.50 and sold at the open of $48.40, not at its day's close.
        static DateOnly Later(DateOnly day) => day.AddDays(112);
        var replay = TradeReplays.Of(
            ReadSurface.ReplayedSale with { Family = ImprovingRule.Name, Listed = Jan(5), BoughtOn = Jan(6), On = Jan(13), Stop = 49.5m, Reason = "its stop" },
            [.. ReadSurface.ReplayedSessions.Select(session => session with { Day = Later(session.Day) })],
            [])!;

        Assert.Equal(Jan(12), replay.Decided);
        Assert.Equal("It closed at $49.20 on 12 Jan, under its stop of $49.50, and sold at the next open, $48.40. It lost $110.00 more than it would have at its stop.", replay.Why);

        // The accounts' check of a line saying its stop was reached and it did not sell that day.
        string Audited(string who) => Assert.Single(AccountAudit.Explained(
            [new DiffersLine("GSPC", who, "XYZ", "its stop at $98.50")],
            [new CheckRead(who, "XYZ", ReachChecks.Stop, 98.5, NextOpenSales.From, 97.5, 98.6, 98.4)],
            CrossingBars(),
            SixSessions().Sessions[2])).Reason;

        Assert.Equal("it closed at $98.40, under its stop at $98.50, and sells at the next open", Audited(FundamentalsOnMid));
        Assert.Equal("it closed at $98.40, under its stop at $98.50, and sells at that close", Audited(SetupNames.WhoOf(QualityRule.Name, "S&P 400")));
    }

    [Fact]
    public void ACardSaysFundamentalsSellsAtTheNextOpenAndNamesNoHalfAtAPriceItMayNotGet()
    {
        const string Stop = "Sell at the next trading day's open after a day that closes below 95.00.";
        const string Half = "Take profit on half at the next trading day's open after a day that closes at or above 110.00.";
        const string Limit = "Otherwise sell at the next trading day's open once it has been held 63 trading days.";

        Assert.Equal(
            [
                Stop,
                Half,
                "Sell at the next trading day's open after the night a new filing drops its score below what it is kept at.",
                "Sell at the next trading day's open if it leaves the index, or at its last close if it no longer trades.",
                Limit,
            ],
            Management.For(95m, 110m, null, 63, false, half: true, family: ImprovingRule.Name, listed: Jan(5)));
        Assert.Equal([Stop, Half, Limit], Management.Held(95m, 110m, null, 63, book: true, partSold: false, heavyweights: false, half: true, atThatClose: false));
        Assert.Equal(
            ["Sell at the close of a day that closes below 95.00.", "Take profit on half at the close of a day that closes at or above 110.00, counted at that price and not at a higher close.", "Otherwise sell at the close 63 trading days after the buy."],
            Management.Held(95m, 110m, null, 63, book: true, partSold: false, heavyweights: false, half: true));
    }

    // Stored once, on the 12th: half decided on the 8th and sold on the 11th, whose close decided the rest, sold on the 12th. A night
    // before each sees none of what came after it, and one that stored it waiting on the 11th is read on the 8th as undecided.
    [Fact]
    public void ANightSeesOnlyWhatWasDecidedByIt()
    {
        var sold = new HeldFill("MID", "the rule", ImprovingRule.Name, "FND", Jan(5), Jan(12), HeldFill.Sold, HeldFill.NeverHeld, HeldFill.NeverHeld)
        {
            FilledOn = Jan(6), Fill = 101m, Stop = 95m, TakeProfit = 110m, TakesHalf = true, HalfFiredOn = Jan(8), HalfSoldOn = Jan(11), HalfSale = 112m,
            FiredOn = Jan(11), EndedOn = Jan(12), Sale = 100.2m, Result = 0.05, Reason = RuleWording.TakeProfit.UnderItsStop,
        };
        var waiting = sold with { Night = Jan(11), State = HeldFill.Bought, EndedOn = null, Sale = null, Result = null };

        string On(HeldFill row, int day)
        {
            var read = Assert.Single(HeldFill.On([row], Jan(day))).Value;

            static string At(DateOnly? on) => on is { } known ? known.Day.ToString(CultureInfo.InvariantCulture) : "-";

            return string.Create(CultureInfo.InvariantCulture, $"{read.State}; half {At(read.HalfFiredOn)}, {At(read.HalfSoldOn)}, {read.HalfSale}; {At(read.FiredOn)}, {At(read.EndedOn)}, {read.Reason}");
        }

        Assert.Equal(
            ["bought; half -, -, ; -, -, ", "bought; half 8, -, ; -, -, ", "bought; half 8, 11, 112; 11, -, a close under its stop", "sold; half 8, 11, 112; 11, 12, a close under its stop"],
            new[] { 7, 8, 11, 12 }.Select(day => On(sold, day)));
        Assert.Equal("bought; half 8, -, ; -, -, ", On(waiting, 8));
    }

    // What its own rule ended a trade for on a close, a score that fell or a stock out of its index, its other versions sell at the open
    // it sold at: bought at $50.00, ended by the close of the 5th and sold at the $48.00 of the 6th.
    [Fact]
    public void ItsOtherVersionsEndOnTheCloseThatEndedItsTradeAndSellAtTheOpenItSoldAt()
    {
        DateOnly[] days = [.. Enumerable.Range(4, 4).Select(Jan)];
        var trade = new PaperTrade("M", days[0], 50m, 46m, days[2], 48m, null, 1, Planned: 50m, Target: 56m) { AtTheNextOpen = true, FiredOn = days[1] };
        var ended = TakeProfitPaper.OfHolding(trade, half: true, 50m, [.. new[] { 50m, 49m, 48m, 47m }.Select((price, at) => new Core.Sweep.SweepBar(days[at], price, price, price, 1000, price, price))])!;

        Assert.Equal((days[1], days[2], 48m, -0.04), (ended.On, ended.SoldOn, ended.Sale, Math.Round(ended.Result, 9)));

        // The same at each stop of its long test: a close of 94 under 95 sells at the 92 after it, and an end of its own a day later.
        (double, double, double, double)[] under = [DayQuiet, (99, 100, 93, 94), (92, 93, 91, 92)];
        var book = new BookEnds(100, true);

        Assert.Equal(new StopOutcome(92, 1, 2, PlanPoints.Stopped, false, false, false), StopWalk(StopSetting.AsToday, under, book: book));
        Assert.Equal(
            new StopOutcome(98, 1, 2, DuringTheDay.OwnEnd, false, false, false),
            StopsDuringTheDay.Walk([100, 99, 98], [100, 99, 98], [100, 99, 98], [100, 99, 98], 0, 100, true, 95, new PlanSale(null, null, []), 10, StopSetting.AsToday, null, default, (1, 98), book));
    }

    // Three orders bought at $100.50 on the 5th, inside their range. IMPA's own record sold it at the close of the 7th, $80.00, and its
    // account at the $78.00 of the 8th. IMPB's was closed because its version was replaced, at an open already, and is left as it is.
    // IMPC's sold half at the close of the 7th, $110.00, and its account at the $108.00 of the 8th, over the $106.50 it aimed at.
    [Fact]
    public async Task ItsAccountSellsAgainAtTheOpenWhatItsRulesRecordSoldAtTheClose()
    {
        using var store = await TradedOrderStore();

        await FifthOf(store, (100.50m, 100.10m, 100.40m));
        await SixthOf(store, (100.40m, 100.20m, 100.30m));

        const string Ended = "gap = 0.005, bench_gap = 0.0, ended_on = '2027-01-07', sale = '80.00', result = -0.205, benchmark = 0.0, cost = 0.1, edge = -0.205";

        TradedEach(store, OrderThirdDay, ticker => ticker == "IMPC" ? 110m : 80m);
        store.Execute(string.Join(
            "\n",
            $"UPDATE improving_trade SET {Ended}, end_reason = 'a close under its stop' WHERE ticker = 'IMPA';",
            $"UPDATE improving_trade SET {Ended}, end_reason = '{ReplacedTrades.Closed}' WHERE ticker = 'IMPB';",
            "UPDATE improving_trade SET gap = 0.005, half_sold_on = '2027-01-07' WHERE ticker = 'IMPC';"));
        await FillsOf(store, OrderThirdDay);
        await AccountsOf(store, OrderThirdDay);
        TradedEach(store, OrderFourthDay, ticker => ticker == "IMPC" ? 108m : 78m);
        await FillsOf(store, OrderFourthDay);
        await AccountsOf(store, OrderFourthDay);

        var rows = (await new PaperReads(store.DatabaseFile).RangeFillsAsync()).Where(row => row.Family == ImprovingRule.Name).GroupBy(row => row.Ticker).Select(row => row.Last()).OrderBy(row => row.Ticker, StringComparer.Ordinal);

        Assert.Equal(
            [("IMPA", HeldFill.Sold, OrderThirdDay, 78m, (decimal?)null), ("IMPC", HeldFill.Bought, null, null, 108m)],
            rows.Select(row => (row.Ticker, row.State, row.FiredOn, row.Sale, row.HalfSale)));

        var half = (await AccountsOn(store, OrderFourthDay)).Trades["IMPC"];

        Assert.Equal((OrderFourthDay, 108m, 106.50m), (half.HalfSoldOn!.Value, half.HalfSale!.Value, half.HalfAim!.Value));
    }

    // Its rule's own lead is moved to the open only where that record bought with it and ended on the same close. IMPA's record ended it a
    // day before the account's stop did, and IMPB's bought at $102.00 on the 5th where its account waited for the $100.90 of the 6th.
    [Fact]
    public async Task ATradeItsRulesRecordBoughtOrEndedOnAnotherDayIsComparedWithNothing()
    {
        using var store = await TradedOrderStore();

        AllBoughtOnTheFifth(store);
        SixTraded(store, OrderReadDay, order => order.Ticker == "IMPB" ? (102.00m, 101.50m, 101.80m) : (102.00m, 100.80m, 101.50m));
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        await SixthOf(store, (100.90m, 100.50m, 101.10m));
        TradedAt(store, OrderThirdDay, 40m, 80m);
        store.Execute(string.Join(
            "\n",
            "UPDATE improving_trade SET gap = 0.02, bench_gap = 0.01, sale = '80.00', end_reason = 'a close under its stop', result = -0.22, benchmark = -0.02, cost = 0.1, edge = -0.2;",
            "UPDATE improving_trade SET ended_on = CASE ticker WHEN 'IMPA' THEN '2027-01-06' ELSE '2027-01-07' END;"));
        await FillsOf(store, OrderThirdDay);
        await AccountsOf(store, OrderThirdDay);
        TradedAt(store, OrderFourthDay, 40m, 78m);
        await FillsOf(store, OrderFourthDay);

        var rows = (await AccountsOf(store, OrderFourthDay)).Ranged.Where(row => row.Ticker is "IMPA" or "IMPB").OrderBy(row => row.Ticker, StringComparer.Ordinal);

        Assert.Equal(
            [("IMPA", OrderReadDay, OrderThirdDay, OrderFourthDay, (double?)null), ("IMPB", OrderSecondDay, OrderThirdDay, OrderFourthDay, null)],
            rows.Select(row => (row.Ticker, row.FilledOn!.Value, row.FiredOn!.Value, row.EndedOn!.Value, row.Edge)));
    }
}
