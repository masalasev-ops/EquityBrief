using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The reviewer's part for the AI stock picker, read beside the picker's own tables: each pick of an index's running record on a
// night matched among that index's own rows of the every-session table that closed before the night, walked under the pick's
// own plan, and a seeded draw of the members the table holds that night walked the same way, so the picker reads as better or
// worse than random by history. The reviewer writes the rows; its reads of the picker's tables are declared here and spread into
// its own.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public static class PickerReview
{
    public static IReadOnlyList<StoreTouch> Reads { get; } =
    [
        new StoreTouch(Store.JudgeRun, Touch.Read),
        new StoreTouch(Store.JudgePick, Touch.Read),
        new StoreTouch(Store.PartnerRun, Touch.Read),
        new StoreTouch(Store.PartnerCell, Touch.Read),
    ];

    // The first night the pending review reads the picker's picks on; an earlier night is reviewed by hand with '--from'.
    public static DateOnly From { get; } = new(2026, 12, 2);

    // The running record's picks of an index on a night, in their rank.
    const string Picks = @"
        SELECT p.ticker, p.hold, p.take_profit FROM judge_pick p JOIN judge_run r ON r.run_id = p.run_id
        WHERE p.index_code = $index AND p.session_date = $night AND p.in_quarter = 1 AND r.run_id NOT LIKE 'judge-replay-%'
          AND (r.standing IS NULL OR r.standing = 'running')
        ORDER BY p.rank, p.ticker;";

    // Every index-night from the night given holding a running pick whose plan no review row holds.
    const string Pending = @"
        SELECT DISTINCT p.index_code, p.session_date FROM judge_pick p JOIN judge_run r ON r.run_id = p.run_id
        WHERE p.session_date >= $from AND p.in_quarter = 1 AND r.run_id NOT LIKE 'judge-replay-%'
          AND (r.standing IS NULL OR r.standing = 'running')
          AND NOT EXISTS (SELECT 1 FROM review v WHERE v.index_code = p.index_code AND v.night = p.session_date AND v.family LIKE $family)
        ORDER BY p.session_date, p.index_code;";

    public static async Task<IReadOnlyList<(string Ticker, string Hold, string Shape)>> PicksAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation = default)
    {
        var picks = new List<(string, string, string)>();

        await using var command = connection.CreateCommand();

        command.CommandText = Picks;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            picks.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return picks;
    }

    public static async Task<IReadOnlyList<(string Index, DateOnly Night)>> PendingAsync(SqliteConnection connection, DateOnly from, CancellationToken cancellation = default)
    {
        var nights = new List<(string, DateOnly)>();

        await using var command = connection.CreateCommand();

        command.CommandText = Pending;
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$family", PickerReviewed.Family + " under %");

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            nights.Add((reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        return nights;
    }

    // The newest index's stocks on every session, read from the store once and kept for that index's other nights.
    internal sealed class Sessions(string databaseFile, Action<string> said)
    {
        JudgePicker.IndexTable? table;

        public void Drop() => table = null;

        internal async Task<JudgePicker.IndexTable> OfAsync(SqliteConnection connection, string index, (Loop.PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar) walking, CancellationToken cancellation)
        {
            if (table?.Index != index)
            {
                table = null;
                said($"reading the {Cards.DecisionCards.NameOf(index)}'s stocks on every session, which the AI stock picker's picks are matched among");
                table = await JudgePicker.IndexTableAsync(connection, databaseFile, index, cancellation, walking);
            }

            return table;
        }
    }

    // Each pick's expectation and its plan's draw, a row each under the picker's family for that plan: the index's own rows of the
    // table, matched on the trained partner's most important readings or the sheet's, each case closed before the night and
    // walked under the plan; the draw from the members the table holds that night. Two plans of one hold are matched among one pool.
    internal static async Task<IReadOnlyList<(string Family, string Kind, string Ticker, Expectation? Expected, string Matched)>> RowsAsync(
        SqliteConnection connection,
        Sessions sessions,
        (Loop.PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar) walking,
        string index,
        DateOnly night,
        IReadOnlyList<(string Ticker, string Hold, string Shape)> picks,
        ICollection<(string Index, DateOnly Night, IReadOnlyList<string> Members, int From)>? drawn = null,
        CancellationToken cancellation = default)
    {
        var rows = new List<(string, string, string, Expectation?, string)>();
        IReadOnlyList<string>? draw = null;
        var table = await sessions.OfAsync(connection, index, walking, cancellation);
        var casesOf = new Dictionary<string, JudgePicker.IndexCases>(StringComparer.Ordinal);

        foreach (var plan in picks.GroupBy(pick => (pick.Hold, pick.Shape)))
        {
            var (hold, shape) = plan.Key;
            var family = PickerReviewed.FamilyOf(hold, shape);
            var cases = casesOf.TryGetValue(hold, out var pooled) ? pooled : casesOf[hold] = table.For(night, hold);
            var named = string.Join(",", cases.Matched);

            if (draw is null)
            {
                draw = await StoredDrawAsync(connection, index, night, cancellation);

                if (draw is null)
                {
                    draw = Reviewer.Draw(cases.Tonight.Keys, index, night, PickerReviewed.Family);
                    drawn?.Add((index, night, draw, cases.Tonight.Keys.Distinct(StringComparer.Ordinal).Count()));
                }
            }

            Expectation? ExpectOf(string ticker) =>
                cases.Tonight.TryGetValue(ticker, out var own)
                    ? cases.Pool.Expect(ticker, own, row =>
                    {
                        if (!cases.Walked.TryGetValue((row, family), out var walked))
                        {
                            cases.Walked[(row, family)] = walked = cases.Walker.PickerCase(cases.Flagged[row], hold, shape) is { } one ? (one.Result, one.Reached) : null;
                        }

                        return walked;
                    })
                    : null;

            rows.AddRange(plan.Select(pick => (family, Loop.ReviewerDesk.Pick, pick.Ticker, ExpectOf(pick.Ticker), named)));
            rows.AddRange(draw.Select(ticker => (family, Loop.ReviewerDesk.Random, ticker, ExpectOf(ticker), named)));
        }

        return rows;
    }

    const string StoredDraw = "SELECT members FROM picker_draw WHERE index_code = $index AND session_date = $night;";

    // The night's draw as stored for the index-night, none before the reviewer drew it; a night drawn once is read by every
    // comparison of it after.
    // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
    public static async Task<IReadOnlyList<string>?> StoredDrawAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation = default)
    {
        await using var stored = connection.CreateCommand();

        stored.CommandText = StoredDraw;
        stored.Parameters.AddWithValue("$index", index);
        stored.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await stored.ExecuteScalarAsync(cancellation) is string held ? System.Text.Json.JsonSerializer.Deserialize<string[]>(held) ?? [] : null;
    }
}
