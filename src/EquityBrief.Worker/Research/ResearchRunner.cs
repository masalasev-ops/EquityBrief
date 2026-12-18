using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Components;
using EquityBrief.Core.Facts;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Research;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Facts;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Worker.Research;

// What an open asked of a pass.
//
// `PaidForLocal` is the page's option to have the paid model write the local lane's
// sections, which section 18 offers where the local model is unavailable or cannot
// hold a section: for this pass the local lane is empty and every section is paid.
//
// `AtPeak` is the operator's Write now press confirmed inside a peak window: the industry's
// pass the report waits on is written at the peak price too, rather than refused until it ends.
//
// `Section` is the name page's ask for one section the checker left out to be written again
// alone on the local model: the pass writes that section alone, makes no paid call, refreshes
// no theme, moves nothing to the paid path and is held to no day.
public sealed record ResearchPassRequest(bool Refresh = false, bool PaidForLocal = false, bool AtPeak = false, string? Section = null);

public sealed record ResearchPassOutcome(
    string Ticker,
    DateOnly AsOf,
    string Outcome,
    ResearchState State,
    IReadOnlyList<string> Warranted,
    IReadOnlyList<WrittenSection> Written,
    IReadOnlyList<UnwrittenSection> NotWritten,
    int Fetched,
    int Admitted,
    string? Reason,
    IReadOnlyList<string>? LeftForThePaidPath = null,
    string? Alone = null);

