using System.Text.Json;

namespace EquityBrief.Core.Paper;

// Why a closed trade is never compared with the index's other stocks bought and sold the same way. A closed trade holding
// neither its comparison nor one of these waits on those stocks' own sessions, and its comparison arrives by itself.
// see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
public static class Uncompared
{
    // Bought while its rule stated no plan to buy and sell by, so the index's other stocks are bought under none.
    public const string NoPlan = "no plan";

    // Its comparison was worked and no other stock's plan could be walked.
    public const string NoStock = "no stock";

    // Its rule kept no trade of its own on the page's pick, which the comparison is worked on.
    public const string NoTrade = "no trade";

    // The news kept its account from the buy its rule's own record made, which the comparison is worked on, so it was bought later.
    // see: Each strategy runs on paper without the news check beside its account
    public const string HeldBack = "held back";

    // Its order's price range had its account buy or sell on another day than its rule's own record, which the comparison is worked on.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    public const string InItsRange = "in its range";

    // It was closed because its version was replaced and not sold by its rule, which the comparison sells the other stocks by.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    public const string Replaced = "replaced";

    public static IReadOnlyList<string> Reasons { get; } = [NoPlan, NoStock, NoTrade, HeldBack, InItsRange, Replaced];

    // Why, in words that follow "because", for one trade or for several.
    public static string Because(string reason, int trades) => reason switch
    {
        NoPlan => (trades == 1 ? "it was" : "they were") + " bought before the rule had a plan to compare with",
        NoStock => "none of the index's other stocks could be bought and sold the same way",
        NoTrade => "the rule kept no trade of its own on " + (trades == 1 ? "it" : "them"),
        HeldBack => "the news held " + (trades == 1 ? "it" : "them") + " back to a later buy than the rule's own",
        InItsRange => "the most " + (trades == 1 ? "its order pays had it" : "their orders pay had them") + " bought or sold on another day than the rule's own",
        Replaced => (trades == 1 ? "it was" : "they were") + " closed when " + (trades == 1 ? "its" : "their") + " version was replaced",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "No closed trade goes uncompared for this reason."),
    };
}

// How many of a record's closed trades its mean comparison covers, how many never will be compared with each reason, and by
// subtraction how many are still to be.
public sealed record ComparedCount(int Closed, int Compared, IReadOnlyDictionary<string, int> Never)
{
    public int Waiting => Closed - Compared - Never.Values.Sum();

    public static ComparedCount Of(IReadOnlyCollection<(double? Edge, string? Uncompared)> closed) =>
        new(
            closed.Count,
            closed.Count(one => one.Edge is not null),
            closed.Where(one => one.Edge is null && one.Uncompared is not null)
                .GroupBy(one => one.Uncompared!, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal));

    // The reasons with their counts as a row stores them, in the reasons' own order.
    public string NeverJson() =>
        JsonSerializer.Serialize(Uncompared.Reasons.Where(Never.ContainsKey).ToDictionary(reason => reason, reason => Never[reason]));

    public static ComparedCount FromStored(int closed, int compared, string never) =>
        new(closed, compared, JsonSerializer.Deserialize<Dictionary<string, int>>(never) ?? []);

    // What the closed trades the mean does not cover wait on or never will have: none where it covers every one.
    public IReadOnlyList<string> Rest() =>
    [
        .. Waiting > 0 ? [FormattableString.Invariant($"{Waiting} not compared yet")] : Array.Empty<string>(),
        .. Uncompared.Reasons.Where(Never.ContainsKey).Select(reason => FormattableString.Invariant($"{Never[reason]} not compared because {Uncompared.Because(reason, Never[reason])}")),
    ];

    // The trades the mean covers out of those closed, then what the rest wait on or why they never will be.
    public string Over() =>
        FormattableString.Invariant($"over {Compared} of {Closed} closed {(Closed == 1 ? "trade" : "trades")}") + string.Concat(Rest().Select(one => ", " + one));

    // A record none of whose closed trades is compared: waiting alone, never alone for one reason, or both a count at a time.
    public string None()
    {
        var only = Never.Count == 1 && Waiting == 0 ? Never.Keys.Single() : null;

        return (Closed, only) switch
        {
            (1, null) => "Its one closed trade is not compared yet",
            (1, _) => "Its one closed trade is not compared, because " + Uncompared.Because(only!, 1),
            (_, not null) => FormattableString.Invariant($"None of its {Closed} closed trades is compared, because {Uncompared.Because(only, Closed)}"),
            _ when Never.Count == 0 => FormattableString.Invariant($"None of its {Closed} closed trades is compared yet"),
            _ => FormattableString.Invariant($"None of its {Closed} closed trades is compared: ") + string.Join(", ", Rest()),
        };
    }
}
