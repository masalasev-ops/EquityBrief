using System.Diagnostics;
using System.Globalization;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Insiders;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Sweep;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Data.Analysts;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Sweep;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Ledger;

// One index's part of the ledger's night: the setups appended, those the live rule's own setting passes, the windows
// closed, the time it took, or the failure that left the index unwritten; from 20.8 the rows of the nights before whose
// release readings it read again; and on the S&P 400 and 600 the setups of the sessions before that their family's frozen
// live rule bought tonight, and the words naming the live rules read.
public sealed record LedgerIndex(string Index, int Setups, int LivePasses, int Closed, double Seconds, string? Fault = null, int ReleasesAgain = 0)
{
    public int BoughtSince { get; init; }

    public string? LiveRules { get; init; }
}

public sealed record LedgerOutcome(DateOnly? Session, IReadOnlyList<LedgerIndex> Indices)
{
    public int Setups => Indices.Sum(index => index.Setups);

    public int Closed => Indices.Sum(index => index.Closed);
}

// The setup ledger. After the families have drawn each index's list, the night appends every member-session a family's
// loose gates pass on each index, with the live rule's own pass beside it, its plan as prices, its readings as they
// stood and its path still open, and closes the windows of the setups the night stored before whose paths ended on the
// night's close or whose benchmark, the same plan on every member of that session the night reads, has every member's
// path ended; the same component builds the history by hand, session by session over the pulled bars merged with the store's,
// each row and its benchmark replayed to their end where the history and the store's own closes after it reach, and the
// history's rows are settled by that build alone. A reading the inputs do not reach is stored as none. A failure in one
// index's part leaves that index's rows of the night unwritten and named on the stage's row, and the step goes on; the
// stage makes no request and calls no model. A night run again replaces its own rows.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
// see: The bars the fetcher drops are kept in a table of their own that no night reads, and a setup is stored as its anchor
// see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
// see: The nightly run is arithmetic only
public sealed partial class SetupLedger : IComponent
{
    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Bar, Touch.Read),
            new StoreTouch(Store.MarketBar, Touch.Read),
            new StoreTouch(Store.Calendar, Touch.Read),
            new StoreTouch(Store.PulledBar, Touch.Read),
            new StoreTouch(Store.SplitEvent, Touch.Read),
            new StoreTouch(Store.PulledSplit, Touch.Read),
            new StoreTouch(Store.SessionMark, Touch.Read),
            new StoreTouch(Store.PulledEarnings, Touch.Read),
            new StoreTouch(Store.PulledSurprise, Touch.Read),
            new StoreTouch(Store.PulledMarketBar, Touch.Read),
            new StoreTouch(Store.PulledCompany, Touch.Read),
            new StoreTouch(Store.PulledIncome, Touch.Read),
            new StoreTouch(Store.PulledMember, Touch.Read),
            new StoreTouch(Store.PulledSnapshot, Touch.Read),
            new StoreTouch(Store.PulledHolding, Touch.Read),
            new StoreTouch(Store.ReportedQuarter, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.AnalystView, Touch.Read),
            new StoreTouch(Store.EstimateTrend, Touch.Read),
            new StoreTouch(Store.EstimateTrendNight, Touch.Read),
            new StoreTouch(Store.ShortInterest, Touch.Read),
            new StoreTouch(Store.MemberReading, Touch.Read),
            new StoreTouch(Store.SwitchReading, Touch.Read),
            new StoreTouch(Store.MarketReading, Touch.Read),
            new StoreTouch(Store.FiledFact, Touch.Read),
            new StoreTouch(Store.InsiderTrade, Touch.Read),
            new StoreTouch(Store.InsiderRead, Touch.Read),
            new StoreTouch(Store.ReleaseDocument, Touch.Read),
            new StoreTouch(Store.ReleaseReading, Touch.Read),
            new StoreTouch(Store.ReadingPin, Touch.Read),
            new StoreTouch(Store.HeavyweightNight, Touch.Read),
            new StoreTouch(Store.FamilyPick, Touch.Read),
            new StoreTouch(Store.IndexFamilyNight, Touch.Read),
            new StoreTouch(Store.IndexFamilyPick, Touch.Read),
            new StoreTouch(Store.DipPick, Touch.Read),
            new StoreTouch(Store.QualityHolding, Touch.Read),
            new StoreTouch(Store.ImprovingTrade, Touch.Read),
            new StoreTouch(Store.CandidateRegister, Touch.Read),
            new StoreTouch(Store.Setup, Touch.Read | Touch.Insert | Touch.Update | Touch.Delete),
            new StoreTouch(Store.SetupNight, Touch.Read | Touch.Insert | Touch.Delete),
            new StoreTouch(Store.LedgerSummary, Touch.Insert | Touch.Delete),
            new StoreTouch(Store.LedgerReading, Touch.Read | Touch.Insert | Touch.Update | Touch.Delete),
            new StoreTouch(Store.SessionReading, Touch.Read | Touch.Insert | Touch.Update | Touch.Delete),
            new StoreTouch(Store.SessionReadingYear, Touch.Insert | Touch.Delete),
            new StoreTouch(Store.LongMarketBar, Touch.Read),
            new StoreTouch(Store.LongFiling, Touch.Read),
            new StoreTouch(Store.LongFact, Touch.Read),
            new StoreTouch(Store.LongSetup, Touch.Read | Touch.Insert | Touch.Delete),
            new StoreTouch(Store.LongReading, Touch.Read | Touch.Insert | Touch.Delete),
            new StoreTouch(Store.LongOutlier, Touch.Insert | Touch.Delete),
            new StoreTouch(Store.DepartedSetup, Touch.Read | Touch.Insert | Touch.Delete),
            new StoreTouch(Store.DataCheck, Touch.Read),
            new StoreTouch(Store.LongSpan, Touch.Read),
            new StoreTouch(Store.Recipe, Touch.Read),
            new StoreTouch(Store.UnreliableMark, Touch.Read),
            new StoreTouch(Store.LongHolding, Touch.Read),
            new StoreTouch(Store.FilingText, Touch.Read),
            new StoreTouch(Store.RunLog, Touch.Insert),
        ],
        Feeds: []);

    public const string Stage = "ledger";

    public const string BuildStage = "ledger-build";

    public const string Ok = DecisionCards.Ok;

    public const string NotComputed = DecisionCards.NotComputed;

    public const string NightSource = "night";

    public const string HistorySource = "history";

    // The sessions a history chunk is written in one transaction over, a quarter's.
    public const int ChunkSessions = 63;

    // Every strategy's rows but those of one the operator stopped, which no night, build, count or check settles, reads or
    // removes; the names stopped are bound by the one command every statement here is made by.
    // see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
    const string Worked = "family NOT IN (SELECT value FROM json_each($stopped))";

    const string NewestSession = "SELECT MAX(session_date) FROM bar;";

    const string MarketBars = "SELECT series, session_date, close FROM market_bar WHERE series = $series AND session_date <= $night ORDER BY session_date;";

    const string PulledMarketBars = "SELECT series, session_date, close FROM pulled_market_bar WHERE series = $series AND session_date <= $night ORDER BY session_date;";

    // The newest sector the quarters step filed for each ticker, and the one the companies pull filed where the night
    // filed none.
    const string Sectors = "SELECT ticker, sector FROM company WHERE sector IS NOT NULL ORDER BY fetched_at;";

    const string PulledSectors = "SELECT ticker, sector FROM pulled_company WHERE sector IS NOT NULL;";

    // Each ticker's filer: the newest the quarters step filed for it, and the companies pull's beneath it for the
    // history, read in that order so the night's own replaces the pull's.
    const string Filers = "SELECT ticker, cik FROM company WHERE cik IS NOT NULL ORDER BY fetched_at;";

    // From 21.4 Yahoo's newest stored answer about each stock's analysts with its rating actions, and the quarters
    // fetches' trends of the current fiscal year's consensus earnings a share, for the readings the operator chose at 21.2.
    const string NewestAnalystViews = "SELECT ticker, asked_at, actions FROM analyst_view a WHERE asked_at = (SELECT MAX(asked_at) FROM analyst_view b WHERE b.ticker = a.ticker);";

    const string YearTrends = "SELECT ticker, fetched_at, eps_now, eps_thirty_days_ago FROM estimate_trend WHERE period = '0y' ORDER BY ticker, fetched_at;";

    // From 21.6 the night's own ask of each member's trend of its current fiscal year, a session a row, and FINRA's
    // settlements of each stock's short interest with the day each was published.
    // see: A new reading joins the ledger with its history where its source keeps one, and from the night it is first stored where it keeps none
    const string NightTrends = "SELECT ticker, session_date, eps_now, eps_thirty_days_ago FROM estimate_trend_night ORDER BY ticker, session_date;";

    const string ShortInterestReports = "SELECT ticker, published_on, shares_short FROM short_interest ORDER BY ticker, published_on, settlement_date;";

    const string PulledFilers = "SELECT ticker, cik FROM pulled_company WHERE cik IS NOT NULL;";

    const string FactsOfFiler = "SELECT concept, period_start, period_end, dollars, filed, form, accession FROM filed_fact WHERE cik = $cik;";

    // From 19.13 the insiders' transactions the four readings read, filed on or after a day: every open-market purchase
    // and sale, and every row of an amendment, which may stand in for an original's; and the spans the insider history
    // holds.
    // see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
    const string InsiderRowsFrom = @"
        SELECT cik, accession, filed, form, amends, original_filed, owner_ciks, officer, sequence, traded, code, shares, price, acquired, planned, direct
        FROM insider_trade
        WHERE filed >= $from AND (code IN ('P', 'S') OR form = '4/A');
    ";

    const string InsiderSpansRead = "SELECT first_day, last_day FROM insider_read;";

    const string BusinessAgain = @"
        UPDATE setup
        SET revenue_growth = $revenue_growth, growth_change = $growth_change, gross_margin_change = $gross_margin_change,
            operating_margin_change = $operating_margin_change, cash_over_income = $cash_over_income, value_place = $value_place,
            company_value = $company_value, fundamentals_score = $fundamentals_score,
            gross_profitability = $gross_profitability, return_on_assets = $return_on_assets,
            return_on_assets_change = $return_on_assets_change, leverage_fall = $leverage_fall,
            current_ratio_change = $current_ratio_change, share_fall = $share_fall, turnover_change = $turnover_change,
            gross_margin_year_change = $gross_margin_year_change
        WHERE ticker = $ticker AND session_date = $session AND source = $source;
    ";

    // From 19.13 the four insider readings of the night's setups and its members' readings, read again once the filings
    // refresh has stored the session before's filings.
    const string InsidersAgain = @"
        UPDATE setup
        SET insider_net_buy = $insider_net_buy, insider_buyers = $insider_buyers, insider_officer_buy = $insider_officer_buy,
            insider_unplanned_sale = $insider_unplanned_sale
        WHERE ticker = $ticker AND session_date = $session AND source = $source;
    ";

    // From 20.8 the release readings of an index's night rows over the days a slot reads back across, before the night, and
    // the members' readings on those nights written under the catalogue as it stands, each read again where a slot has
    // since read a release the night could read.
    const string NightsBeforeReleases = @"
        SELECT family, ticker, session_date, release_results, release_outlook, release_tone, release_demand
        FROM setup WHERE index_code = $index AND source = $source AND pin = $pin AND session_date >= $from AND session_date < $night AND " + Worked + ";";

    const string ReleasesAgain = @"
        UPDATE setup SET release_results = $r0, release_outlook = $r1, release_tone = $r2, release_demand = $r3
        WHERE index_code = $index AND family = $family AND ticker = $ticker AND session_date = $session AND source = $source;";

    const string ReadingsBeforeReleases = "SELECT ticker, session_date, readings FROM ledger_reading WHERE index_code = $index AND pin = $pin AND session_date >= $from AND session_date < $night;";

    // The instant the night's own read of the register was taken at on an index, as its index families' row states it.
    // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
    const string NightsRegisterAt = "SELECT settings FROM index_family_night WHERE index_code = $index AND session_date = $night;";

    // A family's setups the night stored on the sessions before whose reaction its live rule may still buy, written under
    // that rule's words and not yet passed, and the row each of those sessions wrote for the family.
    const string StoredWithin = @"
        SELECT ticker, session_date FROM setup
        WHERE index_code = $index AND family = $family AND source = $source AND session_date >= $from AND session_date < $night
            AND rule = $rule AND live_pass = 0
        ORDER BY session_date, ticker;";

    const string NightRowsWithin = @"
        SELECT session_date, members, setups, live_passes FROM setup_night
        WHERE index_code = $index AND family = $family AND source = $source AND session_date >= $from AND session_date < $night;";

    const string BoughtSince = "UPDATE setup SET live_pass = 1 WHERE index_code = $index AND family = $family AND ticker = $ticker AND session_date = $session AND source = $source;";

    const string ClearTheFamilysNight = "DELETE FROM setup_night WHERE index_code = $index AND family = $family AND session_date = $session AND source = $source;";

    const string NightsSetupTickers = "SELECT DISTINCT ticker FROM setup WHERE session_date = $session AND source = $source;";

    const string NightsReadings = "SELECT index_code, ticker, readings FROM ledger_reading WHERE session_date = $session;";

    const string ReadingsAgain = "UPDATE ledger_reading SET readings = $readings WHERE index_code = $index AND ticker = $ticker AND session_date = $session;";

    // A member's closes on the night, which the valuation reading reads again once the filings refresh has stored its facts.
    const string StoredCloses = "SELECT session_date, close, raw_close FROM bar WHERE ticker = $ticker AND session_date <= $night ORDER BY session_date;";

    // The newest pull holding a member's first stored session, and its close there, which the scale is read from.
    const string PullHoldingFirst = "SELECT pull, close FROM pulled_bar WHERE ticker = $ticker AND session_date = $first ORDER BY pull DESC LIMIT 1;";

    // That pull's sessions before the first stored session, from the newest on or before the oldest day the reading reaches,
    // from 23.10 read from the session the stock's history starts on and past each bad print.
    // see: From phase 23's restart the sweep's history and every rule's read of the pull read the marks, each stock from its start and past each bad print
    const string PulledBeforeTheYear = @"
        SELECT session_date, close, raw_close FROM pulled_bar
        WHERE ticker = $ticker AND pull = $pull AND session_date < $first
            AND session_date >= COALESCE((SELECT MAX(session_date) FROM pulled_bar WHERE ticker = $ticker AND pull = $pull AND session_date <= $oldest), $oldest)
            AND " + Core.Chart.SessionMarking.AsMarked + @"
        ORDER BY session_date;";

    // The round trip a member's trade pays, in per cent of its close, as the member reader stored it for the night.
    const string Costs = "SELECT ticker, cost FROM member_reading WHERE index_code = $index AND session_date = $night AND cost IS NOT NULL;";

    // The S&P 500's own families' list, and the fundamentals-first family's, which the index families' step draws for it;
    // and from 22.2 the short-term dip's own list on the index.
    const string LargePicks = @"
        SELECT ticker, family FROM family_pick WHERE session_date = $night AND state = 'listed'
        UNION ALL
        SELECT ticker, family FROM index_family_pick WHERE index_code = 'GSPC' AND session_date = $night AND state = 'listed'
        UNION ALL
        SELECT ticker, 'dip' FROM dip_pick WHERE index_code = 'GSPC' AND session_date = $night AND state = 'listed';";

    const string IndexPicks = @"
        SELECT ticker, family FROM index_family_pick WHERE index_code = $index AND session_date = $night AND state = 'listed'
        UNION ALL
        SELECT ticker, 'dip' FROM dip_pick WHERE index_code = $index AND session_date = $night AND state = 'listed';";

    // From 21.4 the book families' picks of a session, read on the night after it since their steps run after the
    // ledger's: the quality book's holdings under the live rule standing after that session's reshuffle, and the
    // Fundamentals trades the live rule opened that night; and the night's own book rows of that session marked by them.
    const string QualityHeld = "SELECT ticker FROM quality_holding WHERE index_code = $index AND rule = $rule AND chosen_on <= $session AND (ended_on IS NULL OR ended_on > $session);";

    const string ImprovingBought = "SELECT ticker FROM improving_trade WHERE index_code = $index AND rule = $rule AND chosen_on = $session;";

    const string UnpickBookRows = "UPDATE setup SET picked = 0 WHERE index_code = $index AND family = $family AND session_date = $session AND source = $source;";

    const string PickBookRow = "UPDATE setup SET picked = 1 WHERE index_code = $index AND family = $family AND session_date = $session AND source = $source AND ticker = $ticker;";

    const string ClearTheNight = "DELETE FROM setup WHERE index_code = $index AND session_date = $night AND source = $source AND " + Worked + ";";

    const string ClearTheNightsRows = "DELETE FROM setup_night WHERE index_code = $index AND session_date = $night AND source = $source AND " + Worked + ";";

    const string StoredSessions = "SELECT DISTINCT session_date FROM setup_night WHERE index_code = $index AND source = $source;";

    const string ClearTheNightsReadings = "DELETE FROM ledger_reading WHERE index_code = $index AND session_date = $night;";

    const string InsertReadings = "INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES ($index, $session, $ticker, $readings, $pin);";

    // Every member's readings on every session, and each index's years of them counted.
    // see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then
    const string SessionsAtPin = "SELECT DISTINCT session_date FROM session_reading WHERE index_code = $index AND pin = $pin;";

    const string NightSessionsOf = "SELECT DISTINCT session_date FROM ledger_reading WHERE index_code = $index;";

    const string InsertSessionReading = @"
        INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ($index, $session, $ticker, $readings, $pin, $source)
        ON CONFLICT (index_code, session_date, ticker) DO UPDATE SET readings = excluded.readings, pin = excluded.pin, source = excluded.source;";

    const string CopyNightReadings = @"
        INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source)
        SELECT index_code, session_date, ticker, readings, pin, 'night' FROM ledger_reading WHERE index_code = $index AND session_date >= $from AND session_date <= $through
        ON CONFLICT (index_code, session_date, ticker) DO UPDATE SET readings = excluded.readings, pin = excluded.pin, source = excluded.source;";

    const string CountSessionYears = @"
        SELECT CAST(substr(session_date, 1, 4) AS INTEGER), COUNT(*), COUNT(DISTINCT session_date), MIN(session_date), MAX(session_date)
        FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date < $before GROUP BY 1;";

    const string CountNightSessions = @"
        SELECT CAST(substr(session_date, 1, 4) AS INTEGER), COUNT(DISTINCT session_date)
        FROM ledger_reading WHERE index_code = $index AND session_date >= $from AND session_date < $before GROUP BY 1;";

    const string ClearSessionYears = "DELETE FROM session_reading_year WHERE index_code = $index AND year >= $from AND year <= $through;";

    const string InsertSessionYear = @"
        INSERT INTO session_reading_year (index_code, year, rows, sessions, night_sessions, first_session, last_session, counted_at)
        VALUES ($index, $year, $rows, $sessions, $night_sessions, $first, $last, $counted_at);";

    const string SessionRowsOn = "SELECT ticker, readings, source FROM session_reading WHERE index_code = $index AND session_date = $session ORDER BY ticker;";

    // A session's rows, which the build written again clears whole in the chunk's own transaction before writing the session
    // again, worked from the long history or copied from the night's own rows, so the table holds what one build writes.
    // see: The every-session table reads four readings at the traded price and three over a fixed length of history, the night's own
    const string ClearSession = "DELETE FROM session_reading WHERE index_code = $index AND session_date = $session;";

    // The sessions a night stored over a span cleared whole before its rows are copied, so a session the night stored holds
    // the night's rows and no other.
    const string ClearNightSessions = @"
        DELETE FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date <= $through
        AND session_date IN (SELECT session_date FROM ledger_reading WHERE index_code = $index AND session_date >= $from AND session_date <= $through);";

    // Each session's rows the table holds of an index over a span, which the build holds to what it wrote.
    const string HeldBySession = "SELECT session_date, COUNT(*) FROM session_reading WHERE index_code = $index AND session_date >= $from AND session_date <= $through GROUP BY session_date;";

    // From 23.6 the long build's writes, which only `ledger-build --long` runs: each setup under both readings, the standing
    // setups left open whose prices stop at their last price, and each family's years under both readings, the last two
    // written whole for the index.
    // see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
    // From 23.10's second part one session's rows of the long ledger, which a build writing the ledger once more clears in the
    // chunk's own transaction before writing the session again, its one removal of a long setup.
    // see: The long ledger is written once more at the second restart, each session replaced whole and resumed by its pin
    const string ClearLongSession = "DELETE FROM long_setup WHERE index_code = $index AND session_date = $session AND " + Worked + ";";

    static readonly string InsertLongSetup =
        "INSERT INTO long_setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, risk_moves, "
        + string.Join(", ", LedgerReadings.All.Select(reading => reading.Column))
        + ", result, benchmark, cost, edge, edge_after_cost, sessions, end, ended_on, settled, source, pin, fill, past, "
        + "last_result, last_benchmark, last_edge, last_edge_after_cost, last_sessions, last_end, last_ended_on, last_settled, run_id, other_pass) VALUES ("
        + "$index, $family, $ticker, $session, $rule, $live_pass, $picked, $entry, $stop, $target, $trail, $cap, $risk_moves, "
        + string.Join(", ", LedgerReadings.All.Select((_, at) => FormattableString.Invariant($"$r{at}")))
        + ", $result, $benchmark, $cost, $edge, $edge_after_cost, $sessions, $end, $ended_on, $settled, $source, $pin, $fill, $past, "
        + "$last_result, $last_benchmark, $last_edge, $last_edge_after_cost, $last_sessions, $last_end, $last_ended_on, $last_settled, $run_id, $other_pass);";

    const string ClearDeparted = "DELETE FROM departed_setup WHERE index_code = $index AND " + Worked + ";";

    const string InsertDeparted = @"
        INSERT INTO departed_setup (index_code, family, ticker, session_date, source, bought_at, last_session, last_close, last_result, benchmark, last_edge, run_id)
        VALUES ($index, $family, $ticker, $session, $source, $bought_at, $last_session, $last_close, $last_result, $benchmark, $last_edge, $run_id);";

    const string ClearLongReading = "DELETE FROM long_reading WHERE index_code = $index AND " + Worked + ";";

    const string InsertLongReading = @"
        INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, edge_mean, edge_after_cost_mean, crossing, edge_after_cost_without, read_through, run_id, outlying)
        VALUES ($index, $family, $year, $reading, $setups, $settled, $targets, $edge_mean, $edge_after_cost_mean, $crossing, $edge_after_cost_without, $read_through, $run_id, $outlying);";

    // From the 23.6 correction the setups the long years count as no result, written whole for an index with its years.
    // see: A long setup whose edge lies past 20 risks either way is counted as no result and listed beside the unexplained jumps
    const string ClearLongOutlier = "DELETE FROM long_outlier WHERE index_code = $index AND " + Worked + ";";

    const string InsertLongOutlier = @"
        INSERT INTO long_outlier (index_code, family, ticker, session_date, edge, run_id)
        VALUES ($index, $family, $ticker, $session, $edge, $run_id);";

    // A member's readings as stored: the catalogue's in its order as a list in the invariant form, null where none.
    public static string ReadingsText(IReadOnlyList<double?> readings) =>
        "[" + string.Join(",", readings.Select(reading => reading is { } value && double.IsFinite(value) ? value.ToString("R", CultureInfo.InvariantCulture) : "null")) + "]";

    // The night's own setups alone: a history setup is settled by the build that wrote it, which reads its members as
    // they stood, where the night reads the members on the night and the bar store's year.
    // see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
    const string OpenSetups = @"
        SELECT family, ticker, session_date, entry, stop, target, trail, cap, risk_moves, cost, end
        FROM setup WHERE index_code = $index AND source = $source AND settled = 0 AND session_date < $night AND " + Worked + " ORDER BY session_date, family, ticker;";

    const string Settle = @"
        UPDATE setup SET result = $result, benchmark = $benchmark, edge = $edge, edge_after_cost = $edge_after_cost, sessions = $sessions,
            end = $end, ended_on = $ended_on, settled = $settled, fill = $fill, past = $past
        WHERE index_code = $index AND family = $family AND ticker = $ticker AND session_date = $session;";

    const string InsertNight = @"
        INSERT INTO setup_night (index_code, family, session_date, members, setups, live_passes, source)
        VALUES ($index, $family, $session, $members, $setups, $live_passes, $source);";

    // No model call, no request and nothing spent, stated on the row as every stage states them, since the spend cap
    // reads every row's spend.
    const string AppendRun = @"
        INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail)
        VALUES ($run_id, $stage, $started_at, $ended_at, $outcome, $rows_written, 0, 0, '0', $detail);";

    static readonly string InsertSetup =
        "INSERT INTO setup (index_code, family, ticker, session_date, rule, live_pass, picked, entry, stop, target, trail, cap, risk_moves, "
        + string.Join(", ", LedgerReadings.All.Select(reading => reading.Column))
        + ", result, benchmark, cost, edge, edge_after_cost, sessions, end, ended_on, settled, source, pin, fill, past, other_pass) VALUES ("
        + "$index, $family, $ticker, $session, $rule, $live_pass, $picked, $entry, $stop, $target, $trail, $cap, $risk_moves, "
        + string.Join(", ", LedgerReadings.All.Select((_, at) => FormattableString.Invariant($"$r{at}")))
        + ", $result, $benchmark, $cost, $edge, $edge_after_cost, $sessions, $end, $ended_on, $settled, $source, $pin, $fill, $past, $other_pass);";

    readonly IClock clock;
    readonly string databaseFile;

    public SetupLedger(IClock clock, string databaseFile)
    {
        this.clock = clock;
        this.databaseFile = databaseFile;
    }

    // From 24.9 on the operator's ruling of 2026-11-15 on item 5, the cores a build computes a chunk's sessions across, one
    // reading them one at a time; behind the test building the same sessions both ways on each index.
    // see: The ledger's builds compute a chunk's sessions across the machine's cores, every row the same as one at a time on each index
    public int Cores { get; init; } = Environment.ProcessorCount;

    // The items computed across the build's cores, or one at a time where it has one.
    T[] Computed<T>(int count, Func<int, T> compute) =>
        Cores > 1 ? InParallel(count, compute, Cores) : [.. Enumerable.Range(0, count).Select(compute)];

    // The night's step: tonight's setups appended on each index and the windows closed, index by index.
    public async Task<LedgerOutcome> NightAsync(string runId, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;
        var written = new List<LedgerIndex>();

        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);

            if (await ScalarAsync(connection, NewestSession, [], cancellation) is not string newest)
            {
                await AppendAsync(connection, runId, Stage, startedAt, 0, Ok, "no session: the store holds no bar", cancellation);

                return new LedgerOutcome(null, []);
            }

            var night = Date(newest);

            // The register the S&P 400's and 600's frozen live rules are read from, each index's as the night's own read of
            // it stood.
            // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
            var register = await new CandidateRegistrar(clock, databaseFile).RowsAsync(cancellation);

            foreach (var index in DecisionCards.Indices)
            {
                var watch = Stopwatch.StartNew();

                try
                {
                    written.Add(await IndexNightAsync(connection, index, night, watch, register, startedAt, cancellation));
                }
                catch (Exception failure) when (!cancellation.IsCancellationRequested)
                {
                    written.Add(new LedgerIndex(index, 0, 0, 0, watch.Elapsed.TotalSeconds, IndexFamilies.Cause(failure)));
                }
            }

            await AppendAsync(connection, runId, Stage, startedAt, written.Sum(index => index.Setups + index.Closed), written.Any(index => index.Fault is not null) ? NotComputed : Ok, Detail(written), cancellation);

            return new LedgerOutcome(night, written);
        }
        catch (Exception failure) when (!cancellation.IsCancellationRequested)
        {
            LedgerIndex[] all =
            [
                .. written,
                .. DecisionCards.Indices.Where(index => written.All(one => one.Index != index)).Select(index => new LedgerIndex(index, 0, 0, 0, 0, IndexFamilies.Cause(failure))),
            ];

            await AppendAfterAFailureAsync(runId, startedAt, all.Sum(index => index.Setups + index.Closed), Detail(all) + "; the step stopped on " + IndexFamilies.Cause(failure), cancellation);

            return new LedgerOutcome(null, all);
        }
    }

    // The catalogue's shared readings of an index's members on the newest night, for a rule whose hooks read them: each
    // member's read as the night's own setups read theirs, from the same inputs, and none for a member the night holds no
    // bar for. Read only where a standing rule's hooks ask, so a night with none reads nothing. Where a registration names a
    // recipe in what it also requires, each member's readings carry the night's figure of every recipe so named beside them,
    // worked over the sessions it reads before the night and every member's readings on it; where none names one they are
    // the catalogue's alone.
    // see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again
    // see: A rule's also-requires reads a recipe by its number, worked on the night from the sessions before it and the night's own readings
    public async Task<Func<string, IReadOnlyList<double?>?>> ReadingsTonightAsync(string index, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        if (await CatalogueTonightAsync(connection, index, cancellation) is not { } tonight)
        {
            return _ => null;
        }

        var (night, held, catalogue) = tonight;

        if (await RecipesNamedAsync(connection, cancellation) is not { Count: > 0 } recipes)
        {
            return catalogue;
        }

        async Task<IReadOnlyDictionary<string, IReadOnlyList<double?>>> LargeTonightAsync(CancellationToken token) =>
            await CatalogueTonightAsync(connection, Loop.RecipeNight.LargeIndex, token) is { } large ? Everyone(large.Held, large.Catalogue) : new Dictionary<string, IReadOnlyList<double?>>();

        var figures = await Loop.RecipeNight.TonightAsync(connection, index, night, recipes, Everyone(held, catalogue), index == Loop.RecipeNight.LargeIndex ? null : LargeTonightAsync, cancellation);
        var none = new Dictionary<long, double?>();

        return ticker => catalogue(ticker) is { } readings ? new RecipeReadings(readings, figures.GetValueOrDefault(ticker) ?? none) : null;
    }

    const string RegisteredParameters = "SELECT parameters FROM candidate_register;";

    // Every member the night holds a bar for with its readings, one the night reads none for left out.
    static Dictionary<string, IReadOnlyList<double?>> Everyone(IReadOnlyList<string> held, Func<string, IReadOnlyList<double?>?> catalogue) =>
        held.Select(ticker => (Ticker: ticker, Readings: catalogue(ticker))).Where(one => one.Readings is not null).ToDictionary(one => one.Ticker, one => one.Readings!, StringComparer.Ordinal);

    // The recipes every registration names in what it also requires, by their numbers.
    static async Task<IReadOnlyList<long>> RecipesNamedAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var named = new SortedSet<long>();

        await using var command = connection.CreateCommand();

        command.CommandText = RegisteredParameters;

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            named.UnionWith(RuleHooks.RecipesNamed(Core.Candidates.CandidateEvaluator.Read(reader.GetString(0))));
        }

        return [.. named];
    }

    // The newest night, the members it holds a bar for, and each member's catalogue readings on it as the night's own setups
    // read theirs; none where the store holds no night or the index no member with a bar on it.
    async Task<(DateOnly Night, IReadOnlyList<string> Held, Func<string, IReadOnlyList<double?>?> Catalogue)?> CatalogueTonightAsync(SqliteConnection connection, string index, CancellationToken cancellation)
    {
        if (await TonightAsync(connection, index, cancellation) is not (var inputs, var market, var context))
        {
            return null;
        }

        var read = new Dictionary<string, IReadOnlyList<double?>?>(StringComparer.Ordinal);

        IReadOnlyList<double?>? Of(string ticker)
        {
            var name = Array.FindIndex(inputs.Series, one => string.Equals(one.Name.Ticker, ticker, StringComparison.Ordinal));

            if (name < 0 || IndexNightRead.BarOf(inputs.Series[name], inputs.At) is var bar && bar < 0)
            {
                return null;
            }

            var closes = inputs.Series[name].Bars.Select(one => Statistic.FromPrice(one.Close)).ToArray();

            return LedgerSetups.Readings(index, name, inputs.Series[name], closes, bar, inputs.Sessions[inputs.At], inputs.Members, inputs.Calendar, inputs.At, market, context, inputs.Series);
        }

        return (inputs.Night, [.. inputs.Held.Select(name => inputs.Series[name].Name.Ticker)], ticker => read.TryGetValue(ticker, out var held) ? held : read[ticker] = Of(ticker));
    }

    // From 21.4 each member's business state off the SEC's facts as first filed, read off the catalogue's readings of the
    // night as the swing filter's stage is handed it for the version leaving off a deteriorating business: the state the
    // stored place stands for, and none for a member the night holds no bar for or whose facts hold too few quarters.
    // see: The seventh swing family candidate leaves off a member whose business the SEC's facts as first filed read deteriorating through the ledger's catalogue, and the nine are registered again at 21.4 with the eight unchanged versions keeping their records
    public static Func<string, string?> FiledStatesOf(Func<string, IReadOnlyList<double?>?> readings)
    {
        var at = LedgerReadings.IndexOf(LedgerReadings.BusinessStateFiled);

        return ticker => readings(ticker) is { } read && at < read.Count ? Core.Quarters.FundamentalState.OfPlace(read[at]) : null;
    }

    // From 21.4 the setups at the ledger's loose gates on the newest night, for a rule stating the ranking, whose
    // candidates they are: each family's rows laid from the same inputs the night's own setups are laid from, each with
    // its plan and its readings; none for a family holding none, and none at all where the store holds no bar or the
    // index no member with one. Read only where a standing rule asks, so a night with none lays nothing.
    public async Task<Func<string, IReadOnlyList<LooseSetup>>> SetupsTonightAsync(string index, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        if (await TonightAsync(connection, index, cancellation) is not (var inputs, var market, var context))
        {
            return _ => [];
        }

        var loose = LedgerSetups.On(index, inputs.Series, inputs.Sessions, inputs.Members, inputs.Calendar, inputs.At, market, context)
            .ToDictionary(family => family.Family, family => (IReadOnlyList<LooseSetup>)[.. family.Rows.Select(Loose)], StringComparer.Ordinal);

        return family => loose.GetValueOrDefault(family) ?? [];
    }

    // A setup's row as a rule stating the ranking is handed it: its plan as prices, through the one crossing from the
    // statistic the ledger lays it in.
    static LooseSetup Loose(SetupRow row) =>
        new(
            row.Ticker,
            Statistic.ToPrice(row.Anchor.Entry),
            Statistic.ToPrice(row.Anchor.Stop),
            row.Anchor.Target is { } target ? Statistic.ToPrice(target) : null,
            row.Anchor.Trail is { } trail ? Statistic.ToPrice(trail) : null,
            row.Anchor.Cap,
            row.Anchor.RiskMoves,
            row.Readings);

    // What tonight's readings and setups are laid from, as the night's own setups are: the index's inputs on the newest
    // night, the market series to it and the catalogue's context; none where the store holds no bar or the index no
    // member with one.
    async Task<(IndexNightInputs Inputs, LedgerMarket Market, LedgerContext Context)?> TonightAsync(SqliteConnection connection, string index, CancellationToken cancellation)
    {
        if (await ScalarAsync(connection, NewestSession, [], cancellation) is not string newest)
        {
            return null;
        }

        var night = Date(newest);
        var (names, income) = await IndexFamilies.InputsAsync(connection, index, night, cancellation);

        if (IndexNightRead.Prepare(index, night, names, income) is not { } inputs)
        {
            return null;
        }

        var market = await MarketAsync(connection, MarketBars, night, cancellation);
        var sectors = await SectorsAsync(connection, Sectors, names, cancellation);
        var facts = await FactsAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation);
        var before = await BeforeTheYearAsync(connection, FirstSessions(names), facts, night, cancellation);
        var insiders = await InsidersAsync(connection, [Filers], names.Select(name => name.Ticker), night.AddDays(-InsiderReadings.WindowDays), cancellation);
        var releases = await ReleasesAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation);
        var oneOffs = await OneOffsAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation, night);
        var actions = await ActionsAsync(connection, names.Select(name => name.Ticker), cancellation);
        var trends = await TrendsAsync(connection, names.Select(name => name.Ticker), cancellation);
        var shortInterest = await ShortInterestAsync(connection, names.Select(name => name.Ticker), cancellation);
        var (highs, lows) = SweepIdeas.HighsAndLows(inputs.Series, inputs.Members, inputs.Calendar.Length);
        var context = new LedgerContext(income, sectors, highs, lows, facts, before)
        {
            Ranks = new FactorRanks(inputs.Series, inputs.Members),
            Insiders = insiders.Rows,
            InsiderSpans = insiders.Spans,
            Releases = releases,
            OneOffs = oneOffs,
            Actions = actions,
            Trends = trends,
            ShortInterest = shortInterest,
            LargeBreadth = await LargeBreadthOnAsync(connection, index, night, cancellation),
            Gics = await GicsAsync(connection, history: false, cancellation),
        };

        return (inputs, market, context);
    }

    // What a history's readings read beside its series, as the build reads it: the pulled market series to the history's
    // end, each name's sector and its filer's facts as first filed, and the members at a new high and a new low on each
    // session; so the tester reads every listing's readings through the catalogue's own function.
    // see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search
    public static async Task<(LedgerMarket Market, LedgerContext Context)> HistoryReadingsAsync(
        string databaseFile,
        SweepHistoryInputs inputs,
        IReadOnlyList<SweepSeries> series,
        SweepBenchmark.Members members,
        IReadOnlyDictionary<string, IReadOnlyList<FiledIncome>> income,
        DateOnly through,
        CancellationToken cancellation = default,
        string? index = null)
    {
        var (highs, lows) = SweepIdeas.HighsAndLows(series, members, inputs.Sessions.Length);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var market = await MarketAsync(connection, PulledMarketBars, through, cancellation);
        var sectors = await SectorsAsync(connection, PulledSectors, inputs.Names, cancellation);
        var facts = await FactsAsync(connection, [PulledFilers, Filers], inputs.Names.Select(name => name.Ticker), cancellation);
        var insiders = await InsidersAsync(connection, [PulledFilers, Filers], inputs.Names.Select(name => name.Ticker), FirstInsiderDay(inputs.Sessions), cancellation);
        var releases = await ReleasesAsync(connection, [PulledFilers, Filers], inputs.Names.Select(name => name.Ticker), cancellation);
        var oneOffs = await OneOffsAsync(connection, [PulledFilers, Filers], inputs.Names.Select(name => name.Ticker), cancellation);
        var actions = await ActionsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var trends = await TrendsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var shortInterest = await ShortInterestAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);

        // On the S&P 400 and 600 the S&P 500's breadth as it stood, as the history build reads it.
        var largeBreadth = index is not null && index != IndexFamilies.LargeIndex
            ? LargeBreadthOver(inputs.Sessions, SweepSwitches.LargeBreadth(await new SweepHistory(databaseFile).ReadAsync(through, null, cancellation), inputs.Sessions))
            : null;

        return (market, new LedgerContext(income, sectors, highs, lows, facts)
        {
            Ranks = new FactorRanks(series, members),
            Insiders = insiders.Rows,
            InsiderSpans = insiders.Spans,
            Releases = releases,
            OneOffs = oneOffs,
            Actions = actions,
            Trends = trends,
            ShortInterest = shortInterest,
            LargeBreadth = largeBreadth,
            Gics = await GicsAsync(connection, history: true, cancellation),
        });
    }

    // From 22.2 the S&P 500's breadth on a night as the night's own readings stored it, which an S&P 400 or 600 row's
    // reading reads as the index families' market check does; none on the S&P 500 or where the night stored none.
    const string NightsLargeBreadth = "SELECT breadth FROM market_reading WHERE session_date = $night;";

    static async Task<IReadOnlyDictionary<DateOnly, double>?> LargeBreadthOnAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation) =>
        index != IndexFamilies.LargeIndex && await ScalarAsync(connection, NightsLargeBreadth, [("$night", Stamp(night))], cancellation) is double breadth
            ? new Dictionary<DateOnly, double> { [night] = breadth }
            : null;

    // The S&P 500's breadth on each session of a history as it stood, from the S&P 500's own history as its sweep reads it,
    // keyed by the session, which an S&P 400 or 600 row's reading reads.
    static IReadOnlyDictionary<DateOnly, double> LargeBreadthOver(IReadOnlyList<DateOnly> calendar, double?[] breadth)
    {
        var read = new Dictionary<DateOnly, double>();

        for (var at = 0; at < Math.Min(calendar.Count, breadth.Length); at++)
        {
            if (breadth[at] is { } held)
            {
                read[calendar[at]] = held;
            }
        }

        return read;
    }

    // The first day a history's insider readings read a filing on: the window before its first session.
    static DateOnly FirstInsiderDay(IReadOnlyList<DateOnly> sessions) =>
        sessions.Count == 0 ? DateOnly.MinValue : sessions[0].AddDays(-InsiderReadings.WindowDays);

    // The row states counts and no timing, so two nights over one fixture write the same row; the step's
    // time is the row's own started_at to ended_at, and an index's seconds stay on the outcome alone.
    public static string Detail(IReadOnlyList<LedgerIndex> indices) =>
        string.Join("; ", indices.Select(index => index.Fault is null
            ? FormattableString.Invariant($"{index.Setups} setup(s), {index.LivePasses} passing the live rule, {index.Closed} window(s) closed on the {DecisionCards.NameOf(index.Index)}")
                + (index.ReleasesAgain > 0 ? FormattableString.Invariant($", {index.ReleasesAgain} row(s) of the nights before with their release readings read again") : string.Empty)
                + (index.BoughtSince > 0 ? FormattableString.Invariant($", {index.BoughtSince} setup(s) of the sessions before bought by their live rule tonight") : string.Empty)
                + (index.LiveRules is { } read ? ", " + read : string.Empty)
            : $"the {DecisionCards.NameOf(index.Index)}'s setups not computed tonight: {index.Fault}"));

    async Task<LedgerIndex> IndexNightAsync(SqliteConnection connection, string index, DateOnly night, Stopwatch watch, IReadOnlyList<Core.Candidates.RegisterRow> register, DateTimeOffset startedAt, CancellationToken cancellation)
    {
        // Every read before the write, since the inputs are read on the connection the transaction will hold.
        var (names, income) = await IndexFamilies.InputsAsync(connection, index, night, cancellation);
        var inputs = IndexNightRead.Prepare(index, night, names, income);
        var market = await MarketAsync(connection, MarketBars, night, cancellation);
        var sectors = await SectorsAsync(connection, Sectors, names, cancellation);
        var costs = await CostsAsync(connection, index, night, cancellation);
        var picks = await PicksAsync(connection, index, night, cancellation);
        var open = await OpenAsync(connection, index, night, cancellation);
        var facts = await FactsAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation);
        var before = await BeforeTheYearAsync(connection, FirstSessions(names), facts, night, cancellation);
        var insiders = await InsidersAsync(connection, [Filers], names.Select(name => name.Ticker), night.AddDays(-InsiderReadings.WindowDays), cancellation);
        var releases = await ReleasesAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation);
        var oneOffs = await OneOffsAsync(connection, [Filers], names.Select(name => name.Ticker), cancellation, night);
        var actions = await ActionsAsync(connection, names.Select(name => name.Ticker), cancellation);
        var trends = await TrendsAsync(connection, names.Select(name => name.Ticker), cancellation);
        var shortInterest = await ShortInterestAsync(connection, names.Select(name => name.Ticker), cancellation);
        var largeBreadth = await LargeBreadthOnAsync(connection, index, night, cancellation);
        var gics = await GicsAsync(connection, history: false, cancellation);

        // The S&P 500's heavyweights' rebalances the book stored from the oldest open heavyweights' setup to the night:
        // tonight's size cut is tonight's setups, and each later rebalance's buys end the setups the rule did not buy.
        var since = open.Where(setup => setup.Family == HeavyweightRule.Name).Select(setup => setup.Session).DefaultIfEmpty(night).Min();
        var rebalances = index == IndexFamilies.LargeIndex
            ? await HeavyweightCutsAsync(connection, since, night, cancellation)
            : new Dictionary<DateOnly, IReadOnlyList<HeavyweightCut>>();

        // The S&P 400's and 600's frozen live rules as the night's own read of the register took them, the instant its
        // index families' row states, or the step's own start where the night wrote none; each rule's passes on the night
        // and, for a drift, on each session since the oldest reaction it may still buy, each read as the night read it;
        // and the setups the night stored on those sessions under the rule that it had not yet bought.
        // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
        var registerAt = index == IndexFamilies.LargeIndex ? startedAt : await RegisterAtAsync(connection, index, night, cancellation) ?? startedAt;
        var live = inputs is null ? LiveRulesRead.None : LedgerLiveRules.Of(register, registerAt, index);
        var (bought, otherGates) = inputs is null ? (new Dictionary<string, HashSet<(string Ticker, DateOnly Session)>>(StringComparer.Ordinal), new HashSet<(string Ticker, DateOnly Session)>()) : await LivePassesAsync(connection, inputs, live, facts, cancellation);
        var waiting = inputs is null ? new StoredSince([], []) : await StoredSinceAsync(connection, index, inputs, live, cancellation);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        try
        {
            foreach (var clear in new[] { ClearTheNight, ClearTheNightsRows })
            {
                await ExecuteAsync(connection, transaction, clear, [("$index", index), ("$night", Stamp(night)), ("$source", NightSource)], cancellation);
            }

            var setups = 0;
            var passes = 0;
            var closed = 0;
            var again = 0;
            var boughtSince = 0;

            if (inputs is not null)
            {
                var closes = inputs.Series.Select(one => one.Bars.Select(bar => Statistic.FromPrice(bar.Close)).ToArray()).ToArray();
                var opens = inputs.Series.Select(one => one.Bars.Select(bar => Statistic.FromPrice(bar.Open)).ToArray()).ToArray();
                var (highs, lows) = SweepIdeas.HighsAndLows(inputs.Series, inputs.Members, inputs.Calendar.Length);
                var context = new LedgerContext(income, sectors, highs, lows, facts, before)
                {
                    Ranks = new FactorRanks(inputs.Series, inputs.Members),
                    Insiders = insiders.Rows,
                    InsiderSpans = insiders.Spans,
                    Releases = releases,
                    OneOffs = oneOffs,
                    Actions = actions,
                    Trends = trends,
                    ShortInterest = shortInterest,
                    LargeBreadth = largeBreadth,
                    Gics = gics,
                    QualityLive = live.Quality.Settings,
                    ImprovingLive = live.Improving.Setting,
                    LiveRules = live.Read,
                    SessionDay = clock.SessionDateAt,
                };
                var families = LedgerSetups.On(index, inputs.Series, inputs.Sessions, inputs.Members, inputs.Calendar, inputs.At, market, context)
                    .Where(family => !Core.Candidates.StoppedStrategies.Is(family.Family))
                    .Select(family => live.Read.TryGetValue(family.Family, out var rule)
                        ? LedgerLiveRules.Under(family, rule, row => bought.TryGetValue(family.Family, out var passed) && passed.Contains((row.Ticker, row.Session)))
                        : family)
                    .ToArray();

                // From the 24.19 correction of 2026-11-28 a setup's series found by its code and the night together.
                // see: A ledger build finds a setup's history by its code and its session, and runs one month over every code before it rebuilds
                var nightParts = LedgerParts.Of([.. inputs.Series.Select(one => one.Name.Ticker)]);

                foreach (var family in families)
                {
                    var listed = picks.TryGetValue(family.Family, out var held) ? held : [];
                    var dipBenchmark = family.Family == DipRule.Name && family.Rows.Count > 0 ? DipBenchmark(closes, opens, inputs, inputs.At, night) : default;

                    var book = BookSetups.IsBook(family.Family);

                    foreach (var row in family.Rows)
                    {
                        var name = LedgerParts.PlaceAt(nightParts, place => inputs.Series[place].SessionAt, row.Ticker, inputs.At) is >= 0 and var place
                            ? place
                            : throw new InvalidOperationException(FormattableString.Invariant($"The series hold no {row.Ticker} on the night of {night:yyyy-MM-dd}."));
                        var at = IndexNightRead.BarOf(inputs.Series[name], inputs.At);

                        // From 21.4 a book family's setup is laid open with its cost a fraction of the buy, its path read by
                        // the nights after as the heavyweights' is, and its pick read on the night after from the family's
                        // own holdings, since the two families' steps run after the ledger's.
                        var outcome = book
                            ? new SetupRead(new SetupOutcome(null, 0, SetupEnds.Open), new BenchmarkReading(null, 0, 0))
                            : family.Family == DipRule.Name
                                ? DipRead(closes, opens, inputs, name, at, row.Anchor, dipBenchmark)
                                : Outcome(closes, opens, inputs, name, at, row.Anchor, row.Plan);
                        double? cost = costs.TryGetValue(row.Ticker, out var percent) ? (book ? percent / 100 : CostInRisks(percent, row.Anchor)) : null;

                        await InsertAsync(connection, transaction, row, book ? null : listed.Contains(row.Ticker), cost, outcome, inputs.Calendar, inputs.At, NightSource, cancellation,
                            otherPass: live.Read.ContainsKey(family.Family) && LedgerLiveRules.StoresOtherGates(family.Family) ? otherGates.Contains((row.Ticker, row.Session)) : null);
                    }

                    await ExecuteAsync(connection, transaction, InsertNight,
                    [
                        ("$index", index), ("$family", family.Family), ("$session", Stamp(night)), ("$members", family.Members),
                        ("$setups", family.Rows.Count), ("$live_passes", family.LivePasses), ("$source", NightSource),
                    ], cancellation);

                    setups += family.Rows.Count;
                    passes += family.LivePasses;
                }

                // A rebalance night of the S&P 500's book: each member of each sector's size cut, its pick whether the
                // book bought it, its cost a fraction of the buy, its path open and its benchmark the size cut's.
                if (rebalances.TryGetValue(night, out var tonight))
                {
                    var heavyweights = LedgerSetups.Heavyweights(index, inputs.Series, closes, inputs.Sessions, inputs.Members, inputs.Calendar, inputs.At, market, context, tonight);

                    foreach (var row in heavyweights.Rows)
                    {
                        double? cost = costs.TryGetValue(row.Ticker, out var percent) ? percent / 100 : null;

                        await InsertAsync(connection, transaction, row, row.LivePass, cost, new SetupRead(new SetupOutcome(null, 0, SetupEnds.Open), new BenchmarkReading(null, 0, 0)), inputs.Calendar, inputs.At, NightSource, cancellation);
                    }

                    await ExecuteAsync(connection, transaction, InsertNight,
                    [
                        ("$index", index), ("$family", heavyweights.Family), ("$session", Stamp(night)), ("$members", heavyweights.Members),
                        ("$setups", heavyweights.Rows.Count), ("$live_passes", heavyweights.LivePasses), ("$source", NightSource),
                    ], cancellation);

                    setups += heavyweights.Rows.Count;
                    passes += heavyweights.LivePasses;
                }

                boughtSince = await BoughtSinceAsync(connection, transaction, index, waiting, bought, cancellation);
                closed = await SettleAsync(connection, transaction, index, open, inputs, closes, opens, rebalances, context, cancellation);

                if (inputs.At > 0)
                {
                    await MarkBookPicksAsync(connection, transaction, index, inputs.Calendar[inputs.At - 1], live, cancellation);
                }

                // Every member's readings on the night, read as its setups read theirs, which the chart of what is behind a
                // stock reads for its percentiles among the members and its push on the learned score.
                // see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
                await ExecuteAsync(connection, transaction, ClearTheNightsReadings, [("$index", index), ("$night", Stamp(night))], cancellation);

                for (var name = 0; name < inputs.Series.Length; name++)
                {
                    var bar = IndexNightRead.BarOf(inputs.Series[name], inputs.At);

                    if (bar < 0)
                    {
                        continue;
                    }

                    var readings = LedgerSetups.Readings(index, name, inputs.Series[name], closes[name], bar, inputs.Sessions[inputs.At], inputs.Members, inputs.Calendar, inputs.At, market, context, inputs.Series);

                    await ExecuteAsync(connection, transaction, InsertReadings,
                    [
                        ("$index", index), ("$session", Stamp(night)), ("$ticker", inputs.Series[name].Name.Ticker),
                        ("$readings", ReadingsText(readings)), ("$pin", LedgerReadings.Version),
                    ], cancellation);
                }

                again = await ReleasesAgainAsync(connection, transaction, index, night, context, cancellation);

                // The nights before are copied again with this one, since the later steps rewrite their readings in place.
                // see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then
                await CopyTheNightsReadingsAsync(connection, transaction, index, night, cancellation);
            }

            await transaction.CommitAsync(cancellation);
            await RefreshSummaryAsync(connection, index, cancellation);

            return new LedgerIndex(index, setups, passes, closed, watch.Elapsed.TotalSeconds, ReleasesAgain: again) { BoughtSince = boughtSince, LiveRules = live.Words(registerAt) };
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);

            throw;
        }
    }

    // The instant the night's index families read the register at on an index, as their row of the night states it; none
    // where the night wrote no row or its row states none.
    // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
    static async Task<DateTimeOffset?> RegisterAtAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation)
    {
        if (await ScalarAsync(connection, NightsRegisterAt, [("$index", index), ("$night", Stamp(night))], cancellation) is not string settings)
        {
            return null;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(settings);

            return document.RootElement.TryGetProperty("registerAt", out var at)
                && at.ValueKind == System.Text.Json.JsonValueKind.String
                && DateTimeOffset.TryParseExact(at.GetString(), "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instant)
                ? instant
                : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    // The members a session holds a bar of with the index holding them, as the night's inputs read them.
    static int[] HeldOn(SweepSeries[] series, int at) =>
        [.. Enumerable.Range(0, series.Length).Where(name => IndexNightRead.BarOf(series[name], at) is var bar && bar >= 0 && series[name].Member[bar])];

    // Each live rule's passes as the night reads them: on the night, and for a drift on each session from the oldest
    // reaction it may still buy, each session's inputs the night's own year of bars cut at that session by the readers and
    // its levels those the night stored for it, the revenue the facts filed before the session before it; the setups
    // passed by stock and session, by family; and from the operator's answers of 2026-11-23 the members the pullback's
    // live rule's other gates pass on the night.
    // see: A drift's revenue level on the S&P 400 and 600 reads a quarter only once its filing is stored, on the night and in its sweep alike
    // see: Each S&P 400 and 600 pullback setup stores whether its live rule's other gates pass it, as the night read them
    static async Task<(Dictionary<string, HashSet<(string Ticker, DateOnly Session)>> Bought, HashSet<(string Ticker, DateOnly Session)> Others)> LivePassesAsync(
        SqliteConnection connection,
        IndexNightInputs inputs,
        LiveRulesRead live,
        IReadOnlyDictionary<string, IReadOnlyList<FiledFactRow>> facts,
        CancellationToken cancellation)
    {
        var bought = new Dictionary<string, HashSet<(string Ticker, DateOnly Session)>>(StringComparer.Ordinal);
        var others = new HashSet<(string Ticker, DateOnly Session)>();

        if (live.Read.Count == 0)
        {
            return (bought, others);
        }

        foreach (var family in live.Read.Keys)
        {
            bought[family] = [];
        }

        for (var at = Math.Max(0, inputs.At - live.Read.Values.Max(LedgerLiveRules.Reach)); at <= inputs.At; at++)
        {
            var on = at == inputs.At ? inputs : inputs with { Night = inputs.Calendar[at], At = at, Held = HeldOn(inputs.Series, at) };
            var levels = await IndexFamilies.LevelsAsync(connection, on, cancellation);

            foreach (var (family, rule) in live.Read)
            {
                if (at < inputs.At - LedgerLiveRules.Reach(rule))
                {
                    continue;
                }

                var read = rule.Parameters.GetValueOrDefault(Core.Candidates.IndexDriftCandidate.RevenueGrewParameter) == 1
                    ? levels with { Revenue = LedgerLiveRules.RevenueBefore(facts, on.Calendar[Math.Max(0, at - 1)]) }
                    : levels;

                var (passes, passedOthers) = at == inputs.At && LedgerLiveRules.StoresOtherGates(family)
                    ? LedgerLiveRules.PassesWithOthers(on, rule, read, on.Held)
                    : (LedgerLiveRules.Passes(on, rule, read), new HashSet<int>());

                foreach (var (name, session) in passes)
                {
                    bought[family].Add((on.Series[name].Name.Ticker, on.Calendar[session]));
                }

                foreach (var name in passedOthers)
                {
                    others.Add((on.Series[name].Name.Ticker, on.Calendar[at]));
                }
            }
        }

        return (bought, others);
    }

    // A live drift's setups the night stored on the sessions before that it may still buy, under its own words and not yet
    // passed, and the row of each of those sessions for the family.
    sealed record StoredSince(IReadOnlyList<(string Family, string Ticker, DateOnly Session)> Setups, IReadOnlyList<(string Family, DateOnly Session, int Members, int Setups, int Passes)> Nights);

    static async Task<StoredSince> StoredSinceAsync(SqliteConnection connection, string index, IndexNightInputs inputs, LiveRulesRead live, CancellationToken cancellation)
    {
        var setups = new List<(string Family, string Ticker, DateOnly Session)>();
        var nights = new List<(string Family, DateOnly Session, int Members, int Setups, int Passes)>();

        foreach (var (family, rule) in live.Read.Where(pair => LedgerLiveRules.Reach(pair.Value) > 0))
        {
            var parameters = new (string Name, object Value)[]
            {
                ("$index", index), ("$family", family), ("$source", NightSource), ("$night", Stamp(inputs.Night)),
                ("$from", Stamp(inputs.Calendar[Math.Max(0, inputs.At - LedgerLiveRules.Reach(rule))])), ("$rule", LedgerLiveRules.Words(rule)),
            };

            await using (var command = Command(connection, null, StoredWithin, parameters))
            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    setups.Add((family, reader.GetString(0), Date(reader.GetString(1))));
                }
            }

            await using (var command = Command(connection, null, NightRowsWithin, [.. parameters.Where(parameter => parameter.Name != "$rule")]))
            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    nights.Add((family, Date(reader.GetString(0)), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3)));
                }
            }
        }

        return new StoredSince(setups, nights);
    }

    // The setups of the sessions before that their live rule bought on a session the night read, each marked passed, and
    // the row of each such session written again with its passes counted; how many were marked.
    static async Task<int> BoughtSinceAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string index,
        StoredSince waiting,
        IReadOnlyDictionary<string, HashSet<(string Ticker, DateOnly Session)>> bought,
        CancellationToken cancellation)
    {
        var marked = 0;

        foreach (var session in waiting.Setups
            .Where(setup => bought.TryGetValue(setup.Family, out var passed) && passed.Contains((setup.Ticker, setup.Session)))
            .GroupBy(setup => (setup.Family, setup.Session)))
        {
            foreach (var (family, ticker, day) in session)
            {
                await ExecuteAsync(connection, transaction, BoughtSince, [("$index", index), ("$family", family), ("$ticker", ticker), ("$session", Stamp(day)), ("$source", NightSource)], cancellation);
            }

            if (waiting.Nights.FirstOrDefault(night => night.Family == session.Key.Family && night.Session == session.Key.Session) is { Family: not null } stood)
            {
                await ExecuteAsync(connection, transaction, ClearTheFamilysNight, [("$index", index), ("$family", stood.Family), ("$session", Stamp(stood.Session)), ("$source", NightSource)], cancellation);
                await ExecuteAsync(connection, transaction, InsertNight,
                [
                    ("$index", index), ("$family", stood.Family), ("$session", Stamp(stood.Session)), ("$members", stood.Members),
                    ("$setups", stood.Setups), ("$live_passes", stood.Passes + session.Count()), ("$source", NightSource),
                ], cancellation);
            }

            marked += session.Count();
        }

        return marked;
    }

    // A setup's path from its anchor over the closes the series holds, and the same plan on every member of its
    // session: the benchmark settled once every member's path has ended, a member whose prices stopped before its path
    // ended left out. The build names the members whose prices stopped; the night names none, since every member it reads
    // is a member on the night and one the index let go before it is not read at all.
    // see: A setup's benchmark leaves out a member whose prices stop before its trade ends, as the sweeps do
    // From 19.10 the path is bought at the open of the session after the setup's night and the benchmark the same way on
    // every member, each read through the core's one pricing function at the open.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    static SetupRead Outcome(double[][] closes, double[][] opens, IndexNightInputs inputs, int name, int bar, SetupAnchor anchor, SetupPlan plan, bool[]? stopped = null)
    {
        var outcome = SetupReplay.Replay(closes[name], bar, anchor);
        var at = inputs.Series[name].SessionAt[bar];
        var members = new List<(double[] Closes, double[] Opens, int Bar, double Move, bool Stopped)>();

        for (var place = 0; place < inputs.Members.Names[at].Length; place++)
        {
            var member = inputs.Members.Names[at][place];
            var memberBar = inputs.Members.Bars[at][place];

            members.Add((closes[member], opens[member], memberBar, inputs.Series[member].Atr[memberBar], stopped is not null && stopped[member]));
        }

        // From 21.17 the benchmark's members sold as the setup is.
        // see: Every swing trade is judged against a benchmark whose members are sold as the trade is, and no rule's version moves because of it
        var (benchmark, listed) = SetupBenchmark.WithMembers(members, anchor.Session, plan, sold: true);

        return Sold(AtOpen(anchor, outcome, benchmark, listed, OpenAfter(closes[name], opens[name], bar), book: false), closes[name], opens[name], bar, anchor);
    }

    // From 21.14 a swing setup a close's signal ended, its stop, its target or its trail, sold at the open after that
    // close, its result moved by that gap over the risk its close set; one whose open after it is not stored yet is open
    // until it is. The cap's close stands, and from 21.17 the benchmark's members are sold the same way.
    // see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
    static SetupRead Sold(SetupRead read, double[] closes, double[] opens, int bar, SetupAnchor anchor)
    {
        if (read.Outcome.Result is null)
        {
            return read;
        }

        var sale = ExitFills.Sold(read.Outcome, at => closes[at], at => OpenAfter(closes, opens, at), bar, anchor.Risk);

        return read with
        {
            Outcome = sale.Result is { } sold ? read.Outcome with { Result = sold } : new SetupOutcome(null, read.Outcome.Sessions, SetupEnds.Open),
        };
    }

    // A setup read at its next session's open: its result, its benchmark and where that open stood against its plan, the
    // close's figures moved by the gaps; a setup whose path ended with no open stored after its night places no trade.
    static SetupRead AtOpen(SetupAnchor anchor, SetupOutcome outcome, BenchmarkReading benchmark, IReadOnlyList<FillMember> members, double? open, bool book)
    {
        var moved = benchmark with { Mean = TradeFills.Benchmark(benchmark.Mean, members).Mean };

        if (open is not { } price || !(price > 0))
        {
            return new SetupRead(outcome.Result is null ? outcome : new SetupOutcome(null, outcome.Sessions, SetupEnds.None), moved);
        }

        var fill = book
            ? TradeFills.Holding(anchor.Session, anchor.Entry, price, outcome.Result, benchmark.Mean, members)
            : TradeFills.Swing(anchor.Session, anchor.Entry, anchor.Stop, anchor.Trails ? null : anchor.Target, price, outcome.Result, benchmark.Mean, members);

        return fill is null
            ? new SetupRead(outcome.Result is null ? outcome : new SetupOutcome(null, outcome.Sessions, SetupEnds.None), moved)
            : new SetupRead(outcome with { Result = fill.Result }, moved, fill.Fill, fill.Past);
    }

    // The short-term dip's benchmark on a session: its one plan on every member the index held with a bar and no gap that
    // session, each walked by the dip's own walk, which every dip setup of the session shares, worked once a session.
    // see: The dip buys at the next session's open and sells at the next open after its exit's close or its stop's, and at its last session's close
    static (BenchmarkReading Reading, IReadOnlyList<FillMember> Members) DipBenchmark(double[][] closes, double[][] opens, IndexNightInputs inputs, int at, DateOnly session, bool[]? stopped = null)
    {
        var members = new List<(double[] Closes, double[] Opens, int[] SessionAt, int Bar, double Move, bool Stopped)>();

        for (var place = 0; place < inputs.Members.Names[at].Length; place++)
        {
            var member = inputs.Members.Names[at][place];
            var memberBar = inputs.Members.Bars[at][place];

            members.Add((closes[member], opens[member], inputs.Series[member].SessionAt, memberBar, inputs.Series[member].Atr[memberBar], stopped is not null && stopped[member]));
        }

        return DipPaths.WithMembers(members, session);
    }

    // A short-term dip's setup's path through the dip's own walk against its session's benchmark, read at its next open
    // as every setup is.
    static SetupRead DipRead(double[][] closes, double[][] opens, IndexNightInputs inputs, int name, int bar, SetupAnchor anchor, (BenchmarkReading Reading, IReadOnlyList<FillMember> Members) benchmark) =>
        AtOpen(anchor, DipPaths.Replay(closes[name], opens[name], inputs.Series[name].SessionAt, bar, anchor), benchmark.Reading, benchmark.Members, OpenAfter(closes[name], opens[name], bar), book: false);

    // The open of the session after a bar, none where the series holds none.
    static double? OpenAfter(double[] closes, double[] opens, int bar) =>
        bar >= 0 && bar + 1 < closes.Length && bar + 1 < opens.Length && opens[bar + 1] > 0 ? opens[bar + 1] : null;

    // A setup's path and its benchmark as the ledger stores them from 19.10, at the open, with the open it was bought at
    // and where that open stood against its plan; none bought where the store holds no open after its night.
    public sealed record SetupRead(SetupOutcome Outcome, BenchmarkReading Benchmark, double? Fill = null, string? Past = null);

    // The night's stored setups not yet settled, each replayed again over the closes to the night and its benchmark read
    // again, and written where its path ended or its benchmark settled.
    async Task<int> SettleAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string index,
        IReadOnlyList<OpenSetup> open,
        IndexNightInputs inputs,
        double[][] closes,
        double[][] opens,
        IReadOnlyDictionary<DateOnly, IReadOnlyList<HeavyweightCut>> rebalances,
        LedgerContext context,
        CancellationToken cancellation)
    {
        var closed = 0;
        var names = inputs.Series.Select((one, name) => (one.Name.Ticker, name)).ToDictionary(pair => pair.Ticker, pair => pair.name, StringComparer.Ordinal);
        var dipBenchmarks = new Dictionary<int, (BenchmarkReading Reading, IReadOnlyList<FillMember> Members)>();
        var bookBenchmarks = new Dictionary<(int At, int Sessions), (BenchmarkReading Reading, IReadOnlyList<FillMember> Members)>();

        foreach (var setup in open)
        {
            var at = Array.BinarySearch(inputs.Calendar, setup.Session);

            if (at < 0 || !names.TryGetValue(setup.Ticker, out var name))
            {
                continue;
            }

            var bar = IndexNightRead.BarOf(inputs.Series[name], at);

            if (bar < 0)
            {
                continue;
            }

            SetupRead read;

            if (setup.Family == HeavyweightRule.Name)
            {
                if (HeavyweightOutcome(setup, rebalances, inputs, closes, opens, names, name, bar, at) is not { } heavyweight)
                {
                    continue;
                }

                read = heavyweight;
            }
            else if (BookSetups.IsBook(setup.Family))
            {
                read = BookRead(setup.Family, inputs.Series, name, setup.Anchor, closes, opens, inputs.Members, inputs.Calendar, at, bar, context, null, bookBenchmarks);
            }
            else if (setup.Family == DipRule.Name)
            {
                if (!dipBenchmarks.TryGetValue(at, out var benchmarked))
                {
                    dipBenchmarks[at] = benchmarked = DipBenchmark(closes, opens, inputs, at, setup.Session);
                }

                read = DipRead(closes, opens, inputs, name, bar, setup.Anchor, benchmarked);
            }
            else
            {
                read = Outcome(closes, opens, inputs, name, bar, setup.Anchor, PlanOf(setup, inputs.Series[name].Atr[bar]));
            }

            var (outcome, benchmark) = (read.Outcome, read.Benchmark);

            if (outcome.Result is null && !benchmark.Settled)
            {
                continue;
            }

            await ExecuteAsync(connection, transaction, Settle, [.. SettleParameters(index, setup.Family, setup.Ticker, setup.Session, setup.Cost, outcome, benchmark, inputs.Calendar, at), .. FillParameters(read)], cancellation);

            // A window closes once, on the night its path ends; a row waiting on its benchmark alone is written again
            // and counted again under neither.
            closed += setup.End == SetupEnds.Open && outcome.Result is not null ? 1 : 0;
        }

        return closed;
    }

    // A heavyweights' setup's path to the night, read off the rebalances the book stored: sold at the first later one
    // whose buys leave the stock out, the benchmark its sector's size cut on its own session over the same sessions;
    // none where the book's rows of its own session are not held.
    static SetupRead? HeavyweightOutcome(
        OpenSetup setup,
        IReadOnlyDictionary<DateOnly, IReadOnlyList<HeavyweightCut>> rebalances,
        IndexNightInputs inputs,
        double[][] closes,
        double[][] opens,
        IReadOnlyDictionary<string, int> names,
        int name,
        int bar,
        int at)
    {
        if (!rebalances.TryGetValue(setup.Session, out var entered)
            || entered.FirstOrDefault(cut => cut.Largest.Contains(setup.Ticker, StringComparer.Ordinal)) is not { } sector)
        {
            return null;
        }

        var notBought = rebalances
            .Where(pair => pair.Key > setup.Session && !pair.Value.Any(cut => cut.Leaders.Contains(setup.Ticker)))
            .Select(pair => Array.BinarySearch(inputs.Calendar, pair.Key))
            .Where(session => session >= 0)
            .Select(session => IndexNightRead.BarOf(inputs.Series[name], session))
            .Where(held => held >= 0)
            .ToArray();
        var outcome = HeavyweightPaths.Replay(closes[name], bar, notBought);
        var cut = sector.Largest
            .Where(names.ContainsKey)
            .Select(ticker => (closes[names[ticker]], opens[names[ticker]], IndexNightRead.BarOf(inputs.Series[names[ticker]], at)))
            .ToArray();

        return HeavyweightRead(setup.Anchor, outcome, [.. cut.Select(member => (member.Item1, member.Item3, false))], cut, closes[name], opens[name], bar);
    }

    // A heavyweights' setup read at its next session's open against its size cut bought the same way.
    static SetupRead HeavyweightRead(SetupAnchor anchor, SetupOutcome outcome, IReadOnlyList<(double[] Closes, int From, bool Stopped)> cut, IReadOnlyList<(double[] Closes, double[] Opens, int From)> members, double[] closes, double[] opens, int bar)
    {
        var benchmark = outcome.Result is null ? new BenchmarkReading(null, 0, cut.Count) : HeavyweightPaths.Cut(cut, outcome.Sessions);

        return AtOpen(anchor, outcome, benchmark, HeavyweightPaths.CutMembers(members, outcome.Sessions), OpenAfter(closes, opens, bar), book: true);
    }

    // From 21.4 a book family's setup's path and benchmark: held to the first later session its gate no longer holds the
    // member on, a quality setup's a reshuffle and a Fundamentals setup's a filing, or to its cap, whichever comes first,
    // against every member of the index on its session held the same way, each read at its next session's open as every
    // setup is; the benchmark worked once for each session and length, since every setup of a session shares its members.
    // see: A book family's setup is each member a reshuffle or a filing leaves at the ledger's gate, held while it clears the hold and never past a year against an equal-weighted hold of the index
    public static SetupRead BookRead(
        string family,
        IReadOnlyList<SweepSeries> series,
        int name,
        SetupAnchor anchor,
        double[][] closes,
        double[][] opens,
        SweepBenchmark.Members members,
        IReadOnlyList<DateOnly> calendar,
        int at,
        int bar,
        LedgerContext context,
        bool[]? stopped,
        Dictionary<(int At, int Sessions), (BenchmarkReading Reading, IReadOnlyList<FillMember> Members)> benchmarks)
    {
        var notHeld = LedgerSetups.BookNotHeld(family, series[name], calendar, at, context)
            .Select(later => IndexNightRead.BarOf(series[name], later))
            .Where(held => held >= 0)
            .ToArray();
        var outcome = HeavyweightPaths.Replay(closes[name], bar, notHeld, BookSetups.Cap, family == QualityRule.Name ? SetupEnds.Rebalance : SetupEnds.Filing);

        if (!benchmarks.TryGetValue((at, outcome.Sessions), out var benchmark))
        {
            var names = members.Names[at];
            var bars = members.Bars[at];
            var cut = new (double[] Closes, int From, bool Stopped)[names.Length];
            var fills = new (double[] Closes, double[] Opens, int From)[names.Length];

            for (var place = 0; place < names.Length; place++)
            {
                cut[place] = (closes[names[place]], bars[place], stopped is not null && stopped[names[place]]);
                fills[place] = (closes[names[place]], opens[names[place]], bars[place]);
            }

            benchmarks[(at, outcome.Sessions)] = benchmark = (
                outcome.Result is null ? new BenchmarkReading(null, 0, names.Length) : HeavyweightPaths.Cut(cut, outcome.Sessions),
                HeavyweightPaths.CutMembers(fills, outcome.Sessions));
        }

        return AtOpen(anchor, outcome, benchmark.Reading, benchmark.Members, OpenAfter(closes[name], opens[name], bar), book: true);
    }

    // The fill half of a row: the open it was bought at, at the setup's own scale, and where that open stood.
    static List<(string Name, object Value)> FillParameters(SetupRead read) =>
    [
        ("$fill", read.Fill is { } fill ? Money.ToStorage(Statistic.ToPrice(fill)) : DBNull.Value),
        ("$past", read.Past is { } past ? past : DBNull.Value),
    ];

    // The S&P 500's heavyweights' rebalances over the history, read by the sweep's own replay at the live setting: the
    // first scored session of each month, each sector's size cut by value as it stood with the leaders the rule buys.
    static async Task<IReadOnlyDictionary<int, IReadOnlyList<HeavyweightCut>>> HeavyweightHistoryAsync(
        SweepHistory history,
        SweepHistoryInputs inputs,
        DateOnly through,
        TextWriter output,
        CancellationToken cancellation,
        DateOnly? firstScored = null)
    {
        var calendar = inputs.Sessions;
        var scoredFrom = firstScored ?? SweepColumns.FirstScored;
        var first = Array.FindIndex(calendar, session => session >= scoredFrom);

        if (first < 0)
        {
            return new Dictionary<int, IReadOnlyList<HeavyweightCut>>();
        }

        var months = HeavyweightSweep.Rebalances(calendar, first, HeavyweightPeriod.Month);
        var pulled = await history.HeavyweightAsync(through, cancellation);
        var market = await history.MarketAsync(through, cancellation);

        output.WriteLine(FormattableString.Invariant($"ledger-build: reading the heavyweights' {months.Count} rebalance(s) by the sweep's own replay"));

        var (_, laid) = HeavyweightSweep.Lay(inputs, pulled, market.FirstOrDefault(one => one.Series == LedgerMarket.Index), months.ToHashSet(), first);

        return months
            .Where(laid.ContainsKey)
            .ToDictionary(
                session => session,
                session => (IReadOnlyList<HeavyweightCut>)
                [
                    .. HeavyweightSweep.Sectors(laid[session], HeavyweightSweep.Frozen).Select(sector => new HeavyweightCut(
                        sector.Sector,
                        [.. sector.Largest.Select(ranked => ranked.Ticker)],
                        sector.Leaders.ToHashSet(StringComparer.Ordinal))),
                ]);
    }

    const string ClearTheSummary = "DELETE FROM ledger_summary WHERE index_code = $index AND " + Worked + ";";

    const string SummaryCounts = @"
        SELECT family, CAST(substr(session_date, 1, 4) AS INTEGER) AS year, COUNT(*), SUM(live_pass),
            SUM(CASE WHEN picked IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN picked = 1 THEN 1 ELSE 0 END), SUM(settled),
            AVG(CASE WHEN settled = 1 THEN result END), AVG(CASE WHEN settled = 1 THEN edge END)
        FROM setup WHERE index_code = $index AND " + Worked + @" GROUP BY family, year ORDER BY family, year;";

    const string SettledFigures = "SELECT family, substr(session_date, 1, 4), result, edge FROM setup WHERE index_code = $index AND settled = 1 AND " + Worked + ";";

    const string InsertSummary = @"
        INSERT INTO ledger_summary (index_code, family, year, setups, live_passes, night_rows, picked, settled, result_mean, edge_mean, result_deciles, edge_deciles, refreshed_at)
        VALUES ($index, $family, $year, $setups, $live_passes, $night_rows, $picked, $settled, $result_mean, $edge_mean, $result_deciles, $edge_deciles, $refreshed_at);";

    // The Ledger page's summary of one index rewritten whole from its setups: each family's rows a year, those the live
    // rule passes, those the night wrote and of them those its list picked, those settled, their mean result and edge
    // and the cut points between the deciles of each.
    async Task RefreshSummaryAsync(SqliteConnection connection, string index, CancellationToken cancellation)
    {
        var counts = new List<(string Family, int Year, int Setups, int Passes, int NightRows, int Picked, int Settled, double? Result, double? Edge)>();

        await using (var command = Command(connection, null, SummaryCounts, [("$index", index)]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                counts.Add((
                    reader.GetString(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetInt32(3),
                    reader.GetInt32(4),
                    reader.GetInt32(5),
                    reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetDouble(7),
                    reader.IsDBNull(8) ? null : reader.GetDouble(8)));
            }
        }

        var figures = new Dictionary<(string Family, int Year), (List<double> Results, List<double> Edges)>();

        await using (var command = Command(connection, null, SettledFigures, [("$index", index)]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var key = (reader.GetString(0), int.Parse(reader.GetString(1), CultureInfo.InvariantCulture));

                if (!figures.TryGetValue(key, out var held))
                {
                    held = ([], []);
                    figures[key] = held;
                }

                if (!reader.IsDBNull(2))
                {
                    held.Results.Add(reader.GetDouble(2));
                }

                if (!reader.IsDBNull(3))
                {
                    held.Edges.Add(reader.GetDouble(3));
                }
            }
        }

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        await ExecuteAsync(connection, transaction, ClearTheSummary, [("$index", index)], cancellation);

        foreach (var row in counts)
        {
            var settled = figures.TryGetValue((row.Family, row.Year), out var held) ? held : ([], []);
            var results = LedgerSummaries.Deciles(settled.Results);
            var edges = LedgerSummaries.Deciles(settled.Edges);

            await ExecuteAsync(connection, transaction, InsertSummary,
            [
                ("$index", index), ("$family", row.Family), ("$year", row.Year), ("$setups", row.Setups), ("$live_passes", row.Passes),
                ("$night_rows", row.NightRows), ("$picked", row.Picked), ("$settled", row.Settled),
                ("$result_mean", (object?)row.Result ?? DBNull.Value), ("$edge_mean", (object?)row.Edge ?? DBNull.Value),
                ("$result_deciles", results is null ? DBNull.Value : LedgerSummaries.Stored(results)),
                ("$edge_deciles", edges is null ? DBNull.Value : LedgerSummaries.Stored(edges)),
                ("$refreshed_at", clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)),
            ], cancellation);
        }

        await transaction.CommitAsync(cancellation);
    }

    // The rebalances the S&P 500's heavyweights' book stored between two sessions, each sector's size cut in order of
    // value with the leaders it bought.
    const string HeavyweightRebalances = @"
        SELECT session_date, sector, ticker, leader FROM heavyweight_night
        WHERE session_date >= $since AND session_date <= $night
        ORDER BY session_date, sector, place;";

    static async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<HeavyweightCut>>> HeavyweightCutsAsync(SqliteConnection connection, DateOnly since, DateOnly night, CancellationToken cancellation)
    {
        var rows = new List<(DateOnly Session, string Sector, string Ticker, bool Leader)>();

        await using (var command = Command(connection, null, HeavyweightRebalances, [("$since", Stamp(since)), ("$night", Stamp(night))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                rows.Add((Date(reader.GetString(0)), reader.GetString(1), reader.GetString(2), reader.GetInt64(3) == 1));
            }
        }

        return rows
            .GroupBy(row => row.Session)
            .ToDictionary(
                session => session.Key,
                session => (IReadOnlyList<HeavyweightCut>)
                [
                    .. session
                        .GroupBy(row => row.Sector, StringComparer.Ordinal)
                        .Select(sector => new HeavyweightCut(
                            sector.Key,
                            [.. sector.Select(row => row.Ticker)],
                            sector.Where(row => row.Leader).Select(row => row.Ticker).ToHashSet(StringComparer.Ordinal))),
                ]);
    }

    // How often the build looks again while it waits for the night or the drain, and the hour a weekday's night
    // window opens, as the sweep's own waits read them.
    public static readonly TimeSpan Poll = SweepRunner.Poll;

    // Whether a chunk about to take the given time must wait: while a night holds its lock, and inside a weekday's
    // night window, which the chunk would run into.
    public static bool MustWait(DateTimeOffset now, bool nightHeld, TimeSpan chunk) => nightHeld || SweepRunner.InTheNightsWindow(now, chunk);

    // The sessions of the span the build writes: those between the span's ends the stored history does not hold, so a
    // build stopped part way goes on from where it was, and a span written again is asked for by name; and never a
    // session holding the night's own rows, which are the night's, since a history row of a session cannot stand beside
    // the night's and a build reaching one would stop there with every chunk before it written.
    // see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
    public static IReadOnlyList<int> SessionsToWrite(IReadOnlyList<DateOnly> calendar, int first, int last, IReadOnlySet<DateOnly> stored, bool again, IReadOnlySet<DateOnly> nights)
    {
        var sessions = new List<int>();

        for (var at = first; at <= last; at++)
        {
            if (!nights.Contains(calendar[at]) && (again || !stored.Contains(calendar[at])))
            {
                sessions.Add(at);
            }
        }

        return sessions;
    }

    // The end the build reads the history through: the newest session the history holds once the build ends, the last
    // session it writes or the newest an earlier build wrote where that is later. The check reads the history through the
    // same session, so the pulled years are scaled onto the stored closes over the same sessions for the build and its
    // check.
    // see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
    public static DateOnly ReadThrough(IReadOnlyList<DateOnly> calendar, IReadOnlyList<int> sessionsToWrite, IReadOnlySet<DateOnly> stored)
    {
        var written = calendar[sessionsToWrite[^1]];

        return stored.Count > 0 && stored.Max() is var held && held > written ? held : written;
    }

    // The history, built by hand from a clean copy of main's commit: every session of the span on one index the
    // store does not hold a history row for, over the pulled bars merged with the store's on membership as it stood,
    // each setup and its benchmark replayed to their end where the history and the bar store's closes after it reach,
    // written a chunk of sessions at a time under a run of its own. The build waits for the night and holds the drain's
    // lock, which the store's copy holds while it copies, for each chunk it writes and for no longer. Asked to write the
    // span again, it replaces what an earlier build wrote for it. It reads the history through the newest session the
    // history holds once it ends, reading it again where the span's end reaches past that session.
    // see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
    public async Task<int> BuildAsync(string dataRoot, string index, DateOnly from, DateOnly through, TextWriter output, bool again = false, Func<TimeSpan, CancellationToken, Task>? wait = null, CancellationToken cancellation = default)
    {
        var startedAt = clock.UtcNow;
        var pause = wait ?? Task.Delay;

        await WaitForTheNightAsync(dataRoot, output, pause, cancellation);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var live = await LiveRulesAsync(index, output, cancellation);
        var prepared = await PrepareAsync(connection, index, through, output, cancellation, live: live);
        var first = Array.FindIndex(prepared.Calendar, session => session >= from);
        var last = Array.FindLastIndex(prepared.Calendar, session => session <= through);

        if (first < 0 || last < first)
        {
            output.WriteLine("ledger-build: the history holds no session in the span");

            return 1;
        }

        var stored = await StoredSessionsAsync(connection, index, HistorySource, cancellation);
        var nights = await StoredSessionsAsync(connection, index, NightSource, cancellation);
        var sessionsToWrite = SessionsToWrite(prepared.Calendar, first, last, stored, again, nights);
        var theNights = prepared.Calendar[first..(last + 1)].Where(nights.Contains).ToArray();

        if (theNights.Length > 0)
        {
            output.WriteLine(FormattableString.Invariant($"ledger-build: {theNights.Length} session(s) of the span hold the night's own rows, {Stamp(theNights[0])} to {Stamp(theNights[^1])}, and are left to the night"));
        }

        if (sessionsToWrite.Count == 0)
        {
            output.WriteLine(FormattableString.Invariant($"ledger-build: every session of {Stamp(prepared.Calendar[first])} to {Stamp(prepared.Calendar[last])} is written already; --again writes the span again"));

            return 0;
        }

        var readThrough = ReadThrough(prepared.Calendar, sessionsToWrite, stored);

        if (readThrough != prepared.Calendar[^1])
        {
            output.WriteLine(FormattableString.Invariant($"ledger-build: the history is read again through {Stamp(readThrough)}, the newest session it holds once the build ends, which its check reads it through"));

            prepared = await PrepareAsync(connection, index, readThrough, output, cancellation, live: live);
            first = Array.FindIndex(prepared.Calendar, session => session >= from);
            last = Array.FindLastIndex(prepared.Calendar, session => session <= through);
            sessionsToWrite = SessionsToWrite(prepared.Calendar, first, last, stored, again, nights);
        }

        output.WriteLine(FormattableString.Invariant($"ledger-build: {sessionsToWrite.Count} session(s) to write of the {last - first + 1} in the span, {last - first + 1 - sessionsToWrite.Count} written already"));

        if (!SmokeHolds(prepared, output))
        {
            return SmokeRefused;
        }

        await WriteAsync(dataRoot, connection, prepared, first, last, sessionsToWrite, prepared.Compute, startedAt, output, pause, cancellation);

        return 0;
    }

    // What a build answers where its smoke run refuses it.
    public const int SmokeRefused = 4;

    // The month the smoke run works before any build writes: January 2019, the first month of the standing ledger, whose
    // sessions every code a 24.19 join touched is read over.
    public static readonly (int Year, int Month) SmokeMonth = (2019, 1);

    // From the 24.19 correction of 2026-11-28, before a build writes anything: no code read as several parts has two of them
    // holding one session, which the lookup by code and session rests on, and every session of the smoke month the history
    // holds is worked over every code and written nowhere. Either failing names what failed and the build writes nothing.
    // see: A ledger build finds a setup's history by its code and its session, and runs one month over every code before it rebuilds
    static bool SmokeHolds(PreparedHistory prepared, TextWriter output)
    {
        if (prepared.PartsSharingASession() is { Count: > 0 } shared)
        {
            output.WriteLine("ledger-build: refused before writing: these codes are read as parts sharing a session, so a setup could read another part's bars: " + string.Join(", ", shared.Select(one => FormattableString.Invariant($"{one.Code} ({one.Shared})"))));

            return false;
        }

        int[] month = [.. Enumerable.Range(0, prepared.Calendar.Length).Where(at => prepared.Calendar[at].Year == SmokeMonth.Year && prepared.Calendar[at].Month == SmokeMonth.Month)];

        if (month.Length == 0)
        {
            output.WriteLine("ledger-build: the history holds no session of January 2019, so no smoke run is worked");

            return true;
        }

        var timed = Stopwatch.StartNew();
        var at = month[0];

        try
        {
            foreach (var session in month)
            {
                at = session;
                prepared.Compute(session);
            }
        }
        catch (Exception fault) when (fault is InvalidOperationException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            output.WriteLine(FormattableString.Invariant($"ledger-build: refused before writing: the smoke run over January 2019 stopped on {Stamp(prepared.Calendar[at])}: {fault.Message}"));

            return false;
        }

        output.WriteLine(FormattableString.Invariant($"ledger-build: the smoke run worked {month.Length} session(s) of January 2019 over every code, {prepared.CodesInParts.Count} code(s) read in parts among them, in {timed.Elapsed.TotalSeconds:0} s, writing nothing"));

        return true;
    }

    // The tolerance the monthly rebuild holds each family on each index to: the setups the standing build gives a
    // benchmark, less the larger of half a per cent of them and ten setups.
    // see: The monthly run writes the history again only where no family on any index loses more than half a per cent of its benchmarks or ten setups
    public const double RebuildShortfallShare = 0.005;

    public const int RebuildShortfallFloor = 10;

    public static int RebuildAllowed(int standing) => Math.Max(RebuildShortfallFloor, (int)Math.Ceiling(standing * RebuildShortfallShare));

    public static bool RebuildHolds(int standing, int rebuilt) => standing - rebuilt <= RebuildAllowed(standing);

    const string StandingBenchmarks = @"
        SELECT family, SUM(CASE WHEN settled = 1 AND benchmark IS NOT NULL THEN 1 ELSE 0 END)
        FROM setup WHERE index_code = $index AND source = $source AND " + Worked + " GROUP BY family;";

    // The monthly rebuild: each index's history computed again over the span the standing build wrote, beside it and
    // before any of it is written, and written for every index only where no family on any index gives fewer setups a
    // benchmark than the standing build beyond the tolerance. Otherwise nothing is written, the standing history stands,
    // and the words name each family short with both counts.
    // see: The monthly run writes the history again only where no family on any index loses more than half a per cent of its benchmarks or ten setups
    public async Task<(bool Held, string Words)> RebuildAsync(string dataRoot, IReadOnlyList<string> indices, TextWriter output, Func<TimeSpan, CancellationToken, Task>? wait = null, CancellationToken cancellation = default)
    {
        var pause = wait ?? Task.Delay;
        var rebuilt = new List<(PreparedHistory Prepared, int First, int Last, IReadOnlyList<int> Sessions, IReadOnlyDictionary<int, BuiltSession> Built, DateTimeOffset StartedAt)>();
        var shortOf = new List<string>();
        var counted = new List<string>();

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        foreach (var index in indices)
        {
            if (await HistorySpanAsync(index, cancellation) is not { } span)
            {
                return (false, $"the {DecisionCards.NameOf(index)} holds no history to write again; build it by hand first");
            }

            await WaitForTheNightAsync(dataRoot, output, pause, cancellation);

            var startedAt = clock.UtcNow;
            var prepared = await PrepareAsync(connection, index, span.Through, output, cancellation, live: await LiveRulesAsync(index, output, cancellation));
            var first = Array.FindIndex(prepared.Calendar, session => session >= span.From);
            var last = Array.FindLastIndex(prepared.Calendar, session => session <= span.Through);

            if (first < 0 || last < first)
            {
                return (false, $"the {DecisionCards.NameOf(index)}'s history holds no session of its span");
            }

            var sessions = SessionsToWrite(prepared.Calendar, first, last, new HashSet<DateOnly>(), again: true, await StoredSessionsAsync(connection, index, NightSource, cancellation));

            if (!SmokeHolds(prepared, output))
            {
                return (false, $"the {DecisionCards.NameOf(index)}'s smoke run refused the rebuild before it wrote; its words are above");
            }

            var computed = Computed(sessions.Count, item => prepared.Compute(sessions[item]));
            var built = sessions.Select((at, item) => (at, item)).ToDictionary(pair => pair.at, pair => computed[pair.item]);
            var benchmarks = built.Values
                .SelectMany(session => session.Families)
                .GroupBy(family => family.Family.Family, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Sum(family => family.Reads.Count(read => read.Outcome.Result is not null && read.Benchmark.Settled)), StringComparer.Ordinal);
            var standing = new Dictionary<string, int>(StringComparer.Ordinal);

            await using (var command = Command(connection, null, StandingBenchmarks, [("$index", index), ("$source", HistorySource)]))
            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    standing[reader.GetString(0)] = reader.GetInt32(1);
                }
            }

            foreach (var family in standing.Keys.Union(benchmarks.Keys).Order(StringComparer.Ordinal))
            {
                var was = standing.GetValueOrDefault(family);
                var now = benchmarks.GetValueOrDefault(family);

                if (!RebuildHolds(was, now))
                {
                    shortOf.Add(FormattableString.Invariant($"the {DecisionCards.NameOf(index)}'s {family} {now} against the standing {was}, {was - now} fewer where {RebuildAllowed(was)} are allowed"));
                }
            }

            counted.Add(FormattableString.Invariant($"the {DecisionCards.NameOf(index)} {benchmarks.Values.Sum()} with a benchmark against the standing {standing.Values.Sum()}"));
            output.WriteLine($"ledger-build: the {DecisionCards.NameOf(index)}'s history computed again beside the standing one, {counted[^1]}");
            rebuilt.Add((prepared, first, last, sessions, built, startedAt));
        }

        if (shortOf.Count > 0)
        {
            return (false, "the standing history is kept and nothing is written, since " + string.Join("; ", shortOf));
        }

        foreach (var (prepared, first, last, sessions, built, startedAt) in rebuilt)
        {
            await WriteAsync(dataRoot, connection, prepared, first, last, sessions, at => built[at], startedAt, output, pause, cancellation);
        }

        return (true, "every index's history written again: " + string.Join("; ", counted));
    }

    // An index's history read for the build through the span's end: the calendar, the members' series as they stood,
    // the closes each path replays over with the bar store's after the span's end, the members whose prices stopped,
    // the sessions each row's end is dated by, the market's, the context's and the heavyweights' inputs, and what the
    // build reads past the span's end. Once the bar store no longer holds the span's end, no path is replayed past it,
    // and the words say so.
    //
    // From the 24.19 correction of 2026-11-25 every build reads the long history's members and prices, its market series, its
    // filers and its facts wherever the store holds the index's long spans, the standing ledger as the long ledger and the
    // every-session table do, so the three read one member list; a store holding none reads its pulled history as before. The
    // heavyweights' rebalances read from the standing ledger's first scored session on it and from 2005 on the long.
    // see: The standing ledger reads the long history's members and prices from 2019, the list the every-session table reads
    async Task<PreparedHistory> PrepareAsync(SqliteConnection connection, string index, DateOnly through, TextWriter output, CancellationToken cancellation, bool heavyweightsRead = true, (LiveRulesRead Rules, DateTimeOffset At)? live = null, History.LongHistoryReader? longHistory = null)
    {
        var history = new SweepHistory(databaseFile);
        var longLedger = longHistory is not null;

        longHistory ??= await LongSpansHeldAsync(connection, index, cancellation) ? new History.LongHistoryReader(databaseFile) : null;

        output.WriteLine($"ledger-build: reading the {DecisionCards.NameOf(index)}'s {(longHistory is null ? "history" : "long history")} through {Stamp(through)}");

        var inputs = longHistory is not null
            ? await longHistory.ReadAsync(index, through, output.WriteLine, cancellation)
            : await history.ReadAsync(through, output.WriteLine, cancellation, index: index == IndexFamilies.LargeIndex ? null : index, asItStood: index != IndexFamilies.LargeIndex);
        var income = await history.IncomeAsync(through, cancellation);
        var calendar = inputs.Sessions;
        var sessionAt = calendar.Select((session, at) => (session, at)).ToDictionary(pair => pair.session, pair => pair.at);
        var series = new SweepSeries[inputs.Names.Count];

        Parallel.For(0, inputs.Names.Count, name => series[name] = SweepColumns.Series(inputs.Names[name], sessionAt));

        var sessions = SweepColumns.Sessions(series, calendar);
        var members = SweepBenchmark.On(series, calendar.Length);
        var (highs, lows) = SweepIdeas.HighsAndLows(series, members, calendar.Length);
        var (closes, opens, stopped, after, extended) = await ClosesAsync(connection, series, through, cancellation);
        var past = after.Length == 0
            ? $"the bar store holding no close after {Stamp(through)}"
            : FormattableString.Invariant($"{extended} name(s) replayed past {Stamp(through)} over the bar store's closes through {Stamp(after[^1])}");

        output.WriteLine($"ledger-build: {past}");

        var market = await MarketAsync(connection, longHistory is null ? PulledMarketBars : LongMarketBars, through, cancellation);
        var sectors = await SectorsAsync(connection, PulledSectors, inputs.Names, cancellation);
        string[] filers = longHistory is null ? [PulledFilers, Filers] : [LongFilers, PulledFilers, Filers];
        var facts = await FactsAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation, longHistory is null ? FactsOfFiler : LongFactsOfFiler);
        var heavyweights = index == IndexFamilies.LargeIndex && heavyweightsRead
            ? await HeavyweightHistoryAsync(history, inputs, through, output, cancellation, longLedger ? Core.History.LongLedger.FirstScored : null)
            : new Dictionary<int, IReadOnlyList<HeavyweightCut>>();
        var insiders = await InsidersAsync(connection, filers, inputs.Names.Select(name => name.Ticker), FirstInsiderDay(calendar), cancellation);
        var releases = await ReleasesAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation);
        var oneOffs = await OneOffsAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation);
        var actions = await ActionsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var trends = await TrendsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var shortInterest = await ShortInterestAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);

        // On the S&P 400 and 600 the S&P 500's breadth as it stood on each session, from the S&P 500's own history as its
        // sweep reads it, which the dip's reading reads and a live rule's market check reads.
        // see: Each frozen rule on the S&P 400 and 600 reads its market check at the level its own sweep chose
        var rules = live?.Rules ?? LiveRulesRead.None;
        double?[]? largeBreadth = null;

        if (index != IndexFamilies.LargeIndex)
        {
            output.WriteLine("ledger-build: reading the S&P 500's history as it stood for its breadth, which the dip's reading and a live rule's market check read");
            largeBreadth = SweepSwitches.LargeBreadth(
                longHistory is not null ? await longHistory.ReadAsync(IndexFamilies.LargeIndex, through, null, cancellation) : await history.ReadAsync(through, null, cancellation),
                calendar);
        }

        var context = new LedgerContext(income, sectors, highs, lows, facts)
        {
            Ranks = new FactorRanks(series, members),
            Insiders = insiders.Rows,
            InsiderSpans = insiders.Spans,
            Releases = releases,
            Actions = actions,
            Trends = trends,
            ShortInterest = shortInterest,
            OneOffs = oneOffs,
            LargeBreadth = largeBreadth is null ? null : LargeBreadthOver(calendar, largeBreadth),
            Gics = await GicsAsync(connection, history: true, cancellation),
            QualityLive = rules.Quality.Settings,
            ImprovingLive = rules.Improving.Setting,
            LiveRules = rules.Read,
            SessionDay = clock.SessionDateAt,
        };

        return new PreparedHistory(index, calendar, series, sessions, members, income, closes, opens, stopped, [.. calendar, .. after], past, market, context, heavyweights)
        {
            Live = rules,
            LiveWords = live is { } read ? read.Rules.Words(read.At) : null,
            LargeBreadth = largeBreadth,
            Settlements = await ShortInterestSettlementsAsync(connection, cancellation),
        };
    }

    // The S&P 400's and 600's frozen live rules a build reads, as the register stands when it reads it, and the words
    // naming them, said on the build's output.
    // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
    async Task<(LiveRulesRead Rules, DateTimeOffset At)> LiveRulesAsync(string index, TextWriter output, CancellationToken cancellation)
    {
        var at = clock.UtcNow;
        var rules = LedgerLiveRules.Of(await new CandidateRegistrar(clock, databaseFile).RowsAsync(cancellation), at, index);

        if (rules.Words(at) is { } words)
        {
            output.WriteLine($"ledger-build: on the {DecisionCards.NameOf(index)}, {words}");
        }

        return (rules, at);
    }

    // One session the history build computed: each family's setups with each one's path and benchmark beside it.
    sealed record BuiltSession(IReadOnlyList<(FamilySetups Family, IReadOnlyList<SetupRead> Reads)> Families)
    {
        // From the operator's answers of 2026-11-23 the setups each family storing them has its live rule's other gates pass,
        // by stock; none for a family whose live rule the build does not read.
        public IReadOnlyDictionary<string, IReadOnlySet<string>> OtherGates { get; init; } = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);

        public bool? OtherPass(string family, string ticker) => OtherGates.TryGetValue(family, out var passed) ? passed.Contains(ticker) : null;
    }

    // Each of the items computed across as many cores as given, each read alone and kept in its own place, so the rows
    // written are those reading the items one by one writes; where any fails, the failure of the earliest item is raised,
    // as reading them one by one raises it.
    public static T[] InParallel<T>(int count, Func<int, T> compute, int cores)
    {
        var computed = new T[count];
        var failures = new Exception?[count];

        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, cores) }, item =>
        {
            try
            {
                computed[item] = compute(item);
            }
            catch (Exception failure)
            {
                failures[item] = failure;
            }
        });

        if (Array.Find(failures, failure => failure is not null) is { } first)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(first).Throw();
        }

        return computed;
    }

    sealed partial class PreparedHistory(
        string index,
        DateOnly[] calendar,
        SweepSeries[] series,
        SweepColumns.Session[] sessions,
        SweepBenchmark.Members members,
        IReadOnlyDictionary<string, IReadOnlyList<FiledIncome>> income,
        double[][] closes,
        double[][] opens,
        bool[] stopped,
        DateOnly[] replayed,
        string past,
        LedgerMarket market,
        LedgerContext context,
        IReadOnlyDictionary<int, IReadOnlyList<HeavyweightCut>> heavyweights)
    {
        // Every series a code's history is read as, in the order read: the long history reads one code as several parts where
        // its code passed to another company or the code joined another, each part holding sessions no other part of the code
        // holds.
        readonly Dictionary<string, int[]> parts = LedgerParts.Of([.. series.Select(one => one.Name.Ticker)]);

        // From the 24.19 correction of 2026-11-28 the series of a code holding a session, found by the code and the session
        // together and never by the code alone, -1 where no part of the code holds it.
        // see: A ledger build finds a setup's history by its code and its session, and runs one month over every code before it rebuilds
        public int PlaceAt(string ticker, int at) => LedgerParts.PlaceAt(parts, place => series[place].SessionAt, ticker, at);

        // A member of a heavyweights' cut as its benchmark reads it: the part of its code holding the session, or where none
        // does the code's first part, read as holding no bar there; -1 for a code the history does not read.
        public int PartAt(string ticker, int at) =>
            PlaceAt(ticker, at) is >= 0 and var place ? place : parts.TryGetValue(ticker, out var places) ? places[0] : -1;

        // The series of a code holding a session, or a stop naming the code and the session where none does, so a setup never
        // reads a bar of another part of its code.
        int HeldAt(string ticker, int at) =>
            PlaceAt(ticker, at) is >= 0 and var place
                ? place
                : throw new InvalidOperationException(FormattableString.Invariant($"ledger-build: no history of {ticker} holds the session of {calendar[at]:yyyy-MM-dd}, its code read as {(parts.TryGetValue(ticker, out var held) ? held.Length : 0)} part(s); the build stops rather than read another part's bars"));

        // The codes read as more than one part and how many sessions two of their parts both hold, none where each part
        // holds its own, which the lookup by code and session rests on.
        public IReadOnlyList<(string Code, int Shared)> PartsSharingASession() => LedgerParts.SharingASession(parts, place => series[place].SessionAt);

        // The codes read as more than one part.
        public IReadOnlyList<string> CodesInParts => [.. parts.Where(pair => pair.Value.Length > 1).Select(pair => pair.Key).Order(StringComparer.Ordinal)];

        public string Index => index;

        public DateOnly[] Calendar => calendar;

        public DateOnly[] Replayed => replayed;

        public string Past => past;

        public SweepSeries[] Series => series;

        public SweepBenchmark.Members Members => members;

        public double[][] Closes => closes;

        public double[][] Opens => opens;

        public bool[] Stopped => stopped;

        public IReadOnlyDictionary<int, IReadOnlyList<HeavyweightCut>> Heavyweights => heavyweights;


        // The S&P 400's and 600's frozen live rules the build reads each family's setups under, the words naming them, and
        // the S&P 500's breadth on each session as it stood where a live rule's market check reads it.
        public LiveRulesRead Live { get; init; } = LiveRulesRead.None;

        public string? LiveWords { get; init; }

        public double?[]? LargeBreadth { get; init; }

        // From the 24.19 correction of 2026-11-25 every day FINRA published a settlement on, which caps a build's short
        // interest after its readings are worked; none reads every report as the night does.
        // see: A build reads a stock's short interest only from the two newest settlements FINRA published before the session
        public IReadOnlyList<DateOnly>? Settlements { get; init; }

        // From 23.6 the same history with each series whose prices stop before the replay's end held at its last close and
        // open for every session after it, so the walks end a trade and a benchmark member on it at its last price and none
        // is left out for stopping; every reading, setup and member the same.
        // see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
        public PreparedHistory HeldAtLastPrice()
        {
            var heldCloses = new double[closes.Length][];
            var heldOpens = new double[opens.Length][];

            for (var name = 0; name < series.Length; name++)
            {
                var after = stopped[name] && series[name].SessionAt.Length > 0 ? replayed.Length - 1 - series[name].SessionAt[^1] : 0;

                heldCloses[name] = Core.History.LongLedger.HeldFlat(closes[name], after);
                heldOpens[name] = closes[name].Length > 0 ? Core.History.LongLedger.HeldFlat(opens[name], after, closes[name][^1]) : opens[name];
            }

            return new PreparedHistory(index, calendar, series, sessions, members, income, heldCloses, heldOpens, new bool[stopped.Length], replayed, past, market, context, heavyweights)
            {
                Live = Live,
                LiveWords = LiveWords,
                LargeBreadth = LargeBreadth,
                Settlements = Settlements,
            };
        }

        readonly Lazy<SweepSeries[]> empty = new(() => [.. series.Select(one => LedgerLiveRules.Empty(one.Name.Ticker))]);

        // Each name's closes over its own bars alone, which the heavyweights' readings are read over as every other
        // family's are, a reading walking the name's bars by place; the closes after the span are the replay's.
        readonly Lazy<double[][]> ownCloses = new(() => [.. series.Select((one, name) => closes[name].Length > one.Bars.Length ? closes[name][..one.Bars.Length] : closes[name])]);

        // One session's setups on every family, each replayed to its end with its benchmark, a family whose live rule
        // the build reads read under it; on a rebalance of the S&P 500's heavyweights, each member of each sector's size
        // cut held as the rule holds a buy, to the first later rebalance whose buys leave it out or its cap, against its
        // size cut.
        public BuiltSession Compute(int at)
        {
            var families = new List<(FamilySetups, IReadOnlyList<SetupRead>)>();
            var inputsOnTheNight = new IndexNightInputs(index, calendar[at], calendar, at, series, sessions, members, members.Names[at], income);
            var bookBenchmarks = new Dictionary<(int At, int Sessions), (BenchmarkReading Reading, IReadOnlyList<FillMember> Members)>();

            var otherGates = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);

            foreach (var read in LedgerSetups.On(index, series, sessions, members, calendar, at, market, context).Where(family => !Core.Candidates.StoppedStrategies.Is(family.Family)))
            {
                foreach (var row in read.Rows)
                {
                    CapShortInterest(row.Readings, context.ShortInterest, Settlements, row.Ticker, calendar[at]);
                }

                var family = read;

                if (Live.Read.TryGetValue(read.Family, out var rule))
                {
                    var (bought, others) = Bought(rule, read, at);

                    family = LedgerLiveRules.Under(read, rule, bought);

                    if (others is not null)
                    {
                        otherGates[read.Family] = others;
                    }
                }

                // The dip's setups of the session share its one benchmark, worked once.
                var dipBenchmark = family.Family == DipRule.Name && family.Rows.Count > 0 ? DipBenchmark(closes, opens, inputsOnTheNight, at, calendar[at], stopped) : default;

                families.Add((family, [.. family.Rows.Select(row =>
                {
                    var name = HeldAt(row.Ticker, at);
                    var bar = IndexNightRead.BarOf(series[name], at);

                    return BookSetups.IsBook(family.Family)
                        ? BookRead(family.Family, series, name, row.Anchor, closes, opens, members, calendar, at, bar, context, stopped, bookBenchmarks)
                        : family.Family == DipRule.Name
                            ? DipRead(closes, opens, inputsOnTheNight, name, bar, row.Anchor, dipBenchmark)
                            : Outcome(closes, opens, inputsOnTheNight, name, bar, row.Anchor, row.Plan, stopped);
                })]));
            }

            if (heavyweights.TryGetValue(at, out var cuts))
            {
                var family = LedgerSetups.Heavyweights(index, series, ownCloses.Value, sessions, members, calendar, at, market, context, cuts);

                families.Add((family, [.. family.Rows.Select(row =>
                {
                    var name = HeldAt(row.Ticker, at);
                    var bar = IndexNightRead.BarOf(series[name], at);
                    var notBought = heavyweights
                        .Where(pair => pair.Key > at && !pair.Value.Any(cut => cut.Leaders.Contains(row.Ticker)))
                        .Select(pair => IndexNightRead.BarOf(series[name], pair.Key))
                        .Where(held => held >= 0)
                        .ToArray();
                    var outcome = HeavyweightPaths.Replay(closes[name], bar, notBought);
                    var cut = cuts
                        .First(one => one.Largest.Contains(row.Ticker, StringComparer.Ordinal)).Largest
                        .Select(ticker => PartAt(ticker, at))
                        .Where(member => member >= 0)
                        .ToArray();

                    return HeavyweightRead(
                        row.Anchor,
                        outcome,
                        [.. cut.Select(member => (closes[member], IndexNightRead.BarOf(series[member], at), stopped[member]))],
                        [.. cut.Select(member => (closes[member], opens[member], IndexNightRead.BarOf(series[member], at)))],
                        closes[name],
                        opens[name],
                        bar);
                })]));
            }

            return new BuiltSession(families) { OtherGates = otherGates };
        }

        // Whether a family's live rule buys each of its setups of a session, read as the night reads the rule on each
        // session from the setup's own through the rule's reach that the history holds, each with its levels read over the
        // history as the rule's sweep reads them, and every series but the setups' own read as holding no bar; and from the
        // operator's answers of 2026-11-23, for a family storing them, the setups its other gates pass on their own session.
        // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
        // see: Each S&P 400 and 600 pullback setup stores whether its live rule's other gates pass it, as the night read them
        (Func<SetupRow, bool> Bought, IReadOnlySet<string>? Others) Bought(IndexRule rule, FamilySetups family, int at)
        {
            var stores = LedgerLiveRules.StoresOtherGates(family.Family);

            if (family.Rows.Count == 0)
            {
                return (_ => false, stores ? new HashSet<string>(StringComparer.Ordinal) : null);
            }

            var names = family.Rows.Select(row => HeldAt(row.Ticker, at)).ToHashSet();
            var tickers = family.Rows.Select(row => row.Ticker).ToArray();
            var bought = new HashSet<string>(StringComparer.Ordinal);
            var others = new HashSet<string>(StringComparer.Ordinal);

            for (var on = at; on <= Math.Min(at + LedgerLiveRules.Reach(rule), calendar.Length - 1); on++)
            {
                var inputs = LedgerLiveRules.Masked(new IndexNightInputs(index, calendar[on], calendar, on, series, sessions, members, members.Names[on], income), names, empty.Value);
                var levels = LedgerLiveRules.HistoryLevels(rule, calendar[on], calendar[Math.Max(0, on - 1)], income, context.Sectors, context.Facts, tickers, LargeBreadth is { } breadth && on < breadth.Length ? breadth[on] : null);
                var (passes, passedOthers) = stores && on == at
                    ? LedgerLiveRules.PassesWithOthers(inputs, rule, levels, names)
                    : (LedgerLiveRules.Passes(inputs, rule, levels), new HashSet<int>());

                foreach (var (name, session) in passes)
                {
                    if (session == at)
                    {
                        bought.Add(series[name].Name.Ticker);
                    }
                }

                foreach (var name in passedOthers)
                {
                    others.Add(series[name].Name.Ticker);
                }
            }

            return (row => bought.Contains(row.Ticker), stores ? others : null);
        }
    }

    // An index's history written over the sessions given, a chunk of sessions at a time, each chunk waiting for the
    // night and holding the drain's lock while it replaces those sessions' history rows, then the index's summary and
    // the build's row on the run log.
    async Task WriteAsync(string dataRoot, SqliteConnection connection, PreparedHistory prepared, int first, int last, IReadOnlyList<int> sessionsToWrite, Func<int, BuiltSession> session, DateTimeOffset startedAt, TextWriter output, Func<TimeSpan, CancellationToken, Task> pause, CancellationToken cancellation)
    {
        var index = prepared.Index;
        var calendar = prepared.Calendar;
        var runId = FormattableString.Invariant($"{BuildStage}-{index}-{startedAt:yyyyMMddTHHmmssZ}");
        var written = 0;
        var passes = 0;

        for (var taken = 0; taken < sessionsToWrite.Count; taken += ChunkSessions)
        {
            var chunkSessions = sessionsToWrite.Skip(taken).Take(ChunkSessions).ToArray();
            var (start, end) = (chunkSessions[0], chunkSessions[^1]);

            await WaitForTheNightAsync(dataRoot, output, pause, cancellation);

            var watch = Stopwatch.StartNew();

            // The chunk's sessions computed before the drain's lock is taken, across the build's cores, each kept in its place.
            var computed = Computed(chunkSessions.Length, item => session(chunkSessions[item]));

            using var held = await DrainLock.AcquireAsync(dataRoot, () => pause(Poll, cancellation), cancellation);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

            foreach (var at in chunkSessions)
            {
                foreach (var clear in new[] { ClearTheNight, ClearTheNightsRows })
                {
                    await ExecuteAsync(connection, transaction, clear, [("$index", index), ("$night", Stamp(calendar[at])), ("$source", HistorySource)], cancellation);
                }
            }

            var chunk = 0;

            for (var item = 0; item < chunkSessions.Length; item++)
            {
                var at = chunkSessions[item];

                foreach (var (family, reads) in computed[item].Families)
                {
                    for (var place = 0; place < family.Rows.Count; place++)
                    {
                        await InsertAsync(connection, transaction, family.Rows[place], null, null, reads[place], prepared.Replayed, at, HistorySource, cancellation,
                            otherPass: computed[item].OtherPass(family.Family, family.Rows[place].Ticker));
                    }

                    await ExecuteAsync(connection, transaction, InsertNight,
                    [
                        ("$index", index), ("$family", family.Family), ("$session", Stamp(calendar[at])), ("$members", family.Members),
                        ("$setups", family.Rows.Count), ("$live_passes", family.LivePasses), ("$source", HistorySource),
                    ], cancellation);

                    chunk += family.Rows.Count;
                    passes += family.LivePasses;
                }
            }

            await transaction.CommitAsync(cancellation);

            written += chunk;
            output.WriteLine(FormattableString.Invariant($"ledger-build: {Stamp(calendar[start])} to {Stamp(calendar[end])}, {chunkSessions.Length} session(s), {chunk} setup(s) in {watch.Elapsed.TotalSeconds:0} s, {written} so far"));
        }

        using (await DrainLock.AcquireAsync(dataRoot, () => pause(Poll, cancellation), cancellation))
        {
            await RefreshSummaryAsync(connection, index, cancellation);
        }

        await AppendAsync(connection, runId, BuildStage, startedAt, written, Ok,
            FormattableString.Invariant($"{written} setup(s) on the {DecisionCards.NameOf(index)} over {Stamp(calendar[first])} to {Stamp(calendar[last])}, {passes} passing the live rule")
                + (prepared.LiveWords is { } words ? ", " + words : string.Empty)
                + FormattableString.Invariant($", {sessionsToWrite.Count} session(s) written of the {last - first + 1} in the span, {prepared.Past}"), cancellation);

        output.WriteLine(FormattableString.Invariant($"ledger-build: {written} setup(s) written for the {DecisionCards.NameOf(index)} over {sessionsToWrite.Count} session(s), {passes} passing the live rule"));
    }

    public const string CheckStage = "ledger-check";

    // The history setups a year the point-in-time check samples, and the seed it samples by, so a check run again
    // over the same ledger reads the same setups.
    public const int CheckPerYear = 25;

    public const int CheckSeed = 17;

    static readonly string HistoryReadings =
        "SELECT family, ticker, session_date, " + string.Join(", ", LedgerReadings.All.Select(reading => reading.Column))
        + " FROM setup WHERE index_code = $index AND source = $source AND " + Worked + " ORDER BY session_date, family, ticker;";

    // The newest session the history build read on the index, which the check reads the history through.
    const string HistoryEnd = "SELECT MAX(session_date) FROM setup_night WHERE index_code = $index AND source = $source;";

    // The first and the newest sessions the history build wrote on the index.
    const string HistorySpan = "SELECT MIN(session_date), MAX(session_date) FROM setup_night WHERE index_code = $index AND source = $source;";

    // The span the history build wrote on the index, which writing it again covers, none where it wrote none.
    public async Task<(DateOnly From, DateOnly Through)?> HistorySpanAsync(string index, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        await using var command = Command(connection, null, HistorySpan, [("$index", index), ("$source", HistorySource)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation) && !reader.IsDBNull(0) && !reader.IsDBNull(1)
            ? (Date(reader.GetString(0)), Date(reader.GetString(1)))
            : null;
    }

    // The point-in-time check by hand: a seeded sample of each year's history setups on the index, each one's readings
    // rebuilt from the history read through the build's own end and cut at its own session, a swing setup's own readings
    // by its family's gates there, and held to the readings stored, every reading that differs named. It reads the store
    // and writes its run log row alone.
    public async Task<int> CheckAsync(string index, TextWriter output, int perYear = CheckPerYear, int seed = CheckSeed, CancellationToken cancellation = default, History.LongHistoryReader? longHistory = null, DateOnly? longThrough = null)
    {
        var startedAt = clock.UtcNow;
        var stage = longHistory is null ? CheckStage : LongCheckStage;
        var runId = FormattableString.Invariant($"{stage}-{index}-{startedAt:yyyyMMddTHHmmssZ}");

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var stored = new List<(string Family, string Ticker, DateOnly Session, double?[] Readings)>();

        await using (var command = Command(connection, null, longHistory is null ? HistoryReadings : LongReadings, [("$index", index), ("$source", HistorySource)]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var readings = new double?[LedgerReadings.Count];

                for (var at = 0; at < readings.Length; at++)
                {
                    readings[at] = reader.IsDBNull(3 + at) ? null : reader.GetDouble(3 + at);
                }

                stored.Add((reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)), readings));
            }
        }

        if (stored.Count == 0)
        {
            output.WriteLine($"ledger-check: the ledger holds no history setup on the {DecisionCards.NameOf(index)}, so nothing was checked");
            await AppendAsync(connection, runId, stage, startedAt, 0, Ok, "no history setup to check", cancellation);

            return 0;
        }

        var random = new Random(seed);
        var sample = stored
            .GroupBy(row => row.Session.Year)
            .OrderBy(year => year.Key)
            .SelectMany(year => year.Select(row => (Row: row, Order: random.Next())).OrderBy(pair => pair.Order).Take(perYear).Select(pair => pair.Row))
            .ToArray();
        var through = longHistory is not null
            ? HistoryThrough(longThrough is { } builtThrough ? Stamp(builtThrough) : null, sample.Max(row => row.Session))
            : HistoryThrough(await ScalarAsync(connection, HistoryEnd, [("$index", index), ("$source", HistorySource)], cancellation) as string, sample.Max(row => row.Session));
        var history = new SweepHistory(databaseFile);
        var longCheck = longHistory is not null;

        // From the 24.19 correction of 2026-11-25 the standing check reads the history the standing build reads.
        // see: The standing ledger reads the long history's members and prices from 2019, the list the every-session table reads
        longHistory ??= await LongSpansHeldAsync(connection, index, cancellation) ? new History.LongHistoryReader(databaseFile) : null;

        var inputs = longHistory is not null
            ? await longHistory.ReadAsync(index, through, output.WriteLine, cancellation)
            : await history.ReadAsync(through, output.WriteLine, cancellation, index: index == IndexFamilies.LargeIndex ? null : index, asItStood: index != IndexFamilies.LargeIndex);
        string[] filers = longHistory is null ? [PulledFilers, Filers] : [LongFilers, PulledFilers, Filers];
        var income = await history.IncomeAsync(through, cancellation);
        var market = await MarketAsync(connection, longHistory is null ? PulledMarketBars : LongMarketBars, through, cancellation);
        var sectors = await SectorsAsync(connection, PulledSectors, inputs.Names, cancellation);
        var facts = await FactsAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation, longHistory is null ? FactsOfFiler : LongFactsOfFiler);
        var insiders = await InsidersAsync(connection, filers, inputs.Names.Select(name => name.Ticker), FirstInsiderDay(inputs.Sessions), cancellation);
        var releases = await ReleasesAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation);
        var oneOffs = await OneOffsAsync(connection, filers, inputs.Names.Select(name => name.Ticker), cancellation);
        var actions = await ActionsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var trends = await TrendsAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var shortInterest = await ShortInterestAsync(connection, inputs.Names.Select(name => name.Ticker), cancellation);
        var settlements = await ShortInterestSettlementsAsync(connection, cancellation);
        var largeBreadth = index == IndexFamilies.LargeIndex
            ? null
            : LargeBreadthOver(inputs.Sessions, SweepSwitches.LargeBreadth(
                longHistory is not null ? await longHistory.ReadAsync(IndexFamilies.LargeIndex, through, null, cancellation) : await history.ReadAsync(through, null, cancellation),
                inputs.Sessions));
        var gics = await GicsAsync(connection, history: true, cancellation);

        // The frozen live rules a build places a family's own target and stop by, read as a build reads them, so a setup is
        // rebuilt under the rule it was built under.
        // see: The setup ledger reads each S&P 400 and 600 family's frozen live rule where one stands, and a card draws setups like a pick only once its history is built under that rule
        var liveRules = LedgerLiveRules.Of(await new CandidateRegistrar(clock, databaseFile).RowsAsync(cancellation), clock.UtcNow, index).Read;

        // The splits each stock's whole history reads, which the build brings each session's stored volume back to the
        // shares that traded by and a cut no longer holds after its session.
        // see: A ledger's dollar volume floor reads the dollars that traded each session, so no later split or dividend moves a setup's existence
        var splitSteps = LedgerPointInTime.SplitSteps(inputs);
        var findings = new List<string>();
        var read = 0;
        var unread = 0;

        foreach (var session in sample.GroupBy(row => row.Session).OrderBy(group => group.Key))
        {
            var cut = LedgerPointInTime.Cut(inputs, session.Key);
            var cutMarket = LedgerPointInTime.Cut(market, session.Key);

            foreach (var row in session)
            {
                var (held, rebuilt) = LedgerPointInTime.Setup(index, cut, cutMarket, income, sectors, facts, row.Family, row.Ticker, insiders, releases, largeBreadth, gics, actions, trends, shortInterest, oneOffs, settlements, liveRules, splitSteps);

                if (!held)
                {
                    findings.Add($"{row.Family} {row.Ticker} {Stamp(row.Session)}: the cut history holds no bar of it on its session");

                    continue;
                }

                if (rebuilt is null)
                {
                    findings.Add($"{row.Family} {row.Ticker} {Stamp(row.Session)}: the family's loose gates over the cut history pass no setup of it on its session");

                    continue;
                }

                read++;

                // From the 23.6 correction the long check leaves unread a reading the long build holds none of by design.
                // see: The long ledger's point-in-time check leaves unread a reading the long build holds none of by design, and says so
                var (differences, notRead) = longCheck ? LedgerPointInTime.LongDifferences(row.Readings, rebuilt) : (LedgerPointInTime.Differences(row.Readings, rebuilt), 0);

                unread += notRead;
                findings.AddRange(differences.Select(differ =>
                    FormattableString.Invariant($"{row.Family} {row.Ticker} {Stamp(row.Session)}: {differ.Reading} stored {Shown(differ.Stored)}, rebuilt {Shown(differ.Rebuilt)}")));
            }
        }

        foreach (var finding in findings)
        {
            output.WriteLine("ledger-check: " + finding);
        }

        var detail = FormattableString.Invariant($"{read} of {sample.Length} sampled history setup(s) on the {DecisionCards.NameOf(index)} rebuilt from the history read through {Stamp(through)} and cut at each one's session, {perYear} a year by seed {seed}; ")
            + (findings.Count == 0 ? "every reading the same" : FormattableString.Invariant($"{findings.Count} difference(s), each named on the command's output"))
            + (unread > 0 ? FormattableString.Invariant($"; {string.Join(" and ", LedgerPointInTime.HeldNoneByTheLongBuild)} not read on {unread} setup(s), the long build holding none of it by design") : string.Empty);

        await AppendAsync(connection, runId, stage, startedAt, 0, findings.Count == 0 ? Ok : NotComputed, detail, cancellation);
        output.WriteLine("ledger-check: " + detail);

        return findings.Count == 0 ? 0 : 1;
    }

    static string Shown(double? reading) => reading is { } held ? held.ToString("R", CultureInfo.InvariantCulture) : "none";

    // The end the check reads the history to: the newest session the history build read on the index, so the pulled
    // years are scaled onto the stored closes as the build scaled them, and the newest setup sampled where the store
    // records no build reaching it.
    public static DateOnly HistoryThrough(string? built, DateOnly sampled) =>
        built is not null && Date(built) is var end && end >= sampled ? end : sampled;

    // Waiting for the night: while a night holds its lock under the data root, and inside a weekday's night window,
    // looking again each poll and saying so once.
    async Task WaitForTheNightAsync(string dataRoot, TextWriter output, Func<TimeSpan, CancellationToken, Task> pause, CancellationToken cancellation)
    {
        var said = false;

        while (MustWait(clock.UtcNow, NightLock.Holder(dataRoot) is not null, TimeSpan.FromMinutes(10)))
        {
            if (!said)
            {
                output.WriteLine(NightLock.Holder(dataRoot) is { } holder ? $"ledger-build: waiting while {holder} holds the night's lock" : "ledger-build: pausing for the night's window");
                said = true;
            }

            await pause(Poll, cancellation);
        }

        await HandRuns.GiveWayAsync(dataRoot, "ledger-build", output, pause, cancellation: cancellation);
    }

    // The sessions the ledger holds rows of on the index from one source, the history build's or the night's.
    static async Task<IReadOnlySet<DateOnly>> StoredSessionsAsync(SqliteConnection connection, string index, string source, CancellationToken cancellation)
    {
        var stored = new HashSet<DateOnly>();

        await using var command = Command(connection, null, StoredSessions, [("$index", index), ("$source", source)]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            stored.Add(Date(reader.GetString(0)));
        }

        return stored;
    }

    const string StoredSpans = "SELECT ticker, MIN(session_date), MAX(session_date) FROM bar GROUP BY ticker;";

    const string StoredAfter = "SELECT ticker, session_date, close, open FROM bar WHERE session_date > $through ORDER BY ticker, session_date;";

    // Each name's closes over the history, then the bar store's own after the span's end through its newest session,
    // where the history's closes end in the store's own bars and so on its scale, with the sessions those closes stand
    // on; and the names whose prices stopped before that newest session, a takeover's, a delisting's or a member no index
    // the night reads holds any longer, whose path still open the benchmark leaves out. A name the store holds a later
    // close for has not stopped, whatever the history reads of it.
    // see: The history's setups are settled by the build alone, which replays them over the store's own prices after its span
    // see: A setup's benchmark leaves out a member whose prices stop before its trade ends, as the sweeps do
    static async Task<(double[][] Closes, double[][] Opens, bool[] Stopped, DateOnly[] After, int Extended)> ClosesAsync(SqliteConnection connection, IReadOnlyList<SweepSeries> series, DateOnly through, CancellationToken cancellation)
    {
        var spans = new Dictionary<string, (DateOnly First, DateOnly Last)>(StringComparer.Ordinal);
        var after = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        var afterOpens = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        var sessions = new SortedSet<DateOnly>();

        await using (var command = Command(connection, null, StoredSpans, []))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                spans[reader.GetString(0)] = (Date(reader.GetString(1)), Date(reader.GetString(2)));
            }
        }

        await using (var command = Command(connection, null, StoredAfter, [("$through", Stamp(through))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                var ticker = reader.GetString(0);

                if (!after.TryGetValue(ticker, out var held))
                {
                    after[ticker] = held = [];
                    afterOpens[ticker] = [];
                }

                sessions.Add(Date(reader.GetString(1)));
                held.Add(Statistic.FromPrice(Money.FromStorage(reader.GetString(2))));
                afterOpens[ticker].Add(Statistic.FromPrice(Money.FromStorage(reader.GetString(3))));
            }
        }

        var newest = spans.Values.Select(span => span.Last).Append(through).Max();
        var closes = new double[series.Count][];
        var opens = new double[series.Count][];
        var stopped = new bool[series.Count];
        var extended = 0;

        for (var name = 0; name < series.Count; name++)
        {
            var ticker = series[name].Name.Ticker;
            var history = series[name].Bars.Select(bar => Statistic.FromPrice(bar.Close));
            var stored = spans.TryGetValue(ticker, out var span) ? span : ((DateOnly First, DateOnly Last)?)null;
            var extends = stored is { } held && held.First <= through && after.ContainsKey(ticker);

            closes[name] = extends ? [.. history, .. after[ticker]] : [.. history];
            opens[name] = extends ? [.. series[name].Bars.Select(bar => Statistic.FromPrice(bar.Open)), .. afterOpens[ticker]] : [.. series[name].Bars.Select(bar => Statistic.FromPrice(bar.Open))];
            extended += extends ? 1 : 0;

            var last = series[name].Bars.Length > 0 ? series[name].Bars[^1].Session : DateOnly.MinValue;

            stopped[name] = (stored is { } kept && kept.Last > last ? kept.Last : last) < newest;
        }

        return (closes, opens, stopped, [.. sessions], extended);
    }

    // The round trip in risks from the member reader's per cent of the close.
    static double? CostInRisks(double percent, SetupAnchor anchor) =>
        anchor.Risk > 0 ? percent / 100 * anchor.Entry / anchor.Risk : null;

    sealed record OpenSetup(string Family, string Ticker, DateOnly Session, SetupAnchor Anchor, double? Cost, string End);

    // A stored setup's plan in typical moves, read back off its prices and the member's own move on its session.
    static SetupPlan PlanOf(OpenSetup setup, double move)
    {
        var anchor = setup.Anchor;

        return anchor.Trails
            ? new SetupPlan(anchor.RiskMoves ?? anchor.Risk / move, null, move > 0 ? anchor.Trail!.Value / move : anchor.Trail!.Value, anchor.Cap)
            : new SetupPlan(anchor.RiskMoves ?? anchor.Risk / move, (anchor.Target!.Value - anchor.Entry) / anchor.Risk, null, anchor.Cap);
    }

    async Task InsertAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        SetupRow row,
        bool? picked,
        double? cost,
        SetupRead outcome,
        IReadOnlyList<DateOnly> calendar,
        int at,
        string source,
        CancellationToken cancellation,
        string? insert = null,
        IReadOnlyList<(string Name, object Value)>? more = null,
        bool? otherPass = null)
    {
        await using var command = Command(connection, transaction, insert ?? InsertSetup,
        [
            .. more ?? [],
            ("$index", row.Index), ("$family", row.Family), ("$ticker", row.Ticker), ("$session", Stamp(row.Session)), ("$rule", row.Rule),
            ("$live_pass", row.LivePass ? 1 : 0), ("$picked", picked is { } held ? (held ? 1 : 0) : DBNull.Value),
            ("$other_pass", otherPass is { } passedOthers ? (passedOthers ? 1 : 0) : DBNull.Value),
            ("$cap", row.Anchor.Cap), ("$risk_moves", row.Anchor.RiskMoves is { } moves ? moves : DBNull.Value),
            ("$source", source), ("$pin", LedgerReadings.Version),
            .. SettleParameters(row.Index, row.Family, row.Ticker, row.Session, cost, outcome.Outcome, outcome.Benchmark, calendar, at).Where(parameter => parameter.Name is "$result" or "$benchmark" or "$edge" or "$edge_after_cost" or "$sessions" or "$end" or "$ended_on" or "$settled"),
            ("$cost", cost is { } paid ? paid : DBNull.Value),
            .. FillParameters(outcome),
        ]);

        Money.Bind(command, "$entry", Statistic.ToPrice(row.Anchor.Entry));
        Money.Bind(command, "$stop", Statistic.ToPrice(row.Anchor.Stop));

        if (row.Anchor.Target is { } target)
        {
            Money.Bind(command, "$target", Statistic.ToPrice(target));
        }
        else
        {
            command.Parameters.AddWithValue("$target", DBNull.Value);
        }

        if (row.Anchor.Trail is { } trail)
        {
            Money.Bind(command, "$trail", Statistic.ToPrice(trail));
        }
        else
        {
            command.Parameters.AddWithValue("$trail", DBNull.Value);
        }

        for (var reading = 0; reading < LedgerReadings.Count; reading++)
        {
            command.Parameters.AddWithValue(FormattableString.Invariant($"$r{reading}"), row.Readings[reading] is { } value ? value : DBNull.Value);
        }

        await command.ExecuteNonQueryAsync(cancellation);
    }

    // The result half of a row: its result where its path ended, its benchmark where settled, the edge where both are,
    // the edge after its cost where that is read too, the sessions held, how and when it ended, and whether it is settled.
    static List<(string Name, object Value)> SettleParameters(string index, string family, string ticker, DateOnly session, double? cost, SetupOutcome outcome, BenchmarkReading benchmark, IReadOnlyList<DateOnly> calendar, int at)
    {
        var mean = benchmark.Settled ? benchmark.Mean : null;
        double? edge = outcome.Result is { } result && mean is { } against ? result - against : null;
        double? afterCost = edge is { } held && cost is { } paid ? held - paid : null;
        var endedOn = outcome.Result is not null && at + outcome.Sessions < calendar.Count ? Stamp(calendar[at + outcome.Sessions]) : null;

        return
        [
            ("$index", index), ("$family", family), ("$ticker", ticker), ("$session", Stamp(session)),
            ("$result", outcome.Result is { } figure ? figure : DBNull.Value),
            ("$benchmark", mean is { } settledMean ? settledMean : DBNull.Value),
            ("$edge", edge is { } edgeFigure ? edgeFigure : DBNull.Value),
            ("$edge_after_cost", afterCost is { } afterFigure ? afterFigure : DBNull.Value),
            ("$sessions", outcome.Sessions),
            ("$end", outcome.End),
            ("$ended_on", endedOn is { } day ? day : DBNull.Value),
            ("$settled", outcome.Result is not null && benchmark.Settled ? 1 : 0),
        ];
    }

    async Task<IReadOnlyList<OpenSetup>> OpenAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation)
    {
        var open = new List<OpenSetup>();

        await using var command = Command(connection, null, OpenSetups, [("$index", index), ("$source", NightSource), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var anchor = new SetupAnchor(
                Date(reader.GetString(2)),
                Statistic.FromPrice(Money.FromStorage(reader.GetString(3))),
                Statistic.FromPrice(Money.FromStorage(reader.GetString(4))),
                reader.IsDBNull(5) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(5))),
                reader.IsDBNull(6) ? null : Statistic.FromPrice(Money.FromStorage(reader.GetString(6))),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetDouble(8));

            open.Add(new OpenSetup(reader.GetString(0), reader.GetString(1), anchor.Session, anchor, reader.IsDBNull(9) ? null : reader.GetDouble(9), reader.GetString(10)));
        }

        return open;
    }

    static async Task<LedgerMarket> MarketAsync(SqliteConnection connection, string sql, DateOnly night, CancellationToken cancellation)
    {
        var series = new Dictionary<string, IReadOnlyList<(DateOnly Session, double Close)>>(StringComparer.Ordinal);

        foreach (var name in LedgerMarket.Named)
        {
            var closes = new List<(DateOnly, double)>();

            await using var command = Command(connection, null, sql, [("$series", name), ("$night", Stamp(night))]);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                closes.Add((Date(reader.GetString(1)), Statistic.FromPrice(Money.FromStorage(reader.GetString(2)))));
            }

            if (closes.Count > 0)
            {
                series[name] = closes;
            }
        }

        return new LedgerMarket(series);
    }

    // From 22.8 each name's GICS sector as the companies' rows file it, whatever sector its history carries: on a night the
    // store's own rows, and over the history the pulled companies' and then the store's, a later row replacing an earlier.
    // see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
    internal static async Task<IReadOnlyDictionary<string, string?>> GicsAsync(SqliteConnection connection, bool history, CancellationToken cancellation)
    {
        var gics = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var sql in history ? new[] { PulledSectors, Sectors } : [Sectors])
        {
            await using var command = Command(connection, null, sql, []);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                gics[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return gics;
    }

    // Each name's sector: the one its history carries, else the newest the store files for it.
    static async Task<IReadOnlyDictionary<string, string?>> SectorsAsync(SqliteConnection connection, string sql, IReadOnlyList<SweepName> names, CancellationToken cancellation)
    {
        var sectors = new Dictionary<string, string?>(StringComparer.Ordinal);

        await using var command = Command(connection, null, sql, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            sectors[reader.GetString(0)] = reader.GetString(1);
        }

        foreach (var name in names)
        {
            if (name.Sector is { } sector)
            {
                sectors[name.Ticker] = sector;
            }
        }

        return sectors;
    }

    // Each ticker's filer's facts as first filed, the filer read off the companies the query names, a later row of one
    // ticker's filer replacing an earlier one.
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<FiledFactRow>>> FactsAsync(
        SqliteConnection connection,
        IReadOnlyList<string> filerQueries,
        IEnumerable<string> tickers,
        CancellationToken cancellation,
        string factsOfFiler = FactsOfFiler)
    {
        var filerOf = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var sql in filerQueries)
        {
            await using var command = Command(connection, null, sql, []);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                filerOf[reader.GetString(0)] = SecEdgarArchive.Padded(reader.GetString(1));
            }
        }

        var byFiler = new Dictionary<string, IReadOnlyList<FiledFactRow>>(StringComparer.Ordinal);
        var facts = new Dictionary<string, IReadOnlyList<FiledFactRow>>(StringComparer.Ordinal);

        foreach (var ticker in tickers.Distinct(StringComparer.Ordinal))
        {
            if (!filerOf.TryGetValue(ticker, out var cik))
            {
                continue;
            }

            if (!byFiler.TryGetValue(cik, out var rows))
            {
                var read = new List<FiledFactRow>();

                await using var command = Command(connection, null, factsOfFiler, [("$cik", cik)]);
                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    read.Add(new FiledFactRow(
                        reader.GetString(0),
                        DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        Money.FromStorage(reader.GetString(3)),
                        DateOnly.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        reader.GetString(5),
                        reader.GetString(6)));
                }

                rows = read;
                byFiler[cik] = rows;
            }

            facts[ticker] = rows;
        }

        return facts;
    }

    // Each ticker's filer, padded to ten digits, read through the queries given in their order, a later one's replacing
    // an earlier one's.
    static async Task<Dictionary<string, string>> FilerOfAsync(SqliteConnection connection, IReadOnlyList<string> filerQueries, CancellationToken cancellation)
    {
        var filerOf = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var sql in filerQueries)
        {
            await using var command = Command(connection, null, sql, []);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                filerOf[reader.GetString(0)] = SecEdgarArchive.Padded(reader.GetString(1));
            }
        }

        return filerOf;
    }

    // From 20.8 each ticker's results releases through its filer as the facts are read, each with its reading under the
    // newest reading version whose history read is complete, read through the one reader of the release readings; none
    // where no version is complete, so every release reading is none.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>?> ReleasesAsync(
        SqliteConnection connection,
        IReadOnlyList<string> filerQueries,
        IEnumerable<string> tickers,
        CancellationToken cancellation)
    {
        var versions = await ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation);

        return versions.Count == 0 ? null : await ReleasesUnderAsync(connection, filerQueries, tickers, versions[0], cancellation);
    }

    // A release's largest one-off item, none where its stored text is no gzip the ledger can open, which reads as a release
    // whose phrases found none rather than stopping the build.
    static EquityBrief.Core.EntryCheck.OneOffItem? OneOffOf(byte[] stored)
    {
        try
        {
            return EquityBrief.Core.EntryCheck.OneOffItems.Of(EquityBrief.Core.Releases.ResultsReleases.Decompressed(stored));
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    // From 23.10's second part every results release the store holds through each ticker's filer, oldest first, each by the day
    // the SEC accepted it with the largest one-off item its fixed phrases find and the beat the provider's surprises store within
    // a week of it, which the one-off item's share reads; a night's read takes each filer's newest by the night alone, the one
    // its share reads, so its row and a row rebuilt from the history for the same session carry the same figure.
    // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<LedgerOneOff>>> OneOffsAsync(
        SqliteConnection connection,
        IReadOnlyList<string> filerQueries,
        IEnumerable<string> tickers,
        CancellationToken cancellation,
        DateOnly? newestBy = null)
    {
        var filerOf = await FilerOfAsync(connection, filerQueries, cancellation);
        string[] wanted = [.. tickers.Distinct(StringComparer.Ordinal).Where(filerOf.ContainsKey)];
        var filers = wanted.Select(ticker => filerOf[ticker]).ToHashSet(StringComparer.Ordinal);
        var byFiler = new Dictionary<string, List<(DateOnly On, EquityBrief.Core.EntryCheck.OneOffItem? Item)>>(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = newestBy is null ? StoredReleases : NewestReleasesBy;

            if (newestBy is { } night)
            {
                command.Parameters.AddWithValue("$night", Stamp(night));
            }

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (!filers.Contains(reader.GetString(0)))
                {
                    continue;
                }

                if (!byFiler.TryGetValue(reader.GetString(0), out var held))
                {
                    byFiler[reader.GetString(0)] = held = [];
                }

                held.Add((Date(reader.GetString(1)[..10]), OneOffOf((byte[])reader[2])));
            }
        }

        var beats = new Dictionary<string, List<(DateOnly On, decimal Beat)>>(StringComparer.Ordinal);
        var named = wanted.ToHashSet(StringComparer.Ordinal);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = StoredBeats;

            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                if (named.Contains(reader.GetString(0))
                    && decimal.TryParse(reader.GetString(2), NumberStyles.Number, CultureInfo.InvariantCulture, out var actual)
                    && decimal.TryParse(reader.GetString(3), NumberStyles.Number, CultureInfo.InvariantCulture, out var estimate))
                {
                    if (!beats.TryGetValue(reader.GetString(0), out var held))
                    {
                        beats[reader.GetString(0)] = held = [];
                    }

                    held.Add((Date(reader.GetString(1)), actual - estimate));
                }
            }
        }

        return wanted.ToDictionary(
            ticker => ticker,
            ticker =>
            {
                var own = beats.GetValueOrDefault(ticker) ?? [];

                return (IReadOnlyList<LedgerOneOff>)[.. (byFiler.GetValueOrDefault(filerOf[ticker]) ?? []).Select(release =>
                {
                    var near = own.Where(beat => Math.Abs(beat.On.DayNumber - release.On.DayNumber) <= EquityBrief.Worker.EntryCheck.EntryReader.ReportReachDays).ToArray();

                    return new LedgerOneOff(release.On, release.Item?.Amount, release.Item?.TiedToEarnings, release.Item?.Direction, near.Length > 0 ? near[^1].Beat : null);
                })];
            },
            StringComparer.Ordinal);
    }

    // Each filer's newest results release accepted by the night, the one a night's one-off item's share reads.
    const string NewestReleasesBy = @"
        SELECT d.cik, d.accepted_at, d.text_gzip
        FROM release_document d
        JOIN (SELECT cik, MAX(accepted_at) AS newest FROM release_document WHERE release = 1 AND substr(accepted_at, 1, 10) <= $night GROUP BY cik) n
          ON n.cik = d.cik AND n.newest = d.accepted_at
        WHERE d.release = 1
        ORDER BY d.accepted_at;
    ";

    // Each ticker's results releases through its filer, each with its reading under the version given.
    static async Task<IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>> ReleasesUnderAsync(
        SqliteConnection connection,
        IReadOnlyList<string> filerQueries,
        IEnumerable<string> tickers,
        long version,
        CancellationToken cancellation)
    {
        var filerOf = await FilerOfAsync(connection, filerQueries, cancellation);
        var byFiler = await ReleaseReadings.ForLedgerAsync(connection, version, cancellation);

        return tickers
            .Distinct(StringComparer.Ordinal)
            .Where(filerOf.ContainsKey)
            .ToDictionary(ticker => ticker, ticker => byFiler.GetValueOrDefault(filerOf[ticker]) ?? [], StringComparer.Ordinal);
    }

    // From 20.8 each ticker's results releases under every reading version whose history read is complete, through its
    // filer as the history reads it, which the per-rule test walks the drift's tone variant over; none for a version
    // whose history read is not complete.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    public static async Task<IReadOnlyDictionary<long, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>>> CompleteReleasesAsync(
        SqliteConnection connection,
        IEnumerable<string> tickers,
        CancellationToken cancellation = default)
    {
        string[] wanted = [.. tickers];
        var held = new Dictionary<long, IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>>>();

        foreach (var version in await ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation))
        {
            held[version] = await ReleasesUnderAsync(connection, [PulledFilers, Filers], wanted, version, cancellation);
        }

        return held;
    }

    // From 20.8 the release readings of an index's night rows of the days a slot reads back across before the night, and
    // of its members' readings on those nights, read again from the releases the night read: a release an earlier night
    // could read that no slot had read before it is read in its rows once a slot has, so the night's rows hold what a
    // history built now reads for them. A row whose four stand as read is left as it is, and it returns how many it read
    // again.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    static async Task<int> ReleasesAgainAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly night, LedgerContext context, CancellationToken cancellation)
    {
        var from = Stamp(night.AddDays(-Local.LocalRun.SlotReadsDays));
        var setups = new List<(string Family, string Ticker, DateOnly Session, double?[] Stored)>();

        await using (var command = Command(connection, transaction, NightsBeforeReleases, [("$index", index), ("$source", NightSource), ("$pin", LedgerReadings.Version), ("$from", from), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                setups.Add((reader.GetString(0), reader.GetString(1), Date(reader.GetString(2)), [.. Enumerable.Range(3, 4).Select(at => Held(reader, at))]));
            }
        }

        var again = 0;

        foreach (var (family, ticker, session, stored) in setups)
        {
            var read = context.ReleasesOf(ticker, session);

            if (read.SequenceEqual(stored))
            {
                continue;
            }

            await ExecuteAsync(connection, transaction, ReleasesAgain,
            [
                ("$r0", (object?)read[0] ?? DBNull.Value), ("$r1", (object?)read[1] ?? DBNull.Value), ("$r2", (object?)read[2] ?? DBNull.Value), ("$r3", (object?)read[3] ?? DBNull.Value),
                ("$index", index), ("$family", family), ("$ticker", ticker), ("$session", Stamp(session)), ("$source", NightSource),
            ], cancellation);
            again++;
        }

        var members = new List<(string Ticker, DateOnly Session, double?[] Readings)>();

        await using (var command = Command(connection, transaction, ReadingsBeforeReleases, [("$index", index), ("$pin", LedgerReadings.Version), ("$from", from), ("$night", Stamp(night))]))
        await using (var reader = await command.ExecuteReaderAsync(cancellation))
        {
            while (await reader.ReadAsync(cancellation))
            {
                members.Add((reader.GetString(0), Date(reader.GetString(1)), ReadingsOf(reader.GetString(2))));
            }
        }

        var first = LedgerReadings.IndexOf(LedgerReleases.Columns[0]);

        foreach (var (ticker, session, readings) in members)
        {
            var read = context.ReleasesOf(ticker, session);

            if (readings.Length != LedgerReadings.Count || read.SequenceEqual(readings[first..(first + read.Count)]))
            {
                continue;
            }

            for (var at = 0; at < read.Count; at++)
            {
                readings[first + at] = read[at];
            }

            await ExecuteAsync(connection, transaction, ReadingsAgain, [("$readings", ReadingsText(readings)), ("$index", index), ("$ticker", ticker), ("$session", Stamp(session))], cancellation);
            again++;
        }

        return again;
    }

    // A stored reading's column, none where it holds none.
    static double? Held(SqliteDataReader reader, int at) => reader.IsDBNull(at) ? null : reader.GetDouble(at);

    // A member's readings as stored, read back from the list the night wrote.
    static double?[] ReadingsOf(string text) =>
        [.. System.Text.Json.JsonSerializer.Deserialize<double?[]>(text) ?? []];

    // From 20.8 the releases the history's release readings read, each ticker's through its filer as the history reads
    // it, under the newest reading version whose history read is complete, with that version's cutoff; none where no
    // version is complete. The usefulness table reads them.
    public static async Task<(IReadOnlyDictionary<string, IReadOnlyList<LedgerRelease>> Releases, DateOnly Cutoff)?> HistoryReleasesAsync(
        SqliteConnection connection,
        IEnumerable<string> tickers,
        CancellationToken cancellation = default)
    {
        var versions = await ReleaseReadings.CompleteVersionsAsync(connection, null, cancellation);

        if (versions.Count == 0 || await ReleaseReadings.CutoffAsync(connection, versions[0], cancellation) is not { } cutoff)
        {
            return null;
        }

        return (await ReleasesAsync(connection, [PulledFilers, Filers], tickers, cancellation) ?? new Dictionary<string, IReadOnlyList<LedgerRelease>>(), cutoff);
    }

    // Each ticker's insiders' transactions the four readings read, through its filer as the facts are read and filed on or
    // after the day given, the columns the readings read alone; and the spans the store's insider history holds.
    // see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
    // From 21.4 Yahoo's newest stored answer about each of the stocks given, its ask's day and each rating action's day with
    // Yahoo's word for it, Yahoo's instants read as days in UTC since it files a day and not a moment; none for a stock
    // the store holds no answer for.
    static async Task<IReadOnlyDictionary<string, LedgerActions>> ActionsAsync(SqliteConnection connection, IEnumerable<string> tickers, CancellationToken cancellation)
    {
        var wanted = tickers.ToHashSet(StringComparer.Ordinal);
        var answers = new Dictionary<string, LedgerActions>(StringComparer.Ordinal);

        await using var command = Command(connection, null, NewestAnalystViews, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var ticker = reader.GetString(0);

            if (!wanted.Contains(ticker))
            {
                continue;
            }

            var actions = reader.IsDBNull(2) ? [] : StoredAnalysts.ActionsOf(reader.GetString(2));

            answers[ticker] = new LedgerActions(
                DateOnly.FromDateTime(InstantOf(reader.GetString(1)).UtcDateTime),
                [.. actions.Select(action => (DateOnly.FromDateTime(action.GradedAt.UtcDateTime), action.Action))]);
        }

        return answers;
    }

    // From 21.4 the quarters fetches' trends of each stock's current fiscal year, each fetch read as the session its
    // instant falls on in New York, since a fetch after the close belongs to that session's night; and from 21.6 the
    // night's own trend of each member under the session it was asked on. Oldest first, and on a session holding both
    // the night's last, so the reading takes the night's.
    public static async Task<IReadOnlyDictionary<string, IReadOnlyList<LedgerTrend>>> TrendsAsync(SqliteConnection connection, IEnumerable<string> tickers, CancellationToken cancellation)
    {
        var wanted = tickers.ToHashSet(StringComparer.Ordinal);
        var trends = new Dictionary<string, List<LedgerTrend>>(StringComparer.Ordinal);

        foreach (var (query, night) in new[] { (YearTrends, false), (NightTrends, true) })
        {
            await using var command = Command(connection, null, query, []);
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var ticker = reader.GetString(0);

                if (!wanted.Contains(ticker))
                {
                    continue;
                }

                if (!trends.TryGetValue(ticker, out var rows))
                {
                    trends[ticker] = rows = [];
                }

                rows.Add(new LedgerTrend(
                    night ? DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture) : SessionDayOf(InstantOf(reader.GetString(1))),
                    reader.IsDBNull(2) ? null : Money.FromStorage(reader.GetString(2)),
                    reader.IsDBNull(3) ? null : Money.FromStorage(reader.GetString(3))));
            }
        }

        return trends.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<LedgerTrend>)[.. pair.Value.OrderBy(trend => trend.Session)], StringComparer.Ordinal);
    }

    const string LongSpansOnIndex = "SELECT 1 FROM long_span WHERE index_code = $index LIMIT 1;";

    // Whether the store holds the long history's spans of an index, which every build then reads.
    // see: The standing ledger reads the long history's members and prices from 2019, the list the every-session table reads
    static async Task<bool> LongSpansHeldAsync(SqliteConnection connection, string index, CancellationToken cancellation) =>
        await ScalarAsync(connection, LongSpansOnIndex, [("$index", index)], cancellation) is not null;

    // From the 24.19 correction of 2026-11-25 how many of the newest settlements FINRA published before a session a build reads
    // a stock's report from, the shared code's own from the pin move before the run of 2027-02-06.
    // see: A build reads a stock's short interest only from the two newest settlements FINRA published before the session
    public const int ShortInterestSettlementsRead = LedgerContext.ShortInterestSettlementsRead;

    const string ShortInterestPublished = "SELECT DISTINCT published_on FROM short_interest ORDER BY published_on;";

    // Every day FINRA published a settlement on, oldest first.
    public static async Task<IReadOnlyList<DateOnly>> ShortInterestSettlementsAsync(SqliteConnection connection, CancellationToken cancellation)
    {
        var days = new List<DateOnly>();

        await using var command = Command(connection, null, ShortInterestPublished, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            days.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        return days;
    }

    // Whether a report published on a day is of the newest settlements read before a session, by the shared code's rule.
    public static bool ShortInterestCurrent(IReadOnlyList<DateOnly> settlements, DateOnly reported, DateOnly session) =>
        LedgerContext.ShortInterestCurrent(settlements, reported, session);

    static readonly int ShortInterestAt = LedgerReadings.IndexOf("short_interest_share");

    // A build's short interest on a session, worked by the catalogue's own reading, left none where the report it read is not
    // of the newest settlements read before the session; none given leaves it as the night reads it. Worked after the
    // catalogue's readings, so the readings' version and every rule's pin stand.
    // see: A build reads a stock's short interest only from the two newest settlements FINRA published before the session
    public static void CapShortInterest(double?[] readings, IReadOnlyDictionary<string, IReadOnlyList<LedgerShortInterest>>? shortInterest, IReadOnlyList<DateOnly>? settlements, string ticker, DateOnly session)
    {
        if (settlements is null || readings[ShortInterestAt] is null)
        {
            return;
        }

        if (shortInterest?.GetValueOrDefault(ticker)?.LastOrDefault(report => report.Reported < session) is not { } report || !ShortInterestCurrent(settlements, report.Reported, session))
        {
            readings[ShortInterestAt] = null;
        }
    }

    // From 21.6 FINRA's settlements of each stock's short interest, each under the day FINRA published it, oldest first;
    // none for a stock the store holds no report for.
    public static async Task<IReadOnlyDictionary<string, IReadOnlyList<LedgerShortInterest>>> ShortInterestAsync(SqliteConnection connection, IEnumerable<string> tickers, CancellationToken cancellation)
    {
        var wanted = tickers.ToHashSet(StringComparer.Ordinal);
        var reports = new Dictionary<string, List<LedgerShortInterest>>(StringComparer.Ordinal);

        await using var command = Command(connection, null, ShortInterestReports, []);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var ticker = reader.GetString(0);

            if (!wanted.Contains(ticker))
            {
                continue;
            }

            if (!reports.TryGetValue(ticker, out var rows))
            {
                reports[ticker] = rows = [];
            }

            rows.Add(new LedgerShortInterest(DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetInt64(2)));
        }

        return reports.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<LedgerShortInterest>)pair.Value, StringComparer.Ordinal);
    }

    static readonly TimeZoneInfo SessionZone = SessionZones.ResolveSessionZone(SessionZones.UnitedStates);

    // A stored instant as the clock stores one, and the session it falls on in New York, which is the clock's own reading
    // of a session date, for a source the night's own run wrote after the close.
    static DateTimeOffset InstantOf(string stored) => DateTimeOffset.Parse(stored, CultureInfo.InvariantCulture);

    static DateOnly SessionDayOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, SessionZone).DateTime);

    static async Task<LedgerInsiders> InsidersAsync(
        SqliteConnection connection,
        IReadOnlyList<string> filerQueries,
        IEnumerable<string> tickers,
        DateOnly from,
        CancellationToken cancellation)
    {
        var filerOf = await FilerOfAsync(connection, filerQueries, cancellation);
        var wanted = tickers.Distinct(StringComparer.Ordinal).Where(filerOf.ContainsKey).ToArray();
        var ciks = wanted.Select(ticker => filerOf[ticker]).ToHashSet(StringComparer.Ordinal);
        var byFiler = new Dictionary<string, List<InsiderRow>>(StringComparer.Ordinal);

        await using (var command = Command(connection, null, InsiderRowsFrom, [("$from", Stamp(from))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                var cik = reader.GetString(0);

                if (!ciks.Contains(cik))
                {
                    continue;
                }

                if (!byFiler.TryGetValue(cik, out var rows))
                {
                    byFiler[cik] = rows = [];
                }

                rows.Add(new InsiderRow(
                    reader.GetString(1),
                    Date(reader.GetString(2)),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : Date(reader.GetString(5)),
                    reader.GetString(6),
                    string.Empty,
                    false,
                    reader.GetInt64(7) == 1,
                    null,
                    false,
                    reader.GetInt32(8),
                    Date(reader.GetString(9)),
                    reader.GetString(10),
                    Money.FromStorage(reader.GetString(11)),
                    reader.IsDBNull(12) ? null : Money.FromStorage(reader.GetString(12)),
                    reader.GetInt64(13) == 1,
                    reader.IsDBNull(14) ? null : reader.GetInt64(14) == 1,
                    reader.GetInt64(15) == 1));
            }
        }

        var spans = new List<(DateOnly First, DateOnly Last)>();

        await using (var command = Command(connection, null, InsiderSpansRead, []))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                spans.Add((Date(reader.GetString(0)), Date(reader.GetString(1))));
            }
        }

        return new LedgerInsiders(
            wanted.ToDictionary(ticker => ticker, ticker => (IReadOnlyList<InsiderRow>)(byFiler.GetValueOrDefault(filerOf[ticker]) ?? []), StringComparer.Ordinal),
            new InsiderCoverage(spans));
    }

    // The business readings, the valuation reading and from 22.2 the company's value of the night's setups read again for
    // the tickers given, once the filings refresh has stored what the archive posted before the session; the night's rows
    // alone, each from the facts filed before the setup's session and the two over the closes the night's step read; and
    // from 22.8 the scorecard's readings, over the store's own closes and the sector GICS files. It returns how many rows
    // it read again.
    public async Task<int> BusinessAgainAsync(DateOnly session, IReadOnlyList<string> tickers, CancellationToken cancellation = default)
    {
        if (tickers.Count == 0)
        {
            return 0;
        }

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var facts = await FactsAsync(connection, [Filers], tickers, cancellation);
        var gics = await GicsAsync(connection, history: false, cancellation);
        var places = new Dictionary<string, double?>(StringComparer.Ordinal);
        var values = new Dictionary<string, double?>(StringComparer.Ordinal);
        var cards = new Dictionary<string, Scorecard>(StringComparer.Ordinal);
        var splits = await Bars.SplitDays.ReadAsync(connection, Bars.SplitDays.NightTables, cancellation);

        foreach (var ticker in tickers.Distinct(StringComparer.Ordinal))
        {
            var filed = facts.GetValueOrDefault(ticker) ?? [];
            var parts = ValuationReading.PartsOf(filed, session);
            var held = (IReadOnlyCollection<StoredSplit>?)splits.GetValueOrDefault(ticker) ?? [];
            var prices = await PricesOnAsync(connection, ticker, filed, session, held, cancellation);
            var financial = FundamentalScorecard.IsFinancial(GicsSectors.On(ticker, gics.GetValueOrDefault(ticker), session));

            places[ticker] = prices is null ? null : ValuationReading.Place(parts, prices, session);
            values[ticker] = prices is null ? null : LedgerContext.CompanyValueOf(parts, prices, session);
            cards[ticker] = FundamentalScorecard.Read(filed, session, financial, await StoredPricesAsync(connection, ticker, session, held, cancellation));
        }

        var read = 0;

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var ticker in tickers.Distinct(StringComparer.Ordinal))
        {
            var business = FiledFacts.Read(facts.GetValueOrDefault(ticker) ?? [], session);
            var scorecard = LedgerSetups.ScorecardReadings(cards[ticker]);

            await using var command = Command(connection, transaction, BusinessAgain,
            [
                ("$ticker", ticker),
                ("$session", Stamp(session)),
                ("$source", NightSource),
                ("$revenue_growth", (object?)business.RevenueGrowth ?? DBNull.Value),
                ("$growth_change", (object?)business.GrowthChange ?? DBNull.Value),
                ("$gross_margin_change", (object?)business.GrossMarginChange ?? DBNull.Value),
                ("$operating_margin_change", (object?)business.OperatingMarginChange ?? DBNull.Value),
                ("$cash_over_income", (object?)business.CashOverIncome ?? DBNull.Value),
                ("$value_place", (object?)places[ticker] ?? DBNull.Value),
                ("$company_value", (object?)values[ticker] ?? DBNull.Value),
                .. scorecard.Select(pair => ("$" + pair.Column, (object?)pair.Value ?? DBNull.Value)),
            ]);

            read += await command.ExecuteNonQueryAsync(cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return read;
    }

    // The night's readings that rest on filings read again, once the filings refresh has stored the session before's filings
    // and recorded its day: the four insider readings of its setups and of every member's readings, each from the filings
    // filed before the session over the company's value as the night's step reads it, from its stored closes and those
    // before its year; and every member's sales growth with its change, from the facts filed before the session, so a filing
    // is judged on its own growth on the night it is first read. It returns how many rows it read again, and how many
    // members' sales growth moved.
    // see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
    // see: The buy range of Quality and Fundamentals and the sales growth Fundamentals reads are corrected before the reshuffle of January 2027
    public async Task<(int Rows, int Growth)> FiledReadingsAgainAsync(DateOnly session, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        var tickers = new SortedSet<string>(StringComparer.Ordinal);
        var memberRows = new List<(string Index, string Ticker, string Readings)>();

        await using (var command = Command(connection, null, NightsSetupTickers, [("$session", Stamp(session)), ("$source", NightSource)]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                tickers.Add(reader.GetString(0));
            }
        }

        await using (var command = Command(connection, null, NightsReadings, [("$session", Stamp(session))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                memberRows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
                tickers.Add(reader.GetString(1));
            }
        }

        if (tickers.Count == 0)
        {
            return (0, 0);
        }

        var facts = await FactsAsync(connection, [Filers], tickers, cancellation);
        var insiders = await InsidersAsync(connection, [Filers], tickers, session.AddDays(-InsiderReadings.WindowDays), cancellation);
        var four = new Dictionary<string, InsiderFour>(StringComparer.Ordinal);

        foreach (var ticker in tickers)
        {
            var filed = facts.GetValueOrDefault(ticker) ?? [];
            var prices = await PricesOnAsync(connection, ticker, filed, session, [], cancellation);
            var parts = ValuationReading.PartsOf(filed, session);

            // A member the store matches no filer for holds no entry and reads none, where a filer filing nothing reads nought.
            four[ticker] = insiders.Rows.GetValueOrDefault(ticker) is { } rows
                ? InsiderReadings.Read(rows, insiders.Spans, session, dollars => prices is null ? null : ValuationReading.OverValue(dollars, parts, prices, session))
                : InsiderFour.None;
        }

        var columns = new[] { "insider_net_buy", "insider_buyers", "insider_officer_buy", "insider_unplanned_sale" }.Select(LedgerReadings.IndexOf).ToArray();
        var growthAt = LedgerReadings.IndexOf("revenue_growth");
        var changeAt = LedgerReadings.IndexOf("growth_change");
        var (read, moved) = (0, 0);

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation);

        foreach (var (ticker, readings) in four)
        {
            await using var command = Command(connection, transaction, InsidersAgain,
            [
                ("$ticker", ticker),
                ("$session", Stamp(session)),
                ("$source", NightSource),
                ("$insider_net_buy", (object?)readings.NetBuy ?? DBNull.Value),
                ("$insider_buyers", (object?)readings.Buyers ?? DBNull.Value),
                ("$insider_officer_buy", (object?)readings.OfficerBuy ?? DBNull.Value),
                ("$insider_unplanned_sale", (object?)readings.UnplannedSale ?? DBNull.Value),
            ]);

            read += await command.ExecuteNonQueryAsync(cancellation);
        }

        foreach (var (index, ticker, stored) in memberRows)
        {
            if (System.Text.Json.JsonSerializer.Deserialize<double?[]>(stored) is not { Length: var length } values || length != LedgerReadings.Count)
            {
                continue;
            }

            var readings = four[ticker];
            var business = FiledFacts.Read(facts.GetValueOrDefault(ticker) ?? [], session);

            (values[columns[0]], values[columns[1]], values[columns[2]], values[columns[3]]) = (readings.NetBuy, readings.Buyers, readings.OfficerBuy, readings.UnplannedSale);

            moved += (values[growthAt], values[changeAt]) == (business.RevenueGrowth, business.GrowthChange) ? 0 : 1;
            (values[growthAt], values[changeAt]) = (business.RevenueGrowth, business.GrowthChange);

            await using var command = Command(connection, transaction, ReadingsAgain,
            [
                ("$index", index),
                ("$ticker", ticker),
                ("$session", Stamp(session)),
                ("$readings", System.Text.Json.JsonSerializer.Serialize(values)),
            ]);

            read += await command.ExecuteNonQueryAsync(cancellation);
        }

        // The rows just rewritten are copied again, so every member's readings on every session holds the night's as they stand.
        foreach (var index in memberRows.Select(row => row.Index).Distinct(StringComparer.Ordinal))
        {
            await CopyNightSessionsAsync(connection, transaction, index, session, session, cancellation);
            await CountSessionYearsAsync(connection, transaction, index, session.Year, session.Year, cancellation);
        }

        await transaction.CommitAsync(cancellation);

        return (read, moved);
    }

    // A member's closes on the night and those before its year that its valuation reading reaches, as the night's step
    // reads them; none where the store holds no bar of it.
    static async Task<PriceHistory?> PricesOnAsync(SqliteConnection connection, string ticker, IReadOnlyList<FiledFactRow> facts, DateOnly night, IReadOnlyCollection<StoredSplit> splits, CancellationToken cancellation)
    {
        var bars = new List<SweepBar>();

        await using (var command = Command(connection, null, StoredCloses, [("$ticker", ticker), ("$night", Stamp(night))]))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellation);

            while (await reader.ReadAsync(cancellation))
            {
                bars.Add(new SweepBar(Date(reader.GetString(0)), 0m, 0m, Money.FromStorage(reader.GetString(1)), 0, RawClose: reader.IsDBNull(2) ? 0m : Money.FromStorage(reader.GetString(2))));
            }
        }

        if (bars.Count == 0)
        {
            return null;
        }

        var before = await BeforeTheYearAsync(connection, [(ticker, bars[0].Session, bars[0].Close)], new Dictionary<string, IReadOnlyList<FiledFactRow>>(StringComparer.Ordinal) { [ticker] = facts }, night, cancellation);

        return (before.GetValueOrDefault(ticker) ?? PriceHistory.None).Then(PriceHistory.Of(bars, splits));
    }

    // A stock's closes the store holds to the night and no others, which the scorecard reads on a night, with the splits
    // the night's split tables hold for it.
    static async Task<PriceHistory> StoredPricesAsync(SqliteConnection connection, string ticker, DateOnly night, IReadOnlyCollection<StoredSplit> splits, CancellationToken cancellation)
    {
        var bars = new List<SweepBar>();

        await using var command = Command(connection, null, StoredCloses, [("$ticker", ticker), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            bars.Add(new SweepBar(Date(reader.GetString(0)), 0m, 0m, Money.FromStorage(reader.GetString(1)), 0, RawClose: reader.IsDBNull(2) ? 0m : Money.FromStorage(reader.GetString(2))));
        }

        return PriceHistory.Of(bars, splits);
    }

    // Each name's first stored session and its close there.
    static IEnumerable<(string Ticker, DateOnly First, decimal Close)> FirstSessions(IReadOnlyList<SweepName> names) =>
        names.Where(name => name.Bars.Length > 0).Select(name => (name.Ticker, name.Bars[0].Session, name.Bars[0].Close));

    // Each member's closes before its first stored session that its valuation reading reaches on the night: the sessions
    // of the newest pull holding that first session, from the newest on or before the end of the oldest of the reading's
    // twelve quarters, each close brought to the store's scale by the ratio of the stored close to the pulled close on
    // the first session as the chart averages step brings them, and each close as traded as the pull holds it. A member
    // whose reading reaches no session before its year, or whose first session no pull holds, reads none; no other
    // reading reads them.
    // see: The valuation reading reads the prices before the store's year at the store's scale from the history pulled for those years
    static async Task<IReadOnlyDictionary<string, PriceHistory>> BeforeTheYearAsync(
        SqliteConnection connection,
        IEnumerable<(string Ticker, DateOnly First, decimal Close)> names,
        IReadOnlyDictionary<string, IReadOnlyList<FiledFactRow>> facts,
        DateOnly night,
        CancellationToken cancellation)
    {
        var before = new Dictionary<string, PriceHistory>(StringComparer.Ordinal);

        foreach (var (ticker, first, firstClose) in names)
        {
            if (ValuationReading.OldestDay(ValuationReading.PartsOf(facts.GetValueOrDefault(ticker) ?? [], night)) is not { } oldest || oldest >= first)
            {
                continue;
            }

            string? pull = null;
            var pulledClose = 0m;

            await using (var command = Command(connection, null, PullHoldingFirst, [("$ticker", ticker), ("$first", Stamp(first))]))
            {
                await using var reader = await command.ExecuteReaderAsync(cancellation);

                if (await reader.ReadAsync(cancellation))
                {
                    pull = reader.GetString(0);
                    pulledClose = Money.FromStorage(reader.GetString(1));
                }
            }

            if (pull is null || pulledClose <= 0m)
            {
                continue;
            }

            var ratio = firstClose / pulledClose;
            var (sessions, closes, traded) = (new List<DateOnly>(), new List<double>(), new List<double>());

            await using (var command = Command(connection, null, PulledBeforeTheYear, [("$ticker", ticker), ("$pull", pull), ("$first", Stamp(first)), ("$oldest", Stamp(oldest))]))
            {
                await using var reader = await command.ExecuteReaderAsync(cancellation);

                while (await reader.ReadAsync(cancellation))
                {
                    sessions.Add(Date(reader.GetString(0)));
                    closes.Add(Statistic.FromPrice(Money.FromStorage(reader.GetString(1)) * ratio));
                    traded.Add(reader.IsDBNull(2) ? 0 : Statistic.FromPrice(Money.FromStorage(reader.GetString(2))));
                }
            }

            before[ticker] = new PriceHistory([.. sessions], [.. closes], [.. traded]);
        }

        return before;
    }

    static async Task<IReadOnlyDictionary<string, double>> CostsAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation)
    {
        var costs = new Dictionary<string, double>(StringComparer.Ordinal);

        await using var command = Command(connection, null, Costs, [("$index", index), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            costs[reader.GetString(0)] = reader.GetDouble(1);
        }

        return costs;
    }

    // From 21.4 the book families' picks of the session before the night, marked on the night: a quality setup picked
    // where the live rule's book holds the stock after that session's reshuffle, a Fundamentals setup where the live rule
    // bought it that night; every book row the night wrote for that session is marked, picked or not, and the history's
    // rows keep none, since the two families' steps run after the ledger's and their holdings of a night stand only the
    // night after.
    // see: A book family's setup is each member a reshuffle or a filing leaves at the ledger's gate, held while it clears the hold and never past a year against an equal-weighted hold of the index
    async Task MarkBookPicksAsync(SqliteConnection connection, SqliteTransaction transaction, string index, DateOnly session, LiveRulesRead live, CancellationToken cancellation)
    {
        foreach (var (family, sql, rule) in new[] { (QualityRule.Name, QualityHeld, live.Quality.Rule), (ImprovingRule.Name, ImprovingBought, live.Improving.Rule) })
        {
            var picked = new List<string>();

            await using (var command = Command(connection, transaction, sql, [("$index", index), ("$rule", rule), ("$session", Stamp(session))]))
            await using (var reader = await command.ExecuteReaderAsync(cancellation))
            {
                while (await reader.ReadAsync(cancellation))
                {
                    picked.Add(reader.GetString(0));
                }
            }

            await ExecuteAsync(connection, transaction, UnpickBookRows, [("$index", index), ("$family", family), ("$session", Stamp(session)), ("$source", NightSource)], cancellation);

            foreach (var ticker in picked)
            {
                await ExecuteAsync(connection, transaction, PickBookRow, [("$index", index), ("$family", family), ("$session", Stamp(session)), ("$source", NightSource), ("$ticker", ticker)], cancellation);
            }
        }
    }

    // The stocks each family's list held on the night as the index's own stage stored it, keyed by family; a family that
    // listed nothing is absent, so every stock reads as not picked under it.
    static async Task<IReadOnlyDictionary<string, HashSet<string>>> PicksAsync(SqliteConnection connection, string index, DateOnly night, CancellationToken cancellation)
    {
        var picks = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var large = index == IndexFamilies.LargeIndex;

        await using var command = Command(connection, null, large ? LargePicks : IndexPicks, large ? [("$night", Stamp(night))] : [("$index", index), ("$night", Stamp(night))]);
        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            var family = reader.GetString(1);

            if (!picks.TryGetValue(family, out var held))
            {
                picks[family] = held = new HashSet<string>(StringComparer.Ordinal);
            }

            held.Add(reader.GetString(0));
        }

        return picks;
    }

    async Task AppendAsync(SqliteConnection connection, string runId, string stage, DateTimeOffset startedAt, int rows, string outcome, string detail, CancellationToken cancellation) =>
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

    // The stage's row after a failure outside any index's part, on a connection of its own, and none where the store
    // will not take it: recording the failure is never what stops the night.
    async Task AppendAfterAFailureAsync(string runId, DateTimeOffset startedAt, int rows, string detail, CancellationToken cancellation)
    {
        try
        {
            await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
            await connection.OpenAsync(cancellation);
            await AppendAsync(connection, runId, Stage, startedAt, rows, NotComputed, detail, cancellation);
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

        if (sql.Contains(Worked, StringComparison.Ordinal))
        {
            command.Parameters.AddWithValue("$stopped", Core.Candidates.StoppedStrategies.NamesJson);
        }

        return command;
    }

    static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        await command.ExecuteNonQueryAsync(cancellation);
    }

    static async Task<object?> ScalarAsync(SqliteConnection connection, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation)
    {
        await using var command = Command(connection, null, sql, parameters);
        var value = await command.ExecuteScalarAsync(cancellation);

        return value is DBNull ? null : value;
    }

    static string Stamp(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static DateOnly Date(string stamp) => DateOnly.ParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
