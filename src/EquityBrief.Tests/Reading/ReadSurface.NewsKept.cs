using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.News;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface, the stories kept for good: every page that shows or counts a story drawn twice, over a store holding stories from
// before the days still read and over a copy with those taken out, and the same to the letter; and the Run page's one line on what
// is kept.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public partial class ReadSurface
{
    const string NewsSizeLine = "<p class=\"sb-news-size\"[^>]*>(.*?)</p>";

    // The evening of a night, some minutes on: each opening of the pages over one store is a run of its own by its instant.
    static IClock LaterOn(string night, int minutes) => FixedClock.At(OnTheEveningOf(night).UtcNow.AddMinutes(minutes), SessionZones.UnitedStates);

    // Each address's page over a store, the Run page's line on what is kept set aside, since that line alone counts every story.
    static async Task<IReadOnlyList<string>> PagesOver(TemporaryStore store, string night, int minutes, params string[] addresses)
    {
        using var host = new Host(store.Root, LaterOn(night, minutes));
        using var client = host.CreateClient();
        var pages = new List<string>();

        foreach (var address in addresses)
        {
            pages.Add(Regex.Replace(await Page(client, "/screens/" + address), NewsSizeLine, string.Empty));
        }

        return pages;
    }

    static async Task PagesAreTheSameWithoutTheOlderStories(TemporaryStore store, string night, params string[] addresses)
    {
        using var without = FixtureExpectations.WithoutItsOlderStories(store);

        var held = await PagesOver(store, night, 0, addresses);

        foreach (var (address, (page, same)) in addresses.Zip(held.Zip(await PagesOver(without, night, 0, addresses))))
        {
            var apart = page.Zip(same).TakeWhile(pair => pair.First == pair.Second).Count();

            Assert.True(page == same, $"{address} is drawn differently where older stories are stored: {page[Math.Max(0, apart - 200)..Math.Min(page.Length, apart + 200)]}");
        }
    }

    // The newest night is 8 September, so the days read begin on 8 August. AG, BS and CE each hold a story stored before them: of 6
    // August, inside the thirty days before the earlier night of 4 September; and stored on 7 August stamped inside the newest
    // night's own thirty.
    [Fact]
    public async Task AStocksPageAndTheListsAndHomeAreTheSameWithOlderStoriesStoredAsWithout()
    {
        using var store = NewsStore();

        foreach (var (ticker, id, published, stored, direction) in new (string, string, string, string, string?)[]
        {
            ("AG", "o1", "2026-08-06T12:00:00Z", "2026-08-06", "positive"), ("AG", "o2", "2026-08-20T09:00:00Z", "2026-08-07", "negative"),
            ("BS", "o3", "2026-08-07T12:00:00Z", "2026-08-07", "negative"), ("BS", "o4", "2026-08-21T12:00:00Z", "2026-08-07", "positive"),
            ("CE", "o5", "2026-08-06T12:00:00Z", "2026-08-06", null), ("CE", "o6", "2026-08-21T12:00:00Z", "2026-08-07", null),
        })
        {
            FixtureExpectations.StoryStored(store, ticker, id, ticker + " in the older story " + id, published, stored);

            if (direction is not null)
            {
                FixtureExpectations.StoryLabelled(store, ticker, id, direction, "2026-09-01T04:00:00Z");
            }
        }

        // The Run page first, since its table of page times draws how long each page opened before it took.
        string[] addresses =
        [
            $"run/{NewsNight}", "name/AG", $"name/AG/{NewsEarlier}", "name/BS", $"name/BS/{NewsEarlier}", "name/CE", $"name/CE/{NewsEarlier}",
            $"tonight/{NewsNight}?universe=500", $"tonight/{NewsEarlier}?universe=500", $"home/{NewsNight}?universe=500", $"home/{NewsEarlier}?universe=500",
            "universe?universe=500",
        ];

        await PagesAreTheSameWithoutTheOlderStories(store, NewsNight, addresses);

        // What the two stores' pages say alike, worked by hand: AG's seven of the newest night and three of the earlier one, and the
        // list's counts as the newest night's page counts them.
        var pages = await PagesOver(store, NewsNight, 1, "name/AG", $"name/AG/{NewsEarlier}", $"tonight/{NewsNight}?universe=500");

        Assert.Contains(" data-articles=\"7\" data-all=\"6\" data-positive=\"1\" data-negative=\"1\"", pages[0], StringComparison.Ordinal);
        Assert.Equal(["a5", "a6", "a0"], Regex.Matches(pages[1], "<li class=\"news-row\" data-article=\"([^\"]+)\"").Select(row => row.Groups[1].Value));
        Assert.Equal(
            ["AG|1|1", "BS|1|0"],
            Regex.Matches(pages[2], "<tr data-ticker=\"([A-Z]+)\"[^>]*>.*?<td class=\"news-counts\" data-positive=\"([^\"]+)\" data-negative=\"([^\"]+)\">", RegexOptions.Singleline)
                .Select(row => row.Groups[1].Value + "|" + row.Groups[2].Value + "|" + row.Groups[3].Value));
    }

    // M1's plan on the S&P 400's Plans of 2 October counts one good story of its thirty days, and not a bad one stored in August.
    [Fact]
    public async Task ThePlansNewsCountsAreTheSameWithOlderStoriesStoredAsWithout()
    {
        using var store = EachKindStore();

        FixtureExpectations.StoryStored(store, "M1", "s1", "Mid One reports", "2026-09-25T12:00:00Z", "2026-09-25");
        FixtureExpectations.StoryLabelled(store, "M1", "s1", "positive", "2026-09-26T04:00:00Z");
        FixtureExpectations.StoryStored(store, "M1", "o1", "Mid One in the older story", "2026-09-20T12:00:00Z", "2026-08-10");
        FixtureExpectations.StoryLabelled(store, "M1", "o1", "negative", "2026-09-21T04:00:00Z");

        var plans = $"tonight/{IndexNight}?universe=400";

        await PagesAreTheSameWithoutTheOlderStories(store, IndexNight, plans, $"home/{IndexNight}?universe=400", "name/M1", "chart/M1", "paper?universe=400");

        Assert.Equal(
            ["News, 30 days: 1 good, 0 bad", "News, 30 days: no label", "News, 30 days: no label"],
            Regex.Matches((await PagesOver(store, IndexNight, 1, plans)).Single(), "<span class=\"pp-news\"[^>]*>([^<]*)</span>").Select(line => line.Groups[1].Value));
    }

    // The Run page says what every story and label kept comes to, the older ones among them: as the newest night that counted the
    // news stated it on its row, measured off the stories where none has, and nothing at all where no story is stored.
    [Fact]
    public async Task TheRunPageSaysInOneLineWhatTheNewsKeptComesTo()
    {
        static async Task<string[]> LinesOf(TemporaryStore store, int minutes)
        {
            using var host = new Host(store.Root, LaterOn(NewsNight, minutes), asSent: true);
            using var client = host.CreateClient();

            return [.. Regex.Matches(await Page(client, "/screens/run"), NewsSizeLine).Select(line => line.Value)];
        }

        using var store = NewsStore();

        FixtureExpectations.StoryStored(store, "AG", "o1", "AG in the spring", "2026-04-07T12:00:00Z", "2026-04-07");

        // NewsStore's ten stories and eight labels, and the one of April.
        var measured = Assert.Single(await LinesOf(store, 0));

        Assert.Contains(" data-since=\"2026-04-07\" data-stories=\"11\" data-labels=\"8\" ", measured, StringComparison.Ordinal);
        Assert.EndsWith(">News kept since 7 Apr 2026: 11 stories, under 0.1 GB.</p>", measured, StringComparison.Ordinal);

        void Stated(string runId, NewsSize size) => store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            $"('{runId}', 'news-pulse', '2026-09-08T22:10:00Z', '2026-09-08T22:10:01Z', 'ok', 0, 0, 1, '0', '12 article(s) over 1 page(s), 3 member(s), 2 with news, 0 dropped, 4 article(s) stored for members; {size.Row}');");

        Stated("night-before", new NewsSize(new(2026, 4, 7), new(2026, 9, 7), 20_000, 90_000_000, 19_000, 4_000_000));
        Stated("night-newest", new NewsSize(new(2026, 4, 7), new(2026, 9, 8), 24_541, 109_512_000, 23_336, 5_731_000));

        Assert.Equal(
            ["<p class=\"sb-news-size\" data-since=\"2026-04-07\" data-stories=\"24541\" data-labels=\"23336\" data-bytes=\"115243000\">News kept since 7 Apr 2026: 24,541 stories, 0.1 GB.</p>"],
            await LinesOf(store, 1));

        using var empty = new TemporaryStore().Migrated();

        Evening(empty, NewsNight, filter: true, [new Member("AG", Passed: true, Rank: 1)]);
        Assert.Empty(await LinesOf(empty, 0));
    }
}
