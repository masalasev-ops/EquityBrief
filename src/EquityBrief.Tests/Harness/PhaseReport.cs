using EquityBrief.Tests.Checks;

namespace EquityBrief.Tests.Harness;

internal enum Verdict
{
    Pass,
    Fail,
    OutOfScope,
    Unexamined,
}

// By names the check that reached the verdict. A PASS that names none, or one
// naming a check whose declared reach does not include it, is a PASS by fiat,
// which the reconciliation refuses.
internal sealed record Claim(string Table, string Subject, Verdict Verdict, string Note, string By = "", IReadOnlyList<string>? Also = null);

// A table and what covers it. Check names an instrument that runs now and has
// declared it reaches this table; Due names the point at which one will.
internal sealed record PlacedTable(
    string Heading,
    int Claims,
    string Placement,
    string Check = "",
    string Due = "");

internal sealed record CheckCoverage(string Check, string Runs, string Carrier, string Reads);

internal sealed record PhaseReportModel(
    IReadOnlyList<PlacedTable> Tables,
    IReadOnlyList<Claim> Claims,
    FixtureStatus Fixture,
    IReadOnlyList<CheckCoverage> Coverage,
    int Reconciled)
{
    // The declared exceptions whose derived due point is earlier than the truth.
    // They are on the report because an unsafe derivation visible only in a
    // source comment is one nobody sees again.
    internal IReadOnlyList<DuePointException> UnsafeExceptions { get; init; } = [];

    // What the run behind this report did, carried so both surfaces and the
    // exit code read one value rather than three.
    internal SuiteRun Suite { get; init; } = SuiteRun.Nothing;

    // Carried checks that did not run or did not hold. Counted beside the
    // claims because a check can fail with no claim attached to it.
    internal int ChecksNotPassing { get; init; }

    // What the newest entry of the record states of the run over the tree
    // carrying it, held to the figures this report measured. The command reads
    // it; a report the suite builds reads none.
    internal RecordFigures Record { get; init; } = RecordFigures.NotRead;

    internal int Count(Verdict verdict) => Claims.Count(claim => claim.Verdict == verdict);

    // Stated once. It was written out twice, in the command that returns the
    // exit code and in the writer that stamps the artifact, which is two
    // statements of one fact and the pair could disagree with nothing to
    // reconcile them.
    //
    // Five conditions and each covers what the others cannot. No claim was
    // checked and found wanting; none went unchecked; every carried check ran
    // and held, which catches one that reaches no claim; the run behind it
    // was clean, which is the only one that can see a failure in a class
    // carrying no check at all; and the figures the newest entry wrote before
    // the run are the ones it measured, which is what lets no commit after the
    // run fill one in.
    internal bool Green =>
        Count(Verdict.Fail) == 0
        && Count(Verdict.Unexamined) == 0
        && ChecksNotPassing == 0
        && Suite.Clean
        && Record.Agree;
}

// How a table that makes no claims is placed: the reason it makes none and,
// where one exists, the instrument that covers it instead or the point at
// which one will. A placement naming neither is a table the document itself
// puts outside the claim scope, and its reason has to say so.
internal sealed record Placement(string Reason, string Check = "", string Due = "");

// Turns the architecture's tables into claims with a verdict each.
//
// Every table in the document is placed. A table that yields claims is named in
// ClaimSources; every other table is named in Placed with the reason it makes no
// claims and, where one exists, the instrument that covers it instead. A table
// in neither list stops the harness, because a table nobody placed is a table
// that can go unread.
internal static class PhaseReport
{
    // The claim scope the architecture states for itself, in the Verification
    // harness row of the component catalogue: sections 7, 14, 15, 16 and 18.
    // Section 14 carries no table, which the harness reports rather than hides.
    //
    // Section 17 is here as well, because its own note says each row is a claim
    // about the code and that the harness parses the table. It was placed as
    // asserted by pinned-constants until 0.7's review, and that check reads
    // CLAUDE.md, BUILD_PLAN.md, global.json, src/Directory.Build.props and the
    // workflow, never this document, so twenty-nine claims were removed from
    // the count by a placement naming an instrument that could not reach them.
    static readonly string[] ClaimSources =
    [
        "7. Component catalogue",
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
        "15.31 The month's winners",
        "15.11 How a reason's record is displayed",
        "16. Data stores and the read and write matrix",
        "Read and write matrix",
        "17. Limits, spend and the numbers the harness asserts",
        "18. Failure behaviour",
        "19.1 What a fixture holds",
    ];

