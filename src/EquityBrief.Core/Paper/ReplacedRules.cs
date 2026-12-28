using System.Globalization;
using EquityBrief.Core.Candidates;

namespace EquityBrief.Core.Paper;

// A version of a live rule that a change replaced and that runs on beside the new one on paper: the name it runs on under, the
// number and first session of the revision it was, and the first session of the one that took its place.
public sealed record ReplacedRule(string Candidate, int Number, DateOnly Since, DateOnly Replaced)
{
    // "Revision 4, replaced on 28 Dec 2026".
    public string Name => RevisionView.Named(Number) + ", replaced on " + RevisionView.Day(Replaced);
}

// How a change the operator approves names the two versions it leaves running. The new one takes the live rule's words with the first
// session it runs from, so nothing the old one holds or waits on, kept under its own name, stands against it. The old one takes the
// words of a revision that ran, with a copy of its own trades and orders, and is a variant to whatever reads the register.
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

    // The replaced version a name is, read off the revisions of its live rule: one of an earlier revision's words, as that revision ran,
    // where the running one goes by other words. None for a variant, for a rule never replaced, and for one a swap replaced under the
    // live rule's own words, whose record is carried by the swap.
    public static ReplacedRule? Of(string candidate, IReadOnlyList<RuleRevision> revisions)
    {
        for (var at = 0; at < revisions.Count - 1; at++)
        {
            var one = revisions[at];

            if (one.Candidate != revisions[^1].Candidate && candidate == PromotionSwaps.ReplacedName(one.Candidate, one.Number))
            {
                return new ReplacedRule(candidate, one.Number, one.From, revisions[at + 1].From);
            }
        }

        return null;
    }
}
