using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Judge;

// The AI stock picker's picks as the reviewer reads them: the family its review rows are written under, one a plan, and the
// random picks each pick is compared with. On a night the every-session table holds for the pick's index, a seeded draw of the
// index's members holding a row in it, as the reviewer draws for the rules' families; on a night it holds none, every member
// the picker's facts were written for, bought under the same plan, as before the table stood.
// see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
public static class PickerReviewed
{
    public const string Family = "the AI stock picker";

    // The family a pick's review rows are written under: the picker's, under the plan it was walked by.
    public static string FamilyOf(string hold, string shape) => Family + " under " + PickerCases.PlanWords(hold, shape);

    // Whether a review row's family is one of the picker's.
    public static bool IsPicker(string family) => family.StartsWith(Family + " under ", StringComparison.Ordinal);

    // The members a pick of a night is compared with: a seeded draw from the table's members where it holds the night, and
    // every member the facts were written for otherwise.
    public static IReadOnlyList<string> Compared(IReadOnlyList<string>? table, IReadOnlyList<string> every, string index, DateOnly night) =>
        table is { Count: > 0 } held ? Reviewer.Draw(held, index, night, Family) : every;

    // The seed a night's draw is ordered by, stored with the draw: each member is placed by the hash of this and its ticker.
    // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
    public static string Seed(string index, DateOnly night) =>
        index + "|" + night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "|" + Family;

    // How the comparison is named on every page.
    public const string DrawWords = "100 of the night's members drawn at random";
}
