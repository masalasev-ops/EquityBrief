using System.Globalization;
using EquityBrief.Core.History;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.History;

// From the operator's order of 2026-11-29 every code's wild closes settled from the store alone, asking no source: those a
// source confirmed or replaced in an earlier settling stand as they are; every other, an earlier settling's marks among them,
// kept where it lies within its session's high and low on half its 50-day volume or more, its standing mark lifted, and
// otherwise marked unreliable where no mark stands for it. Without the word it states what it would write and writes nothing.
// see: Every wild close is settled from the store alone, kept within its session's range on half its 50-day volume and marked otherwise
public sealed partial class SecondSourceFill
{
    public const string StoreStage = "check-settle-store";

    const string SourceSettled = "SELECT ticker, session_date, outcome FROM check_settled WHERE kind = 'wild';";

    const string CloseMarks = "SELECT ticker, first_session, kind, marked_at FROM unreliable_mark WHERE reading = 'close' AND first_session = last_session;";

    public async Task<IReadOnlyList<Settled>> SettleFromStoreAsync(bool word, TextWriter output, CancellationToken cancellation = default)
    {
        var runId = RunId(StoreStage);
        var startedAt = Instant(clock.UtcNow);
        var reader = new LongHistoryReader(databaseFile);
        var through = await reader.NewestStoredSessionAsync(cancellation);
        var bySource = new HashSet<(string, DateOnly)>();
        var marked = new HashSet<(string, DateOnly)>();

        await using (var connection = await OpenAsync(cancellation))
        {
            await using (var select = connection.CreateCommand())
            {
                select.CommandText = SourceSettled;

                await using var rows = await select.ExecuteReaderAsync(cancellation);

                while (await rows.ReadAsync(cancellation))
                {
                    if (StoreSettling.BySource(rows.GetString(2)))
                    {
                        bySource.Add((rows.GetString(0), Day(rows.GetString(1))));
                    }
                }
            }

            // The close marks standing: the newest row for each stock-session, a lift at the same instant counting last.
            var newest = new Dictionary<(string, DateOnly), (string At, string Kind)>();

            await using (var select = connection.CreateCommand())
            {
                select.CommandText = CloseMarks;

                await using var rows = await select.ExecuteReaderAsync(cancellation);

                while (await rows.ReadAsync(cancellation))
                {
                    var key = (rows.GetString(0), Day(rows.GetString(1)));
                    var row = (At: rows.GetString(3), Kind: rows.GetString(2));

                    if (!newest.TryGetValue(key, out var held) || string.CompareOrdinal(row.At, held.At) > 0 || (row.At == held.At && row.Kind == MarkedSessions.Lifted))
                    {
                        newest[key] = row;
                    }
                }
            }

            marked.UnionWith(newest.Where(one => one.Value.Kind != MarkedSessions.Lifted).Select(one => one.Key));
        }

        var codes = (await reader.SpansAsync(cancellation)).Select(span => span.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var settled = new List<Settled>();
        var (standing, lifted, newlyMarked) = (0, 0, 0);

        foreach (var ticker in codes)
        {
            var series = (await reader.CodeSeriesAsync(ticker, through, cancellation)).Series;
            var places = series.Select((bar, at) => (bar.Session, at)).ToDictionary(one => one.Session, one => one.at);
            var wild = PriceAudit.Wild(series).Where(session => session >= LongLedger.From).ToArray();
            var own = new List<Settled>();
            var marks = new List<(string Ticker, DateOnly First, DateOnly Last, string Reading, string Kind, string Why)>();

            foreach (var session in wild)
            {
                if (bySource.Contains((ticker, session)))
                {
                    standing++;

                    continue;
                }

                var outcome = StoreSettling.Judge(series, places[session]);
                var isMarked = marked.Contains((ticker, session));

                if (outcome == StoreSettling.Kept && isMarked)
                {
                    marks.Add((ticker, session, session, "close", MarkedSessions.Lifted, "a wild close the store keeps: within its high and low on half its 50-day volume or more"));
                    lifted++;
                }
                else if (outcome != StoreSettling.Kept && !isMarked)
                {
                    marks.Add((ticker, session, session, "close", MarkedSessions.Unreliable, "a wild close the store does not keep: " + outcome["marked: ".Length..]));
                    newlyMarked++;
                }

                own.Add(new Settled("wild", "all", ticker, session, "close", "d", outcome, null, 1));
            }

            if (word && own.Count > 0)
            {
                await WriteSettledAsync(runId, [], own, [], marks, [], cancellation);
            }

            settled.AddRange(own);
        }

        var kept = settled.Count(one => one.Outcome == StoreSettling.Kept);

        output.WriteLine(FormattableString.Invariant($"{StoreStage}: {settled.Count + standing} wild close(s) on {codes.Length} code(s): {standing} settled by a source and left as they are; of the {settled.Count} settled from the store, {kept} kept and {settled.Count - kept} marked ({settled.Count(one => one.Outcome == StoreSettling.OutsideRange)} outside their high and low, {settled.Count(one => one.Outcome == StoreSettling.ThinVolume)} under half their 50-day volume); {lifted} earlier mark(s) lifted, {newlyMarked} newly marked; no source asked"));

        if (!word)
        {
            output.WriteLine($"{StoreStage}: nothing written; give '--word' to write what the store settles");

            return settled;
        }

        await using (var connection = await OpenAsync(cancellation))
        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = @"
                INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
                VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";
            insert.Parameters.AddWithValue("$run_id", runId);
            insert.Parameters.AddWithValue("$stage", StoreStage);
            insert.Parameters.AddWithValue("$started_at", startedAt);
            insert.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
            insert.Parameters.AddWithValue("$rows", settled.Count);
            insert.Parameters.AddWithValue("$detail", FormattableString.Invariant($"{kept} kept, {settled.Count - kept} marked, {standing} left as a source settled them, {lifted} lifted, {newlyMarked} newly marked"));
            await insert.ExecuteNonQueryAsync(cancellation);
        }

        return settled;
    }

