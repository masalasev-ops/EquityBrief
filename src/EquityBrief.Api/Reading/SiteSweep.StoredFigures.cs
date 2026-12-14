using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The Improvement loop's pages held to the store: every figure a page carries beside its stored row's name read again off that
// row, and a figure that differs, or a row the store does not hold, said.
// see: No page of the Improvement loop works out a figure beyond counting stored rows
public static partial class SiteSweep
{
    public const int StoredFigureAssertions = 1;

    public static bool NamesStoredRows(string html) => html.Contains(" data-stored=\"", StringComparison.Ordinal);

    public static IEnumerable<(string Kind, string Words)> StoredFigureFaults(string html, IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> held)
    {
        foreach (var drawn in StoredFigures.Read(html).Distinct())
        {
            if (held.GetValueOrDefault(drawn.Row) is not { } row)
            {
                yield return (SiteSweepResult.Money, $"it draws {drawn.Column} off the stored row {drawn.Row}, which the store does not hold");
            }
            else if (row.GetValueOrDefault(drawn.Column) is not { } figures || !figures.Contains(drawn.Held, StringComparer.Ordinal))
            {
                yield return (SiteSweepResult.Money, $"it draws {drawn.Column} as {drawn.Held} where the stored row {drawn.Row} holds {string.Join(" or ", row.GetValueOrDefault(drawn.Column) ?? ["no such figure"])}");
            }
        }
    }
}
