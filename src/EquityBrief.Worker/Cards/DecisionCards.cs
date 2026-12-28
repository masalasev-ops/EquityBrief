using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Components;
using EquityBrief.Core.Families;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Calendar;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Loop;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Cards;

// One index's cards on a night: how many were written, and why none were where its part failed.
public sealed record IndexCards(string Index, int Cards, string? Fault = null);

// What the decision cards wrote on a night: the night read, none where the store holds no bar, and each index's cards.
public sealed record DecisionCardsOutcome(DateOnly? Session, IReadOnlyList<IndexCards> Indices)
{
    public int Cards => Indices.Sum(index => index.Cards);
}

// The decision cards. After every index's families and books are read, one card for each stock a family listed on the
// night on each index and for each stock a sector heavyweights' book bought on it: the checklist's first five lines, each
// a tick, a note or a warning with its reason in words, the plan's prices, the rule the card names and the rule's record
// as the card read it, with the card's values it was read with; and for a family a learned score reaches, the setups
// like the pick under its rule and its rank once the score passed on the index. Read from stored rows alone, with no
// request and no language model; a night run again replaces its own cards. A failure in one index's cards undoes them,
// is named on the stage's row and the next index is read, so the night goes on whatever became of its cards. From 20.11 a
// card whose family on the S&P 400 or 600 its night read by its live rule names that rule's gates and market check, draws
// a record only where the record replays that rule, and draws setups like the pick only where the setup ledger's history
// stands under it.
// see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index
// see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
// see: The nightly run is arithmetic only
// see: Every computed table's writer is its own deleter
// see: A frozen rule on the S&P 400 or 600 is replayed at its own settings by its sweep's own code, and its card draws that record alone
// see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
public sealed class DecisionCards : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.GateResult, Touch.Read),
            new StoreTouch(Store.FamilyResult, Touch.Read),
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.HeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexFamilyNight, Touch.Read),
            new StoreTouch(Store.IndexFamilyResult, Touch.Read),
            new StoreTouch(Store.IndexFamilyPick, Touch.Read),
            new StoreTouch(Store.DipNight, Touch.Read),
            new StoreTouch(Store.DipResult, Touch.Read),
            new StoreTouch(Store.DipPick, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightHolding, Touch.Read),
            new StoreTouch(Store.IndexHeavyweightRuleHolding, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.RuleRecord, Touch.Read),
            new StoreTouch(Store.EarningsReaction, Touch.Read),
            new StoreTouch(Store.Indicator, Touch.Read),
            new StoreTouch(Store.DividendReading, Touch.Read),
            new StoreTouch(Store.Fundamentals, Touch.Read),
            new StoreTouch(Store.FundamentalsSnapshot, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.FallbackFact, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read),
            new StoreTouch(Store.SetupNight, Touch.Read),
            new StoreTouch(Store.LoopRun, Touch.Read),
            new StoreTouch(Store.LoopProposal, Touch.Read),
            new StoreTouch(Store.LoopModel, Touch.Read),
            new StoreTouch(Store.ProvisionalSetting, Touch.Read),
            new StoreTouch(Store.PlanPoint, Touch.Read),
            new StoreTouch(Store.FamilyTrade, Touch.Read),
            new StoreTouch(Store.IndexRuleTrade, Touch.Read),
            new StoreTouch(Store.DipTrade, Touch.Read),
            new StoreTouch(Store.QualityNight, Touch.Read),
            new StoreTouch(Store.QualityHolding, Touch.Read),
            new StoreTouch(Store.ImprovingNight, Touch.Read),
            new StoreTouch(Store.ImprovingTrade, Touch.Read),
            new StoreTouch(Store.DecisionCard, Touch.Read | Touch.Insert | Touch.Update | Touch.Delete),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "decision-cards";

    // The stage of the books' cards, written after Quality at a fair price's and the Fundamentals family's steps, which run
    // after the cards.
    public const string BookStage = "book-cards";

    // The books whose buys are chosen after the cards are written, each with its live rule on a night and what it chose.
    public static IReadOnlyList<string> LateBooks { get; } = [QualityRule.Name, ImprovingRule.Name];

    // The word a card of the sector heavyweights is stored under, the family's own.
    public static string Heavyweights => HeavyweightRule.Name;

    // The indices read, in the order the page offers them.
    public static IReadOnlyList<string> Indices { get; } = [IndexFamilies.LargeIndex, .. IndexFamilies.Indices];

    // The stage row's outcome where every index's cards were written, and where one or more were not.
    public const string Ok = "ok";

    public const string NotComputed = "not computed";

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    const string ClearTheNight = "DELETE FROM decision_card WHERE session_date = $night AND family NOT IN ('quality', 'improving');";

    const string ClearTheBooks = "DELETE FROM decision_card WHERE index_code = $index AND session_date = $night AND family IN ('quality', 'improving');";

    // The rule a book's card on a night draws, its live rule where the night kept one and the provisional rule otherwise, and
    // what that rule chose on the night and had not bought by it, with the close it was chosen at.
    const string QualityLiveOn = @"
        SELECT rule FROM quality_night
        WHERE index_code = $index AND session_date = $night AND substr(rule, 1, length($live)) = $live
        ORDER BY rule LIMIT 1;
    ";

    const string ImprovingLiveOn = @"
        SELECT rule FROM improving_night
        WHERE index_code = $index AND session_date = $night AND substr(rule, 1, length($live)) = $live
        ORDER BY rule LIMIT 1;
    ";

    const string QualityChosen = @"
        SELECT ticker, buy_close FROM quality_holding
        WHERE rule = $rule AND index_code = $index AND chosen_on = $night AND (bought_on IS NULL OR bought_on > $night)
            AND (ended_on IS NULL OR ended_on > $night)
        ORDER BY ticker;
    ";

    const string ImprovingChosen = @"
        SELECT ticker, buy_close FROM improving_trade
        WHERE rule = $rule AND index_code = $index AND chosen_on = $night AND (bought_on IS NULL OR bought_on > $night)
            AND (ended_on IS NULL OR ended_on > $night)
        ORDER BY ticker;
    ";

    // The rule a book's night is kept under before a freeze registers one.
    const string ProvisionalBook = "provisional";

    const string LargePicks = @"
        SELECT ticker, family, place FROM family_pick
        WHERE session_date = $night AND place IS NOT NULL
        ORDER BY place, ticker;
    ";

    const string IndexPicks = @"
        SELECT ticker, family, place FROM index_family_pick
        WHERE index_code = $index AND session_date = $night AND place IS NOT NULL
        ORDER BY place, ticker;
    ";

    // From the operator's order of 2026-11-14 the stocks a setup's rules met again tonight while a trade an earlier night's
    // list made still holds them, each with the setup, night and index holding it; and those the list draws tonight under an
    // earlier setup, held by that setup and this night, whose own rule may order them all the same.
    // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    const string LargeHeldAgain = @"
        SELECT ticker, family, held_family, held_night, held_index FROM family_pick
        WHERE session_date = $night AND state = 'open trade' AND held_family IS NOT NULL
        UNION ALL
        SELECT p.ticker, p.family, l.family, p.session_date, NULL FROM family_pick p
        JOIN family_pick l ON l.session_date = p.session_date AND l.ticker = p.ticker AND l.state = 'listed'
        WHERE p.session_date = $night AND p.state = 'under another'
        ORDER BY 2, 1;
    ";

    const string IndexHeldAgain = @"
        SELECT ticker, family, held_family, held_night, held_index FROM index_family_pick
        WHERE index_code = $index AND session_date = $night AND state = 'open trade' AND held_family IS NOT NULL
        UNION ALL
        SELECT p.ticker, p.family, l.family, p.session_date, NULL FROM index_family_pick p
        JOIN index_family_pick l ON l.index_code = p.index_code AND l.session_date = p.session_date AND l.ticker = p.ticker AND l.state = 'listed'
        WHERE p.index_code = $index AND p.session_date = $night AND p.state = 'under another'
        ORDER BY 2, 1;
    ";

    const string DipPicks = @"
        SELECT ticker, 'dip', place FROM dip_pick
        WHERE index_code = $index AND session_date = $night AND state = 'listed' AND place IS NOT NULL
        ORDER BY place, ticker;
    ";

    const string DipRow = "SELECT entry, stop, time_limit, rsi, gates FROM dip_result WHERE index_code = $index AND session_date = $night AND ticker = $ticker;";

    const string DipSettingsOn = "SELECT settings FROM dip_night WHERE index_code = $index AND session_date = $night;";

    const string LargeHeavyweights = @"
        SELECT ticker, sector, entry_close FROM heavyweight_holding
        WHERE entered_on = $night
        ORDER BY sector, ticker;
    ";

    const string IndexHeavyweights = @"
        SELECT ticker, sector, entry_close FROM index_heavyweight_holding
        WHERE index_code = $index AND entered_on = $night
        ORDER BY sector, ticker;
    ";

    // What a heavyweights rule the night read the family by bought on its own book.
    const string LiveHeavyweights = @"
        SELECT ticker, sector, entry_close FROM index_heavyweight_rule_holding
        WHERE index_code = $index AND candidate = $candidate AND entered_on = $night
        ORDER BY sector, ticker;
    ";

    // The settings a rule stood registered at, its newest registration's.
    const string Registered = @"
        SELECT parameters FROM candidate_register
        WHERE candidate = $candidate AND event = 'registered'
        ORDER BY registered_at DESC, id DESC
        LIMIT 1;
    ";

    // The swing filter's row for a member, which holds the pullback's plans and every member's market gate.
    const string GateRow = @"
        SELECT swing_entry, swing_stop, swing_target, clear_stop, clear_target, gates FROM gate_result
        WHERE session_date = $night AND ticker = $ticker;
    ";

    const string FamilyRow = @"
        SELECT entry, stop, target, gates FROM family_result
        WHERE session_date = $night AND ticker = $ticker AND family = $family;
    ";

    const string IndexFamilyRow = @"
        SELECT entry, stop, target, trail, cap FROM index_family_result
        WHERE index_code = $index AND session_date = $night AND ticker = $ticker AND family = $family;
    ";

    const string IndexNightRow = @"
        SELECT breadth, settings FROM index_family_night
        WHERE index_code = $index AND session_date = $night;
    ";

    const string ReadingRow = @"
        SELECT state, dollar_volume, company_value FROM member_reading
        WHERE index_code = $index AND session_date = $night AND ticker = $ticker;
    ";

    // A member's quarters and its company as the newest fetch before the night stored them, as the member reader reads them.
    const string QuartersBefore = @"
        SELECT period_end, filing_date, net_income, operating_income, interest_expense FROM reported_quarter r
        WHERE ticker = $ticker AND fetched_at = (
            SELECT MAX(fetched_at) FROM reported_quarter WHERE ticker = $ticker AND session_date < $night);
    ";

    // The facts the member's own filer filed by the night, which its quarters are read from as the pages read them.
    // From 24.12 with the two fallback lines kept apart from the filed facts, which the card's quarters read where the filer
    // files no operating income for them.
    // see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses
    const string FiledFactsBefore = @"
        SELECT concept, period_start, period_end, dollars, filed, form, accession FROM filed_fact
        WHERE cik = (SELECT cik FROM company WHERE ticker = $ticker AND cik IS NOT NULL ORDER BY fetched_at DESC LIMIT 1)
          AND period_end >= $from AND filed <= $night
        UNION ALL
        SELECT concept, period_start, period_end, dollars, filed, form, accession FROM fallback_fact
        WHERE cik = (SELECT cik FROM company WHERE ticker = $ticker AND cik IS NOT NULL ORDER BY fetched_at DESC LIMIT 1)
          AND period_end >= $from AND filed <= $night;
    ";

    // The member's newest results release the SEC accepted by the night, by its own filer, and the day it was accepted.
    const string NewestReleaseBefore = @"
        SELECT d.text_gzip, substr(d.accepted_at, 1, 10) FROM release_document d
        WHERE d.cik = (SELECT c.cik FROM company c WHERE c.ticker = $ticker AND c.cik IS NOT NULL ORDER BY c.fetched_at DESC LIMIT 1)
          AND d.release = 1 AND substr(d.accepted_at, 1, 10) <= $night
        ORDER BY d.accepted_at DESC
        LIMIT 1;
    ";

    const string SectorsBefore = @"
        SELECT c.ticker, c.sector FROM company c
        WHERE c.sector IS NOT NULL AND c.fetched_at = (
            SELECT MAX(fetched_at) FROM company WHERE ticker = c.ticker);
    ";

    const string MembersOf = @"
        SELECT DISTINCT ticker FROM membership
        WHERE index_code = $index AND (joined IS NULL OR joined <= $session) AND (""left"" IS NULL OR ""left"" > $session);
    ";

    // The session the sector window starts on: the one the window's sessions before the night lie back from it.
    const string WindowStart = @"
        SELECT session_date FROM (SELECT DISTINCT session_date FROM bar WHERE session_date <= $night)
        ORDER BY session_date DESC LIMIT 1 OFFSET $back;
    ";

    const string ClosesOn = "SELECT ticker, session_date, close FROM bar WHERE session_date = $from OR session_date = $night;";

    const string ReportsAfter = @"
        SELECT event_date, timing FROM calendar
        WHERE ticker = $ticker AND kind = 'earnings' AND event_date >= $night
        ORDER BY event_date;
    ";

    const string RecordOf = @"
        SELECT rule, trades, won, average, unit, median_sessions, ended_by, worst_close, first_session, last_session, membership
        FROM rule_record WHERE index_code = $index AND family = $family;
    ";

    // A price family's newest recommendation on an index, the cards of a night it prices, a card's stock's bars through the
    // night, and the plan priced on its card.
    const string NewestRecommendation = @"
        SELECT run_id, through, combination, later_fills, later_edge_per_pick, traded_later_edge_per_pick FROM plan_point
        WHERE rowid = (SELECT MAX(rowid) FROM plan_point WHERE index_code = $index AND family = $family);
    ";

    const string NewestCardNight = "SELECT MAX(session_date) FROM decision_card;";

    const string CardsOn = "SELECT index_code, family, ticker, entry, stop, target, trail, cap, plan FROM decision_card WHERE session_date = $night;";

    const string SetPlan = @"
        UPDATE decision_card SET plan = $plan
        WHERE index_code = $index AND session_date = $night AND family = $family AND ticker = $ticker AND plan IS NULL;
    ";

    const string BarsThrough = @"
        SELECT session_date, open, high, low, close, volume FROM bar
        WHERE ticker = $ticker AND session_date <= $night
        ORDER BY session_date;
    ";

    const string SetAlternative = @"
        UPDATE decision_card SET alternative = $alternative
        WHERE index_code = $index AND session_date = $night AND family = $family AND ticker = $ticker;
    ";

    const string InsertCard = @"
        INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record, sector, trail, cap, round_trip, book_holdings, hits, score_rank, similar, approved, plan, take_profit_from, held_again)
        VALUES ($index, $night, $family, $ticker, $place, $entry, $stop, $target, $rule, $settings, $lines, $record, $sector, $trail, $cap, $round_trip, $book_holdings, $hits, $score_rank, $similar, $approved, $plan, $take_profit_from, $held_again);
    ";

    // From 23.10 the order the plan its family's live rule states placed on the pick's trade that night, none where the live
    // rule states no plan or kept no trade on the stock.
    // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
    const string TradedPlanOn = @"
        SELECT plan FROM family_trade
        WHERE $index = 'GSPC' AND family = $family AND ticker = $ticker AND session_date = $night AND candidate LIKE 'the live %' AND plan IS NOT NULL
        UNION ALL
        SELECT plan FROM index_rule_trade
        WHERE index_code = $index AND family = $family AND ticker = $ticker AND session_date = $night AND candidate LIKE 'the live %' AND plan IS NOT NULL
        UNION ALL
        SELECT plan FROM dip_trade
        WHERE index_code = $index AND $family = 'dip' AND ticker = $ticker AND session_date = $night AND rule LIKE 'the live %' AND plan IS NOT NULL
        LIMIT 1;
    ";

    // The newest tester run on an index; of it, a family's score fitted on all finished data, the one cut after the run's
    // last session, and whether any of the score's proposals passed.
    const string NewestLoopRun = "SELECT run_id FROM loop_run WHERE index_code = $index ORDER BY rowid DESC LIMIT 1;";

    const string ScoreOf = @"
        SELECT m.parameters FROM loop_model m JOIN loop_run r ON r.run_id = m.run_id
        WHERE m.run_id = $run AND m.family = $family AND m.kind = 'ridge' AND m.learned_before > r.through;
    ";

    const string ScorePassed = @"
        SELECT COUNT(*) FROM loop_proposal
        WHERE run_id = $run AND family = $family AND proposal LIKE $prefix AND passed = 1;
    ";

    // The sessions the ledger read a family on an index, by which one stock's setups are counted apart.
    const string SessionsRead = "SELECT DISTINCT session_date FROM setup_night WHERE index_code = $index AND family = $family ORDER BY session_date;";

    // The rule the ledger's earliest setup of a family on an index was read under, which a history built again under a
    // rule writes on every setup of its span.
    const string EarliestSetupRule = "SELECT rule FROM setup WHERE index_code = $index AND family = $family ORDER BY session_date, ticker LIMIT 1;";

    // Every part of a pick's rule as its night stored it for the pick, the market check first.
    const string IndexFamilyGates = @"
        SELECT gates FROM index_family_result
        WHERE index_code = $index AND session_date = $night AND ticker = $ticker AND family = $family;
    ";

    // What a card of a family its night read by its live rule says in place of the setups like the pick, where the setup
    // ledger's history on its index was read under another rule.
    public const string LedgerWaits = "the setups like it wait for the next ledger history build under this rule";

    // Every finished setup the rule's own setting passed on an index holding each reading matched on; for a family the
    // night read by its live rule, only those whose pass was read under that rule.
    // From 21.7 with what each came to, its round trip as the night stored it, how it ended, its plan's prices and its
    // company's value, which the chance reads.
    static string RulesSetups(IReadOnlyList<string> columns, bool underLive) =>
        "SELECT ticker, session_date, edge, result, cost, \"end\", target, entry, stop, company_value, " + string.Join(", ", columns)
        + " FROM setup WHERE index_code = $index AND family = $family AND live_pass = 1 AND settled = 1 AND edge IS NOT NULL"
        + (underLive ? " AND rule = $rule" : string.Empty)
        + string.Concat(columns.Select(column => " AND " + column + " IS NOT NULL"))
        + " ORDER BY session_date, ticker;";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, 0, '0', $detail);
    ";

    readonly IClock clock;
    readonly string databaseFile;
    readonly CardSettings settings;

    public DecisionCards(IClock clock, string databaseFile, CardSettings? settings = null)
    {
        this.clock = clock;
        this.databaseFile = databaseFile;
        this.settings = settings ?? CardSettings.Defaults;
    }

    // The words an index is named by on a card.
    public static string NameOf(string index) => index == IndexFamilies.LargeIndex ? "S&P 500" : IndexRuleCandidate.NameOf(index);

    public async Task<DecisionCardsOutcome> RunAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;
        var written = new List<IndexCards>();

        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);

            if (await ScalarAsync(connection, NewestSession, [], cancellation) is not string newest)
            {
                await AppendAsync(connection, runId, startedAt, 0, Ok, "no session: the store holds no bar", cancellation);

                return new DecisionCardsOutcome(null, []);
            }

            var night = Date(newest);

            await ExecuteAsync(connection, null, ClearTheNight, [("$night", Stamp(night))], cancellation);

            foreach (var index in Indices)
            {
                await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

                try
                {
                    var cards = await IndexAsync(connection, transaction, index, night, cancellation);

                    await transaction.CommitAsync(cancellation);
                    written.Add(new IndexCards(index, cards));
                }
                catch (Exception failure) when (!cancellation.IsCancellationRequested)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    written.Add(new IndexCards(index, 0, IndexFamilies.Cause(failure)));
                }
            }

            // Each price family's pick priced at its family's recommended plan, a failure naming itself and leaving every card
            // as written.
            var priced = 0;
            string? unpriced = null;

            try
            {
                priced = await PriceAsync(connection, night, cancellation);
            }
            catch (Exception failure) when (!cancellation.IsCancellationRequested)
            {
                unpriced = IndexFamilies.Cause(failure);
            }

            await AppendAsync(connection, runId, startedAt, written.Sum(index => index.Cards), written.Any(index => index.Fault is not null) ? NotComputed : Ok, Detail(written) + PricedDetail(priced, unpriced), cancellation);

            return new DecisionCardsOutcome(night, written);
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            IndexCards[] all =
            [
                .. written,
                .. Indices.Where(index => written.All(one => one.Index != index)).Select(index => new IndexCards(index, 0, IndexFamilies.Cause(failure))),
            ];

            await AppendAfterAFailureAsync(runId, startedAt, all.Sum(index => index.Cards), Detail(all) + "; the step stopped on " + IndexFamilies.Cause(failure), cancellation);

            return new DecisionCardsOutcome(null, all);
        }
    }

    // On the operator's ruling of 2026-11-15 on the review of PR 699, after Quality at a fair price's and the Fundamentals
    // family's steps, a card for each stock either book chose on the night on each index: its buy the close it was chosen at,
    // its stop and its take-profit placed from that close at the exit its book trades, as the sector heavyweights' cards
    // are, the fill at the next open placing them again. A failure in an index's part undoes it and is named on the stage's
    // row, and the night goes on.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public async Task<int> BooksAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;
        IReadOnlyList<IndexCards> written = [];

        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);

            if (await ScalarAsync(connection, NewestSession, [], cancellation) is not string newest)
            {
                await AppendAsync(connection, runId, startedAt, 0, Ok, "no session: the store holds no bar", cancellation, BookStage);

                return 0;
            }

            written = await BooksOnAsync(connection, Date(newest), cancellation);

            await AppendAsync(connection, runId, startedAt, written.Sum(index => index.Cards), written.Any(index => index.Fault is not null) ? NotComputed : Ok, Detail(written), cancellation, BookStage);

            return written.Sum(index => index.Cards);
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            await AppendAfterAFailureAsync(runId, startedAt, written.Sum(index => index.Cards), "the step stopped on " + IndexFamilies.Cause(failure), cancellation, BookStage);

            return written.Sum(index => index.Cards);
        }
    }

    // The books' cards of a night named, as `card-plans` writes them again.
    public async Task<IReadOnlyList<IndexCards>> BooksOnAsync(DateOnly night, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await BooksOnAsync(connection, night, cancellation);
    }

    async Task<IReadOnlyList<IndexCards>> BooksOnAsync(SqliteConnection connection, DateOnly night, CancellationToken cancellation)
    {
        var written = new List<IndexCards>();

        foreach (var index in Indices)
        {
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

            try
            {
                await ExecuteAsync(connection, transaction, ClearTheBooks, [("$index", index), ("$night", Stamp(night))], cancellation);

                var cards = await BooksAsync(connection, transaction, index, night, cancellation);

                await transaction.CommitAsync(cancellation);
                written.Add(new IndexCards(index, cards));
            }
            catch (Exception failure) when (!cancellation.IsCancellationRequested)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                written.Add(new IndexCards(index, 0, IndexFamilies.Cause(failure)));
            }
        }

        return written;
    }

    // One index's books' cards: each stock Quality at a fair price and the Fundamentals family chose on the night under the
    // rule each card draws, in its book's order of tickers.
    async Task<int> BooksAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, CancellationToken cancellation)
    {
        var large = index == IndexFamilies.LargeIndex;
        var chosen = new List<(string Family, string Rule, string Ticker, decimal? Close)>();

        foreach (var family in LateBooks)
        {
            var quality = family == QualityRule.Name;
            var rule = await ScalarAsync(connection, quality ? QualityLiveOn : ImprovingLiveOn, [("$index", index), ("$night", Stamp(night)), ("$live", FamilyRecords.LivePrefix)], cancellation, transaction) as string ?? ProvisionalBook;

            await using var command = Command(connection, transaction, quality ? QualityChosen : ImprovingChosen, [("$rule", rule), ("$index", index), ("$night", Stamp(night))]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                chosen.Add((family, rule, reader.GetString(0), reader.IsDBNull(1) ? null : Money(reader.GetString(1))));
            }
        }

        if (chosen.Count == 0)
        {
            return 0;
        }

        var sectors = await SectorsAsync(connection, transaction, cancellation);
        var ranks = await RanksAsync(connection, transaction, index, night, sectors, cancellation);
        var (breadth, floor, _) = large ? (null, 0d, null) : await IndexNightAsync(connection, transaction, index, night, cancellation);
        var written = 0;

        foreach (var family in LateBooks)
        {
            var place = 0;
            var exit = BookExits.Of(family, index);

            foreach (var (_, rule, ticker, close) in chosen.Where(one => one.Family == family))
            {
                var exits = close is { } buy ? await PlanTrades.BookExitAsync(connection, transaction, ticker, night, buy, exit, cancellation) : null;
                var plan = new Plan(close, exits is { } placed ? Statistic.ToPrice(placed.Stop) : null, exits?.TakeProfit is { } taking ? Statistic.ToPrice(taking.Price) : null, null, [BookGate(family, night)])
                {
                    TakeProfitFrom = exits?.TakeProfit is { } from ? exit.Half ? TakeProfit.StoredHalf(exit.Multiple) : TakeProfit.Stored(from) : null,
                };
                var market = large
                    ? await LargeMarketAsync(connection, transaction, ticker, night, false, cancellation)
                    : new MarketReading(breadth, floor, false);

                written += await WriteAsync(connection, transaction, index, night, family, ticker, ++place, plan, market, sectors, ranks, null, cancellation, live: rule);
            }
        }

        return written;
    }

    // The gate a book's card's first line names: what chose the stock on the night.
    static string BookGate(string family, DateOnly night) =>
        family == QualityRule.Name
            ? FormattableString.Invariant($"chosen at the reshuffle of {night:yyyy-MM-dd}, a strong business at a price below its own usual one")
            : FormattableString.Invariant($"bought on {night:yyyy-MM-dd} because its newest filing lifted its scorecard to the buy");

    // The words a card names its family by: a setup's label, a book's, and the sector heavyweights' heading.
    static string WordsOf(string family) =>
        family == QualityRule.Name ? QualityRule.Label.ToLowerInvariant()
        : family == ImprovingRule.Name ? ImprovingRule.Label.ToLowerInvariant()
        : SetupFamilies.Named(family)?.Label.ToLowerInvariant() ?? SetupFamilies.SectorHeavyweights.Heading.ToLowerInvariant();

    static string PricedDetail(int priced, string? unpriced) =>
        unpriced is not null ? "; no card priced at its family's recommended plan: " + unpriced
        : priced > 0 ? FormattableString.Invariant($"; {priced} card(s) priced at their family's recommended plan")
        : string.Empty;

    // A price family's newest recommendation on an index: the run, the newest session it read, the combination, and its
    // fills and mean edge a pick offered from 2019 beside the traded plan's.
    sealed record Recommendation(string Run, DateOnly Through, PlanCombination Combination, int? Fills, double? Edge, double? Traded);

    // Each price family's pick on a night priced at the plan its index's newest test of the buy and sell points recommends,
    // on the stock's own levels on the night as that test reads them, and stored on its card beside the plan the rule
    // trades: none where no recommendation stands, it is the traded plan itself, or the stock's levels place none of it. The
    // night's cards are priced after they are written; a session given prices its cards again.
    // see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded
    public async Task<(DateOnly? Night, int Priced)> PriceAsync(DateOnly? session, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        if (session is not { } night)
        {
            if (await ScalarAsync(connection, NewestCardNight, [], cancellation) is not string newest)
            {
                return (null, 0);
            }

            night = Date(newest);
        }

        return (night, await PriceAsync(connection, night, cancellation));
    }

    async Task<int> PriceAsync(SqliteConnection connection, DateOnly night, CancellationToken cancellation)
    {
        var cards = new List<(string Index, string Family, string Ticker, decimal? Entry, decimal? Stop, decimal? Target, decimal? Trail, int? Cap, bool Planned)>();

        await using (var command = Command(connection, null, CardsOn, [("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                if (PlanPoints.Families.Contains(reader.GetString(1)))
                {
                    cards.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), MoneyOrNone(reader, 3), MoneyOrNone(reader, 4), MoneyOrNone(reader, 5), MoneyOrNone(reader, 6), reader.IsDBNull(7) ? null : reader.GetInt32(7), !reader.IsDBNull(8)));
                }
            }
        }

        if (cards.Count == 0)
        {
            return 0;
        }

        var recommendations = new Dictionary<(string Index, string Family), Recommendation?>();
        var livePlans = new Dictionary<string, IReadOnlyDictionary<string, PlanCombination?>>(StringComparer.Ordinal);
        var priced = 0;

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        var register = await PlanPointTest.RegisterRowsAsync(connection, transaction, cancellation);

        foreach (var card in cards)
        {
            if (!recommendations.TryGetValue((card.Index, card.Family), out var recommendation))
            {
                recommendations[(card.Index, card.Family)] = recommendation = await RecommendationAsync(connection, transaction, card.Index, card.Family, cancellation);
            }

            if (!livePlans.TryGetValue(card.Index, out var onIndex))
            {
                livePlans[card.Index] = onIndex = PlanPointTest.LivePlans(register, clock.UtcNow, card.Index);
            }

            // From the 23.10 correction of 2026-11-10 the plan the family's live rule trades: a recommendation that is that plan is
            // no alternative to it, and a card stored before its rule stated the plan is handed the order the plan places on the
            // card's night, so it draws the plan its rule trades and not the next open.
            // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
            var traded = onIndex.GetValueOrDefault(card.Family);

            if (!card.Planned && traded is { } plan && card.Stop is { } ruleStop && card.Cap is { } held)
            {
                var order = await PlanTrades.OrderAsync(connection, transaction, plan, card.Family, card.Ticker, night, ruleStop, card.Target, card.Trail, held, cancellation);

                await ExecuteAsync(connection, transaction, SetPlan,
                [
                    ("$plan", order.Json()),
                    ("$index", card.Index),
                    ("$night", Stamp(night)),
                    ("$family", card.Family),
                    ("$ticker", card.Ticker),
                ], cancellation);
            }

            var alternative = recommendation is null || recommendation.Combination == traded
                ? null
                : await AlternativeAsync(connection, transaction, recommendation, card.Family, card.Ticker, night, card.Entry, card.Stop, card.Target, card.Trail, card.Cap, cancellation);

            await ExecuteAsync(connection, transaction, SetAlternative,
            [
                ("$alternative", (object?)alternative ?? DBNull.Value),
                ("$index", card.Index),
                ("$night", Stamp(night)),
                ("$family", card.Family),
                ("$ticker", card.Ticker),
            ], cancellation);

            priced += alternative is null ? 0 : 1;
        }

        await transaction.CommitAsync(cancellation);

        return priced;
    }

    static async Task<Recommendation?> RecommendationAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string family, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, NewestRecommendation, [("$index", index), ("$family", family)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation) || reader.IsDBNull(2) || PlanPrices.Named(reader.GetString(2)) is not { } combination || PlanPrices.Traded(combination))
        {
            return null;
        }

        return new Recommendation(
            reader.GetString(0),
            Date(reader.GetString(1)),
            combination,
            reader.IsDBNull(3) ? null : reader.GetInt32(3),
            reader.IsDBNull(4) ? null : reader.GetDouble(4),
            reader.IsDBNull(5) ? null : reader.GetDouble(5));
    }

    // One pick priced at its family's recommendation on its stock's own bars through the night, in JSON, prices as text;
    // none where the stock holds no bar on the night, no typical daily move, or a plan the recommendation cannot place.
    static async Task<string?> AlternativeAsync(SqliteConnection connection, SqliteTransaction transaction, Recommendation recommendation, string family, string ticker, DateOnly night, decimal? entry, decimal? ruleStop, decimal? target, decimal? trail, int? cap, CancellationToken cancellation)
    {
        if (ruleStop is not { } stop || cap is not { } held)
        {
            return null;
        }

        var bars = new List<EquityBrief.Core.Sweep.SweepBar>();

        await using (var command = Command(connection, transaction, BarsThrough, [("$ticker", ticker), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                bars.Add(new EquityBrief.Core.Sweep.SweepBar(Date(reader.GetString(0)), Money(reader.GetString(2)), Money(reader.GetString(3)), Money(reader.GetString(4)), reader.GetInt64(5), Money(reader.GetString(1))));
            }
        }

        if (bars.Count == 0 || bars[^1].Session != night)
        {
            return null;
        }

        var sessionAt = bars.Select((bar, at) => (bar.Session, at)).ToDictionary(pair => pair.Session, pair => pair.at);
        var series = EquityBrief.Worker.Sweep.SweepColumns.Series(new EquityBrief.Worker.Sweep.SweepName(ticker, [.. bars], [(null, null)], []), sessionAt);
        var last = series.Bars.Length - 1;

        if (last < 0 || series.Bars[last].Session != night || !(series.Atr[last] is var typical && typical > 0))
        {
            return null;
        }

        var levels = PlanPointTest.Walker.LevelsAt(series, last);
        var close = Statistic.FromPrice(series.Bars[last].Close);
        var factor = entry is { } bought && bought > 0m ? close / Statistic.FromPrice(bought) : 1;
        var ruleSale = family == DipRule.Name
            ? PlanPoints.DipSale
            : new PlanSale(target is { } aim ? Statistic.FromPrice(aim) * factor : null, trail is { } distance ? Statistic.FromPrice(distance) * factor : null, []);
        var average = series.Sma20[last];

        static string? Text(double? value) => value is { } stated ? Statistic.ToPrice(stated).ToString(CultureInfo.InvariantCulture) : null;

        // A recommendation the stock's levels cannot place tonight is stored with why, so its card can say so: a zone the
        // levels plan does not draw, and otherwise a plan whose prices do not stand.
        if (PlanPrices.Of(recommendation.Combination, close, new PlanLevels(levels.Zones, levels.Staged, levels.Bands), double.IsNaN(average) ? null : average, typical, Statistic.FromPrice(stop) * factor, ruleSale, held) is not { } price)
        {
            var zone = PlanPoints.Zones.ToList().IndexOf(recommendation.Combination.Entry);

            return JsonSerializer.Serialize(new
            {
                combination = recommendation.Combination.Words,
                unplaced = zone >= 0 && zone >= levels.Zones.Count ? "zone" : "plan",
                close = Text(close),
                cap = held,
                from = EquityBrief.Core.History.LongLedger.StandingFrom.Year,
                through = recommendation.Through.Year,
                fills = recommendation.Fills,
                edge = recommendation.Edge,
                traded = recommendation.Traded,
                run = recommendation.Run,
            });
        }

        return JsonSerializer.Serialize(new
        {
            combination = price.Combination,
            close = Text(close),
            buy = Text(price.Buy),
            window = price.Window,
            stop = Text(price.Stop),
            target = Text(price.Target),
            staged = price.Staged.Select(level => Text(level)).ToArray(),
            trail = Text(price.Trail),
            bounce = price.RsiAbove is not null,
            cap = price.Cap,
            from = EquityBrief.Core.History.LongLedger.StandingFrom.Year,
            through = recommendation.Through.Year,
            fills = recommendation.Fills,
            edge = recommendation.Edge,
            traded = recommendation.Traded,
            run = recommendation.Run,
        });
    }

    public static string Detail(IReadOnlyList<IndexCards> indices) =>
        string.Join("; ", indices.Select(index => index.Fault is null
            ? FormattableString.Invariant($"{index.Cards} card(s) on the {NameOf(index.Index)}")
            : $"the {NameOf(index.Index)}'s cards not computed tonight: {index.Fault}"));

    // One index's cards: each stock a family listed and each stock its book bought, in the page's order.
    async Task<int> IndexAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, CancellationToken cancellation)
    {
        var large = index == IndexFamilies.LargeIndex;
        var picks = await PicksAsync(connection, transaction, large ? LargePicks : IndexPicks, index, night, cancellation);

        // On the S&P 400 or 600 the night's settings name the live rule it read each family by: where that names the
        // sector heavyweights, the buys are that rule's own book's, and the index's own book's otherwise.
        // see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step
        var indexNight = large ? (null, 0d, null) : await IndexNightAsync(connection, transaction, index, night, cancellation);
        var liveBook = large ? null : LiveCandidateOf(indexNight.Settings, Heavyweights);
        var bought = liveBook is null
            ? await BoughtAsync(connection, transaction, large ? LargeHeavyweights : IndexHeavyweights, index, night, cancellation)
            : await BoughtAsync(connection, transaction, LiveHeavyweights, index, night, cancellation, liveBook);

        // On the S&P 500, the fundamentals-first family's picks, which the index families' step lists there under its own
        // rows.
        // see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point
        var indexPicks = large ? await PicksAsync(connection, transaction, IndexPicks, index, night, cancellation) : [];

        // The short-term dip's picks on every index, which its own step lists last among the swing families.
        // see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
        var dipPicks = await PicksAsync(connection, transaction, DipPicks, index, night, cancellation);

        // From the operator's order of 2026-11-14 the stocks a setup's rules met again while a trade holds them.
        // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
        var heldAgain = await HeldAgainAsync(connection, transaction, large ? LargeHeldAgain : IndexHeldAgain, index, night, cancellation);

        if (picks.Count == 0 && bought.Count == 0 && indexPicks.Count == 0 && dipPicks.Count == 0 && heldAgain.Count == 0)
        {
            return 0;
        }

        var sectors = await SectorsAsync(connection, transaction, cancellation);
        var ranks = await RanksAsync(connection, transaction, index, night, sectors, cancellation);
        var (breadth, floor, indexSettings) = !large ? indexNight : indexPicks.Count == 0 ? (null, 0d, null) : await IndexNightAsync(connection, transaction, index, night, cancellation);
        var scores = new IndexScores();
        var written = 0;

        // On the S&P 500, the change an approval stored for the breakout or the drift, which its card names in the record's
        // place as an S&P 400's or 600's does.
        // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
        var largeSettings = large ? await IndexFamilies.StoredSettingsAsync(connection, index, cancellation, transaction) : null;

        string? Approved(string family) =>
            large
                ? largeSettings!.TryGetValue(family, out var stood) && stood.Hooks.Count > 0 ? stood.Words() : null
                : ApprovedOf(indexSettings, family);

        // On the S&P 400 or 600 the words of the live rule the night read a family's list by, none where it read the
        // family by its provisional rule or a stored setting.
        string? Live(string family) => large ? null : LiveWordsOf(indexSettings, family);

        foreach (var pick in picks)
        {
            var live = Live(pick.Family);
            var plan = large
                ? await LargePlanAsync(connection, transaction, pick, night, cancellation)
                : await IndexPlanAsync(connection, transaction, index, pick, night, indexSettings, cancellation);
            var market = large
                ? await LargeMarketAsync(connection, transaction, pick.Ticker, night, true, cancellation)
                : live is null
                    ? new MarketReading(breadth, floor, true)
                    : await LiveMarketAsync(connection, transaction, index, pick, night, breadth, floor, cancellation);
            var score = await ScorePartAsync(connection, transaction, index, pick.Family, pick.Ticker, scores, cancellation, live, plan.Target is not null);

            written += await WriteAsync(connection, transaction, index, night, pick.Family, pick.Ticker, pick.Place, plan, market, sectors, ranks, null, cancellation, score, Approved(pick.Family), live);
        }

        // Each stock a setup's rules met again while a trade holds it: a card as a pick's, its plan as its rule would have made
        // it tonight, marked with the setup, night and index of the trade holding it, at no place on any list.
        foreach (var (pick, held) in heldAgain)
        {
            var live = Live(pick.Family);
            var plan = large
                ? await LargePlanAsync(connection, transaction, pick, night, cancellation)
                : await IndexPlanAsync(connection, transaction, index, pick, night, indexSettings, cancellation);
            var market = large
                ? await LargeMarketAsync(connection, transaction, pick.Ticker, night, true, cancellation)
                : new MarketReading(breadth, floor, true);
            var score = await ScorePartAsync(connection, transaction, index, pick.Family, pick.Ticker, scores, cancellation, live, plan.Target is not null);

            written += await WriteAsync(connection, transaction, index, night, pick.Family, pick.Ticker, 0, plan, market, sectors, ranks, null, cancellation, score, Approved(pick.Family), live, held);
        }

        // The fundamentals-first family's picks on the S&P 500, which the index families' step lists, each with the score's
        // part the tester fits for it there.
        foreach (var pick in indexPicks)
        {
            var plan = await IndexPlanAsync(connection, transaction, index, pick, night, indexSettings, cancellation);
            var score = await ScorePartAsync(connection, transaction, index, pick.Family, pick.Ticker, scores, cancellation, hasTarget: plan.Target is not null);

            written += await WriteAsync(connection, transaction, index, night, pick.Family, pick.Ticker, pick.Place, plan, new MarketReading(breadth, floor, true), sectors, ranks, null, cancellation, score);
        }

        // The dip's picks, each on its own plan at the listing close with its stop and its time limit, the gates its rule
        // reads in its words, and the index's breadth against its floor as the night read it, a check the dip does not
        // read, its own market setting being none while it is provisional.
        foreach (var pick in dipPicks)
        {
            var plan = await DipPlanAsync(connection, transaction, index, pick, night, cancellation);
            var score = await ScorePartAsync(connection, transaction, index, pick.Family, pick.Ticker, scores, cancellation, hasTarget: plan.Target is not null);
            var market = large
                ? await LargeMarketAsync(connection, transaction, pick.Ticker, night, false, cancellation)
                : new MarketReading(breadth, floor, false);

            written += await WriteAsync(connection, transaction, index, night, pick.Family, pick.Ticker, pick.Place, plan, market, sectors, ranks, null, cancellation, score);
        }

        var place = 0;

        // The most holdings the book can hold, its leaders in each of the eleven sectors, over which a holding with no
        // stop is sized: a live rule's own leaders, the index's provisional book's where the rule states none.
        // see: A holding with no stop is sized at an equal share of the account across the most holdings its book can hold
        var leaders = large ? HeavyweightRule.Live.Leaders : EquityBrief.Worker.Indices.IndexHeavyweights.Provisional.Leaders;

        if (liveBook is not null && await ScalarAsync(connection, Registered, [("$candidate", liveBook)], cancellation, transaction) is string stood
            && CandidateEvaluator.Read(stood).TryGetValue(IndexHeavyweightCandidate.LeadersParameter, out var stated) && stated >= 1)
        {
            leaders = (int)stated;
        }

        var holdings = GicsSectors.Eleven.Count * leaders;

        foreach (var buy in bought)
        {
            // From the operator's order of 2026-11-14 the stop the book places under its buy and the price it takes profit at.
            // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
            var exit = BookExits.Of(Core.Families.HeavyweightRule.Name, index);
            var exits = buy.Entry is { } bookBuy ? await PlanTrades.BookExitAsync(connection, transaction, buy.Ticker, night, bookBuy, exit, cancellation) : null;
            var plan = new Plan(buy.Entry, exits is { } placed ? Statistic.ToPrice(placed.Stop) : null, exits?.TakeProfit is { } taking ? Statistic.ToPrice(taking.Price) : null, null, [FormattableString.Invariant($"it led {buy.Sector} at the rebalance of {night:yyyy-MM-dd}, its trend and its beta passing")])
            {
                TakeProfitFrom = exits?.TakeProfit is { } from ? exit.Half ? TakeProfit.StoredHalf(exit.Multiple) : TakeProfit.Stored(from) : null,
            };
            var market = large
                ? await LargeMarketAsync(connection, transaction, buy.Ticker, night, false, cancellation)
                : new MarketReading(breadth, floor, false);

            written += await WriteAsync(connection, transaction, index, night, Heavyweights, buy.Ticker, ++place, plan, market, sectors, ranks, holdings, cancellation, live: Live(Heavyweights));
        }

        return written;
    }

    // A card's plan: its buy, its stop and target where the rule sets them, the trail a trailing rule raises its stop by,
    // the sessions it is held for at most where it caps them, and the gates its first line names.
    sealed record Plan(decimal? Entry, decimal? Stop, decimal? Target, int? Cap, IReadOnlyList<string> Gates, decimal? Trail = null)
    {
        // From the operator's order of 2026-11-14 where a book's take-profit came from, its target being that price.
        public string? TakeProfitFrom { get; init; }
    }

    sealed record Pick(string Ticker, string Family, int Place);

    sealed record Bought(string Ticker, string Sector, decimal? Entry);

    // A rule standing at a change an approval set is not the rule its stored record replayed, so its card reads no
    // record and carries the change's words in its place. A family its night read by its live rule on the S&P 400 or 600
    // reads the stored record only where that record replayed the live rule, its words the rule's own, and none otherwise,
    // so a record stored before the rule's replay is never drawn under it; and one read there by its provisional rule
    // only where the record replayed the provisional rule, so a frozen rule's record is never drawn on a card its night
    // drew by the provisional rule.
    // see: An approved change is applied by the night's own build on the index it was approved on alone
    // see: A frozen rule on the S&P 400 or 600 is replayed at its own settings by its sweep's own code, and its card draws that record alone
    async Task<int> WriteAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, string family, string ticker, int place, Plan plan, MarketReading market, IReadOnlyDictionary<string, string> sectors, IReadOnlyList<SectorPlace> ranks, int? bookHoldings, CancellationToken cancellation, ScorePart? score = null, string? approved = null, string? live = null, string? heldAgain = null)
    {
        var named = NameOf(index);
        var words = WordsOf(family);
        var (state, dollarVolume, value) = await ReadingAsync(connection, transaction, index, ticker, night, cancellation);
        var quarters = await QuartersAsync(connection, transaction, ticker, night, cancellation);
        var sector = sectors.GetValueOrDefault(ticker);
        var stored = approved is null ? await RecordAsync(connection, transaction, index, family, cancellation) : null;
        var replays = live ?? (index == IndexFamilies.LargeIndex ? null : RuleReplay.ProvisionalWords(family));
        var record = replays is null || string.Equals(stored?.Rule, replays, StringComparison.Ordinal) ? stored : null;
        var held = record is null ? null : RuleRecordFigures.HeldBy(record.EndedBy, settings.HeldShare);
        var report = await ReportAsync(connection, transaction, ticker, night, cancellation);
        var noStop = plan.Stop is null;
        double? trip = plan.Entry is not { } buy
            ? null
            : noStop
                ? TradeCost.InPercent(value, buy, buy)
                : plan.Stop is { } stop && buy > stop ? TradeCost.InRisk(value, buy, stop, buy) : null;

        CardLine[] lines =
        [
            CardLines.Trend(words, named, plan.Gates),
            CardLines.Business(CardLines.Business(quarters, night, sector) with { Kind = await KindAsync(connection, transaction, ticker, cancellation) }, state, settings),
            CardLines.Market(market, sector is null ? null : ranks.FirstOrDefault(rank => rank.Sector == sector), named, settings),
            CardLines.Earnings(report, held, plan.Cap, settings),
            CardLines.Cost(dollarVolume, trip, noStop, index == IndexFamilies.LargeIndex, settings),
        ];

        await ExecuteAsync(connection, transaction, InsertCard,
        [
            ("$index", index),
            ("$night", Stamp(night)),
            ("$family", family),
            ("$ticker", ticker),
            ("$place", place),
            ("$entry", Price(plan.Entry)),
            ("$stop", Price(plan.Stop)),
            ("$target", Price(plan.Target)),
            ("$rule", FormattableString.Invariant($"The {words} on the {named}")),
            ("$settings", settings.Json()),
            ("$lines", LinesJson(lines)),
            ("$record", record is null ? DBNull.Value : RecordJson(record, held)),
            ("$sector", (object?)sector ?? DBNull.Value),
            ("$trail", Price(plan.Trail)),
            ("$cap", plan.Cap is { } cap ? (object)cap : DBNull.Value),
            ("$round_trip", Price(RoundTrip(value, plan.Entry))),
            ("$book_holdings", bookHoldings is { } most ? (object)most : DBNull.Value),
            ("$hits", HitsJson(await HitsAsync(connection, transaction, ticker, night, plan, cancellation))),
            ("$score_rank", score?.Rank is { } rank ? (object)rank : DBNull.Value),
            ("$similar", score?.Similar is { } similar ? similar.Json() : DBNull.Value),
            ("$approved", (object?)approved ?? DBNull.Value),
            ("$plan", await TradedPlanAsync(connection, transaction, index, family, ticker, night, cancellation) is { } traded ? traded : DBNull.Value),
            ("$take_profit_from", (object?)plan.TakeProfitFrom ?? DBNull.Value),
            ("$held_again", (object?)heldAgain ?? DBNull.Value),
        ], cancellation);

        return 1;
    }

    static async Task<string?> TradedPlanAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string family, string ticker, DateOnly night, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, TradedPlanOn, [("$index", index), ("$family", family), ("$ticker", ticker), ("$night", Stamp(night))]);

        return await command.ExecuteScalarAsync(cancellation) as string;
    }

    // The words of the change an approval set for a family on an S&P 400 or 600 night, as the night's settings state them.
    public static string? ApprovedOf(JsonElement? settings, string family) =>
        settings is { } read && read.TryGetProperty("approved", out var approved) && approved.ValueKind == JsonValueKind.Object
            && approved.TryGetProperty(family, out var change) && change.GetString() is { Length: > 0 } words
                ? words
                : null;

    // The words of the live rule an S&P 400 or 600 night read a family's list by, as the night's settings state them; none
    // where the night read the family by its provisional rule or a stored setting.
    public static string? LiveWordsOf(JsonElement? settings, string family) => LiveOf(settings, family, "words");

    // The registered name of that live rule, which its own book's rows carry.
    public static string? LiveCandidateOf(JsonElement? settings, string family) => LiveOf(settings, family, "candidate");

    static string? LiveOf(JsonElement? settings, string family, string field)
    {
        if (settings is not { } read || !read.TryGetProperty("live", out var live) || live.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var rule in live.EnumerateArray())
        {
            if (rule.TryGetProperty("family", out var named) && named.GetString() == family
                && rule.TryGetProperty(field, out var value) && value.GetString() is { Length: > 0 } stated)
            {
                return stated;
            }
        }

        return null;
    }

    // The live rule's name an S&P 400 or 600 night's stored settings name for a family, read by a component holding the
    // settings' text.
    public static string? LiveCandidateOf(string? settings, string family)
    {
        if (settings is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(settings);

        return LiveCandidateOf(document.RootElement.Clone(), family);
    }

    // A card's rank under its index's learned score, none until the score has passed the tester on the index, and its
    // part of setups like the pick, none for a family no score reaches.
    sealed record ScorePart(int? Rank, CardSimilar? Similar);

    // What an index's cards read of the learned score, each read once an index a night: the newest run, each family's
    // score and whether it passed, the members' readings tonight, and each family's finished setups the rule passed.
    sealed class IndexScores
    {
        public bool RunRead;

        public string? Run;

        public Dictionary<string, (RidgeModel? Model, bool Passed)> Families { get; } = new(StringComparer.Ordinal);

        public Func<string, IReadOnlyList<double?>?>? Readings;

        public Dictionary<string, IReadOnlyList<SimilarSetup>> Setups { get; } = new(StringComparer.Ordinal);

        // The rule each family's earliest setup on the index was read under, none where the ledger holds none.
        public Dictionary<string, string?> EarliestRules { get; } = new(StringComparer.Ordinal);
    }

    // The score's part of a pick's card: where the score has passed the tester on the index, the pick's rank among the
    // setups it learned on there; and the setups like the pick under its rule, matched on the readings weighing most in
    // the index's current score, or why none were matched. A part that cannot be read is named on the card and the
    // card is written regardless. A family its night read by its live rule on the S&P 400 or 600 is matched only where the
    // setup ledger's history on the index stands under that rule, its earliest setup read under the rule's own words,
    // and otherwise says the setups like it wait for the next history build under the rule.
    // see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index
    // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
    async Task<ScorePart?> ScorePartAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string family, string ticker, IndexScores scores, CancellationToken cancellation, string? live = null, bool hasTarget = true)
    {
        if (!ScoreProcedures.Reaches(index, family))
        {
            return null;
        }

        try
        {
            if (!scores.RunRead)
            {
                scores.Run = await ScalarAsync(connection, NewestLoopRun, [("$index", index)], cancellation, transaction) as string;
                scores.RunRead = true;
            }

            if (!scores.Families.TryGetValue(family, out var held))
            {
                var parameters = scores.Run is null ? null : await ScalarAsync(connection, ScoreOf, [("$run", scores.Run), ("$family", family)], cancellation, transaction) as string;
                var passed = scores.Run is not null && Convert.ToInt64(await ScalarAsync(connection, ScorePassed, [("$run", scores.Run), ("$family", family), ("$prefix", ScoreProcedures.ProposalPrefix + "%")], cancellation, transaction), CultureInfo.InvariantCulture) > 0;

                held = (parameters is null ? null : RidgeModel.Parse(parameters), passed);
                scores.Families[family] = held;
            }

            if (held.Model is not { } model)
            {
                return new ScorePart(null, new CardSimilar(Unmatched: "no score has been fitted for this rule on this index yet; the walk-forward tester fits it"));
            }

            scores.Readings ??= await new SetupLedger(clock, databaseFile).ReadingsTonightAsync(index, cancellation);

            if (scores.Readings(ticker) is not { } readings)
            {
                return new ScorePart(null, new CardSimilar(Unmatched: "the pick's readings could not be read tonight"));
            }

            int? rank = held.Passed && model.Score(readings) is { } value ? model.Rank(index, value) : null;
            var matched = SimilarSetups.Readings(model);
            string[] columns = [.. matched.Select(reading => LedgerReadings.All[reading].Column)];

            if (matched.FirstOrDefault(reading => readings[reading] is null, -1) is var missing and >= 0)
            {
                return new ScorePart(rank, new CardSimilar(Unmatched: $"the pick holds no {LedgerReadings.All[missing].Column} reading tonight, which the match reads"));
            }

            if (live is not null)
            {
                if (!scores.EarliestRules.TryGetValue(family, out var earliest))
                {
                    earliest = await ScalarAsync(connection, EarliestSetupRule, [("$index", index), ("$family", family)], cancellation, transaction) as string;
                    scores.EarliestRules[family] = earliest;
                }

                if (!string.Equals(earliest, live, StringComparison.Ordinal))
                {
                    return new ScorePart(rank, new CardSimilar(Unmatched: LedgerWaits));
                }
            }

            if (!scores.Setups.TryGetValue(family, out var setups))
            {
                setups = await RulesSetupsAsync(connection, transaction, index, family, columns, live, cancellation);
                scores.Setups[family] = setups;
            }

            return SimilarSetups.Match(setups, ticker, [.. matched.Select(reading => readings[reading]!.Value)], columns, SetupChance.FormOf(LikeSetups.IsBook(family), hasTarget)) is { } part
                ? new ScorePart(rank, new CardSimilar(part.Readings, part.Count, part.MedianDistance, part.Mean, part.Low, part.High, part.RuleMean, part.RuleSetups).WithChance(part.Chance))
                : new ScorePart(rank, new CardSimilar(Unmatched: FormattableString.Invariant($"fewer than {SimilarSetups.Fewest} of the rule's {setups.Count} finished setups on this index could be matched")));
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            return new ScorePart(null, new CardSimilar(Unmatched: "the score fitted to past setups could not be read tonight: " + IndexFamilies.Cause(failure)));
        }
    }

    // Every finished setup the rule's own setting passed on an index, each with its session's place among the sessions
    // the ledger read and the readings matched on; under a live rule, those whose pass was read under it alone.
    internal static async Task<IReadOnlyList<SimilarSetup>> RulesSetupsAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string family, IReadOnlyList<string> columns, string? live, CancellationToken cancellation)
    {
        var sessions = new Dictionary<string, int>(StringComparer.Ordinal);

        await using (var command = Command(connection, transaction, SessionsRead, [("$index", index), ("$family", family)]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                sessions[reader.GetString(0)] = sessions.Count;
            }
        }

        var setups = new List<SimilarSetup>();

        await using (var command = Command(connection, transaction, RulesSetups(columns, live is not null), live is null ? [("$index", index), ("$family", family)] : [("$index", index), ("$family", family), ("$rule", live)]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                var edge = reader.GetDouble(2);
                double? result = reader.IsDBNull(3) ? null : reader.GetDouble(3);
                var form = SetupChance.FormOf(LikeSetups.IsBook(family), !reader.IsDBNull(6));

                setups.Add(new SimilarSetup(
                    reader.GetString(0),
                    sessions.TryGetValue(reader.GetString(1), out var place) ? place : -1,
                    [.. Enumerable.Range(0, columns.Count).Select(at => reader.GetDouble(10 + at))],
                    edge,
                    LikeSetups.AfterCost(
                        form,
                        result,
                        reader.IsDBNull(4) ? null : reader.GetDouble(4),
                        Statistic.FromPrice(Money(reader.GetString(7))),
                        Statistic.FromPrice(Money(reader.GetString(8))),
                        reader.IsDBNull(9) ? null : reader.GetDouble(9)),
                    SetupChance.WonOf(form, reader.IsDBNull(5) ? null : reader.GetString(5), result, edge)));
            }
        }

        return setups;
    }

    const string ReactionMoves = "SELECT move_pct FROM earnings_reaction WHERE ticker = $ticker AND reaction_session <= $night ORDER BY report_date;";

    const string NightClose = "SELECT close FROM bar WHERE ticker = $ticker AND session_date = $night;";

    const string NightTypicalMove = "SELECT value FROM indicator WHERE ticker = $ticker AND session_date = $night AND name = $name;";

    const string DeclaredExDates = "SELECT event_date FROM calendar WHERE ticker = $ticker AND kind = $kind AND event_date > $night ORDER BY event_date;";

    const string DividendKeptOf = @"
        SELECT forward_rate, last_ex_date, by_year FROM dividend_reading
        WHERE ticker = $ticker AND fetched_at = (SELECT MAX(fetched_at) FROM dividend_reading WHERE ticker = $ticker);
    ";

    // The newest fundamentals fetch's copy and its newest filing, whose dividend part stands in where the quarters fetch
    // has kept none, the copy's read over the filing's as the facts file reads them.
    const string DividendFetchedOf = @"
        SELECT (SELECT payload FROM fundamentals_snapshot WHERE ticker = $ticker ORDER BY fetched_at DESC LIMIT 1),
               (SELECT payload FROM fundamentals WHERE ticker = $ticker ORDER BY filing_date DESC LIMIT 1);
    ";

    // The stored closes to the night, adjusted and raw, whose ratio steps on each ex-dividend date.
    const string ClosesOf = @"
        SELECT session_date, close, raw_close FROM bar
        WHERE ticker = $ticker AND session_date <= $night AND raw_close IS NOT NULL
        ORDER BY session_date;
    ";

    // What could hit the trade before it ends, from the stored reactions, the night's close and typical move, the
    // calendar's declared ex-dates, the dividend the quarters fetch kept or the newest fundamentals fetch filed, and the
    // market events table.
    // see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars
    static async Task<CardHits> HitsAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, Plan plan, CancellationToken cancellation)
    {
        var moves = new List<double>();
        var declared = new List<DateOnly>();
        DividendKept? kept = null;

        await using (var command = Command(connection, transaction, ReactionMoves, [("$ticker", ticker), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                moves.Add(reader.GetDouble(0));
            }
        }

        await using (var command = Command(connection, transaction, DeclaredExDates, [("$ticker", ticker), ("$kind", CalendarFetcher.ExDividend), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                declared.Add(Date(reader.GetString(0)));
            }
        }

        await using (var command = Command(connection, transaction, DividendKeptOf, [("$ticker", ticker)]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            if (await reader.ReadAsync(cancellation))
            {
                using var years = JsonDocument.Parse(reader.GetString(2));

                kept = new DividendKept(
                    MoneyOrNone(reader, 0),
                    reader.IsDBNull(1) ? null : Date(reader.GetString(1)),
                    [.. years.RootElement.EnumerateArray().Select(year => new DividendsInYear(year.GetProperty("year").GetInt32(), year.GetProperty("count").GetInt32()))]);
            }
        }

        // A kept dividend paying whose years hold no whole one that paid is read at the payments a year its bars' steps show.
        if (kept is { ForwardRate: > 0m, LastExDate: not null } paying && !CardHitsReading.WholeYearPaid(night, paying))
        {
            kept = paying with { PaymentsAYear = CardHitsReading.PaymentsAYear(await ClosesAsync(connection, transaction, ticker, night, cancellation)) };
        }

        kept ??= await DividendFetchedAsync(connection, transaction, ticker, night, cancellation);

        decimal? close = null;
        double? typical = null;

        if (await ScalarAsync(connection, NightClose, [("$ticker", ticker), ("$night", Stamp(night))], cancellation, transaction) is string closed)
        {
            close = Money(closed);
        }

        if (await ScalarAsync(connection, NightTypicalMove, [("$ticker", ticker), ("$night", Stamp(night)), ("$name", IndicatorSeries.Atr14)], cancellation, transaction) is double move)
        {
            typical = move;
        }

        return CardHitsReading.Read(night, plan.Cap, CardHitsReading.Reactions(moves, close, typical, plan.Entry, plan.Stop), declared, kept, plan.Entry, plan.Stop, declaredSessions: CalendarFetcher.DividendSessions);
    }

    // The dividend the newest fundamentals fetch files, for a company whose dividend the quarters fetch has not kept: a
    // rate of nothing as a company paying none, and a rate and its ex-date only where the bars' steps show how many it
    // pays a year, since the part files no count. None otherwise, so a hold past the calendar's sessions stays unread.
    static async Task<DividendKept?> DividendFetchedAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, CancellationToken cancellation)
    {
        var filed = false;
        decimal? rate = null;
        DateOnly? exDate = null;

        await using (var command = Command(connection, transaction, DividendFetchedOf, [("$ticker", ticker)]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            if (await reader.ReadAsync(cancellation))
            {
                foreach (var column in new[] { 0, 1 })
                {
                    if (filed || reader.IsDBNull(column))
                    {
                        continue;
                    }

                    using var payload = JsonDocument.Parse(reader.GetString(column));

                    if (payload.RootElement.TryGetProperty("dividend", out var part) && part.ValueKind == JsonValueKind.Object)
                    {
                        filed = true;
                        rate = part.TryGetProperty("forwardAnnualRate", out var forward) && forward.ValueKind == JsonValueKind.String ? Money(forward.GetString()!) : null;
                        exDate = part.TryGetProperty("exDividendDate", out var ex) && ex.ValueKind == JsonValueKind.String ? Date(ex.GetString()!) : null;
                    }
                }
            }
        }

        if (rate is not { } paid)
        {
            return null;
        }

        if (paid <= 0m)
        {
            return new DividendKept(0m, null, []);
        }

        if (exDate is null)
        {
            return null;
        }

        return CardHitsReading.PaymentsAYear(await ClosesAsync(connection, transaction, ticker, night, cancellation)) is { } payments ? new DividendKept(paid, exDate, []) { PaymentsAYear = payments } : null;
    }

    static async Task<IReadOnlyList<(DateOnly Session, decimal Close, decimal RawClose)>> ClosesAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, CancellationToken cancellation)
    {
        var closes = new List<(DateOnly Session, decimal Close, decimal RawClose)>();

        await using var command = Command(connection, transaction, ClosesOf, [("$ticker", ticker), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            closes.Add((Date(reader.GetString(0)), Money(reader.GetString(1)), Money(reader.GetString(2))));
        }

        return closes;
    }

    // What could hit the trade as a card stores it.
    static string HitsJson(CardHits hits) => JsonSerializer.Serialize(new
    {
        through = Stamp(hits.HoldThrough),
        reactions = new
        {
            count = hits.Reactions.Count,
            medianTypical = hits.Reactions.MedianTypical,
            medianRisks = hits.Reactions.MedianRisks,
            pastTheStop = hits.Reactions.PastTheStop,
        },
        dividend = hits.Dividend is { } dividend
            ? new
            {
                date = Stamp(dividend.Date),
                declared = dividend.Declared,
                amount = dividend.Amount?.ToString(CultureInfo.InvariantCulture),
                inRisks = dividend.InRisks,
                inPercent = dividend.InPercent,
            }
            : null,
        dividendUnread = hits.DividendUnread,
        events = hits.Events.Select(one => new { date = Stamp(one.Date), name = one.Name, source = one.Source }),
        pastTheTable = hits.PastTheTable,
    });

    // The lines as a card stores them.
    public static string LinesJson(IReadOnlyList<CardLine> lines) =>
        JsonSerializer.Serialize(lines.Select(line => new { line = line.Number, name = line.Name, verdict = line.Mark, words = line.Words }));

    // A rule's record as a card read it.
    sealed record Record(string Rule, int Trades, double? Won, double? Average, string Unit, int? MedianSessions, IReadOnlyList<int> EndedBy, double? WorstClose, string From, string Through, string Membership);

    string RecordJson(Record record, int? held) => JsonSerializer.Serialize(new
    {
        rule = record.Rule,
        trades = record.Trades,
        won = record.Won,
        average = record.Average,
        unit = record.Unit,
        medianSessions = record.MedianSessions,
        heldSessions = held,
        heldShare = settings.HeldShare,
        worstClose = record.WorstClose,
        from = record.From,
        through = record.Through,
        membership = record.Membership,
    });

    static async Task<IReadOnlyList<Pick>> PicksAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, string index, DateOnly night, CancellationToken cancellation)
    {
        var picks = new List<Pick>();

        await using var command = Command(connection, transaction, sql, [("$index", index), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            picks.Add(new Pick(reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
        }

        return picks;
    }

    // The stocks a setup's rules met again while a trade holds them, each with the trade holding it in JSON, its setup, night
    // and index, the index its own list's where the row names none.
    static async Task<IReadOnlyList<(Pick Pick, string Held)>> HeldAgainAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, string index, DateOnly night, CancellationToken cancellation)
    {
        var held = new List<(Pick, string)>();

        await using var command = Command(connection, transaction, sql, [("$index", index), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            held.Add((
                new Pick(reader.GetString(0), reader.GetString(1), 0),
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    family = reader.GetString(2),
                    night = reader.IsDBNull(3) ? null : reader.GetString(3),
                    index = reader.IsDBNull(4) ? index : reader.GetString(4),
                })));
        }

        return held;
    }

    static async Task<IReadOnlyList<Bought>> BoughtAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, string index, DateOnly night, CancellationToken cancellation, string? candidate = null)
    {
        var bought = new List<Bought>();

        await using var command = Command(connection, transaction, sql, candidate is null ? [("$index", index), ("$night", Stamp(night))] : [("$index", index), ("$night", Stamp(night)), ("$candidate", candidate)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            bought.Add(new Bought(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : Money(reader.GetString(2))));
        }

        return bought;
    }

    // An S&P 500 pick's plan: the pullback's off the swing filter's row, on the plan its trade gate read, and every other
    // family's off its own row, a trailing family's with no target; its gates named by their stored reasons.
    async Task<Plan> LargePlanAsync(SqliteConnection connection, SqliteTransaction transaction, Pick pick, DateOnly night, CancellationToken cancellation)
    {
        var cap = SetupFamilies.Named(pick.Family)?.CapSessions;

        if (pick.Family == SetupFamilies.Pullback)
        {
            await using var command = Command(connection, transaction, GateRow, [("$night", Stamp(night)), ("$ticker", pick.Ticker)]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (!await reader.ReadAsync(cancellation))
            {
                return new Plan(null, null, null, cap, []);
            }

            var gates = FamilyRule.GatesOf(reader.GetString(5));
            var clear = gates.FirstOrDefault(gate => gate.Name == "trade")?.Values.GetValueOrDefault("input") == "clear";

            return new Plan(
                MoneyOrNone(reader, 0),
                MoneyOrNone(reader, clear ? 3 : 1),
                MoneyOrNone(reader, clear ? 4 : 2),
                cap,
                [.. gates.Select(gate => $"{gate.Name}, {gate.Reason}")]);
        }

        await using (var command = Command(connection, transaction, FamilyRow, [("$night", Stamp(night)), ("$ticker", pick.Ticker), ("$family", pick.Family)]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            if (await reader.ReadAsync(cancellation))
            {
                // A trailing rule raises its stop by the plan's own distance, the buy less its first stop.
                var (entry, stop) = (MoneyOrNone(reader, 0), MoneyOrNone(reader, 1));

                return new Plan(
                    entry,
                    stop,
                    MoneyOrNone(reader, 2),
                    cap,
                    [.. FamilyRule.GatesOf(reader.GetString(3)).Select(gate => $"{gate.Name}, {gate.Reason}")],
                    SetupFamilies.Named(pick.Family) is { Trails: true } && entry is { } buy && stop is { } floor ? buy - floor : null);
            }
        }

        return new Plan(null, null, null, cap, []);
    }

    // A dip pick's plan as its step stored it: bought on the listing close's plan at the next open, its stop that many
    // typical moves under, no target, held to its time limit; and the gates its rule reads, in its own words, the report's
    // naming the next date on file or saying the stored calendar holds none. From 22.3 the rule is the one the night's
    // settings name, its card's, the provisional rule's where none is named.
    // see: A dip rule is registered as the family on its index and kept by the dip's own step alone
    static async Task<Plan> DipPlanAsync(SqliteConnection connection, SqliteTransaction transaction, string index, Pick pick, DateOnly night, CancellationToken cancellation)
    {
        var (rule, setting) = await DipSettingAsync(connection, transaction, index, night, cancellation);

        IReadOnlyList<string> Gates(string? next) =>
        [
            "floors, those the index families read on its index",
            FormattableString.Invariant($"trend, the close above its {DipRule.TrendSessions}-session average")
                + (setting.FiftyOverLong ? FormattableString.Invariant($" with its {DipRule.FiftySessions}-session average above that") : string.Empty),
            setting.FallMoves is { } fall
                ? FormattableString.Invariant($"drop, a fall of at least {fall:0.##} typical moves over its {DipRule.DropFallSessions} sessions")
                : FormattableString.Invariant($"drop, its {DipRule.RsiSessions}-session RSI under {setting.RsiUnder:0.##}"),
            .. setting.VolumeUnder is { } volume
                ? [FormattableString.Invariant($"drop's volume, its mean under {volume:0.##} times its {DipRule.VolumeSessions}-session average")]
                : Array.Empty<string>(),
            FormattableString.Invariant($"report, none on the {setting.DropSessions} sessions to the listing nor due before its {setting.TimeLimit} sessions end")
                + (next is null or DipRule.NoReportOnFile ? ", no report on file in the stored calendar" : $", the next on file on {next}"),
            setting.Market != DipRule.MarketOff
                ? "market, its own setting, " + DipRule.MarketWordsOn(index, setting.Market)
                : rule == Dips.DipFamily.ProvisionalRule ? "market, its own setting, none while it is provisional" : "market, its own setting, none",
        ];

        await using var command = Command(connection, transaction, DipRow, [("$index", index), ("$night", Stamp(night)), ("$ticker", pick.Ticker)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return new Plan(null, null, null, null, Gates(null));
        }

        var next = FamilyRule.GatesOf(reader.GetString(4)).FirstOrDefault(gate => gate.Name == DipRule.ReportGate)?.Values.GetValueOrDefault("next");

        return new Plan(MoneyOrNone(reader, 0), MoneyOrNone(reader, 1), null, reader.IsDBNull(2) ? null : reader.GetInt32(2), Gates(next));
    }

    // The rule a dip night was drawn by on an index and its setting, as the night's settings state them; the provisional
    // rule's where the night stored none it can read.
    static async Task<(string Rule, DipSetting Setting)> DipSettingAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, DipSettingsOn, [("$index", index), ("$night", Stamp(night))]);

        if (await command.ExecuteScalarAsync(cancellation) is not string stored)
        {
            return (Dips.DipFamily.ProvisionalRule, DipRule.Provisional);
        }

        try
        {
            using var read = JsonDocument.Parse(stored);
            var root = read.RootElement;
            var rule = root.TryGetProperty("rule", out var named) && named.GetString() is { } name ? name : Dips.DipFamily.ProvisionalRule;

            return (rule, root.TryGetProperty("setting", out var shortForm) && shortForm.GetString() is { } stated && DipSetting.FromShort(stated) is { } setting ? setting : DipRule.Provisional);
        }
        catch (JsonException)
        {
            return (Dips.DipFamily.ProvisionalRule, DipRule.Provisional);
        }
    }

    // An S&P 400 or 600 pick's plan off its index's row, and its gates as the night's settings state its rule: the floors,
    // the profit gate, the market check and the family's own setting, since those rows store the rule and not its values.
    static async Task<Plan> IndexPlanAsync(SqliteConnection connection, SqliteTransaction transaction, string index, Pick pick, DateOnly night, JsonElement? settings, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, IndexFamilyRow, [("$index", index), ("$night", Stamp(night)), ("$ticker", pick.Ticker), ("$family", pick.Family)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var gates = IndexGates(settings, pick.Family);

        if (!await reader.ReadAsync(cancellation))
        {
            return new Plan(null, null, null, null, gates);
        }

        return new Plan(
            MoneyOrNone(reader, 0),
            MoneyOrNone(reader, 1),
            MoneyOrNone(reader, 2),
            reader.IsDBNull(4) ? null : reader.GetInt32(4),
            gates,
            MoneyOrNone(reader, 3));
    }

    // The gates an S&P 400 or 600 rule reads, in the words its night's settings state them: the index's floors, and the
    // provisional rule's profit gate, market check and setting, or for a family the night read by its live rule that rule
    // in its registration's words, which state its quality, its market check and every level it reads.
    // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
    public static IReadOnlyList<string> IndexGates(JsonElement? settings, string family)
    {
        if (settings is not { } read)
        {
            return [];
        }

        var gates = new List<string>();

        if (read.TryGetProperty("floors", out var floors))
        {
            gates.Add(FormattableString.Invariant($"floors, a close of at least ${floors.GetProperty("price").GetDecimal():0.##} and {floors.GetProperty("dollarVolume").GetDecimal() / 1_000_000m:0.##} million dollars a session over {floors.GetProperty("sessions").GetInt32()} sessions"));
        }

        if (LiveWordsOf(settings, family) is { } live)
        {
            gates.Add("its rule, " + live);

            if (ApprovedOf(settings, family) is { } changed)
            {
                gates.Add("its change approved on the Loop page, " + changed);
            }

            return gates;
        }

        if (read.TryGetProperty("profitGate", out var profit))
        {
            gates.Add(family == FundamentalsRule.Name
                ? FormattableString.Invariant($"profit in the index's form, the {profit.GetProperty("quarters").GetInt32()} newest quarters' net income above nothing and the newest quarter's above nothing")
                : FormattableString.Invariant($"profit, the {profit.GetProperty("quarters").GetInt32()} newest quarters' net income above nothing"));
        }

        if (read.TryGetProperty("marketFloor", out var market) && family != Heavyweights)
        {
            gates.Add(FormattableString.Invariant($"market, the index's breadth at or above {market.GetDouble():0%}"));
        }

        if (read.TryGetProperty(family, out var rule))
        {
            var words = rule.ValueKind == JsonValueKind.Object && rule.TryGetProperty("setting", out var setting) ? setting.GetString() : rule.GetString();

            if (!string.IsNullOrWhiteSpace(words))
            {
                gates.Add("its setting, " + words.Replace("|", ", ", StringComparison.Ordinal).Replace("=", " ", StringComparison.Ordinal));
            }

            if (rule.ValueKind == JsonValueKind.Object && rule.TryGetProperty("words", out var business) && business.GetString() is { Length: > 0 } stated)
            {
                gates.Add("the business, " + stated + ", closing above its 200-day average with the 50-day above it, at a pullback's buy point");
            }
        }

        if (ApprovedOf(settings, family) is { } approved)
        {
            gates.Add("its change approved on the Loop page, " + approved);
        }

        return gates;
    }

    static async Task<(double? Breadth, double Floor, JsonElement? Settings)> IndexNightAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, IndexNightRow, [("$index", index), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation) || reader.IsDBNull(1))
        {
            return (null, 0, null);
        }

        using var document = JsonDocument.Parse(reader.GetString(1));
        var settings = document.RootElement.Clone();

        return (reader.IsDBNull(0) ? null : reader.GetDouble(0), settings.TryGetProperty("marketFloor", out var floor) ? floor.GetDouble() : 0, settings);
    }

    // The market check of a pick whose family the night read by its live rule, as the night stored that rule's check on the
    // pick's own row: the index's own breadth against the floor the rule reads it at, or the S&P 500's against its floor
    // where the rule reads that; and where the rule reads none, the index's own breadth against the floor the night
    // states, a check this rule does not read. A night that stored no part of the rule reads the index's own check as
    // before.
    // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
    static async Task<MarketReading> LiveMarketAsync(SqliteConnection connection, SqliteTransaction transaction, string index, Pick pick, DateOnly night, double? breadth, double floor, CancellationToken cancellation)
    {
        if (await ScalarAsync(connection, IndexFamilyGates, [("$index", index), ("$night", Stamp(night)), ("$ticker", pick.Ticker), ("$family", pick.Family)], cancellation, transaction) is not string stored
            || FamilyRule.GatesOf(stored).FirstOrDefault(gate => gate.Name == RuleRows.Market) is not { } market)
        {
            return new MarketReading(breadth, floor, true);
        }

        double? Figure(string name) =>
            market.Values.TryGetValue(name, out var held) && double.TryParse(held, NumberStyles.Float, CultureInfo.InvariantCulture, out var read) ? read : null;

        if (market.Reason.StartsWith(IndexNightRead.LargeBreadth, StringComparison.Ordinal))
        {
            return new MarketReading(Figure("breadth"), Figure("floor") ?? floor, true, NameOf(IndexFamilies.LargeIndex));
        }

        if (!market.Reason.StartsWith(IndexNightRead.OwnBreadth, StringComparison.Ordinal))
        {
            return new MarketReading(breadth, floor, false);
        }

        return new MarketReading(Figure("breadth"), Figure("floor") ?? floor, true);
    }

    // An S&P 500 member's market gate as the swing filter stored it, its breadth and the floor it was read against.
    static async Task<MarketReading> LargeMarketAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, bool readByTheFamily, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, GateRow, [("$night", Stamp(night)), ("$ticker", ticker)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return new MarketReading(null, 0, readByTheFamily);
        }

        var market = FamilyRule.GatesOf(reader.GetString(5)).FirstOrDefault(gate => gate.Name == "market");

        return new MarketReading(
            market is not null && double.TryParse(market.Values.GetValueOrDefault("breadth"), NumberStyles.Float, CultureInfo.InvariantCulture, out var breadth) ? breadth : null,
            market is not null && double.TryParse(market.Values.GetValueOrDefault("floor"), NumberStyles.Float, CultureInfo.InvariantCulture, out var floor) ? floor : 0,
            readByTheFamily);
    }

    static async Task<(string? State, decimal? DollarVolume, decimal? Value)> ReadingAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string ticker, DateOnly night, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, ReadingRow, [("$index", index), ("$night", Stamp(night)), ("$ticker", ticker)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation)
            ? (reader.IsDBNull(0) ? null : reader.GetString(0), MoneyOrNone(reader, 1), MoneyOrNone(reader, 2))
            : (null, null, null);
    }

    // The quarters the provider's newest fetch before the night labels, each read from its filing, then its results release,
    // and otherwise not on file, the filings and the release being those stored by the night.
    // see: A pick's card reads its quarters as the pages draw them, from the filing and then the release and otherwise not on file
    static async Task<IReadOnlyList<CardQuarter>> QuartersAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, CancellationToken cancellation)
    {
        var quarters = new List<FiledIncome>();

        await using (var command = Command(connection, transaction, QuartersBefore, [("$ticker", ticker), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                if (reader.IsDBNull(1))
                {
                    continue;
                }

                quarters.Add(new FiledIncome(Date(reader.GetString(0)), Date(reader.GetString(1)), MoneyOrNone(reader, 2), MoneyOrNone(reader, 3), MoneyOrNone(reader, 4)));
            }
        }

        if (quarters.Count == 0)
        {
            return [];
        }

        var filed = new List<FiledFactRow>();

        await using (var command = Command(connection, transaction, FiledFactsBefore, [("$ticker", ticker), ("$from", Stamp(quarters.Min(quarter => quarter.PeriodEnd).AddDays(-EquityBrief.Core.Report.FiguresChecked.DaysRead))), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                filed.Add(new FiledFactRow(reader.GetString(0), Date(reader.GetString(1)), Date(reader.GetString(2)), Money(reader.GetString(3)), Date(reader.GetString(4)), reader.GetString(5), reader.GetString(6)));
            }
        }

        string? release = null;
        DateOnly? releasedOn = null;

        await using (var command = Command(connection, transaction, NewestReleaseBefore, [("$ticker", ticker), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            if (await reader.ReadAsync(cancellation) && !reader.IsDBNull(0))
            {
                using var compressed = new MemoryStream((byte[])reader.GetValue(0));
                using var unzipped = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionMode.Decompress);
                using var text = new StreamReader(unzipped, System.Text.Encoding.UTF8);

                release = await text.ReadToEndAsync(cancellation);
                releasedOn = Date(reader.GetString(1));
            }
        }

        return CardQuarters.Of(quarters, filed, release, releasedOn);
    }

    static async Task<IReadOnlyDictionary<string, string>> SectorsAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellation)
    {
        var sectors = new Dictionary<string, string>(StringComparer.Ordinal);

        await using var command = Command(connection, transaction, SectorsBefore, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            sectors[reader.GetString(0)] = reader.GetString(1);
        }

        return sectors;
    }

    const string IndustryOf = @"
        SELECT industry_group, industry, sub_industry FROM company
        WHERE ticker = $ticker
        ORDER BY fetched_at DESC
        LIMIT 1;
    ";

    // From the 24.12 correction the kind of company a member's newest filed industry names, a real estate trust, a bank or an
    // insurer, which its business line names where its cover is not read; none otherwise.
    // see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses
    static async Task<string?> KindAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, IndustryOf, [("$ticker", ticker)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation)
            ? IncomeDiagnosis.KindOf(reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2))
            : null;
    }

    // The index's sectors ranked by their members' mean return over the window to the night, each member's from its close
    // on the session the window starts on to its close on the night, a member missing either read in no sector.
    static async Task<IReadOnlyList<SectorPlace>> RanksAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, IReadOnlyDictionary<string, string> sectors, CancellationToken cancellation)
    {
        var members = new HashSet<string>(StringComparer.Ordinal);

        await using (var command = Command(connection, transaction, MembersOf, [("$index", index), ("$session", Stamp(night))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                members.Add(reader.GetString(0));
            }
        }

        if (await ScalarAsync(connection, WindowStart, [("$night", Stamp(night)), ("$back", CardLines.SectorSessions)], cancellation, transaction) is not string start)
        {
            return [];
        }

        var closes = new Dictionary<string, (decimal? From, decimal? Night)>(StringComparer.Ordinal);

        await using (var command = Command(connection, transaction, ClosesOn, [("$from", start), ("$night", Stamp(night))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var ticker = reader.GetString(0);

                if (!members.Contains(ticker))
                {
                    continue;
                }

                var close = Money(reader.GetString(2));
                var held = closes.GetValueOrDefault(ticker);

                closes[ticker] = reader.GetString(1) == start ? held with { From = close } : held with { Night = close };
            }
        }

        return CardLines.Rank(closes
            .Where(member => member.Value is { From: > 0m, Night: not null } && sectors.ContainsKey(member.Key))
            .Select(member => (sectors[member.Key], Statistic.FromRatio(member.Value.Night!.Value / member.Value.From!.Value) - 1)));
    }

    // The next report on file whose session comes after the night, the session it moves counted on the exchange's calendar.
    static async Task<ReportAhead?> ReportAsync(SqliteConnection connection, SqliteTransaction transaction, string ticker, DateOnly night, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, ReportsAfter, [("$ticker", ticker), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var date = Date(reader.GetString(0));
            var timing = (reader.IsDBNull(1) ? null : reader.GetString(1)) switch
            {
                "before" => EventTiming.Before,
                "after" => EventTiming.After,
                _ => EventTiming.Unstated,
            };
            var moves = timing == EventTiming.After ? date.AddDays(1) : date;

            // A report that moved the night or an earlier session is behind the trade, and the next one is read.
            if (moves <= night)
            {
                continue;
            }

            return new ReportAhead(date, timing, CardLines.SessionsTo(night, date, timing));
        }

        return null;
    }

    static async Task<Record?> RecordAsync(SqliteConnection connection, SqliteTransaction transaction, string index, string family, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, RecordOf, [("$index", index), ("$family", family)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        if (!await reader.ReadAsync(cancellation))
        {
            return null;
        }

        return new Record(
            reader.GetString(0),
            reader.GetInt32(1),
            reader.IsDBNull(2) ? null : reader.GetDouble(2),
            reader.IsDBNull(3) ? null : reader.GetDouble(3),
            reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetInt32(5),
            RuleRecordFigures.EndedByFrom(reader.GetString(6)),
            reader.IsDBNull(7) ? null : reader.GetDouble(7),
            reader.GetString(8),
            reader.GetString(9),
            reader.GetString(10));
    }

    async Task AppendAsync(SqliteConnection connection, string runId, DateTimeOffset startedAt, int rows, string outcome, string detail, CancellationToken cancellation, string stage = Stage) =>
        await ExecuteAsync(connection, null, AppendRun,
        [
            ("$run_id", runId),
            ("$stage", stage),
            ("$started_at", startedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$ended_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
            ("$outcome", outcome),
            ("$rows_written", rows),
            ("$detail", detail),
        ], cancellation);

    // The stage's row after a failure outside any index's cards, on a connection of its own, and none where the store will
    // not take it: recording the failure is never what stops the night.
    async Task AppendAfterAFailureAsync(string runId, DateTimeOffset startedAt, int rows, string detail, CancellationToken cancellation, string stage = Stage)
    {
        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await AppendAsync(connection, runId, startedAt, rows, NotComputed, detail, cancellation, stage);
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
        }
    }

    static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters)
    {
        var command = connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, sql, parameters);

        await command.ExecuteNonQueryAsync(cancellation);
    }

    static async Task<object?> ScalarAsync(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation, SqliteTransaction? transaction = null)
    {
        await using var command = Command(connection, transaction, sql, parameters);

        return await command.ExecuteScalarAsync(cancellation);
    }

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    static decimal Money(string stored) => decimal.Parse(stored, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);

    static decimal? MoneyOrNone(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : Money(reader.GetString(column));

    static object Price(decimal? price) => price is { } stated ? stated.ToString(CultureInfo.InvariantCulture) : DBNull.Value;

    // The round trip a share at the published table, bought and sold at the plan's buy; none where the plan states none.
    static decimal? RoundTrip(decimal? value, decimal? buy)
    {
        if (buy is not { } bought || bought <= 0m)
        {
            return null;
        }

        return TradeCost.RoundTrip(value, bought, bought);
    }
}
