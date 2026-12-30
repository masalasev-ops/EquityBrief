using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Sweep;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Fills;

// What each book says of a stock its account holds, or may buy, after its own copy did otherwise: read off the answers the book's
// own step stored each night, since an account's copy bought later has a stop and a take-profit of its own and can outlive it.
public sealed partial class AccountFiller
{
    const string Spans = "SELECT joined, \"left\" FROM membership WHERE index_code = $index AND ticker = $ticker;";

    const string ReadingOn = "SELECT session_date, value FROM indicator WHERE ticker = $ticker AND name = $name AND session_date IN (SELECT value FROM json_each($days));";

    const string QualityReshuffles = "SELECT session_date FROM quality_night WHERE rule = $rule AND index_code = $index AND reshuffle = 1 AND session_date IN (SELECT value FROM json_each($days)) ORDER BY session_date;";

    const string QualityAnswers = "SELECT session_date, passed_checks, applied, passed, place FROM quality_result WHERE rule = $rule AND index_code = $index AND ticker = $ticker AND session_date IN (SELECT value FROM json_each($days));";

    const string ImprovingAnswers = "SELECT session_date, passed_checks, applied FROM improving_result WHERE rule = $rule AND index_code = $index AND ticker = $ticker AND session_date IN (SELECT value FROM json_each($days));";

    const string PageRebalances = "SELECT DISTINCT session_date FROM heavyweight_night WHERE session_date IN (SELECT value FROM json_each($days)) ORDER BY session_date;";

    const string RuleRebalances = "SELECT session_date FROM index_heavyweight_rule_night WHERE candidate = $rule AND session_date IN (SELECT value FROM json_each($days)) ORDER BY session_date;";

    const string PageHoldings = "SELECT entered_on, ended_on FROM heavyweight_holding WHERE ticker = $ticker;";

    const string RuleHoldings = "SELECT entered_on, ended_on FROM index_heavyweight_rule_holding WHERE candidate = $rule AND ticker = $ticker;";

    // A stock's scorecard on a night as its book's step stored it, and for Quality whether it passed and its place in the ranking.
    sealed record Answer(int Passed, int Applied, bool Qualifies, int? Place);

    static async Task<BookOrder> BookOf(SqliteConnection connection, string index, PaperRow row, IReadOnlyList<SweepBar> stored, DateOnly night, IReadOnlyList<CandidateRow> register, CancellationToken cancellation)
    {
        var bars = PlanBars.Of(stored);
        DateOnly[] sessions = [.. bars.Sessions.Where(session => session >= row.Bought)];
        var asked = new (string Name, object Value)[]
        {
            ("$index", index), ("$rule", row.Account), ("$ticker", row.Ticker), ("$days", JsonSerializer.Serialize(sessions.Select(Stamp))),
        };
        var parameters = register.LastOrDefault(one => one.Candidate == row.Account && one.Event == CandidateFamily.Registered) is { } live
            ? CandidateEvaluator.Read(live.Parameters)
            : new Dictionary<string, double>();

        // A registered rule's book line sets the parts it states, and the book's own stand for each part it leaves out.
        // see: A book rule's registration states the parts of a book's line it trades by, each part it leaves out kept as the book trades today
        var line = BookHook.Of(parameters);
        var exit = line?.ExitOr(BookExits.Of(row.Family, index)) ?? BookExits.Of(row.Family, index);
        var large = index == TradeFiller.LargeIndex;
        var reshuffles = row.Family switch
        {
            QualityRule.Name => await DaysAsync(connection, QualityReshuffles, asked, cancellation),
            HeavyweightRule.Name => await DaysAsync(connection, large ? PageRebalances : RuleRebalances, asked, cancellation),
            _ => [],
        };
        DateOnly[] placed = [row.Bought, .. reshuffles.Where(on => on > row.Bought && !(row.Ended <= on))];
        var typical = await ReadingsAsync(connection, IndicatorSeries.Atr14, asked, cancellation);
        var average = await ReadingsAsync(connection, IndicatorSeries.Sma200, asked, cancellation);
        var spans = await SpansAsync(connection, asked, cancellation);
        var turnedDown = new Dictionary<DateOnly, IReadOnlyList<TurnedDown>>();

        double Close(DateOnly day) => bars.IndexOf(day) is var at && at < 0 ? 0 : bars.AsTradedOn(at).Closes[at];

        foreach (var on in placed.Where(on => bars.IndexOf(on) >= 0))
        {
            var scale = Close(on) / bars.Closes[bars.IndexOf(on)];

            turnedDown[on] =
            [
                .. (await PlanTrades.TurnedDownAsync(connection, null, row.Ticker, [.. stored.Where(bar => bar.Session <= on)], on, cancellation))
                    .Select(one => one with { Price = one.Price * scale }),
            ];
        }

        BookPlaces Places(DateOnly on, double price)
        {
            var from = row.Family == HeavyweightRule.Name ? Close(on) : price;

            return typical.TryGetValue(on, out var day) && TakeProfit.ForBook(from, day, turnedDown.GetValueOrDefault(on) ?? [], exit) is { } exits
                ? new BookPlaces(
                    exits.Stop,
                    exits.TakeProfit?.Price,
                    exit.Half && exits.TakeProfit is not null,
                    exits.TakeProfit is not { } takes ? null : exit.Half ? TakeProfit.StoredHalf(exit.Multiple) : TakeProfit.Stored(takes))
                : new BookPlaces(null, null, false);
        }

        bool Under(DateOnly day) => average.TryGetValue(day, out var level) && Close(day) is > 0 and var close && close < level;

        var sells = row.Family switch
        {
            QualityRule.Name => await QualitySellsAsync(connection, asked, parameters, line, sessions, reshuffles, Under, cancellation),
            ImprovingRule.Name => await ImprovingSellsAsync(connection, asked, RuleRegister.FundamentalsSettingOn(index, night, register), sessions, Under, cancellation),
            _ => await HeavyweightSellsAsync(connection, asked, large, RuleRegister.HeavyweightSales(large ? null : row.Account, register), reshuffles, Under, cancellation),
        };

        return new BookOrder(
            row.Family,
            placed,
            on => BookRanges.RangedFamily(row.Family, on) && typical.TryGetValue(on, out var day) ? BookRanges.Of(Close(on), day) : null,
            Places,
            (day, bought) =>
                Left(spans, sessions, day) is { } last ? (last, RuleWording.IndexFamilies.LeftTheIndex)
                : row is { Ended: { } ended, Reason: { } reason } && ended <= day && !SoldByPrice(reason) ? (ended, reason)
                : sells(day, bought) is { } why ? (day, why)
                : null)
        {
            Night = night,
        };
    }

