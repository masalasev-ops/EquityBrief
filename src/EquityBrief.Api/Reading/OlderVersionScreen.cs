using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What an older version looked for and how it bought, sized and sold, in the past tense: a version trading a plan and a monthly one by
// the sentences its strategy's own page states the running version in, and one from before the plans by what its registration states.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static class OlderVersionScreen
{
    // The first session a monthly strategy had a stop and a take-profit of its own.
    static readonly DateOnly OwnExitFrom = CodeRevisions.All.First(one => one.Changed == CodeRevisions.BooksOwnExit).From!.Value;

    const string NoPrice = "It had no price to take profit at.";

    public static IReadOnlyList<OlderSetting> Settings(OlderVersion version, decimal risk)
    {
        if (version.Strategy == OlderVersions.FixedFive)
        {
            return
            [
                new("What it bought", FormattableString.Invariant($"The first {JudgePrompt.MostPicks} stocks of the AI stock picker's ranking each night. The picker's own account buys the best quarter of the stocks it marks, and never more than {JudgePrompt.MostPicks}.")),
                new("How it bought", "By each pick's own order, as the AI stock picker's account does."),
                new("How it sized a trade", "As the AI stock picker sizes its own."),
                new("When it sold", "By each pick's own stop, take-profit and time limit."),
            ];
        }

        var parameters = version.Registered is { } row ? CandidateEvaluator.Read(row.Parameters) : new Dictionary<string, double>();
        var stated = RevisionScreen.PlanRows(version.Strategy, version.Index, version.Registered, version.From);
        var plan = HowItSells.IsBook(version.Strategy) ? version.From < OwnExitFrom ? BeforeItsOwnExit(stated) : stated
            : PlanHook.Of(parameters) is null ? BeforeItsPlan(version.Strategy, parameters, stated)
            : stated;
        var parts = parameters.TryGetValue(QualityCandidate.BookParameter, out var held) ? (int?)held : null;

        return
        [
            new("What it looked for", LookedFor(version.Strategy, parameters, plan.LooksFor)),
            new("How it bought", PastWords.Of(plan.Buys)),
            new("How it sized a trade", PastWords.Of(HowItSizes.Of(version.Strategy, risk, parts))),
            new("When it sold at a loss", PastWords.Of(plan.Loss)),
            new("When it took profit", PastWords.Of(plan.Profit)),
            new("Time limit", PastWords.Of(plan.Limit)),
        ];
    }

    static string LookedFor(string strategy, IReadOnlyDictionary<string, double> parameters, string looksFor) => strategy switch
    {
        SetupFamilies.Pullback when parameters.ContainsKey("breakoutVolumeMultiple") => looksFor + " It also bought a stock that broke out over its recent prices.",
        QualityRule.Name when parameters.Keys.Any(key => key.StartsWith("score_", StringComparison.Ordinal)) => PastWords.Of(looksFor) + " " + PlainChanges.LearnedOrder,
        ImprovingRule.Name when parameters.GetValueOrDefault(ImprovingCandidate.FlagParameter) == 1 => PastWords.Of(looksFor[..(looksFor.IndexOf(". ", StringComparison.Ordinal) + 1)]) + " " + PlainChanges.NeededASign,
        QualityRule.Name or ImprovingRule.Name => PastWords.Of(looksFor),
        _ => looksFor,
    };

    // A monthly strategy before it had a stop and a take-profit of its own.
    static PlanRowsView BeforeItsOwnExit(PlanRowsView plan) =>
        plan with { Loss = "It had no stop.", Profit = NoPrice, Limit = plan.Limit.Replace("Otherwise it ", "It ", StringComparison.Ordinal) };

    // A price strategy before its registration stated how it buys and sells: at the next open, and out by what its setup set.
    static PlanRowsView BeforeItsPlan(string strategy, IReadOnlyDictionary<string, double> parameters, PlanRowsView plan)
    {
        double At(string key) => parameters.GetValueOrDefault(key);

        static string Said(FormattableString words) => FormattableString.Invariant(words);

        const string Under = "At the next open after a close ";

        switch (strategy)
        {
            case BreakoutRule.Name:
                return plan with
                {
                    Loss = Under + Said($"{At(BreakoutCandidate.StopMovesParameter)} typical daily moves under the highest close since it bought."),
                    Profit = NoPrice,
                };

            case DriftRule.Name:
                var least = Math.Max(At(DriftCandidate.StopFloorMovesParameter), At(IndexDriftCandidate.StopFloorParameter));
                var times = Math.Max(At(DriftCandidate.TargetRiskMultipleParameter), At(IndexDriftCandidate.TargetMultipleParameter));

                return plan with
                {
                    Buys = At(IndexDriftCandidate.EntryParameter) == 1 ? "At the open after the stock's first lower close." : plan.Buys,
                    Loss = Under + "under the lowest price of the day the stock jumped on its report"
                        + (least > 0 ? Said($", at least {least} typical daily {(least == 1 ? "move" : "moves")} away.") : "."),
                    Profit = Under + Said($"at the next price level up or at {times} times the risk, whichever came first."),
                };

            case DipRule.Name:
                return plan with
                {
                    Loss = Under + Said($"{At(DipCandidate.StopParameter)} typical daily moves under the one it was picked at."),
                    Profit = NoPrice + Said($" It sold at the next open once its {DipRule.RsiSessions}-day RSI, a measure of how fast a price is rising, closed over {DipCandidate.SellOf(parameters)}."),
                    Limit = Said($"Otherwise it sold at the close of day {At(DipCandidate.LimitParameter)} after the buy."),
                };

            default:
                return plan with
                {
                    Loss = Under + "under the stop set when it was picked.",
                    Profit = Under + "at the price level set when it was picked.",
                };
        }
    }
}
