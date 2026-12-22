using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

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

    // A setup's panel on Plans over a register, or the sector heavyweights' menu, which its book's card draws alone.
    static string PanelOver(string family, DateOnly night, CandidateRow[] register) =>
        family == HeavyweightRule.Name
            ? MarkRenderer.ShowingOf(family, RuleScreen.Heavyweights("S&P 500", true, night, register, null, "r").Rule)
            : new MarkRenderer().SetupPanel(
                RuleScreen.WithRules([new FamilyCardView(family, "Setup", "h", "e", "r", 1, 1, new DateOnly(2026, 10, 2), 0, [], [], null)], "S&P 500", true, night, register, _ => null, [], [], [], false).Single(),
                "500");

    static string[] VariantsOffered(string panel) =>
        [.. Regex.Matches(panel, "<option [^>]*data-variant=\"[0-9]+\"[^>]*>Variant: ([^<]*)</option>").Select(one => WebUtility.HtmlDecode(one.Groups[1].Value))];

    static string[] VariantsSideBySide(string panel) =>
        [.. Regex.Matches(panel, "<li data-variant=\"[0-9]+\"[^>]*>([^<]*)</li>").Select(one => WebUtility.HtmlDecode(one.Groups[1].Value))];

    [Fact]
    public void PlansNamesEachVariantAsPaperTradingDoesAndNoTwoAlike()
    {
        var night = new DateOnly(2026, 12, 11);
        var dip = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [DipCandidate.DropParameter] = 3, [DipCandidate.TrendParameter] = 1, [DipCandidate.SellParameter] = 0,
            [DipCandidate.LimitParameter] = 10, [DipCandidate.StopParameter] = 2, [DipCandidate.MarketParameter] = 0,
        };

        // Two breakouts at one new high, two books of one leader, and four dips no setting a page draws tells apart: one
        // reading another number a night, and three stating the running revision's own, two of them registered at one instant.
        CandidateRow[] breakouts =
        [
            VariantRow(1, "the live breakout rule", BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live)),
            VariantRow(2, "the breakout rule at a 251-session high", BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live with { HighSessions = 251 }), 1),
            VariantRow(3, "the breakout rule at a 251-session high and twice the volume", BreakoutCandidate.EvaluatorName, BreakoutCandidate.ParametersOf(BreakoutRule.Live with { HighSessions = 251, VolumeMultiple = 2 }), 2),
        ];
        CandidateRow[] books =
        [
            VariantRow(1, "the live sector heavyweights rule", SectorHeavyweightCandidate.EvaluatorName, SectorHeavyweightCandidate.ParametersOf(HeavyweightRule.Live)),
            VariantRow(2, "the sector heavyweights rule of 1 leader", SectorHeavyweightCandidate.EvaluatorName, SectorHeavyweightCandidate.ParametersOf(HeavyweightRule.Live with { Leaders = 1 }), 1),
            VariantRow(3, "the sector heavyweights rule of 1 leader, weekly", SectorHeavyweightCandidate.EvaluatorName, SectorHeavyweightCandidate.ParametersOf(HeavyweightRule.Live with { Leaders = 1, Weekly = true }), 2),
        ];
        CandidateRow[] dips =
        [
            VariantRow(1, "the live S&P 500 dip rule", "dip-500", dip),
            VariantRow(2, "the S&P 500 dip rule at 3 a night", "dip-500", And(dip, (RuleHooks.PerNightParameter, 3)), 1),
            VariantRow(3, "the S&P 500 dip rule, a copy", "dip-500", dip, 2),
            VariantRow(4, "the S&P 500 dip rule, a second copy", "dip-500", dip, 5),
            VariantRow(5, "the S&P 500 dip rule, a third copy", "dip-500", dip, 5),
        ];

        foreach (var (family, register, variants) in new[] { (BreakoutRule.Name, breakouts, 2), (HeavyweightRule.Name, books, 2), (DipRule.Name, dips, 4) })
        {
            var panel = PanelOver(family, night, register);
            var offered = VariantsOffered(panel);

            Assert.Equal(NamesOf(family, register).Select(ReaderWords.Plain), offered, StringComparer.OrdinalIgnoreCase);
            Assert.Equal(variants, offered.Distinct(StringComparer.OrdinalIgnoreCase).Count());

            if (family != HeavyweightRule.Name)
            {
                Assert.Equal(offered, VariantsSideBySide(panel));
            }
        }

        // By hand: what the second breakout asks more, and each copy's day, the two of one day by the register's number.
        Assert.Contains("volume 2 times", VariantsOffered(PanelOver(BreakoutRule.Name, night, breakouts))[1], StringComparison.Ordinal);
        Assert.EndsWith("registered on 4 Oct 2026", VariantsOffered(PanelOver(DipRule.Name, night, dips))[1], StringComparison.Ordinal);
        Assert.EndsWith("registered on 7 Oct 2026, registration 4", VariantsOffered(PanelOver(DipRule.Name, night, dips))[2], StringComparison.Ordinal);

        // On a night before the second breakout stood the first is named by its one change alone, and a copy registered again
        // since is named by the registration that stood that night.
        Assert.Equal(["needs a close at a 251-day high"], VariantsOffered(PanelOver(BreakoutRule.Name, new DateOnly(2026, 10, 3), breakouts)));
        Assert.EndsWith(
            "registration 4",
            VariantsOffered(PanelOver(DipRule.Name, new DateOnly(2026, 10, 8), [.. dips, VariantRow(9, "the S&P 500 dip rule, a second copy", "dip-500", dip, 20)]))[2],
            StringComparison.Ordinal);
    }
}
