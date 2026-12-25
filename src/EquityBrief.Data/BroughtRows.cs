using System.Globalization;
using EquityBrief.Core.Configuration;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// One row as a store holds it: its columns by name, and what each says.
public sealed record StoredRow(IReadOnlyList<string> Columns, IReadOnlyList<object> Values)
{
    public object this[string column] => Values[At(column)];

    public StoredRow With(string column, object value)
    {
        var at = At(column);

        return this with { Values = [.. Values.Select((held, place) => place == at ? value : held)] };
    }

    // The columns in which another row of the same table says something else.
    public IReadOnlyList<string> Unlike(StoredRow other) => [.. Columns.Where(column => !Equals(this[column], other[column]))];

    int At(string column) =>
        Enumerable.Range(0, Columns.Count).Where(place => Columns[place] == column).Select(place => (int?)place).FirstOrDefault()
            ?? throw new ArgumentException($"The row holds no column '{column}'.", nameof(column));
}

// The table rows are brought into: the command bringing them, the columns no two of its rows share, how the rows standing here that
// they could meet are read, and the statement that adds one, each of its parameters named by its column.
public sealed record BroughtInto(string Stage, IReadOnlyList<string> Key, Func<SqliteConnection, CancellationToken, Task<IReadOnlyList<StoredRow>>> Here, string Insert);

// Rows a command worked over a copy of the store, brought into the store itself. They are added, and nothing standing here is changed
// or taken out: a row that stands here already saying the same is left as it is, and one that says something else refuses them all, so
// whoever asked hears of it before anything moves. None is added while another run writes the store.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
public static class BroughtRows
{
    public const string Word = "--word";

    // The store a folder holds, or why nothing is brought from it.
    public static (string File, string? Refused) CopyIn(string folder, string databaseFile)
    {
        var file = Path.GetFullPath(Path.Combine(folder, StoreLocation.DatabaseFileName));

        return (file, !File.Exists(file)
            ? $"no store stands in '{folder}'"
            : string.Equals(file, Path.GetFullPath(databaseFile), StringComparison.OrdinalIgnoreCase)
                ? $"'{folder}' holds this store itself, and rows are brought from a copy of it"
                : null);
    }

    public static async Task<SqliteConnection> ReadingAsync(string databaseFile, CancellationToken cancellation)
    {
        var builder = StoreConnection.Builder(databaseFile);

        builder.Mode = SqliteOpenMode.ReadOnly;

        return await OpenAsync(builder.ConnectionString, cancellation);
    }

    // Every row a statement reads, whole.
    public static async Task<IReadOnlyList<StoredRow>> RowsAsync(SqliteCommand command, CancellationToken cancellation)
    {
        var rows = new List<StoredRow>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        string[] columns = [.. Enumerable.Range(0, reader.FieldCount).Select(reader.GetName)];

        while (await reader.ReadAsync(cancellation))
        {
            rows.Add(new StoredRow(columns, [.. Enumerable.Range(0, columns.Length).Select(reader.GetValue)]));
        }

        return rows;
    }

    // Those of the rows that stand nowhere here, added in one step with the word and only counted without it. Read and added inside
    // that one step, so no run can write between the two.
    public static async Task<bool> AddAsync(string databaseFile, string dataRoot, BroughtInto table, IReadOnlyList<StoredRow> brought, bool word, TextWriter output, TextWriter error, CancellationToken cancellation)
    {
        if (word && RunningWork.Writing(dataRoot) is { Count: > 0 } writing)
        {
            await error.WriteLineAsync($"{table.Stage}: nothing is added while another run writes the store, which {string.Join(" and ", writing)} is doing");

            return false;
        }

        await using var connection = word ? await OpenAsync(StoreConnection.For(databaseFile), cancellation) : await ReadingAsync(databaseFile, cancellation);
        await using var step = word ? await connection.BeginTransactionAsync(cancellation) : null;

        var standing = (await table.Here(connection, cancellation)).ToDictionary(KeyOf, StringComparer.Ordinal);
        var added = new List<StoredRow>();

        foreach (var row in brought)
        {
            if (!standing.TryGetValue(KeyOf(row), out var here))
            {
                added.Add(row);
            }
            else if (here.Unlike(row) is { Count: > 0 } unlike)
            {
                await error.WriteLineAsync($"{table.Stage}: a row stands here already under {KeyOf(row)} that says something else of {string.Join(" and ", unlike)}, so nothing is added");

                return false;
            }
        }

        await output.WriteLineAsync(FormattableString.Invariant($"{table.Stage}: {added.Count} to add, and {brought.Count - added.Count} standing here already just as they are"));

        if (step is null)
        {
            await output.WriteLineAsync($"{table.Stage}: nothing is added without '{Word}'");

            return true;
        }

        foreach (var row in added)
        {
            await using var insert = connection.CreateCommand();

            insert.CommandText = table.Insert;

            foreach (var column in row.Columns)
            {
                insert.Parameters.AddWithValue("$" + column, row[column]);
            }

            await insert.ExecuteNonQueryAsync(cancellation);
        }

        await step.CommitAsync(cancellation);
        await output.WriteLineAsync(FormattableString.Invariant($"{table.Stage}: {added.Count} added, and nothing that stood here changed"));

        return true;

        string KeyOf(StoredRow row) => string.Join('|', table.Key.Select(column => Convert.ToString(row[column], CultureInfo.InvariantCulture)));
    }

    static async Task<SqliteConnection> OpenAsync(string connectionString, CancellationToken cancellation)
    {
        var connection = new SqliteConnection(connectionString);

        await connection.OpenAsync(cancellation);

        return connection;
    }
}
