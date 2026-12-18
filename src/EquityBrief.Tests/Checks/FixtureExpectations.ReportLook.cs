using System.Globalization;
using EquityBrief.Api.Passes;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Research;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: before a research pass decides KEYS's report is not due, it looks at KEYS's own news and filings
// since the report was written, from constructed fetches. A filing the look finds makes the report due and the pass
// writes; a fetch that fails reads could not tell and writes nothing; a look finding nothing new reads not rewritten with
// the time it checked. The report and its theme are dated 3 Sep, after the newest filing the store holds, 2 Sep, and before the night,
// 8 Sep, and the pass runs a week after the night, at 4:00 pm in New York.
// see: A research pass looks at a stock's own news and filings since its report before it decides the report is not due
public partial class FixtureExpectations
{
    static IClock AWeekOn => FixedClock.At(new DateTimeOffset(2026, 9, 15, 20, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

    static async Task<TemporaryStore> ReportOfThirdSeptemberAsync()
    {
        var store = await FixtureReplay.ResearchedAsync();

        // The report, every one of its sections, and the theme it is read under all accepted on 3 Sep, so nothing is due
        // from the stored figures.
        store.Execute("UPDATE research_section SET as_of = '2026-09-03', status = 'accepted' WHERE ticker = 'KEYS';");

        foreach (var section in ClaimRules.Sections.Where(section => section != ClaimRules.CycleSection))
        {
            store.Execute(
                "INSERT OR IGNORE INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) "
                + $"VALUES ('KEYS', '{section.Replace("'", "''", StringComparison.Ordinal)}', 1, '2026-09-03', 'model', 'accepted', 'Written.', '[]', NULL);");
        }

        store.Execute(
            "INSERT INTO theme_section (theme, section, version, as_of, model, status, prose, source_ids, reject_reason, industries) "
            + "VALUES ('Scientific & Technical Instruments', 'The industry cycle', 99, '2026-09-03', 'model', 'accepted', 'The cycle.', '[]', NULL, '[]');");

        Assert.Equal(["2026-09-02"], Query(store, "SELECT MAX(filing_date) FROM fundamentals WHERE ticker = 'KEYS';"));

        return store;
    }

    static NewsArticle OneArticle(DateOnly on) =>
        new(new DateTimeOffset(on.ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero), "Keysight ships a new analyser", "https://example.com/keys-" + on.ToString("yyyyMMdd", CultureInfo.InvariantCulture), "news", ["KEYS.US"], "Keysight ships a new analyser.");

    static IndexedFiling Quarterly(DateOnly filed) =>
        new("10-Q", "0001601046-26-000099", filed, null, [], "keys-10q.htm");

    [Fact]
    public async Task ALookFindingAFilingSinceTheReportMakesItDueAndThePassWrites()
    {
        using var store = await ReportOfThirdSeptemberAsync();

        var archive = new Files([Quarterly(new DateOnly(2026, 9, 5))]);
        var news = new Articles([OneArticle(new DateOnly(2026, 9, 4))]);
        var paid = new ScriptedModel("Keysight filed its quarterly report.");

        var pass = await FixtureReplay.Researcher(store, AWeekOn, paid: paid, localModel: new TwoDrafts("Keysight filed its quarterly report.", "Keysight filed its quarterly report."), archive: archive, news: news, search: new NoResults())
            .RunAsync("KEYS", "research-look-filing");

        // The stored figures alone found nothing due: the stored filing is older than the report.
        Assert.Equal(["KEYS as of 2026-09-08: stands, the research stands as written, the oldest section as of 2026-09-03"], Query(store, "SELECT detail FROM run_log WHERE run_id = 'research-look-filing' AND stage = 'staleness';"));

        // The look's filing of 5 Sep made the sections it postdates due, and the pass wrote.
        Assert.Equal(ResearchRunner.Written, pass.Outcome);
        Assert.Equal(ResearchState.Stale, pass.State);
        Assert.NotEmpty(pass.Warranted);
        Assert.True(paid.Requests > 0);
        Assert.True(archive.Requests >= 1 && news.Requests >= 1);
    }

    [Fact]
    public async Task ALookWhoseNewsFetchFailsCouldNotTellAndWritesNothing()
    {
        using var store = await ReportOfThirdSeptemberAsync();

        var sections = Query(store, "SELECT COUNT(*) FROM research_section;").Single();
        var paid = new RecordedResearchModelFeed(Folder(), Providers.ResearchModelFeedTests.Pinned());
        var local = new RecordedLocalModelFeed(Folder());

        var pass = await FixtureReplay.Researcher(store, AWeekOn, local: local, paid: paid, archive: new Files([Quarterly(new DateOnly(2026, 9, 2))]), news: new FailingNews())
            .RunAsync("KEYS", "research-look-failed");

        Assert.Equal((ReportLook.CouldNotTell, "could not tell: the news fetch for KEYS failed at 4:00 pm ET"), (pass.Outcome, pass.Reason));
        Assert.Empty(pass.Written);
        Assert.Equal(sections, Query(store, "SELECT COUNT(*) FROM research_section;").Single());
        Assert.Equal(0, paid.Requests + paid.Probes + local.Requests);
        Assert.Equal("0", Query(store, "SELECT COUNT(*) FROM run_log WHERE run_id = 'research-look-failed' AND stage LIKE 'research call:%';").Single());

        // It is no pass that ran, so the stock is judged again on the next run, and the stock's page still draws the pass
        // that wrote as its newest.
        Assert.False(await ResearchRunner.WrittenTodayAsync(store.DatabaseFile, AWeekOn, "KEYS"));
        Assert.Contains("\"outcome\":\"ok\"", await new ReadApi(store.DatabaseFile, AWeekOn).NewestPassAsync("KEYS"), StringComparison.Ordinal);

        // An archive answering with no filing is one the look cannot read either.
        var empty = await FixtureReplay.Researcher(store, AWeekOn, archive: new NoRelease(), news: new Articles([OneArticle(new DateOnly(2026, 9, 4))]))
            .RunAsync("KEYS", "research-look-no-filing");

        Assert.Equal((ReportLook.CouldNotTell, "could not tell: the filings fetch for KEYS failed at 4:00 pm ET"), (empty.Outcome, empty.Reason));

        // The queue draws the request it settled as not rewritten with the look's own line, not as refused.
        var row = new RequestRow("KEYS", AWeekOn.UtcNow, ResearchRequests.FromName, "paid", ResearchRequests.Refused, AWeekOn.UtcNow, "research-look-failed", RequestDrain.SettlementFor(pass.Outcome).Reason, null, pass.Outcome, pass.Reason);

        Assert.Equal((RequestWords.NotRewritten, "could not tell: the news fetch for KEYS failed at 4:00 pm ET"), RequestWords.Came(row));
    }

    [Fact]
    public async Task ALookFindingNothingNewReadsNotRewrittenWithTheTimeItChecked()
    {
        using var store = await ReportOfThirdSeptemberAsync();

        var paid = new RecordedResearchModelFeed(Folder(), Providers.ResearchModelFeedTests.Pinned());
        var archive = new Files([Quarterly(new DateOnly(2026, 9, 2))]);
        var news = new Articles([OneArticle(new DateOnly(2026, 9, 4))]);

        var pass = await FixtureReplay.Researcher(store, AWeekOn, paid: paid, archive: archive, news: news).RunAsync("KEYS", "research-look-nothing");

        Assert.Equal(
            (ResearchRunner.NotWarranted, "nothing new since its report of 3 Sep (no filing, earnings or news jump, checked 4:00 pm ET)"),
            (pass.Outcome, pass.Reason));
        Assert.Empty(pass.Written);
        Assert.Equal(0, paid.Requests + paid.Probes);
        Assert.Equal(
            [$"{ResearchRunner.NotWarranted}|{archive.Requests + news.Requests}"],
            Query(store, "SELECT outcome, network_requests FROM run_log WHERE run_id = 'research-look-nothing' AND stage = 'research';"));

        var row = new RequestRow("KEYS", AWeekOn.UtcNow, ResearchRequests.FromName, "paid", ResearchRequests.Refused, AWeekOn.UtcNow, "research-look-nothing", RequestDrain.SettlementFor(pass.Outcome).Reason, null, pass.Outcome, pass.Reason);

        Assert.Equal((RequestWords.NotRewritten, "nothing new since its report of 3 Sep (no filing, earnings or news jump, checked 4:00 pm ET)"), RequestWords.Came(row));
    }

    [Fact]
    public void ALooksArticlesAreCountedOnlyOnTheWeekdaysUpToTheNightThatTheNightHasNotCounted()
    {
        var night = new DateOnly(2026, 9, 8);
        IReadOnlyList<PulseSession> stored = [new(new DateOnly(2026, 9, 3), 2), new(new DateOnly(2026, 9, 4), 1)];

        // Thu 3 Sep counted by the night keeps its 2; Mon 7 Sep, which it did not count, takes the look's two; Sat 5 Sep
        // is no session; Wed 9 Sep is after the night.
        var looked = new ReportLooked(null, [new(2026, 9, 3), new(2026, 9, 3), new(2026, 9, 3), new(2026, 9, 5), new(2026, 9, 7), new(2026, 9, 7), new(2026, 9, 9)]);

        Assert.Equal(
            [new PulseSession(new DateOnly(2026, 9, 3), 2), new PulseSession(new DateOnly(2026, 9, 4), 1), new PulseSession(new DateOnly(2026, 9, 7), 2)],
            ReportLook.Pulse(stored, looked, night));

        // The newer of the stored filing and the look's, and the stored one where the look found none newer.
        Assert.Equal(new DateOnly(2026, 9, 5), ReportLook.NewestFiling(new DateOnly(2026, 9, 2), new ReportLooked(new DateOnly(2026, 9, 5), [])));
        Assert.Equal(new DateOnly(2026, 9, 2), ReportLook.NewestFiling(new DateOnly(2026, 9, 2), new ReportLooked(new DateOnly(2026, 8, 5), [])));
    }

    [Fact]
    public void TheQueuesWordsForAPassThatWroteNothingAreTheRunnersOwnReasonsPutPlainly()
    {
        Assert.Equal(ResearchRunner.RanToday, RequestWords.RanToday);
        Assert.Equal(ResearchRunner.RegeneratedToday, RequestWords.RegeneratedToday);
        Assert.Equal(ResearchRunner.NotOwnSection, RequestWords.NotOwnSection);
        Assert.Equal(ResearchRunner.NotWarranted, ReadApi.PassNotWarranted);

        RequestRow Settled(string? outcome, string? reason) =>
            new("SPGI", AWeekOn.UtcNow, ResearchRequests.FromNight, "paid", ResearchRequests.Refused, AWeekOn.UtcNow, "research-x", RequestDrain.SettlementFor(outcome).Reason, null, outcome, reason);

        Assert.Equal((RequestWords.NotRewritten, "nothing new since its report of 11 Dec (no filing, earnings or news jump)"), RequestWords.Came(Settled(ResearchRunner.NotWarranted, "the research stands as written, the oldest section as of 2026-12-11")));
        Assert.Equal((RequestWords.NotRewritten, "a pass for it already ran today"), RequestWords.Came(Settled(ResearchRunner.NotWarranted, ResearchRunner.RanToday)));

        // A pass that was stopped is still refused, in the words the drain stored.
        Assert.Equal((ResearchRequests.Refused, "the pass came to unavailable, and its own run says why"), RequestWords.Came(Settled(ResearchRunner.Unavailable, "the model did not answer")));
        Assert.Equal((ResearchRequests.Refused, "the pass came to paused, and its own run says why"), RequestWords.Came(Settled(ResearchRunner.Paused, "the cap")));
    }

    // An archive answering with the filings given and no release.
    sealed class Files(IReadOnlyList<IndexedFiling> periodic) : IFilingsArchiveFeed
    {
        public int Requests { get; private set; }

        public Task<ArchiveFilings> FilingsAsync(string ticker, string cik, CancellationToken cancellation = default)
        {
            Requests++;

            return Task.FromResult(new ArchiveFilings(ticker, cik, periodic, [], null, null, [], null, [], 0));
        }
    }

    // A news provider that refuses every ask.
    sealed class FailingNews : INameNewsFeed
    {
        public int Requests { get; private set; }

        public Task<IReadOnlyList<NewsArticle>> ArticlesAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellation = default)
        {
            Requests++;

            throw new ProviderRefusal("the provider answered 500", transient: true);
        }
    }
}
