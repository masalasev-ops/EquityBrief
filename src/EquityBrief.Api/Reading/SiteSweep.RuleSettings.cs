using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// A strategy trading now on an index, by the index's name, with the settings its registration holds under their own names.
public sealed record RunningRule(string Index, string Family, IReadOnlyDictionary<string, double> Settings)
{
    // Every index's strategies trading on a night, off the register.
    public static IReadOnlyList<RunningRule> Of(IReadOnlyList<CandidateRow> register, DateOnly night) =>
    [
        .. from index in Web.App.Universes.Offered
           from family in LoopDecisions.LoopFamilies
           let live = RuleRegister.Accounts(family, index == Web.App.Universes.Large, index.Name, register, night).Live
           where live is not null
           select new RunningRule(index.Name, family, CandidateEvaluator.Read(live.Parameters)),
    ];
}

// What a page states of a strategy's buying and selling held to the settings that strategy runs with, read here off its registration
// by their own names and never through the code that words them: the rows of its own page, its full rule on Plans, the settings
// line of each pick's card and the price a sector heavyweight's card measures its stop and its risk from.
// see: A page states the settings its strategy runs with, and a check reads each beside its rule
public static partial class SiteSweep
{
    // The value a registration states for a ceiling that is off.
    const double NoCeiling = 1e9;

    public static bool StatesARule(string html) =>
        html.Contains("class=\"revision-card\"", StringComparison.Ordinal) || html.Contains("class=\"family-card", StringComparison.Ordinal) || html.Contains(SettingsLead, StringComparison.Ordinal)
        || html.Contains(HeavyweightsOwn, StringComparison.Ordinal);

    const string HeavyweightsOwn = "data-family=\"" + HeavyweightRule.Name + "\"";

    const string SettingsLead = "Its settings: ";

    public static IEnumerable<string> RuleSettingFaults(string html, string index, IReadOnlyList<RunningRule> running)
    {
        RunningRule? RuleOf(string family) => running.FirstOrDefault(rule => rule.Index == index && rule.Family == family);

        foreach (Match card in RevisionCards().Matches(html))
        {
            if (RuleOf(card.Groups["family"].Value) is not { } rule)
            {
                continue;
            }

            var rows = PlanRow().Matches(card.Groups["body"].Value).GroupBy(row => Plain(row.Groups["name"].Value)).ToDictionary(group => group.Key, group => Plain(group.First().Groups["said"].Value), StringComparer.Ordinal);

            string Row(string name) => rows.GetValueOrDefault(name) ?? "nothing";

            foreach (var (row, setting) in Unstated(rule, Row("How it buys"), Row("When it sells at a loss"), Row("When it takes profit"), Row("What it looks for")))
            {
                yield return $"{Named(rule)}: {setting}, and its page says: {row}";
            }
        }

        foreach (Match card in FamilyCards().Matches(html))
        {
            if (RuleOf(card.Groups["family"].Value) is not { } rule || FullRules().Match(card.Groups["body"].Value) is not { Success: true } full)
            {
                continue;
            }

            if (HowItSells.IsBook(rule.Family))
            {
                if (BoughtAtAnyOpen().Match(Plain(full.Groups["body"].Value)) is { Success: true } open)
                {
                    yield return $"{Named(rule)}: it buys only inside its price range, and its full rule says: {open.Value}";
                }

                continue;
            }

            if (RuleWordsOf().Match(full.Groups["body"].Value) is not { Success: true } words || !rule.Settings.ContainsKey("plan_entry"))
            {
                continue;
            }

            var said = Plain(words.Groups["said"].Value);

            foreach (var (_, setting) in Unstated(rule, said, said, said, null))
            {
                yield return $"{Named(rule)}: {setting}, and its full rule says: {said}";
            }

            foreach (var own in Replaced(rule, said))
            {
                yield return $"{Named(rule)}: its full rule states \"{own}\", which the plan it trades by replaced";
            }
        }

        foreach (Match line in SettingsLines().Matches(html))
        {
            var said = Plain(line.Groups["said"].Value);

            if (running.FirstOrDefault(rule => rule.Index == index && !HowItSells.IsBook(rule.Family) && said.StartsWith(StrategyNames.Of(rule.Family) + " rule", StringComparison.Ordinal)) is not { } rule
                || !rule.Settings.ContainsKey("plan_entry"))
            {
                continue;
            }

            foreach (var own in Replaced(rule, said))
            {
                yield return $"{Named(rule)}: a pick's card states \"{own}\" among its settings, which the plan it trades by replaced";
            }
        }

        if (RuleOf(HeavyweightRule.Name) is not { } heavyweights)
        {
            yield break;
        }

        foreach (Match card in OfAFamily().Matches(html).Where(card => card.Groups["family"].Value == HeavyweightRule.Name))
        {
            foreach (Match line in FromTheBuy().Matches(Plain(card.Groups["body"].Value)))
            {
                yield return $"{Named(heavyweights)}: its stop and its risk are measured from the close a stock was chosen at, and a card says: {line.Value}";
            }
        }
    }

