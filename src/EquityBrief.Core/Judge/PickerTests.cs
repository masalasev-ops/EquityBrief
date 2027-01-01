using System.Globalization;
using EquityBrief.Core.Paper;

namespace EquityBrief.Core.Judge;

// Each account the AI stock picker is compared with, told as every test of a strategy is: its name, what the picker does and what
// the test does instead. A version is told by what it was made from.
// see: Everything running lists each test as what its rule does and what the test does instead
public static class PickerTests
{
    const string ReadsFacts = "Reads the facts about each stock";

    public static TestLine Statistics { get; } = new(
        "Statistics only, no AI",
        "The AI reads each stock's facts and chooses",
        string.Create(CultureInfo.InvariantCulture, $"A formula scores the stocks and takes the top {PartnerPicks.Count}. The yardstick: the AI has to beat it"),
        TestWords.Order,
        1);

    public static TestLine SkipsHeld { get; } = new("Skips stocks it holds", "Can pick a stock it already holds", "Leaves those out and picks others", TestWords.Order, 1);

    public static TestLine PastCases { get; } = new("Reads how past cases ended", ReadsFacts, "Also reads how similar past cases ended", TestWords.Order, 1);

    public static TestLine Lessons { get; } = new("Reads its own lessons", ReadsFacts, "Also reads the lessons of its finished picks, and how similar past cases ended", TestWords.Order, 2);

    public static TestLine OwnRule { get; } = new("Starts from a rule of its own", "The AI marks the stocks worth buying", "A rule it wrote, which passed on past years, marks them", TestWords.Buys, 1);

    // The version by what it was made from, and one that picks from a rule of its own by that.
    public static TestLine Of(string madeFrom, bool ownRule) =>
        ownRule ? OwnRule
        : madeFrom == PickerVersions.FromHeldDropped ? SkipsHeld
        : madeFrom == PickerVersions.FromLessons ? Lessons
        : PastCases;

    // The same line beside the version the picker runs now, where that is one of these itself: what the picker does is then what
    // that version does.
    public static TestLine Beside(this TestLine test, TestLine? running) =>
        running is null || test == Statistics ? test
        : test == SkipsHeld && running == SkipsHeld ? test with { Rule = "Leaves out the stocks it holds" }
        : test == OwnRule && running == OwnRule ? test with { Rule = "A rule it wrote marks the stocks worth buying" }
        : (test == PastCases || test == Lessons) && running == PastCases ? test with { Rule = ReadsFacts + " and how similar past cases ended" }
        : (test == PastCases || test == Lessons) && running == Lessons ? test with { Rule = ReadsFacts + ", how similar past cases ended and its own lessons" }
        : test;
}
