using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Prices;
using EquityBrief.Data;

namespace EquityBrief.Api.Reading;

// One run of the AI stock picker as its page reads it: the night, its outcome and why, the members it screened and kept, and
// whether it was a replayed night's.
public sealed record JudgeRunRow(string RunId, DateOnly Session, string Outcome, string Why, int Screened, int Kept, bool Replayed)
{
    // The prompt version of the pin it ran under, none where it ran under no pin.
    public string? Version { get; init; }

    // From 24.24 the index it ran for, none on a run across the three indices before then, and where its version stood there.
    public string? Index { get; init; }

    public string? Standing { get; init; }
}

// One of the AI stock picker's picks as its page reads it: the night, its rank, the member, the hold and take-profit it chose, its
// reason, the last close and typical move its prices were worked from, those prices, the company's name and the sector and
// size the judge was shown, and whether a replayed night's.
public sealed record JudgePickRow(
    DateOnly Session,
    int Rank,
    string Index,
    string Ticker,
    string Hold,
    string Shape,
    string Reason,
    decimal LastClose,
    double TypicalMove,
    decimal Stop,
    decimal Target,
    decimal? GiveUp,
    string? Company,
    string? Sector,
    string? Size,
    bool Replayed)
{
    // From 24.14 the keys of the facts it named, none on a pick made before the judge named its facts; the prompt version
    // of the pin it was picked under; and its sheet as the judge was shown it, each field's shown text by its key.
    public IReadOnlyList<string>? Named { get; init; }

    public string? Version { get; init; }

    public IReadOnlyDictionary<string, string> Sheet { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // From 24.24 the index its run was for, none on a run across the three indices, and whether it is in the best quarter its
    // version takes, "a fixed 5" taking every pick its run ranked.
    public string? RunIndex { get; init; }

    public bool InQuarter { get; init; } = true;

    public string RunId { get; init; } = string.Empty;

    // Its run's standing, "running", "paper" or "replaced", none on a run stored before versions had one.
    public string? Standing { get; init; }

    // The tenth each of its sheet's figures stood in among its index's members that night, by key, none on a pick made
    // before the picker placed its facts.
    public IReadOnlyDictionary<string, int> Tenths { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    // The past cases the picker's process stored with the pick, none where it stored none.
    public EquityBrief.Web.Marks.PickReviewView? PastCases { get; init; }

    // How its plan tends to end, none on a pick whose cases' ends were not stored.
    public EquityBrief.Web.Marks.PlanOddsView? Odds { get; init; }

    // The first open after its run stored it, which it buys from.
    public DateOnly? BuysFrom { get; init; }
}

// The AI stock picker's page reads its runs, its picks and the members' sessions from its first night, all from the store opened
// for reading, writing nothing.
// see: The AI stock picker picks straight after the night under the local model's lock, its picks stored before the next open or shown as missed
public sealed partial class ReadApi
{
    // A replayed night's run, which 24.7's replay writes under this prefix, read apart from the live record.
    public const string JudgeReplayPrefix = "judge-replay-";

    const string JudgeRuns = @"
        SELECT run_id, session_date, outcome, detail, screened, kept,
               (SELECT n.prompt_version FROM judge_pin n WHERE n.id = judge_run.pin_id), index_code, standing
        FROM judge_run ORDER BY session_date DESC, ended_at DESC;";

    // Each pick with its sector, size and sheet read from the facts its run read, under its run's field list's version.
    const string JudgePicks = @"
        SELECT p.session_date, p.rank, p.index_code, p.ticker, p.hold, p.take_profit, p.reason, p.last_close, p.typical_move,
               p.stop, p.target, p.give_up_distance,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = p.ticker),
                        (SELECT m.name FROM membership m WHERE m.ticker = p.ticker AND m.name IS NOT NULL ORDER BY m.joined DESC LIMIT 1)),
               json_extract(f.fields, '$.sector'),
               json_extract(f.fields, '$.size'),
               p.run_id, p.fields, n.prompt_version, f.fields, r.index_code, p.in_quarter,
               c.cases, c.reached, c.mean, c.matched_on, c.plan, c.took, c.timed, c.stopped, c.end_median, c.end_low, c.end_high, r.ended_at, r.standing
        FROM judge_pick p
        LEFT JOIN judge_run r ON r.run_id = p.run_id
        LEFT JOIN judge_pin n ON n.id = r.pin_id
        LEFT JOIN judge_fact f ON f.ticker = p.ticker AND f.session_date = p.session_date AND f.version = r.fact_version AND f.index_code = p.index_code
        LEFT JOIN (SELECT session_date, index_code, ticker, MIN(plan) AS plan FROM picker_past_case GROUP BY session_date, index_code, ticker) cp
            ON cp.session_date = p.session_date AND cp.index_code = p.index_code AND cp.ticker = p.ticker
        LEFT JOIN picker_past_case c ON c.session_date = cp.session_date AND c.index_code = cp.index_code AND c.ticker = cp.ticker AND c.plan = cp.plan
        ORDER BY p.session_date DESC, p.run_id, p.rank;";

    const string JudgeBarsFrom = "SELECT ticker, session_date, open, close, low, raw_close FROM bar WHERE session_date >= $from ORDER BY ticker, session_date;";

    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string JudgeTypicals = "SELECT ticker, session_date, value FROM indicator WHERE name = $name AND session_date IN (SELECT value FROM json_each($nights)) AND session_date <> '';";

    // From 24.24 each member with its index, every field list's rows counted once.
    const string JudgeMembers = "SELECT DISTINCT session_date, index_code, ticker FROM judge_fact WHERE session_date IN (SELECT value FROM json_each($nights)) ORDER BY session_date, ticker;";

    const string JudgeCosts = "SELECT ticker, session_date, cost FROM member_reading WHERE cost IS NOT NULL AND session_date IN (SELECT value FROM json_each($nights)) AND ticker <> '';";

    const string ClosesOn = "SELECT ticker, close FROM bar WHERE session_date = $on AND ticker IN (SELECT value FROM json_each($tickers));";

    // From 24.15 each stock's close on a night, a price, for Home's line on a past night's pick still held.
    public async Task<IReadOnlyDictionary<string, decimal>> ClosesOnAsync(IReadOnlyList<string> tickers, DateOnly on)
    {
        var closes = new Dictionary<string, decimal>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = ClosesOn;
        command.Parameters.AddWithValue("$on", Stamp(on));
        command.Parameters.AddWithValue("$tickers", System.Text.Json.JsonSerializer.Serialize(tickers));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            closes[reader.GetString(0)] = Money.FromStorage(reader.GetString(1));
        }

        return closes;
    }

    // Each member's round trip on each night named as the member readings state it, in per cent of its price.
    public async Task<IReadOnlyDictionary<(string Ticker, DateOnly Night), double>> JudgeCostsAsync(IReadOnlyList<DateOnly> nights)
    {
        var costs = new Dictionary<(string, DateOnly), double>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgeCosts;
        command.Parameters.AddWithValue("$nights", System.Text.Json.JsonSerializer.Serialize(nights.Select(Stamp)));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            costs[(reader.GetString(0), Day(reader.GetString(1)))] = reader.GetDouble(2);
        }

        return costs;
    }

    public async Task<IReadOnlyList<JudgeRunRow>> JudgeRunsAsync()
    {
        var rows = new List<JudgeRunRow>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgeRuns;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var run = reader.GetString(0);

            rows.Add(new JudgeRunRow(run, Day(reader.GetString(1)), reader.GetString(2), reader.GetString(3), reader.GetInt32(4), reader.GetInt32(5), run.StartsWith(JudgeReplayPrefix, StringComparison.Ordinal))
            {
                Version = reader.IsDBNull(6) ? null : reader.GetString(6),
                Index = reader.IsDBNull(7) ? null : reader.GetString(7),
                Standing = reader.IsDBNull(8) ? null : reader.GetString(8),
            });
        }

        return rows;
    }

    // The picker's newest run log row: its night, its outcome and why, its own words or else the first an index's run gave, none
    // where it wrote none naming a night.
    const string NewestPickerRow = @"
        SELECT outcome, json_extract(detail, '$.night'),
               COALESCE(json_extract(detail, '$.why'), (SELECT json_extract(value, '$.why') FROM json_each(detail, '$.indices') WHERE json_extract(value, '$.why') IS NOT NULL LIMIT 1))
        FROM run_log WHERE stage = 'judge-pick' AND json_valid(detail) ORDER BY rowid DESC LIMIT 1;";

    // The newest night an index's running version stored picks for and when it stored them.
    const string NewestPickedOn = @"
        SELECT session_date, ended_at FROM judge_run
        WHERE index_code = $index AND (standing IS NULL OR standing = 'running') AND outcome = 'picked' AND run_id NOT LIKE 'judge-replay-%'
        ORDER BY session_date DESC, ended_at DESC LIMIT 1;";

    // When the newest night's last paper version ended, any version that ran on paper that night.
    const string PaperEndedOn = @"
        SELECT MAX(ended_at) FROM judge_run
        WHERE session_date = $night AND standing = 'paper' AND outcome <> 'not run' AND run_id NOT LIKE 'judge-replay-%';";

    // The first night the running picker read an index's stocks after the question that asks whose news a story is had labelled any.
    const string NewsCorrectedOn = @"
        SELECT MIN(r.session_date) FROM judge_run r
        WHERE r.index_code = $index AND (r.standing IS NULL OR r.standing = 'running') AND r.outcome IN ('picked', 'none')
          AND r.run_id NOT LIKE 'judge-replay-%'
          AND r.started_at >= (SELECT MIN(labelled_at) FROM news_label WHERE instruction_version >= $version AND outcome = $labelled);";

    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    public async Task<DateOnly?> NewsCorrectedFromAsync(string index)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewsCorrectedOn;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$version", EquityBrief.Core.News.NewsInstruction.Version);
        command.Parameters.AddWithValue("$labelled", EquityBrief.Core.News.NewsLabelling.Labelled);

        return await command.ExecuteScalarAsync() is string day ? Day(day) : null;
    }

    public async Task<(DateOnly Night, string Outcome, string Why)?> NewestPickerMorningAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPickerRow;

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() && !reader.IsDBNull(1)
            ? (Day(reader.GetString(1)), reader.GetString(0), reader.IsDBNull(2) ? string.Empty : reader.GetString(2))
            : null;
    }

    // Why the AI stock picker failed the morning after the newest night: its newest run log row's words where that row is of the
    // newest night and says it failed or was refused, none otherwise. A run refused because the night was picked on an earlier
    // morning, as the one after a holiday is, failed at nothing.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    public async Task<string?> PickerFailedAsync() =>
        await NewestNightAsync() is { } night && await NewestPickerMorningAsync() is { } row && row.Night == night
            && (row.Outcome is "failed" || row.Outcome is "refused" && !(await JudgeRunsAsync()).Any(run => HasPicked(run, night)))
            ? row.Why.Length > 0 ? row.Why : "it failed and said no more"
            : null;

    // Whether a run picked a night's stocks for the version running, one that rated none worth buying among them.
    public static bool HasPicked(JudgeRunRow run, DateOnly night) =>
        !run.Replayed && run.Session == night && run.Standing is null or "running" && run.Outcome is "picked" or "none";

    // The newest run of the order changes of a night, whose run names the night and when it started.
    const string NewestChangesRun = @"
        SELECT outcome, ended_at FROM run_log
        WHERE run_id >= $from AND run_id < $past AND stage = 'order-changes'
        ORDER BY run_id DESC LIMIT 1;";

    // The run that could not store the newest night's order changes, none where none failed or a later run wrote them.
    // see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
    public async Task<OrderChangesFailure?> OrderChangesFailedAsync()
    {
        if (await NewestNightAsync() is not { } night)
        {
            return null;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestChangesRun;
        command.Parameters.AddWithValue("$from", string.Create(CultureInfo.InvariantCulture, $"order-changes-{night:yyyyMMdd}-"));
        command.Parameters.AddWithValue("$past", string.Create(CultureInfo.InvariantCulture, $"order-changes-{night:yyyyMMdd}."));

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() && reader.GetString(0) == "failed"
            ? new OrderChangesFailure(night, DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal))
            : null;
    }

    // The newest night's picks of an index's running version and the open they are for, none where the newest night holds none.
    public async Task<(DateOnly Night, DateOnly Open)?> PickerOpenAsync(string index)
    {
        if (await NewestNightAsync() is not { } newest)
        {
            return null;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = NewestPickedOn;
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync() && Day(reader.GetString(0)) == newest && BuysFrom(newest, reader.IsDBNull(1) ? null : reader.GetString(1)) is { } open
            ? (newest, open)
            : null;
    }

    // When the newest night's last paper version ended, none where none ran on paper that night.
    public async Task<(DateOnly Night, DateTimeOffset Ended)?> PaperEndedAsync()
    {
        if (await NewestNightAsync() is not { } night)
        {
            return null;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PaperEndedOn;
        command.Parameters.AddWithValue("$night", Stamp(night));

        return await command.ExecuteScalarAsync() is string ended
            && DateTimeOffset.TryParse(ended, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
            ? (night, at)
            : null;
    }

    public async Task<IReadOnlyList<JudgePickRow>> JudgePicksAsync()
    {
        var rows = new List<JudgePickRow>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgePicks;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new JudgePickRow(
                Day(reader.GetString(0)),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                Money.FromStorage(reader.GetString(7)),
                reader.GetDouble(8),
                Money.FromStorage(reader.GetString(9)),
                Money.FromStorage(reader.GetString(10)),
                reader.IsDBNull(11) ? null : Money.FromStorage(reader.GetString(11)),
                reader.IsDBNull(12) ? null : reader.GetString(12),
                reader.IsDBNull(13) ? null : reader.GetString(13),
                reader.IsDBNull(14) ? null : reader.GetString(14),
                reader.GetString(15).StartsWith(JudgeReplayPrefix, StringComparison.Ordinal))
            {
                Named = reader.IsDBNull(16) ? null : reader.GetString(16).Split(',', StringSplitOptions.RemoveEmptyEntries),
                Version = reader.IsDBNull(17) ? null : reader.GetString(17),
                Sheet = reader.IsDBNull(18) ? new Dictionary<string, string>(StringComparer.Ordinal) : SheetOf(reader.GetString(18)),
                RunId = reader.GetString(15),
                RunIndex = reader.IsDBNull(19) ? null : reader.GetString(19),
                Standing = reader.IsDBNull(33) ? null : reader.GetString(33),
                InQuarter = reader.GetInt64(20) == 1,
                Tenths = reader.IsDBNull(18) ? new Dictionary<string, int>(StringComparer.Ordinal) : TenthsOf(reader.GetString(18)),
                PastCases = reader.IsDBNull(25) ? null : new EquityBrief.Web.Marks.PickReviewView(
                    reader.IsDBNull(21) ? null : reader.GetInt32(21),
                    reader.IsDBNull(22) ? null : reader.GetInt32(22),
                    reader.IsDBNull(23) ? null : reader.GetDouble(23),
                    [.. reader.GetString(24).Split(',', StringSplitOptions.RemoveEmptyEntries)],
                    reader.GetString(25),
                    null,
                    null)
                {
                    Ended = EquityBrief.Core.Loop.PickerCases.EndedWords(reader.GetString(25)),
                },
                Odds = PickerOdds(reader.GetString(4), reader.GetString(5), reader.IsDBNull(25) ? null : reader.GetString(25), reader.GetDouble(8), reader.IsDBNull(21) ? null : reader.GetInt32(21), reader.IsDBNull(23) ? null : reader.GetDouble(23), reader.IsDBNull(26) ? null : reader.GetInt32(26), reader.IsDBNull(27) ? null : reader.GetInt32(27), reader.IsDBNull(28) ? null : reader.GetInt32(28),
                    reader.IsDBNull(29) || reader.IsDBNull(30) || reader.IsDBNull(31) ? null : (reader.GetDouble(29), reader.GetDouble(30), reader.GetDouble(31))),
                // A replay of an earlier night meets its picks at the open after their own night, never after the replay ran.
                // see: A replayed night's picks buy from the open after their own night and never from the first open after the replay ran
                BuysFrom = reader.GetString(15).StartsWith(JudgeReplayPrefix, StringComparison.Ordinal) ? null : BuysFrom(Day(reader.GetString(0)), reader.IsDBNull(32) ? null : reader.GetString(32)),
            });
        }

        return await WithPickerReviewsAsync(rows);
    }

    // The first open after a run stored its picks, read off the instant it stored them, none where none is stored.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    static DateOnly? BuysFrom(DateOnly night, string? stored) =>
        stored is not null && DateTimeOffset.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
            ? Core.Judge.PickerMorning.OpenFor(night, at, PickerZone)
            : null;

    static readonly TimeZoneInfo PickerZone = Core.Time.SessionZones.ResolveSessionZone(Core.Time.SessionZones.UnitedStates);

    // A pick's plan odds: its hold's stop in typical moves, its first take-profit at the menu's multiple of that risk and its
    // sessions, and how the past cases its process kept ended. The process walks its cases under one plan for every stock it weighs
    // on a night, so where the pick was given another every figure is that plan's and the view names it; and on a pick whose cases'
    // ends are not stored, or were walked under a plan the menu does not hold, the pick's plan alone, its past setups not worked; none
    // on a pick whose hold the menu holds none of. Where the cases' last closes at the time limit are stored, the probable price
    // reads them.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
    // see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
    static EquityBrief.Web.Marks.PlanOddsView? PickerOdds(string hold, string shape, string? walkedUnder, double typical, int? cases, double? mean, int? took, int? timed, int? stopped, (double Median, double Low, double High)? ends = null)
    {
        if (EquityBrief.Core.Judge.JudgeMenu.HoldOf(hold) is not { } menu || !(typical > 0))
        {
            return null;
        }

        static double TakeMoves(EquityBrief.Core.Judge.JudgeHold held) => EquityBrief.Core.Prices.Statistic.FromRatio(EquityBrief.Core.Judge.JudgeMenu.TargetRisks) * held.StopMoves;

        var alone = EquityBrief.Web.Marks.PlanOddsView.Unworked(typical, menu.StopMoves, TakeMoves(menu), menu.Sessions, EquityBrief.Core.Loop.PlanOdds.NotWorked);

        return took is { } take && timed is { } time && stopped is { } stop && walkedUnder is { } plan && EquityBrief.Core.Loop.PickerCases.HoldNamed(plan) is { } walked
            ? new EquityBrief.Web.Marks.PlanOddsView(typical, walked.StopMoves, TakeMoves(walked), walked.Sessions, cases is null ? 0 : take + time + stop, take, time, stop, mean)
            {
                Ends = ends,
                Under = string.Equals(plan, EquityBrief.Core.Loop.PickerCases.PlanWords(hold, shape), StringComparison.Ordinal) ? null : plan,
            }
            : EquityBrief.Core.Paper.OldResults.Now is null ? alone : alone.TakenOff(EquityBrief.Core.Loop.PlanOdds.NotWorked);
    }

    // A member's stored fields as the judge was shown them, each field's text by its key.
    static IReadOnlyDictionary<string, string> SheetOf(string json)
    {
        var sheet = new Dictionary<string, string>(StringComparer.Ordinal);

        if (System.Text.Json.Nodes.JsonNode.Parse(json) is System.Text.Json.Nodes.JsonObject fields)
        {
            foreach (var (key, value) in fields)
            {
                if (value is System.Text.Json.Nodes.JsonValue text && text.TryGetValue(out string? shown) && shown is not null)
                {
                    sheet[key] = shown;
                }
            }
        }

        return sheet;
    }

    // A member's stored tenths, each figure's place among its index's members by its key, from the object its fields keep
    // them under.
    static IReadOnlyDictionary<string, int> TenthsOf(string json)
    {
        var tenths = new Dictionary<string, int>(StringComparer.Ordinal);

        if (System.Text.Json.Nodes.JsonNode.Parse(json) is System.Text.Json.Nodes.JsonObject fields && fields[Core.Judge.JudgeFacts.TenthsKey] is System.Text.Json.Nodes.JsonObject placed)
        {
            foreach (var (key, value) in placed)
            {
                if (value is System.Text.Json.Nodes.JsonValue number && number.TryGetValue(out int tenth))
                {
                    tenths[key] = tenth;
                }
            }
        }

        return tenths;
    }

    // Every member's sessions from a day on, each session's open, close and low as statistics at the prices they traded at,
    // oldest first.
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>>> JudgeBarsAsync(DateOnly from) =>
        (await JudgeBarsAndSplitsAsync(from)).Bars;

    // The same, with each session's splits after it, which carry a price on its shares onto the shares the bars are drawn on.
    public async Task<(IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> Bars, IReadOnlyDictionary<string, IReadOnlyList<double>> Splits)> JudgeBarsAndSplitsAsync(DateOnly from)
    {
        var bars = new Dictionary<string, List<(DateOnly Session, double Open, double Close, double Low, double RawClose)>>(StringComparer.Ordinal);

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgeBarsFrom;
        command.Parameters.AddWithValue("$from", Stamp(from));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            if (!bars.TryGetValue(ticker, out var held))
            {
                bars[ticker] = held = [];
            }

            held.Add((Day(reader.GetString(1)), Statistic.FromPrice(Money.FromStorage(reader.GetString(2))), Statistic.FromPrice(Money.FromStorage(reader.GetString(3))), Statistic.FromPrice(Money.FromStorage(reader.GetString(4))), reader.IsDBNull(5) ? 0 : Statistic.FromPrice(Money.FromStorage(reader.GetString(5)))));
        }

        // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
        return (
            bars.ToDictionary(pair => pair.Key, pair => AsTraded.Rows(pair.Value), StringComparer.Ordinal),
            bars.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<double>)AsTraded.SplitsAfter([.. pair.Value.Select(row => (row.Close, row.RawClose))]), StringComparer.Ordinal));
    }

    // Which stocks' companies are being bought out, day by day, as the reads before a buy told them.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    public Task<IReadOnlyDictionary<string, IReadOnlyList<Core.OrderNews.DealDay>>> StockDealsAsync() => Paper.StockDealsAsync();

    // The day each stock that has left an index left it.
    // see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
    public Task<IReadOnlyDictionary<string, DateOnly>> LeftAsync(string index) => Paper.LeftAsync(index);

    // Those members' dividends after the day their sessions start on, on the shares their bars are drawn on.
    // see: Paper trades count their dividends as the funds do
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly On, decimal AShare)>>> JudgeDividendsAsync(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> bars,
        IReadOnlyDictionary<string, IReadOnlyList<double>> splits,
        DateOnly from) =>
        (await Paper.DividendsAsync([.. bars.Keys], from)).ToDictionary(
            pair => pair.Key,
            pair => TradeDividends.OnTheNewestShares(pair.Value, [.. bars[pair.Key].Select(row => row.Session)], splits[pair.Key]),
            StringComparer.Ordinal);

    // Each member's typical daily move on each night named.
    public Task<IReadOnlyDictionary<(string Ticker, DateOnly Night), double>> JudgeTypicalsAsync(IReadOnlyList<DateOnly> nights) =>
        KeptAsync("judge-typicals|" + string.Join(",", nights.Select(night => night.DayNumber.ToString(CultureInfo.InvariantCulture))), () => ReadJudgeTypicalsAsync(nights));

    async Task<IReadOnlyDictionary<(string Ticker, DateOnly Night), double>> ReadJudgeTypicalsAsync(IReadOnlyList<DateOnly> nights)
    {
        var moves = new Dictionary<(string, DateOnly), double>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgeTypicals;
        command.Parameters.AddWithValue("$name", IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$nights", System.Text.Json.JsonSerializer.Serialize(nights.Select(Stamp)));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            if (!reader.IsDBNull(2))
            {
                moves[(reader.GetString(0), Day(reader.GetString(1)))] = reader.GetDouble(2);
            }
        }

        return moves;
    }

    // The members the picker's facts were written for on each night named, from 24.24 each with its index, the members a random
    // pick is drawn from.
    public async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<(string Index, string Ticker)>>> JudgeMembersAsync(IReadOnlyList<DateOnly> nights)
    {
        var members = new Dictionary<DateOnly, List<(string, string)>>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = JudgeMembers;
        command.Parameters.AddWithValue("$nights", System.Text.Json.JsonSerializer.Serialize(nights.Select(Stamp)));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var night = Day(reader.GetString(0));

            if (!members.TryGetValue(night, out var held))
            {
                members[night] = held = [];
            }

            held.Add((reader.GetString(1), reader.GetString(2)));
        }

        return members.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(string, string)>)pair.Value);
    }
}
