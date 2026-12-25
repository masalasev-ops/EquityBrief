using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Research;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// The question tried on every paper trade before it stops a buy, in steps run by hand: what it would ask, the fetch, the stories
// of the hundred trades drawn for marking, printed with no answer of the model's, the reading itself, and the two counts of it
// against the marks. Every trade is read as if on the morning of its buy, and every waiting order as of its next.
// see: The news question is tried on every paper trade before it stops a buy
public sealed partial class OrderNewsReader
{
    public const string NotFetched = "its news and filings are not fetched yet";

    public const string OpenOutcome = "open";

    public const string WaitingOutcome = "waiting";

    // The words of a story's opening the marking list prints, which its whole text stands behind.
    public const int OpeningShown = 280;

    // What one request of the news provider counts against the day's calls.
    public const int CallsARequest = 5;

    // The characters of a story's number the lists print; a filing's prints whole, since its first ones are its filer's.
    const int NumberShown = 10;

    // One trade or waiting order the question is tried on, and the instant its morning is read as at.
    sealed record Tried(TrialTrade Trade, DateTimeOffset At, bool Waits)
    {
        public OrderToRead Order => Trade.Order;

        // Whether a story that came out at an instant is one its morning reads.
        public bool Reads(DateTimeOffset at) => at <= At && OrderNewsDays.DayOf(at) >= OrderNewsDays.From(Order.Listed);
    }

    // One stock of the trial: its trades and orders, and the days its news is needed over.
    sealed record TriedStock(string Ticker, IReadOnlyList<Tried> Tried, DateOnly Need, DateOnly Through)
    {
        public bool Reads(DateTimeOffset at) => Tried.Any(one => one.Reads(at));
    }

    // Every paper trade the seven strategies' accounts bought, their earlier revisions' among them, and every order waiting now, by
    // stock, with the night they stand as of.
    async Task<(IReadOnlyList<TriedStock> Stocks, DateOnly Night)> TriedAsync(CancellationToken cancellation)
    {
        var now = clock.UtcNow;
        var night = await NightBeforeAsync(clock.SessionDateAt(now).AddDays(1), cancellation);
        var next = ReleaseCalendar.Exchange.SessionAfter(night)!.Value;
        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(databaseFile), night, PaperFiguresRun.SettingsOf(dataRoot));
        Tried[] tried =
        [
            .. indices.SelectMany(index => index.Accounts
                .Where(account => account.Family is not null)
                .SelectMany(account => account.EveryTaken().Select(trade => new Tried(
                    new TrialTrade(new OrderToRead(index.Index, account.Who, account.Family, trade.Ticker, trade.ListedOn, trade.Bought, trade.Bought, trade.Buy), OutcomeOf(trade)),
                    MorningOf(trade.Bought),
                    Waits: false)))),
            .. OrdersToRead.Of(indices, night, next).Where(order => order.Stops).Select(order => new Tried(new TrialTrade(order, WaitingOutcome), MorningOf(next) < now ? MorningOf(next) : now, Waits: true)),
        ];

