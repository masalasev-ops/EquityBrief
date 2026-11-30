namespace EquityBrief.Core.Loop;

// A stock's levels plan on a session as the test of the buy and sell points reads it: each zone's top with its own stop, the
// staged sales, and the bands above with real touches.
public sealed record PlanLevels(IReadOnlyList<(double Top, double? Stop)> Zones, IReadOnlyList<double> Staged, IReadOnlyList<double> Bands);

// A combination priced on a pick's session: its words, the price a zone or the average buys at, none for the next open, the
// sessions it waits for that price, its stop, and how it sells: a target, staged levels above the buy, a trail, the dip's
// 2-session RSI, or none of them, the time limit alone, which every sale also ends at.
public sealed record PlanPrice(string Combination, double? Buy, int Window, double Stop, double? Target, IReadOnlyList<double> Staged, double? Trail, double? RsiAbove, int Cap);

// The plan the test of the buy and sell points recommends for a family on an index, priced on one pick as that test prices
// the plan on the newest session it reads: the buy at the level, or at the close for the next open, the stop placed from that
// price, and the sale read off the stock's own levels plan or the rule's own.
// see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded
public static class PlanPrices
{
    public static PlanPrice? Of(PlanCombination combination, double close, PlanLevels levels, double? average20, double typicalDay, double ruleStop, PlanSale ruleSale, int cap)
    {
        var zoneRead = PlanPoints.Zones.Contains(combination.Entry) ? PlanPoints.ZoneRead(combination, levels.Zones, close) : null;
        double? level = combination.Entry == PlanPoints.NextOpen ? null
            : combination.Entry == PlanPoints.Average ? (average20 is { } average && average > 0 ? average : null)
            : PlanPoints.DistanceOf(combination.Entry) is { } days ? (typicalDay > 0 ? close - (days * typicalDay) : null)
            : zoneRead?.Top;

        if (combination.Entry != PlanPoints.NextOpen && level is null)
        {
            return null;
        }

        var price = level ?? close;

        zoneRead ??= PlanPoints.ZoneRead(combination, levels.Zones, price);
        cap = combination.CapOf(cap);

        if (PlanPoints.StopOf(combination.Stop, price, ruleStop, zoneRead?.Stop, typicalDay) is not { } stop || !(price > stop) || cap <= 0)
        {
            return null;
        }

        var sale = combination.Exit switch
        {
            PlanPoints.RuleSale => ruleSale,
            PlanPoints.FirstBand => new PlanSale(levels.Bands.Where(edge => edge > price).Order().Cast<double?>().FirstOrDefault(), null, []),
            PlanPoints.StagedSales => new PlanSale(null, null, levels.Staged),
            _ => new PlanSale(null, null, []),
        };

        return new PlanPrice(combination.Words, level, combination.Window, stop, sale.Target, [.. sale.Staged.Where(edge => edge > price).Order()], sale.Trail, sale.RsiAbove, cap);
    }

    // The combination a recommendation names by its words, one of the grid's or one its refinement walked, a wider stop or a
    // plain distance; none where none reads so.
    public static PlanCombination? Named(string? words)
    {
        if (words is null)
        {
            return null;
        }

        // A plan held its own sessions names them after everything else.
        if (words.LastIndexOf(PlanCombination.SoldAfter, StringComparison.Ordinal) is var soldAfter and > 0)
        {
            var held = words[(soldAfter + PlanCombination.SoldAfter.Length)..];

            return held.EndsWith(" sessions", StringComparison.Ordinal)
                && int.TryParse(held[..^" sessions".Length], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var heldFor) && heldFor > 0
                && Named(words[..soldAfter]) is { Sessions: null } unheld
                && (unheld with { Sessions = heldFor }).Words == words
                    ? unheld with { Sessions = heldFor }
                    : null;
        }

        // On the operator's answers of 2026-11-27, item 2, a plan at a level with a floor names it after everything else.
        if (words.IndexOf(PlanCombination.AboveItsFloor, StringComparison.Ordinal) is var floored and > 0)
        {
            return Named(words[..floored]) is { Range: null } unfloored
                && unfloored.Entry != PlanPoints.NextOpen && unfloored.Entry != PlanPoints.FirstPullback
                && BuyRanges.Floors.OfType<double>().FirstOrDefault(floor => EquityBrief.Core.Families.RuleWording.BuyRanges.UnderItsPrice(floor) == words[(floored + PlanCombination.AboveItsFloor.Length)..]) is var stated and > 0
                    ? unfloored with { LevelFloor = stated }
                    : null;
        }

        // From the January pin move a plan buying in a range names its widths after its own words.
        if (words.IndexOf(PlanCombination.InItsRange, StringComparison.Ordinal) is var ranged and > 0)
        {
            return Named(words[..ranged]) is { } unranged
                && BuyRanges.Widths.FirstOrDefault(widths => widths.Words == words[(ranged + PlanCombination.InItsRange.Length)..]) is { Ceiling: > 0 } stated
                    ? unranged with { Range = stated }
                    : null;
        }

        if (PlanPoints.Combinations.FirstOrDefault(one => one.Words == words) is { } listed)
        {
            return listed;
        }

        var parts = words.Split(", ");

        // From the operator's order of 2026-11-14 the parts after the third name the take-profit, its multiple of the risk and, on
        // their ruling of 2026-11-15 on the shapes, how it is placed: read as the combination whose words they are.
        if (parts.Length >= 4 && Named(string.Join(", ", parts[..3])) is { } before)
        {
            return TakeProfit.Multiples
                .SelectMany(multiple => new[] { before.Taking(multiple), before.TakingAtRisk(multiple), before.TakingBeyond(multiple), before.Halving(multiple) })
                .FirstOrDefault(taking => taking.Words == words);
        }

        if (parts.Length != 3)
        {
            return null;
        }

        var (entry, window) = (parts[0], 0);
        var within = entry.LastIndexOf(" within ", StringComparison.Ordinal);

        if (within > 0 && entry.EndsWith(" sessions", StringComparison.Ordinal)
            && int.TryParse(entry[(within + " within ".Length)..^" sessions".Length], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var sessions))
        {
            (entry, window) = (entry[..within], sessions);
        }

        var read = new PlanCombination(entry, window, parts[1], parts[2]);
        var entered = entry == PlanPoints.NextOpen || entry == PlanPoints.Average || entry == PlanPoints.FirstPullback || PlanPoints.Zones.Contains(entry) || PlanPoints.DistanceOf(entry) is not null;
        var stopped = parts[1] is PlanPoints.RuleStop or PlanPoints.ZoneStop || parts[1] == PlanPoints.NearerStop || PlanPoints.TypicalDays.Concat(PlanPoints.WiderDays).Any(days => PlanPoints.NamesStop(parts[1], days));
        var named = PlanPoints.TypicalDays.Concat(PlanPoints.WiderDays).FirstOrDefault(one => PlanPoints.NamesStop(parts[1], one)) is var stopDays and > 0 ? read with { Stop = PlanPoints.TypicalStop(stopDays) } : read;

        return entered && stopped && PlanPoints.Sales.Contains(parts[2]) && read.Words == words ? named : null;
    }

    // Whether a combination is the traded plan itself, the next open at the rule's stop and sale.
    public static bool Traded(PlanCombination combination) => PlanPoints.Changes(combination) == 0;
}
