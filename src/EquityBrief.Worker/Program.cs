using Microsoft.Data.Sqlite;
using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Research;
using EquityBrief.Core.Spending;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Data.Migrations;
using EquityBrief.Worker;
using EquityBrief.Worker.Candidates;
using EquityBrief.Worker.Facts;
using EquityBrief.Worker.Fundamentals;
using EquityBrief.Worker.Filter;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.News;
using EquityBrief.Worker.Nights;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.Research;
using EquityBrief.Worker.Rules;
using Microsoft.Extensions.Configuration;

// The nightly run and the overnight queue. Scheduling lives outside the
// application, so this is one command an external scheduler invokes rather than
// a service that schedules itself.
// see: Nothing is written against one operating system

// From the January pin move every run scores the years complete by its New York date, the year in progress counted in nothing.
// see: A year is scored once it is complete, and the bar is three quarters of the scored years from a ninth
IClock startedOn = SystemClock.ForUnitedStatesSessions();
EquityBrief.Core.Sweep.SweepFigures.ScoreThrough(startedOn.SessionDateAt(startedOn.UtcNow));

if (args.Length > 0)
{
    HandRuns.TakeTheMarkOff(args[0]);
}

// A long job and a run started by hand run below the operator's own work, and say first what they run at: a long job on the output
// its log keeps, and any other on the error stream, because a replay's comparison is kept as a record read from its first line.
// see: Every long job runs below the operator's own work, at below-normal priority on at most half the machine's cores
// see: Every worker run started by hand keeps to half the cores below the operator's own work
if (args.Length > 0 && JobLimits.Hold(args[0]) is { } heldAt)
{
    (JobLimits.Verbs.Contains(args[0], StringComparer.Ordinal) ? Console.Out : Console.Error).WriteLine(heldAt);
}

// A run started by hand waits until the night, the picker, the proof, the sweep and a fill check have finished.
// see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs
if (DataRootNow(args) is { } over)
{
    await HandRuns.BeforeAsync(over, args[0], Console.Out);
}

// The run named under the data root for as long as it goes, which the screens' redraw waits for and the merge script refuses on.
// see: The main screens are drawn again only once the night's last writer has finished and never while a night or the picker or a fill check or a sweep runs
using var running = RunningNow(args);

// The strategies the operator stopped, held for the whole run whatever its verb, so none of them works one, lists one or counts one.
// see: A strategy the operator stops has every rule of it retired at one instant, and nothing works it or draws it from then on
using var withoutTheStopped = StoppedStrategies.Use(
    DataRootNow(args) is { } stoppedUnder ? PaperReads.StoppedIn(new StoreLocation(stoppedUnder).DatabaseFile, startedOn.UtcNow) : []);

return (args.Length > 0 ? args[0] : string.Empty) switch
{
    "migrate" => Migrate(),
    "nightly" => await NightlyRun(args),
    "fundamentals" => await FundamentalsFetch(args),
    "research" => await ResearchPass(args),
    "drain" => await Drain(args),
    "off-peak" => await OffPeakVerb(),
    "register" => await Register(args),
    "version" => await VersionWindows(args),
    "filter-counts" => await FilterCountsReport(args),
    "shape" => await Shape(args),
    "filter-history" => await FilterHistoryRun(args),
    "history-pull" => await HistoryPullRun(args),
    "quarters" => await QuartersRun(args),
    "members" => await MembersRun(args),
    "index-families" => await IndexFamiliesRun(args),
    "replay-night" => await ReplayNightRun(args),
    "replay-prepare" => await ReplayPrepareRun(args),
    "replay-compare" => await ReplayCompareRun(args),
    "replay-copy" => await ReplayCopyRun(args),
    "measure-sources" => await MeasureSources(args),
    "measure-search" => await MeasureSearch(args),
    "sweep" => await SweepRun(args),
    "sweep-family" => await SweepFamilyRun(args),
    "sweep-index" => await SweepIndexRun(args),
    "sweep-answer" => await SweepAnswerRun(args),
    "rule-record" => await RuleRecordRun(args),
    "ledger-build" => await LedgerBuildRun(args),
    "ledger-check" => await LedgerCheckRun(args),
    "ledger-next-open" => await LedgerNextOpenRun(args),
    "ledger-exits" => await LedgerExitsRun(args),
    "ledger-score-audit" => await ScoreAuditRun(args),
    "drift-surprises" => await DriftSurprisesRun(),
    "loop-open-floor" => await LoopOpenFloorRun(args),
    "loop-entry-check" => await LoopEntryCheckRun(args),
    "ledger-night" => await LedgerNightRun(),
    "scores" => await ScoresRun(),
    "fill" => await FillRun(args),
    "filings" => await FilingsRun(args),
    "insiders-history" => await InsidersHistoryRun(args),
    "insiders" => await InsidersRun(args),
    "sec-tickers" => await SecTickersRun(args),
    "loop-test" => await LoopTestRun(args),
    "loop-rules" => await LoopRulesRun(args),
    "loop-pooled" => await LoopPooledRun(args),
    "loop-long" => await LoopLongRun(args),
    "loop-links" => await LoopLinksRun(args),
    "loop-apply" => await LoopApplyRun(),
    "loop-month" => await LoopMonthRun(args),
    "loop-ideas" => await LoopIdeasRun(args),
    "sweep-fundamentals" => await SweepFundamentalsRun(args),
    "sweep-ideas" => await SweepIdeasRun(),
    "sweep-family-ideas" => await SweepFamilyIdeasRun(args),
    "sweep-context" => await SweepContextRun(),
    "sweep-wider" => await SweepWiderRun(),
    "label-news" => await LabelNews(args),
    "news-test" => await NewsTest(args),
    "news-study" => await NewsStudy(args),
    "news-fill" => await NewsFill(args),
    "backup" => await BackupRun(args),
    "quote" => await QuoteRun(args),
    "analysts" => await AnalystsRun(args),
    "analyst-ratings" => await AnalystRatingsRun(args),
    "analysts-refresh" => await AnalystsRefreshRun(args),
    "short-interest" => await ShortInterestRun(args),
    "names" => await NamesRun(args),
    "dividends" => await DividendsRun(args),
    "local-run" => await LocalRunVerb(args),
    "releases" => await ReleasesVerb(args),
    "compare-labels" => await CompareLabelsVerb(),
    "compare-reviews" => await CompareReviewsVerb(),
    "publish-site" => await PublishSiteVerb(args),
    "refetch" => await RefetchRun(args),
    "late-bars" => await LateBarsRun(args),
    "entry-readings" => await EntryReadingsRun(),
    "split-names" => await SplitNamesRun(),
    "ticker-join" => await TickerJoinRun(args),
    "session-mark" => await SessionMarkRun(args),
    "data-check" => await DataCheckRun(args),
    "long-members" => await LongMembersRun(args),
    "long-prices" => await LongPricesRun(args),
    "long-facts" => await LongFactsRun(args),
    "filing-text" => await FilingTextRun(args),
    "long-ledger" => await LongLedgerRun(args),
    "sector-splits" => await SectorSplitsRun(args),
    "loop-search" => await LongSearchRun(args),
    "plan-points" => await PlanPointsRun(args),
    "card-plans" => await CardPlansRun(args),
    "outcomes-again" => await OutcomesAgainRun(args),
    "quarters-moved" => await QuartersMovedRun(args),
    "judge-facts" => await JudgeFactsRun(args),
    "judge-naming" => await JudgeNamingRun(args),
    "judge-pick" => await JudgePickRun(args),
    "after-night" => await AfterNightRun(args),
    "judge-replay" => await JudgeReplayVerb(args),
    "split-causes" => await SplitCausesVerb(args),
    "long-history-lists" => await LongHistoryListsVerb(args),
    "income-readings" => await IncomeReadingsVerb(args),
    "fallback-facts" => await FallbackFactsVerb(args),
    "paper-figures" => await PaperFiguresVerb(args),
    "case-words" => await CaseWordsVerb(),
    "trade-stories" => await TradeStoriesVerb(args),
    "notebook-fill" => await NotebookFillVerb(),
    "idea-test" => await IdeaTestVerb(args),
    "book-test" => await BookTestVerb(args),
    "buy-range-widths" => await BuyRangeWidthsVerb(args),
    "shared-account" => await SharedAccountVerb(args),
    "idea-box" => await IdeaBoxVerb(args),
    "pullback-search" => await PullbackSearchVerb(args),
    "recipe" => await RecipeVerb(args),
    "partner" => await PartnerVerb(args),
    "review" => await ReviewVerb(args),
    "picker-past-cases" => await PickerPastCasesVerb(args),
    "picker-held-dropped" => await PickerHeldDroppedVerb(args),
    "picker-lessons" => await PickerLessonsVerb(args),
    "picker-start" => await PickerStartVerb(args),
    "long-fill" => await LongFillVerb(args),
    "order-changes" => await OrderChangesVerb(args),
    "fill-check" => await FillCheckVerb(args),
    "fill-odds" => await FillOddsVerb(args),
    "order-news" => await OrderNewsVerbRun(args),
    "picks-proof" => await PicksProofVerb(args),
    "account-audit" => await AccountAuditVerb(args),
    "site-sweep" => await SiteSweepVerb(args),
    "verdict-sums" => await VerdictSumsVerb(args),
    "month-winners" => await MonthWinnersVerb(args),
    "writers" => await WritersVerb(args),
    "night-note" => await NightNoteVerb(args),
    "survivor-retire" => await SurvivorRetireVerb(args),
    "survivor-start" => await SurvivorStartVerb(args),
    "stop-tests" => await StopTests(args),
    "test-past" => await TestPastVerb(args),
    "tests-end" => await TestsEnd(args),
    _ => NoVerb(),
};

// The data root a verb runs over, none where no verb is given. Settings that cannot be read are refused by the verb itself, in its
// own words.
static string? DataRootNow(string[] args)
{
    try
    {
        return args.Length > 0 && Configuration()[StoreLocation.DataRootKey] is { Length: > 0 } root ? new StoreLocation(root).DataRoot : null;
    }
    catch (Exception unread) when (unread is InvalidOperationException or InvalidDataException or FormatException or IOException)
    {
        return null;
    }
}

// This run's own file under the data root.
static RunningWork? RunningNow(string[] args) => DataRootNow(args) is { } root ? RunningWork.Begin(root, args[0]) : null;

// The night's picks proof, run by the work after the night once its order changes are written and by hand: the read surface
// works it over the store this worker writes and keeps its result, which is then stored as the night's row, and where it did not
// pass one phone message sent where a topic is saved; '--keep' stores what the surface kept alone. Until the order changes are
// written every order the day bought or sold reads as not recorded yet, so a proof worked before them proves nothing.
// see: The picks proof and the site sweep run from the picker's process once the order changes are written, on the read surface of the newest night's copy
static async Task<int> PicksProofVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var from = args.Contains("--keep", StringComparer.Ordinal) ? (DateTimeOffset?)null : RunTheSurface(store, clock, EquityBrief.Worker.Paper.PicksProofKeeper.Stage);

    try
    {
        var kept = await new EquityBrief.Worker.Paper.PicksProofKeeper(clock, store.DatabaseFile, store.DataRoot, PhoneOf(configuration, EquityBrief.Worker.Paper.PicksProofKeeper.Stage))
            .KeepAsync(Console.Out, from);

        return kept is { Warns: true } ? 1 : 0;
    }
    catch (Microsoft.Data.Sqlite.SqliteException failure)
    {
        Console.Error.WriteLine($"{EquityBrief.Worker.Paper.PicksProofKeeper.Stage}: " + failure.Message);

        return 1;
    }
}

// The account audit by hand: every breach on every account on the three indices, as of the newest night or the one named by
// '--night', printed a line each; it writes nothing, to the store or the data root. A list holding any breach exits 1.
// see: Every account is audited from its first day against each sizing and gate rule from the day it began, and a new breach fails the night's proof
static async Task<int> AccountAuditVerb(string[] args)
{
    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);
    var at = Array.IndexOf(args, "--night");
    DateOnly? named = at > 0 && at + 1 < args.Length ? DateOnly.ParseExact(args[at + 1], "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

    if ((named ?? await EquityBrief.Worker.Paper.PicksProofKeeper.NewestNightAsync(store.DatabaseFile)) is not { } night)
    {
        Console.WriteLine("account-audit: the store holds no night, so nothing is audited");

        return 0;
    }

    var breaches = await EquityBrief.Worker.Paper.PicksProofKeeper.AuditAsync(store.DatabaseFile, store.DataRoot, night);

    foreach (var breach in breaches)
    {
        Console.WriteLine(breach.Line);
    }

    var explained = await EquityBrief.Worker.Paper.PicksProofKeeper.CrossingsAsync(store.DatabaseFile, [], night);

    foreach (var (line, (breach, reason)) in explained.Lines.Zip(explained.Differs))
    {
        if (breach is null)
        {
            Console.WriteLine(FormattableString.Invariant($"explained | {line.Who} | {line.Ticker} | {night:yyyy-MM-dd} | {reason}"));
        }
    }

    Console.WriteLine(FormattableString.Invariant($"account-audit: {breaches.Count} breach(es) over every account on the three indices as of {night:yyyy-MM-dd}"));

    return breaches.Count > 0 ? 1 : 0;
}

// The read surface run over this worker's store with the verb named, and the instant it was started, so a result kept before it
// is never taken for this one's.
static DateTimeOffset RunTheSurface(StoreLocation store, EquityBrief.Core.Time.IClock clock, string verb, params string[] flags)
{
    var from = clock.UtcNow;

    if (EquityBrief.Worker.Paper.SiteSweepKeeper.SurfaceFor(AppContext.BaseDirectory, store.DataRoot) is { } surface)
    {
        EquityBrief.Worker.Paper.SiteSweepKeeper.Run(surface, store.DataRoot, [verb, .. flags], Console.Out);
    }
    else
    {
        Console.Error.WriteLine($"{verb}: no read surface is built beside this worker or in the newest night's copy, so the night is kept as not run");
    }

    return from;
}

// The site sweep: the read surface sweeps the pages of the store this worker writes and keeps its result, which is then stored as
// a row of its own, and where it was not clean one phone message sent where a topic is saved; '--keep' stores what the surface
// kept alone. The work after the night sweeps the main pages, with '--main-pages', once its order changes are written. The job of
// its own on Sunday, with '--nights', and the verb by hand sweep every page, the newest night's and the twenty before it's.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
// see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
static async Task<int> SiteSweepVerb(string[] args, bool afterNight = false)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var keep = args.Contains("--keep", StringComparer.Ordinal);
    var reach = EquityBrief.Core.Paper.SiteSweepResult.ReachOf(args);
    string[] flags = reach == EquityBrief.Core.Paper.SiteSweepResult.MainPages ? [EquityBrief.Core.Paper.SiteSweepResult.MainPagesFlag] : [EquityBrief.Core.Paper.SiteSweepResult.NightsFlag];

    // The sweep of every page begins beside none of the night, the picker, the monthly run and the Sunday research, waiting for
    // them up to its bound and running nothing where one still holds. It says it waits while it waits, and names itself as
    // running once its wait has ended.
    // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
    if (reach == EquityBrief.Core.Paper.SiteSweepResult.EveryPage && !keep)
    {
        using var waiting = RunningWork.Waiting(store.DataRoot, args[0]);

        if (await EquityBrief.Worker.Paper.SiteSweepKeeper.WaitForNightsAsync(store.DataRoot, clock, wait => Task.Delay(wait), Console.Out) is { } held)
        {
            Console.Error.WriteLine($"{EquityBrief.Worker.Paper.SiteSweepKeeper.Stage}: {held} still held after {EquityBrief.Worker.Paper.SiteSweepKeeper.NightsWait.TotalHours:0} hours, so the twenty nights were not swept");

            return 3;
        }
    }

    // Run from the work after the night it is named by that work's own file.
    using var sweeping = afterNight ? null : RunningWork.Begin(store.DataRoot, args[0], waited: true);

    var from = keep ? (DateTimeOffset?)null : RunTheSurface(store, clock, EquityBrief.Worker.Paper.SiteSweepKeeper.Stage, flags);

    try
    {
        var kept = await new EquityBrief.Worker.Paper.SiteSweepKeeper(clock, store.DatabaseFile, store.DataRoot, PhoneOf(configuration, EquityBrief.Worker.Paper.SiteSweepKeeper.Stage))
            .KeepAsync(Console.Out, from, keep ? null : reach);

        return kept is { Warns: true } ? 1 : 0;
    }
    catch (Microsoft.Data.Sqlite.SqliteException failure)
    {
        Console.Error.WriteLine($"{EquityBrief.Worker.Paper.SiteSweepKeeper.Stage}: " + failure.Message);

        return 1;
    }
}

// The ntfy topic read from the worker's settings alone, the secrets file holding it, and never printed: the line names the
// setting where a topic is saved, and nothing is said where none is.
// see: Phone messages go through ntfy on a topic only the secrets file holds and carry tickers, prices and dates alone
static NtfyMessages PhoneOf(Microsoft.Extensions.Configuration.IConfiguration configuration, string verb)
{
    var topic = NtfyTopic.Read(configuration[NtfyTopic.SettingName]);

    if (topic is not null)
    {
        Console.WriteLine($"{verb}: the ntfy topic is saved at '{NtfyTopic.SettingName}'");
    }

    return NtfyMessages.Live(topic);
}

// A night's order changes on the three indices, printed, and with '--word' written and sent; run by the AI stock picker's
// process after its picks, or by hand for a night named.
// see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
static async Task<int> OrderChangesVerb(string[] args)
{
    // The off-peak run's guard: the newest night's lists written where no run wrote them, so a night whose picker never
    // reached its end still has them before the next open.
    if (args.Contains("--missing", StringComparer.Ordinal))
    {
        var configuration = Configuration();
        var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
        var unwritten = await EquityBrief.Worker.Paper.OrderChangesRun.NewestUnwrittenAsync(store.DatabaseFile);

        if (unwritten is not { } missing)
        {
            Console.Out.WriteLine("order-changes: the newest night's order changes are written already");

            return 0;
        }

        Console.Out.WriteLine(FormattableString.Invariant($"order-changes: no run wrote the order changes of {missing:yyyy-MM-dd} or the last one failed, so they are written now"));

        return await OrderChangesAfter(missing, word: true, quiet: await EquityBrief.Worker.Paper.OrderChangesRun.WrittenAsync(store.DatabaseFile, missing));
    }

    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--night") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
    {
        Console.Error.WriteLine("order-changes: give '--night <yyyy-MM-dd>', with '--word' to write the lists and send the message, '--word --quiet' to write a night's lists again with no message, '--states' to write a night's plan states alone, or '--missing' to write the newest night's where no run wrote them.");

        return 2;
    }

    // Every picker account on each index walked both ways, each trade's shares, cost and the cash it left, writing nothing.
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    if (args.Contains("--accounts", StringComparer.Ordinal))
    {
        var configuration = Configuration();
        var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

        await new EquityBrief.Worker.Paper.OrderChangesRun(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, NtfyMessages.Live(null)).ReportAsync(night, Console.Out);

        return 0;
    }

    // A night's plan states alone, for a night the record was not written for; its order changes are not written again.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    if (args.Contains("--states", StringComparer.Ordinal))
    {
        var configuration = Configuration();
        var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

        await new EquityBrief.Worker.Paper.OrderChangesRun(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, NtfyMessages.Live(null)).StatesAsync(night, Console.Out);

        return 0;
    }

    return await OrderChangesAfter(night, args.Contains("--word", StringComparer.Ordinal), args.Contains("--quiet", StringComparer.Ordinal));
}

static async Task<int> OrderChangesAfter(DateOnly night, bool word, bool quiet = false, CancellationToken cancellation = default)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var started = clock.UtcNow;

    try
    {
        await new EquityBrief.Worker.Paper.OrderChangesRun(clock, store.DatabaseFile, store.DataRoot, PhoneOf(configuration, EquityBrief.Worker.Paper.OrderChangesRun.Stage))
            .RunAsync(night, word, Console.Out, cancellation, quiet: quiet);

        return 0;
    }
    catch (Exception failure) when (!cancellation.IsCancellationRequested)
    {
        Console.Error.WriteLine("order-changes: " + failure.Message);

        // Whatever stopped it, what follows it runs, and Home and the Run page say so until a run writes the night's; a store too
        // busy to take the row keeps the line above.
        // see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
        if (word)
        {
            try
            {
                await EquityBrief.Worker.Paper.OrderChangesRun.RecordFailureAsync(store.DatabaseFile, night, started, clock.UtcNow, failure.Message);
            }
            catch (Microsoft.Data.Sqlite.SqliteException unwritten)
            {
                Console.Error.WriteLine("order-changes: the failure is not on the run log: " + unwritten.Message);
            }
        }

        return 1;
    }
}

// The session's checks, a process of its own outside the night: a run reads at once when it starts, whatever second, as the
// newest of the day's checks at 10 am, 3 pm and 4:30 pm in New York its start has passed, and never waits for a later one; it
// reads every waiting order and open trade from the provider's live quote a page of symbols a request, the news again of each
// stock that reached its buy price, and with '--word' writes them, sends the messages and publishes the read-only copy's
// Reached today again where a copy is held. '--now', the same, is still taken. A start before the day's first check is the
// morning's read before the open and none of the checks.
// see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
// see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
static async Task<int> FillCheckVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    EquityBrief.Core.Time.IClock clock = SystemClock.ForUnitedStatesSessions();
    var word = args.Contains("--word", StringComparer.Ordinal);

    if (EquityBrief.Core.Quotes.ReachChecks.CheckFor(clock.UtcNow, clock.SessionZone) is not { } check)
    {
        Console.WriteLine(FormattableString.Invariant($"fill-check: {clock.SessionDateAt(clock.UtcNow):yyyy-MM-dd} is no trading day, so nothing is asked"));

        return 0;
    }

    var slot = check.Slot;
    var beforeTheChecks = OrderNewsDays.BeforeTheChecks(clock.UtcNow, clock.SessionZone);

    using var held = RunningWork.Begin(store.DataRoot, args[0], waited: true);

    var phone = PhoneOf(configuration, EquityBrief.Worker.Paper.FillCheck.Stage);

    if (beforeTheChecks)
    {
        return await BeforeTheOpen(configuration, store, clock, phone, word);
    }

    var watched = await EquityBrief.Worker.Paper.FillCheck.WatchedAsync(clock, store.DatabaseFile, store.DataRoot, check.Day);
    var feed = EodhdDayLowFeed.Live(configuration[EodhdBulkPriceFeed.BaseAddressKey], new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty));
    int ran;

    try
    {
        ran = await new EquityBrief.Worker.Paper.FillCheck(
                clock,
                store.DatabaseFile,
                feed,
                phone,
                (day, at, stocks, stop) => NewsReaderOf(configuration, store, clock, phone)
                    .ReadAsync(day, EquityBrief.Core.Quotes.ReachChecks.Key(at), clock.UtcNow + EquityBrief.Worker.Paper.FillCheck.NewsWithin, Console.Out, stop, stocks),
                (day, reached, stop) => NewsReaderOf(configuration, store, clock, phone)
                    .AfterPressesAsync(day, reached, clock.UtcNow + EquityBrief.Worker.Paper.FillCheck.NewsWithin, Console.Out, stop))
            .RunAsync(check.Day, slot, watched, word, Console.Out);
    }
    catch (ProviderRefusal refusal)
    {
        Console.Error.WriteLine("fill-check: " + refusal.Message);

        return 1;
    }

    // The read-only copy's Reached today drawn again and uploaded, where a copy is held to draw it into.
    // see: The read-only copy holds Reached today and is published again after each check, the one page of it drawing a live quote
    if (word && ran == 0)
    {
        await PublishSiteVerb([EquityBrief.Core.Cloudflare.PublishedSite.Verb, EquityBrief.Core.Cloudflare.PublishedSite.ReachedOnly, EquityBrief.Core.Cloudflare.PublishedSite.Upload]);
    }

    return ran;
}

// The morning's read as the price checks' task starts it before the day's first check. Where the local model's settings are
// refused nothing can be read, which the phone is told as of a read that broke off.
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
static async Task<int> BeforeTheOpen(Microsoft.Extensions.Configuration.IConfiguration configuration, StoreLocation store, IClock clock, NtfyMessages phone, bool word)
{
    OrderNewsReader reader;

    try
    {
        reader = NewsReaderOf(configuration, store, clock, phone);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("order-news: " + refused.Message);

        if (word)
        {
            Console.WriteLine("order-news: broken off" + PhoneMessages.After(await OrderNewsReader.BrokenOffAsync(phone, clock.SessionDateAt(clock.UtcNow))));
        }

        return 1;
    }

    return await OrderNewsVerb.BeforeTheChecksAsync(reader, clock, word, Console.Out, Console.Error);
}

// The fill odds of an index's live rules from the ledger's past orders, by hand: the orders printed, and with '--word' walked
// and written.
// see: A waiting order's fill odds are how often the ledger's past orders of its rule this far away with as long left filled before their last day
static async Task<int> FillOddsVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Loop.FillOddsTest(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(VerbArguments.Value(args, "--index") ?? string.Empty, args.Contains("--word", StringComparer.Ordinal));
}

// The second sources' fill: the holes inside each code's own prices on the three indices printed with what it would ask,
// and asked of Yahoo, then Stooq, then Tiingo and written only with '--word'. Tiingo is asked only where its key is set, the
// key read here alone and handed to the feed, which sends it in the request's header and nowhere else.
// see: A hole inside a code's own prices is filled from a second source's traded prices where they hold one ratio to the store's on each side, never interpolated
static async Task<int> LongFillVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var stated = configuration[TiingoCredentials.ApiKeyName];
    var key = string.IsNullOrWhiteSpace(stated) ? null : new TiingoCredentials(stated);

    Console.WriteLine(key is null
        ? $"long-fill: no Tiingo key is set at '{TiingoCredentials.ApiKeyName}', so Tiingo is not asked"
        : $"long-fill: the Tiingo key is set at '{TiingoCredentials.ApiKeyName}'");

    var word = args.Contains("--word", StringComparer.Ordinal);
    var clock = SystemClock.ForUnitedStatesSessions();
    var fill = new EquityBrief.Worker.History.SecondSourceFill(store.DatabaseFile, clock, SecondSourcePriceFeed.Live(key), key is not null);
    var ledger = new EquityBrief.Worker.Ledger.SetupLedger(clock, store.DatabaseFile);

    // Every wild close settled from the store alone, asking no source.
    // see: Every wild close is settled from the store alone, kept within its session's range on half its 50-day volume and marked otherwise
    if (args.Contains("--settle", StringComparer.Ordinal) && args.Contains("--store", StringComparer.Ordinal))
    {
        await fill.SettleFromStoreAsync(word, Console.Out);

        return 0;
    }

    // The named corrected codes whose rows are not written again, marked unreliable from their first corrected session on.
    // see: A corrected code whose rows are not written again is marked unreliable from its first corrected session on
    if (VerbArguments.Value(args, "--mark-codes") is { } marking)
    {
        await fill.MarkCodesAsync(marking.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal), word, Console.Out);

        return 0;
    }

    // And the 20 corrected stock-sessions drawn for the operator with the closes their settling recorded, asking no source.
    if (args.Contains("--proof", StringComparer.Ordinal) && args.Contains("--store", StringComparer.Ordinal))
    {
        await fill.ProofFromStoreAsync(20, VerbArguments.Value(args, "--seed") ?? "24.19", Console.Out);

        return 0;
    }

    // The S&P 500's membership proof: each drawn difference named in the file, a line of its code, its session and which side
    // holds it, "table" or "ledger", held to IVV's N-PORT filings on each side under the archive's agent; it writes nothing.
    // see: The S&P 500's membership proof holds each drawn difference to IVV's N-PORT filings on each side of its session
    if (args.Contains("--members", StringComparer.Ordinal))
    {
        var drawn = VerbArguments.Value(args, "--draws") is { Length: > 0 } path ? await File.ReadAllLinesAsync(path) : [];
        var draws = drawn.Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length == 3)
            .Select(parts => new EquityBrief.Core.History.MembershipProof.Draw(parts[0], DateOnly.ParseExact(parts[1], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), parts[2] == "table"))
            .ToArray();

        if (draws.Length == 0)
        {
            Console.WriteLine("long-fill: '--members' reads its draws from '--draws <file>', a line of a code, a session and 'table' or 'ledger' each");

            return 2;
        }

        var archive = SecEdgarFundSnapshotFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));

        await fill.MembersAsync(draws, archive, Console.Out);

        return 0;
    }

    // From the 24.19 closing plan's item 3 the check on the three indices settled, item 4's recheck of the corrected codes, and
    // the addition's draws.
    // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
    if (args.Contains("--settle", StringComparer.Ordinal))
    {
        var differences = new List<EquityBrief.Core.History.SessionDifference>();

        foreach (var index in EquityBrief.Core.History.LongSpans.Larger)
        {
            await ledger.SessionCheckAsync(index, Console.Out);
            differences.AddRange(ledger.LastDifferences);
        }

        // With '--unasked' the differences off their own prices are marked asking no source.
        if (args.Contains("--unasked", StringComparer.Ordinal))
        {
            await fill.MarkUnaskedAsync(differences, word, Console.Out);

            return 0;
        }

        await fill.SettleAsync(differences, word, Console.Out);

        return 0;
    }

    if (args.Contains("--recheck", StringComparer.Ordinal))
    {
        var corrected = await fill.CorrectedOnAsync();
        var differences = new List<EquityBrief.Core.History.SessionDifference>();

        foreach (var index in EquityBrief.Core.History.LongSpans.Larger)
        {
            var pairs = corrected.Where(one => one.Index == index).Select(one => (one.Ticker, one.Session)).ToHashSet();

            if (pairs.Count > 0)
            {
                await ledger.SessionCheckAsync(index, Console.Out, only: pairs);
                differences.AddRange(ledger.LastDifferences);
            }
        }

        await fill.ProveAsync(differences, word, Console.Out);

        return 0;
    }

    if (args.Contains("--sample", StringComparer.Ordinal))
    {
        var count = int.TryParse(VerbArguments.Value(args, "--count"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var asked) ? asked : 1000;
        var codes = int.TryParse(VerbArguments.Value(args, "--codes"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var most) ? most : 250;

        await fill.SampleAsync(count, codes, VerbArguments.Value(args, "--seed") ?? "24.19", word, Console.Out);

        return 0;
    }

    if (args.Contains("--proof", StringComparer.Ordinal))
    {
        await fill.ProofDrawAsync(20, VerbArguments.Value(args, "--seed") ?? "24.19", word, Console.Out);

        return 0;
    }

    // see: Stooq is left out of the fill, its match widened to 0.25% for closes and 0.5% for volumes and the close calls asked again by name
    var again = VerbArguments.Value(args, "--again") is { } named
        ? named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal)
        : null;

    await fill.RunAsync(word, Console.Out, again);

    return 0;
}

// The reviewer on '--index <code>' for '--night <yyyy-MM-dd>': its picks and members printed, and what history expected of
// each written only with '--word'.
// see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
static async Task<int> ReviewVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var desk = new EquityBrief.Worker.Loop.ReviewerDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out);
    var word = args.Contains("--word", StringComparer.Ordinal);

    // '--pending' reviews every index-night holding a listed pick and no review, as the off-peak run's last step does; with
    // '--from yyyy-MM-dd' a book's holdings and a survivor's picks from that night, earlier than the pending review reads them.
    if (args.Contains("--pending", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--from") is { } given)
        {
            if (!DateOnly.TryParseExact(given, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
            {
                Console.Error.WriteLine("review: name the first night with '--from yyyy-MM-dd'");

                return 2;
            }

            return await desk.PendingAsync(word, from: from);
        }

        return await desk.PendingAsync(word);
    }

    // '--rework' reviews again every index-night reviewed from stored readings shorter than the list, and works again the
    // cards' odds of the newest nights worked from them, each as a second pass beside the first.
    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
    if (args.Contains("--rework", StringComparer.Ordinal))
    {
        return await desk.ReworkAsync(word);
    }

    if (VerbArguments.Value(args, "--index") is not { } index
        || !DateOnly.TryParseExact(VerbArguments.Value(args, "--night") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
    {
        Console.Error.WriteLine("review: name an index with '--index' and a night with '--night yyyy-MM-dd', or '--pending' for every night not yet reviewed, and '--word' to write");

        return 2;
    }

    return await desk.RunAsync(index, night, word);
}

// Each index's picker version made from the past cases, once: what it would make printed, and made only with '--word'.
// see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
static async Task<int> PickerPastCasesVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    await new EquityBrief.Worker.Judge.JudgeVersionDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
        .MakePastCasesAsync(args.Contains("--word", StringComparer.Ordinal), Console.Out);

    return 0;
}

// Each index's picker version striking out its account's stocks, once: what it would make printed, and made only with '--word'.
// see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
static async Task<int> PickerHeldDroppedVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    await new EquityBrief.Worker.Judge.JudgeVersionDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
        .MakeHeldDroppedAsync(args.Contains("--word", StringComparer.Ordinal), Console.Out);

    return 0;
}

// A picker's version made from a month's lessons or from one of its own rules that passed: what it would make printed, and made only
// with '--word', which is the operator's yes and the only way one starts.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
static async Task<int> PickerStartVerb(string[] args)
{
    bool Given(string option, out long id) =>
        long.TryParse(VerbArguments.Value(args, option) ?? string.Empty, NumberStyles.None, CultureInfo.InvariantCulture, out id);

    var (lesson, rule) = (Given("--lesson", out var month), Given("--rule", out var line));

    if (lesson == rule)
    {
        Console.Error.WriteLine("picker-start: give '--lesson <id>' or '--rule <id>', and '--word', which is your yes to starting it.");

        return 2;
    }

    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);
    var desk = new EquityBrief.Worker.Judge.JudgeVersionDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile);

    return lesson
        ? await desk.StartLessonsAsync(month, VerbArguments.Has(args, "--word"), Console.Out)
        : await desk.StartRuleAsync(line, VerbArguments.Has(args, "--word"), Console.Out);
}

