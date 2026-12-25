using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquityBrief.Core.Paper;

// One line of a night's order changes as its table draws it: the rule that placed it; for a new order the order in a broker's
// words, its price, the small line beneath it, its shares, what they cost, the money at risk at its stop or what it sells by
// instead, whether the account's cap cut it and the last day it stands; for a fill its price, its shares and the stop and the
// take-profit to set, or the words a book's own exit sells by; for every other list its words. Stored with the line beside its
// words, so the page reads the figures the night worked.
// see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
public sealed record OrderRow
{
    public const string BuyLimit = "Buy limit";

    public const string BuyRanged = "Buy at the open if at or under";

    public const string BuyAtTheOpen = "Buy at the open";

    public const string SellsByItsRule = "sells by its rule";

    public const string NoOrderToPlace = "No order to place.";

    public string Rule { get; init; } = string.Empty;

    public string? Order { get; init; }

    public decimal? Price { get; init; }

    public string? OrderNote { get; init; }

    public long? Shares { get; init; }

    public bool AtTheTop { get; init; }

    public decimal? Cost { get; init; }

    public bool Capped { get; init; }

    public decimal? AtRisk { get; init; }

    public string? AtRiskWords { get; init; }

    public DateOnly? GoodUntil { get; init; }

    public decimal? Bought { get; init; }

    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    // The part its take-profit sells, "half", and the shares that is; none where it sells the whole.
    // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
    public string? TakeProfitPart { get; init; }

    public long? TakeProfitShares { get; init; }

    public string? ExitWords { get; init; }

    public string? Note { get; init; }

    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public string Json() => JsonSerializer.Serialize(this, Options);

    public static OrderRow? FromJson(string? stored) =>
        stored is { Length: > 0 } text ? JsonSerializer.Deserialize<OrderRow>(text, Options) : null;

    // The lines a broker is given for the order: "Buy 66 EBAY limit $111.33 good until 21 Dec"; a ranged buy at the open with
    // its fallback and floor; a fill's stop and take-profit each its own line; none for a line that places nothing.
    public IReadOnlyList<string> BrokerLines(string ticker)
    {
        var count = Shares is { } held ? held.ToString("#,0", CultureInfo.InvariantCulture) + " " : string.Empty;
        var until = GoodUntil is { } day ? " good until " + day.ToString("d MMM", CultureInfo.InvariantCulture) : string.Empty;

        if (Order == BuyLimit && Price is { } limit)
        {
            return [$"Buy {count}{ticker} limit {Money(limit)}{until}"];
        }

        if (Order == BuyRanged && Price is { } top)
        {
            return [$"Buy {count}{ticker} at the open if at or under {Money(top)}{(OrderNote is { } note ? "; " + note : string.Empty)}{until}"];
        }

        if (Order == BuyAtTheOpen)
        {
            return [$"Buy {count}{ticker} at the open"];
        }

        if (Bought is not null && ExitWords is null)
        {
            var exits = new List<string>();

            if (Stop is { } stop)
            {
                exits.Add($"Sell {count}{ticker} if it closes below {Money(stop)}");
            }

            if (TakeProfit is { } profit)
            {
                var selling = TakeProfitShares is { } part ? part.ToString("#,0", CultureInfo.InvariantCulture) + " " : TakeProfitPart is { } share ? share + " of " : count;

                exits.Add($"Sell {selling}{ticker} limit {Money(profit)}");
            }

            return exits;
        }

        return [];
    }

    // The line that takes a waiting order back at a broker, named as the line that placed it less its shares, which move from night
    // to night with what the account is worth. One listed the night before may not be placed yet, so it says so.
    public string? CancelLine(string ticker) =>
        (this with { Shares = null, OrderNote = null }).BrokerLines(ticker) is [var placed] ? "Cancel if placed: " + char.ToLowerInvariant(placed[0]) + placed[1..] : null;

    public static string Money(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);
}
