using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-05, item 4: the sweep of 4 Dec 2026 found 114 orders still waiting and trades still open
// that Reached today drew with no shares; each now states its account's shares and money, held by the sweep's own rule.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
public partial class ReadSurface
{
    [Fact]
    public void ReachedTodaysOrderStillWaitingAndTradeStillOpenEachStateTheirSharesAndMoneyAsTheSweepHoldsThem()
    {
        var day = new DateOnly(2026, 12, 3);
        var listed = day.AddDays(-1);
        var slot = new TimeOnly(10, 0);
        const string Who = "Bounce in an uptrend on the S&P 500";

        var waiting = new OrderStatus("GSPC", Who, "WAIT", listed, OrderStatus.Waiting) { Price = 100m, Shares = 26, Money = "26 shares, $2,600, risking $104" };
        var open = new OrderStatus("GSPC", Who, "HELD", listed, OrderStatus.Bought) { BoughtOn = listed, Paid = 100m, Shares = 30, Money = "30 shares, $3,000, risking $120" };

        string Page(OrderStatus buy, OrderStatus held)
        {
            ReachedRowView Row(string kind, OrderStatus status) =>
                new(kind, Who, status.Ticker, null, listed, kind == ReachChecks.Buy ? null : listed, 100m, kind == ReachChecks.Buy ? 99m : 101m, slot, true)
                {
                    FilledAt = kind == ReachChecks.Buy ? 100m : null,
                    FromBar = true,
                    Recorded = ReachRecords.Of(kind, ReachChecks.Reached, false, 100m, kind == ReachChecks.Buy ? 99m : 101m, slot, status),
                };

            return new SinglePageApp().ReachedRegion(
                new ReachedView(day, false, day, new TimeOnly(16, 30), (day.AddDays(1), slot), 1, 1, [Row(ReachChecks.Buy, buy)], [Row(ReachChecks.TakeProfit, held)], [], []),
                Universes.Large);
        }

        var book = new OrderStatusBook(day, true, [waiting, open]);
        var drawn = Page(waiting, open);

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(drawn, "data-state=\"(bought|waiting)\""));
        Assert.Empty(SiteSweep.Unsized(drawn, book));

        // The same two with no money stated are each found, as the 114 were.
        Assert.Equal(
            [
                "the waiting order WAIT of 2026-12-02, Bounce in an uptrend on the S&P 500 is drawn with no shares",
                "the open trade HELD of 2026-12-02, Bounce in an uptrend on the S&P 500 is drawn with no shares",
            ],
            SiteSweep.Unsized(Page(waiting with { Money = null }, open with { Money = null }), book));
    }
}
