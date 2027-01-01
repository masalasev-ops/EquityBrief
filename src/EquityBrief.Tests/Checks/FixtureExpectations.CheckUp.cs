using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, 22.61: the Monthly check-up's own words, worked by hand. The words a change is stored in read for a new
// reader with each figure restated, each kind of change under its own heading, and the sentence the page opens on in each of its
// states. A stored chance read as one in so many is FixtureExpectations.Chances.cs's.
// see: The Monthly check-up opens on what needs the reader and draws each setup's changes on a page of its own
public partial class FixtureExpectations
{
    static LoopProposalRow CheckUpRow(string proposal, string? words) =>
        new("drift", proposal, words, "today", "risks", 400, 19, 0.001, true, true, 4, 3, 1.5, true, 0.1, 3, true);

    [Fact]
    public void EachShapeOfStoredChangeReadsInPlainWordsWorkedByHand()
    {
        static string Tried(string proposal, string? words) => LoopPlain.Tried(CheckUpRow(proposal, words));

        // A return in per cent: at or above a negative is a limit on the fall, and at or above a positive a rise.
        Assert.Equal("Also needs the stock not to be down more than 18.1% over the last 126 trading days", Tried("the idea generator, ranked 1", "also requires return_half_year at or above -18.0965"));
        Assert.Equal("Also needs a rise of at least 41.7% over the last 63 trading days", Tried("the idea generator, ranked 1", "also requires return_quarter at or above 41.7061"));

        // The close against an average is a ratio, so 1.0508 is 5.1% above it.
        Assert.Equal("Also needs a close at least 5.1% above its 50-day average", Tried("the idea generator, ranked 1", "also requires close_over_fifty at or above 1.0508"));

        // A fraction of a day's move in per cent, 0.0207 being 2.07%.
        Assert.Equal("Also needs day-to-day swings, apart from the market's, of at least 2.07%", Tried("winners against losers, ranked 1", "also requires residual_volatility at or above 0.0207"));

        // The last report's surprise in per cent, and a logarithm the words leave as a size with no figure.
        Assert.Equal("Also needs its last earnings report to beat forecasts by at least 10.4%", Tried("the idea generator, ranked 1", "also requires surprise_percent at or above 10.4"));

        // -0.04 to a tenth is nought, written with no sign.
        Assert.Equal("Also needs its last earnings report to beat forecasts by at least 0%", Tried("the idea generator, ranked 1", "also requires surprise_percent at or above -0.04"));
        Assert.Equal("Also needs a larger company, and a 2-day strength gauge of at most 93.8 out of 100", Tried("winners against losers, ranked 1", "also requires company_value at or above 11.2247 and rsi_two at or under 93.7862"));
        Assert.Equal("Also needs a stock that moves at least 1.43 times as much as its index, and a stock with heavy daily dollar trading", Tried("winners against losers, ranked 1", "also requires beta at or above 1.425 and liquidity at or above 8.938"));

        // The selling rules.
        Assert.Equal("Sell at a fixed target, up $4 for every $1 risked", Tried("the autopsy's exit, ranked 1", "exit: a target at 4 risks"));
        Assert.Equal("No fixed target. Once up 2 times the risk, sell on a fall of 1.5 typical days' moves from the best close", Tried("the autopsy's exit, ranked 3", "exit: a trail 1.5 typical moves under the highest close once a close is 2 risks up, with no target"));
        Assert.Equal("Also sell a holding at a close under its 200-day average", Tried("the autopsy's exit, ranked 1", "exit: a holding also sold at a close under its 200-day average"));

        // The learned scores by what each does, a settings key put in words, and a ranking and the graded exposure by name.
        Assert.Equal("Let a score learned from past results set the buying order", Tried("the learned score, ordering the list", "orders tonight's picks by the score abc"));
        Assert.Equal("Let a score learned from past results set the buying order and skip the lowest-scoring fifth", Tried("the learned score, its lowest fifth left off", "orders tonight's picks by the score abc"));
        Assert.Equal("Let a score from many learned decision trees set the buying order and skip the lowest-scoring two fifths", Tried("the learned trees, its lowest two fifths left off", "orders tonight's picks by the trees abc"));
        Assert.Equal("Try a different combination of this strategy's settings", Tried("the grid with the market check and its second stage, at the next open", "drop=-3|trend=200|exit=65|limit=10|stop=3|market=6"));
        Assert.Equal("Loosen the strategy's other steps, then take the top stocks by the score fitted to past setups", ReaderText.Words(Tried("the ranking by the index's newest learned score", "ranked over the family's setups")));
        Assert.Equal("Take more or fewer picks depending on two market checks, in place of today's one", Tried("the graded exposure", "exposure: 5 picks"));
    }

