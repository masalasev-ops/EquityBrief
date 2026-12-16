using System.Globalization;
using System.Net;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The Run page's board: a row the night with the night's own page beneath it, a row each other scheduled job, each morning
// notice, the newest picks proof, the newest sweeps of the main pages and of every page, and the scheduler's own read, each saying in plain words what
// happened, what it found and what is next, the rows needing a look first; each opens in place to its detail.
// see: The Run page opens on one board of everything that runs or checks with the rows needing a look first, and each banner opens its row
public static class StatusScreen
{
    public const string NightKey = "night";

    public const string ProofKey = "proof";

    // The sweep of every page's row and the sweep of the main pages', each the newest of its own.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public const string SweepKey = "sweep";

    public const string MainSweepKey = "sweep-main";

    public static string SweepKeyOf(string reach) => reach == SiteSweepResult.MainPages ? MainSweepKey : SweepKey;

    public const string SchedulerKey = "scheduler";

    public const string ShortChecksKey = "checks-short";

    public const string ShortChecksWhat = "The session's checks of every order and trade";

    // Where the Run page leaves the night it read for the board's row of it.
    public const string NightItem = "status-board-night";

    // The scheduled task of the night, whose row the night's own row takes the place of.
    public const string NightTask = "EquityBrief nightly";

    public const string NightWhat = "The night: prices, readings, plans and orders";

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
        IReadOnlyList<ShortCheck>? shortChecks = null)
    {
        var rows = new List<StatusRow>();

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

        foreach (var notice in notices)
        {
            rows.Add(new StatusRow(notice.Kind, notice.Opening, "This morning", notice.Says, "Said here until it is done", true, "<p>" + WebUtility.HtmlEncode(notice.Opening + " " + notice.Says) + "</p>"));
        }

        var nightTask = (Next: (string?)null, Warns: false, Detail: string.Empty);

        if (schedule is not null)
        {
            foreach (var task in ScheduledTasks.Rows(schedule, now, zone).Select(row => ScheduleScreen.View(row, now, zone)))
            {
                var last = task.CameTo.Length == 0 ? task.LastRun : task.LastRun + ", " + task.CameTo;
                var warns = task.Warns || task.CameTo.StartsWith("ended in an error", StringComparison.Ordinal);
                var detail = "<p>" + WebUtility.HtmlEncode($"Its task in the computer's scheduler is {task.Name}. {task.Says}. Last run: {last}. Next run: {task.Next}.") + "</p>";

                if (drawn is not null && task.Name == NightTask)
                {
                    nightTask = (task.Next, warns, detail);

                    continue;
                }

                rows.Add(new StatusRow("task-" + Slug(task.Name), task.Words, task.LastRun, task.Warns ? task.Says : task.CameTo.Length == 0 ? task.Says : Capitalised(task.CameTo), task.Next, warns, detail));
            }
        }

        IReadOnlyList<(string Key, string Found, string Html)> parts = [];

        if (drawn is not null)
        {
            var night = drawn.Night;
            var failed = night is not null && MarkRenderer.NightTone(night.State) == "fail";
            var (rest, lifted) = MarkRenderer.BoardParts(drawn.Page);
            var last = night is null ? "Not run yet" : "Night of " + night.Session.ToString("d MMM", CultureInfo.InvariantCulture);

            parts = lifted;

            rows.Add(new StatusRow(
                NightKey,
                NightWhat,
                last,
                night is null ? "No night is stored yet" : MarkRenderer.NightHeadline(night) + (night.State == NightStates.Finished ? Minutes(night.Seconds) : string.Empty),
                nightTask.Next ?? "The next trading day's evening",
                failed || nightTask.Warns,
                nightTask.Detail + rest));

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

        rows.AddRange(SiteSweepResult.Reaches.Select(reach => SweepRow(sweeps, reach, sweepMergedSince)));

        rows.Add(new StatusRow(
            SchedulerKey,
            "The computer's scheduler, read as each job starts",
            schedule is null ? "Not read yet" : OffPeakScreen.Stated(schedule.ReadAt, now, zone),
            schedule is null ? "Not read yet" : string.Create(CultureInfo.InvariantCulture, $"{ScheduledTasks.Rows(schedule, now, zone).Count} jobs read"),
            "As the next job starts",
            false,
            ScheduleScreen.Card(schedule, now, zone)));

        // Each other part beneath the row it belongs to: the monthly run's card under its job, the reports under the off-peak
        // run that writes them, the local model's runs under its morning job and the pages' times under the sweep.
        // see: The Run page shows its board alone and each section opens in place under the row it belongs to
        foreach (var (key, _, html) in parts.Where(part => part.Key is not (MarkRenderer.PricesPart or MarkRenderer.VariantsPart)))
        {
            var under = key switch
            {
                MarkRenderer.MonthlyPart => "task-" + Slug("EquityBrief monthly"),
                MarkRenderer.ReportsPart => "task-" + Slug("EquityBrief offpeak"),
                MarkRenderer.LocalModelPart => "task-" + Slug("EquityBrief localrun early"),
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
    static StatusRow SweepRow(IReadOnlyList<SiteSweepResult> sweeps, string reach, IReadOnlyDictionary<SiteSweepResult, string>? mergedSince)
    {
        SiteSweepResult[] own = [.. sweeps.Where(sweep => sweep.Reach == reach).OrderByDescending(sweep => sweep.WorkedAt)];
        var main = reach == SiteSweepResult.MainPages;
        var (key, next, card) = (SweepKeyOf(reach), main ? "After the next night" : "On Sunday evening", MarkRenderer.SweepCard(own, reach, mergedSince));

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
            + MarkRenderer.BoardPart(MarkRenderer.VariantsPart, MarkRenderer.WaitingVariants(waiting), waiting.Count == 0 ? null : Counted(waiting.Count, "variant walked every night", "variants walked every night"));
    }

    static string Counted(int count, string one, string many) => string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");

    public const string PricesWhat = "The night's prices: members missing, splits and the symbol list";

    public const string VariantsWhat = "Variants walked in the background, waiting for a slot";

    // The row a banner opens: the first needing a look, or the board's top where none does.
    public static string FirstNeedingALook(IReadOnlyList<StatusRow> rows) =>
        rows.FirstOrDefault(row => row.Warns)?.Key ?? rows.FirstOrDefault()?.Key ?? SweepKey;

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
}