    static readonly Dictionary<string, Placement> Placed = new(StringComparer.Ordinal)
    {
        ["3. Vocabulary"] = new Placement(
            "definitions the document uses, not claims it makes about the code"),
        ["4. The report, section by section, and where each part comes from"] = new Placement(
            "outside the claim scope the catalogue states; the sections it maps are asserted by the screens tables in 15"),
        // The patterns what the numbers say is written from, which the name page's numbers claim in 15.9. The
        // rows are text a renderer writes rather than claims about it, so they are held to the renderer's own
        // patterns word for word in both directions instead of being counted a claim each.
        ["What the numbers say, pattern by pattern"] = new Placement(
            "the sentences the name page's numbers open with, each pattern held word for word to the one the renderer writes from, in both directions; what the page draws from them is claimed in 15.9",
            Check: "read-surface"),
        // Section 15.23's word list, from 22.5. Its rows are words a page draws rather than claims about the code, held
        // word for word in both directions to the lists the pages write from, as the name page's patterns above are,
        // and the terms are refused on each page its last table names, so each table is placed whole.
        ["The build's terms in the reader's words"] = new Placement(
            "the terms the build uses with the reader's words for each, held word for word to the pages' own list in both directions and refused in every card of each page the check covers",
            Check: "plain-words"),
        ["Each strategy's one name"] = new Placement(
            "the one name every page draws for each strategy with the word the store keeps for it, held word for word to the list the pages are put into names by, in both directions",
            Check: "plain-words"),
        ["The one form of each date, time and amount"] = new Placement(
            "the form every page draws of each date, time and amount the store keeps, each stored form put through what puts a page into its words as it leaves and read against the form beside it",
            Check: "plain-words"),
        ["The build's own words as every page draws them"] = new Placement(
            "each word the build uses of its own parts with what every page draws in its place, held word for word to the list the pages are put into the reader's words by, in both directions",
            Check: "plain-words"),
        ["Each step a setup stores, in the reader's words"] = new Placement(
            "each step a setup's rule stores with what a stock one step short of it missed, held word for word to the pages' own list in both directions and to every step each rule stores",
            Check: "plain-words"),
        ["What higher means under each heading"] = new Placement(
            "what higher means under each heading of what is behind a stock, held word for word to the pages' own list and heading for heading to the chart's",
            Check: "plain-words"),
        ["The pages the plain-words check covers"] = new Placement(
            "the pages the check renders, held to the pages its code renders in both directions",
            Check: "plain-words"),
        // 5.4 and not 5.1. Its reason names the listings expectations and
        // `listing` is created at 5.4, so this is the third row of the same
        // family: a due point naming a checkpoint that does not produce the
        // store its own reason reads. The other two were the `listings-coverage`
        // roster row and section 17's row coverage limit, and this one was
        // caught by recording 5.1 before the run that verifies it, which is what
        // done condition 8 exists for.
        // Converted from a due point to a check at 5.4, which is the checkpoint
        // its own reason named: the listings expectations exist now, so the
        // placement names the instrument that reaches it rather than the point
        // it waits for. A placement still owed at a checkpoint the record shows
        // as landed is refused, which is what 1.5 did with the gap row and what
        // this run did here.
        ["11. The shortlist and its six reasons"] = new Placement(
            "rules, asserted by the fixture's listings expectations, each reason recomputed from the tables it reads",
            Check: "fixture-expectations"),
        // Section 12.2's second table. Its heading is an h4 rather than a
        // numbered one, because the numbers in this document are navigation and
        // it sits inside 12.2 rather than beside it. The rows are the lane each
        // section is written in, which is configuration rather than structure by
        // the paragraph above them, and the shape of that configuration is the
        // hole BUILD_PLAN settles at 6.0.
        //
        // Re-pointed at 6.6, which rewrote the table to say what code works out for
        // each section, what the model is asked to write and what the section must
        // pass, where it said only what goes in. The lanes, the section names, the
        // prompts and the two rules a row names are asserted from 6.6 by
        // claim-admissibility, which reads them against the configured default and
        // the checker in both directions. What the paid rows say code works out is
        // the research runner's at 6.8 and the theme runner's at 6.9, so the whole
        // table is reached at the later of those and not before.
        //
        // Converted from a due point to a check at 6.9, the later of the two, by the
        // run that verified it: a placement still owed at a checkpoint the record shows
        // as landed is refused, as section 11's was at 5.4. It names the check that
        // opens the document and reads the table's own rows, and its reason names the
        // records that assert what the paid rows say code works out.
        ["What each lane actually writes"] = new Placement(
            "each section's lane, what code works out before a model is asked, what the model is asked " +
            "to write and what the section must pass to be stored. The lane is a configured default; the " +
            "rows' lanes, sections, prompts and rules are read against the code in both directions by " +
            "claim-admissibility from 6.6, and what the paid rows say code works out is asserted by the " +
            "research record from 6.8 and the theme record from 6.9. The due point was 6.0 until 6.0, a " +
            "point that never lands, 6.6 until 6.6 rewrote the table, and 6.9 until 6.9 landed",
            Check: "claim-admissibility"),
        // The two tables the loop is planned in, each due at the report rather
        // than at its first checkpoint: 13.2 names three things that improve and
        // the last of them is scored at 8.6, and 13.3's eight guardrails are held
        // by tests spread from 8.1 to 8.6. A placement due where the first of a
        // table's rows is built is a table claimed before most of it exists,
        // which is what these two said at 8.1 until 8.0 read them row by row.
        ["13.2 Three things that can improve, shallowest first"] = new Placement(
            "the loop's own plan, each row that names a phase read against the checkpoints of that phase its cell names, by title, and against what the record shows built, and the row that names none read against the open operating obligation it cites, by its trigger and its surface",
            Check: "architecture-conformance"),
        ["13.3 The guardrails"] = new Placement(
            "the loop's guardrails, each clause and each listed subject quoted from its cell with the cell covered by them, mapped to a test whose own code names the shipped member the clause is enforced by, or whose literals name the stored name it is enforced through, or to the obligation owing it, with every guardrail mapped and no test holding two; whether each test's assertions hold its clause is a reading recorded when the mapping changes; and the loop asserted to have changed nothing on evidence below its stated minimum over the register's rows and the version windows a whole recorded night ran over",
            Check: "architecture-conformance"),
        // 1.8, and the journey here is worth stating because it was wrong twice.
        //
        // It was owed at 0.6, which had landed, then re-pointed to 1.3 and then
        // to 1.1 on the reasoning that the first manifest arrives with the first
        // captured input. The manifest does arrive at 1.1 and is checked there.
        // But this table is not about the manifest: its rows are bars,
        // fundamentals, news and the expectations, and a fixture holding one
        // captured input holds almost none of what the table describes. Owing it
        // where the first manifest lands confused one row for the table.
        //
        // 1.8 is where phase 1's expectations land, which is the first point the
        // fixture holds a shape this table can be read against.
        ["19.2 What the harness checks"] = new Placement(
            "this harness's own scope, whose rows arrive with the fixture and with the components they read; the last of them was the candidate register, and the migration at 8.3 is what let its row be put to something rather than described",
            Check: "architecture-conformance"),
        ["19.3 What it produces"] = new Placement(
            "this harness's own output, asserted over the generated report rather than over the model behind it",
            Check: "architecture-conformance"),
        ["20. Build phases, each with its visible output"] = new Placement(
            "the plan, held by BUILD_PLAN.md and recorded against by PROGRESS.md"),
        ["Settled questions"] = new Placement(
            "a record of decisions taken, not a claim about code"),
        ["Open questions"] = new Placement(
            "questions the corpus has not settled, each linked from the rule that rests on it, not a claim about code"),
        ["23. Sources"] = new Placement(
            "the sources phase 10's rules cite, with where each was read and how much of it; a record of what was read, not a claim about code"),
    };

