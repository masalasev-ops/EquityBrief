using EquityBrief.Worker.News;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Research;
using EquityBrief.Core.Spending;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Nights;
using EquityBrief.Worker.Bars;
using EquityBrief.Worker.Membership;
using EquityBrief.Worker.Rules;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// nightly-run. The night runs the steps that exist, in the order section 14
// states, and a failure names the step and exits non-zero.
//
// Section 14's list is a claim about the run rather than about a component, and
// it is the ordering that carries it: membership before the backfill, because a
// backfill asks which names are members; the backfill before the fetch, because
// a name with no year is a name the fetch would leave with one session.
//
// Only four of the nine steps exist and the rest are absent rather than
// stubbed, so this asserts the order of what runs rather than the length of the
// list. A step that printed "skipped" would be a step a reader counts as run.
public partial class NightlyRun
{
    // Section 14's step after the indicators, as the document states it, which from 18.3 reads the typical earnings
    // moves and the long views after the chart's averages.
    internal const string ChartAveragesStep =
        "Compute the chart's averages for every name on the stored sessions the indicators leave empty, reading the sessions before its first stored bar from the history pulled before the store's year at the store's scale; then read each name's typical earnings move over every print the store holds and its month-end closes over that history and the stored year at the store's scale, a reader that cannot finish named on its own row while the night goes on; figures the name and chart pages alone draw (see: The chart's averages are read over the sessions before the store's year from the pulled history at the store's scale, by a step whose figures only the name and chart pages draw) (see: A stock's typical earnings move is the median size of its reaction over every print the store holds, read through the history pulled before its year) (see: The long view draws the month-end closes over the pulled history at the bar store's scale with the plan's levels on the same prices); then read every member's chart against what is stored and write what it finds, asking nothing of the network, its row partial where a flag is new since the night before and its failure named while the night goes on (see: The chart check reads every member's chart after the bars land and asks nothing of the network, and lists what it finds the morning it appears).";

    // Section 14's step after the filings refresh, from 18.2, as the document states it.
    internal const string TreasuryStep =
        "Ask the Treasury, and not the provider, for its daily par yields of the session's calendar year, one request whatever the index's size, and keep each session's 10-year to the night's that the store does not hold; a refused or unreadable answer keeps nothing and stops no step, its row saying why (see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row).";

    // Section 14's step after the filings refresh, from 22.9, as the document states it.
    internal const string QualityStep =
        "From 22.9, read Quality at a fair price on each of the three indices over every member holding a bar on the night, on its scorecard as the night's last scoring stored it and its price against its own earnings as the ledger's valuation reading stored it: carry each holding by the night's close, buy each one chosen before at the open of the first session after its choice the store holds, and on the family's first night and the first night it reads in a month sell each holding that no longer qualifies at the night's close and fill the places left down the ranking; a holding whose stock left the index is sold at its last close as a member, and each index's part is one transaction whose failure is named on its row while the step goes on (see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session).";

    // Section 14's step after Quality at a fair price's, from 22.13, as the document states it.
    internal const string ImprovingStep =
        "From 22.13, read the Fundamentals family on each of the three indices over every member holding a bar on the night, on its scorecard as the night's last scoring stored it, and for a member whose newest filing is read for the first time the score its filing before held through the core's one scorecard over the filings as first filed, with its newest results release through the one reader of the release readings: carry each trade by the night's close, buy each one chosen before at the open of the first session after its choice the store holds, sell a trade at the night's close where its score fell under the hold floor or its last session closed and one whose stock left the index at its last close as a member, and store tonight's buys and flags; each index's part is one transaction whose failure is named on its row while the step goes on (see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better); then, from the operator's ruling of 2026-11-15 on the review of PR 699, write a card for each stock Quality at a fair price and the Fundamentals family chose tonight on each index, its stop and its take-profit placed from the close it was chosen at at the exit its book trades, on a row of its own, a failure in an index's part named there while the night goes on (see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at).";

    // Section 14's step after the Fundamentals family's, as the document states it.
    internal const string AccountsStep =
        "Work what each strategy's account bought where the news check held an order back on the morning its strategy bought it, once every strategy has priced and sold its own trades: none, or on the first later morning the order was clear and its price was had, with the stop and the take-profit its strategy places at that price, and its sale as its strategy sells; and beside it each pick its strategy's rule met on a later night while that trade kept the stock off its list, laid as if it had been placed with no news read for it; each is kept a row a change in a table of its own beside the strategies' records, which stay the strategy without the check. It reads the store alone, asks nothing of a network and calls no model, and a failure is named on its row while the night goes on (see: An order buys only on a morning its news and filings and next results were read and nothing stops it) (see: Each strategy runs on paper without the news check beside its account) (see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended).";

    // The rows the 3.1 correction adds: the step, its component's catalogue and matrix rows, its store and the chart's
    // part drawing what it stores.
    internal static string[] ChartAverageRows =>
    [
        CheckReach.Key(NightlyRunSteps.Heading, ChartAveragesStep),
        CheckReach.Key(Scope.CatalogueTable, "Chart averager"),
        CheckReach.Key(Scope.MatrixTable, "Chart averager"),
        CheckReach.Key(Scope.StoresTable, "Chart averages"),
        Reading.ReadSurface.ChartAveragesPart,
    ];

