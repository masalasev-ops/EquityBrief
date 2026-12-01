using System.Globalization;

namespace EquityBrief.Api.Reading;

// The members the every-session table holds on each night named, by index, which the picker's picks are compared with.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public sealed partial class ReadApi
{
    // The reviewer's rows of the picker's picks and draws, each plan under its own family.
    const string PickerReviewRows = @"
        SELECT index_code, night, family, kind, ticker, cases, reached, mean, matched_on FROM review
        WHERE family LIKE $family ORDER BY pass;";

    // Each pick's past cases as the reviewer stored them under the pick's own plan, with the mean its random draw's past cases
    // made, in place of the line the picker's process stored under the candidates' plan; a pick the reviewer holds none for
    // kept as read.
    async Task<IReadOnlyList<JudgePickRow>> WithPickerReviewsAsync(IReadOnlyList<JudgePickRow> picks)
    {
        var pick = new Dictionary<(string, DateOnly, string, string), (int? Cases, int? Reached, double? Mean, string Matched)>();
        var random = new Dictionary<(string, DateOnly, string), List<double>>();

        await using (var connection = Open())
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerReviewRows;
            command.Parameters.AddWithValue("$family", EquityBrief.Core.Judge.PickerReviewed.Family + " under %");

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var (index, night, family) = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetString(2));

                if (reader.GetString(3) == "pick")
                {
                    pick[(index, night, family, reader.GetString(4))] = (reader.IsDBNull(5) ? null : reader.GetInt32(5), reader.IsDBNull(6) ? null : reader.GetInt32(6), reader.IsDBNull(7) ? null : reader.GetDouble(7), reader.GetString(8));
                }
                else if (!reader.IsDBNull(7))
                {
                    if (!random.TryGetValue((index, night, family), out var held))
                    {
                        random[(index, night, family)] = held = [];
                    }

                    held.Add(reader.GetDouble(7));
                }
            }
        }

        if (pick.Count == 0)
        {
            return picks;
        }

        return
        [
            .. picks.Select(row =>
            {
                var family = EquityBrief.Core.Judge.PickerReviewed.FamilyOf(row.Hold, row.Shape);

                return pick.TryGetValue((row.Index, row.Session, family, row.Ticker), out var held)
                    ? row with
                    {
                        PastCases = new EquityBrief.Web.Marks.PickReviewView(held.Cases, held.Reached, held.Mean, [.. held.Matched.Split(',', StringSplitOptions.RemoveEmptyEntries)], EquityBrief.Core.Loop.PickerCases.PlanWords(row.Hold, row.Shape), null, null)
                        {
                            Random = random.TryGetValue((row.Index, row.Session, family), out var drawn) && drawn.Count > 0 ? drawn.Average() : null,
                        },
                    }
                    : row;
            }),
        ];
    }

    // The table's key leads with the index, so each index is named: a read by the night alone walks every row it holds.
    const string TableMembers = "SELECT index_code, session_date, ticker FROM session_reading WHERE index_code IN ('GSPC', 'MID', 'SML') AND session_date IN (SELECT value FROM json_each($nights)) ORDER BY index_code, session_date, ticker;";

    public async Task<IReadOnlyDictionary<(string Index, DateOnly Night), IReadOnlyList<string>>> TableMembersAsync(IReadOnlyList<DateOnly> nights)
    {
        var members = new Dictionary<(string, DateOnly), List<string>>();

        if (nights.Count == 0)
        {
            return new Dictionary<(string, DateOnly), IReadOnlyList<string>>();
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TableMembers;
        command.Parameters.AddWithValue("$nights", System.Text.Json.JsonSerializer.Serialize(nights.Distinct().Select(night => night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var key = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture));

            if (!members.TryGetValue(key, out var held))
            {
                members[key] = held = [];
            }

            held.Add(reader.GetString(2));
        }

        return members.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value);
    }
}
