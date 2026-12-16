using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Research;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Loop;

// How each card's plan tends to end, by code with no model and no request: for each card a night stored with a buy and a stop,
// its plan put in the stock's typical daily moves that night, the past setups the reviewer matches as most like the pick walked
// under that plan scaled to each case's own typical move, and the tally written once. It runs straight after the reviewer in
// the off-peak run, over each index-night of the newest sessions whose cards hold no odds yet. A card that can hold none is
// named with its reason on the night's own run row, and a night whose row names one is not worked again for it.
// see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
// see: A card whose book sells at its reshuffle holds no odds and says so, and a card missing its time limit is reported
public sealed class PlanOddsDesk(
    IClock clock,
    string databaseFile,
    string dataRoot,
    TextWriter output,
    Func<TimeSpan, CancellationToken, Task>? pause = null,
    Func<string, CancellationToken, Task<PlanPointTest.Walker>>? walkerOf = null) : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.DecisionCard, Touch.Read),
            new StoreTouch(Store.SessionReading, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read),
            new StoreTouch(Store.LoopModel, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.PlanOdds, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "plan-odds";

    // The newest nights of cards the step works odds for, so a card still drawn as a waiting order holds its odds.
    public const int BackNights = 21;

    static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

    const string Cards = @"
        SELECT family, ticker, entry, stop, target, cap, plan FROM decision_card
        WHERE index_code = $index AND session_date = $night AND entry IS NOT NULL AND (stop IS NOT NULL OR plan IS NOT NULL)
        ORDER BY family, place, ticker;";

    const string NightReadings = "SELECT ticker, readings FROM session_reading WHERE index_code = $index AND session_date = $night;";

    const string PendingNights = @"
        SELECT DISTINCT card.index_code, card.session_date FROM decision_card AS card
        WHERE card.entry IS NOT NULL AND (card.stop IS NOT NULL OR card.plan IS NOT NULL)
          AND card.session_date >= (SELECT MIN(night) FROM (SELECT DISTINCT session_date AS night FROM decision_card ORDER BY night DESC LIMIT $back))
          AND (NOT EXISTS (SELECT 1 FROM plan_odds AS held WHERE held.index_code = card.index_code AND held.session_date = card.session_date)
               OR (card.family = $timed_family AND card.stop IS NOT NULL AND card.cap IS NULL
                   AND NOT EXISTS (SELECT 1 FROM plan_odds AS held WHERE held.index_code = card.index_code AND held.session_date = card.session_date
                                     AND held.family = card.family AND held.ticker = card.ticker)))
        ORDER BY card.session_date, card.index_code;";

    // The night's own rows naming a card that holds no odds, by their run ids, which carry the index and the night.
    const string Named = "SELECT run_id FROM run_log WHERE stage = $stage AND instr(detail, $words) > 0;";

    // The words every reason for holding no odds is named with on the run log.
    public const string HoldNone = "hold no odds";

    const string Written = "SELECT family, ticker FROM plan_odds WHERE index_code = $index AND session_date = $night AND pass = $pass;";

    // Every index-night of the newest nights whose odds were worked once from stored readings shorter than the list and not
    // again, oldest first.
    const string ShortNights = @"
        SELECT DISTINCT held.index_code, held.session_date FROM plan_odds AS held
        WHERE held.pass = 1
          AND held.session_date >= (SELECT MIN(night) FROM (SELECT DISTINCT session_date AS night FROM decision_card ORDER BY night DESC LIMIT $back))
          AND NOT EXISTS (SELECT 1 FROM plan_odds AS again WHERE again.index_code = held.index_code AND again.session_date = held.session_date AND again.pass = 2)
          AND EXISTS (SELECT 1 FROM session_reading AS night WHERE night.index_code = held.index_code AND night.session_date = held.session_date AND json_array_length(night.readings) < $listed)
        ORDER BY held.session_date, held.index_code;";

    // The pass a night's cards are worked again under.
    public const int Again = 2;

    const string Insert = @"
        INSERT INTO plan_odds (session_date, index_code, family, ticker, pass, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, end_median, end_low, end_high, run_id, written_at)
        VALUES ($night, $index, $family, $ticker, $pass, $typical, $stop_moves, $take_moves, $sessions, $cases, $took, $timed, $stopped, $mean, $end_median, $end_low, $end_high, $run, $at);";

    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows, 0, 0, '0', $detail);";

    // One card's plan in the stock's typical daily moves that night, how its past setups ended under it and where they ended at
    // its time limit with no stop and no take-profit.
    public sealed record Row(string Family, string Ticker, double Typical, double StopMoves, double? TakeMoves, int Sessions, PastOdds Odds, (double Median, double Low, double High)? Ends = null);

    static string RunOf(string index, DateOnly night) => FormattableString.Invariant($"{Stage}-{index}-{night:yyyyMMdd}-");

    // Every index-night of the newest nights whose cards hold no odds yet and whose run row names no card that can hold none,
    // oldest first; without the word each is printed and nothing written.
    public async Task<int> PendingAsync(bool word, CancellationToken cancellation = default)
    {
        var pending = new List<(string Index, DateOnly Night)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = PendingNights;
            command.Parameters.AddWithValue("$back", BackNights);
            command.Parameters.AddWithValue("$timed_family", EquityBrief.Core.Families.ImprovingRule.Name);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                pending.Add((reader.GetString(0), Day(reader.GetString(1))));
            }

            await using var naming = connection.CreateCommand();

            naming.CommandText = Named;
            naming.Parameters.AddWithValue("$stage", Stage);
            naming.Parameters.AddWithValue("$words", HoldNone);

            await using var rows = await naming.ExecuteReaderAsync(cancellation);
            var named = new List<string>();

            while (await rows.ReadAsync(cancellation))
            {
                named.Add(rows.GetString(0));
            }

            pending.RemoveAll(one => named.Any(run => run.StartsWith(RunOf(one.Index, one.Night), StringComparison.Ordinal)));
        }

        output.WriteLine(FormattableString.Invariant($"{Stage}: {pending.Count} index-night(s) of cards holding no odds"));

        foreach (var (index, night) in pending)
        {
            if (await RunAsync(index, night, word, cancellation) != 0)
            {
                return 2;
            }
        }

        return 0;
    }

    // Every index-night of the newest nights worked once from stored readings shorter than the list, worked again as the
    // second pass beside the first, oldest first; without the word each is printed and nothing written.
    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
    public async Task<int> ReworkAsync(bool word, CancellationToken cancellation = default)
    {
        var pending = new List<(string Index, DateOnly Night)>();

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);
            await using var command = connection.CreateCommand();

            command.CommandText = ShortNights;
            command.Parameters.AddWithValue("$back", BackNights);
            command.Parameters.AddWithValue("$listed", LedgerReadings.Count);

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                pending.Add((reader.GetString(0), Day(reader.GetString(1))));
            }
        }

        output.WriteLine(FormattableString.Invariant($"{Stage}: {pending.Count} index-night(s) of cards worked from readings shorter than the list"));

        foreach (var (index, night) in pending)
        {
            if (await RunAsync(index, night, word, cancellation, Again) != 0)
            {
                return 2;
            }
        }

        return 0;
    }

    // One index-night's cards: each card's plan in typical moves, its past setups walked under it and the tally, written once
    // a pass with the word.
    public async Task<int> RunAsync(string index, DateOnly night, bool word, CancellationToken cancellation = default, int pass = 1)
    {
        if (NightLock.Holder(dataRoot) is { } holder)
        {
            output.WriteLine($"{Stage}: the night holds the store ({holder}); run it once the night has finished");

            return 2;
        }

        var started = clock.UtcNow;
        var runId = RunOf(index, night) + started.UtcDateTime.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cards = new List<(string Family, string Ticker, decimal Close, decimal? Stop, decimal? Target, int? Cap, string? Plan)>();
        var readings = new Dictionary<string, double?[]>(StringComparer.Ordinal);
        var rows = new List<Row>();
        var written = new HashSet<(string Family, string Ticker)>();
        var unplaced = new List<string>();
        (string Family, string Ticker, decimal Close, decimal? Stop, decimal? Target, int? Cap, string? Plan)[] timed = [];

        await using (var connection = new SqliteConnection(StoreConnection.For(databaseFile)))
        {
            await connection.OpenAsync(cancellation);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = Cards;
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$night", day);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    cards.Add((
                        reader.GetString(0),
                        reader.GetString(1),
                        Price(reader.GetString(2)),
                        reader.IsDBNull(3) ? null : Price(reader.GetString(3)),
                        reader.IsDBNull(4) ? null : Price(reader.GetString(4)),
                        reader.IsDBNull(5) ? null : reader.GetInt32(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6)));
                }
            }

            // A card naming no time limit is read over the most sessions its index's live rule holds, off that rule's registration.
            // see: The Fundamentals card reads its plan over the rule's most sessions held, for the card alone
            var register = (await PlanTrades.RegisterRowsAsync(connection, null, cancellation))
                .Select(row => new CandidateRow(row.Id, row.Candidate, row.Evaluator, row.Event, row.Retires, row.RegisteredAt, row.Parameters, row.Evidence, row.EvaluatorVersion))
                .ToArray();

            timed = [.. cards.Where(card => PlanOdds.TimeLimitOf(card.Plan, card.Cap, RuleRegister.CardTimeLimit(card.Family, index, night, register)) is not null)];
            output.WriteLine(FormattableString.Invariant($"{Stage}: the {DecisionCards.NameOf(index)}'s night of {day}: {cards.Count} card(s) with a buy and a stop, {timed.Length} with a time limit"));

            if (!word || cards.Count == 0)
            {
                if (!word)
                {
                    output.WriteLine($"{Stage}: nothing written; odds over the store are written on the operator's word alone, given with '--word'");
                }

                return 0;
            }

            var marked = await Ledger.UnreliableMarkRows.ReadAsync(connection, cancellation);

            // A card already holding its odds is never walked again, so a night worked before works only a card it could not.
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = Written;
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$night", day);
                command.Parameters.AddWithValue("$pass", pass);

                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    written.Add((reader.GetString(0), reader.GetString(1)));
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = NightReadings;
                command.Parameters.AddWithValue("$index", index);
                command.Parameters.AddWithValue("$night", day);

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

            var asked = timed.Where(card => !written.Contains((card.Family, card.Ticker))).ToArray();
            var walker = asked.Length == 0 ? null : await (walkerOf ?? (async (code, token) => (await PlanPointTest.WalkerAsync(databaseFile, code, _ => { }, token)).Walker))(index, cancellation);

            foreach (var family in walker is null ? [] : asked.Select(one => one.Family).Distinct(StringComparer.Ordinal))
            {
                var model = await StoredRidge.NewestAsync(connection, null, index, family, cancellation);
                var matched = model is null ? [] : SimilarSetups.Readings(model);
                var cases = model is null ? [] : await ReviewerDesk.CasesAsync(connection, index, family, night, cancellation);

                foreach (var card in asked.Where(one => one.Family == family))
                {
                    if (PlanOdds.PlanOf(card.Plan, card.Close, card.Stop, card.Target, card.Cap, walker!.TypicalOn(card.Ticker, night), RuleRegister.CardTimeLimit(family, index, night, register)) is not { Typical: { } typical } plan
                        || PlanOdds.MovesOf(plan.Buy, plan.Stop, plan.Take, typical) is not { } moves)
                    {
                        unplaced.Add($"{family} {card.Ticker}");

                        continue;
                    }

                    var like = readings.TryGetValue(card.Ticker, out var held) ? Reviewer.MostLike(cases, night, card.Ticker, held, matched) : [];
                    var walked = like.Select(one => walker.CardCase(one.Ticker, one.Session, moves.Stop, moves.Take, plan.Cap)).OfType<(string End, double Result)>();

                    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
                    var ended = PlanOdds.PastEnds(like.Select(one => walker.CardEnd(one.Ticker, one.Session, plan.Cap)).OfType<double>());

                    rows.Add(new Row(family, card.Ticker, typical, moves.Stop, moves.Take, plan.Cap, PlanOdds.Tally(walked), ended));
                }
            }
        }

        using (var held = await DrainLock.AcquireAsync(dataRoot, () => (pause ?? Task.Delay)(Poll, cancellation), cancellation))
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await using var transaction = connection.BeginTransaction();
            var at = Instant(clock.UtcNow);

            foreach (var row in rows)
            {
                await using var insert = connection.CreateCommand();

                insert.Transaction = transaction;
                insert.CommandText = Insert;
                insert.Parameters.AddWithValue("$night", day);
                insert.Parameters.AddWithValue("$index", index);
                insert.Parameters.AddWithValue("$family", row.Family);
                insert.Parameters.AddWithValue("$ticker", row.Ticker);
                insert.Parameters.AddWithValue("$pass", pass);
                insert.Parameters.AddWithValue("$typical", row.Typical);
                insert.Parameters.AddWithValue("$stop_moves", row.StopMoves);
                insert.Parameters.AddWithValue("$take_moves", (object?)row.TakeMoves ?? DBNull.Value);
                insert.Parameters.AddWithValue("$sessions", row.Sessions);
                insert.Parameters.AddWithValue("$cases", row.Odds.Cases);
                insert.Parameters.AddWithValue("$took", row.Odds.Took);
                insert.Parameters.AddWithValue("$timed", row.Odds.Timed);
                insert.Parameters.AddWithValue("$stopped", row.Odds.Stopped);
                insert.Parameters.AddWithValue("$mean", (object?)row.Odds.Mean ?? DBNull.Value);
                insert.Parameters.AddWithValue("$end_median", (object?)row.Ends?.Median ?? DBNull.Value);
                insert.Parameters.AddWithValue("$end_low", (object?)row.Ends?.Low ?? DBNull.Value);
                insert.Parameters.AddWithValue("$end_high", (object?)row.Ends?.High ?? DBNull.Value);
                insert.Parameters.AddWithValue("$run", runId);
                insert.Parameters.AddWithValue("$at", at);
                await insert.ExecuteNonQueryAsync(cancellation);
            }

            var detail = FormattableString.Invariant($"{rows.Count} card(s), {rows.Count(one => one.Odds.Cases >= PlanOdds.Fewest)} with {PlanOdds.Fewest} or more past setups walked{(pass == Again ? ", worked again" : string.Empty)}")
                + string.Concat(NamesOf(cards.Except(timed).Select(card => (card.Family, card.Ticker)), unplaced).Select(said => "; " + said));

            await using (var log = connection.CreateCommand())
            {
                log.Transaction = transaction;
                log.CommandText = AppendRun;
                log.Parameters.AddWithValue("$run_id", runId);
                log.Parameters.AddWithValue("$stage", Stage);
                log.Parameters.AddWithValue("$started_at", Instant(started));
                log.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
                log.Parameters.AddWithValue("$outcome", unplaced.Count > 0 || cards.Except(timed).Any(card => !PlanOdds.SellsWithNoTimeLimit(card.Family)) ? "partial" : "ok");
                log.Parameters.AddWithValue("$rows", rows.Count);
                log.Parameters.AddWithValue("$detail", detail);
                await log.ExecuteNonQueryAsync(cancellation);
            }

            await transaction.CommitAsync(cancellation);
            output.WriteLine($"{Stage}: {detail}");
        }

        return 0;
    }

    // Why each card left with no odds holds none: its setup's own rule selling it with no time limit, counted; and by name a card that should have a time limit
    // and stores none, and one whose plan sets no distance, each a fault in how the card was made.
    static IEnumerable<string> NamesOf(IEnumerable<(string Family, string Ticker)> untimed, IReadOnlyList<string> unplaced)
    {
        var ones = untimed.ToArray();
        var books = ones.Count(one => PlanOdds.SellsWithNoTimeLimit(one.Family));
        var missing = ones.Where(one => !PlanOdds.SellsWithNoTimeLimit(one.Family)).Select(one => $"{one.Family} {one.Ticker}").ToArray();

        if (books > 0)
        {
            yield return FormattableString.Invariant($"{books} {HoldNone}, having no time limit because their setup's own rule sells them");
        }

        if (missing.Length > 0)
        {
            yield return FormattableString.Invariant($"{missing.Length} {HoldNone} and should, their time limit missing: {string.Join(", ", missing)}");
        }

        if (unplaced.Count > 0)
        {
            yield return FormattableString.Invariant($"{unplaced.Count} {HoldNone} and should, no typical daily move or no stop under the buy stored: {string.Join(", ", unplaced)}");
        }
    }

    static decimal Price(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);

    static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
