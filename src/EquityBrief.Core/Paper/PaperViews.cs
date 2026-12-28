using System.Globalization;
using EquityBrief.Core.Cards;

namespace EquityBrief.Core.Paper;

// One revision of a rule as the pages draw it: its number, the first session it ran, the last where a later revision followed
// it, none while it runs, and what it changed from the revision before in the words the rule's settings are drawn in, none
// for the first.
// see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
public sealed record RevisionView(int Number, DateOnly From, DateOnly? Until, string? Changed)
{
    // What a revision changed where its settings read the same and a change in its code changed what its trades do.
    public const string CodeOnly = "The same settings, with a change in its code that changed what its trades do";

    // What stands for the first, which changed nothing.
    public const string FirstSettings = "Its first settings";

    public bool Running => Until is null;

    // The registration that started it, which its plan is read from.
    public long Registration { get; init; }

    // Why it was made, by the committed list; none where the list holds no line for it.
    // see: A revision's reason is a committed line citing the decision, entry or approval it came from
    public Candidates.RevisionReason? Reason { get; init; }

    public string Name => Named(Number);

    public static string Named(int number) => "Revision " + number.ToString(CultureInfo.InvariantCulture);

    // "Revision 9, running since 16 Nov 2026", or "Revision 8, ran 30 Oct to 13 Nov 2026" for one no longer running.
    public string Tag => Until is { } until
        ? Name + ", ran " + Ran(From, until)
        : Name + ", running since " + Day(From);

    // The sessions it ran, the year once where both fall in it.
    public static string Ran(DateOnly from, DateOnly until) =>
        from.Year == until.Year
            ? from.ToString("d MMM", CultureInfo.InvariantCulture) + " to " + Day(until)
            : Day(from) + " to " + Day(until);

    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}

// One setting a variant states differently from its running revision: the chip's key, its short words and the plain sentence
// a page names it by.
public sealed record ChangeLine(string Key, string Words, string Sentence);

// One test year of a rule in its index's newest per-rule test: its units and total, and the side it was read against's.
public sealed record PaperYearView(int Year, bool Complete, int Units, double Total, int ComparedUnits, double ComparedTotal);

// One paper account as paper trading and the trade log draw it: its key in the link, its family, its standing (live,
// provisional, variant or the operator's own), its name and its rule's words, its test years verdict with what it was
// read against, its unit and its test years, its walk where the account settings are set, its trades and those ended,
// its record since registration's label until the count screen's minimum is met, the day it starts, its adjusted p in
// that test, its record's count in one line, the words naming the version it counts, and how many trades it leaves out
// as listed before that version. Paper trading's page draws besides its short name and what it changes in words, its
// trades against its family's others, the years its test counted it better than what it was read against, each test year
// as a box, where its adjusted p stands on the scale of luck, its progress toward the count a verdict reads, and the
// trades its walk holds open and has closed, each worked by the core.
public sealed record PaperAccountView(
    string Key,
    string Family,
    string Standing,
    string Name,
    string Words,
    string Verdict,
    string? Against,
    string Unit,
    IReadOnlyList<PaperYearView> Years,
    PaperWalk? Walk,
    int Trades,
    int Ended,
    string? TooFew,
    DateOnly? Since,
    double? Adjusted = null,
    string? CountLine = null,
    string? Version = null,
    int Earlier = 0,
    string? Short = null,
    string? Changes = null,
    PaperOverlap? Overlap = null,
    int? Better = null,
    int? Counted = null,
    IReadOnlyList<PaperYear>? Boxes = null,
    PaperLuck? Luck = null,
    PaperProgress? Progress = null,
    int Open = 0,
    int Closed = 0,
    string? Note = null)
{
    public const string Live = "live";

    public const string Provisional = "provisional";

    public const string Variant = "variant";

    // The version a change replaced, running on beside the new one to be compared with it: no variant of it, and in no list or total.
    public const string Beside = "beside";

    public const string You = "you";

    public bool Head => Standing is Live or Provisional;

    // The local model's cutoff's year a rule reading a release reading is judged from, none for any other.
    public int? JudgedFrom { get; init; }

    // The rule as the newest per-rule test stored it, which a verdict across the three indices names; none where no test
    // read it.
    public string? Tested { get; init; }

    // The run of that test, which its verdict, its test years and its chance of luck are read from; none where no test read it.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public string? TestRun { get; init; }

    // The first session its version's registration counts from, the day it starts, none where no registration starts the
    // account.
    public DateOnly? VersionFrom { get; init; }

    // The first session of the settings its strategy runs, where they began after the night drawn: the account counts nothing on that
    // night, and the page says so in the place of what it would count. None on any other night.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public DateOnly? NewFrom { get; init; }

    // Its finished trades that made money, off the trades its results count.
    public PaperWinners Winners { get; init; } = PaperAccount.Winners([], DateOnly.MinValue);

    // A version's reach against its live rule, none for any other account.
    public VersionReachKind? Reach { get; init; }

    // The revisions of its rule up to the one it stands in, the last that one; none for an account no registration starts.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    public IReadOnlyList<RevisionView> Revisions { get; init; } = [];

    // The revision it stands in, none for an account no registration starts.
    public RevisionView? Revision => Revisions.Count > 0 ? Revisions[^1] : null;

    // The settings a variant, or a version running beside the one that replaced it, states otherwise than the running revision, each a
    // plain sentence; none for any other account.
    public IReadOnlyList<ChangeLine> Differences { get; init; } = [];

    // What tells a variant from another of its family named by the same setting, none where no other is.
    public string? Apart { get; init; }

    // The revision of its strategy's live rule it ran as until a change replaced it, which its account goes on with; none for any
    // other account.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    public ReplacedRule? Replaced { get; init; }

    // A variant's change the monthly run passed, none for any other account or a variant no pass gave.
    // see: A variant that came from a change the monthly run passed is named as such, with the run's result where no per-rule test reads it
    public Loop.LoopPass? Passed { get; init; }

    // What its rule made without the trades the account bought while it held the stock, which its walk's return counts; none where
    // it bought no such trade and the two are one.
    // see: An account's return is its money over what it started with, and its rule's own result is named beside it
    public double? RuleReturn { get; init; }
}
