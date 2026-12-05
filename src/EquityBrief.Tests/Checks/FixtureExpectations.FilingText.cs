using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: 24.38a's new readings. A report's words are counted off its submission's first document with its markup
// and its hidden figures set aside, an unchanged text reads nought and a captured report against the same quarter's a year before
// reads the figure worked outside the code; the capture states how many reports it asks for and the time before its first request,
// asks nothing again for what it keeps and names what it was refused; the write stores each report's figure and nothing read
// later; and a stock's industry is the one it stood in on the day across a dated move, worked by hand.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
// see: A stock's industry as it stood is the funds' schedules' heading to 2018-09-30 and the provider's GICS industry after it
public partial class FixtureExpectations
{
    internal static readonly string[] FilingTextClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The reports' words"),
        CheckReach.Key(Scope.LimitsTable, "The stocks about to report"),
        CheckReach.Key(Scope.FailureTable, "A report the SEC refuses the words of"),
    ];

    internal static string[] FilingTextRows =>
        [.. ComponentAccess.FilingTextRows, .. SchemaColumns.FilingTextStoreRows, .. FilingTextClaims, .. Reading.ReadSurface.OnTestRows];

    static string Submission(string type, string body) =>
        $"<SEC-DOCUMENT>x\n<SEC-HEADER>header words\n</SEC-HEADER>\n<DOCUMENT>\n<TYPE>{type}\n<SEQUENCE>1\n<FILENAME>a.htm\n<TEXT>\n{body}\n</TEXT>\n</DOCUMENT>\n<DOCUMENT>\n<TYPE>EX-31\n<TEXT>an exhibit's words</TEXT>\n</DOCUMENT>";

    [Fact]
    public void AReportsWordsAreCountedOffItsFirstDocumentAndAnUnchangedTextReadsNought()
    {
        // By hand: the sales and the risks are words, the figures, the script, the hidden figures' header and the second document
        // are not, and an entity is the letter it stands for.
        var document = FilingText.MainDocument(Submission("10-Q", "<html><script>var sales = 1;</script><ix:header><ix:hidden>risks risks</ix:hidden></ix:header><p>Sales rose 12% &amp; <b>SALES</b> fell.</p><p>Risks&nbsp;rose, 3 risks.</p></html>"))!;
        var counts = FilingText.CountsOf(document);

        Assert.Equal(
            new Dictionary<string, int> { ["sales"] = 2, ["rose"] = 2, ["fell"] = 1, ["risks"] = 2 }.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            counts.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.Null(FilingText.MainDocument(Submission("8-K", "<p>words</p>")));
        Assert.NotNull(FilingText.MainDocument(Submission("10-K", "<p>words</p>")));

        // An unchanged text reads nought and one sharing no word one; and by hand, (1, 2) against (2, 1) over two words shares 4
        // of 5 x 5 under its root, so it reads 1 - 4/5.
        Assert.Equal(0, FilingText.ChangeOf(counts, counts)!.Value, 12);
        Assert.Equal(1, FilingText.ChangeOf(counts, new Dictionary<string, int> { ["other"] = 3 }));
        Assert.Equal(0.2, FilingText.ChangeOf(new Dictionary<string, int> { ["up"] = 1, ["down"] = 2 }, new Dictionary<string, int> { ["up"] = 2, ["down"] = 1 })!.Value, 12);
        Assert.Null(FilingText.ChangeOf(counts, new Dictionary<string, int>()));
    }

    static string FilingTextFixture => Path.Combine(Repository.Root, "fixtures", "filing-text-2026-12-04");

    static Dictionary<string, int> KeptWords(string accession) =>
        File.ReadAllLines(Path.Combine(FilingTextFixture, $"words-{accession}.txt")).Where(line => line.Length > 0).Select(line => line.Split(' ')).ToDictionary(pair => pair[0], pair => int.Parse(pair[1], CultureInfo.InvariantCulture), StringComparer.Ordinal);

    // Apple's 10-Q of 30 January 2026 against its 10-Q of a year before, its words as the SEC served them, the figure worked outside
    // the code.
    [Fact]
    public void ACapturedReportAgainstTheSameQuartersAYearBeforeReadsTheFigureWorkedOutsideTheCode()
    {
        using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(FilingTextFixture, "expectations", "filing-text.json")));
        var one = expected.RootElement.GetProperty("case");
        var now = KeptWords(one.GetProperty("filing").GetString()!);
        var before = KeptWords(one.GetProperty("against").GetString()!);

        Assert.Equal((one.GetProperty("words").GetInt32(), one.GetProperty("distinct").GetInt32()), (now.Values.Sum(), now.Count));
        Assert.Equal((one.GetProperty("wordsBefore").GetInt32(), one.GetProperty("distinctBefore").GetInt32()), (before.Values.Sum(), before.Count));
        Assert.Equal(one.GetProperty("change").GetDouble(), FilingText.ChangeOf(now, before)!.Value, 14);
        Assert.Equal(0, FilingText.ChangeOf(now, now)!.Value, 14);

        // The same from its own three sums: 1 - 653,965 over the root of 576,332 x 752,469.
        Assert.Equal(1 - (one.GetProperty("shared").GetInt64() / Math.Sqrt(one.GetProperty("squares").GetDouble() * one.GetProperty("squaresBefore").GetDouble())), one.GetProperty("change").GetDouble(), 14);
    }

    [Fact]
    public void AReportIsReadAgainstTheSameQuartersAYearBeforeAndAMembersFigureIsItsNewestReportFiledBeforeTheDay()
    {
        TextFiling Filed(string accession, string form, string reported, string filed, string cik = "1") => new(cik, accession, form, DateOnly.ParseExact(reported, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateOnly.ParseExact(filed, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        TextFiling[] filings =
        [
            Filed("a", "10-Q", "2017-03-31", "2017-05-01"), Filed("b", "10-Q", "2017-06-30", "2017-08-01"), Filed("c", "10-K", "2017-04-02", "2017-05-20"),
            Filed("d", "10-Q", "2018-04-07", "2018-05-02"), Filed("e", "10-Q", "2018-07-25", "2018-08-30"), Filed("f", "10-Q", "2017-04-01", "2017-05-03", cik: "2"),
        ];

        // By hand: the quarter ended 7 April 2018 is 7 days from a year past 31 March 2017's, never the annual report's, another
        // company's or the quarter after's; and one ended 25 July 2018 stands 25 days from a year past 30 June 2017, past the 20.
        Assert.Equal("a", FilingText.YearBefore(filings[3], filings)!.Accession);
        Assert.Null(FilingText.YearBefore(filings[4], filings));
        Assert.Null(FilingText.YearBefore(filings[0], filings));

        (DateOnly, double)[] changes = [(new DateOnly(2018, 5, 2), 0.1), (new DateOnly(2018, 8, 1), 0.3)];

        Assert.Null(FilingText.On(changes, new DateOnly(2018, 5, 2)));
        Assert.Equal(0.1, FilingText.On(changes, new DateOnly(2018, 5, 3)));
        Assert.Equal(0.1, FilingText.On(changes, new DateOnly(2018, 8, 1)));
        Assert.Equal(0.3, FilingText.On(changes, new DateOnly(2018, 8, 2)));
    }

    sealed class KeptFilingFeed(IReadOnlyDictionary<string, string?> openings) : IFilingTextFeed
    {
        int requests;

        public int Requests => requests;

        public Task<string?> OpeningAsync(string cik, string accession, CancellationToken cancellation = default)
        {
            Interlocked.Increment(ref requests);

            return openings.TryGetValue(accession, out var opening) ? Task.FromResult(opening) : throw new HttpRequestException("the archive refused it with 503");
        }
    }

    static void ReportFiled(TemporaryStore store, string ticker, string cik, string accession, string form, string reported, string filed) =>
        store.Execute($"INSERT INTO long_filing (ticker, cik, accession, form, items, reported, filed, run_id) VALUES ('{ticker}', '{cik}', '{accession}', '{form}', NULL, '{reported}', '{filed}', 'r');");

    [Fact]
    public async Task TheCaptureStatesItsCountAndTimeBeforeItsFirstRequestAndTheWriteStoresEachReportsFigureWhole()
    {
        using var store = new TemporaryStore().Migrated();
        using var kept = new TemporaryStore();
        var folder = Path.Combine(kept.Root, "words");

        // AAA stands in the S&P 500 throughout: a quarter of 2017, the same of 2018 and the one after it, whose year before was never
        // filed. GON left in 2017, before any figure, and NEW joined in 2019, its report of two years before never read.
        store.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('GSPC', 'AAA', '2004-12-31', NULL, 'fund', 'r'), ('GSPC', 'GON', '2004-12-31', '2017-06-01', 'fund', 'r'), ('SML', 'NEW', '2019-03-01', NULL, 'fund', 'r');");
        ReportFiled(store, "AAA", "11", "a-17", "10-Q", "2017-03-31", "2017-05-01");
        ReportFiled(store, "AAA", "11", "a-18", "10-Q", "2018-03-31", "2018-05-01");
        ReportFiled(store, "AAA", "11", "a-18b", "10-Q", "2018-06-30", "2018-08-01");
        ReportFiled(store, "AAA", "11", "a-8k", "8-K", "2018-05-01", "2018-05-01");
        ReportFiled(store, "AAA", "11", "a-19", "10-Q", "2019-03-31", "2019-05-01");
        ReportFiled(store, "GON", "12", "g-17", "10-K", "2016-12-31", "2017-02-01");
        ReportFiled(store, "NEW", "13", "n-17", "10-K", "2016-12-31", "2017-02-01");
        ReportFiled(store, "NEW", "13", "n-18", "10-K", "2017-12-31", "2018-02-01");
        ReportFiled(store, "NEW", "13", "n-19", "10-K", "2018-12-31", "2019-02-01");

        var filings = await FilingTextPull.FilingsAsync(store.DatabaseFile);

        Assert.Equal(["a-17", "a-18", "a-18b", "a-19", "n-18", "n-19"], filings.Select(one => one.Accession));

        var feed = new KeptFilingFeed(new Dictionary<string, string?>
        {
            ["a-17"] = Submission("10-Q", "<p>up down down</p>"),
            ["a-18"] = Submission("10-Q", "<p>up up down</p>"),
            ["a-18b"] = Submission("10-Q", "<p>up</p>"),
            ["n-18"] = Submission("10-K", "<p>the same words</p>"),
            ["n-19"] = Submission("10-K", "<p>the same words</p>"),
        });
        var said = new List<string>();

        // Six reports, a fifth of a second each, stated before any is asked for; the one refused named and nothing kept of it.
        Assert.Equal(6, await FilingTextPull.CaptureAsync(folder, filings, feed, line => { Assert.True(said.Count > 0 || feed.Requests == 0); said.Add(line); }));
        Assert.Equal("6 report(s) to ask the SEC for, 0 kept already, one request a report, about 1 minute(s), free", said[0]);
        Assert.Equal("11 a-19 the archive refused it with 503", File.ReadAllLines(Path.Combine(folder, FilingTextPull.RefusedFile)).Single());
        Assert.False(File.Exists(FilingTextPull.FileOf(folder, "11", "a-19")));

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 5, 3, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var printed = await FilingTextPull.WriteAsync(store.DatabaseFile, folder, "print", clock, write: false, _ => { });

        Assert.Equal((5, 2, 2, 1), (printed.Reports, printed.Figures, printed.NoneBefore, printed.NotKept));
        Assert.Equal(0L, Scalar(store, "SELECT (SELECT COUNT(*) FROM filing_text) + (SELECT COUNT(*) FROM run_log);"));

        // Asked again it asks for the refused one alone.
        Assert.Equal(1, await FilingTextPull.CaptureAsync(folder, filings, feed, said.Add));
        Assert.Contains("1 report(s) to ask the SEC for, 5 kept already", said[^1], StringComparison.Ordinal);

        // By hand: (2, 1) against (1, 2) reads 1 - 4/5, and an unchanged report nought; written whole, a second write the same rows.
        await FilingTextPull.WriteAsync(store.DatabaseFile, folder, "first", clock, write: true, _ => { });
        await FilingTextPull.WriteAsync(store.DatabaseFile, folder, "second", clock, write: true, _ => { });

        Assert.Equal(["11|a-18|a-17|0.2|second", "13|n-19|n-18|0.0|second"], Query(store, "SELECT cik || '|' || accession || '|' || against || '|' || ROUND(moved, 12) || '|' || run_id FROM filing_text ORDER BY cik;"));
        Assert.Equal(2L, Scalar(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{FilingTextPull.Stage}' AND rows_written = 2 AND network_requests = 0 AND model_calls = 0;"));
    }

    // The feed reads a submission no further than the end of its first document, wherever its answer is cut into pieces.
    [Fact]
    public async Task TheFeedReadsASubmissionNoFurtherThanItsFirstDocument()
    {
        var long1 = Submission("10-Q", "<p>" + string.Concat(Enumerable.Repeat("word ", 40_000)) + "</p>") + new string('z', 400_000);
        using var reader = new StringReader(long1);
        var read = await SecEdgarFilingTextFeed.FirstDocumentAsync(reader);

        Assert.InRange(read.Length, long1.IndexOf("</DOCUMENT>", StringComparison.Ordinal), long1.IndexOf("</DOCUMENT>", StringComparison.Ordinal) + 65_536 + 11);
        Assert.Equal(40_000, FilingText.CountsOf(FilingText.MainDocument(read)!)["word"]);
        Assert.Equal(new Uri("https://www.sec.gov/Archives/edgar/data/320193/000032019326000006/0000320193-26-000006.txt"), SecEdgarFilingTextFeed.AddressOf("0000320193", "0000320193-26-000006"));
    }

    [Fact]
    public void AStocksIndustryIsTheOneItStoodInOnTheDayAcrossADatedMove()
    {
        // By hand: filed as Machinery to the schedule of 30 June 2015 and as Software from 30 September 2015's, the provider's own
        // name after the schedules end, and moved again by the night of 5 November 2026.
        var stood = IndustryAsItStood.Of(
            [(new DateOnly(2015, 3, 31), "Machinery"), (new DateOnly(2015, 6, 30), "Machinery"), (new DateOnly(2015, 9, 30), "Software"), (new DateOnly(2018, 9, 30), "Software")],
            "Application Software",
            [(new DateOnly(2026, 10, 30), "Application Software"), (new DateOnly(2026, 11, 5), "Banks")]);

        Assert.Equal([(new DateOnly(2015, 3, 31), "Machinery"), (new DateOnly(2015, 9, 30), "Software"), (new DateOnly(2018, 10, 1), "Application Software"), (new DateOnly(2026, 11, 5), "Banks")], stood.Select(one => (one.From, one.Industry)));
        Assert.Equal("Machinery", IndustryAsItStood.On(stood, new DateOnly(2015, 2, 2)));
        Assert.Equal("Machinery", IndustryAsItStood.On(stood, new DateOnly(2015, 9, 29)));
        Assert.Equal("Software", IndustryAsItStood.On(stood, new DateOnly(2015, 9, 30)));
        Assert.Equal("Software", IndustryAsItStood.On(stood, new DateOnly(2018, 9, 30)));
        Assert.Equal("Application Software", IndustryAsItStood.On(stood, new DateOnly(2018, 10, 1)));
        Assert.Equal("Banks", IndustryAsItStood.On(stood, new DateOnly(2026, 11, 6)));
        Assert.Null(IndustryAsItStood.On([], new DateOnly(2015, 1, 2)));
    }

    // No source a rule's version pins is one 24.38a writes, so no rule's code version moves, but the recipes' grammar and the
    // readers of a stock's industry as it stood and of its reports' words, which the pin move teaching a rule's also-requires to
    // read a recipe pins on purpose.
    // see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
    [Fact]
    public void NoSourceARulesVersionPinsIsOneTheNewReadingsWrite()
    {
        Assert.Contains("src/EquityBrief.Core/Loop/Recipes.cs", RuleHooks.RecipeSources);
        Assert.Contains("src/EquityBrief.Core/Readings/IndustryAsItStood.cs", RuleHooks.RecipeSources);
        Assert.Contains("src/EquityBrief.Core/History/FilingText.cs", RuleHooks.RecipeSources);

        string[] written =
        [
            "src/EquityBrief.Core/Readings/ExpectedReport.cs",
            "src/EquityBrief.Core/Loop/IdeaGrammar.cs", "src/EquityBrief.Worker/History/FilingTextPull.cs", "src/EquityBrief.Worker/Loop/RecipeDesk.cs", "src/EquityBrief.Worker/Loop/IdeaTestRun.Premium.cs",
            "src/EquityBrief.Worker/Loop/SurvivorDesk.Premium.cs", "src/EquityBrief.Worker/Ledger/SetupLedger.SessionReadings.cs", "src/EquityBrief.Worker/Loop/PlanPointTest.cs",
        ];
        var pinned = Core.Candidates.CandidateEvaluators.All.SelectMany(evaluator => evaluator.OwnSources).Concat(Core.Candidates.CandidateEvaluator.EvaluationSources).Concat(RuleHooks.Sources).Distinct(StringComparer.Ordinal).ToArray();

        Assert.True(pinned.Length >= 30, $"Read {pinned.Length} pinned source(s), expected at least 30.");
        Assert.All(written, path => Assert.True(File.Exists(Path.Combine(Repository.Root, path)), path));
        Assert.Empty(written.Intersect(pinned, StringComparer.Ordinal));
    }
}
