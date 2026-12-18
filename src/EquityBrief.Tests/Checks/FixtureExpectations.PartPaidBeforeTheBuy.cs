using EquityBrief.Core.Cards;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m1, which survived: a part a trade sells on the session it was bought is paid into
// the account that session, as every other part is. Worked by hand on an account of $10,000 risking a tenth: a stock at $50 with
// its stop at $40 is bought on Mon 21 Dec, 100 shares for $5,000, and half sells at $55 that day, paying in 50 x 55 = $2,750, so
// the account holds $7,750 in cash and 50 shares, worth 7,750 + 50 x 54 = $10,450 at that day's close of $54. Beside it, a held trade's half sold on the day of another's buy is paid in
// before that buy is decided: all $10,000 in 100 shares at $100, half sells at $120 on the 21st, paying in $6,000, so a stock at
// $50 with its stop at $40 bought that day finds the account worth $11,000 at cost and buys 110 shares for $5,500.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public partial class FixtureExpectations
{
    [Fact]
    public void APartSoldOnTheDayOfABuyIsPaidInBeforeTheBuyIsDecided()
    {
        var day = new DateOnly(2026, 12, 21);
        var sessions = PartSessions(new(2026, 12, 22));
        var account = new AccountSettings(10_000m, 10m, 1m);
        var held = new PaperTrade("HELD", sessions[0], 100m, 90m, null, null, null, 1, Listed: PartsListed) { HalfSoldOn = day, HalfSale = 120m };
        var next = new PaperTrade("NEXT", day, 50m, 40m, null, null, null, 1, Listed: new DateOnly(2026, 12, 18));
        decimal? Close(string ticker, DateOnly session) => ticker == "NEXT" ? 50m : session >= day ? 130m : 100m;

        var walk = PaperAccount.Walk(account, [held, next], sessions, Close);

        Assert.Equal([(100L, (string?)null), (110L, (string?)null)], walk.Trades.Select(one => (one.Shares, one.Skipped)));
        Assert.Equal(500m, walk.Cash);

        var same = new PaperTrade("SAME", day, 50m, 40m, null, null, null, 1, Listed: new DateOnly(2026, 12, 18)) { HalfSoldOn = day, HalfSale = 55m };
        var halved = PaperAccount.Walk(account, [same], [day, day.AddDays(1)], (_, _) => 54m);

        Assert.Equal([(100L, (string?)null)], halved.Trades.Select(one => (one.Shares, one.Skipped)));
        Assert.Equal(7_750m, halved.Cash);
        Assert.Equal((day, 10_450m), halved.Values[0]);
    }
}
