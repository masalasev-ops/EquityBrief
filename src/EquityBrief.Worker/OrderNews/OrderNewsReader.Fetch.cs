using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// What a read fetches of a stock and what it knows of it before: the news of the days no earlier read covers, the filings of the
// days it needs, its company and its number at the SEC, when it last reported and when it next will, and what it and its funds
// closed at.
public sealed partial class OrderNewsReader
{
    // Why a stock's news, its filings or its results could not be read, in the words its order's record holds.
    public const string NewsNotAnswered = "the news provider did not answer for it";
    public const string NewsNotReadable = "the provider's news for it could not be read";
    public const string FilingsNotAnswered = "the SEC did not answer for its filings";
    public const string FilingsNotReadable = "the SEC's list of its filings could not be read";
    public const string NoListOfFilings = "the SEC holds no list of its filings";
    public const string ResultsNotRead = "the results calendar could not be read";

    // What code made of a story or a filing as it was fetched: put to the model, only listed, dropped, or a copy of another.
    public const string AskedState = "asked";
    public const string ListedState = "listed";
    public const string DroppedState = "dropped";
    public const string CopyState = "copy";

    // The requests a second the SEC takes from one reader.
    public const int RequestsASecond = 10;

    // How far before the first day needed a stock's stored stories are read back, so a copy of an older story is told as one.
    const int CopiesBefore = 31;

    // One fetch of a stock: the days it covered, the instant it ended, how many stories the provider returned, and why its news or
    // its filings could not be read.
    sealed record Fetched(string Ticker, DateOnly From, DateOnly Through, DateTimeOffset At, int Stories, string? NewsCause, string? FilingsCause)
    {
        // What the SEC's list says of its company for telling a deal by, none where it was not read or no deal is told.
        public DealList? Deals { get; init; }

        public IReadOnlyList<string> NotRead => [.. new[] { NewsCause, FilingsCause }.OfType<string>()];
    }

    // One story or filing as its row holds it.
    sealed record Stored(string Id, bool Filing, DateTimeOffset At, string Title, string? Link, string Site, IReadOnlyList<string> Items, string State, string? Why, string? CopyOf, string Text)
    {
        public string? Form { get; init; }

        // When a read kept it, none for one being sorted now.
        public DateTimeOffset? FetchedAt { get; init; }
    }

    // What is known of a run's stocks before their news is fetched.
    sealed class Known
    {
        public required IReadOnlyDictionary<string, PaperStockRow> Stocks { get; init; }

        public required IReadOnlyDictionary<string, string> Ciks { get; init; }

        // Every company of the three indices, for telling a name from a longer one that holds it, and each story the operator marked as
        // the wrong one for a stock.
        public required MemberNames Members { get; init; }

        public required WrongStories Wrong { get; set; }

        // Every day each stock is known to have reported on, stored quarters' and the stored calendar's, with the hour the calendar
        // states for it.
        public required ILookup<string, (DateOnly On, EventTiming Timing)> Reported { get; init; }

        // The provider's calendar as it answered now, each date with whether it states the result and the hour it states, and why it
        // could not be read.
        public required ILookup<string, (DateOnly On, bool Out, EventTiming Timing)> Events { get; init; }

        public string? EventsCause { get; init; }

        // The first day a report is read from for whether its company is being bought out, none where no deal is told: a paper trade
        // tried afterwards is read as the news question alone reads it.
        public DateOnly? DealsFrom { get; init; }

        // Each stock's sessions as the store holds them, the oldest first, from far enough before its news to say what a typical day
        // was at the results before it.
        public required IReadOnlyDictionary<string, IReadOnlyList<StoryBar>> Bars { get; init; }

        public required IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal> Closes { get; init; }

        public required IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, decimal>> Funds { get; init; }

        public required IReadOnlyDictionary<(string Ticker, DateOnly Session), double> Moves { get; init; }

        // Each dividend a stock paid that its stored closes do not carry yet.
        public required ILookup<string, (DateOnly ExDate, double Amount)> Owed { get; init; }

        public required IReadOnlyList<DateOnly> Sessions { get; init; }

