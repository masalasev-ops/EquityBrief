using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// From 24.36 the reviewer's desk, by code with no model and no request: for each pick a family listed on an index on a
// night, what history expected of it, the family's settled setups on the index from the long ledger to 2018 and the standing
// ledger from 2019 that had closed before the night matched on the readings the family's newest learned score weighs most,
// as the cards match; and the same for a seeded draw of the night's members under the same family's plan, so the family reads
// as better or worse than random by history. Each is written once, the pick's or member's own stock left out of its match.
// see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
public sealed class ReviewerDesk(IClock clock, string databaseFile, string dataRoot, TextWriter output, Func<TimeSpan, CancellationToken, Task>? pause = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.IndexFamilyPick, Touch.Read),
            new StoreTouch(Store.DipPick, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.LoopModel, Touch.Read),
            new StoreTouch(Store.QualityHolding, Touch.Read),
            new StoreTouch(Store.ImprovingTrade, Touch.Read),
            new StoreTouch(Store.Survivor, Touch.Read),
            new StoreTouch(Store.SurvivorPick, Touch.Read),
            .. Judge.PickerReview.Reads,
            new StoreTouch(Store.Review, Touch.Read | Touch.Insert),
            new StoreTouch(Store.PickerDraw, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Verb = "review";

    public const string Pick = "pick";

    public const string Random = "random";

    static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

    const string LargePicks = "SELECT ticker, family FROM family_pick WHERE session_date = $night AND state = 'listed' ORDER BY place, ticker;";

    const string IndexPicks = "SELECT ticker, family FROM index_family_pick WHERE index_code = $index AND session_date = $night AND state = 'listed' ORDER BY place, ticker;";

    const string DipPicks = "SELECT ticker, 'dip' FROM dip_pick WHERE index_code = $index AND session_date = $night AND state = 'listed' ORDER BY place, ticker;";

    // A book's holdings chosen on the night: Quality's at its reshuffle and the Fundamentals family's at a filing, whichever
    // rule chose them.
    const string BookPicks = $@"
        SELECT DISTINCT ticker, '{QualityRule.Name}' FROM quality_holding WHERE index_code = $index AND chosen_on = $night
        UNION SELECT DISTINCT ticker, '{ImprovingRule.Name}' FROM improving_trade WHERE index_code = $index AND chosen_on = $night
        ORDER BY 2, 1;";

    // Each queued survivor's picks on the night, with its line and the cut points it is walked by.
    const string SurvivorPicks = @"
        SELECT p.survivor_id, s.family, s.line, s.cuts, p.ticker
        FROM survivor_pick p JOIN survivor s ON s.id = p.survivor_id
        WHERE s.index_code = $index AND p.session_date = $night
        ORDER BY p.survivor_id, p.ticker;";

    const string NightReadings = "SELECT ticker, readings FROM session_reading WHERE index_code = $index AND session_date = $night;";

    const string Held = "SELECT DISTINCT family FROM review WHERE night = $night AND index_code = $index AND pass = $pass;";

    // The first night the pending review reads a book's holdings and a survivor's picks on, the night after they joined it;
    // an earlier night is reviewed by hand with '--from'.
    public static DateOnly BooksAndSurvivorsFrom { get; } = new(2026, 12, 1);

    // Every index-night reviewed once from stored readings shorter than the list and not again, oldest first.
    const string ShortNights = @"
        SELECT DISTINCT held.index_code, held.night FROM review AS held
        WHERE held.pass = 1
          AND NOT EXISTS (SELECT 1 FROM review AS again WHERE again.index_code = held.index_code AND again.night = held.night AND again.pass = 2)
          AND EXISTS (SELECT 1 FROM session_reading AS stored WHERE stored.index_code = held.index_code AND stored.session_date = held.night AND json_array_length(stored.readings) < $listed)
        ORDER BY held.night, held.index_code;";

    // Every index-night holding a listed pick whose family no review row holds, and from the night given a book's holding or
    // a survivor's pick whose book or survivor none holds, oldest first; a pick of a strategy stopped waits for none.
    const string PendingNights = $@"
        SELECT DISTINCT listed.index_code, listed.night FROM (
            SELECT 'GSPC' AS index_code, session_date AS night, family FROM family_pick WHERE state = 'listed'
            UNION SELECT index_code, session_date, family FROM index_family_pick WHERE state = 'listed'
            UNION SELECT index_code, session_date, 'dip' FROM dip_pick WHERE state = 'listed'
            UNION SELECT index_code, chosen_on, '{QualityRule.Name}' FROM quality_holding WHERE chosen_on >= $from
            UNION SELECT index_code, chosen_on, '{ImprovingRule.Name}' FROM improving_trade WHERE chosen_on >= $from
            UNION SELECT s.index_code, p.session_date, 'the ' || s.family || ' survivor ' || s.id
                FROM survivor_pick p JOIN survivor s ON s.id = p.survivor_id WHERE p.session_date >= $from) AS listed
        WHERE listed.family NOT IN (SELECT value FROM json_each($stopped))
          AND NOT EXISTS (SELECT 1 FROM review AS held WHERE held.index_code = listed.index_code AND held.night = listed.night AND held.family = listed.family)
        ORDER BY listed.night, listed.index_code;";

    static string Cases(string table, bool standing) =>
        "SELECT ticker, session_date, ended_on, result, \"end\", target, edge, cost, "
        + string.Join(", ", LedgerReadings.All.Select(reading => reading.Column))
        + $" FROM {table} WHERE index_code = $index AND family = $family AND settled = 1 AND live_pass = 1 AND ended_on IS NOT NULL AND ended_on < $night{(standing ? " AND session_date >= $standing" : string.Empty)}";

    const int CasesFrom = 8;

    const string InsertReview = @"
        INSERT INTO review (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id)
        VALUES ($night, $index, $family, $kind, $ticker, $pass, $cases, $reached, $mean, $matched, $run);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, 'ok', $rows, 0, 0, '0', $detail);";

    // A family's settled setups on the index that closed before the night, from the long ledger to 2018 and the standing ledger
    // from 2019, each with its readings, its result after its stored cost and whether it reached its take-profit; or, read in
    // points a month, a book's past holdings, each its edge over the index's stocks over the hold a month and whether it beat
    // them.
    // see: A book's holdings are matched among its past holdings like a pick and judged in points a month against the index's stocks
    public static async Task<IReadOnlyList<ReviewCase>> CasesAsync(SqliteConnection connection, string index, string family, DateOnly night, CancellationToken cancellation = default, bool pointsAMonth = false)
    {
        var cases = new List<ReviewCase>();

        foreach (var standing in new[] { false, true })
        {
            await using var command = connection.CreateCommand();

            command.CommandText = Cases(standing ? "setup" : "long_setup", standing);
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$standing", Core.History.LongLedger.StandingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                double? result = reader.IsDBNull(3) ? null : reader.GetDouble(3);
                double? cost = reader.IsDBNull(7) ? null : reader.GetDouble(7);
                var form = SetupChance.FormOf(LikeSetups.IsBook(family), !reader.IsDBNull(5));
                var readings = new double?[LedgerReadings.Count];

                for (var at = 0; at < readings.Length; at++)
                {
                    readings[at] = reader.IsDBNull(CasesFrom + at) ? null : reader.GetDouble(CasesFrom + at);
                }

                if (pointsAMonth)
                {
                    var (bought, sold) = (Day(reader.GetString(1)), Day(reader.GetString(2)));
                    double? edge = reader.IsDBNull(6) ? null : reader.GetDouble(6);

                    cases.Add(new ReviewCase(reader.GetString(0), bought, sold, readings, edge is { } over ? Reviewer.PointsAMonth(over, bought, sold) : null, edge is { } beat ? beat > 0 : null));

                    continue;
                }

                cases.Add(new ReviewCase(
                    reader.GetString(0),
                    Day(reader.GetString(1)),
                    Day(reader.GetString(2)),
                    readings,
                    result is { } made ? made - (cost ?? 0) : null,
                    SetupChance.WonOf(form, reader.IsDBNull(4) ? null : reader.GetString(4), result, reader.IsDBNull(6) ? null : reader.GetDouble(6))));
            }
        }

        return cases;
    }

    // A queued survivor's past cases: the setups its line keeps from both ledgers at its own cut points, each walked under its
    // own plan for its own time limit through the one tester's walk, kept where the walk filled and gave a result, each with
    // the readings the cards match on, the session it closed on and whether it reached its sale.
    // see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan
    public static async Task<IReadOnlyList<ReviewCase>> SurvivorCasesAsync(SqliteConnection connection, IdeaLine line, IReadOnlyDictionary<string, double[]> cuts, Func<PlanPointTest.FlaggedSetup, PlanPick?> walk, IReadOnlyList<DateOnly> calendar, CancellationToken cancellation = default)
    {
        string[] columns = [.. LedgerReadings.All.Select(reading => reading.Column)];
        var places = columns.Select((column, at) => (column, at)).ToDictionary(one => one.column, one => one.at, StringComparer.Ordinal);
        var read = IdeaTestRun.ReadingsOf(line);
        var rows = new List<(PlanPointTest.FlaggedSetup Flagged, IdeaSetup Setup, double?[] Readings)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = string.Join(" UNION ALL ", new[] { ("long_setup", string.Empty), ("setup", " AND session_date >= $standing") }.Select(table =>
                    $"SELECT family, ticker, session_date, entry, stop, target, trail, cap, company_value, {string.Join(", ", columns)} "
                    + $"FROM {table.Item1} WHERE index_code = $index AND family = $family{IdeaTestRun.KeptSql(line)}{table.Item2}"))
                + " ORDER BY session_date, ticker;";
            command.Parameters.AddWithValue("$index", line.Index);
            command.Parameters.AddWithValue("$family", line.Family);
            command.Parameters.AddWithValue("$standing", Core.History.LongLedger.StandingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                double? Price(int column) => reader.IsDBNull(column) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

                var readings = new double?[columns.Length];

                for (var at = 0; at < columns.Length; at++)
                {
                    readings[at] = reader.IsDBNull(9 + at) ? null : reader.GetDouble(9 + at);
                }

                var values = new Dictionary<string, double>(StringComparer.Ordinal);

                foreach (var reading in read)
                {
                    if (places.TryGetValue(reading, out var place) && readings[place] is { } value)
                    {
                        values[reading] = value;
                    }
                }

                if (line.Filter is not null)
                {
                    IdeaFilter.AddStopMoves(values, Price(3), Price(4));
                }

                var session = Day(reader.GetString(2));

                rows.Add((
                    new PlanPointTest.FlaggedSetup(reader.GetString(0), reader.GetString(1), session, Price(3) ?? 0, Price(4) ?? 0, Price(5), Price(6), reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetDouble(8)),
                    new IdeaSetup(reader.GetString(1), session, values),
                    readings));
            }
        }

        var kept = IdeaTester.Selected(line, rows.Select(row => row.Setup), cuts).ToHashSet();
        var chosen = rows.Where(row => kept.Contains(row.Setup)).ToArray();
        var cases = new ReviewCase?[chosen.Length];

        Parallel.For(0, chosen.Length, new ParallelOptions { CancellationToken = cancellation }, at =>
        {
            if (walk(chosen[at].Flagged with { Cap = line.Sessions }) is { Filled: true, Result: { } result } pick && pick.EndedOn >= 0 && pick.EndedOn < calendar.Count)
            {
                cases[at] = new ReviewCase(chosen[at].Setup.Ticker, chosen[at].Setup.Session, calendar[pick.EndedOn], chosen[at].Readings, result, pick.Hit);
            }
        });

        return [.. cases.OfType<ReviewCase>()];
    }

    // Last in the off-peak run, and by hand: every index-night holding a listed pick, or from the night given a book's holding
    // or a survivor's pick, that no review holds, an index at a time and each index's oldest first, so what an index's nights are
    // matched over is read from the store once; each reviewed as one night is; without the word each is printed and nothing
    // written. 0 where every one printed or wrote, 2 where one refused to start.
    public async Task<int> PendingAsync(bool word, CancellationToken cancellation = default, DateOnly? from = null)
    {
        var pending = new List<(string Index, DateOnly Night)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = PendingNights;
            command.Parameters.AddWithValue("$from", (from ?? BooksAndSurvivorsFrom).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$stopped", Core.Candidates.StoppedStrategies.NamesJson);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                pending.Add((reader.GetString(0), Day(reader.GetString(1))));
            }

            await reader.CloseAsync();

            // The picker's picks from the night they joined the review, or the night given.
            // see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
            pending = [.. pending.Union(await Judge.PickerReview.PendingAsync(connection, from ?? Judge.PickerReview.From, cancellation)).Distinct().OrderBy(one => Array.IndexOf([.. WalkForwardTester.Indices], one.Index)).ThenBy(one => one.Night)];
        }

        output.WriteLine(FormattableString.Invariant($"{Verb}: {pending.Count} index-night(s) holding a listed pick and no review"));

        foreach (var (index, night) in pending)
        {
            if (await RunAsync(index, night, word, cancellation) != 0)
            {
                return 2;
            }
        }

        walked = null;
        sessions.Drop();

        // Then how each card's plan tends to end, over the same past setups.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        return await new PlanOddsDesk(clock, databaseFile, dataRoot, output, pause).PendingAsync(word, cancellation);
    }

    // Every index-night reviewed once from stored readings shorter than the list, reviewed again as the second pass beside the
    // first, oldest first, and then the cards' odds of the newest nights worked again the same way; without the word each is
    // printed and nothing written.
    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
    public async Task<int> ReworkAsync(bool word, CancellationToken cancellation = default)
    {
        var pending = new List<(string Index, DateOnly Night)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = ShortNights;
            command.Parameters.AddWithValue("$listed", LedgerReadings.Count);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                pending.Add((reader.GetString(0), Day(reader.GetString(1))));
            }
        }

        output.WriteLine(FormattableString.Invariant($"{Verb}: {pending.Count} index-night(s) reviewed from readings shorter than the list"));

        foreach (var (index, night) in pending)
        {
            if (await RunAsync(index, night, word, cancellation, PlanOddsDesk.Again) != 0)
            {
                return 2;
            }
        }

        return await new PlanOddsDesk(clock, databaseFile, dataRoot, output, pause).ReworkAsync(word, cancellation);
    }

    // The newest index's walk, and beside it its stocks on every session, each read from the store once and kept for that index's
    // other nights.
    (string Index, PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar)? walked;

    readonly Judge.PickerReview.Sessions sessions = new(databaseFile, line => output.WriteLine($"{Verb}: {line}"));

    async Task<(PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar)> WalkingAsync(string index, CancellationToken cancellation)
    {
        if (walked?.Index != index)
        {
            walked = null;

            var (walker, _, calendar) = await PlanPointTest.WalkerAsync(databaseFile, index, output.WriteLine, cancellation);

            walked = (index, walker, calendar);
        }

        return (walked.Value.Walker, walked.Value.Calendar);
    }

    // The night's reviews on an index: without the word, its picks by family and the members a draw would take printed and
    // nothing written; with it, each pick's expectation and each drawn member's written once a pass. 0 where it printed or
    // wrote, 2 where it refused to start.
    public async Task<int> RunAsync(string index, DateOnly night, bool word, CancellationToken cancellation = default, int pass = 1)
    {
        if (!WalkForwardTester.Indices.Contains(index, StringComparer.Ordinal))
        {
            output.WriteLine($"{Verb}: name an index with '--index', GSPC, MID or SML");

            return 2;
        }

        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{Verb}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        var started = clock.UtcNow;
        var runId = FormattableString.Invariant($"{Verb}-{index}-{night:yyyyMMdd}-{started.UtcDateTime:yyyyMMddTHHmmssZ}");
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var picks = new List<(string Ticker, string Family)>();
        var survivors = new List<(long Id, string Family, string Line, string Cuts, string Ticker)>();
        var reviewed = new HashSet<string>(StringComparer.Ordinal);
        var readings = new Dictionary<string, double?[]>(StringComparer.Ordinal);
        var rows = new List<(string Family, string Kind, string Ticker, Expectation? Expected, string Matched)>();
        var draws = new List<(string Index, DateOnly Night, IReadOnlyList<string> Members, int From)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = Held;
                command.Parameters.AddWithValue("$night", day);
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$pass", pass);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    reviewed.Add(reader.GetString(0));
                }
            }

            var dips = Core.Candidates.StoppedStrategies.Is(DipRule.Name) ? Array.Empty<string>() : [DipPicks];

            foreach (var sql in index == WalkForwardTester.LargeIndex ? new[] { LargePicks, BookPicks } : [IndexPicks, .. dips, BookPicks])
            {
                await using var command = connection.CreateCommand();

                command.CommandText = sql;
                command.Parameters.AddWithValue("$night", day);
                command.Parameters.AddWithValue("$index", index);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    picks.Add((reader.GetString(0), reader.GetString(1)));
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = SurvivorPicks;
                command.Parameters.AddWithValue("$night", day);
                command.Parameters.AddWithValue("$index", index);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    survivors.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
                }
            }

            // The picker's picks of the night on the index, each plan's reviewed once.
            // see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
            var picker = (await Judge.PickerReview.PicksAsync(connection, index, night, cancellation)).ToList();

            // A family, book, survivor or picker's plan a review of the night already holds is not written again, so a night
            // reviewed before its books or survivors were is reviewed for them alone.
            picks.RemoveAll(pick => reviewed.Contains(pick.Family));
            survivors.RemoveAll(pick => reviewed.Contains(SurvivorDesk.NameOf(pick.Family, (int)pick.Id)));
            picker.RemoveAll(pick => reviewed.Contains(Core.Judge.PickerReviewed.FamilyOf(pick.Hold, pick.Shape)));

            if (reviewed.Count > 0 && picks.Count == 0 && survivors.Count == 0 && picker.Count == 0)
            {
                output.WriteLine(FormattableString.Invariant($"{Verb}: the {DecisionCards.NameOf(index)}'s night of {day} is reviewed already; nothing written"));

                return 0;
            }

            var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = NightReadings;
                command.Parameters.AddWithValue("$night", day);
                command.Parameters.AddWithValue("$index", index);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    // A stock-session the check marked unreliable or excluded is skipped.
                    // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
                    // A row stored before readings joined the list is read as its first readings, the rest unknown.
                    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
                    if (!marked.Skips(reader.GetString(0), night)
                        && Reviewer.AsListed(System.Text.Json.JsonSerializer.Deserialize<double?[]>(reader.GetString(1)) ?? [], LedgerReadings.Count) is { } listed)
                    {
                        readings[reader.GetString(0)] = listed;
                    }
                }
            }

            output.WriteLine(FormattableString.Invariant($"{Verb}: the {DecisionCards.NameOf(index)}'s night of {day}: {picks.Count} pick(s) across {picks.Select(one => one.Family).Distinct().Count()} family(ies), {readings.Count} member(s) holding the night's readings{(survivors.Count == 0 ? string.Empty : $", {survivors.Count} queued survivor pick(s)")}{(picker.Count == 0 ? string.Empty : $", {picker.Count} pick(s) of the AI stock picker")}"));

            if (!word)
            {
                output.WriteLine($"{Verb}: nothing written; a review over the store is written on the operator's word alone, given with '--word'");

                return 0;
            }

            foreach (var family in picks.Select(one => one.Family).Distinct(StringComparer.Ordinal))
            {
                if (await StoredRidge.NewestAsync(connection, null, index, family, cancellation) is not { } model)
                {
                    rows.AddRange(picks.Where(one => one.Family == family).Select(one => (family, Pick, one.Ticker, (Expectation?)null, string.Empty)));

                    continue;
                }

                var matched = SimilarSetups.Readings(model);
                string[] columns = [.. matched.Select(reading => LedgerReadings.All[reading].Column)];
                var book = LikeSetups.IsBook(family);
                var cases = await CasesAsync(connection, index, family, night, cancellation, pointsAMonth: book);
                var form = SetupChance.FormOf(book, hasTarget: true);
                var named = string.Join(",", columns);

                Expectation? ExpectOf(string ticker) =>
                    readings.TryGetValue(ticker, out var held) ? Reviewer.Expect(cases, night, ticker, held, matched, columns, form) : null;

                rows.AddRange(picks.Where(one => one.Family == family).Select(one => (family, Pick, one.Ticker, ExpectOf(one.Ticker), named)));
                rows.AddRange(Reviewer.Draw(readings.Keys, index, night, family).Select(ticker => (family, Random, ticker, ExpectOf(ticker), named)));
            }

            // Each queued survivor's picks matched among the setups its own line keeps, walked under its own plan, on the
            // readings its setup's newest learned score weighs most, and the night's draw the same way; the index's walk read
            // once a night and only where a survivor picked.
            // see: A queued survivor's picks are matched among the setups its own line keeps, walked under its own plan
            (PlanPointTest.Walker Walker, IReadOnlyList<DateOnly> Calendar)? walking = null;

            foreach (var survivor in survivors.GroupBy(one => one.Id))
            {
                var (id, family, text, cuts) = (survivor.Key, survivor.First().Family, survivor.First().Line, survivor.First().Cuts);
                var name = SurvivorDesk.NameOf(family, (int)id);

                if (IdeaGrammar.Parse(text).Line is not { } line || await StoredRidge.NewestAsync(connection, null, index, family, cancellation) is not { } model)
                {
                    rows.AddRange(survivor.Select(one => (name, Pick, one.Ticker, (Expectation?)null, string.Empty)));

                    continue;
                }

                walking ??= await WalkingAsync(index, cancellation);

                var walker = walking.Value.Walker;
                var matched = SimilarSetups.Readings(model);
                string[] columns = [.. matched.Select(reading => LedgerReadings.All[reading].Column)];
                var combination = IdeaTestRun.CombinationOf(line);
                var cases = await SurvivorCasesAsync(
                    connection,
                    line,
                    System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double[]>>(cuts) ?? [],
                    flagged => walker.PicksUnder(flagged, [combination]) is { Length: > 0 } walked ? walked[0] : null,
                    walking.Value.Calendar,
                    cancellation);
                var named = string.Join(",", columns);

                Expectation? ExpectOf(string ticker) =>
                    readings.TryGetValue(ticker, out var held) ? Reviewer.Expect(cases, night, ticker, held, matched, columns, ChanceForm.Target) : null;

                rows.AddRange(survivor.Select(one => (name, Pick, one.Ticker, ExpectOf(one.Ticker), named)));
                rows.AddRange(Reviewer.Draw(readings.Keys, index, night, name).Select(ticker => (name, Random, ticker, ExpectOf(ticker), named)));
            }

            // The picker's picks matched among their own index's rows of the every-session table under each pick's own plan,
            // and the night's draw from the members the table holds the same way.
            if (picker.Count > 0)
            {
                rows.AddRange(await Judge.PickerReview.RowsAsync(connection, sessions, await WalkingAsync(index, cancellation), index, night, picker, draws, cancellation));
            }
        }

        using (var held = await DrainLock.AcquireAsync(dataRoot, () => (pause ?? Task.Delay)(Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = connection.BeginTransaction();

            foreach (var (family, kind, ticker, expected, matched) in rows)
            {
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = InsertReview;
                insert.Parameters.AddWithValue("$night", day);
                insert.Parameters.AddWithValue("$index", index);
                insert.Parameters.AddWithValue("$family", family);
                insert.Parameters.AddWithValue("$kind", kind);
                insert.Parameters.AddWithValue("$pass", pass);
                insert.Parameters.AddWithValue("$ticker", ticker);
                insert.Parameters.AddWithValue("$cases", (object?)expected?.Cases ?? DBNull.Value);
                insert.Parameters.AddWithValue("$reached", (object?)expected?.Reached ?? DBNull.Value);
                insert.Parameters.AddWithValue("$mean", (object?)expected?.Mean ?? DBNull.Value);
                insert.Parameters.AddWithValue("$matched", matched);
                insert.Parameters.AddWithValue("$run", runId);
                await insert.ExecuteNonQueryAsync(cancellation);
            }

            // The picker's draw of the night, stored once with its seed.
            // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
            foreach (var (drawnIndex, drawnNight, members, from) in draws)
            {
                await StoreDrawAsync(connection, transaction, drawnIndex, drawnNight, members, from, clock.UtcNow, cancellation);
            }

            var detail = string.Join("; ", rows.GroupBy(one => one.Family).Select(family => FormattableString.Invariant(
                $"{family.Key}: {family.Count(one => one.Kind == Pick)} pick(s), {family.Count(one => one.Kind == Pick && one.Expected is not null)} with a figure, the random draw's mean {(Reviewer.RandomMean(family.Where(one => one.Kind == Random).Select(one => one.Expected)) is { } mean ? Core.SignedFigure.Of(mean, "0.000") : "none")}")));

            await using (var log = connection.CreateCommand())
            {
                log.Transaction = transaction;
                log.CommandText = AppendRun;
                log.Parameters.AddWithValue("$run_id", runId);
                log.Parameters.AddWithValue("$stage", Verb);
                log.Parameters.AddWithValue("$started_at", Instant(started));
                log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
                log.Parameters.AddWithValue("$rows", rows.Count);
                log.Parameters.AddWithValue("$detail", detail.Length == 0 ? "no pick listed" : detail);
                await log.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
            output.WriteLine($"{Verb}: {(detail.Length == 0 ? "no pick listed" : detail)}");
        }

        return 0;
    }

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
    public static async Task StoreDrawAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, IReadOnlyList<string> members, int from, DateTimeOffset at, CancellationToken cancellation = default)
    {
        await using var insert = connection.CreateCommand();

        insert.Transaction = transaction;
        insert.CommandText = @"
            INSERT INTO picker_draw (index_code, session_date, seed, members, drawn_from, written_at)
            VALUES ($index, $night, $seed, $members, $from, $at);";
        insert.Parameters.AddWithValue("$index", index);
        insert.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        insert.Parameters.AddWithValue("$seed", Core.Judge.PickerReviewed.Seed(index, night));
        insert.Parameters.AddWithValue("$members", System.Text.Json.JsonSerializer.Serialize(members));
        insert.Parameters.AddWithValue("$from", from);
        insert.Parameters.AddWithValue("$at", Instant(at));
        await insert.ExecuteNonQueryAsync(cancellation);
    }
}
