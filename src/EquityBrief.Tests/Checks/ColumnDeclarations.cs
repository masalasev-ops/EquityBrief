using System.Text.RegularExpressions;

namespace EquityBrief.Tests.Checks;

// The column name and storage type of every column a migration declares.
internal static class ColumnDeclarations
{
    internal static IReadOnlyList<StoreColumn> In(string sql) =>
        Regex.Matches(sql, @"^\s*([a-z_]+)\s+(TEXT|INTEGER|REAL|BLOB|ANY)\b", RegexOptions.Multiline)
            .Select(match => new StoreColumn(match.Groups[1].Value, match.Groups[2].Value))
            .ToArray();

    // Each column a migration declares with the table it lands in: a table's own columns where it is made, and a column
    // added to it. A table made under one name and renamed in the same migration is read under the name it is renamed to,
    // so two tables holding a column of one name are each held to their own.
    internal static IReadOnlyList<(string Table, StoreColumn Column)> ByTable(string sql)
    {
        var renamed = Regex.Matches(sql, @"ALTER TABLE\s+([a-z_]+)\s+RENAME TO\s+([a-z_]+)", RegexOptions.IgnoreCase)
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value, StringComparer.Ordinal);
        string Final(string table) => renamed.TryGetValue(table, out var to) ? to : table;
        var found = new List<(string, StoreColumn)>();

        foreach (Match made in Regex.Matches(sql, @"CREATE TABLE\s+(?:IF NOT EXISTS\s+)?([a-z_]+)\s*\((?<body>.*?)^\s*\)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Multiline))
        {
            found.AddRange(In(made.Groups["body"].Value).Select(column => (Final(made.Groups[1].Value), column)));
        }

        foreach (Match added in Regex.Matches(sql, @"ALTER TABLE\s+([a-z_]+)\s+ADD COLUMN\s+([a-z_]+)\s+(TEXT|INTEGER|REAL|BLOB|ANY)\b", RegexOptions.IgnoreCase))
        {
            found.Add((Final(added.Groups[1].Value), new StoreColumn(added.Groups[2].Value, added.Groups[3].Value)));
        }

        return found;
    }
}
