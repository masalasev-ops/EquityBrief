using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// One order with what a read found of its stock's news, its filings and its next results.
public sealed record OrderRead(OrderToRead Order, OrderMorning Morning);

// What one read came to: its run, the day it was for, the slot its answers stand under, the night that placed the orders, each
// order with its answer, and what stopped it short or none.
public sealed record OrderNewsRun(string RunId, DateOnly Day, string Slot, DateOnly Night, IReadOnlyList<OrderRead> Orders, string? Stop)
{
    public int Stories { get; init; }

    public int Asked { get; init; }

    public int SecondLooks { get; init; }

    public int ThirdLooks { get; init; }

    // Its stocks' industries read, the market's stories kept for them and the looks the model took at those, none where no
    // industry's news is read, and why not all of it was.
    public (int Read, int Stories, int Asked)? Industries { get; init; }

    public string? IndustriesCause { get; init; }

    // The accounts its orders were listed from, as the night left them.
    public IReadOnlyList<IndexOrders> Accounts { get; init; } = [];

    // The stocks it told whether their companies are being bought out, which the read of every member after it leaves alone.
    public IReadOnlySet<string> DealsTold { get; init; } = new HashSet<string>();
}

// The read before a buy. For every order that could buy on a day, off the orders' own states, it fetches its stock's news from the
// tenth trading day before its pick and its company's SEC filings over the same days, asks the provider again when its results are
// due, keeps every story and filing for good with what code made of it, puts each that is the stock's own to the local model one
// at a time with the company's name out, asks it whose news a story is where that decides what it comes to, leaves out each the
// operator marked as the wrong story, tells by code from its filings whether its company is being bought out, and has code answer
// for the order: whether it could buy that day and every reason it could not. One stock is finished before the next is begun, the
// orders that buy soonest first, so a read cut short has answered the most urgent. What cannot be read leaves its orders not read,
// whatever else is known of them, and a stock whose read breaks leaves its own orders so and no other's.
// It writes its own tables alone. From the first morning it is run at its own hour each morning's answer stops the buys it holds,
// the picker's only where its company is being bought out, and the accounts and the pages read that answer and nothing else of it.
// From which day each company was being bought out, and from which no longer, it keeps in a table of its own, which every account of
// the picker's and every one it is compared with is worked from. At each check of the day it reads
// the stocks that reached their buy price again, which stops nothing more. A day's read run a second time adds to what the first
// found and takes none of it back: an order the first read whole keeps its answer where the second could not read it.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
// see: Every story and filing read before a buy is kept for good
// see: Every news line is about the right company and says what its story says, whether or not it stops a buy
// see: A company that has agreed to be bought out is bought by no order while the deal stands
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
public sealed partial class OrderNewsReader(
    INameNewsFeed news,
    IReleaseArchiveFeed archive,
    IEarningsCalendarFeed calendar,
    IReadingModelFeed model,
    LocalModelSettings settings,
    IClock clock,
    string databaseFile,
    string dataRoot,
    Func<TimeSpan, CancellationToken, Task>? wait = null,
    IPhoneMessageFeed? phone = null,
    INewsFeed? market = null,
    IBeforeOpenFeed? beforeOpen = null) : IComponent
{
    public const string Stage = "order-news";

    // The slots an answer stands under: the morning's own, which alone stops a buy, a check's of the day, a read by hand at any hour,
    // and a paper trade's buy tried afterwards.
    public const string Morning = OrderNewsDays.MorningSlot;
    public const string Hand = "hand";
    public const string Trade = "trade";

    public const string TooLate = "not reached by 9:25 am";
    public const string LateAtACheck = "not reached in the time the check gives it";
    public const string NoStoryAtAll = "the provider returned no story for any stock";
    public const string ReadBroke = "its read broke: ";

    // How far ahead the results dates are asked for: past a quarter, so a company's next report is always within it.
    public const int ResultsAhead = 120;

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.DividendWait, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.SecTicker, Touch.Read),
            new StoreTouch(Store.ReleaseFiler, Touch.Read),
            new StoreTouch(Store.InsiderTrade, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.OrderNewsPin, Touch.Read | Touch.Insert),
            new StoreTouch(Store.OrderNewsRead, Touch.Read | Touch.Insert),
            new StoreTouch(Store.OrderStory, Touch.Read | Touch.Insert),
            new StoreTouch(Store.OrderStoryAnswer, Touch.Read | Touch.Insert),
            new StoreTouch(Store.OrderStoryWhose, Touch.Read | Touch.Insert),
            new StoreTouch(Store.NewsPress, Touch.Read),
            new StoreTouch(Store.NewsTestRun, Touch.Read),
            new StoreTouch(Store.OrderAgreement, Touch.Read | Touch.Insert),
            new StoreTouch(Store.StockDeal, Touch.Read | Touch.Insert),
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.IndustryStory, Touch.Read | Touch.Insert),
            new StoreTouch(Store.IndustryStoryAnswer, Touch.Read | Touch.Insert),
            new StoreTouch(Store.OrderNews, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.News, Feed.FilingsArchive, Feed.EarningsCalendar, Feed.LocalModel, Feed.LiveQuotes, Feed.PhoneMessages]);

    readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

    public static string RunIdFor(DateTimeOffset at, string stage = Stage) => stage + "-" + at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    // What one run keeps as it goes: when it has to end, where it says what it does, whether the provider has returned a story for
    // any stock, what it wrote and asked, and the model as it was made ready.
    sealed class Working(string runId, DateTimeOffset started, DateTimeOffset? until, TextWriter output)
    {
        public string RunId => runId;

        public DateTimeOffset Started => started;

        public DateTimeOffset? Until => until;

        public TextWriter Output => output;

        public bool AnyStory { get; set; }

        public int Rows { get; set; }

        public int Stories { get; set; }

        // The reports kept for telling whether a company is being bought out.
        public int Reports { get; set; }

        // The stocks this run told whether their companies are being bought out, and how many of them no longer stood as kept.
        public HashSet<string> DealsTold { get; } = new(StringComparer.Ordinal);

        public int DealsKept { get; set; }

        // The market's stories kept for the stocks' industries, and those industries, none where no industry's news is read.
        public int IndustryStories { get; set; }

        public Industries? Industries { get; set; }

        public Known? Known { get; set; }

        public int Asked { get; set; }

        public int SecondLooks { get; set; }

        public int ThirdLooks { get; set; }

        // How many times whose news a story is, or what an analyst changed by it, was put to the model.
        public int WhoseAsked { get; set; }

        public string? Stop { get; set; }

        public IReadOnlyList<IndexOrders> Accounts { get; set; } = [];

        // What an earlier read of the same day and slot made of each order it read whole.
        public IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), OrderMorning> Standing { get; set; } =
            new Dictionary<(string, string, string, DateOnly), OrderMorning>();

        // The orders the operator held for the day by their word before this read, each with their reason, which it keeps.
        public Dictionary<(string Index, string Who, string Ticker, DateOnly Listed), string> OnYourWord { get; } = [];

        // How each order's index's fund moved before the day, none for a read of no day's orders.
        public IReadOnlyDictionary<string, MarketMove> Markets { get; set; } = new Dictionary<string, MarketMove>();

        public ModelHeld Model { get; } = new();
    }

    // Every order that could buy on a day, as the night before it left them, with that night.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public async Task<(IReadOnlyList<OrderToRead> Orders, DateOnly Night)> OrdersAsync(DateOnly day, CancellationToken cancellation = default)
    {
        var (orders, night, _) = await WorkedAsync(day, cancellation);

        return (orders, night);
    }

    async Task<(IReadOnlyList<OrderToRead> Orders, DateOnly Night, IReadOnlyList<IndexOrders> Accounts)> WorkedAsync(DateOnly day, CancellationToken cancellation)
    {
        var night = await NightBeforeAsync(day, cancellation);
        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(databaseFile), night, PaperFiguresRun.SettingsOf(dataRoot));

        return (OrdersToRead.Of(indices, night, day), night, indices);
    }

    // The read of a day's orders, or of some stocks' alone, each answer written and printed. Past its end every order not yet
    // answered reads not read, and a run that begins past it answers for all of them so; at a check of the day an order not reached
    // is left as its morning's read stands. What the run came to is told before its own row is written, which holds what was said.
    public async Task<OrderNewsRun> ReadAsync(
        DateOnly day,
        string slot,
        DateTimeOffset? until,
        TextWriter output,
        CancellationToken cancellation = default,
        IReadOnlySet<string>? only = null,
        Func<OrderNewsRun, CancellationToken, Task<string?>>? told = null)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, until, output);
        var (every, night, accounts) = await WorkedAsync(day, cancellation);
        OrderToRead[] orders = [.. every.Where(order => only?.Contains(order.Ticker) != false)];
        var atACheck = ReachChecks.Slots.Any(time => ReachChecks.Key(time) == slot);
        var late = atACheck ? LateAtACheck : TooLate;
        var answered = new List<OrderRead>();

        working.Accounts = accounts;
        working.Standing = await StandingAsync(working, day, slot, cancellation);
        working.Markets = await MarketsAsync([.. orders.Select(order => order.Index).Distinct(StringComparer.Ordinal)], day, output);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);

        if (until is { } end && end > clock.UtcNow)
        {
            limit.CancelAfter(end - clock.UtcNow);
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: {orders.Length} order(s) of {orders.Select(order => order.Ticker).Distinct(StringComparer.Ordinal).Count()} stock(s) could buy on {day:yyyy-MM-dd}, as the night of {night:yyyy-MM-dd} left them"));

        if (ReleaseCalendar.Exchange.SessionBefore(day) is { } expected && night < expected)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: the night of {expected:yyyy-MM-dd} is not stored, so an order it placed is not among them"));
        }

        try
        {
            if (orders.Length > 0 && !Over(working))
            {
                await ReadOrdersAsync(working, orders, day, night, slot, answered, limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            working.Stop = late;
        }
        finally
        {
            await ReleaseModelAsync(working, CancellationToken.None);
        }

        var left = orders.Except(answered.Select(read => read.Order)).ToArray();

        if (left.Length > 0)
        {
            working.Stop ??= late;

            if (atACheck)
            {
                await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: {left.Length} order(s) {late}, each left as its morning's read stands"));
            }
            else
            {
                var at = clock.UtcNow;

                // A read that reached no order still carries what an earlier morning left of its industry's news, asking no one anything.
                if (market is not null && working.Industries is null)
                {
                    working.Known ??= await KnownAsync(orders, null, night, cancellation);
                    working.Industries = await LeftAloneAsync(orders, day, slot, late, cancellation);
                }

                await AnswerAsync(working, slot, [.. left.Select(order => new OrderRead(order, OrderMorning.Unreached(order, at, late, LeftUnread(working, order.Ticker, day, late))))], answered, cancellation);
            }
        }

        var run = RunOf(working, day, slot, night, answered);

        await output.WriteLineAsync($"{Stage}: {Said(run)}");
        await RecordAsync(working, run, await ToldAsync(run, told, output, cancellation), cancellation);

        return run;
    }

    // What the read's own row says of it: what was told where it was, and its counts where nothing was or the telling broke.
    static async Task<string> ToldAsync(OrderNewsRun run, Func<OrderNewsRun, CancellationToken, Task<string?>>? told, TextWriter output, CancellationToken cancellation)
    {
        try
        {
            return (told is null ? null : await told(run, cancellation)) ?? Said(run);
        }
        catch (Exception broke) when (broke is not OperationCanceledException)
        {
            await output.WriteLineAsync($"{Stage}: what it came to could not be told: {broke.Message}");

            return Said(run) + "; what it came to could not be told";
        }
    }

    static OrderNewsRun RunOf(Working working, DateOnly day, string slot, DateOnly night, IReadOnlyList<OrderRead> answered) =>
        new(working.RunId, day, slot, night, answered, working.Stop)
        {
            Stories = working.Stories,
            Asked = working.Asked,
            SecondLooks = working.SecondLooks,
            ThirdLooks = working.ThirdLooks,
            Industries = working.Industries is { } industries ? (industries.Read.Count, working.IndustryStories, industries.Asked) : null,
            IndustriesCause = working.Industries?.Cause ?? working.Industries?.Why,
            Accounts = working.Accounts,
            DealsTold = working.DealsTold,
        };

    bool Over(Working working) => working.Until is { } end && clock.UtcNow >= end;

    // Each stock of the list in turn. A stock the provider returned no story for is answered once it has returned one for any, since
    // an answer holding none for every stock is a feed that failed and not a morning without news; where none came for any, each is
    // asked again over all its days, and where none comes then either not one of them was read.
    async Task ReadOrdersAsync(Working working, IReadOnlyList<OrderToRead> orders, DateOnly day, DateOnly night, string slot, List<OrderRead> answered, CancellationToken cancellation)
    {
        var known = await KnownAsync(orders, (day, day.AddDays(ResultsAhead)), night, cancellation);
        var pending = new List<(OrderToRead[] Orders, Fetched Fetched)>();

        working.Known = known;
        working.Industries = await IndustriesOrNoneAsync(orders, day, slot, cancellation);

        foreach (var stock in orders.GroupBy(order => order.Ticker, StringComparer.Ordinal).Select(group => group.ToArray()))
        {
            await StandAsideAsync(working, cancellation);

            if (Over(working))
            {
                return;
            }

            if (await OfOneAsync(stock, () => FetchAsync(working, known, stock[0].Ticker, NeededFrom(stock), Today(), OrderNewsDays.AskedAgain, cancellation)) is not { } fetched)
            {
                continue;
            }

            if (!working.AnyStory && fetched.NewsCause is null)
            {
                pending.Add((stock, fetched));

                continue;
            }

            if (working.AnyStory)
            {
                await SettleAsync(pending);
                pending.Clear();
            }

            await SettleAsync([(stock, fetched)]);
        }

        if (pending.Count == 0)
        {
            return;
        }

        var whole = new List<(OrderToRead[] Orders, Fetched Fetched)>();

        foreach (var (stock, fetched) in pending)
        {
            if (fetched.From == NeededFrom(stock))
            {
                whole.Add((stock, fetched));
            }
            else if (await OfOneAsync(stock, () => FetchAsync(working, known, stock[0].Ticker, NeededFrom(stock), Today(), again: null, cancellation)) is { } again)
            {
                whole.Add((stock, again));
            }
        }

        await SettleAsync([.. whole.Select(one => working.AnyStory ? one : (one.Orders, one.Fetched with { NewsCause = one.Fetched.NewsCause ?? NoStoryAtAll }))]);

        async Task SettleAsync(IReadOnlyList<(OrderToRead[] Orders, Fetched Fetched)> stocks)
        {
            foreach (var (stock, fetched) in stocks)
            {
                if (await OfOneAsync(stock, () => StockAsync(working, known, stock[0].Ticker, day, slot, NeededFrom(stock), fetched, cancellation)) is { } read)
                {
                    await AnswerAsync(working, slot, [.. stock.Select(order => new OrderRead(order, OrderMorning.Of(order, read with { FellWith = known.FellWith(order) })))], answered, cancellation);
                }
            }
        }

        // One stock's step, none where it broke in a way no step of its own reads as a refusal, its orders then not read with why.
        async Task<T?> OfOneAsync<T>(OrderToRead[] stock, Func<Task<T>> step) where T : class
        {
            try
            {
                return await step();
            }
            catch (Exception broke) when (broke is not OperationCanceledException || !cancellation.IsCancellationRequested)
            {
                var at = clock.UtcNow;

                await AnswerAsync(working, slot, [.. stock.Select(order => new OrderRead(order, OrderMorning.Unreached(order, at, ReadBroke + broke.Message, LeftUnread(working, order.Ticker, day, broke.Message))))], answered, cancellation);

                return null;
            }
        }
    }

    // The first day any of a stock's orders needs its news from.
    static DateOnly NeededFrom(IEnumerable<OrderToRead> orders) => orders.Min(order => OrderNewsDays.From(order.Listed));

    // The day the provider files a story of this instant under, which is UTC's.
    DateOnly Today() => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    // Every write of the reader's stands in this file, the one the check of who writes a table reads as this component's own.
    const string InsertPin = @"
        INSERT INTO order_news_pin (model, model_file, sha256, size, modified, runtime_name, runtime_version, question_version, question_sha256, base_sha256,
                                    temperature, seed, answer_tokens, context, written_at, run_id)
        VALUES ($model, $model_file, $sha256, $size, $modified, $runtime_name, $runtime_version, $question_version, $question_sha256, $base_sha256,
                $temperature, $seed, $answer_tokens, $context, $written_at, $run_id);";

    const string InsertFetch = @"
        INSERT INTO order_news_read (run_id, ticker, from_day, through, stories, news_cause, cik, filings, filings_cause, read_at)
        VALUES ($run_id, $ticker, $from, $through, $stories, $news_cause, $cik, $filings, $filings_cause, $at);";

    const string InsertStory = @"
        INSERT INTO order_story (ticker, story_id, source, published_at, title, link, site, form, items, state, why, copy_of, text_gzip, text_sha256, characters, fetched_at, run_id)
        VALUES ($ticker, $story, $source, $published, $title, $link, $site, $form, $items, $state, $why, $copy_of, $text, $sha256, $characters, $at, $run_id);";

    const string InsertAgreement = @"
        INSERT INTO order_agreement (ticker, accession, form, items, published_at, title, link, text_gzip, text_sha256, characters, fetched_at, run_id)
        VALUES ($ticker, $accession, $form, $items, $published, $title, $link, $text, $sha256, $characters, $at, $run_id);";

    const string InsertDeal = @"
        INSERT INTO stock_deal (ticker, from_day, stands, accession, published_at, title, link, sentence, read_at, run_id)
        VALUES ($ticker, $from, $stands, $accession, $published, $title, $link, $sentence, $at, $run_id);";

    const string InsertAnswer = @"
        INSERT INTO order_story_answer (ticker, story_id, pin, run_id, answer, kind, sentence, words, cause, second, second_cause, third, third_cause, sentences, whole, prompt_tokens, seconds, asked_at)
        VALUES ($ticker, $story, $pin, $run_id, $answer, $kind, $sentence, $words, $cause, $second, $second_cause, $third, $third_cause, $sentences, $whole, $tokens, $seconds, $at);";

    // A third look at a story whose first two answers are kept already: a row of its own that carries those two as they stand, with
    // the version they were given under.
    const string InsertThird = @"
        INSERT INTO order_story_answer (ticker, story_id, pin, run_id, answer, kind, sentence, words, cause, second, second_cause, third, third_cause, sentences, whole, prompt_tokens, seconds, asked_at, carried_from)
        SELECT ticker, story_id, $pin, $run_id, answer, kind, sentence, words, cause, second, second_cause, $third, $third_cause, sentences, whole, prompt_tokens, $seconds, $at, COALESCE(carried_from, pin)
        FROM order_story_answer WHERE ticker = $ticker AND story_id = $story AND pin = $from_pin AND run_id = $from_run;";

    const string InsertWhose = @"
        INSERT INTO order_story_whose (ticker, story_id, question_sha256, pin, run_id, about, says, kind, direction, change, cause, seconds, asked_at)
        VALUES ($ticker, $story, $question, $pin, $run_id, $about, $says, $kind, $direction, $change, $cause, $seconds, $at);";

    // A story two reads bring in at once is kept once.
    const string InsertIndustryStory = @"
        INSERT INTO industry_story (story_id, published_at, title, link, site, tickers, state, why, copy_of, text_gzip, text_sha256, characters, fetched_at, run_id)
        VALUES ($story, $published, $title, $link, $site, $tickers, $state, $why, $copy_of, $text, $sha256, $characters, $at, $run_id)
        ON CONFLICT (story_id) DO NOTHING;";

    const string InsertIndustryAnswer = @"
        INSERT INTO industry_story_answer (story_id, look, about, question_sha256, pin, run_id, answer, detail, sentence, words, cause, prompt_tokens, seconds, asked_at)
        VALUES ($story, $look, $about, $question, $pin, $run_id, $answer, $detail, $sentence, $words, $cause, $tokens, $seconds, $at);";

    const string InsertOrder = @"
        INSERT INTO order_news (session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, price, stops, binds, state, reasons, detail, pin, read_at)
        VALUES ($session_date, $slot, $index_code, $who, $ticker, $listed, $run_id, $family, $last_day, $price, $stops, $binds, $state, $reasons, $detail, $pin, $read_at);";

    // An order's answer that stands written once more with the operator's word added, or without a story they marked as the wrong one,
    // every other column of it as it is.
    const string InsertAnsweredAgain = @"
        INSERT INTO order_news (session_date, slot, index_code, who, ticker, listed, run_id, family, last_day, price, stops, binds, state, reasons, detail, pin, read_at)
        SELECT session_date, slot, index_code, who, ticker, listed, $run_id, family, last_day, price, stops, binds, $state, $reasons, $detail, pin, $read_at
        FROM order_news WHERE rowid = $row;";

    // Each answer written, all in one step, and said, with how its index's fund moved before the day and the operator's word where one
    // holds it that day. An order an earlier read of the slot read whole keeps that answer where this one could not read it whole and
    // found nothing more against it, and no row of this read's stands over it.
    async Task AnswerAsync(Working working, string slot, IReadOnlyList<OrderRead> reads, List<OrderRead> answered, CancellationToken cancellation)
    {
        (OrderRead Read, bool Kept)[] stand =
        [
            .. reads.Select(read => read with { Morning = read.Morning with { Market = working.Markets.GetValueOrDefault(read.Order.Index), OnYourWord = working.OnYourWord.GetValueOrDefault((read.Order.Index, read.Order.Who, read.Order.Ticker, read.Order.Listed)) } }).Select(read => read.Morning.NotRead.Count > 0
                && working.Standing.TryGetValue((read.Order.Index, read.Order.Who, read.Order.Ticker, read.Order.Listed), out var before)
                && read.Morning.Reasons.All(reason => reason == OrderMorning.NotReadReason || before.Reasons.Contains(reason, StringComparer.Ordinal))
                ? (read with { Morning = before }, true)
                : (read, false)),
        ];

        await KeepOrdersAsync(working, slot, [.. stand.Where(one => !one.Kept).Select(one => one.Read)], cancellation);

        answered.AddRange(stand.Select(one => one.Read));

        foreach (var (read, kept) in stand)
        {
            await working.Output.WriteLineAsync(LineOf(read) + (kept ? "\n         As an earlier read of the day left it, which this one could not read whole" : string.Empty));
        }
    }

    // How each index's fund moved before a day, off its stored closes. One that cannot be read moves nothing and stops nothing: its
    // orders are read as on any morning and their lines say so.
    // see: Each order's check before the open tells how its index's fund moved, and holds no order for it
    async Task<IReadOnlyDictionary<string, MarketMove>> MarketsAsync(IReadOnlyList<string> indices, DateOnly day, TextWriter output)
    {
        var markets = new Dictionary<string, MarketMove>(StringComparer.Ordinal);

        foreach (var index in indices)
        {
            IReadOnlyDictionary<DateOnly, decimal> closes = new Dictionary<DateOnly, decimal>();

            try
            {
                closes = await new PaperReads(databaseFile).FundClosesAsync(PaperBooks.Fund(index), MarketMove.From(day));
            }
            catch (Exception broke) when (broke is SqliteException or FormatException or IOException or InvalidOperationException)
            {
                await output.WriteLineAsync($"{Stage}: the closes of {PaperBooks.Fund(index)} could not be read: {broke.Message}");
            }

            markets[index] = MarketMove.Of(index, day, closes);
        }

        return markets;
    }

    const string StandingAnswers = @"
        SELECT index_code, who, ticker, listed, detail FROM order_news
        WHERE session_date = $day AND slot = $slot
        ORDER BY read_at, run_id;";

    // Each order's newest whole answer an earlier read of a day and a slot gave, and each word of the operator's that holds one.
    async Task<IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), OrderMorning>> StandingAsync(Working working, DateOnly day, string slot, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = StandingAnswers;
        command.Parameters.AddWithValue("$day", Text(day));
        command.Parameters.AddWithValue("$slot", slot);

        var standing = new Dictionary<(string, string, string, DateOnly), OrderMorning>();

        await using var rows = await command.ExecuteReaderAsync(cancellation);

        while (await rows.ReadAsync(cancellation))
        {
            var (order, answer) = ((rows.GetString(0), rows.GetString(1), rows.GetString(2), Day(rows.GetString(3))), OrderMorning.FromJson(rows.GetString(4)));

            if (answer.OnYourWord is { } word)
            {
                working.OnYourWord[order] = word;
            }

            if (answer.NotRead.Count == 0)
            {
                standing[order] = answer;
            }
        }

        return standing;
    }

    async Task KeepOrdersAsync(Working working, string slot, IReadOnlyList<OrderRead> reads, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);

        foreach (var (order, morning) in reads)
        {
            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertOrder;
            insert.Parameters.AddWithValue("$session_date", Text(order.Day));
            insert.Parameters.AddWithValue("$slot", slot);
            insert.Parameters.AddWithValue("$index_code", order.Index);
            insert.Parameters.AddWithValue("$who", order.Who);
            insert.Parameters.AddWithValue("$ticker", order.Ticker);
            insert.Parameters.AddWithValue("$listed", Text(order.Listed));
            insert.Parameters.AddWithValue("$run_id", working.RunId);
            insert.Parameters.AddWithValue("$family", (object?)order.Family ?? DBNull.Value);
            insert.Parameters.AddWithValue("$last_day", Text(order.LastDay));
            insert.Parameters.AddWithValue("$price", order.Price is { } price ? Money.ToStorage(price) : DBNull.Value);
            insert.Parameters.AddWithValue("$stops", order.Stops || morning.State == OrderMorning.HeldState ? 1 : 0);
            insert.Parameters.AddWithValue("$binds", slot == Morning ? 1 : 0);
            insert.Parameters.AddWithValue("$state", morning.State);
            insert.Parameters.AddWithValue("$reasons", string.Join(',', morning.Reasons));
            insert.Parameters.AddWithValue("$detail", morning.ToJson());
            insert.Parameters.AddWithValue("$pin", (object?)working.Model.Pin?.Id ?? DBNull.Value);
            insert.Parameters.AddWithValue("$read_at", Instant(morning.At));

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    // An order's answer as it is printed: its stock, who placed it and when, what it comes to, and the line a page would draw.
    public static string LineOf(OrderRead read) =>
        FormattableString.Invariant($"  {read.Order.Ticker,-6} {OrderChanges.AsDrawn(read.Order.Who)}, picked {read.Order.Listed:d MMM}: {StateWords(read.Morning)}\n         {OrderNewsWords.Text(OrderNewsWords.Line(read.Morning))}")
        + (read.Morning.NotRead.Count == 0 ? string.Empty : "\n         Not read: " + string.Join("; ", read.Morning.NotRead));

    static string StateWords(OrderMorning morning) => morning.State switch
    {
        OrderMorning.ClearState => "could buy",
        OrderMorning.HeldState => "would be held",
        _ => "shown, held by a buyout alone",
    };

    static string Said(OrderNewsRun run) =>
        FormattableString.Invariant($"{run.Orders.Count(read => read.Morning.State == OrderMorning.ClearState)} could buy, {run.Orders.Count(read => read.Morning.State == OrderMorning.HeldState)} would be held and {run.Orders.Count(read => read.Morning.State == OrderMorning.ShownState)} of the AI stock picker's shown; ")
        + FormattableString.Invariant($"{With(run, OrderMorning.NotReadReason)} not read, {(With(run, OrderMorning.BoughtOutReason) is > 0 and var deals ? deals + " in a company being bought out, " : string.Empty)}{With(run, OrderMorning.BadNewsReason)} with bad company news, {(ByAFall(run) is > 0 and var fell ? fell + " of them a large fall on its own news, " : string.Empty)}{With(run, OrderMorning.NotSettledReason)} with news not settled yet, {(run.Industries is null ? string.Empty : With(run, OrderMorning.BadIndustryReason) + " with bad industry news, ")}{With(run, OrderMorning.ResultsReason)} with results due; ")
        + FormattableString.Invariant($"{run.Stories} new stories and filings, {run.Asked} put to the local model, {run.SecondLooks} looked at twice and {run.ThirdLooks} a third time")
        + (run.Industries is var (read, stories, looks) ? FormattableString.Invariant($"; {stories} new stories for {read} industries, looked at {looks} times") : string.Empty)
        + (run.IndustriesCause is { } cause ? "; not every industry was read: " + cause : string.Empty)
        + (run.Stop is { } stop ? "; stopped: " + stop : string.Empty);

    static int With(OrderNewsRun run, string reason) => run.Orders.Count(read => read.Morning.Reasons.Contains(reason, StringComparer.Ordinal));

    static int ByAFall(OrderNewsRun run) => run.Orders.Count(read => read.Morning.Bad is [{ Fell: not null }, ..]);

    const string InsertRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, $calls, $requests, '0', $detail);";

    Task RecordAsync(Working working, OrderNewsRun run, string said, CancellationToken cancellation) => RecordAsync(
        working,
        run.Stop is null ? "ok" : "stopped",
        new
        {
            said,
            kind = run.Slot,
            session = Text(run.Day),
            night = Text(run.Night),
            orders = run.Orders.Count,
            stocks = run.Orders.Select(read => read.Order.Ticker).Distinct(StringComparer.Ordinal).Count(),
            clear = run.Orders.Count(read => read.Morning.State == OrderMorning.ClearState),
            held = run.Orders.Count(read => read.Morning.State == OrderMorning.HeldState),
            shown = run.Orders.Count(read => read.Morning.State == OrderMorning.ShownState),
            notRead = With(run, OrderMorning.NotReadReason),
            boughtOut = With(run, OrderMorning.BoughtOutReason),
            badNews = With(run, OrderMorning.BadNewsReason),
            largeFalls = ByAFall(run),
            notSettled = With(run, OrderMorning.NotSettledReason),
            badIndustryNews = run.Industries is null ? (int?)null : With(run, OrderMorning.BadIndustryReason),
            results = With(run, OrderMorning.ResultsReason),
            industries = run.Industries?.Read,
            industryStories = run.Industries?.Stories,
            industryLooks = run.Industries?.Asked,
            industriesNotRead = run.IndustriesCause,
            stories = run.Stories,
            reports = working.Reports,
            asked = run.Asked,
            secondLooks = run.SecondLooks,
            thirdLooks = run.ThirdLooks,
            whoseAsked = working.WhoseAsked == 0 ? (int?)null : working.WhoseAsked,
            pin = working.Model.Pin?.Id,
            model = working.Model.Why,
            fileCheck = working.Model.FileCheck,
            hashSeconds = working.Model.HashSeconds,
            deals = working.DealsKept == 0 ? (int?)null : working.DealsKept,
            stop = run.Stop,
        },
        cancellation);

    Task RecordAsync(Working working, string outcome, object detail, CancellationToken cancellation) => RecordAsync(
        working, outcome, detail, Stage, model.Requests, news.Requests + archive.Documents + calendar.Requests + (market?.Requests ?? 0) + (beforeOpen?.Requests ?? 0), cancellation);

    async Task RecordAsync(Working working, string outcome, object detail, string stage, int calls, int requests, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertRun;
        insert.Parameters.AddWithValue("$run_id", working.RunId);
        insert.Parameters.AddWithValue("$stage", stage);
        insert.Parameters.AddWithValue("$started_at", Instant(working.Started));
        insert.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
        insert.Parameters.AddWithValue("$outcome", outcome);
        insert.Parameters.AddWithValue("$rows", working.Rows);
        insert.Parameters.AddWithValue("$calls", calls);
        insert.Parameters.AddWithValue("$requests", requests);
        insert.Parameters.AddWithValue("$detail", JsonSerializer.Serialize(detail, Kept));

        await insert.ExecuteNonQueryAsync(cancellation);
    }

    static readonly JsonSerializerOptions Kept = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    // The newest stored night before a day, whose orders the day's read is for.
    async Task<DateOnly> NightBeforeAsync(DateOnly day, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var select = connection.CreateCommand();

        select.CommandText = "SELECT MAX(session_date) FROM bar WHERE session_date < $day;";
        select.Parameters.AddWithValue("$day", Text(day));

        return await select.ExecuteScalarAsync(cancellation) is string newest
            ? Day(newest)
            : throw new InvalidOperationException($"The store holds no night before {Text(day)}, so no order can be read.");
    }

    async Task<SqliteConnection> OpenAsync(CancellationToken cancellation)
    {
        var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        await connection.OpenAsync(cancellation);

        return connection;
    }

    static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
