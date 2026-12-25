using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Tests.Tools;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Orders with each morning's news on it: over the constructed store's 23 orders on all three indexes, from the evening an order is
// placed to the morning it is clear again, what to cancel at a broker and what to place, on the page and in the lists it copies.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
public partial class FixtureExpectations
{
    // One account's tab of Orders, and each order one of its lists draws with the words beneath it.
    static string TabOf(string page, string tab) => Regex.Match(page, $"<div class=\"oc-panel\" role=\"tabpanel\" data-oc-panel=\"{tab}\".*?</details></div>", RegexOptions.Singleline).Value;

    static IReadOnlyList<(string Ticker, string Row, string News)> OrdersIn(string panel, string list) =>
    [
        .. Regex.Matches(panel, $"<div class=\"oc-list\" data-oc-list=\"{list}\">.*?</table>", RegexOptions.Singleline)
            .SelectMany(table => Regex.Matches(table.Value, "(<tr class=\"oc-row[^>]* data-ticker=\"([A-Z]+)\"[^>]*>.*?</tr>)(<tr class=\"oc-news\" data-news-of=\"\\2\">.*?</tr>)?", RegexOptions.Singleline))
            .Select(row => (row.Groups[2].Value, row.Groups[1].Value, row.Groups[3].Value))
            .OrderBy(row => row.Item1, StringComparer.Ordinal),
    ];

    static string[] OrdersNews(string panel, string list) => [.. OrdersIn(panel, list).Select(row => row.Ticker + ": " + TextOf(row.News))];

    // What one press copies from a tab, and what the other copies of all three indexes.
    static string[] Copied(string panel) => [.. Regex.Matches(panel, "data-broker=\"([^\"]*)\"").SelectMany(row => WebUtility.HtmlDecode(row.Groups[1].Value).Split('\n', StringSplitOptions.RemoveEmptyEntries)).Order(StringComparer.Ordinal)];

    static string[] CopiedAll(string panel) => [.. WebUtility.HtmlDecode(Regex.Match(panel, "data-oc-all=\"([^\"]*)\"").Groups[1].Value).Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];

    // A tab's count strip, each count with its words.
    static string[] StripOf(string panel) => [.. Regex.Matches(panel, "<div class=\"oc-n [^>]*><b>([0-9]+)</b><span>([^<]*)</span></div>").Select(tile => tile.Groups[1].Value + " " + tile.Groups[2].Value)];

    // The order each constructed strategy places, in a broker's words: a price strategy's $50.00 limit for the trading days it waits,
    // 10 of them ending on 6 January and 20 on the 21st, and a book's at the open up to half a typical move over its $100.00 close,
    // for its two mornings.
    static string PlacedAt(string ticker) => NewsOrders.Single(order => order.Ticker == ticker) switch
    {
        { Monthly: true } => $"Buy {ticker} at the open if at or under $101.00",
        _ => $"Buy {ticker} limit $50.00",
    };

    static string UntilOf(string ticker) => NewsOrders.Single(order => order.Ticker == ticker) is { Monthly: false, Window: 20 } ? "21 Jan" : "6 Jan";

    static string CancelOf(string ticker) => "Cancel if placed: b" + PlacedAt(ticker)[1..] + " good until " + UntilOf(ticker);

    // The same order to place, with the shares its account buys: 45 of a book's, one of 22 equal parts of $100,000 at $101.00, for the
    // two days of its range or the one it has left.
    static string PlaceOf(string ticker, string left) => $"Buy 45 {ticker} at the open if at or under $101.00; above it, a limit at $101.00 {left}; under $96.00, no trade good until 6 Jan";

    static readonly (int Index, string[] Held, string[] New, string[] Near)[] OrdersOfTheFifth =
    [
        (500, ["IMPA", "PULA", "QUAA"], ["HEVA"], []),
        (400, ["BROB", "DIPB", "PULB", "QUAB"], ["HEVB", "IMPB"], []),
        (600, ["DRIC", "HEVC", "IMPC", "QUAC"], [], ["DIPC"]),
    ];

