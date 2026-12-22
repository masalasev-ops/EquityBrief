using System.Globalization;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Report;
using EquityBrief.Data;

namespace EquityBrief.Api.Reading;

// What a price the store holds for a stock on an earlier night is multiplied by to be the price it traded at that night: its
// close as traded over its close as stored, which every dividend and split since has moved. The store rewrites a stock's whole
// year at one ratio, so the same figure brings every price before that night to it too.
public readonly record struct TradedThen(decimal Times)
{
    public static readonly TradedThen AsStored = new(1m);

    // The indicators in a price's units; the relative strength and the average volumes are in none.
    static readonly IReadOnlySet<string> InPrice = new HashSet<string>(StringComparer.Ordinal)
    {
        IndicatorSeries.Sma20,
        IndicatorSeries.Sma50,
        IndicatorSeries.Sma200,
        IndicatorSeries.Macd,
        IndicatorSeries.MacdSignal,
        IndicatorSeries.MacdHist,
        IndicatorSeries.Atr14,
    };

    public decimal Price(decimal stored) => Times == 1m ? stored : PriceForm.Round(stored * Times);

    // A figure in a price's units: a typical daily move or an average of closes.
    public double Figure(double stored) => Times == 1m ? stored : stored * Statistic.FromRatio(Times);

    public IReadOnlyList<BarRow> Bars(IReadOnlyList<BarRow> stored)
    {
        var then = this;

        return Times == 1m ? stored : [.. stored.Select(bar => bar with { Open = then.Price(bar.Open), High = then.Price(bar.High), Low = then.Price(bar.Low), Close = then.Price(bar.Close) })];
    }

    public IReadOnlyList<IndicatorRow> Indicators(IReadOnlyList<IndicatorRow> stored)
    {
        var then = this;

        return Times == 1m ? stored : [.. stored.Select(row => row.Value is { } value && InPrice.Contains(row.Name) ? row with { Value = then.Figure(value) } : row)];
    }

    public IReadOnlyList<ChartAverageRow> Averages(IReadOnlyList<ChartAverageRow> stored)
    {
        var then = this;

        return Times == 1m ? stored : [.. stored.Select(row => row with { Values = [.. row.Values.Select(one => (one.Session, then.Figure(one.Value)))] })];
    }

    public IReadOnlyList<SwingLow> Lows(IReadOnlyList<SwingLow> stored)
    {
        var then = this;

        return Times == 1m ? stored : [.. stored.Select(low => low with { Price = then.Price(low.Price) })];
    }

    public YearExtremes? Year(YearExtremes? stored) =>
        Times == 1m || stored is null ? stored : stored with { High = Price(stored.High), Low = Price(stored.Low) };
}

public sealed partial class ReadApi
{
    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string TradedOn = @"
        SELECT b.ticker, b.close, b.raw_close
        FROM (SELECT DISTINCT ticker FROM membership) m JOIN bar b ON b.ticker = m.ticker AND b.session_date = $night
        WHERE b.raw_close IS NOT NULL;";

    // Every stock whose stored prices of an earlier night are not the ones it traded at that night. A page of such a night sets
    // its close beside the levels, buys and stops stored that night, which are at the prices of that night, so the close is
    // drawn at them too. None on the newest night, whose pages draw each price as stored.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public Task<IReadOnlyDictionary<string, TradedThen>> TradedThenAsync(DateOnly night) =>
        KeptAsync("traded-then|" + night.DayNumber.ToString(CultureInfo.InvariantCulture), () => ReadTradedThenAsync(night));

    async Task<IReadOnlyDictionary<string, TradedThen>> ReadTradedThenAsync(DateOnly night)
    {
        var traded = new Dictionary<string, TradedThen>(StringComparer.Ordinal);

        if (await NewestNightAsync() is not { } newest || night >= newest)
        {
            return traded;
        }

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = TradedOn;
        command.Parameters.AddWithValue("$night", Stamp(night));

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var (stored, then) = (Money.FromStorage(reader.GetString(1)), Money.FromStorage(reader.GetString(2)));

            if (stored > 0m && then > 0m && stored != then)
            {
                traded[reader.GetString(0)] = new TradedThen(then / stored);
            }
        }

        return traded;
    }
}
