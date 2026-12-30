using System.Text;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Time;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Worker.SharedAccounts;

// The shared account's test on one index, by hand on the operator's word: every order the index's running strategies would have
// placed over the long history, gathered into one file, and one account taking them all, walked both ways of handing out short cash
// and in orders drawn by chance, beside each strategy alone and the index's fund. It writes four files in a folder of its own under
// the data root, the picks, the results, a page of tables and the trades, no store row, and moves no rule, plan or account.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
// see: Both ways of handing out short cash are shown from 2019, and where the years to 2018 can't tell them apart the strategies take turns
public sealed class SharedAccountTest(IClock clock, string databaseFile, string dataRoot, TextWriter output) : IComponent
{
    public const string Verb = "shared-account";

    // The accounts walked again from the picks an earlier run kept, nothing read from the store.
    public const string AgainFlag = "--again";

    // The four checks of a trade walked over the same account, a page and a file of figures beside the others.
    // see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
    public const string ChecksFlag = "--checks";

    public const string Folder = "shared-account";

    public const string PicksFile = "picks.json";

    public const string ResultsFile = "results.json";

    public const string PageFile = "results.md";

    public const string TradesFile = "trades.csv";

    public const string ChecksPageFile = "checks.md";

    public const string ChecksFile = "checks.json";

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.LongBar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.LongMarketBar, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.LongHolding, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.LongFact, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.LongSplit, Touch.Read),
            new StoreTouch(Store.SplitEvent, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.ReleaseReading, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
        ],
        Feeds: []);

    // The index's results worked and written; one where it could not be worked, and three where a check found the walks do not agree,
    // the files written all the same with what the check found at their top.
    public async Task<int> RunAsync(string? index, bool again, bool checks = false, CancellationToken cancellation = default)
    {
        if (index is null || !WalkForwardTester.Indices.Contains(index, StringComparer.Ordinal))
        {
            output.WriteLine($"{Verb}: name '--index' as one of {string.Join(", ", WalkForwardTester.Indices)}");

            return 2;
        }

        var folder = Path.Combine(dataRoot, Folder, index);
        var kept = Path.Combine(folder, PicksFile);
        var began = clock.UtcNow;

        if (again && !File.Exists(kept))
        {
            output.WriteLine($"{Verb}: no picks are kept for {index}; run it without '{AgainFlag}' first");

            return 2;
        }

        Directory.CreateDirectory(folder);

        if (!again)
        {
            var gathered = await new SharedGather(clock, databaseFile, dataRoot, output, () => HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation)).OfAsync(index, cancellation);

            if (gathered is null)
            {
                output.WriteLine($"{Verb}: the store holds no long history of {index}");

                return 1;
            }

            await SharedPicks.WriteAsync(kept, gathered, cancellation);
            output.WriteLine(FormattableString.Invariant($"{Verb}: the picks of {gathered.Strategies.Count} strategies kept, {(clock.UtcNow - began).TotalMinutes:N0} minutes"));
        }

        await HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation);

        var picks = await SharedPicks.ReadAsync(kept, cancellation);
        var result = SharedResults.Of(picks, output.WriteLine);

        await SharedPicks.WriteAsync(Path.Combine(folder, ResultsFile), result with { Rows = [] }, cancellation);
        await File.WriteAllTextAsync(Path.Combine(folder, PageFile), SharedReport.Page(picks, result), new UTF8Encoding(false), cancellation);
        await File.WriteAllTextAsync(Path.Combine(folder, TradesFile), SharedReport.Trades(result), new UTF8Encoding(true), cancellation);

        string[] faults = [.. result.Faults];

        if (checks)
        {
            await HandRuns.GiveWayAsync(dataRoot, Verb, output, cancellation: cancellation);

            var tested = TradeChecks.Worked(picks, result, TradeChecks.Of(index), output.WriteLine);

            await SharedPicks.WriteAsync(Path.Combine(folder, ChecksFile), tested, cancellation);
            await File.WriteAllTextAsync(Path.Combine(folder, ChecksPageFile), TradeChecksReport.Page(picks, tested), new UTF8Encoding(false), cancellation);
            faults = [.. faults, .. tested.Faults];
        }

        foreach (var fault in faults)
        {
            output.WriteLine($"{Verb}: DOES NOT AGREE: {fault}");
        }

        output.WriteLine(FormattableString.Invariant($"{Verb}: {index} worked in {(clock.UtcNow - began).TotalMinutes:N0} minutes, {(faults.Length == 0 ? "every check agreeing" : $"{faults.Length} check(s) not agreeing")}"));

        return faults.Length == 0 ? 0 : 3;
    }
}
