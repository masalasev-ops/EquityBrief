using System.Globalization;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Judge;

// The reviewer's search for the picker's candidates, run inside the
// picker's own process: for each stock asked for on an index's night, the past cases most like it among the index's members on
// every session whose walk under the plan ends before the night, matched on the trained partner's most important readings or the
// sheet's where the index holds no fit, each walked under the plan; its line, and a row of it written once. The pool and the
// walker are built once an index a night and every walk is kept, so a stock asked for again by a later version reads them.
// see: The picker's past-case line walks a 2-week plan at 2 times the risk until its index has a version of its own, matched on the partner's ten most important readings
// see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
public sealed partial class JudgePicker
{
    const string PartnerImportances = @"
        SELECT c.reading FROM partner_cell c
        WHERE c.kind = 'importance' AND c.index_code = $index AND c.run_id = (SELECT run_id FROM partner_run WHERE index_code = $index AND run_id NOT LIKE 'partner-stock-%' ORDER BY ran_at DESC LIMIT 1)
        ORDER BY c.fifth;";

    const string IndexSessions = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index ORDER BY session_date, ticker;";

    const string HeldCases = "SELECT ticker, cases, reached, mean FROM picker_past_case WHERE session_date = $session AND index_code = $index AND plan = $plan;";

    // The sheet's readings the every-session table holds, each a reading of the ledger's catalogue the sheet reads alone.
    static readonly IReadOnlyList<string> SheetReadings =
    [
        .. JudgeFacts.All.Select(field => field.Source)
            .Where(source => source.StartsWith("ledger_reading: ", StringComparison.Ordinal))
            .Select(source => source["ledger_reading: ".Length..])
            .Where(column => LedgerReadings.All.Any(reading => reading.Column == column)),
    ];

    static readonly IReadOnlyDictionary<string, int> CatalogueAt = LedgerReadings.All.Select((reading, at) => (reading.Column, at)).ToDictionary(one => one.Column, one => one.at, StringComparer.Ordinal);

    internal sealed class IndexCases(IReadOnlyList<string> matched, PickerCases.Pool pool, IReadOnlyList<SimilarSetup> setups, IReadOnlyList<PlanPointTest.FlaggedSetup> flagged, IReadOnlyDictionary<string, double[]> tonight, PlanPointTest.Walker walker)
    {
        public IReadOnlyList<string> Matched => matched;

        public PickerCases.Pool Pool => pool;

        public IReadOnlyList<SimilarSetup> Setups => setups;

        public IReadOnlyList<PlanPointTest.FlaggedSetup> Flagged => flagged;

        public IReadOnlyDictionary<string, double[]> Tonight => tonight;

        public PlanPointTest.Walker Walker => walker;

        public Dictionary<(int Row, string Plan), (double Result, bool Reached)?> Walked { get; } = [];
    }

    readonly Dictionary<(string Index, string Day, string Plan), IndexCases> casesOf = [];

    // Each stock's line on the index's night under the slot's plan: worked once and written, or read where written already.
    async Task<IReadOnlyDictionary<string, string>> PastCaseLinesAsync(SqliteConnection connection, JudgeSlot slot, string day, string run, IReadOnlyList<string> tickers, CancellationToken cancellation)
    {
        var (hold, shape) = PickerCases.PlanOf(slot.Rule is { } line ? PickerRules.Parse(line).Rule : null);
        var plan = PickerCases.PlanWords(hold, shape);
        var lines = new Dictionary<string, string>(StringComparer.Ordinal);

        await foreach (var row in Read(connection, HeldCases, [("$session", day), ("$index", slot.Index), ("$plan", plan)], cancellation))
        {
            lines[row.GetString(0)] = PickerCases.Line(row.IsDBNull(1) ? null : new Expectation(row.GetInt32(1), row.GetInt32(2), row.GetDouble(3)), plan);
        }

        string[] asked = [.. tickers.Distinct(StringComparer.Ordinal).Where(ticker => !lines.ContainsKey(ticker))];

        if (asked.Length == 0)
        {
            return lines;
        }

        if (!casesOf.TryGetValue((slot.Index, day, hold), out var index))
        {
            casesOf[(slot.Index, day, hold)] = index = await IndexCasesAsync(connection, databaseFile, slot.Index, DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture), hold, cancellation);
        }

        var worked = new List<(string Ticker, Expectation? Expected, PastOdds? Ends, (double Median, double Low, double High)? Lasts)>();

        // Each case kept also walked under the plan's card: its stop the hold's typical moves under the price paid and its first
        // take-profit on the whole, so how the cases ended reads as the cards' do.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        var menu = JudgeMenu.HoldOf(hold);
        double? takeMoves = menu is { } held ? EquityBrief.Core.Prices.Statistic.FromRatio(JudgeMenu.TargetRisks) * held.StopMoves : null;

