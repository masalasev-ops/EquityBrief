using System.Globalization;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: 24.38a's recipe operations and the earnings premium. The industry's rank, its lead and the same season are
// each worked by hand, the panel's whole working agreeing with each figure worked alone; a recipe reads the industries as they
// stood and the reports' words over the store; the day a company is expected to report is worked from its past reports alone, one
// already made not expected again; and the premium offers every member on its day before that report, history and night alike,
// an idea of it that passes walked among no buys.
// see: The industry's rank and its lead and the same season are three recipe operations read from the session and those before it
// see: A company's next report is expected 52 weeks after the same quarter's a year before, worked from its past report days alone
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
public partial class FixtureExpectations
{
    static double?[] WithRsi(double? rsi)
    {
        var readings = new double?[LedgerReadings.Count + Recipes.Stored.Count];

        readings[RecipeRsi] = rsi;

        return readings;
    }

    [Fact]
    public void TheIndustrysRankItsLeadAndTheSameSeasonAreEachWorkedByHand()
    {
        var calendar = Weekdays(new DateOnly(2010, 1, 4), 8);
        var industries = new Dictionary<string, string> { ["A"] = "x", ["B"] = "x", ["C"] = "y", ["D"] = "z", ["L1"] = "x", ["L2"] = "x", ["L3"] = "y" };

        string? Industry(string ticker, int _) => industries.GetValueOrDefault(ticker);

        IReadOnlyList<double?[]?> Steady(double? rsi, int sessions) => [.. Enumerable.Repeat(WithRsi(rsi), sessions)];

        // The S&P 500 holds A beside L1, L2 and L3 and no bar of the fourth session.
        DateOnly[] largeDays = [.. calendar.Where((_, at) => at != 3)];
        var large = RecipePanel.Of(largeDays, new Dictionary<string, IReadOnlyList<double?[]?>> { ["A"] = Steady(1000, 7), ["L1"] = Steady(50, 7), ["L2"] = Steady(70, 7), ["L3"] = Steady(10, 7) }, Industry);
        var small = RecipePanel.Of(calendar, new Dictionary<string, IReadOnlyList<double?[]?>> { ["A"] = Steady(10, 8), ["B"] = Steady(30, 8), ["C"] = Steady(20, 8), ["D"] = Steady(40, 8), ["E"] = Steady(90, 8) }, Industry, large);

        double? At(string line, RecipePanel panel, string ticker, int session) => Recipes.Evaluate(Recipes.Parse(line).Term!, panel, ticker, session);

        // The means: x 20 of A's 10 and B's 30, y 20 and z 40. x ties y and stands below z: half of one other in two, 0.25; y the
        // same; z above both, 1. E, in no industry, none and counted in none.
        Assert.Equal([0.25, 0.25, 0.25, 1.0, (double?)null], new[] { "A", "B", "C", "D", "E" }.Select(ticker => At("industryrank(rsi)", small, ticker, 2)));
        Assert.Null(At("industryrank(rsi)", RecipePanel.Of(calendar, new Dictionary<string, IReadOnlyList<double?[]?>> { ["A"] = Steady(10, 8), ["B"] = Steady(30, 8) }, Industry), "A", 2));

        // The lead: A's industry on the S&P 500 is L1's 50 and L2's 70 with A itself left out, 60 less A's own 10, 50; B's the same
        // three with A's 1,000 in them, 1120/3 less 30; C's 10 less 20, -10; z has none there, nor has the fourth session.
        Assert.Equal(50, At("lead(rsi)", small, "A", 2));
        Assert.Equal((1120.0 / 3) - 30, At("lead(rsi)", small, "B", 2)!.Value, 9);
        Assert.Equal(-10, At("lead(rsi)", small, "C", 4));
        Assert.Null(At("lead(rsi)", small, "D", 2));
        Assert.Null(At("lead(rsi)", small, "A", 3));

        // On the S&P 500 itself the lead is read from its own members: L1's is A's 1,000 and L2's 70 less 50; L3 alone in y, none.
        Assert.Equal(535 - 50, At("lead(rsi)", large, "L1", 2));
        Assert.Null(At("lead(rsi)", large, "L3", 2));

        // The same season over three years on a run whose rsi is its place: 252, 504 and 756 sessions back and 21 on, the places
        // 559, 307 and 55 of the 790th, whose mean is 307; the 735th the first that holds all three, 504, 252 and 0.
        var long1 = RecipePanel.Of(Weekdays(new DateOnly(2010, 1, 4), 800), new Dictionary<string, IReadOnlyList<double?[]?>> { ["A"] = [.. Enumerable.Range(0, 800).Select(at => WithRsi(at))] });

        Assert.Equal(307, At("season(rsi, 3)", long1, "A", 790));
        Assert.Equal(252, At("season(rsi, 3)", long1, "A", 735));
        Assert.Null(At("season(rsi, 3)", long1, "A", 734));

        foreach (var (line, panel) in new[] { ("industryrank(rsi)", small), ("industryrank(change(rsi,5))", small), ("lead(rsi)", small), ("lead(average(rsi,5))", small), ("lead(rsi)", large), ("rank(lead(rsi),index)", small), ("season(rsi,3)", long1), ("season(change(rsi,5),3)", long1) })
        {
            var term = Recipes.Parse(line).Term!;
            var all = Recipes.All(term, panel);

            foreach (var ticker in panel.Members)
            {
                for (var at = 0; at < panel.Calendar.Count; at++)
                {
                    var alone = Recipes.Evaluate(term, panel, ticker, at);

                    Assert.Equal(alone is null, all[ticker][at] is null);
                    Assert.Equal(alone ?? 0, all[ticker][at] ?? 0, 9);
                    Assert.True(Recipes.ReadsNothingLater((one, name, place) => Recipes.Evaluate(term, one, name, place), panel, ticker, at));
                }
            }
        }
    }

