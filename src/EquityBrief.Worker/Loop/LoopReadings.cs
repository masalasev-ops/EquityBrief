using System.Collections.Concurrent;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Prices;
using EquityBrief.Worker.Ledger;

namespace EquityBrief.Worker.Loop;

// The ledger's readings of a listing on its session over the pulled history, each read through the catalogue's own
// function as the history build reads it, so a condition the engines find reads what a rule's hooks read on the night;
// each kept once read. A run through a day before the scorecard's readings join the loop reads them as none.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
// see: The fundamentals scorecard and the quality family join phase 22 ahead of the hold on new work, and the monthly run reads none of them before its first run after 2026-11-07
public sealed class LoopReadings
{
    readonly LoopRead read;
    readonly double[][] closes;
    readonly LedgerMarket market;
    readonly LedgerContext context;
    readonly DateOnly through;
    readonly ConcurrentDictionary<(int Name, int Session), IReadOnlyList<double?>> held;
    readonly IReadOnlyDictionary<(string Ticker, DateOnly Session), IReadOnlyDictionary<long, double?>> recipes;
    readonly bool reversed;

    LoopReadings(LoopRead read, LedgerMarket market, LedgerContext context, DateOnly through, IReadOnlyDictionary<(string Ticker, DateOnly Session), IReadOnlyDictionary<long, double?>> recipes)
    {
        this.read = read;
        this.market = market;
        this.context = context;
        this.through = through;
        this.recipes = recipes;
        closes = [.. read.Series.Select(one => one.Bars.Select(bar => Statistic.FromPrice(bar.Close)).ToArray())];
        held = new();
    }

    LoopReadings(LoopReadings of, bool reversed)
    {
        read = of.read;
        market = of.market;
        context = of.context;
        through = of.through;
        closes = of.closes;
        held = of.held;
        recipes = of.recipes;
        this.reversed = reversed;
    }

    const string RegisteredParameters = "SELECT parameters FROM candidate_register;";

    const string RecipeFigures = "SELECT ticker, session_date, recipe_id, value FROM recipe_reading WHERE index_code = $index AND recipe_id IN (SELECT value FROM json_each($ids)) AND session_date <= $through;";

    // The figures the recipes' desk wrote on the index of every recipe a registration names in what it also requires, by stock
    // and session, which a rule naming one is walked over as the one tester reads an idea's; none where no registration names
    // one.
    // see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
    static async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), IReadOnlyDictionary<long, double?>>> RecipesAsync(string databaseFile, string index, DateOnly through, CancellationToken cancellation)
    {
        var figures = new Dictionary<(string Ticker, DateOnly Session), Dictionary<long, double?>>();

        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(EquityBrief.Data.StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var named = new SortedSet<long>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = RegisteredParameters;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                named.UnionWith(EquityBrief.Core.Loop.RuleHooks.RecipesNamed(EquityBrief.Core.Candidates.CandidateEvaluator.Read(reader.GetString(0))));
            }
        }

        if (named.Count > 0)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = RecipeFigures;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$ids", "[" + string.Join(",", named) + "]");
            command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var key = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

                if (!figures.TryGetValue(key, out var own))
                {
                    figures[key] = own = [];
                }

                own[reader.GetInt64(2)] = reader.GetDouble(3);
            }
        }

        return figures.ToDictionary(pair => pair.Key, pair => (IReadOnlyDictionary<long, double?>)pair.Value);
    }

    // From 21.14 the same readings with the VIX's direction reversed, its close over its median reflected about the median,
    // so the graded exposure's switch holds where the VIX stands at or over its median rather than at or under it; every
    // other reading as it is, the readings each read once and shared with the readings it was made from.
    // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
    public LoopReadings ReversedVix() => new(this, true);

    public static async Task<LoopReadings> ReadAsync(LoopRead read, string databaseFile, DateOnly through, CancellationToken cancellation = default)
    {
        var (market, context) = await SetupLedger.HistoryReadingsAsync(databaseFile, read.Inputs, read.Series, read.Members, read.Income, through, cancellation, read.Index);

        return new LoopReadings(read, market, context, through, await RecipesAsync(databaseFile, read.Index, through, cancellation));
    }

    // Whether the run reads the reading at a place in the catalogue.
    public bool Reads(int place) => LedgerReadings.LoopReads(place, through);

    // A member's readings on a session at its bar.
    public IReadOnlyList<double?> Of(int name, int bar, int session)
    {
        var readings = held.GetOrAdd((name, session), _ => WithRecipes(name, session, Masked(LedgerSetups.Readings(read.Index, name, read.Series[name], closes[name], bar, read.Sessions[session], read.Members, read.Calendar, session, market, context, read.Series), through)));

        return reversed ? Reflected(readings) : readings;
    }

    // A member's readings with the recipes' figures on the session beside them, where a registration names a recipe.
    IReadOnlyList<double?> WithRecipes(int name, int session, IReadOnlyList<double?> catalogue) =>
        recipes.Count == 0 ? catalogue
        : new EquityBrief.Core.Loop.RecipeReadings(catalogue, recipes.GetValueOrDefault((read.Series[name].Name.Ticker, read.Calendar[session])) ?? new Dictionary<long, double?>());

    // A session's readings with the VIX's close over its median reflected about the median, a copy, the readings left whole.
    public static IReadOnlyList<double?> Reflected(IReadOnlyList<double?> readings)
    {
        var column = EquityBrief.Core.Loop.RuleHooks.VixOverMedianColumn;

        if (column < 0 || column >= readings.Count || readings[column] is not { } over)
        {
            return readings;
        }

        var copy = readings.ToArray();

        copy[column] = (2 * EquityBrief.Core.Loop.RuleHooks.VixAtItsMedian) - over;

        return readings is EquityBrief.Core.Loop.RecipeReadings carrying ? carrying.With(copy) : copy;
    }

    // From 21.4 a member's business state off the SEC's facts as first filed before a session, through the catalogue's
    // own function over the context the readings are read from, for the S&P 500 pullback version leaving off a
    // deteriorating business, which the per-rule test walks at its own condition: a registered rule's condition is the
    // rule's own and not a search's reading, so it is read whole and never as none under the mask the engines read by.
    // see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records
    public string? BusinessStateFiled(int name, int session) => context.BusinessStateFiled(read.Series[name].Name.Ticker, read.Calendar[session]);

    // The readings a run through a day reads, each the loop does not read yet left none.
    public static double?[] Masked(double?[] readings, DateOnly through)
    {
        for (var at = 0; at < readings.Length; at++)
        {
            if (!LedgerReadings.LoopReads(at, through))
            {
                readings[at] = null;
            }
        }

        return readings;
    }
}
