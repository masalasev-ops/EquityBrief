using EquityBrief.Core.News;
using EquityBrief.Data;

namespace EquityBrief.Api.Reading;

// What the stored stories and their labels come to, for the Run page's line: as the newest night that counted the news stated it on
// its row of the run log, and measured off the stories where no night has stated it yet.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public sealed partial class ReadApi
{
    const string NewsCountedStage = "news-pulse";

    public async Task<NewsSize?> NewsSizeAsync() =>
        (await KeptAsync("news-size", async () =>
        {
            await using var connection = Open();

            return await StoriesRead.StatedAsync(connection, NewsCountedStage) is { } stated ? new NewsSize[] { stated }
                : await StoriesRead.MeasuredAsync(connection) is { } measured ? [measured]
                : [];
        })).FirstOrDefault();
}
