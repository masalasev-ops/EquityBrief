using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.News;
using EquityBrief.Core.NewsStudy;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Winners;
using EquityBrief.Data;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.Winners;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.News;

// The second study, of the big winners, with the calls the first leaves. Each month's ten on each index are worked from the stored
// prices as the page of winners works them, as many are drawn as the calls allow with one other stock of the same month beside each,
// and the model names the one story of each that mattered most without being told which rose. Code alone counts what it found.
// see: The news study of the big winners takes at most 5,000 calls, a sample of winners and of other stocks first
// see: The big winners' news is read beside one other stock of the same month, and the model is never told which is which
public sealed partial class TradeNewsStudy
{
    const string OfWinners = "winners";

    public const string DrawWinnersStage = "news-study-draw-winners";

    public const string WinnersStage = "news-study-winners";

    // The time from a session's open to its close.
    static readonly TimeSpan OpenToClose = TimeSpan.FromHours(6.5);

    sealed record DrawnStock(int Number, StudyMonth Stock, string Company, string? Industry, DateOnly To, decimal Before, IReadOnlyList<StudySession> Sessions)
    {
        // Nothing from the month's last close on is read.
        public DateTimeOffset Until => PickerMorning.OpenOf(To, Zone) + OpenToClose;
    }

    const string AllStocks = @"
        SELECT number, index_code, month, ticker, company, industry, winner, rose, from_close, to_session, members, sessions
        FROM news_study_stock ORDER BY number;
    ";

