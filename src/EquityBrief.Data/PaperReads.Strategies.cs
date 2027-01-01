using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Returns;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Data;

// The strategies' own trades and holdings as the pages read them beside the accounts: a live strategy's as its account holds it, each
// order the news kept it from as the account step stored it, and a variant's, a base list's and a rule's record as their own tables
// do. No page asks for a buy or a sale any other way.
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
// see: Each strategy runs on paper without the news check beside its account
public sealed partial class PaperReads
{
    static string? TextAt(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetString(at);

    // Each row a query answers, as it is read.
    async Task<IReadOnlyList<T>> RowsOfAsync<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object Value)[] asked)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in asked)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<T>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    // A strategy's rows on a night as its account holds them. An order that ended with nothing bought is no holding of a book's, and
    // answers none. A book whose own step buys at any open gives as well how a row reads bought in its order's range, which every rule
    // of it buys by and which is read before the news.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    async Task<IReadOnlyList<T>> AsHeldAsync<T>(
        IReadOnlyList<T> rows, DateOnly on, Func<T, (string Index, string Owner, string Family, string Ticker, DateOnly Listed, DateOnly? Bought)> order, Func<HeldFill, T, T?> over, Func<HeldFill, T, T?>? inItsRange = null)
        where T : class
    {
        if (inItsRange is not null && await RangedOnAsync(on) is { Count: > 0 } ranged)
        {
            T? Ranged(T row)
            {
                var (index, owner, _, ticker, listed, _) = order(row);

                return ranged.TryGetValue((index, owner, ticker, listed), out var own) ? inItsRange(own, row) : row;
            }

            rows = [.. rows.Select(Ranged).OfType<T>()];
        }

        if (await HeldOnAsync(on) is not { } held)
        {
            return rows;
        }

        T? Read(T row)
        {
            var (index, owner, family, ticker, listed, bought) = order(row);

            return PaperBooks.IsTheAccounts(index, owner, family) && held.Of(index, owner, family, ticker, listed, bought) is { } own ? over(own, row) : row;
        }

        return [.. rows.Select(Read).OfType<T>()];
    }

    // An open holding's growth carried from its fill rather than its buy's close: its growth less the gap over that close,
    // so its return so far is the one a holding bought at the open has made; none before it is filled.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    static double? GrowthAtFill(double? growth, decimal? fill, decimal entry) =>
        growth is { } carried && fill is { } paid && entry > 0m ? carried - Statistic.FromRatio((paid - entry) / entry) : null;

    // What a stock's close grew by from one night to the night asked of, none where the store holds either without a close: a holding
    // its account bought on a later morning than its strategy is carried by no book.
    async Task<Func<string, DateOnly, double?>> GrownByAsync(IReadOnlyList<(string Ticker, DateOnly From)> holdings, DateOnly on)
    {
        if (holdings.Count == 0)
        {
            return (_, _) => null;
        }

        var closes = await ClosesAsync([.. holdings.Select(one => one.Ticker)], holdings.Min(one => one.From));

        return (ticker, from) => closes.TryGetValue((ticker, from), out var first) && first > 0m && closes.TryGetValue((ticker, on), out var last) ? Statistic.FromRatio(last / first) : null;
    }

    // Whether the S&P 500's or another index's heavyweights were carried past a night by a later night's step, so what each
    // stood at on the night is stored for that later night alone.
    public async Task<bool> HeavyweightsCarriedPastAsync(string index, DateOnly night) =>
        (await RowsOfAsync(
            index == "GSPC"
                ? "SELECT EXISTS (SELECT 1 FROM heavyweight_holding WHERE entered_on <= $on AND through > $on);"
                : "SELECT EXISTS (SELECT 1 FROM index_heavyweight_holding WHERE index_code = $index AND entered_on <= $on AND through > $on);",
            reader => reader.GetInt64(0) == 1,
            ("$index", index), ("$on", Stamp(night))))[0];

    // From the operator's order of 2026-11-14 the open trade a held card's stock is held on, its family's live rule's before
    // another's: its fill as the fill step priced it, and its stop and sale, each placed from that fill where a plan bought it.
    // From the operator's correction of 2026-11-23 the live rule's trade is read first by its name, so a background version's
    // trade filled at the open never stands for the live rule's order still waiting.
    // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
    // The card is its night's, so a buy or an ending of a later session is not read: the order still waited that night.
    // see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
    const string HeldTrade = @"
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.candidate, 1, length($live)) = $live AS live, t.candidate, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM family_trade t
        LEFT JOIN trade_fill f ON f.source = 'family_trade' AND f.index_code = 'GSPC' AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE $index = 'GSPC' AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.candidate, 1, length($live)) = $live AS live, t.candidate, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM index_rule_trade t
        LEFT JOIN trade_fill f ON f.source = 'index_rule_trade' AND f.index_code = t.index_code AND f.owner = t.candidate AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, t.target, t.plan, f.fill, f.filled_on, substr(t.rule, 1, length($live)) = $live AS live, t.rule, CASE WHEN f.filled_on IS NULL THEN f.reason END, f.filled_at, t.cap FROM rule_pick t
        LEFT JOIN trade_fill f ON f.source = 'rule_pick' AND f.index_code = t.index_code AND f.owner = t.rule AND f.ticker = t.ticker AND f.session_date = t.session_date
        WHERE t.index_code = $index AND t.ticker = $ticker AND t.family = $family AND t.session_date = $night
        UNION ALL
        SELECT t.stop, NULL, t.plan, t.fill, t.bought_on, substr(t.rule, 1, length($live)) = $live AS live, t.rule, NULL, NULL, NULL FROM dip_trade t
        WHERE t.index_code = $index AND t.ticker = $ticker AND $family = 'dip' AND t.session_date = $night
        ORDER BY live DESC, candidate
        LIMIT 1;
    ";

    public async Task<HeldTradeFigures?> HeldTradeAsync(string index, string family, string ticker, DateOnly night, DateOnly drawn)
    {
        var found = await RowsOfAsync(
            HeldTrade,
            reader => (
                Stop: PriceAt(reader, 0), Target: PriceAt(reader, 1), Plan: TextAt(reader, 2), Fill: PriceAt(reader, 3), FilledOn: DayAt(reader, 4),
                Owner: reader.GetString(6), Ended: TextAt(reader, 7), Written: TextAt(reader, 8), Cap: reader.IsDBNull(9) ? (int?)null : reader.GetInt32(9)),
            ("$live", FamilyRecords.LivePrefix), ("$index", index), ("$ticker", ticker), ("$family", family), ("$night", Stamp(night)));

        if (found.Count == 0)
        {
            return null;
        }

        var (stop, target, plan, fill, filledOn, owner, ended, written, cap) = found[0];

        if (filledOn > drawn)
        {
            (fill, filledOn) = (null, null);
        }

        var order = plan is null ? null : PlanOrder.FromJson(plan);

        if (ended is not null && order is not null && !order.PlacesNoPrice() && PlannedTrades.EndedUnfilledOn(night, order, ended, WrittenFor(written!)) > drawn)
        {
            ended = null;
        }

        if (PaperBooks.IsTheAccounts(index, owner, family) && (await HeldOnAsync(drawn))?.Of(index, owner, family, ticker, night, filledOn) is { } own)
        {
            (fill, filledOn, ended) = (own.Fill, own.FilledOn, own.State == HeldFill.Ended ? own.Reason : null);
        }

        // A plan places its stop and its sale from the fill.
        if (order is not null && fill is { } paid && PlanPoints.StopOf(order.Stop, Statistic.FromPrice(paid), order.RuleStop, order.ZoneStop, order.TypicalDay) is { } placed)
        {
            stop = Statistic.ToPrice(placed);
            // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
            target = TradeExit.Of(order, Statistic.FromPrice(paid), placed).First is { } first ? Statistic.ToPrice(first) : null;
        }

        return new HeldTradeFigures(fill, filledOn, stop, target) { Ended = ended, Cap = order?.Cap ?? cap };
    }

    // The picks every variant kept on a night: the swing filter's variants' own, and each registered breakout, drift or
    // index rule's list as its recorder kept it, each with its plan.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    const string RulePicksOn = @"
        SELECT rule, ticker, session_date, place, entry, stop, target, reward_to_risk, why FROM rule_pick
        WHERE index_code = $index AND session_date = $on
        UNION ALL
        SELECT candidate, ticker, session_date, place, entry, stop, target, reward_to_risk, '{}' FROM family_trade
        WHERE $index = 'GSPC' AND session_date = $on
        UNION ALL
        SELECT candidate, ticker, session_date, place, entry, stop, target, reward_to_risk, '{}' FROM index_rule_trade
        WHERE index_code = $index AND session_date = $on
        ORDER BY 1, 4;
    ";

    public Task<IReadOnlyList<RulePickRow>> RulePicksAsync(string index, DateOnly on) =>
        RowsOfAsync(
            RulePicksOn,
            reader => new RulePickRow(
                reader.GetString(0), reader.GetString(1), Day(reader.GetString(2)), reader.GetInt32(3),
                Money.FromStorage(reader.GetString(4)), Money.FromStorage(reader.GetString(5)), PriceAt(reader, 6), Optional(reader, 7), reader.GetString(8)),
            ("$index", index), ("$on", Stamp(on)));

    // Every trade an index's list kept on or before a night, its end read only where it ended by the night. Its result is its fill's
    // at the next session's open, with that fill. It is a base list's, which no account buys by.
    static readonly string IndexTradesUpTo = $@"
        SELECT t.index_code, t.family, t.ticker, t.session_date, t.place, t.entry, t.stop, t.target, t.trail, t.cap,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN t.cost END,
               CASE WHEN f.filled_on <= $on THEN f.fill END, CASE WHEN f.filled_on IS NULL THEN f.reason END,
               CASE WHEN t.ended_on <= $on THEN (SELECT b.close FROM bar b WHERE b.ticker = t.ticker AND b.session_date = t.ended_on) END,
               CASE WHEN f.sold_on <= $on THEN f.sale END
        FROM index_family_trade t
        {Filled("index_family_trade", "t", "t.index_code", "t.family", "session_date")}
        WHERE t.index_code = $index AND t.session_date <= $on
        ORDER BY t.session_date DESC, t.place, t.ticker;
    ";

    public Task<IReadOnlyList<IndexTradeRow>> IndexTradesAsync(string index, DateOnly on) =>
        RowsOfAsync(
            IndexTradesUpTo,
            reader => new IndexTradeRow(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), Day(reader.GetString(3)), reader.GetInt32(4),
                Money.FromStorage(reader.GetString(5)), Money.FromStorage(reader.GetString(6)), PriceAt(reader, 7), PriceAt(reader, 8), reader.GetInt32(9),
                DayAt(reader, 10), Optional(reader, 11), Optional(reader, 12), PriceAt(reader, 13), TextAt(reader, 14), PriceAt(reader, 15), PriceAt(reader, 16)),
            ("$index", index), ("$on", Stamp(on)));

    // Every trade the dip's page list kept on an index on or before a night, its fill read where it was bought by the
    // night and its end, its result and its cost only where it ended by the night; each under the rule its night's card
    // was drawn by, the provisional rule's before a freeze and the live rule's after it.
    // see: A dip rule is registered as the family on its index and kept by the dip's own step alone
    const string DipTradesUpTo = @"
        SELECT t.index_code, t.ticker, t.session_date, t.place, t.entry, t.stop, t.time_limit,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN t.result END,
               CASE WHEN t.ended_on <= $on THEN t.cost END,
               CASE WHEN t.bought_on <= $on THEN t.fill END,
               CASE WHEN t.bought_on <= $on THEN t.bought_on END,
               t.rule
        FROM dip_trade t
        WHERE t.index_code = $index AND t.session_date <= $on
          AND t.rule = COALESCE((SELECT json_extract(n.settings, '$.rule') FROM dip_night n WHERE n.index_code = t.index_code AND n.session_date = t.session_date), 'provisional')
        ORDER BY t.session_date DESC, t.place, t.ticker;
    ";

    // Every trade the dip's page list kept on an index on or before a night, newest first, in the shape an index family's
    // trade is read in: bought at its fill where its next session is stored, its result at the open and its cost each in
    // the risk its listing close set. An order its account never bought stays a row saying why, as its table keeps one.
    public async Task<IReadOnlyList<IndexTradeRow>> DipTradesAsync(string index, DateOnly on)
    {
        var rows = await RowsOfAsync(
            DipTradesUpTo,
            reader => new DipTrade(
                reader.GetString(12),
                DayAt(reader, 11),
                new IndexTradeRow(
                    reader.GetString(0), DipRule.Name, reader.GetString(1), Day(reader.GetString(2)), reader.GetInt32(3),
                    Money.FromStorage(reader.GetString(4)), Money.FromStorage(reader.GetString(5)), null, null, reader.GetInt32(6),
                    DayAt(reader, 7), Optional(reader, 8), Optional(reader, 9), PriceAt(reader, 10), reader.IsDBNull(10) ? TradeFills.Waiting : null)),
            ("$index", index), ("$on", Stamp(on)));
        var held = await AsHeldAsync(rows, on, trade => (index, trade.Rule, DipRule.Name, trade.Row.Ticker, trade.Row.Listed, trade.BoughtOn), (own, trade) => trade with { Row = own.Over(trade.Row) });

        return [.. held.Select(trade => trade.Row)];
    }

    sealed record DipTrade(string Rule, DateOnly? BoughtOn, IndexTradeRow Row);

    // Each trade a dip version kept on an index on a night, as a variant's picks are read when its tab is
    // chosen: its rule, its stock, its place, its buy and stop at the listing close and no target.
    const string DipVersionPicksOn = @"
        SELECT t.rule, t.ticker, t.session_date, t.place, t.entry, t.stop
        FROM dip_trade t
        WHERE t.index_code = $index AND t.session_date = $on
          AND t.rule <> COALESCE((SELECT json_extract(n.settings, '$.rule') FROM dip_night n WHERE n.index_code = t.index_code AND n.session_date = t.session_date), 'provisional')
        ORDER BY t.rule, t.place, t.ticker;
    ";

    // The picks each dip version kept on an index's night, which its tab draws when chosen.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    public Task<IReadOnlyList<RulePickRow>> DipVersionPicksAsync(string index, DateOnly on) =>
        RowsOfAsync(
            DipVersionPicksOn,
            reader => new RulePickRow(
                reader.GetString(0), reader.GetString(1), Day(reader.GetString(2)), reader.GetInt32(3),
                Money.FromStorage(reader.GetString(4)), Money.FromStorage(reader.GetString(5)), null, null, "Every step of this version passed tonight."),
            ("$index", index), ("$on", Stamp(on)));

    // Every holding an index's sector heavyweights bought on or before a night, its end read only where it ended by the
    // night, and its result and its size cut's at its fill at the next session's open, with that fill. It is the base book's,
    // which no account buys by.
    static readonly string IndexHoldingsUpTo = $@"
        SELECT h.index_code, h.ticker, h.entered_on, h.sector, h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.ended_on <= $on THEN h.cost END,
               h.lead,
               CASE WHEN h.through = $on THEN h.growth END,
               CASE WHEN f.filled_on <= $on THEN f.fill END,
               1,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.stop END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit_from END,
               CASE WHEN h.exit_added_on <= $on THEN h.exit_added_on END,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END
        FROM index_heavyweight_holding h
        {Filled("index_heavyweight_holding", "h", "h.index_code", "''", "entered_on")}
        WHERE h.index_code = $index AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    public Task<IReadOnlyList<IndexHoldingRow>> IndexHoldingsAsync(string index, DateOnly on) =>
        RowsOfAsync(IndexHoldingsUpTo, IndexHoldingOf, ("$index", index), ("$on", Stamp(on)));

    // Every holding a registered heavyweights rule of an index bought on or before a night, in its own book, its end read
    // only where it ended by the night; on the operator's answer of 2026-11-17 the live rule's with its stop, take-profit and
    // where it came from, and the night they were added at the rules restart where they were, a background version's not read.
    // see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step
    static readonly string IndexRuleHoldingsUpTo = $@"
        SELECT h.index_code, h.ticker, h.entered_on, h.sector, h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.ended_on <= $on THEN h.cost END,
               h.lead,
               CASE WHEN h.through = $on THEN h.growth END,
               CASE WHEN f.filled_on <= $on THEN f.fill END,
               CASE WHEN h.candidate LIKE '{FamilyRecords.LivePrefix}%' THEN 1 ELSE 0 END,
               CASE WHEN h.candidate LIKE '{FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.stop END,
               CASE WHEN h.candidate LIKE '{FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.take_profit END,
               CASE WHEN h.candidate LIKE '{FamilyRecords.LivePrefix}%' AND (h.exit_added_on IS NULL OR h.exit_added_on <= $on) THEN h.take_profit_from END,
               CASE WHEN h.candidate LIKE '{FamilyRecords.LivePrefix}%' AND h.exit_added_on <= $on THEN h.exit_added_on END,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END,
               CASE WHEN f.fill IS NULL THEN f.reason END, f.filled_at
        FROM index_heavyweight_rule_holding h
        {Filled("index_heavyweight_rule_holding", "h", "h.index_code", "h.candidate", "entered_on")}
        WHERE h.candidate = $candidate AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    public async Task<IReadOnlyList<IndexHoldingRow>> IndexRuleHoldingsAsync(string candidate, DateOnly on)
    {
        var stored = await RowsOfAsync(IndexRuleHoldingsUpTo, reader => (Row: IndexHoldingOf(reader), NeverBought: EndedOutsideItsRange(reader, 20, on)), ("$candidate", candidate), ("$on", Stamp(on)));
        var rows = await AsHeldAsync(
            [.. stored.Where(one => !one.NeverBought || !PaperBooks.IsTheAccounts(one.Row.Index, candidate, HeavyweightRule.Name)).Select(one => one.Row)],
            on,
            row => (row.Index, candidate, HeavyweightRule.Name, row.Ticker, row.EnteredOn, row.FilledOn),
            (own, row) => own.State == HeldFill.Ended ? null : own.Over(row));
        var grown = await GrownByAsync([.. rows.Where(row => row is { HeldOn: not null, Fill: not null, EndedOn: null }).Select(row => (row.Ticker, row.EnteredOn))], on);

        return
        [
            .. rows
                .Select(row => row is { HeldOn: not null, Fill: not null, EndedOn: null } ? row with { Growth = GrowthAtFill(grown(row.Ticker, row.EnteredOn), row.Fill, row.EntryClose) } : row)
                .OrderBy(row => row.EnteredOn),
        ];
    }

    // Whether an account's order on a book's stock had ended by a night with nothing bought, its price having opened outside its range,
    // read from why its fill bought nothing and when that was written. Such a stock is no holding of the account's.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static bool EndedOutsideItsRange(SqliteDataReader reader, int at, DateOnly on) =>
        TextAt(reader, at) is { } why
        && (why == BuyRanges.NotBoughtWords(BuyRanges.Above) || why == BuyRanges.NotBoughtWords(BuyRanges.Below))
        && WrittenFor(reader.GetString(at + 1)) <= on;

    static IndexHoldingRow IndexHoldingOf(SqliteDataReader reader)
    {
        var (entry, fill) = (Money.FromStorage(reader.GetString(4)), PriceAt(reader, 13));

        return new IndexHoldingRow(
            reader.GetString(0), reader.GetString(1), Day(reader.GetString(2)), reader.GetString(3), entry,
            DayAt(reader, 5), PriceAt(reader, 6), TextAt(reader, 7), Optional(reader, 8), Optional(reader, 9), Optional(reader, 10), Optional(reader, 11),
            GrowthAtFill(Optional(reader, 12), fill, entry), fill)
        {
            Exit = ExitOf(reader, 14),
            FilledOn = DayAt(reader, 19),
        };
    }

    // A holding's stop and take-profit read from the column given on, the flag saying whether its book's exits are read first.
    static HoldingExit ExitOf(SqliteDataReader reader, int at) =>
        reader.GetInt32(at) == 0 ? HoldingExit.None : new HoldingExit(true, PriceAt(reader, at + 1), PriceAt(reader, at + 2), TextAt(reader, at + 3), DayAt(reader, at + 4));

    // Every holding the sector heavyweights bought on or before a night, its end read only where it ended by the
    // night, so a holding that ended after it is read as open on it.
    static readonly string HeavyweightHoldingsUpTo = $@"
        SELECT h.ticker, h.entered_on, h.sector, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = h.ticker), titled(h.company)), h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.through = $on THEN h.growth END,
               CASE WHEN f.filled_on <= $on THEN f.fill END,
               1,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.stop END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit END,
               CASE WHEN h.exit_added_on IS NULL OR h.exit_added_on <= $on THEN h.take_profit_from END,
               CASE WHEN h.exit_added_on <= $on THEN h.exit_added_on END,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END,
               CASE WHEN f.fill IS NULL THEN f.reason END, f.filled_at
        FROM heavyweight_holding h
        {Filled("heavyweight_holding", "h", "'GSPC'", "''", "entered_on")}
        WHERE h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    // A registered heavyweights rule's own book as of a night, read as the page's book is, which its card draws when the
    // card's selector chooses it.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    static readonly string HeavyweightRuleHoldingsUpTo = $@"
        SELECT h.ticker, h.entered_on, h.sector, COALESCE((SELECT l.name FROM listed_name l WHERE l.ticker = h.ticker), titled(h.company)), h.entry_close,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN h.exit_close END,
               CASE WHEN h.ended_on <= $on THEN h.reason END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               CASE WHEN h.through = $on THEN h.growth END,
               CASE WHEN f.filled_on <= $on THEN f.fill END,
               0, NULL, NULL, NULL, NULL,
               CASE WHEN f.filled_on <= $on THEN f.filled_on END
        FROM heavyweight_rule_holding h
        {Filled("heavyweight_rule_holding", "h", "'GSPC'", "h.candidate", "entered_on")}
        WHERE h.candidate = $candidate AND h.entered_on <= $on
        ORDER BY h.entered_on, h.sector, h.ticker;
    ";

    // The sector heavyweights' holdings as of a night, which tonight's card and a name's page read: the page's book as its account
    // holds it, or a registered rule's own as its table does.
    // see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
    public async Task<IReadOnlyList<HeavyweightHoldingRow>> HeavyweightHoldingsAsync(DateOnly on, string? candidate = null)
    {
        if (candidate is not null)
        {
            return await RowsOfAsync(HeavyweightRuleHoldingsUpTo, HeavyweightHoldingOf, ("$candidate", candidate), ("$on", Stamp(on)));
        }

        var stored = await RowsOfAsync(HeavyweightHoldingsUpTo, reader => (Row: HeavyweightHoldingOf(reader), NeverBought: EndedOutsideItsRange(reader, 18, on)), ("$on", Stamp(on)));
        var rows = await AsHeldAsync(
            [.. stored.Where(one => !one.NeverBought).Select(one => one.Row)],
            on,
            row => ("GSPC", PageList + " " + HeavyweightRule.Name, HeavyweightRule.Name, row.Ticker, row.EnteredOn, row.FilledOn),
            (own, row) => own.State == HeldFill.Ended ? null : own.Over(row));
        var grown = await GrownByAsync([.. rows.Where(row => row is { HeldOn: not null, Fill: not null, EndedOn: null }).Select(row => (row.Ticker, row.EnteredOn))], on);

        return
        [
            .. rows
                .Select(row => row is { HeldOn: not null, Fill: not null, EndedOn: null } ? row with { Growth = GrowthAtFill(grown(row.Ticker, row.EnteredOn), row.Fill, row.EntryClose) } : row)
                .OrderBy(row => row.EnteredOn),
        ];
    }

    static HeavyweightHoldingRow HeavyweightHoldingOf(SqliteDataReader reader)
    {
        var (entry, fill) = (Money.FromStorage(reader.GetString(4)), PriceAt(reader, 11));

        return new HeavyweightHoldingRow(
            reader.GetString(0), Day(reader.GetString(1)), reader.GetString(2), reader.GetString(3), entry,
            DayAt(reader, 5), PriceAt(reader, 6), TextAt(reader, 7), Optional(reader, 8), Optional(reader, 9),
            GrowthAtFill(Optional(reader, 10), fill, entry), fill)
        {
            Exit = ExitOf(reader, 12),
            FilledOn = DayAt(reader, 17),
        };
    }

    // Each stock given, its close on a night and its 200-session average there.
    const string HoldingClosesOn = @"
        SELECT h.value, b.close, i.value
        FROM json_each($names) h
        LEFT JOIN bar b ON b.ticker = h.value AND b.session_date = $on
        LEFT JOIN indicator i ON i.ticker = h.value AND i.session_date = $on AND i.name = $average
        ORDER BY h.value;
    ";

    // Where each holding open on a night closed against its 200-session average, which its row on the card states: a book's as its
    // account holds it, since an account's own copy can outlive its strategy's.
    async Task<IReadOnlyList<HeavyweightCloseRow>> HoldingClosesAsync(IEnumerable<string> held, DateOnly on) =>
        await RowsOfAsync(
            HoldingClosesOn,
            reader => new HeavyweightCloseRow(reader.GetString(0), PriceAt(reader, 1), Optional(reader, 2)),
            ("$names", System.Text.Json.JsonSerializer.Serialize(held.Distinct(StringComparer.Ordinal))), ("$on", Stamp(on)), ("$average", IndicatorSeries.Sma200));

    public async Task<IReadOnlyList<HeavyweightCloseRow>> IndexHoldingClosesAsync(string index, DateOnly on) =>
        await HoldingClosesAsync((await IndexHoldingsAsync(index, on)).Where(row => row.EndedOn is null).Select(row => row.Ticker), on);

    public async Task<IReadOnlyList<HeavyweightCloseRow>> IndexRuleHoldingClosesAsync(string candidate, DateOnly on) =>
        await HoldingClosesAsync((await IndexRuleHoldingsAsync(candidate, on)).Where(row => row.EndedOn is null).Select(row => row.Ticker), on);

    public async Task<IReadOnlyList<HeavyweightCloseRow>> HeavyweightClosesAsync(DateOnly on, string? candidate = null) =>
        await HoldingClosesAsync((await HeavyweightHoldingsAsync(on, candidate)).Where(row => row.EndedOn is null).Select(row => row.Ticker), on);

    // Every holding of Quality at a fair price chosen by the night, its buy only where it was bought by the night and its end and its
    // figures only where it ended by the night.
    const string QualityHoldingsUpTo = @"
        SELECT ticker, chosen_on, buy_close,
               CASE WHEN bought_on <= $on THEN bought_on END, CASE WHEN bought_on <= $on THEN fill END,
               CASE WHEN bought_on <= $on THEN gap END, CASE WHEN bought_on <= $on THEN bench_gap END,
               CASE WHEN ended_on <= $on THEN ended_on END,
               CASE WHEN ended_on <= $on THEN end_reason ELSE 'open' END,
               CASE WHEN ended_on <= $on THEN result END, CASE WHEN ended_on <= $on THEN benchmark END,
               CASE WHEN ended_on <= $on THEN cost END, CASE WHEN ended_on <= $on THEN edge END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN stop END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN take_profit END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN take_profit_from END,
               CASE WHEN exit_added_on <= $on THEN exit_added_on END
        FROM quality_holding
        WHERE rule = $rule AND index_code = $index AND chosen_on <= $on
        ORDER BY chosen_on, ticker;
    ";

    // Every holding chosen by a night that was still open on a session or ended after it, read as of the night. Which those are is
    // asked of the holdings as the account holds them, since its own copy can outlive the strategy's.
    public async Task<IReadOnlyList<QualityHoldingRow>> QualityHoldingsAsync(string index, DateOnly on, DateOnly since, string rule)
    {
        var rows = await AsHeldAsync(
            await RowsOfAsync(
                QualityHoldingsUpTo,
                reader => new QualityHoldingRow(
                    reader.GetString(0), Day(reader.GetString(1)), Money.FromStorage(reader.GetString(2)), DayAt(reader, 3), PriceAt(reader, 4), Optional(reader, 5), Optional(reader, 6),
                    DayAt(reader, 7), reader.GetString(8), Optional(reader, 9), Optional(reader, 10), Optional(reader, 11), Optional(reader, 12))
                {
                    Stop = PriceAt(reader, 13),
                    TakeProfit = PriceAt(reader, 14),
                    TakeProfitFrom = TextAt(reader, 15),
                    ExitAddedOn = DayAt(reader, 16),
                },
                ("$rule", rule), ("$index", index), ("$on", Stamp(on))),
            on,
            row => (index, rule, QualityRule.Name, row.Ticker, row.ChosenOn, row.BoughtOn),
            (own, row) => own.State == HeldFill.Ended ? null : own.Over(row),
            (own, row) => own.State == HeldFill.Ended ? null : own.InItsRange(row));

        return [.. rows.Where(row => row.EndedOn is null || row.EndedOn >= since).OrderBy(row => row.ChosenOn)];
    }

    // Every trade of the Fundamentals family chosen by the night, its buy only where it was bought by the night and its end only where it
    // ended by the night.
    const string ImprovingTradesUpTo = @"
        SELECT ticker, chosen_on, filed, released,
               CASE WHEN bought_on <= $on THEN bought_on END, CASE WHEN bought_on <= $on THEN gap END,
               CASE WHEN bought_on <= $on THEN bench_gap END,
               CASE WHEN ended_on <= $on THEN ended_on END,
               CASE WHEN ended_on <= $on THEN end_reason ELSE 'open' END,
               CASE WHEN bought_on <= $on THEN fill END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN stop END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN take_profit END,
               CASE WHEN bought_on <= $on AND (exit_added_on IS NULL OR exit_added_on <= $on) THEN take_profit_from END,
               CASE WHEN exit_added_on <= $on THEN exit_added_on END,
               buy_close
        FROM improving_trade
        WHERE rule = $rule AND index_code = $index AND chosen_on <= $on
        ORDER BY chosen_on, ticker;
    ";

    async Task<IReadOnlyList<ImprovingTradeRow>> ImprovingTradesKeptAsync(string index, DateOnly on, string rule) =>
        await AsHeldAsync(
            await RowsOfAsync(
                ImprovingTradesUpTo,
                reader => new ImprovingTradeRow(
                    reader.GetString(0), Day(reader.GetString(1)), Day(reader.GetString(2)), DayAt(reader, 3), DayAt(reader, 4), Optional(reader, 5), Optional(reader, 6), DayAt(reader, 7), reader.GetString(8))
                {
                    Fill = PriceAt(reader, 9),
                    Stop = PriceAt(reader, 10),
                    TakeProfit = PriceAt(reader, 11),
                    TakeProfitFrom = TextAt(reader, 12),
                    ExitAddedOn = DayAt(reader, 13),
                    BuyClose = PriceAt(reader, 14),
                },
                ("$rule", rule), ("$index", index), ("$on", Stamp(on))),
            on,
            row => (index, rule, ImprovingRule.Name, row.Ticker, row.ChosenOn, row.BoughtOn),
            (own, row) => own.State == HeldFill.Ended ? null : own.Over(row),
            (own, row) => own.State == HeldFill.Ended ? null : own.InItsRange(row));

    // Every trade open on a night or ended on it, read as of the night.
    public async Task<IReadOnlyList<ImprovingTradeRow>> ImprovingTradesAsync(string index, DateOnly on, string rule) =>
        [.. (await ImprovingTradesKeptAsync(index, on, rule)).Where(row => row.EndedOn is null || row.EndedOn >= on)];

    // How many trades the family has kept on an index by a night, how many stand open after it and how many have ended.
    public async Task<(int Kept, int Open, int Ended)> ImprovingTradeCountsAsync(string index, DateOnly on, string rule)
    {
        var kept = await ImprovingTradesKeptAsync(index, on, rule);

        return (kept.Count, kept.Count(row => row is { BoughtOn: not null, EndedOn: null }), kept.Count(row => row.EndedOn is not null));
    }

    // Each live position open on a night or chosen since, as its book stored it: the stock, the night it was chosen, its gap
    // to the fill, its end and its result where it ended by the newest night. It is the book its own exit is measured beside, so no
    // read of the news moves it.
    const string QualityLiveSince = @"
        SELECT ticker, chosen_on, CASE WHEN bought_on <= $on THEN gap END,
               CASE WHEN ended_on <= $on THEN ended_on END, CASE WHEN ended_on <= $on THEN result END
        FROM quality_holding
        WHERE rule = $rule AND index_code = $index AND chosen_on <= $on AND (ended_on IS NULL OR ended_on >= $since)
        ORDER BY chosen_on, ticker;
    ";

    const string ImprovingLiveSince = @"
        SELECT ticker, chosen_on, CASE WHEN bought_on <= $on THEN gap END,
               CASE WHEN ended_on <= $on THEN ended_on END, CASE WHEN ended_on <= $on THEN result END
        FROM improving_trade
        WHERE rule = $rule AND index_code = $index AND chosen_on <= $on AND (ended_on IS NULL OR ended_on >= $since)
        ORDER BY chosen_on, ticker;
    ";

    const string HeavyweightLiveSince = @"
        SELECT ticker, entered_on, 0.0, CASE WHEN ended_on <= $on THEN ended_on END, CASE WHEN ended_on <= $on THEN result END
        FROM heavyweight_holding
        WHERE entered_on <= $on AND (ended_on IS NULL OR ended_on >= $since)
        ORDER BY entered_on, ticker;
    ";

    const string IndexHeavyweightLiveSince = @"
        SELECT ticker, entered_on, 0.0, CASE WHEN ended_on <= $on THEN ended_on END, CASE WHEN ended_on <= $on THEN result END
        FROM index_heavyweight_rule_holding
        WHERE candidate = $rule AND index_code = $index AND entered_on <= $on AND (ended_on IS NULL OR ended_on >= $since)
        ORDER BY entered_on, ticker;
    ";

    // see: Each book's own exit is walked beside its live book as a record on its card, and registers no version and draws no pick
    public Task<IReadOnlyList<OwnExitLive>> OwnExitLiveAsync(string family, string index, string rule, DateOnly since, DateOnly on) =>
        RowsOfAsync(
            family switch
            {
                QualityRule.Name => QualityLiveSince,
                ImprovingRule.Name => ImprovingLiveSince,
                _ => index == "GSPC" ? HeavyweightLiveSince : IndexHeavyweightLiveSince,
            },
            reader => new OwnExitLive(reader.GetString(0), Day(reader.GetString(1)), Optional(reader, 2), DayAt(reader, 3), Optional(reader, 4)),
            ("$rule", rule), ("$index", index), ("$since", Stamp(since)), ("$on", Stamp(on)));

    // Every trade a registered family rule kept up to a night, with its result where it had ended by the night,
    // its benchmark where written and the cap its benchmark waits on; and every holding a registered sector
    // heavyweights rule kept, read at the session it ended where it ended by the night, since its holding counts in
    // the block it ends in, and at its buy while open, with its size cut's return as its benchmark and no cap. The
    // name is not read: a rule's record is over its trades' edges and the sessions they count on.
    // see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut
    // Each result and benchmark is its fill's at the next session's open.
    static readonly string FamilyTradesUpTo = $@"
        SELECT t.candidate, t.session_date,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN f.benchmark END,
               t.cap,
               CASE WHEN t.ended_on <= $on THEN t.cost END
        FROM family_trade t
        {Filled("family_trade", "t", "'GSPC'", "t.candidate", "session_date")}
        WHERE t.session_date <= $on
        UNION ALL
        SELECT h.candidate, CASE WHEN h.ended_on <= $on THEN h.ended_on ELSE h.entered_on END,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               0,
               NULL
        FROM heavyweight_rule_holding h
        {Filled("heavyweight_rule_holding", "h", "'GSPC'", "h.candidate", "entered_on")}
        WHERE h.entered_on <= $on
        ORDER BY 1, 2;
    ";

    // The trades every registered family rule kept up to a night, which each rule's record is read over, a trade
    // that ended after the night read as still open on it. A benchmark is read only once the trade's cap's
    // sessions after its listing have passed by the night, which is when the recorder writes it, so a trade
    // stopped out before the night while its cap still ran is not decided on that night's page whatever a later
    // night wrote. A rule's record is its own trades and no account's, so no read of the news moves it.
    // see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end
    public Task<IReadOnlyList<FamilyTradeRow>> FamilyTradesAsync(DateOnly on) =>
        RowsOfAsync(
            FamilyTradesUpTo,
            reader => new FamilyTradeRow(reader.GetString(0), Day(reader.GetString(1)), DayAt(reader, 2), Optional(reader, 3), BenchmarkBy(reader, on), Optional(reader, 6)),
            ("$on", Stamp(on)));

    // Each registered heavyweights rule's holdings beside them, read as the S&P 500's are: by the session a holding ended
    // on, or bought on while open, its size cut's return its benchmark and no cap.
    static readonly string IndexRuleTradesUpTo = $@"
        SELECT t.candidate, t.session_date,
               CASE WHEN t.ended_on <= $on THEN t.ended_on END,
               CASE WHEN t.ended_on <= $on THEN f.result END,
               CASE WHEN t.ended_on <= $on THEN f.benchmark END,
               t.cap,
               CASE WHEN t.ended_on <= $on THEN t.cost END
        FROM index_rule_trade t
        {Filled("index_rule_trade", "t", "t.index_code", "t.candidate", "session_date")}
        WHERE t.index_code = $index AND t.session_date <= $on
        UNION ALL
        SELECT h.candidate, CASE WHEN h.ended_on <= $on THEN h.ended_on ELSE h.entered_on END,
               CASE WHEN h.ended_on <= $on THEN h.ended_on END,
               CASE WHEN h.ended_on <= $on THEN f.result END,
               CASE WHEN h.ended_on <= $on THEN f.benchmark END,
               0,
               CASE WHEN h.ended_on <= $on THEN h.cost END
        FROM index_heavyweight_rule_holding h
        {Filled("index_heavyweight_rule_holding", "h", "h.index_code", "h.candidate", "entered_on")}
        WHERE h.index_code = $index AND h.entered_on <= $on
        ORDER BY 1, 2;
    ";

    // The trades every registered rule of an index's swing families kept up to a night, each one's result read after its
    // own round trip, the one figure such a rule's record is read by, and a trade that ended after the night read as
    // still open on it; a benchmark read only once the trade's cap's sessions have passed by the night, when the index
    // families write it.
    // see: A 400 or 600 trade pays the published effective spread for its size and price, and its pass tests read the edge after it
    public Task<IReadOnlyList<FamilyTradeRow>> IndexRuleTradesAsync(string index, DateOnly on) =>
        RowsOfAsync(
            IndexRuleTradesUpTo,
            reader => new FamilyTradeRow(reader.GetString(0), Day(reader.GetString(1)), DayAt(reader, 2), Optional(reader, 3) - (Optional(reader, 6) ?? 0), BenchmarkBy(reader, on)),
            ("$index", index), ("$on", Stamp(on)));

    static double? BenchmarkBy(SqliteDataReader reader, DateOnly on) => Blocks.Closed(Day(reader.GetString(1)), on, reader.GetInt32(5)) ? Optional(reader, 4) : null;

    // What the accounts were last written by: the newest run log row of a run that can change one, the newest fill, the newest an
    // account bought after its news held it, the newest its range moved and the newest order change, which say whether a night has
    // finished writing, the newest day a company was told as being bought out or no longer so, the trades taken as the pages record
    // and forget them with the shares of each, and the promotions pressed.
    const string AccountsWritten = @"
        SELECT (SELECT rowid FROM run_log
                WHERE stage NOT IN (SELECT value FROM json_each($quiet))
                  AND NOT EXISTS (SELECT 1 FROM json_each($prefixes) WHERE substr(run_log.stage, 1, length(value)) = value)
                ORDER BY rowid DESC LIMIT 1),
               (SELECT IFNULL(MAX(rowid), 0) FROM trade_fill) || '.' || (SELECT IFNULL(MAX(rowid), 0) FROM account_fill) || '.' ||
               (SELECT IFNULL(MAX(rowid), 0) FROM range_fill) || '.' || (SELECT IFNULL(MAX(rowid), 0) FROM main.order_change) || '.' ||
               (SELECT IFNULL(MAX(rowid), 0) FROM stock_deal) || '.' ||
               (SELECT COUNT(*) || '.' || IFNULL(MAX(rowid), 0) || '.' || COUNT(exit_price) || '.' || IFNULL(GROUP_CONCAT(IFNULL(shares, '')), '') FROM taken_trade),
               (SELECT IFNULL(MAX(rowid), 0) FROM promotion_press);";

    // The stages whose runs change no account are named by the caller, and those a stage of its own opens with.
    public async Task<string> WrittenAsync(IReadOnlyList<string> quiet, IReadOnlyList<string> prefixes) =>
        (await RowsOfAsync(
            AccountsWritten,
            reader => string.Join('|', reader.IsDBNull(0) ? "none" : reader.GetInt64(0).ToString(System.Globalization.CultureInfo.InvariantCulture), reader.GetString(1), reader.GetInt64(2).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("$quiet", System.Text.Json.JsonSerializer.Serialize(quiet)), ("$prefixes", System.Text.Json.JsonSerializer.Serialize(prefixes))))[0];
}
