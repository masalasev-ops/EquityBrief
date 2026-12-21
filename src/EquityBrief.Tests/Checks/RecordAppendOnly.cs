using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Checks;

// record-append-only. Every entry heading ever present in docs/PROGRESS.md is
// still present, read from the history rather than from anyone's memory.
//
// It sits beside changelog-reconciles rather than inside it. That check reads
// the five specs and PROGRESS.md is a record, so no check covered a deletion
// from one, and a check named for the changelog that also guarded a record
// would be a name that stopped describing its scope.
//
// CLAUDE.md declares PROGRESS.md append only, with corrections as new dated
// entries. The rule was a stated property with no instrument behind it until
// now, which is the same shape as the phase report having no failing branch and
// the weighted-call stop's third clause going unasserted.
//
// Headings rather than a line count. An entry's body is corrected by a new
// dated entry rather than by editing, but a reflow inside one would move the
// line count without losing anything, and a check that reads the count would
// report that as a removal. A heading is the unit the record is made of.
public class RecordAppendOnly
{
    const string Record = "docs/PROGRESS.md";

    // The one removal this repository has made, named here with the commit that
    // made it and the reason, so the guard's window is visible rather than the
    // removal sitting silently outside it.
    //
    // PR #37 reverted the 3.7 handover addendum at the operator's direction, on
    // the operator's own record, and CI stayed green because nothing guarded the
    // rule. The phase 3 sign-off recorded that the reasoning survives only in
    // the commit message of 11708c9. Exempting it by name is what lets the check
    // start from the history as it stands rather than from a baseline commit,
    // which would put every earlier removal outside the walk without saying so.
    internal const string Reverted =
        "Addendum to 3.7 - the handover to the phase 3 sign-off 2026-09-09";

    internal static IReadOnlyList<string> HeadingsIn(string record) =>
        Regex.Matches(record, @"^### (.+)$", RegexOptions.Multiline)
            .Select(match => Regex.Replace(match.Groups[1].Value, @"\s+", " ").Trim())
            .ToArray();

