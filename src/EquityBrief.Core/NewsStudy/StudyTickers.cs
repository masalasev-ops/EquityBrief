namespace EquityBrief.Core.NewsStudy;

// An earlier ticker of a stock, as it was looked up by hand: the days it traded under it, its company's name then where that changed
// too, and where it was read. A stock looked up and found to have none has a row saying so, its earlier ticker and its days empty.
public sealed record StudyTicker(string Ticker, string? Earlier, DateOnly? Since, DateOnly? Until, string? Name, string ReadFrom);

// Which tickers a stock's news of some days is asked under. The provider keeps a story under the ticker of its day, so the days a stock
// traded under an earlier one are asked under that one, and every day under its own as well, since some of them it has moved over.
// see: A company that changed its ticker is read under its earlier one as well in the news study
public static class StudyTickers
{
    public static IReadOnlyList<(string Ticker, DateOnly From, DateOnly To)> Of(IReadOnlyList<StudyTicker> looked, string ticker, DateOnly from, DateOnly to) =>
    [
        .. Earlier(looked, ticker, from, to).Select(one => (one.Earlier!, one.Since > from ? one.Since.Value : from, one.Until < to ? one.Until.Value : to)),
        (ticker, from, to),
    ];

    // The tickers and names a story of those days may name the company by, its own first.
    public static IReadOnlyList<(string Ticker, string Company)> NamesOf(IReadOnlyList<StudyTicker> looked, string ticker, string company, DateOnly from, DateOnly to) =>
        [(ticker, company), .. Earlier(looked, ticker, from, to).Select(one => (one.Earlier!, one.Name ?? company))];

    static IEnumerable<StudyTicker> Earlier(IReadOnlyList<StudyTicker> looked, string ticker, DateOnly from, DateOnly to) =>
        looked.Where(one => one.Ticker == ticker && one.Earlier is not null && one.Until >= from && (one.Since is null || one.Since <= to)).OrderBy(one => one.Until);
}
