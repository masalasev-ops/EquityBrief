using System.Reflection;

using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The shared account over strategies' accounts made up by hand, for what a night of real orders rarely holds: which orders it is offered
// and in what order, what it says of a trade that sells in parts or under a risen stop, and what it would buy of each order waiting.
// see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
// see: A shared account's short cash goes to the stock that rose most over six months first
public partial class FixtureExpectations
{
    // A reader that answers with the opens and the closes it was given, each close for a stock and from a day it is asked for, and the
    // stored rows and plans, and nothing else is asked of it.
    class SharedReads : DispatchProxy
    {
        internal IReadOnlyList<PaperRow> Rows = [];

        internal IReadOnlyList<PlannedTradeRow> Plans = [];

        internal static IPaperReads Keeping(IReadOnlyList<PaperRow> rows, IReadOnlyList<PlannedTradeRow> plans)
        {
            var reads = Of();

            (((SharedReads)(object)reads).Rows, ((SharedReads)(object)reads).Plans) = (rows, plans);

            return reads;
        }

        internal IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal> Opens = new Dictionary<(string, DateOnly), decimal>();

        internal IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal> Closes = new Dictionary<(string, DateOnly), decimal>();

        internal static IPaperReads Closing(IEnumerable<(string Ticker, DateOnly Session, decimal Close)> closes)
        {
            var reads = Of();

            ((SharedReads)(object)reads).Closes = closes.ToDictionary(one => (one.Ticker, one.Session), one => one.Close);

            return reads;
        }

        internal static IPaperReads Of(params (string Ticker, DateOnly Session, decimal Open)[] opens)
        {
            var reads = Create<IPaperReads, SharedReads>();

            ((SharedReads)(object)reads).Opens = opens.ToDictionary(one => (one.Ticker, one.Session), one => one.Open);

            return reads;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? given) =>
            method?.Name switch
            {
                nameof(IPaperReads.OpensAsync) => Task.FromResult(Opens),
                nameof(IPaperReads.PaperRowsAsync) => Task.FromResult(Rows),
                nameof(IPaperReads.PlannedTradesAsync) => Task.FromResult(Plans),
                nameof(IPaperReads.ClosesAsync) => Task.FromResult<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>>(
                    Closes.Where(one => ((IReadOnlyList<string>)given![0]!).Contains(one.Key.Ticker) && one.Key.Session >= (DateOnly)given[1]!).ToDictionary(one => one.Key, one => one.Value)),
                _ => throw new NotSupportedException(method?.Name),
            };
    }

