using EquityBrief.Core.Sweep;

namespace EquityBrief.Core.History;

// From the operator's order of 2026-11-29 every wild close settled from the store alone, asking no source: kept where the
// close lies within its session's high and low and its volume is at least half its average over the 50 sessions before it,
// and marked unreliable otherwise; a close a source already confirmed or replaced stays as that source settled it.
// see: Every wild close is settled from the store alone, kept within its session's range on half its 50-day volume and marked otherwise
public static class StoreSettling
{
    public const int AverageSessions = 50;

    public const double VolumeShare = 0.5;

    public const string Kept = "kept by the store: within its high and low on half its 50-day volume or more";

    public const string OutsideRange = "marked: outside its session's high and low";

    public const string ThinVolume = "marked: under half its 50-day volume";

    // How the store settles the close at a place in a code's series.
    public static string Judge(IReadOnlyList<SweepBar> series, int at)
    {
        var bar = series[at];

        if (bar.Close < bar.Low || bar.Close > bar.High)
        {
            return OutsideRange;
        }

        var from = Math.Max(0, at - AverageSessions);
        var before = series.Skip(from).Take(at - from).ToArray();

        return before.Length > 0 && bar.Volume >= VolumeShare * before.Average(one => one.Volume) ? Kept : ThinVolume;
    }

    // Whether a source settled a wild close: one agreed with it, or it was replaced from one.
    public static bool BySource(string outcome) =>
        (outcome.StartsWith("kept: ", StringComparison.Ordinal) && outcome.EndsWith(" agrees", StringComparison.Ordinal))
        || outcome.StartsWith("replaced from ", StringComparison.Ordinal);
}
