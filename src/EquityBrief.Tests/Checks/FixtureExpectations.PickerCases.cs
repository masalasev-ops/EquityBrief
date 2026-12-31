using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: the picker's past cases worked by hand over constructed
// cases. Sixty cases on one reading, the case at each place i read i, each a stock of its own: the candidate at 0 is matched
// nearest first, every fifth case's walk holding no result and so passed over, the even ones reaching the take-profit at 2 times
// the risk and the odd ones stopped at a loss of 1, so 48 are kept, 24 reached, and they made $0.50 per $1 risked on average.
public partial class FixtureExpectations
{
    static readonly SimilarSetup[] SixtyCases = [.. Enumerable.Range(0, 60).Select(at => new SimilarSetup($"C{at}", at * 30, [at], 0))];

    static (double Result, bool Reached)? WalkOf(int row) => row % 5 == 4 ? null : row % 2 == 0 ? (2.0, true) : (-1.0, false);

    [Fact]
    public void APickersCandidateIsMatchedAmongTheNearestCasesWalkedUnderThePlanAndItsLineIsWorkedByHand()
    {
        var pool = new PickerCases.Pool(SixtyCases, 1);
        var expected = pool.Expect("X", [0], WalkOf);

        Assert.Equal(new Expectation(48, 24, 0.5), expected);
        Assert.Equal(
            "Past cases most like this one: of the 48 most like it under a 2-week plan taking profit at 2 times the risk, 24 (50%) reached the take-profit before the stop; on average $0.50 made or lost per $1 risked.",
            PickerCases.Line(expected, PickerCases.PlanWords(PickerCases.Hold, PickerCases.Shape)));

        // Under a plan selling half and trailing the rest, a case sold at its risen stop is among those counted, and the line says so.
        Assert.Equal(
            $"Past cases most like this one: of the 48 most like it under a 2-week plan taking half at 2 times the risk and the rest on a rising give-up price, 24 (50%) {Reviewer.ReachedOrTrailed}; on average $0.50 made or lost per $1 risked.",
            PickerCases.Line(expected, PickerCases.PlanWords(PickerCases.Hold, JudgeMenu.HalfThenGiveUp)));
        Assert.EndsWith(" or were sold at a stop that had risen", Reviewer.ReachedOrTrailed, StringComparison.Ordinal);

        // The candidate's own stock is left out of its cases.
        Assert.Equal(new Expectation(47, 23, 22.0 / 47), pool.Expect("C0", [0], WalkOf));

        // Fewer than 30 kept draw no figure, and the line says so.
        var few = pool.Expect("X", [0], row => row < 29 ? (1.0, true) : null);

        Assert.Null(few);
        Assert.Equal(Reviewer.TooFew, PickerCases.Line(few, PickerCases.PlanWords(PickerCases.Hold, PickerCases.Shape)));

        // A stock is kept at most once within 21 sessions: its second case 10 sessions on is passed over.
        SimilarSetup[] twice = [.. SixtyCases, new SimilarSetup("C0", 10, [0.5], 0)];

        Assert.Equal(48, new PickerCases.Pool(twice, 1).Expect("X", [0], row => row == 60 ? (5.0, true) : WalkOf(row))!.Cases);
    }

    [Fact]
    public void APickersCasesCloseBeforeTheNightTheirPlanIsTheTwoWeekOneUntilARuleRunsAndTheLineNamesNoStockOrDate()
    {
        DateOnly[] calendar = [.. Enumerable.Range(0, 120).Select(day => new DateOnly(2026, 1, 1).AddDays(day))];

        // Bought at the next open and held 10 sessions at most, a case read 88 places in ends by the 99th, before the night at 100.
        Assert.Equal(88, PickerCases.LastCase(calendar, calendar[100], "2 weeks"));
        Assert.Equal(93, PickerCases.LastCase(calendar, calendar[100], "1 week"));

        Assert.Equal(("2 weeks", JudgeMenu.Whole), PickerCases.PlanOf(null));
        Assert.Equal("a 3-month plan taking half at 2 times the risk and the rest on a rising give-up price", PickerCases.PlanWords("3 months", JudgeMenu.HalfThenGiveUp));
        Assert.Equal("a 1-week plan taking profit at 2 times the risk", PickerCases.PlanWords("1 week", JudgeMenu.Whole));

        // Every plan of the menu is found again from its words, and words naming none of them find none; a plan trailing its rest
        // counts a sale at its risen stop beside one at its take-profit.
        // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
        Assert.Equal(8, JudgeMenu.Holds.Count * JudgeMenu.Shapes.Count);
        Assert.All(JudgeMenu.Holds, hold => Assert.All(JudgeMenu.Shapes, shape => Assert.Equal(hold, PickerCases.HoldNamed(PickerCases.PlanWords(hold.Words, shape)))));
        Assert.Null(PickerCases.HoldNamed("a 5-week plan taking profit at 2 times the risk"));
        Assert.Null(PickerCases.HoldNamed("a 2-week plan"));
        Assert.All(JudgeMenu.Holds, hold => Assert.Equal(
            (Reviewer.ReachedTheTakeProfit, Reviewer.ReachedOrTrailed),
            (PickerCases.EndedWords(PickerCases.PlanWords(hold.Words, JudgeMenu.Whole)), PickerCases.EndedWords(PickerCases.PlanWords(hold.Words, JudgeMenu.HalfThenGiveUp)))));

        string[] twelve = [.. Enumerable.Range(1, 12).Select(at => $"r{at}")];

        Assert.Equal(twelve.Take(10), PickerCases.MatchedOn(twelve, ["sheet"]));
        Assert.Equal(["sheet"], PickerCases.MatchedOn([], ["sheet"]));

        var line = PickerCases.Line(new PickerCases.Pool(SixtyCases, 1).Expect("X", [0], WalkOf), PickerCases.PlanWords(PickerCases.Hold, PickerCases.Shape));

        Assert.DoesNotMatch(@"\b(C\d+|X)\b|\d{4}-\d{2}-\d{2}|20\d\d", line);
    }
}
