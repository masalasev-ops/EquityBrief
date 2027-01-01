namespace EquityBrief.Data;

// The day each stock that has left an index left it, which the AI stock picker's accounts and every one they are compared with sell it by.
// see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
public sealed partial class PaperReads
{
    // A stock with a span still open is a member, whatever an earlier span of it says.
    const string Leavers = "SELECT ticker, MAX(\"left\") FROM membership WHERE index_code = $index GROUP BY ticker HAVING COUNT(\"left\") = COUNT(*);";

    public Task<IReadOnlyDictionary<string, DateOnly>> LeftAsync(string index) => OnceAsync("left " + index, () => ReadLeftAsync(index));

    async Task<IReadOnlyDictionary<string, DateOnly>> ReadLeftAsync(string index)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = Leavers;
        command.Parameters.AddWithValue("$index", index);

        var left = new Dictionary<string, DateOnly>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            left[reader.GetString(0)] = Day(reader.GetString(1));
        }

        return left;
    }
}
