using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The three books' own cards on Plans, the page of the stock each chose and that page's brief, over the constructed store at the five
// moments an order placed on the evening of 4 January can stand in: that evening, the morning of the 5th once its news is read, its
// evening, the morning of the 6th, and its evening.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public partial class FixtureExpectations
{
    static async Task AtEachMomentOfTheBooksOrders(Func<TemporaryStore, int, DateTimeOffset, Task> drawn)
    {
        using var store = await PagedOrderStore();

        async Task Read(DateOnly morning)
        {
            var clock = new CallClock(InNewYork(morning, 8, 30));

            await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), morning);
        }

        await ChangesOf(store, OrderReadNight);
        await drawn(store, 0, InNewYork(OrderReadNight, 21, 30));
        await Read(OrderReadDay);
        await drawn(store, 1, InNewYork(OrderReadDay, 8, 50));
        await TheNightAfter(store);
        await drawn(store, 2, InNewYork(OrderReadDay, 21, 30));
        await Read(OrderSecondDay);
        await drawn(store, 3, InNewYork(OrderSecondDay, 8, 50));
        await TheNightAfterTheLastMorning(store);
        await drawn(store, 4, InNewYork(OrderSecondDay, 21, 30));
    }

    // Where each book's one stock stands at the five moments, by hand from what the two mornings answered of it: three were clear on the
    // first, two on the second alone, and four on neither.
    static readonly (string Tickers, string[] Stands)[] BooksOrdersStand =
    [
        ("HEVA HEVB IMPB", ["placed", "placed", "bought", "bought", "bought"]),
        ("IMPA QUAA", ["placed", "held first", "waits", "waits", "bought"]),
        ("QUAB HEVC IMPC QUAC", ["placed", "held first", "waits", "held last", "never bought"]),
    ];

    const string OneImproved = "Tonight 1 company's business improved on a new report. ";
    const string NoneFlagged = "; 0 more are flagged from their results release and wait for their filing.";
    const string ItsFiling = "Its filing of 4 Jan lifted it to 8 of 9 apply.";
    const string ChosenOnTheFourth = "Chosen on 4 Jan; it holds one trade a stock.";
    const string FilingConfirmed = "To buy at tomorrow's open 1 its filing confirmed the improvement";
    const string NoFilingLifted = "To buy at tomorrow's open 0 no new filing lifted one over the bar";

    // What a book's card says of its one stock where it stands so: its line in the strategies' table, how many it counts as held and as
    // to buy, the tile of the same count, its summary, its stock's own row, and the line naming a stock never bought. The trading days
    // to its next reshuffle are counted from the night drawn.
    static string[] CardSays(string family, string ticker, string stands, int days) => (family, stands) switch
    {
        (ImprovingRule.Name, "placed") => ["1 pick tonight. 0 flagged, waiting for the filing.", "0 held", FilingConfirmed,
            OneImproved + "1 is to buy at tomorrow's open" + NoneFlagged, "To buy inside its price range " + ItsFiling, ""],
        (ImprovingRule.Name, "held first") => ["1 pick tonight, held back by the news on 5 Jan. 0 flagged, waiting for the filing.", "0 held", FilingConfirmed + ", held back by the news on 5 Jan",
            OneImproved + "1 is to buy at tomorrow's open, held back by the news on 5 Jan" + NoneFlagged, "Chosen tonight " + ItsFiling + " Not bought: held back by the news on 5 Jan.", ""],
        (ImprovingRule.Name, "waits") => ["0 picks tonight. 0 flagged, waiting for the filing. 1 chosen earlier is still to buy.", "0 held", FilingConfirmed,
            OneImproved + "1 is to buy at tomorrow's open, chosen on an earlier night" + NoneFlagged, "Chosen earlier, not bought yet " + ChosenOnTheFourth + " Not bought on 5 Jan: held back by the news.", ""],
        (ImprovingRule.Name, "held last") => ["0 picks tonight. 0 flagged, waiting for the filing. 1 chosen earlier is still to buy, held back by the news on 6 Jan.", "0 held", FilingConfirmed + ", held back by the news on 6 Jan",
            OneImproved + "1 is to buy at tomorrow's open, chosen on an earlier night, held back by the news on 6 Jan" + NoneFlagged, "Chosen earlier, not bought yet " + ChosenOnTheFourth + " Not bought: held back by the news on 6 Jan.", ""],
        (ImprovingRule.Name, "bought") => ["0 picks tonight. 0 flagged, waiting for the filing.", "1 held", NoFilingLifted,
            OneImproved + "0 are to buy at tomorrow's open" + NoneFlagged, "Bought earlier " + ChosenOnTheFourth, ""],
        (ImprovingRule.Name, _) => ["0 picks tonight. 0 flagged, waiting for the filing.", "0 held", NoFilingLifted,
            OneImproved + "0 are to buy at tomorrow's open" + NoneFlagged, "Not bought The news kept it from buying on both its mornings, so nothing was bought. It is not chosen again until the trade it missed would have ended.",
            ticker + " was not bought: held back by the news on both its mornings."],

        (HeavyweightRule.Name, "placed") => ["1 to buy at tomorrow's open. Reshuffled tonight.", "0 held, 1 to buy", "Holding 0 stocks in 0 of 11 sectors, 1 to buy at tomorrow's open",
            "It holds nothing yet, with 1 to buy at tomorrow's open; it reshuffles next in 20 trading days.", "chosen on 2027-01-04, not bought yet", ""],
        (HeavyweightRule.Name, "held first") => ["1 to buy at tomorrow's open, held back by the news on 5 Jan. Reshuffled tonight.", "0 held, 1 to buy", "Holding 0 stocks in 0 of 11 sectors, 1 to buy at tomorrow's open, held back by the news on 5 Jan",
            "It holds nothing yet, with 1 to buy at tomorrow's open, held back by the news on 5 Jan; it reshuffles next in 20 trading days.", "chosen on 2027-01-04, not bought yet Not bought: held back by the news on 5 Jan.", ""],
        (HeavyweightRule.Name, "waits") => ["1 to buy at tomorrow's open. Next reshuffle in 19 trading days.", "0 held, 1 to buy", "Holding 0 stocks in 0 of 11 sectors, 1 to buy at tomorrow's open",
            "It holds nothing yet, with 1 to buy at tomorrow's open; it reshuffles next in 19 trading days.", "chosen on 2027-01-04, not bought yet Not bought on 5 Jan: held back by the news.", ""],
        (HeavyweightRule.Name, "held last") => ["1 to buy at tomorrow's open, held back by the news on 6 Jan. Next reshuffle in 19 trading days.", "0 held, 1 to buy", "Holding 0 stocks in 0 of 11 sectors, 1 to buy at tomorrow's open, held back by the news on 6 Jan",
            "It holds nothing yet, with 1 to buy at tomorrow's open, held back by the news on 6 Jan; it reshuffles next in 19 trading days.", "chosen on 2027-01-04, not bought yet Not bought: held back by the news on 6 Jan.", ""],
        (HeavyweightRule.Name, "bought") => [$"1 holding. Next reshuffle in {days} trading days.", "1 held, 0 to buy", "Holding 1 stock in 1 of 11 sectors",
            $"It holds 1 stock in 1 of 11 sectors; it reshuffles next in {days} trading days.", "held since 2027-01-04, 0.0% in price", ""],
        (HeavyweightRule.Name, _) => ["0 holdings. Next reshuffle in 18 trading days.", "0 held, 0 to buy", "Holding 0 stocks in 0 of 11 sectors",
            "It holds nothing tonight; it reshuffles next in 18 trading days.", "", ticker + " was not bought: held back by the news on both its mornings."],

        (_, "placed") => ["1 to buy at tomorrow's open. Reshuffled tonight.", "0 held, 1 to buy", "Holding 0 of 22 stocks, 1 to buy at tomorrow's open",
            "It holds nothing yet, with 1 to buy at tomorrow's open. It reshuffles next in 19 trading days.", "not bought yet Bought at the next open, inside its price range.", ""],
        (_, "held first") => ["1 to buy at tomorrow's open, held back by the news on 5 Jan. Reshuffled tonight.", "0 held, 1 to buy", "Holding 0 of 22 stocks, 1 to buy at tomorrow's open, held back by the news on 5 Jan",
            "It holds nothing yet, with 1 to buy at tomorrow's open, held back by the news on 5 Jan. It reshuffles next in 19 trading days.", "not bought yet Not bought: held back by the news on 5 Jan.", ""],
        (_, "waits") => ["1 to buy at tomorrow's open. Next reshuffle in 18 trading days.", "0 held, 1 to buy", "Holding 0 of 22 stocks, 1 to buy at tomorrow's open",
            "It holds nothing yet, with 1 to buy at tomorrow's open. It reshuffles next in 18 trading days.", "not bought yet Not bought on 5 Jan: held back by the news. Bought at the next open, inside its price range.", ""],
        (_, "held last") => ["1 to buy at tomorrow's open, held back by the news on 6 Jan. Next reshuffle in 18 trading days.", "0 held, 1 to buy", "Holding 0 of 22 stocks, 1 to buy at tomorrow's open, held back by the news on 6 Jan",
            "It holds nothing yet, with 1 to buy at tomorrow's open, held back by the news on 6 Jan. It reshuffles next in 18 trading days.", "not bought yet Not bought: held back by the news on 6 Jan.", ""],
        (_, "bought") => ["1 holding. Next reshuffle in 17 trading days.", "1 held, 0 to buy", "Holding 1 of 22 stocks",
            "It holds 1 stock of 22, each with strong fundamentals and a price at or below its own usual. It reshuffles next in 17 trading days.", "0.0% in price Bought at 100.00 on 6 Jan.", ""],
        _ => ["0 holdings. Next reshuffle in 17 trading days.", "0 held, 0 to buy", "Holding 0 of 22 stocks",
            "It holds nothing tonight: nothing its last reshuffle chose was bought. It reshuffles next in 17 trading days.", "", ticker + " was not bought: held back by the news on both its mornings."],
    };

    // The same read off a page of Plans.
    static string[] CardDrawn(string page, string family, string ticker)
    {
        static string Spaced(string markup) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(markup, "<[^>]+>", " ")), "\\s+", " ").Trim();

        var line = Regex.Match(page, $"<tr class=\"st-row\" data-setup=\"{family}\".*?</tr>", RegexOptions.Singleline).Value;
        var card = Regex.Match(page, $"<section class=\"family-card [a-z]+-card\" data-family=\"{family}\".*?</section>", RegexOptions.Singleline).Value;
        var row = Regex.Match(card, $"<tr[^>]* data-ticker=\"{ticker}\".*?</tr>", RegexOptions.Singleline).Value;
        var tile = Regex.Match(card, $"<div class=\"hw-tile\"><span class=\"tile-label\">{(family == ImprovingRule.Name ? "To buy" : "Holding<")}.*?</div>", RegexOptions.Singleline).Value;

        string Of(string pattern) => Spaced(Regex.Match(row, pattern, RegexOptions.Singleline).Value);

        string Counted(string of) => Regex.Match(card, $"^<section [^>]* data-{of}=\"([0-9]+)\"").Groups[1].Value;

        return
        [
            Spaced(Regex.Matches(line, "<td.*?</td>", RegexOptions.Singleline)[2].Value),
            family == ImprovingRule.Name ? Counted("holding") + " held" : Counted("holdings") + " held, " + Counted("to-buy") + " to buy",
            Spaced(tile),
            Spaced(Regex.Match(card, "<p class=\"card-summary\".*?</p>", RegexOptions.Singleline).Value),
            row.Length == 0 ? string.Empty
                : family == ImprovingRule.Name ? Of("<td class=\"improving-status\".*?(?=<span class=\"exit-line|</td>)")
                : family == HeavyweightRule.Name ? (Regex.Match(row, " title=\"([^\"]+)\"").Groups[1].Value + ", " + Of("<td class=\"r num heavyweight-since\">.*?</td>") + " " + Of("<span class=\"exit-note\" data-not-bought>.*?</span>")).Trim()
                : Regex.Replace(Of("<td class=\"r num quality-since\">.*?</td>") + " " + Of("<span class=\"quality-bought\">.*?</span>"), " (Sells at the close if|It sells at the close of) .*$", string.Empty),
            Spaced(string.Concat(Regex.Matches(card, "<p class=\"family-note book-never-bought\".*?</p>", RegexOptions.Singleline).Select(match => match.Value))),
        ];
    }

    // What the stock's own page says of the book under its heading, and what its brief says: its chip's state and words, and how the
    // brief's summary ends. The S&P 400's and 600's sector heavyweights have no line on a stock's page.
    static string[] StockSays(string family, string index, string stands)
    {
        var (name, heavyweight) = (StrategyNames.Of(family), family == HeavyweightRule.Name);
        var kept = stands switch { "held first" => "the news keeps it from buying on 5 Jan", "waits" => "the news kept it from buying on 5 Jan", "held last" => "the news keeps it from buying on 6 Jan", _ => null };
        var note = (family, stands) switch
        {
            (HeavyweightRule.Name, _) when index != "GSPC" => "",
            (HeavyweightRule.Name, "placed") => "The sector heavyweights chose it on 2027-01-04 as the leader of Financials and buy it only inside its price range, at the next open or within 2 days.",
            (HeavyweightRule.Name, _) => "Held by the sector heavyweights since 2027-01-04 as the leader of Financials, while it leads.",
            (_, "never bought") => "",
            (ImprovingRule.Name, "placed") => "Fundamentals buys it only inside its price range, at the next open or within 2 days: its filing of 2027-01-04 lifted its score to 8 of 9 apply, from 5 of 9.",
            (ImprovingRule.Name, "held first") => "Fundamentals chose it, and the news keeps it from buying on 5 Jan: its filing of 2027-01-04 lifted its score to 8 of 9 apply, from 5 of 9.",
            (ImprovingRule.Name, "bought") => $"Fundamentals bought it on {(index == "GSPC" ? "2027-01-06" : "2027-01-05")} and keeps it while its score stays at 7 in every 9 of the checks that apply or more.",
            (QualityRule.Name, "placed") => "Quality at a fair price chose it on 2027-01-04 and buys it only inside its price range, at the next open or within 2 days.",
            (QualityRule.Name, "bought") => "Held by Quality at a fair price since 2027-01-06, while it qualifies at each month's reshuffle.",
            _ => $"{name} chose it on 2027-01-04 and has not bought it yet: {kept}.",
        };

        // A book of filings or of quality has its pick named on its own night; the sector heavyweights have none the brief draws.
        return stands switch
        {
            "placed" when !heavyweight => [note, $"bought|{name}: bought at the next trading day's open, inside its price range", $"Tonight {name} picked it."],
            "held first" when !heavyweight => [note, $"bought|{name}: chosen, not bought yet: {kept}", $"Tonight {name} picked it."],
            "bought" => [note, $"held|{name}: in its holdings", $"Tonight it is in the {name} setup's holdings."],
            "never bought" => [note, $"not-held|{name}: not in its holdings", "Tonight no setup is one step from it."],
            _ => [note, $"waits|{name}: chosen, not bought yet{(kept is null ? string.Empty : ": " + kept)}", $"The {name} setup chose it and has not bought it yet."],
        };
    }

    static string[] StockDrawn(string page, string chart, string family)
    {
        var brief = WebUtility.HtmlDecode(Regex.Match(chart, "<div class=\"brief-read\".*?<p class=\"brief-foot\">", RegexOptions.Singleline).Value);
        var chip = Regex.Match(brief, $"data-family=\"{family}\" data-state=\"([^\"]+)\"><span[^>]*></span>([^<]*)</span>");
        var summary = Regex.Match(brief, "<p class=\"brief-summary\" data-summary>(.*?)</p>").Groups[1].Value;

        return
        [
            TextOf(Regex.Match(page, "<p class=\"listed-under (heavyweight|improving|quality)-held\".*?</p>", RegexOptions.Singleline).Value),
            chip.Groups[1].Value + "|" + chip.Groups[2].Value,
            summary[(summary.LastIndexOf(". ", summary.Length - 2, StringComparison.Ordinal) + 2)..],
        ];
    }

    // The walks over whole pages, in a class of their own so they run beside the rest of the suite and not after it.
    public partial class OrderNewsPages
    {
        [Fact]
        public Task EachBooksCardItsStocksPageAndItsBriefTellAHoldingFromAStockItsAccountHasStillToBuyOrNeverBought() =>
            AtEachMomentOfTheBooksOrders(async (store, moment, at) =>
            {
                using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
                using var client = host.CreateClient();
                var plans = new Dictionary<string, string>(StringComparer.Ordinal);
                var seen = 0;

                foreach (var order in NewsOrders.Where(order => order.Monthly))
                {
                    var universe = "?universe=" + (order.Index switch { "GSPC" => "500", "MID" => "400", _ => "600" });
                    var stands = BooksOrdersStand.Single(one => one.Tickers.Split(' ').Contains(order.Ticker)).Stands[moment];
                    var page = plans.TryGetValue(order.Index, out var read) ? read : plans[order.Index] = await client.GetStringAsync("/screens/tonight" + universe);

                    var (stock, chart) = (await client.GetStringAsync($"/screens/name/{order.Ticker}{universe}"), await client.GetStringAsync($"/screens/chart/{order.Ticker}{universe}"));

                    string Lines(string[] said) => string.Join('\n', [order.Ticker, .. said]);

                    Assert.Equal(Lines(CardSays(order.Family, order.Ticker, stands, 20 - (moment / 2))), Lines(CardDrawn(page, order.Family, order.Ticker)));
                    Assert.Equal(Lines(StockSays(order.Family, order.Index, stands)), Lines(StockDrawn(stock, chart, order.Family)));

                    // What the stock's own chart page says is coming up on 6 January, its order's last day, which no evening after it draws.
                    Assert.Equal(
                        stands is "bought" or "never bought" ? [] : new[] { (stands switch { "held first" => LastDaySays(order, "5 Jan", "100.00"), "held last" => LastDaySays(order, "6 Jan", "100.00"), _ => LastDaySays(order, null, "100.00") }).Replace(" Its price now is $100.00", string.Empty, StringComparison.Ordinal) },
                        Regex.Matches(chart, "<li data-due-kind=\"last-day\" data-on=\"2027-01-06\">.*?<span>(.*?)<small>", RegexOptions.Singleline).Select(line => WebUtility.HtmlDecode(line.Groups[1].Value)));
                    seen++;
                }

                Assert.Equal(9, seen);
            });
    }

    // How many of the stocks a card counts the news holds back, within the sentence that counts them; what a card and a stock's page say
    // of one its account has not bought; and what they say of one its order ended without buying.
    [Fact]
    public void WhatTheNewsKeepsABookFromBuyingIsSaidWithinTheSentenceThatCountsIt()
    {
        static OrderNewsSaid Said(bool held) => new(OrderReadDay, held ? OrderMorning.HeldState : OrderMorning.ClearState, []);

        Assert.Equal(
            ["", ", held back by the news on 5 Jan", ", 1 of them held back by the news on 5 Jan", ", both held back by the news on 5 Jan", ", 2 of them held back by the news on 5 Jan", ", all 3 held back by the news on 5 Jan"],
            new[] { (0, 2), (1, 1), (1, 2), (2, 2), (2, 3), (3, 3) }.Select(((int Held, int Of) one) => HeldWords.Among(Enumerable.Range(0, one.Of).Select(at => Said(at < one.Held)), one.Of)));
        Assert.Equal(string.Empty, HeldWords.Among([null, null], 2));

        // Two chosen, one of them bought, on the evening of the 4th.
        Assert.Equal(
            ["1 holding, 1 to buy at tomorrow's open, held back by the news on 5 Jan.", "3 to buy at tomorrow's open, 1 of them held back by the news on 5 Jan.", "2 holdings.", "0 holdings."],
            new[]
            {
                TradeGroupsView.HoldingsWords(2, 1, OrderReadNight, [Said(held: true)]), TradeGroupsView.HoldingsWords(3, 3, OrderReadNight, [Said(held: true), Said(held: false), null]),
                TradeGroupsView.HoldingsWords(2, 0, OrderReadNight), TradeGroupsView.HoldingsWords(0, 0, OrderReadNight),
            });

        // The next morning's news before one gone by, and neither where neither held it.
        Assert.Equal(
            [("Not bought: held back by the news on 5 Jan.", "the news keeps it from buying on 5 Jan"), ("Not bought on 31 Dec: held back by the news.", "the news kept it from buying on 31 Dec"), (null, null)],
            new (OrderNewsSaid?, DateOnly?)[] { (Said(held: true), new DateOnly(2026, 12, 31)), (Said(held: false), new DateOnly(2026, 12, 31)), (Said(held: false), null) }
                .Select(((OrderNewsSaid? Next, DateOnly? HeldOn) one) => (HeldWords.NotBought(one.Next, one.HeldOn), HeldWords.KeptOut(one.Next, one.HeldOn))));

        // An order ended by its news or by its range, and one ended by neither named by no card.
        Assert.Equal(
            ["ABC was not bought: held back by the news on both its mornings.", "ABC was not bought: opened above its range.", "ABC was not bought: opened below its range."],
            new[] { HeldWords.BothMornings, Core.Loop.BuyRanges.NotBoughtWords(Core.Loop.BuyRanges.Above), Core.Loop.BuyRanges.NotBoughtWords(Core.Loop.BuyRanges.Below) }.Select(why => HeldWords.NeverBought("ABC", why)));
    }
}
