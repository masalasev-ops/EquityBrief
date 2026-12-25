using System.Net;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface: a change the tester put is drawn with how many trades its test left out of each side because the paper
// accounts would refuse them; one whose test holds neither count says it counts such trades, offers no approval and no
// promotion, refuses either press with nothing written, and still takes a decline; read off the rendered pages over a
// constructed store and, for a case, over constructed records.
// see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
public partial class ReadSurface
{
    // Section 15.20's row of what a change's test left out, and section 18's of a change whose test did not.
    internal static string[] LeftOutRows =>
    [
        CheckReach.Key(Scope.LoopPage, "What a test left out"),
        CheckReach.Key(Scope.FailureTable, "A change whose test counts trades the paper accounts would refuse"),
    ];

    const string CountsSuch = "This test counts trades your paper accounts would refuse; the next monthly run tests it without them";

    [Fact]
    public async Task AChangeDrawsWhatItsTestLeftOutAndOneWhoseTestCountsRefusedTradesOffersNoApprovalAndTakesADecline()
    {
        Assert.Equal(CountsSuch, LeftOutCounts.CountsThem);

        using var store = new TemporaryStore().Migrated();

        Run(store, SmallOctober, "SML", "2026-10");
        Proposed(store, SmallOctober, "SML", "breakout", "the autopsy's exit, ranked 1", true, Exit(7), leftOut: new LeftOutCounts(31, 6));
        Proposed(store, SmallOctober, "SML", "pullback", "winners against losers, ranked 1", true, Condition("rsi", 60), counted: true);

        long Decisions()
        {
            using var connection = store.Open();
            using var command = connection.CreateCommand();

            command.CommandText = "SELECT COUNT(*) FROM loop_decision;";

            return (long)command.ExecuteScalar()!;
        }

        using var host = new Host(store.Root, BeforeTheFreeze);
        using var client = host.CreateClient();

        var page = await LoopWhole(client, "universe=600");
        var counted = Assert.Single(Blocks(page, "<div class=\"loop-decision\" data-loop-key=\"pullback\\|winners against losers, ranked 1\">.*?</div>"));
        var gated = Assert.Single(Blocks(page, "<div class=\"loop-decision\" data-loop-key=\"breakout\\|the autopsy's exit, ranked 1\">.*?</div>"));

        Assert.Contains("data-left-out=\"31 6\">Left out, as your paper accounts would refuse them: 31 of the rule's trades and 6 of the change's.</p>", page, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"loop-left-out degraded\" data-left-out=\"counted\">{CountsSuch}.</p>", page, StringComparison.Ordinal);

        // The change whose test left them out is put with its approval; the other says why none is offered, its decline beside.
        Assert.Contains("value=\"approve\"", gated, StringComparison.Ordinal);
        Assert.DoesNotContain("counts-refused", gated, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"degraded\" data-decision=\"counts-refused\">Approve is not offered. {CountsSuch}. Decline to record why not; it changes nothing.</p>", counted, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"approve\"", counted, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Decline</button>", counted, StringComparison.Ordinal);

        // An approval pressed all the same is refused with why and writes nothing; a decline of it and an approval of the other
        // are written.
        var refused = await CardPress(client, Decide("SML", SmallOctober, "pullback"), [("proposal", "winners against losers, ranked 1"), ("decision", "approve")]);

        Assert.Contains($"Nothing was approved. {CountsSuch}. Decline still records your reason.", refused.Said, StringComparison.Ordinal);
        Assert.Equal(0L, Decisions());
        Assert.Equal(HttpStatusCode.OK, (await CardPress(client, Decide("SML", SmallOctober, "pullback"), [("proposal", "winners against losers, ranked 1"), ("decision", "decline"), ("reason", "it counts trades I could not make")])).Status);
        Assert.Equal(HttpStatusCode.OK, (await CardPress(client, Decide("SML", SmallOctober, "breakout"), [("proposal", "the autopsy's exit, ranked 1"), ("decision", "approve")])).Status);
        Assert.Equal(2L, Decisions());
    }

    [Fact]
    public void ACaseDrawsWhatItsLongTestLeftOutAndOneWhoseTestCountsRefusedTradesOffersNoPromotion()
    {
        static string Drawn(PromotionCaseView one) =>
            new SinglePageApp().CaseRegion(new PromotionPageView(new DateOnly(2027, 2, 6), false, [new("SML", "S&P 600", "pullback", false, 7, new DateOnly(2026, 11, 16), one.RunningSame, [one])], 1214, 3));

        var held = ConstructedCase();
        var gated = Drawn(held);
        var counted = Drawn(held with { LeftOut = null });

        Assert.Contains("data-left-out=\"14 9\">Left out, as your paper accounts would refuse them: 14 of the rule's trades and 9 of the change's.</p>", gated, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Promote</button>", gated, StringComparison.Ordinal);
        Assert.DoesNotContain("counts-refused", gated, StringComparison.Ordinal);

        Assert.Contains("data-left-out=\"counted\"", counted, StringComparison.Ordinal);
        Assert.Contains($"data-decision=\"counts-refused\">Promote is not offered. {CountsSuch}.</p>", counted, StringComparison.Ordinal);
        Assert.DoesNotContain(">Promote</button>", counted, StringComparison.Ordinal);
        Assert.Contains(">Keep revision 7</button>", counted, StringComparison.Ordinal);

        // The stored figures of a case carry the counts, and a case stored before the tester left such trades out reads none.
        Assert.Equal(new LeftOutCounts(14, 9), PromotionCases.FromFigures(PromotionCases.Figures(held))!.LeftOut);
        Assert.Null(PromotionCases.FromFigures(PromotionCases.Figures(held with { LeftOut = null }))!.LeftOut);
    }

    [Fact]
    public async Task APromotionOfACaseWhoseTestCountsRefusedTradesIsRefusedAndWritesNothing()
    {
        using var store = await PaperVariantsStore();
        var standing = await StandingCaseAsync(store);
        var figures = PromotionCases.Figures(standing with { LeftOut = null });

        store.Execute($"UPDATE promotion_case SET figures = '{Literal(figures)}', figures_key = '{PromotionCases.FiguresKey(figures)}' WHERE variant = '{standing.Variant}';");

        using (var host = new Host(store.Root, FixedClock.At(new DateTimeOffset(2026, 11, 7, 14, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)))
        using (var client = host.CreateClient())
        {
            Assert.Contains($"Nothing was promoted. {CountsSuch}.", (await CardPress(client, SinglePageApp.CasePostRoute + "GSPC/breakout", [("variant", standing.Variant), ("press", "promote")])).Said, StringComparison.Ordinal);
            Assert.Equal(0L, SwapCount(store, "SELECT COUNT(*) FROM promotion_press;"));
        }
    }
}
