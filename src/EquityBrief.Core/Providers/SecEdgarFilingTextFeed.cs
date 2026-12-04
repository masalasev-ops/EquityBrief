using System.Net;
using System.Text;

namespace EquityBrief.Core.Providers;

// The opening of a filing's submission, its header and its first document, which is the report itself.
public interface IFilingTextFeed
{
    int Requests { get; }

    Task<string?> OpeningAsync(string cik, string accession, CancellationToken cancellation = default);
}

// The archive's submission of one filing, one request, read no further than the end of its first document, so a report's
// exhibits and its figures' files are never sent whole. Asked under the archive's fair access with the contact the tool
// declares, a pause between the starts of two requests keeping a read well under its ten a second however many are answered
// at once; none where the archive holds no such filing, and a refusal throws.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public sealed class SecEdgarFilingTextFeed(HttpClient client, TimeSpan pause) : IFilingTextFeed
{
    public static readonly TimeSpan Pause = SecEdgarFilerFilingsFeed.Pause;

    // The end of a document in a submission.
    public const string DocumentEnd = "</DOCUMENT>";

    // The most of a submission read looking for it, past the longest annual report.
    public const int MostCharacters = 80_000_000;

    readonly SemaphoreSlim pace = new(1, 1);

    int requests;

    public static SecEdgarFilingTextFeed Live(ArchiveAgent agent)
    {
        var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(180) };

        client.DefaultRequestHeaders.Add("User-Agent", agent.Declared);

        return new(client, Pause);
    }

    public int Requests => Volatile.Read(ref requests);

    public static Uri AddressOf(string cik, string accession) =>
        new($"https://{SecEdgarArchive.DocumentHost}/Archives/edgar/data/{cik.TrimStart('0')}/{accession.Replace("-", string.Empty, StringComparison.Ordinal)}/{accession}.txt");

    public async Task<string?> OpeningAsync(string cik, string accession, CancellationToken cancellation = default)
    {
        await pace.WaitAsync(cancellation).ConfigureAwait(false);

        try
        {
            await Task.Delay(pause, cancellation).ConfigureAwait(false);
        }
        finally
        {
            pace.Release();
        }

        Interlocked.Increment(ref requests);

        using var response = await client.GetAsync(AddressOf(cik, accession), HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return await FirstDocumentAsync(reader, cancellation).ConfigureAwait(false);
    }

    // What a submission holds to the end of its first document, or the whole of it where it ends before.
    public static async Task<string> FirstDocumentAsync(TextReader reader, CancellationToken cancellation = default)
    {
        var text = new StringBuilder();
        var buffer = new char[65_536];

        while (text.Length < MostCharacters)
        {
            var read = await reader.ReadAsync(buffer, cancellation).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            var from = Math.Max(0, text.Length - DocumentEnd.Length);

            text.Append(buffer, 0, read);

            if (text.ToString(from, text.Length - from).Contains(DocumentEnd, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        return text.ToString();
    }
}
