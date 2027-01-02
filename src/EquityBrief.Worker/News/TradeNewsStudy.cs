using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.News;
using EquityBrief.Core.NewsStudy;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.SharedAccounts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.News;

// The study of what the news before a buy said of our own finished trades. It draws the trades from the saved orders of the shared
// account test and reads the earlier half of them, each with its company's news, its industry's and the market's, and beside what its
// index's fund made over the same days. It then has the local model suggest what separates those that made money, writes that down, and
// only then reads a story of the later half.
//
// It adds rows to its own tables and to the run log and changes nothing else; nothing it finds reaches a rule, an order, an account or
// the AI stock picker. Each request to the news provider is written down before it is asked, so a run that breaks can never have spent
// more than the store says, and no request is made past the number named for both studies. The first twenty trades were read once before
// the market's news was, for the operator to see; those rows stay and are read no more, and the twenty are read with the others.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
public sealed partial class TradeNewsStudy(INameNewsFeed news, Func<int> attempts, IReadingModelFeed feed, LocalModelSettings settings, IClock clock, string databaseFile, string dataRoot, Func<TimeSpan, CancellationToken, Task>? wait = null, int each = StudySample.Each, int shown = StudySample.First, int most = TradeNewsStudy.MostCalls) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.NewsArticle, Touch.Read),
            new StoreTouch(Store.LongHolding, Touch.Read),
            new StoreTouch(Store.NewsStudyTrade, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyStock, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyCall, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyStory, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyAnswer, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyTicker, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyMarket, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyTradeStory, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyTradeFigure, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsStudyTradeAnswer, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.News, Feed.LocalModel]);

    public const string Verb = "news-study";

    public const string DrawStage = "news-study-draw";

    public const string TickersStage = "news-study-tickers";

    // The most calls both studies may spend, and how many of them are kept for a request the provider has to be asked again.
    public const int MostCalls = 5000;
    public const int KeptCalls = 50;

    const string Trades = "trades";

    const string Earlier = "earlier";
    const string Later = "later";

    const string OfNews = "news";
    const string Suggest = "suggest";
    const string OfSuggestions = "suggestions";

    const string Answered = "answered";
    const string NoNews = "no news";
    const string Unreadable = "unreadable";

    public static IReadOnlyList<string> Indexes { get; } = ["GSPC", "MID", "SML"];

    static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static readonly JsonSerializerOptions Spaced = new(Plain) { WriteIndented = true };

    static readonly TimeZoneInfo Zone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

    // One trade as the store holds it, with its number and the company its industry's news is read by.
    sealed record Drawn(int Number, StudyTrade Trade, string Company, string? ReadBy, string Half, bool First)
    {
        public DateTimeOffset Open => PickerMorning.OpenOf(Trade.Bought, Zone);
    }

    // The stories handed over of a trade, how many were found in all, and which the store held already.
    sealed record Gathered(IReadOnlyList<StudyStory> Stories, int Found, IReadOnlySet<string> Held);

    public static string RunIdFor(DateTimeOffset at) => Verb + "-" + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    const string InsertTrade = @"
        INSERT INTO news_study_trade (number, index_code, family, ticker, company, industry, industry_read_by, listed, bought, buy, ended, sale, half, shown_first, knowledge_ends, drawn_at, run_id)
        VALUES ($number, $index_code, $family, $ticker, $company, $industry, $industry_read_by, $listed, $bought, $buy, $ended, $sale, $half, $shown_first, $knowledge_ends, $drawn_at, $run_id);
    ";

    const string InsertStock = @"
        INSERT INTO news_study_stock (number, index_code, month, ticker, company, industry, winner, rose, from_close, to_session, members, sessions, drawn_at, run_id)
        VALUES ($number, $index_code, $month, $ticker, $company, $industry, $winner, $rose, $from_close, $to_session, $members, $sessions, $drawn_at, $run_id);
    ";

    const string InsertCall = @"
        INSERT INTO news_study_call (study, ticker, from_date, to_date, calls, asked_at, run_id)
        VALUES ($study, $ticker, $from_date, $to_date, $calls, $asked_at, $run_id);
    ";

    const string InsertStory = @"
        INSERT INTO news_study_story (study, number, place, of_industry, story_key, title, link, source, published_at, before_at, text, held, read_at, run_id)
        VALUES ($study, $number, $place, $of_industry, $story_key, $title, $link, $source, $published_at, $before_at, $text, $held, $read_at, $run_id);
    ";

    const string InsertAnswer = @"
        INSERT INTO news_study_answer (study, asked, number, outcome, stories, industry, found, answer, cause, prompt_sha256, model, model_sha256, seconds, read_at, run_id)
        VALUES ($study, $asked, $number, $outcome, $stories, $industry, $found, $answer, $cause, $prompt_sha256, $model, $model_sha256, $seconds, $read_at, $run_id);
    ";

    const string InsertTicker = @"
        INSERT INTO news_study_ticker (ticker, earlier, since, until, name, read_from, looked_at, run_id)
        VALUES ($ticker, $earlier, $since, $until, $name, $read_from, $looked_at, $run_id);
    ";

    const string InsertMarket = @"
        INSERT INTO news_study_market (month, story_key, title, link, source, published_at, text, read_at, run_id)
        VALUES ($month, $story_key, $title, $link, $source, $published_at, $text, $read_at, $run_id);
    ";

    const string InsertTradeStory = @"
        INSERT INTO news_study_trade_story (number, place, of_whom, story_key, title, link, source, published_at, before_at, text, held, read_at, run_id)
        VALUES ($number, $place, $of_whom, $story_key, $title, $link, $source, $published_at, $before_at, $text, $held, $read_at, $run_id);
    ";

    const string InsertTradeFigure = @"
        INSERT INTO news_study_trade_figure (number, fund, fund_made, story, story_days, since_story, stock_before, fund_before, worked_at, run_id)
        VALUES ($number, $fund, $fund_made, $story, $story_days, $since_story, $stock_before, $fund_before, $worked_at, $run_id);
    ";

    const string InsertTradeAnswer = @"
        INSERT INTO news_study_trade_answer (asked, number, outcome, stories, industry, market, found, answer, cause, prompt_sha256, model, model_sha256, seconds, read_at, run_id)
        VALUES ($asked, $number, $outcome, $stories, $industry, $market, $found, $answer, $cause, $prompt_sha256, $model, $model_sha256, $seconds, $read_at, $run_id);
    ";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows_written, $model_calls, $network_requests, '0', $detail);
    ";

    const string AllTrades = @"
        SELECT number, index_code, family, ticker, company, industry, industry_read_by, listed, bought, buy, ended, sale, half, shown_first
        FROM news_study_trade ORDER BY number;
    ";

    // A stock's name as it stood on a day, its newest where none stood.
    const string NameOn = @"
        SELECT name FROM membership WHERE ticker = $ticker AND name IS NOT NULL
        ORDER BY ((joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session)) DESC, joined DESC LIMIT 1;
    ";

    // What each member was worth on the night nearest before a day, or on the first night that read them where none came before it.
    const string SizesNear = @"
        SELECT DISTINCT ticker, company_value FROM member_reading
        WHERE session_date = COALESCE(
            (SELECT MAX(session_date) FROM member_reading WHERE session_date < $day AND ticker <> ''),
            (SELECT MIN(session_date) FROM member_reading WHERE ticker <> ''))
            AND ticker <> '' AND company_value IS NOT NULL;
    ";

    // Every stored story of a stock since a day, however old: the study reads the days before its own trades and no page's.
    static readonly string StoriesStored = @"
        SELECT a.title, a.link, a.source, a.published_at, a.text FROM news_article a
        WHERE a.ticker = $ticker AND " + StoriesRead.Before("a") + @"
        ORDER BY a.published_at;
    ";

    const string Spent = "SELECT COALESCE(SUM(calls), 0) FROM news_study_call;";

    const string Done = "SELECT number, asked FROM news_study_trade_answer WHERE number IS NOT NULL;";

    const string AnswersOf = "SELECT number, asked, outcome, stories, industry, market, found, answer, cause, read_at FROM news_study_trade_answer ORDER BY id;";

    const string FiguresOf = "SELECT number, fund, fund_made, story, story_days, since_story, stock_before, fund_before FROM news_study_trade_figure;";

    const string TickersLooked = "SELECT ticker, earlier, since, until, name, read_from FROM news_study_ticker ORDER BY ticker, until;";

    const string MarketOf = "SELECT title, link, source, published_at, text FROM news_study_market WHERE month = $month ORDER BY published_at, story_key;";

    // The sample drawn from the three files of saved orders and stored; or why it was not, with nothing stored.
    public async Task<(bool Drawn, string Said)> DrawAsync(string folder, CancellationToken cancellation = default)
    {
        if (settings.KnowledgeCutoff is not { } knowledgeEnds)
        {
            return (false, $"{Verb}: the settings of {settings.Model} do not say when its knowledge ends, so no trade is drawn.");
        }

        var finished = new List<StudyTrade>();

        foreach (var index in Indexes)
        {
            var file = Path.Combine(folder, index, "picks.json");

            if (!File.Exists(file))
            {
                return (false, $"{Verb}: no saved orders stand at '{file}', so no trade is drawn.");
            }

            finished.AddRange(FinishedOf(await SharedPicks.ReadAsync(file, cancellation)));
        }

        var (trades, why) = StudySample.Of(finished, knowledgeEnds, Indexes, each);

        if (why is not null)
        {
            return (false, $"{Verb}: {why}, so no trade is drawn.");
        }

        var now = clock.UtcNow;

        await using var connection = await OpenAsync(cancellation);

        if (await ScalarAsync(connection, "SELECT COUNT(*) FROM news_study_trade;", cancellation) is > 0 and var held)
        {
            return (false, FormattableString.Invariant($"{Verb}: {held} trades are drawn already, and a sample is drawn once."));
        }

        var industries = await OrderNewsReader.SubIndustriesAsync(connection, cancellation);
        var (earlier, first) = (StudySample.EarlierOf(trades), StudySample.FirstOf(trades, shown).ToHashSet());
        var rows = new List<(StudyTrade Trade, string Company, string? ReadBy)>();

        foreach (var trade in trades)
        {
            rows.Add((trade, await NameAsync(connection, trade.Ticker, trade.Bought, cancellation), await LargestAsync(connection, industries, trade, cancellation)));
        }

        await using var transaction = connection.BeginTransaction();

        for (var at = 0; at < rows.Count; at++)
        {
            var (trade, company, readBy) = rows[at];

            await RunAsync(connection, transaction, InsertTrade, cancellation,
                ("$number", at + 1), ("$index_code", trade.Index), ("$family", trade.Family), ("$ticker", trade.Ticker), ("$company", company),
                ("$industry", trade.Industry), ("$industry_read_by", readBy), ("$listed", Day(trade.Listed)), ("$bought", Day(trade.Bought)),
                ("$buy", Money.ToStorage(trade.Buy)), ("$ended", Day(trade.Ended)), ("$sale", Money.ToStorage(trade.Sale)),
                ("$half", at < earlier ? Earlier : Later), ("$shown_first", first.Contains(at) ? 1 : 0), ("$knowledge_ends", Day(knowledgeEnds)),
                ("$drawn_at", Stamp(now)), ("$run_id", RunIdFor(now)));
        }

        await RecordAsync(connection, transaction, DrawStage, now, rows.Count, 0, 0, new { drawn = rows.Count, earlier, finished = finished.Count }, cancellation);
        await transaction.CommitAsync(cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {rows.Count} trades drawn of {finished.Count(trade => trade.Bought > knowledgeEnds)} finished ones bought after {Day(knowledgeEnds)}, {earlier} of them the earlier half and {first.Count} to be shown first."));
    }

    // The tickers a stock was looked up by hand to have traded under before, taken from a file, each stock with none saying so; or why
    // the file is not taken, with nothing stored. A row held already is passed over.
    // see: A company that changed its ticker is read under its earlier one as well in the news study
    public async Task<(bool Stored, string Said)> TickersAsync(string file, CancellationToken cancellation = default)
    {
        StudyTicker[]? rows;

        try
        {
            rows = JsonSerializer.Deserialize<StudyTicker[]>(await File.ReadAllTextAsync(file, cancellation), Plain);
        }
        catch (JsonException)
        {
            rows = null;
        }

        if (rows is null || rows.Any(row => string.IsNullOrWhiteSpace(row.Ticker) || string.IsNullOrWhiteSpace(row.ReadFrom) || row.Earlier is null != row.Until is null))
        {
            return (false, $"{Verb}: '{file}' is no list of tickers, each with where it was read and an earlier one with its last day, so none is stored.");
        }

        var now = clock.UtcNow;

        await using var connection = await OpenAsync(cancellation);

        var held = (await TickersLookedAsync(connection, cancellation)).Select(one => (one.Ticker, one.Earlier)).ToHashSet();
        var added = rows.Where(row => held.Add((row.Ticker, row.Earlier))).ToArray();

        await using var transaction = connection.BeginTransaction();

        foreach (var row in added)
        {
            await RunAsync(connection, transaction, InsertTicker, cancellation,
                ("$ticker", row.Ticker), ("$earlier", row.Earlier), ("$since", row.Since is { } since ? Day(since) : null), ("$until", row.Until is { } until ? Day(until) : null),
                ("$name", row.Name), ("$read_from", row.ReadFrom), ("$looked_at", Stamp(now)), ("$run_id", RunIdFor(now)));
        }

        await RecordAsync(connection, transaction, TickersStage, now, added.Length, 0, 0, new { added = added.Length, given = rows.Length }, cancellation);
        await transaction.CommitAsync(cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {added.Length} of the {rows.Length} tickers given are stored, {added.Count(row => row.Earlier is not null)} of them with an earlier one."));
    }

    static async Task<IReadOnlyList<StudyTicker>> TickersLookedAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, TickersLooked);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var looked = new List<StudyTicker>();

        while (await reader.ReadAsync(cancellation))
        {
            looked.Add(new StudyTicker(reader.GetString(0), Word(1), Word(2) is { } since ? DayOf(since) : null, Word(3) is { } until ? DayOf(until) : null, Word(4), reader.GetString(5)));
        }

        return looked;

        string? Word(int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
    }

    // Every trade of one index that was bought and has ended. Its sale is the whole trade's as its walk stored it, with each part sold
    // on the way counted by its share and its costs off.
    static IEnumerable<StudyTrade> FinishedOf(SharedPicks picks) =>
        from strategy in picks.Strategies
        from half in strategy.Halves
        from pick in half.Picks
        where pick.Bought is not null && pick.Buy is > 0m && pick.Ended is not null && pick.Sale is not null
        select new StudyTrade(picks.Index, strategy.Family, pick.Ticker, pick.Listed, pick.Bought!.Value, pick.Buy!.Value, pick.Ended!.Value, pick.Sale!.Value, pick.Industry);

    // Every trade read with its news, the earlier half first, the suggestions written and then the later half. What is stored already is
    // not read again, so a run ended for a scheduled one goes on where it stopped. A trade no story of its own company is found for is
    // left unread while nobody has looked up whether its stock changed its ticker, and the run names each.
    public async Task<(bool Whole, string Said)> ReadAsync(CancellationToken cancellation = default)
    {
        var started = clock.UtcNow;
        var runId = RunIdFor(started);

        if (settings.ModelFile is not { } relative || LocalModelFile.FolderOf(settings) is var folder && LocalModelFile.Facts(folder, relative) is null)
        {
            return (false, $"{Verb}: no file of {settings.Model} stands under LM Studio's models folder, so nothing is read.");
        }

        await using var connection = await OpenAsync(cancellation);

        var trades = await TradesAsync(connection, cancellation);

        if (trades.Count == 0)
        {
            return (false, $"{Verb}: no trade is drawn yet, so nothing is read. Draw them with '{Verb} --draw <folder>'.");
        }

        var done = await DoneAsync(connection, cancellation);

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var sha = await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), relative, cancellation);
        var industries = await OrderNewsReader.SubIndustriesAsync(connection, cancellation);
        var stored = await TextAsync(connection, StoriesRead.FirstNight, cancellation) is { } day ? DayOf(day) : (DateOnly?)null;
        var looked = await TickersLookedAsync(connection, cancellation);
        var beside = new Beside(new LongHistoryReader(databaseFile), DateOnly.FromDateTime(started.UtcDateTime));
        var months = new Dictionary<DateOnly, IReadOnlyList<StudyStory>>();
        var unlooked = new List<string>();
        var (read, asked, requests) = (0, 0, news.Requests);
        string? ended = null;

        try
        {
            var loaded = await feed.PrepareAsync(cancellation);

            await EachAsync(Earlier, OfNews, []);

            if (ended is null)
            {
                var ideas = await IdeasAsync(connection, cancellation);

                if (ideas.Count == 0)
                {
                    (ideas, ended) = await SuggestedAsync();
                }

                await EachAsync(Later, OfSuggestions, ideas);
            }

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
            await RecordAsync(connection, transaction, Verb, started, read, asked, news.Requests - requests, new { read, spent, ended }, cancellation);
            await transaction.CommitAsync(cancellation);
        }

        return (ended is null, FormattableString.Invariant($"{Verb}: {read} trades read{(ended is null ? string.Empty : ", then it ended: " + ended)}. {spent:N0} of the {most:N0} news calls are spent."));

        // Each trade of one half that holds no answer yet, until the run has to end.
        async Task EachAsync(string half, string last, IReadOnlyList<StudyIdea> ideas)
        {
            foreach (var trade in trades.Where(trade => trade.Half == half && !done.Contains((trade.Number, last))))
            {
                if (ended is null)
                {
                    ended = await OneAsync(trade, ideas);
                }
            }

            ended ??= Unlooked(unlooked);
        }

        // One trade read whole and stored, or why the run ends at it with nothing of it stored.
        async Task<string?> OneAsync(Drawn trade, IReadOnlyList<StudyIdea> ideas)
        {
            if (HandRuns.MustGiveWay(dataRoot) is { } going)
            {
                return $"{going} runs, so run it again once that has finished";
            }

            var (gathered, why) = await GatherAsync(connection, trade, industries, looked, months, stored, runId, cancellation);

            if (gathered is null)
            {
                return why;
            }

            var (stories, own) = (gathered.Stories, gathered.Stories.Count(story => story.Of == StudyStory.Company));

            if (own == 0 && !looked.Any(one => one.Ticker == trade.Trade.Ticker))
            {
                unlooked.Add(trade.Trade.Ticker);

                return null;
            }

            var numbered = StudyQuestion.Numbered(stories);
            var prompt = StudyQuestion.Prompt(trade.Company, trade.Trade.Ticker, trade.Trade.Industry, trade.Trade.Bought, stories);
            var answers = new List<(string Asked, string Outcome, JsonNode? Answer, string? Cause, string Sha, double Seconds)>();
            StudyAnswer? said = null;

            if (stories.Count == 0)
            {
                answers.Add((OfNews, NoNews, null, null, Hashed(prompt), 0));
            }
            else
            {
                var (answer, cause, seconds) = await PutAsync(StudyQuestion.System, prompt, StudyQuestion.Schema(numbered), StudyQuestion.AnswerTokens, text => StudyQuestion.Read(text, numbered));

                said = answer;
                answers.Add((OfNews, answer is null ? Unreadable : Answered, answer is null ? null : JsonSerializer.SerializeToNode(answer, Plain), cause, Hashed(StudyQuestion.System + prompt), seconds));
            }

            var (facts, fundMade) = await beside.OfAsync(trade.Trade, said is { Story: > 0 } ? stories[said.Story - 1].Published : null, cancellation);

            if (ideas.Count > 0)
            {
                StudyIdea[] put = [.. ideas.Where(idea => idea.By is null)];
                var question = StudyIdeas.AskPrompt(prompt, IdeaGrammar.IndexWords(trade.Trade.Index), StrategyNames.Of(trade.Trade.Family), said, facts, put);
                var (answer, cause, seconds) = put.Length == 0
                    ? ([], null, 0.0)
                    : await PutAsync(StudyIdeas.AskSystem, question, StudyIdeas.AskSchema(put.Length), StudyQuestion.AnswerTokens, text => StudyIdeas.ReadAnswers(text, put.Length));

                answers.Add((OfSuggestions, answer is null ? Unreadable : Answered, answer is null ? null : JsonSerializer.SerializeToNode(StudyIdeas.Answered(ideas, facts, answer), Plain), cause, Hashed(StudyIdeas.AskSystem + question), seconds));
            }

            var now = clock.UtcNow;

            await using var transaction = connection.BeginTransaction();

            for (var place = 0; place < stories.Count; place++)
            {
                var story = stories[place];

                await RunAsync(connection, transaction, InsertTradeStory, cancellation,
                    ("$number", trade.Number), ("$place", place + 1), ("$of_whom", story.Of), ("$story_key", story.Key),
                    ("$title", story.Title), ("$link", story.Link), ("$source", story.Source), ("$published_at", Stamp(story.Published)), ("$before_at", Stamp(trade.Open)),
                    ("$text", story.Text), ("$held", gathered.Held.Contains(story.Key) ? 1 : 0), ("$read_at", Stamp(now)), ("$run_id", runId));
            }

            await RunAsync(connection, transaction, InsertTradeFigure, cancellation,
                ("$number", trade.Number), ("$fund", PaperBooks.Fund(trade.Trade.Index)), ("$fund_made", fundMade), ("$story", said is { Story: > 0 } ? said.Story : null), ("$story_days", facts.StoryDays),
                ("$since_story", facts.SinceStory), ("$stock_before", facts.Before), ("$fund_before", facts.FundBefore), ("$worked_at", Stamp(now)), ("$run_id", runId));

            foreach (var answer in answers)
            {
                await RunAsync(connection, transaction, InsertTradeAnswer, cancellation,
                    ("$asked", answer.Asked), ("$number", trade.Number), ("$outcome", answer.Outcome),
                    ("$stories", own), ("$industry", numbered - own), ("$market", stories.Count - numbered), ("$found", gathered.Found),
                    ("$answer", answer.Answer?.ToJsonString(Plain)), ("$cause", answer.Cause), ("$prompt_sha256", answer.Sha), ("$model", settings.Model), ("$model_sha256", sha),
                    ("$seconds", answer.Seconds), ("$read_at", Stamp(now)), ("$run_id", runId));
            }

            await transaction.CommitAsync(cancellation);

            read++;

            return null;
        }

        // The suggestions asked for over the earlier half's answers and stored before a story of the later half is read.
        async Task<(IReadOnlyList<StudyIdea> Ideas, string? Ended)> SuggestedAsync()
        {
            var answers = (await StoredAnswersAsync(connection, cancellation)).Where(one => one.Asked == OfNews).ToDictionary(one => one.Number!.Value);
            var figures = await FiguresAsync(connection, cancellation);
            var shown = trades.Where(trade => trade.Half == Earlier).Select(trade => (trade.Trade, One: answers[trade.Number], Figure: figures[trade.Number])).Select(one => new StudyShown(
                IdeaGrammar.IndexWords(one.Trade.Index), StrategyNames.Of(one.Trade.Family), one.Trade.Industry, one.One.Stories,
                one.One.Answer is { } said ? JsonSerializer.Deserialize<StudyAnswer>(said, Plain) : null, one.Figure.Facts, one.Trade.Made, one.Figure.FundMade)).ToArray();
            var prompt = StudyIdeas.SuggestPrompt(shown);
            var (ideas, cause, seconds) = await PutAsync(StudyIdeas.SuggestSystem, prompt, StudyIdeas.SuggestSchema(), StudyIdeas.AnswerTokens, said => StudyIdeas.ReadSuggestions(said) is ({ Count: > 0 } held, _) ? (held, null) : ((IReadOnlyList<StudyIdea>?)null, StudyIdeas.ReadSuggestions(said).Cause));

            if (ideas is null)
            {
                return ([], "no suggestion could be written down: " + cause);
            }

            await RunAsync(connection, null, InsertTradeAnswer, cancellation,
                ("$asked", Suggest), ("$number", null), ("$outcome", Answered), ("$stories", 0), ("$industry", 0), ("$market", 0), ("$found", shown.Length),
                ("$answer", JsonSerializer.Serialize(ideas, Plain)), ("$cause", null), ("$prompt_sha256", Hashed(StudyIdeas.SuggestSystem + prompt)), ("$model", settings.Model), ("$model_sha256", sha),
                ("$seconds", seconds), ("$read_at", Stamp(clock.UtcNow)), ("$run_id", runId));

            return (ideas, null);
        }

        Task<(T? Read, string? Cause, double Seconds)> PutAsync<T>(string instruction, string prompt, JsonObject schema, int answerTokens, Func<string, (T?, string?)> reads)
            where T : class =>
            QuestionAsync(instruction, prompt, schema, answerTokens, reads, () => asked++, cancellation);
    }

    // Why a run ends at stocks no story of their own was found for, where nobody has looked up their earlier tickers.
    // see: A company that changed its ticker is read under its earlier one as well in the news study
    static string? Unlooked(IReadOnlyList<string> tickers) => tickers.Count == 0
        ? null
        : FormattableString.Invariant($"no story of its own is found for {tickers.Count} of them and nobody has looked up whether the stock traded under another ticker then: {string.Join(", ", tickers)}. Store what is found with '{Verb} --tickers <file>' and run it again");

    // One question put to the model, asked once more where its answer was cut off or empty.
    async Task<(T? Read, string? Cause, double Seconds)> QuestionAsync<T>(string instruction, string prompt, JsonObject schema, int answerTokens, Func<string, (T?, string?)> reads, Action asking, CancellationToken cancellation)
        where T : class
    {
        (T? Read, string? Cause) answer = (null, "the local model did not answer");
        var seconds = 0.0;

        for (var ask = 0; ask <= ReadingSettings.AskedAgain && answer.Read is null; ask++)
        {
            asking();

            try
            {
                var reply = await feed.AskAsync(new ReadingRequest(settings.Model, instruction, prompt, ReadingSettings.Seed, answerTokens, schema), cancellation);

                seconds += reply.Seconds;
                answer = reply.FinishReason == ReleaseAnswers.BudgetReached ? (null, NewsInstruction.CutOff) : reads(reply.Content ?? string.Empty);
            }
            catch (ReadingRefused refused)
            {
                answer = (null, refused.Message);
            }
        }

        return (answer.Read, answer.Cause, seconds);
    }

    // A trade's stories in the order they are asked: the company's, its industry's through the largest other company of it and the
    // market's. Of the company's and its industry's those the store holds already are taken, and where it does not hold all thirty days
    // those the provider returns beside them. Or why the run ends here, where the calls are spent.
    async Task<(Gathered? Gathered, string? Why)> GatherAsync(SqliteConnection connection, Drawn trade, IReadOnlyDictionary<string, string> industries, IReadOnlyList<StudyTicker> looked, IDictionary<DateOnly, IReadOnlyList<StudyStory>> months, DateOnly? stored, string runId, CancellationToken cancellation)
    {
        var members = await MemberCompanies.NamesAsync(connection, trade.Trade.Bought, cancellation);
        var (from, to) = StudyStories.WindowOf(trade.Trade.Bought);
        var (own, found, held, why) = await FoundAsync(trade.Trade.Ticker);

        if (own is null)
        {
            return (null, why);
        }

        var handed = StudyStories.Own(own, StudyTickers.NamesOf(looked, trade.Trade.Ticker, trade.Company, from, to), members, trade.Trade.Bought, trade.Open);

        // It will be asked again once its earlier tickers are looked up, so nothing more is asked for it now.
        if (handed.Count == 0 && !looked.Any(one => one.Ticker == trade.Trade.Ticker))
        {
            return (new Gathered([], found, held), null);
        }

        IReadOnlyList<StudyStory> industry = [];

        if (trade.ReadBy is { } largest && industries.TryGetValue(largest, out var of))
        {
            var (others, more, kept, stopped) = await FoundAsync(largest);

            if (others is null)
            {
                return (null, stopped);
            }

            var companies = industries.Where(one => one.Value == of).Select(one => one.Key).Append(trade.Trade.Ticker).SelectMany(ticker => StudyTickers.NamesOf(looked, ticker, ticker, from, to).Select(name => name.Ticker));

            industry = StudyStories.Industry(others, companies.ToHashSet(StringComparer.Ordinal), handed, trade.Trade.Bought, trade.Open);
            found += more;
            held = held.Concat(kept).ToHashSet(StringComparer.Ordinal);
        }

        var market = new List<StudyStory>();

        for (var month = new DateOnly(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
        {
            if (!months.TryGetValue(month, out var stories))
            {
                (stories, why) = await MarketAsync(connection, month, runId, cancellation);

                if (stories is null)
                {
                    return (null, why);
                }

                months[month] = stories;
            }

            market.AddRange(stories);
        }

        return (new Gathered(StudyQuestion.InOrder([.. handed, .. industry, .. StudyMarket.Main(market, from, trade.Open)]), found, held), null);

        Task<(IReadOnlyList<NewsArticle>? Articles, int Found, IReadOnlySet<string> Held, string? Why)> FoundAsync(string ticker) =>
            AskedAsync(connection, Trades, StudyTickers.Of(looked, ticker, from, to), trade.Open, stored, runId, cancellation);
    }

    // The market's stories of one month, whose titles name one of its subjects: those the store holds, and where it holds none of the
    // month what the provider returns, stored once for every trade whose days fall in it; or why it is not asked.
    async Task<(IReadOnlyList<StudyStory>? Stories, string? Why)> MarketAsync(SqliteConnection connection, DateOnly month, string runId, CancellationToken cancellation)
    {
        var held = new List<StudyStory>();

        await using (var command = Command(connection, null, MarketOf, ("$month", Day(month))))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                held.Add(new StudyStory(reader.GetString(0), InstantOf(reader.GetString(3)), reader.GetString(4), reader.GetString(2), StudyStory.Market) { Link = reader.IsDBNull(1) ? null : reader.GetString(1) });
            }
        }

        if (held.Count > 0)
        {
            return (held, null);
        }

        var (articles, why) = await CountedAsync(connection, Trades, StudyMarket.Series, month, month.AddMonths(1).AddDays(-1), runId, cancellation);

        if (articles is null)
        {
            return (null, why);
        }

        StudyStory[] named = [.. articles.Where(story => StudyMarket.SubjectsOf(story.Title).Count > 0).Select(StudyStories.OfTheMarket).DistinctBy(story => story.Key)];

        await using var transaction = connection.BeginTransaction();

        foreach (var story in named)
        {
            await RunAsync(connection, transaction, InsertMarket, cancellation,
                ("$month", Day(month)), ("$story_key", story.Key), ("$title", story.Title), ("$link", story.Link), ("$source", story.Source), ("$published_at", Stamp(story.Published)),
                ("$text", story.Text), ("$read_at", Stamp(clock.UtcNow)), ("$run_id", runId));
        }

        await transaction.CommitAsync(cancellation);

        return (named, null);
    }

    // One stock's stories of some days before an instant, under every ticker it traded under in them: those the store holds where it
    // holds every one of the days, and otherwise those with what the provider returns beside them; or why it is not asked, where the calls
    // are spent.
    async Task<(IReadOnlyList<NewsArticle>? Articles, int Found, IReadOnlySet<string> Held, string? Why)> AskedAsync(SqliteConnection connection, string study, IReadOnlyList<(string Ticker, DateOnly From, DateOnly To)> tickers, DateTimeOffset until, DateOnly? stored, string runId, CancellationToken cancellation)
    {
        var (articles, keys, held, found) = (new List<NewsArticle>(), new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), 0);

        foreach (var (ticker, from, to) in tickers)
        {
            var after = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            var kept = await HeldAsync(connection, ticker, from, after < until ? after : until, cancellation);

            Taken(kept);
            held.UnionWith(kept.Select(KeyOf));

            if (stored is { } begins && begins <= from)
            {
                continue;
            }

            var (returned, why) = await CountedAsync(connection, study, ticker, from, to, runId, cancellation);

            if (returned is null)
            {
                return (null, 0, held, why);
            }

            Taken(returned);
        }

        return (articles, found, held, null);

        void Taken(IReadOnlyList<NewsArticle> stories)
        {
            found += stories.Count;
            articles.AddRange(stories.Where(story => keys.Add(KeyOf(story))));
        }
    }

    // One request to the provider, its calls written down before it is asked and once more for each time it had to be asked again; or why
    // it is not asked, where the calls are spent.
    async Task<(IReadOnlyList<NewsArticle>? Articles, string? Why)> CountedAsync(SqliteConnection connection, string study, string ticker, DateOnly from, DateOnly to, string runId, CancellationToken cancellation)
    {
        if (await ScalarAsync(connection, Spent, cancellation) + ProviderWeights.News > most - KeptCalls)
        {
            return (null, FormattableString.Invariant($"the {most:N0} news calls are spent but the {KeptCalls} kept for a request asked again"));
        }

        await CountAsync(ProviderWeights.News);

        var before = attempts();

        try
        {
            return (await news.ArticlesAsync(ticker, from, to, cancellation), null);
        }
        finally
        {
            if (attempts() - before - 1 is > 0 and var again)
            {
                await CountAsync(again * ProviderWeights.News);
            }
        }

        Task CountAsync(int calls) => RunAsync(connection, null, InsertCall, CancellationToken.None,
            ("$study", study), ("$ticker", ticker), ("$from_date", Day(from)), ("$to_date", Day(to)), ("$calls", calls), ("$asked_at", Stamp(clock.UtcNow)), ("$run_id", runId));
    }

    static string KeyOf(NewsArticle story) => StudyStory.KeyOf(story.Url, story.Title, story.Published);

    static async Task<IReadOnlyList<NewsArticle>> HeldAsync(SqliteConnection connection, string ticker, DateOnly from, DateTimeOffset before, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, StoriesStored, ("$ticker", ticker), ("$from", Day(from)), ("$before", Stamp(before)));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var held = new List<NewsArticle>();

        while (await reader.ReadAsync(cancellation))
        {
            held.Add(new NewsArticle(DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal), reader.GetString(0), reader.GetString(1), reader.GetString(2), [], reader.GetString(4)));
        }

        return held;
    }

    // Everything the study holds so far written to one file, each trade with its news, its answers and how it ended and each
    // suggestion with what it came to, so the pages are drawn and the figures worked again by another program without the store.
    public async Task<(bool Written, string Said)> WriteAsync(string file, CancellationToken cancellation = default)
    {
        await using var connection = await OpenAsync(cancellation);

        var trades = await TradesAsync(connection, cancellation);
        var answers = await StoredAnswersAsync(connection, cancellation);
        var figures = await FiguresAsync(connection, cancellation);
        var ideas = await IdeasAsync(connection, cancellation);
        var suggested = answers.FirstOrDefault(one => one.Asked == Suggest)?.ReadAt;
        var (later, held) = (new List<StudyLater>(), new List<object>());

        foreach (var trade in trades.Where(trade => answers.Any(one => one.Number == trade.Number)))
        {
            var own = answers.Where(one => one.Number == trade.Number).ToDictionary(one => one.Asked);
            var figure = figures[trade.Number];
            var suggestions = own.GetValueOrDefault(OfSuggestions) is not { } said ? null
                : said.Answer is { } read ? JsonSerializer.Deserialize<string[]>(read, Plain)!
                : StudyIdeas.Answered(ideas, figure.Facts, [.. ideas.Select(_ => StudyQuestion.NotSaid)]);

            if (suggestions is not null)
            {
                later.Add(new StudyLater(trade.Trade, figure.FundMade, suggestions));
            }

            held.Add(new
            {
                trade.Number, trade.Half, trade.First, trade.Trade.Index, trade.Trade.Family, strategy = StrategyNames.Of(trade.Trade.Family), trade.Trade.Ticker, trade.Company, trade.Trade.Industry, trade.ReadBy,
                trade.Trade.Listed, trade.Trade.Bought, trade.Open, trade.Trade.Buy, trade.Trade.Ended, trade.Trade.Sale, trade.Trade.Made, trade.Trade.Won,
                figure.Fund, figure.FundMade, ahead = trade.Trade.Made - figure.FundMade, figure.Facts.StoryDays, figure.Facts.SinceStory, stockBefore = figure.Facts.Before, figure.Facts.FundBefore,
                own[OfNews].Outcome, own[OfNews].Cause, own[OfNews].Stories, own[OfNews].Found, own[OfNews].ReadAt,
                answer = own[OfNews].Answer is { } answered ? JsonNode.Parse(answered) : null, suggestions,
                read = await TradeStoriesAsync(connection, trade.Number, cancellation),
            });
        }

        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new
        {
            drawn = trades.Count,
            read = held.Count,
            spent = await ScalarAsync(connection, Spent, cancellation),
            calls = await CallsAsync(connection, cancellation),
            tickers = await TickersLookedAsync(connection, cancellation),
            suggested,
            ideas,
            found = later.Count > 0 && later.Count == trades.Count(trade => trade.Half == Later) ? StudyCheck.Of(ideas, later) : null,
            sample = trades.Select(trade => new { trade.Number, trade.Half, trade.Trade.Index, trade.Trade.Ticker, trade.Company, trade.Trade.Bought }),
            trades = held,
        }, Spaced), new UTF8Encoding(false), cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {held.Count} of {trades.Count} trades written to {file}."));
    }

    // What each study has spent, the market's months apart from the companies' days.
    static async Task<IReadOnlyList<object>> CallsAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null,
            "SELECT study, ticker = $market, COUNT(*), SUM(calls) FROM news_study_call GROUP BY study, ticker = $market ORDER BY study, ticker = $market;", ("$market", StudyMarket.Series));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var calls = new List<object>();

        while (await reader.ReadAsync(cancellation))
        {
            calls.Add(new { study = reader.GetString(0), market = reader.GetInt64(1) == 1, requests = reader.GetInt64(2), calls = reader.GetInt64(3) });
        }

        return calls;
    }

    static async Task<IReadOnlyList<object>> TradeStoriesAsync(SqliteConnection connection, int number, CancellationToken cancellation)
    {
        await using var command = Command(connection, null,
            "SELECT place, of_whom, title, link, source, published_at, text, held FROM news_study_trade_story WHERE number = $number ORDER BY place;", ("$number", number));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var stories = new List<object>();

        while (await reader.ReadAsync(cancellation))
        {
            stories.Add(new
            {
                place = reader.GetInt64(0),
                of = reader.GetString(1),
                title = reader.GetString(2),
                link = reader.IsDBNull(3) ? null : reader.GetString(3),
                source = reader.GetString(4),
                published = reader.GetString(5),
                text = reader.GetString(6),
                held = reader.GetInt64(7) == 1,
            });
        }

        return stories;
    }

    // A trade's figures as they were stored with its reading, its fund and what that made among them.
    sealed record Figured(string Fund, double? FundMade, StudyFacts Facts);

    static async Task<IReadOnlyDictionary<int, Figured>> FiguresAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, FiguresOf);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var figures = new Dictionary<int, Figured>();

        while (await reader.ReadAsync(cancellation))
        {
            figures[reader.GetInt32(0)] = new Figured(reader.GetString(1), Number(2), new StudyFacts(reader.IsDBNull(4) ? null : reader.GetInt32(4), Number(5), Number(6), Number(7)));
        }

        return figures;

        double? Number(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);
    }

    // The closes a trade is set beside: its stock's to the day before its buy and no later, and its index's fund's, read once an index.
    sealed class Beside(LongHistoryReader history, DateOnly today)
    {
        readonly Dictionary<string, IReadOnlyList<(DateOnly, decimal)>> funds = new(StringComparer.Ordinal);

        public async Task<(StudyFacts Facts, double? FundMade)> OfAsync(StudyTrade trade, DateTimeOffset? story, CancellationToken cancellation)
        {
            var name = PaperBooks.Fund(trade.Index);

            if (!funds.TryGetValue(name, out var fund))
            {
                funds[name] = fund = [.. (await history.SeriesOfAsync([name], today, cancellation)).SelectMany(series => series.Closes).Select(one => (one.Session, Statistic.ToPrice(one.Close)))];
            }

            var (bars, _) = await history.CodeSeriesAsync(trade.Ticker, trade.Bought.AddDays(-1), cancellation);

            return (
                StudyBeside.FactsOf(story, trade.Bought, [.. bars.Select(bar => (bar.Session, bar.Close))], fund, day => PickerMorning.OpenOf(day, Zone) + OpenToClose, Zone),
                StudyBeside.FundOver(fund, trade.Bought, trade.Ended, soldAtTheOpen: HowItSells.IsBook(trade.Family) && !HowItSells.AtThatClose(trade.Family)));
        }
    }

    sealed record Stored(int? Number, string Asked, string Outcome, int Stories, int Industry, int Market, int Found, string? Answer, string? Cause, string ReadAt);

    static async Task<IReadOnlyList<Stored>> StoredAnswersAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, AnswersOf);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var answers = new List<Stored>();

        while (await reader.ReadAsync(cancellation))
        {
            answers.Add(new Stored(reader.IsDBNull(0) ? null : reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetString(9)));
        }

        return answers;
    }

    static async Task<IReadOnlyList<StudyIdea>> IdeasAsync(SqliteConnection connection, CancellationToken cancellation) =>
        (await StoredAnswersAsync(connection, cancellation)).FirstOrDefault(one => one.Asked == Suggest)?.Answer is { } said ? JsonSerializer.Deserialize<StudyIdea[]>(said, Plain)! : [];

    static async Task<IReadOnlyList<Drawn>> TradesAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, AllTrades);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var trades = new List<Drawn>();

        while (await reader.ReadAsync(cancellation))
        {
            trades.Add(new Drawn(
                reader.GetInt32(0),
                new StudyTrade(reader.GetString(1), reader.GetString(2), reader.GetString(3), Date(7), Date(8), Money.FromStorage(reader.GetString(9)), Date(10), Money.FromStorage(reader.GetString(11)), reader.IsDBNull(5) ? null : reader.GetString(5)),
                reader.GetString(4),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetString(12),
                reader.GetInt64(13) == 1));
        }

        return trades;

        DateOnly Date(int column) => DateOnly.ParseExact(reader.GetString(column), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    static async Task<IReadOnlySet<(int Number, string Asked)>> DoneAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, Done);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var done = new HashSet<(int, string)>();

        while (await reader.ReadAsync(cancellation))
        {
            done.Add((reader.GetInt32(0), reader.GetString(1)));
        }

        return done;
    }

    static async Task<string> NameAsync(SqliteConnection connection, string ticker, DateOnly day, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, NameOn, ("$ticker", ticker), ("$session", Day(day)));

        return await command.ExecuteScalarAsync(cancellation) as string ?? ticker;
    }

    // The largest other company of a stock's industry near the day it was bought, none where the store holds no industry for the stock or
    // no other company of it.
    static async Task<string?> LargestAsync(SqliteConnection connection, IReadOnlyDictionary<string, string> industries, StudyTrade trade, CancellationToken cancellation)
    {
        if (!industries.TryGetValue(trade.Ticker, out var industry))
        {
            return null;
        }

        await using var command = Command(connection, null, SizesNear, ("$day", Day(trade.Bought)));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        (string Ticker, decimal Value)? largest = null;

        while (await reader.ReadAsync(cancellation))
        {
            var (ticker, value) = (reader.GetString(0), Money.FromStorage(reader.GetString(1)));

            if (ticker != trade.Ticker && industries.GetValueOrDefault(ticker) == industry && (largest is null || value > largest.Value.Value))
            {
                largest = (ticker, value);
            }
        }

        return largest?.Ticker;
    }

    async Task RecordAsync(SqliteConnection connection, SqliteTransaction transaction, string stage, DateTimeOffset started, int written, int calls, int requests, object detail, CancellationToken cancellation) =>
        await RunAsync(connection, transaction, AppendRun, cancellation,
            ("$run_id", RunIdFor(started)), ("$stage", stage), ("$started_at", Stamp(started)), ("$ended_at", Stamp(clock.UtcNow)), ("$rows_written", written),
            ("$model_calls", calls), ("$network_requests", requests), ("$detail", JsonSerializer.Serialize(detail, Plain)));

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return connection;
    }

    static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string Name, object? Value)[] values)
    {
        var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    static async Task RunAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, CancellationToken cancellation, params (string Name, object? Value)[] values)
    {
        await using var command = Command(connection, transaction, sql, values);

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static async Task<long> ScalarAsync(SqliteConnection connection, string sql, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, sql);

        return (long)(await command.ExecuteScalarAsync(cancellation))!;
    }

    static async Task<string?> TextAsync(SqliteConnection connection, string sql, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, sql);

        return await command.ExecuteScalarAsync(cancellation) as string;
    }

    static string Hashed(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly DayOf(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateTimeOffset InstantOf(string stored) => DateTimeOffset.Parse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
