using EquityBrief.Core.Loop;
using EquityBrief.Data;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// From 23.7 the monthly run's last step: the per-rule test over the long history on each index the month's runs do not hold
// one for yet, each family judged from its own first test year, then the verdict across the three indices over the same.
// Its sign vectors are cut to the fewest once it has used half its time, and from the 24.19 correction of 2026-11-27 it
// walks no family once its time has passed its cap, each line of one it did not reach written by name and walked first
// the month after.
// It runs after the month's report, so a failure here holds nothing the report needs.
// see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
public sealed partial class WalkForwardTester
{
    public const string LongStep = "long";

    // From the 23.8 correction the dip's own sweep's reading of the long history with its live rule's setting, levels and
    // words, which the long search walks its grid over; none, with why, where no live dip rule stands on the index or it
    // stands at hooks the grid's walk reads none of.
    // see: A search over the long history re-runs every third test year with its setting carried between
    public sealed record LongDip(Sweep.IndexSweepRunner.DipRead Read, int[] Setting, IReadOnlyList<Sweep.DialLevel<Sweep.FamilyListing>> Levels, string Words);

    public static async Task<(LongDip? Dip, string? Why)> LongDipAsync(string databaseFile, LoopRead read, History.LongHistoryReader longHistory, Sweep.SweepHistory history, DateOnly through, DateTimeOffset at, Action<string> progress, CancellationToken cancellation = default)
    {
        var standing = Core.Candidates.ShadowColumn.StandingAt(await RegisterAsync(databaseFile, cancellation), at);

        if (LiveOn(standing, read.Index, Core.Families.DipRule.Name) is not { } live)
        {
            return (null, "no live dip rule stands on the index");
        }

        var parameters = Core.Candidates.DipCandidate.Renamed(Core.Candidates.CandidateEvaluator.Read(live.Parameters));
        var evaluator = Core.Candidates.CandidateEvaluators.Find(live.Evaluator)!;

        if (LoopRegistrations.HooksOf(evaluator, parameters).Count > 0)
        {
            return (null, "its live rule stands at hooks the grid's walk reads none of");
        }

        progress("reading the dip's own sweep over the long history");

        var large = read.Index == global::EquityBrief.Worker.Indices.IndexFamilies.LargeIndex
            ? read.Inputs
            : await longHistory.ReadAsync(global::EquityBrief.Worker.Indices.IndexFamilies.LargeIndex, through, null, cancellation);
        var market = await LongSeriesAsync(longHistory, history, [Sweep.IndexSweepRunner.DipFund(read.Index), Core.Families.MarketCloses.Vix], through, cancellation);
        var dipRead = Sweep.IndexSweepRunner.DipRead.Of(read, large, market).LeavingOutRefused();
        var (setting, levels) = dipRead.SettingOf(parameters);

        return (new LongDip(dipRead, setting, levels, "the dip rule at " + Dips.DipRules.Short(((Core.Candidates.DipCandidate)evaluator).SettingOf(parameters), read.Index)), null);
    }

    // The named market series over the long history: the long pull's closes, then the standing pull's after its last.
    public static async Task<IReadOnlyList<Sweep.SweepMarketSeries>> LongSeriesAsync(History.LongHistoryReader longHistory, Sweep.SweepHistory history, IReadOnlyList<string> named, DateOnly through, CancellationToken cancellation = default)
    {
        var longs = await longHistory.SeriesOfAsync(named, through, cancellation);
        var standing = await history.SeriesOfAsync(named, through, cancellation);
        var joined = new List<Sweep.SweepMarketSeries>();

        foreach (var series in named)
        {
            var older = longs.FirstOrDefault(one => one.Series == series);
            var newer = standing.FirstOrDefault(one => one.Series == series);

            if (older is null || older.Closes.Count == 0)
            {
                if (newer is not null)
                {
                    joined.Add(newer);
                }

                continue;
            }

            var last = older.Closes[^1].Session;

            joined.Add(older with { Closes = [.. older.Closes, .. (newer?.Closes ?? []).Where(one => one.Session > last)] });
        }

        return joined;
    }