    static bool SoldByPrice(string reason) => reason is TakeProfit.UnderItsStop or TakeProfit.TookProfit;

    // The last session a stock closed on as a member of the index, where it is no member on a day; none while it is one.
    // see: A heavyweight leaving the index is sold at its last session's close as a member
    static DateOnly? Left(IReadOnlyList<(DateOnly? Joined, DateOnly? Left)> spans, IReadOnlyList<DateOnly> sessions, DateOnly day)
    {
        bool MemberOn(DateOnly session) => spans.Any(span => !(span.Joined > session) && !(span.Left <= session));

        return MemberOn(day) ? null : sessions.Where(session => session < day && MemberOn(session)).Select(session => (DateOnly?)session).LastOrDefault();
    }

    // Quality at a fair price: at a reshuffle that finds it no longer qualifying, on the night a filing takes its score under the
    // floor and at a close under its 200-day average, the last two where its rule reads them.
    static async Task<Func<DateOnly, DateOnly, string?>> QualitySellsAsync(
        SqliteConnection connection, (string Name, object Value)[] asked, IReadOnlyDictionary<string, double> parameters, BookHook? line,
        IReadOnlyList<DateOnly> sessions, IReadOnlyList<DateOnly> reshuffles, Func<DateOnly, bool> under, CancellationToken cancellation)
    {
        var settings = parameters.Count == 0 ? QualityRule.Starting : QualityCandidate.SettingsOf(parameters);
        var answers = await AnswersAsync(connection, QualityAnswers, asked, cancellation);
        var ranks = line is { Ranks: true };
        var holds = line?.Holds ?? settings.Holdings;

        bool Clears(Answer answer) => FundamentalScorecard.Clears(answer.Passed, answer.Applied, settings.ScoreFloorInNine);

        return (day, bought) =>
        {
            var answer = answers.GetValueOrDefault(day);

            if (answer is not null && reshuffles.Contains(day) && (ranks ? !(answer.Place <= holds) : !answer.Qualifies))
            {
                return Quality.QualityFamily.NoLongerQualifies;
            }

            var before = sessions.Where(session => session < day).Select(session => answers.GetValueOrDefault(session)).LastOrDefault();

            return ranks ? null
                : settings.SellOnFiling && answer is not null && before is not null && Clears(before) && !Clears(answer) ? Quality.QualityFamily.NoLongerQualifies
                : settings.SoldUnderAverage && bought < day && under(day) ? Quality.QualityFamily.UnderItsAverage
                : null;
        };
    }