    static string Named(RunningRule rule) => $"{StrategyNames.Of(rule.Family)} on the {rule.Index}";

    // Each setting its rule runs with that the words given do not state, with the words it should have stood in.
    static IEnumerable<(string Said, string Setting)> Unstated(RunningRule rule, string buys, string loss, string profit, string? looksFor)
    {
        double? At(string key) => rule.Settings.TryGetValue(key, out var value) ? value : null;

        static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        static string Figure(double value) => @"(?<![\d.])" + Regex.Escape(N(value));

        static bool Says(string said, string pattern) => Regex.IsMatch(said, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (HowItSells.IsBook(rule.Family))
        {
            var exit = Core.Loop.BookExits.Of(rule.Family, Web.App.Universes.Offered.First(one => one.Name == rule.Index).Code);
            var from = rule.Family == HeavyweightRule.Name ? "the close it was chosen at" : "the price it paid";

            if (!Says(buys, Figure(BookRanges.Widths.Ceiling) + " typical daily moves? above"))
            {
                yield return (buys, $"it buys no more than {N(BookRanges.Widths.Ceiling)} typical daily moves above the close it was chosen at");
            }

            if (!Says(loss, Figure(exit.Moves) + " typical daily moves? under " + from))
            {
                yield return (loss, $"its stop is {N(exit.Moves)} typical daily moves under {from}");
            }

            if (!Says(profit, Figure(exit.Multiple) + " times the risk") || !profit.Contains(from, StringComparison.Ordinal))
            {
                yield return (profit, $"its take-profit is {N(exit.Multiple)} times the risk from {from}");
            }

            if (exit.Half != profit.StartsWith("Half ", StringComparison.Ordinal))
            {
                yield return (profit, exit.Half ? "it sells half at its take-profit" : "it sells the whole at its take-profit");
            }

            // A half sold at that close is counted at its price; one sold at the next open is what that open paid.
            // see: Fundamentals sells at the next open after the close that decides it
            var counted = profit.Contains("counted at that price and not at a higher close", StringComparison.Ordinal);

            if (exit.Half && counted != profit.Contains(AtItsClose, StringComparison.Ordinal))
            {
                yield return (profit, counted ? "its half sells at the next open, at what that open pays" : "its half is counted at the take-profit price");
            }

            if (rule.Family == HeavyweightRule.Name && looksFor is not null && (At("fundReturn") == 1) != looksFor.Contains("sector's fund", StringComparison.Ordinal))
            {
                yield return (looksFor, At("fundReturn") == 1 ? "it compares a stock with its sector's fund" : "it compares a stock with its sector's other stocks");
            }

            yield break;
        }

        if (rule.Family == BreakoutRule.Name && looksFor is not null && (At("rangeCeiling") is > 0 and < NoCeiling) != looksFor.Contains("narrowed", StringComparison.Ordinal))
        {
            yield return (looksFor, At("rangeCeiling") is > 0 and < NoCeiling ? "it needs its daily ranges to have narrowed" : "it takes any daily range");
        }

        if (At("plan_entry") is not { } entry)
        {
            yield break;
        }

        if (entry == PlanHook.Distance && At("plan_distance") is { } distance && !Says(buys, Figure(distance) + " typical daily moves? under"))
        {
            yield return (buys, $"it waits {N(distance)} typical daily moves under its close");
        }

        if (entry == PlanHook.Average && !buys.Contains("20-day average as it stood the night it was picked", StringComparison.Ordinal))
        {
            yield return (buys, "it waits at its 20-day average of the night it was picked");
        }

        if (entry == PlanHook.NextOpen && !Says(buys, "next open|at the open the day after"))
        {
            yield return (buys, "it buys at the next open");
        }

        if (entry != PlanHook.NextOpen && At("plan_window") is { } window && !Says(buys, "up to " + N(window) + " (?:trading )?days"))
        {
            yield return (buys, $"its order waits up to {N(window)} days");
        }

        if (At("plan_range_ceiling") is { } ceiling && !Says(buys, Figure(ceiling) + " typical (?:daily moves?|days?) above"))
        {
            yield return (buys, $"it buys no more than {N(ceiling)} typical daily moves above its close");
        }

        if (At("plan_stop") is > 0 and var stop && !Says(loss, Figure(stop) + " typical daily moves? under the price it paid"))
        {
            yield return (loss, $"its stop is {N(stop)} typical daily moves under the price it paid");
        }

        if (At("plan_take_profit") is { } multiple)
        {
            var half = At("plan_take_profit_shape") is PlanHook.OnHalf or PlanHook.KeepingTheLast;

            if (!Says(profit, Figure(multiple) + " times the risk"))
            {
                yield return (profit, $"its take-profit is {N(multiple)} times the risk");
            }

            if (half != (profit.StartsWith("Half ", StringComparison.Ordinal) || profit.Contains("takes profit on half", StringComparison.Ordinal)))
            {
                yield return (profit, half ? "it sells half at its take-profit" : "it sells the whole at its take-profit");
            }
        }
    }

    // The stop or the target its setup started with that the words state though its plan placed another.
    static IEnumerable<string> Replaced(RunningRule rule, string said)
    {
        if (rule.Settings.TryGetValue("plan_stop", out var stop) && stop != PlanHook.RuleStop && OwnStop().Match(said) is { Success: true } placed)
        {
            yield return placed.Value;
        }

        if (rule.Settings.TryGetValue("plan_sale", out var sale) && sale != 0 && OwnTarget().Match(said) is { Success: true } target)
        {
            yield return target.Value;
        }
    }

    [GeneratedRegex("<div class=\"revision-card\"[^>]*\\bdata-family=\"(?<family>[^\"]*)\"[^>]*>(?<body>.*?)(?=<div class=\"revision-card\"|\\z)", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex RevisionCards();

    [GeneratedRegex("<div class=\"k\">(?<name>[^<]*)</div><div class=\"v\">(?<said>.*?)</div>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex PlanRow();

    // A card drawing a version its reader chose states that version's own rule, so its running strategy's is not held to it.
    [GeneratedRegex("<section class=\"family-card[^\"]*\"(?![^>]*\\bdata-variant=\"\\d)[^>]*\\bdata-family=\"(?<family>[^\"]*)\"[^>]*>(?<body>.*?)(?=<section class=\"family-card|\\z)", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex FamilyCards();

    [GeneratedRegex("<details class=\"fold fam-rule[^\"]*\"[^>]*>(?<body>.*?)</details>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex FullRules();

    [GeneratedRegex("<p class=\"rule-words\">(?<said>.*?)</p>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex RuleWordsOf();

    // What a page draws from one naming of a strategy to the next.
    [GeneratedRegex("\\bdata-family=\"(?<family>[^\"]*)\"(?<body>.*?)(?=\\bdata-family=\"|\\z)", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex OfAFamily();

    [GeneratedRegex(@"[\d.]+ typical daily moves? under the buy\b|\bmoves up to the buy, \$[\d,.]*\d|(?<!\baims for [\d.]*)[\d.]+ times the risk: \$[\d,.]*\d|\babove the buy, so it aims\b|\bworked again from the price it actually paid\b", RegexOptions.CultureInvariant)]
    private static partial Regex FromTheBuy();

    [GeneratedRegex("Its settings: (?<said>[^<]*)", RegexOptions.CultureInvariant)]
    private static partial Regex SettingsLines();

    [GeneratedRegex(@"\bbought at the next (?:open|session's open|trading day's open)\b(?!, inside)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BoughtAtAnyOpen();

    [GeneratedRegex(@"(?<!read from a )\bstop (?:at least )?[\d.]+(?: to [\d.]+)? (?:typical|moves)[^.,;]*|\bstop at that day's low|\bstop where its listing set it", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OwnStop();

    [GeneratedRegex(@"\btarget\b[^.,;]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OwnTarget();
}
