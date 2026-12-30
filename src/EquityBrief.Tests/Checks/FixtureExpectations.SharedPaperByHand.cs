using System.Reflection;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The shared account over strategies' accounts made up by hand, for what a night of real orders rarely holds: which orders it is offered
// and in what order, what it says of a trade that sells in parts or under a risen stop, and what it would buy of each order waiting.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
public partial class FixtureExpectations
{
    // A reader that answers with the opens it was given, and nothing else is asked of it.
    class OpensOnly : DispatchProxy
    {
        internal IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal> Opens = new Dictionary<(string, DateOnly), decimal>();

        internal static IPaperReads Of(params (string Ticker, DateOnly Session, decimal Open)[] opens)
        {
            var reads = Create<IPaperReads, OpensOnly>();

            ((OpensOnly)(object)reads).Opens = opens.ToDictionary(one => (one.Ticker, one.Session), one => one.Open);

            return reads;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? given) =>
            method?.Name == nameof(IPaperReads.OpensAsync) ? Task.FromResult(Opens) : throw new NotSupportedException(method?.Name);
    }

    static readonly DateOnly[] SharedDays = [new(2026, 12, 31), new(2027, 1, 4), new(2027, 1, 5), new(2027, 1, 6), new(2027, 1, 7), new(2027, 1, 8)];

    static readonly DateOnly SharedLast = SharedDays[^1];

    // A trade listed on the night the account opens and bought at the next open, at $50.00 over a stop of $47.00 but where said.
    static PaperTrade SharedOrderOf(string ticker, int place = 1, int day = 5, int listed = 4, decimal buy = 50m, decimal? stop = 47m) =>
        new(ticker, new(2027, 1, day), buy, stop, null, null, 0m, place, Listed: new(2027, 1, listed));

    static PaperAccountView SharedViewOf(string family, string standing, params (PaperTrade Trade, string? Skipped)[] trades) =>
        new(standing + "-" + family, family, standing, standing, "words", "not tested", null, "risks", [],
            new PaperWalk([], [.. trades.Select(one => new PaperTaken(one.Trade, one.Skipped is null ? 100 : 0, one.Skipped))], trades.Length, 0, 0, null, null, null, null, null, []), trades.Length, 0, null, SharedPaper.Opens);

    // Those accounts over the last session of December and the first five of January, each stock closing at what it was bought at and the
    // fund at $50.00, then $100.00 as the account opens and $110.00 on the last day.
    static PaperWorked SharedWorkedOf(params PaperAccountView[] views) => new(
        new PaperSources([], [], [], [], null),
        [],
        views,
        views.SelectMany(view => view.Walk!.Trades).Select(taken => taken.Trade).DistinctBy(trade => trade.Ticker).SelectMany(trade => SharedDays.Select(day => (Key: (trade.Ticker, day), trade.Buy))).ToDictionary(one => one.Key, one => one.Buy),
        SharedDays.Select((day, at) => (day, at)).ToDictionary(one => one.day, one => one.at == 0 ? 50m : one.at == SharedDays.Length - 1 ? 110m : 100m),
        SharedDays,
        new Dictionary<string, PaperStockRow>(StringComparer.Ordinal));

    static string[] OfferedBy(SharedWalk walk) => [.. walk.Orders.Select(one => $"{one.Order.Trade.Ticker} {one.Skipped ?? "bought"}")];