    // A stock's name in a month long past: the index's own where it held the stock that day, or the one its fund listed it under
    // nearest the day, since a code may stand for another company now.
    const string NameThen = @"
        SELECT COALESCE(
            (SELECT name FROM membership WHERE ticker = $ticker AND name IS NOT NULL AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session) ORDER BY joined DESC LIMIT 1),
            (SELECT name FROM long_holding WHERE ticker = $ticker ORDER BY ABS(julianday(period) - julianday($session)) LIMIT 1),
            (SELECT name FROM membership WHERE ticker = $ticker AND name IS NOT NULL ORDER BY joined DESC LIMIT 1));
    ";

    const string WinnersDone = "SELECT number FROM news_study_answer WHERE study = 'winners';";

    const string WinnerAnswers = "SELECT number, outcome, stories, found, answer, cause, read_at FROM news_study_answer WHERE study = 'winners' ORDER BY number;";

    // The share of the calls left that is kept for the earlier tickers of the stocks drawn, as one part in so many.
    const int KeptForTickers = 10;

    // The sample drawn where none is yet, with every stock of it named, so what it traded under before can be looked up; and once it is
    // drawn read from where it stopped. Or why neither is done.
    public async Task<(bool Whole, string Said)> WinnersAsync(Action<string>? say = null, CancellationToken cancellation = default)
    {
        await using (var connection = await OpenAsync(cancellation))
        {
            var trades = await TradesAsync(connection, cancellation);
            var done = await DoneAsync(connection, cancellation);
            var left = trades.Count(trade => !done.Contains((trade.Number, trade.Half == Earlier ? OfNews : OfSuggestions)));

            if (trades.Count == 0 || left > 0)
            {
                return (false, FormattableString.Invariant($"{Verb}: {(trades.Count == 0 ? "no trade is drawn yet" : $"{left} of our own trades are not read yet")}, and the winners are read with the calls those leave."));
            }

            if ((await StocksAsync(connection, cancellation)).Count == 0)
            {
                if (await DrawWinnersAsync(connection, say, cancellation) is { } refused)
                {
                    return (false, refused);
                }

                var drawn = await StocksAsync(connection, cancellation);

                return (true, FormattableString.Invariant($"{Verb}: {drawn.Count} stocks are drawn: {string.Join(", ", drawn.Select(one => FormattableString.Invariant($"{one.Stock.Ticker} {one.Stock.Month:yyyy-MM}")))}. Look up what they traded under before, store it with '{Verb} --tickers <file>' and run '{Verb} --winners' again to read them."));
            }
        }

        return await ReadWinnersAsync(cancellation);
    }

    // As many winners on each index as the calls left allow, each with one other stock of its month, and with each the prices its news
    // is held against; or why none is drawn, with nothing stored.
    async Task<string?> DrawWinnersAsync(SqliteConnection connection, Action<string>? say, CancellationToken cancellation)
    {
        var started = clock.UtcNow;
        var calls = most - KeptCalls - await ScalarAsync(connection, Spent, cancellation);

        if (WinnerSample.EachFor(calls - (calls / KeptForTickers), Indexes.Count) is var winners && winners == 0)
        {
            return FormattableString.Invariant($"{Verb}: {calls:N0} news calls are left, too few to read one winner and one other stock on each index.");
        }

        var history = new LongHistoryReader(databaseFile);
        var newest = await history.NewestSessionAsync(cancellation);
        var industries = await OrderNewsReader.SubIndustriesAsync(connection, cancellation);
        var drawn = new List<DrawnStock>();

        foreach (var index in Indexes)
        {
            var laid = new PastWinners.Laid(await history.ReadAsync(index, newest, say, cancellation));

            // The months a whole holding after their last day is stored for, whichever day of them a story came out on.
            var months = WinnerMonths.EndedBy(newest)
                .Select(month => (Month: month, Own: laid.SessionsOf(month)))
                .Where(one => one.Own is { } own && laid.Ends(own.Last, WinnerCheck.Held))
                .Select(one => (one.Month, one.Own!.Value.First, one.Own!.Value.Last))
                .ToArray();
            var all = months.SelectMany(month => MonthsOf(index, month.Month, laid.StocksOf(month.Month, month.First, month.Last))).ToArray();
            var (pairs, why) = WinnerSample.Of(all, winners, drawn.Select(one => one.Stock.Ticker));

            if (why is not null)
            {
                return $"{Verb}: on {index} {why}, so no winner is drawn.";
            }

            foreach (var (winner, other) in pairs)
            {
                var (_, first, last) = months.Single(one => one.Month == winner.Month);
                var held = laid.StocksOf(winner.Month, first, laid.After(last, WinnerCheck.Held)!.Value);
                var average = IndexOn(held);

                foreach (var stock in new[] { winner, other })
                {
                    var bars = held.First(one => one.Ticker == stock.Ticker).Bars;

                    drawn.Add(new DrawnStock(
                        drawn.Count + 1,
                        stock,
                        await NameThenAsync(connection, stock.Ticker, stock.Month, cancellation),
                        industries.GetValueOrDefault(stock.Ticker),
                        last,
                        bars.Last(bar => bar.Session < stock.Month).Close,
                        [.. bars.Where(bar => bar.Session >= stock.Month).Select(bar => new StudySession(bar.Session, bar.Open, bar.Close, average[bar.Session].InTheDay, average[bar.Session].OnTheDay))]));
                }
            }

            say?.Invoke(FormattableString.Invariant($"{Verb}: {pairs.Count} winners and {pairs.Count} other stocks drawn on {index} of {months.Length} months"));
        }

        await using var transaction = connection.BeginTransaction();

        foreach (var one in drawn)
        {
            await RunAsync(connection, transaction, InsertStock, cancellation,
                ("$number", one.Number), ("$index_code", one.Stock.Index), ("$month", Day(one.Stock.Month)), ("$ticker", one.Stock.Ticker), ("$company", one.Company), ("$industry", one.Industry),
                ("$winner", one.Stock.Winner ? 1 : 0), ("$rose", one.Stock.Rose), ("$from_close", Money.ToStorage(one.Before)), ("$to_session", Day(one.To)), ("$members", one.Stock.Members),
                ("$sessions", JsonSerializer.Serialize(one.Sessions.Select(Kept), Plain)), ("$drawn_at", Stamp(started)), ("$run_id", RunIdFor(started)));
        }

        await RecordAsync(connection, transaction, DrawWinnersStage, started, drawn.Count, 0, 0, new { drawn = drawn.Count, winners, calls }, cancellation);
        await transaction.CommitAsync(cancellation);

        return null;
    }

    // Every stock of a month that closed before it and in it, its ten marked as the page of winners names them.
    static IEnumerable<StudyMonth> MonthsOf(string index, DateOnly month, IReadOnlyList<WinnerStock> stocks)
    {
        var ten = MonthWinners.Ten(month, stocks).Select(one => one.Ticker).ToHashSet(StringComparer.Ordinal);

        return from stock in stocks
               let before = stock.Bars.Where(bar => bar.Session < month).Select(bar => bar.Close).LastOrDefault()
               where before > 0m && stock.Bars[^1].Session >= month
               select new StudyMonth(index, month, stock.Ticker, ten.Contains(stock.Ticker), Core.Prices.Statistic.FromRatio((stock.Bars[^1].Close / before) - 1m), stocks.Count);
    }

    // What the index's stocks made on average each session, from their opens to their closes and from the closes before.
    static Dictionary<DateOnly, (double InTheDay, double OnTheDay)> IndexOn(IReadOnlyList<WinnerStock> stocks) =>
        stocks.SelectMany(stock => stock.Bars.Zip(stock.Bars.Skip(1), (before, bar) => (before, bar)))
            .Where(one => one.before.Close > 0m && one.bar.Open > 0m)
            .GroupBy(one => one.bar.Session)
            .ToDictionary(
                day => day.Key,
                day => (
                    day.Average(one => Core.Prices.Statistic.FromRatio((one.bar.Close / one.bar.Open) - 1m)),
                    day.Average(one => Core.Prices.Statistic.FromRatio((one.bar.Close / one.before.Close) - 1m))));

    async Task<(bool Whole, string Said)> ReadWinnersAsync(CancellationToken cancellation)
    {
        var started = clock.UtcNow;
        var runId = RunIdFor(started);

        if (settings.ModelFile is not { } relative || LocalModelFile.FolderOf(settings) is var folder && LocalModelFile.Facts(folder, relative) is null)
        {
            return (false, $"{Verb}: no file of {settings.Model} stands under LM Studio's models folder, so nothing is read.");
        }

        await using var connection = await OpenAsync(cancellation);

        var stocks = await StocksAsync(connection, cancellation);
        var done = new HashSet<int>();

        await using (var command = Command(connection, null, WinnersDone))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                done.Add(reader.GetInt32(0));
            }
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var sha = await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), relative, cancellation);
        var stored = await TextAsync(connection, StoriesRead.FirstNight, cancellation) is { } day ? DayOf(day) : (DateOnly?)null;
        var looked = await TickersLookedAsync(connection, cancellation);
        var unlooked = new List<string>();
        var (read, asked, requests) = (0, 0, news.Requests);
        string? ended = null;

        try
        {
            var loaded = await feed.PrepareAsync(cancellation);

            foreach (var stock in stocks.Where(stock => !done.Contains(stock.Number)))
            {
                if (HandRuns.MustGiveWay(dataRoot) is { } going)
                {
                    ended = $"{going} runs, so run it again once that has finished";
                }
                else
                {
                    ended = await OneAsync(stock);
                }

                if (ended is not null)
                {
                    break;
                }
            }

            ended ??= Unlooked(unlooked);

            await feed.ReleaseAsync(loaded, cancellation);
        }
        catch (ReadingRuntimeUnavailable gone)
        {
            ended = "the local model stopped answering: " + gone.Message;
        }
        catch (ProviderRefusal refused)
        {
            ended = "the news provider did not answer: " + refused.Message;
        }

        var spent = await ScalarAsync(connection, Spent, cancellation);

        await using (var transaction = connection.BeginTransaction())
        {
            await RecordAsync(connection, transaction, WinnersStage, started, read, asked, news.Requests - requests, new { read, spent, ended }, cancellation);
            await transaction.CommitAsync(cancellation);
        }

        return (ended is null, FormattableString.Invariant($"{Verb}: {read} of {stocks.Count} stocks' months read{(ended is null ? string.Empty : ", then it ended: " + ended)}. {spent:N0} of the {most:N0} news calls are spent."));

        // One stock's two months read whole and stored, or why the run ends at it with nothing of it stored.
        async Task<string?> OneAsync(DrawnStock stock)
        {
            var month = stock.Stock.Month;
            var found = new List<NewsArticle>();
            var kept = new HashSet<string>(StringComparer.Ordinal);
            var count = 0;

            foreach (var (from, to) in new[] { (month.AddMonths(-1), month.AddDays(-1)), (month, stock.To) })
            {
                var (articles, more, keys, why) = await AskedAsync(connection, OfWinners, StudyTickers.Of(looked, stock.Stock.Ticker, from, to), stock.Until, stored, runId, cancellation);

                if (articles is null)
                {
                    return why;
                }

                found.AddRange(articles);
                kept.UnionWith(keys);
                count += more;
            }

            var members = await MemberCompanies.NamesAsync(connection, month, cancellation);
            StudyStory[] stories =
            [
                .. StudyStories.Between(found, StudyTickers.NamesOf(looked, stock.Stock.Ticker, stock.Company, month.AddMonths(-1), stock.To), members, month.AddMonths(-1), stock.Until, WinnerQuestion.Stories)
                    .OrderBy(story => story.Published).ThenBy(story => story.Title, StringComparer.Ordinal),
            ];

            if (stories.Length == 0 && !looked.Any(one => one.Ticker == stock.Stock.Ticker))
            {
                unlooked.Add(stock.Stock.Ticker);

                return null;
            }

            var prompt = WinnerQuestion.Prompt(stock.Company, stock.Stock.Ticker, stock.Industry, stories);
            var (answer, cause, seconds) = stories.Length == 0
                ? ((WinnerAnswer?)null, (string?)null, 0.0)
                : await QuestionAsync(WinnerQuestion.System, prompt, WinnerQuestion.Schema(stories.Length), WinnerQuestion.AnswerTokens, said => WinnerQuestion.Read(said, stories.Length), () => asked++, cancellation);
            var now = clock.UtcNow;

            await using var transaction = connection.BeginTransaction();

            for (var place = 0; place < stories.Length; place++)
            {
                var story = stories[place];

                await RunAsync(connection, transaction, InsertStory, cancellation,
                    ("$study", OfWinners), ("$number", stock.Number), ("$place", place + 1), ("$of_industry", 0), ("$story_key", story.Key),
                    ("$title", story.Title), ("$link", story.Link), ("$source", story.Source), ("$published_at", Stamp(story.Published)), ("$before_at", Stamp(stock.Until)),
                    ("$text", story.Text), ("$held", kept.Contains(story.Key) ? 1 : 0), ("$read_at", Stamp(now)), ("$run_id", runId));
            }

            await RunAsync(connection, transaction, InsertAnswer, cancellation,
                ("$study", OfWinners), ("$asked", OfNews), ("$number", stock.Number), ("$outcome", stories.Length == 0 ? NoNews : answer is null ? Unreadable : Answered),
                ("$stories", stories.Length), ("$industry", 0), ("$found", count), ("$answer", answer is null ? null : JsonSerializer.Serialize(answer, Plain)), ("$cause", cause),
                ("$prompt_sha256", Hashed(WinnerQuestion.System + prompt)), ("$model", settings.Model), ("$model_sha256", sha), ("$seconds", seconds), ("$read_at", Stamp(now)), ("$run_id", runId));
            await transaction.CommitAsync(cancellation);

            read++;

            return null;
        }
    }

    // Everything the second study holds so far written to one file, each stock with its prices, its news, what the model named and what
    // buying after it came to, and each kind of news counted once every stock is read.
    public async Task<(bool Written, string Said)> WriteWinnersAsync(string file, CancellationToken cancellation = default)
    {
        await using var connection = await OpenAsync(cancellation);

        var stocks = await StocksAsync(connection, cancellation);
        var answers = new Dictionary<int, (string Outcome, int Stories, int Found, string? Answer, string? Cause, string ReadAt)>();

        await using (var command = Command(connection, null, WinnerAnswers))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                answers[reader.GetInt32(0)] = (reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetString(6));
            }
        }

        var rows = new List<WinnerRow>();
        var held = new List<object>();

        foreach (var stock in stocks.Where(stock => answers.ContainsKey(stock.Number)))
        {
            var own = answers[stock.Number];
            var stories = await StoriesAsync(connection, OfWinners, stock.Number, cancellation);
            var answer = own.Answer is { } said ? JsonSerializer.Deserialize<WinnerAnswer>(said, Plain) : null;
            var row = new WinnerRow(stock.Stock, stock.Before, stock.To, stock.Sessions, answer, answer is { Story: > 0 and var at } ? stories[at - 1].Published : null);

            rows.Add(row);
            held.Add(new
            {
                stock.Number, stock.Stock.Index, stock.Stock.Month, stock.Stock.Ticker, stock.Company, stock.Industry, stock.Stock.Winner, stock.Stock.Rose, stock.Stock.Members, stock.Before, stock.To,
                own.Outcome, own.Cause, own.Found, own.ReadAt, answer, buy = WinnerCheck.BuyOf(row, OpenOf), sessions = stock.Sessions.Select(Kept), stories = stories.Select(story => story.Drawn),
            });
        }

        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new
        {
            drawn = stocks.Count,
            read = held.Count,
            spent = await ScalarAsync(connection, Spent, cancellation),
            knowledgeEnds = settings.KnowledgeCutoff,
            found = held.Count > 0 && held.Count == stocks.Count ? WinnerCheck.Of(rows, OpenOf) : null,
            stocks = held,
        }, Spaced), new UTF8Encoding(false), cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {held.Count} of {stocks.Count} stocks' months written to {file}."));

        static DateTimeOffset OpenOf(DateOnly day) => PickerMorning.OpenOf(day, Zone);
    }

    static async Task<IReadOnlyList<(DateTimeOffset Published, object Drawn)>> StoriesAsync(SqliteConnection connection, string study, int number, CancellationToken cancellation)
    {
        await using var command = Command(connection, null,
            "SELECT place, title, link, source, published_at, text, held FROM news_study_story WHERE study = $study AND number = $number ORDER BY place;", ("$study", study), ("$number", number));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var stories = new List<(DateTimeOffset, object)>();

        while (await reader.ReadAsync(cancellation))
        {
            stories.Add((InstantOf(reader.GetString(4)), new
            {
                place = reader.GetInt64(0),
                title = reader.GetString(1),
                link = reader.IsDBNull(2) ? null : reader.GetString(2),
                source = reader.GetString(3),
                published = reader.GetString(4),
                text = reader.GetString(5),
                held = reader.GetInt64(6) == 1,
            }));
        }

        return stories;
    }

    static object[] Kept(StudySession session) =>
        [Day(session.Day), Money.ToStorage(session.Open), Money.ToStorage(session.Close), session.IndexInTheDay, session.IndexOnTheDay];

    static async Task<IReadOnlyList<DrawnStock>> StocksAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, AllStocks);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var stocks = new List<DrawnStock>();

        while (await reader.ReadAsync(cancellation))
        {
            stocks.Add(new DrawnStock(
                reader.GetInt32(0),
                new StudyMonth(reader.GetString(1), Date(reader.GetString(2)), reader.GetString(3), reader.GetInt64(6) == 1, reader.GetDouble(7), reader.GetInt32(10)),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                Date(reader.GetString(9)),
                Money.FromStorage(reader.GetString(8)),
                [
                    .. JsonNode.Parse(reader.GetString(11))!.AsArray().Select(session => session!.AsArray()).Select(session => new StudySession(
                        Date(session[0]!.GetValue<string>()), Money.FromStorage(session[1]!.GetValue<string>()), Money.FromStorage(session[2]!.GetValue<string>()), session[3]!.GetValue<double>(), session[4]!.GetValue<double>())),
                ]));
        }

        return stocks;

        static DateOnly Date(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    static async Task<string> NameThenAsync(SqliteConnection connection, string ticker, DateOnly day, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, NameThen, ("$ticker", ticker), ("$session", Day(day)));

        return await command.ExecuteScalarAsync(cancellation) as string ?? ticker;
    }
}