    [Fact]
    public void EachKindOfChangeStandsUnderItsOwnHeadingAndTheChangePutReadsAsASentence()
    {
        Assert.Equal(LoopPlain.ScoreGroup, LoopPlain.GroupOf("the learned score, ordering the list"));
        Assert.Equal(LoopPlain.ScoreGroup, LoopPlain.GroupOf("the learned trees, its lowest fifth left off"));
        Assert.Equal(LoopPlain.ScoreGroup, LoopPlain.GroupOf("the ranking by the index's newest learned score"));
        Assert.Equal(LoopPlain.IdeaGroup, LoopPlain.GroupOf("the idea generator, ranked 2"));
        Assert.Equal(LoopPlain.WinnersGroup, LoopPlain.GroupOf("winners against losers, ranked 5"));
        Assert.Equal(LoopPlain.ExitGroup, LoopPlain.GroupOf("the autopsy's exit, ranked 3"));
        Assert.Equal(LoopPlain.SettingsGroup, LoopPlain.GroupOf("the grid"));
        Assert.Equal(LoopPlain.SettingsGroup, LoopPlain.GroupOf("the graded exposure"));

        // A change to the order says only the order moves, and the same words name what is left off.
        Assert.Equal(
            "The same stocks still qualify. The only difference is which ones get bought first: a score learned from past results now sets the order.",
            LoopPlain.Explained(CheckUpRow("the learned score, ordering the list", "orders tonight's picks")));
        Assert.Equal(
            "The same stocks still qualify. The only difference is which ones get bought first: a score from many learned decision trees now sets the order. The lowest-scoring fifth are skipped.",
            LoopPlain.Explained(CheckUpRow("the learned trees, its lowest fifth left off", "orders tonight's picks")));
    }

    [Fact]
    public void ThePageOpensOnItsOwnSentenceInEachStateWorkedByHand()
    {
        var next = new DateOnly(2026, 12, 5);
        var month = new LoopTries(56, 63, 7);

        static LoopDecisionRow Word(string decision, string? outcome) =>
            new("run", "quality", "the learned score, ordering the list", decision, null, "2026-11-09T15:00:00Z", outcome, null, null, null);

        Assert.Equal(("One change is waiting for you.", "waiting"), Opening(new CheckUpState(month, 1, 1, [], next)));
        Assert.Equal(("2 changes are waiting for you.", "waiting"), Opening(new CheckUpState(month, 2, 2, [], next)));
        Assert.Equal(("Nothing needs you this month.", "quiet"), Opening(new CheckUpState(month, 0, 0, [], next)));
        Assert.Equal(("Nothing needs you this month.", "decided"), Opening(new CheckUpState(month, 1, 0, [Word(LoopDecisions.Approved, null)], next)));

        // The changes tested are counted and never the searches that tested none.
        Assert.Equal("None of the 56 changes tested is put to you, so every strategy stays as it is.", Beneath(new CheckUpState(month, 0, 0, [], next)));
        Assert.Equal("The one change tested is not put to you, so every strategy stays as it is.", Beneath(new CheckUpState(new LoopTries(1, 63, 7), 0, 0, [], next)));
        Assert.Equal("No search found anything better than today's rules, so every strategy stays as it is.", Beneath(new CheckUpState(new LoopTries(0, 63, 7), 0, 0, [], next)));
        Assert.Equal("Nothing was tried this month.", Beneath(new CheckUpState(new LoopTries(0, 0, 0), 0, 0, [], next)));
        Assert.Equal("You approved one change on 9 Nov 2026. It runs from the next night.", Beneath(new CheckUpState(month, 1, 0, [Word(LoopDecisions.Approved, null)], next)));
        Assert.Equal("You declined one change on 9 Nov 2026, so every strategy stays as it is.", Beneath(new CheckUpState(month, 1, 0, [Word(LoopDecisions.Declined, null)], next)));
        Assert.Equal("You decided on one change, the last on 9 Nov 2026. Your decisions below say what was applied.", Beneath(new CheckUpState(month, 1, 0, [Word(LoopDecisions.Approved, LoopDecisions.Applied)], next)));

        static (string, string) Opening(CheckUpState state)
        {
            var (headline, _, kind) = MarkRenderer.CheckUpOpening(state);

            return (headline, kind);
        }

        static string Beneath(CheckUpState state) => MarkRenderer.CheckUpOpening(state).Beneath;
    }

