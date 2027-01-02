using EquityBrief.Core.News;
using EquityBrief.Core.NewsStudy;
using EquityBrief.Core.Providers;
using EquityBrief.Worker.News;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a trade of the news study is set beside. Which stories are the market's main ones, the figures code works of
// a trade from its stock's and its fund's closes, the tickers a stock's older news is asked under, and the company whose name is an
// exchange's, each worked by hand.
// see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
// see: A company that changed its ticker is read under its earlier one as well in the news study
public partial class FixtureExpectations
{
    [Fact]
    public void TheMarketsMainStoriesAreTakenADayAtATimeByWhatTheirTitlesName()
    {
        const string Fed = "the Fed and interest rates";
        const string Economy = "prices, jobs and the economy";
        const string Trade = "tariffs and trade";
        const string Oil = "oil and energy";
        const string War = "war and conflict";
        const string Government = "the government";
        const string Itself = "the market itself";

        foreach (var (title, names) in new (string, string[])[]
        {
            ("Dow Jones falls as Iran closes Hormuz and oil jumps", [Oil, War, Itself]),
            ("Fed’s Powell says inflation may last", [Fed, Economy]),
            ("Bessent says a trade deal is near", [Trade]),
            ("Congress nears a shutdown", [Government]),
            ("Moody’s cuts what it thinks of the debt", [Government]),
            ("Cattle fed on grain", []),
            ("Nasdaq slides", [Itself]),
            ("OMS Energy (NASDAQ: OMSE) reports its year", []),
            ("FedEx hires for its turmoil-free toil", []),
            ("The federation of bakers meets", []),
            ("Ten dividend funds to hold for ever", []),
        })
        {
            Assert.Equal(names, StudyMarket.SubjectsOf(title));
        }

        var open = new DateTimeOffset(2025, 6, 10, 13, 30, 0, TimeSpan.Zero);

        static StudyStory At(string at, string title) => StudyStoryOf(title, DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), "", StudyStory.Market);

        StudyStory[] found =
        [
            At("2025-06-09T09:00:00+00:00", "Fed holds interest rates"),
            At("2025-06-09T10:00:00+00:00", "Fed officials fear tariffs"),
            At("2025-06-09T11:00:00+00:00", "Oil rises"),
            At("2025-06-08T12:00:00+00:00", "Inflation cools"),
            At("2025-06-07T12:00:00+00:00", "Ten dividend funds to hold"),
            At("2025-06-05T08:00:00+00:00", "Fed waits"),
            At("2025-06-05T08:10:00+00:00", "Fed waits"),
            At("2025-06-05T08:20:00+00:00", "Fed waits"),
            At("2025-06-05T09:00:00+00:00", "Oil falls"),
            At("2025-06-05T10:00:00+00:00", "Crude slips again"),
            At("2025-06-10T13:30:00+00:00", "Stocks rally at the open"),
            At("2025-06-10T13:29:59+00:00", "Stocks slide before the open"),
            At("2025-05-11T00:00:00+00:00", "Recession nears"),
            At("2025-05-10T23:59:59+00:00", "War ends"),
        ];

        string[] Main(int most) => [.. StudyMarket.Main(found, new DateOnly(2025, 5, 11), open, most).Select(story => story.Title)];

        // The newest day first. Of 9 June the Fed, which two stories name, told by the one that names the tariffs too; of 5 June oil, since two
        // stories name it and the three of the Fed are one story on three sites. Then each day's next subject no story has told yet.
        Assert.Equal(["Stocks slide before the open", "Fed officials fear tariffs", "Inflation cools", "Oil falls", "Recession nears", "Oil rises", "Fed waits"], Main(30));
        Assert.Equal(["Stocks slide before the open", "Fed officials fear tariffs"], Main(2));

        // Kept for the trades, a story is the market's and holds the first 500 letters of what it says.
        var kept = StudyStories.OfTheMarket(StudyArticle("2025-06-09T09:00:00+00:00", "Fed holds interest rates", text: new string('x', 600)));

