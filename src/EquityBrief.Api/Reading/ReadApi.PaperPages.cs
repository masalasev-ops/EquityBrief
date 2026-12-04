using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// What Paper trading's Accounts page says of a rule with no trade: how many nights since its revision started running its
// market check let it buy, read off the rules' stored nights, each of which keeps how many stocks passed each of its checks.
// see: Paper trading is four pages with an address each, and the index at the top of the site is the only index control on any page
public sealed partial class ReadApi
{
    const string RuleNightsFrom = @"
        SELECT family, session_date, gates
        FROM rule_night
        WHERE index_code = $index AND session_date >= $from AND session_date <= $on AND evaluated = 1 AND gates IS NOT NULL
        ORDER BY family, session_date;";

    // Each family's nights from a day to another: each night the rules of it were read, and whether the market check of any of
    // them that reads one let a stock through.
    public Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Night, bool LetBuy)>>> MarketNightsAsync(string index, DateOnly from, DateOnly on) =>
        KeptAsync(string.Create(CultureInfo.InvariantCulture, $"market-nights|{index}|{from.DayNumber}|{on.DayNumber}"), () => ReadMarketNightsAsync(index, from, on));

    async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Night, bool LetBuy)>>> ReadMarketNightsAsync(string index, DateOnly from, DateOnly on)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = RuleNightsFrom;
        command.Parameters.AddWithValue("$index", index);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$on", on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var nights = new Dictionary<string, SortedDictionary<DateOnly, bool>>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var market = RuleRows.ReadGates(reader.GetString(2)).Where(gate => gate.Gate == RuleRows.Market).Select(gate => (int?)gate.Passed).FirstOrDefault();

            if (market is not { } passed)
            {
                continue;
            }

            var family = reader.GetString(0);
            var night = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (!nights.TryGetValue(family, out var held))
            {
                nights[family] = held = [];
            }

            held[night] = passed > 0 || held.GetValueOrDefault(night);
        }

        return nights.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(DateOnly, bool)>)[.. pair.Value.Select(one => (one.Key, one.Value))], StringComparer.Ordinal);
    }
}
