using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Core.Winners;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The page of a month's winners over three months written here by hand: the ten with their reasons, each reason's box and the year's
// table counting the same rows, the index it shows and the menu's one, an index with no month kept, and the sweep finding each of them
// put wrong; and the bar of an open trade on its stock's page, which is the one Accounts draws.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public partial class ReadSurface
{
    // One winner of a month as its row is kept, its close before the month $100.00.
    static void KeptWinner(TemporaryStore store, string run, string worked, DateOnly month, int place, string ticker, double rose, string reason, string? family = null, params (string Column, object Value)[] more)
    {
        List<(string Column, object Value)> row =
        [
            ("run_id", run), ("index_code", "GSPC"), ("month", Stamp(month)), ("place", place), ("ticker", ticker),
            ("from_session", Stamp(month.AddDays(-1))), ("from_close", "100"), ("to_session", Stamp(month.AddMonths(1).AddDays(-1))), ("to_close", (100 + (rose * 100)).ToString("0.##", CultureInfo.InvariantCulture)),
            ("rose", rose), ("reason", reason), ("up_to", 0), ("opened_under", 0), ("trades", more.Any(one => one.Column == "bought_on") ? 1 : 0), ("read_from", WinnerMonths.ReadFrom(month)), ("worked_at", worked),
            .. more,
        ];

        if (family is not null)
        {
            row.Add(("family", family));
            row.AddRange(more.Any(one => one.Column == "picked_on") ? [] : [("picked_on", Stamp(month.AddDays(1)))]);
        }

        var last = row.GroupBy(one => one.Column, StringComparer.Ordinal).Select(column => column.Last()).ToArray();

        store.Execute(
            $"INSERT INTO month_winner ({string.Join(", ", last.Select(one => one.Column))}) VALUES ("
            + string.Join(", ", last.Select(one => one.Value is string said ? "'" + said.Replace("'", "''", StringComparison.Ordinal) + "'" : Convert.ToString(one.Value, CultureInfo.InvariantCulture))) + ");");
    }

    static readonly DateOnly WinnersDecember = new(2026, 12, 1);

    // December 2026 with all seven reasons among its ten, November with three worked twice, and one of January 2027 off the accounts.
    static TemporaryStore WinnersStore()
    {
        var store = new TemporaryStore().Migrated();
        var (november, december, january) = (new DateOnly(2026, 11, 1), WinnersDecember, new DateOnly(2027, 1, 1));

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '2026-12-31', '[]', 0, '{}', '[]');");
        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at, sector, name) VALUES "
            + "('GSPC', 'AAA', '2020-01-02', NULL, '2020-01-02T21:00:00Z', 'Energy', 'Alpha Inc'), ('MID', 'MMM', '2020-01-02', NULL, '2020-01-02T21:00:00Z', 'Energy', 'Mid Inc'), "
            + "('SML', 'JJJ', '2027-02-01', NULL, '2027-02-01T21:00:00Z', 'Energy', 'Another Company');");
        store.Execute("INSERT INTO long_holding (index_code, period, holding, name, ticker, run_id) VALUES ('GSPC', '2026-09-30', 1, 'Juniper Inc', 'JJJ', 'r'), ('GSPC', '2025-06-30', 1, 'Too Long Ago Inc', 'BBB', 'r');");

        const string First = "2027-01-10T15:00:00Z";
        const string Again = "2027-02-06T22:30:00Z";

        void Dec(int place, string ticker, double rose, string reason, string? family = null, params (string, object)[] more) => KeptWinner(store, "month-winners-1", First, december, place, ticker, rose, reason, family, more);

        Dec(1, "AAA", 0.40, WinnerReasons.Caught, BreakoutRule.Name, ("bought_on", "2026-12-03"), ("paid", "102"), ("made", "3726"));
        Dec(2, "BBB", 0.35, WinnerReasons.NotPicked);
        Dec(3, "CCC", 0.31, WinnerReasons.TooEarly, SetupFamilies.Pullback, ("bought_on", "2026-12-02"), ("paid", "101"), ("sold_on", "2026-12-09"), ("sold_at", "104"), ("made", "-12.4"));
        Dec(4, "DDD", 0.30, WinnerReasons.NoCash, QualityRule.Name, ("stopped_on", "2026-12-04"), ("cash_left", "512.5"));
        Dec(5, "EEE", 0.28, WinnerReasons.HeldBack, DriftRule.Name, ("price", "120"), ("up_to", 1), ("stopped_on", "2026-12-15"), ("held_why", "bad-news"));
        Dec(6, "FFF", 0.27, WinnerReasons.NotReached, SetupFamilies.Pullback, ("price", "95"), ("nearest", "96.5"), ("nearest_on", "2026-12-07"));
        Dec(7, "GGG", 0.26, WinnerReasons.NotPicked);
        Dec(8, "HHH", 0.25, WinnerReasons.TooLate, ImprovingRule.Name, ("bought_on", "2026-12-21"), ("paid", "120"), ("made", "40"));
        Dec(9, "III", 0.24, WinnerReasons.Caught, QualityRule.Name, ("picked_on", "2026-09-30"), ("bought_on", "2026-10-01"), ("paid", "90"), ("made", "3775.5"), ("picker_bought_on", "2026-12-10"));
        Dec(10, "JJJ", 0.22, WinnerReasons.NotPicked);

        // The first working of November had none of them picked, and the one after it replaced every row.
        foreach (var (place, ticker, rose) in new[] { (1, "K1", 0.2), (2, "K2", 0.1), (3, "K3", 0.05) })
        {
            KeptWinner(store, "month-winners-0", "2027-01-09T15:00:00Z", november, place, ticker, rose, WinnerReasons.NotPicked);
        }

        KeptWinner(store, "month-winners-1", First, november, 1, "K1", 0.2, WinnerReasons.Caught, BreakoutRule.Name, ("bought_on", "2026-11-02"), ("paid", "100"), ("made", "1900"));
        KeptWinner(store, "month-winners-1", First, november, 2, "K2", 0.1, WinnerReasons.NotPicked);
        KeptWinner(store, "month-winners-1", First, november, 3, "K3", 0.05, WinnerReasons.TooLate, BreakoutRule.Name, ("bought_on", "2026-11-27"), ("paid", "104"), ("made", "9"));
        KeptWinner(store, "month-winners-2", Again, january, 1, "L1", 0.5, WinnerReasons.Caught, BreakoutRule.Name, ("bought_on", "2027-01-20"), ("paid", "110"), ("made", "3600"), ("started", "[{\"family\":\"pullback\",\"from\":\"2027-01-14\"}]"));

        return store;
    }

    static string SpacedText(string html) => Regex.Replace(Regex.Replace(WebUtility.HtmlDecode(html), "<[^>]+>", " "), "\\s+", " ").Trim();

    // Each of the ten as a reader reads it: its place, its stock, how far it rose, the reason with what happened, and what it made.
    static string[] WinnerLines(string page) =>
    [
        .. Blocks(page, "<div class=\"w-line\".*?</span></div>").Select(line =>
            string.Join(" | ", new[] { "w-stock", "w-rose", "w-what", "w-made" }.Select(cell => SpacedText(Regex.Match(line, $"<span class=\"{cell}\">(?<said>.*?)</span>(?=<span class=\"w-(?:rose|what|made)\">|</div>)", RegexOptions.Singleline).Groups["said"].Value)))),
    ];

    static Dictionary<string, string> WinnerCounts(string cells, string row) =>
        Regex.Matches(cells, row, RegexOptions.Singleline).ToDictionary(cell => cell.Groups["reason"].Value, cell => cell.Groups["count"].Value, StringComparer.Ordinal);

    static string WinnersLineOf(string page, string month) => Regex.Match(page, $"<tr data-winners-month=\"{month}\".*?</tr>", RegexOptions.Singleline).Value;

    // Worked by hand. December's ten hold each reason at least once: 2 caught, 3 never picked and 1 of each other; November's second
    // working 1 caught, 1 never picked and 1 bought too late; January 1 caught: 14 winners in all.
    [Fact]
    public async Task AMonthsTenStandWithOneReasonEachAndTheirBoxesAndTheYearCountTheSameRows()
    {
        using var store = WinnersStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync(SinglePageApp.ServerRouteOf("#/winners?universe=500&month=2026-12")!);

        Assert.Equal(
            [
                $"1 AAA Alpha Inc | Rose +40.0% | Caught {StrategyNames.Of(BreakoutRule.Name)} bought it on 3 Dec at $102.00, when it had risen 2%, and still held it at the end of the month. | Made us +$3,726",
                "2 BBB | Rose +35.0% | Never picked | Made us nothing",
                $"3 CCC | Rose +31.0% | Sold too early {StrategyNames.Of(SetupFamilies.Pullback)} bought it on 2 Dec at $101.00, when it had risen 1%. It sold it on 9 Dec at $104.00. It rose another 26% after that. | Made us -$12",
                $"4 DDD | Rose +30.0% | No cash {StrategyNames.Of(QualityRule.Name)} picked it on 2 Dec. When it could have bought on 4 Dec, its account had $512.50 left, too little for the trade. | Made us nothing",
                $"5 EEE | Rose +28.0% | Held back by the 8:30 check {StrategyNames.Of(DriftRule.Name)} was set to buy it at up to $120.00. The 8:30 check stopped the order on 15 Dec: bad news of its company. | Made us nothing",
                $"6 FFF | Rose +27.0% | Never reached its price {StrategyNames.Of(SetupFamilies.Pullback)} picked it on 2 Dec and waited for $95.00. The lowest it fell was $96.50, on 7 Dec. | Made us nothing",
                "7 GGG | Rose +26.0% | Never picked | Made us nothing",
                $"8 HHH | Rose +25.0% | Bought too late {StrategyNames.Of(ImprovingRule.Name)} bought it on 21 Dec at $120.00, when it had risen 20%, and still held it at the end of the month. | Made us +$40",
                $"9 III | Rose +24.0% | Caught {StrategyNames.Of(QualityRule.Name)} had held it since 1 Oct, from $90.00, and still held it at the end of the month. The AI stock picker bought it on 10 Dec. | Made us +$3,776",
                "10 JJJ Juniper Inc | Rose +22.0% | Never picked | Made us nothing",
            ],
            WinnerLines(page));

        // A stock its index holds today opens its own page; one it holds no longer, and one whose code another company was given since,
        // are named and open none.
        Assert.Contains("<a class=\"name-link\" href=\"#/chart/AAA\">AAA</a>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"w-gone\">BBB</b>", page, StringComparison.Ordinal);
        Assert.Contains("<b class=\"w-gone\">JJJ</b>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Another Company", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Too Long Ago", page, StringComparison.Ordinal);

        // Nor does the code open that other company's page once it has joined an index of its own.
        var later = await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2027, 3, 1, 15, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).WinnersAsync("GSPC", "2026-12");

        Assert.Equal((new WinnerCompany("Alpha Inc", true), new WinnerCompany("Juniper Inc", false)), (later.Companies["AAA"], later.Companies["JJJ"]));

        // The counts stand in one row of boxes over the ten, and each says what its reason means only once it is pressed.
        var boxes = WinnerCounts(page, "data-winners-box=\"(?<reason>[a-z-]+)\" data-count=\"(?<count>[0-9]*)\"");
        Dictionary<string, string> december = new(StringComparer.Ordinal)
        {
            ["caught"] = "2", ["not-picked"] = "3", ["held-back"] = "1", ["not-reached"] = "1", ["no-cash"] = "1", ["too-late"] = "1", ["too-early"] = "1",
        };

        Assert.Equal(december, boxes);
        Assert.True(page.IndexOf("class=\"w-boxes\"", StringComparison.Ordinal) < page.IndexOf("class=\"w-line\"", StringComparison.Ordinal));
        Assert.Equal(7, Regex.Matches(page, "<button type=\"button\" class=\"card-toggle w-box[^>]*aria-expanded=\"false\" aria-controls=\"w-[a-z-]+\">").Count);
        Assert.Equal(7, Regex.Matches(page, "<p class=\"w-means\" id=\"w-[a-z-]+\" hidden>").Count);
        Assert.Equal(
            ["4 of the 14", "4 of the 14", "1 of the 14", "1 of the 14", "1 of the 14", "2 of the 14", "1 of the 14"],
            Regex.Matches(page, "<span data-winners-since=\"[0-9]+\">(.*?) winners since November 2026\\.</span>").Select(said => said.Groups[1].Value));

        // What the two reasons can't show of a past month, as the operator asked it to be said.
        Assert.Contains("The check began in December 2026, so an earlier month can't show it.", SpacedText(page), StringComparison.Ordinal);
        Assert.Contains("For months before January 2027 it comes from one run of the past and could have gone another way", SpacedText(page), StringComparison.Ordinal);

        // The year's table reads as the boxes do, and its foot adds its two months up.
        const string Cells = "data-reason=\"(?<reason>[a-z-]+)\">(?<count>[0-9-]+)</td>";

        Assert.Equal(december, WinnerCounts(WinnersLineOf(page, "2026-12"), Cells));
        Assert.Contains("class=\"me\" aria-current=\"true\"", WinnersLineOf(page, "2026-12"), StringComparison.Ordinal);
        Assert.Equal(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["caught"] = "1", ["not-picked"] = "1", ["held-back"] = "-", ["not-reached"] = "0", ["no-cash"] = "0", ["too-late"] = "1", ["too-early"] = "0" },
            WinnerCounts(WinnersLineOf(page, "2026-11"), Cells));
        Assert.Equal(string.Empty, WinnersLineOf(page, "2027-01"));
        Assert.Equal(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["caught"] = "3", ["not-picked"] = "4", ["held-back"] = "1", ["not-reached"] = "1", ["no-cash"] = "1", ["too-late"] = "2", ["too-early"] = "1" },
            WinnerCounts(Regex.Match(page, "<tr data-winners-all>.*?</tr>", RegexOptions.Singleline).Value, Cells));
        Assert.Contains(">So far in 2026<", page, StringComparison.Ordinal);

        // A month worked over past prices says the day it was worked on, in New York's time.
        Assert.Contains("Worked on 10 Jan 2027, with the settings each strategy ran that day.", SpacedText(page), StringComparison.Ordinal);
        Assert.Empty(SiteSweep.WinnersFaults(page));
    }

    // The page opens on the newest month kept where its address names none or one not kept, a month to November says nothing of the 8:30
    // check, and a month off the accounts says which settings began inside it.
    [Fact]
    public async Task ThePageOpensOnTheNewestMonthAndEachMonthSaysWhatItCannotShow()
    {
        using var store = WinnersStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Opened(string asked) => await client.GetStringAsync("/screens/winners?universe=500" + asked);

        static string Month(string page) => Regex.Match(page, "<section class=\"winners\" data-index=\"GSPC\" data-month=\"([^\"]+)\" data-months=\"3\">").Groups[1].Value;

        var (newest, november) = (await Opened(string.Empty), await Opened("&month=2026-11"));

        Assert.Equal(["2027-01", "2027-01", "2027-01", "2026-11"], new[] { Month(newest), Month(await Opened("&month=2019-04")), Month(await Opened("&month=later")), Month(november) });

        Assert.Equal([$"1 L1 | Rose +50.0% | Caught {StrategyNames.Of(BreakoutRule.Name)} bought it on 20 Jan at $110.00, when it had risen 10%, and still held it at the end of the month. | Made us +$3,600"], WinnerLines(newest));
        Assert.Contains("Only 1 stock of the index rose in January 2027.", SpacedText(newest), StringComparison.Ordinal);
        Assert.Contains($"Settings that began inside the month, so what came before them is not here: {StrategyNames.Of(SetupFamilies.Pullback)} on 14 Jan.", SpacedText(newest), StringComparison.Ordinal);
        Assert.DoesNotContain("Worked on", newest, StringComparison.Ordinal);

        Assert.Contains("data-winners-box=\"held-back\" data-count=\"\" aria-expanded=\"false\" aria-controls=\"w-held-back\"><b>-</b>", november, StringComparison.Ordinal);
        Assert.Contains("Only 3 stocks of the index rose in November 2026.", SpacedText(november), StringComparison.Ordinal);

        // The months either side of the one shown, none before the first or after the last, and every month kept in the list.
        string[] Moves(string page) => [.. Regex.Matches(page, "<a class=\"ap-arrow\" href=\"([^\"]+)\" aria-label=\"([^\"]+)\">").Select(move => move.Groups[2].Value + " " + WebUtility.HtmlDecode(move.Groups[1].Value))];

        Assert.Equal(["The month before, December 2026 #/winners?universe=500&month=2026-12"], Moves(newest));
        Assert.Equal(["The month after, December 2026 #/winners?universe=500&month=2026-12"], Moves(november));
        Assert.Equal(
            ["January 2027", "December 2026", "November 2026"],
            Regex.Matches(newest, "<option value=\"[^\"]+\"[^>]*>([^<]+)</option>").Select(option => option.Groups[1].Value));
        Assert.Empty(SiteSweep.WinnersFaults(newest).Concat(SiteSweep.WinnersFaults(november)));
    }

    // The three boxes mark the index the page shows and the bar's menu is told the same one, the month kept as either is pressed; and an
    // index with no month kept says so and draws no ten.
    [Fact]
    public async Task ItsIndexBoxesAndTheTopMenuAlwaysShowTheSameIndex()
    {
        using var store = WinnersStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var index in Universes.Offered)
        {
            var page = await client.GetStringAsync(SinglePageApp.ServerRouteOf($"#/winners?universe={index.Word}&month=2026-12")!);
            var marked = Regex.Matches(page, "<a data-winners-index=\"([A-Z]+)\"[^>]*aria-current=\"true\"").Select(box => box.Groups[1].Value).ToArray();

            Assert.Equal([index.Code], marked);
            Assert.Equal(3, Regex.Matches(page, "data-winners-index=\"").Count);
            Assert.Contains($"data-page-index=\"{index.Word}\" data-index-route=\"{(index == Universes.Large ? "#/winners?month=2026-12" : "#/winners")}\"", page, StringComparison.Ordinal);
            Assert.Empty(SiteSweep.WinnersFaults(page));

            if (index != Universes.Large)
            {
                Assert.Contains($"No month of the {index.Name} is kept yet. A month is added after the monthly run that follows it.", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
                Assert.Empty(WinnerLines(page));
                Assert.DoesNotContain("w-boxes", page, StringComparison.Ordinal);
            }
        }

        var shown = await client.GetStringAsync("/screens/winners?universe=500&month=2026-12");

        Assert.Contains("href=\"#/winners?universe=400&amp;month=2026-12\"", shown, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#/winners\" data-view=\"winners\">The month's winners</a>", new SinglePageApp().Shell("EquityBrief"), StringComparison.Ordinal);
    }

    // Each of the page's figures and states put wrong in turn, and what the sweep of every page says of it.
    [Fact]
    public async Task TheSweepFindsEachCountAndEachStateOfTheWinnersPagePutWrong()
    {
        using var store = WinnersStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = await client.GetStringAsync("/screens/winners?universe=500&month=2026-12");
        var line = WinnersLineOf(page, "2026-12");

        string[] Put(string from, string to)
        {
            Assert.Contains(from, page, StringComparison.Ordinal);

            return [.. SiteSweep.WinnersFaults(page.Replace(from, to, StringComparison.Ordinal))];
        }

        Assert.Equal(["it shows the S&P 500, and the menu above it the S&P 400"], Put("data-page-index=\"500\"", "data-page-index=\"400\""));
        Assert.Equal(["its boxes mark the S&P 500 as not shown, and it shows the S&P 500"], Put(" aria-current=\"true\"><b>S&amp;P 500</b>", "><b>S&amp;P 500</b>"));
        Assert.Equal(["its boxes mark the S&P 400 as shown, and it shows the S&P 500"], Put("><b>S&amp;P 400</b>", " aria-current=\"true\"><b>S&amp;P 400</b>"));
        Assert.Equal(["it draws 10 winners, 9 of them different stocks"], Put("data-winner=\"BBB\"", "data-winner=\"AAA\""));
        Assert.Equal(["CCC stands at place 4 on line 3, and its winners are not in the order they rose"], Put("data-winner=\"CCC\" data-place=\"3\"", "data-winner=\"CCC\" data-place=\"4\""));
        Assert.Equal(["BBB stands at place 2 on line 2, and its winners are not in the order they rose"], Put("data-rose=\"0.3500\"", "data-rose=\"0.4500\""));
        Assert.Equal(
            ["DDD carries no reason of the seven, but short-of-money", "its box says 1 for No cash, and 0 of its rows say it"],
            Put("data-place=\"4\" data-reason=\"no-cash\"", "data-place=\"4\" data-reason=\"short-of-money\""));
        Assert.Equal(
            ["its box says 3 for Caught, and 2 of its rows say it", "its box says 3 for Caught, and its table of the year 2"],
            Put("data-winners-box=\"caught\" data-count=\"2\"", "data-winners-box=\"caught\" data-count=\"3\""));
        Assert.Equal(["it draws no box for No cash"], Put("data-winners-box=\"no-cash\"", "data-winners-box=\"cash\""));
        Assert.Equal(["its table of the year draws 2026-12 0 times"], Put("data-winners-month=\"2026-12\"", "data-winners-month=\"2026-10\""));
        Assert.Equal(
            ["its box says 2 for Caught, and its table of the year 3", "its line for 2026-12 adds up to 11", "its year says 3 for Caught, and its months add up to 4"],
            Put(line, line.Replace("data-reason=\"caught\">2<", "data-reason=\"caught\">3<", StringComparison.Ordinal)));
        Assert.Equal(
            ["its year says 5 for Never picked, and its months add up to 4"],
            Put("data-reason=\"not-picked\">4<", "data-reason=\"not-picked\">5<"));

        // And the sweep reads this page wherever it stands in the site.
        var swept = await SiteSweep.CheckAsync(
            new SiteSweep.Drawn("/screens/winners?universe=500&month=2026-12", "S&P 500", string.Empty, 200, page.Replace("data-page-index=\"500\"", "data-page-index=\"400\"", StringComparison.Ordinal), TimeSpan.Zero, false),
            new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
            _ => Task.FromResult<OrderStatusBook?>(null),
            away: false);

        Assert.Contains("it shows the S&P 500, and the menu above it the S&P 400", swept.Found.Select(found => found.Words));
    }

    // M3, bought on 29 Sep at $48.20, as its stock's page and Accounts draw it: the same bar with the same stop, and the buy and the price
    // now at the places worked here by hand.
    [Fact]
    public async Task AnOpenTradesBarOnItsStocksPageIsTheOneAccountsDraws()
    {
        using var store = StockPageStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Page(string address) => WebUtility.HtmlDecode(await client.GetStringAsync(SinglePageApp.ServerRouteOf(address)!));

        const string Bar = "<span class=\"ot-track\">.*?<span class=\"ot-bought[^>]*>.*?</span></span>";

        var card = Blocks(await Page("#/chart/M3"), "<article class=\"sk-plan.*?</article>").Single(one => one.Contains("data-state=\"bought\"", StringComparison.Ordinal));
        var key = Regex.Match(card, "data-key=\"([^\"]+)\"").Groups[1].Value;
        var bar = Assert.Single(Blocks(card, Bar));
        var line = Assert.Single(Places(await Page("#/paper/accounts?universe=400"), "<div class=\"ot-line\"", "</div>"), one => one.Contains($"data-key=\"{key}\"", StringComparison.Ordinal));

        Assert.Equal(bar, Assert.Single(Blocks(line, Bar)));
        Assert.Contains(">bought 29 Sep</span>", bar, StringComparison.Ordinal);

        decimal Said(string html, string pattern)
        {
            var said = Regex.Match(html, pattern, RegexOptions.Singleline);

            Assert.True(said.Success, $"no {pattern} in {html}");

            return decimal.Parse(said.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture);
        }

        // Its stop is $45.20, it was bought at $48.20 and its price now is $50.00. It sells by its rule and has no take-profit, so its far
        // end is a quarter of $4.80 past $50.00, $51.20: the buy stands $3.00 of $6.00 along, 50%, and the price $4.80 of it, 80%.
        Assert.Equal((45.20m, 48.20m, 50.00m), (
            Said(card, "data-exit-stop=\"([0-9.]+)\""),
            Said(card, $"<dt>{MarkRenderer.BoughtRow}</dt><dd.*?\\$([0-9]+\\.[0-9]+)"),
            Said(card, "<dt>Price now</dt><dd data-now>.*?\\$([0-9]+\\.[0-9]+)")));
        Assert.Contains("data-exit-take-profit=\"none\"", card, StringComparison.Ordinal);
        Assert.Equal(45.20m, Said(bar, "<b class=\"loss\"[^>]*>\\$([0-9.,]+)</b>"));
        // Its stop rises with the price, which both pages call its give-up price.
        Assert.StartsWith("<span class=\"ot-track\"><span class=\"ot-end\">give-up price <b ", bar, StringComparison.Ordinal);
        Assert.Contains("no take-profit price", bar, StringComparison.Ordinal);
        Assert.Contains("<i class=\"ot-buy\" style=\"left:50%\"></i><i class=\"ot-now\" style=\"left:80%\"></i>", bar, StringComparison.Ordinal);

        // A stock only waited for draws none.
        Assert.DoesNotContain("ot-track", await Page("#/chart/M1"), StringComparison.Ordinal);
    }

    // A trade with a stop that stays where it was set, 10 shares bought at $100.00 and now $110.00 between $90.00 and $130.00: its low
    // end is its stop, and the same trade sold has no bar at all, whatever its account's statement holds of it.
    [Fact]
    public void TheBarOnAStocksPageCallsAFixedStopAStopAndASoldTradeHasNone()
    {
        static string Card(string kind, bool open)
        {
            var plan = new StockPlanView("bounce-2026-12-01", "Bounce in an uptrend", kind, new DateOnly(2026, 12, 1))
            {
                Live = open,
                Account = "bounce",
                Stop = 90m,
                TakeProfit = 130m,
                Stated = new StatementTrade(OutlookTrade("AAA", 100m, 90m, 130m), 10, 1_001m, 1_100m, open, true),
            };

            return new MarkRenderer().StockPlans(new StockPlansView("AAA", open ? [plan] : [], [plan], null, null) { Accounts = [new StockAccountView("bounce", "Bounce", open ? [plan] : [], open ? [] : [plan])] });
        }

        Assert.Contains("<span class=\"ot-track\"><span class=\"ot-end\">stop <b ", Card(OrderStatus.Bought, open: true), StringComparison.Ordinal);

        foreach (var sold in new[] { Card(OrderStatus.Sold, open: false), Card(OrderStatus.Sold, open: true), Card(OrderStatus.Bought, open: false) })
        {
            Assert.Contains("data-key=", sold, StringComparison.Ordinal);
            Assert.DoesNotContain("ot-track", sold, StringComparison.Ordinal);
        }
    }
}
