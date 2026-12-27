using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Shortlist;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the Run page's trades, freshness, research and checklist regions: each projection worked by
// hand over constructed rows and each region read back off the rendered page over a constructed store.
// see: A night's state is read off its own run log rows and its tries, and the pages that state it read that one state
// see: Every trade the live list recommended is shown, and their share waits for the minimum the reason records wait for
public partial class ReadSurface
{
    // The claims the 12.3 correction drawing the Run page's trades, freshness, research and checklist adds, which
    // this check reaches and the phase's pair names. Declared before the reach that takes them in.
    internal static readonly string[] RunMiddleClaims =
    [
        CheckReach.Key("15.10 Run", "How the list's trades are going, the live list's trades still open and those that reached the target or were stopped out or ran out of time"),
        CheckReach.Key("15.10 Run", "How the list's trades are going, a ring of the trades decided against the minimum a share waits on"),
        CheckReach.Key("15.10 Run", "How the list's trades are going, the share and the break-even and the average result together once both minimums are met as Past picks draws them"),
        CheckReach.Key("15.10 Run", "How the list's trades are going, a link opening Past picks"),
        CheckReach.Key("15.10 Run", "Is the list finding new stocks, a bar for each of the last twenty evenings split into the names new that evening and those the evening before also listed"),
        CheckReach.Key("15.10 Run", "Is the list finding new stocks, the night's split in words"),
        CheckReach.Key("15.10 Run", "Research and spend, the month's spend against the month cap"),
        CheckReach.Key("15.10 Run", "Research and spend, the reports the paid model wrote on each of the last seven nights"),
        CheckReach.Key("15.10 Run", "Research and spend, the reports written over those nights"),
        CheckReach.Key("15.10 Run", "Anything to worry about, a checklist of plain items each turning red with its reason where it fails"),
        CheckReach.Key("15.10 Run", "Anything to worry about, every stock holding the night's prices and every step of the night finished"),
        CheckReach.Key("15.10 Run", "Anything to worry about, no research document refused and no section fallen back"),
        CheckReach.Key("15.10 Run", "Anything to worry about, every company awaiting a quarter asked on schedule"),
        CheckReach.Key("15.10 Run", "Anything to worry about, the four harness counts beneath"),
        CheckReach.Key("15.5 The mark vocabulary", "Trades ring"),
        CheckReach.Key("15.5 The mark vocabulary", "Freshness bars"),
        CheckReach.Key("15.5 The mark vocabulary", "Research bars"),
        CheckReach.Key("15.5 The mark vocabulary", "Checklist"),
    ];

