using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Data;

// A finished trade as it is replayed and told: the states each night stored, the sessions and the stops behind one trade, what
// moved beside it, and the accounts written.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public sealed partial class PaperReads
{
    // The newest run of the newest night at or before the day that stored the index's plan states under the settings, its
    // states in the order the run stored them; none where no night did.
    const string StoredStates = @"
        SELECT session_date, who, ticker, listed, kind, family, price, ranged, last_day, on_day, bought_on, paid, shares, sold_at, reason,
               raw_reason, untaken, bought_again, revision, replaced, close_stop, stop, take_profit, money, words
        FROM plan_state
        WHERE run_id = (SELECT run_id FROM plan_state
                        WHERE session_date = (SELECT MAX(session_date) FROM plan_state
                                              WHERE session_date <= $day AND index_code = $index
                                                AND account_size = $size AND risk_percent = $risk AND position_cap = $cap)
                          AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
                        ORDER BY written_at DESC, run_id DESC LIMIT 1)
          AND index_code = $index AND account_size = $size AND risk_percent = $risk AND position_cap = $cap
        ORDER BY place;";

    public async Task<(DateOnly Night, IReadOnlyList<OrderStatus> States)?> StoredStatesAsync(string index, DateOnly day, AccountSettings settings)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = StoredStates;
        command.Parameters.AddWithValue("$day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$size", PlanStateSettings.Text(settings.Size));
        command.Parameters.AddWithValue("$risk", PlanStateSettings.Text(settings.RiskPercent));
        command.Parameters.AddWithValue("$cap", PlanStateSettings.Text(settings.PositionCap));

        var states = new List<OrderStatus>();
        DateOnly? night = null;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            string? Text(int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
            decimal? Price(int column) => reader.IsDBNull(column) ? null : Money.FromStorage(reader.GetString(column));
            DateOnly? On(int column) => reader.IsDBNull(column) ? null : Day(reader.GetString(column));

            night ??= Day(reader.GetString(0));
            states.Add(new OrderStatus(index, reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)), reader.GetString(4))
            {
                Family = Text(5),
                Price = Price(6),
                Ranged = reader.GetInt64(7) == 1,
                LastDay = On(8),
                On = On(9),
                BoughtOn = On(10),
                Paid = Price(11),
                Shares = reader.IsDBNull(12) ? null : reader.GetInt64(12),
                SoldAt = Price(13),
                Reason = Text(14),
                RawReason = Text(15),
                Untaken = Text(16),
                BoughtAgain = reader.GetInt64(17) == 1,
                Revision = Text(18),
                Replaced = reader.GetInt64(19) == 1,
                CloseStop = Price(20),
                Stop = Price(21),
                TakeProfit = Price(22),
                Money = Text(23),
                StoredWords = reader.GetString(24),
                // The night's words name the session a rule's order reached its price unbought, which the record keeps no column for.
                // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
                ReachedOn = reader.GetString(4) == OrderStatus.NotBought && !reader.IsDBNull(16) && reader.GetString(24).StartsWith(OrderStatuses.ReachedWords, StringComparison.Ordinal) ? On(9) : null,
            });
        }

        if (night is not { } stored)
        {
            return null;
        }

        IReadOnlyList<OrderStatus> asTraded = await TradedSales.ReadAsync(this, [.. states.Select(TradedSales.TradeOf).OfType<PaperTrade>()]) is { } sales ? [.. states.Select(sales.Of)] : states;

        var paid = await SaleDividends.PaidAsync(this, asTraded);

        // A night from the first that charges each sale rightly holds nothing to put back, so its trades' own rows are not read for it.
        var charged = stored < TradeCharges.FirstNight ? await SaleCharges.ReadAsync(this, paid) : paid;

        return (stored, [.. charged.Select(state => SaleCharges.Counted(SaleDividends.Counted(state, stored), stored))]);
    }

    // Every session a replay may draw of a stock, from the sessions before its buy to those after its sale.
    const string ReplayBars = @"
        SELECT session_date, open, high, low, close, raw_close FROM bar
        WHERE ticker = $ticker AND session_date >= $from AND session_date <= $to
        ORDER BY session_date;";

    // The stop each night left a trade at: a live rule's trailing trade's as the night raised it, and a trade whose stop does not
    // trail as the night stored its state.
    const string ReplayRaised = @"
        SELECT session_date, stop FROM trail_stop
        WHERE index_code = $index AND family = $family AND ticker = $ticker AND listed_on = $listed
        ORDER BY session_date, written_at;";

    const string ReplayStood = @"
        SELECT session_date, stop, revision FROM plan_state
        WHERE session_date >= $bought AND session_date < $sold AND index_code = $index AND kind = 'bought'
          AND who = $who AND ticker = $ticker AND listed = $listed AND stop IS NOT NULL
        ORDER BY session_date, written_at;";

    // How a pick sells, by the run that made it: a paper version's by its run's ending, and any other the picker's own.
    const string ReplayPicked = @"
        SELECT DISTINCT p.take_profit, p.run_id FROM judge_pick p
        JOIN judge_run r ON r.run_id = p.run_id
        WHERE r.index_code = $index AND p.ticker = $ticker AND p.session_date = $listed AND p.run_id NOT LIKE 'judge-replay-%';";

    // How far under its highest close a trade's stop followed it, none for one whose stop stayed where it was placed: a rule's as
    // its plan set it, and for one bought before its rule kept plans the close of the night that picked it less its stop, as the
    // rule's own walk sells; the picker's the price paid less the stop where the pick sells half and lets the rest trail.
    // see: A breakout is a close above the year's high on heavy volume after its ranges narrowed, sold on a trailing stop with no target
    async Task<decimal?> FollowsAsync(Microsoft.Data.Sqlite.SqliteConnection connection, OrderStatus state, decimal? listedAt)
    {
        decimal? risk = state is { Paid: { } paid, Stop: { } stop } && paid > stop ? paid - stop : null;

        if (state.Books || risk is null)
        {
            return null;
        }

        if (state.Family is { } family)
        {
            var planned = (await PlannedTradesOfAsync(state.Index, state.On!.Value, [state.Ticker]))
                .Where(row => row.Family == family && row.Listed == state.Listed && row.FilledOn == state.BoughtOn)
                .OrderByDescending(row => row.Fill == state.Paid)
                .ThenByDescending(row => row.Live)
                .FirstOrDefault();

            return planned is null ? state.Reason?.Contains("trailing stop", StringComparison.Ordinal) == true && listedAt > state.Stop ? listedAt - state.Stop : null : PlannedTrades.TrailOf(planned);
        }

        if (state.Who.StartsWith(OrderChanges.PartnerWho, StringComparison.Ordinal))
        {
            return Trails(Core.Judge.PartnerPicks.Shape) ? risk : null;
        }

        var shapes = new List<(string Shape, string Run)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = ReplayPicked;
            command.Parameters.AddWithValue("$index", state.Index);
            command.Parameters.AddWithValue("$ticker", state.Ticker);
            command.Parameters.AddWithValue("$listed", Stamp(state.Listed));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                shapes.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        var name = Core.Candidates.OwnStepCandidate.NameOf(state.Index);
        var own = shapes.Where(one => PaperNumber(one.Run) is { } number ? state.Who == OrderChanges.VersionWho(number, name) : !shapes.Any(other => PaperNumber(other.Run) is { } paper && state.Who == OrderChanges.VersionWho(paper, name)));

        return own.Any(one => Trails(one.Shape)) ? risk : null;
    }

    // A pick selling whole at its take-profit trails nothing; one selling half lets the rest trail.
    static bool Trails(string shape) => !string.Equals(shape, Core.Judge.JudgeMenu.Whole, StringComparison.Ordinal);

    // The paper version a run's ending names, none for the picker's own.
    public static int? PaperNumber(string run) =>
        run.LastIndexOf("-paper-", StringComparison.Ordinal) is >= 0 and var at && int.TryParse(run.AsSpan(at + "-paper-".Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    // How long before a buy its sessions are read from, so the night that picked it and the days drawn before it are among them.
    const int ReplayDaysBefore = 45;

    const int ReplayDaysAfter = 10;

    // A trade the newest night recorded as sold, replayed over its stored sessions; none for one not sold or whose sessions the
    // store no longer holds.
    public async Task<TradeReplay?> ReplayAsync(OrderStatus state)
    {
        if (state is not { Kind: OrderStatus.Sold, BoughtOn: { } bought, On: { } sold })
        {
            return null;
        }

        var sessions = new List<StoredSession>();
        var stops = new List<ReplayStop>();

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = ReplayBars;
            command.Parameters.AddWithValue("$ticker", state.Ticker);
            command.Parameters.AddWithValue("$from", Stamp((state.Listed < bought ? state.Listed : bought).AddDays(-ReplayDaysBefore)));
            command.Parameters.AddWithValue("$to", Stamp(sold.AddDays(ReplayDaysAfter)));

            await using var reader = await command.ExecuteReaderAsync();

            double Price(int column) => Statistic.FromPrice(Money.FromStorage(reader.GetString(column)));

            while (await reader.ReadAsync())
            {
                sessions.Add(new StoredSession(Day(reader.GetString(0)), Price(1), Price(2), Price(3), Price(4), reader.IsDBNull(5) ? 0 : Price(5)));
            }
        }

        var traded = TradeReplays.Sessions(sessions, bought);
        var follows = await FollowsAsync(connection, state, traded.FirstOrDefault(one => one.Day == state.Listed)?.Close);

        // A stored raised stop is read for no trade but one whose own plan trails.
        // see: A trade under a plan trails its stop only where the plan's own sale does, and a stored raised stop is read for no other
        if (follows is not null && state.Family is { } family)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = ReplayRaised;
            command.Parameters.AddWithValue("$index", state.Index);
            command.Parameters.AddWithValue("$family", family);
            command.Parameters.AddWithValue("$ticker", state.Ticker);
            command.Parameters.AddWithValue("$listed", Stamp(state.Listed));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                stops.Add(new ReplayStop(Day(reader.GetString(0)), Money.FromStorage(reader.GetString(1))));
            }
        }

        if (follows is null)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = ReplayStood;
            command.Parameters.AddWithValue("$bought", Stamp(bought));
            command.Parameters.AddWithValue("$sold", Stamp(sold));
            command.Parameters.AddWithValue("$index", state.Index);
            command.Parameters.AddWithValue("$who", state.Who);
            command.Parameters.AddWithValue("$ticker", state.Ticker);
            command.Parameters.AddWithValue("$listed", Stamp(state.Listed));

            await using var reader = await command.ExecuteReaderAsync();

            var stood = new List<(ReplayStop Stop, string? Revision)>();

            while (await reader.ReadAsync())
            {
                stood.Add((new ReplayStop(Day(reader.GetString(0)), Money.FromStorage(reader.GetString(1))), reader.IsDBNull(2) ? null : reader.GetString(2)));
            }

            // A night two revisions each held a trade of the one listing on stored a stop for each, and the trade's own is its revision's.
            stops.AddRange(stood
                .GroupBy(one => one.Stop.Night)
                .SelectMany(night => night.Any(one => one.Revision == state.Revision) ? night.Where(one => one.Revision == state.Revision) : night)
                .Select(one => one.Stop));
        }

        // Its dividends, each a share on the shares of the day it was bought, as its account counts them.
        var closes = sessions.ToDictionary(one => one.Session, one => (Close: Statistic.ToPrice(one.Close), Raw: Statistic.ToPrice(one.RawClose)));
        var paid = await DividendsAsync([state.Ticker], bought);
        var held = TradeMarks.Marked(TradedSales.TradeOf(state)!, [.. sessions.Select(one => one.Session)], (_, on) => closes[on].Close, (_, on) => closes[on].Raw, ticker => paid.GetValueOrDefault(ticker) ?? []);

        return TradeReplays.Of(state, traded, stops, follows, held.Dividends);
    }

    // The fund holding an index whose closes a trade is told beside.
    public Task<IReadOnlyDictionary<DateOnly, decimal>> IndexFundAsync(OrderStatus state) =>
        FundClosesAsync(PaperBooks.Fund(state.Index), (state.BoughtOn ?? state.Listed).AddDays(-ReplayDaysAfter));

    const string ReplaySector = "SELECT sector FROM company WHERE ticker = $ticker AND sector IS NOT NULL ORDER BY fetched_at DESC LIMIT 1;";

    const string ReplayReports = @"
        SELECT event_date, timing FROM calendar
        WHERE ticker = $ticker AND kind = 'earnings' AND event_date >= $bought AND event_date <= $sold
        ORDER BY event_date;";

    static readonly string ReplayStories = @"
        SELECT COUNT(*) FROM news_article a
        WHERE a.ticker = $ticker AND a.published_at >= $bought AND a.published_at < $after
          AND " + StoriesRead.Of("a") + ";";

    // The days a news story is read for, a day within what is read: a trade bought before them is told with no count.
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    const int StoriesCounted = 30;

    // What a trade is told from beside its own days: its index's fund and its sector's, the reports while it was held and the
    // news stories naming it, as of the newest night.
    public async Task<TradeStorySource> StorySourceAsync(TradeReplay replay, DateOnly night)
    {
        var state = replay.State;
        var (bought, sold) = (state.BoughtOn!.Value, state.On!.Value);
        string? sector = null;
        int? stories = null;
        var reports = new List<ComingReport>();

        await using (var connection = Open())
        {
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = ReplaySector;
                command.Parameters.AddWithValue("$ticker", state.Ticker);

                sector = await command.ExecuteScalarAsync() as string;
            }

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = ReplayReports;
                command.Parameters.AddWithValue("$ticker", state.Ticker);
                command.Parameters.AddWithValue("$bought", Stamp(bought));
                command.Parameters.AddWithValue("$sold", Stamp(sold));

                await using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var (on, timing) = (Day(reader.GetString(0)), reader.GetString(1));

                    // A report before the open it was bought at, or after the close of the day it sold, came while it was not held.
                    if (!(on == bought && timing == "before") && !(on == sold && timing == "after"))
                    {
                        reports.Add(new ComingReport(on, timing));
                    }
                }
            }

            if (bought >= night.AddDays(-StoriesCounted))
            {
                await using var command = connection.CreateCommand();

                command.CommandText = ReplayStories;
                command.Parameters.AddWithValue("$ticker", state.Ticker);
                command.Parameters.AddWithValue("$bought", Stamp(bought));
                command.Parameters.AddWithValue("$after", Stamp(sold.AddDays(1)));

                stories = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            }
        }

        var named = sector is { } held && GicsSectors.Funds.ContainsKey(held) ? held : null;

        return new TradeStorySource(
            replay,
            state.Family ?? (state.Who.StartsWith(OrderChanges.PartnerWho, StringComparison.Ordinal) ? StrategyNames.Partner : string.Empty),
            Core.Candidates.OwnStepCandidate.NameOf(state.Index),
            await IndexFundAsync(state),
            named,
            named is null ? new Dictionary<DateOnly, decimal>() : await FundClosesAsync(GicsSectors.Funds[named], bought.AddDays(-ReplayDaysAfter)),
            reports,
            stories);
    }

    const string Story = @"
        SELECT facts, words, cause, tries, model, written_at FROM trade_story
        WHERE index_code = $index AND who = $who AND ticker = $ticker AND listed = $listed AND bought_on = $bought AND sold_on = $sold
        ORDER BY telling DESC;";

    const string Stories = "SELECT facts, words, cause, tries, model, written_at, index_code, who, ticker, listed, telling FROM trade_story ORDER BY index_code, who, ticker, listed, telling DESC;";

    const string Told = "SELECT index_code, who, ticker, listed, bought_on, telling, facts FROM trade_story ORDER BY telling;";

    // The account a finished trade's page draws, none where none was asked for yet.
    public async Task<StoredTradeStory?> StoryAsync(OrderStatus state)
    {
        if (state is not { BoughtOn: { } bought, On: { } sold })
        {
            return null;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Story;
        command.Parameters.AddWithValue("$bought", Stamp(bought));
        command.Parameters.AddWithValue("$sold", Stamp(sold));
        command.Parameters.AddWithValue("$index", state.Index);
        command.Parameters.AddWithValue("$who", state.Who);
        command.Parameters.AddWithValue("$ticker", state.Ticker);
        command.Parameters.AddWithValue("$listed", Stamp(state.Listed));

        await using var reader = await command.ExecuteReaderAsync();

        var tellings = new List<StoredTradeStory>();

        while (await reader.ReadAsync())
        {
            tellings.Add(StoryOf(reader));
        }

        return StoredTradeStory.Drawn(tellings, TradeStoryFacts.IsAskedAgain(state.Index, state.Who, state.Ticker, state.Listed));
    }

    // Every account stored, each trade's newest telling first, with whether its page draws it.
    public async Task<IReadOnlyList<StoredAccount>> StoriesAsync()
    {
        var stored = new List<StoredAccount>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Stories;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            stored.Add(new StoredAccount(reader.GetString(6), reader.GetString(7), reader.GetString(8), Day(reader.GetString(9)), reader.GetInt32(10), StoryOf(reader), false));
        }

        return
        [
            .. stored.GroupBy(one => (one.Index, one.Who, one.Ticker, one.Listed)).SelectMany(trade =>
            {
                var drawn = StoredTradeStory.Drawn([.. trade.Select(one => one.Story)], TradeStoryFacts.IsAskedAgain(trade.Key.Index, trade.Key.Who, trade.Key.Ticker, trade.Key.Listed));

                return trade.Select(one => one with { IsDrawn = ReferenceEquals(one.Story, drawn) });
            }),
        ];
    }

    static StoredTradeStory StoryOf(Microsoft.Data.Sqlite.SqliteDataReader reader) => new(
        System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(0)) ?? [],
        reader.IsDBNull(1) ? null : System.Text.Json.JsonSerializer.Deserialize<TradeStoryWords>(reader.GetString(1)),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.GetInt32(3),
        reader.GetString(4),
        DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture));

    // Every finished trade an account was asked for, told or not, with whether it is owed a second: its one account's facts name
    // the day of the buy as its largest day, or it is one of the two the operator had written again.
    // see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first
    // see: An account naming another stock or giving another reason than its page is refused
    public async Task<IReadOnlyDictionary<(string Index, string Who, string Ticker, DateOnly Listed), bool>> ToldAsync()
    {
        var told = new Dictionary<(string, string, string, DateOnly), bool>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Told;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var (index, who, ticker, listed) = (reader.GetString(0), reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)));

            told[(index, who, ticker, listed)] = reader.GetInt32(5) == 1
                && (TradeStoryFacts.IsAskedAgain(index, who, ticker, listed)
                    || TradeStoryFacts.NameTheBuyDay(System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(6)) ?? [], Day(reader.GetString(4))));
        }

        return told;
    }
}
