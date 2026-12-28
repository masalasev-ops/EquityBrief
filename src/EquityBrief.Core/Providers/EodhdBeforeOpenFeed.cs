using System.Net.Http;
using System.Text.Json;

namespace EquityBrief.Core.Providers;

// The last price a stock traded at outside the exchange's hours, and when.
public sealed record BeforeOpenPrice(DateTimeOffset At, decimal Price);

public interface IBeforeOpenFeed
{
    int Requests { get; }

    Task<BeforeOpenPrice?> PriceAsync(string ticker, CancellationToken cancellation = default);
}

// The provider's quote that also states trading outside the exchange's hours, one request a listing at its weight of one: the price
// under `ethPrice` and its instant in thousandths of a second under `ethTime`. A stock it states none for has none, and so has one
// whose listing it does not know.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
public sealed class EodhdBeforeOpenFeed(HttpClient client, ProviderCredentials credentials, ProviderRequest? request = null) : IBeforeOpenFeed
{
    public const string Endpoint = "us-quote-delayed";

    readonly ProviderRequest request = request ?? new ProviderRequest(RetryPolicy.Standard);

    public int Requests { get; private set; }

    public static EodhdBeforeOpenFeed Live(string? baseAddress, ProviderCredentials credentials, ProviderRequest? request = null)
    {
        var policy = request?.Policy ?? RetryPolicy.Standard;
        var address = string.IsNullOrWhiteSpace(baseAddress) ? EodhdBulkPriceFeed.DefaultBaseAddress : baseAddress;

        return new(new HttpClient { BaseAddress = new Uri(address.EndsWith('/') ? address : address + "/"), Timeout = policy.Timeout + policy.Timeout }, credentials, request);
    }

    public async Task<BeforeOpenPrice?> PriceAsync(string ticker, CancellationToken cancellation = default)
    {
        Requests++;

        return Parse(await request.SendAsync(token => FetchAsync(ticker, token), cancellation).ConfigureAwait(false), ticker);
    }

    async Task<string> FetchAsync(string ticker, CancellationToken cancellation)
    {
        try
        {
            using var response = await client.GetAsync(EodhdQuery.WithKey($"{Endpoint}?s={ticker}{EodhdQuoteFeed.ExchangeSuffix}&fmt=json", credentials), cancellation).ConfigureAwait(false);

            return response.IsSuccessStatusCode
                ? await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false)
                : throw EodhdQuery.Refused((int)response.StatusCode, "price before the open");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception failure) when (failure is not ProviderRefusal)
        {
            throw EodhdQuery.Unreachable("price before the open", failure, credentials);
        }
    }

    public static BeforeOpenPrice? Parse(string json, string ticker)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty(ticker + EodhdQuoteFeed.ExchangeSuffix, out var quote) && quote.ValueKind == JsonValueKind.Object
            && quote.TryGetProperty("ethPrice", out var price) && price.ValueKind == JsonValueKind.Number && price.TryGetDecimal(out var traded) && traded > 0
            && quote.TryGetProperty("ethTime", out var time) && time.ValueKind == JsonValueKind.Number && time.TryGetInt64(out var at) && at > 0
                ? new BeforeOpenPrice(DateTimeOffset.FromUnixTimeMilliseconds(at), traded)
                : null;
    }
}
