using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// What one open trade comes to in three cases, in its account's dollars: sold at its stop, as its stored odds point to, and sold
// at its take-profit. A case it holds no price or no odds for counts what it has made at its price now, and says so.
// see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
public sealed record TradeEnds(decimal AtStop, decimal Likely, decimal AtTakeProfit, bool HoldsStop, bool HoldsOdds, bool HoldsTakeProfit);

public static class OpenTradeEnds
{
    // What a trade's account would have made of it once the shares it still holds sold at a price, as the account sells them: what
    // its sold parts and its dividends paid in, and the rest at that price less the sale's half of the round trip, less what it cost.
    public static decimal At(StatementTrade trade, decimal price) =>
        PartSales.PaidFor(trade.Trade, trade.Left, price) + trade.Paid + trade.Dividends - trade.Cost;

    // The dollars a trade put at risk when it was bought: its shares by the distance from its buy to the stop it was bought with;
    // none where it was bought with no stop under its buy.
    public static decimal? Risked(StatementTrade trade)
    {
        var sold = trade.Trade.AsSold();

        return (sold.FirstStop ?? sold.Stop) is { } first && first < trade.Trade.Buy ? trade.Shares * (trade.Trade.Buy - first) : null;
    }

    // The three, off the stop and the take-profit the trade stands at tonight and the odds stored on the night that picked it.
    // Its likely result is the mean the past cases like it made per $1 risked after costs, by the dollars it risked, and never
    // outside what it would come to at its stop and at its take-profit tonight.
    public static TradeEnds Of(StatementTrade trade, decimal? stop, decimal? takeProfit, double? mean, int cases)
    {
        decimal? atStop = stop is { } under ? At(trade, under) : null;
        decimal? atTake = takeProfit is { } over ? At(trade, over) : null;
        decimal? likely = mean is { } made && cases >= PlanOdds.Fewest && Risked(trade) is { } risked ? Statistic.ToPrice(made * Statistic.FromPrice(risked)) : null;

        if (likely is { } one)
        {
            likely = Math.Max(Math.Min(one, atTake ?? one), atStop ?? one);
        }

        return new TradeEnds(atStop ?? trade.Result, likely ?? trade.Result, atTake ?? trade.Result, atStop is not null, likely is not null, atTake is not null);
    }

    // How far along the way from its stop to its take-profit a price stands, from 0 to 1 and never outside them; none where the two
    // leave no way between them.
    public static decimal? Along(decimal price, decimal from, decimal to) =>
        to > from ? Math.Clamp((price - from) / (to - from), 0m, 1m) : null;
}
