using static System.FormattableString;

namespace EquityBrief.Core.Loop;

// How many trades a test left out because the paper accounts would refuse them, the current rule's walk's and the change's.
// A stored test holding neither count was walked before the tester read the accounts' gates, so it counts such trades, and
// its change is neither approved nor promoted.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public sealed record LeftOutCounts(int Rule, int Change)
{
    // What the pages say of a change tested without the accounts' gates, and what refuses its approval and its promotion.
    public const string CountsThem = "This test counts trades your paper accounts would refuse; the next monthly run tests it without them";

    [System.Text.Json.Serialization.JsonIgnore]
    public string Words => Invariant($"Left out, as your paper accounts would refuse them: {Rule} of the rule's trades and {Change} of the change's");

    // The counts as a store holds them, none where either is not held.
    public static LeftOutCounts? Of(int? rule, int? change) => rule is { } own && change is { } changed ? new LeftOutCounts(own, changed) : null;

    // What a page says of a change's test: its counts, or that it counts such trades.
    public static string Said(LeftOutCounts? counts) => counts?.Words ?? CountsThem;
}
