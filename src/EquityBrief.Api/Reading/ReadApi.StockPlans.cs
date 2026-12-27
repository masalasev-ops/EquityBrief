using System.Globalization;
using EquityBrief.Core.Families;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Api.Reading;

// What a stock's page reads beside the one read of every order's state: the nights a rule's card said it met the stock again, and
// the answers each setup stored for the stock over the last 60 nights, from which the closest it came is read.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
public sealed partial class ReadApi
{
    // How many nights back the closest a stock came is looked for.
    public const int NearestNights = 60;

    const int NearestAtOnce = 5;

    const string MetAgainOf = @"
        SELECT DISTINCT family, session_date FROM decision_card
        WHERE index_code = $index AND ticker = $ticker AND session_date <= $on AND held_again IS NOT NULL
        ORDER BY session_date DESC;";

    public async Task<IReadOnlyList<MetAgainNight>> MetAgainNightsAsync(string index, string ticker, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = MetAgainOf;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$on", Iso(on));

        var nights = new List<MetAgainNight>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            nights.Add(new MetAgainNight(reader.GetString(0), Session(reader.GetString(1)), index));
        }

        return nights;
    }

    // Each night's answer read by its whole key, so the read seeks a night at a time and scans no other stock's.
    const string LargeAnswers = @"
        SELECT 'pullback', session_date, gates FROM gate_result WHERE ticker = $ticker AND session_date IN (SELECT value FROM json_each($nights)) AND passed = 0 AND gates IS NOT NULL
        UNION ALL
        SELECT family, session_date, gates FROM family_result WHERE ticker = $ticker AND session_date IN (SELECT value FROM json_each($nights)) AND passed = 0;";

    const string IndexAnswers = @"
        SELECT family, session_date, gates FROM index_family_result
        WHERE index_code = $index AND ticker = $ticker AND session_date IN (SELECT value FROM json_each($nights)) AND passed = 0 AND gates IS NOT NULL;";

    // The night and the setup the stock missed by the fewest checks, the newest of those; none where no night stored its answers.
    public async Task<NearestNight?> NearestSetupAsync(string index, string ticker, DateOnly on)
    {
        var nights = (await NightsAsync()).Where(night => night <= on).OrderDescending().Take(NearestNights).Select(Iso).ToArray();

        await using var connection = Open();

        var large = index == EquityBrief.Web.App.Universes.Large.Code;
        NearestNight? nearest = null;

        // The newest nights first, a few at a time: none comes nearer than one check missed, so the newest night missing one ends
        // the search, and each night read is a place of its own on the disk.
        foreach (var few in nights.Chunk(NearestAtOnce))
        {
            await using var command = connection.CreateCommand();

            command.CommandText = large ? LargeAnswers : IndexAnswers;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$nights", System.Text.Json.JsonSerializer.Serialize(few));

            if (!large)
            {
                command.Parameters.AddWithValue("$index", index);
            }

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var missed = FamilyRule.GatesOf(reader.GetString(2)).Where(gate => !gate.Passed).ToArray();
                var night = Session(reader.GetString(1));

                // A rule out of sight is named on no page, nor what a setting since replaced answered.
                // see: Business first leaves Tonight, paper trading and Past picks while its rule keeps running out of sight
                // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
                if (missed.Length > 0 && reader.GetString(0) != FundamentalsRule.Name && !(night < RunningSettings.From(index, reader.GetString(0)))
                    && (nearest is null || missed.Length < nearest.Missed || (missed.Length == nearest.Missed && night > nearest.Night)))
                {
                    nearest = new NearestNight(reader.GetString(0), night, missed.Length, missed[0].Name, missed[0].Reason);
                }
            }

            if (nearest?.Missed == 1)
            {
                break;
            }
        }

        return nearest;
    }

    static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Session(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
