using EquityBrief.Core.Loop;

namespace EquityBrief.Web.Marks;

// From 21.13 each card of the Loop page opens on one sentence from its numbers, and each row of its summary on how many
// changes were tested for the setup and whether one passed every check, in the reader's words.
// see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
public sealed partial class MarkRenderer
{
    // A Quality at a fair price holding's row on Tonight opens on its buy and how it is kept: from the operator's order of
    // 2026-11-14 sold at the close under its stop or at its take profit, and otherwise kept while it qualifies.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    public static string QualityBoughtSaid(QualityHoldingCell cell, DateOnly? next) =>
        (cell.Fill is { } fill && cell.BoughtOn is { } on
            ? Formatted($"Bought at {Figures.Price(fill)} on {on.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}. ")
            : (EquityBrief.Core.OrderNews.HeldWords.NotBought(cell.News, cell.HeldOn) is { } held ? held + " " : string.Empty)
                + (cell.News is { Held: true } ? string.Empty : "Bought at the next open, inside its price range. "))
        + (cell.Stop is { } stop && cell.TakeProfit is { } aim
            ? Formatted($"Sells at the close if it closes below {Figures.Price(stop)} or at or above {Figures.Price(aim.Price)}; otherwise it is kept while it qualifies, checked at each monthly reshuffle")
            : BookExitSaid(EquityBrief.Core.Families.QualityRule.Name) + " Otherwise it is kept while it qualifies, checked at each monthly reshuffle")
        + (next is { } reshuffle ? Formatted($", next on {reshuffle.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture)}.") : ".");

    // How a book's stop and take profit are set, in words every index's book shares: each index's test chose its own distances,
    // so the sentence names none and each holding's row states its own prices. The price both are measured from is the family's own.
    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
    // see: One function states how an account sells and every page states an exit by it
    public static string BookExitSaid(string family, DateOnly? night = null)
    {
        var measured = EquityBrief.Core.Paper.HowItSells.MeasuredFrom(family);
        var sells = EquityBrief.Core.Paper.HowItSells.AtThatClose(family, night)
            ? "It sells at the close of a day that closes under its stop, or at its take profit"
            : "It sells at the next open after a close under its stop, or at or above its take profit";

        return $"{sells}: a price above {measured} where it turned down before, or a multiple of the risk above it, each measured from {measured} as its index's own test chose.";
    }

    // A setup tile's quiet nights on Tonight: how many nights in a row it has found nothing and the longest run its history
    // holds, none on a night it found picks.
    public static string? QuietSaid(StretchLineView? stretch) =>
        stretch is not { Stretch: > 0 } quiet
            ? null
            : quiet.Mark is { } level
                ? Formatted($"Quiet {quiet.Stretch} {(quiet.Stretch == 1 ? "night" : "nights")}; up to {level} in its history")
                : Formatted($"Quiet {quiet.Stretch} {(quiet.Stretch == 1 ? "night" : "nights")}; too new to know its usual");

    // A strategy's month: how many changes were tested for it, how many passed, whether the strongest waits for the operator's
    // word or holds it already, and how many searches found nothing to test.
    public static string LoopTriedSaid(LoopTries tries, int passed, bool put, bool waiting)
    {
        if (tries.Searches == 0)
        {
            return "Nothing was tried for this strategy this month.";
        }

        if (tries.Tested == 0)
        {
            return "No change was tested for this strategy this month." + tries.QuietSaid;
        }

        var opening = $"{Counted(tries.Tested, "change was", "changes were")} tested for this strategy this month; ";
        var did = passed == 1 ? "one passed" : Formatted($"{passed} passed");

        return opening + (passed == 0
            ? (tries.Tested == 1 ? "it did not pass every check." : "none passed every check.")
            : !put
                ? did + ", and none is put to you this month."
                : waiting
                    ? did + (passed == 1 ? ", and waits for your word." : ", and the strongest waits for your word.")
                    : did + (passed == 1 ? ", and you have decided on it." : ", and you have decided on the strongest."))
            + tries.QuietSaid;
    }

    public static string LoopSummarySaid(string month, LoopTries tries, IReadOnlyList<LoopSummaryRow> rows)
    {
        if (tries.Searches == 0)
        {
            return $"Nothing was tried for any strategy in the run for {month}.";
        }

        var put = rows.Count(row => row.Put is not null);
        var waiting = rows.Count(row => row.Put is not null && row.Word is null);
        // A change can beat luck and fail another of its checks, and one that passed them all can be put to nobody beside a stronger one.
        var came = put == 0 ? (tries.Tested == 1 ? "it is not put to you" : "none is put to you")
            : waiting == 0 ? (put == 1 ? "one passed every check and you have decided on it" : Formatted($"{put} passed every check and you have decided on them"))
            : waiting == 1 ? "one passed every check and waits for your word"
            : Formatted($"{waiting} passed every check and wait for your word");

        return $"The run for {month} looked at {Counted(tries.Strategies, "strategy", "strategies")} and tested {(tries.Tested == 0 ? "no change" : Counted(tries.Tested, "change", "changes") + "; " + came)}." + tries.QuietSaid;
    }

    // The words given on the index counted, those on a change by itself among them, and an approval the operator did not give among none
    // of them.
    // see: An approval the operator did not give is never counted as theirs and its entry says so
    public static string LoopDecisionsSaid(LoopDecided decided)
    {
        var theirs = decided.Decisions.Where(one => one.Withdrawal is null).ToArray();
        var given = theirs.Length + decided.Own.Count;
        var declined = theirs.Count(one => one.Decision == LoopDecisions.Declined);
        var changes = given == 1 ? "1 change" : Formatted($"{given} changes");

        return given > 0 ? Formatted($"You gave your word on {changes} on this index: {given - declined} approved and {declined} declined.")
            : decided.Decisions.Count == 0 ? "You have not yet given your word on any change on this index."
            : "No change approved by you on this index.";
    }

    public static string LoopAlarmSaid(LoopDecided decided)
    {
        var flagged = decided.Alarms.GroupBy(one => one.Family).Count(family => family.OrderByDescending(one => one.Period).First().Flagged);

        return decided.Alarms.Count == 0
            ? "The safety alarm has no finished month to read on this index yet."
            : flagged == 0
                ? Formatted($"The safety alarm read {decided.Alarms.GroupBy(one => one.Family).Count()} strategies on this index, and none is flagged.")
                : Formatted($"The safety alarm flags {(flagged == 1 ? "1 strategy" : Formatted($"{flagged} strategies"))} on this index: its trades have done worse than chance would give it two months running.");
    }
}
