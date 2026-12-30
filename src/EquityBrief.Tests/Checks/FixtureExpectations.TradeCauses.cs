using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Why a paper trade lost money, worked by hand: each cause at its own limit and a step past it, the order they are told in, the close a
// fund is read through beside a trade, a trade that sold a part first, a reshuffle bought in parts, and which trades share an industry.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
public partial class FixtureExpectations
{
    // The ten sessions from 4 January.
    static readonly DateOnly[] CauseSessions = [.. Enumerable.Range(0, 10).Select(step => OrderNewsDays.Step(OrderReadNight, step))];

    // One price on each of the ten but those given, each with its open and its close.
    static Func<DateOnly, SessionPrices?> SteadyAt(decimal price, params (DateOnly On, decimal Open, decimal Close)[] but) => on =>
        !CauseSessions.Contains(on) ? null
        : but.Any(one => one.On == on) ? but.Where(one => one.On == on).Select(one => new SessionPrices(one.Open, one.Close, one.Close)).First()
        : new SessionPrices(price, price, price);

    // 100 shares bought at $100.00 at the open of the 5th, with a stop at $94.00 and a take-profit at $112.00, and sold on the 12th.
    static RunningTrade SoldOnTheTwelfth(decimal sale = 96m, decimal stop = 94m, decimal target = 112m, string family = SetupFamilies.Pullback, string index = "GSPC", string ticker = "AAA")
    {
        var stated = Stated(ticker, Jan(4), Jan(5), 100m, 100, 100 * sale, sold: Jan(12));

        return new RunningTrade(index, family, stated with { Trade = stated.Trade with { Stop = stop, Target = target } });
    }

    static RunningTrade StillOpen(decimal now, string family = SetupFamilies.Pullback, string index = "GSPC", string ticker = "AAA")
    {
        var stated = Stated(ticker, Jan(4), Jan(5), 100m, 100, 100 * now, open: true);

        return new RunningTrade(index, family, stated with { Trade = stated.Trade with { Stop = 94m, Target = 112m } });
    }

    // What stands beside such a trade with nothing to tell it by: its stock at $100.00 until it opened where the trade sold, a typical day
    // of $2.00, and its two funds where they were until the close of the 12th, a fifth lower, which a trade sold at that open was not
    // held to.
    static CauseSources NothingBeside(decimal sale = 96m) =>
        new(CauseSessions, SteadyAt(100m, (Jan(12), sale, 97m)), SteadyAt(500m, (Jan(12), 500m, 400m)), SteadyAt(50m, (Jan(12), 50m, 40m))) { TypicalDay = 2.0 };

    static readonly OrderMorning ReadThatMorning = new(Jan(5), Jan(4), new(2026, 12, 17), new(2027, 1, 5, 13, 31, 0, TimeSpan.Zero), true);

