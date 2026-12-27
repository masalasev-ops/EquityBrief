using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The AI stock picker's waiting orders with their account's free cash beside what they would all cost: over twelve picks of one night,
// none of whose opens has come, and none of it where no order waits.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
public partial class ReadSurface
{
    [Fact]
    public async Task ThePickersWaitingListSetsItsAccountsFreeCashBesideWhatItsOrdersWouldAllCost()
    {
        static async Task<string> Said(TemporaryStore store)
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            return Words(Regex.Match(await client.GetStringAsync("/screens/judge-trades"), "<div class=\"wait-cash\">.*?</div>", RegexOptions.Singleline).Value).Trim();
        }

        using var waiting = PickerPagesStore();
        using var none = PickerTabsStore();

        Assert.Equal(
            "This account has $40,303 free cash. Its 12 waiting orders , all placed on 20 Nov, buy at the next open, so what they would cost is not known yet. " + MarkRenderer.NoCashLeft,
            await Said(waiting));
        Assert.Empty(await Said(none));
    }

    // Two picks of one night, 99 shares each at the $101.00 its range allows at most: $19,998. Where the account's record of one of them is
    // not read, no sum of what is waiting can be stated, and none is.
    [Fact]
    public void AWaitingListWhoseOrdersAreNotAllReadStatesNoSum()
    {
        var night = new DateOnly(2026, 12, 4);

        JudgeCardView Pick(string ticker, OrderStatus? order) => new(1, 2, ticker, null, null, null, "r", 100m, 98m, 104m, null, "1 week", JudgeMenu.Whole) { Night = night, Status = order };
        OrderStatus Order(string ticker) => new("GSPC", OrderChanges.Picker + " on the S&P 500", ticker, night, OrderStatus.Waiting) { Price = 101m, Shares = 99 };

        string Said(params JudgeCardView[] picks) => Words(Regex.Match(
            SinglePageApp.WaitingTrades(
                new JudgeVersionView(1, night, night, picks, new JudgeScoreboard(0, 0, null, null, 300), []) { Walk = new PaperWalk([], [], 0, 0, 0, null, null, null, null, null, []) { Cash = 40_000m } },
                new JudgeTradesLink("500")),
            "<div class=\"wait-cash\">.*?</div>",
            RegexOptions.Singleline).Value).Trim();

        Assert.Equal(
            "This account has $40,000 free cash. Its 2 waiting orders , all placed on 4 Dec, would cost up to $19,998 if all were bought. " + MarkRenderer.NoCashLeft,
            Said(Pick("AAA", Order("AAA")), Pick("BBB", Order("BBB"))));
        Assert.Empty(Said(Pick("AAA", Order("AAA")), Pick("BBB", null)));
    }
}