        return (
        [
            .. tried
                .GroupBy(one => one.Order.Ticker, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new TriedStock(group.Key, [.. group], group.Min(one => OrderNewsDays.From(one.Order.Listed)), group.Max(one => DateOnly.FromDateTime(one.At.UtcDateTime)))),
        ], night);
    }

    DateTimeOffset MorningOf(DateOnly day) => OrderNewsDays.At(day, OrderNewsDays.ReadsFrom, clock.SessionZone);

    // How a trade ended, its price against what it paid and before its costs.
    static string OutcomeOf(PaperTrade trade) =>
        trade is { Ended: { } ended, Sale: { } sale }
            ? FormattableString.Invariant($"sold {ended:d MMM}, ") + Math.Round((sale - trade.Buy) / trade.Buy * 100m, 1).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "% in price"
            : OpenOutcome;

    // Whether a stock's news and filings are kept already over every day the trial reads.
    async Task<bool> IsFetchedAsync(TriedStock stock, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);

        return OrderNewsDays.AskFrom(stock.Need, await CoveredAsync(connection, stock.Ticker, filingsToo: true, cancellation), again: 0) >= stock.Through;
    }

    // What the trial reads and what it would still ask, asking nothing.
    public async Task TrialPlanAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var (stocks, night) = await TriedAsync(cancellation);
        var (unfetched, requests) = (0, 0);

        foreach (var stock in stocks)
        {
            if (await IsFetchedAsync(stock, cancellation))
            {
                continue;
            }

            await using var connection = await OpenAsync(cancellation);

            var from = OrderNewsDays.AskFrom(stock.Need, await CoveredAsync(connection, stock.Ticker, filingsToo: false, cancellation));

            unfetched++;
            requests += NewsWindows.Months(from, stock.Through).Count;
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: the trial reads {Trades(stocks).Count} paper trades and {stocks.Sum(stock => stock.Tried.Count(one => one.Waits))} waiting orders, of {stocks.Count} stocks, as the night of {night:yyyy-MM-dd} left them"));

        foreach (var group in Trades(stocks).GroupBy(one => one.Order.Who, StringComparer.Ordinal))
        {
            await output.WriteLineAsync(FormattableString.Invariant($"  {group.Count(),4} {OrderChanges.AsDrawn(group.Key)}"));
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: {unfetched} of the stocks are still to fetch, at least {requests} requests of the news provider at {CallsARequest} calls each and the SEC's own at {RequestsASecond} a second; nothing is asked"));
    }

    static IReadOnlyList<Tried> Trades(IEnumerable<TriedStock> stocks) => [.. stocks.SelectMany(stock => stock.Tried).Where(one => !one.Waits)];

    // Every stock of the trial not kept yet fetched, each kept as it arrives, so a fetch cut short goes on from where it stopped.
    public async Task<bool> TrialFetchAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);
        var (stocks, night) = await TriedAsync(cancellation);
        var known = await KnownAsync([.. stocks.SelectMany(stock => stock.Tried).Select(one => one.Order)], null, night, cancellation);
        var (asked, failed) = (0, 0);

        foreach (var stock in stocks)
        {
            if (await IsFetchedAsync(stock, cancellation))
            {
                continue;
            }

            await StandAsideAsync(working, cancellation);

            var fetched = await FetchAsync(working, known, stock.Ticker, stock.Need, stock.Through, OrderNewsDays.AskedAgain, cancellation);

            asked++;
            failed += fetched.NotRead.Count > 0 ? 1 : 0;

            await output.WriteLineAsync(FormattableString.Invariant($"  {stock.Ticker,-6} {fetched.From:yyyy-MM-dd} to {fetched.Through:yyyy-MM-dd}: {fetched.Stories} stories returned") + (fetched.NotRead.Count == 0 ? string.Empty : "; not read: " + string.Join("; ", fetched.NotRead)));
        }

        var stop = asked > 0 && !working.AnyStory ? NoStoryAtAll : failed > 0 ? FormattableString.Invariant($"{failed} of the stocks could not be read whole, and the next fetch asks for them again") : null;

        var said = FormattableString.Invariant($"{asked} stocks asked, {working.Stories} new stories and filings kept, {news.Requests} requests of the news provider and {archive.Documents} of the SEC") + (stop is null ? string.Empty : "; " + stop);

        await output.WriteLineAsync($"{Stage}: {said}");
        await RecordAsync(working, stop is null ? "ok" : "stopped", new { said = "The paper trades' news fetched: " + said, kind = "trial-fetch", night = Text(night), stocks = asked, stories = working.Stories, stop }, cancellation);

        return stop is null;
    }

    // The stories and filings of the hundred trades drawn, a stock at a time, each with its opening and those code dropped with why,
    // for marking before any answer is seen: it prints nothing the model has said, and not whether it has said anything.
    public async Task<bool> TrialDrawAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);
        var (stocks, night) = await TriedAsync(cancellation);
        var known = await KnownAsync([.. stocks.SelectMany(stock => stock.Tried).Select(one => one.Order)], null, night, cancellation);
        var drawn = OrderNewsTrial.Draw(Trades(stocks).Select(one => one.Trade)).Select(trade => trade.Key).ToHashSet(StringComparer.Ordinal);
        var (whole, stories) = (true, 0);

        await output.WriteLineAsync(FormattableString.Invariant($"{Stage}: {drawn.Count} of the {Trades(stocks).Count} paper trades as the night of {night:yyyy-MM-dd} left them, drawn by the seed {OrderNewsTrial.Seed}"));

        foreach (var stock in stocks)
        {
            var own = stock with { Tried = [.. stock.Tried.Where(one => !one.Waits && drawn.Contains(one.Trade.Key))] };

            if (own.Tried.Count == 0)
            {
                continue;
            }

            await output.WriteLineAsync($"\n== {stock.Ticker} ({known.CompanyOf(stock.Ticker) ?? "no name on file"})");

            foreach (var one in own.Tried)
            {
                await output.WriteLineAsync(FormattableString.Invariant($"   {OrderChanges.AsDrawn(one.Order.Who)}, picked {one.Order.Listed:d MMM}, bought {one.Order.Day:d MMM}, read from {OrderNewsDays.From(one.Order.Listed):d MMM}"));
            }

            if (!await IsFetchedAsync(own, cancellation))
            {
                await output.WriteLineAsync("   " + NotFetched);
                whole = false;
            }

            var read = await StoriesOfAsync(working, known, stock.Ticker, own.Need, own.Reads, ask: false, cancellation);

            foreach (var one in read.Own)
            {
                await output.WriteLineAsync(FormattableString.Invariant($"  {Number(one.Asked)} | {Out(one.First.At)} | {one.First.Site} | {one.First.Title}") + (one.Copies.Count == 1 ? string.Empty : FormattableString.Invariant($" ({one.Copies.Count} copies)")) + "\n      " + Opening(one.Asked.Text));
                stories++;
            }

            foreach (var (dropped, story) in read.Dropped)
            {
                await output.WriteLineAsync($"  {Number(story)} | {Out(dropped.At)} | {dropped.Source} | {dropped.Title}\n      [dropped: {dropped.Why}] {Opening(story.Text)}");
                stories++;
            }

            foreach (var filing in read.Kept.Where(story => story.State == ListedState && own.Reads(story.At)).OrderByDescending(story => story.At))
            {
                await output.WriteLineAsync($"  [listed] {Out(filing.At)} | {filing.Title}");
            }
        }

        await output.WriteLineAsync(FormattableString.Invariant($"\n{Stage}: {stories} stories and filings to mark"));

        return whole;
    }

    static string Number(Stored story) => story.Filing ? story.Id : story.Id[..NumberShown];

    string Out(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, clock.SessionZone).ToString("d MMM HH:mm", CultureInfo.InvariantCulture);

    static string Opening(string text)
    {
        var words = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        return words.Length <= OpeningShown ? words : words[..OpeningShown] + "...";
    }

    // The whole text of a stock's stories whose number opens as given, as the provider or the SEC sent it.
    public async Task<bool> TrialTextAsync(string ticker, string number, TextWriter output, CancellationToken cancellation = default)
    {
        await using var connection = await OpenAsync(cancellation);

        Stored[] found = [.. (await StoriesAsync(connection, ticker, DateOnly.MinValue.AddDays(CopiesBefore), cancellation)).Where(story => story.Id.StartsWith(number, StringComparison.Ordinal))];

        foreach (var story in found)
        {
            await output.WriteLineAsync($"{story.Id} | {Out(story.At)} | {story.Site} | {story.Title}\n{story.Link}\n\n{story.Text}\n");
        }

        if (found.Length == 0)
        {
            await output.WriteLineAsync($"{Stage}: no story of {ticker} is numbered {number}");
        }

        return found.Length > 0;
    }

    // Every trade and waiting order read under the newest version of the question, each answer written under the slot that stops
    // nothing.
    public async Task<bool> TrialReadAsync(TextWriter output, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);
        var answered = new List<OrderRead>();
        DateOnly night;

        try
        {
            (var stocks, night) = await TriedAsync(cancellation);

            var orders = stocks.SelectMany(stock => stock.Tried).Select(one => one.Order).ToArray();
            var known = await KnownAsync(orders, (orders.Min(order => order.Day), Today().AddDays(ResultsAhead)), night, cancellation);

            foreach (var stock in stocks)
            {
                await StandAsideAsync(working, cancellation);

                var fetched = await IsFetchedAsync(stock, cancellation);
                var stories = await StoriesOfAsync(working, known, stock.Ticker, stock.Need, stock.Reads, ask: true, cancellation);

                await AnswerAsync(
                    working,
                    Trade,
                    [
                        .. stock.Tried.Select(one => new OrderRead(one.Order, OrderMorning.Of(one.Order, new StockRead(stock.Ticker, one.At, [.. stories.Own.Where(own => one.Reads(own.First.At)).Select(own => ReadAt(known, stock.Ticker, stories, own, one.Order.Day, one.At))])
                        {
                            NotRead = [.. fetched ? Array.Empty<string>() : [NotFetched], .. NotRead(known, null)],
                            ModelCause = working.Model.Why,
                            Filer = known.Ciks.ContainsKey(stock.Ticker),
                            Results = ResultsOf(known, stories.Kept, stock.Ticker, one.Order.Day, one.At, live: one.Waits),
                            FellWith = known.FellWith(one.Order),
                        }))),
                    ],
                    answered,
                    cancellation);
            }
        }
        finally
        {
            await ReleaseModelAsync(working, CancellationToken.None);
        }

        working.Stop = working.Model.Why;

        var run = RunOf(working, clock.SessionDateAt(working.Started), Trade, night, answered);

        await output.WriteLineAsync($"{Stage}: {Said(run)}");
        await RecordAsync(working, run, "Paper trades read as on the morning of their buy: " + Said(run), cancellation);

        return run.Stop is null && With(run, OrderMorning.NotReadReason) == 0;
    }

    // One trade or order as a version of the question reads it, and whether its news is kept and answered whole.
    sealed record TriedRead(Tried Tried, TrialRead Read, bool Whole);

    const string AnswersOfTrades = "SELECT index_code, family, ticker, listed, detail FROM order_news WHERE slot = '" + Trade + "' ORDER BY rowid;";

    // Each trade's newest stored answer, whose results date the tally reads, the calendar being asked of no one again.
    static async Task<IReadOnlyDictionary<string, OrderMorning>> MorningsAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = AnswersOfTrades;

        var mornings = new Dictionary<string, OrderMorning>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            mornings[FormattableString.Invariant($"{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}|{reader.GetString(3)}")] = OrderMorning.FromJson(reader.GetString(4));
        }

        return mornings;
    }

    // The two counts of a version's reading against the marks, by strategy and index and by how many stories each stock had, with
    // every story that would have stopped a buy and every trade missed, in tables a reader answers by number. The trades listed
    // from a day given on, and the waiting orders, are counted apart, since the corrections of the question never saw them.
    public async Task<bool> TrialTallyAsync(IReadOnlyList<TrialMark> marks, DateOnly? since, long? version, TextWriter output, CancellationToken cancellation = default)
    {
        var working = new Working(RunIdFor(clock.UtcNow), clock.UtcNow, null, output);
        IReadOnlyDictionary<string, OrderMorning> mornings;

        await using (var connection = await OpenAsync(cancellation))
        {
            working.Model.Pin = version is { } named ? await PinNumberedAsync(connection, named, cancellation) : await NewestPinAsync(connection, cancellation);
            working.Model.Looked = true;
            mornings = await MorningsAsync(connection, cancellation);
        }

        if (working.Model.Pin is not { } pin)
        {
            await output.WriteLineAsync($"{Stage}: {NoPin}");

            return false;
        }

        var (stocks, night) = await TriedAsync(cancellation);
        var known = await KnownAsync([.. stocks.SelectMany(stock => stock.Tried).Select(one => one.Order)], null, night, cancellation);
        var drawn = OrderNewsTrial.Draw(Trades(stocks).Select(one => one.Trade)).Select(trade => trade.Key).ToHashSet(StringComparer.Ordinal);
        var reads = new List<TriedRead>();
        var marked = new Dictionary<(string Ticker, string Story), TrialMark>();

        foreach (var stock in stocks)
        {
            var fetched = await IsFetchedAsync(stock, cancellation);
            var stories = await StoriesOfAsync(working, known, stock.Ticker, stock.Need, stock.Reads, ask: false, cancellation);

            foreach (var (id, copies) in stories.Own.Select(one => (one.Asked.Id, one.Copies)).Concat(stories.Dropped.Select(one => (one.Read.Id, (IReadOnlyList<string>)[one.Read.Id]))))
            {
                if (TrialMark.Of(marks, stock.Ticker, copies) is { } mark)
                {
                    marked[(stock.Ticker, id)] = mark;
                }
            }

            foreach (var one in stock.Tried)
            {
                OwnStory[] own = [.. stories.Own.Where(story => one.Reads(story.First.At))];
                StoryRead[] read = [.. own.Select(story => ReadAt(known, stock.Ticker, stories, story, one.Order.Day, one.At))];

                reads.Add(new TriedRead(
                    one,
                    new TrialRead(one.Trade, read, [.. own.Select(story => story.Looked(secondLook: false))], mornings.GetValueOrDefault(one.Trade.Key) ?? OrderMorning.Unreached(one.Order, one.At, NotFetched))
                    {
                        Dropped = [.. stories.Dropped.Where(story => one.Reads(story.Read.At)).Select(story => story.Read)],
                    },
                    fetched && read.All(story => story.State != StoryRead.Unread)));
            }
        }

        var reading = new TrialReading(pin.Id, pin.Model, pin.ThirdLook, night, [.. reads.Where(one => !Apart(one)).Select(one => (one.Read, one.Whole))], [.. reads.Where(Apart).Select(one => (one.Read, one.Whole))], since, drawn, marked);

        foreach (var line in OrderNewsTrialPage.Lines(reading))
        {
            await output.WriteLineAsync(line);
        }

        return reads.All(one => one.Whole);

        bool Apart(TriedRead one) => one.Tried.Waits || (since is { } from && one.Tried.Order.Listed >= from);
    }
}