    // The figures, placed on the same terms as the tables.
    //
    // Added at 5.0. The phase 4 sign-off found that figure 10.1's rows were
    // reached by nothing, which is how the trailing stop rule drifted from the
    // corpus for a phase without an instrument asking. The cause was wider than
    // the one figure: nothing read any of them, because the reader matched table
    // elements and every figure is a div.
    //
    // A flow figure states rules and is a claim source. Figure 5.1 is a system
    // diagram whose boxes are the components, stores and outside sources that
    // section 7 and section 16 already claim by name, so claiming them again
    // would count one claim twice. Its placement is reconciled against those two
    // tables instead, which is a stronger statement than a reason: a box added
    // to the diagram and to no table fails.
    //
    // A drawn figure carries a picture rather than rows of boxes, so it has no
    // box a claim could be read off. What it draws is stated in the prose around
    // it and claimed through the tables and box figures that prose is placed by,
    // and drawing it again would count one claim twice. Each is placed with the
    // reason that says so, and a drawn figure added to the document and to no
    // placement stops the harness like any other.
    static readonly string[] FigureClaimSources =
    [
        "Figure 9.1",
        "Figure 10.1",
        "Figure 12.1",
    ];

    static readonly Dictionary<string, Placement> FiguresPlaced = new(StringComparer.Ordinal)
    {
        ["Figure 5.1"] = new Placement(
            "the system diagram, whose boxes are the components and stores sections 7 and 16 claim name for name and the outside sources they read; asserted against both tables rather than claimed twice",
            Check: "architecture-conformance"),
        ["Figure 8.1"] = new Placement(
            "the builders drawn in the order they run, whose stages figures 9.1 and 10.1 claim box by box and whose row for every member section 14's own steps carry; a picture of claims placed elsewhere and none of its own"),
        ["Figure 10.2"] = new Placement(
            "one band drawn on a price axis with the close inside it and the midpoint the arithmetic is carried at, whose every price is the worked example's and whose every rule section 9 and section 10 state in their own prose; a picture of claims placed elsewhere and none of its own"),
        ["Figure 12.2"] = new Placement(
            "a research pass drawn from the documents it fetched to the record it stores, whose lanes the section's own table claims and whose gate the admissibility rows carry; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.1"] = new Placement(
            "a listing drawn from the night it fires to the figure it contributes, whose scoring rule section 13's guardrails carry row by row; a picture of claims placed elsewhere and none of its own"),
        // 12.8's worked example: three figures the code draws from the fixture and a check holds the document
        // to, and two illustrative ones that state no figure a claim rests on.
        ["Figure 11.1"] = new Placement(
            "one night's funnel drawn from the counts the swing filter stored over the committed fixture, regenerated by the check and held to the document word for word and to the fixture's gate expectation; the funnel's rule is claimed by section 15.10's funnel row",
            Check: "fixture-expectations"),
        ["Figure 11.2"] = new Placement(
            "the member passing the most gates drawn from its stored gate row, readings and closes, regenerated by the check and held to the document and to the fixture's gate expectation; each gate's rule is claimed by section 17's rows",
            Check: "fixture-expectations"),
        ["Figure 11.3"] = new Placement(
            "a replayed session's swing plan drawn resolving on the stored closes, regenerated by the check and held to the document, its outcome walked over the captured bars; the scoring rule is claimed by section 17's swing plan outcome",
            Check: "fixture-expectations"),
        ["Figure 11.4"] = new Placement(
            "the two clocks on one timeline, illustrative and labelled so, whose order section 13.8 states and whose looks section 17 claims; a picture of claims placed elsewhere and none of its own"),
        ["Figure 11.5"] = new Placement(
            "near-miss attribution with invented shares, illustrative and labelled so, whose rule section 15.10's near misses claim; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.2"] = new Placement(
            "the gate a candidate passes drawn end to end, whose steps section 13's subsections state and the register and verdict rows carry; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.3"] = new Placement(
            "the loop's nightly half drawn from the night's lists to the Ledger page's summary, whose steps section 14's list claims and whose stores section 16's rows carry; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.4"] = new Placement(
            "the tester's windows drawn a fold a year, what each learns on and the year it is tested on, whose rule section 13.12 states and section 17's rows claim; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.5"] = new Placement(
            "the loop's monthly half drawn from what the night recorded to a change applied before the next night, whose engines and tester section 13's subsections state and whose stores and the Loop page's regions sections 15 and 16 carry; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.6"] = new Placement(
            "one finished trade's path drawn as the autopsy reads it and under an exit of the menu, illustrative, whose figures section 13.13 states and whose menu section 17's row claims; a picture of claims placed elsewhere and none of its own"),
        ["Figure 13.7"] = new Placement(
            "one month across the three indices, each proposed for, tested and decided apart and a change applied on its own index alone, whose rule section 13.16 states, whose setting and alarm section 17's rows claim and whose presses the Loop page's regions carry; a picture of claims placed elsewhere and none of its own"),
        // 18.5's: a stock's page drawn with its parts numbered in the order it draws them, its figures placeholders, and a key
        // the conformance check holds to name every part the figure draws and the regions section 4 names in its order.
        ["Figure 15.1"] = new Placement(
            "a stock's page drawn with its parts numbered in the order it draws them and every figure a placeholder, whose regions section 4's table and section 15.9's rows state; a picture of claims placed elsewhere and none of its own"),
        // 16.4's: the card drawn with its parts numbered, its figures placeholders, and a key the conformance check
        // holds to name every part the figure draws.
        ["Figure 15.2"] = new Placement(
            "a pick's card drawn with its parts numbered and every figure a placeholder, whose parts section 15.18's paragraphs state and whose values section 17's card rows claim; a picture of claims placed elsewhere and none of its own"),
        // 19.2's: Tonight's top drawn with its parts numbered, its figures placeholders, and a key the conformance check
        // holds to name every part the figure draws.
        ["Figure 15.3"] = new Placement(
            "Tonight's top drawn with its parts numbered and every figure a placeholder, whose parts section 15.3's header paragraph and section 15.7's rows state and whose chart section 15.18's row claims; a picture of claims placed elsewhere and none of its own"),
        // 19.5's: the universe drawn with its parts numbered, its figures placeholders, and a key the conformance check
        // holds to name every part the figure draws.
        ["Figure 15.4"] = new Placement(
            "the universe drawn with its parts numbered and every figure a placeholder, whose parts section 15.8's rows state; a picture of claims placed elsewhere and none of its own"),
        // 19.7's: the Loop page drawn with its parts numbered, its figures placeholders, and a key the conformance check
        // holds to name every part the figure draws.
        ["Figure 15.5"] = new Placement(
            "the Loop page drawn with its parts numbered and every figure a placeholder, whose parts section 15.20's rows state and whose meter section 15.5's row claims; a picture of claims placed elsewhere and none of its own"),
        // 19.8's: paper trading drawn with its parts numbered, its figures placeholders, and a key the conformance check
        // holds to name every part the figure draws.
        ["Figure 15.6"] = new Placement(
            "paper trading drawn with its parts numbered and every figure a placeholder, whose parts section 15.21's rows state; a picture of claims placed elsewhere and none of its own"),
    };