    static StoryRead ForecastCut(string company = "Alpha") =>
        new("cut", new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero), company + " cuts its forecast", "https://example.invalid/cut", "example.invalid", StoryRead.Bad);

    static OrderMorning ResultsDueIn(DateOnly on, int days) => ReadThatMorning with { Results = new NextResults(on), ResultsIn = days };

    static string CauseOf(CauseSources beside, RunningTrade? one = null) => TradeCauses.Of(one ?? SoldOnTheTwelfth(), beside).Cause;

    [Fact]
    public void ALosingTradeIsToldByEachCauseAtItsOwnLimitAndByTheNextOneStepPastIt()
    {
        var none = NothingBeside();
        var eighth = Jan(8);

        Assert.Equal(TradeCauses.Own, CauseOf(none));

        (string Cause, string At, string Past)[] told =
        [
            // Results due within 5 trading days of the buy.
            (TradeCauses.Results, CauseOf(none with { News = ResultsDueIn(Jan(12), 5) }), CauseOf(none with { News = ResultsDueIn(Jan(13), 6) })),

            // A bad story within its days, or one still waiting to be settled; not one past its days, one let go, an opinion or one unclear.
            (TradeCauses.News, CauseOf(none with { News = ReadThatMorning with { Bad = [ForecastCut()] } }), CauseOf(none with { News = ReadThatMorning with { Past = [ForecastCut()] } })),
            (TradeCauses.News, CauseOf(none with { News = ReadThatMorning with { Waiting = [ForecastCut()] } }), CauseOf(none with { News = ReadThatMorning with { LetGo = [ForecastCut()], Opinions = [ForecastCut()], Unclear = 1 } })),

            // Opened half a typical day under the price its order waited at, or under the night's close where it waited at none.
            (TradeCauses.Through, CauseOf(none with { OrderAt = 101m }), CauseOf(none with { OrderAt = 100.99m })),
            (TradeCauses.Through, CauseOf(none with { Stock = SteadyAt(100m, (Jan(4), 101m, 101m), (Jan(12), 96m, 97m)) }), CauseOf(none with { Stock = SteadyAt(100m, (Jan(4), 100.99m, 100.99m), (Jan(12), 96m, 97m)) })),

            // Opened a typical day down with its index's fund level, and with the fund a quarter of a per cent down itself.
            (TradeCauses.Fell, CauseOf(none with { OrderAt = 100m, Stock = SteadyAt(100m, (Jan(4), 102m, 102m), (Jan(12), 96m, 97m)) }), CauseOf(none with
            {
                OrderAt = 100m, Stock = SteadyAt(100m, (Jan(4), 102m, 102m), (Jan(12), 96m, 97m)), Fund = SteadyAt(500m, (Jan(5), 498.75m, 500m), (Jan(12), 500m, 400m)),
            })),

            // $5.99 to gain against $6.00 to lose, and $6.00 against $6.00.
            (TradeCauses.Reward, CauseOf(none, SoldOnTheTwelfth(target: 105.99m)), CauseOf(none, SoldOnTheTwelfth(target: 106m))),

            // A stop 99 cents under the price paid, and one a dollar under, half a typical day.
            (TradeCauses.Stop, CauseOf(none, SoldOnTheTwelfth(stop: 99.01m)), CauseOf(none, SoldOnTheTwelfth(stop: 99m))),

            // Down a typical day on the first session after results out in the evening, before an open, and the evening before it sold.
            (TradeCauses.Reported, CauseOf(none with { Reports = [(Jan(7), "after")], Stock = SteadyAt(100m, (eighth, 100m, 98m), (Jan(12), 96m, 97m)) }), CauseOf(none with { Reports = [(Jan(7), "after")], Stock = SteadyAt(100m, (eighth, 100m, 98.01m), (Jan(12), 96m, 97m)) })),
            (TradeCauses.Reported, CauseOf(none with { Reports = [(eighth, "before")], Stock = SteadyAt(100m, (eighth, 100m, 98m), (Jan(12), 96m, 97m)) }), CauseOf(none with { Reports = [(eighth, "after")], Stock = SteadyAt(100m, (eighth, 100m, 98m), (Jan(12), 96m, 97m)) })),
            (TradeCauses.Reported, CauseOf(none with { Reports = [(Jan(11), "after")] }), CauseOf(none with { Reports = [(Jan(12), "after"), (Jan(5), "before")] })),

            // Its index's fund down 2%, half of its own 4%, and a cent less; then its sector's the same way.
            (TradeCauses.Market, CauseOf(none with { Fund = SteadyAt(500m, (Jan(11), 500m, 490m)) }), CauseOf(none with { Fund = SteadyAt(500m, (Jan(11), 500m, 490.01m)) })),
            (TradeCauses.Sector, CauseOf(none with { SectorFund = SteadyAt(50m, (Jan(11), 50m, 49m)) }), CauseOf(none with { SectorFund = SteadyAt(50m, (Jan(11), 50m, 49.01m)) })),
        ];

        Assert.Equal(told.Select(one => one.Cause + ", then own"), told.Select(one => one.At + ", then " + one.Past));

        // Every cause of both lists stands above but the last, which is what is left.
        Assert.Equal(TradeCauses.BeforeTheBuy.Concat(TradeCauses.AfterTheBuy).SkipLast(1), told.Select(one => one.Cause).Distinct());
    }

    // A trade every cause fits, told by each in turn as the one before it is taken away; and what is known against it is every one that
    // still fits.
    [Fact]
    public void ATradeSeveralCausesFitStandsUnderTheFirstOfThemInTheirOrder()
    {
        var beside = NothingBeside() with
        {
            News = ResultsDueIn(Jan(12), 5) with { Bad = [ForecastCut()] },
            OrderAt = 101m,
            Stock = SteadyAt(100m, (Jan(4), 102m, 102m), (Jan(8), 100m, 98m), (Jan(12), 96m, 97m)),
            Reports = [(Jan(7), "after")],
            Fund = SteadyAt(500m, (Jan(11), 500m, 490m)),
            SectorFund = SteadyAt(50m, (Jan(11), 50m, 49m)),
        };
        var trade = SoldOnTheTwelfth(stop: 99.50m, target: 100.25m);
        var told = new List<string>();
        var known = new List<int>();

        void Tell()
        {
            var one = TradeCauses.Of(trade, beside);

            told.Add(one.Cause);
            known.Add(one.Known.Count);
            Assert.Equal(TradeCauses.BeforeTheBuy.Skip(told.Count - 1), one.Known);
        }

        Tell();
        beside = beside with { News = ReadThatMorning with { Bad = [ForecastCut()] } };
        Tell();
        beside = beside with { News = ReadThatMorning };
        Tell();
        beside = beside with { OrderAt = 100m };
        Tell();
        beside = beside with { Stock = SteadyAt(100m, (Jan(8), 100m, 98m), (Jan(12), 96m, 97m)) };
        Tell();
        trade = SoldOnTheTwelfth(stop: 99.50m);
        Tell();
        trade = SoldOnTheTwelfth();
        Tell();
        beside = beside with { Reports = [] };
        Tell();
        beside = beside with { Fund = SteadyAt(500m) };
        Tell();
        beside = beside with { SectorFund = SteadyAt(50m) };
        Tell();

        Assert.Equal(TradeCauses.BeforeTheBuy.Concat(TradeCauses.AfterTheBuy), told);
        Assert.Equal([6, 5, 4, 3, 2, 1, 0, 0, 0, 0], known);
    }

    // A trade that made money, or gave back what it cost, has no fall to explain: what was known before its buy tells it, and nothing after.
    [Fact]
    public void ATradeThatStandsUpIsToldByWhatWasKnownBeforeItsBuyAlone()
    {
        var fell = NothingBeside() with { Reports = [(Jan(11), "after")], Fund = SteadyAt(500m, (Jan(11), 500m, 400m)), SectorFund = SteadyAt(50m, (Jan(11), 50m, 40m)) };

        Assert.Equal(TradeCauses.Nothing, CauseOf(fell, SoldOnTheTwelfth(sale: 104m)));
        Assert.Equal(TradeCauses.Nothing, CauseOf(fell, SoldOnTheTwelfth(sale: 100m)));
        Assert.Equal(TradeCauses.News, CauseOf(fell with { News = ReadThatMorning with { Bad = [ForecastCut()] } }, SoldOnTheTwelfth(sale: 104m)));
        Assert.Equal(TradeCauses.Reported, CauseOf(fell));
    }

    // A strategy that sells at the next open is held to the close before it and a book that sells at a close to that close; one still open
    // is held to the last. The fund stands at $500.00, $495.00 on the 11th, $490.00 on the 12th and $480.00 on the 15th.
    // see: One function states how an account sells and every page states an exit by it
    [Fact]
    public void AFundIsReadBesideATradeThroughTheLastCloseTheTradeWasHeldTo()
    {
        var beside = NothingBeside() with { Fund = SteadyAt(500m, (Jan(11), 500m, 495m), (Jan(12), 495m, 490m), (Jan(15), 490m, 480m)) };

        (double Moved, decimal Money) Fund(RunningTrade one)
        {
            var told = TradeCauses.Of(one, beside);

            return (Math.Round(told.FundMoved!.Value, 6), told.InTheFund!.Value);
        }

        Assert.Equal((-0.01, -100m), Fund(SoldOnTheTwelfth()));
        Assert.Equal((-0.02, -200m), Fund(SoldOnTheTwelfth(family: QualityRule.Name)));
        Assert.Equal((-0.02, -200m), Fund(SoldOnTheTwelfth(family: HeavyweightRule.Name)));
        Assert.Equal((-0.01, -100m), Fund(SoldOnTheTwelfth(family: ImprovingRule.Name)));

        // Fundamentals sold at the close that decided it until its orders were listed on 31 December.
        var before = SoldOnTheTwelfth(family: ImprovingRule.Name);

        Assert.Equal((-0.02, -200m), Fund(before with { Stated = before.Stated with { Trade = before.Stated.Trade with { Listed = new DateOnly(2026, 12, 30) } } }));
        Assert.Equal((-0.04, -400m), Fund(StillOpen(97m)));

        // Sold in the session at a price that was not its open, a price strategy's trade was held through it.
        Assert.Equal((-0.02, -200m), Fund(SoldOnTheTwelfth(sale: 95.50m)));

        // A close the store does not hold leaves the fund unread, and no sum is made of it.
        var unread = TradeCauses.Of(SoldOnTheTwelfth(), beside with { Fund = on => on == Jan(4) ? null : beside.Fund(on) });

        Assert.Null(unread.FundMoved);
        Assert.Null(unread.InTheFund);
        Assert.Equal(TradeCauses.Own, unread.Cause);
        Assert.Null(TradeTally.Of([unread, TradeCauses.Of(StillOpen(97m), beside)]).InTheFund);
    }

    // Half sold at $103.00 on the 8th and the rest at the open of the 12th at $90.00, $96.50 for the whole: the rest's own price says which
    // close it was held to and how far it fell on the results of the evening before.
    [Fact]
    public void ATradeThatSoldAPartFirstIsReadAtThePriceItsRestSoldAt()
    {
        var whole = SoldOnTheTwelfth(sale: 96.50m);
        var halved = whole with { Stated = whole.Stated with { Trade = whole.Trade with { Parts = [new PartSale(Jan(8), 103m, 0.5m, false)], RestSale = 90m } } };
        var beside = NothingBeside(sale: 90m);
        var told = TradeCauses.Of(halved, beside);
        var reported = TradeCauses.Of(halved, beside with { Reports = [(Jan(11), "after")] });

        Assert.Equal(0.0, told.FundMoved);
        Assert.Equal(TradeCauses.Own, told.Cause);
        Assert.Equal(-0.035, told.Moved!.Value, 9);
        Assert.Equal(-5.0, Assert.Single(reported.Reported).Moved);
        Assert.Equal(TradeCauses.Reported, reported.Cause);
    }

    // Its stop raised to the price it paid once a part had sold, and no take-profit left on the rest: it is read at the $94.00 and the
    // $104.00 it was bought with, $4.00 to gain against $6.00, and never as a stop too close.
    [Fact]
    public void ATradeWhoseStopWasRaisedIsReadAtTheStopAndTheTakeProfitItWasBoughtWith()
    {
        var whole = SoldOnTheTwelfth(stop: 100m);
        var raised = whole with { FirstTarget = 104m, Stated = whole.Stated with { Trade = whole.Trade with { FirstStop = 94m, Target = null } } };
        var told = TradeCauses.Of(raised, NothingBeside());

        Assert.Equal([TradeCauses.Reward], told.Known);
        Assert.Equal((94m, 104m, 3.0), (told.StopAt, told.TargetAt, told.StopMoves));
        Assert.Equal(4.0 / 6.0, told.Reward!.Value, 9);
    }

    // The 21 sessions from 4 January a reshuffle in four parts is bought over, and four trades of $10,000 bought at $100.00 on the 5th: one
    // open at $90.00, one the same whose shares cost 20 cents each to trade, one sold at $110.00 on the thirteenth session after its buy,
    // and one sold there on the tenth.
    // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
    [Fact]
    public void AReshuffleBoughtInPartsPutsTheSameMoneyInAWeekApartAndSellsEachWhereTheTradeSold()
    {
        DateOnly[] sessions = [.. Enumerable.Range(0, 21).Select(step => OrderNewsDays.Step(OrderReadNight, step))];
        var (second, third, fourth) = (sessions[6], sessions[11], sessions[16]);

        Assert.Equal((Jan(12), Jan(20), Jan(27)), (second, third, fourth));

        static CausedTrade Caused(StatementTrade stated, string family) => new(new RunningTrade("GSPC", family, stated), [], TradeCauses.Own);

        var open = Caused(Stated("OPN", Jan(4), Jan(5), 100m, 100, 9_000m, open: true), QualityRule.Name);
        var costed = Caused(open.Stated with { Trade = open.Trade with { Ticker = "CST", RoundTrip = 0.20m }, Cost = 10_010m }, HeavyweightRule.Name);
        var sold = Caused(Stated("SLD", Jan(4), Jan(5), 100m, 100, 11_000m, sold: sessions[14]), QualityRule.Name);
        var sooner = Caused(sold.Stated with { Trade = sold.Trade with { Ticker = "SNR", Ended = third } }, QualityRule.Name);

        // A stock's opens on the three later days. SLD's first is $98.00 as the store holds it, a dividend paid since taken off, and
        // $100.00 as it traded; its last is a price nobody pays.
        SessionPrices? Opens(CausedTrade one, DateOnly on) => (one.Trade.Ticker is "OPN" or "CST", on) switch
        {
            (true, _) when on == second => new SessionPrices(80m, 80m, 80m),
            (true, _) when on == third => new SessionPrices(120m, 120m, 120m),
            (true, _) when on == fourth => new SessionPrices(90m, 90m, 90m),
            (false, _) when on == second => new SessionPrices(98m, 98m, 100m),
            (false, _) when on == third => new SessionPrices(125m, 125m, 125m),
            (false, _) when on == fourth => new SessionPrices(1m, 1m, 1m),
            _ => throw new InvalidOperationException("no part is bought on " + Day(on)),
        };

        decimal In(CausedTrade one, int parts) => Math.Round(WhyTradesLost.InParts(one, parts, sessions, Opens), 2);

        // Down $1,000 bought whole. Halves: $5,000 down a tenth and $5,000 at $80.00 up an eighth. Quarters: -$250, +$312.50, -$625 at
        // $120.00 and nothing at $90.00.
        Assert.Equal((-1_000m, 125m, -562.50m), (open.Result, In(open, 2), In(open, 4)));

        // The same, each part charged its share of what the trade had paid to trade so far, $10 in all.
        Assert.Equal((-1_010m, 115m, -572.50m), (costed.Result, In(costed, 2), In(costed, 4)));

        // Up $1,000 whole. Quarters: $250, $250 at $100.00, -$300 at $125.00, and none bought once it had sold.
        Assert.Equal((1_000m, 1_000m, 200m), (sold.Result, In(sold, 2), In(sold, 4)));

        // Sold on the third part's own day, it buys none that day.
        Assert.Equal(500m, In(sooner, 4));

        // Each strategy's on its index together, those down and those up apart, and a strategy with no reshuffle in none.
        var each = WhyTradesLost.InParts([open, sold, sooner, costed, open with { Bought = open.Bought with { Family = SetupFamilies.Pullback } }], sessions, Opens);

        Assert.Equal(
            [("quality", 2, 1_125m, 0m), ("quality", 4, 437.50m, -1_300m), ("heavyweight", 2, 1_125m, 0m), ("heavyweight", 4, 437.50m, 0m)],
            each.SelectMany(one => one.InParts.Select(change => (one.Family, change.Parts, Math.Round(change.Losing, 2), Math.Round(change.Winning, 2)))));

        // A day whose price the store does not hold buys no part.
        Assert.Equal(-500m, WhyTradesLost.InParts(open, 2, sessions, (_, _) => null));

        // A dollar a share paid between the second part's day and the third's: $100 on the whole hundred shares. The first half's 50
        // shares are paid $50 and the second's 62.5 at $80.00 $62.50; the first quarter's 25 $25, the second's 31.25 $31.25, and the
        // two after it none.
        // see: Paper trades count their dividends as the funds do
        var paid = Caused(open.Stated with { Dividends = 100m, Trade = open.Trade with { Dividends = [new TradeDividend(sessions[8], 1m)] } }, QualityRule.Name);

        Assert.Equal((-900m, 237.50m, -506.25m), (paid.Result, In(paid, 2), In(paid, 4)));
    }

    // The S&P 500's Bounce holds two, AAA whose plan waited at $101.00 and takes profit at $116.00, twice its $8.00 at risk over its
    // $100.00, and BBB whose own row says it waited at $99.00. A variant of it kept on paper holds VAR, and AAA under a plan of its own;
    // and Breakout's account has not been walked.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public void TheReportReadsTheRunningRulesOwnTradesWithThePricesTheirPlansStatedAndNoVariantsBesideThem()
    {
        static PaperTrade Bought(string ticker) => Stated(ticker, Jan(4), Jan(5), 100m, 100, 10_000m, open: true).Trade;

        static PaperAccountView View(string standing, string family, params PaperTrade[] trades) =>
            new(standing + "-" + family, family, standing, standing, "words", "not tested", null, "risks", [],
                trades.Length == 0 ? null : new PaperWalk([(Jan(4), 100_000m), (Jan(5), 100_000m)], [.. trades.Select(trade => new PaperTaken(trade, 100, null))], trades.Length, 0, 0, null, null, null, null, null, []),
                trades.Length, 0, null, Jan(4));

        static PlannedTradeRow Planned(string owner, double level) =>
            new(owner, "GSPC", SetupFamilies.Pullback, "AAA", Jan(4), 1, 102m, 94m, null, null, 63,
                new PlanOrder("constructed", PlanPoints.Average, level, 10, PlanPoints.TypicalStop(4), 94, null, 2.0, null, [], null, null, 63) { TakeProfit = 2 },
                Jan(5), 100m, false, null, null, null);

        var worked = new PaperWorked(
            new PaperSources([], [Planned("a variant of Bounce in an uptrend", 90), Planned("the live Bounce in an uptrend on the S&P 500", 101)], [], [], null),
            [],
            [
                View(PaperAccountView.Variant, SetupFamilies.Pullback, Bought("VAR"), Bought("AAA")),
                View(PaperAccountView.Live, BreakoutRule.Name),
                View(PaperAccountView.Live, SetupFamilies.Pullback, Bought("AAA"), Bought("BBB") with { OrderPrice = 99m }),
            ],
            new Dictionary<(string, DateOnly), decimal> { [("AAA", Jan(5))] = 100m, [("BBB", Jan(5))] = 100m, [("VAR", Jan(5))] = 100m },
            new Dictionary<DateOnly, decimal>(),
            [Jan(4), Jan(5)],
            new Dictionary<string, PaperStockRow>(StringComparer.Ordinal));

        Assert.Equal(
            [("Bounce in an uptrend on the S&P 500|AAA|2027-01-04", 101m, 116m), ("Bounce in an uptrend on the S&P 500|BBB|2027-01-04", 99m, null)],
            WhyTradesLost.Running("GSPC", worked, AccountSettings.Example).Select(one => (one.Key, one.OrderAt, one.FirstTarget)));
    }

    // Two trades stand beside each other where one account held two stocks of one industry on some day; the words each is called by are
    // what every count and every sum is taken by.
    [Fact]
    public void TradesShareAnIndustryWhereOneAccountHeldTwoOfItsStocksAtOnce()
    {
        static CausedTrade Of(string ticker, DateOnly bought, DateOnly? sold, string? industry = "Banks", string family = QualityRule.Name, string index = "GSPC", decimal worth = 9_000m) =>
            new(new RunningTrade(index, family, Stated(ticker, Jan(4), bought, 100m, 100, worth, open: sold is null, sold: sold)), [], TradeCauses.Own) { Industry = industry };

        var one = Of("AAA", Jan(5), Jan(8));

        Assert.True(WhyTradesLost.IsBeside(one, Of("BBB", Jan(7), null)));
        Assert.True(WhyTradesLost.IsBeside(Of("BBB", Jan(7), null), one));
        Assert.False(WhyTradesLost.IsBeside(one, Of("BBB", Jan(8), null)));
        Assert.False(WhyTradesLost.IsBeside(Of("BBB", Jan(8), null), one));
        Assert.False(WhyTradesLost.IsBeside(one, Of("BBB", Jan(7), null, "Software")));
        Assert.False(WhyTradesLost.IsBeside(one with { Industry = null }, Of("BBB", Jan(7), null, industry: null)));
        Assert.False(WhyTradesLost.IsBeside(one, Of("BBB", Jan(7), null, family: HeavyweightRule.Name)));
        Assert.False(WhyTradesLost.IsBeside(one, Of("BBB", Jan(7), null, index: "MID")));
        Assert.False(WhyTradesLost.IsBeside(one, Of("AAA", Jan(7), null)));

        var caused = TradesCaused.Of(
            [
                one with { Known = [TradeCauses.News, TradeCauses.Reward], Cause = TradeCauses.News },
                Of("BBB", Jan(7), null, worth: 10_200m) with { Cause = TradeCauses.Nothing },
                Of("CCC", Jan(8), null, family: SetupFamilies.Pullback, index: "MID"),
            ],
            CauseSessions,
            (_, _) => null);

        Assert.Equal(
            ["GSPC quality sold down news known reshuffle shared less", "GSPC quality open up nothing unknown reshuffle shared", "MID pullback open down own unknown"],
            caused.Trades.Select(trade => string.Join(' ', trade.Words)));
        Assert.Equal(
            [(3, -1_800m), (2, -800m), (1, 200m), (1, -1_000m), (0, 0m)],
            new[] { string.Empty, "quality", "open up", "less", "less open" }.Select(words => (caused.Tally(words).Count, caused.Tally(words).Together)));
    }
}