        public double? Closed(string ticker, DateOnly session) => (Bars.GetValueOrDefault(ticker) ?? []).Where(bar => bar.Session == session).Select<StoryBar, double?>(bar => bar.Close).FirstOrDefault();

        public string? CompanyOf(string ticker) => Stocks.TryGetValue(ticker, out var stock) ? stock.Company : null;

        // What a story's words settle of whose news it is, a filing being its own company's, and whether its title or its opening
        // names the company at all.
        public Whose? Settled(string ticker, Stored story) => story.Filing ? new Whose(true, WhoseNews.Its) : WhoseNews.Settled(story.Title, story.Text, ticker, CompanyOf(ticker), Members);

        public bool Names(string ticker, Stored story) => story.Filing || StoryMatch.IsAbout(story.Title, story.Text, ticker, CompanyOf(ticker));

        // Which of its funds an order's stock fell with over the days its news was read, from the last close before them to the
        // last before the order's day.
        public string? FellWith(OrderToRead order)
        {
            var before = OrderNewsDays.From(order.Listed);
            var first = Sessions.Where(session => session < before).Select(session => (DateOnly?)session).LastOrDefault();
            var last = Sessions.Where(session => session < order.Day).Select(session => (DateOnly?)session).LastOrDefault();

            if (first is not { } from || last is not { } to)
            {
                return null;
            }

            (double First, double Last)? Between(Func<DateOnly, decimal?> close) =>
                close(from) is { } opened && close(to) is { } closed ? (Statistic.FromPrice(opened), Statistic.FromPrice(closed)) : null;

            (double First, double Last)? Fund(string? series) =>
                series is not null && Funds.TryGetValue(series, out var closes) ? Between(session => closes.TryGetValue(session, out var close) ? close : null) : null;

            double? move = Moves.TryGetValue((order.Ticker, to), out var typical) ? typical : null;

            return Core.OrderNews.FellWith.Of(
                Between(session => Closes.TryGetValue((order.Ticker, session), out var close) ? close : null),
                move,
                Fund(Stocks.TryGetValue(order.Ticker, out var stock) && stock.Sector is { } sector ? GicsSectors.Funds.GetValueOrDefault(sector) : null),
                Fund(PaperBooks.Fund(order.Index)));
        }
    }

    // What is known of the stocks of some orders, the results dates asked of the provider over the days given, or not asked at all
    // where none are, and then no deal told either.
    // see: Results due within 5 trading days stop a buy
    async Task<Known> KnownAsync(IReadOnlyList<OrderToRead> orders, (DateOnly From, DateOnly To)? results, DateOnly night, CancellationToken cancellation)
    {
        string[] tickers = [.. orders.Select(order => order.Ticker).Distinct(StringComparer.Ordinal)];
        var reads = new PaperReads(databaseFile);
        var stocks = await reads.PaperStocksAsync(tickers, night);
        var first = orders.Min(order => OrderNewsDays.From(order.Listed)).AddDays(-7);
        string[] series =
        [
            .. stocks.Values.Select(stock => stock.Sector is { } sector ? GicsSectors.Funds.GetValueOrDefault(sector) : null)
                .Concat(orders.Select(order => order.Index).Distinct(StringComparer.Ordinal).Select(PaperBooks.Fund))
                .OfType<string>()
                .Distinct(StringComparer.Ordinal),
        ];
        var funds = new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>(StringComparer.Ordinal);

        foreach (var fund in series)
        {
            funds[fund] = await reads.FundClosesAsync(fund, first);
        }

        IReadOnlyList<CalendarEvent> events = [];
        string? eventsCause = null;

        try
        {
            events = results is { } over ? await calendar.EventsAsync(over.From, over.To, cancellation) : [];
        }
        catch (Exception refused) when (refused is InvalidOperationException || IsARefusal(refused, cancellation))
        {
            eventsCause = ResultsNotRead;
        }

        await using var connection = await OpenAsync(cancellation);

        return new Known
        {
            Stocks = stocks,
            Ciks = await CiksAsync(connection, cancellation),
            Members = await MemberCompanies.NamesAsync(connection, night, cancellation),
            Wrong = await WrongStories.ReadAsync(connection, cancellation),
            Reported = (await ReportedAsync(connection, tickers, orders.Min(order => order.Day).AddDays(-CardLines.EstimateReach), cancellation)).ToLookup(one => one.Ticker, one => (one.On, one.Timing), StringComparer.Ordinal),
            Events = events.ToLookup(one => one.Ticker, one => (one.EventDate, !string.IsNullOrWhiteSpace(one.Actual), one.Timing), StringComparer.Ordinal),
            EventsCause = eventsCause,
            DealsFrom = results?.From.AddYears(-BuyoutRule.Years),
            Bars = await BarsAsync(connection, tickers, first.AddDays(-BarsBefore), cancellation),
            Closes = await reads.ClosesAsync(tickers, first),
            Funds = funds,
            Moves = await MovesAsync(connection, tickers, first.AddDays(-BarsBefore), cancellation),
            Owed = (await OwedAsync(connection, tickers, cancellation)).ToLookup(one => one.Ticker, one => (one.ExDate, one.Amount), StringComparer.Ordinal),
            Sessions = await reads.SessionsFromAsync(first),
        };
    }

