using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The sweep of every page over the AI stock picker's trades page and over every link to a trade: a figure planted off by $5 in each
// place the page states one is found where it stands, and a link is found where the page it opens is without its trade.
// see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
// see: A trade's link opens the page of the account that holds it, at that trade
public partial class ReadSurface
{
    // The first figure under a mark past a place of a page, moved.
    static string MovedBy(string html, string past, string mark, decimal by)
    {
        var from = html.IndexOf(past, StringComparison.Ordinal);

        Assert.True(from >= 0, "the page draws no " + past);

        var at = new Regex("data-" + mark + "=\"(?<at>-?[0-9.]+)\"").Match(html, from);

        Assert.True(at.Success, "no " + mark + " past " + past);

        var figure = at.Groups["at"];

        return html[..figure.Index] + (decimal.Parse(figure.Value, CultureInfo.InvariantCulture) + by).ToString("0.00", CultureInfo.InvariantCulture) + html[(figure.Index + figure.Length)..];
    }

    // The twelve nights' account, six trades held and 18 sold, the last six on a second page of the list.
    [Fact]
    public async Task TheSweepFindsEachFigureOfThePickersTradesPageThatDoesNotAddUp()
    {
        using var store = PickerTabsStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync("/screens/judge-trades");

        Assert.Equal([], SiteSweep.PickerAdds(page));

        const string Top = "data-region=\"picker-money\"";
        const string Held = "data-pk-line=\"open\"";

        foreach (var (past, mark, found) in new (string, string, string[])[]
        {
            (Top, "pk-closed", ["what it started with and its trades come to ", "its finished trades made ", "a table says "]),
            (Top, "pk-cash", ["its stocks and its cash come to ", "a table says "]),
            (Held, "pk-worth", ["the trades it holds are worth ", "its open trades are worth "]),
            (Held, "pk-result", ["the trades it holds made ", "its open trades made "]),
            (Held, "pk-cost", ["its open trades cost "]),
            ("<div class=\"pk-foot first sum\"", "closed-result", ["its finished trades made "]),
            ("data-adds=\"yes\" data-account=\"record\"", "now", ["a table says "]),
        })
        {
            var planted = SiteSweep.PickerAdds(MovedBy(page, past, mark, 5m)).ToArray();

            Assert.True(found.Length == planted.Length && found.All(words => planted.Any(one => one.StartsWith(words, StringComparison.Ordinal))), $"{mark} past {past}: {string.Join(" | ", planted)}");
        }

        // And the sweep's own check of the page says so of it, as money that does not add up.
        var drawn = new SiteSweep.Drawn(SinglePageApp.PickerTradesRoute, Universes.Large.Name, string.Empty, 200, MovedBy(page, Top, "pk-cash", 5m), TimeSpan.Zero, Newest: true);
        var (said, _) = await SiteSweep.CheckAsync(drawn, new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), timed: false);

