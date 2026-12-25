using EquityBrief.Core.Cards;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Paper;

// One session of a stock on its plan's own shares, its open and its close as they traded.
public readonly record struct TradedSession(DateOnly Session, double Open, double Close);

// What a filled plan trade has sold of itself by a night while it holds the rest, sold where its walk sells it: each part at
// the open after the close that reached its price; how much of the whole the night's close sells at the next open; the price
// the rest takes profit at next; and the stop the rest stands at once a part has moved it up to the buy, none where none has.
// The walk keeps only the one price the whole came to, so the parts are read here, held to that price by a check.
// see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
public sealed record PlanParts(IReadOnlyList<PartSale> Sold, decimal Firing, decimal? Next, decimal? Stands)
{
    public static PlanParts None { get; } = new([], 0m, null, null);

    // How much of the whole it still holds.
    public decimal Held => Sold.Count > 0 ? 1m - Sold[^1].Sold : 1m;

    public static PlanParts Of(PlannedTradeRow row, IReadOnlyList<TradedSession> sessions, DateOnly asOf) =>
        row is { FilledOn: { } filled, Fill: { } paid } ? Of(row.Order, filled, paid, row.EndedOn, sessions, asOf) : None;

    // The same of an order filled on a session at a price, sold on the session given or held still where none is.
    public static PlanParts Of(PlanOrder order, DateOnly filled, decimal paid, DateOnly? endedOn, IReadOnlyList<TradedSession> sessions, DateOnly asOf)
    {
        var fill = Statistic.FromPrice(paid);

        if (PlanPoints.StopOf(order.Stop, fill, order.RuleStop, order.ZoneStop, order.TypicalDay) is not { } stop || !(fill > stop))
        {
            return None;
        }

        var sale = order.SaleFrom(fill, stop);
        var levels = sale.Staged.Where(level => level > fill).Order().ToArray();
        var equal = sale.Parts.Order().ToArray();

        if (sale.HalfAt is null && levels.Length == 0 && equal.Length == 0)
        {
            return None;
        }

        TradedSession[] walked = [.. sessions.Where(one => one.Session >= filled && one.Session <= asOf).OrderBy(one => one.Session)];
        var sold = new List<PartSale>();
        var (held, firing, halfAt, standing, highest, level, part) = (1m, 0m, sale.HalfAt, stop, fill, 0, 0);
        double? next = null;

        bool Counts(DateOnly session) => order.TakeProfitAddedOn is not { } added || session > added;

        double? Ahead() => new double?[] { halfAt, level < levels.Length ? levels[level] : null, part < equal.Length ? equal[part] : null, sale.Target is { } whole && whole > fill ? whole : null }.Min();

        for (var at = 0; at < walked.Length; at++)
        {
            var (session, _, close) = walked[at];
            TradedSession? after = at + 1 < walked.Length ? walked[at + 1] : null;
            var floor = sale.Trail is { } distance ? Math.Max(standing, highest - distance) : standing;

            next = Ahead();
            highest = Math.Max(highest, close);

            // A close that sells all that is left sells no part apart from it.
            if ((endedOn is { } ended && after is { } open && open.Session >= ended)
                || close < standing
                || (equal.Length > 0 && close >= equal[^1])
                || (sale.Target is { } target && close >= target && (Counts(session) || target == order.Target))
                || (sale.Trail is not null && at > 0 && close < floor)
                || at + 1 >= order.Cap)
            {
                break;
            }

            var (taken, halving, raises) = (0m, false, false);

            if (halfAt is { } half && close >= half && Counts(session))
            {
                (taken, halfAt, halving, raises) = (held / 2m, null, true, true);
            }

            while (level < levels.Length && close >= levels[level])
            {
                if (sale.KeepLast && halving && level == levels.Length - 1)
                {
                    level = levels.Length;

                    break;
                }

                taken += Math.Min(1m / (levels.Length + 1), held - taken);
                level++;
            }

            while (part < equal.Length && close >= equal[part])
            {
                (taken, part, raises) = (taken + Math.Min(1m / equal.Length, held - taken), part + 1, true);
            }

            standing = raises ? Math.Max(standing, fill) : standing;

            if (taken > 0m && after is null)
            {
                firing = taken;
            }
            else if (taken > 0m && after is { Open: > 0 } opened)
            {
                held -= taken;
                sold.Add(new PartSale(opened.Session, Statistic.ToPrice(opened.Open), 1m - held, raises));
                next = Ahead();
            }
        }

        return sold.Count == 0 && firing == 0m
            ? None
            : new PlanParts(sold, firing, next is { } price ? Statistic.ToPrice(price) : null, standing > stop ? Statistic.ToPrice(standing) : null);
    }
}
