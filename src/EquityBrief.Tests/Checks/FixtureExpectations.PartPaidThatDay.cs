using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Checks;

// From the phase 24 seventh review's mutation m2, which survived: the audit pays a sold part into its account's cash on the day it
// sold, as the account's walk does, and never a day late. Worked by hand on the account of $10,000 the audit test above holds:
// $7,500 in 150 shares of one stock at $50 and $2,500 in another leave no cash; half of the first, 75 shares, sold at $60 on Mon
// 21 Dec pays in $4,500 that day, so 19 shares at $50 bought on the 21st cost $950 of it, under a tenth of the account, and the
// same buy a day before the sale has no cash for it.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public partial class FixtureExpectations
{
    [Fact]
    public void TheAuditPaysASoldPartInOnTheDayItSold()
    {
        string[] Bought(int halfSold, int day) => AuditLines(AuditAccount(
            AccountAudit.RuleAccount,
            [
                Took(AuditTrade("FIRST", new(2026, 11, 1), new(2026, 11, 2), 50m, null) with { HalfSoldOn = Dec(halfSold), HalfSale = 60m }, 150),
                Took(AuditTrade("OTHER", new(2026, 11, 2), new(2026, 11, 3), 50m, null), 50),
                Took(AuditTrade("NEXT", Dec(18), Dec(day), 50m, null), 19),
            ],
            settings: AuditSettings(10_000m)));

        Assert.Empty(Bought(21, 21));
        Assert.Equal([$"{Audited} | NEXT | 2026-12-21 | No buy without the cash (from its first day) | cost $950 with $0 in cash"], Bought(22, 21));
    }
}
