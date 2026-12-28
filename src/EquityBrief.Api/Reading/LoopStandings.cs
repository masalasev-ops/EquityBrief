using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A strategy's revision trading now on an index beside the one that stood registered when a monthly run started, read off the
// register, and whether the run's stored words of the rule it measured leave out the plan the trading revision states. A
// strategy with no registration on the index has none of the three.
// see: A monthly test measures the rule trading at its start and the page names the revision it measured
public static class LoopStandings
{
    public static LoopStanding Of(
        string family,
        bool large,
        string indexName,
        IReadOnlyList<CandidateRow> register,
        DateOnly? night,
        IndexRuleSettings? provisional,
        DateTimeOffset? asOf,
        LoopRunRow? run,
        IReadOnlyList<LoopProposalRow> proposals) =>
        Of(family, large, indexName, register, night, provisional, asOf, run is null ? null : DateTimeOffset.Parse(run.StartedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), proposals.FirstOrDefault(proposal => proposal.Family == family)?.Current);

    // The same for a search of the long history, read off the instant it started and the words it stored of the rule it measured.
    public static LoopStanding Of(
        string family,
        bool large,
        string indexName,
        IReadOnlyList<CandidateRow> register,
        DateOnly? night,
        IndexRuleSettings? provisional,
        DateTimeOffset? asOf,
        DateTimeOffset? startedAt,
        string? current)
    {
        if (RuleRegister.Accounts(family, large, indexName, register, night ?? DateOnly.MinValue, provisional, asOf).Live is not { } live)
        {
            return new LoopStanding(null, null);
        }

        CandidateRow[] lineage = [.. RuleRegister.Registrations(family, large, indexName, register).Where(row => FamilyRecords.IsLive(row.Candidate) && row.RegisteredAt <= live.RegisteredAt)];
        var revisions = PaperBooks.RevisionViews(lineage);
        var trading = revisions.LastOrDefault();

        if (startedAt is not { } instant || trading is null)
        {
            return new LoopStanding(trading, null);
        }

        var started = DateOnly.FromDateTime(instant.UtcDateTime);
        var measured = revisions.LastOrDefault(one => one.From <= started) ?? revisions[0];

        return new LoopStanding(trading, measured, current is not null && !current.Contains("plan: ", StringComparison.Ordinal) && StatesPlan(live));
    }

    // The decisions by which the operator changed a rule on a word of its own, which no monthly run put to them.
    static readonly string[] OnAWordOfItsOwn =
        [RevisionReasons.Decision("Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use")];

    // Each change the operator made that way on an index and each time they took one back: the revision it started, read off the whole
    // register, so that one made this evening stands before its first night.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public static IReadOnlyList<LoopOwnWord> OnTheirWord(bool large, string indexName, IReadOnlyList<CandidateRow> register) =>
    [
        .. LoopDecisions.LoopFamilies.SelectMany(family => PaperBooks
            .RevisionViews([.. RuleRegister.Registrations(family, large, indexName, register).Where(row => FamilyRecords.IsLive(row.Candidate))])
            .Where(revision => revision.Reason is { } reason && OnAWordOfItsOwn.Contains(reason.Source, StringComparer.Ordinal))
            .Select(revision => new LoopOwnWord(family, revision))),
    ];

    static bool StatesPlan(CandidateRow live)
    {
        try
        {
            return PlanHook.Of(CandidateEvaluator.Read(live.Parameters)) is not null;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
