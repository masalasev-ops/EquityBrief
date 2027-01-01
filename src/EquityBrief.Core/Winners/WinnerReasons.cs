namespace EquityBrief.Core.Winners;

// What the six strategies did about a stock that rose most in a month: one of them held it for half its rise, or the one reason none
// did. A reason's own name is what the store keeps.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public sealed record WinnerReason(string Name, string Words, string Short, string Means);

public static class WinnerReasons
{
    public const string Caught = "caught";

    public const string NotPicked = "not-picked";

    public const string HeldBack = "held-back";

    public const string NotReached = "not-reached";

    public const string NoCash = "no-cash";

    public const string TooLate = "too-late";

    public const string TooEarly = "too-early";

    // Each in the order the page draws it.
    public static IReadOnlyList<WinnerReason> All { get; } =
    [
        new(Caught, "Caught", "Caught", "A strategy made at least half of the stock's rise."),
        new(NotPicked, "Never picked", "Never picked", "None of the six strategies held it, picked it or was waiting to buy it."),
        new(HeldBack, "Held back by the 8:30 check", "8:30 check", "A strategy was set to buy it, and the news read at 8:30 that morning stopped the order."),
        new(NotReached, "Never reached its price", "Never reached", "A strategy picked it, but its price never came to what the order would pay."),
        new(NoCash, "No cash", "No cash", "A strategy picked it when its account had too little cash left to buy it."),
        new(TooLate, "Bought too late", "Too late", "A strategy bought it after more than half of the rise was over."),
        new(TooEarly, "Sold too early", "Too early", "A strategy bought it in time, but sold it before it had made half of the rise."),
    ];

    // From the one that got furthest to the one that did least, which settles a stock more than one strategy answers for.
    static readonly string[] Furthest = [Caught, TooEarly, TooLate, NoCash, HeldBack, NotReached, NotPicked];

    public static int Reach(string name) => Array.IndexOf(Furthest, name) is >= 0 and var at ? at : throw new ArgumentException($"no reason is named {name}", nameof(name));

    public static WinnerReason Of(string name) => All.FirstOrDefault(one => one.Name == name) ?? throw new ArgumentException($"no reason is named {name}", nameof(name));
}

// The months the page holds and where each one's answers are read from.
public static class WinnerMonths
{
    // How many stocks a month names.
    public const int Ten = 10;

    public static DateOnly First { get; } = new(2019, 1, 1);

    // The first month the 8:30 check stopped an order in.
    public static DateOnly CheckedFrom { get; } = new(2026, 12, 1);

    // The first month read off the paper accounts. Most strategies' present settings began late in December 2026, so the accounts hold
    // too little of any month before it, and each month to then is today's settings worked over its prices.
    // see: A month to December 2026 shows what today's settings would have done and a later one what the paper accounts did
    public static DateOnly PaperFrom { get; } = new(2027, 1, 1);

    public const string Past = "past";

    public const string Paper = "paper";

    public static string ReadFrom(DateOnly month) => month >= PaperFrom ? Paper : Past;

    public static DateOnly Of(DateOnly day) => new(day.Year, day.Month, 1);

    // Every month that had ended by a day, oldest first.
    public static IReadOnlyList<DateOnly> EndedBy(DateOnly day)
    {
        var months = new List<DateOnly>();

        for (var month = First; month.AddMonths(1) <= day; month = month.AddMonths(1))
        {
            months.Add(month);
        }

        return months;
    }
}
