using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m6, which survived: once a part has sold the rest stands at its buy, and a close
// under that raised stop sells all that is left, selling no part apart from it. Worked by hand on a plan filled at 100 with its
// stop at 90, taking profit in thirds at 1.5, 2 and 3 times its risk of 10, at 115, 120 and 130: the close of 116 on 2 Dec fires
// the first third, sold at the next open of 117; the close of 95 on 3 Dec is under the raised stop of 100 and over the first stop
// of 90, so the rest sells and no later close sells a part, though 4 Dec closes at 125, past the second third's 120.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public partial class FixtureExpectations
{
    [Fact]
    public void ACloseUnderTheRaisedStopSellsTheRestAndNoLaterPart()
    {
        var sessions = PartSessions(new(2026, 12, 7));
        double[] opens = [100, 104, 117, 96, 126];
        double[] closes = [103, 116, 95, 125, 126];
        TradedSession[] traded = [.. sessions.Select((session, at) => new TradedSession(session, opens[at], closes[at]))];
        var row = PartsRow(sessions[0], [], null, null, false, true, false);
        row = row with { Order = row.Order with { TakeProfit = 3 } };

        var parts = PlanParts.Of(row, traded, sessions[4]);

        Assert.Equal([(sessions[2], 117m)], parts.Sold.Select(part => (part.On, part.Price)));
        Assert.Equal((decimal?)100m, parts.Stands);
        Assert.Equal(0m, parts.Firing);
    }
}
