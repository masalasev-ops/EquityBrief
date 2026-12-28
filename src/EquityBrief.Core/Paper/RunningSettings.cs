using System.Globalization;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Paper;

// The settings a strategy runs on an index now, by the first session they ran, and when they were registered where a
// registration began them; a change in the strategy's code began the others.
public sealed record RunningSetting(string Index, string Strategy, DateOnly From, DateTimeOffset? Registered = null)
{
    // The version these settings replaced on the operator's yes, which runs on beside them on paper; none where none does.
    public ReplacedRule? Beside { get; init; }

    // The instant these settings began, from which what is worked is worked under them.
    public DateTimeOffset Began => Registered ?? StartOf(From);

    // A New York day's first instant.
    public static DateTimeOffset StartOf(DateOnly day) =>
        day.ToDateTime(TimeOnly.MinValue) is var midnight
            ? new DateTimeOffset(midnight, SessionZones.ResolveSessionZone(SessionZones.UnitedStates).GetUtcOffset(midnight))
            : default;
}

// The settings each strategy runs now, read off the register and nowhere else: its live rule standing on an index, from the
// first session of the revision that rule stands in. What an earlier setting picked, ordered, bought or sold stays stored whole;
// no page names it, no count or total holds it and no message tells it.
//
// They are read once by whatever draws, a request to the read surface, and held for the whole of it, as the strategies stopped
// are. Held by nobody, nothing is left out: the worker's steps, the accounts it audits and the states it stores read every row.
// Held as none, a read inside it sees every row too, which is how a comparison of a replaced setting with the running one reads.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public static class RunningSettings
{
    static readonly string[] Indexes = [QualityRule.LargeIndex, FundHoldings.MidCapIndex, FundHoldings.SmallCapIndex];

    // Every strategy the pages draw, in their order.
    static IEnumerable<string> Strategies =>
        StoppedStrategies.Running([.. SetupFamilies.PageOrder.Where(strategy => strategy != FundamentalsRule.Name), QualityRule.Name, ImprovingRule.Name]);

    // The settings running as of an instant, none for a strategy no live rule of which stands on an index then.
    public static IReadOnlyList<RunningSetting> Of(IReadOnlyList<CandidateRow> register, DateTimeOffset at)
    {
        var running = new List<RunningSetting>();

        foreach (var index in Indexes)
        {
            foreach (var strategy in Strategies)
            {
                if (OfOne(register, index, strategy, at) is { } one)
                {
                    running.Add(one);
                }
            }
        }

        return running;
    }

    static RunningSetting? OfOne(IReadOnlyList<CandidateRow> register, string index, string strategy, DateTimeOffset at)
    {
        var (large, name) = (index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(index));

        var (standing, variants) = RuleRegister.LiveAndVariants(RuleRegister.Standing(strategy, large, name, register, DateOnly.FromDateTime(at.UtcDateTime), at));

        if (standing is not { } live)
        {
            return null;
        }

        CandidateRow[] lineage = [.. RuleRegister.Registrations(strategy, large, name, register).Where(row => FamilyRecords.IsLive(row.Candidate))];
        var revisions = PaperBooks.RevisionsOf([.. lineage.Where(row => row.RegisteredAt <= live.RegisteredAt)]);

        // A change in the strategy's code dated past the session the next night works has run on none, so the settings before it run.
        var revision = RuleRevisions.At(revisions, NextWorked(at));
        var from = revision?.From ?? PaperBooks.StartOf(live);
        var began = lineage.FirstOrDefault(row => row.Id == revision?.FirstId) ?? live;

        return new RunningSetting(index, strategy, from, PaperBooks.StartOf(began) == from ? began.RegisteredAt : null)
        {
            Beside = variants.Select(row => ReplacedRules.Of(row.Candidate, revisions)).OfType<ReplacedRule>().LastOrDefault(),
        };
    }

    // The session the next night works. Outside the days the table of closures holds it is the day itself, since a page opened on such a
    // day is drawn all the same.
    public static DateOnly NextWorked(DateTimeOffset at) =>
        DateOnly.FromDateTime(at.UtcDateTime) is var day && (day < ExchangeClosures.CoveredFrom || day >= ExchangeClosures.CoveredThrough)
            ? day
            : FamilyRecords.FirstSession(at);

    static readonly AsyncLocal<IReadOnlyList<RunningSetting>?> Held = new();

    // Held until it is let go, and only in the work that holds it.
    public static IDisposable Use(IReadOnlyList<RunningSetting> running)
    {
        var before = Held.Value;

        Held.Value = running;

        return new Scope(() => Held.Value = before);
    }

    public static IReadOnlyList<RunningSetting> Now => Held.Value ?? [];

    // The families whose stored rows are of a strategy's settings: its own, and for Bounce in an uptrend the one that was a family of its
    // own until it became a setting of it.
    // see: The sector leaders are a variant of the pullback's starting point and not a family of their own
    public static IReadOnlyList<string> FamiliesOf(string strategy) =>
        strategy == SetupFamilies.Pullback ? [strategy, .. SetupFamilies.Former.Select(former => former.Name)] : [strategy];

    // The first session of the settings a family's strategy runs on an index, none where nothing is held or no rule of it stands.
    public static DateOnly? From(string index, string family) =>
        Now.FirstOrDefault(one => string.Equals(one.Index, index, StringComparison.Ordinal) && FamiliesOf(one.Strategy).Contains(family, StringComparer.Ordinal))?.From;

    // The version a strategy's running settings replaced on an index, which runs on beside them and which the strategy's own page alone
    // draws, to compare the two; none where none does.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public static ReplacedRule? BesideOf(string index, string family) =>
        Now.FirstOrDefault(one => string.Equals(one.Index, index, StringComparison.Ordinal) && string.Equals(one.Strategy, family, StringComparison.Ordinal))?.Beside;

    // Whether a rule is such a version, which no list of a strategy's rules or variants names.
    public static bool IsBeside(string candidate) =>
        Now.Any(one => string.Equals(one.Beside?.Candidate, candidate, StringComparison.Ordinal));

    // Such a version by the name its live rule went under before it was replaced, none while that rule runs still.
    public static ReplacedRule? RunsOnFor(string live) =>
        Now.Select(one => one.Beside).FirstOrDefault(beside => beside is not null && string.Equals(beside.Candidate, PromotionSwaps.ReplacedName(live, beside.Number), StringComparison.Ordinal));

    // The settings an index's strategies run that began after a night, in the pages' order. What those strategies listed on the
    // night is of older settings, which a page of it draws nothing of, so the page says that once and never that nothing was picked.
    // A page is of such a night too between the hour a strategy's settings change and the first night they run.
    public static IReadOnlyList<RunningSetting> NewSince(string index, DateOnly night) =>
        [.. Now.Where(one => one.From > night && string.Equals(one.Index, index, StringComparison.Ordinal))];

    // The first session of the settings a strategy runs, where that is after a night.
    public static DateOnly? NewSince(string index, string strategy, DateOnly night) =>
        From(index, strategy) is { } from && from > night ? from : null;

    // Whether the pick of an earlier night that held a stock back was made under settings its strategy has replaced since, whose
    // trade or order no page draws.
    public static bool Older(string index, string family, DateOnly? listed) => listed is { } night && NewSince(index, family, night) is not null;

    // What stands in a strategy's own row where it would count what it picked, bought or holds.
    public static string NewWords(DateOnly from) => "New settings from " + from.ToString("d MMM", CultureInfo.InvariantCulture);

    // "New settings run from 16 Nov for Breakout and Strong earnings, and from 1 Dec for Fundamentals. What their older settings picked
    // and bought is not shown.", none where every strategy ran on the night what it runs now.
    public static string? NotShown(string index, DateOnly night)
    {
        var since = NewSince(index, night);
        string[] days =
        [
            .. since.GroupBy(one => one.From).OrderBy(group => group.Key).Select(group =>
                "from " + group.Key.ToString("d MMM", CultureInfo.InvariantCulture) + " for " + Joined([.. group.Select(one => StrategyNames.Of(one.Strategy))])),
        ];

        return days.Length == 0
            ? null
            : "New settings run " + string.Join(", and ", days) + ". What " + (since.Count == 1 ? "its" : "their") + " older settings picked and bought is not shown.";
    }

    static string Joined(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

    // Whether what an account listed on a night is of a setting its strategy has replaced since, who placed it named as the order
    // changes name it.
    public static bool Replaced(IReadOnlyList<RunningSetting> running, string index, string who, DateOnly listed) =>
        running.Any(one => listed < one.From && string.Equals(one.Index, index, StringComparison.Ordinal)
            && string.Equals(SetupNames.WhoOf(one.Strategy, OwnStepCandidate.NameOf(index)), who, StringComparison.Ordinal));

    // What is held, as the one text a kept answer and a pooled connection are told apart by.
    public static string Key =>
        string.Join(',', Now.Select(one => one.Index + " " + one.Strategy + " " + one.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            + (one.Registered is { } at ? " " + at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : string.Empty)
            + (one.Beside is { } beside ? " beside " + beside.Candidate + " since " + beside.Since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty)));

    sealed class Scope(Action ended) : IDisposable
    {
        public void Dispose() => ended();
    }
}
