using EquityBrief.Core.Cards;
using EquityBrief.Core.Filter;

namespace EquityBrief.Core.Paper;

// One strategy's own market check on a night: whether it may buy, and the share of stocks over their 200-day average it needs, none
// where it reads another thing.
public readonly record struct StrategyCheck(string Strategy, bool CanBuy, double? Needs);

// What the strategies' own market checks came to on a night, as the box at the top of Plans says it: how many of those that check can
// buy, which can't and the share each needs, and the level its gauge marks. Code writes every word of it from the checks alone, so the
// box and the strategies can never say two things, and its one word for the market is the one Home and the Run page use.
// see: The top of Plans says each fact once, and its market box counts the strategies whose own check lets them buy
// see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
public sealed record MarketCheckSaid(string State, string Head, string Said, double? Level)
{
    public const string Unread = "unread";

    // The market's word on a night, as the class its colour is drawn by.
    public static string StateOf(double? share, IReadOnlyList<StrategyCheck> checks) =>
        share is null ? Unread : MarketLabel.Of(share, checks.Count(check => check.CanBuy), checks.Count);

    public const string NotRead = "The share of stocks above their 200-day average could not be read tonight.";

    public const string NoneChecks = "No strategy checks the market here";

    public const string Why = "Buying when most stocks are falling has lost money in the past.";

    // The checks of a night as its index's strategies read them, out of all that run there. Strategies that read one level are named
    // together with it; where each has its own, the ones that can't buy are named with theirs and the others after them.
    public static MarketCheckSaid Of(string index, double? share, IReadOnlyList<StrategyCheck> checks, int strategies)
    {
        var shut = checks.Where(check => !check.CanBuy).ToArray();
        var open = checks.Where(check => check.CanBuy).ToArray();
        var levels = checks.Select(check => check.Needs).Distinct().ToArray();

        // A strategy whose check also reads the VIX may buy with the share under its level, so a level is said as needed by those that
        // can buy only where the share stands at it, and the gauge marks no level a strategy that can buy stands under.
        bool Reached(StrategyCheck check) => share is null || check.Needs is not { } needs || share >= needs;

        var alike = levels.Length == 1 && (open.Length == 0 || shut.Length == 0);
        double? level = shut.Any(check => check.Needs is not null) ? shut.Max(check => check.Needs) : open.Where(Reached).Max(check => check.Needs);
        var state = StateOf(share, checks);
        var counted = checks.Count switch
        {
            1 => open.Length == 1 ? "the one strategy that checks can buy" : "the one strategy that checks can't buy",
            2 when shut.Length == 0 => "both strategies that check can buy",
            _ when shut.Length == 0 => FormattableString.Invariant($"all {checks.Count} strategies that check can buy"),
            _ when open.Length == 0 => FormattableString.Invariant($"{(checks.Count == 2 ? "neither" : "none")} of the {checks.Count} strategies that check can buy"),
            _ => FormattableString.Invariant($"{open.Length} of the {checks.Count} strategies that check can buy"),
        };
        var head = checks.Count == 0 ? NoneChecks : (state == Unread ? "Not read" : char.ToUpperInvariant(state[0]) + state[1..]) + ": " + counted;
        var said = new List<string>
        {
            share is { } read
                ? FormattableString.Invariant($"{(level is { } against ? FloorShare.Percent(read, against) : FormattableString.Invariant($"{read * 100:0.0}"))}% of {index} stocks are above their 200-day average.")
                : NotRead,
        };

        if (checks.Count == 0)
        {
            return new(state, head, said[0], level);
        }

        if (alike && level is { } needed)
        {
            said.Add(FormattableString.Invariant($"{Names(checks)} {(checks.Count == 1 ? "needs" : "need")} at least {Share(needed)}{(shut.Length == 0 ? string.Empty : checks.Count == 1 ? ", so it waits" : ", so they wait")}."));
        }
        else
        {
            foreach (var group in shut.GroupBy(check => check.Needs).OrderByDescending(group => group.Key))
            {
                StrategyCheck[] own = [.. group];

                said.Add(group.Key is { } floor
                    ? FormattableString.Invariant($"{Names(own)} {(own.Length == 1 ? "needs" : "need")} {Share(floor)}, so {(own.Length == 1 ? "it" : "they")} can't buy now.")
                    : FormattableString.Invariant($"{Names(own)} {(own.Length == 1 ? "checks the market its" : "check the market their")} own way, and can't buy now."));
            }

            if (open.Length > 0)
            {
                said.Add(shut.Length == 0
                    ? FormattableString.Invariant($"{Names(open)} {(open.Length == 1 ? "checks the market its" : "each check the market their")} own way here.")
                    : FormattableString.Invariant($"{Names(open)} can: {(open.Length == 1 ? "it" : "each")} checks the market its own way here."));
            }
        }

        if (strategies - checks.Count is > 0 and var others)
        {
            said.Add(FormattableString.Invariant($"The other {(others == 1 ? "one doesn't" : Number(others) + " don't")} check this{(open.Length == 0 ? " and can still buy" : string.Empty)}."));
        }

        // Why they check, said where all of them read the market one way tonight.
        if (shut.Length == 0 || open.Length == 0)
        {
            said.Add(Why);
        }

        return new(state, head, string.Join(" ", said), level);
    }

    // The levels as the box writes them: whole where they are whole.
    public static string Share(double level) => FormattableString.Invariant($"{level * 100:0.#}%");

    static string Names(IReadOnlyList<StrategyCheck> checks)
    {
        string[] names = [.. checks.Select(check => StrategyNames.Of(check.Strategy))];

        return names.Length == 1 ? names[0] : string.Join(", ", names[..^1]) + " and " + names[^1];
    }

    static string Number(int count) => count switch
    {
        2 => "two",
        3 => "three",
        4 => "four",
        5 => "five",
        _ => count.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