    const string PulledCiks = "SELECT ticker, cik FROM pulled_company WHERE cik IS NOT NULL;";

    const string CompanyCiks = "SELECT ticker, cik FROM company WHERE cik IS NOT NULL ORDER BY fetched_at;";

    // Each stock's number at the SEC, a pulled company's and over it the newest the store holds.
    static async Task<IReadOnlyDictionary<string, string>> CiksAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var ciks = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var query in new[] { PulledCiks, CompanyCiks })
        {
            await using var command = connection.CreateCommand();

            command.CommandText = query;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                ciks[reader.GetString(0)] = SecEdgarArchive.Padded(reader.GetString(1));
            }
        }

        return ciks;
    }

    // Every day a stock reported on since a day, from the same two sources a card reads them from, with the hour the calendar states.
    // see: A page draws one next report date, the calendar's where it stands and otherwise one estimate stated with its source
    const string ReportedDays = @"
        SELECT ticker, day, MAX(before), MAX(after) FROM (
            SELECT ticker, report_date AS day, 0 AS before, 0 AS after FROM reported_quarter WHERE report_date >= $from AND ticker IN (SELECT value FROM json_each($names))
            UNION ALL
            SELECT ticker, event_date AS day, timing = 'before' AS before, timing = 'after' AS after FROM calendar WHERE kind = 'earnings' AND event_date >= $from AND ticker IN (SELECT value FROM json_each($names)))
        GROUP BY ticker, day ORDER BY ticker, day;";

    static async Task<IReadOnlyList<(string Ticker, DateOnly On, EventTiming Timing)>> ReportedAsync(SqliteConnection connection, IReadOnlyList<string> tickers, DateOnly from, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = ReportedDays;
        command.Parameters.AddWithValue("$from", Text(from));
        command.Parameters.AddWithValue("$names", JsonSerializer.Serialize(tickers));

        var days = new List<(string, DateOnly, EventTiming)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            days.Add((reader.GetString(0), Day(reader.GetString(1)), reader.GetBoolean(3) ? EventTiming.After : reader.GetBoolean(2) ? EventTiming.Before : EventTiming.Unstated));
        }

        return days;
    }

    // How far before the first day read of a stock's news its sessions are read from: the ten trading days a shortfall's results may
    // stand before the story that tells of it, and the fifteen sessions before those that say what a typical day was.
    const int BarsBefore = 60;

    const string BarsFrom = @"
        SELECT ticker, session_date, high, low, close FROM bar
        WHERE session_date >= $from AND ticker IN (SELECT value FROM json_each($names))
        ORDER BY ticker, session_date;";

    static async Task<IReadOnlyDictionary<string, IReadOnlyList<StoryBar>>> BarsAsync(SqliteConnection connection, IReadOnlyList<string> tickers, DateOnly from, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = BarsFrom;
        command.Parameters.AddWithValue("$from", Text(from));
        command.Parameters.AddWithValue("$names", JsonSerializer.Serialize(tickers));

        var bars = new List<(string Ticker, StoryBar Bar)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            double Price(int at) => Statistic.FromPrice(Money.FromStorage(reader.GetString(at)));

            bars.Add((reader.GetString(0), new StoryBar(Day(reader.GetString(1)), Price(2), Price(3), Price(4))));
        }

        return bars.GroupBy(one => one.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (IReadOnlyList<StoryBar>)[.. group.Select(one => one.Bar)], StringComparer.Ordinal);
    }

    static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), double>> MovesAsync(SqliteConnection connection, IReadOnlyList<string> tickers, DateOnly from, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT ticker, session_date, value FROM indicator WHERE name = $name AND session_date >= $from AND ticker IN (SELECT value FROM json_each($names));";
        command.Parameters.AddWithValue("$name", IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$from", Text(from));
        command.Parameters.AddWithValue("$names", JsonSerializer.Serialize(tickers));

        var moves = new Dictionary<(string, DateOnly), double>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            moves[(reader.GetString(0), Day(reader.GetString(1)))] = reader.GetDouble(2);
        }

        return moves;
    }

    const string DividendsOwed = "SELECT ticker, ex_date, amount FROM dividend_wait WHERE ticker IN (SELECT value FROM json_each($names));";

    // Each dividend the provider's closes of a stock do not carry yet, a share.
    static async Task<IReadOnlyList<(string Ticker, DateOnly ExDate, double Amount)>> OwedAsync(SqliteConnection connection, IReadOnlyList<string> tickers, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = DividendsOwed;
        command.Parameters.AddWithValue("$names", JsonSerializer.Serialize(tickers));

        var owed = new List<(string, DateOnly, double)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            owed.Add((reader.GetString(0), Day(reader.GetString(1)), Statistic.FromPrice(Money.FromStorage(reader.GetString(2)))));
        }

        return owed;
    }

    // A stock's news and filings fetched and kept: its news from the first day no earlier read covers, or from the first day needed
    // where no days are asked again; every filing of the days needed that is not kept already, an 8-K and a late notice with its
    // words. Each is kept with what code made of it; what could not be fetched leaves no row, so the next read asks for it again.
    // see: Every story and filing read before a buy is kept for good
    async Task<Fetched> FetchAsync(Working working, Known known, string ticker, DateOnly need, DateOnly through, int? again, CancellationToken cancellation)
    {
        HashSet<string> kept;
        IReadOnlyList<(DateOnly From, DateOnly Through)> covered;
        Reports? reports = null;

        await using (var connection = await OpenAsync(cancellation))
        {
            kept = await KeptIdsAsync(connection, ticker, cancellation);
            covered = await CoveredAsync(connection, ticker, filingsToo: false, cancellation);

            if (known.DealsFrom is { } first)
            {
                reports = new Reports(first, need, await ReportsKeptAsync(connection, ticker, cancellation));
            }
        }

        var from = again is { } days ? OrderNewsDays.AskFrom(need, covered, days) : need;
        var rows = new List<Stored>();
        IReadOnlyList<NewsArticle> articles = [];
        string? newsCause = null;

        try
        {
            articles = await news.ArticlesAsync(ticker, from, through, cancellation);
        }
        catch (Exception refused) when (IsARefusal(refused, cancellation))
        {
            newsCause = refused is FormatException or JsonException ? NewsNotReadable : NewsNotAnswered;
        }

        working.AnyStory |= articles.Count > 0;

        if (articles.Count > 0)
        {
            rows.AddRange(await SortedAsync(known, ticker, need, [.. articles.Select(article => (Id: IdOf(article), Article: article)).DistinctBy(one => one.Id).Where(one => !kept.Contains(one.Id))], cancellation));
        }

        var cik = known.Ciks.GetValueOrDefault(ticker);
        var (filingsCause, deals) = cik is null ? (null, null) : await FilingsAsync(cik, need, through, kept, rows, reports, cancellation);
        var fetched = new Fetched(ticker, from, through, clock.UtcNow, articles.Count, newsCause, filingsCause) { Deals = deals };

        await KeepAsync(working, fetched, cik, rows, reports?.Rows ?? [], cancellation);

        return fetched;
    }

    // A story's own number: the hash of its address, its instant and its title, so the same story asked for again is the same.
    static string IdOf(NewsArticle article) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(article.Url + "\n" + Instant(article.Published) + "\n" + article.Title)))[..32];

    // Each new story with what code makes of it beside the stock's stories kept already: dropped and why, a copy of one kept or of
    // another new one, or put to the model.
    async Task<IReadOnlyList<Stored>> SortedAsync(Known known, string ticker, DateOnly need, IReadOnlyList<(string Id, NewsArticle Article)> stories, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);

        var company = known.CompanyOf(ticker);
        var held = await StoriesAsync(connection, ticker, need, cancellation);
        var fresh = stories.Select(one => (one.Id, one.Article, Why: OrderStories.Dropped(one.Article.Title, one.Article.Text, one.Article.Url, OrderNewsDays.DayOf(one.Article.Published), ticker, company, known.Members, one.Article.American))).ToArray();
        var copyOf = OrderStories.Together(
            [
                .. held.Where(story => !story.Filing && WhyDropped(known, story, ticker) is null).Select(story => new KeptStory(story.Id, story.At, story.Title, story.Text, story.State == AskedState ? 1 : 2)),
                .. fresh.Where(one => one.Why is null).Select(one => new KeptStory(one.Id, one.Article.Published, one.Article.Title, one.Article.Text, 3)),
            ])
            .SelectMany(copies => copies.All.Where(story => story.Id != copies.Asked.Id).Select(story => (story.Id, Of: copies.Asked.Id)))
            .ToDictionary(pair => pair.Id, pair => pair.Of, StringComparer.Ordinal);

        return
        [
            .. fresh.Select(one => new Stored(
                one.Id,
                false,
                one.Article.Published,
                one.Article.Title,
                one.Article.Url.Length == 0 ? null : one.Article.Url,
                one.Article.Channel,
                [],
                one.Why is not null ? DroppedState : copyOf.ContainsKey(one.Id) ? CopyState : AskedState,
                one.Why,
                one.Why is null ? copyOf.GetValueOrDefault(one.Id) : null,
                one.Article.Text)),
        ];
    }

    // Why code drops a story kept already as the tests stand now, its feed's own tags read as they were when it was fetched, so a
    // test put right reads every story again and asks the provider for none.
    static string? WhyDropped(Known known, Stored story, string ticker) =>
        story.Why == OrderStories.NotListed ? OrderStories.NotListed : OrderStories.Dropped(story.Title, story.Text, story.Link, OrderNewsDays.DayOf(story.At), ticker, known.CompanyOf(ticker), known.Members);

    // The filings of a company's over the days needed that are not kept yet, or why they could not be read, with each prospectus of
    // the days before them that a sale told of on the first of them could rest on. Each report a deal could be told from is taken
    // with them where asked for, its words fetched the once for both, and one whose words cannot be fetched leaves the filings not
    // read only while what it reports could still be a deal. A stock whose news is not read has those reports alone taken.
    async Task<(string? Cause, DealList? Deals)> FilingsAsync(string cik, DateOnly? need, DateOnly through, IReadOnlySet<string> kept, List<Stored> rows, Reports? reports, CancellationToken cancellation)
    {
        var missing = 0;
        var sales = need is { } first ? OrderStoryRule.SaleDays(first).From : (DateOnly?)null;
        DealList? deals = null;

        bool Wanted(ListedFiling filing) =>
            !kept.Contains(filing.Accession)
            && OrderNewsDays.DayOf(filing.Accepted) is var day
            && day <= through
            && (day >= need || (day >= sales && OrderFilings.IsProspectus(filing.Form)));

        try
        {
            if (await PacedAsync(token => archive.SubmissionsAsync(cik, token), cancellation) is not { } submissions)
            {
                return (NoListOfFilings, null);
            }

            var (_, filings, names) = OrderFilings.Listed(submissions);
            var papers = reports is null ? [] : filings.Where(filing => BuyoutRule.IsAPaper(filing.Form)).Select(filing => OrderNewsDays.DayOf(filing.Accepted)).ToArray();

            deals = reports is null ? null : new DealList(names, papers);

            foreach (var filing in filings.Where(filing => Wanted(filing) || reports?.Wants(filing) == true).DistinctBy(filing => filing.Accession))
            {
                var words = OrderFilings.IsRead(filing.Form) ? await WordsAsync(filing, cancellation) : null;

                if (words is null && OrderFilings.IsRead(filing.Form))
                {
                    missing += Wanted(filing) || BuyoutRule.CouldStand(OrderNewsDays.DayOf(filing.Accepted), papers, through) ? 1 : 0;

                    continue;
                }

                var row = new Stored(filing.Accession, true, filing.Accepted, OrderFilings.TitleOf(filing), OrderFilings.LinkOf(filing), OrderFilings.Source, filing.Items, words is null ? ListedState : AskedState, null, null, words ?? string.Empty) { Form = filing.Form };

                if (Wanted(filing))
                {
                    rows.Add(row);
                }

                if (reports?.Wants(filing) == true)
                {
                    reports.Rows.Add(row);
                }
            }
        }
        catch (Exception refused) when (IsARefusal(refused, cancellation))
        {
            return (refused is FormatException or JsonException ? FilingsNotReadable : FilingsNotAnswered, null);
        }

        return (missing == 0 ? null : missing == 1 ? "the words of 1 of its filings could not be fetched" : FormattableString.Invariant($"the words of {missing} of its filings could not be fetched"), deals);
    }

    // The words of a filing that is read, its own body and the press release beside it, or none where either could not be fetched.
    async Task<string?> WordsAsync(ListedFiling filing, CancellationToken cancellation)
    {
        try
        {
            if (await PacedAsync(token => archive.FilingPageAsync(filing.Cik, filing.Accession, token), cancellation) is not { } page)
            {
                return null;
            }

            var words = new List<string>();

            foreach (var document in OrderFilings.Read(filing, SecEdgarArchive.Documents(page)))
            {
                if (await PacedAsync(token => archive.ExhibitAsync(filing.Cik, filing.Accession, document.FileName, token), cancellation) is not { } body)
                {
                    return null;
                }

                words.Add(OrderFilings.TextOf(body));
            }

            return words.Count == 0 ? null : string.Join('\n', words);
        }
        catch (Exception refused) when (IsARefusal(refused, cancellation))
        {
            return null;
        }
    }

    async Task<string?> PacedAsync(Func<CancellationToken, Task<string?>> ask, CancellationToken cancellation)
    {
        await wait(TimeSpan.FromSeconds(1.0 / RequestsASecond), cancellation);

        return await ask(cancellation);
    }

    // What a read takes for a source failing it: a refusal, an answer that cannot be read, or a connection cut or timed out that
    // is not the run's own end.
    static bool IsARefusal(Exception refused, CancellationToken cancellation) =>
        refused is ProviderRefusal or FormatException or JsonException
        || (refused is HttpRequestException or TaskCanceledException or IOException && !cancellation.IsCancellationRequested);

    async Task KeepAsync(Working working, Fetched fetched, string? cik, IReadOnlyList<Stored> rows, IReadOnlyList<Stored> reports, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);

        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = InsertFetch;
            insert.Parameters.AddWithValue("$run_id", working.RunId);
            insert.Parameters.AddWithValue("$ticker", fetched.Ticker);
            insert.Parameters.AddWithValue("$from", Text(fetched.From));
            insert.Parameters.AddWithValue("$through", Text(fetched.Through));
            insert.Parameters.AddWithValue("$stories", fetched.Stories);
            insert.Parameters.AddWithValue("$news_cause", (object?)fetched.NewsCause ?? DBNull.Value);
            insert.Parameters.AddWithValue("$cik", (object?)cik ?? DBNull.Value);
            insert.Parameters.AddWithValue("$filings", rows.Count(row => row.Filing));
            insert.Parameters.AddWithValue("$filings_cause", (object?)fetched.FilingsCause ?? DBNull.Value);
            insert.Parameters.AddWithValue("$at", Instant(fetched.At));

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
        }

        foreach (var row in rows)
        {
            var text = row.State == ListedState ? null : ResultsReleases.Compressed(row.Text);

            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertStory;
            insert.Parameters.AddWithValue("$ticker", fetched.Ticker);
            insert.Parameters.AddWithValue("$story", row.Id);
            insert.Parameters.AddWithValue("$source", row.Filing ? "filing" : "news");
            insert.Parameters.AddWithValue("$published", Instant(row.At));
            insert.Parameters.AddWithValue("$title", row.Title);
            insert.Parameters.AddWithValue("$link", (object?)row.Link ?? DBNull.Value);
            insert.Parameters.AddWithValue("$site", row.Site);
            insert.Parameters.AddWithValue("$form", (object?)row.Form ?? DBNull.Value);
            insert.Parameters.AddWithValue("$items", row.Items.Count == 0 ? DBNull.Value : string.Join(',', row.Items));
            insert.Parameters.AddWithValue("$state", row.State);
            insert.Parameters.AddWithValue("$why", (object?)row.Why ?? DBNull.Value);
            insert.Parameters.AddWithValue("$copy_of", (object?)row.CopyOf ?? DBNull.Value);
            insert.Parameters.AddWithValue("$text", (object?)text?.Gzip ?? DBNull.Value);
            insert.Parameters.AddWithValue("$sha256", (object?)text?.Sha256 ?? DBNull.Value);
            insert.Parameters.AddWithValue("$characters", (object?)text?.Length ?? DBNull.Value);
            insert.Parameters.AddWithValue("$at", Instant(fetched.At));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
            working.Stories++;
        }

        await KeepReportsAsync(connection, working, fetched.Ticker, fetched.At, reports, cancellation);
        await transaction.CommitAsync(cancellation);
    }

    static async Task<HashSet<string>> KeptIdsAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT story_id FROM order_story WHERE ticker = $ticker;";
        command.Parameters.AddWithValue("$ticker", ticker);

        var ids = new HashSet<string>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    const string Covered = @"
        SELECT DISTINCT from_day, through FROM order_news_read AS one
        WHERE ticker = $ticker AND news_cause IS NULL AND (filings_cause IS NULL OR $filings = 0)
          AND EXISTS (SELECT 1 FROM order_news_read AS any WHERE any.run_id = one.run_id AND any.stories > 0)
        ORDER BY from_day, through;";

    // The days of a stock's news earlier reads covered, each answered whole, and where asked for its filings answered too. A run
    // the provider returned no story for any stock in covered nothing, since its answers are a feed that failed.
    static async Task<IReadOnlyList<(DateOnly From, DateOnly Through)>> CoveredAsync(SqliteConnection connection, string ticker, bool filingsToo, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = Covered;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$filings", filingsToo ? 1 : 0);

        var days = new List<(DateOnly, DateOnly)>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            days.Add((Day(reader.GetString(0)), Day(reader.GetString(1))));
        }

        return days;
    }

    const string StoriesKept = @"
        SELECT story_id, source, published_at, title, link, site, form, items, state, why, copy_of, text_gzip, fetched_at
        FROM order_story WHERE ticker = $ticker AND published_at >= $from
        ORDER BY published_at, story_id;";

    // A stock's stories and filings kept from a month before the first day needed.
    static async Task<IReadOnlyList<Stored>> StoriesAsync(SqliteConnection connection, string ticker, DateOnly need, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = StoriesKept;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", Text(need.AddDays(-CopiesBefore)));

        var stories = new List<Stored>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            string? Column(int at) => reader.IsDBNull(at) ? null : reader.GetString(at);

            stories.Add(new Stored(
                reader.GetString(0),
                reader.GetString(1) == "filing",
                At(reader.GetString(2)),
                reader.GetString(3),
                Column(4),
                reader.GetString(5),
                (Column(7) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries),
                reader.GetString(8),
                Column(9),
                Column(10),
                reader.IsDBNull(11) ? string.Empty : ResultsReleases.Decompressed((byte[])reader.GetValue(11))) { Form = Column(6), FetchedAt = At(reader.GetString(12)) });
        }

        return stories;
    }
}
