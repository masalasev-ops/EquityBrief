using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.SharedAccounts;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the four checks of a trade put to a shared account, each worked by hand on made-up trades at its edges: the
// least a trade must gain over what it could lose, the most an open may stand under its order's price, the most of the account one
// industry may hold, and a monthly holding bought in parts a week apart. Then the tables of an index made up by hand.
// see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public partial class FixtureExpectations
{
    static SharedWalk Checked(SharedChecks checks, params SharedOrder[] orders) => SharedAccount.Walk(SharedWhole, orders, SharedWeek, (_, _) => null, SharedCash.Turns, checks: checks);

    const string Bought = "bought";

    static string[] SkippedOf(SharedWalk walk) => [.. walk.Orders.OrderBy(one => one.Order.Trade.Ticker, StringComparer.Ordinal).Select(one => one.Skipped ?? Bought)];

    // Asked for at least as much to gain as to lose, 0.99 is refused, 1 is bought and so is one that names no take-profit. Asked for
    // no more than half a typical day under the order's price, 0.51 is refused and 0.5 and none under it are bought. What is refused
    // spends no cash: the account takes one stock whole, and the order after the refused one has it.
    [Fact]
    public void ATradeGainingTooLittleOrOpeningTooFarUnderIsRefusedPastItsEdgeAloneAndSpendsNothing()
    {
        Assert.Equal(
            [SharedChecks.GainsTooLittle, Bought, Bought],
            SkippedOf(Checked(new SharedChecks(LeastReward: 1), ByPlaces("A", 0, 1, 3) with { Reward = 0.99 }, ByPlaces("B", 0, 1, 3) with { Reward = 1 }, ByPlaces("C", 0, 1, 3))));
        Assert.Equal(
            [SharedChecks.OpenedTooLow, Bought, Bought],
            SkippedOf(Checked(new SharedChecks(MostUnder: 0.5), ByPlaces("A", 0, 1, 3) with { Under = 0.51 }, ByPlaces("B", 0, 1, 3) with { Under = 0.5 }, ByPlaces("C", 0, 1, 3))));

        SharedOrder[] whole = [ByPlaces("FIRST", 0, 1, 1, order: 2) with { Reward = 0.5, Under = 3 }, ByPlaces("NEXT", 0, 1, 1, order: 1) with { Reward = 2 }];

        Assert.Equal(["FIRST"], SharedBoughtBy(Checked(new SharedChecks(), whole)));
        Assert.Equal(["NEXT"], SharedBoughtBy(Checked(new SharedChecks(LeastReward: 1), whole)));
        Assert.Equal(["NEXT"], SharedBoughtBy(Checked(new SharedChecks(MostUnder: 2), whole)));
    }

    // Each order takes a tenth of $100,000, 100 shares at $100. At most two tenths in one industry buys two banks to the dollar and
    // refuses the third, a stock of another industry and one with none stored are bought, a bank sold at Tuesday's open makes room
    // that day, and one that left the banks on Tuesday counts among them no longer.
    [Fact]
    public void ABuyThatWouldTakeOneIndustryPastItsShareIsRefusedAndEachStockCountsWhereItStoodThatDay()
    {
        var banks = new Dictionary<string, IReadOnlyList<IndustryFrom>>(StringComparer.Ordinal);

        foreach (var ticker in new[] { "A", "B", "C", "D", "MOVED" })
        {
            banks[ticker] = [new IndustryFrom(new DateOnly(2020, 1, 1), "Banks")];
        }

        banks["E"] = [new IndustryFrom(new DateOnly(2020, 1, 1), "Software")];

        var checks = new SharedChecks(MostInOneIndustry: 0.2m) { IndustryOn = (ticker, day) => banks.TryGetValue(ticker, out var stood) ? IndustryAsItStood.On(stood, day) : null };
        SharedOrder[] orders =
        [
            ByPlaces("A", 0, 1, 10, ends: 2, sale: 100m, order: 9, sellsAtTheClose: false),
            ByPlaces("B", 0, 1, 10, order: 8),
            ByPlaces("C", 0, 1, 10, order: 7),
            ByPlaces("E", 0, 1, 10, order: 6),
            ByPlaces("NONE", 0, 1, 10, order: 5),
            ByPlaces("D", 0, 2, 10),
        ];

        Assert.Equal([Bought, Bought, SharedChecks.IndustryFull, Bought, Bought, Bought], SkippedOf(Checked(checks, orders)));

        // B, D and MOVED on three days: with all three banks the last is refused, and with B gone to software on Tuesday it is bought.
        SharedOrder[] three = [ByPlaces("B", 0, 1, 10), ByPlaces("D", 0, 2, 10), ByPlaces("MOVED", 0, 3, 10)];

        Assert.Equal([Bought, Bought, SharedChecks.IndustryFull], SkippedOf(Checked(checks, three)));

        banks["B"] = [new IndustryFrom(new DateOnly(2020, 1, 1), "Banks"), new IndustryFrom(SharedDayOf(2), "Software")];

        Assert.Equal([Bought, Bought, Bought], SkippedOf(Checked(checks, three)));
    }

    // A tenth of $100,000 in two parts is 50 shares at $100 on Monday and, the account worth the same, 50 on Wednesday, both held
    // together; another strategy's order for the stock is refused while either is held.
    [Fact]
    public void AHoldingInTwoPartsBuysHalfItsSizeEachTimeAndHoldsBothTogether()
    {
        static SharedOrder Part(int buys) => ByPlaces("PART", 4, buys, 10) with { Parts = 2, ChosenOn = new DateOnly(2027, 1, 1) };

        var walk = Checked(new SharedChecks(), Part(1), Part(3), ByPlaces("PART", 0, 4, 10));

        Assert.Equal([(SharedDayOf(1), 50L), (SharedDayOf(3), 50L)], walk.Bought.Select(one => (one.Order.Trade.Bought, one.Shares)));
        Assert.Equal(PaperAccount.HeldAlready, Assert.Single(walk.Orders, one => one.Order.Strategy == 0).Skipped);

        // Another strategy's holding of it chosen the same night, bought in parts too, is no part of this one.
        Assert.Equal(PaperAccount.HeldAlready, Assert.Single(Checked(new SharedChecks(), Part(1), ByPlaces("PART", 0, 3, 10) with { Parts = 2, ChosenOn = new DateOnly(2027, 1, 1) }).Orders, one => one.Skipped is not null).Skipped);

        // The same stock chosen again another month while the first is held is no part of it.
        Assert.Equal(PaperAccount.HeldAlready, Assert.Single(Checked(new SharedChecks(), Part(1), Part(3) with { ChosenOn = new DateOnly(2027, 1, 2) }).Orders, one => one.Skipped is not null).Skipped);
    }

    // A plan stopped a typical day of $2 under its price and taking profit at $106: from $100 it gains three times what it loses, and
    // from $103 it gains $3 against $2. Its open at $99 stands half a typical day of $2 under $100; at $100 it stands nowhere under
    // it; and bought at its own price during the day it is no open. An order naming no price is read against its night's close.
    [Fact]
    public void WhatATradeGainsAndHowFarItOpenedUnderAreReadFromThePriceItPaid()
    {
        var order = new PlanOrder("a made-up plan", PlanPoints.NextOpen, 100, 5, PlanPoints.TypicalStop(1), 90, null, 2, 106, [], null, null, 20);

        Assert.Equal(3, VerdictWalks.RewardAt(order, 100));
        Assert.Equal(1.5, VerdictWalks.RewardAt(order, 103));
        Assert.Null(VerdictWalks.RewardAt(order with { Target = null }, 100));

        var series = BookStock([(100, 101, 99, 100)]).Tape.Series![0].Value;

        Assert.Equal(2, series.Atr[BookOrderNight]);
        Assert.Equal(0.5, VerdictWalks.UnderAt(order, series, BookOrderNight, 99, true));
        Assert.Null(VerdictWalks.UnderAt(order, series, BookOrderNight, 100, true));
        Assert.Null(VerdictWalks.UnderAt(order, series, BookOrderNight, 99, false));
        Assert.Equal(1, VerdictWalks.UnderAt(order with { Level = 104 }, series, BookOrderNight, 102, true));
        Assert.Equal(0.5, VerdictWalks.UnderAt(order with { Level = null }, series, BookOrderNight, 99, true));
    }

    // A monthly holding chosen at $100, where a typical day is $2. Opened at $97 it bought a day and a half under its night's close:
    // Sector heavyweights, stopped at $94 and taking profit at $112 from that close, gains $15 against $3, and Quality places both
    // from what it paid, $12 against $6. Ordered again five sessions on, at $104, it buys at the $105 open with its stop and its
    // take-profit of its own. Sold by then, or gone from the strategy, that part buys nothing, and past the last night stored it waits.
    [Fact]
    public void AMonthlyHoldingsLaterPartIsAnOrderOfItsOwnFiveSessionsOnAndNoneOnceTheStockWasSold()
    {
        static (double, double, double, double) At(double price) => (price, price, price, price);

        (double, double, double, double)[] rising = [At(97), At(98), At(99), At(100), At(104), At(105), At(106)];
        var first = BookHeld(HeavyweightRule.Name, SoldWhole, rising);

        Assert.Equal((5.0, 1.5), (Math.Round(first.Reward!.Value, 9), Math.Round(first.Under!.Value, 9)));
        Assert.Equal(2, Math.Round(BookHeld(QualityRule.Name, SoldWhole, rising).Reward!.Value, 9));
        Assert.Null(BookHeld(QualityRule.Name, SoldWhole, [At(100.5)]).Under);

        var part = first.WeeksLater!(1);

        Assert.Equal((BookOrderNight + 5, BookOrderNight + 6, 105.0), (part.Night, part.Bought!.Value.Session, Math.Round(part.Bought.Value.Price, 9)));
        Assert.Equal(BookFills.NightToCome, first.WeeksLater!(2).NotBought);

        // Sold at $94 on the fifth night after its own, under its stop, the part ordered that night buys nothing; on the sixth it does.
        Assert.Equal(BookFills.GoneBefore, BookHeld(HeavyweightRule.Name, SoldWhole, [At(97), At(98), At(98), At(98), At(93), At(97), At(97)]).WeeksLater!(1).NotBought);
        Assert.Null(BookHeld(HeavyweightRule.Name, SoldWhole, [At(97), At(98), At(98), At(98), At(98), At(98), At(93)]).WeeksLater!(1).NotBought);
        Assert.Equal(BookFills.GoneBefore, BookHeld(HeavyweightRule.Name, SoldWhole, rising, own: (5, "dropped")).WeeksLater!(1).NotBought);

        // A first part that opened over its range on both days bought nothing. The week's part is ordered where the strategy still has the
        // stock, and not where it let the stock go on the third day.
        (double, double, double, double)[] over = [At(105), At(105), At(105), At(105), At(105), At(105), At(105)];

        Assert.NotNull(BookHeld(HeavyweightRule.Name, SoldWhole, over).NotBought);
        Assert.Null(BookHeld(HeavyweightRule.Name, SoldWhole, over).WeeksLater!(1).NotBought);
        Assert.Equal(BookFills.GoneBefore, BookHeld(HeavyweightRule.Name, SoldWhole, over, own: (3, "dropped")).WeeksLater!(1).NotBought);
    }

    // The part ordered on the fifth night buys at $100 and sells on the seventh day at $113, over its take-profit of $112: 13% less
    // its costs, against what its benchmark made between those two days, and never the first part's result or lead. Kept with the
    // picks, each of the three weeks after stands on its own night.
    [Fact]
    public void ALaterPartIsKeptWithItsOwnNightItsOwnResultAndItsOwnBenchmark()
    {
        (double, double, double, double) still = (100, 101, 99, 100);
        var (tape, own) = BookStock([still, still, still, still, still, still, (113, 114, 112, 113), still, still, still, still, still, still, still, still, still, still]);
        var trade = own with { Result = 0.5, Cut = 0.2 };
        var fill = new BookFills(tape, HeavyweightRule.Name, SoldWhole, (_, _, _) => null, _ => 0.001, cut: (_, night, end) => (night / 1000d) + (end / 1_000_000d)).Of(trade);
        var pick = VerdictWalks.BookPick(HeavyweightRule.Name, tape, trade, fill, 10, []);
        var part = pick.WeeksLater!(1);
        var benchmark = ((BookOrderNight + 5) / 1000d) + ((BookOrderNight + 7) / 1_000_000d);

        Assert.Equal((0.5, 0.2, 0.3), (pick.Result, pick.Benchmark, pick.Edge));
        Assert.Equal((tape.Calendar[BookOrderNight], tape.Calendar[BookOrderNight + 5]), (pick.Listed, part.Listed));
        Assert.Equal((tape.Calendar[BookOrderNight + 6], tape.Calendar[BookOrderNight + 7]), (part.Bought!.Value, part.Sold!.Value));
        Assert.Equal(0.129, part.Result!.Value, 9);
        Assert.Equal(benchmark, part.Benchmark!.Value, 9);
        Assert.Equal(0.129 - benchmark, part.Edge!.Value, 9);

        var kept = SharedGather.PickOf(pick with { Reward = 2.5, Under = 0.75 }, 1, null, SharedGather.LaterWeeks);

        Assert.Equal((2.5, 0.75), (kept.Reward, kept.Under));
        Assert.Equal([tape.Calendar[BookOrderNight + 5], tape.Calendar[BookOrderNight + 10], tape.Calendar[BookOrderNight + 15]], kept.Later!.Select(one => one.Listed));
        Assert.Null(SharedGather.PickOf(pick, 1, null).Later);
        Assert.Equal([HeavyweightRule.Name, QualityRule.Name], SharedPicks.Turns.Where(SharedGather.Reshuffles).Order(StringComparer.Ordinal));
    }

    static readonly DateOnly[] EarlyWeek = [.. Enumerable.Range(8, 5).Select(day => new DateOnly(2018, 1, day))];

    static readonly DateOnly[] LateWeek = [.. Enumerable.Range(7, 5).Select(day => new DateOnly(2019, 1, day))];

    // A made-up index of two strategies. Strong earnings buys on Monday at $100 with a stop at $90, 100 shares of each, and sells on
    // Wednesday; Quality holds a tenth of the account in one stock from Monday at $100 to Friday at $90, and a week's later part of it
    // buys on Wednesday at $80.
    static SharedPicks CheckedPicks()
    {
        static SharedPick Priced(DateOnly[] week, string ticker, decimal sale, double order, double? reward, double? under) =>
            new(ticker, week[0].AddDays(-3), week[0], 100m, 90m, week[2], sale, 1, null, true, null, order, null, null, null, null, []) { Reward = reward, Under = under };

        static SharedPick Held(string ticker, int on, decimal buy) =>
            new(ticker, on == 0 ? LateWeek[0].AddDays(-3) : LateWeek[on - 1], LateWeek[on], buy, null, LateWeek[4], 90m, 1, 10, true, null, 1, null, null, null, null, []);

        static SharedHalf Half(string name, DateOnly[] week, params SharedPick[] picks) => new(name, null, week, picks, new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null);

        // A winner of Strong earnings carries a later part it never buys, since its strategy buys nothing in parts, and the stock that grew
        // bought at its own price during the day.
        var won = Priced(LateWeek, "WON", 110m, 2, 0.9, null);
        var never = won with { Listed = LateWeek[2], Bought = LateWeek[3], Ended = LateWeek[4], Sale = 90m };
        var none = Held("QQQ", 0, 100m) with { Bought = null, Buy = null, NoTrade = "gone" };

        return new SharedPicks("SML", LateWeek[^1], SumsClock(0).UtcNow, "IJR", [.. new[] { EarlyWeek[0].AddDays(-3) }.Concat(EarlyWeek).Append(LateWeek[0].AddDays(-3)).Concat(LateWeek).Select(day => new SharedClose(day, 100m))], [.. EarlyWeek, .. LateWeek],
        [
            new SharedStrategy(DriftRule.Name, "the live rule", 20, null, 0, null, null,
            [
                Half(VerdictHalf.Long, EarlyWeek, Priced(EarlyWeek, "LOST", 95m, 2, 0.9, null), Priced(EarlyWeek, "WON", 110m, 1, 1.2, 0.6)),
                Half(VerdictHalf.Recent, LateWeek, Priced(LateWeek, "LOST", 95m, 3, 0.8, 0.6), won with { Later = [never, never, never] }, Priced(LateWeek, "GREW", 110m, 1, 3, null) with { AtTheOpen = false }),
            ]),
            new SharedStrategy(QualityRule.Name, "the live rule", 20, null, 0, null, null,
            [
                Half(VerdictHalf.Long, EarlyWeek),
                Half(VerdictHalf.Recent, LateWeek, Held("QQQ", 0, 100m) with { Later = [Held("QQQ", 2, 80m), none, none] }),
            ]),
        ])
        {
            Industries = new Dictionary<string, IReadOnlyList<IndustryFrom>>(StringComparer.Ordinal)
            {
                ["LOST"] = [new IndustryFrom(new DateOnly(2010, 1, 1), "Banks")],
                ["WON"] = [new IndustryFrom(new DateOnly(2010, 1, 1), "BANKS")],
                ["GREW"] = [new IndustryFrom(new DateOnly(2010, 1, 1), "Banks"), new IndustryFrom(new DateOnly(2019, 1, 1), "Software")],
            },
        };
    }

    // Today's rule ends the early week at $100,500, $500 lost and $1,000 made, and the late one at $100,500: $500 lost, $2,000 made
    // and $1,000 lost on Quality's stock.
    [Fact]
    public void EachChecksTableOfAMadeUpIndexIsWorkedByHand()
    {
        var picks = CheckedPicks();
        var shared = SharedResults.Of(picks, _ => { });
        var result = TradeChecks.Worked(picks, shared, TradeChecks.Of("SML"), _ => { });

        static decimal[] Ends(TradeTable table, bool judged) => [.. table.Spans.Single(span => span.Judged == judged).Columns.Select(column => column.Figures.End)];
        static TradeColumn Judged(TradeTable table, int at) => table.Spans.Single(span => span.Judged).Columns[at];

        Assert.Empty(result.Faults);
        Assert.Equal(11, result.Settings);
        Assert.Equal(4, result.Tables.Count);

        // Without the four strategies whose prices were also chosen from 2019 it holds Quality's one stock, $1,000 lost in every run.
        Assert.Equal(new SharedRuns(200, 99_000m, 99_000m, 99_000m), shared.Halves.Single(half => half.Half == VerdictHalf.Recent).WithoutFour);

        // At least once as much to gain refuses the early loser alone, so it is chosen; from 2019 it refuses a loser and a winner.
        var reward = result.Tables[0];

        Assert.Equal([100_500m, 101_000m, 100_000m, 100_000m], Ends(reward, false));
        Assert.Equal(1, reward.Chosen);
        Assert.Equal([100_500m, 100_000m, 100_000m, 100_000m], Ends(reward, true));
        Assert.Equal((new TradeSum(1, -500m), new TradeSum(1, 1_000m), -500m, 0m), (Judged(reward, 1).LossesAvoided, Judged(reward, 1).GainsMissed, Judged(reward, 1).Against, Judged(reward, 1).Else));
        Assert.Equal((3, 1), (reward.Read, reward.Unread));

        // Half a typical day under refuses the early winner, so today's rule is kept, though from 2019 it would have refused a loser.
        var under = result.Tables[1];

        Assert.Equal([100_500m, 99_500m, 100_500m, 100_500m], Ends(under, false));
        Assert.Null(under.Chosen);
        Assert.False(under.NothingToChooseOn);
        Assert.Equal([100_500m, 101_000m, 100_500m, 100_500m], Ends(under, true));
        Assert.Equal((new TradeSum(1, -500m), new TradeSum(0, 0m)), (Judged(under, 1).LossesAvoided, Judged(under, 1).GainsMissed));
        Assert.Equal((3, 1), (under.Read, under.Unread));

        // The setting that refuses the loser beats today's rule in every run, and one that refuses nothing in none. Its cash buys every
        // order whichever comes first, so its middle, its lowest and its highest run are all $101,000.
        Assert.Equal([0, SharedDraws.Draws, 0, 0], under.Spans.Single(span => span.Judged).Columns.Select(column => column.RunsAbove));
        Assert.Equal((new SharedRuns(200, 101_000m, 101_000m, 101_000m), 500m), (Judged(under, 1).Runs, Judged(under, 1).MiddleAgainst));

        // A tenth in one industry buys the bank ranked first and, from 2019, the stock that left the banks.
        var industry = result.Tables[2];

        Assert.Equal([100_500m, 99_500m, 100_500m, 100_500m], Ends(industry, false));
        Assert.Equal([100_500m, 99_500m, 100_500m, 100_500m], Ends(industry, true));
        Assert.Equal((new TradeSum(0, 0m), new TradeSum(1, 1_000m)), (Judged(industry, 1).LossesAvoided, Judged(industry, 1).GainsMissed));

        // In two parts Quality's stock buys 50 at $100 and, of $101,500, 63 at $80: $500 lost and $630 made in place of $1,000 lost.
        // In four, 25 and 31: $250 lost and $310 made.
        var parts = result.Tables[3];

        Assert.True(parts.NothingToChooseOn);
        Assert.Null(parts.Chosen);
        Assert.Equal([100_500m, 101_630m, 101_560m], Ends(parts, true));
        Assert.Equal([new TradeSum(1, 1_130m), new TradeSum(0, 0m), new TradeSum(0, 0m), new TradeSum(0, 0m)], Judged(parts, 1).Moved!);
        Assert.Equal((0m, 0m), (Judged(parts, 1).Else, Judged(parts, 2).Else));
        Assert.Equal((1, 3), (parts.Read, parts.Unread));

        var page = TradeChecksReport.Page(picks, result);

        Assert.Contains("1. **Skip a trade with less to gain than to lose.** On the years to 2018 the best setting was at least 1 times. From 2019 its middle run ended with $100,000, $500 behind the middle run of today's rule. Its lowest was $100,000 and its highest $100,000. It beat today's rule in 0 of the same 200 runs. The fund ended with $100,000. Chance of luck: ", page, StringComparison.Ordinal);
        Assert.Contains("2. **Don't buy at a bad price at the open.** Today's rule had the best middle run on the years to 2018, so no setting is chosen.", page, StringComparison.Ordinal);
        Assert.Contains("There are no trades to 2018 to choose a setting on, so none is chosen. The best of them was in 2 parts. From 2019 its middle run ended with $101,630, $1,130 ahead of the middle run of today's rule. Its lowest was $101,630 and its highest $101,630. It beat today's rule in 200 of the same 200 runs.", page, StringComparison.Ordinal);
        Assert.Contains("| Losses avoided |  | 1, $500 | 1, $500 | 1, $500 |  |", page, StringComparison.Ordinal);
        Assert.Contains("| Gains missed |  | 1, $1,000 | 1, $1,000 | 1, $1,000 |  |", page, StringComparison.Ordinal);
        Assert.Contains("| Losing trades that lost less |  | 1, $1,130 | 1, $1,060 |  |", page, StringComparison.Ordinal);
        Assert.Contains("this check could read 3 of today's 4 trades. The other 1 have no take-profit or no stop to read", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Do not use these figures", page, StringComparison.Ordinal);

        // The setting the earlier years chose is marked over both spans, the judged years stand first, and luck is said once a table.
        Assert.Equal(2, page.Split("| At least 1 times (chosen) |").Length - 1);
        Assert.Equal(2 * result.Tables.Count(table => table.Chosen is not null), page.Split("(chosen)").Length - 1);
        Assert.True(page.IndexOf("The years it is judged on, January 2019", StringComparison.Ordinal) < page.IndexOf("The years its setting was chosen on, January 2018", StringComparison.Ordinal));
        Assert.Equal(4, page.Split("| Chance of luck, over all the years |").Length - 1);
    }

    // Cash for ten of sixty stocks, in the early week and again in the late one. Ten that rose most over six months gain too little for
    // the check and lose a tenth; thirty that rose least gain too little for it and make a tenth; twenty between them pass it and come
    // out level. The one run that gives its cash to the biggest riser first buys the ten losers, $10,000 lost, and with the check the
    // level ones. By chance ten of the sixty lose one stock for every three that gain, so the middle of today's runs is ahead of the
    // level $100,000 the check always comes to: the one run would choose the check, and the middle of the runs keeps today's rule.
    [Fact]
    public void ACheckIsChosenAndJudgedByTheMiddleOfTheSameRunsAndNeverByOne()
    {
        static SharedHalf Half(string name, DateOnly[] week)
        {
            SharedPick Pick(string ticker, decimal sale, double rise, double reward) =>
                new(ticker, week[0].AddDays(-3), week[0], 100m, 90m, week[2], sale, 1, null, true, null, 1, null, rise, null, null, []) { Reward = reward };

            return new(name, null, week,
                [
                    .. Enumerable.Range(0, 10).Select(at => Pick("LOST" + at, 90m, 0.9, 0.5)),
                    .. Enumerable.Range(0, 20).Select(at => Pick("LEVEL" + at, 100m, 0.5, 3)),
                    .. Enumerable.Range(0, 30).Select(at => Pick("WON" + at, 110m, 0.1, 0.5)),
                ],
                new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null);
        }

        DateOnly[] sessions = [.. EarlyWeek, .. LateWeek];
        var picks = new SharedPicks("SML", LateWeek[^1], SumsClock(0).UtcNow, "IJR", [.. sessions.Select(day => new SharedClose(day, 100m))], sessions,
            [new SharedStrategy(DriftRule.Name, "the live rule", 20, null, 0, null, null, [Half(VerdictHalf.Long, EarlyWeek), Half(VerdictHalf.Recent, LateWeek)])])
        {
            Industries = new Dictionary<string, IReadOnlyList<IndustryFrom>>(StringComparer.Ordinal),
        };
        var shared = SharedResults.Of(picks, _ => { });
        var result = TradeChecks.Worked(picks, shared, [TradeChecks.Of("SML")[0]], _ => { });
        var table = Assert.Single(result.Tables);

        Assert.Empty(result.Faults);
        Assert.All(table.Spans, span =>
        {
            var (today, asked) = (span.Columns[0], span.Columns[1]);

            Assert.Equal((90_000m, 100_000m, 10_000m), (today.Figures.End, asked.Figures.End, asked.Against));
            Assert.Equal(new SharedRuns(200, 100_000m, 100_000m, 100_000m), asked.Runs);
            Assert.True(today.Runs.Middle > 100_000m, $"the middle of today's runs is {today.Runs.Middle}");
            Assert.Equal(100_000m - today.Runs.Middle, asked.MiddleAgainst);
            Assert.InRange(asked.RunsAbove, 1, 99);
        });
        Assert.Null(table.Chosen);

        // The shared account's own runs are today's rule's, and its page gives the middle one with the lowest and the highest.
        var late = shared.Halves.Single(half => half.Half == VerdictHalf.Recent);
        var (runs, page) = (late.Runs, SharedReport.Page(picks, shared));

        Assert.Equal(table.Spans.Single(span => span.Judged).Columns[0].Runs, runs);
        Assert.Equal(nameof(SharedCash.Rise), shared.Chosen);
        Assert.True(late.AtMoreCost.Middle < runs.Middle);
        Assert.Null(late.WithoutFour);
        Assert.Contains(FormattableString.Invariant($"the middle of 200 runs became **${runs.Middle:#,0}**, the lowest ${runs.Low:#,0} and the highest ${runs.High:#,0}. The fund, IJR, became **$100,000**. The middle run ended ${runs.Middle - 100_000m:#,0} ahead, and {late.Draws.Count(end => end > 100_000m)} of the 200 ended ahead."), page, StringComparison.Ordinal);
        Assert.Contains("| The strategies take turns | The biggest 6-month riser first (the paper account's) |", page, StringComparison.Ordinal);

        // The runs stand from the lowest up. The one run by the rise buys the ten losers alone, which no run can end under, and its
        // orders alone are marked as the paper account's way.
        var ahead = late.Draws.Count(end => end > 100_000m);

        Assert.Equal(late.Draws.Order(), late.Draws);
        Assert.Equal((90_000m, 0), late.Ways.Where(way => way.Way == nameof(SharedCash.Rise)).Select(way => (way.Figures.End, way.AboveDraws)).Single());
        Assert.InRange(ahead, 101, 199);
        Assert.Contains(FormattableString.Invariant($"| Runs that ended ahead of the fund | {ahead} |"), page, StringComparison.Ordinal);
        Assert.All(shared.Rows, row => Assert.Equal(row.Way == nameof(SharedCash.Rise), row.Chosen));

        // A setting chosen is said by what its runs came to, each figure in its own place.
        var chosen = table with
        {
            Chosen = 1,
            Spans = [.. table.Spans.Select(span => span with { Columns = [span.Columns[0], span.Columns[1] with { Runs = new SharedRuns(200, 104_000m, 91_000m, 123_000m), MiddleAgainst = -1_500m, RunsAbove = 77 }, .. span.Columns.Skip(2)] })],
        };

        Assert.Contains(
            "From 2019 its middle run ended with $104,000, $1,500 behind the middle run of today's rule. Its lowest was $91,000 and its highest $123,000. It beat today's rule in 77 of the same 200 runs.",
            TradeChecksReport.Answer(chosen),
            StringComparison.Ordinal);
    }

    // Large-cap Sector heavyweights in parts: $1,000 made in 2019 stands in the years to 2022 it is chosen on, and $1,000 lost by the
    // stock chosen in January 2023 in the years it is judged on. One chosen at the end of 2022 and bought in 2023 is in neither.
    [Fact]
    public void AReshuffleJudgedFrom2023CountsTheHoldingsChosenInItsOwnYearsAlone()
    {
        static SharedPick Held(string ticker, DateOnly listed, DateOnly bought, DateOnly ended, decimal sale) =>
            new(ticker, listed, bought, 100m, null, ended, sale, 1, 10, true, null, 1, null, null, null, null, []);

        DateOnly[] week = [new(2023, 1, 3), new(2023, 1, 4), new(2023, 1, 5), new(2023, 1, 6)];
        DateOnly[] sessions = [.. LateWeek, new(2022, 12, 29), new(2022, 12, 30), .. week];
        var picks = new SharedPicks("GSPC", week[^1], SumsClock(0).UtcNow, "SPY", [.. sessions.Select(day => new SharedClose(day, 100m))], sessions,
        [
            new SharedStrategy(HeavyweightRule.Name, "the live rule", 20, null, 0, null, null,
            [
                new SharedHalf(VerdictHalf.Long, null, EarlyWeek, [], new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null),
                new SharedHalf(VerdictHalf.Recent, null, sessions,
                    [Held("MADE", LateWeek[0], LateWeek[1], LateWeek[4], 110m), Held("ACROSS", new(2022, 12, 29), week[0], week[3], 120m), Held("LOST", week[0], week[1], week[3], 90m)],
                    new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null),
            ]),
        ])
        {
            Industries = new Dictionary<string, IReadOnlyList<IndustryFrom>>(StringComparer.Ordinal),
        };
        var table = Assert.Single(TradeChecks.Worked(picks, SharedResults.Of(picks, _ => { }), [TradeChecks.Of("GSPC")[^1]], _ => { }).Tables);

        Assert.Equal(
            [(false, LateWeek[0], new DateOnly(2022, 12, 30), 101_000m), (true, week[0], week[3], 99_000m)],
            table.Spans.Select(span => (span.Judged, span.From, span.To, span.Columns[0].Figures.End)));
    }

    // Ten quarters of a year, in each a loser that gains half what it could lose and a winner that gains it once, the loser's lead
    // $5 a share under its benchmark and the winner's $8 over. Refusing the losers beats today's rule in every quarter, refusing both
    // gives up more than it saves in every one, and a setting that refuses nothing is no better than chance.
    [Fact]
    public void EachSettingHasItsOwnChanceOfLuckAgainstTodaysRule()
    {
        var days = Weekdays(new DateOnly(2019, 1, 7), 63 * 11);

        SharedPick Quarter(int at, string ticker, decimal sale, double reward, double lead) =>
            new(ticker + at, days[(63 * at) + 5], days[(63 * at) + 6], 100m, 90m, days[(63 * at) + 8], sale, 1, null, true, null, 1, null, null, null, lead, []) { Reward = reward };

        var picks = new SharedPicks("SML", days[^1], SumsClock(0).UtcNow, "IJR", [.. EarlyWeek.Concat(days).Select(day => new SharedClose(day, 100m))], [.. days],
        [
            new SharedStrategy(DriftRule.Name, "the live rule", 20, null, 0, null, null,
            [
                new SharedHalf(VerdictHalf.Long, null, EarlyWeek, [], new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null),
                new SharedHalf(VerdictHalf.Recent, null, days,
                    [.. Enumerable.Range(0, 10).SelectMany(at => new[] { Quarter(at, "LOST", 95m, 0.5, -5), Quarter(at, "WON", 108m, 1, 8) })],
                    new Dictionary<string, IReadOnlyList<SharedClose>>(), null, null),
            ]),
        ])
        {
            Industries = new Dictionary<string, IReadOnlyList<IndustryFrom>>(StringComparer.Ordinal),
        };
        var result = TradeChecks.Worked(picks, SharedResults.Of(picks, _ => { }), [.. TradeChecks.Of("SML").Take(2)], _ => { });
        var chances = result.Tables.SelectMany(table => table.Spans.Single(span => span.Judged).Columns.Skip(1)).Select(column => column.Luck!.Value).ToArray();

        Assert.True(chances[0] < 0.05, $"refusing every loser is put down to luck {chances[0]}");
        Assert.All(chances[1..], chance => Assert.True(chance > 0.5, string.Join(", ", chances)));
    }

    // A heading spelt with any of its dashes, in capitals or not, and the trusts with their initials or without, is one industry, and
    // two industries whose names begin alike are two.
    [Fact]
    public void AnIndustrySpeltAnotherWayIsTheSameIndustry()
    {
        Assert.Single(new[] { "HEALTH CARE - PRODUCTS", "HEALTH CARE-PRODUCTS", "HEALTH CARE \u0096 PRODUCTS", "Health Care \u2013 Products" }.Select(TradeChecks.OneName).Distinct());
        Assert.Equal(TradeChecks.OneName("REAL ESTATE INVESTMENT TRUSTS"), TradeChecks.OneName("Real Estate Investment Trusts (REITs)"));
        Assert.NotEqual(TradeChecks.OneName("HEALTH CARE - PRODUCTS"), TradeChecks.OneName("HEALTH CARE - SERVICES"));
    }

    // The settings the operator asked for, three of each of the first three checks and two of the reshuffle.
    [Fact]
    public void EachCheckIsTriedAtTheSettingsAskedForAndNoOther()
    {
        var checks = TradeChecks.Of("MID");

        Assert.Equal([1, 1.5, 2], checks[0].Settings.Select(one => one.Checks.LeastReward));
        Assert.Equal([0.5, 1, 2], checks[1].Settings.Select(one => one.Checks.MostUnder));
        Assert.Equal([0.10m, 0.20m, 0.30m], checks[2].Settings.Select(one => one.Checks.MostInOneIndustry));
        Assert.Equal([2, 4], checks[3].Settings.Select(one => one.Parts));
        Assert.Equal(["At least 1 times", "No more than 0.5 under", "At most 10%", "In 2 parts"], checks.Select(one => one.Settings[0].Words));
    }

    // A test whose own ending today's rule does not come out at is named, once for each table judged on its years, and so are picks
    // that keep no industry.
    [Fact]
    public void AChecksTableWhoseTodaysRuleIsNotTheSharedAccountsOwnIsNamed()
    {
        var picks = CheckedPicks();
        var shared = SharedResults.Of(picks, _ => { });
        var late = shared.Halves.Single(half => half.Half == VerdictHalf.Recent);
        var moved = shared with { Halves = [.. shared.Halves.Select(half => half != late ? half : half with { Ways = [.. half.Ways.Select(way => way with { Figures = way.Figures with { End = way.Figures.End + 1m } })] })] };
        var result = TradeChecks.Worked(picks, moved, TradeChecks.Of("SML"), _ => { });

        Assert.Equal(4, result.Faults.Count);
        Assert.Contains("Do not use these figures", TradeChecksReport.Page(picks, result), StringComparison.Ordinal);
        Assert.Contains("industry", Assert.Single(TradeChecks.Worked(picks with { Industries = null }, shared, TradeChecks.Of("SML"), _ => { }).Faults), StringComparison.Ordinal);
    }

    // Large-cap Sector heavyweights holds nothing before October 2018, so its parts are chosen to 2022 and judged from 2023 in a table
    // of their own; on the other two indexes both monthly strategies stand in one table judged from 2019.
    [Fact]
    public void TheReshuffleInPartsIsJudgedFrom2023ForLargeCapSectorHeavyweightsAlone()
    {
        static (string Of, int From)[] Parts(string index) => [.. TradeChecks.Of(index).Where(one => one.InParts.Count > 0).Select(one => (string.Join('+', one.InParts), one.JudgedFrom))];

        Assert.Equal([(QualityRule.Name, 2019), (HeavyweightRule.Name, 2023)], Parts(WalkForwardTester.LargeIndex));
        Assert.Equal([(HeavyweightRule.Name + "+" + QualityRule.Name, 2019)], Parts("MID"));
        Assert.Equal([(HeavyweightRule.Name + "+" + QualityRule.Name, 2019)], Parts("SML"));
        Assert.All(new[] { "GSPC", "MID", "SML" }.SelectMany(TradeChecks.Of).Where(one => one.InParts.Count == 0), one => Assert.Equal((3, 2019), (one.Settings.Count, one.JudgedFrom)));
    }
}
