using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.SharedAccounts;
using EquityBrief.Worker.Sweep;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: one account taking several strategies' orders. Made-up days worked by hand: a sale at the close that pays for
// no buy that day and one at the open that does, two strategies' orders for one stock, cash for three orders of five handed out each
// way, an order that reaches its price after the open, a part sold, and the figures and the chance of luck read off a walk. Then a
// constructed index walked from the store to its page, each strategy alone coming out at its own past account.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public partial class FixtureExpectations
{
    // The whole account may stand in one stock, so one order can take all the cash.
    static readonly AccountSettings SharedWhole = new(100_000m, 1m, 1m);

    // Monday 4 January 2027 to that Friday, after the night from which the accounts pay a sale at the close last.
    static readonly DateOnly[] SharedWeek = [.. Enumerable.Range(4, 5).Select(day => new DateOnly(2027, 1, day))];

    static DateOnly SharedDayOf(int day) => SharedWeek[day - 1];

    // An order sized by its stop: one per cent of the account over the distance to it.
    static SharedOrder ByItsStop(string ticker, int strategy, int buys, decimal buy, decimal stop, int? ends = null, decimal? sale = null, bool atTheOpen = true, decimal roundTrip = 0m) =>
        new(new PaperTrade(ticker, SharedDayOf(buys), buy, stop, ends is { } day ? SharedDayOf(day) : null, sale, roundTrip, 1, Listed: SharedDayOf(1).AddDays(-3)), strategy, AtTheOpen: atTheOpen);

    // An order sized as an equal share of so many places.
    static SharedOrder ByPlaces(string ticker, int strategy, int buys, int places, int? ends = null, decimal? sale = null, double order = double.NaN, double? rise = null, bool atTheOpen = true, bool sellsAtTheClose = true) =>
        new(new PaperTrade(ticker, SharedDayOf(buys), 100m, null, ends is { } day ? SharedDayOf(day) : null, sale, 0m, 1, BookHoldings: places, Listed: SharedDayOf(1).AddDays(-3)), strategy, order, Rise: rise, AtTheOpen: atTheOpen, SellsAtTheClose: sellsAtTheClose);

    static SharedWalk SharedOver(SharedCash way, params SharedOrder[] orders) => SharedAccount.Walk(SharedWhole, orders, SharedWeek, (_, _) => null, way);

    static string[] SharedBoughtBy(SharedWalk walk) => [.. walk.Bought.Select(one => one.Order.Trade.Ticker)];

    // One stock takes the whole $100,000 at $100 and is sold at Wednesday's close at $110. Wednesday's order finds no cash, and
    // Thursday's buys 220 shares at $50, one per cent of $110,000 over a $5 risk, sold at Friday's open at $60: $110,000 less
    // $11,000 and $13,200 back is $112,200. The accounts run their day in the same order and come to the same.
    [Fact]
    public void ASaleAtTheClosePaysForNoBuyOfThatDayAndForTheNextDays()
    {
        SharedOrder[] orders =
        [
            ByPlaces("HHH", 4, 1, 1, ends: 3, sale: 110m),
            ByItsStop("BBB", 0, 3, 50m, 45m, ends: 5, sale: 40m),
            ByItsStop("CCC", 0, 4, 50m, 45m, ends: 5, sale: 60m),
        ];

        var shared = SharedOver(SharedCash.Turns, orders);

        Assert.Equal(["HHH", "CCC"], SharedBoughtBy(shared));
        Assert.Equal(PaperAccount.UnderTheCash, Assert.Single(shared.Orders, one => one.Order.Trade.Ticker == "BBB").Skipped);
        Assert.Equal(220, Assert.Single(shared.Bought, one => one.Order.Trade.Ticker == "CCC").Shares);
        Assert.Equal(112_200m, shared.Value);
        Assert.Equal(112_200m, shared.Cash);

        var asTheAccounts = SharedOver(SharedCash.AsTheAccounts, orders);

        Assert.Equal(["HHH", "CCC"], SharedBoughtBy(asTheAccounts));
        Assert.Equal(112_200m, asTheAccounts.Value);

        // The same walk the accounts make of the same trades.
        Assert.Equal(112_200m, PaperAccount.Walk(SharedWhole, [.. orders.Select(order => order.Trade)], SharedWeek, (_, _) => null).Values[^1].Value);
    }

    [Fact]
    public void ASaleAtTheOpenPaysForABuyAtThatOpen()
    {
        var walk = SharedOver(SharedCash.Turns, ByPlaces("HHH", 0, 1, 1, ends: 3, sale: 110m, sellsAtTheClose: false), ByItsStop("BBB", 1, 3, 50m, 45m));

        Assert.Equal(["HHH", "BBB"], SharedBoughtBy(walk));
    }

    // An order buying at the open is offered the cash before one that reaches its price later in the day, whoever's turn it is.
    [Fact]
    public void AnOrderReachingItsPriceLaterInTheDayComesAfterEveryBuyAtTheOpen()
    {
        var walk = SharedOver(SharedCash.Turns, ByPlaces("LATER", 0, 1, 1, atTheOpen: false), ByPlaces("OPENS", 5, 1, 1));

        Assert.Equal(["OPENS"], SharedBoughtBy(walk));
        Assert.Equal(1, walk.Passed(PaperAccount.UnderTheCash));
    }

    // Two strategies order one stock on Monday and a third on Tuesday: one buys. It is sold at Wednesday's open, and Thursday's
    // order for it buys.
    [Fact]
    public void AStockTheAccountHoldsIsNotBoughtAgainAndIsCountedApartFromAnOrderWithNoCash()
    {
        var walk = SharedOver(
            SharedCash.Turns,
            ByItsStop("SAME", 0, 1, 50m, 45m, ends: 3, sale: 55m),
            ByItsStop("SAME", 1, 1, 50m, 40m),
            ByItsStop("SAME", 2, 2, 51m, 45m),
            ByItsStop("SAME", 1, 4, 52m, 45m));

        Assert.Equal([0, 1], walk.Bought.Select(one => one.Order.Strategy));
        Assert.Equal([SharedDayOf(1), SharedDayOf(4)], walk.Bought.Select(one => one.Order.Trade.Bought));
        Assert.Equal(2, walk.Passed(PaperAccount.HeldAlready));
        Assert.Equal(0, walk.Passed(PaperAccount.UnderTheCash));
    }

    // Each order takes a third of the account, $33,300, so Monday has cash for three of five.
    static SharedOrder[] CashForThree() =>
    [
        ByPlaces("A1", 0, 1, 3, order: 1, rise: 0.5),
        ByPlaces("A2", 0, 1, 3, ends: 2, sale: 100m, order: 3, rise: 0.1, sellsAtTheClose: false),
        ByPlaces("A3", 0, 1, 3, order: 2, rise: 0.2),
        ByPlaces("B1", 1, 1, 3, order: 5),
        ByPlaces("B2", 1, 1, 3, rise: 0.4),
        ByPlaces("A4", 0, 2, 3, order: 9, rise: 0.3),
        ByPlaces("B3", 1, 2, 3, order: 1, rise: 0.2),
    ];

    // In turns the first strategy buys its best, the second its best and the first its second best. The first bought last, so
    // Tuesday's cash, one stock's sold at the open, goes to the second.
    [Fact]
    public void ShortCashInTurnsGoesToEachStrategysBestPickAndTheTurnGoesOnTheNextDay()
    {
        var walk = SharedOver(SharedCash.Turns, CashForThree());

        Assert.Equal(["A2", "B1", "A3", "B3"], SharedBoughtBy(walk));
        Assert.Equal(["A1", "A4", "B2"], walk.Orders.Where(one => one.Skipped == PaperAccount.UnderTheCash).Select(one => one.Order.Trade.Ticker).Order(StringComparer.Ordinal));
    }

    // By the rise the three highest buy, and an order whose stock has no rise to read comes last.
    [Fact]
    public void ShortCashByTheRiseGoesToTheStocksThatRoseMostAndOneWithNoRiseComesLast()
    {
        Assert.Equal(["A1", "B2", "A3"], SharedBoughtBy(SharedOver(SharedCash.Rise, CashForThree())));

        var last = SharedOver(SharedCash.Rise, ByPlaces("NONE", 0, 1, 1), ByPlaces("FELL", 1, 1, 1, rise: -0.4));

        Assert.Equal(["FELL"], SharedBoughtBy(last));
    }

    [Fact]
    public void ShortCashByChanceIsTheSameForOneSeedAndDiffersFromSeedToSeed()
    {
        string[] Drawn(int seed) => SharedBoughtBy(SharedAccount.Walk(SharedWhole, CashForThree(), SharedWeek, (_, _) => null, SharedCash.Chance, seed));

        Assert.Equal(Drawn(7), Drawn(7));
        Assert.True(Enumerable.Range(1, 20).Select(seed => string.Join(' ', Drawn(seed))).Distinct(StringComparer.Ordinal).Count() > 3);
    }

    // Six holdings bought on Monday, two of them with a second part bought on Wednesday that stands among them in the list. Under every
    // seed Monday's six are offered in the order they are without the parts, so two rules walked under one seed are one run; and a
    // holding of which a later part alone was bought moves none of them either.
    [Fact]
    public void AHoldingsLaterPartsLeaveTheOrderChanceGivesEveryOtherOrder()
    {
        var chosen = SharedDayOf(1).AddDays(-3);
        SharedOrder[] first = [.. "ABCDEF".Select(name => ByPlaces(name.ToString(), 0, 1, 12) with { ChosenOn = name is 'B' or 'E' ? chosen : null })];

        SharedOrder Later(string ticker)
        {
            var order = ByPlaces(ticker, 0, 3, 12);

            return order with { ChosenOn = chosen, Trade = order.Trade with { Listed = SharedDayOf(2) } };
        }

        SharedOrder[] parts = [first[0], first[1], Later("B"), Later("Z"), first[2], first[3], first[4], Later("E"), first[5]];

        string[] Offered(SharedOrder[] orders, int seed, int day) =>
            [.. SharedAccount.Walk(SharedWhole, orders, SharedWeek, (_, _) => null, SharedCash.Chance, seed).Orders.Where(one => one.Order.Trade.Bought == SharedDayOf(day)).Select(one => one.Order.Trade.Ticker)];
        string[] Monday(SharedOrder[] orders, int seed) => Offered(orders, seed, 1);

        Assert.All(Enumerable.Range(1, 20), seed => Assert.Equal(Monday(first, seed), Monday(parts, seed)));

        // Wednesday's two second parts are offered in the order their first parts were.
        Assert.All(Enumerable.Range(1, 20), seed => Assert.Equal(Monday(parts, seed).Where(name => name is "B" or "E"), Offered(parts, seed, 3).Where(name => name is "B" or "E")));
        Assert.True(Enumerable.Range(1, 20).Select(seed => string.Concat(Monday(first, seed))).Distinct(StringComparer.Ordinal).Count() > 10);
    }

    // 200 shares at $50 on a $5 risk: half sold on Wednesday at $60 and the rest on Friday at $70, a sale of $65 a share over all of
    // them, which makes $3,000.
    [Fact]
    public void APartSoldWhileTheRestIsHeldIsCashFromItsSale()
    {
        var order = ByItsStop("PART", 0, 1, 50m, 45m, ends: 5, sale: 65m);

        order = order with { Trade = order.Trade with { Parts = [new PartSale(SharedDayOf(3), 60m, 0.5m, true)] } };

        var walk = SharedOver(SharedCash.Turns, order);

        Assert.Equal([10_000m, 10_000m, 5_000m, 5_000m, 0m], walk.Days.Select(day => day.InStocks));
        Assert.Equal([100_000m, 100_000m, 101_000m, 101_000m, 103_000m], walk.Days.Select(day => day.Value));
        Assert.Equal(3_000m, Assert.Single(SharedFigures.MadeBy(walk, (_, _) => null)).Made);
    }

    // The account of the first test with its stocks' closes: down a tenth on Tuesday, wholly in stocks on two of the five days and a
    // tenth on a third, its two trades making $10,000 and $2,200.
    [Fact]
    public void TheFiguresOfAWalkAreWorkedByHand()
    {
        var closes = new Dictionary<(string, DateOnly), decimal> { [("HHH", SharedDayOf(1))] = 100m, [("HHH", SharedDayOf(2))] = 90m, [("HHH", SharedDayOf(3))] = 110m, [("CCC", SharedDayOf(4))] = 50m };

        decimal? Close(SharedOrder order, DateOnly day) => closes.TryGetValue((order.Trade.Ticker, day), out var close) ? close : null;

        SharedOrder[] orders =
        [
            ByPlaces("HHH", 4, 1, 1, ends: 3, sale: 110m) with { Industry = "Banks" },
            ByItsStop("BBB", 0, 3, 50m, 45m) with { Industry = "Gold" },
            ByItsStop("CCC", 0, 4, 50m, 45m, ends: 5, sale: 60m) with { Industry = "Gold" },
        ];
        var figures = SharedFigures.Of(SharedAccount.Walk(SharedWhole, orders, SharedWeek, Close, SharedCash.Turns), SharedWhole.Size, Close);

        Assert.Equal(112_200m, figures.End);
        Assert.Equal((0.1, SharedDayOf(1), SharedDayOf(2)), (Math.Round(figures.Fall!.Fall, 12), figures.Fall.High, figures.Fall.Low));
        Assert.Equal(0.42, figures.InStocks, 12);
        Assert.Equal((2, 2, 2), (figures.Trades, figures.Ended, figures.Won));
        Assert.Equal(("Banks", SharedDayOf(1), 1.0), (figures.Industry, figures.IndustryOn, figures.InIndustry));
        Assert.Equal((100_000m, 100_000m), (figures.WithoutFive, figures.WithoutTen));
        Assert.Equal((0, 1, 0), (figures.HeldAlready, figures.NoCash, figures.NotBought));

        // A trade still open at the end stands at its last close: 200 shares bought at $50 and at $52 are $400 up.
        var held = SharedAccount.Walk(SharedWhole, [ByItsStop("OPEN", 0, 1, 50m, 45m)], SharedWeek, (_, _) => 52m, SharedCash.Turns);

        Assert.Equal(400m, Assert.Single(SharedFigures.MadeBy(held, (_, _) => 52m)).Made);
        Assert.Equal(100_400m, held.Value);

        // Doubled over four years is 18.92% a year.
        Assert.Equal(0.189207, SharedFigures.YearGain([new(2019, 1, 1), new(2023, 1, 1)], 100m, 200m)!.Value, 6);
    }

    // Twelve stocks of 83 shares at $100, sold $1 to $12 higher: 83 times 78 is $6,474 made, 83 times 50 of it by the five best and
    // 83 times 75 by the ten best.
    [Fact]
    public void AnAccountLessItsFiveAndItsTenBestTradesTakesOffWhatThoseMade()
    {
        var walk = SharedOver(SharedCash.Turns, [.. Enumerable.Range(1, 12).Select(up => ByPlaces($"S{up:00}", 0, 1, 12, ends: 5, sale: 100m + up))]);
        var figures = SharedFigures.Of(walk, SharedWhole.Size, (_, _) => null);

        Assert.Equal((106_474m, 102_324m, 100_249m), (figures.End, figures.WithoutFive, figures.WithoutTen));
    }

    // A trade at more cost: 200 shares at $50 pay 15 cents a share more, half at each end, so $2,000 made is $1,970.
    [Fact]
    public void MoreCostIsPaidHalfAtTheBuyAndHalfAtTheSale()
    {
        var pick = new SharedPick("CCC", SharedDayOf(1), SharedDayOf(4), 50m, 45m, SharedDayOf(5), 60m, 1, null, true, null, null, null, null, null, null, []);

        decimal Made(decimal more) => Assert.Single(SharedFigures.MadeBy(SharedOver(SharedCash.Turns, new SharedOrder(pick.Trade(more)!, 0)), (_, _) => null)).Made;

        Assert.Equal(2_000m, Made(0m));
        Assert.Equal(1_970m, Made(SharedResults.MoreCost));
    }

    // The figures the operator's orders give the test: 200 runs where no fewer than 100 will do, 0.3% more cost, a rise over six months
    // of 21 sessions each, and the strategies in the order they are listed in.
    [Fact]
    public void TheTestsFiguresAreTheOnesTheOrderGives()
    {
        Assert.Equal((200, 100), (SharedDraws.Draws, SharedRuns.Least));
        Assert.Equal(0.003m, SharedResults.MoreCost);
        Assert.Equal(6 * 21, SharedAccount.RiseSessions);
        Assert.Equal((100_000m, 1m, 0.1m), (SharedResults.Account.Size, SharedResults.Account.RiskPercent, SharedResults.Account.PositionCap));
        Assert.Equal(
            ["Bounce in an uptrend", "Breakout", "Strong earnings", "Sector heavyweights", "Quality at a fair price", "Fundamentals"],
            SharedPicks.Turns.Select(Core.Paper.StrategyNames.Of));
        Assert.Equal(["Quality at a fair price", "Fundamentals"], SharedPicks.Turns.Except(SharedResults.PricesChosenLate).Select(Core.Paper.StrategyNames.Of));
    }

    // A hundred runs ending at $1 to $100, given from the highest down: $51 is the upper of the two in the middle. A run fewer is
    // refused, and of 101 the fifty-first stands with fifty on each side.
    [Fact]
    public void AnAccountsTestIsJudgedByTheMiddleTheLowestAndTheHighestOfAtLeastAHundredRuns()
    {
        static decimal[] Down(int runs) => [.. Enumerable.Range(0, runs).Select(at => (decimal)(runs - at))];

        Assert.Equal(new SharedRuns(100, 51m, 1m, 100m), SharedRuns.Of(Down(100)));
        Assert.Equal(new SharedRuns(101, 51m, 1m, 101m), SharedRuns.Of(Down(101)));
        Assert.Throws<ArgumentException>(() => SharedRuns.Of(Down(99)));
    }

    // A stock at $100 until the last of its closes: $150 there is up half over six months of 126 sessions, whatever stood before them.
    // One close fewer than six months ask for, or one at nought to begin with, is no rise to read.
    [Fact]
    public void AStocksRiseIsItsLastCloseAgainstTheOneSixMonthsBefore()
    {
        static decimal[] Closes(int count, decimal first = 100m) => [first, .. Enumerable.Repeat(100m, count - 2), 150m];

        Assert.Equal(0.5, SharedAccount.RiseOf(Closes(127)));
        Assert.Equal(2.0, SharedAccount.RiseOf(Closes(127, 50m)));
        Assert.Equal(0.5, SharedAccount.RiseOf(Closes(128, 50m)));
        Assert.Null(SharedAccount.RiseOf(Closes(126)));
        Assert.Null(SharedAccount.RiseOf(Closes(127, 0m)));
        Assert.Null(SharedAccount.RiseOf([]));
    }

    // Eight blocks of 63 sessions, one trade in each: a way that led by the same in every block and one that trailed by the same. Of
    // the 256 ways to sign the blocks, all one way and all the other reach the first's lead for one of the two, so its chance is
    // 2 in 256; every arrangement reaches the second's.
    [Fact]
    public void TheChanceOfLuckReadsTheTwoWaysAsTwoTriesOverBlocksOfSessions()
    {
        const int Cap = 20;
        (int, double)[] led = [.. Enumerable.Range(0, 8).Select(block => (block * 63, 0.01))];
        (int, double)[] trailed = [.. led.Select(unit => (unit.Item1, -0.01))];
        var chances = SharedLuck.Of([led, trailed], (8 * 63) - 1 + Cap, Cap);

        Assert.Equal((2 / 256.0, 8), chances[0]);
        Assert.Equal((1.0, 8), chances[1]);

        // One session short of its last block's end is seven blocks, too few to read.
        Assert.Equal(((double?)null, 7), SharedLuck.Of([led, trailed], (8 * 63) - 2 + Cap, Cap)[0]);
    }

    // Each monthly strategy's picks carry its own ranking: Quality seven checks of nine and the valuation's place, Fundamentals from
    // five checks of nine to eight and its sales' change, and a heavyweight its return over its look-back or over twelve months
    // leaving out the latest.
    [Fact]
    public void AMonthlyStrategysPicksAreRankedByItsOwnReadings()
    {
        double[] closes = [.. Enumerable.Range(0, 300).Select(day => 100.0 + day)];
        var tape = new HeavyweightTape
        {
            Tickers = ["AAA"],
            Calendar = [.. Enumerable.Range(0, 300).Select(day => new DateOnly(2020, 1, 1).AddDays(day))],
            Close = [closes],
            Average200 = [closes],
            Member = [[.. closes.Select(_ => true)]],
            LastMemberClose = [[.. Enumerable.Range(0, 300)]],
            Index = closes,
            First = 0,
        };
        var trade = new HeavyweightTrade(0, "Energy", 280, null, null, null, null, null, null, 2020);
        var quality = new QualityLay(null!, tape, [280], new Dictionary<int, QualityReading?[]> { [280] = [new QualityReading(7, 9, 0.8, true)] }, []);
        var improving = new ImprovingLay(null!, tape, [], [[new ImprovingFiling(200, 9, 9, 1, 9, 5.0, false), new ImprovingFiling(280, 8, 9, 5, 9, 0.12, false)]], []);
        var none = new Dictionary<string, double>();

        (double?, double?) Ranked(string family, IReadOnlyDictionary<string, double> parameters) => SharedGather.RankedBy("MID", family, parameters, tape, quality, improving)(trade);

        Assert.Equal((7 / 9.0, 0.8), Ranked(QualityRule.Name, none));

        var (rise, faster) = Ranked(ImprovingRule.Name, none);

        Assert.Equal(3 / 9.0, rise!.Value, 12);
        Assert.Equal(0.12, faster);

        // $380 against $317 63 sessions before, and $359 against $128 over the twelve months to 21 sessions before.
        var window = new Dictionary<string, double> { [IndexHeavyweightCandidate.DesignParameter] = IndexHeavyweightCandidate.DesignB, [IndexHeavyweightCandidate.WindowParameter] = 63 };

        Assert.Equal((380 / 317.0) - 1, Ranked(HeavyweightRule.Name, window).Item1!.Value, 12);
        Assert.Equal((359 / 128.0) - 1, Ranked(HeavyweightRule.Name, new Dictionary<string, double>(window) { [IndexHeavyweightCandidate.TwelveOneParameter] = 1 }).Item1!.Value, 12);
        Assert.Equal((null, null), SharedGather.RankedBy("MID", HeavyweightRule.Name, new Dictionary<string, double>(window) { [IndexHeavyweightCandidate.WindowParameter] = 290 }, tape, quality, improving)(trade));
    }

    // The constructed half of the sums as two strategies' orders: each alone comes out at its own account, every account's trades add
    // up to its gain, and an account said to have ended a dollar away is named.
    [Fact]
    public void EachStrategyAloneComesOutAtItsOwnAccountAndOneThatDoesNotIsNamed()
    {
        var (half, fund) = SumsHalf(SumsExpected("account").GetProperty("constructed"));
        var industries = half.Picks.Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal).ToDictionary(ticker => ticker, _ => "Banks", StringComparer.Ordinal);

        SharedStrategy Strategy(string family) => new(family, "the live rule", 20, 0.5, 9, 0.25, "loop-rules-long-SML-20261201T000000Z",
            [.. new[] { VerdictHalf.Long, VerdictHalf.Recent }.Select(one => SharedGather.HalfOf("SML", family, half with { Half = one }, industries, fund))]);

        var picks = new SharedPicks("SML", half.Sessions[^1], SumsClock(0).UtcNow, "IJR", [.. fund.Select(one => new SharedClose(one.Session, one.Close))], half.Sessions, [Strategy(SetupFamilies.Pullback), Strategy(BreakoutRule.Name)]);
        var line = VerdictSums.Line("SML", SetupFamilies.Pullback, half, fund, []);
        var result = SharedResults.Of(picks, _ => { });

        Assert.Empty(result.Faults);
        Assert.Equal(line.Walk!.Values[^1].Value, picks.Strategies[0].Halves[0].Known);
        Assert.True(picks.Strategies[0].Halves[0].KnownTrades > 0);
        Assert.Equal(line.FundValues[^1].Value, result.Halves[0].FundEnd);

        // The same orders twice over are one stock's twice, so the second strategy's are held already and the account is one's.
        Assert.All(result.Halves, one => Assert.True(one.Ways[0].Figures.HeldAlready > 0));

        var moved = picks with { Strategies = [picks.Strategies[0] with { Halves = [picks.Strategies[0].Halves[0] with { Known = picks.Strategies[0].Halves[0].Known + 1m }, picks.Strategies[0].Halves[1]] }] };

        Assert.StartsWith("Bounce in an uptrend, long: walked as its own account", Assert.Single(SharedResults.Of(moved, _ => { }).Faults), StringComparison.Ordinal);

        var page = SharedReport.Page(picks, result);

        Assert.True(page.IndexOf(SharedReport.NotProof, StringComparison.Ordinal) is > 0 and var said && said < page.IndexOf("## ", StringComparison.Ordinal));
        Assert.Contains("| Breakout | Yes | Yes |", page, StringComparison.Ordinal);
        Assert.Contains("Do not use these figures", SharedReport.Page(moved, SharedResults.Of(moved, _ => { })), StringComparison.Ordinal);
        Assert.DoesNotContain("Do not use these figures", page, StringComparison.Ordinal);
    }

    // Ten stocks at $100 are bought on 5 January 2026 with a tenth of $100,000 each, which leaves under $2,000, and A's sale at $150 is
    // paid in on 6 January, the day B asks for its tenth at $5,000 a share: sold at that open it pays for B, and sold at that close,
    // as a stock that never opened again is, B finds no cash. What a strategy's orders say of it is kept with them and read back, so
    // its orders walked here come out at its own account each time.
    [Theory]
    [InlineData(true, 5, 11)]
    [InlineData(true, 6, 10)]
    [InlineData(false, 5, 10)]
    public async Task ASaleAtTheNextOpenIsKeptWithItsOrderAndPaysForThatMorningsBuys(bool nextOpen, int decided, int bought)
    {
        DateOnly[] sessions = [new(2026, 1, 5), new(2026, 1, 6), new(2026, 1, 7)];
        string[] first = ["A", .. Enumerable.Range(1, 9).Select(at => FormattableString.Invariant($"F{at}"))];
        var closes = first.Append("B").SelectMany(ticker => sessions.Select(session => (ticker, session))).ToDictionary(one => one, one => one.ticker == "B" ? 5000m : one.ticker == "A" && one.session > sessions[0] ? 150m : 100m);

        VerdictPick Pick(string ticker, int on, int off, int fired) =>
            new(ticker, new DateOnly(2026, 1, 2), sessions[on], sessions[off], null, null, null, closes[(ticker, sessions[on])], null, closes[(ticker, sessions[off])]) { BookHoldings = 10, AtTheNextOpen = nextOpen, Decided = new DateOnly(2026, 1, fired) };

        var half = new VerdictHalf(VerdictHalf.Recent, [.. first.Select(ticker => ticker == "A" ? Pick(ticker, 0, 1, decided) : Pick(ticker, 0, 2, 6)), Pick("B", 1, 2, 6)], null, 11, sessions, closes);
        IReadOnlyList<(DateOnly Session, decimal Close)> fund = [(new DateOnly(2026, 1, 2), 100m), .. sessions.Select(session => (session, 100m))];

        SharedHalf Gathered(string name) => SharedGather.HalfOf("SML", ImprovingRule.Name, half with { Half = name }, new Dictionary<string, string>(StringComparer.Ordinal), fund);

        var picks = new SharedPicks("SML", sessions[^1], SumsClock(0).UtcNow, "IJR", [.. fund.Select(one => new SharedClose(one.Session, one.Close))], sessions,
            [new SharedStrategy(ImprovingRule.Name, "the live rule", 10, null, 9, null, "loop-rules-long-SML-20261201T000000Z", [Gathered(VerdictHalf.Long), Gathered(VerdictHalf.Recent)])]);

        using var store = new TemporaryStore();
        var file = Path.Combine(store.Root, "next-open.json");

        await SharedPicks.WriteAsync(file, picks, CancellationToken.None);

        var back = await SharedPicks.ReadAsync(file, CancellationToken.None);

        Assert.Equal(bought, back.Strategies[0].Halves[0].KnownTrades);
        Assert.Empty(SharedResults.Of(back, _ => { }).Faults);
        Assert.All(back.Strategies[0].Halves[0].Picks, pick => Assert.Equal((nextOpen, new DateOnly(2026, 1, pick.Ticker == "A" ? decided : 6)), (pick.AtTheNextOpen, pick.Decided)));
    }

    // Over the constructed store of two live rules the command keeps the picks, the results, the page and the trades under the data
    // root and writes no row of the store; walked again from the picks it kept, with no store to read, it comes out the same.
    [Fact]
    public async Task TheSharedAccountIsWorkedFromTheStoreAndAgainFromThePicksItKept()
    {
        using var store = TwoRulesStore();
        var said = new StringWriter();
        var tables = Query(store, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;").ToArray();

        string[] Counted() => [.. tables.Select(table => table + " " + Text(store, $"SELECT CAST(COUNT(*) AS TEXT) FROM \"{table}\";"))];

        var before = Counted();

        Assert.Equal(0, await new SharedAccountTest(SumsClock(0), store.DatabaseFile, store.Root, said).RunAsync("GSPC", again: false));
        Assert.Equal(before, Counted());
        Assert.Contains("every check agreeing", said.ToString(), StringComparison.Ordinal);

        var folder = Path.Combine(store.Root, SharedAccountTest.Folder, "GSPC");
        var picks = await SharedPicks.ReadAsync(Path.Combine(folder, SharedAccountTest.PicksFile), CancellationToken.None);

        Assert.Equal([SetupFamilies.Pullback, BreakoutRule.Name], picks.Strategies.Select(one => one.Family));
        Assert.All(picks.Strategies, one => Assert.True(one.Halves.Single(half => half.Half == VerdictHalf.Recent).KnownTrades > 0));
        Assert.All(picks.Strategies.SelectMany(one => one.Halves).SelectMany(half => half.Picks).Where(pick => pick.Bought is not null), pick => Assert.NotNull(pick.Order));

        // Each order's six-month rise is read off the store's closes before the session it bought on, the last of them against the
        // one 126 sessions before it, so nothing of the day it bought is in it.
        var bought = picks.Strategies.SelectMany(one => one.Halves).SelectMany(one => one.Picks).Where(pick => pick.Bought is not null).ToArray();

        Assert.Contains(bought, pick => pick.Rise is not null and not 0);
        Assert.All(bought, pick =>
        {
            decimal[] closes = [.. Query(store, $"SELECT close FROM bar WHERE ticker = '{pick.Ticker}' AND session_date < '{SumsText(pick.Bought!.Value)}' ORDER BY session_date DESC LIMIT 127;").Select(close => decimal.Parse(close, System.Globalization.CultureInfo.InvariantCulture))];

            Assert.Equal(closes.Length == 127 ? (double)((closes[0] / closes[126]) - 1m) : null, pick.Rise);
        });

        var page = await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.PageFile));
        var results = await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.ResultsFile));

        Assert.StartsWith("# One shared account: Large caps, S&P 500", page, StringComparison.Ordinal);
        Assert.Contains("Bounce in an uptrend", await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.TradesFile)), StringComparison.Ordinal);

        Assert.Equal(0, await new SharedAccountTest(SumsClock(0), Path.Combine(store.Root, "no-store.db"), store.Root, said).RunAsync("GSPC", again: true));
        Assert.Equal(results, await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.ResultsFile)));
        Assert.Equal(page, await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.PageFile)));

        // The four checks walked over the same picks write two files more, today's rule in each table at the account's own ending, and
        // no row; each order read from the store says what it could gain over what it could lose.
        Assert.Contains(bought, pick => pick.Reward is > 0);
        Assert.All(bought, pick => Assert.True(pick.Under is null or > 0 && pick.AtTheOpen));
        Assert.Equal(0, await new SharedAccountTest(SumsClock(0), Path.Combine(store.Root, "no-store.db"), store.Root, said).RunAsync("GSPC", again: true, checks: true));
        Assert.Equal(before, Counted());
        Assert.StartsWith("# Four trade checks on the shared account: Large caps, S&P 500", await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.ChecksPageFile)), StringComparison.Ordinal);
        Assert.Contains("\"Tables\"", await File.ReadAllTextAsync(Path.Combine(folder, SharedAccountTest.ChecksFile)), StringComparison.OrdinalIgnoreCase);

        // A ranking that is endless, which a strategy gives a stock it reads nothing of, is kept and read back as it was.
        var file = Path.Combine(folder, "endless.json");
        var half = picks.Strategies[0].Halves.Last();
        var endless = half.Picks[0] with { Order = double.NegativeInfinity, ThenBy = double.PositiveInfinity };

        await SharedPicks.WriteAsync(file, picks with { Strategies = [picks.Strategies[0] with { Halves = [half with { Picks = [endless] }] }] }, CancellationToken.None);

        var back = Assert.Single(Assert.Single(Assert.Single((await SharedPicks.ReadAsync(file, CancellationToken.None)).Strategies).Halves).Picks);

        Assert.Equal((endless.Ticker, endless.Order, endless.ThenBy), (back.Ticker, back.Order, back.ThenBy));

        // An index it has no picks of, and one that is none of the three, are refused.
        Assert.Equal(2, await new SharedAccountTest(SumsClock(0), store.DatabaseFile, store.Root, said).RunAsync("MID", again: true));
        Assert.Equal(2, await new SharedAccountTest(SumsClock(0), store.DatabaseFile, store.Root, said).RunAsync("NDX", again: false));
    }
}