// The AI stock picker's lessons for each index by hand, as the monthly run asks them; with '--measure' the model asked once over
// constructed months and nothing written.
// see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
static async Task<int> PickerLessonsVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("picker-lessons: " + refused.Message);

        return 2;
    }

    var desk = new EquityBrief.Worker.Judge.PickerLessonDesk(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot);
    var outcome = args.Contains("--measure", StringComparer.Ordinal) ? await desk.MeasureAsync(Console.Out) : await desk.RunAsync(Console.Out);

    return outcome.Outcome == LocalRun.Finished ? 0 : 1;
}

// The trained partner on '--index <code>': its rows on each side of 2015 printed, and its trees fitted and its tables written
// only with '--word'.
// see: The trained partner learns each index's members over 2005 to 2014 and is checked on 2015 to 2018, and its tables name no stock and read nothing from 2019
static async Task<int> PartnerVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("partner: name an index with '--index', GSPC, MID or SML, and '--word' to fit");

        return 2;
    }

    return await new EquityBrief.Worker.Loop.PartnerDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(index, args.Contains(EquityBrief.Worker.Loop.PartnerDesk.WordFlag, StringComparer.Ordinal), stockReadings: args.Contains(EquityBrief.Worker.Loop.PartnerDesk.StockReadingsFlag, StringComparer.Ordinal));
}

// A reading recipe entered with '--add <line> --words <words>', its source '--source' or the operator's, refused outside the
// grammar and what it lacks listed for the operator; or with '--run --index <code>' each recipe not yet run on the index
// printed, and worked over the every-session table only with '--word'.
// see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue
static async Task<int> RecipeVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var desk = new EquityBrief.Worker.Loop.RecipeDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out);

    if (VerbArguments.Value(args, "--add") is { } line)
    {
        return await desk.EnterAsync(line, VerbArguments.Value(args, "--words") ?? line, VerbArguments.Value(args, "--source") ?? EquityBrief.Worker.Loop.RecipeDesk.OperatorSource);
    }

    if (args.Contains("--run", StringComparer.Ordinal) && VerbArguments.Value(args, "--index") is { } index)
    {
        return await desk.RunAsync(index, args.Contains(EquityBrief.Worker.Loop.RecipeDesk.WordFlag, StringComparer.Ordinal));
    }

    Console.Error.WriteLine("recipe: '--add <line> --words <words>' enters a recipe, '--run --index <code>' lists what a run would work, with '--word' to run it");

    return 2;
}

// The pullbacks' search on one index: its lines, their count and the time measured on the live setting's line printed, and
// every line walked and judged together only with '--word'.
// see: The pullbacks' search walks the swing filter's dials as grammar lines, chosen on 2005 to 2018 and judged together from 2019
static async Task<int> PullbackSearchVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Loop.PullbackSearch(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(VerbArguments.Value(args, "--index") ?? "GSPC", args.Contains("--word", StringComparer.Ordinal));
}

// The idea box's worker for the press named with '--press <id>', as the box's press starts it and as it is run by hand: the
// idea typed read by the pinned local model into one grammar line, under the local model's lock.
// see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
static async Task<int> IdeaBoxVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!long.TryParse(VerbArguments.Value(args, "--press"), NumberStyles.None, CultureInfo.InvariantCulture, out var press))
    {
        Console.Error.WriteLine("idea-box: name the press with '--press <id>'.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("idea-box: " + refused.Message);

        return 1;
    }

    return await new EquityBrief.Worker.Loop.IdeaBoxReader(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot)
        .RunAsync(press, Console.Out);
}

// The buy range's widths test over every index, or with '--index <code>' one, each width's figures written beside the
// open's and the width each index's early years chose marked, with '--picker' under the AI stock picker's menu over every
// setup the price families flagged, and with '--every-member' over every member on every session the every-session table
// holds; no plan uses a width before the operator approves one.
// see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index
static async Task<int> BuyRangeWidthsVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Loop.RangeWidthTest(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(VerbArguments.Value(args, "--index"), args.Contains(EquityBrief.Worker.Loop.RangeWidthTest.PickerFlag, StringComparer.Ordinal), args.Contains(EquityBrief.Worker.Loop.RangeWidthTest.EveryMemberFlag, StringComparer.Ordinal));
}

// The shared account's test on the index '--index <code>' names, or with '--again' its accounts walked again from the picks its last
// run kept. It asks for nothing needing a key, so it reads no secrets file.
// see: An index's shared account is tested on every order its six strategies would have placed before one opens on paper
// see: The secrets file is read by the worker alone, and no script or command or error prints any of it
static async Task<int> SharedAccountVerb(string[] args)
{
    var configuration = WorkerConfiguration.WithoutSecrets(AppContext.BaseDirectory);
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.SharedAccounts.SharedAccountTest(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(VerbArguments.Value(args, "--index"), args.Contains(EquityBrief.Worker.SharedAccounts.SharedAccountTest.AgainFlag, StringComparer.Ordinal), args.Contains(EquityBrief.Worker.SharedAccounts.SharedAccountTest.ChecksFlag, StringComparer.Ordinal));
}

// Fills the notebook with every idea the store holds a test of, and the operator's two waiting for their shapes; a fill run
// again writes only what it has not.
// see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
static async Task<int> NotebookFillVerb()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var runId = FormattableString.Invariant($"{EquityBrief.Worker.Loop.NotebookFill.Verb}-{clock.UtcNow.UtcDateTime:yyyyMMddTHHmmssZ}");

    foreach (var count in await new EquityBrief.Worker.Loop.NotebookFill(clock, store.DatabaseFile).FillAsync(runId))
    {
        Console.Out.WriteLine(FormattableString.Invariant($"{EquityBrief.Worker.Loop.NotebookFill.Verb}: {count.Source}: {count.Held} held, {count.Before} in the notebook before, {count.Written} written"));
    }

    return 0;
}

