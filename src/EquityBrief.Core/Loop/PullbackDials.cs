using EquityBrief.Core.Candidates;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Sweep;

namespace EquityBrief.Core.Loop;

// The pullback rule's dials as the filter a line of the grammar states, and a filter as its settings one by one, so a line is
// read by what differs from the rule trading now.
// see: The pullbacks' search walks the swing filter's dials as grammar lines, chosen on 2005 to 2018 and judged together from 2019
public static class PullbackDials
{
    // The live rule's dials as a filter: the swing filter's registered floors, depth band, dry-up, arrival, reward and stop band,
    // the breadth off where its market gate is off, and no band strength, which the filter states none of; and on the S&P 400 and
    // 600 the same dials by their own rule's names, its band strength among them and its market floor off where it states none.
    public static IdeaFilter Of(IReadOnlyDictionary<string, double> parameters) => parameters.ContainsKey(IndexPullbackCandidate.StrengthParameter)
        ? new(
            parameters[IndexPullbackCandidate.StrengthParameter],
            parameters[IndexPullbackCandidate.MarketParameter] > 0 ? parameters[IndexPullbackCandidate.MarketParameter] : SweepGrid.MarketOff,
            parameters[IndexPullbackCandidate.DepthLowParameter],
            parameters[IndexPullbackCandidate.DepthHighParameter],
            parameters[IndexPullbackCandidate.DryUpParameter],
            (int)parameters[IndexPullbackCandidate.FreshnessParameter],
            parameters[IndexPullbackCandidate.RewardToRiskParameter],
            parameters[IndexPullbackCandidate.StopLowParameter],
            parameters[IndexPullbackCandidate.StopHighParameter],
            (int)parameters[IndexPullbackCandidate.BandParameter])
        : new(
        parameters["strengthFloor"],
        parameters.GetValueOrDefault(SwingFilterRule.MarketGateParameter, 1) == 0 ? SweepGrid.MarketOff : parameters["breadthFloor"],
        parameters["depthLow"],
        parameters["depthHigh"],
        parameters["dryUpCeiling"],
        (int)parameters["arrivalSessions"],
        parameters["rewardToRiskFloor"],
        parameters["stopLow"],
        parameters["stopHigh"],
        0);

    // The same, none where the rule states no such dials.
    public static IdeaFilter? Read(IReadOnlyDictionary<string, double> parameters)
    {
        try
        {
            return Of(parameters);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    // A rule's settings with a filter's dials in place of its own, each by the name the rule states it under: the swing filter's, or
    // those of the S&P 400's and 600's rules, where nought stands for a market floor or a volume ceiling the filter leaves out. Those
    // rules read one market level, so the filter's is their market check's as well, and a filter reading no market leaves it out.
    // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
    public static IReadOnlyDictionary<string, double> With(IReadOnlyDictionary<string, double> running, IdeaFilter filter)
    {
        var settings = new Dictionary<string, double>(running, StringComparer.Ordinal);
        var unread = double.IsNegativeInfinity(filter.Breadth);

        if (running.ContainsKey(IndexPullbackCandidate.StrengthParameter))
        {
            settings[IndexPullbackCandidate.StrengthParameter] = filter.Strength;
            settings[IndexPullbackCandidate.MarketParameter] = unread ? 0 : filter.Breadth;
            settings[IndexRuleCandidate.BreadthFloorParameter] = unread ? 0 : filter.Breadth;
            settings[IndexRuleCandidate.LargeBreadthParameter] = unread ? IndexRuleCandidate.NoMarketCheck : 0;
            settings[IndexPullbackCandidate.DepthLowParameter] = filter.DepthLow;
            settings[IndexPullbackCandidate.DepthHighParameter] = filter.DepthHigh;
            settings[IndexPullbackCandidate.DryUpParameter] = double.IsPositiveInfinity(filter.DryUp) ? 0 : filter.DryUp;
            settings[IndexPullbackCandidate.FreshnessParameter] = filter.Arrival;
            settings[IndexPullbackCandidate.RewardToRiskParameter] = filter.Reward;
            settings[IndexPullbackCandidate.StopLowParameter] = filter.StopLow;
            settings[IndexPullbackCandidate.StopHighParameter] = filter.StopHigh;
            settings[IndexPullbackCandidate.BandParameter] = filter.Band;

            return settings;
        }

        settings["strengthFloor"] = filter.Strength;
        settings["depthLow"] = filter.DepthLow;
        settings["depthHigh"] = filter.DepthHigh;
        settings["dryUpCeiling"] = filter.DryUp;
        settings["arrivalSessions"] = filter.Arrival;
        settings["rewardToRiskFloor"] = filter.Reward;
        settings["stopLow"] = filter.StopLow;
        settings["stopHigh"] = filter.StopHigh;
        settings[unread ? SwingFilterRule.MarketGateParameter : "breadthFloor"] = unread ? 0 : filter.Breadth;

        return settings;
    }

    // A filter's settings in the order its words give them, each by its own name.
    public static IReadOnlyList<(string Key, string Words)> Settings(IdeaFilter filter)
    {
        var words = filter.Words.Split(", ");
        string[] keys = ["strength floor", "market check", "depth band", "dry-up", "arrival", "reward"];
        var last = words[6].Split(" and ", 2);

        return [.. keys.Select((key, at) => (key, words[at])), ("stop", last[0]), ("band", last[1])];
    }

    // What a filter sets differently from another, each setting in its own words.
    public static IReadOnlyList<(string Key, string Words)> Differing(IdeaFilter filter, IdeaFilter from) =>
        [.. Settings(filter).Zip(Settings(from)).Where(pair => pair.First.Words != pair.Second.Words).Select(pair => pair.First)];
}
