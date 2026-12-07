using System.Globalization;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// What the History page reads of the reports' words: each year's reports holding a figure, by form, and their middle change.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public sealed partial class ReadApi
{
    const string FilingWords = "SELECT filed, form, cik, moved FROM filing_text ORDER BY filed, accession;";

    public Task<IReadOnlyList<FilingWordsRow>> FilingWordsAsync() => KeptAsync("filing-words", FilingWordsReadAsync);

    async Task<IReadOnlyList<FilingWordsRow>> FilingWordsReadAsync()
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = FilingWords;

        var read = new List<(string Filed, string Form, string Cik, double Change)>();

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            read.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetDouble(3)));
        }

        return
        [
            .. read.GroupBy(one => int.Parse(one.Filed[..4], CultureInfo.InvariantCulture)).OrderBy(year => year.Key).Select(year =>
            {
                var changes = year.Select(one => one.Change).Order().ToArray();
                var middle = changes.Length % 2 == 1 ? changes[changes.Length / 2] : (changes[(changes.Length / 2) - 1] + changes[changes.Length / 2]) / 2;

                return new FilingWordsRow(
                    year.Key,
                    year.Count(one => one.Form == Core.History.FilingText.Quarterly),
                    year.Count(one => one.Form == Core.History.FilingText.Annual),
                    year.Select(one => one.Cik).Distinct(StringComparer.Ordinal).Count(),
                    middle,
                    year.Min(one => one.Filed)!,
                    year.Max(one => one.Filed)!);
            }),
        ];
    }
}
