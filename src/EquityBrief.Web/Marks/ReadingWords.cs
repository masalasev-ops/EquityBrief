using EquityBrief.Core.Ledger;

namespace EquityBrief.Web.Marks;

// What each reading the past cases are matched on measures, in a reader's words, where the catalogue's own definition is written
// for the code that works it. A reading with none here keeps its definition, so nothing a card names is left unsaid.
// see: The build's own words are put into the reader's words from one list as a page is sent
public static class ReadingWords
{
    public static IReadOnlyDictionary<string, string> Plain { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["close_over_twenty"] = "its price against its average price over 20 days",
        ["close_over_fifty"] = "its price against its average price over 50 days",
        ["close_over_long"] = "its price against its average price over 200 days",
        ["fifty_over_long"] = "its average price over 50 days against its average over 200 days",
        ["move_share"] = "how much it usually moves in a day, against its price",
        ["volume_ratio"] = "how many shares traded that day against its usual over the 50 days before",
        ["night_volume_ratio"] = "how many shares traded that night against its usual over 50 days, that night counted among them",
        ["return_quarter"] = "how much it gained or lost over 3 months",
        ["return_half_year"] = "how much it gained or lost over 6 months",
        ["return_twelve_less_one"] = "how much it gained or lost over a year, leaving out the last month",
        ["high_ratio"] = "its price against its highest price in a year",
        ["relative_strength_high"] = "how near it is to its best in a year when measured against its index",
        ["beta"] = "how much it has moved over a year for each 1% its index moved",
        ["liquidity"] = "how many dollars of it trade in a usual day over the last 50",
        ["illiquidity"] = "how far its price moves for each dollar traded, over the last month",
        ["breadth"] = "how many stocks in the index were above their average price over 200 days",
        ["large_breadth"] = "how many S&P 500 stocks were above their average price over 200 days, read for an S&P 400 or 600 stock",
        ["highs_less_lows"] = "how many stocks in the index were at a year's high, less those at a year's low",
        ["index_over_long"] = "where the index stood against its average over 200 days",
        ["fund_over_long"] = "where the fund that holds the index stood against its average price over 200 days",
        ["vix"] = "how much movement the market expected over the next month, which the VIX measures",
        ["vix_change"] = "how much the VIX had changed over 2 weeks",
        ["vix_over_median"] = "the VIX against its usual level over the year before",
        ["mid_over_large"] = "how mid-sized stocks did against large ones over 3 months",
        ["small_over_large"] = "how small stocks did against large ones over 3 months",
        ["credit_over_fifty"] = "the price of riskier company bonds against its average over 50 days",
    };

    // The readings a list names, each by what it measures and divided by a semicolon.
    public static string Of(IEnumerable<string> columns) =>
        string.Join("; ", columns.Select(column => Plain.GetValueOrDefault(column) ?? ReaderWords.Plain(LedgerReadings.All.FirstOrDefault(reading => reading.Column == column)?.Definition ?? column)));
}
