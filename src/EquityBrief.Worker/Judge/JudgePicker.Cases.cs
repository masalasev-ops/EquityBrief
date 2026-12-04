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

    const string IndexSessions = "SELECT ticker, session_date{0} FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date < $until ORDER BY session_date, ticker;";

    const string IndexSpan = "SELECT (SELECT MIN(session_date) FROM session_reading WHERE index_code = $index), (SELECT MAX(session_date) FROM session_reading WHERE index_code = $index);";

    // How many months of the table one statement reads, so no read holds the store from a writer for longer than those take.
    const int MonthsRead = 3;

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

    // An index's stocks on every session, each holding every reading matched on, and the walker over its prices: read from the
    // store once, whatever nights and holds are matched over it.
    internal sealed class IndexTable(
        string index,
        IReadOnlyList<string> matched,
        IReadOnlyList<(string Ticker, DateOnly Session, int Place, double[] Readings, double? Value)> rows,
        List<DateOnly> sessions,
        PlanPointTest.Walker walker)
    {
        public string Index => index;

        // The index's pool for a night: its members on every session the hold's walk ends before the night; and the night's own
        // readings of each member.
        public IndexCases For(DateOnly night, string hold)
        {
            var lastCase = PickerCases.LastCase(sessions, night, hold);
            var setups = new List<SimilarSetup>();
            var flagged = new List<PlanPointTest.FlaggedSetup>();
            var tonight = new Dictionary<string, double[]>(StringComparer.Ordinal);

            foreach (var (ticker, session, place, readings, value) in rows)
            {
                if (session == night)
                {
                    tonight[ticker] = readings;
                }
                else if (place >= 0 && place <= lastCase)
                {
                    setups.Add(new SimilarSetup(ticker, place, readings, 0));
                    flagged.Add(new PlanPointTest.FlaggedSetup(PickerRules.Family, ticker, session, 0, 0, null, null, 0, value));
                }
            }

            return new IndexCases(matched, new PickerCases.Pool(setups, matched.Count), setups, flagged, tonight, walker);
        }
    }

    readonly Dictionary<(string Index, string Day, string Plan), IndexCases> casesOf = [];

    IndexTable? tableOf;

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
            if (tableOf?.Index != slot.Index)
            {
                tableOf = await IndexTableAsync(connection, databaseFile, slot.Index, cancellation);
            }

            casesOf[(slot.Index, day, hold)] = index = tableOf.For(DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture), hold);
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

    // An index's every session read whole: its members on each, holding each reading matched on, a stock-session the check marked
    // skipped; and the walker over its prices, the caller's own where it holds one.
    internal static async Task<IndexTable> IndexTableAsync(SqliteConnection connection, string databaseFile, string index, CancellationToken cancellation, (PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar)? held = null)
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

        if (held is null)
        {
            var (walked, _, days) = await PlanPointTest.WalkerAsync(databaseFile, index, _ => { }, cancellation);

            held = (walked, days);
        }

        var sessions = held.Value.Calendar.ToList();
        var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);
        var rows = new List<(string Ticker, DateOnly Session, int Place, double[] Readings, double? Value)>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var (first, last) = (DateOnly.MaxValue, DateOnly.MinValue);

        await foreach (var row in Read(connection, IndexSpan, [("$index", index)], cancellation))
        {
            if (!row.IsDBNull(0))
            {
                (first, last) = (Day(row.GetString(0)), Day(row.GetString(1)));
            }
        }

        for (var from = first; from <= last; from = from.AddMonths(MonthsRead))
        {
            await using var command = connection.CreateCommand();

            command.CommandText = string.Format(CultureInfo.InvariantCulture, IndexSessions, string.Concat(read.Select((_, at) => FormattableString.Invariant($", json_extract(readings, $place{at})"))));
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$until", from.AddMonths(MonthsRead).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            for (var at = 0; at < read.Length; at++)
            {
                command.Parameters.AddWithValue(FormattableString.Invariant($"$place{at}"), FormattableString.Invariant($"$[{CatalogueAt[read[at]]}]"));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var (named, session) = (reader.GetString(0), Day(reader.GetString(1)));
                var ticker = names.TryGetValue(named, out var one) ? one : names[named] = named;

                // A stock-session the check marked unreliable or excluded is skipped.
                // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                if (marked.Skips(ticker, session) || Enumerable.Range(0, matched.Count).Any(at => reader.IsDBNull(2 + at)))
                {
                    continue;
                }

                rows.Add((ticker, session, sessions.BinarySearch(session), [.. Enumerable.Range(0, matched.Count).Select(at => reader.GetDouble(2 + at))], reader.IsDBNull(2 + valueAt) ? null : reader.GetDouble(2 + valueAt)));
            }
        }

        return new IndexTable(index, matched, rows, sessions, held.Value.Walker);
    }

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
