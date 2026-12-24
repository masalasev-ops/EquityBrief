using System.Globalization;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// A month's work on the strategies, counted once for every sentence that states it: the changes it tested, the searches that
// found nothing better than today's rule and so tested none, and the strategies either was for.
// see: The month's changes stand grouped by strategy under its pills and a search that found nothing is a name in its strategy's one line
public sealed record LoopTries(int Tested, int Quiet, int Strategies)
{
    public static LoopTries Of(IReadOnlyCollection<LoopProposalRow> proposals)
    {
        var tested = proposals.Count(MarkRenderer.Changes);

        return new LoopTries(tested, proposals.Count - tested, proposals.Select(one => one.Family).Distinct(StringComparer.Ordinal).Count());
    }

    // Every search the month ran, whether it found a change to test or nothing.
    public int Searches => Tested + Quiet;

    // The searches that tested nothing, said after the changes tested and never counted among them; nothing where none did.
    public string QuietSaid => (Quiet, Tested) switch
    {
        (0, _) => string.Empty,
        (1, 0) => " Its one search found nothing better than today's rule, so it tested no change.",
        (1, _) => " Another search found nothing better than today's rule, so it tested no change.",
        (_, 0) => string.Create(CultureInfo.InvariantCulture, $" All {Quiet} searches found nothing better than today's rule, so they tested no change."),
        _ => string.Create(CultureInfo.InvariantCulture, $" Another {Quiet} searches found nothing better than today's rule, so they tested no change."),
    };
}
