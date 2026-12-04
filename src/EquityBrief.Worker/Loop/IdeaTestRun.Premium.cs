using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using EquityBrief.Data;
using EquityBrief.Worker.Ledger;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// From 24.38 the earnings premium's event in the one tester: every member of the index on each day it stood the line's weekdays
// before the report expected next, worked from its past report days alone, with how its past reports crowded its trading, its
// readings as the every-session table holds them and a stop of the line's own typical days, which its results are read in.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
// see: A company's next report is expected 52 weeks after the same quarter's a year before, worked from its past report days alone
public sealed partial class IdeaTestRun
{
    // The catalogue's typical daily move as a share of the close, which a premium setup's stop is set by.
    static readonly string MoveShare = Core.Ledger.LedgerReadings.All.Single(reading => reading.Definition == Core.Families.RuleWording.LedgerReadingsWords.MoveShare).Column;

    readonly Dictionary<string, List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> beforeReports = new(StringComparer.Ordinal);

    // The setups an idea's event offers: a family's as the ledgers hold them, or every member on its days before a report.
    Task<List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> OfferedAsync(IdeaLine idea, PlanPointTest.Walker walker, CancellationToken cancellation) =>
        idea.Before is null ? SetupsAsync(idea, cancellation) : PremiumAsync(idea, walker, cancellation);

    async Task<List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)>> PremiumAsync(IdeaLine idea, PlanPointTest.Walker walker, CancellationToken cancellation)
    {
        IReadOnlyDictionary<string, SetupLedger.ReportFiled> filings;
        var recipes = new Dictionary<string, Dictionary<(string, DateOnly), double>>(StringComparer.Ordinal);

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            filings = await SetupLedger.ReportFilingsAsync(connection, cancellation);

            foreach (var reading in ReadingsOf(idea))
            {
                if (IdeaGrammar.RecipeOf(reading) is { } recipe)
                {
                    recipes[reading] = await RecipeAsync(connection, recipe, idea.Index, cancellation);
                }
            }
        }

        var standing = new Dictionary<(string Ticker, DateOnly Session), double?>();
        var days = new HashSet<(string Ticker, DateOnly Session)>();

        foreach (var one in walker.Stocks)
        {
            DateOnly[] sessions = [.. one.Bars.Select(bar => bar.Session)];
            double[] volumes = [.. one.Bars.Select(bar => Core.Prices.Statistic.FromVolume(bar.Volume))];
            var reports = SetupLedger.ReportDaysOf(filings, one);

            foreach (var (day, crowding) in StandingBefore(reports, sessions, volumes, idea.Before!.Value))
            {
                standing.TryAdd((one.Name.Ticker, day), crowding);
            }

            foreach (var weekdays in IdeaGrammar.DaysBefore)
            {
                days.UnionWith(ExpectedReport.DaysBefore(reports, weekdays).Select(day => (one.Name.Ticker, day)));
            }
        }

        string[] catalogue = [.. ReadingsOf(idea).Where(IdeaGrammar.Readings.Contains).Append(CompanyValue).Append(MoveShare).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var read = idea.Index + " " + string.Join(' ', catalogue);
        var rows = new List<(PlanPointTest.FlaggedSetup, IdeaSetup)>();

        // The index's members on any day a line of the event may stand on, read once a run for the lines that read the same.
        if (!beforeReports.TryGetValue(read, out var members))
        {
            beforeReports[read] = members = await EveryMemberAsync(idea.Index, catalogue, cancellation, (ticker, session) => days.Contains((ticker, session)));
        }

        foreach (var (flagged, setup) in members)
        {
            if (!standing.TryGetValue((setup.Ticker, setup.Session), out var crowding) || PremiumOf(idea, flagged, setup, crowding, reading => recipes[reading].TryGetValue((setup.Ticker, setup.Session), out var held) ? held : null) is not { } offered)
            {
                continue;
            }

            rows.Add(offered);
        }

        return rows;
    }

    // A stock's days so many weekdays before the report expected next that its bars hold, each with how its past reports crowded
    // its trading by then.
    public static IEnumerable<(DateOnly Day, double? Crowding)> StandingBefore(IReadOnlyList<DateOnly> reports, DateOnly[] sessions, IReadOnlyList<double> volumes, int weekdays)
    {
        foreach (var day in ExpectedReport.DaysBefore(reports, weekdays))
        {
            if (Array.BinarySearch(sessions, day) is >= 0 and var at)
            {
                yield return (day, ExpectedReport.Crowding(sessions, volumes, reports, at));
            }
        }
    }

    // A member on its day before a report as the tester walks it: its readings with the event's own and its recipes', and a plan
    // whose risk is the line's stop in its typical days, none where its typical move is not read.
    public static (PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup)? PremiumOf(IdeaLine idea, PlanPointTest.FlaggedSetup member, IdeaSetup setup, double? crowding, Func<string, double?> recipe)
    {
        if (!setup.Readings.TryGetValue(MoveShare, out var share) || !(share > 0) || !(idea.StopDays * share < 1))
        {
            return null;
        }

        var readings = new Dictionary<string, double>(setup.Readings, StringComparer.Ordinal);

        if (crowding is { } crowded)
        {
            readings[IdeaGrammar.Crowding] = crowded;
        }

        foreach (var reading in ReadingsOf(idea).Where(one => IdeaGrammar.RecipeOf(one) is not null))
        {
            if (recipe(reading) is { } value)
            {
                readings[reading] = value;
            }
        }

        return (member with { Family = IdeaGrammar.Premium, Entry = 1, Stop = 1 - (idea.StopDays * share), Cap = idea.Sessions }, setup with { Readings = readings });
    }

    static async Task<Dictionary<(string, DateOnly), double>> RecipeAsync(SqliteConnection connection, long recipe, string index, CancellationToken cancellation)
    {
        var held = new Dictionary<(string, DateOnly), double>();

        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT ticker, session_date, value FROM recipe_reading WHERE recipe_id = $recipe AND index_code = $index;";
        command.Parameters.AddWithValue("$recipe", recipe);
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var day = reader.GetString(1);

            held[(reader.GetString(0), DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture))] = reader.GetDouble(2);
        }

        return held;
    }
}
