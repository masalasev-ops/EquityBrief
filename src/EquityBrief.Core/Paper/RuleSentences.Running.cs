using System.Text.RegularExpressions;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Paper;

// The rule a strategy runs with in words: the checks that pick a stock, from the settings its registration states, and then how it
// buys, where it sells at a loss and how it takes profit, from the plan it runs. The stop and the sale its setup started with are
// left out where that plan replaces them, and a check that reads a stop to pick a stock says it is read and not placed.
// see: A page states the settings its strategy runs with, and a check reads each beside its rule
public static partial class RuleSentences
{
    const string PlanOpens = "plan: ";

    const string HooksKey = "hooks";

    const string RoomKey = "stop";

    const string HoldKey = "hold";

    static readonly string[] RewardKeys = ["rewardToRisk", "rewardToRiskFloor"];

    static readonly string[] PlacedStopKeys = ["stopMoves", "stopFloor"];

    static readonly string[] BounceKeys = ["strength", "strengthFloor"];

    // What every trade of a rule pays, the last words of its full rule and no sentence of its own, which a page of several rules
    // would say over and over.
    const string CostSaid = ", each trade paying the published spread, half at each end.";

    // What a rule says of its setup's own stop or sale where its plan sells by it.
    const string OwnSale = "Its setup's own sale is ";

    // The plan a rule's settings state, none for one that runs its setup's own stop and sale.
    public static PlanCombination? PlanIn(IReadOnlyList<RuleChip> settings) =>
        settings.FirstOrDefault(chip => chip.Key == HooksKey) is { } hooks
        && PartsOf(hooks.Words).FirstOrDefault(part => part.StartsWith(PlanOpens, StringComparison.Ordinal)) is { } plan
            ? PlanPrices.Named(plan[PlanOpens.Length..])
            : null;

    // What an approval set on a rule beside its plan, none where it set nothing else.
    public static string? BesideThePlan(string? words) =>
        words is null ? null
        : PartsOf(words).Where(part => !part.StartsWith(PlanOpens, StringComparison.Ordinal)).ToArray() is { Length: > 0 } rest ? string.Join("; ", rest) : null;

    // Whether a setting places a trade its plan places instead: a breakout's or a report's stop, and a report's take-profit. A
    // bounce's room and the stop it is read from pick the stock, so they stand.
    static bool Replaced(RuleChip chip, PlanCombination plan) => chip.Key switch
    {
        _ when PlacedStopKeys.Contains(chip.Key) => plan.Stop != PlanPoints.RuleStop,
        "target" => plan.Exit != PlanPoints.RuleSale,
        _ => false,
    };

    // A rule's settings as its page draws them short: none its plan replaces, and a bounce's room and stop as the check they are.
    public static IReadOnlyList<RuleChip> AsRun(IReadOnlyList<RuleChip> settings) =>
        PlanIn(settings) is not { } plan ? settings
        :
        [
            .. settings.Where(chip => !Replaced(chip, plan)).Select(chip =>
                chip.Key == RoomKey && ReadFrom().IsMatch(chip.Words) ? chip with { Words = "room read from a " + chip.Words + " under" }
                : RewardKeys.Contains(chip.Key) ? chip with { Words = "room for " + chip.Words }
                : chip),
        ];

    // A plan as a sentence of its own, and its setup's own stop or sale where the plan uses it.
    public static string ItsPlan(PlanCombination plan, string ownStop, string ownSale) =>
        "It " + PlanSentence(plan) + "."
        + (plan.Stop == PlanPoints.RuleStop ? " Its setup's own stop is " + ownStop + "." : string.Empty)
        + (plan.Exit == PlanPoints.RuleSale ? " " + OwnSale + ownSale + "." : string.Empty);

