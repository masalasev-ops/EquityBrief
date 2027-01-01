using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The results of new tests on past prices, each beside its rule and the fund over the same runs.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public sealed partial class PaperReads
{
    const string TestPastRows = @"
        SELECT evaluator, index_code, family, settings, rule_settings, worked_at, half, from_session, to_session, runs,
               rule_middle, rule_low, rule_high, rule_trades, test_middle, test_low, test_high, test_trades, ahead, fund_end
        FROM test_past
        ORDER BY worked_at, half;";

    public Task<IReadOnlyList<TestPastRow>> TestPastsAsync() => OnceAsync("test-pasts", ReadTestPastsAsync);

    async Task<IReadOnlyList<TestPastRow>> ReadTestPastsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TestPastRows;

        var rows = new List<TestPastRow>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new TestPastRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                DateTimeOffset.ParseExact(reader.GetString(5), "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                new TestPastHalf(
                    reader.GetString(6),
                    DateOnly.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    DateOnly.ParseExact(reader.GetString(8), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    RunsAt(reader, 10),
                    reader.GetInt32(13),
                    RunsAt(reader, 14),
                    reader.GetInt32(17),
                    reader.GetInt32(18),
                    Money.FromStorage(reader.GetString(19)))));
        }

        return rows;

        static SharedRuns RunsAt(SqliteDataReader reader, int first) =>
            new(reader.GetInt32(9), Money.FromStorage(reader.GetString(first)), Money.FromStorage(reader.GetString(first + 1)), Money.FromStorage(reader.GetString(first + 2)));
    }
}
