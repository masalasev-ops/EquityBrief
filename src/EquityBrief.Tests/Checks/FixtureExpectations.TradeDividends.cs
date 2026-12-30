using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the dividends of a trade, each worked by hand: which it is owed by the days it was bought and sold, what
// each came to on the shares it held as that date opened, and on which side of a split; the account's cash, value and statement
// with them; the first buy they pay for; the audit of an account that bought with them; what a night moved; and a sale's money on
// a line written before a night counted them.
// see: Paper trades count their dividends as the funds do
public partial class FixtureExpectations
{
    static readonly DateOnly DividendListed = new(2026, 11, 30);

    // A hundred shares' worth of a trade bought at $100 on Tue 1 Dec 2026.
    static PaperTrade DividendTrade(params (int Day, decimal AShare)[] paid) =>
        new("DIV", new(2026, 12, 1), 100m, 90m, null, null, null, 1, Listed: DividendListed) { Dividends = paid.Length == 0 ? [] : [.. paid.Select(one => new TradeDividend(new(2026, 12, one.Day), one.AShare))] };

    // A dollar a share on four dates: bought on the first and sold at the open of the third, so it is paid the second and the
    // third; still held it is owed the last as well.
    [Fact]
    public void ATradeIsOwedADividendAfterTheDayItWasBoughtAndUpToTheDayItSold()
    {
        (DateOnly On, decimal AShare)[] paid = [(new(2026, 12, 10), 1m), (new(2026, 12, 1), 1m), (new(2026, 12, 11), 1m), (new(2026, 12, 3), 1m)];

        Assert.Equal([new(2026, 12, 3), new DateOnly(2026, 12, 10)], TradeDividends.Owed(new(2026, 12, 1), new DateOnly(2026, 12, 10), paid).Select(one => one.On));
        Assert.Equal([new(2026, 12, 3), new(2026, 12, 10), new DateOnly(2026, 12, 11)], TradeDividends.Owed(new(2026, 12, 1), null, paid).Select(one => one.On));

        // Two trades owed none are equal where they are otherwise alike.
        Assert.Equal(DividendTrade(), DividendTrade() with { Dividends = TradeDividends.Owed(new(2026, 12, 11), null, paid) });
    }

    // Half of a hundred shares sold at the open of 8 Dec. A dollar a share on 3 Dec pays on the hundred, on 8 Dec on the hundred it
    // still held as that date opened, and on 10 Dec on the fifty left: $250, and $200 by the ninth.
    [Fact]
    public void EachDividendPaysOnTheSharesHeldAsItsDateOpened()
    {
        var trade = DividendTrade((3, 1m), (8, 1m), (10, 1m)) with { HalfSoldOn = new DateOnly(2026, 12, 8), HalfSale = 120m };

        Assert.Equal((0m, 100m, 200m, 250m, 250m), (
            TradeDividends.Paid(trade, 100, new(2026, 12, 2)),
            TradeDividends.Paid(trade, 100, new(2026, 12, 3)),
            TradeDividends.Paid(trade, 100, new(2026, 12, 9)),
            TradeDividends.Paid(trade, 100, new(2026, 12, 10)),
            TradeDividends.Paid(trade, 100)));
        Assert.Equal(0m, TradeDividends.Paid(DividendTrade(), 100));
    }

    // Two shares for one at the open of 3 Dec. A share bought at $100 on 1 Dec is two by the dividend of 50 cents on 4 Dec, so it was
    // paid a dollar then as it was by the dollar of 2 Dec before the split; on the newest shares the first is 50 cents. The store
    // holds the closes before the split at half what they traded at.
    [Fact]
    public void ASplitBetweenABuyAndADividendMovesWhatAShareItBoughtWasPaid()
    {
        DateOnly[] sessions = [new(2026, 12, 1), new(2026, 12, 2), new(2026, 12, 3), new(2026, 12, 4)];
        (DateOnly On, decimal AShare)[] paid = [(sessions[1], 1m), (sessions[3], 0.50m)];

        var marked = TradeMarks.Marked(DividendTrade(), sessions, (_, _) => 50m, (_, on) => on < sessions[2] ? 100m : 50m, _ => paid);

        Assert.Equal(50m, marked.MarkedFrom);
        Assert.Equal([new TradeDividend(sessions[1], 1m), new TradeDividend(sessions[3], 1m)], marked.Dividends);
        Assert.Equal([(sessions[1], 0.50m), (sessions[3], 0.50m)], TradeDividends.OnTheNewestShares(paid, sessions, [0.5, 0.5, 1, 1]));
        Assert.Empty(TradeDividends.OnTheNewestShares(null, sessions, [0.5, 0.5, 1, 1]));

        // With no split each stands as it was paid.
        Assert.Equal([1m, 0.50m], TradeMarks.Marked(DividendTrade(), sessions, (_, _) => 100m, (_, _) => 100m, _ => paid).Dividends.Select(one => one.AShare));
    }

