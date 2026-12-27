using System.Globalization;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// Selling at the take-profit during the day as the standing entry, the Improvement loop and the monthly run's report read it: each
// account's long test as the newest sums run that walked it stored it, its paper variant's trades beside its live account's, and
// the operator's newest word.
// see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
public sealed partial class PaperReads
{
    // The newest finished run of the verdict sums that walked the long test selling during the day, as the sums pages read theirs.
    public const string NewestTakeProfitRun = @"
        SELECT run_id FROM run_log
        WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial') AND EXISTS (SELECT 1 FROM take_profit_day AS held WHERE held.run_id = run_log.run_id)
        ORDER BY rowid DESC LIMIT 1";

    const string LongDays = @"
        SELECT index_code, family, half, level, multiple, counted, close_edge, day_edge, in_the_day, held_both, left_out, unread, run_id
        FROM take_profit_day WHERE run_id = (" + NewestTakeProfitRun + @") ORDER BY index_code, family, half, level;";

    const string PaperVariants = "SELECT id, index_code, account, starts FROM take_profit_variant ORDER BY id;";

    const string PaperSides = "SELECT variant_id, side, listed, ended_on, result, in_the_day, held_both FROM take_profit_trade ORDER BY variant_id, listed, ticker;";

    const string NewestWord = "SELECT press, pressed_at FROM take_profit_decision ORDER BY id DESC LIMIT 1;";

    public async Task<IReadOnlyList<TakeProfitAccount>> TakeProfitAccountsAsync()
    {
        var levels = new List<(string Index, string Account, string Half, TakeProfitLevel Level)>();
        var variants = new Dictionary<(string Index, string Account), (long Id, DateOnly Starts)>();
        var sides = new List<(long Variant, string Side, PromotionTrade Trade, bool InTheDay, bool HeldBoth)>();
        string? ran = null;

        await using var connection = Open();

        async Task EachAsync(string sql, Action<SqliteDataReader> row)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                row(reader);
            }
        }

        await EachAsync(LongDays, reader =>
        {
            ran = reader.GetString(12);
            levels.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), new TakeProfitLevel(
                reader.GetInt32(3),
                reader.IsDBNull(4) ? null : reader.GetDouble(4),
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.IsDBNull(7) ? null : reader.GetDouble(7),
                reader.GetInt32(8),
                reader.GetInt32(9),
                reader.IsDBNull(10) ? null : reader.GetInt32(10),
                reader.GetInt32(11))));
        });
        await EachAsync(PaperVariants, reader => variants[(reader.GetString(1), reader.GetString(2))] = (reader.GetInt64(0), Day(reader.GetString(3))));
        await EachAsync(PaperSides, reader => sides.Add((
            reader.GetInt64(0),
            reader.GetString(1),
            new PromotionTrade(Day(reader.GetString(2)), Day(reader.GetString(3)), reader.GetDouble(4)),
            reader.GetInt64(5) == 1,
            reader.GetInt64(6) == 1)));

        return
        [
            .. levels.Select(one => (one.Index, one.Account)).Concat(variants.Keys).Distinct().Select(key =>
            {
                var own = levels.Where(one => (one.Index, one.Account) == key).ToArray();
                TakeProfitPaperRecord? paper = null;

                if (variants.TryGetValue(key, out var variant))
                {
                    var traded = sides.Where(one => one.Variant == variant.Id).ToArray();
                    var during = traded.Where(one => one.Side == TakeProfitVariants.DuringTheDay).ToArray();

                    paper = new TakeProfitPaperRecord(
                        variant.Starts,
                        [.. during.Select(one => one.Trade)],
                        [.. traded.Where(one => one.Side == TakeProfitVariants.AfterAClose).Select(one => one.Trade)],
                        during.Count(one => one.InTheDay),
                        during.Count(one => one.HeldBoth));
                }

                return new TakeProfitAccount(key.Index, key.Account, [.. own.Where(one => one.Half == "long").Select(one => one.Level)], [.. own.Where(one => one.Half == "recent").Select(one => one.Level)], paper) { Run = own.Length > 0 ? ran : null };
            }),
        ];
    }

    public async Task<TakeProfitWord?> TakeProfitWordAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestWord;

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new TakeProfitWord(reader.GetString(0) == TakeProfitVariants.DuringTheDay, DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal))
            : null;
    }
}
