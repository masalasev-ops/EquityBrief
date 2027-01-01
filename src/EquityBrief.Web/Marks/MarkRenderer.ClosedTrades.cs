using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// Paper trading's Closed trades, a page of its own: the three lists Accounts drew, every rule's closed trades, the running
// revisions' trades together and every rule's own, each whole under one row of tabs, every strategy first and then one a
// strategy, ten rows a page. Every row is on the page as it is sent and the tabs and the arrows choose which stand shown, so the
// page turns with no server. Above each list one line adds up the trades of the tab shown, off the rows the accounts' statement reads.
// see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
public sealed partial class MarkRenderer
{
    public const string EveryStrategy = "Every strategy";

    // The three lists by the name each is counted under.
    public const string ClosedList = "ct-closed";

    public const string TogetherList = "ct-together";

    public const string OwnList = "ct-own";

    // A row as a tab draws it: its strategy, the statement's row it is, none where no account's statement holds it, whether its
    // trade is still open, and its markup.
    public sealed record TabbedRow(string Family, StatementTrade? Trade, bool Open, string Markup);

    // The strategies a tab stands for on the index, in the one order, each whether or not it has closed a trade.
    static string[] TabFamilies(PaperPageView page) =>
        [.. page.Accounts.Where(account => account.Head).Select(account => account.Family)
            .Concat(page.Statement.Select(row => row.Family))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(SetupFamilies.OrderOf)];

    // The statement's own row of a trade a list draws, so its sums are the statement's money.
    static StatementTrade? StatementOf(PaperPageView page, string family, string ticker, DateOnly bought) =>
        page.Statement.Where(row => row.Family == family)
            .SelectMany(row => row.Statement.Trades)
            .FirstOrDefault(trade => trade.Trade.Ticker == ticker && trade.Trade.Bought == bought);

    static string TabOf(string list, string family) => family.Length == 0 ? list : list + "-" + family;

