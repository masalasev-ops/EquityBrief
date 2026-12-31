using System.Globalization;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Worker.Candidates;

// A list of tests stopped together by hand. Without the operator's word it prints each test the list names and why it would stop, and
// writes nothing, so what it would stop is read before it is stopped.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public static class StopTestsVerb
{
    public const string Name = "stop-tests";

    public const string ListParameter = "--list";

    public const string Word = "--word";

    public static async Task<int> RunAsync(string[] args, IClock clock, string databaseFile, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        if (VerbArguments.Value(args, ListParameter) is not { Length: > 0 } file || !File.Exists(file))
        {
            await error.WriteLineAsync($"{Name}: give '{ListParameter} <file>', a list with an index, a strategy, a test and why it stops on each line, and '{Word}' to stop them.");

            return 2;
        }

        var read = StopList.Of(
            await File.ReadAllTextAsync(file, cancellation),
            await new PaperReads(databaseFile).RegisteredCandidatesAsync(),
            await WaitingVariants.WaitingAsync(databaseFile, cancellation),
            clock.UtcNow);

        if (read.Wrong.Count > 0)
        {
            foreach (var wrong in read.Wrong)
            {
                await error.WriteLineAsync($"{Name}: {wrong}.");
            }

            await error.WriteLineAsync($"{Name}: nothing was stopped.");

            return 1;
        }

        foreach (var line in read.Said)
        {
            await output.WriteLineAsync("  " + line);
        }

        var counted = FormattableString.Invariant($"{read.Running} test(s) that run and {read.Waiting} that wait for a place");

        if (!args.Contains(Word, StringComparer.Ordinal))
        {
            await output.WriteLineAsync($"{Name}: {counted} would be stopped, and nothing was. Give '{Word}' to stop them.");

            return 0;
        }

        var outcome = await new CandidateRegistrar(clock, databaseFile).StopTestsAsync(
            read.Tests,
            byItself: false,
            string.Create(CultureInfo.InvariantCulture, $"{Name}-{clock.UtcNow.UtcDateTime:yyyyMMddTHHmmssZ}"),
            cancellation);

        if (outcome.Outcome != CandidateRegistrar.TestsStopped)
        {
            await error.WriteLineAsync($"{Name}: {outcome.Detail}");

            return 1;
        }

        await output.WriteLineAsync($"{Name}: {counted} stopped. What they hold is sold at the next open and their waiting orders cancelled, which the night after it writes.");

        return 0;
    }
}
