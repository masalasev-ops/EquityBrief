namespace EquityBrief.Core.Candidates;

// The day the rules the second restart set were held from, 15 Nov 2026, and the monthly run of 6 Feb 2027 the hold was first given to
// end at: from their rulings of 2026-11-15 `register` refuses between the two to restart a live rule's record. From their ruling of
// 2026-12-22 the hold covers the seven strategies no longer, and each changes only on their word for that one change, so every press and
// approval that would change one is refused from the hold's first day on with no last day. `register --replace-live`, by which a remedy
// makes a change they gave their word for, reads none of this. One place for both dates and the refusal, which the read surface and the
// worker read alike.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public static class RuleFreezeDates
{
    public static DateOnly From { get; } = new(2026, 11, 15);

    public static DateOnly Until { get; } = new(2027, 2, 6);

    // Whether a day falls inside the hold: from its first day and before the monthly run it was given to end at.
    public static bool Holds(DateOnly day) => day >= From && day < Until;

    // Whether every press that would change a strategy is refused on a day, an approval on the Monthly check-up, its undoing and a press
    // on the case for a promotion alike.
    // see: The hold on rule changes no longer covers the seven strategies, and stays for the AI stock picker
    // see: An approval inside the rule freeze is refused and replaces no live rule
    public static bool RefusesChanges(DateOnly day) => day >= From;

    // Why, in the apply step's answer and on every page that would offer one.
    public const string ChangeRefused = "a strategy changes only on your own word for that one change, and the page to give it from is not built yet";
}
