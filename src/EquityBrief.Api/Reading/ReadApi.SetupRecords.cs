using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Core.Loop;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Each rule's record over past years, read once for its own page and for its picks' cards, Home and Tonight's tiles: the newest test
// over the long history on an index with its years, and beside a card's how long its trades last off the newest finished run of the
// verdict sums and its plan's moves off the newest run of the test of the buy and sell points.
// see: A card draws its rule's record through the one piece its rule's page reads
public sealed partial class ReadApi
{
    // A family's newest run of the test of the buy and sell points on an index, newest by the order its rows were written.
    const string LiveMoves = @"
        SELECT index_code, family, through, live_later_move, live_later_up, live_later_fills
        FROM plan_point WHERE rowid IN (SELECT MAX(rowid) FROM plan_point GROUP BY index_code, family)
        ORDER BY index_code, family;";

    public async Task<IReadOnlyList<PaperLongVerdict>> LongVerdictsAsync(string index)
    {
        var (rules, years) = await RuleTestsAsync(index, LongTest.Long);

        return [.. rules.Select(rule => PaperLongVerdict.Of(index, rule, years))];
    }

    public Task<SetupRecords> SetupRecordsAsync() => KeptAsync("setup-records", ReadSetupRecordsAsync);

    async Task<SetupRecords> ReadSetupRecordsAsync()
    {
        var records = new List<SetupLongRecord>();

        // On the operator's decision of 2026-11-18, for a month after the newest correction to the history, the correction on each
        // record whose newest run started on or after its day, which the box says beneath its figure.
        // see: A record the history was corrected under says for a month how many of its rule's trades the correction added and removed, or that none changed
        var correction = MarkRenderer.RecordCorrections[^1];
        var today = clock.SessionDateAt(clock.UtcNow);
        var shown = today >= correction.On && today < correction.On.AddMonths(1);
        var before = correction.On.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "T000000Z";

        foreach (var index in Universes.Offered.Select(choice => choice.Code))
        {
            var verdicts = await LongVerdictsAsync(index);
            var sums = await VerdictSumsAsync(index);

            foreach (var family in verdicts.Select(row => row.Family).Distinct(StringComparer.Ordinal))
            {
                if (PaperLongVerdict.RunningOf(verdicts, family) is not { } own)
                {
                    continue;
                }

                // A run's start is the stamp its id ends on, as yyyyMMddTHHmmssZ.
                records.Add(SetupLongRecord.Of(index, own, sums?.Of(family)?.Half(VerdictHalves.Recent)?.Held) with
                {
                    Correction = shown && own.Run is { Length: >= 16 } run && string.CompareOrdinal(run[^16..], before) >= 0 ? correction : null,
                });
            }
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = LiveMoves;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var (index, family) = (reader.GetString(0), reader.GetString(1));
            var through = int.Parse(reader.GetString(2).AsSpan(0, 4), CultureInfo.InvariantCulture);
            var at = records.FindIndex(record => record.Index == index && record.Family == family);

            // From the 23.10 correction of 2026-11-13 the live plan's moves from 2019, none before a run writes them.
            // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
            var moved = (at < 0 ? new SetupLongRecord(index, family, null, null, LongLedger.StandingFrom.Year, through) : records[at]) with
            {
                LiveMove = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                LiveUp = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                LiveFills = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                LiveThrough = through,
            };

            if (at < 0)
            {
                records.Add(moved);
            }
            else
            {
                records[at] = moved;
            }
        }

        return new SetupRecords(records);
    }
}
