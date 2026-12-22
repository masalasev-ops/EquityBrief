using System.Security.Cryptography;
using System.Text;
using EquityBrief.Core.Prices;
using EquityBrief.Worker.Sweep;

namespace EquityBrief.Worker.Verdicts;

// Each stock's opens, highs and lows as they traded, summed a month at a time, so one that was restated moves every line that
// read it. The store holds them scaled back for each dividend and split paid since and rounded to four places, and a dividend
// scales and rounds a stock's whole history again, so a price comes back as it traded to within that rounding and not to its last
// digit. Each month therefore keeps the size of its own rounding beside its sum, and two readings are alike where no month's sums
// lie further apart than their roundings reach. Each price is weighed by its session and its kind, so a high moved up and a low
// moved down by the same amount do not cancel. The closes are not here: they are stored as they traded and compared whole.
// see: A sums line's opens, highs and lows are compared a month at a time to within the rounding a dividend leaves
public static class VerdictPrices
{
    const string Digits = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    // The characters a month takes: three for its sum's place on a ring of 128 dollars, one for its rounding's size.
    const int Width = 4;

    const int Ring = 1 << 18;

    const double Step = 1.0 / 2048;

    // How many times the two roundings together a month's sums may lie apart and still be the same prices.
    public const double Reach = 6;

    // The typical size of one rounding at four places, and how many a price or a close has been through at most: as stored, as the
    // pulled years are joined to the store's own, and as the long history is joined to both.
    static readonly double Rounding = 0.0001 / Math.Sqrt(12);

    const int Roundings = 3;

    // The rounding's size is kept in steps of a third of a doubling from its smallest, rounded up.
    const double Smallest = Step / 4;

    const double Steps = 3;

    public static string Months(IEnumerable<SweepName> names, DateOnly to)
    {
        var text = new StringBuilder();

        foreach (var name in names)
        {
            var (month, sum, spread) = (0, 0.0, 0.0);

            foreach (var bar in name.Bars)
            {
                if (bar.Session > to)
                {
                    break;
                }

                var held = (bar.Session.Year * 12) + bar.Session.Month;

                if (held != month)
                {
                    Close(text, month, sum, spread);
                    (month, sum, spread) = (held, 0, 0);
                }

                var scale = bar.RawClose == 0m || bar.Close == 0m ? 1 : Statistic.FromPrice(bar.RawClose) / Statistic.FromPrice(bar.Close);
                var (open, high, low) = (Weight(bar.Session, 0), Weight(bar.Session, 1), Weight(bar.Session, 2));
                var together = open + high + low;

                sum += scale * ((open * Statistic.FromPrice(bar.Open)) + (high * Statistic.FromPrice(bar.High)) + (low * Statistic.FromPrice(bar.Low)));
                spread += scale * scale * Roundings * ((open * open) + (high * high) + (low * low) + (together * together));
            }

            Close(text, month, sum, spread);
        }

        return text.ToString();
    }

    // Whether two readings of the same months hold the same prices to within the rounding each was read through.
    public static bool Alike(string before, string now)
    {
        if (before.Length != now.Length)
        {
            return false;
        }

        for (var at = 0; at + Width <= before.Length; at += Width)
        {
            var apart = Math.Abs(Place(before, at) - Place(now, at));
            var (was, held) = (Size(before[at + Width - 1]), Size(now[at + Width - 1]));

            if (Math.Min(apart, Ring - apart) * Step > Reach * Math.Sqrt((was * was) + (held * held)))
            {
                return false;
            }
        }

        return true;
    }

    // Every stock's volumes through a session, which the levels a plan buys and sells at are read from.
    public static string Volumes(IEnumerable<SweepName> names, DateOnly to)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bar = stackalloc byte[12];

        foreach (var name in names)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(name.Ticker + "\n"));

            foreach (var one in name.Bars)
            {
                if (one.Session > to)
                {
                    break;
                }

                BitConverter.TryWriteBytes(bar, one.Session.DayNumber);
                BitConverter.TryWriteBytes(bar[4..], one.Volume);
                hash.AppendData(bar);
            }
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    // A weight between 1 and 1.5, a different one for each price of a session and spread evenly over the sessions.
    static double Weight(DateOnly session, int kind)
    {
        var turns = ((3L * session.DayNumber) + kind) * 0.6180339887498949;

        return 1 + ((turns - Math.Floor(turns)) / 2);
    }

    static void Close(StringBuilder text, int month, double sum, double spread)
    {
        if (month == 0)
        {
            return;
        }

        var place = (int)(((long)Math.Round(sum / Step) % Ring + Ring) % Ring);
        var rounding = Math.Sqrt((Rounding * Rounding * spread) + (Step * Step / 12));

        text.Append(Digits[place >> 12]).Append(Digits[(place >> 6) & 63]).Append(Digits[place & 63]);
        text.Append(Digits[Math.Clamp((int)Math.Ceiling(Steps * Math.Log2(rounding / Smallest)), 0, Digits.Length - 1)]);
    }

    static int Place(string text, int at) => (Digits.IndexOf(text[at]) << 12) | (Digits.IndexOf(text[at + 1]) << 6) | Digits.IndexOf(text[at + 2]);

    static double Size(char size) => Smallest * Math.Pow(2, Digits.IndexOf(size) / Steps);
}
