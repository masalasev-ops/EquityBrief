using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// One of the trained partner's picks as stored: its night and index, its place by the partner's score, the stock, its score,
// the night's close and its typical daily move; and the first open after it was stored, which it buys from.
public sealed record PartnerPickRow(DateOnly Session, string Index, int Rank, string Ticker, double Score, decimal LastClose, double? TypicalMove)
{
    public DateOnly? BuysFrom { get; init; }
}

// What the AI stock picker learns on an index, read off the store: the trained partner's newest fit over the 2 weeks after,
// its check, each reading's share of its trees' decisions worked from the stored trees, and its grids; the newest fit read
// over the month after, as it was written; and the picker's own rules on the index, newest first, each with the partner
// findings its line reads and its test over 2005 to 2018. Nothing here names a stock or a date from 2019 on.
// see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw
public sealed partial class ReadApi
{
    const string PartnerPicksRead = "SELECT session_date, index_code, rank, ticker, score, last_close, typical_move, written_at FROM partner_pick ORDER BY session_date, index_code, rank;";

    // Every night's picks of the trained partner's account, on every index.
    public async Task<IReadOnlyList<PartnerPickRow>> PartnerPicksAsync()
    {
        var rows = new List<PartnerPickRow>();

        await using var connection = Open();
        await using var command = connection.CreateCommand();

        command.CommandText = PartnerPicksRead;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var night = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

            rows.Add(new PartnerPickRow(
                night,
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetDouble(4),
                EquityBrief.Data.Money.FromStorage(reader.GetString(5)),
                reader.IsDBNull(6) ? null : reader.GetDouble(6))
            {
                BuysFrom = BuysFrom(night, reader.IsDBNull(7) ? null : reader.GetString(7)),
            });
        }

        return rows;
    }

    const string PartnerFits = @"
        SELECT run_id, horizon, trained_rows, checked_rows, top_less_rest, shuffles, beaten, spread, model
        FROM partner_run WHERE index_code = $index ORDER BY ran_at DESC;";

    const string PartnerGrids = @"
        SELECT reading, fifth, second, second_fifth, cases, figure FROM partner_cell
        WHERE run_id = $run AND kind = 'grid' ORDER BY id;";

    const string PickerRulesOn = @"
        SELECT r.words, r.outcome, r.why, r.findings, n.early_picks, n.early_edge, n.verdict, r.line
        FROM picker_rule r LEFT JOIN notebook n ON n.id = r.notebook_id
        WHERE r.index_code = $index ORDER BY r.id DESC;";

    public async Task<PickerLearnsView> PickerLearnsAsync(string index)
    {
        await using var connection = Open();
        var fits = new List<(PartnerFitView Fit, int? Horizon)>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PartnerFits;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                int? horizon = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                IReadOnlyList<(string Reading, double Share)> shares = reader.IsDBNull(8)
                    ? []
                    : [.. Partner.Shares(TreeModel.Parse(reader.GetString(8))).Select(one => (LedgerReadings.All[one.Reading].Column, one.Share))];

                fits.Add((new PartnerFitView(
                    reader.GetString(0),
                    horizon ?? Partner.LabelSessions,
                    reader.GetInt32(2),
                    reader.GetInt32(3),
                    reader.IsDBNull(4) ? null : reader.GetDouble(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetDouble(7),
                    shares,
                    []), horizon));
            }
        }

        // The fit the picker reads, over every reading; and the newest fit over the stocks' own readings alone, drawn beside it.
        // see: The trained partner is fitted once more without the market-wide readings, and the picker reads none of that fit
        var newest = fits.FirstOrDefault(one => one.Horizon == Partner.TwoWeeks && !one.Fit.RunId.StartsWith(StockReadingsRun, StringComparison.Ordinal)).Fit;
        var stockReadings = fits.FirstOrDefault(one => one.Fit.RunId.StartsWith(StockReadingsRun, StringComparison.Ordinal)).Fit;
        var earlier = fits.FirstOrDefault(one => one.Horizon is null).Fit;

        if (newest is not null)
        {
            var cells = new List<(string First, string Second, PartnerGridCell Cell)>();

            await using var command = connection.CreateCommand();

            command.CommandText = PartnerGrids;
            command.Parameters.AddWithValue("$run", newest.RunId);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                cells.Add((reader.GetString(0), reader.GetString(2), new PartnerGridCell(reader.GetInt32(1), reader.GetInt32(3), reader.GetInt32(4), reader.IsDBNull(5) ? null : reader.GetDouble(5))));
            }

            newest = newest with
            {
                Grids = [.. cells.GroupBy(one => (one.First, one.Second)).Select(group => new PartnerGridView(group.Key.First, group.Key.Second, [.. group.Select(one => one.Cell)]))],
            };
        }

        var rules = new List<PickerRuleView>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = PickerRulesOn;
            command.Parameters.AddWithValue("$index", index);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rules.Add(new PickerRuleView(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetDouble(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6))
                {
                    Line = reader.IsDBNull(7) ? null : reader.GetString(7),
                });
            }
        }

        return new PickerLearnsView(index, newest, earlier, rules) { StockReadings = stockReadings };
    }

    // How a fit over the stocks' own readings alone is named, as the worker's partner desk names it.
    public const string StockReadingsRun = "partner-stock-";
}
