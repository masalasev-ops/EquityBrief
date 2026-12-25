using System.Globalization;
using EquityBrief.Data;

namespace EquityBrief.Api.Reading;

// One night of Quality at a fair price on one index as its step stored it: the members it read, how many held a
// scorecard and how many qualified, how many it holds after the night, whether it reshuffled, the settings it ran on, and
// the failure that stopped its part where one did.
public sealed record QualityNightRow(string Index, DateOnly Session, int Members, int Scored, int Qualified, int Held, bool Reshuffle, string Settings, string? Fault);

// One member's answer on a night: whether it qualified, its place in the family's order, its scorecard's checks passed and
// applied, its valuation's place, why it did not qualify, and its growth carried from its first answer.
public sealed record QualityResultRow(string Ticker, bool Passed, int? Place, int PassedChecks, int Applied, double? ValuePlace, string? Reason, double Carried);

// What the read surface reads of the quality family's own rows, which its step alone writes.
// see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session
public sealed partial class ReadApi
{
    // The rule its holdings are kept under before a freeze registers one, the night's own word.
    public const string QualityProvisional = PaperBooks.Provisional;

    // From 22.11 the rule the card draws on a night: the live rule where the night kept one, its row naming it, and the
    // provisional rule otherwise.
    // see: A quality rule is registered as the family on its index and kept by the family's own step alone
    const string QualityLiveOn = @"
        SELECT rule FROM quality_night
        WHERE index_code = $index AND session_date = $on AND substr(rule, 1, length($live)) = $live
        ORDER BY rule LIMIT 1;
    ";

    const string QualityNightOn = @"
        SELECT index_code, session_date, members, scored, qualified, held, reshuffle, settings, fault
        FROM quality_night WHERE rule = $rule AND index_code = $index AND session_date = $on;
    ";

    const string QualityLastReshuffle = @"
        SELECT MAX(session_date) FROM quality_night
        WHERE rule = $rule AND index_code = $index AND reshuffle = 1 AND fault IS NULL AND session_date <= $on;
    ";

    const string QualityResultsOn = @"
        SELECT ticker, passed, place, passed_checks, applied, value_place, reason, carried
        FROM quality_result WHERE rule = $rule AND index_code = $index AND session_date = $on
        ORDER BY place IS NULL, place, ticker;
    ";

    // The rule the card draws on a night: the live rule the night kept, or the provisional rule.
    public async Task<string> QualityCardRuleAsync(string index, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QualityLiveOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", Day(on));
        command.Parameters.AddWithValue("$live", EquityBrief.Core.Candidates.FamilyRecords.LivePrefix);

        return await command.ExecuteScalarAsync() is string live ? live : QualityProvisional;
    }

    // Quality at a fair price's night on an index under a rule, none for a night its step did not read.
    public async Task<QualityNightRow?> QualityNightAsync(string index, DateOnly on, string rule = QualityProvisional)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QualityNightOn;
        command.Parameters.AddWithValue("$rule", rule);
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", Day(on));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new QualityNightRow(
                reader.GetString(0),
                QualityDate(reader.GetString(1)),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt64(6) == 1,
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8))
            : null;
    }

    // The newest reshuffle on or before a night, none before the family's first.
    public async Task<DateOnly?> QualityLastReshuffleAsync(string index, DateOnly on, string rule = QualityProvisional)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QualityLastReshuffle;
        command.Parameters.AddWithValue("$rule", rule);
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", Day(on));

        return await command.ExecuteScalarAsync() is string stored ? QualityDate(stored) : null;
    }

    // Every member's answer on a night, in the family's order and the rest by ticker.
    public async Task<IReadOnlyList<QualityResultRow>> QualityResultsAsync(string index, DateOnly on, string rule = QualityProvisional)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = QualityResultsOn;
        command.Parameters.AddWithValue("$rule", rule);
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$on", Day(on));

        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<QualityResultRow>();

        while (await reader.ReadAsync())
        {
            rows.Add(new QualityResultRow(
                reader.GetString(0),
                reader.GetInt64(1) == 1,
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetDouble(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetDouble(7)));
        }

        return rows;
    }

    // Every holding chosen by a night that was still open on a session or ended after it, read as of the night.
    public Task<IReadOnlyList<QualityHoldingRow>> QualityHoldingsAsync(string index, DateOnly on, DateOnly since, string rule = QualityProvisional) =>
        Paper.QualityHoldingsAsync(index, on, since, rule);

    static DateOnly QualityDate(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
