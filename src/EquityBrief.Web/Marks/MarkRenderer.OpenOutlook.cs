using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Web.Marks;

// Accounts' card of where every open trade stands: each drawn between its stop and its take-profit with where it was bought and
// its price now, grouped by strategy, over what the open trades come to at their stops, as their stored odds point to and at
// their take-profits, the three always together and in that order. Each trade is the one the open trades beneath draw.
// see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
public sealed partial class MarkRenderer
{
    public const string AtStopsHeading = "If every open trade sold at its stop";

    public const string LikelyHeading = "Likely, from each strategy's own record";

    public const string AtTakeProfitsHeading = "If every open trade reached its take-profit";

    public const string OutlookFoot = "The likely figure adds up what each trade's stored odds point to: what its strategy's past cases most like it made on average after costs, by how often they reached the take-profit, the stop or the time limit, and never outside that trade's own two ends. Those odds are the strategy's record over every stock it bought, not this stock's chance.";

    sealed record Standing(PaperStatementRow Row, StatementTrade Trade, PaperBoughtView? Drawn, TradeEnds Ends)
    {
        public string Near => Drawn?.Open?.Near ?? HeavyweightStandings.NotRead;
    }

    public static string OpenOutlookTitle(PaperPageView page) =>
        page.Statement.Sum(row => row.Statement.OpenCount) switch
        {
            0 => "No trade is open tonight",
            1 => "Where the one open trade stands tonight",
            var open => FormattableString.Invariant($"Where the <span data-count-of=\"ot-lines\" data-count=\"{open}\">{open:#,0} open trades</span> stand tonight"),
        };

    public static string OpenOutlook(PaperPageView page)
    {
        Standing[] trades =
        [
            .. page.Statement.SelectMany(row => row.Statement.Trades.Where(trade => trade.Open).Select(trade =>
            {
                var drawn = DrawnOf(page, row, trade) is { } found ? Stated(page, found) : null;
                var (mean, cases) = page.Odds.GetValueOrDefault((row.Family, trade.Trade.ListedOn, trade.Trade.Ticker));

                return new Standing(row, trade, drawn, OpenTradeEnds.Of(trade, drawn?.Stop, drawn?.Target, mean, cases));
            })),
        ];

        if (trades.Length == 0)
        {
            return "<p class=\"degraded\" data-outlook=\"none\">No rule's account holds a trade tonight.</p>";
        }

        var html = new StringBuilder("<p class=\"card-summary\">Every open trade in the rules' accounts, drawn between its stop, where it sells for a loss, and its take-profit, where it sells for a gain. The three figures are what the open trades would come to in each case. None is a forecast for any one stock.</p>");
        var atStops = trades.Sum(one => one.Ends.AtStop);

        html.Append(FormattableString.Invariant($"<div data-choices data-outlook=\"{trades.Length}\"{Sums(trades)}><div class=\"ot-three\">"));
        html.Append(Tile(AtStopsHeading, atStops, (atStops <= 0m ? "the most the open trades can lose under their plans" : "the least the open trades come to under their plans") + ", before any gap past a stop" + Priceless(trades, one => one.Ends.HoldsStop, "stop price")));
        html.Append(Tile(LikelyHeading, trades.Sum(one => one.Ends.Likely), Covered(trades)));
        html.Append(Tile(AtTakeProfitsHeading, trades.Sum(one => one.Ends.AtTakeProfit), "the most they can make under their plans" + Priceless(trades, one => one.Ends.HoldsTakeProfit, "take-profit price")));
        html.Append("</div>");

        var read = trades.Count(one => one.Near != HeavyweightStandings.NotRead);

        html.Append("<p class=\"ot-counts\">");
        html.Append(Near("near-target", trades.Count(one => one.Near == PaperAccount.NearTarget), "near their take-profit"));
        html.Append(Near("steady", trades.Count(one => one.Near == PaperAccount.OnTrack), "on track"));
        html.Append(Near("near-stop", trades.Count(one => one.Near == PaperAccount.NearStop), "near their stop"));
        html.Append(read == trades.Length ? string.Empty : FormattableString.Invariant($"<span>{trades.Length - read:#,0} with no price read tonight</span> "));
        html.Append("<span class=\"soft\">\"Near\" is within one typical day's move.</span></p>");

        var families = LoopDecisions.LoopFamilies.Concat(trades.Select(one => one.Row.Family)).Distinct(StringComparer.Ordinal).ToArray();

        html.Append("<div class=\"rule-links on-chips\" role=\"group\" aria-label=\"The strategies shown\">");
        html.Append(ChangeChoice(string.Empty, "Every strategy", trades.Length));
        html.Append(string.Concat(families.Select(family => (Family: family, Open: trades.Count(one => one.Row.Family == family))).Where(one => one.Open > 0).Select(one => ChangeChoice(one.Family, FamilyName(one.Family), one.Open))));
        html.Append("</div>");

        foreach (var family in families)
        {
            Standing[] held = [.. trades.Where(one => one.Row.Family == family).OrderByDescending(one => one.Trade.Trade.Bought).ThenBy(one => one.Trade.Trade.Ticker, StringComparer.Ordinal)];

            html.Append(FormattableString.Invariant($"<section class=\"ot-group\" data-nc-of=\"{Escaped(family)}\"{(held.Length == 0 ? string.Empty : Sums(held))}><div class=\"ot-head\"><h3>{FamilyMark(family)}</h3> "));

            if (held.Length == 0)
            {
                html.Append("<small>No open trades</small></div></section>");

                continue;
            }

            var odds = held.Count(one => one.Ends.HoldsOdds);
            var likely = odds == 0 ? "at their price now" : odds == held.Length ? "likely" : FormattableString.Invariant($"likely, {odds} of {held.Length} by their odds");

            html.Append(FormattableString.Invariant($"<small data-count-of=\"ot-{Escaped(family)}\" data-count=\"{held.Length}\">{held.Length:#,0} open</small> <small>at their stops <b>{SignedMoney(held.Sum(one => one.Ends.AtStop))}</b></small> <small>{likely} <b>{SignedMoney(held.Sum(one => one.Ends.Likely))}</b></small> <small>at their take-profits <b>{SignedMoney(held.Sum(one => one.Ends.AtTakeProfit))}</b></small></div>"));
            html.Append(string.Concat(held.Select(one => StandingLine(one, page.Reshuffles.TryGetValue(family, out var next) ? next : null))));
            html.Append("</section>");
        }

        html.Append("</div><p class=\"ot-legend\"><span><i class=\"ot-buy\"></i>where it was bought</span> <span><i class=\"ot-now\"></i>its price now</span>");
        html.Append(trades.Any(one => one.Drawn is { Trails: true }) ? " <span>A rising stop is named \"give-up price\" and moves only up.</span>" : string.Empty);

        return html.Append("</p><p class=\"card-note\">" + Escaped(OutlookFoot) + "</p>").ToString();
    }

