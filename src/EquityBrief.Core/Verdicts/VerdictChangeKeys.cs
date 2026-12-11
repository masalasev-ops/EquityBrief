namespace EquityBrief.Core.Verdicts;

// The family a change the monthly run passed is stored under in the verdict sums, by its setup, its run and its proposal, and
// today's rule's beside it, so the sums and the Improvement loop name the one line alike.
// see: Each change the monthly run passed is walked as the per-rule test walks its variant, beside today's rule over the same test years
public static class VerdictChangeKeys
{
    public const string Prefix = "change ";

    public const string TodaySuffix = " today";

    public static string Of(string family, string run, string proposal) => Prefix + family + " " + run + " " + proposal;

    public static string TodayOf(string family, string run, string proposal) => Of(family, run, proposal) + TodaySuffix;
}
