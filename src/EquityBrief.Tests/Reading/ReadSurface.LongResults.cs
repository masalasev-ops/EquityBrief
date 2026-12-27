using EquityBrief.Api.Reading;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Reading;

// read-surface: the running rule's own result over the long history on By strategy and on the case page, a holding strategy's
// in points a month, each read again by the sweep; and an answer every view of a page asks for kept however many others are
// read between two of them.
public partial class ReadSurface
{
    [Fact]
    public async Task EachStrategyDrawsItsRunningRulesOwnLongResultInItsOwnUnit()
    {
        using var store = await LoopRedesignStore();

        // The S&P 400's month tried no change of the heavyweights, so no row of the month says what the strategy is measured in.
        store.Execute("DELETE FROM loop_proposal WHERE index_code = 'MID' AND family = 'heavyweight';");

        // The long test's rows: the S&P 500's breakout 0.80 over 10 trades, its variant read against 0.30 over the nights that
        // variant could trade; each index's heavyweights 24 months adding to -0.048, each read against a benchmark's nought.
        foreach (var (index, family, rule, standing, units, total, compared) in new[]
        {
            ("GSPC", "breakout", "a variant", "variant", 10, 9.0, 3.0), ("GSPC", "breakout", "live", "live", 10, 8.0, 0.0),
            ("GSPC", "heavyweight", "live", "live", 24, -0.048, 0.0), ("MID", "heavyweight", "live", "live", 24, -0.048, 0.0), ("SML", "heavyweight", "ours", "provisional", 24, 0.0864, 0.0),
        })
        {
            var run = $"loop-rules-long-{index}-20261002T120000Z";

            store.Execute($"INSERT INTO loop_rule (run_id, month, index_code, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, history) VALUES ('{run}', '2026-10', '{index}', '{family}', '{rule}', '{standing}', 'the rule', 'its benchmark', '{(family == "breakout" ? "risks" : "points")}', {units}, 9, 0.3, 0, 1, 3, 3, 1.0, 1, 0, 'Reached 1 in 3.', '{EquityBrief.Core.Loop.LongTest.Long}');");
            store.Execute(FormattableString.Invariant($"INSERT INTO loop_rule_year (run_id, index_code, family, rule, year, complete, units, total, compared_units, compared_total) VALUES ('{run}', '{index}', '{family}', '{rule}', 2020, 1, {units}, {total}, {units}, {compared});"));
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var (word, figure, way) in new[] { ("500", "0.20", "less"), ("400", "0.20", "less"), ("600", "0.36", "more") })
        {
            var page = await client.GetStringAsync($"/screens/loop?universe={word}&strategy=heavyweight");

            Assert.Contains($"<div class=\"cu-tile\" data-result=\"late\"><b class=\"cu-figure\">{figure} points a month</b><span class=\"cu-label\">{way} than its own sector's largest stocks, over the long history from 2019</span></div>", page, StringComparison.Ordinal);
            Assert.Empty(await SweptAsync(store, page));
        }

        var due = await client.GetStringAsync("/screens/loop/case?universe=500");

        Assert.Contains("<td data-h=\"Long test, selling after a close\" data-past-run=\"loop-rules-long-GSPC-20261002T120000Z\" data-past-of=\"GSPC|breakout\">From 2019: $0.80 more per $1 risked than the index's other stocks bought the same way, over 10 trades.</td>", due, StringComparison.Ordinal);
        Assert.DoesNotContain("From 2019: $0.30 more", due, StringComparison.Ordinal);
        Assert.Empty(await SweptAsync(store, due));

        // The benchmark's nought drawn in the figure's place is found.
        Assert.Contains(await SweptAsync(store, due.Replace("running=0.8", "running=0", StringComparison.Ordinal)), words => words.Contains("draws running as 0 where the stored row", StringComparison.Ordinal));

        static async Task<string[]> SweptAsync(TemporaryStore store, string html)
        {
            var (found, _) = await SiteSweep.CheckAsync(
                new SiteSweep.Drawn("/screens/loop", "S&P 500", string.Empty, 200, html, TimeSpan.Zero, false),
                new Dictionary<string, SiteSweep.Drawn>(StringComparer.Ordinal),
                _ => Task.FromResult<EquityBrief.Core.Paper.OrderStatusBook?>(null),
                figures: Api(store).StoredFiguresAsync);

            return [.. found.Where(one => one.Kind == EquityBrief.Core.Paper.SiteSweepResult.Money).Select(one => one.Words)];
        }
    }