    [Fact]
    public void TheNewOperationsReadAsOneLineAndWaitForTheIndustriesOrTheWordsTheyRead()
    {
        Assert.Equal("industryrank(change(rsi,21))", Recipes.Parse("IndustryRank( change(rsi , 21) )").Term!.Canonical);
        Assert.Equal("season(return_month,5)", Recipes.Parse("season( return_month , 5 )").Term!.Canonical);
        Assert.Contains("the same season is read over 3 or 5 years, not 4", Recipes.Parse("season(rsi, 4)").Why, StringComparison.Ordinal);
        Assert.Contains("nests 3 operations", Recipes.Parse("lead(change(average(rsi, 5), 21))").Why, StringComparison.Ordinal);
        Assert.Null(Recipes.Parse("lead(rsi, 5)").Term);

        IReadOnlyList<string> Needs(string line, bool industries, bool words) => Recipes.Needs(Recipes.Parse(line).Term!, industries, words);

        Assert.Equal([Recipes.IndustryAsItStood], Needs("lead(rsi)", false, true));
        Assert.Equal([Recipes.IndustryAsItStood], Needs("change(industryrank(rsi), 21)", false, true));
        Assert.Equal([Recipes.ReportsWords], Needs("rank(filing_text_change, index)", true, false));
        Assert.Empty(Needs("season(rsi, 3)", false, false));
        Assert.Empty(Needs("lead(filing_text_change)", true, true));

        // The stored reading stands after the catalogue's and moves no place of it.
        Assert.Equal(LedgerReadings.Count, Recipes.PlaceOf(Recipes.FilingTextChange));
        Assert.DoesNotContain(Recipes.FilingTextChange, LedgerReadings.All.Select(reading => reading.Column));
    }

