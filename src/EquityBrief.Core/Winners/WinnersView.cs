namespace EquityBrief.Core.Winners;

// A winner's company as its index named it then, and whether its stock holds a page of its own today.
public sealed record WinnerCompany(string? Name, bool Linked);

// A month kept on an index and how many of its ten each reason answers, a reason answering none left out.
public sealed record WinnersMonth(DateOnly Month, IReadOnlyDictionary<string, int> Counts)
{
    public int Of(string reason) => Counts.GetValueOrDefault(reason);

    public int All => Counts.Values.Sum();
}

// What the page of the month's winners draws on an index: the month opened with its ten, the strategies whose settings began inside it,
// the day it was worked, and every month kept, newest first. No month where none is kept yet.
public sealed record WinnersView(
    string Index,
    DateOnly? Month,
    IReadOnlyList<MonthWinner> Ten,
    IReadOnlyList<(string Family, DateOnly From)> Started,
    DateOnly? WorkedOn,
    IReadOnlyList<WinnersMonth> Months,
    IReadOnlyDictionary<string, WinnerCompany> Companies)
{
    public static WinnersView None(string index) => new(index, null, [], [], null, [], new Dictionary<string, WinnerCompany>(StringComparer.Ordinal));

    // The months of the opened one's year, newest first.
    public IReadOnlyList<WinnersMonth> OfItsYear => [.. Months.Where(one => one.Month.Year == Month?.Year)];

    // The month kept before or after the one opened, none where it is the first or the last.
    public DateOnly? Before => Months.Where(one => one.Month < Month).Select(one => (DateOnly?)one.Month).Max();

    public DateOnly? After => Months.Where(one => one.Month > Month).Select(one => (DateOnly?)one.Month).Min();

    public int Since(string reason) => Months.Sum(one => one.Of(reason));
}
