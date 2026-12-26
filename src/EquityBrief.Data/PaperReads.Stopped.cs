using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// A strategy stopped, left out of whatever the pages, the orders, the checks and the messages read: a connection of theirs reads
// each table holding any of its rows through a view of the same name without them, so no query names the strategy, and none can
// forget to. The views stand in the connection and nowhere in the store, whose rows all stay.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public sealed partial class PaperReads
{
    // Its own word in the text a connection is opened by keeps these connections in a pool of their own, so one that leaves a
    // strategy out is never handed to a writer, nor to anything that reads the whole.
    public const string PoolOfItsOwn = ";Pooling=True";

    // What holds the operator's own trades and presses, read as it stands: a trade marked as bought stays with its strategy stopped,
    // and a press is written where it is read.
    static readonly IReadOnlySet<string> ReadWhole = new HashSet<string>(StringComparer.Ordinal) { "taken_trade", "taken_record", "loop_decision", "promotion_press" };

    const string HoldsARegister = "SELECT COUNT(*) FROM main.sqlite_master WHERE type = 'table' AND name = 'candidate_register';";

    const string NewestRegistered = "SELECT IFNULL(MAX(id), 0) FROM main.candidate_register;";

    const string RegisterRows = @"
        SELECT id, candidate, rule, test, evaluator, parameters, evaluator_version, event, retires, registered_at, evidence
        FROM main.candidate_register ORDER BY id;
    ";

    const string ColumnsHeld = @"
        SELECT held.name, held.wr, own.name
        FROM pragma_table_list held JOIN pragma_table_info(held.name, 'main') own
        WHERE held.schema = 'main' AND held.type = 'table' AND held.name NOT LIKE 'sqlite_%';
    ";

    const string ViewsHeld = "SELECT COUNT(*) FROM temp.sqlite_master WHERE type = 'view';";

    // The register's rows of every strategy ever stopped, by the store and the newest row they were read through, since the
    // register only grows.
    static readonly ConcurrentDictionary<string, (long Newest, IReadOnlyList<RegisterRow> Rows)> OfTheStopped = new(StringComparer.OrdinalIgnoreCase);

    static readonly ConcurrentDictionary<string, (long Schema, string Stopped, IReadOnlyList<string> Views)> ViewsOf = new(StringComparer.OrdinalIgnoreCase);

    // The strategies stopped in a store as of an instant, none in a store that is not there or holds no register yet.
    public static IReadOnlyList<StoppedStrategy> StoppedIn(string databaseFile, DateTimeOffset at)
    {
        if (!File.Exists(databaseFile))
        {
            return [];
        }

        using var connection = new SqliteConnection(StoreConnection.For(databaseFile));

        connection.Open();

        return StoppedOn(connection, databaseFile, at);
    }

    public static IReadOnlyList<StoppedStrategy> StoppedOn(SqliteConnection connection, string databaseFile, DateTimeOffset at)
    {
        if (Counted(connection, HoldsARegister) == 0)
        {
            return [];
        }

        var newest = Counted(connection, NewestRegistered);

        if (!OfTheStopped.TryGetValue(databaseFile, out var kept) || kept.Newest != newest)
        {
            var rows = Registered(connection);
            var ever = rows.Where(StoppedStrategies.IsStop).Select(row => StoppedStrategies.StrategyOf(row.Evaluator)).OfType<string>().ToHashSet(StringComparer.Ordinal);

            kept = (newest, [.. rows.Where(row => StoppedStrategies.StrategyOf(row.Evaluator) is { } strategy && ever.Contains(strategy))]);
            OfTheStopped[databaseFile] = kept;
        }

        return kept.Rows.Count == 0 ? [] : StoppedStrategies.In(kept.Rows, at);
    }

    // The text a connection of the pages' and the accounts' is opened by, and what it leaves out once it is open: nothing, and the
    // store as it stands, where no strategy is stopped.
    public static string OpenedBy(string connectionString) => StoppedStrategies.Now.Count == 0 ? connectionString : connectionString + PoolOfItsOwn;

    public static void LeaveOutTheStopped(SqliteConnection connection, string databaseFile)
    {
        if (StoppedStrategies.Now is not { Count: > 0 } stopped || Counted(connection, ViewsHeld) > 0)
        {
            return;
        }

        var schema = Counted(connection, "PRAGMA main.schema_version;");
        var names = string.Join(',', stopped.Select(one => one.Name));

        if (!ViewsOf.TryGetValue(databaseFile, out var views) || views.Schema != schema || views.Stopped != names)
        {
            views = (schema, names, ViewsWithout(connection, [.. stopped.Select(one => one.Name)]));
            ViewsOf[databaseFile] = views;
        }

        using var laid = connection.CreateCommand();

        laid.CommandText = string.Concat(views.Views);
        laid.ExecuteNonQuery();
    }

    static IReadOnlyList<string> ViewsWithout(SqliteConnection connection, IReadOnlyList<string> strategies)
    {
        var tables = new Dictionary<string, (bool Rowid, HashSet<string> Columns)>(StringComparer.Ordinal);

        using var command = connection.CreateCommand();

        command.CommandText = ColumnsHeld;

        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var (name, rowid) = (reader.GetString(0), reader.GetInt64(1) == 0);

                if (!tables.TryGetValue(name, out var held))
                {
                    tables[name] = held = (rowid, new HashSet<string>(StringComparer.Ordinal));
                }

                held.Columns.Add(reader.GetString(2));
            }
        }

        return
        [
            .. tables
                .Where(table => !ReadWhole.Contains(table.Key))
                .OrderBy(table => table.Key, StringComparer.Ordinal)
                .Select(table => (Name: table.Key, table.Value.Rowid, Kept: strategies.SelectMany(strategy => KeptWithout(strategy, table.Key, table.Value.Columns)).ToArray()))
                .Where(table => table.Kept.Length > 0)
                .Select(table => $"CREATE TEMP VIEW {table.Name} AS SELECT *{(table.Rowid ? ", rowid AS rowid" : string.Empty)} FROM main.{table.Name} WHERE {string.Join(" AND ", table.Kept)};\n"),
        ];
    }

    // What a table's row must hold to be of no strategy stopped: none of a table the strategy's own step writes, and otherwise
    // another word in each column that would name it.
    static IEnumerable<string> KeptWithout(string strategy, string table, IReadOnlySet<string> columns)
    {
        if (table.StartsWith(strategy + "_", StringComparison.Ordinal))
        {
            yield return "0";
            yield break;
        }

        if (columns.Contains("family"))
        {
            yield return $"family IS NOT '{strategy}'";
        }

        if (columns.Contains("evaluator"))
        {
            yield return $"IFNULL(evaluator, '') NOT IN ({string.Join(", ", StoppedStrategies.EvaluatorsOf(strategy).Select(name => $"'{name}'"))})";
        }

        if (columns.Contains("who") && SetupFamilies.Named(strategy) is { } words)
        {
            var named = words.Label + " on the ";

            yield return string.Create(CultureInfo.InvariantCulture, $"substr(IFNULL(who, ''), 1, {named.Length}) <> '{named}'");
        }

        if (table == "trade_fill")
        {
            yield return $"source IS NOT '{strategy}_trade'";
        }

        if (table == "run_log")
        {
            yield return $"stage IS NOT '{strategy}-family'";
        }
    }

    static long Counted(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    static IReadOnlyList<RegisterRow> Registered(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();

        command.CommandText = RegisterRows;

        var rows = new List<RegisterRow>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new RegisterRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                DateTimeOffset.ParseExact(reader.GetString(9), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
                reader.IsDBNull(10) ? null : reader.GetString(10)));
        }

        return rows;
    }
}