    // Each source's close the settlings recorded for a stock-session, the newest by source, the proof's own rows apart.
    const string RecordedCloses = @"
        SELECT source, source_close, scaled_close FROM price_check
        WHERE ticker = $ticker AND session_date = $session AND purpose IN ('settle', 'wild', 'stretch') AND source_close IS NOT NULL
        ORDER BY run_id;";

    // The corrected stock-sessions drawn by the seed as the proof draws them, each with the provider's close and each source's
    // close the settling recorded when it corrected it, asking no source and writing nothing.
    public async Task<IReadOnlyList<(string Ticker, DateOnly Session, decimal? Provider, IReadOnlyDictionary<string, (decimal Own, decimal? Scaled)> Recorded)>> ProofFromStoreAsync(int count, string seed, TextWriter output, CancellationToken cancellation = default)
    {
        var corrected = await CorrectionsAsync(cancellation);
        var drawn = corrected.OrderBy(one => Hash(FormattableString.Invariant($"{seed}|{one.Ticker}|{one.Session:yyyy-MM-dd}")), StringComparer.Ordinal).Take(count).OrderBy(one => one.Ticker, StringComparer.Ordinal).ThenBy(one => one.Session).ToArray();
        var reader = new LongHistoryReader(databaseFile);
        var shown = new List<(string, DateOnly, decimal?, IReadOnlyDictionary<string, (decimal, decimal?)>)>();

        output.WriteLine(FormattableString.Invariant($"{StoreStage}: {drawn.Length} of {corrected.Count} corrected stock-session(s) drawn by the seed {seed}, each with the closes its settling recorded; no source asked"));

        await using var connection = await OpenAsync(cancellation);

        foreach (var (ticker, session) in drawn)
        {
            var provider = await reader.ProviderCloseAsync(ticker, session, cancellation);
            var recorded = new Dictionary<string, (decimal, decimal?)>(StringComparer.Ordinal);

            await using (var select = connection.CreateCommand())
            {
                select.CommandText = RecordedCloses;
                select.Parameters.AddWithValue("$ticker", ticker);
                select.Parameters.AddWithValue("$session", Text(session));

                await using var rows = await select.ExecuteReaderAsync(cancellation);

                while (await rows.ReadAsync(cancellation))
                {
                    recorded[rows.GetString(0)] = (Money.FromStorage(rows.GetString(1)), rows.IsDBNull(2) ? null : Money.FromStorage(rows.GetString(2)));
                }
            }

            shown.Add((ticker, session, provider?.RawClose, recorded));

            var sources = recorded.Count == 0 ? "no source's close recorded" : string.Join(", ", recorded.OrderBy(one => one.Key, StringComparer.Ordinal).Select(one => FormattableString.Invariant($"{one.Key}'s {Shown(one.Value.Item1)}, at the store's scale {Shown(one.Value.Item2)}")));

            output.WriteLine(FormattableString.Invariant($"{StoreStage}: proof {session:yyyy-MM-dd} {ticker}: the provider's close {Shown(provider?.RawClose)}; {sources}"));
        }

        return shown;
    }
}
