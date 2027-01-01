using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Winners;

namespace EquityBrief.Web.Marks;

// The parts of the page of a month's winners: the seven counts as small boxes that each open to what its reason means, the ten stocks
// with the one reason for each, and every month of the year beneath. Each box, each row and each month's line is marked with the
// reason it counts, so the sweep holds the three to one another.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
public sealed partial class MarkRenderer
{
    // A reason an earlier month can't show, in place of a count.
    const string WinnersCant = "-";

    static bool WinnersShows(string reason, DateOnly month) => reason != WinnerReasons.HeldBack || month >= WinnerMonths.CheckedFrom;

    public static string WinnersBoxes(WinnersView view, DateOnly month)
    {
        var (boxes, folds) = (new StringBuilder(), new StringBuilder());
        var first = view.Months[^1].Month;
        var every = view.Months.Sum(one => one.All);

        foreach (var reason in WinnerReasons.All)
        {
            var count = view.Ten.Count(row => row.Reason == reason.Name);
            var shows = WinnersShows(reason.Name, month);

            boxes.Append(Formatted($"<button type=\"button\" class=\"card-toggle w-box{(reason.Name == WinnerReasons.Caught && count > 0 ? " got" : string.Empty)}\" data-winners-box=\"{reason.Name}\" data-count=\"{(shows ? count.ToString(Invariant) : string.Empty)}\" aria-expanded=\"false\" aria-controls=\"w-{reason.Name}\"><b>{(shows ? count.ToString(Invariant) : WinnersCant)}</b><span>{Escaped(reason.Short)}</span></button>"));
            folds.Append(FormattableString.Invariant($"<p class=\"w-means\" id=\"w-{reason.Name}\" hidden><b>{Escaped(reason.Words)}.</b> {Escaped(reason.Means)}{WinnersLimit(reason.Name)} <span data-winners-since=\"{view.Since(reason.Name)}\">{view.Since(reason.Name):#,0} of the {every:#,0} winners since {first:MMMM yyyy}.</span></p>"));
        }

        return $"<div class=\"w-boxes\" role=\"group\" aria-label=\"How many of the ten each reason answers\">{boxes}</div>{folds}";
    }

    // What a reason's count can't tell of a past month.
    static string WinnersLimit(string reason) => reason switch
    {
        WinnerReasons.HeldBack => FormattableString.Invariant($" The check began in {WinnerMonths.CheckedFrom:MMMM yyyy}, so an earlier month can't show it."),
        WinnerReasons.NoCash => FormattableString.Invariant($" For months before {WinnerMonths.PaperFrom:MMMM yyyy} it comes from one run of the past and could have gone another way: which stock finds cash depends on which others were bought first."),
        _ => string.Empty,
    };

    public static string WinnersTen(WinnersView view, DateOnly month, Func<string, string> href)
    {
        var html = new StringBuilder("<div class=\"w-cols\" aria-hidden=\"true\"><span>Stock</span><span>Rose</span><span>What happened</span><span>Made us</span></div>");

        foreach (var row in view.Ten)
        {
            var company = view.Companies.GetValueOrDefault(row.Ticker);
            var (said, picker, reason) = (WinnerWords.Said(row), WinnerWords.Picker(row), WinnerReasons.Of(row.Reason));
            var stock = company is { Linked: true } ? $"<a class=\"name-link\" href=\"{Escaped(href(row.Ticker))}\">{Escaped(row.Ticker)}</a>" : $"<b class=\"w-gone\">{Escaped(row.Ticker)}</b>";

            html.Append(Formatted($"<div class=\"w-line\" data-winner=\"{Escaped(row.Ticker)}\" data-place=\"{row.Place}\" data-reason=\"{row.Reason}\" data-rose=\"{row.Rose:0.0000}\"{(row.Family is { } family ? $" data-family=\"{Escaped(family)}\"" : string.Empty)}>"));
            html.Append(Formatted($"<span class=\"w-stock\"><b class=\"w-no\">{row.Place}</b><span>{stock}{(company?.Name is { } name ? CompanyName.Drawn(name, "co", "small") : string.Empty)}</span></span>"));
            html.Append(Formatted($"<span class=\"w-rose\"><span class=\"w-l\">Rose</span><b>+{row.Rose * 100:0.0}%</b></span>"));
            html.Append(Formatted($"<span class=\"w-what\"><b{(row.Reason == WinnerReasons.Caught ? " class=\"gain\"" : string.Empty)}>{Escaped(reason.Words)}</b>{(said is null ? string.Empty : $"<span>{Escaped(said)}</span>")}{(picker is null ? string.Empty : $"<small>{Escaped(picker)}</small>")}</span>"));
            html.Append(Formatted($"<span class=\"w-made\"><span class=\"w-l\">Made us</span>{(row.Made is { } made ? SignedMoney(made) : "<span class=\"w-none\">nothing</span>")}</span></div>"));
        }

        if (view.Ten.Count < WinnerMonths.Ten)
        {
            html.Append(FormattableString.Invariant($"<p class=\"pk-note\">Only {Many(view.Ten.Count, "stock", "stocks")} of the index rose in {month:MMMM yyyy}.</p>"));
        }

        html.Append("<p class=\"pk-note\">\"Made us\" is what the trade had made by the end of the month, after trading costs. The six strategies are counted, each in its own account of $100,000. Where more than one could have bought the stock, the row tells of the one that got furthest.</p>");

        if (month < WinnerMonths.PaperFrom && view.WorkedOn is { } worked)
        {
            html.Append(Formatted($"<p class=\"pk-note\">Worked on {LongDay(worked)}, with the settings each strategy ran that day.</p>"));
        }
        else if (view.Started.Count > 0)
        {
            html.Append(Formatted($"<p class=\"pk-note\" data-winners-started>Settings that began inside the month, so what came before them is not here: {string.Join(", ", view.Started.Select(one => StrategyNames.Of(one.Family) + " on " + ShortDay(one.From)))}.</p>"));
        }

        return html.ToString();
    }

