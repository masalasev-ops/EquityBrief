using System.Globalization;
using EquityBrief.Core.Candidates;

namespace EquityBrief.Core.Paper;

// A version of a live rule that a change replaced and that ran on beside the new one on paper until it was stopped: the name it ran on
// under, its live rule's name before the change and the first session of the revision it was, whose rows it was copied from, and the
// instant it was stopped, none while it stands. No change leaves one running any more.
// see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
public sealed record RanOnRule(string Candidate, string Live, DateOnly Since, DateTimeOffset? Stopped)
{
    // Whether it is the version that listed a row: under the name it ran on by, or under its live rule's since its first session.
    public bool Listed(string owner, DateOnly on) =>
        string.Equals(owner, Candidate, StringComparison.Ordinal) || (on >= Since && string.Equals(owner, Live, StringComparison.Ordinal));
}

// How a change the operator approves names the version it puts in a live rule's place: the live rule's words with the first session it
// runs from, so nothing the old one holds or waits on, kept under its own name, stands against it.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public static class ReplacedRules
{
    const string Dated = ", from ";

    const string Day = "yyyy-MM-dd";

    // A live rule's words with the first session it runs from, in the place of any an earlier change gave it.
    public static string NameFrom(string live, DateOnly first) =>
        Undated(live) + Dated + first.ToString(Day, CultureInfo.InvariantCulture);

    static string Undated(string live) =>
        live.Length > Dated.Length + Day.Length
        && live[^(Dated.Length + Day.Length)..^Day.Length] == Dated
        && DateOnly.TryParseExact(live[^Day.Length..], Day, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? live[..^(Dated.Length + Day.Length)]
            : live;

    // The revision the running one took the place of under other words, which going back goes back to; none for a rule never replaced
    // so, and for one a swap replaced under the live rule's own words, whose record is carried by the swap.
    public static RuleRevision? Before(IReadOnlyList<RuleRevision> revisions) =>
        revisions.LastOrDefault(one => one.Candidate != revisions[^1].Candidate);

    // The newest version of a live rule that ran on beside the one in its place, read off the register as it stood at an instant.
    public static RanOnRule? RanOn(IReadOnlyList<CandidateRow> register, IReadOnlyList<RuleRevision> revisions, DateTimeOffset at) =>
        revisions
            .Where(one => one.Candidate != revisions[^1].Candidate)
            .Select(one => (Revision: one, Name: PromotionSwaps.ReplacedName(one.Candidate, one.Number)))
            .Select(one => register.LastOrDefault(row => row.RegisteredAt <= at && row.Candidate == one.Name) is { } last
                ? new RanOnRule(one.Name, one.Revision.Candidate, one.Revision.From, last.Event == CandidateFamily.Retired ? last.RegisteredAt : null)
                : null)
            .OfType<RanOnRule>()
            .LastOrDefault();
}