    // The placements' own notes, read by the same guard that reads the scope
    // map's, since a placement says what reaches a whole table on the same terms.
    // see: A verdict note states no count of the row's own parts
    internal static IEnumerable<string> PlacementNotes =>
        Placed.Values.Concat(FiguresPlaced.Values).Select(placement => placement.Reason);

    // Which instrument reaches this claim, and what it would assert. This is a
    // statement about the corpus and not about any run, which is why the
    // reconciliation reads it: whether a declaration is used by a verdict is a
    // question about the map, and it has to answer the same on a run where
    // every check failed as on one where every check passed.
    static Claim Scoped(string table, string subject)
    {
        var scope = Scope.For(table, subject);

        return new Claim(table, subject, scope.Verdict, scope.Note, scope.By);
    }

    // And what that instrument actually did. Section 19.3 gives the three
    // verdicts: PASS is the claim was checked and held, FAIL is checked and did
    // not hold with the diff beside it, UNEXAMINED is not checked and never
    // counts as a pass.
    //
    // Applying this is the whole of the 0.7 repair, and applying it after the
    // reconciliation rather than before is what keeps the two questions apart.
    // Before the repair nothing applied it at all: a PASS asserted that a check
    // declared reach over the subject and never that the check had run, so
    // Verdict.Fail was reachable from nowhere and the "fail 0" line was
    // structural rather than measured.
    //
    // A check the row names beside the verdict's is read the same way once the
    // verdict's own check has held, since the row says that check asserts part of it.
    static Claim WithOutcome(Claim claim, SuiteOutcomes outcomes)
    {
        if (claim.Verdict != Verdict.Pass)
        {
            return claim;
        }

        var result = outcomes.For(claim.By);

        if (result.Run == CheckRun.Passed)
        {
            foreach (var also in claim.Also ?? [])
            {
                var held = outcomes.For(also);

                if (held.Run == CheckRun.Failed)
                {
                    return claim with
                    {
                        Verdict = Verdict.Fail,
                        Note = $"`{also}`, which the row names, ran and did not hold, at {held.Test}: {held.Message}",
                    };
                }

                if (held.Run == CheckRun.DidNotRun)
                {
                    return claim with
                    {
                        Verdict = Verdict.Unexamined,
                        Note = $"`{also}`, which the row names, did not run in the run this report reads",
                    };
                }
            }

            return claim;
        }

        return result.Run switch
        {
            CheckRun.Failed => claim with
            {
                Verdict = Verdict.Fail,
                Note = $"`{claim.By}` ran and did not hold, at {result.Test}: {result.Message}",
            },
            _ => claim with
            {
                Verdict = Verdict.Unexamined,
                Note = $"`{claim.By}` did not run in the run this report reads, so the claim was "
                    + $"not checked. It would otherwise assert that {claim.Note}",
            },
        };
    }

