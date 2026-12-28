using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A revision a change replaced, drawn on its strategy's page beside the one that took its place: how each buys and sells where the two
// differ, and what each has bought, sold and made since the change, off its own account. It stands there and on a page of its own, in no
// list of variants and in no total.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public sealed partial class MarkRenderer
{
    public const string BesideRegion = "paper-beside";

    // "Revision 4 beside revision 5".
    public static string BesideTitle(ReplacedRule replaced) =>
        RevisionView.Named(replaced.Number) + " beside " + Now(replaced).ToLowerInvariant();

    public static string BesideSaid(ReplacedRule replaced) =>
        FormattableString.Invariant($"{RevisionView.Named(replaced.Number)} was replaced on {RevisionView.Day(replaced.Replaced)}. It goes on trading on paper with its own money, so the two can be compared, and it counts in no total.");

    // In the hours between the change and the first night of the new revision, which both are counted from.
    public static string BesideFrom(ReplacedRule replaced) =>
        BesideSaid(replaced) + FormattableString.Invariant($" The two stand side by side here once the night of {RevisionView.Day(replaced.Replaced)} has run.");

    static string Now(ReplacedRule replaced) => RevisionView.Named(replaced.Number + 1);

    public string BesideCard(PaperPageView page, PaperAccountView head, PaperAccountView beside, PaperLink link)
    {
        if (beside.Replaced is not { } replaced)
        {
            return string.Empty;
        }

        var (now, was, day) = (Now(replaced), RevisionView.Named(replaced.Number), replaced.Replaced);
        var own = (link with { Rule = head.Family, Pick = beside.Key, Tab = null, Page = 1 }).Href;
        var html = new StringBuilder(FormattableString.Invariant($"<div class=\"revision-card beside-card\" data-as-worded data-beside=\"{Escaped(beside.Key)}\" data-replaced=\"{DayOf(day)}\">"));

        html.Append(PlansApart(page, head, beside, now, was));
        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table beside-table\" data-beside-table><thead><tr><th>Since the close of {day:d MMM}</th><th class=\"r\">{Escaped(now)}</th><th class=\"r\"><a href=\"{Escaped(own)}\">{Escaped(was)}</a></th></tr></thead><tbody>"));

        void Row(string key, string words, Func<PaperAccountView, string> cell) =>
            html.Append(FormattableString.Invariant($"<tr data-row=\"{key}\"><td>{Escaped(words)}</td>{cell(head)}{cell(beside)}</tr>"));

        IReadOnlyList<PaperBoughtView> Trades(PaperAccountView account) => page.Traded.GetValueOrDefault(account.Key) ?? [];

        // What each holds and waits for now is held to the rows it counts: the running one's lists on this page, the replaced one's on its own.
        string Listed(PaperAccountView account, string tab, int count) =>
            "<td class=\"r num\">" + (ReferenceEquals(account, head)
                ? App.SinglePageApp.CountSame(TabCount(tab), count, count.ToString(Invariant))
                : App.SinglePageApp.CountAt(TabCount(tab), count, Escaped(own), count.ToString(Invariant))) + "</td>";

        Row("made", "Made or lost", account => MadeSince(account, day) is { } made ? ResultCell(made, "made") : "<td class=\"r num\" data-made=\"none\">-</td>");
        Row("bought", "Trades bought", account => CountCell(Trades(account).Count(trade => trade.Bought > day)));
        Row("sold", "Trades sold", account => CountCell(Trades(account).Count(trade => trade.Closed is not null && trade.Ended > day)));
        Row("open", "Open now", account => Listed(account, OpenTab, Trades(account).Count(trade => trade.Open is not null)));
        Row("waiting", "Waiting to buy now", account => Listed(account, WaitingTab, page.Waiting.GetValueOrDefault(account.Key)?.Count ?? 0));
        Row("now", "The account now", account => account.Walk is { Values.Count: > 0 } walk ? MoneyCell(walk.Held ?? walk.Values[^1].Value, "now") : "<td class=\"r num\" data-now=\"none\">-</td>");

        html.Append("</tbody></table></div>");
        html.Append(FormattableString.Invariant($"<p class=\"plan-foot\" data-beside-said>{Escaped(AheadSaid(MadeSince(head, day), MadeSince(beside, day), now, was, head.Walk?.Values[^1].Session == day))} <a href=\"{Escaped(own)}\">See {Escaped(was.ToLowerInvariant())}'s own trades</a>.</p>"));
        html.Append(page.News is { From: not null } ? FormattableString.Invariant($"<p class=\"plan-foot\" data-beside-news>{Escaped(NewsUnreadFor(was))}</p>") : string.Empty);

        return html.Append("</div>").ToString();
    }

    // What an account has made since the close of a session, its value now less its value then; none where its walk reaches no such
    // session. The new revision's account begins at that close, with nothing bought.
    public static decimal? MadeSince(PaperAccountView account, DateOnly day)
    {
        var values = (account.Walk?.Values ?? []).Where(one => one.Session >= day).ToArray();

        return values.Length == 0 ? null : values[^1].Value - values[0].Value;
    }

    // see: Each strategy runs on paper without the news check beside its account
    public static string NewsUnreadFor(string revision) =>
        "No news is read for " + revision.ToLowerInvariant() + "'s orders, so it buys what the morning check would stop.";

    // Which of the two has made more since the change, in one sentence; on the first night of the new one, that both start there.
    static string AheadSaid(decimal? made, decimal? other, string now, string was, bool first) =>
        first || made is not { } own || other is not { } its ? "Both are counted from that close, so there is nothing to compare yet."
        : Math.Round(own - its, 0, MidpointRounding.AwayFromZero) is var apart && apart == 0m ? now + " has made as much as " + was.ToLowerInvariant() + " since then."
        : FormattableString.Invariant($"{now} is ${Math.Abs(apart):#,0} {(apart > 0m ? "ahead of" : "behind")} {was.ToLowerInvariant()} since then.");

    // A count since the change, which no list of either page holds.
    static string CountCell(int count) => FormattableString.Invariant($"<td class=\"r num\" data-record-count>{count}</td>");

    // How each of the two buys and sells, the parts of their plans that differ alone.
    static string PlansApart(PaperPageView page, PaperAccountView head, PaperAccountView beside, string now, string was)
    {
        if (page.Plans.GetValueOrDefault(head.Key) is not { } runs || page.Plans.GetValueOrDefault(beside.Key) is not { } ran)
        {
            return string.Empty;
        }

        (string Name, string One, string Other)[] parts =
        [
            ("How it buys", runs.Buys, ran.Buys),
            ("When it sells at a loss", runs.Loss, ran.Loss),
            ("When it takes profit", runs.Profit, ran.Profit),
            ("Time limit", runs.Limit, ran.Limit),
        ];

        return "<div class=\"plan-box\" data-plan=\"apart\">"
            + string.Concat(parts.Where(part => part.One != part.Other).Select(part => FormattableString.Invariant($"<div class=\"k\">{Escaped(part.Name)}</div><div class=\"v\"><b>{Escaped(now)}:</b> {Escaped(part.One)}<br><b>{Escaped(was)}:</b> {Escaped(part.Other)}</div>")))
            + "</div>";
    }
}
