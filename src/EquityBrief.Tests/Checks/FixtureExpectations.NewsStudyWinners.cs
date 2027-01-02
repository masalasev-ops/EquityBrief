using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Judge;
using EquityBrief.Core.NewsStudy;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Worker.News;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the study of the big winners' news. The draw with one other stock of the same month beside each winner, the one
// question the model is asked of both, what buying after a story came to worked by hand, and how each kind of news is counted; and one
// study walked over a constructed history from the calls our own trades leave to its counts.
// see: The news study of the big winners takes at most 5,000 calls, a sample of winners and of other stocks first
// see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which
public partial class FixtureExpectations
{
    static readonly TimeZoneInfo StudyZone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    static DateTimeOffset StudyOpen(DateOnly day) => PickerMorning.OpenOf(day, StudyZone);

    [Fact]
    public void AWinnerIsDrawnWithOneOtherStockOfItsMonthAndNoStockTwice()
    {
        // Sixty calls read one winner and one other stock on each of three indexes, two requests of five calls each.
        Assert.Equal((0, 1, 1, 32, 40, 40), (WinnerSample.EachFor(59, 3), WinnerSample.EachFor(60, 3), WinnerSample.EachFor(119, 3), WinnerSample.EachFor(1950, 3), WinnerSample.EachFor(2400, 3), WinnerSample.EachFor(4950, 3)));
        Assert.Equal(0, WinnerSample.EachFor(-5, 3));

        StudyMonth[] months =
        [
            .. from month in Enumerable.Range(1, 6)
               from at in Enumerable.Range(0, 5)
               select new StudyMonth("GSPC", new DateOnly(2024, month, 1), $"{(at < 2 ? "W" : "O")}{month}{at}", at < 2, at < 2 ? 0.4 : 0.01, 500),
        ];

        for (var seed = 1; seed <= 20; seed++)
        {
            var (pairs, why) = WinnerSample.Of(months, 5, seed: seed);

            Assert.Null(why);
            Assert.Equal(5, pairs.Count);
            Assert.All(pairs, pair => Assert.Equal((true, false, pair.Winner.Month), (pair.Winner.Winner, pair.Other.Winner, pair.Other.Month)));
            Assert.Equal(10, pairs.SelectMany(pair => new[] { pair.Winner.Ticker, pair.Other.Ticker }).Distinct().Count());
        }

        var drawn = WinnerSample.Of(months, 5).Pairs;

        Assert.Equal(drawn, WinnerSample.Of([.. months.Reverse()], 5).Pairs);
        Assert.Contains(Enumerable.Range(1, 20), seed => !WinnerSample.Of(months, 5, seed: seed).Pairs.SequenceEqual(drawn));

        // A stock drawn on another index is drawn on none after it, whichever side it would stand on.
        Assert.DoesNotContain(WinnerSample.Of(months, 5, [drawn[0].Winner.Ticker, drawn[1].Other.Ticker]).Pairs.SelectMany(pair => new[] { pair.Winner.Ticker, pair.Other.Ticker }), ticker => ticker == drawn[0].Winner.Ticker || ticker == drawn[1].Other.Ticker);
        Assert.Equal("only 2 winners can be drawn, and 3 are asked", WinnerSample.Of([.. months.Where(one => one.Month.Month == 1)], 3).Why);

        // The same stock a winner in two months is drawn once.
        StudyMonth[] twice = [new("MID", new DateOnly(2024, 1, 1), "SAME", true, 0.4, 400), new("MID", new DateOnly(2024, 2, 1), "SAME", true, 0.4, 400), new("MID", new DateOnly(2024, 1, 1), "A", false, 0, 400), new("MID", new DateOnly(2024, 2, 1), "B", false, 0, 400)];

        Assert.Equal("only 1 winners can be drawn, and 2 are asked", WinnerSample.Of(twice, 2).Why);
    }