    [Fact]
    public void AStrategysLineSaysWhatItsMonthCameToAndAWordGivenNoLongerWaits()
    {
        var put = CheckUpRow("the grid", "the change");

        static LoopSummaryRow Row(LoopTries tries, LoopProposalRow? chosen, LoopDecisionRow? word) => new("drift", [], tries, chosen, chosen, string.Empty, null, null, word);
        static LoopDecisionRow Word(string decision, string? outcome) => new("run", "drift", "the grid", decision, null, "2026-11-09T15:00:00Z", outcome, null, null, null);

        var month = new LoopTries(8, 11, 1);

        Assert.Equal(("Nothing tried", "none"), MarkRenderer.CheckUpResult(Row(new LoopTries(0, 0, 0), null, null), null));
        Assert.Equal(("No change", "none"), MarkRenderer.CheckUpResult(Row(new LoopTries(0, 19, 1), null, null), null));
        Assert.Equal(("No change", "none"), MarkRenderer.CheckUpResult(Row(month, null, null), null));
        Assert.Equal(("Waiting for you", "waiting"), MarkRenderer.CheckUpResult(Row(month, put, null), null));
        Assert.Equal(("Changed", "changed"), MarkRenderer.CheckUpResult(Row(month, put, Word(LoopDecisions.Approved, null)), Word(LoopDecisions.Approved, null)));
        Assert.Equal(("No change, you declined", "none"), MarkRenderer.CheckUpResult(Row(month, put, Word(LoopDecisions.Declined, null)), Word(LoopDecisions.Declined, null)));

        // The changes tested are counted, and the searches that found nothing to test are said after them.
        var tested = new LoopTries(17, 0, 1);

        Assert.Equal("17 changes were tested for this strategy this month; none passed every check.", MarkRenderer.LoopTriedSaid(tested, 0, false, false));
        Assert.Equal("1 change was tested for this strategy this month; it did not pass every check.",MarkRenderer.LoopTriedSaid(new LoopTries(1, 0, 1), 0, false, false));
        Assert.Equal("17 changes were tested for this strategy this month; one passed, and waits for your word.", MarkRenderer.LoopTriedSaid(tested, 1, true, true));
        Assert.Equal("17 changes were tested for this strategy this month; 2 passed, and the strongest waits for your word.", MarkRenderer.LoopTriedSaid(tested, 2, true, true));
        Assert.Equal("17 changes were tested for this strategy this month; one passed, and you have decided on it.", MarkRenderer.LoopTriedSaid(tested, 1, true, false));
        Assert.Equal("17 changes were tested for this strategy this month; 2 passed, and you have decided on the strongest.", MarkRenderer.LoopTriedSaid(tested, 2, true, false));
        Assert.Equal("17 changes were tested for this strategy this month; one passed, and none is put to you this month.", MarkRenderer.LoopTriedSaid(tested, 1, false, false));
        Assert.Equal("9 changes were tested for this strategy this month; none passed every check. Another 12 searches found nothing better than today's rule, so they tested no change.", MarkRenderer.LoopTriedSaid(new LoopTries(9, 12, 1), 0, false, false));
        Assert.Equal("9 changes were tested for this strategy this month; none passed every check. Another search found nothing better than today's rule, so it tested no change.", MarkRenderer.LoopTriedSaid(new LoopTries(9, 1, 1), 0, false, false));
        Assert.Equal("No change was tested for this strategy this month. All 12 searches found nothing better than today's rule, so they tested no change.", MarkRenderer.LoopTriedSaid(new LoopTries(0, 12, 1), 0, false, false));
        Assert.Equal("No change was tested for this strategy this month. Its one search found nothing better than today's rule, so it tested no change.", MarkRenderer.LoopTriedSaid(new LoopTries(0, 1, 1), 0, false, false));
        Assert.Equal("Nothing was tried for this strategy this month.", MarkRenderer.LoopTriedSaid(new LoopTries(0, 0, 0), 0, false, false));
    }
}
