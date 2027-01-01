using System.Text.Json;
using System.Text.Json.Nodes;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// The news of a stock's industry. The market's stories since the previous morning's read are asked for once a run, a day a request
// and none by name, and those tagged with an order's stock or with one of the largest companies of its industry are kept and put to the local
// model: each story once whichever industries it reached, and each event it holds once for each company with an order. An industry
// is read once and shared between its orders. What cannot be read of it says so on the order and changes nothing its company's own
// news comes to.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
// see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
public sealed partial class OrderNewsReader
{
    // How many of the largest companies of an industry its news is read by, beside the orders' own stocks.
    public const int LargestRead = 4;

    // The part of a timed read after which no story is put to the model for an industry, so the companies' own news is read whole.
    public const double IndustryShare = 0.75;

    public const string MarketNotAnswered = "the news provider did not answer for the market's stories";
    public const string MarketNotReadable = "the market's stories could not be read";
    public const string MarketHeldNone = "the provider returned no story of the market's";
    public const string NoIndustry = "the store holds no industry for it";
    public const string IndustryLate = "the read's time was kept for the companies' own news";
    public const string IndustryBroke = "its industry's read broke: ";

    // One story of the pool: the first of its copies to come out, whose title and time it is drawn under, the one the model is
    // asked, every stock any copy of it is tagged with, and the key of each copy, by which the operator's mark of it is found.
    sealed record Shared(KeptStory First, KeptStory Asked, string? Link, string Site, IReadOnlySet<string> Tickers, IReadOnlyList<string> Keys);

    // One look at a story as it stands: its answer or why it has none, what else it said, and the sentence it rests on.
    sealed record Seen(string? Answer, string? Detail, string? Words, string? Cause);

    // The industries of a run's orders: each stock's, the stocks each is read by, what an earlier morning left of each stock's, the
    // market's stories as they come in, and every answer kept.
    sealed class Industries(DateTimeOffset since)
    {
        public DateTimeOffset Since => since;

        public required IReadOnlyDictionary<string, string> Of { get; init; }

        public required IReadOnlyDictionary<string, IReadOnlySet<string>> ReadBy { get; init; }

        public required IReadOnlyDictionary<string, (DateOnly On, IndustryNews News)> Left { get; init; }

        // The instant of the morning an answer is worked again as at, none for a read of its own time.
        public DateTimeOffset? AsOf { get; set; }

        public Task<(IReadOnlyList<NewsArticle> Articles, string? Cause)>? Market { get; set; }

        public IReadOnlyList<Shared>? Stories { get; set; }

        // Why the market's stories could not be read, and why the model can be asked no more of them.
        public string? Cause { get; set; }

        public string? Why { get; set; }

        public int TimedOut { get; set; }

        public int Asked { get; set; }

        public HashSet<string> Read { get; } = new(StringComparer.Ordinal);

        public Dictionary<(string Story, string Look, string About), Seen> Answers { get; } = [];
    }

    // The industries of some orders on a day made ready, the market's stories asked for while the first stocks are read. Where they
    // cannot be made ready every order says its industry's news could not be read, its company's is read as on any day, and what an
    // earlier morning left of its industry's stands.
    async Task<Industries?> IndustriesOrNoneAsync(IReadOnlyList<OrderToRead> orders, DateOnly day, string slot, CancellationToken cancellation)
    {
        try
        {
            return market is null ? null : await IndustriesAsync(orders, day, slot, fromTheStore: false, cancellation);
        }
        catch (Exception broke) when (broke is not OperationCanceledException)
        {
            return await LeftAloneAsync(orders, day, slot, IndustryBroke + broke.Message, cancellation);
        }
    }

    // What an earlier morning left of each order's industry news and nothing more, with why no more of it was read.
    async Task<Industries> LeftAloneAsync(IReadOnlyList<OrderToRead> orders, DateOnly day, string slot, string why, CancellationToken cancellation) => new(default)
    {
        Of = new Dictionary<string, string>(),
        ReadBy = new Dictionary<string, IReadOnlySet<string>>(),
        Left = await LeftAsync([.. orders.Select(order => order.Ticker).Distinct(StringComparer.Ordinal)], day, slot != Morning, cancellation),
        Cause = why,
    };