    static string Sums(IReadOnlyList<Standing> trades) =>
        FormattableString.Invariant($" data-at-stop=\"{trades.Sum(one => one.Ends.AtStop):0.00}\" data-likely=\"{trades.Sum(one => one.Ends.Likely):0.00}\" data-at-take-profit=\"{trades.Sum(one => one.Ends.AtTakeProfit):0.00}\"");

    static string Tile(string heading, decimal money, string beneath) =>
        $"<div><span>{Escaped(heading)}</span><b>{SignedMoney(money)}</b><small>{Escaped(beneath)}</small></div>";

    static string Near(string kind, int count, string words) =>
        FormattableString.Invariant($"<span data-near=\"{kind}\" data-count=\"{count}\"><i class=\"ot-{kind}\"></i>{count:#,0} {words}</span> ");

    // How many trades the likely figure covers, and the strategies holding the rest, each of which counts at its price now.
    static string Covered(IReadOnlyList<Standing> trades)
    {
        Standing[] without = [.. trades.Where(one => !one.Ends.HoldsOdds)];

        return without.Length == 0
            ? trades.Count == 1 ? "covers the one open trade" : FormattableString.Invariant($"covers all {trades.Count:#,0} trades")
            : FormattableString.Invariant($"covers {trades.Count - without.Length:#,0} of {trades.Count:#,0} trades; the {without.Length:#,0} held by {Joined([.. without.Select(one => FamilyName(one.Row.Family)).Distinct(StringComparer.Ordinal)])} {(without.Length == 1 ? "keeps no odds and counts at its price now" : "keep no odds and count at their price now")}");
    }

    // The trades holding no price for a case, each counted at its price now; nothing where every one holds one.
    static string Priceless(IReadOnlyList<Standing> trades, Func<Standing, bool> holds, string what)
    {
        string[] without = [.. trades.Where(one => !holds(one)).Select(one => one.Trade.Trade.Ticker)];

        return without.Length == 0 ? string.Empty
            : "; " + Joined(without) + (without.Length == 1 ? $" has no {what} and counts at its price now" : $" have no {what} and count at their price now");
    }

