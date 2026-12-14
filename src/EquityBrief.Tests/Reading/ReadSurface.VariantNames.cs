using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;

namespace EquityBrief.Tests.Reading;

// read-surface: no two variants of a strategy are drawn under one name, over a register written here. A variant named by a
// setting another is named by too says what else it states otherwise, one differing in a setting no chip draws names that
// setting, and two that state the same are told apart by the day each was registered.
// see: No two variants of a strategy are drawn under one name
public partial class ReadSurface
{
    static readonly DateTimeOffset VariantsFrom = new(2026, 10, 2, 11, 0, 0, TimeSpan.Zero);

    static CandidateRow VariantRow(long id, string candidate, string evaluator, IReadOnlyDictionary<string, double> parameters, int days = 0) =>
        new(id, candidate, evaluator, CandidateFamily.Registered, null, VariantsFrom.AddDays(days), CandidateEvaluator.Write(parameters), null);

    static IReadOnlyDictionary<string, double> And(IReadOnlyDictionary<string, double> parameters, params (string Name, double Value)[] more)
    {
        var read = new Dictionary<string, double>(parameters, StringComparer.Ordinal);

        foreach (var (name, value) in more)
        {
            read[name] = value;
        }

        return read;
    }

    static string[] NamesOf(string family, params CandidateRow[] register) =>
        [.. PaperBooks.Accounts(true, "S&P 500", new DateOnly(2026, 12, 11), register, null, [], [], [])
            .Where(account => account.Family == family && account.Standing == PaperAccountView.Variant)
            .Select(account => PaperNames.VariantName(NamedView(account)))];

    static PaperAccountView NamedView(PaperAccountSource account) =>
        PaperBooks.Views([account], [], [], null, [], new DateOnly(2026, 12, 11), (_, _) => null, _ => null).Single();

    [Fact]
    public void NoTwoVariantsOfAStrategyAreDrawnUnderOneName()
    {
        var breakout = BreakoutCandidate.ParametersOf(BreakoutRule.Live);
        var longer = BreakoutCandidate.ParametersOf(BreakoutRule.Live with { HighSessions = 251 });
        var louder = BreakoutCandidate.ParametersOf(BreakoutRule.Live with { HighSessions = 251, VolumeMultiple = 2 });

        // Two breakouts at a 251-day high, one of them asking more volume too: each name says so.
        var breakouts = NamesOf(
            BreakoutRule.Name,
            VariantRow(1, "the live breakout rule", BreakoutCandidate.EvaluatorName, breakout),
            VariantRow(2, "the breakout rule at a 251-session high", BreakoutCandidate.EvaluatorName, longer, 1),
            VariantRow(3, "the breakout rule at a 251-session high and twice the volume", BreakoutCandidate.EvaluatorName, louder, 2));

        Assert.Equal(2, breakouts.Length);
        Assert.Equal(2, breakouts.Distinct(StringComparer.Ordinal).Count());
        Assert.All(breakouts, name => Assert.StartsWith("Needs a close at a 251-day high", name, StringComparison.Ordinal));
        Assert.Contains("volume", breakouts[1], StringComparison.Ordinal);

        // Three dips: one waiting three days longer to sell, which no chip draws, and two stating the running revision's own
        // settings, registered on two days.
        var dip = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [DipCandidate.DropParameter] = 3, [DipCandidate.TrendParameter] = 1, [DipCandidate.SellParameter] = 0,
            [DipCandidate.LimitParameter] = 10, [DipCandidate.StopParameter] = 2, [DipCandidate.MarketParameter] = 0,
        };
        var dips = NamesOf(
            DipRule.Name,
            VariantRow(1, "the live S&P 500 dip rule", "dip-500", dip),
            VariantRow(2, "the S&P 500 dip rule selling after 13 sessions", "dip-500", And(dip, (RuleHooks.PerNightParameter, 3)), 1),
            VariantRow(3, "the S&P 500 dip rule, a copy", "dip-500", dip, 2),
            VariantRow(4, "the S&P 500 dip rule, a second copy", "dip-500", dip, 5));

        Assert.Equal(3, dips.Length);
        Assert.Equal(3, dips.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain("The same settings", dips);
        Assert.Contains("per night", dips[0], StringComparison.Ordinal);
        Assert.Contains("4 Oct 2026", dips[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("7 Oct 2026", dips[2], StringComparison.OrdinalIgnoreCase);
    }
}