    [Fact]
    public void OneQuestionIsAskedOfAWinnerAndOfTheStockBesideItAndAStoryNotHandedOverIsRefused()
    {
        StudyStory[] stories =
        [
            new("Acme  Works wins\nan order", new DateTimeOffset(2024, 3, 4, 13, 5, 0, TimeSpan.Zero), "Ships are ordered.", "wire", StudyStory.Company),
            new("Acme Works raises its outlook", new DateTimeOffset(2024, 3, 20, 21, 0, 0, TimeSpan.Zero), new string('x', 1300), "wire", StudyStory.Company),
        ];

        Assert.Equal(
            "Company: Acme Works Inc (AAA)\nIndustry: Machinery\n\nThe stories:\n[1] 4 Mar 2024, 13:05 UTC. Acme Works wins an order\nShips are ordered.\n\n[2] 20 Mar 2024, 21:00 UTC. Acme Works raises its outlook\n" + new string('x', 1200) + "\n\n",
            WinnerQuestion.Prompt("Acme Works Inc", "AAA", "Machinery", stories));
        Assert.Contains("You are not told how the shares did", WinnerQuestion.System, StringComparison.Ordinal);

        const string Well = "{\"story\":2,\"happened\":\"It expects more sales.\",\"kind\":\"its own outlook raised or cut\",\"way\":\"good for the company\",\"new\":\"new\",\"expected\":\"better than expected\"}";

        Assert.Equal((new WinnerAnswer(2, "It expects more sales.", "its own outlook raised or cut", WinnerQuestion.Good, "new", "better than expected"), null), WinnerQuestion.Read(Well, 2));
        Assert.Equal(0, WinnerQuestion.Read(Well.Replace("\"story\":2", "\"story\":0", StringComparison.Ordinal).Replace("It expects more sales.", "", StringComparison.Ordinal), 2).Answer!.Story);

        foreach (var (was, now, why) in new[]
        {
            ("\"story\":2", "\"story\":3", "the model named a story that was not handed over"),
            ("\"story\":2", "\"story\":-1", "the model named a story that was not handed over"),
            ("\"story\":2", "\"story\":\"2\"", "the model named a story that was not handed over"),
            ("It expects more sales.", " ", "the model said nothing of what happened"),
            ("its own outlook raised or cut", "a rumour", "the model gave an answer outside the lists"),
            ("good for the company", "good", "the model gave an answer outside the lists"),
            ("\"new\":\"new\"", "\"new\":\"old\"", "the model gave an answer outside the lists"),
            ("better than expected", "much better", "the model gave an answer outside the lists"),
            (Well, "[]", "the model's answer could not be read"),
        })
        {
            Assert.Equal((null, why), WinnerQuestion.Read(Well.Replace(was, now, StringComparison.Ordinal), 2));
        }

        Assert.All(new[] { WinnerQuestion.Kinds, WinnerQuestion.Ways }, list => Assert.Contains(StudyQuestion.NotSaid, list));
        Assert.Equal(2, WinnerQuestion.Schema(2)["properties"]!["story"]!["maximum"]!.GetValue<int>());
    }

    static readonly WinnerAnswer StudyGoodResults = new(1, "Sales rose.", "its results", WinnerQuestion.Good, "new", "better than expected");

