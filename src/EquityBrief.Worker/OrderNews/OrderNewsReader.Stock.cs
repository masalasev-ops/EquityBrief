using EquityBrief.Core.Cards;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;

namespace EquityBrief.Worker.OrderNews;

// What a read makes of one stock from what the store keeps of it: its own stories, each with its copies as one and judged by
// code as its tests stand now, its filings, the model's answer to each, and its next results.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public sealed partial class OrderNewsReader
{
    // One story or filing of a stock's own: the first of its copies to come out, the one the model is asked, the number of every copy
    // of it, and what the model answered.
    sealed record OwnStory(Stored First, Stored Asked, IReadOnlyList<string> Copies, Answered Answer)
    {
        // As the first look alone leaves it, or the first two.
        public StoryRead Looked(bool secondLook)
        {
            var yes = Answer.Answer == OrderNewsQuestion.Yes;

            return new StoryRead(Asked.Id, First.At, First.Title, First.Link, First.Site, StoryRead.StateOf(Answer.Answer, Answer.Kind, Answer.Second, secondLook), yes ? Answer.Kind : null, yes ? Answer.Words : null);
        }
    }

    // A stock's stories and filings read back: its own, the newest first, those code dropped with why, every one kept, and whether
    // the version they are answered under puts a yes to a third look.
    sealed record StockStories(IReadOnlyList<OwnStory> Own, IReadOnlyList<(StoryRead Read, Stored Story)> Dropped, IReadOnlyList<Stored> Kept, bool ThirdLook);

    // A stock's answer for a day: its stories, those the model has not answered asked now, its industry's news, whether its company
    // is being bought out, its next results, and what of it could not be read.
    async Task<StockRead> StockAsync(Working working, Known known, string ticker, DateOnly day, string slot, DateOnly need, Fetched fetched, CancellationToken cancellation)
    {
        var stories = await StoriesOfAsync(working, known, ticker, need, at => OrderNewsDays.DayOf(at) >= need, ask: true, cancellation);
        var industry = await IndustryAsync(working, known, ticker, day, slot, cancellation);

        return new StockRead(ticker, fetched.At, [.. stories.Own.Select(one => ReadAt(known, ticker, stories, one, day, fetched.At))])
        {
            NotRead = NotRead(known, fetched),
            ModelCause = working.Model.Why,
            Filer = known.Ciks.ContainsKey(ticker),
            BoughtOut = await BoughtOutAsync(known, ticker, day, fetched, cancellation),
            Results = ResultsOf(known, stories.Kept, ticker, day, fetched.At, live: true),
            Industry = industry,
        };
    }

    static IReadOnlyList<string> NotRead(Known known, Fetched? fetched) =>
        [.. fetched?.NotRead ?? [], .. known.EventsCause is { } cause ? [cause] : Array.Empty<string>()];

    // A story as a read at an instant takes it for a day: what its words come to, and how far its shares fell on it where that alone
    // stops a buy.
    static StoryRead ReadAt(Known known, string ticker, StockStories stock, OwnStory own, DateOnly day, DateTimeOffset at)
    {
        var close = FirstClose.Of(known.Bars.GetValueOrDefault(ticker) ?? [], own.First.At, at);
        var read = ByItsWords(known, ticker, stock, own, close, day, at);

        return read with { Fell = OrderStoryRule.FellOn(read, own.Asked.Filing, ticker, known.CompanyOf(ticker), close) };
    }

    // What the looks at a story come to, and where a third was put to it, what code's rule makes of its facts with the closes, the
    // results and the filings that stood by then. One still owed its third is unread.
    static StoryRead ByItsWords(Known known, string ticker, StockStories stock, OwnStory own, FirstClose close, DateOnly day, DateTimeOffset at)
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
        var bars = known.Bars.GetValueOrDefault(ticker) ?? [];
        var verdict = OrderStoryRule.Of(
            new HeldStory(ticker, known.CompanyOf(ticker), own.Answer.Kind!, own.Answer.Sentence!.Value, own.Answer.Words ?? string.Empty, own.Asked.Filing, on, third, close)
            {
                Results = LastResults.OutAt(known.Reported[ticker].Concat(known.Events[ticker].Select(one => (one.On, one.Timing))), Announced(stock.Kept, at), own.First.At, at) is { } last
                    ? new LastResults(OrderNewsDays.DayOf(last), FirstClose.Of(bars, last, at)) : null,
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
    // the newest version of the question put to it where asked for, and each it is still owed a third look at. A story is wanted by
    // the instant its first copy came out, and is drawn under that copy's title, address and date.
    // see: Bad company news stops a buy for 10 trading days from the story's own date
    async Task<StockStories> StoriesOfAsync(Working working, Known known, string ticker, DateOnly need, Func<DateTimeOffset, bool> wanted, bool ask, CancellationToken cancellation)
    {
        IReadOnlyList<Stored> kept;
        Dictionary<string, Answered> answers = new(StringComparer.Ordinal);
        var pin = await PinnedAsync(working, cancellation);

        await using (var connection = await OpenAsync(cancellation))
        {
            kept = await StoriesAsync(connection, ticker, need, cancellation);

            if (pin is { HoldsTheQuestion: true } || (pin is not null && !ask))
            {
                answers = await AnswersAsync(connection, ticker, pin.Id, cancellation);
            }
        }

        var company = known.CompanyOf(ticker);
        var byId = kept.ToDictionary(story => story.Id, StringComparer.Ordinal);
        var news = kept.Where(story => !story.Filing).Select(story => (Story: story, Why: WhyDropped(story, ticker, company))).ToArray();
        (Stored First, Stored Asked, string[] Copies)[] own =
        [
            .. OrderStories.Together(news.Where(one => one.Why is null).Select(one => one.Story).Select(story => new KeptStory(
                    story.Id, story.At, story.Title, story.Text, answers.ContainsKey(story.Id) ? 0 : story.State == AskedState ? 1 : 2)))
                .Select(copies => (byId[copies.First.Id], byId[copies.Asked.Id], copies.All.Select(copy => copy.Id).ToArray()))
                .Concat(kept.Where(story => story.Filing && story.State == AskedState).Select(filing => (filing, filing, new[] { filing.Id })))
                .Where(one => wanted(one.Item1.At))
                .OrderByDescending(one => one.Item1.At)
                .ThenBy(one => one.Item1.Id, StringComparer.Ordinal),
        ];

        var third = pin is { ThirdLook: true };
        Stored[] owed = [.. own.Select(one => one.Asked).Where(story => answers.GetValueOrDefault(story.Id) is not { } answer || (third && answer is { Held: true, Third: null }))];

        if (ask && owed.Length > 0)
        {
            await AskEachAsync(working, ticker, owed, await FilerAsync(known, ticker, cancellation), answers, cancellation);
        }

        return new StockStories(
            [.. own.Select(one => new OwnStory(one.First, one.Asked, one.Copies, answers.GetValueOrDefault(one.Asked.Id) ?? Answered.None))],
            [
                .. news.Where(one => one.Why is not null && wanted(one.Story.At))
                    .OrderByDescending(one => one.Story.At)
                    .Select(one => (new StoryRead(one.Story.Id, one.Story.At, one.Story.Title, one.Story.Link, one.Story.Site, StoryRead.Dropped) { Why = one.Why }, one.Story)),
            ],
            kept,
            third);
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
