using EquityBrief.Core.Cards;
using EquityBrief.Core.Prices;

namespace EquityBrief.Worker.Verdicts;

// How the trades one half of a rule's record counts were held: the session the first of them was bought on, how many the figures
// are over, the median of the sessions each was held, the sessions by which three in four had ended, the median of the lowest close
// each was held through, and the share that sold at their take-profit, none where none of them names one. A lowest close is a share
// of the way from the buy to the stop, a book's a per cent of its buy, and nought for a trade that never closed under its buy.
// see: A card draws its rule's record through the one piece its rule's page reads
public sealed record VerdictHeld(DateOnly? FirstBought, int Trades, int? MedianSessions, int? EndedWithin, double? WorstClose, double? ReachedTarget)
{
    public static VerdictHeld Of(VerdictHalf half)
    {
        VerdictPick[] counted = [.. half.Picks.Where(pick => pick is { Edge: not null, Result: not null, Bought: not null })];
        var held = new List<RecordTrade>();

        foreach (var pick in counted)
        {
            if (pick is not { Bought: { } from, Sold: { } sold, Buy: { } buy, Result: { } result } || buy <= 0m)
            {
                continue;
            }

            var book = pick.BookHoldings is not null;
            var risk = book ? buy : buy - (pick.Stop ?? buy);

            if (risk <= 0m)
            {
                continue;
            }

            var (sessions, lowest) = (0, buy);

            for (var day = from; day <= sold; day = day.AddDays(1))
            {
                if (half.Closes.TryGetValue((pick.Ticker, day), out var close))
                {
                    sessions += day > from ? 1 : 0;
                    lowest = day < sold && close < lowest ? close : lowest;
                }
            }

            var scale = book ? 100 : 1;

            held.Add(new RecordTrade(result * scale, Math.Max(1, sessions), Statistic.FromPrice(lowest - buy) / Statistic.FromPrice(risk) * scale, pick.AtItsTarget));
        }

        var figures = RuleRecordFigures.Of(held);
        RecordTrade[] aimed = [.. held.Where(trade => trade.Won is not null)];

        return new VerdictHeld(
            counted.Length > 0 ? counted.Min(pick => pick.Bought!.Value) : null,
            figures.Trades,
            figures.MedianSessions,
            RuleRecordFigures.HeldBy(figures.EndedBy, CardSettings.DefaultHeldShare),
            figures.WorstClose,
            aimed.Length > 0 ? 1.0 * aimed.Count(trade => trade.Won is true) / held.Count : null);
    }
}
