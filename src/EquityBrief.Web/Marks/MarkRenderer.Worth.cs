using System.Text;
using EquityBrief.Core.Loop;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// Every paper trade the settings running now bought as of a night, each under its one cause, with each stock's company, and how each
// strategy's account stands on each index as every page draws it.
public sealed record WorthView(DateOnly Night, TradesCaused Caused, IReadOnlyDictionary<string, string> Companies)
{
    public IReadOnlyList<IndexStandings> Standings { get; init; } = [];
}

// The report's first part: what the paper trades made beside the same money in their index funds by the size of company, why each that
// lost did, the three checks put forward as ideas to test, and every trade. Each count and each sum carries the words of the rows it is
// taken from, so the sweep holds every figure of the page to those rows and the rows to the accounts.
// see: The report comes first in two early parts, and no rule change is approved before the years to 2018 stand on its page
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public sealed partial class MarkRenderer
{
    const string WorthLost = WorthWords.Sold + " " + WorthWords.Down;

    const string WorthMade = WorthWords.Sold + " " + WorthWords.Up;

    const string WorthNotRead = "<span class=\"degraded\">not read</span>";

    static string WorthAnd(string words, string more) => (words + " " + more).Trim();

    // What a figure is of, in the words of its rows, with their count and their two sums.
    static string WorthOf(string words, TradeTally trades) =>
        Formatted($" data-worth-of=\"{words}\" data-worth-n=\"{trades.Count}\" data-worth-money=\"{trades.Together:0.00}\" data-worth-fund=\"{trades.InTheFund:0.00}\"");

    static string WorthCount(TradesCaused caused, string words, string? said = null)
    {
        var trades = caused.Tally(words);

        return Formatted($"<span{WorthOf(words, trades)}>{trades.Count}{(said is null ? string.Empty : " " + said)}</span>");
    }

    static string WorthMoney(TradesCaused caused, string words) => SignedMoney(caused.Tally(words).Together);

    static string WorthStands(decimal money, string above = "up", string below = "down", string at = "level") =>
        Math.Round(money, 0, MidpointRounding.AwayFromZero) switch
        {
            > 0m and var up => Money(up) + " " + above,
            < 0m and var down => Money(-down) + " " + below,
            _ => at,
        };

    // How the trades of some words stand, those down and those up apart.
    static string WorthDownAndUp(TradesCaused caused, string words) =>
        string.Join(", ", new[] { (Side: WorthWords.Down, Said: "down"), (Side: WorthWords.Up, Said: "up") }
            .Select(side => (Words: WorthAnd(words, side.Side), side.Said))
            .Where(side => caused.Tally(side.Words).Count > 0)
            .Select(side => WorthCount(caused, side.Words, side.Said) + " " + WorthMoney(caused, side.Words)));

    // The page's opening: how the trades stand beside their funds, how many of them lost with nothing known against them, and what the
    // page cannot say yet.
    public static string WorthSummary(TradesCaused caused)
    {
        var all = caused.Tally(string.Empty);

        if (all.Count == 0)
        {
            return CardSummary("The settings running now have bought no paper trade yet.");
        }

        var (alone, finished, lost) = (all.Count == 1, caused.Tally(WorthWords.Sold).Count, caused.Tally(WorthLost).Count);
        var beside = all.AgainstTheFund is { } against ? Formatted($", {WorthStands(against, "ahead of", "behind", "level with")} the same money in {(alone ? "its index fund" : "their index funds")}") : string.Empty;

        return Formatted($"<p class=\"card-summary\" data-summary>The <span{WorthOf(string.Empty, all)}>{Counted(all.Count, "trade", "trades")}</span> the settings running now have bought {(alone ? "stands" : "stand")} {WorthStands(all.Together)}{(alone ? string.Empty : " together")}{beside}.</p><ul class=\"worth-lines\">")
            + (finished == 0 ? "<li>None has finished yet.</li>" : Formatted($"<li>{WorthCount(caused, WorthWords.Sold, "finished")}: {WorthCount(caused, WorthLost, "sold at a loss")}, {WorthMoney(caused, WorthLost)}, and {WorthCount(caused, WorthMade, "at a gain")}, {WorthMoney(caused, WorthMade)}.</li>"))
            + (all.Count == finished ? string.Empty : Formatted($"<li>{WorthCount(caused, WorthWords.Open, "still open")}, {WorthMoney(caused, WorthWords.Open)} as {(all.Count - finished == 1 ? "it stands" : "they stand")}.</li>"))
            + (lost == 0 ? string.Empty : Formatted($"<li>Nothing was known against {WorthCount(caused, WorthAnd(WorthLost, WorthWords.Unknown))} of the {lost} that lost money, before the buy.</li>"))
            + "<li>The paper record has too few finished trades to judge a strategy, so each verdict will rest on the past years.</li>"
            + "<li>Still to come on this page: each strategy against its fund over the past years, which of them pass, and what to change.</li>"
            + "<li>News that came out after a buy has not been read. No rule changes from this page.</li></ul>";
    }

    // Each strategy's trades on each index beside the same money in the index's fund, large, mid and small caps apart, with its whole
    // account beside the fund as every page draws it.
    public static string WorthSizes(TradesCaused caused, IReadOnlyList<IndexStandings> standings)
    {
        string Row(string name, string words, decimal? whole, string? index = null, string? strategy = null)
        {
            var trades = caused.Tally(words);

            string Part(string state, string said) =>
                WorthAnd(words, state) is var own && caused.Tally(own).Count == 0 ? string.Empty : WorthCount(caused, own, said) + " " + WorthMoney(caused, own);

            string[] parts = [.. new[] { Part(WorthLost, "sold at a loss"), Part(WorthMade, "sold at a gain"), Part(WorthWords.Open, "open") }.Where(part => part.Length > 0)];

            string Same(string figure, string drawn) => index is null || strategy is null ? drawn : SameFigures.Of(index, strategy, figure, drawn);

            string Money(decimal? money, string? figure = null) => money is not { } read ? WorthNotRead : figure is null ? SignedMoney(read) : Same(figure, SignedMoney(read));

            return Formatted($"<tr{(strategy is null or SameFigures.Together ? " class=\"worth-all\"" : string.Empty)}{WorthOf(words, trades)}><td>{Escaped(name)}")
                + (trades.Count == 0
                    ? Formatted($"<span class=\"row-note\">{Same(SameFigures.Trades, "No trade yet")}</span></td><td class=\"r\">-</td><td class=\"r\">-</td><td class=\"r\">-</td>")
                    : Formatted($"<span class=\"row-note\">{Same(SameFigures.Trades, Counted(trades.Count, "trade", "trades"))}: {string.Join(", ", parts)}</span></td><td class=\"r num\">{Money(trades.Together, SameFigures.Made)}</td><td class=\"r num\">{Money(trades.InTheFund)}</td><td class=\"r num\">{Money(trades.AgainstTheFund, SameFigures.StocksAgainst)}</td>"))
                + Formatted($"<td class=\"r num\">{Money(whole, SameFigures.AccountAgainst)}</td></tr>");
        }

        string[] beside =
        [
            .. Universes.Offered
                .Select(size => (size.Cap, Trades: caused.Tally(size.Code)))
                .Where(size => size.Trades is { Count: > 0, AgainstTheFund: not null })
                .Select((size, at) => size.Cap + "s " + (at == 0 ? "stand " : string.Empty) + WorthStands(size.Trades.AgainstTheFund!.Value, "ahead", "behind")),
        ];
        var html = new StringBuilder(CardSummary(beside.Length == 0 ? "No trade has a fund to stand beside yet." : "Beside the same money in their index funds, " + Joined(beside) + "."));

        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl worth-tbl\"><thead><tr><th>Strategy</th><th class=\"r\">Together</th><th class=\"r\">The same money in its fund</th>{SameFigures.Heads}</tr></thead><tbody>"));

        foreach (var size in Universes.Offered)
        {
            var standing = standings.FirstOrDefault(one => one.Index == size.Code);

            html.Append(Row(Capitalised(size.Cap) + "s, " + size.Name, size.Code, standing?.Together.AccountAgainst, size.Code, SameFigures.Together));
            html.Append(string.Concat(LoopDecisions.LoopFamilies.Select(family => Row(FamilyName(family), size.Code + " " + family, standing?.Of(family)?.AccountAgainst, size.Code, family))));
        }

        // Every index's row added.
        // see: The total of what the accounts made over their fund is the sum of the rows above it, on every page
        decimal?[] each = [.. standings.Select(one => one.Together.AccountAgainst)];
        var every = each.Length > 0 && each.All(one => one is not null) ? each.Sum() : null;

        return html.Append(Row("All of them", string.Empty, every, SameFigures.EveryIndex, SameFigures.Together)).Append("</tbody></table></div>").Append(SameFigures.Apart).ToString();
    }

    static string CauseSaid(string cause) => cause switch
    {
        TradeCauses.Results => Formatted($"Results due within {OrderNewsDays.ResultsWithin} trading days"),
        TradeCauses.News => "Bad company news",
        TradeCauses.Through => "Opened through its buy price",
        TradeCauses.Fell => "Fell far more than its index at the open",
        TradeCauses.Reward => "Less to gain than to lose",
        TradeCauses.Stop => "Stop too close to the price paid",
        TradeCauses.Reported => "Fell on results that came out after the buy",
        TradeCauses.Market => "Its index fell with it",
        TradeCauses.Sector => "Its sector fell with it",
        TradeCauses.Own => "It fell on its own",
        _ => throw new ArgumentException($"'{cause}' names no cause.", nameof(cause)),
    };

    static string MovesOf(double moves) =>
        moves == 0.5 ? "half a typical day's move" : moves == 1 ? "a typical day's move" : Formatted($"{moves:0.#} typical days' moves");

    // Each cause with the trades it explains, sold and open, down and up. What was known before a buy marks trades that made money too;
    // what came after one explains a fall alone.
    public static string WorthCauses(TradesCaused caused)
    {
        string Row(string said, string words, bool group = false, bool fallsAlone = false)
        {
            string Cell(string state, bool falls)
            {
                var own = WorthAnd(words, state);
                var trades = caused.Tally(own);

                return fallsAlone && !falls
                    ? "<td class=\"r\">-</td>"
                    : Formatted($"<td class=\"r num\"{WorthOf(own, trades)}>{trades.Count}{(trades.Count == 0 ? string.Empty : Formatted($"<span class=\"row-note\">{SignedMoney(trades.Together)}</span>"))}</td>");
            }

            return Formatted($"<tr class=\"{(group ? "worth-all" : "worth-in")}\"><td>{Escaped(said)}</td>{Cell(WorthLost, true)}{Cell(WorthMade, false)}{Cell(WorthWords.Open + " " + WorthWords.Down, true)}{Cell(WorthWords.Open + " " + WorthWords.Up, false)}</tr>");
        }

        return CardSummary("Each trade stands under one cause, the first that fits. What was known before the buy comes first, because it could have stopped the buy.")
            + "<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl worth-tbl\"><thead><tr><th>Cause</th><th class=\"r\">Sold at a loss</th><th class=\"r\">Sold at a gain</th><th class=\"r\">Open, down</th><th class=\"r\">Open, up</th></tr></thead><tbody>"
            + Row("Something was known before the buy", WorthWords.Known, group: true)
            + string.Concat(TradeCauses.BeforeTheBuy.Select(cause => Row(CauseSaid(cause), cause)))
            + Row("Nothing was known before the buy", WorthWords.Unknown, group: true)
            + string.Concat(TradeCauses.AfterTheBuy.Select(cause => Row(CauseSaid(cause), cause, fallsAlone: true)))
            + Row("All of them", string.Empty, group: true)
            + "</tbody></table></div>" + WorthTold;
    }

    // How each cause is told, behind a press.
    static string WorthTold { get; } =
        "<details class=\"news-more\"><summary>How each cause is told</summary><ul class=\"worth-lines\">"
        + string.Concat(new (string Cause, string Told)[]
        {
            (TradeCauses.Results, "the next results date on file that morning."),
            (TradeCauses.News, Formatted($"a story or filing the news check stops a buy on for {OrderNewsDays.Stops} trading days, or a fall of {MovesOf(FirstClose.Large)} or more on the company's own news.")),
            (TradeCauses.Through, $"it opened at least {MovesOf(TradeCauses.ThroughMoves)} under the price its order waited at, or under the night's close where it was bought at the next open."),
            (TradeCauses.Fell, $"it opened lower, and at least {MovesOf(TradeCauses.FellMoves)} further down than its index's fund."),
            (TradeCauses.Reward, "its take-profit stood nearer the price paid than its stop did."),
            (TradeCauses.Stop, $"it stood under {MovesOf(OrderGates.LeastStopMoves)} below the price paid."),
            (TradeCauses.Reported, $"it closed {MovesOf(TradeCauses.OnResultsMoves)} or more lower on the first trading day after them."),
            (TradeCauses.Market, "its index's fund fell at least half as much in per cent, from the close before the buy to the last one before it sold."),
            (TradeCauses.Sector, "its sector's fund did over the same days, and its index's did not."),
            (TradeCauses.Own, "none of the others fits."),
        }.Select(one => Formatted($"<li><b>{Escaped(CauseSaid(one.Cause))}:</b> {Escaped(one.Told)}</li>")))
        + "</ul></details>";

    // The strategies that have a trade of some words, in the menu's order and each on its indexes, with the words of its own.
    static IReadOnlyList<(string Name, string Family, string Index, string Words)> WorthStrategies(TradesCaused caused, string words) =>
    [
        .. LoopDecisions.LoopFamilies
            .SelectMany(family => Universes.Offered.Select(size => (Name: FamilyName(family) + ", " + size.Name, Family: family, Index: size.Code, Words: words + " " + size.Code + " " + family)))
            .Where(one => caused.Tally(one.Words).Count > 0),
    ];

    // The three checks, each with how its trades and the others stand, a row for each strategy that has one, and the idea it leaves to
    // test.
    // see: A monthly reshuffle bought in two or four parts a week apart is tested against buying it all on the day
    public static string WorthChecks(TradesCaused caused) =>
        CardSummary("Three ideas to test, each with how its trades and the others stand. None is a rule.")
        + "<p class=\"sh-line\">Sold and open trades are counted together here, and a trade may stand under more than one idea. Each table draws only the strategies with such a trade.</p>"
        + WorthReshuffles(caused)
        + WorthCheck(
            caused, WorthWords.Shared, "Several stocks of one industry in one account",
            "shared its account with another stock of its industry", "shared their account with another stock of their industry",
            "No account has owned two stocks of one industry at once.",
            "To test over the past years: at most 10%, 20% or 30% of the account in one industry.")
        + WorthCheck(
            caused, WorthWords.LessToGain, "Less to gain than to lose",
            "had less to gain than to lose at the price paid", "had less to gain than to lose at the price paid",
            "No trade was bought with less to gain than to lose.",
            "To test over the past years: at least $1, $1.50 or $2 to gain for each $1 at risk.");

    static string WorthReshuffles(TradesCaused caused)
    {
        var html = new StringBuilder("<h4>Everything bought on one reshuffle day</h4>");
        var all = caused.Tally(WorthWords.Reshuffle);

        html.Append(Formatted($"<p class=\"sh-line\">{Escaped(Joined([.. WhyTradesLost.Monthly.Select(FamilyName)]))} each buy everything on one day a month. "));

        if (all.Count == 0)
        {
            return html.Append("Neither has bought under its running settings yet.</p>").ToString();
        }

        static string Better(decimal by) => WorthStands(by, "better", "worse", "the same");

        decimal Change(int parts) => caused.InParts.Sum(one => one.InParts.Single(change => change.Parts == parts).Together);

        html.Append(Formatted($"{WorthCount(caused, WorthWords.Reshuffle, all.Count == 1 ? "trade stands" : "trades stand")} {WorthStands(all.Together)}: {WorthDownAndUp(caused, WorthWords.Reshuffle)}. "));
        html.Append(Formatted($"Bought {Joined([.. WhyTradesLost.Parts.Select((parts, at) => Formatted($"in {parts} parts{(at > 0 ? " " : all.Count == 1 ? " a week apart it would stand " : " a week apart they would stand ")}{Better(Change(parts))}"))])}.</p>"));
        html.Append(Formatted($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl worth-tbl\"><thead><tr><th>Strategy</th><th class=\"r\">As bought</th>{string.Concat(WhyTradesLost.Parts.Select(parts => Formatted($"<th class=\"r\">In {parts} parts</th>")))}</tr></thead><tbody>"));

        foreach (var one in WorthStrategies(caused, WorthWords.Reshuffle))
        {
            var trades = caused.Tally(one.Words);

            string Side(string side, string said, decimal by) => caused.Tally(one.Words + " " + side).Count == 0 ? string.Empty : SignedMoney(by) + " on those " + said;

            string Cell(PartsChange change) => Formatted($"<td class=\"r num\">{Better(change.Together)}<span class=\"row-note\">{string.Join(", ", new[] { Side(WorthWords.Down, "down", change.Losing), Side(WorthWords.Up, "up", change.Winning) }.Where(side => side.Length > 0))}</span></td>");

            html.Append(Formatted($"<tr{WorthOf(one.Words, trades)}><td>{Escaped(one.Name)}</td><td class=\"r num\">{SignedMoney(trades.Together)}<span class=\"row-note\">{WorthDownAndUp(caused, one.Words)}</span></td>{string.Concat(caused.InParts.Single(own => own.Family == one.Family && own.Index == one.Index).InParts.Select(Cell))}</tr>"));
        }

        return html.Append("</tbody></table></div><p class=\"sh-line\"><b>To test over the past years: each reshuffle bought in 2 or 4 parts a week apart.</b></p>").ToString();
    }

    static string WorthCheck(TradesCaused caused, string words, string heading, string one, string many, string none, string toTest)
    {
        var html = new StringBuilder(Formatted($"<h4>{Escaped(heading)}</h4>"));
        var (marked, all) = (caused.Tally(words), caused.Tally(string.Empty));

        if (marked.Count == 0)
        {
            return html.Append(Formatted($"<p class=\"sh-line\">{Escaped(none)}</p>")).ToString();
        }

        html.Append(Formatted($"<p class=\"sh-line\">{WorthCount(caused, words, marked.Count == 1 ? "trade " + one : "trades " + many)}. {(marked.Count == 1 ? "It stands" : "They stand")} {WorthStands(marked.Together)}: {WorthDownAndUp(caused, words)}."));
        html.Append(all.Count == marked.Count ? string.Empty : Formatted($" The other {all.Count - marked.Count} {(all.Count - marked.Count == 1 ? "stands" : "stand")} {WorthStands(all.Together - marked.Together)}."));
        html.Append("</p><div class=\"tbl-wrap\"><table class=\"list-table sums-tbl worth-tbl\"><thead><tr><th>Strategy</th><th class=\"r\">These trades</th><th class=\"r\">Its other trades</th></tr></thead><tbody>");

        foreach (var strategy in WorthStrategies(caused, words))
        {
            var (these, every) = (caused.Tally(strategy.Words), caused.Tally(strategy.Index + " " + strategy.Family));

            html.Append(Formatted($"<tr{WorthOf(strategy.Words, these)}><td>{Escaped(strategy.Name)}</td><td class=\"r num\">{SignedMoney(these.Together)}<span class=\"row-note\">{WorthDownAndUp(caused, strategy.Words)}</span></td>"));
            html.Append(every.Count == these.Count
                ? "<td class=\"r\">none</td></tr>"
                : Formatted($"<td class=\"r num\">{SignedMoney(every.Together - these.Together)}<span class=\"row-note\">{Counted(every.Count - these.Count, "trade", "trades")}</span></td></tr>"));
        }

        return html.Append(Formatted($"</tbody></table></div><p class=\"sh-line\"><b>{Escaped(toTest)}</b></p>")).ToString();
    }

    // Every trade sold at a loss under its cause, the largest loss first, and behind a press each those that made money and those still
    // open.
    public static string WorthTrades(WorthView view)
    {
        var caused = view.Caused;
        var (lost, made, open) = (caused.Tally(WorthLost).Count, caused.Tally(WorthMade).Count, caused.Tally(WorthWords.Open).Count);
        string[] rest = [.. new[] { made == 0 ? string.Empty : Formatted($"{made} that made money"), open == 0 ? string.Empty : Formatted($"{open} still open") }.Where(part => part.Length > 0)];
        var html = new StringBuilder(CardSummary(
            (lost == 0 ? "No trade has sold at a loss yet."
                : lost == 1 ? "The one trade that lost money, under why it did."
                : Formatted($"The {lost} trades that lost money, grouped by why each did, the largest loss first."))
            + (rest.Length == 0 ? string.Empty : Formatted($" The {string.Join(" and the ", rest)} {(made + open == 1 ? "follows" : "follow")}."))));

        foreach (var cause in TradeCauses.BeforeTheBuy.Concat(TradeCauses.AfterTheBuy).Where(cause => caused.Tally(WorthAnd(cause, WorthLost)).Count > 0))
        {
            var words = WorthAnd(cause, WorthLost);

            html.Append(Formatted($"<h4>{Escaped(CauseSaid(cause))}: {WorthCount(caused, words, caused.Tally(words).Count == 1 ? "trade" : "trades")}, {WorthMoney(caused, words)}</h4>"));
            html.Append(WorthTable(view, caused.Those(words).OrderBy(one => one.Result), "Sold", "Lost"));
        }

        string More(string said, string words, string table) =>
            Formatted($"<details class=\"news-more\"><summary>{Escaped(said)}: {WorthCount(caused, words)}, {WorthMoney(caused, words)}</summary>{table}</details>");

        html.Append(made == 0 ? string.Empty : More("The trades that made money", WorthMade, WorthTable(view, caused.Those(WorthMade).OrderByDescending(one => one.Result), "Sold", "Made")));
        html.Append(open == 0 ? string.Empty : More("The open trades as they stand", WorthWords.Open, WorthTable(view, caused.Those(WorthWords.Open).OrderBy(one => one.Result), "Price now", "Up or down")));

        return html.ToString();
    }

    static string WorthTable(WorthView view, IEnumerable<CausedTrade> trades, string sold, string made) =>
        Formatted($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl news-list worth-tbl worth-each\"><thead><tr><th>Stock</th><th class=\"r\">Bought</th><th class=\"r\">{sold}</th><th class=\"r\">{made}</th><th>Known before the buy</th></tr></thead><tbody>{string.Concat(trades.Select(one => WorthRow(view, one, sold, made)))}</tbody></table></div>");

    static string WorthRow(WorthView view, CausedTrade one, string sold, string made)
    {
        var (stated, trade) = (one.Stated, one.Trade);
        var strategy = Formatted($"<span class=\"row-note\">{Escaped(FamilyName(one.Family) + ", " + Universes.ByCode(one.Index)!.Name)}</span>");

        return Formatted($"<tr data-worth=\"{string.Join(' ', one.Words)}\" data-worth-key=\"{Escaped(one.Bought.Key)}\" data-worth-money=\"{one.Result:0.00}\" data-worth-fund=\"{one.InTheFund:0.00}\">")
            + StockTd(trade.Ticker, view.Companies.GetValueOrDefault(trade.Ticker)).Replace("</td>", strategy + (stated.LeftOut ? AgainNote(OrderStatuses.AgainLeftOut) : string.Empty) + "</td>", StringComparison.Ordinal)
            + Formatted($"<td class=\"r num\" data-h=\"Bought\">${Figures.Price(trade.Buy)}<span class=\"row-note\">{Short(trade.Bought)}</span></td>")
            + (one.Open && !stated.Marked
                ? Formatted($"<td class=\"r\" data-h=\"{sold}\">{WorthNotRead}</td>")
                : Formatted($"<td class=\"r num\" data-h=\"{sold}\">${Figures.Price(stated.Price)}{(one.Open || trade.Ended is not { } ended ? string.Empty : Formatted($"<span class=\"row-note\">{Short(ended)}</span>"))}</td>"))
            + Formatted($"<td class=\"r num\" data-h=\"{made}\">{MoneyOfCost(stated, one.Bought.Key, "row-note")}</td>")
            + Formatted($"<td data-h=\"Known before the buy\">{WorthWhy(one)}</td></tr>");
    }

    // What was known against a trade before its buy, each on a line of its own, or nothing; whether its news was read; and for one that
    // is down with nothing known, what came after.
    static string WorthWhy(CausedTrade one) =>
        (one.Known.Count == 0 ? "Nothing" : string.Join("<br>", one.Known.Select(cause => WorthSaid(one, cause))))
        + (one.News is null or { NotRead.Count: > 0 } ? "<span class=\"row-note\">News not read</span>" : string.Empty)
        + (one.Down && one.Known.Count == 0 && WorthAfter(one) is { } after ? Formatted($"<span class=\"row-note\">{after}</span>") : string.Empty);

    static string InMoves(double moves) => Formatted($"{moves:0.0} {(Math.Round(moves, 1) == 1 ? "typical day's move" : "typical days' moves")}");

    static string WorthSaid(CausedTrade one, string cause) => cause switch
    {
        TradeCauses.Results => OrderNewsLine.Words(OrderNewsWords.ResultsDue(one.News!)),
        TradeCauses.News => OrderNewsLine.Words(OrderNewsWords.BadNews(one.News!)),
        TradeCauses.Through => Escaped(Formatted($"Opened at ${Figures.Price(one.OpenedAt!.Value)}, {InMoves(one.Under!.Value)} under {(one.OrderAt is { } waited ? Formatted($"the ${Figures.Price(waited)} its order waited at") : Formatted($"the night's close, ${Figures.Price(one.ClosedAt!.Value)}"))}")),
        TradeCauses.Fell => Escaped(Formatted($"Opened at ${Figures.Price(one.OpenedAt!.Value)} after a close of ${Figures.Price(one.ClosedAt!.Value)}, {InMoves(one.FellMore!.Value)} further down than its index's fund")),
        TradeCauses.Reward => Escaped(Formatted($"At the price paid, ${Figures.Price(one.TargetAt!.Value - one.Trade.Buy)} a share to gain against ${Figures.Price(one.Trade.Buy - one.StopAt!.Value)} to lose")),
        TradeCauses.Stop => Escaped(Formatted($"Its stop, ${Figures.Price(one.StopAt!.Value)}, stood only ${Figures.Price(one.Trade.Buy - one.StopAt!.Value)} under the price paid")),
        _ => throw new ArgumentException($"'{cause}' is known of no trade before its buy.", nameof(cause)),
    };

    static string? WorthAfter(CausedTrade one)
    {
        if (one.Cause == TradeCauses.Reported)
        {
            var on = one.Reported.First(results => results.Moved <= -TradeCauses.OnResultsMoves);

            return Escaped(Formatted($"Fell {InMoves(-on.Moved!.Value)} on its results of {Short(on.On)}"));
        }

        var (named, moved) = one.Cause == TradeCauses.Sector ? ("The " + one.Sector + " fund", one.SectorMoved) : ("Its index's fund", one.FundMoved);

        return moved is { } fund && one.Moved is { } own ? Formatted($"{Escaped(named)} moved {PaperPercent(fund)} over the same days, the stock {PaperPercent(own)}") : null;
    }
}