    // Bounce's account bought AAA, had no size for BBB and no cash for CCC, held DDD already, and listed EEE before the shared account
    // opened; its variant bought VAR. The shared account is offered the first three alone, and AAA once though the settings the rule ran
    // before kept it too.
    [Fact]
    public async Task TheSharedAccountIsOfferedWhatEachStrategysRunningAccountOrderedAndEachOrderOnce()
    {
        var bounce = SharedViewOf(
            SetupFamilies.Pullback,
            PaperAccountView.Live,
            (SharedOrderOf("AAA"), null),
            (SharedOrderOf("BBB", 2), PaperAccount.NotSized),
            (SharedOrderOf("CCC", 3), PaperAccount.UnderTheCash),
            (SharedOrderOf("DDD", 4), PaperAccount.HeldAlready),
            (SharedOrderOf("EEE", 5) with { Listed = SharedDays[0] }, null));
        var worked = SharedWorkedOf(bounce, SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Variant, (SharedOrderOf("VAR"), null))) with
        {
            Sources = [new PaperAccountSource(bounce.Key, bounce.Family, bounce.Standing, "Bounce", "words", null, false, [], SharedPaper.Opens, Earlier: [(SharedOrderOf("AAA"), null, "before")])],
        };
        var walk = await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast);

        Assert.Equal(["AAA bought", "BBB bought", "CCC bought"], OfferedBy(walk));

        // Its days are the five from the night it opened, and so are the fund's, which made 10% over them.
        Assert.Equal(SharedDays[1..], walk.Days.Select(day => day.Session));
        Assert.Equal(0.10, Math.Round(SharedPaper.Of("MID", walk, worked, AccountSettings.Example, SharedLast).Statement.Fund!.Value, 9));
    }

    // Two of a strategy's orders a day are offered its best pick first, and where two nights ranked theirs alike the earlier night's.
    [Fact]
    public async Task AStrategysBestPickIsOfferedFirstAndTheEarlierNightsWhereTwoRankAlike()
    {
        var walk = await SharedPaper.WalkAsync(
            OpensOnly.Of(),
            SharedWorkedOf(SharedViewOf(
                SetupFamilies.Pullback,
                PaperAccountView.Live,
                (SharedOrderOf("ZZZ", 3, day: 6), null),
                (SharedOrderOf("NEW", 1, day: 6, listed: 5), null),
                (SharedOrderOf("OLD", 1, day: 6), null))),
            AccountSettings.Example,
            SharedLast);

        Assert.Equal(["OLD bought", "NEW bought", "ZZZ bought"], OfferedBy(walk));
    }

    // Quality holds ten stocks, 33 shares of each at $300.00, which leaves $1,000, and sells the first at the close of the 6th. Its $9,900
    // buys nothing that day and buys on the 7th.
    [Fact]
    public async Task AMonthlyStrategysSaleAtTheCloseBuysNothingThatDayInTheSharedAccount()
    {
        var held = Enumerable.Range(0, 10).Select(at => SharedOrderOf("QQ" + at, at + 1, buy: 300m, stop: null) with { BookHoldings = 10, ExitStop = 280m }).ToArray();

        held[0] = held[0] with { Ended = SharedDays[3], Sale = 300m, Outcome = RuleWording.QualityFamily.NoLongerQualifies };

        var worked = SharedWorkedOf(
            SharedViewOf(QualityRule.Name, PaperAccountView.Live, [.. held.Select(trade => (trade, (string?)null))]),
            SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA", day: 6), null), (SharedOrderOf("BBB", day: 7), null)));

        Assert.Equal(["AAA " + PaperAccount.UnderTheCash, "BBB bought"], OfferedBy(await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast))[10..]);
    }

    // Two orders at $50.00 buy at $49.00 on a day their stocks have since been halved by a split: the store holds an open of $24.50 beside a
    // close of $25.00 that traded at $50.00, so it opened at $49.00 and bought at the open. The other opened at $51.00 and bought later.
    [Fact]
    public async Task AnOpenIsReadAsItTradedToSayWhetherAnOrderBoughtAtIt()
    {
        var (atOpen, later) = (SharedOrderOf("AAA", 2, buy: 49m) with { OrderPrice = 50m }, SharedOrderOf("BBB", 1, buy: 50m) with { OrderPrice = 50m });
        var worked = SharedWorkedOf(SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (atOpen, null), (later, null))) with
        {
            Closes = new[] { "AAA", "BBB" }.SelectMany(ticker => SharedDays.Select(day => (ticker, day))).ToDictionary(key => key, _ => 25m),
            TradedCloses = new[] { "AAA", "BBB" }.ToDictionary(ticker => (ticker, SharedDays[2]), _ => 50m),
        };
        var walk = await SharedPaper.WalkAsync(OpensOnly.Of(("AAA", SharedDays[2], 24.50m), ("BBB", SharedDays[2], 25.50m)), worked, AccountSettings.Example, SharedLast);

        Assert.Equal([("AAA", true), ("BBB", false)], walk.Orders.Select(one => (one.Order.Trade.Ticker, one.Order.AtTheOpen)));
    }

    // 200 shares or so bought at $50.00 pay $1.00 a share on the 6th and are held two days more: the dividend is in the cash once.
    [Fact]
    public async Task ADividendIsPaidIntoTheSharedAccountOnce()
    {
        var worked = SharedWorkedOf(SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA") with { Dividends = [new TradeDividend(SharedDays[3], 1m)] }, null)));
        var walk = await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast);
        var shared = SharedPaper.Of("MID", walk, worked, AccountSettings.Example, SharedLast);
        var held = Assert.Single(shared.Trades).Stated;

        Assert.Equal((decimal)held.Shares, held.Dividends);
        Assert.Equal(100_000m - held.Cost + held.Shares, shared.Statement.Cash);
        Assert.True(shared.Statement.AddsUp);
    }

    // Three trades of Bounce under plans, bought at $50.00 over a stop of $47.00: HLF's plan sells half at its take-profit, ALL's sells the
    // whole there, and SLD's half has sold already. HLF alone says its take-profit is of a half.
    [Fact]
    public async Task ATradeThatWillSellAPartFirstSaysSoUntilThePartIsSold()
    {
        static PlannedTradeRow Planned(string ticker, bool half) =>
            new("the live Bounce in an uptrend on the S&P 400", "MID", SetupFamilies.Pullback, ticker, SharedPaper.Opens, 1, 50m, 47m, null, null, 63,
                new PlanOrder("constructed", PlanPoints.Average, 50, 10, PlanPoints.TypicalStop(4), 47, null, 1.0, null, [], null, null, 63) { TakeProfit = 2, Half = half },
                SharedDays[2], 50m, false, null, null, null);

        var worked = SharedWorkedOf(SharedViewOf(
            SetupFamilies.Pullback,
            PaperAccountView.Live,
            (SharedOrderOf("HLF"), null), (SharedOrderOf("ALL", 2), null), (SharedOrderOf("SLD", 3) with { HalfSoldOn = SharedDays[3], HalfSale = 56m }, null)));

        worked = worked with { Read = worked.Read with { Planned = [Planned("HLF", true), Planned("ALL", false), Planned("SLD", true)] } };

        var shared = SharedPaper.Of("MID", await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast), worked, AccountSettings.Example, SharedLast);

        Assert.Equal([("HLF", true), ("ALL", false), ("SLD", false)], shared.Trades.Select(trade => (trade.Stated.Trade.Ticker, trade.TakesPartFirst)));
    }

    // A trade of Breakout whose stop trails by $3.00 sold at the 8th's open, the night of the 6th having raised its stop to $52.10: its page
    // says the price the stop had risen to.
    [Fact]
    public async Task ATradeSoldUnderARisenStopSaysWhatItHadRisenTo()
    {
        var trade = SharedOrderOf("AAA") with { Trail = 3m, Ended = SharedLast, Sale = 51.90m, FiredOn = SharedDays[4], EndedBy = PlanPoints.Trailed };
        var worked = SharedWorkedOf(SharedViewOf(BreakoutRule.Name, PaperAccountView.Live, (trade, null)));
        var walk = await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast);
        TrailStopRow[] raised = [new(BreakoutRule.Name, "AAA", SharedPaper.Opens, SharedDays[3], 47m, 52.10m)];

        string? Why(IReadOnlyList<TrailStopRow>? rows) => Assert.Single(SharedPaper.Of("MID", walk, worked, AccountSettings.Example, SharedLast, rows).Trades).Why;

        Assert.Contains("$52.10", Why(raised), StringComparison.Ordinal);
        Assert.DoesNotContain("$52.10", Why(null) ?? string.Empty, StringComparison.Ordinal);
    }

    // The account holds AAA and lost $2,000 on 200 shares of LLL. Four orders wait: Quality's for QQQ, which names no price and is sized at its last close for one of 22 equal
    // places; Bounce's for AAA, which it holds, and for BBB; and one of Bounce's from before the account opened, which is not its own.
    [Fact]
    public async Task WhatWaitsIsWhatWasOrderedSinceItOpenedEachSizedAsItWouldBuyToday()
    {
        var worked = SharedWorkedOf(
            SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA"), null), (SharedOrderOf("LLL", 2) with { Ended = SharedDays[3], Sale = 40m }, null)),
            SharedViewOf(QualityRule.Name, PaperAccountView.Live, (SharedOrderOf("QQQ", day: 8, buy: 100m, stop: null) with { Listed = SharedPaper.Opens.AddDays(-20), BookHoldings = 22 }, null)));
        var shared = SharedPaper.Of("MID", await SharedPaper.WalkAsync(OpensOnly.Of(), worked, AccountSettings.Example, SharedLast), worked, AccountSettings.Example, SharedLast);

        static OrderStatus State(string family, string ticker, DateOnly listed, decimal? price, string kind = OrderStatus.Waiting) =>
            new("MID", SetupNames.WhoOf(family, "S&P 400"), ticker, listed, kind) { Family = family, Price = price, Stop = price is null ? null : 47m };

        var waiting = shared.WithWaiting(
            new OrderStatusBook(SharedLast, true,
            [
                State(QualityRule.Name, "QQQ", SharedDays[4], null), State(SetupFamilies.Pullback, "AAA", SharedDays[4], 50m), State(SetupFamilies.Pullback, "BBB", SharedDays[4], 50m),
                State(SetupFamilies.Pullback, "OLD", SharedDays[0], 50m), State(SetupFamilies.Pullback, "SLD", SharedDays[4], 50m, OrderStatus.Sold),
            ]),
            worked,
            AccountSettings.Example,
            _ => null);

        // It is worth $98,000: a tenth of it buys 196 of BBB, and a 22nd buys 44 of QQQ.
        Assert.Equal([("AAA", 0L, true), ("BBB", 196L, false), ("QQQ", 44L, false)], waiting.Waiting.Select(order => (order.Ticker, order.Shares, order.HeldAlready)));

        // Quality's is next whatever the turn, since the other it could buy is Bounce's: an order for a stock it holds takes no turn.
        Assert.Equal(SetupFamilies.Pullback, (waiting with { Turn = 0 }).NextInTurn);
        Assert.Equal(QualityRule.Name, (waiting with { Turn = 0, Waiting = [.. waiting.Waiting.Where(order => order.Ticker != "BBB")] }).NextInTurn);
        Assert.Equal(QualityRule.Name, (waiting with { Turn = 1 }).NextInTurn);
        Assert.Equal(SetupFamilies.Pullback, (waiting with { Turn = 5 }).NextInTurn);
    }

    // The test over past prices ran the settings that began by 31 December 2026: once a strategy on the index runs newer ones its result is
    // no longer said, and a change on another index leaves it.
    [Fact]
    public void ThePastResultOfTheSharedAccountGoesOnceAStrategysSettingsChange()
    {
        static string? Said(string index, params RunningSetting[] running)
        {
            using var now = RunningSettings.Use(running);

            return SharedPaper.PastOn(index)?.Index;
        }

        var changed = SharedPaper.PastSettings.AddDays(1);

        Assert.Equal("MID", Said("MID", new RunningSetting("MID", BreakoutRule.Name, SharedPaper.PastSettings)));
        Assert.Null(Said("MID", new RunningSetting("MID", BreakoutRule.Name, changed)));
        Assert.Equal("MID", Said("MID", new RunningSetting("SML", BreakoutRule.Name, changed)));
        Assert.Equal("MID", Said("MID", new RunningSetting("MID", DipRule.Name, changed)));
    }
}
