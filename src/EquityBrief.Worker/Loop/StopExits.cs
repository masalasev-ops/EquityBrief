using EquityBrief.Core.Loop;
using EquityBrief.Worker.Families;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Loop;

// The exits of one walk of a book at a setting, and the prices they sold at: its stop and any trailing price sold at as the setting
// says, at the close under it, at the next open after it or during the day, and its take-profit on a close or during the day. Its
// stop, its take-profit and its trailing price stand off the close its book chose the stock at, and its first session is the one
// after it, bought at that open. What its book sells for a reason of its own it still sells.
// see: A stop sold at during the day fills at its level or at an open under it, and a trailing price rises only from the sessions before the day
public sealed class StopExits(HeavyweightTape tape, bool half, StopSetting setting, Func<int, int, double?> beta, Func<int, bool?> rough) : DayExits(tape, half)
{
    readonly Dictionary<(int Name, int Entry), Trailing> trails = [];

    readonly HashSet<(int Name, int Entry)> calm = [];

    // Of the holdings bought on the sessions asked for, how many were read as calm on a session for want of a VIX close.
    public int ReadAsCalm(Func<int, bool> bought) => calm.Count(one => bought(one.Entry));

    public override (string? Ended, (double Stop, double? TakeProfit) Placed, bool SoldHalf) Step(int name, int entry, int session, (double Stop, double? TakeProfit) placed, bool halfSold)
    {
        var key = (name, entry);
        var (close, buy) = (Tape.Close[name][session], Tape.Close[name][entry]);

        if (setting.Trail is { } asked && !trails.ContainsKey(key) && buy > placed.Stop)
        {
            trails[key] = new Trailing(asked, buy, buy - placed.Stop, new TrailReadings(at => TypicalOn(name, at), rough, beta(name, entry)));
        }

        var trailing = trails.GetValueOrDefault(key);
        var floor = Math.Max(placed.Stop, trailing?.On(session) ?? double.NegativeInfinity);
        var prices = PricesOn(name, session);
        var (open, high, low) = prices ?? (close, close, close);

        trailing?.After(high, close);

        if (trailing?.ReadAsCalm == true)
        {
            calm.Add(key);
        }

        var day = setting.Selling == StopSelling.DuringTheDay && prices is not null;
        double? aim = Half && halfSold ? null : placed.TakeProfit;

        if (day && open <= floor)
        {
            return Stopped(open, during: true);
        }

        var reached = low <= floor;

        if (setting.TakeProfitDuringTheDay && prices is not null && aim is { } price && (open >= price || high >= price))
        {
            if (open < price && reached)
            {
                MetBoth(key);

                return day ? Stopped(floor, during: true) : AtTheClose();
            }

            var taken = TakesProfit(key, session, Math.Max(open, price), placed, buy);

            // Half sold at an open over the take-profit, and the rest at its stop where the day then fell to it: the holding ends that
            // session, its half already kept at the price it sold at.
            return day && reached && taken.SoldHalf ? Stopped(floor, during: true) : taken;
        }

        if (day && reached)
        {
            return Stopped(floor, during: true);
        }

        if (Half && !halfSold && aim is { } taking && close >= taking && close >= floor)
        {
            HalvedAtTheClose(key, session, close);

            return (null, (buy, null), true);
        }

        if (close < floor)
        {
            return AtTheClose();
        }

        return aim is { } full && close >= full ? (TakeProfit.TookProfit, placed, false) : (null, placed, false);

        (string?, (double, double?), bool) Stopped(double sold, bool during)
        {
            Sold(key, session, sold, during);

            return (TakeProfit.UnderItsStop, placed, false);
        }

        // A stop a close decides sells at that close, as the book reads it, or at the next open where the setting says so; under the
        // tape's last close, with no open after it yet, the holding is read at that close as one still held is.
        (string?, (double, double?), bool) AtTheClose() =>
            setting.Selling == StopSelling.NextOpen && OpenAfter(name, session) is { } next ? Stopped(next, during: false) : (TakeProfit.UnderItsStop, placed, false);
    }

    // The typical daily move a stock's session closed on, at the tape's prices; none where it holds no bar for it.
    double TypicalOn(int name, int session) =>
        session >= 0 && Tape.Series is { } laid && laid[name].Value is { } series && Array.BinarySearch(series.SessionAt, session) is >= 0 and var at && series.Bars[at].Close > 0m
            ? series.Atr[at] * Tape.Close[name][session] / Core.Prices.Statistic.FromPrice(series.Bars[at].Close)
            : double.NaN;

    // The next open after a session at the tape's prices; none where none is held.
    double? OpenAfter(int name, int session) => FillOver(name, session) is { } over ? over * Tape.Close[name][session] : null;
}
