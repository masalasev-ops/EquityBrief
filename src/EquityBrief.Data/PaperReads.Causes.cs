using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Data;

// What each paper trade's one cause is told from, read for every trade at once: its stock's prices, its typical daily move on the night
// before its buy, its company's sector and industry and the days it reported on, its index's fund's prices and its sector's, and what
// its news said on the morning it was bought.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
public sealed partial class PaperReads
{
    const string CausePrices = @"
        SELECT ticker, session_date, open, close, raw_close FROM bar
        WHERE ticker IN (SELECT value FROM json_each($names)) AND session_date >= $from AND session_date <= $night
        ORDER BY ticker, session_date;";

    const string CauseFunds = @"
        SELECT series, session_date, open, close FROM market_bar
        WHERE series IN (SELECT value FROM json_each($names)) AND session_date >= $from AND session_date <= $night;";

    const string CauseMoves = @"
        SELECT json_extract(t.value, '$.At'), i.value FROM json_each($asked) t CROSS JOIN indicator i
        ON i.ticker = json_extract(t.value, '$.Ticker') AND i.session_date = json_extract(t.value, '$.Eve') AND i.name = $name;";

    const string CauseCompanies = @"
        SELECT t.value,
               (SELECT c.sector FROM company c WHERE c.ticker = t.value AND c.sector IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1),
               (SELECT c.industry FROM company c WHERE c.ticker = t.value AND c.industry IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1)
        FROM json_each($names) t;";

    const string CauseReports = @"
        SELECT ticker, event_date, timing FROM calendar
        WHERE ticker IN (SELECT value FROM json_each($names)) AND kind = 'earnings' AND event_date >= $from AND event_date <= $night
        ORDER BY event_date;";

    // The answer the morning's read gave each trade on the day it was bought, and the one a trade bought before the reads began was
    // tried at.
    const string CauseNews = @"
        SELECT json_extract(t.value, '$.At'), n.slot, n.detail FROM json_each($asked) t CROSS JOIN order_news n
        ON n.session_date = json_extract(t.value, '$.Bought') AND n.slot IN ($morning, 'trade') AND n.index_code = json_extract(t.value, '$.Index')
           AND n.who = json_extract(t.value, '$.Who') AND n.ticker = json_extract(t.value, '$.Ticker') AND n.listed = json_extract(t.value, '$.Listed')
        ORDER BY n.rowid;";

    sealed record CauseAsked(int At, string Index, string Who, string Ticker, string Listed, string Bought, string? Eve);

    // A stock's sessions with what carries each one's prices as they traded onto its newest shares.
    sealed class CauseDays
    {
        readonly Dictionary<DateOnly, int> at = [];
        readonly List<SessionPrices> prices = [];
        double[] splits = [];

        public void Add(DateOnly session, SessionPrices read)
        {
            at[session] = prices.Count;
            prices.Add(read);
        }

        public void Read() => splits = AsTraded.SplitsAfter([.. prices.Select(one => (Statistic.FromPrice(one.Close), one.Raw is { } raw ? Statistic.FromPrice(raw) : 0))]);

        public SessionPrices? On(DateOnly session) => at.TryGetValue(session, out var place) ? prices[place] : null;

        // The same with its close as it traded told on another day's shares, a split alone moving it.
        public SessionPrices? On(DateOnly session, DateOnly shares) =>
            On(session) is { } read ? read with { Raw = Carried(read.Raw, session, shares) } : null;

        public decimal? Carried(decimal? price, DateOnly session, DateOnly shares) =>
            price is { } stood && at.TryGetValue(session, out var from) && at.TryGetValue(shares, out var to) && splits[from] != splits[to]
                ? Statistic.ToPrice(Statistic.FromPrice(stood) * splits[from] / splits[to])
                : price;
    }

    // Every trade given under its one cause, as of a night, with the monthly strategies' reshuffles worked in parts.
    public async Task<TradesCaused> CausesAsync(IReadOnlyList<RunningTrade> trades, DateOnly night)
    {
        if (trades.Count == 0)
        {
            return new TradesCaused([], []);
        }

        // From before the oldest night that listed one, so the session before each buy is among them.
        var from = trades.Min(one => one.Trade.ListedOn).AddDays(-ReplayDaysAfter);
        DateOnly[] sessions = [.. (await SessionsFromAsync(from)).Where(session => session <= night)];
        string[] tickers = [.. trades.Select(one => one.Trade.Ticker).Distinct(StringComparer.Ordinal)];
        CauseAsked[] asked =
        [
            .. trades.Select((one, at) => new CauseAsked(
                at, one.Index, one.Who, one.Trade.Ticker, Stamp(one.Trade.ListedOn), Stamp(one.Trade.Bought),
                sessions.LastOrDefault(session => session < one.Trade.Bought) is var eve && eve != default ? Stamp(eve) : null)),
        ];

        await using var connection = Open();

        async Task ReadAsync(string query, Action<Microsoft.Data.Sqlite.SqliteDataReader> row, params (string Name, string Value)[] given)
        {
            await using var command = connection.CreateCommand();

            command.CommandText = query;

            foreach (var (name, value) in given)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                row(reader);
            }
        }