    [Fact]
    public async Task ARecipeReadsTheIndustriesAsTheyStoodTheSp500sMembersAndTheReportsWordsOverTheStore()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = new SweepClock(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero));
        var output = new StringWriter();
        var desk = new RecipeDesk(clock, store.DatabaseFile, store.Root, output, (_, _) => Task.CompletedTask);
        var calendar = Weekdays(new DateOnly(2010, 1, 4), 30);

        RecipeSessionRows(store);

        // L stands in the S&P 500 with an rsi of 70 throughout. A and L are filed under software and B under banks to 31 January,
        // B under software from then.
        foreach (var session in calendar)
        {
            store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('GSPC', '{On(session)}', 'L', '{SetupLedger.ReadingsText(WithRsi(70)[..LedgerReadings.Count])}', '{LedgerReadings.Version}', 'build');");
        }

        Task<int> Run()
        {
            clock.UtcNow = clock.UtcNow.AddMinutes(1);

            return desk.RunAsync("SML", word: true);
        }

        foreach (var line in new[] { "lead(rsi)", "change(filing_text_change, 5)", "average(filing_text_change, 5)" })
        {
            clock.UtcNow = clock.UtcNow.AddMinutes(1);
            Assert.Equal(0, await desk.EnterAsync(line, "words", RecipeDesk.OperatorSource));
        }

        Assert.Equal(0, await Run());
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM recipe_reading;"));
        Assert.Contains("recipe 1 waits for " + Recipes.IndustryAsItStood, output.ToString(), StringComparison.Ordinal);
        Assert.Contains("recipe 2 waits for " + Recipes.ReportsWords, output.ToString(), StringComparison.Ordinal);

        var holding = 0;

        foreach (var (period, ticker, industry) in new[] { ("2009-12-31", "A", "SOFTWARE"), ("2009-12-31", "L", "SOFTWARE"), ("2009-12-31", "B", "BANKS"), ("2010-01-31", "B", "SOFTWARE") })
        {
            store.Execute($"INSERT INTO long_holding (index_code, period, holding, name, industry, ticker, matched_by, run_id) VALUES ('MID', '{period}', {holding++}, '{ticker}', '{industry}', '{ticker}', 'name', 'r');");
        }

        // A's report filed on 13 January, a tenth of its words moved, and its next on 2 February, three tenths.
        foreach (var (accession, filed, change) in new[] { ("a-1", "2010-01-13", 0.1), ("a-2", "2010-02-02", 0.3) })
        {
            store.Execute($"INSERT INTO long_filing (ticker, cik, accession, form, items, reported, filed, run_id) VALUES ('A', '11', '{accession}', '10-Q', NULL, '2009-12-31', '{filed}', 'r');");
            store.Execute(FormattableString.Invariant($"INSERT INTO filing_text (cik, accession, form, reported, filed, against, moved, run_id) VALUES ('11', '{accession}', '10-Q', '2009-12-31', '{filed}', 'x', {change}, 'r');"));
        }

        Assert.Equal(0, await Run());

        // By hand: L's 70 less A's 10 on the first session and less its 39 on the last, every one of the 30; B's, 70 less 50, from
        // Monday 1 February, the 21st session, its first in software.
        Assert.Equal(["2010-01-04|60.0", "2010-02-12|31.0"], Query(store, "SELECT session_date || '|' || value FROM recipe_reading WHERE recipe_id = 1 AND ticker = 'A' AND session_date IN ('2010-01-04', '2010-02-12') ORDER BY session_date;"));
        Assert.Equal([$"2010-02-01|{10}|20.0"], Query(store, "SELECT MIN(session_date) || '|' || COUNT(*) || '|' || MAX(value) FROM recipe_reading WHERE recipe_id = 1 AND ticker = 'B';"));

        // A report's words read from the session after it was filed: none on 13 January, a tenth from the 14th, three tenths from
        // 3 February, so a change over five sessions first reads on the 21st, nothing, and 0.2 on the five sessions from 3 February.
        Assert.Equal(["2010-01-21|17"], Query(store, "SELECT MIN(session_date) || '|' || COUNT(*) FROM recipe_reading WHERE recipe_id = 2;"));
        Assert.Equal(["2010-02-03", "2010-02-04", "2010-02-05", "2010-02-08", "2010-02-09"], Query(store, "SELECT session_date FROM recipe_reading WHERE recipe_id = 2 AND ROUND(value, 9) = 0.2 ORDER BY session_date;"));
        Assert.Equal(["2010-01-20|0.1"], Query(store, "SELECT MIN(session_date) || '|' || ROUND(value, 9) FROM recipe_reading WHERE recipe_id = 3;"));
    }

    // A run reads a year a statement and writes its figures in its table's order, so a change over five sessions reads across the
    // year's end and a chunk adds to the table's end.
    [Fact]
    public async Task ARecipesRunReadsAcrossAYearsEndAndWritesItsFiguresInTheTablesOwnOrder()
    {
        using var store = new TemporaryStore().Migrated();
        var desk = new RecipeDesk(new SweepClock(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero)), store.DatabaseFile, store.Root, TextWriter.Null, (_, _) => Task.CompletedTask);
        var calendar = Weekdays(new DateOnly(2009, 12, 28), 8);

        foreach (var (session, at) in calendar.Select((session, at) => (session, at)))
        {
            store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('SML', '{On(session)}', 'A', '{SetupLedger.ReadingsText(WithRsi(at * 2)[..LedgerReadings.Count])}', '{LedgerReadings.Version}', 'build');");
        }

        Assert.Equal(0, await desk.EnterAsync("change(rsi, 5)", "words", RecipeDesk.OperatorSource));
        Assert.Equal(0, await desk.RunAsync("SML", word: true));

        // By hand: 28 December to 6 January, the 6th to the 8th session 10 above the one five before.
        Assert.Equal(["2010-01-04|10.0", "2010-01-05|10.0", "2010-01-06|10.0"], Query(store, "SELECT session_date || '|' || value FROM recipe_reading ORDER BY session_date;"));
        Assert.Equal(
            [("A", 0, 1.0), ("B", 0, 2.0), ("B", 1, 3.0), ("A", 2, 4.0)],
            RecipeDesk.InKeyOrder(3, new Dictionary<string, double?[]> { ["B"] = [2, 3, null], ["A"] = [1, null, 4] }));
    }

    static string On(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static readonly DateOnly[] ReportedOn = [new(2025, 1, 30), new(2025, 5, 1), new(2025, 7, 31), new(2025, 10, 30)];

    [Fact]
    public void ACompanysNextReportIsExpectedFromItsPastReportsAloneAndOneAlreadyMadeIsNotExpectedAgain()
    {
        var session = new DateOnly(2026, 1, 15);

        // 52 weeks after 30 January 2025 is 29 January 2026, 10 weekdays after Thursday 15 January.
        Assert.Equal(new DateOnly(2026, 1, 29), ExpectedReport.After(ReportedOn, session));
        Assert.Equal(10, ExpectedReport.WeekdaysTo(ReportedOn, session));
        Assert.Equal(new DateOnly(2026, 4, 30), ExpectedReport.After(ReportedOn, new DateOnly(2026, 1, 29)));
        Assert.Null(ExpectedReport.After([], session));

        // A report made after the session moves nothing on it, whatever day it came, and a company whose first came after it is
        // expected on no day.
        Assert.Equal(10, ExpectedReport.WeekdaysTo([.. ReportedOn, new DateOnly(2026, 1, 20)], session));
        Assert.Null(ExpectedReport.After([new DateOnly(2026, 1, 20)], session));

        // One made on the 20th is that quarter's, come early, so the next is April's; one made 45 days before the day expected,
        // 15 December, is that quarter's and one made 46 before is not.
        Assert.Equal(new DateOnly(2026, 4, 30), ExpectedReport.After([.. ReportedOn, new DateOnly(2026, 1, 20)], new DateOnly(2026, 1, 21)));
        Assert.Equal(new DateOnly(2026, 4, 30), ExpectedReport.After([.. ReportedOn, new DateOnly(2025, 12, 15)], session));
        Assert.Equal(new DateOnly(2026, 1, 29), ExpectedReport.After([.. ReportedOn, new DateOnly(2025, 12, 14)], session));

        // The days it stands 10 weekdays before one, as the night would find them one by one.
        var days = ExpectedReport.DaysBefore(ReportedOn, 10);

        Assert.Equal([new DateOnly(2026, 1, 15), new DateOnly(2026, 4, 16), new DateOnly(2026, 7, 16), new DateOnly(2026, 10, 15)], days);

        // One whose quarter was reported early, on 15 December, stands before no report on 15 January.
        Assert.DoesNotContain(session, ExpectedReport.DaysBefore([.. ReportedOn, new DateOnly(2025, 12, 15)], 10));
        Assert.Equal(days, Enumerable.Range(0, 400).Select(new DateOnly(2025, 12, 1).AddDays).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && ExpectedReport.WeekdaysTo(ReportedOn, day) == 10));
    }

    [Fact]
    public void AStocksCrowdingIsItsLastThreeReportsThreeDaysOverTheSixtyThreeBeforeThem()
    {
        DateOnly[] sessions = Weekdays(new DateOnly(2025, 1, 6), 260);
        double[] volumes = [.. Enumerable.Repeat(100.0, 260)];
        DateOnly[] reports = [sessions[40], sessions[100], sessions[160], sessions[220]];

        foreach (var (at, traded) in new[] { (100, 300.0), (160, 200.0) })
        {
            (volumes[at - 1], volumes[at], volumes[at + 1]) = (traded, traded, traded);
        }

        // By hand: the 100th, 300 a day over 100, 3; the 160th, 200 over 6,900 in its 63, of which three sessions were 300; the
        // 220th, 100 over 6,600 in its 63, three of them 200. Their mean.
        var expected = (3 + (200 * 63 / 6900.0) + (100 * 63 / 6600.0)) / 3;

        Assert.Equal(expected, ExpectedReport.Crowding(sessions, volumes, reports, 259)!.Value, 12);
        Assert.Equal(expected, ExpectedReport.Crowding(sessions, volumes, reports, 221)!.Value, 12);

        // On the newest report's own night its session after has not come, and the 40th has no 63 sessions before it, so two stand.
        Assert.Null(ExpectedReport.Crowding(sessions, volumes, reports, 220));
    }

    const string PremiumLine = "event premium(600) 10 days before · if report_crowding above tenth 8 · buy next open · stop 2 typical days · take profit none · sell after 10 sessions · cap 5 a night by report_crowding highest";

    [Fact]
    public void AnIdeaOfThePremiumReadsItsDaysAndARecipeByItsNumberAndARecipeWaitsForItsSetup()
    {
        var premium = IdeaGrammar.Parse(PremiumLine).Line!;

        Assert.Equal((IdeaGrammar.Premium, "SML", (int?)10, PremiumLine), (premium.Family, premium.Index, premium.Before, premium.Canonical));
        Assert.Equal(PremiumLine, IdeaGrammar.Parse(PremiumLine.ToUpperInvariant().Replace(" · ", " ·  ", StringComparison.Ordinal)).Line!.Canonical);
        Assert.Contains("10 weekdays before the report expected next", premium.Words, StringComparison.Ordinal);
        Assert.Contains("stands 5, 7, 10 days before", IdeaGrammar.Parse(PremiumLine.Replace("10 days before", "6 days before", StringComparison.Ordinal)).Refused, StringComparison.Ordinal);
        Assert.Contains("on 500, 400 or 600", IdeaGrammar.Parse(PremiumLine.Replace("(600)", "(700)", StringComparison.Ordinal)).Refused, StringComparison.Ordinal);
        Assert.Contains("names the event premium", IdeaGrammar.Parse(Runs.Replace("volume_ratio", IdeaGrammar.Crowding, StringComparison.Ordinal)).Refused, StringComparison.Ordinal);
        Assert.Contains("runs on test by itself", Survivors.CannotRunYet(premium), StringComparison.Ordinal);

        // The ruling's order and its 5 a night, and the next open alone, each broken once and refused.
        foreach (var (from, to) in new[] { ("cap 5 a night", "cap 10 a night"), ("by report_crowding highest", "by report_crowding lowest"), ("by report_crowding highest", "by rsi highest"), (" · cap 5 a night by report_crowding highest", string.Empty), ("buy next open", "buy at the first zone within 5 sessions") })
        {
            var other = IdeaGrammar.Parse(PremiumLine.Replace(from, to, StringComparison.Ordinal));

            Assert.Null(other.Line);
            Assert.Equal("the event premium buys at the next open and at most 5 a night by report_crowding highest", other.Refused);
        }

        // A recipe by its number, in a condition and in the order, each read from its own run's figures.
        var recipes = IdeaGrammar.Parse(Runs.Replace("volume_ratio", "recipe_12", StringComparison.Ordinal).Replace("by strength", "by recipe_3", StringComparison.Ordinal)).Line!;

        Assert.Equal([3L, 12L], recipes.Recipes);
        Assert.Empty(premium.Recipes);
        Assert.Contains("order by no reading made by a recipe", Survivors.CannotRunYet(recipes), StringComparison.Ordinal);
        Assert.DoesNotContain("recipe", Survivors.CannotRunYet(IdeaGrammar.Parse(Runs.Replace("volume_ratio", "recipe_12", StringComparison.Ordinal)).Line!) ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("r.recipe_id = 12 AND r.index_code = setup.index_code AND r.session_date = setup.session_date AND r.ticker = setup.ticker", IdeaTestRun.SetupsSql(recipes), StringComparison.Ordinal);

        foreach (var name in new[] { "recipe_0", "recipe_01", "recipe_", "recipe_x", "recipe_-1" })
        {
            Assert.Null(IdeaGrammar.Parse(Runs.Replace("volume_ratio", name, StringComparison.Ordinal)).Line);
        }
    }

    // The ideas registered before any was tested: 30 lines the grammar reads as they are written, the stocks about to report on
    // each index at each day, with the crowding and without, and each of the four recipes on one setup of each index.
    [Fact]
    public void TheIdeasOfTheNewReadingsAreThirtyLinesTheGrammarReadsAsWritten()
    {
        string[] written = [.. File.ReadAllLines(Path.Combine(Repository.Root, "tools", "remedies", "2026-12-04-24.38-the-new-readings-ideas.list")).Where(line => line.Length > 0 && !line.StartsWith('#'))];
        var lines = written.Select(line => IdeaGrammar.Parse(line).Line!).ToArray();

        Assert.Equal(30, lines.Length);
        Assert.Equal(written, lines.Select(line => line.Canonical));
        Assert.Equal(30, written.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            from index in new[] { "GSPC", "MID", "SML" } from days in IdeaGrammar.DaysBefore from conditions in new[] { 0, 1 } select (index, (int?)days, conditions),
            lines.Where(line => line.Before is not null).Select(line => (line.Index, line.Before, line.Conditions.Count)));
        Assert.Equal(
            from recipe in new[] { 1L, 2L, 3L, 4L } from index in new[] { "GSPC", "MID", "SML" } select (recipe, index),
            lines.Where(line => line.Before is null).Select(line => (line.Recipes.Single(), line.Index)));
    }

    // The weekdays from 2024 to 21 January 2026, the 6th before the report expected on the 29th.
    static DateOnly[] PremiumSessions => [.. Enumerable.Range(0, 800).Select(new DateOnly(2024, 1, 1).AddDays).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && day <= new DateOnly(2026, 1, 21))];

    static string PremiumReadings()
    {
        var readings = new double?[LedgerReadings.Count];

        readings[LedgerReadings.IndexOf("move_share")] = 0.02;
        readings[LedgerReadings.IndexOf("company_value")] = 1_000_000_000;

        return SetupLedger.ReadingsText(readings);
    }

    [Fact]
    public async Task ThePremiumOffersEveryMemberOnItsDayBeforeTheReportExpectedOverTheLongHistory()
    {
        using var store = new TemporaryStore().Migrated();
        var sessions = PremiumSessions;
        var text = PremiumReadings();

        // AAA holds its four reports of 2025 and BBB none.
        foreach (var ticker in new[] { "AAA", "BBB" })
        {
            store.Execute($"INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES ('SML', '{ticker}', '2004-12-31', NULL, 'fund', 'r');");
            store.Execute("INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES " + string.Join(", ", sessions.Select(day => $"('{ticker}', '{On(day)}', '100', '101', '99', '100', '100', 1000, 'r')")) + ";");
            store.Execute("INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES " + string.Join(", ", sessions.Select(day => $"('SML', '{On(day)}', '{ticker}', '{text}', '{LedgerReadings.Version}', 'build')")) + ";");
        }

        foreach (var day in ReportedOn)
        {
            store.Execute($"INSERT INTO long_print (ticker, event_date, timing, read_from, run_id) VALUES ('AAA', '{On(day)}', 'after', 'provider', 'r');");
        }

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('AAA', '2026-01-21', '100', '101', '99', '100', 1000, 'eod', '2026-01-21T22:00:00Z');");

        var run = new IdeaTestRun(FixedClock.At(new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile, store.Root, TextWriter.Null);

        // By hand: AAA stands 10 weekdays before the report expected on 29 January 2026 on the 15th alone, its April's and later days
        // past the history; its three last reports each traded as its usual day, so its crowding reads 1 and the cut above the 8th
        // tenth, of one figure, keeps none of it, where a line with no condition buys it. The 7th before stands on the 20th, and the
        // 5th on the 22nd, past the history.
        Assert.Equal((1, 0), await Measured(PremiumLine));
        Assert.Equal((1, 1), await Measured(PremiumLine.Replace(" · if report_crowding above tenth 8", string.Empty, StringComparison.Ordinal)));
        Assert.Equal((1, 1), await Measured(PremiumLine.Replace(" · if report_crowding above tenth 8", string.Empty, StringComparison.Ordinal).Replace("10 days before", "7 days before", StringComparison.Ordinal)));
        Assert.Equal((0, 0), await Measured(PremiumLine.Replace("10 days before", "5 days before", StringComparison.Ordinal)));

        async Task<(int, int)> Measured(string line)
        {
            var (_, _, offered, bought) = await run.MeasureAsync(line);

            return (offered, bought);
        }

        // A premium setup's plan: its stop the line's 2 typical days of 2% each under an entry of 1, 0.96, none where its typical
        // move is not read.
        var idea = IdeaGrammar.Parse(PremiumLine).Line!;
        var member = new PlanPointTest.FlaggedSetup("every member", "AAA", new DateOnly(2026, 1, 15), 0, 0, null, null, 0, 1e9);
        var read = IdeaTestRun.PremiumOf(idea, member, new IdeaSetup("AAA", member.Session, new Dictionary<string, double> { ["move_share"] = 0.02 }), 1.4, _ => null)!.Value;

        Assert.Equal((IdeaGrammar.Premium, 1.0, 10), (read.Flagged.Family, read.Flagged.Entry, read.Flagged.Cap));
        Assert.Equal(0.96, read.Flagged.Stop, 12);
        Assert.Equal(1.4, read.Setup.Readings[IdeaGrammar.Crowding]);
        Assert.Null(IdeaTestRun.PremiumOf(idea, member, new IdeaSetup("AAA", member.Session, new Dictionary<string, double>()), 1.4, _ => null));
    }

    [Fact]
    public async Task APassedPremiumIsWalkedOnItsNightFromTheEarningsCalendarAloneAndItsPicksAreStoredAmongNoBuys()
    {
        using var store = new TemporaryStore().Migrated();
        var sessions = PremiumSessions.Where(day => day >= new DateOnly(2025, 1, 2) && day <= new DateOnly(2026, 1, 15)).ToArray();
        var line = Survivor(PremiumLine);
        var cuts = new Dictionary<string, double[]> { [IdeaGrammar.Crowding] = [0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1, 1.2, 1.3] };

        store.Execute("INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES ('2026-01-13T00:00:00Z', 'the operator', 'SML', 'premium', 'w', 'l', 'passed', 'y', '2026-01-13', 'r');");
        store.Execute("INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source) VALUES ('SML', 'breakout', '2026-01-15', 600, 0, 0, 'night');");

        // AAA trades 5 times its usual on the three days around each report and BBB as usual; both stand 10 weekdays before 29
        // January. CCC, crowded the same, reported a day later each time, so it stands 11 before.
        foreach (var (ticker, late, crowd) in new[] { ("AAA", 0, 5), ("BBB", 0, 1), ("CCC", 1, 5) })
        {
            var reports = ReportedOn.Select(day => day.AddDays(late)).ToArray();
            var near = reports.Select(day => Array.BinarySearch(sessions, day)).SelectMany(at => new[] { at - 1, at, at + 1 }).ToHashSet();

            store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES "
                + string.Join(", ", sessions.Select((day, at) => $"('{ticker}', '{On(day)}', '100', '101', '99', '100', {(near.Contains(at) ? 1000 * crowd : 1000)}, 'eod', '{On(day)}T22:00:00Z')")) + ";");
            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('{ticker}', '2026-01-15', 'atr14', 2.0, 14);");
            store.Execute($"INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES ('SML', '2026-01-15', '{ticker}', '{PremiumReadings()}', 'p');");

            foreach (var day in reports)
            {
                store.Execute($"INSERT INTO calendar (ticker, event_date, kind, timing, detail, observed_at) VALUES ('{ticker}', '{On(day)}', 'earnings', 'after', '{{}}', '2026-01-01T00:00:00Z');");
            }
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 1, 15, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new SurvivorDesk(clock, store.DatabaseFile, store.Root);
        var admitted = await desk.AdmitAsync(1, line, cuts, new DateOnly(2026, 1, 13), "test-admit");

        Assert.Equal(Survivors.Queued, admitted.Outcome);
        Assert.Contains("runs on test by itself", admitted.Why, StringComparison.Ordinal);
        Assert.Equal("1 survivor(s) queued walked, 1 pick(s) stored among no buys, 0 registered", await desk.NightAsync("night-1"));
        Assert.Equal(["2026-01-15|AAA|100|2.0"], Query(store, "SELECT session_date || '|' || ticker || '|' || last_close || '|' || typical_move FROM survivor_pick;"));
        Assert.Equal(0L, Scalar(store, "SELECT COUNT(*) FROM candidate_register;"));
        Assert.DoesNotContain(Core.Components.Store.LongPrint, SurvivorDesk.Access.Stores.Select(touch => touch.Store));
    }
}
