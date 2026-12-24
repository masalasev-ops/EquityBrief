using System.Text;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// The head of a name's page beneath the masthead: one sentence carrying no figure, and four tiles, each a figure worked
// from stored values at the price the masthead draws, with what it is read against beneath it and its value whole on its
// element. A change is coloured by its sign on the name page alone, and the sign is always written beside it, so the hue
// is never the only channel.
// see: The headline carries no figure and is written last from the accepted claims, and code writes it where none is accepted
// see: Four tiles under the headline are worked by code from stored figures at the price the page draws
// see: A figure that rose or fell is drawn green or red with its sign on every page
public sealed partial class MarkRenderer
{
    public string Lead(string ticker, HeadlineView? headline, TilesView? tiles)
    {
        var lead = new StringBuilder();

        lead.Append(Formatted($"<section class=\"lead\" data-ticker=\"{Escaped(ticker)}\">"));
        lead.Append(headline is { } said
            ? Formatted($"<h1 class=\"lead-line\" data-written=\"{(said.Written ? "model" : "code")}\">{LeadSentence(said)}</h1>")
                + (said.WrittenOn is { } on ? "<p class=\"written-by\">written on " + DateWords.Of(on) + "</p>" : string.Empty)
            : string.Empty);

        lead.Append(tiles is { } shown ? LeadTiles(shown) : string.Empty);

        return lead.Append("</section>").ToString();
    }

    // The sentence with the company's name it opens on drawn as filed.
    static string LeadSentence(HeadlineView said) =>
        said.Company is { Length: > 0 } company && said.Sentence.StartsWith(company, StringComparison.Ordinal)
            ? CompanyName.Drawn(company, CompanyName.InAHeading) + Escaped(said.Sentence[company.Length..])
            : Escaped(said.Sentence);

    // The four tiles alone, which the page's script draws again at a newer quote.
    public string LeadTiles(TilesView tiles) =>
        Formatted($"<div class=\"lead-tiles\" data-live=\"{(tiles.Live ? "yes" : "no")}\">")
        + EarningsTile(tiles.Earnings)
        + GrowthTile(tiles.Growth, tiles.NewestReport)
        + YieldTile(tiles.Yield, tiles.Price, tiles.Live, tiles.PaysNone)
        + HighTile(tiles.High, tiles.Live)
        + "</div>";

    static string EarningsTile(EquityBrief.Core.Tiles.EarningsTile? earnings) =>
        earnings is not { } tile
            ? LeadTile("earnings", "The latest quarter's earnings a share", "<span class=\"v none\">not stored</span>", "No reported quarter is stored for it yet.")
            : LeadTile(
                "earnings",
                "Quarter to " + DayOf(tile.Quarter) + ", earnings a share",
                Formatted($"<span class=\"v\" data-value=\"{tile.Actual.ToString(Invariant)}\">{Figures.PerShare(tile.Actual)}</span>"),
                (tile.Estimate is { } estimate
                    ? Formatted($"estimate <span data-estimate=\"{estimate.ToString(Invariant)}\">{Figures.PerShare(estimate)}</span>") + (tile.AgainstEstimate is { } against ? ", " + Signed(against, "against") : string.Empty)
                    : "no estimate was filed")
                + (tile.OnTheYear is { } year ? "; " + Signed(year, "year") + " on a year" : tile.YearBefore is null ? "; no quarter a year before" : "; a year before read no change"));

    static string GrowthTile(EquityBrief.Core.Tiles.GrowthTile? growth, DateOnly? newestReport) =>
        growth switch
        {
            null => LeadTile("growth", "Sales, the last four quarters on the four before", "<span class=\"v none\">not read</span>", "Eight quarters of sales are not stored for it yet."),
            { Basis: EquityBrief.Core.Tiles.GrowthTile.Consensus } tile => LeadTile(
                "growth",
                "Earnings a share this fiscal year, the analysts' consensus",
                Signed(tile.Percent, "growth", "v"),
                "on the year before, for the year to " + DayOf(tile.Through)
                    + (tile.Analysts is { } count ? Formatted($", {count} {(count == 1 ? "analyst" : "analysts")}") : string.Empty)
                    + (tile.FetchedOn is { } fetched ? ", as fetched on " + DayOf(fetched) : string.Empty)
                    + (SetBeforeOf(tile.FetchedOn, newestReport) is { } setBefore ? ". " + setBefore : string.Empty)),
            { } tile => LeadTile(
                "growth",
                "Sales, the last four quarters on the four before",
                Signed(tile.Percent, "growth", "v"),
                "through the quarter to " + DayOf(tile.Through) + ", from its filings"),
        };

