using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m5, which survived: a half is counted only on a close after the take-profit was
// added to the trade. Worked by hand on a plan filled at 100 with its stop at 90 and half taken at twice its risk, 120, the
// take-profit added on 3 Dec: the close of 121 on 2 Dec came before it and sells nothing; the close of 122 on 4 Dec counts, so
// half sells at the next open, 123 on 7 Dec.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public partial class FixtureExpectations
{
    [Fact]
    public void AHalfCountsNoCloseBeforeItsTakeProfitWasAdded()
    {
        var sessions = PartSessions(new(2026, 12, 7));
        double[] opens = [100, 104, 119, 111, 123];
        double[] closes = [103, 121, 110, 122, 124];
        TradedSession[] traded = [.. sessions.Select((session, at) => new TradedSession(session, opens[at], closes[at]))];
        var row = PartsRow(sessions[0], [], null, null, true, false, false);
        row = row with { Order = row.Order with { TakeProfitAddedOn = sessions[2] } };

        Assert.Empty(PlanParts.Of(row, traded, sessions[2]).Sold);
        Assert.Equal([(sessions[4], 123m)], PlanParts.Of(row, traded, sessions[4]).Sold.Select(part => (part.On, part.Price)));
    }
}
