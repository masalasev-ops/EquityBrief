namespace EquityBrief.Core.Loop;

// A near miss, one meaning on every page: exactly one of its test's checks missed. A monthly change is judged on four checks
// and an idea on three: it made money over the easy alternative on the years it was chosen on, it did from the years it is
// judged on, and its chance of luck is at or under the bar. The stored rows are read and none is changed.
// see: A near miss is exactly one check short, read off the stored checks and worded alike on every page
public static class OneCheckShort
{
    // The words every page names it by.
    public const string Words = "One check short";

    public static bool Idea(double? early, double? late, double? adjusted, double? bar) =>
        new[] { early > 0, late > 0, adjusted <= bar }.Count(met => met) == 2;

    public static bool Change(LoopProposalRow proposal) =>
        proposal.Words is not null && new[] { proposal.Gate, proposal.Stable, proposal.Trimmed > 0, proposal.Counts }.Count(met => met) == 3;

    // A notebook row's verdict as the pages read it, over the row as n, its monthly change as p and its search of the long
    // history as s where its source is one: passed and waiting as stored, and every other a near miss where one check alone
    // was missed. The long search is judged on three of the four, its few biggest results not among them.
    public const string Verdict = """
        CASE WHEN n.verdict IN ('passed', 'waiting') THEN n.verdict
             WHEN p.run_id IS NOT NULL THEN CASE WHEN p.words IS NOT NULL AND p.gate + p.stable + (COALESCE(p.trimmed, 0) > 0) + p.counts = 3 THEN 'near miss' ELSE 'failed' END
             WHEN s.run_id IS NOT NULL THEN CASE WHEN s.words IS NOT NULL AND s.gate + s.stable + s.counts = 2 THEN 'near miss' ELSE 'failed' END
             WHEN n.source = 'a plan test' THEN 'failed'
             WHEN (COALESCE(n.early_edge, 0) > 0) + (COALESCE(n.late_edge, 0) > 0) + (n.adjusted IS NOT NULL AND n.bar IS NOT NULL AND n.adjusted <= n.bar) = 2 THEN 'near miss'
             ELSE 'failed' END
        """;

    // The notebook beside the monthly change or the long search each of its rows was entered from.
    public const string Rows = """
        notebook n
        LEFT JOIN loop_proposal p ON n.source_key = 'loop_proposal|' || p.run_id || '|' || p.index_code || '|' || p.family || '|' || p.proposal
        LEFT JOIN long_search s ON n.source_key = 'long_search|' || s.run_id || '|' || s.index_code || '|' || s.family
        """;
}
