using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// What paper trading reads, the one reader the read surface and the worker both read the accounts' rows through: every
// list's and book's trades on an index, the newest per-rule test's rows, each member's cost and value on a session for the
// round trip a trade pays where its table stores none, the closes a position is marked by, and the index fund's closes. It
// computes none of the accounts, and writes nothing.
// see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
public sealed partial class PaperReads(string databaseFile) : IPaperReads, IComponent
{
    const string PageList = PaperBooks.PageList;

    // Where the read surface keeps an answer until the store is next written, it hands its keeper here, and the rows that are
    // one answer whatever index or night asks, the register, the family rules' replays and the sessions stored, are read once.
    // The worker hands none and reads each as it asks.
    public Func<string, Func<Task<object>>, Task<object>>? Kept { get; init; }

    async Task<T> OnceAsync<T>(string what, Func<Task<T>> read)
        where T : class =>
        Kept is null ? await read() : (T)await Kept(what, async () => await read());

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.ListedName, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.DividendEvent, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.FundamentalReading, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.GateResult, Touch.Read),
            new StoreTouch(Store.FamilyResult, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.ForwardReturn, Touch.Read),
            new StoreTouch(Store.RulePick, Touch.Read),
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read),
            new StoreTouch(Store.ListRule, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.HeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.IndexFamilyNight, Touch.Read),
            new StoreTouch(Store.IndexFamilyTrade, Touch.Read),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read),
            new StoreTouch(Store.DipNight, Touch.Read),
            new StoreTouch(Store.QualityNight, Touch.Read),
            new StoreTouch(Store.QualityHolding, Touch.Read),
            new StoreTouch(Store.ImprovingTrade, Touch.Read),
            new StoreTouch(Store.TradeFill, Touch.Read),
            new StoreTouch(Store.AccountFill, Touch.Read),
            new StoreTouch(Store.RangeFill, Touch.Read),
            new StoreTouch(Store.OrderNews, Touch.Read),
            new StoreTouch(Store.StockDeal, Touch.Read),
            new StoreTouch(Store.TakenTrade, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.FilterVersion, Touch.Read),
            new StoreTouch(Store.LoopRule, Touch.Read),
            new StoreTouch(Store.LoopRuleYear, Touch.Read),
            new StoreTouch(Store.LoopProposal, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Read),
            new StoreTouch(Store.PromotionPress, Touch.Read),
            new StoreTouch(Store.PromotionSwap, Touch.Read),
            new StoreTouch(Store.TakeProfitDay, Touch.Read),
            new StoreTouch(Store.TakeProfitVariant, Touch.Read),
            new StoreTouch(Store.TakeProfitTrade, Touch.Read),
            new StoreTouch(Store.TakeProfitDecision, Touch.Read),
            new StoreTouch(Store.StopDay, Touch.Read),
            new StoreTouch(Store.StopVariant, Touch.Read),
            new StoreTouch(Store.StopTrade, Touch.Read),
            new StoreTouch(Store.JudgePick, Touch.Read),
            new StoreTouch(Store.JudgeRun, Touch.Read),
            new StoreTouch(Store.JudgePin, Touch.Read),
            new StoreTouch(Store.PickerVersion, Touch.Read),
            new StoreTouch(Store.PartnerPick, Touch.Read),
            new StoreTouch(Store.TrailStop, Touch.Read),
            new StoreTouch(Store.OrderChange, Touch.Read),
            new StoreTouch(Store.PlanState, Touch.Read),
            new StoreTouch(Store.TradeStory, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.NewsArticle, Touch.Read),
        ],
        Feeds: []);

    static DateOnly Day(string stored) => DateOnly.ParseExact(stored, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static double? Optional(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);

    // A connection to the store with the one function the reads name a member's company by, and no row of a strategy stopped nor,
    // for a page, of a setting replaced.
    SqliteConnection Open()
    {
        var connection = new SqliteConnection(OpenedBy(StoreConnection.For(databaseFile)));
        connection.Open();
        connection.CreateFunction("titled", (string? name) => Titled(name), isDeterministic: true);
        LeaveOut(connection, databaseFile);

        return connection;
    }

    // A member's company as every page names it: as the provider's symbol list spells it where the names refresh read one,
    // and otherwise the name the store held for it, in title case where it held it in capitals alone.
    // see: A member's company is named as the provider's symbol list spells it, read once a week outside the night
    public static string? Titled(string? name) =>
        name is null || name.Any(char.IsLower)
            ? name
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());

    // From 19.10 every trade is read with its fill: its result is the fill's, and the last six columns are the fill's price, its
    // session, none in the place of the mark, which the accounts' work sets from the trade's own buy, why a trade holds no fill,
    // which end of its plan it opened past and its edge; a trade with no row waits on its next session.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    // see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
    public static string Filled(string source, string alias, string index, string owner, string session) =>
        $"LEFT JOIN trade_fill f ON f.source = '{source}' AND f.index_code = {index} AND f.owner = {owner} AND f.ticker = {alias}.ticker AND f.session_date = {alias}.{session}";

    public const string FillColumns = "f.fill, f.filled_on, NULL, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.past, f.edge";

    // Why a trade that was bought ended, where its fill's row says so and its own table says nothing: one closed because its version
    // was replaced, and none for any other.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    const string ClosedAs = "CASE WHEN f.filled_on IS NOT NULL THEN f.reason END";

    // The fill's columns and the last one, why its comparison never comes.
    public const int FillWidth = 7;

    // Why a trade's comparison never comes, none while it holds one or waits on it: the fill worked it on no other stock, or
    // the trade's own table says so.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    static string Never(string own) =>
        $"CASE WHEN f.edge IS NOT NULL THEN NULL WHEN f.filled_on IS NOT NULL AND f.reason = '{ReplacedTrades.Closed}' THEN '{Uncompared.Replaced}' WHEN f.members = 0 THEN '{Uncompared.NoStock}'{own} END";

    static readonly string NoneRead = Never($" WHEN t.members IS NOT NULL AND t.benchmark IS NULL THEN '{Uncompared.NoStock}'");

    static readonly string NoCut = Never($" WHEN h.ended_on IS NOT NULL AND h.cut_return IS NULL THEN '{Uncompared.NoStock}'");

    // From 21.14 the session a swing trade was sold on, the open after the close its stop, its target or its trail
    // signalled, as the fill step wrote it; none while that sale waits on its open, so the trade is still held; and the
    // session it ended on where the fill step has not priced it again since.
    // see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
    public const string SoldOn = "CASE WHEN f.sold_on IS NOT NULL THEN f.sold_on WHEN t.ended_on IS NOT NULL AND f.result IS NULL AND f.filled_on IS NOT NULL THEN NULL ELSE t.ended_on END";

    // Each swing trade in one column order after its account and family: its stock, night, place, close, stop, end, result
    // at its fill, target, the distance it trails, cap, round trip, the exit of the menu it is walked under and its stop's
    // distance in typical moves, the close its exit fired on, the reason its table stored for its end and whether a stored plan
    // is what sells it, a column a table keeps none of read as none.
    static readonly string FamilyTradesOn = $"SELECT t.candidate, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, {SoldOn}, f.result, t.target, NULL, t.cap, t.cost, t.exit, t.risk_moves, t.ended_on, {ClosedAs}, t.plan IS NOT NULL, {FillColumns}, {NoneRead} FROM family_trade t {Filled("family_trade", "t", "'GSPC'", "t.candidate", "session_date")} ORDER BY t.session_date, t.place;";

    static readonly string RulePicksKept = $"SELECT t.rule, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, {SoldOn}, f.result, t.target, NULL, t.cap, NULL, NULL, NULL, t.ended_on, {ClosedAs}, t.plan IS NOT NULL, {FillColumns}, {Never($" WHEN t.plan IS NULL THEN '{Uncompared.NoPlan}' WHEN t.members IS NOT NULL AND t.benchmark IS NULL THEN '{Uncompared.NoStock}'")} FROM rule_pick t {Filled("rule_pick", "t", "t.index_code", "t.rule", "session_date")} WHERE t.index_code = $index ORDER BY t.session_date, t.place;";

    static readonly string IndexFamilyTradesOn = $"SELECT t.family, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, {SoldOn}, f.result, t.target, t.trail, t.cap, t.cost, t.exit, t.risk_moves, t.ended_on, {ClosedAs}, 0, {FillColumns}, {NoneRead} FROM index_family_trade t {Filled("index_family_trade", "t", "t.index_code", "t.family", "session_date")} WHERE t.index_code = $index ORDER BY t.session_date, t.place;";

    static readonly string IndexRuleTradesOn = $"SELECT t.candidate, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, {SoldOn}, f.result, t.target, t.trail, t.cap, t.cost, t.exit, t.risk_moves, t.ended_on, {ClosedAs}, t.plan IS NOT NULL, {FillColumns}, {NoneRead} FROM index_rule_trade t {Filled("index_rule_trade", "t", "t.index_code", "t.candidate", "session_date")} WHERE t.index_code = $index ORDER BY t.session_date, t.place;";

    // Each holding in one column order after its account: its stock, rebalance, close, end, result at its fill, round
    // trip, sector, the reason its book sold it, the stop and take-profit its book's exit placed, the close its first half
    // sold at, the night the rules restart gave it the two where it did and where the take-profit came from, a book keeping no
    // round trip or selling no half read as none and a holding bought before its book placed them reading none of either. One closed
    // because its version was replaced ended the session its fill's row was sold on.
    // see: A book's half sale is read by every page, check and order off the holding it is stored on
    static readonly string PageBookOn = $"SELECT '', h.ticker, h.entered_on, h.entry_close, COALESCE(f.sold_on, h.ended_on), f.result, NULL, h.sector, h.reason, h.stop, h.take_profit, h.half_sold_on, h.exit_added_on, h.take_profit_from, {FillColumns}, {NoCut} FROM heavyweight_holding h {Filled("heavyweight_holding", "h", "'GSPC'", "''", "entered_on")} ORDER BY h.entered_on, h.sector, h.ticker;";

    static readonly string RuleBooksOn = $"SELECT h.candidate, h.ticker, h.entered_on, h.entry_close, COALESCE(f.sold_on, h.ended_on), f.result, NULL, h.sector, h.reason, h.stop, h.take_profit, h.half_sold_on, NULL, h.take_profit_from, {FillColumns}, {NoCut} FROM heavyweight_rule_holding h {Filled("heavyweight_rule_holding", "h", "'GSPC'", "h.candidate", "entered_on")} ORDER BY h.entered_on, h.sector, h.ticker;";

    static readonly string IndexBookOn = $"SELECT '', h.ticker, h.entered_on, h.entry_close, COALESCE(f.sold_on, h.ended_on), f.result, h.cost, h.sector, h.reason, h.stop, h.take_profit, NULL, h.exit_added_on, h.take_profit_from, {FillColumns}, {NoCut} FROM index_heavyweight_holding h {Filled("index_heavyweight_holding", "h", "h.index_code", "''", "entered_on")} WHERE h.index_code = $index ORDER BY h.entered_on, h.sector, h.ticker;";

    static readonly string IndexRuleBooksOn = $"SELECT h.candidate, h.ticker, h.entered_on, h.entry_close, COALESCE(f.sold_on, h.ended_on), f.result, h.cost, h.sector, h.reason, h.stop, h.take_profit, NULL, h.exit_added_on, h.take_profit_from, {FillColumns}, {NoCut} FROM index_heavyweight_rule_holding h {Filled("index_heavyweight_rule_holding", "h", "h.index_code", "h.candidate", "entered_on")} WHERE h.index_code = $index ORDER BY h.entered_on, h.sector, h.ticker;";

    // From 22.11 every holding of the quality family on an index, under its rule's name and the provisional rule's under
    // the page's list, in the holdings' column order with the book its rule keeps and the fill its own step stored at the
    // next open in the fills' place, its round trip read as a fraction of its buy and its edge in percentage points as one. One
    // closed because its version was replaced ended the session it was sold on, and an order of one that never bought says so.
    // see: A quality rule is registered as the family on its index and kept by the family's own step alone
    static readonly string QualityBooksOn =
        $"SELECT CASE WHEN h.rule = '{PaperBooks.Provisional}' THEN '{PageList} {QualityRule.Name}' ELSE h.rule END, h.ticker, h.chosen_on, h.buy_close, COALESCE(h.sold_on, h.ended_on), h.result, h.cost / 100.0, NULL, " +
        "CASE WHEN h.end_reason = 'open' THEN NULL ELSE h.end_reason END, " +
        "(SELECT json_extract(n.settings, '$.holdings') FROM quality_night n WHERE n.rule = h.rule AND n.index_code = h.index_code AND n.session_date = h.chosen_on), h.stop, h.take_profit, h.half_sold_on, h.exit_added_on, h.take_profit_from, " +
        $"h.fill, h.bought_on, (SELECT b.open FROM bar b WHERE b.ticker = h.ticker AND b.session_date = h.bought_on), CASE WHEN h.bought_on IS NULL AND h.end_reason = '{ReplacedTrades.Closed}' THEN h.end_reason END, NULL, h.edge / 100.0, " +
        $"CASE WHEN h.end_reason = '{ReplacedTrades.Closed}' THEN '{Uncompared.Replaced}' WHEN h.ended_on IS NOT NULL AND h.edge IS NULL THEN '{Uncompared.NoStock}' END " +
        "FROM quality_holding h WHERE h.index_code = $index ORDER BY h.chosen_on, h.ticker;";

    // From 22.15 every trade of the Fundamentals family on an index, under its rule's name and the provisional rule's under
    // the page's list, in the holdings' column order with no book size, the fill its own step stored at the next open in
    // the fills' place, its round trip read as a fraction of its buy and its edge in percentage points as one, and one closed because
    // its version was replaced read as Quality's is.
    // see: A Fundamentals rule is registered as the family on its index and kept by the family's own step alone
    static readonly string ImprovingBooksOn =
        $"SELECT CASE WHEN t.rule = '{PaperBooks.Provisional}' THEN '{PageList} {ImprovingRule.Name}' ELSE t.rule END, t.ticker, t.chosen_on, t.buy_close, COALESCE(t.sold_on, t.ended_on), t.result, t.cost / 100.0, NULL, " +
        "CASE WHEN t.end_reason = 'open' THEN NULL ELSE t.end_reason END, NULL, t.stop, t.take_profit, t.half_sold_on, t.exit_added_on, t.take_profit_from, " +
        $"t.fill, t.bought_on, (SELECT b.open FROM bar b WHERE b.ticker = t.ticker AND b.session_date = t.bought_on), CASE WHEN t.bought_on IS NULL AND t.end_reason = '{ReplacedTrades.Closed}' THEN t.end_reason END, NULL, t.edge / 100.0, " +
        $"CASE WHEN t.end_reason = '{ReplacedTrades.Closed}' THEN '{Uncompared.Replaced}' WHEN t.ended_on IS NOT NULL AND t.edge IS NULL THEN '{Uncompared.NoStock}' END " +
        "FROM improving_trade t WHERE t.index_code = $index ORDER BY t.chosen_on, t.ticker;";

    // From 22.3 every trade of the short-term dip on an index, under its rule's name and the provisional rule's under the
    // page's list, in the swing trades' column order with its time limit as its cap and the fill its own step stored at
    // the next open in the fills' place, its result at that fill and its round trip each in the risk its listing close set, and
    // its edge over the index's other stocks as the fill step worked it.
    // see: A dip rule is registered as the family on its index and kept by the dip's own step alone
    static readonly string DipTradesOn =
        $"SELECT CASE WHEN t.rule = '{PaperBooks.Provisional}' THEN '{PageList} {DipRule.Name}' ELSE t.rule END, '{DipRule.Name}', t.ticker, t.session_date, t.place, t.entry, t.stop, t.ended_on, t.result, NULL, NULL, t.time_limit, t.cost, NULL, t.risk_moves, NULL, t.end_reason, t.plan IS NOT NULL, " +
        "t.fill, t.bought_on, (SELECT b.open FROM bar b WHERE b.ticker = t.ticker AND b.session_date = t.bought_on), NULL, t.past, f.edge, " +
        $"{Never(string.Empty)} FROM dip_trade t {Filled("dip_trade", "t", "t.index_code", "t.rule", "session_date")} WHERE t.index_code = $index ORDER BY t.session_date, t.place;";

    // A stock's company as its newest membership row names it, and its typical move and 200-session average on the night.
    const string PaperStocksOn = @"
        SELECT t.value,
               COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = t.value), titled((SELECT m.name FROM membership m WHERE m.ticker = t.value ORDER BY m.observed_at DESC, m.rowid DESC LIMIT 1))),
               (SELECT i.value FROM indicator i WHERE i.ticker = t.value AND i.session_date = $night AND i.name = $typical),
               (SELECT i.value FROM indicator i WHERE i.ticker = t.value AND i.session_date = $night AND i.name = $average),
               (SELECT m.sector FROM membership m WHERE m.ticker = t.value ORDER BY m.observed_at DESC, m.rowid DESC LIMIT 1)
        FROM json_each($names) t;";

    // The newest per-rule test on an index, by the order the runs were written.
    const string RuleTestsOn = @"
        SELECT run_id, month, family, rule, standing, words, against, unit, units, blocks, adjusted, gate, stable, counted, better, trimmed, counts, passed, why, rule_left_out, change_left_out
        FROM loop_rule WHERE index_code = $index AND run_id = (SELECT run_id FROM loop_rule WHERE index_code = $index AND history = $history ORDER BY rowid DESC LIMIT 1)
        ORDER BY rowid;";

    const string RuleTestYearsOn = @"
        SELECT family, rule, year, complete, units, total, compared_units, compared_total
        FROM loop_rule_year WHERE index_code = $index AND run_id = $run_id ORDER BY family, rule, year;";

    const string MemberCostsOn = "SELECT ticker, session_date, cost, company_value FROM member_reading WHERE index_code = $index AND ticker IN (SELECT value FROM json_each($names));";

    // The counts a member reader would have read on a session: its newest fetch on or before the session's night.
    const string CountsBefore = @"
        SELECT period_end, filing_date, shares, basis_session, basis_close
        FROM reported_quarter
        WHERE ticker = $ticker AND fetched_at = (
            SELECT MAX(fetched_at) FROM reported_quarter WHERE ticker = $ticker AND session_date <= $session);";

    const string ClosesFrom = "SELECT ticker, session_date, close FROM bar WHERE session_date >= $from AND ticker IN (SELECT value FROM json_each($names));";

    const string TradedClosesFrom = "SELECT ticker, session_date, raw_close FROM bar WHERE raw_close IS NOT NULL AND session_date >= $from AND ticker IN (SELECT value FROM json_each($names));";

    const string OpensFrom = "SELECT ticker, session_date, open FROM bar WHERE session_date >= $from AND ticker IN (SELECT value FROM json_each($names));";

    const string DividendsAfter = "SELECT ticker, ex_date, COALESCE(unadjusted, amount) FROM dividend_event WHERE ex_date > $after AND COALESCE(currency, 'USD') = 'USD' AND ticker IN (SELECT value FROM json_each($names)) ORDER BY ticker, ex_date;";

    const string SessionsFrom = "SELECT DISTINCT session_date FROM bar WHERE session_date >= $from ORDER BY session_date;";

    const string FundClosesFrom = "SELECT session_date, close FROM market_bar WHERE series = $series AND session_date >= $from;";

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static decimal? PriceAt(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : Money.FromStorage(reader.GetString(at));

    static DateOnly? DayAt(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : Day(reader.GetString(at));

    // Whether a book's take-profit sells half, read off where its step stored it came from.
    static bool HalfFrom(SqliteDataReader reader, int at) => !reader.IsDBNull(at) && Core.Loop.TakeProfit.IsHalf(reader.GetString(at));

    // Every trade the registered rules' lists and books on an index kept, and the page's own lists on every index but
    // the S&P 500's swing families, whose page list is read from the picks: an S&P 400's or 600's families and the
    // fundamentals-first family on every index, and each index's own book of sector heavyweights. Each order its range or the news
    // kept its account from is read as the account holds it on the night given, or now where none is.
    public async Task<IReadOnlyList<PaperRow>> PaperRowsAsync(string index, DateOnly? on = null)
    {
        var rows = new List<PaperRow>();
        var large = index == "GSPC";

        await using var connection = Open();

        async Task ReadAsync(string sql, Func<SqliteDataReader, PaperRow?> read)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = sql;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (read(reader) is { } row)
                {
                    rows.Add(row);
                }
            }
        }

        static PaperRow Fill(SqliteDataReader reader, PaperRow row)
        {
            var at = reader.FieldCount - FillWidth;

            return row with
            {
                Fill = PriceAt(reader, at),
                FilledOn = DayAt(reader, at + 1),
                MarkedFrom = PriceAt(reader, at + 2),
                Unfilled = reader.IsDBNull(at + 3) ? null : reader.GetString(at + 3),
                Past = reader.IsDBNull(at + 4) ? null : reader.GetString(at + 4),
                Edge = Optional(reader, at + 5),
                Uncompared = reader.IsDBNull(at + 6) ? null : reader.GetString(at + 6),
            };
        }

        static PaperRow Swing(SqliteDataReader reader, string account) =>
            Fill(reader, new(account, reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)), reader.GetInt32(4), Money.FromStorage(reader.GetString(5)), PriceAt(reader, 6), DayAt(reader, 7), Optional(reader, 8), false, Optional(reader, 12), null)
            {
                Target = PriceAt(reader, 9),
                Trail = PriceAt(reader, 10),
                Cap = reader.IsDBNull(11) ? null : reader.GetInt32(11),
                Exit = reader.IsDBNull(13) ? null : reader.GetInt32(13),
                RiskMoves = Optional(reader, 14),
                FiredOn = DayAt(reader, 15),
                Ending = PaperRow.EndingOf(reader.IsDBNull(16) ? null : reader.GetString(16)),
                UnderPlan = reader.GetInt32(17) == 1,
            });

        // A holding's stop and take-profit as its book's exit placed them, which every page draws it sold by.
        // see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
        // see: A book holding's stop and take-profit sell at the close past them, and its order line says so
        static PaperRow Holding(SqliteDataReader reader, string account) =>
            Fill(reader, new(account, HeavyweightRule.Name, reader.GetString(1), Day(reader.GetString(2)), 0, Money.FromStorage(reader.GetString(3)), null, DayAt(reader, 4), Optional(reader, 5), true, null, Optional(reader, 6))
            {
                Sector = reader.IsDBNull(7) ? null : reader.GetString(7),
                Reason = reader.IsDBNull(8) ? null : reader.GetString(8),
                ExitStop = PriceAt(reader, 9),
                Target = PriceAt(reader, 10),
                HalfSoldOn = DayAt(reader, 11),
                ExitAddedOn = DayAt(reader, 12),
                TakesHalf = HalfFrom(reader, 13),
            });

        if (large)
        {
            await ReadAsync(FamilyTradesOn, reader => Swing(reader, reader.GetString(0)));
            await ReadAsync(RulePicksKept, reader => Swing(reader, reader.GetString(0)));
            await ReadAsync(PageBookOn, reader => Holding(reader, PageList + " " + HeavyweightRule.Name));
            await ReadAsync(RuleBooksOn, reader => Holding(reader, reader.GetString(0)));
        }
        else
        {
            await ReadAsync(IndexRuleTradesOn, reader => Swing(reader, reader.GetString(0)));
            await ReadAsync(IndexBookOn, reader => Holding(reader, PageList + " " + HeavyweightRule.Name));
            await ReadAsync(IndexRuleBooksOn, reader => Holding(reader, reader.GetString(0)));
        }

        await ReadAsync(IndexFamilyTradesOn, reader =>
            large && reader.GetString(0) != FundamentalsRule.Name
                ? null
                : Swing(reader, PageList + " " + reader.GetString(0)));

        await ReadAsync(DipTradesOn, reader => Swing(reader, reader.GetString(0)));

        await ReadAsync(QualityBooksOn, reader => Fill(reader, new(reader.GetString(0), QualityRule.Name, reader.GetString(1), Day(reader.GetString(2)), 0, Money.FromStorage(reader.GetString(3)), null, DayAt(reader, 4), Optional(reader, 5), true, null, Optional(reader, 6))
        {
            Reason = reader.IsDBNull(8) ? null : reader.GetString(8),
            BookSize = reader.IsDBNull(9) ? null : reader.GetInt32(9),
            ExitStop = PriceAt(reader, 10),
            Target = PriceAt(reader, 11),
            HalfSoldOn = DayAt(reader, 12),
            ExitAddedOn = DayAt(reader, 13),
            TakesHalf = HalfFrom(reader, 14),
        }));

        // A holding's stop and take-profit as its exit placed them, which its orders name.
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        await ReadAsync(ImprovingBooksOn, reader => Fill(reader, new(reader.GetString(0), ImprovingRule.Name, reader.GetString(1), Day(reader.GetString(2)), 0, Money.FromStorage(reader.GetString(3)), null, DayAt(reader, 4), Optional(reader, 5), true, null, Optional(reader, 6))
        {
            Reason = reader.IsDBNull(8) ? null : reader.GetString(8),
            Target = PriceAt(reader, 11),
            ExitStop = PriceAt(reader, 10),
            HalfSoldOn = DayAt(reader, 12),
            ExitAddedOn = DayAt(reader, 13),
            TakesHalf = HalfFrom(reader, 14),
        }));

        var night = on ?? DateOnly.MaxValue;
        var ranged = await RangedOnAsync(night);
        var held = await HeldOnAsync(night);

        // An order its range moved is read first, since the news holds back the buy its range made.
        PaperRow AsItsAccounts(PaperRow row)
        {
            var own = row.Book && ranged.TryGetValue((index, row.Account, row.Ticker, row.Bought), out var moved) ? moved.InItsRange(row) : row;

            return held?.Over(index, own) ?? own;
        }

        return await EndedOnTheirClosesAsync(connection, held is null && ranged.Count == 0 ? rows : [.. rows.Select(AsItsAccounts)]);
    }

    // The rows with each trade no plan sells told how it ended by the close its exit fired on, as the close traded on its night's
    // shares, the scale its stop and its target are stored on.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    static async Task<IReadOnlyList<PaperRow>> EndedOnTheirClosesAsync(SqliteConnection connection, IReadOnlyList<PaperRow> rows)
    {
        PaperRow[] read = [.. rows.Where(row => row.EndsOnItsClose)];

        if (read.Length == 0)
        {
            return rows;
        }

        var stored = await ClosesStoredAsync(connection, read.Min(row => row.Bought), read.Max(row => row.FiredOn!.Value), read.Select(row => row.Ticker));

        return [.. rows.Select(row => row.EndsOnItsClose && stored.TryGetValue(row.Ticker, out var closes)
            && OnNightShares(closes, row.Bought).FirstOrDefault(one => one.Session == row.FiredOn) is { Close: > 0 } fired
                ? row.EndedAt(Core.Prices.Statistic.ToPrice(fired.Close))
                : row)];
    }

    // Each stock's company, typical move and 200-session average on the night, keyed by the stock; a stock the store holds
    // none of reads none of each.
    public async Task<IReadOnlyDictionary<string, PaperStockRow>> PaperStocksAsync(IReadOnlyList<string> tickers, DateOnly night)
    {
        var read = new Dictionary<string, PaperStockRow>(StringComparer.Ordinal);

        if (tickers.Count == 0)
        {
            return read;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PaperStocksOn;
        command.Parameters.AddWithValue("$names", System.Text.Json.JsonSerializer.Serialize(tickers.Distinct(StringComparer.Ordinal).ToArray()));
        command.Parameters.AddWithValue("$night", Stamp(night));
        command.Parameters.AddWithValue("$typical", EquityBrief.Core.Indicators.IndicatorSeries.Atr14);
        command.Parameters.AddWithValue("$average", EquityBrief.Core.Indicators.IndicatorSeries.Sma200);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var ticker = reader.GetString(0);

            read[ticker] = new PaperStockRow(ticker, reader.IsDBNull(1) ? null : reader.GetString(1), Optional(reader, 2), Optional(reader, 3), Core.Families.GicsSectors.On(ticker, reader.IsDBNull(4) ? null : reader.GetString(4), night));
        }

        return read;
    }

    // Every change the monthly run's tester passed on an index stating a change, oldest first.
    // see: A variant that came from a change the monthly run passed is named as such, with the run's result where no per-rule test reads it
    public async Task<IReadOnlyList<Core.Loop.LoopPass>> LoopPassesAsync(string index)
    {
        var passes = new List<Core.Loop.LoopPass>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT run_id, index_code, family, proposal, words, better, counted, adjusted, change FROM loop_proposal WHERE passed = 1 AND index_code = $index AND change IS NOT NULL ORDER BY run_id, proposal;";
        command.Parameters.AddWithValue("$index", index);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            passes.Add(new Core.Loop.LoopPass(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(0),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                Optional(reader, 7),
                Core.Loop.LoopPass.HooksOf(reader.GetString(8))));
        }

        return passes;
    }

    // An index's newest per-rule test and its test years, none where no test has run on it; from 23.7 over the standing
    // history unless the long one is asked for.
    public async Task<(IReadOnlyList<RuleTestRow> Rules, IReadOnlyList<RuleTestYearRow> Years)> RuleTestsAsync(string index, string history = Core.Loop.LongTest.Standing)
    {
        var rules = new List<RuleTestRow>();
        var years = new List<RuleTestYearRow>();

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = RuleTestsOn;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$history", history);

            await using var reader = await command.ExecuteReaderAsync();

            static bool? Flag(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetInt64(at) == 1;

            static int? Whole(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetInt32(at);

            while (await reader.ReadAsync())
            {
                rules.Add(new RuleTestRow(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.GetString(7),
                    Whole(reader, 8),
                    Whole(reader, 9),
                    Optional(reader, 10),
                    Flag(reader, 11),
                    Flag(reader, 12),
                    Whole(reader, 13),
                    Whole(reader, 14),
                    Optional(reader, 15),
                    Flag(reader, 16),
                    reader.GetInt64(17) == 1,
                    reader.IsDBNull(18) ? null : reader.GetString(18))
                {
                    LeftOut = Core.Loop.LeftOutCounts.Of(Whole(reader, 19), Whole(reader, 20)),
                });
            }
        }

        if (rules.Count == 0)
        {
            return (rules, years);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = RuleTestYearsOn;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$run_id", rules[0].RunId);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                years.Add(new RuleTestYearRow(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt64(3) == 1, reader.GetInt32(4), reader.GetDouble(5), reader.GetInt32(6), reader.GetDouble(7)));
            }
        }

        return (rules, years);
    }

    // Each member's cost in per cent of the buy and its company value on each session a trade was bought on, from the
    // member readings where the night kept them, and otherwise the value as the member reader reads it, from the count
    // its newest fetch on the session's night filed and the close that count is stated against, with no cost; none
    // where neither is read. Keyed by the stock and the session.
    public async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), (double? Cost, decimal? Value)>> MemberCostsAsync(string index, IReadOnlyList<(string Ticker, DateOnly Session)> bought)
    {
        var read = new Dictionary<(string, DateOnly), (double?, decimal?)>();

        if (bought.Count == 0)
        {
            return read;
        }

        var names = bought.Select(one => one.Ticker).Distinct(StringComparer.Ordinal).ToArray();

        await using var connection = Open();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = MemberCostsOn;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$names", System.Text.Json.JsonSerializer.Serialize(names));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                read[(reader.GetString(0), Day(reader.GetString(1)))] = (Optional(reader, 2), PriceAt(reader, 3));
            }
        }

        var closes = await ClosesAsync(names, bought.Min(one => one.Session).AddYears(-2));

        foreach (var (ticker, session) in bought.Distinct())
        {
            if (read.ContainsKey((ticker, session)) || !closes.TryGetValue((ticker, session), out var close))
            {
                continue;
            }

            var counts = new List<FiledCount>();
            (decimal Close, DateOnly Session)? basis = null;

            await using var command = connection.CreateCommand();

            command.CommandText = CountsBefore;
            command.Parameters.AddWithValue("$ticker", ticker);
            command.Parameters.AddWithValue("$session", Stamp(session));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (!reader.IsDBNull(3) && !reader.IsDBNull(4))
                {
                    basis = (Money.FromStorage(reader.GetString(4)), Day(reader.GetString(3)));
                }

                if (!reader.IsDBNull(1) && !reader.IsDBNull(2) && !reader.IsDBNull(3))
                {
                    counts.Add(new FiledCount(Day(reader.GetString(0)), Day(reader.GetString(1)), Money.FromStorage(reader.GetString(2)), Day(reader.GetString(3))));
                }
            }

            read[(ticker, session)] = (null, basis is { } held
                ? CompanyValue.Tonight(session, close, counts, held.Close, closes.TryGetValue((ticker, held.Session), out var then) ? then : null)
                : null);
        }

        return read;
    }

    // Each stock's closes on the bar store's sessions from a day on, keyed by the stock and the session.
    public Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> ClosesAsync(IReadOnlyList<string> tickers, DateOnly from) => ClosesOfAsync(ClosesFrom, tickers, from);

    // Each stock's close as it traded on the bar store's sessions from a day on, where the store holds one.
    // see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
    public Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> TradedClosesAsync(IReadOnlyList<string> tickers, DateOnly from) => ClosesOfAsync(TradedClosesFrom, tickers, from);

    // Each stock's dividends kept with an ex-dividend date after a day, oldest first: what a share was paid on that date, before any
    // split since, and the amount as restated where no such figure was kept. One the provider states in another currency is left
    // out, since every account is in dollars.
    // see: Paper trades count their dividends as the funds do
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly On, decimal AShare)>>> DividendsAsync(IReadOnlyCollection<string> tickers, DateOnly after)
    {
        var paid = new Dictionary<string, List<(DateOnly On, decimal AShare)>>(StringComparer.Ordinal);

        if (tickers.Count > 0)
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();

            command.CommandText = DividendsAfter;
            command.Parameters.AddWithValue("$after", Stamp(after));
            command.Parameters.AddWithValue("$names", System.Text.Json.JsonSerializer.Serialize(tickers));

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                (paid.TryGetValue(reader.GetString(0), out var list) ? list : paid[reader.GetString(0)] = []).Add((Day(reader.GetString(1)), Money.FromStorage(reader.GetString(2))));
            }
        }

        return paid.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(DateOnly, decimal)>)pair.Value, StringComparer.Ordinal);
    }

    // The stored opens of the stocks and sessions given, read by their earliest session and the stocks named.
    // see: A closed trade is drawn at the prices it traded at and its result is worked from them
    public async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> OpensAsync(IReadOnlyList<(string Ticker, DateOnly Session)> sessions)
    {
        if (sessions.Count == 0)
        {
            return new Dictionary<(string, DateOnly), decimal>();
        }

        var asked = sessions.ToHashSet();
        var opens = await ClosesOfAsync(OpensFrom, [.. sessions.Select(one => one.Ticker).Distinct(StringComparer.Ordinal)], sessions.Min(one => one.Session));

        return opens.Where(pair => asked.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    async Task<IReadOnlyDictionary<(string Ticker, DateOnly Session), decimal>> ClosesOfAsync(string query, IReadOnlyList<string> tickers, DateOnly from)
    {
        var closes = new Dictionary<(string, DateOnly), decimal>();

        if (tickers.Count == 0)
        {
            return closes;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = query;
        command.Parameters.AddWithValue("$from", Stamp(from));
        command.Parameters.AddWithValue("$names", System.Text.Json.JsonSerializer.Serialize(tickers));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            closes[(reader.GetString(0), Day(reader.GetString(1)))] = Money.FromStorage(reader.GetString(2));
        }

        return closes;
    }

    // The bar store's sessions from a day on, in order.
    public Task<IReadOnlyList<DateOnly>> SessionsFromAsync(DateOnly from) =>
        OnceAsync("paper-sessions|" + Stamp(from), () => ReadSessionsFromAsync(from));

    async Task<IReadOnlyList<DateOnly>> ReadSessionsFromAsync(DateOnly from)
    {
        var sessions = new List<DateOnly>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = SessionsFrom;
        command.Parameters.AddWithValue("$from", Stamp(from));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            sessions.Add(Day(reader.GetString(0)));
        }

        return sessions;
    }

    // A fund's closes from a day on, by session.
    public async Task<IReadOnlyDictionary<DateOnly, decimal>> FundClosesAsync(string series, DateOnly from)
    {
        var closes = new Dictionary<DateOnly, decimal>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FundClosesFrom;
        command.Parameters.AddWithValue("$series", series);
        command.Parameters.AddWithValue("$from", Stamp(from));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            closes[Day(reader.GetString(0))] = Money.FromStorage(reader.GetString(1));
        }

        return closes;
    }

    // From 21.9 the two readings a graded exposure is read from on each night given, the index's breadth and the VIX's
    // close over its median, as the ledger's setups of the index on that session hold them, which every member shares; a
    // night the ledger holds no setup with a breadth for is left out.
    // see: A breakout's or a drift's graded exposure stands in its market check's place as a variant, and a night it holds one switch sizes its trades at half
    static readonly string ExposureNight =
        $"SELECT {EquityBrief.Core.Ledger.LedgerReadings.All[EquityBrief.Core.Ledger.LedgerReadings.BreadthPlace].Column}, {EquityBrief.Core.Ledger.LedgerReadings.All[EquityBrief.Core.Ledger.LedgerReadings.VixOverMedianPlace].Column} "
        + $"FROM setup WHERE index_code = $index AND settled IN (0, 1) AND session_date = $night AND {EquityBrief.Core.Ledger.LedgerReadings.All[EquityBrief.Core.Ledger.LedgerReadings.BreadthPlace].Column} IS NOT NULL LIMIT 1;";

    public async Task<IReadOnlyDictionary<DateOnly, (double? Breadth, double? VixOverMedian)>> ExposureNightsAsync(string index, IReadOnlyList<DateOnly> nights)
    {
        var read = new Dictionary<DateOnly, (double?, double?)>();

        if (nights.Count == 0)
        {
            return read;
        }

        await using var connection = Open();

        foreach (var night in nights.Distinct())
        {
            await using var command = connection.CreateCommand();

            command.CommandText = ExposureNight;
            command.Parameters.AddWithValue("$index", index);
            command.Parameters.AddWithValue("$night", Stamp(night));

            await using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                read[night] = (reader.IsDBNull(0) ? null : reader.GetDouble(0), reader.IsDBNull(1) ? null : reader.GetDouble(1));
            }
        }

        return read;
    }
}