// The one tester over the lines given with '--line' or one a line in the file named with '--file', every line of the run
// judged together, each written to the notebook under the source named with '--source', the operator's by default.
// see: An idea is one line of a closed grammar that code parses into one canonical line and tests with no build session
static async Task<int> IdeaTestVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var lines = LinesGiven(args);

    if (lines.Count == 0)
    {
        Console.Error.WriteLine("idea-test: give each idea with '--line \"<grammar line>\"', or '--file <path>' holding one a line, and '--source' as 'the operator', 'the researcher', 'the idea box' or 'the picker'.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.IdeaTestRun(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out) { PicksFile = VerbArguments.Value(args, "--picks") }
        .RunAsync(lines, VerbArguments.Value(args, "--source") ?? "the operator");
}

// The lines a test is given: each after '--line', and one a line in the file named with '--file', its comments left out.
static List<string> LinesGiven(string[] args)
{
    var lines = new List<string>();

    for (var at = 0; at < args.Length - 1; at++)
    {
        if (args[at] == "--line")
        {
            lines.Add(args[at + 1]);
        }
    }

    if (VerbArguments.Value(args, "--file") is { } file)
    {
        lines.AddRange(File.ReadAllLines(file).Where(line => line.Trim().Length > 0 && !line.TrimStart().StartsWith('#')));
    }

    return lines;
}

// The one tester over the book lines given as 'idea-test' is given its own, each walked over every member of its index on
// every session from 2005 and judged in points a month, every book of the run together.
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
static async Task<int> BookTestVerb(string[] args)
{
    var verb = EquityBrief.Worker.Loop.BookTestRun.Verb;
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var lines = LinesGiven(args);

    if (lines.Count == 0)
    {
        Console.Error.WriteLine($"{verb}: give each book with '--line \"<book line>\"', or '--file <path>' holding one a line, and '--source' as 'idea-test' reads it.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.BookTestRun(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .LinesAsync(lines, VerbArguments.Value(args, "--source") ?? "the operator", args.Contains("--measure"));
}

// Read-only: every paper account's figures on each index, or with '--index <code>' one, as of a stored night named with
// '--session <yyyy-MM-dd>', worked by the function the page works them by, under the account settings the page reads.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
static async Task<int> PaperFiguresVerb(string[] args)
{
    var verb = EquityBrief.Worker.Paper.PaperFiguresRun.Verb;

    if (VerbArguments.Value(args, "--session") is not { } named
        || !DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
    {
        Console.Error.WriteLine($"{verb}: give '--session <yyyy-MM-dd>', a stored night, and '--index <code>' for one index.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var settings = EquityBrief.Worker.Paper.PaperFiguresRun.SettingsOf(store.DataRoot);
    IReadOnlyList<string> indices = VerbArguments.Value(args, "--index") is { } index ? [index] : EquityBrief.Worker.Paper.PaperFiguresRun.Indices;

    foreach (var code in indices)
    {
        foreach (var one in await EquityBrief.Worker.Paper.PaperFiguresRun.ReadAsync(store.DatabaseFile, code, night, settings))
        {
            Console.Out.WriteLine($"{verb}: " + EquityBrief.Worker.Paper.PaperFiguresRun.Line(code, one));
        }
    }

    return 0;
}

// The verdict sums, after each monthly run and by hand: it waits by itself for the night, the picker, the proof, the sweep, a
// fill check and the monthly run, and ends at once where another sums run waits or runs. '--proof' writes the proof page under
// the data root and no row; '--treasury <folder>' reads the Treasury's yearly files captured there. It asks for nothing needing
// a key, so it reads no secrets file, whoever started it.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: The secrets file is read by the worker alone, and no script or command or error prints any of it
static async Task<int> VerdictSumsVerb(string[] args)
{
    var configuration = WorkerConfiguration.WithoutSecrets(AppContext.BaseDirectory);
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    ITreasuryYieldFeed feed = VerbArguments.Value(args, "--treasury") is { } captured
        ? RecordedTreasuryYieldFeed.FromFolder(captured)
        : TreasuryParYieldFeed.Live();

    try
    {
        return await new EquityBrief.Worker.Verdicts.VerdictSums(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, feed)
            .RunAsync(args.Contains("--proof", StringComparer.Ordinal), Console.Out);
    }
    catch (Exception failure) when (failure is SqliteException or IOException or InvalidOperationException)
    {
        Console.Error.WriteLine($"{EquityBrief.Worker.Verdicts.VerdictSums.Stage}: " + failure.Message);

        return 1;
    }
}

// The ten stocks that rose most in each month in each index and the one reason for each: each month from January 2027 that has ended
// and is not kept yet, and with '--past' the ones before it that are not, '--again' working every one of those again; '--index'
// works one index, and '--print' writes the months to the output and stores nothing.
// see: A month's winner that was missed has one reason of six and the months run from January 2019
static async Task<int> MonthWinnersVerb(string[] args)
{
    var verb = EquityBrief.Worker.Winners.WinnersKeeper.Verb;
    var (past, again, print) = (args.Contains("--past", StringComparer.Ordinal), args.Contains("--again", StringComparer.Ordinal), args.Contains("--print", StringComparer.Ordinal));
    var index = VerbArguments.Value(args, "--index");

    if ((again && !past) || (index is not null && !EquityBrief.Core.Paper.AccountOrderWork.Indices.Contains(index)))
    {
        Console.Error.WriteLine($"{verb}: '--again' goes with '--past' alone, and '--index' names GSPC, MID or SML.");

        return 2;
    }

    var configuration = WorkerConfiguration.WithoutSecrets(AppContext.BaseDirectory);
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    try
    {
        return await new EquityBrief.Worker.Winners.WinnersKeeper(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot)
            .RunAsync(index is null ? EquityBrief.Core.Paper.AccountOrderWork.Indices : [index], past, again, print, Console.Out);
    }
    catch (Exception failure) when (failure is SqliteException or IOException or InvalidOperationException)
    {
        Console.Error.WriteLine($"{verb}: " + failure.Message);

        return 1;
    }
}

// From 24.12, by hand on the operator's word: the two fallback lines filled once for every member's filer, from the SEC's
// answers the long facts pull kept under '--kept <folder>' and asked again of the SEC for a filer that filed since.
// see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses
static async Task<int> FallbackFactsVerb(string[] args)
{
    if (VerbArguments.Value(args, "--kept") is not { } kept)
    {
        Console.Error.WriteLine("fallback-facts: give '--kept <folder>', the folder the long facts pull kept the SEC's answers in.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    // With '--kept-only' nothing is asked of the SEC: every filer is read from its kept answer, and those kept before the
    // filer's newest filing are counted.
    var feed = args.Contains("--kept-only", StringComparer.Ordinal) ? null : SecEdgarFilerFactsFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));
    var fill = await new EquityBrief.Worker.Ledger.FallbackFactFill(clock, store.DatabaseFile)
        .FillAsync(kept, feed, FormattableString.Invariant($"{EquityBrief.Worker.Ledger.FallbackFactFill.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}"), Console.Out.WriteLine);

    Console.Out.WriteLine("fallback-facts: " + EquityBrief.Worker.Ledger.FallbackFactFill.Words(fill));

    return fill.Refused == 0 ? 0 : 1;
}

// From 24.12, read-only: each reading built on operating income on each index, the members it did not read for a stored
// night, the newest or with '--session <yyyy-MM-dd>' the one named, counted by cause, and with '--list' each member.
// see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses
static async Task<int> IncomeReadingsVerb(string[] args)
{
    DateOnly? session = null;

    if (VerbArguments.Value(args, "--session") is { } named)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            Console.Error.WriteLine("income-readings: give '--session <yyyy-MM-dd>', or nothing for the newest stored night.");

            return 2;
        }

        session = day;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var (night, members) = await EquityBrief.Worker.History.IncomeDiagnosisRun.ReadAsync(store.DatabaseFile, session, VerbArguments.Value(args, "--facts"));

    Console.Out.WriteLine(FormattableString.Invariant($"income-readings: the night of {night:yyyy-MM-dd}, {members.Count} member(s) read"));

    if (args.Contains("--list", StringComparer.Ordinal))
    {
        foreach (var one in EquityBrief.Worker.History.IncomeDiagnosisRun.Failing(members))
        {
            Console.Out.WriteLine("income-readings: " + EquityBrief.Worker.History.IncomeDiagnosisRun.Line(one));
        }
    }

    foreach (var line in EquityBrief.Worker.History.IncomeDiagnosisRun.Counts(members))
    {
        Console.Out.WriteLine("income-readings: " + line);
    }

    return 0;
}

// Read-only: what the long history's reader reads on one index against what it read before, the lists the operator has
// before the every-session table's store run. It writes nothing.
// see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
static async Task<int> LongHistoryListsVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var at = Array.IndexOf(args, "--index");
    var index = at >= 0 && at + 1 < args.Length ? args[at + 1] : string.Empty;

    if (index is not ("GSPC" or "MID" or "SML"))
    {
        Console.Error.WriteLine(EquityBrief.Worker.History.LongHistoryReader.ListsVerb + ": name '--index' as GSPC, MID or SML");

        return 2;
    }

    var reader = new EquityBrief.Worker.History.LongHistoryReader(store.DatabaseFile);

    await reader.ListsAsync(index, await reader.NewestSessionAsync(), Console.Out);

    return 0;
}

// From 24.11, read-only: every step and entry the split rule sets aside over the long history and the store's year, counted
// by cause, and with '--list' each one with its stock, its day and its cause. It writes nothing.
// see: A split table's entry is read only where the closes step by its own ratio, and an entry of another size is set aside and listed
static async Task<int> SplitCausesVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var found = await EquityBrief.Worker.History.SplitCausesRun.ReadAsync(store.DatabaseFile);

    if (args.Contains("--list", StringComparer.Ordinal))
    {
        foreach (var one in found)
        {
            Console.Out.WriteLine(EquityBrief.Worker.History.SplitCausesRun.Verb + ": " + EquityBrief.Worker.History.SplitCausesRun.Line(one));
        }
    }

    foreach (var line in EquityBrief.Worker.History.SplitCausesRun.Counts(found))
    {
        Console.Out.WriteLine(EquityBrief.Worker.History.SplitCausesRun.Verb + ": " + line);
    }

    return 0;
}

// The naming test by hand, on the operator's word: a seeded sample of a night's stored facts asked of the local model under
// its lock, stopping at the instant '--until' names, the next local writer's slot.
// see: The AI stock picker starts only where the local model names no more than 2 in 100 of the companies behind a sample of its facts
static async Task<int> JudgeNamingRun(string[] args)
{
    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--session") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var session)
        || !int.TryParse(VerbArguments.Value(args, "--seed") ?? string.Empty, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
        || !DateTimeOffset.TryParseExact(VerbArguments.Value(args, "--until") ?? string.Empty, "yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var until))
    {
        Console.Error.WriteLine("judge-naming: give '--session <yyyy-MM-dd>', '--seed <whole number>' and '--until yyyy-MM-ddTHH:mmZ', the instant before the next local writer's slot it stops at.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();

    if (LocalLocks.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"judge-naming: {holder} holds the store, so the test does not start while it writes.");

        return 1;
    }

    LocalModelSettings local;

    try
    {
        local = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("judge-naming: " + refusal.Message);

        return 1;
    }

    // From 24.24 one test for each index's members, or for the index '--index' names by its word, 500, 400 or 600.
    var named = VerbArguments.Value(args, "--index");
    var indices = EquityBrief.Core.Judge.JudgeNight.Indices.Where(index => named is null || EquityBrief.Core.Candidates.OwnStepCandidate.WordOf(index) == named).ToArray();

    if (indices.Length == 0)
    {
        Console.Error.WriteLine("judge-naming: '--index' names 500, 400 or 600.");

        return 2;
    }

    var passed = true;

    foreach (var index in indices)
    {
        var outcome = await new EquityBrief.Worker.Judge.JudgeNamingTest(LmStudioReadingFeed.Live(local), local, clock, store.DatabaseFile, store.DataRoot)
            .RunAsync(session, seed, until, FormattableString.Invariant($"{EquityBrief.Worker.Judge.JudgeNamingTest.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}-{EquityBrief.Core.Candidates.OwnStepCandidate.WordOf(index)}"), index);

        Console.Out.WriteLine("judge-naming: " + EquityBrief.Worker.Judge.JudgeNamingTest.Words(outcome));

        passed &= outcome.Passed;
    }

    return passed ? 0 : 1;
}

// The AI stock picker's replay of the nights after the model's cutoff: its plan printed, writing nothing, and with '--go' on the
// operator's word the nights replayed until the instant given, each yielding the model to any other local writer.
// see: The AI stock picker's replays print their hours before they start on the operator's word, a new version's over the same 60 nights
static async Task<int> JudgeReplayVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var word = args.Contains("--go", StringComparer.Ordinal);

    // A new version replayed alone over the same seeded nights, named by its index and number.
    // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
    EquityBrief.Core.Judge.JudgeSlot? version = null;

    if (VerbArguments.Value(args, "--made") is { } madeText)
    {
        if (VerbArguments.Value(args, "--index") is not { } versionIndex || !int.TryParse(madeText, NumberStyles.None, CultureInfo.InvariantCulture, out var made))
        {
            Console.Error.WriteLine("judge-replay: a version's replay names its index with '--index' and its number with '--made'.");

            return 2;
        }

        version = await EquityBrief.Worker.Judge.JudgePicker.SlotOfAsync(store.DatabaseFile, versionIndex, made);

        if (version is null)
        {
            Console.Error.WriteLine($"judge-replay: the {versionIndex} index holds no version {madeText}.");

            return 2;
        }
    }

    var plan = version is null
        ? await EquityBrief.Worker.Judge.JudgeReplayRun.PlanAsync(store.DatabaseFile)
        : await EquityBrief.Worker.Judge.JudgeReplayRun.VersionPlanAsync(store.DatabaseFile);

    Console.Out.WriteLine("judge-replay: " + EquityBrief.Core.Judge.JudgeReplay.Words(plan));

    if (plan.Refused is { } refused)
    {
        Console.Out.WriteLine("judge-replay: it does not start: " + refused);

        return word ? 1 : 0;
    }

    if (!word)
    {
        Console.Out.WriteLine("judge-replay: nothing was replayed; " + EquityBrief.Core.Judge.JudgeReplay.NoWord);

        return 0;
    }

    if (!DateTimeOffset.TryParseExact(VerbArguments.Value(args, "--until") ?? string.Empty, "yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var until))
    {
        Console.Error.WriteLine("judge-replay: with '--go' give '--until yyyy-MM-ddTHH:mmZ', the instant before the next local writer's slot it stops at.");

        return 2;
    }

    LocalModelSettings local;

    try
    {
        local = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("judge-replay: " + refusal.Message);

        return 1;
    }

    var done = await EquityBrief.Worker.Judge.JudgeReplayRun.RunAsync(
        plan,
        word,
        until,
        clock,
        () => EquityBrief.Worker.Judge.JudgeReplayRun.Waiting(store.DataRoot),
        night => version is { } alone
            ? EquityBrief.Worker.Judge.JudgeReplayRun.VersionNightAsync(() => LmStudioReadingFeed.Live(local), local, clock, store.DatabaseFile, store.DataRoot, night, alone)
            : EquityBrief.Worker.Judge.JudgeReplayRun.NightAsync(() => LmStudioReadingFeed.Live(local), local, clock, store.DatabaseFile, store.DataRoot, night));

    foreach (var (night, outcome) in done)
    {
        Console.Out.WriteLine(FormattableString.Invariant($"judge-replay: {night:yyyy-MM-dd}: {outcome}"));
    }

    return 0;
}

// The work after the night, the process the night starts as its last step, or by hand: it waits for the night to let go of its
// lock, writes the night's order changes for every live rule, book and account, waits for the operator's surface to draw the
// night's Home, Plans and Run, and then runs the proof of the pages against the accounts and the sweep of the main pages. While it
// waits it says so and holds nothing back; while it writes, proves and sweeps it names itself as running.
// see: The night's order changes are written as the night ends and its first pages drawn before the proof and the sweep, which wait for them
static async Task<int> AfterNightRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();

    using (RunningWork.Waiting(store.DataRoot, RunningWork.AfterNight))
    {
        while (NightLock.Holder(store.DataRoot) is not null)
        {
            await Task.Delay(EquityBrief.Worker.Local.LocalRun.Poll);
        }
    }

    if (await NightNamedOrNewestAsync(args, store, RunningWork.AfterNight) is not { } session)
    {
        return 2;
    }

    int written;

    using (RunningWork.Begin(store.DataRoot, RunningWork.AfterNight, waited: true))
    {
        written = await OrderChangesAfter(session, word: true);

        // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
        await new EquityBrief.Worker.Paper.TakeProfitPaper(clock, store.DatabaseFile, store.DataRoot).RunAsync(session, Console.Out);
    }

    using (RunningWork.Waiting(store.DataRoot, RunningWork.AfterNight))
    {
        if (!await RunningWork.WaitForTheSurfaceAsync(store.DataRoot, RunningWork.LastWritten(store.DatabaseFile), () => clock.UtcNow, wait => Task.Delay(wait), TimeSpan.FromSeconds(5)))
        {
            Console.Error.WriteLine(FormattableString.Invariant($"{RunningWork.AfterNight}: the read surface had not drawn Home, Plans and Run after the order changes within {RunningWork.SurfaceWait.TotalMinutes:0} minutes, so the proof and the sweep went on; a page drawn before is drawn as it is opened"));
        }
    }

    using (RunningWork.Begin(store.DataRoot, RunningWork.AfterNight, waited: true))
    {
        await PicksProofVerb([]);
        await SiteSweepVerb([EquityBrief.Core.Paper.SiteSweepResult.MainPagesFlag], afterNight: true);
    }

    return written;
}

// The night a verb works on: the one '--session' names, or the newest the ledger read; none, with why printed, where the name is
// not a night or the ledger holds none.
static async Task<DateOnly?> NightNamedOrNewestAsync(string[] args, StoreLocation store, string verb)
{
    if (VerbArguments.Value(args, "--session") is { } named)
    {
        if (DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
        {
            return night;
        }

        Console.Error.WriteLine($"{verb}: '--session' takes a night as yyyy-MM-dd; without it the newest night the ledger read is worked on.");

        return null;
    }

    await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(EquityBrief.Worker.Judge.JudgeFactReader.ReadOnly(store.DatabaseFile));
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();

    command.CommandText = "SELECT MAX(session_date) FROM ledger_reading;";

    if (await command.ExecuteScalarAsync() is not string newest)
    {
        Console.Error.WriteLine($"{verb}: the ledger holds no night's readings, so there is nothing to work on.");

        return null;
    }

    return DateOnly.ParseExact(newest, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

// The AI stock picker's picks of a night, the process its own task starts as the store's copy ends, or by hand for a night
// named: it waits until no run is writing, the night's lock and a store's copy waiting to begin among them, holding nothing back
// while it waits; then it writes the night's facts under the field list's version, picks under the local model's lock, every
// version to its end, and writes the night's order changes again so its picks and the partner's are among them. It is never
// stopped or skipped, and each version's picks are for the first open after it stored them. A run that fails before its picks'
// own row is written writes one saying why. Nothing waits for it but the redraw of the pages, which follows it, and the off-peak
// run's local-model labelling, which waits for the local model's lock it holds.
// see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
// see: The AI stock picker picks straight after the night under the local model's lock, its picks stored before the next open or shown as missed
static async Task<int> JudgePickRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var started = clock.UtcNow;

    if (await NightNamedOrNewestAsync(args, store, RunningWork.Picker) is not { } session)
    {
        return VerbArguments.Value(args, "--session") is null ? 1 : 2;
    }

    async Task<int> Failed(string why)
    {
        Console.Error.WriteLine(FormattableString.Invariant($"judge-pick: the picker failed for the night of {session:yyyy-MM-dd}: {why}"));

        await EquityBrief.Worker.Judge.JudgePicker.RecordTheMorningAsync(store.DatabaseFile, FormattableString.Invariant($"{EquityBrief.Worker.Judge.JudgePicker.Stage}-{started:yyyyMMddTHHmmssZ}"), started, clock.UtcNow, session, EquityBrief.Worker.Judge.JudgePicker.Failed, why);

        return 1;
    }

    using (RunningWork.Waiting(store.DataRoot, RunningWork.Picker))
    {
        await RunningWork.WaitForEveryWriterAsync(store.DataRoot, wait => Task.Delay(wait), EquityBrief.Worker.Local.LocalRun.Poll);
    }

    // Held to the process's end, as every run's own file is.
    using var picking = RunningWork.Begin(store.DataRoot, RunningWork.Picker, waited: true);

    LocalModelSettings local;

    try
    {
        local = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        return await Failed(refusal.Message);
    }

    int code;
    var changes = 0;
    var logged = false;

    // The night's order changes, written after the night, are written again once the picks are stored, so the picker's are among
    // them; quietly where the night's were written, with no message and no trailing stop stored again, and in full where they were
    // not. The rules' and the books' orders never wait on the picker. No deadline is given the picker or the partner: each stores
    // its picks whenever it ends, and the accounts buy them at the first open after.
    try
    {
        try
        {
            var written = await new EquityBrief.Worker.Judge.JudgeFactWriter(clock, store.DatabaseFile)
                .WriteAsync(session, FormattableString.Invariant($"{EquityBrief.Worker.Judge.JudgeFactWriter.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

            Console.Out.WriteLine(FormattableString.Invariant($"judge-pick: {written} member(s) of {session:yyyy-MM-dd} written under field list {EquityBrief.Core.Judge.JudgeFacts.Version}"));

            var outcome = await new EquityBrief.Worker.Judge.JudgePicker(LmStudioReadingFeed.Live(local), local, clock, store.DatabaseFile, store.DataRoot)
                .RunAsync(session, DateTimeOffset.MaxValue, FormattableString.Invariant($"{EquityBrief.Worker.Judge.JudgePicker.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

            logged = true;
            Console.Out.WriteLine("judge-pick: " + EquityBrief.Worker.Judge.JudgePicker.Words(outcome));

            foreach (var pick in outcome.Picks)
            {
                Console.Out.WriteLine(FormattableString.Invariant($"judge-pick: {pick.Rank}. {pick.Ticker} on {pick.Index}, {pick.Hold}, {pick.Shape}: {pick.Reason}"));
            }

            // The trained partner's account, after the picker: each index's top 5 by the partner's score, for the first open after.
            // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
            await new EquityBrief.Worker.Judge.PartnerAccount(clock, store.DatabaseFile, store.DataRoot, Console.Out)
                .RunAsync(session, DateTimeOffset.MaxValue, FormattableString.Invariant($"{EquityBrief.Worker.Judge.PartnerAccount.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

            code = outcome.Outcome is EquityBrief.Worker.Judge.JudgePicker.Picked or EquityBrief.Worker.Judge.JudgePicker.NonePicked ? 0 : 1;
        }
        finally
        {
            changes = await OrderChangesAfter(session, word: true, quiet: await EquityBrief.Worker.Paper.OrderChangesRun.WrittenAsync(store.DatabaseFile, session));
        }
    }
    catch (Exception crash) when (!logged && crash is not OperationCanceledException)
    {
        return await Failed(crash.Message);
    }

    // Order changes that were not written end the process in an error, whatever the picks came to.
    return changes == 0 ? code : changes;
}

// The AI stock picker's facts of a stored night: with '--write' the night's rows written under the field list's version, a night
// written again replacing its own; otherwise read from the store opened for reading and writing nothing, one member's short
// row and full sheet as the judge is shown them, or for every member each field's count held and not on file.
// see: The AI stock picker sees the fields the operator approved and nothing that names a company, a date or a price
static async Task<int> JudgeFactsRun(string[] args)
{
    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--session") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var session))
    {
        Console.Error.WriteLine("judge-facts: give '--session <yyyy-MM-dd>', with '--ticker <ticker>' for one member's row and sheet, or '--write' to store the night's.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (args.Contains("--write", StringComparer.Ordinal))
    {
        var clock = SystemClock.ForUnitedStatesSessions();
        var written = await new EquityBrief.Worker.Judge.JudgeFactWriter(clock, store.DatabaseFile)
            .WriteAsync(session, FormattableString.Invariant($"{EquityBrief.Worker.Judge.JudgeFactWriter.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

        Console.Out.WriteLine(FormattableString.Invariant($"judge-facts: {written} member(s) of {session:yyyy-MM-dd} written under field list {EquityBrief.Core.Judge.JudgeFacts.Version}"));

        return 0;
    }

    var ticker = VerbArguments.Value(args, "--ticker");
    var facts = await EquityBrief.Worker.Judge.JudgeFactReader.ReadAsync(store.DatabaseFile, session, ticker);

    if (ticker is not null)
    {
        foreach (var fact in facts)
        {
            Console.Out.WriteLine(FormattableString.Invariant($"judge-facts: {fact.Ticker} on {fact.Index}, {session:yyyy-MM-dd}, which the picker is not shown"));
            Console.Out.WriteLine("Round one, the short row:");
            Console.Out.WriteLine(EquityBrief.Core.Judge.JudgeFacts.RowText(fact));
            Console.Out.WriteLine("Round two, the full sheet:");
            Console.Out.WriteLine(EquityBrief.Core.Judge.JudgeFacts.SheetText(fact));
        }

        return facts.Count == 0 ? 1 : 0;
    }

    foreach (var index in facts.GroupBy(fact => fact.Index).OrderBy(group => group.Key, StringComparer.Ordinal))
    {
        foreach (var field in EquityBrief.Core.Judge.JudgeFacts.All)
        {
            var missing = index.Count(fact => fact.Of(field.Key) == EquityBrief.Core.Judge.JudgeFacts.NotOnFile);

            Console.Out.WriteLine(FormattableString.Invariant($"judge-facts: {index.Key} {field.Key}: {index.Count() - missing} of {index.Count()} held"));
        }
    }

    return 0;
}

// What reading each quarter from its filing and then its results release moves on each index's lists over the nights from a
// day, read against what each night stored, writing nothing and asking nothing of anyone.
// see: The rules read each quarter from its filing and then its release from the moment the SEC made it public, and the cover from the four newest quarters stating interest
static async Task<int> QuartersMovedRun(string[] args)
{
    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--from") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
    {
        Console.Error.WriteLine("quarters-moved: give '--from <yyyy-MM-dd>'.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    await EquityBrief.Worker.Quarters.QuartersMoved.RunAsync(store.DatabaseFile, from, Console.Out);

    return 0;
}

// A year asked for by hand for each stock named, through the corporate action check's own replacement, the provider's
// series read with the store's joins. One request a name.
// see: Adjusted history is re-fetched after a corporate action
static async Task<int> RefetchRun(string[] args)
{
    if (VerbArguments.Value(args, "--names") is not { } listed)
    {
        Console.Error.WriteLine("refetch: name the stocks with '--names <codes>'.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var feeds = NightFeeds.Resolve(args.Contains("--live") ? NightFeeds.LiveSource : configuration[NightFeeds.SourceKey], Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey], configuration[EodhdBulkPriceFeed.BaseAddressKey], configuration[ProviderCredentials.ApiKeyName]);
    var names = listed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var outcome = await new EquityBrief.Worker.Bars.CorporateActionChecker(
        feeds.Corporate,
        EquityBrief.Worker.Bars.TickerJoins.Over(feeds.Historical, store.DatabaseFile),
        clock,
        store.DatabaseFile).RefetchNamesAsync(names, FormattableString.Invariant($"refetch-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine(FormattableString.Invariant($"refetch: {outcome.Refetched} of {names.Length} year(s) replaced, {outcome.Requests} request(s), {outcome.RowsReplaced} row(s) more than before{(outcome.Suspect.Count == 0 ? string.Empty : ", suspect: " + string.Join(", ", outcome.Suspect))}"));

    return 0;
}

// The entry check's readings of the newest night, by hand, as the night's own step reads them.
// see: The entry check reads a member's bars every night into a table of its own, and no rule reads it
static async Task<int> EntryReadingsRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var outcome = await new EquityBrief.Worker.EntryCheck.EntryReader(clock, store.DatabaseFile).RunAsync(FormattableString.Invariant($"entry-readings-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine($"entry-readings: {outcome.Read} member(s) read, {outcome.WithoutABar} holding no bar on the night");

    return 0;
}

// The names a page splits at their capitals, read as the night's own step reads them; the first read keeps what stands as the baseline.
// see: A name split for the first time is listed on the run page the night it first appears
static async Task<int> SplitNamesRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"split-names: no store at '{store.DatabaseFile}', so there is nothing to read.");

        return 1;
    }

    IClock clock = SystemClock.ForUnitedStatesSessions();
    var night = NightSession.NewestStored(store.DatabaseFile) ?? clock.SessionDateAt(clock.UtcNow);
    var outcome = await new EquityBrief.Worker.Names.SplitNameReader(clock, store.DatabaseFile).RunAsync(FormattableString.Invariant($"split-names-{clock.UtcNow:yyyyMMddTHHmmssZ}"), night);

    Console.WriteLine($"split-names: {outcome.New} name(s) kept of {outcome.Read} read{(outcome.Baseline ? " as the baseline" : string.Empty)}");

    return 0;
}

// The off-peak run's second ask for each member the night's day file carried nothing for.
// see: A member missing from the night's day file is asked for with its own request at the end of the fetch and once more in the off-peak run, at most 20 asks a night
static async Task<int> LateBarsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"late-bars: no store at '{store.DatabaseFile}', so there is nothing to ask for.");

        return 1;
    }

    var clock = SystemClock.ForUnitedStatesSessions();
    var feeds = NightFeeds.Resolve(args.Contains("--live") ? NightFeeds.LiveSource : configuration[NightFeeds.SourceKey], Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey], configuration[EodhdBulkPriceFeed.BaseAddressKey], configuration[ProviderCredentials.ApiKeyName]);
    var outcome = await new EquityBrief.Worker.Bars.LateBarAsker(
        EquityBrief.Worker.Bars.TickerJoins.Over(feeds.Historical, store.DatabaseFile),
        clock,
        store.DatabaseFile).OffPeakAsync(FormattableString.Invariant($"late-bars-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine("late-bars: " + EquityBrief.Worker.Bars.LateBarAsker.Detail(outcome));

    return 0;
}

// The operator's word that a stock's earlier history sits under another ticker at the provider.
// see: A ticker change the provider keeps under two tickers is joined once on the operator's word, and every read of the provider's series reads the join
static async Task<int> TickerJoinRun(string[] args)
{
    if (VerbArguments.Value(args, "--ticker") is not { } ticker || VerbArguments.Value(args, "--earlier") is not { } earlier)
    {
        Console.Error.WriteLine("ticker-join: give '--ticker <code> --earlier <code>'.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var written = await new EquityBrief.Worker.Bars.TickerJoins(clock, store.DatabaseFile).JoinAsync(ticker, earlier, FormattableString.Invariant($"ticker-join-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine(written == 1 ? FormattableString.Invariant($"ticker-join: {ticker} reads {earlier} for its earlier sessions") : FormattableString.Invariant($"ticker-join: {ticker} was joined already, nothing changed"));

    return 0;
}

// The operator's word on a session of a stock's pulled history.
// see: From phase 23's restart the sweep's history and every rule's read of the pull read the marks, each stock from its start and past each bad print
static async Task<int> SessionMarkRun(string[] args)
{
    if (VerbArguments.Value(args, "--ticker") is not { } ticker
        || !DateOnly.TryParseExact(VerbArguments.Value(args, "--session") ?? string.Empty, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var session)
        || VerbArguments.Value(args, "--kind") is not { } kind
        || !EquityBrief.Core.Chart.SessionMarking.Kinds.Contains(kind)
        || VerbArguments.Value(args, "--says") is not { } says)
    {
        Console.Error.WriteLine(FormattableString.Invariant($"session-mark: give '--ticker <code> --session <yyyy-MM-dd> --kind <{string.Join(" or ", EquityBrief.Core.Chart.SessionMarking.Kinds)}> --says <words>'."));

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var written = await new EquityBrief.Worker.Charts.SessionMarks(clock, store.DatabaseFile).MarkAsync(ticker, session, kind, says, FormattableString.Invariant($"session-mark-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine(written == 1 ? FormattableString.Invariant($"session-mark: {ticker} {session:yyyy-MM-dd} {kind}") : FormattableString.Invariant($"session-mark: {ticker} {session:yyyy-MM-dd} was marked already, nothing changed"));

    return 0;
}

// The long history's prices. With '--capture --into <folder>' every code is asked of the provider and each filer's filings of the
// SEC, each answer kept in the folder, after the statement of what is asked; '--write <folder>' writes the folder's answers whole,
// or nothing where a stop stands, '--print <folder>' reads them and writes nothing, and '--counts-read' records the operator's word
// that the data check's counts over the long history have been read.
// see: The long history's prices are asked once a code from 2004-01-02 and kept apart from the bars, the pull's tables and every night
// The sector splits over 2005 onward, read-only: the map's agreement with today's GICS, each family's setups split by its
// sector fund's 5-day change, its 20-day average and its sector's rank, by era on each index and the three together, and the
// pullback variant's test over every era.
// see: The sector splits read a sector as it stood off the funds' industry headings through a stated map, and the filed GICS sector after the schedules end
static async Task<int> SectorSplitsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!args.Contains("--measure", StringComparer.Ordinal))
    {
        Console.Error.WriteLine("sector-splits: give '--measure'.");

        return 1;
    }

    foreach (var line in await EquityBrief.Worker.History.SectorSplitsReader.MeasureAsync(store.DatabaseFile, Console.WriteLine))
    {
        Console.WriteLine("sector-splits: " + line);
    }

    return 0;
}

// From 23.8 each family's search over the long history on one index, written a family at a time and going on from the next
// family when run again; '--print' writes nothing.
// see: A search over the long history re-runs every third test year with its setting carried between
static async Task<int> LongSearchRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var at = Array.IndexOf(args, "--index");

    if (!args.Contains("--long", StringComparer.Ordinal) || at < 0 || at + 1 >= args.Length)
    {
        Console.Error.WriteLine("loop-search: give '--long --index <GSPC, MID or SML>', '--print' to write nothing, and '--again' to search a family again that is written through the same session.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.LongSearch(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(args[at + 1], args.Contains("--print", StringComparer.Ordinal), again: args.Contains("--again", StringComparer.Ordinal));
}

// From 23.8 the traded plan's buy and sell points tested over the long history on one index; '--print' writes nothing.
// see: Every price family's traded plan's buy and sell points are tested over the long history and one combination is recommended a family an index
static async Task<int> PlanPointsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var at = Array.IndexOf(args, "--index");

    if (at < 0 || at + 1 >= args.Length)
    {
        Console.Error.WriteLine("plan-points: give '--index <GSPC, MID or SML>', '--family <pullback, breakout, drift or dip>' to walk and write one family alone, '--print' to write nothing, and '--every-take-profit' to walk the take-profit's shapes on every family's live and recommended plans as well.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.PlanPointTest(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(args[at + 1], args.Contains("--print", StringComparer.Ordinal), driftChecks: args.Contains("--drift-checks", StringComparer.Ordinal), only: VerbArguments.Value(args, "--family"), driftReport: args.Contains("--drift-report", StringComparer.Ordinal), everyTakeProfit: args.Contains("--every-take-profit", StringComparer.Ordinal), sized: args.Contains("--sized", StringComparer.Ordinal));
}

// Each price family's pick on the newest night's cards, or on a session named, priced again at its family's recommended plan
// on its index, as the night prices them after writing its cards; refused while a night holds the store.
// see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded
static async Task<int> CardPlansRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var at = Array.IndexOf(args, "--session");
    DateOnly? session = null;

    if (at >= 0)
    {
        if (at + 1 >= args.Length || !DateOnly.TryParseExact(args[at + 1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var named))
        {
            Console.Error.WriteLine("card-plans: give '--session <yyyy-MM-dd>', or nothing for the newest night's cards.");

            return 1;
        }

        session = named;
    }

    if (NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"card-plans: the night holds the store ({holder}); run it once the night has finished");

        return 2;
    }

    var cards = new EquityBrief.Worker.Cards.DecisionCards(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile);
    var (night, priced) = await cards.PriceAsync(session);

    Console.WriteLine(night is { } read
        ? FormattableString.Invariant($"card-plans: {priced} card(s) of {read:yyyy-MM-dd} priced at their family's recommended plan")
        : "card-plans: the store holds no card");

    // On the operator's ruling of 2026-11-15 on the review of PR 699 the books' cards of the night, written again.
    if (night is { } booked)
    {
        var books = await cards.BooksOnAsync(booked);

        Console.WriteLine(FormattableString.Invariant($"card-plans: {books.Sum(index => index.Cards)} book card(s) of {booked:yyyy-MM-dd} written: ") + EquityBrief.Worker.Cards.DecisionCards.Detail(books));

        if (books.Any(index => index.Fault is not null))
        {
            return 1;
        }
    }

    return 0;
}

// The long ledger's measure, read-only: the jumps' comparison at its top, each family on each index by era under the two
// readings, the stopped and failed stocks, the left-out holdings and the standing years' leavers.
// see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
static async Task<int> LongLedgerRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!args.Contains("--measure", StringComparer.Ordinal))
    {
        Console.Error.WriteLine("long-ledger: give '--measure'.");

        return 1;
    }

    foreach (var line in await EquityBrief.Worker.History.LongLedgerReader.MeasureAsync(store.DatabaseFile))
    {
        Console.WriteLine("long-ledger: " + line);
    }

    return 0;
}

// The long history's facts. With '--capture --into <folder>' every filer the store knows, the long price pull's and every company row's, is asked
// the SEC once for its facts, after the asks are stated, and each answer kept as sent; '--write <folder>' writes the periods
// before the standing table's first whole, '--print <folder>' writing nothing.
// see: The long history's facts are the SEC's figures before the standing table's first, kept as first filed apart from it
static async Task<int> LongFactsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    static void Say(string line) => Console.WriteLine("long-facts: " + line);

    if (args.Contains("--capture", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-facts: give '--capture --into <folder>'.");

            return 2;
        }

        var filers = await EquityBrief.Worker.History.LongFactPull.FilersAsync(store.DatabaseFile);
        var feed = SecEdgarFilerFactsFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));
        var asked = await EquityBrief.Worker.History.LongFactPull.CaptureAsync(folder, filers, feed, Say);

        Say(FormattableString.Invariant($"{asked:N0} request(s) to the SEC"));

        return 0;
    }

    if (args.Contains("--measure", StringComparer.Ordinal))
    {
        var read = await EquityBrief.Worker.History.LongFirstYearReader.ReadAsync(store.DatabaseFile, Say);

        foreach (var line in EquityBrief.Worker.History.LongFirstYearReader.Lines(read))
        {
            Say(line);
        }

        return 0;
    }

    var write = VerbArguments.Value(args, "--write");

    if ((write ?? VerbArguments.Value(args, "--print")) is not { } kept)
    {
        Console.Error.WriteLine("long-facts: give '--capture --into <folder>', '--write <folder>', '--print <folder>' or '--measure'.");

        return 2;
    }

    var outcome = await EquityBrief.Worker.History.LongFactPull.WriteAsync(store.DatabaseFile, kept, FormattableString.Invariant($"long-facts-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock, write is not null, Say);

    foreach (var line in EquityBrief.Worker.History.LongFactPull.Lines(outcome, args.Contains("--each", StringComparer.Ordinal)))
    {
        Say(line);
    }

    return 0;
}

// The quarterly and annual reports' words. With '--capture --into <folder>' every report the long filings name is asked of the
// SEC once, after the asks are stated, or with '--filer <cik>' one filer's alone, and how many times each of its words stands in
// it kept; '--write <folder>' writes each report's figure from 2018 whole, '--print <folder>' writing nothing, and '--count'
// states what a capture would ask and asks nothing.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
static async Task<int> FilingTextRun(string[] args)
{
    const string verb = EquityBrief.Worker.History.FilingTextPull.Stage;

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    static void Say(string line) => Console.WriteLine($"{verb}: " + line);

    if (args.Contains("--capture", StringComparer.Ordinal) || args.Contains("--count", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine($"{verb}: give '--capture --into <folder>', '--count --into <folder>' to state what it would ask, and '--filer <cik>' for one filer's alone.");

            return 2;
        }

        var filings = await EquityBrief.Worker.History.FilingTextPull.FilingsAsync(store.DatabaseFile);

        if (VerbArguments.Value(args, "--filer") is { } filer)
        {
            filings = [.. filings.Where(filing => filing.Cik.TrimStart('0') == filer.TrimStart('0'))];
        }

        if (args.Contains("--count", StringComparer.Ordinal))
        {
            var kept = filings.Count(filing => File.Exists(EquityBrief.Worker.History.FilingTextPull.FileOf(folder, filing.Cik, filing.Accession)));

            Say(EquityBrief.Worker.History.FilingTextPull.Stated(filings.Count - kept, kept) + "; nothing asked");

            return 0;
        }

        var feed = SecEdgarFilingTextFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));
        var asked = await EquityBrief.Worker.History.FilingTextPull.CaptureAsync(folder, filings, feed, Say);

        Say(FormattableString.Invariant($"{asked:N0} request(s) to the SEC"));

        return 0;
    }

    var write = VerbArguments.Value(args, "--write");

    if ((write ?? VerbArguments.Value(args, "--print")) is not { } read)
    {
        Console.Error.WriteLine($"{verb}: give '--capture --into <folder>', '--count --into <folder>', '--write <folder>' or '--print <folder>'.");

        return 2;
    }

    var outcome = await EquityBrief.Worker.History.FilingTextPull.WriteAsync(store.DatabaseFile, read, FormattableString.Invariant($"{verb}-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock, write is not null, Say);

    Say(EquityBrief.Worker.History.FilingTextPull.Line(outcome));

    return 0;
}

static async Task<int> LongPricesRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    static void Say(string line) => Console.WriteLine("long-prices: " + line);

    if (args.Contains("--counts-read", StringComparer.Ordinal))
    {
        await EquityBrief.Worker.History.LongPricePull.CountsReadAsync(store.DatabaseFile, FormattableString.Invariant($"long-counts-read-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock);
        Say("the operator's word that the long history's counts are read is on the run log");

        return 0;
    }

    if (args.Contains("--spans", StringComparer.Ordinal))
    {
        var (before, after) = await EquityBrief.Worker.History.LongPricePull.SpansAsync(store.DatabaseFile, FormattableString.Invariant($"long-spans-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock);

        Say(FormattableString.Invariant($"{before:N0} span(s) written again as {after:N0}, nothing asked of the provider"));

        return 0;
    }

    if (args.Contains("--behind", StringComparer.Ordinal))
    {
        var behind = await EquityBrief.Worker.History.LongMembers.BehindAsync(store.DatabaseFile);

        foreach (var line in EquityBrief.Worker.History.LongMembers.BehindLines(behind))
        {
            Say(line);
        }

        return behind.Count == 0 ? 0 : 1;
    }

    if (args.Contains("--report-days", StringComparer.Ordinal))
    {
        var days = await EquityBrief.Worker.History.LongPricePull.ReportDaysAsync(store.DatabaseFile, FormattableString.Invariant($"long-report-days-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock);

        Say(FormattableString.Invariant($"{days:N0} report day(s) read off 8-K filings carrying item 2.02, written again whole"));

        return 0;
    }

    if (args.Contains("--capture", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-prices: give '--capture --into <folder>'.");

            return 2;
        }

        Directory.CreateDirectory(folder);

        // '--again <ASKED[:FOR],...>' asks the codes named again whether or not the folder keeps them, each for its own member
        // sessions or for those of the code after the colon, and refuses a code marked held none; every code the folder keeps
        // asked before is carried with or without it.
        var asks = VerbArguments.Value(args, "--again") is { } named ? EquityBrief.Worker.History.LongPricePull.AsksOf(named) : [];
        IReadOnlyList<EquityBrief.Worker.History.LongCode> codes;

        try
        {
            codes = await EquityBrief.Worker.History.LongPricePull.AgainAsync(store.DatabaseFile, folder, asks, clock.UtcNow);
        }
        catch (ArgumentException refusal)
        {
            Console.Error.WriteLine("long-prices: " + refusal.Message);

            return 1;
        }

        var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
        var feed = EodhdLongHistoryFeed.Live(string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address, new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty));

        try
        {
            var asked = await EquityBrief.Worker.History.LongPricePull.CaptureAsync(folder, codes, feed, clock.SessionDateAt(clock.UtcNow), args.Contains(ProviderStop.PastTheStop, StringComparer.Ordinal), Say, again: asks.Select(ask => ask.Asked).ToHashSet(StringComparer.Ordinal));

            Say(FormattableString.Invariant($"{asked:N0} request(s) to the provider"));
        }
        catch (ArgumentException refusal)
        {
            Console.Error.WriteLine("long-prices: " + refusal.Message);

            return 1;
        }

        var agent = new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty);
        var filers = await EquityBrief.Worker.History.LongPricePull.FilersAsync(folder, codes, SecEdgarFilerFilingsFeed.Live(agent), SecEdgarTrustScheduleFeed.Live(agent), Say);

        Say(FormattableString.Invariant($"{filers.Count(filer => filer.IsTheCompany):N0} of {filers.Count:N0} code(s) read to their company's filer"));

        return 0;
    }

    // '--held-none <folder>' marks, after the write that read the answers asked again, each asked code's member sessions that
    // still hold no price.
    if (VerbArguments.Value(args, "--held-none") is { } askedFolder)
    {
        try
        {
            var marked = await EquityBrief.Worker.History.LongPricePull.HeldNoneAsync(store.DatabaseFile, askedFolder, FormattableString.Invariant($"long-held-none-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock);

            foreach (var (ticker, runs, sessions) in marked)
            {
                Say(FormattableString.Invariant($"{ticker}: {sessions:N0} member session(s) in {runs} run(s) the provider holds no price for, marked held none"));
            }

            Say(FormattableString.Invariant($"{marked.Count:N0} code(s) asked again still hold member sessions without a price"));
        }
        catch (Exception refusal) when (refusal is ArgumentException or FileNotFoundException)
        {
            Console.Error.WriteLine("long-prices: " + refusal.Message);

            return 1;
        }

        return 0;
    }

    var write = VerbArguments.Value(args, "--write");

    if ((write ?? VerbArguments.Value(args, "--print")) is not { } kept)
    {
        Console.Error.WriteLine("long-prices: give '--capture --into <folder>' with '--again <codes>' where it asks codes again, '--write <folder>', '--print <folder>', '--held-none <folder>', '--spans', '--behind' or '--counts-read'.");

        return 2;
    }

    var outcome = await EquityBrief.Worker.History.LongPricePull.WriteAsync(store.DatabaseFile, kept, FormattableString.Invariant($"long-prices-{clock.UtcNow:yyyyMMddTHHmmssZ}"), clock, write is not null, Say);

    foreach (var line in EquityBrief.Worker.History.LongPricePull.Lines(outcome, args.Contains("--each", StringComparer.Ordinal)))
    {
        Say(line);
    }

    return outcome.Stops.Count > 0 ? 2 : 0;
}

// The long history's membership from the trust's older schedules. With '--capture --into <folder>' the trust's filings of the
// three funds' schedules are kept whole in the folder, their documents too with '--documents'.
// see: The funds' older schedules are read from the trust's N-Q and N-CSR filings at each quarter end from 2004-12-31 to 2018-09-30
static async Task<int> LongMembersRun(string[] args)
{
    var configuration = Configuration();

    if (args.Contains("--capture", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--capture --into <folder>', with '--documents' to keep the schedules' documents too.");

            return 2;
        }

        var filings = new EquityBrief.Worker.History.LongScheduleFilings(SecEdgarTrustScheduleFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty)));
        var read = await filings.CaptureAsync(folder, args.Contains("--documents", StringComparer.Ordinal), line => Console.WriteLine("long-members: " + line));

        Console.WriteLine(FormattableString.Invariant($"long-members: {filings.Requests} request(s) to the SEC; {read.Count} filing(s) in the long history's periods"));

        return 0;
    }

    if (args.Contains("--days", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--days --into <folder>'.");

            return 2;
        }

        var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
        var days = new EquityBrief.Worker.History.LongDayFiles(EodhdLongHistoryFeed.Live(
            string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
            new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)));
        var found = await days.CaptureAsync(folder, line => Console.WriteLine("long-members: " + line));

        Console.WriteLine(FormattableString.Invariant($"long-members: {days.Requests} request(s) to the provider; {found.Count} quarter end(s) hold a day file"));

        return 0;
    }

    if (args.Contains("--ask", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--ask --into <folder>'.");

            return 2;
        }

        var matched = EquityBrief.Worker.History.LongMembers.Match(folder);
        var codes = EquityBrief.Worker.History.LongMembers.ToAsk(folder, matched);

        Console.WriteLine(FormattableString.Invariant($"long-members: {codes.Count} code(s) to ask at 1 weighted call each, {codes.Count} in all, before the first request"));

        if (args.Contains("--print", StringComparer.Ordinal))
        {
            return 0;
        }

        var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
        var feed = EodhdLongHistoryFeed.Live(string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address, new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty));
        var answered = await EquityBrief.Worker.History.LongMembers.AskAsync(folder, feed, codes, line => Console.WriteLine("long-members: " + line));

        Console.WriteLine(FormattableString.Invariant($"long-members: {feed.Requests} request(s) to the provider; {answered} answer(s) kept"));

        return 0;
    }

    if (args.Contains("--filers", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--filers --into <folder>', with '--top <n>' for the largest names alone.");

            return 2;
        }

        var top = int.TryParse(VerbArguments.Value(args, "--top"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var largest) ? largest : int.MaxValue;
        var feed = SecEdgarTrustScheduleFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));

        await EquityBrief.Worker.History.LongMembers.FindFilersAsync(folder, feed, top, line => Console.WriteLine("long-members: " + line));
        Console.WriteLine(FormattableString.Invariant($"long-members: {feed.Requests} request(s) to the SEC"));

        return 0;
    }

    // The companies the plan names, each with its code, its last session with a volume and that session's close.
    if (args.Contains("--named", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--named --into <folder>'.");

            return 2;
        }

        var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
        var feed = EodhdLongHistoryFeed.Live(string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address, new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty));

        foreach (var named in await EquityBrief.Worker.History.LongMembers.NamedAsync(folder, feed, EquityBrief.Worker.History.LongMembers.Match(folder)))
        {
            var session = named.LastSession?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var close = named.LastClose?.ToString(CultureInfo.InvariantCulture);
            var onward = named.LastSession >= named.Last.AddYears(EquityBrief.Worker.History.LongMembers.NamedYears).AddDays(-7);
            var ended = named.Code is null
                ? "matched to none"
                : onward
                    ? named.Code + " by " + named.By + ", still trading at the end of the years asked, " + session + " at " + close
                    : named.Code + " by " + named.By + ", last session " + session + " at " + close;

            Console.WriteLine(FormattableString.Invariant($"long-members: {named.Named}: {named.Index} {named.Name}, last held {named.Last:yyyy-MM-dd}, {ended}"));
        }

        Console.WriteLine(FormattableString.Invariant($"long-members: {feed.Requests} request(s) to the provider"));

        return 0;
    }

    // A match by hand's reading: the company's own annual report from the years given, looked for under the words given.
    if (VerbArguments.Value(args, "--check-name") is { } words)
    {
        if (VerbArguments.Value(args, "--into") is not { } folder
            || !DateOnly.TryParseExact(VerbArguments.Value(args, "--held"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var held))
        {
            Console.Error.WriteLine("long-members: give '--check-name <words> --held <yyyy-MM-dd> --into <folder>'.");

            return 2;
        }

        var feed = SecEdgarTrustScheduleFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));
        var filers = Path.Combine(folder, EquityBrief.Worker.History.LongMembers.FilersFolder);

        Directory.CreateDirectory(filers);

        var found = await EquityBrief.Worker.History.LongMembers.ReadCodeAsync(filers, feed, words, held, held);

        Console.WriteLine(found is null
            ? $"long-members: no annual report named a code for '{words}'"
            : $"long-members: {found.Filer} (CIK {found.Cik}), {found.Accession}: {found.Code}, read as \"{found.Sentence}\"");

        return 0;
    }

    if (args.Contains("--checks", StringComparer.Ordinal))
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("long-members: give '--checks --into <folder>'.");

            return 2;
        }

        var feed = SecEdgarTrustScheduleFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty));
        var checks = await EquityBrief.Worker.History.LongMembers.CheckAsync(folder, feed, EquityBrief.Worker.History.LongMembers.Match(folder));

        foreach (var group in checks.GroupBy(check => (check.Index, check.Single ? "single" : check.By)).OrderBy(group => group.Key.Index, StringComparer.Ordinal).ThenBy(group => group.Key.Item2, StringComparer.Ordinal))
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: {group.Key.Index} {group.Key.Item2}: {group.Count()} checked, {group.Count(check => check.Verdict == EquityBrief.Worker.History.LongMembers.Agrees)} agree, {group.Count(check => check.Verdict == EquityBrief.Worker.History.LongMembers.Differs)} differ, {group.Count(check => check.Verdict == EquityBrief.Worker.History.LongMembers.NotRead)} with no report read"));
        }

        Console.WriteLine(FormattableString.Invariant($"long-members: {feed.Requests} request(s) to the SEC"));

        return 0;
    }

    if (VerbArguments.Value(args, "--write") is { } writing)
    {
        var clock = SystemClock.ForUnitedStatesSessions();
        var startedAt = clock.UtcNow;
        var matched = EquityBrief.Worker.History.LongMembers.Match(writing);
        var stops = EquityBrief.Worker.History.LongMembers.Stops(matched);

        foreach (var coverage in EquityBrief.Core.History.LongFloors.Coverage(matched.Schedules, EquityBrief.Worker.History.LongMembers.IsMatched(matched)))
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: {coverage.Index} {coverage.Period:yyyy-MM-dd} {coverage.Matched} of {coverage.Holdings} holdings, {coverage.HoldingsShare:P1}, {coverage.ValueShare:P1} of the value{(coverage.Stands ? string.Empty : ", under a floor")}"));
        }

        foreach (var fall in EquityBrief.Core.History.LongFloors.Falls(matched.Schedules, EquityBrief.Worker.History.LongMembers.IsMatched(matched)))
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: fell by half and priced under no code: {fall.Index} {fall.Name}, {fall.BeforePrice:0.00} at {fall.Before:yyyy-MM-dd} and {fall.LastPrice:0.00} at {fall.Last:yyyy-MM-dd}, {(EquityBrief.Core.History.LongFloors.LeftOutAs(fall.Name) is { } named ? "left out by name, " + named.NamedAs : "not left out by name")}"));
        }

        var left = EquityBrief.Worker.History.LongMembers.LeftAs(writing, matched);

        foreach (var year in EquityBrief.Core.History.LongLeaving.ByYear(matched.Schedules, EquityBrief.Worker.History.LongMembers.IsMatched(matched), (index, name) => left[(index, name)]))
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: left out {year.Index} {year.Year}: {string.Join(", ", EquityBrief.Core.History.LongLeaving.Kinds.Select(kind => $"{kind} {year.Share(kind):P2}"))} of the value held at its quarter ends"));
        }

        if (stops.Count > 0)
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: stopped, {stops.Count} stop(s), nothing written; this goes to the operator with what was found"));

            return 2;
        }

        var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
        var forms = Directory.GetFiles(Path.Combine(writing, EquityBrief.Worker.History.LongScheduleFilings.HeadersFolder))
            .Select(file => EquityBrief.Worker.History.LongScheduleFilings.HeaderOf(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)))
            .ToDictionary(filing => filing.Accession, filing => filing.Form, StringComparer.Ordinal);
        var written = await EquityBrief.Worker.History.LongMembers.WriteAsync(store.DatabaseFile, FormattableString.Invariant($"long-members-{startedAt:yyyyMMddTHHmmssZ}"), matched, forms, EquityBrief.Worker.History.LongMembers.CheckedAs(writing), left, clock, startedAt);

        Console.WriteLine(FormattableString.Invariant($"long-members: {written} row(s) written"));

        return 0;
    }

    if (VerbArguments.Value(args, "--match") is { } captured)
    {
        var matched = EquityBrief.Worker.History.LongMembers.Match(captured);

        foreach (var quarter in EquityBrief.Worker.History.LongMembers.Quarters(matched))
        {
            var keys = string.Join(", ", quarter.ByKey.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + " " + pair.Value.Count.ToString(CultureInfo.InvariantCulture)));

            Console.WriteLine(FormattableString.Invariant($"long-members: {quarter.Index} {quarter.Period:yyyy-MM-dd} {quarter.Matched} of {quarter.Holdings} matched, {(quarter.Value == 0m ? 0m : quarter.MatchedValue / quarter.Value):P2} of the value; {keys}"));
        }

        if (args.Contains("--each", StringComparer.Ordinal))
        {
            foreach (var schedule in matched.Schedules.OrderBy(one => one.Index, StringComparer.Ordinal).ThenBy(one => one.Period))
            {
                for (var place = 0; place < schedule.Holdings.Count; place++)
                {
                    if (!matched.Matches[schedule.Index].ContainsKey((schedule.Period, place)))
                    {
                        var holding = schedule.Holdings[place];

                        Console.WriteLine(FormattableString.Invariant($"long-members: none {schedule.Index} {schedule.Period:yyyy-MM-dd} {holding.Name} | {holding.ValuePerShare:0.0000} a share, {holding.Value:N0}"));
                    }
                }
            }
        }

        return 0;
    }

    if (VerbArguments.Value(args, "--read") is { } kept)
    {
        var (schedules, unread) = EquityBrief.Worker.History.LongScheduleFilings.Read(kept);

        foreach (var schedule in schedules.OrderBy(one => one.Period).ThenBy(one => one.Index, StringComparer.Ordinal))
        {
            Console.WriteLine(FormattableString.Invariant($"long-members: {schedule.Period:yyyy-MM-dd} {schedule.Index} {schedule.Holdings.Count} holding(s), {schedule.Holdings.Select(one => one.Industry).Distinct().Count()} heading(s), {schedule.Holdings.Sum(one => one.Value ?? 0m):N0} dollars, off {schedule.Accession}"));
        }

        foreach (var line in unread)
        {
            Console.WriteLine("long-members: not read: " + line);
        }

        return 0;
    }

    Console.Error.WriteLine("long-members: give '--capture --into <folder>' or '--read <folder>'.");

    return 2;
}

// The data check over every stock's pulled sessions, written whole for the run or, with '--print', printed and written nowhere;
// or one filer's filings read from the SEC into a folder and the end its history takes from them.
// see: The data check classifies every stock's pulled sessions by stated rules into a table of its own, and moves no price row
// see: A stock's history ends by rule on its company's last regular session read from its Form 25 or the 8-K completing its merger
static async Task<int> DataCheckRun(string[] args)
{
    var configuration = Configuration();
    var clock = SystemClock.ForUnitedStatesSessions();

    if (VerbArguments.Value(args, "--end") is { } cik)
    {
        if (VerbArguments.Value(args, "--into") is not { } folder)
        {
            Console.Error.WriteLine("data-check: give '--end <cik> --into <folder>'.");

            return 2;
        }

        var filings = new EquityBrief.Worker.History.HistoryEndFilings(SecEdgarFilerFilingsFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty)));
        var end = await filings.CaptureAsync(cik, folder);

        Console.WriteLine(FormattableString.Invariant($"data-check: {filings.Requests} request(s) to the SEC; {end.Says}"));

        return 0;
    }

    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var longHistory = args.Contains("--long", StringComparer.Ordinal);
    var checker = new EquityBrief.Worker.History.DataChecker(clock, store.DatabaseFile, longHistory);
    var outcome = await checker.RunAsync(FormattableString.Invariant($"{(longHistory ? "data-check-long" : "data-check")}-{clock.UtcNow:yyyyMMddTHHmmssZ}"), write: !args.Contains("--print"));

    foreach (var line in EquityBrief.Worker.History.DataChecker.Lines(outcome).Concat(args.Contains("--each") ? EquityBrief.Worker.History.DataChecker.Each(outcome) : []))
    {
        Console.WriteLine(line);
    }

    return 0;
}

// The named stocks' outcomes decided on or after a day, scored again over the bars a ruled correction replaced.
// see: An outcome decided over bars a ruled correction replaced is scored again by a remedy that names the stock, and no other outcome is rewritten
static async Task<int> OutcomesAgainRun(string[] args)
{
    if (VerbArguments.Value(args, "--names") is not { } listed
        || !DateOnly.TryParseExact(VerbArguments.Value(args, "--from") ?? string.Empty, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from))
    {
        Console.Error.WriteLine("outcomes-again: give '--names <codes> --from <yyyy-MM-dd>'.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var filler = new EquityBrief.Worker.Returns.ForwardReturnFiller(clock, store.DatabaseFile);
    var removed = await filler.ClearDecidedAsync(listed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), from);
    var scored = await filler.RunAsync(FormattableString.Invariant($"outcomes-again-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine(FormattableString.Invariant($"outcomes-again: {removed} outcome(s) removed; {scored.RowsWritten} row(s) written, {scored.Matured} matured, {scored.Immature} not yet matured"));

    return 0;
}

// From the 24.47 correction of 2026-11-28 the writers running now, which tools/merge asks before it merges.
// see: The merge script refuses while any writer runs and names it, read off the machine's processes and the run log
// The off-peak run's steps one after another, each from this build, as tools/offpeak and the queue page's press start it.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
static async Task<int> OffPeakVerb()
{
    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);
    var assembly = Path.Combine(AppContext.BaseDirectory, WorkerDrainLauncher.Assembly);

    return await new OffPeakDesk(SystemClock.ForUnitedStatesSessions(), store.DataRoot, Console.Out, (step, said) => OffPeakDesk.StepAsync(assembly, step, said)).RunAsync();
}

static async Task<int> WritersVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var migrating = args.Contains(EquityBrief.Worker.Merge.MergeGuard.MigratingFlag, StringComparer.Ordinal);

    return await new EquityBrief.Worker.Merge.MergeGuard(store.DataRoot, store.DatabaseFile, migrating).RunAsync(Console.Out);
}

// A line the operator asked for under a stored night, written as one row on the run log, which the Run page draws beneath the
// night's headline.
// see: A line the operator asks for under a night is one row on the run log, drawn beneath that night's headline on the Run page
static async Task<int> NightNoteVerb(string[] args)
{
    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--session") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var session)
        || VerbArguments.Value(args, "--words") is not { Length: > 0 } words)
    {
        Console.Error.WriteLine("night-note: give '--session <yyyy-MM-dd>' and '--words <the line>'.");

        return 2;
    }

    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);

    return await EquityBrief.Worker.Nights.NightNote.WriteAsync(store.DatabaseFile, SystemClock.ForUnitedStatesSessions(), session, words, Console.Out);
}

// A queued survivor retired by hand on the operator's word, with why, through the survivors' desk.
// see: A queued survivor is retired by hand on the operator's word with why, its picks kept and no night walking it again
static async Task<int> SurvivorRetireVerb(string[] args)
{
    if (!long.TryParse(VerbArguments.Value(args, "--id") ?? string.Empty, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
        || VerbArguments.Value(args, "--why") is not { Length: > 0 } why)
    {
        Console.Error.WriteLine("survivor-retire: give '--id <survivor>' and '--why <words>'.");

        return 2;
    }

    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Loop.SurvivorDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile).RetireQueuedAsync(id, why, Console.Out);
}

// A queued survivor started as a test of its strategy's rule, by hand on the operator's yes and in no other way.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
static async Task<int> SurvivorStartVerb(string[] args)
{
    if (!long.TryParse(VerbArguments.Value(args, "--id") ?? string.Empty, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || !VerbArguments.Has(args, "--word"))
    {
        Console.Error.WriteLine("survivor-start: give '--id <survivor>' and '--word', which is your yes to starting it.");

        return 2;
    }

    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Loop.SurvivorDesk(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile).StartAsync(id, Console.Out);
}

// A new test's result on past prices beside its rule and the fund, for every idea that waits for a yes, or the one '--idea' names, or a
// running rule with the settings '--move' gives moved. It asks for nothing needing a key, so it reads no secrets file, and it starts
// nothing.
// see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
// see: The secrets file is read by the worker alone, and no script or command or error prints any of it
static async Task<int> TestPastVerb(string[] args)
{
    var store = new StoreLocation(WorkerConfiguration.WithoutSecrets(AppContext.BaseDirectory)[StoreLocation.DataRootKey] ?? string.Empty);
    var past = new EquityBrief.Worker.SharedAccounts.TestPast(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out);

    if (VerbArguments.Value(args, "--rule") is { } rule)
    {
        return await past.RunMovedAsync(rule, [.. args.Select((word, at) => (word, at)).Where(one => one.word == "--move" && one.at + 1 < args.Length).Select(one => args[one.at + 1])]);
    }

    if (VerbArguments.Value(args, "--idea") is not { } named)
    {
        return await past.RunAsync(null);
    }

    if (!long.TryParse(named, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
    {
        Console.Error.WriteLine("test-past: give '--idea <number>', or nothing to work every idea that waits, or '--rule <name>' with each '--move <setting>=<value>'.");

        return 2;
    }

    return await past.RunAsync(id);
}

// A list of tests stopped together, or read back with nothing stopped where the operator's word is not given.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
static async Task<int> StopTests(string[] args)
{
    var store = new StoreLocation(Configuration()[StoreLocation.DataRootKey] ?? string.Empty);

    return await StopTestsVerb.RunAsync(args, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, Console.Out, Console.Error);
}

// Each strategy's test read against its rule after a night, as the off-peak run starts it, and stopped where its own rule says it is done.
// see: A test stops by itself once it has made its rule's own trades for three months or cannot reach enough trades within a year
static async Task<int> TestsEnd(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await TestEndingsRun.RunAsync(
        SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, PhoneOf(configuration, TestEndingsRun.Stage), VerbArguments.Has(args, TestEndingsRun.Word), Console.Out);
}

static int NoVerb()
{
    Console.Error.WriteLine(
        "EquityBrief.Worker: no verb given. 132 are built:'migrate' applies pending migrations, " +
        "'nightly --fixture <folder>' runs the night's steps in order, with '--resume' running the rest of the newest " +
        "night from the first step its tries have not finished, " +
        "'fundamentals --ticker <TICKER>' fetches one name's quarters and balance sheet, " +
        "'research --ticker <TICKER>' writes the sections of one name's research that are not written or have gone " +
        "stale, with '--refresh' to fetch its figures again and write every section again, once a day, '--paid-for-local' to have the paid model write the " +
        "local lane's sections as well, and '--section <section>' to write one section the checker left out again alone on the local model, " +
        "'drain' works through the reports a screen asked for, oldest first, running the research verb for each, with " +
        "'--now <TICKER>' writing that one request alone ahead of the queue and '--at-peak' writing it inside a peak window too, and " +
        "'register --candidate <name> --rule <rule> --test <test> --evaluator <evaluator> --parameters <name=value,...>' " +
        "registers a candidate condition before anything scores it, with '--retire <name> --evidence <figures>' " +
        "writing the new row that withdraws one and '--the-three' writing phase 10's three rows at one instant, and " +
        "'register --replace-live <live name> --combination <plan> --evidence <text>' puts another plan live for a price strategy on " +
        "the S&P 400 or 600, the version it replaces run no more and its trades closed at the next open, with '--go-back <live name> --evidence <text>' " +
        "taking that back, and " +
        "'version --rule <rule> --live-window' opens a ladder rule's live window, '--version <name> --parameters <name=value,...>' " +
        "opens a version beside it, '--trend-version <name>' opens one of the trend rule's three versions at the numbers the code " +
        "carries, '--replace <name> --with <name> --parameters <name=value,...> --evidence <text>' closes one and " +
        "opens the version replacing it, '--close <name> --evidence <text>' closes one, '--backfill <yyyy-MM-dd>' scores a past " +
        "night the store computed under the windows open now, and '--list' names the open windows, " +
        "'filter-counts' prints the swing filter's shape counts over the nights the store keeps bands and plans for, " +
        "with '--year' to replay every session of the stored year as well, reading the store and writing nothing, and " +
        "'shape --accept <proposal>' opens a shape proposal's settings as the next filter version, '--settings <name=value,...> " +
        "--evidence <text>' with '--trade ladder' or '--trade swing' opens settings the operator ruled, '--restarts <blocks>' states " +
        "the live filter's blocks an acceptance restarts, and '--reject <proposal> --reason <text>' records a proposal's rejection, and " +
        "'filter-history --from <yyyy-MM-dd> --through <yyyy-MM-dd>' replays the swing filter's results for sessions before its " +
        "first stored night, for the trigger's arrival alone, with '--remove' taking those sessions' replayed results out once no " +
        "night can read them, and " +
        "'history-pull --from <yyyy-MM-dd>' stores the daily bars and earnings prints of every name the index held from that " +
        "date to tonight apart from the store's own, each row marked by its pull, '--surprises' with it stores the earnings " +
        "surprises the calendar files over the span instead, '--market' the index's and the VIX's daily series, " +
        "'--sector-etfs' the eleven sector funds' daily series, '--companies' each name's filer, GICS sector and quarterly " +
        "share counts with the days they were filed, '--splits' each name's splits, 'history-pull --revenue' each pulled " +
        "company's revenue as its filer filed it, 'history-pull --members --index <MID or SML>' the S&P 400's or 600's " +
        "members today, survivors alone, which '--index' then gives every other pull its names from, " +
        "'--compare --since <yyyy-MM-dd>' compares the pulls made from that day on with those made before it at the " +
        "store's scale and writes nothing, and " +
        "'--purge <pull>' removes a pull whole, and " +
        "'quarters' runs the night's quarters step by hand, asking for the members due and the next of the fill, " +
        "'quarters --companies' asks instead every member no fetch has stored a company for, storing its filer, GICS " +
        "sector and share counts beside its quarters, 'quarters --refetch-unread' asks instead every member whose newest " +
        "fetch read no interest expense, 'quarters --refetch-unfiled' every member whose newest company row carries no " +
        "filer, 'quarters --refetch-misfiled' every member whose newest company row carries a filer other than the SEC's " +
        "own ticker file's, and 'quarters --refetch-lines' every member whose newest fetch read none of the " +
        "gross profit and the cash flow lines, each stating its asks and their weighted calls before the first request, '--most <n>' " +
        "caps the asks a run makes, and '--index <MID or SML>' asks a wider index's members, " +
        "'members' runs the night's membership and backfill steps by hand, the S&P 400's and 600's members read " +
        "from their funds' files beside the index's and each member holding no bar asked for its year, " +
        "'index-families' runs the night's index families step by hand over the newest session the store holds, the S&P " +
        "400's and 600's provisional rules read by the sweep's own code into their tables and asking for nothing, with " +
        "'--leavers' instead selling again each holding the books sold on leaving the index at its stock's stored close on " +
        "the session it was sold, its round trip from that close, " +
        "'replay-copy --into <folder>' copies the store twice for a replay while the night's lock is held, to a folder outside " +
        "the data root, 'replay-prepare --from <yyyy-MM-dd>' prepares a replay's copy, one carrying the copying's mark beside it, for the first " +
        "night the replay runs, 'replay-night --session <yyyy-MM-dd>' runs that night's deciding steps over the copy with its " +
        "ceiling moved to it, asking nothing of a feed, and 'replay-compare --old <store> --new <store>' compares the two " +
        "replayed copies' trades rule by rule, each refusing a store that is no replay's copy, " +
        "'history-pull --index-funds' pulls SPY's, IJH's, IJR's and HYG's daily series, and " +
        "'measure-sources --sector <sector> --sites <a,b> --industries <x,y>' searches each proposed site for each declined " +
        "industry as a theme pass does and says which would join the sector's sites, writing a report and nothing to the store, " +
        "'measure-search' searches the theme search's five measured industries on both search tools the runbook names, a site " +
        "at a time and the whole list together, counting what each form returned and would admit, writing a report and nothing " +
        "to the store, '--industries <x,y>' naming others and '--capture' keeping the second tool's requests and answers beside " +
        "it. '--live' " +
        "'sweep' replays the swing filter over the stored history across its designs and settings, reading the store and " +
        "writing nothing to it, and writes its report in a run folder of its own beside it, '--run <name>' going on with a " +
        "run started before from its last saved chunk, " +
        "'sweep-family --family <name>' replays a setup family's rule over the stored history across its settings, the " +
        "sector heavyweights' book among them over the companies, share counts, splits and funds the history pull stored, " +
        "reading the store and writing nothing to it, and writes its report in a run folder of its own, " +
        "'sweep-family-ideas --family <name>' adds each of the pullback's ideas that fits the breakout or the earnings " +
        "drift to its rule as frozen, one at a time over the stored history and the market series, reading the store " +
        "and writing nothing to it, and writes its report in a run folder of its own, " +
        "'sweep-context' adds the earnings drift's revenue growth, as a filter and as an order, and the pullback's order " +
        "by its RSI's fall to their rules as frozen, one at a time over the stored history and each filer's revenue as " +
        "filed, reading the store and writing nothing to it, and writes its report in a run folder of its own, " +
        "'sweep-wider' replays each swing family at its frozen settings on the S&P 1500, today's 400 and 600 members " +
        "beside the S&P 500's history, against the 500 alone, every 1,500 figure saying it holds survivors only, reading " +
        "the store and writing nothing to it, and writes its report in a run folder of its own, " +
        "'sweep-index --index <MID or SML> --family <name>' sweeps a setup family on the S&P 400 or 600 alone, its " +
        "strength, market check and benchmark read on that index and every result after costs, on membership as it " +
        "stood or with '--survivors' on survivors only, reading the store and writing nothing to it, and writes its " +
        "report and figures in a run folder of its own, " +
        "'sweep-answer --run <name>' records the answer a sweep run states, whether a setting it read met the floors, " +
        "which a family's card reads to say its sweep found none, '--newest <family> --index <index>' in place of the run " +
        "naming the newest run stating one for that family on that index, " +
        "'rule-record' replays each rule a pick's card names on each index at its one setting over the pulled history, " +
        "each trade after its cost, and stores its record for the card, with '--index <GSPC, MID or SML>' one index alone " +
        "and with '--print' printing each record and writing nothing, " +
        "and 'rule-record --nights' replays instead each standing rule's listed count on every session of the pulled " +
        "history, the live rules and the breakout's and the drift's variants at their grid settings, for the cards' " +
        "stretch lines, and 'rule-record --open-floor' replays the S&P 500's live drift rule beside the same rule " +
        "skipping a fill whose reward to risk at the open is under 1, registering nothing and writing both on its run " +
        "log row for the drift's card, with '--print' printing them and writing nothing, " +
        "'ledger-build --index <GSPC, MID or SML> --from <yyyy-MM-dd> --through <yyyy-MM-dd>' writes the setup ledger's " +
        "history for one index over the span, every member-session a family's loose gates pass over the pulled bars " +
        "merged with the store's, each replayed to its end, a chunk of sessions at a time, going on from the sessions " +
        "not yet written, waiting for the night and holding the drain's lock while it writes, with '--again' writing " +
        "the span again, and 'ledger-build --long --index <GSPC, MID or SML>' writing the long ledger of 2005 to 2018 over " +
        "the long history under both readings, the sessions it holds frozen, then the standing setups whose prices stopped " +
        "at their last price and each family's years, " +
        "'ledger-check --index <GSPC, MID or SML>' rebuilds a seeded sample of each year's history setups from the " +
        "history read through the build's own end and cut at each one's session, a swing setup's own readings by its " +
        "family's gates, and names every reading that differs from the one stored, '--long' checking the long ledger's, " +
        "'ledger-build --every-session --index <GSPC, MID or SML>' states the count and the time of every member's readings on " +
        "every session from 2005 and writes them only with '--word', and 'ledger-check --every-session' names every reading of a " +
        "seeded sample that differs, with '--ledger-members' also rebuilding the sampled sessions from 2019 over the standing " +
        "ledger's members and naming why the table holds no row of a ledger setup, " +
        "'long-ledger --measure' reads the long ledger's measure and writes nothing, " +
        "'sector-splits --measure' reads each family's setups split by its sector as it stood and writes nothing, " +
        "'loop-search --long --index <GSPC, MID or SML>' searches the breakout's, the drift's and the dip's grids again over the " +
        "long history, every third test year with the setting carried between, a family at a time, '--again' searching a " +
        "family written through the same session afresh, and " +
        "'plan-points --index <GSPC, MID or SML>' walks every flagged setup of the four price families under every entry, " +
        "stop and sale, '--family <pullback, breakout, drift or dip>' walking and writing that family alone, each with '--print' writing nothing, and with '--drift-checks' walking the drift as traded beside its " +
        "first-pullback entry and its sales check alone and together, writing nothing, " +
        "'card-plans' prices each price family's pick on the newest night's cards at its family's recommended plan again " +
        "and writes the night's cards of Quality at a fair price's and the Fundamentals family's buys again, " +
        "'--session <yyyy-MM-dd>' a night named, " +
        "'ledger-next-open --index <GSPC, MID or SML>' prices each settled setup at the close of the night that listed " +
        "it and at the next session's open with the same stop, target, trail and cap, and states the differences by " +
        "family and year with how often the next open fell under the stop or over the target, writing nothing, " +
        "'ledger-exits --index <GSPC, MID or SML>' prices each settled swing setup three ways, sold at the close that " +
        "triggered its exit as stored, at the open of the session after it, and with the target as a resting order " +
        "filled on the first session whose high reaches it, and states the results and the edges after costs by " +
        "family and year on a page under the data root's loop folder, writing no store row, " +
        "'ledger-score-audit --index <GSPC, MID or SML>' scores each settled swing setup entered in a test year by " +
        "that year's stored model, places it among the model's own hundredths in five groups and states each " +
        "group's setups, winning share, mean edge after costs and the rule's own picks, the setups since the first " +
        "monthly run by the newest model fitted before their night, on a page under the loop folder, writing no " +
        "store row, " +
        "'drift-surprises' reads every S&P 500 drift row a night stored a surprise on against the calendar's figure " +
        "today for the same print, and the pulled surprises the history reads, and prints how many differ and by how " +
        "much, writing nothing, " +
        "'loop-entry-check --index <GSPC, MID or SML>' reads the entry check's readings of each live pass as of its " +
        "session in bands and walks each live pullback, drift and breakout at two wait entries beside the next-open " +
        "buy, on a page under the loop folder, registering nothing and writing no store row, " +
        "'loop-open-floor --index <GSPC, MID or SML>' walks the drift's rules standing on the index as the per-rule " +
        "test walks them with the open floor beside the live or provisional rule, skipping a fill whose reward to " +
        "risk at the open is under 1, and judges it against that rule in the drift's own correction over the test " +
        "years, on a page under the loop folder, registering nothing and writing no store row, " +
        "'ledger-night' runs the setup ledger's night step over the newest night the store holds, as the night does, " +
        "writing that night's setups and every member's readings again and stating its time, refused while a night holds " +
        "the store, " +
        "'scores' scores every member of the three indices holding a bar on the newest night the store holds on the nine " +
        "checks of its filings as first filed, as the night's step does, and states its time, refused while a night holds " +
        "the store, " +
        "'fill' prices every stored trade whose next session is stored at that session's open, as the night's step " +
        "does, with '--again' pricing every one again over what an earlier run wrote, " +
        "'filings' reads the archive's daily index for the days since the refresh last read one and asks the facts of " +
        "the members of the three indices that filed a report, an amendment or a results announcement, as the night's " +
        "step does, 'filings --whole' asks every filer the store knows for its facts once, each storing every fact " +
        "not yet stored as first filed, 'filings --join-predecessors' copies under each company that re-filed under a new " +
        "number its predecessor's stored facts where the two filers' figures agree and takes out what it copied for a stock left off, asking the archive for nothing, and 'filings --instances --from <yyyy-MM-dd>' reads each member's report filed " +
        "since that day that the store holds no fact of from its own XBRL instance, " +
        "'insiders-history' reads each quarter of the SEC's insider data sets from 2018q1 through the newest posted that " +
        "no earlier read recorded, one request a quarter and one for the page listing them, and stores every company's " +
        "Forms 4 and 4/A, with '--from <quarter>' and '--through <quarter>' as 2026q3 bounding the quarters and " +
        "'--again' reading every quarter again and storing only the filings not stored, and " +
        "'insiders --from <yyyy-MM-dd>' reads the members' Form 4 and 4/A filings of each weekday's index through " +
        "'--through <yyyy-MM-dd>' or the newest day the refresh has read, as the night's refresh does, with '--compare' " +
        "setting each filing the store holds already against its stored rows and writing nothing, " +
        "'sec-tickers' reads the SEC's own file of every listed ticker and its filer, one request, and keeps it, which " +
        "the quarters fetch reads for a member the provider files no CIK for, " +
        "'loop-test --index <MID or SML>' runs the walk-forward tester over Part 0's procedures, each run inside every " +
        "fold on the years before its test year and scored on that year against the index's current rule, and stores " +
        "each proposal's verdict and test years, with '--month <yyyy-MM>' naming the month the run is for and " +
        "'--print' printing each verdict and writing nothing, " +
        "'loop-rules --index <GSPC, MID or SML>' walks every family rule standing on the index at its own settings over " +
        "the test years and stores each variant's verdict against its live or provisional rule and each of those against " +
        "its benchmark, a rule the history cannot walk stored with why, with '--month <yyyy-MM>' and '--print' as " +
        "'loop-test' reads them, and '--books' printing the live books alone at the nine stops and take-profits, today's full " +
        "exit beside the full at the risk alone, the full beyond and the half, chosen in points a month among the last three " +
        "and each per dollar risked against the index's other stocks bought the same way, or without '--print' writing each " +
        "live book's record box at the exit it trades and nothing else, " +
        "'loop-pooled --month <yyyy-MM>' sums each family's rules across the three indices' per-rule tests of the month " +
        "into one verdict, and each kind of change registered on two or more indices beside it, and stores each, with " +
        "'--print' printing each verdict and writing nothing, '--long' on either reading the long history from each " +
        "family's own first test year, " +
        "'loop-long --month <yyyy-MM>' runs the monthly run's last step by hand, the long test on each index the month " +
        "holds none for and the verdict across the three over it, " +
        "'loop-links --index <GSPC, MID or SML>' works which readings go with winners over each family's settled setups " +
        "on the index and stores every reading's row, with '--month <yyyy-MM>' and '--print' as 'loop-test' reads them, " +
        "'loop-apply' applies each change the operator approved on the Loop page that no apply has answered, as the " +
        "night does before the S&P 400's and 600's families, an S&P 400 or 600 swing family's written as the setting it " +
        "stands at from the next night and every other refused with why, " +
        "'loop-ideas --index <GSPC, MID or SML>' puts to the local model the prompts each family's tables make in each of " +
        "the tester's folds on the index, each one its pin has answered already asked nothing again, and stores each " +
        "answer or the cause it was refused for, which the tester's next run reads, " +
        "'loop-month' runs the month's steps in order, the SEC's facts asked whole, the history written again beside the " +
        "standing one and kept where a family would lose its benchmarks, each index's point-in-time check, " +
        "which readings go with winners on each index, the idea generator on each index, " +
        "each index's tester run, each index's per-rule test and the month's report naming the one proposal a family an " +
        "index puts to you, with " +
        "'--month <yyyy-MM>' naming the month, and run again goes on from the first step no try of the month held, as " +
        "tools/monthly runs it from a clean copy of main's commit, " +
        "'sweep-fundamentals --index <GSPC, MID or SML>' searches the fundamentals-first family's 27 registered settings " +
        "over the pullback's listings on the index's history, each walked after its round trip, and prints each setting's " +
        "trades, edge and years against the family floors with what luck passes, writing nothing, " +
        "'sweep-ideas' adds each new idea to the base, today's rule with its reward-to-risk floor at 2, one at a time " +
        "over the stored history and the market series, reading the store and writing nothing to it, and writes its " +
        "report in a run folder of its own, " +
        "'label-news' asks the local model of every stored story not yet read under the question's version whose news it is and what it says of the company, " +
        "as the off-peak run starts it, with '--session <yyyy-MM-dd>' naming the night, '--all --until <yyyy-MM-ddTHH:mmZ>' reading every stored story and '--pin' writing the version it labels under, and " +
        "'news-test' reads every story marked by hand and every one the operator marked wrong under the news question, holds each answer against its mark and stores what they came to, which '--pin' waits for, " +
        "with '--load <file>' keeping the marked stories of a file, and " +
        "'news-study' studies what the news before a buy said of our own finished trades and changes nothing that trades: '--draw <folder>' draws 300 of them from the saved orders of the shared account test, " +
        "'--tickers <file>' keeps the earlier tickers looked up by hand, '--read --word' asks the news provider and the local model of every trade on the operator's word, each beside its index's fund and with the market's news, with what the model suggests written down between the two halves, and " +
        "'--write <file>' writes all it holds to one file, '--winners' draws the big winners and as many other stocks with the calls that are left once every trade is read, and started again reads their news, and " +
        "'--write-winners <file>' writes those, and " +
        "'news-fill --days <n>' stores the articles of the last n days from the news feed's dated query, one a day, " +
        "for the names the index holds, and " +
        "'backup' copies the store into the copies' folder once no night or drain holds it, opens and reads the copy " +
        "and keeps the newest three, as the night starts it after the labeller with '--after-labeller' waiting for " +
        "the labeller too, and " +
        "'quote --ticker <TICKER> --asked <yyyy-MM-ddTHH:mm:ssZ>' asks the provider once for the name's delayed quote " +
        "inside the regular session and under the day's cap and stores it with each band's distance at its price, as a " +
        "name page's press starts it, and " +
        "'analysts --ticker <TICKER> --asked <yyyy-MM-ddTHH:mm:ssZ>' asks Yahoo once for the stock's analysts under the " +
        "New York day's cap and stores the targets, the counts by month and every firm's action, as a chart page opened " +
        "starts it, and " +
        "'analyst-ratings --ticker <TICKER> --asked <yyyy-MM-ddTHH:mm:ssZ>' asks TipRanks' count of the month's calls and, " +
        "under the limit and only 15 days after TipRanks last answered for the stock, its recent ratings, and stores them, as a chart page's " +
        "press starts it, and " +
        "'analysts-refresh' asks Yahoo through the analyst job for each member of the three indices on the newest stored " +
        "session it has never asked or asked longest ago, while the New York day's asks stand under 80, the chart page's 100 " +
        "less 20 left to it, stopping after three failed asks in a row, as the off-peak run starts it after the labeller, and " +
        "'short-interest' reads FINRA's consolidated short interest for each settlement from the newest the store holds, " +
        "every stock the three indices held on or after it, 500 symbols a request, and keeps each report with the day FINRA " +
        "published it, as the off-peak run starts it after the labeller, with '--history' reading every settlement from " +
        "FINRA's first, free and keyless, and " +
        "'names' asks the provider's list of the US exchanges' symbols once a week, one request at a weight of one, and keeps " +
        "each member of the three indices' company name as the list spells it, as the off-peak run starts it after the short " +
        "interest, asking nothing inside the week since its last read, and " +
        "'dividends --history --from <yyyy-MM-dd>' asks each member the index holds today for its dividends from that date, " +
        "one request a member, stating its asks and their weighted calls before the first request, and keeps each beside " +
        "the ones the nights kept, with '--index <GSPC, MID or SML>' naming the index and '--names' with codes between " +
        "commas asking only those members, and " +
        "'local-run --slot early' or '--slot late' runs the local run's slot, fetching from the SEC the members' results " +
        "releases accepted since the slot before and checking the newest reading pin before " +
        "anything is read and asking nothing past the slot's last instant, '--pin' writes a new reading version from the " +
        "model's file hashed whole, the runtime a probe's answer states and the instruction's version, and '--twice' " +
        "reads every results release a research pass stored twice under the pin and states how many were answered " +
        "alike, each loading the local model where it is not loaded and leaving the runtime as it found it, and " +
        "'compare-labels' labels again on the local model, under the labeller's own instruction, every article the news " +
        "job's paid profile labelled that the store still holds, and writes the agreement on each label's kind and " +
        "direction and how many of its reasons held no digit to a file under the data root, writing nothing to the store, " +
        "'compare-reviews' asks the local model again every review the run log holds, over the pass's version, its night's " +
        "facts file and the documents it cites, and writes how many outcomes agreed and how many of the drafts' sentences " +
        "both reviews kept or both changed to a file under the data root, writing nothing to the store, and " +
        "'releases --history --from <yyyy-MM-dd>' fetches every ledger filer's results releases from the one before its " +
        "first session in the ledger from that day through its last, with '--until <HH:mm>' stopping cleanly at that " +
        "time in New York, and goes on from where an earlier run stopped, and 'releases --exhibits' reads each stored " +
        "filing's page once for the exhibit it names as the release and stores that one in the place of the one " +
        "stored where they differ, and " +
        "'publish-site' writes the read-only copy of the site into the data root's site folder through the read surface " +
        "built beside the worker, asking no provider and writing nothing to the store, reads it for forms, the surface's " +
        "addresses, secrets, paths and the account's settings, and writes its report beside the folder, with '--upload' " +
        "uploading the folder to its own Cloudflare Pages project once the report refuses nothing, " +
        "'refetch --names <codes> --live' asks the provider for each stock's year and replaces it through the corporate action " +
        "check's own path, one request a stock, " +
        "'late-bars --live' asks once more for each member the night's day file carried nothing for, as the off-peak run does, " +
        "'entry-readings' reads the entry check's readings of the newest night, as the night's own step does, " +
        "'split-names' keeps each name a page splits at its capitals, as the night's own step does, " +
        "'ticker-join --ticker <code> --earlier <code>' records that a stock's earlier sessions sit under another ticker at the " +
        "provider, 'session-mark --ticker <code> --session <yyyy-MM-dd> --kind <kind> --says <words>' records the operator's word on a " +
        "session of its pulled history, 'data-check' classifies every stock's pulled sessions into the data check's rows, with " +
        "'--print' writing nothing and printing the counts, '--each' printing every finding a line besides, '--long' reading the long history's prices from 2005 in place of the pull, " +
        "and '--end <cik> --into <folder>' reading a filer's filings from the SEC into the folder and printing where its history ends, " +
        "'long-members' builds the long history's folder from the trust's older filings and the provider's day files with " +
        "'--capture', '--days', '--ask', '--filers', '--checks' and '--named', each '--into <folder>', and with '--write <folder>' " +
        "matches the funds' schedules and writes the membership back to 2005 where no stop stands, " +
        "'long-prices' asks every code of the long history for its prices from 2004, its splits and dividends and each filer's filings with " +
        "'--capture --into <folder>', after stating what it asks, '--past-the-stop' asking past the day's stop on the operator's word, and with " +
        "'--write <folder>' writes them whole where no stop stands, '--print <folder>' writing nothing, '--each' naming every end and difference, " +
        "and '--counts-read' recording the operator's word that the long data check's counts have been read, " +
        "'--report-days' writing again the report days read off 8-K filings carrying item 2.02, " +
        "'--spans' writing the long spans again from the store alone and '--behind' naming each current member whose spans end more " +
        "than 2 sessions before its newest bar, failing where any does, '--capture --into <folder> --again <ASKED[:FOR],...>' asking " +
        "the codes named again, each for its own member sessions or the code's after the colon, and refusing a code marked held none, " +
        "and '--held-none <folder>' after the write marking each such code's member sessions still without a price, " +
        "'filing-text' asks the SEC once for each member's quarterly and annual report from 2017 with '--capture --into <folder>', after stating what it asks, one filer's alone with '--filer <cik>', and with " +
        "'--write <folder>' writes how much each report's words moved since the same quarter's a year before, '--print <folder>' writing nothing and '--count' asking nothing, " +
        "'long-facts' asks the SEC once for each long filer's facts with '--capture --into <folder>', after stating what it asks, and with " +
        "'--write <folder>' writes the periods before the standing table's first whole, '--print <folder>' writing nothing, " +
        "and '--measure' reading each filing-based family's and the drift's first test year on each index, writing nothing, " +
        "'quarters-moved --from <yyyy-MM-dd>' reads again each S&P 400 and 600 member's profit and cover parts and each S&P 500 " +
        "member's state over its quarters read from their filings and then their results releases on every night from that day, " +
        "draws each index's list again five a family with the trades each night held and prints the picks it adds and removes " +
        "and the parts of EW, OHI, SBRA and LTC on 2026-11-05, writing nothing, " +
        "'judge-facts --session <yyyy-MM-dd>' prints the AI stock picker's facts of a stored night, a member's short row and full sheet " +
        "with '--ticker <ticker>' or each field's count held, writing nothing, and with '--write' stores the night's, " +
        "'judge-naming --session <yyyy-MM-dd> --seed <n> --until yyyy-MM-ddTHH:mmZ' asks the local model to name the companies " +
        "behind a seeded sample of that night's stored facts, on the operator's word, " +
        "'after-night' is the process the night starts as its last step, which writes the newest night's order changes, waits for the read surface " +
        "to draw Home, Plans and Run, and runs the picks proof and the site sweep, or with '--session <yyyy-MM-dd>' a night named, " +
        "'judge-pick' is the AI stock picker's process its own task starts as the store's copy ends, which waits until no run is writing, " +
        "writes the newest night's facts, picks up to five under the local model's lock, every version to its end, and writes the night's order changes again, never stopped, " +
        "or with '--session <yyyy-MM-dd>' a night named, " +
        "'judge-replay' prints the AI stock picker's replay of the nights after the model's cutoff, their count, the minutes a night and the hours in all, " +
        "writing nothing, and with '--go --until yyyy-MM-ddTHH:mmZ' on the operator's word replays them until that instant, yielding the model to any other local writer, " +
        "'split-causes' counts by cause every step and entry the split rule sets aside over the long history and the store's year, and with '--list' prints each, writing nothing, " +
        "'long-history-lists --index <GSPC|MID|SML>' prints what the long history's reader reads on the index against what it read before its marks were read span by span and renames joined, writing nothing, " +
        "'income-readings' counts for a stored night each reading built on operating income on each index, the members it reads and those it does not for want of the line, " +
        "with '--facts <folder>' what each fallback line would add read from the SEC's answers kept there, and with '--list' each member, writing nothing, " +
        "'fallback-facts --kept <folder>' fills the two fallback lines once for every member's filer, from the answers kept there or asked again of the SEC, " +
        "'paper-figures --session <yyyy-MM-dd>' prints every paper account's figures on each index as Paper trading draws them, or with '--index <code>' one, writing nothing, " +
        "'case-words' asks the local model for the case for and the case against of each case the newest monthly run stored that holds no words for its figures, as each local run slot does after its releases, " +
        "'trade-stories' asks the local model for the account in words of each finished trade no account was asked for yet, the newest sale first, as the local run's late slot does, stopping before a night starts, " +
        "or with '--check' prints each account already written that names another stock or gives another reason for the sale than its page, asking and writing nothing, " +
        "'order-news' prints every order that could buy that day, whose stock's news the read before a buy reads, asking nothing, with '--word' the morning's own read " +
        "between 8:30 and 9:25 am in New York, each order's answer written, one held buying nothing that day and one phone message naming them, '--now' the same by hand at any hour, whose answers stop nothing, " +
        "'--pin' a version of its question, and '--paper-trades' the trial of the question over every paper trade, a step a run: '--fetch --word' fetches their news and filings, '--draw' prints " +
        "those of the hundred trades drawn for marking, '--text <number> --ticker <TICKER>' one story whole, '--word' puts them to the local model and '--tally --marks <file>' " +
        "counts its reading against the marks, and '--answers-from <folder>' prints what the newest reading of the paper trades in the copy of the store that folder holds would add to this one, " +
        "asking nothing, with '--word' adding it, '--members' counts the stocks of the three indexes whose company reports are read for a buyout, asking nothing, with '--word' reading them all, " +
        "which each trading morning does by itself once it has been run, and '--hold <TICKER> --index <code> --strategy <family> --why <reason>' prints the order of that strategy's kept from buying today " +
        "on the operator's word once the morning's read has answered it and before the day's night has run, with '--word' adding it beside that answer, " +
        "'notebook-fill' writes to the notebook every idea the monthly runs, the searches over the long history and the tests of the buy and sell points tested and the operator's two waiting for their shapes, nothing twice, " +
        "'idea-test --line <line>' or '--file <path>' tests each grammar line given over the long history, every line of the run judged together from 2019, and writes each to the notebook, '--source' naming who wrote it, or with '--picks <file>' writes each pick it walked to the file, a line the notebook holds among them, and nothing to the store, " +
        "'book-test --line <line>' or '--file <path>' walks each book line given over every member of its index from 2005, every book of the run judged together in points a month, and writes each to the notebook, a passed book run each night on paper, or with '--measure' walks and times them and writes nothing, " +
        "'pullback-search --index GSPC', MID or SML, prints the pullbacks' search's lines, their count and the time measured on the live setting's line, and with '--word' walks them in two stages and writes each to the notebook, " +
        "'buy-range-widths' walks each setup whose live rule buys at the next open at the open and at each buy range's width over the long history and writes the widths table, or with '--index <code>' one index, and with '--picker' the AI stock picker's menu over every setup the price families flagged, or with '--every-member' over every member on every session the every-session table holds, registering nothing, " +
        "'shared-account --index <GSPC|MID|SML>' walks one account taking every order the index's running strategies would have placed over the long history, both ways of handing out short cash and in 200 orders drawn by chance, and writes its picks, its tables and its trades in a folder of its own under the data root, no store row, and with '--again' walks the accounts again from the picks its last run kept, " +
        "'idea-box --press <id>' reads the idea typed under that press of the Improvement loop page's box into one grammar line through the pinned local model under its lock, writing what it understood, " +
        "'recipe --add <line> --words <words>' enters a reading recipe, refusing a line outside the recipes' grammar and listing for the operator what it lacks, and 'recipe --run --index <code>' prints each recipe not yet run on the index and with '--word' works it over the every-session table, refusing one whose figures read a later session, " +
        "'partner --index <code>' prints the trained partner's rows on the index, a member each month of sessions of 2005 to 2014 to learn on and of 2015 to 2018 to check on, and with '--word' fits its trees and writes its tables, " +
        "'review --index <code> --night <yyyy-MM-dd>' prints the night's picks on the index and the members its random draw would take, and with '--word' writes what history expected of each, the past cases like it that closed before the night, and 'review --pending' does so for every night holding a listed pick and no review, " +
        "'picker-past-cases' prints each index's picker version it would make from the past cases, and with '--word' makes it on paper, " +
        "'picker-held-dropped' prints each index's picker version it would make from the running version with its account's stocks struck out, and with '--word' makes it on paper, " +
        "'picker-start --lesson <id>' or '--rule <id>' prints the picker's version it would make from a month's lessons or from one of its own rules that passed, and with '--word' starts it on paper, " +
        "'picker-lessons' asks the local model for each index's lessons from the picker's closed picks as the monthly run does, each written month waiting for the operator's yes and starting nothing, and with '--measure' asks constructed months once and writes nothing, " +
        "'long-fill' prints the holes inside each code's own prices on the three indices and what it would ask, and with '--word' asks Yahoo, then Tiingo for them and keeps a source's sessions only where its closes hold one ratio to the store's on each side, with '--again <codes>' those codes alone, their open holes asked once more, and with '--settle --unasked' the check's differences off their own prices listed and, with '--word', marked unreliable asking no source, " +
        "'order-changes --night <yyyy-MM-dd>' prints the night's order changes on the three indices, and with '--word' writes them and sends one phone message, as the work after the night does, or with '--word --quiet' writes a night's lists again and sends nothing, " +
        "'fill-check' prints the waiting orders and open trades the newest of the day's checks at 10 am, 3 pm and 4:30 pm in New York would read, and with '--word' reads them at once a page of symbols a request, reads the news again of each stock that reached its buy price and sends the phone messages, or where it starts before the day's first check reads the morning's news as 'order-news --word' does, " +
        "'fill-odds --index <code>' prints the live rules' past orders it would read, and with '--word' walks them and writes how often each band and days left filled, " +
        "'picks-proof' has the read surface prove the pages against the accounts and keeps its result as the newest night's row, a night it left no result for as not run, and sends one phone message where it did not pass, as the work after the night does once its order changes are written, with '--keep' keeping what the surface kept alone, " +
        "'account-audit' replays every account on the three indices from its first day and prints each breach of a sizing or gate rule from the day it began, as of the newest night or the one '--night <yyyy-MM-dd>' names, writing nothing, " +
        "'site-sweep' has the read surface sweep every page of the newest night and the twenty nights before it and keeps its result as a row of its own, one that left no result as not run, and sends one phone message where it was not clean, once no night, drain, monthly step, research run or run on the local model holds its lock, as the Sunday job does with '--nights', with '--main-pages' sweeping the main pages alone, as the work after the night does once its order changes are written, and with '--keep' keeping what the surface kept alone, " +
        "'off-peak' runs the off-peak run's steps one after another, each a process of its own and its lines kept with their times, and answers 3 where one is going already, " +
        "'verdict-sums' waits for the night, the AI stock picker, the picks proof, the site sweep, a fill check and the monthly run, whoever started them, reads the Treasury's 3-month bills a year a request and stores the S&P 500's pullback walked as one account over each half of its record and as its live account with each one's Sharpe ratio and worst fall beside its fund's, ending at once where another sums run waits or runs, with '--proof' writing the proof page under the data root and no row and '--treasury <folder>' reading the Treasury's yearly files captured there, " +
        "'month-winners' works the ten stocks that rose most in each month in each index and the one reason for each, each month from January 2027 that has ended and is not kept yet, and with '--past' the months before it that are not, '--again' working those again, '--index GSPC|MID|SML' one index, '--print' storing nothing; it waits for the night and the other runs as one started by hand does, whoever starts it, " +
        "'writers' names every writer running, each worker process and the night's lock, with the run log's newest rows, and answers 3 where any runs, which tools/merge refuses on, " +
        "'night-note --session <yyyy-MM-dd> --words <the line>' writes a line the operator asked for under a stored night, which the Run page draws beneath its headline, " +
        "'survivor-retire --id <survivor> --why <words>' retires a queued survivor on the operator's word, its picks kept and no night walking it again, refusing one not queued, " +
        "'survivor-start --id <survivor> --word' starts a queued survivor as a test of its strategy's rule on the operator's yes, refusing one not queued or whose strategy has no room, " +
        "'test-past' works the result on past prices of each idea that waits for a yes, beside its rule and the fund over the same runs, or of the one '--idea <survivor>' names, or of a running rule, '--rule <name>', with each '--move <setting>=<number>' given moved, and starts no test, " +
        "'stop-tests --list <file>' prints each test a list names and why it would stop, and with '--word' stops them together, " +
        "'tests-end' reads each strategy's test against its rule after the newest night and prints those that made their rule's own trades for three months or cannot finish enough trades within a year, and with '--word' stops them and sends one phone message, as the off-peak run does, " +
        "and 'outcomes-again --names <codes> --from <yyyy-MM-dd>' scores again the named stocks' outcomes decided on or " +
        "after a day, over the bars a ruled correction replaced. '--live' " +
        "fetches from the provider instead of from a capture, and '--session <yyyy-MM-dd>' runs the " +
        "night for a session the operator names rather than the one the clock falls on.");

    return 1;
}

// A candidate condition registered before anything scores it, and a retirement.
//
// A verb rather than a step, because a registration is a decision a person takes
// and never something a night arrives at: a register that filled itself would be
// the thing pre-registration exists to stop. Nothing evaluates a registered
// candidate at 8.3; the shadow column at 8.4 is what runs them. The verb's work is in
// `RegisterVerb`, so a test runs the verb a person runs rather than a copy of it.
// see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
static async Task<int> Register(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await RegisterVerb.RunAsync(
        args,
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// A ladder rule's window opened, closed or listed.
//
// A verb rather than a step, for the reason registration is one: a version is a
// decision a person takes, and a night that opened or closed its own windows
// would be changing what it measures while it measures it. The verb's work is
// in `VersionVerb`, so a test runs the verb a person runs rather than a copy of it.
// see: A ladder rule's version is measured beside that rule's live window, and both count against a bound of eighteen
static async Task<int> VersionWindows(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await VersionVerb.RunAsync(
        args,
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// A shape proposal rejected, or ruled settings opened as a filter version. A proposal's moves are
// approved on the Loop page and opened by the night, and the verb accepts none.
//
// A verb rather than a step, for the reason a registration is one: a filter that moved its own
// thresholds would be tuning itself toward whatever it last saw. The verb's work is in
// `ShapeCommand`, so a test runs the verb a person runs rather than a copy of it.
// see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record
static async Task<int> Shape(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await ShapeCommand.RunAsync(
        args,
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// The swing filter's results replayed for sessions before its first stored night, and removed, by hand and
// never from the night. The verb's work is in `FilterHistory`, so a test runs the verb a person runs.
// see: The swing filter's results are replayed for the sessions before its first stored night for the trigger's arrival alone, and removed once no night can read them
static async Task<int> FilterHistoryRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await FilterHistory.RunAsync(
        args,
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// History before the store's rolling year, pulled by hand and never from the night, and removed whole
// by the pull that wrote it. The verb's work is in `HistoryPull`, so a test runs the verb a person runs.
// see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull
static async Task<int> HistoryPullRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var source = args.Contains("--live") ? NightFeeds.LiveSource
        : Argument(args, "--fixture") is not null ? NightFeeds.FixtureSource
        : configuration[NightFeeds.SourceKey];
    var fixture = Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey];
    var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];

    return await EquityBrief.Worker.Bars.HistoryPull.RunAsync(
        args,
        () => NightFeeds.Resolve(source, fixture, address, configuration[ProviderCredentials.ApiKeyName]),
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error,
        () => FeedSource.Resolve<IMarketSeriesFeed>(
            source,
            fixture,
            RecordedMarketSeriesFeed.FromFolder,
            () => EodhdMarketSeriesFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a market pull"),
        () => FeedSource.Resolve<ICompanyFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("company")),
            () => EodhdFundamentalsFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a companies pull"),
        () => FeedSource.Resolve<ISplitHistoryFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("splits")),
            () => EodhdCorporateActionFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a splits pull"),
        () => FeedSource.Resolve<IFiledRevenueFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("revenue")),
            () => SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty)),
            "a revenue pull"),
        () => FeedSource.Resolve<IIndexComponentsFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("members")),
            () => EodhdIndexComponentsFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a members pull"),
        () => FeedSource.Resolve<IFundSnapshotFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("holdings")),
            () => SecEdgarFundSnapshotFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty)),
            "a holdings pull"),
        () => FeedSource.Resolve<ISymbolListFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("holdings")),
            () => EodhdSymbolListFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a holdings pull"),
        () => FeedSource.Resolve<IOpenFigiMappingFeed>(
            source,
            fixture,
            _ => throw new InvalidOperationException(NoCapture("holdings")),
            () => OpenFigiMappingFeed.Live(),
            "a holdings pull"));

    // The companies, splits, revenue, members and holdings pulls ask their sources alone: the fixture holds the answers
    // their readers were written against and no replay of a pull, so a pull over the fixture is refused rather than
    // answered with nothing.
    static string NoCapture(string what) =>
        $"The {what} pull asks the provider live and has no recorded answers to replay. Run it with '--live' or the source set to live.";
}

// A sector's proposed sites measured for its declined industries before any joins the industry list. The search
// is the live tool's; nothing is written to the store, and the report goes under the working folder's artifacts.
// see: A theme search adds its sector's sites, and a site joins the list only where a measurement found industry material on it
static async Task<int> MeasureSources(string[] args)
{
    var configuration = Configuration();
    var sector = Argument(args, "--sector");
    string[] sites = Argument(args, "--sites")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
    string[] industries = Argument(args, "--industries")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    if (sector is null || sites.Length == 0 || industries.Length == 0)
    {
        Console.Error.WriteLine("measure-sources: name the sector with '--sector', its proposed sites with '--sites a,b' and the declined industries with '--industries x,y'.");

        return 1;
    }

    ISearchFeed search;

    try
    {
        search = TavilySearchFeed.Live(configuration[TavilySearchFeed.ApiKeyName]);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("measure-sources: " + refusal.Message);

        return 1;
    }

    var (file, verdicts) = await SourceMeasurementRun.RunAsync(
        search,
        SystemClock.ForUnitedStatesSessions(),
        sector,
        sites,
        industries,
        Path.Combine(Directory.GetCurrentDirectory(), "artifacts"));

    foreach (var verdict in verdicts)
    {
        Console.WriteLine(FormattableString.Invariant(
            $"measure-sources: {verdict.Site} {(verdict.Joins ? "joins" : "stays out")}, {verdict.About} page(s) about a declined industry of {verdict.Admitted} admitted, {verdict.Stored} stored and {verdict.Results} returned"));
    }

    Console.WriteLine("measure-sources: " + search.Requests.ToString(CultureInfo.InvariantCulture) + " search(es), report " + file);

    return 0;
}

// The theme search's tool measured, as 21.19's ruling asks. The verb's work, both tools and the key read for each, is
// in `SearchMeasurementRun`; nothing is written to the store.
// see: Theme material comes from a search tool, and per-name material never does
static Task<int> MeasureSearch(string[] args)
{
    var configuration = Configuration();

    return SearchMeasurementRun.VerbAsync(args, key => configuration[key], SystemClock.ForUnitedStatesSessions());
}

// The quarters step run by hand, outside the night, the fourth carve-out's own asks taken when the
// operator says rather than waiting for the nights. The verb's work is in `QuarterFetcher`, so a test
// runs the verb a person runs.
// see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted
static async Task<int> QuartersRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await EquityBrief.Worker.Quarters.QuarterFetcher.RunAsync(
        args,
        () => NightFeeds.Resolve(
            args.Contains("--live") ? NightFeeds.LiveSource
                : Argument(args, "--fixture") is not null ? NightFeeds.FixtureSource
                : configuration[NightFeeds.SourceKey],
            Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey],
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName]),
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// The night's membership and backfill steps run by hand, on the session '--session' names or the clock's, for the
// remedy that loads the S&P 400's and 600's members and their years before their first night. A named session is
// refused by the night's own rule. The verb's work is in `MembersVerb`, so a test runs the verb a person runs.
// see: The S&P 400's and 600's members are read each night from their funds' own holdings files
static async Task<int> MembersRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    if (Argument(args, "--session") is { } named)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var session))
        {
            Console.Error.WriteLine($"members: '--session {named}' is not a date in yyyy-MM-dd.");

            return 1;
        }

        if (NightSession.Refusal(session, clock.SessionDateAt(clock.UtcNow), NightSession.NewestStored(store.DatabaseFile)) is { } refused)
        {
            Console.Error.WriteLine(refused);

            return 1;
        }

        clock = new ReplayClock(
            new DateTimeOffset(session.ToDateTime(new TimeOnly(21, 10)), TimeSpan.Zero),
            SessionZones.ResolveSessionZone(SessionZones.UnitedStates));
    }

    return await EquityBrief.Worker.Membership.MembersVerb.RunAsync(
        args,
        () => NightFeeds.Resolve(
            args.Contains("--live") ? NightFeeds.LiveSource
                : Argument(args, "--fixture") is not null ? NightFeeds.FixtureSource
                : configuration[NightFeeds.SourceKey],
            Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey],
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName]),
        clock,
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}