    // An account of $100,000 holding a hundred shares bought at $100 whose close never moves. A dollar a share on 3 Dec puts $100 in
    // its cash that day: worth $100,000 on 2 Dec and $100,100 from the next, its result $100 on a cost of $10,000. Sold at $108 on
    // 10 Dec it made $900, the sale's words saying so, and what its take-profit at $120 would come to counts the $100 beside the
    // $2,000.
    [Fact]
    public void AnAccountsCashItsValueItsStatementAndItsSaleCountTheDividend()
    {
        var sessions = PartSessions(new(2026, 12, 10));
        var account = new AccountSettings(100_000m, 1m, PaperAccount.AccountCap);
        var held = DividendTrade((3, 1m));
        var walk = PaperAccount.Walk(account, [held], sessions, (_, _) => 100m);
        var statement = PaperStatement.Of(walk, account.Size, (_, _) => 100m);
        var open = Assert.Single(statement.Trades);

        Assert.Equal((100_000m, 100_100m, 100_100m), (walk.Values[1].Value, walk.Values[2].Value, walk.Values[^1].Value));
        Assert.Equal((90_100m, 100L), (walk.Cash, walk.Trades[0].Shares));
        Assert.Equal((100m, 100m, 10_000m, 0.01), (open.Dividends, open.Result, open.Cost, open.Fraction!.Value));
        Assert.True(statement.AddsUp);
        Assert.Equal(2_100m, OpenTradeEnds.At(open, 120m));

        // What the day of the dividend moved the account by, and the day after it.
        Assert.Equal((0m, 100m), NightChanges.Day([walk], (_, _) => 100m, new(2026, 12, 2), new(2026, 12, 3)));
        Assert.Equal((0m, 0m), NightChanges.Day([walk], (_, _) => 100m, new(2026, 12, 3), new(2026, 12, 4)));

        var sold = held with { Ended = new DateOnly(2026, 12, 10), Sale = 108m };
        var after = PaperAccount.Walk(account, [sold], sessions, (_, _) => 100m);

        Assert.Equal(900m, PartSales.Made(sold, 100));
        Assert.Equal("100 shares, +$900.00", OrderChanges.SoldMoney(100, sold));
        Assert.Equal((100_900m, 100_900m), (after.Cash, after.Values[^1].Value));
        Assert.Equal(900m, Assert.Single(PaperStatement.Of(after, account.Size, (_, _) => 100m).Trades).Result);
    }

    // An account of $10,000 risking a tenth a trade puts all of it in 100 shares at $100, and $20 a share paid on 14 Dec leaves it
    // $2,000 in cash. A stock at $50 with its stop at $10 is bought by the first night that counts a dividend, or on the session
    // after it. The first finds no cash and stands skipped, as it was decided; the second finds the $2,000 in an account worth
    // $12,000 at cost, a tenth of it at risk buying 30 shares, and $500 is left.
    [Fact]
    public void ADividendPaysForABuyAfterTheFirstNightThatCountsItAndForNoneBefore()
    {
        var first = TradeDividends.FirstNight;
        var next = PlanOrderWords.LastDay(first, 1);
        DateOnly[] sessions = [.. Enumerable.Range(0, next.DayNumber - new DateOnly(2026, 12, 1).DayNumber + 1).Select(at => new DateOnly(2026, 12, 1).AddDays(at)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))];
        var account = new AccountSettings(10_000m, 10m, 1m);
        PaperTrade Next(DateOnly bought) => new("NEXT", bought, 50m, 10m, null, null, null, 1, Listed: bought.AddDays(-1));
        decimal? Close(string ticker, DateOnly session) => ticker == "NEXT" ? 50m : 100m;

        Assert.Equal((false, true), (TradeDividends.PayFor(first), TradeDividends.PayFor(next)));

        var before = PaperAccount.Walk(account, [DividendTrade((14, 20m)), Next(first)], sessions, Close);
        var after = PaperAccount.Walk(account, [DividendTrade((14, 20m)), Next(next)], sessions, Close);

