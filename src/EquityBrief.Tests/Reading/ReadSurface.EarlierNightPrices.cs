using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.News;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface, an earlier night's pages: each price as it traded that night, beside the levels, buys and stops that night
// stored, and in words what of that night the store no longer keeps. Worked by hand over a night of 2 Oct whose stored prices a
// dividend since has lowered to 0.98 of what they traded at, and over the fixture's evening before its newest.
// see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
public partial class ReadSurface
{
    // Every stock's bar of 2 Oct stored at 48.02 to 49.98 closing at 49.00, for the 49 to 51 closing at 50 it traded at, a
    // typical day's move of 1.96 for the 2.00 of that night and M2's 200-day average at 44.10 for 45.00; with a night of 5 Oct
    // after it where one is asked for.
    static TemporaryStore AdjustedSinceStore(bool laterNight, string later = "2026-10-05")
    {
        var store = PlanTradesStore();

        store.Execute(
            "INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
            $"SELECT ticker, session_date, '49', '49.98', '48.02', '49', volume, source, '2026-10-05T22:00:00Z', '50' FROM bar WHERE session_date = '{IndexNight}';");
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES " +
            "('AAA', '2026-10-01', '48.02', '48.02', '48.02', '48.02', 1000000, 'test', '2026-10-05T22:00:00Z', '49');");
        store.Execute(
            $"INSERT OR REPLACE INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('AAA', '{IndexNight}', 'atr14', 1.96, 14), ('M2', '{IndexNight}', 'atr14', 1.96, 14), ('M2', '{IndexNight}', 'sma200', 44.1, 200);");

        if (laterNight)
        {
            store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('AAA', '{later}', '[]', 0, '[]', '[]');");
        }