        Assert.Equal((StudyStory.Market, 500), (kept.Of, kept.Text.Length));
    }

    // A buy of Tuesday 10 June 2025, whose thirty days begin on Sunday 11 May. Each session closes at 20:00 UTC in the summer.
    [Fact]
    public void ATradesFiguresAreWorkedFromTheClosesBeforeItsBuyAndNoLater()
    {
        var bought = new DateOnly(2025, 6, 10);

        static DateTimeOffset At(int month, int day, int hour, int minute = 0, int second = 0) => new(2025, month, day, hour, minute, second, TimeSpan.Zero);

        (DateOnly, decimal)[] stock = [(new(2025, 5, 9), 100m), (new(2025, 5, 12), 110m), (new(2025, 6, 6), 121m), (new(2025, 6, 9), 120m), (bought, 500m)];
        (DateOnly, decimal)[] fund = [(new(2025, 5, 9), 200m), (new(2025, 6, 9), 210m), (bought, 999m), (new(2025, 6, 11), 216.3m), (new(2025, 6, 12), 220.5m)];

        StudyFacts Facts(DateTimeOffset? story) => StudyBeside.FactsOf(story, bought, stock, fund, day => At(day.Month, day.Day, 20), StudyZone);

        // A story a second before Friday's close is counted from the close before it, and one at the close from that close.
        var before = Facts(At(6, 6, 19, 59, 59));

        Assert.Equal(4, before.StoryDays);
        Assert.Equal((120.0 / 110) - 1, before.SinceStory!.Value, 9);
        Assert.Equal((0.2, 0.05, 0.15), (Math.Round(before.Before!.Value, 9), Math.Round(before.FundBefore!.Value, 9), Math.Round(before.LessFund!.Value, 9)));
        Assert.Equal((120.0 / 121) - 1, Facts(At(6, 6, 20)).SinceStory!.Value, 9);

        // A story of Friday's late evening in New York, which is Saturday in UTC, is four days old at the buy.
        Assert.Equal(4, Facts(At(6, 7, 3)).StoryDays);

        // Nothing closed since a story of the last evening, and a trade with no story has neither its days nor the move since.
        Assert.Equal((1, null), (Facts(At(6, 9, 21)).StoryDays, Facts(At(6, 9, 21)).SinceStory));
        Assert.Equal((null, null, 0.2), (Facts(null).StoryDays, Facts(null).SinceStory, Math.Round(Facts(null).Before!.Value, 9)));
        Assert.Equal(new StudyFacts(4, null, null, null), StudyBeside.FactsOf(At(6, 6, 20), bought, [], [], day => At(day.Month, day.Day, 20), StudyZone));

        // A buy a day later has Monday 12 May's close exactly thirty days before it, and a stock with one close alone has not moved that
        // anyone can tell.
        Assert.Equal((500.0 / 110) - 1, StudyBeside.FactsOf(null, bought.AddDays(1), stock, fund, day => At(day.Month, day.Day, 20), StudyZone).Before!.Value, 9);
        Assert.Null(StudyBeside.FactsOf(null, bought, stock[..1], fund, day => At(day.Month, day.Day, 20), StudyZone).Before);

        // The fund over the trade's own days: from its close before the buy to its close of the day it ended, or the one before where the
        // strategy sells at the open.
        Assert.Equal(0.05, StudyBeside.FundOver(fund, bought, new DateOnly(2025, 6, 12), soldAtTheOpen: false)!.Value, 9);
        Assert.Equal(0.03, StudyBeside.FundOver(fund, bought, new DateOnly(2025, 6, 12), soldAtTheOpen: true)!.Value, 9);
        Assert.Equal(0.0, StudyBeside.FundOver(fund, bought, bought, soldAtTheOpen: true));
        Assert.Null(StudyBeside.FundOver(fund, new DateOnly(2025, 5, 9), bought, soldAtTheOpen: false));
        Assert.Null(StudyBeside.FundOver([], bought, bought, soldAtTheOpen: false));
    }

    [Fact]
    public async Task AStocksOlderNewsIsAskedUnderTheTickerOfItsDaysAndUnderItsOwn()
    {
        StudyTicker[] looked =
        [
            new("AAA", "OLD", new DateOnly(2025, 1, 1), new DateOnly(2025, 2, 10), null, "r"),
            new("AAA", "OLDER", null, new DateOnly(2024, 12, 31), "Older Works Inc", "r"),
            new("BBB", null, null, null, null, "r"),
        ];

        var (a, b) = (new DateOnly(2024, 12, 15), new DateOnly(2025, 1, 14));

        Assert.Equal([("OLDER", a, new DateOnly(2024, 12, 31)), ("OLD", new DateOnly(2025, 1, 1), b), ("AAA", a, b)], StudyTickers.Of(looked, "AAA", a, b));
        Assert.Equal([("AAA", "Acme Works Inc"), ("OLDER", "Older Works Inc"), ("OLD", "Acme Works Inc")], StudyTickers.NamesOf(looked, "AAA", "Acme Works Inc", a, b));

        // Its last day under the earlier one is read under it, and nothing after that day is.
        Assert.Equal([("OLD", new DateOnly(2025, 2, 10), new DateOnly(2025, 2, 10)), ("AAA", new DateOnly(2025, 2, 10), new DateOnly(2025, 3, 1))], StudyTickers.Of(looked, "AAA", new DateOnly(2025, 2, 10), new DateOnly(2025, 3, 1)));
        Assert.Equal([("AAA", new DateOnly(2025, 2, 11), new DateOnly(2025, 3, 1))], StudyTickers.Of(looked, "AAA", new DateOnly(2025, 2, 11), new DateOnly(2025, 3, 1)));
        Assert.Equal([("OLDER", a, new DateOnly(2024, 12, 31)), ("AAA", a, new DateOnly(2024, 12, 31))], StudyTickers.Of(looked, "AAA", a, new DateOnly(2024, 12, 31)));
        Assert.Equal([("OLDER", a, new DateOnly(2024, 12, 31)), ("OLD", new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 1)), ("AAA", a, new DateOnly(2025, 1, 1))], StudyTickers.Of(looked, "AAA", a, new DateOnly(2025, 1, 1)));
        Assert.Equal([("BBB", a, b)], StudyTickers.Of(looked, "BBB", a, b));

        // A story naming the company by its earlier name alone is its own, and one of another company's is not.
        var (bought, open) = (new DateOnly(2025, 1, 14), new DateTimeOffset(2025, 1, 14, 14, 30, 0, TimeSpan.Zero));
        NewsArticle[] found = [StudyArticle("2025-01-13T12:00:00+00:00", "Older Works sells more"), StudyArticle("2025-01-12T12:00:00+00:00", "Another sells more")];

        Assert.Equal(["Older Works sells more"], StudyStories.Own(found, StudyTickers.NamesOf(looked, "AAA", "Acme Works Inc", a, b), new MemberNames([("AAA", "Acme Works Inc")]), bought, open).Select(story => story.Title));

        // Of one day's the story whose title gives the earlier name comes before a later one that gives it in its text alone.
        Assert.Equal(
            ["Older Works sells more"],
            StudyStories.Own([.. found, StudyArticle("2025-01-13T15:00:00+00:00", "A maker looks up", text: "Older Works said so.")], StudyTickers.NamesOf(looked, "AAA", "Acme Works Inc", a, b), new MemberNames([("AAA", "Acme Works Inc")]), bought, open, most: 1).Select(story => story.Title));

        // A file of them is stored once a ticker, and one that says less than it has to is not taken at all.
        using var store = new TemporaryStore().Migrated();

        var clock = new CallClock(TestedAt);
        var study = StudyOver(store, new StockNews(new Dictionary<string, List<NewsArticle>>()), new StudyModel(StudyAnswersAll), clock: clock);

        var unread = Path.Combine(store.Root, "unread.json");

        await File.WriteAllTextAsync(unread, "AAA was OLD");
        Assert.Equal((false, $"news-study: '{unread}' is no list of tickers, each with where it was read and an earlier one with its last day, so none is stored."), await study.TickersAsync(unread));

        foreach (var wrong in new StudyTicker[][] { [looked[0], looked[1] with { Until = null }], [looked[0], looked[2] with { ReadFrom = " " }], [looked[2] with { Until = a }], [looked[2] with { Ticker = " " }] })
        {
            var file = await StudyTickersFileAsync(store, wrong);

            Assert.Equal((false, $"news-study: '{file}' is no list of tickers, each with where it was read and an earlier one with its last day, so none is stored."), await study.TickersAsync(file));
        }

        Assert.Equal((true, "news-study: 2 of the 2 tickers given are stored, 1 of them with an earlier one."), await study.TickersAsync(await StudyTickersFileAsync(store, looked[0], looked[2])));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal((true, "news-study: 1 of the 3 tickers given are stored, 1 of them with an earlier one."), await study.TickersAsync(await StudyTickersFileAsync(store, looked)));
        Assert.Equal(["AAA|OLD|2025-01-01|2025-02-10|null", "AAA|OLDER|null|2024-12-31|Older Works Inc", "BBB|null|null|null|null"], Query(store, "SELECT ticker, earlier, since, until, name FROM news_study_ticker ORDER BY ticker, earlier;"));
    }

    // Nasdaq's own news is what gives its ticker or its whole name: one that only says where another company's shares trade, or how the
    // exchange's own index did, is not.
    [Fact]
    public void AStoryOfACompanyListedOnAnExchangeIsNotTheExchangesOwn()
    {
        var (bought, open) = (new DateOnly(2025, 9, 2), new DateTimeOffset(2025, 9, 2, 13, 30, 0, TimeSpan.Zero));
        var members = new MemberNames([("NDAQ", "Nasdaq, Inc."), ("ACME", "Acme Works Inc")]);

        NewsArticle[] found =
        [
            StudyArticle("2025-09-01T12:00:00+00:00", "Nasdaq, Inc. buys a maker of software"),
            StudyArticle("2025-08-31T12:00:00+00:00", "Nasdaq (NDAQ) raises what it pays"),
            StudyArticle("2025-08-30T12:00:00+00:00", "OMS Energy reports its year", text: "OMS Energy Technologies Inc. (NASDAQ: OMSE) said so."),
            StudyArticle("2025-08-29T12:00:00+00:00", "Nasdaq slides as chip makers fall"),
            StudyArticle("2025-08-28T12:00:00+00:00", "WEBTOON joins the Nasdaq"),
            StudyArticle("2025-08-27T12:00:00+00:00", "An exchange looks up", text: "Nasdaq Inc said its listings grew."),
        ];

        Assert.Equal(
            ["Nasdaq, Inc. buys a maker of software", "Nasdaq (NDAQ) raises what it pays", "An exchange looks up"],
            StudyStories.Own(found, [("NDAQ", "Nasdaq, Inc.")], members, bought, open).OrderByDescending(story => story.Published).Select(story => story.Title));

        // A longer name of an exchange's company is its own, where the exchange's word alone is not.
        Assert.Equal(
            ["Cboe Global Markets sees more trades"],
            StudyStories.Own([StudyArticle("2025-08-28T12:00:00+00:00", "Cboe Global Markets sees more trades"), StudyArticle("2025-08-27T12:00:00+00:00", "Options trade late on Cboe")], [("CBOE", "Cboe Global Markets, Inc.")], new MemberNames([("CBOE", "Cboe Global Markets, Inc.")]), bought, open).Select(story => story.Title));

        // Any other company is still known by the name people call it.
        Assert.Single(StudyStories.Own([StudyArticle("2025-08-28T12:00:00+00:00", "Acme Works joins an index")], [("ACME", "Acme Works Inc")], members, bought, open));
    }
}
