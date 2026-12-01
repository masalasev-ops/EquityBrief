using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The AI stock picker's winning picks no rule found, read beside the picker's own tables for the researcher: an index's running
// record's closed picks that made money, walked as the AI judge's review walks them, less those a rule listed that night on the
// same index; and for each reading of the grammar their facts placed, the middle tenth they stood in and how many held it. No
// ticker, name or date leaves this reader.
// see: The researcher reads the picker's winning picks no rule found as a source of ideas for that index's rules
public static class PickerWins
{
    public static IReadOnlyList<StoreTouch> Reads { get; } =
    [
        .. JudgeReviewDesk.Access.Stores.Where(touch => touch.Store is not (Store.JudgeReview or Store.JudgeReviewAsk or Store.RunLog)),
        new StoreTouch(Store.FamilyPick, Touch.Read),
        new StoreTouch(Store.IndexFamilyPick, Touch.Read),
        new StoreTouch(Store.DipPick, Touch.Read),
    ];

    // Every stock a rule listed on the index that night.
    const string Listed = @"
        SELECT ticker FROM family_pick WHERE $index = 'GSPC' AND session_date = $night AND state = 'listed'
        UNION SELECT ticker FROM index_family_pick WHERE index_code = $index AND session_date = $night AND state = 'listed'
        UNION SELECT ticker FROM dip_pick WHERE index_code = $index AND session_date = $night AND state = 'listed';";

    // Each placed fact the grammar reads, by the reading its facts were read from.
    static readonly IReadOnlyDictionary<string, string> GrammarReadingOf = JudgeFacts.All
        .Where(field => field.Source.StartsWith("ledger_reading: ", StringComparison.Ordinal))
        .Select(field => (field.Key, Reading: field.Source["ledger_reading: ".Length..]))
        .Where(one => IdeaGrammar.Readings.Contains(one.Reading, StringComparer.Ordinal))
        .ToDictionary(one => one.Key, one => one.Reading, StringComparer.Ordinal);

    // An index's winning picks no rule found, and for each reading their middle tenth and count, the most held first.
    public static (int Wins, IReadOnlyList<(string Reading, int Middle, int Picks)> Tenths) Summary(IReadOnlyList<ReviewPick> wins)
    {
        var tenths = GrammarReadingOf
            .Select(pair => (Reading: pair.Value, Held: wins.Select(win => win.Tenths.TryGetValue(pair.Key, out var tenth) ? tenth : (int?)null).OfType<int>().ToArray()))
            .Where(one => one.Held.Length > 0)
            .Select(one => (one.Reading, JudgeReview.Middle(one.Held), one.Held.Length))
            .OrderByDescending(one => one.Item3)
            .ThenBy(one => one.Reading, StringComparer.Ordinal)
            .ToArray();

        return (wins.Count, tenths);
    }

    public static async Task<(int Wins, IReadOnlyList<(string Reading, int Middle, int Picks)> Tenths)> ReadAsync(JudgeReviewDesk review, string databaseFile, string index, DateTimeOffset at, CancellationToken cancellation = default)
    {
        var worked = await review.WorkAsync(index, JudgeReviewDesk.WeekOf(at), cancellation);
        var wins = new List<ReviewPick>();

        await using var connection = new SqliteConnection(Data.StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        foreach (var one in worked.ClosedPicks.Where(one => one.Result > 0))
        {
            await using var command = connection.CreateCommand();

            command.CommandText = Listed;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$night", one.Pick.Night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            var found = false;

            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    found |= reader.GetString(0) == one.Pick.Ticker;
                }
            }

            if (!found)
            {
                wins.Add(one.Pick);
            }
        }

        return Summary(wins);
    }
}
