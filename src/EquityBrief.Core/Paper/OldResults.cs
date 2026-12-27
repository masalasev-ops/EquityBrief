using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Paper;

// Which of an index's stored past setups a test counts: those from 2019, which each monthly run works again, and those to 2018,
// which a run by hand alone does.
[Flags]
public enum PastSetupsRead
{
    None = 0,
    Since2019 = 1,
    To2018 = 2,
    Both = Since2019 | To2018,
}

// Each time an index's stored past setups were worked whole since the tests were corrected, the first of them first.
public sealed record PastSetupsBuilt(string Index, IReadOnlyList<DateTimeOffset> Since2019, IReadOnlyList<DateTimeOffset> To2018);

// The monthly run the next new results come after, the one before it where that one was skipped, and whether one has brought any
// since the tests were corrected.
public sealed record ComingResults(DateOnly Run, DateOnly? Skipped, bool Came = false);

// What a request holds of past results: when each index's past setups were worked, and when new results come.
public sealed record PastResultsHeld(IReadOnlyList<PastSetupsBuilt> Built, ComingResults Coming);

// Which results of past years are old: one worked before the tests traded as the live orders do, one worked under settings its
// strategy no longer runs, and one counting past setups worked before either. None of them stands on a page or in a total, and
// every row of them stays stored. Held by nobody, nothing is left out: the worker reads every row.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public static partial class OldResults
{
    // The first day, New York's, whose tests over past years buy and sell as the live orders do.
    public static readonly DateOnly TestsCorrected = new(2026, 12, 27);

    // Why the older ones are gone, in the operator's words.
    public const string Why = "The older ones were tested in a way that didn't match your real orders.";

    // Why a strategy's older ones are gone where its settings have changed since a run that brought new ones.
    public const string OtherSettings = "The older ones were worked under settings it no longer runs.";

    // Of the results no job on the schedule works again.
    public const string ByHandAlone = "New results come only from a run by hand. " + Why;

    // Of the results each Sunday's run works.
    public const string OnSunday = "New results come after the next Sunday run. " + Why;

    // Of the results a run by hand alone works, over a list whose cards draw no past case.
    public const string ByHandOfPastCases = "How past cases like these ended: new results come only from a run by hand. " + Why;

    // The same on one card of a list, which says it once over all of them where several do.
    public const string ByHandOnACard = "No new results yet: new ones come only from a run by hand. " + Why;

    // The same in a table's cell or beside a label, on a page that says the whole of it once.
    public const string NoneYet = "no new results yet";

    public const string NoneYetSentence = "No new results yet.";

    static readonly AsyncLocal<PastResultsHeld?> Held = new();

    // Held until it is let go, and only in the work that holds it.
    public static IDisposable Use(PastResultsHeld? held)
    {
        var before = Held.Value;

        Held.Value = held;

        return new Scope(() => Held.Value = before);
    }

    public static PastResultsHeld? Now => Held.Value;

    // What is held, as the one text a kept answer and a pooled connection are told apart by.
    public static string Key => Now is not { } held
        ? string.Empty
        : string.Join(',', held.Built.Select(one => one.Index + " " + Stamp(one.Since2019) + " " + Stamp(one.To2018)))
            + " " + Dated(held.Coming.Run) + " " + (held.Coming.Skipped is { } skipped ? Dated(skipped) : "-") + (held.Coming.Came ? " came" : string.Empty);

    static string Stamp(IReadOnlyList<DateTimeOffset> worked) => string.Join('/', worked.Select(at => at.UtcDateTime.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)).DefaultIfEmpty("-"));

    static string Dated(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // What a page or a card the old results leave empty says, in the operator's words, and its own words where they are not what
    // left it empty: nothing is left out, or a monthly run has brought new ones since. A result that counts an index's past setups
    // waits for those to be worked again as well, so it names the index.
    public static string Or(string otherwise, string? index = null) => Waits(index) ? Coming(Now!.Coming) : otherwise;

    // The same of a result a run by hand alone works.
    public static string ByHandOr(string otherwise, string? index = null) => WaitsByHand(index) ? ByHandAlone : otherwise;

    public static string CardOr(string otherwise, string? index = null) => WaitsByHand(index) ? ByHandOnACard : otherwise;

    public static string OnSundayOr(string otherwise) => Now is null ? otherwise : OnSunday;

    public static string NoneYetOr(string otherwise, string? index = null) => Waits(index) ? NoneYet : otherwise;

    public static string NoneByHandOr(string otherwise, string? index = null) => WaitsByHand(index) ? NoneYet : otherwise;

    // The same as a sentence of its own, under a heading whose card says the whole of it once.
    public static string NoneYetSaid(string otherwise, string? index = null) => Waits(index) ? NoneYetSentence : otherwise;

    public static string NoneByHandSaid(string otherwise, string? index = null) => WaitsByHand(index) ? NoneYetSentence : otherwise;

    public static bool Waits(string? index = null) => Now is { } held && (!held.Coming.Came || index is not null && From(index, string.Empty, PastSetupsRead.Since2019) is null);

    public static bool WaitsByHand(string? index = null) => Now is not null && (index is null || From(index, string.Empty, PastSetupsRead.Both) is null);

    // Whether a sentence is one of those an emptied card says, each card whole.
    public static bool SaysWhenNewCome(string sentence) => sentence is Why or OtherSettings || sentence.Contains("ew results come ", StringComparison.Ordinal);

    // What the page of a strategy says where the newest run was worked under settings it no longer runs.
    public static string OfNewSettings => When(Now!.Coming) + " " + OtherSettings;

    static string Coming(ComingResults coming) => When(coming) + " " + Why;

    static string When(ComingResults coming) => coming.Skipped is { } skipped
        ? $"The monthly run of {Said(skipped)} was skipped, so new results come after the one of {Said(coming.Run)}."
        : $"New results come after the monthly run of {Said(coming.Run)}.";

    static string Said(DateOnly day) => day.ToString("d MMMM", CultureInfo.InvariantCulture);

    // The monthly run new results come after: the first from the day the tests were corrected whose own results are still to come.
    // One whose day has gone by with no run of its month was skipped, and so was one that never ended by the next one's day.
    public static ComingResults ComingOf(DateOnly today, Func<DateOnly, DateTimeOffset?> started, Func<DateTimeOffset, bool> summed)
    {
        DateOnly? skipped = null;
        var came = false;

        for (var run = PickerVersions.NextMonthlyRun(TestsCorrected.AddDays(-1)); ; run = PickerVersions.NextMonthlyRun(run))
        {
            var at = started(run);

            if (at is { } began && summed(began))
            {
                (skipped, came) = (null, true);
            }
            else if (today <= run || at is not null && today < PickerVersions.NextMonthlyRun(run))
            {
                return new ComingResults(run, skipped, came);
            }
            else
            {
                skipped = run;
            }
        }
    }

    // The instant from which what was worked for a strategy counts, by the settings it runs now and the past setups it was worked
    // over; none where those setups are older, since nothing worked over them counts. The first time they were worked whole decides:
    // each month's run works them again, and takes off nothing an earlier month found.
    public static DateTimeOffset? From(string index, string strategy, PastSetupsRead over = PastSetupsRead.None)
    {
        var corrected = RunningSetting.StartOf(TestsCorrected);
        var began = RunningSettings.Now.FirstOrDefault(one => one.Index == index && one.Strategy == strategy) is { } running && running.Began > corrected
            ? running.Began
            : corrected;

        var built = Now?.Built.FirstOrDefault(one => one.Index == index);
        var from = began;

        foreach (var (rows, worked) in new[] { (PastSetupsRead.Since2019, built?.Since2019), (PastSetupsRead.To2018, built?.To2018) })
        {
            if (over.HasFlag(rows))
            {
                if (worked?.Where(at => at >= began).Select(at => (DateTimeOffset?)at).FirstOrDefault() is not { } first)
                {
                    return null;
                }

                from = first > from ? first : from;
            }
        }

        return from;
    }

    // Whether what a run found of a strategy counts, by the past setups it read: a run no name dates counts for nothing, since nothing
    // says it was worked by the test as it stands.
    public static bool Counts(string? ran, string index, string strategy, PastSetupsRead over = PastSetupsRead.None) =>
        Now is null || ran is not null && RanAt(ran) is { } at && at >= From(index, strategy, over);

    // The kinds of idea tested over every stock of every past day, which count no stored past setup.
    public static IReadOnlyList<string> OverEveryStock { get; } = [PickerRules.Family, IdeaGrammar.Premium, BookGrammar.Family];

    public static PastSetupsRead ReadByAnIdea(string family) => OverEveryStock.Contains(family) ? PastSetupsRead.None : PastSetupsRead.Both;

    // The run that worked a row of the notebook: its own, or the one its key names where the row was filled in later from what that run
    // stored. The day the row was tested on is the last day of prices the test read, and says nothing of when it ran.
    public static string RunOf(string run, string? key) => key?.Split('|') is [_, var worked, _, ..] ? worked : run;

    // When the run a result names started, or the day the result itself states, midnight there; none where it says neither.
    public static DateTimeOffset? RanAt(string ran) =>
        Started().Matches(ran) is { Count: > 0 } stamps
            ? DateTimeOffset.ParseExact(stamps[^1].Value, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)
        : DateOnly.TryParseExact(ran, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? RunningSetting.StartOf(day)
        : null;

    // Whether a strategy's result is old where the old ones are left out.
    public static bool Old(string ran, string index, string strategy) => !Counts(ran, index, strategy);

    [GeneratedRegex(@"\d{8}T\d{6}", RegexOptions.CultureInvariant)]
    private static partial Regex Started();

    sealed class Scope(Action ended) : IDisposable
    {
        public void Dispose() => ended();
    }
}