        foreach (var ticker in asked)
        {
            Expectation? expected = null;
            var ends = new List<(string End, double Result)>();
            var lasts = new List<double>();

            if (index.Tonight.TryGetValue(ticker, out var own))
            {
                expected = index.Pool.Expect(ticker, own, row =>
                {
                    if (!index.Walked.TryGetValue((row, plan), out var walked))
                    {
                        index.Walked[(row, plan)] = walked = index.Walker.PickerCase(index.Flagged[row], hold, shape) is { } one ? (one.Result, one.Reached) : null;
                    }

                    if (walked is not null && menu is { } kept && index.Walker.CardCase(index.Flagged[row].Ticker, index.Flagged[row].Session, kept.StopMoves, takeMoves, kept.Sessions) is { } card)
                    {
                        ends.Add(card);

                        // Where the case ended at the plan's time limit with no stop and no take-profit.
                        // see: The picker's past-case run keeps its cases' last closes at the time limit
                        if (index.Walker.CardEnd(index.Flagged[row].Ticker, index.Flagged[row].Session, kept.Sessions) is { } last)
                        {
                            lasts.Add(last);
                        }
                    }

                    return walked;
                });
            }

            worked.Add((ticker, expected, expected is null ? null : PlanOdds.Tally(ends), expected is null ? null : PlanOdds.PastEnds(lasts)));
            lines[ticker] = PickerCases.Line(expected, plan);
        }

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (ticker, expected, ended, lasts) in worked)
        {
            await using var command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = InsertCase;
            command.Parameters.AddWithValue("$session", day);
            command.Parameters.AddWithValue("$index", slot.Index);
            command.Parameters.AddWithValue("$plan", plan);
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$cases", (object?)expected?.Cases ?? DBNull.Value);
            command.Parameters.AddWithValue("$reached", (object?)expected?.Reached ?? DBNull.Value);
            command.Parameters.AddWithValue("$mean", (object?)expected?.Mean ?? DBNull.Value);
            command.Parameters.AddWithValue("$matched", string.Join(",", index.Matched));
            command.Parameters.AddWithValue("$took", (object?)ended?.Took ?? DBNull.Value);
            command.Parameters.AddWithValue("$timed", (object?)ended?.Timed ?? DBNull.Value);
            command.Parameters.AddWithValue("$stopped", (object?)ended?.Stopped ?? DBNull.Value);
            command.Parameters.AddWithValue("$end_median", (object?)lasts?.Median ?? DBNull.Value);
            command.Parameters.AddWithValue("$end_low", (object?)lasts?.Low ?? DBNull.Value);
            command.Parameters.AddWithValue("$end_high", (object?)lasts?.High ?? DBNull.Value);
            command.Parameters.AddWithValue("$run", run);
            await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return lines;
    }

    // The index's pool for a night: its members on every session the hold's walk ends before the night, holding each reading
    // matched on, a stock-session the check marked skipped; the night's own readings of each member; and the walker.
    internal static async Task<IndexCases> IndexCasesAsync(SqliteConnection connection, string databaseFile, string index, DateOnly night, string hold, CancellationToken cancellation)
    {
        var importances = new List<string>();

        await foreach (var row in Read(connection, PartnerImportances, [("$index", index)], cancellation))
        {
            importances.Add(row.GetString(0));
        }

        var matched = PickerCases.MatchedOn(importances, SheetReadings);
        var value = LedgerReadings.All.Single(reading => reading.Definition == Core.Families.RuleWording.LedgerReadingsWords.CompanyValue).Column;
        string[] read = [.. matched.Append(value).Distinct(StringComparer.Ordinal)];
        var valueAt = Array.IndexOf(read, value);
        var (walker, _, calendar) = await PlanPointTest.WalkerAsync(databaseFile, index, _ => { }, cancellation);
        var sessions = calendar.ToList();
        var lastCase = PickerCases.LastCase(sessions, night, hold);
        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var setups = new List<SimilarSetup>();
        var flagged = new List<PlanPointTest.FlaggedSetup>();
        var tonight = new Dictionary<string, double[]>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = string.Format(CultureInfo.InvariantCulture, IndexSessions, string.Concat(read.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
            command.Parameters.AddWithValue("$index", index);

            for (var at = 0; at < read.Length; at++)
            {
                command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{CatalogueAt[read[at]]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (ticker, session) = (reader.GetString(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture));

                // A stock-session the check marked unreliable or excluded is skipped.
                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (marked.Skips(ticker, session) || Enumerable.Range(0, matched.Count).Any(at => reader.IsDBNull(2 + at)))
                {
                    continue;
                }

                double[] readings = [.. Enumerable.Range(0, matched.Count).Select(at => reader.GetDouble(2 + at))];

                if (session == night)
                {
                    tonight[ticker] = readings;

                    continue;
                }

                var place = sessions.BinarySearch(session);

                if (place < 0 || place > lastCase)
                {
                    continue;
                }

                setups.Add(new SimilarSetup(ticker, place, readings, 0));
                flagged.Add(new PlanPointTest.FlaggedSetup(PickerRules.Family, ticker, session, 0, 0, null, null, 0, reader.IsDBNull(2 + valueAt) ? null : reader.GetDouble(2 + valueAt)));
            }
        }

        return new IndexCases(matched, new PickerCases.Pool(setups, matched.Count), setups, flagged, tonight, walker);
    }
}
