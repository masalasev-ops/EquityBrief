using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// The figures the pages draw of a strategy's account, each marked where it is drawn with the index, the strategy and which figure it is,
// around its own text alone. The night's check reads the pages as they are sent and holds every place a figure stands to every other.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public static class SameFigures
{
    public const string Mark = "data-same";

    public const string Open = "open";

    public const string Closed = "closed";

    // The trades bought, open and closed together, where a page draws the one count.
    public const string Trades = "trades";

    public const string Waiting = "waiting";

    public const string Since = "since";

    public const string Now = "now";

    public const string Made = "made";

    public const string Return = "return";

    public const string RuleReturn = "rule-return";

    public const string Fund = "fund";

    public const string StocksAgainst = "stocks-against";

    public const string AccountAgainst = "account-against";

    public const string Cash = "cash";

    public const string WaitingCost = "waiting-cost";

    // The strategies' accounts together on an index, named as a strategy is.
    public const string Together = "together";

    // The three indexes' together, named as an index is.
    public const string EveryIndex = "all";

    public static string Marked(string index, string strategy, string figure) =>
        FormattableString.Invariant($" {Mark}=\"{index} {strategy} {figure}\"");

    public static string Of(string index, string strategy, string figure, string drawn) =>
        FormattableString.Invariant($"<span{Marked(index, strategy, figure)}>{drawn}</span>");

    // The day a strategy's setting began, and the day the accounts together count from.
    public static string SinceDay(string index, string strategy, DateOnly since) =>
        Of(index, strategy, Since, FormattableString.Invariant($"{since:d MMM}"));

    // What an account made or lost in all, and that over what it started with: one figure in money and in per cent.
    // see: An account's return is its money over what it started with, and its rule's own result is named beside it
    public static string MadeOf(string index, string strategy, PaperStatement account) =>
        Of(index, strategy, Made, MarkRenderer.SignedMoney(account.Made));

    public static string ReturnOf(string index, string strategy, PaperStatement account) =>
        account.Return is { } made ? Of(index, strategy, Return, MarkRenderer.PaperPercent(made)) : NotRead;

    // The rule's own result where its account holds trades left out of it, those it bought of a stock it held; none otherwise.
    // see: A second trade a rule's account bought of a stock it held stays in the account and is left out of the rule's results
    public static string? RuleSaid(string index, string strategy, PaperStatement account) =>
        account.Trades.Any(trade => trade.LeftOut) && account.RuleReturn is { } own
            ? "The rule's own result, leaving out what it bought of a stock it already held: " + Of(index, strategy, RuleReturn, MarkRenderer.PaperPercent(own))
            : null;

    public static string FundOf(string index, string strategy, PaperStatement account) =>
        account.Fund is { } moved ? Of(index, strategy, Fund, MarkRenderer.PaperPercent(moved)) : NotRead;

    // An account's two comparisons with its index's fund, each under its name: its stocks, "no trade yet" where it bought none, and the
    // whole of it.
    // see: Each comparison with a fund is named for what it compares
    public static string Stocks(string index, string strategy, PaperStatement account) =>
        account.StocksAgainst is { } money ? Of(index, strategy, StocksAgainst, MarkRenderer.SignedMoney(money))
        : account.Trades.Count == 0 ? "<span class=\"degraded\">no trade yet</span>"
        : NotRead;

    public static string Account(string index, string strategy, PaperStatement account) =>
        account.AccountAgainst is { } money ? Of(index, strategy, AccountAgainst, MarkRenderer.SignedMoney(money)) : NotRead;

    const string NotRead = "<span class=\"degraded\">not read</span>";

    const string StocksSaid = "What its trades made beside the same money in the fund, over each trade's own days.";

    const string AccountSaid = "What the account made beside its full start put in the fund on its first day.";

    // The two comparisons' column headings, the second at a heading's length with its whole name opening its meaning.
    public static string Heads { get; } =
        Meanings.Heading(PaperStatement.StocksAgainstWords, StocksSaid, "r")
        + Meanings.Short(PaperStatement.AccountAgainstShort, PaperStatement.AccountAgainstWords, "r", AccountSaid);

    // What sets the two apart, beneath a table that draws them both.
    public const string Apart =
        "<p class=\"sh-line\" data-against-said><b>" + PaperStatement.StocksAgainstWords + ":</b> what its trades made beside the same money in the fund, over each trade's own days. <b>"
        + PaperStatement.AccountAgainstWords + ":</b> what the account made beside its full start put in the fund on its first day. Cash waiting for a trade earns nothing, so the two differ.</p>";

    // The index a page's address names, as its figures are marked by.
    public static string IndexOf(string universe) => Universes.Of(universe).Code;
}
