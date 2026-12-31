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
    // under an item a deal is reported under, each not kept already. A stock whose news is not read has those of the second kind alone.
    sealed class Reports(DateOnly from, DateOnly? need, IReadOnlySet<string> kept)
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

    async Task KeepReportsAsync(SqliteConnection connection, Working working, string ticker, DateTimeOffset at, IReadOnlyList<Stored> reports, CancellationToken cancellation)
    {
        foreach (var report in reports)
        {
            var text = ResultsReleases.Compressed(report.Text);

            await using var insert = connection.CreateCommand();

            insert.CommandText = InsertAgreement;
            insert.Parameters.AddWithValue("$ticker", ticker);
            insert.Parameters.AddWithValue("$accession", report.Id);
            insert.Parameters.AddWithValue("$form", report.Form);
            insert.Parameters.AddWithValue("$items", report.Items.Count == 0 ? DBNull.Value : string.Join(',', report.Items));
            insert.Parameters.AddWithValue("$published", Instant(report.At));
            insert.Parameters.AddWithValue("$title", report.Title);
            insert.Parameters.AddWithValue("$link", report.Link);
            insert.Parameters.AddWithValue("$text", text.Gzip);
            insert.Parameters.AddWithValue("$sha256", text.Sha256);
            insert.Parameters.AddWithValue("$characters", text.Length);
            insert.Parameters.AddWithValue("$at", Instant(at));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
            working.Reports++;
        }
    }

    // The filing under which a stock's company is being bought out on a day with the sentence that says so, none where no deal stands,
    // off its reports kept from a first day on and what the SEC's list of the day says of it.
    async Task<StoryRead?> BoughtOutAsync(string ticker, string? company, DateOnly from, DealList list, DateOnly day, CancellationToken cancellation) =>
        BuyoutRule.Standing(
            (await ReportsAsync(ticker, from, cancellation)).Select(report =>
            {
                var on = OrderNewsDays.DayOf(report.At);
                var read = BuyoutRule.Of(report.Text, report.Items, list.Names.On(on, company), on);

                return (new StoryRead(report.Id, report.At, report.Title, report.Link, report.Site, StoryRead.Agreed, Sentence: read.Sentence), report.At, read);
            }),
            list.Papers,
            day);

    const string NewestDeal = "SELECT stands, accession FROM stock_deal WHERE ticker = $ticker ORDER BY from_day DESC, rowid DESC LIMIT 1;";

    // What a read found of whether a stock's company is being bought out, kept from the first session that opens after it was told
    // where the newest row holds something else, so no account's past day is worked again by it. A deal is kept however much else of
    // the company could not be read, and that none stands only where everything was. Whether a row was written.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    async Task<bool> KeepDealAsync(Working working, string ticker, StoryRead? deal, bool whole, CancellationToken cancellation)
    {
        if (deal is null && !whole)
        {
            return false;
        }

        working.DealsTold.Add(ticker);

        await using var connection = await OpenAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);

        (bool Stands, string? Accession) newest = (false, null);

        await using (var select = connection.CreateCommand())
        {
            select.CommandText = NewestDeal;
            select.Parameters.AddWithValue("$ticker", ticker);

            await using var row = await select.ExecuteReaderAsync(cancellation);

            if (await row.ReadAsync(cancellation))
            {
                newest = (row.GetInt32(0) == 1, row.IsDBNull(1) ? null : row.GetString(1));
            }
        }

        if (newest == (deal is not null, deal?.Id))
        {
            return false;
        }

        var at = clock.UtcNow;

        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = InsertDeal;
            insert.Parameters.AddWithValue("$ticker", ticker);
            insert.Parameters.AddWithValue("$from", Text(OrderNewsDays.FirstWhole(at)));
            insert.Parameters.AddWithValue("$stands", deal is null ? 0 : 1);
            insert.Parameters.AddWithValue("$accession", (object?)deal?.Id ?? DBNull.Value);
            insert.Parameters.AddWithValue("$published", deal is null ? DBNull.Value : Instant(deal.At));
            insert.Parameters.AddWithValue("$title", (object?)deal?.Title ?? DBNull.Value);
            insert.Parameters.AddWithValue("$link", (object?)deal?.Link ?? DBNull.Value);
            insert.Parameters.AddWithValue("$sentence", (object?)deal?.Sentence ?? DBNull.Value);
            insert.Parameters.AddWithValue("$at", Instant(at));
            insert.Parameters.AddWithValue("$run_id", working.RunId);

            working.Rows += await insert.ExecuteNonQueryAsync(cancellation);
            working.DealsKept++;
        }

        await transaction.CommitAsync(cancellation);

        return true;
    }
}
