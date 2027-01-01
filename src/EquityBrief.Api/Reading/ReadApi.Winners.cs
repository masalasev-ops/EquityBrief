using System.Globalization;
using EquityBrief.Core.Time;
using EquityBrief.Core.Winners;
using EquityBrief.Data;

namespace EquityBrief.Api.Reading;

// The months of winners kept on an index and the one an address opens.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public sealed partial class ReadApi
{
    public async Task<WinnersView> WinnersAsync(string index, string? asked)
    {
        await using var connection = Open();

        return await WinnersKept.ReadAsync(connection, index, DateOnly.TryParseExact(asked + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) ? month : null, SessionZones.NewYorkDay(clock.UtcNow));
    }
}
