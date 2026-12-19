using System.Globalization;
using System.Text;
using EquityBrief.Core.Insiders;

namespace EquityBrief.Web.Marks;

// The report's Insiders region from 19.13, drawn from the core's view and working none of it: the year's open-market
// purchases and sales a row each, a purchase in the gain's green and a sale in the loss's red with a planned sale marked,
// newest first; the totals over 90 days and the year with the net in the hue of its sign; and the line counting the
// awards, exercises, withholding and other transactions neither total counts. Each element carries its stored figure.
// see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
// see: A figure that rose or fell is drawn green or red with its sign on every page
public sealed partial class MarkRenderer
{
    public string InsiderTrades(InsiderView view)
    {
        var html = new StringBuilder();

        if (view.Lines.Count == 0)
        {
            html.Append("<p class=\"insider-none\" data-trades=\"0\">No insider of the company bought or sold in the open market in the year to this night.</p>");
        }
        else
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"insider-trades\"><thead><tr><th>Who</th><th>Role</th><th>Traded</th><th>Filed</th><th>Shares</th><th>Price</th><th>Value</th></tr></thead>");

            var rows = new List<(string Key, string Row)>();

            foreach (var line in view.Lines)
            {
                var kind = line.Purchase ? "purchase" : "sale";
                var row = new StringBuilder();

                row.Append(Formatted($"<tr class=\"{(line.Purchase ? "gain" : "loss")}\" data-kind=\"{kind}\" data-planned=\"{(line.Planned ? "1" : "0")}\" data-traded=\"{DayOf(line.Traded)}\" data-filed=\"{DayOf(line.Filed)}\">"));
                row.Append($"<td{ReaderText.AsFiledMark}>{Escaped(line.Owners)}</td><td{ReaderText.AsFiledMark}>{Escaped(FieldWords.Spaced(line.Role))}</td>");
                row.Append($"<td class=\"nw\">{DayOf(line.Traded)}</td><td class=\"nw\">{DayOf(line.Filed)}</td>");
                row.Append(Formatted($"<td data-shares=\"{line.Shares}\">{line.Shares.ToString("#,##0.###", CultureInfo.InvariantCulture)}</td>"));
                row.Append(line.Price is { } price ? Formatted($"<td data-price=\"{price}\">{Figures.Dollars(price)}</td>") : "<td data-price=\"\">not stated</td>");
                row.Append(line.Dollars is { } dollars
                    ? Formatted($"<td data-value=\"{dollars}\">{Figures.SignedMoney(line.Purchase ? dollars : -dollars)}{(line.Planned ? " <span class=\"planned\">planned</span>" : string.Empty)}</td>")
                    : $"<td data-value=\"\">not stated{(line.Planned ? " <span class=\"planned\">planned</span>" : string.Empty)}</td>");
                rows.Add((line.Owners, row.Append("</tr>").ToString()));
            }

            // An insider's trades stand together under their name with their count, the newest first.
            // see: A repeated explanation is said once and a grouped row opens to every row it holds
            html.Append(RepeatedRows.Grouped(rows, 7, (who, count) => Escaped(who) + Formatted($" <span class=\"group-count\">{count} trades</span>")));
            html.Append("</table></div>");
        }

        html.Append("<div class=\"insider-totals\">");

        foreach (var (words, totals, span) in new[] { ("Over the 90 days to this night", view.Ninety, "ninety"), ("Over the year to this night", view.Year, "year") })
        {
            var net = EquityBrief.Core.Prices.Statistic.FromPrice(totals.Net);

            html.Append(Formatted($"<p data-span=\"{span}\" data-bought=\"{totals.Bought}\" data-sold=\"{totals.Sold}\" data-net=\"{totals.Net}\" data-buyers=\"{totals.Buyers}\" data-sellers=\"{totals.Sellers}\">"));
            html.Append($"<b>{words}:</b> bought {Figures.Money(totals.Bought)} by {Counted(totals.Buyers, "insider", "insiders")}, sold {Figures.Money(totals.Sold)} by {Counted(totals.Sellers, "insider", "insiders")}, net ");
            html.Append(SignedFigure(net, 0, Figures.SignedMoney(totals.Net)));
            html.Append(".</p>");
        }

        html.Append("</div>");
        html.Append(Formatted($"<p class=\"insider-left-out\" data-awards=\"{view.Awards}\" data-exercises=\"{view.Exercises}\" data-withholding=\"{view.Withholding}\" data-others=\"{view.Others}\">"));
        html.Append($"In the year, {Counted(view.Awards, "award", "awards")}, {Counted(view.Exercises, "exercise or conversion", "exercises and conversions")}, {Counted(view.Withholding, "withholding of shares for tax", "withholdings of shares for tax")} and {Counted(view.Others, "other transaction", "other transactions")}, counted in neither total.</p>");

        return html.ToString();
    }
}
