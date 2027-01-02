using System.Text.RegularExpressions;
using EquityBrief.Core.Configuration;

namespace EquityBrief.Tests.Checks;

// store-never-deleted. The operator's store is the one file this tool cannot rebuild: bars are kept a year
// and a record is read over four, so a store that is deleted takes nights with it that no provider serves
// again. Nothing here trusts a habit. Every site in the shipped source, in the scripts and in the suite that
// removes a file, moves one or writes one over whatever was there is held to a stated list, so a new one is
// a line somebody has to choose to add, and none of them names the store; and every table a migration drops
// is a stated rebuild that copies its rows across first.
// see: The operator's store is never deleted, and every site that removes a file is stated where a check holds it
public class StoreNeverDeleted
{
    // A call that removes a file or a folder, moves one, or writes one from nothing over what was there,
    // with the first thing it is handed, which is what it acts on.
    static readonly Regex Removal = new(
        @"\b(?<call>File\.(?:Delete|Move|Replace|Copy|Create|OpenWrite|WriteAll\w+)|Directory\.(?:Delete|Move))\s*\(\s*(?<on>(?:[^,()]|\((?:[^()]|\([^()]*\))*\))*)",
        RegexOptions.Compiled);

    // A stream opened so that it empties what was there.
    static readonly Regex Truncating = new(@"\bFileMode\.(?:Create|Truncate)\b", RegexOptions.Compiled);

    // A stream opened so that its file is removed when it closes, with the path it is handed.
    static readonly Regex DeletingOnClose = new(@"\bnew\s+FileStream\(\s*(?<on>[^,]+),[^\n]*\bFileOptions\.DeleteOnClose\b", RegexOptions.Compiled);

    // What a line would have to say to act on the store itself.
    static readonly string[] NamesTheStore = [StoreLocation.DatabaseFileName, "DatabaseFile", "databaseFile", "StoreLocation"];

    // What a statement would have to say to destroy a store through its own connection.
    static readonly string[] DestroysThroughSql = ["EnsureDeleted", "VACUUM INTO", "writable_schema", "DROP DATABASE"];

    internal static IReadOnlyList<string> RemovalsIn(string text, string file)
    {
        var name = Path.GetFileName(file);

        return
        [
            .. text.Split('\n').SelectMany(line =>
                Removal.Matches(line).Select(match => $"{name}: {match.Groups["call"].Value}({match.Groups["on"].Value.Trim()})")
                    .Concat(Truncating.Matches(line).Select(match => $"{name}: {match.Value}"))
                    .Concat(DeletingOnClose.Matches(line).Select(match => $"{name}: FileOptions.DeleteOnClose({match.Groups["on"].Value.Trim()})"))),
        ];
    }

    internal static IReadOnlyList<string> NamingTheStore(string text, string file) =>
    [
        .. text.Split('\n')
            .Where(line => Removal.IsMatch(line) || Truncating.IsMatch(line) || DeletingOnClose.IsMatch(line))
            .Where(line => NamesTheStore.Any(word => line.Contains(word, StringComparison.Ordinal)))
            .Select(line => $"{Path.GetFileName(file)}: {line.Trim()}"),
    ];

