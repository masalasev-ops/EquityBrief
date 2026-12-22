using System.Globalization;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Verdicts;

// A run works only what moved. Each line stands beside what it was worked from; the next run says the same again over the store
// as it is, and where the words are the same it keeps the line's rows under its own run, worked again by nothing. A half from
// 2019 stands through the session it was worked to until something it read up to that session moves, and a live account's
// weeks move with each new session. A proof run works every line.
// see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
// see: A sums line's opens, highs and lows are compared a month at a time to within the rounding a dividend leaves
public sealed partial class VerdictSums
{
    const string NewestBasis = @"
        SELECT run_id, index_code, family, half, through, basis, worked_run FROM verdict_basis
        WHERE run_id = (SELECT run_id FROM run_log WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial') ORDER BY rowid DESC LIMIT 1);";

    // The lines a run kept from the run before it, each with what it stands on, those it worked with the same, the run the kept
    // ones are read from, and why each line worked again was: the parts of what it stood on that moved, by name. An index's opens,
    // highs and lows through a session stand once for every line worked to it, and those a line was worked on are held for as long
    // as a line worked on them is kept, so what a line stands on cannot drift a rounding at a time.
    sealed class Reuse(string? from, IReadOnlyDictionary<(string Index, string Family, string Half), VerdictBasis> held, IReadOnlyDictionary<(string Index, DateOnly To), VerdictBasis> prices)
    {
        public string? From => from;

        public List<VerdictBasis> Kept { get; } = [];

        public List<VerdictBasis> Worked { get; } = [];

        public Dictionary<(string Index, DateOnly To), VerdictBasis> Prices { get; } = [];

        public List<string> Moved { get; } = [];

        // Whether a line stands on what it stood on, said again through the session it was worked to; it is kept where it does. A
        // line given the index's reading stands on its opens, highs and lows as well.
        public bool Stands(string index, string family, string half, Func<DateOnly?, string> now, VerdictInputs? read = null)
        {
            if (!held.TryGetValue((index, family, half), out var was))
            {
                return false;
            }

            var words = now(was.Through);
            var moved = VerdictBasis.Moved(was.Words, words);
            var to = was.Through ?? read?.Newest;

            if (read is not null && !(prices.TryGetValue((index, to!.Value), out var before) && VerdictPrices.Alike(before.Words, read.Months(to.Value))))
            {
                moved = moved.Length == 0 ? VerdictBasis.Months : moved + ", " + VerdictBasis.Months;
            }

            if (words == was.Words && moved.Length == 0)
            {
                Kept.Add(was);

                if (read is not null)
                {
                    Prices[(index, to!.Value)] = prices[(index, to.Value)];
                }

                return true;
            }

            Moved.Add($"{index} {family} {half}: {moved}");

            return false;
        }

        // Whether every line of a group stands, none of them kept where one does not, since the group is worked as one.
        public bool AllStand(string index, string half, IReadOnlyList<(string Family, Func<DateOnly?, string> Now)> group, VerdictInputs read)
        {
            var before = Kept.Count;

            if (group.Count > 0 && group.All(one => Stands(index, one.Family, half, one.Now, read)))
            {
                return true;
            }

            Kept.RemoveRange(before, Kept.Count - before);

            return false;
        }

        // A line the run worked, with the opens, highs and lows it stands on where it was given the index's reading.
        public void Work(VerdictBasis basis, VerdictInputs? read = null)
        {
            Worked.Add(basis);

            if (read is not null)
            {
                var to = basis.Through ?? read.Newest;

                Prices.TryAdd((basis.Index, to), new VerdictBasis(basis.Index, VerdictBasis.Prices, Text(to), to, read.Months(to), basis.WorkedRun));
            }
        }
    }

    async Task<Reuse> ReuseAsync(bool proof, CancellationToken cancellation)
    {
        if (proof)
        {
            return new Reuse(null, new Dictionary<(string, string, string), VerdictBasis>(), new Dictionary<(string, DateOnly), VerdictBasis>());
        }

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = NewestBasis;

        string? from = null;
        var held = new Dictionary<(string Index, string Family, string Half), VerdictBasis>();
        var prices = new Dictionary<(string Index, DateOnly To), VerdictBasis>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            from = reader.GetString(0);

            var basis = new VerdictBasis(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : Day(reader.GetString(4)), reader.GetString(5), reader.GetString(6));

            if (basis.Family == VerdictBasis.Prices)
            {
                prices[(basis.Index, basis.Through!.Value)] = basis;
            }
            else
            {
                held[basis.Key] = basis;
            }
        }

        return new Reuse(from, held, prices);
    }

    const string StoredBeta = "SELECT readings, pin, source FROM session_reading WHERE index_code = $index AND session_date = $session AND ticker = $ticker;";

    // The picks of a line that ended with a result, by night and stock, under the run before.
    const string HeldPicks = @"
        SELECT DISTINCT listed, ticker FROM verdict_trade
        WHERE run_id = $run_id AND index_code = $index AND family = $family AND half = $half AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL;";

    const string HeldChangePicks = @"
        SELECT DISTINCT listed, ticker FROM verdict_trade
        WHERE run_id = $run_id AND index_code = $index AND family >= $family AND family < $family || '~' AND half = $half AND result IS NOT NULL AND sold IS NOT NULL AND buy IS NOT NULL;";