// The night's index families step by hand, over the newest session the store holds and under a run of its own: the S&P
// 400's and 600's provisional rules read by the sweep's own code into their tables as the night reads them, and then the
// short-term dip's step, which gives way to the lists they drew, asking the provider for nothing.
// see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own
// see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
static async Task<int> IndexFamiliesRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();
    var startedAt = clock.UtcNow;
    var runId = FormattableString.Invariant($"{IndexFamilies.ByHandPrefix}{startedAt:yyyyMMddTHHmmss.fffffffZ}");

    // The holdings the books sold on leaving the index, sold again at their stocks' closes and nothing else read.
    // see: A heavyweight leaving the index is sold at its last session's close as a member
    if (VerbArguments.Has(args, "--leavers"))
    {
        Console.Out.WriteLine("index-families: " + await new IndexFamilies(clock, store.DatabaseFile).SellLeaversAgainAsync(runId));

        return 0;
    }

    // The index rules standing when the run started, as a night reads them.
    var register = await new CandidateRegistrar(clock, store.DatabaseFile).RowsAsync();
    var outcome = await new IndexFamilies(clock, store.DatabaseFile).RunAsync(
        runId,
        default,
        register,
        startedAt,
        (index, token) => new EquityBrief.Worker.Ledger.SetupLedger(clock, store.DatabaseFile).ReadingsTonightAsync(index, token));

    Console.Out.WriteLine(outcome.Session is { } session
        ? FormattableString.Invariant($"index-families: {session:yyyy-MM-dd} read under {runId}: {IndexFamilies.Detail(outcome.Nights)}")
        : "index-families: the store holds no bar, so nothing was read.");

    if (outcome.Session is not null && !StoppedStrategies.Is(EquityBrief.Core.Families.DipRule.Name))
    {
        var dips = await new EquityBrief.Worker.Dips.DipFamily(clock, store.DatabaseFile).RunAsync(runId);

        Console.Out.WriteLine("index-families: the short-term dip drawn again after them: " + EquityBrief.Worker.Dips.DipFamily.Detail(dips.Indices));
    }

    return 0;
}