    internal static CheckReach Reach => new(
        "nightly-run",
        ["docs/ARCHITECTURE.html", "fixtures/membership-2026-09-05"],
        [
            // 18.2, the Treasury's 10-year after the filings refresh.
            CheckReach.Key(NightlyRunSteps.Heading, TreasuryStep),

            // 22.9, Quality at a fair price after the filings refresh.
            CheckReach.Key(NightlyRunSteps.Heading, QualityStep),

            // 22.13, the Fundamentals family after Quality at a fair price.
            CheckReach.Key(NightlyRunSteps.Heading, ImprovingStep),

            // Each strategy's account where the news check held an order back.
            CheckReach.Key(NightlyRunSteps.Heading, AccountsStep),

            // 18.3, the page history reader that cannot finish while the night goes on.
            CheckReach.Key(Scope.FailureTable, "The page history reader cannot finish"),

            // 12.3's build of the night from a clean copy of the committed code: the checkout the script refuses.
            CheckReach.Key(Scope.FailureTable, "The night's checkout is off main or holds a commit the remote's main lacks"),

            // 8.6, the rule version scorer's step, and the limits row its
            // stopping behaviour is the whole of: a window measuring a rule
            // that moved is closed by stopping the night rather than by a note.
            CheckReach.Key(NightlyRunSteps.Heading, "Replay tonight's name-nights under every open version of each ladder rule from the stored bars, and store the plan each version produced, flagging as in sample any score for a session on or before the New York date its version's window opened on so it counts toward no record (see: A version's score counts only for a session after the New York date its window opened on). This makes no request: the bars are already stored, so a version costs the ladder arithmetic run again and, for a version of the merge distance, the level arithmetic as well. A live rule whose parameters or code have moved while a window measuring it is open stops the night at this step and names the rule (see: A registration restarts only the registered rule's own record)."),
            CheckReach.Key(Scope.LimitsTable, "Frozen measurement windows, a rule"),

            // 5.5, the forward returns and the news pulse.
            CheckReach.Key(NightlyRunSteps.Heading, "Fill forward returns for past listings that matured today, and recompute the universe base rate, and score every swing filter row on each plan it carries (see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads); and from 19.10 price every stored trade of the lists and books whose next session's bar is stored at that session's open, its fill, where it opened against its plan and its result, benchmark and edge there, a trade listed tonight waiting and one with no next session counted (see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it)."),
            CheckReach.Key(NightlyRunSteps.Heading, "Count today's articles per name from one dated news query, paged until the day is covered and every page counted, fanned out to names in code rather than asked for per name. The page count follows the day's news volume and not the size of the universe (see: News is one dated query, paged to cover the day, and attributed to names locally)."),
            CheckReach.Key(NightlyRunSteps.Heading, "Close the arithmetic and record its counts: names computed, names on the list, reasons fired, stale names, duration."),

            // 12.6's correction, the news labeller the night starts after its own request.
            CheckReach.Key(NightlyRunSteps.Heading, "Start no news labeller, writing the night's row saying the off-peak run labels tonight's list five minutes after each peak window ends, a process of its own that labels the stored admitted articles of the names on the newest night's list, of every name a report is written for and then of every other member holding one it has not labelled, each name's own newest first and every one of them over the thirty days before the night, through the local model one article at a time under a pin of its own, with every call on the labeller's own run and never the night's, bounded by its own time and month limits, the row saying on a night run again for an earlier session that its list is not tonight's (see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own) (see: The news labeller labels the S&P 500's list, every name a report is written for and then every other member holding a story it has not labelled)."),

            // The store's copy, on the operator's ruling of 2026-10-02.
            CheckReach.Key(NightlyRunSteps.Heading, FixtureExpectations.StoreCopyStep),

            // The queued survivors walked after the store copy's row.
            CheckReach.Key(NightlyRunSteps.Heading, FixtureExpectations.SurvivorStep),

            // The background variants waiting for the operator's yes, walked after the survivors' row.
            CheckReach.Key(NightlyRunSteps.Heading, FixtureExpectations.WaitingVariantStep),

            // 24.4, the AI stock picker, the night's last step.
            CheckReach.Key(NightlyRunSteps.Heading, FixtureExpectations.JudgeStep),

            // 5.4, tonight's list.
            CheckReach.Key(NightlyRunSteps.Heading, "Evaluate the list reasons for every name."),

            // 17.3, the setup ledger's step and the index its part failed on.
            CheckReach.Key(NightlyRunSteps.Heading, "Append tonight's setups to the ledger on every index the night read: every member-session a family's loose gates pass, the pullback's, the breakout's, the drift's, from 19.9 the fundamentals-first family's and from 21.4 the two book families', each a member a reshuffle or a filing leaves at the ledger's gate, with the live rule's own pass and the night's pick beside it, a book's pick marked on the night after, from 20.11 on the S&P 400 and 600 the pass of the family's frozen live rule where one stands, read as the night read the register, a drift's reaction set passed on the night its rule buys it, its plan as prices, its readings as they stood and its path still open, and one row a family an index with the members the gates were read over; and close the windows of the setups the night stored before whose paths ended on tonight's close or whose benchmark, the same plan on every member of their session, has every member's path ended, the history's setups left to the build that wrote them, a failure in an index's part named on the step's row while the step goes on (see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood) (see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span) (see: The fundamentals-first family's setups are the pullback's whose revenue and cash clear a grid step past the widest level its search tried) (see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule)."),
            CheckReach.Key(Scope.FailureTable, "An index's setups the ledger could not compute"),

            // 21.4, the history build over a span reaching the night's own rows.
            CheckReach.Key(Scope.FailureTable, "A history build asked for a session the night wrote"),

            // 17.10's monthly run, whose history's tolerance this check holds over a constructed history.
            CheckReach.Key(Scope.LimitsTable, "The monthly run"),

            // 17.3, the filings refresh after the quarters fetch.
            CheckReach.Key(NightlyRunSteps.Heading, NightlyCost.FilingsStep),

            // 5.3, the facts file.
            CheckReach.Key(NightlyRunSteps.Heading, "Write the facts file for every name."),

            // 12.4, the shape proposal.
            CheckReach.Key(NightlyRunSteps.Heading, "Count the ordinary nights stored under the open filter version and, once they reach sixty, propose for each gate the one setting that brings its median count inside its band, writing one proposal for the version and stating the crossed trigger on the night's run log; nothing proposed is applied until the operator's command accepts it."),

            // 12.2, the swing filter.
            CheckReach.Key(NightlyRunSteps.Heading, "Evaluate every member through the swing filter, having first applied each change the operator approved on the Loop page that no apply has answered, an S&P 400 or 600 provisional swing family's written as the setting the family reads from tonight on that index alone, from 19.9 to 21.4 the fundamentals-first family's on any index written so with no registration, from 17.13 an S&P 500 breakout's or drift's written so and registered as the family's live rule, from 21.5 every other family's whose live rule stands registered on its index, a frozen S&P 400 or 600 swing or heavyweights family's and the short-term dip's, Quality at a fair price's and the Fundamentals family's on any index, registered as the family's live rule again at the change, and from 17.14 an S&P 500 pullback's hook change written so with no registration and a shape move opening the swing filter's next version with the swing family registered again under it, the rule a change replaced kept beside it, or in the background where its family holds nine, and retired once the block after the change is reached, every other refused with why, the fundamentals-first family's among them from 21.5, and a failure named on the step's row while the families read the settings as they stood, the step reading the rules standing when the night started with that registration and retirement (see: An approved change is applied by the night's own build on the index it was approved on alone) (see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine) (see: The monthly loop proposes for seven families on every index where their rule stands, and the fundamentals-first family leaves it with the night), and from 27.3h, on the night of 28 December, from 27.3k on the first night after a change replaces a version, and on a later one for a stock with no open by then, having closed before anything reads a list or a trade each one a setting since replaced still held, on a row of its own on the run log (see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced): the market gate on the night's breadth, the trend and strength gate, the pullback, the trigger where it first fired within the arrival window, the trade read from the ladder's first tranche, from the swing trade at the nearest bands and from section 10's plan for it, and the exclusions, storing every answer with the values that decided it and ranking the names passing, which are the pullback family's, the estimates of each member a registered rule reading them passes on everything else asked for once a member before any verdict is written (see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night), from 21.4 each member's business state off the SEC's facts as first filed read once through the ledger's catalogue where a registered rule reads it and handed to that rule's verdict (see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records), from 21.6 the estimate trend of every member of the three indices asked once a night, a page of symbols a request, and kept for the ledger, a failure named on the step's row while the step goes on (see: The night asks every member's estimate trend once a night in requests of a page of symbols), and record the night's session as listed by the swing filter once the rows are stored (see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it); then evaluate every member under each other setup family, on the market check the filter stored, storing every answer with the values that decided it and, from 17.13, keeping and ordering the S&P 500's breakout's and drift's passing members by the hooks an approval stored for the family, with the exit it names beside each pick (see: The market check closes every swing family's list together but the short-term dip's, and the sector heavyweights read none), and from 20.4 handing each drift setup's print its release under every reading version a standing rule names, read through the one reader of the release readings and none under a version whose history read is not complete, so the night reads the local model's stored readings and calls no model (see: The drift's tone variant lists only where its print's release reads better than expected and its outlook was not lowered or withdrawn); then draw the page's list from what each setup family passed, the families in the page's order and each family's names in its own, from 17.14 the pullback's kept and ordered by the hooks an approval stored for it with the exit they name beside each pick (see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources), at most five a family, a stock once and none whose trade from any family of any index is still open, and record the session as one the families drew (see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night) (see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order); then end each registered family rule's earlier trades whose closes reached their stop, their target or their cap, write the benchmark of each whose cap's sessions have passed, and list tonight's for each rule, at most five, none it holds a trade on still open (see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end); then carry each sector heavyweight held to tonight's close, in the page's book and in each registered rule's own, sell one whose stock left the index at its last close as a member and, where the setting reads it, one closing under its 200-day average, and on the first night of a month read each sector's largest companies by their values as they stood, their returns against the sector's and their betas, sell each holding the rule would no longer buy and buy each leader it does not hold, reading no market check and waiting for a night the store holds the closes a rebalance reads, and sell each holding of a retired rule's own book at the close of the session it was retired on (see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need) (see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut); then, from 21.4, read the S&P 500 for the fundamentals-first family only while a page trade of the family's stands open on it, walking that trade to its end, no member answering under the family on any index (see: Business first leaves the night at the one move of the pins, its rows and record kept and its one open trade run out under its own plan); then, from 23.10's second part, ask the provider for the reported quarters of the members due, one request for a member's fundamentals and one for three years of its closes where the answer is stored: every member once at the start, at most 260 a night; a member on the first night after it reports; a member whose new quarter the answer does not yet carry on each of the five nights after and weekly after that; and a member joining the index on its first night; bounded by its own limit and by the day's allowance and never by the night's deadline, on its own row, and asking nothing on a night run again for an earlier session (see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted) (see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest); then read the S&P 400's and 600's provisional rules by the sweep's own code over each index's own members, its swing lists closed together on its own breadth, storing every member's answer, drawing each index's list with none whose trade on any index's list is still open, ending and keeping its trades, and carrying and rebalancing its sector heavyweights, and read each rule registered on an index at its own settings the same way, its list closed on the breadth and at the floor it states, a drift rule naming a reading version handed its setups' releases as the S&P 500's are, a drift rule stating the entry bought on its first close below the close before it within ten sessions of its reaction and one stating the revenue level reading its quarters as first filed before the session before the night, a family's live rule drawing its list in the provisional rule's place and the rule its freeze kept in the background drawing none, each swing rule keeping its own list and trades and each heavyweights rule its own book, a retired rule's open trades walked to their own exits and a retired book's holdings sold at the close of the session it was retired on (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own) (see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose) (see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone) (see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step) (see: A retired rule's open positions are ended on every index, a book's holdings sold at the close of the session it was retired on and a swing rule's trades walked to their own exits); then read the short-term dip over every member of the S&P 500, 400 and 600 holding a bar on the night, by its own functions over their stored bars and at its own market setting, storing every member's answer with the values that decided it, drawing each index's list last among the swing families with none another family listed tonight on that index nor one whose trade from any family of any index is still open, and keeping its trades and walking each to its exit at the next open, or from 27.2b, once the operator has stopped the strategy, doing none of it and ending each trade and order it still holds at the first open after the stop, a failure in an index's part named on its own row while the night goes on (see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on) (see: The short-term dip buys a stock in an uptrend after a sharp drop no report caused and sells the bounce within days) (see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades) (see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close); then write a card for each stock every index's families listed and each stock its books bought, the checklist's lines read from the rows the step stored with the rule's record and the card's values and what could hit the trade, a failure in an index's cards named on its own row while the night goes on (see: A pick's card advises on the trade and removes no pick, and code computes every figure on it); then write every standing rule's night on each index, live or variant, its listed count, its funnel and its empty stretch against its mark, the swing filter variants' own picks walked and kept, and the members forming a breakout under each breakout rule, a failure in an index's part named on the stage's row while the night goes on (see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight) (see: The forming list advises and never lists a stock); then read each live rule's periods that have closed with every unit in them settled against the reference of the newest tester run on its index, writing each once and flagging a rule two counted periods running under its floor, a failure named on the step's row while the night goes on (see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running); then follow each trade the operator took over the stored closes under its rule's own management and write the operator's record, a failure named on the follower's own row (see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then)."),

            // 12.2's correction, the fundamentals item: the readings step; from 23.10's second part the quarters fetch asks
            // inside the swing filter's step and is no step of its own.
            CheckReach.Key(NightlyRunSteps.Heading, ArchitectureConformance.ReadingsStep),

            // 12.1, the swing reader.
            CheckReach.Key(NightlyRunSteps.Heading, "Compute the swing readings for every member and the night's breadth: each return over 63 and over 126 sessions with its place among the members' returns, the highest high of the last 20 sessions and the pullback from it in typical days' moves, the volume while it came down, the tightness of the range, and the share of the members closing above their own 200-day average, a member read over nothing keeping its row with the reason."),

            // 5.2, the move annotator.
            CheckReach.Key(NightlyRunSteps.Heading, "Annotate the largest moves for every name."),

            CheckReach.Key(NightlyRunSteps.Heading, "Load index membership and record any joins and leaves."),
            CheckReach.Key(NightlyRunSteps.Heading, "Backfill one year for any member with no stored history, which on the first run is every name and afterwards is only a new joiner."),
            CheckReach.Key(NightlyRunSteps.Heading, "Fetch the day's bulk bar file, one request, and store the bars for every name that has not left the index by the session, a name announced to join included, first fetching in bulk, one request each, any session the store is missing since the last night that ran (see: A session the night finds missing is fetched in bulk before tonight's) (see: An announced index change takes effect on its effective date, and a joining name is stored from the announcement). Then ask for the index's, the VIX's, the eleven sector funds' and the four index and credit funds' daily series over the days before the session that section 17 states, one request a series, and store each session no night has stored apart from the bars, a fund's held session written again where the answer restates its close, a series the provider does not serve storing nothing and stopping nothing (see: The night asks for the market series' daily closes once a series, and keeps them apart from the members' bars)."),
            CheckReach.Key(NightlyRunSteps.Heading, "Fetch the index's dated events for the horizon, one request, and store what the provider files (see: A calendar event is fetched once for the whole index, and the calendar holds provider events only), and each member's declared ex-dividend dates over the 21 sessions after the night, one request a session (see: The night asks the dividend calendar for each of the next 21 sessions, one request a session)."),
            CheckReach.Key(NightlyRunSteps.Heading, "Compute the indicators for every name."),
            CheckReach.Key(NightlyRunSteps.Heading, ChartAveragesStep),
            CheckReach.Key(NightlyRunSteps.Heading, "Mark the swings for every name."),
            CheckReach.Key(NightlyRunSteps.Heading, "Build the volume profile for every name."),
            CheckReach.Key(NightlyRunSteps.Heading, "Build the levels for every name."),
            CheckReach.Key(NightlyRunSteps.Heading, "Classify the trend state and build the ladder for every name, writing a row whether or not it carries a tranche (see: A ladder row is written for every index member every night) (see: The trend classifier returns its label to the ladder builder)."),
            CheckReach.Key(Scope.LimitsTable, "Per-request timeout and the night's deadline"),

            // 6.8's correction: every connection the worker opens waits for another writer,
            // and a pass stores what it fetched in one write, so a pass beside the night
            // leaves the night's writes a turn.
            CheckReach.Key(Scope.LimitsTable, "Waiting on another writer"),

            // 5.7. The row states a figure the night is bounded by and the
            // deadline follows it by three, which is a relationship between two
            // stated numbers and is assertable here. What the figure should be
            // is a property of the running system and is carried as an
            // operating obligation, read on the operational header.
            CheckReach.Key(Scope.LimitsTable, "Nightly wall clock, at index size"),

            // 11.4 and 13.1, the night's own requests after the queue, and the count of six it asks for.
            CheckReach.Key(NightlyRunSteps.Heading, "Ask for six reports taken in turn across the S&P 500's, 400's and 600's pages, one name at a time in that order and each page's own order across its families, a sector heavyweight on the night it is bought and never on a night it is carried, a page with no name left passing its turn, one request a name marked as asked by the night unless that name has one outstanding or being written and none on a night no page lists a stock, and leave them queued, starting no drain: the off-peak run starts the drain five minutes after each peak window ends, whose passes are its own runs at the off-peak rate with their calls and their requests on their own rows (see: The six reports a night are taken in turn across the three indices, one at a time in the page's order) (see: The night queues its report requests and starts neither the drain nor the labeller, and the off-peak run starts both five minutes after each peak window ends)."),
            CheckReach.Key(Scope.LimitsTable, "Reports the night asks for"),
            CheckReach.Key(Scope.FailureTable, "Bulk price feed unavailable, run log"),
            CheckReach.Key(Scope.FailureTable, "A feed answers with a session other than the one asked for"),
            CheckReach.Key(Scope.FailureTable, "A feed answers with none of the index in it"),
            CheckReach.Key(Scope.FailureTable, "A feed answers with a row the reader cannot read"),
            CheckReach.Key(Scope.FailureTable, "A session the night finds missing"),
            CheckReach.Key(Scope.FailureTable, "A night on a day the exchange did not trade"),
            CheckReach.Key(Scope.FailureTable, "An index change announced before it takes effect"),
            CheckReach.Key(Scope.FailureTable, "A ticker the index feed stops listing"),
            CheckReach.Key(Scope.FailureTable, "The provider serves no year for a name the backfill asks for"),

            // 15.1, the S&P 400's and 600's funds' files.
            .. ThreeIndicesRows,

            // The stale-and-failed region's stopped stage, which only a night
            // can put there, decomposed from the region at the phase 5 sign-off.
            CheckReach.Key("15.10 Run", "Stale and failed, the stage a night stopped on"),
        ])
    {
        // Section 18's two rows on an empty list, whose verdicts are read-surface's: the night asking for
        // no report on such a night and saying why is held here. And section 17's monthly run, whose verdict is
        // fixture-expectations': the rebuild's tolerance worked at both ends over a constructed history is held here.
        Held = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CheckReach.Key(Scope.FailureTable, "The market gate closed on a night")] = nameof(OnANightTheMarketGateClosedTheNightAsksForNoReportAndSaysWhy),
            [CheckReach.Key(Scope.FailureTable, "No name passed the swing filter on a night")] = nameof(AfterTheQueueTheNightAsksForNoReportOnANightNoNamePassedAndItsRowSaysWhy),
            [CheckReach.Key(Scope.LimitsTable, "The monthly run")] = nameof(TheMonthlyRebuildIsWrittenOnlyWhereNoFamilyLosesItsBenchmarksBeyondTheTolerance),
        },
    };

    const string Fixture = "membership-2026-09-05";

    static readonly DateTimeOffset Night = new(2026, 9, 8, 21, 10, 0, TimeSpan.Zero);

    static string FixtureFolder() => Path.Combine(Repository.Root, "fixtures", Fixture);

    internal static async Task<(int Code, string Output, string Error)> NightAsync(
        TemporaryStore store,
        string? fixture = null,
        string? runId = null,
        IBulkPriceFeed? bulk = null,
        TimeSpan? deadline = null,
        IClock? clock = null,
        IDrainLauncher? launcher = null,
        Nightly.Build? build = null,
        bool askForTheFirstName = true)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            fixture ?? FixtureFolder(),
            "GSPC",
            clock ?? FixedClock.At(Night, SessionZones.UnitedStates),
            output,
            error,
            runId,
            bulk,
            deadline,
            launcher: launcher,
            askForTheFirstName: askForTheFirstName,
            build: build);

        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void TheLimitsRowStatesTheFiguresTheCodeUses()
    {
        // The first clause of the Per-request timeout and the night's deadline
        // note. It stood in ProviderRequestTests, where it ran, passed and
        // backed no verdict, because a check's tests are the ones its carrier
        // declares. Moved rather than copied: a limit stated in a document and
        // again in code is two places holding one fact, and the same assertion
        // in two test classes is a third.
        //
        // The row is read rather than repeated, so a figure changed in either
        // place fails here.
        var row = Corpus.Read("docs/ARCHITECTURE.html");
        var at = row.IndexOf("Per-request timeout and the night's deadline", StringComparison.Ordinal);

        Assert.True(at >= 0, "Section 17 no longer carries the timeout and deadline row.");

        var cell = row[at..row.IndexOf("</tr>", at, StringComparison.Ordinal)];
        var policy = RetryPolicy.Standard;

        Assert.Contains($"at most {policy.Attempts} attempts", cell, StringComparison.Ordinal);
        Assert.Contains($"{policy.FirstWait.TotalSeconds:0} seconds and then {policy.FirstWait.TotalSeconds * 2:0}", cell, StringComparison.Ordinal);
        Assert.Contains($"bounded by {policy.Timeout.TotalSeconds:0} seconds", cell, StringComparison.Ordinal);
        Assert.Contains($"each of the night's news query's by {RetryPolicy.News.Timeout.TotalSeconds:0};", cell, StringComparison.Ordinal);
        Assert.Contains($"bounded by {policy.Deadline.TotalMinutes:0} minutes", cell, StringComparison.Ordinal);

        // The news query's policy is the standard one but for its bound, and the night's news feed is built on it
        // where one name's news, asked a month at a time, keeps the standard one.
        Assert.Equal(policy with { Timeout = RetryPolicy.News.Timeout }, RetryPolicy.News);
        Assert.NotEqual(policy.Timeout, RetryPolicy.News.Timeout);

        var credentials = new ProviderCredentials("demo-key-not-a-real-one");

        Assert.Equal(RetryPolicy.News, EodhdNewsFeed.Live("https://eodhd.example/api/", credentials).Policy);
        Assert.Equal(RetryPolicy.News, ((EodhdNewsFeed)NightFeeds.Live("https://eodhd.example/api/", credentials.ApiKey).News).Policy);
        Assert.Equal(policy, EodhdNameNewsFeed.Live("https://eodhd.example/api/", credentials).Policy);

        // The wall clock the deadline is three times, read off its own row, so
        // the limit cannot move in one place alone. Before 5.7 the two numbers
        // sat side by side with a comment saying one was three times the other,
        // and the comment was the only thing that would have noticed.
        var wallClockAt = row.IndexOf("Nightly wall clock, at index size", StringComparison.Ordinal);

        Assert.True(wallClockAt >= 0, "Section 17 no longer carries the wall clock row.");

        // The description cell, not the whole row.
        //
        // Slicing to `</tr>` spans all four cells, and this row states two of
        // the phrases below in its Asserted-by cell as well as in its
        // description: "operational header" and "three times" each appear
        // twice inside it. So the assertions held over the second occurrence
        // and deleting the claim from the cell that carries it left them green,
        // which the phase 5 sign-off found. The claim is what the description
        // cell says, so that is what is read.
        var rowEnd = row.IndexOf("</tr>", wallClockAt, StringComparison.Ordinal);
        var subjectEnd = row.IndexOf("</td>", wallClockAt, StringComparison.Ordinal);
        var descriptionStart = row.IndexOf("<td>", subjectEnd, StringComparison.Ordinal);
        var descriptionEnd = row.IndexOf("</td>", descriptionStart, StringComparison.Ordinal);

        Assert.True(
            descriptionStart >= 0 && descriptionEnd > descriptionStart && descriptionEnd < rowEnd,
            "Section 17's wall clock row has no description cell to read, so the assertions below would " +
            "run over the whole row and pass on a phrase repeated in the Asserted-by cell.");

        var wallClock = row[descriptionStart..descriptionEnd];

        Assert.Contains(
            $"bounded by {RetryPolicy.WallClock.TotalMinutes:0} minutes",
            wallClock,
            StringComparison.Ordinal);

        // The relationship, with the multiple written as the number the row's
        // own prose states rather than as the constant the code derives from.
        // Asserting the derivation against the constant it is derived from is a
        // thing asserted against itself, which cannot fail: `Deadline` is
        // defined as `WallClock * DeadlineMultiple`, so changing the multiple
        // moves both sides together and the document is what notices.
        Assert.Contains("three times", wallClock, StringComparison.Ordinal);
        Assert.Equal(RetryPolicy.WallClock * 3, policy.Deadline);

        // The row says who ruled the figure and from what, the operator's
        // ruling over the last four scheduled nights scaled to the three
        // indices, which is what keeps a ruled limit from being read as a
        // proposed one, and from 15.1 it says the nights over the three indices
        // settle it.
        Assert.Contains("ruled by the operator when the night widened to them, from the last four scheduled nights", wallClock, StringComparison.Ordinal);
        Assert.Contains("the first five nights over the three indices settle the figure", wallClock, StringComparison.Ordinal);
        Assert.DoesNotContain("proposed", wallClock, StringComparison.Ordinal);

        // And the population is the members the membership step loaded rather
        // than a literal, which is the other half of the row's own claim.
        Assert.Contains("rather than as a literal: the night runs over what it loaded", wallClock, StringComparison.Ordinal);
    }

    // Section 17's row on waiting for another writer, read rather than repeated. A connection
    // the worker or the store opens carries the wait wherever the file opening it writes no
    // connection string of its own, and the files that do are the sources a rule's version
    // pins, read from the two pin lists rather than named here.
    // see: A writer waits up to ten minutes for another, and a pass stores what it fetched in one write
    [Fact]
    public async Task EveryConnectionTheWorkerOpensOutsideAPinnedSourceWaitsAsLongAsTheLimitsRowSays()
    {
        var document = Corpus.Read("docs/ARCHITECTURE.html");
        var at = document.IndexOf("<td>Waiting on another writer</td>", StringComparison.Ordinal);

        Assert.True(at >= 0, "Section 17 no longer carries the row on waiting for another writer.");

        var descriptionStart = document.IndexOf("<td>", at + 1, StringComparison.Ordinal);
        var description = document[descriptionStart..document.IndexOf("</td>", descriptionStart, StringComparison.Ordinal)];

        Assert.Contains($"waits up to {StoreConnection.WaitSeconds} seconds", description, StringComparison.Ordinal);

        using (var connection = new SqliteConnection(StoreConnection.For("store.db")))
        {
            Assert.Equal(StoreConnection.WaitSeconds, connection.DefaultTimeout);
        }

        // The wait is the connection's default timeout, which the driver holds a statement to while
        // another writer has the store: one allowed a second is refused on a write held longer, and
        // one the helper opens is still waiting when that write ends, and then writes.
        using (var store = new TemporaryStore().Migrated())
        {
            using var holder = new SqliteConnection(StoreConnection.For(store.DatabaseFile));
            holder.Open();
            Write(holder, "CREATE TABLE waited (n INTEGER);");

            using (var held = holder.BeginTransaction())
            {
                Write(holder, "INSERT INTO waited VALUES (1);", held);

                var brief = StoreConnection.Builder(store.DatabaseFile);
                brief.DefaultTimeout = 1;

                using (var impatient = new SqliteConnection(brief.ConnectionString))
                {
                    impatient.Open();

                    Assert.Contains(
                        "database is locked",
                        Assert.Throws<SqliteException>(() => Write(impatient, "INSERT INTO waited VALUES (2);")).Message,
                        StringComparison.Ordinal);
                }

                var patient = Task.Run(() =>
                {
                    using var waiting = new SqliteConnection(StoreConnection.For(store.DatabaseFile));
                    waiting.Open();
                    Write(waiting, "INSERT INTO waited VALUES (3);");
                });

                await Task.Delay(TimeSpan.FromSeconds(1));

                Assert.False(patient.IsCompleted, "A connection the helper opened did not wait for the write another held.");

                held.Commit();
                await patient;
            }

            using var read = holder.CreateCommand();
            read.CommandText = "SELECT group_concat(n) FROM (SELECT n FROM waited ORDER BY n);";

            Assert.Equal("1,3", read.ExecuteScalar());
        }

        var separator = Path.DirectorySeparatorChar;
        var sources = Repository.SourceFiles()
            .Where(file => file.Contains($"{separator}EquityBrief.Worker{separator}", StringComparison.Ordinal)
                || file.Contains($"{separator}EquityBrief.Data{separator}", StringComparison.Ordinal))
            .ToDictionary(file => file, file => SourceStatements.WithoutComments(File.ReadAllText(file)), StringComparer.Ordinal);
        var opening = sources.Count(source => source.Value.Contains("new SqliteConnection(", StringComparison.Ordinal));

        // Scope, as floors below the counts when this was written: the files the two projects
        // hold, and those among them opening a connection.
        Assert.True(sources.Count >= 40, $"Read {sources.Count} source files in the worker and the store, expected at least 40.");
        Assert.True(opening >= 25, $"Read {opening} files opening a connection, expected at least 25.");

        var pinned = RuleVersionScorer.CodeVersionSources
            .Concat(CandidateEvaluator.EvaluationSources)
            .Select(source => Path.GetFullPath(Path.Combine(Repository.Root, source)))
            .ToHashSet(StringComparer.Ordinal);
        var ownString = sources
            .Where(source => Path.GetFileName(source.Key) != nameof(StoreConnection) + ".cs")
            .Where(source => source.Value.Contains("Data Source=", StringComparison.Ordinal)
                || source.Value.Contains("SqliteConnectionStringBuilder", StringComparison.Ordinal))
            .Select(source => Path.GetFullPath(source.Key))
            .ToArray();

        Assert.Empty(ownString.Where(file => !pinned.Contains(file)).Select(Path.GetFileName));
    }

    // The row's second clause, over a store refusing the fifth document a pass stores. One
    // write keeps none of them, where a write a document would leave the four before it.
    [Fact]
    public async Task APassStoresTheDocumentsItFetchedInOneWriteSoARefusalPartwayKeepsNone()
    {
        using var store = await FixtureReplay.ReplayedForResearchAsync();

        RefuseADocument(store, 5);

        var refused = await Assert.ThrowsAsync<SqliteException>(() => FixtureReplay
            .Researcher(store, FixedClock.At(Night, SessionZones.UnitedStates), search: new FixtureExpectations.NoResults())
            .RunAsync("KEYS", "research-one-write"));

        Assert.Contains(DocumentRefused, refused.Message, StringComparison.Ordinal);
        Assert.Equal(0L, Documents(store));
    }

    // And a theme pass, over the recorded theme's pages.
    [Fact]
    public async Task AThemePassStoresThePagesItFetchedInOneWriteSoARefusalPartwayKeepsNone()
    {
        using var store = new TemporaryStore().Migrated();

        var clock = FixedClock.At(Night, SessionZones.UnitedStates);
        var cap = new SpendCap(new RecordedResearchModelFeed(FixtureFolder(), Providers.ResearchModelFeedTests.Pinned()), SpendCaps.Default, clock, store.DatabaseFile);

        RefuseADocument(store, 3);

        var refused = await Assert.ThrowsAsync<SqliteException>(() => FixtureReplay
            .Themer(store, clock, cap, new ClaimChecker(clock, store.DatabaseFile))
            .RunAsync(FixtureReplay.RecordedTheme, "theme-one-write"));

        Assert.Contains(DocumentRefused, refused.Message, StringComparison.Ordinal);
        Assert.Equal(0L, Documents(store));
    }

    static void Write(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    const string DocumentRefused = "the store refused a document";

    // A store refusing the nth document it is asked to take, counting the ones it holds, which
    // inside a write include the ones that write has taken so far.
    static void RefuseADocument(TemporaryStore store, int nth)
    {
        using var connection = new SqliteConnection(MigrationRunner.ConnectionStringFor(store.DatabaseFile));
        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = FormattableString.Invariant(
            $"CREATE TRIGGER refuse_a_document BEFORE INSERT ON source_document WHEN (SELECT COUNT(*) FROM source_document) >= {nth - 1} BEGIN SELECT RAISE(ABORT, '{DocumentRefused}'); END;");
        command.ExecuteNonQuery();
    }

    static long Documents(TemporaryStore store)
    {
        using var connection = new SqliteConnection(MigrationRunner.ConnectionStringFor(store.DatabaseFile));
        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM source_document;";

        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    // A payload that arrives and is wrong, in the two shapes section 18 now
    // carries. Both are induced against the fixture rather than described.
    //
    // A feed that did not answer and a feed that answered with something else
    // are different behaviours, and only the second can be mistaken for a night
    // that ran. That is the whole reason "unavailable" needed a definition
    // before these rows could be written.
    // see: A feed is unavailable when it does not answer, and wrong when it answers with something else

    [Fact]
    public async Task APayloadForAnotherSessionIsRefusedAndTheStoredBarsAreUnchanged()
    {
        using var store = new TemporaryStore();

        // A clean night first, so there is a stored series for the refusal to
        // leave alone. A test that induced the failure against an empty store
        // would prove that nothing was written where nothing could have been.
        var (clean, _, _) = await NightAsync(store, runId: "night-one");

        Assert.Equal(0, clean);

        var before = Count(store);

        Assert.True(before > 700, $"The store held {before} bars before the refusal, expected a year.");

        // The fixture's file is for 2026-09-08. This night asks for the session
        // after it, which is what a night run a day later against a stale file
        // looks like from here.
        var (code, _, error) = await NightAsync(
            store,
            runId: "night-stale",
            clock: FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        Assert.Equal(1, code);
        Assert.Contains("step 'fetch'", error, StringComparison.Ordinal);
        Assert.Contains("2026-09-08", error, StringComparison.Ordinal);
        Assert.Contains("2026-09-09 was asked for", error, StringComparison.Ordinal);

        // The stored series is exactly as it was. Not shortened, not added to.
        Assert.Equal(before, Count(store));
    }

    [Fact]
    public async Task APayloadHoldingNoneOfTheIndexIsRefusedBeforeAnythingIsStored()
    {
        using var store = new TemporaryStore();

        var (clean, _, _) = await NightAsync(store, runId: "night-one");

        Assert.Equal(0, clean);

        var before = Count(store);

        // A file with rows in it and none of them ours, which is what a night
        // run before the close produced against the live provider: the payload
        // was full of symbols this index does not hold and carried nothing for
        // any of its five hundred members.
        var none = new ShortBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), "AAPL", "MSFT", "KEYS", "NFLX");

        var (code, _, error) = await NightAsync(store, runId: "night-none", bulk: none);

        Assert.Equal(1, code);
        Assert.Contains("step 'fetch'", error, StringComparison.Ordinal);
        Assert.Contains("carries nothing for any of the 4 current member(s)", error, StringComparison.Ordinal);
        Assert.Equal(before, Count(store));
    }

    [Fact]
    public async Task ARowTheReaderCannotReadStopsNoNightAndOneOnAMemberIsNamed()
    {
        // The row section 18 gained at the phase 5 sign-off, over a whole night
        // rather than over the fetcher alone. The fractional volume is the
        // provider's own, copied from its file for 2026-09-08, where six of
        // 50,249 rows carried one and each refused the night for every name.
        // see: A member's day bar the provider sends impossible is skipped and asked of Yahoo with Nasdaq's check once every file is read
        var fixture = File.ReadAllText(Directory.GetFiles(FixtureFolder(), "bulk-*.json").Single());
        const string Fund =
            """{"code":"EWG","exchange_short_name":"US","date":"2026-09-08","open":43.79,"high":43.8401,"low":43.545,"close":43.57,"adjusted_close":43.57,"volume":530131.7}""";

        using (var store = new TemporaryStore())
        {
            var outside = new RecordedBulkPriceFeed(fixture.TrimEnd().TrimEnd(']') + "," + Fund + "]");

            var (code, output, error) = await NightAsync(store, runId: "night-fund", bulk: outside);

            Assert.True(code == 0, error);
            Assert.Contains("1 row(s) outside the index the reader refused", output, StringComparison.Ordinal);
            Assert.Equal(FixtureExpectation.CurrentMembers.Length, Tickers(store, "2026-09-08").Count);
        }

        using (var store = new TemporaryStore())
        {
            var onMember = System.Text.RegularExpressions.Regex.Replace(
                fixture, @"(""code"":\s*""MSFT""[^}]*?""volume"":\s*)(\d+)", "${1}${2}.5");

            Assert.NotEqual(fixture, onMember);

            var (code, output, error) = await NightAsync(store, runId: "night-member", bulk: new RecordedBulkPriceFeed(onMember));

            // The night runs to its end: the fixture's night is handed no second source, so MSFT holds no bar for
            // the session and every other member does, as for a member the file carries nothing for.
            Assert.True(code == 0, error);
            Assert.Contains("1 member row(s) the reader refused, 0 stored from the second sources over 0 request(s)", output, StringComparison.Ordinal);
            Assert.Equal(["AAPL", "KEYS", "NFLX"], Tickers(store, "2026-09-08"));

            // And on the fetch's row, where the operator reads it.
            var fetch = Assert.Single(RunLog(store, "night-member"), row => row.Stage == "fetch");

            Assert.Equal("ok", fetch.Outcome);
            Assert.Contains("\"refused\":[{\"ticker\":\"MSFT\",\"session\":\"2026-09-08\",\"stored\":false,\"why\":\"no second source was handed to this night\",\"reason\":\"MSFT carries a volume of", fetch.Detail, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task APayloadShortOfSomeMembersIsStoredForTheRestAndSaysHowMany()
    {
        // The counter-test, and it is the one the live night wrote. Two of 503
        // current members are absent from an ordinary day's file, so a rule that
        // refused on any absence would refuse every night. The name simply has
        // no bar tonight, which is its own shorter history.
        //
        // What must not happen is silence. The count leaves the stage so a rise
        // from two to two hundred is visible without refusing anything.
        using var store = new TemporaryStore();

        var short1 = new ShortBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), "MSFT", "NFLX");

        var (code, output, error) = await NightAsync(store, runId: "night-short", bulk: short1);

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Contains("2 member(s) the file carried nothing for", output, StringComparison.Ordinal);

        // The two it did carry are stored, and the two it did not are absent
        // rather than invented.
        var stored = Tickers(store, "2026-09-08");

        Assert.Equal(["AAPL", "KEYS"], stored);
    }

    static IReadOnlyList<string> Tickers(TemporaryStore store, string session)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT ticker FROM bar WHERE session_date = '{session}' ORDER BY ticker;";

        var rows = new List<string>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }

    [Fact]
    public async Task AFeedThatDoesNotAnswerKeepsLastNightsBarsAndSaysSoOnTheRunLog()
    {
        // The behaviour half of the decomposed unavailable row. Its banner and
        // tonight's list are phase 5 surfaces and are owed at 5.4; what is owed
        // here is that the store is left as it was and the night says why.
        using var store = new TemporaryStore();

        var (clean, _, _) = await NightAsync(store, runId: "night-one");

        Assert.Equal(0, clean);

        var before = Count(store);

        var (code, _, error) = await NightAsync(store, runId: "night-down", bulk: new FailingBulkFeed());

        Assert.Equal(1, code);
        Assert.Contains("step 'fetch'", error, StringComparison.Ordinal);
        Assert.Contains("did not answer", error, StringComparison.Ordinal);
        Assert.Equal(before, Count(store));

        // And on the run log, which is what the row's own name says and what
        // this test did not assert until the phase 5 sign-off. The step and the
        // reason reached stderr and nowhere else, so a scheduled night, whose
        // stderr goes nowhere, recorded a failure only as the scheduler's exit
        // code: the first one showed eleven clean stages on the run page.
        var logged = RunLog(store, "night-down");

        var stopped = Assert.Single(logged, row => row.Outcome != "ok");

        Assert.Equal("fetch", stopped.Stage);
        Assert.Equal("failed", stopped.Outcome);
        Assert.Contains("did not answer", stopped.Detail, StringComparison.Ordinal);

        // Read back through the surface a person reads, rather than off the
        // column: the run page's stale-and-failed region draws the step.
        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(Night, SessionZones.UnitedStates));
        var stages = EquityBrief.Api.Reading.RunScreen.Stages(
            [.. (await api.RunLogAsync(new DateOnly(2026, 9, 8))).Where(row => row.RunId == "night-down")]);
        var failed = EquityBrief.Api.Reading.RunScreen.Failed(stages);

        Assert.Equal(["fetch"], [.. failed.Select(stage => stage.Stage)]);

        var region = new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], failed, [], []);

        Assert.Contains("data-stage=\"fetch\"", region, StringComparison.Ordinal);
        Assert.Contains("did not answer", region, StringComparison.Ordinal);
        Assert.DoesNotContain("no step of this night failed", region, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRunPageOpensOnANightThatStoppedBeforeItsList()
    {
        // The page a person opens, and not a read with a date in it. Until the
        // phase 5 sign-off the run page opened on the newest night the listings
        // held and kept only that night's rows, so the reviewer stopped a night
        // at the fetch on 2026-09-09 and the default page showed 2026-09-08
        // saying no step of this night failed. The test above reads a stop
        // through `RunLogAsync` with the date supplied, which is how the claim
        // passed while the page missed it.
        using var store = new TemporaryStore();

        var (clean, _, _) = await NightAsync(store, runId: "night-one");

        Assert.Equal(0, clean);

        var wednesday = FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        var (code, _, _) = await NightAsync(store, runId: "night-stopped", bulk: new FailingBulkFeed(), clock: wednesday);

        Assert.Equal(1, code);

        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, wednesday);

        // The listings still end on the night before, which is where the page
        // opened; the run page now opens on the night that ran.
        Assert.Equal(new DateOnly(2026, 9, 8), await api.NewestNightAsync());
        Assert.Equal(new DateOnly(2026, 9, 9), await api.RunNightAsync());

        var stages = EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync((await api.RunNightAsync())!.Value));
        var region = new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], EquityBrief.Api.Reading.RunScreen.Failed(stages), [], []);

        Assert.Contains("data-stage=\"fetch\"", region, StringComparison.Ordinal);
        Assert.DoesNotContain("no step of this night failed", region, StringComparison.Ordinal);

        // The read surface's own row and a night with no session, both later,
        // do not move it: neither is a night that ran.
        using (var connection = new SqliteConnection($"Data Source={store.DatabaseFile}"))
        {
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) VALUES " +
                "('read-later', 'read-api', '2026-09-12T15:00:00Z', '2026-09-12T15:00:00Z', 'started', 0, 0, 0, '0', NULL), " +
                "('night-saturday', 'close', '2026-09-12T23:30:00Z', '2026-09-12T23:30:00Z', 'no session', 0, 0, 0, '0', 'a Saturday');";
            command.ExecuteNonQuery();
        }

        Assert.Equal(new DateOnly(2026, 9, 9), await api.RunNightAsync());

        // And the stop row carries the request the step made before it failed,
        // which it recorded as none until the same correction.
        Assert.Equal(1, Scalar(store, "SELECT network_requests FROM run_log WHERE run_id = 'night-stopped' AND stage = 'fetch';"));
    }

    [Fact]
    public async Task AnAllowanceStopIsDrawnInTheRegionAgainstTheStepItStoppedBefore()
    {
        // The allowance half of the region's claim, asserted where the claim is
        // placed. `nightly-cost` asserts the stop and its row for its own limits
        // row; until the phase 5 sign-off this check's placement said an
        // allowance stop reaches the region and nothing this check runs made
        // one. Found by the phase 5 sign-off reviewer.
        using var store = new TemporaryStore().Migrated();

        var clock = FixedClock.At(Night, SessionZones.UnitedStates);
        var feeds = NightFeeds.FromFixture(FixtureFolder()) with
        {
            Bulk = new AllowanceSpentBulkFeed(ProviderWeights.DailyAllowance / ProviderWeights.BulkEndOfDay),
        };

        var (code, _, _) = await NightAsync(store, feeds, "night-spent", clock);

        Assert.Equal(1, code);

        // Through the page a person opens: the run page's own night, its stages
        // and its region.
        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, clock);
        var night = await api.RunNightAsync();

        Assert.Equal(new DateOnly(2026, 9, 8), night);

        var failed = EquityBrief.Api.Reading.RunScreen.Failed(
            EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync(night!.Value)));
        var stopped = Assert.Single(failed);

        Assert.Equal(Nightly.FirstStep, stopped.Stage);
        Assert.Equal("stopped", stopped.Outcome);

        var region = new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], failed, [], []);

        Assert.Contains("data-outcome=\"stopped\"", region, StringComparison.Ordinal);
        Assert.Contains("weighted call(s)", region, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADeadlinePassedInsideTheActionsStepIsRecordedThereAndMarksNoNameSuspect()
    {
        // The corporate action check caught every exception per name, the
        // night's cancellation included, so a deadline passed during a refetch
        // marked a name suspect, the stage finished, and the stop was recorded
        // under a later step. Found by the phase 5 sign-off reviewer.
        using var store = new TemporaryStore();

        var started = Stopwatch.StartNew();
        var (warm, _, _) = await NightAsync(store, runId: "night-one");

        started.Stop();

        Assert.Equal(0, warm);

        // Measured from the warm night, for the reason the deadline test above
        // gives: an absolute bound is a claim about the machine.
        var deadline = (started.Elapsed * 2) + TimeSpan.FromSeconds(2);

        // The fixture's own day carries no action on a member, so one is added
        // for the first member, which is what makes the step refetch.
        var feeds = NightFeeds.FromFixture(FixtureFolder());
        var slow = new SlowHistoricalFeed();
        var member = FixtureExpectation.CurrentMembers.Order(StringComparer.Ordinal).First();
        var night = feeds with
        {
            Historical = slow,
            Corporate = new OneActionFeed(feeds.Corporate, member),
        };

        var output = new StringWriter();
        var error = new StringWriter();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            night,
            "GSPC",
            FixedClock.At(Night, SessionZones.UnitedStates),
            output,
            error,
            "night-slow-actions",
            deadline);

        // The backfill asked nothing, since every name holds its year, so the
        // one request the slow feed saw is the action step's refetch.
        Assert.True(slow.Requests >= 1, $"The action step never reached the refetch: {output}");

        Assert.Equal(1, code);
        Assert.Contains("step 'actions' passed the night's deadline", error.ToString(), StringComparison.Ordinal);

        var stopped = Assert.Single(RunLog(store, "night-slow-actions"), row => row.Outcome != "ok");

        Assert.Equal("actions", stopped.Stage);
        Assert.Equal("stopped", stopped.Outcome);

        // No name was marked suspect for the night running out of time.
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM series_state WHERE state = 'suspect';"));
    }

    [Fact]
    public async Task ANightRefusedBeforeItsFirstStepSaysSoOnTheRunLog()
    {
        // A missing key or an unresolvable source refused the night on stderr
        // alone, which a scheduled task discards.
        using var store = new TemporaryStore();

        EquityBrief.Data.Migrations.MigrationRunner.Standard().Apply(store.DatabaseFile);

        var error = new StringWriter();
        var location = new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!);

        var code = await Nightly.RefusedAsync(
            location,
            "night-refused",
            FixedClock.At(Night, SessionZones.UnitedStates),
            "no EODHD key is configured, so a live night cannot reach the provider",
            error);

        Assert.Equal(1, code);
        Assert.Contains("no EODHD key", error.ToString(), StringComparison.Ordinal);

        var row = Assert.Single(RunLog(store, "night-refused"));

        Assert.Equal(Nightly.FirstStep, row.Stage);

        // Its own outcome and not "failed", which is 6.0's repair for what the
        // phase 5 sign-off found: a refusal recorded as a failure under the
        // migrate stage reads on the run page as a migration that failed, on an
        // evening whose real fault was a blank key or a fixture folder that does
        // not exist. The stage stays the first step, because a refusal happens
        // before any step and section 14's list is what the stages are read
        // against; the outcome is the column the kind of failure is read off.
        Assert.Equal(NightClose.Refused, row.Outcome);
        Assert.NotEqual(NightClose.Failed, row.Outcome);
        Assert.Contains("refused before the first step: no EODHD key", row.Detail, StringComparison.Ordinal);

        // And a store that does not exist yet is not created by the refusal.
        var elsewhere = Path.Combine(Path.GetDirectoryName(store.DatabaseFile)!, "not-a-store-yet");

        Directory.CreateDirectory(elsewhere);

        var absent = new StoreLocation(elsewhere);

        Assert.Equal(1, await Nightly.RefusedAsync(absent, "night-refused", FixedClock.At(Night, SessionZones.UnitedStates), "no key", new StringWriter()));
        Assert.False(File.Exists(absent.DatabaseFile));
    }

    [Fact]
    public async Task ACaughtUpFileShortOfAMemberSaysWhichOnTheFetchRow()
    {
        // A caught-up file carrying nothing for some members was stored for the
        // members it carried and the shortfall was discarded, where tonight's
        // file reports the same thing by name. Found by the phase 5 sign-off
        // reviewer.
        using var store = new TemporaryStore();

        var (first, _, firstError) = await NightAsync(store, runId: "night-one");

        Assert.True(first == 0, firstError);

        var members = FixtureExpectation.CurrentMembers.Order(StringComparer.Ordinal).ToArray();
        var missing = members[0];
        var thursday = FixedClock.At(new DateTimeOffset(2026, 9, 10, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        var bulk = new HoledBulkFeed(
            new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8)),
            new DateOnly(2026, 9, 9),
            [missing]);

        var (code, output, error) = await NightAsync(store, runId: "night-short-catch-up", bulk: bulk, clock: thursday);

        Assert.True(code == 0, error);
        Assert.Contains("1 member-session(s) a caught-up file carried nothing for", output, StringComparison.Ordinal);

        var detail = FetchDetail(store, "night-short-catch-up");

        Assert.Contains($"\"caughtUpShort\":{{\"2026-09-09\":{{\"count\":1,\"first\":[\"{missing}\"]}}}}", detail, StringComparison.Ordinal);

        // Tonight's file carried every member, which the row says in the same
        // shape rather than by omission; and the counts that went to the night's
        // stdout alone are on the row beside it.
        Assert.Contains("\"unaccounted\":{\"count\":0,\"first\":[]}", detail, StringComparison.Ordinal);
        Assert.Contains("\"notTraded\":", detail, StringComparison.Ordinal);
        Assert.Contains("\"unreadable\":0", detail, StringComparison.Ordinal);

        // The rest were stored for the missed session.
        Assert.Equal(members.Length - 1, Scalar(store, "SELECT COUNT(*) FROM bar WHERE session_date = '2026-09-09';"));
    }

    [Fact]
    public async Task AStopInsideTheFactsStepIsRecordedUnderTheStageThatStoppedAndNotOverTheOneThatRan()
    {
        // The one composite step. The assembler writes its row and the detector
        // writes another, so a failure in the detector must land under
        // "changes" rather than being dropped on the conflict with "facts".
        using var store = new TemporaryStore();

        var (clean, _, _) = await NightAsync(store, runId: "night-one");

        Assert.Equal(0, clean);

        var started = new DateTimeOffset(2026, 9, 8, 21, 20, 0, TimeSpan.Zero);

        await using (var connection = new SqliteConnection($"Data Source={store.DatabaseFile}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
                "VALUES ('night-half', 'facts', '2026-09-08T21:20:00Z', '2026-09-08T21:20:01Z', 'ok', 4, 0, 0, '0', 'written');";
            await command.ExecuteNonQueryAsync();
        }

        var recorded = await EquityBrief.Worker.Nights.NightClose.RecordStopAsync(
            store.DatabaseFile,
            Path.GetDirectoryName(store.DatabaseFile)!,
            "night-half",
            ["facts", "changes"],
            started,
            started.AddSeconds(2),
            EquityBrief.Worker.Nights.NightClose.Failed,
            "step 'facts' failed: the detector refused");

        Assert.Equal("changes", recorded);

        var rows = RunLog(store, "night-half");

        Assert.Contains(rows, row => row is { Stage: "facts", Outcome: "ok" });
        Assert.Contains(rows, row => row is { Stage: "changes", Outcome: "failed" });
    }

    [Fact]
    public async Task AStopRecordedOnTheRunLogCarriesNoAbsolutePath()
    {
        // The recorder applies the scrub, asserted through the row it writes
        // rather than through the helper alone. The helper's own test below
        // stayed green with the scrub removed from the recorder, which is the
        // mutation that found this gap.
        using var store = new TemporaryStore().Migrated();
        var root = Path.GetDirectoryName(store.DatabaseFile)!;
        var at = new DateTimeOffset(2026, 9, 8, 21, 20, 0, TimeSpan.Zero);

        var detail = $"step 'migrate' failed: unable to open '{store.DatabaseFile}'";

        Assert.True(AbsolutePaths.LooksAbsolute(detail), detail);

        await EquityBrief.Worker.Nights.NightClose.RecordStopAsync(
            store.DatabaseFile, root, "night-path", ["migrate"], at, at, EquityBrief.Worker.Nights.NightClose.Failed, detail);

        var stored = Assert.Single(RunLog(store, "night-path")).Detail;

        Assert.False(AbsolutePaths.LooksAbsolute(stored), stored);
        Assert.Contains("unable to open", stored, StringComparison.Ordinal);
    }

    [Fact]
    public void AStopsDetailCarriesNoAbsolutePath()
    {
        // Exception text carries absolute paths mid-string, and a run log row
        // is copied between machines. The data root is named and any other
        // rooted token is replaced, and a date or a ratio inside a token is
        // left alone.
        var root = Path.Combine(Path.GetTempPath(), "equitybrief-probe");
        var message =
            $"could not open '{Path.Combine(root, "equitybrief.db")}', also /var/tmp/x and C:\\Users\\someone\\file.json, " +
            "on 2026/09/08 at a ratio of 3/4";

        var portable = EquityBrief.Worker.Nights.NightClose.Portable(message, root);

        Assert.False(AbsolutePaths.LooksAbsolute(portable), portable);
        Assert.Contains("<data root>", portable, StringComparison.Ordinal);
        Assert.Contains("2026/09/08", portable, StringComparison.Ordinal);
        Assert.Contains("3/4", portable, StringComparison.Ordinal);

        // The matcher's own proof: the input was absolute before.
        Assert.True(AbsolutePaths.LooksAbsolute(message));
    }

    sealed record LoggedStage(string Stage, string Outcome, string Detail);

    static IReadOnlyList<LoggedStage> RunLog(TemporaryStore store, string runId)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT stage, outcome, IFNULL(detail, '') FROM run_log WHERE run_id = $run ORDER BY rowid;";
        command.Parameters.AddWithValue("$run", runId);

        var rows = new List<LoggedStage>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new LoggedStage(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return rows;
    }

    [Fact]
    public async Task NoRunLogValueCarriesAnUnsubstitutedPlaceholder()
    {
        // The general form of a defect four components carried until 5.7. Each
        // wrote its outcome as "ok, {dropped} dropped" with the interpolation
        // prefix missing, so the brace reached the column literally, the run
        // page drew it, and the outcome stopped matching "ok" which is what
        // decides whether a stage is reported as failed.
        //
        // Asserted over the whole replayed chain rather than at the four sites,
        // because the next one will be written somewhere else. A stored value
        // holding a brace around a bare identifier is a format string that was
        // never formatted, and nothing else in this store has a reason to hold
        // one.
        using var store = await FixtureExpectations.WithReturns();

        var placeholder = new Regex(@"\{[A-Za-z_][A-Za-z0-9_]*\}");
        var rows = 0;
        var unsubstituted = new List<string>();

        await using (var connection = new SqliteConnection($"Data Source={store.DatabaseFile}"))
        {
            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT stage, outcome, IFNULL(detail, '') FROM run_log ORDER BY rowid;";

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows++;

                foreach (var value in new[] { reader.GetString(1), reader.GetString(2) })
                {
                    if (placeholder.IsMatch(value))
                    {
                        unsubstituted.Add($"{reader.GetString(0)}: {value}");
                    }
                }
            }
        }

        // The scope carrying the property is the rows read, and it is floored
        // well under what the chain writes so ordinary growth never moves it. A
        // replay that logged nothing would satisfy the assertion below by having
        // nothing to check.
        Assert.True(rows >= 10, $"Read {rows} run log rows, expected at least 10.");

        Assert.DoesNotContain(unsubstituted, _ => true);

        // And the permanent proof that the reading can fail, over constructed
        // input rather than by breaking a component.
        Assert.Matches(placeholder, "ok, {dropped} dropped");
        Assert.DoesNotMatch(placeholder, "ok");
        Assert.DoesNotMatch(placeholder, "503 name(s), 4024 move(s), 0 dropped");
    }

    [Fact]
    public async Task EveryStageThatSucceededSaysOkAndNothingElse()
    {
        // The other half, and the one the run page reads. `RunScreen.Failed`
        // decides what to draw in the stale-and-failed region by comparing the
        // outcome against "ok", so an outcome that carries a count is a stage
        // reported as failed on every night it runs. The vocabulary is closed
        // and this is where that is asserted.
        using var store = await FixtureExpectations.WithReturns();

        var outcomes = new List<(string Stage, string Outcome)>();

        await using (var connection = new SqliteConnection($"Data Source={store.DatabaseFile}"))
        {
            await connection.OpenAsync();

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT stage, outcome FROM run_log ORDER BY rowid;";

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                outcomes.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        Assert.True(outcomes.Count >= 10, $"Read {outcomes.Count} run log rows, expected at least 10.");

        // Every stage of a clean replay succeeded, so every outcome is the one
        // word. A stage that fails writes its own outcome and is not reached
        // here, which is why this is asserted over a chain that ran clean.
        Assert.DoesNotContain(outcomes, row => row.Outcome != "ok");
    }

    [Fact]
    public async Task ANightThatPassesItsDeadlineStopsAndSaysSo()
    {
        // The bound the night has never had. Every feed interface has accepted a
        // cancellation token since 1.1 and nothing supplied one, so a night that
        // hung on a socket hung until somebody looked.
        //
        // Named as a deadline rather than as a step that failed, because a night
        // that ran out of time and a night whose provider refused are different
        // mornings and the operator reads one line to tell them apart.
        using var store = new TemporaryStore();

        // A clean night first, so the deadline below has only the fetch left to
        // spend itself on. Without it the migrate, membership and backfill steps
        // are doing real work and a slow runner reaches the deadline before the
        // fetch.
        //
        // The deadline is measured from that night rather than stated as a
        // figure, and that is the repair this test has now had twice. 2.7 set it
        // at a quarter of a second and a cold runner beat it; the correction
        // raised it to three seconds and called it generous, and a runner that
        // took seven and a half minutes over a suite the other ran in four beat
        // that too. Both were the same shape: a bound written as an absolute
        // number is a bound that assumes a machine speed, and this corpus's own
        // rule is that a test whose answer depends on how fast the machine is
        // has no answer.
        //
        // Measured, it scales. The warm night is every step doing its real work
        // once, so twice that plus a margin is comfortably more than the steps
        // before the fetch will take on the same machine, and it is far less
        // than the five minutes the feed below hangs for. A runner ten times
        // slower produces a warm night ten times longer and a deadline ten
        // times larger, and the arrangement holds.
        var started = Stopwatch.StartNew();
        var (warm, _, _) = await NightAsync(store, runId: "night-one");

        started.Stop();

        Assert.Equal(0, warm);

        var deadline = (started.Elapsed * 2) + TimeSpan.FromSeconds(2);

        var slow = new SlowBulkFeed();

        var (code, _, error) = await NightAsync(
            store,
            runId: "night-slow",
            bulk: slow,
            deadline: deadline);

        // The arrangement, asserted rather than assumed. If the deadline fired
        // before the fetch the feed was never entered, and the assertions below
        // would be about a step this test did not mean to name.
        Assert.True(
            slow.Requests == 1,
            $"the night reached the fetch {slow.Requests} time(s) with a deadline of {deadline}, " +
            $"measured from a warm night of {started.Elapsed}. The deadline fired before the step " +
            "this test is about.");

        Assert.Equal(1, code);
        Assert.Contains("passed the night's deadline", error, StringComparison.Ordinal);
        Assert.Contains("step 'fetch'", error, StringComparison.Ordinal);

        // And the promise section 18 makes about a feed that did not answer.
        Assert.Contains("Last night's bars are kept", error, StringComparison.Ordinal);

        // On the run log as well, as a stop rather than a failure, against the
        // step the deadline caught.
        var stopped = Assert.Single(RunLog(store, "night-slow"), row => row.Outcome != "ok");

        Assert.Equal("fetch", stopped.Stage);
        Assert.Equal("stopped", stopped.Outcome);
        Assert.Contains("passed the night's deadline", stopped.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANightInsideItsDeadlineIsUnaffectedByHavingOne()
    {
        // The counter-test. A deadline that stopped a night that was doing fine
        // would be a worse fault than no deadline at all.
        using var store = new TemporaryStore();

        var (code, output, error) = await NightAsync(store, deadline: TimeSpan.FromMinutes(5));

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Contains("nightly: green", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANightRunsEndToEndOverTheFixture()
    {
        using var store = new TemporaryStore();

        var (code, output, error) = await NightAsync(store);

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Contains("nightly: green over a capture, 0 model calls", output, StringComparison.Ordinal);

        // And the request count says what it is. A recorded feed counts the
        // calls a live one would have made, which is how a replay measures
        // the cost shape, so the line has to say which kind of night this
        // was rather than print "network request(s)" over a capture.
        Assert.Contains("none of them to a network", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheStepsRunInTheOrderSectionFourteenStatesThem()
    {
        // The order is read off the run's own output rather than off the source,
        // because the claim is that the night runs them in order and a list
        // written in the right order can still be iterated in another.
        using var store = new TemporaryStore();

        var (_, output, _) = await NightAsync(store);

        var membership = output.IndexOf("  membership:", StringComparison.Ordinal);
        var backfill = output.IndexOf("  backfill:", StringComparison.Ordinal);
        var fetch = output.IndexOf("  fetch:", StringComparison.Ordinal);
        var actions = output.IndexOf("  actions:", StringComparison.Ordinal);

        Assert.True(membership >= 0 && backfill >= 0 && fetch >= 0, $"A step did not run: {output}");
        Assert.True(membership < backfill, "The backfill ran before membership, so it asked an empty index which names are members.");
        Assert.True(backfill < fetch, "The fetch ran before the backfill, so a new name would hold one session rather than a year.");
        Assert.True(fetch < actions, "The action check ran before the fetch, so it would refetch a year the night was about to add a session to.");

        // And the order the document states is the order asserted, read from
        // section 14 rather than repeated here.
        var steps = NightlyRunSteps.In(File.ReadAllText(Repository.Architecture));

        Assert.True(steps.Count >= 8, $"Read {steps.Count} steps from section 14, expected at least 8.");
        Assert.StartsWith("Load index membership", steps[0], StringComparison.Ordinal);
        Assert.StartsWith("Backfill one year", steps[1], StringComparison.Ordinal);
        Assert.StartsWith("Fetch the day", steps[2], StringComparison.Ordinal);
        Assert.StartsWith("Check splits and dividends", steps[3], StringComparison.Ordinal);
    }

    // The fetch step's second half: the index's and the VIX's series asked for once each after the day's bars, each
    // session to the night stored once under the night's own run, and a series the provider does not serve stopping
    // no step.
    // see: The night asks for the market series' daily closes once a series, and keeps them apart from the members' bars
    [Fact]
    public async Task TheFetchStepAsksForTheIndexAndTheVixOnceEachAfterTheBarsAndASeriesNotServedStopsNoStep()
    {
        // The fixture holds no market series, so both are refused: nothing is stored, the stage's own row after the
        // bars' names both, and the night runs every step after it to its close.
        using var store = new TemporaryStore();

        var (code, output, error) = await NightAsync(store, runId: "night-market");

        Assert.True(code == 0, error);

        var stages = RunLog(store, "night-market");
        var bars = stages.ToList().FindIndex(row => row.Stage == BarFetcher.Stage);
        var market = stages[bars + 2];

        // The late bars' ask between them, the night's file carrying every member the fixture's night asks for here.
        Assert.Equal(LateBarAsker.Stage, stages[bars + 1].Stage);
        Assert.Equal((MarketSeriesFetcher.Stage, "ok"), (market.Stage, market.Outcome));
        Assert.Contains("GSPC: nothing was stored for it, No captured response for the GSPC series.", market.Detail, StringComparison.Ordinal);
        Assert.Contains("VIX: nothing was stored for it, No captured response for the VIX series.", market.Detail, StringComparison.Ordinal);
        Assert.Contains("; market series through 2026-09-08: ", output, StringComparison.Ordinal);
        Assert.Contains(stages, row => row.Stage == NightClose.Stage);
        Assert.Equal(0L, Count(store, "SELECT COUNT(*) FROM market_bar;"));

        // Served both, the night asks each once and stores each session the provider sent to the night.
        static string Sessions(decimal from) =>
            "[" + string.Join(", ", new[] { "2026-09-03", "2026-09-04", "2026-09-08" }.Select((day, at) =>
                FormattableString.Invariant($"{{\"date\": \"{day}\", \"open\": {from + at}, \"high\": {from + at + 1}, \"low\": {from + at - 1}, \"close\": {from + at}, \"adjusted_close\": {from + at}, \"volume\": 0}}"))) + "]";

        using var served = new TemporaryStore();

        var series = new RecordedMarketSeriesFeed(new Dictionary<string, string> { ["GSPC"] = Sessions(6500m), ["VIX"] = Sessions(15m) });
        var (servedCode, _, servedError) = await NightAsync(served, NightFeeds.FromFixture(FixtureFolder()) with { Market = series }, "night-market-served", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(servedCode == 0, servedError);

        // Every series once, the index, the VIX, the eleven sector funds, from 15.1 the four index and credit funds and from
        // 21.13 the market strip's three of the provider, the funds this capture does not serve named and storing nothing.
        Assert.Equal(20, MarketSeriesFetcher.Series.Count);
        Assert.Equal(["SPY", "IJH", "IJR", "HYG", "QQQ", "DIA", "DXY"], MarketSeriesFetcher.Series.TakeLast(7));
        Assert.Equal(MarketSeriesFetcher.Series.Count, series.Requests);
        Assert.Contains("XLK: nothing was stored for it, No captured response for the XLK series.", RunLog(served, "night-market-served").Single(row => row.Stage == MarketSeriesFetcher.Stage).Detail, StringComparison.Ordinal);
        Assert.Equal(6L, Count(served, "SELECT COUNT(*) FROM market_bar WHERE run_id = 'night-market-served';"));
        Assert.Equal(6502L, Count(served, "SELECT CAST(close AS INTEGER) FROM market_bar WHERE series = 'GSPC' AND session_date = '2026-09-08';"));

        // Answered with a page that cannot be read as sessions for the index, the night names it, stores the VIX
        // and still runs every step after the fetch to its close.
        using var unread = new TemporaryStore();

        var page = new RecordedMarketSeriesFeed(new Dictionary<string, string> { ["GSPC"] = "<html><body>Service busy</body></html>", ["VIX"] = Sessions(15m) });
        var (unreadCode, _, unreadError) = await NightAsync(unread, NightFeeds.FromFixture(FixtureFolder()) with { Market = page }, "night-market-unread", FixedClock.At(Night, SessionZones.UnitedStates));
        var unreadStages = RunLog(unread, "night-market-unread");
        var unreadMarket = unreadStages.Single(row => row.Stage == MarketSeriesFetcher.Stage);

        Assert.True(unreadCode == 0, unreadError);
        Assert.Equal("ok", unreadMarket.Outcome);
        Assert.Contains("GSPC: nothing was stored for it, its answer could not be read: ", unreadMarket.Detail, StringComparison.Ordinal);
        Assert.Contains(unreadStages, row => row.Stage == NightClose.Stage);
        Assert.Equal(3L, Count(unread, "SELECT COUNT(*) FROM market_bar WHERE series = 'VIX' AND run_id = 'night-market-unread';"));
        Assert.Equal(0L, Count(unread, "SELECT COUNT(*) FROM market_bar WHERE series = 'GSPC';"));
    }

    static long Count(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task TheNightsRequestRunsAfterTheFilingsRefreshAndNoQueueRuns()
    {
        // Section 14's order at the end of the night, read off the document, and the night
        // running it: the close records the arithmetic's counts, the filings refresh after it, from 22.9
        // Quality at a fair price after the refresh, the Treasury's 10-year after it, the night's own
        // request after that and the labeller's start and the store's copy last, on the night's own output
        // and on the run log's order, with no overnight queue among them; and from 23.10's second part the
        // quarters fetch inside the swing filter's step, before the close.
        // see: The key under each figure is retired with the overnight queue that wrote it, and its stored rows are drawn nowhere
        // see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row
        var steps = NightlyRunSteps.In(File.ReadAllText(Repository.Architecture));

        Assert.StartsWith("Close the arithmetic", steps[^12], StringComparison.Ordinal);
        Assert.StartsWith("Read the archive's daily index", steps[^11], StringComparison.Ordinal);
        Assert.StartsWith("From 22.9, read Quality at a fair price", steps[^10], StringComparison.Ordinal);
        Assert.StartsWith("From 22.13, read the Fundamentals family", steps[^9], StringComparison.Ordinal);
        Assert.StartsWith("Work what each strategy's account bought", steps[^8], StringComparison.Ordinal);
        Assert.StartsWith("Ask the Treasury, and not the provider, for its daily par yields", steps[^7], StringComparison.Ordinal);
        Assert.StartsWith("Ask for six reports taken in turn", steps[^6], StringComparison.Ordinal);
        Assert.StartsWith("Start no news labeller", steps[^5], StringComparison.Ordinal);
        Assert.StartsWith("Start no copy of the store", steps[^4], StringComparison.Ordinal);
        Assert.StartsWith("From 24.27, walk each queued survivor", steps[^3], StringComparison.Ordinal);
        Assert.StartsWith("From the 24.19 correction of 2026-11-27, walk each background variant", steps[^2], StringComparison.Ordinal);
        Assert.StartsWith("From 24.4, the AI stock picker", steps[^1], StringComparison.Ordinal);
        Assert.DoesNotContain(steps, step => step.Contains("overnight queue", StringComparison.OrdinalIgnoreCase));

        using var store = new TemporaryStore();

        var (code, output, error) = await NightAsync(store, runId: "night-with-no-queue");

        Assert.True(code == 0, error);

        var swing = output.IndexOf("  swing-filter:", StringComparison.Ordinal);
        var quarters = output.IndexOf("; quarters: ", StringComparison.Ordinal);
        var close = output.IndexOf("  close:", StringComparison.Ordinal);
        var filings = output.IndexOf("  filings:", StringComparison.Ordinal);
        var quality = output.IndexOf("  quality:", StringComparison.Ordinal);
        var improving = output.IndexOf("  improving:", StringComparison.Ordinal);
        var accounts = output.IndexOf("  account-fill:", StringComparison.Ordinal);
        var treasury = output.IndexOf("  treasury:", StringComparison.Ordinal);

        Assert.True(swing >= 0 && quarters > swing && close > quarters, $"The quarters fetch did not run inside the swing filter's step before the close: {output}");
        Assert.True(filings > close, $"The filings refresh did not run after the close: {output}");
        Assert.True(quality > filings, $"Quality at a fair price was not read after the filings refresh: {output}");
        Assert.True(improving > quality, $"The Fundamentals family was not read after Quality at a fair price: {output}");
        Assert.True(accounts > improving, $"The accounts' own step did not run after the Fundamentals family: {output}");
        Assert.True(treasury > accounts, $"The Treasury's 10-year was not read after the accounts' own step: {output}");
        Assert.True(output.IndexOf("  report:", StringComparison.Ordinal) > treasury, $"The night's request did not run after the Treasury's 10-year: {output}");
        Assert.DoesNotContain("  queue:", output, StringComparison.Ordinal);

        var stages = RunLog(store, "night-with-no-queue").Select(row => row.Stage).ToArray();

        // The filings step writes its refresh's row and then the scorecards' written again, the quality family's row follows them,
        // and the Fundamentals family's follows that; the quarters fetch's row sits in the swing filter's step, after the S&P 500's
        // heavyweights' book and before the S&P 400's and 600's families; the books' cards' row follows the Fundamentals family's,
        // and the accounts' own step's follows theirs.
        Assert.Equal(EquityBrief.Worker.Judge.JudgePicker.NightStage, stages[^1]);
        Assert.Equal(EquityBrief.Worker.Loop.WaitingVariants.Stage, stages[^2]);
        Assert.Equal(EquityBrief.Worker.Loop.SurvivorDesk.Stage, stages[^3]);
        Assert.Equal(EquityBrief.Worker.Backup.StoreBackup.NightStage, stages[^4]);
        Assert.Equal(NewsLabeller.NightStage, stages[^5]);
        Assert.Equal("report", stages[^6]);
        Assert.Equal(EquityBrief.Worker.Treasury.TreasuryReader.Stage, stages[^7]);
        Assert.Equal(EquityBrief.Worker.Fills.AccountFiller.Stage, stages[^8]);
        Assert.Equal(EquityBrief.Worker.Cards.DecisionCards.BookStage, stages[^9]);
        Assert.Equal(EquityBrief.Worker.Improving.ImprovingFamily.Stage, stages[^10]);
        Assert.Equal(EquityBrief.Worker.Quality.QualityFamily.Stage, stages[^11]);
        Assert.Equal(EquityBrief.Worker.Fundamentals.FundamentalScorer.AgainStage, stages[^12]);
        Assert.Equal(EquityBrief.Worker.Ledger.FilingsRefresher.Stage, stages[^13]);
        Assert.Equal(EquityBrief.Worker.Nights.NightClose.Stage, stages[^14]);
        Assert.Equal(
            [EquityBrief.Worker.Families.HeavyweightBook.Stage, EquityBrief.Worker.Quarters.QuarterFetcher.Stage, EquityBrief.Worker.Indices.IndexFamilies.Stage],
            stages.Where(stage => stage is EquityBrief.Worker.Families.HeavyweightBook.Stage or EquityBrief.Worker.Quarters.QuarterFetcher.Stage or EquityBrief.Worker.Indices.IndexFamilies.Stage));
        Assert.DoesNotContain(EquityBrief.Api.Reading.RunScreen.QueueStage, stages);

        // The Treasury's step asked once and kept every session of the year the table publishes to the night's, 172 from
        // 2026-01-02 to 2026-09-08, with no model call.
        Assert.Equal(172, Scalar(store, "SELECT COUNT(*) FROM treasury_yield WHERE session_date <= '2026-09-08';"));
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM treasury_yield WHERE session_date > '2026-09-08';"));
        Assert.Equal(1, Scalar(store, $"SELECT network_requests FROM run_log WHERE run_id = 'night-with-no-queue' AND stage = '{EquityBrief.Worker.Treasury.TreasuryReader.Stage}';"));

        // The quality family's row, the Fundamentals family's and the accounts' own step's record no model call and no request.
        Assert.Equal(0, Scalar(store, $"SELECT model_calls + network_requests FROM run_log WHERE run_id = 'night-with-no-queue' AND stage = '{EquityBrief.Worker.Quality.QualityFamily.Stage}';"));
        Assert.Equal(0, Scalar(store, $"SELECT model_calls + network_requests FROM run_log WHERE run_id = 'night-with-no-queue' AND stage = '{EquityBrief.Worker.Improving.ImprovingFamily.Stage}';"));
        Assert.Equal(0, Scalar(store, $"SELECT model_calls + network_requests FROM run_log WHERE run_id = 'night-with-no-queue' AND stage = '{EquityBrief.Worker.Fills.AccountFiller.Stage}';"));

        // The night's last line states that it called no model, and no row of the night says otherwise.
        Assert.Contains("nightly: green over a capture, 0 model calls, ", output, StringComparison.Ordinal);
        Assert.Equal(0, Scalar(store, "SELECT IFNULL(SUM(model_calls), 0) FROM run_log WHERE run_id = 'night-with-no-queue';"));
    }

    // The frozen windows guardrail over whole recorded nights rather than over the reader
    // alone: a live rule that moved inside an open window stops the night at the version step
    // with nothing scored, and once the windows are closed with their evidence and opened
    // again, the next night scores under the new ones and keeps the closed rows as they were.
    [Fact]
    public async Task AMovedLiveRuleStopsTheNightAtTheVersionStepAndTheNightAfterItsWindowsAreClosedAndOpenedAgainRunsUnderTheNewOnes()
    {
        var before = FixedClock.At(Night.AddHours(-1), SessionZones.UnitedStates);
        var threeDays = new Dictionary<string, double>(StringComparer.Ordinal) { ["nearExitInTypicalDays"] = 3 };

        async Task OpenAsync(TemporaryStore store, string prefix)
        {
            var opener = new EquityBrief.Worker.Rules.RuleVersionScorer(before, store.DatabaseFile);

            Assert.Null(await opener.OpenLiveAsync(EquityBrief.Core.Rules.LadderRules.NearExitSkip, prefix + "-live"));
            Assert.Null(await opener.OpenAsync(EquityBrief.Core.Rules.LadderRules.NearExitSkip, "three typical days", threeDays, prefix + "-version"));
        }

        // The order: after every stage of the arithmetic the step replays, from 23.10's second part the quarters fetch inside
        // the swing filter's step among them, and before the close.
        using (var clean = new TemporaryStore().Migrated())
        {
            await OpenAsync(clean, "clean");

            var (code, _, error) = await NightAsync(clean, runId: "versions-clean");

            Assert.True(code == 0, error);

            var stages = RunLog(clean, "versions-clean").Select(row => row.Stage).ToList();
            var at = stages.IndexOf(EquityBrief.Worker.Rules.RuleVersionScorer.Stage);

            Assert.All(["levels", "ladders", "listings", EquityBrief.Worker.Quarters.QuarterFetcher.Stage, "facts", "forward-returns", "news-pulse"], stage => Assert.InRange(stages.IndexOf(stage), 0, at - 1));
            Assert.True(stages.IndexOf(NightClose.Stage) > at, $"{NightClose.Stage} ran before the version step.");
            Assert.True(Scalar(clean, "SELECT COUNT(*) FROM version_score;") > 0, "The night scored no version, so the order above is of a step that did nothing.");
        }

        // The stop: a live window opened under a build whose code differed.
        using var store = new TemporaryStore().Migrated();

        await OpenAsync(store, "moved");
        store.Execute($"UPDATE rule_version SET parameters_hash = 'ffffffffffff' WHERE version = '{EquityBrief.Core.Rules.RuleVersions.Live}';");

        var windows = await new EquityBrief.Worker.Rules.RuleVersionScorer(before, store.DatabaseFile).VersionsAsync();
        var stopped = await NightAsync(store, runId: "versions-moved");
        var log = RunLog(store, "versions-moved");
        var failed = Assert.Single(log, row => row.Stage == EquityBrief.Worker.Rules.RuleVersionScorer.Stage);

        Assert.Equal(1, stopped.Code);
        Assert.Contains($"step '{EquityBrief.Worker.Rules.RuleVersionScorer.Stage}' failed", stopped.Error, StringComparison.Ordinal);
        Assert.Contains($"'{EquityBrief.Core.Rules.LadderRules.NearExitSkip}'", stopped.Error, StringComparison.Ordinal);
        Assert.Equal(NightClose.Failed, failed.Outcome);
        Assert.Contains($"'{EquityBrief.Core.Rules.LadderRules.NearExitSkip}'", failed.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(log, row => row.Stage == NightClose.Stage);
        Assert.Contains(log, row => row.Stage == EquityBrief.Worker.Quarters.QuarterFetcher.Stage);
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM version_score;"));
        Assert.Equal(windows, await new EquityBrief.Worker.Rules.RuleVersionScorer(before, store.DatabaseFile).VersionsAsync());

        // A change starts new windows: each command through the verb a person runs.
        var changed = new DateTimeOffset(2026, 9, 9, 12, 0, 0, TimeSpan.Zero);
        string[][] commands =
        [
            ["--rule", EquityBrief.Core.Rules.LadderRules.NearExitSkip, "--close", "three typical days", "--evidence", "the rule moved"],
            ["--rule", EquityBrief.Core.Rules.LadderRules.NearExitSkip, "--close", EquityBrief.Core.Rules.RuleVersions.Live, "--evidence", "the code moved to " + EquityBrief.Worker.Rules.RuleVersionScorer.HashesNow()[EquityBrief.Core.Rules.LadderRules.NearExitSkip]],
            ["--rule", EquityBrief.Core.Rules.LadderRules.NearExitSkip, "--live-window"],
            ["--rule", EquityBrief.Core.Rules.LadderRules.NearExitSkip, "--version", "three typical days", "--parameters", "nearExitInTypicalDays=3"],
        ];

        for (var at = 0; at < commands.Length; at++)
        {
            var said = new StringWriter();

            Assert.True(
                await EquityBrief.Worker.Rules.VersionVerb.RunAsync([EquityBrief.Worker.Rules.VersionVerb.Name, .. commands[at]], FixedClock.At(changed.AddMinutes(at), SessionZones.UnitedStates), store.DatabaseFile, new StringWriter(), said) == 0,
                said.ToString());
        }

        var reopened = await NightAsync(store, runId: "versions-reopened");

        Assert.True(reopened.Code == 0, reopened.Error);

        var after = await new EquityBrief.Worker.Rules.RuleVersionScorer(before, store.DatabaseFile).VersionsAsync();

        // The closed rows keep what they were opened with, and the new windows are the open ones.
        Assert.All(windows, window =>
        {
            var kept = Assert.Single(after, row => row.Version == window.Version && row.OpenedAt == window.OpenedAt);

            Assert.Equal((window.Parameters, window.ParametersHash), (kept.Parameters, kept.ParametersHash));
            Assert.NotNull(kept.ClosedAt);
        });
        Assert.Equal(2, after.Count(row => row.ClosedAt is null && row.OpenedAt >= changed));
        Assert.Equal(["2026-09-09T12:03:00Z|in_sample"], [.. Strings(store, "SELECT DISTINCT opened_at || '|' || sample FROM version_score;")]);
    }

    static IReadOnlyList<string> Strings(TemporaryStore store, string sql)
    {
        using var connection = store.Open();
        using var command = connection.CreateCommand();

        command.CommandText = sql;

        var read = new List<string>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            read.Add(reader.GetString(0));
        }

        return read;
    }

    // A night's step is named by what it does everywhere but section 14's own note and the
    // night's own list, and both of those are held to section 14's order: a number goes stale
    // the night a step is inserted before it, and a name does not.
    [Fact]
    public void NoDocumentFixtureScriptOrSourceNamesANightStepByItsNumberOutsideSectionFourteenAndTheNightsOwnList()
    {
        var architecture = File.ReadAllText(Repository.Architecture);
        var steps = NightlyRunSteps.In(architecture);
        // From 23.10's second part the quarters fetch is no step of its own, asking inside the swing filter's step, so the
        // filings refresh follows the close.
        var close = steps.ToList().FindIndex(step => step.StartsWith("Close the arithmetic", StringComparison.Ordinal)) + 1;
        var filings = steps.ToList().FindIndex(step => step.StartsWith("Read the archive's daily index", StringComparison.Ordinal)) + 1;
        var quality = steps.ToList().FindIndex(step => step.StartsWith("From 22.9, read Quality at a fair price", StringComparison.Ordinal)) + 1;
        var improving = steps.ToList().FindIndex(step => step.StartsWith("From 22.13, read the Fundamentals family", StringComparison.Ordinal)) + 1;
        var accounts = steps.ToList().FindIndex(step => step.StartsWith("Work what each strategy's account bought", StringComparison.Ordinal)) + 1;
        var treasury = steps.ToList().FindIndex(step => step.StartsWith("Ask the Treasury", StringComparison.Ordinal)) + 1;

        Assert.Equal(steps.Count - 6, treasury);
        Assert.Equal((close + 1, close + 2, close + 3, close + 4, close + 5), (filings, quality, improving, accounts, treasury));
        Assert.DoesNotContain(steps, step => step.StartsWith("Ask the provider for the reported quarters", StringComparison.Ordinal));
        Assert.StartsWith("Ask for six reports taken in turn", steps[^6], StringComparison.Ordinal);
        Assert.StartsWith("Start no news labeller", steps[^5], StringComparison.Ordinal);
        Assert.StartsWith("Start no copy of the store", steps[^4], StringComparison.Ordinal);
        Assert.StartsWith("From 24.27, walk each queued survivor", steps[^3], StringComparison.Ordinal);
        Assert.StartsWith("From the 24.19 correction of 2026-11-27, walk each background variant", steps[^2], StringComparison.Ordinal);
        Assert.StartsWith("From 24.4, the AI stock picker", steps[^1], StringComparison.Ordinal);

        // Section 14's note, the section with its list removed.
        var from = architecture.IndexOf("<h2>14.", StringComparison.Ordinal);
        var section = architecture[from..architecture.IndexOf("<h2>15.", from, StringComparison.Ordinal)];

        Assert.Empty(NoteFaults(section, close, filings, treasury));

        // The night's own list: its steps in section 14's number, each comment naming a step
        // by its number sitting on that step.
        var night = File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Nightly.cs"));
        var held = HeldStepComments(night, steps.Count);

        Assert.True(held.Count >= 8, $"Read {held.Count} step comment(s) in the night's list, expected at least 8.");
        Assert.DoesNotContain(held, comment => comment.Fault is not null);

        // Everywhere else, none.
        var root = Repository.Root;
        var separator = Path.DirectorySeparatorChar;
        var read = new List<(string File, string Text)>
        {
            ("docs/ARCHITECTURE.html", architecture.Replace(section, string.Empty, StringComparison.Ordinal)),
            ("docs/BUILD_PLAN.md", Corpus.Read("docs/BUILD_PLAN.md")),
            ("docs/SCHEMA.md", Corpus.Read("docs/SCHEMA.md")),
            ("docs/RUNBOOK.md", Corpus.Read("docs/RUNBOOK.md")),
            ("CLAUDE.md", Corpus.Read("CLAUDE.md")),
        };

        read.AddRange(Directory.EnumerateFiles(Path.Combine(root, ".claude", "rules"), "*.md").Select(path => (Path.GetRelativePath(root, path), File.ReadAllText(path))));
        // The fixture files this repository writes, and not the provider's captured responses.
        read.AddRange(Directory.EnumerateFiles(Path.Combine(root, "fixtures"), "*.json", SearchOption.AllDirectories)
            .Where(path => path.Contains($"{separator}expectations{separator}", StringComparison.Ordinal) || Path.GetFileName(path).StartsWith("manifest", StringComparison.Ordinal))
            .Select(path => (Path.GetRelativePath(root, path), File.ReadAllText(path))));
        read.AddRange(Directory.EnumerateFiles(Path.Combine(root, "tools"), "*", SearchOption.AllDirectories).Select(path => (Path.GetRelativePath(root, path), File.ReadAllText(path))));
        read.AddRange(Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{separator}bin{separator}", StringComparison.Ordinal) && !path.Contains($"{separator}obj{separator}", StringComparison.Ordinal))
            .Select(path => (Path.GetRelativePath(root, path), Path.GetFileName(path) == "Nightly.cs" ? Regex.Replace(File.ReadAllText(path), HeldComment, string.Empty) : File.ReadAllText(path))));

        Assert.True(read.Count >= 100, $"Read {read.Count} file(s) for a step named by number, expected at least 100.");
        Assert.Empty(read.SelectMany(file => StepsByNumber(file.Text).Select(found => $"{file.File}: {found}")));

        // The records are left out by name, and leaving them out removes something.
        Assert.NotEmpty(StepsByNumber(Corpus.Read("docs/DECISIONS.md")));

        // The readers, over constructed text written without the pattern in this source.
        Assert.Equal([$"the queue at step {17}"], StepsByNumber($"the queue at step {17}.\nno step here."));
        Assert.Empty(NoteFaults($"<p>The arithmetic, being steps {1} to {17}. Step {18} is carved out of the second, and step {19} out of the first.</p>", 17, 18, 19));
        Assert.NotEmpty(NoteFaults($"<p>The arithmetic, being steps {1} to {17}. Step {18} is carved out of the second, and step {19} out of the first.</p>", 16, 18, 19));
        Assert.NotEmpty(NoteFaults($"<p>The arithmetic, being steps {1} to {17}, and step {19} carved out.</p>", 17, 18, 19));
        Assert.NotEmpty(NoteFaults($"<p>The arithmetic, being steps {1} to {17}.</p>", 17, 18, 19));

        var list = $"Step[] steps =\n[\n new(FirstStep, () => 0),\n // Section 14's step {2}, the second.\n new(\"membership\", () => 0),\n new(\"backfill\", () => 0),\n];";

        Assert.Single(HeldStepComments(list, 2), comment => comment.Fault is not null);
        Assert.DoesNotContain(HeldStepComments(list.Replace($"step {2}", $"step {1}", StringComparison.Ordinal), 2), comment => comment.Fault is not null);
    }

    const string HeldComment = @"// Section 14's step \d+";

    static IReadOnlyList<string> StepsByNumber(string text) =>
        [.. Regex.Matches(text, @"(?i)[^\n]{0,40}\bsteps? \d+\b").Select(match => match.Value.Trim())];

    // What section 14's note says of its steps against the list: the arithmetic ends at the close, and the steps after it
    // the note names one at a time, in order, from 23.10's second part the filings refresh and the Treasury's yields, each
    // carved out of the night's rules by name, the quarters fetch named inside the swing filter's step and by no number.
    static IReadOnlyList<string> NoteFaults(string section, int close, params int[] carvedSteps)
    {
        var note = Regex.Replace(section, "<ol>.*?</ol>", string.Empty, RegexOptions.Singleline);
        var ranges = Regex.Matches(note, @"steps [1] to (\d+)").ToArray();
        var single = Regex.Matches(note, @"(?i)\bstep (\d+)").Select(one => one.Groups[1].Value).ToArray();
        var faults = new List<string>();

        if (ranges.Length != 1 || ranges[0].Groups[1].Value != close.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            faults.Add($"the note names the arithmetic as {string.Join(", ", ranges.Select(one => one.Value))} where the close is step {close}");
        }

        string[] carved = [.. carvedSteps.Select(step => step.ToString(System.Globalization.CultureInfo.InvariantCulture))];

        if (!single.SequenceEqual(carved, StringComparer.Ordinal))
        {
            faults.Add($"the note names step(s) {string.Join(", ", single)} where the steps carved out after the arithmetic are {string.Join(", ", carved)}");
        }

        return faults;
    }

    // Each comment in the night's list naming a step by its number, with a fault where the
    // number is not the ordinal of the step it sits on, or where the list does not hold as
    // many steps as section 14.
    static IReadOnlyList<(string Comment, string? Fault)> HeldStepComments(string night, int count)
    {
        var from = night.IndexOf("Step[] steps =", StringComparison.Ordinal);
        var list = night[from..(from + Regex.Match(night[from..], @"\n\s*\];").Index)];
        var names = Regex.Matches(list, "new\\(\"([a-z-]+)\"").ToArray();
        var held = new List<(string, string?)>();

        foreach (Match comment in Regex.Matches(list, HeldComment))
        {
            var next = names.FirstOrDefault(name => name.Index > comment.Index);
            var ordinal = next is null ? 0 : Array.IndexOf(names, next) + 1;
            var said = int.Parse(comment.Value[(comment.Value.LastIndexOf(' ') + 1)..], System.Globalization.CultureInfo.InvariantCulture);

            held.Add((comment.Value, said == ordinal ? null : $"'{comment.Value}' sits on step {ordinal}, {next?.Groups[1].Value ?? "none"}"));
        }

        if (names.Length != count)
        {
            held.Add(("the list", $"the night's list holds {names.Length} step(s) and section 14 {count}"));
        }

        return held;
    }

    [Fact]
    public async Task EachStepDoesWhatSectionFourteenSaysItDoes()
    {
        // The order alone would pass over three steps that ran and did nothing.
        using var store = new TemporaryStore();

        var (_, first, _) = await NightAsync(store, runId: "night-one");

        // Derived from the captured files and the night's own window rather
        // than written down. The window is the session the night runs on less a
        // year, so a figure written here would be a figure about the day this
        // test was written and would move with the fixture.
        var populations = Fixtures.Populations(FixtureFolder());
        var current = populations.Constituents - populations.Departed.Count;
        var opens = ((IClock)FixedClock.At(Night, SessionZones.UnitedStates)).SessionDateAt(Night).AddYears(-1);

        var backfilled = Directory
            .GetFiles(FixtureFolder(), "bars-*.json")
            .Sum(file => SessionsFrom(file, opens));

        Assert.Contains($"membership: {populations.Constituents} rows written", first, StringComparison.Ordinal);
        Assert.Contains($"backfill: {backfilled} rows written over {current} request(s)", first, StringComparison.Ordinal);
        Assert.Contains($"fetch: {current} rows written for {current} member(s)", first, StringComparison.Ordinal);
        Assert.Contains("1 request(s)", first, StringComparison.Ordinal);

        // Every listing is new and none has a session after it, so each of its three
        // horizons is written and none has matured, and so are both horizons of every
        // swing filter row carrying a plan of its own.
        var listings = Scalar(store, "SELECT COUNT(*) FROM listing;");
        var plans = Scalar(store, "SELECT COUNT(*) FROM gate_result WHERE swing_stop IS NOT NULL AND swing_target IS NOT NULL;");
        var rows = (3 * listings) + (2 * plans);

        Assert.Contains(
            $"forward-returns: {rows} row(s) written over {listings} listing(s) and {plans} swing plan(s), 0 kept as decided, 0 newly matured, {rows} not yet matured, 0 swing plan(s) not scorable from the night's close",
            first,
            StringComparison.Ordinal);

        // Stated, because the two derivations above would agree at zero.
        Assert.Equal(FixtureExpectation.Constituents, populations.Constituents);
        Assert.Equal(FixtureExpectation.CurrentMembers.Length, current);
        Assert.True(backfilled > 700, $"The backfill wrote {backfilled} rows, expected more than 700.");

        // A second night over the same store backfills nothing, which is what
        // the step says of itself: afterwards it is only a new joiner.
        var (code, second, _) = await NightAsync(store, runId: "night-two");

        Assert.Equal(0, code);
        Assert.Contains("backfill: 0 rows written over 0 request(s)", second, StringComparison.Ordinal);
        Assert.Contains("fetch: 0 rows written", second, StringComparison.Ordinal);

        // The same session again: nothing has matured, so a row still not yet matured
        // is not written a second time.
        Assert.Contains(
            $"forward-returns: 0 row(s) written over {listings} listing(s) and {plans} swing plan(s), 0 kept as decided, 0 newly matured, {rows} not yet matured, 0 swing plan(s) not scorable from the night's close",
            second,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondConsecutiveSessionCompletesEveryStepAndListsEveryMember()
    {
        // The night after the first one, which no test ran until the phase 5
        // sign-off and which the first scheduled night showed cannot finish.
        //
        // Every night the suite ran was either a store's first night or a
        // re-run of the same session, and both hide the one thing a second
        // evening has: last night's facts file sitting beside tonight's bars.
        // The shortlist builder compared the two and refused, because section
        // 14 writes the listings before the facts, so on 2026-09-10 the live
        // night stopped at the listings step having written eleven clean stages and
        // nothing at all about the twelfth.
        using var store = new TemporaryStore();

        var (first, _, firstError) = await NightAsync(store, runId: "night-one");

        Assert.True(first == 0, "The first night did not run clean: " + firstError);

        // The fixture's own day served again as the next session's, so the
        // second night has a file for the session it asks for. The prices are
        // the same and that does not matter here: what this asserts is that the
        // night reaches its last step and lists every member, not what fired.
        var nextSession = FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var bulk = new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8));

        var (second, output, error) = await NightAsync(store, runId: "night-two", bulk: bulk, clock: nextSession);

        Assert.True(second == 0, $"The second consecutive night exited {second}. Error: {error}");
        Assert.Equal(string.Empty, error);
        Assert.Contains("  close:", output, StringComparison.Ordinal);

        // The hard rule, over both nights and not only the one a replay holds:
        // a listings row for every member every night, whether or not a reason
        // fired.
        var current = FixtureExpectation.CurrentMembers.Length;

        Assert.Equal(current, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-08';"));
        Assert.Equal(current, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-09';"));

        // And the stages after the listings ran for the new session rather than
        // being skipped, which is what a night that stopped at the listings step leaves
        // missing.
        Assert.Equal(current, Scalar(store, "SELECT COUNT(*) FROM facts WHERE session_date = '2026-09-09';"));
        Assert.Equal(1, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE run_id = 'night-two' AND stage = 'close';"));
    }

    [Fact]
    public async Task ANightAfterOneThatDidNotRunFetchesTheMissedSessionFirst()
    {
        // The hole every name shares, which the observed calendar cannot see.
        // The store ends on 2026-09-08; this night is 2026-09-10, so 2026-09-09
        // is a session the exchange traded and no night stored.
        using var store = new TemporaryStore();

        var (first, _, firstError) = await NightAsync(store, runId: "night-one");

        Assert.True(first == 0, firstError);

        var thursday = FixedClock.At(new DateTimeOffset(2026, 9, 10, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var bulk = new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8));

        var (code, output, error) = await NightAsync(store, runId: "night-after-a-miss", bulk: bulk, clock: thursday);

        Assert.True(code == 0, error);
        Assert.Contains("1 missed session(s) caught up", output, StringComparison.Ordinal);

        // Every member holds both sessions, the missed one and tonight's.
        var current = FixtureExpectation.CurrentMembers.Length;

        Assert.Equal(current, Scalar(store, "SELECT COUNT(*) FROM bar WHERE session_date = '2026-09-09';"));
        Assert.Equal(current, Scalar(store, "SELECT COUNT(*) FROM bar WHERE session_date = '2026-09-10';"));

        // One request more than an ordinary night, and the run log says which
        // session it was for.
        Assert.Equal(2, Scalar(store, "SELECT network_requests FROM run_log WHERE run_id = 'night-after-a-miss' AND stage = 'fetch';"));
        Assert.Contains("\"caughtUp\":[\"2026-09-09\"]", FetchDetail(store, "night-after-a-miss"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClosureBetweenTwoNightsCostsNoRequest()
    {
        // The fixture's own night: the store ends on Friday 2026-09-04 and the
        // night is Tuesday 2026-09-08, with Labor Day between them. A table
        // missing the closure would ask the provider for it and refuse.
        using var store = new TemporaryStore();

        var (code, output, error) = await NightAsync(store, runId: "night-over-a-closure");

        Assert.True(code == 0, error);
        Assert.Contains("0 missed session(s) caught up", output, StringComparison.Ordinal);
        Assert.Equal(1, Scalar(store, "SELECT network_requests FROM run_log WHERE run_id = 'night-over-a-closure' AND stage = 'fetch';"));
        Assert.Contains("\"caughtUp\":[]", FetchDetail(store, "night-over-a-closure"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMissedSessionThatCannotBeFetchedStopsTheNightByName()
    {
        using var store = new TemporaryStore();

        var (first, _, firstError) = await NightAsync(store, runId: "night-one");

        Assert.True(first == 0, firstError);

        var before = Count(store);
        var thursday = FixedClock.At(new DateTimeOffset(2026, 9, 10, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        // The missed day's file holds none of the index, which is what a closure
        // the table does not know about would look like.
        var bulk = new HoledBulkFeed(
            new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8)),
            new DateOnly(2026, 9, 9),
            FixtureExpectation.CurrentMembers);

        var (code, _, error) = await NightAsync(store, runId: "night-unfillable", bulk: bulk, clock: thursday);

        Assert.Equal(1, code);
        Assert.Contains("step 'fetch'", error, StringComparison.Ordinal);
        Assert.Contains("missing session 2026-09-09", error, StringComparison.Ordinal);
        Assert.Contains("the closure table is missing it", error, StringComparison.Ordinal);

        // Nothing stored: not the missed day, and not tonight's either, since a
        // night storing past a hole would move it rather than fill it.
        Assert.Equal(before, Count(store));

        var stopped = Assert.Single(RunLog(store, "night-unfillable"), row => row.Outcome != "ok");

        Assert.Equal("fetch", stopped.Stage);
        Assert.Contains("2026-09-09", stopped.Detail, StringComparison.Ordinal);
    }

    // A night over feeds the caller assembled, so a test can read what every
    // feed was asked for afterwards rather than trusting the stage's own line.
    internal static async Task<(int Code, string Output, string Error)> NightAsync(
        TemporaryStore store,
        NightFeeds feeds,
        string runId,
        IClock clock)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            feeds,
            "GSPC",
            clock,
            output,
            error,
            runId);

        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task AnAnnouncedChangeTakesEffectOnItsDateAndAJoinerIsStoredFromTheAnnouncement()
    {
        // The rebalance of 2026-09-21, in the fixture's own week. The membership
        // feed carries it on 2026-09-08, effective 2026-09-09: one member
        // leaving and one joining. Until the phase 5 sign-off every stage read
        // the leaver as gone and the joiner as in from the night the feed
        // carried the change, so the leaver lost its bars and its row for the
        // days it was still in the index and the joiner was listed early.
        using var store = new TemporaryStore();

        var members = FixtureExpectation.CurrentMembers.Order(StringComparer.Ordinal).ToArray();
        var leaver = members[0];
        var joiner = members[1];
        var effective = new DateOnly(2026, 9, 9);

        NightFeeds Feeds(IBulkPriceFeed? bulk = null)
        {
            var feeds = NightFeeds.FromFixture(FixtureFolder());

            return feeds with
            {
                Membership = new RebalancedMembershipFeed(feeds.Membership, leaver, joiner, effective),
                Bulk = bulk ?? feeds.Bulk,
            };
        }

        var (first, _, firstError) = await NightAsync(store, Feeds(), "night-announced", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(first == 0, firstError);

        // Before the effective date. The leaver is still in: backfilled,
        // stored, laddered and listed. The joiner is stored, from its backfill
        // and from tonight's file, so it joins with its year whole, and is
        // neither laddered nor listed.
        Assert.True(Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{leaver}';") > 200, $"{leaver} was not backfilled.");
        Assert.True(Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{joiner}';") > 200, $"{joiner} was not backfilled.");
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{leaver}' AND session_date = '2026-09-08';"));
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM ladder WHERE ticker = '{leaver}';"));
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{joiner}';"));
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM ladder WHERE ticker = '{joiner}';"));

        // The list is the index on the session and not the membership table:
        // every member but the one not yet joined.
        Assert.Equal(members.Length - 1, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-08';"));

        // On the effective date each goes the other way.
        var bulk = new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8));
        var nextSession = FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        var (second, _, secondError) = await NightAsync(store, Feeds(bulk), "night-effective", nextSession);

        Assert.True(second == 0, secondError);
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{leaver}' AND session_date = '2026-09-09';"));
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{joiner}' AND session_date = '2026-09-09';"));
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{leaver}' AND session_date = '2026-09-09';"));
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{joiner}' AND session_date = '2026-09-09';"));
        Assert.Equal(members.Length - 1, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-09';"));
    }

    [Fact]
    public async Task ATickerTheFeedStopsListingLeavesTheIndexOnTheNightItGoesUnlisted()
    {
        // A renamed ticker is one the feed stops listing with no leave date, and a
        // re-dated span is one it lists under another join date. The night that
        // finds a span it does not list closes it on that night's session, and a
        // second run of the night whose feed lists it again reopens it.
        using var store = new TemporaryStore();

        var members = FixtureExpectation.CurrentMembers.Order(StringComparer.Ordinal).ToArray();
        var renamed = members[0];
        var redated = members[1];
        var feeds = NightFeeds.FromFixture(FixtureFolder());

        var (first, _, firstError) = await NightAsync(store, feeds, "night-listed", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(first == 0, firstError);

        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES " +
            $"('GSPC', '{redated}', '2001-01-02', NULL, '2026-09-01T23:30:00Z'), " +
            "('GSPC', 'ZZZZ', '2026-09-21', NULL, '2026-09-01T23:30:00Z');");

        var wednesday = FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var bulk = new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8));

        var unlisted = feeds with
        {
            Membership = new RebalancedMembershipFeed(feeds.Membership, renamed, null, null, drop: true),
            Bulk = bulk,
        };

        var (second, _, secondError) = await NightAsync(store, unlisted, "night-unlisted", wednesday);

        Assert.True(second == 0, secondError);

        Assert.Equal(
            [renamed, redated, "ZZZZ"],
            Texts(store, "SELECT ticker FROM membership WHERE \"left\" = '2026-09-09' ORDER BY ticker;"));
        Assert.Equal(["2001-01-02"], Texts(store, $"SELECT joined FROM membership WHERE ticker = '{redated}' AND \"left\" = '2026-09-09';"));
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM membership WHERE ticker = '{redated}' AND \"left\" IS NULL;"));

        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{renamed}' AND session_date = '2026-09-08';"));
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{renamed}' AND session_date = '2026-09-09';"));
        Assert.Equal(members.Length - 1, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-09';"));

        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, wednesday);
        var night = new DateOnly(2026, 9, 9);

        Assert.Equal(members[1..], (await api.UniverseAsync("GSPC", night)).Select(row => row.Ticker));

        var stages = EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync(night));
        var line = stages.Single(stage => stage.Stage == MembershipLoader.Stage);

        Assert.Equal("ok", line.Outcome);
        Assert.Equal(
            $"2 ticker(s) the feed no longer lists, each left the index on 2026-09-09: {renamed}, ZZZZ; " +
            $"1 span(s) the feed lists under another join date, each closed on 2026-09-09: {redated} joined 2001-01-02",
            line.Detail);
        Assert.Contains(line.Detail, new EquityBrief.Web.Marks.MarkRenderer().OperationalHeader(night, stages), StringComparison.Ordinal);

        var (third, _, thirdError) = await NightAsync(store, feeds with { Bulk = bulk }, "night-listed-again", wednesday);

        Assert.True(third == 0, thirdError);
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM membership WHERE ticker = '{renamed}' AND \"left\" IS NULL;"));
        Assert.Equal(["ZZZZ"], Texts(store, "SELECT ticker FROM membership WHERE ticker = 'ZZZZ' AND \"left\" = '2026-09-09';"));
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM listing WHERE ticker = '{renamed}' AND session_date = '2026-09-09';"));
        Assert.Equal(members.Length, Scalar(store, "SELECT COUNT(*) FROM listing WHERE session_date = '2026-09-09';"));
    }

    [Theory]
    [InlineData(MembershipLoader.MostUnlistedInANight, false)]
    [InlineData(MembershipLoader.MostUnlistedInANight + 1, true)]
    public async Task AFeedThatStopsListingMoreTickersThanANightClosesClosesNoneAndSaysSo(int unlisted, bool held)
    {
        using var store = new TemporaryStore().Migrated();

        var feed = RecordedIndexMembershipFeed.FromFile(Path.Combine(FixtureFolder(), "index-constituents.json"));

        await new MembershipLoader(feed, FixedClock.At(Night, SessionZones.UnitedStates), store.DatabaseFile).LoadAsync("GSPC", "night-listed");

        var tickers = Enumerable.Range(0, unlisted).Select(index => $"Z{index:D3}").ToArray();

        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES " +
            string.Join(", ", tickers.Select(ticker => $"('GSPC', '{ticker}', '2020-01-02', NULL, '2026-09-01T23:30:00Z')")) + ";");

        var wednesday = FixedClock.At(new DateTimeOffset(2026, 9, 9, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new MembershipLoader(feed, wednesday, store.DatabaseFile).LoadAsync("GSPC", "night-unlisted");

        Assert.Equal(held ? unlisted : 0, Scalar(store, "SELECT COUNT(*) FROM membership WHERE ticker LIKE 'Z%' AND \"left\" IS NULL;"));
        Assert.Equal(held ? 0 : unlisted, Scalar(store, "SELECT COUNT(*) FROM membership WHERE ticker LIKE 'Z%' AND \"left\" = '2026-09-09';"));

        // The spans the feed wrote and the ones the night closed.
        Assert.Equal(
            FixtureExpectation.Constituents + (held ? 0 : unlisted),
            Scalar(store, "SELECT rows_written FROM run_log WHERE run_id = 'night-unlisted';"));

        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, wednesday);
        var failed = EquityBrief.Api.Reading.RunScreen.Failed(
            EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync(new DateOnly(2026, 9, 9))));
        var region = new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], failed, [], []);

        if (held)
        {
            var stage = Assert.Single(failed);

            Assert.Equal((MembershipLoader.Stage, MembershipLoader.Held), (stage.Stage, stage.Outcome));
            Assert.Contains(
                $"{unlisted} ticker(s) the feed no longer lists, more than the {MembershipLoader.MostUnlistedInANight} a night closes, " +
                $"so none was closed: {string.Join(", ", tickers)}",
                region,
                StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(failed);
            Assert.Contains("no step of this night failed", region, StringComparison.Ordinal);
        }

        // The figure the failure table states, read off its own cell.
        var document = Corpus.Read("docs/ARCHITECTURE.html");
        var at = document.IndexOf("<td>A ticker the index feed stops listing</td>", StringComparison.Ordinal);

        Assert.True(at >= 0, "Section 18 no longer carries the row for a ticker the feed stops listing.");

        var does = document[at..document.IndexOf("</tr>", at, StringComparison.Ordinal)].Split("</td>")[1];

        Assert.Contains($"more than {MembershipLoader.MostUnlistedInANight} tickers in one night", does, StringComparison.Ordinal);
    }

    // A night whose feed answers not found for a stock announced to join on a later day, a spin-off that has not traded yet, runs to
    // its end on its first try: the stock has no prices and is named to be asked for again the next night, and every other member
    // has the prices it holds on a night without that one.
    // see: A name the provider answers not found for is a name with no prices, and it never stops a night
    [Fact]
    public async Task ANightWhoseFeedAnswersNotFoundForAStockThatHasNotTradedYetFinishesAndAsksForItAgain()
    {
        var feeds = NightFeeds.FromFixture(FixtureFolder());

        using var without = new TemporaryStore();
        using var store = new TemporaryStore();

        var (plain, _, plainError) = await NightAsync(without, feeds, "night-one", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(plain == 0, plainError);

        feeds = NightFeeds.FromFixture(FixtureFolder());

        var joined = feeds with
        {
            Membership = new AddedMembershipFeed(feeds.Membership, "ZZZZ", new DateOnly(2026, 9, 14)),
            Historical = new NotFoundHistoricalFeed(feeds.Historical, "ZZZZ"),
        };
        var (code, _, error) = await NightAsync(store, joined, "night-one", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(code == 0, error);
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{Backfill.Stage}' AND outcome = '{Backfill.Partial}';"));
        Assert.Contains(
            "{\"ticker\":\"ZZZZ\",\"nights\":1,\"last\":\"2026-09-08\",\"next\":null}",
            Texts(store, $"SELECT detail FROM run_log WHERE stage = '{Backfill.Stage}';").Single(),
            StringComparison.Ordinal);

        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM bar WHERE ticker = 'ZZZZ';"));

        var bars = Scalar(without, "SELECT COUNT(*) FROM bar;");

        Assert.True(bars > 0);
        Assert.Equal(bars, Scalar(store, "SELECT COUNT(*) FROM bar;"));
    }

    [Fact]
    public async Task AMemberTheProviderServesNoYearIsAskedOnTheRefetchScheduleAndItsPageAndTheRunPageSaySo()
    {
        // A member the membership feed lists and no price file serves, as a joiner listed under
        // a ticker the price file does not use. The night that first asks for it and each
        // backfill after name it until a year arrives, and it is asked for on each of the
        // nights after the first and then weekly.
        using var store = new TemporaryStore();

        var feeds = NightFeeds.FromFixture(FixtureFolder());
        var history = new NoYearHistoricalFeed(feeds.Historical, "ZZZZ");
        var joined = feeds with
        {
            Membership = new AddedMembershipFeed(feeds.Membership, "ZZZZ", new DateOnly(2020, 1, 2)),
            Historical = history,
        };

        var (first, _, firstError) = await NightAsync(store, joined, "night-one", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(first == 0, firstError);
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM bar WHERE ticker = 'ZZZZ';"));

        // The first night run again for its own session is the same night: it asks as that
        // night did and the name has still been asked for on one night.
        var again = await new Backfill(history, FixedClock.At(Night, SessionZones.UnitedStates), store.DatabaseFile)
            .RunAsync("GSPC", "night-one-again");

        Assert.Equal(1, again.Requests);
        Assert.Contains(
            "{\"ticker\":\"ZZZZ\",\"nights\":1,\"last\":\"2026-09-08\",\"next\":null}",
            Texts(store, $"SELECT detail FROM run_log WHERE run_id = 'night-one-again' AND stage = '{Backfill.Stage}';").Single(),
            StringComparison.Ordinal);

        var requests = new List<int>();

        // The sixth night asked and the weekly one, with the row each writes.
        var repeatedRows = new Dictionary<int, string>
        {
            [5] = "{\"ticker\":\"ZZZZ\",\"nights\":6,\"last\":\"2026-09-13\",\"next\":\"2026-09-20\"}",
            [12] = "{\"ticker\":\"ZZZZ\",\"nights\":7,\"last\":\"2026-09-20\",\"next\":\"2026-09-27\"}",
        };

        for (var day = 1; day <= 14; day++)
        {
            var clock = FixedClock.At(Night.AddDays(day), SessionZones.UnitedStates);
            var outcome = await new Backfill(history, clock, store.DatabaseFile).RunAsync("GSPC", $"night-{day:D2}");

            requests.Add(outcome.Requests);

            // The last of the nightly asks and the weekly one, each run again for its own
            // session: the night's own session is not one it was asked on before, so it asks
            // as that night did, and the row it writes is that night's.
            if (repeatedRows.TryGetValue(day, out var row))
            {
                var repeated = await new Backfill(history, clock, store.DatabaseFile).RunAsync("GSPC", $"night-{day:D2}-again");

                Assert.True(repeated.Requests == 1, $"night-{day:D2} run again asked for ZZZZ {repeated.Requests} time(s).");

                foreach (var runId in new[] { $"night-{day:D2}", $"night-{day:D2}-again" })
                {
                    Assert.Contains(
                        row,
                        Texts(store, $"SELECT detail FROM run_log WHERE run_id = '{runId}' AND stage = '{Backfill.Stage}';").Single(),
                        StringComparison.Ordinal);
                }
            }
        }

        // The five nights after the first, none until the seventh day after the session last
        // asked for, and that one.
        Assert.Equal([1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0], requests);
        Assert.Equal(18, Scalar(store, $"SELECT COUNT(*) FROM run_log WHERE stage = '{Backfill.Stage}' AND outcome = '{Backfill.Partial}';"));

        Assert.Contains(
            "{\"ticker\":\"ZZZZ\",\"nights\":5,\"last\":\"2026-09-12\",\"next\":null}",
            Texts(store, $"SELECT detail FROM run_log WHERE run_id = 'night-04' AND stage = '{Backfill.Stage}';").Single(),
            StringComparison.Ordinal);
        Assert.Contains(
            "{\"ticker\":\"ZZZZ\",\"nights\":6,\"last\":\"2026-09-13\",\"next\":\"2026-09-20\"}",
            Texts(store, $"SELECT detail FROM run_log WHERE run_id = 'night-05' AND stage = '{Backfill.Stage}';").Single(),
            StringComparison.Ordinal);

        var api = new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, FixedClock.At(Night.AddDays(14), SessionZones.UnitedStates));
        var failed = EquityBrief.Api.Reading.RunScreen.Failed(
            EquityBrief.Api.Reading.RunScreen.Stages(await api.RunLogAsync(new DateOnly(2026, 9, 22))));
        var stage = Assert.Single(failed);

        Assert.Equal((Backfill.Stage, Backfill.Partial), (stage.Stage, stage.Outcome));
        Assert.Contains("{\"ticker\":\"ZZZZ\",\"nights\":7,\"last\":\"2026-09-20\",\"next\":\"2026-09-27\"}", stage.Detail, StringComparison.Ordinal);
        Assert.Contains("data-stage=\"backfill\"", new EquityBrief.Web.Marks.MarkRenderer().StaleAndFailed([], failed, [], []), StringComparison.Ordinal);

        Assert.Equal(Backfill.Stage, EquityBrief.Api.Reading.ReadApi.BackfillStage);

        using var host = new Reading.ReadSurface.Host(store.Root);
        using var client = host.CreateClient();

        Assert.Contains(
            "No year of prices came back for ZZZZ: the provider was asked for one on 7 nights, the last for the session of " +
            "2026-09-20, and it is asked again on the first night on or after 2026-09-27.",
            await client.GetStringAsync("/screens/name/ZZZZ"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJoinerBackfilledThroughTonightDoesNotHideAMissedSession()
    {
        // The store ends on 2026-09-08 and the night is 2026-09-10, so
        // 2026-09-09 is missed. A name joins tonight and its backfill is served
        // through tonight, as the live endpoint serves it. Read over every bar,
        // the newest stored session before tonight was the joiner's 2026-09-09,
        // so the fetch saw nothing missing and every other name was left short
        // the session, which a reviewer reproduced at the phase 5 sign-off.
        using var store = new TemporaryStore();

        var members = FixtureExpectation.CurrentMembers.Order(StringComparer.Ordinal).ToArray();
        var joiner = members[^1];

        var firstFeeds = NightFeeds.FromFixture(FixtureFolder());
        var withoutJoiner = firstFeeds with { Membership = new RebalancedMembershipFeed(firstFeeds.Membership, joiner, null, null, drop: true) };

        var (first, _, firstError) = await NightAsync(store, withoutJoiner, "night-before-the-join", FixedClock.At(Night, SessionZones.UnitedStates));

        Assert.True(first == 0, firstError);
        Assert.Equal(0, Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{joiner}';"));

        var feeds = NightFeeds.FromFixture(FixtureFolder());
        var tonight = feeds with
        {
            Historical = new ThroughTonightHistoricalFeed(feeds.Historical),
            Bulk = new NextSessionBulkFeed(RecordedBulkPriceFeed.FromFolder(FixtureFolder()), new DateOnly(2026, 9, 8)),
        };

        var (code, output, error) = await NightAsync(
            store,
            tonight,
            "night-of-the-join",
            FixedClock.At(new DateTimeOffset(2026, 9, 10, 21, 10, 0, TimeSpan.Zero), SessionZones.UnitedStates));

        Assert.True(code == 0, error);

        // The joiner's backfill did reach tonight, so the case is the one it
        // names rather than a backfill that happened to stop early.
        Assert.Equal(1, Scalar(store, $"SELECT COUNT(*) FROM bar WHERE ticker = '{joiner}' AND session_date = '2026-09-09' AND source = 'historical';"));

        // And every member holds the missed session, fetched in bulk.
        Assert.Contains("1 missed session(s) caught up", output, StringComparison.Ordinal);
        Assert.Equal(members.Length, Scalar(store, "SELECT COUNT(*) FROM bar WHERE session_date = '2026-09-09';"));
        Assert.Equal(members.Length, Scalar(store, "SELECT COUNT(*) FROM bar WHERE session_date = '2026-09-10';"));
    }

    [Fact]
    public void EveryMembershipReadIsOneOfTheTwoFormsOverTheSession()
    {
        // The behaviour above is asserted through the fetch, the backfill, the
        // list and the ladder. Seven sites read the index and the calendar, the
        // news pulse, the close and the read surface are not in that night's
        // assertions, so this holds every one of them to one of the two forms,
        // with the set that stores stated rather than counted: `left IS NULL` on
        // its own is the form that listed a name before it joined, and it
        // passes nothing a reader would notice.
        //
        // Comments are stripped first, because the sites that were corrected
        // say what they read before, and a sentence naming a pattern is not a
        // use of it.
        //
        // A third form reads a span of sessions rather than one: a name the index held on any session of
        // it leaves after the span's first and joins by its last. The history pull alone reads it.
        var leftIsNull = new Regex(@"(?:\w\.)?""*left""*\s+IS\s+NULL", RegexOptions.IgnoreCase);
        var notLeft = new Regex(@"^\s+OR\s+(?:\w\.)?""*left""*\s*>\s*\$(session|on|from)\b", RegexOptions.IgnoreCase);
        var joinedBy = new Regex(@"\(\s*(?:\w\.)?joined\s+IS\s+NULL\s+OR\s+(?:\w\.)?joined\s*<=\s*\$session\s*\)", RegexOptions.IgnoreCase);
        var joinedThrough = new Regex(@"\(\s*(?:\w\.)?joined\s+IS\s+NULL\s+OR\s+(?:\w\.)?joined\s*<=\s*\$through\s*\)", RegexOptions.IgnoreCase);

        var stored = new List<string>();
        var member = new List<string>();
        var spanned = new List<string>();
        var bare = new List<string>();

        foreach (var file in Directory.GetFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(Repository.Root, file).Replace('\\', '/');

            if (relative.StartsWith("src/EquityBrief.Tests/", StringComparison.Ordinal)
                || relative.Contains("/Migrations/", StringComparison.Ordinal)
                || relative.Contains("/obj/", StringComparison.Ordinal)
                || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            var code = string.Join('\n', File.ReadAllLines(file)
                .Select(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) ? string.Empty : line));

            foreach (Match site in leftIsNull.Matches(code))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var after = code[(site.Index + site.Length)..];

                var leaving = notLeft.Match(after);

                if (!leaving.Success)
                {
                    bare.Add(name);

                    continue;
                }

                // The statement the site sits in, read back to its opening
                // quote, is what says whether the join date is asked too.
                var opening = code.LastIndexOf("@\"", site.Index, StringComparison.Ordinal);
                var statement = code[opening..(site.Index + site.Length)];

                if (leaving.Groups[1].Value.Equals("from", StringComparison.OrdinalIgnoreCase))
                {
                    (joinedThrough.IsMatch(statement) ? spanned : bare).Add(name);

                    continue;
                }

                (joinedBy.IsMatch(statement) ? member : stored).Add(name);
            }
        }

        Assert.True(bare.Count == 0, "A membership read takes `left IS NULL` alone, which reads an announced change as effective: " + string.Join(", ", bare));

        // The stages that store bars and their adjustment, and the loader's own
        // past-date query, which asks its join date with `joined <= $on`
        // rather than admitting an unknown one and is the one form here that
        // answers about a date other than tonight.
        // The action check reads the form three times: for the names it checks,
        // from the phase 5 sign-off for the suspect names it retries, and from
        // 15.1's correction for the members it asks for on their return. The
        // loader reads it for the spans it closes when the feed stops listing them. From 21.6 the short interest reader
        // reads it for the stocks it asks FINRA about at a settlement, every stock held on or after it, and from the 23.10
        // correction of 2026-11-17 the names refresh for the stocks it keeps a name for, every stock held that day. The one
        // list of the members' names, by which a story is told to be one company's or another's, holds a stock announced to join.
        Assert.Equal(
            ["Backfill", "BarFetcher", "CorporateActionChecker", "CorporateActionChecker", "CorporateActionChecker", "CorporateActionChecker", "LateBarReadings", "MemberCompanies", "MembershipLoader", "MembershipLoader", "NamesRefresh", "ShortInterestReader"],
            stored.Order(StringComparer.Ordinal));

        // Every other read asks the join date as well. Stated as a set, and a
        // site added under either form moves one of the two. The universe reads
        // it twice: for its rows and for the one span a ticker is drawn from. The
        // readings and the quarters step each read the night's members once, and
        // from 13.9 the family recorder reads them for each registered rule's list,
        // and from 14.3 the heavyweight book for its rebalance and its holdings.
        // From 15.1 the loader reads the night's own index's members on the session,
        // which a fund's file listing the same name does not make a member of its
        // index, and the close reads each index's members to count them; and from
        // 15.1's second half the index families read the S&P 400's and 600's
        // members on the session to read their provisional rules, and the read
        // surface reads each index's members on the night twice: to count them
        // beside the Universe selector, and to draw an index's members; and
        // from 15.2's second half the member reader reads the three indices'
        // members on the session to read each of them; and from 16.1 the decision
        // cards read each index's members on the session to rank its sectors; and
        // from 16.3 the taken trades' follower asks whether a stock is a member of
        // any index on the night, which ends a trade whose stock has left them all;
        // and from 18.1 the read surface reads the index that held a name on the
        // page's night, which its masthead names; and from 18.2 the dividend keeper
        // reads an index's members on today's session, whose dividends its history
        // run asks for; and from 19.3 the read surface reads an index's members on
        // the night with their sectors, over which a heavyweights card reads a
        // sector's members' mean tonight; and the SEC tickers step reads the three
        // indices' members on its session, the members it counts unmatched among;
        // and from 20.2 the release fetch reads the three indices' members on its
        // slot's session, whose filers' results releases it asks for; and from 20.3
        // the local run's samples count each index's members on the day before the
        // samples' day, which share a sample among the indices; and from 22.1 the
        // short-term dip reads each index's members on the session with its own
        // loader, and from 22.8 the fundamental scorer every member it scores, and
        // from 22.9 Quality at a fair price each index's members on the session, and
        // from 22.13 the Fundamentals family each index's members on the session; and from 21.6 the trends fetcher the
        // three indices' members on the night it asks their trends, and the ratings refresh those on the newest stored
        // session it asks Yahoo about; and from the 18.4 correction of 2026-11-01 the news labeller the three indices'
        // members on the night holding a story it has not labelled; and from 23.9 the History page's labels row each index's
        // members on the newest session; and from 23.10's second part the rule cards each index's members on the sessions
        // after a planned pick, whose bars benchmark it; and the long members' check each index's members on the newest
        // stored session, whose long history it holds to their newest bar; and the fill step each index's members on the
        // night a short-term dip was listed, which its comparison buys; and the read before the open the three indices' members on
        // its day, whose company reports tell a buyout; and the months' winners each index's members on a month's first session, among
        // which the ten are told, and the page of them the members on its day, whose companies it names and links to; and the news
        // study the name a stock was held under on a day, for a trade's buy and for a month long past.
        Assert.Equal(
            ["AccountWinners", "CalendarFetcher", "ChartChecker", "DecisionCards", "DipComparisons", "DipFamily", "DividendKeeper", "EntryReader", "FamilyRecorder", "FilingsRefresher", "FundamentalReader", "FundamentalScorer", "HeavyweightBook", "ImprovingFamily", "IndexFamilies", "LadderBuilder", "LocalRun.Probes", "LongMembers", "MemberReader", "MembershipLoader", "MoveAnnotator", "NewsLabeller", "NewsPulseCounter", "NightClose", "NightClose", "OrderNewsReader.Members", "QualityFamily", "QuarterFetcher", "RatingsRefresh", "ReadApi", "ReadApi", "ReadApi", "ReadApi", "ReadApi", "ReadApi", "ReadApi.NewsMood", "ReadApi.Standing", "ReleaseFetch", "RuleCards", "SecTickers", "ShortlistBuilder", "SwingFilter", "SwingReader", "TakenFollower", "TradeNewsStudy", "TradeNewsStudy.Winners", "TrendsFetcher", "WinnersKept"],
            member.Order(StringComparer.Ordinal));

        // And the span form, read by nothing a night runs.
        Assert.Equal(["HistoryPull"], spanned);
    }

    [Theory]
    [InlineData(2026, 9, 12, "Saturday")]
    [InlineData(2026, 9, 7, "Monday")]
    public async Task ANightOnADayTheExchangeDidNotTradeFetchesNothingAndExitsClean(int year, int month, int day, string weekday)
    {
        // A Saturday, and Labor Day. Until the phase 5 sign-off both asked the
        // provider for a session that does not exist and exited 1 at the fetch.
        using var store = new TemporaryStore();

        var feeds = NightFeeds.FromFixture(FixtureFolder());
        var closed = FixedClock.At(new DateTimeOffset(year, month, day, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        var (code, output, error) = await NightAsync(store, feeds, "night-closed", closed);

        Assert.True(code == 0, $"The night exited {code}: {error}");
        Assert.Equal(string.Empty, error);
        Assert.Contains($"is a {weekday} the exchange did not trade", output, StringComparison.Ordinal);

        // Nothing asked of any feed and nothing stored, and the one row that
        // says the night ran.
        Assert.Equal(0, feeds.Requests);
        Assert.Equal(0, Count(store));
        Assert.Equal(0, Scalar(store, "SELECT COUNT(*) FROM membership;"));

        var row = Assert.Single(RunLog(store, "night-closed"));

        Assert.Equal(EquityBrief.Worker.Nights.NightClose.Stage, row.Stage);
        Assert.Equal(EquityBrief.Worker.Nights.NightClose.NoSession, row.Outcome);

        // The run page's failed region does not count it. The read surface
        // states the word itself, since it holds no reference to the worker,
        // so the two are asserted to agree here.
        Assert.Equal(EquityBrief.Worker.Nights.NightClose.NoSession, EquityBrief.Api.Reading.RunScreen.NoSession);
        Assert.Empty(EquityBrief.Api.Reading.RunScreen.Failed(
            [new EquityBrief.Web.Marks.StageRow(row.Stage, DateTimeOffset.UnixEpoch, 0, 0, 0, 0, "0", row.Outcome, row.Detail)]));
    }

    // The words a run ends on once it has done its work are the worker's own, and none is a stage that failed: the Run page of
    // 2 Dec 2026 said "8 stage(s) failed" over the picker's picks, the analysts' answers and the local run's finish.
    [Fact]
    public void ARunThatDidItsWorkIsNoStageThatFailed()
    {
        Assert.Equal(
            new[] { EquityBrief.Worker.Analysts.AnalystJob.Answered, EquityBrief.Worker.Analysts.RatingsJob.Answered, EquityBrief.Worker.Local.LocalRun.Finished, EquityBrief.Worker.Judge.JudgePicker.Picked, EquityBrief.Worker.Quotes.QuoteJob.Quoted }.Distinct(),
            EquityBrief.Api.Reading.RunScreen.DidItsWork);

        EquityBrief.Web.Marks.StageRow Row(string stage, string outcome, string detail) => new(stage, DateTimeOffset.UnixEpoch, 0, 0, 0, 0, "0", outcome, detail);

        EquityBrief.Web.Marks.StageRow[] stages =
        [
            .. EquityBrief.Api.Reading.RunScreen.DidItsWork.Select(word => Row("a run", word, "{}")),
            Row("treasury", "partial", "no 10-year was read"),
            Row("local-run", "failed", "{\"outcome\":\"failed\",\"why\":null,\"fetched\":0,\"medianSeconds\":null}"),
        ];

        var failed = EquityBrief.Api.Reading.RunScreen.Failed(stages);

        Assert.Equal(["treasury", "local-run"], failed.Select(stage => stage.Stage));

        // A detail stored as a record is drawn in words, a field holding nothing left out.
        var region = new EquityBrief.Web.Marks.MarkRenderer().FailedStages(failed);

        Assert.Contains("<p data-failed=\"2\">2 steps failed</p>", region, StringComparison.Ordinal);
        Assert.Contains("The local model's run: failed &#183; outcome: failed; fetched: 0</p>", region, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Api.Reading.SiteSweep.Leftovers(region));
    }

    [Fact]
    public void TheClosureTableAgreesWithTheCapturedCalendarAndRefusesPastItsRange()
    {
        // Derived from the provider's own captured bars rather than from the
        // table: every weekday inside the window the bar files span is a session
        // exactly where some captured name holds it. A table missing a closure,
        // or holding a day the exchange traded, disagrees here.
        var sessions = Directory.GetFiles(FixtureFolder(), "bars-*.json")
            .SelectMany(file => RecordedHistoricalBarFeed
                .Parse(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file))
                .Select(bar => bar.SessionDate))
            .ToHashSet();

        var first = sessions.Min();
        var last = sessions.Max();
        var weekdays = 0;

        for (var day = first; day <= last; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            weekdays++;

            Assert.True(
                EquityBrief.Core.Bars.ExchangeClosures.IsSession(day) == sessions.Contains(day),
                $"{day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)} is " +
                (sessions.Contains(day) ? "a captured session the table calls a closure." : "a closure the table calls a session."));
        }

        // The window carries the property, stated in advance: a year of weekdays.
        Assert.True(weekdays >= 250, $"Compared {weekdays} weekdays, expected a year's worth.");

        // Between a Friday and the Tuesday after a Monday closure, nothing.
        Assert.Empty(EquityBrief.Core.Bars.ExchangeClosures.SessionsBetween(new DateOnly(2026, 9, 4), new DateOnly(2026, 9, 8)));
        Assert.Equal([new DateOnly(2026, 9, 9)], EquityBrief.Core.Bars.ExchangeClosures.SessionsBetween(new DateOnly(2026, 9, 8), new DateOnly(2026, 9, 10)));

        // Past its range it refuses a weekday rather than guessing, and a span
        // holding only a weekend asks it nothing.
        var refused = Assert.Throws<InvalidOperationException>(() => EquityBrief.Core.Bars.ExchangeClosures.IsSession(new DateOnly(2028, 1, 3)));

        Assert.Contains("closure table covers", refused.Message, StringComparison.Ordinal);
        Assert.Empty(EquityBrief.Core.Bars.ExchangeClosures.SessionsBetween(new DateOnly(2028, 1, 7), new DateOnly(2028, 1, 10)));
    }

    [Fact]
    public void EveryClosureTheTableHoldsIsTheOneTheExchangesRulesGiveForItsYear()
    {
        // The captured calendar above checks the year the fixture's bars span
        // and nothing outside it: the rest of 2025 and all of 2027 rested on the
        // table having been typed correctly, which the phase 5 sign-off reviewer
        // found no test guarding. Derived here from the exchange's published
        // rules rather than from the table, so a date typed wrong disagrees.
        var derived = new SortedSet<DateOnly>();

        for (var year = EquityBrief.Core.Bars.ExchangeClosures.CoveredFrom.Year;
             year <= EquityBrief.Core.Bars.ExchangeClosures.CoveredThrough.Year;
             year++)
        {
            foreach (var day in NyseFullClosures(year))
            {
                derived.Add(day);
            }
        }

        // The one closure no rule gives: the national day of mourning for
        // President Carter, 2025-01-09, which the exchange announced a week
        // ahead. A special closure is stated, not derived, and there is one.
        derived.Add(new DateOnly(2025, 1, 9));

        Assert.Equal(derived, new SortedSet<DateOnly>(EquityBrief.Core.Bars.ExchangeClosures.All));

        // Stated in advance: three years of ten rule closures, less none, plus
        // the one special closure. New Year's Day on a Saturday, which the
        // exchange does not move to the Friday before, falls in 2028 and is
        // outside the table.
        Assert.Equal(31, derived.Count);
    }

    // The exchange's full-day closures for one year, from its published rules:
    // New Year's Day, Martin Luther King Jr. Day, Washington's Birthday, Good
    // Friday, Memorial Day, Juneteenth, Independence Day, Labor Day, Thanksgiving
    // and Christmas. A fixed-date holiday on a Sunday is observed on the Monday
    // after and on a Saturday on the Friday before, except New Year's Day, which
    // on a Saturday is not observed at all.
    static IEnumerable<DateOnly> NyseFullClosures(int year)
    {
        static DateOnly Observed(DateOnly day) => day.DayOfWeek switch
        {
            DayOfWeek.Saturday => day.AddDays(-1),
            DayOfWeek.Sunday => day.AddDays(1),
            _ => day,
        };

        static DateOnly Nth(int year, int month, DayOfWeek weekday, int n)
        {
            var first = new DateOnly(year, month, 1);
            var offset = ((int)weekday - (int)first.DayOfWeek + 7) % 7;

            return first.AddDays(offset + (7 * (n - 1)));
        }

        static DateOnly Last(int year, int month, DayOfWeek weekday)
        {
            var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
            var back = ((int)last.DayOfWeek - (int)weekday + 7) % 7;

            return last.AddDays(-back);
        }

        // Easter Sunday by the anonymous Gregorian algorithm.
        static DateOnly Easter(int year)
        {
            var a = year % 19;
            var b = year / 100;
            var c = year % 100;
            var d = b / 4;
            var e = b % 4;
            var f = (b + 8) / 25;
            var g = (b - f + 1) / 3;
            var h = ((19 * a) + b - d - g + 15) % 30;
            var i = c / 4;
            var k = c % 4;
            var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
            var m = (a + (11 * h) + (22 * l)) / 451;
            var month = (h + l - (7 * m) + 114) / 31;
            var day = ((h + l - (7 * m) + 114) % 31) + 1;

            return new DateOnly(year, month, day);
        }

        var newYear = new DateOnly(year, 1, 1);

        if (newYear.DayOfWeek != DayOfWeek.Saturday)
        {
            yield return Observed(newYear);
        }

        yield return Nth(year, 1, DayOfWeek.Monday, 3);
        yield return Nth(year, 2, DayOfWeek.Monday, 3);
        yield return Easter(year).AddDays(-2);
        yield return Last(year, 5, DayOfWeek.Monday);
        yield return Observed(new DateOnly(year, 6, 19));
        yield return Observed(new DateOnly(year, 7, 4));
        yield return Nth(year, 9, DayOfWeek.Monday, 1);
        yield return Nth(year, 11, DayOfWeek.Thursday, 4);
        yield return Observed(new DateOnly(year, 12, 25));
    }

    [Fact]
    public async Task TheClosingLineNamesTheClosureTablesEndInsideItsLastQuarter()
    {
        // The table ends 2027-12-31 and refuses a weekday past it, and until the
        // phase 5 sign-off nothing said so before the first weekday of 2028.
        // owes: The exchange closure table extended before the nights reach its end
        var end = EquityBrief.Core.Bars.ExchangeClosures.CoveredThrough;
        var window = EquityBrief.Core.Bars.ExchangeClosures.WarnWithinDays;

        Assert.Empty(EquityBrief.Worker.Nights.NightClose.ClosureTableEnding(end.AddDays(-(window + 1))));
        Assert.Contains(
            $"ends 2027-12-31, {window} day(s) after this session",
            EquityBrief.Worker.Nights.NightClose.ClosureTableEnding(end.AddDays(-window)),
            StringComparison.Ordinal);

        // On the closing row a person reads, from a night inside the window.
        using var store = new TemporaryStore().Migrated();

        var night = FixedClock.At(new DateTimeOffset(2027, 10, 15, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates);

        await new EquityBrief.Worker.Nights.NightClose(night, store.DatabaseFile).RunAsync("GSPC", "night-near-the-end");

        Assert.Contains(
            "the exchange closure table ends 2027-12-31, 77 day(s) after this session",
            Assert.Single(RunLog(store, "night-near-the-end")).Detail,
            StringComparison.Ordinal);

        // And the obligation row states the window the code uses, read from the
        // row rather than repeated here, so a figure moved in one place fails.
        var plan = Corpus.Read("docs/BUILD_PLAN.md");
        var row = plan[plan.IndexOf("| **The exchange closure table extended before the nights reach its end** |", StringComparison.Ordinal)..];

        Assert.Contains($"within {window} days of the last date the table covers", row[..row.IndexOf('\n')], StringComparison.Ordinal);
    }

    static string FetchDetail(TemporaryStore store, string runId)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT detail FROM run_log WHERE run_id = $run AND stage = 'fetch';";
        command.Parameters.AddWithValue("$run", runId);

        return (string)command.ExecuteScalar()!;
    }

    [Fact]
    public async Task AFailingStepIsNamedAndTheNightExitsNonZero()
    {
        // The done condition, and the reason it is a done condition: a night
        // that fails silently in the middle is one the operator finds by
        // noticing the page is stale in the morning.
        using var store = new TemporaryStore();

        var (code, _, error) = await NightAsync(store, Path.Combine(Repository.Root, "fixtures", "no-such-fixture"));

        Assert.Equal(1, code);
        Assert.Contains("nightly: no fixture at", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFeedThatFailsLeavesTheStoredBarsAsTheyWere()
    {
        // The half of the failure row that lands here. The banner and tonight's
        // list are phase 5 surfaces, so the row's claim is owed at 5.4; what is
        // owed now is that a failed fetch keeps last night's bars rather than
        // leaving a half-written night.
        using var store = new TemporaryStore();

        await NightAsync(store);

        var before = Count(store);

        var failing = new FailingBulkFeed();
        var fetcher = new BarFetcher(failing, FixedClock.At(Night, SessionZones.UnitedStates), store.DatabaseFile);

        await Assert.ThrowsAsync<HttpRequestFailure>(() => fetcher.RunAsync("GSPC", "run-broken"));

        Assert.Equal(before, Count(store));
        Assert.True(before > 700, $"The store held {before} bars, so this compared two small numbers.");
    }

    // Sessions in one captured file at or after a date, read through the
    // shipped parser rather than by reading the JSON here, so the count is the
    // one the pipeline sees.
    static int SessionsFrom(string file, DateOnly opens) =>
        EquityBrief.Core.Providers.RecordedHistoricalBarFeed
            .Parse(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file))
            .Count(bar => bar.SessionDate >= opens);

    static int Scalar(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt32(command.ExecuteScalar());
    }

    static IReadOnlyList<string> Texts(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        var values = new List<string>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    static int Count(TemporaryStore store)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM bar;";

        return Convert.ToInt32(command.ExecuteScalar());
    }

    [Fact]
    public void ANamedSessionOlderThanTheStoreIsRefusedAndTheTwoTheRunbookAsksForAreNot()
    {
        // 8.0's ruling on the path the phase 7 sign-off carried untraced. The
        // corporate action check drops a due name's series and refetches it only
        // as far as the session being replayed, so a replay of an older night
        // removes the bars after it and the next night reads the hole as a gap.
        var tonight = new DateOnly(2026, 9, 16);
        var held = new DateOnly(2026, 9, 15);

        // Older than the newest session the store holds: refused, naming both
        // dates and what the refusal is about.
        var refused = NightSession.Refusal(new DateOnly(2026, 9, 11), tonight, held);

        Assert.NotNull(refused);
        Assert.Contains("2026-09-11", refused, StringComparison.Ordinal);
        Assert.Contains("2026-09-15", refused, StringComparison.Ordinal);
        Assert.Contains("gap", refused, StringComparison.Ordinal);

        // The newest session again, which is the re-run RUNBOOK asks for.
        Assert.Null(NightSession.Refusal(held, tonight, held));

        // A session the store has not reached, which is the catch-up night after
        // a machine was off. It is older than tonight and newer than the store.
        Assert.Null(NightSession.Refusal(tonight, tonight, held));

        // A store with no bars at all refuses neither, which is a first run.
        Assert.Null(NightSession.Refusal(new DateOnly(2026, 1, 2), tonight, null));

        // And the refusal this rule already carried, a session after tonight's.
        var future = NightSession.Refusal(tonight.AddDays(1), tonight, held);

        Assert.NotNull(future);
        Assert.Contains("later than tonight", future, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNewestStoredSessionIsReadOffTheStoreAndAMissingStoreIsNotAnAnswer()
    {
        // The half the rule above is handed, read off a store rather than passed
        // in: a file that does not exist and a migrated store with no bars are
        // both a first run, and neither is a date.
        Assert.Null(NightSession.NewestStored(Path.Combine(Path.GetTempPath(), "equitybrief-no-such-store.db")));

        using var store = new TemporaryStore().Migrated();

        Assert.Null(NightSession.NewestStored(store.DatabaseFile));

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES " +
            "('AAPL', '2026-09-14', '1', '1', '1', '1', 1, 'test', '2026-09-14T21:10:00Z'), " +
            "('AAPL', '2026-09-15', '1', '1', '1', '1', 1, 'test', '2026-09-15T21:10:00Z');";
        command.ExecuteNonQuery();

        Assert.Equal(new DateOnly(2026, 9, 15), NightSession.NewestStored(store.DatabaseFile));
    }

    [Fact]
    public void TheWorkerRefusesASessionOlderThanItsOwnStoreBeforeItsFirstStepAndPassesTheNewest()
    {
        // The worker's own entry point over a store in a throwaway root. The capture named does
        // not exist, so a session that passes the refusal stops on the feeds before any provider.
        // It starts from the worker's own build output, since the suite's output carries the
        // packages the suite resolves rather than the ones the worker names.
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES " +
            "('AAPL', '2020-01-02', '1', '1', '1', '1', 1, 'test', '2020-01-02T21:10:00Z'), " +
            "('AAPL', '2020-01-03', '1', '1', '1', '1', 1, 'test', '2020-01-03T21:10:00Z');");

        var dotnet = Shell.Locate("dotnet");
        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        Assert.NotNull(dotnet);
        Assert.True(File.Exists(worker), $"No worker assembly at {worker}.");

        var environment = store.WorkerEnvironment();
        var missing = Path.Combine(store.Root, "no-such-capture");

        ShellResult Night(string session) =>
            Shell.Run(dotnet!, [worker, "nightly", "--session", session, "--fixture", missing], store.Root, environment);

        long RunLogRows()
        {
            using var connection = store.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM run_log;";

            return (long)command.ExecuteScalar()!;
        }

        // Older than the newest session the store holds: refused on stderr, naming both dates,
        // with nothing written, since a refusal at the argument comes before the night's store.
        var older = Night("2020-01-02");

        Assert.True(older.ExitCode == 1, $"Exit {older.ExitCode}: {older.StandardError}");
        Assert.Contains("'--session 2020-01-02' is older than 2020-01-03", older.StandardError, StringComparison.Ordinal);
        Assert.Equal(0, RunLogRows());

        // The newest session the store holds, which is the re-run RUNBOOK asks for, is not
        // refused at the argument and goes on to the feeds, where the missing capture stops it
        // with a row of its own.
        var newest = Night("2020-01-03");

        Assert.True(newest.ExitCode == 1, $"Exit {newest.ExitCode}: {newest.StandardError}");
        Assert.DoesNotContain("is older than", newest.StandardError, StringComparison.Ordinal);
        Assert.Contains("no-such-capture", newest.StandardError, StringComparison.Ordinal);
        Assert.Equal(1, RunLogRows());
    }

    [Fact]
    public void TheNightReadsTheRegisterAsItStandsNowOnlyForTheNewestSessionNamedAndRefusesTheFlagOtherwise()
    {
        // The worker's own entry point over a store in a throwaway root whose newest session is 2020-01-03, as the test
        // above runs it. Without `--session` the flag is refused naming the newest session, with nothing written; with the
        // newest session named it passes the argument and stops on the missing capture with a row of its own.
        // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
        using var store = new TemporaryStore().Migrated();

        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES " +
            "('AAPL', '2020-01-02', '1', '1', '1', '1', 1, 'test', '2020-01-02T21:10:00Z'), " +
            "('AAPL', '2020-01-03', '1', '1', '1', '1', 1, 'test', '2020-01-03T21:10:00Z');");

        var dotnet = Shell.Locate("dotnet");
        var worker = Repository.BuildOutput("EquityBrief.Worker", "EquityBrief.Worker.dll");

        Assert.NotNull(dotnet);
        Assert.True(File.Exists(worker), $"No worker assembly at {worker}.");

        var environment = store.WorkerEnvironment();
        var missing = Path.Combine(store.Root, "no-such-capture");

        long RunLogRows()
        {
            using var connection = store.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM run_log;";

            return (long)command.ExecuteScalar()!;
        }

        var unnamed = Shell.Run(dotnet!, [worker, "nightly", Nightly.RegisterNow, "--fixture", missing], store.Root, environment);

        Assert.True(unnamed.ExitCode == 1, $"Exit {unnamed.ExitCode}: {unnamed.StandardError}");
        Assert.Contains($"'{Nightly.RegisterNow}' reads the register as it stands now for the newest session the store holds, 2020-01-03, run again with '--session'", unnamed.StandardError, StringComparison.Ordinal);
        Assert.Equal(0, RunLogRows());

        var named = Shell.Run(dotnet!, [worker, "nightly", "--session", "2020-01-03", Nightly.RegisterNow, "--fixture", missing], store.Root, environment);

        Assert.True(named.ExitCode == 1, $"Exit {named.ExitCode}: {named.StandardError}");
        Assert.DoesNotContain("reads the register as it stands now", named.StandardError, StringComparison.Ordinal);
        Assert.Contains("no-such-capture", named.StandardError, StringComparison.Ordinal);
        Assert.Equal(1, RunLogRows());
    }
}

// A feed that fails the way the provider does. Named for what it stands in for,
// so the test reads as the failure row rather than as an exception.
public sealed class HttpRequestFailure(string message) : Exception(message);

// A feed that answers with the file minus one name, which is what a truncated
// bulk payload looks like: the name is absent altogether rather than present and
// not traded.
sealed class ShortBulkFeed(EquityBrief.Core.Providers.IBulkPriceFeed inner, params string[] drop)
    : EquityBrief.Core.Providers.IBulkPriceFeed
{
    public int Requests => inner.Requests;

    public IReadOnlyList<string> NotSessions => inner.NotSessions;

    public async Task<IReadOnlyList<EquityBrief.Core.Providers.BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default) =>
        [.. (await inner.RowsAsync(exchange, session, cancellation))
            .Where(row => !drop.Contains(row.Ticker, StringComparer.Ordinal))];
}

// A feed that answers for the session asked for with another session's rows,
// redated. It stands in for the next evening's file, which the fixture does not
// hold, so a second consecutive night has something to store.
sealed class NextSessionBulkFeed(EquityBrief.Core.Providers.IBulkPriceFeed inner, DateOnly captured)
    : EquityBrief.Core.Providers.IBulkPriceFeed
{
    public int Requests => inner.Requests;

    public IReadOnlyList<string> NotSessions => inner.NotSessions;

    public async Task<IReadOnlyList<EquityBrief.Core.Providers.BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default) =>
        [.. (await inner.RowsAsync(exchange, captured, cancellation))
            .Select(row => row with { Bar = row.Bar with { SessionDate = session } })];
}

// A feed whose file for one session holds none of the index, which is what a
// closure the table does not know about looks like from the fetcher.
sealed class HoledBulkFeed(EquityBrief.Core.Providers.IBulkPriceFeed inner, DateOnly holed, IReadOnlyCollection<string> members)
    : EquityBrief.Core.Providers.IBulkPriceFeed
{
    public int Requests => inner.Requests;

    public IReadOnlyList<string> NotSessions => inner.NotSessions;

    public async Task<IReadOnlyList<EquityBrief.Core.Providers.BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default)
    {
        var rows = await inner.RowsAsync(exchange, session, cancellation);

        return session == holed
            ? [.. rows.Where(row => !members.Contains(row.Ticker, StringComparer.Ordinal))]
            : rows;
    }
}

// A membership feed carrying a rebalance the recorded one does not: one name
// leaving and one joining on an effective date after the night, or one name
// dropped altogether, which is a name the index has not announced yet.
sealed class RebalancedMembershipFeed(
    IIndexMembershipFeed inner,
    string leaverOrDropped,
    string? joiner,
    DateOnly? effective,
    bool drop = false) : IIndexMembershipFeed
{
    public int Requests => inner.Requests;

    public async Task<IReadOnlyList<IndexConstituent>> ConstituentsAsync(
        string indexCode,
        CancellationToken cancellationToken = default) =>
        [.. (await inner.ConstituentsAsync(indexCode, cancellationToken))
            .Where(row => !(drop && row.Ticker == leaverOrDropped))
            .Select(row =>
                !drop && row.Ticker == leaverOrDropped ? row with { Left = effective }
                : row.Ticker == joiner ? row with { Joined = effective }
                : row)];
}

// A historical feed that serves a name through the night it is asked on, as the
// live endpoint does, by carrying the last captured session forward to every
// weekday up to the end of the range. The recorded one stops at the day it was
// captured, which is what hid a joiner's backfill reaching past a missed night.
sealed class ThroughTonightHistoricalFeed(IHistoricalBarFeed inner) : IHistoricalBarFeed
{
    public int Requests => inner.Requests;

    public async Task<IReadOnlyList<ProviderBar>> BarsAsync(
        string ticker,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        var bars = (await inner.BarsAsync(ticker, from, to, cancellationToken)).ToList();

        if (bars.Count == 0)
        {
            return bars;
        }

        var last = bars[^1];

        foreach (var day in EquityBrief.Core.Bars.ExchangeClosures.SessionsBetween(last.SessionDate, to.AddDays(1)))
        {
            bars.Add(last with { SessionDate = day });
        }

        return bars;
    }
}

// A bulk feed that has already spent the day's allowance on earlier requests and
// is never asked for anything tonight.
sealed class AllowanceSpentBulkFeed(int requests) : IBulkPriceFeed
{
    public int Requests { get; } = requests;

    public IReadOnlyList<string> NotSessions => [];

    public Task<IReadOnlyList<BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default) =>
        throw new InvalidOperationException("a night at its allowance asked the bulk feed for a file");
}

// The recorded action feed with one split added on a named member, so the action
// step has a name to refetch on a day the capture carries none for the index.
sealed class OneActionFeed(ICorporateActionFeed inner, string ticker) : ICorporateActionFeed
{
    public int Requests => inner.Requests;

    public async Task<IReadOnlyList<CorporateAction>> ActionsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default) =>
        [.. await inner.ActionsAsync(exchange, session, cancellation), new CorporateAction(ticker, session, ActionKind.Split, "2/1")];
}

// A historical feed that never answers, so a refetch hangs until the night's
// deadline cancels it.
sealed class SlowHistoricalFeed : IHistoricalBarFeed
{
    public int Requests { get; private set; }

    public async Task<IReadOnlyList<ProviderBar>> BarsAsync(
        string ticker,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        Requests++;

        await Task.Delay(TimeSpan.FromMinutes(5), cancellationToken);

        return [];
    }
}

// A feed that never answers, which is what a hung socket looks like from here.
sealed class SlowBulkFeed : EquityBrief.Core.Providers.IBulkPriceFeed
{
    public int Requests { get; private set; }

    public IReadOnlyList<string> NotSessions => [];

    public async Task<IReadOnlyList<EquityBrief.Core.Providers.BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default)
    {
        Requests++;

        await Task.Delay(TimeSpan.FromMinutes(5), cancellation);

        return [];
    }
}

sealed class FailingBulkFeed : EquityBrief.Core.Providers.IBulkPriceFeed
{
    public int Requests { get; private set; }

    // A feed that did not answer skipped nothing. The two are different states
    // and this is the one where the file never arrived.
    public IReadOnlyList<string> NotSessions => [];

    public Task<IReadOnlyList<EquityBrief.Core.Providers.BulkBar>> RowsAsync(
        string exchange,
        DateOnly session,
        CancellationToken cancellation = default)
    {
        Requests++;

        throw new HttpRequestFailure("the bulk price feed did not answer");
    }
}

// A membership feed listing one constituent the recorded one does not.
sealed class AddedMembershipFeed(IIndexMembershipFeed inner, string ticker, DateOnly joined) : IIndexMembershipFeed
{
    public int Requests => inner.Requests;

    public async Task<IReadOnlyList<IndexConstituent>> ConstituentsAsync(
        string indexCode,
        CancellationToken cancellationToken = default) =>
        [.. await inner.ConstituentsAsync(indexCode, cancellationToken), new IndexConstituent(ticker, joined, null)];
}

// The live historical feed for one name, its provider answering not found, and the recorded one for every other.
sealed class NotFoundHistoricalFeed(IHistoricalBarFeed inner, string ticker) : IHistoricalBarFeed
{
    sealed class NotFound : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound) { Content = new StringContent("Ticker Not Found.") });
    }

    readonly EodhdHistoricalBarFeed live = new(
        new HttpClient(new NotFound()) { BaseAddress = new Uri("https://eodhd.example/api/") },
        new ProviderCredentials("a-key-no-provider-gave"),
        new ProviderRequest(RetryPolicy.Standard, (_, _) => Task.CompletedTask));

    public int Requests => inner.Requests + live.Requests;

    public Task<IReadOnlyList<ProviderBar>> BarsAsync(string name, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        string.Equals(name, ticker, StringComparison.OrdinalIgnoreCase)
            ? live.BarsAsync(name, from, to, cancellationToken)
            : inner.BarsAsync(name, from, to, cancellationToken);
}

// A historical feed serving no year for one name, as the provider does for a ticker its price
// file does not use, and the recorded one for every other.
sealed class NoYearHistoricalFeed(IHistoricalBarFeed inner, string ticker) : IHistoricalBarFeed
{
    public int Requests { get; private set; }

    public async Task<IReadOnlyList<ProviderBar>> BarsAsync(
        string name,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(name, ticker, StringComparison.OrdinalIgnoreCase))
        {
            Requests++;

            return [];
        }

        var before = inner.Requests;
        var bars = await inner.BarsAsync(name, from, to, cancellationToken);

        Requests += inner.Requests - before;

        return bars;
    }
}
