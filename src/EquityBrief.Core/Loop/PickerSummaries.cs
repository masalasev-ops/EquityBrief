using System.Globalization;
using System.Text;

namespace EquityBrief.Core.Loop;

// One member on one night of the early years as a summary reads it: its readings by column and its return over the month
// after, none where the month after is not held. No stock and no session is kept, so nothing a summary reads names one.
public sealed record SummaryRow(IReadOnlyDictionary<string, double> Readings, double? MonthAfter);

// One cell of a summary: the tenth of its reading, and of the second where it reads two; how many cases it holds; and their
// mean return over the month after, none where it holds none.
public sealed record SummaryCell(int Tenth, int? SecondTenth, int Cases, double? Mean);

// A summary: one reading by tenth, or two by tenth each, against the month after's return.
public sealed record PickerSummary(string Reading, string? Second, IReadOnlyList<SummaryCell> Cells)
{
    // How far apart the tenths' means stand, highest less lowest, over the cells holding a mean.
    public double Spread => Cells.Where(cell => cell.Mean is not null).Select(cell => cell.Mean!.Value).DefaultIfEmpty(0).Max()
        - Cells.Where(cell => cell.Mean is not null).Select(cell => cell.Mean!.Value).DefaultIfEmpty(0).Min();
}

// The summaries code builds over an index's members on every night of 2005 to 2018 for the picker's rules, on the operator's
// order of 2026-11-21: each reading by its tenths, the tenths read over those years, against the return over the month after,
// with each cell's count; the readings whose tenths stand furthest apart kept, and the strongest three read two by two. A row
// of 2019 on is never read.
// see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
public static class PickerSummaries
{
    // The sessions a month after holds.
    public const int MonthSessions = 21;

    // The readings kept, by how far apart their tenths stand, and of them how many are read two by two.
    public const int MostReadings = 12;

    public const int Paired = 3;

    // Each reading's summary over the rows given, the readings kept by spread, and the strongest three two by two.
    public static IReadOnlyList<PickerSummary> Of(IReadOnlyList<SummaryRow> rows, IEnumerable<string> readings)
    {
        var cuts = new Dictionary<string, double[]>(StringComparer.Ordinal);

        foreach (var reading in readings.Distinct(StringComparer.Ordinal))
        {
            if (IdeaGrammar.CutsOf(rows.Select(row => row.Readings.TryGetValue(reading, out var value) ? value : double.NaN)) is { } held)
            {
                cuts[reading] = held;
            }
        }

        var single = cuts.Keys.Order(StringComparer.Ordinal).Select(reading => One(rows, reading, cuts[reading]))
            .OrderByDescending(summary => summary.Spread).ThenBy(summary => summary.Reading, StringComparer.Ordinal)
            .Take(MostReadings)
            .ToArray();
        var strongest = single.Take(Paired).Select(summary => summary.Reading).ToArray();
        var pairs = new List<PickerSummary>();

        for (var first = 0; first < strongest.Length; first++)
        {
            for (var second = first + 1; second < strongest.Length; second++)
            {
                pairs.Add(Two(rows, strongest[first], cuts[strongest[first]], strongest[second], cuts[strongest[second]]));
            }
        }

        return [.. single, .. pairs];
    }

    // A row's tenth of a reading, none where it holds no finite value of it.
    static int? TenthOf(SummaryRow row, string reading, double[] cuts) =>
        row.Readings.TryGetValue(reading, out var value) && double.IsFinite(value) ? IdeaGrammar.TenthOf(value, cuts) : null;

    // Each summary tallied in one pass over the rows, a cell's sum and count by its place.
    static PickerSummary One(IReadOnlyList<SummaryRow> rows, string reading, double[] cuts)
    {
        var sums = new double[IdeaGrammar.Tenths];
        var counts = new int[IdeaGrammar.Tenths];

        foreach (var row in rows)
        {
            if (row.MonthAfter is { } after && TenthOf(row, reading, cuts) is { } tenth)
            {
                sums[tenth - 1] += after;
                counts[tenth - 1]++;
            }
        }

        return new PickerSummary(reading, null, [.. Enumerable.Range(0, IdeaGrammar.Tenths).Select(at => new SummaryCell(at + 1, null, counts[at], counts[at] == 0 ? null : sums[at] / counts[at]))]);
    }

    static PickerSummary Two(IReadOnlyList<SummaryRow> rows, string reading, double[] cuts, string second, double[] secondCuts)
    {
        var sums = new double[IdeaGrammar.Tenths * IdeaGrammar.Tenths];
        var counts = new int[IdeaGrammar.Tenths * IdeaGrammar.Tenths];

        foreach (var row in rows)
        {
            if (row.MonthAfter is { } after && TenthOf(row, reading, cuts) is { } tenth && TenthOf(row, second, secondCuts) is { } other)
            {
                var at = ((tenth - 1) * IdeaGrammar.Tenths) + other - 1;

                sums[at] += after;
                counts[at]++;
            }
        }

        return new PickerSummary(reading, second,
        [
            .. Enumerable.Range(0, sums.Length).Select(at => new SummaryCell((at / IdeaGrammar.Tenths) + 1, (at % IdeaGrammar.Tenths) + 1, counts[at], counts[at] == 0 ? null : sums[at] / counts[at])),
        ]);
    }

    // A summary in the prompt's words: its reading or readings and each cell's count and mean, a mean as a percentage of the
    // price to two places; no stock, no session and no year.
    public static string Words(PickerSummary summary)
    {
        var text = new StringBuilder();

        text.Append(summary.Second is null
            ? FormattableString.Invariant($"{summary.Reading} by tenth, the mean return over the month after:")
            : FormattableString.Invariant($"{summary.Reading} tenth by {summary.Second} tenth, the mean return over the month after:"));

        foreach (var cell in summary.Cells)
        {
            var at = cell.SecondTenth is { } other ? FormattableString.Invariant($"{cell.Tenth}/{other}") : cell.Tenth.ToString(CultureInfo.InvariantCulture);

            text.Append(FormattableString.Invariant($" {at}: {(cell.Mean is { } mean ? (mean * 100).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%" : "none")} over {cell.Cases}{(cell == summary.Cells[^1] ? "." : ";")}"));
        }

        return text.ToString();
    }
}
