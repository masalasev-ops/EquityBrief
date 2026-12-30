using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a sale at the close pays for, each worked by hand on an account of $10,000 risking a tenth a trade: a
// buy of its own day by the first night, and none after it; a sale at that day's open, which pays for both; a half sold at the
// close; a stock leaving its index; a trade bought and sold in one day; a dividend, paid as its day opens; and the audit of an
// account that bought with a sale at the close.
// see: A sale at the close pays for no buy of its own day
public partial class FixtureExpectations
{
    static readonly DateOnly ClosesFirst = PaperAccount.ClosesPayLastAfter;

    static readonly DateOnly ClosesNext = PlanOrderWords.LastDay(PaperAccount.ClosesPayLastAfter, 1);

    // All $10,000 in 100 shares at $100 since 1 Dec.
    static PaperTrade AllIn(DateOnly? ended = null, decimal? sale = null) =>
        new("HELD", new(2026, 12, 1), 100m, 90m, ended, sale, null, 1, Listed: PartsListed);

    // A stock at $50 with its stop at $40, so a tenth of the account at risk buys a share for each hundred dollars the account is worth.
    static PaperTrade TheBuy(DateOnly bought, int place = 2, decimal stop = 40m) =>
        new("NEXT", bought, 50m, stop, null, null, null, place, Listed: bought.AddDays(-1));

    // The shares the buy was given on a day, none where no cash was free, with the account's cash at that day's end.
    static (long Shares, string? Skipped, decimal Cash) BoughtOn(DateOnly day, PaperTrade held, decimal stop = 40m)
    {
        var walk = PaperAccount.Walk(new AccountSettings(10_000m, 10m, 1m), [held, TheBuy(day, stop: stop)], PartSessions(day), (ticker, _) => ticker == "NEXT" ? 50m : 100m);
        var given = walk.Trades.Single(one => one.Trade.Ticker == "NEXT");

        Assert.Equal(walk.Cash + (given.Shares * 50m) + (held.Ended is null ? 100m * PartSales.Left(held, 100, day) : 0m), walk.Values[^1].Value);

        return (given.Shares, given.Skipped, walk.Cash);
    }

    // The night the money of a close stops paying for its day's buys is the first one that counts dividends, so one date moves both.
    [Fact]
    public void ASaleAtTheClosePaysForNoBuyOfItsDayAfterTheFirstNight()
    {
        Assert.Equal(TradeDividends.FirstNight, PaperAccount.ClosesPayLastAfter);

        // A monthly strategy's holding sold at $120 at the day's close comes to $12,000. By the first night it is in the account as the
        // buy is decided: $1,200 at risk is 120 shares at $6,000. After it the buy finds nothing free, and the $12,000 is in by the
        // day's end.
        PaperTrade Monthly(DateOnly day) => AllIn(day, 120m) with { BookHoldings = 1 };

        Assert.Equal((120L, (string?)null, 6_000m), BoughtOn(ClosesFirst, Monthly(ClosesFirst)));
        Assert.Equal((0L, PaperAccount.UnderTheCash, 12_000m), BoughtOn(ClosesNext, Monthly(ClosesNext)));

        // Bounce, Breakout and Strong earnings sell at the open, before the buy, on both days.
        Assert.Equal((120L, (string?)null, 6_000m), BoughtOn(ClosesFirst, AllIn(ClosesFirst, 120m)));
        Assert.Equal((120L, (string?)null, 6_000m), BoughtOn(ClosesNext, AllIn(ClosesNext, 120m)));

        // A stock leaving its index is sold at its last close as a member, whichever strategy holds it.
        PaperTrade Left(DateOnly day) => AllIn(day, 120m) with { Outcome = RuleWording.IndexFamilies.LeftTheIndex };

        Assert.Equal((120L, (string?)null, 6_000m), BoughtOn(ClosesFirst, Left(ClosesFirst)));
        Assert.Equal((0L, PaperAccount.UnderTheCash, 12_000m), BoughtOn(ClosesNext, Left(ClosesNext)));
    }