        return store;
    }

    [Fact]
    public async Task EachPriceOfAnEarlierNightIsReadAsItTradedThatNightAndTheNewestNightsAsStored()
    {
        var night = new DateOnly(2026, 10, 2);

        using (var newest = AdjustedSinceStore(laterNight: false))
        {
            var asStored = Api(newest);

            Assert.Empty(await asStored.TradedThenAsync(night));
            Assert.Equal(49m, (await asStored.IndexMembersAsync("MID", night)).Single(row => row.Ticker == "M2").Close);
            Assert.Equal(49m, (await asStored.UniverseAsync("GSPC", night)).Single(row => row.Ticker == "AAA").Close);
            Assert.Equal(1.96, (await asStored.TypicalMovesAsync(night))["M2"], 10);
            Assert.Equal([49m, 48.02m], (await asStored.ClosesToTheNightAsync(night)).Where(row => row.Ticker == "AAA").Select(row => row.Close));
        }

        // Every stored price of the night times 50 / 49: 49.00 is 50.00, 48.02 is 49.00 and 1.96 is 2.00.
        using var store = AdjustedSinceStore(laterNight: true);

        // A name's closes are the night's and the one before it, and a third session further back is neither.
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '2026-09-30', '47', '47', '47', '47', 1000000, 'test', '2026-10-05T22:00:00Z', '48');");

        var read = Api(store);

        Assert.Equal(50m / 49m,(await read.TradedThenAsync(night))["AAA"].Times);
        Assert.Equal(50m, (await read.IndexMembersAsync("MID", night)).Single(row => row.Ticker == "M2").Close);

        var member = (await read.UniverseAsync("GSPC", night)).Single(row => row.Ticker == "AAA");

        Assert.Equal(50m, member.Close);
        Assert.Equal(2.0, member.TypicalMove!.Value, 10);
        Assert.Equal(2.0, (await read.TypicalMovesAsync(night))["M2"], 10);
        Assert.Equal([50m, 49m], (await read.ClosesToTheNightAsync(night)).Where(row => row.Ticker == "AAA").Select(row => row.Close));
    }

    [Fact]
    public async Task HomeAndPlansOfAnEarlierNightDrawAnOrdersAndAHoldingsLastCloseAsItTradedThatNight()
    {
        static string OrderOf(string page) => Assert.Single(Blocks(page, "<article class=\"wo-card fam-edge\" data-family=\"breakout\" data-ticker=\"M2\"[^>]*>"));

        static string HoldingOf(string page) => Assert.Single(Blocks(page, "<tr data-ticker=\"M2\" data-sector=\"Energy\"[^>]* data-held-since=\"2026-10-02\"[^>]*>"));

        static double AverageOf(string page) => double.Parse(Regex.Match(HoldingOf(page), "data-average=\"([0-9.]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);

        // Its order buys at $47.50: from the $50.00 it closed at that night the price falls 5.0%, and from the stored $49.00 3.1%.
        using (var newest = AdjustedSinceStore(laterNight: false))
        using (var newestHost = new Host(newest.Root))
        using (var newestClient = newestHost.CreateClient())
        {
            Assert.Contains("data-close=\"49.00\"", OrderOf(await Page(newestClient, "/screens/home?universe=400")), StringComparison.Ordinal);

            var tonight = await Page(newestClient, "/screens/tonight?universe=400");

            Assert.Contains("data-close=\"49\"", HoldingOf(tonight), StringComparison.Ordinal);
            Assert.Equal(44.1, AverageOf(tonight), 10);
        }

        using var store = AdjustedSinceStore(laterNight: true);
        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var plans = await Page(client, $"/screens/tonight/{IndexNight}?universe=400&plan=M2");

        Assert.Contains("data-close=\"50.00\"", OrderOf(await Page(client, $"/screens/home/{IndexNight}?universe=400")), StringComparison.Ordinal);
        Assert.Contains("data-close=\"50\"", HoldingOf(plans), StringComparison.Ordinal);
        Assert.Equal(45.0, AverageOf(plans), 10);
        Assert.Contains("Needs to fall 5.0% from its last close of $50.00 to reach its buy price of $47.50.", plans, StringComparison.Ordinal);
        Assert.DoesNotContain("$49.00", plans, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEarlierNightsAveragesTypicalMoveAndYearAreAtThatNightsPricesAndWhatIsNoPriceIsAsStored()
    {
        // A split of two for one since: twice every stored price, and once everything that is no price.
        var then = new TradedThen(2m);
        var day = new DateOnly(2026, 10, 2);

        var bar = Assert.Single(then.Bars([new BarRow("AAA", day, 10m, 12m, 9m, 11m, 500)]));

        Assert.Equal((20m, 24m, 18m, 22m, 500L), (bar.Open, bar.High, bar.Low, bar.Close, bar.Volume));

        string[] prices = [IndicatorSeries.Sma20, IndicatorSeries.Sma50, IndicatorSeries.Sma200, IndicatorSeries.Macd, IndicatorSeries.MacdSignal, IndicatorSeries.MacdHist, IndicatorSeries.Atr14];
        string[] none = [IndicatorSeries.Rsi14, IndicatorSeries.VolAvg20, IndicatorSeries.VolAvg50];
        var drawn = then.Indicators([.. prices.Concat(none).Select(name => new IndicatorRow("AAA", day, name, 3.5, 14))]);

        Assert.All(drawn.Where(row => prices.Contains(row.Name)), row => Assert.Equal(7.0, row.Value));
        Assert.All(drawn.Where(row => none.Contains(row.Name)), row => Assert.Equal(3.5, row.Value));
        Assert.Equal(prices.Length + none.Length, drawn.Count);

        Assert.Equal([7.0], then.Averages([new ChartAverageRow(IndicatorSeries.Sma200, day, [(day, 3.5)], null, null)]).Single().Values.Select(value => value.Value));
        Assert.Equal((24m, 18m), then.Year(new YearExtremes("AAA", 12m, day, 9m, day, 40)) is { } year ? (year.High, year.Low) : default);

        // A stock nothing has moved since reads as stored, to the last digit.
        Assert.Equal(11.123456m, TradedThen.AsStored.Price(11.123456m));
    }

    [Fact]
    public async Task AStocksEarlierPageDrawsItsPricesAsTheyTradedAndItsHighAndLowOverTheTradingDaysKept()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];
        var earlier = SessionWithoutAnEvening(store, name, night);

        static decimal Figure(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

        var close = Figure(Rows(store, $"SELECT close FROM bar WHERE ticker = '{name}' AND session_date = '{earlier}';").Single()[0]);

        void TradedAt(decimal price) => store.Execute(
            "INSERT OR REPLACE INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
            $"SELECT ticker, session_date, open, high, low, close, volume, source, observed_at, '{price.ToString(CultureInfo.InvariantCulture)}' FROM bar WHERE ticker = '{name}' AND session_date = '{earlier}';");

        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('{name}', '{earlier}', '[]', 0, '[]', '[]');");
        TradedAt(close);

        // The 50-day line's first evenings, which hold no reading of it, stand at the values read over the year before, each
        // that evening's own close here.
        var unread = Rows(store, $"SELECT bar.session_date, bar.close FROM bar LEFT JOIN indicator ON indicator.ticker = bar.ticker AND indicator.session_date = bar.session_date AND indicator.name = 'sma50' WHERE bar.ticker = '{name}' AND bar.session_date <= '{earlier}' AND indicator.value IS NULL ORDER BY bar.session_date;");

        Assert.NotEmpty(unread);
        store.Execute($"DELETE FROM chart_average WHERE ticker = '{name}';");
        store.Execute($"INSERT INTO chart_average (ticker, name, night, sessions, pull, reason) VALUES ('{name}', 'sma50', '{night}', '[{string.Join(",", unread.Select(row => $"[\"{row[0]}\",{row[1]}]"))}]', '2026-01-01', NULL);");

        string unmoved;

        using (var unmovedHost = new Host(store.Root))
        using (var unmovedClient = unmovedHost.CreateClient())
        {
            unmoved = await Page(unmovedClient, $"/screens/name/{name}/{earlier}");
        }

        // A split of two for one after the evening before: every price the stock traded at by then is twice what the store holds.
        TradedAt(close * 2);

        var highs = Rows(store, $"SELECT high, low FROM bar WHERE ticker = '{name}' AND session_date <= '{earlier}';");
        var high = highs.Max(row => Figure(row[0]));
        var low = highs.Min(row => Figure(row[1]));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await Page(client, $"/screens/name/{name}/{earlier}");
        var tonight = await Page(client, $"/screens/name/{name}");

        static string FactOf(string page, string label) => Regex.Match(page, "<div><dt>" + Regex.Escape(label) + "</dt><dd[^>]*>([^< ]+)").Groups[1].Value;

        // The price beside the ticker, the fact strip's close and the chart's scale, whose top and bottom hold the high and low.
        Assert.Contains($"<span class=\"m-px\">{Figures.Dollars(close * 2)}", page, StringComparison.Ordinal);
        Assert.Equal(Figures.Price(close * 2), FactOf(page, "Close"));

        var axis = Regex.Match(page, "<svg[^>]*class=\"level-chart\"[^>]* data-axis-low=\"([0-9.]+)\" data-axis-high=\"([0-9.]+)\"");

        Assert.True(Figure(axis.Groups[1].Value) > high, $"The chart's scale starts at {axis.Groups[1].Value}, under the high of {high} as stored.");
        Assert.True(Figure(axis.Groups[2].Value) >= high * 2, $"The chart's scale ends at {axis.Groups[2].Value}, under the high of {high * 2} it traded at.");

        // Its averages and typical move are twice the stored too, so each average's line runs where it ran among the candles.
        static string[] LinesOf(string page) => [.. Blocks(page, "<g class=\"moving-average\".*?</g>")];

        static double IndicatorOf(string page, string indicator) => double.Parse(Regex.Match(page, " data-" + indicator + "=\"([0-9.]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);

        Assert.NotEmpty(LinesOf(page));
        Assert.Equal(LinesOf(unmoved), LinesOf(page));
        Assert.All(["atr14", "sma50"], indicator => Assert.Equal(2 * IndicatorOf(unmoved, indicator), IndicatorOf(page, indicator), 4));
        Assert.Equal(IndicatorOf(unmoved, "rsi14"), IndicatorOf(page, "rsi14"));

        // The high and low of the trading days kept before it, counted and named, where tonight's page reads them as the year's.
        var days = MarkRenderer.TradingDays(highs.Count);

        Assert.Equal(Figures.Price(high * 2), FactOf(page, "High of its last " + days));
        Assert.Equal(Figures.Price(low * 2), FactOf(page, "Low of its last " + days));

        // Both are prices to whoever reads the page, as the year's two are.
        var sent = PageWords.Sent(page);

        Assert.Equal(Figures.Dollars(high * 2), FactOf(sent, "High of its last " + days));
        Assert.Equal(Figures.Dollars(low * 2), FactOf(sent, "Low of its last " + days));
        Assert.Contains("From the high of its last " + days, page, StringComparison.Ordinal);
        Assert.Contains($"The price between the low and high of its last {days}", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Year's high", page, StringComparison.Ordinal);
        Assert.DoesNotContain("From the 52-week high", page, StringComparison.Ordinal);

        Assert.NotEqual(string.Empty, FactOf(tonight, "Year's high"));
        Assert.Contains("From the 52-week high", tonight, StringComparison.Ordinal);
        Assert.DoesNotMatch("(?i)(high|low) of its last [0-9]", tonight);
    }

    [Fact]
    public async Task AStocksEarlierPageSaysWhichOfItsMovesAndReportsTheStoreNoLongerKeeps()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var print = Rows(store, $"SELECT ticker, reaction_session FROM earnings_reaction WHERE reaction_session < '{night}' ORDER BY reaction_session DESC, ticker LIMIT 1;").Single();

        // A section asked for alone and a dividend the provider's answer does not carry yet, both of the stock as it stands now.
        store.Execute($"INSERT INTO dividend_wait (ticker, ex_date, amount, asked_on, retries, run_id) VALUES ('{print[0]}', '{print[1]}', '0.50', '{night}', 1, 'night-1');");
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('alone-1', '{ReadApi.ResearchStage}', '{night}T22:00:00Z', '{night}T22:01:00Z', 'ok', 1, 1, 0, '0', '{{\"ticker\":\"{print[0]}\",\"asOf\":\"{night}\",\"outcome\":\"ok\",\"written\":[{{\"section\":\"The risks\"}}],\"alone\":\"The risks\"}}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = await Page(client, $"/screens/name/{print[0]}/{print[1]}");
        var tonight = await Page(client, $"/screens/name/{print[0]}");

        foreach (var ofNow in new[] { "class=\"dividend-waits\"", "class=\"research-alone\"" })
        {
            Assert.Contains(ofNow, tonight, StringComparison.Ordinal);
            Assert.DoesNotContain(ofNow, page, StringComparison.Ordinal);
        }

        // Its banner says a part no longer held whole says so.
        Assert.Contains($"This is {print[0]} as the store held it after the close of {print[1]}. A part the store no longer holds whole for that night says so. <a", page, StringComparison.Ordinal);

        // The newest night's list of moves alone is kept, so those drawn are the ones that had ended, said so and stamped with the
        // night the list was made on.
        var ended = Rows(store, $"SELECT session_date FROM move WHERE ticker = '{print[0]}' AND session_date <= '{print[1]}';").Count;
        var kept = Assert.Single(Blocks(page, "<p class=\"moves-kept\".*?</p>"));

        Assert.StartsWith($"<p class=\"moves-kept\" data-kept-on=\"{night}\">The store keeps only the newest night's list of a stock's biggest moves, made on {night}. ", kept, StringComparison.Ordinal);
        Assert.Contains(ended == 0 ? "None of the moves on it had ended by this night." : "so a move this page drew on the night may be missing.", kept, StringComparison.Ordinal);
        Assert.Matches($"<h2>The biggest moves still kept and what was behind them</h2></div><div><span class=\"stamp computed\">Computed for {night}</span>", page);
        Assert.Contains("<h2>The year's biggest moves and what was behind them</h2>", tonight, StringComparison.Ordinal);

        // A year of past reports is kept back from the newest night.
        Assert.Contains($"<p class=\"reactions-kept\" data-kept-on=\"{night}\">The store keeps a year of past reports back from its newest night, {night}, so an older report this page drew on the night is gone.</p>", page, StringComparison.Ordinal);
        Assert.Contains("One row for every print still kept, from the provider's earnings calendar", page, StringComparison.Ordinal);
        Assert.Contains("One row for every print over the last year, from the provider's earnings calendar", tonight, StringComparison.Ordinal);

        foreach (var words in new[] { "moves-kept", "reactions-kept", "news-shown", "no longer holds whole" })
        {
            Assert.DoesNotContain(words, tonight, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AnEarlierNightsTrendIsSaidInTheLowsAndAveragesOfThatNightsPrices()
    {
        using var store = AdjustedSinceStore(laterNight: true);

        // Stored at 49.00, 53.90, 58.80, 39.20 and 44.10, each times 50 / 49 as that night read it, beside the gates it stored.
        GateRow(store, IndexNight, new Member("AAA", Trend: false));
        store.Execute($"INSERT OR REPLACE INTO ladder (ticker, as_of, trend_state, plan) VALUES ('AAA', '{IndexNight}', 'range', '{{\"tranches\":[],\"exits\":[],\"invalidation\":null,\"events\":[],\"arithmetic\":{{\"absent\":\"no zone was placed\"}},\"earningsRule\":[]}}');");
        store.Execute($"INSERT OR REPLACE INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('AAA', '{IndexNight}', 'sma50', 53.9, 50), ('AAA', '{IndexNight}', 'sma200', 58.8, 200);");
        store.Execute("INSERT OR REPLACE INTO swing (ticker, session_date, direction, price, confirmed_on) VALUES ('AAA', '2026-09-08', 'low', '44.1', '2026-09-15'), ('AAA', '2026-09-22', 'low', '39.2', '2026-09-29');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        Assert.Contains(
            "Here the close of 50.00 is not above its 50-day average of 55.00, the 50-day average of 55.00 is not above the 200-day's 60.00 and the newest swing low, 40.00 on 2026-09-22, is not above the one before it, 45.00 on 2026-09-08, so it reads a range.",
            await Page(client, $"/screens/name/AAA/{IndexNight}"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnEarlierNightsMovesSayWhichStoriesAreStillReadBeforeSayingNoneIsLabelled()
    {
        var night = new DateOnly(2026, 11, 2);
        MoveCell[] moves = [new(new DateOnly(2026, 10, 14), 1, 4.0, 1, Taken: new Core.Moves.MoveCause(Core.Moves.MoveCauses.Neither, null, [], [], []))];
        var cover = (new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));

        string Line(DateOnly? keptOn, bool labelled = false) =>
            Assert.Single(Blocks(WebUtility.HtmlDecode(new MarkRenderer().MovesTable("AAA", moves, null, labelled ? cover : null, kept: keptOn is { } on ? (night, on) : null)), "<p class=\"labels-cover\".*?</p>"));

        // The newest night 20 Nov: stories from 20 Oct on are read, inside the thirty days before 2 Nov.
        Assert.Contains("Pages read the stories of the newest 31 days and their labels, and none of AAA's stories still read from before this night is labelled", Line(new DateOnly(2026, 11, 20)), StringComparison.Ordinal);
        Assert.Contains("and AAA's first labelled story still read was published on 2026-10-20", Line(new DateOnly(2026, 11, 20), labelled: true), StringComparison.Ordinal);

        // The newest night 22 Dec: none from before 2 Nov is read.
        Assert.Contains("data-read=\"none\">Pages read the stories of the newest 31 days and their labels, so none from before this night is read now", Line(new DateOnly(2026, 12, 22)), StringComparison.Ordinal);

        // The newest night's own page as before.
        Assert.Contains("over the thirty days before it, and none of AAA's stories is labelled", Line(null), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStocksEarlierPageSaysWhichStoriesAreStillShown()
    {
        using var store = NewsStore();

        // The newest night 8 Sep shows stories from 8 Aug on: 4 Sep reads back to 5 Aug and 31 Jul to 1 Jul.
        Evening(store, "2026-07-31", filter: true, [new Member("AG", Passed: true, Rank: 1)]);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        async Task<string> NewsOf(string path) => Assert.Single(Blocks(await Page(client, path), NewsCard));

        var part = await NewsOf($"/screens/name/AG/{NewsEarlier}");

        Assert.Contains("<p class=\"news-shown\" data-shown-from=\"2026-08-08\">Pages show the stories of the newest 31 days, so of the thirty days before this night these are those from 2026-08-08 on.</p>", part, StringComparison.Ordinal);
        Assert.Contains("neutral from 2026-08-08 to this night, opinion pieces counted in none.", part, StringComparison.Ordinal);

        Assert.Contains("<p class=\"news-none\" data-why=\"no-longer-shown\">Pages show the stories of the newest 31 days, so none from the thirty days before this night is shown.</p>", await NewsOf("/screens/name/AG/2026-07-31"), StringComparison.Ordinal);

        var tonight = await NewsOf("/screens/name/AG");

        Assert.DoesNotContain("news-shown", tonight, StringComparison.Ordinal);
        Assert.Contains("neutral over the thirty days before, opinion pieces counted in none.", tonight, StringComparison.Ordinal);
    }

    [Fact]
    public void AStoryIsReadThirtyOneDaysBackFromTheNewestNight()
    {
        var from = NewsReach.From(new DateOnly(2026, 12, 22));

        Assert.Equal(new DateOnly(2026, 11, 21), from);

        // The thirty days before the 21st begin on 21 Nov; before the 20th on 20 Nov, a day gone; before 21 Nov on 22 Oct; and
        // of the thirty before 20 Nov nothing is left. The newest night is handed no day.
        Assert.Equal(
            [NewsHeld.All, NewsHeld.Part, NewsHeld.Part, NewsHeld.None],
            new[] { new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 20), new DateOnly(2026, 11, 21), new DateOnly(2026, 11, 20) }.Select(night => NewsReach.Of(night, from)));
        Assert.Equal(NewsHeld.All, NewsReach.Of(new DateOnly(2026, 12, 22), null));
    }

    [Theory]
    [InlineData("2026-10-05", "News since 4 Sep: no label")]
    [InlineData("2026-11-20", "News, 30 days: no longer shown")]
    public async Task PlansOfAnEarlierNightNameTheirNightAndTheStoriesStillShown(string newest, string news)
    {
        using var store = PlanTradesStore();

        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZ', '{newest}', '[]', 0, '{{}}', '[]');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var past = await Page(client, $"/screens/tonight/{IndexNight}?universe=400&plan=M1");

        Assert.Contains("<h2>Every plan from the night of 2 Oct 2026</h2>", past, StringComparison.Ordinal);
        Assert.DoesNotContain("the latest night</h2>", past, StringComparison.Ordinal);
        Assert.Contains(news + "</span>", past, StringComparison.Ordinal);

        // Every way to a plan or a setup on it opens this night's own Plans, whose list may hold a stock the newest night's does not.
        Assert.Contains($"href=\"#/night/{IndexNight}?universe=400&plan=M1\"", past, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"" + MarkRenderer.PlanRoute, past, StringComparison.Ordinal);

        using var tonightStore = PlanTradesStore();
        using var tonightHost = new Host(tonightStore.Root);
        using var tonightClient = tonightHost.CreateClient();
        var tonight = await Page(tonightClient, "/screens/tonight?universe=400&plan=M1");

        Assert.Contains("<h2>Every plan from the latest night</h2>", tonight, StringComparison.Ordinal);
        Assert.Contains("News, 30 days: no label</span>", tonight, StringComparison.Ordinal);
        Assert.Contains("href=\"" + MarkRenderer.PlanRoute, tonight, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSAndPFiveHundredsPlansOfAnEarlierNightOpenThatNightsOwnPlans()
    {
        // The pullback and the breakout pick K1 among seven on the night, first read as the newest and then with a night after it.
        using var store = await FamilyPagesStore();

        async Task<string> Plans()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            return await Page(client, $"/screens/tonight/{TheSwitch}?universe=500");
        }

        Assert.Contains("href=\"" + MarkRenderer.PlanHref("K1", "500") + "\"", await Plans(), StringComparison.Ordinal);

        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('K1', '2026-12-01', '[]', 0, '[]', '[]');");

        var earlier = await Plans();

        Assert.Contains($"href=\"#/night/{TheSwitch}?universe=500&plan=K1\"", earlier, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"" + MarkRenderer.PlanRoute, earlier, StringComparison.Ordinal);
    }

    [Fact]
    public void AStockWhoseEarlierOrderEndedOffersNoPlanAndOneItsOwnRuleOrderedDoes()
    {
        // HAE's order of 11 Nov ended when its revision was replaced, and Plans holds none for it. AHR's own rule ordered it
        // tonight, so its line opens that plan though another setup's order of it had ended.
        var hae = new DecisionCardView("MID", HomeNight, "pullback", "HAE", "the pullback rule", 50m, 45m, null, [], null)
        {
            HeldAgain = new HeldAgainView("pullback", new DateOnly(2026, 11, 11), "MID") { Ended = "cancelled: its revision was replaced on 16 Nov" },
        };
        var (_, ahr, own) = AlsoHeldCards();

        Assert.Equal([false, true, true], new[] { hae, ahr, own }.Select(card => card.HeldAgain!.OnPlans));

        var rows = WebUtility.HtmlDecode(SinglePageApp.HeldAgainRows([hae, own], Universes.Of("400"), new Dictionary<string, string>()));
        var ended = Assert.Single(Blocks(rows, "<li class=\"held-row\" data-ticker=\"HAE\".*?</li>"));

        Assert.DoesNotContain("See the plan", ended, StringComparison.Ordinal);
        Assert.DoesNotContain("See its trade", ended, StringComparison.Ordinal);
        Assert.Contains("See the plan</a>", Assert.Single(Blocks(rows, "<li class=\"held-row\" data-ticker=\"HELD\".*?</li>")), StringComparison.Ordinal);

        var panel = WebUtility.HtmlDecode(new MarkRenderer().SetupPanel(new FamilyCardView("pullback", "Bounce", "h", "e", "r", 1, 1, null, 0, [], [], null) { HeldAgain = [hae, ahr, own] }, "400"));

        string LineOf(string ticker) => Assert.Single(Blocks(panel, $"<a class=\"sp-line\"[^>]* data-ticker=\"{ticker}\"[^>]*>"));

        Assert.Equal($"<a class=\"sp-line\" data-ticker=\"HAE\" href=\"{MarkRenderer.ChartOf("HAE")}\">", LineOf("HAE"));
        Assert.Equal($"<a class=\"sp-line\" data-plan-line data-ticker=\"AHR\" href=\"{MarkRenderer.PlanHref("AHR", "400")}\">", LineOf("AHR"));
        Assert.Equal($"<a class=\"sp-line\" data-plan-line data-ticker=\"HELD\" href=\"{MarkRenderer.PlanHref("HELD", "400")}\">", LineOf("HELD"));
    }
}
