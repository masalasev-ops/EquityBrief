namespace EquityBrief.Core.Ledger;

// One setup type's row at the top of the Ledger page, read off its years as the summary stores them: its near-setups since
// the first year read and the share its live rule takes of them; its gain over buying the index's other stocks the same way
// over the years from the first to the one before this, each year's mean weighted by the setups that settled in it,
// and over this year alone; and one verdict read from the gain over the earlier years alone, this year's shown beside it.
// A heavyweights' gain is a share of the buy and every other type's a multiple of its risk, each per $1, so one pair of
// cut-offs reads both.
// see: The Ledger page opens on one row a setup type with a verdict read from its gain over buying the index's other stocks
public sealed record LedgerVerdict(
    string Family,
    int Setups,
    int LivePasses,
    int Settled,
    double? Gain,
    int ThisYear,
    int ThisYearSettled,
    double? ThisYearGain,
    string Verdict)
{
    // The first year the row counts; its verdict reads the years from it to the one before this.
    public const int FirstYear = 2019;

    // The gain per $1 from which a type beats buying any stock, above nothing and under it barely.
    public const double BeatsFrom = 0.05;

    public const string Loses = "Loses to it";

    public const string Barely = "Barely beats buying any stock";

    public const string Beats = "Beats it";

    // Where no setup of the earlier years has settled, so no gain is read.
    public const string NoneSettled = "Not judged: none settled";

    // The verdict a gain over the earlier years reads.
    public static string VerdictOf(double? gain) => gain switch
    {
        null => NoneSettled,
        <= 0 => Loses,
        < BeatsFrom => Barely,
        _ => Beats,
    };

    // The share of the near-setups the live rule takes, none where there is none.
    public double? Share => Setups > 0 ? (double)LivePasses / Setups : null;

    public static LedgerVerdict Of(string family, IReadOnlyList<LedgerYear> years, int thisYear)
    {
        var since = years.Where(year => year.Family == family && year.Year >= FirstYear).ToArray();
        var earlier = since.Where(year => year.Year < thisYear && year.EdgeMean is not null && year.Settled > 0).ToArray();
        var settled = earlier.Sum(year => year.Settled);
        double? gain = settled > 0 ? earlier.Sum(year => year.EdgeMean!.Value * year.Settled) / settled : null;
        var now = since.FirstOrDefault(year => year.Year == thisYear);

        return new LedgerVerdict(
            family,
            since.Sum(year => year.Setups),
            since.Sum(year => year.LivePasses),
            settled,
            gain,
            thisYear,
            now?.Settled ?? 0,
            now?.Settled > 0 ? now.EdgeMean : null,
            VerdictOf(gain));
    }
}
