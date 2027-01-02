using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Cards;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The operator's own trades in money: the shares recorded with a trade or added later, what each cost and came to with totals that add
// up, and the day's money of them on a line of its own.
// see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
public sealed partial class ReadSurface
{
    // Four trades of the operator's on the S&P 500 drawn at the close of 2 October: twelve and a half shares bought at $50 that stand at $52; one at $20
    // standing at $19 with no shares recorded; 3 shares bought at $33.333 and sold at $30; and 4 shares bought the Monday after.
    static async Task<TemporaryStore> OwnTradesStore()
    {
        var store = await PaperVariantsStore();

        store.Execute(
            "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap, exit_price, exit_date, shares) VALUES "
            + "('YT', '2026-09-30T15:00:00Z', 'GSPC', 'pullback', '2026-09-29', NULL, '50', '2026-09-30', 0, 1, '45', '60', NULL, 20, NULL, NULL, '12.5'), "
            + "('YA', '2026-10-01T15:00:00Z', 'GSPC', 'breakout', '2026-09-30', NULL, '20', '2026-10-01', 0, 1, '18', NULL, '2', 63, NULL, NULL, NULL), "
            + "('YB', '2026-09-30T16:00:00Z', 'GSPC', 'breakout', '2026-09-29', NULL, '33.333', '2026-09-30', 0, 1, '29', NULL, '2', 63, '30', '2026-10-01', '3'), "
            + "('YC', '2026-10-02T22:00:00Z', 'GSPC', 'breakout', '2026-10-02', NULL, '10', '2026-10-05', 0, 1, '9', NULL, '1', 63, NULL, NULL, '4');");

        foreach (var (ticker, session, close) in new[]
        {
            ("YT", "2026-09-30", "50"), ("YT", "2026-10-01", "51"), ("YT", TheSwitch, "52"), ("YA", "2026-10-01", "20"), ("YA", TheSwitch, "19"),
            ("YB", "2026-09-30", "33"), ("YB", "2026-10-01", "30"), ("YB", TheSwitch, "29"), ("YC", TheSwitch, "9.5"),
        })
        {
            PickBar(store, ticker, session, close);
        }

        return store;
    }

    static string OwnRow(string page, string ticker) =>
        Regex.Match(page, $"<tr data-ticker=\"{ticker}\"[^>]*data-row-of=\"paper-yours-[a-z]+\".*?</tr>", RegexOptions.Singleline).Value;

    // A cell's words by the heading it stands under, a press in it left out.
    static string OwnCell(string row, string heading) =>
        WordsOf(Regex.Replace(Regex.Match(row, $"<td data-l=\"{Regex.Escape(heading)}\"[^>]*>(.*?)</td>", RegexOptions.Singleline).Groups[1].Value, "<details.*?</details>", string.Empty, RegexOptions.Singleline)).Trim();

