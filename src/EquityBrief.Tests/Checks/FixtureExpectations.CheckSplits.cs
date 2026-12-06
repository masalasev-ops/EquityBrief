using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the 24.19 correction of 2026-12-06: the point-in-time check reads a stock's dollars traded as the
// build does, its stored volume brought back to the shares that traded by every split its whole history reads after the
// session, which the cut at the session no longer holds. Worked by hand over the dip's constructed S&P 400 history.
// see: A ledger's dollar volume floor reads the dollars that traded each session, so no later split or dividend moves a setup's existence
public partial class FixtureExpectations
{
    // The dip ledger's three members over 270 weekdays, BBB's 2-session RSI under 20 on the 265th as there, but BBB
    // traded at a quarter of its close at the store's scale until a split of one for four on the 268th, on about 226,000
    // stored shares a session, the provider's count restated for that split. The shares that traded are four times the
    // stored count, so its dollars over the 50 sessions to the 265th are its closes of about $25 to $35 times the stored
    // count, about $6.3m, over the dip's floor of half the S&P 400's $10m; read without the split, a quarter of that,
    // about $1.6m, under it.
    [Fact]
    public void ThePointInTimeCheckReadsTheDollarsTradedByTheSplitsAfterTheSessionAsTheBuildDoes()
    {
        var calendar = new List<DateOnly>();

        for (var day = new DateOnly(2025, 1, 6); calendar.Count < 270; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                calendar.Add(day);
            }
        }

        const int at = 265;
        const int split = 268;

        SweepName Member(string ticker, decimal start, decimal step) =>
            new(
                ticker,
                [.. calendar.Select((day, at) => start + (step * at) + ((at % 5) - 2)).Select((close, at) => new SweepBar(calendar[at], close + 1, close - 1, close, 1_000_000 + (at * 1_000), close, close))],
                [(new DateOnly(2020, 1, 2), null)],
                []);

        var bbb = Member("BBB", 80, -0.2m);

        bbb = bbb with
        {
            Bars = [.. bbb.Bars.Select((bar, place) => bar with { Volume = 200_000 + (place * 100), RawClose = place < split ? bar.Close / 4 : bar.Close })],
            SplitsStored = [new StoredSplit(calendar[split], 0.25)],
        };

        var inputs = new SweepHistoryInputs(calendar[^1], [.. calendar], [Member("AAA", 100, 0.5m), bbb, Member("CCC", 50, 0.1m)], 0, 0, 0, 0, "constructed");
        var market = new LedgerMarket(new Dictionary<string, IReadOnlyList<(DateOnly Session, double Close)>>(StringComparer.Ordinal)
        {
            [LedgerMarket.Index] = [.. calendar.Select((day, place) => (day, 4000.0 + (place * 3)))],
            [LedgerMarket.Mid] = [.. calendar.Select((day, place) => (day, 300.0 + (place * 0.2) + (place % 3)))],
            [LedgerMarket.Vix] = [.. calendar.Select((day, place) => (day, 15.0 + (place % 7)))],
        });
        var sectors = new Dictionary<string, string?>(StringComparer.Ordinal) { ["AAA"] = "Energy", ["BBB"] = "Energy", ["CCC"] = "Energy" };
        var facts = new Dictionary<string, IReadOnlyList<FiledFactRow>>(StringComparer.Ordinal);
        var breadth = calendar.Select((day, place) => (day, 0.4 + (0.001 * place))).ToDictionary(pair => pair.day, pair => pair.Item2);
        var sessionAt = calendar.Select((day, place) => (day, place)).ToDictionary(pair => pair.day, pair => pair.place);
        var series = inputs.Names.Select(name => SweepColumns.Series(name, sessionAt)).ToArray();
        var members = SweepBenchmark.On(series, calendar.Count);
        var (highs, lows) = SweepIdeas.HighsAndLows(series, members, calendar.Count);
        var context = new LedgerContext(NoIncome, sectors, highs, lows, facts) { Ranks = new FactorRanks(series, members), LargeBreadth = breadth };

        // The build over the whole history reads the split and holds BBB's dip, its dollars those that traded.
        var stored = LedgerSetups.On("MID", series, SweepColumns.Sessions(series, inputs.Sessions), members, calendar, at, market, context)
            .Single(setups => setups.Family == DipRule.Name)
            .Rows
            .Single(row => row.Ticker == "BBB");
        var traded = LedgerSetups.DollarsTraded(series[1], at)!.Value;

        Assert.InRange(traded, MemberReadings.MidCapDollarVolume * SetupGates.FloorShare, MemberReadings.MidCapDollarVolume);

        // The steps the whole history reads: one, on the split's session, the shares one stored share stood for before it
        // four; none for a stock whose closes step by no held split.
        var steps = LedgerPointInTime.SplitSteps(inputs);

        Assert.Equal([(calendar[split], 4m)], steps[1]!);
        Assert.Null(steps[0]);
        Assert.Null(steps[2]);
        Assert.Equal(4m, LedgerPointInTime.SharesAfter(steps[1]!, calendar[at]));
        Assert.Equal(1m, LedgerPointInTime.SharesAfter(steps[1]!, calendar[split]));

        // Cut at the session, the check reading the steps rebuilds the setup with every reading the same; read without
        // them, the floor fails it and the check names a setup the build holds as one its gates pass none of.
        var cut = LedgerPointInTime.Cut(inputs, calendar[at]);
        var cutMarket = LedgerPointInTime.Cut(market, calendar[at]);
        var (held, rebuilt) = LedgerPointInTime.Setup("MID", cut, cutMarket, NoIncome, sectors, facts, DipRule.Name, "BBB", largeBreadth: breadth, splitSteps: steps);

        Assert.True(held);
        Assert.NotNull(rebuilt);
        Assert.Empty(LedgerPointInTime.Differences(stored.Readings, rebuilt));
        Assert.Equal((true, (double?[]?)null), LedgerPointInTime.Setup("MID", LedgerPointInTime.Cut(inputs, calendar[at]), cutMarket, NoIncome, sectors, facts, DipRule.Name, "BBB", largeBreadth: breadth));

        // The check by hand hands the steps of its whole history to every setup it rebuilds.
        var ledger = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Ledger", "SetupLedger.cs"));

        Assert.Contains("var splitSteps = LedgerPointInTime.SplitSteps(inputs);", ledger, StringComparison.Ordinal);
        Assert.Contains("oneOffs, settlements, liveRules, splitSteps);", ledger, StringComparison.Ordinal);
    }
}
