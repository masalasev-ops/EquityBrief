using EquityBrief.Core.History;

namespace EquityBrief.Worker.History;

// The named codes a settling corrected whose rows are not written again: each code's stock-sessions marked unreliable from its
// first corrected session through the newest stored session, so every reader of the every-session table skips them. A code
// with no correction is listed and left. Without the word it lists them and writes nothing.
// see: A corrected code whose rows are not written again is marked unreliable from its first corrected session on
public sealed partial class SecondSourceFill
{
    public const string NotWrittenAgain = "marked: corrected and its rows not written again, on the operator's answer of 2026-11-29";

    public async Task<IReadOnlyList<Settled>> MarkCodesAsync(IReadOnlySet<string> codes, bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var runId = RunId(SettleStage);
        var startedAt = Instant(clock.UtcNow);
        var through = await new LongHistoryReader(databaseFile).NewestStoredSessionAsync(cancellation);
        var first = new Dictionary<string, (DateOnly First, int Sessions)>(StringComparer.Ordinal);

        await using (var connection = await OpenAsync(cancellation))
        {
            await using var select = connection.CreateCommand();

            select.CommandText = $"SELECT ticker, MIN(session_date), COUNT(DISTINCT session_date) FROM long_fill_bar WHERE kind = '{SecondSources.CorrectionKind}' GROUP BY ticker;";

            await using var rows = await select.ExecuteReaderAsync(cancellation);

            while (await rows.ReadAsync(cancellation))
            {
                if (codes.Contains(rows.GetString(0)))
                {
                    first[rows.GetString(0)] = (Day(rows.GetString(1)), rows.GetInt32(2));
                }
            }
        }

        foreach (var code in codes.Order(StringComparer.Ordinal))
        {
            output.WriteLine(first.TryGetValue(code, out var held)
                ? FormattableString.Invariant($"{SettleStage}: {code}: {held.Sessions} corrected session(s), marked unreliable from {held.First:yyyy-MM-dd} through {through:yyyy-MM-dd}")
                : FormattableString.Invariant($"{SettleStage}: {code}: no corrected session, left as it stands"));
        }

        Settled[] settled = [.. first.OrderBy(pair => pair.Key, StringComparer.Ordinal).Where(pair => pair.Value.First <= through)
            .Select(pair => new Settled("codes", "all", pair.Key, pair.Value.First, "close", CheckSettling.Priced, NotWrittenAgain, null, 1))];

        output.WriteLine(FormattableString.Invariant($"{SettleStage}: {settled.Length} of {codes.Count} code(s) to mark unreliable from their first corrected session; no source asked"));

        if (!word)
        {
            output.WriteLine($"{SettleStage}: nothing written; give '--word' to mark them");

            return [];
        }

        await WriteSettledAsync(runId, [], settled, [], [.. settled.Select(one => (one.Ticker, one.Session, through, one.Reading, MarkedSessions.Unreliable, "corrected from a source and its rows not written again"))], [], cancellation);
        await LogSettleAsync(runId, startedAt, settled, cancellation);
        output.WriteLine(FormattableString.Invariant($"{SettleStage}: {settled.Length} code(s) marked unreliable"));

        return settled;
    }
}
