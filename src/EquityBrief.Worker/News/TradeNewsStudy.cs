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
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.SharedAccounts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.News;

// The study of what the news before a buy said of our own finished trades. It draws the trades from the saved orders of the shared
// account test, reads the first twenty and stops for the operator, and on their word reads the rest of the earlier half, has the
// local model suggest what separates those that made money, writes that down, and only then reads a story of the later half.
//
// It adds rows to its own four tables and to the run log and changes nothing else; nothing it finds reaches a rule, an order, an
// account or the AI stock picker. Each request to the news provider is written down before it is asked, so a run that breaks can
// never have spent more than the store says, and no request is made past the number named for both studies.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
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
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: [Feed.News, Feed.LocalModel]);

    public const string Verb = "news-study";

    public const string DrawStage = "news-study-draw";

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

    const string Done = "SELECT number, asked FROM news_study_answer WHERE study = 'trades' AND number IS NOT NULL;";

    const string AnswersOf = @"
        SELECT number, asked, outcome, stories, industry, found, answer, cause, read_at, model, model_sha256, prompt_sha256
        FROM news_study_answer WHERE study = 'trades' ORDER BY id;
    ";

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

        return (true, FormattableString.Invariant($"{Verb}: {rows.Count} trades drawn of {finished.Count(trade => trade.Bought > knowledgeEnds)} finished ones bought after {Day(knowledgeEnds)}, {earlier} of them the earlier half and {first.Count} to be read first."));
    }

    // Every trade of one index that was bought and has ended. Its sale is the whole trade's as its walk stored it, with each part sold
    // on the way counted by its share and its costs off.
    static IEnumerable<StudyTrade> FinishedOf(SharedPicks picks) =>
        from strategy in picks.Strategies
        from half in strategy.Halves
        from pick in half.Picks
        where pick.Bought is not null && pick.Buy is > 0m && pick.Ended is not null && pick.Sale is not null
        select new StudyTrade(picks.Index, strategy.Family, pick.Ticker, pick.Listed, pick.Bought!.Value, pick.Buy!.Value, pick.Ended!.Value, pick.Sale!.Value, pick.Industry);

    // The trades asked for read, each with its news; and with the word, the suggestions written between the two halves. What is stored
    // already is not read again, so a run ended for a scheduled one goes on where it stopped.
    public async Task<(bool Whole, string Said)> ReadAsync(bool rest, CancellationToken cancellation = default)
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
        var first = trades.Where(trade => trade.First && !done.Contains((trade.Number, OfNews))).ToArray();

        if (rest && first.Length > 0)
        {
            return (false, FormattableString.Invariant($"{Verb}: {first.Length} of the first {trades.Count(trade => trade.First)} trades are not read yet, and they are shown before any other is read."));
        }

        await using var held = await LocalLocks.TakeAsync(dataRoot, null, clock, wait, cancellation);

        var sha = await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), relative, cancellation);
        var industries = await OrderNewsReader.SubIndustriesAsync(connection, cancellation);
        var stored = await TextAsync(connection, StoriesRead.FirstNight, cancellation) is { } day ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture) : (DateOnly?)null;
        var (read, asked, requests) = (0, 0, news.Requests);
        string? ended = null;

        try
        {
            var loaded = await feed.PrepareAsync(cancellation);

            foreach (var trade in rest ? trades.Where(trade => trade.Half == Earlier) : first)
            {
                if (ended is null && !done.Contains((trade.Number, OfNews)))
                {
                    ended = await OneAsync(trade, []);
                }
            }

            if (rest && ended is null)
            {
                var ideas = await IdeasAsync(connection, cancellation);

                if (ideas.Count == 0)
                {
                    (ideas, ended) = await SuggestedAsync();
                }

                foreach (var trade in trades.Where(trade => trade.Half == Later))
                {
                    if (ended is null && !done.Contains((trade.Number, OfSuggestions)))
                    {
                        ended = await OneAsync(trade, ideas);
                    }
                }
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

        // One trade read whole and stored, or why the run ends at it with nothing of it stored.
        async Task<string?> OneAsync(Drawn trade, IReadOnlyList<StudyIdea> ideas)
        {
            if (HandRuns.MustGiveWay(dataRoot) is { } going)
            {
                return $"{going} runs, so run it again once that has finished";
            }

            var (gathered, why) = await GatherAsync(connection, trade, industries, stored, runId, cancellation);

            if (gathered is null)
            {
                return why;
            }

            var prompt = StudyQuestion.Prompt(trade.Company, trade.Trade.Ticker, trade.Trade.Industry, trade.Trade.Bought, gathered.Stories);
            var answers = new List<(string Asked, string Outcome, JsonNode? Answer, string? Cause, string Sha, double Seconds)>();

            if (gathered.Stories.Count == 0)
            {
                answers.Add((OfNews, NoNews, null, null, Hashed(prompt), 0));
            }
            else
            {
                var (answer, cause, seconds) = await PutAsync(StudyQuestion.System, prompt, StudyQuestion.Schema(), StudyQuestion.AnswerTokens, StudyQuestion.Read);

                answers.Add((OfNews, answer is null ? Unreadable : Answered, answer is null ? null : JsonSerializer.SerializeToNode(answer, Plain), cause, Hashed(StudyQuestion.System + prompt), seconds));
            }

            if (ideas.Count > 0)
            {
                var question = StudyIdeas.AskPrompt(prompt, IdeaGrammar.IndexWords(trade.Trade.Index), StrategyNames.Of(trade.Trade.Family), ideas);
                var (answer, cause, seconds) = await PutAsync(StudyIdeas.AskSystem, question, StudyIdeas.AskSchema(ideas.Count), StudyQuestion.AnswerTokens, said => StudyIdeas.ReadAnswers(said, ideas.Count));

                answers.Add((OfSuggestions, answer is null ? Unreadable : Answered, answer is null ? null : JsonSerializer.SerializeToNode(answer, Plain), cause, Hashed(StudyIdeas.AskSystem + question), seconds));
            }

            var now = clock.UtcNow;

            await using var transaction = connection.BeginTransaction();

            for (var place = 0; place < gathered.Stories.Count; place++)
            {
                var story = gathered.Stories[place];

                await RunAsync(connection, transaction, InsertStory, cancellation,
                    ("$study", Trades), ("$number", trade.Number), ("$place", place + 1), ("$of_industry", story.OfIndustry ? 1 : 0), ("$story_key", story.Key),
                    ("$title", story.Title), ("$link", story.Link), ("$source", story.Source), ("$published_at", Stamp(story.Published)), ("$before_at", Stamp(trade.Open)),
                    ("$text", story.Text), ("$held", gathered.Held.Contains(story.Key) ? 1 : 0), ("$read_at", Stamp(now)), ("$run_id", runId));
            }

            foreach (var answer in answers)
            {
                await RunAsync(connection, transaction, InsertAnswer, cancellation,
                    ("$study", Trades), ("$asked", answer.Asked), ("$number", trade.Number), ("$outcome", answer.Outcome),
                    ("$stories", gathered.Stories.Count(story => !story.OfIndustry)), ("$industry", gathered.Stories.Count(story => story.OfIndustry)), ("$found", gathered.Found),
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
            var shown = trades.Where(trade => trade.Half == Earlier).Select(trade => answers[trade.Number] is var one
                ? new StudyShown(IdeaGrammar.IndexWords(trade.Trade.Index), StrategyNames.Of(trade.Trade.Family), trade.Trade.Industry, one.Stories, one.Answer is { } said ? JsonSerializer.Deserialize<StudyAnswer>(said, Plain) : null, trade.Trade.Made)
                : throw new InvalidOperationException("a trade of the earlier half holds no answer")).ToArray();
            var prompt = StudyIdeas.SuggestPrompt(shown);
            var (ideas, cause, seconds) = await PutAsync(StudyIdeas.SuggestSystem, prompt, StudyIdeas.SuggestSchema(), StudyIdeas.AnswerTokens, said => StudyIdeas.ReadSuggestions(said) is ({ Count: > 0 } held, _) ? (held, null) : ((IReadOnlyList<StudyIdea>?)null, StudyIdeas.ReadSuggestions(said).Cause));

            if (ideas is null)
            {
                return ([], "the model's suggestions could not be read: " + cause);
            }

            await RunAsync(connection, null, InsertAnswer, cancellation,
                ("$study", Trades), ("$asked", Suggest), ("$number", null), ("$outcome", Answered), ("$stories", 0), ("$industry", 0), ("$found", shown.Length),
                ("$answer", JsonSerializer.Serialize(ideas, Plain)), ("$cause", null), ("$prompt_sha256", Hashed(StudyIdeas.SuggestSystem + prompt)), ("$model", settings.Model), ("$model_sha256", sha),
                ("$seconds", seconds), ("$read_at", Stamp(clock.UtcNow)), ("$run_id", runId));

            return (ideas, null);
        }

        Task<(T? Read, string? Cause, double Seconds)> PutAsync<T>(string instruction, string prompt, JsonObject schema, int answerTokens, Func<string, (T?, string?)> reads)
            where T : class =>
            QuestionAsync(instruction, prompt, schema, answerTokens, reads, () => asked++, cancellation);
    }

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

    // A trade's stories: those the store holds already, and where it does not hold all thirty days those the provider returns, the
    // company's and then its industry's through the largest other company of it; or why the run ends here, where the calls are spent.
    async Task<(Gathered? Gathered, string? Why)> GatherAsync(SqliteConnection connection, Drawn trade, IReadOnlyDictionary<string, string> industries, DateOnly? stored, string runId, CancellationToken cancellation)
    {
        var members = await MemberCompanies.NamesAsync(connection, trade.Trade.Bought, cancellation);
        var (own, found, held, why) = await FoundAsync(trade.Trade.Ticker);

        if (own is null)
        {
            return (null, why);
        }

        var handed = StudyStories.Own(own, trade.Trade.Ticker, trade.Company, members, trade.Trade.Bought, trade.Open);
        IReadOnlyList<StudyStory> industry = [];

        if (trade.ReadBy is { } largest && industries.TryGetValue(largest, out var of))
        {
            var (others, more, kept, stopped) = await FoundAsync(largest);

            if (others is null)
            {
                return (null, stopped);
            }

            industry = StudyStories.Industry(others, industries.Where(one => one.Value == of).Select(one => one.Key).Append(trade.Trade.Ticker).ToHashSet(StringComparer.Ordinal), handed, trade.Trade.Bought, trade.Open);
            found += more;
            held = held.Concat(kept).ToHashSet(StringComparer.Ordinal);
        }

        return (new Gathered([.. handed, .. industry], found, held), null);

        Task<(IReadOnlyList<NewsArticle>? Articles, int Found, IReadOnlySet<string> Held, string? Why)> FoundAsync(string ticker)
        {
            var (from, to) = StudyStories.WindowOf(trade.Trade.Bought);

            return AskedAsync(connection, Trades, ticker, from, to, trade.Open, stored, runId, cancellation);
        }
    }

    // One stock's stories of some days before an instant: those the store holds where it holds every one of the days, and otherwise
    // those with what the provider returns beside them, its calls written down before it is asked; or why it is not asked, where the
    // calls are spent.
    async Task<(IReadOnlyList<NewsArticle>? Articles, int Found, IReadOnlySet<string> Held, string? Why)> AskedAsync(SqliteConnection connection, string study, string ticker, DateOnly from, DateOnly to, DateTimeOffset until, DateOnly? stored, string runId, CancellationToken cancellation)
    {
        var kept = await HeldAsync(connection, ticker, from, until, cancellation);
        var keys = kept.Select(KeyOf).ToHashSet(StringComparer.Ordinal);

        if (stored is { } begins && begins <= from)
        {
            return (kept, kept.Count, keys, null);
        }

        if (await ScalarAsync(connection, Spent, cancellation) + ProviderWeights.News > most - KeptCalls)
        {
            return (null, 0, keys, FormattableString.Invariant($"the {most:N0} news calls are spent but the {KeptCalls} kept for a request asked again"));
        }

        await CountAsync(ProviderWeights.News);

        var before = attempts();
        IReadOnlyList<NewsArticle> articles;

        try
        {
            articles = await news.ArticlesAsync(ticker, from, to, cancellation);
        }
        finally
        {
            if (attempts() - before - 1 is > 0 and var again)
            {
                await CountAsync(again * ProviderWeights.News);
            }
        }

        return ([.. kept, .. articles.Where(story => !keys.Contains(KeyOf(story)))], kept.Count + articles.Count, keys, null);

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
        var ideas = await IdeasAsync(connection, cancellation);
        var suggested = answers.FirstOrDefault(one => one.Asked == Suggest)?.ReadAt;
        var later = trades.Where(trade => trade.Half == Later)
            .Select(trade => (trade.Trade, Answer: answers.FirstOrDefault(one => one.Number == trade.Number && one.Asked == OfSuggestions)))
            .Where(one => one.Answer is not null)
            .Select(one => (one.Trade, (IReadOnlyList<string>)(one.Answer!.Answer is { } said ? JsonSerializer.Deserialize<string[]>(said, Plain)! : [.. ideas.Select(_ => StudyQuestion.NotSaid)])))
            .ToArray();
        var held = new List<object>();

        foreach (var trade in trades.Where(trade => answers.Any(one => one.Number == trade.Number)))
        {
            var own = answers.Where(one => one.Number == trade.Number).ToDictionary(one => one.Asked);

            held.Add(new
            {
                trade.Number, trade.Half, trade.First, trade.Trade.Index, trade.Trade.Family, strategy = StrategyNames.Of(trade.Trade.Family), trade.Trade.Ticker, trade.Company, trade.Trade.Industry, trade.ReadBy,
                trade.Trade.Listed, trade.Trade.Bought, trade.Open, trade.Trade.Buy, trade.Trade.Ended, trade.Trade.Sale, trade.Trade.Made, trade.Trade.Won,
                own[OfNews].Outcome, own[OfNews].Cause, own[OfNews].Found, own[OfNews].ReadAt,
                answer = Node(own[OfNews].Answer), suggestions = Node(own.GetValueOrDefault(OfSuggestions)?.Answer),
                stories = (await StoriesAsync(connection, Trades, trade.Number, cancellation)).Select(story => story.Drawn),
            });
        }

        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new
        {
            drawn = trades.Count,
            read = held.Count,
            spent = await ScalarAsync(connection, Spent, cancellation),
            suggested,
            ideas,
            found = later.Length > 0 && later.Length == trades.Count(trade => trade.Half == Later) ? StudyCheck.Of(ideas, later) : null,
            trades = held,
        }, Spaced), new UTF8Encoding(false), cancellation);

        return (true, FormattableString.Invariant($"{Verb}: {held.Count} of {trades.Count} trades written to {file}."));

        static JsonNode? Node(string? said) => said is null ? null : JsonNode.Parse(said);
    }

    static async Task<IReadOnlyList<(DateTimeOffset Published, object Drawn)>> StoriesAsync(SqliteConnection connection, string study, int number, CancellationToken cancellation)
    {
        await using var command = Command(connection, null,
            "SELECT place, of_industry, title, link, source, published_at, text, held FROM news_study_story WHERE study = $study AND number = $number ORDER BY place;", ("$study", study), ("$number", number));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var stories = new List<(DateTimeOffset, object)>();

        while (await reader.ReadAsync(cancellation))
        {
            stories.Add((DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal), new
            {
                place = reader.GetInt64(0),
                ofIndustry = reader.GetInt64(1) == 1,
                title = reader.GetString(2),
                link = reader.IsDBNull(3) ? null : reader.GetString(3),
                source = reader.GetString(4),
                published = reader.GetString(5),
                text = reader.GetString(6),
                held = reader.GetInt64(7) == 1,
            }));
        }

        return stories;
    }

    sealed record Stored(int? Number, string Asked, string Outcome, int Stories, int Industry, int Found, string? Answer, string? Cause, string ReadAt);

    static async Task<IReadOnlyList<Stored>> StoredAnswersAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, AnswersOf);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        var answers = new List<Stored>();

        while (await reader.ReadAsync(cancellation))
        {
            answers.Add(new Stored(reader.IsDBNull(0) ? null : reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.GetString(8)));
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

    static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
