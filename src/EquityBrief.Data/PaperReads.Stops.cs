using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Data;

// The stops selling during the day and the trailing prices as the standing entry, the monthly run's report and the paper step read
// them: each account's long test at every setting as the newest sums run that walked it stored it, and its paper versions' trades
// beside its account's.
// see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
public sealed partial class PaperReads
{
    // The newest finished run of the verdict sums that walked the long test at the stops' settings.
    public const string NewestStopRun = @"
        SELECT run_id FROM run_log
        WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial') AND EXISTS (SELECT 1 FROM stop_day AS held WHERE held.run_id = run_log.run_id)
        ORDER BY rowid DESC LIMIT 1";

    const string StopDays = @"
        SELECT index_code, family, half, setting, trail, begins, sells, takes, counted, edge, in_the_day, held_both, read_as_calm, left_out, unread, calm_sessions, no_beta, run_id
        FROM stop_day WHERE run_id = (" + NewestStopRun + @") ORDER BY index_code, family, half, setting;";

    const string StopVersions = "SELECT id, index_code, account, kind, trail, begins, sells, takes, starts FROM stop_variant ORDER BY id;";

    const string StopSides = "SELECT variant_id, side, listed, ended_on, result FROM stop_trade ORDER BY variant_id, listed, ticker;";

    public async Task<IReadOnlyList<StopAccount>> StopAccountsAsync()
    {
        var levels = new List<(string Index, string Account, string Half, StopLevel Level, int? LeftOut, int Unread, int CalmSessions, int NoBeta)>();
        var versions = new List<(long Id, string Index, string Account, string Kind, StopSetting Setting, DateOnly Starts)>();
        var sides = new List<(long Variant, string Side, PromotionTrade Trade)>();
        string? ran = null;

        await using var connection = Open();

        async Task EachAsync(string sql, Action<Microsoft.Data.Sqlite.SqliteDataReader> row)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                row(reader);
            }
        }

        static StopSetting SettingAt(Microsoft.Data.Sqlite.SqliteDataReader reader, int at) =>
            StopSettings.Read(reader.GetString(at), reader.GetString(at + 1), reader.GetString(at + 2), reader.GetString(at + 3));

        await EachAsync(StopDays, reader =>
        {
            ran = reader.GetString(17);
            levels.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                new StopLevel(reader.GetInt32(3), SettingAt(reader, 4), reader.GetInt32(8), reader.IsDBNull(9) ? null : reader.GetDouble(9), reader.GetInt32(10), reader.GetInt32(11), reader.GetInt32(12)),
                reader.IsDBNull(13) ? null : reader.GetInt32(13),
                reader.GetInt32(14),
                reader.GetInt32(15),
                reader.GetInt32(16)));
        });
        await EachAsync(StopVersions, reader => versions.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), SettingAt(reader, 4), Day(reader.GetString(8)))));
        await EachAsync(StopSides, reader => sides.Add((reader.GetInt64(0), reader.GetString(1), new PromotionTrade(Day(reader.GetString(2)), Day(reader.GetString(3)), reader.GetDouble(4)))));

        return
        [
            .. levels.Select(one => (one.Index, one.Account)).Concat(versions.Select(one => (one.Index, one.Account))).Distinct().Select(key =>
            {
                StopHalfTest? Half(string half) =>
                    levels.Where(one => (one.Index, one.Account, one.Half) == (key.Index, key.Account, half)).ToArray() is { Length: > 0 } held
                        ? new StopHalfTest([.. held.Select(one => one.Level)], held[0].LeftOut, held[0].Unread, held[0].CalmSessions, held[0].NoBeta)
                        : null;

                PromotionTrade[] Side(long variant, string side) => [.. sides.Where(one => one.Variant == variant && one.Side == side).Select(one => one.Trade)];

                return new StopAccount(
                    key.Index,
                    key.Account,
                    Half("long"),
                    Half("recent"),
                    [.. versions.Where(one => (one.Index, one.Account) == key).Select(one => new StopPaperRecord(one.Kind, one.Setting, one.Starts, Side(one.Id, StopVariants.Own), Side(one.Id, StopVariants.AsItsAccount)))])
                {
                    Run = levels.Any(one => (one.Index, one.Account) == key) ? ran : null,
                };
            }),
        ];
    }
}
