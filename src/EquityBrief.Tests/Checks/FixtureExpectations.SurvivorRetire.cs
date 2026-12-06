using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: a queued survivor retired by hand on the operator's word writes its retired state with why and nothing
// else, its picks kept, and no night walks it again; one with no words, one not stored and one not queued are refused with
// nothing written; and the survivor beside it is walked as before.
// see: A queued survivor is retired by hand on the operator's word with why, its picks kept and no night walking it again
public partial class FixtureExpectations
{
    const string RetiredWhy = "It buys the same trades as survivor 1 over every pick from 2005; survivor 1 is kept.";

    [Fact]
    public async Task AQueuedSurvivorRetiredByHandKeepsItsPicksAndNoNightWalksItAgain()
    {
        using var store = new TemporaryStore().Migrated();
        var line = Survivor(Runs.Replace(" · cap 5 a night by strength highest", string.Empty, StringComparison.Ordinal));
        var cuts = new Dictionary<string, double[]> { ["volume_ratio"] = [0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.2, 2.0, 3.0] };

        store.Execute("INSERT INTO notebook (entered_at, source, index_code, family, words, line, verdict, why, tested_on, run_id) VALUES "
            + "('2026-11-20T00:00:00Z', 'the operator', 'GSPC', 'breakout', 'w', 'l', 'passed', 'y', '2026-11-20', 'r'), "
            + "('2026-11-20T00:00:01Z', 'the operator', 'GSPC', 'breakout', 'w', 'l2', 'passed', 'y', '2026-11-20', 'r');");

        foreach (var (session, volume) in new[] { ("2026-11-23", 2.5), ("2026-11-24", 2.6) })
        {
            store.Execute($"INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source) VALUES ('GSPC', 'breakout', '{session}', 500, 1, 1, 'night');");
            store.Execute($"INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, cap, end, settled, source, pin, volume_ratio, strength) VALUES ('GSPC', 'breakout', 'AAA', '{session}', 'r', 1, '100', '95', 63, 'open', 0, 'night', 'p', {volume}, 1.0);");
            store.Execute($"INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('AAA', '{session}', '100', '100', '100', '100', 1000, 'eod', '{session}T22:00:00Z');");
            store.Execute($"INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('AAA', '{session}', 'atr14', 1.0, 14);");
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 24, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new SurvivorDesk(clock, store.DatabaseFile, store.Root);

        Assert.Equal(Survivors.Queued, (await desk.AdmitAsync(1, line, cuts, new DateOnly(2026, 11, 20), "test-admit")).Outcome);
        Assert.Equal(Survivors.Queued, (await desk.AdmitAsync(2, line, cuts, new DateOnly(2026, 11, 20), "test-admit")).Outcome);

        // Both walked to AAA on 24 Nov, its volume 2.6 times above the 8th cut point of 2.0.
        Assert.Equal("2 survivor(s) queued walked, 2 pick(s) stored among no buys, 0 registered", await desk.NightAsync("night-1"));

        var said = new StringWriter();
        var states = () => Query(store, "SELECT survivor_id || '|' || state || '|' || COALESCE(candidate, '-') || '|' || why FROM survivor_state ORDER BY rowid;");
        var before = states();

        // No words, no such survivor: each refused, and nothing written.
        Assert.Equal(1, await desk.RetireQueuedAsync(2, "  ", said));
        Assert.Equal(1, await desk.RetireQueuedAsync(9, RetiredWhy, said));
        Assert.Contains("survivor-retire: no survivor 9 is stored, so nothing was written.", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(before, states());

        Assert.Equal(0, await desk.RetireQueuedAsync(2, RetiredWhy, said));
        Assert.Equal([.. before, $"2|retired|-|{RetiredWhy}"], states());
        Assert.StartsWith("survivor-retire-", Query(store, "SELECT run_id FROM survivor_state WHERE state = 'retired';").Single(), StringComparison.Ordinal);

        // Retired already, it is not queued, so a second retirement is refused and writes nothing.
        Assert.Equal(1, await desk.RetireQueuedAsync(2, RetiredWhy, said));
        Assert.Contains("survivor-retire: survivor 2 is retired, not queued, so nothing was written", said.ToString(), StringComparison.Ordinal);
        Assert.Single(Query(store, "SELECT state FROM survivor_state WHERE state = 'retired';"));

        // The next night walks survivor 1 alone, and survivor 2's pick stands.
        store.Execute("INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source) VALUES ('GSPC', 'breakout', '2026-11-25', 500, 1, 1, 'night');");
        store.Execute("INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, entry, stop, cap, end, settled, source, pin, volume_ratio, strength) VALUES ('GSPC', 'breakout', 'AAA', '2026-11-25', 'r', 1, '100', '95', 63, 'open', 0, 'night', 'p', 2.7, 1.0);");
        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES ('AAA', '2026-11-25', '100', '100', '100', '100', 1000, 'eod', '2026-11-25T22:00:00Z');");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES ('AAA', '2026-11-25', 'atr14', 1.0, 14);");

        Assert.Equal("1 survivor(s) queued walked, 1 pick(s) stored among no buys, 0 registered", await desk.NightAsync("night-2"));
        Assert.Equal(["1|2026-11-24", "1|2026-11-25", "2|2026-11-24"], Query(store, "SELECT survivor_id || '|' || session_date FROM survivor_pick ORDER BY survivor_id, session_date;"));
    }
}