    static bool IsTheSuite(string file) =>
        file.Contains(Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    [Fact]
    public void EverySiteInTheShippedSourceThatRemovesOrReplacesAFileIsStatedAndNoneNamesTheStore()
    {
        var shipped = Repository.SourceFiles().Where(file => !IsTheSuite(file)).ToArray();

        // The scope, in numbers: the shipped source is hundreds of files, and a reader that found a handful
        // would be reading the wrong folder.
        Assert.True(shipped.Length >= 200, $"Read {shipped.Length} shipped source files, expected at least 200.");

        var sites = shipped
            .SelectMany(file => RemovalsIn(File.ReadAllText(file), file))
            .OrderBy(site => site, StringComparer.Ordinal)
            .ToArray();

        // Each stated with what it acts on, and none of it the store.
        //
        // AccountPlan writes the account settings to a file beside their own under the data root and moves it over
        // theirs, so a write that fails leaves the settings as they were; neither file is the store.
        // ComparisonCommand and SourceMeasurementRun write a report file into a folder the operator names, and from
        // 21.19 SearchMeasurementRun its report there and, asked, each DeepSeek request and answer into a folder of
        // the run's own beside it.
        // DrainLauncher copies the worker's build into a fresh partial folder, with no overwrite, moves the
        // finished copy into place and removes a partial or an old one, under the data root's own folder
        // of builds. FamilySweepRunner, FamilyIdeasRunner, SweepIdeasRunner, ContextIdeasRunner, HeavyweightSweepRunner and
        // WiderUniverseRunner each write a run's report and its figures into the run folder they made for them under the
        // sweep's folder, and IndexSweepRunner into the run folder it claimed there; FamilySweepRunner, HeavyweightSweepRunner
        // and IndexSweepRunner write the answer a search states beside them, as SweepRunner writes its own through `Of`.
        // From 20.3 the local run writes the reference set's releases as the model reads them, a file each named by its
        // accession, and their list into a folder the operator names; from 20.5 its comparison writes its figures into the
        // data root's folder of comparisons, a file named by its instant. MonthlyRun writes its month's report into the
        // month's folder under the loop's folder of the data root, a run again writing it over the one before. NightLock
        // writes and removes the night's lock file and its holder's name, and ResearchRunner and ThemeResearchRunner open a
        // pass's lock file beside the store, at the store's path with a name's or a theme's suffix after it, removed as
        // its handle closes. The read-only copy's own rewrite: SitePublisher removes the data root's
        // folder for the copy whole and SiteCopyCommand writes each of its files into it again, and SitePublisher writes the
        // copy's report beside that folder, and from the 23.10 correction of 2026-11-17 SiteUpload writes the record of its
        // newest upload beside it too; none of them is the store or under it. From the correction of 2026-11-26 CopyLayout
        // removes the profile of the browser it lays the copy out in, a folder of its own it made under the machine's temporary
        // folder.
        // From 23.1 HistoryEndFilings writes a filer's filing index, its older pages and its documents as the archive sent
        // them into a folder the operator names, none of them the store. From 23.3 LongScheduleFilings, LongDayFiles and
        // LongMembers write the trust's filings, the provider's day files, symbol lists and answers, the filers' indexes,
        // pages and reports and the lookup's own lists into the long history's folder the operator names, none of them the
        // store, which LongMembers writes through its own connection alone.
        // SweepPointInTime removes the scratch stores it built under the machine's temporary folder, which
        // hold nothing of the operator's. SweepRunner writes and replaces its own run folder's files, and
        // removes its own saved candidates where the history moved under them. StoreBackup, in the copies'
        // folder alone, removes an unfinished copy an earlier run left, names a finished copy by moving it from
        // its unfinished name, and removes a copy older than the newest two once each of those has opened and
        // read; the store itself it only reads, through SQLite's own backup. From the replay fix ReplayCopy writes the mark beside
        // each of a replay's two copies, in a folder outside the data root that held no copy, the store read through SQLite's
        // own backup alone. From the 24.57 correction of 2026-12-04 OffPeakLog removes the off-peak runs' own logs, files it
        // listed from the data root's folder for them, once each has ended without an error or is 30 days old. From 24.35's
        // fourth part IdeaTestRun writes the picks file the operator names on its command, never the store, to which that run
        // writes nothing. PicksProofKeeper writes the account audit's list of every breach to a file of its own under the data
        // root, never the store, which the next night's proof reads to tell a new breach from one already listed. SharedAccountTest
        // writes its pages and its trades, and SharedPicks its picks and its figures, into the shared account's folder under the data
        // root, a folder an index, a run again writing them over the ones before. TradeNewsStudy writes each of its two studies' rows
        // and figures to the file the operator names on its command, never the store.
        Assert.Equal(
            [
                "AccountPlan.cs: File.Move(next)",
                "AccountPlan.cs: File.WriteAllText(next)",
                "CheckReports.cs: File.WriteAllText(figuresFile)",
                "CheckReports.cs: File.WriteAllText(report)",
                "ComparisonCommand.cs: File.WriteAllTextAsync(Path.Combine(folder, name))",
                "ContextIdeasRunner.cs: File.WriteAllText(figures)",
                "ContextIdeasRunner.cs: File.WriteAllText(report)",
                "DrainLauncher.cs: Directory.Delete(other)",
                "DrainLauncher.cs: Directory.Delete(partial)",
                "DrainLauncher.cs: Directory.Move(partial)",
                "DrainLauncher.cs: File.Copy(file)",
                "FamilyIdeasRunner.cs: File.WriteAllText(figures)",
                "FamilyIdeasRunner.cs: File.WriteAllText(report)",
                "FamilySweepRunner.cs: File.WriteAllText(Path.Combine(folder, SweepAnswer.File))",
                "FamilySweepRunner.cs: File.WriteAllText(figures)",
                "FamilySweepRunner.cs: File.WriteAllText(report)",
                "FilingTextPull.cs: File.Move(file + \".part\")",
                "FilingTextPull.cs: File.WriteAllBytesAsync(file + \".part\")",
                "HeavyweightSweepRunner.cs: File.WriteAllText(Path.Combine(folder, Core.Sweep.SweepAnswer.File))",
                "HeavyweightSweepRunner.cs: File.WriteAllText(figures)",
                "HeavyweightSweepRunner.cs: File.WriteAllText(report)",
                "HistoryEndFilings.cs: File.WriteAllTextAsync(Path.Combine(documents, FilerFilings.DocumentFile(filing)))",
                "HistoryEndFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, IndexFile))",
                "HistoryEndFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, page))",
                "IdeaTestRun.cs: File.WriteAllLinesAsync(PicksFile)",
                "IndexSweepRunner.cs: File.WriteAllText(Path.Combine(folder, FiguresFile))",
                "IndexSweepRunner.cs: File.WriteAllText(Path.Combine(folder, SweepAnswer.File))",
                "IndexSweepRunner.cs: File.WriteAllText(report)",
                "LateBarReadings.cs: Directory.Delete(scratchRoot)",
                "LocalComparison.cs: File.WriteAllTextAsync(Path.Combine(folder, name))",
                "LocalRun.Probes.cs: File.WriteAllLinesAsync(Path.Combine(folder, \"sample.txt\"))",
                "LocalRun.Probes.cs: File.WriteAllTextAsync(Path.Combine(folder, accession + \".txt\"))",
                "LongDayFiles.cs: File.WriteAllTextAsync(Path.Combine(days, FormattableString.Invariant($\"{day:yyyy-MM-dd}.json\")))",
                "LongDayFiles.cs: File.WriteAllTextAsync(Path.Combine(folder, file))",
                "LongFactPull.cs: File.Move(file + \".part\")",
                "LongFactPull.cs: File.WriteAllBytesAsync(file + \".part\")",
                "LongMembers.cs: File.WriteAllTextAsync(Path.Combine(folder, ChecksFile))",
                "LongMembers.cs: File.WriteAllTextAsync(Path.Combine(folder, ChosenFile))",
                "LongMembers.cs: File.WriteAllTextAsync(Path.Combine(folder, FiledFile))",
                "LongMembers.cs: File.WriteAllTextAsync(documentFile)",
                "LongMembers.cs: File.WriteAllTextAsync(file)",
                "LongMembers.cs: File.WriteAllTextAsync(file)",
                "LongMembers.cs: File.WriteAllTextAsync(file)",
                "LongMembers.cs: File.WriteAllTextAsync(file)",
                "LongPricePull.cs: File.Move(file + \".part\")",
                "LongPricePull.cs: File.WriteAllTextAsync(Path.Combine(folder, AgainFile))",
                "LongPricePull.cs: File.WriteAllTextAsync(Path.Combine(folder, CodesFile))",
                "LongPricePull.cs: File.WriteAllTextAsync(Path.Combine(folder, FilersFile))",
                "LongPricePull.cs: File.WriteAllTextAsync(file + \".part\")",
                "LongScheduleFilings.cs: File.WriteAllBytesAsync(file)",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, \"submissions.json\"))",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, FormattableString.Invariant($\"list-{fund}-{form}-{start}.xml\")))",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, TickersFile))",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(Path.Combine(folder, page))",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(Path.Combine(kept, filing.Accession + \"-\" + IndexFile))",
                "LongScheduleFilings.cs: File.WriteAllTextAsync(file)",
                "MonthlyRun.cs: File.WriteAllText(report)",
                "NightLock.cs: File.Delete(holder)",
                "NightLock.cs: File.WriteAllText(holder)",
                "NightLock.cs: FileOptions.DeleteOnClose(path)",
                "OffPeakLog.cs: File.Delete(earlier)",
                "PageBrowser.cs: Directory.Delete(profile)",
                "PicksProofKeeper.cs: File.WriteAllTextAsync(audited)",
                "Program.cs: File.WriteAllText(keptProof)",
                "Program.cs: File.WriteAllText(keptResult)",
                "Program.cs: File.WriteAllText(keptSweep)",
                "ReplayCopy.cs: File.WriteAllTextAsync(newMark)",
                "ReplayCopy.cs: File.WriteAllTextAsync(oldMark)",
                "ResearchRunner.cs: FileOptions.DeleteOnClose(path)",
                "RunningWork.cs: FileOptions.DeleteOnClose(path)",
                "SearchMeasurementRun.cs: File.WriteAllTextAsync(Path.Combine(folder, name))",
                "SearchMeasurementRun.cs: File.WriteAllTextAsync(file)",
                "SharedAccountTest.cs: File.WriteAllTextAsync(Path.Combine(folder, ChecksPageFile))",
                "SharedAccountTest.cs: File.WriteAllTextAsync(Path.Combine(folder, PageFile))",
                "SharedAccountTest.cs: File.WriteAllTextAsync(Path.Combine(folder, TradesFile))",
                "SharedPicks.cs: File.Create(path)",
                "SiteCopyCommand.cs: File.WriteAllBytes(target)",
                "SiteCopyCommand.cs: File.WriteAllText(RoutesFile(folder))",
                "SitePublisher.cs: Directory.Delete(folder)",
                "SitePublisher.cs: File.WriteAllText(checkFile)",
                "SitePublisher.cs: File.WriteAllText(report)",
                "SiteUpload.cs: File.WriteAllText(In(dataRoot))",
                "SourceMeasurementRun.cs: File.WriteAllTextAsync(file)",
                "StoreBackup.cs: File.Delete(leftover)",
                "StoreBackup.cs: File.Delete(old)",
                "StoreBackup.cs: File.Delete(partial)",
                "StoreBackup.cs: File.Move(partial)",
                "SweepIdeasRunner.cs: File.WriteAllText(figures)",
                "SweepIdeasRunner.cs: File.WriteAllText(report)",
                "SweepPointInTime.cs: Directory.Delete(scratchRoot)",
                "SweepPointInTime.cs: File.Delete(file)",
                "ThemeResearchRunner.cs: FileOptions.DeleteOnClose(path)",
                "TradeNewsStudy.Winners.cs: File.WriteAllTextAsync(file)",
                "TradeNewsStudy.cs: File.WriteAllTextAsync(file)",
                "WiderUniverseRunner.cs: File.WriteAllText(figures)",
                "WiderUniverseRunner.cs: File.WriteAllText(report)",
            ],
            sites.Where(site => !site.StartsWith("SweepRunner.cs: ", StringComparison.Ordinal)));

        // The sweep's runner, every one of them a file inside its own run folder, reached through `Of`, or
        // one it listed from that folder.
        var runner = sites.Where(site => site.StartsWith("SweepRunner.cs: ", StringComparison.Ordinal)).ToArray();

        Assert.All(runner, site => Assert.Matches(@"^SweepRunner\.cs: File\.(?:WriteAllText\((?:Of\(|next\)|saved\))|Move\(next\)|Delete\(file\)|Create\(Of\()", site));
        Assert.Equal(14, runner.Length);

        // No removal anywhere in the shipped source is handed the store's own path.
        Assert.Empty(shipped.SelectMany(file => NamingTheStore(File.ReadAllText(file), file)));

        // And nothing destroys a store through its connection.
        Assert.Empty(shipped
            .Where(file => DestroysThroughSql.Any(word => File.ReadAllText(file).Contains(word, StringComparison.Ordinal)))
            .Select(Path.GetFileName));
    }

    [Fact]
    public void TheScratchStoresTheSweepRemovesAreUnderTheMachinesTemporaryFolder()
    {
        // The one place shipped code deletes a store file is the sweep's point-in-time check, and the store
        // it deletes is a scratch one it built itself. Where that scratch root comes from is read here, so
        // the delete cannot be pointed at the data root without this failing.
        var callers = Repository.SourceFiles()
            .Where(file => !IsTheSuite(file))
            .Select(file => (File: Path.GetFileName(file), Text: File.ReadAllText(file)))
            .Where(source => source.Text.Contains("new SweepPointInTime(", StringComparison.Ordinal))
            .ToArray();

        // One caller, the sweep's runner, which names the scratch root on the line before it hands it over.
        var caller = Assert.Single(callers);

        Assert.Equal("SweepRunner.cs", caller.File);
        Assert.Contains("var scratch = Path.Combine(Path.GetTempPath(), \"equitybrief-sweep\", ", caller.Text, StringComparison.Ordinal);
        Assert.Contains("new SweepPointInTime(scratch, ", caller.Text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(caller.Text, @"\bscratch\s*="));
    }

    // A script line that removes or moves something.
    static readonly Regex ScriptRemoval = new(@"\bRemove-Item\b|\bMove-Item\b|\bClear-Content\b|(?<![\w-])rm\s|(?<![\w-])mv\s|(?<![\w-])rmdir\s|(?<![\w-])del\s", RegexOptions.Compiled);

    // A removal whose target is the data root itself or the store's file, in either shell's spelling.
    static readonly Regex RemovesTheDataRoot = new(
        @"(?:\$data|\$env:EquityBrief__DataRoot|\$EquityBrief__DataRoot|(?<![\w/\\.-])data)[""']?(?=\s|$|\}|\)|;)|equitybrief\.db",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal static IReadOnlyList<string> ScriptRemovalsIn(string text, string script) =>
    [
        .. text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => !line.StartsWith('#') && ScriptRemoval.IsMatch(line))
            .Select(line => $"{Path.GetFileName(script)}: {line}"),
    ];

    [Fact]
    public void EveryRemovalInTheScriptsIsStatedAndNoneReachesTheDataRoot()
    {
        var scripts = Repository.ToolScripts();

        Assert.True(scripts.Count >= 12, $"Read {scripts.Count} scripts under tools, expected at least 12.");

        var removals = scripts.SelectMany(script => ScriptRemovalsIn(File.ReadAllText(script), script)).ToArray();

        // The store `tools/ci.*` created and drops is `data-ci`, never the data root. The night's script
        // removes its own refusal note and a partial or stale build copy under the data root's folder of
        // nights; the ledger's build script, the local run's script, the monthly run's script, the off-peak run's script
        // the verdict sums' script and the sweep of every page's each remove a partial or stale copy of their commit in the same
        // folder; tools/nights-keep, which the seven call, moves a built copy into place there, removes every folder there but the three it keeps, each given a partial's name first, and refuses any folder not named nights; the
        // phase report removes its own artifacts, the suite's result and its stamp among them only where it runs the
        // suite itself; and from the replay fix the replay's script removes its two copies whole, made by the worker in a
        // folder outside the data root that held no copy before; and from the 24.57 correction of 2026-12-04 the script the
        // scheduler calls removes a job's own logs, in the job's folder under the data root's folder of logs alone; and from the 24.56 correction of the same
        // day the script that reads the machine's scheduler writes its newest reading over the one before, in a folder of its own.
        Assert.Equal(
            [
                "ci.ps1: Step \"drop the store\"  { if (Test-Path data-ci) { Remove-Item -Recurse -Force data-ci } }",
                "ci.sh: rm -rf data-ci",
                "ledger-build: rm -rf \"$copy\" \"$copy.partial\"",
                "localrun: rm -rf \"$copy\" \"$copy.partial\"",
                "monthly: rm -rf \"$copy\" \"$copy.partial\"",
                "nightly: rm -f \"$data/night.refused\"",
                "nightly: rm -f \"$data/night.refused\"",
                "nightly: rm -rf \"$copy\" \"$copy.partial\"",
                "nights-keep: until refused=\"$(mv \"$partial\" \"$copy\" 2>&1)\"; do",
                "nights-keep: { mv \"$folder\" \"$folder.partial\" && rm -rf \"$folder.partial\"; } 2>/dev/null || echo \"nights: could not remove $folder\" >&2",
                "offpeak: rm -rf \"$copy\" \"$copy.partial\"",
                "replay: rm -rf \"$copies\"",
                "schedule: mv -f \"$new\" \"$kept/tasks\"",
                "scheduled: rm -f \"$logs\"/*.clean.log",
                "scheduled: find \"$logs\" -maxdepth 1 -type f -name '*.log' -mtime +30 -exec rm -f {} +",
                "scheduled: mv \"$log\" \"$logs/$started.clean.log\"",
                "site-sweep: rm -rf \"$copy\" \"$copy.partial\"",
                "verdict-sums: rm -rf \"$copy\" \"$copy.partial\"",
                "verify-phase: rm -f artifacts/phase-report.html artifacts/phase-report.json",
                "verify-phase: rm -f artifacts/suite.trx artifacts/suite.commit artifacts/phase-report.html artifacts/phase-report.json",
            ],
            removals);

        Assert.DoesNotContain(removals, line => RemovesTheDataRoot.IsMatch(line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..]));

        // The night's copies are folders named for a commit under the data root's `nights`, so the folder
        // it clears is never the data root: the two lines that say so are read off the script.
        foreach (var script in new[] { "nightly", "ledger-build", "localrun", "verdict-sums", "site-sweep" })
        {
            var text = File.ReadAllText(Repository.Tool(script));

            Assert.Contains("copies=\"$data/nights\"", text, StringComparison.Ordinal);
            Assert.Contains("copy=\"$copies/$short\"", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryTableAMigrationDropsIsAStatedRebuildThatCopiesItsRowsAcrossFirst()
    {
        var shipped = Repository.SourceFiles().Where(file => !IsTheSuite(file)).ToArray();
        var dropping = shipped.Where(file => File.ReadAllText(file).Contains("DROP TABLE", StringComparison.Ordinal)).Select(file => Path.GetFileName(file)!).ToArray();

        // The migrations alone drop a table.
        Assert.Equal(["SchemaMigrations.cs"], dropping);

        var migrations = File.ReadAllText(shipped.Single(file => Path.GetFileName(file) == "SchemaMigrations.cs"));
        var dropped = Regex.Matches(migrations, @"DROP TABLE\s+(?:IF EXISTS\s+)?(\w+)").Select(match => match.Groups[1].Value).ToArray();

        // Fifteen, each a rebuild SQLite forces where a constraint a table was created with has to change, the loop's models
        // from 17.15 gaining their kind in their primary key, from the 20.3 correction of 2026-10-22 the results releases
        // and their readings gaining the exhibit in theirs, from the 22.11 ruling the pulled bars and prints gaining the
        // pull in theirs, from 21.16 the two books' holdings gaining the sale under the 200-day average among their
        // end reasons, from 23.1 the session marks gaining the session a history ends on among their kinds, from the
        // 23.10 correction of 2026-11-16 the same two books' holdings gaining a close under the stop and the take-profit,
        // and from 24.24 the picker's facts gaining their field list's version in their key, its runs a night not run among
        // their outcomes and its picks their run in theirs; sixteen with the notebook rebuilt as a strict table; seventeen
        // with the picker's versions gaining a version made from the past cases among what one is made from; and nineteen with
        // the cards' odds and the reviews gaining a pass in their keys, so a night worked from short rows is worked again beside
        // the first; and twenty with the verdict sums' picks taking a live account's beside each half's; and twenty-one with the
        // picker's versions gaining a version striking out its account's stocks among what one is made from; and twenty-two with a
        // night's order changes taking the trades that rose past their take-profit during the day among their lists; then with
        // the finished trades' accounts gaining which telling of its trade each is in their key; and the last two with the two
        // books' holdings gaining one closed because its version was replaced, and the session such a one was sold on.
        Assert.Equal(["quality_holding", "improving_trade", "trade_story", "verdict_trade", "plan_odds", "review", "picker_version", "notebook","judge_fact", "judge_run", "judge_pick", "quality_holding", "improving_trade", "session_mark", "quality_holding", "improving_trade", "pulled_bar", "pulled_earnings", "release_document", "release_reading", "loop_model", "research_request", "membership", "picker_version", "trade_fill", "order_change"], dropped);

        foreach (var table in dropped)
        {
            var copied = migrations.IndexOf($"INSERT INTO {table}_rebuilt", StringComparison.Ordinal);
            var gone = migrations.IndexOf($"DROP TABLE {table};", StringComparison.Ordinal);
            var back = migrations.IndexOf($"ALTER TABLE {table}_rebuilt RENAME TO {table};", StringComparison.Ordinal);

            Assert.True(copied >= 0 && copied < gone && gone < back, $"{table} is dropped without its rows copied to {table}_rebuilt before it and renamed back after.");
        }
    }

    [Fact]
    public void TheSuiteRemovesOnlyWhatItMadeUnderTheMachinesTemporaryFolder()
    {
        var suite = Repository.SourceFiles().Where(IsTheSuite).Where(file => Path.GetFileName(file) != "StoreNeverDeleted.cs").ToArray();
        var sites = suite
            .SelectMany(file => RemovalsIn(File.ReadAllText(file), file))
            .Where(site => site.Contains(".Delete(", StringComparison.Ordinal))
            .OrderBy(site => site, StringComparer.Ordinal)
            .ToArray();

        // Ten, every one a folder or file inside a temporary directory the test itself made.
        Assert.Equal(
            [
                "FilingsArchiveTests.cs: Directory.Delete(folder)",
                // A kept copy of a temporary store's, removed as another hand would, so the next copy names it gone.
                "FixtureExpectations.StoreBackup.cs: File.Delete(Path.Combine(folder, made.Copy!))",
                "NightlyRun.Script.cs: Directory.Delete(Root)",
                "NightlyRun.Script.cs: Directory.Delete(folder.Path)",
                // A constructed folder of nights' night.build, so the copies are kept with no copy named.
                "NightsKeepTests.cs: File.Delete(build)",
                "ReadSurface.Drain.cs: File.Delete(Path.Combine(build, WorkerDrainLauncher.Assembly))",
                "ReadSurface.NightBuild.cs: File.Delete(Path.Combine(data, NightBuild.CommitFileName))",
                "ReadSurface.NightBuild.cs: File.Delete(Path.Combine(made, WorkerDrainLauncher.Assembly))",
                "TemporaryDirectory.cs: Directory.Delete(Path)",
                "TemporaryStore.cs: Directory.Delete(Root)",
            ],
            sites);

        // The two the suite builds every store and every folder with are rooted in the temporary folder.
        foreach (var maker in new[] { "TemporaryStore.cs", "TemporaryDirectory.cs" })
        {
            Assert.Contains("GetTempPath(), \"equitybrief-tests\"", File.ReadAllText(suite.Single(file => Path.GetFileName(file) == maker)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryWorkerTheSuiteStartsKeepsItsStoresCopiesUnderItsOwnRoot()
    {
        // A worker the suite starts reads the machine's settings, the copies' folder among them, and a night it
        // runs ends by starting the store's copy, which put the suite's store into the operator's folder on
        // 2026-10-02. Every suite source that starts the worker's own build hands it its store's worker
        // environment, which names a copies' folder under that store's root; five such sources, stated in advance, the third
        // starting the worker's site sweep over a constructed night, the fourth starting a night on the clock over a store whose
        // night has finished, and the fifth starting the weekly sums to read back what its process runs at.
        var starts = "BuildOutput(\"EquityBrief." + "Worker\"";
        var starting = Repository.SourceFiles()
            .Where(IsTheSuite)
            .Where(file => File.ReadAllText(file).Contains(starts, StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(["FixtureExpectations.SiteSweepKept.cs", "FixtureExpectations.VerdictReuse.cs", "NightlyRun.Finished.cs", "NightlyRun.NightRequest.cs", "NightlyRun.cs"], starting.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.All(starting, file => Assert.Contains(".WorkerEnvironment()", File.ReadAllText(file), StringComparison.Ordinal));
        Assert.All(starting, file => Assert.DoesNotContain("[\"EquityBrief__DataRoot\"]", File.ReadAllText(file), StringComparison.Ordinal));

        using var store = new TemporaryStore();
        var environment = store.WorkerEnvironment();

        Assert.Equal(store.Root, environment["EquityBrief__DataRoot"]);
        // Named as the variable the worker's own setting is read from, so a name it does not read fails here.
        Assert.Equal(Path.Combine(store.Root, StoreCopies.DefaultFolder), environment[StoreCopies.FolderKey.Replace(":", "__", StringComparison.Ordinal)]);
    }

    [Fact]
    public void TheCheckFindsARemovalOfTheStoreWhereOneIsWritten()
    {
        // The permanent proof that each reader can fail, over constructed source and a constructed script.
        const string Source =
            "var location = StoreLocation.From(configuration);\n" +
            "File.Delete(location.DatabaseFile);\n" +
            "File.Move(databaseFile, databaseFile + \".old\", overwrite: true);\n" +
            "using var stream = new FileStream(path, FileMode.Create);\n" +
            "Directory.Delete(Path.Combine(root, \"nights\"), recursive: true);\n" +
            "using var gone = new FileStream(databaseFile, FileMode.Open, FileAccess.Read, FileShare.None, 4096, FileOptions.DeleteOnClose);\n";

        Assert.Equal(
            [
                "Reset.cs: File.Delete(location.DatabaseFile)",
                "Reset.cs: File.Move(databaseFile)",
                "Reset.cs: FileMode.Create",
                "Reset.cs: Directory.Delete(Path.Combine(root, \"nights\"))",
                "Reset.cs: FileOptions.DeleteOnClose(databaseFile)",
            ],
            RemovalsIn(Source, "Reset.cs"));
        Assert.Equal(
            [
                "Reset.cs: File.Delete(location.DatabaseFile);",
                "Reset.cs: File.Move(databaseFile, databaseFile + \".old\", overwrite: true);",
                "Reset.cs: using var gone = new FileStream(databaseFile, FileMode.Open, FileAccess.Read, FileShare.None, 4096, FileOptions.DeleteOnClose);",
            ],
            NamingTheStore(Source, "Reset.cs"));

        const string Script =
            "# rm -rf data in a comment is not a removal\n" +
            "rm -rf \"$data\"\n" +
            "Remove-Item -Recurse -Force data\n" +
            "rm -f data/equitybrief.db\n" +
            "rm -rf data-ci\n" +
            "rm -f \"$data/night.refused\"\n";

        var removals = ScriptRemovalsIn(Script, "reset");

        Assert.Equal(5, removals.Count);
        Assert.Equal(
            ["reset: rm -rf \"$data\"", "reset: Remove-Item -Recurse -Force data", "reset: rm -f data/equitybrief.db"],
            removals.Where(line => RemovesTheDataRoot.IsMatch(line["reset: ".Length..])));
    }
}
