using EquityBrief.Core.Prices;
using EquityBrief.Core.Sweep;

namespace EquityBrief.Core.History;

// The stored prices the long history does not read as they stand, each found false by hand beside the price the stock traded at, the
// provider's own actions, the price the index's fund held it at and its company's filings: a day whose adjusted step its traded price
// never made, a day its stored prices change scale on, a dividend or a company given to its holders and never taken off, and days that
// are another security's. No stored bar is changed. Each is put right as it is read, and one the provider has put right since is read
// as it stands.
// see: A stored price found false is put right as the long history reads it from a list by hand, and no stored bar is changed
public static partial class LongPriceFaults
{
    // How near a day's stored step stands to its right one for the day to be read as it stands.
    public const decimal Near = 0.002m;

    // What a holder of one share at the close before held at the day's close, over the day's close, both as the store's traded prices
    // stand: one where the day gave nothing, and the dollars paid over the day's close beside it.
    public sealed record RightStep(string Ticker, DateOnly Day, decimal Held, string Why, decimal Paid = 0m)
    {
        public decimal Of(decimal traded) => Held + (Paid / traded);
    }

    // Days that are another security's, from and to a session or open at an end, and the code that holds the stock's own prices on them,
    // none where the store holds none; where only the days without a trade are another's, or those traded under or over a price, those
    // alone.
    public sealed record AnothersDays(string Ticker, DateOnly? From, DateOnly? To, string? Own, string Why, bool Untraded = false, decimal? Under = null, decimal? Over = null)
    {
        public bool Within(DateOnly session) => (From is not { } from || session >= from) && (To is not { } to || session <= to);

        public bool Holds(SweepBar bar) =>
            Within(bar.Session) && (!Untraded || bar.Volume == 0) && (Under is not { } under || bar.RawClose < under) && (Over is not { } over || bar.RawClose > over);
    }

    // A code that passed to another company while an index held it: the last session of the first.
    public sealed record PassedOn(string Ticker, DateOnly Last, string Why);

    // The codes a code's own prices are read from on another's days.
    public static IReadOnlyList<string> OwnOf(string ticker) =>
        [.. Others.Where(one => one.Ticker == ticker && one.Own is not null).Select(one => one.Own!).Distinct(StringComparer.Ordinal)];

    // A code's prices with each fault put right: another's days left out, its own put there where another code holds them, on the scale
    // the code's next own day stands at; then every price before a false step moved by what the step was wrong by.
    public static SweepBar[] Mended(string ticker, IReadOnlyList<SweepBar> bars, Func<string, IReadOnlyList<SweepBar>> held)
    {
        SweepBar[] read = [.. bars];

        foreach (var one in Others.Where(one => one.Ticker == ticker))
        {
            var left = read.Where(bar => !one.Holds(bar)).ToArray();
            SweepBar[] own = one.Own is { } code ? [.. held(code).Where(bar => one.Within(bar.Session) && bar.Close > 0 && bar.RawClose > 0)] : [];
            var next = own.Length == 0 ? default : left.FirstOrDefault(bar => bar.Session > own[^1].Session && bar.Close > 0 && bar.RawClose > 0);

            if (own.Length > 0 && next.Close > 0)
            {
                var scale = next.Close / next.RawClose / (own[^1].Close / own[^1].RawClose);

                own = [.. own.Select(bar => Scaled(bar, scale))];
            }

            read = [.. left.Concat(own).OrderBy(bar => bar.Session)];
        }

        return Stepped(ticker, read);
    }

    // Every price before a false step moved by what the step was wrong by, a step that reads right left alone, so a code whose days before
    // a step come from another code is read again once the two are joined.
    public static SweepBar[] Stepped(string ticker, IReadOnlyList<SweepBar> bars)
    {
        SweepBar[] read = [.. bars];

        foreach (var step in Steps.Where(step => step.Ticker == ticker).OrderBy(step => step.Day))
        {
            var at = Array.FindIndex(read, bar => bar.Session == step.Day);

            if (at < 1 || !(read[at].Close > 0) || !(read[at].RawClose > 0) || !(read[at - 1].Close > 0) || !(read[at - 1].RawClose > 0))
            {
                continue;
            }

            var wrong = read[at].Close / read[at - 1].Close / (read[at].RawClose / read[at - 1].RawClose) / step.Of(read[at].RawClose);

            if (Math.Abs(wrong - 1m) <= Near)
            {
                continue;
            }

            for (var before = 0; before < at; before++)
            {
                read[before] = Scaled(read[before], wrong);
            }
        }

        return read;
    }

    static SweepBar Scaled(SweepBar bar, decimal by) => bar with
    {
        Open = PriceForm.Round(bar.Open * by, Statistic.Places),
        High = PriceForm.Round(bar.High * by, Statistic.Places),
        Low = PriceForm.Round(bar.Low * by, Statistic.Places),
        Close = PriceForm.Round(bar.Close * by, Statistic.Places),
    };

    static DateOnly Day(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
