using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The night's check over the two ways a pick is not bought, worked by hand: MET's dip order of 11 Dec, whose levels set no
// price, and VTRS and COP, whose plans filled with no free cash in the account.
public partial class ReadSurface
{
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    // see: An order whose levels set no price reads as not bought from its own night on every page, and never as buying at the open
    [Fact]
    public void ThePicksNotBoughtForNoPriceOrNoCashReadAsNotBoughtInTheNightsCheckAndAsNothingElse()
    {
        var night = new DateOnly(2026, 12, 11);
        DateOnly[] sessions = [new(2026, 12, 7), new(2026, 12, 8), new(2026, 12, 9), new(2026, 12, 10), night];
        static DateOnly? Running(string index, string owner, DateOnly on) => null;
        PlannedTradeRow[] planned =
        [
            AgreeOrder("dip", "MET", night, null),
            AgreeOrder("pullback", "VTRS", new(2026, 12, 9), 12.5, new(2026, 12, 10), 12.5m),
            AgreeOrder("pullback", "COP", new(2026, 12, 9), 90, new(2026, 12, 10), 90m),
        ];
        OrderStatus Cash(string ticker) => new("GSPC", SetupNames.WhoOf("pullback", "S&P 500"), ticker, new(2026, 12, 9), OrderStatus.NotBought)
        {
            Family = "pullback", Reason = OrderStatuses.NoFreeCash, RawReason = PaperAccount.UnderTheCash, On = new(2026, 12, 10), Untaken = PaperAccount.UnderTheCash,
        };
        var index = new IndexOrders("GSPC", "S&P 500", [planned[0]], [new AccountOrders(SetupNames.WhoOf("dip", "S&P 500"), false, [], [], "dip")], [], new Dictionary<string, decimal>(StringComparer.Ordinal));
        var book = new OrderStatusBook(night, true, [.. OrderStatuses.Of(index, night, true), Cash("VTRS"), Cash("COP")]);
        var blank = new PicksProof.DrawnPages(string.Empty, string.Empty, new Dictionary<DateOnly, string>(), new Dictionary<string, string>(), "<tr data-ticker=\"MET\" data-kind=\"not-placed\" data-family=\"dip\" data-on=\"2026-12-11\">");
        IReadOnlyList<PicksProof.PickLine> Lines(PicksProof.DrawnPages pages) => PicksProof.Check("GSPC", night, new DateOnly(2026, 11, 16), planned, sessions, Running, pages, out _, out _, book);

        var read = Lines(blank);

        Assert.Equal(["COP", "MET", "VTRS"], read.Select(line => line.Ticker).Order(StringComparer.Ordinal));
        Assert.All(read, line => Assert.StartsWith("not bought: ", line.State, StringComparison.Ordinal));
        Assert.All(read, line => Assert.Empty(line.Mismatches));

        // A page drawing one of them as waiting is still found, so the check passes them for what they are and not for nothing.
        var wrong = Lines(blank with { Plans = PlanRowMark(PicksProof.WaitingRow, "pullback", "VTRS", "2026-12-09") }).Single(line => line.Ticker == "VTRS");

        Assert.StartsWith("drawn as waiting while the store says not bought: ", Assert.Single(wrong.Mismatches), StringComparison.Ordinal);
    }

    // The dip's line on Paper trading on 14 Dec: three picks with no price to buy at, MET of 11 Dec and HUM of 18 and 19 Nov,
    // name two stocks, HUM once with its two nights, and the reason's own full stop does not stand before the colon.
    // see: A skipped pick never sits in a trade table, and each account's trades end on one line naming what it did not buy by reason
    [Fact]
    public void AStockNotBoughtOnTwoNightsIsNamedOnceWithItsNightsOnTheNotBoughtLine()
    {
        var unbought = new PaperNotBought(
        [
            new PaperUnbought("the levels set no price, so no order was placed.", [("MET", new(2026, 12, 11)), ("HUM", new(2026, 11, 19)), ("HUM", new(2026, 11, 18))]),
        ]);
        var page = PaperPageOf(new PaperPageView([], [BlockTrade()], [], [], unbought, [], null), new MarkRenderer { Copying = true });
        var line = WebUtility.HtmlDecode(Regex.Match(page, "<p class=\"paper-unbought\".*?</p>").Value);

        Assert.Equal("Not bought: 3 picks, the levels set no price, so no order was placed: MET, HUM (2 nights).", Regex.Replace(line, "<[^>]+>", string.Empty));
        Assert.Contains("data-unbought=\"3\"", line, StringComparison.Ordinal);
        Assert.Contains("title=\"listed 2026-11-18, 2026-11-19\">HUM</a> (2 nights)", line, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(line, ">HUM<"));
    }
}