    [Fact]
    public async Task YourTradesSayWhatEachCostAndCameToAndTheirTotalsAddUp()
    {
        using var store = await OwnTradesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var sent = await client.GetStringAsync("/screens/paper/mine?universe=500");
        var page = WebUtility.HtmlDecode(sent);

        string[] Told(string ticker, bool sold) =>
            [.. new[] { "Shares", "Cost", sold ? "Sold for" : "Worth now", "Gain or loss" }.Select(heading => Regex.Replace(OwnCell(OwnRow(page, ticker), heading), @"\s+", " "))];

        // Twelve and a half shares at $50 cost $625 and stand at $650. 3 shares at $33.333 cost $99.999, a hundred to the cent, and sold for $90.
        Assert.Equal(["12.5", "$625.00", "$650.00", "+$25.00 +4.0% in price, so far"], Told("YT", sold: false));
        Assert.Equal(["3", "$100.00", "$90.00", "-$10.00 -10.0% in price"], Told("YB", sold: true));

        // A sale the operator recorded is told as theirs, and never as a rule's exit.
        Assert.Equal("You sold it", OwnCell(OwnRow(page, "YB"), "How it ended"));

        // One with no shares recorded says so and keeps its per cent, and one bought after the close drawn is worth nothing yet.
        Assert.Equal([MarkRenderer.SharesNotRecorded, "-", "-", "-5.0% in price, so far"], Told("YA", sold: false));
        Assert.Equal(["4", "$40.00", "-", MarkRenderer.FromItsFirstClose], Told("YC", sold: false));

        // Each list's total is its counted rows', and the line over both is the two added: $25 held and $10 lost, $15 on $725.
        var totals = Regex.Matches(page, "<tr class=\"yours-total\" data-total>.*?</tr>", RegexOptions.Singleline).Select(row => Regex.Replace(WordsOf(row.Value), @"\s+", " ").Trim()).ToArray();

        Assert.Equal(["Total of the 1 counted in dollars $625.00 $650.00 +$25.00 +4.0%", "Total $100.00 $90.00 -$10.00 -10.0%"], totals);

        var said = Regex.Replace(WordsOf(Regex.Match(page, "<div class=\"yours-money\".*?</div>", RegexOptions.Singleline).Value), @"\s+", " ").Trim();

        Assert.Contains("Gain or loss in all: +$15.00 , +2.1% . 2 trades cost $725.00 and came to $740.00.", said, StringComparison.Ordinal);
        Assert.Contains("On the 1 sold: -$10.00 . On 1 of the 3 still open, at the last closing prices: +$25.00 .", said, StringComparison.Ordinal);
        Assert.Contains(MarkRenderer.NoCostsNoDividends + " 1 trade has no shares recorded and is in no dollar total. 1 trade bought since the last close counts from its first close.", said, StringComparison.Ordinal);

        // Every trade carries the press that adds its shares or puts them right, the sold one too.
        foreach (var (ticker, at, words) in new[] { ("YT", "2026-09-30T15:00:00Z", "Correct shares"), ("YA", "2026-10-01T15:00:00Z", "Record shares"), ("YB", "2026-09-30T16:00:00Z", "Correct shares") })
        {
            Assert.Matches($"<form class=\"card-press\" method=\"post\" action=\"{SinglePageApp.SharesPostRoute}{ticker}/{at}\">.*?<button type=\"submit\">{words}</button></form>", OwnRow(page, ticker));
        }

        // The account's own line, which its settings size, is told apart from what the operator bought.
        // It stands under a heading of its own, beneath what the trades really came to.
        Assert.Contains("sized by your account's settings and not by the shares you recorded: return", page, StringComparison.Ordinal);
        Assert.Matches("<div class=\"paper-yours\"[^>]*><h3>If your account settings had chosen the number of shares</h3><p>", page);
        Assert.Single(Regex.Matches(page, MarkRenderer.SizedByYourSettings));
        Assert.InRange(page.IndexOf("Gain or loss in all:", StringComparison.Ordinal), 0, page.IndexOf(MarkRenderer.SizedByYourSettings, StringComparison.Ordinal));

        // Nothing of them is on another index, and no broker or account number is asked for anywhere on the page.
        Assert.DoesNotContain("yours-money", await client.GetStringAsync("/screens/paper/mine?universe=400"), StringComparison.Ordinal);
        Assert.DoesNotContain("account number", page, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["date", "price", "shares"], Regex.Matches(page, "<input name=\"([a-z]+)\"").Select(input => input.Groups[1].Value).Distinct().Order());

        // The check of every page reads it as drawn and finds nothing, and finds each figure put wrong.
        Assert.True(SiteSweep.IsYourTradesPage(sent));
        Assert.Empty(SiteSweep.YourTradesAdd(sent));

        foreach (var (right, wrong, names) in new[]
        {
            (">$650.00<", ">$651.00<", "YT's gain or loss as $25.00, where what it came to less what it cost is $26.00"),
            (">+$25.00<", ">+$24.00<", "YT's gain or loss as $24.00"),
            (">$625.00<", ">$600.00<", "YT's cost as $600.00, where 12.5 shares at $50.00 cost $625.00"),
            ("data-own-shares=\"3\"", "data-own-shares=\"none\"", "dollars for YB, whose shares are not recorded"),
            ("Gain or loss in all: <span class=\"gain\">+$15.00", "Gain or loss in all: <span class=\"gain\">+$40.00", "says its trades made $40.00"),
            ("came to $740.00", "came to $750.00", "came to $740.00"),
        })
        {
            Assert.Contains(right, sent, StringComparison.Ordinal);
            Assert.Contains(SiteSweep.YourTradesAdd(sent.Replace(right, wrong, StringComparison.Ordinal)), found => found.Contains(names, StringComparison.Ordinal));
        }

        // A total put wrong by itself, and one left out.
        var total = Regex.Match(sent, "<tr class=\"yours-total\" data-total>.*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains(SiteSweep.YourTradesAdd(sent.Replace(total, total.Replace("$650.00", "$655.00", StringComparison.Ordinal), StringComparison.Ordinal)), found => found.Contains("open list draws a total its rows do not add up to", StringComparison.Ordinal));
        Assert.Contains(SiteSweep.YourTradesAdd(sent.Replace(total, string.Empty, StringComparison.Ordinal)), found => found.Contains("open list draws no total", StringComparison.Ordinal));
    }

    // With ten shares recorded for the one that had none, both trades held are counted: $625 and $200 stand at $650 and $190. And the
    // press on a trade says it adds its shares where none are recorded, and puts them right where some are.
    [Fact]
    public async Task AListsTotalAddsEveryTradeItCountsAndThePressSaysWhatItDoesToATradesShares()
    {
        using var store = await OwnTradesStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        static string Folded(string page, string ticker) => Regex.Match(OwnRow(page, ticker), "<details class=\"yours-fix\"><summary>(.*?)</summary>").Groups[1].Value;

        var before = await client.GetStringAsync("/screens/paper/mine?universe=500");

        Assert.Equal(("Correct", "Add them"), (Folded(before, "YT"), Folded(before, "YA")));

        store.Execute("UPDATE taken_trade SET shares = '10' WHERE ticker = 'YA';");

        using var later = new Host(store.Root);
        using var again = later.CreateClient();
        var page = WebUtility.HtmlDecode(await again.GetStringAsync("/screens/paper/mine?universe=500"));
        var total = Regex.Match(page, "<tr class=\"yours-total\" data-total>.*?</tr>", RegexOptions.Singleline).Value;

        Assert.Equal("Total of the 2 counted in dollars $825.00 $840.00 +$15.00 +1.8%", Regex.Replace(WordsOf(total), @"\s+", " ").Trim());
        Assert.Equal("Correct", Folded(page, "YA"));
    }

    // Of the trades none of which has its shares recorded no dollar is drawn and no total, and what is left out is said.
    [Fact]
    public async Task TradesWithNoSharesRecordedDrawNoDollarsAndNoTotal()
    {
        using var store = await OwnTradesStore();

        store.Execute("UPDATE taken_trade SET shares = NULL;");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/paper/mine?universe=500");

        Assert.DoesNotContain("yours-total", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Gain or loss in all", page, StringComparison.Ordinal);
        Assert.Contains("data-own-counted=\"0\" data-own-cost=\"0.00\"", page, StringComparison.Ordinal);
        Assert.Contains("4 trades have no shares recorded and are in no dollar total.", page, StringComparison.Ordinal);
        Assert.Empty(SiteSweep.YourTradesAdd(page));
    }

    // The shares typed with a trade are kept with it, parts of a share among them; left empty the trade is recorded without them; and
    // they are added or put right afterwards on an open trade and a sold one, moving no other figure of either.
    [Fact]
    public async Task TheSharesOfATradeAreRecordedWithItAndAddedOrPutRightLater()
    {
        using var store = TakenStore();

        await new DecisionCards(new WaitedClock(UtcAt("2026-10-02T23:50:00Z")), store.DatabaseFile).RunAsync("cards");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var take = $"{SinglePageApp.TakenPostRoute}MID/{IndexNight}/breakout/M1";

        string Shares() => string.Join(";", WatchRows(store, "SELECT IFNULL(shares, 'none') FROM taken_trade ORDER BY taken_at;"));
        string Rest() => string.Join(";", WatchRows(store, "SELECT json_array(ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap, exit_price, exit_date, followed_through, ended_on, end_price, end_reason, result) FROM taken_trade ORDER BY taken_at;"));

        // The form asks for them beside the price and the date, and may be left without them.
        Assert.Matches("<label>Fill <input name=\"price\"[^>]*></label> <label>on <input name=\"date\" type=\"date\"></label> <label>Shares <input name=\"shares\" inputmode=\"decimal\"></label> <button type=\"submit\">I bought this</button>", await CardRowOf(client, "MID", "breakout", "M1"));

        // None, fewer than none and words are refused, and nothing is recorded.
        foreach (var (typed, why) in new[] { ("0", "must be above nothing"), ("-3", "must be above nothing"), ("a few", "must be a number, or left empty") })
        {
            var refused = await CardPress(client, take, [("price", "51.25"), ("shares", typed)]);

            Assert.Equal((HttpStatusCode.Conflict, true), (refused.Status, refused.Said.Contains(why, StringComparison.Ordinal)));
            Assert.Equal(string.Empty, Shares());
        }

        var taken = await CardPress(client, take, [("price", "51.25"), ("date", "2026-10-06"), ("shares", "1,012.375")]);

        Assert.Equal((HttpStatusCode.OK, true), (taken.Status, taken.Said.Contains("M1 is taken at 51.25, 1,012.375 shares.", StringComparison.Ordinal)));
        Assert.Equal("1012.375", Shares());
        Assert.Contains("You bought 1,012.375 shares at 51.25 for 2026-10-06.", await CardRowOf(client, "MID", "breakout", "M1"), StringComparison.Ordinal);

        // Put right while it is held: refused without the page's header, as nothing, as words and for a trade not recorded.
        var at = WatchRows(store, "SELECT taken_at FROM taken_trade;").Single();
        var press = $"{SinglePageApp.SharesPostRoute}M1/{at}";
        var before = Rest();

        Assert.Equal(HttpStatusCode.Forbidden, (await CardPress(client, press, [("shares", "7")], fromThePage: false)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await CardPress(client, press, [("shares", "0")])).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await CardPress(client, press, [("shares", "")])).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await CardPress(client, $"{SinglePageApp.SharesPostRoute}M9/{at}", [("shares", "7")])).Status);
        Assert.Equal("1012.375", Shares());

        var corrected = await CardPress(client, press, [("shares", "12.5")]);

        Assert.Equal((HttpStatusCode.OK, true), (corrected.Status, corrected.Said.Contains("M1's trade is recorded as 12.5 shares.", StringComparison.Ordinal)));
        Assert.Equal(("12.5", before), (Shares(), Rest()));

        // And after it has sold, the sale and every other figure standing.
        Assert.Equal(HttpStatusCode.OK, (await CardPress(client, $"{SinglePageApp.ExitPostRoute}M1/{at}", [("price", "55"), ("date", "2026-10-06")])).Status);

        before = Rest();

        Assert.Equal(HttpStatusCode.OK, (await CardPress(client, press, [("shares", "1")])).Status);
        Assert.Equal(("1", before), (Shares(), Rest()));
        Assert.Contains("You bought 1 share at 51.25 for 2026-10-06; you sold at 55.00 on 2026-10-06.", await CardRowOf(client, "MID", "breakout", "M1"), StringComparison.Ordinal);

        // Bought again on a later day, a trade being known by its stock and the second it was recorded in.
        store.Execute("UPDATE taken_trade SET taken_at = '2026-10-06T15:00:00Z';");

        // A trade recorded with the box left empty says its shares are not recorded and offers the press that adds them.
        Assert.Equal(HttpStatusCode.OK, (await CardPress(client, take, [("price", "51.25"), ("date", "2026-10-06"), ("shares", "")])).Status);
        Assert.Equal("1;none", Shares());

        var bare = await CardRowOf(client, "MID", "breakout", "M1");

        Assert.Contains("You bought at 51.25 for 2026-10-06. " + MarkRenderer.SharesNotRecorded + ".", bare, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Record shares</button>", bare, StringComparison.Ordinal);
    }

    // A trade recorded before the shares were asked for stands as it was, with none recorded.
    [Fact]
    public void ATradeRecordedBeforeTheSharesWereAskedForIsKeptAsItWas()
    {
        using var store = new TemporaryStore();
        var adds = SchemaMigrations.All.Single(migration => migration.Sql.Contains("ALTER TABLE taken_trade ADD COLUMN shares", StringComparison.Ordinal));

        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version < adds.Version)]).Apply(store.DatabaseFile);
        store.Execute(YourTrade);

        const string Held = "SELECT json_array(ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap, exit_price, exit_date, followed_through, ended_on, end_price, end_reason, result) FROM taken_trade;";

        var before = WatchRows(store, Held);

        new MigrationRunner(SchemaMigrations.All).Apply(store.DatabaseFile);

        Assert.Single(before);
        Assert.Equal(before, WatchRows(store, Held));
        Assert.Equal("none", WatchRows(store, "SELECT IFNULL(shares, 'none') FROM taken_trade;").Single());
    }

    // What the operator's own trades made on a day, worked by hand: what each stood at less what it stood at the close before, from the
    // buy for one bought that day and to the sale for one sold that day.
    [Fact]
    public void TheDaysMoneyOfYourOwnTradesIsWhatEachMovedBySinceTheCloseBefore()
    {
        static PaperTrade Bought(string ticker, DateOnly on, decimal at, DateOnly? sold = null, decimal? sale = null, decimal? marked = null) =>
            new(ticker, on, at, null, sold, sale, null, 0, MarkedFrom: marked);

        static decimal? Close(string ticker, DateOnly day) => (ticker, day == LaterNight) switch
        {
            ("A", false) => 50m,
            ("A", true) => 52m,
            ("B", true) => 31m,
            ("C", false) => 42m,
            ("C", true) => 47m,
            ("D", _) => 10m,
            ("G", false) => 20m,
            ("H", false) => 51m,
            ("H", true) => 52m,
            _ => null,
        };

        var earlier = NightOfBefore.AddDays(-4);

        // A is held, 10 shares from $50 to $52, $20. B was bought on the day at $30 and closed at $31, 5 shares, $5. C stood at $42 and
        // sold at $44, two and a half shares, $5, whatever it closed at after. D has no shares recorded. E sold the night before and F is bought the
        // day after, so neither moved. G's close is not stored. H was bought at $100 before a split in two, so its shares bought stand at
        // $102 and then $104, 10 of them, $20.
        var day = OwnTrades.Day(
            [
                (Bought("A", earlier, 48m), 10m),
                (Bought("B", LaterNight, 30m), 5m),
                (Bought("C", earlier, 40m, LaterNight, 44m), 2.5m),
                (Bought("D", earlier, 9m), null),
                (Bought("E", earlier, 9m, NightOfBefore, 12m), 100m),
                (Bought("F", LaterNight.AddDays(1), 9m), 100m),
                (Bought("G", earlier, 19m), 3m),
                (Bought("H", earlier, 100m, marked: 50m), 10m),
            ],
            Close,
            NightOfBefore,
            LaterNight);

        Assert.Equal(new OwnDay(Sold: 5m, Held: 45m, SoldCounted: 1, HeldCounted: 3, NoShares: 1, Unread: 1), day);
        Assert.Null(OwnTrades.Day([(Bought("E", earlier, 9m, NightOfBefore, 12m), 100m), (Bought("F", LaterNight.AddDays(1), 9m), 100m)], Close, NightOfBefore, LaterNight));

        // The card draws it on a line of its own beneath the rules' money, which it leaves as it was, and on a night nothing changed too.
        var view = ChangesView(NightChanges.Between(EarlierStates(), LaterStates(), NightOfBefore), (-81m, 58m));
        var without = WebUtility.HtmlDecode(new MarkRenderer().NightChangesCard(view));
        var with = WebUtility.HtmlDecode(new MarkRenderer().NightChangesCard(view with { Own = day }));
        var line = Regex.Match(with, "<p class=\"nc-day\" data-own-day.*?</p>", RegexOptions.Singleline).Value;

        Assert.Equal(without, with.Replace(line, string.Empty, StringComparison.Ordinal));
        Assert.Equal(
            "Your own trades, on the day: sold that day +$5.00 still held +$45.00 together +$50.00 1 trade has no shares recorded and is not counted the price of 1 trade could not be read never added to the rules' money",
            Regex.Replace(WordsOf(line), @"\s+", " ").Trim());
        Assert.DoesNotContain("data-own-day", without, StringComparison.Ordinal);
        Assert.Contains("data-own-day", new MarkRenderer().NightChangesCard(ChangesView([], (0m, 12m)) with { Own = day }), StringComparison.Ordinal);
    }

    // On the page over a store: 3 shares bought that day at $50 that closed at $52.25, $6.75 and the rules' money what it was; with no
    // shares recorded the line says so; and the picker's page and another index's hold none of it.
    [Fact]
    public async Task WhatChangedDrawsYourOwnTradesMoneyApartFromTheRules()
    {
        using var store = SweptNight(TwoNightsOfBoth);

        PickBar(store, "YT", StatesDay, "52.25");

        async Task<(string Own, string Rules)> Lines(string route, string universe)
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();
            var page = WebUtility.HtmlDecode(await client.GetStringAsync(route + "?universe=" + universe));

            return (
                Regex.Replace(WordsOf(Regex.Match(page, "<p class=\"nc-day\" data-own-day.*?</p>", RegexOptions.Singleline).Value), @"\s+", " ").Trim(),
                Regex.Match(page, "<p class=\"nc-day\" data-closed=.*?</p>", RegexOptions.Singleline).Value);
        }

        var bare = await Lines(SinglePageApp.PaperChangedScreen, "400");

        Assert.Equal("Your own trades, on the day: 1 trade has no shares recorded and is not counted", bare.Own);

        store.Execute("UPDATE taken_trade SET shares = '3' WHERE ticker = 'YT';");

        var counted = await Lines(SinglePageApp.PaperChangedScreen, "400");

        Assert.Equal("Your own trades, on the day: still held +$6.75 never added to the rules' money", counted.Own);
        Assert.NotEqual(string.Empty, counted.Rules);
        Assert.Equal(bare.Rules, counted.Rules);
        Assert.Equal(string.Empty, (await Lines(SinglePageApp.PickerChangedScreen, "400")).Own);
        Assert.Equal(string.Empty, (await Lines(SinglePageApp.PaperChangedScreen, "600")).Own);
    }
}
