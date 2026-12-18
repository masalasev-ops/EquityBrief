using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m3, which survived: a second trade an account bought of a stock it held stays in
// the account and what it made is taken out of each session's value, so a half of it sold while the rest is held is taken out
// with the rest. Worked by hand: the rule's results with the second trade left out are, session by session, the results of
// the same account that never bought it, whatever the second trade sold and held.
// see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
public partial class FixtureExpectations
{
    [Fact]
    public void ASecondTradeLeftOutIsTakenOutWithTheHalfItSoldAndTheRestItHolds()
    {
        DateOnly[] sessions = [new(2026, 12, 18), new(2026, 12, 21), new(2026, 12, 22), new(2026, 12, 23)];
        var first = new PaperTrade("LEF", sessions[0], 50m, 45m, null, null, null, 1, Listed: sessions[0].AddDays(-1));
        var second = new PaperTrade("LEF", sessions[1], 50m, 45m, null, null, null, 1, Listed: sessions[0], Target: 60m) { HalfSoldOn = sessions[2], HalfSale = 58m };
        var closes = new Dictionary<DateOnly, decimal> { [sessions[0]] = 50m, [sessions[1]] = 52m, [sessions[2]] = 57m, [sessions[3]] = 55m };
        decimal? Close(string ticker, DateOnly on) => closes[on];

        var both = PaperAccount.Walk(AccountSettings.Example, [first, second], sessions, Close, leaveOutHeldTwice: true);
        var alone = PaperAccount.Walk(AccountSettings.Example, [first], sessions, Close);

        Assert.Equal([null, null], both.Trades.Select(one => one.Skipped));
        Assert.Equal([false, true], both.Trades.Select(one => one.LeftOut));
        Assert.Equal(alone.Values, both.Values);
        Assert.NotEqual(0m, both.LeftOut);
    }
}