    // A long read of the S&P 400 or 600 with each member's quarters as the running rules read them, its filings' first and the
    // pull's where no filing states one, and the first session its profit check is read from, the first of the first year 90 in
    // every 100 members read it; the years before it are read on the floors alone. The S&P 500's rules read no profit gate and
    // its read is handed back as it was.
    // see: The profit check over the long history reads the long facts from the first year they cover 90 in every 100 members, the years before it unchecked
    // see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest
    public static async Task<(LoopRead Read, History.LongIncome? Income)> WithIncomeAsync(LoopRead read, History.LongHistoryReader reader, CancellationToken cancellation = default)
    {
        if (read.Index == global::EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)
        {
            return (read, null);
        }

        var income = await reader.IncomeAsync(read.Inputs.Names, read.Calendar, cancellation);
        var merged = new Dictionary<string, IReadOnlyList<Core.Readings.FiledIncome>>(StringComparer.Ordinal);

        foreach (var ticker in read.Income.Keys.Concat(income.Income.Keys).Distinct(StringComparer.Ordinal))
        {
            merged[ticker] = Core.History.LongProfit.AsRead(income.Income.GetValueOrDefault(ticker) ?? [], read.Income.GetValueOrDefault(ticker) ?? []);
        }

        return (read with { Income = merged, ProfitFrom = income.FirstChecked is { } year ? new DateOnly(year, 1, 1) : null }, income);
    }

    // The words a long run says of its profit check: the year it is read from with the share of members reading it then,
    // or that no year is covered.
    public static string ProfitWords(string index, History.LongIncome? income) =>
        income is null
            ? $"the {Cards.DecisionCards.NameOf(index)}'s rules read no profit gate"
            : income.FirstChecked is { } year && income.Years.FirstOrDefault(one => one.Year == year) is var first
                ? FormattableString.Invariant($"the profit check on the {Cards.DecisionCards.NameOf(index)} read off the SEC's facts from {year}, when {first.Read} of {first.Members} members read it, and the years before {year} read on the floors alone, unchecked")
                : $"the profit check on the {Cards.DecisionCards.NameOf(index)} read in no year, no year's members reading it 90 in every 100, so every year reads the floors alone, unchecked";

    // From the 23.8 correction a long read with its index's own fund laid against its calendar from the long pull, the
    // second line every result over the long history reads beside its benchmark.
    // see: Every result over the long history is judged against the benchmark as ruled, with its index's own fund held over the same sessions as a second line
    public static async Task<LoopRead> WithFundAsync(LoopRead read, History.LongHistoryReader reader, DateOnly through, CancellationToken cancellation = default)
    {
        if (FundLine.FundOf(read.Index) is not { } fund)
        {
            return read;
        }

        var series = await reader.SeriesOfAsync([fund], through, cancellation);

        return series.Count == 0 ? read : read with { Fund = FundLine.Aligned(read.Calendar, series[0].Closes) };
    }

    // A long read with each company sized over all its years: every split before the pull's first and since its last, and the
    // counts and companies the nights have stored since the pull.
    // see: A company's value on a session is the newest share count filed before it times the session's close, the two on one basis by every plain split between the count's day and the session
    public static async Task<LoopRead> WithSizesAsync(LoopRead read, History.LongHistoryReader reader, DateOnly through, CancellationToken cancellation = default) =>
        read with { Companies = await reader.SizesAsync(read.Companies, read.Index, through, cancellation) };

    // A long run going on from an earlier run of its month: that run, and the families it did not reach, which alone are
    // walked, every line it judged carried into the new run.
    // see: A long test run again for its month goes on from the families its index's newest run did not reach and carries every verdict that run judged
    public sealed record LongResume(string RunId, IReadOnlyCollection<string> Families);

    // From the 2026-12-07 correction each index's newest long run of the month, the one the pooled step and the pages read,
    // and each family it holds a line not reached of, none where it reached every line.
    const string LongRunsOfTheMonth = @"
        SELECT r.index_code, r.run_id, f.family
        FROM (SELECT index_code, run_id, MAX(rowid) FROM loop_rule WHERE month = $month AND history = 'long' GROUP BY index_code) r
        LEFT JOIN (SELECT DISTINCT run_id, family FROM loop_rule WHERE why = $why) f ON f.run_id = r.run_id;";

    // From the 24.19 correction of 2026-11-27 each index's families the newest long test before the month did not reach,
    // which the month's walks first; from the 2026-12-07 correction read off each index's newest run of that month alone.
    const string NotReachedBefore = @"
        SELECT DISTINCT index_code, family FROM loop_rule
        WHERE why = $why AND run_id IN (
            SELECT run_id FROM (
                SELECT run_id, MAX(rowid) FROM loop_rule
                WHERE history = 'long' AND month = (SELECT MAX(month) FROM loop_rule WHERE history = 'long' AND month < $month)
                GROUP BY index_code));";

    // Each line each index's newest long run of the month holds as not reached, in the order written.
    const string NotReachedOfTheMonth = @"
        SELECT index_code, family, rule FROM loop_rule
        WHERE why = $why AND run_id IN (
            SELECT run_id FROM (SELECT run_id, MAX(rowid) FROM loop_rule WHERE month = $month AND history = 'long' GROUP BY index_code))
        ORDER BY rowid;";