    // A company paying none says so, a company storing neither a rate nor a dividend says none is stored, and a payer whose
    // fetch files no rate above nought is read on the year's payments and says so.
    // see: A company filing a dividend rate of nought with no dividend kept in the year is drawn as paying none, and one storing neither as not stored
    static string YieldTile(EquityBrief.Core.Tiles.YieldTile? yield, decimal? price, bool live, bool paysNone) =>
        yield is not { } tile
            ? LeadTile("yield", "Dividend yield", "<span class=\"v none\">none</span>", paysNone ? "It pays none: no payment is kept in the year, and its fetch files no rate above nought." : "No dividend is stored for it.")
            : LeadTile(
                "yield",
                "Dividend yield",
                Formatted($"<span class=\"v\" data-value=\"{tile.Percent.ToString(Invariant)}\">{tile.Percent.ToString("0.00", Invariant)}%</span>"),
                Formatted($"<span data-rate=\"{tile.Rate.ToString(Invariant)}\">{Figures.PerShare(tile.Rate)}</span> {(tile.OnTheYear ? "paid in the last year" : "a year")} at {(price is { } at ? Formatted($"<span data-price=\"{at.ToString(Invariant)}\">{Figures.Dollars(at)}</span>") : "the price")}, {(live ? "the quote" : "the last close")}")
                    + (tile.TenYear is { } ten && tile.TenYearOn is { } on
                        ? Formatted($"; the 10-year <span data-ten-year=\"{ten.ToString(Invariant)}\">{ten.ToString("0.00", Invariant)}%</span> on ") + DayOf(on)
                        : "; the 10-year not read yet"));

    static string HighTile(EquityBrief.Core.Tiles.HighTile? high, bool live) =>
        high is not { } tile
            ? LeadTile("high", "From the 52-week high", "<span class=\"v none\">not stored</span>", "The year's high and low are not stored for it.")
            : LeadTile(
                "high",
                tile.Kept is { } kept ? "From the high of its last " + TradingDays(kept) : "From the 52-week high",
                Signed(tile.FromHigh, "from-high", "v") + RangeBar(tile),
                Formatted($"high <span data-high=\"{tile.High.ToString(Invariant)}\">{Figures.Price(tile.High)}</span> on ") + DayOf(tile.HighOn)
                + Formatted($"; low <span data-low=\"{tile.Low.ToString(Invariant)}\">{Figures.Price(tile.Low)}</span> on ") + DayOf(tile.LowOn)
                + (live ? "; at the quote" : "; at the last close"));

    // Where the price sits between the year's low and high: a line from the low to the high and a dot at the price, held
    // inside the line where the price is past either end.
    static string RangeBar(EquityBrief.Core.Tiles.HighTile tile)
    {
        const double Width = 120;
        var at = Math.Clamp(tile.Position, 0, 1) * Width;
        var (whose, over) = tile.Kept is { } kept ? ("the", " of its last " + TradingDays(kept)) : ("the year's", string.Empty);

        return Formatted($"<svg class=\"range-bar\" viewBox=\"-4 0 128 12\" width=\"128\" height=\"12\" role=\"img\" aria-label=\"The price between {whose} low and high{over}\" data-position=\"{tile.Position.ToString(Invariant)}\"><title>The price between {whose} low of {Figures.Dollars(tile.Low)} and high of {Figures.Dollars(tile.High)}{over}</title><line class=\"rb-track\" x1=\"0\" y1=\"6\" x2=\"{Width.ToString(Invariant)}\" y2=\"6\"/><circle class=\"rb-dot\" cx=\"{at.ToString("0.#", Invariant)}\" cy=\"6\" r=\"4\"/></svg>");
    }

    public static string TradingDays(int days) => days == 1 ? "1 trading day" : Formatted($"{days} trading days");

    static string LeadTile(string kind, string key, string value, string beneath) =>
        Formatted($"<div class=\"lead-tile\" data-tile=\"{kind}\"><span class=\"k\">{key}</span>{value}<span class=\"s\">{beneath}</span></div>");

    // A change in per cent with its sign always written, green or red by that sign and in ink where it rounds to none,
    // its value whole on its element.
    static string Signed(double percent, string name, string? kind = null) =>
        Formatted($"<span class=\"{(kind is null ? string.Empty : kind + " ")}{Hue(percent, 1)}\" data-{name}=\"{percent.ToString(Invariant)}\">{Unsigned(percent, 1).ToString("+0.0;-0.0;0.0", Invariant)}%</span>");
}
