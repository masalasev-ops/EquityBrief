using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the report page's corrections the operator ruled on 2026-10-27: each a general rule over every name's page,
// asserted here over the fixture's pages and constructed rows.
public partial class ReadSurface
{
    // A section a local model wrote is named local and one the paid model wrote paid, each by the profile the settings name
    // for its model, and the news labels and the release's reading by the profile their own rows name.
    // see: Every report names the profile each of its jobs ran under and whether it is paid or local, read off the job's own row
    [Fact]
    public async Task EveryReportNamesTheModelEachJobRanOnAndWhetherItIsPaidOrLocal()
    {
        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];

        store.Execute(
            "INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES " +
            $"('{name}', 'What the company sells', 1, '{night}', 'qwen/qwen3.5-9b', 'accepted', 'A sentence.', '[]', NULL), " +
            $"('{name}', 'The dated calendar items', 1, '{night}', 'deepseek-flash', 'accepted', 'Another sentence.', '[]', NULL);");
        store.Execute(
            "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
            "('research-probe', 'research call: The dated calendar items', '2026-09-05T04:00:00Z', '2026-09-05T04:01:00Z', 'ok', 0, 1, 1, '0.006', '{\"section\":\"The dated calendar items\",\"model\":\"deepseek-flash\"}');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/{name}"));

        Assert.Contains("<tr data-job=\"What the company sells\" data-lane=\"local\" data-profile=\"qwen-3.5\"><td>What the company sells</td><td>the local model, profile qwen-3.5</td><td>qwen/qwen3.5-9b</td>", page, StringComparison.Ordinal);
        Assert.Contains("<tr data-job=\"The dated calendar items\" data-lane=\"paid\" data-profile=\"deepseek\"><td>The dated calendar items</td><td>the paid model, profile deepseek</td><td>deepseek-flash</td>", page, StringComparison.Ordinal);

        // The rule over constructed views: a label's own profile names its lane, the release's reader is the local run's,
        // and stories no label stands for are named as such.
        var paid = new HashSet<string>(StringComparer.Ordinal) { "deepseek-flash" };
        JobProfile[] profiles = [new("deepseek", "deepseek-flash", false), new("gemma-4", "google/gemma-4-26b-a4b-qat", true)];
        var news = new NewsView(name, new DateOnly(2026, 9, 4), [], 79, 3, 2, 15, 0, 59, "deepseek-flash", "deepseek", null, null);
        var release = new ReleaseReadingView(new DateOnly(2026, 9, 1), new EquityBrief.Core.Releases.ReleaseAnswer("better", "raised", "confident", "not stated"), 5, "google/gemma-4-26b-a4b-qat");
        var jobs = MarkRenderer.ModelJobs([], news, release, profiles, paid);

        Assert.Equal(
            [("News labels", true, "labelled 20 of the 79 stories the page draws", "deepseek"), ("The newest results release's reading", false, "read the release accepted 2026-09-01", "gemma-4")],
            jobs.Select(job => (job.Job, job.Paid, job.Detail, job.Profile)));
        Assert.Contains("data-lane=\"none\" data-profile=\"none\"><td>News labels</td><td>no model</td>", MarkRenderer.ModelJobsTable(MarkRenderer.ModelJobs([], news with { Model = null, Unlabelled = 79 }, null, profiles, paid)), StringComparison.Ordinal);
    }

    // A story the feed tagged a member with is the member's only where its title or its opening names the company by its
    // name or by its ticker beside an American exchange or a ticker's own marks, and a listing on another exchange is never
    // the member's: ROP's Roche stories, tagged with Roche's own listing under the same three letters, are none of Roper's,
    // and nor does a story naming Roper only further in, as the parent of a business, a fund's holding or a peer, name it at all.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    [Fact]
    public void AStoryNamesACompanyOnlyInItsTitleOrItsOpeningAndByItsNameOrItsAmericanListing()
    {
        const string Roper = "Roper Technologies Inc";

        Assert.Equal(["Roper Technologies", "Roper"], EquityBrief.Core.News.StoryMatch.NameKeys(Roper));
        Assert.Equal(["AMERICAN FINANCIAL"], EquityBrief.Core.News.StoryMatch.NameKeys("AMERICAN FINANCIAL GROUP"));
        Assert.Equal(["General Mills"], EquityBrief.Core.News.StoryMatch.NameKeys("General Mills Inc"));
        Assert.Equal(["Amazon"], EquityBrief.Core.News.StoryMatch.NameKeys("Amazon.com Inc"));

        // Roper by its name, its ticker in brackets, after its exchange or with the American mark.
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Roper Technologies raises its guidance", string.Empty, "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Earnings before the open", "Results from Acme (ROP) and others.", "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Software results", "(Nasdaq: ROP) reported", "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Software results", "Shares of ROP.US rose", "ROP", Roper));

        // Roche, under its Swiss listing of the same letters, and a story naming neither, are not Roper's.
        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("What Could Roche Holding (SWX:ROP) Gain From FDA Priority Review In MS?", "Roche said.", "ROP", Roper));
        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("Roche keeps 2026 outlook as Q3 sales rise", "Basel. Roche Holding AG said on Thursday.", "ROP", Roper));
        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("Biomarkers Market Forecasts Growth", "Profiling Roche, Abbott and Siemens.", "ROP", Roper));
        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("Shares on the Swiss exchange", "ROP.SW closed lower.", "ROP", Roper));

        // A ticker standing in a bracketed listing that names another exchange is that exchange's, Roche's dateline among
        // them, and one beside an American exchange in the same story is still the member's.
        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("Roche receives CE Mark", "Basel, 27 October 2026 - Roche (SIX: RO, ROP; OTCQX: RHHBY) announced today a new analyser.", "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Software results", "(TSX: ROPX) and (NYSE: ROP) reported.", "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Software results", "Shares rose (TICKER: ROP) after the call.", "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Software results", "Shares rose (NYSEARCA: ROP) after the call.", "ROP", Roper));

        // The company named only past the story's opening, as DAT's freight story names its parent in its closing lines,
        // is not the member's story; named in its title or its opening, it is.
        var further = new string('x', EquityBrief.Core.News.StoryMatch.Opening) + " Founded in 1978, DAT is a business unit of Roper Technologies (Nasdaq: ROP).";

        Assert.False(EquityBrief.Core.News.StoryMatch.IsAbout("DAT: Truckload rates rise in September", "Spot rates rose. " + further, "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Roper's DAT: Truckload rates rise", "Spot rates rose. " + further, "ROP", Roper));
        Assert.True(EquityBrief.Core.News.StoryMatch.IsAbout("Truckload rates rise", "Roper Technologies' freight unit said rates rose. " + further, "ROP", Roper));

        // A listing the feed tags on another exchange is dropped as the payload is read, and the American one kept bare.
        Assert.True(EquityBrief.Core.News.StoryMatch.American("ROP.US"));
        Assert.True(EquityBrief.Core.News.StoryMatch.American("ROP"));
        Assert.False(EquityBrief.Core.News.StoryMatch.American("ROP.SW"));
        var read = EquityBrief.Core.Providers.RecordedNewsFeed.Parse("[{\"date\":\"2026-10-22T12:00:00+00:00\",\"title\":\"t\",\"link\":\"https://example.com/a\",\"content\":\"c\",\"symbols\":[\"ROP.US\",\"ROP.SW\",\"RHHBY.F\"]}]")[0];

        Assert.Equal(["ROP"], read.American!);
        Assert.Equal(["ROP", "RHHBY"], read.Symbols);
        Assert.Equal(["ROP"], EquityBrief.Core.Providers.NewsAttribution.ByName([read]).Keys);
        Assert.Empty(EquityBrief.Core.Providers.NewsAttribution.ByName([read with { American = [] }]));

        // Whose news a story is that names the company nowhere is settled by no word of it, so the model is asked, with a company on file
        // or without; one that gives the letters as another exchange's is another's by its words.
        Assert.All(new[] { null, Roper }, company => Assert.Null(EquityBrief.Core.News.WhoseNews.Settled("Roche keeps 2026 outlook", string.Empty, "ROP", company, EquityBrief.Core.News.MemberNames.None)));
        Assert.Equal(
            new EquityBrief.Core.News.Whose(false, EquityBrief.Core.News.WhoseNews.OtherListing),
            EquityBrief.Core.News.WhoseNews.Settled("What Could Roche Holding (SWX:ROP) Gain?", string.Empty, "ROP", Roper, EquityBrief.Core.News.MemberNames.None));
    }

    // Why the trend rule read a range, in plain words from its three inputs: ROP's close and averages rose, and its newest
    // swing low stood below the one before it, which alone kept it out of an uptrend.
    // see: How the rules read it opens on the checks of the family that picked the stock, and every input that failed is named in plain words
    [Fact]
    public void TheTrendRulesReadingIsSaidInPlainWordsFromTheInputsItMissed()
    {
        var lows = new[] { new EquityBrief.Core.Report.SwingLow(new DateOnly(2026, 9, 29), 346.578m), new EquityBrief.Core.Report.SwingLow(new DateOnly(2026, 8, 13), 386.8467m) };

        Assert.Equal(
            "The trend rule reads an uptrend where the close is above its 50-day average, the 50-day is above the 200-day and the newest swing low is above the one before it. Here the newest swing low, 346.58 on 2026-09-29, is not above the one before it, 386.85 on 2026-08-13, so it reads a range.",
            EquityBrief.Core.Report.TrendWords.Why("range", 441.65m, 387.90, 362.86, lows));
        Assert.Null(EquityBrief.Core.Report.TrendWords.Why("uptrend", 441.65m, 387.90, 362.86, lows));
        Assert.EndsWith(
            "Here the close of 300.00 is not above its 50-day average of 387.90, the 50-day average of 387.90 is not above the 200-day's 390.00 and the newest swing low, 346.58 on 2026-09-29, is not above the one before it, 386.85 on 2026-08-13, so it reads a downtrend.",
            EquityBrief.Core.Report.TrendWords.Why("downtrend", 300m, 387.90, 390.00, lows),
            StringComparison.Ordinal);
        Assert.Contains("are not all stored", EquityBrief.Core.Report.TrendWords.Why("range", 441.65m, null, 362.86, lows), StringComparison.Ordinal);

        // A stock a setup family picked opens the rules on that family's own sentence and checks.
        var card = new DecisionCardView("GSPC", new DateOnly(2026, 10, 26), "drift", "ROP", "the drift rule", 441.65m, 406.46m, 529.64m,
            [new CardLineView(1, EquityBrief.Core.Cards.CardLines.TrendName, "tick", "drift: beat its estimate, the report of 2026-10-22 beat its estimate by 1.73%")], null);
        var picked = new MarkRenderer().PickedBy(card);

        Assert.StartsWith("<section class=\"picked-by\" data-family=\"drift\"><h4>Why the ", picked, StringComparison.Ordinal);
        Assert.Contains("Picked by the ", picked, StringComparison.Ordinal);
        Assert.Contains("<h5>Why it qualified</h5>", picked, StringComparison.Ordinal);
    }

    // Each concept holds one value worked at the stored close, and a provider's figure read back to the price it was struck
    // at is stale where that price stands more than the stated share from the close: ROP's figures, worked by hand. The
    // shares are the company's value of 45.3 billion over the close of 441.65; the provider's 35.5 billion over them is a
    // price of about 346, its forward 15.0 times the 24.38 a share it divided by is 365.70, and its 1.0% yield on the 3.64
    // rate is 364.00, each more than 3% from the close.
    // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
    [Fact]
    public void EachConceptHoldsOneValueAtTheCloseAndAProvidersFigureStruckFarFromItIsStale()
    {
        const decimal Close = 441.65m;
        const decimal CompanyValue = 45_300_000_000m;
        var shares = CompanyValue / Close;

        var value = EquityBrief.Core.Report.OneValue.StruckValue(35_500_000_000m, shares, Close)!;
        var forward = EquityBrief.Core.Report.OneValue.StruckMultiple(15.0m, 24.38m, Close)!;
        var yield = EquityBrief.Core.Report.OneValue.StruckYield(0.0100m, 3.64m, Close)!;

        Assert.Equal((346.11m, true), (Math.Round(value.StruckAt, 2), value.Stale));
        Assert.Equal((365.70m, true), (forward.StruckAt, forward.Stale));
        Assert.Equal((364.00m, true), (yield.StruckAt, yield.Stale));
        Assert.Equal("18.1", EquityBrief.Core.Report.OneValue.Multiple(Close, 24.38m)!.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("0.82%", EquityBrief.Core.Report.ConceptCheck.Yield(EquityBrief.Core.Report.OneValue.Yield(3.64m, Close)!.Value));

        // A provider's figure struck within the share of the close is not stale, and one without its base is not read back.
        Assert.False(EquityBrief.Core.Report.OneValue.StruckMultiple(18.0m, 24.38m, Close)!.Stale);
        Assert.Null(EquityBrief.Core.Report.OneValue.StruckMultiple(15.0m, null, Close));

        // The check reads every marked place back and names a concept drawn with two values, and no other.
        var page = "<dd data-concept=\"market-value\" data-concept-value=\"$45.3B\">x</dd><span data-concept=\"market-value\" data-concept-value=\"$35.5B\">y</span>"
            + "<p data-concept=\"forward-multiple\" data-concept-value=\"18.1\">z</p><td data-concept=\"forward-multiple\" data-concept-value=\"18.1\">w</td>";
        var clashes = EquityBrief.Core.Report.ConceptCheck.Clashes(page);

        Assert.Equal(["market-value"], clashes.Select(clash => clash.Concept));
        Assert.Equal(["$45.3B", "$35.5B"], clashes[0].Values);
        Assert.Equal(
            "<p class=\"notice concept-clash\" role=\"status\" data-clashes=\"1\">This page draws one concept with more than one value, which a fix owes: market value drawn as $45.3B and $35.5B.</p>",
            MarkRenderer.ConceptClashes(clashes));
        Assert.Equal(string.Empty, MarkRenderer.ConceptClashes([]));
    }

    // Where no report date is on file, the next is estimated a year on from the company's report of the year before that
    // falls first after the night: ROP's reports of 2025-10-23, 2026-01-27, 2026-04-23, 2026-07-23 and 2026-10-22 against
    // the night of 2026-10-26 give 2026-01-27's, fifty-two weeks on, 2027-01-26, a Tuesday as the report was. Once the open
    // after the night prints, the fill and the reward against the risk at it are restated: a fill at 440.00 under a target
    // of 529.64 and a stop of 406.46 is (529.64 - 440.00) / (440.00 - 406.46) = 89.64 / 33.54 = 2.67.
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    // 22.21, worked by hand over a night of Friday 2026-10-30 and a hold's cap of 60 sessions: a report the day before has its
    // next about thirteen weeks on, 2027-01-28, after the hold; one 60 days before has it on 2026-11-30, 21 sessions on, inside;
    // one 100 days before has thirteen weeks already gone; and one 101 days before leaves the warning standing.
    [Fact]
    public void AStockThatReportedLatelyDrawsANoteSayingWhenAndOnlyOneThatHasNotKeepsTheWarning()
    {
        var night = new DateOnly(2026, 10, 30);
        const string Warning = "No report date is on file for it, so a report inside the hold cannot be ruled out.";
        var card = new DecisionCardView("GSPC", night, "drift", "ROP", "the drift rule", 441.65m, 406.46m, 529.64m,
            [new CardLineView(4, EquityBrief.Core.Cards.CardLines.EarningsName, "warning", Warning)], null, Cap: 60);

        CardLineView Drawn(params DateOnly[] reported) => NameScreen.WithEstimatedReport(card, reported)!.Lines.Single();

        var yesterday = Drawn(new DateOnly(2026, 10, 29));

        Assert.Equal("note", yesterday.Verdict);
        Assert.Equal("Reported on 2026-10-29. The next date isn't announced yet; it's usually about three months after the last one, after this trade's hold ends.", yesterday.Words);

        var inside = Drawn(new DateOnly(2026, 8, 31));

        Assert.Equal("note", inside.Verdict);
        Assert.Equal("Reported on 2026-08-31. The next date isn't announced yet; it's usually about three months after the last one, about 2026-11-30, inside this trade's hold.", inside.Words);

        var due = Drawn(new DateOnly(2026, 7, 22));

        Assert.Equal("note", due.Verdict);
        Assert.Equal("Reported on 2026-07-22. The next date isn't announced yet; it's usually about three months after the last one, so one is due, inside this trade's hold.", due.Words);

        var old = Drawn(new DateOnly(2026, 7, 21));

        Assert.Equal(("warning", Warning), (old.Verdict, old.Words));

        // The calendar's report of the night's own reading counts as a stored quarter does, and one after the night is not known.
        var stated = NameScreen.WithEstimatedReport(card, [], _ => new DateOnly(2026, 10, 28))!.Lines.Single();

        Assert.Equal("Reported on 2026-10-28. The next date isn't announced yet; it's usually about three months after the last one, after this trade's hold ends.", stated.Words);
        Assert.Equal(Warning, Drawn(new DateOnly(2026, 10, 31)).Words);

        // A holding with no hold's cap, as a heavyweight's, says when it reported and claims nothing of the hold.
        var noCap = NameScreen.WithEstimatedReport(card with { Cap = null }, [new DateOnly(2026, 10, 19)])!.Lines.Single();

        Assert.Equal(("note", "Reported on 2026-10-19. The next date isn't announced yet; it's usually about three months after the last one."), (noCap.Verdict, noCap.Words));
    }

    // 22.21: Tonight's cards read a night's newest reports and draw the same note; a stock with none, or one reported more
    // than 100 days before, keeps the warning the night stored.
    [Theory]
    [InlineData("2026-10-29", "note")]
    [InlineData("2026-07-21", "warning")]
    [InlineData(null, "warning")]
    public void TonightsCardDrawsTheNoteFromTheNightsNewestReports(string? reported, string verdict)
    {
        var row = new DecisionCardRow(
            "GSPC",
            new DateOnly(2026, 10, 30),
            "drift",
            "ROP",
            1,
            441.65m,
            406.46m,
            529.64m,
            "the drift rule",
            "{}",
            "[{\"line\":4,\"name\":\"" + EquityBrief.Core.Cards.CardLines.EarningsName + "\",\"verdict\":\"warning\",\"words\":\"No report date is on file for it, so a report inside the hold cannot be ruled out.\"}]",
            null,
            Cap: 60);
        var context = CardContext.None with
        {
            NewestReports = reported is null
                ? new Dictionary<string, DateOnly>()
                : new Dictionary<string, DateOnly> { ["ROP"] = DateOnly.ParseExact(reported, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
        };

        Assert.Equal(verdict, CardScreen.View(row, context).Lines.Single(line => line.Name == EquityBrief.Core.Cards.CardLines.EarningsName).Verdict);
    }

    [Fact]
    public void APicksCardEstimatesItsNextReportAndRestatesTheFillOnceTheOpenPrints()
    {
        var night = new DateOnly(2026, 10, 26);
        DateOnly[] reported = [new(2025, 10, 23), new(2026, 1, 27), new(2026, 4, 23), new(2026, 7, 23), new(2026, 10, 22)];

        var estimate = EquityBrief.Core.Cards.CardLines.EstimatedReport(reported, night);

        Assert.Equal((new DateOnly(2026, 1, 27), new DateOnly(2027, 1, 26)), estimate);
        Assert.Equal(DayOfWeek.Tuesday, estimate!.Value.Estimated.DayOfWeek);
        Assert.Null(EquityBrief.Core.Cards.CardLines.EstimatedReport([new DateOnly(2025, 1, 2)], night));

        // Only a company holding a report fifty-two weeks or more before the night is estimated: ROP's set read from a
        // report of 2025-10-27, 364 days before the night, still gives 2027-01-26, and from one of 2025-10-28, 363 days
        // before, none. A company holding only the last year's reports holds no report of the same quarter a year before:
        // MFP's one report of 2026-08-14 and HONA's two of 2026-08-05 and 2026-11-04 are not estimated, where a year on
        // from their oldest would read 2027-08-13 and 2027-08-04, a year after a report of a later quarter.
        Assert.Equal(new DateOnly(2027, 1, 26), EquityBrief.Core.Cards.CardLines.EstimatedReport([new(2025, 10, 27), .. reported[1..]], night)!.Value.Estimated);
        Assert.Null(EquityBrief.Core.Cards.CardLines.EstimatedReport([new(2025, 10, 28), .. reported[1..]], night));
        Assert.Null(EquityBrief.Core.Cards.CardLines.EstimatedReport([new DateOnly(2026, 8, 14)], new DateOnly(2026, 10, 30)));
        Assert.Null(EquityBrief.Core.Cards.CardLines.EstimatedReport([new DateOnly(2026, 8, 5), new DateOnly(2026, 11, 4)], new DateOnly(2026, 11, 10)));

        // A company reporting earlier than it did a year ago has reported that quarter already, so the quarter is skipped, by
        // hand from the store. DASH reported on 2025-11-05, 2026-02-18, 2026-05-06 and 2026-08-05, and its report of
        // 2026-10-29 reads off the calendar: on the night of 2026-10-30 a year on from 2025-11-05 is 2026-11-04, 6 days after
        // it, so the estimate is a year on from 2026-02-18, 2027-02-17. Stored alone, FTNT's newest row does the same.
        var dashNight = new DateOnly(2026, 10, 30);
        DateOnly[] dash = [new(2025, 7, 30), new(2025, 11, 5), new(2026, 2, 18), new(2026, 5, 6), new(2026, 8, 5)];

        Assert.Equal((new DateOnly(2025, 11, 5), new DateOnly(2026, 11, 4)), EquityBrief.Core.Cards.CardLines.EstimatedReport(dash, dashNight));
        Assert.Equal((new DateOnly(2026, 2, 18), new DateOnly(2027, 2, 17)), EquityBrief.Core.Cards.CardLines.EstimatedReport(dash, dashNight, new DateOnly(2026, 10, 29)));
        Assert.Equal((new DateOnly(2026, 2, 18), new DateOnly(2027, 2, 17)), EquityBrief.Core.Cards.CardLines.EstimatedReport([.. dash, new(2026, 10, 29)], dashNight));

        // The edge: 45 days on from the newest is not clear of it, and 46 is. A reported day after the night is not known yet.
        Assert.Equal(45, EquityBrief.Core.Cards.CardLines.ClearOfTheNewest);
        Assert.Equal(new DateOnly(2027, 2, 17), EquityBrief.Core.Cards.CardLines.EstimatedReport(dash, dashNight, new DateOnly(2026, 9, 20))!.Value.Estimated);
        Assert.Equal(new DateOnly(2026, 11, 4), EquityBrief.Core.Cards.CardLines.EstimatedReport(dash, dashNight, new DateOnly(2026, 9, 19))!.Value.Estimated);
        Assert.Equal(new DateOnly(2026, 11, 4), EquityBrief.Core.Cards.CardLines.EstimatedReport(dash, dashNight, new DateOnly(2026, 10, 31))!.Value.Estimated);

        // Inside a hold of 90 sessions it warns; after one of 60 it notes; marked estimated either way.
        var inside = EquityBrief.Core.Cards.CardLines.EstimatedEarnings(estimate.Value, night, 90);
        var after = EquityBrief.Core.Cards.CardLines.EstimatedEarnings(estimate.Value, night, 60);

        Assert.Equal(("warning", true), (inside.Mark, inside.Words.Contains("inside the hold's cap of 90 sessions", StringComparison.Ordinal)));
        Assert.Equal(("note", true), (after.Mark, after.Words.Contains("after the hold's cap of 60 sessions", StringComparison.Ordinal)));
        Assert.StartsWith("No report date is on file for it; estimated from its report of 2026-01-27 a year on, its next is about 2027-01-26", after.Words, StringComparison.Ordinal);

        // The page's card reads the estimate in place of the line saying none is on file.
        var card = new DecisionCardView("GSPC", night, "drift", "ROP", "the drift rule", 441.65m, 406.46m, 529.64m,
            [new CardLineView(4, EquityBrief.Core.Cards.CardLines.EarningsName, "warning", "No report date is on file for it, so a report inside the hold cannot be ruled out.")], null, Cap: 60);
        var estimated = NameScreen.WithEstimatedReport(card, [.. reported.Where(day => day.AddDays(EquityBrief.Core.Cards.CardLines.ReportedLately) < night)])!;

        Assert.Equal(after.Words, estimated.Lines.Single().Words);

        // A card whose company holds only the last year's reports keeps the line saying none is on file.
        Assert.Equal("No report date is on file for it, so a report inside the hold cannot be ruled out.", NameScreen.WithEstimatedReport(card, [new(2026, 7, 1)])!.Lines.Single().Words);

        // DASH's card, a pick the drift rule took on 2026-10-30 with a hold's cap of 60 sessions: read without the day the
        // calendar holds it, its report of 2026-08-05 has the next a year on from its report of 2025-11-05, 2026-11-04, inside
        // the hold, named with that report as the page names it, and with it the report of 2026-10-29 has the next after the
        // hold; each a note, since it reported inside 100 days.
        var dashCard = card with { Night = dashNight, Cap = 60 };
        var early = NameScreen.WithEstimatedReport(dashCard, dash)!.Lines.Single();
        var noted = NameScreen.WithEstimatedReport(dashCard, dash, _ => new DateOnly(2026, 10, 29))!.Lines.Single();

        Assert.Equal("note", early.Verdict);
        Assert.Contains("it is estimated about 2026-11-04, from its report of 2025-11-05 a year on, inside this trade's hold", early.Words, StringComparison.Ordinal);
        Assert.Equal("note", noted.Verdict);
        Assert.StartsWith("Reported on 2026-10-29.", noted.Words, StringComparison.Ordinal);
        Assert.EndsWith("after this trade's hold ends.", noted.Words, StringComparison.Ordinal);

        // The fill once the open prints, and none before it.
        Assert.Null(EquityBrief.Core.Cards.CardLines.Filled(night, 441.65m, 406.46m, 529.64m, [(night, 441.65m)]));
        Assert.Equal(
            "Filled at the open of 2026-10-27, 440.00, against the 441.65 the plan was worked at; at the fill the reward against the risk is 2.67, the target of 529.64 over the stop of 406.46.",
            EquityBrief.Core.Cards.CardLines.Filled(night, 441.65m, 406.46m, 529.64m, [(night, 441.65m), (new DateOnly(2026, 10, 27), 440.00m)]));
        Assert.EndsWith(
            "the open was at or below the stop of 406.46, so the plan's reward against its risk does not stand at the fill.",
            EquityBrief.Core.Cards.CardLines.Filled(night, 441.65m, 406.46m, 529.64m, [(new DateOnly(2026, 10, 27), 400.00m)]),
            StringComparison.Ordinal);

        // The plan region opens on the pick's own exit, and the chart draws its stop and target.
        var marks = new MarkRenderer();

        Assert.Contains("its trade is sold at the next open after a close at or above 529.64, at the next open after a close below 406.46 or after 60 trading days, whichever comes first.", marks.PicksOwnExit(card), StringComparison.Ordinal);

        var bars = Enumerable.Range(0, 40).Select(day => new ChartBar(night.AddDays(day - 40), 420m, 450m, 400m, 430m + (day % 5), 1000)).ToArray();
        var chart = marks.LevelChart("ROP", bars, frame: new ChartFrame(Pick: new ChartPick("drift", 406.46m, 529.64m)));

        Assert.Contains("<line class=\"m-pick m-pick-stop\" data-stop=\"406.46\"", chart, StringComparison.Ordinal);
        Assert.Contains("the pick's target, 529.64, above the chart", chart, StringComparison.Ordinal);
    }

    // ROP's two contradicted sentences, held to its stored latest quarter: an operating margin of 28.7% against 28.4% a
    // year earlier is wider, so "slightly narrower" is withheld with what the figures show; revenue 0.2% over its estimate is
    // a beat, so "fell just short of the consensus" is withheld too, the two sources named in one sentence in its place. A
    // sentence about an adjusted figure is not read, the markers are taken out and DEPS is spelled out where first used.
    // see: A written sentence the stored latest quarter contradicts is withheld where it is drawn, and two sources disagreeing on a beat or a miss are named in one sentence in its place
    // see: A written section is drawn without its bracketed markers, its sources listed by title beneath it and every abbreviation spelled out where first used
    [Fact]
    public void AWrittenSentenceTheStoredQuarterContradictsIsWithheldAndTwoSourcesDisagreeingAreNamedInOneSentence()
    {
        static EquityBrief.Core.Report.QuarterLine Line(string name, double? against, double? year, double? margin = null, double? before = null) =>
            new(name, 1m, null, null, against, null, year, margin, before, false, null, null, null);

        var quarter = new EquityBrief.Core.Report.LatestQuarter(new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 22), new DateOnly(2025, 9, 30),
        [
            Line("Revenue", 0.2, 7.6),
            Line("Gross profit", null, 8.5, 70.1, 69.5),
            Line("Operating income", null, 8.8, 28.7, 28.4),
            Line("Net income", null, 21.6, 22.3, 19.8),
            Line("Earnings a share", 1.7, 14.6),
        ]);
        var facts = EquityBrief.Core.Research.Directions.Of(quarter);

        Assert.Contains(facts, fact => fact is { Concept: "operating margin", Kind: "margin", Sign: 1 });
        Assert.Contains(facts, fact => fact is { Concept: "revenue", Kind: "estimate", Sign: 1 });

        const string Margin = "Selling, general and administrative costs grew faster than revenue and unallocated corporate costs also rose, leaving the operating margin slightly narrower than a year earlier [N].";
        const string Bear = "The bear case begins with revenue, which fell just short of the consensus estimate, so the quarter was an earnings beat without a demand beat [D2].";

        Assert.Equal(
            "A sentence is withheld here: it said the operating margin was narrower, where the stored figures show 28.7% against 28.4% a year earlier, wider.",
            MarkRenderer.Readable(Margin, facts));
        Assert.Equal(
            "The bear case: A sentence is withheld here: its source counted the revenue a miss against its own consensus, where the stored figures put the revenue at +0.2% against the estimate the page draws, a beat.",
            MarkRenderer.Readable(Bear, facts));

        // A miss said as a line coming in below the consensus is read as one, the risk saying the line will miss again is
        // withheld as well, and a beat said as earnings ahead of the consensus agrees with the stored side and stands.
        Assert.StartsWith(
            "A sentence is withheld here: its source counted the revenue a miss",
            MarkRenderer.Readable("Earnings per share came in ahead of the consensus estimate while revenue came in a fraction below it [D7].", facts),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "A sentence is withheld here",
            MarkRenderer.Readable("It would get worse if revenue misses the consensus estimate again, as it did in the latest quarter [D2].", facts),
            StringComparison.Ordinal);
        Assert.Equal("Earnings per share came in ahead of the consensus estimate.", MarkRenderer.Readable("Earnings per share came in ahead of the consensus estimate [D1].", facts));

        // The withheld sentence keeps the words its part opens on, a sentence agreeing with the figures stands as written,
        // and one about an adjusted figure is not read.
        Assert.StartsWith("The bear case: A sentence is withheld here", MarkRenderer.Readable("The bear case is that the operating margin narrowed [N].", facts), StringComparison.Ordinal);
        Assert.Equal("Revenue beat the consensus estimate.", MarkRenderer.Readable("Revenue beat the consensus estimate [D1].", facts));
        Assert.Equal("The adjusted earnings before interest, taxes, depreciation and amortization (EBITDA) margin narrowed.", MarkRenderer.Readable("The adjusted EBITDA margin narrowed [D1].", facts));

        // The markers come out and DEPS is spelled out where first used, and only there.
        Assert.Equal(
            "Roper lifted its full year adjusted diluted earnings a share (DEPS) outlook. The DEPS range moved up.",
            MarkRenderer.Readable("Roper lifted its full year adjusted DEPS outlook [D1][D2]. The DEPS range moved up [D1].", facts));

        // The headline is held to the same directions, and none stand where the page holds no latest quarter.
        Assert.NotEmpty(EquityBrief.Core.Research.Directions.Clashes("Margins narrowed as the operating margin slipped.", facts));
        Assert.Empty(EquityBrief.Core.Research.Directions.Of(null));
    }

    // The proof reads each rule back off a drawn page: a marker left in the prose fails, two values of one concept fail, a
    // masthead's pill passes, a rule whose region is not drawn or that is not built is unexamined, and the counts over
    // several pages name the pages each rule failed on, unexamined counted apart from a pass.
    // see: Every report page rule is held over every name's drawn page and each page's answer reported with the pages each rule failed or left open on
    [Fact]
    public void TheProofReadsEachRuleBackOffADrawnPageAndCountsUnexaminedApart()
    {
        const string Held = "<span class=\"m-price\" data-live=\"no\"><span class=\"pill closed\">CLOSED</span></span><p class=\"prose\">Revenue rose.</p><dd data-concept=\"market-value\" data-concept-value=\"$45.3B\"></dd>";
        const string Broken = "<p class=\"prose\">Revenue rose [D1]. Adjusted DEPS rose.</p><dd data-concept=\"market-value\" data-concept-value=\"$45.3B\"></dd><span data-concept=\"market-value\" data-concept-value=\"$35.5B\"></span>";

        var held = ReportProof.Evaluate("AAA", Held);
        var broken = ReportProof.Evaluate("BBB", Broken);

        string Verdict(ProofPage page, string rule) => page.Verdicts.Single(verdict => verdict.Rule == rule).Verdict;

        Assert.Equal((ReportProof.Passed, ReportProof.Failed), (Verdict(held, "markers"), Verdict(broken, "markers")));
        Assert.Equal((ReportProof.Passed, ReportProof.Failed), (Verdict(held, "one-value"), Verdict(broken, "one-value")));
        Assert.Equal((ReportProof.Passed, ReportProof.Failed), (Verdict(held, "abbreviations"), Verdict(broken, "abbreviations")));
        Assert.Equal((ReportProof.Passed, ReportProof.Failed), (Verdict(held, "header"), Verdict(broken, "header")));
        Assert.Equal(ReportProof.Unexamined, Verdict(held, "rules-family"));
        Assert.Equal(ReportProof.Unexamined, Verdict(held, "levels-older"));
        Assert.Equal(ReportProof.Unexamined, Verdict(held, "newest-quarter"));
        Assert.Equal(ReportProof.Rules.Count, held.Verdicts.Count);

        // A quarter dated by an older filing beside a release accepted after the following quarter ended fails, one beside
        // its own quarter's release filed the day after the filing passes, and one labelled as the release's passes.
        const string Release = "<blockquote class=\"guidance\" data-guidance=\"located\" data-exhibit=\"a.htm\" data-filed=\"2026-10-22\">";
        const string Filed = "<section class=\"card spined fund\" id=\"quarter\"><div class=\"spine\"><div class=\"lbl\">The latest quarter</div><div class=\"dl\"><span class=\"dl-k\">Filed</span><b>2026-07-24</b><span>from the filing</span></div></div><div class=\"main\"><h2>The quarter to 2026-06-30, line by line</h2></div></section>";

        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", Filed + Release), "newest-quarter"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", Filed + Release.Replace("2026-10-22", "2026-07-25")), "newest-quarter"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", Filed), "newest-quarter"));

        // A section left out with no control writing it again alone fails, one with it passes, and the industry cycle,
        // its theme's, asks for none.
        const string LeftOut = "<p class=\"left-out\" data-section=\"The risks\">The risks are left out: refused.</p>";
        const string Cycle = "<p class=\"not-written\" data-section=\"The industry cycle\">The industry cycle is not written: no source.</p>";
        var again = new MarkRenderer().LeftOut("CCC", [new LeftOutSection("CCC", "The risks", "refused.")], cost: new ResearchCost(1, 0.05m, 0.05m, "within the caps"));

        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", LeftOut + Cycle), "rerun-alone"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", again + Cycle), "rerun-alone"));
        Assert.Equal(ReportProof.Unexamined, Verdict(ReportProof.Evaluate("CCC", Cycle), "rerun-alone"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", Filed.Replace(">Filed<", ">Reported<").Replace("2026-07-24", "2026-10-22") + Release), "newest-quarter"));

        // Each drawn sentence of a section held to the stored quarter is read against its directions again: ROP's bear
        // case calling a margin of 28.7% against 28.4% narrower fails where drawn as written, passes as the page draws it,
        // its place withheld, and a page holding no section held to a stored quarter is unexamined.
        var widened = new EquityBrief.Core.Research.DirectionFact("operating margin", EquityBrief.Core.Research.Directions.Margin, 1, "28.7% against 28.4% a year earlier");
        var bear = new WrittenCell("The two cases", "The bear case: the operating margin was slightly narrower than a year earlier.", new DateOnly(2026, 10, 26), "deepseek-flash", []);
        var drawnBear = new MarkRenderer().WrittenSection("CCC", bear, [], facts: [widened]);
        const string AsWritten = "<section class=\"written-section\" data-ticker=\"CCC\" data-section=\"The two cases\" data-directions=\"operating margin|margin|1\"><p class=\"prose\">The bear case: the operating margin was slightly narrower than a year earlier.</p></section>";

        Assert.Contains("data-directions=\"operating margin|margin|1\"", drawnBear, StringComparison.Ordinal);
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", drawnBear), "directions"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", AsWritten), "directions"));
        Assert.Equal(ReportProof.Unexamined, Verdict(held, "directions"));

        // A move's cause is read as a section's prose is: one drawn as written beside the directions it is held to fails,
        // its place withheld passes, and a document's label used as a word fails the markers as a bracketed one does, in a
        // section and in a cause alike.
        const string CauseAsWritten = "<td class=\"cause\" data-cause=\"written\" data-directions=\"revenue|estimate|1\">Revenue came in a fraction below the consensus estimate.</td>";
        const string CauseWithheld = "<td class=\"cause\" data-cause=\"written\" data-directions=\"revenue|estimate|1\">A sentence is withheld here: its source counted the revenue a miss against its own consensus, where the stored figures put the revenue at +0.2% against the estimate the page draws, a beat.</td>";

        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", CauseAsWritten), "directions"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", CauseWithheld), "directions"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", CauseWithheld), "markers"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", "<td class=\"cause\" data-cause=\"written\">Revenue rose [D7].</td>"), "markers"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", "<tr id=\"move-CCC-1\" data-cause=\"research\"><td>2026-10-26</td><td class=\"cause\">Revenue rose [D7].</td></tr>"), "markers"));

        // A story's title a row names is the story's own words and none of the page's writing, so its abbreviation is not
        // the page's to spell out.
        Assert.Equal(ReportProof.Unexamined, Verdict(ReportProof.Evaluate("CCC", "<tr id=\"move-CCC-1\" data-cause=\"news\"><td>2026-10-26</td><td class=\"cause\"><a href=\"https://x.example/\">EBITDA beats</a></td></tr>"), "abbreviations"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", "<p class=\"prose\">Revenue rose, while D1 gives the reason.</p>"), "markers"));

        // The news region's counts add up over the stories it draws: seven, six in the whole list and one opinion, the six one
        // positive, one negative, one neutral and three not labelled, or two and one the operator marked as the wrong story.
        const string News = "<div class=\"news-region\" data-ticker=\"CCC\" data-articles=\"7\" data-all=\"6\" data-positive=\"1\" data-negative=\"1\" data-neutral=\"1\" data-opinion=\"1\" data-unlabelled=\"3\">";
        const string Marked = "<li class=\"news-row\" data-article=\"a\" data-state=\"marked\" data-tabs=\"all\">";

        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", News), "news-matched"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", News.Replace("data-unlabelled=\"3\"", "data-unlabelled=\"2\"")), "news-matched"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", News.Replace("data-unlabelled=\"3\"", "data-unlabelled=\"2\"") + Marked), "news-matched"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", News + Marked), "news-matched"));
        Assert.Equal(ReportProof.Unexamined, Verdict(held, "news-matched"));

        // The peer group is read against the company's own segments: ROP's software segments, most of its revenue, in a group
        // of electronic equipment makers are flagged, and a page drawing the flag where the group names the business fails as
        // one drawing none where it does not.
        const string Peers = "<div class=\"sub\">Against Electronic Equipment, Instruments &amp; Components' S&amp;P 500 members on the night, the provider's classification</div>";
        var ropSegments = new EquityBrief.Core.Report.SegmentReading(
            "release",
            new DateOnly(2026, 9, 30),
            3,
            2_171_800_000m,
            2_171_800_000m,
            [
                new("Application Software", 1_239_700_000m, null, null, null, null, null, 57.1),
                new("Network Software", 446_100_000m, null, null, null, null, null, 20.5),
                new("Technology Enabled Products", 486_000_000m, null, null, null, null, null, 22.4),
            ],
            null);
        var sells = new MarkRenderer().SegmentsTable(ropSegments, "USD");
        var flag = MarkRenderer.IndustryMismatch("Electronic Equipment, Instruments & Components", EquityBrief.Core.Report.IndustryCheck.Lines(ropSegments));

        Assert.NotEqual(string.Empty, flag);
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", Peers + flag + sells), "industry-mismatch"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", Peers + sells), "industry-mismatch"));
        Assert.Equal(ReportProof.Passed, Verdict(ReportProof.Evaluate("CCC", Peers + sells), "industry-label"));
        Assert.Equal(ReportProof.Failed, Verdict(ReportProof.Evaluate("CCC", Peers.Replace("the provider's classification", "a group")), "industry-label"));
        Assert.Equal(ReportProof.Unexamined, Verdict(ReportProof.Evaluate("CCC", Peers), "industry-mismatch"));

        var counted = ReportProof.Counted([held, broken]).Single(rule => rule.Rule == "one-value");

        Assert.Equal((1, 1, 0), (counted.Passed, counted.Failed, counted.Unexamined));
        Assert.Equal(["BBB"], counted.Failing);

        // A rule neither page can be read for counts both as unexamined and neither as passed.
        var unread = ReportProof.Counted([held, broken]).Single(rule => rule.Rule == "rules-family");

        Assert.Equal((0, 0, 2), (unread.Passed, unread.Failed, unread.Unexamined));
        Assert.Contains("unexamined is never counted as a pass", ReportProof.Html(new ProofReport(DateTimeOffset.UnixEpoch, "GSPC", null, ReportProof.Counted([held, broken]), [held, broken])), StringComparison.Ordinal);
    }

    // A document's label the writer used as a word, D1 in ROP's segment commentary, is drawn as the kind of document it
    // names, read by its place in the section's own list and capitalised where it opens a sentence; each kind of document
    // has its words, and a label no list resolves is a cited document.
    // see: A document's label a writer used as a word is drawn as the kind of document it names, in a section and in a move's cause alike
    [Fact]
    public void ADocumentsLabelUsedAsAWordIsDrawnAsTheKindOfDocumentItNames()
    {
        var release = new SourceCell("r1", "Results release, a2026q3earningsrelease.htm", "https://www.sec.gov/Archives/edgar/data/882835/000088283526000042/a2026q3earningsrelease.htm", new DateOnly(2026, 10, 22));
        var segments = new WrittenCell(
            "The segment commentary",
            "Application Software reported revenue of $1,181 million, while D1 gives organic growth and acquisitions as company-level revenue drivers [D1]. D1 attributes the rest to acquisitions [D1].",
            new DateOnly(2026, 10, 27),
            "deepseek-flash",
            ["r1"]);
        var drawn = WebUtility.HtmlDecode(new MarkRenderer().WrittenSection("ROP", segments, [release]));

        Assert.Contains("while the results release gives organic growth and acquisitions as company-level revenue drivers. The results release attributes the rest to acquisitions.", drawn, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\bD1\b", System.Text.RegularExpressions.Regex.Replace(drawn, "<[^>]+>", " "));

        Assert.Equal(
            ["the quarterly filing", "the annual filing", "the results release", "the previous results release", "a filing", "a cited article", "a cited document"],
            new SourceCell?[]
            {
                new("q", "Form 10-Q for the quarter", "https://www.sec.gov/x/q.htm", null),
                new("k", "Annual report on Form 10-K", "https://www.sec.gov/x/k.htm", null),
                release,
                new("p", "Previous results release, a2026q2earningsrelease.htm", "https://www.sec.gov/x/p.htm", null),
                new("e", "Form 8-K", "https://www.sec.gov/x/e.htm", null),
                new("a", "Roper Technologies In Rebound", "https://finance.yahoo.com/x", null),
                null,
            }.Select(MarkRenderer.DocumentNoun));
        Assert.Equal("Sales rose, as a cited document said.", MarkRenderer.Readable("Sales rose, as D3 said.", null));
    }

    // A move's written cause is drawn as a section's sentences are: its markers out, a document's label named, and a move
    // ending on or after the day the latest quarter was reported held to that quarter, so ROP's move of 2026-10-26 saying
    // revenue came in below the consensus beside a stored beat is withheld with both sources named, and its move of
    // 2026-02-13, before that report, held to nothing.
    // see: A written sentence the stored latest quarter contradicts is withheld where it is drawn, and two sources disagreeing on a beat or a miss are named in one sentence in its place
    // see: A document's label a writer used as a word is drawn as the kind of document it names, in a section and in a move's cause alike
    [Fact]
    public void AMovesWrittenCauseIsCleanedAsASectionIsAndHeldToTheQuarterReportedBeforeIt()
    {
        static EquityBrief.Core.Report.QuarterLine Line(string name, double? against, double? year) =>
            new(name, 1m, null, null, against, null, year, null, null, false, null, null, null);

        var quarter = new EquityBrief.Core.Report.LatestQuarter(new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 22), new DateOnly(2025, 9, 30), [Line("Revenue", 0.2, 7.6)]);
        const string Written = "The report on the quarter said revenue came in a fraction below the consensus estimate [D7]. D2 called the quarter a disappointment.";

        MoveCell Move(DateOnly ended, int rank) =>
            new(ended, 3, -5.0, rank, Taken: new EquityBrief.Core.Moves.MoveCause(EquityBrief.Core.Moves.MoveCauses.Research, Written, [], [], []));

        var table = WebUtility.HtmlDecode(new MarkRenderer().MovesTable(
            "ROP",
            [Move(new DateOnly(2026, 10, 26), 1), Move(new DateOnly(2026, 2, 13), 2)],
            new CauseSource(new DateOnly(2026, 10, 27), "deepseek-flash"),
            null,
            on => EquityBrief.Core.Research.Directions.For(quarter, on),
            number => number == 2 ? "a cited article" : "a cited document"));
        var cells = System.Text.RegularExpressions.Regex.Matches(table, "<td class=\"cause\"([^>]*)>(.*?)</td>").Select(cell => (Held: cell.Groups[1].Value, Said: cell.Groups[2].Value)).ToArray();

        Assert.Equal(2, cells.Length);
        Assert.Contains("data-directions=\"revenue|estimate|1", cells[0].Held, StringComparison.Ordinal);
        Assert.Equal(
            "A sentence is withheld here: its source counted the revenue a miss against its own consensus, where the stored figures put the revenue at +0.2% against the estimate the page draws, a beat. A cited article called the quarter a disappointment.",
            cells[0].Said);
        Assert.Equal((ReaderText.AsFiledMark, "The report on the quarter said revenue came in a fraction below the consensus estimate. A cited article called the quarter a disappointment."), cells[1]);
        Assert.DoesNotContain("[D", table, StringComparison.Ordinal);
    }

    // Sentences joined by a marker after the full stop and a line break are each read alone, as GM's short version holds
    // them, so a sentence about an adjusted figure leaves its neighbour read; and a section written before the latest
    // quarter was reported speaks of an earlier quarter and is held to nothing.
    // see: A written sentence the stored latest quarter contradicts is withheld where it is drawn, and two sources disagreeing on a beat or a miss are named in one sentence in its place
    [Fact]
    public void SentencesJoinedByAMarkerAreReadAloneAndASectionWrittenBeforeTheQuarterIsHeldToNothing()
    {
        var quarter = new EquityBrief.Core.Report.LatestQuarter(
            new DateOnly(2026, 9, 30),
            new DateOnly(2026, 10, 21),
            new DateOnly(2025, 9, 30),
            [new EquityBrief.Core.Report.QuarterLine(EquityBrief.Core.Report.QuarterLines.NetIncome, 1_300_000_000m, null, null, null, 1_100_000_000m, 18.2, 6.9, 5.8, false, null, null, null)]);
        const string Short = "\"Adjusted operating income\" rose and its adjusted margin widened from a year earlier. [C7]\nNet income attributable to stockholders fell from a year earlier. [C9]";

        var held = MarkRenderer.Readable(Short, EquityBrief.Core.Research.Directions.For(quarter, new DateOnly(2026, 10, 22)));

        Assert.Equal("\"Adjusted operating income\" rose and its adjusted margin widened from a year earlier. A sentence is withheld here: it said the net income fell, where the stored figures show +18.2% on a year earlier, rose.", held);
        Assert.Empty(EquityBrief.Core.Research.Directions.For(quarter, new DateOnly(2026, 10, 11)));
        Assert.NotEmpty(EquityBrief.Core.Research.Directions.For(quarter, new DateOnly(2026, 10, 21)));
        Assert.Equal("\"Adjusted operating income\" rose and its adjusted margin widened from a year earlier. Net income attributable to stockholders fell from a year earlier.", MarkRenderer.Readable(Short, EquityBrief.Core.Research.Directions.For(quarter, new DateOnly(2026, 10, 11))));
    }

    // A quarter whose SEC filing is stored is dated by that filing's first-filed day and labelled as the filing's; one
    // reported before its filing is stored, with no results release to read, is dated by its report and its lines are not
    // on file until the filing: MSFT's newest quarter's facts taken out of a replayed store, as a report stands before its
    // filing is stored.
    // see: A quarter's lines are drawn from its filing where stored and then from its results release's own tables, and are not on file until the filing otherwise
    [Fact]
    public async Task AQuarterReportedAfterTheNewestStoredFilingIsDatedByItsReportAndLabelledAsTheReleases()
    {
        using var store = await FixtureReplay.ReplayedAsync();

        FiledAsFetched(sql => store.Execute(sql), "MSFT");

        var newest = Rows(store, "SELECT period_end, report_date FROM reported_quarter WHERE ticker = 'MSFT' AND fetched_at = (SELECT MAX(fetched_at) FROM reported_quarter WHERE ticker = 'MSFT') ORDER BY period_end DESC LIMIT 1;").Single();
        var (quarter, reported) = (newest[0], newest[1]);

        // As stored, the quarter is its filing's, dated by the day it was first filed.
        Assert.Contains($"<div class=\"lbl\">The latest quarter</div><div class=\"dl\"><span class=\"dl-k\">Filed</span><b>{reported}</b><span>from the filing</span>", await NameRoute(store, "MSFT"), StringComparison.Ordinal);

        store.Execute($"DELETE FROM filed_fact WHERE period_end = '{quarter}' AND accession = 'test-{quarter}';");

        var page = await NameRoute(store, "MSFT");

        Assert.Contains($"<div class=\"lbl\">The latest quarter</div><div class=\"dl\"><span class=\"dl-k\">Reported</span><b>{reported}</b><span>{EquityBrief.Core.Report.QuarterSources.NotOnFile}</span>", page, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"num degraded\" data-reported=\"absent\">{EquityBrief.Core.Report.QuarterSources.NotOnFile}</td>", page, StringComparison.Ordinal);
        Assert.Equal(ReportProof.Passed, ReportProof.Evaluate("MSFT", page).Verdicts.Single(verdict => verdict.Rule == "newest-quarter").Verdict);
    }

    // A next report the night has passed is said as reported, with the one after it not announced, in the snapshot and in
    // the estimate's line beneath the numbers; and a results release newer than the one the guidance was read from opens
    // the box management speaks in on its sentence saying what the company reported.
    // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
    [Fact]
    public async Task AReportTheNightHasPassedIsSaidAsReportedAndANewerReleaseOpensTheBoxManagementSpeaksIn()
    {
        using var store = await WithFundamentals(withTheArchive: true);

        var filings = await Api(store).FundamentalsAsync(Name);

        using var payload = System.Text.Json.JsonDocument.Parse(StoredPayload(store, Name));

        var estimated = payload.RootElement.GetProperty("estimated");
        var reportDate = DateOnly.ParseExact(estimated.GetProperty("reportDate").GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var periodEnd = estimated.GetProperty("periodEnd").GetString();

        // The night before the report the next report stands as stored, and on its day it is reported.
        var before = NameScreen.Numbers(filings, new ConceptFigures(null, reportDate.AddDays(-1), null, null));
        var after = NameScreen.Numbers(filings, new ConceptFigures(null, reportDate, null, null));

        Assert.DoesNotContain("data-reportDate=\"reported\"", before, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"<div><dt>Next report</dt><dd data-reportDate=\"reported\" data-estimated=\"none\"><b>No next report date or estimate on file yet.</b><small class=\"estimated-none\">{NameScreen.NoYearEarlier}: it started reporting as its own company on {reportDate:yyyy-MM-dd}</small><small>the quarter to {periodEnd} was reported on {reportDate:yyyy-MM-dd}</small></dd></div>"), after, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"The quarter to {periodEnd} was reported on {reportDate:yyyy-MM-dd}, and the next report is not announced."), after, StringComparison.Ordinal);

        // A release a year after the guidance's opens the box on its sentence saying what the company reported; one before
        // it does not.
        var newer = EquityBrief.Core.Report.ReleaseOpening.Of("ex99.htm", reportDate.AddDays(400), "https://www.sec.gov/ex99.htm", "Cupertino, California, October 30, 2027 ... Apple today announced financial results for its fiscal 2027 fourth quarter. Revenue rose.", "Apple Inc.", "AAPL");
        var released = NameScreen.Numbers(filings, new ConceptFigures(null, reportDate, null, null), newer);

        Assert.Contains("<blockquote class=\"guidance release-opening\"", released, StringComparison.Ordinal);
        Assert.Contains("opens</p><p data-as-filed>Apple today announced financial results for its fiscal 2027 fourth quarter.</p>", WebUtility.HtmlDecode(released), StringComparison.Ordinal);

        if (payload.RootElement.TryGetProperty("guidance", out var guidance) && guidance.TryGetProperty("filedOn", out var guidedOn) && guidedOn.GetString() is { Length: 10 } guided)
        {
            var older = EquityBrief.Core.Report.ReleaseOpening.Of("ex99.htm", DateOnly.ParseExact(guided, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), "https://www.sec.gov/ex99.htm", "Cupertino, California, July 30, 2026 ... Apple today announced financial results.", "Apple Inc.", "AAPL");

            Assert.DoesNotContain("release-opening", NameScreen.Numbers(filings, new ConceptFigures(null, reportDate, null, null), older), StringComparison.Ordinal);
        }
    }

    // The box management speaks in quotes the newest release's sentence saying what the company reported, read by its
    // name, its ticker or its listing past a headline, its bullets and its dateline: each line below read by hand off the
    // stored release it is cut from, as the store held each on 2026-10-28, where the dateline the box read before found no
    // line in a release whose city is written in capitals and quoted a conference call's day in others.
    // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
    [Fact]
    public void TheBoxManagementSpeaksInQuotesTheSentenceInWhichTheReleaseSaysWhatTheCompanyReported()
    {
        static string? Line(string text, string company, string ticker) =>
            EquityBrief.Core.Report.ReleaseOpening.Of("ex99.htm", new DateOnly(2026, 10, 28), "u", text, company, ticker)?.Line;

        // A city in capitals, a dash either side of its day, and a conference call's day later in the text.
        Assert.Equal(
            "Everpure (NYSE: P), the company revolutionizing storage and data management, today announced financial results for its second quarter fiscal year 2027 ended August 2, 2026.",
            Line("EX-99.1 Document Exhibit 99.1 Everpure Announces Second Quarter Fiscal 2027 Financial Results Total revenue growth of 38% year-over-year SANTA CLARA, Calif. – August 26, 2026 – Everpure (NYSE: P), the company revolutionizing storage and data management, today announced financial results for its second quarter fiscal year 2027 ended August 2, 2026. “Q2 marks eight straight quarters of accelerating revenue growth.” The company will host an investor day on Wednesday, September 23, 2026.", "Everpure, Inc.", "P"));

        // Highlights in bullets, one of them "on a reported basis", before a city whose day stands in brackets.
        Assert.Equal(
            "Allegion plc (NYSE: ALLE), a leading global security products and solutions provider, today reported financial results for its third quarter (ended Sept. 30, 2026).",
            Line("EX-99.1 PRESS RELEASE DATED OCTOBER 22, 2026 Document Allegion (NYSE: ALLE) Reports Q3-2026 Financial Results Quarterly Financial Highlights • Revenues of $1,172.6 million, up 9.6% on a reported basis and up 7.2% on an organic basis • Operating margin of 24.3%, compared with 21.8% DUBLIN (Oct. 22, 2026) – Allegion plc (NYSE: ALLE), a leading global security products and solutions provider, today reported financial results for its third quarter (ended Sept. 30, 2026). Revenues rose.", "Allegion PLC", "ALLE"));

        // The name ending in "Inc." before its listing, which no full stop there cuts.
        Assert.Equal(
            "Allison Transmission Holdings Inc. (NYSE: ALSN), today reported second quarter net sales of $1,566 million with an adjusted EBITDA margin of 26 percent and net cash provided by operating activities of $312 million.",
            Line("INDIANAPOLIS, August 3, 2026 – Allison Transmission Holdings Inc. (NYSE: ALSN), today reported second quarter net sales of $1,566 million with an adjusted EBITDA margin of 26 percent and net cash provided by operating activities of $312 million. Net income rose.", "ALLISON TRANSMISSION HOLDINGS", "ALSN"));

        // A headline in the present tense after a day the exhibit is dated by: the past tense the release opens on.
        Assert.Equal(
            "Southern Company today reported second-quarter earnings of $1.2 billion, or $1.03 per share, in 2026 compared with earnings of $0.9 billion.",
            Line("EX-99.1 Document July 30, 2026 Southern Company reports second-quarter 2026 earnings ATLANTA – Southern Company today reported second-quarter earnings of $1.2 billion, or $1.03 per share, in 2026 compared with earnings of $0.9 billion. Adjusted earnings rose.", "Southern Company", "SO"));

        // A headline in capitals running into its city and its state with no day between.
        Assert.Equal(
            "National Fuel Gas Company (“National Fuel” or the “Company”) (NYSE:NFG) today announced consolidated results for the third quarter of its 2026 fiscal year.",
            Line("Silverstein Chief Financial Officer 716-857-6987 NATIONAL FUEL REPORTS THIRD QUARTER FISCAL 2026 EARNINGS WILLIAMSVILLE, N.Y. National Fuel Gas Company (“National Fuel” or the “Company”) (NYSE:NFG) today announced consolidated results for the third quarter of its 2026 fiscal year. Net income rose.", "NATIONAL FUEL GAS", "NFG"));

        // A present tense where no past tense says it, straight after its dateline's day.
        Assert.Equal(
            "L3Harris Technologies (NYSE: LHX) reports second quarter 2026 results.",
            Line("L3Harris Technologies Reports Robust Second Quarter 2026 Results MELBOURNE, Fla., July 29, 2026 \x2014 L3Harris Technologies (NYSE: LHX) reports second quarter 2026 results. Revenue rose.", "L3Harris Technologies Inc", "LHX"));

        // A name the release uses that the store no longer does, read by its listing and quoted from the name before it.
        Assert.Equal(
            "Pure Storage (NYSE: P), the most advanced data storage platform, today announced financial results for its second quarter fiscal year 2026 ended August 3, 2025.",
            Line("Pure Storage Announces Second Quarter Fiscal 2026 Financial Results SANTA CLARA, Calif., August 27, 2025 /PRNewswire/ -- Pure Storage (NYSE: P), the most advanced data storage platform, today announced financial results for its second quarter fiscal year 2026 ended August 3, 2025. Revenue rose.", "Everpure, Inc.", "P"));

        // A bullet straight after the sentence ends it.
        Assert.Equal(
            "Abbott today announced financial results for the third quarter ended Sept. 30, 2026.",
            Line("Abbott Reports Third-Quarter 2026 Results ABBOTT PARK, Ill., Oct. 21, 2026 \x2014 Abbott today announced financial results for the third quarter ended Sept. 30, 2026. • Third-quarter sales increased 14.5 percent on a reported basis.", "Abbott Laboratories", "ABT"));

        // None where the release says it nowhere: highlights alone after the dateline and a conference call's day; and a
        // sentence running on from a headline is none of the release's own.
        Assert.Null(Line("Visa Reports Fiscal Fourth Quarter and Full-Year 2026 Results San Francisco, October 27, 2026 – Visa (NYSE: V) Fiscal Fourth Quarter Results: • GAAP net income of $6.0B or $3.19 per share • Net revenue of $12.1B, an increase of 13%. Visa will host a conference call on Tuesday, October 27, 2026 at 5:00 p.m.", "Visa Inc. Class A", "V"));
        Assert.Null(Line("Mercury General Corporation Announces Second Quarter Results and Declares Quarterly Dividend Los Angeles, California Mercury General Corporation (NYSE: MCY) reported today for the second quarter of 2026: Consolidated Highlights", "Mercury General Corporation", "MCY"));
    }

    // The short version opens on the pick as code writes it from the card, then on the quarter, each a labelled paragraph,
    // and a stock no family picked opens on the quarter; ROP's quarter to September, its operating margin 28.7% against
    // 28.4% a year earlier.
    // see: The short version opens on the pick and then the quarter as code writes them, before what worked and what did not
    [Fact]
    public void TheShortVersionOpensOnThePickThenTheQuarterAndOnTheQuarterAloneForAStockNotPicked()
    {
        var quarter = new EquityBrief.Core.Report.LatestQuarter(
            new DateOnly(2026, 9, 30),
            new DateOnly(2026, 10, 22),
            new DateOnly(2025, 9, 30),
            [
                new EquityBrief.Core.Report.QuarterLine(EquityBrief.Core.Report.QuarterLines.Revenue, 2_171_800_000m, 2_167_000_000m, 4_800_000m, 0.2, 2_017_500_000m, 7.6, null, null, false, null, null, null),
                new EquityBrief.Core.Report.QuarterLine(EquityBrief.Core.Report.QuarterLines.OperatingIncome, 623_300_000m, null, null, null, 573_000_000m, 8.8, 28.7, 28.4, false, null, null, null),
            ]);
        var card = new DecisionCardView("GSPC", new DateOnly(2026, 10, 26), EquityBrief.Core.Families.SetupFamilies.Pullback, "ROP", "The pullback on the S&P 500", 441.65m, 420.10m, 478.74m, [], null, Cap: 63);

        static string[] Parts(string lead) => [.. System.Text.RegularExpressions.Regex.Matches(lead, "data-part=\"([a-z]+)\"").Select(match => match.Groups[1].Value)];

        var picked = MarkRenderer.ShortVersionLead(card, quarter);

        Assert.Equal(["pick", "quarter"], Parts(picked));
        Assert.Contains("buy at the next open, at whatever price it opens, its last close $441.65; sell at the next open after a close below $420.10; sell at the next open after a close at or above $478.74", WebUtility.HtmlDecode(picked), StringComparison.Ordinal);
        Assert.Contains(
            "buy if the price dips to about $430.25 within 3 trading days, its last close $441.65;",
            WebUtility.HtmlDecode(MarkRenderer.ShortVersionLead(card with { Zone = new ZoneBuy(430.25m, 3, 441.65m, null) }, quarter)),
            StringComparison.Ordinal);
        Assert.Contains("an operating margin of 28.7% against 28.4% a year earlier", picked, StringComparison.Ordinal);
        Assert.Equal(["quarter"], Parts(MarkRenderer.ShortVersionLead(null, quarter)));

        // A plan naming no target of its own says the price it takes profit at, bought at $430.25 with its stop at $410.25: 2 times the
        // risk of $20.00 above, $470.25, whole or on half, and a plan in stages each part's share and price.
        var plan = new PlanSaleView(EquityBrief.Core.Loop.PlanPoints.FirstBand, 430.25m, 410.25m, null, [], null, null, 63) { TakeProfit = new TakeProfitView(470.25m, EquityBrief.Core.Loop.TakeProfitSource.Risk, Multiple: 2, Buy: 430.25m, Stop: 410.25m) };

        DecisionCardView Waiting(PlanSaleView sale) => card with { Stop = 410.25m, Target = null, Zone = new ZoneBuy(430.25m, 20, 441.65m, null) { Sale = sale } };

        string Short(PlanSaleView sale) => WebUtility.HtmlDecode(MarkRenderer.ShortVersionLead(Waiting(sale), quarter));

        string Own(PlanSaleView sale) => WebUtility.HtmlDecode(new MarkRenderer().PicksOwnExit(Waiting(sale)));

        var halved = plan with { TakeProfit = plan.TakeProfit! with { Half = true } };
        var staged = new PlanSaleView(EquityBrief.Core.Loop.PlanPoints.StagedSales, 430.25m, 410.25m, null, [450m, 480m], null, null, 63);

        Assert.Contains("; sell at the next open after a close at or above $470.25; otherwise sell after 63 trading days", Short(plan), StringComparison.Ordinal);
        Assert.Contains("; sell half at the next open after a close at or above $470.25; otherwise", Short(halved), StringComparison.Ordinal);
        Assert.Contains("; sell a third at the next open after a close at or above $450.00; sell a third at the next open after a close at or above $480.00; otherwise", Short(staged), StringComparison.Ordinal);
        Assert.Contains("its trade is sold at the next open after a close at or above 470.25, at the next open after a close below 410.25 or after 63 trading days, whichever comes first.", Own(plan), StringComparison.Ordinal);
        Assert.Contains("its trade is sold at the next open after a close at or above 470.25 for half of it, at the next open after a close below 410.25", Own(halved), StringComparison.Ordinal);

        // The page's own check: a card drawing a take-profit over an exit naming one passes, and over one leaving it out fails.
        const string Drawn = "<div class=\"decision-card\" data-family=\"pullback\"><span class=\"tile-label\">Take profit at</span><b class=\"gain\">$470.25</b></div>";

        Assert.Equal(ReportProof.Passed, VerdictOf(ReportProof.Evaluate("ROP", Drawn + Own(plan)), "pick-exit"));
        Assert.Equal(ReportProof.Failed, VerdictOf(ReportProof.Evaluate("ROP", Drawn + Own(plan).Replace("at the next open after a close at or above 470.25, ", string.Empty, StringComparison.Ordinal)), "pick-exit"));
        Assert.Equal(string.Empty, MarkRenderer.ShortVersionLead(null, null));
    }

    // Where the stored year holds no band above the close, the pulled sessions' turns above it are read at the store's
    // scale: a pulled high of 240 that is the highest of the ten sessions either side of it, at a scale of two, is a turn at
    // 480, and with a typical day's move of 10 a band from 475 to 480, marked as resistance and older; a turn below the close
    // is read only where the year holds no band below it either.
    // see: Older bands are read out as far as a pick's stop and target, marked older and read by nothing else
    [Fact]
    public void ASideTheStoredYearLeavesEmptyReadsTheTurnsOfThePulledHistoryMarkedOlder()
    {
        var first = new DateOnly(2024, 1, 2);
        var pulled = Enumerable.Range(0, 41)
            .Select(day => (first.AddDays(day), High: day == 20 ? 240m : 200m + (day % 3), Low: day == 30 ? 150m : 190m))
            .ToArray();

        var above = EquityBrief.Core.Report.OlderBands.Of(pulled, 2m, 441.65m, 10m, above: true, below: false);

        Assert.Equal([new EquityBrief.Core.Report.OlderBand("resistance", 475m, 480m, first.AddDays(20))], above);
        Assert.Empty(EquityBrief.Core.Report.OlderBands.Of(pulled, 2m, 441.65m, 10m, above: false, below: false));

        var both = EquityBrief.Core.Report.OlderBands.Of(pulled, 2m, 441.65m, 10m, above: true, below: true);

        Assert.Contains(both, band => band is { Role: "support", Low: 300m, High: 305m });
        Assert.Contains("<table class=\"older-bands\"" + RepeatedRows.Records(RepeatedRows.OlderBands) + ">", MarkRenderer.OlderBandsTable(both, 441.65m), StringComparison.Ordinal);
        Assert.Contains("no rule, plan or listing reads them", MarkRenderer.OlderBandsTable(both, 441.65m), StringComparison.Ordinal);
        Assert.Equal(string.Empty, MarkRenderer.OlderBandsTable([], 441.65m));
    }

    // Every fixture name's page draws each concept it marks with one value, and its masthead, its numbers and its valuation
    // carry the marks the check reads.
    [Fact]
    public async Task EveryFixtureNamesPageDrawsEachConceptWithOneValue()
    {
        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var marked = 0;

        foreach (var name in FiredNamesOn(store, NightIn(store)))
        {
            var page = await client.GetStringAsync($"/screens/name/{name}");

            Assert.Empty(EquityBrief.Core.Report.ConceptCheck.Clashes(page));
            Assert.DoesNotContain("concept-clash", page, StringComparison.Ordinal);
            marked += EquityBrief.Core.Report.ConceptCheck.Drawn(page).Count;
        }

        Assert.True(marked > 0, "No fixture page marks any concept, so the check read nothing.");
    }
}