    // A rule in full off its settings: what picks a stock, then its plan, its longest hold and what an approval set besides. None for a
    // rule running no plan, and for one with a setting no sentence reads.
    public static string? AsItRuns(IReadOnlyList<RuleChip> settings)
    {
        if (PlanIn(settings) is not { } plan)
        {
            return null;
        }

        var stop = settings.FirstOrDefault(chip => chip.Key == RoomKey)?.Words;
        var checks = new List<string>();

        foreach (var chip in settings.Where(chip => chip.Key is not (HooksKey or HoldKey or RoomKey or "target") && !PlacedStopKeys.Contains(chip.Key)))
        {
            if (Of(chip) is not { } sentence)
            {
                return null;
            }

            checks.Add(char.ToLowerInvariant(sentence[0]) + sentence[1..]
                + (RewardKeys.Contains(chip.Key) && stop is not null && ReadFrom().Match(stop) is { Success: true } read
                    ? $" to the next price band above, read from a stop {read.Groups[1].Value} to {read.Groups[2].Value} typical daily moves under the price"
                    : string.Empty));
        }

        if (checks.Count == 0)
        {
            return null;
        }

        var target = settings.FirstOrDefault(chip => chip.Key == "target")?.Words;
        var ownStop = settings.FirstOrDefault(chip => PlacedStopKeys.Contains(chip.Key)) is { } placed && PlacedAt().Match(placed.Words) is { Success: true } at
            ? $"{at.Groups[1].Value} typical daily {(at.Groups[1].Value == "1" ? "move" : "moves")} under the price"
            : "the one its setup was read with on the night it was picked";
        var ownSale = target is not null ? target["target ".Length..]
            : settings.Any(chip => BounceKeys.Contains(chip.Key)) ? "the next price band above"
            : "its stop, raised as the price climbs and never lowered";
        var hold = settings.FirstOrDefault(chip => chip.Key == HoldKey) is { } limit && Of(limit) is { } held ? " It " + char.ToLowerInvariant(held[0]) + held[1..] + "." : string.Empty;
        var beside = BesideThePlan(settings.First(chip => chip.Key == HooksKey).Words) is { } rest && Hooks(rest) is { } also ? " " + also + "." : string.Empty;

        return char.ToUpperInvariant(checks[0][0]) + string.Join("; ", checks)[1..] + ". " + (ItsPlan(plan, ownStop, ownSale) + hold + beside).TrimEnd('.') + CostSaid;
    }

    // The settings a night stored on a pick's card as its strategy's name carries them, for a pick placed under a plan: without the
    // stop and the sale the plan replaces, and a bounce's stop said as what its room is read from.
    public static string WithoutReplaced(string stored, PlanOrder? order)
    {
        if (order is null)
        {
            return stored;
        }

        var kept = PlanPrices.Named(order.Words)?.Exit == PlanPoints.RuleSale;
        var said = RoomStored().Replace(stored, "$1 times the risk, read from a stop $2 to $3 moves under the price");

        said = order.Stop == PlanPoints.RuleStop ? said : OwnStopStored().Replace(said, string.Empty);
        said = said.Replace(", bought on its first close under", ", picked on its first close under", StringComparison.Ordinal);

        return kept ? said : OwnTargetStored().Replace(said, string.Empty);
    }

    [GeneratedRegex(@"^stop ([0-9.]+) to ([0-9.]+) moves$", RegexOptions.CultureInvariant)]
    private static partial Regex ReadFrom();

    [GeneratedRegex(@"^stop (?:at least )?([0-9.]+) moves?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlacedAt();

    [GeneratedRegex(@"([0-9.]+) times the risk, the stop ([0-9.]+) to ([0-9.]+) moves", RegexOptions.CultureInvariant)]
    private static partial Regex RoomStored();

    [GeneratedRegex(@"(?:,| and) the stop (?:at least )?[0-9.]+ typical moves? beneath|, its stop where its listing set it", RegexOptions.CultureInvariant)]
    private static partial Regex OwnStopStored();

    [GeneratedRegex(@", the target at [0-9.]+ times the risk", RegexOptions.CultureInvariant)]
    private static partial Regex OwnTargetStored();
}