// The research runner. One pass for one name, when the name is opened and asked.
//
// It decides nothing a component already decides. The staleness judge says whether
// the stored research stands; the prose writer writes the local lane; the spend cap
// makes every paid call and refuses one that would pass a cap; the claim checker
// moves every section a pass wrote. What the runner owns is the order, the documents,
// and what each lane is handed: it fetches the name's own filing and its own news,
// tests every document as it arrives and stores it with the verdict, and hands each
// section the documents code picks for it.
// see: Everything expensive happens when a name is opened
// see: The model never fetches; components fetch and hand it documents
// see: A research pass reads a name's news from the last three months alone, inside each stored move and since the company's own filing, and hands each section the documents code picks from it
// see: Every paid call is made through the spend cap, which holds each paid job's model
//
// One pass, one run id, however many rounds it takes. A section refused on its first
// draft is written once more inside the same pass, and figure 12.2's short version is
// written after the sections it summarises have been checked, so a pass runs up to
// three rounds of writing and checking, each stage of each round a row of its own
// under the one run. Opening a name twice runs one pass, because the second open finds
// every section it would write already written today.
//
// The industry cycle is not one of the name's own sections. It is the theme's, written once
// for the industry the index names the member in and read by every member of it, so where
// the name's cycle is missing or stale the pass has the theme research runner refresh the
// theme first, and a theme that could not be refreshed leaves the cycle named as not written
// with its reason and every other section written.
// see: Industry research is per theme, not per name
// see: A theme is the industry the index names for a member, and one theme pass serves every member it names
public sealed class ResearchRunner(
    StalenessJudge judge,
    Func<IReadOnlyList<string>, ProseWriter> writerFor,
    SpendCap cap,
    ClaimChecker checker,
    ThemeResearchRunner themes,
    IFilingsArchiveFeed archive,
    INameNewsFeed news,
    IReadOnlyList<string> localLane,
    IClock clock,
    string databaseFile,
    SectionModels? models = null) : IComponent
{
    // Each paid section's cap, the job's own for every section the research job's map names no profile for.
    readonly SectionModels sectionModels = models ?? new SectionModels(cap);

    public static ComponentAccess Access => new(
        Stores:
        [
            new StoreTouch(Store.Membership, Touch.Read),
            new StoreTouch(Store.Facts, Touch.Read),
            new StoreTouch(Store.Fundamentals, Touch.Read),
            new StoreTouch(Store.Company, Touch.Read),
            new StoreTouch(Store.Ladder, Touch.Read),
            new StoreTouch(Store.ResearchSection, Touch.Read | Touch.Insert),
            new StoreTouch(Store.ThemeSection, Touch.Read),
            new StoreTouch(Store.SourceDocument, Touch.Read | Touch.Insert),
            new StoreTouch(Store.RunLog, Touch.Read | Touch.Insert),
        ],
        Feeds: [Feed.FilingsArchive, Feed.News]);

    public const string Stage = "research";

    // What a pass came to, which the run log's outcome column holds and the name page
    // reads back.
    public const string Written = "ok";
    public const string NotWarranted = "not warranted";
    public const string Unavailable = "unavailable";
    public const string Paused = "paused";
    public const string NoFactsFile = "no facts file";
    public const string AlreadyRunning = "already running";

    // A pass the research job's settings refused before it started: a profile naming a key
    // the secrets file does not hold, or one nothing can price. Nothing is fetched and no
    // model is asked, and no other profile answers instead.
    // see: A paid model is one interface with an implementation per wire format, and a job never falls back from the profile it names
    public const string Unconfigured = "unconfigured";

    // What a pass for such a name did, which is the sentence the name page reads.
    // see: A pass for a name with no facts file refreshes its industry's theme and says so
    public const string NoFactsFileReason =
        "no facts file is stored for the name on or before today, so nothing of the name's own was written";

    // The reasons the industry cycle is not written, stated once so the run log and the
    // page say them the same way.
    public const string NoIndustry = "the index names no industry for the name, and a theme is an industry";
    public const string ThemeNotRefreshed = "the theme could not be refreshed: ";

    // Why a plain open on the day a pass ran starts nothing.
    public const string RanToday = "a research pass for this name already ran today, and opening it again writes nothing until a later day or a rewrite";

    // Why a regenerate on the day a pass wrote the name's own sections starts nothing.
    // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
    public const string RegeneratedToday = "a report for this name was already written today, and a report is regenerated once a day";

    // Why a section asked for alone that is not one of the name's own sections starts nothing.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    public const string NotOwnSection = "the section asked for alone is not one of the name's own sections, so nothing was written";

    // The window a document a pass keeps may be dated inside, which is the stored year: a
    // move's cause rests on a document inside that move, and no stored move is older than the
    // bars kept. The news a pass asks for is narrower, the windows the rule hands a section
    // from, which 6.11 found a large company's year needed.
    // see: The bar store holds one year for every night's work, and the history pulled beside it is read by measurements and the name and chart pages' figures alone
    public const int WindowYears = 1;

    // The rounds a pass runs, each a stage suffix on the rows its components write.
    public const string SecondRound = "round 2";
    public const string ThirdRound = "round 3";

    public static string Round(int number) => "round " + number.ToString(CultureInfo.InvariantCulture);

    // The suffix a second ask of one section carries on the run log, after the round it was
    // asked in.
    public const string AskedAgainSuffix = "asked again";

    public static string AskedAgain(string? round) => round is null ? AskedAgainSuffix : round + ", " + AskedAgainSuffix;

    const string FactsFor = @"
        SELECT payload, session_date FROM facts
        WHERE ticker = $ticker AND session_date <= $as_of AND payload != ''
        ORDER BY session_date DESC
        LIMIT 1;
    ";

    const string NewestFilingDay = "SELECT filing_date FROM fundamentals WHERE ticker = $ticker ORDER BY filing_date DESC LIMIT 1;";

    const string NewestFiling = @"
        SELECT payload FROM fundamentals
        WHERE ticker = $ticker
        ORDER BY filing_date DESC
        LIMIT 1;
    ";

    // The company's own filer, as its newest quarters fetch names it from the SEC's ticker file.
    const string CompanyFilerOf = "SELECT cik FROM company WHERE ticker = $ticker AND cik IS NOT NULL ORDER BY fetched_at DESC LIMIT 1;";

    const string NewestVersions = @"
        SELECT r.section, r.version, r.as_of, r.status, r.reject_reason, r.prose, r.source_ids, r.parts
        FROM research_section r
        WHERE r.ticker = $ticker
          AND r.version = (SELECT MAX(s.version) FROM research_section s WHERE s.ticker = r.ticker AND s.section = r.section);
    ";

    // The industry the index last named for the member, which is the theme its cycle is
    // read under, and its sector, whose sites the theme's search adds to the list's.
    const string IndustryFor = @"
        SELECT industry, sector FROM membership
        WHERE ticker = $ticker AND industry IS NOT NULL
        ORDER BY observed_at DESC
        LIMIT 1;
    ";

    // The theme's newest industry cycle, which is what the name's cycle is judged by.
    const string NewestThemeCycle = @"
        SELECT version, as_of, status, reject_reason, prose
        FROM theme_section
        WHERE theme = $theme AND section = $section
        ORDER BY version DESC
        LIMIT 1;
    ";

    // A pass for this name that ran to the end on this session. The name is inside the
    // detail rather than in a column, so it is read with the store's own JSON function,
    // and a detail that is not JSON is passed over, since other stages write a sentence.
    // A pass the model could not be reached for on a call of the report's own did not run
    // to the end, whatever else it wrote: a trial's or a review's call is no part of it. Asked
    // for a regenerate, only a pass that wrote some of the name's own sections counts, its
    // industry's cycle being its theme pass's. A pass that wrote one section asked for alone
    // is no report and never counts.
    // see: A regenerate on the day a report was written writes only the sections that report left out, and a report the connection cut is not the day's
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
    const string RanOnSession = @"
        SELECT COUNT(*) FROM run_log AS ran
        WHERE ran.stage = $stage
          AND ran.outcome = $written
          AND CASE WHEN json_valid(ran.detail) THEN json_extract(ran.detail, '$.ticker') END = $ticker
          AND CASE WHEN json_valid(ran.detail) THEN json_extract(ran.detail, '$.asOf') END = $as_of
          AND ($own = 0 OR json_array_length(json_extract(ran.detail, '$.written')) > 0)
          AND CASE WHEN json_valid(ran.detail) THEN json_extract(ran.detail, '$.alone') END IS NULL
          AND NOT EXISTS (
              SELECT 1 FROM run_log AS asked
              WHERE asked.run_id = ran.run_id
                AND substr(asked.stage, 1, length($call)) = $call
                AND asked.outcome = $unreachable
                AND instr(asked.stage, $trial) = 0
                AND instr(asked.stage, $review) = 0);
    ";

    const string InsertDocument = @"
        INSERT INTO source_document (id, url, title, published_on, fetched_at, body, admissibility)
        VALUES ($id, $url, $title, $published_on, $fetched_at, $body, $admissibility)
        ON CONFLICT (id) DO NOTHING;
    ";

    const string StoredDocument = @"
        SELECT id, url, title, published_on, fetched_at, body, admissibility
        FROM source_document
        WHERE id = $id;
    ";

    const string InsertSection = @"
        INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason, parts)
        VALUES ($ticker, $section, $version, $as_of, $model, 'pending', $prose, $source_ids, NULL, $parts);
    ";

    const string DocumentsHeld = @"
        SELECT COUNT(*) FROM source_document;
    ";

    const string PaidSectionsHeld = @"
        SELECT COUNT(*) FROM research_section WHERE ticker = $ticker AND model = $model;
    ";

    const string AppendRun = @"
        INSERT INTO run_log (
            run_id, stage, started_at, ended_at, outcome,
            rows_written, model_calls, network_requests, spend, detail)
        VALUES (
            $run_id, $stage, $started_at, $ended_at, $outcome,
            $rows_written, 0, $network_requests, '0', $detail);
    ";

    public async Task<ResearchPassOutcome> RunAsync(
        string ticker,
        string runId,
        ResearchPassRequest? asked = null,
        CancellationToken cancellation = default)
    {
        asked ??= new ResearchPassRequest();

        var startedAt = clock.UtcNow;
        var asOf = clock.SessionDateAt(startedAt);

        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        // One pass a name at a time. A second press while a pass runs is refused by
        // name rather than run beside it, because two passes over one name would each
        // ask for the same sections and pay for both.
        await using var held = Hold(ticker);

        if (held is null)
        {
            return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, AlreadyRunning, ResearchState.Missing, [], "a pass for this name is already running"), 0, 0, cancellation);
        }

        var verdict = await judge.JudgeAsync(ticker, asked.Refresh, runId, cancellation);

        // A plain open on the day a pass for the name ran to the end starts nothing. The
        // rule below makes a second open free only where every section the first pass
        // warranted got a row, and a section that pass found nothing to write from has
        // none, so a second open would fetch the year's news and the release again to
        // find the same nothing. A pass the cap paused or the model did not answer did
        // not run to the end, nor did one the model could not be reached for on a section,
        // and the page's two explicit asks run because each asks for something the first
        // pass did not do.
        // see: A name opened again on the day its research pass ran starts no second pass unless the page asks for one
        //
        // A regenerate is the one ask that is held to the day as well: it rewrites every section
        // with the paid model, so a second on the same day would pay for the same report twice.
        // On the day a report was written, a regenerate writes the sections that report left out
        // and nothing it wrote, so the second pays only for what the first did not buy, and where
        // it left nothing out the regenerate starts nothing. A pass that wrote none of the name's
        // own sections wrote no report, as a night's pass refreshing only its industry does, and
        // spends no regenerate; a plain open after it still starts nothing.
        // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
        // see: A regenerate on the day a report was written writes only the sections that report left out, and a report the connection cut is not the day's
        // A section asked for alone is held to no day: neither a report written today nor a regenerate stops it.
        // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
        var newest = await NewestAsync(connection, ticker, cancellation);
        var ranToday = asked.Section is null && (asked.Refresh
            ? await RanTodayAsync(connection, ticker, asOf, ownSections: true, cancellation)
            : !asked.PaidForLocal && await RanTodayAsync(connection, ticker, asOf, ownSections: false, cancellation));
        var fillLeftOut = ranToday && asked.Refresh && newest.Values.Any(one => one.Status == ClaimChecker.Fallback && one.AsOf == asOf);

        if (ranToday && !fillLeftOut)
        {
            return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, NotWarranted, verdict.State, [], asked.Refresh ? RegeneratedToday : RanToday), 0, 0, cancellation);
        }

        var (industry, sector) = await IndustryAsync(connection, ticker, cancellation);

        // Which of the name's sections a verdict makes due, and whether the theme it is read under wants a refresh.
        async Task<(List<string> Warranted, bool ThemeWanted, List<UnwrittenSection> NotWritten)> WarrantAsync(StalenessVerdict verdict)
        {
            var notWritten = new List<UnwrittenSection>();
            var warranted = new List<string>();
            var themeWanted = false;

            foreach (var section in ClaimRules.Sections)
            {
                // A section asked for alone is the one section the pass writes, and the industry cycle, the theme's and not
                // the name's, is never asked for alone.
                if (asked.Section is { } alone)
                {
                    if (string.Equals(section, alone, StringComparison.Ordinal) && !string.Equals(section, ClaimRules.CycleSection, StringComparison.Ordinal))
                    {
                        warranted.Add(section);
                    }

                    continue;
                }

                // The industry cycle is judged by the theme's newest version, and it is never one
                // of the name's own sections: a theme written today by another member of the
                // industry is not bought again.
                if (string.Equals(section, ClaimRules.CycleSection, StringComparison.Ordinal))
                {
                    if (industry is null)
                    {
                        notWritten.Add(new UnwrittenSection(section, NoIndustry));
                    }
                    else if (ThemeWarranted(await NewestThemeAsync(connection, industry, cancellation), verdict, asOf))
                    {
                        themeWanted = true;
                    }

                    continue;
                }

                if (Warranted(section, newest.GetValueOrDefault(section), verdict, asOf, fillLeftOut))
                {
                    warranted.Add(section);
                }
            }

            return (warranted, themeWanted, notWritten);
        }

        var (warranted, themeWanted, notWritten) = await WarrantAsync(verdict);

        // Before a plain open decides nothing is due, it looks at the stock's own news and filings since its report was
        // written, from the providers the pass reads its documents from, and judges them by the same triggers: a look it
        // cannot read writes nothing and says it could not tell, and one that fires a trigger makes its sections due.
        // see: A research pass looks at a stock's own news and filings since its report before it decides the report is not due
        if (warranted.Count == 0 && !themeWanted && asked.Section is null)
        {
            var report = verdict.WrittenAsOf ?? asOf;
            var (looked, failed) = await LookAsync(connection, ticker, report, asOf, cancellation);

            if (looked is null)
            {
                return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, ReportLook.CouldNotTell, verdict.State, [], failed, notWritten), 0, news.Requests + archive.Requests, cancellation);
            }

            verdict = await judge.AgainAsync(ticker, looked, cancellation);
            (warranted, themeWanted, notWritten) = await WarrantAsync(verdict);

            if (warranted.Count == 0 && !themeWanted)
            {
                return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, NotWarranted, verdict.State, [], ReportLook.NothingNew(report, clock.UtcNow, clock.SessionZone), notWritten), 0, news.Requests + archive.Requests, cancellation);
            }
        }

        if (warranted.Count == 0 && !themeWanted)
        {
            return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, NotWarranted, verdict.State, [], asked.Section is null ? verdict.Line : NotOwnSection, notWritten), 0, 0, cancellation);
        }

        // What the pass's row says it warranted, in figure 12.2's order: the name's own
        // sections, and the cycle where the theme it is read under wanted a refresh.
        IReadOnlyList<string> recorded = themeWanted
            ? [.. ClaimRules.Sections.Where(section => section == ClaimRules.CycleSection || warranted.Contains(section, StringComparer.Ordinal))]
            : warranted;

        // A section asked for alone is written by the local model whatever lane it is written in otherwise.
        List<string> local = asked.Section is not null
            ? [.. warranted]
            : asked.PaidForLocal ? [] : warranted.Where(section => localLane.Contains(section, StringComparer.Ordinal)).ToList();
        var paid = warranted.Except(local, StringComparer.Ordinal).ToList();

        // A pass whose paid lane has work asks whether the research model answers before
        // it fetches anything, and does not start where it does not. That includes the
        // theme, which is part of the pass.
        // see: A research pass does not start where the research model does not answer
        // Each profile the paid sections are written by is asked, the cycle's among them where the theme is wanted.
        // see: Research names a profile per section as well as per job, and a Claude profile states its thinking
        if (paid.Count > 0 && await UnreachableAsync(themeWanted ? [.. paid, ClaimRules.CycleSection] : paid, cancellation) is { } unreachable)
        {
            return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, Unavailable, verdict.State, recorded, unreachable, notWritten), 0, sectionModels.Probes, cancellation);
        }

        // The theme next, where that is what went stale, and before the name's own documents,
        // so a name's other sections do not wait on a theme that fails: a theme that could not
        // be refreshed leaves its record as it was and the name's cycle named as not written
        // with why. Its probes and its search are on its own row, not this one.
        // see: Industry research is per theme, not per name
        var themeProbes = 0;

        if (themeWanted)
        {
            var probesBefore = sectionModels.Probes;
            var themed = await themes.RunAsync(industry!, runId, cancellation, sector, asked.AtPeak);

            themeProbes = sectionModels.Probes - probesBefore;

            var stands = await NewestThemeAsync(connection, industry!, cancellation);

            if (stands is not { Status: ClaimChecker.Accepted } || stands.AsOf != asOf)
            {
                notWritten.Add(new UnwrittenSection(ClaimRules.CycleSection, ThemeNotRefreshed + ThemeReason(themed, stands, asOf)));
            }

            if (warranted.Count == 0)
            {
                return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, Written, verdict.State, recorded, null, notWritten), 0, sectionModels.Probes - themeProbes, cancellation);
            }
        }

        // A name the night computed no facts file for writes nothing of its own, and its theme
        // is still refreshed where the cycle wanted it, since the theme is the industry's and
        // every member reads it. What the pass did is said rather than left to be inferred: the
        // row states that nothing of the name's own was written and whether the industry's cycle
        // was refreshed, which is what the name page reads.
        // see: A pass for a name with no facts file refreshes its industry's theme and says so
        var (facts, night) = await FactsAsync(connection, ticker, asOf, cancellation);

        if (facts is null)
        {
            var reason = NoFactsFileReason + (themeWanted
                ? notWritten.Any(line => line.Section == ClaimRules.CycleSection)
                    ? ", and its industry's cycle could not be refreshed"
                    : ", and the pass refreshed its industry's cycle, which every name in that industry reads"
                : string.Empty);

            return await RecordAsync(connection, runId, startedAt, Outcome(ticker, asOf, NoFactsFile, verdict.State, recorded, reason, notWritten), 0, sectionModels.Probes - themeProbes, cancellation);
        }

        var documentsBefore = await CountAsync(connection, DocumentsHeld, null, null, cancellation);
        var paidBefore = await PaidHeldAsync(connection, ticker, cancellation);

        // ---- the documents ----

        var from = asOf.AddYears(-WindowYears);
        var fetched = new List<(FetchedDocument Document, int Symbols)>();
        var unread = new List<string>();

        // The company's own filing first, because the news the sections built across the
        // evidence are handed is the news published since it.
        string? ownFiling = null;
        (FetchedDocument Document, int Symbols)? filing = null;

        // And the release before it, which what management said is read against and no other section is handed.
        // see: What management said is written from the newest and the previous results releases, and a quotation in any section appears word for word in a document it cites
        string? previousFiling = null;
        (FetchedDocument Document, int Symbols)? previous = null;

        var filer = await CikAsync(connection, ticker, cancellation);

        if (filer.Cik is { } cik)
        {
            try
            {
                var filings = await archive.FilingsAsync(ticker, cik, cancellation);

                // A release older than the row's own filing by more than the limit is another filing's, and no section is handed it.
                // see: A part filed more than 200 days before the page's own filing is neither drawn nor handed to a writer, and a fetch takes the filer the SEC names
                var ownFiled = await NewestFiledOnAsync(connection, ticker, cancellation);

                bool Old(EquityBrief.Core.Providers.FiledRelease read) => ownFiled is { } on && EquityBrief.Core.Report.OldFilings.TooOld(read.FiledOn, on);

                if (filings.Release is { } tooOld && Old(tooOld))
                {
                    unread.Add("filings archive: " + EquityBrief.Core.Report.OldFilings.Why("the newest results release it holds was filed on", tooOld.FiledOn, ownFiled!.Value));
                }
                else if (filings.Release is { } release)
                {
                    filing = (
                        new FetchedDocument(DocumentChannel.FilingsArchive, release.Url, "Results release, " + release.Document, release.FiledOn, release.Text),
                        Evidence.OwnFiling);
                    ownFiling = SourceDocuments.Id(release.Url);

                    if (await archive.PreviousReleaseAsync(ticker, cik, filings.Results, cancellation) is { } earlierRelease && !Old(earlierRelease))
                    {
                        previous = (
                            new FetchedDocument(DocumentChannel.FilingsArchive, earlierRelease.Url, "Previous results release, " + earlierRelease.Document, earlierRelease.FiledOn, earlierRelease.Text),
                            Evidence.OwnFiling);
                        previousFiling = SourceDocuments.Id(earlierRelease.Url);
                    }
                }
            }
            catch (ProviderRefusal refused)
            {
                unread.Add("filings archive: " + refused.Message);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                unread.Add("filings archive: the archive did not answer in time on any try");
            }
        }
        else
        {
            unread.Add("filings archive: " + (filer.OtherFiler ?? "no CIK is stored for the name, which the fundamentals fetch writes"));
        }

        // The news inside each stored move and since the filing, overlapping spans once, and
        // never the stored year, asked a month at a time: a month the provider has more of than a
        // query reads, or does not answer in time on any try, is named as unread and the others,
        // the same window's among them, are still read.
        // see: A research pass reads a name's news from the last three months alone, inside each stored move and since the company's own filing, and hands each section the documents code picks from it
        // see: A name's news is asked of the provider a month at a time, and a month it does not answer in time is read as unread
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var (articles, newsUnread) = await NewsWindows.ReadAsync(news, ticker, NewsWindows.For(MoveWindows.In(facts), filing?.Document.PublishedOn, asOf), cancellation);

        unread.AddRange(newsUnread);

        foreach (var article in articles)
        {
            if (seen.Add(article.Url))
            {
                fetched.Add((
                    new FetchedDocument(DocumentChannel.NewsFeed, article.Url, article.Title, DateOnly.FromDateTime(article.Published.UtcDateTime), article.Text),
                    Math.Max(1, article.Symbols.Count)));
            }
        }

        if (filing is { } own)
        {
            fetched.Add(own);
        }

        if (previous is { } earlier)
        {
            fetched.Add(earlier);
        }

        var intake = SourceDocuments.Of([.. fetched.Select(one => one.Document)], from, asOf, startedAt);
        var evidence = new List<EvidenceDocument>();

        // Whether each document's title names the company, by the name the facts file carries.
        // see: A research pass reads a name's news from the last three months alone, inside each stored move and since the company's own filing, and hands each section the documents code picks from it
        var company = facts.FirstOrDefault(fact => fact.Name == FactsAssembler.CompanyName)?.Value;

        // Every document the pass fetched is stored in one write. Stored one to a write,
        // each costs a disk sync, and a pass's thousands of them hold the store for minutes
        // on a spinning disk and leave another writer no turn.
        // see: A writer waits up to ten minutes for another, and a pass stores what it fetched in one write
        await using (var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellation))
        {
            for (var index = 0; index < intake.Rows.Count; index++)
            {
                evidence.Add(new EvidenceDocument(
                    await StoreAsync(connection, transaction, intake.Rows[index], cancellation),
                    fetched[index].Symbols,
                    Evidence.NamesTheCompany(intake.Rows[index].Title, ticker, company)));
            }

            await transaction.CommitAsync(cancellation);
        }

        var handed = Evidence.ForSections(facts, evidence, ownFiling, previousFiling);
        var written = new List<WrittenSection>();
        var leftForThePaidPath = new List<string>();

        // ---- round one: every section but the two written last ----

        var firstLocal = local.Where(section => !ClaimRules.IsWrittenLast(section)).ToArray();

        if (firstLocal.Length > 0)
        {
            var prose = await writerFor(firstLocal).WriteAsync(ticker, handed, runId, cancellation: cancellation);

            written.AddRange(prose.Written);

            foreach (var left in prose.NotWritten)
            {
                // A section the machine cannot hold is left for the paid path, in this
                // pass, which is what section 18 says happens to it. The writer's own
                // row names the section and the reason; this pass writes it. A section
                // asked for alone is never moved to the paid path and stays left out.
                if (left.Reason.StartsWith(ProseWriter.CannotHold, StringComparison.Ordinal) && asked.Section is null)
                {
                    paid.Add(left.Section);
                    local.Remove(left.Section);
                    leftForThePaidPath.Add(left.Section);
                }
                else
                {
                    notWritten.Add(left);
                }
            }
        }

        var stopped = await PaidAsync(connection, ticker, asOf, night, facts!, handed, [.. paid.Where(section => !ClaimRules.IsWrittenLast(section))], null, runId, null, written, notWritten, cancellation);
        var paused = stopped is not null;

        if (written.Count > 0)
        {
            await checker.RunAsync(runId, cancellation: cancellation);
        }

        // ---- the rounds after: every section the checker refused asked again, to its last retry ----

        // The checker leaves a section out at its last retry, so a section still refused is one with a retry left.
        // see: A retry names each thing the check refused, and a section refused on its third retry is left out
        for (var round = 2; !paused && round <= 1 + checker.RetriesAllowed; round++)
        {
            var before = await NewestAsync(connection, ticker, cancellation);

            bool Refused(string section) =>
                !ClaimRules.IsWrittenLast(section)
                && before.GetValueOrDefault(section) is { Status: ClaimChecker.Rejected } refused
                && refused.AsOf == asOf;

            var againLocal = local.Where(Refused).ToArray();
            var againPaid = paid.Where(Refused).ToArray();

            if (againLocal.Length == 0 && againPaid.Length == 0)
            {
                break;
            }

            var named = Round(round);
            var beforeRound = written.Count;

            if (againLocal.Length > 0)
            {
                var prose = await writerFor(againLocal).WriteAsync(ticker, handed, runId, named, cancellation);

                written.AddRange(prose.Written);
                notWritten.AddRange(prose.NotWritten);
            }

            if (againPaid.Length > 0)
            {
                stopped = await PaidAsync(connection, ticker, asOf, night, facts!, handed, againPaid, before, runId, named, written, notWritten, cancellation);
                paused = stopped is not null;
            }

            if (written.Count > beforeRound)
            {
                await checker.RunAsync(runId, named, cancellation);
            }
        }

        // ---- the two written last: the short version and the headline, from the claims accepted ----

        // Asked after every other section's last retry, from the claims the checker accepted in each and the plan's own
        // in words, numbered; each a round of its own with its retries after it, the first in the round after the others'
        // last.
        // see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted
        var last = warranted.Where(ClaimRules.IsWrittenLast).ToArray();

        if (!paused && last.Length > 0)
        {
            var claims = AcceptedClaims.Of(Accepted(await NewestAsync(connection, ticker, cancellation)), facts!, await PlanAsync(connection, ticker, night, cancellation));

            if (!AcceptedClaims.AnyWritten(claims))
            {
                notWritten.AddRange(last.Select(section => new UnwrittenSection(section, ProseWriter.NoClaimAccepted)));
            }
            else
            {
                var first = 2 + checker.RetriesAllowed;

                for (var round = first; !paused && round <= first + checker.RetriesAllowed; round++)
                {
                    var before = await NewestAsync(connection, ticker, cancellation);

                    bool Due(string section) =>
                        last.Contains(section, StringComparer.Ordinal)
                        && (round == first || before.GetValueOrDefault(section) is { Status: ClaimChecker.Rejected } refused && refused.AsOf == asOf);

                    var dueLocal = local.Where(Due).ToArray();
                    var duePaid = paid.Where(Due).ToArray();

                    if (dueLocal.Length == 0 && duePaid.Length == 0)
                    {
                        break;
                    }

                    var named = Round(round);
                    var beforeRound = written.Count;

                    if (dueLocal.Length > 0)
                    {
                        var prose = await writerFor(dueLocal).WriteAsync(ticker, handed, runId, named, cancellation, claims);

                        written.AddRange(prose.Written);
                        notWritten.AddRange(prose.NotWritten);
                    }

                    if (duePaid.Length > 0)
                    {
                        stopped = await WrittenLastAsync(connection, ticker, asOf, night, facts!, claims, duePaid, round == first ? null : before, runId, named, written, notWritten, cancellation);
                        paused = stopped is not null;
                    }

                    if (written.Count > beforeRound)
                    {
                        await checker.RunAsync(runId, named, cancellation);
                    }
                }
            }
        }

        // A cap that stopped the paid lane stopped every paid section after it, the short
        // version included where the pass never reached it, and each is named with the line.
        if (stopped is not null)
        {
            foreach (var section in paid.Where(section =>
                !written.Any(one => one.Section == section) && !notWritten.Any(one => one.Section == section)))
            {
                notWritten.Add(new UnwrittenSection(section, stopped));
            }
        }

        // A section asked for alone that the local model could not be reached for came to nothing the pass could write, so
        // the pass is unavailable with the local model's reason, as a pass is whose paid model does not answer.
        // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
        var unreached = asked.Section is { } sought
            ? notWritten.FirstOrDefault(line => line.Section == sought && line.Reason.StartsWith(ProseWriter.Unavailable, StringComparison.Ordinal))?.Reason
            : null;

        var outcome = new ResearchPassOutcome(
            ticker,
            asOf,
            paused ? Paused : unreached is not null ? Unavailable : Written,
            verdict.State,
            recorded,
            written,
            notWritten,
            intake.Rows.Count,
            intake.Admitted.Count,
            unreached ?? (unread.Count == 0 ? null : string.Join("; ", unread)),
            leftForThePaidPath,
            asked.Section);

        // Measured off the store: the documents this pass stored and the sections the
        // paid lane inserted. The prose writer's rows are on its own row.
        var rows = await CountAsync(connection, DocumentsHeld, null, null, cancellation) - documentsBefore
            + await PaidHeldAsync(connection, ticker, cancellation) - paidBefore;

        return await RecordAsync(connection, runId, startedAt, outcome, rows, news.Requests + archive.Requests + sectionModels.Probes - themeProbes, cancellation, intake.Detail);
    }

    // Whether this pass writes a section, from its newest version and the judge's
    // verdict. A section waiting on the checker, accepted today, or left out today is
    // not written again today, so a second open of a name costs nothing; an accepted
    // section is written again where the judge names it stale; anything refused, or
    // left out on an earlier day, or never written, is written. A regenerate on the day
    // a report was written writes the sections left out today as well.
    // see: A regenerate on the day a report was written writes only the sections that report left out, and a report the connection cut is not the day's
    public static bool Warranted(string section, SectionStanding? newest, StalenessVerdict verdict, DateOnly asOf, bool fillLeftOut = false) =>
        newest switch
        {
            null => true,
            { Status: ClaimChecker.Pending } => false,
            { Status: ClaimChecker.Accepted } accepted => accepted.AsOf != asOf
                && verdict.StaleSections.Contains(section, StringComparer.Ordinal),
            { Status: ClaimChecker.Fallback } left => left.AsOf != asOf || fillLeftOut,
            _ => true,
        };

    static bool Warranted(string section, Newest? newest, StalenessVerdict verdict, DateOnly asOf, bool fillLeftOut) =>
        Warranted(section, newest is null ? null : new SectionStanding(section, newest.AsOf, newest.Status), verdict, asOf, fillLeftOut);

    // Whether a name's pass refreshes its theme, by the rule its own sections are judged by
    // with one difference. The judge's triggers are the name's, and the theme is not one of
    // the name's rows, so an accepted theme stands until a trigger the judge fired for this
    // name is dated after the theme was written: a new filing, a passed earnings date or a
    // news spike of the name's since then, or a rewrite asked for. A name opened for the
    // first time fires nothing and reads the theme its industry already has.
    static bool ThemeWarranted(Newest? theme, StalenessVerdict verdict, DateOnly asOf) =>
        theme switch
        {
            null => true,
            { Status: ClaimChecker.Pending } => false,
            { Status: ClaimChecker.Accepted } accepted => accepted.AsOf != asOf && verdict.Fired.Any(fired => fired.Since > accepted.AsOf),
            { Status: ClaimChecker.Fallback } left => left.AsOf != asOf,
            _ => true,
        };

    // The sections the checker has accepted, in figure 12.2's order, less the two written from them.
    static IReadOnlyList<(string Section, string Prose)> Accepted(IReadOnlyDictionary<string, Newest> newest) =>
    [
        .. ClaimRules.Sections
            .Where(section => !ClaimRules.IsWrittenLast(section)
                && newest.GetValueOrDefault(section) is { Status: ClaimChecker.Accepted, Prose.Length: > 0 })
            .Select(section => (section, newest[section].Prose)),
    ];

    // The plan the ladder stored for the name on the night its facts are from, or none where it stored none.
    const string PlanFor = @"
        SELECT plan FROM ladder
        WHERE ticker = $ticker AND as_of = $night;
    ";

    static async Task<string?> PlanAsync(SqliteConnection connection, string ticker, DateOnly night, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = PlanFor;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$night", night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return await command.ExecuteScalarAsync(cancellation) as string;
    }

    // The paid lane for the two written last: each asked from the numbered claims through its own cap, its retry told
    // what the draft before it was refused for, and stored with the claims it was handed and no document.
    // see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted
    async Task<string?> WrittenLastAsync(
        SqliteConnection connection,
        string ticker,
        DateOnly asOf,
        DateOnly night,
        IReadOnlyList<Fact> facts,
        IReadOnlyList<Claim> claims,
        IReadOnlyList<string> sections,
        IReadOnlyDictionary<string, Newest>? refusedIn,
        string runId,
        string round,
        List<WrittenSection> written,
        List<UnwrittenSection> notWritten,
        CancellationToken cancellation)
    {
        for (var at = 0; at < sections.Count; at++)
        {
            var section = sections[at];
            var sectionCap = sectionModels.For(section);
            var newest = (await NewestAsync(connection, ticker, cancellation)).GetValueOrDefault(section);
            var version = (newest?.Version ?? 0) + 1;

            var refused = refusedIn?.GetValueOrDefault(section) is { Status: ClaimChecker.Rejected } inThisPass ? inThisPass : null;
            var retry = refused is null ? null : RetryBrief.For(section, refused.Prose, facts, [], night, refused.Reason, refused.Parts);

            var request = SectionPrompt.ClaimsRequest(sectionCap.Model, ticker, section, claims, facts, retry);
            var call = await sectionCap.AskAsync(request, runId, round, cancellation);

            // see: An answer that comes back empty or cut short is asked for once more
            if (call.Unusable)
            {
                call = await sectionCap.AskAsync(request, runId, AskedAgain(round), cancellation);
            }

            if (call.Paused)
            {
                foreach (var stopped in sections.Skip(at))
                {
                    notWritten.Add(new UnwrittenSection(stopped, call.Verdict.Line));
                }

                return call.Verdict.Line;
            }

            if (call.Answer is not { } answer)
            {
                notWritten.Add(new UnwrittenSection(section, call.Unusable ? ProseWriter.NoUsableAnswer : call.Failure ?? "the research model returned nothing"));

                continue;
            }

            await InsertAsync(connection, ticker, section, version, asOf, sectionCap.Model, answer.Text, [], cancellation, AcceptedClaims.Stored(claims));
            written.Add(new WrittenSection(section, version, sectionCap.Model, retry is not null));
        }

        return null;
    }

    // The paid lane for a set of sections. The cap's line where a cap stopped it, in which
    // case every section it had not reached is named as not written with that line.
    async Task<string?> PaidAsync(
        SqliteConnection connection,
        string ticker,
        DateOnly asOf,
        DateOnly night,
        IReadOnlyList<Fact> facts,
        IReadOnlyDictionary<string, IReadOnlyList<StoredDocument>> handed,
        IReadOnlyList<string> sections,
        IReadOnlyDictionary<string, Newest>? refusedIn,
        string runId,
        string? round,
        List<WrittenSection> written,
        List<UnwrittenSection> notWritten,
        CancellationToken cancellation)
    {
        for (var at = 0; at < sections.Count; at++)
        {
            var section = sections[at];
            var given = handed.TryGetValue(section, out var documents) ? documents : [];

            // The section's own profile, through its own cap.
            // see: Research names a profile per section as well as per job, and a Claude profile states its thinking
            var sectionCap = sectionModels.For(section);

            if (given.Count == 0)
            {
                notWritten.Add(new UnwrittenSection(section, ProseWriter.NothingHanded));

                continue;
            }

            var admitted = given.Where(document => document.Admitted).ToArray();

            // A cause with no admitted document inside any move has nothing a sentence could
            // rest on, which code knows before a call is paid for, as the prose writer knows it.
            // see: A cause of a move rests only on a document published inside that move
            if (string.Equals(section, ClaimRules.CauseSection, StringComparison.Ordinal)
                && admitted.Length > 0
                && SectionPrompt.MovesWithDocuments(facts, [.. admitted.Select(document => PromptDocument.From(document))]).Count == 0)
            {
                notWritten.Add(new UnwrittenSection(section, ProseWriter.NoDocumentInsideAMove));

                continue;
            }

            var newest = (await NewestAsync(connection, ticker, cancellation)).GetValueOrDefault(section);
            var version = (newest?.Version ?? 0) + 1;

            // The retry names each thing the draft before it was refused for, read again over the facts file
            // and the source list it was checked against, the documents this pass handed the section. A draft
            // refused on the same day by an earlier pass is a draft before it too, since the checker reads
            // this one as its retry.
            // see: A retry names each thing the check refused, and a section refused on its third retry is left out
            var refused = refusedIn?.GetValueOrDefault(section) is { Status: ClaimChecker.Rejected } inThisPass
                ? inThisPass
                : newest is { Status: ClaimChecker.Rejected } earlier && earlier.AsOf == asOf ? earlier : null;
            var retry = refused is null
                ? null
                : RetryBrief.For(section, refused.Prose, facts, Resolved(refused.SourceIds, given), night, refused.Reason, refused.Parts);

            // Nothing admitted: inserted empty, citing what was handed, so the checker
            // leaves it out saying no admissible source was found and no call is paid for.
            if (admitted.Length == 0)
            {
                await InsertAsync(connection, ticker, section, version, asOf, sectionCap.Model, string.Empty, [.. given.Select(document => document.Id)], cancellation);
                written.Add(new WrittenSection(section, version, sectionCap.Model, retry is not null));

                continue;
            }

            var request = SectionPrompt.PaidRequest(
                sectionCap.Model,
                ticker,
                section,
                facts,
                [.. admitted.Select(document => PromptDocument.From(document))],
                retry,
                night);

            var call = await sectionCap.AskAsync(request, runId, round, cancellation);

            // An answer that arrived empty or cut short is asked for once more, under a stage of
            // its own so both calls and what each cost stand on the run log.
            // see: An answer that comes back empty or cut short is asked for once more
            if (call.Unusable)
            {
                call = await sectionCap.AskAsync(request, runId, AskedAgain(round), cancellation);
            }

            if (call.Paused)
            {
                foreach (var stopped in sections.Skip(at))
                {
                    notWritten.Add(new UnwrittenSection(stopped, call.Verdict.Line));
                }

                return call.Verdict.Line;
            }

            if (call.Answer is not { } answer)
            {
                notWritten.Add(new UnwrittenSection(section, call.Unusable ? ProseWriter.NoUsableAnswer : call.Failure ?? "the research model returned nothing"));

                continue;
            }

            await InsertAsync(connection, ticker, section, version, asOf, sectionCap.Model, answer.Text, request.DocumentIds, cancellation);
            written.Add(new WrittenSection(section, version, sectionCap.Model, retry is not null));
        }

        return null;
    }

    // A lock held for as long as the pass runs, and released when the process ends
    // however it ends, because an open handle is what holds it rather than a file
    // someone has to remember to delete. Beside the store, since that is the one place
    // every process asking about this store can find. The file goes with the handle, so
    // a name researched once leaves no file behind; an open refused never removes the
    // holder's, since the removal is set only on the handle that won.
    FileStream? Hold(string ticker)
    {
        var path = databaseFile + ".research-" + ticker.ToUpperInvariant() + ".lock";

        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        }
        catch (Exception busy) when (busy is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static ResearchPassOutcome Outcome(
        string ticker,
        DateOnly asOf,
        string outcome,
        ResearchState state,
        IReadOnlyList<string> warranted,
        string? reason,
        IReadOnlyList<UnwrittenSection>? notWritten = null) =>
        new(ticker, asOf, outcome, state, warranted, [], notWritten ?? [], 0, 0, reason);

    async Task<ResearchPassOutcome> RecordAsync(
        SqliteConnection connection,
        string runId,
        DateTimeOffset startedAt,
        ResearchPassOutcome outcome,
        long rows,
        int requests,
        CancellationToken cancellation,
        string? documents = null)
    {
        await using var record = connection.CreateCommand();

        record.CommandText = AppendRun;
        record.Parameters.AddWithValue("$run_id", runId);
        record.Parameters.AddWithValue("$stage", Stage);
        record.Parameters.AddWithValue("$started_at", Instant(startedAt));
        record.Parameters.AddWithValue("$ended_at", Instant(clock.UtcNow));
        record.Parameters.AddWithValue("$outcome", outcome.Outcome);
        record.Parameters.AddWithValue("$rows_written", rows);
        record.Parameters.AddWithValue("$network_requests", requests);
        record.Parameters.AddWithValue("$detail", Detail(outcome, documents));

        await record.ExecuteNonQueryAsync(cancellation);

        return outcome;
    }

    // The row a pass the research job's settings refused writes, under the run the pass would
    // have had, with the plain line saying which profile and which key. It is the pass's own
    // row, so the drain settles the request under it and the name page and the run page read
    // it as they read any pass's.
    public static async Task RefusedBySettingsAsync(
        IClock clock,
        string databaseFile,
        string ticker,
        string runId,
        string reason,
        CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);
        await using var record = connection.CreateCommand();

        var at = clock.UtcNow;

        record.CommandText = AppendRun;
        record.Parameters.AddWithValue("$run_id", runId);
        record.Parameters.AddWithValue("$stage", Stage);
        record.Parameters.AddWithValue("$started_at", Instant(at));
        record.Parameters.AddWithValue("$ended_at", Instant(at));
        record.Parameters.AddWithValue("$outcome", Unconfigured);
        record.Parameters.AddWithValue("$rows_written", 0);
        record.Parameters.AddWithValue("$network_requests", 0);
        record.Parameters.AddWithValue(
            "$detail",
            Detail(Outcome(ticker, clock.SessionDateAt(at), Unconfigured, ResearchState.Missing, [], reason)));

        await record.ExecuteNonQueryAsync(cancellation);
    }

    // The run log's detail, as JSON, which is what lets the name page say for one name
    // what its newest pass did and why a section is not there.
    public static string Detail(ResearchPassOutcome outcome, string? documents = null) =>
        JsonSerializer.Serialize(new
        {
            ticker = outcome.Ticker,
            asOf = outcome.AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            outcome = outcome.Outcome,
            state = outcome.State.ToString().ToLowerInvariant(),
            reason = outcome.Reason,
            warranted = outcome.Warranted,
            written = outcome.Written.Select(section => new { section = section.Section, version = section.Version, model = section.Model, retry = section.Retry }),
            notWritten = outcome.NotWritten.Select(section => new { section = section.Section, reason = section.Reason }),
            leftForThePaidPath = outcome.LeftForThePaidPath ?? [],
            alone = outcome.Alone,
            fetched = outcome.Fetched,
            admitted = outcome.Admitted,
            documents,
        });

    async Task<StoredDocument> StoreAsync(SqliteConnection connection, SqliteTransaction transaction, StoredDocument row, CancellationToken cancellation)
    {
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = InsertDocument;
            insert.Parameters.AddWithValue("$id", row.Id);
            insert.Parameters.AddWithValue("$url", row.Url);
            insert.Parameters.AddWithValue("$title", row.Title);
            insert.Parameters.AddWithValue("$published_on", row.PublishedOn is { } on ? on.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
            insert.Parameters.AddWithValue("$fetched_at", Instant(row.FetchedAt));
            insert.Parameters.AddWithValue("$body", (object?)row.Body ?? DBNull.Value);
            insert.Parameters.AddWithValue("$admissibility", row.Admissibility);

            await insert.ExecuteNonQueryAsync(cancellation);
        }

        // The row as stored, which is the verdict taken the first time the address was
        // fetched where an earlier pass stored it, and this pass's where it did not.
        await using var read = connection.CreateCommand();

        read.Transaction = transaction;
        read.CommandText = StoredDocument;
        read.Parameters.AddWithValue("$id", row.Id);

        await using var reader = await read.ExecuteReaderAsync(cancellation);

        await reader.ReadAsync(cancellation);

        return new StoredDocument(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : DateOnly.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.GetString(6));
    }

    async Task InsertAsync(
        SqliteConnection connection,
        string ticker,
        string section,
        int version,
        DateOnly asOf,
        string model,
        string prose,
        IReadOnlyList<string> sources,
        CancellationToken cancellation,
        string? claims = null)
    {
        // The risks come back as fields, stored beside the prose code composes from them, and the two written last beside
        // the claims they were handed.
        // see: Each risk is returned as fields and confirmed by a listed fact or an event of one kind, and no two risks share either
        var (stored, parts) = RiskFields.IsRisks(section) && prose.Length > 0 ? RiskFields.FromAnswer(prose) : (prose, claims);

        await using var insert = connection.CreateCommand();

        insert.CommandText = InsertSection;
        insert.Parameters.AddWithValue("$ticker", ticker);
        insert.Parameters.AddWithValue("$section", section);
        insert.Parameters.AddWithValue("$version", version);
        insert.Parameters.AddWithValue("$as_of", asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        insert.Parameters.AddWithValue("$model", model);
        insert.Parameters.AddWithValue("$prose", stored);
        insert.Parameters.AddWithValue("$source_ids", JsonSerializer.Serialize(sources));
        insert.Parameters.AddWithValue("$parts", (object?)parts ?? DBNull.Value);

        await insert.ExecuteNonQueryAsync(cancellation);
    }

    sealed record Newest(int Version, DateOnly AsOf, string Status, string? Reason, string Prose, string SourceIds = "[]", string? Parts = null);

    // A stored source list as the documents a pass handed, in the list's order, with none where an id is
    // not among them, as the checker reads an id the store does not hold.
    internal static IReadOnlyList<StoredDocument?> Resolved(string sourceIds, IReadOnlyList<StoredDocument> handed)
    {
        IReadOnlyList<string> ids;

        try
        {
            ids = JsonSerializer.Deserialize<string[]>(sourceIds) ?? [];
        }
        catch (JsonException)
        {
            ids = [];
        }

        return [.. ids.Select(id => handed.FirstOrDefault(document => string.Equals(document.Id, id, StringComparison.Ordinal)))];
    }

    static async Task<IReadOnlyDictionary<string, Newest>> NewestAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestVersions;
        command.Parameters.AddWithValue("$ticker", ticker);

        var newest = new Dictionary<string, Newest>(StringComparer.Ordinal);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        while (await reader.ReadAsync(cancellation))
        {
            newest[reader.GetString(0)] = new Newest(
                reader.GetInt32(1),
                DateOnly.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7));
        }

        return newest;
    }

    static async Task<(string? Industry, string? Sector)> IndustryAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = IndustryFor;
        command.Parameters.AddWithValue("$ticker", ticker);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation) ? (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)) : (null, null);
    }

    static async Task<Newest?> NewestThemeAsync(SqliteConnection connection, string theme, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestThemeCycle;
        command.Parameters.AddWithValue("$theme", theme);
        command.Parameters.AddWithValue("$section", ClaimRules.CycleSection);

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation)
            ? new Newest(
                reader.GetInt32(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4))
            : null;
    }

    // Why a theme pass left the cycle unwritten: what it could not write and why, else the
    // checker's reason where today's draft was refused, else why the pass did not run.
    static string ThemeReason(ThemePassOutcome themed, Newest? newest, DateOnly asOf) =>
        themed.NotWritten.FirstOrDefault()?.Reason
        ?? (newest is { Status: ClaimChecker.Fallback or ClaimChecker.Rejected } refused && refused.AsOf == asOf ? refused.Reason : null)
        ?? themed.Reason
        ?? "the theme's industry cycle was not accepted today";

    static async Task<(IReadOnlyList<Fact>? Facts, DateOnly Night)> FactsAsync(SqliteConnection connection, string ticker, DateOnly asOf, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = FactsFor;
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$as_of", asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        await using var reader = await command.ExecuteReaderAsync(cancellation);

        return await reader.ReadAsync(cancellation)
            ? (FactsFile.Read(reader.GetString(0)), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture))
            : (null, asOf);
    }

    // Whether a pass for the name ran to the end on the day the clock reads now and wrote some of its own sections, which
    // a regenerate is asked before it fetches the company's figures, so one that will start nothing costs nothing.
    // see: Deciding not to spend must not cost anything
    public static async Task<bool> WrittenTodayAsync(string databaseFile, IClock clock, string ticker, CancellationToken cancellation = default)
    {
        await using var connection = new SqliteConnection(StoreConnection.For(databaseFile));
        await connection.OpenAsync(cancellation);

        return await RanTodayAsync(connection, ticker, clock.SessionDateAt(clock.UtcNow), ownSections: true, cancellation);
    }

    static async Task<bool> RanTodayAsync(SqliteConnection connection, string ticker, DateOnly asOf, bool ownSections, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = RanOnSession;
        command.Parameters.AddWithValue("$stage", Stage);
        command.Parameters.AddWithValue("$written", Written);
        command.Parameters.AddWithValue("$ticker", ticker);
        command.Parameters.AddWithValue("$as_of", asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$own", ownSections ? 1 : 0);
        command.Parameters.AddWithValue("$call", SpendCap.Stage + ": ");
        command.Parameters.AddWithValue("$unreachable", SpendCap.Unavailable);
        command.Parameters.AddWithValue("$trial", ", " + TrialCalls.Round);
        command.Parameters.AddWithValue("$review", ", " + TrialCalls.ReviewRound);

        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture) > 0;
    }

    // The stock's own filings and news since its report was written, fetched from the archive and the news provider a
    // pass reads its documents from: what they hold, or the line saying which fetch could not be read and when. An answer
    // holding no filing or no article is one the look cannot read, since an empty answer reads as a company nobody filed
    // or wrote about.
    // see: A research pass looks at a stock's own news and filings since its report before it decides the report is not due
    async Task<(ReportLooked? Looked, string? Failed)> LookAsync(SqliteConnection connection, string ticker, DateOnly report, DateOnly asOf, CancellationToken cancellation)
    {
        if ((await CikAsync(connection, ticker, cancellation)).Cik is not { } cik)
        {
            return (null, ReportLook.NoFiler(ticker, clock.UtcNow, clock.SessionZone));
        }

        DateOnly? filed;

        try
        {
            var filings = await archive.FilingsAsync(ticker, cik, cancellation);

            filed = filings.Periodic.Concat(filings.Results).Select(filing => (DateOnly?)filing.FilingDate).Max();
        }
        catch (Exception failure) when (failure is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            filed = null;
        }

        if (filed is null)
        {
            return (null, ReportLook.Failed("filings", ticker, clock.UtcNow, clock.SessionZone));
        }

        IReadOnlyList<NewsArticle> articles;

        try
        {
            var read = await NewsWindows.ReadAsync(news, ticker, ReportLook.NewsWindow(report, asOf), cancellation);

            articles = read.Unread.Count == 0 ? read.Articles : [];
        }
        catch (Exception failure) when (failure is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            articles = [];
        }

        return articles.Count == 0
            ? (null, ReportLook.Failed("news", ticker, clock.UtcNow, clock.SessionZone))
            : (new ReportLooked(filed, ReportLook.Days(articles, clock.SessionZone)), null);
    }

    // The day of the newest filing the store holds.
    static async Task<DateOnly?> NewestFiledOnAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = NewestFilingDay;
        command.Parameters.AddWithValue("$ticker", ticker);

        return await command.ExecuteScalarAsync(cancellation) is string day ? DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }

    // The company's identifier at the archive, off the newest filing the store holds; none, with why, where that filing was
    // read under a filer other than the company's own.
    // see: A stored fundamentals row read under a filer other than the company's own is not on file until its figures are fetched again
    static async Task<(string? Cik, string? OtherFiler)> CikAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        string? payload;
        string? own;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = NewestFiling;
            command.Parameters.AddWithValue("$ticker", ticker);
            payload = await command.ExecuteScalarAsync(cancellation) as string;
        }

        if (payload is null)
        {
            return (null, null);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = CompanyFilerOf;
            command.Parameters.AddWithValue("$ticker", ticker);
            own = await command.ExecuteScalarAsync(cancellation) as string;
        }

        using var parsed = JsonDocument.Parse(payload);

        if (EquityBrief.Core.Report.OtherFiler.Of(parsed.RootElement, own) is { } stored)
        {
            return (null, EquityBrief.Core.Report.OtherFiler.Why(stored, own!));
        }

        return parsed.RootElement.TryGetProperty("cik", out var cik) && cik.ValueKind == JsonValueKind.String && cik.GetString() is { Length: > 0 } value
            ? (value, null)
            : (null, null);
    }

    // The name's sections every profile of the paid lane has written, which the pass counts before and after.
    async Task<long> PaidHeldAsync(SqliteConnection connection, string ticker, CancellationToken cancellation)
    {
        var held = 0L;

        foreach (var model in sectionModels.Models)
        {
            held += await CountAsync(connection, PaidSectionsHeld, ticker, model, cancellation);
        }

        return held;
    }

    // Whether each profile a set of sections is written by answers, asked once a profile; the first that does not.
    async Task<string?> UnreachableAsync(IEnumerable<string> sections, CancellationToken cancellation)
    {
        foreach (var sectionCap in sectionModels.For(sections))
        {
            if (await sectionCap.UnreachableAsync(cancellation) is { } unreachable)
            {
                return unreachable;
            }
        }

        return null;
    }

    static async Task<long> CountAsync(SqliteConnection connection, string sql, string? ticker, string? model, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();

        command.CommandText = sql;

        if (ticker is not null)
        {
            command.Parameters.AddWithValue("$ticker", ticker);
        }

        if (model is not null)
        {
            command.Parameters.AddWithValue("$model", model);
        }

        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
    }

    static string Instant(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
