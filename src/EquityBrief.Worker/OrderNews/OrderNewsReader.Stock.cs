using EquityBrief.Core.Cards;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;

namespace EquityBrief.Worker.OrderNews;

// What a read makes of one stock from what the store keeps of it: its own stories, each with its copies as one and judged by
// code as its tests stand now, its filings, the model's answer to each, and its next results.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed partial class OrderNewsReader
{
    // One story or filing of a stock's own: the first of its copies to come out, the one the model is asked, the number of every copy
    // of it, what the model's looks came to, and whose news it answered it is, none where that was not asked.
    sealed record OwnStory(Stored First, Stored Asked, IReadOnlyList<string> Copies, Answered Answer, WhoseAnswer? Whose)
    {
        // As the first look alone leaves it, or the first two.
        public StoryRead Looked(bool secondLook)
        {
            var yes = Answer.Answer == OrderNewsQuestion.Yes;

            return new StoryRead(Asked.Id, First.At, First.Title, First.Link, First.Site, StoryRead.StateOf(Answer.Answer, Answer.Kind, Answer.Second, secondLook), yes ? Answer.Kind : null, yes ? Answer.Words : null);
        }
    }

    // A stock's stories and filings read back: its own, the newest first, those code dropped with why, every one kept, whether the
    // version they are answered under puts a yes to a third look, and whether this read asks whose news a story is.
    sealed record StockStories(IReadOnlyList<OwnStory> Own, IReadOnlyList<(StoryRead Read, Stored Story)> Dropped, IReadOnlyList<Stored> Kept, bool ThirdLook, bool AsksWhose);

    // A stock's answer for a day: its stories, those the model has not answered asked now, its industry's news, whether its company
    // is being bought out, its next results, and what of it could not be read.
    async Task<StockRead> StockAsync(Working working, Known known, string ticker, DateOnly day, string slot, DateOnly need, Fetched fetched, CancellationToken cancellation)
    {
        var stories = await StoriesOfAsync(working, known, ticker, need, at => OrderNewsDays.DayOf(at) >= need, ask: true, cancellation);
        var industry = await IndustryAsync(working, known, ticker, day, slot, cancellation);
        var freed = await FreedAsync(ticker, day, atACheck: slot is not (Morning or Hand), cancellation);
        var boughtOut = known.DealsFrom is { } from && fetched.Deals is { } list ? await BoughtOutAsync(ticker, known.CompanyOf(ticker), from, list, day, cancellation) : null;

        // A read of a day gone by tells nothing of the days to come.
        if (fetched.Deals is not null && slot != Trade && day >= OrderNewsDays.DayOf(clock.UtcNow))
        {
            await KeepDealAsync(working, ticker, boughtOut, whole: fetched.FilingsCause is null, cancellation);
        }

        return new StockRead(ticker, fetched.At, [.. stories.Own.Select(one => ReadAt(known, ticker, stories, one, day, fetched.At))])
        {
            NotRead = NotRead(known, fetched),
            ModelCause = working.Model.Why,
            Filer = known.Ciks.ContainsKey(ticker),
            BoughtOut = boughtOut,
            Results = ResultsOf(known, stories.Kept, ticker, day, fetched.At, live: true),
            Industry = industry,
            Freed = freed,
            Frees = slot is Morning or Hand,
        };
    }

    const string FreedBefore = @"
        SELECT detail FROM order_news
        WHERE ticker = $ticker AND session_date >= $from AND (session_date < $day OR ($today AND session_date = $day))
          AND slot NOT IN ('" + Trade + "', '" + Hand + @"') AND instr(detail, '""freed"":""') > 0;";

    // The morning each of a stock's stories was let go on by the mornings before a day, over as many days as one can stop a buy for,
    // and by the day's own morning for a check of it.
    // see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
    async Task<IReadOnlyDictionary<string, DateOnly>> FreedAsync(string ticker, DateOnly day, bool atACheck, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = FreedBefore;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", Text(OrderNewsDays.Step(OrderNewsDays.OnOrAfter(day), -OrderNewsDays.Stops)));
        command.Parameters.AddWithValue("$day", Text(day));
        command.Parameters.AddWithValue("$today", atACheck ? 1 : 0);

        var freed = new Dictionary<string, DateOnly>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var morning = OrderMorning.FromJson(reader.GetString(0));

            foreach (var story in morning.Freed.Concat(morning.Past))
            {
                if (story.Freed is { } on && (!freed.TryGetValue(story.Id, out var before) || on < before))
                {
                    freed[story.Id] = on;
                }
            }
        }

        return freed;
    }

    static IReadOnlyList<string> NotRead(Known known, Fetched? fetched) =>
        [.. fetched?.NotRead ?? [], .. known.EventsCause is { } cause ? [cause] : Array.Empty<string>()];

    // A story as a read at an instant takes it for a day: what its words come to, how far its shares fell on it where that alone
    // stops a buy, what of either stands once whose news it is counts, and for one that stops one, how its stock has traded since the
    // news it tells of.
    static StoryRead ReadAt(Known known, string ticker, StockStories stock, OwnStory own, DateOnly day, DateTimeOffset at)
    {
        var close = FirstClose.Of(known.Bars.GetValueOrDefault(ticker) ?? [], own.First.At, at);
        var results = ResultsBefore(known, ticker, stock, own, at);
        var words = ByItsWords(known, ticker, stock, own, close, results?.Last, day, at);
        var read = ByWhose(known, ticker, stock, own, words with { Fell = OrderStoryRule.FellOn(words, own.Asked.Filing, ticker, known.CompanyOf(ticker), known.Members, close) });

        if (read.State != StoryRead.Bad && read.Fell is null)
        {
            return read;
        }

        var ofResults = read.From is null ? null : results;
        var keeps = HeldPriceRule.KeepsBy(own.Answer.Kind, own.Answer.Third, own.Asked.Items, own.First.Title, own.Answer.Words, ofResults?.Last.Close.LargeFall ?? close.LargeFall);

        return read with
        {
            Since = SinceOf(known, ticker, ofResults?.At ?? own.First.At, day, keeps),
            SinceItself = read.Fell is not null && ofResults is not null ? SinceOf(known, ticker, own.First.At, day, keeps) : null,
        };
    }

    static PriceSince SinceOf(Known known, string ticker, DateTimeOffset news, DateOnly day, string? keeps) => HeldPriceRule.Since(
        news,
        day,
        session => known.Closed(ticker, session),
        session => known.Moves.TryGetValue((ticker, session), out var move) ? move : null,
        (before, latest) => HeldPriceRule.Owed(known.Owed[ticker], before, latest),
        keeps);

    // The company's last results a story could tell of, with the instant they came out at, none where none is on file by it.
    static (DateTimeOffset At, LastResults Last)? ResultsBefore(Known known, string ticker, StockStories stock, OwnStory own, DateTimeOffset at) =>
        LastResults.OutAt(known.Reported[ticker].Concat(known.Events[ticker].Select(one => (one.On, one.Timing))), Announced(stock.Kept, at), own.First.At, at) is { } last
            ? (last, new LastResults(OrderNewsDays.DayOf(last), FirstClose.Of(known.Bars.GetValueOrDefault(ticker) ?? [], last, at)))
            : null;

    // What the looks at a story come to, and where a third was put to it, what code's rule makes of its facts with the closes, the
    // results and the filings that stood by then. One still owed its third is unread.
    static StoryRead ByItsWords(Known known, string ticker, StockStories stock, OwnStory own, FirstClose close, LastResults? results, DateOnly day, DateTimeOffset at)
    {
        var looked = own.Looked(secondLook: true);

        if (!stock.ThirdLook || !own.Answer.Held)
        {
            return looked;
        }

        if (own.Answer.Third is not { } third)
        {
            return looked with { State = StoryRead.Unread };
        }

        var on = looked.On;
        var verdict = OrderStoryRule.Of(
            new HeldStory(ticker, known.CompanyOf(ticker), own.Answer.Kind!, own.Answer.Sentence!.Value, own.Answer.Words ?? string.Empty, own.Asked.Filing, on, third, close)
            {
                Results = results,
                SaysLowered = third.Is(OrderNewsThird.Forecast, OrderNewsThird.Lowered) && LoweredForecast.SaidIn(OrderNewsText.Written(own.Asked.Title, own.Asked.Text, own.Asked.Filing)),
                SaleFiled = OrderStoryRule.SaleDays(on) is var (from, through) && stock.Kept.Any(filing =>
                    filing.Filing && filing.At <= at && OrderFilings.SellsShares(filing.Form!, filing.Items) && OrderNewsDays.DayOf(filing.At) is var filed && filed >= from && filed <= through),
            },
            day);

        return looked with { State = verdict.State, Why = verdict.Why, From = verdict.From, Settled = verdict.Settled };
    }

    // The instants of the filings that announced a company's results by a read.
    static IEnumerable<DateTimeOffset> Announced(IReadOnlyList<Stored> kept, DateTimeOffset at) =>
        kept.Where(story => story.Filing && story.At <= at && story.Items.Contains(SecEdgarArchive.ResultsItem, StringComparer.Ordinal)).Select(story => story.At);

    // A stock's stories and filings as the store keeps them from a first day on, each wanted one the model has no answer to under
    // the newest version of the question put to it where asked for, and each it is still owed a third look at or whose news it is. A
    // story is wanted by the instant its first copy came out, and is drawn under that copy's title, address and date. One the operator
    // marked as the wrong story is left out with every copy of it, and so is one that names the company nowhere where whose news it is
    // was never answered and this read cannot ask it.
    // see: Bad company news stops a buy for 10 trading days from the story's own date
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    async Task<StockStories> StoriesOfAsync(Working working, Known known, string ticker, DateOnly need, Func<DateTimeOffset, bool> wanted, bool ask, CancellationToken cancellation, DateTimeOffset? asOf = null)
    {
        IReadOnlyList<Stored> kept;
        Dictionary<string, Answered> answers = new(StringComparer.Ordinal);
        Dictionary<string, WhoseAnswer> whose = new(StringComparer.Ordinal);
        var pin = await PinnedAsync(working, cancellation);
        var asksWhose = ask && working.Model.AsksWhose;

        await using (var connection = await OpenAsync(cancellation))
        {
            // What the operator has marked by now, since a read of many stocks takes minutes and a mark may come in while it goes.
            known.Wrong = await WrongStories.ReadAsync(connection, cancellation);
            kept = [.. (await StoriesAsync(connection, ticker, need, cancellation)).Where(story => !(story.FetchedAt > asOf))];

            if (pin is { HoldsTheQuestion: true } || (pin is not null && !ask))
            {
                answers = await AnswersAsync(connection, ticker, pin.Id, cancellation);
                whose = await WhoseKeptAsync(connection, ticker, pin.Id, cancellation);
            }
        }

        var byId = kept.ToDictionary(story => story.Id, StringComparer.Ordinal);
        var why = kept.Where(story => !story.Filing).ToDictionary(story => story.Id, story => WhyDropped(known, story, ticker), StringComparer.Ordinal);
        var together = OrderStories.Together(kept.Where(story => !story.Filing && why[story.Id] is null).Select(story => new KeptStory(
            story.Id, story.At, story.Title, story.Text, answers.ContainsKey(story.Id) ? 0 : story.State == AskedState ? 1 : 2)));

        foreach (var copies in together)
        {
            var left = copies.All.Any(copy => known.Wrong.Holds(ticker, byId[copy.Id].Link, copy.Title, copy.At)) ? WhoseNews.Pressed
                : !asksWhose && !known.Names(ticker, byId[copies.Asked.Id]) && whose.GetValueOrDefault(copies.Asked.Id)?.About is null ? WhoseNotAsked
                : null;

            foreach (var copy in copies.All)
            {
                why[copy.Id] = left;
            }
        }

        (Stored First, Stored Asked, string[] Copies)[] own =
        [
            .. together.Where(copies => why[copies.Asked.Id] is null)
                .Select(copies => (byId[copies.First.Id], byId[copies.Asked.Id], copies.All.Select(copy => copy.Id).ToArray()))
                .Concat(kept.Where(story => story.Filing && story.State == AskedState).Select(filing => (filing, filing, new[] { filing.Id })))
                .Where(one => wanted(one.Item1.At))
                .OrderByDescending(one => one.Item1.At)
                .ThenBy(one => one.Item1.Id, StringComparer.Ordinal),
        ];

        if (ask)
        {
            (Stored First, Stored Asked)[] owed = [.. own.Select(one => (one.First, one.Asked)).Where(one => Owes(working, known, ticker, one.First, one.Asked, answers.GetValueOrDefault(one.Asked.Id), whose.GetValueOrDefault(one.Asked.Id)))];

            if (owed.Length > 0)
            {
                await AskEachAsync(working, known, ticker, owed, await FilerAsync(known, ticker, cancellation), answers, whose, cancellation);
            }
        }

        return new StockStories(
            [.. own.Select(one => new OwnStory(one.First, one.Asked, one.Copies, answers.GetValueOrDefault(one.Asked.Id) ?? Answered.None, whose.GetValueOrDefault(one.Asked.Id)))],
            [
                .. kept.Where(story => !story.Filing && why[story.Id] is not null && wanted(story.At))
                    .OrderByDescending(story => story.At)
                    .Select(story => (new StoryRead(story.Id, story.At, story.Title, story.Link, story.Site, StoryRead.Dropped) { Why = why[story.Id] }, story)),
            ],
            kept,
            pin is { ThirdLook: true },
            asksWhose);
    }

    // A stock's next results as a read finds them on a day: the first date the provider's calendar states, or the estimate a card
    // draws where it states none. A day whose results came out since the last close and before the read is passed over, as its
    // filing says, or on the day itself the calendar.
    // see: Results due within 5 trading days stop a buy
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    static NextResults? ResultsOf(Known known, IReadOnlyList<Stored> kept, string ticker, DateOnly day, DateTimeOffset at, bool live)
    {
        var closed = RegularSession.On(ReleaseCalendar.Exchange.SessionBefore(day)!.Value, SessionZones.ResolveSessionZone(SessionZones.UnitedStates))!.Value.Close;
        DateTimeOffset[] announced = [.. Announced(kept, at)];
        var outToday = announced.Any(one => one >= closed) || (live && known.Events[ticker].Any(one => one.On == day && one.Out));
        var through = outToday ? day : day.AddDays(-1);
        DateOnly[] reported = [.. known.Reported[ticker].Select(one => one.On).Concat(announced.Select(OrderNewsDays.DayOf)).Where(on => on <= through)];

        return NextResults.Of(day, known.Events[ticker].Select(one => one.On), outToday, CardLines.EstimatedReport(reported, through)?.Estimated);
    }
}
