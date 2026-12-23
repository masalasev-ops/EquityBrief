using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Each pick's review as the reviewer stored it, keyed by its index, night, family and stock; what became of the pick itself is
// its account's own order, which the card reads beside it.
public sealed record PickReviews(IReadOnlyDictionary<(string Index, DateOnly Night, string Family, string Ticker), PickReviewView> Held)
{
    public static PickReviews None { get; } = new(new Dictionary<(string, DateOnly, string, string), PickReviewView>());

    public PickReviewView? For(string index, DateOnly night, string family, string ticker) =>
        Held.GetValueOrDefault((index, night, family, ticker));
}

public sealed partial class ReadApi
{
    const string PickReviewRows = "SELECT index_code, night, family, ticker, cases, reached, mean, matched_on FROM review WHERE kind = 'pick' ORDER BY pass;";

    // Every pick the reviewer stored a review for.
    public async Task<PickReviews> PickReviewsAsync()
    {
        var held = new Dictionary<(string, DateOnly, string, string), PickReviewView>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PickReviewRows;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var night = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var family = reader.GetString(2);

            held[(reader.GetString(0), night, family, reader.GetString(3))] = new PickReviewView(
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                [.. reader.GetString(7).Split(',', StringSplitOptions.RemoveEmptyEntries)],
                null,
                null,
                null)
            {
                Book = EquityBrief.Core.Ledger.BookSetups.IsBook(family),
                Ended = NamesNoTakeProfit(family) ? Reviewer.EndedAboveTheirBuy : Reviewer.ReachedTheTakeProfit,
            };
        }

        return new PickReviews(held);
    }

    // Whether a setup's own settings name no take-profit, so its past cases are counted by whether they ended above their buy: one
    // sold on a trailing stop, and the short-term dip, sold on a bounce of its average.
    static bool NamesNoTakeProfit(string family) =>
        SetupFamilies.Named(family) is { Trails: true } || string.Equals(family, DipRule.Name, StringComparison.Ordinal);
}