    public static string WinnersYear(WinnersView view, DateOnly month, Func<DateOnly, string> href)
    {
        var months = view.OfItsYear;
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"list-table w-year\"><thead><tr><th>Month</th>");

        html.Append(string.Concat(WinnerReasons.All.Select(reason => $"<th class=\"r\">{Escaped(reason.Short)}</th>"))).Append("</tr></thead><tbody>");

        foreach (var one in months)
        {
            html.Append(FormattableString.Invariant($"<tr data-winners-month=\"{one.Month:yyyy-MM}\"{(one.Month == month ? " class=\"me\" aria-current=\"true\"" : string.Empty)}><th scope=\"row\"><a href=\"{Escaped(href(one.Month))}\">{one.Month:MMM yyyy}</a></th>"));

            foreach (var reason in WinnerReasons.All)
            {
                var count = one.Of(reason.Name);

                html.Append(Formatted($"<td class=\"r{(reason.Name == WinnerReasons.Caught && count > 0 ? " w-has" : string.Empty)}\" data-l=\"{Escaped(reason.Short)}\" data-reason=\"{reason.Name}\">{(WinnersShows(reason.Name, one.Month) ? count.ToString(Invariant) : WinnersCant)}</td>"));
            }

            html.Append("</tr>");
        }

        html.Append(FormattableString.Invariant($"</tbody><tfoot><tr data-winners-all><th scope=\"row\">{(months.Count == 12 ? "All of " : "So far in ")}{month:yyyy}</th>"));

        foreach (var reason in WinnerReasons.All)
        {
            html.Append(Formatted($"<td class=\"r\" data-l=\"{Escaped(reason.Short)}\" data-reason=\"{reason.Name}\">{(months.Any(one => WinnersShows(reason.Name, one.Month)) ? months.Sum(one => one.Of(reason.Name)).ToString(Invariant) : WinnersCant)}</td>"));
        }

        return html.Append("</tr></tfoot></table></div><p class=\"pk-note\">Press a month to open it. Each row adds up to the stocks of its month.</p>").ToString();
    }

    public static string WinnersRead() =>
        "<ul class=\"w-read\">"
        + string.Concat(new (string Lead, string Words)[]
        {
            ("Missing most of them is normal.", "Before they rise, the biggest winners look just like the biggest losers. On 26 Dec 2026, 54 signs were tried on each index and none told the two apart."),
            ("How far a stock rose", "is from its last close before the month to its last close of the month. Only stocks in the index as the month began are counted."),
            ("Months to December 2026", "show what today's settings would have done with past prices, in accounts that began empty in January 2019."),
            ("Months from January 2027", "show what the paper accounts did."),
            ("Past prices", "are as they stand after every later split and dividend, so a price here can differ from the one paid at the time."),
            ("A month is added", "once the monthly run after it has finished, on the first Saturday of the next month."),
        }.Select(line => $"<li><b>{line.Lead}</b> {line.Words}</li>"))
        + "</ul>";
}