    // Fundamentals: on the night its score falls under the hold floor, at its time limit counted from its own buy, and at a close
    // under its 200-day average where its rule reads it.
    static async Task<Func<DateOnly, DateOnly, string?>> ImprovingSellsAsync(
        SqliteConnection connection, (string Name, object Value)[] asked, ImprovingSweepSetting setting, IReadOnlyList<DateOnly> sessions, Func<DateOnly, bool> under, CancellationToken cancellation)
    {
        var answers = await AnswersAsync(connection, ImprovingAnswers, asked, cancellation);

        return (day, bought) =>
            answers.GetValueOrDefault(day) is { Applied: > 0 } answer && !ImprovingRule.Holds(answer.Passed, answer.Applied, setting) ? ImprovingRule.ScoreFell
            : sessions.Count(session => session >= bought && session <= day) >= setting.Sessions ? ImprovingRule.TimeLimit
            : setting.SoldUnderAverage && bought < day && under(day) ? ImprovingRule.UnderItsAverage
            : null;
    }

    // Sector heavyweights: at a close under its 200-day average, and at a rebalance that no longer finds it a leader, each where
    // its rule reads it. A book holds after its rebalance every stock it found a leader and no other, so one it holds none of that
    // night is a leader no longer.
    static async Task<Func<DateOnly, DateOnly, string?>> HeavyweightSellsAsync(
        SqliteConnection connection, (string Name, object Value)[] asked, bool large, BookSales sales, IReadOnlyList<DateOnly> rebalances, Func<DateOnly, bool> under, CancellationToken cancellation)
    {
        var held = new List<(DateOnly Entered, DateOnly? Ended)>();

        await foreach (var row in RowsAsync(connection, large ? PageHoldings : RuleHoldings, asked, cancellation))
        {
            held.Add((Date(row.GetString(0)), row.IsDBNull(1) ? null : Date(row.GetString(1))));
        }

        return (day, _) =>
            sales.UnderItsAverage && under(day) ? RuleWording.IndexFamilies.UnderTheAverage
            : sales.AtTheReshuffle && rebalances.Contains(day) && !held.Any(one => one.Entered <= day && !(one.Ended <= day)) ? RuleWording.IndexFamilies.NoLongerTheLeader
            : null;
    }

    static async Task<IReadOnlyDictionary<DateOnly, Answer>> AnswersAsync(SqliteConnection connection, string sql, (string Name, object Value)[] asked, CancellationToken cancellation)
    {
        var answers = new Dictionary<DateOnly, Answer>();

        await foreach (var row in RowsAsync(connection, sql, asked, cancellation))
        {
            answers[Date(row.GetString(0))] = row.FieldCount > 3
                ? new Answer(row.GetInt32(1), row.GetInt32(2), row.GetInt32(3) == 1, row.IsDBNull(4) ? null : row.GetInt32(4))
                : new Answer(row.GetInt32(1), row.GetInt32(2), true, null);
        }

        return answers;
    }

    static async Task<IReadOnlyDictionary<DateOnly, double>> ReadingsAsync(SqliteConnection connection, string name, (string Name, object Value)[] asked, CancellationToken cancellation)
    {
        var readings = new Dictionary<DateOnly, double>();

        await foreach (var row in RowsAsync(connection, ReadingOn, [.. asked, ("$name", name)], cancellation))
        {
            if (!row.IsDBNull(1) && row.GetDouble(1) is > 0 and var value)
            {
                readings[Date(row.GetString(0))] = value;
            }
        }

        return readings;
    }

    static async Task<IReadOnlyList<DateOnly>> DaysAsync(SqliteConnection connection, string sql, (string Name, object Value)[] asked, CancellationToken cancellation)
    {
        var days = new List<DateOnly>();

        await foreach (var row in RowsAsync(connection, sql, asked, cancellation))
        {
            days.Add(Date(row.GetString(0)));
        }

        return days;
    }

    static async Task<IReadOnlyList<(DateOnly? Joined, DateOnly? Left)>> SpansAsync(SqliteConnection connection, (string Name, object Value)[] asked, CancellationToken cancellation)
    {
        var spans = new List<(DateOnly? Joined, DateOnly? Left)>();

        await foreach (var row in RowsAsync(connection, Spans, asked, cancellation))
        {
            spans.Add((row.IsDBNull(0) ? null : Date(row.GetString(0)), row.IsDBNull(1) ? null : Date(row.GetString(1))));
        }

        return spans;
    }
}
