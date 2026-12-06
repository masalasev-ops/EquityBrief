using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Readings;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// The panel a recipe is worked over, read from the every-session table, and the night's working of the recipes a standing rule
// names in what it also requires: the sessions the recipe reads before the night from the table, which the night's own
// readings are not yet copied into, and the night itself from the readings the night's rules read. The recipes' desk works a
// recipe over the whole table through the same panel.
// see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
public static class RecipeNight
{
    const string Calendar = "SELECT DISTINCT session_date FROM session_reading WHERE index_code = $index ORDER BY session_date;";

    const string SessionsBefore = "SELECT DISTINCT session_date FROM session_reading WHERE index_code = $index AND session_date < $night ORDER BY session_date DESC LIMIT $sessions;";

    const string Recipes = "SELECT id, line FROM recipe WHERE id IN (SELECT value FROM json_each($ids)) ORDER BY id;";

    // The S&P 500, whose members of a stock's industry a lead is read from on every index.
    public static string LargeIndex => WalkForwardTester.LargeIndex;

    // The night's figure of each recipe named for each member the night reads, by ticker and then by the recipe's number: each
    // worked over the sessions it reads before the night and the night's own readings, a recipe the store does not hold, or one
    // whose line no longer parses, holding no figure for any member.
    public static async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<long, double?>>> TonightAsync(
        SqliteConnection connection,
        string index,
        DateOnly night,
        IReadOnlyList<long> recipes,
        IReadOnlyDictionary<string, IReadOnlyList<double?>> tonight,
        Func<CancellationToken, Task<IReadOnlyDictionary<string, IReadOnlyList<double?>>>>? largeTonight,
        CancellationToken cancellation)
    {
        var figures = tonight.Keys.ToDictionary(ticker => ticker, _ => new Dictionary<long, double?>(), StringComparer.Ordinal);
        IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>>? stood = null;
        IReadOnlyDictionary<string, IReadOnlyList<double?>>? large = null;

        foreach (var (id, term) in await TermsAsync(connection, recipes, cancellation))
        {
            if (term.ByIndustry)
            {
                stood ??= await IndustriesAsync(connection, cancellation);
            }

            var calendar = await CalendarBeforeAsync(connection, index, night, Core.Loop.Recipes.Lookback(term), cancellation);
            var largePanel = index != LargeIndex && LeadsFromLarge(term)
                ? await PanelAsync(connection, LargeIndex, calendar, term, stood, null, large ??= largeTonight is null ? new Dictionary<string, IReadOnlyList<double?>>() : await largeTonight(cancellation), cancellation)
                : null;
            var panel = await PanelAsync(connection, index, calendar, term, stood, largePanel, tonight, cancellation);
            var at = calendar.Count - 1;

            foreach (var ticker in tonight.Keys)
            {
                figures[ticker][id] = Core.Loop.Recipes.Evaluate(term, panel, ticker, at);
            }
        }

        return figures.ToDictionary(pair => pair.Key, pair => (IReadOnlyDictionary<long, double?>)pair.Value, StringComparer.Ordinal);
    }

    // The recipes named, each read into its term; one whose line the grammar refuses is left out.
    static async Task<IReadOnlyList<(long Id, RecipeTerm Term)>> TermsAsync(SqliteConnection connection, IReadOnlyList<long> recipes, CancellationToken cancellation)
    {
        var terms = new List<(long, RecipeTerm)>();

        await using var command = Command(connection, Recipes, ("$ids", "[" + string.Join(",", recipes.Select(id => id.ToString(CultureInfo.InvariantCulture))) + "]"));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (Core.Loop.Recipes.Parse(reader.GetString(1)).Term is { } term)
            {
                terms.Add((reader.GetInt64(0), term));
            }
        }