    [Fact]
    public async Task OrdersSaysWhichOrdersTheMorningsNewsHoldsBackToCancelAndGivesEveryOtherItsNews()
    {
        using var store = await OrderNewsStore();
        var lines = MorningAnswers.ToDictionary(answer => answer.Ticker, answer => answer.Line, StringComparer.Ordinal);

        await ChangesOf(store, OrderReadNight);

        // The evening the orders are placed, with no morning's read started by the scheduler: the page says nothing of the news.
        var evening = await PagesAt(store, "paper/orders", InNewYork(OrderReadNight, 21, 30));

        foreach (var (index, held, placed, near) in OrdersOfTheFifth)
        {
            var rules = TabOf(evening[index], "rules");

            Assert.Equal(held.Where(ticker => UntilOf(ticker) == "6 Jan").Concat(placed).Order(StringComparer.Ordinal), OrdersIn(rules, OrderChanges.NewOrders).Select(row => row.Ticker));
            Assert.Equal(near.Concat(held.Where(ticker => ticker == "DIPB")), OrdersIn(rules, OrderChanges.CouldFill).Select(row => row.Ticker));
            Assert.DoesNotContain(OrderNewsLine.Class, evening[index], StringComparison.Ordinal);
            Assert.DoesNotContain(SinglePageApp.HeldList, evening[index], StringComparison.Ordinal);
            Assert.DoesNotContain("oc-told", evening[index], StringComparison.Ordinal);
        }

        // Once the scheduler starts a read, each new order and each that could fill says when it is read, and stands as it stood.
        ScheduledTasksTests.Written(store.Root, ["read\t2027-01-05T00:00:00Z\twindows", "task\tEquityBrief fill check\ton\t-\t0\tweekly|2026-12-28T13:30:00Z|62"], [], []);

        var promised = await PagesAt(store, "paper/orders", InNewYork(OrderReadNight, 21, 45));

        foreach (var (index, held, placed, near) in OrdersOfTheFifth)
        {
            var (rules, before) = (TabOf(promised[index], "rules"), TabOf(evening[index], "rules"));

            Assert.All(OrdersNews(rules, OrderChanges.NewOrders).Concat(OrdersNews(rules, OrderChanges.CouldFill)), said => Assert.EndsWith(": News to be read at 8:30 am on 5 Jan", said, StringComparison.Ordinal));
            Assert.Equal(Copied(before), Copied(rules));
            Assert.Equal(StripOf(before), StripOf(rules));
            Assert.DoesNotContain(SinglePageApp.HeldList, promised[index], StringComparison.Ordinal);
        }

        Assert.Equal(["PICA: News to be read at 8:30 am on 5 Jan"], OrdersNews(TabOf(promised[500], "picker"), OrderChanges.NewOrders));
        Assert.Equal(["PARA: News to be read at 8:30 am on 5 Jan"], OrdersNews(TabOf(promised[500], "partner"), OrderChanges.NewOrders));

        // The morning's read: 11 of the strategies' 21 orders held.
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        var pages = await PagesAt(store, "paper/orders", InNewYork(OrderReadDay, 8, 50));
        var sent = await PagesAt(store, "paper/orders", InNewYork(OrderReadDay, 8, 52), asSent: true);
        var everyLine = new List<string>();

        foreach (var (index, held, placed, near) in OrdersOfTheFifth)
        {
            var rules = TabOf(pages[index], "rules");

            // Each held order in the one list saying so with its reason, and in no other.
            Assert.Equal(held.Select(ticker => ticker + ": " + lines[ticker]), OrdersNews(rules, SinglePageApp.HeldList));
            Assert.Equal(placed.Select(ticker => ticker + ": " + lines[ticker]), OrdersNews(rules, OrderChanges.NewOrders));
            Assert.Equal(near.Select(ticker => ticker + ": " + lines[ticker]), OrdersNews(rules, OrderChanges.CouldFill));
            Assert.Empty(OrdersIn(rules, SinglePageApp.AgainList));
            Assert.Equal(
                [$"{held.Length} held back by the news: cancel", $"{placed.Length} new orders to place", "0 filled: set their exits", "0 sold", "0 to remove", $"{near.Length} could fill at the next open"],
                StripOf(rules));

            // Its own copy takes each held one back and never places it.
            string[] copied = [.. held.Select(CancelOf), .. placed.Select(ticker => PlaceOf(ticker, "for 2 days"))];

            Assert.Equal(copied.Order(StringComparer.Ordinal), Copied(rules));
            everyLine.AddRange(copied.Prepend(Universes.Of(FormattableString.Invariant($"{index}")).Name));

            // The page as it is sent says the same words, a sentence several rows state alike set apart in its place.
            foreach (var list in new[] { SinglePageApp.HeldList, OrderChanges.NewOrders, OrderChanges.CouldFill })
            {
                Assert.Equal(OrdersNews(rules, list), OrdersNews(TabOf(sent[index], "rules"), list).Select(line => line.Replace(" · ", ". ", StringComparison.Ordinal)));
            }
        }

        // The copy of all three holds every index's, the same whichever index the page reads.
        Assert.All(pages.Values, page => Assert.Equal(everyLine.Order(StringComparer.Ordinal), CopiedAll(TabOf(page, "rules"))));

        // One held order whole, with what to do about it above the list.
        var pula = Assert.Single(OrdersIn(TabOf(pages[500], "rules"), SinglePageApp.HeldList), row => row.Ticker == "PULA").Row;

        Assert.Contains("<td data-label=\"Order\" class=\"oc-order\">Buy limit<b>$50.00</b></td><td data-label=\"Good until\">Thu 21 Jan</td></tr>", pula, StringComparison.Ordinal);
        Assert.Contains(" data-state=\"waiting\"", pula, StringComparison.Ordinal);
        Assert.Contains(
            "<span class=\"oc-tag oc-tag-back\">Cancel</span><h3>Held back by the news</h3><span class=\"oc-count\" data-oc-tally data-count-of=\"oc-rules-held-back\" data-count=\"3\">3</span></div>" +
            "<p class=\"oc-glede\">Each was stopped on the morning of Tue 5 Jan by the read of its news, filings and results date, so it buys nothing that day. Cancel it at your broker before the open if you have placed it. It is read again every trading morning until its last day.</p>",
            WebUtility.HtmlDecode(pages[500]), StringComparison.Ordinal);
        Assert.Contains("<small>3 to cancel · 1 to place</small>", pages[500], StringComparison.Ordinal);

        // The picker's orders and its partner's say what was read and are held back by nothing.
        Assert.Equal(["PICA: " + lines["PICA"]], OrdersNews(TabOf(pages[500], "picker"), OrderChanges.NewOrders));
        Assert.Equal(["PARA: " + lines["PARA"]], OrdersNews(TabOf(pages[500], "partner"), OrderChanges.NewOrders));
        Assert.All(new[] { "picker", "partner" }, tab => Assert.DoesNotContain(SinglePageApp.HeldList, TabOf(pages[500], tab), StringComparison.Ordinal));
    }

