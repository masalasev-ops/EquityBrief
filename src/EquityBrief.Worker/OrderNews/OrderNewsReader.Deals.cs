using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Releases;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.OrderNews;

// Whether a stock's company has agreed to be bought out, told each morning by code from its own reports to the SEC: every 8-K of the
// last three years that reports an agreement, one ended or a change of control, and every 8-K of the days its news is read whatever
// it reports. Each is kept for good the once and read again by the rule as it stands that morning, with no model asked, and the
// SEC's list of the day says under which names the company filed them and whether a deal's own papers have followed.
// see: A company that has agreed to be bought out is bought by no order while the deal stands
public sealed partial class OrderNewsReader
{
    // The forms a deal is told from.
    const string ReportForm = "8-K";

    // What the SEC's list of the day says of a company for telling a deal by: the names it filed under and the days a paper only a
    // deal files was filed on.
    sealed record DealList(FilerNames Names, IReadOnlyList<DateOnly> Papers);

    // The reports one read of a stock keeps for telling a deal by: those of the days its news is read and, back to a first day, those
    // under an item a deal is reported under, each not kept already.
    sealed class Reports(DateOnly from, DateOnly need, IReadOnlySet<string> kept)
    {
        public List<Stored> Rows { get; } = [];

        public bool Wants(ListedFiling filing) =>
            filing.Form.StartsWith(ReportForm, StringComparison.Ordinal)
            && !kept.Contains(filing.Accession)
            && OrderNewsDays.DayOf(filing.Accepted) is var day
            && (day >= need || (day >= from && filing.Items.Any(item => BuyoutRule.Items.Contains(item, StringComparer.Ordinal))));
    }

    static async Task<HashSet<string>> ReportsKeptAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = "SELECT accession FROM order_agreement WHERE ticker = $ticker;";
        command.Parameters.AddWithValue("$ticker", ticker);

        var kept = new HashSet<string>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            kept.Add(reader.GetString(0));
        }

        return kept;
    }

    const string ReportsFrom = @"
        SELECT accession, form, items, published_at, title, link, text_gzip
        FROM order_agreement WHERE ticker = $ticker AND published_at >= $from
        ORDER BY published_at, accession;";

    async Task<IReadOnlyList<Stored>> ReportsAsync(string ticker, DateOnly from, CancellationToken cancellation)
    {
        await using var connection = await OpenAsync(cancellation);
        await using var command = connection.CreateCommand();

        command.CommandText = ReportsFrom;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$from", Text(from));

        var reports = new List<Stored>();

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            reports.Add(new Stored(
                reader.GetString(0),
                true,
                At(reader.GetString(3)),
                reader.GetString(4),
                reader.GetString(5),
                OrderFilings.Source,
                reader.IsDBNull(2) ? [] : reader.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries),
                AskedState,
                null,
                null,
                ResultsReleases.Decompressed((byte[])reader.GetValue(6))) { Form = reader.GetString(1) });
        }

        return reports;
    }

    async Task KeepReportsAsync(SqliteConnection connection, Working working, Fetched fetched, IReadOnlyList<Stored> reports, CancellationToken cancellation)
    {
        foreach (var report in reports)
        {
            var text = ResultsReleases.Compressed(report.Text);

            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertAgreement;
            insert.Parameters.AddWithValue("$ticker", fetched.Ticker);
            insert.Parameters.AddWithValue("$accession", report.Id);
            insert.Parameters.AddWithValue("$form", report.Form);
            insert.Parameters.AddWithValue("$items", report.Items.Count == 0 ? DBNull.Value : string.Join(',', report.Items));
            insert.Parameters.AddWithValue("$published", Instant(report.At));
            insert.Parameters.AddWithValue("$title", report.Title);
            insert.Parameters.AddWithValue("$link", report.Link);
            insert.Parameters.AddWithValue("$text", text.Gzip);
            insert.Parameters.AddWithValue("$sha256", text.Sha256);
            insert.Parameters.AddWithValue("$characters", text.Length);
            insert.Parameters.AddWithValue("$at", Instant(fetched.At));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
            working.Reports++;
        }
    }

    // The filing under which a stock's company is being bought out on a day with the sentence that says so, none where no deal stands.
    // A list that could not be read says nothing of one, and its orders are not read that morning whatever its kept reports say.
    async Task<StoryRead?> BoughtOutAsync(Known known, string ticker, DateOnly day, Fetched fetched, CancellationToken cancellation)
    {
        if (known.DealsFrom is not { } from || fetched.Deals is not { } list)
        {
            return null;
        }

        return BuyoutRule.Standing(
            (await ReportsAsync(ticker, from, cancellation)).Select(report =>
            {
                var on = OrderNewsDays.DayOf(report.At);
                var read = BuyoutRule.Of(report.Text, report.Items, list.Names.On(on, known.CompanyOf(ticker)), on);

                return (new StoryRead(report.Id, report.At, report.Title, report.Link, report.Site, StoryRead.Agreed, Sentence: read.Sentence), report.At, read);
            }),
            list.Papers,
            day);
    }
}
