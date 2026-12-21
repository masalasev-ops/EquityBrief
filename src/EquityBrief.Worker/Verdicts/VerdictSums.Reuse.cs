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
public sealed partial class VerdictSums
{
    const string NewestBasis = @"
        SELECT run_id, index_code, family, half, through, basis, worked_run FROM verdict_basis
        WHERE run_id = (SELECT run_id FROM run_log WHERE stage = 'verdict-sums' AND outcome IN ('ok', 'partial') ORDER BY rowid DESC LIMIT 1);";

    // The lines a run kept from the run before it, each with what it stands on, those it worked with the same, the run the kept
    // ones are read from, and why each line worked again was: the parts of what it stood on that moved, by name.
    sealed class Reuse(string? from, IReadOnlyDictionary<(string Index, string Family, string Half), VerdictBasis> held)
    {
        public string? From => from;

        public List<VerdictBasis> Kept { get; } = [];

        public List<VerdictBasis> Worked { get; } = [];

        public List<string> Moved { get; } = [];

        // Whether a line stands on what it stood on, said again through the session it was worked to; it is kept where it does.
        public bool Stands(string index, string family, string half, Func<DateOnly?, string> now)
        {
            if (!held.TryGetValue((index, family, half), out var was))
            {
                return false;
            }

            var words = now(was.Through);

            if (words == was.Words)
            {
                Kept.Add(was);

                return true;
            }

            Moved.Add($"{index} {family} {half}: {VerdictBasis.Moved(was.Words, words)}");

            return false;
        }

        // Whether every line of a group stands, none of them kept where one does not, since the group is worked as one.
        public bool AllStand(string index, string half, IReadOnlyList<(string Family, Func<DateOnly?, string> Now)> group)
        {
            var before = Kept.Count;

            if (group.Count > 0 && group.All(one => Stands(index, one.Family, half, one.Now)))
            {
                return true;
            }

            Kept.RemoveRange(before, Kept.Count - before);

            return false;
        }
    }

    async Task<Reuse> ReuseAsync(bool proof, CancellationToken cancellation)
    {
        if (proof)
        {
            return new Reuse(null, new Dictionary<(string, string, string), VerdictBasis>());
        }

        await using var connection = new SqliteConnection(SweepHistory.ConnectionString(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = NewestBasis;

        string? from = null;
        var held = new Dictionary<(string Index, string Family, string Half), VerdictBasis>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            from = reader.GetString(0);

            var basis = new VerdictBasis(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : Day(reader.GetString(4)), reader.GetString(5), reader.GetString(6));

            held[basis.Key] = basis;
        }

        return new Reuse(from, held);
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