        return terms;
    }

    // The sessions a recipe reads before the night, oldest first, with the night after them.
    static async Task<IReadOnlyList<DateOnly>> CalendarBeforeAsync(SqliteConnection connection, string index, DateOnly night, int lookback, CancellationToken cancellation)
    {
        var before = new List<DateOnly>();

        if (lookback > 0)
        {
            await using var command = Command(connection, SessionsBefore, ("$index", index), ("$night", Day(night)), ("$sessions", lookback));
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                before.Add(Day(reader.GetString(0)));
            }
        }

        before.Reverse();
        before.Add(night);

        return before;
    }

    // Every session of an index the every-session table holds, oldest first.
    public static async Task<List<DateOnly>> CalendarAsync(SqliteConnection connection, string index, CancellationToken cancellation)
    {
        var calendar = new List<DateOnly>();

        await using var command = Command(connection, Calendar, ("$index", index));
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            calendar.Add(Day(reader.GetString(0)));
        }

        return calendar;
    }

    public static bool LeadsFromLarge(RecipeTerm term) =>
        term is RecipeOperation operation && (operation.Operation == Core.Loop.Recipes.Lead || LeadsFromLarge(operation.First) || (operation.Second is { } second && LeadsFromLarge(second)));

    // Whether the store holds any stock's industry as it stood, and any report's words read from the SEC.
    public static async Task<(bool Industries, bool Words)> HoldsAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken cancellation)
    {
        async Task<bool> AnyAsync(string sql)
        {
            await using var command = Command(connection, sql);

            command.Transaction = transaction;

            return await command.ExecuteScalarAsync(cancellation) is long held && held == 1;
        }

        return (await AnyAsync("SELECT EXISTS(SELECT 1 FROM long_holding WHERE industry IS NOT NULL AND ticker IS NOT NULL);"), await AnyAsync("SELECT EXISTS(SELECT 1 FROM filing_text);"));
    }

    // Each stock's industry as it stood: the funds' schedules' headings whichever index filed it, the provider's GICS industry
    // after them, and the first night each industry a night stored for it was.
    // see: A stock's industry as it stood is the funds' schedules' heading to 2018-09-30 and the provider's GICS industry after it
    public static async Task<IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>>> IndustriesAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var schedules = new Dictionary<string, List<(DateOnly, string)>>(StringComparer.Ordinal);
        var filed = new Dictionary<string, string>(StringComparer.Ordinal);
        var nights = new Dictionary<string, List<(DateOnly, string)>>(StringComparer.Ordinal);

        async Task EachAsync(string sql, Action<SqliteDataReader> take)
        {
            await using var command = Command(connection, sql);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                take(reader);
            }
        }

        static void Add(Dictionary<string, List<(DateOnly, string)>> into, SqliteDataReader reader)
        {
            if (!into.TryGetValue(reader.GetString(0), out var held))
            {
                into[reader.GetString(0)] = held = [];
            }

            held.Add((Day(reader.GetString(1)), reader.GetString(2)));
        }

        await EachAsync("SELECT DISTINCT ticker, period, industry FROM long_holding WHERE ticker IS NOT NULL AND industry IS NOT NULL ORDER BY ticker, period;", reader => Add(schedules, reader));
        await EachAsync("SELECT ticker, industry FROM pulled_company WHERE industry IS NOT NULL;", reader => filed[reader.GetString(0)] = reader.GetString(1));
        await EachAsync("SELECT ticker, MIN(session_date), industry FROM member_reading WHERE industry IS NOT NULL GROUP BY ticker, industry;", reader => Add(nights, reader));

        return schedules.Keys.Concat(filed.Keys).Concat(nights.Keys).Distinct(StringComparer.Ordinal).ToDictionary(
            ticker => ticker,
            ticker => IndustryAsItStood.Of(schedules.GetValueOrDefault(ticker) ?? [], filed.GetValueOrDefault(ticker), nights.GetValueOrDefault(ticker) ?? []),
            StringComparer.Ordinal);
    }

    // Each stock's reports' figures by the day each was filed, oldest first.
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Filed, double Change)>>> ReportsAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var reports = new Dictionary<string, List<(DateOnly, double)>>(StringComparer.Ordinal);

        await using var command = Command(connection, @"
            SELECT DISTINCT l.ticker, t.filed, t.accession, t.moved FROM filing_text t
            JOIN long_filing l ON l.cik = t.cik AND l.accession = t.accession
            ORDER BY l.ticker, t.filed, t.accession;");
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            if (!reports.TryGetValue(reader.GetString(0), out var held))
            {
                reports[reader.GetString(0)] = held = [];
            }

            held.Add((Day(reader.GetString(1)), reader.GetDouble(3)));
        }

        return reports.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(DateOnly, double)>)pair.Value, StringComparer.Ordinal);
    }

    // A stock's reports' figure on each session of the calendar, its newest report filed before that session's.
    static double?[] ReportFigures(IReadOnlyList<(DateOnly Filed, double Change)> own, IReadOnlyList<DateOnly> calendar)
    {
        var figures = new double?[calendar.Count];

        for (var place = 0; place < calendar.Count; place++)
        {
            figures[place] = FilingText.On(own, calendar[place]);
        }

        return figures;
    }

    // The panel a recipe is worked over: each member's standing on each session of the calendar the every-session table holds,
    // and its figure of each field the recipe reads, read from the table's lists, its newest report's words where it reads them,
    // and its industry as it stood where it reads one. Where the night's own readings are given, the calendar's last session is
    // the night, every member they hold standing on it with its figures read from them.
    public static async Task<RecipePanel> PanelAsync(
        SqliteConnection connection,
        string index,
        IReadOnlyList<DateOnly> calendar,
        RecipeTerm term,
        IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>>? stood,
        RecipePanel? large,
        IReadOnlyDictionary<string, IReadOnlyList<double?>>? tonight,
        CancellationToken cancellation)
    {
        int[] places = [.. term.Fields.Where(field => !Core.Loop.Recipes.Stored.Contains(field, StringComparer.Ordinal)).Select(Core.Loop.Recipes.PlaceOf)];
        var at = calendar.Select((session, place) => (session, place)).ToDictionary(pair => pair.session, pair => pair.place);
        var members = new Dictionary<string, bool[]>(StringComparer.Ordinal);
        var fields = places.ToDictionary(place => place, _ => new Dictionary<string, double?[]>(StringComparer.Ordinal));
        var stored = tonight is null ? calendar : calendar.Take(calendar.Count - 1).ToArray();

        double?[] Row(string ticker, int place) => fields[place].TryGetValue(ticker, out var held) ? held : fields[place][ticker] = new double?[calendar.Count];

        bool[] On(string ticker) => members.TryGetValue(ticker, out var on) ? on : members[ticker] = new bool[calendar.Count];

        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);

        // A year a statement, so no read holds the store from a writer for longer than a year's rows take.
        foreach (var year in stored.Select(session => session.Year).Distinct())
        {
            await using var command = connection.CreateCommand();

            command.CommandText = "SELECT ticker, session_date"
                + string.Concat(places.Select((place, column) => $", json_extract(readings, $p{column})"))
                + " FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date < $until;";
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", FormattableString.Invariant($"{year}-01-01"));
            command.Parameters.AddWithValue("$until", FormattableString.Invariant($"{year + 1}-01-01"));

            for (var column = 0; column < places.Length; column++)
            {
                command.Parameters.AddWithValue($"$p{column}", FormattableString.Invariant($"$[{places[column]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var ticker = reader.GetString(0);
                var day = Day(reader.GetString(1));

                // A stock-session the check marked unreliable or excluded is skipped.
                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (!at.TryGetValue(day, out var session) || (tonight is not null && session == calendar.Count - 1) || marked.Skips(ticker, day))
                {
                    continue;
                }

                On(ticker)[session] = true;

                for (var column = 0; column < places.Length; column++)
                {
                    Row(ticker, places[column])[session] = reader.IsDBNull(2 + column) ? null : reader.GetDouble(2 + column);
                }
            }
        }

        if (tonight is not null)
        {
            var last = calendar.Count - 1;

            foreach (var (ticker, readings) in tonight)
            {
                On(ticker)[last] = true;

                foreach (var place in places)
                {
                    Row(ticker, place)[last] = place < readings.Count ? readings[place] : null;
                }
            }
        }

        foreach (var ticker in members.Keys)
        {
            foreach (var place in places)
            {
                Row(ticker, place);
            }
        }

        if (term.Fields.Contains(Core.Loop.Recipes.FilingTextChange, StringComparer.Ordinal))
        {
            var reports = await ReportsAsync(connection, cancellation);

            fields[Core.Loop.Recipes.PlaceOf(Core.Loop.Recipes.FilingTextChange)] = members.Keys.ToDictionary(
                ticker => ticker,
                ticker => reports.TryGetValue(ticker, out var own) ? ReportFigures(own, calendar) : new double?[calendar.Count],
                StringComparer.Ordinal);
        }

        return new RecipePanel(
            calendar,
            members,
            fields.ToDictionary(pair => pair.Key, pair => (IReadOnlyDictionary<string, double?[]>)pair.Value),
            stood is null ? null : IndustriesOn(calendar, members.Keys, stood),
            large);
    }

    // Each member's industry on each session of a calendar, worked once.
    static Func<string, int, string?> IndustriesOn(IReadOnlyList<DateOnly> calendar, IEnumerable<string> members, IReadOnlyDictionary<string, IReadOnlyList<IndustryFrom>> stood)
    {
        var held = members.Where(stood.ContainsKey).ToDictionary(ticker => ticker, ticker => calendar.Select(session => IndustryAsItStood.On(stood[ticker], session)).ToArray(), StringComparer.Ordinal);

        return (ticker, session) => held.TryGetValue(ticker, out var own) ? own[session] : null;
    }

    static SqliteCommand Command(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