    internal static PhaseReportModel Build(
        IReadOnlyList<ArchitectureTable> tables,
        IReadOnlyList<ArchitectureFigure>? figures = null,
        IReadOnlyList<string>? nightlySteps = null,
        FixtureStatus? fixture = null,
        IReadOnlyList<CheckCoverage>? coverage = null,
        SuiteOutcomes? outcomes = null)
    {
        // Absent means nothing ran, which leaves every claim a check would have
        // reached unexamined and the report not green. The default is the safe
        // direction rather than a convenience.
        outcomes ??= SuiteOutcomes.NothingRan;

        var roster = (coverage ?? []).Select(check => check.Check).ToHashSet(StringComparer.Ordinal);

        var unplaced = tables
            .Where(table => !ClaimSources.Contains(table.Heading, StringComparer.Ordinal)
                && !Placed.ContainsKey(table.Heading))
            .Select(table => table.Heading)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (unplaced.Length > 0)
        {
            throw new InvalidOperationException(
                "These tables are placed neither as claim sources nor as tables that make no " +
                "claims, so nothing would have read them: " + string.Join("; ", unplaced) +
                ". Place each one before the report can be trusted.");
        }

        var missing = ClaimSources
            .Concat(Placed.Keys)
            .Where(heading => !tables.Any(table => table.Heading == heading))
            .ToArray();

        if (missing.Length > 0)
        {
            // The parse guard. A table the harness expected and did not find
            // means the document changed or the parse broke, and reporting the
            // claims it would have carried as zero is the failure to avoid.
            throw new InvalidOperationException(
                "These tables were expected and not found: " + string.Join("; ", missing) +
                ". A missing table is a parse failure, not a table with no claims in it.");
        }

        var claims = new List<Claim>();
        var placed = new List<PlacedTable>();
        var skipped = new List<string>();

        foreach (var table in tables)
        {
            if (!ClaimSources.Contains(table.Heading, StringComparer.Ordinal))
            {
                var placement = Placed[table.Heading];

                placed.Add(new PlacedTable(
                    table.Heading, 0, placement.Reason, placement.Check, placement.Due));

                continue;
            }

            // A row is one claim unless it decomposes. Contradiction F: section
            // 15.5's Level chart names four elements drawn at three different
            // points, and one verdict over the row would hold what exists
            // hostage to what does not until phase 2.
            // A row with one cell is a heading inside the table rather than a
            // claim: section 19.1 groups its rows under Inputs, Expected
            // outputs and Expected rejections, and each of those spans the
            // table. A claim needs a subject and something said about it, so
            // one cell is the test. Counted below, because a filter that
            // quietly took real rows would look exactly like this one.
            var headings = table.Body.Count(row => row.Count == 1);

            if (headings > 0)
            {
                skipped.Add($"{table.Heading}: {headings}");
            }

            // Each claim carries the other checks its row names, a decomposed row's
            // subjects each carrying the row's, so its verdict reads them as well.
            var rows = table.Body
                .Where(row => row.Count > 1 && row[0].Length > 0)
                .SelectMany(row => Scope.SubjectsOf(table.Heading, row[0])
                    .Select(subject => Scoped(table.Heading, subject))
                    .Select(claim => ArchitectureTables.ChecksNamedIn(row, roster).Where(check => check != claim.By).ToArray() is { Length: > 0 } also
                        ? claim with { Also = also }
                        : claim))
                .ToArray();

            claims.AddRange(rows);
            placed.Add(new PlacedTable(table.Heading, rows.Length, "claim source"));
        }

        // The figures, both directions, on the same terms as the tables above.
        // A figure placed as neither stops the harness, and a placement naming a
        // figure the document no longer has stops it too.
        var drawn = figures ?? [];

        var unplacedFigures = drawn
            .Where(figure => !FigureClaimSources.Contains(figure.Id, StringComparer.Ordinal)
                && !FiguresPlaced.ContainsKey(figure.Id))
            .Select(figure => figure.Id)
            .ToArray();

        if (unplacedFigures.Length > 0)
        {
            throw new InvalidOperationException(
                "These figures are placed neither as claim sources nor as figures that make no " +
                "claims, so nothing would have read them: " + string.Join("; ", unplacedFigures) +
                ". Place each one before the report can be trusted.");
        }

        var missingFigures = FigureClaimSources
            .Concat(FiguresPlaced.Keys)
            .Where(id => !drawn.Any(figure => figure.Id == id))
            .ToArray();

        if (missingFigures.Length > 0)
        {
            throw new InvalidOperationException(
                "These figures were expected and not found: " + string.Join("; ", missingFigures) +
                ". A missing figure is a parse failure, not a figure with no claims in it.");
        }

        foreach (var figure in drawn)
        {
            if (!FigureClaimSources.Contains(figure.Id, StringComparer.Ordinal))
            {
                var placement = FiguresPlaced[figure.Id];

                placed.Add(new PlacedTable(figure.Id, 0, placement.Reason, placement.Check, placement.Due));

                continue;
            }

            var boxes = figure.Boxes
                .Select(box => Scoped(figure.Id, box.Name))
                .ToArray();

            claims.AddRange(boxes);
            placed.Add(new PlacedTable(figure.Id, boxes.Length, "claim source, read as a figure"));
        }

        // Section 14 is named as a claim source and carries an ordered list
        // rather than a table, so its steps are read as claims too.
        var steps = (nightlySteps ?? [])
            .Select(step => Scoped(NightlyRunSteps.Heading, step))
            .ToArray();

        if (steps.Length > 0)
        {
            claims.AddRange(steps);
            placed.Add(new PlacedTable(NightlyRunSteps.Heading, steps.Length, "claim source, read as a list"));
        }

        // Both directions, and it stops the harness on either. A placement or a
        // verdict naming an instrument that cannot reach it is what made green
        // mean less than it claimed.
        var reconciled = Reconciliation.Of(
            placed,
            claims,
            CheckReaches.All(),
            CoverageReported.Roster(),
            Corpus.Read("docs/BUILD_PLAN.md"),
            Corpus.Read("docs/PROGRESS.md"));

        // Stated rather than silent. Three headings in one table today; a
        // fourth appearing somewhere else is a table shape nobody looked at.
        if (skipped.Count > 1)
        {
            throw new InvalidOperationException(
                "More than one table carries rows with a single cell, which this reads as headings " +
                "inside a table: " + string.Join("; ", skipped) +
                ". One table doing that is a shape the harness knows; two is a shape nobody has read.");
        }

        // The outcomes are applied here, after the reconciliation has read the
        // claims as the corpus states them. A claim whose check failed or did
        // not run keeps the instrument it names, because which instrument
        // reaches it does not change with the run.
        return new PhaseReportModel(
            placed,
            [.. claims.Select(claim => WithOutcome(claim, outcomes))],
            fixture ?? new FixtureStatus(0, "ABSENT", "not looked for", []),
            coverage ?? [],
            reconciled)
        {
            UnsafeExceptions = [.. Scope.Exceptions().Where(exception => !exception.Later)],
            Suite = outcomes.Run,
            ChecksNotPassing = outcomes.Count(CheckRun.Failed) + outcomes.Count(CheckRun.DidNotRun),
        };
    }
}
