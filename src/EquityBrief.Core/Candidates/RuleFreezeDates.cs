namespace EquityBrief.Core.Candidates;

// The day the rules the second restart set were held from, 15 Nov 2026, and the monthly run of 6 Feb 2027 the hold was first given to
// end at: from their rulings of 2026-11-15 `register` refuses between the two to restart a live rule's record. From their ruling of
// 2026-12-22 the hold covers the seven strategies no longer, and each changes only from the page that explains how its new revision
// beats the running one, so every other way of changing one is refused from the hold's first day on with no last day. One place for
// both dates and the refusal, which the read surface and the worker read alike.
public static class RuleFreezeDates
{
    public static DateOnly From { get; } = new(2026, 11, 15);

    public static DateOnly Until { get; } = new(2027, 2, 6);

    // Whether a day falls inside the hold: from its first day and before the monthly run it was given to end at.
    public static bool Holds(DateOnly day) => day >= From && day < Until;

    // Whether every way of changing a strategy is refused on a day, an approval on the Monthly check-up, its undoing and a press on the
    // case for a promotion alike.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    // see: An approval inside the rule freeze is refused and replaces no live rule
    public static bool RefusesChanges(DateOnly day) => day >= From;

    // Why, in the apply step's answer and on every page that would offer one.
    public const string ChangeRefused = "a strategy changes only from the page that explains how its new revision beats the running one, and that page is not built yet";
}