    async Task<Industries> IndustriesAsync(IReadOnlyList<OrderToRead> orders, DateOnly day, string slot, bool fromTheStore, CancellationToken cancellation)
    {
        string[] tickers = [.. orders.Select(order => order.Ticker).Distinct(StringComparer.Ordinal)];

        await using var connection = await OpenAsync(cancellation);

        var of = await SubIndustriesAsync(connection, cancellation);
        var sizes = await SizesAsync(connection, day, cancellation);
        var industries = new Industries(OrderNewsDays.ReadBefore(day))
        {
            Of = of,
            ReadBy = tickers.Where(of.ContainsKey).GroupBy(ticker => of[ticker], StringComparer.Ordinal).ToDictionary(
                group => group.Key,
                group => (IReadOnlySet<string>)group.Concat(sizes.Where(one => of.GetValueOrDefault(one.Ticker) == group.Key).OrderByDescending(one => one.Value).ThenBy(one => one.Ticker, StringComparer.Ordinal).Take(LargestRead).Select(one => one.Ticker))
                    .ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal),
            Left = await LeftAsync(tickers, day, slot != Morning, cancellation),
        };

        industries.Market = fromTheStore ? Task.FromResult<(IReadOnlyList<NewsArticle>, string?)>(([], null)) : MarketsStoriesAsync(industries.Since, cancellation);

        return industries;
    }

    const string PulledIndustries = "SELECT ticker, sub_industry FROM pulled_company WHERE sub_industry IS NOT NULL;";

    const string CompanyIndustries = "SELECT ticker, sub_industry FROM company WHERE sub_industry IS NOT NULL ORDER BY fetched_at;";