    // The same picks of a line just worked.
    static IEnumerable<(DateOnly Night, string Ticker)> PicksOf(IEnumerable<VerdictLine> lines) =>
        lines.SelectMany(line => line.Rows).Where(row => row.Pick.Result is not null && row.Pick.Sold is not null && row.Pick.Buy is not null).Select(row => (row.Pick.Listed, row.Pick.Ticker)).Distinct();

    // Each stock's stored beta on each night a run asks for, read once: what a line's figures take and what the line stands on.
    sealed class StoredBetas(string databaseFile, string? from)
    {
        readonly Dictionary<(string Index, DateOnly Night, string Ticker), double?> held = [];

        public async Task<IReadOnlyList<((DateOnly Night, string Ticker) Pick, double? Stored)>> OfAsync(string index, IEnumerable<(DateOnly Night, string Ticker)> asked, CancellationToken cancellation)
        {
            (DateOnly Night, string Ticker)[] picks = [.. asked.Distinct()];

            if (picks.Any(pick => !held.ContainsKey((index, pick.Night, pick.Ticker))))
            {
                await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
                await connection.OpenAsync(cancellation);
                await using var command = connection.CreateCommand();

                command.CommandText = StoredBeta;
                command.Parameters.AddWithValue("$index", index);

                var session = command.Parameters.Add("$session", SqliteType.Text);
                var ticker = command.Parameters.Add("$ticker", SqliteType.Text);

                foreach (var pick in picks.Where(pick => !held.ContainsKey((index, pick.Night, pick.Ticker))))
                {
                    (session.Value, ticker.Value) = (VerdictSums.Text(pick.Night), pick.Ticker);

                    await using var reader = await command.ExecuteReaderAsync(cancellation);

                    held[(index, pick.Night, pick.Ticker)] = await reader.ReadAsync(cancellation) ? VerdictBetas.Of(reader.GetString(0), reader.GetString(1), reader.GetString(2)) : null;
                }
            }

            return [.. picks.Select(pick => (pick, held[(index, pick.Night, pick.Ticker)]))];
        }

        // What the betas of a line's picks say, of the line's own rows under the run before or of picks given.
        public async Task<string> SaidAsync(string index, IEnumerable<(DateOnly Night, string Ticker)> picks, CancellationToken cancellation) =>
            VerdictInputs.Betas(await OfAsync(index, picks, cancellation));

        public async Task<string> HeldAsync(string index, string family, string half, CancellationToken cancellation)
        {
            var picks = new List<(DateOnly Night, string Ticker)>();

            if (from is not null)
            {
                await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
                await connection.OpenAsync(cancellation);
                await using var command = connection.CreateCommand();

                command.CommandText = family == VerdictBasis.Changes ? HeldChangePicks : HeldPicks;
                command.Parameters.AddWithValue("$run_id", from);
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$family", family == VerdictBasis.Changes ? VerdictLoop.Prefix : family);
                command.Parameters.AddWithValue("$half", half);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    picks.Add((Day(reader.GetString(0)), reader.GetString(1)));
                }
            }

            return await SaidAsync(index, picks, cancellation);
        }
    }

    // Every row a kept line held under the run before, written again under this one, each figure as it was worked and when.
    static async Task<int> KeepAsync(string runId, Reuse reuse, IReadOnlyList<(string Index, string Family, string Half)> changes, Func<string, (string Name, object? Value)[], Task<int>> execute)
    {
        var rows = 0;

        foreach (var kept in reuse.Kept)
        {
            (string, object?)[] Of(string family, string half) =>
                [("$run_id", runId), ("$from", reuse.From), ("$index_code", kept.Index), ("$family", family), ("$half", half)];

            if (kept.Half == VerdictBasis.Revisions)
            {
                rows += await execute(KeepRevisions, [.. Of(kept.Family, kept.Half).Where(one => one.Item1 != "$half")]);

                continue;
            }

            var lines = kept.Family == VerdictBasis.Changes ? changes.Where(one => one.Index == kept.Index).Select(one => (one.Family, one.Half)).ToArray() : [(kept.Family, kept.Half)];

            foreach (var (family, half) in lines)
            {
                foreach (var keep in KeepLine)
                {
                    // The AI stock picker's running account's settings stand under its half from 2019, as they were stored.
                    rows += await execute(keep, Of(family, keep == KeepStops && half == VerdictHalf.Live && family.StartsWith(Core.Paper.PickerWalked.Running, StringComparison.Ordinal) ? VerdictHalf.Recent : half));
                }
            }
        }

        return rows;
    }

    // What a run kept and what it worked, in words, with its time and what moved each line it worked again.
    public static string ReusedWords(int kept, int keptRows, int worked, int workedRows, TimeSpan took, IReadOnlyList<string> moved) =>
        string.Create(CultureInfo.InvariantCulture, $"{kept} of {kept + worked} lines kept from the run before with their {keptRows:N0} rows, and {worked} worked with {workedRows:N0} rows, in {Math.Max(1, (int)Math.Round(took.TotalMinutes))} {((int)Math.Round(took.TotalMinutes) <= 1 ? "minute" : "minutes")}")
        + (moved.Count == 0 ? string.Empty : "; what moved: " + string.Join(", ", moved));
}