// The sweep, by hand and never from the night: one process that reads the store, computes in chunks saved
// beside it, pauses for every night and writes its report. Each run writes to a folder of its own under the
// sweep's folder, named by the instant it started, and '--run <name>' goes on with a run started before. The
// verb's work is in `SweepRunner`, so a test runs the runner the verb runs.
// see: The sweep reads the live store read-only in short reads and writes nothing to it, pausing for every night
// A setup family's sweep, by hand: the family's rule replayed over the stored history across its grid, read-only,
// its report written into a run folder of its own. The work is in `FamilySweepRunner`.
// see: A setup family's sweep replays its own rule over the stored history and proposes the best edge among the settings meeting its floors, or brings the strongest where none does
static async Task<int> SweepFamilyRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.FamilySweepRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync(VerbArguments.Value(args, "--family") ?? string.Empty);
}

// A setup family's sweep on the S&P 400 or 600 alone, by hand: the index's members today, survivors only, at the
// provisional floors and profit gate, every edge after each trade's cost. The work is in `IndexSweepRunner`.
// see: Each index runs every family as rules of its own, ranked and benchmarked on that index's members alone
static async Task<int> SweepIndexRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.IndexSweepRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync(
            VerbArguments.Value(args, "--index") ?? string.Empty,
            VerbArguments.Value(args, "--family") ?? string.Empty,
            stopFloor: double.TryParse(VerbArguments.Value(args, "--stop-floor"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var floor) ? floor : 0,
            survivorsOnly: VerbArguments.Has(args, "--survivors"));
}

// The answer a sweep run states, recorded by hand after the run, which a card reads to say the family's sweep found no
// setting that passed the floors. The work is in `SweepAnswers`.
// see: No family on any index is set aside or hidden by a test result without the operator's word
static async Task<int> SweepAnswerRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var answers = new EquityBrief.Worker.Sweep.SweepAnswers(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        EquityBrief.Core.Sweep.SweepFolder.Resolve(configuration[EquityBrief.Core.Sweep.SweepFolder.Key], store.DataRoot),
        Console.Out);

    // From 22.11 '--newest <family> --index <index>' names the newest run stating an answer for that family on that index.
    return await answers.RecordAsync(
            VerbArguments.Value(args, "--run")
                ?? (VerbArguments.Value(args, "--newest") is { } family ? answers.NewestRun(family, VerbArguments.Value(args, "--index") ?? string.Empty) : null)
                ?? string.Empty,
            tester: VerbArguments.Value(args, "--tester"),
            ruled: EquityBrief.Worker.Sweep.SweepAnswers.RuledOf(VerbArguments.Value(args, "--ruled"), VerbArguments.Value(args, "--setting"), VerbArguments.Value(args, "--entry")));
}

// The record behind each pick's card, by hand: every rule a card names on each index replayed at its one setting over the
// pulled history, each trade after its cost. The work is in `RuleRecorder`.
// see: A rule's record is replayed at its one setting by the sweep's own code over the pulled history, after costs on every index
static async Task<int> RuleRecordRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var named = VerbArguments.Value(args, "--index");
    string[] indices = named is null ? [] : named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var recorder = new EquityBrief.Worker.Cards.RuleRecorder(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        Console.Out);

    return args.Contains(EquityBrief.Worker.Cards.RuleRecorder.OpenFloorFlag, StringComparer.Ordinal)
        ? await recorder.OpenFloorAsync(print: args.Contains("--print", StringComparer.Ordinal))
        : args.Contains("--nights", StringComparer.Ordinal)
            ? await recorder.NightsAsync(indices)
            : await recorder.RunAsync(indices, print: args.Contains("--print", StringComparer.Ordinal));
}

// The setup ledger's history, by hand: one index over a span of sessions, each setup the loose gates pass over the
// pulled bars merged with the store's, replayed to its end where the history reaches it, written a chunk at a time.
// The work is in `SetupLedger`.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
static async Task<int> LedgerBuildRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var index = VerbArguments.Value(args, "--index");
    var from = VerbArguments.Value(args, "--from");
    var through = VerbArguments.Value(args, "--through");

    // From the 24.19 closing plan the rows of the codes named written again from their prices as they stand, only with '--word'.
    // see: The rows of the codes a correction moved are written again code by code, as a full rebuild writes them for those codes
    if (VerbArguments.Value(args, "--codes") is { } named)
    {
        var codes = named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);

        if (index is null || codes.Count == 0)
        {
            Console.Error.WriteLine("ledger-build: give '--codes <code,code> --index <GSPC, MID or SML>', with '--word' to write.");

            return 1;
        }

        return await new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
            .CodesAgainAsync(store.DataRoot, index, codes, args.Contains("--word", StringComparer.Ordinal), Console.Out);
    }

    // Every member's readings on every session from 2005, written only with '--word'.
    // see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then
    if (args.Contains("--every-session", StringComparer.Ordinal))
    {
        var writtenAgain = args.Contains("--again", StringComparer.Ordinal);
        DateOnly? againFrom = from is not null && DateOnly.TryParseExact(from, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var againDay) ? againDay : null;

        if (index is null || (from is not null && (!writtenAgain || againFrom is null)) || through is not null)
        {
            Console.Error.WriteLine("ledger-build: give '--every-session --index <GSPC, MID or SML>', with '--word' to write, its span being every session from 2005, and with '--again' and '--from yyyy-MM-dd' to write it once more from that session.");

            return 1;
        }

        // The table is written only over spans that reach every current member's newest bar.
        // see: The long history's spans of the S&P 400 and 600 are the nights' own from the first night that read each index
        if (args.Contains("--word", StringComparer.Ordinal) && await EquityBrief.Worker.History.LongMembers.BehindAsync(store.DatabaseFile) is { Count: > 0 } behind)
        {
            foreach (var line in EquityBrief.Worker.History.LongMembers.BehindLines(behind))
            {
                Console.Error.WriteLine("ledger-build: " + line);
            }

            return 1;
        }

        return await new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
            .SessionReadingsAsync(store.DataRoot, index, args.Contains("--word", StringComparer.Ordinal), Console.Out, again: writtenAgain, againFrom: againFrom);
    }

    // From 23.6 the long ledger over 2005 to 2018, its span its own.
    // see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
    if (args.Contains("--long", StringComparer.Ordinal))
    {
        var longAgain = args.Contains("--again", StringComparer.Ordinal);
        DateOnly? longFrom = from is not null && DateOnly.TryParseExact(from, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var longDay) ? longDay : null;

        if (index is null || (from is not null && (!longAgain || longFrom is null)) || through is not null)
        {
            Console.Error.WriteLine("ledger-build: give '--long --index <GSPC, MID or SML>', the long ledger's span being 2005 to 2018, and with '--again' and '--from yyyy-MM-dd' to write it once more from that session whatever its pin.");

            return 1;
        }

        // From 23.10's second part `--again` writes the long ledger once more, resuming by the rows' pin, and from the 24.19
        // correction of 2026-11-25 with `--from` every session from it whatever its pin.
        // see: The long ledger is written once more at the second restart, each session replaced whole and resumed by its pin
        return await new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
            .LongBuildAsync(store.DataRoot, index, Console.Out, again: longAgain, againFrom: longFrom);
    }

    if (index is null || from is null || through is null
        || !DateOnly.TryParseExact(from, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var fromDay)
        || !DateOnly.TryParseExact(through, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var throughDay))
    {
        Console.Error.WriteLine("ledger-build: give '--index <GSPC, MID or SML> --from <yyyy-MM-dd> --through <yyyy-MM-dd>'.");

        return 1;
    }

    // From 24.9 a chunk's sessions are computed across the machine's cores, `--one-at-a-time` reading them one by one, as the
    // timed comparison does.
    // see: The ledger's builds compute a chunk's sessions across the machine's cores, every row the same as one at a time on each index
    return await new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile) { Cores = args.Contains("--one-at-a-time", StringComparer.Ordinal) ? 1 : Environment.ProcessorCount }
        .BuildAsync(store.DataRoot, index, fromDay, throughDay, Console.Out, again: args.Contains("--again", StringComparer.Ordinal));
}

// The ledger's point-in-time check by hand, over one index's history setups, reading the store and writing its run log
// row alone.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
static async Task<int> LedgerCheckRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("ledger-check: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    var ledger = new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile);

    return args.Contains("--every-session", StringComparer.Ordinal) ? await ledger.SessionCheckAsync(index, Console.Out, overLedgerMembers: args.Contains("--ledger-members", StringComparer.Ordinal))
        : args.Contains("--long", StringComparer.Ordinal) ? await ledger.LongCheckAsync(index, Console.Out)
        : await ledger.CheckAsync(index, Console.Out);
}

// The fill step by hand, over every stored trade, writing the fills, what the accounts did where the news held them, and a run
// log row for each; the remedy runs it with '--again', or with '--trade' and one trade named as source|index|owner|ticker|night,
// which prices that trade again and no other, printing its row before and after, a name no stored trade holds refused.
// see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
static async Task<int> FillRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var runId = FormattableString.Invariant($"{EquityBrief.Worker.Fills.TradeFiller.Stage}-{clock.UtcNow:yyyyMMddTHHmmssZ}");
    (string Source, string Index, string Owner, string Ticker, DateOnly Session)? named = null;

    if (VerbArguments.Has(args, "--trade"))
    {
        var parts = VerbArguments.Value(args, "--trade")?.Split('|') ?? [];

        if (parts.Length != 5 || parts.Take(4).Any(string.IsNullOrWhiteSpace)
            || !DateOnly.TryParseExact(parts[4], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
        {
            Console.Error.WriteLine("fill: '--trade' takes source|index|owner|ticker|yyyy-MM-dd");
            return 1;
        }

        named = (parts[0], parts[1], parts[2], parts[3], night);

        if (!await EquityBrief.Worker.Fills.TradeFiller.HoldsAsync(store.DatabaseFile, named.Value))
        {
            Console.Error.WriteLine($"fill: no stored trade is {parts[3]} of {parts[4]} under '{parts[2]}' in {parts[0]} on {parts[1]}; nothing was written");
            return 1;
        }

        Console.WriteLine($"fill: {parts[3]} of {parts[4]} under '{parts[2]}', before: {await EquityBrief.Worker.Fills.TradeFiller.RowAsync(store.DatabaseFile, named.Value)}");
    }

    var outcome = await new EquityBrief.Worker.Fills.TradeFiller(clock, store.DatabaseFile).RunAsync(
        runId, args.Contains("--again", StringComparer.Ordinal), named is { } one ? new HashSet<(string, string, string, string, DateOnly)> { one } : null);

    foreach (var source in outcome.Sources)
    {
        Console.WriteLine(FormattableString.Invariant($"fill: {source.Source}: {source.Filled} priced at the next open, {source.NoNextSession} with no next session, {source.NoOpen} with no open on it, {source.NoRisk} with no risk at its close, {source.Waiting} waiting, {source.Standing} standing"));
    }

    Console.WriteLine("fill: " + EquityBrief.Worker.Fills.TradeFiller.Detail(outcome));

    if (named is { } priced)
    {
        Console.WriteLine($"fill: {priced.Ticker} of {priced.Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} under '{priced.Owner}', after: {await EquityBrief.Worker.Fills.TradeFiller.RowAsync(store.DatabaseFile, priced)}");
    }

    // The accounts' own step after it, as the night runs it, every order worked again where the trades were priced again.
    var accounts = await new EquityBrief.Worker.Fills.AccountFiller(clock, store.DatabaseFile).RunAsync(runId, again: args.Contains("--again", StringComparer.Ordinal) || named is not null);

    Console.WriteLine("fill: the accounts: " + accounts.Detail);

    return 0;
}

// The setup ledger's night step by hand over the newest night the store holds, as the night runs it after the families:
// that night's setups and every member's readings written again on each index, a night run again replacing its own
// rows, and the windows closed, its run log row carrying its time; refused while a night holds the store.
// see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
static async Task<int> LedgerNightRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();

    if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"ledger-night: the night holds the store ({holder}); run it once the night has finished.");

        return 2;
    }

    var watch = System.Diagnostics.Stopwatch.StartNew();
    var outcome = await new EquityBrief.Worker.Ledger.SetupLedger(clock, store.DatabaseFile)
        .NightAsync(FormattableString.Invariant($"ledger-night-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    Console.WriteLine(FormattableString.Invariant($"ledger-night: {(outcome.Session is { } night ? night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : "no night")}, {EquityBrief.Worker.Ledger.SetupLedger.Detail(outcome.Indices)}, in {watch.Elapsed.TotalSeconds:0} s"));

    return outcome.Indices.Any(index => index.Fault is not null) ? 1 : 0;
}

// The fundamentals scorecard's step by hand over the newest night the store holds, every member of the three indices
// holding a bar on it scored as the night's own step scores it; refused while a night holds the store, and no request
// and no model call.
// see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
static async Task<int> ScoresRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();

    if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"scores: the night holds the store ({holder}); run it once the night has finished.");

        return 2;
    }

    var watch = System.Diagnostics.Stopwatch.StartNew();
    var outcome = await new EquityBrief.Worker.Fundamentals.FundamentalScorer(clock, store.DatabaseFile).RunAsync(
        EquityBrief.Worker.Indices.IndexFamilies.LargeIndex,
        FormattableString.Invariant($"scores-{clock.UtcNow:yyyyMMddTHHmmssZ}"),
        default,
        [.. EquityBrief.Worker.Indices.IndexFamilies.Indices.Where(index => index != EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)]);

    Console.WriteLine(FormattableString.Invariant($"scores: {outcome.Night:yyyy-MM-dd}, {outcome.Members} member(s) read, {outcome.Scored} scored, {outcome.Worded} given a word, in {watch.Elapsed.TotalSeconds:0} s"));

    return 0;
}

