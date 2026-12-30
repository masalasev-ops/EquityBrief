using System.Globalization;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// The newest finished run of the verdict sums on an index, read whole as its rows stand and worked no further: each family's
// halves, years, sides of the 200-day average and revisions, which the rule pages draw; none before a run has finished.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
public sealed partial class ReadApi
{
    const string NewestSumsRun = @"
        SELECT run_id, started_at FROM run_log
        WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial')
        ORDER BY rowid DESC LIMIT 1;";

    // The one run that worked every line the newest run holds on the index, and when it started; none where its lines were worked
    // by more than one run.
    // see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
    const string SumsWorkedBy = @"
        SELECT worked.run_id, run_log.started_at
        FROM (SELECT MIN(worked_run) AS run_id FROM verdict_basis WHERE run_id = $run_id AND index_code = $index AND family <> 'prices'
              HAVING COUNT(DISTINCT worked_run) = 1) AS worked
        JOIN run_log ON run_log.run_id = worked.run_id AND run_log.stage = 'verdict-sums';";

    const string SumsAccounts = @"
        SELECT family, half, state, why, first_session, last_session, counted, record_edge, taken, no_cash, weeks, sharpe,
               fall, fall_high, fall_low, fall_back, fall_weeks, fund, fund_sharpe, fund_fall, fund_fall_weeks, beta, no_beta,
               after_beta, sector_picks, sector_lone, sector_edge, every_edge, sector_why, picking_picks, picking_share,
               after_beta_picks, first_bought, held_trades, median_sessions, ended_within, worst_close, reached_target
        FROM verdict_account WHERE run_id = $run_id AND index_code = $index ORDER BY family, half;";

    const string SumsYears = @"
        SELECT family, half, year, picks, edge, call, complete FROM verdict_year
        WHERE run_id = $run_id AND index_code = $index ORDER BY family, half, year;";

    const string SumsMarkets = @"
        SELECT family, half, side, series, picks, edge FROM verdict_market
        WHERE run_id = $run_id AND index_code = $index ORDER BY family, half, side;";

    const string SumsRevisions = @"
        SELECT family, number, first_session, last_session, changed, why, why_from, next_changed, trades, closed, result, edge,
               altered, altered_words, compared, never_compared
        FROM verdict_revision WHERE run_id = $run_id AND index_code = $index ORDER BY family, number;";

    sealed record SumsAnswer(VerdictSumsView? View);

    public async Task<VerdictSumsView?> VerdictSumsAsync(string index) =>
        (await KeptAsync("verdict-sums|" + index, async () => new SumsAnswer(await ReadVerdictSumsAsync(index)))).View;

    async Task<VerdictSumsView?> ReadVerdictSumsAsync(string index)
    {
        await using var connection = Open();
        string runId;
        DateTimeOffset started;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NewestSumsRun;

            await using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
            {
                return null;
            }

            runId = reader.GetString(0);
            started = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        }

        // Figures a run kept whole from one run before it are named by the run that worked them, so a page reads the same.
        var shown = runId;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SumsWorkedBy;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                shown = reader.GetString(0);
                started = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
            }
        }

        var accounts = new List<(string Family, VerdictAccountView View)>();
        var years = new List<(string Family, VerdictYearView View)>();
        var markets = new List<(string Family, VerdictMarketView View)>();
        var revisions = new List<(string Family, VerdictRevisionView View)>();

        static DateOnly? Day(SqliteDataReader reader, int at) =>
            reader.IsDBNull(at) ? null : DateOnly.ParseExact(reader.GetString(at), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        static double? Real(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetDouble(at);

        static int? Whole(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetInt32(at);

        static string? Text(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetString(at);

        async Task EachAsync(string sql, Action<SqliteDataReader> row)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("$run_id", runId);
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                row(reader);
            }
        }

        await EachAsync(SumsAccounts, reader => accounts.Add((reader.GetString(0), new VerdictAccountView(
            reader.GetString(1),
            reader.GetString(2),
            Text(reader, 3),
            Day(reader, 4),
            Day(reader, 5),
            reader.GetInt32(6),
            Real(reader, 7),
            reader.GetInt32(8),
            reader.GetInt32(9),
            reader.GetInt32(10),
            Real(reader, 11),
            Real(reader, 12),
            Day(reader, 13),
            Day(reader, 14),
            Day(reader, 15),
            Whole(reader, 16),
            reader.GetString(17),
            Real(reader, 18),
            Real(reader, 19),
            Whole(reader, 20),
            Real(reader, 21),
            Whole(reader, 22),
            Real(reader, 23),
            Whole(reader, 24),
            Whole(reader, 25),
            Real(reader, 26),
            Real(reader, 27),
            Text(reader, 28),
            Whole(reader, 29),
            Real(reader, 30))
        {
            AfterBetaPicks = Whole(reader, 31),
            FirstBought = Day(reader, 32),
            Held = Whole(reader, 33) is { } held ? new HeldTradesView(held, Whole(reader, 34), Whole(reader, 35), Real(reader, 36), Real(reader, 37)) : null,
        })));

        await EachAsync(SumsYears, reader => years.Add((reader.GetString(0), new VerdictYearView(
            reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3), Real(reader, 4), Text(reader, 5), reader.GetInt32(6) == 1))));

        await EachAsync(SumsMarkets, reader => markets.Add((reader.GetString(0), new VerdictMarketView(
            reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4), Real(reader, 5)))));

        await EachAsync(SumsRevisions, reader => revisions.Add((reader.GetString(0), new VerdictRevisionView(
            reader.GetInt32(1),
            Day(reader, 2)!.Value,
            Day(reader, 3),
            reader.GetString(4),
            reader.GetString(5),
            Text(reader, 6),
            Text(reader, 7),
            reader.GetInt32(8),
            reader.GetInt32(9),
            Real(reader, 10),
            Real(reader, 11),
            reader.GetString(12),
            reader.GetString(13),
            reader.IsDBNull(14) ? null : ComparedCount.FromStored(reader.GetInt32(9), reader.GetInt32(14), reader.GetString(15))))));

        var families = accounts.Select(one => one.Family).Concat(revisions.Select(one => one.Family)).Distinct(StringComparer.Ordinal).ToDictionary(
            family => family,
            family => new VerdictFamilyView(
                [.. accounts.Where(one => one.Family == family).Select(one => one.View)],
                [.. years.Where(one => one.Family == family).Select(one => one.View)],
                [.. markets.Where(one => one.Family == family).Select(one => one.View)],
                [.. revisions.Where(one => one.Family == family).Select(one => one.View)]),
            StringComparer.Ordinal);

        return new VerdictSumsView(shown, clock.SessionDateAt(started), families);
    }
}