    // Thirty weekdays from Friday 1 March 2024, its index up 1% from the open to the close of each and 0.1% from the close before.
    static StudySession[] StudySessions(decimal open, Func<int, decimal> close) =>
    [
        .. Enumerable.Range(0, 60).Select(day => new DateOnly(2024, 3, 1).AddDays(day)).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday).Take(30)
            .Select((day, at) => new StudySession(day, open, close(at), 0.01, 0.001)),
    ];

    // A stock that stood at 100, opened every day at 110 and ended the month, its 21st session of Friday 29 March, at 130, having risen
    // 30%. Bought at 110 on the third session, Tuesday the 5th, it is sold at 130 at the month's end, and on the 21st session from it,
    // Tuesday 2 April, at 99. A company of the S&P 500 pays 0.072% of each price for the trip, half to buy and half to sell.
    [Fact]
    public void ABuyIsMadeAtTheFirstOpenAfterTheStoryAndItsCostsAndTheRiseAlreadyOverAreCounted()
    {
        var month = new StudyMonth("GSPC", new DateOnly(2024, 3, 1), "AAA", Winner: true, 0.30, 500);
        var sessions = StudySessions(110m, at => at == 20 ? 130m : at == 22 ? 99m : 111m);

        WinnerRow Row(DateTimeOffset? story, StudyMonth? stock = null) => new(stock ?? month, 100m, new DateOnly(2024, 3, 29), sessions, StudyGoodResults, story);

        var opened = StudyOpen(new DateOnly(2024, 3, 4));
        var buy = WinnerCheck.BuyOf(Row(opened), StudyOpen)!;

        Assert.Equal((new DateOnly(2024, 3, 5), 110m), (buy.On, buy.Open));
        Assert.Equal((20.0 / 110) - (0.00036 * (110 + 130) / 110), buy.ToEnd!.Value, 9);
        Assert.Equal((-11.0 / 110) - (0.00036 * (110 + 99) / 110), buy.After!.Value, 9);
        Assert.Equal((1.01 * Math.Pow(1.001, 20)) - 1, buy.IndexAfter!.Value, 9);
        Assert.Equal(1.0 / 3, buy.Already!.Value, 9);

        // A second before that open, the same day's open is the first after the story; and a story of the last day is bought a month on, with
        // no end of the month left.
        Assert.Equal(new DateOnly(2024, 3, 4), WinnerCheck.BuyOf(Row(opened.AddSeconds(-1)), StudyOpen)!.On);

        var late = WinnerCheck.BuyOf(Row(StudyOpen(new DateOnly(2024, 3, 29))), StudyOpen)!;

        Assert.Equal((new DateOnly(2024, 4, 1), null, null, null), (late.On, late.ToEnd, late.After, late.IndexAfter));
        Assert.Null(WinnerCheck.BuyOf(Row(StudyOpen(sessions[^1].Day)), StudyOpen));
        Assert.Null(WinnerCheck.BuyOf(Row(null), StudyOpen));

        // A day whose open is not stored is not bought on, and the next one's is.
        Assert.Equal(new DateOnly(2024, 3, 6), WinnerCheck.BuyOf(Row(opened) with { Sessions = [.. sessions.Select((session, at) => at == 2 ? session with { Open = 0m } : session)] }, StudyOpen)!.On);

        // A smaller company pays what one with no size stored pays, 0.129% of each price, and a stock that did not win has no rise to be over.
        var small = WinnerCheck.BuyOf(Row(opened, month with { Index = "MID", Winner = false }), StudyOpen)!;

        Assert.Equal((20.0 / 110) - (0.000645 * (110 + 130) / 110), small.ToEnd!.Value, 9);
        Assert.Null(small.Already);
    }

    // Twelve winners and twelve others of an index of 510. Nine of the winners and three of the others had good results, and no more than
    // that kind: of the 2,704,156 ways twelve of twenty-four could have them, 52,901 put nine or more on the winners' side, and thirteen
    // kinds were tried. A winner stands for ten stocks over twelve drawn and another stock for five hundred over twelve, so the winners'
    // 21% weighs 7.5 and the others' loss of 5% weighs 125.
    [Fact]
    public void EachKindOfNewsIsCountedOnBothSidesAndWhatBuyingItMadeIsWeighedByHowManyStocksEachSideStandsFor()
    {
        var story = StudyOpen(new DateOnly(2024, 3, 1)).AddHours(1);
        WinnerRow[] rows =
        [
            .. from winner in new[] { true, false }
               from at in Enumerable.Range(0, 12)
               let had = at < (winner ? 9 : 3)
               select new WinnerRow(
                   new StudyMonth("GSPC", new DateOnly(2024, 3, 1), $"{winner}{at}", winner, winner ? 0.3 : 0.0, 510), 100m, new DateOnly(2024, 3, 29),
                   StudySessions(100m, session => session == 21 ? winner ? 121m : 95m : 100m),
                   had ? StudyGoodResults : at == 11 ? StudyGoodResults with { Way = WinnerQuestion.Bad } : StudyGoodResults with { Story = 0 },
                   had || at == 11 ? story : null),
        ];
        var found = WinnerCheck.Of(rows, StudyOpen);

        Assert.Equal(WinnerQuestion.Kinds.Length, found.Count);
        Assert.Equal([WinnerCheck.AnyGoodNews, "its results"], found.Take(2).Select(one => one.Kind));
        Assert.Equal((9, 3, 12), (found[1].Winners, found[1].Others, found[1].Bought));
        Assert.Equal(13 * 52901.0 / 2704156.0, found[1].Chance!.Value, 9);
        Assert.Equal(found[1] with { Kind = WinnerCheck.AnyGoodNews }, found[0]);

        var (won, lost) = (0.21 - (0.00036 * 2.21), -0.05 - (0.00036 * 1.95));

        Assert.Equal(won, found[1].WinnersAfter!.Value, 9);
        Assert.Equal(lost, found[1].OthersAfter!.Value, 9);
        Assert.Equal(((7.5 * won) + (125 * lost)) / 132.5, found[1].All!.Value, 9);
        Assert.Equal((1.01 * Math.Pow(1.001, 20)) - 1, found[1].IndexOfAll!.Value, 9);

        // A kind none had is counted nowhere and says nothing.
        Assert.All(found.Skip(2), one => Assert.Equal((0, 0, null, 0, null, null, null, null), (one.Winners, one.Others, one.Chance, one.Bought, one.WinnersAfter, one.OthersAfter, one.All, one.IndexOfAll)));
    }

    // Twelve stocks on each index over the weekdays of the winter of 2018 and 2019: ten that rise, each by its own pace, and two that
    // fall, every one opening a hundredth under its close. Where a test says so the smallest index holds the middle one's stocks.
    static void StudyHistoryStored(TemporaryStore store, DateOnly? through = null, bool shared = false)
    {
        var days = Enumerable.Range(0, 120).Select(day => new DateOnly(2018, 12, 3).AddDays(day)).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && day <= (through ?? new DateOnly(2019, 3, 29))).ToArray();

        foreach (var index in new[] { "GSPC", "MID", "SML" })
        {
            for (var at = 0; at < 12; at++)
            {
                var again = shared && index == "SML";
                var ticker = $"{(at < 10 ? "W" : "L")}{(again ? 'M' : index[0])}{(char)('A' + at)}";
                var rows = days.Select((day, session) =>
                {
                    var close = Math.Round(100m + at + (session * (at < 10 ? 0.5m + (at * 0.01m) : -0.2m - (at * 0.01m))), 4);

                    return FormattableString.Invariant($"('{ticker}', '{day:yyyy-MM-dd}', '{close * 0.99m}', '{close}', '{close * 0.99m}', '{close}', '{close}', 1000, 'r')");
                });

                if (!again)
                {
                    store.Execute($"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES {string.Join(", ", rows)};");
                }

                store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('{index}', '{ticker}', '2010-12-31', NULL, 'fund', 'r');");
                store.Execute($"INSERT INTO long_holding (index_code, period, holding, name, ticker, run_id) VALUES ('{index}', '2018-12-31', {at}, 'NAME {ticker} WORKS INC', '{ticker}', 'r');");
            }
        }
    }

    [Fact]
    public async Task TheWinnersAreReadWithTheCallsOurOwnTradesLeaveAndTheModelIsNeverToldWhichRose()
    {
        var (store, folder) = await StudyStoreAsync();

        using var held = store;

        StudyHistoryStored(store);

        var quiet = new StockNews(new Dictionary<string, List<NewsArticle>>());
        var trades = new StudyModel(StudyAnswersAll);
        var clock = new CallClock(TestedAt);

        await StudyOver(store, quiet, trades, clock: clock).DrawAsync(folder);

        // Nothing of the winners before every one of our own trades is read.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((false, "news-study: 12 of our own trades are not read yet, and the winners are read with the calls those leave."), await StudyOver(store, quiet, trades, clock: clock).WinnersAsync());
        await StudyOver(store, quiet, trades, clock: clock).TickersAsync(await StudyTickersFileAsync(store, StudyNoneEarlier()));
        clock.Advance(TimeSpan.FromMinutes(1));
        await StudyOver(store, quiet, trades, clock: clock).ReadAsync();
        Assert.Equal(["130"], Query(store, "SELECT SUM(calls) FROM news_study_call;"));

        // A hundred and thirty are spent and fifty kept. Of sixty-five left a tenth is kept for earlier tickers, which leaves fifty-nine and no
        // pair on each index; of sixty-six it leaves the sixty that read one winner and one other stock on each.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((false, "news-study: 65 news calls are left, too few to read one winner and one other stock on each index."), await StudyOver(store, quiet, trades, most: 245, clock: clock).WinnersAsync());
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_stock;"));

        // Each stock that rose has a story a month before, one in its month and one planted after the month's last close; the others have none
        // under the ticker they trade under now, and the one of them that changed it was called Former before.
        static string Called(string ticker) => (ticker == "OLDL" ? "Former " : "Name ") + ticker;

        var news = new StockNews(
            (from index in new[] { "G", "M", "S" }
             from at in Enumerable.Range(0, 10)
             select $"W{index}{(char)('A' + at)}").Append("OLDL").ToDictionary(ticker => ticker, ticker => (List<NewsArticle>)
             [
                 .. new[] { new DateTimeOffset(2018, 12, 12, 15, 0, 0, TimeSpan.Zero), new DateTimeOffset(2019, 1, 11, 15, 0, 0, TimeSpan.Zero), new DateTimeOffset(2019, 2, 11, 15, 0, 0, TimeSpan.Zero) }
                     .Select(day => new NewsArticle(day, FormattableString.Invariant($"{Called(ticker)} Works wins an order in {day:MMMM}"), FormattableString.Invariant($"https://example.invalid/{ticker}/{day:yyyyMMdd}"), "example.invalid", [ticker], "Ships are ordered.", [ticker])),
                 new(new DateTimeOffset(2019, 1, 31, 21, 0, 0, TimeSpan.Zero), $"{Called(ticker)} Works PLANTED AT THE CLOSE", $"https://example.invalid/{ticker}/january", "example.invalid", [ticker], "It rose.", [ticker]),
                 new(new DateTimeOffset(2019, 2, 28, 21, 0, 0, TimeSpan.Zero), $"{Called(ticker)} Works PLANTED AT THE CLOSE", $"https://example.invalid/{ticker}/february", "example.invalid", [ticker], "It rose.", [ticker]),
             ]));

        // In January a stock has two stories up to its last close, December's and its own; in February three, January's two before its own.
        var model = new StudyModel(request => $"{{\"story\":{(request.Text.Contains("in February", StringComparison.Ordinal) ? 3 : 2)},\"happened\":\"Ships are ordered.\",\"kind\":\"a contract or an order\",\"way\":\"good for the company\",\"new\":\"new\",\"expected\":\"better than expected\"}}");

        // The first start draws and reads nothing, each stock named with its month so its earlier tickers can be looked up.
        var (drew, drawn) = await StudyOver(store, news, model, most: 246, clock: clock).WinnersAsync();

        Assert.True(drew);
        Assert.Equal($"news-study: 6 stocks are drawn: {string.Join(", ", Query(store, "SELECT ticker || ' ' || substr(month, 1, 7) FROM news_study_stock ORDER BY number;"))}. Look up what they traded under before, store it with 'news-study --tickers <file>' and run 'news-study --winners' again to read them.", drawn);
        Assert.Empty(news.Asked);

        // The three that did not win have no story, and are left unread until someone has looked them up; one of them traded as OLDL.
        var others = Query(store, "SELECT ticker FROM news_study_stock WHERE winner = 0 ORDER BY number;");

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(
            (false, $"news-study: 3 of 6 stocks' months read, then it ended: no story of its own is found for 3 of them and nobody has looked up whether the stock traded under another ticker then: {string.Join(", ", others)}. Store what is found with 'news-study --tickers <file>' and run it again. 190 of the 5,000 news calls are spent."),
            await StudyOver(store, news, model, clock: clock).WinnersAsync());
        clock.Advance(TimeSpan.FromMinutes(1));
        await StudyOver(store, news, model, clock: clock).TickersAsync(await StudyTickersFileAsync(store, new(others[0], "OLDL", null, new DateOnly(2019, 3, 31), "Former OLDL Works Inc", "r"), new(others[1], null, null, null, null, "r"), new(others[2], null, null, null, null, "r")));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((true, "news-study: 3 of 6 stocks' months read. 230 of the 5,000 news calls are spent."), await StudyOver(store, news, model, clock: clock).WinnersAsync());

        Assert.Equal(["1|GSPC|1|12", "2|GSPC|0|12", "3|MID|1|12", "4|MID|0|12", "5|SML|1|12", "6|SML|0|12"], Query(store, "SELECT number, index_code, winner, members FROM news_study_stock ORDER BY number;"));
        Assert.Equal(["3"], Query(store, "SELECT COUNT(*) FROM news_study_stock AS w JOIN news_study_stock AS o ON o.number = w.number + 1 AND o.month = w.month AND o.index_code = w.index_code WHERE w.winner = 1 AND w.ticker LIKE 'W%' AND o.ticker LIKE 'L%';"));
        Assert.Equal(["6"], Query(store, "SELECT COUNT(*) FROM news_study_stock WHERE company = 'NAME ' || ticker || ' WORKS INC';"));
        Assert.Equal(["0|answered|1", "0|no news|2", "1|answered|3"], Query(store, "SELECT s.winner, a.outcome, COUNT(*) FROM news_study_answer AS a JOIN news_study_stock AS s ON s.number = a.number WHERE a.study = 'winners' GROUP BY s.winner, a.outcome ORDER BY s.winner, a.outcome;"));

        // Each was asked for a month at a time, the month before and its own to the last session of it, and the one that changed its ticker
        // under both of them.
        Assert.Equal(20, news.Asked.Count);
        Assert.Equal(2, news.Asked.Count(asked => asked.Ticker == "OLDL"));
        Assert.All(news.Asked, asked => Assert.Equal(1, asked.From.Day));
        Assert.Equal(["winners|20|100"], Query(store, "SELECT study, COUNT(*), SUM(calls) FROM news_study_call WHERE study = 'winners' GROUP BY study;"));

        // Nothing from a month's last close on was handed over or kept, and no request says which stock rose, by how much or at what price.
        Assert.Equal(["0"], Query(store, "SELECT COUNT(*) FROM news_study_story AS t JOIN news_study_stock AS s ON s.number = t.number WHERE t.study = 'winners' AND t.title LIKE '%PLANTED%' AND substr(t.published_at, 1, 7) = substr(s.month, 1, 7);"));
        Assert.Equal(4, model.Asked.Count);
        Assert.All(model.Asked, request =>
        {
            Assert.Equal(WinnerQuestion.System, request.Instruction);
            Assert.DoesNotContain("winner", request.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("%", request.Text, StringComparison.Ordinal);
            Assert.Matches(@"^Company: NAME ([WL]\w\w) WORKS INC \(\1\)\nIndustry: not known\n\nThe stories:\n\[1\] ", request.Text);
            Assert.Equal(4, request.Text.Split("\n\n").Length - (request.Text.Contains("in February", StringComparison.Ordinal) ? 1 : 0));
        });

        // Started again it draws nothing and asks nothing.
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((true, "news-study: 0 of 6 stocks' months read. 230 of the 5,000 news calls are spent."), await StudyOver(store, news, model, clock: clock).WinnersAsync());
        Assert.Equal((20, 4), (news.Asked.Count, model.Asked.Count));
        Assert.Throws<SqliteException>(() => store.Execute("UPDATE news_study_stock SET run_id = 'x';"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM news_study_stock;"));

        var file = Path.Combine(store.Root, "winners.json");

        Assert.Equal((true, $"news-study: 6 of 6 stocks' months written to {file}."), await StudyOver(store, news, model, clock: clock).WriteWinnersAsync(file));

        using var written = JsonDocument.Parse(await File.ReadAllTextAsync(file));

        foreach (var winner in written.RootElement.GetProperty("stocks").EnumerateArray().Where(stock => stock.GetProperty("winner").GetBoolean()))
        {
            // The story of its month came out on the 11th after that day's open, so it is bought at the next weekday's.
            var january = winner.GetProperty("month").GetString() == "2019-01-01";
            var session = winner.GetProperty("sessions").EnumerateArray().Single(one => one[0].GetString() == (january ? "2019-01-14" : "2019-02-12"));

            Assert.Equal((session[0].GetString(), session[1].GetString()), (winner.GetProperty("buy").GetProperty("on").GetString(), winner.GetProperty("buy").GetProperty("open").GetDecimal().ToString(CultureInfo.InvariantCulture)));
            Assert.InRange(winner.GetProperty("buy").GetProperty("already").GetDouble(), 0.0, 1.0);

            // Each of the twelve closed a hundredth over its open, and 21 sessions past the month's last are kept.
            Assert.Equal((1 / 0.99) - 1, session[3].GetDouble(), 6);

            // What they made from the closes before is the twelve's own average over the stored closes of the two days.
            var average = Assert.Single(Query(store, FormattableString.Invariant($"SELECT AVG(CAST(b.close AS REAL) / a.close - 1) FROM long_bar AS b JOIN long_bar AS a ON a.ticker = b.ticker AND a.session_date = (SELECT MAX(session_date) FROM long_bar WHERE session_date < b.session_date) WHERE b.session_date = '{session[0].GetString()}' AND substr(b.ticker, 2, 1) = (SELECT substr(index_code, 1, 1) FROM news_study_stock WHERE number = {winner.GetProperty("number").GetInt32()});")));

            Assert.Equal(double.Parse(average, CultureInfo.InvariantCulture), session[4].GetDouble(), 9);
            Assert.Equal(21, winner.GetProperty("sessions").EnumerateArray().Count(one => string.CompareOrdinal(one[0].GetString(), winner.GetProperty("to").GetString()) > 0));
        }

        Assert.Equal((WinnerCheck.AnyGoodNews, 3, 1), (written.RootElement.GetProperty("found")[0].GetProperty("kind").GetString(), written.RootElement.GetProperty("found")[0].GetProperty("winners").GetInt32(), written.RootElement.GetProperty("found")[0].GetProperty("others").GetInt32()));
        Assert.Equal(JsonValueKind.Null, written.RootElement.GetProperty("found")[0].GetProperty("chance").ValueKind);
    }

    // Prices stored to 1 March 2019 hold a month of sessions after January's last day and none after February's, so every stock drawn is
    // January's. The run ends for a scheduled one and at the calls named, and the file counts nothing before every stock is read. Where two
    // indexes hold the same twelve stocks, the two that did not win are drawn on the first of them and the second has none left.
    [Fact]
    public async Task AWinnersMonthIsDrawnWithAWholeHoldingAfterItAndNothingIsCountedBeforeEveryStockIsRead()
    {
        var quiet = new StockNews(new Dictionary<string, List<NewsArticle>>());
        var model = new StudyModel(StudyAnswersAll);
        var clock = new CallClock(TestedAt);

        async Task<(TemporaryStore Store, Func<int, TradeNewsStudy> Study)> OwnTradesReadAsync(bool shared)
        {
            var (store, folder) = await StudyStoreAsync();

            StudyHistoryStored(store, new DateOnly(2019, 3, 1), shared);

            TradeNewsStudy Study(int most)
            {
                clock.Advance(TimeSpan.FromMinutes(1));

                return StudyOver(store, quiet, model, most, clock);
            }

            await Study(5000).DrawAsync(folder);
            await Study(5000).TickersAsync(await StudyTickersFileAsync(store,
                [.. StudyNoneEarlier(), .. from index in new[] { "G", "M", "S" } from at in Enumerable.Range(0, 12) select new StudyTicker($"{(at < 10 ? "W" : "L")}{index}{(char)('A' + at)}", null, null, null, null, "r")]));
            await Study(5000).ReadAsync();

            return (store, Study);
        }

        var (store, study) = await OwnTradesReadAsync(shared: false);

        using var held = store;

        Assert.StartsWith("news-study: 12 stocks are drawn: ", (await study(320).WinnersAsync()).Said, StringComparison.Ordinal);

        Directory.CreateDirectory(Path.Combine(store.Root, EquityBrief.Core.Configuration.RunningWork.FolderName));

        using (new FileStream(Path.Combine(store.Root, EquityBrief.Core.Configuration.RunningWork.FolderName, "nightly-999999999.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
        {
            Assert.Equal((false, "news-study: 0 of 12 stocks' months read, then it ended: the night runs, so run it again once that has finished. 130 of the 320 news calls are spent."), await study(320).WinnersAsync());
        }

        Assert.Equal(["2019-01-01|12"], Query(store, "SELECT month, COUNT(*) FROM news_study_stock GROUP BY month;"));
        Assert.Equal((false, "news-study: 3 of 12 stocks' months read, then it ended: the 210 news calls are spent but the 50 kept for a request asked again. 160 of the 210 news calls are spent."), await study(210).WinnersAsync());

        var file = Path.Combine(store.Root, "winners.json");

        Assert.Equal((true, $"news-study: 3 of 12 stocks' months written to {file}."), await study(5000).WriteWinnersAsync(file));

        using (var part = JsonDocument.Parse(await File.ReadAllTextAsync(file)))
        {
            Assert.Equal((12, 3, JsonValueKind.Null), (part.RootElement.GetProperty("drawn").GetInt32(), part.RootElement.GetProperty("read").GetInt32(), part.RootElement.GetProperty("found").ValueKind));
        }

        var (same, again) = await OwnTradesReadAsync(shared: true);

        using var alike = same;

        Assert.Equal((false, "news-study: on SML only 0 winners can be drawn, and 2 are asked, so no winner is drawn."), await again(320).WinnersAsync());
        Assert.Equal(["0"], Query(same, "SELECT COUNT(*) FROM news_study_stock;"));
    }
}
