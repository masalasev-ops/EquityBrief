using System.Text;
using EquityBrief.Core.Winners;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// The month's winners under Records: the ten stocks of an index that rose most in a month, each with the one reason our strategies did
// or did not make money of it, the count of each reason in a row of boxes above them, and every month of its year beneath. The index
// it shows and the one in the bar's menu are one, each of its boxes an address of the page.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public sealed partial class SinglePageApp
{
    public const string WinnersEntry = "The month's winners";

    public const string WinnersRoute = "#/winners";

    public const string WinnersScreen = "/screens/winners";

    // The month an address names.
    public const string WinnersMonthKey = "month";

    public static string WinnersAddress(UniverseChoice chosen, DateOnly? month = null) =>
        WinnersRoute + "?" + Universes.Query + "=" + chosen.Word + (month is { } named ? FormattableString.Invariant($"&{WinnersMonthKey}={named:yyyy-MM}") : string.Empty);

    // The address the bar's index menu opens the page at with an index after it: the month shown kept.
    public static string WinnersIndexRoute(DateOnly? month) => WinnersRoute + (month is { } named ? FormattableString.Invariant($"?{WinnersMonthKey}={named:yyyy-MM}") : string.Empty);

    public static string WinnersRegion(WinnersView view, UniverseChoice chosen, string selector = "")
    {
        var html = new StringBuilder();

        html.Append(Invariant($"<section class=\"winners\" data-index=\"{Escaped(chosen.Code)}\" data-month=\"{(view.Month is { } shown ? shown.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture) : "none")}\" data-months=\"{view.Months.Count}\">"));
        html.Append(Cards.Masthead(WinnersEntry, $"<span class=\"m-screen\">{Escaped(WinnersEntry)}</span>", "Added after each monthly run"));
        html.Append(selector);
        html.Append($"<div class=\"ap-title\"><div><div class=\"lbl\">Records</div><h1>{Escaped(WinnersEntry)}</h1><p class=\"lede\">The {WinnerMonths.Ten} stocks in the index that rose most in each month, and what our strategies did about each one. One reason a stock.</p></div></div>");
        html.Append(WinnersPick(view, chosen));

        if (view.Month is not { } month)
        {
            html.Append(Cards.Computed(WinnersEntry, MarkRenderer.CardSummary(Invariant($"No month of the {chosen.Name} is kept yet. A month is added after the monthly run that follows it.")), title: "Nothing to show yet", region: "winners-none"));

            return html.Append("</section>").ToString();
        }

        html.Append(MarkRenderer.WinnersBoxes(view, month));
        html.Append(Cards.Computed("The ten", MarkRenderer.WinnersTen(view, month, ChartHref), title: FormattableString.Invariant($"The {WinnerMonths.Ten} stocks that rose most in {month:MMMM yyyy}"), region: "winners-ten"));
        html.Append(Cards.Computed("Month by month", MarkRenderer.WinnersYear(view, month, other => WinnersAddress(chosen, other)), title: FormattableString.Invariant($"{month:yyyy}, every month"), region: "winners-year"));
        html.Append(Cards.Computed("How to read this page", MarkRenderer.WinnersRead(), title: "What it can and can't tell you", region: "winners-read"));

        return html.Append("</section>").ToString();
    }

    // The three indexes as boxes, each opening the page on it with the month kept, and the month between the one before and the one after.
    static string WinnersPick(WinnersView view, UniverseChoice chosen)
    {
        var html = new StringBuilder("<div class=\"w-pick\"><div class=\"w-idx\" role=\"group\" aria-label=\"Choose an index\">");

        foreach (var index in Universes.Offered)
        {
            html.Append(Invariant($"<a data-winners-index=\"{Escaped(index.Code)}\" href=\"{Escaped(WinnersAddress(index, view.Month))}\"{(index == chosen ? " aria-current=\"true\"" : string.Empty)}><b>{Escaped(index.Name)}</b><span>{Escaped(index.Cap)}</span></a>"));
        }

        html.Append("</div>");

        if (view.Month is { } month)
        {
            string Arrow(DateOnly? other, string words, string mark) => other is { } to
                ? FormattableString.Invariant($"<a class=\"ap-arrow\" href=\"{Escaped(WinnersAddress(chosen, to))}\" aria-label=\"{words}, {to:MMMM yyyy}\">{mark}</a>")
                : $"<span class=\"ap-arrow off\" aria-hidden=\"true\">{mark}</span>";

            html.Append("<div class=\"w-when\">").Append(Arrow(view.Before, "The month before", "&#8249;"));
            html.Append("<select data-goto aria-label=\"Month\">").Append(string.Concat(view.Months.Select(one => FormattableString.Invariant($"<option value=\"{Escaped(WinnersAddress(chosen, one.Month))}\"{(one.Month == month ? " selected" : string.Empty)}>{one.Month:MMMM yyyy}</option>")))).Append("</select>");
            html.Append(Arrow(view.After, "The month after", "&#8250;")).Append("</div>");
        }

        return html.Append("</div>").ToString();
    }
}
