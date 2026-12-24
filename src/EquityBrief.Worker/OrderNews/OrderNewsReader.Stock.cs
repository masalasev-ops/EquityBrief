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
    // One story or filing of a stock's own: as the two looks leave it, as the first alone would, the one of its copies the model
    // is asked, and the number of every copy of it.
    sealed record OwnStory(StoryRead Read, StoryRead FirstLook, Stored Asked, IReadOnlyList<string> Copies);

    // A stock's stories and filings read back: its own, the newest first, those code dropped with why, and every one kept.
    sealed record StockStories(IReadOnlyList<OwnStory> Own, IReadOnlyList<(StoryRead Read, Stored Story)> Dropped, IReadOnlyList<Stored> Kept);

    // A stock's answer for a day: its stories, those the model has not answered asked now, its next results, and what of it
    // could not be read.
    async Task<StockRead> StockAsync(Working working, Known known, string ticker, DateOnly day, DateOnly need, Fetched fetched, CancellationToken cancellation)
    {
        var stories = await StoriesOfAsync(working, known, ticker, need, at => OrderNewsDays.DayOf(at) >= need, ask: true, cancellation);

        return new StockRead(ticker, fetched.At, [.. stories.Own.Select(one => one.Read)])
        {
            NotRead = NotRead(known, fetched),
            ModelCause = working.Model.Why,
            Filer = known.Ciks.ContainsKey(ticker),
            Results = ResultsOf(known, stories.Kept, ticker, day, fetched.At, live: true),
        };
    }

    static IReadOnlyList<string> NotRead(Known known, Fetched? fetched) =>
        [.. fetched?.NotRead ?? [], .. known.EventsCause is { } cause ? [cause] : Array.Empty<string>()];

    // A stock's stories and filings as the store keeps them from a first day on, each wanted one the model has no answer to under
    // the newest version of the question put to it where asked for. A story is wanted by the instant its first copy came out, and
    // is drawn under that copy's title, address and date.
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

        if (ask && own.Any(one => !answers.ContainsKey(one.Asked.Id)))
        {
            await AskEachAsync(working, ticker, [.. own.Select(one => one.Asked).Where(story => !answers.ContainsKey(story.Id))], await FilerAsync(known, ticker, cancellation), answers, cancellation);
        }

        StoryRead Read(Stored first, Stored asked, bool secondLook)
        {
            var answer = answers.GetValueOrDefault(asked.Id) ?? Answered.None;
            var yes = answer.Answer == OrderNewsQuestion.Yes;

            return new StoryRead(asked.Id, first.At, first.Title, first.Link, first.Site, StoryRead.StateOf(answer.Answer, answer.Kind, answer.Second, secondLook), yes ? answer.Kind : null, yes ? answer.Words : null);
        }

        return new StockStories(
            [.. own.Select(one => new OwnStory(Read(one.First, one.Asked, secondLook: true), Read(one.First, one.Asked, secondLook: false), one.Asked, one.Copies))],
            [
                .. news.Where(one => one.Why is not null && wanted(one.Story.At))
                    .OrderByDescending(one => one.Story.At)
                    .Select(one => (new StoryRead(one.Story.Id, one.Story.At, one.Story.Title, one.Story.Link, one.Story.Site, StoryRead.Dropped, null, one.Why), one.Story)),
            ],
            kept);
    }

    // A stock's next results as a read finds them on a day: the first date the provider's calendar states, or the estimate a card
    // draws where it states none. A day whose results came out since the last close and before the read is passed over, as its
    // filing says, or on the day itself the calendar.
    // see: Results due within 5 trading days stop a buy
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    static NextResults? ResultsOf(Known known, IReadOnlyList<Stored> kept, string ticker, DateOnly day, DateTimeOffset at, bool live)
    {
        var closed = RegularSession.On(ReleaseCalendar.Exchange.SessionBefore(day)!.Value, SessionZones.ResolveSessionZone(SessionZones.UnitedStates))!.Value.Close;
        DateTimeOffset[] announced = [.. kept.Where(story => story.Filing && story.At <= at && story.Items.Contains(SecEdgarArchive.ResultsItem, StringComparer.Ordinal)).Select(story => story.At)];
        var outToday = announced.Any(one => one >= closed) || (live && known.Events[ticker].Any(one => one.On == day && one.Out));
        var through = outToday ? day : day.AddDays(-1);
        DateOnly[] reported = [.. known.Reported[ticker].Concat(announced.Select(OrderNewsDays.DayOf)).Where(on => on <= through)];

        return NextResults.Of(day, known.Events[ticker].Select(one => one.On), outToday, CardLines.EstimatedReport(reported, through)?.Estimated);
    }
}
