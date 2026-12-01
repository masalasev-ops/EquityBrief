using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Reading;

// Reached today's rows, Home's line under the night's summary and Paper trading's mark of a buy not in the order changes,
// which the page's reads over constructed stores reach.
// see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
public partial class ReadSurface
{
    internal static string[] ReachedScreenRows =>
    [
        CheckReach.Key("15.28 Reached today", "The day shown"),
        CheckReach.Key("15.28 Reached today", "Recorded"),
        CheckReach.Key("15.28 Reached today", "The checks"),
        CheckReach.Key("15.28 Reached today", "Reached its buy price"),
        CheckReach.Key("15.28 Reached today", "Opened outside its range"),
        CheckReach.Key("15.28 Reached today", "Reached its take-profit"),
        CheckReach.Key("15.28 Reached today", "Below its stop now"),
        CheckReach.Key("15.28 Reached today", "Not reached yet"),
        CheckReach.Key("15.28 Reached today", "The lights"),
        CheckReach.Key("15.28 Reached today", "With nothing to show"),
        CheckReach.Key("15.28 Reached today", "Its refresh"),
        CheckReach.Key("15.24 Home", "Reached today's line"),
        CheckReach.Key("15.21 Paper trading", "A buy not in the order changes"),
    ];
}