    static string StandingLine(Standing one, DateOnly? reshuffle)
    {
        var (trade, drawn) = (one.Trade, one.Drawn);
        var own = trade.Trade;
        var status = drawn?.Status;
        var stopSaid = drawn is { Trails: true } ? "give-up price" : "stop";
        var days = drawn?.Open?.Held is not { } held ? null : drawn.Cap is { } cap ? FormattableString.Invariant($"day {held} of {cap}") : FormattableString.Invariant($"held {held} {(held == 1 ? "day" : "days")}");
        var beneath = string.Join(" \u00b7 ", new[] { drawn?.Company, FormattableString.Invariant($"{trade.Shares:#,0} {(trade.Shares == 1 ? "share" : "shares")}"), days }.OfType<string>().Where(part => part.Length > 0));
        var tag = one.Near == PaperAccount.NearStop ? "near-stop" : one.Near == PaperAccount.NearTarget ? "near-target" : null;
        var tagged = drawn?.Stop is { } at && trade.Marked && trade.Price < at ? $"under its {stopSaid}" : tag == "near-stop" ? $"near its {stopSaid}" : drawn?.Target is { } to && trade.Price >= to ? "past its take-profit" : "near its take-profit";
        var hover = string.Join(", ", new[]
        {
            drawn?.Stop is { } stopAt ? $"{stopSaid} {DollarsOf(stopAt)}" : null,
            drawn?.Target is { } takeAt ? $"take-profit {DollarsOf(takeAt)}" : null,
            $"bought {ShortDay(own.Bought)} at {DollarsOf(own.Buy)}",
            trade.Marked ? $"now {DollarsOf(trade.Price)}" : null,
            days,
            trade.Version is { } version ? version == PaperBooks.BeforeRegistration ? version : version.ToLowerInvariant() : null,
        }.OfType<string>());
        var made = trade.Marked
            ? SignedMoney(trade.Result) + $"<small>{(trade.Fraction is { } share ? PaperPercent(share) + " so far" : string.Empty)}{(reshuffle is { } next ? " \u00b7 reshuffle " + ShortDay(next) : string.Empty)}</small>"
            : $"{Money(trade.Cost)}<small>cost, its price not read</small>";

        return FormattableString.Invariant($"<div class=\"ot-line\" data-row-of=\"ot-lines ot-{Escaped(one.Row.Family)}\" data-ticker=\"{Escaped(own.Ticker)}\" data-family=\"{Escaped(one.Row.Family)}\" data-listed=\"{own.ListedOn:yyyy-MM-dd}\" data-result=\"{trade.Result:0.00}\"{Sums([one])}{App.SinglePageApp.StateMarks(status is { Kind: OrderStatus.NotRecorded } ? OrderStatus.NotRecorded : OrderStatus.Bought, status)} title=\"{Escaped(own.Ticker + ": " + hover)}\"><span class=\"ot-stock\"><a class=\"name-link\" href=\"#/chart/{Uri.EscapeDataString(own.Ticker)}\">{Escaped(own.Ticker)}</a>{(tag is null ? string.Empty : $" <span class=\"pb-standing {tag}\">{tagged}</span>")}<small>{Escaped(beneath)}</small></span>{Track(trade, drawn, stopSaid)}<span class=\"ot-figure\">{made}</span></div>");
    }

    static string DollarsOf(decimal price) => "$" + Figures.Price(price);

    // A trade's way from its stop on the left to its take-profit on the right, with where it was bought and its price now on it.
    // One with no take-profit price, or no stop, has that end drawn a quarter of the way again past its price and its buy.
    static string Track(StatementTrade trade, PaperBoughtView? drawn, string stopSaid)
    {
        var (buy, now) = (trade.Trade.Buy, trade.Marked ? trade.Price : trade.Trade.Buy);
        var (low, high) = (Math.Min(buy, now), Math.Max(buy, now));
        var from = drawn?.Stop ?? low - (Math.Max((drawn?.Target ?? high) - low, low / 20m) / 4m);
        var to = drawn?.Target ?? high + (Math.Max(high - from, high / 20m) / 4m);

        string At(decimal price) => ((OpenTradeEnds.Along(price, from, to) ?? 0) * 100).ToString("0.#", Invariant);

        var along = OpenTradeEnds.Along(buy, from, to) ?? 0;
        var side = along < 0.2 ? " at-left" : along > 0.8 ? " at-right" : string.Empty;
        var left = drawn?.Stop is { } stop ? $"{stopSaid} <b class=\"loss\"{App.SinglePageApp.FactMark(App.SinglePageApp.StopFact)}>{DollarsOf(stop)}</b>" : "no stop price";
        var right = drawn?.Target is { } take ? $"take-profit <b class=\"gain\"{App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact)}>{DollarsOf(take)}</b>" : "no take-profit price";

        return $"<span class=\"ot-track\"><span class=\"ot-end\">{left}</span><span class=\"ot-end far\">{right}</span><span class=\"ot-rail\"></span><i class=\"ot-buy\" style=\"left:{At(buy)}%\"></i>{(trade.Marked ? $"<i class=\"ot-now\" style=\"left:{At(now)}%\"></i>" : string.Empty)}<span class=\"ot-bought{side}\" style=\"left:{At(buy)}%\">bought {ShortDay(trade.Trade.Bought)}</span></span>";
    }
}
