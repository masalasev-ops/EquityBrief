using System.Globalization;
using EquityBrief.Core.Loop;

namespace EquityBrief.Core.Judge;

// One picker version of an index as the store holds it: its row, its index, the order it was made in, the rule it runs on
// where it was made from one, the version it was made from, and what it was made from.
public sealed record PickerVersionRow(long Id, string Index, int Made, string? RuleLine, long? Parent, string MadeFrom);

// Where a waiting version stands on a night: run, or queued, by the cap or by the night's time.
public enum PickerSlot
{
    Runs = 1,
    QueuedForCap = 2,
    QueuedForTime = 3,
}

// From 24.33 the AI stock picker using its own rules, for each index on its own, on the operator's order of 2026-11-21 and
// their amendment of 2026-11-22: of an index's rules that passed, the one ranked best on 2005 to 2018 makes a new picker
// version, whose rule qualifies the stocks that take the place of round one's marks; the card and the page say what qualified
// and what was picked, or that no rule has passed yet; each night code checks the running version for failing; the running
// version and the one it most recently replaced always run, an older replaced version runs until the operator stops it, and a
// waiting version takes a slot within the survivors' cap and the night's time and otherwise queues, not run; each monthly run
// judges a version's case on the same nights, and the operator's click counts from the run to the first night after it.
// see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
// see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
public static class PickerVersions
{
    public const string FromRule = "rule";

    public const string FromLessons = "lessons";

    // How a version made from the month's lessons that trades no rule of its own reads on its page.
    public const string LessonsWords = "Picks as the picker does, with its month's lessons put before its second round and each stock's past cases on its sheet.";

    // A version made from the past cases: its index's running version with each stock's past-case line added to
    // its round-two sheet.
    // see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
    public const string FromPastCases = "past cases";

    // How a version made from the past cases reads on its page.
    public const string PastCasesWords = "Picks as the running version does, with one line added to each stock's facts in its second round: how past setups like it ended.";

    // A version made from the running version with the stocks its own account holds or waits on struck out: it reuses the
    // running version's answers each night and asks again only the rankings such a stock won a place in.
    // see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
    public const string FromHeldDropped = "held dropped";

    public const string HeldDroppedWords = "Picks as the running version does, with each stock its own account holds or has an order waiting for struck out of its second round, and only the rankings such a stock won a place in asked again.";

    public const string QueuedNotRun = "queued, not run";

    // The live closed picks a running version needs before the failing check reads it.
    public const int FailingFloor = 30;

    // The passed rule that makes an index's new version: the one ranked best on 2005 to 2018, its early edge against random
    // picks highest, ties by line; none where none passed.
    public static string? BestPassed(IEnumerable<(string Line, double? EarlyEdge)> passed) =>
        passed.Where(one => one.EarlyEdge is not null)
            .OrderByDescending(one => one.EarlyEdge)
            .ThenBy(one => one.Line, StringComparer.Ordinal)
            .Select(one => one.Line)
            .FirstOrDefault();

