using EquityBrief.Core.OrderNews;

namespace EquityBrief.Data;

// Which stocks' companies are being bought out, day by day, as the reads before a buy told them, which every account of the AI
// stock picker's and every one it is compared with is worked from.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public sealed partial class PaperReads
{
    const string DealDays = "SELECT ticker, from_day, stands FROM stock_deal ORDER BY ticker, from_day, rowid;";

    public Task<IReadOnlyDictionary<string, IReadOnlyList<DealDay>>> StockDealsAsync() => OnceAsync("stock deals", ReadStockDealsAsync);

    async Task<IReadOnlyDictionary<string, IReadOnlyList<DealDay>>> ReadStockDealsAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = DealDays;

        var deals = new Dictionary<string, List<DealDay>>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            (deals.TryGetValue(reader.GetString(0), out var days) ? days : deals[reader.GetString(0)] = []).Add(new DealDay(Day(reader.GetString(1)), reader.GetInt32(2) == 1));
        }

        return deals.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<DealDay>)pair.Value, StringComparer.Ordinal);
    }
}
