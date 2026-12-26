using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;

namespace EquityBrief.Core.Candidates;

// A strategy stopped, with the instant its last rule was retired.
public sealed record StoppedStrategy(string Name, DateTimeOffset At);

// The strategies the operator stopped, read off the register and nowhere else: `register --stop` retires every rule of one on
// every index at one instant, each on evidence opening with one word, and a strategy retired so with no rule of it standing is
// stopped until one is registered again. Its rows stay stored; nothing works it, and no page or message names it.
//
// The strategies stopped are read once by whatever does the work, a run of the worker or a request to the read surface, and held
// for the whole of it, so every list asked in it leaves the same ones out. Held by nobody, none is stopped.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
public static class StoppedStrategies
{
    // The word the evidence of a retirement that stopped its strategy opens with, as one a promotion made opens with its own.
    public const string StoppedBy = "stopped";

    // The strategies that can be stopped: those a step closes the open trades and the waiting orders of.
    public static IReadOnlyList<string> CanStop { get; } = [DipRule.Name];

    // The strategy a register row's rule belongs to whatever its index, by the word the store keeps it under, and none for a
    // condition registered before the strategies were.
    public static string? StrategyOf(string evaluator) => CandidateEvaluators.Find(evaluator) switch
    {
        OwnStepCandidate own => own.SetupFamily,
        IndexRuleCandidate index => index.SetupFamily,
        FamilyRuleEvaluator rule => rule.Family,
        BookEvaluator book => book.Family,
        SwingFilterRule => SetupFamilies.Pullback,
        _ => null,
    };

    // The evaluators a strategy's rules name, one an index.
    public static IReadOnlyList<string> EvaluatorsOf(string strategy) =>
        [.. CandidateEvaluators.All.Select(evaluator => evaluator.Name).Where(name => string.Equals(StrategyOf(name), strategy, StringComparison.Ordinal))];

    public static bool IsStop(RegisterRow row) =>
        string.Equals(row.Event, CandidateFamily.Retired, StringComparison.Ordinal)
        && row.Evidence is { } evidence
        && evidence.StartsWith(StoppedBy, StringComparison.Ordinal);

    // The strategies stopped as of an instant, the newest stop of each, in the order the pages list the strategies.
    public static IReadOnlyList<StoppedStrategy> In(IEnumerable<RegisterRow> rows, DateTimeOffset at)
    {
        var known = rows.Where(row => row.RegisteredAt <= at).ToArray();
        var standing = CandidateFamily.Standing(known, at).Select(row => StrategyOf(row.Evaluator)).OfType<string>().ToHashSet(StringComparer.Ordinal);

        return
        [
            .. known
                .Where(IsStop)
                .Select(row => (Strategy: StrategyOf(row.Evaluator), row.RegisteredAt))
                .Where(stop => stop.Strategy is not null && !standing.Contains(stop.Strategy))
                .GroupBy(stop => stop.Strategy!, StringComparer.Ordinal)
                .Select(stops => new StoppedStrategy(stops.Key, stops.Max(stop => stop.RegisteredAt)))
                .OrderBy(stop => SetupFamilies.OrderOf(stop.Name)),
        ];
    }

    static readonly AsyncLocal<IReadOnlyList<StoppedStrategy>?> Held = new();

    // Held until it is let go, and only in the work that holds it.
    public static IDisposable Use(IReadOnlyList<StoppedStrategy> stopped)
    {
        var before = Held.Value;

        Held.Value = stopped;

        return new Scope(() => Held.Value = before);
    }

    public static IReadOnlyList<StoppedStrategy> Now => Held.Value ?? [];

    public static bool Is(string? strategy) => strategy is not null && Now.Any(stopped => string.Equals(stopped.Name, strategy, StringComparison.Ordinal));

    // A list of strategies with every stopped one left out, in its own order.
    public static IReadOnlyList<string> Running(IEnumerable<string> strategies) => [.. strategies.Where(strategy => !Is(strategy))];

    public static IReadOnlyList<SetupFamily> Running(IEnumerable<SetupFamily> strategies) => [.. strategies.Where(strategy => !Is(strategy.Name))];

    // The same list, and the names stopped, each as the one text a query reads a list from.
    public static string RunningJson(IEnumerable<string> strategies) => JsonSerializer.Serialize(Running(strategies));

    public static string NamesJson => JsonSerializer.Serialize(Now.Select(stopped => stopped.Name));

    // A step's stored words with every part of them that names a stopped strategy left out, so a night before its stop reads
    // without it too, and nothing where each part does. The steps join their parts by semicolons, the first often under a heading
    // a colon ends, and the fill step counts its comparisons in a clause of its own; a stored object is no sentence and stands.
    public static string Unsaid(string words)
    {
        if (words.StartsWith('{'))
        {
            return words;
        }

        var said = words;

        foreach (var name in Now.Select(stopped => Regex.Escape(stopped.Name)))
        {
            bool Names(string part) => Regex.IsMatch(part, $@"\b{name}(?:s|\(s\))?(?!\w)");

            said = Regex.Replace(said, $@", [^,;]*\b{name}\(s\)[^,;]*", string.Empty);

            if (!Names(said))
            {
                continue;
            }

            var parts = said.Split("; ");
            var kept = parts.Where(part => !Names(part)).ToArray();
            var heading = parts[0].IndexOf(": ", StringComparison.Ordinal) is > 0 and var colon ? parts[0][..colon] : string.Empty;

            said = string.Join("; ", kept);

            if (Names(parts[0]) && heading.Length > 0 && !Names(heading))
            {
                said = said.Length > 0 ? heading + ": " + said : heading;
            }
        }

        return said;
    }

    sealed class Scope(Action ended) : IDisposable
    {
        public void Dispose() => ended();
    }
}
