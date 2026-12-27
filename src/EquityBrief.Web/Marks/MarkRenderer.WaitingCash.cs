using System.Text;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// What an account has free beside what its waiting orders would all cost, drawn wherever a page lists them.
// see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
public sealed partial class MarkRenderer
{
    public const string NoCashLeft = "An order with no free cash left for it is not bought.";

    // A line a strategy with an order waiting, and beneath them once what follows where the cash runs out; nothing where none waits. A
    // strategy's own page holds its count to the list beneath it, and any other page to that list, but for a past night's: its orders are
    // that night's, and the strategy's page lists the newest's.
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    public static string WaitingCashLines(IEnumerable<WaitingCash> waiting, string index, bool ownPage = false, bool past = false)
    {
        var universe = App.Universes.ByCode(index)?.Word ?? App.Universes.Large.Word;
        var lines = new StringBuilder();

        foreach (var one in waiting)
        {
            var address = new PaperLink(universe, Rule: one.Strategy).Href;
            string Counted(string words) =>
                past ? Escaped(words)
                : ownPage ? App.SinglePageApp.CountSame(TabCount(WaitingTab), one.Orders, words)
                : App.SinglePageApp.CountAt(TabCount(WaitingTab), one.Orders, address, words);

            lines.Append(Invariant, $"<li data-strategy=\"{Escaped(one.Strategy)}\"><b>{Escaped(FamilyName(one.Strategy))}</b> {WaitingCashSaid(one, Counted, (figure, drawn) => SameFigures.Of(index, one.Strategy, figure, drawn))}</li>");
        }

        return lines.Length == 0 ? string.Empty : Formatted($"<div class=\"wait-cash\"><ul>{lines}</ul><p>{NoCashLeft}</p></div>");
    }

    // What an account has free and what its orders cost, after its name: "has $5,942 free cash. Its 13 waiting orders, 2 of them placed on
    // 24 Dec, would cost up to $107,902 if all were bought." An order buys at its price or under it, so what it costs is at most that.
    public static string WaitingCashSaid(WaitingCash one, Func<string, string> counted, Func<string, string, string> same)
    {
        var alone = one.Orders == 1;
        var placed = one.Placed == 0 ? string.Empty
            : FormattableString.Invariant($", {(alone ? string.Empty : one.Placed == one.Orders ? "all " : one.Placed + " of them ")}placed on {one.Night:d MMM},");
        var cost = one.Cost is { } all
            ? " would cost up to " + same(SameFigures.WaitingCost, FormattableString.Invariant($"${all:#,0}")) + (alone ? " if it was bought." : " if all were bought.")
            : alone ? " buys at the next open, so what it would cost is not known yet." : " buy at the next open, so what they would cost is not known yet.";

        return "has " + same(SameFigures.Cash, FormattableString.Invariant($"${one.Cash:#,0}")) + " free cash. Its "
            + same(SameFigures.Waiting, counted(FormattableString.Invariant($"{one.Orders} waiting {(alone ? "order" : "orders")}"))) + placed + cost;
    }
}