    [Fact]
    public void EveryEntryHeadingEverWrittenIsStillThere()
    {
        var git = Shell.Locate("git");

        if (git is null)
        {
            Assert.Fail("No git on PATH. This check reads the history, so it cannot run without one.");
        }

        // Only the commits that touched the file, so the walk is over the
        // population that can remove a heading rather than over every commit.
        var log = Shell.Run(git, ["log", "--format=%H", "--reverse", "--", Record]);

        Assert.Equal(0, log.ExitCode);

        var commits = log.StandardOutput
            .Split((char)10, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .ToArray();

        Assert.True(
            commits.Length >= 5,
            $"Read {commits.Length} commits touching {Record}, expected at least 5. " +
            "A shallow clone returns one, and a walk that cannot see the history must fail " +
            "rather than assert over what it can see.");

        // The high-water mark is over the set of headings rather than over their
        // count, which is what changelog-reconciles could not do: an entry there
        // has no name of its own to key on. Held as a set, the check names the
        // entry that went rather than reporting that one did.
        var everWritten = new Dictionary<string, string>(StringComparer.Ordinal);
        var read = 0;

        var revisions = ShowAll(git, [.. commits.Select(commit => (commit, Record))]);

        foreach (var (commit, revision) in commits.Zip(revisions))
        {
            read++;

            foreach (var heading in HeadingsIn(revision))
            {
                if (!everWritten.ContainsKey(heading))
                {
                    everWritten[heading] = commit;
                }
            }
        }

        var now = HeadingsIn(Corpus.Read(Record));

        // Two scopes. The revisions read is a fact about how often the record has
        // been appended to and is context. The property is the comparison below,
        // and the floor under the high-water mark is what stops a run that read
        // nothing from passing on nought against nought.
        Assert.True(
            everWritten.Count >= 50,
            $"The record's high-water mark is {everWritten.Count} entry headings, expected at least 50, " +
            $"over {read} revisions read.");

        var lost = everWritten
            .Where(entry => !now.Contains(entry.Key, StringComparer.Ordinal))
            .Select(entry => $"\"{entry.Key}\", written at {entry.Value}")
            .ToArray();

        // Both directions on the exemption. A removal that is not the named one
        // fails, and the named one having been restored also fails, because an
        // exemption for a removal that is no longer there is an exemption
        // nothing reads.
        Assert.True(
            lost.Length == 1,
            $"{Record} has lost {lost.Length} entry headings, expected exactly the one named in this " +
            $"check: {string.Join("; ", lost)}. The record is append only and a correction is a new " +
            "dated entry, so restore what went rather than widening this exemption.");

        Assert.True(
            lost[0].StartsWith($"\"{Reverted}\"", StringComparison.Ordinal),
            $"The one absent heading is {lost[0]}, and the only removal this check exempts is " +
            $"\"{Reverted}\", reverted at 11708c9 at the operator's direction.");
    }

    // The other record held as a high-water mark, over decision names.
    //
    // A decision is changed only by another decision, which names what it
    // supersedes and moves the old entry to "Previously decided" with its
    // reasoning intact. 5.0 superseded "News arrives in one dated feed request
    // and is attributed to names locally" and deleted it instead, and nothing
    // noticed: `no-superseded-citation` asks whether a citation resolves to a
    // superseded entry, which a deleted one never can. The phase 5 sign-off
    // restored it, and from there every name DECISIONS.md has ever held is in
    // it, so this starts from the history as it stands with no exemption.
    const string Decisions = "docs/DECISIONS.md";

    internal static IReadOnlyList<string> DecisionNamesIn(string record) =>
        Regex.Matches(record, @"^\*\*(.+?)\*\*", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value.Trim())
            .ToArray();

    [Fact]
    public void EveryDecisionNameEverWrittenIsStillThere()
    {
        var git = Shell.Locate("git");

        if (git is null)
        {
            Assert.Fail("No git on PATH. This check reads the history, so it cannot run without one.");
        }

        var log = Shell.Run(git, ["log", "--format=%H", "--reverse", "--", Decisions]);

        Assert.Equal(0, log.ExitCode);

        var commits = log.StandardOutput
            .Split((char)10, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .ToArray();

        Assert.True(
            commits.Length >= 5,
            $"Read {commits.Length} commits touching {Decisions}, expected at least 5. A shallow " +
            "clone returns one, and a walk that cannot see the history must fail rather than assert " +
            "over what it can see.");

        var everWritten = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (commit, revision) in commits.Zip(ShowAll(git, [.. commits.Select(commit => (commit, Decisions))])))
        {
            foreach (var name in DecisionNamesIn(revision))
            {
                everWritten.TryAdd(name, commit);
            }
        }

        // The floor carries the property's population: a walk that read no
        // names would pass on nought against nought. 118 when it was set.
        Assert.True(everWritten.Count >= 90, $"The decision record's high-water mark is {everWritten.Count} names, expected at least 90.");

        var now = DecisionNamesIn(Corpus.Read(Decisions));

        var lost = everWritten
            .Where(entry => !now.Contains(entry.Key, StringComparer.Ordinal))
            .Select(entry => $"\"{entry.Key}\", written at {entry.Value}")
            .ToArray();

        Assert.True(
            lost.Length == 0,
            $"{Decisions} has lost {lost.Length} decision name(s): {string.Join("; ", lost)}. A superseded " +
            "decision moves to \"Previously decided\" with its reasoning, and is never deleted.");
    }

    [Fact]
    public void TheDecisionReaderFindsANameThatWent()
    {
        const string before =
            "**Bars are never interpolated** A gap stops computation.\n\n" +
            "**News arrives in one dated feed request** One request.\n";

        const string moved =
            "**Bars are never interpolated** A gap stops computation.\n\n## Previously decided\n\n" +
            "**News arrives in one dated feed request** Superseded.\n";

        const string deleted = "**Bars are never interpolated** A gap stops computation.\n";

        Assert.Equal(["Bars are never interpolated", "News arrives in one dated feed request"], DecisionNamesIn(before));

        // Moved to "Previously decided" keeps the name, which is what the rule
        // asks; deleted loses it, which is what 5.0 did.
        Assert.Equal(DecisionNamesIn(before), DecisionNamesIn(moved));
        Assert.DoesNotContain("News arrives in one dated feed request", DecisionNamesIn(deleted));

        // Bold in the middle of a line is emphasis, not a name.
        Assert.Empty(DecisionNamesIn("A rule that is **not** a decision name.\n"));
    }

    [Fact]
    public void TheCheckReportsARecordThatLostAnEntry()
    {
        // The permanent proof, over constructed revisions rather than a break and
        // revert done by hand once. The first pair is what the walk above finds
        // when a heading goes; the second is what it finds when a body is
        // corrected under a heading that stays, which is the case the check must
        // not flag.
        const string full =
            "### 1.1 - the membership loader                    2026-09-08\nbuilt something\n" +
            "### 1.2 - the one-year backfill                    2026-09-08\nbuilt something else\n";

        const string gutted =
            "### 1.1 - the membership loader                    2026-09-08\nbuilt something\n";

        const string reflowed =
            "### 1.1 - the membership loader                    2026-09-08\nbuilt something,\nover two lines\n" +
            "### 1.2 - the one-year backfill                    2026-09-08\nbuilt something else\n";

        var before = HeadingsIn(full);

        Assert.Equal(2, before.Count);
        Assert.Single(HeadingsIn(gutted));
        Assert.DoesNotContain(before[1], HeadingsIn(gutted), StringComparer.Ordinal);

        // A body that grew leaves both headings standing, so the check reads the
        // record rather than the file's size.
        Assert.Equal(before, HeadingsIn(reflowed));

        // The run of spaces between an entry's subject and its date varies with
        // the subject's length, so headings are compared with whitespace
        // collapsed. Without that every entry would read as its own heading the
        // first time somebody aligned a column.
        Assert.Equal(
            "1.1 - the membership loader 2026-09-08",
            HeadingsIn("###   1.1 - the membership loader\t\t2026-09-08  \n")[0]);
    }

    // What an entry writes where its sweep's result goes before the sweep has
    // run. An entry is written before the run that verifies it, so the record
    // carries this for as long as it takes to run, and an entry that keeps it
    // afterwards has a prediction nothing answered.
    internal const string Placeholder = "Results: FILLED IN AFTER THE SWEEP.";

    // The entries whose sweep results were never written into them, named with
    // their reason so the window is visible rather than the placeholders sitting
    // silently outside a guard.
    //
    // Each was left unfilled when it was written. The three of phase 9 below
    // have their real results in dated corrections of their own; the rest were
    // never run into the record at all. All eight then had the placeholder
    // overwritten by a fill aimed at one entry that matched every entry, and
    // were restored by the correction that names them.
    internal static readonly string[] Unrecorded =
    [
        "5.8 - correction: the risks are drawn one part to a risk with what would confirm it beneath it, rather than as one run of prose 2026-09-20",
        "5.8 - correction: a reason on tonight's list opens on the values the night measured it over, rather than holding them in an attribute a click never reaches 2026-09-20",
        "5.8 - correction: a reason's values are drawn under the pointer and go as it leaves, rather than needing a click to open and another to put away 2026-09-20",
        "6.5 - correction: a name holding nothing but the key under each figure is missing its research rather than standing as written 2026-09-20",
        "9.1 - each row on tonight's list says whether the name holds research, and the link is drawn with the words of whatever it opens 2026-09-20",
        "9.2 - the request store, both surfaces writing an ask, and the worker draining it oldest first 2026-09-20",
        "9.3 - the queue screen, and taking a report out of it 2026-09-20",
        "9.4 - the report generation lane, stated and half refused 2026-09-20",
    ];

    // One entry, from its heading to the next. The heading is collapsed the way
    // HeadingsIn collapses it, so an entry is named the same by both readers.
    internal static IReadOnlyList<(string Heading, string Body)> Entries(string record) =>
        [.. Regex
            .Matches(record, @"^### (?<heading>[^\r\n]*)(?<body>(?:(?!^### )[\s\S])*)", RegexOptions.Multiline)
            .Select(match => (
                Regex.Replace(match.Groups["heading"].Value, @"\s+", " ").Trim(),
                match.Groups["body"].Value))];

    // A `Results:` label and the indented lines under it, collapsed to one line
    // so an entry reflowed to a different width reads as the same result.
    static readonly Regex ResultBlock = new(
        @"^[ ]*Results:(?<text>[^\r\n]*(?:\r?\n[ ]{12,}[^\r\n]*)*)",
        RegexOptions.Multiline);

    internal static string? ResultIn(string body)
    {
        var block = ResultBlock.Match(body);

        return block.Success
            ? Regex.Replace("Results:" + block.Groups["text"].Value, @"\s+", " ").Trim()
            : null;
    }

    // Two sweeps run over two trees and are written up by whoever ran them, so
    // two entries cannot carry the same result. An identical pair is not a
    // coincidence: it is the signature of a fill aimed at one entry that matched
    // every entry carrying the same placeholder, and it is invisible from inside
    // either entry, because a result naming another tree's run still reads as a
    // result. Nothing read the record for it, so a phase's sweep could report a
    // later phase's numbers and pass every gate.
    [Fact]
    public void NoTwoEntriesRecordTheSameSweepResult()
    {
        var recorded = Entries(Corpus.Read(Record))
            .Select(entry => (entry.Heading, Result: ResultIn(entry.Body)))
            .Where(entry => entry.Result is not null && entry.Result != Placeholder)
            .ToArray();

        // Scope, stated in advance: the entries that record a sweep's result.
        // It is the population the property is over, and it only grows.
        Assert.True(
            recorded.Length >= 90,
            $"Read {recorded.Length} recorded sweep result(s), expected at least 90.");

        var shared = recorded
            .GroupBy(entry => entry.Result, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group =>
                $"{group.Count()} entries record one result word for word, among them " +
                $"\"{group.First().Heading}\" and \"{group.Last().Heading}\"")
            .ToArray();

        Assert.True(
            shared.Length == 0,
            string.Join("\n", shared) + "\nA sweep is run over one tree and written up once, so two " +
            "entries sharing a result means one of them was filled by an edit meant for the other.");
    }

    // The same fault read from the other side. An entry states the baseline its
    // sweep ran against, and its own Verified line states the run that produced
    // its figures; both are about that entry's tree, so they are one number.
    [Fact]
    public void NoEntryStatesASweepBaselineThatDisagreesWithItsOwnRun()
    {
        var read = new List<string>();
        var wrong = new List<string>();

        foreach (var (heading, body) in Entries(Corpus.Read(Record)))
        {
            var baseline = Regex.Match(body, @"[Tt]he baseline is (?<count>\d+) of \k<count>\b");

            if (!baseline.Success)
            {
                continue;
            }

            var own = Regex.Matches(body, @"(?<count>\d+) of \k<count> tests\b")
                .Select(match => match.Groups["count"].Value)
                .ToArray();

            if (own.Length == 0)
            {
                continue;
            }

            read.Add(heading);

            if (!own.Contains(baseline.Groups["count"].Value, StringComparer.Ordinal))
            {
                wrong.Add(
                    $"\"{heading}\" states a sweep baseline of {baseline.Groups["count"].Value} " +
                    $"over a run of {string.Join(" and ", own)} tests");
            }
        }

        // Scope, stated in advance. It is small because this is the form recent
        // entries write a baseline in, and it is the context rather than the
        // property, which is that none of them disagrees.
        Assert.True(read.Count >= 3, $"Read {read.Count} entr(ies) stating a sweep baseline, expected at least 3.");

        Assert.True(
            wrong.Count == 0,
            string.Join("\n", wrong) + "\nA sweep's baseline is the tree it ran over, which is the " +
            "tree the entry's own run measured.");
    }

    // An entry is written before the run that verifies it, so the newest entry
    // may stand with its result unwritten while that run happens. Every other
    // one carrying a placeholder is a prediction nothing answered, and the eight
    // this repository has are named above rather than tolerated by a count.
    [Fact]
    public void AnUnfilledSweepResultStandsOnlyInTheNewestEntryOrTheOnesNamedHere()
    {
        var entries = Entries(Corpus.Read(Record));

        Assert.True(entries.Count >= 50, $"Read {entries.Count} entries, expected at least 50.");

        var newest = entries[^1].Heading;

        var unfilled = entries
            .Where(entry => ResultIn(entry.Body) == Placeholder)
            .Select(entry => entry.Heading)
            .ToArray();

        var unexpected = unfilled
            .Where(heading => heading != newest && !Unrecorded.Contains(heading, StringComparer.Ordinal))
            .ToArray();

        Assert.True(
            unexpected.Length == 0,
            $"{unexpected.Length} entr(ies) carry an unwritten sweep result and are neither the newest " +
            $"nor named in this check: {string.Join("; ", unexpected.Select(heading => $"\"{heading}\""))}. " +
            "Write the sweep's result into the entry rather than widening this exemption.");

        // The other direction. An exemption for an entry that no longer carries
        // one is an exemption nothing reads, so filling one means removing it
        // from the list in the same commit.
        var filled = Unrecorded
            .Where(heading => !unfilled.Contains(heading, StringComparer.Ordinal))
            .ToArray();

        Assert.True(
            filled.Length == 0,
            $"{filled.Length} entr(ies) named here as unwritten now carry a result: " +
            $"{string.Join("; ", filled.Select(heading => $"\"{heading}\""))}. Remove each from the list.");
    }

    // The readers, shown to find each fault and to leave a sound record alone.
    // Without this a reader that matched nothing would pass all three assertions
    // over any record at all.
    [Fact]
    public void TheReadersFindASharedResultAnUnfilledOneAndAMismatchedBaseline()
    {
        const string Sound =
            "### 1.1 - a checkpoint   2026-09-08\n" +
            "Mutated:    a rule.\n" +
            "            Results: M1 red in the test predicted for it. The baseline is 10 of 10.\n" +
            "Verified:   `tools/ci.ps1` green, 10 of 10 tests ran.\n" +
            "\n" +
            "### 1.2 - another checkpoint   2026-09-09\n" +
            "Mutated:    another rule.\n" +
            "            Results: M1 red in the one test that reads the column.\n" +
            "Verified:   `tools/ci.ps1` green, 11 of 11 tests ran.\n";

        var sound = Entries(Sound);

        Assert.Equal(2, sound.Count);
        Assert.Equal("1.1 - a checkpoint 2026-09-08", sound[0].Heading);

        // The block is read whole and collapsed, so a wrapped result is one string.
        Assert.Equal(
            "Results: M1 red in the test predicted for it. The baseline is 10 of 10.",
            ResultIn(sound[0].Body));

        Assert.Null(ResultIn("Built:      something with no sweep at all.\n"));

        // A placeholder is told from a result.
        Assert.Equal(Placeholder, ResultIn("Mutated:    a rule.\n            " + Placeholder + "\n"));

        // Two entries sharing a result, which is what a fill matching every
        // entry leaves behind.
        var shared = Entries(Sound.Replace(
            "Results: M1 red in the one test that reads the column.",
            "Results: M1 red in the test predicted for it. The baseline is 10 of 10."));

        Assert.Equal(ResultIn(shared[0].Body), ResultIn(shared[1].Body));

        // And a baseline that names another tree's run.
        var mismatched = Entries(Sound.Replace("The baseline is 10 of 10.", "The baseline is 99 of 99."))[0];

        Assert.Matches(@"[Tt]he baseline is (?<count>\d+) of \k<count>\b", mismatched.Body);
        Assert.DoesNotContain(
            "99",
            Regex.Matches(mismatched.Body, @"(?<count>\d+) of \k<count> tests\b").Select(match => match.Groups["count"].Value));
    }

    // The record, the changelog, the decisions and the plan each hold their finished part in archives, read with the
    // live file as one, and each is append only across them: an entry moves whole and unchanged to its archive, an
    // archive but the superseded decisions' takes no new entry, and no entry is edited or removed from the whole.
    // see: A document's finished part moves whole to an archive read with its live file as one, and only the superseded decisions' archive takes new entries
    public static IEnumerable<object[]> Archived() =>
        Corpus.Archives.Select(archive => new object[] { archive.File });

    // A file without the line beneath its title where that line names an archive, as the pointer a move rewrote.
    internal static string Unpointed(string text)
    {
        var title = text.IndexOf('\n');
        var named = title < 0 ? -1 : text.IndexOf('\n', title + 1);

        return named > 0 && text[(title + 1)..named].Contains("docs/archive/", StringComparison.Ordinal)
            ? text[..(title + 1)] + text[(named + 1)..]
            : text;
    }

    // A document's entries as its archive's checks read them: a decision from its bold name to the next, and an entry
    // of any other document from its heading to the next.
    internal static IReadOnlyList<string> EntriesOf(string record, string text) =>
        record == Decisions
            ? [.. Regex
                .Matches(text, @"^\*\*[^*\r\n]+\*\*(?:(?!^\*\*[^*\r\n]+\*\*)[\s\S])*", RegexOptions.Multiline)
                .Select(match => match.Value.TrimEnd('\n'))]
            : RawEntries(text);

    const string Plan = "docs/BUILD_PLAN.md";

    // Stated in advance: the plan's sections its move archived, phases 0 to 16 and 18 to 22, at least.
    const int MovedFloor = 180;

    static HashSet<string> HeadingsOf(IReadOnlyList<string> entries) => [.. entries.Select(entry => entry.Split('\n')[0])];

    // The headings of the second level a live file holds.
    static HashSet<string> LiveSections(string live) =>
        [.. Regex.Matches(live, @"^## [^\r\n]*", RegexOptions.Multiline).Select(heading => heading.Value)];

    // An entry up to the first heading of the second level it runs into that stands in the live file.
    static string CutAt(string entry, HashSet<string> sections)
    {
        foreach (Match heading in Regex.Matches(entry, @"^## [^\r\n]*", RegexOptions.Multiline))
        {
            if (sections.Contains(heading.Value))
            {
                return entry[..heading.Index].TrimEnd('\n');
            }
        }

        return entry;
    }

    // Stated in advance: the entries each document held before its move, at least.
    static int EntriesFloor(string record) => record switch
    {
        Decisions => 1300,
        "docs/BUILD_PLAN.md" => 300,
        _ => 600,
    };

    internal static string Git()
    {
        var git = Shell.Locate("git");

        if (git is null)
        {
            Assert.Fail("No git on PATH. This check reads the history, so it cannot run without one.");
        }

        return git!;
    }

    // A file as a revision holds it, read as the repository's own bytes so it compares with the working tree's.
    internal static string Show(string git, string revision, string path)
    {
        var show = Shell.Run(git, ["show", $"{revision}:{path}"], output: Encoding.UTF8);

        Assert.True(
            show.ExitCode == 0,
            $"git show exited {show.ExitCode} for {revision}:{path}. A revision whose content could not be read is not " +
            $"one that lost nothing. {show.StandardError}");

        return show.StandardOutput;
    }

    // Each revision's file as Show reads it, all through one `git cat-file --batch`, which answers each with its
    // object's size in bytes and then its bytes, or with "missing" where the revision holds no such file.
    internal static IReadOnlyList<string> ShowAll(string git, IReadOnlyList<(string Revision, string Path)> files)
    {
        var start = new System.Diagnostics.ProcessStartInfo(git)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Repository.Root,
        };

        start.ArgumentList.Add("cat-file");
        start.ArgumentList.Add("--batch");

        using var process = System.Diagnostics.Process.Start(start)
            ?? throw new InvalidOperationException("Could not start git.");

        // Asked for on its own thread while the answers are read here, so neither pipe fills while the other waits.
        var asking = Task.Run(() =>
        {
            foreach (var (revision, path) in files)
            {
                process.StandardInput.Write($"{revision}:{path}\n");
            }

            process.StandardInput.Close();
        });
        var errors = process.StandardError.ReadToEndAsync();

        var answers = new BufferedStream(process.StandardOutput.BaseStream);
        var read = new List<string>(files.Count);

        foreach (var (revision, path) in files)
        {
            var header = HeaderOf(answers);
            var parts = header.Split(' ');

            Assert.True(
                parts.Length == 3 && parts[1] == "blob" && int.TryParse(parts[2], out _),
                $"git cat-file answered \"{header}\" for {revision}:{path}. A revision whose content could not be read is not " +
                "one that lost nothing.");

            var content = new byte[int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)];

            answers.ReadExactly(content);
            answers.ReadByte();
            read.Add(Encoding.UTF8.GetString(content));
        }

        asking.Wait();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, $"git cat-file exited {process.ExitCode}. {errors.Result}");

        return read;
    }

    [Fact]
    public void TheBatchReadsEachRevisionAsGitShowDoesAndRefusesOneMissing()
    {
        var git = Shell.Locate("git")!;
        var log = Shell.Run(git, ["log", "--format=%H", "-n", "6", "--", Record]);
        var commits = log.StandardOutput.Split((char)10, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToArray();

        // The record and the decisions at six revisions, read back as one revision at a time reads them.
        (string, string)[] files = [.. commits.SelectMany(commit => new[] { (commit, Record), (commit, Decisions) })];

        Assert.Equal(12, files.Length);
        Assert.Equal(files.Select(file => Show(git, file.Item1, file.Item2)), ShowAll(git, files));

        // A path the revision does not hold is a revision that could not be read, not an empty one.
        Assert.ThrowsAny<Exception>(() => ShowAll(git, [(commits[0], Record), (commits[0], $"{Record}.missing")]));
    }

    static string HeaderOf(Stream answers)
    {
        var line = new List<byte>();

        for (var next = answers.ReadByte(); next is not (-1 or 10); next = answers.ReadByte())
        {
            line.Add((byte)next);
        }

        return Encoding.UTF8.GetString([.. line]);
    }

    // The commit that wrote an archive, the oldest of those adding it, whose parent holds the record before the move.
    // A history holding none refuses, as a shallow clone holds none, since a check that cannot see the move must fail
    // rather than pass over nothing.
    internal static string MoveOf(string git, Corpus.Archive archive)
    {
        var log = Shell.Run(git, ["log", "--diff-filter=A", "--format=%H", "--", archive.File]);

        Assert.Equal(0, log.ExitCode);

        var adding = log.StandardOutput
            .Split((char)10, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .ToArray();

        Assert.True(adding.Length >= 1, $"No commit the history holds writes {archive.File}, so the move cannot be read.");

        return adding[^1];
    }

    // Each entry's text from its heading to the next, the blank lines ending it set aside, since the blank line after
    // an entry divides it from the next and belongs to neither.
    internal static IReadOnlyList<string> RawEntries(string record) =>
        [.. Regex
            .Matches(record, @"^### [^\r\n]*(?:(?!^### )[\s\S])*", RegexOptions.Multiline)
            .Select(match => match.Value.TrimEnd('\n'))];

    // The entries a record held that it does not now hold unchanged and in their order, each named by its heading's
    // line: an entry edited, removed or moved out of its place.
    internal static IReadOnlyList<string> Missing(string before, string now) => Missing(RawEntries(before), RawEntries(now));

    internal static IReadOnlyList<string> Missing(IReadOnlyList<string> held, IReadOnlyList<string> standing)
    {
        var missing = new List<string>();
        var from = 0;

        foreach (var entry in held)
        {
            var at = from;

            while (at < standing.Count && !string.Equals(standing[at], entry, StringComparison.Ordinal))
            {
                at++;
            }

            if (at == standing.Count)
            {
                missing.Add(entry.Split('\n')[0]);

                continue;
            }

            from = at + 1;
        }

        return missing;
    }

    // The headings an archive holds that it did not hold as the move wrote it.
    internal static IReadOnlyList<string> Added(string written, string now) =>
        [.. HeadingsIn(now).Except(HeadingsIn(written), StringComparer.Ordinal)];

    static int FirstApart(string left, string right)
    {
        var at = 0;

        while (at < left.Length && at < right.Length && left[at] == right[at])
        {
            at++;
        }

        return at;
    }

    [Theory]
    [MemberData(nameof(Archived))]
    public void EachArchiveAndItsLiveFileJoinedAtTheMoveAreTheRecordAsItStoodBefore(string file)
    {
        var git = Git();
        var archive = Corpus.ArchiveAt(file);
        var record = archive.Record;
        var move = MoveOf(git, archive);

        // The line beneath the title before the move set aside where it named an earlier archive, since the move
        // rewrote it to name this one as well.
        var before = Unpointed(Show(git, $"{move}^", record));
        var joined = Corpus.Joined(archive, Show(git, move, record), Show(git, move, archive.File));

        Assert.True(
            string.Equals(before, joined, StringComparison.Ordinal),
            $"{record} and {archive.File} joined as {move} wrote them are not {record} at its parent byte for byte: " +
            $"{joined.Length} characters against {before.Length}, first apart at {FirstApart(before, joined)}.");
    }

    [Fact]
    public void EachMoveCutItsRecordWhereTheRulingSaid()
    {
        var git = Git();

        // The build record's live entries open on phase 19's planning entry, every earlier one in its archive.
        var progress = Corpus.ArchiveAt("docs/archive/PROGRESS-phases-0-to-18.md");
        var move = MoveOf(git, progress);
        var live = Show(git, move, progress.Record);

        Assert.StartsWith(
            "### 19.0 planning - ",
            RawEntries(live[live.IndexOf("\n## Entries\n", StringComparison.Ordinal)..])[0],
            StringComparison.Ordinal);

        // And at the second move on phase 23's planning entry, its second archive opening on phase 19's.
        var later = Corpus.ArchiveAt("docs/archive/PROGRESS-phases-19-to-22.md");
        var second = MoveOf(git, later);
        var kept19 = Show(git, second, later.Record);

        Assert.StartsWith(
            "### 23.0 planning - ",
            RawEntries(kept19[kept19.IndexOf("\n## Entries\n", StringComparison.Ordinal)..])[0],
            StringComparison.Ordinal);
        Assert.StartsWith("### 19.0 planning - ", RawEntries(Show(git, second, later.File))[0], StringComparison.Ordinal);

        // The changelog's live entries are each dated from 2026-10-12 and its archive's each before, read as the
        // headings' own text, which is ordered as the days are.
        var changelog = Corpus.ArchiveAt("docs/archive/CHANGELOG-to-2026-10-11.md");
        var cut = MoveOf(git, changelog);

        static IReadOnlyList<string> Days(string text) =>
            [.. Regex.Matches(text, @"^### (\d{4}-\d{2}-\d{2}) ", RegexOptions.Multiline).Select(match => match.Groups[1].Value)];

        var kept = Days(Show(git, cut, changelog.Record));
        var moved = Days(Show(git, cut, changelog.File));

        Assert.True(kept.Count >= 100 && moved.Count >= 1000, $"Read {kept.Count} live and {moved.Count} archived changelog entries.");
        Assert.All(kept, day => Assert.True(string.CompareOrdinal(day, "2026-10-12") >= 0, $"The live changelog holds an entry of {day}."));
        Assert.All(moved, day => Assert.True(string.CompareOrdinal(day, "2026-10-12") < 0, $"The changelog's archive holds an entry of {day}."));

        // At the second move the live entries are each dated from 2026-11-06 and the second archive's from 2026-10-12
        // to 2026-11-05, the entry format's template line set aside.
        var newer = Corpus.ArchiveAt("docs/archive/CHANGELOG-2026-10-12-to-2026-11-05.md");
        var cut2 = MoveOf(git, newer);
        var kept2 = Days(Show(git, cut2, newer.Record));
        var moved2 = Days(Show(git, cut2, newer.File));

        Assert.True(kept2.Count >= 100 && moved2.Count >= 300, $"Read {kept2.Count} live and {moved2.Count} archived changelog entries.");
        Assert.All(kept2, day => Assert.True(string.CompareOrdinal(day, "2026-11-06") >= 0, $"The live changelog holds an entry of {day}."));
        Assert.All(moved2, day => Assert.True(
            string.CompareOrdinal(day, "2026-10-12") >= 0 && string.CompareOrdinal(day, "2026-11-06") < 0,
            $"The changelog's second archive holds an entry of {day}."));

        // The decisions' live file holds no Previously decided at its move, and its archive opens on that section.
        var superseded = Corpus.ArchiveAt("docs/archive/DECISIONS-previously-decided.md");
        var cut3 = MoveOf(git, superseded);
        var standing = Show(git, cut3, superseded.Record);
        var section = Show(git, cut3, superseded.File);

        Assert.DoesNotContain("## Previously decided", standing, StringComparison.Ordinal);
        Assert.Contains("\n\n---\n\n## Previously decided\n\n**", section, StringComparison.Ordinal);

        // The plan's archive holds the sections of phases 0 to 16 and 18 to 21 and the live plan every other, phases
        // 17 and 22 among them while a checkpoint of each has not landed.
        var plan = Corpus.ArchiveAt("docs/archive/BUILD_PLAN-phases-0-to-22.md");
        var cut4 = MoveOf(git, plan);

        static IReadOnlyList<int> Phases(string text) =>
            [.. Regex.Matches(text, @"^## Phase (\d+): ", RegexOptions.Multiline).Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))];

        Assert.Equal([.. Enumerable.Range(0, 17), 18, 19, 20, 21], Phases(Show(git, cut4, plan.File)));
        Assert.Equal([17, 22, 23, 24], Phases(Show(git, cut4, plan.Record)));
    }

    [Theory]
    [MemberData(nameof(Archived))]
    public void EachArchiveStandsByteForByteAsTheMoveWroteIt(string file)
    {
        var git = Git();
        var archive = Corpus.ArchiveAt(file);
        var move = MoveOf(git, archive);
        var written = Show(git, move, archive.File);
        var now = Corpus.ReadAlone(archive.File);
        var added = Added(written, now);

        if (archive.TakesNew)
        {
            Assert.Equal([], TakenOtherwiseThanAtTheTop(written, now));

            return;
        }

        Assert.True(
            string.Equals(written, now, StringComparison.Ordinal),
            $"{archive.File} is not as {move} wrote it, first apart at {FirstApart(written, now)}" +
            (added.Count > 0 ? $", holding entries it did not: {string.Join("; ", added)}" : string.Empty) +
            ". An archive takes no new entry and its entries are never edited.");
    }

    // What the superseded decisions' archive took otherwise than whole decisions at its section's top: the archive as
    // the move wrote it must stand as its opening, its section's heading, what it took and then its entries unchanged.
    internal static IReadOnlyList<string> TakenOtherwiseThanAtTheTop(string written, string now)
    {
        const string Heading = "## Previously decided\n\n";
        var top = written.IndexOf(Heading, StringComparison.Ordinal);

        if (top < 0)
        {
            return ["the archive as its move wrote it holds no Previously decided heading"];
        }

        var head = written[..(top + Heading.Length)];
        var rest = written[(top + Heading.Length)..];

        if (!now.StartsWith(head, StringComparison.Ordinal))
        {
            return [$"the archive no longer opens as its move wrote it, first apart at {FirstApart(head, now)}"];
        }

        if (!now.EndsWith(rest, StringComparison.Ordinal))
        {
            return [$"the archive's entries are not as its move wrote them, {now.Length} characters against {written.Length}"];
        }

        var taken = now[head.Length..(now.Length - rest.Length)];

        return taken.Length == 0 || Regex.IsMatch(taken, @"\A\*\*[^*\r\n]+\*\*[\s\S]*\n\n\z")
            ? []
            : ["the archive took text at its top that is not whole decisions"];
    }

    [Theory]
    [MemberData(nameof(Archived))]
    public void EveryEntryTheRecordHeldBeforeTheMoveStandsInItUnchangedAndInOrder(string file)
    {
        var git = Git();
        var archive = Corpus.ArchiveAt(file);
        var record = archive.Record;
        var before = Show(git, $"{MoveOf(git, archive)}^", record);

        // The plan is a spec and no record: a section still standing in its live file under its heading is edited
        // cleanly as any spec is, its prior text in the changelog, so only what the move took to the archive, and any
        // section no longer standing under its heading, is held unchanged and in order. A section standing under a
        // heading of the second level, as the carried obligations do, ends the archived entry it follows.
        var sections = record == Plan ? LiveSections(Corpus.ReadAlone(record)) : [];
        IReadOnlyList<string> all = [.. EntriesOf(record, before).Select(entry => CutAt(entry, sections))];
        IReadOnlyList<string> standing = [.. EntriesOf(record, Corpus.Read(record)).Select(entry => CutAt(entry, sections))];

        Assert.True(record != Plan || !all.Any(entry => entry.Contains("\n## Carried obligations", StringComparison.Ordinal)), "The plan's carried obligations, a section standing in its live file, are held as part of an archived entry.");

        var live = record == Plan ? HeadingsOf(EntriesOf(record, Corpus.ReadAlone(record))) : [];
        IReadOnlyList<string> held = [.. all.Where(entry => !live.Contains(entry.Split('\n')[0]))];

        // A decision superseded since moves to the section's top with its words whole and a line saying what
        // superseded it, so the decisions are held entry by entry wherever each now stands; every other document's
        // entries in their order as well.
        IReadOnlyList<string> missing = record == Decisions
            ? [.. held.Where(entry => !standing.Any(now => now == entry || now.StartsWith(entry + "\n\n", StringComparison.Ordinal))).Select(entry => entry.Split('\n')[0])]
            : Missing(held, standing);

        // Scope, stated in advance: every entry the document held before the move, over six hundred in each record,
        // over thirteen hundred decisions and over three hundred checkpoints of the plan.
        Assert.True(all.Count >= EntriesFloor(record), $"Read {all.Count} entries of {record} before the move, expected at least {EntriesFloor(record)}.");
        Assert.True(record != Plan || held.Count >= MovedFloor, $"Read {held.Count} sections of the plan its move archived, expected at least {MovedFloor}.");

        Assert.True(
            missing.Count == 0,
            $"{record} no longer holds {missing.Count} entr(ies) it held before the move, unchanged and in their order: " +
            $"{string.Join("; ", missing)}. A record is append only across its live file and its archive.");
    }

    [Fact]
    public void EveryCheckpointTheRecordLandedBeforeTheMoveStillLandsAndEveryCitationInEitherRecordIsStillRead()
    {
        var git = Git();
        var now = Corpus.Read("docs/PROGRESS.md");
        var (built, planned) = (DuePoints.Built(now), DuePoints.Planned(now));

        foreach (var progress in Corpus.ArchivesOf("docs/PROGRESS.md"))
        {
            var before = Show(git, $"{MoveOf(git, progress)}^", progress.Record);

            var landed = DuePoints.Built(before)
                .Concat(DuePoints.Planned(before))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            // Scope, stated in advance: every point the record landed before each move, the plan's 152 checkpoints
            // of phases 0 to 18 among them.
            Assert.True(landed.Length >= 150, $"Read {landed.Length} points landed before the move, expected at least 150.");

            Assert.All(landed, point => Assert.True(DuePoints.HasLanded(point, built, planned), $"{point} landed before the move and does not now."));
        }

        // 17.2a and 22.14 land neither before the second move nor now.
        Assert.False(DuePoints.HasLanded("17.2a", built, planned), "17.2a lands now.");
        Assert.False(DuePoints.HasLanded("22.14", built, planned), "22.14 lands now.");

        // Each record's citations of either kind, read at the move from its live file and its archive, are the ones
        // read from the record before it, the changelog's quoted prior text left out in its archive as in itself.
        var read = 0;

        foreach (var archive in Corpus.Archives)
        {
            var move = MoveOf(git, archive);
            var held = Show(git, $"{move}^", archive.Record);
            var live = Show(git, move, archive.Record);
            var earlier = Show(git, move, archive.File);

            foreach (var marker in new[] { Corpus.Decision, Corpus.Obligation })
            {
                var then = Corpus.Citations(marker, held, archive.Record).Select(citation => citation.Detail).ToArray();
                var split = Corpus.Citations(marker, live, archive.Record)
                    .Concat(Corpus.Citations(marker, earlier, archive.File))
                    .Select(citation => citation.Detail)
                    .ToArray();

                Assert.Equal(then.Order(StringComparer.Ordinal), split.Order(StringComparer.Ordinal));

                read += then.Length;
            }
        }

        Assert.True(read >= 120, $"Read {read} citations in the documents before their moves, expected at least 120.");
    }

    [Fact]
    public void TheReadersFindAnArchivedEntryEditedAnEntryRemovedAndANewEntryWrittenToAnArchive()
    {
        var archive = new Corpus.Archive("docs/RECORD.md", "docs/archive/RECORD-before.md", Before: true);

        const string Before =
            "# RECORD.md\n\nA preamble.\n\n## Entries\n\n" +
            "### 1.1 - one   2026-09-08\nbuilt one\n\n" +
            "### 1.2 - two   2026-09-09\nbuilt two\n\n" +
            "### 2.0 planning - three   2026-09-10\nplanned\n";

        const string Live =
            "# RECORD.md\nIts entries before 2.0 stand in `docs/archive/RECORD-before.md`, read with this file as one record.\n\n" +
            "A preamble.\n\n## Entries\n\n" +
            "### 2.0 planning - three   2026-09-10\nplanned\n";

        var earlier =
            "The entries of `docs/RECORD.md` before 2.0, moved here whole. " + Corpus.TakesNoNewEntry + "\n\n" +
            "### 1.1 - one   2026-09-08\nbuilt one\n\n" +
            "### 1.2 - two   2026-09-09\nbuilt two\n\n";

        Assert.Equal(Before, Corpus.Joined(archive, Live, earlier));
        Assert.Empty(Missing(Before, Corpus.Joined(archive, Live, earlier)));

        // An archived entry edited: the pair is no longer the record before the move, and the entry is named.
        var edited = earlier.Replace("built one", "built 1", StringComparison.Ordinal);

        Assert.NotEqual(Before, Corpus.Joined(archive, Live, edited));
        Assert.Equal(["### 1.1 - one   2026-09-08"], Missing(Before, Corpus.Joined(archive, Live, edited)));

        // An entry removed from the pair: its entry and its heading are gone.
        var removed = earlier.Replace("### 1.2 - two   2026-09-09\nbuilt two\n\n", string.Empty, StringComparison.Ordinal);

        Assert.Equal(["### 1.2 - two   2026-09-09"], Missing(Before, Corpus.Joined(archive, Live, removed)));
        Assert.DoesNotContain("1.2 - two 2026-09-09", HeadingsIn(Corpus.Joined(archive, Live, removed)));

        // A new entry written to the archive: the archive is not as the move wrote it and names what it gained.
        var gained = earlier + "### 1.3 - four   2026-09-11\nbuilt four\n";

        Assert.NotEqual(earlier, gained);
        Assert.Equal(["1.3 - four 2026-09-11"], Added(earlier, gained));
        Assert.Empty(Added(earlier, earlier));

        // An entry moved out of its place is missing where it stood.
        var reordered = Before.Replace(
            "### 1.1 - one   2026-09-08\nbuilt one\n\n### 1.2 - two   2026-09-09\nbuilt two\n\n",
            "### 1.2 - two   2026-09-09\nbuilt two\n\n### 1.1 - one   2026-09-08\nbuilt one\n\n",
            StringComparison.Ordinal);

        Assert.Single(Missing(Before, reordered));

        // The changelog's order sets the archive's entries after the live file's last.
        Assert.EndsWith(
            "### 2.0 planning - three   2026-09-10\nplanned\n### 1.1 - one   2026-09-08\nbuilt one\n\n### 1.2 - two   2026-09-09\nbuilt two\n\n",
            Corpus.Joined(archive with { Before = false }, Live, earlier),
            StringComparison.Ordinal);

        // An archive moved from two places puts each block back before the live line it stood before, or last.
        var placed = archive with { Before = false, Places = [new("### 1.1 ", "### 2.0 "), new("### 1.2 ", null)] };

        Assert.Equal(
            "# RECORD.md\n\nA preamble.\n\n## Entries\n\n### 1.1 - one   2026-09-08\nbuilt one\n\n### 2.0 planning - three   2026-09-10\nplanned\n### 1.2 - two   2026-09-09\nbuilt two\n\n",
            Corpus.Joined(placed, Live, earlier));
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(placed with { Places = [new("### 1.1 ", "### 9.9 ")] }, Live, earlier));
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(placed with { Places = [new("### 1.2 ", null)] }, Live, earlier));

        // The superseded decisions' archive says it takes each newly superseded decision, and one saying so where it
        // takes none, or saying it takes none where it takes them, is refused.
        var taking = "The section of `docs/RECORD.md`. " + Corpus.TakesEachSuperseded + "\n\n### 1.1 - one   2026-09-08\nbuilt one\n\n";

        Assert.EndsWith("### 1.1 - one   2026-09-08\nbuilt one\n\n", Corpus.Joined(archive with { Before = false, TakesNew = true }, Live, taking), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(archive with { Before = false }, Live, taking));
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(archive with { Before = false, TakesNew = true }, Live, earlier));

        // A decision it takes goes whole at its section's top; anything else, or an entry of it edited, is named.
        const string Section = "Opening.\n\n---\n\n## Previously decided\n\n**Old** held.\n\nSuperseded by **Newer**.\n\n";
        var atTop = Section.Replace("## Previously decided\n\n", "## Previously decided\n\n**Gone** held.\n\nSuperseded by **Now**.\n\n", StringComparison.Ordinal);

        Assert.Empty(TakenOtherwiseThanAtTheTop(Section, Section));
        Assert.Empty(TakenOtherwiseThanAtTheTop(Section, atTop));
        Assert.Single(TakenOtherwiseThanAtTheTop(Section, Section + "**Gone** held.\n\n"));
        Assert.Single(TakenOtherwiseThanAtTheTop(Section, Section.Replace("**Old** held.", "**Old** held again.", StringComparison.Ordinal)));
        Assert.Single(TakenOtherwiseThanAtTheTop(Section, Section.Replace("## Previously decided\n\n", "## Previously decided\n\nA line.\n\n", StringComparison.Ordinal)));

        // A live file not naming its archive beneath its title, and an archive not opening on one line naming its
        // live file and saying it takes no new entry, are refused rather than read as a record.
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(archive, Before, earlier));
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(archive, Live, earlier[(earlier.IndexOf("\n\n", StringComparison.Ordinal) + 2)..]));
        Assert.Throws<InvalidOperationException>(() => Corpus.Joined(archive, Live, earlier.Replace(Corpus.TakesNoNewEntry, string.Empty, StringComparison.Ordinal)));
    }

    // The words each short row of the roster ends on, after the opening of its whole row.
    internal const string ShortRowEnds = " Everything else it asserts stands in its whole row in `docs/archive/checks-roster-history.md`, read with this file as one |";

    // The commit that first wrote a file.
    static string AddedBy(string git, string file)
    {
        var log = Shell.Run(git, ["log", "--diff-filter=A", "--format=%H", "--", file]);

        Assert.Equal(0, log.ExitCode);

        var adding = log.StandardOutput.Split((char)10, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToArray();

        Assert.True(adding.Length >= 1, $"No commit the history holds writes {file}, so the move cannot be read.");

        return adding[^1];
    }

    [Fact]
    public void EachRosterRowTheArchiveHoldsIsTheWholeRowItsMoveCutAndIsReadBackInItsShortRowsPlace()
    {
        var git = Git();
        var rows = Assert.Single(Corpus.RowArchives);
        var move = AddedBy(git, rows.File);
        var before = Show(git, $"{move}^", rows.Record).Split('\n');
        var now = Corpus.ReadAlone(rows.File);
        var archived = now.Split('\n').Where(line => line.StartsWith("| `", StringComparison.Ordinal)).ToArray();

        // Scope, stated in advance: the six rows longer than 5,000 characters the roster held before the move.
        Assert.Equal(6, archived.Length);

        // The archive takes no new entry and edits none: it stands as its move wrote it.
        Assert.Equal(Show(git, move, rows.File), now);

        // Every row the roster held over 5,000 characters, whole and in the roster's order, and no other.
        Assert.Equal(before.Where(line => line.StartsWith("| `", StringComparison.Ordinal) && line.Length > 5000), archived);

        // Read whole, the roster holds each whole row once where its short row stands, and the same checks in the same
        // order as its live table.
        var whole = Corpus.Read(rows.Record).Split('\n');
        var live = Corpus.ReadAlone(rows.Record).Split('\n');

        Assert.All(archived, row => Assert.Single(whole, line => line == row));
        Assert.Equal(
            live.Where(line => line.StartsWith("| `", StringComparison.Ordinal)).Select(line => line.Split('`')[1]),
            whole.Where(line => line.StartsWith("| `", StringComparison.Ordinal)).Select(line => line.Split('`')[1]));
        Assert.Equal(CoverageReported.Roster().Count, whole.Count(line => line.StartsWith("| `", StringComparison.Ordinal)));

        // Each short row says only the opening of its whole row, word for word, and names the archive.
        foreach (var row in archived)
        {
            var cell = row[..(row.IndexOf("` |", StringComparison.Ordinal) + 3)];
            var shortRow = Assert.Single(live, line => line.StartsWith(cell, StringComparison.Ordinal));

            Assert.EndsWith(ShortRowEnds, shortRow, StringComparison.Ordinal);
            Assert.StartsWith(shortRow[..^ShortRowEnds.Length].TrimEnd('.'), row, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EachPassageMovedOutOfClaudeMdStandsWholeBeneathItsDecisionAndIsReadBackWhereItStood()
    {
        var git = Git();
        var move = AddedBy(git, Assert.Single(Corpus.RowArchives).File);

        // Scope, stated in advance: the nightly rule's carve-outs and the bars rule's exceptions.
        Assert.Equal(2, Corpus.MovedOut.Length);

        foreach (var moved in Corpus.MovedOut)
        {
            var holding = Corpus.ReadAlone(moved.File).Split('\n');
            var at = Assert.Single(Enumerable.Range(0, holding.Length), index => holding[index].StartsWith(moved.Opens, StringComparison.Ordinal));
            var passage = holding[at];
            var decision = Regex.Match(moved.Names, @"\*\*([^*]+)\*\*").Groups[1].Value;

            // A paragraph of its own beneath its rule's decision.
            Assert.Equal(string.Empty, holding[at - 1]);
            Assert.StartsWith($"**{decision}**", holding[at - 2], StringComparison.Ordinal);

            // Whole and unchanged from the line it stood in before the move, and read back into that line.
            var stood = Assert.Single(Show(git, $"{move}^", moved.Record).Split('\n'), line => line.EndsWith(" " + passage, StringComparison.Ordinal));

            Assert.Contains(stood, Corpus.Read(moved.Record).Split('\n'));
            Assert.DoesNotContain(passage, Corpus.ReadAlone(moved.Record), StringComparison.Ordinal);
            Assert.Contains(moved.Names, Corpus.ReadAlone(moved.Record), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheRowAndPassageReadersPutBackOnlyWhatStandsOnceAndRefuseTheRest()
    {
        var rows = new Corpus.RowArchive("ROSTER.md", "docs/archive/ROSTER-rows.md");
        const string Archived = "The long rows of `ROSTER.md`. " + Corpus.TakesNoNewEntry + "\n\n| Check | Runs | Asserts |\n|---|---|---|\n| `long` | every CI run | the whole row |\n";
        const string Live = "| Check | Runs | Asserts |\n|---|---|---|\n| `short` | every CI run | as it is |\n| `long` | every CI run | the opening, in docs/archive/ROSTER-rows.md |\n";

        Assert.Equal(Live.Replace("the opening, in docs/archive/ROSTER-rows.md", "the whole row", StringComparison.Ordinal), Corpus.RowsBack(rows, Live, Archived));

        // A short row not naming the archive, an archived row with no short row or two, a live row naming the archive
        // no archived row stands for, and an archive not saying it takes no new entry, are each refused.
        Assert.Throws<InvalidOperationException>(() => Corpus.RowsBack(rows, Live.Replace(", in docs/archive/ROSTER-rows.md", string.Empty, StringComparison.Ordinal), Archived));
        Assert.Throws<InvalidOperationException>(() => Corpus.RowsBack(rows, Live.Replace("| `long`", "| `other`", StringComparison.Ordinal), Archived));
        Assert.Throws<InvalidOperationException>(() => Corpus.RowsBack(rows, Live + "| `long` | every CI run | again |\n", Archived));
        Assert.Throws<InvalidOperationException>(() => Corpus.RowsBack(rows, Live.Replace("as it is", "see docs/archive/ROSTER-rows.md", StringComparison.Ordinal), Archived));
        Assert.Throws<InvalidOperationException>(() => Corpus.RowsBack(rows, Live, Archived.Replace(Corpus.TakesNoNewEntry, string.Empty, StringComparison.Ordinal)));

        var moved = new Corpus.Moved("RULES.md", "It stands under **A decision**.", "docs/DECISIONS.md", "The passage");
        const string Rules = "**A rule.** Its opening. It stands under **A decision**.\n";
        const string Holding = "**A decision** Why.\n\nThe passage, whole.\n\n";

        Assert.Equal("**A rule.** Its opening. The passage, whole.\n", Corpus.MovedBack(moved, Rules, Holding));

        // The words naming the decision found other than once, or the passage, are refused.
        Assert.Throws<InvalidOperationException>(() => Corpus.MovedBack(moved, "**A rule.** Its opening.\n", Holding));
        Assert.Throws<InvalidOperationException>(() => Corpus.MovedBack(moved, Rules + Rules, Holding));
        Assert.Throws<InvalidOperationException>(() => Corpus.MovedBack(moved, Rules, Holding + "The passage again.\n"));
        Assert.Throws<InvalidOperationException>(() => Corpus.MovedBack(moved, Rules, "**A decision** Why.\n"));
    }
}
