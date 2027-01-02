using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// An idea waiting for the operator's yes as the test it would be: its strategy's rule as it runs now with the idea's change, which is
// what its result on past prices is worked at and what it starts as.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
public sealed partial class SurvivorDesk
{
    const string WaitingIds = @"
        SELECT s.id FROM survivor s
        WHERE (SELECT t.state FROM survivor_state t WHERE t.survivor_id = s.id ORDER BY t.at DESC, t.rowid DESC LIMIT 1) = 'queued'
        ORDER BY s.index_code, s.family, s.id;";

    public async Task<IReadOnlyList<long>> WaitingIdsAsync(CancellationToken cancellation = default)
    {
        var ids = new List<long>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = WaitingIds;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            ids.Add(reader.GetInt64(0));
        }

        return ids;
    }

    // The test a waiting idea would be, or why it can be none.
    public async Task<(NewTest? Test, string? Why)> TestOfAsync(long id, CancellationToken cancellation = default)
    {
        if (await StoredAsync(id, cancellation) is not { } stored)
        {
            return (null, "no such idea is stored");
        }

        if (stored.State != Survivors.Queued)
        {
            return (null, "it does not wait");
        }

        var family = stored.Family == BookGrammar.Family ? QualityRule.Name : stored.Family;

        if ((await StandingAsync(stored.Index, family)).Live is not { } live)
        {
            return (null, NoRunning);
        }

        var (_, _, parameters, cannot) = stored.Family == BookGrammar.Family ? BookOf(stored, live) : RuleOf(stored, live);

        return cannot is null ? (NewTest.Of(stored.Index, family, live, parameters), null) : (null, cannot);
    }
}