    internal static async Task<IReadOnlyDictionary<string, string>> SubIndustriesAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var of = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var query in new[] { PulledIndustries, CompanyIndustries })
        {
            await using var command = connection.CreateCommand();

            command.CommandText = query;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                of[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return of;
    }

    const string SizesOn = @"
        SELECT DISTINCT ticker, company_value FROM member_reading
        WHERE session_date = (SELECT MAX(session_date) FROM member_reading WHERE session_date < $day) AND company_value IS NOT NULL;";

    // What each member of the three indices was worth on the last night before a day that read them.
    static async Task<IReadOnlyList<(string Ticker, decimal Value)>> SizesAsync(SqliteConnection connection, DateOnly day, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = SizesOn;
        command.Parameters.AddWithValue("$day", Text(day));

        var sizes = new List<(string, decimal)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            sizes.Add((reader.GetString(0), Money.FromStorage(reader.GetString(1))));
        }

        return sizes;
    }

    const string LeftBefore = @"
        WITH newest AS (
            SELECT ticker, MAX(session_date) AS day FROM order_news
            WHERE slot NOT IN ('" + Trade + "', '" + Hand + @"') AND (session_date < $day OR ($today AND session_date = $day)) AND ticker IN (SELECT value FROM json_each($names))
            GROUP BY ticker)
        SELECT one.ticker, one.session_date, one.detail FROM order_news AS one
        JOIN newest ON newest.ticker = one.ticker AND newest.day = one.session_date
        WHERE one.slot NOT IN ('" + Trade + "', '" + Hand + @"')
        ORDER BY one.read_at, one.rowid;";

    // What the newest day read before a day left of each stock's industry news, by its morning's read or by a check that found it
    // later that day, and the day's own reads among them for a check of it.
    async Task<IReadOnlyDictionary<string, (DateOnly On, IndustryNews News)>> LeftAsync(IReadOnlyList<string> tickers, DateOnly day, bool today, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = LeftBefore;
        command.Parameters.AddWithValue("$day", Text(day));
        command.Parameters.AddWithValue("$today", today ? 1 : 0);
        command.Parameters.AddWithValue("$names", JsonSerializer.Serialize(tickers));

        var left = new Dictionary<string, (DateOnly, IndustryNews)>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (OrderMorning.FromJson(reader.GetString(2)).Industry is { Event: not null } news)
            {
                left[reader.GetString(0)] = (Day(reader.GetString(1)), news);
            }
        }

        return left;
    }

    // Every story of the market's from an instant's day to today, a day a request, or why they could not be read. A day that could
    // not be read leaves them all unread, since an event could stand in it.
    async Task<(IReadOnlyList<NewsArticle> Articles, string? Cause)> MarketsStoriesAsync(DateTimeOffset since, CancellationToken cancellation)
    {
        var found = new List<NewsArticle>();

        try
        {
            for (var on = DateOnly.FromDateTime(since.UtcDateTime); on <= Today(); on = on.AddDays(1))
            {
                found.AddRange(await market!.ArticlesAsync(on, on, cancellation));
            }
        }
        catch (Exception refused) when (refused is InvalidOperationException || IsARefusal(refused, cancellation))
        {
            return ([], refused is FormatException or JsonException ? MarketNotReadable : MarketNotAnswered);
        }

        return (found, found.Count == 0 ? MarketHeldNone : null);
    }

    // The market's stories as they came in, those of the orders' industries kept with every copy as one, and what the model has
    // answered of them already.
    async Task<IReadOnlyList<Shared>> StoriesOfAsync(Working working, Industries industries, CancellationToken cancellation)
    {
        if (industries.Stories is { } gathered)
        {
            return gathered;
        }

        var (articles, cause) = await industries.Market!;

        industries.Cause = cause;

        var read = industries.ReadBy.Values.SelectMany(stocks => stocks).ToHashSet(StringComparer.Ordinal);

        await using var connection = await OpenAsync(cancellation);

        if (await PinnedAsync(working, cancellation) is { } pin)
        {
            await AnswersKeptAsync(connection, industries, pin.Id, cancellation);
        }

        var kept = await IndustryStoriesAsync(connection, industries.Since, cancellation);
        var known = kept.Select(one => one.Id).ToHashSet(StringComparer.Ordinal);
        IndustryRow[] fresh =
        [
            .. articles.Where(article => article.Published >= industries.Since && (article.American ?? []).Any(read.Contains))
                .Select(article => new IndustryRow(
                    IdOf(article), article.Published, article.Title, article.Url.Length == 0 ? null : article.Url, article.Channel, [.. article.American!],
                    OrderStories.Inadmissible(article.Title, article.Text, article.Url, OrderNewsDays.DayOf(article.Published)), article.Text))
                .Where(one => !known.Contains(one.Id))
                .DistinctBy(one => one.Id),
        ];
        var byId = kept.Concat(fresh).ToDictionary(one => one.Id, StringComparer.Ordinal);
        var copies = OrderStories.Together(byId.Values.Where(one => one.Why is null).Select(one => new KeptStory(
            one.Id, one.At, one.Title, one.Text, industries.Answers.ContainsKey((one.Id, IndustryQuestion.EventLook, string.Empty)) ? 0 : known.Contains(one.Id) ? 1 : 2)));
        var asked = copies.SelectMany(one => one.All.Where(copy => copy.Id != one.Asked.Id).Select(copy => (copy.Id, Of: one.Asked.Id))).ToDictionary(pair => pair.Id, pair => pair.Of, StringComparer.Ordinal);

        await KeepIndustryStoriesAsync(connection, working, [.. fresh.Select(one => (one, asked.GetValueOrDefault(one.Id)))], clock.UtcNow, cancellation);

        return industries.Stories =
        [
            .. copies.Select(one => new Shared(
                one.First, one.Asked, byId[one.First.Id].Link, byId[one.First.Id].Site, one.All.SelectMany(copy => byId[copy.Id].Tickers).ToHashSet(StringComparer.Ordinal),
                [.. one.All.Select(copy => StoryKey.Of(byId[copy.Id].Link, copy.Title, copy.At))])),
        ];
    }

    // One story of the market's as its row holds it.
    sealed record IndustryRow(string Id, DateTimeOffset At, string Title, string? Link, string Site, IReadOnlyList<string> Tickers, string? Why, string Text);

    const string IndustryStoriesKept = @"
        SELECT story_id, published_at, title, link, site, tickers, why, text_gzip FROM industry_story
        WHERE published_at >= $since ORDER BY published_at, story_id;";

    static async Task<IReadOnlyList<IndustryRow>> IndustryStoriesAsync(SqliteConnection connection, DateTimeOffset since, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = IndustryStoriesKept;
        command.Parameters.AddWithValue("$since", Instant(since));

        var stories = new List<IndustryRow>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            stories.Add(new IndustryRow(
                reader.GetString(0), At(reader.GetString(1)), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4),
                JsonSerializer.Deserialize<string[]>(reader.GetString(5)) ?? [], reader.IsDBNull(6) ? null : reader.GetString(6), ResultsReleases.Decompressed((byte[])reader.GetValue(7))));
        }

        return stories;
    }

    async Task KeepIndustryStoriesAsync(SqliteConnection connection, Working working, IReadOnlyList<(IndustryRow Row, string? CopyOf)> rows, DateTimeOffset at, CancellationToken cancellation)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellation);

        foreach (var (row, copyOf) in rows)
        {
            var (gzip, sha256, length) = ResultsReleases.Compressed(row.Text);

            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertIndustryStory;
            insert.Parameters.AddWithValue("$story", row.Id);
            insert.Parameters.AddWithValue("$published", Instant(row.At));
            insert.Parameters.AddWithValue("$title", row.Title);
            insert.Parameters.AddWithValue("$link", (object?)row.Link ?? DBNull.Value);
            insert.Parameters.AddWithValue("$site", row.Site);
            insert.Parameters.AddWithValue("$tickers", JsonSerializer.Serialize(row.Tickers));
            insert.Parameters.AddWithValue("$state", row.Why is not null ? DroppedState : copyOf is not null ? CopyState : AskedState);
            insert.Parameters.AddWithValue("$why", (object?)row.Why ?? DBNull.Value);
            insert.Parameters.AddWithValue("$copy_of", (object?)copyOf ?? DBNull.Value);
            insert.Parameters.AddWithValue("$text", gzip);
            insert.Parameters.AddWithValue("$sha256", sha256);
            insert.Parameters.AddWithValue("$characters", length);
            insert.Parameters.AddWithValue("$at", Instant(at));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            var written = await insert.ExecuteNonQueryAsync(cancellation);

            working.Rows += written;
            working.IndustryStories += written;
        }

        await transaction.CommitAsync(cancellation);
    }

    // The industry's news of one stock on a day over what an earlier morning left of it, with how far the stock stood from its last
    // close before the open where the morning's read holds it. Whatever breaks here is this part's own.
    async Task<IndustryNews?> IndustryAsync(Working working, Known known, string ticker, DateOnly day, string slot, CancellationToken cancellation)
    {
        if (working.Industries is not { } industries)
        {
            return null;
        }

        var before = LeftOf(industries, known, ticker, day);
        IReadOnlyList<IndustryStory> found;
        string? notRead;

        try
        {
            (found, notRead) = await FoundAsync(working, industries, known, ticker, day, before, cancellation);
        }
        catch (Exception broke) when (broke is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            (found, notRead) = ([], IndustryBroke + broke.Message);
        }

        var news = IndustryRule.Of(before, found, notRead, day, before?.Event is { } held && Settled(known, ticker, held.At, day));

        return news is { Holds: true } && slot == Morning && industries.AsOf is null ? news with { BeforeOpen = await BeforeOpenAsync(known, ticker, day, cancellation) } : news;
    }

    // What an earlier morning left of a stock's industry news, none where the operator has marked the event it rests on as the wrong
    // story for that stock since.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    static IndustryNews? LeftOf(Industries industries, Known known, string ticker, DateOnly day) =>
        industries.Left.TryGetValue(ticker, out var left) && left.News.Event is { } held && !known.Wrong.Holds(ticker, held.Link, held.Title, held.At)
            ? IndustryRule.TakenUp(left.News, left.On, day, morning => Settled(known, ticker, held.At, morning))
            : null;

    static bool Settled(Known known, string ticker, DateTimeOffset eventAt, DateOnly day) => IndustryRule.Settled(
        eventAt,
        day,
        session => known.Closes.TryGetValue((ticker, session), out var close) ? Statistic.FromPrice(close) : null,
        session => known.Moves.TryGetValue((ticker, session), out var move) ? move : null);

    // What a read that never reached a stock leaves of its industry's news: a hold an earlier morning left stands.
    static IndustryNews? LeftUnread(Working working, string ticker, DateOnly day, string why) =>
        working is { Industries: { } industries, Known: { } known } && LeftOf(industries, known, ticker, day) is { } before ? IndustryRule.Of(before, [], why, day, settled: false) : null;

    // The stories of a stock's industry the model finds hurt it, up to the first that starts a hold, and why not all could be read.
    // An event the stock has settled from already starts none, and the stories after it are read beside it.
    async Task<(IReadOnlyList<IndustryStory> Found, string? NotRead)> FoundAsync(Working working, Industries industries, Known known, string ticker, DateOnly day, IndustryNews? before, CancellationToken cancellation)
    {
        var stories = industries.Cause is null ? await StoriesOfAsync(working, industries, cancellation) : [];

        if (industries.Cause is { } cause)
        {
            return ([], cause);
        }

        if (!industries.Of.TryGetValue(ticker, out var industry))
        {
            return ([], NoIndustry);
        }

        var found = new List<IndustryStory>();
        var unread = 0;
        var latest = before?.Event;

        industries.Read.Add(industry);

        bool Counts(Shared story) =>
            story.Tickers.Overlaps(industries.ReadBy[industry])
            && !(story.First.At > industries.AsOf)
            && !story.Keys.Any(key => known.Wrong.Holds(ticker, key));

        foreach (var story in stories.Where(Counts).OrderBy(story => story.First.At).ThenBy(story => story.First.Id, StringComparer.Ordinal))
        {
            if (await HurtsAsync(working, industries, known, ticker, industry, story, cancellation) is not { } hurts)
            {
                return (found, industries.Why);
            }

            unread += hurts.Cause is null ? 0 : 1;

            if (hurts.Read is not { } read)
            {
                continue;
            }

            string? told = null;

            if (latest is not null)
            {
                if (await ToldAsync(working, industries, latest, story, read, cancellation) is not { } beside)
                {
                    return (found, industries.Why);
                }

                unread += beside.Cause is null ? 0 : 1;
                told = beside.Answer ?? IndustryRule.Same;
            }

            if (!IndustryRule.IsNew(latest, told))
            {
                continue;
            }

            var settled = Settled(known, ticker, read.At, day);

            found.Add(new IndustryStory(read, told, settled));

            if (!settled)
            {
                break;
            }

            latest = read;
        }

        return (found, unread == 0 ? null : unread == 1 ? "the model gave no answer to 1 story" : FormattableString.Invariant($"the model gave no answer to {unread} stories"));
    }

    // Whether a story tells of an event that harms an industry: a yes only where the sentence it rests on states an event read by
    // itself. None where the model can be asked no more.
    async Task<Seen?> HappenedAsync(Working working, Industries industries, Shared story, CancellationToken cancellation)
    {
        var (written, text) = IndustryQuestion.EventText(story.Asked.Title, story.Asked.Text, industries.Since, story.Asked.At);

        if (await SeenAsync(working, industries, story.Asked.Id, IndustryQuestion.EventLook, string.Empty, IndustryQuestion.EventInstruction, text, IndustryQuestion.EventSchema(), EventRead, cancellation) is not { } happened)
        {
            return null;
        }

        if (happened.Answer != OrderNewsQuestion.Yes)
        {
            return happened;
        }

        if (await SeenAsync(
                working, industries, story.Asked.Id, IndustryQuestion.StatesLook, string.Empty, IndustryQuestion.StatesInstruction,
                IndustryQuestion.StatesText(story.Asked.Title, happened.Words ?? string.Empty), IndustryQuestion.StatesSchema(), StatesRead, cancellation) is not { } states)
        {
            return null;
        }

        return states.Answer == IndustryQuestion.AnEvent ? happened : states;

        (Seen? Seen, int? Sentence, string? Cause) EventRead(ReadingReply reply)
        {
            var (answer, cause) = IndustryQuestion.ReadEvent(reply.Content, reply.FinishReason, written.Count);

            return answer is null ? (null, null, cause) : (new Seen(answer.Answer, answer.Kind + "; " + answer.Reach, answer.Sentence >= 0 && answer.Sentence < written.Count ? written[answer.Sentence] : null, null), answer.Sentence, null);
        }

        static (Seen? Seen, int? Sentence, string? Cause) StatesRead(ReadingReply reply)
        {
            var (answer, cause) = IndustryQuestion.ReadStates(reply.Content, reply.FinishReason);

            return answer is null ? (null, null, cause) : (new Seen(answer, null, null, null), null, null);
        }
    }

    // Whether a story tells of an event that hurts a company: the story as it is drawn where it does, and why it could not be told
    // where it could not. None where the model can be asked no more.
    async Task<(StoryRead? Read, string? Cause)?> HurtsAsync(Working working, Industries industries, Known known, string ticker, string industry, Shared story, CancellationToken cancellation)
    {
        if (await HappenedAsync(working, industries, story, cancellation) is not { } happened)
        {
            return null;
        }

        if (happened.Answer != OrderNewsQuestion.Yes)
        {
            return (null, happened.Cause);
        }

        var sentence = happened.Words ?? string.Empty;

        if (await SeenAsync(
                working, industries, story.Asked.Id, IndustryQuestion.CompanyLook, ticker, IndustryQuestion.CompanyInstruction,
                IndustryQuestion.CompanyText(story.Asked.Title, sentence, known.CompanyOf(ticker) ?? ticker, industry), IndustryQuestion.CompanySchema(), CompanyRead, cancellation) is not { } hurts)
        {
            return null;
        }

        return hurts.Answer == OrderNewsQuestion.Yes
            ? (new StoryRead(story.Asked.Id, story.First.At, story.First.Title, story.Link, story.Site, StoryRead.Bad, happened.Detail, sentence), null)
            : (null, hurts.Cause);

        static (Seen? Seen, int? Sentence, string? Cause) CompanyRead(ReadingReply reply)
        {
            var (answer, how, cause) = IndustryQuestion.ReadCompany(reply.Content, reply.FinishReason);

            return answer is null ? (null, null, cause) : (new Seen(answer, how, null, null), null, null);
        }
    }

    // What a story tells beside the event that holds the stock already, the same story told again among them.
    async Task<Seen?> ToldAsync(Working working, Industries industries, StoryRead held, Shared story, StoryRead read, CancellationToken cancellation)
    {
        if (held.Id == read.Id)
        {
            return new Seen(IndustryRule.Same, null, null, null);
        }

        return await SeenAsync(
            working, industries, story.Asked.Id, IndustryQuestion.SinceLook, held.Id, IndustryQuestion.SinceInstruction,
            IndustryQuestion.SinceText(held.Title, held.Sentence ?? string.Empty, held.At, read.Title, read.Sentence ?? string.Empty, read.At), IndustryQuestion.SinceSchema(),
            reply => IndustryQuestion.ReadSince(reply.Content, reply.FinishReason) is ({ } answer, _) ? (new Seen(answer, null, null, null), null, null) : (null, null, OrderNewsQuestion.OutsideTheList),
            cancellation);
    }

    // One look at a story as it stands kept, or put to the model now and kept as it arrives; none where the model can be asked no
    // more for an industry, whose why is kept.
    async Task<Seen?> SeenAsync(
        Working working,
        Industries industries,
        string story,
        string look,
        string about,
        string instruction,
        string text,
        JsonObject schema,
        Func<ReadingReply, (Seen? Seen, int? Sentence, string? Cause)> read,
        CancellationToken cancellation)
    {
        if (industries.Answers.TryGetValue((story, look, about), out var stands))
        {
            return stands;
        }

        if (!await ReadyForAnIndustryAsync(working, industries, cancellation))
        {
            return null;
        }

        int? sentence = null;
        Look<Seen> seen;

        try
        {
            industries.Asked++;
            seen = await LookAsync(
                working,
                instruction,
                text,
                schema,
                (reply, _) =>
                {
                    var (answer, at, cause) = read(reply);

                    sentence = at;

                    return (answer, cause);
                },
                cancellation,
                late: () => industries.Why = ++industries.TimedOut >= TimeoutsAllowed ? TimedOut : industries.Why);
        }
        catch (Exception ended) when (ended is ReadingRuntimeUnavailable or NotThePins)
        {
            industries.Why = ended.Message;

            return null;
        }

        await KeepIndustryAnswerAsync(working, story, look, about, seen, sentence, cancellation);

        return industries.Answers[(story, look, about)] = seen.Answer ?? new Seen(null, null, null, seen.Cause);
    }

    // Whether a story can be put to the model for an industry: while the companies' own news has the time it needs, and the model is
    // ready. A model found gone here is looked for again by the next company's own news.
    async Task<bool> ReadyForAnIndustryAsync(Working working, Industries industries, CancellationToken cancellation)
    {
        if (working.Until is { } until && clock.UtcNow >= working.Started + ((until - working.Started) * IndustryShare))
        {
            industries.Why ??= IndustryLate;
        }

        if (industries.Why is not null)
        {
            return false;
        }

        await StandAsideAsync(working, cancellation);

        if (await ReadyAsync(working, cancellation))
        {
            return true;
        }

        industries.Why = working.Model.Why;

        if (working.Model is { Checked: true, Locks.Count: > 0 } held)
        {
            held.Why = null;
        }

        return false;
    }

    async Task KeepIndustryAnswerAsync(Working working, string story, string look, string about, Look<Seen> seen, int? sentence, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertIndustryAnswer;
        insert.Parameters.AddWithValue("$story", story);
        insert.Parameters.AddWithValue("$look", look);
        insert.Parameters.AddWithValue("$about", about);
        insert.Parameters.AddWithValue("$question", IndustryQuestion.HashOf(look, working.Industries!.Since));
        insert.Parameters.AddWithValue("$pin", working.Model.Pin!.Id);
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$answer", (object?)seen.Answer?.Answer ?? DBNull.Value);
        insert.Parameters.AddWithValue("$detail", (object?)seen.Answer?.Detail ?? DBNull.Value);
        insert.Parameters.AddWithValue("$sentence", seen.Answer is null ? DBNull.Value : (object?)sentence ?? DBNull.Value);
        insert.Parameters.AddWithValue("$words", (object?)seen.Answer?.Words ?? DBNull.Value);
        insert.Parameters.AddWithValue("$cause", (object?)seen.Cause ?? DBNull.Value);
        insert.Parameters.AddWithValue("$tokens", (object?)seen.Tokens ?? DBNull.Value);
        insert.Parameters.AddWithValue("$seconds", seen.Seconds);
        insert.Parameters.AddWithValue("$at", Instant(clock.UtcNow));

        working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
    }

    // An answer stands under every version of the company's own question that names the same model at the same settings, as long as
    // the look it was given to is worded the same.
    const string IndustryAnswersKept = @"
        SELECT one.story_id, one.look, one.about, one.answer, one.detail, one.words
        FROM industry_story_answer AS one
        JOIN industry_story AS story ON story.story_id = one.story_id
        JOIN order_news_pin AS given ON given.id = one.pin
        JOIN order_news_pin AS asked ON asked.id = $pin
        WHERE story.published_at >= $since AND one.answer IS NOT NULL
          AND one.question_sha256 = CASE one.look WHEN $event THEN $event_sha256 WHEN $states THEN $states_sha256 WHEN $company THEN $company_sha256 ELSE $since_sha256 END
          AND given.model = asked.model AND given.sha256 = asked.sha256 AND given.seed = asked.seed
          AND given.temperature = asked.temperature AND given.answer_tokens = asked.answer_tokens AND given.context = asked.context
        ORDER BY one.asked_at, one.rowid;";

    static async Task AnswersKeptAsync(SqliteConnection connection, Industries industries, long pin, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = IndustryAnswersKept;
        command.Parameters.AddWithValue("$pin", pin);
        command.Parameters.AddWithValue("$since", Instant(industries.Since));
        command.Parameters.AddWithValue("$event", IndustryQuestion.EventLook);
        command.Parameters.AddWithValue("$states", IndustryQuestion.StatesLook);
        command.Parameters.AddWithValue("$company", IndustryQuestion.CompanyLook);
        command.Parameters.AddWithValue("$event_sha256", IndustryQuestion.HashOf(IndustryQuestion.EventLook, industries.Since));
        command.Parameters.AddWithValue("$states_sha256", IndustryQuestion.HashOf(IndustryQuestion.StatesLook, industries.Since));
        command.Parameters.AddWithValue("$company_sha256", IndustryQuestion.HashOf(IndustryQuestion.CompanyLook, industries.Since));
        command.Parameters.AddWithValue("$since_sha256", IndustryQuestion.HashOf(IndustryQuestion.SinceLook, industries.Since));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            industries.Answers[(reader.GetString(0), reader.GetString(1), reader.GetString(2))] =
                new Seen(reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), null);
        }
    }

    // How far a stock stood from its last close before a day's open, off the provider's price outside the exchange's hours where it
    // traded since midnight in New York. A price that cannot be read says nothing, since nothing is decided by it.
    async Task<MoveBeforeOpen?> BeforeOpenAsync(Known known, string ticker, DateOnly day, CancellationToken cancellation)
    {
        if (beforeOpen is null || !known.Closes.TryGetValue((ticker, ReleaseCalendar.Exchange.SessionBefore(day)!.Value), out var close) || close <= 0)
        {
            return null;
        }

        try
        {
            return await beforeOpen.PriceAsync(ticker, cancellation) is { } price && OrderNewsDays.DayOf(price.At) == day
                ? new MoveBeforeOpen(Statistic.FromPrice(price.Price) / Statistic.FromPrice(close) - 1, price.At)
                : null;
        }
        catch (Exception refused) when (IsARefusal(refused, cancellation))
        {
            return null;
        }
    }
}
