using System.Net.Http;
using System.Text;

namespace EquityBrief.Core.Providers;

// The ntfy topic the operator's phone is subscribed to, read from the worker's secrets file alone. Whoever knows it can read
// and send to it, so it is never printed, logged, stored or sent anywhere but ntfy, and its own text is the only thing it
// stands for.
// see: Phone messages go through ntfy on a topic only the secrets file holds and carry tickers, prices and dates alone
public sealed class NtfyTopic(string topic)
{
    public const string SettingName = "EquityBrief:Notify:NtfyTopic";

    public string Topic { get; } = string.IsNullOrWhiteSpace(topic) ? throw new ArgumentException("An ntfy topic is never blank.", nameof(topic)) : topic.Trim();

    // A text with the topic taken out, as every error and log line is written.
    public string Redact(string text) => text.Replace(Topic, "[topic]", StringComparison.Ordinal);

    public override string ToString() => "an ntfy topic, not shown";

    public static NtfyTopic? Read(string? stated) => string.IsNullOrWhiteSpace(stated) ? null : new NtfyTopic(stated);
}

// One message to the operator's phone: a title and its text, of tickers, prices, dates and what stops an order, and never a share
// count or a sum of money.
// see: A phone message may carry an order's news line with its story's title and source, and still no share count or sum of money
public interface IPhoneMessageFeed
{
    // Whether a topic is saved to send to.
    bool CanSend { get; }

    // Sends the message, true where ntfy took it; false and nothing sent where no topic is saved.
    Task<bool> SendAsync(string title, string text, CancellationToken cancellation = default);
}

// What a run says of its messages: one sent, or one that failed and why. No phone messages set up is how the tool stands and no
// news, so a run with no topic saved says nothing of messages; the light in the site's bar is the notice.
// see: A command says nothing of phone messages while no topic is saved
public static class PhoneMessages
{
    public const string Sent = "the message sent";

    public const string NotSent = "the message not sent: ";

    // The words of a message sent or failed, none where no topic is saved.
    public static async Task<string?> SendAsync(IPhoneMessageFeed phone, string title, string text, CancellationToken cancellation = default)
    {
        try
        {
            return await phone.SendAsync(title, InTodaysNames(text), cancellation) ? Sent : null;
        }
        catch (ProviderRefusal refusal)
        {
            return NotSent + refusal.Message;
        }
    }

    // A message's words with each strategy by the name every page gives it, a line at a time: a stored row keeps the name its strategy
    // had when it was written.
    public static string InTodaysNames(string text) => string.Join('\n', text.Split('\n').Select(Paper.StrategyNames.Read));

    // Those words at the end of a run's own line.
    public static string After(params IEnumerable<string?> said) => string.Concat(said.OfType<string>().Distinct(StringComparer.Ordinal).Select(words => "; " + words));
}

// ntfy over the network: one request a message, posted to the topic at ntfy.sh, its title in a header. A topic not saved
// sends nothing, and a refusal names ntfy and never the topic.
public sealed class NtfyMessages(HttpClient client, NtfyTopic? topic) : IPhoneMessageFeed
{
    public const string Address = "https://ntfy.sh/";

    public bool CanSend => topic is not null;

    public static NtfyMessages Live(NtfyTopic? topic) =>
        new(new HttpClient { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromSeconds(30) }, topic);

    public async Task<bool> SendAsync(string title, string text, CancellationToken cancellation = default)
    {
        if (topic is null)
        {
            return false;
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, Uri.EscapeDataString(topic.Topic))
            {
                Content = new StringContent(text, Encoding.UTF8, "text/plain"),
            };

            message.Headers.TryAddWithoutValidation("Title", title);

            using var response = await client.SendAsync(message, cancellation).ConfigureAwait(false);

            return response.IsSuccessStatusCode
                ? true
                : throw new ProviderRefusal($"ntfy answered {(int)response.StatusCode} to the message.", RetryPolicy.Transient((int)response.StatusCode));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException failure)
        {
            throw new ProviderRefusal("ntfy could not be reached: " + topic.Redact(failure.Message), transient: true);
        }
    }
}
