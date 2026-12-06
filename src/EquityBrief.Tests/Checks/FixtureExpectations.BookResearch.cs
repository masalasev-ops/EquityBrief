using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: 24.37b, the books in the loop. The researcher's ask for a book idea answers one closed object code
// writes the line from, its prompt holding no ticker, date or later year's figure; a week's books are those that waited and
// each index's answer, a repeat held; the book ideas and the rule ideas of one run are read in one step-down, worked by hand;
// the week tests its books beside its rule ideas and writes their asks, lists and outcomes; and a book that passed where its
// index's Quality step runs no rule queues and runs each night on an account of its own, its worth, its benchmark and its
// leaders stored once and worked by hand.
// see: The researcher asks for one book idea an index a week from the books' failure lists, tested beside the ten rule ideas
// see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
public partial class FixtureExpectations
{
    internal static readonly string[] BookResearchClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The researcher's books"),
        CheckReach.Key(Scope.LimitsTable, "The books' grammar"),
    ];

    internal static string[] BookResearchRows => [.. ComponentAccess.BookTestRows, .. SchemaColumns.SurvivorBookStoreRows, .. BookResearchClaims];

    const string BookAnswered =
        """{"has_idea": true, "reading_1": "rsi", "reading_1_weight": "1", "reading_1_first": "highest", "reading_2": "none", "reading_2_weight": "1", "reading_2_first": "highest", "reading_3": "none", "reading_3_weight": "1", "reading_3_first": "highest", "hold": "5", "stop": "none", "take_profit": "none", "multiple": "2", "reshuffle": "weekly", "reason": "The books lose where momentum has faded."}""";

    const string BookAnsweredLine = "book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle weekly";

    [Fact]
    public void ABookAnswerIsReadIntoTheLineCodeWritesAndOneOutsideTheGrammarIsRefusedWithItsCause()
    {
        var read = BookPrompt.Read(BookAnswered, "stop", "SML");

        Assert.Equal((BookAnsweredLine, "The books lose where momentum has faded.", false, null), (read.Idea!.Line.Canonical, read.Idea.Reason, read.None, read.Cause));
        Assert.Equal((null, true, null), (BookPrompt.Read("""{"has_idea": false}""", "stop", "SML").Idea, BookPrompt.Read("""{"has_idea": false}""", "stop", "SML").None, BookPrompt.Read("""{"has_idea": false}""", "stop", "SML").Cause));

        string Changed(string from, string to)
        {
            Assert.Contains(from, BookAnswered, StringComparison.Ordinal);

            return BookAnswered.Replace(from, to, StringComparison.Ordinal);
        }

        // Two readings, the second lowest first; a reading named twice passed over; a take-profit standing only over a stop.
        Assert.Equal(
            "book 500 · rank by beta 3 lowest, rsi 1 highest · hold 20 · stop 2 typical days · take profit half at 2 risks · reshuffle quarterly",
            BookPrompt.Read(Changed("\"reading_2\": \"none\", \"reading_2_weight\": \"1\", \"reading_2_first\": \"highest\"", "\"reading_2\": \"beta\", \"reading_2_weight\": \"3\", \"reading_2_first\": \"lowest\"")
                .Replace("\"hold\": \"5\", \"stop\": \"none\", \"take_profit\": \"none\"", "\"hold\": \"20\", \"stop\": \"2\", \"take_profit\": \"half\"", StringComparison.Ordinal)
                .Replace("\"weekly\"", "\"quarterly\"", StringComparison.Ordinal), "stop", "GSPC").Idea!.Line.Canonical);
        Assert.Equal(BookAnsweredLine, BookPrompt.Read(Changed("\"reading_2\": \"none\"", "\"reading_2\": \"rsi\""), "stop", "SML").Idea!.Line.Canonical);

        foreach (var (answer, cause) in new[]
        {
            (Changed("\"reading_1\": \"rsi\"", "\"reading_1\": \"none\""), ResearchPrompt.NotInGrammar),
            (Changed("\"reading_1\": \"rsi\"", "\"reading_1\": \"made_up\""), ResearchPrompt.NotInGrammar),
            (Changed("\"hold\": \"5\"", "\"hold\": \"7\""), ResearchPrompt.NotInGrammar),
            (Changed("\"take_profit\": \"none\"", "\"take_profit\": \"whole\""), ResearchPrompt.NotInGrammar),
            (Changed("has faded", "has faded in 3 weeks"), ResearchPrompt.HoldsDigit),
            (Changed("The books lose where momentum has faded.", " "), ResearchPrompt.NoReason),
            ("I would hold the strongest", ReleaseAnswers.NotOneObject),
            (string.Empty, ReleaseAnswers.Empty),
        })
        {
            var refused = BookPrompt.Read(answer, "stop", "SML");

            Assert.Equal((null, cause), (refused.Idea, refused.Cause));
        }

        Assert.Equal(ReleaseAnswers.CutOff, BookPrompt.Read(BookAnswered, ReleaseAnswers.BudgetReached, "SML").Cause);

        // The schema: every key required and nothing else admitted, each part the books' grammar's own list, and the sentence
        // under the pattern the runtime holds.
        var schema = BookPrompt.Schema();
        var properties = schema["properties"]!.AsObject();

        Assert.Equal(properties.Select(property => property.Key), schema["required"]!.AsArray().Select(key => key!.GetValue<string>()));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal((IdeaGrammar.Readings.Count, IdeaGrammar.Readings.Count + 1, 3, 4), (
            properties["reading_1"]!["enum"]!.AsArray().Count, properties["reading_2"]!["enum"]!.AsArray().Count, properties["hold"]!["enum"]!.AsArray().Count, properties["reshuffle"]!["enum"]!.AsArray().Count));
        Assert.Equal("^[^0-9]*$", properties["reason"]!["pattern"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheBooksPromptHoldsEachBooksListsAndNoTickerNoDateAndNoFigureOfTheLaterYears()
    {
        using var store = new TemporaryStore().Migrated();

        // A quality holding of 2010 that made less than its benchmark, one bought since the restart that made more, and a book the
        // notebook holds whose later points, +0.4321, the researcher may not see.
        store.Execute("INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, cap, result, edge, end, settled, source, pin, last_end, last_settled, run_id, rsi) VALUES ('SML', 'quality', 'ZQXW', '2010-03-01', 'r', 1, 1, '100', '0', 252, -0.1, -0.2, 'cap', 1, 'long', 'p', 'cap', 1, 'r', 21.5);");
        store.Execute("INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, result, end, settled, source, pin, edge, rsi) VALUES ('SML', 'quality', 'QWZX', '2026-11-17', 'r', 1, 1, '100', '0', NULL, NULL, 252, 0.1, 'cap', 1, 'night', 'p', 0.05, 38.25);");
        // One bought before the restart, which no list reads.
        store.Execute("INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, result, end, settled, source, pin, edge, rsi) VALUES ('SML', 'quality', 'OLDR', '2026-11-02', 'r', 1, 1, '100', '0', NULL, NULL, 252, 0.1, 'cap', 1, 'night', 'p', -0.05, 38.25);");
        store.Execute($"INSERT INTO notebook (entered_at, source, index_code, family, words, line, early_picks, early_edge, late_picks, late_edge, verdict, why, tested_on, run_id) VALUES ('2026-11-22T00:00:00Z', 'the operator', 'SML', 'book', 'w', '{BookAnsweredLine}', 100, 0.07, 90, 0.4321, 'failed', 'Reached 1 in 7.', '2026-11-20', 'r');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 6, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        using var models = new ModelsFolder();
        var settings = ReadingProfile(models.Root);
        var researcher = new Researcher(new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => "{}"), settings), _ => Reply("{}")), settings, clock, store.DatabaseFile, store.Root, NoWait);
        var input = await researcher.BookInputAsync("SML");
        var quality = input.Books.Single(book => book.Family == "quality");
        var prompt = BookPrompt.For(input);

        Assert.Equal(["heavyweight", "quality", "improving"], input.Books.Select(book => book.Family));
        Assert.Equal((1, 1, 1, 0), (quality.EarlyHoldings, quality.EarlyLosers, quality.LiveHoldings, quality.LiveLosers));
        Assert.StartsWith("Index: the S&P 600.\n", prompt, StringComparison.Ordinal);
        Assert.Contains("Quality at a fair price: where its losers gather over the early years, of its 1 past holdings, 1 losers:\n", prompt, StringComparison.Ordinal);
        Assert.Contains($"- {BookAnsweredLine} | the early years, points a month: +0.07 | the later years: failed\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("ZQXW", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("QWZX", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("0.43", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("1 in 7", prompt, StringComparison.Ordinal);
        Assert.Empty(Regex.Matches(prompt, @"(?<![0-9])(19|20)[0-9]{2}(?![0-9])"));
        Assert.All(new[] { "GSPC", "MID", "SML" }, index => Assert.Empty(Regex.Matches(BookPrompt.For(Researcher.ConstructedBooks(index)), @"(?<![0-9])(19|20)[0-9]{2}(?![0-9])")));
    }

    [Fact]
    public void AWeeksBooksAreThoseThatWaitedAndEachIndexsAnswerAndAreReadWithTheRuleIdeasInOneStepDown()
    {
        ResearchBookIdea Idea(string line) => new(BookGrammar.Parse(line).Line!, "A sentence.");

        var waited = BookAnsweredLine.Replace("hold 5", "hold 10", StringComparison.Ordinal);
        var other = BookAnsweredLine.Replace("book 600", "book 400", StringComparison.Ordinal);
        var chosen = Researcher.ChooseBooks([(waited, "Waited.", "SML")], [("MID", Idea(other)), ("SML", Idea(waited)), ("GSPC", Idea(BookAnsweredLine.Replace("book 600", "book 500", StringComparison.Ordinal)))], new HashSet<string>(StringComparer.Ordinal) { other });

        Assert.Equal(
            [(waited, Researcher.Tested), (other, Researcher.Held), (waited, Researcher.Held), (BookAnsweredLine.Replace("book 600", "book 500", StringComparison.Ordinal), Researcher.Tested)],
            chosen.Select(one => (one.Line, one.Outcome)));
        Assert.All(chosen, one => Assert.Equal(BookGrammar.Family, one.Family));

        // Twelve blocks each: a book every block of which sums +1, and a rule idea whose last block sums -1 and the rest +1, 10 in
        // all. Read alone the book is reached by one arrangement of the 4,096; read together a second arrangement, the one that
        // flips the last block alone, puts the rule idea at 12, so the book reads 2 in 4,096 and the rule idea its own 13, the 12
        // arrangements one flip from all twelve up and that one.
        IdeaFigures Of(double last) => new(60, 0.2, 120, 0.2, [.. Enumerable.Range(0, 12).Select(block => (block, block == 11 ? last : 1.0))]);

        var (rules, books) = IdeaTester.Together([Of(-1)], [Of(1)]);

        Assert.Equal((1.0 / 4096, IdeaTester.Passed), (IdeaTester.Together([], [Of(1)]).Books.Single().Adjusted!.Value, IdeaTester.Together([], [Of(1)]).Books.Single().Verdict));
        Assert.Equal((13.0 / 4096, 2.0 / 4096), (rules.Single().Adjusted!.Value, books.Single().Adjusted!.Value));
        Assert.Equal((IdeaTester.NearMiss, IdeaTester.Passed), (rules.Single().Verdict, books.Single().Verdict));
    }

    // The constructed book's members over the store: their readings on every session of a table, their prices and, where the
    // long history reads them, their spans.
    static void BookStored(TemporaryStore store, string readingsTable, string barTable)
    {
        var panel = BookConstructed();
        var rsi = LedgerReadings.IndexOf("rsi");
        var offset = readingsTable == "ledger_reading" ? new DateOnly(2026, 10, 5).DayNumber - panel.Calendar[0].DayNumber : 0;

        foreach (var member in panel.Members)
        {
            for (var at = 0; at < panel.Calendar.Length; at++)
            {
                var readings = new double?[LedgerReadings.Count];

                readings[rsi] = member.Readings["rsi"][at];

                var on = panel.Calendar[at].AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var (column, value) = readingsTable == "session_reading" ? (", source", ", 'build'") : (string.Empty, string.Empty);

                store.Execute($"INSERT INTO {readingsTable} (index_code, session_date, ticker, readings, pin{column}) VALUES ('SML', '{on}', '{member.Ticker}', '{SetupLedger.ReadingsText(readings)}', '{LedgerReadings.Version}'{value});");
                store.Execute(barTable == "bar"
                    ? string.Create(CultureInfo.InvariantCulture, $"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('{member.Ticker}', '{on}', '{member.Open[at]}', '{member.High[at]}', '{member.Low[at]}', '{member.Close[at]}', 1000, 'eod', '{on}T22:00:00Z');")
                    : string.Create(CultureInfo.InvariantCulture, $"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES ('{member.Ticker}', '{on}', '{member.Open[at]}', '{member.High[at]}', '{member.Low[at]}', '{member.Close[at]}', '{member.Close[at]}', 1000, 'r');"));
            }

            if (barTable == "long_bar")
            {
                store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', '{member.Ticker}', '2004-12-31', NULL, 'fund', 'r');");
            }
        }
    }

    [Fact]
    public async Task AWeekTestsItsBookBesideItsRuleIdeasAndWritesItsAsksItsListsAndWhatBecameOfIt()
    {
        using var store = new TemporaryStore().Migrated();
        using var models = new ModelsFolder();

        BookStored(store, "session_reading", "long_bar");

        // Forty quality holdings of 2010, the twenty in the lowest rsi the losers, so its lowest three tenths are listed.
        for (var at = 0; at < 200; at++)
        {
            store.Execute(string.Create(CultureInfo.InvariantCulture, $"INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, cap, result, edge, end, settled, source, pin, last_end, last_settled, run_id, rsi) VALUES ('SML', 'quality', 'Q{at}', '2010-03-01', 'r', 1, 1, '100', '0', 252, 0, {(at < 60 ? -0.2 : 0.2)}, 'cap', 1, 'long', 'p', 'cap', 1, 'r', {at});"));
        }

        // A book an earlier week left waiting, tested this week beside the one answered.
        var waited = BookAnsweredLine.Replace("hold 5", "hold 10", StringComparison.Ordinal);

        store.Execute($"INSERT INTO research_idea (run_id, index_code, family, rank, line, reason, outcome, notebook_id, written_at) VALUES ('before', 'SML', 'book', 1, '{waited}', 'Waited.', 'waiting', NULL, '2026-11-29T15:00:00Z');");

        var settings = ReadingProfile(models.Root);
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 6, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new LocalRun(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => Runtime("local-reading-probe-answered.json")), settings), settings, clock, store.DatabaseFile, store.Root, NoWait).PinAsync(TextWriter.Null);

        // The S&P 600's books answer one book, the S&P 400's one that cannot be read, asked once more, and every other ask none.
        var answering = new IdeaAnsweringFeed(ReadingFeedOver(AnsweringRuntime(loaded: true, chat: _ => throw new InvalidOperationException("the answers are the test's own")), settings), request =>
            request.Text.StartsWith("Index: the S&P 600.", StringComparison.Ordinal) ? Reply(BookAnswered)
            : request.Text.StartsWith("Index: the S&P 400.", StringComparison.Ordinal) ? Reply("not one object")
            : Reply("""{"has_idea": false}"""));

        await new Researcher(answering, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(TextWriter.Null);

        // By hand: twelve setups, three indices' books, and the S&P 400's asked twice.
        Assert.Equal(12 + 3 + 1, answering.Requests);
        Assert.Equal(4, answering.Asked.Count(request => request.Instruction == BookPrompt.Instruction));
        Assert.Equal(["GSPC|answered|", "MID|refused|" + ReleaseAnswers.NotOneObject, "SML|answered|"], Query(store, "SELECT index_code || '|' || outcome || '|' || COALESCE(cause, '') FROM research_ask WHERE family = 'book' ORDER BY index_code;"));
        Assert.Equal(["SML|quality|rsi|0|200|60|60"], Query(store, "SELECT index_code || '|' || family || '|' || reading || '|' || highest || '|' || picks || '|' || losers || '|' || losers_in_band FROM research_failure;"));
        Assert.Equal(
            [$"SML|book|1|{waited}|tested|failed|the researcher", $"SML|book|2|{BookAnsweredLine}|tested|failed|the researcher"],
            Query(store, "SELECT i.index_code || '|' || i.family || '|' || i.rank || '|' || i.line || '|' || i.outcome || '|' || n.verdict || '|' || n.source FROM research_idea i JOIN notebook n ON n.id = i.notebook_id ORDER BY i.rank;"));
        Assert.Contains("12 of 12 setups answered, 0 idea(s) tested, 0 waiting, 0 the notebook held; 2 of 3 indices' books answered, 2 book(s) tested", Query(store, $"SELECT detail FROM run_log WHERE stage = '{Researcher.Stage}';").Single(), StringComparison.Ordinal);

        // The next week the notebook holds it, so it is placed as held and tested no second time.
        clock = FixedClock.At(new DateTimeOffset(2026, 12, 13, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        await new Researcher(answering, settings, clock, store.DatabaseFile, store.Root, NoWait).RunAsync(TextWriter.Null);

        Assert.Equal(["waiting", "tested", "tested", "held"], Query(store, "SELECT outcome FROM research_idea ORDER BY written_at, rank;"));
        Assert.Equal(2L, Scalar(store, "SELECT COUNT(*) FROM notebook;"));
    }

    [Fact]
    public async Task ABookReadBesideAWeeksRuleIdeasTakesTheirLuckIntoAccountAndOneThatPassesJoinsTheQueue()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 6, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var run = new BookTestRun(clock, store.DatabaseFile, store.Root, TextWriter.Null);
        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal) { ["rsi"] = [5, 10, 20, 30, 40, 50, 60, 70, 80] };

        IdeaFigures Of(double last) => new(160, 0.2, 90, 0.2, [.. Enumerable.Range(0, 12).Select(block => (block, block == 11 ? last : 1.0))]);

        BookWalkRead Walked(string line, double last) => new(BookGrammar.Parse(line).Line!, new BookWalked([], 0.5, [], []), Of(last), cuts, new DateOnly(2026, 12, 4));

        // By hand, as the step-down of the two: alone a book every block of which is up reads 1 in 4,096 and beside a rule idea
        // whose last block is down 2 in 4,096, each under the bar of 1 in 1,040; one whose last block is down reads 13 in 4,096.
        await run.WriteAsync([Walked(BookAnsweredLine, 1)], "the researcher", [Of(-1)]);

        Assert.Equal(["passed|2"], Query(store, "SELECT verdict || '|' || CAST(ROUND(adjusted * 4096) AS INTEGER) FROM notebook;"));
        Assert.Equal([$"SML|book|{BookAnsweredLine}|2026-12-04|queued|{Survivors.BookWaits}"], Query(store, "SELECT s.index_code || '|' || s.family || '|' || s.line || '|' || s.passed_on || '|' || t.state || '|' || t.why FROM survivor s JOIN survivor_state t ON t.survivor_id = s.id;"));

        run = new BookTestRun(FixedClock.At(new DateTimeOffset(2026, 12, 13, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null);
        await run.WriteAsync([Walked(BookAnsweredLine.Replace("hold 5", "hold 20", StringComparison.Ordinal), -1)], "the researcher");

        Assert.Equal(["near miss|13"], Query(store, "SELECT verdict || '|' || CAST(ROUND(adjusted * 4096) AS INTEGER) FROM notebook WHERE id = 2;"));
        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM survivor;"));

        // The week hands the books' figures to the rule ideas' run and theirs to the books', so each side is read with the other.
        var researcher = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Loop", "Researcher.cs"));
        var rules = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Loop", "IdeaTestRun.cs"));

        Assert.Contains("alongside: [.. booksWalked.Select(one => one.Figures)]", researcher, StringComparison.Ordinal);
        Assert.Contains("bookRun.WriteAsync(booksWalked, \"the researcher\", beside, cancellation)", researcher, StringComparison.Ordinal);
        Assert.Contains("IdeaTester.Together(figures, alongside ?? []).Rules", rules, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APassedBookQueuesAndRunsEachNightOnAnAccountOfItsOwnItsLeadersStoredFromItsFirstNight()
    {
        using var store = new TemporaryStore().Migrated();
        var line = BookGrammar.Parse(BookAnsweredLine).Line!;

        BookStored(store, "ledger_reading", "bar");
        store.Execute("INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-10-30T00:00:00Z', 'the researcher', 'SML', 'book', 'w', 'l', 'passed', 'y', '2026-10-30', 'r');");

        // The members' rsi, 10 to 60 in order but for A and B swapped, cut so each stands in a tenth of its own.
        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal) { ["rsi"] = [5, 10, 20, 30, 40, 50, 60, 70, 80] };
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 4, 1, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new SurvivorDesk(clock, store.DatabaseFile, store.Root);
        var passedOn = Query(store, "SELECT DISTINCT session_date FROM bar ORDER BY session_date LIMIT 1 OFFSET 20;").Single();
        var passed = DateOnly.ParseExact(passedOn, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var admitted = await desk.AdmitBookAsync(1, line, cuts, passed, "admit");

        Assert.Equal((Survivors.Queued, (string?)null, Survivors.BookWaits), (admitted.Outcome, admitted.Retires, admitted.Why));
        Assert.Equal(["SML|book|queued"], Query(store, "SELECT s.index_code || '|' || s.family || '|' || t.state FROM survivor s JOIN survivor_state t ON t.survivor_id = s.id;"));

        // 25 sessions stand from the night it passed, each written once; the five highest rsi lead every night, A above B.
        Assert.Equal("no night's setups are stored, so no survivor was walked; 1 book(s) queued walked, 25 night(s) written, 0 registered", await desk.NightAsync("night-1"));
        Assert.Equal(25L, Scalar(store, "SELECT COUNT(*) FROM survivor_book_night;"));
        Assert.Equal(["[\"F\",\"E\",\"D\",\"C\",\"A\"]"], Query(store, "SELECT DISTINCT leaders FROM survivor_book_night;"));

        // By hand: 1 at its first night, in cash; bought at the next open at a tenth each of the account at 100, paying half the
        // published spread, so half in stocks and worth 1 less the five buys' cost, nothing moving after but D's and E's days,
        // which close at 100; a reshuffle on its first night and every fifth after.
        var first = Query(store, "SELECT worth || '|' || benchmark || '|' || invested || '|' || reshuffled FROM survivor_book_night ORDER BY session_date LIMIT 2;");

        Assert.Equal("1.0|1.0|0.0|1", first[0]);
        Assert.Equal(1 - (5 * BookWalk.CostOf(0.001, 100, double.NaN)), double.Parse(first[1].Split('|')[0], CultureInfo.InvariantCulture), 12);
        Assert.Equal("1.0", first[1].Split('|')[1]);
        Assert.InRange(double.Parse(first[1].Split('|')[2], CultureInfo.InvariantCulture), 0.4999, 0.5003);
        Assert.Equal(["1", "0", "0", "0", "0", "1"], Query(store, "SELECT reshuffled FROM survivor_book_night ORDER BY session_date LIMIT 6;").Select(value => value.ToString()));

        // A second book with a stop: its typical moves stand from the sessions before it passed, so it buys at its first reshuffle.
        await desk.AdmitBookAsync(2, BookGrammar.Parse(BookAnsweredLine.Replace("stop none", "stop 2 typical days", StringComparison.Ordinal)).Line!, cuts, passed, "admit-2");

        // Run again, it writes nothing twice; and the table takes inserts alone.
        Assert.EndsWith("2 book(s) queued walked, 25 night(s) written, 0 registered", await desk.NightAsync("night-2"), StringComparison.Ordinal);
        Assert.InRange(double.Parse(Query(store, "SELECT invested FROM survivor_book_night WHERE survivor_id = 2 ORDER BY session_date LIMIT 1 OFFSET 1;").Single(), CultureInfo.InvariantCulture), 0.4999, 0.5003);

        foreach (var write in new[] { "UPDATE survivor_book_night SET worth = 2;", "DELETE FROM survivor_book_night;" })
        {
            Assert.Throws<SqliteException>(() => store.Execute(write));
        }
    }

    // The line given by hand, refused where the grammar cannot read it and passed over where the notebook holds it.
    [Fact]
    public async Task ABookGivenByHandIsTestedOnceAndOneOutsideTheGrammarIsRefused()
    {
        using var store = new TemporaryStore().Migrated();

        BookStored(store, "session_reading", "long_bar");

        var said = new StringWriter();
        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 6, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var run = new BookTestRun(clock, store.DatabaseFile, store.Root, said);

        Assert.Equal(2, await run.LinesAsync([BookAnsweredLine.Replace("hold 5", "hold 7", StringComparison.Ordinal)], "the operator"));
        Assert.Equal(2, await run.LinesAsync([BookAnsweredLine], "someone else"));
        Assert.Equal(0, await run.LinesAsync([BookAnsweredLine], "the operator", measure: true));
        Assert.Contains("book-test: measured 1 book(s) in ", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(0L, Scalar(store, "SELECT (SELECT COUNT(*) FROM notebook) + (SELECT COUNT(*) FROM run_log);"));
        Assert.Equal(0, await run.LinesAsync([BookAnsweredLine], "the operator"));
        Assert.Equal(2, await run.LinesAsync([BookAnsweredLine], "the operator"));
        Assert.Contains("book-test: refused, a book holds 5, 10 or 20", said.ToString(), StringComparison.Ordinal);
        Assert.Contains($"book-test: the notebook already holds this book, tested 2005-03-04: {BookAnsweredLine}", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM notebook;"));
    }
}