    // The stocks a rule qualifies on a night, taking the place of round one's marks: every member holding each of its bands
    // against the cut points its test read over 2005 to 2018, by ticker.
    public static IReadOnlyList<string> Qualified(PickerRule rule, IEnumerable<IdeaSetup> members, IReadOnlyDictionary<string, double[]> cuts) =>
    [
        .. members.Where(member => rule.Conditions.All(condition =>
                cuts.TryGetValue(condition.Reading, out var levels)
                && IdeaGrammar.Holds(condition, member.Readings.TryGetValue(condition.Reading, out var value) ? value : null, levels)))
            .Select(member => member.Ticker)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    // What the card says of a rule version's night: how many of the index's stocks its rule qualified and how many it picked,
    // its limit where a quarter of them is more than the limit and the best quarter otherwise.
    public static string RuleWords(string indexName, int qualified, int picked, bool past = false)
    {
        var when = past ? "that night" : "tonight";
        var quarter = (qualified + JudgePrompt.QuarterOf - 1) / JudgePrompt.QuarterOf;

        return qualified == 0 ? $"Its rule qualified none of the {indexName}'s stocks {when}."
            : quarter > JudgePrompt.MostPicks
                ? string.Create(CultureInfo.InvariantCulture, $"Its rule qualified {qualified} of the {indexName}'s stocks {when}. A quarter would be {quarter}; it picked ")
                    + (picked == JudgePrompt.MostPicks ? string.Create(CultureInfo.InvariantCulture, $"its limit of {picked}.") : string.Create(CultureInfo.InvariantCulture, $"{picked}, under its limit of {JudgePrompt.MostPicks}."))
            : string.Create(CultureInfo.InvariantCulture, $"Its rule qualified {qualified} of the {indexName}'s stocks {when} and it picked the best quarter: {picked}.");
    }

    // What the page says where no rule of the picker's has passed in an index.
    public static string NoRuleWords(string indexName, int tried) =>
        string.Create(CultureInfo.InvariantCulture, $"No rule of its own yet in the {indexName}: {tried} {(tried == 1 ? "rule" : "rules")} tried, none passed from 2019 on.");

    // The failing check over a running version's live closed picks in the order they closed, each its result per $1 risked:
    // failing where, from its 30th, it trails both the fund and random picks over the same nights, or, running on a rule, where
    // its mean is worse than the worst stretch of the same number of trades in a row over its tested years; the line in plain
    // words, none where it is not failing.
    public static string? Failing(string indexName, IReadOnlyList<double> live, double? fund, double? random, IReadOnlyList<double>? tested = null)
    {
        if (live.Count < FailingFloor)
        {
            return null;
        }

        var mean = live.Average();
        var trailing = fund is { } held && random is { } drawn && mean < held && mean < drawn;
        var worse = tested is { } years && WorstStretch(years, live.Count) is { } worst && mean < worst;
        var count = live.Count.ToString(CultureInfo.InvariantCulture);

        return (trailing, worse) switch
        {
            (true, true) => $"Trailing the {indexName} fund and random picks over its last {count} closed picks, and worse than any {count}-pick stretch from 2005 to 2018.",
            (true, false) => $"Trailing the {indexName} fund and random picks over its last {count} closed picks.",
            (false, true) => $"Worse over its last {count} closed picks than any {count}-pick stretch from 2005 to 2018.",
            _ => null,
        };
    }

    // The index's fund held over a trade's own sessions, in the risk the trade put up: its return from the session the trade
    // bought on to the one it sold on, over the trade's risk as a share of its buy; none without both closes.
    public static double? FundResult(decimal buy, decimal? stop, decimal? fundBought, decimal? fundSold) =>
        stop is { } floor && buy > floor && fundBought is { } from && from > 0m && fundSold is { } to
            ? Prices.Statistic.FromRatio(((to / from) - 1m) * buy / (buy - floor))
            : null;

    // The worst mean of any stretch of trades in a row of the length given; none where fewer trades stand.
    public static double? WorstStretch(IReadOnlyList<double> trades, int length)
    {
        if (length <= 0 || trades.Count < length)
        {
            return null;
        }

        var sum = trades.Take(length).Sum();
        var worst = sum;

        for (var at = length; at < trades.Count; at++)
        {
            sum += trades[at] - trades[at - length];
            worst = Math.Min(worst, sum);
        }

        return worst / length;
    }

    // Each waiting version's slot on a night, in the order they were made: within the survivors' cap and the versions the night
    // has time for each runs, and past them each queues, by the cap or by the night's time. The running version, the one it most
    // recently replaced and any older replaced version run apart from these and take none of them.
    public static IReadOnlyList<(PickerVersionRow Version, PickerSlot Slot)> Slots(IReadOnlyList<PickerVersionRow> waiting, int timeFor) =>
    [
        .. waiting.OrderBy(version => version.Made).Select((version, at) => (version,
            at >= Loop.Survivors.Room ? PickerSlot.QueuedForCap
            : at >= timeFor ? PickerSlot.QueuedForTime
            : PickerSlot.Runs)),
    ];

    // Whether a version's case stands at a monthly run: over the same nights, at least 50 closed trades, its mean result above
    // the running version's, the fund's and random picks'.
    public static bool CaseStands(int closed, double? mean, double? running, double? fund, double? random) =>
        closed >= PromotionRule.Trades && mean is { } own && running is { } theirs && fund is { } held && random is { } drawn
        && own > theirs && own > held && own > drawn;

    // Whether the operator's click counts: from the monthly run until the first night after it, the switch happening at that
    // night; and the line a case reads.
    public static bool ClickCounts(DateOnly monthlyRun, DateOnly firstNightAfter, DateOnly pressedOn, bool beforeTheNight) =>
        pressedOn >= monthlyRun && (pressedOn < firstNightAfter || (pressedOn == firstNightAfter && beforeTheNight));

    public static string WindowWords(DateOnly firstNightAfter) =>
        string.Create(CultureInfo.InvariantCulture, $"Press Promote before the night of {firstNightAfter:d MMM} to switch from that night.");

    // What a case reads at a monthly run where it does not stand: what it was short of, over the nights the version ran.
    public static string ShortWords(string indexName, DateOnly monthlyRun, int closed, double? mean, double? running, double? fund, double? random)
    {
        var at = string.Create(CultureInfo.InvariantCulture, $"Its case does not stand at the monthly run of {monthlyRun:d MMM}: ");

        return closed < PromotionRule.Trades ? at + string.Create(CultureInfo.InvariantCulture, $"{closed} closed trades over the nights it ran, under the {PromotionRule.Trades} a case needs.")
            : mean is not { } own ? at + "no result over the nights it ran."
            : running is { } theirs && own <= theirs ? at + "it did not beat the running version over the same nights."
            : fund is { } held && own <= held ? at + $"it did not beat the {indexName} fund over the same nights."
            : random is { } drawn && own <= drawn ? at + $"it did not beat random picks from the {indexName} over the same nights."
            : at + "the running version, the fund or random picks have no result over the same nights.";
    }

    // What a press reads where it does not count: after the window, or on a case that does not stand, nothing switches.
    public static string LateWords(DateOnly firstNightAfter, DateOnly nextMonthlyRun) =>
        string.Create(CultureInfo.InvariantCulture, $"Nothing was switched: a press counts only from a monthly run until the night of {firstNightAfter:d MMM}. ") + ClosedWords(nextMonthlyRun);

    public const string NoCaseWords = "Nothing was switched: this version's case does not stand at the newest monthly run.";

    public static string SwitchWords(int made, DateOnly firstNightAfter) =>
        string.Create(CultureInfo.InvariantCulture, $"Version {made} runs from the night of {firstNightAfter:d MMM}, the version it replaces kept running on paper beside it.");

    public static string StopWords(int made, DateOnly night) =>
        string.Create(CultureInfo.InvariantCulture, $"Version {made} stops from the night of {night:d MMM}, its record kept.");

    public const string NotStoppable = "Nothing was stopped: only a replaced version older than the most recent stops on a press.";

    public static string ClosedWords(DateOnly nextMonthlyRun) =>
        string.Create(CultureInfo.InvariantCulture, $"Goes live only at a monthly run: the next is {nextMonthlyRun:d MMM}.");

    // A month's monthly run, on its first Saturday.
    public static DateOnly MonthlyRunOf(int year, int month)
    {
        var day = new DateOnly(year, month, 1);

        while (day.DayOfWeek != DayOfWeek.Saturday)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    // The newest monthly run on or before a day, and the next after it.
    public static DateOnly NewestMonthlyRun(DateOnly day) =>
        MonthlyRunOf(day.Year, day.Month) is var run && run <= day ? run : MonthlyRunOf(day.AddMonths(-1).Year, day.AddMonths(-1).Month);

    public static DateOnly NextMonthlyRun(DateOnly day) =>
        MonthlyRunOf(day.Year, day.Month) is var run && run > day ? run : MonthlyRunOf(day.AddMonths(1).Year, day.AddMonths(1).Month);

    // The first night after a monthly run: the first session the exchange opens after it.
    public static DateOnly FirstNightAfter(DateOnly monthlyRun)
    {
        var day = monthlyRun.AddDays(1);

        while (!Bars.ExchangeClosures.IsSession(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }
}