    // Five answers asked for again every 100 others stand as first read through 1,500 others, where the number kept is 400; and
    // one asked for once at the start is let go.
    [Fact]
    public async Task AnAnswerAskedForAgainStandsHoweverManyOthersAreReadBetween()
    {
        using var store = new TemporaryStore().Migrated();
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var day = new DateOnly(2020, 1, 1);

        Task<IReadOnlyList<UniverseRow>[]> Held() => Task.WhenAll(Enumerable.Range(0, 5).Select(at => read.UniverseAsync("MID", day.AddDays(at))));

        var once = await read.UniverseAsync("SML", day);
        var first = await Held();

        for (var at = 0; at < 1500; at++)
        {
            await read.UniverseAsync("GSPC", day.AddDays(at));

            if (at % 100 == 99)
            {
                Assert.All((await Held()).Zip(first), pair => Assert.Same(pair.Second, pair.First));
            }
        }

        Assert.True(read.KeptNow().Count <= 400, $"{read.KeptNow().Count} answers are kept.");
        Assert.NotSame(once, await read.UniverseAsync("SML", day));
    }

    // The AI stock picker's view of an index, every account of it walked, is built once for every page that asks for the same one:
    // a second ask is answered with the first, and one for another index, account, night, part or for the read-only copy builds
    // its own. Written to since, the store is read again.
    // see: The AI stock picker's accounts are walked once for every page that draws them until the store is next written
    [Fact]
    public async Task ThePickersViewIsBuiltOnceForEveryPageThatAsksForTheSameOne()
    {
        using var store = new TemporaryStore().Migrated();
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2090, 1, 3, 0, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var example = EquityBrief.Core.Cards.AccountSettings.Example;
        var day = new DateOnly(2026, 11, 18);
        var built = 0;

        Task<EquityBrief.Web.App.JudgeView> Ask(string code = "GSPC", EquityBrief.Core.Cards.AccountSettings? settings = null, bool withRules = true, DateOnly? night = null, bool tiles = true, bool copying = false) =>
            read.PickerViewAsync(code, settings ?? example, withRules, night, tiles, copying, () =>
            {
                built++;

                return Task.FromResult(new EquityBrief.Web.App.JudgeView(night, null, null, [], null!, string.Empty, null, [], [], [], null, 0) { Index = code });
            });

        var first = await Ask();

        Assert.Same(first, await Ask());
        Assert.Equal(1, built);

        EquityBrief.Web.App.JudgeView[] others =
        [
            await Ask("MID"), await Ask(settings: example with { Size = 50_000m }), await Ask(withRules: false), await Ask(night: day), await Ask(night: day.AddDays(1)), await Ask(tiles: false), await Ask(copying: true),
        ];

        Assert.Equal(8, built);
        Assert.Equal(8, others.Append(first).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.Same(first, await Ask());

        store.Execute("INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome) VALUES ('a-write', 'a-stage', '2090-01-01T00:00:00Z', '2090-01-01T00:00:00Z', 'ok');");
        File.SetLastWriteTimeUtc(store.DatabaseFile, File.GetLastWriteTimeUtc(store.DatabaseFile).AddSeconds(5));

        Assert.NotSame(first, await Ask());
        Assert.Equal(9, built);
    }

    // The rows that are one answer whatever night asks, read once through the read surface and each time by the worker's reader.
    [Fact]
    public async Task TheRegisterTheReplaysAndTheSessionsAreReadOnceUntilTheStoreIsWritten()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('AAA', '2026-10-01', '1', '1', '1', '1', 1000, 'bulk', '2026-10-01T23:10:00Z', '1'), ('AAA', '2026-10-02', '1', '1', '1', '1', 1000, 'bulk', '2026-10-02T23:10:00Z', '1');");

        var read = new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 10, 2, 23, 50, 0, TimeSpan.Zero), SessionZones.UnitedStates));
        var own = new PaperReads(store.DatabaseFile);
        var from = new DateOnly(2026, 10, 1);
        var sessions = await read.Paper.SessionsFromAsync(from);

        Assert.Equal([from, new DateOnly(2026, 10, 2)], sessions);
        Assert.Same(sessions, await read.Paper.SessionsFromAsync(from));
        Assert.Equal([new DateOnly(2026, 10, 2)], await read.Paper.SessionsFromAsync(new DateOnly(2026, 10, 2)));
        Assert.Same(await read.Paper.RegisteredCandidatesAsync(), await read.RegisteredCandidatesAsync());
        Assert.Same(await read.Paper.FamilyReplaysAsync(), await read.Paper.FamilyReplaysAsync());
        Assert.Same(await read.ForwardReturnsAsync(), await read.ForwardReturnsAsync());
        Assert.NotSame(await own.SessionsFromAsync(from), await own.SessionsFromAsync(from));
        Assert.Equal(sessions, await own.SessionsFromAsync(from));
    }
}