    // Half of a monthly holding sold at $120 at the day's close is $6,000, which with the fifty shares left at cost makes the account
    // worth $11,000 to a buy it pays for: 110 shares for $5,500. After the first night the half is in at the day's end alone. Half
    // of a swing trade is sold at the open and pays on both.
    [Fact]
    public void AHalfSoldAtTheClosePaysForNoBuyOfItsDayAfterTheFirstNight()
    {
        PaperTrade Halved(DateOnly day, int? holdings) => AllIn() with { BookHoldings = holdings, HalfSoldOn = day, HalfSale = 120m };

        Assert.Equal((110L, (string?)null, 500m), BoughtOn(ClosesFirst, Halved(ClosesFirst, 1)));
        Assert.Equal((0L, PaperAccount.UnderTheCash, 6_000m), BoughtOn(ClosesNext, Halved(ClosesNext, 1)));
        Assert.Equal((110L, (string?)null, 500m), BoughtOn(ClosesNext, Halved(ClosesNext, null)));
    }

    // A dividend is money as its day opens. $20 a share on the hundred shares is $2,000, which pays for 30 shares at $50 with the stop
    // at $10, a tenth of $12,000 at risk, though the holding itself is sold only at that day's close: $500 left and $10,000 paid in.
    [Fact]
    public void ADividendOfTheDayPaysForItsBuyThoughItsHoldingSellsAtTheClose()
    {
        var held = AllIn(ClosesNext, 100m) with { BookHoldings = 1, Dividends = [new TradeDividend(ClosesNext, 20m)] };

        Assert.Equal((30L, (string?)null, 10_500m), BoughtOn(ClosesNext, held, 10m));
        Assert.Equal((0L, PaperAccount.UnderTheCash, 10_000m), BoughtOn(ClosesNext, held with { Dividends = [] }, 10m));
    }

    // A trade bought at the open with all the cash and sold at that day's close at $110 pays for the day's second buy by the first
    // night, $11,000 giving 110 shares for $5,500, and for none after it. The $11,000 is in the account by the day's end either way.
    [Fact]
    public void ATradeBoughtAndSoldInOneDayPaysForNoLaterBuyOfThatDayAfterTheFirstNight()
    {
        (long Shares, decimal Cash, decimal Value) On(DateOnly day)
        {
            var same = new PaperTrade("SAME", day, 100m, 90m, day, 110m, null, 1, Listed: day.AddDays(-1));
            var walk = PaperAccount.Walk(new AccountSettings(10_000m, 10m, 1m), [same, TheBuy(day)], [day], (_, _) => 50m);

            Assert.Equal(100L, walk.Trades.Single(one => one.Trade.Ticker == "SAME").Shares);

            return (walk.Trades.Single(one => one.Trade.Ticker == "NEXT").Shares, walk.Cash, walk.Values[^1].Value);
        }

        Assert.Equal((110L, 5_500m, 11_000m), On(ClosesFirst));
        Assert.Equal((0L, 11_000m, 11_000m), On(ClosesNext));
    }

    // The audit works the cash again by the same night: $10,000 in one monthly holding sold at the close for $11,000 and 20 shares at
    // $50 bought that day. By the first night the $1,000 is there; after it the buy had none, and the audit names it, as it does where
    // the holding was itself bought at that day's open.
    [Fact]
    public void TheAuditNamesABuyPaidForByASaleAtThatDaysClose()
    {
        string[] Lines(DateOnly day, int? holdings, DateOnly? bought = null) => AuditLines(AuditAccount(
            AccountAudit.RuleAccount,
            [Took(AuditTrade("HELD", (bought ?? new(2026, 11, 2)).AddDays(-1), bought ?? new(2026, 11, 2), 100m, null) with { BookHoldings = holdings, Ended = day, Sale = 110m }, 100), Took(AuditTrade("NEXT", day.AddDays(-1), day, 50m, null), 20)],
            settings: AuditSettings(10_000m)));

        string NoCash(DateOnly day) => FormattableString.Invariant($"{Audited} | NEXT | {day:yyyy-MM-dd} | No buy without the cash (from its first day) | cost $1,000 with $0 in cash");

        Assert.DoesNotContain(NoCash(ClosesFirst), Lines(ClosesFirst, 1));
        Assert.Contains(NoCash(ClosesNext), Lines(ClosesNext, 1));
        Assert.DoesNotContain(NoCash(ClosesNext), Lines(ClosesNext, null));
        Assert.DoesNotContain(NoCash(ClosesFirst), Lines(ClosesFirst, null, ClosesFirst));
        Assert.Contains(NoCash(ClosesNext), Lines(ClosesNext, null, ClosesNext));
    }
}