        Assert.Equal([(100L, (string?)null), (0L, PaperAccount.UnderTheCash)], before.Trades.Select(one => (one.Shares, one.Skipped)));
        Assert.Equal([(100L, (string?)null), (30L, (string?)null)], after.Trades.Select(one => (one.Shares, one.Skipped)));
        Assert.Equal((2_000m, 12_000m), (before.Cash, before.Values[^1].Value));
        Assert.Equal((500m, 12_000m), (after.Cash, after.Values[^1].Value));
    }

    // The audit works the same cash again by the same night: $7,500 in one stock, whose 150 shares were paid $10 each in December,
    // and $2,500 in another leave nothing free to a buy by the first night, and $1,500 to one after it, when the account is worth
    // $11,500 at cost and 24 shares at $50 pass its tenth where 23 do not.
    [Fact]
    public void TheAuditReadsADividendsMoneyFromTheSameNightTheAccountsDo()
    {
        var first = AuditTrade("FIRST", new(2026, 11, 1), new(2026, 11, 2), 50m, null) with { Dividends = [new TradeDividend(new(2026, 12, 14), 10m)] };
        var night = TradeDividends.FirstNight;
        var next = PlanOrderWords.LastDay(night, 1);
        string[] Bought(DateOnly on, long shares) => AuditLines(AuditAccount(
            AccountAudit.RuleAccount,
            [Took(first, 150), Took(AuditTrade("OTHER", new(2026, 11, 2), new(2026, 11, 3), 50m, null), 50), Took(AuditTrade("NEXT", on.AddDays(-1), on, 50m, null), shares)],
            settings: AuditSettings(10_000m)));

        Assert.Equal([FormattableString.Invariant($"{Audited} | NEXT | {night:yyyy-MM-dd} | No buy without the cash (from its first day) | cost $1,000 with $0 in cash")], Bought(night, 20));
        Assert.Empty(Bought(next, 23));
        Assert.Equal([FormattableString.Invariant($"{Audited} | NEXT | {next:yyyy-MM-dd} | At most 10% of the account in one stock, counting what it holds (from 7 Nov 2026) | $1,200 in the stock, 10.4% of $11,500")], Bought(next, 24));
    }

    // A pick of Thu 10 Dec bought at the open of Fri 11 Dec carries the dividends after that day, off the bars the picker's
    // accounts and its page both place it over.
    [Fact]
    public void APickCarriesTheDividendsItsBarsWereRead()
    {
        var night = new DateOnly(2026, 12, 10);
        (DateOnly Session, double Open, double Close, double Low)[] rows = [(night, 100, 100, 99), (new(2026, 12, 11), 101, 102, 100), (new(2026, 12, 14), 104, 104, 103), (new(2026, 12, 15), 105, 106, 104)];
        IReadOnlyList<(DateOnly On, decimal AShare)> paid = [(new(2026, 12, 11), 0.30m), (new(2026, 12, 15), 0.40m)];
        var walk = new PickerWalk(
            new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>> { ["DIV"] = rows },
            (_, _, _) => null,
            dividends: new Dictionary<string, IReadOnlyList<(DateOnly, decimal)>> { ["DIV"] = paid });

        var placed = walk.PlacedOf("DIV", night, "1 week", JudgeMenu.Whole, 1, 2).Trade!;

        Assert.Equal((new DateOnly(2026, 12, 11), 101m), (placed.Bought, placed.Buy));
        Assert.Equal([new TradeDividend(new(2026, 12, 15), 0.40m)], placed.Dividends);
        Assert.Empty(new PickerWalk(new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>> { ["DIV"] = rows }, (_, _, _) => null).PlacedOf("DIV", night, "1 week", JudgeMenu.Whole, 1, 2).Trade!.Dividends);
    }

    // A hundred shares bought at $100 and sold at $108 on 10 Dec at a round trip of 10 cents a share, paid a dollar each: $790 as a
    // night before the first wrote it and $890 with the dividend, on a cost of $10,005. A night that counts them wrote the $890.
    [Fact]
    public void ALineWrittenBeforeANightCountedDividendsReadsWithThem()
    {
        var first = TradeDividends.FirstNight;
        OrderStatus Sold(DateOnly on, string money) => new("MID", "Breakout", "DIV", DividendListed, OrderStatus.Sold) { BoughtOn = new DateOnly(2026, 12, 1), Paid = 100m, Shares = 100, SoldAt = 108m, On = on, Money = money, Dividends = 100m };
        const string counted = "DIV, Breakout: sold at $108.00 on its stop; 100 shares, +$890.00, +8.9% of cost, with trading costs";

        Assert.Equal(counted, OrderChanges.SaleWithItsPerCent("DIV, Breakout: sold at $108.00 on its stop; 100 shares, +$790.00, +7.9% of cost, with trading costs", [Sold(new(2026, 12, 10), "100 shares, +$790.00")]));
        Assert.Equal(counted, OrderChanges.SaleWithItsPerCent("DIV, Breakout: sold at $108.00 on its stop; 100 shares, +$890.00", [Sold(first, "100 shares, +$890.00")]));

        // A state's own money, by the night that stored it.
        Assert.Equal("100 shares, +$890.00", SaleDividends.Counted(Sold(new(2026, 12, 10), "100 shares, +$790.00"), first.AddDays(-1)).Money);
        Assert.Equal("100 shares, +$890.00", SaleDividends.Counted(Sold(new(2026, 12, 10), "100 shares, +$890.00"), first).Money);
        Assert.Equal("100 shares, +$790.00", SaleDividends.Counted(Sold(new(2026, 12, 10), "100 shares, +$790.00") with { Dividends = 0m }, first.AddDays(-1)).Money);
    }
}