    // A stock at $100.00 for six months to the night the account opens, whose close that night is the one given.
    static IEnumerable<(string Ticker, DateOnly Session, decimal Close)> SixMonthsTo(string ticker, decimal close) =>
        [.. Enumerable.Range(1, SharedAccount.RiseSessions).Select(back => (ticker, SharedPaper.Opens.AddDays(-back), 100m)), (ticker, SharedPaper.Opens, close)];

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
        var walk = await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast);

        Assert.Equal(["AAA bought", "BBB bought", "CCC bought"], OfferedBy(walk));

        // Its days are the five from the night it opened, and so are the fund's, which made 10% over them.
        Assert.Equal(SharedDays[1..], walk.Days.Select(day => day.Session));
        Assert.Equal(0.10, Math.Round(SharedPaper.Of("MID", walk, worked, AccountSettings.Example, SharedLast).Statement.Fund!.Value, 9));
    }

    // Six orders of three strategies on one morning are offered the stock that rose most over the six months to the night before first,
    // whichever strategy's it is and however its night ranked it. Two rose alike, and the one of the strategy listed earlier comes before
    // the other. JMP jumped on the day it was bought, which is after the close its rise is read to, and NEW has a session too few.
    [Fact]
    public async Task TheSharedAccountOffersItsCashToTheStockThatRoseMostOverSixMonthsFirst()
    {
        var walk = await SharedPaper.WalkAsync(
            SharedReads.Closing(
            [
                .. SixMonthsTo("BNC", 110m), .. SixMonthsTo("JMP", 105m), ("JMP", SharedDays[2], 900m), .. SixMonthsTo("NEW", 300m).Skip(1),
                .. SixMonthsTo("BRK", 130m), .. SixMonthsTo("SAM", 110m), .. SixMonthsTo("FEL", 80m),
            ]),
            SharedWorkedOf(
                SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("BNC", 3), null), (SharedOrderOf("JMP"), null), (SharedOrderOf("NEW", 2), null)),
                SharedViewOf(BreakoutRule.Name, PaperAccountView.Live, (SharedOrderOf("SAM"), null), (SharedOrderOf("BRK", 2), null)),
                SharedViewOf(DriftRule.Name, PaperAccountView.Live, (SharedOrderOf("FEL"), null))),
            AccountSettings.Example,
            SharedLast);

        Assert.Equal(["BRK bought", "BNC bought", "SAM bought", "JMP bought", "FEL bought", "NEW bought"], OfferedBy(walk));
        Assert.Equal([0.3, 0.1, 0.1, 0.05, -0.2, null], walk.Orders.Select(one => one.Order.Rise is { } rise ? Math.Round(rise, 9) : (double?)null));
    }

    // Two of a strategy's orders a day whose rises are not known are offered its best pick first, and where two nights ranked theirs alike
    // the earlier night's.
    [Fact]
    public async Task OfOrdersThatRoseAlikeAStrategysBestPickIsOfferedFirstAndThenTheEarlierNights()
    {
        var walk = await SharedPaper.WalkAsync(
            SharedReads.Of(),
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

        Assert.Equal(["AAA " + PaperAccount.UnderTheCash, "BBB bought"], OfferedBy(await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast))[10..]);
    }

    // Two orders at $50.00 buy at $49.00 on a day their stocks have since been halved by a split: the store holds an open of $24.50 beside a
    // close of $25.00 that traded at $50.00, so it opened at $49.00 and bought at the open. The other opened at $51.00 and bought later. A
    // third named no price, so it bought at the open whatever that was.
    [Fact]
    public async Task AnOpenIsReadAsItTradedToSayWhetherAnOrderBoughtAtIt()
    {
        var (atOpen, later) = (SharedOrderOf("AAA", 2, buy: 49m) with { OrderPrice = 50m }, SharedOrderOf("BBB", 1, buy: 50m) with { OrderPrice = 50m });
        var worked = SharedWorkedOf(SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (atOpen, null), (later, null), (SharedOrderOf("CCC", 3, buy: 52m), null))) with
        {
            Closes = new[] { "AAA", "BBB" }.SelectMany(ticker => SharedDays.Select(day => (ticker, day))).ToDictionary(key => key, _ => 25m),
            TradedCloses = new[] { "AAA", "BBB" }.ToDictionary(ticker => (ticker, SharedDays[2]), _ => 50m),
        };
        var walk = await SharedPaper.WalkAsync(SharedReads.Of(("AAA", SharedDays[2], 24.50m), ("BBB", SharedDays[2], 25.50m)), worked, AccountSettings.Example, SharedLast);

        Assert.Equal([("AAA", true), ("CCC", true), ("BBB", false)], walk.Orders.Select(one => (one.Order.Trade.Ticker, one.Order.AtTheOpen)));
    }

    // 200 shares or so bought at $50.00 pay $1.00 a share on the 6th and are held two days more: the dividend is in the cash once.
    [Fact]
    public async Task ADividendIsPaidIntoTheSharedAccountOnce()
    {
        var worked = SharedWorkedOf(SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA") with { Dividends = [new TradeDividend(SharedDays[3], 1m)] }, null)));
        var walk = await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast);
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

        var shared = SharedPaper.Of("MID", await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast), worked, AccountSettings.Example, SharedLast);

        Assert.Equal([("HLF", true), ("ALL", false), ("SLD", false)], shared.Trades.Select(trade => (trade.Stated.Trade.Ticker, trade.TakesPartFirst)));
    }

    // A trade of Breakout whose stop trails by $3.00 sold at the 8th's open, the night of the 6th having raised its stop to $52.10: its page
    // says the price the stop had risen to.
    [Fact]
    public async Task ATradeSoldUnderARisenStopSaysWhatItHadRisenTo()
    {
        var trade = SharedOrderOf("AAA") with { Trail = 3m, Ended = SharedLast, Sale = 51.90m, FiredOn = SharedDays[4], EndedBy = PlanPoints.Trailed };
        var worked = SharedWorkedOf(SharedViewOf(BreakoutRule.Name, PaperAccountView.Live, (trade, null)));
        var walk = await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast);
        TrailStopRow[] raised = [new(BreakoutRule.Name, "AAA", SharedPaper.Opens, SharedDays[3], 47m, 52.10m)];

        string? Why(IReadOnlyList<TrailStopRow>? rows) => Assert.Single(SharedPaper.Of("MID", walk, worked, AccountSettings.Example, SharedLast, rows).Trades).Why;

        Assert.Contains("$52.10", Why(raised), StringComparison.Ordinal);
        Assert.DoesNotContain("$52.10", Why(null) ?? string.Empty, StringComparison.Ordinal);
    }

    // The account holds AAA and lost $2,000 on 200 shares of LLL. Four orders wait: Quality's for AQQ, which names no price and is sized at its last close for one of 22 equal
    // places; Bounce's for AAA, which it holds, and for BBB; and one of Bounce's from before the account opened, which is not its own.
    [Fact]
    public async Task WhatWaitsIsWhatWasOrderedSinceItOpenedEachSizedAsItWouldBuyToday()
    {
        var worked = SharedWorkedOf(
            SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (SharedOrderOf("AAA"), null), (SharedOrderOf("LLL", 2) with { Ended = SharedDays[3], Sale = 40m }, null)),
            SharedViewOf(QualityRule.Name, PaperAccountView.Live, (SharedOrderOf("AQQ", day: 8, buy: 100m, stop: null) with { Listed = SharedPaper.Opens.AddDays(-20), BookHoldings = 22 }, null)));
        var shared = SharedPaper.Of("MID", await SharedPaper.WalkAsync(SharedReads.Of(), worked, AccountSettings.Example, SharedLast), worked, AccountSettings.Example, SharedLast);

        static OrderStatus State(string family, string ticker, DateOnly listed, decimal? price, string kind = OrderStatus.Waiting) =>
            new("MID", SetupNames.WhoOf(family, "S&P 400"), ticker, listed, kind) { Family = family, Price = price, Stop = price is null ? null : 47m };

        var waiting = shared.WithWaiting(
            new OrderStatusBook(SharedLast, true,
            [
                State(QualityRule.Name, "AQQ", SharedDays[4], null), State(SetupFamilies.Pullback, "AAA", SharedDays[4], 50m), State(SetupFamilies.Pullback, "BBB", SharedDays[4], 50m),
                State(SetupFamilies.Pullback, "OLD", SharedDays[0], 50m), State(SetupFamilies.Pullback, "SLD", SharedDays[4], 50m, OrderStatus.Sold),
            ]),
            worked,
            AccountSettings.Example,
            _ => null,
            new Dictionary<(string Ticker, DateOnly Before), double?> { [("AAA", SharedLast.AddDays(1))] = 0.5, [("AQQ", SharedLast.AddDays(1))] = 0.2, [("BBB", SharedLast)] = 0.9 });

        // It is worth $98,000: a tenth of it buys 196 of BBB, and a 22nd buys 44 of AQQ. The one that rose most by the night's close stands
        // first, and BBB, whose rise by that close is not known, last.
        Assert.Equal([("AAA", 0L, true, 0.5), ("AQQ", 44L, false, 0.2), ("BBB", 196L, false, null)], waiting.Waiting.Select(order => (order.Ticker, order.Shares, order.HeldAlready, order.Rise)));

        // First in line is the first it could buy, which AAA is not since it holds it.
        Assert.Equal("AQQ", waiting.FirstInLine!.Ticker);
        Assert.Null((waiting with { Waiting = [waiting.Waiting[0]] }).FirstInLine);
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

    // Four trades sold, one of them level, beside two held. Two made money, one of them $300 with half sold at $56.00 before the rest at
    // $47.00, whose line says the price the rest sold at.
    [Fact]
    public void TheSharedAccountsFinishedTradesAreCountedByWhatTheyMadeAndDrawnNewestFirst()
    {
        PaperTrade Sold(string ticker, int on, decimal sale) => SharedOrderOf(ticker) with { Ended = new(2027, 1, on), Sale = sale };

        var shared = SharedOf(
            new(2027, 1, 15),
            (SetupFamilies.Pullback, Sold("OLD", 8, 55m), 100),
            (SetupFamilies.Pullback, Sold("NEW", 13, 45m), 100),
            (SetupFamilies.Pullback, Sold("LEV", 11, 50m), 100),
            (SetupFamilies.Pullback, Sold("HAF", 12, 51.50m) with { HalfSoldOn = new(2027, 1, 11), HalfSale = 56m, RestSale = 47m }, 200),
            (SetupFamilies.Pullback, SharedOrderOf("AAA"), 100),
            (SetupFamilies.Pullback, SharedOrderOf("BBB"), 100));
        var finished = MarkRenderer.SharedFinished(shared, 1, _ => string.Empty);

        Assert.Equal(["NEW", "HAF", "LEV", "OLD"], SharedLinesOf(finished, "sold").Select(line => line.Split(' ')[0]));
        Assert.Contains("2 made money and 1 lost money, and 1 came out level. Newest first.", InWords(finished), StringComparison.Ordinal);
        Assert.EndsWith("Bought 5 Jan at $50.00, sold 12 Jan at $47.00, held 6 trading days", SharedWhysOf(finished)[1], StringComparison.Ordinal);
        Assert.Contains("4 sold, 2 of them for a gain", InWords(MarkRenderer.SharedVerdict(shared)), StringComparison.Ordinal);
    }

    // What the line of a trade still held says at its two ends and beneath: a stop that rises is its give-up price; no take-profit stands
    // once half has sold at it, its stop then stands at the buy, and what a sale there makes is of the half left; a take-profit that sells half says so; and a close not read is said.
    [Fact]
    public void ALineOfTheSharedAccountSaysWhatItsTradeSellsAtNow()
    {
        var night = SharedPaper.Opens.AddDays(8);

        string[] Line(PaperTrade trade, Func<SharedTrade, SharedTrade>? with = null)
        {
            var shared = SharedOf(night, (SetupFamilies.Pullback, trade, 200));
            var line = Assert.Single(System.Text.RegularExpressions.Regex.Matches(MarkRenderer.SharedOpen(shared with { Trades = [.. shared.Trades.Select(with ?? (one => one))] }), "<div class=\"pk-line\".*?</p></div>").Select(found => InWords(found.Value)));

            return line.Split("bought 5 Jan");
        }

        var aimed = SharedOrderOf("AAA") with { Target = 56m, Cap = 63 };

        Assert.Contains("stop $47.00 take-profit $56.00", Line(aimed)[0], StringComparison.Ordinal);
        Assert.Contains("day 6 of 63, at risk if sold at its stop $600", Line(aimed)[1], StringComparison.Ordinal);
        Assert.Contains("take-profit half at $56.00", Line(aimed, one => one with { TakesPartFirst = true })[0], StringComparison.Ordinal);
        Assert.Contains("give-up price $47.00", Line(aimed with { Trail = 3m })[0], StringComparison.Ordinal);

        var half = Line(aimed with { HalfSoldOn = new(2027, 1, 11), HalfSale = 56m });

        Assert.Contains("no take-profit price", half[0], StringComparison.Ordinal);
        Assert.Contains("its stop now at the price it paid", half[1], StringComparison.Ordinal);
        Assert.Contains("a sale at its stop would still make $200", Line(aimed with { HalfSoldOn = new(2027, 1, 11), HalfSale = 56m, Trail = 3m, StandsAt = 52m })[1], StringComparison.Ordinal);
        Assert.Contains("last close $50.00", Line(aimed)[1], StringComparison.Ordinal);
        Assert.Contains("its last close not read", Line(aimed, one => one with { Stated = one.Stated with { Marked = false } })[1], StringComparison.Ordinal);
    }

    static SharedWaiting SharedWaitOf(string ticker, long shares, decimal cost, string family = SetupFamilies.Pullback, bool held = false, decimal? floor = null) =>
        new(family, ticker, SharedPaper.Opens, 50m, floor, new(2027, 2, 2), shares, cost, held);

    // What each order waiting would buy, and what they come to: one it holds and one under a share buy nothing and are in no sum; two that
    // cost more than its cash say which is first in line and what it rose, unless its rise is not known; and one in a range says both its
    // prices, or the one price where the two read alike.
    [Fact]
    public void TheSharedAccountsWaitingOrdersSayWhatTheyWouldBuyAndWhetherItsCashIsEnough()
    {
        string Waits(params SharedWaiting[] orders) => MarkRenderer.SharedWaiting(SharedOf(SharedPaper.Opens.AddDays(8)) with { Waiting = orders }, 1, _ => string.Empty);

        var nothing = Waits(SharedWaitOf("AAA", 0, 0m, held: true), SharedWaitOf("BIG", 0, 0m));

        Assert.Equal(["Nothing: it holds this stock already", "Nothing: its size is under one share"], SharedRowsOf(nothing, "waiting").Select(row => row.Split(" | ")[4]));
        Assert.StartsWith("It would buy none of them today. It has $100,000.", InWords(nothing), StringComparison.Ordinal);

        Assert.StartsWith("The one it would buy costs $10,000 and it has $100,000, so it can buy it.", InWords(Waits(SharedWaitOf("AAA", 200, 10_000m), SharedWaitOf("BIG", 0, 0m))), StringComparison.Ordinal);
        Assert.StartsWith("It would cost $10,000 and it has", InWords(Waits(SharedWaitOf("AAA", 200, 10_000m))), StringComparison.Ordinal);
        Assert.StartsWith("The 2 it would buy come to $20,000 and it has", InWords(Waits(SharedWaitOf("AAA", 200, 10_000m), SharedWaitOf("BBB", 200, 10_000m), SharedWaitOf("BIG", 0, 0m))), StringComparison.Ordinal);
        Assert.StartsWith("The two together would cost $20,000 and it has $100,000, so it can buy them all.", InWords(Waits(SharedWaitOf("AAA", 200, 10_000m), SharedWaitOf("BBB", 200, 10_000m))), StringComparison.Ordinal);
        Assert.StartsWith(
            "All 3 together would cost $120,000 and it has $100,000. Where two reach their price on one day, the stock that rose most over 6 months buys first. First in line is AAA, -1.5%",
            InWords(Waits(SharedWaitOf("AAA", 200, 40_000m, BreakoutRule.Name) with { Rise = -0.0151 }, SharedWaitOf("BBB", 200, 40_000m, BreakoutRule.Name), SharedWaitOf("CCC", 200, 40_000m, BreakoutRule.Name))),
            StringComparison.Ordinal);
        Assert.Contains("the stock that rose most over 6 months buys first. Stock Strategy", InWords(Waits(SharedWaitOf("AAA", 200, 60_000m), SharedWaitOf("BBB", 200, 60_000m) with { Rise = 0.4 })), StringComparison.Ordinal);
        Assert.Equal(["+12.5%", "0.0%", "not known"], SharedRowsOf(Waits(SharedWaitOf("AAA", 200, 1m) with { Rise = 0.125 }, SharedWaitOf("BBB", 200, 1m) with { Rise = 0.0004 }, SharedWaitOf("CCC", 200, 1m)), "waiting").Select(row => row.Split(" | ")[2]));
        Assert.Contains(MarkRenderer.SignedFigure(0.4, 1, "+0.4%"), Waits(SharedWaitOf("AAA", 200, 1m) with { Rise = 0.004 }), StringComparison.Ordinal);
        Assert.NotEqual(MarkRenderer.SignedFigure(0.4, 1, "+0.4%"), MarkRenderer.SignedFigure(0.004, 1, "+0.4%"));
        Assert.Equal("between $48.00 and $50.00", Assert.Single(SharedRowsOf(Waits(SharedWaitOf("AAA", 200, 10_000m, QualityRule.Name, floor: 48m)), "waiting")).Split(" | ")[3]);
        Assert.Equal("at $50.00", Assert.Single(SharedRowsOf(Waits(SharedWaitOf("AAA", 200, 10_000m, QualityRule.Name, floor: 49.996m)), "waiting")).Split(" | ")[3]);
    }

    // Seven orders it had no cash for over seven days, five a page and the newest first; an address past the last page draws the last.
    [Fact]
    public void TheSharedAccountsListsTurnAPageAtATimeAndStopAtTheLast()
    {
        var shared = SharedOf(new(2027, 1, 15), (SetupFamilies.Pullback, SharedOrderOf("AAA"), 100)) with
        {
            Passed =
            [
                .. Enumerable.Range(1, 7).Select(at => new SharedPass(BreakoutRule.Name, SharedOrderOf("P" + at, day: 5 + at), PaperAccount.UnderTheCash, 10_000m, 500m)),
                new SharedPass(DriftRule.Name, SharedOrderOf("AAA", day: 7), PaperAccount.HeldAlready, 0m, 500m) { Holder = SetupFamilies.Pullback, HeldSince = new(2027, 1, 5) },
            ],
        };

        string Page(int at) => MarkRenderer.SharedPassed(shared, at, 1, to => "#cash-" + to, to => "#held-" + to);

        static string[] Stocks(string page) => [.. SharedRowsOf(page, "cash").Select(row => row.Split(" | ")[1])];

        Assert.Equal(["P7", "P6", "P5", "P4", "P3"], Stocks(Page(1)));
        Assert.Equal(["P2", "P1"], Stocks(Page(2)));
        Assert.Equal(["P2", "P1"], Stocks(Page(9)));
        Assert.Contains("1 to 5 of 7", InWords(Page(1)), StringComparison.Ordinal);
        Assert.Contains("6 to 7 of 7", InWords(Page(9)), StringComparison.Ordinal);
        Assert.Equal((false, true), (Page(1).Contains("#cash-0", StringComparison.Ordinal), Page(1).Contains("#cash-2", StringComparison.Ordinal)));
        Assert.Equal((true, false), (Page(2).Contains("#cash-1", StringComparison.Ordinal), Page(2).Contains("#cash-3", StringComparison.Ordinal)));
        Assert.DoesNotContain("1 to 1 of 1", InWords(Page(1)), StringComparison.Ordinal);

        // Its page keeps each other list where it stands as one is turned, and its card counts those for want of cash apart.
        var turned = new SinglePageApp().SharedRegion(new MarkRenderer(), shared with { Waiting = [.. Enumerable.Range(1, 12).Select(at => SharedWaitOf("W" + at, 100, 5_000m))] }, shared.Night, Universes.Mid, 100_000m, new(Cash: 2));

        Assert.Contains("universe=400&amp;cash=2&amp;waiting=2", turned.Replace("&waiting", "&amp;waiting", StringComparison.Ordinal).Replace("400&cash", "400&amp;cash", StringComparison.Ordinal), StringComparison.Ordinal);

        var card = InWords(MarkRenderer.SharedOnAccounts(shared, "S&P 400", "#"));

        Assert.Contains("8 7 of them for lack of cash", card, StringComparison.Ordinal);
        Assert.DoesNotContain("data-adds=\"no\"", MarkRenderer.SharedOnAccounts(shared, "S&P 400", "#"), StringComparison.Ordinal);
        Assert.Contains("data-adds=\"no\"", MarkRenderer.SharedOnAccounts(shared with { Statement = shared.Statement with { Cash = shared.Statement.Cash + 500m } }, "S&P 400", "#"), StringComparison.Ordinal);
    }

    // The page's first words: it opened tonight, with the fund to be set beside it from the next night; up or down since; and what waits
    // before all else until it has bought. An order the news stopped is counted beneath the strategies' rows.
    [Fact]
    public void TheSharedAccountsPageOpensOnWhetherItIsMakingMoney()
    {
        static string PageOf(SharedPaper shared) => new SinglePageApp().SharedRegion(new MarkRenderer(), shared, shared.Night, Universes.Mid, 100_000m, new());

        var tonight = PageOf(SharedOf(SharedPaper.Opens));

        Assert.Contains("It opened tonight with $100,000", InWords(tonight), StringComparison.Ordinal);
        Assert.Contains("The two stand side by side here from tomorrow night.", InWords(tonight), StringComparison.Ordinal);
        Assert.True(tonight.IndexOf("shared-waiting", StringComparison.Ordinal) < tonight.IndexOf("shared-strategies", StringComparison.Ordinal));

        var up = PageOf(SharedOf(SharedPaper.Opens.AddDays(9), (SetupFamilies.Pullback, SharedOrderOf("AAA") with { Ended = SharedLast, Sale = 60m }, 100)));

        Assert.Contains("It is up $1,000 since 4 Jan", InWords(up), StringComparison.Ordinal);
        Assert.DoesNotContain("side by side here from tomorrow night", InWords(up), StringComparison.Ordinal);
        Assert.True(up.IndexOf("shared-waiting", StringComparison.Ordinal) > up.IndexOf("shared-strategies", StringComparison.Ordinal));

        Assert.Contains("It is down $1,000 since 4 Jan", InWords(PageOf(SharedOf(SharedPaper.Opens.AddDays(9), (SetupFamilies.Pullback, SharedOrderOf("AAA") with { Ended = SharedLast, Sale = 40m }, 100)))), StringComparison.Ordinal);
        Assert.DoesNotContain("data-shared-stopped", up, StringComparison.Ordinal);
        Assert.Contains("The morning's news stopped 2 more orders. Neither this account nor the strategy's own bought them.", InWords(MarkRenderer.SharedStrategies(SharedOf(SharedPaper.Opens) with { Stopped = 2 })), StringComparison.Ordinal);
    }
    // Bounce's order at its place 11 buys first, at a tenth of $100,000: 204 shares at $49.00, $9,996. Breakout's three at places 1 to 3
    // buy after it, and what they cost to trade takes the account under $99,960, a tenth of which is less than those 204 shares. The check
    // replays them in the order they bought and finds nothing; by their places it would find Bounce's a share too many.
    [Fact]
    public async Task TheAccountsCheckReplaysTheSharedAccountInTheOrderItBought()
    {
        static PaperTrade Order(string ticker, int place) => SharedOrderOf(ticker, place, buy: 49m) with { RoundTrip = 0.20m };

        var walk = await SharedPaper.WalkAsync(
            SharedReads.Of(),
            SharedWorkedOf(
                SharedViewOf(SetupFamilies.Pullback, PaperAccountView.Live, (Order("AAA", 11), null)),
                SharedViewOf(BreakoutRule.Name, PaperAccountView.Live, (Order("BBB", 1), null), (Order("CCC", 2), null), (Order("DDD", 3), null))),
            AccountSettings.Example,
            SharedLast);

        Assert.Equal(["AAA bought", "BBB bought", "CCC bought", "DDD bought"], OfferedBy(walk));
        Assert.Equal(204, walk.Orders[0].Shares);
        Assert.Empty(SharedBreachesOf(AccountAudit.SharedAccount, AccountAudit.AsItBought(walk)));
        Assert.Equal(["AAA " + AccountAudit.TenthCap], SharedBreachesOf(AccountAudit.SharedAccount, [.. walk.Orders.Select(one => new PaperTaken(one.Order.Trade, one.Shares, one.Skipped))]));
    }

    // Each breach the check finds in an account of a kind: its stock and its rule.
    static string[] SharedBreachesOf(string kind, IReadOnlyList<PaperTaken> walked) =>
        [.. AccountAudit.Check([new AccountAudit.Account("MID", "an account", kind, AccountSettings.Example with { PositionCap = PaperAccount.AccountCap }, walked, [])], []).Select(breach => $"{breach.Ticker} {breach.Rule.Split(" (from")[0]}")];

    // Breakout orders AAA on the night of the 5th while Bounce's is held, and buys it on the 7th once that has sold. Each strategy placed one
    // order, so the shared account breaks no rule by it, where one strategy's own account would have ordered a stock it held.
    [Fact]
    public void TwoStrategiesOrdersForAStockBreakNoRuleOfTheSharedAccount()
    {
        PaperTaken[] walked =
        [
            new(SharedOrderOf("AAA") with { Ended = SharedDays[3], Sale = 50m }, 100, null),
            new(SharedOrderOf("AAA", 2, day: 7, listed: 5), 100, null),
        ];

        Assert.Empty(SharedBreachesOf(AccountAudit.SharedAccount, walked));
        Assert.Equal(["AAA " + AccountAudit.OrderedAgain], SharedBreachesOf(AccountAudit.RuleAccount, walked));
    }

    // Of six orders, the news ended one of the S&P 400's with nothing bought. The others were placed before the account opened, bought in the
    // end, wait still, ended with no news against them, or are the S&P 600's.
    [Fact]
    public void AnOrderCountsAsStoppedByTheNewsOnlyWhereItWasTheAccountsAndNeverBought()
    {
        static HeldFill Held(string ticker, string state = HeldFill.Ended, string index = "MID", DateOnly? listed = null) =>
            new(index, "owner", SetupFamilies.Pullback, ticker, listed ?? SharedPaper.Opens, SharedLast, state, SharedDays[2], SharedDays[3]) { HeldBy = SharedDays[2] };

        HeldFill[] held =
        [
            Held("AAA"),
            Held("BBB", listed: SharedDays[0]),
            Held("CCC") with { FilledOn = SharedDays[4], Fill = 50m },
            Held("DDD", HeldFill.Waiting),
            Held("EEE") with { HeldBy = null },
            Held("FFF", index: "SML"),
        ];

        Assert.Equal((1, 1, 0), (SharedPaper.StoppedOn("MID", held), SharedPaper.StoppedOn("SML", held), SharedPaper.StoppedOn("GSPC", held)));
    }
}
