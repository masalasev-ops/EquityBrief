namespace EquityBrief.Tests.Harness;

internal sealed record Scoped(Verdict Verdict, string Note, string By);

// Which half of Scope supplied a due point. Reported per claim so the
// population can be partitioned by what actually answered rather than by what
// could have, and so the four counts can be asserted to sum to the whole.
internal enum DueOrigin
{
    // Nothing answered. The claim has no due point and the caller refuses,
    // which is what keeps a subject from being left unexamined by omission.
    Nothing,

    // A declared exception, because the plan names the subject in a way that
    // cannot be read. Four of these, each with its reason written beside it.
    Exception,

    // Section 15, keyed on the table and the row together.
    Screens,

    // One of the written residual maps: components, stores, failures, matrix
    // rows, limits, nightly steps.
    Residual,

    // Read from BUILD_PLAN's checkpoint text, which is the half that moves when
    // the plan is reordered.
    Plan,
}

// Where every claim in the architecture is answered.
//
// A claim is PASS only when a named check reaches it. Everything else names the
// checkpoint or phase that ends it, which is what out of scope means: the corpus
// places it at a point that has not landed. Nothing is left unexamined by
// omission, because a subject with no entry here stops the harness.
internal static class Scope
{
    const string ByMigration = "schema-columns";
    const string ByAccess = "component-access";
    const string ByHarness = "architecture-conformance";

    // The screens claims are reached by a behavioural check rather than by
    // component-access, because a claim that something is drawn is a claim
    // about a surface and a declaration says nothing about one.
    const string ByReadSurface = "read-surface";
    const string ByGap = "gap-refusal";
    const string ByActions = "corporate-actions";
    const string ByExpectations = "fixture-expectations";
    const string ByCost = "nightly-cost";

    // Section 15.19's heading and its three regions, as constants rather than read off the read surface's own list, since
    // a static field of this class read from that class's statics would be read before it was set.
    internal const string LedgerPage = "15.19 The setup ledger";
    internal const string LedgerFamilyYears = "A family's setups";
    internal const string LedgerSettled = "Settled setups";
    internal const string LedgerPathDrawn = "A setup's path";

    // Section 15.20's heading and its five regions, held as constants for the same reason.
    internal const string LoopPage = "15.20 The Loop page";
    internal const string LoopRuleToday = "A family's rule today";
    internal const string LoopFindings = "The autopsy's findings";
    internal const string LoopReadings = "The readings, winners against losers";
    internal const string LoopVerdict = "A proposal's verdict";
    internal const string LoopTestYears = "A proposal's test years";
    internal const string LoopScore = "The learned score";
    internal const string LoopWord = "Your word on a proposal";
    internal const string LoopDecided = "Your decisions";
    internal const string LoopAlarm = "The live alarm";

    // Section 15.18's heading and its two regions, the learned score's part of a pick's card and a rule standing at an
    // approved change.
    internal const string CardPage = "15.18 The decision card";
    internal const string CardScorePart = "The score's part";

    internal const string CardChancePart = "The setups' chance";

    internal const string PaperHalvedTrade = "A trade sized at half";

    internal const string PaperCombined = "The combined paper account";

    internal const string PaperToneLine = "The tone variant's line";

    internal const string PaperSurvivorsLine = "The drift's survivors line";

    internal const string PaperTwoFamilies = "Two families pick one stock in the combined account";

    internal const string LoopChoices = "Choosing a variant by its recent record";
    internal const string CardApproved = "A rule standing at an approved change";
    const string ByNight = "nightly-run";
    const string ByListings = "listings-coverage";
    const string ByAdmissibility = "claim-admissibility";
    const string ByRegister = "register-append-only";
    const string ByRules = "rule-versions-scored";
    const string ByCandidateVerdicts = "candidate-verdicts";
    const string ByCandidateConditions = "candidate-conditions";
    const string ByTrendVersions = "trend-versions";

    internal const string MatrixTable = "Read and write matrix";
    internal const string CatalogueTable = "7. Component catalogue";
    internal const string StoresTable = "16. Data stores and the read and write matrix";
    internal const string FailureTable = "18. Failure behaviour";
    internal const string LimitsTable = "17. Limits, spend and the numbers the harness asserts";
    internal const string FixtureTable = "19.1 What a fixture holds";

    // The ones a check has actually reached, keyed on the table and the subject
    // together. Keyed on the subject alone until 0.7's review, which meant a
    // catalogue verdict was reused verbatim for the row of the same name in the
    // read and write matrix, where the claim is a different one.
    static readonly Dictionary<string, Scoped> Reached = new(StringComparer.Ordinal)
    {
        // The drawn parts of the rows the fifth phase 5 sign-off review decomposed.
        [CheckReach.Key("15.4 The two surfaces", "The app, the single page")] = new Scoped(
            Verdict.Pass,
            "the shell is one page whose regions the router swaps, read back off the markup",
            ByReadSurface),
        [CheckReach.Key("15.4 The two surfaces", "The app, routing")] = new Scoped(
            Verdict.Pass,
            "the hash routes to a region and back, asserted over the shell the server writes",
            ByReadSurface),
        [CheckReach.Key("15.4 The two surfaces", "The app, filters")] = new Scoped(
            Verdict.Pass,
            "the universe filters arrive in the query the shell passes through, so a filtered view is a link",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, Everything above the marker is a sale")] = new Scoped(
            Verdict.Pass,
            "the exits are drawn above the price marker and nothing else is",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, everything below is a purchase")] = new Scoped(
            Verdict.Pass,
            "the tranches are drawn below the price marker and nothing else is",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, stops are horizontal rules")] = new Scoped(
            Verdict.Pass,
            "each stop is drawn as a rule rather than as a zone",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, the invalidation is the lowest one")] = new Scoped(
            Verdict.Pass,
            "the invalidation is the lowest rule the mark draws",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, A name's close between its nearest support and its nearest resistance")] = new Scoped(
            Verdict.Pass,
            "the close sits between the two edges that exist, each drawn in its own hue",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, sized for a table cell")] = new Scoped(
            Verdict.Pass,
            "the mark is drawn at the one cell width the table gives it, read off the markup",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, the distances in typical days")] = new Scoped(
            Verdict.Pass,
            "both distances are stated in typical days rather than in prices",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, setups resolved as a win")] = new Scoped(
            Verdict.Pass,
            "the won segment is counted out of the one denominator",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, resolved as a loss")] = new Scoped(
            Verdict.Pass,
            "the lost segment is counted out of the same denominator",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, unresolved")] = new Scoped(
            Verdict.Pass,
            "the unresolved segment is a dashed outline and never a third colour",
            ByReadSurface),
        [CheckReach.Key("15.4 The two surfaces", "The app, selection")] = new Scoped(
            Verdict.Pass,
            "the hash is split into a path and a query before anything routes, so the selection is a link the server is given",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, the harness verdict")] = new Scoped(
            Verdict.Pass,
            "the four verdict counts are drawn with the night's operations, separately, and a machine with no report says so, read off the Run page and on no line of Tonight from 19.2",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Night header, names in the index")] = new Scoped(
            Verdict.Pass,
            "the index size is read off the markup and matched against the store",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Night header, names that fired")] = new Scoped(
            Verdict.Pass,
            "the fired count is over the whole index rather than over the drawn rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, how long the night took")] = new Scoped(
            Verdict.Pass,
            "the night's duration is drawn from the run log on the Run page, and a night the log does not carry says so",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, one row per name that fired")] = new Scoped(
            Verdict.Pass,
            "one row per fired name, counted off the markup",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, ordered by how many fired then by the plan's reward to risk")] = new Scoped(
            Verdict.Pass,
            "the order is read back off the route's markup against the stored fired counts and each night's stored plan in both directions, over both fixture nights, and over constructed rows whose fired counts are equal, so the tiebreak is the thing read and a row with no reward to risk is drawn after every row with one in its group",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, the reward to risk or the plan's reason for none")] = new Scoped(
            Verdict.Pass,
            "each drawn row carries the ratio its night's plan stored, read back against the ladder row, or the plan's own reason for none, over the fixture and over constructed plans for each of the reasons a plan gives",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, at most twenty drawn")] = new Scoped(
            Verdict.Pass,
            "twenty at most are drawn and the undrawn count is stated beside them",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, each numbered by its place in that order")] = new Scoped(
            Verdict.Pass,
            "each drawn row opens with its place in the order the rows are drawn in, counted from one, over nights of forty, twenty, seven and one, with the footer's label spanning every column before the first reason",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, a line above them stating how many are drawn of how many are listed")] = new Scoped(
            Verdict.Pass,
            "the line stands above the rows and states the drawn count against the fired count, naming the universe page where the rows leave a name out, over nights of forty, twenty, seven and one",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, name")] = new Scoped(
            Verdict.Pass,
            "the name cell carries the ticker the row is about",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, close")] = new Scoped(
            Verdict.Pass,
            "the close cell carries what the night stored, and a name it computed nothing for says so",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, day change")] = new Scoped(
            Verdict.Pass,
            "the row's change is the one its two stored closes make, drawn with its sign because the two hues are spoken for",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, trend state in a word")] = new Scoped(
            Verdict.Pass,
            "the row carries the ladder's own label in words, and a name with no ladder row says so",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, the distance row mark")] = new Scoped(
            Verdict.Pass,
            "one distance mark per drawn row, each carrying that row's own name rather than one shape repeated",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, the reasons as context")] = new Scoped(
            Verdict.Pass,
            "each reason that fired is named in the row's own cell",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, beside the name a line saying so where its prices may not reflect a dividend or split")] = new Scoped(
            Verdict.Pass,
            "the row of a name whose stored series is suspect carries the line beside the name with the row's instant and reason as its title, escaped, and a trusted name's row carries none, read off tonight's route over a store the whole pipeline populated",
            ByReadSurface),
        // The 5.4 correction's row: listings written before it are kept as written and the
        // routes drawing their session say what those rows could not do.
        [CheckReach.Key(FailureTable, "Listings written before the 5.4 correction")] = new Scoped(
            Verdict.Pass,
            "the tonight, run and universe routes each draw the line once for a session whose rows carry no event date among earnings soon's values, naming that session and no other, and the tonight and run routes draw none for a session the corrected rule wrote, read over a store the pipeline populated beside one session written in the old shape; the name route and the file it exports draw it once when the newest night's rows are in the old shape and none before; the run page's record counts earnings soon and breakout on volume only off rows carrying their markers, and each record and the line above them state the nights it stands on counted the same way",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Prices may be out of date, one line saying its prices may not reflect a recent dividend or split")] = new Scoped(
            Verdict.Pass,
            "the name route and the exported file each draw the line once for a name whose stored series is suspect, and the name route none for a trusted name",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Prices may be out of date, when the refetch was last tried and why it failed")] = new Scoped(
            Verdict.Pass,
            "the line carries the row's instant and reason as the store holds them, the reason escaped in the markup and whole once read",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Prices may be out of date, above everything the page draws from those prices")] = new Scoped(
            Verdict.Pass,
            "the line is the first thing inside the name's region, ahead of the trend state and the fact strip",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Selected name, the level summary")] = new Scoped(
            Verdict.Pass,
            "the selected row's stored bands are drawn beside its plan column, so a plan is read with the levels it rests on",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Selected name, whichever row is selected")] = new Scoped(
            Verdict.Pass,
            "the region is drawn for the row the reader picked, asserted on a row that is not the first, and every row is selectable",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Selected name, the plan column")] = new Scoped(
            Verdict.Pass,
            "the plan column and its tables are composed for the selected row, so checking a plan needs no navigation",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, every name in the index")] = new Scoped(
            Verdict.Pass,
            "one row per index member, counted off the markup",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the listing strip over sixty sessions")] = new Scoped(
            Verdict.Pass,
            "the strip over the window is drawn from the stored listings",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, each ticker a link to its own page that draws its year line while the pointer is over it")] = new Scoped(
            Verdict.Pass,
            "each row's name cell links to the name's page and carries its year line drawn over every close the store holds for it with its own nearest bands, read off the table and one sector of it against the store, shown by the stylesheet while the cell is under the pointer or holds the focus",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, each column heading saying what its column holds while the pointer is over it")] = new Scoped(
            Verdict.Pass,
            "one heading for each column a row draws, each saying what its column holds word for word against sentences written with the windows as numbers, read off a constructed table and off the fixture's screen, shown by the stylesheet while the heading is under the pointer or holds the focus",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, each column heading saying what its column holds while the pointer is over it")] = new Scoped(
            Verdict.Pass,
            "one heading for each column a row draws on an evening of either rule, the gates' column on the swing filter's alone and each reason's under its short name, each saying what its column holds word for word against sentences written with the thresholds as numbers, and every heading on the fixture's screen carrying one",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, each column heading saying what its column holds while the pointer is over it")] = new Scoped(
            Verdict.Pass,
            "one heading for each column a row draws, each saying what its column holds word for word against sentences written with the windows as numbers, and every heading on a fixture name's page carrying one",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, sorted by distance to the nearest level ascending")] = new Scoped(
            Verdict.Pass,
            "the rows are ordered by distance to the nearest level, read off the markup",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, name")] = new Scoped(
            Verdict.Pass,
            "the name cell carries the ticker",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, sector")] = new Scoped(
            Verdict.Pass,
            "the sector cell carries the GICS sector the newest company fetch files, and sector not filed where it files none",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, close")] = new Scoped(
            Verdict.Pass,
            "the close cell carries what the night stored, and a name it computed nothing for says so",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, trend state")] = new Scoped(
            Verdict.Pass,
            "the trend cell carries the ladder's label, drawn in words",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the distance row mark")] = new Scoped(
            Verdict.Pass,
            "the distance mark is drawn in its own cell of each row",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, paged")] = new Scoped(
            Verdict.Pass,
            "the pages partition the rows in order, the region draws the page it was handed, and every page link keeps its filters",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, sessions until earnings")] = new Scoped(
            Verdict.Pass,
            "the count is off the exchange calendar and the date agrees with the per-name read, with no event and no calendar stated apart",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the evening last on the list")] = new Scoped(
            Verdict.Pass,
            "the evening a name was last listed is drawn, and a name never listed says never",
            ByReadSurface),
        // 9.2 to 9.4, the queue the operator asked for: the ask on a row, the screen that
        // reads what is waiting, the control that takes one out, and which lane would
        // write one.
        [CheckReach.Key("15.7 Tonight", "Ask for a report")] = new Scoped(
            Verdict.Pass,
            "a row whose name holds no research carries a control that writes one request and starts one drain, read off the row's own markup and the route it posts to, and a row holding research carries none; the selected name's region carries the same control beside a line saying no report is written where the name holds none, and a link to its report, dated, where it holds one",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The report's state")] = new Scoped(
            Verdict.Pass,
            "each of the four states is read back off a row's own markup and off the selected name's region against the store in both directions, over a store holding a request in each state: written with its day, being written since its pass's start, queued with the instant it starts, and not written with the control, the control drawn for the last alone",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Each move beside its group")] = new Scoped(
            Verdict.Pass,
            "every row of the table of the biggest moves carries its group's median as the annotator stored it, named as an industry or a sector with how many members it was taken over, read back off the name's page against the store, and a group holding nobody says so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, beneath the table of the biggest moves")] = new Scoped(
            Verdict.Pass,
            "the peers card is drawn on the name's page immediately after the card holding the table of the biggest moves, read off the page's own markup",
            ByReadSurface),
        // 11.6's correction on the operator's ruling of 2026-09-27: the name and at most ten members of its
        // group, those sharing its industry first and then the most alike, each with its likeness and its year.
        [CheckReach.Key("15.9 Name", "Peers, the name's own row marked and then at most ten members of its group by price alone")] = new Scoped(
            Verdict.Pass,
            "the name's own row is drawn first and is the one marked, then the members the annotator stored for it and no other name, read off each fixture name's page against the members worked by hand from the captured bars, and ten of a constructed group of sixteen are chosen",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, those sharing its industry first and then by how closely each one's daily moves followed the name's")] = new Scoped(
            Verdict.Pass,
            "the members are drawn in the order the annotator stored them, a member sharing the name's industry first whatever its likeness and then the higher likeness first, a member sharing too few sessions last and a tie settled by the ticker, worked by hand over constructed closes and read off each fixture page against the order worked from the captured bars",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, each row carrying how closely it moved with the name")] = new Scoped(
            Verdict.Pass,
            "each member's likeness is the annotator's stored correlation of the two names' daily returns, drawn to two places and whole on its element with the returns both hold, read off each fixture page against the store and against figures worked by hand from the captured bars, and a member sharing too few sessions says so with the count",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, whether it shares the name's industry")] = new Scoped(
            Verdict.Pass,
            "a member sharing the name's industry carries a mark saying so and one that does not carries none, over constructed rows",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, the close")] = new Scoped(
            Verdict.Pass,
            "each row's close is the universe row's stored close for its ticker, read off the page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, each ticker a link to its own page that draws its year line while the pointer is over it")] = new Scoped(
            Verdict.Pass,
            "each member's ticker links to its own page and carries its year line drawn over every close the store holds for it, read off each fixture page against the store, the name's own row linking nowhere",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, how far it sits below the stored year's high")] = new Scoped(
            Verdict.Pass,
            "each row's distance below the year's high and the high itself are the annotator's stored reading for its ticker, with the bars they were read over, read off the page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, its return over sixty sessions")] = new Scoped(
            Verdict.Pass,
            "each row's return is the annotator's stored reading for its ticker, and a name holding too few bars for it says not available with its bar count, read off the page against the store and over constructed rows",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, its trend state")] = new Scoped(
            Verdict.Pass,
            "each row's trend state is the ladder's stored state for its ticker as the universe row carries it, in a word",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, the distance row mark")] = new Scoped(
            Verdict.Pass,
            "each row draws the same distance row mark the universe table draws for its ticker, in typical days",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Peers, a key saying how to read it")] = new Scoped(
            Verdict.Pass,
            "the card closes on a key saying how to read the table and what to take from it",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, after the valuation and before the chart")] = new Scoped(
            Verdict.Pass,
            "the reactions card is drawn on each fixture name's page immediately after the valuation's card and before the chart's, read off the page's own markup",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, the stock's typical earnings move with the prints it was read over and the oldest of them and how many were left out or that fewer than four were read")] = new Scoped(
            Verdict.Pass,
            "the line states the move, its prints, the oldest and those left out, and fewer than four, none stored and a pull not read each say so, worked over constructed rows and read back off each fixture name's page against the row the replay stored",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, each print of the year as a bar against that move either way")] = new Scoped(
            Verdict.Pass,
            "each print a bar of its move in the rise or the fall hue with a title inside the band of the typical move either way, a bar past it ringed, and no print saying so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, on a page for an earlier night a line saying the typical move is the newest night's alone")] = new Scoped(
            Verdict.Pass,
            "a fixture name's page for an earlier night draws the line in the move's place and no band",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, one row per print over the calendar's year behind")] = new Scoped(
            Verdict.Pass,
            "every print the calendar holds for a fixture name whose bars reach it is one row of the name's record, read off every fixture name's page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, each row carrying its report date")] = new Scoped(
            Verdict.Pass,
            "each row's report date is the stored print's, in the order the store holds them",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, its timing")] = new Scoped(
            Verdict.Pass,
            "each row's timing is the stored print's, drawn as before the open, after the close or timing not filed",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, the session it moved on")] = new Scoped(
            Verdict.Pass,
            "each row's session is the one the earnings rule takes for the print, as the annotator stored it",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, the estimate")] = new Scoped(
            Verdict.Pass,
            "each row's estimate is the provider's as stored, whole on its element",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, the actual")] = new Scoped(
            Verdict.Pass,
            "each row's actual is the provider's as stored, whole on its element",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, the provider's surprise")] = new Scoped(
            Verdict.Pass,
            "each row's surprise is the provider's as stored, and none is drawn where it filed none",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, that session's move")] = new Scoped(
            Verdict.Pass,
            "each row's move is the reaction session's as the annotator stored it, read off the page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, a print with no filed estimate saying none was filed")] = new Scoped(
            Verdict.Pass,
            "a print with no filed estimate draws its actual, says none was filed and draws no surprise, over constructed rows",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Earnings reactions, a key saying how to read it")] = new Scoped(
            Verdict.Pass,
            "the card closes on a key saying how to read the record and what to take from it",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, in the numbers section")] = new Scoped(
            Verdict.Pass,
            "the dividend is drawn inside the numbers section of a name's page, read off each payer's and non-payer's page",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, from the newest filing alone")] = new Scoped(
            Verdict.Pass,
            "the part sits on the newest filing's row alone, every older row carrying none, and the page draws it from that row",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, the forward annual rate")] = new Scoped(
            Verdict.Pass,
            "a payer's forward annual rate is the stored value whole on its element, drawn as a figure a share",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, the forward yield as the provider states it")] = new Scoped(
            Verdict.Pass,
            "a payer's forward yield is the provider's as stored, whole on its element and drawn as a percentage",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, the payout ratio")] = new Scoped(
            Verdict.Pass,
            "a payer's payout ratio is the provider's as stored, whole on its element and drawn as a percentage",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, the ex-dividend date and the pay date")] = new Scoped(
            Verdict.Pass,
            "a payer's ex-dividend date and pay date are the provider's as stored, each on its element",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend, nothing where the provider files none")] = new Scoped(
            Verdict.Pass,
            "a non-payer draws no dividend part at all, and a row holding no dividend part says it is absent and why",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "Earnings reactions")] = new Scoped(
            Verdict.Pass,
            "one row per name and print carrying the session the earnings rule takes, the estimate, the actual, the surprise and the move, each read back off the store the fixture's replay wrote against reactions worked by hand from the captured calendar and bars, and a print the bars do not reach left out and counted",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "reactions")] = new Scoped(
            Verdict.Pass,
            "each fixture print's session and move and the provider's figures are diffed against an expectation worked by hand from the captured calendar and bars through the replay's own rules rather than frozen from a run",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "Night header, the night's breadth with the share above the 50-day average beside it as context")] = new Scoped(
            Verdict.Pass,
            "the night's breadth and the members it was counted over are drawn in the header whole as the store holds them, with the share above the 50-day average beside it, and a night holding none says so",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, relative strength")] = new Scoped(
            Verdict.Pass,
            "each row's relative strength is the mean of the two places the store holds, drawn whole on the row, read back off the table against the stored rows",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the pullback from the recent high in typical days")] = new Scoped(
            Verdict.Pass,
            "each row's pullback in typical days is drawn whole as the store holds it",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the volume while it came down")] = new Scoped(
            Verdict.Pass,
            "each row's volume while it came down is drawn whole as the store holds it",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The table, the tightness of the range")] = new Scoped(
            Verdict.Pass,
            "each row's range tightness is drawn whole as the store holds it",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, the return over 63 sessions and over 126 sessions with each one's place among the members' returns")] = new Scoped(
            Verdict.Pass,
            "both returns and each one's place are drawn whole on their elements as the store holds them, read back off the name's page against the stored row, a return the name holds too few bars for saying not available with the bars it holds",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, the highest high of the last 20 sessions and how far the close sits below it in typical days' moves")] = new Scoped(
            Verdict.Pass,
            "the recent high, the session making it and the pullback in typical days' moves are drawn whole as the store holds them, read back off the page against the stored row",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, the median volume of the sessions since that high against the fifty-day average")] = new Scoped(
            Verdict.Pass,
            "the median volume since the high against the fifty-day average is drawn whole as the store holds it, and a high made tonight says no session has come down from it",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, the mean true range of the last ten sessions against the last fifty")] = new Scoped(
            Verdict.Pass,
            "the ten-session true range against the fifty-session one is drawn whole as the store holds it, read back off the page against the stored row",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, a key saying how to read it")] = new Scoped(
            Verdict.Pass,
            "the card closes on a key saying how to read the readings and what to take from them",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Market reading, the night's breadth with how many members it was counted over")] = new Scoped(
            Verdict.Pass,
            "the breadth and the members it was counted over are drawn whole as the store holds them, and a night the store holds no breadth for says it is not available",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Market reading, the share above the 50-day average beside it as context")] = new Scoped(
            Verdict.Pass,
            "the share above the 50-day average is drawn beside the breadth and said to be context",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Market reading, the index's median volume against its fifty-day average")] = new Scoped(
            Verdict.Pass,
            "the median of volume against the fifty-day average is drawn whole as the store holds it",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Swing reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars and indicators it reads and the stores it writes and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Swing reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Swing readings")] = new Scoped(
            Verdict.Pass,
            "one row per member per night carrying the readings or the reason there are none, each read back off the store the fixture's replay wrote against readings worked by hand from the captured bars",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Market readings")] = new Scoped(
            Verdict.Pass,
            "one row per night carrying the members, the breadth over the members read, the same over the 50-day average and the median volume ratio, read back off the store the fixture's replay wrote against a night worked by hand",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "swing readings")] = new Scoped(
            Verdict.Pass,
            "each fixture member's readings and the night's breadth are diffed against an expectation worked by hand from the captured bars through the replay's own rules rather than frozen from a run",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Relative strength windows")] = new Scoped(
            Verdict.Pass,
            "a return is taken over each span and a series one bar short of it has none and no place, a tie counts half, over constructed series, and the constants the row states are the ones the reading uses",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Recent high window")] = new Scoped(
            Verdict.Pass,
            "the high is taken over the sessions the row states, a high made tonight leaves no session to have come down, and a high made twice is measured from the later, over constructed series",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Range tightness windows")] = new Scoped(
            Verdict.Pass,
            "the shorter mean true range against the longer is read over constructed series one session either side of the longer span, and a series too short for it has none",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breadth")] = new Scoped(
            Verdict.Pass,
            "breadth is counted over the members read holding a close and the average, available at exactly half the night's members and not one short of it, over constructed nights, and the averages are selected by the constants the row states",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, "Compute the swing readings for every member and the night's breadth: each return over 63 and over 126 sessions with its place among the members' returns, the highest high of the last 20 sessions and the pullback from it in typical days' moves, the volume while it came down, the tightness of the range, and the share of the members closing above their own 200-day average, a member read over nothing keeping its row with the reason.")] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the moves and before the listings and writes a row for every member and one for the night",
            ByNight),
        [CheckReach.Key("15.9 Name", "Gates, each of the five gates with whether it passed and why")] = new Scoped(
            Verdict.Pass,
            "each gate's pass and its reason are drawn as the row stores them, read back off the name's page against the stored row",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Gates, the setup's family and whether the trigger's event happened")] = new Scoped(
            Verdict.Pass,
            "the family and whether the trigger's event happened are drawn as the row stores them",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Gates, the trade read from the ladder's first tranche and from the one swing plan that night's live rule used with that plan marked and no candidate's plan drawn whichever filter version the night ran under")] = new Scoped(
            Verdict.Pass,
            "the ladder's reading and the one swing plan the night's live rule read, its reward to risk and its stop's distance in typical moves with its entry, stop and target, are drawn whole as the row stores them, and the other swing plan is drawn on no night of any version",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Gates, the exclusions with a key saying how to read it")] = new Scoped(
            Verdict.Pass,
            "the exclusions and the notes are drawn as the row stores them, and the card closes on a key saying how to read the gates and what to take from them",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Swing filter funnel, how many members each gate passed in order and how many it removed")] = new Scoped(
            Verdict.Pass,
            "each gate's count passing it and every gate before it, and what it removed, are drawn whole and read back off the run page against counts the test makes from the stored rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Swing filter funnel, the setup's families on a night that held a breakout")] = new Scoped(
            Verdict.Pass,
            "a night holding no breakout draws no families, and one holding a breakout draws the pullbacks and the breakouts among the members through the market and the trend whole, read back against the stored rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Swing filter funnel, what each exclusion removed and how many pass")] = new Scoped(
            Verdict.Pass,
            "each exclusion's count and how many pass are drawn whole and read back against the stored rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Swing filter funnel, the version the night ran under")] = new Scoped(
            Verdict.Pass,
            "the version the night ran under is drawn, and a night with none open says it ran on section 17's proposed values",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Swing filter")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and the gate results it inserts and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Swing filter")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Filter counts")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and that it writes none, and the declaration matches this row, its matrix row and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Filter counts")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Filter history")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the gate results it writes, and the declaration matches this row, its matrix row and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Filter history")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "History pull")] = new Scoped(
            Verdict.Pass,
            "the class declares the feeds it asks and the pulled tables it reads, inserts and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "History pull")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Section trial")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the run log it appends to, and the declaration matches this row, its matrix row and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Section trial")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Pulled history")] = new Scoped(
            Verdict.Pass,
            "every pulled table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Gate results")] = new Scoped(
            Verdict.Pass,
            "one row per member per night carrying each gate's answer, the trade read both ways and the exclusions, read back off the two-night store against results worked by hand, and a night run again replacing its own rows",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Filter versions")] = new Scoped(
            Verdict.Pass,
            "the filter reads the open version's settings and names it on every row, and runs on section 17's proposed values naming none where none is open",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "gate results")] = new Scoped(
            Verdict.Pass,
            "each fixture member's gates on both of the two-night store's nights are diffed against an expectation worked by hand, the arrival read across the two",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Market gate")] = new Scoped(
            Verdict.Pass,
            "breadth passes at the floor and fails a step below it, over constructed members, and the counts read the two floors the row states",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Strength gate")] = new Scoped(
            Verdict.Pass,
            "a mean place of exactly two thirds passes and one a step below fails, over constructed members",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Pullback depth")] = new Scoped(
            Verdict.Pass,
            "a pullback at either end of the span passes and one a step outside either end fails, over constructed members",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Volume dry-up")] = new Scoped(
            Verdict.Pass,
            "a dry-up a step under the ceiling passes and one at it fails, over constructed members",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Trade reward to risk")] = new Scoped(
            Verdict.Pass,
            "a reward to risk at the floor passes and a step under it fails, over constructed members, on each plan the trade gate can read",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Trade stop distance")] = new Scoped(
            Verdict.Pass,
            "a stop at either end of the span passes and one a step outside either end fails, over constructed members",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Earnings exclusion")] = new Scoped(
            Verdict.Pass,
            "a print at the window's last session excludes the name and one a session later does not, a date not on file excluding nothing and saying so",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Breadth not available on a night")] = new Scoped(
            Verdict.Pass,
            "a night whose breadth is not available fails the market gate for every member with the counts in its reason while every other gate is still evaluated and stored, over a constructed night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A gate's reading is absent for a name")] = new Scoped(
            Verdict.Pass,
            "each gate reading an absent value fails with the reason it is absent and none passes on an absence, over constructed members and the fixture's member the night read nothing for",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, "Evaluate every member through the swing filter, having first applied each change the operator approved on the Loop page that no apply has answered, an S&P 400 or 600 provisional swing family's written as the setting the family reads from tonight on that index alone, from 19.9 to 21.4 the fundamentals-first family's on any index written so with no registration, from 17.13 an S&P 500 breakout's or drift's written so and registered as the family's live rule, from 21.5 every other family's whose live rule stands registered on its index, a frozen S&P 400 or 600 swing or heavyweights family's and the short-term dip's, Quality at a fair price's and the Fundamentals family's on any index, registered as the family's live rule again at the change, and from 17.14 an S&P 500 pullback's hook change written so with no registration and a shape move opening the swing filter's next version with the swing family registered again under it, the rule a change replaced kept beside it, or in the background where its family holds nine, and retired once the block after the change is reached, every other refused with why, the fundamentals-first family's among them from 21.5, and a failure named on the step's row while the families read the settings as they stood, the step reading the rules standing when the night started with that registration and retirement (see: An approved change is applied by the night's own build on the index it was approved on alone) (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine) (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night), and from 27.3h, on the night of 28 December, from 27.3k on the first night after a change replaces a version, and on a later one for a stock with no open by then, having closed before anything reads a list or a trade each one a setting since replaced still held, on a row of its own on the run log (see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced): the market gate on the night's breadth, the trend and strength gate, the pullback, the trigger where it first fired within the arrival window, the trade read from the ladder's first tranche, from the swing trade at the nearest bands and from section 10's plan for it, and the exclusions, storing every answer with the values that decided it and ranking the names passing, which are the pullback family's, the estimates of each member a registered rule reading them passes on everything else asked for once a member before any verdict is written (see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night), from 21.4 each member's business state off the SEC's facts as first filed read once through the ledger's catalogue where a registered rule reads it and handed to that rule's verdict (see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records), from 21.6 the estimate trend of every member of the three indices asked once a night, a page of symbols a request, and kept for the ledger, a failure named on the step's row while the step goes on (see: The night asks every member's estimate trend once a night in requests of a page of symbols), and record the night's session as listed by the swing filter once the rows are stored (see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it); then evaluate every member under each other setup family, on the market check the filter stored, storing every answer with the values that decided it and, from 17.13, keeping and ordering the S&P 500's breakout's and drift's passing members by the hooks an approval stored for the family, with the exit it names beside each pick (see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none), and from 20.4 handing each drift setup's print its release under every reading version a standing rule names, read through the one reader of the release readings and none under a version whose history read is not complete, so the night reads the local model's stored readings and calls no model (see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn); then draw the page's list from what each setup family passed, the families in the page's order and each family's names in its own, from 17.14 the pullback's kept and ordered by the hooks an approval stored for it with the exit they name beside each pick (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources), at most five a family, a stock once and none whose trade from any family of any index is still open, and record the session as one the families drew (see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night) (see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order); then end each registered family rule's earlier trades whose closes reached their stop, their target or their cap, write the benchmark of each whose cap's sessions have passed, and list tonight's for each rule, at most five, none it holds a trade on still open (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end); then carry each sector heavyweight held to tonight's close, in the page's book and in each registered rule's own, sell one whose stock left the index at its last close as a member and, where the setting reads it, one closing under its 200-day average, and on the first night of a month read each sector's largest companies by their values as they stood, their returns against the sector's and their betas, sell each holding the rule would no longer buy and buy each leader it does not hold, reading no market check and waiting for a night the store holds the closes a rebalance reads, and sell each holding of a retired rule's own book at the close of the session it was retired on (see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need) (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut); then, from 21.4, read the S&P 500 for the fundamentals-first family only while a page trade of the family's stands open on it, walking that trade to its end, no member answering under the family on any index (see: Business first leaves the night at the one move of the pins, its rows and record kept and its one open trade run out under its own plan); then, from 23.10's second part, ask the provider for the reported quarters of the members due, one request for a member's fundamentals and one for three years of its closes where the answer is stored: every member once at the start, at most 260 a night; a member on the first night after it reports; a member whose new quarter the answer does not yet carry on each of the five nights after and weekly after that; and a member joining the index on its first night; bounded by its own limit and by the day's allowance and never by the night's deadline, on its own row, and asking nothing on a night run again for an earlier session (see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted) (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest); then read the S&P 400's and 600's provisional rules by the sweep's own code over each index's own members, its swing lists closed together on its own breadth, storing every member's answer, drawing each index's list with none whose trade on any index's list is still open, ending and keeping its trades, and carrying and rebalancing its sector heavyweights, and read each rule registered on an index at its own settings the same way, its list closed on the breadth and at the floor it states, a drift rule naming a reading version handed its setups' releases as the S&P 500's are, a drift rule stating the entry bought on its first close below the close before it within ten sessions of its reaction and one stating the revenue level reading its quarters as first filed before the session before the night, a family's live rule drawing its list in the provisional rule's place and the rule its freeze kept in the background drawing none, each swing rule keeping its own list and trades and each heavyweights rule its own book, a retired rule's open trades walked to their own exits and a retired book's holdings sold at the close of the session it was retired on (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own) (see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose) (see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone) (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step) (see: A retired rule's open positions are ended on every index, a book's holdings sold at the close of the session it was retired on and a swing rule's trades walked to their own exits); then read the short-term dip over every member of the S&P 500, 400 and 600 holding a bar on the night, by its own functions over their stored bars and at its own market setting, storing every member's answer with the values that decided it, drawing each index's list last among the swing families with none another family listed tonight on that index nor one whose trade from any family of any index is still open, and keeping its trades and walking each to its exit at the next open, or from 27.2b, once the operator has stopped the strategy, doing none of it and ending each trade and order it still holds at the first open after the stop, a failure in an index's part named on its own row while the night goes on (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on) (see: The short-term dip buys a stock in an uptrend after a sharp drop no report caused and sells the bounce within days) (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades) (see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close); then write a card for each stock every index's families listed and each stock its books bought, the checklist's lines read from the rows the step stored with the rule's record and the card's values and what could hit the trade, a failure in an index's cards named on its own row while the night goes on (see: A pick's card advises on the trade and removes no pick, and code computes every figure on it); then write every standing rule's night on each index, live or variant, its listed count, its funnel and its empty stretch against its mark, the swing filter variants' own picks walked and kept, and the members forming a breakout under each breakout rule, a failure in an index's part named on the stage's row while the night goes on (see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight) (see: The forming list advises and never lists a stock); then read each live rule's periods that have closed with every unit in them settled against the reference of the newest tester run on its index, writing each once and flagging a rule two counted periods running under its floor, a failure named on the step's row while the night goes on (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running); then follow each trade the operator took over the stored closes under its rule's own management and write the operator's record, a failure named on the follower's own row (see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then).")] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the listings and before the facts, writes a row for every member, and records its session as listed by the swing filter; and it reads the S&P 400's and 600's provisional rules after the S&P 500's books under a stage of its own, one night row an index, and from 21.4 the night reading the S&P 500 for the fundamentals-first family only while a page trade of the family's stands open on it, a night over a constructed store writing no S&P 500 row and no answer under the family on any index",
            ByNight),
        [CheckReach.Key("15.10 Run", "The shape clock, the ordinary nights under the open filter version against the sixty the calibration waits on")] = new Scoped(
            Verdict.Pass,
            "the ordinary nights under the open version, or with none open the nights under section 17's values counting toward nothing, are read back off the page against a count worked by hand over constructed nights",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, every event night with what made it one")] = new Scoped(
            Verdict.Pass,
            "each event night is named with the gate or reason that flooded it, its share and its median, or the index's volume ratio, read back against the test's own classification",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, each gate's median count through it against its band")] = new Scoped(
            Verdict.Pass,
            "each gate's median count through the funnel over the ordinary nights is drawn whole beside its band, read back against a median worked by hand, an event night read by none",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, the list's median size against its band")] = new Scoped(
            Verdict.Pass,
            "the list's median over the ordinary nights is drawn whole beside its band, read back against a median worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, drawn as not yet measured until the trigger")] = new Scoped(
            Verdict.Pass,
            "until sixty ordinary nights are stored under an open version every median is marked not yet measured, and after it is not",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, said at the top of the page once the trigger is crossed")] = new Scoped(
            Verdict.Pass,
            "once the trigger is crossed a line at the top of the run page says the shape calibration is due, and before it the page carries none",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape clock, each reason's share of the index as context")] = new Scoped(
            Verdict.Pass,
            "each reason's share on the night and its median over the ordinary nights are drawn as context, read back against shares worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What the two clocks can do")] = new Scoped(
            Verdict.Pass,
            "the region opens with the sentence the code holds once, read off the page and off section 13.8 and the two found to be one sentence",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights run for the session the clock fell on against five")] = new Scoped(
            Verdict.Pass,
            "the nights run for the session the clock fell on that closed, counted off the run log against five, a night run by hand for a named session not among them",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the research passes carrying a recorded cost against twenty")] = new Scoped(
            Verdict.Pass,
            "the research passes carrying a recorded cost, counted as the operational header counts them, against twenty",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights the version step replayed both kinds against five")] = new Scoped(
            Verdict.Pass,
            "the nights the version step replayed a merge distance version and another rule's, read off the step's own line, against five",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the resolved event-book setups against 250")] = new Scoped(
            Verdict.Pass,
            "the event book's resolved setups against 250, the line saying no stage scores one yet",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights of trend labels under the third trend version against sixty")] = new Scoped(
            Verdict.Pass,
            "the nights of trend labels scored under the version whose new label holds more than one night, since its window opened, against sixty",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Event volume ratio")] = new Scoped(
            Verdict.Pass,
            "a night whose median volume ratio is at the constant is an event night and one a hundredth under it is not, over constructed nights",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Shape calibration nights")] = new Scoped(
            Verdict.Pass,
            "sixty ordinary nights under an open version cross the trigger, fifty-nine do not, and none counts before a version is open, over constructed runs",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Gate bands")] = new Scoped(
            Verdict.Pass,
            "each gate's row carries the band the constants hold, drawn beside its median on the run page",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "List band")] = new Scoped(
            Verdict.Pass,
            "the list's row carries the band of 1 to 9 the constants hold, drawn beside its median on the run page",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape proposal, each gate's setting held and proposed with its median count and the list's under each against their bands")] = new Scoped(
            Verdict.Pass,
            "each gate's setting held and proposed, its median count under each, its band, and the list's two medians and band are read back off the run page against a proposal worked out by hand over constructed nights",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape proposal, every gate no value in its range brings inside its band named as a finding")] = new Scoped(
            Verdict.Pass,
            "the gate no value in its range brings inside its band is drawn as a finding in the proposer's own words, read back against the constructed nights' answer",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The shape proposal, beside it the non-empty blocks approving one of its moves on the Loop page would restart")] = new Scoped(
            Verdict.Pass,
            "the live filter's non-empty blocks are drawn beside the proposal against a count worked by hand, and read off the page they are the count the night restarts as it opens an approved move's version, the command's acceptance refused with nothing changed",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Shape proposer")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the proposals it inserts, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Shape proposer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Shape command")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the versions and decisions it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Shape command")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Shape proposals")] = new Scoped(
            Verdict.Pass,
            "one row per proposal carrying the settings held and proposed, each lever, the list's medians and the findings, written at the trigger and not before, and its decision written by the command alone, over constructed stores",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Shape lever ranges")] = new Scoped(
            Verdict.Pass,
            "over constructed nights whose right settings are worked out by hand, the proposer moves each gate to the value in its range nearest the one held that reaches the band and names the gate its range cannot reach, and the ranges the row states are the ones the proposer holds",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Shape acceptance bound")] = new Scoped(
            Verdict.Pass,
            "the ruled settings open the first version restarting nothing, the first acceptance while a live candidate stands states nothing, and a later one is refused without the page's count and at another with nothing changed and accepted at it; and `read-surface` reads that count off the run page beside the proposal and holds the command's refusals and its acceptance to it",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A shape proposal rejected")] = new Scoped(
            Verdict.Pass,
            "a rejection writes the decision, when and why on the proposal's row and nothing else, a second decision is refused, and the next proposal for the version waits on sixty more ordinary nights, over constructed stores",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The night's checkout is off main or holds a commit the remote's main lacks")] = new Scoped(
            Verdict.Pass,
            "the script's check mode over temporary repositories off main, holding a commit the remote's main lacks, clean, edited with a stray file, and behind the remote's main, the refusal file read back with its reason, the rest of a night run from the night's own commit, and the refusal drawn on both pages by `read-surface`",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Count the ordinary nights stored under the open filter version and, once they reach sixty, propose for each gate the one setting that brings its median count inside its band, writing one proposal for the version and stating the crossed trigger on the night's run log; nothing proposed is applied until the operator's command accepts it.")] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the swing filter and before the facts, and it writes a proposal at the trigger and none before",
            ByNight),
        [CheckReach.Key(LimitsTable, "Trigger arrival window")] = new Scoped(
            Verdict.Pass,
            "a trigger first fired tonight, one session back and two sessions back passes, one that fired on every session of the window and the one before fails, and a session the answer turns on that stored no result fails and is named, over constructed sessions, and the constant the row states is the one the gate reads",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The swing family")] = new Scoped(
            Verdict.Pass,
            "each of the six fires on its own side of every setting it moves and not a step past it, over constructed members, the family's command writes the six at one instant, and the constants the row states are the ones the family is registered with",
            ByExpectations),
        // 12.7's: the edge half, the near misses and section 17's two outcomes of the swing plan.
        [CheckReach.Key("15.10 Run", "The edge clock, each swing family candidate's non-empty blocks against the 8 its first look is read at")] = new Scoped(
            Verdict.Pass,
            "each candidate's non-empty blocks are read back off the run page against a count worked by hand over constructed nights, and over nine constructed closed blocks the rendered region draws nine of 8",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The edge clock, its resolved setups")] = new Scoped(
            Verdict.Pass,
            "each candidate's resolved setups are read back off the run page against the stored outcomes of the rows it fired on, worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The edge clock, its share against its planned break-even and calibrated null from the floor on and nothing below it")] = new Scoped(
            Verdict.Pass,
            "below the floor the page draws no share and the words that it is withheld, and over nine constructed closed blocks the rendered region draws the share, the planned break-even and the calibrated null worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The edge clock, that the first look can retire or leave a candidate and never promote one")] = new Scoped(
            Verdict.Pass,
            "the sentence the region states is read off the page with the sessions of the first look, which the arithmetic takes from the looks and the block and cap lengths",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The edge clock, that from 19.7 no look promotes one and a rule changes only through the monthly test with the operator's approval or on the operator's own word")] = new Scoped(
            Verdict.Pass,
            "the sentence saying a look promotes nothing and a rule changes only through the monthly test with the operator's approval or on the operator's own word is read off the page, with no promotion's sessions drawn",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The edge clock, each variant with the filter version it was defined against and the settings the live filter has since moved")] = new Scoped(
            Verdict.Pass,
            "each variant names version 1, and after an acceptance moves the strength floor it names the setting moved while the live filter's new candidate names version 2, read off the page; the open version's settings rewritten under the rows change no figure the half draws, which reads the stored rows and recounts nothing",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Near misses, the setups the filter admitted")] = new Scoped(
            Verdict.Pass,
            "the admitted rows are counted off the run page against a constructed night's rows, and over nine constructed closed blocks the rendered group draws its share worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Near misses, beside each gate and each exclusion the setups it alone rejected with every other gate passing")] = new Scoped(
            Verdict.Pass,
            "each gate's and each exclusion's group is counted off the run page, a row failing two gates in none of them",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Near misses, each group against its own planned break-even and calibrated null")] = new Scoped(
            Verdict.Pass,
            "the rendered groups draw their share against their own break-even and bar worked by hand over nine closed blocks; the arithmetic over a constructed population with known outcomes is `fixture-expectations`'",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Near misses, every figure withheld below the block floor")] = new Scoped(
            Verdict.Pass,
            "every group below the floor draws the words that it is withheld and no share, on the run page and in the rendered region",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Swing plan outcome")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed bars, the plan entered at the night's close wins, loses and runs out at the cap on both sides of it, the filler writes both horizons for every row carrying a plan and none for a row with none or one whose close sits outside its range, and the constant the row states is the one the scorer caps at",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Twenty-session outcome")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed bars, a target reached on the twentieth session is a win and one reached on the twenty-first is unresolved at the twentieth, and the constant the row states is the one the scorer caps at",
            ByExpectations),
        // The 12.2 correction's: section 17's plan clear of the noise, the plan the live trade gate reads.
        [CheckReach.Key(LimitsTable, "Swing trade plan")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed members, the stop at the setup band's low edge at one typical move below the entry and at the next support band's under it, the target at the band two typical moves above and not at one under it, the fixture's eight name-nights held to a derivation outside the repository, and the constants the row states are the ones the plan reads",
            ByExpectations),
        // 12.6's: tonight's list switched to the filter, the evening before the switch drawn as it was listed,
        // the rule's store, the run page's overlap and section 18's two rows.
        [CheckReach.Key("15.7 Tonight", "Night header, names the swing filter listed")] = new Scoped(
            Verdict.Pass,
            "the header states how many names the swing filter passed on an evening it listed, with the fired count beside it as context, read back off the page against the store's gate rows over a constructed night of forty passing, and an evening before the switch states the fired count alone",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, one row per name on the list")] = new Scoped(
            Verdict.Pass,
            "on a constructed night of forty passing the list draws the twenty first in the filter's order and no name that did not pass, read off the page against the store's gate rows in both directions, and a member the filter did not pass is drawn on no row whatever it fired",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, ordered by the state its reported quarters give it and within a state by the swing filter's reward to risk then strength then band strength")] = new Scoped(
            Verdict.Pass,
            "the rows' order is read off the page against an order worked by hand over constructed rows tied on the reward to risk and on strength, so each key of the order is the thing read, and over a constructed night holding one name in each state drawn improving, steady, the two reading no state, then deteriorating, whatever the filter's own rank",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, a line naming the rule that listed the evening")] = new Scoped(
            Verdict.Pass,
            "the line names the swing filter on an evening the store records as its own and the reasons on an evening it records nothing for, read off the page over both",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, the gates with the values that decided them")] = new Scoped(
            Verdict.Pass,
            "each drawn row carries its rank, the setup's family, the session its trigger arrived on, the plan its trade gate read with the reward to risk and the stop's distance, and each gate with why, read back off the row against the stored gate row",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, drawn as it was listed")] = new Scoped(
            Verdict.Pass,
            "an evening the store records no rule for is drawn by the names that fired in their order with the rule named, while its gate rows hold names that passed, which the page does not draw",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The list from night to night, how many of the night's names were on the list the evening before")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed evenings, the evening before read by its own rule, read back off the run page",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The list from night to night, how many at least once over the five evenings before")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed evenings with a name listed only on the sixth evening before, which the five do not count and the twenty do, read back off the run page",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The list from night to night, how many over the twenty evenings before")] = new Scoped(
            Verdict.Pass,
            "worked by hand over constructed evenings, each read by the rule that listed it, so a name that fired on an evening before the switch counts and one that fired on an evening the filter listed without passing does not, read back off the run page",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "List rules")] = new Scoped(
            Verdict.Pass,
            "the night records the filter's session once the filter has stored its rows and not where it stored none, a session drawn again is recorded by the night that drew it last and an earlier session keeps its own, over constructed stores and the fixture's night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The market gate closed on a night")] = new Scoped(
            Verdict.Pass,
            "a constructed night whose market gate closed draws no row and the line with the night's breadth and the gate's floor, and one whose breadth is not available the line saying so, read off tonight's page, the header's count 0, and close to a buy point drawing the members short of the market alone beneath its one line; the night asking for no report and saying why on its row is `nightly-run`'s",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "No name passed the swing filter on a night")] = new Scoped(
            Verdict.Pass,
            "a constructed night no name passed draws the line with how many reached each gate, worked by hand, read off tonight's page; the night asking for no report and saying why on its row is `nightly-run`'s, over the fixture's night, on which no member passes",
            ByReadSurface),
        // The 12.2 correction's two rows for the Past picks screen, now Accounts' statement and a stock's own page.
        [CheckReach.Key(FailureTable, "No trade listed yet")] = new Scoped(
            Verdict.Pass,
            "a statement whose accounts hold no trade draws each at what it started with and adding up, and the open and closed trades each one line with no table",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A trade whose outcome row is missing")] = new Scoped(
            Verdict.Pass,
            "a trade with no forward return row is drawn on its stock's page with its plan, counted as picked and in no status, its status and its trade line saying no outcome stored with no dot, and no result",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A still open trade whose outcome row is missing")] = new Scoped(
            Verdict.Pass,
            "a stock listed again inside the cap of a trade with no outcome row stands on Still open saying no outcome stored and read as open until its sessions run out, its listing marked on Past picks, and one listed again past the cap is a trade of its own",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Peer return window")] = new Scoped(
            Verdict.Pass,
            "a return is taken over sixty sessions and a series one short of the window and the close it is measured from has none, over constructed bars, and the constant the row states is the one the reading uses",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Peers drawn")] = new Scoped(
            Verdict.Pass,
            "a constructed group of sixteen others draws ten, the member sharing the name's industry and nine of the thirteen tied, and the constant the row states is the one the choice reads",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Peer likeness floor")] = new Scoped(
            Verdict.Pass,
            "sixty-one closes share sixty daily returns with the name and read a likeness, and sixty share fifty-nine and read none with the count, over constructed closes, and the constant the row states is the one the reading uses",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Peer readings")] = new Scoped(
            Verdict.Pass,
            "one row per name carrying the session, the group, the year's high, the distance below it, the return, the bars and the members its table draws with each one's likeness, each read back off the store the fixture's replay wrote against figures worked by hand from the captured bars",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "peers")] = new Scoped(
            Verdict.Pass,
            "each fixture name's two readings and the bars they rest on are diffed against an expectation worked by hand from the captured bars through the replay's own rules rather than frozen from a run",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Event session share")] = new Scoped(
            Verdict.Pass,
            "a gate or reason whose median share over every night in the window is below the share the constant holds marks a night where it passes or fires for more than it, and one above it every night marks none, over constructed nights",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Group floor")] = new Scoped(
            Verdict.Pass,
            "an industry of five other members is the group and one of four gives way to the sector, over constructed members, and the constant the row states is the one the rule reads",
            ByExpectations),
        [CheckReach.Key("15.15 Queue", "Outstanding")] = new Scoped(
            Verdict.Pass,
            "every request nobody has started is drawn in this region and no other, read back off the page against the store in both directions, oldest first",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "Being written")] = new Scoped(
            Verdict.Pass,
            "a request the worker has claimed is drawn here with the pass it is running under, and carries no control to take it out",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "Settled")] = new Scoped(
            Verdict.Pass,
            "what each request came to is drawn with the reason where there is one, a withdrawn request among them, because nothing is deleted and what was asked for is still read, and from 19.6 a row a stock and New York day with its newest request's outcome and how many were asked, worked by hand over constructed requests across midnight in New York, on the window's first day and the day before it behind the link, and read back off the route",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "Take it out")] = new Scoped(
            Verdict.Pass,
            "the control is drawn on an outstanding request and on no other, names the request by the instant it was asked at, and the press is refused once the worker holds it with the refusal naming the state that refused it",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "When each will be written")] = new Scoped(
            Verdict.Pass,
            "every request drawn carries when its pass starts or started and ends or ended, read back off the page against a computation of the test's own: now, the end of a peak window, from the 19.6 correction of 2026-10-14 the next off-peak run five minutes after a window ends for a queue of the night's requests alone with nothing being written and not where a press's request is among them, and after the requests ahead of it on the median of the finished passes, which names how many, with a store holding none saying it cannot estimate, and from 19.6 each instant in New York's time marked ET on both sides of the change of 2026-11-01, the instants asked at and settled at among them and no instant on the page in another form, none in UTC",
            ByReadSurface),
        // The 9.2 correction of 2026-10-03, a drain that stops on an error, as the four parts its row states.
        [CheckReach.Key("15.15 Queue", "A drain that stopped, the newest drain that stopped on an error outside a pass")] = new Scoped(
            Verdict.Pass,
            "of two drains that stopped after the newest pass, the newer drawn and the older not, and a failed row of another stage newer than both drawing nothing, read back off the queue page over a constructed run log",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "A drain that stopped, the time it started in New York's time and the error it stopped on")] = new Scoped(
            Verdict.Pass,
            "the instant the drain started stated in New York's time, and the error's type and words, read back off the queue page against the row",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "A drain that stopped, stated above the requests until a pass starts after it")] = new Scoped(
            Verdict.Pass,
            "drawn above the requests' regions while no pass's row starts after it, and not drawn once a pass of a later drain started, read back off the queue page",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "A drain that stopped, nothing where no drain stopped")] = new Scoped(
            Verdict.Pass,
            "a store whose drains never stopped, holding a pass that ended on an error, draws nothing of it, read back off the queue page",
            ByReadSurface),
        [CheckReach.Key("15.15 Queue", "Which lane would write one")] = new Scoped(
            Verdict.Pass,
            "the head of the page states the lane in the operator's two words and carries no model's name, the local choice is drawn with no control on it at all, and what it waits on is stated on the screen a reader decides on rather than on the element alone",
            ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Researched")] = new Scoped(
            Verdict.Pass,
            "every name holding an accepted section besides the key under each figure is listed on its own route with the day its newest one was written and how many it holds, a name holding the key alone is not, and the masthead's search and the universe table carry the same day",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A pass as it runs")] = new Scoped(
            Verdict.Pass,
            "the line states the step the pass's own rows are on and how many sections the name holds, saying the pass has started before its first row lands and that it has ended when its own row does, read for the run the page was handed and never for an earlier pass, and the page asks again and redraws as each section lands",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The numbers snapshot")] = new Scoped(
            Verdict.Pass,
            "the name page's numbers open on twelve rows of the newest filing, each drawn at the places it is read at with the stored value whole on its element and what it is measured against beneath it, read back against the stored payload by a query of the test's own; the five quarters stand under their own heading; management's passage is folded and drawn a point to an item that joins back into the passage as filed; the other filed tables are folded each under its own heading, the segments with each group's label once over its lines and a line filed with a colon and no figure drawn as a heading; and no provider is named in the page's words",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Regenerate Report")] = new Scoped(
            Verdict.Pass,
            "the control is offered where research stands or has gone stale and no pass has run on the day the page is read, and not on the day one ran, nor where none is written, nor while the cap has paused research, under the masthead beside the report's standing and in the research region at the foot, each after the cost; a press carrying it writes a request holding the ask, read back off the store by a query of the test's own, and the drain hands that request's pass the rewrite, read off the verb it runs",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, close")] = new Scoped(
            Verdict.Pass,
            "the last stored close, read back off the strip's own attribute against the bar the store holds",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, market capitalisation")] = new Scoped(
            Verdict.Pass,
            "the figure the provider files for the whole company, stored on the newest filing's row because a price moves every session, and stated as not on file for a name holding none",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, the year's high and low with the sessions they were made on")] = new Scoped(
            Verdict.Pass,
            "the highest high and the lowest low of the stored year up to the night, chosen as prices with the newer of two equal ones taken, each with the session it was made on, holding the night's close between them",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, next earnings date")] = new Scoped(
            Verdict.Pass,
            "the next dated event the calendar holds on or after the last stored session, which says the date is not on file rather than drawing a blank",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, the multiples")] = new Scoped(
            Verdict.Pass,
            "the stock's one trailing multiple as the rest of the page states it, the scorecard's as filed with the SEC where it holds one, the night's reading of the provider's quarters otherwise and the provider's own only where neither is read, each named by where it came from, and the provider's forward multiple named as its own",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, the averages")] = new Scoped(
            Verdict.Pass,
            "the three moving averages the indicator engine wrote for the last stored session, each as its own attribute, with a reading the window was too short for stated as none rather than as a zero",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fact strip, momentum and the typical daily move")] = new Scoped(
            Verdict.Pass,
            "the four momentum readings and the typical daily move, on the same terms as the averages",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, the level chart")] = new Scoped(
            Verdict.Pass,
            "the region draws the level chart with its bands",
            ByReadSurface),
        [Reading.ReadSurface.ChartAveragesPart] = new Scoped(
            Verdict.Pass,
            "a name given a pull draws its averages over the sessions the pull fills and names the pull beneath the chart, and a name with none draws its 200-day line from its 200th session and says why, read off the rendered page over the fixture's night",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, the volume profile beside it on the same price axis")] = new Scoped(
            Verdict.Pass,
            "the profile is drawn against the chart's own price axis",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, the momentum panel beneath")] = new Scoped(
            Verdict.Pass,
            "the momentum panel is drawn beneath the chart with its neutral rules",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, the level summary table with each band's members and dates")] = new Scoped(
            Verdict.Pass,
            "the summary table carries each band's members and their dates",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, a lettered tag beneath each report's session and each ex-dividend date saying what it marks beneath the pointer")] = new Scoped(
            Verdict.Pass,
            "each stored reaction's session carries an R tag and each kept ex-dividend date and each step the bars show before the first kept one a D tag, each with its title, read off each fixture name's served page against the store and over constructed closes",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The chart, the year's biggest moves numbered on their last sessions as the table of moves numbers them")] = new Scoped(
            Verdict.Pass,
            "the chart carries a numbered circle on each stored move's last session by its rank, linking to its row, read off each fixture name's served page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the plan column mark")] = new Scoped(
            Verdict.Pass,
            "the region draws the plan column",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the tranche table with conditions and stops")] = new Scoped(
            Verdict.Pass,
            "the tranche table carries each tranche's condition and its stop",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the exit table with actions")] = new Scoped(
            Verdict.Pass,
            "the exit table carries each exit and what it does",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the earnings setups")] = new Scoped(
            Verdict.Pass,
            "the earnings rule's setups are drawn where the plan states them",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the sizing arithmetic")] = new Scoped(
            Verdict.Pass,
            "the worked sizing example is drawn from the risk budget the reader chooses",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, each tranche as an equal share of a full position with the price it is carried at and its stop")] = new Scoped(
            Verdict.Pass,
            "CVX's plan of 2026-10-09 draws three tranches of 1/3 each at the midpoint of its zone with its stop, the line beneath saying the three make the whole position, read back off the table against figures worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, its risk and its reward to risk to each traded exit with the top one named where the trail begins")] = new Scoped(
            Verdict.Pass,
            "the risks 9.0391 and 12.56855 and the reward to risk 1.4271 and 1.6668 to 217.78, the column naming it where the trail begins, read back off the table against figures worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, a tranche with no band beneath it stating no risk")] = new Scoped(
            Verdict.Pass,
            "CVX's third tranche, which no band sits beneath, states no stop, no risk and no reward to risk, and draws no bar",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, a bar of each reward to risk")] = new Scoped(
            Verdict.Pass,
            "each tranche stating a risk draws a bar to each traded exit of its reward to risk on one axis from nought with a rule at one, the top exit marked where the trail begins, and a plan with none saying so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The plan, the trail in the words of its rule")] = new Scoped(
            Verdict.Pass,
            "the plan draws the trail in its rule's words with the share the top exit holds on it, and a plan placing no tranche draws none",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, the table of the biggest moves")] = new Scoped(
            Verdict.Pass,
            "every stored move is drawn with its session, its span and its change, counted off the markup",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, what ran")] = new Scoped(
            Verdict.Pass,
            "every stage the night's run log carries is drawn, in the order they ran, with a command run by hand that day drawn as run by hand, left out of the night's stage time and never listed among the stages that failed, and a day holding only such a command never the night the page opens on",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, the instant each stage started and how long it took")] = new Scoped(
            Verdict.Pass,
            "the instant and the elapsed time are drawn from different values, on the cells as well as the attributes",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, model calls")] = new Scoped(
            Verdict.Pass,
            "each stage's model calls are drawn from the row rather than from a constant",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, network requests")] = new Scoped(
            Verdict.Pass,
            "each stage's request count is drawn from its row, over a night where they differ",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, spend")] = new Scoped(
            Verdict.Pass,
            "each stage's spend is drawn from its row",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Operational header, what each stage said about itself")] = new Scoped(
            Verdict.Pass,
            "the stage's detail is drawn in a cell rather than behind a pointer",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Reason records, the resolved count")] = new Scoped(
            Verdict.Pass,
            "a setup is counted against every reason that fired on the night it was listed",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Reason records, one row per reason with the reason track mark")] = new Scoped(
            Verdict.Pass,
            "one row per reason, each carrying the reason track mark",
            ByReadSurface),
        // 8.1. The setups whose price never reached the entry the plan named, in
        // their own column beside the resolved count and outside every rate.
        [CheckReach.Key("15.10 Run", "Reason records, the never-entered count")] = new Scoped(
            Verdict.Pass,
            "the setups a reason fired for whose price never closed at or below the entry zone's top edge, counted in a column of their own and in neither the resolved count nor any rate, read off the rendered row",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Harness, passed")] = new Scoped(
            Verdict.Pass,
            "the passed count is drawn from the phase report and never summed with the others",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Harness, failed")] = new Scoped(
            Verdict.Pass,
            "the failed count is drawn separately",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Harness, unexamined")] = new Scoped(
            Verdict.Pass,
            "the unexamined count is drawn separately from out of scope",
            ByReadSurface),
        // 8.6, the rule versions. One claim ends and six arrive, being the
        // scorer's catalogue and matrix rows, the two store rows, the nightly
        // step and the bound.
        [CheckReach.Key(LimitsTable, "Frozen measurement windows, a rule")] = new Scoped(
            Verdict.Pass,
            "a whole recorded night over a live window whose rule moved inside it stops at the version step naming the rule, with nothing scored and no close, and once the windows are closed with their evidence and opened again the next night keeps the closed rows as they were opened and scores under the new windows alone",
            ByNight),
        [CheckReach.Key(LimitsTable, "Frozen measurement windows, threshold")] = new Scoped(
            Verdict.Pass,
            "a reason's record, its track and its verdict count a fired reason only where its row stores the threshold the code carries, a row under another or under none counting toward nothing and staying stored, and every numeric threshold a reason is evaluated under is written onto its rows under its own name",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Rule version scorer")] = new Scoped(
            Verdict.Pass,
            "the class declares each store it reads, the versions it reads and writes, the scores it writes and drops, and the run log it appends to, reconciled against its row's cells and against SCHEMA's ownership; and the verb the row says a window opens and closes through is one the worker dispatches, names in its help and the runbook shows",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Rule version scorer")] = new Scoped(
            Verdict.Pass,
            "its row is read against the declaration cell by cell with the blanks included, the version columns filled and every store it does not touch left empty",
            ByAccess),
        [CheckReach.Key(StoresTable, "Rule versions")] = new Scoped(
            Verdict.Pass,
            "a window carries its rule, version, parameters, their hash with the code version, and the instant it opened, and a closed one carries when it closed, the evidence it was closed on and, for a replacement, the version the same write opened, with every other column as it was opened with, read back off a migrated store and off the fixture's version commands; a close without evidence is refused; and a window is refused at a value its replay would not apply as given or at its rule's live values, with nothing written and the refusal on the run log",
            ByRules),
        [CheckReach.Key(StoresTable, "Version scores")] = new Scoped(
            Verdict.Pass,
            "a score carries the name, the night, the rule, the version, the window it belongs to and the plan that version produced, flagged in sample for a session on or before the New York date its window opened on, read back off a migrated store and off the fixture's version commands; each version's plan over the fixture matches the plan worked by hand; a backfill replays only a night the store computed, at that night's own price scale, and keeps every score already stored; and a score is dropped one year back from the newest stored session and kept at it, whatever night is scored",
            ByRules),
        [CheckReach.Key(StoresTable, "Version blocks")] = new Scoped(
            Verdict.Pass,
            "a block carries its rule, its version, the window it belongs to, the session that window's blocks are counted from and, over that block, each side's excess and setup count with the two pairs of sums, read back off a store the scorer froze; every field a record exposes is derived from those rows alone, a record reaches its floor over a store the retention has already emptied behind it, a block's sums and its window's origin do not move once the rows they were computed from are gone, and a block past the last look is never written",
            ByTrendVersions),
        [CheckReach.Key(NightlyRunSteps.Heading, "Replay tonight's name-nights under every open version of each ladder rule from the stored bars, and store the plan each version produced, flagging as in sample any score for a session on or before the New York date its version's window opened on so it counts toward no record (see: A version's score counts only for a session after the New York date its window opened on). This makes no request: the bars are already stored, so a version costs the ladder arithmetic run again and, for a version of the merge distance, the level arithmetic as well. A live rule whose parameters or code have moved while a window measuring it is open stops the night at this step and names the rule (see: A registration restarts only the registered rule's own record).")] = new Scoped(
            Verdict.Pass,
            "the step runs after every stage of the arithmetic it replays and before the close, writes a score per name per open version from stored bars flagged in sample for a session on or before the New York date its window opened on, and stops the night naming the rule where a live rule moved inside an open window",
            ByNight),
        [CheckReach.Key(LimitsTable, "Rule versions scored at once")] = new Scoped(
            Verdict.Pass,
            "the window past each rule's cap is refused and one below is admitted, live windows counted, with a version refused beside no live window; the fullest register the caps admit is projected from the night's own stage durations, read off the row, and held inside the deadline the night is bounded by; and `nightly-cost` runs a recorded night at one version and at the fullest register and finds the same requests on every step of both, counted off the feeds, none on the version step, and a score per version per name",
            ByRules),
        // 8.5, the reason verdicts. Nine claims end here and one arrives, being
        // section 17's significance threshold row.
        [CheckReach.Key("15.10 Run", "Reason records, the share that reached target before stop")] = new Scoped(
            Verdict.Pass,
            "the share is drawn with its denominator and its break-even, never one without the others, and only where the verdict was not withheld, over the resolved setups that set a bar with that set's own count as the denominator, read off the region's markup over populations holding unresolved setups and losses that set no bar",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Reason records, the break-even those setups demanded")] = new Scoped(
            Verdict.Pass,
            "the mean bar those setups set is drawn beside the share it is compared with, over the wins and losses that set one rather than over every resolved row or any unresolved setup",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "Below the minimum")] = new Scoped(
            Verdict.Pass,
            "a dashed outline carrying the count of resolved setups that set a bar against the floor the verdict named as short, and no rate, on the run page and on tonight's list, asserted at 249 of 250 and at 300 over 59 of 60 sessions, and over losses that set no bar and unresolved setups on sessions of their own, which fill neither floor",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the share that reached the target before the stop")] = new Scoped(
            Verdict.Pass,
            "the share is drawn on the run page's cell and in tonight's reason span for a reason whose verdict was not withheld, read off the markup at 50 per cent of 300 and at 60 per cent of 250 with six losses that set no bar beside them",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the number resolved")] = new Scoped(
            Verdict.Pass,
            "the denominator drawn with the share is the count the share was computed over, the resolved setups that set a bar, rather than the row's own resolved column, and a population where the two differ draws the first and never the second",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the break-even those setups demanded")] = new Scoped(
            Verdict.Pass,
            "the mean bar is drawn beside the share it is compared with, read off the run page's markup at 33.5 per cent and tonight's reason span at 40 per cent",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, always the three together")] = new Scoped(
            Verdict.Pass,
            "the three arrive on one cell or none of them does: over three records, one clearing both floors and two short of one each, exactly one cell carries a rate and the other two carry the count against the floor that is short; and on tonight's list a reason whose verdict was not withheld carries the share, the count and the bar in its one span while one short of a floor carries the count alone",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "Unresolved setups")] = new Scoped(
            Verdict.Pass,
            "the unresolved segment is its own and never folded into the rate, the tail or either floor: thirty unresolved setups that would turn a clearing verdict if read as losing draws leave the share, the tail and the sessions as they were, and the win and loss split is withheld from the mark under the verdict's own answer",
            ByReadSurface),
        [CheckReach.Key("15.11 How a reason's record is displayed", "Never shown")] = new Scoped(
            Verdict.Pass,
            "no single number with no denominator and no bar is drawn beside a ticker on any route, which the tonight and universe pages are read for",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A condition has fired but nothing has resolved yet")] = new Scoped(
            Verdict.Pass,
            "a reason that fired and resolved nothing draws its count of nought against the minimum inside the dashed outline rather than an empty cell, so the state is readable as nothing resolved rather than as nothing measured",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Reason record display")] = new Scoped(
            Verdict.Pass,
            "the three states of section 15.11 are each drawn over constructed counts, on the run page and on tonight's list, and the record is beside the reason there and beside no ticker on any route",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Minimum resolved setups")] = new Scoped(
            Verdict.Pass,
            "no verdict of any kind appears below 250 resolved setups that set a bar or below 60 distinct listing sessions they arrived on, asserted at each boundary and one either side and over every population either side of each floor holding losses that set no bar and unresolved setups that would fill a floor if counted, with a withheld verdict never drawn as one that failed and the count drawn beside every withheld verdict; and the higher floor a live condition's retirement waits on is the constant section 17 and the runbook state, which no page computes and which is read against the resolved count drawn beside the reason",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Significance threshold")] = new Scoped(
            Verdict.Pass,
            "the exact one-sided tail matches four cases worked by hand, including one where no two break-evens agree so a binomial at any single value differs, the binomial at the mean is asserted to bound it at counts at or above the mean plus one and to be strictly larger over a spread, and the threshold, the level it was divided from as the record carries it, and the divisor are read off the run page beside every verdict, with the exact p drawn to five places and below them as the bound it lies under",
            ByReadSurface),
        // 10.1, the blocks the ordering region counts in, which 10.2's test reads as well.
        [CheckReach.Key(LimitsTable, "Looks a candidate's verdict is read at")] = new Scoped(
            Verdict.Pass,
            "the looks are read at the block counts section 17 states, the level each releases is the spending function's own figure at that fraction, and a first look over eight blocks all one way does not cross at the level the family is tested at while the same blocks cross at the whole level, each worked by hand",
            ByCandidateVerdicts),
        [CheckReach.Key(LimitsTable, "The calibrated bar")] = new Scoped(
            Verdict.Pass,
            "a plan whose target sits three times as far as its stop is given a lower bar than one whose target and stop are the same distance away, the round trip raises the bar and the sensitivity raises it further, and the same setup yields the same bar however often it is read",
            ByCandidateVerdicts),
        // 10.3, the numbers the three conditions are registered at.
        [CheckReach.Key(LimitsTable, "The three candidates' numbers")] = new Scoped(
            Verdict.Pass,
            "each condition fires where the expectation worked by hand says it does and nowhere else, at the numbers the registration writes and over the edges each turns on, being a close that fell through the zone, a zone exactly one typical move wide, a quiet night's median, a night the whole index traded heavily, a ratio exactly at the multiple, and a close exactly at the margin and a tenth short of it; and the command writes the three rows at one instant at those numbers or writes none of them",
            ByCandidateConditions),
        [CheckReach.Key(LimitsTable, "Power stated at a look")] = new Scoped(
            Verdict.Pass,
            "each look states the smallest excess it could have detected beside what it read, drawn on the region and read back off it, with the approximation it is named there",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Blocks a record is judged over")] = new Scoped(
            Verdict.Pass,
            "a session's block is counted in exchange sessions from the record's first, read at the last session of one block and the first of the next, a setup's window has closed at the sixty-third session traded after its listing and not the session before, and the region draws no comparison below the floor and says it is due at it, over constructed nights worked by hand",
            ByReadSurface),
        // 8.4, the shadow candidates region, read as the three claims its row
        // states. The half none of them says out loud is asserted with them: no
        // evaluation of a name reaches any route, which is what the region
        // exists to keep true.
        [CheckReach.Key("15.10 Run", "Shadow candidates, how many candidate conditions are registered")] = new Scoped(
            Verdict.Pass,
            "the count is the candidates standing, read off the region's markup against the register, at nothing registered, at two, and at one after a retirement, so it moves with the register rather than being drawn once, and one night's page read before and after a retirement draws the register as it stands when the page is read",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Shadow candidates, the family's divisor that number sets")] = new Scoped(
            Verdict.Pass,
            "the divisor is the family's own figure and the count the candidates standing, computed apart and asserted equal over the register before anything is registered, at one, at two and at one after a retirement, and a region handed a divisor that is not its count draws each from its own field, so a divisor that stops being the count shows on the page",
            ByReadSurface),
        // The 12.5 correction's count of distinct trials beside the divisor, on the operator's ruling of
        // 2026-09-27 that the level is shared across every trial for the life of the system.
        [CheckReach.Key("15.10 Run", "Shadow candidates, the count of distinct trials and the level each starts at beside it")] = new Scoped(
            Verdict.Pass,
            "over a register written back from the operator's store the region draws six trials beside a divisor of six, the level 0.05 over 6 and what the three looks release of it, 0.00019, 0.00232 and 0.00833, word for word after the divisor's line, with the first look said to be unable to promote; a seventh rule lowers every release and the same rule under a new name moves nothing, a retirement taken unread moves the count down with the divisor, a single trial's region does not say its first look cannot promote, and an empty register draws no trial",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Shadow candidates, one line saying each candidate's record is withheld until its look reads it")] = new Scoped(
            Verdict.Pass,
            "the line is drawn whether or not anything is registered, and over a store holding a shadow evaluation of every name on the night no evaluation and no candidate name reaches the run, tonight, universe or name routes, read off the rendered markup of each",
            ByReadSurface),
        // 8.3, the candidate register. The store row, the two failure rows and
        // section 17's family row all end here, because the migration that
        // creates the table is what lets each be put to something.
        [CheckReach.Key(StoresTable, "Candidate register")] = new Scoped(
            Verdict.Pass,
            "a registration carries the candidate, its rule, its test, the evaluator the code carries, the parameters it will run with, that evaluator's version and the instant, and a retirement is a new row naming what it retires with the retired row still standing byte for byte, read back off a migrated store",
            ByRegister),
        [CheckReach.Key(FailureTable, "Something tries to edit or delete a register row")] = new Scoped(
            Verdict.Pass,
            "an update, a delete and a replace in each form SQLite accepts one, against a migrated store with recursive triggers off and on, are each refused by the table itself, the register reads afterwards exactly as it did and nothing reaches the run log, because the refusal rolls back the statement it refuses; a change asked of the registrar is refused with the attempt on the run log naming the candidate that already stands; and nothing in the shipped source updates, deletes or replaces a register row, read in each of those forms",
            ByRegister),
        [CheckReach.Key(FailureTable, "The candidate register and the correction disagree")] = new Scoped(
            Verdict.Pass,
            "the divisor is computed over a register holding a retirement, a name retired and registered again and rows after the window, by two routes that state the rule differently, through the reader by the last row naming each candidate and by a query counting the registrations no later row names, at instants taking at least three values, and the check fails where they differ rather than reporting whichever answered; over the same store a set of the names registered less the names retired gives a different answer, so the routes do not share that rule",
            ByRegister),
        // The 12.5 correction's budget, on the operator's ruling of 2026-09-27.
        [CheckReach.Key(LimitsTable, "Distinct trials")] = new Scoped(
            Verdict.Pass,
            "a rule is read as the evaluator and every number its registration states, so the same numbers in another order or under another version are one trial and one number moved is two, and two names carrying one rule are one; over a register written back from the operator's store's 38 rows the sixteen names are fifteen rules and six trials, the retirements taken unread counted in none; the graph's first step is the significance over the count and not over the window, a promotion passing a sixth in equal parts where six are counted; and a look is read at the count as of its night",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Family size and correction")] = new Scoped(
            Verdict.Pass,
            "the maximum the row states is the bound the registrar refuses at, asserted at the bound and one below it and over a name retired and registered again, which stands once so the ninth candidate is refused; and the divisor counts the candidates standing before the window opened, over hand-worked rows covering a registration after the window, a retirement after it, a name retired and registered again and a registration in the second the window opened, which is read as after it, and over the fixture's derived rows",
            ByRegister),
        // The registrar's own two claims, which are what 8.3 adds.
        [CheckReach.Key(CatalogueTable, "Candidate registrar")] = new Scoped(
            Verdict.Pass,
            "the class declares the register it reads and writes, from 20.4 the reading pins it reads, and the run log it appends to, reconciled against its row's cells and against SCHEMA's ownership, which gives it the one insert on the table and no update and no delete; and the verb the row says it writes through is one the worker dispatches, names in its help and the runbook shows",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Candidate registrar")] = new Scoped(
            Verdict.Pass,
            "its row is read against the declaration cell by cell with the blanks included, the register's column filled for a read and a write and every other store's left empty",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Migration runner")] = new Scoped(
            Verdict.Pass,
            "the schema it writes is asserted against SCHEMA.md, column by column and type by type",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Verification harness")] = new Scoped(
            Verdict.Pass,
            "every claim this document makes carries a verdict and every table and figure carrying none is placed, and both artifacts are written and read back",
            ByHarness),
        // 23.10's replay fix: the replay over two copies of the store.
        [CheckReach.Key(CatalogueTable, "Replay over copies")] = new Scoped(
            Verdict.Pass,
            "its Reads and Writes cells name no store the matrix carries, and the copies are refused under the data root and made only where none stands",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Backfill")] = new Scoped(
            Verdict.Pass,
            "the class declares the feed it reads and the stores it touches, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Backfill")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Bar store")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Membership")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Run log")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Membership loader")] = new Scoped(
            Verdict.Pass,
            "the class declares the feed it reads and the stores it touches, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Membership loader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Migration runner")] = new Scoped(
            Verdict.Pass,
            "the row is blank throughout, the runner declares no store, and no statement against a declared table appears in its source",
            ByAccess),
        [CheckReach.Key(FailureTable, "The harness cannot parse this document")] = new Scoped(
            Verdict.Pass,
            "the parse guard fails rather than reporting zero claims",
            ByHarness),
        [CheckReach.Key(CatalogueTable, "Read API")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads, the run log it appends to and, from 9.2, the request store it inserts into and updates, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source; and the verbs the row names are ones the worker dispatches, names in its help and the runbook shows",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Read API")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, each read cell by cell, the run log read and written, and the request store the one other column carrying a write",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Mark renderer")] = new Scoped(
            Verdict.Pass,
            "the class declares an empty access, which is a claim rather than an omission, and it matches a row reading the API and writing none",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Mark renderer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank and the declaration is empty, asserted cell by cell",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Single page app")] = new Scoped(
            Verdict.Pass,
            "the class declares an empty access and it matches a row reading the API and writing none",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Single page app")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank and the declaration is empty, asserted cell by cell",
            ByAccess),
                [CheckReach.Key("15.5 The mark vocabulary", "Level chart, candles")] = new Scoped(
            Verdict.Pass,
            "one candle is drawn per stored session, counted off the rendered markup and matched session by session against the store, hollow above the open and filled below in neutral ink",
            ByReadSurface),
        // The shortlist builder and tonight's list, 5.4.
        // The forward returns, the news pulse and the night's close, 5.5.
        [CheckReach.Key(CatalogueTable, "Forward return filler")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars, listings and forward returns it reads and the forward returns it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "News pulse counter")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership it reads, the news feed it calls and the pulse it writes and drops, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Night close")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it counts off and the run log it appends to, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Forward return filler")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(MatrixTable, "News pulse counter")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Night close")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Forward returns")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, with the base rate beside every return it is shown against",
            ByMigration),
        [CheckReach.Key(StoresTable, "News pulse")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and its retention is owned by the component that writes it",
            ByMigration),
        [CheckReach.Key(FixtureTable, "gap stop")] = new Scoped(
            Verdict.Pass,
            "the five computed tables withhold every row for a name whose stored series holds an interior hole and the ladder and the listing still carry one naming the gap's date, asserted per table over a constructed store and with the split between the two halves asserted rather than a loop run over all seven",
            ByGap),
        [CheckReach.Key(FixtureTable, "forward returns")] = new Scoped(
            Verdict.Pass,
            "every horizon is recomputed in the suite from the bars after the listing and the plan the listing stored, with the matured cases over constructed series and constructed stores because the committed fixture has no session after its listings",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "news pulse")] = new Scoped(
            Verdict.Pass,
            "the count per name is recomputed from the same captured payload rather than read back from the counter, and no symbol outside the index carries a row",
            ByExpectations),
        // 5.6's expectation file, which section 19.1 gained a row for at the
        // phase 5 sign-off. Reached by the check that draws the page, since what
        // the file holds is the counts a record is computed from across every
        // night the store holds rather than one stage's serialised output.
        [CheckReach.Key(FixtureTable, "run page")] = new Scoped(
            Verdict.Pass,
            "each reason's firings and its resolved count are recomputed in the suite from the stored listings and forward returns, and the state each record is drawn in follows from the count against the minimum rather than from a value the test supplies",
            ByReadSurface),
        [CheckReach.Key(NightlyRunSteps.Heading, "Fill forward returns for past listings that matured today, and recompute the universe base rate, and score every swing filter row on each plan it carries (see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads); and from 19.10 price every stored trade of the lists and books whose next session's bar is stored at that session's open, its fill, where it opened against its plan and its result, benchmark and edge there, a trade listed tonight waiting and one with no next session counted (see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it).")] = new Scoped(
            Verdict.Pass,
            "the night runs the stage once rather than per name, and its run log row records the listings, the rows written, the rows kept as decided, the newly matured and the ones not yet matured apart; and from 19.10 the fixture's whole night writes the fill step's row after the filler's in the same step",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Count today's articles per name from one dated news query, paged until the day is covered and every page counted, fanned out to names in code rather than asked for per name. The page count follows the day's news volume and not the size of the universe (see: News is one dated query, paged to cover the day, and attributed to names locally).")] = new Scoped(
            Verdict.Pass,
            "one dated query is fanned out to names in code, every page is counted on the run log row, and a day that reaches the page cap refuses rather than storing a truncated count",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Close the arithmetic and record its counts: names computed, names on the list, reasons fired, stale names, duration.")] = new Scoped(
            Verdict.Pass,
            "every count on the closing row is taken off the store the night has just written rather than reported by the stage that wrote it, and a run with no span says so rather than reporting a duration of zero",
            ByNight),

        [CheckReach.Key(CatalogueTable, "Shortlist builder")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the listings it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Shortlist builder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is what refused contradiction L on the first run",
            ByAccess),
        [CheckReach.Key(StoresTable, "Listings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and it carries a row per member per night with no deleter",
            ByMigration),
        [CheckReach.Key(FixtureTable, "listings")] = new Scoped(
            Verdict.Pass,
            "each of the six reasons is recomputed in the suite from the tables it reads and compared against what the builder wrote, rather than diffed against a set frozen from that builder, with breakout on volume asserted on each of its three edges as the expectation states them",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, "Evaluate the list reasons for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs the stage in the order section 14 states, before the facts file, and its run log row records the members, the fired names and the reasons",
            ByNight),
        [CheckReach.Key(LimitsTable, "List display")] = new Scoped(
            Verdict.Pass,
            "at most twenty rows are drawn and the true fired count is stated whatever is drawn, asserted against a constructed night of forty, and the two lists share them with each count stated, asserted with fifteen and twenty on the list and fourteen one gate short",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Listing strip")] = new Scoped(
            Verdict.Pass,
            "one cell per evening over the window, a listed evening drawn differently in shape as well as in ink, and the count of listed evenings read off the markup",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Watch list")] = new Scoped(
            Verdict.Pass,
            "the region sits above the list and states how many names are watched, read off the store, with a link to the watch list page",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Add a name, on this page it stands in place of a box of its own")] = new Scoped(
            Verdict.Pass,
            "the page draws no box of its own, and the shell's search posts the name it finds to the watch list's route under the page's own header on the watch list's route alone, read off the shell's script",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Add a name, which adds the name it finds while the list holds fewer than twenty and otherwise gives way to a line saying the limit is reached")] = new Scoped(
            Verdict.Pass,
            "a press adds a name of the index and the store holds it; at twenty the line counting the places left gives way to the line saying the limit is reached, and a twenty-first is refused with nothing written",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Add a name, the same press beside a name on its own page")] = new Scoped(
            Verdict.Pass,
            "a name's own page offers Watch for a name not watched and Stop watching for one that is, each posting to the route the page's own press posts to",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Add a name, a refusal with the line saying why for a name not of the index tonight or already watched or a twenty-first")] = new Scoped(
            Verdict.Pass,
            "a name not of the index tonight, one already watched and a twenty-first are each refused with the line saying why and nothing written, and a press without the page's own header is refused",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, in the order it was added")] = new Scoped(
            Verdict.Pass,
            "the rows are drawn in the order the store says each name was added, not the order of the tickers",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, its company")] = new Scoped(
            Verdict.Pass,
            "each row carries the company the membership store names for it",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, its close and the day's change")] = new Scoped(
            Verdict.Pass,
            "each row's close and day change are the night's close and its change from the session before, worked from the stored bars",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, its trend in a word")] = new Scoped(
            Verdict.Pass,
            "each row's trend is the trend state the newest ladder on or before the night holds for it",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, the reward to risk of its trade")] = new Scoped(
            Verdict.Pass,
            "each row's reward to risk is the one its trade gate read, as the gate row stores it",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, the day it was added and a link to its page")] = new Scoped(
            Verdict.Pass,
            "each row carries the day of the press that added it and a link to the name's own page",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Each name watched, drawn for the newest night whether or not the list holds it")] = new Scoped(
            Verdict.Pass,
            "the page is dated by the newest night and a name the filter did not list is drawn as fully as one it did",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, listed and its number")] = new Scoped(
            Verdict.Pass,
            "a name the filter passed is drawn listed with its rank as the gate row stores it",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, the first gate that stopped it with that gate's reason")] = new Scoped(
            Verdict.Pass,
            "a name stopped is drawn with the first gate its stored row failed and that gate's own reason",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, what excluded it")] = new Scoped(
            Verdict.Pass,
            "a name that passed every gate and was excluded is drawn with the exclusion its stored row names",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, that no answer is stored for the night")] = new Scoped(
            Verdict.Pass,
            "a name with no gate row for the night is drawn saying so rather than as stopped",
            ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Take it out")] = new Scoped(
            Verdict.Pass,
            "each row's press takes the name off, and the page drawn again holds it no more",
            ByReadSurface),
        // The 12.2 correction's Past picks screen, the name page's region and the eighth mark, on the
        // operator's ruling of 2026-09-27, each read off the rendered page over a constructed store holding a
        // version 2 night and a version 3 night with a trade in every state.
        [CheckReach.Key("15.5 The mark vocabulary", "Trade line")] = new Scoped(
            Verdict.Pass,
            "over a full input the stop, the buy and the target are drawn at their places on the line by the prices' ratios to the buy and the dot hollow for an open trade and filled for a finished one, a price past either end sits at that end, and over the inputs it degrades on it draws no line or no dot and says what it lacks",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Year line")] = new Scoped(
            Verdict.Pass,
            "over a full input the closes are one line with the nearest support and the nearest resistance drawn across it in their hues and named with their prices set a line apart where the two sit close, and over an input of fewer than two closes it draws nothing and says how many it holds",
            ByReadSurface),

        // The 12.3 correction that opens the Run page on its pictures: its first three regions as the parts
        // their rows state, the folded detail, the four marks they draw and section 17's market label.
        [CheckReach.Key("15.10 Run", "How last night went, a status mark and a headline naming the night's state as its own run log rows give it")] = new Scoped(
            Verdict.Pass,
            "each state worked by hand over constructed run log rows, finished, stopped, running and left unfinished either side of the deadline, not yet run, never ran and no session, and the finished and stopped headlines read off the rendered page with their marks' tones",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, four headline figures being the stocks read and the provider requests with the research spend and the steps run again")] = new Scoped(
            Verdict.Pass,
            "the stocks the close counted, the requests of every run of the night, the evening's spend and the stops of an earlier run worked by hand and read off the rendered tiles",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, a time bar of the night's steps in six named groups showing where a stopped night stopped")] = new Scoped(
            Verdict.Pass,
            "the six groups read off the page with each group's seconds worked by hand, a group not reached drawn dashed, the group a stopped night stopped in marked, and every stage the fixture's night writes in exactly one group",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The market, a one-word label read by a stated rule")] = new Scoped(
            Verdict.Pass,
            "the word worked by hand at the floor and a hair below it and at the healthy point and a hair below it, and a night's weak word read off the page against the floor of the version it ran under",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The market, a gauge of the share of members above their 200-day average with the market gate's floor marked")] = new Scoped(
            Verdict.Pass,
            "the gauge's share and the version's floor read off the rendered region",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The market, the share above the 50-day average and the index's volume against its fifty-day average")] = new Scoped(
            Verdict.Pass,
            "the stored context share and volume ratio read off the rendered region",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The market, a line of that share over the sixty sessions before the night that the store holds averages for")] = new Scoped(
            Verdict.Pass,
            "each session's share worked by hand over constructed closes and averages, a name holding a close and no average counted among the names, and the line's session count read off the page",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "From the index to tonight's list, a funnel of how many members passed each of the filter's checks in turn down to those left after the exclusions")] = new Scoped(
            Verdict.Pass,
            "each bar's count through the checks in turn worked by hand over constructed members and read off the rendered bars",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "From the index to tonight's list, the count listed with a link opening tonight's list")] = new Scoped(
            Verdict.Pass,
            "the count listed and the link to the night's list read off the rendered region",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The detail")] = new Scoped(
            Verdict.Pass,
            "every table the page drew before read off the page inside a section folded shut beneath the pictures",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Night status")] = new Scoped(
            Verdict.Pass,
            "the ring's tone for each state and the time bar's groups, a group not reached dashed and a stopped group marked, read off the rendered mark, and its rules drawn in the status colours and never a level's",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Market gauge")] = new Scoped(
            Verdict.Pass,
            "the share, the floor and the word read off the rendered gauge, its rules drawn in the status colours and never a level's",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Breadth line")] = new Scoped(
            Verdict.Pass,
            "the sessions read from the store worked by hand and the count it holds read off the page",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Funnel bars")] = new Scoped(
            Verdict.Pass,
            "one bar for the index and one for each check in turn with its count, read off the rendered mark; from 19.3 a card's bar a gate with its largest drop picked by hand over constructed funnels, the earlier gate taking a tie, and a first gate passing none marked so, read off the rendered card; and from the 19.3 correction of 2026-10-21 each bar's length against the members reaching its gate and its words worked by hand, read off cards the rule cards' stage drew over a constructed night whose first gate drawn stops all but one and over one whose market check closed, with a funnel stored without the count saying how many passed its first gate alone",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Market label")] = new Scoped(
            Verdict.Pass,
            "the word worked by hand at the floor and a hair below it and at 60% and a hair below it, and the healthy point pinned to the code",
            ByReadSurface),

        // The 12.3 correction drawing the Run page's trades, freshness, research and checklist.
        // 19.7: the trades in one line, the monthly run in the retired loop's place, the two headings, and the research
        // parts moved under Research.
        [CheckReach.Key("15.10 Run", "The trades line")] = new Scoped(
            Verdict.Pass, "the line read whole off a constructed summary, its listed, open and decided counts against the count a share waits on and the link to the trade log, no share drawn, and above the detail on the rendered page with no ring", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The monthly run")] = new Scoped(
            Verdict.Pass, "a constructed monthly run's start and state held and stopped with its step and why, each family's tested and passed counts, the one put worked by hand with a declined one held back, the rule today's verdict and the variants counted by their words read off the rendered region, its links and the shape clock's line, and none of the retired loop's words on the page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Health and Research")] = new Scoped(
            Verdict.Pass, "the Health heading read above the night's card and the checklist and the Research heading above the research card on the rendered page", ByReadSurface),

        // 19.7: the Watch list's nearest setup, distance and report; the Loop page's summary, the line on what a change
        // must pass and each proposal's row; the Ledger's line on the business-first family; and the researched list's
        // staleness, move, sections, why and order.
        [CheckReach.Key("15.16 Watch list", "A name's nearest setup")] = new Scoped(
            Verdict.Pass, "the nearest setup worked by hand over constructed members, a family that passed first, then the fewest gates missed with a tie in the one order, the pullback's off the filter's row and the others' off their stored answers, its tag in its tint and its gate's chip with the gate's own words under the pointer read off the rendered row", ByReadSurface),
        [CheckReach.Key("15.16 Watch list", "Its distance and its report")] = new Scoped(
            Verdict.Pass, "the distance picture the universe table draws and the sessions to the next report read off the rendered row against the universe's own cell, and a name with no date saying so", ByReadSurface),
        [CheckReach.Key(LoopPage, "The summary")] = new Scoped(
            Verdict.Pass, "from 22.61 over a constructed run the opening sentence in each state worked by hand, the card of the change put with its four checks and its presses and none on a strategy's page, a line a family in the one order opening its own page, which draws every change tried once under its kind with the workings folded beneath; before it each family's row in the one order read off the rendered summary: its chips, its tested count, the strongest proposal's chance of luck beside the odds it needs with its years better, a family tested for nothing naming the next monthly run worked by hand, a declined proposal saying it is put again on a new block, from 19.9 the business-first family's row and card drawn from its proposals as every family's were with no line naming 19.9, and from 21.5 over a constructed run proposing for the seven families a row and a card for each under its own label in Tonight's order of their cards, the fundamentals-first family's proposal drawn nowhere and every table in a box of its own", ByReadSurface),
        [CheckReach.Key(LoopPage, "What a change must pass")] = new Scoped(
            Verdict.Pass, "the line read word for word with each figure the constant the tester reads", ByReadSurface),
        [CheckReach.Key(LoopPage, "A proposal's row")] = new Scoped(
            Verdict.Pass, "each proposal one folded row read off the rendered page with its change, its meter, its years better, its trimmed difference and its count, opening to its parts and its test years as paired bars whose figures are the stored totals", ByReadSurface),
        [CheckReach.Key(LedgerPage, "The business-first family")] = new Scoped(
            Verdict.Pass, "from 19.9 the family's card read off the rendered page after the drift's in the one order from a constructed ledger's rows, named and drawn as every family's is, and no line saying the ledger holds none on an index holding a setup or none", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "A report's staleness")] = new Scoped(
            Verdict.Pass, "a report standing and one made stale by a filing, by a passed report date and by a news jump, each on both sides of its date, read off the rendered row with what made it so", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The move since written")] = new Scoped(
            Verdict.Pass, "the move worked by hand from the close on the day written, or the session before it, against the newest close, read off the rendered row, and none where no close is held", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The sections held")] = new Scoped(
            Verdict.Pass, "the accepted sections out of the full set the claim checker holds read off the rendered row", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Why it was written")] = new Scoped(
            Verdict.Pass, "each of the four reasons worked by hand over constructed requests settled on the day written, the day after and two days after, read off the rendered row", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The researched order")] = new Scoped(
            Verdict.Pass, "the rows by the day written and by staleness with a stale report first read off the rendered pages, each order's link keeping the index", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, every length of time on the page in whole minutes and seconds from 19.7")] = new Scoped(
            Verdict.Pass, "the one function worked by hand at a second, a minute and an hour and over a fraction, and the night's time, a stage's and a group's read off the rendered page in its form", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, from 19.7 the registered rules grouped under a heading row a setup in its tint with the level every rule of it shares")] = new Scoped(
            Verdict.Pass, "a heading row a setup in its tint read off the rendered table with the shared level once, and a level that differs drawn on its rule's row", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, each rule named by its short words with its full name and where its record counts from and why it restarted under the pointer")] = new Scoped(
            Verdict.Pass, "the live rule named Live and a variant by its tab's words, its full name, the session its record counts from and its restart read off the cell's title", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, its verdict in the newest per-rule test")] = new Scoped(
            Verdict.Pass, "each rule's verdict read off the row against constructed per-rule test rows, a rule the test read none of saying not tested yet", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Is the list finding new stocks, a bar for each of the last twenty evenings split into the names new that evening and those the evening before also listed")] = new Scoped(
            Verdict.Pass, "each evening's new and repeated names worked by hand over constructed evenings of both rules, the evening before the first filter night read and not drawn", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Is the list finding new stocks, the night's split in words")] = new Scoped(
            Verdict.Pass, "the night's split and the share new over the evenings drawn read off the rendered words", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, the month's spend against the month cap")] = new Scoped(
            Verdict.Pass, "the month's spend and cap read off the rendered region", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, the reports the paid model wrote on each of the last seven nights")] = new Scoped(
            Verdict.Pass, "each night's paid passes worked by hand over constructed run logs, a refused call and a command run by hand counting none", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, the reports written over those nights")] = new Scoped(
            Verdict.Pass, "the reports summed over the nights and read off the rendered tile, a queue row an earlier night wrote counting nothing and drawing no drafts", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How each report did, one row per report over the seven nights with its stock and day and what it cost")] = new Scoped(
            Verdict.Pass, "a pass whose paid model answered drawn as a row with the sum of its calls worked by hand and one whose only call was paused drawn as none, read through the read API over a constructed store and back off the rendered page, and a report older than the region's nights held for the rates and not drawn", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How each report did, a cell per section saying whether it passed first time or on retry or was left out with why or was not warranted, with what its own calls cost and none of a trial's")] = new Scoped(
            Verdict.Pass, "every outcome worked by hand over one constructed pass, the retry's accepted version read as on retry, a fallback's refusal as the name page words it, a declined cycle's line off the theme pass and a section standing from earlier as not warranted, each with its own calls' cost and a trial's calls in none", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How each report did, the two cases' cell marked where a draft of the pass carried a figure on both sides, with how many of the newest twenty reports' two cases did")] = new Scoped(
            Verdict.Pass, "the detector worked by hand over the coarser rounding, a percentage against an amount and a draft whose sides cannot be cut, and the count over three reports reading a refused first draft whose accepted retry carried none", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How each report did, each section's share passed first time and its share left out over the newest twenty reports that warranted it")] = new Scoped(
            Verdict.Pass, "worked by hand over more reports than the window holds, the oldest outside it, a section warranted by fewer than the window read over those it had and one warranted by none over none, and at an earlier night over the reports written by then", ByReadSurface),
        [CheckReach.Key(LimitsTable, "Report rates")] = new Scoped(
            Verdict.Pass, "the window read off the document against the constant, and the rates and the two cases' count worked by hand at it and below it", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, a checklist of plain items each turning red with its reason where it fails")] = new Scoped(
            Verdict.Pass, "every item held with no reason, failed with its reason worked by hand, and not read where the night stored nothing", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, every stock holding the night's prices and every step of the night finished")] = new Scoped(
            Verdict.Pass, "the stale names and the night's own state, a command run by hand none of it and a failure after the close a failure, worked by hand and read off the page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, no research document refused and no section fallen back")] = new Scoped(
            Verdict.Pass, "the refusals and the sections that fell back counted and named", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, every company awaiting a quarter asked on schedule")] = new Scoped(
            Verdict.Pass, "the night's quarters step read held, refused, left at its limit and not run", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, the four harness counts beneath")] = new Scoped(
            Verdict.Pass, "the four counts read off the rendered tiles", ByReadSurface),
        // 12.6's correction, the model profiles: a profile near its retirement date and a report costing more
        // than section 17 names, each an item of the checklist.
        [CheckReach.Key("15.10 Run", "Anything to worry about, no paid model a job uses within thirty days of its retirement date, and where one is its profile named with its job and date")] = new Scoped(
            Verdict.Pass, "a profile thirty days before its date named with its job and date, one thirty-one days before and one whose provider publishes none not named, worked by hand over constructed profiles", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, no report whose pass ran on the night's session costing more than section 17 names, and where one did its stock named with its cost")] = new Scoped(
            Verdict.Pass, "a pass whose calls sum to a cent over the amount named with its stock and cost, and one summing to the amount exactly not named, worked by hand over constructed rows", ByReadSurface),
        // The 9.2 correction of 2026-10-03, a drain that stops on an error, an item of the checklist.
        [CheckReach.Key("15.10 Run", "Anything to worry about, no drain stopped on an error, and where one did the time it started named with its error")] = new Scoped(
            Verdict.Pass, "a drain's stop on the night's run log failing the item with the time it started and its error, a failed row of another stage and a night holding no stop holding it, worked by hand over constructed rows", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Chance of luck")] = new Scoped(
            Verdict.Pass, "a chance at the odds it needs and one past them drawn met in green, one short of them in red and never rounded up to them, one rarer than the scale's end held at it, one too small to state said as under the rarest stated and one not read drawing the empty scale, each dot's place and the line of the odds needed worked by hand on the log scale and read off the rendered mark", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Edge bars")] = new Scoped(
            Verdict.Pass, "a year's bar above the line in green and one beneath in red, each height worked by hand against the largest and a year holding none drawn as a gap, read off the rendered mark", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Decile strip")] = new Scoped(
            Verdict.Pass, "each cut point's place on the line worked by hand, the median drawn larger and the zero line across it, read off the rendered mark, and a year with no deciles drawing none", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Freshness bars")] = new Scoped(
            Verdict.Pass, "each evening's two parts read off the rendered bars, and an empty input saying so", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Research bars")] = new Scoped(
            Verdict.Pass, "the spend bar and each night's bar read off the rendered mark", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Checklist")] = new Scoped(
            Verdict.Pass, "each item's state and reason read off the rendered list", ByReadSurface),

        // The 12.3 correction drawing the comparison of tonight's picks.
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, a choice of the versions running beside the live list kept in the link")] = new Scoped(
            Verdict.Pass, "the version the link names chosen and selected on the page, and the shell's listener writing a choice to the link", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, the names only the live list picked and those both picked and those only the version picked with the setting that made the difference beside each name only one side picked")] = new Scoped(
            Verdict.Pass, "the three groups and the reason beside each one-sided name worked by hand over constructed gate rows, for a version picking what the live list picked and one picking nothing it did", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, two overlapping rings holding the three counts")] = new Scoped(
            Verdict.Pass, "the three counts read off the rendered rings", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, the version's picks over the last twenty evenings with the share the live list also picked and the evenings it picked a stock the live list did not")] = new Scoped(
            Verdict.Pass, "the picks, the share and the evenings ahead worked by hand over constructed evenings", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, picks alone with no figure from how a pick turned out")] = new Scoped(
            Verdict.Pass, "a version's pick with a stored outcome draws no outcome in the region, and its names reach no other screen and no other region of the run page", ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Overlap rings")] = new Scoped(
            Verdict.Pass, "the two rings and the three counts read off the rendered mark", ByReadSurface),

        // The 12.3 correction building the night's tries, tonight's notice and the press running the rest of a night.
        [CheckReach.Key("15.7 Tonight", "The night's state, a notice at the top naming the night's state as the Run page's headline names it")] = new Scoped(
            Verdict.Pass, "the notice's state read off tonight's page and the headline's off the Run page, equal for every state a night can be in over a run log worked by hand for each", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The night's state, on a night that did not finish that a plan on the page may be from the night before it with a link opening the night's row of the Run page")] = new Scoped(
            Verdict.Pass, "the notice read whole as its one line over a waiting, an unfinished and a refused night, its link opening the night's row of Run, with no try, no reason and no press beside it", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The night's state, a one-line note where the night finished")] = new Scoped(
            Verdict.Pass, "the finished night's notice read whole as its one line", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, each try so far with the step it stopped at and its reason while the night waits to try again or is left unfinished")] = new Scoped(
            Verdict.Pass, "the tries worked by hand over constructed run log rows, a try again read with what the earlier try stored, and read off the Run page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "How last night went, a press running the rest of a night left unfinished")] = new Scoped(
            Verdict.Pass, "the press read off the Run page on a night left unfinished and absent while it waits, and the route it posts to refused without the header, while a night holds the lock and on a finished night", ByReadSurface),

        // The 12.3 build of the night from a clean copy of the committed code: the commit the night recorded on the Run page.
        [CheckReach.Key("15.10 Run", "How last night went, the commit the night was built from")] = new Scoped(
            Verdict.Pass, "the line read off the Run page over a build row the night writes, and absent over a night that recorded none", ByReadSurface),

        // 15.1, each index's members on the night line, which the first five nights over the three indices are read on.
        [CheckReach.Key("15.10 Run", "How last night went, each index's members beside the time to the close on a night that read more than one index")] = new Scoped(
            Verdict.Pass, "over a constructed night reading the three indices, the close's count of each index's members read off the Run page beside the seconds to the close, and no line over a night reading one index", ByNight),

        // 12.7's correction, close to a buy point, on the operator's specification of 2026-09-29.
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, one row per member whose stored result missed exactly one of the five gates and carries no exclusion")] = new Scoped(
            Verdict.Pass, "a constructed night's members one gate short drawn and none missing two, excluded or on the list, read off the page against the store's gate rows in both directions", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, nearest to qualifying first with a tie in the list's own order")] = new Scoped(
            Verdict.Pass, "the order read off the page against distances worked by hand from the version's settings, a tie at half a bar drawn by the trade's reward to risk and four members at one distance on a closed market by reward to risk then strength", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, drawing the places the list leaves of the twenty")] = new Scoped(
            Verdict.Pass, "fifteen on the list leaving five rows and twenty leaving none, read off both lists on the page", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, a line above them stating how many are drawn of how many are one gate short")] = new Scoped(
            Verdict.Pass, "the line read whole where every row is drawn, where five of fourteen are and where none is", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, what a row of the list carries")] = new Scoped(
            Verdict.Pass, "each row drawn by the list's own row writer with its column headings, the gates' column alone replaced", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, the gate it missed in place of the gates")] = new Scoped(
            Verdict.Pass, "each row's gate named in its cell and the column headed for it, with no gates column drawn", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, what it had against the bar it needed in plain words")] = new Scoped(
            Verdict.Pass, "each gate's words read whole off its row against the constructed values and the version's bars", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, how far short that is as a share of the bar")] = new Scoped(
            Verdict.Pass, "each row's share short read off the page against the distance worked by hand, a trigger four sessions back against a window of three reading two thirds", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, the trade its plan states")] = new Scoped(
            Verdict.Pass, "the entry, stop and target of the plan the version's trade gate reads, read off each row against the stored row", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, one line above the rows stated once saying they would qualify if the market turned")] = new Scoped(
            Verdict.Pass, "on a closed market the line with the breadth and its bar read once off the list and no row saying it again", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, a key saying it recommends nothing")] = new Scoped(
            Verdict.Pass, "the key's sentence the code holds read off the page, and drawing the list storing nothing and Past picks holding none of its names", ByReadSurface),
        // The 12.2 correction that reads one open trade per stock on the pages: Still open on tonight's page, read
        // as the nine parts its row enumerates.
        [CheckReach.Key("15.7 Tonight", "Still open, one row per stock that passed every gate on the night with nothing excluding it but an open trade while a trade the live list recommended for it on an earlier night is still open on this one")] = new Scoped(
            Verdict.Pass, "over a constructed store, the three stocks passed on every gate while an earlier trade is open drawn in the list's order, a stock freed the session before and one gate short on neither", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, the night that trade was listed on")] = new Scoped(
            Verdict.Pass, "each row's night cell and its link carry the earlier night the open trade was listed on", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, the trade line")] = new Scoped(
            Verdict.Pass, "each row draws the open trade's line, hollow at the newest close while open and filled where it ended", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, where the price stands against that trade's stop and target")] = new Scoped(
            Verdict.Pass, "the newest close in words against the trade's stop and target, each whole on the cell", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, whether the trade ended at this night's own close and frees the stock from the next night")] = new Scoped(
            Verdict.Pass, "a trade stopped out at the night's own close is drawn as still open on that night and its words say it is free again from the next night", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, before the rule reaches the filter the stock stands on the list as well and is marked as listed again while that trade is open")] = new Scoped(
            Verdict.Pass, "the same three rows stand on the list carrying the night of the open trade and the mark, and the freed stock's row carries neither", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, once the rule reaches the filter the stock is excluded there and drawn here alone")] = new Scoped(
            Verdict.Pass, "the region reads a stock whose only exclusion is the open trade's, and the key states the change", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, a line where there is none")] = new Scoped(
            Verdict.Pass, "an evening holding no stock passed again while an earlier trade is open draws the line saying so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Still open, a key saying it is not a new trade")] = new Scoped(
            Verdict.Pass, "the key's sentence the code holds read off the page", ByReadSurface),
        [CheckReach.Key(FailureTable, "Both lists on tonight's page empty on a night the swing filter listed")] = new Scoped(
            Verdict.Pass, "the second list's line drawn where its rows are empty, beside the list's own line on a night no name passed", ByReadSurface),

        // 13.1, the family framework: the lister's catalogue and matrix rows, its two stores, section 17's five a
        // family, section 18's three rows, and the card tonight's page draws a family, read as the parts its
        // row enumerates. The two parts and the row that need a second family on the page are due with it.
        [CheckReach.Key(CatalogueTable, "Family lister")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars, gate results, filter versions, fundamental readings, list rules and forward returns it reads and the family nights and family picks it reads, inserts and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Family lister")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Family nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Family picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Names a family lists")] = new Scoped(
            Verdict.Pass,
            "over three constructed families worked by hand, a family lists its first five that hold no open trade and are on no earlier card, a family passing exactly five lists all five, the sixth is held back and may be listed by a later family, and over a constructed night the lister stores the first of those the family passed and names the ones past them; the count is read off the document against the constant",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "A family's card, one card a family in the page's order")] = new Scoped(
            Verdict.Pass, "over a constructed night the lister drew, the card read off the page with its place of how many, in place of the one list and of Still open, and an earlier night drawn as it was listed", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the family's rule in a sentence")] = new Scoped(
            Verdict.Pass, "the card's heading and its rule's sentence read off the page against the family's own words", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the day its rule went live or the words saying it is provisional")] = new Scoped(
            Verdict.Pass, "the day the family's live candidate was registered read off the card over a constructed register, and the ruling's words where no registration stands", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, how many it lists tonight with how many variants are scored beside it")] = new Scoped(
            Verdict.Pass, "five picks and the two variants standing of three registered, one retired, read off the card's line", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a header naming the setup in its tint with a pill for its standing")] = new Scoped(
            Verdict.Pass, "the header read off the card with the setup's tag in its tint and the pill reading Live with the day beneath the pointer, Provisional with the ruling's words, or the chosen variant's number", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a reading guide for every setup card behind a press, where the key it repeated stood")] = new Scoped(
            Verdict.Pass, "the guide the code holds once read off the card's header and the card's old key in no card", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, its live rule's picks drawn as rows of its own in the setup's order, each ticker opening the stock's chart page with the company beneath it")] = new Scoped(
            Verdict.Pass, "the card's own rows read back against the stocks the page's list holds as listed in their places, each ticker linking its chart page and no link on the card selecting a buy point's row, each row's plan and business the buy point's own", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the stock with a label for each other family it qualified under")] = new Scoped(
            Verdict.Pass, "a stock two families passed drawn once on the buy points' row of the earlier with the other's label, read off the page", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the state its reported quarters give it")] = new Scoped(
            Verdict.Pass, "the state the night read drawn in the buy points row's cell, and a row whose business was not read saying so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the buy and the stop and the target")] = new Scoped(
            Verdict.Pass, "the three prices of the plan the night's trade gate read, read off the buy points' row against the stored gate row", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the reward to risk")] = new Scoped(
            Verdict.Pass, "the figure the trade gate stored read off each buy points row to the hundredth", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, the positive and negative stories of the thirty days before")] = new Scoped(
            Verdict.Pass, "two positive and one negative labelled stories read off the buy points row's cell, and a row holding no label saying so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a note for each stock it passed that a trade still open holds back")] = new Scoped(
            Verdict.Pass, "the note naming the stock and the night its open trade was listed on read off the card, with no row drawn for it", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a note for each stock the page lists under an earlier family")] = new Scoped(
            Verdict.Pass, "the note under the later family's card naming the card that draws the stock, read off the page", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a note counting the stocks past its five")] = new Scoped(
            Verdict.Pass, "the note counting the two past the five and naming them read off the card", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, a line saying why where it lists none")] = new Scoped(
            Verdict.Pass, "a night the market check closed drawing the line with the breadth and its floor, and a night no stock passed the line with how many reached each gate, each read whole off the card", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, one line naming the gate that stopped the most of the members reaching it and its empty stretch against its usual longest or the completed stretches it holds of the thirty a usual stretch waits for")] = new Scoped(
            Verdict.Pass, "the line read whole off a constructed card under its floors at twenty-nine stretches, at them, one night past its mark flagged and a stretch of one night, the volume gate stopping 8 of the 9 reaching it worked by hand, and a night the market check closed opening on the check's own words and naming no gate", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card, behind an expander naming their count the stocks one gate short of its buy point, each with the gate it missed and its words beneath the pointer and the family's three numbers")] = new Scoped(
            Verdict.Pass, "the expander's count and each row's gate and words read off each card against the stocks the night stored one gate short, and each family's three numbers read off the ledger's readings the night stored, worked by hand, a number the night stored none of drawn as none", ByReadSurface),
        [CheckReach.Key(FailureTable, "A stock a family passes while a trade for it is still open")] = new Scoped(
            Verdict.Pass, "over a constructed night the stock stored as held back with the family and the night that listed its open trade, the card's note saying so and no row drawn for it; a stop's night still holding the stock and a name past five holding none", ByReadSurface),
        [CheckReach.Key(FailureTable, "A stock two families pass on one night")] = new Scoped(
            Verdict.Pass, "a stock two families passed stored as listed under the earlier and under another for the later, drawn once with the other's label and named in the later card's note", ByReadSurface),
        [CheckReach.Key(FailureTable, "A night the families list no stock")] = new Scoped(
            Verdict.Pass, "the session recorded as one the families drew with no listed row, the night asking for no report, and the card drawn with why it lists none", ByReadSurface),

        // 13.2, breakouts: the family evaluator's catalogue and matrix rows, its store, section 17's rows for the
        // breakout's settings and section 18's two rows.
        [CheckReach.Key(CatalogueTable, "Family evaluator")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, indicators, levels, earnings reactions, swing readings, filter versions and gate results it reads, from 20.4 the companies, release documents, release readings and reading pins among them, and the family results it reads, inserts and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Family evaluator")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Family results")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Breakout high window")] = new Scoped(
            Verdict.Pass,
            "over a constructed year worked by hand, a close a cent above the highest high of the sessions before passes, one at that high and one a cent beneath do not, and a member one session short reads not available with the count it holds",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breakout volume multiple")] = new Scoped(
            Verdict.Pass,
            "over constructed volumes against a stored average, the volume at the multiple passes, one share under it does not and one over it does, and the names passing are ordered by the multiple, largest first, with the ticker where two tie",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breakout range window")] = new Scoped(
            Verdict.Pass,
            "over constructed sessions the mean daily range of each window is worked by hand as a share of the close, and a member holding a session too few for both windows reads not available with the count it holds",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breakout range ceiling")] = new Scoped(
            Verdict.Pass,
            "the newer window's ranges equal to the older's pass at the ceiling, and ranges a hundredth wider do not, each with the ratio the gate stored",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breakout stop")] = new Scoped(
            Verdict.Pass,
            "the stop placed by hand beneath the close from a stored typical move, and over constructed closes the stop raised with a new high close, held where a later close is lower, a close at it not selling and a close under it selling, with the result in multiples of the risk",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Breakout session cap")] = new Scoped(
            Verdict.Pass,
            "a constructed trade never under its stop ends at its last session as unresolved with what it made, one a session short of its last is not yet matured, and over a constructed store the filler writes the same",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member holding too few sessions for a breakout to be read")] = new Scoped(
            Verdict.Pass,
            "a member one session short of the year stored as not passed, one gate short, with the reason naming the count it holds, and a member holding no bar for the night stored the same way",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A breakout with no typical move to place its stop by")] = new Scoped(
            Verdict.Pass,
            "a member passing every other gate on a night storing no typical move is not passed and stores no stop, and a stored trade whose night's raw close sits under its stop is counted as not scorable and given no outcome row",
            ByExpectations),

        // 13.3, the earnings drift: section 17's rows for its settings and section 18's two rows.
        [CheckReach.Key(LimitsTable, "Drift window")] = new Scoped(
            Verdict.Pass,
            "over constructed prints worked by hand, a reaction on the night itself and one at the window's last session pass, one a session past it does not and every later gate then reads no print, and over a constructed store a print reported after the close is read on the next session",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Drift reaction")] = new Scoped(
            Verdict.Pass,
            "the reaction's rise against the typical move of the session before is worked by hand at the floor and either side of it, and a surprise a hundredth above zero passes while one of zero and a miss do not",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Drift volume multiple")] = new Scoped(
            Verdict.Pass,
            "over constructed volumes against a stored average, the reaction's volume at the multiple passes, a share under it does not and a share over it does",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Drift target")] = new Scoped(
            Verdict.Pass,
            "the stop at the reaction's low and the target worked by hand: a band at the stated distance and nearer than the multiple of the risk is the target, one a cent short of the distance is not, a band at the multiple is no nearer, and with no band or no typical move the target is the multiple, each with the reward to risk the gate stored",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Drift session cap")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the filler ends a trade at neither its target nor its stop on its last session as unresolved with what it made, leaves a later close past it unread, and leaves a trade a session short of it not yet matured",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A print whose actual the calendar does not carry yet")] = new Scoped(
            Verdict.Pass,
            "a print stored with no actual reads no surprise, its member is stored as not passed with the beat as the gate it missed and the reason naming the print, by hand and over a constructed store",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A reaction session the stored bars do not reach")] = new Scoped(
            Verdict.Pass,
            "a print whose reaction session is not among the member's sessions, and one with no close before it, read not available with the session named, and a member with no stored print passes nothing",
            ByExpectations),

        // 13.4, the sector leaders: section 17's rows for its settings and section 18's two rows, read from 13.9
        // as the pullback's variant in the top sectors.
        [CheckReach.Key(LimitsTable, "Leader sectors")] = new Scoped(
            Verdict.Pass,
            "over constructed sectors worked by hand, each ranked on its members' median return with a tie broken by the sector's name, and the pullback's variant leading a member in the third sector and not one in the fourth, its verdict saying where the member stood",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Leader share")] = new Scoped(
            Verdict.Pass,
            "the top quarter worked at its boundary over a sector of eight and a sector of five, the member just inside it leading and the next not, with a tie on the boundary decided by the ticker, and a sector of nine rounding up to three",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sector ranking floor")] = new Scoped(
            Verdict.Pass,
            "a constructed sector a member short of the floor is given no rank whatever its median, the sectors ranked are counted without it, and the variant leads none of its members",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member the membership names no sector for")] = new Scoped(
            Verdict.Pass,
            "a member with no sector stands in no sector's median and is ranked in none, and the variant does not fire on it whatever its gates, its verdict saying it is not ranked, by hand and over the filter's stage",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A sector too small to rank")] = new Scoped(
            Verdict.Pass,
            "the members of a sector a member short of the floor are ranked in none, and the variant fires on none of them, by hand and over the filter's stage",
            ByExpectations),

        // 13.9, the freezes: the family recorder's catalogue and matrix rows and its store, section 17's rows for the
        // pullback's base and a family rule's list, and section 18's three rows.
        [CheckReach.Key(CatalogueTable, "Family recorder")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, indicators and family results it reads and the family trades it reads, inserts, updates and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Family recorder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Family trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Pullback base")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the freeze opens the next version at the open version's settings with the floor raised, retiring and registering the family at the same instant, and a second freeze is refused with nothing changed; the floor is read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "A family rule's list")] = new Scoped(
            Verdict.Pass,
            "over constructed verdicts worked by hand, a rule lists its first five in its own order, skips a stock it holds a trade on, frees it the night after the trade ends, and is held by no other rule's trade; a trailing and a fixed trade's result and benchmark worked by hand over constructed bars",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A registered family rule whose evaluator the code no longer carries or has moved")] = new Scoped(
            Verdict.Pass,
            "a rule registered at a version the code no longer carries is evaluated on no member, its reason stored on every member's row and the stage written as failed naming it, while a standing rule beside it is evaluated",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A family rule's trade whose stock's closes run out before it ends")] = new Scoped(
            Verdict.Pass,
            "a kept trade whose stock holds no close past its night is ended on its cap's last session with no result once the cap has passed, its stock listed again the night after, and counted in the rule's trades and in none of its decided",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A family rule's benchmark whose night holds no member to enter")] = new Scoped(
            Verdict.Pass,
            "a kept trade whose night holds no member with a typical move is benchmarked as none over no member, and counted in the rule's trades and in none of its decided",
            ByExpectations),

        // 13.6, the breakouts' sweep: section 17's rows for its grid and every family sweep's floors and test,
        // and section 18's row for a family sweep no setting of which meets its floors.
        [CheckReach.Key(LimitsTable, "Breakout sweep grid")] = new Scoped(
            Verdict.Pass,
            "the grid's levels are the breakout's own values with a step either side, the year's high, the volume over its average, the newer ranges over the older and the typical move read back against the rows the night's own rule stored over the fixture, and a constructed history's breakout, its trailing trade and its benchmark worked by hand and read back off its report",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Drift sweep grid")] = new Scoped(
            Verdict.Pass,
            "the grid's levels are the drift's own values with a step either side, the sweep's rise, volume multiple, low, stop and target the night's own rule's over the same constructed member, the night's print over the fixture, a print only the pull holds read from it, and a constructed history's trade, its near stop and its benchmark read back off its report",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Leader sweep grid")] = new Scoped(
            Verdict.Pass,
            "the grid's levels are the leaders' own values with a step either side, the sectors ranked and the members placed by the night's own rule over constructed members and read back against the rows the night stored over the fixture, and constructed candidates outside any uptrend listed by the sectors and the share and read back off their report",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A leader sweep name with no sector")] = new Scoped(
            Verdict.Pass,
            "over constructed members the strongest of which carries no sector, it is in no ranking and lists nothing, and it is counted among the names carrying none",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Family sweep floors")] = new Scoped(
            Verdict.Pass,
            "the proposal worked by hand over constructed records: the best edge with too few trades passed over, one short of its years passed over, a tie on the edge going to the setting one dial from the provisional, its neighbours as the variants the higher edge first, and every setting short of the floors proposing nothing, the five strongest stated with their shortfalls and what could be tried next",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Family sweep test")] = new Scoped(
            Verdict.Pass,
            "the report over a constructed history read back stating the test its checkpoints read, word for word",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A family sweep with no setting meeting its floors")] = new Scoped(
            Verdict.Pass,
            "over a constructed history no setting of which holds the floors, the proposal is none, the report draws the provisional setting's record as the walk read it, the five strongest settings with the floors each falls short of and by how much and what could be tried next, and never says the family is set aside",
            ByExpectations),

        // 13.5, the pages around the setup families, each read off the rendered page over a constructed night.
        [CheckReach.Key("15.7 Tonight", "The market line, whether the market check left the lists open with the breadth and its floor")] = new Scoped(
            Verdict.Pass, "the line's words and both figures read off the page on an open night and on a night the check closed, against the stored market reading and the floor the gates stored", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The market line, the buy points the page lists and how many setups list one")] = new Scoped(
            Verdict.Pass, "the count of buy points read off the line against the listed rows the store holds, with how many of the page's setups list one", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The market line, the stocks close to a buy point")] = new Scoped(
            Verdict.Pass, "the count on the line equal to the rows the cards draw one gate short behind their expanders, worked by hand over the constructed night", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The market line, the trades still open linking to Paper trading's Accounts")] = new Scoped(
            Verdict.Pass, "the one earlier trade still open counted, the trades listed on the night itself and a trade finished before it left out, and the link to Paper trading's Accounts read off the line", ByReadSurface),
        [CheckReach.Key("15.9 Name", "The setup the page lists the name under, the setup that lists it with its place and the other setups it qualified under")] = new Scoped(
            Verdict.Pass, "the sentence read whole off a name the pullback lists that also qualified as a breakout and off a name the breakout lists, each with its place, and a name no setup passed drawing none", ByReadSurface),
        [CheckReach.Key("15.9 Name", "The setup the page lists the name under, a sentence for a setup that passed it and holds it back")] = new Scoped(
            Verdict.Pass, "the sentence naming the setup and the night the open trade was listed on read whole off the page of a name held back", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, one row a setup in the page's order")] = new Scoped(
            Verdict.Pass, "the rows read off the run page against the page's own order of setups", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, live with the day its rule was registered or provisional")] = new Scoped(
            Verdict.Pass, "the registered setup's row read with the day its candidate was registered and the unregistered setup's row read as provisional", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, the variants scored beside it")] = new Scoped(
            Verdict.Pass, "the variants standing of those registered read off the registered setup's row, and none on the provisional one's", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, what it lists on the night and the trades listed under it so far")] = new Scoped(
            Verdict.Pass, "each row's listed count and its trades, open and finished, worked by hand over the constructed store and read off the row", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, its record against what it waits for or the words saying it starts at the freeze")] = new Scoped(
            Verdict.Pass, "the registered setup's decided trades against the minimums read off its row, and the ruling's words on the provisional setup's", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, one row a registered rule")] = new Scoped(
            Verdict.Pass, "over a constructed register of a new setup's rules, one row each standing rule read off the page, a retired one drawing none", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, each setup's live rule first")] = new Scoped(
            Verdict.Pass, "the live rule's row read first and marked live, its variants after it", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, the trades its own list kept")] = new Scoped(
            Verdict.Pass, "each row's trades read off it against the trades the store holds for that rule alone", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, those decided with their edge over their benchmark in multiples of the risk")] = new Scoped(
            Verdict.Pass, "the decided count and the edge worked by hand over constructed trades, an open trade and one with no benchmark left out", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, its whole blocks against the look they wait for")] = new Scoped(
            Verdict.Pass, "the whole blocks worked by hand from the first session on or after the registration, a block whose cap has not passed left out, against the first look's eight", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, the level its looks are read at")] = new Scoped(
            Verdict.Pass, "the level read off each row as 0.05 over the setup's own distinct trials, and no other setup's rule moving it", ByReadSurface),
        // 14.6, the sector heavyweights' registered rules.
        [CheckReach.Key("15.10 Run", "The setup families, the sector heavyweights' registered rules among them, each holding's edge its percent return less its size cut's and counted in the block of the session it ended on")] = new Scoped(
            Verdict.Pass, "a registered heavyweights rule's row read back off the run page over constructed holdings in a book of its own, its decided holdings, its edge in points and its whole blocks worked by hand by the session each ended on, an open holding and one ended after the night read as open, the live rule first and the family's level its own", ByReadSurface),
        // 14.1, a family rule's record guarded by a replay.
        [CheckReach.Key("15.10 Run", "The setup families, beside each rule the session its record counts from")] = new Scoped(
            Verdict.Pass, "the session read off each rule's row, its first registration's where a replay under the version it stands at reproduced every trade and its registration's where that replay found one differing or none was run, worked by hand over constructed registrations and replays and read back off the page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, where a replay at its registration found a trade differing, that it restarted there and why")] = new Scoped(
            Verdict.Pass, "a rule whose replay row found a trade differing read back off the page saying it restarted at its registration with what the replay found, and a rule whose replay reproduced its trades saying nothing of a restart", ByReadSurface),

        // 12.6's correction drawing the news: the name page's region, read off the rendered page over a constructed store.
        [CheckReach.Key("15.7 Tonight", "The list, the positive and negative stories of the thirty days before the night as the name page's bar counts them")] = new Scoped(
            Verdict.Pass,
            "each row of the first list carries the positive and negative stories of the window as the test's own arithmetic over the store counts them, the newest label of each article with opinion pieces and articles before the window left out, a name with no label saying so, and the second list's rows carrying none",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, the news labeller's line naming the local model it labelled on and saying it spent nothing with the articles labelled and the unreadable answers by cause and the stories the runtime did not answer and what stopped it and why and a paid run's line read on the rows it wrote with what its labelling cost and the month's against its limit")] = new Scoped(
            Verdict.Pass,
            "the night's line is read off the labeller's own row for that night, a local run's naming its model and spending nothing with the labels, the unreadable by cause, the stories not answered, the refused, the names reached and the stop, a paid run's with its cost, the month's and the limit, and a night with no row says so",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights the news labeller ran against twenty with its measured duration and its month's spend and the share of answers refused for a digit")] = new Scoped(
            Verdict.Pass,
            "the labeller's nights are counted off its own rows against twenty, with the median run in minutes, the month's spend the newest row states and the answers refused for a digit of every answer read, and a store with no run counts none",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "News")] = new Scoped(
            Verdict.Pass,
            "the region is drawn after the nights the list picked the name, its bar and tabs counting as the test's own arithmetic over the store gives them, the article labelled twice reading its newer label, an opinion piece under its tab alone and in no count, a refused and an unreadable row saying so, the model named once, a name holding no label for the night saying why by each cause the store is given, and a name with nothing stored saying so",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the mid and small cap indices' members holding four dated rating counts against nine in ten of them")] = new Scoped(
            Verdict.Pass,
            "the S&P 400's and 600's members holding four dated fetches of rating counts on the newest night, counted against nine in ten of them, read back off the Calibration region over a constructed store holding a member with four, one with three, an S&P 500 member and an older night",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the ratings refresh's runs against five with the asks they made and the failed among them and the stocks holding a stored answer")] = new Scoped(
            Verdict.Pass,
            "the ratings refresh's runs counted off its own rows against five, with the asks each row states it made and the failed among them summed and the stocks holding a stored answer counted, read back off the Calibration region over a constructed store holding two runs",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The setup families, beside each rule's edge its edge after each trade's own round trip at the published table over the trades priced")] = new Scoped(
            Verdict.Pass,
            "a rule's record words state its edge and beside it the edge less each priced trade's own round trip over the trades priced, a decided trade priced at none counted in the edge and not after it and a rule pricing none stating none, read back off the run page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Member readings")] = new Scoped(
            Verdict.Pass,
            "each reading is drawn whole on its element as the store holds it under the index the row names, read back off an S&P 400 member's page and an S&P 500 member's against the rows a constructed store holds, a member holding no bar on the night saying so on every reading its bars give, a coverage not read and an industry not filed each saying why, and a name the night stored none for drawing no region",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "On the list before")] = new Scoped(
            Verdict.Pass,
            "a name the live list picked before the page's night draws the region after the plan and its earnings reactions, its line counting the picks and each group as the test's own arithmetic over the store gives them and a row per earlier listing as it stood on the page's night, and a name never picked before draws none",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Research, per row")] = new Scoped(
            Verdict.Pass,
            "each drawn row says whether the name holds a researched section besides the key under each figure, read back off the row against the store in both directions, and the link is drawn with the words of whichever it opens",
            ByReadSurface),
                                        [CheckReach.Key("15.9 Name", "Why it is here")] = new Scoped(
            Verdict.Pass,
            "each reason that fired is a full sentence with the values beside it, a reason the mapping has no sentence for fails rather than rendering a default, and a name that fired nothing says it is not on tonight's list, and breakout on volume's sentence states section 11's condition as that row's cell states it; on an evening the swing filter listed, the region names the rule and each gate with why it passed and the reasons as context, a name one gate short names the gate it missed with its words, how far short and its trade beside the line that it is not a pick, and a name the filter did not pass otherwise has no region whatever it fired",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Walk")] = new Scoped(
            Verdict.Pass,
            "previous and next on tonight's list are links, and either end says so rather than wrapping, asserted at both ends",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "Bulk price feed unavailable, banner")] = new Scoped(
            Verdict.Pass,
            "a night with no list shows the data date the store does have and draws no list at all, which is the half a banner above a stale list would not satisfy",
            ByReadSurface),
        // The phase 5 report, 5.7. The row states a figure and the deadline
        // follows it by three, which is assertable between two stated numbers
        // and in the policy that derives one from the other. What the figure
        // should be is a property of the running system, and it is carried as
        // an operating obligation read on the operational header rather than
        // waited for by a checkpoint.
        [CheckReach.Key(LimitsTable, "Nightly wall clock, at index size")] = new Scoped(
            Verdict.Pass,
            "the deadline is derived from this row's own figure at three times it, asserted in the document and in the retry policy together, with the figure stated as proposed and naming the surface that settles it",
            ByNight),

        // The run page, 5.6. Every one of these is a claim about a surface, so
        // each is reached by the check that draws the surface and reads it back.
        [CheckReach.Key(LimitsTable, "Base rate")] = new Scoped(
            Verdict.Pass,
            "the base rate is pinned per window above every record, read off the column the filler wrote beside each return, and the region refuses to draw at all with no pinned line rather than showing a figure a reader cannot judge",
            ByReadSurface),
                [CheckReach.Key("15.7 Tonight", "Reasons, per row")] = new Scoped(
            Verdict.Pass,
            "each reason on a drawn row is named with the values the store holds for it and the reason's own record beside it, in the dashed not-yet-measured state carrying its count against the minimum over the fixture, and over constructed records as the share, the count and the bar together where the verdict was not withheld and as the count against the named floor where it was",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Reason totals")] = new Scoped(
            Verdict.Pass,
            "each reason's count of the night's fired names as a bar out of the fired count with the count written on it, counted per reason off the stored listings and read off the Run page, no won or lost segment because nothing has scored on the night, and Tonight drawing none of it from 19.2",
            ByReadSurface),
                        [CheckReach.Key("15.10 Run", "Stale and failed, names carrying yesterday's bars")] = new Scoped(
            Verdict.Pass,
            "the stale names are listed rather than counted, over the index rather than the names with bars",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Stale and failed, the stage a night stopped on")] = new Scoped(
            Verdict.Pass,
            "a night whose feed does not answer writes a failed row naming the step, the reason and the requests it made, read back through the read API and drawn in the region; a night that stopped before its list is the night the run page opens on when no date is asked for, where the newest listing is the night before; a deadline or an allowance stop writes a stopped row against the step it stopped on, the actions step included; and a night refused before its first step writes a failed row under it",
            ByNight),
        
        [CheckReach.Key(FailureTable, "Earnings date missing, the earnings reason")] = new Scoped(
            Verdict.Pass,
            "the reason does not fire with no date on file and says not on file rather than a guessed date, with the horizon asserted either side of its boundary",
            ByExpectations),

        // The shortlist builder and tonight's list, 5.4.
        [CheckReach.Key(LimitsTable, "Nightly row coverage")] = new Scoped(
            Verdict.Pass,
            "a listings row exists for every index member on every night the store holds, with the fired and quiet rows partitioning the whole, and a member the night computed nothing for still getting one",
            ByListings),

        // The facts assembler and the change detector, 5.3. Two components on one
        // table's disjoint columns, which is what permits an inserter and a
        // different updater under a rule that forbids two owners for one
        // operation.
        [CheckReach.Key(CatalogueTable, "Facts assembler")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the facts row it inserts, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Change detector")] = new Scoped(
            Verdict.Pass,
            "the class declares the facts it reads and updates and nothing else, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Facts assembler")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Change detector")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Facts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and the two writers own disjoint columns of one row at one grain",
            ByMigration),
        [CheckReach.Key(FixtureTable, "facts")] = new Scoped(
            Verdict.Pass,
            "every declared fact and the source of each is asserted against a set written from the rules, and every value against the store it was read from rather than against a copy of the payload",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, "Write the facts file for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs the stage in the order section 14 states, writing the file and then comparing it, and its run log row records both",
            ByNight),

        // The move annotator, 5.2. It is the last of the six computed tables to
        // gain a deleter, which is why the store row covering all six is owed
        // here rather than where the first of them arrived.
        [CheckReach.Key(CatalogueTable, "Move annotator")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars it reads and the moves it inserts, updates and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Move annotator")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Indicators, swings, volume profile, levels, ladders, moves")] = new Scoped(
            Verdict.Pass,
            "all six tables carry the columns and types SCHEMA declares, and each is dropped at the same one-year boundary by its own writer, which the last of them gained here",
            ByMigration),
        [CheckReach.Key(FixtureTable, "moves")] = new Scoped(
            Verdict.Pass,
            "the largest single-day and multi-day moves over the committed bars are diffed against an expectation computed outside this repository from the captured payloads rather than frozen from a run",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, "Annotate the largest moves for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs the stage in the order section 14 states and its run log row records what it wrote and what it dropped",
            ByNight),
        
        // The universe screen, 5.1. Every one is read off the rendered markup
        // and matched against the store rather than by eye, which is what a
        // claim about a surface requires.
                                [CheckReach.Key("15.8 Universe", "Filters")] = new Scoped(
            Verdict.Pass,
            "one chip per trend state and one per sector, each a hash route carrying its value, and a filter narrowing the table while the strip keeps stating the whole index",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A name leaves the index")] = new Scoped(
            Verdict.Pass,
            "a departed name is absent from the universe and keeps its membership row with its leave date, asserted over the two the fixture holds",
            ByReadSurface),

        // Figure 9.1's five steps and the store they write, added at 5.0 when
        // the figures were first read at all. Each is asserted over the
        // committed fixture by the level expectations, which is the same
        // instrument that reaches the levels row of section 19.1.
        [CheckReach.Key("Figure 9.1", "Collect candidates")] = new Scoped(
            Verdict.Pass,
            "the four sources are collected over the fixture and the members of every band name their kind and date, swings, averages, retracements and shelves alike",
            ByExpectations),
        [CheckReach.Key("Figure 9.1", "Merge into bands")] = new Scoped(
            Verdict.Pass,
            "candidates closer than half a typical day's move join one band whose edges are its lowest and highest member, asserted against the expectation and at the merge distance either side",
            ByExpectations),
        [CheckReach.Key("Figure 9.1", "Add touches")] = new Scoped(
            Verdict.Pass,
            "a session reaching a band joins it as evidence and no band exists that only touches created, asserted over the fixture's own touch counts",
            ByExpectations),
        [CheckReach.Key("Figure 9.1", "Assign roles")] = new Scoped(
            Verdict.Pass,
            "bands above the close are resistance and below are support, with the nearest on each side marked immediate, asserted band by band against the expectation",
            ByExpectations),
        [CheckReach.Key("Figure 9.1", "Score strength")] = new Scoped(
            Verdict.Pass,
            "the strength of every band over the fixture matches the score the rule produces, member by member",
            ByExpectations),
        [CheckReach.Key("Figure 9.1", "Levels")] = new Scoped(
            Verdict.Pass,
            "the stored row carries the edges, the role, the strength and every member with its date and kind, diffed against the levels expectation",
            ByExpectations),

        // Figure 10.1's eight steps and the store they write. The figure the
        // phase 4 sign-off found unreachable, which is how the trailing stop
        // rule ran for a phase against a corpus that said something else.
        [CheckReach.Key("Figure 10.1", "Read the trend state")] = new Scoped(
            Verdict.Pass,
            "each of the four labels produces the shape this box states, the range and uptrend placing tranches and the downtrend and unclassified placing none with the reason named",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Place tranches")] = new Scoped(
            Verdict.Pass,
            "at most three, one per support band whose low edge is below the close, nearest first, average-only bands skipped and a straddling band keeping its full width, with the eligibility boundary asserted at the close itself",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Place stops")] = new Scoped(
            Verdict.Pass,
            "each stop is the low edge of the next band beneath in a range and the higher of that and the last swing low in an uptrend, the stops are strictly decreasing, and the invalidation is the lowest of them",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Attach conditions")] = new Scoped(
            Verdict.Pass,
            "exactly one of the four patterns matches each tranche, the order asserted in both directions over the three pairs that can both hold, with the fifth answer being the absence of the four",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Place exits")] = new Scoped(
            Verdict.Pass,
            "one per resistance band above the price, at most five, a band closer than two typical days' moves from the blended entry listed and not traded, and the top of the ladder a trailing rule",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Arithmetic")] = new Scoped(
            Verdict.Pass,
            "risk per tranche at the zone midpoint and reward to risk from the first tranche and the blended first two, asserted against cases computed by hand rather than against the code's own output",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Build the earnings trade")] = new Scoped(
            Verdict.Pass,
            "the three setups keyed to the print, each with its trigger, entry, stop and target, and none produced for a name with no date on file",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Apply the earnings rule")] = new Scoped(
            Verdict.Pass,
            "the last two prints' one-day moves stated against the stop distance, with a print outside the stored bars producing no figure rather than a wrong one",
            ByExpectations),
        [CheckReach.Key("Figure 10.1", "Ladders")] = new Scoped(
            Verdict.Pass,
            "the stored plan carries both books with every number and the band each came from, diffed against the ladder expectation",
            ByExpectations),

        [CheckReach.Key(FixtureTable, "bars")] = new Scoped(
            Verdict.Pass,
            "the fixture holds a year of daily bars per name, and the pipeline over them is asserted against a session count derived from the trading calendar rather than frozen from a run",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "news")] = new Scoped(
            Verdict.Pass,
            "the fixture holds captured articles with their publish dates and their text, readable without a network",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Corporate action checker")] = new Scoped(
            Verdict.Pass,
            "the class declares the feeds it reads and the stores it touches, including the refetch delete and the series state SCHEMA now declares, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Corporate action checker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Series state")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md. The marking itself is the corporate action checker's and is claimed by its own failure row, not here",
            ByMigration),
        [CheckReach.Key(FailureTable, "A split or dividend not caught")] = new Scoped(
            Verdict.Pass,
            "a real captured action on a current member triggers a full-year refetch, the replacement is atomic, a failure of the check itself marks the name suspect with its reason rather than passing, a suspect name is asked for again on the nights its retries allow and not after, a new action starts its count again, and the run page's stale and failed region names a suspect name on every night it stays suspect, with when it was last asked for and why from the night its retries are spent",
            ByActions),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.CorporateActions.ActionsStep)] = new Scoped(
            Verdict.Pass,
            "the action feed is read once per kind and only current members with an action are refetched, and of the captured answer's four dividends the one a member the night stores paid is handed to the keeper and kept once as the answer files it",
            ByActions),
        [CheckReach.Key(FailureTable, "A gap in one name's series, chart")] = new Scoped(
            Verdict.Pass,
            "the holed series is refused with its date named, the clean one is unaffected, and the chart draws one candle per stored session with none for the missing one, so the gap is visible as an absence rather than closed over",
            ByGap),
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, a volume pane")] = new Scoped(
            Verdict.Pass,
            "one volume bar is drawn per candle on the same time axis, counted off the rendered markup",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the moving averages")] = new Scoped(
            Verdict.Pass,
            "the three averages are drawn as paths on the candles' own price scale, counted off the rendered markup, broken where the average has no value rather than joined across it, and a line whose length does not match the sessions is refused",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "Fewer than 200 bars for a new index member, 200-day average")] = new Scoped(
            Verdict.Pass,
            "every session with fewer than two hundred bars behind it records its long average as absent with the bar count that explains it, and no session with two hundred records it absent, asserted over the committed fixture",
            ByExpectations),
        // The three rows section 19.1 never named. The fixture has held a
        // membership expectation since 1.1, a fetch expectation since 2.1 and a
        // series state expectation since 1.6, and the table listed none of
        // them: it listed ten files and the fixture holds three it does not
        // name. `fixture-replay` found the third by reporting a populated table
        // nothing expected, and the first two had been unlisted for two phases.
        // The rows are written at 4.0 and they pass on the day they are
        // written, because what they describe has existed all along.
        [CheckReach.Key(FixtureTable, "membership")] = new Scoped(
            Verdict.Pass,
            "the constituents the fixture's captured payload carries are diffed against the stored spans, with the unknown join date kept as unknown rather than folded to a value outside the index that enforces uniqueness",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "fetch")] = new Scoped(
            Verdict.Pass,
            "the bars a night stored from the bulk file are diffed against the file's own rows, and the names it carried nothing for are counted rather than inferred from an absence",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "series state")] = new Scoped(
            Verdict.Pass,
            "every name the corporate action check reached carries a state, and a name whose own check failed is suspect with its reason rather than absent",
            ByExpectations),
        // ---- 4.1, the nightly chain, the trend state and the ladder row ----

        // The five stages the night now runs in section 14's own order. Four of
        // them existed and no night ran one: the swing finder, the volume
        // profile builder and the level builder were called only from the
        // suite, which is what one step over nine computations hid.
        [CheckReach.Key(NightlyRunSteps.Heading, "Compute the indicators for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs it in the order section 14 states and the store holds the rows afterwards",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.NightlyRun.ChartAveragesStep)] = new Scoped(
            Verdict.Pass,
            "the night runs it after the indicators and the store holds a row for every average of every name afterwards, each naming its pull or why none was read",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Mark the swings for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs it after the indicators and the store holds the rows afterwards, where before 4.1 no night ran it at all",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Build the volume profile for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs it after the swings and the store holds the rows afterwards, where before 4.1 no night ran it at all",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Build the levels for every name.")] = new Scoped(
            Verdict.Pass,
            "the night runs it after the profile, which is the order the levels depend on, and the store holds the bands afterwards",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Classify the trend state and build the ladder for every name, writing a row whether or not it carries a tranche (see: A ladder row is written for every index member every night) (see: The trend classifier returns its label to the ladder builder).")] = new Scoped(
            Verdict.Pass,
            "the night runs it last of the five and writes one row per index member, counted against the membership expectation rather than against the names carrying a plan",
            ByNight),

        [CheckReach.Key(CatalogueTable, "Trend classifier")] = new Scoped(
            Verdict.Pass,
            "the class declares the indicators and swings it reads and declares no write, which is what its row says in words, and the declaration matches its matrix row cell by cell",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Trend classifier")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, including the run log cell this checkpoint blanked: the row gave it a write and its catalogue row says it writes nothing",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Ladder builder")] = new Scoped(
            Verdict.Pass,
            "the class declares the levels, indicators and calendar it reads and the ladder it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Ladder builder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, against the row contradiction E repaired at 4.0",
            ByAccess),
        // 6.1, the fundamentals. The store's own row, the fetcher's catalogue row
        // and its matrix row, which are the three places one component is declared
        // and which the reconciliation reads against each other.
        [CheckReach.Key(StoresTable, "Fundamentals")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and the store is asserted to be one the file describes",
            ByMigration),
        [CheckReach.Key("15.10 Run", "Stale and failed, documents refused by admissibility")] = new Scoped(
            Verdict.Pass,
            "the refusals are read back off the region's own markup against the rows the store holds, with the category beside each document and its address drawn rather than counted, the count per category above them, the admitted documents in the same table on the same night not drawn, and no body drawn for any of them",
            ByReadSurface),
        // 6.3, the admissibility test. The limits row and the two failure rows
        // are the behavioural half and the store row below is the shape half,
        // which fail apart: the store could hold the right columns while nothing
        // refused anything, and every category could be refused into a table with
        // no room for the reason.
        [CheckReach.Key(LimitsTable, "Source admissibility")] = new Scoped(
            Verdict.Pass,
            "each of the four denied categories, the missing publish date and the unretrievable text is reached by a document the fixture holds, the six real documents it holds are admitted, a document failing two gates is refused by the kind rather than by the date, the row's categories and the thresholds it states are read off it against the constants the rule reads, a page at each count the row states is refused and one below it admitted, and each marketing page the fixture holds carries the markers its expectation counts",
            ByAdmissibility),
        [CheckReach.Key(FailureTable, "A source is returned but its text cannot be retrieved")] = new Scoped(
            Verdict.Pass,
            "the document with no text is refused for that and nothing else, the row it leaves carries no body, and the run log line names its address and the reason the fetch gave, which is the case the measurement produced rather than constructed",
            ByAdmissibility),
        [CheckReach.Key(FailureTable, "A document's publish date falls outside the window the pass asked for")] = new Scoped(
            Verdict.Pass,
            "one document is admitted for a window that holds its date and refused for one that does not, with both edges of the window asserted to be inside it, so the rule is about the window the pass asked for rather than about the document's own age",
            ByAdmissibility),
        // 6.3's three fixture rows. The inadmissible document row is six claims
        // rather than one, decomposed here at the checkpoint the six documents
        // arrive at, and each names the rule that refuses it rather than the
        // document that trips it: a document is what the fixture holds and the
        // rule is what the row claims.
        [CheckReach.Key(FixtureTable, "an inadmissible document, a machine-generated price forecast")] = new Scoped(
            Verdict.Pass,
            "refused on a price word paired with a prediction word in the title or the address, on an address whose last segment is the forecast, or on a stated algorithmic projection in the text, with four real reporting headlines pairing forecast with revenue asserted to be admitted",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an inadmissible document, a broker marketing page")] = new Scoped(
            Verdict.Pass,
            "refused on a regulatory risk warning, or on a leveraged-product term beside an invitation to open an account, with a page the fixture holds refused by each half, invitation language alone asserted to refuse nothing, and the cost of the rule stated rather than left to be found",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an inadmissible document, a summary written by another AI system")] = new Scoped(
            Verdict.Pass,
            "refused where the page declares that a system wrote it, and only then, with a captured article titled for the subject asserted to be admitted so the marker is a phrase rather than the two letters",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an inadmissible document, a quote page carrying no article")] = new Scoped(
            Verdict.Pass,
            "refused where the address or the title says it is a symbol page and no paragraph of it runs to the measured length, both halves required, with the same address carrying an article asserted to be admitted",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an inadmissible document, a page with no publish date")] = new Scoped(
            Verdict.Pass,
            "refused for the absence alone, over a document written to be admissible in every other respect, so the date rule is what refuses it rather than something else firing first",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an inadmissible document, a page whose text cannot be retrieved")] = new Scoped(
            Verdict.Pass,
            "refused before anything else is judged, because a document with no text is nothing to judge, and the run log names its address and the reason the fetch gave",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "source documents")] = new Scoped(
            Verdict.Pass,
            "every document the intake stored, with the verdict the rules reach on it and the body kept on an admission and dropped on a refusal, diffed against what those rules produce over the documents the fixture holds",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "refused documents")] = new Scoped(
            Verdict.Pass,
            "every document refused, with the category that refused each, the count per category the run log line states, and the order that decides which of two failed gates the row records",
            ByAdmissibility),
        [CheckReach.Key("15.9 Name", "Research not yet written, the researched sections absent with one line saying they have not been written")] = new Scoped(
            Verdict.Pass,
            "a name with no accepted section is drawn with the line saying its researched sections have not been written, read back off the markup, over a store whose other names carry research",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research not yet written, beside the computed sections rendered whole")] = new Scoped(
            Verdict.Pass,
            "the same page carries the chart, the level summary, the plan tables and the numbers section in full beside that line, asserted on the markup that carries the line",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research stale, one line naming which of the four triggers fired")] = new Scoped(
            Verdict.Pass,
            "a name whose section predates its stored filing and its passed earnings date is drawn with one line naming both, which is the line the shipped judge writes to the run log over the same store, and a name whose research stands is drawn as standing",
            ByReadSurface),
        // 6.11, the phase report. The report exporter's two rows and the surface it writes, and
        // the harness's own matrix row, which had waited here since 0.5.
        [CheckReach.Key(CatalogueTable, "Report exporter")] = new Scoped(
            Verdict.Pass,
            "the class declares an empty access, which is a claim rather than an omission, and it matches a row reading the API and writing a file the person exporting chooses where to keep, which is no store",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Report exporter")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank and the declaration is empty, asserted cell by cell",
            ByAccess),
        // 12.6, the comparison files, which the read surface writes when started with its argument.
        [CheckReach.Key(CatalogueTable, "Comparison files")] = new Scoped(
            Verdict.Pass,
            "the class declares an empty access, and it matches a row reading the API and writing files in a folder the repository ignores, which is no store",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Comparison files")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank and the declaration is empty, asserted cell by cell",
            ByAccess),
        [CheckReach.Key("15.4 The two surfaces", "The exported report")] = new Scoped(
            Verdict.Pass,
            "the file the export route offers is a document of its own opening in the light palette, carrying one script, which switches the palette at its one toggle, and no router link, no form and nothing fetched, every disclosure open, the name page's own marks and written sections byte for byte with the script taken out and no value the page does not state, one candle for each session the store holds for the name, and an opening line stamped with the instant of the export in New York's time",
            ByReadSurface),
        [CheckReach.Key(MatrixTable, "Replay over copies")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank, read against the catalogue row's words for what the replay reads and writes, which name no store the matrix carries",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Verification harness")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is blank, read against the catalogue row's words for what the harness reads and writes, which name no store the matrix carries, and every store the suite opens is a temporary one outside the data root",
            ByAccess),
        // 11.4, the night's own request, after the filings refresh.
        [CheckReach.Key(NightlyRunSteps.Heading, "Ask for six reports taken in turn across the S&P 500's, 400's and 600's pages, one name at a time in that order and each page's own order across its families, a sector heavyweight on the night it is bought and never on a night it is carried, a page with no name left passing its turn, one request a name marked as asked by the night unless that name has one outstanding or being written and none on a night no page lists a stock, and leave them queued, starting no drain: the off-peak run starts the drain five minutes after each peak window ends, whose passes are its own runs at the off-peak rate with their calls and their requests on their own rows (see: The six reports a night are taken in turn across the three indices, one at a time in the page's order) (see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends).")] = new Scoped(
            Verdict.Pass,
            "over the fixture's night, on which no family passes a stock, the night asks for no report, starts no drain, runs after the filings refresh with no model call and no request, and its row says why; over a constructed night the families drew, seven listed across two cards with one held back and one past five, it asks for the first six places in the page's order and no other, each marked as asked by the night; over a night before the families it asks down the swing filter's order, worked out by the test's own arithmetic off the gate rows rather than the stored rank, the improving business first where that night stored its readings; a name with a request waiting gets none, the next is asked for and the row says so, and a night run again for an earlier session asks for none; and over a constructed night the stocks the sector heavyweights bought that night are asked for after the families' picks in the order of their sectors, one already on a card asked for once, and a holding carried from an earlier month is asked for never; and over a constructed night of the three indices the S&P 500's, the S&P 400's and the S&P 600's names are asked for in turn, an index's sector heavyweights' buys after its families' picks, the S&P 600 holding no second name passing its turn, each row naming the list it is on",
            ByNight),
        [CheckReach.Key(LimitsTable, "Reports the night asks for")] = new Scoped(
            Verdict.Pass,
            "the night asks for at most the constant the row states, over a constructed night listing more than it, and the launcher it was handed is asked to start one drain; over constructed lists and a constructed night of the three indices the six are taken in turn, two each where every index has picks, an index with none passing its turns and a name two lists hold taken once",
            ByNight),
        [CheckReach.Key("15.10 Run", "Tonight's order, the three orders of tonight's list over the twenty each would draw")] = new Scoped(
            Verdict.Pass,
            "the region is drawn by the run route, and each order's twenty are the first rows the projection's own ordering gives on each recorded night, read off the region against constructed nights of more than twenty fired rows where the three orders draw different rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Tonight's order, the old order named as the benchmark")] = new Scoped(
            Verdict.Pass,
            "the order the list had before phase 10 is the row marked the benchmark, and it is drawn first, read off the region's markup",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Tonight's order, the setups each order drew")] = new Scoped(
            Verdict.Pass,
            "each order's count of drawn rows whose plan computes a reward to risk is read off the region against a count worked by hand over constructed nights, a drawn row with none counting for nothing",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Tonight's order, the setups whose whole window has closed")] = new Scoped(
            Verdict.Pass,
            "each order's closed-window setups are read off the region against counts worked by hand over constructed nights either side of the sixty-third session after a listing",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Tonight's order, the blocks holding one against the floor")] = new Scoped(
            Verdict.Pass,
            "each order's blocks are read off the region against counts worked by hand over constructed nights either side of a block edge, with the floor drawn beside them, and a night that recorded no band strength is left out",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Tonight's order, no comparison drawn before every order reaches it")] = new Scoped(
            Verdict.Pass,
            "the region states that no comparison is drawn while any order holds fewer blocks than the floor and says the comparison is due once every order reaches it, over constructed nights either side of the floor",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the verdict field stating what the last look read and what triggers the next")] = new Scoped(
            Verdict.Pass,
            "the field states what the last look came to, how many looks remain and the block count the next waits for, read off the region over a record at its first look and over one below the floor of blocks, which states no verdict at all",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the nightly figure beside it labelled as monitoring")] = new Scoped(
            Verdict.Pass,
            "the running figure is drawn as monitoring rather than as a verdict, with the setups and the share they won against the calibrated bar, read off the region",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the Poisson-binomial tail labelled and deciding nothing")] = new Scoped(
            Verdict.Pass,
            "the tail that assumes the setups independent is drawn beside the verdict saying so, read off the region, and the arithmetic behind it is the live family's own",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, each look's setups and the share they won against the bar the calibration set")] = new Scoped(
            Verdict.Pass,
            "the look's row carries the setups its blocks hold and the share of them that won against the mean calibrated bar, read off the region against a record worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the level that look spent and whether it crossed its boundary")] = new Scoped(
            Verdict.Pass,
            "the look's row carries the level the spending function released at that look and whether the record crossed the boundary found over its own arrangements, read off the region against the level computed from the candidate's own",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the smallest excess that look could have detected")] = new Scoped(
            Verdict.Pass,
            "each look states the smallest excess it could have detected beside what it read, named on the region as the approximation it is",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the design effect and what a loss cost in multiples of the planned risk")] = new Scoped(
            Verdict.Pass,
            "both are drawn in the reported line the region ends with, from the blocks' own scatter and the losses' own returns over the risk their plans stated, and the line says they are tested nowhere",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the setups entered and stopped on one session and those stopped out on a session the name reported on")] = new Scoped(
            Verdict.Pass,
            "both counts are drawn in the reported line, the first over the losses whose fill the store does not place and the second over the losses whose resolving session the calendar dates as a print",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, the step the graph stands at with its level and the count of distinct trials")] = new Scoped(
            Verdict.Pass,
            "the step and the level the graph gives are drawn on the candidate's own entry and the count of distinct trials on the region, read off the markup over a family of one and over the region handed counts of names and trials apart, each drawn from its own field; the level is 0.05 over the trials over constructed registers worked by hand, a candidate retired after its first look was read staying counted and one retired unread counted in none, three candidates whose first looks were read before six more registered sharing 0.05 over 9 with them, and a look keeping the bar of the count as of its night, crossing at 0.05 alone and not at 0.025 beside a rule evaluated with it",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Candidates' records, no name anywhere in it")] = new Scoped(
            Verdict.Pass,
            "every ticker the store holds is looked for inside the region as the run route draws it, and the shadow column the night writes for every member reaches no screen",
            ByReadSurface),
        // 6.9, the theme research runner and the search tool. The component, the record one
        // theme pass writes and every member of its industry reads, section 17's three rows
        // about a theme search, and section 18's four rows about what a search returns and a
        // theme that could not be refreshed.
        [CheckReach.Key(CatalogueTable, "Theme research runner")] = new Scoped(
            Verdict.Pass,
            "the class declares the theme store and source documents it reads and inserts into, the run log it reads and appends to and the search tool it reads, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Theme research runner")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is where the runner reading no membership is a claim: the industry it researches is handed to it by the name's pass that read it",
            ByAccess),
        [CheckReach.Key(FixtureTable, "theme record")] = new Scoped(
            Verdict.Pass,
            "one theme pass over the fixture's recordings writes one record for the theme and the industry that maps to it, handed every page its search kept in the order the tool ranked them, its prose the recording its request is keyed on, and a second member of the industry opened the same evening searches and calls for nothing and draws the same record, against the expectation derived from section 12's rules and the capture's own bytes",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Theme search parameters")] = new Scoped(
            Verdict.Pass,
            "the request a theme pass made names the industry and no ticker, carries the quarter's two dates, names the industry list and no other site, and asks for the page's text and its publish date, read off the body the feed sends for that request and off the bytes a live feed sent over a handler",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Source lists")] = new Scoped(
            Verdict.Pass,
            "every page the whole replay's theme search stored is from a site the industry list carries, the result from a site it does not carry is nowhere in the store, and both lists carry a review date and sit under the tool's domain limit",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Scheduling of queued work")] = new Scoped(
            Verdict.Pass,
            "a theme refresh asked inside a peak window of the configured prices starts nothing, makes no request and names the UTC instant the window closes on its run log row, a name opened then is written without it, and the one paid call the whole replay's theme pass made started outside every configured window",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A search returns snippets rather than full page text")] = new Scoped(
            Verdict.Pass,
            "a search answering with a result that has no text and one whose text is shorter than its snippet stores no document and calls for nothing, the run log records each address as short of a document, and the cycle is absent with the reason every candidate failed that way",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A search returns a site the applicable list does not carry")] = new Scoped(
            Verdict.Pass,
            "the result from a site the industry list does not carry is dropped and its site named on the run log, and over the captured company search the seven results from sites the list does not carry are named for their site before their text is read, two of them having none",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The search tool is unavailable")] = new Scoped(
            Verdict.Pass,
            "with the search tool not answering, the theme pass does not start and the stored theme record is as it was, and the name's pass writes every section of its own from its filings and news with the cycle absent and its reason",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A theme refresh fails while a name's pass depends on it")] = new Scoped(
            Verdict.Pass,
            "with the search refused, every section of the name's own is written and stored, the theme record is as it was, and the page draws every section but the cycle and one line saying the theme could not be refreshed, read back off the markup, and a cycle written before that refresh under its own date beside the line",
            ByReadSurface),
        // 6.8, the research runner. The component, the record one pass writes over the
        // fixture's recordings, one pass an open, figure 12.1's two boxes the runner is,
        // section 18's cloud model row and the halves of its two local lane rows the
        // paid path and the page's option make true, and the name page's regions a
        // written section is drawn in, with tonight's count of fresh prose against reused.
        [CheckReach.Key(CatalogueTable, "Research runner")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, facts, fundamentals, research store, theme store, source documents and run log it reads, the research store and source documents it inserts into and the filings archive and news feed it reads, and the declaration matches this row, repaired at 6.8 to name the research store and the run log and at 6.9 to name the membership its industry is read from, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Research runner")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is where the runner writing no fundamentals and no facts is a claim: it reads the quarter a fetch stored and never writes one",
            ByAccess),
        // 9.2, the request drain. The worker's half of the request store: what it
        // takes, and what it settles under.
        [CheckReach.Key(CatalogueTable, "Request drain")] = new Scoped(
            Verdict.Pass,
            "SCHEMA gives it the update on the request store and the insert of the night's own request, its own source carries the claim, the settle and that insert, and the verbs the row names are ones the worker dispatches, names in its help and the runbook shows",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Request drain")] = new Scoped(
            Verdict.Pass,
            "the row reads and writes the request store, reads the listings for the night's own request, and appends to the run log through the pass it runs, and every other cell is blank: the drain writes no research, which is the claim the blanks carry",
            ByAccess),
        [CheckReach.Key(FixtureTable, "research record")] = new Scoped(
            Verdict.Pass,
            "the pass over the fixture's recordings stores every version with the lane that wrote it and the checker's verdict, each draft byte for byte the recording its request is keyed on, the documents fetched, admitted and refused, what each section was handed in order, the stages in the order they landed and what the paid calls cost, against the expectation derived from section 12's rules and the lane configuration, with the lane comparison run both ways over one evidence set",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Research passes per name per open")] = new Scoped(
            Verdict.Pass,
            "a second open of a researched name writes, asks and fetches nothing and its row says so, read off the run log rather than a return value, and so does a second open of a name whose pass found nothing to write from, which the per-section rule alone let fetch again; a pass the page asks for explicitly still runs, and a later day's open still does",
            ByExpectations),
        [CheckReach.Key("Figure 12.1", "A pass is warranted")] = new Scoped(
            Verdict.Pass,
            "over constructed versions of every state the rule reads, a pass warrants the sections never written, left out on an earlier day, refused, and accepted and gone stale by the judge's own trigger, and not those accepted today, waiting on the checker or left out today, read off the pass's own row, with the industry cycle warranted for the theme the name's industry is where no theme pass has written it",
            ByExpectations),
        [CheckReach.Key("Figure 12.1", "Write the sections")] = new Scoped(
            Verdict.Pass,
            "each section is written by the lane the configuration assigns it, asserted from both ends over the requests each recorded model was asked, a section refused once is written again in the same pass and the short version last from the sections accepted, and every stored draft is the recording its request is keyed on",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold, the section is left for the paid path")] = new Scoped(
            Verdict.Pass,
            "at a context too small for the two sections handed the release, neither reaches the local model and both are asked of the paid model in the same pass, while the writer's own row names each with the reason",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The local model is unavailable, a pass on demand writes the paid lane's sections and leaves the local lane's absent")] = new Scoped(
            Verdict.Pass,
            "with the local model not answering, a pass writes exactly the paid lane's sections through the paid model and stores no row by the local one, and names each local lane section with the reason the writer recorded",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold, the option to have it written")] = new Scoped(
            Verdict.Pass,
            "a name whose section the machine could not hold is drawn with a control asking the paid model to write the local lane's sections, the option read off the form a press would send, with the cost stated before it",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The local model is unavailable, the option to have the paid model write them")] = new Scoped(
            Verdict.Pass,
            "after a pass the local model did not answer, each local lane section is drawn absent with its reason and the page offers the control asking the paid model to write them, read off the form a press would send",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "Cloud model unavailable")] = new Scoped(
            Verdict.Pass,
            "a rewrite asked with the research model not answering stores no section and fetches no document, and the page still draws every stored section under the date the store holds with a line saying the pass did not start, and a name with nothing stored is drawn with the control that writes it later",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The short version")] = new Scoped(
            Verdict.Pass,
            "the accepted short version is drawn above the chart, the table of moves and every other written section, its paragraphs the stored prose drawn as text and its date beneath them with its model on the element, from 18.4 each claim it cites listed beneath it once with a link to the region drawing it, read back against the store and the claims its row holds, and a name with none draws a summary written by code under the heading its record names, refused, not written or no research, each part read off the page against the store and the plan the trade gate read",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What it sells, the numbers, the cycle, the two cases, the risks")] = new Scoped(
            Verdict.Pass,
            "every accepted section is drawn once in section 4's order, the key beneath the chart's figures and before the plan, what the company sells and its segments after the plan and before the numbers, the two cases after them and the risks after those, each with the date the store holds and its model on the element, every section figure 12.2 names placed exactly once, and the cycle drawn from the theme record for the name's industry, or absent with the reason the pass stored where the theme's search found nothing to write it from",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research not yet written, a control that writes them with its cost stated before it is pressed")] = new Scoped(
            Verdict.Pass,
            "a name with no research draws a control asking a plain pass for it, preceded by the priced passes the run log holds, what they cost and the most one cost, read against sums of the store's own rows, and the route the control reaches starts the worker's verb with what the form asks, refuses a request without the page's header or for a name the index does not hold, and writes nothing",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research stale, the stored sections rendered with their own dates")] = new Scoped(
            Verdict.Pass,
            "a name whose sections predate its newest filing draws every accepted section under the date the store holds beside the stale line",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research stale, the option to have them rewritten")] = new Scoped(
            Verdict.Pass,
            "the same page offers a control that rewrites the stale sections, with the cost before it, and offers none on the day a pass ran, where a second plain pass writes nothing",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research paused, with the stored sections still rendered under their own dates")] = new Scoped(
            Verdict.Pass,
            "at the day cap the page draws the pause line and every accepted section under the date the store holds, and no control, since a press would be refused",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, the reports carrying fresh prose against reused")] = new Scoped(
            Verdict.Pass,
            "from 19.7 the research card's operations count the names with a section accepted on the night against those whose accepted sections all predate it, over the names with any accepted section as of the night, against counts of the test's own and figures stated in advance over rows either side of the night and in every status, and the run route draws it where the tonight route draws none",
            ByReadSurface),
        // 6.7, the spend cap and the paid lane. The component, the run log's row it
        // makes true, section 17's cap, section 18's row about reaching it in its two
        // halves, and the two pages that state what research spent and that it paused.
        [CheckReach.Key(CatalogueTable, "Spend cap")] = new Scoped(
            Verdict.Pass,
            "the class declares the run log it reads and appends to and the research model it holds, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source, with the two runners' rows no longer reading the model",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Spend cap")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is where the cap reading and writing the run log and touching no other store is a claim",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Run log")] = new Scoped(
            Verdict.Pass,
            "every shipped component that writes a store declares a row of its own on the run log and the three that write nothing declare none, read in both directions over the declarations and against each row's Writes cell, with the row's own words read off the document; the spend the log carries is written by the spend cap for every paid call, asserted over the store",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Spend cap")] = new Scoped(
            Verdict.Pass,
            "the day cap and the month cap each refuse on their own over constructed ledgers, at the UTC edges either side, a call that could take spend past either is refused before it is made, the ledger is read off the run log rather than kept, and the row's proposed figures are read off the document against the constants",
            ByExpectations),
        // 12.6's correction, the model profiles: section 17's three rows, and section 18's row about a key the
        // secrets file does not hold in its two halves, the job stopping and the line the run page draws.
        // 12.6's correction, the news labeller: its catalogue and matrix rows, its two stores, section 14's step,
        // section 17's five rows and section 18's eight.
        [CheckReach.Key(CatalogueTable, "News labeller")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, listings, gate results, fundamental readings, articles and run log it reads, the paid model it asks through the spend cap and the labels and run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "News labeller")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "News articles")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "News labels")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(NightlyRunSteps.Heading, "Start no news labeller, writing the night's row saying the off-peak run labels tonight's list five minutes after each peak window ends, a process of its own that labels the stored admitted articles of the names on the newest night's list, of every name a report is written for and then of every other member holding one it has not labelled, each name's own newest first and every one of them over the thirty days before the night, through the local model one article at a time under a pin of its own, with every call on the labeller's own run and never the night's, bounded by its own time and month limits, the row saying on a night run again for an earlier session that its list is not tonight's (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own) (see: The news labeller labels the S&P 500's list, every name a report is written for and then every other member holding a story it has not labelled).")] = new Scoped(
            Verdict.Pass,
            "over a constructed night the launcher the night was handed is asked to start no labeller and no drain, the night's row after its own request saying the off-peak run labels tonight's list, with no model call on it; a night run again for an earlier session says its list is not tonight's, the night's source asks its launcher for neither, and the off-peak run's script, in its check mode over temporary repositories, builds main's own commit and refuses a checkout off main or ahead of origin/main",
            ByNight),
        [CheckReach.Key(LimitsTable, "News labelling window")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the labeller sends each listed name's admitted articles of the window newest first and none outside it, the window, the count a name and the cut read off the document against the constants, and the counter stores each article cut at the instruction's length",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "News labeller time limit")] = new Scoped(
            Verdict.Pass,
            "a labeller whose limit, counted from its start with its wait for the lock inside it, has passed sends nothing more and names the limit as its stop, a run stops before the local run's next slot, and a batch runs past the limit to its own instant, the twenty minutes read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "News labeller month limit")] = new Scoped(
            Verdict.Pass,
            "a month whose paid runs spent the limit sends nothing and names the limit as its stop, and a run on the local model reads nothing spent and adds nothing, the five dollars read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Unreadable answers for a digit")] = new Scoped(
            Verdict.Pass,
            "the instruction refuses a reason holding a digit by that cause, and the labeller stores an answer it cannot read with its cause and counts it by cause on its row",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "News article retention")] = new Scoped(
            Verdict.Pass,
            "the counter drops an article older than the retention and keeps the day's, the thirty-one read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The local model does not answer")] = new Scoped(
            Verdict.Pass,
            "a runtime that is gone stops the labeller with the model named as its stop and why, and a story the runtime refuses twice is left with no row, counted as not answered and asked again by the next run",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An answer the labeller cannot read")] = new Scoped(
            Verdict.Pass,
            "an empty answer and one cut off at its budget are asked for once more, and one cut off twice is stored as unreadable with its cause, counted by cause on the run's row and not sent again under the profile",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The labeller's month limit reached")] = new Scoped(
            Verdict.Pass,
            "a month at the limit sends nothing and names the limit as its stop with the names reached",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No label pin is written, or the run differs from the newest one")] = new Scoped(
            Verdict.Pass,
            "a run with no pin and a run whose model, instruction, window or file differs from the pin each make no call, label nothing and name the pin as their stop, the row naming how one is written or the part that differs",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The labeller's time limit passes")] = new Scoped(
            Verdict.Pass,
            "a limit passed partway sends nothing more and names the limit as its stop, the article after it left for the next run, and the local run's next slot stops a run the same way",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Another local process holds the local model's lock when the labeller would ask")] = new Scoped(
            Verdict.Pass,
            "a lock held a quarter of an hour is waited for inside the limit with the minutes on the run's row, and a lock held past the limit leaves the run asking nothing with the lock as its stop and why",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An article refused by admissibility")] = new Scoped(
            Verdict.Pass,
            "an article the counter stored refused is never among the requests and is counted on the run's row as refused",
            ByExpectations),
        // The store's copy, on the operator's ruling of 2026-10-02.
        [CheckReach.Key(CatalogueTable, "Store backup")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars and run log it reads and the run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Store backup")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.FixtureExpectations.StoreCopyStep)] = new Scoped(
            Verdict.Pass,
            "over a constructed night the night's row after the labeller's says the copy's own run copies the store and no copy stands in the folder, a night run again for an earlier session and a night handed no launcher writing the same row, and the night's source asks for none",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.FixtureExpectations.WaitingVariantStep)] = new Scoped(
            Verdict.Pass,
            "over a constructed night the waiting variants' row stands between the survivors' and the picker's with no model call or request on it, saying none waits; and over a constructed store a waiting variant walked from its live rule's orders, by hand on both sides of its floor, and registered the night after a slot frees",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.FixtureExpectations.SurvivorStep)] = new Scoped(
            Verdict.Pass,
            "over a constructed night the survivors' row stands between the store copy's and the waiting variants' with no model call or request on it, saying none is queued; and over a constructed store a queued survivor walked to the newest night's setups, its one pick stored with the night's close, nothing stored twice on a second walk and the step's row counting what it did",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.FixtureExpectations.JudgeStep)] = new Scoped(
            Verdict.Pass,
            "over a constructed night the launcher the night was handed is asked to start the AI stock picker once, its row the last the night writes with no model call on it, a night run again for an earlier session starts none and says so, and the night's source constructs no reader of the judge's tables",
            ByNight),
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopyLine)] = new Scoped(
            Verdict.Pass,
            "the newest copy's time, folder read back against the surface's data root and copies kept, a newer attempt that made none with why, a start with no end read as waiting within a copy's longest wait and an hour and as ended before it finished past it, the copies gone named, and a store holding no copy's row, each read off the page",
            ByReadSurface),
        // The 13.10 correction of 2026-10-08: the checklist's two items on the copies, and section 18's rows on a copy
        // ended before it finished and on copies gone that no copy removed.
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopiedItem)] = new Scoped(
            Verdict.Pass,
            "held by a copy made since the night began, by a start since it waiting and by none started before the copy's own run after the night, failed by a start past a copy's longest wait and an hour with no end, by an attempt since that made none and by none started once that run's instant has passed, and not read over a store holding no copy's row, each worked by hand over constructed rows",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopiesKeptItem)] = new Scoped(
            Verdict.Pass,
            "held where the newest copy's row names no copy gone, failed naming each where it does, and not read before any copy was made, each worked by hand over constructed rows",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A store copy ended before it finished")] = new Scoped(
            Verdict.Pass,
            "a copy ended while it waited leaves its start on the run log, stamped at both ends with its start, and no end, worked over a constructed store whose wait is ended from outside",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Copies of the store gone from their folder that no copy removed")] = new Scoped(
            Verdict.Pass,
            "a kept copy removed by another hand is named as missing on the next copy's row and on no later one, counted among neither the kept nor the removed, worked over a constructed folder",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Store copies")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the copy is made, opened and read, the newest two kept with each read before an older one is removed, each wait worked by a clock the copy's own wait moves, and the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A store copy that does not open and read")] = new Scoped(
            Verdict.Pass,
            "a kept copy whose header is damaged is named as unread on the row and nothing is removed, the newer copy kept beside it",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The night, its drain or its labeller still holding the store after twenty hours")] = new Scoped(
            Verdict.Pass,
            "a night holding its lock for twenty hours leaves no copy and a failed row naming the night as what still held the store",
            ByExpectations),
        // The breakout's and the drift's market switches, on the operator's ruling of 2026-10-03.
        [CheckReach.Key(CatalogueTable, "Market series fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars it reads, the market series it reads and inserts and the run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Market series fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Market series")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Market switches")] = new Scoped(
            Verdict.Pass,
            "each switch read by hand at its edge over constructed closes on the exchange's sessions, a day the VIX is quoted on that is no session passed over and a missing close closing it, every session read as the ideas' run reads it, a switched rule firing where its family's rule fires on a night its switch is open and on none where it is closed, the night's fetch over the window stated, and the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The provider refuses or sends nothing for the index or the VIX on a night")] = new Scoped(
            Verdict.Pass,
            "a refused series stores nothing and is named on the fetch's own row, which is written ok, and a series sent without the night's session says so, while a switch whose closes the store does not hold is closed with its reason on the family evaluator's row",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The drain stops on an error outside a pass")] = new Scoped(
            Verdict.Pass,
            "the guard over a drain's work that throws writes one row under a run of its own named for the drain's start, its stage, its outcome and the error with no path a machine roots, says so in the line the verb prints, and over work that finishes writes none; the queue page and the run page's checklist read the row back",
            ByReadSurface),
        // 14.1, a family rule's record read by its name and guarded by a replay.
        [CheckReach.Key(CatalogueTable, "Family replay")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars, the market series, the indicators, the levels, the earnings reactions, the gate results, from 20.4 the companies, release documents, release readings and reading pins, the family results, the family trades and the candidate register it reads and the run log it reads and writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Family replay")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FailureTable, "A replay at a family rule's registration finds a trade the rule would keep differently")] = new Scoped(
            Verdict.Pass,
            "over a store whose night the evaluator and the recorder ran, a stored trade whose end and result alone differ from the replay's restarts its rule at the registration with that trade named on its row and in the line the verb prints, while every rule the replay reproduced carries its record on from its first registration",
            ByExpectations),

        // 15.2, the readings the S&P 400's and 600's rules and their sweeps read: section 17's three rows and section 18's.
        [CheckReach.Key(LimitsTable, "Liquidity floors of the 400's and 600's rules")] = new Scoped(
            Verdict.Pass,
            "each floor at its figure and a step under it on both indices, fifty sessions read and forty-nine not and the oldest of more than fifty left out, and the large cap index's rules clearing every floor, by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Trade cost of the 400's and 600's rules")] = new Scoped(
            Verdict.Pass,
            "every value band and price band at the table's value and at double against the paper's figures written apart from the code's table, a trade across two price bands in dollars and in multiples of its risk, each band's edge, a company above the last band, below the first and with no count, by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Profit gate and coverage of the 400's and 600's rules")] = new Scoped(
            Verdict.Pass,
            "the gate on the day the fourth quarter was filed and the day after, a fifth quarter moving the oldest out, a quarter stating no net income and one filed twice, and the coverage at twice and a hundredth over, with either sign, none filed and a financial company, by hand",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A company filing no income statement with its date")] = new Scoped(
            Verdict.Pass,
            "over constructed answers, a statement carrying no filing date stores nothing and is counted, a company filing none is named on the pull's line, and the purge takes the stored quarters whole",
            ByExpectations),

        // The rest of the readings, 15.2's second pull request: section 17's row, section 18's row, the two stores and the
        // fixture's row.
        [CheckReach.Key(LimitsTable, "Readings of the 400's and 600's rules")] = new Scoped(
            Verdict.Pass,
            "each reading worked by hand at a constructed session at its window's edge: the year's high read 251 bars back and not 252, the newer of two equal, an industry's value-weighted return and its peers' surprise over members with and without a value, one whose series holds a hole, one holding no bar where the window starts, one joining after it reported and one of another index, and the switches with a fund's close missing; and the fixture's night worked from its captured bars",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member's quarters fetched before their interest expense was stored")] = new Scoped(
            Verdict.Pass,
            "a member one of whose four quarters was fetched without its interest expense stores its coverage as none while its profit gate and its other readings read, worked by hand over a constructed store, and its page says the coverage was not read and why",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Member readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Switch readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),

        // 15.5, the freezes on the S&P 400 and 600: the index rule trades' store and section 18's row on a registered rule
        // the night does not read.
        [CheckReach.Key(StoresTable, "Index rule trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A rule registered on the S&P 400 or 600 whose evaluator moved, or whose settings its sweep's grid no longer holds")] = new Scoped(
            Verdict.Pass,
            "over a constructed night a frozen breakout's live rule read as registered draws the family's list, and run again with its evaluator's version moved and its variant's high window off the grid neither is read, the list is the provisional rule's, no trade is kept and the stage's row names each with why",
            ByExpectations),

        // 15.5's second pull request, the heavyweights' freezes: each rule's book's two stores and section 18's row on a
        // rebalance waiting for what its design reads.
        [CheckReach.Key(StoresTable, "Index heavyweight rule nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Index heavyweight rule holdings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A registered heavyweights rule's rebalance on a night missing what its design reads")] = new Scoped(
            Verdict.Pass,
            "over constructed nights design (b) buys nothing and writes no rebalance on its first night with no close of SPY and rebalances on the night run again once they are stored, and design (a)'s rules reading a beta hold what they held on a month's first night missing the fund's close and rebalance once it is stored",
            ByExpectations),

        // 16.1, the decision card's frame, its first five lines and the rule's record: the two components' catalogue
        // and matrix rows, the two stores, section 17's four values and section 18's four rows.
        [CheckReach.Key(CatalogueTable, "Decision cards")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, calendar, companies, reported quarters, gate results, family results and picks, heavyweight holdings, member readings, the index family nights, results and picks, the index heavyweight holdings and the rule records it reads and the decision cards it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Decision cards")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Rule recorder")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, calendar, gate results, heavyweight nights and the pulled history it reads through the sweep's history and the rule records it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Rule recorder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        // 17.2, the cards' rule rows: the stage's catalogue and matrix rows, its three stores, section 17's two rows,
        // section 18's two and the card's row as its fourteen parts with the checklist's item.
        [CheckReach.Key(CatalogueTable, "Rule cards")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, market series, calendar, indicators, levels, earnings reactions, reported quarters, companies, from 20.4 the release documents, release readings and reading pins, gate results, family picks and trades, heavyweight rule holdings, the index family nights, results and picks, the index rule trades and heavyweight rule holdings and the rule nights and picks it reads and the rule nights, picks and forming rows it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Rule cards")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        // 23.10's second part, on the operator's order of 2026-11-14: the match check over the five sessions after a restart.
        [CheckReach.Key(CatalogueTable, "Match check")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars, the pulled history, the rules' trades, the register and the run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Match check")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Rule nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Rule picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Forming rows")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Kept bars")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Chart averages")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Forming list thresholds")] = new Scoped(
            Verdict.Pass,
            "a member half a move under its look-back high forming with its price and the volume the rule needs and absent the night it closes above the high, two moves under not, the market check closed not, and the nearest misses ordered first, over constructed bars; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Stretch mark")] = new Scoped(
            Verdict.Pass,
            "the mark worked by hand over constructed nights, counted night by night and shown to differ from one counted a stretch at a time, the stretch at its mark not flagged and one night past it flagged, and no mark at twenty-nine stretches or at 503 sessions; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A rule the night did not evaluate")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an index the night did not read has no rule's night written, and the card's funnel reads that the night did not evaluate a rule whose row says so",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A forming list on a night the market check closed")] = new Scoped(
            Verdict.Pass,
            "a member under its high with the market check closed is not forming, and the forming list drawn with the check closed says so above its rows",
            ByExpectations),
        // 17.3, the setup ledger: its catalogue and matrix rows, its two stores, section 17's two rows, section 18's two
        // and the night's step.
        [CheckReach.Key(CatalogueTable, "Setup ledger")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, market series, calendar, the pulled history's tables, reported quarters, companies, member readings, family picks, index family picks, setups and setup nights it reads, and the setups and setup nights it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Setup ledger")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Setups")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Setup nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Ledger readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        // 19.2's three marks, Tonight's top, the date line's night, the chart of what is behind a stock on its card and
        // its page, and the night's operations and reason totals the Run page draws in Tonight's place.
        [CheckReach.Key("15.5 The mark vocabulary", "Family tag")] = new Scoped(
            Verdict.Pass,
            "each family's tag read off Tonight's tiles and buy points with its word in ink on its tint and its swatch, and each family's hue at its floors as a mark and its tint holding ink in both palettes by the palette check",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Setup tile")] = new Scoped(
            Verdict.Pass,
            "each tile's count and state worked by hand over a constructed night, a setup listing five with one held back, one listing two, one listing none on an open market and the heavyweights' sessions to their next rebalance counted from the card's own date",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "What is behind it")] = new Scoped(
            Verdict.Pass,
            "the percentiles worked by hand over constructed members, the pushes summing with the score at the means exactly to the score, no push on an index whose score has not passed and why where its text cannot be read, read off the card and the stock's page",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Tonight's setups")] = new Scoped(
            Verdict.Pass,
            "a tile a setup in the one family order read off the rendered page with each count and state worked by hand and read back against the stored picks",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Tonight's buy points")] = new Scoped(
            Verdict.Pass,
            "every family's picks in one table in the one order and each family's own, tagged and numbered from one across the table; from 19.3 each row's report state, business and stories read off the row, and a row opened beneath another held inside the box the table scrolls in by the stylesheet's rule; from the 19.2 correction of 2026-10-21 every row followed by its fold, hidden where the link names no row and open for the row a link names, its control the one in the row's stock cell; and from 22.6 the table's sentence and columns read off the page and each fold holding its pick's card alone with one stop and no levels plan though the night stored a band for the stock, on both kinds of index; and from 22.47 every buy of a constructed S&P 600 night a row in the one order, the Fundamentals' between the drift's and the dip's with how they sell, their close, their count of the checks that apply and their link to their own card, and the Fundamentals card naming its buys first and folding none away",
            ByReadSurface),
        // 21.13's market strip, on Tonight and on the copy.
        [CheckReach.Key("15.7 Tonight", "The market strip")] = new Scoped(
            Verdict.Pass,
            "read back off Tonight over a constructed store above every card on the S&P 500 and the S&P 400, outside the session from the night's closes and inside it from Yahoo's quotes read from a capture, asked once and kept five minutes; each tile worked by hand with its change and arrow on both sides of nought, the VIX's words on both sides of its median, the yields in points, the line above in and outside the session and a tile Yahoo does not answer drawing the close with prior close only; and the strip's card read in the reader's words",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The market strip on the read-only copy")] = new Scoped(
            Verdict.Pass,
            "the copy's shell drawing the strip beneath its banner atop every page and each screen's own strip taken out by the copy's clean step, the strip the closes alone with no quote asked",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Tonight in one minute")] = new Scoped(
            Verdict.Pass,
            "each of its four lines read off the rendered page and worked by hand over constructed nights on both kinds of index: the market's sentence open and closed with the share against the floor, an S&P 400 night whose setups each read a check of their own, the picks and the setups they came from with the stocks qualifying, the trades still open and those ended tonight by how each ended, and the stocks one step short with the link opening them or the words that none was read",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Words used on this page")] = new Scoped(
            Verdict.Pass,
            "the glossary read off the foot of the rendered page with every word it holds, on both kinds of index, and no card of the page drawing a guide behind a press",
            ByReadSurface),
        // 24.46's five, Tonight redesigned on the operator's order of 2026-11-26.
        [CheckReach.Key("15.7 Tonight", "Tonight at a glance")] = new Scoped(
            Verdict.Pass,
            "the five tiles read off the rendered page over constructed nights on both kinds of index, each tile's count and sentence and the press opening its group of the plans or Paper trading's tab",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Every plan from the latest night")] = new Scoped(
            Verdict.Pass,
            "the list's three groups and their counts worked by hand over constructed plans, the waiting orders nearest first, and each plan opened from its address for a new idea, a waiting order and a held stock over constructed stores, the one named shown and every other hidden",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A plan")] = new Scoped(
            Verdict.Pass,
            "a new idea's, a waiting order's and a held stock's plan read off the rendered page: its state, its buy condition, its price line, its four figures and its card's parts in its tabs, every check the night stored read back",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A waiting order's plan")] = new Scoped(
            Verdict.Pass,
            "a constructed order's plan with no card stored on its night saying so and drawing the order as stored, and with one stored drawing that card, its checks under that night's heading with no word of tonight",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The setups' table")] = new Scoped(
            Verdict.Pass,
            "a row a setup in the one family order read off the rendered page, from 24.48 every row closed with no setup in the link and the one the link names opened with its panel",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A setup's panel")] = new Scoped(
            Verdict.Pass,
            "the breakout's panel read off the rendered page with no head of its own, its pick and the stock met again one line each opening its plan and its folds closed; and every page the order names over every night of the plans' and the families' constructed stores walked for a full card outside a plan or a panel or fold drawn open, a planted page named on each",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Its own menu")] = new Scoped(
            Verdict.Pass,
            "the shell read for the menu between Paper trading and the Improvement loop with its four pages and Records holding no entry of it, and its script for the four old addresses sent on before the routes are read; Tonight and Paper trading read off the rendered page drawing no tab and each its one line, the read-only copy drawing neither; and the bar laid out in the machine's browser on one row in the wide window and in the menu panel in the phone's in both palettes",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Its trades")] = new Scoped(
            Verdict.Pass,
            "the trades page read off the rendered page over constructed nights holding more picks and nights than a page: every pick in one list alone, no list past a page and its pages read by the address, the past nights on their own page with its newest open alone and a night the address names open on its own page of them with its cards, and an earlier version's cards found on its own account; the page opening on whether the account is up or down worked by hand over an account that gained, one that lost, one level and one that bought nothing; what it started with, its finished and its open trades adding up to what it is worth now, the totals beneath the two lists the lines at the top, and the three indexes the total beside them, each planted wrong and named by the sweep; the bar from a stop to a take-profit drawing no buy mark where the stop stands over the price paid; each pick's named facts in its row; the trained partner's account read as a row of the statement, the picker against it not told apart short of the firm count of closed trades on each side, each night's picks beside the partner's with the stocks both chose outlined, its own trades stopped under the price paid by its own distance, and the chart's line in its own colour; and the reader of a list past a page shown to find a planted one",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "What it learns")] = new Scoped(
            Verdict.Pass,
            "the page read off the rendered page over a constructed partner fit: its stock-days, its check's verdict against its shuffled scorings, its bars led by the reading its trees split on most, every cell of its grid, the earlier fit drawn as written, no rule of its own yet, each part drawn alone, and no partner finding naming a stock or a later year; the check, the shares and the grids' pairs worked by hand; and its weekly reviews' part over a constructed store drawing the index's newest review with the link to every week's, and saying none is written on an index no review holds",
            ByExpectations),
        [CheckReach.Key("15.26 The AI stock picker", "A pick's past cases")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a pick's card read back with the reviewer's past cases under its own plan and the line of what the night's random picks made beside them; the switch to a seeded draw of the table's members worked by hand, none of another index's and every member where the table holds none; and the reviewer writing the pick and its draw from its own index's table rows",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "A version made from its lessons")] = new Scoped(
            Verdict.Pass,
            "a version made from the month's lessons and trading no rule built into the page's view as a row of its own, its words and the day it was made read back with its What changed tab listing its lessons and its case box drawn as every version's",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "Tonight's stocks one gate short")] = new Scoped(
            Verdict.Pass,
            "the card's count read off the rendered page against the market line's and the family cards' own tables on all three indices, the S&P 400 and 600 saying they read none over a night storing only the first part each member failed, and from 20.11 the S&P 400's card, line and breakout expander drawing the four a closed market check alone keeps off over a constructed night with no press and no link to Universe; its rows in the family order each family's as its card orders them; folded by default and open where the link keeps it; its Watch press adding a name, the row then reading Watching and the market line's count moving, refused for a name held, on a twenty-first and without the page's header; a night before the newest drawing no press and no link to Universe; and the shell's script keeping its open state in the link and opening it from a count pressed",
            ByReadSurface),

        // 19.11's, on the operator's rulings of 2026-10-16: the chart page and the Run page's time of every page.
        [CheckReach.Key("15.22 Chart", "Masthead")] = new Scoped(
            Verdict.Pass, "the chart page's masthead drawn by the one function the name page's is, read back off the fixture's chart page, and the name page's masthead linking back to the chart", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The report line")] = new Scoped(
            Verdict.Pass, "Open the report to the name page, followed by the written report's standing and the controls that write it again after their cost, standing and stale over the researched fixture's store, or that none is written with the list's own request, read off the fixture's chart page", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The interval and the levels")] = new Scoped(
            Verdict.Pass, "the daily, weekly and monthly charts read over the fixture's store by the interval the link names, the daily where it names none or one unknown, and the levels' toggle read off the shell's script", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The chart")] = new Scoped(
            Verdict.Pass, "a week and a month rolled into one candle worked by hand over constructed sessions with a stretch holding none named; a fixture name's week worked by hand from its daily bars and read off the weekly chart; the pulled sessions brought to the store's scale by the close both hold, the store read where it holds the session; and the daily chart reading no pulled bar, answering with the pulled bars' table renamed where the weekly one does not", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The averages")] = new Scoped(
            Verdict.Pass, "a fixture name's 50-session average at its newest session worked by hand from its 50 newest closes and read off the newest candle", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "What happened")] = new Scoped(
            Verdict.Pass, "each note worked by hand over constructed sessions and a line in view read off the page, a line out of view read as absent", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Volume")] = new Scoped(
            Verdict.Pass, "each candle's volume and the hue of its close on the one before read off the rendered chart", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The marks")] = new Scoped(
            Verdict.Pass, "the chart page's marks taken from the name page's own function over the same reads and drawn on the candle holding their session", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Tonight's plan")] = new Scoped(
            Verdict.Pass, "a listing rule's buy, stop and target drawn from the night's decision cards as lines with the rule's name", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Under the pointer")] = new Scoped(
            Verdict.Pass, "each candle carrying its reading and its averages' words, the newest read above the chart, and the shell's script reading the candle under the pointer", ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The figures")] = new Scoped(
            Verdict.Pass, "the year's high and low, the relative strength and the market value read off a fixture name's chart page equal to its name page's; a figure the store holds none of drawn not stored; and each span's return worked by hand over constructed sessions and month-end closes with the fixture's quarter read off the page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Every page's time")] = new Scoped(
            Verdict.Pass, "the median over an odd and an even count, a route keeping its newest times alone and the slowest first worked by hand, and the Run page drawing each route the surface answered since it started with its count, median and slowest over a hosted surface", ByReadSurface),

        // 19.12's, on the operator's rulings of 2026-10-16: the Ledger page's table of which readings go with winners, its
        // store and section 17's row.
        [CheckReach.Key(LedgerPage, "Which readings go with winners")] = new Scoped(
            Verdict.Pass, "the newest run's rows the tester stored for the index and the family chosen read back off the rendered page as stored, the readings beyond the shuffle first by their size, an older run's and another index's rows not drawn, and a line where no run has worked it", ByReadSurface),
        [CheckReach.Key(StoresTable, "Reading links")] = new Scoped(
            Verdict.Pass, "the table's columns and types are asserted against SCHEMA.md", ByMigration),
        [CheckReach.Key(LimitsTable, "Which readings go with winners")] = new Scoped(
            Verdict.Pass, "one row worked by hand over a constructed ledger with its shuffle's percentile over every arrangement, a reading going with losers, too few in a year and a reading held level, and two years drawn at the seed; the figures read off the document against the constants", ByExpectations),
        [CheckReach.Key("15.7 Tonight", "The night's state, a night not yet run drawing no notice but the date line saying when tonight's night runs in New York's time")] = new Scoped(
            Verdict.Pass,
            "the usual start worked by hand over constructed run ids, the most of the newest seven nights' first tries with a tie to the newest, and a night not yet run drawn with no notice and its time on the date line in New York's time, with none in UTC beneath it",
            ByReadSurface),
        [CheckReach.Key("15.18 The decision card", "What is behind it")] = new Scoped(
            Verdict.Pass,
            "each pick's card on the S&P 500 and the S&P 400 draws the chart from the stored readings, its push where the breakout's score passed and none on a family with no score or a stock holding no readings, read off the rendered card rows",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Swing readings, the chart of what is behind the stock beneath them")] = new Scoped(
            Verdict.Pass,
            "the stock's page draws the chart once beneath its swing readings, its readings view before the score passed and its push after, read off the rendered page",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Setup ledger's loose gates")] = new Scoped(
            Verdict.Pass,
            "each loose gate worked by hand on both sides of its threshold and at it, the floors at $5 and half the index's floor on both sides, from 19.9 the fundamentals-first family's revenue at -0.05 and a hundredth over and its cash at 0.6 and a hundredth under, a year losing money holding no cash reading, and the family's setups over a constructed history the pullback's at their own plan kept where both pass, and the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Setup ledger's history budget")] = new Scoped(
            Verdict.Pass,
            "the figure read off the document against the constant; the build's size against it is a measurement the record carries",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A reading the ledger cannot read")] = new Scoped(
            Verdict.Pass,
            "over a constructed series the readings its inputs do not reach, the 200-session average's and the index series' among them, are stored as none, and a gate reading one not available fails",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An index's setups the ledger could not compute")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an index holding no member on the night writes no row while the index read writes its three, and a failure in an index's part is named on the step's row by the stage's own words",
            ByNight),
        [CheckReach.Key(FailureTable, "A history build asked for a session the night wrote")] = new Scoped(
            Verdict.Pass,
            "over a constructed S&P 500 a build asked again for a span whose last session holds the night's own row writes every other session, leaves that one's row as the night wrote it and writes no history row of it, its output counting the session left to the night; the session picker over constructed sessions writes none the night holds, asked again or not; a build whose span ends in three sessions the night wrote reads the history again through the session before them, its output naming it, and its check reads the history through the same session with every reading the same, the end read through worked by hand over constructed sessions; and over a span ending before the bar store's newest session the heavyweights' setups are read over each member's own closes, the relative strength at a high worked by hand",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Append tonight's setups to the ledger on every index the night read: every member-session a family's loose gates pass, the pullback's, the breakout's, the drift's, from 19.9 the fundamentals-first family's and from 21.4 the two book families', each a member a reshuffle or a filing leaves at the ledger's gate, with the live rule's own pass and the night's pick beside it, a book's pick marked on the night after, from 20.11 on the S&P 400 and 600 the pass of the family's frozen live rule where one stands, read as the night read the register, a drift's reaction set passed on the night its rule buys it, its plan as prices, its readings as they stood and its path still open, and one row a family an index with the members the gates were read over; and close the windows of the setups the night stored before whose paths ended on tonight's close or whose benchmark, the same plan on every member of their session, has every member's path ended, the history's setups left to the build that wrote them, a failure in an index's part named on the step's row while the step goes on (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood) (see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span) (see: The fundamentals-first family's setups are the pullback's whose revenue and cash clear a grid step past the widest level its search tried) (see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule).")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the step appends a breakout and a drift setup with the live rule's pass, the pick and the cost, writes one row a family over the members read, closes both windows at their stops the night after with the benchmark unsettled, and run again replaces its own rows; from 19.9 over a constructed store of three pullback setups it appends the fundamentals-first family's setups for the two whose revenue and cash clear its gates at their pullback rows' own plan and readings, the provisional rule's pass and the S&P 500's pick of the family beside each, and the third, a hundredth of the income short on its cash, as a pullback setup alone; a night between two builds of a constructed history leaves every history row as the build wrote them; and the night runs it after the swing filter's step and before the shape proposal",
            ByNight),
        // 17.3, the filings refresh: its catalogue and matrix rows, its three stores, section 17's row, section 18's two
        // and the night's step.
        [CheckReach.Key(CatalogueTable, "Filings refresher")] = new Scoped(
            Verdict.Pass,
            "the class declares the filings archive, the membership, companies, pulled companies, filed facts and filing days it reads, and the filed facts, facts pulls and filing days it writes",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Filings refresher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Filed facts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Facts pulls")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Filing days")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Filings refresh")] = new Scoped(
            Verdict.Pass,
            "over constructed nights the days read are worked by hand from the week before the session and from the day after the last read, ten at most, a member that filed is refreshed and one that did not is never asked, and a step past its limit asks the archive for nothing; the figures read off the document against the constants",
            ByCost),
        [CheckReach.Key(FailureTable, "The archive refuses or does not answer the filings refresh")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an archive refusing every document leaves the stored facts as they were and no day read, and the step's row says partial and names the refusal",
            ByCost),
        [CheckReach.Key(FailureTable, "The archive has not posted a day's index")] = new Scoped(
            Verdict.Pass,
            "over constructed nights a weekday before the session the archive holds no index for is written as none posted and the session's own stops the read, read on the next night",
            ByCost),
        // 19.13, the insiders' trades: their catalogue and matrix rows, their two stores, section 17's row, section 18's
        // and 15.9's region; section 4's region is held by read-surface's own reading of the section against the pages.
        [CheckReach.Key(CatalogueTable, "Insider trades")] = new Scoped(
            Verdict.Pass,
            "the class declares the filings archive, the membership, companies, pulled companies, insider trades and insider reads it reads, and the insider trades, insider reads and run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Insider trades")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Insider trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Insider reads")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        // The 17.3 correction of 2026-10-16, the SEC's own ticker file: its step's catalogue and matrix rows and its store.
        [CheckReach.Key(CatalogueTable, "SEC tickers")] = new Scoped(
            Verdict.Pass,
            "the class declares the filings archive and companies it reads and the SEC tickers and run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "SEC tickers")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "SEC tickers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Insiders' trades")] = new Scoped(
            Verdict.Pass,
            "Keysight's four readings on the fixture's session worked by hand from the cut of the data sets, a filing on or after the session and one before the ninety days read by none, the box's reading none for a session whose days reach before its day, an amendment counted in its original's place and one holding no row of the table of shares leaving it standing, awards and withholding in neither total, and the history and the archive's filings compared field by field with a difference past two places named apart; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An insider's filing the refresh cannot read")] = new Scoped(
            Verdict.Pass,
            "over constructed nights a Form 4 whose document the reader cannot read stores none of its rows, is named on the step's row with why and leaves its day read and the day's other filings stored",
            ByExpectations),
        [CheckReach.Key("15.9 Name", "Insiders")] = new Scoped(
            Verdict.Pass,
            "Keysight's open-market sales read back off the replayed fixture's page against the store, newest first with the planned ones marked, the totals over ninety days and the year and the line counting what neither counts worked from the stored rows, and a page whose store holds no history reaching the night drawing the line saying so",
            ByReadSurface),
        [CheckReach.Key(NightlyRunSteps.Heading, EquityBrief.Tests.Checks.NightlyCost.FilingsStep)] = new Scoped(
            Verdict.Pass,
            "the night runs the refresh after the quarters step and before the queue, on its output and its run log's order, and over the fixture's week it refreshes the one member that filed a report and asks nothing for the others",
            ByNight),
        // 20.1, the local run: its catalogue and matrix rows, its store, section 17's row, section 18's four and 15.10's
        // region.
        [CheckReach.Key(CatalogueTable, "Local run")] = new Scoped(
            Verdict.Pass,
            "the class declares the reading pins, the source documents and the run log it reads and from 20.3 the release documents, the release filers, the release readings, the release probes, the companies, the pulled companies, the SEC tickers, the insider trades, the setups and the membership, the reading pins, the release readings, the release probes and the run log it writes and the local model among its feeds, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Local run")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Reading pins")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Local reading's settings")] = new Scoped(
            Verdict.Pass,
            "the request a reading sends read off its body at temperature 0, the seed, the answer's budget and reasoning off, the pin written with them over a constructed store, and an answer that cannot be read asked once more and then read; and from 20.3 over constructed stores a slot reading the releases accepted from the start of the seventh day before its own, newest first, one accepted a second before that left to the history read, and a release a second either side of the late slot's start read on the night it was accepted before and from the next session's otherwise; and from the 20.3 correction of 2026-10-22 a cut worked by hand with the margin and the answer's budget, and over a constructed store a release refused past the window cut and asked again, and one refused on every request standing refused after the third cut; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "LM Studio is not running when a local run starts")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a runtime refusing the connection ends the run before it reads anything, its row naming the runtime not running and why",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The model the local profile names is not held")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a runtime listing no such model and a profile naming a file the models folder does not hold each end the run with the model not held, nothing asked of the runtime where the file is missing",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The model, its file, the prompt or the window is not the pin's")] = new Scoped(
            Verdict.Pass,
            "each of the pin's parts refusing on its own, and over a constructed store a model's file written again refusing a slot named as the model's file, a profile naming another model refusing named as the model, an answer stating a model the pin does not name ending the run with nothing compared, and one under a runtime of another version read as the pin's and a pin written again under it written as none",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An answer the local run cannot read, or one the runtime refuses")] = new Scoped(
            Verdict.Pass,
            "each cause of an answer that cannot be read worked by hand, and over a constructed store an answer that cannot be read asked once more and then read, and the runtime's refusal of a prompt past its context, read as captured, counted refused at once with no second ask; and from the 20.3 correction of 2026-10-22 a release that refusal names the request's tokens and the window for cut and asked again, read on the second request, and one refused on every request standing refused after the third cut",
            ByExpectations),
        [CheckReach.Key("15.10 Run", "The local model's runs")] = new Scoped(
            Verdict.Pass,
            "one line naming the two slots where no run is stored, and ten runs of twelve newest first by the order they were written, each column read back off the rendered page against the detail the run's own writer wrote, a twice-read saying how many of the releases it compared it read alike, a row whose detail cannot be read drawn by its outcome alone and a row under another stage drawn by none, over a constructed store",
            ByReadSurface),
        // 20.2, the release fetch: its catalogue and matrix rows, its two stores, section 17's row and section 18's row.
        [CheckReach.Key(CatalogueTable, "Release fetch")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, the companies, the pulled companies, the setups, the release documents, the release days and from 20.3 the release filers it reads, the release documents, the release days, the release filers and the run log it writes, and from the 20.3 correction of 2026-10-22 the release checks it reads and writes, and the filings archive among its feeds, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Release fetch")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Release documents")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Release days")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Release checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Release fetch's settings")] = new Scoped(
            Verdict.Pass,
            "the days an early slot reads worked by hand from none read and from the newest read, a late slot reading the current feed back to the start of the slot before it and asking for the next page only while a page reaches no further back, and a filer's further page of submissions read where it reaches twelve months before its first session and not a day past; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The SEC refuses or does not answer a release fetch")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an archive refusing a day's index ends the slot's fetch with nothing more stored and the day left to read again, the local run's row saying the fetch was refused and why, and a day the archive has not posted read by the next slot",
            ByExpectations),
        // 20.3, the release reading: the accuracy report's catalogue and matrix rows, the three stores, section 17's row
        // and section 18's row.
        [CheckReach.Key(CatalogueTable, "Release accuracy")] = new Scoped(
            Verdict.Pass,
            "the class declares the reading pins, the release readings, the release documents, the release probes, the companies, the pulled companies, the earnings reactions, the pulled surprises, the facts, the setups and the setup nights and from the 20.3 correction of 2026-10-22 the release checks it reads and nothing it writes, with no feed, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Release accuracy")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Release filers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Release readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Release probes")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Release reading's samples")] = new Scoped(
            Verdict.Pass,
            "a hundred shared among 500, 400 and 600 members by the largest remainder worked by hand, a sample drawn two an index on each side of the cutoff, the same at the seed and another at another seed, and the probes and the reference set over a constructed store drawing every release accepted before the samples' day and none accepted on it; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A stored release's text does not read back to its hash")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a release whose stored text is not its hash is stored refused with the cause and asked nothing, while the release beside it is read",
            ByExpectations),
        // 20.5, the local model set against paid work already stored: the local comparison's catalogue and matrix rows.
        [CheckReach.Key(CatalogueTable, "Local comparison")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, the news articles, the news labels and, from 20.7, the research store, the facts, the source documents and the run log it reads and nothing it writes, the local model its one feed, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Local comparison")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        // 20.9, the idea generator: its catalogue and matrix rows, its store, the Loop page's row and section 18's two.
        [CheckReach.Key(CatalogueTable, "Idea generator")] = new Scoped(
            Verdict.Pass,
            "the class declares the reading pins it reads, the loop ideas and the run log it reads and writes and the local model its one feed, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Idea generator")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Loop ideas")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LoopPage, "The idea generator's proposals")] = new Scoped(
            Verdict.Pass,
            "a proposal of the generator drawn as every proposal is, its name, its change and its finding naming the idea the local model answered beneath the change, and one naming no change drawing none, read back off the rendered page over a constructed store",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "An answer the idea generator cannot read, or one the runtime refuses")] = new Scoped(
            Verdict.Pass,
            "each cause of an answer outside the grammar worked by hand, and over a constructed store an answer that cannot be read asked once more and then stored answered, and the runtime's refusal stored refused at once with its cause, the tester's one reader holding it as no idea",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The idea generator cannot ask the local model in the monthly run")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a profile naming another model than the pin's refused before anything is asked and an answer under another runtime ending the run, each storing nothing it was not answered under the pin and writing its row with what it came to",
            ByExpectations),
        // 20.8, the release readings in the ledger: what each answer came to, its store, the Loop page's split and the
        // window's row.
        [CheckReach.Key(LedgerPage, "The readings' sources")] = new Scoped(
            Verdict.Pass,
            "the line read back off the rendered page over a constructed store holding nothing, each source said not held yet, and over one holding a quarters fetch of the year's trend, the night's own asks, two of FINRA's settlements and a stock's answer from Yahoo, each first day drawn as the store holds it and a quarter's trend fetched earlier not read",
            ByReadSurface),
        [CheckReach.Key(LedgerPage, "What the release readings came to")] = new Scoped(
            Verdict.Pass,
            "the newest run's rows the tester stored for the index and the family chosen read back off the rendered page as stored, each answer after the cutoff and beside it before in the family's own unit with the month and the cutoff named, an older run's and another index's rows not drawn, and a line where no run has worked it",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "Release answer edges")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LoopPage, "A change reading a release reading")] = new Scoped(
            Verdict.Pass,
            "a proposal whose change reads a release reading drawn with its total less the rule's before the cutoff's year and from it, worked by hand from its stored test years, and one reading none drawing no split, read back off the rendered page over a constructed store; the month's report's split for a rule reading one read back off the report written",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Ledger's release readings' window")] = new Scoped(
            Verdict.Pass,
            "each release reading worked by hand at a constructed session, a release accepted on the window's first day read and one the day before not, one at the late slot's start not read and one a second before it read, and a refused newest release reading none; a release on the cutoff's day before it and the day after after it; the figure read off the document against the constant",
            ByExpectations),
        // 20.4, the drift's tone variant: 15.7's card row and section 17's window row.
        [CheckReach.Key("15.7 Tonight", "The drift's tone variant")] = new Scoped(
            Verdict.Pass,
            "the condition the last chip in its short words and a variant's tab named by it alone, on the S&P 500 and on an index; the funnel the night stores for the card counting its print's release read and its tone after the drift's own gates on the S&P 500 and after the provisional rule's parts on each index, worked by hand over constructed nights, and none of the members reaching a release read on a night whose version's history read is not complete",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Tone variant's release window")] = new Scoped(
            Verdict.Pass,
            "a release accepted at the second its print's window opens in New York handed under its version over a constructed store and one accepted a second before answering for no print, on the S&P 500's reader and on each index's night, and a version whose history read is not complete handing none",
            ByExpectations),
        // 20.12, on the operator's ruling of 2026-10-21: the chart page's graphs and their three marks.
        [CheckReach.Key("15.5 The mark vocabulary", "Earnings dots")] = new Scoped(
            Verdict.Pass,
            "a beat, a miss and a print filing no estimate each drawn with its figures whole and a title, the difference beneath with its sign in the gain's or the loss's class, the quarter to report next dashed, each dot's place worked by hand, and one print holding its reported figure saying the dots need two; the prints oldest first and the next quarter read only where the current quarter ends after the newest print, worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Income bars")] = new Scoped(
            Verdict.Pass,
            "each quarter's revenue and net income whole with a title in its scale, a profit standing on the zero rule and a loss hanging from it, the net margin's points whole with a title and none where no net income is filed, quarters filing none drawing no margin and saying so, and one quarter holding a revenue saying the bars need two; the twelve newest quarters and their net margins worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Target marker")] = new Scoped(
            Verdict.Pass,
            "a mean target above the price and one below it, each named with its distance and its sign in the gain's or the loss's class and placed by hand, the line that the provider files no low or high target, and no reading, a fetch filing no target and no price each saying which it lacks",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The graphs")] = new Scoped(
            Verdict.Pass,
            "every fixture name's chart page drawing the graphs' card between the chart's and the figures', its prints, the quarter to report next, its quarters' revenue, net income and net margins and its mean target against the newest close each read back against the store by the suite's own queries",
            ByReadSurface),
        // 20.13, on the operator's ruling of 2026-10-23: the analysts from Yahoo and TipRanks' ratings on a press.
        [CheckReach.Key("15.5 The mark vocabulary", "Target range")] = new Scoped(
            Verdict.Pass,
            "HPQ's targets at a price of 33.76 drawn as a band from the low to the high with the mean, the median and the price each placed by hand, the mean named 18.49 per cent under the price in the loss's class, each element titled and the line beneath naming the analysts, the median and Yahoo's word; an answer holding no high and no price each saying which it lacks",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The firm actions")] = new Scoped(
            Verdict.Pass,
            "ten of a constructed twelve actions drawn newest first and numbered with the line saying ten of twelve and the other two behind the control, an upgrade's grade from and to and its raised target in the gain's class, and a store holding none and a firm stating no grade or target each saying so",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The analysts by name")] = new Scoped(
            Verdict.Pass,
            "the press with the calls used and left the newest run read beside it, the sixteen ratings TipRanks answered for HPQ drawn with their records and the counts over the three spans, the press drawn closed with the day it opens again, and no answer stored saying a press spends a call; the press refused inside the 15 days after an answer and over a spent month, each a second before it ends, and let through at its instant",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Analyst job")] = new Scoped(
            Verdict.Pass,
            "the class declares the analyst views it inserts, the run log it reads and writes and the analyst feed it asks, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Analyst job")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Ratings job")] = new Scoped(
            Verdict.Pass,
            "the class declares the analyst ratings it reads and inserts, the run log it writes and the ratings feed it asks, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Ratings job")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Analyst requests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Analyst views")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Analyst ratings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Analyst asks a day")] = new Scoped(
            Verdict.Pass,
            "a New York day holding 99 runs that asked asks once more and one holding 100 asks nothing and says the cap was reached, a run of the evening before and one that asked nothing counting none, over a constructed store; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Analyst ask interval")] = new Scoped(
            Verdict.Pass,
            "an ask nine minutes and fifty-nine seconds after the stock's newest writes and starts nothing and one ten minutes after it writes and starts the job; the figure read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "TipRanks calls a month")] = new Scoped(
            Verdict.Pass,
            "at the limit no ratings are asked and one under it they are, the secrets file's limit and TipRanks' own each the lesser, over constructed counts",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "TipRanks press wait")] = new Scoped(
            Verdict.Pass,
            "a stock's press half an hour after TipRanks answered for it and a second before the 15th day's instant asks nothing and the press at that instant asks, and a press that reached no answer starting no wait, over a constructed store; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Yahoo answers a stock's analysts with none, or does not answer")] = new Scoped(
            Verdict.Pass,
            "an answer holding no analysts and a failure each storing nothing, the failure's address taken out of its run's words, over a constructed store, and Yahoo's own answer for a symbol it does not know read as none",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The day's asks of Yahoo reach their cap")] = new Scoped(
            Verdict.Pass,
            "the ask after the 100th of the New York day asks nothing and stores nothing, its run saying the cap was reached, and the next day's first ask asks",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The month's TipRanks calls are spent")] = new Scoped(
            Verdict.Pass,
            "the job asking for no ratings where the count reaches the limit and its row naming the limit, over constructed counts",
            ByExpectations),
        [CheckReach.Key(FailureTable, "TipRanks does not answer, or answers with an error")] = new Scoped(
            Verdict.Pass,
            "a failure whose words carry the key and an address storing nothing with neither reaching the run's row or its line, the count read again after it, a count that cannot be read asking no ratings, and the feed asking the ratings once on a transient refusal",
            ByExpectations),
        // 17.3, the Ledger page: its six parts and its summary's store.
        [CheckReach.Key(StoresTable, "Ledger summaries")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LedgerPage, LedgerFamilyYears)] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed summary: one table a family a row with its near-setups, its share the live rule takes, its gain over the earlier years and this year's and its verdict, a year's setups, its share passed, its share picked of the rows a night wrote, its settled and their means, a heavyweights' figure as a share of the buy, the nine cut points of the newest year holding settled setups each at its share with the middle, best and worst tenth said in dollars, the nearest rank worked by hand, and what the columns mean said once",
            ByReadSurface),
        [CheckReach.Key(LedgerPage, LedgerSettled)] = new Scoped(
            Verdict.Pass,
            "the family the link names opened in place and the others closed, its settled setups newest first, each stock a link naming its session, and every row closed where the link names none",
            ByReadSurface),
        [CheckReach.Key(LedgerPage, LedgerPathDrawn)] = new Scoped(
            Verdict.Pass,
            "a chosen setup's closes from fourteen days before its session to the session its path ended, its buy, stop and target drawn across and its session marked, read back off the rendered mark, and a setup whose closes the store holds none of drawing the line saying its bars sit in the pulled history",
            ByReadSurface),
        // 17.4, the walk-forward tester: its catalogue and matrix rows, its three stores, section 17's five rows, section
        // 18's two and the Loop page's three regions.
        [CheckReach.Key(CatalogueTable, "Walk-forward tester")] = new Scoped(
            Verdict.Pass,
            "the class declares the history the sweeps read and the loop runs, proposals and tests it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Walk-forward tester")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),

        // 21.3, the score audit, a read-only check of its own.
        [CheckReach.Key(CatalogueTable, "Score audit")] = new Scoped(
            Verdict.Pass,
            "the class declares the setups, the stored models and the loop runs it reads and nothing it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Score audit")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),

        // 21.14, the drift surprises check, a read-only check of its own.
        [CheckReach.Key(CatalogueTable, "Drift surprises")] = new Scoped(
            Verdict.Pass,
            "the class declares the night's inputs, the drift's stored rows and the pulled surprises it reads and nothing it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Drift surprises")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Loop runs")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Loop proposals")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Loop tests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The tester's folds")] = new Scoped(
            Verdict.Pass,
            "the windows worked by hand over a constructed calendar and the purge over a constructed ledger, a setup ended the day before a fold's first session learned on and one ended on it or still open not; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The tester's bar")] = new Scoped(
            Verdict.Pass,
            "the step-down worked by hand over constructed blocks, a single proposal's adjusted p-value its own sign-flip p-value, and the gate on both sides of the bar; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The tester's fixed level")] = new Scoped(
            Verdict.Pass,
            "the bar is one constant every run reads; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The tester's stability screen")] = new Scoped(
            Verdict.Pass,
            "the screen worked by hand at three in five and at two in four, the latest complete year better and not, a partial year never counted and a year one trade short of its side; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The tester's floors")] = new Scoped(
            Verdict.Pass,
            "the count at 300 and 299 trades and at 36 and 35 months, the trimmed total worked by hand on both sides of nothing, and the floors in proportion worked by hand at three, four and eight years; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A fold short of trades")] = new Scoped(
            Verdict.Pass,
            "a fold whose learning trades meet no setting's floors chooses none and its year reads the rule today against itself, and a proposal over fewer blocks than the floor is not read by the gate and does not pass",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A read past a fold's end")] = new Scoped(
            Verdict.Pass,
            "the fold view refuses a read of its first session and of a later one, naming the session and the fold, and hands over the session before",
            ByExpectations),
        [CheckReach.Key(LoopPage, LoopRuleToday)] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store: each family a card opening on the rule in the words its run stored, a family the run tested no procedure for saying so, and an index with no run saying so in one line",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopVerdict)] = new Scoped(
            Verdict.Pass,
            "each proposal's change or that it proposes none, and its gate, stability, trimmed total and count each with its figure and whether it held, read back off the rendered page against the stored row, a gate under the block floor saying so",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopTestYears)] = new Scoped(
            Verdict.Pass,
            "each test year with the setting its fold chose or that none met the floors, each side's total over its units in risks or in points, and whether the year is counted and better, read back off the rendered page against the stored rows",
            ByReadSurface),
        // 17.5, the trade autopsy and the engines' hooks: the findings' store, section 17's menu and proposals, section
        // 18's path no bars reach, the Loop page's findings and the heavyweights' card's selector.
        [CheckReach.Key(StoresTable, "Loop findings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The exit menu")] = new Scoped(
            Verdict.Pass,
            "every exit of the menu replayed by hand over one constructed path, a plan with a fixed target and the same plan trailing, a series running out leaving a trade open and a stop at its buy placing none; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The autopsy's proposals")] = new Scoped(
            Verdict.Pass,
            "the five strongest exits chosen on the learning years alone above the rule's own, an exit one trade short of its floor and one whose trades end in the test year left unranked; from 21.5 a book's menu ranked in each fold above the live book at the month floors over constructed months, and from 21.16 each change of it stating its setting's key, the 200-day sale's with the sale on, and the dip's exits stating their change; the figures read off the document against the constants",
            ByExpectations),
        // 21.4's hook forms: section 17's exposure and ranking.
        [CheckReach.Key(LimitsTable, "The exposure")] = new Scoped(
            Verdict.Pass,
            "the exposure worked by hand over a constructed night at both switches on both sides, at the hooks, in the S&P 500's recorder and evaluator and in the S&P 400's and 600's night; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The ranking")] = new Scoped(
            Verdict.Pass,
            "the ranking's candidates and order worked by hand over a constructed night of seven setups under a constructed score and under the expected value, the best five taken and a setup neither can read left off, at the hooks and in the S&P 500's recorder; the figures read off the document against the constants",
            ByExpectations),
        // The January pin move's four rows of section 17.
        [CheckReach.Key(LimitsTable, "The time limit and the cap a night")] = new Scoped(
            Verdict.Pass,
            "the settings read and refused at their bounds; five, three and ten a night kept by hand over a constructed night of seven on the S&P 500's recorder, the pullback's variants, the dip and the S&P 400's candidates; a time limit of 20 held by the pullback's picks; a hold and a time limit stated together refused; a walk whose own exit reads outcomes worked at the family's limit refusing another; a survivor's variant registering both",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The reward check on the traded plan")] = new Scoped(
            Verdict.Pass,
            "the traded reward worked by hand at 3, 1.5 and 2 times the risk over three constructed orders and none for a plan selling half or on its time limit alone; the check at 2 passing and failing them; its refusals beside no plan, a half plan and on the dip",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The buy range on a rule's plan")] = new Scoped(
            Verdict.Pass,
            "the settings read, written back and refused off the walked widths and on a buy at a level; a range of 101 to 96 placed by hand on a close of 100 and a typical day of 2; fills worked by hand inside it, back at its ceiling, under its floor, staying above it and waiting",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The scored years")] = new Scoped(
            Verdict.Pass,
            "the years worked by hand on both sides of 2027's last session; the bar at 6 of 8 and 7 of 9; the plateau's and the blocks' shares at eight and nine years; a trade of the year in progress tallied in its own slot and in none of the scored figures",
            ByExpectations),
        // 21.12's cap and weights of the monthly run's housekeeping asks.
        [CheckReach.Key(LimitsTable, "The monthly run's housekeeping asks")] = new Scoped(
            Verdict.Pass,
            "a member with no filer and one with another asked and one matching the SEC's file not, over the three indices of a constructed store; the cap with one past it leaving that one to the next run and one under it asking; a member with no kept dividend asked from the history run's first date and one with any not; each statement made before any request; the figures read off the document against the constants",
            ByExpectations),
        // 21.10's windows and floors of choosing a version by its record.
        [CheckReach.Key(LimitsTable, "Choosing a version by its record")] = new Scoped(
            Verdict.Pass,
            "the choice at one month worked by hand at the floor of ended trades and one under it, a tie, a book's floor of months; no trade read that has not ended by its month, the cut a fold's year opens on among them; and the procedure walked over a constructed history judged against the live rule as the tester judges a proposal, in the family's correction; the figures read off the document against the constants",
            ByExpectations),
        // 21.9's graded exposure variant.
        [CheckReach.Key(LimitsTable, "The graded exposure variant")] = new Scoped(
            Verdict.Pass,
            "the floor each rule grades at read off its market check by hand, its own floor, the S&P 500's where it reads that breadth and none where it reads no check; the exposure at that floor at both switches on both sides and at each level over a constructed night; a paper account's half-sized trade worked by hand and its night read off the two switches; and the remedy's lines over a register shaped as the operator's, refusing where the rule reads no check, the family holds nine or its walk reads no exposure; the figures read off the document against the constants",
            ByExpectations),
        // 21.8's ranking variant.
        [CheckReach.Key(LimitsTable, "The ranking variant")] = new Scoped(
            Verdict.Pass,
            "the order chosen by hand over a constructed audit on both sides of the score's top fifth standing above its bottom, then the expected value's, and none where neither does; the variant's candidates and order over constructed nights under the score and under the expected value, a gate loosened, a held stock and a stop at its buy passed over; each fold walked by its own score; and the remedy's lines over a register shaped as the operator's, refusing where the family holds nine or the step lists by no such order; the figures read off the document against the constants",
            ByExpectations),
        // 21.4's catalogue part: section 17's row for the five readings the operator chose at 21.2.
        [CheckReach.Key(LimitsTable, "The readings the operator chose")] = new Scoped(
            Verdict.Pass,
            "the five readings worked by hand at a constructed session through the ledger's one readings function: the relative strength at a new high and under one, none under its sessions and none while the index's series holds no close by one of them; the cluster's distinct open-market buyers inside its sessions, none where the insider history does not hold them and none for a member with no filer; the rating actions' net inside its sessions, none where the store holds no answer and none on a session after the ask; the revision from the newest fetch on or before the session, none before the first fetch; and the shares short over the covers' count, none while no store holds the reports; the figures read off the document against the constants",
            ByExpectations),
        // 21.6, the new readings' sources: the trends fetcher, the ratings refresh and the short interest reader, their two
        // stores, section 17's three rows and section 18's two.
        [CheckReach.Key(CatalogueTable, "Trends fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the night's estimate trends and the run log it reads and writes and the estimate trends feed, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Trends fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Ratings refresh")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the analyst views and the run log it reads and the run log it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Ratings refresh")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Short interest reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the members and the short interest it reads, the short interest and the run log it writes and the short interest feed, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Short interest reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Night estimate trends")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Short interest")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The ratings refresh")] = new Scoped(
            Verdict.Pass,
            "a refresh over a constructed store asks the members never asked first and then the oldest asked, stops with the day's asks at its cap and asks one under it, stops after three failed asks in a row, and asks nothing where the analyst job's own cap is reached; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The night's estimate trends")] = new Scoped(
            Verdict.Pass,
            "a constructed night's fetch asks every member holding no trend for the night in pages of the stated symbols, stores each current year from a capture read as sent, asks none past the day's allowance and none on a night run again for an earlier session, and its weighted calls are the night's at one a symbol; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "FINRA's short interest")] = new Scoped(
            Verdict.Pass,
            "a constructed read asks the settlements from the newest held, the history from FINRA's first, every stock the indices held on or after each in pages of the stated symbols, keeps each report with its published day worked by hand, keeps a report held as first read, and an answer at FINRA's most records is refused; the figures read off the document against the constants",
            ByExpectations),
        // On the operator's answer of 2026-11-17, item 6, the names refresh and the names it keeps.
        [CheckReach.Key(CatalogueTable, "Names refresh")] = new Scoped(
            Verdict.Pass,
            "the class declares the members and the listed names it reads, the listed names and the run log it writes and the symbol list feed, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Names refresh")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Listed names")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The symbol list's names")] = new Scoped(
            Verdict.Pass,
            "a constructed refresh over a recorded list keeps each member's name, the common stock's where a code is listed twice, asks nothing inside the week and asks again after it, and a refused list keeps every name held; the week read off the document against the constant",
            ByExpectations),
        // 24.3, the AI stock picker's fact writer, its naming test and what they keep.
        [CheckReach.Key(CatalogueTable, "Judge fact writer")] = new Scoped(
            Verdict.Pass,
            "the class declares the night's rows it reads, the judge facts and the run log it writes and no feed, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Judge fact writer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Judge naming test")] = new Scoped(
            Verdict.Pass,
            "the class declares the judge facts, the names and the naming tests it reads, the naming tests and the run log it writes and the local model, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Judge naming test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Judge facts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Judge naming tests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The AI stock picker's facts")] = new Scoped(
            Verdict.Pass,
            "a constructed night's short row worked by hand, the year's return and high over 252 closes and the stories of the 30 days to the next morning among it, each size read on both sides of each band's edge, no name, ticker, industry or date in any member's texts and the fields written the approved list's alone; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The naming test")] = new Scoped(
            Verdict.Pass,
            "over constructed answers a seeded draw of 100 members, two named in each round passing, three failing, five refused passing and six failing, and the judge starting only under a passed test of its field list's version; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A picker's fact a member does not hold, or a naming test that fails")] = new Scoped(
            Verdict.Pass,
            "a member holding a ledger row alone reading not on file in every field but the news, a store's year short of 252 closes reading no year's return or high, a plan holding no reward reading none, and a failed or untested field list starting no judge",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Judge picker")] = new Scoped(
            Verdict.Pass,
            "the class declares the judge facts, naming tests, names, membership, bars, indicators and pins it reads, the judge's pins, runs, questions and picks and the run log it writes and the local model, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Judge picker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Paper reads")] = new Scoped(
            Verdict.Pass,
            "the class declares the trades, fills, register, taken trades, rule tests, member readings, closes and fund closes it reads and that it writes nothing, each reconciled against the row, and the page and the worker read back the same figures through it over constructed stores",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Paper reads")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Promotion case store")] = new Scoped(
            Verdict.Pass,
            "the class declares the listings it reads and the cases and run log it writes, each reconciled against the row, and a constructed monthly run stores each case standing and none short of the rule",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Promotion case store")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Case words")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, pins, cases, words and run log it reads and the words and run log it writes, each reconciled against the row, and recorded answers are kept or refused for a number, a ticker or a name and asked once more",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Case words")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Trade story writer")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership and pins it reads and the stories and run log it writes, each reconciled against the row, and over a constructed store two finished trades are asked the newest sale first, one written, one refused four times and stored as not written, and a second run asks nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Trade story writer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Judge pins")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Judge runs")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Judge questions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Judge picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The AI stock picker's menu")] = new Scoped(
            Verdict.Pass,
            "each hold's stop and take-profit worked by hand from a close of 100 and again from a fill, a choice off the menu or a missing typical move pricing nothing, and a constructed night of 120 members asked in batches of 50, 50 and 20 keeping at most one each and picking two ranked; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A night the AI stock picker does not store before the next open, or a question it cannot read")] = new Scoped(
            Verdict.Pass,
            "a run at the next open and one still waiting on the local model's lock at it asking nothing, storing no pick and writing the night as missed, a reason naming its company refused and asked once more, and a reason holding a digit, a label picked twice and a choice off the menu each refused",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An AI stock picker run under another model, file, window or prompt than its pin")] = new Scoped(
            Verdict.Pass,
            "a run under a pin holding another prompt refused naming the prompt, one under another model refused naming the model, each asking nothing, and a first run writing its pin from the reading pin with the prompt's version; from 24.14 a pin under the one earlier prompt version followed by a new pin under this one, the run stored under it",
            ByExpectations),
        // 24.14, the operator's word of 2026-11-21.
        // 24.17, the operator's rulings of 2026-11-15 and 2026-11-16.
        [CheckReach.Key(LimitsTable, "The case for promotion's rule")] = new Scoped(
            Verdict.Pass,
            "each condition worked by hand on both sides over constructed records, a tie no win, 49 closed trades short and 50 enough, a book's 11 months short and 12 enough, a variant registered after the restart read from its own first night and one before it from the freeze's first day, and the long history's years before 2019 never read; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The facts an AI stock picker pick names")] = new Scoped(
            Verdict.Pass,
            "three facts a constructed sheet shows standing, none, two, one twice, a word no field is, one shown as not on file and the sector a sheet does not show each refused, and a constructed night's picks stored with the keys of the three facts each named; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An AI stock picker pick naming no fact or one its sheet lacks")] = new Scoped(
            Verdict.Pass,
            "over recorded answers a pick naming no fact and one naming the business score its sheet shows as not on file each refused, named on the run's row and its run log row and stored as no pick, the night's one pick naming three facts its sheet shows kept and ranked first",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The AI stock picker's four accounts")] = new Scoped(
            Verdict.Pass,
            "a pick walked by hand under each take-profit from the price it paid, the random draw repeated from its seed with the judge's count a night and a member placing no trade drawn past, the median and band read off eleven sorted accounts, the index held grown by its fund, a pick against two members worked by hand, and the accounts sizing and costing through the one account function alone; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An AI stock picker replay without the operator's word, over a night on or before the model's cutoff, or with another process waiting on the model")] = new Scoped(
            Verdict.Pass,
            "the plan worked by hand leaving out the nights on or before the cutoff and those run, its hours the count times the minutes and none stated before a live night is measured; nothing replayed without the word; a waiting process or the instant given stopping it before the next night; a held local lock read as waiting; a night's facts built again held to those stored with each difference named; and the replay's prefix the one the page reads apart",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A step or an entry the split rule sets aside")] = new Scoped(
            Verdict.Pass,
            "each cause worked by hand over a constructed table and series, a step on its own ratio read as a split and listed nowhere and one off it set aside beside its entry; the long history and the store's year read and counted by cause with the store file byte for byte as it stood; and no source the checkpoint writes one a rule's version pins",
            ByExpectations),
        // 24.12, the operating income fallbacks the pages read.
        [CheckReach.Key(CatalogueTable, "Fallback facts fill")] = new Scoped(
            Verdict.Pass,
            "the class declares the member readings, the companies and the filed facts it reads, the fallback facts and the run log it writes and the filings archive, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fallback facts fill")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Fallback facts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Every member's readings on every session")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Session reading years")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Promotion cases")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Promotion case words")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Trade stories")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and an update and a delete are each refused",
            ByMigration),
        [CheckReach.Key(FailureTable, "A finished trade's account the local model writes stating what its facts do not hold")] = new Scoped(
            Verdict.Pass,
            "recorded answers stating a price, a date, a share and a count the facts they name do not hold, a move the other way, a cause and another company each refused with its cause, the next ask naming what was refused, and a fourth refusal stored as not written",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A case's words the local model answers holding a number, a ticker or a company's name")] = new Scoped(
            Verdict.Pass,
            "recorded answers holding a number, a ticker of the members and a company's name each refused with its cause and asked once more, a second refusal kept with its cause, a kept case asked nothing again, and the page drawing code's sentences where no answer was kept",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Promotion swap")] = new Scoped(
            Verdict.Pass,
            "the class declares the register, presses and swaps it reads and the swaps and run log it writes, each reconciled against the row, and over a constructed store a Promote pressed before 15 Nov 2026 swaps both rules carrying both records and an Undo swaps them back, and on three days from then on a press is refused with nothing written and one a night finds is answered refused with both rules standing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Promotion swap")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Promotion presses")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Promotion swaps")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A Promote the night answers whose variant or running revision no longer stands")] = new Scoped(
            Verdict.Pass,
            "a Promote whose variant retired before the night and one naming no variant each answered without a swap, a Keep answered with nothing changed, the register's rows the same, and a night run again answering nothing twice",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Idea test run")] = new Scoped(
            Verdict.Pass,
            "the class declares the long setups, setups and notebook it reads and the notebook and run log it writes, each reconciled against the row, and over a constructed store a line outside the grammar and one the notebook holds are refused before anything is walked",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Idea test run")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Notebook fill")] = new Scoped(
            Verdict.Pass,
            "the class declares the loop runs, proposals, long searches and plan points it reads and the notebook and run log it writes, each reconciled against the row, and over a constructed store every source row is counted and written once, a fill run again writing nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Notebook fill")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Notebook")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and an update, a delete and two replaces are each refused over a constructed store",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The idea grammar and the one tester")] = new Scoped(
            Verdict.Pass,
            "a line parsed into its parts and two spellings read as one canonical line by hand, eleven lines outside the grammar each refused naming its part, twenty early setups' cut points worked by hand and unmoved by later setups, and the weekly bar worked by hand at 1 in 1,024 over it and 1 in 2,048 under it",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Waiting variants")] = new Scoped(
            Verdict.Pass,
            "the class declares the waiting variants it reads, the trades it writes, the register, the four tables of the live rules' orders, the bars it reads and the run log it writes, each reconciled against the row; over a constructed store a waiting variant walked from its live rule's two orders, the one opening under its floor written as kept out and the other ending as the live rule's, nothing written twice, and registered the night after a slot frees",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Waiting variants")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Waiting variants")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a floor variant entered once into a full family over a constructed register, a second entry refused",
            ByMigration),
        [CheckReach.Key(StoresTable, "Waiting variant trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and an order written once it has ended and never twice over a constructed store",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Recipe desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the every-session table it reads, the recipes' four tables and the run log it writes, each reconciled against the row; over a constructed store a recipe entered once and again said so, a field the store lacks listed and not entered, a rank within the industry entered and its industry as it stood listed once, a line outside the grammar writing nothing, a run without the word working nothing, a working reading a later session refused with nothing written, and a change's 50 figures written by hand",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Recipe desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Reading recipes")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a line entered once over a constructed store, two spellings read as one",
            ByMigration),
        [CheckReach.Key(StoresTable, "Recipe runs")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a run's row written with its figures, members and checked sessions by hand over a constructed store, none for a recipe refused",
            ByMigration),
        [CheckReach.Key(StoresTable, "Recipe readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a change's figures written by hand over a constructed store, none on a session its span does not reach",
            ByMigration),
        [CheckReach.Key(StoresTable, "Data requests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and each need listed once with its source over a constructed store",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Reading recipes")] = new Scoped(
            Verdict.Pass,
            "each operation worked by hand at a constructed session and the panel's whole working agreeing with each figure alone, a span off the list and a third operation refused, a run's figures written only where its 20 sessions read nothing later, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Partner desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the every-session table and the long bars it reads and the partner's two tables and the run log it writes, each reconciled against the row; over a constructed store of twelve S&P 600 members and one S&P 400 member the rows are the S&P 600's alone, a member each 21 sessions by 2018 with each month's return by hand, nothing fitted without the word, and with it trees learned on 2005 to 2014 alone and checked on 2015 to 2018 with rsi mattering most",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Partner desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Partner runs")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a fit's rows learned and checked and its trees whole written over a constructed store",
            ByMigration),
        [CheckReach.Key(StoresTable, "Partner tables")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and every cell naming a catalogue reading alone over a constructed store, rsi ranked first",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The trained partner")] = new Scoped(
            Verdict.Pass,
            "the split, the check's spread at +0.2, the importances at 0.4 and nothing, a reading's fifths and the grid worked by hand over a constructed tree and table, a month across either boundary and a row of 2019 in neither, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Reviewer desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the three pick tables, the every-session table, both ledgers and the learned scores it reads and the reviews and the run log it writes, each reconciled against the row; over a constructed store the two listed pullbacks and 100 drawn members each written once with the $1 the 40 cases closed before the night made, the five closing on the night never counted, a pick under another family's listing left out, nothing written without the word and a second review of the night writing nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Reviewer desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Reviews")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a night's picks and drawn members written once over a constructed store",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The reviewer")] = new Scoped(
            Verdict.Pass,
            "a pick's 40 cases and its line worked by hand, the ten closing on or after the night and its own stock's case never counted, fewer than 30 reading its line, the draw of 100 repeated from its seed, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Survivor desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the survivors' three tables, the setups, setup nights, bars and indicators it reads and the run log it writes, each reconciled against the row, and over a constructed store a queued survivor is walked to the newest night, its pick stored once and its state written once for its reason",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Survivor desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Survivors")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and an update and a delete are each refused over a constructed store",
            ByMigration),
        [CheckReach.Key(StoresTable, "Survivor states")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a survivor queued for one reason on two nights holds one row",
            ByMigration),
        [CheckReach.Key(StoresTable, "Survivor picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and the table is read by the desk and the Loop page's survivors alone, so no buy draws it",
            ByMigration),

        // From 24.37b the one tester's run over book ideas, a passed book's nights on paper, the books' grammar and the
        // researcher's one book an index.
        [CheckReach.Key(CatalogueTable, "Book test run")] = new Scoped(
            Verdict.Pass,
            "the class declares the every-session table, the marks and the notebook it reads and the notebook and run log it writes, each reconciled against the row, and over a constructed store a book walked, judged and written once, one outside the grammar refused and one the notebook holds passed over",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Book test run")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Survivor book nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a passed book's 25 nights written once each, its first two worked by hand with its leaders and its reshuffles",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The books' grammar")] = new Scoped(
            Verdict.Pass,
            "two spellings read into one line and twelve lines outside the grammar each refused with its part, a constructed book ranked, held, stopped, sold at its take-profit and reshuffled by hand, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The researcher's books")] = new Scoped(
            Verdict.Pass,
            "over a constructed store three indices asked once each, an answer that cannot be read asked once more and refused, the one book answered tested and written the same week and held the next, and a book and a rule idea read in one step-down worked by hand",
            ByExpectations),

        // From 24.38 the read of the quarterly and annual reports' words with its figure and its coverage, and the stocks about to
        // report.
        [CheckReach.Key(CatalogueTable, "Filing text pull")] = new Scoped(
            Verdict.Pass,
            "the class declares the members' spans and filings it reads, the figures and run log it writes and the one feed it asks, each reconciled against the row, and over a constructed store the six reports of eight its members' spans ask for asked for, one refused named and asked again alone, and two figures written whole twice",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Filing text pull")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Filing texts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and over a constructed store each report's figure is written with the report it is read against, the same rows on a second write",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The reports' words")] = new Scoped(
            Verdict.Pass,
            "a constructed submission's words counted by hand with its markup and its second document set aside, an unchanged text reading nought, a captured report against the same quarter's a year before reading the figure worked outside the code, the year before found on both sides of its 20 days, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The stocks about to report")] = new Scoped(
            Verdict.Pass,
            "the day expected worked by hand from past reports alone on both sides of the 45 days one already made stands within, the crowding of three reports worked by hand, a premium's line read and five outside the grammar refused, its one setup found over a constructed long history and its one pick of three stocks on a constructed night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A report the SEC refuses the words of")] = new Scoped(
            Verdict.Pass,
            "over a constructed feed a report refused is named with why, nothing of it kept and no figure written for it, and the next capture asks for it alone",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "The stocks about to report")] = new Scoped(
            Verdict.Pass,
            "read back over a constructed store: no card without an idea of it that passed, the night's two picks by name with its record a count below 50 closed trades, the record beside every stock's from the 50th worked by hand, and the page's counts, orders and trades holding none of them",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "How much the reports' words changed")] = new Scoped(
            Verdict.Pass,
            "read back over a constructed store: each year's quarterly and annual reports, companies and middle change worked by hand with the span beneath, and a store holding none saying how it is read",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Making room for a survivor")] = new Scoped(
            Verdict.Pass,
            "the admission worked by hand with room, with nine held and the lowest past 63 nights retired before a lower one at 62, one night younger the next lowest retired, and none past the minimum queuing with the nearest named, each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A survivor that cannot register yet")] = new Scoped(
            Verdict.Pass,
            "a time limit, a cap, no cap and the loose gates each queued with why, a name the running revision's never written or retired, and over a constructed store a queued survivor walked on the night and written once for its reason on two nights",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Researcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the long setups, setups, notebook and reading pins it reads, its three tables and the run log, and the local model, each reconciled against the row; over a constructed store a week refused everywhere asked twice and written failed, and a week whose one idea the notebook holds testing nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Researcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Research asks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a week asked twice holds its rounds' asks apart",
            ByMigration),
        [CheckReach.Key(StoresTable, "Research failures")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and the page reads a stored row's shares",
            ByMigration),
        [CheckReach.Key(StoresTable, "Research ideas")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and an idea the notebook holds written held",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The researcher's week")] = new Scoped(
            Verdict.Pass,
            "a failure list worked by hand over a hundred constructed picks, a band of 20 under the least left out and the larger gap first; the week's lines chosen by hand with ten tested, the waited first and every setup's strongest before any second; and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A week the researcher's model answers nothing")] = new Scoped(
            Verdict.Pass,
            "over a constructed store every ask refused, the week asked once more whole, 24 asks kept over two rounds, nothing tested and its row failed; an answer that is not one object asked once more and read; and eleven answers outside the grammar or holding a digit each refused with its cause",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Picker rule desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the every-session table, the marks, the partner's two tables, the notebook and the pins it reads and its two tables and the run log it writes, each reconciled against the row; over a constructed store with recorded answers an index the partner has not fitted not asked, the S&P 500 asked three times, a variant of a rule that passed refused with why, a notebook line held and the new rule alone handed to the one tester on its own index",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Picker rule desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Picker rules")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a run's rules written refused, tested with the notebook's row and held",
            ByMigration),
        [CheckReach.Key(StoresTable, "Picker rule asks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a run's three answered asks written",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The picker's own rules")] = new Scoped(
            Verdict.Pass,
            "a night's picks worked by hand as the best quarter rounded up and at most 5 by the rule's ranking; a 4th rule of an index in one run refused past the cap; and a pass worked by hand on both sides of the 50 closed trades, the fund and random picks",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A rule the picker gives refused")] = new Scoped(
            Verdict.Pass,
            "a copy of a rule that passed, a variant with one setting changed and a notebook line each refused or held with why by hand; over a constructed store a variant refused and a notebook line held, neither tested; answers holding a digit, naming none of its readings or outside the grammar each refused with its cause; and an index the partner has not fitted not asked, the run saying so",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Judge version desk")] = new Scoped(
            Verdict.Pass,
            "the class declares the one store it reads and writes and its row on the run log, reconciled against the row; the rule that passed ranked best on the early years makes the version by hand, none where none passed; and over a constructed store a rule version's night picks the best quarter of the stocks its rule qualifies through recorded answers",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Judge version desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Picker versions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a version made on Sunday runs on paper from the next night with its rule and cut points",
            ByMigration),
        [CheckReach.Key(StoresTable, "Picker past cases")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a candidate's cases and line are worked by hand over constructed cases",
            ByMigration),
        [CheckReach.Key(StoresTable, "Partner picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed night the top 5 by the partner's stored fit are worked by hand, a night stored once and none after its next open",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Partner account")] = new Scoped(
            Verdict.Pass,
            "the class declares what it reads and writes, reconciled against the row; over a constructed night its top 5 are worked by hand, an unreliable stock-session skipped and a member missing a reading not scored, a night stored once and none after its next open, and no rule's trade, pick or holding written",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Partner account")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Plan odds")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a constructed plan's nearest past cases are walked under it and tallied by hand",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Plan odds desk")] = new Scoped(
            Verdict.Pass,
            "the class declares what it reads and writes, reconciled against the row; a past case is walked under a card's plan scaled to its own typical move by hand, and the nearest cases of a constructed pick are matched and tallied by hand",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Plan odds desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Picker version events")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a counted press switches its index from its first night once, a second switch leaving the older replaced version on paper until a stop counts",
            ByMigration),
        [CheckReach.Key(StoresTable, "Picker version presses")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store each press written whether it counted: inside the window on a standing case it counts, after it or on a case that does not stand it does not, and a stop counts only on an older replaced version",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The picker's versions")] = new Scoped(
            Verdict.Pass,
            "a case worked by hand on both sides of the fifty closed trades and of each mean, the running version's, the fund's and random picks'; the failing check on both sides of the thirty closed picks and of each condition; and the slots past the survivors' cap of nine queued, each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A press on a picker version that does not count")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a press after the window, one on a case that does not stand and a stop on a version that is not an older replaced one each written as not counted with its line, and the night's slots switching nothing on a press that did not count",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Judge review desk")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and writes, reconciled against the row; over a constructed store its run reviews each index once, walks every pick of the running record whatever the account's cash, counts a leaning held four weeks over thirty closed picks, leads with a version failing live and asks its replacement, and writes the judge's ask through a recorded answer, the local model its one feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Judge review desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Judge reviews")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store an index's review written once a week with its closed picks, its failing line and its counted leanings",
            ByMigration),
        [CheckReach.Key(StoresTable, "Judge review asks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a failing version's replacement and the judge's new rule written in their places with their reasons, the next Sunday's picker reading both",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The AI judge's review")] = new Scoped(
            Verdict.Pass,
            "a leaning worked by hand on both sides of the four weeks and of the thirty closed picks, a week between breaking its run; the two tenths' gap and the three leanings over constructed closed picks of each index; and the judge's two asks read through its schema, each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The AI judge's review answer refused")] = new Scoped(
            Verdict.Pass,
            "an answer whose sentence holds a digit and one whose ask rests on a reading that does not count each read as refused with its cause, the review's figures and code's replacement still written",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Picker lesson desk")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and writes, reconciled against the row; over a constructed store its run asks the one index holding 30 closed picks through a recorded answer, writes the other two too few, makes that index's version from its lessons through the judge version desk and asks nothing a second time in the month, the local model its one feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Picker lesson desk")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Picker lessons")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store an index's month written once with its closed picks and outcome, the version made from it naming its row",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The picker's lessons")] = new Scoped(
            Verdict.Pass,
            "the thirty closed picks over a constructed store on both sides, an index with none written too few; the five lessons and the sixty picks the prompt lists read through the schema and the prompt; and the sixty seeded nights worked by hand, the same for any order of nights and none outside the span, each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The picker's lessons refused")] = new Scoped(
            Verdict.Pass,
            "a lesson holding a digit, one naming a ticker and one naming a company each read as refused with its cause, a plain word never read as a ticker, and an answer of none read as no lesson",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The AI stock picker within each index")] = new Scoped(
            Verdict.Pass,
            "the best quarter of the marked rounded up and held to 5 worked by hand on both sides of each bound, an index of 12 marked picking 3 and a fixed 5 taking 5 with no question of its own, 40 marked ranked by three questions of 14, 13 and 13 and then one of their best, a label marked twice read once and a ranking longer than asked keeping its first, a constructed index's figures placed in their tenths among its own members alone, and a short night's order with a version past the off-peak run's first slot written not run, each through recorded answers",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A night the AI stock picker marks no stock of an index, or a version the night cannot hold")] = new Scoped(
            Verdict.Pass,
            "an index none of whose stocks is marked picking none and asking no question of round two, its run written none with its count of marks; a version past its index's running one written not run and asked nothing; and an index whose own members' naming test has not passed refused alone, each through recorded answers",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A filer that files no operating income for a member's four newest quarters")] = new Scoped(
            Verdict.Pass,
            "each cause and each fallback line worked by hand over a constructed filer, the same line read for every quarter compared and named on the card and the report; a filer covered by neither line saying so; the refresh keeping the two lines apart from the filed facts and leaving them as they were; the fill reading the kept answers and asking for a filer that filed since; and no source a rule's version pins among those the pages' fallback writes",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A new reading's source refuses")] = new Scoped(
            Verdict.Pass,
            "over constructed stores a refused page of trends stores nothing while the pages after it are asked, a refused FINRA answer stops its run with what it stored kept and says why on its row, and three failed asks of Yahoo in a row stop the refresh",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member a new reading's source answers nothing for")] = new Scoped(
            Verdict.Pass,
            "over constructed stores a member whose trends answer holds no current year and a stock FINRA answers nothing for store nothing and are counted, and the ledger reads none for them, the refresh asking a member Yahoo holds no analysts for again only at its turn",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A path no bars reach")] = new Scoped(
            Verdict.Pass,
            "a series running out before the trade ends leaves it open with no result, a stop at its buy places no trade, and the benchmark averages only the members whose closes reach the exit's end and is none where none does",
            ByExpectations),
        [CheckReach.Key(LoopPage, LoopFindings)] = new Scoped(
            Verdict.Pass,
            "a family's figures beneath its rule today each with its value and trades, and an exit proposal's finding beneath its change, read back off the rendered page against the stored rows, a family with no figure and a proposal naming no change drawing none; and from 21.16 the dip's exit drawn with its finding and its press",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card's rule")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered card over a constructed store with a variant chosen in the link, by default and in a link naming no rule, its tabs naming each rule by the settings it differs on, its own book's holdings under the band with its words and its differing chips marked and the holdings it shares, adds and drops beside the page's book read from the store, and on the S&P 400 with no variant registered",
            ByReadSurface),
        // 17.6, winners against losers: the readings' store, section 17's search and null, section 18's reading no
        // learning year holds and the Loop page's readings.
        [CheckReach.Key(StoresTable, "Loop readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The conditions' search")] = new Scoped(
            Verdict.Pass,
            "the search over constructed nights keeping the winners at one cut and the losers at the other, neither keeping every listing, and a reading no listing holds finding nothing; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The conditions' null")] = new Scoped(
            Verdict.Pass,
            "the null worked by hand over every arrangement of two nights and of six, its mark the best itself and two thirds, a reading the same for every listing of a night held level, and 199 drawn at the seed past them; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A reading no learning year holds")] = new Scoped(
            Verdict.Pass,
            "a fold whose learning listings hold no reading finds no condition and reads no null, and a listing of the fold's year or after it is never read",
            ByExpectations),
        [CheckReach.Key(LoopPage, LoopReadings)] = new Scoped(
            Verdict.Pass,
            "each reading's spread beneath a family's proposals, folded shut, its listings, winners and losers, medians and edge by tenth read back off the rendered page against the stored rows, a reading no listing holds drawing none and a family with no spread drawing nothing",
            ByReadSurface),
        // 17.7, the learned score: its store, section 17's fit, proposals and match, section 18's model that cannot load
        // and score the tester has not passed, the card's part and the Loop page's score.
        [CheckReach.Key(StoresTable, "Loop models")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The learned score's fit")] = new Scoped(
            Verdict.Pass,
            "the score worked by hand over four hundred constructed setups and over eight hundred on two indices, a reading one row short of the share not weighed, a row missing a weighed reading left out, the reading that reads ahead never weighed and a fit short of the floor refused; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The learned score's proposals")] = new Scoped(
            Verdict.Pass,
            "the hooks a fitted score's registration would set ordering a constructed night by its score and leaving the lowest two fifths' floor off, its rank and both floors read off its hundredths; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Setups like a pick")] = new Scoped(
            Verdict.Pass,
            "the part worked by hand over a thousand constructed setups on both sides of its sentence, the pick's own stock never matched, a stock matched once within its run of sessions and one short of the floor drawing none; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A model that cannot load")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a card with no score fitted saying so and one whose stored score cannot be read naming the failure, each written with its lines and no rank, read back off the rendered card",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A score the tester has not passed")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the newest run's score with no proposal passed drawing no rank and the words on the card on Tonight, on the stock's page and on the Loop page, and a newer run's passed drawing the rank on all three",
            ByReadSurface),
        [CheckReach.Key(CardPage, CardChancePart)] = new Scoped(
            Verdict.Pass,
            "the sentence read back off the rendered card on Tonight over a constructed store: the share that reached their target and the mean made after costs with its range, a trailing setup's share that ended above its buy and a mean lost, and none drawn on a card holding no chance",
            ByReadSurface),
        [CheckReach.Key(CardPage, CardScorePart)] = new Scoped(
            Verdict.Pass,
            "the setups like the pick and the rank or the words read back off the rendered card on Tonight and on the stock's page over a constructed store the night matched from the ledger, on both sides of the sentence that they are not distinguishable from the rule's record",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopChoices)] = new Scoped(
            Verdict.Pass,
            "a family's procedures read back off the rendered card, each with what it does in the reader's words and the version it would run now, its trades, its chance of luck beside the odds it needs and whether it beat staying put, with the line that an approval waits on the operator's word and no press, and nothing for a family with none",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopScore)] = new Scoped(
            Verdict.Pass,
            "the score's weight in words and its hash beneath a family's proposals, the words saying it is not yet validated before a proposal passed and the rank tonight's card carries after, read back off the rendered page",
            ByReadSurface),
        // 17.8, the fundamentals-first family: section 17's family and search, section 18's member no filed fact reaches
        // and the family's card on Tonight.
        [CheckReach.Key(LimitsTable, "The fundamentals-first family")] = new Scoped(
            Verdict.Pass,
            "each check worked by hand on both sides of its threshold at the provisional setting and at stricter ones, a reading not held passing none, and a filing filed the day before the session changing a member's answer that night through the night's own readings and answers while one filed on the session does not; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The fundamentals-first search")] = new Scoped(
            Verdict.Pass,
            "the grid's settings each once with the provisional among them, a setting's figures worked by hand over constructed trades at the trade floor and one under it and with two of the last three years under nothing, and what luck passes of the grid; from 21.5 the per-rule test over a constructed store walking no rule of the family, the night computing it no longer; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member no filed fact reaches")] = new Scoped(
            Verdict.Pass,
            "a member whose filer's facts are not stored failing the revenue check through the night's own readings and answers, and a reading not held passing no check",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "The fundamentals-first family's card")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over constructed stores: on the S&P 400 the fourth card after the drift's with its rule in words a click away beneath its chips and its pick named by its place among the buy points, whose row draws its plan, on the S&P 600 listing none with the check its member stopped at in its line and its funnel, and on the S&P 500 the fourth after its own families' three drawn from the index families' rows and saying so",
            ByReadSurface),
        // 22.1, the short-term dip: its step's catalogue and matrix rows, its four stores, section 17's settings, section
        // 18's four rows, its card on Tonight and its trades on Past picks.
        [CheckReach.Key(CatalogueTable, "Dip family")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the calendar, the reported quarters, every other family's picks and trades and the member readings it reads and its own four tables it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Dip family")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Dip nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Dip results")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Dip picks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Dip trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The short-term dip")] = new Scoped(
            Verdict.Pass,
            "the 2-session RSI, each gate on both sides of its threshold and exactly at it, the exit's average, the exits and the order worked by hand over constructed bars and read against the fixture's derived figures, a report on the drop's last session and on the time limit's last refused while one the session after is not, and the constructed S&P 400 night storing every member's answer and giving way to every other family's list and open trades; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member short of the dip's 200 sessions")] = new Scoped(
            Verdict.Pass,
            "a member holding 150 stored sessions on the constructed night failing the history gate with its row naming the sessions stored, a member missing one session of its stored year and one whose series is marked suspect failing it with nothing read from their closes and their rows naming the session and the mark, and the funnel counting all three there",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A dip member with no typical move")] = new Scoped(
            Verdict.Pass,
            "a member passing every other gate with no typical move and with one of nothing failing the last gate, placing no stop and ranked nowhere",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A dip member with no report date on file")] = new Scoped(
            Verdict.Pass,
            "a member the constructed calendar holds no date for passing its report gate with none on file and its card's checklist saying so, while one dated the night is refused",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No next session stored for a dip trade")] = new Scoped(
            Verdict.Pass,
            "the night's picks kept unbought while the store holds no session after the night, a sale set on the last stored session waiting with the trade held, and a stored trade whose stock's bars skip the session after its listing kept unbought on the night, a walk stopping at a skipped session",
            ByExpectations),
        // The dip stopped by the operator: the step that closes its trades, and what a stop does.
        [CheckReach.Key(CatalogueTable, "Dip closing")] = new Scoped(
            Verdict.Pass,
            "the class declares the register, the bars, the member readings and the dip's trades it reads and the trades and the run log it writes, each reconciled against the row; and over constructed stores each kind of open trade is closed by hand, and a night after the last writes nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Dip closing")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Shared account test")] = new Scoped(
            Verdict.Pass,
            "the class declares every table it reads and writes none, reconciled against the row; over made-up days worked by hand a sale at the close pays for no buy of that day, one stock ordered twice is bought once and short cash goes the way stated; and over a constructed store of two live rules each strategy alone comes out at its own account and no table gains a row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Shared account test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Replaced closing")] = new Scoped(
            Verdict.Pass,
            "the class declares the register, the bars and the eleven tables of trades and fills it reads and those it writes with the run log, each reconciled against the row; and over constructed stores each kind of row a replaced setting left is closed by hand, the version kept beside its successor and every running setting's left as they stood, and a night after it closes only what an earlier one could not",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Replaced closing")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FailureTable, "A strategy the operator stops")] = new Scoped(
            Verdict.Pass,
            "over a constructed register the command retiring every rule of the strategy at one instant and no other, and each of its refusals writing nothing; over constructed stores the session its trades are sold from on each side of an open, a trade bought, half sold, waiting, ended by its own plan before and with no open stored each closed or left by hand, and a failed closing leaving every trade for the next night at the same open; a whole night with it stopped writing no row of it and every other row the same; and every page and reader without it",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "The short-term dip's card")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed S&P 400 night the market check closed: the dip's card last of the swing families and numbered among them, listing on its own setting with its provisional marker and its notes on a stock held by a trade and one it gave way on, its tile, the market line saying it reads its own setting and counting the members it passed, a pick's card wording its plan by the dip's own exits, and the dip's label on the row of the stock it gave way on; a stock one gate short of it only where it dropped and missed one other gate that is not its report, and its tile saying its part was not computed on a night it failed",
            ByReadSurface),
        // 22.2, the dip's setups and its sweep: section 17's grid, section 18's row and the Ledger page's counts.
        [CheckReach.Key(LimitsTable, "The short-term dip's sweep grid")] = new Scoped(
            Verdict.Pass,
            "one sweep trade's result and benchmark at the next open worked by hand over a constructed history and read the same by the tester's walk, the walk's exit read in place of the average, the dip's loose gates on both sides of their step past the widest the grid reads, and the VIX's level at its median's edge; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A market series missing a session the dip's sweep reads")] = new Scoped(
            Verdict.Pass,
            "the VIX's level read closed on a session missing its close and on one whose median reaches a session missing its close, a day the exchange was closed passed over",
            ByExpectations),
        [CheckReach.Key(LedgerPage, "The short-term dip's setups")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store: the dip's card on each of the three indices with its year's setups, its passes, its picks and its settled as each index's summary stored them, and a settled dip setup's path drawn with its buy and its stop and no target, its end the exit",
            ByReadSurface),
        // 22.4, on the operator's ruling of 2026-10-24: the brief read atop every chart page.
        [CheckReach.Key("15.22 Chart", "In brief")] = new Scoped(
            Verdict.Pass,
            "every fixture name's chart page opening on its brief, each line worked by the suite from the figure the store holds for it and read back off the page; each template worked by hand over constructed figures, the listing rule's plan where a rule lists the stock and the levels plan where none does, each chip read off the night's answers on the S&P 500 and the S&P 400, the line of what to watch for on both sides of each condition and nowhere else, each figure not stored said so, the panels stacked at a phone's width, and no source a rule pins written",
            ByReadSurface),
        // 22.8, on the operator's ruling of 2026-10-24: the fundamentals scorecard's step, its store, section 17's numbers,
        // section 18's three rows and its card on the chart page and the full page.
        [CheckReach.Key(CatalogueTable, "Fundamental scorer")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the calendar, the companies and the filed facts it reads and its own table it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fundamental scorer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Fundamental scores")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The fundamentals scorecard's numbers")] = new Scoped(
            Verdict.Pass,
            "each of the nine checks worked by hand on both sides of its threshold over a constructed filer whose four quarters read its six-month spans, a financial company's seven, the word's cut points at 4, 5, 7 and 8 of nine and at the shares of seven, a split between the two counts and a dividend's step, and the night's step over a constructed store of nine members storing each check with its figures, the places on gross profit over assets, the multiples and an industry's median over three members and none over two, and a newer quarter ending 46 days after the one scored and not one ending 45; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A quarter reported and not yet filed")] = new Scoped(
            Verdict.Pass,
            "the night's step over a constructed store storing as awaited a quarter the calendar says was reported two days before the night beside the score of the one before, and one ending 46 days after the one scored, while one ending 45 days after it and one reported after the night are not",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A line the scorecard needs not filed")] = new Scoped(
            Verdict.Pass,
            "a check whose line is not filed counted neither passed nor among the checks that applied and naming the line, debt read under a later concept in its order, four checks read giving no word, and the night's step storing a member filing only its net income, its cash and its assets with four checks read, no word and each of the five it could not read naming its line",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A financial company on the scorecard")] = new Scoped(
            Verdict.Pass,
            "a financial company's seven checks and its count worked by hand, the current ratio's and the gross margin's not applying, six of seven mixed and clearing the floor of seven in nine, and the night's step storing a bank filed in GICS's Financials sector on the night as seven of seven",
            ByExpectations),
        [CheckReach.Key("15.22 Chart", "Fundamentals")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered chart page over a constructed store beneath the brief read: the word and the count, each check a ticked or crossed sentence with its figures, a check not read naming its line, a financial company's two saying they do not apply, a newer quarter reported and not yet filed named, the four lines not scored with a line holding nothing saying so, the brief read's business panel opening on the card's one line, and the plain-words check passing on the card",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Fundamentals")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered name page over a constructed store after the margins, the same card as the chart page's read off the night's stored scorecard, and a stock with no scorecard stored saying so",
            ByReadSurface),
        // 22.9, on the operator's ruling of 2026-10-24: Quality at a fair price's step, its three stores, section 17's
        // starting settings, section 18's two rows, its card on Tonight and its step in section 14.
        [CheckReach.Key(CatalogueTable, "Quality family")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the scorecards, the ledger's readings and the member readings it reads and its own three tables it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Quality family")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Quality nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Quality results")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Quality holdings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Quality at a fair price's starting settings")] = new Scoped(
            Verdict.Pass,
            "the floor of 7 in 9, a share of the checks that applied, on both sides of it with four checks read giving no word, the valuation's place at 0.5 and a hair under it, the order by the score's share, the place and the ticker, a reshuffle on the first night and each month's first, and the step over a constructed store choosing the top 10 on its first night, keeping a holding still qualifying and selling one that fell under the floor at the next month's first session while filling the places down the ranking; the figures read off the document against the constants",
            ByExpectations),
        // 22.10, on the operator's ruling of 2026-10-24: section 17's grid of Quality at a fair price's history test.
        [CheckReach.Key(LimitsTable, "Quality at a fair price's history test")] = new Scoped(
            Verdict.Pass,
            "the grid's settings each once with the starting one among them, one setting's walk over a constructed tape worked by hand, its holding's result, benchmark and edge and the tester's month over the same holdings, the floor, the valuation and the trend on both sides at a reshuffle, and a sale on a filing dropping the score worked by hand beside the same walk selling at reshuffles only; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member the quality family cannot score or value")] = new Scoped(
            Verdict.Pass,
            "the rule over four checks read giving no word and over no valuation's place giving none valued, and the step over a constructed store storing a member read so with its reason and choosing it on no reshuffle, and keeping a holding whose stock holds no close on a reshuffle night unanswered and unsold while one whose score fell is sold",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A quality buy whose next session is not stored")] = new Scoped(
            Verdict.Pass,
            "a holding whose stock holds no bar on the session after its choice left unbought and counted waiting on the step's row, then bought at the open of the first session the store holds after it",
            ByExpectations),
        [CheckReach.Key("15.7 Tonight", "Quality at a fair price's card")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store's S&P 400 night: the card after the sector heavyweights' with its tile among the setups and their count in words, its sentence, its three tiles with its holdings' change since the last reshuffle beside the index's stocks', each holding's score, place, change since bought and tonight's line, what the reshuffle chose, the next in line and its rule a click away; a night its part failed saying so and nothing else, and a store whose step read no night saying its first holdings come on its first night",
            ByReadSurface),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.NightlyRun.QualityStep)] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the filings refresh and before the Treasury's 10-year, read off the document, the night's output and its run log's order, its row recording no model call and no request",
            ByNight),
        // 22.13, on the operator's ruling: the Fundamentals family's step, its three stores, section 17's
        // starting settings, section 18's two rows, its card on Tonight and its step in section 14.
        [CheckReach.Key(CatalogueTable, "Improving family")] = new Scoped(
            Verdict.Pass,
            "the class declares the members, the bars, the companies, the filed facts, the scorecards, the ledger's and the member readings and the release readings it reads and its own three tables it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Improving family")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Improving nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Improving results")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Improving trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The Fundamentals family's starting settings")] = new Scoped(
            Verdict.Pass,
            "the bar read as a share on both sides of it, the rise over the filing before, the sales growth speeding up, the hold and the flag on both sides of each, a filing first read on the night told from one read before, and the step over a constructed store buying a member at its next open, selling one whose score fell, one at its last session and one that left the index; the figures read off the document against the constants",
            ByExpectations),
        // 22.14, on the operator's ruling of 2026-10-27: section 17's grid of the Fundamentals family's history test.
        [CheckReach.Key(LimitsTable, "The Fundamentals family's history test")] = new Scoped(
            Verdict.Pass,
            "the grid's settings each once with the starting one among them, one filing's trade over a constructed tape worked by hand, its result, benchmark and edge and the tester's month over the same trade, each dial on both sides with the starting setting buying where the night's own answer does, the sales on a falling score, at the time limit and on leaving the index, and a constructed filer replayed night by night with the flag that stood the night before; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A filing the Fundamentals family cannot weigh")] = new Scoped(
            Verdict.Pass,
            "the rule over four checks read and over no sales growth read giving each its reason, and the step over a constructed store storing a member read so with its reason and buying nothing on it",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A Fundamentals buy whose next session is not stored")] = new Scoped(
            Verdict.Pass,
            "a trade whose stock holds no bar on the session after its choice left unbought and counted waiting on the step's row, then bought at the open of the first session the store holds after it",
            ByExpectations),
        [CheckReach.Key("15.24 Home", "The day")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over constructed stores: each headline's branch, healthy, shaky, weak and on the S&P 400 mixed, worked by hand from the share, the floor, the index's move and the rules open; the bar with the floor marked on the S&P 500 and none on the S&P 400; the three tiles with their dots and words; and a figure not stored saying so",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "Tonight's ideas")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store: the count and the session, each card in Tonight's order with its tag, sentence, prices and bar worked by hand from the stored plan, a trailing plan's line in the target's place, the link to its chart page and to Tonight, the note beneath, and a night with no buys saying so and why; from 22.48 the S&P 500's buys of a night in Tonight's order and the line naming those left out with their families; and from 22.49 See the plan linking to Tonight at the stock's row and How it sells to its row on its own card",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "How past ideas have done")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store: the combined account's day, its closed ideas and those that made money, its return and the equal-weight hold of the index's stocks worked by hand from their closes, the line about 300 finished trades and the link to Past picks; and from 22.52 the account's line naming the day the current rules' first trade counts with the replay's words where it applies and none on the copy, and the system's every version on a line apart",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "How it works")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page: the four tiles with their titles and sentences, each linking Tonight at its family's card",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "The foot")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page: the line and the press opening Tonight on the index read, and the disclaimer beneath everything",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "On the read-only copy")] = new Scoped(
            Verdict.Pass,
            "the copy's route list, its masthead's Home before Tonight, its server route for Home and for Tonight, and Home's head marked as of the close, each read off the copy's own functions",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The Fundamentals family's card")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a constructed store's night: the card in the fundamentals-first family's place with its tile in that slot, its sentence, its four tiles, the two tabs with each improver's score, what changed and its status, the strongest scores with the quality book's words, and its rule a click away; a night its part failed saying so, a store whose step read no night saying so, and the fundamentals-first family's card and tile drawn nowhere; and from 22.50 each score read as its count of the checks that apply, the rule as a score in every 9 of them, and a stock short of the bar worked by hand at its own count; and from 22.51 a buy holding a reading drawing its entry check's line on its card row, its buy row and Home, and a stock held and not bought drawing none",
            ByReadSurface),
        // 23.10, on the operator's ruling of 2026-11-16: a book's own exit beside its live book.
        [CheckReach.Key("15.7 Tonight", "A book's own exit")] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over a frozen book's nights: the fold headed as a record that draws no pick and cannot go live as it stands, its holdings and its positions' mean change beside the live book's, and none on a provisional card; each kind's walk worked by hand over constructed nights, and no source it runs through writing the store or naming a registration or a pick",
            ByReadSurface),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.NightlyRun.ImprovingStep)] = new Scoped(
            Verdict.Pass,
            "the night runs the step after Quality at a fair price's and before the Treasury's 10-year, read off the document, the night's output and its run log's order, its row recording no model call and no request",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.NightlyRun.AccountsStep)] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the Fundamentals family's and before the Treasury's 10-year, read off the document, the night's output and its run log's order, its row recording no model call and no request; and over a constructed week every order the news held is worked by hand to its later buy, its broken plan, its last day or its next reshuffle",
            ByNight),
        // 17.9, approval and the live alarm: the apply step's and the alarm's catalogue and matrix rows, five stores,
        // section 17's alarm and setting, section 18's two rows, the Loop page's three regions, Tonight's line and the
        // card's row for a rule standing at an approved change.
        [CheckReach.Key(CatalogueTable, "Loop apply")] = new Scoped(
            Verdict.Pass,
            "the class declares the register, the runs, the proposals and the decisions it reads and the applications and the settings it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Loop apply")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Live alarm reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the bars, the runs, the references, the settings and the trades and holdings it reads and the periods it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Live alarm reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Loop references")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Loop decisions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Loop applications")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Provisional settings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Alarm periods")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The live alarm")] = new Scoped(
            Verdict.Pass,
            "the rule of two periods running worked by hand on both sides at each period's own count over a reference whose every unit holds one edge, a period of four units neither counting nor breaking the run, and a store's settled periods each written once with the run carried on; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The adopt setting")] = new Scoped(
            Verdict.Pass,
            "the shipped settings read as on approval, any other word refused, and a proposal holding no decision applied only where the setting reads automatic",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An approval that cannot be applied")] = new Scoped(
            Verdict.Pass,
            "the apply step refusing with why an S&P 500 rule's change, a book's, a family's no approval reaches, a proposal stating no change and a restore naming no change the family holds, writing no setting; and the fundamentals-first family's change refused on every index, a frozen swing rule's setting refused while its hooks register the live rule again, the S&P 400's frozen breakout, the S&P 500's dip and its quality book each registering its live rule again at the change over a register shaped as the operator's, and an S&P 500 family at nine taking the change with the rule it replaces in the background; and the same three changes applied on the last night before 15 Nov 2026 and refused with why on four nights from then to May 2027, one of them run after midnight UTC, with nothing registered or stored",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An alarm on a rule")] = new Scoped(
            Verdict.Pass,
            "a rule flagged on two counted months under its floor with nothing else written, a period holding an unsettled trade read by no alarm until it settles, and an index no tester run has stored a reference for read by none",
            ByExpectations),
        [CheckReach.Key(LoopPage, LoopWord)] = new Scoped(
            Verdict.Pass,
            "read back off the rendered page over constructed stores: the two presses on the newest run's passing proposal to its own route, each word given with what the apply step did with it, a book's and an S&P 500 rule's offering no press and saying why, and each press writing one decision under the page's header or refusing with nothing written; and on 15 Nov 2026 and on three later days no Approve and no restore drawn with why in their place, both presses refused with nothing written and a decline written, and on the day before it both offered and written",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopDecided)] = new Scoped(
            Verdict.Pass,
            "every word given on the index with what the apply step did with it, every setting an approval stored, and each change the operator gave their word on by itself with the revision it started, read back off the rendered page against the stored rows",
            ByReadSurface),
        [CheckReach.Key(LoopPage, LoopAlarm)] = new Scoped(
            Verdict.Pass,
            "each family's periods against their floor with the flag, and a flagged rule's restore with its press writing once and then waiting, read back off the rendered page against the stored rows",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The live alarm's line")] = new Scoped(
            Verdict.Pass,
            "the line naming each flagged family on its index with its newest period and the Loop page's link, and none where no family is flagged",
            ByReadSurface),
        [CheckReach.Key(CardPage, CardApproved)] = new Scoped(
            Verdict.Pass,
            "a card whose rule stands at an approved change drawing in the record's place the line that the record stored replays the setting before the change, read back off the rendered card",
            ByReadSurface),
        // 17.10, the monthly run: its catalogue and matrix rows, section 17's row and section 18's.
        [CheckReach.Key(CatalogueTable, "Monthly run")] = new Scoped(
            Verdict.Pass,
            "the class declares the loop runs, proposals and decisions and the run log it reads and the run log it writes, each reconciled against the row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Monthly run")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "The monthly run")] = new Scoped(
            Verdict.Pass,
            "the steps in order over constructed steps, the waits for the night's window and lock by a clock its own wait moves, the drain's lock held while a step runs and left to a step that takes it itself, the report putting each family's strongest passing proposal to the operator over a constructed store, and given hours each step started where a table worked by hand starts it, on winter and summer weeks and both nights the clocks change, and given none each started as the one before it ends; `nightly-run` holds the history's tolerance worked by hand at both ends over a constructed history, a rebuild past it writing nothing, and the script giving the hours and taking them back",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A monthly run that fails")] = new Scoped(
            Verdict.Pass,
            "a step that does not hold writing its row with why and stopping the run, and a run started again for the month going on from the first step no try held and running none twice",
            ByExpectations),
        // 19.4, the per-rule test and paper trading: the two stores, section 18's row, and the screen's and the trade
        // log's rows.
        [CheckReach.Key(StoresTable, "Rule tests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Rule test years")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A rule the per-rule test cannot walk")] = new Scoped(
            Verdict.Pass,
            "a rule reading the analysts' estimates, one reading a business's reported quarters and a variant whose head cannot be walked each stored with the reading it lacks and no figure over a constructed ledger, its verdict naming what judges it instead, the rules beside them judged as they stand; and from 21.1 each cause the run of 2026-10-27 could not test routed to its sweep's own reading or kept with its judge over constructed registrations, a rule at a level its sweep reads walked by that reading's own trades over a constructed history, a book off the six settings walked at its own setting with its months the record command's, and the tone condition's opposite the complement of the variant's over the releases read",
            ByExpectations),
        [CheckReach.Key("15.21 Paper trading", "Order changes")] = new Scoped(
            Verdict.Pass, "a constructed night's order changes read back at the top of the rendered page under their headings with none tonight under an empty one, and a night with none written saying so", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Your account")] = new Scoped(
            Verdict.Pass, "the sentence on what the page is, the account's line of the settings kept or the example's and the form behind Change the account read back off the rendered page, and distinctive settings found in no byte of the store or the run log", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", PaperHalvedTrade)] = new Scoped(
            Verdict.Pass, "a trade the walk sized at half drawn in its account's log with its mark and its row's flag, and a trade sized whole with neither, read back off the rendered log", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", PaperCombined)] = new Scoped(
            Verdict.Pass, "the live setups' accounts averaged worked by hand over two accounts starting on different days, each one's growth from its close before the later start, a trade bought and sold before it and a skip before it left out, and its tile, its line and its card with the line on what it is read back off the rendered page from the views the rules' own accounts are walked into", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", PaperToneLine)] = new Scoped(
            Verdict.Pass, "the operator's sentence read back beneath the tone variant's words in the variants' table and the scorecard's variants over a constructed register, and no other rule's row carrying it", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", PaperSurvivorsLine)] = new Scoped(
            Verdict.Pass, "the survivors line read back beneath every drift row in the variants' table and the scorecard over constructed accounts, the live rule's and a variant's, and no other family's row carrying it", ByReadSurface),
        [CheckReach.Key(LimitsTable, PaperCombined)] = new Scoped(
            Verdict.Pass, "the averaged account worked by hand over two accounts, and a rule's own account over eleven picks of one session holding ten at a tenth of its value each; the figure read off the document against the constant; and a buy sized at what the tenth leaves after what the account already holds in the stock, worked by hand", ByReadSurface),
        [CheckReach.Key(FailureTable, PaperTwoFamilies)] = new Scoped(
            Verdict.Pass, "a stock two families picked held in each family's own account and in the averaged account once for each, skipped by neither, worked by hand", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "The tiles")] = new Scoped(
            Verdict.Pass, "each live or provisional account's tile read back off the rendered page over a constructed store, its return worked by hand from the walk at a tenth of the account, its trades open and closed and its day, and the fund beneath each tile over that account's own days worked by hand from its closes, or the day they start", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "The chart")] = new Scoped(
            Verdict.Pass, "the lines read off the rendered chart over a constructed store: each family's head and yours by default, a chosen family's variants added dashed, and each line's points worked by hand from the walk", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "The chart's key")] = new Scoped(
            Verdict.Pass, "a key a line read off the rendered chart, every line the hash names drawn in the markup, and the toggle read off the shell's script", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "What the system bought")] = new Scoped(
            Verdict.Pass, "the live and provisional rules' trades read back off the rendered page newest first under each tab and each chip with the links keeping every other key, the stocks not bought worked by hand a reason at a time each linking to its chart, and the earlier versions folded", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "An open trade")] = new Scoped(
            Verdict.Pass, "each open trade's standing worked by hand at one typical move from its target and its stop and a hundredth past, the nearer of two and a tie, from its fill and a holding's words, its trailing stop raised and its result so far through a split, and each read back off the rendered row", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "A closed trade")] = new Scoped(
            Verdict.Pass, "each ending worked by hand at its target, its stop, its trailing stop and its cap, a holding's reason and a page list's outcome, its result and its edge read back off the rendered row and one with no benchmark saying so", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "An account's start and the version it counts")] = new Scoped(
            Verdict.Pass, "a variant registered again read off its rendered row from its new registration's first session with its version under the pointer and the two earlier trades it leaves out, its walk worked by hand over the trades after it alone, the live account leaving none out, and the start carried to a reproducing replay's session with the words saying so", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "What the variants did differently")] = new Scoped(
            Verdict.Pass, "the family chosen in the link read back off the rendered page with its select, a row a rule with what it changes and its trades shared and alone worked by hand, its return with its label and its verdict beside it, the trades only a variant took beneath, a family with no variant saying so, and from 21.20 a variant registered after the newest night read back off the rendered page with its number, what it changes, no trades and its line, its first night worked by hand on each side of the night's usual start, over a weekend and a holiday", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Rule scorecard")] = new Scoped(
            Verdict.Pass, "the rule chosen in the link read back off the rendered page with its select, its two halves apart and its variants folding out beneath with their verdicts, their years better and their progress", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "An account's test years verdict")] = new Scoped(
            Verdict.Pass, "each verdict worked by hand from constructed test rows on both sides of each screen, each test year's word and edge worked by hand, a chance placed on the scale of luck at each zone's edge with its words, and the half read back off the rendered scorecard with the warning on a rule chosen on its years", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "An account's record since registration")] = new Scoped(
            Verdict.Pass, "each account walked by hand with a skip and an uncosted trade, its progress worked by hand toward the count with its mean edge, its label at 299 and 300 trades and at 35 and 36 months, and the half read back off the rendered scorecard apart from its verdict, a provisional rule's saying it keeps no record", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Your own trades")] = new Scoped(
            Verdict.Pass, "the operator's own trades read back off the rendered page with their count, their return and their trade log's link, and the line where none is taken", ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "The lines beneath")] = new Scoped(
            Verdict.Pass, "the entry's line beneath what the system bought and the adoption's beneath the variants' table read off the rendered page", ByReadSurface),
        // 19.5, Universe: its tiles, search, sorting, rows a page, chips, readings' bars, phone cards and the corrections'
        // fold, with section 17's two rows they read.
        [CheckReach.Key("15.8 Universe", "Sector tiles")] = new Scoped(
            Verdict.Pass, "each tile's members, uptrend count, count on tonight's lists and fund return read back off the rendered page against counts worked by hand over a constructed store, a member filing no sector in no tile and named beneath, the S&P 400's tiles saying the trend is not read, and each tile's link filtering the table to its sector", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Search")] = new Scoped(
            Verdict.Pass, "a ticker's opening letters and a part of a company's name each keeping the rows worked by hand, a ticker's middle letters keeping none, and the shell's script putting the box's words in the link with the page back to the first", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Sorting")] = new Scoped(
            Verdict.Pass, "each column's sort worked by hand both ways over constructed rows with a row holding no value last either way, and each heading's link turning the sorted column the other way read off the rendered table", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Rows a page")] = new Scoped(
            Verdict.Pass, "fifty, a hundred and every row a page read back off the rendered page over a constructed store of more rows than a page, each chip keeping the other keys", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Near a level")] = new Scoped(
            Verdict.Pass, "each chip worked by hand over constructed rows at one typical move from the band's edge and a hundredth past it, a close inside the band kept", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "One gate short")] = new Scoped(
            Verdict.Pass, "the members one gate short worked by hand from constructed gate rows and family answers, the first in the one family order taken and an excluded member left out, the chip keeping them and the tag naming the setup and the gate read off the rendered row, the S&P 400's page saying it cannot read it over a night storing only the first part each member failed, and from 20.11 its chip keeping the four a closed market check alone keeps off over a constructed night", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "The readings' bars")] = new Scoped(
            Verdict.Pass, "the strength's bar filled to its place, the dry-up's ticked at the open filter version's ceiling and the tightness's carrying no tick, read back off the rendered table against the store", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "On a phone")] = new Scoped(
            Verdict.Pass, "the stylesheet's rule under the phone's width drawing a row as a card of its name, close, trend and distance picture with every other column and the headings hidden and the sector tiles two a row, read off the rule", ByReadSurface),
        [CheckReach.Key("15.8 Universe", "Corrections")] = new Scoped(
            Verdict.Pass, "the notice drawn on the thirtieth day after the newest session it affects and the linking line on the thirty-first, read off the rendered page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Corrections")] = new Scoped(
            Verdict.Pass, "the folded region drawn with its sessions on the thirty-first day and none on the thirtieth, read off the Run region", ByReadSurface),
        [CheckReach.Key(LimitsTable, "Near a level")] = new Scoped(
            Verdict.Pass, "the near-level chips worked by hand at the edge and a hundredth past it on both sides; the figure read off the document against the constant", ByReadSurface),
        [CheckReach.Key(LimitsTable, "Correction notice age")] = new Scoped(
            Verdict.Pass, "the notice and its fold on both sides of the thirtieth day; the figure read off the document against the constant", ByReadSurface),
        // 19.6, the Queue: its reports written by hand and section 17's window.
        [CheckReach.Key("15.15 Queue", "Written by hand")] = new Scoped(
            Verdict.Pass, "the passes no request names worked by hand a New York day each with their reports and cost, a pass a settled request names, one a request being written is under and a theme's run left out and a trial's call kept out of the cost, read back off the route over a constructed store and off the fixture's pass run by hand", ByReadSurface),
        // The 19.6 correction of 2026-10-14, the Write now press.
        [CheckReach.Key("15.15 Queue", "Write now")] = new Scoped(
            Verdict.Pass, "the press drawn on each outstanding request and on no other, carrying the window's end and the price's multiple only inside a peak window; refused without the page's header and for a stock holding no outstanding request, refused at peak without the confirmation naming the window's end and the multiple, and starting the drain on that one request at the peak price with it and at once off-peak, read back off the route over a constructed store and a clock at each side of a window; and the drain writing the named request alone ahead of an older one, waiting for the window's end without the confirmation", ByReadSurface),
        [CheckReach.Key(LimitsTable, "Queue window")] = new Scoped(
            Verdict.Pass, "a stock asked on the window's first New York day drawn and one asked the day before it behind the link, the link drawing both; the figure read off the document against the constant", ByReadSurface),
        // The 18.4 correction of 2026-11-02, the report page's day limits.
        [CheckReach.Key(LimitsTable, "Report page's day limits")] = new Scoped(
            Verdict.Pass, "DASH's reports worked by hand and the edge at 45 and 46 days, its card a note after the hold, and the proof failing CRH's shape; the filing's limit at 200 and 201 days on the page and in the facts file; each figure read off the document against its constant", ByReadSurface),
        // 19.10, on the operator's rulings of 2026-10-15: the fill step's catalogue and matrix rows and its store.
        [CheckReach.Key(CatalogueTable, "Trade filler")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, the bars, the kept bars, the typical moves and the nine tables of trades it reads and the fills and the run log it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Trade filler")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Trade fills")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a tab a rule beneath the card's header naming the live rule or the provisional rule first and then each registered variant by the number of its first registration and the settings it differs on in short words written by code from the register's parameters through one table of short words an evaluator")] = new Scoped(
            Verdict.Pass, "the tabs read back off the rendered card over a constructed store, the live rule's first and each variant's words worked by hand from its registration, every registered variant of the S&P 500's families differing from its live rule on a chip, and each kind of rule's short words worked by hand against its settings", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the chosen rule's settings as chips with its sentence a click away")] = new Scoped(
            Verdict.Pass, "each kind of rule's chips worked by hand from its stored settings, the eight kinds among them, and the chips and the sentence beneath them read off the rendered card", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a chosen variant's differing chips marked")] = new Scoped(
            Verdict.Pass, "a chosen variant's chips read off the rendered card with the ones it differs on marked and no other, and the live rule's none marked", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, one line naming the stocks it shares with the live rule tonight and those it adds and drops, the stocks it qualified against the live rule's qualifying stocks on the S&P 500 and its picks against the live rule's picks on the S&P 400 and 600 and for the dip")] = new Scoped(
            Verdict.Pass, "the stocks a chosen variant shares, adds and drops worked by hand over a constructed night and read off the rendered card's line, its qualifying stocks where the night kept its answers and its picks where it kept none", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its own picks with their plans and the family's three numbers in place of the live rule's rows")] = new Scoped(
            Verdict.Pass, "a chosen variant's own picks read off the rendered card with their plans and none of the live rule's rows, and each family's three numbers worked by hand from the ledger's readings the night stored, one stored as none drawn so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the funnel drawn as one bar a gate as long as the share of the members reaching it that passed it with how many passed of how many reached it beside it and the gate that stopped the most of those reaching it marked and named, or a first gate passing no member marked so")] = new Scoped(
            Verdict.Pass, "each bar's length and its words worked by hand and read back off cards the rule cards' stage drew over a constructed night whose first gate drawn stops all but one and over one whose market check closed over the seventeen members it read, and off cards over a closed market check with and without the count of the members read; the largest drop picked by hand over constructed funnels, the earlier gate taking a tie and none where no gate stops one, read off the rendered card marked and named, and a first gate passing none marked so with no line saying no gate stopped a member", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, behind an expander naming the count forming")] = new Scoped(
            Verdict.Pass, "the forming rows read off the rendered breakout card inside the expander whose summary names the count forming and the rows drawn", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the choice kept in the link under the family's own key by a handler merging the key into the query the link holds")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the live rule drawn where the link names none or names a rule that does not stand")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a variant chosen redraws the card from that rule's rows under the band saying it is scored in the background and not the live rule and its picks are not tonight's list")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its words written by code from its parameters with the clauses the live rule's words lack marked")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the chosen rule's funnel with each gate and how many members passed it and every gate before, or that the night did not evaluate the rule")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the stretch line saying how many nights the rule has listed nothing for against the mark its own past empty nights set and flagged past it, or how far the floors are from being met while no mark is drawn")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, under a breakout card the breakouts forming with the count forming and the rows drawn and the nearest misses first")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, each forming member with the price it would have to close above and the volume the rule would need against tonight's")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its ranges' ratio and the gates it still fails and its next report where one falls within the window")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a line where the market check closed the rule's list")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the closing line that the rule reads its other gates that night as on any other and lists five at most")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, on the S&P 400 or 600 where no variant stands before a freeze the provisional rule alone with the line that no variant is registered before its freeze")] = new Scoped(
            Verdict.Pass, "read back off the rendered card over a constructed store with a variant chosen in the link and by default, and on the S&P 400 with no variant registered", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, on the S&P 400 or 600 a variant reading no market check listed after the provisional rule by its registration's words, which end on the market check off")] = new Scoped(
            Verdict.Pass, "read back off the rendered S&P 400 card over a constructed store with the variant reading no market check registered, listed after the provisional rule with no line that none is registered, and chosen in the link with the clause naming the check off marked", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, no live rule gone longer without a pick than its own past empty nights say it does, and where one has its family named with its stretch against its mark")] = new Scoped(
            Verdict.Pass, "the live breakout rule past its mark named with its stretch and mark on the checklist, read back off the rendered page", ByReadSurface),
        [CheckReach.Key("15.10 Run", "Anything to worry about, the newest monthly run having held every step it ran, and where it stopped its month and step named with why")] = new Scoped(
            Verdict.Pass, "held, failed with the month, the step and why, and not read, each worked over constructed steps, and a newest try that kept its history named with its counts on the checklist, read back off the rendered page", ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Taken follower")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, heavyweight holdings, decision cards and taken trades it reads and the taken trades and records it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership with its column split and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Taken follower")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Dividend calendar sessions")] = new Scoped(
            Verdict.Pass,
            "the 21 sessions after 2026-10-06 worked by hand, 10-07 to 11-04, and the requests counted at 21 over 50 members and over 500; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Operator's record minimum")] = new Scoped(
            Verdict.Pass,
            "the record worked by hand with nineteen ended drawing no average and with twenty its mean; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Card hold with no cap")] = new Scoped(
            Verdict.Pass,
            "the hold's end worked by hand at three, twenty-one and sixty-three sessions, and a hold with no cap read at twenty-one; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Dividend step")] = new Scoped(
            Verdict.Pass,
            "a rise of 0.00020004 read as a step and one of 0.00019004 not, a rise of exactly a fifth no step and one of 0.199 a step, gaps of 77, 105 and 77 days read as four a year and a median of 28 as twelve, worked by hand; the figures read off the document against the constants",
            ByExpectations),

        // 18.1, the quote job, its two stores, the day's cap and the interval, its three failures, and the name page's
        // parts, the range bar and the Run page's quote runs.
        [CheckReach.Key(CatalogueTable, "Quote job")] = new Scoped(
            Verdict.Pass,
            "the class declares the live quotes it reads and inserts, the levels and indicators it reads, the run log it writes and the quote feed it asks, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Quote job")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Quote requests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Live quotes")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Live quotes a day")] = new Scoped(
            Verdict.Pass,
            "a session holding 499 quotes asks once more and one holding 500 asks nothing and says the cap was reached, over a constructed store; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Quote interval")] = new Scoped(
            Verdict.Pass,
            "a press four minutes and fifty-nine seconds after the name's newest ask writes and starts nothing and one five minutes after it writes and starts the job; the figure read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A quote asked outside the regular session")] = new Scoped(
            Verdict.Pass,
            "a job started at the session's close asks the provider nothing and stores nothing, its run saying the session was closed, and the session is worked by hand from the closures table with its early closes",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The day's quotes reach their cap")] = new Scoped(
            Verdict.Pass,
            "a session at the cap asks the provider nothing and stores nothing, its run saying the cap was reached",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The provider answers a quote with no price, or does not answer")] = new Scoped(
            Verdict.Pass,
            "an answer holding no price and a provider that does not answer each store nothing, one request each, the runs saying no price and the request failed with why",
            ByExpectations),
        [CheckReach.Key("15.5 The mark vocabulary", "Range bar")] = new Scoped(
            Verdict.Pass,
            "over a full input the dot sits at the price's place between the year's low and high worked by hand, past the high it is held at the line's end, and over an input with no year stored the tile draws no bar and says so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Masthead")] = new Scoped(
            Verdict.Pass,
            "in the session the delayed quote is drawn marked live with its own time in New York, its signed change in the rise hue and the previous close, and after the close, on a Saturday and on a page for an earlier night the last stored close with its session; the exported file carries no address to ask at and from 18.4 draws the quote it was exported at, marked as the price at the export and not live",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The quote while the page is open")] = new Scoped(
            Verdict.Pass,
            "the page carries the route and the session's edges inside the session alone, a press without the header or outside the session is refused with nothing written and nothing started, and the newest quote is read back with the tiles and each band's distance at its price",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Headline, one sentence beneath the masthead carrying no figure but a digit in the company's own name")] = new Scoped(
            Verdict.Pass,
            "every fixture name's headline is one sentence holding no digit outside the company's name, read off the page",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Headline, where none is accepted written by code")] = new Scoped(
            Verdict.Pass,
            "with no headline accepted every fixture name's lead is the one code writes and is marked as code's, read off the page",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Headline, written last from the accepted claims with its claim marks taken off")] = new Scoped(
            Verdict.Pass,
            "the headline the fixture's pass wrote last is drawn as the lead with its claim marks taken off, read back against the store on the page and in the exported file",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Headline, the day it was written beneath it")] = new Scoped(
            Verdict.Pass,
            "beneath the written headline the day the store dates it, on the page and in the exported file",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Tiles")] = new Scoped(
            Verdict.Pass,
            "the four tiles are drawn at the price the masthead draws, marked live at the quote and not at the close, and each tile with nothing stored says so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How the rules read it")] = new Scoped(
            Verdict.Pass,
            "why the name is here, its gates, its swing readings and its member readings are each drawn folded inside the region after the plan at their own addresses, read back off every fixture member's page",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The decision card")] = new Scoped(
            Verdict.Pass,
            "a pick's card is the third region of its page, after the short version, read back off the rendered page",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Reading column")] = new Scoped(
            Verdict.Pass,
            "the stylesheet holds the name page and its file to a column of 1,000 pixels with the chart and the profile scaled to it, read off the rule itself",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Rules by role")] = new Scoped(
            Verdict.Pass,
            "the card and the plan carry the buy role and the risks the caution role with its word, read off the rendered page, and every text colour reads at 4.5 to 1 on its ground with a rise and a fall on the name page's rules alone",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "The quote runs")] = new Scoped(
            Verdict.Pass,
            "a session's quotes against the cap with the median and longest delay and the runs by what each came to, worked by hand, and a session that asked none saying so",
            ByReadSurface),

        // 18.2, the dividend keeper and the Treasury reader, their three stores and the Treasury's step, the report's windows
        // and the dividends history run, its six failures, and the name page's seven regions and nine marks.
        [CheckReach.Key(CatalogueTable, "Dividend keeper")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership it reads, the dividend events it reads and inserts, the run log it writes and the splits and dividends feed it asks, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Dividend keeper")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Treasury reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the Treasury yields it reads and inserts, the run log it writes and the Treasury's feed it asks, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Treasury reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Estimate trends")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Chart checker")] = new Scoped(
            Verdict.Pass,
            "the class declares what it reads and the chart checks it writes and removes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Chart checker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Chart checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Split events")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Ticker joins")] = new Scoped(
            Verdict.Pass,
            "the class declares the ticker joins it reads and inserts and the run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Ticker joins")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Ticker joins")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Session marks")] = new Scoped(
            Verdict.Pass,
            "the class declares the session marks it inserts and the run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Session marks")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Session marks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Dividend waits")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Split name reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the split names and run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Split name reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Split names")] = new Scoped(
            Verdict.Pass,
            "the table's columns are asserted against the schema document",
            ByMigration),
        [CheckReach.Key("15.10 Run", "Names split for the first time")] = new Scoped(
            Verdict.Pass,
            "each name, its drawn words, its stock and its source read back off the list, and none listed where none was",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Background variants waiting for a slot")] = new Scoped(
            Verdict.Pass,
            "read back over a constructed store: a waiting variant's orders ended, those its floor kept out, its result over those it bought and the live rule's over the same orders worked by hand, a registered one saying so, one with nothing ended saying so, and nothing drawn where none was entered",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Splits the share check does not read")] = new Scoped(
            Verdict.Pass,
            "read back off the list over a constructed store: each step and entry with its stock, its date and its cause, a special dividend among them read beside the dividend the night stored, the count by cause above each list, a stock holding no bar on the night not read and a step a table holds listed nowhere",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Entry reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the readings and run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Entry reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Entry readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        // 23.1's data check, its filings read, its store, section 17's four rows, section 18's row and the History page's two.
        [CheckReach.Key(CatalogueTable, "Data checker")] = new Scoped(
            Verdict.Pass,
            "the class declares the pulled history, the joins, the splits, the dividends and the marks it reads and the data checks and run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Data checker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "History end filings")] = new Scoped(
            Verdict.Pass,
            "the class declares the filings archive and no store, and writes no run log",
            ByAccess),
        [CheckReach.Key(MatrixTable, "History end filings")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, every one blank",
            ByAccess),
        [CheckReach.Key(StoresTable, "Data checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The data check's volume")] = new Scoped(
            Verdict.Pass,
            "each kind of a missing session and a candle with no volume worked on both sides of the median, the empty share and the multiple over constructed sessions; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The data check's jumps")] = new Scoped(
            Verdict.Pass,
            "the limit, the count of stocks, the spike's reach and its sessions each worked on both sides, each kind reached in its order and a spike's move back no jump of its own; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The data check's starts to read")] = new Scoped(
            Verdict.Pass,
            "a when-issued start's share and an emergence's gap each worked on both sides over constructed sessions; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "A history's end")] = new Scoped(
            Verdict.Pass,
            "Merrill Lynch's and PepsiCo's filings as captured read against the ends a person derived from them, and constructed removals and reports on both sides of the 30 days and of the earlier of the two; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pulled series the data check cannot read")] = new Scoped(
            Verdict.Pass,
            "a stock holding a price the check cannot read left out and named on the run's row with its session, the other stock read and written",
            ByExpectations),
        [CheckReach.Key("15.25 History", "Counts by class and era")] = new Scoped(
            Verdict.Pass,
            "the counts of a store the check wrote read back off the page by class, kind and era, the run's line above them, and a store it has not run over saying so",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "The picker's scoreboard")] = new Scoped(
            Verdict.Pass,
            "read back off the page over a constructed store: the trades closed against the 300, the winners and what they made per $1 risked worked by hand, and the verdict against random picks read better, worse and not told apart on each side of the band",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "The four accounts' chart")] = new Scoped(
            Verdict.Pass,
            "read back off the page over a constructed store: one line for each of the four accounts with its name and its return, the band shaded, and the line saying a replayed night is drawn apart",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "The AI stock picker's picks tonight")] = new Scoped(
            Verdict.Pass,
            "read back off the page over a constructed store: each card's tags, reason, sector and size with no name, ticker or date, the buy at the next open beside the last close for a pick of a night before the range began and the range in the operator's words for one from 2026-11-24, a pick its range did not buy marked with its side, its stop and take-profit, its hold, and no line stating a price the stock opens at",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Where the AI looked")] = new Scoped(
            Verdict.Pass,
            "the three groups worked by hand over constructed picks of the judge and the rules matched by stock and the session bought, and read back off the page",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Replayed nights")] = new Scoped(
            Verdict.Pass,
            "a replayed night's picks read in a region of their own labelled replayed and never in the live record's figures, over a constructed store holding both",
            ByReadSurface),
        // 24.13, the operator's word of 2026-11-21.
        [CheckReach.Key("15.26 The AI stock picker", "An empty record")] = new Scoped(
            Verdict.Pass,
            "over a constructed store holding the picks of the night of 20 Nov and no open after it, the scoreboard and the four accounts each read the operator's words with the night and its next open, Mon 23 Nov, worked by hand off the exchange's calendar, and no tile or chart; and over a store whose pick opened, the tiles and chart as before and the replayed night labelled",
            ByReadSurface),
        // 24.14, the operator's word of 2026-11-21.
        [CheckReach.Key("15.26 The AI stock picker", "The facts it named")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a card drawn with Home's pick card reading the sentence in quotes, the three facts named in the order named with their values and the comparisons their signs say, and the rest of the sheet folded under its count worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "A pick made before it named its facts")] = new Scoped(
            Verdict.Pass,
            "over a constructed store holding a night under the earlier prompt and one under this, a pick with no facts stored keeping its sentence and its whole sheet under the mark with nothing folded, and the record counting the newer version's picks alone, the earlier closed trade not in it, worked by hand, with the night it counts from",
            ByReadSurface),
        // The 24.14 correction, the operator's word of 2026-11-21.
        [CheckReach.Key("15.26 The AI stock picker", "An earlier version's picks")] = new Scoped(
            Verdict.Pass,
            "over a constructed store holding version 1's two picks of 19 Nov and version 2's one of 23 Nov, version 1's region read back with each card saying what its account did, one bought and sold at 3 risks and one bought and open, its prices from the price paid and its account's summary worked by hand, its line drawn apart beneath the four, the record version 2's alone from its first night, every card drawn under an account that buys it; the same store before version 2 runs reading version 1 as the record with nothing apart; and Home on version 1's night naming its account",
            ByReadSurface),
        // 24.24, the operator's amendment of 2026-11-22.
        [CheckReach.Key("15.26 The AI stock picker", "Within one index")] = new Scoped(
            Verdict.Pass,
            "over a constructed store holding a version from before 24.24 and this version's runs on the S&P 500 and the S&P 600, each index's page read back naming its index and drawing its own night's picks alone, the same plan on every member read over the S&P 500's four alone and worked by hand, and the earlier version drawn apart on both",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "The night's marks")] = new Scoped(
            Verdict.Pass,
            "the same store's two pages read back with Tonight's line of 5 marked and the best quarter of 2, and of 1 marked and 1, each worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "A fixed 5")] = new Scoped(
            Verdict.Pass,
            "the same store's pages read back drawing nothing of the account while every pick its version ranked stays stored, the one past the best quarter among them; an address of its trades opening the picker's own; no state of its among the orders; and its end worked by hand, a trade sold at the open it closed on, a waiting pick cancelled there, one ended before it untouched and a later pick buying nothing",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "A pick past the cash")] = new Scoped(
            Verdict.Pass,
            "over a constructed account of $10,000, the second pick's 60 shares worked by hand above the cash the first left, its card read back not bought for want of cash and its result counted in the record's two closed trades and its $1.50 per $1 risked",
            ByReadSurface),
        // The picker's page from its approved mockup.
        [CheckReach.Key("15.26 The AI stock picker", "Its three accounts")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of three indices, each index's page read back with the three tiles in the selector's order and the index read alone marked showing, the S&P 500's and the S&P 600's one open and none closed with two picked tonight and the S&P 400's, which ran and marked none, holding no trade yet, each worked by hand; and from the 24.25 correction a store where only the earlier version picked reading every tile not started with the night its first picks come from, and one where each index's version picked counting only its own, the same as Tonight's heading",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "The earlier version's picks across all three indices")] = new Scoped(
            Verdict.Pass,
            "over a constructed store where only the earlier version picked and one where each index's version picked too, the earlier version's picks read back once under the tiles on every index's page and in no index's tonight, each card naming the S&P 500, 600 or 400 its stock belongs to and its own account; and from the correction of 2026-11-23 its picks read back in the region of 20 Nov alone, on 23 Nov one line under the tiles counting its 3 trades still open with its link to 20 Nov, no line once all its trades are sold, and its record read back in the scoreboard and its account beneath the four accounts",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "One night at a time")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of 20 Nov's earlier version and 23 Nov's three index versions, each index's page read back on its newest night and on 20 Nov with the night picker's date and its arrows to the other night, each tile on 20 Nov read as it stood then, not started; and the count line over 132 stored marks reading that a quarter would be 33 and what it picked under its limit of 5, its words over 132, 20 and 21 marks worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Tonight's picks one at a time")] = new Scoped(
            Verdict.Pass,
            "the same store's S&P 500 page read back with a chip for each pick in rank order and the second marked past the cash, each pick's place and its arrows round from the last to the first, its radio inputs choosing one card at a time, and each card's two tabs with the plan as one ladder; and the S&P 400's page drawing no carousel",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Where each fact stands")] = new Scoped(
            Verdict.Pass,
            "each named fact's bar read back filling the tenth worked by hand among its own index's members alone, 9 and 4 of the S&P 500's four and 9 and 5 of the S&P 600's five where read among both the first of these would be 5, a fact shown none of and a word drawing no bar, and everything else folded under its count and grouped in the groups' order with every field of the sheet in one group",
            ByReadSurface),
        [CheckReach.Key("15.26 The AI stock picker", "Its own rules")] = new Scoped(
            Verdict.Pass,
            "each of the three indices' pages read back with its own rules' region naming the index and reading that it has no rule of its own yet",
            ByReadSurface),
        // 24.17, the operator's answers of 2026-11-21.
        [CheckReach.Key("15.27 The case for promotion", "Every running revision against its variants")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the page read back with each index's table of running revisions under its heading and held to the Improvement loop's word check; and over constructed records a revision's best variant short of its count read as not yet with its trades against the 50",
            ByReadSurface),
        [CheckReach.Key("15.27 The case for promotion", "A case")] = new Scoped(
            Verdict.Pass,
            "a constructed case read through its renderer with the operator's title, both records over the same nights and over the long history, each condition met with its count, the picks a night and those shared, the counted part above code's words, the picks kept and left out tonight, the line on the revision it becomes, and code's words for and against holding no digit; and while every change of a strategy is refused why said once on the first case and beside each Promote that it is refused, and neither said while a change is taken",
            ByReadSurface),
        [CheckReach.Key("15.27 The case for promotion", "No case")] = new Scoped(
            Verdict.Pass,
            "constructed records with no variant meeting the rule read back saying so and naming the nearest miss with its setup, index, revision, change, count and lead over the same nights",
            ByReadSurface),
        // The AI judge's weekly review of the picker.
        [CheckReach.Key("15.29 The AI judge's review", "The newest week")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the page for the index read back with its newest week first and open, its tiles, a version failing live before its first part, the judge's sentence, each leaning with its tenths and whether it counts, each named fact and rule version, and each ask with its reason and the Sunday it enters or the rule that answered it",
            ByReadSurface),
        [CheckReach.Key("15.29 The AI judge's review", "Earlier weeks")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an earlier week drawn after the newest under its own fold, its not-asked line and its leaning's weeks held",
            ByReadSurface),
        [CheckReach.Key("15.29 The AI judge's review", "No review yet")] = new Scoped(
            Verdict.Pass,
            "over a constructed store an index no review holds read back with the card saying none is written yet",
            ByReadSurface),
        // Reached today, Home's line and Paper trading's mark.
        [CheckReach.Key("15.28 Reached today", "The day shown")] = new Scoped(
            Verdict.Pass,
            "a constructed Wednesday read back as today before its night, under its own name after it and the next morning before the first check, and leaving the current page at the next day's first check; a constructed Friday kept through Saturday, Sunday and Monday before its first check; an earlier day opened through the picker as its checks saw it, each day at its own address with the index's word kept and the index menu keeping the day; the copy's picker the current day and the 20 trading days before it, kept by the copy; and the page laid out in each state in both windows and both palettes",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Recorded")] = new Scoped(
            Verdict.Pass,
            "the night's own order changes over a constructed day read back as each row's column: a buy bought at its price linking to Paper trading's last five trading days, a take-profit read reached and not sold saying so in plain words, a trade under its stop at the check still open above it, and an order not bought by the night's reason; the line in place of the last check's naming the next check; and none drawn before the night",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "The checks")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the page read back with the last check, the next and the orders and trades the newest check read; and from the 24.53 correction the line under its heading that a check sees the day so far and the line under its groups saying what each of the two prices is",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Reached its buy price")] = new Scoped(
            Verdict.Pass,
            "a constructed order's low under its buy price read back in its group with its night, rule, price, low, check and link to its plan; and from the 24.53 correction what an order placed before the open paid worked by hand for an order at a price opening over and under it and a ranged buy opening over and inside its range, the price at the check and the check that saw it",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Opened outside its range")] = new Scoped(
            Verdict.Pass,
            "a constructed ranged buy opening under its floor with its low under its ceiling read back in its own group with its open, its range and no trade, stored not reached and never among the buys reached",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Reached its take-profit")] = new Scoped(
            Verdict.Pass,
            "a constructed trade's high over its take-profit read back in its group with the day bought, its rule, its high, the check and a link to the trade; and from the 24.53 correction what a sell order placed before the open paid worked by hand for an open over and under it, with the price at the check",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Below its stop now")] = new Scoped(
            Verdict.Pass,
            "a constructed trade's last price under its stop read back below with the words that it sells only on a close below, its row stored below and never reached, and no message sent for it; and from the 24.53 correction what a stop order placed before the open would have paid worked by hand for an open over and under it, with the price at the check",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Not reached yet")] = new Scoped(
            Verdict.Pass,
            "a constructed order away from its price read back in the group closed until clicked",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "The lights")] = new Scoped(
            Verdict.Pass,
            "each group and row read back opening on its light, the amber on the group below its stop, the page laid out in both windows and both palettes",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "With nothing to show")] = new Scoped(
            Verdict.Pass,
            "the page read back with nothing reached, on a constructed holiday with no check stored naming the next check, a day no check read reading so and a day before the first check reading when they began",
            ByReadSurface),
        [CheckReach.Key("15.28 Reached today", "Its refresh")] = new Scoped(
            Verdict.Pass,
            "the shell's script and the copy's read back asking for the page every five minutes, and the copy's route for the page read to its server route; and the copy holding each day its picker offers at its own address",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "Reached today's line")] = new Scoped(
            Verdict.Pass,
            "the line read back counting the stocks a constructed check saw reach their price, and drawing nothing once the night has written the day",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "A buy not in the order changes")] = new Scoped(
            Verdict.Pass,
            "a buy told by a new order written before its open read as told, one written after it, of another stock or index, or none, read as not, a buy listed before the first night owed never marked, and the mark read back on a constructed trade",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A press on a case for promotion")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a press of Promote, of Keep and of Undo on 15 Nov 2026 and on three later days refused saying why, and on the day before it a Promote whose case stands at no run and an Undo of no promotion refused by name, the register, the decisions and the answers read unchanged after each",
            ByReadSurface),
        // The read before a buy on the pages: the orders it holds, on Reached today and on Orders, and both accounts of a strategy.
        [CheckReach.Key("15.28 Reached today", "Held back by the news")] = new Scoped(
            Verdict.Pass,
            "over a constructed day whose morning's read held 11 of the strategies' 21 orders on the three indexes, those at their price read back in a group of their own with their line and no buy, counted among the stocks that reached their price, and the clear ones where their prices put them with theirs; once the night has written the day each held one not bought and still waiting; and before the first morning a read stops a buy neither the group nor a line drawn",
            ByExpectations),
        [CheckReach.Key("15.21 Paper trading", "Orders the news holds back")] = new Scoped(
            Verdict.Pass,
            "over a constructed night and two mornings each order the read held read back in a list of its own with its line and in no other, those clear again the morning after apart with their size and price, the strip and the copied lists cancelling the one and placing the other, and every other order's line read against the one the read printed; none said only once every order is answered, and neither list on the picker's tab",
            ByExpectations),
        [CheckReach.Key("15.21 Paper trading", "With and without the news check")] = new Scoped(
            Verdict.Pass,
            "over a constructed store whose every order the news stopped the card on all 21 strategies' pages read back with both accounts, each buy stopped with what it came to without the check and the net in dollars, worked by hand and added up; and over trades worked by hand the buys the freed money made, those there was no money for, the same stocks bought in another size and the picks lost while a stock was locked out, with the sentence where those made more; before the first morning the card saying none was read yet",
            ByExpectations),
        // One lot of cash taking the orders of all six strategies on an index, from its card on Accounts to its own page.
        [CheckReach.Key("15.21 Paper trading", "The shared account's card")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the card read back with what the account made and what the fund did, its cash and the 5 orders it passed over, the figures it carries equal to its page's; the row of the running revisions together still the seven accounts' own $700,000 and 17 open trades with the account beside them; no other page of the index naming it; the S&P 500's card its one line; and a card saying another figure than the page found by the sweep",
            ByExpectations),
        [CheckReach.Key("15.21 Paper trading", "The shared account")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of 21 orders and three days every figure worked by hand to the cent and read back off the page: 16 orders waiting on the night it opens; 11 bought with the biggest six-month riser first, four short of cash and one held already; then a sale at the open and a dividend paying for a buy that same open ahead of an order that reached its price later in the day; each trade's line, each order passed over and each waiting with its own words; an order the morning's news holds bought neither here nor in its strategy's own account; a replaced setting's trades kept and sold; each reason a trade can sell for; each of fourteen figures changed by hand found by the sweep; and a stock's page over the same store giving the account a tab as it waits for the stock, holds it and has sold it, with its own shares and money, none for an order it passed over, each line of its page opening that tab, and the sweep saying where the tab leaves its plan out",
            ByExpectations),
        // A version its strategy no longer runs, on the one page that draws it once it is picked.
        [CheckReach.Key("15.21 Paper trading", "An older version")] = new Scoped(
            Verdict.Pass,
            "over a constructed store whose Strong earnings had been replaced on two indexes the page as it opens read back with three choices and no version named; the version picked with its dates, what its $100,000 became worked by hand to the dollar, its fund over the same days, what took its place in plain words with no decision named, its settings in the past tense and its one trade, whose result comes to its own; the page's index the bar's own from either choice; and the sweep finding a planted older version on another page, in a count, and a result its trades do not come to; and over every version ever registered a plain line for what each one changed, every figure in it one that version ran by",
            ByExpectations),
        // Every rule and every test of one, each told as what the rule does and what the test does instead.
        [CheckReach.Key("15.21 Paper trading", "Everything running")] = new Scoped(
            Verdict.Pass,
            "over a constructed store with a test registered beside Strong earnings on one index and another waiting for a place the page read back on each index and for each choice, its totals, its lists, its boxes and its rows what the store holds, the test told beside the version that strategy runs and gone from the page once it is stopped; over every setting of every strategy moved one at a time each side said in words, no two tests of a strategy named alike, and each figure said of a rule put wrong found; and each total, choice and row of the page put wrong found by the sweep",
            ByExpectations),
        // The report's first part: why each paper trade of the settings running now that lost money did.
        [CheckReach.Key("15.21 Paper trading", "Why the paper trades lost money")] = new Scoped(
            Verdict.Pass,
            "over 13 constructed trades, one of each cause and three that stand up or are open, every count, sum and fund worked by hand and read back off the page, each size and each strategy apart, and the three ideas with their trades and the others; a trade moved to another cause, left out or changed in money each found by the sweep; over a constructed store the page's trades read against the running settings' own on Closed trades and Accounts, a replaced setting's trade on neither its rows nor its sums; and with no trade or no night the line saying so and no table",
            ByExpectations),
        // 24.15, the operator's word of 2026-11-21.
        [CheckReach.Key("15.24 Home", "A past night's picks")] = new Scoped(
            Verdict.Pass,
            "over a constructed store holding the S&P 400's night of 2 Oct and a night after it, Home for 2 Oct read back with its banner and its way back, the night picker on the night drawn, the order still waiting as it stood that night and none of the notes of the night after, and the judge's line naming that night's one pick; and tonight's Home with no banner and no line, and on the store as it stood before the later night as before",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "How a plan tends to end")] = new Scoped(
            Verdict.Pass,
            "Home's idea card read back with each stop and take-profit price's distance from the buy in percent and typical moves and the block of 10 trades under its plan, and without it where no odds are stored; the random odds of a one-day plan worked as the normal curve's tails and of a two-day plan against the integral worked apart; a past case walked under the card's plan by hand; the 250 nearest tallied by hand; fewer than 30 reading its line; and how long a move takes worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "What has happened since")] = new Scoped(
            Verdict.Pass,
            "each line worked by hand over a constructed trade open, sold at its take-profit and under its stop from the price it paid, sold between them, never filled and still waiting; and over a constructed store a past night's card reading its fill on the night after and its return to the newest close",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "The AI stock picker's line")] = new Scoped(
            Verdict.Pass,
            "read back off Home over a constructed store: tonight's count of the judge's picks, its record per $1 risked beside random picks' and the link to its page",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "To read against the filings")] = new Scoped(
            Verdict.Pass,
            "an unexplained jump listed with its words and its chart's link, and a fold counting none",
            ByReadSurface),
        // 23.2's verdict across the three indices, its two stores, section 17's row, section 18's row and the three page rows.
        [CheckReach.Key(CatalogueTable, "Pooled test")] = new Scoped(
            Verdict.Pass,
            "the class declares the rule tests, their units and the register it reads and the pooled verdicts and run log it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Pooled test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Rule test units")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Pooled verdicts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The verdict across the indices")] = new Scoped(
            Verdict.Pass,
            "three constructed indices' blocks summed and flipped by one sign vector worked by hand, two kinds read together by the step-down, the count screen on both sides of 300 trades summed, every year its trades cover counted by hand over constructed histories starting in 2008, in 2015 and in 2022, and the passes a year worked from the bar and a count of families; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The per-rule tests summed across the indices do not line up")] = new Scoped(
            Verdict.Pass,
            "two constructed tests placing one session at different counts refused with both named and nothing written, an index whose test kept no units named and the others summed, and a month holding no test writing nothing",
            ByExpectations),
        [CheckReach.Key(LoopPage, "All three indexes together")] = new Scoped(
            Verdict.Pass,
            "each family's verdict across the indexes read back off the rendered summary from a constructed pooled run, passed or not with its p, its years better, its trades and the indexes, the index that carried a pass, and a family no run summed saying so",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "The passes luck alone would bring")] = new Scoped(
            Verdict.Pass,
            "the line read back beneath what a change must pass with the passes a year and the years a pass worked from the bar and the setups the run read, and no line where the month holds no pooled run",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "An account's verdict across the indexes")] = new Scoped(
            Verdict.Pass,
            "the head's verdict across the indexes read back off the rendered scorecard beneath its halves with its years better, its trades, the index that carried it, the line on each index's own verdict and the passes luck alone would bring, a variant's same change beside its verdict, and a family no run summed saying so",
            ByReadSurface),
        // 23.3's long history: its three components, three stores, section 17's four rows, section 18's row and the History page's.
        [CheckReach.Key(CatalogueTable, "Long schedule filings")] = new Scoped(
            Verdict.Pass,
            "the class declares the filings archive and no store, and writes no run log",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long schedule filings")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, every one blank",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Long day files")] = new Scoped(
            Verdict.Pass,
            "the class declares the bulk and historical price feeds and no store, and writes no run log",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long day files")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, every one blank",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Long members")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership and the pulled holdings it reads, the long snapshots, holdings and spans it writes and removes, the run log it appends to, and the filings archive and historical price feed it asks",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long members")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long snapshots")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long holdings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long spans")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The long history's stop")] = new Scoped(
            Verdict.Pass,
            "constructed quarter ends on both sides of the stop on the holdings and on the value, the lower coverage label's years, and a fall by half named and one named by no one; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long history's hand check")] = new Scoped(
            Verdict.Pass,
            "a match by hand standing within half a cent and refused a cent away, a refusal removing its code at every quarter end, and every hand match and refusal naming what was read; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long history's keys")] = new Scoped(
            Verdict.Pass,
            "each key worked by hand over constructed schedules and closes, a single quarter end's price match refused, the price key giving way to a match by name beside it and a code failing the fund's values refused; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long history's left-out kinds")] = new Scoped(
            Verdict.Pass,
            "each kind worked by hand from constructed filings on both sides of the window and the fifteen months, and a year's shares by kind worked from constructed schedules; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The long history's matching under its stop")] = new Scoped(
            Verdict.Pass,
            "a constructed quarter end under the stop and a fall named by no one each returned as a stop with what was found, and a named fall stopping nothing",
            ByExpectations),
        // 23.4's long prices: its component, six stores, section 17's row, section 18's two rows and the History page's.
        [CheckReach.Key(CatalogueTable, "Long price pull")] = new Scoped(
            Verdict.Pass,
            "the class declares the long snapshots, holdings and spans, the membership, the pulled bars and companies, the bars and the run log it reads, the six long tables it writes and removes, the run log it appends to, and the historical price, splits and dividends, earnings calendar, company financials and filings archive feeds it asks",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long price pull")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long bars")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long market bars")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long prints")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long splits")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long dividends")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long filings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The long history's prices")] = new Scoped(
            Verdict.Pass,
            "the statement before the first request and the stop before any request worked over a constructed feed, the span's floor on both sides and a quarter end under it writing nothing, and the S&P 500's count on both sides of its margin with two codes of one series counted once; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A code the provider prices by nothing")] = new Scoped(
            Verdict.Pass,
            "a constructed code answered with no session listed with its names and written nowhere, the run going on",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A filer whose names are not the company's")] = new Scoped(
            Verdict.Pass,
            "a constructed filer filing under another company's names refused and listed, its filings not kept, and the name key read on both sides",
            ByExpectations),
        [CheckReach.Key("15.25 History", "Prices back to 2004")] = new Scoped(
            Verdict.Pass,
            "the run's counts, the cutover, the lowest coverage and the folds of the codes priced by nothing and the ends no filing settles read back off the page over a constructed store, and a store not written saying so",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "Marks owed")] = new Scoped(
            Verdict.Pass,
            "each unexplained jump and unsettled end read back with its sessions, median volume, filings and proposed mark over a constructed store, and the confirm writing only what was chosen under the page's header, a second word keeping the first",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "History ends the evidence leaves to you")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a mark a stock trades on past whose filer stops while its price carries on is listed as the long reader lists it, one whose filer files on both sides is not; a ruling from a script refused, one the page does not offer refused, one written once and a second keeping the first; and the reader reading the ruled mark through",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "Marks ruled")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a ruling is written once with what the filer and the price said, only for a mark the page lists",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long held none")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a code asked again has its member sessions still without a price written as runs once, a second marking changing nothing, a code holding one refused when asked again, and the lists naming its sessions as held none",
            ByMigration),
        // The 24.19 closing plan's second sources' fill: its component, its three stores and section 17's row.
        [CheckReach.Key(CatalogueTable, "Second source fill")] = new Scoped(
            Verdict.Pass,
            "the class declares the holes asked and the asks it reads, its stores and the run log it writes and the second source feed, each reconciled against the row; over a constructed store a code missing two sessions inside its own prices is asked of Yahoo, then Tiingo, Stooq never asked, kept from Tiingo at twice its prices, every ask written, a second run asking nothing, and without a key Tiingo asked nothing and the hole written open with each source's reason, asked no more unless a run names its code",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Second source fill")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long filled bars")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update is refused, and over a constructed store the two sessions kept at twice Tiingo's prices with its source and ratio, read by the long history's reader so the code holds no session without a price",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long fill holes")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, a delete is refused, and over a constructed store a hole written with the source that filled it, another written open with each source's reason and asked no more",
            ByMigration),
        [CheckReach.Key(StoresTable, "Source asks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, a delete is refused, and over a constructed store each of the four requests written as it was made",
            ByMigration),
        [CheckReach.Key(StoresTable, "Unreliable marks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, a delete is refused, a mark covering its stock and sessions until a later row lifts it, and over a constructed store the widths test's every member dropping a marked stock-session and keeping it once lifted",
            ByMigration),
        [CheckReach.Key(StoresTable, "Price checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, a delete is refused, and over a constructed store the close a difference was settled on written with the source's at the store's scale",
            ByMigration),
        [CheckReach.Key(StoresTable, "Differences settled")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update is refused, and over a constructed store each difference written with its outcome, the corrected one read back for the recheck",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The check's settling")] = new Scoped(
            Verdict.Pass,
            "the sort at 1% on both sides, the audit at the median ratio with a close 2% off apart and one 0.5% off agreeing, a wild close taken back in full and not one kept or taken back by less than half, and a stretch filled and excluded, each worked by hand, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Second sources' fill")] = new Scoped(
            Verdict.Pass,
            "the judge worked by hand at twice the source's prices and on both sides of the closes' band, a volume off its proportion, a source short of a session of the hole or around it and a hole with no side refused; Tiingo's hour, day and month by hand at each limit; and each figure read off the document against its constant",
            ByExpectations),
        // 24.47's order changes, fill check and fill odds: their components, their stores and section 17's rows.
        [CheckReach.Key(CatalogueTable, "Order changes run")] = new Scoped(
            Verdict.Pass,
            "the class declares the picker's tables, the bar store and the checks it reads, the changes and the run log it writes and the phone messages, each reconciled against the row; and the lists of a constructed night worked by hand, each under its heading, none tonight under an empty one",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Order changes run")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Fill check")] = new Scoped(
            Verdict.Pass,
            "the class declares the checks and the run log it writes and the live quotes and phone messages, each reconciled against the row; and over a constructed store a constructed fill listed, every order written with its low, and nothing sent with no topic saved",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fill check")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        // The read before a buy: its component, its stores, section 17's two rows and section 18's one.
        [CheckReach.Key(CatalogueTable, "Order news reader")] = new Scoped(
            Verdict.Pass,
            "the class declares every store and feed the row names and no other, each reconciled against the row; and over a constructed store holding an order of each of the seven strategies on each index, the books' among them, every order is read and answered by hand, the days read starting on the tenth trading day before its pick, with no other row of the store moved, and one message names each order held back, each clear again and how many could not be read",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Order news reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Order news pins")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a pin is written only where a part of it differs from the newest",
            ByMigration),
        [CheckReach.Key(StoresTable, "Order news reads")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store the second morning asks only for the days the first did not read",
            ByMigration),
        [CheckReach.Key(StoresTable, "Order stories")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store another company's story, a listed filing and a copy each stand with what code made of them",
            ByMigration),
        [CheckReach.Key(StoresTable, "Order story answers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and no source but the reader's own names the table",
            ByMigration),
        [CheckReach.Key(StoresTable, "Order news")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and each order's answer is stored with every reason it holds",
            ByMigration),
        [CheckReach.Key(StoresTable, "Order agreements")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store each filing a company's sale is told from is kept once with its words and fetched on no later morning, a stock's with an order and every other member's",
            ByMigration),
        [CheckReach.Key(StoresTable, "Stock deals")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store a row is written the morning a company is first read as being bought out and the morning it no longer is and on none between, what stands on each day worked by hand",
            ByMigration),
        [CheckReach.Key(StoresTable, "Industry stories")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store the stories of the orders' industries stand once each with what code made of them, a copy naming the one it is of, one of no order's industry on no row",
            ByMigration),
        [CheckReach.Key(StoresTable, "Industry story answers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over a constructed store each look at a story stands once with its answer and a check later that day asks none of them again",
            ByMigration),
        // What each strategy's account did where the news held an order back: its component and its store.
        [CheckReach.Key(CatalogueTable, "Account filler")] = new Scoped(
            Verdict.Pass,
            "the class declares every store the row names and no other, each reconciled against the row; and over a constructed store of the seven strategies on each index each held order's account is worked by hand, the account without the check left as it was to the cent",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Account filler")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Account fills")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a night that moves an order on writes one row of it while a night that moves none writes none",
            ByMigration),
        [CheckReach.Key(StoresTable, "Range fills")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and over constructed orders of the six accounts one opened inside its range writes no row and one opened outside it writes one row a night it moves on",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The read before a buy")] = new Scoped(
            Verdict.Pass,
            "the first day read, the tenth and the eleventh trading day after a bad story, results due in five and in six trading days, the sentence a story still opens on, the trading day its company's results are still news and the month that is over, the days a sale's filing is looked for over, a fall of a typical day and one short of it, the morning's hours in winter and summer, a fund's share of a fall, the days an agreement to be bought out stands on its own report and with a deal's paper filed since, and a fund's move over a day and five each worked by hand at its edge, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The news question's trial")] = new Scoped(
            Verdict.Pass,
            "the draw over 301 trades counted by strategy and index, both counts worked by hand over ten constructed trades, a verdict at each side of the one in ten and of the twenty, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Why a paper trade lost money")] = new Scoped(
            Verdict.Pass,
            "a constructed trade told by each cause at its own limit and by the next one step past it, one every cause fits told by each in turn as the one before is taken away, a reshuffle in two and in four parts worked by hand over four trades, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An order's news, filings or results date that cannot be read before a buy")] = new Scoped(
            Verdict.Pass,
            "over the constructed store the model off, its file changed, no pin written, the provider and the SEC and the calendar not answering, no story returned for any stock, one broken answer, and a read begun late and one cut short each leave the orders they reach not read with why, and the next read asks for what was missing",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Fill odds test")] = new Scoped(
            Verdict.Pass,
            "the class declares the setups, the long setups and the register it reads and the odds and the run log it writes, each reconciled against the row; and a constructed order's nights tallied by hand",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fill odds test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        // The picks proof keeper, its store, its banner and the Run page's list.
        [CheckReach.Key(CatalogueTable, "Picks proof keeper")] = new Scoped(
            Verdict.Pass,
            "the class declares the listings and the picks proofs it reads, the picks proofs and the run log it writes and phone messages, each reconciled against the row; over a constructed store a failing proof kept as its row with one message sent, a passing one after it with none, and a night with no result kept as not run; and the account audit over constructed accounts naming each rule planted once with its day, none before a rule began, and the proof failing on a breach its kept list did not hold and not on one it did",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Picks proof keeper")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Picks proofs")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store a failing proof, a passing one and a night with no result each kept as its row",
            ByMigration),
        [CheckReach.Key(StoresTable, "Picker draws")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and over a constructed store a night's draw stored once with its seed and how many members it was drawn from, and read back the same",
            ByMigration),
        [CheckReach.Key("15.10 Run", "Pages against the night's records")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the proof's row read back needing a look after a failing proof with the night's every stock beneath it and the list newest night first with each result, needing none after a passing one, and saying the check did not run after a night with no result",
            ByReadSurface),
        // From 24.56 the site sweep keeper, its store and the Run page's list.
        [CheckReach.Key(CatalogueTable, "Site sweep keeper")] = new Scoped(
            Verdict.Pass,
            "the class declares the listings and the site sweeps it reads, the site sweeps and the run log it writes and phone messages, each reconciled against the row; over a constructed night the worker's verb runs the read surface's sweep and keeps it clean, and a sweep that found something kept as its row with one message sent, a clean one after it with none, and a night with no result kept as not run",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Site sweep keeper")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Site sweeps")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store a sweep that found something, a clean one and a night with no result each kept as its row",
            ByMigration),
        [CheckReach.Key("15.15 Queue", "The off-peak run")] = new Scoped(
            Verdict.Pass,
            "over runs kept under a temporary data root by the run's own log, worked by hand: the panel's sentence, steps, lines and times read back with none kept, with one on its third step, with one waiting for the cheap price, with one ended and with one that died; the press drawn off-peak and refused without the page's header, beside a run going, beside a night and inside a peak window, starting the worker's verb once from the build beside the surface otherwise; the night's requests stated by the run going until it reaches its reports; and the verb's steps run in their stated order, one that stops leaving the rest to run and a second run starting nothing",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "What a run overnight did not do")] = new Scoped(
            Verdict.Pass,
            "over requests, runs and copies placed by hand about their stated times: a report no run wrote said two hours after the first run due since it was asked for, with each reason the run's own log gives, and gone while one is being written or once it is taken out; a report a run could not write said for a day with its reason and not after it was asked for again; a copy two hours past its own run said with each reason and gone once one is made; each scheduled task off, gone or not started said in its own row; and each read back as a row of the Run page's list needing a look and on no other page, a kept drawing of it standing no longer than the hour a row begins",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Every page swept")] = new Scoped(
            Verdict.Pass,
            "over a constructed store each sweep's row read back needing a look while its findings stand and the list newest night first with its pages, checks and findings and the newest's every finding a group a kind with its heading, its count on each index and what it means beneath the line saying whether a change has merged since, worked over the two builds by hand, and the row needing none after a clean sweep",
            ByReadSurface),
        // The bar on every page, with the machine's warnings on the Run page's list alone.
        [CheckReach.Key("15.10 Run", "A task the operator paused")] = new Scoped(
            Verdict.Pass,
            "over a machine's scheduler worked by hand a task pressed as paused read back in its row with the day it was found off, or the day of the press where no reading had found it, the row needing no look and the light counting one fewer, the copy of the store that task did not make needing none either, and both needing one again once a reading finds the task on and it misses its run; and the press refused without the page's header and for a name the system needs no task of, marking nothing",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "The index menu")] = new Scoped(
            Verdict.Pass,
            "in a browser over the shell as it is served: the menu on a page reading an index showing that index and each choice's size and members, a choice opening that page on it; on a page reading none the choice kept and the page left where it stood; and on a stock's page the stock's own index with a choice opening Home; the sweep finding a planted page that tells the menu another index than it reads",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "The search")] = new Scoped(
            Verdict.Pass,
            "in a browser over a constructed index worked by hand: nothing drawn before typing, the exact ticker first, then each kind of match in its order with A to Z within each, at most eight, the arrow keys and Enter opening the one marked, a ticker typed without its mark found, and the one line where nothing matches; and on the Watch list the one chosen added",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "The status light")] = new Scoped(
            Verdict.Pass,
            "over a constructed store and a machine's scheduler worked by hand the light's answer read back equal to the rows of the Run page's list needing a look with a task paused, one failed and one switched on again; its words in a browser for none, one and several; and the sweep finding a planted light that counts otherwise",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "A page whose own figures may be wrong")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the one line read back at the top of each page a failing proof, a standing sweep's finding and a night's unstored order changes name and on no other page, its link opening that check's row, gone once each passes, and never on Run or the read-only copy",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "A newer version running")] = new Scoped(
            Verdict.Pass,
            "every answer of the surface over a constructed store read back naming the build the shell's hidden line holds; in a browser over the shell as it is served, no line where every answer names the tab's own build or none, the one line where an answer names another, and the shell asked again only once its reload is pressed; and the read-only copy's shell holding neither the line nor the header's name",
            ByReadSurface),
        [CheckReach.Key("15.30 The bar", "On the read-only copy")] = new Scoped(
            Verdict.Pass,
            "the copy's shell read back holding the index menu and the search with its own list of the stocks whose pages it holds, and no light; the copy's own check passing it and refusing one planted with a light's address",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "The bar's search and light")] = new Scoped(
            Verdict.Pass,
            "the search typed into over a constructed index of more matches than it shows drawing eight, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A page's headings")] = new Scoped(
            Verdict.Pass,
            "a column heading and a page heading one character past their limits each found by the sweep on the page it was planted on and one at each limit passing, a heading's meaning and one a filer wrote counted for nothing, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A table's repeated rows")] = new Scoped(
            Verdict.Pass,
            "five rows reading alike planted in a page's table found by the sweep on the page it was planted on, four passing, the same five inside a group passing, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A chart's mark in black")] = new Scoped(
            Verdict.Pass,
            "a shape planted in a page's answer found by the sweep on the page it was planted on and none on a night's other pages, and the stock page's charts filled in both palettes under the stylesheet and each found unfilled with its rule reaching the old page alone",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A page's repeated sentences")] = new Scoped(
            Verdict.Pass,
            "a sentence planted three times in a page's answer found by the sweep on the page it was planted on and two of it passing, each explanation the list names said whole once at its list's top and pointed at from each card one by one, the sentence the hard rule asks standing on every card, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A page as it opens")] = new Scoped(
            Verdict.Pass,
            "a page one byte and one word past its limits found and one at each passing, a page past its size planted in what the surface answers found by the sweep on the page it was planted on, every part left out of a page put back making the page as it was drawn whole, a wrong count planted inside one and one that does not open each found by the sweep, a stock's 21st story and Marking's 26th session each left out, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A trade's per cent of cost")] = new Scoped(
            Verdict.Pass,
            "a per cent planted a fifth of a point off its money and a money planted a dollar off its per cent on Closed trades each found on that page and against the trade's replay, every page of a constructed night drawing each trade's money one way with each rule's and each picker account's replay matching its row, a per cent at the half passing either way and one past it found, a trade whose money and cost to the cent stand on the half passing at either tenth and one a cent more or less found at the further one, and each figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A figure with no dollar sign")] = new Scoped(
            Verdict.Pass,
            "a price in a sentence the lists do not know planted in a page's answer beside the same price with its sign and found by the sweep on the page it was planted on, one the page draws with no sign everywhere passing, one of 10.00 found and one of 9.99 passing, each reading passing, and the figure read off the document against its constant",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The bar's light gets no answer")] = new Scoped(
            Verdict.Pass,
            "in a browser over the shell with the light's route answering an error and then nothing that can be read, the light reading Not read with no count and still opening the Run page's list, the count it stood at before gone",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The search's list of stocks is not read")] = new Scoped(
            Verdict.Pass,
            "in a browser over the shell with the list's route answering an error, a ticker typed drawing no result and Enter opening that ticker's page",
            ByReadSurface),
        // From 24.57 Paper trading as four pages.
        [CheckReach.Key("15.21 Paper trading", "Four pages and their addresses")] = new Scoped(
            Verdict.Pass,
            "over a constructed store every section the one page drew read back on one of the four pages and on no other, each under its own name; each old address moved to the page holding what it named, by the server and by the shell's script; the menu holding the four; and no page drawing an index chip",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "A rule's card on Accounts")] = new Scoped(
            Verdict.Pass,
            "a card counting a trade an earlier revision bought and naming it, a rule with no trades since its revision started saying the nights it was read and how many its market check let it buy, counted over constructed rows by hand, and each AI account's card opening its own trades; the statement's rows read back adding up over constructed walks worked by hand, its earlier revisions' row naming the revisions it covers, and a planted row that does not add up drawn red and named by the sweep",
            ByReadSurface),
        // The Run page's board.
        [CheckReach.Key("15.10 Run", "Is everything running")] = new Scoped(
            Verdict.Pass,
            "over a constructed store and a machine's scheduler worked by hand the board read back at the top of the Run page: the rows needing a look first, every card and the night's own page beneath a row and nothing outside the board, the night's task in the night's row, no row open and none opened by an address naming a night, and a page whose own figures may be wrong linking the check's row by its key",
            ByReadSurface),
        // A rule's page drawing the verdict sums' four cards off the newest finished run, each held by the sweep.
        [CheckReach.Key("15.21 Paper trading", "How a rule reached its revision")] = new Scoped(
            Verdict.Pass,
            "over a constructed store and a constructed sums run each revision read back on the rule's page with its reason and where it came from, its result against the other stocks and whether its change altered a trade, the earlier revisions table's cells and links among them, the page before any run saying none is worked out yet, and the sweep finding a planted revision reading that no reason was recorded and a planted result differing from its stored row",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "If you had followed it as an account")] = new Scoped(
            Verdict.Pass,
            "over a constructed sums run the card read back with the long half being rebuilt in each cell, the half from 2019 as its row gives it beside the index's fund, and the live line's weeks and weeks to go adding to the wait; and the sweep finding a planted card missing, a planted figure where the half is being rebuilt, a planted being rebuilt where it was walked, a planted figure differing from its row and a planted live line that does not add up",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Year by year, and in rising and falling markets")] = new Scoped(
            Verdict.Pass,
            "over a constructed sums run the years read back with the year still running marked so far and the complete years better counted by hand, the split by the 200-day average summing to the years, and the sweep finding a planted year row that does not sum to the split or the stored years",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Where its result came from")] = new Scoped(
            Verdict.Pass,
            "over a constructed sums run beta, the result after it, the same-sector line and picking against trading read back as the rows give them, the picks alone in their sector counted apart, and every card of the rule's page over the run and before any run read in the reader's words by the plain-words check",
            ByReadSurface),
        // The picker's chosen account drawing its card off the verdict sums, held by the sweep.
        [CheckReach.Key("15.26 The AI stock picker", "Where each account's result came from")] = new Scoped(
            Verdict.Pass,
            "over a constructed store and a constructed sums run the card read back beneath the statement for the running version, an earlier version keyed by its prompt and the trained partner as their rows give them, the running version's weeks to go and the earlier version's Sharpe ratio and worst fall past the wait, version 1 across all 1,500 stocks saying the sums do not walk it, the page before any run saying none is worked out yet, and the sweep finding a planted figure differing from its row, a planted live line that does not add up and a planted card missing",
            ByReadSurface),
        // The Improvement loop's table beside each passed change's four checks off the verdict sums, held by the sweep.
        [CheckReach.Key(LoopPage, "Beside the four checks")] = new Scoped(
            Verdict.Pass,
            "over a constructed month and a constructed sums run the table read back beneath the four checks of the change put this month with the change's and today's rule's rows as they are stored, a change still being judged whose today's rule is not walked saying why, one holding no line saying so, the page before any run saying none is worked out yet, the rest of the page the same over two runs differing in every figure, and the sweep finding a planted figure differing from its row on either side",
            ByReadSurface),
        // What a change's test left out because the paper accounts would refuse it, and the change whose test did not.
        [CheckReach.Key(LoopPage, "What a test left out")] = new Scoped(
            Verdict.Pass,
            "over a constructed run a change whose test stored 31 and 6 left out drawn with both counts and its approval offered, one whose test stored none drawn as counting such trades and offered its decline alone, and over a constructed search each family's change drawn with its counts and, its counts taken away, as counting such trades",
            ByReadSurface),
        // The Loop page's tabs, its month in one line, its changes placed and its strategies a pill each.
        [CheckReach.Key(LoopPage, "The tabs and the strip")] = new Scoped(
            Verdict.Pass,
            "over a constructed store on each of the three indices the eight tabs read off every page of the loop in their order with the page's own marked and the index and the month kept in each address, the notebook's count held to its rows, the take-profit stage's line and the choice of monthly run with each run's month, and a month tested again reading its newest run with the earlier one named by its day and the old rules it measured and opened with its own changes, a month tested once saying nothing of it",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "The month in one line")] = new Scoped(
            Verdict.Pass,
            "over a constructed month the five steps of the funnel counted by hand, each strategy's row with its revision and since when, its searches and those that found nothing, its nearest change with its stored chance placed on the scale by hand and the bar's mark, its lead, its four checks met or missed and its nearest change of each run, a test of an earlier revision named in red, and a figure planted on the page found by the sweep",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "Every change placed")] = new Scoped(
            Verdict.Pass,
            "over a constructed month every real change a mark with its stored chance and lead and no search that tested none, the holding strategies' on a plot of their own, each mark opening its change on its strategy's page, and a planted figure found by the sweep",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "One strategy at a time")] = new Scoped(
            Verdict.Pass,
            "over a constructed store each of the seven strategies on each of the three indices read back under its pills with its own marked, its rule today, its changes by where they came from, its nearest change by year and by run and its workings, a test of an earlier revision named in red, and every item of the ten pages as they stood found by its mark, one taken away shown to be missed",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A change whose test counts trades the paper accounts would refuse")] = new Scoped(
            Verdict.Pass,
            "over constructed stores an approval and a Promote posted for a change whose test holds no count refused with the line's words and nothing written, its decline written and an approval of another change beside it written, and the case drawn with Keep alone",
            ByReadSurface),
        // Past picks gone, its address opening Accounts.
        [CheckReach.Key("15.21 Paper trading", "Past picks' old address")] = new Scoped(
            Verdict.Pass,
            "each of Past picks' addresses, with its filters, moved to Accounts on the index it named by the server's map and read in the shell's script, and the shell's menu naming no Past picks",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "Every trade open now")] = new Scoped(
            Verdict.Pass,
            "over a constructed store each trade open now read back with its rule, what it paid, its shares and what they cost, worked by hand from the account's own settings",
            ByReadSurface),
        [CheckReach.Key("15.21 Paper trading", "A rule's lists")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a rule's lists read back each with its count, ten rows a page and the address naming the list whose page it turns, the last five trading days, what left the waiting list and the picks not placed closed until the address names them",
            ByReadSurface),
        // From 24.58 a plan's place in its list and a stock's one page.
        [CheckReach.Key("15.7 Tonight", "A plan's place in its list")] = new Scoped(
            Verdict.Pass,
            "over a constructed list each address read back on the filter that holds its plan with its row marked, its place and its steps worked by hand; and in a browser a waiting order opened from Home standing on its filter with its row in view, its steps and the browser's back each moving the list and the address together and back again returning to Home",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Its plans and trades now")] = new Scoped(
            Verdict.Pass,
            "over constructed states each account's plans and trades worked by hand under a tab of its own in the order the page gives them, one tab open and the rest hidden, one account alone drawing none, and no other stock's; the tab an address names opened, and the first that holds or waits where it names none; a stock a comparison account alone holds saying no strategy and not the picker has it; the page read back over a constructed night for a stock picked several times, once and never, the page's own plan on the last alone; and in a browser the trail, its steps, a tab's press and a card's swapping the chart's lines",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Its flags")] = new Scoped(
            Verdict.Pass,
            "over a constructed night a flag read back on the candle of each night the open tab's account picked the stock and none of another's, and in a browser its press drawing the plan's lines and another taking them away",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "Every time it qualified")] = new Scoped(
            Verdict.Pass,
            "over constructed states in each way a plan ends every row worked by hand, the night, who, what happened and what it came to, the newest five shown and the rest folded",
            ByReadSurface),
        // The verdict sums, a job of their own outside the night: the component, its stores, section 17's row and section 18's.
        [CheckReach.Key(CatalogueTable, "Verdict sums")] = new Scoped(
            Verdict.Pass,
            "the class declares the bills, the register, the setups, the bars, the market series, the per-rule test's rows, the filed and long facts, the releases with their readings and pins and the run log it reads, every table its folder's queries read among them, the bills, the sums and the run log it writes and the one feed it asks, each reconciled against the row; over a constructed store a run stores each bill once and every line under its run and a proof run writes its page and no row; and a run waits for each run it waits for, stops at a safe point when one appears and ends at once beside another sums run",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Verdict sums")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Treasury bills")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store each session's bill stored by the run that first read it and by none after it",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store each pick of a walked half stored under its run and none of a half not walked",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict accounts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store each line stored under its run with its state, the half from 2019 holding the walk's own count and mean over its picks",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict weeks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store each week of a walked half's account and of its fund stored under its run",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict years")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, each year of a constructed half worked by hand, and over a constructed store each walked half's years stored under its run summing to its account row's count and figure",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict markets")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, each night of an index series crossing its average twice worked by hand, and over a constructed store each walked half's three sides stored under its run, a night before the index's 200th close counted apart",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict bases")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store a run straight after a full one keeping every line with its rows the same but for its run, a changed registration working that rule's lines alone, and a close restated for a dividend moving nothing where one traded at another price moves what read it",
            ByMigration),
        [CheckReach.Key(StoresTable, "Verdict revisions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, a constructed book's four revisions worked by hand, each walked change's answer counted off its setups by hand, each revision's trades and result read against the rule page's earlier revisions table over the same accounts, and over a constructed store a revision with no reason line stored reading no reason recorded",
            ByMigration),
        // Selling at the take-profit during the day: the paper step, its stores and the decision's entry on the case for promotion.
        [CheckReach.Key(CatalogueTable, "Take-profit paper")] = new Scoped(
            Verdict.Pass,
            "the class declares the variants, the trades, the bars and the books' holdings it reads and the variants, the trades and the run log it writes, each reconciled against the row; and over constructed stores each live account entered once, its trades and its account's stored once ended at figures worked by hand, and every other table as it was before the step ran",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Take-profit paper")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Take-profit long tests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store a walked half's level stored under its run, its figure after a close the record box's own and one pick's two sales worked by hand",
            ByMigration),
        [CheckReach.Key(StoresTable, "Take-profit variants")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over constructed stores each live account entered once on the first night and again on none after it",
            ByMigration),
        [CheckReach.Key(StoresTable, "Take-profit trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over constructed stores each ended trade of a variant and of its account stored once at the sale and the result worked by hand",
            ByMigration),
        [CheckReach.Key(StoresTable, "Take-profit decisions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store no press written the day before the run that decides it and each written from it",
            ByMigration),
        [CheckReach.Key("15.27 The case for promotion", "The decision on selling at the take-profit during the day")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the entry read back above every running revision with both ways of selling beside each other, the level that tests better, what was left out and the nights on paper, and the AI stock picker's row; its control drawn unpressable and refused the day before the run that decides it, written from that day with the newest press over it; and the run's report opening with it",
            ByReadSurface),
        // Stops and a trailing price selling during the day: the stores and the entry's table.
        [CheckReach.Key(StoresTable, "Stop long tests")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over a constructed store a walked half's every setting stored under its run, today's own figure the record box's",
            ByMigration),
        [CheckReach.Key(StoresTable, "Stop versions")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over constructed stores each live account's two versions entered once, the chosen one from the first night after a long test is stored",
            ByMigration),
        [CheckReach.Key(StoresTable, "Stop trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and over constructed stores each ended trade of a version and of its account stored once at the sale and the result worked by hand",
            ByMigration),
        [CheckReach.Key("15.27 The case for promotion", "The stops tested beside the decision")] = new Scoped(
            Verdict.Pass,
            "over a constructed store each account's two versions read back beneath the take-profit's table with what each does, its long test against its account's own figures, its counts and its paper record, the AI stock picker's beside them and no control among them; and the deciding run's report stating the same",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "The live line's wait")] = new Scoped(
            Verdict.Pass,
            "an account's figures over a constructed year held back a week short of the wait and drawn at it, worked by hand, and the figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The Treasury refuses a year of bills to the verdict sums, or answers it in a form that cannot be read")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a year the Treasury refuses and a year it answers unreadably each named on the run's line and in its log, the run kept as partial with every bill it holds, and the next run asking the year again",
            ByExpectations),
        // The 24.47 correction of 2026-11-28's merge guard.
        [CheckReach.Key(CatalogueTable, "Merge guard")] = new Scoped(
            Verdict.Pass,
            "the class declares the run log it reads and writes nothing, reconciled against the row; a worker's file under a night copy named by the copy and one elsewhere by its folder, read by hand; and the merge script asking the verb before it merges, its order read off the script",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Merge guard")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Order changes")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and the newest run of a constructed night read back as Paper trading's section",
            ByMigration),
        [CheckReach.Key(StoresTable, "Fill checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, a delete refused, and over a constructed store each order the check read written with its low",
            ByMigration),
        [CheckReach.Key(StoresTable, "Reach checks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and over a constructed store each order and trade a check read written with its state, the day's asks counted off its rows",
            ByMigration),
        [CheckReach.Key(StoresTable, "Fill odds")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update refused, and a constructed run's cells read back as a waiting card's line",
            ByMigration),
        [CheckReach.Key(StoresTable, "Trailing stops")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete refused, and a constructed trailing trade's raised stops worked by hand and read back as its sale's in the order changes and the closed list",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Order changes")] = new Scoped(
            Verdict.Pass,
            "a waiting order within one typical daily move of its price listed as able to fill tomorrow and one past it left out, worked by hand, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Fill odds")] = new Scoped(
            Verdict.Pass,
            "a constructed set of past orders tallied by hand into its band and days left, its share said at the fewest and too few said under it, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The fill check")] = new Scoped(
            Verdict.Pass,
            "a constructed fill listed and the reading instant read as half past four in New York in winter and in summer, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The session's checks")] = new Scoped(
            Verdict.Pass,
            "the checks read at the three times over every minute of a winter and a summer day and at no other, from the runbook's three UTC starts, nothing read on a holiday, three checks over 50 orders and 50 trades under the cap, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The books' buy range")] = new Scoped(
            Verdict.Pass,
            "a book's buy worked by hand inside, above on the first and the second session and under its range, the fill step over a constructed store, and each figure read off the document against its constant",
            ByExpectations),
        // 23.5's long facts: its two components, its store and section 17's row.
        [CheckReach.Key(CatalogueTable, "Long fact pull")] = new Scoped(
            Verdict.Pass,
            "the class declares the long filings, the company rows, the pulled companies and the standing facts it reads, the long facts it reads, writes and removes, the run log it appends to and the filings archive it asks",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long fact pull")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Long first-year reader")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and none it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long first-year reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long facts")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A filer whose facts the archive refuses")] = new Scoped(
            Verdict.Pass,
            "a constructed filer the feed refuses named in the folder's list with no answer kept, and asked again by the next capture",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long history's first test years")] = new Scoped(
            Verdict.Pass,
            "a filer's answer kept as sent and asked nothing again, the periods before the standing table's first kept as first filed, each first year worked by hand on both sides of its share, the estimate on both sides of a year apart and the drift's fallback with its label",
            ByExpectations),
        // 23.6's long ledger: its two components, its three stores, section 17's row, section 18's row and the History page's row.
        [CheckReach.Key(CatalogueTable, "Long history reader")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and none it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long history reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Long ledger reader")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and none it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long ledger reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long setups")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long outliers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Departed setups")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(FailureTable, "A long ledger session the build cannot read")] = new Scoped(
            Verdict.Pass,
            "the long build's source writes no row of the standing ledger and no update or delete of a long setup, so a stopped chunk leaves the sessions before it as written",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long tables' budget")] = new Scoped(
            Verdict.Pass,
            "the older jumps' comparison worked on both sides of twice, the eras and the years the settings were chosen on read by hand, a trade, a bankruptcy and a benchmark member whose prices stop worked under both readings, and the long reader's series under its marks over a constructed store",
            ByExpectations),
        // 23.7's long test: section 17's row and paper trading's row.
        [CheckReach.Key(LimitsTable, "The per-rule test over the long history")] = new Scoped(
            Verdict.Pass,
            "each family judged from its own first test year over a constructed history worked by hand, a block spanning 2018 and 2019 summed once, the fewest sign vectors worked from the bar and the margin and the gate reading the draws it is handed, the cap's cut and stop on both sides, and the long step's failure leaving the month's report standing; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key("15.21 Paper trading", "An account's verdict over the long history")] = new Scoped(
            Verdict.Pass,
            "the rule's verdict from its first test year read back with each check its stored row says it missed named, one that passed naming none, and with the years its setting never saw apart from those it was chosen on, the rules summed across the three over the same history, a rule the long walk does not reach saying why and one no long test read saying so",
            ByReadSurface),
        // 23.8's long search and plan points: their components, their stores, section 17's two rows and the Loop page's row.
        [CheckReach.Key(CatalogueTable, "Long search")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Long search")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Plan point test")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Plan point test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Long searches")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Plan points")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The search over the long history")] = new Scoped(
            Verdict.Pass,
            "the carried setting worked by hand across two searches, the floors in proportion worked by hand, a fold's choice reading nothing ending in its test year, and a constructed search's verdict against the tester's over the same trades",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The buy and sell points")] = new Scoped(
            Verdict.Pass,
            "one combination worked by hand over a constructed path, a pick its entry never fills counted as offered and not taken, the tally against the figures over a list, the combinations counted, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LoopPage, "The long history")] = new Scoped(
            Verdict.Pass,
            "each family's newest long search and plan points read back over a constructed store, a family's newest by the order written, and the line drawn where neither is stored",
            ByReadSurface),
        // The loop's opening: the changes still being judged, the month's changes as one table and the pages of their own.
        [CheckReach.Key(LoopPage, "Still being judged")] = new Scoped(
            Verdict.Pass,
            "over a constructed store a change an earlier month's run passed whose variant runs on paper read back above the month's changes with the month it passed, its years, its four checks and since it started on paper, and a store with none saying none runs",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "The month's changes")] = new Scoped(
            Verdict.Pass,
            "over a constructed run on each index every stored row read back once, a tested change as a row of its own strategy with the change that passed first, then a near miss naming its one missed check, then a failure counting the checks it met, each with its luck, the luck it needed and its years, and a search that found nothing named in its strategy's line by its kind and rank; each pill's count its group's rows, the card's two counts the funnel's, each pill's own address drawing its strategy alone, a strategy with nothing tried saying so, and the sweep finding a count, a row or a name that differs from the stored rows",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "The loop's own pages")] = new Scoped(
            Verdict.Pass,
            "over a constructed store each of the four pages read back at its own address holding its cards and none of the others, the month's page holding none of them and linking each, and the menu listing the four",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "The Ledger page's verdict")] = new Scoped(
            Verdict.Pass,
            "a gain weighted by its settled setups over the earlier years worked by hand, the verdict read at nothing, under 5 cents, at 5 cents and with none settled, this year's moving none, and the first year counted read off the rendered page",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "The parts of the history")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the opening read back listing the seven parts in order with where each stands and none of their tables, a list of 120 findings read back fifty rows a page with its count and the last page holding the twenty left, a page past the last held to it, and one family's years on a page of their own",
            ByReadSurface),
        [CheckReach.Key("15.22 Chart", "The tabs")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the stock's page read back with its six tabs in order and the plans and trades open, the latest quarter under the business and the levels under value and technicals each once, a tab named in the address open in its place, one masthead on the page, and the shell sending a name alone to the chart page's read and a name and a date to the earlier night's",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "The notebook")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of four ideas on two indices and the operator's, the S&P 600's page read back with its three newest first under the count of each verdict, an idea's words above its grammar line, its figures and its verdict and why, the S&P 500's idea absent; the S&P 500's page drawing its own with its pass counted as the kind that runs by itself; and an empty store saying none is in it",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "Reading recipes")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of three recipes and two data requests, the S&P 600's page read back newest first with the one worked there, its figures, stocks, span and checked sessions, one waiting for each member's industry as it stood and one not worked yet, each request with who asked and its line and the line that it blocks nothing; the S&P 500's page drawing none worked; and an empty store saying none has been entered",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "Survivors and the queue")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of four survivors on two indices, the S&P 600's page read back with its counts, its two queued in the order they passed with the nights each was walked, a record so far worked by hand from the stored bars at +$2.50 per $1 and one still open, what history expected of each one's picks read from the newest of two stored passes at +$0.75 per $1 and none reviewed, why each waits and the rule for making room, and its retired one with why, the S&P 500's absent; and an empty store saying none has passed",
            ByReadSurface),
        [CheckReach.Key(LoopPage, "This week's research")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of two weeks, the newest read back on the S&P 600 with its counts, its ideas by setup each sentence above its line, a tested one's verdict and why, a held and a waiting one, and the pullback's failure list at 42% of its losers against 30% of its picks worked by hand, the other lists saying none is listed; the older week and the S&P 500's ideas absent; a failed week saying so; and an empty store saying the researcher has not run",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Buy range widths test")] = new Scoped(
            Verdict.Pass,
            "the class declares the long setups, setups, setup nights and candidate register it reads, its table and the run log, each reconciled against the row; and over constructed bars the walker it runs buys in a range only where given one, a pick not bought naming its side, its tally worked against the open's own edges",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Buy range widths test")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Buy range widths")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and the page reads a stored run's rows back",
            ByMigration),
        [CheckReach.Key(LimitsTable, "The buy range")] = new Scoped(
            Verdict.Pass,
            "a range set from a close of 100 and a move of 2 worked by hand, its fills inside, above and below it worked by hand with the order filled on either session and not filled, the choice worked over constructed figures with a tie to the wider ceiling and a width under the fewest fills left out, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pick that opens outside its buy range")] = new Scoped(
            Verdict.Pass,
            "over constructed bars a pick opening above its range and never coming back and one opening under its floor are each not bought with their side named, and the open's own edge on each is kept as missed or kept out of",
            ByExpectations),
        [CheckReach.Key(LoopPage, "Buy ranges")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of two runs, the newest read back on the S&P 600 with the width its early years chose, the open and each width over both years with what each bought, did not buy on each side, made a pick, missed and kept out of, the chosen rows marked, each setup folded beneath and a card's plan in the operator's words; the older run and the S&P 500's rows absent; and an empty store saying when the test runs",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Pullback search")] = new Scoped(
            Verdict.Pass,
            "the class declares the candidate register, long setups and setups it reads and writes nothing of its own, reconciled against the row; and over a constructed register its lines, their count and the time are printed and nothing walked without the word, the 81 and the 14 walked with it",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Pullback search")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "The pullbacks' search")] = new Scoped(
            Verdict.Pass,
            "the first stage's 81 lines and the second's 14 counted, the choice worked by hand on the early years alone, the filter read over constructed setups at two settings, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The long history's renames and spans")] = new Scoped(
            Verdict.Pass,
            "the ratio test worked by hand on both sides of each level, a span past its last price ended within a quarter or where its filer stops, the nights' spans and a member behind on both sides of the margin, and each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LoopPage, "The pullbacks' search")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of two runs, the newest read back on the S&P 500 with its counts and its settings best on the early years first, each with its figures and verdict; the older run, another index's, another kind of long search's and another source's rows absent; and an empty store saying when the search runs",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Idea box reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the reading pins, the ideas typed and the answers it reads, the answers it writes, and the local model, each reconciled against the row; over a constructed store an unreadable answer asked once more and the next read into its line, both attempts written, and a press read already asked nothing",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Idea box reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Ideas typed")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a press from the page writes the words trimmed while one with nothing typed or from a script writes nothing",
            ByMigration),
        [CheckReach.Key(StoresTable, "Idea box answers")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a refused attempt and an understood one are written in order with their cause and line",
            ByMigration),
        [CheckReach.Key(StoresTable, "Ideas confirmed")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, an update and a delete are each refused, and a confirm is written once and only of an idea its newest answer understood",
            ByMigration),
        [CheckReach.Key(FailureTable, "An idea the box cannot read")] = new Scoped(
            Verdict.Pass,
            "a recorded answer read into its line by hand, and answers holding a digit, naming a setup or an index the grammar does not hold, naming a reading it cannot read, cut off or not one object each refused with its cause; an answer of no idea read as none; and the card drawing a refused idea with its cause and no Confirm",
            ByExpectations),
        [CheckReach.Key(LoopPage, "The idea box")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of ideas in every state, read back newest first: waiting, read into none, refused with its cause, understood above its line with the one Confirm, confirmed for the next Sunday and tested with its verdict; a press and a confirm from a script refused with nothing written; a press with nothing typed refused; a confirm written once and only of an understood idea; and an empty store saying no idea has been typed",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A month in which no idea passes")] = new Scoped(
            Verdict.Pass,
            "the nearest misses worked by hand over constructed misses, the rarest chance of luck first and one with none left out; what the researcher tried next worked by hand, never an idea placed before the miss or on another setup or index; and the next week worked by hand on both sides of its hour, a failed week moving nothing",
            ByExpectations),
        [CheckReach.Key(LoopPage, "Never stuck")] = new Scoped(
            Verdict.Pass,
            "over a constructed store of two monthly runs, the month read from the earlier: no idea passed, the nearest misses named closest first with what the researcher tried next or the day it reads it, an older miss and a farther one left out, a failed week counted beside the next week's day; an idea passed since saying so with no miss named; and an empty store saying there is no month to read",
            ByReadSurface),

        // 23.9's sector splits: its component, section 17's two rows and the History page's labels row.
        [CheckReach.Key(CatalogueTable, "Sector splits reader")] = new Scoped(
            Verdict.Pass,
            "the class declares every store it reads and none it writes, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Sector splits reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "The sector splits")] = new Scoped(
            Verdict.Pass,
            "each split's rule on both sides of its line, one split worked over a constructed store, the variant's test on both sides of an era and no store row written; each figure read off the document against its constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "The sector map")] = new Scoped(
            Verdict.Pass,
            "the map read by hand on headings of each kind, Real Estate and Communication Services under their older sectors on both sides of each date, and a heading no key matches naming none",
            ByExpectations),
        [CheckReach.Key("15.25 History", "Labels for the industry news mood")] = new Scoped(
            Verdict.Pass,
            "each index's members holding a story, those holding one unlabelled, the day every such story stood labelled from or not yet, and the sessions after it read back over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "Every member on every session")] = new Scoped(
            Verdict.Pass,
            "each index's years read back off the page over a constructed store, their rows and members a session, the sessions from the nights, each index's total and span, an index holding none of a year, and a store not built saying so",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "Each family by year")] = new Scoped(
            Verdict.Pass,
            "each family's years read back off the page over a constructed store, each index's and the pooled trades, share at target and edge with the last price beside it, 2008 marked, what was chosen on each year, the drift's survivors line and the lower coverage label, and a store not written saying so",
            ByReadSurface),
        [CheckReach.Key("15.25 History", "Members back to 2005")] = new Scoped(
            Verdict.Pass,
            "each index's years read back off the page over a constructed store, its holdings by how they were matched or why left out, the lower coverage label on an S&P 400 year to 2008 and on no S&P 500 year, the companies left out by name, and a store not written saying so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Entry check")] = new Scoped(
            Verdict.Pass,
            "each reading worked by hand over a constructed series and read back on the region, and the copy leaving out the outline",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "No resistance level in the year")] = new Scoped(
            Verdict.Pass,
            "the words and the nearest older band with its year and day read back in words written by hand",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A figure from before the newest report")] = new Scoped(
            Verdict.Pass,
            "each label read back on both sides of the report's day in words written by hand",
            ByReadSurface),
        [CheckReach.Key("15.18 The decision card", "The entry check's line")] = new Scoped(
            Verdict.Pass,
            "the flags that apply and that none does, read back off a card in words written by hand",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "An idea's entry check")] = new Scoped(
            Verdict.Pass,
            "the line read back off an idea's card",
            ByReadSurface),
        [CheckReach.Key("15.18 The decision card", "The setup's record over the long history")] = new Scoped(
            Verdict.Pass,
            "the box beneath the entry check line read back off the stock page, Tonight's fold, a book's card, the copy's card and a buy no plan sells, each state's words and figures worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "An idea's record over the long history")] = new Scoped(
            Verdict.Pass,
            "the box read back beneath an idea's entry check line",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "A setup's record on its tile")] = new Scoped(
            Verdict.Pass,
            "each tile's last line read back off Tonight through the host and each state's words worked by hand",
            ByReadSurface),
        [CheckReach.Key("15.18 The decision card", "A plan that buys at a zone")] = new Scoped(
            Verdict.Pass,
            "Home's card, a pick's card and the copy's over a constructed zone plan, its prices, its time limit in the target's place and the line beneath them worked by hand, and each card as before with no zone",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "Records and watched picks on the read-only copy")] = new Scoped(
            Verdict.Pass,
            "the copy's cards and line of the picks watched read word for word as the app's, its card's record and a tile's line, and the copy's check passing them while still finding each kind of leak planted beside them",
            ByReadSurface),
        [CheckReach.Key("15.24 Home", "Watching, not buying")] = new Scoped(
            Verdict.Pass,
            "the cards, the heading's count, the watching line in both numbers and the link's count worked by hand and read back off the S&P 400's Home before and after its breakout's record lost",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Late bar asker")] = new Scoped(
            Verdict.Pass,
            "the class declares the historical price feed it asks, the bars it appends, the asks it states and the suspect mark it sets back, and the declaration matches this row",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Late bar asker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Late bar readings")] = new Scoped(
            Verdict.Pass,
            "the class declares the readings it copies back and the rule answers it reads off the scratch store, and asks no feed",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Late bar readings")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Late bar asks")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key("15.9 Name", "A quarter's filing date")] = new Scoped(
            Verdict.Pass,
            "the SEC's day read back off a page, a quarter it states none for saying so and the provider's date drawn nowhere, in values written by hand before the code ran",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A segment filed under a placeholder name")] = new Scoped(
            Verdict.Pass,
            "each listed name read back with no name on the line and a named business kept, in words written by hand before the code ran",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A name filed in joined capitals")] = new Scoped(
            Verdict.Pass,
            "the operator's two names split, a company's own spelling kept and the stored value left on its element, in words written by hand before the code ran",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A next report estimated")] = new Scoped(
            Verdict.Pass,
            "a stock with no event and an estimate read back off its fact strip, and one with neither drawing not on file",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The proof's awaited quarter and waiting story")] = new Scoped(
            Verdict.Pass,
            "a page saying its quarter is awaited passing and one missing the line failing, a story waiting passing with a note and one the labeller left failing",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "A bar that arrived late")] = new Scoped(
            Verdict.Pass,
            "a bar written at the fetch and one written in the off-peak run each read back off its stock's page in words written by hand before the code ran, the rule named on the second, and a stock still missing saying nothing of an arrival",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Members missing from the night's day file")] = new Scoped(
            Verdict.Pass,
            "every ask read back off the run page in words written by hand before the code ran, a member past the limit among them, and a night with no ask drawing no list",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "Dividend events")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Treasury yields")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.NightlyRun.TreasuryStep)] = new Scoped(
            Verdict.Pass,
            "the night reads the Treasury after the filings refresh and before its request, one request keeping each session of the year to the night's and none after it, read off the night's output, its run log's order and the store",
            ByNight),
        [CheckReach.Key(LimitsTable, "Report windows")] = new Scoped(
            Verdict.Pass,
            "the growth over the eight newest of thirteen quarters and the margins over the twelve newest, the consensus at its five points, the rating counts over the twelve months to the night with a month no fetch fell in holding none, and the trailing yield over the 365 days to the night, each worked by hand; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Dividend history run")] = new Scoped(
            Verdict.Pass,
            "two members today stated at one weighted call each before the first request, the one served kept and the other named, and 25,001 refused past the stop with no request and no row; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The Treasury refuses, or answers in a form that cannot be read")] = new Scoped(
            Verdict.Pass,
            "a refusing feed keeps nothing and the step's row is partial with the refusal's words, the sessions kept before standing, and an answer naming no 10-year column, one that is no table and a line whose date or yield cannot be read are refused",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A segment table whose segments sum to no total")] = new Scoped(
            Verdict.Pass,
            "Netflix's captured report, one country against the company, sums to no total and draws no table with what it summed to and why, a table missing its total by two units of its rounding is refused and one missing by one stands, and segments summing only with their eliminations are refused",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A quarter stored before its cash flow lines were kept")] = new Scoped(
            Verdict.Pass,
            "a quarter stored before the lines were kept reads its gross profit and free cash flow as not read, and a line the provider filed as none on a fetch that read them as not filed",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A month of the analysts' ratings no fetch fell in")] = new Scoped(
            Verdict.Pass,
            "a month whose one fetch filed no counts and a month whose fetch fell after the night each hold none, worked by hand over constructed fetches",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The dividends history run past the stop")] = new Scoped(
            Verdict.Pass,
            "one member more than the stop allows is stated and refused before the first request, with no dividend and no run row written",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No results release before the newest")] = new Scoped(
            Verdict.Pass,
            "an archive listing one announcement asks for nothing and reads no release before the newest, a pass holding none hands what management said the newest alone, and the release before is handed to no other section",
            ByExpectations),
        [CheckReach.Key("15.9 Name", "The latest quarter")] = new Scoped(
            Verdict.Pass,
            "each line's reported figure and its year earlier read back off the replayed fixture's page against the store, the region dated by the newest filing, and the growth bars against figures worked from the stored quarters; over constructed lines each difference in its unit and in per cent with its sign in the rise or the fall hue and each value whole, and a line the fetch did not read and one not filed each saying so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What management said")] = new Scoped(
            Verdict.Pass,
            "the guidance is drawn above what is working beside what is not, each the section's own sentences in their order, and prose not opening on the three words in order is drawn as written; on the fixture's page given every written region the region stands after the latest quarter in section 4's order dated as written, and a page whose pass wrote none draws none; and from 20.3, read back off the researched fixture's pages over constructed readings, the newest release the night may read under the newest version drawn beneath the written section with each answer's reading and the line naming the model and the version, one accepted at the late slot's start on the night not drawn, a name no pass wrote for drawing the answers alone after the latest quarter dated by the day in New York the SEC accepted the release, and a name read under an older version alone drawing none",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Segments")] = new Scoped(
            Verdict.Pass,
            "the segments' revenue and the company's total read back off the replayed fixture's page against the figures the captured report states, with the share bars and the filing's table folded beneath, dated by the filing; on a page holding no filing, dated by its newest written part with each written part under the day it was written; and a table summing to no total standing with what its rows summed to and why",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Margins")] = new Scoped(
            Verdict.Pass,
            "each quarter's three margins read back off the replayed fixture's page against figures worked from the stored quarters, the quarters folded beneath a row each, the region dated by the fetch",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Analysts")] = new Scoped(
            Verdict.Pass,
            "each period of the trend and its revisions in the page's order, the mean target and the mean rating in one line, both years' trends as lines and the fetch's month's rating counts with every other month dashed, read back off the replayed fixture's page against the store, labelled as the analysts' and dated by the fetch; a store whose fetch kept no trend saying so",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Dividend safety")] = new Scoped(
            Verdict.Pass,
            "the forward rate, the yield at the last close, the 10-year on the night with the spread's sign, both payouts with what each was read from and the years raised read back off the replayed fixture's page against figures worked from the store, the 10-year line over every session the store holds, and a payer keeping no dividend saying it reads no years; over constructed figures each part at the quote, and each figure the store cannot read saying why",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Valuation")] = new Scoped(
            Verdict.Pass,
            "each quarter's multiple read back off the replayed fixture's page against the close after its report over its four quarters' earnings worked from the store, the line saying why no multiple was read on the night, and over a constructed reading and two constructed members the multiple placed in its own range, the members' dots and their table with the stock's own row marked and the medians",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Growth bars")] = new Scoped(
            Verdict.Pass,
            "each quarter's two growths a bar in the rise or the fall hue with its value whole and a title, about one zero rule beneath a row naming both, and a single quarter saying the bars need two",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Margin lines")] = new Scoped(
            Verdict.Pass,
            "three lines with each point whole and a title, a margin no quarter holds drawn as no point, each line named at its end, and a single quarter saying the lines need two",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Share bars")] = new Scoped(
            Verdict.Pass,
            "each segment's share a bar of its length with a title and its change in the rise or the fall hue with its sign, and a table summing to no total saying why none is drawn",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Estimate trend")] = new Scoped(
            Verdict.Pass,
            "the fiscal year's five points whole with a title, the year filed at one point drawn as none, and neither year at two points saying so",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Rating bars")] = new Scoped(
            Verdict.Pass,
            "a month's counts stacked a grade a bar with its count whole and a title, a grade of none drawn as none, eleven months dashed saying no fetch fell in, and no month with a fetch saying so",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Dividend bars")] = new Scoped(
            Verdict.Pass,
            "a year not compared and one held level each in grey, a cut, a raise and a year so far starred, each with its total, payments and title, and a single year saying the bars need two",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Yield lines")] = new Scoped(
            Verdict.Pass,
            "the trailing yield and the 10-year each a line over the sessions, its newest point whole with a title, and a single session saying no line is drawn",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Multiple band")] = new Scoped(
            Verdict.Pass,
            "each quarter's multiple whole on its dot within the band of their range and the night's beside them, and a single quarter saying the band needs two",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Peer dots")] = new Scoped(
            Verdict.Pass,
            "each member's multiple a dot with a title, the stock's own larger and named, the median a rule, and a single member holding a multiple saying the dots need two",
            ByReadSurface),

        // 18.3, the page history reader, its two stores, the typical earnings move's floor and seven failures, and the name
        // page's long view and ladder figure, the four marks and the parts the chart and the level chart gain.
        [CheckReach.Key(CatalogueTable, "Page history reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the bar store, the calendar, the pulled bars and the pulled earnings it reads, the earnings moves and long views it inserts and deletes and the run log it writes, and no feed, and the declaration matches this row, its matrix row and SCHEMA's ownership",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Page history reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Earnings moves")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Long views")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Typical earnings move")] = new Scoped(
            Verdict.Pass,
            "a move read over four prints is stated and one over three is not, each median worked by hand over constructed prints, the row written whatever the count; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No pull holds a name's first stored session")] = new Scoped(
            Verdict.Pass,
            "the reader over a constructed store reads a name the pulls never held over its stored year alone, naming why on both rows, and each fixture name's rows read no pull, read off the replay against the derived expectation",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pulled print whose session or the session before it the pull misses")] = new Scoped(
            Verdict.Pass,
            "a print whose session the pull misses, one whose session before it the pull misses and one read across a stray are each left out and counted, worked by hand over constructed sessions",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Fewer than four prints read")] = new Scoped(
            Verdict.Pass,
            "three prints state no move while the row keeps the count, and the reactions' line says how many were read against four",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A move with no written cause, no labelled story and no filing inside it")] = new Scoped(
            Verdict.Pass,
            "a move with no written cause, no story inside its window, no result and no filing on its sessions takes no cause, worked over constructed instants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The page history reader cannot finish")] = new Scoped(
            Verdict.Pass,
            "a night whose reader fails writes no row of either table, keeps the rows an earlier night wrote, writes its own row as not read with why and runs the swings and every step after them",
            ByNight),
        [CheckReach.Key(FailureTable, "A name holding no plan, an S&P 400 or 600 member among them")] = new Scoped(
            Verdict.Pass,
            "a page given no plan draws no share and no plan level on the long view and says why, the year's high and low still drawn",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The plan and the long view read on different nights")] = new Scoped(
            Verdict.Pass,
            "a long view read on another night than the plan draws no plan level and names both nights, and one read on the plan's night draws them",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The long view")] = new Scoped(
            Verdict.Pass,
            "the month-end closes the replay stored read back off each fixture name's page with the line naming why no pull was read, a level drawn at the height of a close at its price, the plan's levels on one night and none on another, and an earlier night's page saying the long view is the newest night's alone",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The ladder figure")] = new Scoped(
            Verdict.Pass,
            "each band placed above or below the price the figure draws, a quote's in the session and the close outside it, with its distance at that price, what the plan does there and its turns, and the shell's script reaching each row by the figure's own edges, which are the level summary's",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Reaction range")] = new Scoped(
            Verdict.Pass,
            "each print a bar in the rise or the fall hue with its move whole and a title inside the band of the typical move either way, a bar past it ringed, the band left out where no move is stated, and no print saying so",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Long view")] = new Scoped(
            Verdict.Pass,
            "each month-end close a point whole with a title on one line, each level a band in its role's hue named at the right at the height a close at its price stands, and a single month saying the line needs two",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Ladder figure")] = new Scoped(
            Verdict.Pass,
            "the bands above the price under its sell heading furthest first and those below under its buy heading nearest first, each row's pill, edges, distance, use and turns whole, the price row naming the price now or the last close, and a name with no band saying so",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Reward to risk bars")] = new Scoped(
            Verdict.Pass,
            "each tranche stating a risk a bar to each traded exit with its reward to risk whole and a title, a rule at one, the top exit marked where the trail begins, a bar past the axis held at its end and saying so, and a plan with none saying so",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, a lettered tag beneath each report's session and each ex-dividend date")] = new Scoped(
            Verdict.Pass,
            "a report's tag R and an ex-dividend date's tag D each beneath its session with a title, read off the chart over constructed events",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the year's biggest moves numbered on their last sessions")] = new Scoped(
            Verdict.Pass,
            "each move a numbered circle on its last session linking to its row, read off the chart over constructed moves",
            ByReadSurface),

        // 18.4, the calendar's days, the figures checked and three failures, and the name page's risks' two columns, its
        // calendar and its timeline, and its sources.
        [CheckReach.Key(LimitsTable, "Calendar days")] = new Scoped(
            Verdict.Pass,
            "the ninety days after the night worked by hand, an event on the ninetieth day read into the days and one on the ninety-first not, a declared ex-dividend date and an estimated one at each edge; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Figures checked")] = new Scoped(
            Verdict.Pass,
            "two figures agreeing at half a million dollars and at a tenth of a per cent of the larger and refused a dollar past each, a quarter ending eight days from the fetch's not compared, worked by hand; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No written section stands accepted when the short version and the headline are reached")] = new Scoped(
            Verdict.Pass,
            "a pass handed nothing and one handed only refused documents ask for neither the short version nor the headline, store no row for either and name both as not written with the words the read surface states",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No filed facts are stored for the latest quarter's lines")] = new Scoped(
            Verdict.Pass,
            "the sources say no filing's facts are stored and list no line, apart from the line saying every line agrees, worked over constructed regions",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "No dated event falls in the ninety days after the night")] = new Scoped(
            Verdict.Pass,
            "the calendar draws no timeline and no table and its line says no event of the name's or the market's falls in the days, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The risks' two columns, beneath the risks")] = new Scoped(
            Verdict.Pass,
            "the columns drawn after the fixture's risks' table, which keeps its four rows, read off the page the route serves",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The risks' two columns, what would turn it up ruled across its top in the rise hue and what would make it worse in the fall hue")] = new Scoped(
            Verdict.Pass,
            "the column turning it up drawn under the rule the stylesheet sets in the rise hue and the column making it worse under the one in the fall hue, read off the page and the stylesheet",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The risks' two columns, each opening on the line computed at the price the masthead draws and then the writer's lines")] = new Scoped(
            Verdict.Pass,
            "each column opens on the line the plan computes at the price drawn, a close above and a close below, and then the writer's lines, read off the page the route serves",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The risks' two columns, a claim to a row")] = new Scoped(
            Verdict.Pass,
            "the writer's lines drawn a claim to a row, each opening on its column's words, read off the page over the fixture's answer",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, the ninety days after the night as a timeline")] = new Scoped(
            Verdict.Pass,
            "the fixture's page draws the timeline over the ninety days after its night with a dot for each event inside them, read back against a query of the test's own and the committed table",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, a lane each for results")] = new Scoped(
            Verdict.Pass,
            "the results' lane named at its start with a report drawn on it at its day, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, the ex-dividend date")] = new Scoped(
            Verdict.Pass,
            "an estimated ex-dividend date drawn on its own lane and in the table with its payment a share, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, the FOMC and the CPI")] = new Scoped(
            Verdict.Pass,
            "each FOMC decision and CPI release the committed table dates inside the fixture's days drawn on its page, read back against the table, and each on its own lane over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, an estimated date drawn hollow")] = new Scoped(
            Verdict.Pass,
            "an estimated date's dot marked estimated and filled with the surface under its hue's ring by the stylesheet's rule, a declared one filled, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, as a table with each event's days after the night")] = new Scoped(
            Verdict.Pass,
            "a row an event in the fixture's page's table read back against the store and the committed table, and the days after the night counted in its cell over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, a line for each kind whose table ends inside the days")] = new Scoped(
            Verdict.Pass,
            "a kind whose table ends inside the days drawn with the line saying a later one is not ruled out, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Calendar, the dated items the research read beneath")] = new Scoped(
            Verdict.Pass,
            "the dated calendar items the fixture's pass accepted drawn inside the calendar as written, read back against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Sources, every document the research read with its date and link")] = new Scoped(
            Verdict.Pass,
            "every document a written section of the fixture's pass cites listed once with its date and link, read back against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Sources, the figures checked and not used with the filing's first")] = new Scoped(
            Verdict.Pass,
            "a line the filing and the fetch state differently listed with the filing's figure, its concept and the day it was first filed before the fetch's, which the page draws, over constructed regions",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Sources, the line naming what is computed")] = new Scoped(
            Verdict.Pass,
            "the line naming what is computed closing the region over every arrangement, on the fixture's page and over constructed regions",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Sources, in the figures' place a line where every one agrees or no filing's facts are stored")] = new Scoped(
            Verdict.Pass,
            "where every line agrees within rounding and where no filing's facts are stored, each said in its own words in the table's place, over constructed regions",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, The ninety days after the night on one axis counted in days from it")] = new Scoped(
            Verdict.Pass,
            "the axis marked at the night and thirty, sixty and ninety days after it, an event sixty days after the night drawn on the sixtieth day's mark, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, a lane each for the company's results")] = new Scoped(
            Verdict.Pass,
            "the results' lane drawn first with a report on it, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, its ex-dividend date")] = new Scoped(
            Verdict.Pass,
            "the ex-dividend lane drawn second with an estimated date on it, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, the FOMC's decisions and the CPI's releases")] = new Scoped(
            Verdict.Pass,
            "the FOMC's lane and the CPI's beneath it, each with an event on it, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, each named at its lane's start")] = new Scoped(
            Verdict.Pass,
            "each lane's name set at its start, every name at one place across and the lanes top to bottom in their order, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, each event a dot on its day with its words beneath the pointer")] = new Scoped(
            Verdict.Pass,
            "each event a dot on its own kind's lane in the order of its day with its date and words as its title, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, an estimated date drawn hollow")] = new Scoped(
            Verdict.Pass,
            "an estimated date's dot marked estimated and filled with the surface under its hue's ring by the stylesheet's rule, over a constructed view",
            ByReadSurface),
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, A name with no event in the days says so")] = new Scoped(
            Verdict.Pass,
            "a view holding no event draws no timeline and no table and says no event of the name's or the market's falls in the days",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The dividend calendar refuses, or answers in a form that cannot be read")] = new Scoped(
            Verdict.Pass,
            "a refusing calendar stores nothing, removes none of the window's dates and is named on the calendar's row with the earnings stored, and an answer with no rows cannot be read",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A taken trade whose card's night or fill's session the store holds no bar for")] = new Scoped(
            Verdict.Pass,
            "with no bar for the fill's session the provisional fill stands and nothing ends, and with none for the card's night the fill is replaced and still nothing ends, worked by hand",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A hold running past the market events table's last date")] = new Scoped(
            Verdict.Pass,
            "a hold through 2028-01-05 names the CPI table's end of 2027-12-10 and not the FOMC table's of 2028-01-26, worked by hand, and the card of a night of 2027-09-24 draws the line, read back off Tonight",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Taken records")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Dividend readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Decision cards")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Rule records")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Card sector place")] = new Scoped(
            Verdict.Pass,
            "the market and sector line worked by hand over constructed sectors on both sides of the bottom place, a sector not ranked warning, and with the place moved in the settings block; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Card cover floor")] = new Scoped(
            Verdict.Pass,
            "the business line worked by hand over constructed quarters on both sides of the floor, a financial company and one filing no interest read as neither, and with the floor moved, the card's cover equal to the coverage's own at its floor; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Card held share")] = new Scoped(
            Verdict.Pass,
            "a report one session inside the held time warns, one a session past it inside the cap notes and one a session past the cap ticks, worked by hand off a constructed record, and with the share moved; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Card round trip")] = new Scoped(
            Verdict.Pass,
            "the liquidity and cost line worked by hand on both sides of the value and with the value moved, a rule with no stop read in per cent and not warned on; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A rule a pick's card names that has no record")] = new Scoped(
            Verdict.Pass,
            "a card over a store holding no rule record draws the dashed outline saying the rule has not been replayed, read off the rendered card, and its earnings line warns inside the cap",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No report date on file for a pick")] = new Scoped(
            Verdict.Pass,
            "a pick with no report on file warns on the earnings line saying so, over a constructed night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pick the night read nothing for")] = new Scoped(
            Verdict.Pass,
            "a pick with no member reading, no quarters and no sector warns on each line that reads them and names what is missing, over a constructed night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A rule that sets no stop")] = new Scoped(
            Verdict.Pass,
            "a sector heavyweights' buy reads its round trip in per cent of the buy and is not warned on it, over a constructed night",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Taken trades")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(LimitsTable, "Card position cap")] = new Scoped(
            Verdict.Pass,
            "37 shares and 99.90 at risk on 10,000 at 1 per cent over a stop 2.70 under a buy of 50.00, and 40 where the risk buys 200, worked by hand and read back off the card on the S&P 400's Tonight with the cap's line; the figure read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Card sector open trades")] = new Scoped(
            Verdict.Pass,
            "one open trade in Energy on the S&P 500 ticks and two warn on an S&P 400 card, the stock's own open trade, an ended one and one in another sector not counted, worked by hand and read back off Tonight; the figure read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "No account kept for a pick's card, or one that cannot be read")] = new Scoped(
            Verdict.Pass,
            "a card with no account file and with one that cannot be read draws its plan in prices and risks with the line linking the account page and no shares, and the account page draws empty with the cap it proposes, read off the pages",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A press on a pick's card the card refuses")] = new Scoped(
            Verdict.Pass,
            "each press without the page's own header, a fill at and under the stop, a card the store does not hold, a second open trade, Not taken after a night followed, a second exit and settings the page cannot keep each refused with the store's rows and the account file as they were",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The local model is not loaded or still loading when a pass reaches it")] = new Scoped(
            Verdict.Pass,
            "over the runtime's captured answers, a model not loaded is loaded at its profile's context and its load answered before the first call, another model loaded, of any kind, is unloaded first, a model listed is not loaded again and its first call alone carries the load's allowance, and a refused load, a load past its allowance and a model the runtime does not hold are the local model unavailable, a refused load's reason answered to the next call with nothing more asked and leaving every section of the lane unwritten",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The local lane's settings flag no model as the default or more than one")] = new Scoped(
            Verdict.Pass,
            "the shipped settings flag Gemma 4, moving the flag moves the model, settings flagging none or two, naming no profile, a flag neither true nor false, a flagged profile missing each value and a key the lane read before the profiles each read as naming what was read, which on a run leaves the lane calling no model: a fixture night whose queue was read from settings flagging two closes with the queue's row unavailable and naming the profiles, and a pass writes the paid lane's sections and leaves the local lane's absent with the line, while a key in a profile or at the lane still refuses the night",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "member readings")] = new Scoped(
            Verdict.Pass,
            "the fixture's replay stores one row for each of its four names on its night under the index, the three holding a bar read against figures worked from the captured bars outside the repository and the one holding none read over nothing, and the switches' row holding none of its readings",
            ByExpectations),

        // 15.3, the history for the sweeps: section 18's two rows on the funds' holdings.
        [CheckReach.Key(FailureTable, "A fund's holdings filing the history pull cannot read")] = new Scoped(
            Verdict.Pass,
            "over constructed answers, a filing the archive holds no document for and one for the trust's other fund are each named on the pull's line with why while the others are stored, the row saying partial, and a filing list that cannot be read stores nothing and says why",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A fund's holding matched to no provider code")] = new Scoped(
            Verdict.Pass,
            "over constructed answers, a holding matched by neither its ISIN nor its name is stored with no code, counted beside those matched by each key and named on the pull's line, and read as no member by the sweep history",
            ByExpectations),

        // 14.2, the pulls and the readings over them: section 17's five rows and section 18's four.
        [CheckReach.Key(LimitsTable, "Company value")] = new Scoped(
            Verdict.Pass,
            "a session reads the count of a sheet filed the day before it and not one filed the day after or on it, a split between a filing and a session moves no value while one after the counts were asked divides nothing, and a company paying dividends is worth what one paying none is at the same unadjusted close and count, by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sector on a session")] = new Scoped(
            Verdict.Pass,
            "the table counts the fourteen, eight, three and three, each named once; a moved member reads the sector it left on 2023-03-17 and the one it joined on the session after, a member the table does not name the sector filed on both, and a session before the eleven or a sector filed outside them none, by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Rank by company")] = new Scoped(
            Verdict.Pass,
            "two companies ranked on their counts as they stood and not today's, two classes of one company holding one place by the newest fifty sessions' dollars, a tie settled by the ticker and two listings with no CIK ranked apart, by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Revenue as first filed")] = new Scoped(
            Verdict.Pass,
            "over constructed filings a quarter is read as first filed and never as restated or as a later column, a fiscal fourth quarter as the year less its nine months under one concept and none across two, the earlier concept read where a filing states two and the spans at their edges; and the captured answers of a filer and a bank read the same way",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Archive requests")] = new Scoped(
            Verdict.Pass,
            "the revenue pull over a constructed feed waits a tenth of a second after each of its requests, two filers and six concepts twelve waits",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A name or a filer a companies, splits or revenue pull asks for is not served")] = new Scoped(
            Verdict.Pass,
            "over constructed answers a refused name and a name answered with a page that cannot be read are named with why and store nothing while the others are stored and the row says partial, for the companies pull, the splits pull and a filer the revenue pull asks",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A company filing no sector, no count with its date or no CIK")] = new Scoped(
            Verdict.Pass,
            "a company answered filing none of the three is stored with each field empty and named under each, sheets carrying no count or no filing date are counted unread, and a listing with no CIK ranks as a company of its own",
            ByExpectations),
        [CheckReach.Key(FailureTable, "One of the fourteen moves of 2023-03-17 filed in another sector or under another filer")] = new Scoped(
            Verdict.Pass,
            "the pull's reading of the table counts fourteen filed where they moved over answers that file them so, and with one filed in the sector it left, one under another filer and one not answered counts eleven and names the three in the table's order",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A filer stating its revenue under none of the concepts")] = new Scoped(
            Verdict.Pass,
            "a constructed filer answering no figure under any concept is named among those filing under none and stores nothing, beside each concept's filers and figures",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A spin-off or a merger the provider files as a split")] = new Scoped(
            Verdict.Pass,
            "each kind of plain split is read as one and four of the provider's spin-off and merger adjustments as none, a spin-off after a session divides no close while a plain split beside it does, and the splits pull counts the plain ones among those answered, by hand",
            ByExpectations),

        // 14.3, the sector heavyweights: section 17's four rows, section 18's four, the book's catalogue and matrix
        // rows, the three stores, and the pages' parts.
        [CheckReach.Key(LimitsTable, "Heavyweights' size cut")] = new Scoped(
            Verdict.Pass,
            "over constructed members a sector's largest by value are read once a company, the class that traded the more dollars holding it and the company past the cut left out, and over constructed nights the book ranks a sector on the counts filed before the session and not on one filed on it; the count read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Heavyweights' look-back")] = new Scoped(
            Verdict.Pass,
            "over constructed nights each return is the night's close over the close the look-back's sessions before, the sector's the mean of its members' own, a member with no return left out of it, and each lead worked by hand; the span read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Heavyweights' leaders")] = new Scoped(
            Verdict.Pass,
            "the largest lead above nothing in its trend is bought over a larger lead failing the trend gate, two leads of nothing buy none and two tied leads settle by the ticker, with the trend gate at its edges, by hand; the count read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Heavyweights' rebalance and exits")] = new Scoped(
            Verdict.Pass,
            "the first night of a month rebalances and the next does not, a month opening after a holiday and a month whose first night did not run among them, and over four constructed nights a holding is sold under its 200-day average, where it no longer leads at the next month's first, and at its last session as a member when it leaves the index",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member whose newest fetch files no sector")] = new Scoped(
            Verdict.Pass,
            "a member with no sector stands in no sector, its large value and lead buying nothing, over constructed members",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member whose newest fetch files no share count")] = new Scoped(
            Verdict.Pass,
            "a member with no value stands in its sector's mean and in no rank, a sheet filed on the night is not read on it and a fetch whose session the store no longer holds values nothing, by hand",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A sector holding fewer companies than the size cut")] = new Scoped(
            Verdict.Pass,
            "a sector of two companies ranks both and buys its leader, over constructed members and over constructed nights",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A stock holding too few sessions for its averages or its look-back")] = new Scoped(
            Verdict.Pass,
            "a stock without either average passes no trend gate and is sold by no average it lacks, and a member with no return stands out of its sector's mean, by hand",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Heavyweight book")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, indicators, reported quarters and companies it reads and the heavyweight nights and holdings it reads and writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Heavyweight book")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Index families")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, market series, calendar, companies, reported quarters, filed facts, from 20.4 the release documents, release readings and reading pins, gate results, filter versions, list rules, forward returns, family picks, market readings, member readings and switch readings it reads and the five index family stores, the index rule trades and the index heavyweight rule nights and holdings it reads and writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Index families")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Member reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, market series, calendar, indicators, reported quarters, companies and fundamental readings it reads and the member readings and switch readings it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Member reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Sweep answers")] = new Scoped(
            Verdict.Pass,
            "the class declares the sweep answers it writes and the run log it appends to and that it reads no store, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Sweep answers")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Heavyweight nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Heavyweight holdings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Member companies")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key("15.9 Name", "Held by the sector heavyweights")] = new Scoped(
            Verdict.Pass,
            "the line read off the page of a name the heavyweights hold, with the session it was bought on and its sector, and off the page of one they do not hold as nothing",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, after the setup families' cards on a night they drew the page's list, whatever the market check read")] = new Scoped(
            Verdict.Pass, "the card read off the page after the last family's card, and drawn with its holdings on a night the market check closed every swing list", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the family's rule in a sentence and the day its live rule registered with the variants kept beside it or the words saying it is provisional where no freeze registered it")] = new Scoped(
            Verdict.Pass, "the card's heading and its rule's sentence read off the page against the family's own, the day its live rule registered and its three variants over a register holding the freeze, and the provisional words over one holding none", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, one row a holding at the night's close")] = new Scoped(
            Verdict.Pass, "the rows read off the card against the holdings the store holds open at the night's close in both directions, one sold after the night among them and one bought after it and two sold by it not", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the sectors in order")] = new Scoped(
            Verdict.Pass, "the rows read off the card in the order of their sectors against the store's order", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, four tiles counting its holdings and the sectors of the eleven holding one and stating its return since the last rebalance beside the equal-weighted return of the funds of the sectors it holds over the same sessions and the sessions to the next rebalance")] = new Scoped(
            Verdict.Pass, "each tile worked by hand over a constructed book and its funds' closes, the book's return since the rebalance and its funds' equal-weighted return among them, read off the rendered card, and a book that has read no rebalance saying so in its third tile", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the holdings grouped by sector under each sector's heading with its fund and the fund's return over the look-back to the night")] = new Scoped(
            Verdict.Pass, "each holding read off the card under its sector's heading against its stored holding, each fund's return over the look-back worked by hand from its closes, and the S&P 500's funds named so on the S&P 400 and 600", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, each empty sector with why its book bought nothing there")] = new Scoped(
            Verdict.Pass, "each reason worked by hand from the book's rows of its last rebalance, none beating its fund, its leaders failing the trend gate and their beta under one, and the S&P 400's and 600's books saying they store no reading for a sector they bought nothing in", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the session it was bought on")] = new Scoped(
            Verdict.Pass, "each row's day read beneath the pointer off the card against the session its holding was bought on", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its lead over its sector at the rebalance that last read it")] = new Scoped(
            Verdict.Pass, "the stored lead read off the row in points with its look-back and the rebalance's day and its bar against the card's largest worked by hand, and a holding the rebalance stored no row for saying it is not read", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its close against its 200-day average")] = new Scoped(
            Verdict.Pass, "the night's close against its stored average in per cent worked by hand off the row, at or above and under each drawn by the book's own rule, and a holding with no bar tonight saying so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its return since bought")] = new Scoped(
            Verdict.Pass, "the return from the buy's close to tonight's worked by hand and read off the row, and a holding whose close is not read saying so", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, a pill saying whether it is still leading or lost its lead or is below its 200-day average read off tonight's closes by the rule's own functions and marked as information only")] = new Scoped(
            Verdict.Pass, "each standing worked by hand at the edges of its lead and its average, a lead of nothing losing it and a close a cent under its average below it, tonight's closes and the close a look-back before read from the bars and the kept bars where no refetch wrote the year since, read off the rendered card with its words beneath the pointer, and a design (b) book reading that it is not read for this design", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the stocks the last rebalance bought")] = new Scoped(
            Verdict.Pass, "the note read off the card against the holdings bought at the last rebalance on or before the night", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, each holding sold at it or since, with the session and why")] = new Scoped(
            Verdict.Pass, "a note a holding sold at the rebalance or since by the night, in the order sold, each with its session and reason, and none for one sold after the night", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the next rebalance's date")] = new Scoped(
            Verdict.Pass, "the first session of the next month whose stored year holds the live setting's need read off the card, November's 3rd after a Monday the 2nd whose year holds one close short, the month's own first session where its year holds them, and the calendar's own answer worked by hand over a holiday and the table's ends", ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, a line saying why where it holds none")] = new Scoped(
            Verdict.Pass, "a book that has read no rebalance draws the line saying so and no table", ByReadSurface),

        // 14.4, the context checks over the history: section 17's three rows and section 18's two.
        [CheckReach.Key(LimitsTable, "A print's revenue quarter")] = new Scoped(
            Verdict.Pass,
            "over constructed quarters a print reads its quarter as first filed and not as a later filing states it, against the same quarter a year before, at the span's last day and the day after, with a fiscal fourth quarter read as the year less its nine months on both sides and a year before a day off read where one eight days off and one of nothing are not, by hand; the spans read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Context ideas' test")] = new Scoped(
            Verdict.Pass,
            "an idea better than its rule in every year and listing on too few nights passes the test the drift's run reads and fails the one the pullback's reads, one listing on most nights passing both, and every drift idea reads the revenue",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "RSI fall order")] = new Scoped(
            Verdict.Pass,
            "the fall worked by hand from the high's session to the night, a night's first names kept by the fall over constructed listings and by the list's own order without it, and the rule the run reads being the pullback's base by the fall; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A drift print whose filer states no quarter the reading finds")] = new Scoped(
            Verdict.Pass,
            "a listing before its name's print and one of a name with no filer read no growth over a constructed history, the replay counting the listings reading one against all, and a listing reading none is left off by the filter and kept after every listing reading one by the order, in the drift's own order, over a constructed night",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pullback whose high session or night holds no RSI")] = new Scoped(
            Verdict.Pass,
            "a session holding no RSI and a high not found each read no fall, and a name reading none is kept after every name reading one in the list's own order, over a constructed night",
            ByExpectations),

        // 14.5, the heavyweights' sweep: section 17's row and section 18's two.
        [CheckReach.Key(LimitsTable, "Heavyweights' sweep grid")] = new Scoped(
            Verdict.Pass,
            "every combination of the dials read once with the provisional setting among them, each setting's neighbours one dial a step away, the rebalances of each period, a beta by hand and a fund's return in the members' mean's place, the walk by hand under each exit and a constructed history's report read back with no setting passing, its strongest settings and what could be tried next; the levels read off the document against the constants",
            ByExpectations),
        // 17.1, the five searches and the pulls' provider stop: section 17's five rows and section 18's one.
        [CheckReach.Key(LimitsTable, "Heavyweights' six settings a design")] = new Scoped(
            Verdict.Pass,
            "the six as the ruling registered them, twelve months' strength and a quarter's sessions worked by hand, each design's leaders read over a constructed sector at the look-back and at twelve months skipping the latest, the floors at their edges and luck over six; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Index second stage's added levels")] = new Scoped(
            Verdict.Pass,
            "the top quarter at three quarters of the range and a cent under, a breakout's first pullback to its level and a drift's first lower close each bought at that session's close over constructed series, the tenth session read and the eleventh not, and the market check closed on that session leaving no trade; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Mid cap drift's last two years")] = new Scoped(
            Verdict.Pass,
            "the two years' edge worked by hand over constructed years, each weighted by its trades and a year with none counted in neither, and the mid cap drift's run stating it beside the floors",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Mid cap pullback's half steps")] = new Scoped(
            Verdict.Pass,
            "the setting the brief names held by the extended grid, each dial's half steps worked by hand with the dry-up off on one side and the stop at the two options sharing an end, 17 neighbours each moving one dial, and each of three exits replayed at its edge over constructed closes; the figures read off the document against the constants",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Provider stop of a pull")] = new Scoped(
            Verdict.Pass,
            "the stop at a quarter of the allowance and a call past it, a bars pull's statement from its names and months read as its first line, and a companies pull past the stop refused with no request and no row; the figure read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A pull whose stated calls pass the provider stop")] = new Scoped(
            Verdict.Pass,
            "a companies pull of 2,501 names over a constructed store states 25,010 weighted calls and is refused before any request with the count, the stop and the word that goes past it, its feed asked nothing and no row written",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A rebalance the night's book stored that the heavyweights' replay reads differently")] = new Scoped(
            Verdict.Pass,
            "over a constructed store the replay at the provisional setting reads a rebalance the night's book stored as stored, and read at another look-back names each sector it reads differently, a stored session the history does not hold named too",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A heavyweight still held at the history's end")] = new Scoped(
            Verdict.Pass,
            "holdings bought on the last rebalance of a constructed walk carry no result, count in no year and stand in the count of those still held",
            ByExpectations),

        // 14.6, the freezes and registrations: section 17's two rows, section 18's two, the estimates fetcher's
        // catalogue and matrix rows, and the three stores.
        [CheckReach.Key(LimitsTable, "Heavyweights' registrations")] = new Scoped(
            Verdict.Pass,
            "the freeze writes the live rule and its three variants at one instant, refused whole by a second freeze and by a store holding one of the four, and over two constructed nights each variant is worked by hand beside the live rule on both sides of the setting it moves, each rule's book its own; the count read off the document against the code; and `read-surface` reads each rule's record back off the run page over constructed holdings",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Estimates raised")] = new Scoped(
            Verdict.Pass,
            "the current year's estimate read off the fixture's captured answer and off constructed trends at the newest current year, a level estimate not raised and one raised by a cent, and the revisions variant firing where the base fires on a raised estimate and on no other; the days read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The store's year holds fewer closes than a heavyweights' rebalance reads, or the rebalance reads no lead or no beta")] = new Scoped(
            Verdict.Pass,
            "over a store the night's own fetch cut to one session short of the twelve months' return, the book waits naming the sessions held and needed, sells and buys nothing and stores no row, and reads the session after; a setting's need worked by hand with a beta and without; every beta none over an index missing one close inside its window waiting and selling nothing; a month whose rows read no lead read again; and the S&P 400's book and a registered rule's waiting the same way",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A sector fund or the index holds no close for a heavyweights' rebalance night")] = new Scoped(
            Verdict.Pass,
            "over a constructed store whose night holds no close for one fund, every book reading the funds waits and stores nothing while the variant reading none rebalances, the row naming the fund, and the night after reads the rebalance",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The provider does not serve a member's estimates on the night")] = new Scoped(
            Verdict.Pass,
            "a member the constructed feed refuses is read as not raised, named on the fetcher's row and stores nothing, and a night run again asks for it again and for no member it holds",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Estimates fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the company financials feed it asks and the estimate readings it reads and writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Estimates fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Heavyweight rule nights")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Heavyweight rule holdings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),
        [CheckReach.Key(StoresTable, "Estimate readings")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md",
            ByMigration),

        // 14.8, the wider universe's first test: section 17's row and section 18's two.
        [CheckReach.Key(LimitsTable, "Wider universe test")] = new Scoped(
            Verdict.Pass,
            "the sweep history reads the 500 alone over its spans and the wider universe with today's members of the mid and small cap indices on every session, one the 500 never held a survivor, over a constructed store; each family's wider figures are judged against its own by the ideas' test, one passing waiting on membership as it stood and none passing dropping the widening; and every row and sentence giving a wider figure carries the survivors' words, read back off a constructed report",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A wider index's answer lists no member, or cannot be read")] = new Scoped(
            Verdict.Pass,
            "an answer carrying no components, the captured answer to the spans and one listing no code are refused, and a refused index stores nothing with its row saying why, over constructed feeds and the committed captures",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member of the S&P 400 or 600 a pull does not serve")] = new Scoped(
            Verdict.Pass,
            "a pull given a wider index asks its members today, stores the two served and names the third, over a constructed feed",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The labeller fails")] = new Scoped(
            Verdict.Pass,
            "a run refused before it asked anything writes its own row saying why and no row of the night's, and a labeller that stopped partway leaves the night's rows, listings and gate results as they were",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Paid model profiles")] = new Scoped(
            Verdict.Pass,
            "each shipped profile resolves from the shipped settings with its format, model, key and its provider's prices and dates, the one word a job names reaches the feed of that profile's format asking for that model, and the fixture's own models file holds its recordings to the profile they were made under whatever the shipped word says",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Paid model retirement warning")] = new Scoped(
            Verdict.Pass,
            "the checklist names a profile from thirty days before its date and not the day before, and never one whose provider publishes none, the thirty read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "A report named for its cost")] = new Scoped(
            Verdict.Pass,
            "the checklist names a pass whose calls sum past the amount with its stock and cost and not one summing to it exactly, the amount read off the document against the constant",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Risk kinds")] = new Scoped(
            Verdict.Pass,
            "every kind the row lists is accepted for an event risk, a kind outside them refused naming it and two event risks of one kind refused, over constructed answers, the kinds read off the document against the constant",
            ByAdmissibility),
        [CheckReach.Key(LimitsTable, "Sector sites")] = new Scoped(
            Verdict.Pass,
            "a site joins with an admitted page about a declined industry at the density the pass hands a page at, and not with a refused page, one just below the density, one about an industry the sector did not decline or another site's page, over constructed results, the page count read off the document against the constant",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Section review")] = new Scoped(
            Verdict.Pass,
            "a review off as shipped, and when named asked over the fixture's pass with the pass's own draft handed back, writing no section row, standing its calls under the review's round and drawn beside the pass's drafts, the count read off the document against the shipped setting",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Section trial")] = new Scoped(
            Verdict.Pass,
            "a trial over the fixture's pass writes no section row, records its own model and the pass's draft it was asked beside, stands its calls under the trial's round once each on the run, left out of the report's priced calls, and asks nothing on the report past the count it names, the count read off the document against the shipped setting",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A paid job's profile names a key the secrets file does not hold, the job stops before it fetches or asks anything and no other profile answers for it; a research pass writes the plain line saying which profile and which key as its own run log row, which the drain settles the request under as refused")] = new Scoped(
            Verdict.Pass,
            "with DeepSeek's key held and Claude's not, the research job naming Claude is refused in the line naming the profile and the key's path, no settings are resolved for another profile, and the pass's own row carries the line with no call and no spend, under which the drain settles the request refused",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A paid job's profile names a key the secrets file does not hold, the run page's stages that failed name the pass in the line's own words")] = new Scoped(
            Verdict.Pass,
            "a refused pass's row, a record carrying its reason, is drawn among the stages that failed in that reason's words, read off the rendered region, and a stage whose record carries no reason keeps its detail",
            ByReadSurface),

        // 12.5's correction on the operator's rulings of 2026-09-29: the sweep history, the sweep's figures and
        // the chunk that fails twice.
        [CheckReach.Key(CatalogueTable, "Sweep history")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and that it writes none, and the declaration matches this row, its matrix row and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Sweep history")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Sweep grid")] = new Scoped(
            Verdict.Pass,
            "the grid's counts are the ones its axes make, the walk keeps the picks the pages' open trade rule keeps over the same listings, every setting's summary is the record read in full with the rule inside over constructed candidates, the first stage's viable count and median edge are the ones every coarse setting read directly gives, and the strongest distinct rows skip a tie and rank a design with too few viable settings below every other",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep starting point")] = new Scoped(
            Verdict.Pass,
            "over landscapes worked by hand depth is the fewest single steps on any dial with the ends the grid does not limit, the leaders are in edge order and the deepest is proposed with ties to the edge and to the live rule, a leader trailing the live rule in a recent year is passed over, a record one year carries is refused, across the designs the deeper within the margin is chosen and a deeper one outside it is not, and the report says the results read better than the market was a tenth over the threshold and not at it",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep variants")] = new Scoped(
            Verdict.Pass,
            "each of the four tests refuses a variant on its own on the edge and passes it at its edge, and the live design's structural neighbours are twenty-three",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep run")] = new Scoped(
            Verdict.Pass,
            "over a clock the run's own wait moves the run pauses at the window's edges and not a minute before, goes on two polls after a night lets its lock go and after a drain's, gives up a night that never came, a run stopped after a chunk goes on from the next and holds what an unstopped run holds, a run's folder is named by its instant with the newest report found, and a finished run or another build's is refused",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep edge")] = new Scoped(
            Verdict.Pass,
            "the benchmark is worked by hand over three members under both exits with the edge read from it and none where a series runs out, the walk keeps one open trade a stock as the pages' rule does with the boundary by hand, and over constructed closes the stepped plan's result is its return over the risk its plan stated, a trade run out of sessions is counted at its last close as the benchmark's walk counts it, a plan bought at the close is counted on its own fill, and a record is stated again without its five largest results by size with each kind of plan's results counted beyond the bound",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep conditions")] = new Scoped(
            Verdict.Pass,
            "each condition's reading is worked by hand at its edge over constructed bars, a setting is kept at six years and two recent and not at five or one, a condition survives on six designs and not five with both its settings carried as a dial, and every survivor is crossed on and off at its middle",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep point in time")] = new Scoped(
            Verdict.Pass,
            "over the fixture's two-night store every name-session is rebuilt with the night's own components and found the same, a seed difference constructed is named, the sample draws its counts and adds the live list's, and Wilder's averages over a window match the indicator series' own",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Sweep search")] = new Scoped(
            Verdict.Pass,
            "over landscapes worked by hand the sample covers every value of every dial equally under one seed, depth reads a grid end and an end the grid does not limit, the refinement takes the deepest move and stops when none is deeper, a grid end is looked beyond with the proposal moving into it, a dial's own end is named as a limit, and the slices hold every other dial at the starting point",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Ideas on the base")] = new Scoped(
            Verdict.Pass,
            "the touched stop is worked by hand at the stop, at an open under it and on a day holding both, the trailing stop holds the plan's stop until the trail passes it and is never lowered, the best three are taken after the open-trade rule in the list's order, each switch is read on its own session's close, breadth, new highs and lows and a market series are read over constructed members and a calendar, the base's picks are read at each idea's setting, exit and switch, and the new exits' benchmark is worked by hand over three members",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Ideas test")] = new Scoped(
            Verdict.Pass,
            "the yearly test passes at six of eight with two of the last three and fails one short of either, each floor at its edge, a market switch is judged on the year's total with a night off counting nothing, the ideas that pass are combined and added in order of their gain where the whole fails, and the report states the tries against the 34 of 256 luck passes and the share of near stops beside each edge",
            ByExpectations),
        [CheckReach.Key(FailureTable, "An ideas' run in which no idea passes")] = new Scoped(
            Verdict.Pass,
            "where no idea moves the base none passes, the starting point is the base holding no idea and its figures are the base's, and the report says no idea passed; where the base fails against today's rule the starting point is today's rule and the base stands first among the variants",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A market series missing on a session an idea reads")] = new Scoped(
            Verdict.Pass,
            "a session the VIX misses fails both of its switches that night and the falling switch ten sessions on, an index session missing leaves its averages unread while it sits in their window, a day the calendar does not hold is passed over, and a store holding no market series says so in the report",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Sweep point in time")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and that it writes none, and the declaration matches this row, its matrix row and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Sweep point in time")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FailureTable, "The point-in-time check finds a difference")] = new Scoped(
            Verdict.Pass,
            "a seed difference constructed on one name's bar is found and named with both figures, and the page a stopped run writes lists it and proposes nothing",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A sweep candidate with no sector label")] = new Scoped(
            Verdict.Pass,
            "a name with no sector is ranked in no sector and reads no rank, a sector condition that is on fails it, and one that is off passes it",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A stepped plan filled nearer its stop than the stop setting's floor")] = new Scoped(
            Verdict.Pass,
            "a stepped plan filled a twentieth of a typical move over its stop is listed and counted as no trade at a floor of half a move, with nothing entered and no result, and one filled at the floor is entered with its return over the risk its plan stated",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A chunk of the sweep fails twice")] = new Scoped(
            Verdict.Pass,
            "a chunk failing once is tried again and goes on, one failing twice stops the run with the chunk and the error recorded and the page it writes naming both and proposing nothing, and a run stopped after a chunk goes on from the next",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Spend cap reached, research pauses for the period")] = new Scoped(
            Verdict.Pass,
            "at the day cap and at the month cap on its own the shipped spend cap refuses before the call, the recorded model is asked nothing, the refusal is a row carrying no call and no spend, and the period it names ends at the next UTC midnight or the first of the next UTC month",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Spend cap reached, the name says research is paused and when it resumes")] = new Scoped(
            Verdict.Pass,
            "a name page over a store whose run log reaches a cap draws one line saying research is paused, naming the cap and the instant it resumes in the words the cap refuses a call with, read back off the markup, and draws none below the cap",
            ByReadSurface),
        [CheckReach.Key("15.10 Run", "Research and spend, from 19.7 what research spent on the night's day and in its month against their caps")] = new Scoped(
            Verdict.Pass,
            "from 19.7 the research card's operations state what research spent on the night's UTC day and in its month to that day beside both caps, each read back off the markup against sums of the run log by a query of the test's own, over rows either side of both edges",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Research paused, one line saying that research is paused and when it resumes")] = new Scoped(
            Verdict.Pass,
            "a name page over a store whose run log reaches a cap draws one line saying research is paused and the instant it resumes, the day cap and the month cap each on its own, read back off the markup against sums of the run log by a query of the test's own, and draws none below both caps",
            ByReadSurface),
        // 6.6, the prose writer. The component, the two regions of the name page a
        // written section first reaches, and the parts of section 18's two local
        // lane rows this checkpoint can draw, each over the recorded model.
        [CheckReach.Key(CatalogueTable, "Prose writer")] = new Scoped(
            Verdict.Pass,
            "the class declares the facts it reads, the research store it reads and inserts into, the run log it writes and the local model it calls, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Prose writer")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is where the writer reading no source document is a claim: the documents a section rests on are handed to it by the component that fetched them",
            ByAccess),
        [CheckReach.Key("15.9 Name", "How it got here, the cause of each where research has been written")] = new Scoped(
            Verdict.Pass,
            "a name whose cause section the shipped checker accepted over the recorded model draws that section's sentence in the row of the one move it names, with the date and model read back off the markup against the store, and from 18.3 the served page draws it as research's cause with its source named, every other row taking its cause in the stated order",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, each move numbered as the chart numbers it")] = new Scoped(
            Verdict.Pass,
            "each stored move is numbered on the chart on its last session by its rank, its circle linking to its own row, read off each fixture name's served page against the store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, otherwise each move's cause taken from the labelled stories published inside it with the results and filings inside it beneath them")] = new Scoped(
            Verdict.Pass,
            "a move holding a labelled story published after its base close and by its last close takes the stories, newest first, an opinion piece and a story on either side of the window left out, with the results and filings inside it beneath them, worked over constructed instants and read off a served page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, or from those results and filings alone")] = new Scoped(
            Verdict.Pass,
            "a move holding no labelled story takes the results whose reaction falls on its sessions and the filings filed on them, read off a served page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, or said to be found in neither")] = new Scoped(
            Verdict.Pass,
            "a move holding none of the four says no cause was found in the stored news or filings, read off a served page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, the source of each cause named beside it")] = new Scoped(
            Verdict.Pass,
            "each row's source cell names research with its day and model, the news labeller's labels, the earnings calendar, the SEC's archive or neither, by the cause each row took, read off a served page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How it got here, a line stating when the first and the newest labelled story were published")] = new Scoped(
            Verdict.Pass,
            "the line names the first and the newest labelled story's days, and a name with no labelled story says so, read off a served page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The case for and the case against")] = new Scoped(
            Verdict.Pass,
            "the section is drawn a claim to a row under its two labels over a store the recorded model wrote in the parts it is asked for, each case its own paragraph cut at its sentences and read back against the stored prose by a query of the test's own, eight rows each counted by hand off the recording; one paragraph whose case against opens mid-way is cut where it opens, a third paragraph is read in the case it was set in, and prose opening on neither case is drawn a claim to a row with no label",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "How far each band is")] = new Scoped(
            Verdict.Pass,
            "each band's row states the gap from the stored close to that band's nearer edge over the name's own newest typical move, read back off the markup against a computation of the test's own from queries of its own, with a close inside a band stating no distance rather than the gap to one of its sides; and from 18.3 each row of the ladder figure states the same gap, at the quote's price in the session",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Level evidence")] = new Scoped(
            Verdict.Pass,
            "the rows run from the highest band to the lowest with the close between the resistance and the support, read off the fixture name's page and off constructed bands worked by hand; each band's line counts its swings and visits by kind with the first and last dates or the one date they share, names an average and a shelf by kind with no date, a band of the 200-day average alone included; and each strength carries a bar three pixels a point beside a key saying what a point is",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "The risks as parts")] = new Scoped(
            Verdict.Pass,
            "the section is drawn as a table of four rows over a store the recorded model wrote in the parts it is asked for, each risk beside what would confirm it and each row its own paragraph read back against the stored prose by a query of the test's own, and constructed prose every part of which confirms apart draws the same table; over prose whose parts do not all confirm apart the parts are cut where it says a risk starts with what would confirm each set beneath it and the run before the first cut opening the first part, the parts joined back up asserted to be the prose as it was written; a section saying nowhere that a part ends is drawn a claim to a row, and a section of another name written in the same shape draws no part at all",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Contents")] = new Scoped(
            Verdict.Pass,
            "the contents is read against the regions the page drew in both directions, so neither a region nobody can reach nor an entry pointing at nothing passes, with the numbering contiguous from where a reader starts and the contents standing above the first region it names; and the page's script is read to follow a link whose address is not a screen's to its place on the page below the masthead, where a screen's own address still opens that screen",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "Sections left out")] = new Scoped(
            Verdict.Pass,
            "a section the checker left out and one the newest pass did not write each draw one line naming every rule that refused them, with what the checker extracted beside each rule and the draft's own sentence never drawn, repeats collected under their rule, read over the reasons the shipped checker composes for prose written to break each rule in turn, and a reason carrying no second refusal drawn as it was stored",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold, the pass is refused before it starts")] = new Scoped(
            Verdict.Pass,
            "at a context the release's prompts cannot fit, the three sections carrying it are refused while the section that fits is asked, and none of the three reaches the model although a recording answers each, so the refusal came before a call rather than after one failed",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold, the run log names the section and the reason")] = new Scoped(
            Verdict.Pass,
            "the prose stage's run log row names each refused section with the estimate and the context it was refused against, read off the stored detail",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold, the section is absent as usual")] = new Scoped(
            Verdict.Pass,
            "a refused section has no stored row, the name page draws no written section for it, and the line it does draw carries the reason the run log stored",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The local model is unavailable, the sections in the local lane are left unwritten")] = new Scoped(
            Verdict.Pass,
            "a runtime with nothing listening leaves every section in the lane unwritten after one call, stores no row and records the pass as unavailable, through the shipped feed over a transport that refuses",
            ByExpectations),
        [CheckReach.Key(FailureTable, "The local model is unavailable, the local-lane sections absent with their reason")] = new Scoped(
            Verdict.Pass,
            "each section the pass could not write is drawn on the name page with the reason the writer recorded, read back off the markup against the stored run log detail",
            ByReadSurface),
        // 6.5, the staleness judge. The component, section 17's trigger row, and
        // figure 12.1's three questions, each over the fixture's own dates.
        [CheckReach.Key(CatalogueTable, "Staleness judge")] = new Scoped(
            Verdict.Pass,
            "the class declares the research store, facts, calendar, news pulse and fundamentals it reads and the run log it writes, and no feed, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Staleness judge")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, which is where the judge's writing nothing but the run log is a claim",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Research staleness triggers")] = new Scoped(
            Verdict.Pass,
            "one test per trigger, each with the case that must not fire beside the case that must, the news window's floor, multiple and baseline read off this row against the constants the rules use, and a spike dated by the session its run began so a story over several days does not fire twice",
            ByExpectations),
        [CheckReach.Key("Figure 12.1", "Is there a research record?")] = new Scoped(
            Verdict.Pass,
            "a name with no accepted section is answered as missing rather than as stale, with every trigger firing, and a name whose sections only ever fell back is missing too",
            ByExpectations),
        [CheckReach.Key("Figure 12.1", "Does it still stand?")] = new Scoped(
            Verdict.Pass,
            "the shipped judge over the fixture's own stored filing, earnings date and facts night reaches the verdict the staleness expectation worked out by hand for each of four sections, and each trigger is attributed to the sections it reaches",
            ByExpectations),
        [CheckReach.Key("Figure 12.1", "All four no")] = new Scoped(
            Verdict.Pass,
            "a record whose sections were all written after every event stands, and the judge's own run log rows record no request, no model call and no spend, over a class that declares no feed and takes no client",
            ByExpectations),
        // 6.4, the claim checker. The component and its two tables' surfaces, the
        // limits row and the two expected rejections, and figure 12.1's two boxes.
        [CheckReach.Key(CatalogueTable, "Claim checker")] = new Scoped(
            Verdict.Pass,
            "the class declares the research store and the theme store it reads and updates, the facts and source documents it reads, and the declaration matches this row, repaired at 6.4 to name the theme store, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Claim checker")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Claim rejection")] = new Scoped(
            Verdict.Pass,
            "a figure the facts file does not hold and a sentence naming no stored document are each refused over a replayed store, the retry is asserted to be one over six consecutive refusals read off the stored rows, and a section refused twice is left out with both attempts' offending text kept",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "a poisoned paragraph")] = new Scoped(
            Verdict.Pass,
            "the committed paragraph with one figure the facts file does not hold is refused naming exactly that figure, beside the same paragraph with the figure restored, which is accepted",
            ByAdmissibility),
        [CheckReach.Key(FixtureTable, "an unsourced claim")] = new Scoped(
            Verdict.Pass,
            "the committed paragraph whose second sentence names no document is refused naming that sentence, and a sentence citing a stored row admissibility refused is refused as well, because stored is not enough",
            ByAdmissibility),
        [CheckReach.Key("Figure 12.1", "Check every claim")] = new Scoped(
            Verdict.Pass,
            "a number is checked against the facts file of the day the section was written, a claim against a stored and admitted document, and a section failing twice falls back rather than being retried a third time, each over the store",
            ByAdmissibility),
        [CheckReach.Key("Figure 12.1", "Store it")] = new Scoped(
            Verdict.Pass,
            "the checker moves a pending section and changes no column but the status and the reason, every earlier version is kept, and the update statement's own column set is read against SCHEMA's declaration",
            ByAdmissibility),
        [CheckReach.Key("15.10 Run", "Stale and failed, sections that fell back")] = new Scoped(
            Verdict.Pass,
            "the sections the shipped checker left out on the night are read back off the region's markup with whose each was and the reason it stored, a theme's beside a name's, and one that fell back on another day is not drawn",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "Claim checker rejects twice")] = new Scoped(
            Verdict.Pass,
            "a section the shipped checker refused twice is absent from the name page with one line carrying the reason and the figure, and a section still waiting on its retry is drawn as neither written nor left out",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A pass finds no admissible source for a section")] = new Scoped(
            Verdict.Pass,
            "a section whose source list holds nothing admitted falls back on its first check and is absent from the name page with one line saying no admissible source was found, read back off the markup",
            ByReadSurface),
        // 6.4, the research store and the theme store. Their columns against
        // SCHEMA, the theme table written out rather than described by
        // difference, and the status guarded by the store itself.
        [CheckReach.Key(StoresTable, "Research store")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, the reason is asserted to be the only column admitting null, and a status outside the four SCHEMA declares is refused by the store rather than by the checker",
            ByMigration),
        [CheckReach.Key(StoresTable, "Theme store")] = new Scoped(
            Verdict.Pass,
            "the table's columns are asserted against SCHEMA.md, which wrote them out at 6.4 rather than describing them as the research table's with a subject renamed, and the store refuses a status it does not declare as the research table's does",
            ByMigration),
        // 6.3, the source documents store. Its columns against SCHEMA as every
        // other table's are, plus the two that admit null, which is the first
        // table here where nullability carries a property rather than being a
        // detail: a refusal is kept as a row with no body, and one of the things
        // a document is refused for is carrying no publish date.
        [CheckReach.Key(StoresTable, "Source documents")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, and exactly two of them are asserted to admit null in both directions, being the date a refusal for a missing date has to record and the body a refusal never carries",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Fundamentals fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares both feeds and the stores it touches, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fundamentals fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FailureTable, "Filing not yet parsed for a name")] = new Scoped(
            Verdict.Pass,
            "the numbers section is drawn over a store the fetcher filled and read back off its own markup, over a name whose archive was read and a name whose was not: the segment table and the guidance are drawn for the first and marked absent for the second with the reason the row states, and no cell anywhere in the section is drawn empty",
            ByReadSurface),
        [CheckReach.Key("Figure 12.1", "Computed sections appear")] = new Scoped(
            Verdict.Pass,
            "the name route serves the computed sections from the nightly store for a name holding no filing at all, and the numbers section says so rather than delaying the page or drawing an empty table",
            ByReadSurface),
        [CheckReach.Key(StoresTable, "Calendar")] = new Scoped(
            Verdict.Pass,
            "the table's columns and types are asserted against SCHEMA.md, including the timing column that replaced the status 4.0 invented",
            ByMigration),
        [CheckReach.Key(CatalogueTable, "Calendar fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the feed and the stores it touches, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Calendar fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(NightlyRunSteps.Heading, "Fetch the index's dated events for the horizon, one request, and store what the provider files (see: A calendar event is fetched once for the whole index, and the calendar holds provider events only), and each member's declared ex-dividend dates over the 21 sessions after the night, one request a session (see: The night asks the dividend calendar for each of the next 21 sessions, one request a session).")] = new Scoped(
            Verdict.Pass,
            "the night runs it after the corporate actions and before the per-name work, and the feed's own count is one for the window whatever the universe size",
            ByNight),
        // 6.1, the fundamentals. Two rows, because the captured payload is an
        // input and the twelve filings one fetch keeps of the fourteen it holds
        // are an expected output, and one test reads the capture against the
        // store, which is what reaches both.
        [CheckReach.Key(FixtureTable, "fundamentals")] = new Scoped(
            Verdict.Pass,
            "the four captured payloads are parsed and the store is diffed against what the rules produce over them: the filing date read as the filing date rather than the period it covers, the quarter the provider files no filing date for counted and not stored, and money taken from both of the two forms one payload sends it in",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "stored filings")] = new Scoped(
            Verdict.Pass,
            "twelve of the fourteen filings each capture holds, asserted to be the twelve most recent by filing date, with the margin divided by the test rather than read from the expectation, the three as-of-the-fetch parts asserted to sit on the newest filing alone, and the company financials provider asserted never to be named as the source of a part the archive supplies",
            ByExpectations),
        // 6.2, the archive. One row rather than two: the captured archive responses
        // fall under the fundamentals input row, which has said since 0.7 that it
        // holds the provider payload and the filing extracts as they stood on the
        // fixture date, so the input half was named before either existed.
        [CheckReach.Key(FixtureTable, "archive extracts")] = new Scoped(
            Verdict.Pass,
            "the store is diffed against what the archive's own rendering rules produce over thirteen captures: the report the route chose and how many it read to choose it, the scale applied by the test rather than read from the expectation, two groups sharing a label kept as two, a row stating its own unit left out of the scale, the guidance located for one filer and not for the other and stored as the passage either way, and the balance-sheet fact kept although the archive sends it no start date",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "calendar")] = new Scoped(
            Verdict.Pass,
            "the captured response is diffed against what the rules produce over it, read off the file by hand before the fetcher was run: three events inside the window, two stored, and one refused for a name the index does not hold",
            ByExpectations),
        [CheckReach.Key(FailureTable, "Earnings date missing, the calendar")] = new Scoped(
            Verdict.Pass,
            "two of the four fixture names have no row over the window, and the page states that the date is not on file rather than drawing a blank",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "ladder")] = new Scoped(
            Verdict.Pass,
            "the trend state and the tranches of all four names are diffed against a set derived from the rules outside this repository, with the averages, the last two swings of each kind and the band each stop comes from stated beside the answer so a disagreement is traceable to an input",
            ByExpectations),
                [CheckReach.Key(FailureTable, "A gap in one name's series, level and plan sections")] = new Scoped(
            Verdict.Pass,
            "a name whose series was refused holds no bars, so it has no bands and no plan, and both sections state the absence rather than drawing nothing, with a name whose series was not refused carrying both over the same run",
            ByGap),
        [CheckReach.Key(FailureTable, "A gap in one name's series, typical earnings move and long view")] = new Scoped(
            Verdict.Pass,
            "the page history reader over a store whose one name's year holds a hole writes neither row for it and names the gap on its run log row while the other name carries both, and rows that name kept from an earlier night are removed; its page's two lines say none is stored for a name whose year holds a hole",
            ByGap),
                [CheckReach.Key(LimitsTable, "Earnings horizon")] = new Scoped(
            Verdict.Pass,
            "the second book is keyed to the next report the calendar holds, an ex-dividend date beside it no key, a name with none produces no setups and says why, and every setup carries a trigger, an entry, a stop and a target with each figure stated on the page as a proposal; and earnings soon fires on the sessions the exchange calendar counts to that event, asserted through the shipped builder over a store holding no bar after its night at the night itself, the twentieth session, the twenty-first, across the year-end closures, forty sessions out and past the closure table's end, with the fixture's two dated prints recomputed from the calendar against counts walked by hand",
            ByExpectations),
        // 8.1, the setup horizon counted from the entry.
        [CheckReach.Key(LimitsTable, "Setup resolution")] = new Scoped(
            Verdict.Pass,
            "a setup starts on the first close at or below its entry zone's top edge and resolves as a win, a loss, unresolved at the cap or never entered, each asserted over the cases the forward returns expectation works by hand, with the cap counted from the listing, a target past the cap left unresolved on the cap's own session and the return measured from the entry close; the filler stores those cases from the plan a listing carries, scores a setup still in play with its plan scaled by the listing session's adjustment over cases restated by a dividend and a split, and keeps a decided row when the bars it was scored on leave the store",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Tranches, exits")] = new Scoped(
            Verdict.Pass,
            "at most three tranches and at most five exits over four names, and an exit within two typical days' moves of the blended entry is listed and not traded with its reason on the row rather than omitted",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Tranche eligibility")] = new Scoped(
            Verdict.Pass,
            "a support band whose low edge is below the close carries a tranche and keeps its full width where it straddles, and a band anchored on an average alone carries none and is still the stop of the tranche above it, asserted over the fixture and over a constructed band",
            ByExpectations),
        [CheckReach.Key(FailureTable, "No band is eligible to carry a tranche")] = new Scoped(
            Verdict.Pass,
            "a name whose only support band below the price is anchored on an average produces no tranche and a plan saying so, told apart from a name with no support band below the price at all",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A name whose trend state cannot be classified")] = new Scoped(
            Verdict.Pass,
            "each missing input is induced over constructed input and produces the fourth state naming what was absent, and the row is still written with its plan carrying the reason",
            ByExpectations),
        
        [CheckReach.Key(FixtureTable, "indicators")] = new Scoped(
            Verdict.Pass,
            "every name, session and indicator carries a row, the averages match arithmetic done over the committed bars outside this repository, and an indicator without its window is null with the bar count that explains it",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Chart averager")] = new Scoped(
            Verdict.Pass,
            "the class declares the bar store and the pulled bars it reads and the chart averages and run log it writes, which is what its row says in words, and the declaration matches its matrix row cell by cell",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Chart averager")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the pulled history's read among them",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Indicator engine")] = new Scoped(
            Verdict.Pass,
            "the class declares the bar store it reads and the indicators it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Indicator engine")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included, against the row contradiction K repaired at this checkpoint",
            ByAccess),
        [CheckReach.Key(FixtureTable, "swings")] = new Scoped(
            Verdict.Pass,
            "every swing the committed bars carry is diffed against a set found outside this repository, with the session that would be a swing at two bars each side and is not one at three named so the lookback is asserted rather than agreed with",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Swing lookback")] = new Scoped(
            Verdict.Pass,
            "the number the row states is read off the row against the constant the finder uses and against the lookback the expectation was derived at, and the diff is run over a fixture holding a session the two lookbacks disagree about",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Swing finder")] = new Scoped(
            Verdict.Pass,
            "the class declares the bar store it reads and the swings it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Swing finder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FixtureTable, "volume profile")] = new Scoped(
            Verdict.Pass,
            "the whole profile is diffed against bands found outside this repository, the shares in them are asserted to sum to the window's total read back off the bar table, and one session's spreading is checked against the overlaps its own range makes with the bands it covers",
            ByExpectations),
        [CheckReach.Key("15.5 The mark vocabulary", "Volume profile")] = new Scoped(
            Verdict.Pass,
            "the profile is drawn against the price axis the chart computed, asserted by the two marks declaring the same axis, by the topmost band sitting where the chart puts that price rather than at the top of its own pane, and by the same bands moving when a different axis is given",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Volume profile builder")] = new Scoped(
            Verdict.Pass,
            "the class declares the bar store it reads and the profile it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Volume profile builder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(FixtureTable, "levels")] = new Scoped(
            Verdict.Pass,
            "every band, every member and every score is diffed against a band set built outside this repository from figure 9.1's five steps, with the edges asserted to be the anchors alone so a touch cannot widen one",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Level window")] = new Scoped(
            Verdict.Pass,
            "the sixty sessions are the population the bands, the swings and the profile are all built over, asserted as the same window in the diff of each",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Band merge distance")] = new Scoped(
            Verdict.Pass,
            "the fraction the row states is read off it against the multiple the builder merges at, each current member's distance in the expectation is that multiple of the average true range the store holds at its as-of session, at a price's four places, and no two stored bands are closer to each other than that distance but the parts of a chain split for its width, every run of which spans more than the widest a band may be, two runs in the fixture counted in advance",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Band width")] = new Scoped(
            Verdict.Pass,
            "the multiple the row states is read off it against the one the builder splits at, no stored band of the fixture is wider than that multiple of the average true range the store holds at its as-of session, and constructed chains either side of the width and exactly at it split where the row says, at the widest gap and the lower of two equal ones",
            ByExpectations),
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the level bands")] = new Scoped(
            Verdict.Pass,
            "the bands are drawn behind the candles rather than over them, asserted by position in the markup, each carrying its role in words as well as in one of the two hues those roles own",
            ByReadSurface),
        [CheckReach.Key(CatalogueTable, "Level builder")] = new Scoped(
            Verdict.Pass,
            "the class declares the stores it reads and the levels it writes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Level builder")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key("15.5 The mark vocabulary", "Momentum panel")] = new Scoped(
            Verdict.Pass,
            "relative strength is drawn on an axis of its own and the three convergence readings on one, each axis with one neutral rule across it counted off the rendered markup, relative strength's edges at 70 and 30 drawn and named, and each rule's value read from the arithmetic that defines the reading rather than chosen by the mark",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "Fewer than 200 bars for a new index member, nn bars")] = new Scoped(
            Verdict.Pass,
            "an average with no value anchors no band, so the level summary table names it in its own row with the bar count that explains it, and the row is absent where nothing is absent rather than standing as a permanent caveat",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Volume shelf threshold")] = new Scoped(
            Verdict.Pass,
            "the figure is measured against the candidates either side of it across all four fixture names: at one even share it names most of the chart, at three it leaves three of the four with no shelf at all, and at two every name has one and it is a small minority of bands holding a fifth to a half of the period",
            ByExpectations),
        [CheckReach.Key(CatalogueTable, "Bar fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the bulk feed it reads and the stores it touches, including the retention delete SCHEMA now declares, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Bar fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(LimitsTable, "Model calls in the nightly run")] = new Scoped(
            Verdict.Pass,
            "zero on every stage a whole recorded night wrote, read off the run log, nothing spent on any row and no queue row among them, and the night's composition reaching no lane an open reaches, the local model's among them, read off what the components it constructs declare",
            ByCost),
        [CheckReach.Key(LimitsTable, "Per-name network calls in the nightly run")] = new Scoped(
            Verdict.Pass,
            "the night is run twice over universes of three members and two, and the request count is one in both, so it is shown not to grow with the population rather than measured once; a recorded night at one rule version and at the fullest register the bound admits makes the same requests on every step and none on the version step, counted off the feeds and put on the step each was made on; and a suspect name whose refetch keeps failing is measured night by night against a sequence derived from the decision, one request on its action's night and on each retry night and none once its retries are spent, with the figure the row states held to the constant",
            ByCost),
        [CheckReach.Key(FailureTable, "Bulk price feed unavailable, run log")] = new Scoped(
            Verdict.Pass,
            "a night whose feed does not answer stores nothing, leaves the bars it already held exactly as they were, names the step and exits non-zero, and the run log carries the step and the reason as a failed row that the run page's stale-and-failed region draws",
            ByNight),
        [CheckReach.Key(FailureTable, "A feed answers with a session other than the one asked for")] = new Scoped(
            Verdict.Pass,
            "a payload carrying a session other than the requested one is refused inside the feed, naming both dates, and the stored series is unchanged",
            ByNight),
        [CheckReach.Key(FailureTable, "A feed answers with none of the index in it")] = new Scoped(
            Verdict.Pass,
            "a payload carrying nothing for any current member is refused by the fetcher before the transaction opens, and one short of some but not all is stored for the rest with the count carried out of the stage",
            ByNight),
        // Added at the phase 5 sign-off, when the unnamed refusal 5.7 read as
        // the provider serving something other than prices turned out to be one
        // fund's fractional volume refusing the whole exchange's file.
        [CheckReach.Key(FailureTable, "A feed answers with a row the reader cannot read")] = new Scoped(
            Verdict.Pass,
            "a night over the captured file with a fund's fractional volume added outside the index stores every member, and the same volume on a member's own row refuses the night at the fetch step with the ticker and what arrived, leaving the stored bars as they were",
            ByNight),
        // Added at the phase 5 sign-off with the bulk catch-up.
        [CheckReach.Key(FailureTable, "A session the night finds missing")] = new Scoped(
            Verdict.Pass,
            "a night run over a store whose last night was two sessions back fetches the missed session in bulk before its own and stores every member on both, a closure between them costs no request, a missed session whose file carries none of the index stops the night at the fetch with the session named and nothing stored, and a joiner backfilled through tonight does not hide the missed session",
            ByNight),
        // Added at the phase 5 sign-off with the rebalance and the closed day.
        [CheckReach.Key(FailureTable, "A night on a day the exchange did not trade")] = new Scoped(
            Verdict.Pass,
            "a night whose session is a Saturday and one whose session is a closure each write one row under the closing stage with the no-session outcome, make no request, store nothing and exit 0, and the run page's failed region does not count the row",
            ByNight),
        [CheckReach.Key(FailureTable, "An index change announced before it takes effect")] = new Scoped(
            Verdict.Pass,
            "over a membership carrying a leaver and a joiner dated after the night, the leaver is backfilled, stored, listed and laddered and the joiner is backfilled and stored and neither listed nor laddered, and on its effective date each goes the other way",
            ByNight),
        [CheckReach.Key(FailureTable, "A ticker the index feed stops listing")] = new Scoped(
            Verdict.Pass,
            "over the fixture's second night, a member the feed drops, a second span of a member it lists under another join date and an announced joiner it stopped listing are each closed on the night's session, the dropped member keeps the night before's listing and has none that night, is out of the universe and is named on the run page's membership line, and a second run whose feed lists it again reopens it and lists it; a feed dropping one ticker more than the figure the row states closes none and ends partial on the stale-and-failed region with the tickers named, and one dropping that many closes every one",
            ByNight),
        [CheckReach.Key(FailureTable, "A fund's holdings file the night cannot read")] = new Scoped(
            Verdict.Pass,
            "over constructed nights, the S&P 400's fund answering a page that is no holdings file keeps the 400's members of the night before while the 600's file is read and a new member joins, the step ends partial and the run page's stale-and-failed region names the index, the fund and why; a fund's file is read for its stocks alone, a swap, a warrant, a future and cash left out, and a page stating no date, no columns, no type or no stock is refused naming what it lacks",
            ByNight),
        [CheckReach.Key(FailureTable, "The provider serves no year for a name the backfill asks for")] = new Scoped(
            Verdict.Pass,
            "over the fixture's night and the backfill's own nights after it, a member the feed lists and neither price file serves holds no bar, is asked for on each of the five nights after the first, not again until the seventh day after the session last asked for and then on it, each row naming it with its nights and its next ask, and the stage ends partial on every night so the run page's stale-and-failed region names it; its page opens with the line stating the nights it was asked for and the first night it is asked again",
            ByNight),
        [CheckReach.Key(LimitsTable, "Per-request timeout and the night's deadline")] = new Scoped(
            Verdict.Pass,
            "the three attempts, the doubling wait, both bounds and the night's news query's own are read off the row and asserted against the policies the code uses, the night's news feed built on its own and one name's news on the standard one, and a night given a deadline it cannot meet stops on the step it was on and says so",
            ByNight),
        [CheckReach.Key(LimitsTable, "Waiting on another writer")] = new Scoped(
            Verdict.Pass,
            "the wait is read off the row and asserted against the one every connection the worker and the store open carries, read from the shipped source, where no file but the helper and the sources the two pin lists name writes a connection string, and a pass and a theme pass whose store refuses a document partway keep none of the documents they fetched",
            ByNight),
        [CheckReach.Key(LimitsTable, "Weighted-call budget")] = new Scoped(
            Verdict.Pass,
            "every weight and the allowance the code holds, the earnings calendar's among them, are read back out of RUNBOOK rather than repeated in code, a request from every feed role the night composes is counted in weighted calls against the example the row's reason gives and against the cost of a calendar window its expectation records, the night reports its weighted total beside its request count, and a night already at the allowance stops before its next step",
            ByCost),
        [CheckReach.Key(LimitsTable, "Bar history kept")] = new Scoped(
            Verdict.Pass,
            "the retention boundary is the fetched session less one year, and every session below it is gone from the store while none inside it is",
            ByCost),
        [CheckReach.Key(LimitsTable, "Backfill")] = new Scoped(
            Verdict.Pass,
            "the run log's request count for the backfill stage is one per name lacking history, which is the carve-out the row states and the reason the steady-state limit does not fail on it",
            ByCost),
        [CheckReach.Key(NightlyRunSteps.Heading, "Load index membership and record any joins and leaves.")] = new Scoped(
            Verdict.Pass,
            "the night runs it first, and the step is named in the order section 14 states",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Backfill one year for any member with no stored history, which on the first run is every name and afterwards is only a new joiner.")] = new Scoped(
            Verdict.Pass,
            "the night runs it after membership, and a second night backfills nothing",
            ByNight),
        [CheckReach.Key(NightlyRunSteps.Heading, "Fetch the day's bulk bar file, one request, and store the bars for every name that has not left the index by the session, a name announced to join included, first fetching in bulk, one request each, any session the store is missing since the last night that ran (see: A session the night finds missing is fetched in bulk before tonight's) (see: An announced index change takes effect on its effective date, and a joining name is stored from the announcement). Then ask for the index's, the VIX's, the eleven sector funds' and the four index and credit funds' daily series over the days before the session that section 17 states, one request a series, and store each session no night has stored apart from the bars, a fund's held session written again where the answer restates its close, a series the provider does not serve storing nothing and stopping nothing (see: The night asks for the market series' daily closes once a series, and keeps them apart from the members' bars).")] = new Scoped(
            Verdict.Pass,
            "the night runs it after the backfill, in one request on a night that follows one that ran, storing the day for the names that have not left and for no other, an announced joiner and an announced leaver included and a departed name not, and a night after one that did not run fetches the missed session first, one request more, and stores both; then asks for the two market series once each over the stated days, storing only the sessions no night holds, and a series the provider refuses stores nothing and stops no step",
            ByNight),

        // The fundamentals item, a 12.2 correction: the fetch after the close, the readings, the state, the
        // order and where each is drawn.
        [CheckReach.Key(CatalogueTable, "Fundamental reader")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership, bars, calendar and reported quarters it reads and the readings it inserts and deletes, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Fundamental reader")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(CatalogueTable, "Quarter fetcher")] = new Scoped(
            Verdict.Pass,
            "the class declares the membership and calendar it reads, the reported quarters and asks it reads and inserts and the feeds it reaches, and the declaration matches this row, its matrix row, SCHEMA's ownership and the statements in its own source",
            ByAccess),
        [CheckReach.Key(MatrixTable, "Quarter fetcher")] = new Scoped(
            Verdict.Pass,
            "every cell of the row is asserted against the declaration, the blanks included",
            ByAccess),
        [CheckReach.Key(StoresTable, "Reported quarters")] = new Scoped(
            Verdict.Pass,
            "one row per member per fetch per quarter over the twelve newest the answer carries, with the figures worked out at the fetch, read back off the store the fixture's replay wrote against NFLX's growths, margins and closes worked by hand from its captures",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Quarter asks")] = new Scoped(
            Verdict.Pass,
            "one row per member asked, carrying why, what came of it, the quarters it stored and the weighted calls it spent, read back off the store the fixture's replay wrote, each of the four names asked once for the fill and stored",
            ByExpectations),
        [CheckReach.Key(StoresTable, "Fundamental readings")] = new Scoped(
            Verdict.Pass,
            "one row per member per night, every member of the fixture's night reading no fundamentals yet since no quarter was fetched before it, read back off the store the fixture's replay wrote, and each name's readings over its stored quarters worked by hand from its captures",
            ByExpectations),
        [CheckReach.Key(NightlyRunSteps.Heading, Checks.ArchitectureConformance.ReadingsStep)] = new Scoped(
            Verdict.Pass,
            "the night runs the step after the swing readings and before the listings, writing a row for every member, and the fixture's night reads every member as no fundamentals yet, holding no quarter fetched before it",
            ByNight),
        [CheckReach.Key("15.7 Tonight", "The list, the state-first order from the first night whose readings are stored and a night before it in the filter's own order")] = new Scoped(
            Verdict.Pass,
            "over one store holding a night before the first readings and a night after, the earlier night's page draws the filter's own order and the later night's the state-first order over the same gate rows",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, the state its reported quarters give it beside the trend")] = new Scoped(
            Verdict.Pass,
            "each row's state word is drawn in its trend cell as the night stored it, and a night that stored no readings draws none",
            ByReadSurface),
        [CheckReach.Key("15.7 Tonight", "The list, what the numbers say while the state is under the pointer or holds focus")] = new Scoped(
            Verdict.Pass,
            "the word can hold focus and carries the sentences its readings give, read back word for word, and the stylesheet shows them on hover and on focus and hides them otherwise",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What the numbers say, a heading carrying the state and the quarter it was read from")] = new Scoped(
            Verdict.Pass,
            "the heading is section 4's heading pattern with the night's state, and the quarter the readings were read from stands beneath it, read back off the name's page over a constructed store",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What the numbers say, one sentence per reading written from section 4's patterns")] = new Scoped(
            Verdict.Pass,
            "the sentences drawn are read back word for word against sentences worked by hand from constructed readings, and each matches one of section 4's patterns",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What the numbers say, a sentence saying so where a reading is absent or read over too few quarters")] = new Scoped(
            Verdict.Pass,
            "readings over too few quarters, a year lacking a figure and a member holding no quarter each draw the sentence saying so, read back word for word",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What the numbers say, the quarters the readings read with the dates each was filed and reported on")] = new Scoped(
            Verdict.Pass,
            "the quarters the readings read are drawn with their filing and report dates as the fetch stored them, and only those",
            ByReadSurface),
        [CheckReach.Key("15.9 Name", "What the numbers say, the full numbers table folded beneath them")] = new Scoped(
            Verdict.Pass,
            "the numbers table stands inside the folded part beneath the sentences, and a night that stored no readings draws the numbers with no summary",
            ByReadSurface),
        [CheckReach.Key(LimitsTable, "Quarters step")] = new Scoped(
            Verdict.Pass,
            "a member is asked on the first night after its report and on each of the five after while its quarter is not posted, then not until seven days after its last ask, a step at its limit starts no ask and an ask that would pass the allowance is not made, over constructed nights, and the constants the row states are the ones the step uses",
            ByCost),
        [CheckReach.Key(LimitsTable, "Quarters fill")] = new Scoped(
            Verdict.Pass,
            "over a constructed index larger than a night's fill, the first night asks a reporting member and then the fill's count in ticker order and the next night the rest, and a member the provider returns nothing for is marked absent and asked again on the schedule",
            ByCost),
        [CheckReach.Key(LimitsTable, "Weighted calls a quarters ask")] = new Scoped(
            Verdict.Pass,
            "an ask storing a quarter spends the fundamentals' weight and the closes', one storing nothing the fundamentals' alone, each on its row, against the weights RUNBOOK states",
            ByCost),
        [CheckReach.Key(LimitsTable, "Quarter prices")] = new Scoped(
            Verdict.Pass,
            "each stored quarter's close after its report is the first captured close within a week after the report and the basis the newest captured close, worked by hand for NFLX from its captures",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Trajectory quarters")] = new Scoped(
            Verdict.Pass,
            "the trajectory reads the two newest quarters and a fetch one short or lacking a figure reads too few, over constructed quarters, and NFLX's two growths and margins are worked by hand from its capture",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Business state")] = new Scoped(
            Verdict.Pass,
            "each of the five states is worked by hand over constructed quarters, sales at nought or a margin equal to a year earlier reading steady, and the fixture's four names' states are worked by hand from their captures",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Estimate record")] = new Scoped(
            Verdict.Pass,
            "the eight newest quarters carrying both figures are counted, four being the fewest stated and three reading too few, and a quarter with no actual is never met, over constructed quarters, with NFLX's record worked by hand from its capture",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Met tolerance")] = new Scoped(
            Verdict.Pass,
            "a gap of exactly a cent meets and a cent more beats, and a gap of exactly the share of an estimate above a dollar meets and a step more misses, over constructed quarters",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Earnings quality")] = new Scoped(
            Verdict.Pass,
            "ratios of exactly each cut point read in line and a step outside each the band beyond, and a total at or below nought reads a loss, over constructed quarters, with NFLX's ratio worked by hand",
            ByExpectations),
        [CheckReach.Key(LimitsTable, "Valuation position")] = new Scoped(
            Verdict.Pass,
            "twelve constructed quarters place tonight's multiple in each third and on each edge, seven multiples read too few and earnings at or below nought read none, and the fixture's captures, holding one year of closes, read too few",
            ByExpectations),
        [CheckReach.Key(FailureTable, "A member the provider returns no quarter for")] = new Scoped(
            Verdict.Pass,
            "a member holding no quarter reads no fundamentals yet in its trend cell and on its page and is drawn with the members reading no state rather than left off, and the quarters step's line in the run page's operational header counts the asks that returned nothing, over a constructed store",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "A member's new quarter is not yet posted when it is asked")] = new Scoped(
            Verdict.Pass,
            "what the numbers say names the quarter awaited and the quarter read from, and the quarters step's line in the run page's operational header counts the asks whose quarter was not yet posted, over a constructed store",
            ByReadSurface),
        [CheckReach.Key(FailureTable, "The provider refuses a quarters ask")] = new Scoped(
            Verdict.Pass,
            "a member whose ask the feed refuses is recorded refused with the reason and asked again on the schedule, and the next member is still asked, over a constructed night",
            ByCost),
        [CheckReach.Key(FailureTable, "The quarters step reaches its limit or the day's allowance")] = new Scoped(
            Verdict.Pass,
            "a step past its limit starts no ask and one at the allowance makes none, each counting what it left on its row, and the members left are asked on the next night, over constructed nights",
            ByCost),
        [CheckReach.Key(FailureTable, "A night that stored no readings of the reported quarters")] = new Scoped(
            Verdict.Pass,
            "on a night that stored no readings tonight's rows carry no state word and are drawn in the filter's own order, a Past picks trade listed that night reads not read that night, and the name page draws its numbers with no summary",
            ByReadSurface),
        [CheckReach.Key(FixtureTable, "reported quarters")] = new Scoped(
            Verdict.Pass,
            "the fixture's replay stores each of its four names' quarters from one ask each, read against figures worked by hand from NFLX's capture, every member reads no fundamentals yet on the fixture's night, and each name's readings over its stored quarters match readings worked by hand",
            ByExpectations),
        [CheckReach.Key(FixtureTable, "member companies")] = new Scoped(
            Verdict.Pass,
            "the fixture's replay stores one company row a name beside its one storing fetch, each filer, sector, group, industry and sub-industry read against the captured answers by hand, and each name's newest quarter carrying the count and filing day its balance sheet files",
            ByExpectations),
    };

    // Where the plan names a subject, the due point is read from the plan and
    // is not written here. What follows is the residue: subjects BUILD_PLAN's
    // checkpoint text does not name, and two it names in a way that cannot be
    // read. Every entry below is one the derivation could not supply, and the
    // reconciliation asserts that in both directions, so an entry that becomes
    // derivable later fails rather than silently shadowing the plan.

    // The plan names these and the derivation must not take them. They are kept
    // in two lists rather than one, because the two directions are not the same
    // kind of thing and treating them alike hides the dangerous one.
    //
    // Each entry says why. An exception with no reason is the mechanism by which
    // a derivation gets quietly switched off, and the direction each list
    // declares is asserted against the plan rather than trusted, because a
    // mislabelled exception is the one failure the split cannot otherwise catch.

    // Derived later than the truth. A late due point can only delay a claim: it
    // says nothing asserts something that already does, which is a smaller
    // statement than the truth and never a failing one. Declared, and quiet.
    static readonly Dictionary<string, string> DerivedIsLate = new(StringComparer.Ordinal)
    {
        // 5.5 creates the table and the plan writes `forward_return` there in
        // the snake case the schema uses, so the plural store name matches
        // nothing until 8.1 mentions forward returns in prose.
        ["Forward returns"] = "5.5",
        // 22.9 builds Quality at a fair price's step and the plan names it there by its label, so the catalogue's name
        // for it matches nothing until 22.10's heading names the quality family's history test.
        ["Quality family"] = "22.9",
    };

    // Derived earlier than the truth. An early due point fails the day the
    // checkpoint it names lands, because out of scope means a point that has
    // not been reached and the reconciliation refuses one that has.
    //
    // These report themselves on the phase report every run. A known unsafe
    // derivation sitting in the tree and visible only in a source comment is an
    // exception nobody sees again, and an exception nobody sees again becomes
    // one nobody remembers.
    static readonly Dictionary<string, string> DerivedIsEarly = new(StringComparer.Ordinal)
    {
        // 1.7 produces the first draft of the source lists, which is why it
        // names them. The limits row is not about the lists existing: it is
        // about a search returning only sites on the list that applies to it,
        // and the row's own Asserted by column names a fixture search. That
        // arrives with the research pass at 6.1.
        ["Source lists"] = "6.9",
        // 4.7's text says the forward returns resolve "setups", the ladder's, four phases before the setup
        // ledger's store of that name exists; the store lands with the ledger at 17.3, whose text names it too.
        ["Setups"] = "17.3",

        // 1.2 builds the backfill, and this row is the limit on it rather than
        // the component. Its own Asserted by column names the run log's request
        // count against the names lacking history, which is nightly-cost reading
        // a recorded run, and that arrives at 1.4.
        ["Backfill"] = "1.4",

        // 5.1 names the listings store to say it is absent there: its universe
        // screen draws every region except the ones that store feeds, and its
        // text has to name what it is not drawing. The store itself is created
        // at 5.4. Read from the plan alone the subject resolves to the first
        // checkpoint whose text carries the word, which is the prefix shape the
        // verification rules name as having arrived four times and which this
        // dictionary exists to declare rather than to hide.
        ["Listings"] = "5.4",

        // 5.4's own text names the fundamentals, in the sentence saying the
        // shortlist reads none of them. The store arrives at 6.1 with the
        // fetcher that writes it, and read from the plan alone the subject
        // resolves to the first checkpoint whose text carries the word.
        ["Fundamentals"] = "6.1",

        // The base rate limit's own Asserted by cell names a run page test, and
        // the run page is 5.6. 5.5 computes the figure and stores it beside
        // every return; the claim is that no forward-return figure is shown
        // without it, which is a claim about a surface.
        ["Base rate"] = "5.6",

        // 6.1's text names the reported quarters the numbers section shows, which are the provider's
        // quarters on the name page and not this store. The store arrives with the quarter fetcher that
        // writes it, a 12.2 correction.
        ["Reported quarters"] = "12.2",

        // 13.2's text writes a family's provisional settings into section 11, the values a family lists on before
        // its freeze and not this store. The store of a setting an approval writes arrives with the apply step at
        // 17.9.
        ["Provisional settings"] = "17.9",

        // 19.11's text names short interest to say the chart page's grid holds no row of it. The store arrives with the
        // short interest reader at 21.6.
        ["Short interest"] = "21.6",
    };

    // Components the plan does not name. The catalogue and the matrix share it.
    static readonly Dictionary<string, string> Components = new(StringComparer.Ordinal)
    {
        // 4.2 builds the ladder and never uses the component's name.
        ["Ladder builder"] = "4.4",
        // 12.2's verb, which the plan calls the counts rather than by the component's name.
        ["Filter counts"] = "12.2",
        // 12.4's two, which the plan calls the proposer and the command.
        ["Shape proposer"] = "12.4",
        ["Shape command"] = "12.4",
        // The operator's ruling of 2026-09-25, built as 12.6's correction.
        ["Filter history"] = "12.6",
        // The operator's ruling of 2026-09-26, built as 12.2's correction.
        ["History pull"] = "12.2",
        // The operator's rulings of 2026-09-29, built as 12.5's correction.
        ["Sweep history"] = "12.5",
        // The operator's rulings of 2026-09-30, the sweep's rerun, built as 12.5's correction.
        ["Sweep point in time"] = "12.5",
        // 13.9's, which the plan describes by what it stores rather than by the component's name.
        ["Family recorder"] = "13.9",
        // The operator's ruling of 2026-10-02, built after the phase 13 report.
        ["Store backup"] = "13.10",
        // The operator's ruling of 2026-10-03, the market switches, built after the phase 13 report.
        ["Market series fetcher"] = "13.10",
        // 14.1, a family rule's record guarded by a replay.
        ["Family replay"] = "14.1",
        // 14.3's book, which the plan describes by what it keeps rather than by the component's name.
        ["Heavyweight book"] = "14.3",
        // 14.6's fetcher, which the plan describes by the variant reading what it asks for.
        ["Estimates fetcher"] = "14.6",
        // 15.1's second half, which the plan describes by the picks it computes rather than by the component's name.
        ["Index families"] = "15.1",
        // 16.1's two, which the plan describes by the card each pick gains and the record its command replays.
        ["Decision cards"] = "16.1",
        ["Rule recorder"] = "16.1",
        // 16.3's, which the plan describes as the night step following each open taken trade.
        ["Taken follower"] = "16.3",
        // 17.2's stage, which the plan describes by the rows it writes for every standing rule.
        ["Rule cards"] = "17.2",
        // 23.10's second part's, which the plan describes as the five sessions after a restart held to the registered plan.
        ["Match check"] = "23.10",
        // 23.10's replay fix, which the plan describes as clause 17's (a).
        ["Replay over copies"] = "23.10",
        // 17.3's, which the plan describes as the night step refreshing the members' filed facts.
        ["Filings refresher"] = "17.3",
        // 17.9's two, which the plan describes as the worker step applying approved decisions and as the alarm.
        ["Loop apply"] = "17.9",
        ["Live alarm reader"] = "17.9",
        // 18.2's two, which the plan describes by the dividends the night keeps and the yield it reads.
        // 22.33's one, which the plan describes as a ticker change joined on the operator's word.
        ["Ticker joins"] = "22.33",
        // 22.38's one, which the plan describes as the operator's word on a session of the pulled history.
        ["Session marks"] = "22.38",
        // 22.37's one, which the plan describes as the chart audit run as a nightly check.
        ["Chart checker"] = "22.37",
        // 23.1's two, which the plan describes as a worker verb of its own and as a history's end read from the SEC's filings.
        ["Data checker"] = "23.1",
        ["History end filings"] = "23.1",
        ["Pooled test"] = "23.2",
        // 23.3's three, which the plan describes as a worker verb reading the funds' complete schedules and matching them.
        ["Long schedule filings"] = "23.3",
        ["Long day files"] = "23.3",
        ["Long members"] = "23.3",
        // 23.4's one, which the plan describes as a worker verb asking every code from 2004-01-02.
        ["Long price pull"] = "23.4",
        // 23.5's two, which the plan describes as a worker verb asking the SEC's facts of each filer of the long list and the
        // measure of each family's first test year.
        ["Long fact pull"] = "23.5",
        ["Long first-year reader"] = "23.5",
        // 23.6's two, which the plan describes as a reader of its own returning the record the sweeps and the ledger build
        // take, and the measure of each family on each index over 20 years.
        ["Long history reader"] = "23.6",
        ["Long ledger reader"] = "23.6",
        // 23.9's one, which the plan describes as the read-only sector splits.
        ["Sector splits reader"] = "23.9",
        // 23.8's two, which the plan describes as each family's search run as a procedure over the long reader and the
        // traded plan's buy and sell points tested.
        ["Long search"] = "23.8",
        ["Plan point test"] = "23.8",
        ["Dividend keeper"] = "18.2",
        ["Treasury reader"] = "18.2",
        // 18.3's one, which the plan describes as the night's own step reading the typical move and the long view.
        ["Page history reader"] = "18.3",
        // 19.10's one, which the plan describes as the fill step.
        ["Trade filler"] = "19.10",
        // 22.8's one, which the plan describes as the night's own step writing every member's scorecard.
        ["Fundamental scorer"] = "22.8",
        // 21.6's two, which the plan describes as the night's requests a page of symbols and as a step of the off-peak run.
        ["Trends fetcher"] = "21.6",
        ["Short interest reader"] = "21.6",
    };

    static readonly Dictionary<string, string> Stores = new(StringComparer.Ordinal)
    {
        // One row over six tables, and it is owed where the last of them
        // arrives rather than where the first does. The move annotator at 5.2
        // is that point; indicators land at 3.1 and ladders at 4.2.
        ["Indicators, swings, volume profile, levels, ladders, moves"] = "5.2",

        // A store of its own from 11.6, one row per name rather than a year of them.
        ["Peer readings"] = "11.6",

        // And 11.7's, one row per name and print over the calendar's year behind.
        ["Earnings reactions"] = "11.7",

        // 20.9's, which the plan calls the generator's stored answers.
        ["Loop ideas"] = "20.9",

        // 20.8's, which the plan calls the usefulness store.
        ["Release answer edges"] = "20.8",

        // 12.2's versions, which the plan names by the table rather than the store.
        ["Filter versions"] = "12.2",

        // The history pull's two tables, built as 12.2's correction.
        ["Pulled history"] = "12.2",

        // 12.4's proposals, which the plan names by the table.
        ["Shape proposals"] = "12.4",
        // 12.6's store, the rule each evening's list was drawn by.
        ["List rules"] = "12.6",

        // 12.1's two, one row per member per night and one per night.
        ["Swing readings"] = "12.1",
        ["Market readings"] = "12.1",

        // The fundamentals item's asks and readings, a 12.2 correction, which the plan names by what they do.
        ["Quarter asks"] = "12.2",
        ["Fundamental readings"] = "12.2",
        // 12.6's correction, the news labeller's two stores; the labeller itself derives from the plan.
        ["News articles"] = "12.6",
        ["News labels"] = "12.6",
        // 13.1's two, the sessions the families drew and the page's list they drew.
        ["Family nights"] = "13.1",
        ["Family picks"] = "13.1",
        // 13.2's, every member's answer under each family but the pullback.
        ["Family results"] = "13.2",
        // 13.9's, each registered family rule's trades with their results and benchmarks.
        ["Family trades"] = "13.9",
        // The index's and the VIX's series the night fetches, the operator's ruling of 2026-10-03.
        ["Market series"] = "13.10",
        // 14.3's three, the book's two and each member's company as a fetch answered it.
        ["Heavyweight nights"] = "14.3",
        ["Heavyweight holdings"] = "14.3",
        ["Member companies"] = "14.3",
        // 14.6's three, each registered heavyweights rule's two and the estimates the night asked for.
        ["Heavyweight rule nights"] = "14.6",
        ["Heavyweight rule holdings"] = "14.6",
        ["Estimate readings"] = "14.6",
        // 15.2's second pull request, every member's readings and the switches beside them.
        ["Member readings"] = "15.2",
        ["Switch readings"] = "15.2",
        // 15.5, each registered rule of the S&P 400's and 600's swing families' trades, and its second pull request's
        // registered heavyweights rules' books.
        ["Index rule trades"] = "15.5",
        ["Index heavyweight rule nights"] = "15.5",
        ["Index heavyweight rule holdings"] = "15.5",
        // 16.1's two, each pick's card and each rule's record.
        ["Decision cards"] = "16.1",
        ["Rule records"] = "16.1",
        // 16.3's two, the operator's record and the dividend part the quarters fetch keeps.
        ["Taken records"] = "16.3",
        ["Dividend readings"] = "16.3",
        // 17.2's three, every standing rule's night, the swing filter variants' own picks and the breakouts forming.
        ["Rule nights"] = "17.2",
        ["Rule picks"] = "17.2",
        ["Forming rows"] = "17.2",
        // 17.3's two, the setups and the ledger's rows a family a night.
        ["Setups"] = "17.3",
        ["Setup nights"] = "17.3",
        // 17.3's Ledger page's summary, which the setup ledger refreshes.
        ["Ledger summaries"] = "17.3",
        // 17.3's three, the SEC's facts as first filed, each ask for them and each day of the archive's index read.
        ["Filed facts"] = "17.3",
        ["Facts pulls"] = "17.3",
        ["Filing days"] = "17.3",
        // 17.4's three, the tester's runs, its proposals and their test years, which the plan names as three stores.
        ["Loop runs"] = "17.4",
        ["Loop proposals"] = "17.4",
        ["Loop tests"] = "17.4",
        // 17.5's one, the trade autopsy's figures, which the plan names as the proposals' store.
        ["Loop findings"] = "17.5",
        // 17.6's one, each reading's spread, which the plan names as each reading's distribution.
        ["Loop readings"] = "17.6",
        // 17.7's one, every score the tester fits, which the plan names as the model's store.
        ["Loop models"] = "17.7",
        // 17.9's four the plan does not name; the fifth, the settings an approval stores, is declared early above.
        ["Loop references"] = "17.9",
        ["Loop decisions"] = "17.9",
        ["Loop applications"] = "17.9",
        ["Alarm periods"] = "17.9",
        // 18.1's request, which the plan names as the request the read surface writes; the live quotes derive from it.
        ["Quote requests"] = "18.1",
        // 20.13's two the plan calls SCHEMA's tables and names no other way; its third, the analyst ratings, the plan
        // names.
        ["Analyst requests"] = "20.13",
        ["Analyst views"] = "20.13",
        // 18.2's three, which the plan names as the trend the fetch keeps, the bulk dividends and the Treasury yield.
        ["Estimate trends"] = "18.2",
        ["Ticker joins"] = "22.33",
        ["Session marks"] = "22.38",
        ["Dividend waits"] = "22.40",
        ["Entry reader"] = "22.41",
        ["Split name reader"] = "22.42",
        ["Split names"] = "22.42",
        ["Entry readings"] = "22.41",
        ["Data checks"] = "23.1",
        ["Rule test units"] = "23.2",
        ["Pooled verdicts"] = "23.2",
        ["Long snapshots"] = "23.3",
        ["Long holdings"] = "23.3",
        ["Late bar asker"] = "22.40",
        ["Late bar readings"] = "22.40",
        ["Late bar asks"] = "22.40",
        ["Chart checks"] = "22.37",
        ["Split events"] = "22.37",
        ["Dividend events"] = "18.2",
        ["Treasury yields"] = "18.2",
        // 18.3's two, which the plan names as the typical move over every stored print and the month-end closes.
        ["Earnings moves"] = "18.3",
        ["Long views"] = "18.3",
        // 19.4's two, which the plan names as the per-rule test's rows and its year rows.
        ["Rule tests"] = "19.4",
        ["Rule test years"] = "19.4",
        // 19.10's one, which the plan names as the fill step's own table.
        ["Trade fills"] = "19.10",
        // 19.12's one, which the plan names as the store of the table of which readings go with winners.
        ["Reading links"] = "19.12",
        // 19.13's second, the spans read whole beside the table of the insiders' transactions, which the plan names
        // and so supplies its own.
        ["Insider reads"] = "19.13",
        // 22.1's four, which the plan names as the four tables its migration creates.
        ["Dip nights"] = "22.1",
        ["Dip results"] = "22.1",
        ["Dip picks"] = "22.1",
        ["Dip trades"] = "22.1",
        // 22.8's one, which the plan names as the store of its own the night's step writes every scorecard to.
        ["Fundamental scores"] = "22.8",
        // 22.9's three, which the plan names as Quality at a fair price's nights, answers and holdings.
        ["Quality nights"] = "22.9",
        ["Quality results"] = "22.9",
        ["Quality holdings"] = "22.9",
        // 22.13's three, which the plan names as the stores the Fundamentals family's step writes.
        ["Improving nights"] = "22.13",
        ["Improving results"] = "22.13",
        ["Improving trades"] = "22.13",
        // 21.6's one, which the plan describes as each member's trend stored from the night it is first stored.
        ["Night estimate trends"] = "21.6",
    };

    // Where a screen row is complete, not where its first pixel appears. Naming
    // a later point than strictly needed says only that nothing asserts it yet,
    // which is true; naming an earlier one would be a claim that something does.
    //
    // Keyed on the table and the row together, which is contradiction D. Keyed
    // on the table heading alone, every row of a section shared one due point,
    // so "The exported report" was owed at the chart checkpoint because it sits
    // in the same two-row table as "The app". A phase 6 surface asserted at 1.3
    // is a claim that fails the day 1.3 lands, and the row it fails on is not
    // the row anybody was working on.
    //
    // The rows that do not simply inherit their table's point are the six the
    // plan names at a checkpoint of their own, and every one of them moves the
    // point later rather than earlier. That direction is the whole safety
    // argument: a late due point can only delay a claim.
    //
    // This map stays written rather than derived, and the reason is one reason
    // rather than thirty-seven. Section 15's rows are screen elements headed in
    // ordinary English, "The table", "The chart", "Filters", "Walk", so a
    // whole-word search of the plan's prose finds fifteen of them by coincidence
    // and none of them by naming. A due point derived from a prose coincidence
    // is worse than one written down, because it looks derived. What the harness
    // asserts instead is that this map and section 15 hold the same rows in both
    // directions, so a row added to the document with no entry here fails, and
    // an entry naming a row the document no longer has fails too.
    static readonly Dictionary<string, string> Screens = new(StringComparer.Ordinal)
    {
        // 18.1's name page: the range bar, its masthead, quote, headline, tiles, the rules folded into one region, the card
        // third, the reading column and the rules by role, and the Run page's quote runs.
        [CheckReach.Key("15.5 The mark vocabulary", "Range bar")] = "18.1",
        [CheckReach.Key("15.9 Name", "Masthead")] = "18.1",
        [CheckReach.Key("15.9 Name", "The quote while the page is open")] = "18.1",
        [CheckReach.Key("15.9 Name", "Headline, one sentence beneath the masthead carrying no figure but a digit in the company's own name")] = "18.1",
        [CheckReach.Key("15.9 Name", "Headline, where none is accepted written by code")] = "18.1",
        [CheckReach.Key("15.9 Name", "Tiles")] = "18.1",
        [CheckReach.Key("15.9 Name", "How the rules read it")] = "18.1",
        [CheckReach.Key("15.9 Name", "The decision card")] = "18.1",
        [CheckReach.Key("15.9 Name", "Reading column")] = "18.1",
        [CheckReach.Key("15.9 Name", "Rules by role")] = "18.1",
        [CheckReach.Key("15.10 Run", "The quote runs")] = "18.1",
        // 18.2's name page: its seven regions between the card and the earnings reactions and the nine marks they draw.
        [CheckReach.Key("15.9 Name", "The latest quarter")] = "18.2",
        [CheckReach.Key("15.9 Name", "What management said")] = "18.2",
        [CheckReach.Key("15.9 Name", "Segments")] = "18.2",
        [CheckReach.Key("15.9 Name", "Margins")] = "18.2",
        [CheckReach.Key("15.9 Name", "Analysts")] = "18.2",
        [CheckReach.Key("15.9 Name", "Dividend safety")] = "18.2",
        [CheckReach.Key("15.9 Name", "Valuation")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Growth bars")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Margin lines")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Share bars")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Estimate trend")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Rating bars")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Dividend bars")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Yield lines")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Multiple band")] = "18.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Peer dots")] = "18.2",
        // 18.3's name page: the long view and the ladder figure, the four marks they and the reactions and the plan draw,
        // and the parts the level chart, the chart, the plan, the reactions and the moves table gain.
        [CheckReach.Key("15.9 Name", "The long view")] = "18.3",
        [CheckReach.Key("15.9 Name", "The ladder figure")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Reaction range")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Long view")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Ladder figure")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Reward to risk bars")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, a lettered tag beneath each report's session and each ex-dividend date")] = "18.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the year's biggest moves numbered on their last sessions")] = "18.3",
        [CheckReach.Key("15.9 Name", "The chart, a lettered tag beneath each report's session and each ex-dividend date saying what it marks beneath the pointer")] = "18.3",
        [CheckReach.Key("15.9 Name", "The chart, the year's biggest moves numbered on their last sessions as the table of moves numbers them")] = "18.3",
        [CheckReach.Key("15.9 Name", "The plan, each tranche as an equal share of a full position with the price it is carried at and its stop")] = "18.3",
        [CheckReach.Key("15.9 Name", "The plan, its risk and its reward to risk to each traded exit with the top one named where the trail begins")] = "18.3",
        [CheckReach.Key("15.9 Name", "The plan, a tranche with no band beneath it stating no risk")] = "18.3",
        [CheckReach.Key("15.9 Name", "The plan, a bar of each reward to risk")] = "18.3",
        [CheckReach.Key("15.9 Name", "The plan, the trail in the words of its rule")] = "18.3",
        [CheckReach.Key("15.9 Name", "Earnings reactions, after the valuation and before the chart")] = "18.3",
        [CheckReach.Key("15.9 Name", "Earnings reactions, the stock's typical earnings move with the prints it was read over and the oldest of them and how many were left out or that fewer than four were read")] = "18.3",
        [CheckReach.Key("15.9 Name", "Earnings reactions, each print of the year as a bar against that move either way")] = "18.3",
        [CheckReach.Key("15.9 Name", "Earnings reactions, on a page for an earlier night a line saying the typical move is the newest night's alone")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, each move numbered as the chart numbers it")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, otherwise each move's cause taken from the labelled stories published inside it with the results and filings inside it beneath them")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, or from those results and filings alone")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, or said to be found in neither")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, the source of each cause named beside it")] = "18.3",
        [CheckReach.Key("15.9 Name", "How it got here, a line stating when the first and the newest labelled story were published")] = "18.3",
        // 18.4's name page: the headline's two parts it writes last and dates, the risks' two columns, the calendar and its
        // timeline, and the sources, each as the parts its row states.
        [CheckReach.Key("15.9 Name", "Headline, written last from the accepted claims with its claim marks taken off")] = "18.4",
        [CheckReach.Key("15.9 Name", "Headline, the day it was written beneath it")] = "18.4",
        [CheckReach.Key("15.9 Name", "The risks' two columns, beneath the risks")] = "18.4",
        [CheckReach.Key("15.9 Name", "The risks' two columns, what would turn it up ruled across its top in the rise hue and what would make it worse in the fall hue")] = "18.4",
        [CheckReach.Key("15.9 Name", "The risks' two columns, each opening on the line computed at the price the masthead draws and then the writer's lines")] = "18.4",
        [CheckReach.Key("15.9 Name", "The risks' two columns, a claim to a row")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, the ninety days after the night as a timeline")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, a lane each for results")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, the ex-dividend date")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, the FOMC and the CPI")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, an estimated date drawn hollow")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, as a table with each event's days after the night")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, a line for each kind whose table ends inside the days")] = "18.4",
        [CheckReach.Key("15.9 Name", "Calendar, the dated items the research read beneath")] = "18.4",
        [CheckReach.Key("15.9 Name", "Sources, every document the research read with its date and link")] = "18.4",
        [CheckReach.Key("15.9 Name", "Sources, the figures checked and not used with the filing's first")] = "18.4",
        [CheckReach.Key("15.9 Name", "Sources, the line naming what is computed")] = "18.4",
        [CheckReach.Key("15.9 Name", "Sources, in the figures' place a line where every one agrees or no filing's facts are stored")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, The ninety days after the night on one axis counted in days from it")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, a lane each for the company's results")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, its ex-dividend date")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, the FOMC's decisions and the CPI's releases")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, each named at its lane's start")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, each event a dot on its day with its words beneath the pointer")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, an estimated date drawn hollow")] = "18.4",
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline, A name with no event in the days says so")] = "18.4",
        // 17.3's Ledger page under Universe, its three regions.
        [CheckReach.Key(LedgerPage, LedgerFamilyYears)] = "17.3",
        [CheckReach.Key(LedgerPage, LedgerSettled)] = "17.3",
        [CheckReach.Key(LedgerPage, LedgerPathDrawn)] = "17.3",
        // 17.4's Loop page under Universe, its three regions, and 17.5's autopsy's findings beneath a family's rule.
        [CheckReach.Key(LoopPage, LoopRuleToday)] = "17.4",
        [CheckReach.Key(LoopPage, LoopVerdict)] = "17.4",
        [CheckReach.Key(LoopPage, LoopTestYears)] = "17.4",
        [CheckReach.Key(LoopPage, LoopFindings)] = "17.5",
        [CheckReach.Key(LoopPage, LoopReadings)] = "17.6",
        // 17.7's learned score beneath a family's proposals, and the card's part beneath the rule's record.
        [CheckReach.Key(LoopPage, LoopScore)] = "17.7",
        [CheckReach.Key(CardPage, CardScorePart)] = "17.7",
        [CheckReach.Key(CardPage, CardChancePart)] = "21.7",
        [CheckReach.Key("15.21 Paper trading", PaperHalvedTrade)] = "21.9",
        [CheckReach.Key("15.21 Paper trading", PaperCombined)] = "21.11",
        [CheckReach.Key("15.21 Paper trading", PaperToneLine)] = "21.14",
        [CheckReach.Key("15.21 Paper trading", PaperSurvivorsLine)] = "23.5",
        [CheckReach.Key("15.21 Paper trading", "An account's verdict over the long history")] = "23.7",
        [CheckReach.Key(LoopPage, LoopChoices)] = "21.10",
        // 17.9's Loop page regions, Tonight's line and the card's row for a rule standing at an approved change.
        [CheckReach.Key(LoopPage, LoopWord)] = "17.9",
        [CheckReach.Key(LoopPage, LoopDecided)] = "17.9",
        [CheckReach.Key(LoopPage, LoopAlarm)] = "17.9",
        [CheckReach.Key("15.7 Tonight", "The live alarm's line")] = "17.9",
        [CheckReach.Key(CardPage, CardApproved)] = "17.9",
        // The sector heavyweights' card's selector, 17.5, which the plan owes the card.
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card's rule")] = "17.5",
        // The parts of the rows the fifth phase 5 sign-off review decomposed.
        [CheckReach.Key("15.4 The two surfaces", "The app, the single page")] = "1.3",
        [CheckReach.Key("15.4 The two surfaces", "The app, routing")] = "1.3",
        [CheckReach.Key("15.4 The two surfaces", "The app, filters")] = "5.1",
        [CheckReach.Key("15.4 The two surfaces", "The app, selection")] = "5.8",
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, Everything above the marker is a sale")] = "4.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, everything below is a purchase")] = "4.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, stops are horizontal rules")] = "4.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column, the invalidation is the lowest one")] = "4.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, A name's close between its nearest support and its nearest resistance")] = "5.1",
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, sized for a table cell")] = "5.1",
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row, the distances in typical days")] = "5.1",
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, setups resolved as a win")] = "5.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, resolved as a loss")] = "5.6",
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track, unresolved")] = "5.6",
        [CheckReach.Key("15.7 Tonight", "Night header, names in the index")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "Night header, names that fired")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, one row per name that fired")] = "5.4",
        // 10.1 changed the tiebreak to the plan's reward to risk and drew it on the row.
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, ordered by how many fired then by the plan's reward to risk")] = "10.1",
        [CheckReach.Key("15.7 Tonight", "The list, the reward to risk or the plan's reason for none")] = "10.1",
        [CheckReach.Key("15.7 Tonight", "The list, at most twenty drawn")] = "5.4",
        // Two parts a 5.8 correction adds, at the checkpoint that states the screens' parts.
        [CheckReach.Key("15.7 Tonight", "The list, each numbered by its place in that order")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, a line above them stating how many are drawn of how many are listed")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, name")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "The list, close")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "The list, day change")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, trend state in a word")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, the distance row mark")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, the reasons as context")] = "5.4",

        // The parts the 7.0 ruling adds, owed at 7.0, which the ruling belongs to and which
        // the operator ruled ahead of the pass that plans the phase.
        [CheckReach.Key("15.7 Tonight", "The list, beside the name a line saying so where its prices may not reflect a dividend or split")] = "7.0",
        [CheckReach.Key("15.9 Name", "Prices may be out of date, one line saying its prices may not reflect a recent dividend or split")] = "7.0",
        [CheckReach.Key("15.9 Name", "Prices may be out of date, when the refetch was last tried and why it failed")] = "7.0",
        [CheckReach.Key("15.9 Name", "Prices may be out of date, above everything the page draws from those prices")] = "7.0",
        [CheckReach.Key("15.7 Tonight", "Selected name, the plan column")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "Selected name, the level summary")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "Selected name, whichever row is selected")] = "5.8",
        [CheckReach.Key("15.8 Universe", "The table, every name in the index")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, the listing strip over sixty sessions")] = "5.4",
        [CheckReach.Key("15.8 Universe", "The table, each ticker a link to its own page that draws its year line while the pointer is over it")] = "5.8",
        [CheckReach.Key("15.8 Universe", "The table, each column heading saying what its column holds while the pointer is over it")] = "5.8",
        [CheckReach.Key("15.7 Tonight", "The list, each column heading saying what its column holds while the pointer is over it")] = "5.8",
        [CheckReach.Key("15.9 Name", "Peers, each column heading saying what its column holds while the pointer is over it")] = "5.8",
        [CheckReach.Key("15.8 Universe", "The table, sorted by distance to the nearest level ascending")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, paged")] = "5.8",
        [CheckReach.Key("15.8 Universe", "The table, name")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, sector")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, close")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, trend state")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, the distance row mark")] = "5.1",
        [CheckReach.Key("15.8 Universe", "The table, sessions until earnings")] = "5.8",
        [CheckReach.Key("15.8 Universe", "The table, the evening last on the list")] = "5.4",
        [CheckReach.Key("15.8 Universe", "Researched")] = "5.8",
        [CheckReach.Key("15.9 Name", "The numbers snapshot")] = "5.8",
        [CheckReach.Key("15.9 Name", "Regenerate Report")] = "5.8",
        [CheckReach.Key("15.9 Name", "A pass as it runs")] = "5.8",
        // The fact strip, whole at 6.1. Five of its seven parts existed from
        // phase 3 and two did not, and the row is one claim per part rather than
        // one for the row, so the five could not pass while the two were absent.
        [CheckReach.Key("15.9 Name", "Fact strip, close")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, market capitalisation")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, the year's high and low with the sessions they were made on")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, next earnings date")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, the multiples")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, the averages")] = "6.1",
        [CheckReach.Key("15.9 Name", "Fact strip, momentum and the typical daily move")] = "6.1",
        [CheckReach.Key("15.9 Name", "The chart, the level chart")] = "4.1",
        [Reading.ReadSurface.ChartAveragesPart] = "3.1",
        [CheckReach.Key("15.9 Name", "The chart, the volume profile beside it on the same price axis")] = "3.3",
        [CheckReach.Key("15.9 Name", "The chart, the momentum panel beneath")] = "3.5",
        [CheckReach.Key("15.9 Name", "The chart, the level summary table with each band's members and dates")] = "3.4",
        [CheckReach.Key("15.9 Name", "The plan, the plan column mark")] = "4.6",
        [CheckReach.Key("15.9 Name", "The plan, the tranche table with conditions and stops")] = "4.6",
        [CheckReach.Key("15.9 Name", "The plan, the exit table with actions")] = "4.6",
        [CheckReach.Key("15.9 Name", "The plan, the earnings setups")] = "4.6",
        [CheckReach.Key("15.9 Name", "The plan, the sizing arithmetic")] = "4.6",
        [CheckReach.Key("15.9 Name", "How it got here, the table of the biggest moves")] = "5.2",
        [CheckReach.Key("15.9 Name", "How it got here, the cause of each where research has been written")] = "6.6",
        // 8.5, the reason verdicts. Section 15.10's two figures, and section
        // 15.11's four rows with the four parts the second of them enumerates.
        [CheckReach.Key("15.10 Run", "Reason records, the share that reached target before stop")] = "8.5",
        [CheckReach.Key("15.10 Run", "Reason records, the break-even those setups demanded")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "Below the minimum")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the share that reached the target before the stop")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the number resolved")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, the break-even those setups demanded")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum, always the three together")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "Unresolved setups")] = "8.5",
        [CheckReach.Key("15.11 How a reason's record is displayed", "Never shown")] = "8.5",
        // 8.4, the shadow candidates row's three parts. Each carries its own
        // point rather than inheriting the row's, which is what contradiction D
        // was: a part added to the document with no point of its own is a claim
        // nobody decided when it is owed.
        [CheckReach.Key("15.10 Run", "Shadow candidates, how many candidate conditions are registered")] = "8.4",
        [CheckReach.Key("15.10 Run", "Shadow candidates, the family's divisor that number sets")] = "8.4",
        [CheckReach.Key("15.10 Run", "Shadow candidates, the count of distinct trials and the level each starts at beside it")] = "12.5",
        [CheckReach.Key("15.10 Run", "Shadow candidates, one line saying each candidate's record is withheld until its look reads it")] = "8.4",
        [CheckReach.Key("15.10 Run", "Operational header, what ran")] = "5.6",
        [CheckReach.Key("15.10 Run", "Operational header, the instant each stage started and how long it took")] = "5.6",
        [CheckReach.Key("15.10 Run", "Operational header, model calls")] = "5.6",
        [CheckReach.Key("15.10 Run", "Operational header, network requests")] = "5.6",
        [CheckReach.Key("15.10 Run", "Operational header, spend")] = "5.6",
        [CheckReach.Key("15.10 Run", "Operational header, what each stage said about itself")] = "5.6",
        [CheckReach.Key("15.10 Run", "Reason records, the resolved count")] = "5.6",
        [CheckReach.Key("15.10 Run", "Reason records, the never-entered count")] = "8.1",
        [CheckReach.Key("15.10 Run", "Reason records, one row per reason with the reason track mark")] = "5.6",
        [CheckReach.Key("15.10 Run", "Harness, passed")] = "5.6",
        [CheckReach.Key("15.10 Run", "Harness, failed")] = "5.6",
        [CheckReach.Key("15.10 Run", "Harness, unexamined")] = "5.6",
        // Contradiction D's own case. The exporter is a phase 6 component and
        // this row is the surface it writes.
        [CheckReach.Key("15.4 The two surfaces", "The exported report")] = "6.11",

        // Contradiction F. This row names four elements and they are drawn at
        // three different points, so the row is read as four claims. See
        // Elements below for why the decomposition is here and not in the
        // document.
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, candles")] = "1.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, a volume pane")] = "1.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the moving averages")] = "3.1",
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart, the level bands")] = "3.4",

        [CheckReach.Key("15.5 The mark vocabulary", "Volume profile")] = "3.3",
        // 4.4 is "The plan column mark and the tables", so this mark is owed a
        // phase later than the section it sits in.
        [CheckReach.Key("15.5 The mark vocabulary", "Momentum panel")] = "3.5",
        // Drawn from levels, which arrive at 3.4, and used by the universe
        // and tonight screens. 5.1 is where the first of those exists, and a
        // mark with no screen to sit on is a mark nothing can be asserted about.
        // Both need a listing and a reason behind them, which phase 5 is the
        // first to write.
        [CheckReach.Key("15.5 The mark vocabulary", "Listing strip")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "Watch list")] = "5.4",
        [CheckReach.Key("15.7 Tonight", "Reasons, per row")] = "5.6",

        // 19.2's: the three marks, Tonight's top and the date line's night, the chart of what is behind a stock, and the
        // night's operations and reason totals the Run page draws in Tonight's place.
        [CheckReach.Key("15.5 The mark vocabulary", "Family tag")] = "19.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Setup tile")] = "19.2",
        [CheckReach.Key("15.5 The mark vocabulary", "What is behind it")] = "19.2",
        [CheckReach.Key("15.7 Tonight", "Tonight's setups")] = "19.2",
        [CheckReach.Key("15.7 Tonight", "Tonight's buy points")] = "19.2",
        [CheckReach.Key("15.7 Tonight", "The night's state, a night not yet run drawing no notice but the date line saying when tonight's night runs in New York's time")] = "19.2",
        [CheckReach.Key("15.18 The decision card", "What is behind it")] = "19.2",
        [CheckReach.Key("15.9 Name", "Swing readings, the chart of what is behind the stock beneath them")] = "19.2",
        [CheckReach.Key("15.10 Run", "How last night went, how long the night took")] = "19.2",
        [CheckReach.Key("15.10 Run", "How last night went, the harness verdict")] = "19.2",
        [CheckReach.Key("15.10 Run", "Research and spend, from 19.7 what research spent on the night's day and in its month against their caps")] = "19.7",
        [CheckReach.Key("15.10 Run", "Research and spend, the reports carrying fresh prose against reused")] = "19.7",
        [CheckReach.Key("15.10 Run", "Reason totals")] = "19.2",

        // 19.3's: every setup card built one way, its header, guide, picks as rows of its own, one line and stocks one gate
        // short, its rule's tabs, chips, share line, numbers, funnel bar and expander, and the heavyweights card's tiles,
        // sectors, empty sectors' reasons, return since bought and standing tonight.
        [CheckReach.Key("15.7 Tonight", "A family's card, a header naming the setup in its tint with a pill for its standing")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card, a reading guide for every setup card behind a press, where the key it repeated stood")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card, its live rule's picks drawn as rows of its own in the setup's order, each ticker opening the stock's chart page with the company beneath it")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card, one line naming the gate that stopped the most of the members reaching it and its empty stretch against its usual longest or the completed stretches it holds of the thirty a usual stretch waits for")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card, behind an expander naming their count the stocks one gate short of its buy point, each with the gate it missed and its words beneath the pointer and the family's three numbers")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a tab a rule beneath the card's header naming the live rule or the provisional rule first and then each registered variant by the number of its first registration and the settings it differs on in short words written by code from the register's parameters through one table of short words an evaluator")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the chosen rule's settings as chips with its sentence a click away")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a chosen variant's differing chips marked")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, one line naming the stocks it shares with the live rule tonight and those it adds and drops, the stocks it qualified against the live rule's qualifying stocks on the S&P 500 and its picks against the live rule's picks on the S&P 400 and 600 and for the dip")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its own picks with their plans and the family's three numbers in place of the live rule's rows")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the funnel drawn as one bar a gate as long as the share of the members reaching it that passed it with how many passed of how many reached it beside it and the gate that stopped the most of those reaching it marked and named, or a first gate passing no member marked so")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, behind an expander naming the count forming")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, four tiles counting its holdings and the sectors of the eleven holding one and stating its return since the last rebalance beside the equal-weighted return of the funds of the sectors it holds over the same sessions and the sessions to the next rebalance")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the holdings grouped by sector under each sector's heading with its fund and the fund's return over the look-back to the night")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, each empty sector with why its book bought nothing there")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its return since bought")] = "19.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, a pill saying whether it is still leading or lost its lead or is below its 200-day average read off tonight's closes by the rule's own functions and marked as information only")] = "19.3",

        // 19.4's: paper trading's rows, its parts standing in the place of the table of every account, and the trade log's two.
        [CheckReach.Key("15.21 Paper trading", "Order changes")] = "24.47",
        [CheckReach.Key("15.21 Paper trading", "Your account")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "The tiles")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "The chart")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "The chart's key")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "What the system bought")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "An open trade")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "A closed trade")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "What the variants did differently")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "Rule scorecard")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "Your own trades")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "An account's test years verdict")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "An account's record since registration")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "An account's start and the version it counts")] = "19.4",
        [CheckReach.Key("15.21 Paper trading", "The lines beneath")] = "19.4",

        // 19.5's: Universe's tiles, search, sorting, rows a page, chips, readings' bars, phone cards and corrections, and
        // the Run page's fold.
        [CheckReach.Key("15.8 Universe", "Sector tiles")] = "19.5",
        [CheckReach.Key("15.8 Universe", "Search")] = "19.5",
        [CheckReach.Key("15.8 Universe", "Sorting")] = "19.5",
        [CheckReach.Key("15.8 Universe", "Rows a page")] = "19.5",
        [CheckReach.Key("15.8 Universe", "Near a level")] = "19.5",
        [CheckReach.Key("15.8 Universe", "One gate short")] = "19.5",
        [CheckReach.Key("15.8 Universe", "The readings' bars")] = "19.5",
        [CheckReach.Key("15.8 Universe", "On a phone")] = "19.5",
        [CheckReach.Key("15.8 Universe", "Corrections")] = "19.5",
        [CheckReach.Key("15.10 Run", "Corrections")] = "19.5",

        // 19.6's: the Queue's reports written by hand, and from its correction of 2026-10-14 the Write now press.
        [CheckReach.Key("15.15 Queue", "Written by hand")] = "19.6",
        [CheckReach.Key("15.15 Queue", "Write now")] = "19.6",

        // Phase 9's rows, placed at the checkpoints that draw them so each reads
        // as out of scope rather than unexamined until it lands. The request
        // store they rest on is declared at 9.2 with the components that write
        // it, rather than here ahead of them.
        [CheckReach.Key("15.7 Tonight", "Research, per row")] = "9.1",
        // The ask writes a request, and the store it writes to is 9.2's, so the row
        // comes into scope with the thing behind it rather than with the screen.
        [CheckReach.Key("15.7 Tonight", "Ask for a report")] = "9.2",
        [CheckReach.Key("15.15 Queue", "Outstanding")] = "9.3",
        [CheckReach.Key("15.15 Queue", "Being written")] = "9.3",
        [CheckReach.Key("15.15 Queue", "Settled")] = "9.3",
        [CheckReach.Key("15.15 Queue", "Take it out")] = "9.3",
        [CheckReach.Key("15.16 Watch list", "Add a name, on this page it stands in place of a box of its own")] = "19.7",
        [CheckReach.Key("15.16 Watch list", "Add a name, which adds the name it finds while the list holds fewer than twenty and otherwise gives way to a line saying the limit is reached")] = "19.7",
        [CheckReach.Key("15.16 Watch list", "Add a name, the same press beside a name on its own page")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Add a name, a refusal with the line saying why for a name not of the index tonight or already watched or a twenty-first")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, in the order it was added")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, its company")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, its close and the day's change")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, its trend in a word")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, the reward to risk of its trade")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, the day it was added and a link to its page")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Each name watched, drawn for the newest night whether or not the list holds it")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, listed and its number")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, the first gate that stopped it with that gate's reason")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, what excluded it")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it, that no answer is stored for the night")] = "5.8",
        [CheckReach.Key("15.16 Watch list", "Take it out")] = "5.8",
        // The 12.2 correction's Past picks screen, the name page's region and the eighth mark.
        [CheckReach.Key("15.5 The mark vocabulary", "Trade line")] = "12.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Year line")] = "11.6",
        [CheckReach.Key("15.10 Run", "How last night went, a status mark and a headline naming the night's state as its own run log rows give it")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, four headline figures being the stocks read and the provider requests with the research spend and the steps run again")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, a time bar of the night's steps in six named groups showing where a stopped night stopped")] = "12.3",
        [CheckReach.Key("15.10 Run", "The market, a one-word label read by a stated rule")] = "12.3",
        [CheckReach.Key("15.10 Run", "The market, a gauge of the share of members above their 200-day average with the market gate's floor marked")] = "12.3",
        [CheckReach.Key("15.10 Run", "The market, the share above the 50-day average and the index's volume against its fifty-day average")] = "12.3",
        [CheckReach.Key("15.10 Run", "The market, a line of that share over the sixty sessions before the night that the store holds averages for")] = "12.3",
        [CheckReach.Key("15.10 Run", "From the index to tonight's list, a funnel of how many members passed each of the filter's checks in turn down to those left after the exclusions")] = "12.3",
        [CheckReach.Key("15.10 Run", "From the index to tonight's list, the count listed with a link opening tonight's list")] = "12.3",
        [CheckReach.Key("15.10 Run", "The detail")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Night status")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Market gauge")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Breadth line")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Funnel bars")] = "12.3",
        // 19.7's: the Run page's trades line, its monthly run, its two headings, the night's lengths of time and the setup
        // families' rules; the three marks in the three it retires' places; the Watch list's two rows; the Loop page's
        // three; the Ledger's one; and the researched list's five.
        [CheckReach.Key("15.10 Run", "The trades line")] = "19.7",
        [CheckReach.Key("15.10 Run", "The monthly run")] = "19.7",
        [CheckReach.Key("15.10 Run", "Health and Research")] = "19.7",
        [CheckReach.Key("15.10 Run", "How last night went, every length of time on the page in whole minutes and seconds from 19.7")] = "19.7",
        [CheckReach.Key("15.10 Run", "The setup families, from 19.7 the registered rules grouped under a heading row a setup in its tint with the level every rule of it shares")] = "19.7",
        [CheckReach.Key("15.10 Run", "The setup families, each rule named by its short words with its full name and where its record counts from and why it restarted under the pointer")] = "19.7",
        [CheckReach.Key("15.10 Run", "The setup families, its verdict in the newest per-rule test")] = "19.7",
        [CheckReach.Key("15.5 The mark vocabulary", "Chance of luck")] = "19.7",
        [CheckReach.Key("15.5 The mark vocabulary", "Edge bars")] = "19.7",
        [CheckReach.Key("15.5 The mark vocabulary", "Decile strip")] = "19.7",
        [CheckReach.Key("15.16 Watch list", "A name's nearest setup")] = "19.7",
        [CheckReach.Key("15.16 Watch list", "Its distance and its report")] = "19.7",
        [CheckReach.Key(LoopPage, "The summary")] = "19.7",
        [CheckReach.Key(LoopPage, "What a change must pass")] = "19.7",
        [CheckReach.Key(LoopPage, "A proposal's row")] = "19.7",
        [CheckReach.Key(LedgerPage, "The business-first family")] = "19.7",
        [CheckReach.Key("15.8 Universe", "A report's staleness")] = "19.7",
        [CheckReach.Key("15.8 Universe", "The move since written")] = "19.7",
        [CheckReach.Key("15.8 Universe", "The sections held")] = "19.7",
        [CheckReach.Key("15.8 Universe", "Why it was written")] = "19.7",
        [CheckReach.Key("15.8 Universe", "The researched order")] = "19.7",

        // 19.8's, on the operator's addendum of 2026-10-15: Tonight's card of the stocks one gate short.
        [CheckReach.Key("15.7 Tonight", "Tonight's stocks one gate short")] = "19.8",

        // 19.11's, on the operator's rulings of 2026-10-16: the chart page's ten and the Run page's time of every page.
        [CheckReach.Key("15.22 Chart", "Masthead")] = "19.11",
        [CheckReach.Key("15.22 Chart", "The report line")] = "19.11",
        [CheckReach.Key("15.22 Chart", "The interval and the levels")] = "19.11",
        [CheckReach.Key("15.22 Chart", "The chart")] = "19.11",
        [CheckReach.Key("15.22 Chart", "What happened")] = "22.36",
        [CheckReach.Key("15.22 Chart", "The averages")] = "19.11",
        [CheckReach.Key("15.22 Chart", "Volume")] = "19.11",
        [CheckReach.Key("15.22 Chart", "The marks")] = "19.11",
        [CheckReach.Key("15.22 Chart", "Tonight's plan")] = "19.11",
        [CheckReach.Key("15.22 Chart", "Under the pointer")] = "19.11",
        [CheckReach.Key("15.22 Chart", "The figures")] = "19.11",
        [CheckReach.Key("15.10 Run", "Every page's time")] = "19.11",
        [CheckReach.Key(LedgerPage, "Which readings go with winners")] = "19.12",
        [CheckReach.Key("15.9 Name", "Insiders")] = "19.13",
        [CheckReach.Key("15.10 Run", "The local model's runs")] = "20.1",
        [CheckReach.Key("15.7 Tonight", "The drift's tone variant")] = "20.4",
        [CheckReach.Key(LoopPage, "The idea generator's proposals")] = "20.9",
        [CheckReach.Key(LedgerPage, "What the release readings came to")] = "20.8",
        [CheckReach.Key(LedgerPage, "The readings' sources")] = "21.6",
        [CheckReach.Key(LoopPage, "A change reading a release reading")] = "20.8",
        [CheckReach.Key("15.5 The mark vocabulary", "Earnings dots")] = "20.12",
        [CheckReach.Key("15.5 The mark vocabulary", "Income bars")] = "20.12",
        [CheckReach.Key("15.5 The mark vocabulary", "Target marker")] = "20.12",
        [CheckReach.Key("15.22 Chart", "The graphs")] = "20.12",
        [CheckReach.Key("15.5 The mark vocabulary", "Target range")] = "20.13",
        [CheckReach.Key("15.22 Chart", "The firm actions")] = "20.13",
        [CheckReach.Key("15.22 Chart", "The analysts by name")] = "20.13",
        [CheckReach.Key("15.10 Run", "Is the list finding new stocks, a bar for each of the last twenty evenings split into the names new that evening and those the evening before also listed")] = "12.3",
        [CheckReach.Key("15.10 Run", "Is the list finding new stocks, the night's split in words")] = "12.3",
        [CheckReach.Key("15.10 Run", "Research and spend, the month's spend against the month cap")] = "12.3",
        [CheckReach.Key("15.10 Run", "Research and spend, the reports the paid model wrote on each of the last seven nights")] = "12.3",
        [CheckReach.Key("15.10 Run", "Research and spend, the reports written over those nights")] = "12.3",
        [CheckReach.Key("15.10 Run", "How each report did, one row per report over the seven nights with its stock and day and what it cost")] = "12.6",
        [CheckReach.Key("15.10 Run", "How each report did, a cell per section saying whether it passed first time or on retry or was left out with why or was not warranted, with what its own calls cost and none of a trial's")] = "12.6",
        [CheckReach.Key("15.10 Run", "How each report did, the two cases' cell marked where a draft of the pass carried a figure on both sides, with how many of the newest twenty reports' two cases did")] = "12.6",
        [CheckReach.Key("15.10 Run", "How each report did, each section's share passed first time and its share left out over the newest twenty reports that warranted it")] = "12.6",
        [CheckReach.Key("15.10 Run", "Anything to worry about, a checklist of plain items each turning red with its reason where it fails")] = "12.3",
        [CheckReach.Key("15.10 Run", "Anything to worry about, every stock holding the night's prices and every step of the night finished")] = "12.3",
        [CheckReach.Key("15.10 Run", "Anything to worry about, no research document refused and no section fallen back")] = "12.3",
        [CheckReach.Key("15.10 Run", "Anything to worry about, every company awaiting a quarter asked on schedule")] = "12.3",
        [CheckReach.Key("15.10 Run", "Anything to worry about, the four harness counts beneath")] = "12.3",
        [CheckReach.Key("15.10 Run", "Anything to worry about, no paid model a job uses within thirty days of its retirement date, and where one is its profile named with its job and date")] = "12.6",
        [CheckReach.Key("15.10 Run", "Anything to worry about, no report whose pass ran on the night's session costing more than section 17 names, and where one did its stock named with its cost")] = "12.6",
        // The store's copy, the operator's ruling of 2026-10-02, and the 13.10 correction of 2026-10-08.
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopyLine)] = "13.10",
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopiedItem)] = "13.10",
        [CheckReach.Key("15.10 Run", Checks.FixtureExpectations.StoreCopiesKeptItem)] = "13.10",
        // The cards' rule, 17.2: the card's row as its fourteen parts, and the checklist's item on a live rule past its mark.
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the choice kept in the link under the family's own key by a handler merging the key into the query the link holds")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the live rule drawn where the link names none or names a rule that does not stand")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a variant chosen redraws the card from that rule's rows under the band saying it is scored in the background and not the live rule and its picks are not tonight's list")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its words written by code from its parameters with the clauses the live rule's words lack marked")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the chosen rule's funnel with each gate and how many members passed it and every gate before, or that the night did not evaluate the rule")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the stretch line saying how many nights the rule has listed nothing for against the mark its own past empty nights set and flagged past it, or how far the floors are from being met while no mark is drawn")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, under a breakout card the breakouts forming with the count forming and the rows drawn and the nearest misses first")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, each forming member with the price it would have to close above and the volume the rule would need against tonight's")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, its ranges' ratio and the gates it still fails and its next report where one falls within the window")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, a line where the market check closed the rule's list")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, the closing line that the rule reads its other gates that night as on any other and lists five at most")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, on the S&P 400 or 600 where no variant stands before a freeze the provisional rule alone with the line that no variant is registered before its freeze")] = "17.2",
        [CheckReach.Key("15.7 Tonight", "A family's card's rule, on the S&P 400 or 600 a variant reading no market check listed after the provisional rule by its registration's words, which end on the market check off")] = "19.1",
        [CheckReach.Key("15.10 Run", "Anything to worry about, no live rule gone longer without a pick than its own past empty nights say it does, and where one has its family named with its stretch against its mark")] = "17.2",
        [CheckReach.Key("15.10 Run", "Anything to worry about, the newest monthly run having held every step it ran, and where it stopped its month and step named with why")] = "17.10",
        // The fundamentals-first family's card, 17.8.
        [CheckReach.Key("15.7 Tonight", "The fundamentals-first family's card")] = "17.8",
        // The 9.2 correction of 2026-10-03, a drain that stops on an error.
        [CheckReach.Key("15.10 Run", "Anything to worry about, no drain stopped on an error, and where one did the time it started named with its error")] = "9.2",
        [CheckReach.Key("15.5 The mark vocabulary", "Freshness bars")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Research bars")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Checklist")] = "12.3",
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, a choice of the versions running beside the live list kept in the link")] = "12.3",
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, the names only the live list picked and those both picked and those only the version picked with the setting that made the difference beside each name only one side picked")] = "12.3",
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, two overlapping rings holding the three counts")] = "12.3",
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, the version's picks over the last twenty evenings with the share the live list also picked and the evenings it picked a stock the live list did not")] = "12.3",
        [CheckReach.Key("15.10 Run", "Compare tonight's picks, picks alone with no figure from how a pick turned out")] = "12.3",
        [CheckReach.Key("15.5 The mark vocabulary", "Overlap rings")] = "12.3",
        [CheckReach.Key("15.7 Tonight", "The night's state, a notice at the top naming the night's state as the Run page's headline names it")] = "12.3",
        [CheckReach.Key("15.7 Tonight", "The night's state, on a night that did not finish that a plan on the page may be from the night before it with a link opening the night's row of the Run page")] = "26.1",
        [CheckReach.Key("15.7 Tonight", "The night's state, a one-line note where the night finished")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, each try so far with the step it stopped at and its reason while the night waits to try again or is left unfinished")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, a press running the rest of a night left unfinished")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, the commit the night was built from")] = "12.3",
        [CheckReach.Key("15.10 Run", "How last night went, each index's members beside the time to the close on a night that read more than one index")] = "15.1",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, one row per member whose stored result missed exactly one of the five gates and carries no exclusion")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, nearest to qualifying first with a tie in the list's own order")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, drawing the places the list leaves of the twenty")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, a line above them stating how many are drawn of how many are one gate short")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, what a row of the list carries")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, the gate it missed in place of the gates")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, what it had against the bar it needed in plain words")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, how far short that is as a share of the bar")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, the trade its plan states")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, one line above the rows stated once saying they would qualify if the market turned")] = "12.7",
        [CheckReach.Key("15.7 Tonight", "Close to a buy point, a key saying it recommends nothing")] = "12.7",

        // 13.1, a family's card. The label and the note a second family brings are drawn once breakouts land.
        [CheckReach.Key("15.7 Tonight", "A family's card, one card a family in the page's order")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the family's rule in a sentence")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the day its rule went live or the words saying it is provisional")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, how many it lists tonight with how many variants are scored beside it")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the stock with a label for each other family it qualified under")] = "13.2",
        [CheckReach.Key("15.7 Tonight", "A family's card, the state its reported quarters give it")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the buy and the stop and the target")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the reward to risk")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, the positive and negative stories of the thirty days before")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, a note for each stock it passed that a trade still open holds back")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, a note for each stock the page lists under an earlier family")] = "13.2",
        [CheckReach.Key("15.7 Tonight", "A family's card, a note counting the stocks past its five")] = "13.1",
        [CheckReach.Key("15.7 Tonight", "A family's card, a line saying why where it lists none")] = "13.1",

        // 13.5, the pages around the setup families.
        [CheckReach.Key("15.7 Tonight", "The market line, whether the market check left the lists open with the breadth and its floor")] = "13.5",
        [CheckReach.Key("15.7 Tonight", "The market line, the buy points the page lists and how many setups list one")] = "13.5",
        [CheckReach.Key("15.7 Tonight", "The market line, the stocks close to a buy point")] = "13.5",
        [CheckReach.Key("15.7 Tonight", "The market line, the trades still open linking to Paper trading's Accounts")] = "24.59",
        [CheckReach.Key("15.9 Name", "The setup the page lists the name under, the setup that lists it with its place and the other setups it qualified under")] = "13.5",
        [CheckReach.Key("15.9 Name", "The setup the page lists the name under, a sentence for a setup that passed it and holds it back")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, one row a setup in the page's order")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, live with the day its rule was registered or provisional")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, the variants scored beside it")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, what it lists on the night and the trades listed under it so far")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, its record against what it waits for or the words saying it starts at the freeze")] = "13.5",
        [CheckReach.Key("15.10 Run", "The setup families, one row a registered rule")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, each setup's live rule first")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, the trades its own list kept")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, those decided with their edge over their benchmark in multiples of the risk")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, its whole blocks against the look they wait for")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, the level its looks are read at")] = "13.9",
        [CheckReach.Key("15.10 Run", "The setup families, the sector heavyweights' registered rules among them, each holding's edge its percent return less its size cut's and counted in the block of the session it ended on")] = "14.6",
        [CheckReach.Key("15.10 Run", "The setup families, beside each rule the session its record counts from")] = "14.1",
        [CheckReach.Key("15.10 Run", "The setup families, where a replay at its registration found a trade differing, that it restarted there and why")] = "14.1",
        // 14.3, the sector heavyweights on the pages.
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, after the setup families' cards on a night they drew the page's list, whatever the market check read")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the family's rule in a sentence and the day its live rule registered with the variants kept beside it or the words saying it is provisional where no freeze registered it")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, one row a holding at the night's close")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the sectors in order")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the session it was bought on")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its lead over its sector at the rebalance that last read it")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, its close against its 200-day average")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the stocks the last rebalance bought")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, each holding sold at it or since, with the session and why")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, the next rebalance's date")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card, a line saying why where it holds none")] = "14.3",
        [CheckReach.Key("15.9 Name", "Held by the sector heavyweights")] = "14.3",
        [CheckReach.Key("15.7 Tonight", "Still open, one row per stock that passed every gate on the night with nothing excluding it but an open trade while a trade the live list recommended for it on an earlier night is still open on this one")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, the night that trade was listed on")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, the trade line")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, where the price stands against that trade's stop and target")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, whether the trade ended at this night's own close and frees the stock from the next night")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, before the rule reaches the filter the stock stands on the list as well and is marked as listed again while that trade is open")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, once the rule reaches the filter the stock is excluded there and drawn here alone")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, a line where there is none")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "Still open, a key saying it is not a new trade")] = "12.2",
        [CheckReach.Key("15.9 Name", "On the list before")] = "12.2",
        // 12.6's correction drawing the news on the name page.
        [CheckReach.Key("15.9 Name", "News")] = "12.6",
        [CheckReach.Key("15.9 Name", "Member readings")] = "15.2",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the mid and small cap indices' members holding four dated rating counts against nine in ten of them")] = "15.2",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the ratings refresh's runs against five with the asks they made and the failed among them and the stocks holding a stored answer")] = "21.6",
        [CheckReach.Key("15.10 Run", "The setup families, beside each rule's edge its edge after each trade's own round trip at the published table over the trades priced")] = "15.2",
        [CheckReach.Key("15.7 Tonight", "The list, the positive and negative stories of the thirty days before the night as the name page's bar counts them")] = "12.6",
        [CheckReach.Key("15.10 Run", "Research and spend, the news labeller's line naming the local model it labelled on and saying it spent nothing with the articles labelled and the unreadable answers by cause and the stories the runtime did not answer and what stopped it and why and a paid run's line read on the rows it wrote with what its labelling cost and the month's against its limit")] = "12.6",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights the news labeller ran against twenty with its measured duration and its month's spend and the share of answers refused for a digit")] = "12.6",
        // The fundamentals item's screens, a 12.2 correction, each part owed where it is drawn.
        [CheckReach.Key("15.7 Tonight", "The list, the state-first order from the first night whose readings are stored and a night before it in the filter's own order")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "The list, the state its reported quarters give it beside the trend")] = "12.2",
        [CheckReach.Key("15.7 Tonight", "The list, what the numbers say while the state is under the pointer or holds focus")] = "12.2",
        [CheckReach.Key("15.9 Name", "What the numbers say, a heading carrying the state and the quarter it was read from")] = "12.2",
        [CheckReach.Key("15.9 Name", "What the numbers say, one sentence per reading written from section 4's patterns")] = "12.2",
        [CheckReach.Key("15.9 Name", "What the numbers say, a sentence saying so where a reading is absent or read over too few quarters")] = "12.2",
        [CheckReach.Key("15.9 Name", "What the numbers say, the quarters the readings read with the dates each was filed and reported on")] = "12.2",
        [CheckReach.Key("15.9 Name", "What the numbers say, the full numbers table folded beneath them")] = "12.2",
        [CheckReach.Key("15.15 Queue", "Which lane would write one")] = "9.4",
        [CheckReach.Key("15.15 Queue", "When each will be written")] = "11.2",
        [CheckReach.Key("15.15 Queue", "A drain that stopped, the newest drain that stopped on an error outside a pass")] = "9.2",
        [CheckReach.Key("15.15 Queue", "A drain that stopped, the time it started in New York's time and the error it stopped on")] = "9.2",
        [CheckReach.Key("15.15 Queue", "A drain that stopped, stated above the requests until a pass starts after it")] = "9.2",
        [CheckReach.Key("15.15 Queue", "A drain that stopped, nothing where no drain stopped")] = "9.2",
        [CheckReach.Key("15.7 Tonight", "The report's state")] = "11.3",
        [CheckReach.Key("15.8 Universe", "Filters")] = "5.1",

        [CheckReach.Key("15.9 Name", "Why it is here")] = "5.4",
        [CheckReach.Key("15.9 Name", "The short version")] = "6.8",
        [CheckReach.Key("15.9 Name", "What it sells, the numbers, the cycle, the two cases, the risks")] = "6.8",
        // The lines were drawn from 6.5 and nothing in section 15 claimed them until the
        // 5.8 correction that stopped them carrying the draft a checker refused.
        [CheckReach.Key("15.9 Name", "The case for and the case against")] = "5.8",
        [CheckReach.Key("15.9 Name", "How far each band is")] = "5.8",
        [CheckReach.Key("15.9 Name", "Level evidence")] = "3.4",
        [CheckReach.Key("15.9 Name", "The risks as parts")] = "5.8",
        [CheckReach.Key("15.9 Name", "Contents")] = "5.8",
        [CheckReach.Key("15.9 Name", "Sections left out")] = "6.5",
        // The four parts phase 11's document pass wrote before any of them is drawn, each
        // owed at the checkpoint that builds it and out of scope until that one lands.
        [CheckReach.Key("15.9 Name", "Each move beside its group")] = "11.5",
        // 12.3's Calibration region, each part owed where it is drawn.
        [CheckReach.Key("15.10 Run", "The shape clock, the ordinary nights under the open filter version against the sixty the calibration waits on")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, every event night with what made it one")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, each gate's median count through it against its band")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, the list's median size against its band")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, drawn as not yet measured until the trigger")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, said at the top of the page once the trigger is crossed")] = "12.3",
        [CheckReach.Key("15.10 Run", "The shape clock, each reason's share of the index as context")] = "12.3",
        [CheckReach.Key("15.10 Run", "What the two clocks can do")] = "12.3",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights run for the session the clock fell on against five")] = "12.3",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the research passes carrying a recorded cost against twenty")] = "12.3",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights the version step replayed both kinds against five")] = "12.3",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the resolved event-book setups against 250")] = "12.3",
        [CheckReach.Key("15.10 Run", "What else is waiting on a count, the nights of trend labels under the third trend version against sixty")] = "12.3",
        // 12.4's proposal, each part owed where it is drawn.
        [CheckReach.Key("15.10 Run", "The shape proposal, each gate's setting held and proposed with its median count and the list's under each against their bands")] = "12.4",
        [CheckReach.Key("15.10 Run", "The shape proposal, every gate no value in its range brings inside its band named as a finding")] = "12.4",
        [CheckReach.Key("15.10 Run", "The shape proposal, beside it the non-empty blocks approving one of its moves on the Loop page would restart")] = "12.4",

        // 12.6's switch, each part owed where it is drawn.
        [CheckReach.Key("15.7 Tonight", "Night header, names the swing filter listed")] = "12.6",
        [CheckReach.Key("15.7 Tonight", "The list, one row per name on the list")] = "12.6",
        [CheckReach.Key("15.7 Tonight", "The list, ordered by the state its reported quarters give it and within a state by the swing filter's reward to risk then strength then band strength")] = "12.6",
        [CheckReach.Key("15.7 Tonight", "The list, a line naming the rule that listed the evening")] = "12.6",
        [CheckReach.Key("15.7 Tonight", "The list, the gates with the values that decided them")] = "12.6",
        [CheckReach.Key("15.7 Tonight", "An evening before the switch, drawn as it was listed")] = "12.6",
        [CheckReach.Key("15.10 Run", "The list from night to night, how many of the night's names were on the list the evening before")] = "12.6",
        [CheckReach.Key("15.10 Run", "The list from night to night, how many at least once over the five evenings before")] = "12.6",
        [CheckReach.Key("15.10 Run", "The list from night to night, how many over the twenty evenings before")] = "12.6",
        // 12.7's edge half and near misses, each part owed where it is drawn.
        [CheckReach.Key("15.10 Run", "The edge clock, each swing family candidate's non-empty blocks against the 8 its first look is read at")] = "12.7",
        [CheckReach.Key("15.10 Run", "The edge clock, its resolved setups")] = "12.7",
        [CheckReach.Key("15.10 Run", "The edge clock, its share against its planned break-even and calibrated null from the floor on and nothing below it")] = "12.7",
        [CheckReach.Key("15.10 Run", "The edge clock, that the first look can retire or leave a candidate and never promote one")] = "12.7",
        [CheckReach.Key("15.10 Run", "The edge clock, that from 19.7 no look promotes one and a rule changes only through the monthly test with the operator's approval or on the operator's own word")] = "19.7",
        [CheckReach.Key("15.10 Run", "The edge clock, each variant with the filter version it was defined against and the settings the live filter has since moved")] = "12.7",
        [CheckReach.Key("15.10 Run", "Near misses, the setups the filter admitted")] = "12.7",
        [CheckReach.Key("15.10 Run", "Near misses, beside each gate and each exclusion the setups it alone rejected with every other gate passing")] = "12.7",
        [CheckReach.Key("15.10 Run", "Near misses, each group against its own planned break-even and calibrated null")] = "12.7",
        [CheckReach.Key("15.10 Run", "Near misses, every figure withheld below the block floor")] = "12.7",
        // 12.2's gates and funnel, each part owed where it is drawn.
        [CheckReach.Key("15.9 Name", "Gates, each of the five gates with whether it passed and why")] = "12.2",
        [CheckReach.Key("15.9 Name", "Gates, the setup's family and whether the trigger's event happened")] = "12.2",
        [CheckReach.Key("15.9 Name", "Gates, the trade read from the ladder's first tranche and from the one swing plan that night's live rule used with that plan marked and no candidate's plan drawn whichever filter version the night ran under")] = "12.2",
        [CheckReach.Key("15.9 Name", "Gates, the exclusions with a key saying how to read it")] = "12.2",
        [CheckReach.Key("15.10 Run", "Swing filter funnel, how many members each gate passed in order and how many it removed")] = "12.2",
        [CheckReach.Key("15.10 Run", "Swing filter funnel, the setup's families on a night that held a breakout")] = "12.2",
        [CheckReach.Key("15.10 Run", "Swing filter funnel, what each exclusion removed and how many pass")] = "12.2",
        [CheckReach.Key("15.10 Run", "Swing filter funnel, the version the night ran under")] = "12.2",
        // 12.1's readings, each part owed where it is drawn.
        [CheckReach.Key("15.7 Tonight", "Night header, the night's breadth with the share above the 50-day average beside it as context")] = "12.1",
        [CheckReach.Key("15.8 Universe", "The table, relative strength")] = "12.1",
        [CheckReach.Key("15.8 Universe", "The table, the pullback from the recent high in typical days")] = "12.1",
        [CheckReach.Key("15.8 Universe", "The table, the volume while it came down")] = "12.1",
        [CheckReach.Key("15.8 Universe", "The table, the tightness of the range")] = "12.1",
        [CheckReach.Key("15.9 Name", "Swing readings, the return over 63 sessions and over 126 sessions with each one's place among the members' returns")] = "12.1",
        [CheckReach.Key("15.9 Name", "Swing readings, the highest high of the last 20 sessions and how far the close sits below it in typical days' moves")] = "12.1",
        [CheckReach.Key("15.9 Name", "Swing readings, the median volume of the sessions since that high against the fifty-day average")] = "12.1",
        [CheckReach.Key("15.9 Name", "Swing readings, the mean true range of the last ten sessions against the last fifty")] = "12.1",
        [CheckReach.Key("15.9 Name", "Swing readings, a key saying how to read it")] = "12.1",
        [CheckReach.Key("15.10 Run", "Market reading, the night's breadth with how many members it was counted over")] = "12.1",
        [CheckReach.Key("15.10 Run", "Market reading, the share above the 50-day average beside it as context")] = "12.1",
        [CheckReach.Key("15.10 Run", "Market reading, the index's median volume against its fifty-day average")] = "12.1",
        // 11.6 read the Peers row as its parts, each owed where the table is drawn.
        [CheckReach.Key("15.9 Name", "Peers, beneath the table of the biggest moves")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, the name's own row marked and then at most ten members of its group by price alone")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, those sharing its industry first and then by how closely each one's daily moves followed the name's")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, each row carrying how closely it moved with the name")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, whether it shares the name's industry")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, the close")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, each ticker a link to its own page that draws its year line while the pointer is over it")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, how far it sits below the stored year's high")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, its return over sixty sessions")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, its trend state")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, the distance row mark")] = "11.6",
        [CheckReach.Key("15.9 Name", "Peers, a key saying how to read it")] = "11.6",
        // 11.7 read the Earnings reactions row as its parts, each owed where the record is drawn; its place is 18.3's,
        // which states where 18.1 moved it.
        [CheckReach.Key("15.9 Name", "Earnings reactions, one row per print over the calendar's year behind")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, each row carrying its report date")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, its timing")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, the session it moved on")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, the estimate")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, the actual")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, the provider's surprise")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, that session's move")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, a print with no filed estimate saying none was filed")] = "11.7",
        [CheckReach.Key("15.9 Name", "Earnings reactions, a key saying how to read it")] = "11.7",
        // 11.8 read the Dividend row as its parts, each owed where the lines are drawn.
        [CheckReach.Key("15.9 Name", "Dividend, in the numbers section")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, from the newest filing alone")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, the forward annual rate")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, the forward yield as the provider states it")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, the payout ratio")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, the ex-dividend date and the pay date")] = "11.8",
        [CheckReach.Key("15.9 Name", "Dividend, nothing where the provider files none")] = "11.8",
        // Decomposed at 6.5, each into the part the judge's verdict draws and the
        // parts the research runner draws. The line saying research is missing or
        // naming the trigger that fired is a reading of the stores this checkpoint
        // judges; a control that writes research with its cost stated, and the stored
        // sections rendered with their dates, need the runner and the prose it
        // writes, which arrive at 6.8.
        [CheckReach.Key("15.9 Name", "Research not yet written, the researched sections absent with one line saying they have not been written")] = "6.5",
        [CheckReach.Key("15.9 Name", "Research not yet written, a control that writes them with its cost stated before it is pressed")] = "6.8",
        [CheckReach.Key("15.9 Name", "Research not yet written, beside the computed sections rendered whole")] = "6.5",
        [CheckReach.Key("15.9 Name", "Research stale, the stored sections rendered with their own dates")] = "6.8",
        [CheckReach.Key("15.9 Name", "Research stale, one line naming which of the four triggers fired")] = "6.5",
        [CheckReach.Key("15.9 Name", "Research stale, the option to have them rewritten")] = "6.8",
        // Decomposed at 6.7, which draws the line and none of the sections: a written
        // section is drawn under its own date from 6.8, which is where research is first
        // written to be shown.
        [CheckReach.Key("15.9 Name", "Research paused, one line saying that research is paused and when it resumes")] = "6.7",
        [CheckReach.Key("15.9 Name", "Research paused, with the stored sections still rendered under their own dates")] = "6.8",
        [CheckReach.Key("15.9 Name", "Walk")] = "5.4",
        // 8.5 is "Reason verdicts on the run page" and 8.4 is "The shadow
        // column", so two rows of this section are owed three phases after it.
        [CheckReach.Key("15.10 Run", "Stale and failed, names carrying yesterday's bars")] = "5.6",
        [CheckReach.Key("15.10 Run", "Stale and failed, the stage a night stopped on")] = "5.6",
        [CheckReach.Key("15.10 Run", "Stale and failed, sections that fell back")] = "6.4",
        // Still here with the region's other parts although 6.3 reached it. This
        // map is the whole population of section 15's rows and their parts, in
        // both directions, rather than only the ones nothing asserts yet: a part
        // with no entry would inherit nothing, which is what contradiction D was.
        [CheckReach.Key("15.10 Run", "Stale and failed, documents refused by admissibility")] = "6.3",
        [CheckReach.Key("15.10 Run", "Tonight's order, the three orders of tonight's list over the twenty each would draw")] = "10.1",
        [CheckReach.Key("15.10 Run", "Tonight's order, the old order named as the benchmark")] = "10.1",
        [CheckReach.Key("15.10 Run", "Tonight's order, the setups each order drew")] = "10.1",
        [CheckReach.Key("15.10 Run", "Tonight's order, the setups whose whole window has closed")] = "10.1",
        [CheckReach.Key("15.10 Run", "Tonight's order, the blocks holding one against the floor")] = "10.1",
        [CheckReach.Key("15.10 Run", "Tonight's order, no comparison drawn before every order reaches it")] = "10.1",
        [CheckReach.Key("15.10 Run", "Candidates' records, the verdict field stating what the last look read and what triggers the next")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the nightly figure beside it labelled as monitoring")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the Poisson-binomial tail labelled and deciding nothing")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, each look's setups and the share they won against the bar the calibration set")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the level that look spent and whether it crossed its boundary")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the smallest excess that look could have detected")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the design effect and what a loss cost in multiples of the planned risk")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the setups entered and stopped on one session and those stopped out on a session the name reported on")] = "10.2",
        [CheckReach.Key("15.10 Run", "Candidates' records, the step the graph stands at with its level and the count of distinct trials")] = "12.5",
        [CheckReach.Key("15.10 Run", "Candidates' records, no name anywhere in it")] = "10.2",
        // 22.1's one, which the plan names as the dip's card.
        [CheckReach.Key("15.7 Tonight", "The short-term dip's card")] = "22.1",
        // 22.2's one, which the plan names as the Ledger page's dip counts.
        [CheckReach.Key(LedgerPage, "The short-term dip's setups")] = "22.2",
        // 22.4's one, which the plan names as section 15's chart page rows.
        [CheckReach.Key("15.22 Chart", "In brief")] = "22.4",
        [CheckReach.Key("15.9 Name", "A quarter's filing date")] = "22.40",
        [CheckReach.Key("15.9 Name", "A segment filed under a placeholder name")] = "22.40",
        [CheckReach.Key("15.9 Name", "A name filed in joined capitals")] = "22.40",
        [CheckReach.Key("15.9 Name", "A next report estimated")] = "22.40",
        [CheckReach.Key("15.9 Name", "The proof's awaited quarter and waiting story")] = "22.40",
        [CheckReach.Key("15.9 Name", "Entry check")] = "22.41",
        [CheckReach.Key("15.10 Run", "Names split for the first time")] = "22.42",
        [CheckReach.Key("15.10 Run", "Splits the share check does not read")] = "24.11",
        [CheckReach.Key("15.10 Run", "Background variants waiting for a slot")] = "24.19",
        [CheckReach.Key("15.9 Name", "No resistance level in the year")] = "22.41",
        [CheckReach.Key("15.9 Name", "A figure from before the newest report")] = "22.41",
        [CheckReach.Key("15.18 The decision card", "The entry check's line")] = "22.41",
        [CheckReach.Key("15.24 Home", "An idea's entry check")] = "22.41",
        [CheckReach.Key("15.18 The decision card", "The setup's record over the long history")] = "22.6",
        [CheckReach.Key("15.24 Home", "An idea's record over the long history")] = "22.6",
        [CheckReach.Key("15.7 Tonight", "A setup's record on its tile")] = "22.6",
        [CheckReach.Key("15.24 Home", "Watching, not buying")] = "22.16",
        [CheckReach.Key("15.18 The decision card", "A plan that buys at a zone")] = "22.16",
        [CheckReach.Key("15.24 Home", "Records and watched picks on the read-only copy")] = "22.17",
        [CheckReach.Key("15.9 Name", "A bar that arrived late")] = "22.40",
        [CheckReach.Key("15.10 Run", "Members missing from the night's day file")] = "22.40",
        // 22.6's two, which the addendum names as Tonight in one minute and the page's words at its foot.
        [CheckReach.Key("15.7 Tonight", "Tonight in one minute")] = "22.6",
        [CheckReach.Key("15.7 Tonight", "The market strip")] = "21.13",
        [CheckReach.Key("15.7 Tonight", "The market strip on the read-only copy")] = "21.13",
        [CheckReach.Key("15.7 Tonight", "Words used on this page")] = "22.6",
        // 22.8's two, which the plan names as the chart page's card beneath the brief read and the full page's.
        [CheckReach.Key("15.22 Chart", "Fundamentals")] = "22.8",
        [CheckReach.Key("15.9 Name", "Fundamentals")] = "22.8",
        // 22.9's one, which the plan names as the family's card on Tonight.
        [CheckReach.Key("15.7 Tonight", "Quality at a fair price's card")] = "22.9",
        // 22.13's one, which the plan names as the Fundamentals family's card in the fundamentals-first family's place.
        [CheckReach.Key("15.7 Tonight", "The Fundamentals family's card")] = "22.13",
        // 23.10's, on the operator's ruling of 2026-11-16, which the plan does not name.
        [CheckReach.Key("15.7 Tonight", "A book's own exit")] = "23.10",
        // 22.16's six, Home on the operator's ruling of 2026-11-01.
        [CheckReach.Key("15.24 Home", "The day")] = "22.16",
        [CheckReach.Key("15.24 Home", "Tonight's ideas")] = "22.16",
        [CheckReach.Key("15.24 Home", "How past ideas have done")] = "22.16",
        [CheckReach.Key("15.24 Home", "How it works")] = "22.16",
        [CheckReach.Key("15.25 History", "Counts by class and era")] = "23.1",
        [CheckReach.Key("15.25 History", "To read against the filings")] = "23.1",
        [CheckReach.Key("15.26 The AI stock picker", "The picker's scoreboard")] = "24.6",
        [CheckReach.Key("15.26 The AI stock picker", "The four accounts' chart")] = "24.6",
        [CheckReach.Key("15.26 The AI stock picker", "The AI stock picker's picks tonight")] = "24.6",
        [CheckReach.Key("15.26 The AI stock picker", "Where the AI looked")] = "24.6",
        [CheckReach.Key("15.26 The AI stock picker", "Replayed nights")] = "24.6",
        [CheckReach.Key("15.26 The AI stock picker", "An empty record")] = "24.13",
        [CheckReach.Key("15.26 The AI stock picker", "The facts it named")] = "24.14",
        [CheckReach.Key("15.26 The AI stock picker", "A pick made before it named its facts")] = "24.14",
        [CheckReach.Key("15.26 The AI stock picker", "An earlier version's picks")] = "24.14",
        [CheckReach.Key("15.26 The AI stock picker", "Within one index")] = "24.24",
        [CheckReach.Key("15.26 The AI stock picker", "The night's marks")] = "24.24",
        [CheckReach.Key("15.26 The AI stock picker", "A fixed 5")] = "24.24",
        [CheckReach.Key("15.26 The AI stock picker", "A pick past the cash")] = "24.24",
        [CheckReach.Key("15.26 The AI stock picker", "Its three accounts")] = "24.25",
        [CheckReach.Key("15.26 The AI stock picker", "The earlier version's picks across all three indices")] = "24.25",
        [CheckReach.Key("15.26 The AI stock picker", "One night at a time")] = "24.25",
        [CheckReach.Key("15.26 The AI stock picker", "Tonight's picks one at a time")] = "24.25",
        [CheckReach.Key("15.26 The AI stock picker", "Where each fact stands")] = "24.25",
        [CheckReach.Key("15.26 The AI stock picker", "Its own rules")] = "24.25",
        [CheckReach.Key("15.27 The case for promotion", "Every running revision against its variants")] = "24.17",
        [CheckReach.Key("15.27 The case for promotion", "A case")] = "24.17",
        [CheckReach.Key("15.27 The case for promotion", "No case")] = "24.17",
        [CheckReach.Key("15.27 The case for promotion", "The decision on selling at the take-profit during the day")] = "24.61",
        [CheckReach.Key("15.27 The case for promotion", "The stops tested beside the decision")] = "24.66",
        [CheckReach.Key("15.29 The AI judge's review", "The newest week")] = "24.34",
        [CheckReach.Key("15.29 The AI judge's review", "Earlier weeks")] = "24.34",
        [CheckReach.Key("15.29 The AI judge's review", "No review yet")] = "24.34",
        [CheckReach.Key("15.28 Reached today", "The day shown")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Recorded")] = "24.53",
        [CheckReach.Key("15.10 Run", "Pages against the night's records")] = "24.53",
        [CheckReach.Key("15.10 Run", "Every page swept")] = "24.56",
        [CheckReach.Key("15.15 Queue", "The off-peak run")] = "24.56",
        [CheckReach.Key("15.10 Run", "What a run overnight did not do")] = "26.1",
        [CheckReach.Key("15.10 Run", "A task the operator paused")] = "26.1",
        [CheckReach.Key("15.30 The bar", "The index menu")] = "26.1",
        [CheckReach.Key("15.30 The bar", "The search")] = "26.1",
        [CheckReach.Key("15.30 The bar", "The status light")] = "26.1",
        [CheckReach.Key("15.30 The bar", "A page whose own figures may be wrong")] = "26.1",
        [CheckReach.Key("15.30 The bar", "A newer version running")] = "26.1",
        [CheckReach.Key("15.30 The bar", "On the read-only copy")] = "26.1",
        [CheckReach.Key("15.21 Paper trading", "Four pages and their addresses")] = "24.57",
        [CheckReach.Key("15.21 Paper trading", "Past picks' old address")] = "24.59",
        [CheckReach.Key("15.21 Paper trading", "How a rule reached its revision")] = "25.10",
        [CheckReach.Key("15.21 Paper trading", "If you had followed it as an account")] = "25.10",
        [CheckReach.Key("15.21 Paper trading", "Year by year, and in rising and falling markets")] = "25.10",
        [CheckReach.Key("15.21 Paper trading", "Where its result came from")] = "25.10",
        [CheckReach.Key("15.26 The AI stock picker", "Where each account's result came from")] = "25.11",
        [CheckReach.Key(LoopPage, "Beside the four checks")] = "25.12",
        [CheckReach.Key(LoopPage, "What a test left out")] = "24.62",
        [CheckReach.Key(LoopPage, "The tabs and the strip")] = "24.63",
        [CheckReach.Key(LoopPage, "The month in one line")] = "24.63",
        [CheckReach.Key(LoopPage, "Every change placed")] = "24.63",
        [CheckReach.Key(LoopPage, "One strategy at a time")] = "24.63",
        [CheckReach.Key("15.10 Run", "Is everything running")] = "24.59",
        [CheckReach.Key(LoopPage, "Still being judged")] = "24.59",
        [CheckReach.Key(LoopPage, "The month's changes")] = "24.59",
        [CheckReach.Key(LoopPage, "The loop's own pages")] = "24.59",
        [CheckReach.Key("15.25 History", "The parts of the history")] = "24.59",
        [CheckReach.Key("15.22 Chart", "The tabs")] = "24.59",
        [CheckReach.Key("15.21 Paper trading", "A rule's card on Accounts")] = "24.57",
        [CheckReach.Key("15.21 Paper trading", "Every trade open now")] = "24.57",
        [CheckReach.Key("15.21 Paper trading", "A rule's lists")] = "24.57",
        [CheckReach.Key("15.7 Tonight", "A plan's place in its list")] = "24.58",
        [CheckReach.Key("15.22 Chart", "Its plans and trades now")] = "24.58",
        [CheckReach.Key("15.22 Chart", "Its flags")] = "24.58",
        [CheckReach.Key("15.22 Chart", "Every time it qualified")] = "24.58",
        [CheckReach.Key("15.28 Reached today", "The checks")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Reached its buy price")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Opened outside its range")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Reached its take-profit")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Below its stop now")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Not reached yet")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "The lights")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "With nothing to show")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Its refresh")] = "24.53",
        [CheckReach.Key("15.24 Home", "Reached today's line")] = "24.53",
        [CheckReach.Key("15.21 Paper trading", "A buy not in the order changes")] = "24.53",
        [CheckReach.Key("15.28 Reached today", "Held back by the news")] = "27.2",
        [CheckReach.Key("15.21 Paper trading", "Orders the news holds back")] = "27.2",
        [CheckReach.Key("15.21 Paper trading", "With and without the news check")] = "27.2",
        [CheckReach.Key("15.21 Paper trading", "The shared account's card")] = "28.1b",
        [CheckReach.Key("15.21 Paper trading", "The shared account")] = "28.1b",
        [CheckReach.Key("15.21 Paper trading", "An older version")] = "28.5",
        [CheckReach.Key("15.21 Paper trading", "Everything running")] = "28.5b",
        [CheckReach.Key("15.21 Paper trading", "Why the paper trades lost money")] = "27.2a",
        [CheckReach.Key("15.24 Home", "A past night's picks")] = "24.15",
        [CheckReach.Key("15.24 Home", "What has happened since")] = "24.15",
        [CheckReach.Key("15.24 Home", "How a plan tends to end")] = "24.52",
        [CheckReach.Key("15.24 Home", "The AI stock picker's line")] = "24.6",
        [CheckReach.Key(LoopPage, "All three indexes together")] = "23.2",
        [CheckReach.Key(LoopPage, "The passes luck alone would bring")] = "23.2",
        [CheckReach.Key("15.21 Paper trading", "An account's verdict across the indexes")] = "23.2",
        [CheckReach.Key("15.25 History", "Members back to 2005")] = "23.3",
        [CheckReach.Key("15.25 History", "Prices back to 2004")] = "23.4",
        [CheckReach.Key("15.25 History", "Marks owed")] = "23.4",
        [CheckReach.Key("15.25 History", "History ends the evidence leaves to you")] = "24.19",
        [CheckReach.Key("15.25 History", "Each family by year")] = "23.6",
        [CheckReach.Key("15.25 History", "Every member on every session")] = "24.19",
        [CheckReach.Key("15.25 History", "Labels for the industry news mood")] = "23.9",
        [CheckReach.Key(LoopPage, "The long history")] = "23.8",
        [CheckReach.Key(LoopPage, "The notebook")] = "24.26",
        [CheckReach.Key(LoopPage, "Survivors and the queue")] = "24.27",
        [CheckReach.Key(LoopPage, "This week's research")] = "24.28",
        [CheckReach.Key(LoopPage, "Buy ranges")] = "24.29",
        [CheckReach.Key(LoopPage, "The pullbacks' search")] = "24.35",
        [CheckReach.Key(LoopPage, "The idea box")] = "24.39",
        [CheckReach.Key(LoopPage, "Never stuck")] = "24.40",
        [CheckReach.Key(LoopPage, "Reading recipes")] = "24.30",
        // 24.46's five, Tonight redesigned.
        [CheckReach.Key("15.7 Tonight", "Tonight at a glance")] = "24.46",
        [CheckReach.Key("15.7 Tonight", "Every plan from the latest night")] = "24.46",
        [CheckReach.Key("15.7 Tonight", "A plan")] = "24.46",
        [CheckReach.Key("15.7 Tonight", "A waiting order's plan")] = "24.46",
        [CheckReach.Key("15.7 Tonight", "The setups' table")] = "24.46",
        // 24.48's, Tonight's setup panels.
        [CheckReach.Key("15.7 Tonight", "A setup's panel")] = "24.48",
        // 24.38's two, the stocks about to report and the reports' words.
        [CheckReach.Key("15.7 Tonight", "The stocks about to report")] = "24.38",
        [CheckReach.Key("15.25 History", "How much the reports' words changed")] = "24.38",
        // 24.49's, the AI stock picker's two tabs and its trades.
        [CheckReach.Key("15.26 The AI stock picker", "Its trades")] = "24.49",
        // The AI stock picker's own menu, standing where its two tabs' row stood, and what it learns.
        [CheckReach.Key("15.26 The AI stock picker", "Its own menu")] = "24.49",
        [CheckReach.Key("15.26 The AI stock picker", "What it learns")] = "24.51",
        [CheckReach.Key("15.26 The AI stock picker", "A pick's past cases")] = "24.41",
        [CheckReach.Key("15.26 The AI stock picker", "A version made from its lessons")] = "24.42",
        [CheckReach.Key("15.24 Home", "The foot")] = "22.16",
        [CheckReach.Key("15.24 Home", "On the read-only copy")] = "22.16",

    };

    // Contradiction F. Section 15.5's Level chart names four elements, candles,
    // the level bands, the moving averages and a volume pane, and the phase
    // table puts a chart in phase 1 while two of the four cannot exist until
    // phase 2. Resolved per element rather than per mark, so what exists is
    // asserted where it exists and only what does not stays out of scope.
    //
    // The decomposition lives here rather than in the document, and that is
    // deliberate. Section 15.5 opens by stating nine marks and the table has
    // nine rows; splitting the row into four would make the document disagree
    // with itself and would turn one mark into four in a vocabulary whose whole
    // point is that a mark is defined once. So the row stays one row and the
    // harness reads it as four claims.
    //
    // What keeps that from being a second statement of the row's content is
    // that each element phrase is asserted to appear in the row's own
    // description cell. An element renamed in the document, or one invented
    // here, fails. The count in the opening sentence is asserted against the
    // table's rows by stated-counts, so the other repair, adding rows to the
    // table, fails too.
    static readonly Dictionary<string, string[]> Elements = new(StringComparer.Ordinal)
    {
        [CheckReach.Key(LimitsTable, "Frozen measurement windows")] = ["a rule", "threshold"],
        // Every part these rows enumerate, added at the fifth phase 5 sign-off
        // review, which found a row's parts chosen by this reader rather than read
        // off the row: a clause the reader left out had no verdict of its own
        // while its row passed whole, so 15.7's list passed while the page drew
        // neither the day change, nor the trend state, nor the distance mark it
        // states. The parts are now read off the document and every one of them
        // carries a verdict.
        [CheckReach.Key("15.4 The two surfaces", "The app")] =
            ["the single page", "routing", "filters", "selection"],
        [CheckReach.Key("15.5 The mark vocabulary", "Plan column")] =
            ["Everything above the marker is a sale", "everything below is a purchase", "stops are horizontal rules", "the invalidation is the lowest one"],
        [CheckReach.Key("15.5 The mark vocabulary", "Distance row")] =
            ["A name's close between its nearest support and its nearest resistance", "sized for a table cell", "the distances in typical days"],
        [CheckReach.Key("15.5 The mark vocabulary", "Reason track")] =
            ["setups resolved as a win", "resolved as a loss", "unresolved"],
        [CheckReach.Key("15.7 Tonight", "Night header")] =
            ["names in the index", "names the swing filter listed", "names that fired", "the night's breadth with the share above the 50-day average beside it as context"],
        [CheckReach.Key("15.7 Tonight", "The list")] =
            ["one row per name on the list", "ordered by the state its reported quarters give it and within a state by the swing filter's reward to risk then strength then band strength", "the state-first order from the first night whose readings are stored and a night before it in the filter's own order", "at most twenty drawn", "each numbered by its place in that order", "a line above them stating how many are drawn of how many are listed", "a line naming the rule that listed the evening", "name", "close", "day change", "trend state in a word", "the state its reported quarters give it beside the trend", "what the numbers say while the state is under the pointer or holds focus", "the distance row mark", "the reward to risk or the plan's reason for none", "the gates with the values that decided them", "the reasons as context", "beside the name a line saying so where its prices may not reflect a dividend or split", "each column heading saying what its column holds while the pointer is over it", "the positive and negative stories of the thirty days before the night as the name page's bar counts them"],
        // 5.8's watch list page, each row's parts as the row states them.
        [CheckReach.Key("15.16 Watch list", "Add a name")] =
            ["on this page it stands in place of a box of its own", "which adds the name it finds while the list holds fewer than twenty and otherwise gives way to a line saying the limit is reached", "the same press beside a name on its own page", "a refusal with the line saying why for a name not of the index tonight or already watched or a twenty-first"],
        [CheckReach.Key("15.16 Watch list", "Each name watched")] =
            ["in the order it was added", "its company", "its close and the day's change", "its trend in a word", "the reward to risk of its trade", "the day it was added and a link to its page", "drawn for the newest night whether or not the list holds it"],
        [CheckReach.Key("15.16 Watch list", "What the swing filter said of it")] =
            ["listed and its number", "the first gate that stopped it with that gate's reason", "what excluded it", "that no answer is stored for the night"],
        // The 9.2 correction of 2026-10-03: the queue page's drain that stopped, as the four parts its row states.
        [CheckReach.Key("15.15 Queue", "A drain that stopped")] =
            ["the newest drain that stopped on an error outside a pass", "the time it started in New York's time and the error it stopped on", "stated above the requests until a pass starts after it", "nothing where no drain stopped"],
        // The 12.2 correction's Past picks screen, each row's clauses as the row states them.
        // The 12.2 correction that reads one open trade per stock on the pages: Still open, as the nine parts its
        // row enumerates and states.
        [CheckReach.Key("15.7 Tonight", "Still open")] =
        [
            "one row per stock that passed every gate on the night with nothing excluding it but an open trade while a trade the live list recommended for it on an earlier night is still open on this one",
            "the night that trade was listed on",
            "the trade line",
            "where the price stands against that trade's stop and target",
            "whether the trade ended at this night's own close and frees the stock from the next night",
            "before the rule reaches the filter the stock stands on the list as well and is marked as listed again while that trade is open",
            "once the rule reaches the filter the stock is excluded there and drawn here alone",
            "a line where there is none",
            "a key saying it is not a new trade",
        ],
        // 13.1. A family's card on tonight's page, as the parts its row enumerates and states; from 19.3 its header, its
        // guide, its picks, its one line and its stocks one gate short, its rows' place, the buy's place between the stop
        // and the target, the why in words and its key retired; from the 19.3 correction of 2026-10-17 its picks as rows of
        // its own.
        [CheckReach.Key("15.7 Tonight", "A family's card")] =
        [
            "one card a family in the page's order",
            "a header naming the setup in its tint with a pill for its standing",
            "the day its rule went live or the words saying it is provisional",
            "how many it lists tonight with how many variants are scored beside it",
            "a reading guide for every setup card behind a press, where the key it repeated stood",
            "the family's rule in a sentence",
            "its live rule's picks drawn as rows of its own in the setup's order, each ticker opening the stock's chart page with the company beneath it",
            "the stock with a label for each other family it qualified under",
            "the state its reported quarters give it",
            "the buy and the stop and the target",
            "the reward to risk",
            "the positive and negative stories of the thirty days before",
            "a note for each stock it passed that a trade still open holds back",
            "a note for each stock the page lists under an earlier family",
            "a note counting the stocks past its five",
            "a line saying why where it lists none",
            "one line naming the gate that stopped the most of the members reaching it and its empty stretch against its usual longest or the completed stretches it holds of the thirty a usual stretch waits for",
            "behind an expander naming their count the stocks one gate short of its buy point, each with the gate it missed and its words beneath the pointer and the family's three numbers",
        ],
        // 14.3. The sector heavyweights' card on tonight's page and their holdings on Past picks, as the parts each
        // row enumerates and states.
        // 17.2. The card's rule, as the parts its row enumerates and states; from 19.3 its tabs, chips, marked chips, share
        // line, a variant's picks with their numbers, the funnel's bar and the forming list's expander, the selector and a
        // variant's picks in place of the live rule's rows retired.
        [CheckReach.Key("15.7 Tonight", "A family's card's rule")] =
        [
            "a tab a rule beneath the card's header naming the live rule or the provisional rule first and then each registered variant by the number of its first registration and the settings it differs on in short words written by code from the register's parameters through one table of short words an evaluator",
            "the choice kept in the link under the family's own key by a handler merging the key into the query the link holds",
            "the live rule drawn where the link names none or names a rule that does not stand",
            "the chosen rule's settings as chips with its sentence a click away",
            "a chosen variant's differing chips marked",
            "a variant chosen redraws the card from that rule's rows under the band saying it is scored in the background and not the live rule and its picks are not tonight's list",
            "its words written by code from its parameters with the clauses the live rule's words lack marked",
            "one line naming the stocks it shares with the live rule tonight and those it adds and drops, the stocks it qualified against the live rule's qualifying stocks on the S&P 500 and its picks against the live rule's picks on the S&P 400 and 600 and for the dip",
            "its own picks with their plans and the family's three numbers in place of the live rule's rows",
            "the chosen rule's funnel with each gate and how many members passed it and every gate before, or that the night did not evaluate the rule",
            "the funnel drawn as one bar a gate as long as the share of the members reaching it that passed it with how many passed of how many reached it beside it and the gate that stopped the most of those reaching it marked and named, or a first gate passing no member marked so",
            "behind an expander naming the count forming",
            "the stretch line saying how many nights the rule has listed nothing for against the mark its own past empty nights set and flagged past it, or how far the floors are from being met while no mark is drawn",
            "under a breakout card the breakouts forming with the count forming and the rows drawn and the nearest misses first",
            "each forming member with the price it would have to close above and the volume the rule would need against tonight's",
            "its ranges' ratio and the gates it still fails and its next report where one falls within the window",
            "a line where the market check closed the rule's list",
            "the closing line that the rule reads its other gates that night as on any other and lists five at most",
            "on the S&P 400 or 600 where no variant stands before a freeze the provisional rule alone with the line that no variant is registered before its freeze",
            "on the S&P 400 or 600 a variant reading no market check listed after the provisional rule by its registration's words, which end on the market check off",
        ],
        // 14.3's parts, and from 19.3 its tiles, its holdings grouped under each sector's fund, each empty sector's reason,
        // a holding's return since bought and its standing tonight, each holding's sector cell and held while leading
        // retired.
        [CheckReach.Key("15.7 Tonight", "The sector heavyweights' card")] =
        [
            "after the setup families' cards on a night they drew the page's list, whatever the market check read",
            "the family's rule in a sentence and the day its live rule registered with the variants kept beside it or the words saying it is provisional where no freeze registered it",
            "four tiles counting its holdings and the sectors of the eleven holding one and stating its return since the last rebalance beside the equal-weighted return of the funds of the sectors it holds over the same sessions and the sessions to the next rebalance",
            "one row a holding at the night's close",
            "the sectors in order",
            "the holdings grouped by sector under each sector's heading with its fund and the fund's return over the look-back to the night",
            "each empty sector with why its book bought nothing there",
            "the session it was bought on",
            "its lead over its sector at the rebalance that last read it",
            "its close against its 200-day average",
            "its return since bought",
            "a pill saying whether it is still leading or lost its lead or is below its 200-day average read off tonight's closes by the rule's own functions and marked as information only",
            "the stocks the last rebalance bought",
            "each holding sold at it or since, with the session and why",
            "the next rebalance's date",
            "a line saying why where it holds none",
        ],
        // 13.5. The pages around the setup families, each row as the parts it enumerates and states.
        [CheckReach.Key("15.7 Tonight", "The market line")] =
        [
            "whether the market check left the lists open with the breadth and its floor",
            "the buy points the page lists and how many setups list one",
            "the stocks close to a buy point",
            "the trades still open linking to Paper trading's Accounts",
        ],
        [CheckReach.Key("15.9 Name", "The setup the page lists the name under")] =
        [
            "the setup that lists it with its place and the other setups it qualified under",
            "a sentence for a setup that passed it and holds it back",
        ],
        [CheckReach.Key("15.10 Run", "The setup families")] =
        [
            "one row a setup in the page's order",
            "live with the day its rule was registered or provisional",
            "the variants scored beside it",
            "what it lists on the night and the trades listed under it so far",
            "its record against what it waits for or the words saying it starts at the freeze",
            "one row a registered rule",
            "each setup's live rule first",
            "the trades its own list kept",
            "those decided with their edge over their benchmark in multiples of the risk",
            "its whole blocks against the look they wait for",
            "the level its looks are read at",
            "the sector heavyweights' registered rules among them, each holding's edge its percent return less its size cut's and counted in the block of the session it ended on",
            "beside each rule the session its record counts from",
            "where a replay at its registration found a trade differing, that it restarted there and why",
            "beside each rule's edge its edge after each trade's own round trip at the published table over the trades priced",
            "from 19.7 the registered rules grouped under a heading row a setup in its tint with the level every rule of it shares",
            "each rule named by its short words with its full name and where its record counts from and why it restarted under the pointer",
            "its verdict in the newest per-rule test",
        ],
        // The fundamentals item's two regions, each read as the parts its row states.
        [CheckReach.Key("15.9 Name", "What the numbers say")] =
        [
            "a heading carrying the state and the quarter it was read from",
            "one sentence per reading written from section 4's patterns",
            "a sentence saying so where a reading is absent or read over too few quarters",
            "the quarters the readings read with the dates each was filed and reported on",
            "the full numbers table folded beneath them",
        ],
        // 12.6. An evening before the switch, drawn as it was listed.
        [CheckReach.Key("15.7 Tonight", "An evening before the switch")] =
            ["drawn as it was listed", "one row per name that fired", "ordered by how many fired then by the plan's reward to risk"],
        [CheckReach.Key("15.7 Tonight", "Selected name")] =
            ["the plan column", "the level summary", "whichever row is selected"],
        [CheckReach.Key("15.8 Universe", "The table")] =
            ["every name in the index", "the listing strip over sixty sessions", "sorted by distance to the nearest level ascending", "paged", "name", "sector", "close", "trend state", "the distance row mark", "sessions until earnings", "relative strength", "the pullback from the recent high in typical days", "the volume while it came down", "the tightness of the range", "the evening last on the list", "each ticker a link to its own page that draws its year line while the pointer is over it", "each column heading saying what its column holds while the pointer is over it"],
        [CheckReach.Key("15.9 Name", "Prices may be out of date")] =
            ["one line saying its prices may not reflect a recent dividend or split", "when the refetch was last tried and why it failed", "above everything the page draws from those prices"],
        [CheckReach.Key("15.9 Name", "Fact strip")] =
            ["close", "market capitalisation", "the year's high and low with the sessions they were made on", "next earnings date", "the multiples", "the averages", "momentum and the typical daily move"],
        // 18.3 adds the chart's report and ex-dividend tags and its numbered moves, and the plan's shares, their risk and
        // reward to risk, their bars and the trail in words.
        [CheckReach.Key("15.9 Name", "The chart")] =
            ["the level chart", "its averages drawn on the sessions the indicators leave empty from what the night read through the sessions before the store's year with a line beneath naming the pull or why none was read", "the volume profile beside it on the same price axis", "the momentum panel beneath", "the level summary table with each band's members and dates", "a lettered tag beneath each report's session and each ex-dividend date saying what it marks beneath the pointer", "the year's biggest moves numbered on their last sessions as the table of moves numbers them"],
        [CheckReach.Key("15.9 Name", "The plan")] =
            ["the plan column mark", "the tranche table with conditions and stops", "the exit table with actions", "the earnings setups", "the sizing arithmetic", "each tranche as an equal share of a full position with the price it is carried at and its stop", "its risk and its reward to risk to each traded exit with the top one named where the trail begins", "a tranche with no band beneath it stating no risk", "a bar of each reward to risk", "the trail in the words of its rule"],
        // 11.6. The row names the table's place, its population, its order, its seven columns and
        // the link each ticker carries, and a verdict over it whole would pass with one column undrawn.
        [CheckReach.Key("15.9 Name", "Peers")] =
            ["beneath the table of the biggest moves", "the name's own row marked and then at most ten members of its group by price alone", "those sharing its industry first and then by how closely each one's daily moves followed the name's", "each row carrying how closely it moved with the name", "whether it shares the name's industry", "the close", "how far it sits below the stored year's high", "its return over sixty sessions", "its trend state", "the distance row mark", "each ticker a link to its own page that draws its year line while the pointer is over it", "each column heading saying what its column holds while the pointer is over it", "a key saying how to read it"],
        // 11.7. The row names the record's place, its population, the seven things each row
        // carries, how a print with no estimate is drawn and its key.
        // 11.8. The row names the part's place, the filing it is read from, the five values and
        // the line a company paying none is drawn as.
        [CheckReach.Key("15.9 Name", "Dividend")] =
            ["in the numbers section", "from the newest filing alone", "the forward annual rate", "the forward yield as the provider states it", "the payout ratio", "the ex-dividend date and the pay date", "nothing where the provider files none"],
        // 18.3 places the record after the valuation, where 18.1 moved it, and adds the typical earnings move, the bars
        // against it and the line an earlier night's page draws in its place.
        [CheckReach.Key("15.9 Name", "Earnings reactions")] =
            ["after the valuation and before the chart", "the stock's typical earnings move with the prints it was read over and the oldest of them and how many were left out or that fewer than four were read", "each print of the year as a bar against that move either way", "on a page for an earlier night a line saying the typical move is the newest night's alone", "one row per print over the calendar's year behind", "each row carrying its report date", "its timing", "the session it moved on", "the estimate", "the actual", "the provider's surprise", "that session's move", "a print with no filed estimate saying none was filed", "a key saying how to read it"],
        // 18.3 retires the twelve-month picture for the moves numbered on the chart and takes each move's cause in its
        // stated order, naming its source and when the labels ran.
        [CheckReach.Key("15.9 Name", "How it got here")] =
            ["the table of the biggest moves", "the cause of each where research has been written", "each move numbered as the chart numbers it", "otherwise each move's cause taken from the labelled stories published inside it with the results and filings inside it beneath them", "or from those results and filings alone", "or said to be found in neither", "the source of each cause named beside it", "a line stating when the first and the newest labelled story were published"],
        [CheckReach.Key("15.10 Run", "Operational header")] =
            ["what ran", "the instant each stage started and how long it took", "model calls", "network requests", "spend", "what each stage said about itself"],
        [CheckReach.Key("15.10 Run", "Reason records")] =
            ["the resolved count", "the never-entered count", "the share that reached target before stop", "one row per reason with the reason track mark", "the break-even those setups demanded"],
        // 12.3. The Calibration region's shape clock and its trigger lines, each read as the parts its row enumerates.
        [CheckReach.Key("15.10 Run", "The shape clock")] =
            ["the ordinary nights under the open filter version against the sixty the calibration waits on", "every event night with what made it one", "each gate's median count through it against its band", "the list's median size against its band", "drawn as not yet measured until the trigger", "said at the top of the page once the trigger is crossed", "each reason's share of the index as context"],
        [CheckReach.Key("15.10 Run", "What else is waiting on a count")] =
            ["the nights run for the session the clock fell on against five", "the research passes carrying a recorded cost against twenty", "the nights the version step replayed both kinds against five", "the resolved event-book setups against 250", "the nights of trend labels under the third trend version against sixty", "the nights the news labeller ran against twenty with its measured duration and its month's spend and the share of answers refused for a digit", "the mid and small cap indices' members holding four dated rating counts against nine in ten of them", "the ratings refresh's runs against five with the asks they made and the failed among them and the stocks holding a stored answer"],
        // 12.4. The run page's shape proposal, read as the parts its row enumerates.
        // 12.7. The edge half and the near misses, read as the parts their rows enumerate.
        [CheckReach.Key("15.10 Run", "The edge clock")] =
            ["each swing family candidate's non-empty blocks against the 8 its first look is read at", "its resolved setups", "its share against its planned break-even and calibrated null from the floor on and nothing below it", "that the first look can retire or leave a candidate and never promote one", "that from 19.7 no look promotes one and a rule changes only through the monthly test with the operator's approval or on the operator's own word", "each variant with the filter version it was defined against and the settings the live filter has since moved"],
        [CheckReach.Key("15.10 Run", "Near misses")] =
            ["the setups the filter admitted", "beside each gate and each exclusion the setups it alone rejected with every other gate passing", "each group against its own planned break-even and calibrated null", "every figure withheld below the block floor"],
        // 12.6. The run page's overlap, read as the three counts its row enumerates.
        [CheckReach.Key("15.10 Run", "The list from night to night")] =
            ["how many of the night's names were on the list the evening before", "how many at least once over the five evenings before", "how many over the twenty evenings before"],
        [CheckReach.Key("15.10 Run", "The shape proposal")] =
            ["each gate's setting held and proposed with its median count and the list's under each against their bands", "every gate no value in its range brings inside its band named as a finding", "beside it the non-empty blocks approving one of its moves on the Loop page would restart"],
        // 12.1. The name page's readings and the run page's market row, each read as the parts its row enumerates.
        [CheckReach.Key("15.9 Name", "Swing readings")] =
            ["the return over 63 sessions and over 126 sessions with each one's place among the members' returns", "the highest high of the last 20 sessions and how far the close sits below it in typical days' moves", "the median volume of the sessions since that high against the fifty-day average", "the mean true range of the last ten sessions against the last fifty", "a key saying how to read it", "the chart of what is behind the stock beneath them"],
        [CheckReach.Key("15.10 Run", "Market reading")] =
            ["the night's breadth with how many members it was counted over", "the share above the 50-day average beside it as context", "the index's median volume against its fifty-day average"],
        // The 12.3 correction that opens the Run page on its pictures, each of its first three regions read as
        // the parts its row states.
        [CheckReach.Key("15.10 Run", "How last night went")] =
            ["a status mark and a headline naming the night's state as its own run log rows give it", "four headline figures being the stocks read and the provider requests with the research spend and the steps run again", "a time bar of the night's steps in six named groups showing where a stopped night stopped", "each try so far with the step it stopped at and its reason while the night waits to try again or is left unfinished", "a press running the rest of a night left unfinished", "the commit the night was built from", "each index's members beside the time to the close on a night that read more than one index", "how long the night took", "the harness verdict", "every length of time on the page in whole minutes and seconds from 19.7"],
        [CheckReach.Key("15.7 Tonight", "The night's state")] =
            ["a notice at the top naming the night's state as the Run page's headline names it", "on a night that did not finish that a plan on the page may be from the night before it with a link opening the night's row of the Run page", "a one-line note where the night finished", "a night not yet run drawing no notice but the date line saying when tonight's night runs in New York's time"],
        // 12.7's correction: the nine parts close to a buy point enumerates, and the line a closed market draws
        // and the key, which its row states outside the enumerations.
        [CheckReach.Key("15.7 Tonight", "Close to a buy point")] =
            ["one row per member whose stored result missed exactly one of the five gates and carries no exclusion", "nearest to qualifying first with a tie in the list's own order", "drawing the places the list leaves of the twenty", "a line above them stating how many are drawn of how many are one gate short", "what a row of the list carries", "the gate it missed in place of the gates", "what it had against the bar it needed in plain words", "how far short that is as a share of the bar", "the trade its plan states", "one line above the rows stated once saying they would qualify if the market turned", "a key saying it recommends nothing"],
        [CheckReach.Key("15.10 Run", "The market")] =
            ["a one-word label read by a stated rule", "a gauge of the share of members above their 200-day average with the market gate's floor marked", "the share above the 50-day average and the index's volume against its fifty-day average", "a line of that share over the sixty sessions before the night that the store holds averages for"],
        [CheckReach.Key("15.10 Run", "From the index to tonight's list")] =
            ["a funnel of how many members passed each of the filter's checks in turn down to those left after the exclusions", "the count listed with a link opening tonight's list"],
        [CheckReach.Key("15.10 Run", "Is the list finding new stocks")] =
            ["a bar for each of the last twenty evenings split into the names new that evening and those the evening before also listed", "the night's split in words"],
        [CheckReach.Key("15.10 Run", "Compare tonight's picks")] =
            ["a choice of the versions running beside the live list kept in the link", "the names only the live list picked and those both picked and those only the version picked with the setting that made the difference beside each name only one side picked", "two overlapping rings holding the three counts", "the version's picks over the last twenty evenings with the share the live list also picked and the evenings it picked a stock the live list did not", "picks alone with no figure from how a pick turned out"],
        [CheckReach.Key("15.10 Run", "Research and spend")] =
            ["from 19.7 what research spent on the night's day and in its month against their caps", "the reports carrying fresh prose against reused", "the month's spend against the month cap", "the reports the paid model wrote on each of the last seven nights", "the reports written over those nights", "the news labeller's line naming the local model it labelled on and saying it spent nothing with the articles labelled and the unreadable answers by cause and the stories the runtime did not answer and what stopped it and why and a paid run's line read on the rows it wrote with what its labelling cost and the month's against its limit"],
        [CheckReach.Key("15.10 Run", "How each report did")] =
            ["one row per report over the seven nights with its stock and day and what it cost", "a cell per section saying whether it passed first time or on retry or was left out with why or was not warranted, with what its own calls cost and none of a trial's", "the two cases' cell marked where a draft of the pass carried a figure on both sides, with how many of the newest twenty reports' two cases did", "each section's share passed first time and its share left out over the newest twenty reports that warranted it"],
        [CheckReach.Key("15.10 Run", "Anything to worry about")] =
            ["a checklist of plain items each turning red with its reason where it fails", "every stock holding the night's prices and every step of the night finished", "no research document refused and no section fallen back", "every company awaiting a quarter asked on schedule", "no paid model a job uses within thirty days of its retirement date, and where one is its profile named with its job and date", "no report whose pass ran on the night's session costing more than section 17 names, and where one did its stock named with its cost", "no drain stopped on an error, and where one did the time it started named with its error", "the store copied after the night began or a copy started since waiting or copying or the copy's own run after the night not yet come, and where one was ended before it finished or none was started by its run its start or the run's named", "every copy the newest copy's row before it kept still in the folder, and where any is gone each named", "no live rule gone longer without a pick than its own past empty nights say it does, and where one has its family named with its stretch against its mark", "the newest monthly run having held every step it ran, and where it stopped its month and step named with why", "the four harness counts beneath", "the store's newest copy beneath them with the time it was made and its folder and the copies kept and the newest attempt that made none with why, with a copy started since that has written no end and whether it was ended before it finished and the copies the newest copy found gone from its folder that no copy removed"],
        // 12.2. The name page's gates and the run page's funnel, each read as the parts its row enumerates.
        [CheckReach.Key("15.9 Name", "Gates")] =
            ["each of the five gates with whether it passed and why", "the setup's family and whether the trigger's event happened", "the trade read from the ladder's first tranche and from the one swing plan that night's live rule used with that plan marked and no candidate's plan drawn whichever filter version the night ran under", "the exclusions with a key saying how to read it"],
        [CheckReach.Key("15.10 Run", "Swing filter funnel")] =
            ["how many members each gate passed in order and how many it removed", "the setup's families on a night that held a breakout", "what each exclusion removed and how many pass", "the version the night ran under"],
        [CheckReach.Key("15.10 Run", "Harness")] =
            ["passed", "failed", "unexamined"],

        // 8.5. The row states the three figures and then states that they are
        // shown together or not at all, which is a fourth claim and the one the
        // other three rest on: a share drawn without its denominator is the
        // defect this row exists to forbid, and a verdict over the three as one
        // would pass with two of them drawn.
        [CheckReach.Key("15.11 How a reason's record is displayed", "At or above the minimum")] =
        [
            "the share that reached the target before the stop",
            "the number resolved",
            "the break-even those setups demanded",
            "always the three together",
        ],

        // 8.4. The row states three things and the harness reads it as three
        // claims, for the reason every other decomposed row is read that way: a
        // row passes for what it says, and a single verdict over three
        // statements passes when one of them is drawn and two are not. The
        // count and the divisor are separate claims, computed apart and drawn
        // from their own fields: one is how many stand registered and the other
        // is what a threshold is divided by, and the day those stop being the
        // same number the page shows both.
        [CheckReach.Key("15.10 Run", "Tonight's order")] =
        [
            "the three orders of tonight's list over the twenty each would draw",
            "the old order named as the benchmark",
            "the setups each order drew",
            "the setups whose whole window has closed",
            "the blocks holding one against the floor",
            "no comparison drawn before every order reaches it",
        ],
        // The candidates' record region, one part for each thing the row says it holds. A single
        // verdict over ten statements passes when one is drawn and nine are not, which is the
        // reading the shadow region's own decomposition was written for.
        [CheckReach.Key("15.10 Run", "Candidates' records")] =
        [
            "the verdict field stating what the last look read and what triggers the next",
            "the nightly figure beside it labelled as monitoring",
            "the Poisson-binomial tail labelled and deciding nothing",
            "each look's setups and the share they won against the bar the calibration set",
            "the level that look spent and whether it crossed its boundary",
            "the smallest excess that look could have detected",
            "the design effect and what a loss cost in multiples of the planned risk",
            "the setups entered and stopped on one session and those stopped out on a session the name reported on",
            "the step the graph stands at with its level and the count of distinct trials",
            "no name anywhere in it",
        ],
        [CheckReach.Key("15.10 Run", "Shadow candidates")] =
        [
            "how many candidate conditions are registered",
            "the family's divisor that number sets",
            "the count of distinct trials and the level each starts at beside it",
            "one line saying each candidate's record is withheld until its look reads it",
        ],
        // 18.3 adds the report and ex-dividend tags and the numbered moves.
        [CheckReach.Key("15.5 The mark vocabulary", "Level chart")] =
            ["candles", "the level bands", "the moving averages", "a volume pane", "a lettered tag beneath each report's session and each ex-dividend date", "the year's biggest moves numbered on their last sessions"],

        // The universe screen, per region, and the reason is the one that
        // resolved contradiction F. 15.8 reads the listings, and 5.1 builds
        // this screen three checkpoints before 5.4 creates that table. Its
        // sector strip counts how many names are on tonight's list and its
        // table carries the evening a name was last on it and the listing strip
        // over sixty sessions, none of which exists at 5.1. Read as one claim
        // each, both rows would be owed at 5.4 and the halves that draw from
        // membership, indicators, levels and ladders would sit unasserted for
        // the whole of the phase's visible output.
                
        // The run page's reason record, and the same argument again. Its counts
        // and the base rate pinned above them are what 5.6 builds, and three
        // operating obligations name that surface as where their trigger is
        // read. Its verdicts need resolved setups and are 8.5's. Read as one
        // claim it would be owed at 8.5, and the obligations would name a
        // surface the harness says arrives three phases after the checkpoint the
        // plan says builds it.
        
        // The run page's stale-and-failed region, decomposed at the phase 5
        // sign-off. It was PASS whole from 5.6 while two of its parts describe
        // components phase 6 builds: sections that fell back are the claim
        // checker's at 6.4 and documents refused by admissibility are 6.3's. The
        // two checkpoint numbers here read 6.3 and 6.2 until 6.3, which is the
        // resplit 6.0 made moving every phase 6 due point by one and a comment
        // the re-pointing did not reach, because a comment is not a placement. A
        // PASS over a row whose check reaches part of it is an unexamined claim
        // wearing a verdict, and the region itself says the research halves
        // are absent. The stage a night stopped on is the part the sign-off
        // repaired, since until then no night could put one there.
        [CheckReach.Key("15.10 Run", "Stale and failed")] =
            ["names carrying yesterday's bars", "the stage a night stopped on", "sections that fell back", "documents refused by admissibility"],

        // Section 15.9's two research-state rows, decomposed at 6.5 for the reason
        // contradiction F gives: each states a line the judge's verdict draws now and
        // parts only the research runner can draw, being a control that writes the
        // sections and the sections themselves under their dates. Read whole, each
        // row would be owed at 6.8 and the line that works would sit unasserted for
        // three checkpoints.
        [CheckReach.Key("15.9 Name", "Research not yet written")] =
        [
            "the researched sections absent with one line saying they have not been written",
            "a control that writes them with its cost stated before it is pressed",
            "beside the computed sections rendered whole",
        ],
        [CheckReach.Key("15.9 Name", "Research stale")] =
        [
            "the stored sections rendered with their own dates",
            "one line naming which of the four triggers fired",
            "the option to have them rewritten",
        ],

        // Section 19.1's inadmissible document row, decomposed at 6.3, which is
        // the obligation 6.0 filed against this checkpoint rather than a choice
        // made here. The row names six kinds the test refuses and carried one
        // verdict over all of them, so five could have been missing and the row
        // would still have passed, which is the fault the fifth phase 5 sign-off
        // review found on section 15's rows. 6.0 widened the row's text and left
        // the decomposition, because the reader that reads parts off a row is
        // scoped to section 15 and widening it would have made every fixture row
        // enumerating three or more items owe parts in the same pass. What
        // discharges it instead is this decomposition plus a check that reads
        // this row's parts off its own words in both directions, which is why
        // the row's rationale sentence was reworded at 6.3: as written it formed
        // a second comma run and the reader picked up three items of prose.
        [CheckReach.Key(FixtureTable, "an inadmissible document")] =
        [
            "a machine-generated price forecast",
            "a broker marketing page",
            "a summary written by another AI system",
            "a quote page carrying no article",
            "a page with no publish date",
            "a page whose text cannot be retrieved",
        ],

        // The name page's how-it-got-here row, decomposed at 5.2 for the reason
        // the universe screen's two were at 5.0. Its table of the biggest moves
        // is what the annotator writes and is drawable the night that store
        // exists; the cause of each is a researched claim living in
        // `research_section` with its source, and it arrives at 6.5. Read as one
        // claim the table would be owed at 6.5 and the half that works would sit
        // unasserted for a phase, which is contradiction F's argument.
        
        // The same shape in the failure table, and it arrived by the same
        // route. This row's "What you see" cell names two surfaces drawn a
        // phase and a half apart: the chart, which exists from 1.3 and shows
        // the gap as an absence, and the level and plan sections, which arrive
        // at 3.5 and 4.4. Read as one claim it would be owed at 4.4 and the
        // half that works would sit unasserted for two phases, which is the
        // argument that resolved contradiction F.
        //
        // This was nearly the third failure row re-dated whole, after "A name
        // leaves the index" and "Bulk price feed unavailable". Those two are
        // correct, because neither names a surface that exists yet. This one
        // does, and re-dating it would have been the habit rather than the
        // rule.
        [CheckReach.Key(FailureTable, "A gap in one name's series")] =
            ["chart", "level and plan sections", "typical earnings move and long view"],

        // The second row to be read per surface, and for the same reason. Its
        // behaviour half is what the night does with the store and the run log,
        // and that is assertable the moment a feed can fail. Its other half is a
        // banner giving the data date and tonight's list absent rather than
        // wrong, and both of those are surfaces phase 5 builds.
        //
        // Read as one claim it would be owed at 5.4 and the half that works
        // would sit unasserted for two phases, which is the argument that
        // resolved contradiction F and the shape 1.5 gave the gap row.
        [CheckReach.Key(FailureTable, "Bulk price feed unavailable")] =
            ["run log", "banner"],

        // The third, and the same argument a third time. This row's behaviour
        // is the stored indicator, which exists from 3.1 and records the long
        // average as absent with the bar count that explains it. Its other half
        // is the string "not available, nn bars" on the name page, which is a
        // surface, and no page shows an average yet. Read as one claim it would
        // be owed where the page is and the half that works would sit
        // unasserted for the rest of the phase.
        [CheckReach.Key(FailureTable, "Fewer than 200 bars for a new index member")] =
            ["200-day average", "nn bars"],

        // The fifth, and the one row that could not be re-pointed at 4.0
        // without being read per surface. Its two halves are a phase apart: the
        // calendar saying the date is not on file is what the fetcher stores or
        // fails to store, and the earnings reason not firing is one of the six
        // conditions, which arrives with the shortlist builder. Read whole it
        // would be owed at 5.4 and the half that works would sit unasserted
        // through the phase that builds it.
        [CheckReach.Key(FailureTable, "Earnings date missing")] =
            ["the earnings reason", "the calendar"],

        // Section 15.9's research paused row, decomposed at 6.7 for contradiction F's
        // argument: the line is the spend cap's and is drawn here, and the stored sections
        // under their own dates are drawn when a section is first written to be shown.
        [CheckReach.Key("15.9 Name", "Research paused")] =
            ["one line saying that research is paused and when it resumes", "with the stored sections still rendered under their own dates"],

        // Section 18's spend cap row, decomposed at 6.7, where both halves are built:
        // the cap refusing a call is the component's, and the line on the name page is
        // a surface, and a claim that something is visible is a claim about a surface.
        [CheckReach.Key(FailureTable, "Spend cap reached")] =
            ["research pauses for the period", "the name says research is paused and when it resumes"],

        // Section 18's row about a key the secrets file does not hold, decomposed at 12.6's correction for the
        // spend cap row's reason: the job stopping is the worker's, and the line on the run page is a surface.
        [CheckReach.Key(FailureTable, "A paid job's profile names a key the secrets file does not hold")] =
            [
                "the job stops before it fetches or asks anything and no other profile answers for it; a research pass writes the plain line saying which profile and which key as its own run log row, which the drain settles the request under as refused",
                "the run page's stages that failed name the pass in the line's own words",
            ],

        // Section 18's two local lane rows, decomposed at 6.6 for contradiction F's
        // argument. Each names what the writer does and what the page draws, which
        // this checkpoint builds, beside what the paid path does with the section and the
        // control that asks it to, which arrive at 6.8. Read whole, each row would be owed
        // at the last of those and the parts that work would sit unasserted for two
        // checkpoints.
        [CheckReach.Key(FailureTable, "A section is assigned to the local lane that the machine cannot hold")] =
        [
            "the pass is refused before it starts",
            "the section is left for the paid path",
            "the run log names the section and the reason",
            "the section is absent as usual",
            "the option to have it written",
        ],
        [CheckReach.Key(FailureTable, "The local model is unavailable")] =
        [
            "the sections in the local lane are left unwritten",
            "a pass on demand writes the paid lane's sections and leaves the local lane's absent",
            "the local-lane sections absent with their reason",
            "the option to have the paid model write them",
        ],

        // 18.4's rows, each read as the parts it enumerates and the ones it states beside them: the name page's headline,
        // which 18.4 writes last and dates, two of its parts standing from 18.1; the risks' two columns, the calendar and
        // the sources; and the calendar's timeline among the marks, with the line it draws where it holds no event.
        [CheckReach.Key("15.9 Name", "Headline")] =
        [
            "one sentence beneath the masthead carrying no figure but a digit in the company's own name",
            "written last from the accepted claims with its claim marks taken off",
            "the day it was written beneath it",
            "where none is accepted written by code",
        ],
        [CheckReach.Key("15.9 Name", "The risks' two columns")] =
        [
            "beneath the risks",
            "what would turn it up ruled across its top in the rise hue and what would make it worse in the fall hue",
            "each opening on the line computed at the price the masthead draws and then the writer's lines",
            "a claim to a row",
        ],
        [CheckReach.Key("15.9 Name", "Calendar")] =
        [
            "the ninety days after the night as a timeline",
            "a lane each for results",
            "the ex-dividend date",
            "the FOMC and the CPI",
            "an estimated date drawn hollow",
            "as a table with each event's days after the night",
            "a line for each kind whose table ends inside the days",
            "the dated items the research read beneath",
        ],
        [CheckReach.Key("15.9 Name", "Sources")] =
        [
            "every document the research read with its date and link",
            "the figures checked and not used with the filing's first",
            "the line naming what is computed",
            "in the figures' place a line where every one agrees or no filing's facts are stored",
        ],
        [CheckReach.Key("15.5 The mark vocabulary", "Calendar timeline")] =
        [
            "The ninety days after the night on one axis counted in days from it",
            "a lane each for the company's results",
            "its ex-dividend date",
            "the FOMC's decisions and the CPI's releases",
            "each named at its lane's start",
            "each event a dot on its day with its words beneath the pointer",
            "an estimated date drawn hollow",
            "A name with no event in the days says so",
        ],
    };

    // The claim subjects a row yields. One, itself, unless the row decomposes.
    internal static IReadOnlyList<string> SubjectsOf(string table, string row) =>
        Elements.TryGetValue(CheckReach.Key(table, row), out var elements)
            ? [.. elements.Select(element => $"{row}, {element}")]
            : [row];

    internal static IReadOnlyCollection<string> DecomposedRows() => Elements.Keys;

    internal static IReadOnlyList<string> ElementsOf(string key) => Elements[key];

    // The screens tables, named so the reconciliation can read the document's
    // rows against the map above in both directions. Written here rather than
    // derived from the keys, because deriving the table list from the same
    // dictionary the check compares against would make the comparison circular.
    internal static readonly string[] ScreensTables =
    [
        "15.4 The two surfaces",
        "15.5 The mark vocabulary",
        "15.7 Tonight",
        "15.8 Universe",
        "15.9 Name",
        "15.10 Run",
        "15.15 Queue",
        "15.16 Watch list",
        "15.18 The decision card",
        "15.19 The setup ledger",
        "15.20 The Loop page",
        "15.21 Paper trading",
        "15.22 Chart",
        "15.24 Home",
        "15.25 History",
        "15.26 The AI stock picker",
        "15.27 The case for promotion",
        "15.28 Reached today",
        "15.29 The AI judge's review",
        "15.30 The bar",
        "15.11 How a reason's record is displayed",
    ];

    internal static IReadOnlyCollection<string> ScreensKeys() => Screens.Keys;

    internal static IReadOnlyCollection<string> NightlyStepKeys() => NightlySteps.Keys;

    // How many keys match a nightly step's full text. Exactly one is the
    // property: the steps are sentences and the keys are their openings, so a
    // key that is the opening of another key answers for both and whichever
    // the dictionary yields first wins silently.
    internal static int NightlyStepKeysMatching(string subject) =>
        NightlySteps.Keys.Count(key => subject.StartsWith(key, StringComparison.Ordinal));

    // Section 19.1's rows, each owed where the artefact it describes arrives.
    //
    // Read as one table it would have been asserted whole at 1.8 with eleven of
    // its thirteen rows describing artefacts that do not exist: seven expected
    // outputs arriving across phases 3 to 5, three rejections at phase 6, and a
    // fundamentals input at 6.1. A placement owed at 1.8 was the shape this
    // replaced, and it had the same defect as reading a failure row whole.
    static readonly Dictionary<string, string> FixtureRows = new(StringComparer.Ordinal)
    {
        ["a poisoned paragraph"] = "6.4",
        ["an unsourced claim"] = "6.4",
        ["an inadmissible document"] = "6.3",
        ["research record"] = "6.8",
        ["theme record"] = "6.9",
        ["source documents"] = "6.3",
        ["refused documents"] = "6.3",
        ["calendar"] = "4.3",
        ["membership"] = "1.1",
        ["fetch"] = "2.1",
        ["series state"] = "1.6",
        ["indicators"] = "3.1",
        ["swings"] = "3.2",
        ["volume profile"] = "3.3",
        ["levels"] = "3.4",
        ["ladder"] = "4.4",
        ["moves"] = "5.2",
        ["peers"] = "11.6",
        ["swing readings"] = "12.1",
        ["gate results"] = "12.2",
        ["reported quarters"] = "12.2",
        ["member companies"] = "14.3",
        ["member readings"] = "15.2",
        ["reactions"] = "11.7",
        ["listings"] = "5.4",
        ["facts"] = "5.3",
        ["forward returns"] = "5.5",
        ["news pulse"] = "5.5",
    };

    static readonly Dictionary<string, string> Failures = new(StringComparer.Ordinal)
    {
        // The unavailable row's other half. Its behaviour half is asserted at
        // 2.3 by nightly-run, which induces a feed that does not answer and
        // reads the stored bars and the run log back. The banner giving the data
        // date and tonight's list absent rather than wrong are phase 5 surfaces,
        // and a claim that something is visible is a claim about a surface.
        ["Bulk price feed unavailable, banner"] = "5.4",
        // The chart half is reached at 1.5 by gap-refusal, so only the other
        // element is owed. The level sections arrive at 3.5 and the plan
        // section's tables at 4.4, which is the last surface the cell names.
        ["A gap in one name's series, level and plan sections"] = "4.6",
        // 20.9's two, which the plan calls an answer outside the grammar refused with its cause.
        ["An answer the idea generator cannot read, or one the runtime refuses"] = "20.9",
        ["The idea generator cannot ask the local model in the monthly run"] = "20.9",
        // 18.3's typical earnings move and long view, which a gapped name keeps none of.
        ["A gap in one name's series, typical earnings move and long view"] = "18.3",
        ["A split or dividend not caught"] = "1.6",
        ["A name whose trend state cannot be classified"] = "4.1",
        ["No band is eligible to carry a tranche"] = "4.4",
        ["Earnings date missing, the earnings reason"] = "5.4",
        ["Earnings date missing, the calendar"] = "4.3",
        // The store half is reached at 3.1 by fixture-expectations, so only the
        // other element is owed. The name page's fact strip is where
        // "not available, nn bars" is read, and 3.5 is the checkpoint that first
        // draws an indicator-derived region of that page.
        ["Fewer than 200 bars for a new index member, nn bars"] = "3.5",
        // The row's "What you see" cell claims the name disappears from the
        // universe screen, which is 5.1. 1.1 records the leave date and asserts
        // nothing a reader looks at.
        ["A name leaves the index"] = "5.1",
        ["A search returns snippets rather than full page text"] = "6.9",
        ["A search returns a site the applicable list does not carry"] = "6.9",
        ["The search tool is unavailable"] = "6.9",
        ["A theme refresh fails while a name's pass depends on it"] = "6.9",
        // 12.2's two, each answered by the gate that reads the absent value.
        ["Breadth not available on a night"] = "12.2",
        ["A gate's reading is absent for a name"] = "12.2",
        // 12.4's, answered by the command's rejection.
        ["A shape proposal rejected"] = "12.4",
        // 12.3's, answered by the night's script before any worker exists.
        ["The night's checkout is off main or holds a commit the remote's main lacks"] = "12.3",
        // 12.6's, answered by tonight's page and the night's own request.
        ["The market gate closed on a night"] = "12.6",
        ["No name passed the swing filter on a night"] = "12.6",
        ["No trade listed yet"] = "12.2",
        ["A trade whose outcome row is missing"] = "12.2",
        ["A still open trade whose outcome row is missing"] = "12.2",
        // The fundamentals item's five, a 12.2 correction.
        ["A member the provider returns no quarter for"] = "12.2",
        ["A member's new quarter is not yet posted when it is asked"] = "12.2",
        ["The provider refuses a quarters ask"] = "12.2",
        ["The quarters step reaches its limit or the day's allowance"] = "12.2",
        ["A night that stored no readings of the reported quarters"] = "12.2",
        // 12.7's correction, answered by tonight's page.
        ["Both lists on tonight's page empty on a night the swing filter listed"] = "12.7",
        // The model profiles, a 12.6 correction.
        ["A paid job's profile names a key the secrets file does not hold"] = "12.6",
        // The news labeller, a 12.6 correction.
        ["The local model does not answer"] = "12.6",
        ["An answer the labeller cannot read"] = "12.6",
        ["The labeller's month limit reached"] = "12.6",
        ["No label pin is written, or the run differs from the newest one"] = "12.6",
        ["The labeller's time limit passes"] = "12.6",
        ["Another local process holds the local model's lock when the labeller would ask"] = "12.6",
        ["An article refused by admissibility"] = "12.6",
        ["The labeller fails"] = "12.6",
        // The store's copy, the operator's ruling of 2026-10-02, and its 13.10 correction of 2026-10-08.
        ["A store copy that does not open and read"] = "13.10",
        ["The night, its drain or its labeller still holding the store after twenty hours"] = "13.10",
        ["A store copy ended before it finished"] = "13.10",
        ["Copies of the store gone from their folder that no copy removed"] = "13.10",
        // The decision card's four, 16.1.
        ["A rule a pick's card names that has no record"] = "16.1",
        ["No report date on file for a pick"] = "16.1",
        ["A pick the night read nothing for"] = "16.1",
        ["A rule that sets no stop"] = "16.1",
        // The card's plan in money and its presses, 16.2.
        ["No account kept for a pick's card, or one that cannot be read"] = "16.2",
        ["A press on a pick's card the card refuses"] = "16.2",
        // What could hit a pick and the operator's trades, 16.3.
        ["The dividend calendar refuses, or answers in a form that cannot be read"] = "16.3",
        ["A taken trade whose card's night or fill's session the store holds no bar for"] = "16.3",
        ["A hold running past the market events table's last date"] = "16.3",
        // The 16.1 ruling's local model chosen by a flag in its settings, and its load waited for.
        ["The local model is not loaded or still loading when a pass reaches it"] = "16.1",
        ["The local lane's settings flag no model as the default or more than one"] = "16.1",
        // The cards' rule rows, 17.2; the rule the night did not evaluate is named by the plan's own text and derives from it.
        ["A forming list on a night the market check closed"] = "17.2",
        // The setup ledger, 17.3.
        ["A reading the ledger cannot read"] = "17.3",
        ["An index's setups the ledger could not compute"] = "17.3",
        // 21.4's one, a history build asked for a span reaching the night's own rows.
        ["A history build asked for a session the night wrote"] = "21.4",
        ["A pulled series the data check cannot read"] = "23.1",
        ["The per-rule tests summed across the indices do not line up"] = "23.2",
        ["The long history's matching under its stop"] = "23.3",
        ["A code the provider prices by nothing"] = "23.4",
        ["A filer whose names are not the company's"] = "23.4",
        ["A filer whose facts the archive refuses"] = "23.5",
        ["A long ledger session the build cannot read"] = "23.6",
        // 21.6's two, which the plan names as section 18's rows for a source refusing and a member unanswered.
        ["A new reading's source refuses"] = "21.6",
        ["A member a new reading's source answers nothing for"] = "21.6",
        // The filings refresh, 17.3.
        ["The archive refuses or does not answer the filings refresh"] = "17.3",
        ["The archive has not posted a day's index"] = "17.3",
        // The insiders' trades, 19.13.
        ["An insider's filing the refresh cannot read"] = "19.13",
        // The fundamentals-first family, 17.8.
        ["A member no filed fact reaches"] = "17.8",
        // The market switches, the operator's ruling of 2026-10-03.
        ["The provider refuses or sends nothing for the index or the VIX on a night"] = "13.10",
        // The 9.2 correction of 2026-10-03, a drain that stops on an error.
        ["The drain stops on an error outside a pass"] = "9.2",
        // 14.1, a family rule's record guarded by a replay.
        ["A replay at a family rule's registration finds a trade the rule would keep differently"] = "14.1",
        // 14.2, the pulls.
        ["A name or a filer a companies, splits or revenue pull asks for is not served"] = "14.2",
        ["A company filing no sector, no count with its date or no CIK"] = "14.2",
        ["One of the fourteen moves of 2023-03-17 filed in another sector or under another filer"] = "14.2",
        ["A filer stating its revenue under none of the concepts"] = "14.2",
        ["A spin-off or a merger the provider files as a split"] = "14.2",
        // 14.3, the sector heavyweights.
        ["A member whose newest fetch files no sector"] = "14.3",
        ["A member whose newest fetch files no share count"] = "14.3",
        ["A sector holding fewer companies than the size cut"] = "14.3",
        ["A stock holding too few sessions for its averages or its look-back"] = "14.3",
        // 14.4, the context checks over the history.
        ["A drift print whose filer states no quarter the reading finds"] = "14.4",
        ["A pullback whose high session or night holds no RSI"] = "14.4",
        // 14.5, the heavyweights' sweep.
        ["A rebalance the night's book stored that the heavyweights' replay reads differently"] = "14.5",
        ["A heavyweight still held at the history's end"] = "14.5",
        // 14.6, the freezes and registrations.
        ["A sector fund or the index holds no close for a heavyweights' rebalance night"] = "14.6",
        ["The provider does not serve a member's estimates on the night"] = "14.6",
        ["The store's year holds fewer closes than a heavyweights' rebalance reads, or the rebalance reads no lead or no beta"] = "14.6",
        // 14.8, the wider universe's first test.
        ["A wider index's answer lists no member, or cannot be read"] = "14.8",
        ["A member of the S&P 400 or 600 a pull does not serve"] = "14.8",
        // 13.1, the family framework. The row about two families is read on the page once a second family is on it.
        ["A stock a family passes while a trade for it is still open"] = "13.1",
        ["A stock two families pass on one night"] = "13.2",
        ["A night the families list no stock"] = "13.1",
        // 13.2, breakouts.
        ["A member holding too few sessions for a breakout to be read"] = "13.2",
        ["A breakout with no typical move to place its stop by"] = "13.2",
        // 13.3, the earnings drift. Its row about a reaction session the bars do not reach derives from the plan.
        ["A print whose actual the calendar does not carry yet"] = "13.3",
        // 13.6, the family sweeps.
        ["A family sweep with no setting meeting its floors"] = "13.6",
        ["A leader sweep name with no sector"] = "13.8",
        // 13.9, the freezes and the records the registered family rules keep.
        ["A registered family rule whose evaluator the code no longer carries or has moved"] = "13.9",
        ["A family rule's trade whose stock's closes run out before it ends"] = "13.9",
        ["A family rule's benchmark whose night holds no member to enter"] = "13.9",
        // The sweep, a 12.5 correction, and its rerun.
        ["A chunk of the sweep fails twice"] = "12.5",
        ["The point-in-time check finds a difference"] = "12.5",
        ["A sweep candidate with no sector label"] = "12.5",
        // The stepped plan's risk, the 12.5 correction of 2026-10-01.
        ["A stepped plan filled nearer its stop than the stop setting's floor"] = "12.5",
        // The ideas' run, a 12.5 correction built once phase 13 was finished.
        ["An ideas' run in which no idea passes"] = "12.5",
        ["A market series missing on a session an idea reads"] = "12.5",
        // The pulls' provider stop, 17.1.
        ["A pull whose stated calls pass the provider stop"] = "17.1",
        // 18.1's three, which the plan names as the session closed and the cap reached.
        ["A quote asked outside the regular session"] = "18.1",
        ["The day's quotes reach their cap"] = "18.1",
        ["The provider answers a quote with no price, or does not answer"] = "18.1",
        ["Yahoo answers a stock's analysts with none, or does not answer"] = "20.13",
        ["The day's asks of Yahoo reach their cap"] = "20.13",
        ["The month's TipRanks calls are spent"] = "20.13",
        ["TipRanks does not answer, or answers with an error"] = "20.13",
        // 18.2's six, which the plan names by the raw table drawn where none sums and the Treasury yield read once.
        ["The Treasury refuses, or answers in a form that cannot be read"] = "18.2",
        ["A segment table whose segments sum to no total"] = "18.2",
        ["A quarter stored before its cash flow lines were kept"] = "18.2",
        ["A month of the analysts' ratings no fetch fell in"] = "18.2",
        ["The dividends history run past the stop"] = "18.2",
        ["No results release before the newest"] = "18.2",
        // 18.3's seven, which the plan names by the typical move over every stored print, the long view, each cause's source
        // and the plan's shares.
        ["No pull holds a name's first stored session"] = "18.3",
        ["A pulled print whose session or the session before it the pull misses"] = "18.3",
        ["Fewer than four prints read"] = "18.3",
        ["A move with no written cause, no labelled story and no filing inside it"] = "18.3",
        ["The page history reader cannot finish"] = "18.3",
        ["A name holding no plan, an S&P 400 or 600 member among them"] = "18.3",
        ["The plan and the long view read on different nights"] = "18.3",
        // 22.1's four, which the plan names as its four failure rows and not by the rows' names.
        ["A member short of the dip's 200 sessions"] = "22.1",
        ["A dip member with no typical move"] = "22.1",
        ["A dip member with no report date on file"] = "22.1",
        ["No next session stored for a dip trade"] = "22.1",
        // 22.2's one, which the plan names as a failure row.
        ["A market series missing a session the dip's sweep reads"] = "22.2",
        // 22.8's three, which the plan names as a quarter not yet filed, a line not stored and a financial company.
        ["A quarter reported and not yet filed"] = "22.8",
        ["A line the scorecard needs not filed"] = "22.8",
        ["A financial company on the scorecard"] = "22.8",
        // 22.9's two, which the plan names as a member the family cannot score or value and a buy waiting for its session.
        ["A member the quality family cannot score or value"] = "22.9",
        ["A quality buy whose next session is not stored"] = "22.9",
        // 22.13's two, which the plan names as a filing the family cannot weigh and a buy waiting for its session.
        ["A filing the Fundamentals family cannot weigh"] = "22.13",
        ["A Fundamentals buy whose next session is not stored"] = "22.13",
        // 21.11's row, which the plan names as section 18's row for a trade two families took.
        [PaperTwoFamilies] = "21.11",
        // 26.1's two, which the plan names as the light and the search and not by the rows' names.
        ["The bar's light gets no answer"] = "26.1",
        ["The search's list of stocks is not read"] = "26.1",
    };

    // The two rows of the read and write matrix whose component already exists.
    // Every other row resolves through Components, which the catalogue shares.
    // A matrix row claims what its component touches across every store, and
    // most of those stores are not built, so the row is not assertable until
    // the last of them is.
    static readonly Dictionary<string, string> MatrixRows = new(StringComparer.Ordinal)
    {
    };

    // Section 17's limits. Each row is a claim about the code, and the code
    // that would carry it arrives with the component the row constrains.
    static readonly Dictionary<string, string> LimitDuePoints = new(StringComparer.Ordinal)
    {
        // nightly-cost is implemented at 1.4, over the shipped source and a
        // recorded run, which is the first point either limit is asserted.
        ["Model calls in the nightly run"] = "1.4",
        ["Per-name network calls in the nightly run"] = "1.4",
        ["Nightly wall clock, at index size"] = "5.7",
        // Retention is what makes the year a limit rather than a description,
        // and it lands with the fetcher at 1.4.
        ["Bar history kept"] = "1.4",
        ["Level window"] = "3.4",
        ["Swing lookback"] = "3.2",
        ["Band merge distance"] = "3.4",
        ["Band width"] = "3.4",
        ["Tranches, exits"] = "4.5",
        ["Tranche eligibility"] = "4.4",
        ["Earnings horizon"] = "4.7",
        ["Nightly row coverage"] = "5.4",
        ["Reports the night asks for"] = "11.4",
        ["Group floor"] = "11.5",
        ["Peer return window"] = "11.6",
        ["Peers drawn"] = "11.6",
        ["Peer likeness floor"] = "11.6",
        ["Relative strength windows"] = "12.1",
        ["Pullback depth"] = "12.2",
        ["Volume dry-up"] = "12.2",
        ["Trade reward to risk"] = "12.2",
        ["Trade stop distance"] = "12.2",
        ["Earnings exclusion"] = "12.2",
        ["Recent high window"] = "12.1",
        ["Range tightness windows"] = "12.1",
        ["Event session share"] = "11.9",
        ["Event volume ratio"] = "12.3",
        ["Shape calibration nights"] = "12.3",
        ["Gate bands"] = "12.3",
        ["List band"] = "12.3",
        ["Shape lever ranges"] = "12.4",
        ["Trigger arrival window"] = "12.4",
        ["Shape acceptance bound"] = "12.4",
        ["Swing trade plan"] = "12.2",
        ["Distinct trials"] = "12.5",
        // The fundamentals item's ten, a 12.2 correction.
        ["Quarters step"] = "12.2",
        ["Quarters fill"] = "12.2",
        ["Quarter prices"] = "12.2",
        ["Trajectory quarters"] = "12.2",
        ["Business state"] = "12.2",
        ["Estimate record"] = "12.2",
        ["Met tolerance"] = "12.2",
        ["Earnings quality"] = "12.2",
        ["Valuation position"] = "12.2",
        ["Weighted calls a quarters ask"] = "12.2",
        // The model profiles, a 12.6 correction.
        ["Paid model profiles"] = "12.6",
        ["Paid model retirement warning"] = "12.6",
        ["A report named for its cost"] = "12.6",
        // The news labeller, a 12.6 correction.
        ["News labelling window"] = "12.6",
        ["News labeller time limit"] = "12.6",
        ["News labeller month limit"] = "12.6",
        // The store's copy, the operator's ruling of 2026-10-02.
        ["Store copies"] = "13.10",
        // The market switches, the operator's ruling of 2026-10-03.
        ["Market switches"] = "13.10",
        ["Unreadable answers for a digit"] = "12.6",
        ["News article retention"] = "12.6",
        // The family framework, 13.1.
        ["Names a family lists"] = "13.1",
        // The breakout's settings, 13.2.
        ["Breakout high window"] = "13.2",
        ["Breakout volume multiple"] = "13.2",
        ["Breakout range window"] = "13.2",
        ["Breakout range ceiling"] = "13.2",
        ["Breakout stop"] = "13.2",
        ["Breakout session cap"] = "13.2",
        // The earnings drift's settings, 13.3.
        ["Drift window"] = "13.3",
        ["Drift reaction"] = "13.3",
        ["Drift volume multiple"] = "13.3",
        ["Drift target"] = "13.3",
        ["Drift session cap"] = "13.3",
        // The sector leaders' settings, 13.4.
        ["Leader sectors"] = "13.4",
        ["Leader share"] = "13.4",
        ["Sector ranking floor"] = "13.4",
        // The family sweeps, 13.6.
        ["Breakout sweep grid"] = "13.6",
        ["Drift sweep grid"] = "13.7",
        ["Leader sweep grid"] = "13.8",
        ["Family sweep floors"] = "13.6",
        ["Family sweep test"] = "13.6",
        // The freezes, 13.9.
        ["Pullback base"] = "13.9",
        ["A family rule's list"] = "13.9",
        // The pulls' readings, 14.2; the sector on a session, the rank by company and revenue as first filed are named
        // by the plan's own text and derive from it.
        ["Company value"] = "14.2",
        ["Archive requests"] = "14.2",
        // The readings the S&P 400's and 600's rules and their sweeps read, 15.2.
        ["Liquidity floors of the 400's and 600's rules"] = "15.2",
        ["Trade cost of the 400's and 600's rules"] = "15.2",
        ["Profit gate and coverage of the 400's and 600's rules"] = "15.2",
        ["Readings of the 400's and 600's rules"] = "15.2",
        // The sector heavyweights' settings, 14.3, frozen at 14.6 with their registrations, and the analysts' revisions.
        ["Heavyweights' size cut"] = "14.3",
        ["Heavyweights' look-back"] = "14.3",
        ["Heavyweights' leaders"] = "14.3",
        ["Heavyweights' rebalance and exits"] = "14.3",
        ["Heavyweights' registrations"] = "14.6",
        ["Estimates raised"] = "14.6",
        // The wider universe's first test, 14.8.
        ["Wider universe test"] = "14.8",
        // The context checks, 14.4.
        ["A print's revenue quarter"] = "14.4",
        ["Context ideas' test"] = "14.4",
        ["RSI fall order"] = "14.4",
        // The decision card's values, 16.1.
        ["Card sector place"] = "16.1",
        ["Card cover floor"] = "16.1",
        ["Card held share"] = "16.1",
        ["Card round trip"] = "16.1",
        ["Card position cap"] = "16.2",
        ["Card sector open trades"] = "16.2",
        ["Dividend calendar sessions"] = "16.3",
        ["Operator's record minimum"] = "16.3",
        ["Card hold with no cap"] = "16.3",
        ["Dividend step"] = "16.3",
        // The heavyweights' sweep, 14.5.
        ["Heavyweights' sweep grid"] = "14.5",
        // Four of the five searches' rows and the pulls' provider stop, 17.1; the heavyweights' six settings a design
        // are named by the plan's own text and derive from it.
        ["Index second stage's added levels"] = "17.1",
        ["Mid cap drift's last two years"] = "17.1",
        ["Mid cap pullback's half steps"] = "17.1",
        ["Provider stop of a pull"] = "17.1",
        // The cards' thresholds, 17.2; the stretch mark is named by the plan's own text and derives from it.
        ["Forming list thresholds"] = "17.2",
        // The setup ledger's gates and its budget, 17.3.
        ["Setup ledger's loose gates"] = "17.3",
        ["Setup ledger's history budget"] = "17.3",
        // The filings refresh's limit, its days, its first read, its pace and its first period, 17.3.
        ["Filings refresh"] = "17.3",
        // The tester's folds, bar, fixed level, stability screen and floors, 17.4, which the plan names by their parts.
        ["The tester's folds"] = "17.4",
        ["The tester's bar"] = "17.4",
        ["The tester's fixed level"] = "17.4",
        ["The tester's stability screen"] = "17.4",
        ["The tester's floors"] = "17.4",
        // The autopsy's proposals, 17.5, which the plan names as its proposals; the exit menu derives from the plan.
        ["The autopsy's proposals"] = "17.5",
        // The conditions' search and null, 17.6, which the plan names by their parts.
        ["The conditions' search"] = "17.6",
        ["The conditions' null"] = "17.6",
        // The fundamentals-first family's search, 17.8, which the plan names as its grid; the family's row is named by the
        // plan's own heading and derives from it.
        ["The fundamentals-first search"] = "17.8",
        // The adopt setting, 17.9, which the plan names as the automatic setting; the live alarm's row derives from the
        // plan's own text.
        ["The adopt setting"] = "17.9",
        // The research template, 12.6 corrections.
        ["Risk kinds"] = "12.6",
        ["Sector sites"] = "12.6",
        ["Report rates"] = "12.6",
        ["Section review"] = "12.6",
        // The sweep, a 12.5 correction, and its rerun.
        ["Sweep grid"] = "12.5",
        ["Sweep starting point"] = "12.5",
        ["Sweep variants"] = "12.5",
        ["Sweep run"] = "12.5",
        ["Sweep edge"] = "12.5",
        ["Sweep conditions"] = "12.5",
        ["Sweep point in time"] = "12.5",
        ["Sweep search"] = "12.5",
        // The ideas' run, a 12.5 correction built once phase 13 was finished.
        ["Ideas on the base"] = "12.5",
        ["Ideas test"] = "12.5",
        // 18.1's cap and interval, which the plan names as the day's cap and the five minutes.
        ["Live quotes a day"] = "18.1",
        ["Quote interval"] = "18.1",
        ["Analyst asks a day"] = "20.13",
        ["Analyst ask interval"] = "20.13",
        ["TipRanks calls a month"] = "20.13",
        ["TipRanks press wait"] = "20.13",
        // 18.2's two, which the plan names as the eight quarters, the twelve and the pull of the dividends' history.
        ["Report windows"] = "18.2",
        ["Dividend history run"] = "18.2",
        // 19.5's correction notice's age, which the plan names as R16 and not by the row's name; its near-level row the
        // plan names.
        ["Correction notice age"] = "19.5",
        // 19.6's window, which the plan names as the Queue's window.
        ["Queue window"] = "19.6",
        // The 18.4 correction of 2026-11-02's limits, which the plan does not name.
        ["Report page's day limits"] = "18.4",
        ["The data check's volume"] = "23.1",
        ["The data check's jumps"] = "23.1",
        ["The data check's starts to read"] = "23.1",
        ["The verdict across the indices"] = "23.2",
        ["The long history's stop"] = "23.3",
        ["The long history's hand check"] = "23.3",
        ["The long history's keys"] = "23.3",
        ["The long history's left-out kinds"] = "23.3",
        ["The long history's prices"] = "23.4",
        ["The long history's first test years"] = "23.5",
        ["The long tables' budget"] = "23.6",
        ["The per-rule test over the long history"] = "23.7",
        ["The search over the long history"] = "23.8",
        ["The buy and sell points"] = "23.8",
        ["The sector map"] = "23.9",
        // 22.1's settings, which the plan names as the family's provisional rule.
        ["The short-term dip"] = "22.1",
        // 22.2's grid, which the plan names as the sweep's grid row.
        ["The short-term dip's sweep grid"] = "22.2",
        // 22.8's numbers, which the plan names as section 17's tolerance and cut points.
        ["The fundamentals scorecard's numbers"] = "22.8",
        // 22.9's settings, which the plan names as section 17's starting settings of the family.
        ["Quality at a fair price's starting settings"] = "22.9",
        // 22.10's grid, which the plan names as section 17's grid of the history test.
        ["Quality at a fair price's history test"] = "22.10",
        // 22.13's settings, which the plan names as section 17's starting settings of the Fundamentals family.
        ["The Fundamentals family's starting settings"] = "22.13",
        // 21.6's two, which the plan names as section 17's weights.
        ["The night's estimate trends"] = "21.6",
        ["FINRA's short interest"] = "21.6",
        // 21.8's row, which the plan names as section 17's row of the variant.
        ["The ranking variant"] = "21.8",
        // 21.9's row, which the plan names as section 17's row of the exposure.
        ["The graded exposure variant"] = "21.9",
        // 21.10's row, which the plan names as section 17's windows and floor.
        ["Choosing a version by its record"] = "21.10",
        // 21.12's row, which the plan names as section 17's cap.
        ["The monthly run's housekeeping asks"] = "21.12",
        // 26.1's row, which the plan names as the search's limit and the light.
        ["The bar's search and light"] = "26.1",
        // The rows of the wording's limits, each at the checkpoint whose check the plan says holds it.
        ["A page's headings"] = "26.5",
        ["A table's repeated rows"] = "26.8",
        ["A chart's mark in black"] = "26.8",
        ["A page's repeated sentences"] = "26.9",
        ["A page as it opens"] = "26.16",
        ["A trade's per cent of cost"] = "26.21",
        ["A figure with no dollar sign"] = "26.21",
    };

    static readonly Dictionary<string, string> NightlySteps = new(StringComparer.Ordinal)
    {
        // 8.6, the rule version scorer's own step.
        ["Replay tonight's name-nights"] = "8.6",
        // The step is a claim about the nightly script running it in order, and
        // the script is built at 1.4. A step whose component lands earlier is
        // still not run by a night until then.
        ["Load index membership"] = "1.4",
        ["Backfill one year"] = "1.4",
        ["Fetch the day"] = "1.4",
        ["Check splits and dividends"] = "1.6",
        ["Fetch the index's dated events"] = "4.3",

        // The nine that were one step until 4.0. Written as "For every name:
        // indicators, swings, volume profile, levels, trend state, ladder,
        // moves, list reasons, facts file" they carried one due point, phase 5,
        // and a claim whose due point is a phase cannot fail until that phase's
        // first checkpoint lands. What that hid is that the swing finder, the
        // volume profile builder and the level builder have shipped since phase
        // 3 and no night has ever run one: their only callers are in this
        // suite. Nine claims, each owed at the checkpoint that puts its stage
        // into the night's own order.
        ["Compute the indicators"] = "4.1",
        ["Compute the chart's averages"] = "3.1",
        ["Mark the swings"] = "4.1",
        ["Build the volume profile"] = "4.1",
        ["Build the levels"] = "4.1",
        ["Classify the trend state and build the ladder"] = "4.1",
        ["Annotate the largest moves"] = "5.2",
        ["Compute the swing readings"] = "12.1",
        // The 12.2 correction that reads the reported quarters every night, on the operator's ruling of 2026-09-27; from
        // 23.10's second part the night asks for them inside the swing filter's step, its step of its own retired.
        ["Read the reported quarters of every member"] = "12.2",
        ["Evaluate every member through the swing filter"] = "12.2",
        // 17.3's step, the setup ledger after the swing filter's.
        ["Append tonight's setups to the ledger"] = "17.3",
        // 17.3's step, the filings refresh after the quarters fetch.
        ["Read the archive's daily index"] = "17.3",
        // 18.2's step, the Treasury's 10-year after the filings refresh.
        ["Ask the Treasury"] = "18.2",
        // 22.9's step, Quality at a fair price after the filings refresh.
        ["From 22.9, read Quality at a fair price"] = "22.9",
        // 22.13's step, the Fundamentals family after Quality at a fair price.
        ["From 22.13, read the Fundamentals family"] = "22.13",
        // The accounts' own step, after the Fundamentals family's.
        ["Work what each strategy's account bought"] = "27.2",
        ["Count the ordinary nights stored under the open filter version"] = "12.4",
        ["Evaluate the list reasons"] = "5.4",
        ["Ask for six reports taken in turn"] = "11.4",
        // 12.6's correction, the news labeller's row after the night's request, the off-peak run starting the labeller.
        ["Start no news labeller"] = "12.6",
        // The store's copy, the operator's ruling of 2026-10-02, the night starting none from their word of 2026-11-20.
        ["Start no copy of the store"] = "13.10",
        ["Write the facts file"] = "5.3",

        ["Fill forward returns"] = "5.5",
        ["Count today"] = "5.5",
        ["Close the arithmetic"] = "5.5",
        // 24.4's step, the AI stock picker after the store's copy.
        ["From 24.4, the AI stock picker"] = "24.4",
        // 24.27's step, the queued survivors walked after the store's copy.
        ["From 24.27, walk each queued survivor"] = "24.27",
        // The 24.19 correction's step, the background variants waiting for a slot after the survivors'.
        ["From the 24.19 correction of 2026-11-27, register each background variant"] = "24.19",
    };

    // Figure 12.1's boxes, which are the research flow and land in phase 6.
    //
    // Keyed on the figure and the box together, as everything else here is keyed
    // on the table and the subject: a box name is unique inside a figure and
    // nowhere else, and a matcher keyed on the opening of a value answers about
    // everything sharing it.
    //
    // Figures 9.1 and 10.1 are not here. Every one of their boxes has landed and
    // names the check that reached it in Reached above, which is where a claim
    // with a verdict belongs.
    static readonly Dictionary<string, string> Figures = new(StringComparer.Ordinal)
    {
        [CheckReach.Key("Figure 12.1", "Is there a research record?")] = "6.5",
        [CheckReach.Key("Figure 12.1", "Does it still stand?")] = "6.5",
        [CheckReach.Key("Figure 12.1", "All four no")] = "6.5",
        [CheckReach.Key("Figure 12.1", "A pass is warranted")] = "6.8",
        [CheckReach.Key("Figure 12.1", "Write the sections")] = "6.8",
        [CheckReach.Key("Figure 12.1", "Check every claim")] = "6.4",
        [CheckReach.Key("Figure 12.1", "Store it")] = "6.4",
    };

    // Every verdict note this map holds, for the guard that keeps a count of a
    // row's own parts out of them: a count typed into a note is read against
    // nothing and the report prints it whatever the row holds.
    // see: A verdict note states no count of the row's own parts
    internal static IEnumerable<string> Notes => Reached.Values.Select(scoped => scoped.Note);

    internal static Scoped For(string table, string subject)
    {
        // The ones that have landed. Each names the check that reached it,
        // because a PASS naming none is a PASS by fiat.
        if (Reached.TryGetValue(CheckReach.Key(table, subject), out var reached))
        {
            return reached;
        }

        var due = Resolve(table, subject).Due;

        return string.IsNullOrEmpty(due)
            ? throw new InvalidOperationException(
                $"No scope is declared for '{subject}' under '{table}'. A claim with no entry " +
                "would be left unexamined by omission, which is the one thing this map exists " +
                "to make impossible.")
            : new Scoped(Verdict.OutOfScope, $"nothing asserts this until {due}", string.Empty);
    }

    // Every subject and the due point it resolves to, so the reconciliation can
    // read the two halves apart: what the plan supplied, and what is written
    // here because the plan could not.
    // Every map Resolve consults, and the list is the population the shadow
    // check reads. FixtureRows and Screens were absent from it until 6.0, which
    // is the same under-reporting the check exists to catch arriving inside the
    // check: three fixture rows held a written value the plan could supply and
    // nothing could say so, because the map they sat in was not in the
    // population. Screens keys are composite and can never derive, and they are
    // listed anyway, because a population defined by what could match is
    // defined by the thing it is checking.
    internal static IReadOnlyList<string> ResidualSubjects() =>
        [.. DerivedIsLate.Keys, .. DerivedIsEarly.Keys, .. Components.Keys, .. Stores.Keys,
            .. Failures.Keys, .. MatrixRows.Keys, .. LimitDuePoints.Keys, .. NightlySteps.Keys,
            .. Figures.Keys, .. FixtureRows.Keys, .. Screens.Keys];

    internal static IReadOnlyList<string> DeclaredExceptions() =>
        [.. DerivedIsLate.Keys, .. DerivedIsEarly.Keys];

    // A nightly-step key is a prefix of a subject and not a subject. The
    // resolver matches a step's whole text against these, so it never asks
    // PlanCheckpoints.DueFor with a key, and the plan naming a prefix says
    // nothing about whether that value could derive. Reading one as shadowing
    // the plan reports a question nobody asks, which is what 6.0 found by
    // writing "Run the overnight queue" into the checkpoint that builds it.
    // Named here rather than excluded inside the check, so the exclusion is a
    // property of the map and the check asserts what makes it excludable.
    internal static IReadOnlyList<string> ResidualPrefixSubjects() => [.. NightlySteps.Keys];

    // A fixture row's key is the name of a file and not a claim subject, and
    // the names are ordinary words: fundamentals, calendar, membership, fetch,
    // indicators, swings, levels, ladder, moves, facts, listings. The plan uses
    // every one of them in several checkpoints, so a derivation over the key
    // answers about the first checkpoint that happens to use the word and not
    // about the row. Widening the shadow check's population at 6.0 showed it in
    // one run: fourteen of them derived, and moves gave 2.1 against a real 5.2,
    // levels gave 5.1 against 3.4, and forward returns gave what is now 8.1 against 5.5.
    // So the whole map is written, uniformly, and this is the reason rather
    // than three of it deriving by the luck of a distinctive phrase.
    internal static IReadOnlyList<string> ResidualFileNameSubjects() => [.. FixtureRows.Keys];

    // Late first, then early, each with the direction it claims, so the
    // reconciliation can assert the claim rather than take the label.
    internal static IReadOnlyList<DuePointException> Exceptions() =>
    [
        .. DerivedIsLate.Select(pair => new DuePointException(pair.Key, pair.Value, Later: true)),
        .. DerivedIsEarly.Select(pair => new DuePointException(pair.Key, pair.Value, Later: false)),
    ];

    // Which half of this file answered, alongside the answer itself.
    //
    // The origin is returned rather than inferred, and that is the repair. The
    // old metric asked whether a subject was absent from the residual list and
    // whether the plan could name it, which is a question about capability and
    // not about what happened. Fifteen screens rows answered here by their table
    // heading were counted as derived from the plan, because the plan's prose
    // contains the words "The table" and "The chart" and the count never asked
    // which branch had run. A third of a floored population was measuring the
    // wrong thing, and the floor sat under it saying nothing.
    internal static (string? Due, DueOrigin Origin) Resolve(string table, string subject)
    {
        // The ones the plan names in a way that cannot be read, each carrying
        // the reason beside it above.
        if (DerivedIsLate.TryGetValue(subject, out var late))
        {
            return (late, DueOrigin.Exception);
        }

        if (DerivedIsEarly.TryGetValue(subject, out var early))
        {
            return (early, DueOrigin.Exception);
        }

        if (Screens.TryGetValue(CheckReach.Key(table, subject), out var screen))
        {
            return (screen, DueOrigin.Screens);
        }

        if (Figures.TryGetValue(CheckReach.Key(table, subject), out var figure))
        {
            return (figure, DueOrigin.Residual);
        }

        if (table == LimitsTable && LimitDuePoints.TryGetValue(subject, out var limit))
        {
            return (limit, DueOrigin.Residual);
        }

        if (table == MatrixTable && MatrixRows.TryGetValue(subject, out var row))
        {
            return (row, DueOrigin.Residual);
        }

        if (table == NightlyRunSteps.Heading)
        {
            var step = NightlySteps
                .FirstOrDefault(entry => subject.StartsWith(entry.Key, StringComparison.Ordinal))
                .Value;

            if (step is not null)
            {
                return (step, DueOrigin.Residual);
            }
        }

        if (Components.TryGetValue(subject, out var component))
        {
            return (component, DueOrigin.Residual);
        }

        if (Stores.TryGetValue(subject, out var store))
        {
            return (store, DueOrigin.Residual);
        }

        if (Failures.TryGetValue(subject, out var failure))
        {
            return (failure, DueOrigin.Residual);
        }

        if (table == FixtureTable && FixtureRows.TryGetValue(subject, out var row2))
        {
            return (row2, DueOrigin.Residual);
        }

        // Nothing above it carried this subject, so the plan is asked. This is
        // the half that cannot go stale: BUILD_PLAN's checkpoint text is the
        // first statement of which checkpoint does the work, and a due point
        // read from it moves when the plan is reordered.
        var derived = PlanCheckpoints.DueFor(subject);

        return derived is null ? (null, DueOrigin.Nothing) : (derived, DueOrigin.Plan);
    }
}