// The ledger's next-open check by hand, over one index's settled setups, reading the store and writing nothing.
// see: An entry is admitted only inside the plan's own range, and a plan with no entry zone takes its whole range as its zone
static async Task<int> LedgerNextOpenRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("ledger-next-open: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    return await new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile).NextOpenAsync(index, Console.Out);
}

// 21.3's exits check by hand, over one index's settled swing setups, reading the store and writing its page alone.
// see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
static async Task<int> LedgerExitsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("ledger-exits: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    var ledger = new EquityBrief.Worker.Ledger.SetupLedger(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile);

    // From 21.18 the target as a standing sell order beside the sale as now, printed and nothing written.
    return args.Contains(EquityBrief.Worker.Ledger.SetupLedger.StandingFlag, StringComparer.Ordinal)
        ? await ledger.StandingAsync(index, Console.Out)
        : await ledger.ExitsAsync(index, Console.Out);
}

// 21.3's score bucket audit by hand, over one index's settled swing setups and the stored models, reading the store and
// writing its page alone.
// see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
static async Task<int> ScoreAuditRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("ledger-score-audit: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.ScoreAudit(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out).RunAsync(index);
}

// 21.14's read-only check of the surprises the drift reads, by hand: every drift row a night stored a surprise on against
// the calendar's figure today, and the pulled surprises the history reads, printed and written nowhere.
// see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
static async Task<int> DriftSurprisesRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Families.DriftSurprises(store.DatabaseFile, Console.Out).RunAsync();
}

// 21.3's open floor through the walk-forward tester by hand, on one index, the drift's rules walked as the per-rule
// test walks them and the open floor judged against the live or provisional rule, registering nothing and writing its
// page alone.
// see: A read-only check changes no rule, and an exit's pricing changes only by a fill step on the operator's word
static async Task<int> LoopOpenFloorRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-open-floor: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.WalkForwardTester(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out).OpenFloorAsync(index);
}

// The entry check's read-only measurement by hand on an index, on a page under the loop folder.
// see: The entry check's measurement is read-only over the stored years and registers nothing
static async Task<int> LoopEntryCheckRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-entry-check: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.WalkForwardTester(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out).EntryCheckAsync(index);
}

// The walk-forward tester by hand on the S&P 400 or 600, Part 0's procedures run inside every fold, reading the pulled
// history and writing its own three tables.
// see: A change is adopted only on test years the proposal never saw, and a search is judged as a procedure run year by year
static async Task<int> LoopTestRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-test: give '--index <MID or SML>', with '--month <yyyy-MM>' to name the month the run is for.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.WalkForwardTester(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(index, VerbArguments.Value(args, "--month"), print: args.Contains("--print", StringComparer.Ordinal));
}

// The monthly per-rule test by hand on one index, every family rule standing on it walked at its own settings over the
// test years and judged, writing its own two tables.
// see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark
static async Task<int> LoopRulesRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-rules: give '--index <GSPC, MID or SML>', with '--month <yyyy-MM>' to name the month the run is for.");

        return 1;
    }

    // From 23.7 '--long' walks the rules over the long history, each family from its own first test year.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    return await new EquityBrief.Worker.Loop.WalkForwardTester(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .RulesAsync(index, VerbArguments.Value(args, "--month"), print: args.Contains("--print", StringComparer.Ordinal), longRun: args.Contains("--long", StringComparer.Ordinal), books: args.Contains("--books", StringComparer.Ordinal));
}

// The one verdict across the three indices by hand for a month, each index's newest per-rule test of the month summed,
// writing its own table.
// see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
static async Task<int> LoopPooledRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();
    var month = VerbArguments.Value(args, "--month") ?? clock.SessionDateAt(clock.UtcNow).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
    {
        Console.Error.WriteLine($"loop-pooled: '--month' takes a month as yyyy-MM, not '{month}'");

        return 1;
    }

    var (held, words) = await new EquityBrief.Worker.Loop.PooledTest(clock, store.DatabaseFile, store.DataRoot, Console.Out)
        .RunAsync(month, print: args.Contains("--print", StringComparer.Ordinal), history: args.Contains("--long", StringComparer.Ordinal) ? EquityBrief.Core.Loop.LongTest.Long : EquityBrief.Core.Loop.LongTest.Standing);

    Console.WriteLine($"loop-pooled: {words}");

    return held ? 0 : 2;
}

// The monthly run's last step by hand for a month, its second part where its first reached the cap: the long test on each
// index the month's runs do not hold one for, then the verdict across the three over the long history.
// see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
static async Task<int> LoopLongRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();
    var month = VerbArguments.Value(args, "--month") ?? clock.SessionDateAt(clock.UtcNow).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
    {
        Console.Error.WriteLine($"loop-long: '--month' takes a month as yyyy-MM, not '{month}'");

        return 1;
    }

    var (held, words) = await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).LongMonthAsync(month);

    Console.WriteLine($"loop-long: {words}");

    return held ? 0 : 2;
}

// Which readings go with winners by hand on one index, every family's settled setups read from the ledger and every
// reading's row worked over them, writing its own table.
// see: Which readings go with winners is worked by the monthly run and stored, and the words move no rule
static async Task<int> LoopLinksRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-links: give '--index <GSPC, MID or SML>', with '--month <yyyy-MM>' to name the month the run is for.");

        return 1;
    }

    return await new EquityBrief.Worker.Loop.WalkForwardTester(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, Console.Out)
        .LinksAsync(index, VerbArguments.Value(args, "--month"), print: args.Contains("--print", StringComparer.Ordinal));
}

// The apply step by hand, as the night runs it before the S&P 400's and 600's families: every change the operator
// approved on the Loop page that no apply has answered, applied or refused with why, under the configured adopt setting.
// see: An approved change is applied by the night's own build on the index it was approved on alone
static async Task<int> LoopApplyRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var outcome = await new EquityBrief.Worker.Loop.LoopApply(clock, store.DatabaseFile, configuration[EquityBrief.Core.Loop.LoopDecisions.AdoptSetting])
        .RunAsync(FormattableString.Invariant($"{EquityBrief.Worker.Loop.LoopApply.Verb}-by-hand-{clock.UtcNow:yyyyMMddTHHmmssZ}"));

    foreach (var one in outcome.Applications)
    {
        Console.Out.WriteLine($"{EquityBrief.Worker.Loop.LoopApply.Verb}: {one.Index} {one.Family}, {one.Proposal}, {(one.Applied ? "applied" : "refused")}: {one.Words}");
    }

    Console.Out.WriteLine(FormattableString.Invariant($"{EquityBrief.Worker.Loop.LoopApply.Verb}: {outcome.Applied} applied and {outcome.Refused} refused"));

    return 0;
}

// The monthly run, by hand or from tools/monthly on the first Saturday of the month: the SEC's facts asked whole, the
// indices' history written again beside the standing one, each index's point-in-time check, which readings go with
// winners on each index, the idea generator on each index, each index's tester run and per-rule test, and the month's
// report, a step at a time, going on from the first step no try of the month held. The history's, the readings', the
// generator's and the testers' steps take the drain's lock themselves as they write.
// see: The monthly run refreshes the SEC's facts and writes each index's history again before its point-in-time check, and puts at most one proposal a family an index to the operator
static async Task<int> LoopMonthRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var month = VerbArguments.Value(args, "--month") ?? EquityBrief.Worker.Loop.MonthlyRun.MonthOf(clock);

    // Every line the run and its steps print, stamped and kept in the month's own log as well as on the console.
    // see: The monthly run writes its own stamped log and says every ten minutes that a step still runs
    var log = new EquityBrief.Worker.Loop.MonthlyLog(clock, Console.Out, EquityBrief.Worker.Loop.MonthlyLog.PathOf(store.DataRoot, month));

    Console.SetOut(log);
    Console.SetError(log);

    var contact = configuration[ArchiveAgent.ContactName];
    EquityBrief.Worker.Loop.MonthlyRun? run = null;
    var steps = new List<EquityBrief.Worker.Loop.MonthlyStep>();

    steps.Add(new("facts", async (runId, cancellation) =>
    {
        if (string.IsNullOrWhiteSpace(contact))
        {
            return (false, $"no archive contact: set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none");
        }

        // The SEC's ticker file first, so a member whose ticker changed is matched to its filer at its next quarters fetch.
        var archive = SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact));
        var tickers = await new EquityBrief.Worker.Ledger.SecTickers(clock, store.DatabaseFile).ReadAsync(archive, Console.Out, runId, cancellation);

        if (tickers.Refusal is { } refused)
        {
            return (false, refused);
        }

        // Then each member whose newest company row carries no filer or another than the file names is asked its quarters
        // again, so the fetch takes the file's filer, at most the run's cap and stated before the first request.
        // see: The monthly run asks the quarters of each member whose filer is none or not the SEC's own and the dividends of each member none were kept for, each ask stated before the first
        NightFeeds feeds;

        try
        {
            feeds = NightFeeds.Resolve(
                configuration[NightFeeds.SourceKey],
                configuration[NightFeeds.FixtureKey],
                configuration[EodhdBulkPriceFeed.BaseAddressKey],
                configuration[ProviderCredentials.ApiKeyName]);
        }
        catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException)
        {
            return (false, "the provider's feeds: " + refusal.Message);
        }

        var filers = await new EquityBrief.Worker.Quarters.QuarterFetcher(feeds.Fundamentals, feeds.Historical, () => feeds.WeightedCalls, clock, store.DatabaseFile)
            .RunAsync(
                EquityBrief.Worker.Indices.IndexFamilies.LargeIndex,
                runId,
                cancellation,
                wider: [.. EquityBrief.Worker.Loop.MonthlyRun.Indices.Where(index => index != EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)],
                most: EquityBrief.Worker.Quarters.QuarterFetcher.MonthlyFilerAsks,
                stating: line => Console.Out.WriteLine("quarters: " + line),
                filers: true);

        var refresher = new EquityBrief.Worker.Ledger.FilingsRefresher(archive, clock, store.DatabaseFile);
        var whole = await refresher.WholeAsync(runId, Console.Out, cancellation);

        if (whole.Refusal is not null)
        {
            return (false, "the archive refused: " + whole.Refusal);
        }

        // And each member's report filed since the first of the month before the run's that the store holds no fact of,
        // read from its own instance under the member's own line, a report filed with other registrants among them.
        // see: A report the archive's facts answer carries no figure of is read from the report's own XBRL instance
        var since = DateOnly.ParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture).AddMonths(-1);
        var read = await refresher.InstancesAsync(
            since,
            EquityBrief.Worker.Indices.IndexFamilies.LargeIndex,
            [.. EquityBrief.Worker.Loop.MonthlyRun.Indices.Where(index => index != EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)],
            runId,
            Console.Out,
            cancellation);

        var words = FormattableString.Invariant($"{filers.Asked.Count} member(s) asked their filer again, {whole.FactsAsked} filer(s) asked and {whole.Facts} fact(s) stored, {read.Instances} report(s) read from their own instance since {since:yyyy-MM-dd}, in {whole.Seconds + read.Seconds:0} s");

        return read.Refusal is null ? (true, words) : (false, words + "; the archive refused: " + read.Refusal);
    }));

    // The dividends of each member the indices hold that no run has kept one for, asked from the history run's first date.
    // see: The monthly run asks the quarters of each member whose filer is none or not the SEC's own and the dividends of each member none were kept for, each ask stated before the first
    steps.Add(new("dividends", async (runId, cancellation) =>
    {
        var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
        IDividendHistoryFeed feed;

        try
        {
            feed = FeedSource.Resolve<IDividendHistoryFeed>(
                configuration[NightFeeds.SourceKey],
                configuration[NightFeeds.FixtureKey],
                RecordedDividendHistoryFeed.FromFolder,
                () => EodhdCorporateActionFeed.Live(
                    string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                    new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
                "the monthly run's dividends step");
        }
        catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException)
        {
            return (false, "the provider's feed: " + refusal.Message);
        }

        try
        {
            var kept = await new EquityBrief.Worker.Dividends.DividendKeeper(clock, store.DatabaseFile)
                .UnkeptAsync(feed, EquityBrief.Worker.Loop.MonthlyRun.Indices, runId, line => Console.Out.WriteLine("dividends: " + line), cancellation);

            return (true, EquityBrief.Worker.Dividends.DividendKeeper.HistoryDetail(kept));
        }
        catch (ArgumentException refusal)
        {
            return (false, refusal.Message);
        }
    }));

    steps.Add(new(
        "history",
        (_, cancellation) => new EquityBrief.Worker.Ledger.SetupLedger(clock, store.DatabaseFile).RebuildAsync(store.DataRoot, EquityBrief.Worker.Loop.MonthlyRun.Indices, Console.Out, cancellation: cancellation),
        TakesTheLock: true));

    foreach (var index in EquityBrief.Worker.Loop.MonthlyRun.Indices)
    {
        steps.Add(new("check-" + index, async (_, cancellation) =>
            await new EquityBrief.Worker.Ledger.SetupLedger(clock, store.DatabaseFile).CheckAsync(index, Console.Out, cancellation: cancellation) == 0
                ? (true, "the point-in-time check named no difference")
                : (false, "the point-in-time check named a difference, so the tester does not read the ledger this month")));
    }

    foreach (var index in EquityBrief.Worker.Loop.MonthlyRun.Indices)
    {
        steps.Add(new(
            "links-" + index,
            async (_, cancellation) =>
                await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).LinksAsync(index, month, cancellation) == 0
                    ? (true, $"which readings go with winners was worked for {month}")
                    : (false, "which readings go with winners was not worked"),
            TakesTheLock: true));
    }

    // The idea generator on each index before its tester runs. A runtime not running, a model not held or a pin that
    // does not match is the step's words and stops no step, the tester then reading the answers stored before.
    // see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold
    foreach (var index in EquityBrief.Worker.Loop.MonthlyRun.Indices)
    {
        steps.Add(new(
            "ideas-" + index,
            async (_, cancellation) =>
            {
                var asks = await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).IdeaAsksAsync(index, cancellation);

                if (asks is null)
                {
                    return (false, "the tester's read of the index did not finish, so no prompt was put");
                }

                LocalModelSettings settings;

                try
                {
                    settings = LocalLane.Settings(configuration);
                }
                catch (InvalidOperationException refused)
                {
                    return (true, "no prompt was put, the tester reading the answers stored before: " + refused.Message);
                }

                var outcome = await new IdeaGenerator(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot)
                    .RunAsync(index, asks, Console.Out, cancellation);

                return (true, IdeaGenerator.Words(outcome, asks.Count));
            },
            TakesTheLock: true,
            AsksTheModel: true));
    }

    foreach (var index in EquityBrief.Worker.Loop.MonthlyRun.Indices)
    {
        steps.Add(new(
            "test-" + index,
            async (_, cancellation) =>
                await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).RunAsync(index, month, cancellation) == 0
                    ? (true, $"the tester ran for {month}")
                    : (false, "the tester did not finish its run"),
            TakesTheLock: true));
    }

    foreach (var index in EquityBrief.Worker.Loop.MonthlyRun.Indices)
    {
        steps.Add(new(
            "rules-" + index,
            async (_, cancellation) =>
                await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).RulesAsync(index, month, cancellation) == 0
                    ? (true, $"the per-rule test ran for {month}")
                    : (false, "the per-rule test did not finish its run"),
            TakesTheLock: true));
    }

    // From 23.2 the one verdict across the three indices, after each index's own.
    // see: One verdict across the three indices stands beside each index's own, and an approval still changes one index's rule
    steps.Add(new(
        EquityBrief.Worker.Loop.MonthlyRun.Pooled,
        (_, cancellation) => new EquityBrief.Worker.Loop.PooledTest(clock, store.DatabaseFile, store.DataRoot, Console.Out).RunAsync(month, cancellation: cancellation),
        TakesTheLock: true));

    // The AI stock picker's lessons for each index under the local model's lock and pin, each written month making the index's
    // version from them on paper; a step the model cannot be asked in is reported and the run goes on.
    // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
    steps.Add(new(
        EquityBrief.Worker.Judge.PickerLessonDesk.Stage,
        async (_, cancellation) =>
        {
            LocalModelSettings settings;

            try
            {
                settings = LocalLane.Settings(configuration);
            }
            catch (InvalidOperationException refused)
            {
                return (true, "no lesson was asked: " + refused.Message);
            }

            var outcome = await new EquityBrief.Worker.Judge.PickerLessonDesk(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot).RunAsync(Console.Out, cancellation);

            return (true, FormattableString.Invariant($"the picker's lessons: {outcome.Outcome}"));
        },
        TakesTheLock: true,
        AsksTheModel: true));

    steps.Add(new("report", (_, cancellation) => run!.ReportAsync(month, cancellation)));

    // Each case standing on each index stored with its figures, the long history's read as the newest long test stored them,
    // before the long test so that test stays last.
    // see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
    steps.Add(new(
        EquityBrief.Worker.Loop.PromotionCaseStore.Step,
        (runId, cancellation) => new EquityBrief.Worker.Loop.PromotionCaseStore(clock, store.DatabaseFile, store.DataRoot).StoreAsync(month, runId, Console.Out, cancellation)));

    // From 23.7 the long test, last, so a failure holds nothing the report needs.
    // see: The monthly run's last step judges every registered rule over the long history from each family's own first test year, capped at three hours
    steps.Add(new(
        EquityBrief.Worker.Loop.WalkForwardTester.LongStep,
        (_, cancellation) => new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).LongMonthAsync(month, cancellation),
        TakesTheLock: true));

    run = new EquityBrief.Worker.Loop.MonthlyRun(clock, store.DatabaseFile, store.DataRoot, Console.Out, steps);

    return (await run.RunAsync(month)).Stopped is null ? 0 : 1;
}

// The idea generator by hand on one index: the prompts the tester's own read makes put to the local model, each one its
// pin has answered already asked nothing again, and each answer stored for the tester's next run.
// see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold
static async Task<int> LoopIdeasRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("loop-ideas: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("loop-ideas: " + refused.Message);

        return 1;
    }

    var asks = await new EquityBrief.Worker.Loop.WalkForwardTester(clock, store.DatabaseFile, store.DataRoot, Console.Out).IdeaAsksAsync(index);

    if (asks is null)
    {
        return 1;
    }

    var outcome = await new IdeaGenerator(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot)
        .RunAsync(index, asks, Console.Out);

    return outcome.Outcome is LocalRun.Finished or LocalRun.NothingToRead ? 0 : 1;
}

// The fundamentals-first family's search by hand on one index, its 27 settings registered before it ran, printed and
// nothing written.
// see: The fundamentals-first family buys an improving business in an uptrend at the pullback's buy point
static async Task<int> SweepFundamentalsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (VerbArguments.Value(args, "--index") is not { } index)
    {
        Console.Error.WriteLine("sweep-fundamentals: give '--index <GSPC, MID or SML>'.");

        return 1;
    }

    return await EquityBrief.Worker.Loop.FundamentalsSearch.RunAsync(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot, index, Console.Out);
}

// The filings refresh by hand: the night's step over the three indices' members, or with '--whole' every filer the
// store knows asked once, over the archive through the configured contact. A run without a contact is refused before
// any request, as the archive refuses a request that names none.
// see: The night refreshes the facts and the insiders' trades of the members that filed since its last read of the archive's daily index, after the close under its own limit
static async Task<int> FilingsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var contact = configuration[ArchiveAgent.ContactName];

    if (string.IsNullOrWhiteSpace(contact))
    {
        Console.Error.WriteLine($"filings: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

        return 1;
    }

    var clock = SystemClock.ForUnitedStatesSessions();
    var refresher = new EquityBrief.Worker.Ledger.FilingsRefresher(SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)), clock, store.DatabaseFile);
    var runId = FormattableString.Invariant($"filings-by-hand-{clock.UtcNow:yyyyMMddTHHmmss.fffffffZ}");

    // Each company that re-filed under a new number carries its predecessor's stored facts; asks the archive for nothing,
    // and refused while a night holds the store.
    // see: A company that re-filed under a new SEC number carries its predecessor's facts up to the day its new filer's first report starts
    if (args.Contains("--join-predecessors", StringComparer.Ordinal))
    {
        if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holding)
        {
            Console.Error.WriteLine($"filings: the night holds the store ({holding}); run it once the night has finished.");

            return 2;
        }

        var joins = await refresher.JoinPredecessorsAsync(runId);

        foreach (var said in joins.Said)
        {
            Console.WriteLine("filings: " + said);
        }

        return joins.Joined.Any(one => one.Refused is not null) ? 1 : 0;
    }

    if (args.Contains("--whole", StringComparer.Ordinal))
    {
        var whole = await refresher.WholeAsync(runId, Console.Out);

        Console.WriteLine(FormattableString.Invariant($"filings: {whole.FactsAsked} filer(s) asked, {whole.Facts} fact(s) stored in {whole.Seconds:0} s")
            + (whole.Refusal is null ? string.Empty : "; stopped on the archive's refusal: " + whole.Refusal));

        return whole.Refusal is null ? 0 : 1;
    }

    // Each member's report filed since a day that the store holds no fact of, read from its own XBRL instance; refused
    // while a night holds the store.
    // see: A report the archive's facts answer carries no figure of is read from the report's own XBRL instance
    if (args.Contains("--instances", StringComparer.Ordinal))
    {
        if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
        {
            Console.Error.WriteLine($"filings: the night holds the store ({holder}); run it once the night has finished.");

            return 2;
        }

        if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--from") ?? string.Empty, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from))
        {
            Console.Error.WriteLine("filings: name the first day with '--from <yyyy-MM-dd>'.");

            return 2;
        }

        var read = await refresher.InstancesAsync(
            from,
            EquityBrief.Worker.Indices.IndexFamilies.LargeIndex,
            [.. EquityBrief.Worker.Indices.IndexFamilies.Indices.Where(index => index != EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)],
            runId,
            Console.Out);

        Console.WriteLine(FormattableString.Invariant($"filings: {read.Instances} report(s) read from their own instance, {read.Facts} fact(s) stored, {read.Documents} document(s) asked, in {read.Seconds:0} s")
            + (read.Unread is { Count: > 0 } notRead ? FormattableString.Invariant($"; {notRead.Count} not read: ") + string.Join("; ", notRead.Take(5)) : string.Empty)
            + (read.Refusal is null ? string.Empty : "; stopped on the archive's refusal: " + read.Refusal));

        return read.Refusal is null ? 0 : 1;
    }

    var outcome = await refresher.NightAsync(
        EquityBrief.Worker.Indices.IndexFamilies.LargeIndex,
        runId,
        [.. EquityBrief.Worker.Indices.IndexFamilies.Indices.Where(index => index != EquityBrief.Worker.Indices.IndexFamilies.LargeIndex)]);

    Console.WriteLine("filings: " + EquityBrief.Worker.Ledger.FilingsRefresher.Detail(outcome));

    return outcome.Refusal is null ? 0 : 1;
}

// The SEC's own ticker file by hand, one request, kept under a run of its own for the quarters fetch to read each
// member's filer by; refused while a night holds the store.
// see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none
static async Task<int> SecTickersRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var contact = configuration[ArchiveAgent.ContactName];

    if (string.IsNullOrWhiteSpace(contact))
    {
        Console.Error.WriteLine($"sec-tickers: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

        return 1;
    }

    if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"sec-tickers: the night holds the store ({holder}); run it once the night has finished.");

        return 2;
    }

    var outcome = await new EquityBrief.Worker.Ledger.SecTickers(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
        .ReadAsync(SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)), Console.Out);

    return outcome.Refusal is null ? 0 : 1;
}

// The insiders' history by hand: each quarter of the SEC's insider data sets the listing page links, from 2018q1 or the
// quarter '--from' names through the newest posted or the one '--through' names, that no earlier read recorded, one
// request a quarter and one for the page, each quarter's Forms 4 and 4/A of every company the store knows stored and the
// quarter recorded; refused while a night holds the store.
// see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
static async Task<int> InsidersHistoryRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var contact = configuration[ArchiveAgent.ContactName];

    if (string.IsNullOrWhiteSpace(contact))
    {
        Console.Error.WriteLine($"insiders-history: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

        return 1;
    }

    if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"insiders-history: the night holds the store ({holder}); run it once the night has finished.");

        return 2;
    }

    var clock = SystemClock.ForUnitedStatesSessions();
    var outcome = await new EquityBrief.Worker.Insiders.InsiderTrades(clock, store.DatabaseFile).HistoryAsync(
        SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)),
        VerbArguments.Value(args, "--from"),
        VerbArguments.Value(args, "--through"),
        FormattableString.Invariant($"insiders-history-{clock.UtcNow:yyyyMMddTHHmmssZ}"),
        Console.Out,
        again: args.Contains("--again"));

    return outcome.Refusal is null ? 0 : 1;
}

// The insiders' nightly reader by hand over the weekdays from '--from' through '--through', the newest day the filings
// refresh has read where none is named, each day's members' Form 4 and 4/A filings asked and stored and the day recorded,
// at the archive's pace and under no limit; with '--compare', each filing the store holds already read again and set
// against its stored rows, writing nothing; refused while a night holds the store.
// see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
static async Task<int> InsidersRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var contact = configuration[ArchiveAgent.ContactName];

    if (string.IsNullOrWhiteSpace(contact))
    {
        Console.Error.WriteLine($"insiders: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

        return 1;
    }

    if (EquityBrief.Core.Configuration.NightLock.Holder(store.DataRoot) is { } holder)
    {
        Console.Error.WriteLine($"insiders: the night holds the store ({holder}); run it once the night has finished.");

        return 2;
    }

    if (!DateOnly.TryParseExact(VerbArguments.Value(args, "--from") ?? string.Empty, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from))
    {
        Console.Error.WriteLine("insiders: name the first day with '--from <yyyy-MM-dd>'.");

        return 2;
    }

    DateOnly through;

    if (VerbArguments.Value(args, "--through") is { } named)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out through))
        {
            Console.Error.WriteLine($"insiders: '--through' takes a day as yyyy-MM-dd, not '{named}'.");

            return 2;
        }
    }
    else if (await EquityBrief.Worker.Ledger.FilingsRefresher.NewestDayReadAsync(store.DatabaseFile) is { } newest)
    {
        through = newest;
    }
    else
    {
        Console.Error.WriteLine("insiders: the refresh has read no day of the archive's index, so name the last day with '--through <yyyy-MM-dd>'.");

        return 2;
    }

    var clock = SystemClock.ForUnitedStatesSessions();
    var outcome = await new EquityBrief.Worker.Insiders.InsiderTrades(clock, store.DatabaseFile).DaysAsync(
        SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)),
        from,
        through,
        args.Contains("--compare", StringComparer.Ordinal),
        FormattableString.Invariant($"insiders-by-hand-{clock.UtcNow:yyyyMMddTHHmmssZ}"),
        Console.Out);

    return outcome.Refusal is null ? 0 : 1;
}

// The ideas' run on a frozen family, by hand: each of the pullback's ideas that fits the family added to its rule
// as frozen alone, over the stored history, read-only, its report written into a run folder of its own. The work
// is in `FamilyIdeasRunner`.
// see: The frozen families are read with the pullback's ideas one at a time, and nothing they show is frozen or registered
static async Task<int> SweepFamilyIdeasRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.FamilyIdeasRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync(VerbArguments.Value(args, "--family") ?? string.Empty);
}

// The wider universe's first test, by hand: each swing family at its frozen settings on the S&P 1500, today's 400 and
// 600 members beside the S&P 500's history, against the 500 alone, read-only, its report written into a run folder of
// its own. The work is in `WiderUniverseRunner`.
// see: A wider universe is tested first on today's members, and widened only where a family's edge improves even so and holds on membership as it stood
static async Task<int> SweepWiderRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.WiderUniverseRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync();
}

// The context run, by hand: the drift's revenue growth and the pullback's RSI order, each added alone to its family as
// frozen over the stored history, read-only, its report written into a run folder of its own. The work is in
// `ContextIdeasRunner`.
// see: The context checks are read on the frozen families one at a time, and nothing they show is frozen or registered
static async Task<int> SweepContextRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.ContextIdeasRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync();
}

// The ideas' run, by hand: each new idea added to the base one at a time over the stored history, read-only, its
// report written into a run folder of its own. The work is in `SweepIdeasRunner`.
// see: A new idea is added to the base one at a time and kept only where it is better in six of eight years
static async Task<int> SweepIdeasRun()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    return await new EquityBrief.Worker.Sweep.SweepIdeasRunner(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        store.DataRoot,
        configuration[EquityBrief.Core.Sweep.SweepFolder.Key],
        Console.Out).RunAsync();
}

static async Task<int> SweepRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    var root = EquityBrief.Core.Sweep.SweepFolder.Resolve(configuration[EquityBrief.Core.Sweep.SweepFolder.Key], store.DataRoot);
    var run = VerbArguments.Value(args, "--run");

    if (run is not null && (!EquityBrief.Core.Sweep.SweepFolder.IsRunName(run) || !Directory.Exists(Path.Combine(root, run))))
    {
        Console.Error.WriteLine($"sweep: no run named '{run}' is under {root}; the runs are {string.Join(", ", EquityBrief.Core.Sweep.SweepFolder.Runs(root).DefaultIfEmpty("none"))}.");

        return 2;
    }

    var folder = Path.Combine(root, run ?? EquityBrief.Core.Sweep.SweepFolder.RunName(clock.UtcNow));

    Directory.CreateDirectory(folder);
    Console.Out.WriteLine("run " + Path.GetFileName(folder));

    return await new EquityBrief.Worker.Sweep.SweepRunner(
        clock,
        store.DataRoot,
        store.DatabaseFile,
        folder,
        Console.Out).RunAsync();
}

