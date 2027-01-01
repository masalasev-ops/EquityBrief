using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Worker.Candidates;

// What a list of tests to stop comes to: each test by the name it is registered under or waits to be, a line saying what each is and
// why it stops, and what is wrong with the list where anything is, on which nothing is stopped.
public sealed record StopListRead(IReadOnlyList<TestToStop> Tests, IReadOnlyList<string> Said, int Running, int Waiting, IReadOnlyList<string> Wrong);

// A list of tests to stop as a person writes it, a test a line: its index, its strategy, the test and why it stops, split by an upright
// bar. The index and the strategy are the words the page of every test running takes in its address, and the test is the name that page
// gives it, or its account's address where two on one index share a name. A line opening with a hash says nothing.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public static class StopList
{
    static readonly (string Word, string Code)[] Indexes = [("500", QualityRule.LargeIndex), ("400", "MID"), ("600", "SML")];

    sealed record Known(string Index, string Strategy, string Name, string Key, string Candidate, bool Waits);

    public static StopListRead Of(string text, IReadOnlyList<CandidateRow> register, IReadOnlyList<WaitingVariant> entered, DateTimeOffset at)
    {
        var known = KnownOf(register, entered, at);
        var (tests, said, wrong) = (new List<TestToStop>(), new List<string>(), new List<string>());
        var (running, waiting) = (0, 0);

        foreach (var (line, place) in text.Split('\n').Select((line, place) => (line.Trim(), place + 1)))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var parts = line.Split('|', StringSplitOptions.TrimEntries);

            if (parts.Length != 4 || parts.Any(part => part.Length == 0))
            {
                wrong.Add(string.Create(CultureInfo.InvariantCulture, $"line {place} does not give an index, a strategy, a test and why, split by '|'"));

                continue;
            }

            var (word, strategy, test, why) = (parts[0], parts[1], parts[2], parts[3]);
            var code = Indexes.FirstOrDefault(one => one.Word == word).Code;
            var found = known.Where(one => one.Index == code && one.Strategy == strategy && (one.Name == test || one.Key == test)).ToArray();

            if (found.Length != 1)
            {
                wrong.Add(string.Create(CultureInfo.InvariantCulture, $"line {place}: {(found.Length == 0 ? "no test" : $"{found.Length} tests")} of {strategy} on {word} {(found.Length == 0 ? "is" : "are")} called '{test}'{(found.Length == 0 ? string.Empty : ", so give the address of one: " + string.Join(", ", found.Select(one => one.Key)))}"));

                continue;
            }

            var one = found[0];

            tests.Add(new TestToStop(one.Candidate, why));
            said.Add($"{SetupNames.WhoOf(strategy, OwnStepCandidate.NameOf(one.Index))}: {one.Name}{(one.Waits ? ", which waits for a place" : string.Empty)}. {why}");
            (running, waiting) = one.Waits ? (running, waiting + 1) : (running + 1, waiting);
        }

        wrong.AddRange(tests.GroupBy(one => one.Candidate, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => $"'{group.Key}' is given twice"));

        if (tests.Count == 0 && wrong.Count == 0)
        {
            wrong.Add("it names no test");
        }

        return new StopListRead(tests, said, running, waiting, wrong);
    }

    static Known[] KnownOf(IReadOnlyList<CandidateRow> register, IReadOnlyList<WaitingVariant> entered, DateTimeOffset at)
    {
        var names = register.Select(row => row.Candidate).Distinct(StringComparer.Ordinal).ToLookup(RuleRegister.Slug, StringComparer.Ordinal);

        return
        [
            .. EverythingRunning.Of(register, at).SelectMany(strategy => strategy.Rules.SelectMany(rule => rule.Tests.SelectMany(test => names[test.Key]
                .Select(candidate => new Known(rule.Index, strategy.Strategy, test.Line.Name, test.Key, candidate, false))))),
            .. EverythingRunning.Waiting([.. entered.Where(one => register.All(row => row.Candidate != one.Candidate)).Select(one => (one.Candidate, one.Live, one.Moves, one.WalkedFrom))], register, at)
                .Select(test => new Known(test.Index, test.Strategy, test.Line.Name, "waiting-" + entered.First(one => one.Candidate == test.Candidate).Id.ToString(CultureInfo.InvariantCulture), test.Candidate, true)),
        ];
    }
}