    // One list under its tabs: the tabs, a line adding up each, the pager, the table and what a strategy with nothing says. A
    // trade the address names opens the page that holds it, and the list's own total stands under every strategy's tab alone.
    static string Tabbed(string list, IReadOnlyList<TabbedRow> rows, IReadOnlyList<string> families, string table, string nothing, string? family = null, string? trade = null, string total = "")
    {
        var size = App.SinglePageApp.TradesPage;
        var chosen = family is not null && families.Contains(family, StringComparer.Ordinal) ? family : string.Empty;
        TabbedRow[] shown = [.. rows.Where(row => chosen.Length == 0 || row.Family == chosen)];
        var holding = trade is { Length: > 0 } ? Array.FindIndex(shown, row => row.Markup.Contains($" data-key=\"{Escaped(trade)}\"", StringComparison.Ordinal)) : -1;
        var first = holding < 0 ? 0 : holding / size * size;
        var last = Math.Min(shown.Length, first + size);
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"ct-list\" data-ct-list=\"{list}\" data-ct-size=\"{size}\" data-ct-first=\"{first}\"><div class=\"rule-links on-chips ct-tabs\" role=\"group\" aria-label=\"The strategies\" data-as-worded>"));

        foreach (var one in families.Prepend(string.Empty))
        {
            var mark = one.Length == 0 ? string.Empty : FormattableString.Invariant($"<span class=\"fam-swatch\" data-family=\"{Escaped(one)}\"></span>");
            var held = rows.Count(row => one.Length == 0 || row.Family == one);

            html.Append(FormattableString.Invariant($"<button type=\"button\" class=\"rule-link\" data-ct-tab=\"{Escaped(one)}\" data-count-of=\"{Escaped(TabOf(list, one))}\" data-count=\"{held}\" aria-pressed=\"{Flag(one == chosen)}\">{mark}{Escaped(one.Length == 0 ? EveryStrategy : FamilyName(one))} {held:#,0}</button>"));
        }

        html.Append("</div>");

        foreach (var one in families.Prepend(string.Empty))
        {
            TabbedRow[] held = [.. rows.Where(row => one.Length == 0 || row.Family == one)];

            html.Append(held.Length == 0
                ? FormattableString.Invariant($"<p class=\"ct-sum degraded\" data-ct-sum=\"{Escaped(one)}\" data-closed=\"0\"{(one == chosen ? string.Empty : " hidden")}>{Escaped(one.Length == 0 ? nothing : FamilyName(one) + ": " + char.ToLowerInvariant(nothing[0]) + nothing[1..])}</p>")
                : SumLine(list, one, held, one == chosen));
        }

        html.Append(FormattableString.Invariant($"<div class=\"ap-pager\" data-ct-pager{(shown.Length == 0 ? " hidden" : string.Empty)}><span data-ct-place aria-live=\"polite\">{(shown.Length == 0 ? 0 : first + 1):#,0} to {last:#,0} of {shown.Length:#,0}</span>"));
        html.Append(FormattableString.Invariant($"<button type=\"button\" class=\"ap-arrow\" data-ct-step=\"-1\" aria-label=\"Previous page\"{(first == 0 ? " disabled" : string.Empty)}>&#8249;</button><button type=\"button\" class=\"ap-arrow\" data-ct-step=\"1\" aria-label=\"Next page\"{(last >= shown.Length ? " disabled" : string.Empty)}>&#8250;</button></div>"));
        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\" data-ct-table{(shown.Length == 0 ? " hidden" : string.Empty)}>"));

        // No trade on any tab, and no table beneath the line that says so.
        if (rows.Count == 0)
        {
            return html.Append("</div></div>").ToString();
        }

        html.Append(NamedOnAPhone(table)).Append("<tbody>");

        var at = 0;

        foreach (var row in rows)
        {
            var drawn = false;

            if (chosen.Length == 0 || row.Family == chosen)
            {
                drawn = at >= first && at < last;
                at++;
            }

            html.Append(TabbedMarkup(list, row, drawn));
        }

        html.Append(chosen.Length == 0 ? total : total.Replace(" data-ct-total>", " data-ct-total hidden>", StringComparison.Ordinal));

        return html.Append("</tbody></table></div></div>").ToString();
    }

    // A list's table with each column's heading, in the page's words, kept on it once: on a phone its trades stand one beneath the
    // other with no heads above them, and the stylesheet writes each heading before that column's figure.
    internal static string NamedOnAPhone(string table)
    {
        var names = ColumnHead().Matches(table).Select((head, at) => FormattableString.Invariant($"--h{at + 1}:'{PageWords.Said(head.Groups["said"].Value)}: '"));

        return table.Insert(table.IndexOf('>', StringComparison.Ordinal), " style=\"" + string.Join(';', names) + "\"");
    }

    [GeneratedRegex("<th(?=[ >])[^>]*>(?:<span class=\"th-t\">)?(?<said>[^<]*)")]
    private static partial Regex ColumnHead();

    // A list's row with the tab it stands under and the names its tabs count it by, hidden off the page shown.
    static string TabbedMarkup(string list, TabbedRow row, bool drawn)
    {
        const string Counted = " data-row-of=\"";

        var standing = row.Open ? "-open" : "-closed";
        var names = string.Join(' ', TabOf(list, string.Empty), TabOf(list, row.Family), TabOf(list, string.Empty) + standing, TabOf(list, row.Family) + standing);
        var head = row.Markup[..row.Markup.IndexOf('>', StringComparison.Ordinal)];
        var marked = head.Contains(Counted, StringComparison.Ordinal)
            ? head.Replace(Counted, Counted + Escaped(names) + " ", StringComparison.Ordinal)
            : head + Counted + Escaped(names) + "\"";

        return marked + FormattableString.Invariant($" data-ct-of=\"{Escaped(row.Family)}\"{(drawn ? string.Empty : " hidden")}") + row.Markup[head.Length..];
    }

    // One tab's trades added up: how many closed, gained and lost, what they came to together, and, where an account bought a stock
    // it held, what those left out of the rule's results made or lost and what the results count, which is the statement's own.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    static string SumLine(string list, string tab, IReadOnlyCollection<TabbedRow> rows, bool drawn)
    {
        StatementTrade[] closed = [.. rows.Where(row => !row.Open && row.Trade is not null).Select(row => row.Trade!)];
        var over = rows.Count(row => !row.Open);
        var unread = over - closed.Length;
        var open = rows.Count - over;
        var (gained, lost) = (closed.Count(trade => trade.Result > 0m), closed.Count(trade => trade.Result < 0m));
        var level = closed.Length - gained - lost;
        var together = closed.Sum(trade => trade.Result);
        var left = closed.Where(trade => trade.LeftOut).Sum(trade => trade.Result);
        var html = new StringBuilder(FormattableString.Invariant($"<p class=\"ct-sum\" data-ct-sum=\"{Escaped(tab)}\" data-closed=\"{over}\" data-gained=\"{gained}\" data-lost=\"{lost}\" data-together=\"{together.ToString("0.00", Invariant)}\" data-left-out=\"{left.ToString("0.00", Invariant)}\" data-counted=\"{(together - left).ToString("0.00", Invariant)}\"{(drawn ? string.Empty : " hidden")}>"));

        html.Append(FormattableString.Invariant($"<span data-count-of=\"{Escaped(TabOf(list, tab))}-closed\" data-count=\"{over}\"><b>{over:#,0}</b> closed</span> <span><b>{gained:#,0}</b> gained</span> <span><b>{lost:#,0}</b> lost</span>"));
        html.Append(level == 0 ? string.Empty : FormattableString.Invariant($" <span><b>{level:#,0}</b> level</span>"));
        html.Append(FormattableString.Invariant($" <span>together <b>{SignedMoney(together)}</b></span>"));
        html.Append(closed.Any(trade => trade.LeftOut)
            ? FormattableString.Invariant($" <span>{Escaped(OrderStatuses.LeftOutWords)} <b>{SignedMoney(left)}</b></span> <span>in the results <b>{SignedMoney(together - left)}</b></span>")
            : string.Empty);
        html.Append(open == 0 ? string.Empty : FormattableString.Invariant($" <span data-count-of=\"{Escaped(TabOf(list, tab))}-open\" data-count=\"{open}\"><b>{open:#,0}</b> open</span> <span>not added up</span>"));
        html.Append(unread == 0 ? string.Empty : FormattableString.Invariant($" <span data-unread=\"{unread}\"><b>{unread:#,0}</b> on no account's statement, not added up</span>"));

        return html.Append("</p>").ToString();
    }
}