// One name's fundamentals, on demand and never from the night.
//
// A verb of its own rather than a step, because this endpoint is per name and the
// night's per-name request count is zero. What decides whether it fetches is the
// filing date passed to it, which is `--filed` here and the staleness judge's
// first question from 6.5.
// see: Everything expensive happens when a name is opened
static async Task<int> FundamentalsFetch(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var ticker = Argument(args, "--ticker");

    if (string.IsNullOrWhiteSpace(ticker))
    {
        Console.Error.WriteLine(
            "fundamentals: no '--ticker' given. This endpoint is per name and fetching the whole " +
            "index would spend 5,030 weighted calls on names nobody opened.");

        return 1;
    }

    DateOnly? filed = null;
    var named = Argument(args, "--filed");

    if (named is not null)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
        {
            Console.Error.WriteLine(
                $"fundamentals: '--filed {named}' is not a date in yyyy-MM-dd. A date read against the " +
                "machine's locale would be a different date here and a refusal on the runner.");

            return 1;
        }

        filed = on;
    }

    var wantsLive = args.Contains("--live");
    var wantsFixture = Argument(args, "--fixture") is not null;

    if (wantsLive && wantsFixture)
    {
        Console.Error.WriteLine(
            "fundamentals: '--live' and '--fixture' were both given. A fetch runs against one source, " +
            "and choosing between them here would be this command deciding what was meant.");

        return 1;
    }

    OnDemandFeeds feeds;

    try
    {
        var source = wantsLive ? FeedSource.Live
            : wantsFixture ? FeedSource.Fixture
            : configuration[FeedSource.SourceKey];
        var fixture = Argument(args, "--fixture") ?? configuration[FeedSource.FixtureKey];

        feeds = OnDemandFeeds.Resolve(
            source,
            fixture,
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName],
            configuration[ArchiveAgent.ContactName],
            configuration[TavilySearchFeed.ApiKeyName],
            LocalLane.For(configuration, source, fixture),
            ResearchLane.Settings(configuration));
    }
    catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException)
    {
        // On stderr and in the scheduler's own history rather than on the run log.
        // A refusal before the source is resolved has no store to write to, which
        // is what `RUNBOOK.md` says of the night's own pre-store refusal.
        Console.Error.WriteLine("fundamentals: " + refusal.Message);

        return 1;
    }

    var clock = SystemClock.ForUnitedStatesSessions();

    var outcome = await new FundamentalsFetcher(feeds.Fundamentals, clock, store.DatabaseFile, feeds.Archive)
        .RunAsync(
            ticker,
            filed,
            FormattableString.Invariant($"fundamentals-{clock.UtcNow:yyyyMMddTHHmmssZ}-{ticker}"));

    // The weighted figure is one provider's. The archive is free, so what it cost
    // is stated as the documents it fetched rather than folded into an allowance it
    // does not draw on.
    Console.WriteLine(
        FundamentalsFetcher.Detail(outcome)
        + FormattableString.Invariant($", {feeds.WeightedCalls} weighted call(s) of {ProviderWeights.DailyAllowance}")
        + ", and the archive is free");

    return 0;
}

// One name's research, on demand: its fundamentals where the store holds none, and then
// one pass.
//
// A verb of its own for the reason the fundamentals fetch has one: the night's per-name
// request count is zero and its model call count is zero, and a pass is both. The queue's
// drain runs this verb for each request it takes, and the operator can run it by hand for
// the same result.
// see: Everything expensive happens when a name is opened
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
static async Task<int> ResearchPass(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var ticker = Argument(args, "--ticker");

    if (string.IsNullOrWhiteSpace(ticker))
    {
        Console.Error.WriteLine(
            "research: no '--ticker' given. A pass is for one name, and a pass over every name would spend on " +
            "research nobody opened.");

        return 1;
    }

    var wantsLive = args.Contains("--live");
    var wantsFixture = Argument(args, "--fixture") is not null;

    if (wantsLive && wantsFixture)
    {
        Console.Error.WriteLine(
            "research: '--live' and '--fixture' were both given. A pass runs against one source, and choosing " +
            "between them here would be this command deciding what was meant.");

        return 1;
    }

    // One section the checker left out, asked for alone, which the local model writes again by itself.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    var alone = Argument(args, RequestDrain.SectionFlag);

    if (args.Contains(RequestDrain.SectionFlag) && string.IsNullOrWhiteSpace(alone))
    {
        Console.Error.WriteLine("research: '--section' was given with no section after it, and a section asked for alone is named.");

        return 1;
    }

    OnDemandFeeds feeds;
    LocalModelSettings local;
    ResearchModelSettings research;
    IReadOnlyList<string> lane;
    SpendCaps caps;
    SourceLists lists;

    var clock = SystemClock.ForUnitedStatesSessions();
    var runId = PassRun.IdFor(clock.UtcNow, ticker);

    // The research job's settings first, and a refusal of them written as this pass's own row
    // where the store is there to hold it: a key the secrets file does not hold stops the job
    // with a line the run page draws and the drain settles the request under, and no other
    // profile is asked instead.
    // see: A paid model is one interface with an implementation per wire format, and a job never falls back from the profile it names
    // Each section's profile and the trial's with it, a section or a profile the map names that the settings do not
    // hold refusing the job by name the same way.
    // see: Research names a profile per section as well as per job, and a Claude profile states its thinking
    IReadOnlyDictionary<string, ResearchModelSettings> sectionSettings;
    ResearchTrial? trial;
    ResearchTrial? review;

    try
    {
        research = ResearchLane.Settings(configuration);
        sectionSettings = ResearchLane.Sections(configuration, research);
        trial = ResearchLane.Trial(configuration);
        review = ResearchLane.Review(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("research: " + refusal.Message);

        if (File.Exists(store.DatabaseFile))
        {
            await ResearchRunner.RefusedBySettingsAsync(clock, store.DatabaseFile, ticker, runId, refusal.Message);
        }

        return 1;
    }

    try
    {
        var source = wantsLive ? FeedSource.Live
            : wantsFixture ? FeedSource.Fixture
            : configuration[FeedSource.SourceKey];
        var fixture = Argument(args, "--fixture") ?? configuration[FeedSource.FixtureKey];

        local = LocalLane.For(configuration, source, fixture);
        lane = LocalLane.Sections(configuration);
        caps = ResearchLane.Caps(configuration);
        lists = SourceLists.Read(Path.Combine(AppContext.BaseDirectory, SourceLists.FileName));
        feeds = OnDemandFeeds.Resolve(
            source,
            fixture,
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName],
            configuration[ArchiveAgent.ContactName],
            configuration[TavilySearchFeed.ApiKeyName],
            local,
            research);
    }
    catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException or FileNotFoundException)
    {
        Console.Error.WriteLine("research: " + refusal.Message);

        return 1;
    }

    var database = store.DatabaseFile;

    // The company's figures first, and the night's facts file again where they moved, so the
    // sections are written from them.
    var regenerate = args.Contains("--refresh");

    await PassFigures.FetchAsync(
        new FundamentalsFetcher(feeds.Fundamentals, clock, database, feeds.Archive),
        clock,
        database,
        ticker,
        regenerate,
        runId);

    var cap = new SpendCap(feeds.ResearchModel, caps, clock, database);
    var checker = new ClaimChecker(clock, database);

    // One cap a profile, the job's own for its `Use`, so every paid call of the pass goes through a cap holding the
    // model that writes that section.
    var profileCaps = new Dictionary<string, SpendCap>(StringComparer.Ordinal) { [research.Profile] = cap };

    SpendCap CapFor(ResearchModelSettings settings)
    {
        if (!profileCaps.TryGetValue(settings.Profile, out var held))
        {
            profileCaps[settings.Profile] = held = new SpendCap(feeds.ModelFor(settings), caps, clock, database);
        }

        return held;
    }

    var models = new SectionModels(cap, sectionSettings.ToDictionary(entry => entry.Key, entry => CapFor(entry.Value), StringComparer.Ordinal));

    var outcome = await new ResearchRunner(
        new StalenessJudge(clock, database),
        sections => new ProseWriter(feeds.LocalModel, local, sections, clock, database),
        cap,
        checker,
        new ThemeResearchRunner(models.For(ClaimRules.CycleSection), checker, feeds.Search, lists.Industry, (sectionSettings.GetValueOrDefault(ClaimRules.CycleSection) ?? research).Pricing, clock, database, lists.Sectors),
        feeds.Archive,
        feeds.NameNews,
        lane,
        clock,
        database,
        models).RunAsync(ticker, runId, new ResearchPassRequest(regenerate, args.Contains("--paid-for-local"), args.Contains(RequestDrain.AtPeakFlag), alone));

    // The trial, after a pass that wrote one of its sections through the paid lane at the first draft; never after a
    // section asked for alone, which the local model wrote and which buys no paid call.
    // see: A trial asks a second profile for named sections beside a report, and ships naming none
    if (trial is not null && alone is null && outcome.Written.Any(written => trial.Sections.Contains(written.Section, StringComparer.Ordinal) && !written.Retry))
    {
        foreach (var tried in await new SectionTrial(CapFor(trial.Profile), trial, clock, database).RunAsync(ticker, runId))
        {
            Console.WriteLine(FormattableString.Invariant($"research: trial of {tried.Section} on {trial.Profile.Profile}, {tried.Outcome} over {tried.Rounds} round(s) for ${tried.Cost}"));
        }
    }

    // The review, after the trial and on the same condition, where the settings name a profile for it.
    // see: A review asks a section's model to check its own draft against the section's rules, beside a stated number of reports
    if (review is not null && alone is null && outcome.Written.Any(written => review.Sections.Contains(written.Section, StringComparer.Ordinal) && !written.Retry))
    {
        foreach (var reviewed in await new SectionTrial(CapFor(review.Profile), review, clock, database, review: true).RunAsync(ticker, runId))
        {
            Console.WriteLine(FormattableString.Invariant($"research: review of {reviewed.Section} on {review.Profile.Profile}, {reviewed.Outcome} over {reviewed.Rounds} round(s) for ${reviewed.Cost}"));
        }
    }

    Console.WriteLine(
        FormattableString.Invariant($"research: {ticker} {outcome.Outcome}, {outcome.Written.Count} section(s) written, ")
        + FormattableString.Invariant($"{outcome.NotWritten.Count} not written, {outcome.Fetched} document(s) fetched and {outcome.Admitted} admitted")
        + (outcome.Reason is { } reason ? ": " + reason : string.Empty));

    return outcome.Outcome == ResearchRunner.AlreadyRunning ? 1 : 0;
}

// The queue, worked through oldest first. Each request is the research verb over that
// name, so one code path writes a pass whether a person asked for it at a shell or a
// press on a screen put it here. A press starts this verb from a copy of the worker's
// build, and a person runs it by hand; either way it waits for the off-peak rate before
// a pass, reading the windows from the prices configuration states. With `--now` and a
// name it writes that one request alone, ahead of the queue, which the Write now press
// starts, and with `--at-peak` beside it writes it inside a peak window too.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
static async Task<int> Drain(string[] args)
{
    var named = Argument(args, RequestDrain.NowFlag)?.ToUpperInvariant();
    var atPeak = args.Contains(RequestDrain.AtPeakFlag);

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var clock = SystemClock.ForUnitedStatesSessions();
    IReadOnlyList<ResearchPricing> pricings;

    // The windows the research job's profiles state, its own and each its sections name, read
    // without their keys: a key the secrets file does not hold stops each pass on the pass's own
    // row, which the drain settles the request under, rather than stopping the drain where
    // nothing would draw why.
    try
    {
        _ = ResearchLane.Profile(configuration)?.Pricing
            ?? throw new InvalidOperationException(
                $"'{ModelProfiles.Use(ModelProfiles.ResearchJob)}' names no profile with prices, so no pass can be priced.");

        pricings = ResearchLane.Prices(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("drain: " + refusal.Message);

        return 1;
    }

    // A queue holding nothing to take or put back ends the drain before it waits for the lock,
    // since a monthly step or a ledger build holds that lock for hours and the drain would wait
    // them out for nothing. A read that fails stops on the drain's own row, as its work does.
    // see: A drain finding no request outstanding or being written ends without waiting for the lock
    var queued = 0;
    var unread = await RequestDrain.GuardAsync(
        store.DatabaseFile, store.DataRoot, clock, async () => queued = await RequestDrain.QueuedAsync(store.DatabaseFile));

    if (unread is not null)
    {
        Console.Error.WriteLine("drain: " + unread);

        return 1;
    }

    if (queued == 0)
    {
        Console.WriteLine("drain: no request is outstanding or being written, so this drain ends without waiting for the queue");

        return 0;
    }

    // One drain at a time over a store, so the order the queue page states is the order the
    // passes run in: a drain started while another runs waits for it to end, and then takes
    // whatever it left.
    var said = false;

    Task Pause()
    {
        if (!said)
        {
            Console.WriteLine("drain: another drain holds the queue, so this one waits for it to end");
            said = true;
        }

        return Task.Delay(TimeSpan.FromSeconds(5));
    }

    var held = await DrainLock.AcquireAsync(store.DataRoot, Pause);

    // A drain waiting out a peak window lets the lock go for the wait and takes it again before it claims, so a
    // Write now press and the store's copy are not held behind a wait of hours; it holds no request while it waits.
    async Task WaitUntil(DateTimeOffset until)
    {
        Console.WriteLine(
            "drain: a peak window is open, so the next pass waits until "
            + until.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        held.Dispose();

        // see: A run waiting for its time or for another run holds nothing back until ten minutes before its own work begins
        using (RunningWork.Waiting(store.DataRoot, args[0]))
        {
            var named = RunningWork.NamedFrom(until, clock.UtcNow);

            if (named > clock.UtcNow)
            {
                await Task.Delay(named - clock.UtcNow);
            }
        }

        var wait = until - clock.UtcNow;

        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait);
        }

        held = await DrainLock.AcquireAsync(store.DataRoot, Pause);
    }

    string? stopped;

    try
    {
        // An error escaping the put-back or the queue stops the drain on a row of its own, so a page says it stopped.
        // see: A drain that stops on an error writes a row of its own, and the queue page states it until a pass starts after it
        stopped = await RequestDrain.GuardAsync(store.DatabaseFile, store.DataRoot, clock, async () =>
        {
            // A request a drain left being written when it ended is put back first, which only a drain holding the lock may do.
            var putBack = await RequestDrain.PutBackAsync(store.DatabaseFile);

            if (putBack > 0)
            {
                Console.WriteLine(FormattableString.Invariant($"drain: {putBack} request(s) a drain left being written when it ended put back as outstanding"));
            }

            if (named is not null)
            {
                var (one, wrote) = await RequestDrain.WriteNowAsync(store.DatabaseFile, clock, ResearchPass, named, atPeak, pricings, WaitUntil);

                Console.WriteLine(one == 0
                    ? $"drain: {named} has no request nobody has started, so nothing was written now"
                    : $"drain: {named} written now, {(wrote == 1 ? "written" : "refused")}{(atPeak ? " at the peak price the press confirmed" : string.Empty)}");

                return;
            }

            var (taken, written) = await RequestDrain.DrainAsync(
                store.DatabaseFile, clock, ResearchPass, pricings, WaitUntil, giveWay: async () => held = await DrainLock.GiveWayAsync(store.DataRoot, held, args[0], Console.Out, Pause));

            Console.WriteLine(FormattableString.Invariant(
                $"drain: {taken} request(s) taken, {written} written and {taken - written} refused"));
        });
    }
    finally
    {
        held.Dispose();
    }

    if (stopped is not null)
    {
        Console.Error.WriteLine("drain: " + stopped);

        return 1;
    }

    return 0;
}

// The night, invoked by tools/nightly and by nothing else in this repository:
// scheduling lives outside the application.
// see: Nothing is written against one operating system
static async Task<int> NightlyRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var index = Argument(args, "--index") ?? "GSPC";

    // The clock, or a session the operator named.
    //
    // A night is scheduled after the close and takes its session from the
    // instant it runs at. `--session` is for the run RUNBOOK asks for by hand,
    // and for the catch-up night after a machine was off: without it a night run
    // this morning asks the provider for a session the exchange has not traded
    // yet, and every member comes back unaccounted for.
    //
    // It resolves to an instant in the middle of that session's evening, so the
    // same derivation runs as on any other night rather than a second one
    // written for this argument, and elapsed time runs on from there for real.
    //
    // A frozen clock was the first form and it froze the run log with it: every
    // stage started and ended at the same instant, so a replayed night reported
    // as having taken no time and the operational header drew a row of zeroes
    // that reads as a measurement. The session is what has to be fixed here; the
    // duration is what the page is for.
    var named = Argument(args, "--session");
    IClock clock;

    // The rest of the newest night, from the first step its tries have not finished, as one more try under
    // that night's id and on that night's session. A night for the session the clock is in runs on the
    // clock; one for an earlier session runs as a night named for it does, asking for no quarters and no
    // report, since what it would store is today's answer and not that night's.
    // see: A night left unfinished is run to its end from the step it stopped at by a press or a command, and one night runs at a time under a lock file
    NightToResume? rest = null;

    if (args.Contains("--resume"))
    {
        IClock now = SystemClock.ForUnitedStatesSessions();

        if (named is not null)
        {
            Console.Error.WriteLine("nightly: '--resume' and '--session' were both given. The rest of a night runs on that night's own session.");

            return 1;
        }

        rest = await NightResume.NewestAsync(store.DatabaseFile, now);

        if (rest is null)
        {
            Console.Error.WriteLine("nightly: '--resume' found no night on the run log, so there is no rest of one to run.");

            return 1;
        }

        if (rest.Finished)
        {
            Console.Out.WriteLine($"nightly: the night of {rest.Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} closed its arithmetic, so there is nothing to run.");

            return 0;
        }

        named = rest.Session == now.SessionDateAt(now.UtcNow) ? null : rest.Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    if (named is null)
    {
        clock = SystemClock.ForUnitedStatesSessions();
    }
    else if (DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var session))
    {
        // Which named sessions are refused, and why, is `NightSession`'s rule:
        // a session later than the one the machine is in, which is 6.0's repair
        // for a phase 5 sign-off finding, and a session older than the newest the
        // store holds, which 8.0 added from the trace of what the corporate
        // action refetch does on that path. Refused here rather than inside the
        // night, because nothing the night does afterwards can tell a replay of
        // an old session from a replay of a future one.
        IClock today = SystemClock.ForUnitedStatesSessions();

        if (NightSession.Refusal(session, today.SessionDateAt(today.UtcNow), NightSession.NewestStored(store.DatabaseFile)) is { } refused)
        {
            Console.Error.WriteLine(refused);

            return 1;
        }

        clock = new ReplayClock(
            new DateTimeOffset(session.ToDateTime(new TimeOnly(21, 10)), TimeSpan.Zero),
            SessionZones.ResolveSessionZone(SessionZones.UnitedStates));
    }
    else
    {
        Console.Error.WriteLine(
            $"nightly: '--session {named}' is not a date in yyyy-MM-dd. A session read against the " +
            "machine's locale would be a different date here and a refusal on the runner.");

        return 1;
    }

    // The newest session the store holds, run again the morning after a freeze, may read the register as it stands
    // when it runs rather than as that session's evening stood, so the rules frozen since draw its lists; any other
    // night reads the register as its evening stood, and the flag is refused for it.
    // see: A night run again for the newest session reads the register as it stands when it runs where the operator says so, and its page reads the rules that run read
    DateTimeOffset? registerAt = null;

    if (args.Contains(Nightly.RegisterNow))
    {
        var newest = NightSession.NewestStored(store.DatabaseFile);

        if (named is null || rest is not null || named != newest?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        {
            Console.Error.WriteLine(
                $"nightly: '{Nightly.RegisterNow}' reads the register as it stands now for the newest session the store holds, " +
                $"{newest?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "none"}, run again with '--session'; a night on the clock reads it so already, " +
                "and any other night reads it as its own evening stood.");

            return 1;
        }

        registerAt = SystemClock.ForUnitedStatesSessions().UtcNow;
    }

    // Where tonight's feeds come from, taken from configuration and overridable
    // for the run RUNBOOK asks for by hand.
    //
    // Configuration rather than an argument, because a scheduled night's source
    // should not be a property of a shell script. The two flags remain for a
    // by-hand run and giving both is refused: a command that said live and
    // fixture at once has no right answer, and picking one would be this code
    // deciding what the operator meant.
    var wantsLive = args.Contains("--live");
    var wantsFixture = Argument(args, "--fixture") is not null;
    var runId = rest?.FirstTry ?? RunId(named) ?? FormattableString.Invariant($"night-{clock.UtcNow:yyyyMMddTHHmmssZ}");

    if (wantsLive && wantsFixture)
    {
        return await RefusedAsync(
            store,
            runId,
            clock,
            "'--live' and '--fixture' were both given. A night runs against one source, " +
            "and choosing between them here would be this command deciding what was meant.");
    }

    NightFeeds feeds;

    try
    {
        var source = wantsLive ? NightFeeds.LiveSource
            : wantsFixture ? NightFeeds.FixtureSource
            : configuration[NightFeeds.SourceKey];
        var fixture = Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey];

        // A fixture night takes no key at all, which is why the source is
        // resolved before anything asks for one. A night over a capture makes no
        // request, so demanding a key for one would stop CI on a machine that
        // has no business holding a key; RUNBOOK's promise is about not reaching
        // the provider anonymously rather than about holding a key to replay.
        feeds = NightFeeds.Resolve(
            source,
            fixture,
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName],
            configuration[ArchiveAgent.ContactName]);
    }
    catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException)
    {
        return await RefusedAsync(store, runId, clock, refusal.Message);
    }

    // The night's own request starts the worker's drain as a press does, from a copy of the build
    // this night runs from, in the checkout it runs in. A night run again for a session the
    // operator named asks for no report, since its list is not tonight's.
    // see: The six reports a night are taken in turn across the three indices, one at a time in the page's order
    var launcher = new WorkerDrainLauncher(
        Directory.GetCurrentDirectory(),
        AppContext.BaseDirectory,
        store.DataRoot,
        SystemClock.ForUnitedStatesSessions());

    // The commit the script built this run from, which the night records; a run started from a build of the
    // caller's own names none.
    // see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
    var build = Argument(args, NightBuild.BuiltFromArgument) is { Length: > 0 } commit
        ? new Nightly.Build(commit, Argument(args, NightBuild.BuildNoteArgument) ?? $"built from {commit}")
        : null;

    // A night the scheduler starts tries again from a step that stopped; a run of the rest of one tries once.
    // see: A night that stops before its close is tried again from the step that stopped, three more times fifteen minutes apart, each try under a deadline of its own
    return await Nightly.RunAsync(
        store, feeds, index, clock, Console.Out, Console.Error, runId,
        launcher: launcher,
        askForTheFirstName: named is null,
        tries: rest is null ? Nightly.TryPlan.Standard : Nightly.TryPlan.Once,
        tryNumber: rest?.NextTry ?? 1,
        resume: rest is not null,
        build: build,
        cards: EquityBrief.Core.Cards.CardSettings.From(key => configuration[key]),
        forming: EquityBrief.Core.Cards.FormingSettings.From(key => configuration[key]),
        adopt: configuration[EquityBrief.Core.Loop.LoopDecisions.AdoptSetting],
        registerAt: registerAt,
        onceASession: named is null && rest is null);
}

// One night of the replay over a copy of the store capped at its ceiling session: the migration and the night's deciding
// steps alone, on that session's evening, over feeds that refuse every ask, so it reaches no network and calls no model.
// A store holding no ceiling is not a replay's copy and is refused before anything is opened for writing.
// see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
static async Task<int> ReplayNightRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    // The night named, the ceiling moved to it first.
    if (Argument(args, "--session") is { } named)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
        {
            Console.Error.WriteLine($"replay-night: '--session {named}' is not a date in yyyy-MM-dd.");

            return 1;
        }

        try
        {
            await EquityBrief.Worker.Replay.ReplayCopy.CeilAsync(store.DatabaseFile, night);
        }
        catch (InvalidOperationException refused)
        {
            Console.Error.WriteLine("replay-night: " + refused.Message);

            return 1;
        }
    }

    if (EquityBrief.Worker.Replay.ReplayCopy.CeilingOf(store.DatabaseFile) is not { } session)
    {
        Console.Error.WriteLine($"replay-night: '{store.DatabaseFile}' holds no '{EquityBrief.Worker.Replay.ReplayCopy.CeilingTable}', so it is not a replay's copy and nothing was run.");

        return 1;
    }

    var clock = new ReplayClock(
        new DateTimeOffset(session.ToDateTime(new TimeOnly(21, 10)), TimeSpan.Zero),
        SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

    // The register read as it stands now rather than as the session's evening stood, for a check that every kind computes.
    DateTimeOffset? registerAt = args.Contains(Nightly.RegisterNow) ? SystemClock.ForUnitedStatesSessions().UtcNow : null;

    return await Nightly.RunAsync(
        store,
        EquityBrief.Worker.Replay.ReplayFeed.None(),
        Argument(args, "--index") ?? "GSPC",
        clock,
        Console.Out,
        Console.Error,
        FormattableString.Invariant($"replay-{SystemClock.ForUnitedStatesSessions().UtcNow:yyyyMMddTHHmmssZ}-for-{session:yyyy-MM-dd}"),
        askForTheFirstName: false,
        tries: Nightly.TryPlan.Once,
        cards: EquityBrief.Core.Cards.CardSettings.From(key => configuration[key]),
        forming: EquityBrief.Core.Cards.FormingSettings.From(key => configuration[key]),
        registerAt: registerAt,
        replaying: Nightly.ReplayedSteps);
}

// The replay's two copies of the operator's store made under a folder outside the data root, while the night's lock is held.
// see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
static async Task<int> ReplayCopyRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (Argument(args, "--into") is not { Length: > 0 } folder)
    {
        Console.Error.WriteLine("replay-copy: it takes '--into <folder>', a folder outside the data root holding no copy yet.");

        return 1;
    }

    try
    {
        Console.Out.WriteLine("replay-copy: " + await EquityBrief.Worker.Replay.ReplayCopy.CopyAsync(store.DatabaseFile, store.DataRoot, folder));

        return 0;
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("replay-copy: " + refused.Message);

        return 1;
    }
}

// A replay's copy prepared for the first night it replays, refused for a store carrying no copy's mark beside it.
// see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
static async Task<int> ReplayPrepareRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!DateOnly.TryParseExact(Argument(args, "--from") ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
    {
        Console.Error.WriteLine("replay-prepare: it takes '--from <yyyy-MM-dd>', the first night the replay runs.");

        return 1;
    }

    try
    {
        Console.Out.WriteLine("replay-prepare: " + await EquityBrief.Worker.Replay.ReplayCopy.PrepareAsync(store.DatabaseFile, first));

        // The new build's copy: each moved rule registered again at its own instant and each open ladder window hashed as
        // this build applies it.
        if (VerbArguments.Has(args, "--as-the-code-is"))
        {
            var registered = await new CandidateRegistrar(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile).RegisterAsTheCodeIsOnACopyAsync();
            var windows = await EquityBrief.Worker.Replay.ReplayCopy.HashWindowsAsTheCodeIsAsync(store.DatabaseFile);

            Console.Out.WriteLine(FormattableString.Invariant($"replay-prepare: {registered} moved rule(s) registered again at their own instants and {windows} open window(s) hashed as this build applies them"));
        }

        return 0;
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("replay-prepare: " + refused.Message);

        return 1;
    }
}

// The old build's copy and the new build's compared after a replay, each rule's and book's rows on each table: a line for
// each that differs with its first differing row, and a count of those the same. It exits 2 where any differs.
// see: The replay compares the old build and the new over two copies of the store capped night by night, and a moved live rule keeps its record only where every trade is the same
static async Task<int> ReplayCompareRun(string[] args)
{
    if (Argument(args, "--old") is not { Length: > 0 } oldFile || Argument(args, "--new") is not { Length: > 0 } newFile)
    {
        Console.Error.WriteLine("replay-compare: it takes '--old <store>' and '--new <store>', the two replayed copies.");

        return 1;
    }

    if (!EquityBrief.Worker.Replay.ReplayCopy.IsACopy(oldFile) || !EquityBrief.Worker.Replay.ReplayCopy.IsACopy(newFile))
    {
        Console.Error.WriteLine($"replay-compare: each store compared is a replay's copy carrying '{EquityBrief.Worker.Replay.ReplayCopy.CopyMark}' beside it.");

        return 1;
    }

    var compared = await EquityBrief.Worker.Replay.ReplayCompare.CompareAsync(oldFile, newFile);

    Console.Out.WriteLine(await EquityBrief.Worker.Replay.ReplayCompare.HeaderOfAsync(oldFile));

    // A rule's name may carry commas, so the table, the owner and what differed are kept apart by tabs.
    foreach (var one in compared.Where(one => !one.Same))
    {
        Console.Out.WriteLine(FormattableString.Invariant($"{EquityBrief.Worker.Replay.ReplayCompare.DiffersOpening}{one.Table}\t{one.Owner}\t{one.Old} row(s) old, {one.New} new; {one.First ?? "the counts differ"}"));
    }

    Console.Out.WriteLine(FormattableString.Invariant($"replay-compare: {compared.Count(one => one.Same)} of {compared.Count} rule and book table(s) the same"));

    return compared.All(one => one.Same) ? 0 : 2;
}

// A night refused before its first step, on stderr and on the run log.
static Task<int> RefusedAsync(StoreLocation store, string runId, IClock clock, string message) =>
    Nightly.RefusedAsync(store, runId, clock, message, Console.Error);

// The run id, which a named session cannot take from its own clock.
//
// A night's id is the instant it ran at, because SCHEMA's grain is one row per
// run per stage and a re-run of the same night is a second run. A clock fixed to
// a session gives the same instant every time, so a second by-hand run for the
// same session collides on the run log's key and fails on its first step. The id
// therefore carries the real instant as well as the session it was for, read
// through the clock abstraction like every other instant in this system.
static string? RunId(string? session) =>
    session is null
        ? null
        : FormattableString.Invariant($"night-{SystemClock.ForUnitedStatesSessions().UtcNow:yyyyMMddTHHmmssZ}-for-{session}");

static string? Argument(string[] args, string name) => VerbArguments.Value(args, name);

// The quote job, which a name page's press starts as a process of its own with the name and the instant the page asked:
// one ask of the provider inside the regular session and under the day's cap, and a run log row whatever it came to.
// see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
static async Task<int> QuoteRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (Argument(args, "--ticker") is not { Length: > 0 } ticker
        || Argument(args, "--asked") is not { } asked
        || !DateTimeOffset.TryParseExact(asked, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var askedAt))
    {
        Console.Error.WriteLine("quote: it takes '--ticker <TICKER> --asked <yyyy-MM-ddTHH:mm:ssZ>', the name and the instant its page asked.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"quote: no store at '{store.DatabaseFile}', so there is nowhere to keep a quote.");

        return 1;
    }

    ProviderCredentials credentials;

    try
    {
        credentials = new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("quote: " + refusal.Message);

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Quotes.QuoteJob(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        EodhdQuoteFeed.Live(configuration[EodhdBulkPriceFeed.BaseAddressKey], credentials)).RunAsync(ticker.ToUpperInvariant(), askedAt);

    Console.WriteLine($"quote: {outcome.Outcome}, {outcome.Detail}");

    return outcome.Outcome == EquityBrief.Worker.Quotes.QuoteJob.Quoted ? 0 : 1;
}

// A chart page's ask for its stock's analysts, which the read surface starts once the ask is written.
// see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
static async Task<int> AnalystsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (AnalystAsk(args, "analysts") is not { } ask)
    {
        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"analysts: no store at '{store.DatabaseFile}', so there is nowhere to keep an answer.");

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Analysts.AnalystJob(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        YahooAnalystFeed.Live()).RunAsync(ask.Ticker, ask.AskedAt);

    Console.WriteLine($"analysts: {outcome.Outcome}, {outcome.Detail}");

    return outcome.Outcome == EquityBrief.Worker.Analysts.AnalystJob.Answered ? 0 : 1;
}

// A chart page's press asking TipRanks for its stock's ratings, which the read surface starts once the ask is written.
// The key is read here and handed to the feed and to the redaction alone, and no line this prints carries it.
// see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
static async Task<int> AnalystRatingsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (AnalystAsk(args, "analyst-ratings") is not { } ask)
    {
        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"analyst-ratings: no store at '{store.DatabaseFile}', so there is nowhere to keep an answer.");

        return 1;
    }

    TipRanksCredentials credentials;

    try
    {
        credentials = new TipRanksCredentials(configuration[TipRanksCredentials.ApiKeyName] ?? string.Empty);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("analyst-ratings: " + refusal.Message);

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Analysts.RatingsJob(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        TipRanksRatingsFeed.Live(credentials),
        TipRanksCredentials.Limit(configuration[TipRanksCredentials.LimitName]),
        credentials.Redact).RunAsync(ask.Ticker, ask.AskedAt);

    Console.WriteLine($"analyst-ratings: {outcome.Outcome}, {credentials.Redact(outcome.Detail)}");

    return outcome.Outcome == EquityBrief.Worker.Analysts.RatingsJob.Answered ? 0 : 1;
}

