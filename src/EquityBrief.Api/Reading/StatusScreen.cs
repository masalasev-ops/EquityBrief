using System.Globalization;
using System.Net;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The Run page's board: a row the night with the night's own page beneath it, a row each other scheduled job, each morning
// notice, the newest picks proof, the newest sweeps of the main pages and of every page, and the scheduler's own read, each saying in plain words what
// happened, what it found and what is next, the rows needing a look first; each opens in place to its detail. The bar's light
// counts the rows needing a look, so every warning of the machine's is a row here and stands on no other page.
// see: The Run page opens on one board of everything that runs or checks with the rows needing a look first, and each banner opens its row
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public static class StatusScreen
{
    public const string NightKey = MarkRenderer.NightRow;

    public const string ProofKey = "proof";

    // The sweep of every page's row and the sweep of the main pages', each the newest of its own.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public const string SweepKey = "sweep";

    public const string MainSweepKey = "sweep-main";

    public static string SweepKeyOf(string reach) => reach == SiteSweepResult.MainPages ? MainSweepKey : SweepKey;

    public const string SchedulerKey = "scheduler";

    public const string NewsTestKey = "news-test";

    public const string ShortChecksKey = "checks-short";

    public const string ShortChecksWhat = "The session's checks of every order and trade";

    // Where the Run page leaves the night it read for the board's row of it.
    public const string NightItem = "status-board-night";

    // The scheduled task of the night, whose row the night's own row takes the place of.
    public const string NightTask = "EquityBrief nightly";

    // The tasks whose rows carry what their own runs left undone: the AI stock picker's failure, and the public copy's newest
    // upload; and those whose notices need no look while the operator has them paused.
    public const string PickerTask = "EquityBrief picker";

    public static string PickerKey { get; } = "task-" + Slug(PickerTask);

    public const string UploadTask = "EquityBrief publish";

    public const string StoreCopyTask = "EquityBrief backup";

    public const string OffPeakTask = ScheduledTasks.OffPeak;

    // The Sunday sweep's task, whose run ends with a failing code when it found something, which is a run that finished.
    public const string SweepTask = "EquityBrief site sweep";

    // The longest from the sweep's start to the sweep it stores: four hours waiting for the run it may not overlap, four
    // drawing, and margin.
    static readonly TimeSpan SweepSpan = TimeSpan.FromHours(10);

    // The sweep of every page the task's last run stored, the first to begin at or after its start, where it finished; none where
    // it stopped or stored nothing. A sweep begun by hand after it is that sweep's own and never this run's.
    // see: The Sunday sweep that finished ran, and its row on Run says what it found and needs a look
    static SiteSweepResult? SweptBy(ScheduledTaskView task, IReadOnlyList<SiteSweepResult> sweeps) =>
        task.Name == SweepTask && task.LastRunAt is { } began
            && sweeps.Where(sweep => sweep.Reach == SiteSweepResult.EveryPage && sweep.WorkedAt >= began && sweep.WorkedAt <= began + SweepSpan).MinBy(sweep => sweep.WorkedAt) is { Finished: true } first
            ? first
            : null;

    // What the Sunday sweep's run came to: when it ran, the nights it read and what it found over how many pages and checks.
    // see: The Sunday sweep that finished ran, and its row on Run says what it found and needs a look
    public static string SweepRan(DateTimeOffset began, SiteSweepResult swept, TimeZoneInfo zone)
    {
        var found = swept.Raised.Count;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Ran {TimeZoneInfo.ConvertTime(began, zone):ddd d MMM} at {DateWords.Clock(began)} over the nights to {swept.Night:ddd d MMM}: {(found == 0 ? "no" : found.ToString("N0", CultureInfo.InvariantCulture))} {(found == 1 ? "finding" : "findings")} over {swept.Screens:N0} pages and {swept.Assertions:N0} checks.");
    }

    public const string NightWhat = "The night: prices, readings, plans and orders";

    public const string SchedulerWhat = "The computer's scheduler, read as each job starts";

    // The night the Run page drew and the page itself, whose marked parts stand under their own rows; no row opens unless the
    // address names it.
    public sealed record NightDrawn(NightView? Night, string Page);

    public static IReadOnlyList<StatusRow> Rows(
        ScheduleRead? schedule,
        IReadOnlyList<MorningNotice> notices,
        IReadOnlyList<PicksProofResult> proofs,
        IReadOnlyList<SiteSweepResult> sweeps,
        DateTimeOffset now,
        TimeZoneInfo zone,
        NightDrawn? drawn = null,
        IReadOnlyDictionary<SiteSweepResult, string>? sweepMergedSince = null,
        IReadOnlyList<ShortCheck>? shortChecks = null,
        string? pickerFailed = null,
        (SiteUploadView Upload, DateOnly Night)? upload = null,
        NewsTestView? newsTest = null)
    {
        var rows = new List<StatusRow>();

        // A task off, gone or not started is said of Windows' scheduler alone: launchd says neither when a job ran nor when it
        // runs next, and holds one job where Windows holds several.
        var windows = schedule is { System: ScheduledTasks.Windows };
        ScheduledTaskView[] tasks = schedule is null ? [] : [.. ScheduledTasks.Rows(schedule, now, zone).Select(row => ScheduleScreen.View(row, now, zone))];

        // A check of the session that ran out of quotes, until a later day's checks ask about every stock they watch.
        // see: The session's checks may ask for 1,500 stocks a day, and a check that asks about fewer than it watches says so
        if (shortChecks is [.., var newest])
        {
            rows.Add(new StatusRow(
                ShortChecksKey,
                ShortChecksWhat,
                Capitalised(Core.Quotes.ReachChecks.Words(newest.Slot)) + " on " + newest.Day.ToString("d MMM", CultureInfo.InvariantCulture),
                newest.Words,
                "The next trading day at " + Core.Quotes.ReachChecks.Words(Core.Quotes.ReachChecks.Slots[0]),
                true,
                string.Concat(shortChecks.Select(check => "<p>" + WebUtility.HtmlEncode($"The {Core.Quotes.ReachChecks.Words(check.Slot)} check on {check.Day.ToString("d MMM", CultureInfo.InvariantCulture)}: {check.Words[..1].ToLowerInvariant()}{check.Words[1..]}. Orders waiting are asked about first, then trades with a take-profit, then those with a stop alone; a stock not asked about is read by the night, which is the record of every fill and sale.") + "</p>"))));
        }

        // What the operator's own paused task would have done is said and needs no look.
        // see: A task the operator paused reads so on the Run page and leaves the light until it is switched on
        foreach (var notice in notices)
        {
            var paused = notice.Kind switch
            {
                MorningNotices.StoreNotCopied => tasks.FirstOrDefault(task => task.Name == StoreCopyTask)?.Paused,
                MorningNotices.ReportWaits => tasks.FirstOrDefault(task => task.Name == OffPeakTask)?.Paused,
                _ => null,
            };
            var says = (paused is null ? string.Empty : $"Its task is {paused}, so this needs no look. ") + notice.Says;
            var queue = notice.Kind is MorningNotices.ReportWaits or MorningNotices.ReportRefused ? $"<p><a href=\"{SinglePageApp.QueueRoute}\">See the queue and the run's log.</a></p>" : string.Empty;

            rows.Add(new StatusRow(notice.Kind, notice.Opening, "This morning", says, "Said here until it is done", paused is null, "<p>" + WebUtility.HtmlEncode(notice.Opening + " " + says) + "</p>" + queue) { Paused = paused is not null });
        }

        var sent = upload is { } record ? record.Upload.Line(record.Night) : null;
        var unsent = upload is { } newestTry && newestTry.Upload.State(newestTry.Night) == SiteUploadView.FailedState;
        var pickerSaid = pickerFailed is null ? null : Core.Judge.PickerMorning.Line(pickerFailed.TrimEnd('.')) + ".";
        var nightTask = (Next: (string?)null, Warns: false, Paused: false, Says: (string?)null, Detail: string.Empty);

        foreach (var read in tasks)
        {
            // The Sunday sweep that finished ran, whatever it found: its findings need a look and the row opens to them, and
            // an error is kept for a run that stopped or could not finish.
            var itsSweep = SweptBy(read, sweeps);
            var task = itsSweep is null ? read : read with { CameTo = SweepRan(read.LastRunAt!.Value, itsSweep, zone) };
            var last = task.CameTo.Length == 0 ? task.LastRun : task.LastRun + ", " + task.CameTo;
            var stopped = task.CameTo.StartsWith("ended in an error", StringComparison.Ordinal);
            var findings = itsSweep is { Raised.Count: > 0 };
            var due = windows && task.Warns;
            var (failure, aside) = task.Name switch
            {
                PickerTask => (pickerSaid, null),
                UploadTask => (unsent ? sent : null, unsent ? null : sent),
                _ => ((string?)null, (string?)null),
            };
            var warns = task.Paused is null && (due || stopped || findings || failure is not null);
            // A job started as another task's run ends has no task of its own to pause, and the read before the open and the fill
            // checks share one task.
            var whose = task.After is { } before ? $"It has no task of its own in the computer's scheduler: it starts as {before} end, and {task.Name} starts those."
                : task.Follows ? $"It has no task of its own in the computer's scheduler: {task.Name} starts it as the monthly run ends."
                : task.OneTime ? $"Its task in the computer's scheduler is {task.Name}, which starts the news read and each of the day's fill checks at its own time."
                : $"Its task in the computer's scheduler is {task.Name}.";
            var detail = "<p>" + WebUtility.HtmlEncode($"{whose} {task.Says}. {(itsSweep is null ? $"Last run: {last}." : task.CameTo)} Next run: {task.Next}.") + "</p>"
                + (findings ? $"<p><a href=\"{WebUtility.HtmlEncode(MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, SweepKey))}\">See what it found</a></p>" : string.Empty)
                + (task.Follows ? string.Empty : MarkRenderer.PausePress(task, SinglePageApp.TaskPausedRoute));

            if (drawn is not null && task.Name == NightTask)
            {
                nightTask = (task.Next, warns, task.Paused is not null, task.Paused is { } held ? "is " + held : due ? "is " + Lowered(task.Says) : stopped ? task.CameTo : null, detail);

                continue;
            }

            string?[] found =
            [
                task.Paused is { } paused ? Capitalised(paused) : task.Warns ? task.Says : task.CameTo.Length == 0 ? task.Says : failure is null || !stopped ? Capitalised(task.CameTo) : null,
                failure,
                aside,
            ];

            rows.Add(new StatusRow("task-" + Slug(task.Key), task.Words, task.LastRun, Sentences(found), task.Next, warns, detail) { Paused = task.Paused is not null });
        }

        // The test of the news lines, with the stories the operator marked.
        // see: A change of the news question or its model goes live only after the marked stories are read again
        if (newsTest is not null)
        {
            rows.Add(new StatusRow(
                NewsTestKey,
                MarkRenderer.NewsTestWhat,
                newsTest.Newest is { } tested ? DateWords.Day(tested.ReadAt).ToString("d MMM", CultureInfo.InvariantCulture) : "Not run yet",
                MarkRenderer.NewsTestFound(newsTest.Newest),
                MarkRenderer.NewsTestNext,
                newsTest.Newest is { InsideTheAim: false },
                MarkRenderer.NewsTestCard(newsTest)));
        }

        // Where the scheduler has not been read the picker's failure and the upload stand as rows of their own.
        if (tasks.Length == 0 && pickerSaid is not null)
        {
            rows.Add(new StatusRow(PickerKey, "The AI stock picker", "This morning", pickerSaid, "After the next night", true, "<p>" + WebUtility.HtmlEncode(pickerSaid) + "</p>"));
        }

        if (tasks.Length == 0 && sent is not null)
        {
            rows.Add(new StatusRow("task-" + Slug(UploadTask), "The public copy's upload", "Not stated", sent, "After the next night", unsent, "<p>" + WebUtility.HtmlEncode(sent) + "</p>"));
        }

        IReadOnlyList<(string Key, string Found, string Html)> parts = [];

        if (drawn is not null)
        {
            var night = drawn.Night;
            var failed = night is not null && MarkRenderer.NightTone(night.State) == "fail";
            var (rest, lifted) = MarkRenderer.BoardParts(drawn.Page);
            var last = night is null ? "Not run yet" : "Night of " + night.Session.ToString("d MMM", CultureInfo.InvariantCulture);

            parts = lifted;

            // A night left unfinished needs a look whoever switched its task off.
            rows.Add(new StatusRow(
                NightKey,
                NightWhat,
                last,
                Sentences([night is null ? "No night is stored yet" : MarkRenderer.NightHeadline(night) + (night.State == NightStates.Finished ? Minutes(night.Seconds) : string.Empty), nightTask.Says is { } said ? "Its scheduled task " + said : null]),
                nightTask.Next ?? "The next trading day's evening",
                failed || nightTask.Warns,
                nightTask.Detail + rest) { Paused = nightTask.Paused && !failed });

            // The night's prices and the variants walked beside it, each a row of its own beside the night's.
            foreach (var (key, found, html) in parts.Where(part => part.Key is MarkRenderer.PricesPart or MarkRenderer.VariantsPart))
            {
                rows.Add(key == MarkRenderer.PricesPart
                    ? new StatusRow(key, PricesWhat, last, found.Length > 0 ? found : "Every member priced", nightTask.Next ?? "The next trading day's evening", false, html)
                    : new StatusRow(key, VariantsWhat, last, found.Length > 0 ? found : "None waiting", nightTask.Next ?? "The next trading day's evening", false, html));
            }
        }

        rows.Add(proofs.Count == 0
            ? new StatusRow(ProofKey, MarkRenderer.ProofHeading, "Not run yet", "No night's check is stored yet", "After the next night", false, MarkRenderer.ProofCard(proofs))
            : new StatusRow(ProofKey, MarkRenderer.ProofHeading, Night(proofs[0].Night), proofs[0].Warns ? proofs[0].Lead.TrimEnd(':') : "Every page matched", "After the next night", proofs[0].Warns, MarkRenderer.ProofCard(proofs)));

        // A row that needs a look stands first on the page, so what each kind of finding means is told in that row's card and behind a
        // hover in the other's.
        var told = new HashSet<string>(StringComparer.Ordinal);
        var swept = SiteSweepResult.Reaches
            .OrderBy(reach => SweepRow(sweeps, reach, sweepMergedSince, new HashSet<string>(StringComparer.Ordinal)).Warns ? 0 : 1)
            .ToArray()
            .ToDictionary(reach => reach, reach => SweepRow(sweeps, reach, sweepMergedSince, told), StringComparer.Ordinal);

        rows.AddRange(SiteSweepResult.Reaches.Select(reach => swept[reach]));

        // Nothing scheduled having started for longer than a day: the computer or its scheduler, and not one task.
        var silent = windows && now - schedule!.ReadAt > ScheduledTasks.Stale;

        rows.Add(new StatusRow(
            SchedulerKey,
            SchedulerWhat,
            schedule is null ? "Not read yet" : OffPeakScreen.Stated(schedule.ReadAt, now, zone),
            schedule is null ? "Not read yet"
                : silent ? $"No scheduled job has started for more than a day. The newest started at {OffPeakScreen.Stated(schedule.ReadAt, now, zone)}, so the computer or its scheduler may have been off since."
                : string.Create(CultureInfo.InvariantCulture, $"{tasks.Length} jobs read"),
            "As the next job starts",
            silent,
            ScheduleScreen.Card(schedule, now, zone)));

        // Each other part beneath the row it belongs to: the monthly run's card under its job, the reports under the off-peak
        // run that writes them, the local model's runs under its job and the pages' times under the sweep.
        // see: The Run page shows its board alone and each section opens in place under the row it belongs to
        foreach (var (key, _, html) in parts.Where(part => part.Key is not (MarkRenderer.PricesPart or MarkRenderer.VariantsPart)))
        {
            var under = key switch
            {
                MarkRenderer.MonthlyPart => "task-" + Slug("EquityBrief monthly"),
                MarkRenderer.ReportsPart => "task-" + Slug("EquityBrief offpeak"),
                MarkRenderer.LocalModelPart => "task-" + Slug("EquityBrief localrun"),
                MarkRenderer.PageTimesPart => SweepKey,
                MarkRenderer.ComparePart => MarkRenderer.VariantsPart,
                _ => NightKey,
            };
            var at = rows.FindIndex(row => row.Key == under);

            if (at < 0)
            {
                at = rows.FindIndex(row => row.Key == NightKey);
            }

            if (at >= 0)
            {
                rows[at] = rows[at] with { Detail = rows[at].Detail + html };
            }
        }

        return MarkRenderer.WorstFirst(rows);
    }

    // One reach's row: the newest sweep of it by when it ran, its date and how many pages it drew, what it found and what it did
    // not check, and each earlier sweep of it whose findings still stand. A sweep of the main pages whose findings a later sweep
    // of every page has answered says so and needs no look.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    static StatusRow SweepRow(IReadOnlyList<SiteSweepResult> sweeps, string reach, IReadOnlyDictionary<SiteSweepResult, string>? mergedSince, ISet<string> told)
    {
        SiteSweepResult[] own = [.. sweeps.Where(sweep => sweep.Reach == reach).OrderByDescending(sweep => sweep.WorkedAt)];
        var main = reach == SiteSweepResult.MainPages;
        var (key, next, card) = (SweepKeyOf(reach), main ? "After the next night" : "On Sunday evening", MarkRenderer.SweepCard(own, reach, mergedSince, told));

        if (own is not [var newest, ..])
        {
            return new StatusRow(key, MarkRenderer.SweepHeading(null, reach), "Not run yet", main ? "No sweep of the main pages is stored yet" : "No sweep of every page is stored yet", next, false, card);
        }

        var standing = SiteSweepResult.StandingOf(own, reach);
        var answered = standing.Count > 0 && !SiteSweepResult.Standing(sweeps).Any(sweep => sweep.Reach == reach);
        var pages = string.Create(CultureInfo.InvariantCulture, $"{newest.Screens:N0} {(newest.Screens == 1 ? "page" : "pages")}");
        string?[] found =
        [
            newest.Warns ? newest.Opening : newest.Result + ".",
            answered ? "Every page has been checked again since." : null,
            .. standing.Where(sweep => !answered && !ReferenceEquals(sweep, newest)).Select(sweep => sweep.Opening),
            newest.NotCheckedTonight,
        ];

        return new StatusRow(key, MarkRenderer.SweepHeading(newest, reach), (main ? Night(newest.Night) : newest.Ran) + ", " + pages, string.Join(" ", found.OfType<string>()), next, standing.Count > 0 && !answered, card);
    }

    // The night's prices and the variants waiting for a slot as the Run page draws them, each marked as a part of the board
    // with what its row says it found.
    public static string NightParts(
        MarkRenderer marks,
        IReadOnlyList<LateBarRow> late,
        IReadOnlyList<SplitNameRow> names,
        IReadOnlyList<SplitStepRow> steps,
        (IReadOnlyList<(string Ticker, string? Name)> Unlisted, DateOnly? ReadOn) unlisted,
        IReadOnlyList<WaitingVariantRow> waiting)
    {
        var found = new List<string>();

        if (late.Count > 0)
        {
            found.Add(Counted(late.Count, "member missing from the day file", "members missing from the day file"));
        }

        if (steps.Count > 0)
        {
            found.Add(Counted(steps.Count, "step in the prices not read as a split", "steps in the prices not read as splits"));
        }

        if (names.Count > 0)
        {
            found.Add(Counted(names.Count, "name read by the split check", "names read by the split check"));
        }

        if (unlisted.Unlisted.Count > 0)
        {
            found.Add(Counted(unlisted.Unlisted.Count, "member the symbol list names none of", "members the symbol list names none of"));
        }

        return MarkRenderer.BoardPart(MarkRenderer.PricesPart, marks.LateBars(late) + MarkRenderer.SplitNames(names) + MarkRenderer.SplitSteps(steps) + MarkRenderer.UnlistedNames(unlisted.Unlisted, unlisted.ReadOn), Capitalised(string.Join(", ", found)))
            + MarkRenderer.BoardPart(MarkRenderer.VariantsPart, MarkRenderer.WaitingVariants(waiting), waiting.Count == 0 ? null : Counted(waiting.Count, "test followed every night", "tests followed every night"));
    }

    static string Counted(int count, string one, string many) => string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");

    public const string PricesWhat = "The night's prices: members missing, splits and the symbol list";

    public const string VariantsWhat = "Tests waiting for your yes, followed each night";

    // The commit a surface built in the data root's folder of nights was built from, read off its copy's folder, which the
    // commit names; none for a build made anywhere else.
    public static string? BuildAt(string folder) =>
        System.Text.RegularExpressions.Regex.Match(folder.Replace('\\', '/'), "/" + NightBuild.CopiesFolder + "/([0-9a-f]{12})/") is { Success: true } named ? named.Groups[1].Value : null;

    // Whether a change has merged since the sweep: the build it drew against the build this surface runs, each a commit.
    public static string MergedSince(string? builtFrom, string? running, string reach = SiteSweepResult.EveryPage)
    {
        var swept = builtFrom is { Length: > 0 } && System.Text.RegularExpressions.Regex.Match(builtFrom, @"^built from ([0-9a-f]{7,40})") is { Success: true } named ? named.Groups[1].Value : null;

        if (swept is null || running is not { Length: >= 7 })
        {
            return "Whether a change has merged since this sweep is not known: " + (swept is null ? "neither it nor its night recorded the build it drew." : "this app does not record the build it runs.");
        }

        return running.StartsWith(swept, StringComparison.OrdinalIgnoreCase) || swept.StartsWith(running, StringComparison.OrdinalIgnoreCase)
            ? "No change has merged since this sweep: the app runs the build the sweep drew."
            : $"A change has merged since this sweep: it drew the build of commit {swept[..7]}, and the app now runs {running[..7]}. {(reach == SiteSweepResult.MainPages ? "The next night's sweep" : "The next sweep of every page")} says whether each group still stands.";
    }

    // The commit this surface was built from, as the build stamps it.
    public static string? Running() =>
        typeof(StatusScreen).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false) is [System.Reflection.AssemblyInformationalVersionAttribute { InformationalVersion: { } version }, ..]
        && version.IndexOf('+', StringComparison.Ordinal) is var plus and >= 0
            ? version[(plus + 1)..]
            : null;

    static string Night(DateOnly night) => "Night of " + night.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Minutes(double? seconds) => seconds is { } taken and > 0
        ? string.Create(CultureInfo.InvariantCulture, $" in {Math.Max(1, (int)Math.Round(taken / 60))} min")
        : string.Empty;

    static string Slug(string name) => string.Concat(name.ToLowerInvariant().Select(letter => char.IsLetterOrDigit(letter) ? letter : '-'));

    static string Capitalised(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    static string Lowered(string words) => words.Length == 0 ? words : char.ToLowerInvariant(words[0]) + words[1..];

    // What a row found, a lone part as it stands and several as sentences, each ended before the next begins.
    static string Sentences(IEnumerable<string?> parts)
    {
        string[] said = [.. parts.OfType<string>().Where(part => part.Length > 0)];

        return said.Length < 2 ? string.Concat(said) : string.Join(' ', said.Select(part => part.TrimEnd('.') + "."));
    }
}