    // The monthly run's last step: from the 24.19 correction of 2026-11-27 its cap, the stated one or one handed in, read
    // before each family of each index, the indices taken smallest first after any holding a line the month before did not
    // reach, every verdict judged before the cap written and each line after it written by name with why.
    // see: The long test reads its cap before each family and keeps every verdict judged before it, each line it did not reach named and walked first the month after
    public async Task<(bool Held, string Words)> LongMonthAsync(string month, CancellationToken cancellation = default, TimeSpan? cap = null)
    {
        var limit = cap ?? LongTest.Cap;
        var started = clock.UtcNow;
        var held = new HashSet<string>(StringComparer.Ordinal);
        var resumed = new Dictionary<string, LongResume>(StringComparer.Ordinal);
        var before = new List<(string Index, string Family)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            // From the 2026-12-07 correction an index is held only where its newest long run of the month reached every line;
            // one whose newest run holds a line not reached goes on from that run's families not reached.
            // see: A long test run again for its month goes on from the families its index's newest run did not reach and carries every verdict that run judged
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = LongRunsOfTheMonth;
                command.Parameters.AddWithValue("$month", month);
                command.Parameters.AddWithValue("$why", RuleTests.NotReached);

                await using var reader = await command.ExecuteReaderAsync(cancellation);
                var newest = new Dictionary<string, (string RunId, List<string> Families)>(StringComparer.Ordinal);

                while (await reader.ReadAsync(cancellation))
                {
                    var index = reader.GetString(0);

                    if (!newest.TryGetValue(index, out var run))
                    {
                        newest[index] = run = (reader.GetString(1), []);
                    }

                    if (!reader.IsDBNull(2))
                    {
                        run.Families.Add(reader.GetString(2));
                    }
                }

                foreach (var (index, run) in newest)
                {
                    if (run.Families.Count == 0)
                    {
                        held.Add(index);
                    }
                    else
                    {
                        resumed[index] = new LongResume(run.RunId, run.Families);
                    }
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = NotReachedBefore;
                command.Parameters.AddWithValue("$month", month);
                command.Parameters.AddWithValue("$why", RuleTests.NotReached);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    before.Add((reader.GetString(0), reader.GetString(1)));
                }
            }
        }

        var said = new List<string>();

        foreach (var index in LongTest.IndexOrder(before))
        {
            if (held.Contains(index))
            {
                said.Add($"the {Cards.DecisionCards.NameOf(index)}'s held already");

                continue;
            }

            var elapsed = clock.UtcNow - started;
            var draws = LongTest.DrawsAt(elapsed, limit);
            var at = clock.UtcNow;
            string[] first = [.. before.Where(one => one.Index == index).Select(one => one.Family)];
            var resume = resumed.GetValueOrDefault(index);

            if (await RulesAsync(index, month, cancellation, longRun: true, draws: draws, deadline: started + limit, first: first, resume: resume) != 0)
            {
                return (false, $"the long test on the {Cards.DecisionCards.NameOf(index)} did not finish its run");
            }

            said.Add(FormattableString.Invariant($"the {Cards.DecisionCards.NameOf(index)}'s {(resume is null ? string.Empty : $"{resume.Families.Count} family(ies) not reached, going on from {resume.RunId}, ")}in {(clock.UtcNow - at).TotalMinutes:0} min at {draws:N0} sign vectors"));
        }

        var spent = clock.UtcNow - started;
        var unreached = new List<string>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using var command = connection.CreateCommand();
            command.CommandText = NotReachedOfTheMonth;
            command.Parameters.AddWithValue("$month", month);
            command.Parameters.AddWithValue("$why", RuleTests.NotReached);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                unreached.Add($"the {Cards.DecisionCards.NameOf(reader.GetString(0))}'s {reader.GetString(1)} {reader.GetString(2)}");
            }
        }

        // A month holding a line not reached, on its first try or a later one, sums no verdict across the three.
        if (unreached.Count > 0)
        {
            return (false, FormattableString.Invariant($"the long test reached its cap of {limit.TotalMinutes:0} min in {spent.TotalMinutes:0} min with {unreached.Count} line(s) not reached, each written by name, gone on from where the month's run is started again and walked first at the next monthly run, and sums no verdict across the three: {string.Join(", ", unreached)}; {string.Join("; ", said)}"));
        }

        var (pooled, words) = await new PooledTest(clock, databaseFile, dataRoot, output, pause).RunAsync(month, cancellation: cancellation, history: LongTest.Long);

        return (pooled, FormattableString.Invariant($"the long test in {(clock.UtcNow - started).TotalMinutes:0} min: {string.Join("; ", said)}; across the three, {words}"));
    }
}