// The ratings refresh, as the off-peak run starts it after the labeller and by hand: each member of the three indices
// the analyst job has never asked about or asked longest ago, asked through the job while the New York day's asks stand
// under the refresh's cap, a fresh feed an ask as a chart page's ask takes.
// see: The ratings refresh asks Yahoo for the members whose stored answer is oldest or none after the labeller, under the chart page's daily cap less the page's reserve
static async Task<int> AnalystsRefreshRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (args.Length > 1)
    {
        Console.Error.WriteLine("analysts-refresh: it takes no argument.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"analysts-refresh: no store at '{store.DatabaseFile}', so there is nowhere to keep an answer.");

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Analysts.RatingsRefresh(
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        YahooAnalystFeed.Live).RunAsync();

    Console.WriteLine(FormattableString.Invariant(
        $"analysts-refresh: {outcome.Members} member(s), {outcome.Asked} asked, {outcome.Answered} answered, {outcome.NoAnalysts} with no analysts, {outcome.Failed} failed, {outcome.Requests} request(s) to Yahoo; {outcome.Stopped}"));

    return outcome.Stopped == EquityBrief.Worker.Analysts.RatingsRefresh.Refused ? 1 : 0;
}

// FINRA's consolidated short interest, as the off-peak run starts it after the labeller and by hand, with '--history'
// reading every settlement from FINRA's first.
// see: FINRA's short interest is read once a settlement after the labeller, and its history once by hand
static async Task<int> ShortInterestRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var history = args.Contains("--history");

    if (args.Skip(1).Any(argument => argument != "--history"))
    {
        Console.Error.WriteLine("short-interest: it takes '--history' alone, or no argument.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"short-interest: no store at '{store.DatabaseFile}', so there is nowhere to keep a report.");

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Shorts.ShortInterestReader(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
        .RunAsync(FinraShortInterestFeed.Live(), history, Console.Out);

    Console.WriteLine(FormattableString.Invariant(
        $"short-interest: {outcome.Settlements} settlement(s) read, {outcome.Asked} stock ask(s), {outcome.Stored} report(s) stored, {outcome.Unanswered} answered nothing, {outcome.Requests} request(s) to FINRA")
        + (outcome.Refused is { } refused ? "; stopped, " + refused : string.Empty));

    return outcome.Refused is null ? 0 : 1;
}

// On the operator's answer of 2026-11-17, item 6, the names refresh: once a week the provider's symbol list, each member's
// company name as it spells it kept, outside the night.
// see: A member's company is named as the provider's symbol list spells it, read once a week outside the night
static async Task<int> NamesRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (args.Length > 1)
    {
        Console.Error.WriteLine("names: it takes no argument.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"names: no store at '{store.DatabaseFile}', so there is nowhere to keep a name.");

        return 1;
    }

    var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];
    var outcome = await new EquityBrief.Worker.Members.NamesRefresh(SystemClock.ForUnitedStatesSessions(), store.DatabaseFile)
        .RunAsync(
            EodhdSymbolListFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            Console.Out);

    return outcome.Refused is null ? 0 : 1;
}

// The stock and the instant its page asked, each verb's two flags, or a line saying what the verb takes.
static (string Ticker, DateTimeOffset AskedAt)? AnalystAsk(string[] args, string verb)
{
    if (Argument(args, "--ticker") is not { Length: > 0 } ticker
        || Argument(args, "--asked") is not { } asked
        || !DateTimeOffset.TryParseExact(asked, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var askedAt))
    {
        Console.Error.WriteLine($"{verb}: it takes '--ticker <TICKER> --asked <yyyy-MM-ddTHH:mm:ssZ>', the stock and the instant its page asked.");

        return null;
    }

    return (ticker.ToUpperInvariant(), askedAt);
}

static IConfiguration Configuration() => WorkerConfiguration.Build();

// The news labeller, run by the night as a process of its own and by hand: the stored articles of the names on
// the newest night's list, labelled by the news job's profile through the spend cap, every call and every dollar
// on this run's own rows. A refusal at the settings or a model that does not answer stops it before any call,
// written as its own row where the store is there to hold it.
// see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
// The local run, run at its late slot, started there by its task and by hand through tools/localrun, which refuses the early
// slot, so no task or script starts it: '--slot late' or '--slot early', '--pin', '--twice' or '--research', the researcher's
// week, with '--measure' its model time over constructed inputs and nothing written, one form a run. A profile the settings cannot read refuses before the store is opened.
// see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
// see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word
static async Task<int> LocalRunVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    var slot = Argument(args, "--slot");
    var pin = args.Contains("--pin");
    var twice = args.Contains("--twice");
    var research = args.Contains("--research");
    var measure = args.Contains("--measure");

    if ((slot is null ? 0 : 1) + (pin ? 1 : 0) + (twice ? 1 : 0) + (research ? 1 : 0) != 1 || (slot is not null && !LocalSlots.All.Contains(slot)) || (measure && !research))
    {
        Console.Error.WriteLine("local-run: name one form, '--slot early', '--slot late', '--pin', '--twice' or '--research', '--measure' with '--research' alone.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"local-run: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("local-run: " + refused.Message);

        return 1;
    }

    if (research)
    {
        var researcher = new EquityBrief.Worker.Loop.Researcher(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot);
        var asked = measure ? await researcher.MeasureAsync(Console.Out) : await researcher.RunAsync(Console.Out);

        // From 24.32 the AI stock picker's own rules after the researcher, each index on its own.
        // see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
        var picker = new EquityBrief.Worker.Loop.PickerRuleDesk(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot);
        var rules = measure ? await picker.MeasureAsync(Console.Out) : await picker.RunAsync(Console.Out);

        // The AI judge's review of the picker after its rules, each index on its own, its asks entering the next
        // Sunday run's; a measure asks it over constructed reviews and writes nothing.
        // see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
        var review = new EquityBrief.Worker.Judge.JudgeReviewDesk(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot);
        var reviewed = measure ? await review.MeasureAsync(Console.Out) : await review.RunAsync(Console.Out);

        return asked.Outcome is LocalRun.Finished && rules.Outcome is LocalRun.Finished && reviewed.Outcome is LocalRun.Finished ? 0 : 1;
    }

    // A slot fetches its members' results releases from the SEC before it reads, under the archive's contact.
    ReleaseFetch? fetch = null;

    if (slot is not null)
    {
        var contact = configuration[ArchiveAgent.ContactName];

        if (string.IsNullOrWhiteSpace(contact))
        {
            Console.Error.WriteLine($"local-run: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

            return 1;
        }

        fetch = new ReleaseFetch(SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)), clock, store.DatabaseFile, store.DataRoot);
    }

    var run = new LocalRun(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot, fetch: fetch);
    var outcome = slot is { } named ? await run.SlotAsync(named, Console.Out)
        : pin ? await run.PinAsync(Console.Out)
        : await run.TwiceAsync(Console.Out);

    // A slot's releases read, the newest monthly run's cases waiting for their words are asked for them.
    // see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
    if (slot is not null)
    {
        await new CaseWords(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot).RunAsync(Console.Out);
    }

    // The late slot then writes the finished trades' accounts until its last instant, the newest sale first.
    // see: A finished trade's account is written by the local model from figures code supplies
    if (slot == LocalSlots.Late)
    {
        await new TradeStoryWriter(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot)
            .RunAsync(Console.Out, LocalSlots.AsksNothingAfter(LocalSlots.Late, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime)));
    }

    return outcome.Outcome is LocalRun.Finished or LocalRun.NothingToRead or LocalRun.PinUnchanged ? 0 : 1;
}

// The case's words by hand: each case the newest monthly run stored whose figures hold no words asked of the local model.
// see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
static async Task<int> CaseWordsVerb()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"case-words: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("case-words: " + refused.Message);

        return 1;
    }

    var outcome = await new CaseWords(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot).RunAsync(Console.Out);

    return outcome.Outcome is LocalRun.Finished or LocalRun.NothingToRead ? 0 : 1;
}

// The read before a buy over the live feeds, refused where the local model's settings are.
static OrderNewsReader NewsReaderOf(Microsoft.Extensions.Configuration.IConfiguration configuration, StoreLocation store, IClock clock, NtfyMessages phone)
{
    var local = LocalLane.Settings(configuration);
    var stated = configuration[EodhdBulkPriceFeed.BaseAddressKey];
    var address = string.IsNullOrWhiteSpace(stated) ? EodhdBulkPriceFeed.DefaultBaseAddress : stated;
    var credentials = new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty);

    return new OrderNewsReader(
        EodhdNameNewsFeed.Live(address, credentials),
        SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(configuration[ArchiveAgent.ContactName] ?? string.Empty)),
        EodhdEarningsCalendarFeed.Live(address, credentials),
        LmStudioReadingFeed.Live(local),
        local,
        clock,
        store.DatabaseFile,
        store.DataRoot,
        phone: phone,
        market: EodhdNewsFeed.Live(address, credentials),
        beforeOpen: EodhdBeforeOpenFeed.Live(address, credentials));
}

// The read before a buy: the news, the filings and the next results of every stock an order could buy that day, each story put to
// the pinned local model, and each order's answer written, which stops a buy where it is the morning's own.
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
// see: The news question is tried on every paper trade before it stops a buy
static async Task<int> OrderNewsVerbRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"order-news: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    OrderNewsReader reader;

    try
    {
        reader = NewsReaderOf(configuration, store, clock, PhoneOf(configuration, OrderNewsReader.Stage));
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("order-news: " + refused.Message);

        return 1;
    }

    return await OrderNewsVerb.RunAsync(args, reader, clock, Console.Out, Console.Error);
}

// The finished trades' accounts by hand: each finished trade no account was asked for yet asked of the local model, the newest
// sale first, stopping before a night starts. '--check' prints each account already written that names another stock or gives
// another reason for the sale than its page, and asks and writes nothing.
// see: A finished trade's account is written by the local model from figures code supplies
// see: An account naming another stock or giving another reason than its page is refused
static async Task<int> TradeStoriesVerb(string[] args)
{
    if (args.Length > 1 && args is not [_, TradeStoryWriter.CheckFlag])
    {
        Console.Error.WriteLine($"trade-stories: it takes '{TradeStoryWriter.CheckFlag}' alone, or nothing.");

        return 2;
    }

    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"trade-stories: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("trade-stories: " + refused.Message);

        return 1;
    }

    var writer = new TradeStoryWriter(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot);

    if (args.Contains(TradeStoryWriter.CheckFlag, StringComparer.Ordinal))
    {
        await writer.CheckAsync(Console.Out);

        return 0;
    }

    var outcome = await writer.RunAsync(Console.Out);

    return outcome.Outcome is LocalRun.Finished or LocalRun.NothingToRead ? 0 : 1;
}

// The results releases by hand. From 20.2 '--history --from <yyyy-MM-dd>': every ledger filer's releases from the one
// before its first session in the ledger from the day named through its last, those not yet stored, stopping cleanly at
// '--until', a time in New York, and going on from where an earlier run stopped, requests of the SEC alone at its pace
// under its contact. From 20.3 '--names', with '--again', each filer's names from its submissions; '--read --history'
// with '--until', every release no reading under the newest pin holds, oldest first; '--probe <kind>', one probe over
// its sample; '--reference --out <folder>', the reference set's releases written out as the model reads them; and
// '--accuracy', with '--labels <file>', every accuracy figure printed and nothing written. From the 20.3 correction of
// 2026-10-22 '--exhibits', with '--until', each stored filing's page read once for the exhibit it names as the release,
// the one stored replaced where another is.
// see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it
// see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept
// see: A results release is the exhibit its filing's index page names as the release, and the lowest exhibit only where none is named so
static async Task<int> ReleasesVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();

    var forms = new[] { "--history", "--names", "--exhibits", "--probe", "--reference", "--accuracy" }.Count(form => args.Contains(form, StringComparer.Ordinal));
    var reading = args.Contains("--read", StringComparer.Ordinal);

    if (forms != 1 || reading && !args.Contains("--history", StringComparer.Ordinal))
    {
        Console.Error.WriteLine("releases: name one form, '--history --from <yyyy-MM-dd>', '--names', '--exhibits', '--read --history', '--probe <kind>', '--reference --out <folder>' or '--accuracy', '--until <HH:mm>' in New York's time stopping a history or a check of the exhibits.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"releases: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    if (args.Contains("--accuracy", StringComparer.Ordinal))
    {
        ReferenceSet? reference = null;

        if (Argument(args, "--labels") is { } labels)
        {
            reference = ReleaseLabels.Read(File.ReadAllText(labels));
        }

        Console.WriteLine(await new ReleaseAccuracy(clock, store.DatabaseFile).ReportAsync(reference));

        return 0;
    }

    if (reading || args.Contains("--probe", StringComparer.Ordinal) || args.Contains("--reference", StringComparer.Ordinal))
    {
        LocalModelSettings settings;

        try
        {
            settings = LocalLane.Settings(configuration);
        }
        catch (InvalidOperationException refused)
        {
            Console.Error.WriteLine("releases: " + refused.Message);

            return 1;
        }

        var local = new LocalRun(LmStudioReadingFeed.Live(settings), settings, clock, store.DatabaseFile, store.DataRoot);

        if (args.Contains("--reference", StringComparer.Ordinal))
        {
            if (Argument(args, "--out") is not { } folder || settings.KnowledgeCutoff is not { } cutoff)
            {
                Console.Error.WriteLine("releases: '--reference' names its folder with '--out <folder>' and reads the cutoff the local profile names.");

                return 1;
            }

            var sample = await local.ReferenceAsync(folder, cutoff);

            Console.WriteLine($"releases: {sample.Count} reference release(s) written to {folder}");

            return 0;
        }

        LocalRunOutcome read;

        if (reading)
        {
            if (Until(args, clock) is not (true, var stop))
            {
                return 1;
            }

            read = await local.ReadHistoryAsync(stop, Console.Out);
        }
        else
        {
            read = await local.ProbeAsync(Argument(args, "--probe") ?? string.Empty, Console.Out);
        }

        return read.Outcome is LocalRun.Finished or LocalRun.LimitReached ? 0 : 1;
    }

    var contact = configuration[ArchiveAgent.ContactName];

    if (string.IsNullOrWhiteSpace(contact))
    {
        Console.Error.WriteLine($"releases: no archive contact. Set '{ArchiveAgent.ContactName}' in appsettings.Secrets.json, since the archive refuses a request that names none.");

        return 1;
    }

    var feed = new ReleaseFetch(SecEdgarFilingsArchiveFeed.Live(new ArchiveAgent(contact)), clock, store.DatabaseFile, store.DataRoot);

    if (args.Contains("--names", StringComparer.Ordinal))
    {
        var named = await feed.NamesAsync(args.Contains("--again", StringComparer.Ordinal), FormattableString.Invariant($"release-names-{clock.UtcNow:yyyyMMddTHHmmss.fffffffZ}"), Console.Out);

        return named.Refusal is null ? 0 : 1;
    }

    if (args.Contains("--exhibits", StringComparer.Ordinal))
    {
        if (Until(args, clock) is not (true, var stop))
        {
            return 1;
        }

        var exhibits = await feed.ExhibitsAsync(stop, FormattableString.Invariant($"release-exhibits-{clock.UtcNow:yyyyMMddTHHmmss.fffffffZ}"), Console.Out);

        return exhibits.Refusal is null ? 0 : 1;
    }

    if (Argument(args, "--from") is not { } fromText
        || !DateOnly.TryParseExact(fromText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
    {
        Console.Error.WriteLine("releases: name '--history --from <yyyy-MM-dd>', with '--until <HH:mm>' in New York's time where the run should stop.");

        return 1;
    }

    if (Until(args, clock) is not (true, var until))
    {
        return 1;
    }

    var runId = FormattableString.Invariant($"release-history-{clock.UtcNow:yyyyMMddTHHmmss.fffffffZ}");
    var outcome = await feed.HistoryAsync(from, until, runId, Console.Out);

    return outcome.Refusal is null ? 0 : 1;
}

// A history's '--until <HH:mm>', the operator's time in New York, as the first instant it comes round, printed with its
// instant in UTC; none where it is not given, and refused where it is no time.
static (bool Read, DateTimeOffset? Until) Until(string[] args, IClock clock)
{
    if (Argument(args, "--until") is not { } untilText)
    {
        return (true, null);
    }

    if (!TimeOnly.TryParseExact(untilText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
    {
        Console.Error.WriteLine($"releases: '--until {untilText}' is no time written as HH:mm.");

        return (false, null);
    }

    var until = ResultsReleases.UntilNext(local, clock.UtcNow, clock.SessionZone);

    Console.WriteLine(FormattableString.Invariant($"releases: stopping at {local:HH:mm} New York time, {until:yyyy-MM-ddTHH:mm:ssZ}"));

    return (true, until);
}

// From 20.5 the news labels compared by hand: every article the news job's paid profile labelled that the store still
// holds labelled again by the local profile's model under the labeller's own instruction, at the news job's answer
// budget, the agreement written to a file under the data root and nothing to the store. The work is in `LocalComparison`.
// see: A comparison of the local model against stored paid work writes no store row and switches nothing
static async Task<int> CompareLabelsVerb()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"compare-labels: no store at '{store.DatabaseFile}', so there are no labels to compare.");

        return 1;
    }

    if (NewsLane.Profile(configuration) is not { } paid)
    {
        Console.Error.WriteLine("compare-labels: the news job names no profile, so there are no paid labels to compare against.");

        return 1;
    }

    // The local model is asked at the labeller's own budget.
    var answerTokens = EquityBrief.Core.News.NewsLabelling.AnswerTokens;

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("compare-labels: " + refused.Message);

        return 1;
    }

    var outcome = await new LocalComparison(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot)
        .LabelsAsync(paid.Name, answerTokens, Console.Out);

    return outcome.Stopped is null ? 0 : 1;
}

// From 20.7 the reviews compared by hand: every review the run log holds asked again of the local profile's model as the
// review asked it, each round checked in memory, the agreement written to a file under the data root and nothing to the
// store. The work is in `LocalComparison`.
// see: A comparison of the local model against stored paid work writes no store row and switches nothing
static async Task<int> CompareReviewsVerb()
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"compare-reviews: no store at '{store.DatabaseFile}', so there are no reviews to compare.");

        return 1;
    }

    LocalModelSettings settings;

    try
    {
        settings = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refused)
    {
        Console.Error.WriteLine("compare-reviews: " + refused.Message);

        return 1;
    }

    var outcome = await new LocalComparison(LmStudioReadingFeed.Live(settings), settings, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot)
        .ReviewsAsync(Console.Out);

    return outcome.Stopped is null ? 0 : 1;
}

static async Task<int> LabelNews(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();
    var runId = NewsLabeller.RunIdFor(clock.UtcNow);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"label-news: no store at '{store.DatabaseFile}', so there is no list to label the news of.");

        return 1;
    }

    DateOnly session;

    if (Argument(args, "--session") is { } named)
    {
        if (!DateOnly.TryParseExact(named, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out session))
        {
            Console.Error.WriteLine($"label-news: '--session {named}' is not a date in yyyy-MM-dd.");

            return 1;
        }
    }
    else
    {
        session = NightSession.NewestStored(store.DatabaseFile) ?? clock.SessionDateAt(clock.UtcNow);
    }

    // The labeller asks the local model alone, under its own pin, and no paid profile: no paid call and no paid fallback.
    // see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
    LocalModelSettings local;
    NewsLimits limits;

    try
    {
        local = LocalLane.Settings(configuration);
        limits = NewsLane.Limits(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine("label-news: " + refusal.Message);
        await NewsLabeller.RefusedAsync(store.DatabaseFile, runId, clock.UtcNow, refusal.Message, session);

        return 1;
    }

    var labeller = new NewsLabeller(LmStudioReadingFeed.Live(local), local, limits, clock, store.DatabaseFile, store.DataRoot);

    // '--ask-again-sentences' forgets the stories kept as unreadable for not being one sentence, for the next run to ask again.
    if (args.Contains("--ask-again-sentences"))
    {
        Console.WriteLine($"label-news: {await labeller.AskAgainNotOneSentenceAsync()} story or stories to ask again");

        return 0;
    }

    // '--pin' writes the version the labeller labels under.
    if (args.Contains("--pin"))
    {
        Console.WriteLine(await labeller.PinAsync(runId));

        return 0;
    }

    // '--all' asks about every admitted story still read once, newest first, in a batch that stops before the instant
    // '--until' names, the next writer's slot, and starts while no night or drain holds the store.
    if (args.Contains("--all"))
    {
        if (Argument(args, "--until") is not { } written
            || !DateTimeOffset.TryParseExact(written, "yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var until))
        {
            Console.Error.WriteLine("label-news: '--all' needs '--until yyyy-MM-ddTHH:mmZ', the instant before the next writer's slot the batch stops at.");

            return 1;
        }

        if (LocalLocks.Holder(store.DataRoot) is { } holder)
        {
            Console.Error.WriteLine($"label-news: {holder} holds the store, so no batch starts while it writes.");

            return 1;
        }

        var batch = await labeller.EveryStoryAsync(until, runId);

        Console.WriteLine(
            FormattableString.Invariant($"label-news: {runId} over every stored story on the local model {local.Model}: {batch.NamesReached} of {batch.Names} name(s) reached, ") +
            FormattableString.Invariant($"{batch.Labelled} labelled, {batch.NotIts} not the company's news, {batch.UnreadableCount} unreadable, {batch.NotAnswered} not answered, stopped by {batch.Stop}"));

        return 0;
    }

    var outcome = await labeller.RunAsync(session, runId);

    Console.WriteLine(
        FormattableString.Invariant($"label-news: {runId} over the night of {session:yyyy-MM-dd} on the local model {local.Model}: {outcome.NamesReached} of {outcome.Names} name(s) reached, ") +
        FormattableString.Invariant($"{outcome.Labelled} labelled, {outcome.NotIts} not the company's news, {outcome.UnreadableCount} unreadable, {outcome.NotAnswered} not answered, {outcome.RefusedByAdmissibility} refused by admissibility, ") +
        FormattableString.Invariant($"{outcome.AlreadyLabelled} labelled before, nothing spent, stopped by {outcome.Stop}"));

    return 0;
}

// The stories marked by hand, loaded from a file with '--load' and read under the news question without it.
// see: A change of the news question or its model goes live only after the marked stories are read again
static async Task<int> NewsTest(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"{NewsQuestionTest.Verb}: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    LocalModelSettings local;

    try
    {
        local = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine($"{NewsQuestionTest.Verb}: {refusal.Message}");

        return 1;
    }

    var test = new NewsQuestionTest(LmStudioReadingFeed.Live(local), local, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot);

    if (Argument(args, "--load") is { } file)
    {
        var (loaded, answer) = await test.LoadAsync(file);

        (loaded ? Console.Out : Console.Error).WriteLine(answer);

        return loaded ? 0 : 1;
    }

    var (result, said) = await test.RunAsync();

    (result is null ? Console.Error : Console.Out).WriteLine(said);

    return result is null ? 1 : 0;
}

// The study of what the news before a buy said of our own finished trades, one step a start: drawn, the earlier tickers looked up by
// hand kept, every trade read on the operator's word, and all of it written to a file; then the big winners the same way.
// see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
static async Task<int> NewsStudy(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"{TradeNewsStudy.Verb}: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    LocalModelSettings local;

    try
    {
        local = LocalLane.Settings(configuration);
    }
    catch (InvalidOperationException refusal)
    {
        Console.Error.WriteLine($"{TradeNewsStudy.Verb}: {refusal.Message}");

        return 1;
    }

    var stated = configuration[EodhdBulkPriceFeed.BaseAddressKey];
    var news = EodhdNameNewsFeed.Live(
        string.IsNullOrWhiteSpace(stated) ? EodhdBulkPriceFeed.DefaultBaseAddress : stated,
        new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty),
        cut: (from, to) => [(from, to)]);
    var study = new TradeNewsStudy(news, () => news.Attempts, LmStudioReadingFeed.Live(local), local, SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.DataRoot);

    var (well, said) = args.Skip(1).ToArray() switch
    {
        ["--draw", var folder] => await study.DrawAsync(folder),
        ["--tickers", var file] => await study.TickersAsync(file),
        ["--read", "--word"] => await study.ReadAsync(),
        ["--write", var file] => await study.WriteAsync(file),
        ["--winners"] => await study.WinnersAsync(Console.WriteLine),
        ["--write-winners", var file] => await study.WriteWinnersAsync(file),
        _ => (false, $"{TradeNewsStudy.Verb}: it takes '--draw <folder>', '--tickers <file>', '--read --word' on the operator's word, '--write <file>', '--winners' once every trade is read, or '--write-winners <file>'."),
    };

    (well ? Console.Out : Console.Error).WriteLine(said);

    return well ? 0 : 1;
}

// The store copied into the copies' folder, as tools/backup runs it on its schedule or by hand: it waits while a night
// or a drain holds the store, and for the labeller where '--after-labeller' says to, then copies under the drain's
// lock, lets it go, opens and reads the copy and keeps the newest two.
// see: The store is copied by a scheduled run of its own holding the drain's lock for the copy alone, and the oldest beyond two is removed once the new copy is opened and read
static async Task<int> BackupRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (args.Skip(1).FirstOrDefault(flag => flag != EquityBrief.Worker.Backup.StoreBackup.AfterTheLabeller) is { } unknown)
    {
        Console.Error.WriteLine($"backup: '{unknown}' is not a flag this verb takes; it takes '{EquityBrief.Worker.Backup.StoreBackup.AfterTheLabeller}' alone.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"backup: no store at '{store.DatabaseFile}', so there is nothing to copy.");

        return 1;
    }

    var outcome = await new EquityBrief.Worker.Backup.StoreBackup(
        SystemClock.ForUnitedStatesSessions(),
        store.DataRoot,
        store.DatabaseFile,
        StoreCopies.Folder(configuration[StoreCopies.FolderKey], store.DataRoot),
        NewsLane.Limits(configuration).TimeLimit).RunAsync(args.Contains(EquityBrief.Worker.Backup.StoreBackup.AfterTheLabeller));

    Console.WriteLine("backup: " + outcome.Detail);

    return outcome.Outcome == EquityBrief.Worker.Backup.StoreBackup.Copied ? 0 : 1;
}

// The read-only copy of the site on Cloudflare Pages: written through the read surface built beside this worker, read by
// its check, its report written beside the copy's folder, and uploaded only with the flag. The two Cloudflare settings
// are read from the configuration, which reads the secrets file, and handed to the upload alone.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
static async Task<int> PublishSiteVerb(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    if (args.Skip(1).FirstOrDefault(flag => flag != EquityBrief.Core.Cloudflare.PublishedSite.Upload && flag != EquityBrief.Core.Cloudflare.PublishedSite.ReachedOnly) is { } unknown)
    {
        Console.Error.WriteLine($"publish-site: '{unknown}' is not a flag this verb takes; it takes '{EquityBrief.Core.Cloudflare.PublishedSite.Upload}' and '{EquityBrief.Core.Cloudflare.PublishedSite.ReachedOnly}' alone.");

        return 1;
    }

    string?[] secrets = [Path.Combine(AppContext.BaseDirectory, "appsettings.Secrets.json"), Environment.GetEnvironmentVariable(NightBuild.SecretsFileVariable)];
    string?[] roots = [store.DataRoot, Path.GetDirectoryName(store.DataRoot), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.GetTempPath()];

    return await new EquityBrief.Worker.Cloudflare.SitePublisher(
        store.DataRoot,
        AppContext.BaseDirectory,
        [.. secrets.OfType<string>().Where(file => file.Length > 0)],
        [.. roots.OfType<string>().Where(root => root.Length > 0)],
        clock: SystemClock.ForUnitedStatesSessions()).RunAsync(
            args.Contains(EquityBrief.Core.Cloudflare.PublishedSite.Upload),
            configuration[EquityBrief.Core.Cloudflare.PublishedSite.TokenKey],
            configuration[EquityBrief.Core.Cloudflare.PublishedSite.AccountKey],
            line => Console.WriteLine("publish-site: " + line),
            args.Contains(EquityBrief.Core.Cloudflare.PublishedSite.ReachedOnly));
}

// The articles of the last days stored at once, one dated query a day, for the names the index holds, run by hand on
// the operator's word so the labeller's window is full from its first night rather than filling over a month.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
static async Task<int> NewsFill(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    IClock clock = SystemClock.ForUnitedStatesSessions();
    var index = Argument(args, "--index") ?? "GSPC";

    if (!int.TryParse(Argument(args, "--days") ?? string.Empty, NumberStyles.None, CultureInfo.InvariantCulture, out var days) || days < 1)
    {
        Console.Error.WriteLine("news-fill: '--days <n>' names how many days back to store, a whole number above zero.");

        return 1;
    }

    if (!File.Exists(store.DatabaseFile))
    {
        Console.Error.WriteLine($"news-fill: no store at '{store.DatabaseFile}'.");

        return 1;
    }

    var wantsLive = args.Contains("--live");
    var wantsFixture = Argument(args, "--fixture") is not null;

    if (wantsLive && wantsFixture)
    {
        Console.Error.WriteLine("news-fill: '--live' and '--fixture' were both given. A fill runs against one source.");

        return 1;
    }

    NightFeeds feeds;

    try
    {
        feeds = NightFeeds.Resolve(
            wantsLive ? NightFeeds.LiveSource : wantsFixture ? NightFeeds.FixtureSource : configuration[NightFeeds.SourceKey],
            Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey],
            configuration[EodhdBulkPriceFeed.BaseAddressKey],
            configuration[ProviderCredentials.ApiKeyName]);
    }
    catch (Exception refusal) when (refusal is InvalidOperationException or DirectoryNotFoundException)
    {
        Console.Error.WriteLine("news-fill: " + refusal.Message);

        return 1;
    }

    var runId = FormattableString.Invariant($"news-fill-{clock.UtcNow:yyyyMMddTHHmmssZ}");
    var counter = new NewsPulseCounter(feeds.News, clock, store.DatabaseFile);
    var today = clock.SessionDateAt(clock.UtcNow);
    var stored = 0;

    for (var back = days; back >= 1; back--)
    {
        var day = today.AddDays(-back);
        var outcome = await counter.FillAsync(index, day, runId);

        stored += outcome.ArticlesStored;
        Console.WriteLine(FormattableString.Invariant($"news-fill: {day:yyyy-MM-dd}, {outcome.Articles} article(s) over {outcome.Requests} page(s), {outcome.ArticlesStored} stored"));
    }

    Console.WriteLine(FormattableString.Invariant($"news-fill: {runId}, {stored} article(s) stored over {days} day(s), {feeds.Requests} request(s)"));

    return 0;
}

// The swing filter's shape counts, printed for the operator to rule the starting settings from. It
// opens the configured store read-only and writes nothing, and progress goes to the error stream so
// the report on the output stream is the counts alone.
// see: The swing filter's starting settings are ruled from shape counts before tonight's list switches to it
static async Task<int> FilterCountsReport(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);

    var counter = new FilterCounts(store.DatabaseFile);
    var counts = await counter.CountAsync(
        Argument(args, "--index") ?? "GSPC",
        args.Contains("--year", StringComparer.Ordinal),
        line => Console.Error.WriteLine(line));

    Console.Write(FilterCounts.Report(counts, counter.Notes));
    Console.Write(FilterCounts.ShapeReport(counter.Shapes, counter.Firings));

    return 0;
}

static int Migrate()
{
    // The configuration files sit beside the assembly; the data root they name
    // is resolved against the working directory. The secrets file is registered
    // before the environment so an environment variable still wins.
    var configuration = Configuration();

    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var outcome = MigrationRunner.Standard().Apply(store.DatabaseFile);

    Console.WriteLine($"store: {store.DatabaseFile}");

    if (outcome.Applied.Count == 0)
    {
        Console.WriteLine($"no pending migrations, schema version {outcome.To}");
    }
    else
    {
        Console.WriteLine(
            $"applied {outcome.Applied.Count} migration(s), {outcome.From} to {outcome.To}: " +
            string.Join(", ", outcome.Applied));
    }

    return 0;
}

// The dividends history run: each member an index holds today asked once for its dividends from a date, on the
// operator's command and never by a night, which fills the years before the nights began keeping them.
// see: Each dividend a member paid is kept from the night's bulk answer and from one history run, and read as the provider restated it on the day it was read
static async Task<int> DividendsRun(string[] args)
{
    var configuration = Configuration();
    var store = new StoreLocation(configuration[StoreLocation.DataRootKey] ?? string.Empty);
    var source = args.Contains("--live") ? NightFeeds.LiveSource
        : Argument(args, "--fixture") is not null ? NightFeeds.FixtureSource
        : configuration[NightFeeds.SourceKey];
    var fixture = Argument(args, "--fixture") ?? configuration[NightFeeds.FixtureKey];
    var address = configuration[EodhdBulkPriceFeed.BaseAddressKey];

    return await EquityBrief.Worker.Dividends.DividendKeeper.RunAsync(
        args,
        () => FeedSource.Resolve<IDividendHistoryFeed>(
            source,
            fixture,
            RecordedDividendHistoryFeed.FromFolder,
            () => EodhdCorporateActionFeed.Live(
                string.IsNullOrWhiteSpace(address) ? EodhdBulkPriceFeed.DefaultBaseAddress : address,
                new ProviderCredentials(configuration[ProviderCredentials.ApiKeyName] ?? string.Empty)),
            "a dividends history run"),
        SystemClock.ForUnitedStatesSessions(),
        store.DatabaseFile,
        Console.Out,
        Console.Error);
}