        var names = ("$names", JsonSerializer.Serialize(tickers));
        var every = ("$asked", JsonSerializer.Serialize(asked));
        (string, string)[] span = [("$from", Stamp(from)), ("$night", Stamp(night))];
        var stocks = tickers.ToDictionary(ticker => ticker, _ => new CauseDays(), StringComparer.Ordinal);
        var companies = new Dictionary<string, (string? Sector, string? Industry)>(StringComparer.Ordinal);
        var reports = new List<(string Ticker, DateOnly On, string Timing)>();
        var moves = new Dictionary<int, double>();
        var news = new Dictionary<int, (string Slot, string Detail)>();
        var funds = new Dictionary<(string Series, DateOnly Session), SessionPrices>();

        await ReadAsync(CausePrices, reader => stocks[reader.GetString(0)].Add(Day(reader.GetString(1)), new SessionPrices(Money.FromStorage(reader.GetString(2)), Money.FromStorage(reader.GetString(3)), PriceAt(reader, 4))), [names, .. span]);
        await ReadAsync(CauseCompanies, reader => companies[reader.GetString(0)] = (reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2)), names);
        await ReadAsync(CauseReports, reader => reports.Add((reader.GetString(0), Day(reader.GetString(1)), reader.GetString(2))), [names, .. span]);
        await ReadAsync(CauseMoves, reader => moves[reader.GetInt32(0)] = reader.GetDouble(1), every, ("$name", IndicatorSeries.Atr14));

        // A trade's own morning outranks one tried afterwards, and the newest answer of either stands.
        await ReadAsync(CauseNews, reader =>
        {
            var (at, slot, detail) = (reader.GetInt32(0), reader.GetString(1), reader.GetString(2));

            if (slot == OrderNewsDays.MorningSlot || news.GetValueOrDefault(at).Slot != OrderNewsDays.MorningSlot)
            {
                news[at] = (slot, detail);
            }
        }, every, ("$morning", OrderNewsDays.MorningSlot));

        string? SectorOf(string ticker) => companies.GetValueOrDefault(ticker).Sector is { } sector && GicsSectors.Funds.ContainsKey(sector) ? sector : null;

        string[] series = [.. trades.Select(one => PaperBooks.Fund(one.Index)).Concat(tickers.Select(SectorOf).OfType<string>().Select(sector => GicsSectors.Funds[sector])).Distinct(StringComparer.Ordinal)];

        await ReadAsync(CauseFunds, reader => funds[(reader.GetString(0), Day(reader.GetString(1)))] = new SessionPrices(Money.FromStorage(reader.GetString(2)), Money.FromStorage(reader.GetString(3))), [("$names", JsonSerializer.Serialize(series)), .. span]);

        foreach (var days in stocks.Values)
        {
            days.Read();
        }

        var reported = reports.ToLookup(one => one.Ticker, one => (one.On, one.Timing), StringComparer.Ordinal);

        SessionPrices? Fund(string held, DateOnly on) => funds.TryGetValue((held, on), out var read) ? read : null;

        CausedTrade[] caused =
        [
            .. trades.Select((one, at) =>
            {
                var (days, bought) = (stocks[one.Trade.Ticker], one.Trade.Bought);
                var sector = SectorOf(one.Trade.Ticker);

                return TradeCauses.Of(one, new CauseSources(sessions, on => days.On(on, bought), on => Fund(PaperBooks.Fund(one.Index), on), on => sector is null ? null : Fund(GicsSectors.Funds[sector], on))
                {
                    OrderAt = days.Carried(one.OrderAt, one.Trade.ListedOn, bought),
                    News = news.TryGetValue(at, out var read) ? OrderMorning.FromJson(read.Detail) : null,
                    TypicalDay = moves.TryGetValue(at, out var move) ? move : null,
                    Industry = companies.GetValueOrDefault(one.Trade.Ticker).Industry,
                    Sector = sector,
                    Reports = [.. reported[one.Trade.Ticker]],
                });
            }),
        ];

        return TradesCaused.Of(caused, sessions, (one, on) => stocks[one.Trade.Ticker].On(on, one.Trade.Bought));
    }
}