    // The night of the 5th and the morning of the 6th. Three of the held ones are clear: Impworth's and Quadale's on the second and last
    // morning of their orders, with one day of their range left, and Pulbrook's at the price it waited at.
    [Fact]
    public async Task AnOrderClearTheMorningAfterItWasHeldIsPlacedAgainAndOneHeldAgainIsCancelledAgain()
    {
        using var store = await TradedOrderStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);
        NextNight(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        store.Execute(string.Join("\n", EveryNewsOrder.Where(order => order.Index == "GSPC").Select(order => RowOf("listing", ("ticker", order.Ticker), ("session_date", Day(OrderReadDay)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]")))));
        await ChangesOf(store, OrderReadDay);

        // From the first morning that stopped a buy each evening promises the next read, and the list of the morning gone is gone.
        var evening = await PagesAt(store, "paper/orders", InNewYork(OrderReadDay, 21, 30));

        Assert.Equal(["DIPB: News to be read at 8:30 am on 6 Jan"], OrdersNews(TabOf(evening[400], "rules"), OrderChanges.CouldFill));
        Assert.All(evening.Values, page => Assert.DoesNotContain(SinglePageApp.HeldList, page, StringComparison.Ordinal));
        Assert.All(evening.Values, page => Assert.DoesNotContain(SinglePageApp.AgainList, page, StringComparison.Ordinal));

        var stories = NewsStories();

        stories["DIPA"].Add(NewsOf(NewsOrders.Single(order => order.Ticker == "DIPA"), OrderReadDay, "Dipford cuts its forecast", CutsItsForecast, hour: 20));

        var next = new CallClock(InNewYork(OrderSecondDay, 8, 30));

        await ReadTheMorning(NewsReader(store, next, new StockNews(stories, next), new RulingModel()), OrderSecondDay);

        var lines = SecondMorningAnswers.ToDictionary(answer => answer.Ticker, answer => answer.Line, StringComparer.Ordinal);
        var pages = await PagesAt(store, "paper/orders", InNewYork(OrderSecondDay, 8, 50));

        foreach (var (index, held, again) in new (int, string[], string[])[] { (500, ["DIPA", "PULA"], ["IMPA", "QUAA"]), (400, ["BROB", "DIPB", "QUAB"], ["PULB"]), (600, ["DIPC", "DRIC", "HEVC", "IMPC", "QUAC"], []) })
        {
            var rules = TabOf(pages[index], "rules");

            Assert.Equal(held.Select(ticker => ticker + ": " + lines[ticker]), OrdersNews(rules, SinglePageApp.HeldList));
            Assert.Equal(again.Select(ticker => ticker + ": " + lines[ticker]), OrdersNews(rules, SinglePageApp.AgainList));
            Assert.Empty(OrdersIn(rules, OrderChanges.NewOrders));
            Assert.Equal(
                held.Select(CancelOf).Concat(again.Select(ticker => ticker == "PULB" ? "Buy 200 PULB limit $50.00 good until 21 Jan" : PlaceOf(ticker, "that day"))).Order(StringComparer.Ordinal),
                Copied(rules));
            Assert.Equal(
                (string[])[$"{held.Length} held back by the news: cancel", .. again.Length > 0 ? new[] { $"{again.Length} clear again: place these" } : [], "0 new orders to place"],
                StripOf(rules).TakeWhile(tile => !tile.Contains("filled", StringComparison.Ordinal)));
        }

        // An order clear again is drawn as an order to place is, with its shares, its cost and its money at risk.
        var pulb = Assert.Single(OrdersIn(TabOf(pages[400], "rules"), SinglePageApp.AgainList));

        Assert.EndsWith(
            "<td data-label=\"Order\" class=\"oc-order\">Buy limit<b>$50.00</b></td><td data-label=\"Shares\" class=\"r num\" data-shares data-fact=\"shares\">200</td><td data-label=\"Cost\" class=\"r num\" data-fact=\"cost\">$10,000</td>" +
            "<td data-label=\"At risk if sold at its stop\" class=\"r num\">$600</td><td data-label=\"Good until\">Thu 21 Jan</td></tr>",
            pulb.Row, StringComparison.Ordinal);
        Assert.Contains(
            "<span class=\"oc-tag\">Place</span><h3>Clear again</h3><span class=\"oc-count\" data-oc-tally data-count-of=\"oc-rules-clear-again\" data-count=\"1\">1</span></div>" +
            "<p class=\"oc-glede\">Each was held back by the news the trading day before, and nothing stops it on Wed 6 Jan. Place it again before the open.</p>",
            pages[400], StringComparison.Ordinal);
        // Impstead and Hevstone, clear on the 5th, were bought at that day's open.
        Assert.Contains("<small>3 to cancel · 1 to place · 2 to set</small>", pages[400], StringComparison.Ordinal);
    }

    // A morning that answered every order and held none says none, and one still to answer says nothing yet.
    [Fact]
    public void AMorningThatHoldsNothingBackSaysSoOnlyOnceEveryOrderHasItsAnswer()
    {
        var summary = new OrderSummary(OrderReadNight, [], Checked: false);
        var news = new OrderNewsBook(OrderReadDay, binds: true, toCome: false, new Dictionary<(string, string, string, DateOnly), OrderDayNews>());

        string Rules(MorningOrders? morning) => TabOf(SinglePageApp.OrderChangesCard(summary, OrderReadNight, "GSPC", null, morning), "rules");

        const string None = "<span class=\"oc-none\" data-oc-none=\"held-back\" data-none-of=\"oc-rules-held-back\"><b>Held back by the news:</b> none</span>";

        Assert.Contains(None, Rules(new MorningOrders(news, [], [])), StringComparison.Ordinal);
        Assert.Contains("0 held back by the news: cancel", StripOf(Rules(new MorningOrders(news, [], []))));
        Assert.DoesNotContain(SinglePageApp.HeldList, Rules(new MorningOrders(news, [], [], ToCome: 1)), StringComparison.Ordinal);
        Assert.DoesNotContain(SinglePageApp.HeldList, Rules(new MorningOrders(OrderNewsBook.None(OrderReadDay), [], [])), StringComparison.Ordinal);
        Assert.Equal(Rules(null), Rules(new MorningOrders(OrderNewsBook.None(OrderReadDay), [], [])));
        Assert.DoesNotContain(SinglePageApp.HeldList, TabOf(SinglePageApp.OrderChangesCard(summary, OrderReadNight, "GSPC", null, new MorningOrders(news, [], [])), "picker"), StringComparison.Ordinal);
    }
}