        Assert.Contains(said, one => one.Kind == SiteSweepResult.Money && one.Words.StartsWith("its stocks and its cash come to ", StringComparison.Ordinal));
    }

    // One index's page of the picker's trades: its figures at the top, one trade held, and a table's row of each index and of all.
    static SiteSweep.Drawn PickersPage(UniverseChoice index, SiteSweep.PickerFigures top, params (string Index, SiteSweep.PickerFigures Said)[] rows)
    {
        static string At(decimal money) => money.ToString("0.00", CultureInfo.InvariantCulture);

        var stocks = top.Now - top.Cash;
        var table = string.Concat(rows.Select(row => $"<tr data-pk-index=\"{row.Index}\"><td data-started=\"{At(row.Said.Started)}\"></td><td data-closed-result=\"{At(row.Said.Closed)}\"></td><td data-open-result=\"{At(row.Said.Still)}\"></td><td data-now=\"{At(row.Said.Now)}\"></td><td data-cash=\"{At(row.Said.Cash)}\"></td></tr>"));

        return new(
            SiteSweep.OnIndex(SinglePageApp.PickerTradesRoute, index),
            index.Name,
            string.Empty,
            200,
            $"<section class=\"judge-trades\" data-index=\"{index.Code}\" data-account=\"record\"><p data-pk-started=\"{At(top.Started)}\"></p><p data-pk-closed=\"{At(top.Closed)}\"></p><p data-pk-still=\"{At(top.Still)}\"></p><p data-pk-now=\"{At(top.Now)}\"></p><p data-pk-stocks=\"{At(stocks)}\"></p><p data-pk-cash=\"{At(top.Cash)}\"></p><table>{table}</table><div data-pk-line=\"open\"><b data-pk-cost=\"{At(stocks - top.Still)}\"></b><b data-pk-worth=\"{At(stocks)}\"></b><b data-pk-result=\"{At(top.Still)}\"></b></div></section>",
            TimeSpan.Zero,
            Newest: true);
    }

    // The S&P 500's account up $700 and the S&P 400's down $200, so the two together are up $500 on $200,000 and hold $70,000 in cash.
    [Fact]
    public async Task TheSweepHoldsThePickersIndexesToTheirOwnPagesAndTheirSumToTheRowOfAll()
    {
        var large = new SiteSweep.PickerFigures(100_000m, 500m, 200m, 100_700m, 40_000m);
        var mid = new SiteSweep.PickerFigures(100_000m, -300m, 100m, 99_800m, 30_000m);
        var all = new SiteSweep.PickerFigures(200_000m, 200m, 300m, 200_500m, 70_000m);

        static async Task<string[]> Found(SiteSweep.Drawn page, params SiteSweep.Drawn[] beside) =>
            [.. (await SiteSweep.CheckAsync(page, beside.ToDictionary(one => one.Address, StringComparer.Ordinal), _ => Task.FromResult<OrderStatusBook?>(null), timed: false)).Found.Where(one => one.Kind == SiteSweepResult.Money).Select(one => one.Words)];

        (string, SiteSweep.PickerFigures)[] rows = [("GSPC", large), ("MID", mid), ("all", all)];
        var (ofLarge, ofMid) = (PickersPage(Universes.Large, large, rows), PickersPage(Universes.Mid, mid, rows));

        Assert.Empty(await Found(ofLarge, ofMid));
        Assert.Empty(await Found(ofMid, ofLarge));

        // The S&P 400's own page says $10 more than the table beside the S&P 500's does, and is found whichever is drawn first.
        var more = mid with { Closed = -290m, Now = 99_810m };
        var moved = PickersPage(Universes.Mid, more, ("GSPC", large), ("MID", more), ("all", all with { Closed = 210m, Now = 200_510m }));

        Assert.Equal([$"it says {mid.Says} of an account whose own page, {SiteSweep.NameOf(moved.Address)}, says {more.Says}"], await Found(ofLarge, moved));
        Assert.Equal([$"{SiteSweep.NameOf(ofLarge.Address)} says {mid.Says} of this account, and its own page says {more.Says}"], await Found(moved, ofLarge));

        // The row of all of them $10 short of the two above it.
        Assert.Equal(
            [$"its indexes add to {all.Says}, and the row of all of them says {(all with { Cash = 69_990m }).Says}"],
            await Found(PickersPage(Universes.Large, large, ("GSPC", large), ("MID", mid), ("all", all with { Cash = 69_990m }))));
    }

    // What a sweep of a site of a few pages finds of its links to trades, every page not named answering a line with none on it.
    static async Task<string[]> TradeLinksFound(IReadOnlyDictionary<string, string> site, IReadOnlyList<(string Address, string Index)>? mainPages = null)
    {
        var answers = site.ToDictionary(page => SinglePageApp.ServerRouteOf(page.Key)!, page => page.Value, StringComparer.Ordinal);
        var sweep = await SiteSweep.RunAsync(
            route => Task.FromResult((200, answers.GetValueOrDefault(route, "<p>Nothing here.</p>"))),
            _ => Task.FromResult<OrderStatusBook?>(null),
            new DateOnly(2026, 12, 1),
            _ => { },
            mainPages: mainPages);

        return [.. sweep.Findings.Where(one => one.Kind == SiteSweepResult.Links && one.Words.StartsWith("it links to ", StringComparison.Ordinal)).Select(one => one.Words)];
    }

    static OrderStatus HeldByThePicker(string ticker, int day) =>
        new("MID", "the AI stock picker on the S&P 400", ticker, new DateOnly(2026, 12, day), OrderStatus.Bought) { BoughtOn = new DateOnly(2026, 12, day + 1), Paid = 100m, Shares = 10 };

    static string LinkTo(string address) => $"<a href=\"{WebUtility.HtmlEncode(address)}\">See the trade</a>";

    // AAA stands on the page its link opens; BBB on another page of the list, which the address naming it opens; CCC on none.
    [Fact]
    public async Task TheSweepFindsALinkWhosePageOpensWithoutItsTrade()
    {
        static string Row(string ticker) => $"<div class=\"pk-line\" data-key=\"{WebUtility.HtmlEncode(OrderStatuses.Key("the AI stock picker on the S&P 400", ticker, new DateOnly(2026, 12, 1)))}\"></div>";
        static string Link(string ticker) => SinglePageApp.TradeRow(HeldByThePicker(ticker, 1)).Href;

        var trades = SiteSweep.OnIndex(SinglePageApp.PickerTradesRoute, Universes.Mid);
        var site = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SinglePageApp.ReachedRoute] = LinkTo(Link("AAA")) + LinkTo(Link("BBB")) + LinkTo(Link("CCC")),
            [trades] = Row("AAA"),
            [Link("BBB")] = Row("BBB"),
        };
        var missing = $"it links to the trade CCC of 2026-12-01, the AI stock picker on the S&P 400, and {SiteSweep.NameOf(Link("CCC"))} opens without it";

        Assert.Equal([missing], await TradeLinksFound(site));

        // A sweep of the main pages holds a link to a page it drew, and says nothing of one it did not.
        Assert.Equal([missing], await TradeLinksFound(site, [(SinglePageApp.ReachedRoute, Universes.Large.Name), (trades, Universes.Mid.Name)]));
        Assert.Empty(await TradeLinksFound(site, [(SinglePageApp.ReachedRoute, Universes.Large.Name)]));
    }

    // A stock's page opens on its first tab. Of the plans linked to, the first is under that tab, the second under one its address
    // opens, the third under one its address leaves shut, the fourth on no tab and no row, and the fifth is a row of the times the
    // stock qualified, which has no tab to open.
    [Fact]
    public async Task TheSweepFindsALinkWhoseStocksPageOpensOnAnotherAccountsTab()
    {
        static string Link(int day) => MarkRenderer.ChartAt("AAA", HeldByThePicker("AAA", day));
        static string Plan(int day) => OrderStatuses.PlanWord("the AI stock picker on the S&P 400", new DateOnly(2026, 12, day));

        static string Stock(int open) =>
            string.Concat(new[] { 1, 2, 3 }.Select(day => $"<div class=\"sk-acct\"{(day == open ? string.Empty : " hidden")}><article data-plan-card=\"{WebUtility.HtmlEncode(Plan(day))}\"></article></div>"))
            + $"<table><tr data-plan-of=\"{WebUtility.HtmlEncode(Plan(5))}\"></tr></table>";

        var site = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SinglePageApp.ReachedRoute] = string.Concat(new[] { 1, 2, 3, 4, 5 }.Select(day => LinkTo(Link(day)))),
            [MarkRenderer.ChartRoute + "AAA"] = Stock(1),
            [Link(2)] = Stock(2),
            [Link(3)] = Stock(1),
        };

        Assert.Equal(
            [$"it links to AAA's page at \"{Plan(3)}\", which opens on another account's tab", $"it links to AAA's page at \"{Plan(4)}\", which draws no such order or trade"],
            await TradeLinksFound(site));
    }

    // One trade's per cent said short under a heading that names its money, or under "So far", is one meaning with the whole words; one
    // of its cost before trading costs is another.
    [Theory]
    [InlineData("+4.6% of cost", "+4.6% of cost, with trading costs")]
    [InlineData("+4.6% of cost, with trading costs, so far", "+4.6% of cost, with trading costs")]
    [InlineData("+4.6% of cost, with trading costs", "+4.6% of cost, with trading costs")]
    [InlineData("-5.0% of cost, before trading costs, so far", "-5.0% of cost, before trading costs")]
    public void AShortPerCentOfCostIsHeldToItsWholeWords(string drawn, string whole) =>
        Assert.Equal(whole, new SiteSweep.CostShare(null, 46m, 1_000m, 100m, null, drawn).InFull);
}