    // The claims the 12.6 correction bringing the model profiles adds to what this check reaches: the checklist's
    // items for a profile near its retirement date and a report costing more than section 17 names with the two
    // rows of section 17 they read, and the half of section 18's row about a key the secrets file does not hold
    // that the run page draws. Declared before the reach that takes them in.
    internal static readonly string[] ProfileSurfaceClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "Paid model retirement warning"),
        CheckReach.Key(Scope.LimitsTable, "A report named for its cost"),
        CheckReach.Key("15.10 Run", "Anything to worry about, no paid model a job uses within thirty days of its retirement date, and where one is its profile named with its job and date"),
        CheckReach.Key("15.10 Run", "Anything to worry about, no report whose pass ran on the night's session costing more than section 17 names, and where one did its stock named with its cost"),
        CheckReach.Key(Scope.FailureTable, "A paid job's profile names a key the secrets file does not hold, the run page's stages that failed name the pass in the line's own words"),
    ];

    static ListingRow Listing(string ticker, string session, bool listed, string rule) =>
        new(ticker, DateOnly.ParseExact(session, "yyyy-MM-dd", CultureInfo.InvariantCulture), "[]", listed ? 1 : 0, "{}", Listed: listed, Rule: rule);

    // Four evenings, the first listed by the reasons: A and B on it; the filter's first night lists A and C, so
    // one new and one also on the evening before; the next lists C, D and E, two new and one repeated; the last
    // lists nobody. The evening before the first filter night is read for what it listed and is not drawn.
    [Fact]
    public void TheFreshnessBarsSplitEachEveningIntoNewAndRepeatedByTheRuleThatListedIt()
    {
        ListingRow[] listings =
        [
            Listing("A", "2026-09-23", true, ListRules.Reasons), Listing("B", "2026-09-23", true, ListRules.Reasons), Listing("C", "2026-09-23", false, ListRules.Reasons),
            Listing("A", "2026-09-24", true, ListRules.Filter), Listing("C", "2026-09-24", true, ListRules.Filter), Listing("B", "2026-09-24", false, ListRules.Filter),
            Listing("C", "2026-09-25", true, ListRules.Filter), Listing("D", "2026-09-25", true, ListRules.Filter), Listing("E", "2026-09-25", true, ListRules.Filter),
            Listing("A", "2026-09-28", false, ListRules.Filter),
        ];

        var fresh = RunScreen.Freshness(listings, new DateOnly(2026, 9, 28), new DateOnly(2026, 9, 24));

        Assert.Equal(
            [("2026-09-24", 2, 1, 1), ("2026-09-25", 3, 1, 2), ("2026-09-28", 0, 0, 0)],
            fresh.Select(evening => (evening.Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), evening.Listed, evening.Repeated, evening.New)));

        var marks = new MarkRenderer();
        var drawn = WebUtility.HtmlDecode(marks.FreshBars(fresh, new DateOnly(2026, 9, 25)));

        Assert.Contains("<g data-session=\"2026-09-25\" data-listed=\"3\" data-new=\"2\" data-repeated=\"1\">", drawn, StringComparison.Ordinal);
        Assert.Contains("On this night: 2 new and 1 also on the list the evening before. Over these 3 evening(s), 60% of the names listed were new.", drawn, StringComparison.Ordinal);
        Assert.Contains("no evening of the list is stored up to this night", marks.FreshBars([], new DateOnly(2026, 9, 25)), StringComparison.Ordinal);
        Assert.Equal(20, RunScreen.FreshEvenings);
    }

    // Two nights: on the first, two research passes each made a paid call that answered, a third's call was
    // refused and a by-hand command's row is no pass, and the queue an earlier night ran completed four of six;
    // on the second, one pass and a queue that failed. A queue's row counts for nothing and draws nothing.
    [Fact]
    public void TheResearchRegionCountsThePaidPassesOfEachNightAndNoQueuesDrafts()
    {
        (DateOnly, IReadOnlyList<RunStageRow>)[] week =
        [
            (new DateOnly(2026, 9, 24),
            [
                LogRow("research-20260925T010000Z-KEYS", "research call: The risks", "2026-09-25T01:00:00Z", "2026-09-25T01:01:00Z", spend: "0.01"),
                LogRow("research-20260925T010000Z-KEYS", "research call: The two cases", "2026-09-25T01:01:00Z", "2026-09-25T01:02:00Z", spend: "0.01"),
                LogRow("research-20260925T020000Z-MSFT", "research call: The risks", "2026-09-25T02:00:00Z", "2026-09-25T02:01:00Z", spend: "0.01"),
                LogRow("research-20260925T030000Z-AAPL", "research call: The risks", "2026-09-25T03:00:00Z", "2026-09-25T03:01:00Z", "paused"),
                LogRow("shape-20260925T030000Z", "shape", "2026-09-25T03:00:00Z", "2026-09-25T03:01:00Z", "accepted"),
                LogRow(NightRun, RunScreen.QueueStage, "2026-09-24T23:41:00Z", "2026-09-25T00:20:00Z", detail: "4 of 6 queued pass(es) completed, 2 left for the next night"),
            ]),
            (new DateOnly(2026, 9, 25),
            [
                LogRow("research-20260926T010000Z-HUM", "research call: The risks", "2026-09-26T01:00:00Z", "2026-09-26T01:01:00Z", spend: "0.02"),
                LogRow(NightRun, RunScreen.QueueStage, "2026-09-25T23:41:00Z", "2026-09-26T00:20:00Z", "failed", detail: "step 'queue' failed: SQLite Error 5: 'database is locked'."),
            ]),
        ];

        var research = RunScreen.Research(week);

        Assert.Equal([2, 1], research.Select(night => night.PaidPasses));

        var drawn = WebUtility.HtmlDecode(new MarkRenderer().ResearchRegion(new ResearchPicture(new NightSpend(0.02m, 0.26m, 10m, 50m), research)));

        Assert.Contains("<b>$0.26</b> spent this month, of the $50.00 month cap", drawn, StringComparison.Ordinal);
        Assert.Contains("<g data-session=\"2026-09-24\" data-paid=\"2\">", drawn, StringComparison.Ordinal);
        Assert.Contains("<div class=\"tile\" data-figure=\"paid reports\"><b>3</b>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("drafts", drawn, StringComparison.Ordinal);
    }

    // Each item held, failed with its reason, or not read. Whether every step finished is the night's own state,
    // so a by-hand command that failed that day is none of it, and a night finished with its queue failing after
    // the close is not finished whole; the quarters are read off the night's own step.
    [Fact]
    public void TheChecklistTurnsRedWithItsReasonAndReadsTheNightsOwnState()
    {
        var finished = RunScreen.Night(
            [.. FinishedNight.Where(row => row.Stage != RunScreen.QueueStage), LogRow("shape-20260910T235000Z", "shape", "2026-09-10T23:50:00Z", "2026-09-10T23:51:00Z", "refused")],
            TenthOfSeptember,
            DateTimeOffset.Parse("2026-09-11T01:00:00Z", CultureInfo.InvariantCulture),
            FifteenMinutes);

        string Quarters(string detail, string outcome = "ok") => detail + "|" + outcome;

        IReadOnlyList<WorryItem> Read(IReadOnlyList<string> stale, NightView night, int refused, int fellBack, string? quarters) =>
            RunScreen.Worries(
                stale,
                night,
                [.. Enumerable.Range(0, refused).Select(_ => new RefusedDocument("a quote page", "t", "u"))],
                [.. Enumerable.Range(0, fellBack).Select(_ => new LeftOutSection("KEYS", "The risks", "no figure matched"))],
                quarters is null ? [] : [LogRow(NightRun, "quarters", "2026-09-10T23:41:00Z", "2026-09-10T23:42:00Z", quarters.Split('|')[1], detail: quarters.Split('|')[0])]);

        var held = Read([], finished, 0, 0, Quarters("3 of 3 member(s) due asked: 3 reporting, 0 waiting, 0 joining, 0 filled; 3 stored, 0 not yet posted, 0 returning nothing, 0 refused; 36 quarter row(s), 33 weighted call(s); 0 member(s) of the fill still owed"));

        Assert.Equal(8, held.Count);
        Assert.All(held, item => Assert.Equal((WorryItem.Held, (string?)null), (item.State, item.Why)));

        var failed = Read(["P", "TAP"], RunScreen.Night(FinishedNight, TenthOfSeptember, DateTimeOffset.Parse("2026-09-11T01:00:00Z", CultureInfo.InvariantCulture), FifteenMinutes), 1, 1, Quarters("3 of 3 member(s) due asked: 3 reporting, 0 waiting, 0 joining, 0 filled; 1 stored, 0 not yet posted, 0 returning nothing, 2 refused; 12 quarter row(s), 33 weighted call(s); 0 member(s) of the fill still owed"));

        Assert.Equal(
            [
                "2 carry an earlier session's bars: P, TAP",
                "after the close, overnight queue failed: database is locked",
                "1 refused by admissibility",
                "1 fell back: KEYS The risks",
                "2 ask(s) refused",
            ],
            failed.Take(5).Select(item => item.Why));
        Assert.All(failed.Take(5), item => Assert.Equal(WorryItem.Failed, item.State));

        Assert.Equal("1 left at the step's limit", Read([], finished, 0, 0, Quarters("4 of 5 member(s) due asked: 4 reporting, 0 waiting, 0 joining, 0 filled; 4 stored, 0 not yet posted, 0 returning nothing, 0 refused; 48 quarter row(s), 44 weighted call(s); 0 member(s) of the fill still owed; 1 left at the step's limit"))[4].Why);
        Assert.Equal((WorryItem.NotRead, "the night ran no quarters step"), (Read([], finished, 0, 0, null)[4].State, Read([], finished, 0, 0, null)[4].Why));

        var drawn = WebUtility.HtmlDecode(new MarkRenderer().WorryRegion(failed, new HarnessCounts(665, 0, 0, 0)));

        Assert.Contains("<li data-item=\"Every stock has the night's prices\" data-state=\"failed\">", drawn, StringComparison.Ordinal);
        Assert.Contains(": <b class=\"worry-why\">2 carry an earlier session's bars: P, TAP</b>", drawn, StringComparison.Ordinal);
        Assert.Contains("<div class=\"tile\" data-count=\"passed\"><b>665</b>", drawn, StringComparison.Ordinal);
    }

    // A pass the research job's profile could not be used for is a stage that failed, and its line is
    // the pass's own reason rather than the record it was written in; a stage whose detail carries no
    // reason keeps its detail as written.
    [Fact]
    public void AFailedStageWhoseRecordCarriesAReasonIsDrawnInThatReasonsWords()
    {
        const string Said = "The Research job uses the profile 'claude-sonnet', whose key 'Claude' the secrets file does not hold.";

        var failed = RunScreen.Failed(
        [
            new StageRow("research", DateTimeOffset.Parse("2026-09-29T04:00:01Z", CultureInfo.InvariantCulture), 0, 0, 0, 0, "0", "unconfigured", $"{{\"ticker\":\"MDT\",\"outcome\":\"unconfigured\",\"reason\":\"{Said.Replace("'", "\\u0027", StringComparison.Ordinal)}\"}}"),
            new StageRow("fetch", DateTimeOffset.Parse("2026-09-28T23:30:05Z", CultureInfo.InvariantCulture), 30, 0, 0, 3, "0", "stopped", "the day's file carried none of the index"),
            new StageRow("research", DateTimeOffset.Parse("2026-09-29T04:10:00Z", CultureInfo.InvariantCulture), 0, 0, 0, 0, "0", "paused", "{\"ticker\":\"KO\",\"reason\":null}"),
        ]);

        Assert.Equal([Said, "the day's file carried none of the index", "{\"ticker\":\"KO\",\"reason\":null}"], failed.Select(stage => stage.Detail));

        var drawn = WebUtility.HtmlDecode(new MarkRenderer().FailedStages(failed));

        Assert.Contains($"A report's documents: unconfigured \u00b7 {Said}</p>", drawn, StringComparison.Ordinal);
    }

    // A profile a job uses is named from thirty days before the date its provider publishes for
    // retiring it, with the job and the date, and not the day before that; a profile whose provider
    // publishes none is never named. A report whose pass on the night's session cost more than two
    // dollars is named with its cost, and one costing two dollars exactly is not.
    [Fact]
    public void TheChecklistNamesAProfileNearItsRetirementAndAReportCostingMoreThanTwoDollars()
    {
        var night = RunScreen.Night(
            [.. FinishedNight.Where(row => row.Stage != RunScreen.QueueStage)],
            TenthOfSeptember,
            DateTimeOffset.Parse("2026-09-11T01:00:00Z", CultureInfo.InvariantCulture),
            FifteenMinutes);

        static ModelProfile Profile(string name, DateOnly? retires) =>
            new("Research", name, "anthropic", "a-model", null, retires, new DateOnly(2026, 9, 29));

        static RunStageRow Call(string ticker, string spend) =>
            LogRow($"research-20260911T001000Z-{ticker}", "research call: The two cases", "2026-09-11T00:10:00Z", "2026-09-11T00:11:00Z", spend: spend);

        IReadOnlyList<WorryItem> Read(IReadOnlyList<ModelProfile> profiles, params RunStageRow[] calls) =>
            RunScreen.Worries([], night, [], [], calls, profiles);

        // 2026-10-10 is thirty days after the night of 2026-09-10, and 2026-10-11 thirty-one.
        var named = Read([Profile("soon", new DateOnly(2026, 10, 10)), Profile("later", new DateOnly(2026, 10, 11)), Profile("never", null)])[5];

        Assert.Equal(WorryItem.Failed, named.State);
        Assert.Equal("soon, used by the research job, may be retired from 2026-10-10, as its provider stated on 2026-09-29", named.Why);
        Assert.Equal((WorryItem.Held, (string?)null), (Read([Profile("later", new DateOnly(2026, 10, 11))])[5].State, Read([Profile("later", new DateOnly(2026, 10, 11))])[5].Why));

        // A pass's calls are summed: 1.50 and 0.51 come to 2.01, and 1.50 and 0.50 to 2.00 exactly.
        var dear = Read([], Call("MDT", "1.50"), Call("MDT", "0.51"), Call("KO", "1.50"), Call("KO", "0.50"))[6];

        Assert.Equal("No report cost more than $2.00", dear.Item);
        Assert.Equal((WorryItem.Failed, "MDT's report cost $2.01"), (dear.State, dear.Why));
        Assert.Equal(WorryItem.Held, Read([], Call("KO", "1.50"), Call("KO", "0.50"))[6].State);
    }

    // The pullback's trades in one line: how many were bought, are open and are closed, each marked for the night's check, how many of its
    // picks have reached a take-profit or a stop against the count a share waits on, and no share; linking Paper trading's Accounts.
    [Fact]
    public void TheTradesLineCountsTheListsTradesAndLinksTheirTradeLog()
    {
        var line = WebUtility.HtmlDecode(new MarkRenderer().TradesLine(new PicksSummary(300, 70, 10, 140, 120, 30, 0, 260, 64, 250, 60, 53.8, 41.2, 0.21), "#/paper/accounts"));

        Assert.Equal(
            "<p class=\"run-trades\" data-listed=\"300\" data-open=\"10\" data-decided=\"260\" data-needed=\"250\" data-to-buy=\"0\">The pullback's trades under the settings running now, part of the system's trades: "
            + "<span data-same=\"GSPC pullback trades\">300 bought</span>, <span data-same=\"GSPC pullback open\">10 still open</span>, <span data-same=\"GSPC pullback closed\">290 closed</span>. "
            + "260 of its picks, bought or not, have reached a take-profit or a stop, of the 250 a share waits on. Every rule's trades, open and closed, are on <a href=\"#/paper/accounts\">Paper trading's Accounts</a>.</p>",
            line);
        Assert.DoesNotContain("53.8", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRunPageDrawsTheTradesTheFreshnessTheResearchAndTheChecklistAboveTheDetail()
    {
        using var store = RunTopStore();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run/2026-09-10"));
        var detail = page.IndexOf("<section class=\"run-detail\">", StringComparison.Ordinal);

        foreach (var card in new[] { "worry-picture", "fresh-picture" })
        {
            var at = page.IndexOf($"data-card=\"{card}\"", StringComparison.Ordinal);

            Assert.True(at > 0 && at < detail, $"The run page draws no {card} above the detail.");
        }

        // The research stands in the board under the off-peak run's row, or the night's where the scheduler was not read.
        // see: The Run page shows its board alone and each section opens in place under the row it belongs to
        var research = page.IndexOf("data-card=\"research-picture\"", StringComparison.Ordinal);
        var row = page.LastIndexOf("<details class=\"sb-row", research, StringComparison.Ordinal);

        Assert.True(research > 0 && row > 0, "The run page draws no research in its board.");
        Assert.Contains(System.Text.RegularExpressions.Regex.Match(page[row..], "data-status-row=\"([a-z-]+)\"").Groups[1].Value, new[] { "task-equitybrief-offpeak", StatusScreen.NightKey });
        Assert.DoesNotContain("data-heading=\"research\"", page, StringComparison.Ordinal);

        // The trades are one line above the detail, and the checklist stands under its heading, Health first.
        Assert.True(page.IndexOf("<p class=\"run-trades\" data-listed=\"1\"", StringComparison.Ordinal) is var trades && trades > 0 && trades < detail);
        Assert.DoesNotContain("trades-picture", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("data-heading=\"health\"", StringComparison.Ordinal) is var health && health > 0 && health < page.IndexOf("data-card=\"worry-picture\"", StringComparison.Ordinal));
        Assert.Matches("<li data-item=\"Every step of the night finished\" data-state=\"failed\">.*?after the close, overnight queue failed: database is locked", page);
        Assert.Contains("<li data-item=\"Every company awaiting a new quarter was asked on schedule\" data-state=\"not read\">", page, StringComparison.Ordinal);
    }
}
