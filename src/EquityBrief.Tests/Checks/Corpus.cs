using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Tests.Checks;

internal sealed record CorpusFinding(string File, int Line, string Detail);

// The corpus, as the checks over it read it.
internal static class Corpus
{
    internal static readonly string[] Specs =
        ["CLAUDE.md", "docs/ARCHITECTURE.html", "docs/SCHEMA.md", "docs/BUILD_PLAN.md", "docs/RUNBOOK.md"];

    internal static readonly string[] Records =
        ["docs/DECISIONS.md", "docs/PROGRESS.md", "docs/CHANGELOG.md"];

    // A document's finished part, moved whole into a file of its own and read with the live file as one wherever the
    // document is read. Before says where its entries stand: before the live file's entries, as the build record's
    // oldest do, or after them, as the changelog's do beneath its newest. Places, where the part moved from more than
    // one place, names each block by the start of the line opening it and the start of the live line it stood before,
    // null where it stood last. TakesNew marks the one archive that takes new entries, the superseded decisions'.
    // see: A document's finished part moves whole to an archive read with its live file as one, and only the superseded decisions' archive takes new entries
    internal sealed record Archive(string Record, string File, bool Before, IReadOnlyList<Place>? Places = null, bool TakesNew = false);

    internal sealed record Place(string Opens, string? Ahead);

    // Oldest first for each document, and read newest first, so each archive's blocks go in where the one after it
    // left the live file.
    internal static readonly Archive[] Archives =
    [
        new("docs/PROGRESS.md", "docs/archive/PROGRESS-phases-0-to-18.md", Before: true),
        new("docs/PROGRESS.md", "docs/archive/PROGRESS-phases-19-to-22.md", Before: true),
        new("docs/CHANGELOG.md", "docs/archive/CHANGELOG-to-2026-10-11.md", Before: false),
        new(
            "docs/CHANGELOG.md",
            "docs/archive/CHANGELOG-2026-10-12-to-2026-11-05.md",
            Before: false,
            [new("### 2026-11-05 - ", "## Entry format"), new("### 2026-11-03 - docs/BUILD_PLAN.md - 22.32's done condition", null)]),
        new("docs/DECISIONS.md", "docs/archive/DECISIONS-previously-decided.md", Before: false, TakesNew: true),
        new(
            "docs/BUILD_PLAN.md",
            "docs/archive/BUILD_PLAN-phases-0-to-22.md",
            Before: false,
            [new("## Phase 0: ", "## Phase 17: "), new("## Phase 18: ", "## Carried obligations"), new("## Phase 21: ", "## Phase 22: ")]),
    ];

    internal static IReadOnlyList<Archive> ArchivesOf(string record) =>
        [.. Archives.Where(archive => string.Equals(archive.Record, record, StringComparison.Ordinal))];

    internal static Archive ArchiveAt(string file) =>
        Archives.Single(archive => string.Equals(archive.File, file, StringComparison.Ordinal));

    // The words each archive's opening line carries beside its live file's path.
    internal const string TakesNoNewEntry = "This file takes no new entry.";

    internal const string TakesEachSuperseded = "This file takes each decision superseded from now on, at the section's top.";

    // A rules file's table rows too long to load with it, each moved whole to an archive of its own and read back in
    // place of the short row standing under its first cell's name, which names the archive.
    internal sealed record RowArchive(string Record, string File);

    internal static readonly RowArchive[] RowArchives = [new(".claude/rules/checks.md", "docs/archive/checks-roster-history.md")];

    // A passage moved whole out of a spec to stand as a paragraph of its own beneath the decision it came from, read
    // back in place of the words naming that decision, which the spec carries where the passage stood.
    internal sealed record Moved(string Record, string Names, string File, string Opens);

    internal static readonly Moved[] MovedOut =
    [
        new(
            "CLAUDE.md",
            "Its carve-outs, each citing the decision it came from, stand under **The nightly run is arithmetic only** in `docs/DECISIONS.md`.",
            "docs/DECISIONS.md",
            "The carve-outs named below are stated rather than left to be discovered"),
        new(
            "CLAUDE.md",
            "What is kept apart from the bars, and what alone reads it, stands under **Bars are never interpolated** in `docs/DECISIONS.md`.",
            "docs/DECISIONS.md",
            "History the operator pulls for the years before the store"),
    ];

    // The path-scoped rules, read from the directory rather than listed, so a
    // fifth rules file cannot be added outside every check at once. A list here
    // would be a second statement of what the directory holds, and the whole
    // point of the directory is that a session loads what its paths match.
    //
    // It refuses rather than returning what it found, because a directory read
    // is the one population shape that fails silently: an empty result leaves
    // every assertion over it of the "none of them disagreed" form, and the run
    // is green having read nothing. The floor guards a read that has emptied and
    // is not a count of the files, which `stated-counts` holds against CLAUDE.md.
    //
    // Repo-relative with forward slashes, which is the spelling `git show
    // --numstat` hands `changelog-reconciles` and the spelling `Read` turns into
    // a platform path. A `Path.Combine` here would be a backslash on Windows and
    // would match nothing in the history, green on one machine and right on the
    // other.
    internal const int RulesFloor = 4;

    internal static IReadOnlyList<string> Rules => RulesIn(Path.Combine(Repository.Root, ".claude", "rules"));

    internal static IReadOnlyList<string> RulesIn(string directory)
    {
        var found = Directory.Exists(directory)
            ? Directory.GetFiles(directory, "*.md")
                .Select(path => ".claude/rules/" + Path.GetFileName(path))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray()
            : [];

        if (found.Length < RulesFloor)
        {
            throw new InvalidOperationException(
                $"Read {found.Length} rules files from .claude/rules, expected at least {RulesFloor}. " +
                "A directory read that returned nothing would assert every property over an " +
                "empty set and report green having widened nothing, so this refuses instead.");
        }

        return found;
    }

    // The specs, with the rules files among them. One member rather than two,
    // because `pinned-constants` keys a dictionary on it and a path reachable
    // through two members would be two keys of one name.
    internal static IReadOnlyList<string> SpecsAndRules => [.. Specs, .. Rules];

    internal static IReadOnlyList<string> Documents =>
        [.. Specs, .. Rules, .. Records, .. Archives.Select(archive => archive.File), .. RowArchives.Select(archive => archive.File)];

    // A document with archives is read whole, each archive's entries in their place, each archived row in its short
    // row's place and each passage moved out back where it stood, so no check reading it can read the live file alone;
    // every other file is read as it stands.
    internal static string Read(string relative)
    {
        var archives = ArchivesOf(relative);
        var whole = archives.Count == 0 ? ReadAlone(relative) : Unpointed(archives, ReadAlone(relative));

        foreach (var archive in archives.Reverse())
        {
            whole = Into(archive, whole, ReadAlone(archive.File));
        }

        foreach (var rows in RowArchives.Where(rows => string.Equals(rows.Record, relative, StringComparison.Ordinal)))
        {
            whole = RowsBack(rows, whole, ReadAlone(rows.File));
        }

        foreach (var moved in MovedOut.Where(moved => string.Equals(moved.Record, relative, StringComparison.Ordinal)))
        {
            whole = MovedBack(moved, whole, ReadAlone(moved.File));
        }

        return whole;
    }

    // The live file with each archived row in place of the one row starting with the same first cell, that row naming
    // the archive. An archive not opening on one line naming its live file and saying it takes no new entry, a row with
    // no such short row or more than one, and a live row naming the archive that no archived row stands for, are
    // refused rather than read as the file.
    internal static string RowsBack(RowArchive archive, string live, string archived)
    {
        var opening = archived.IndexOf("\n\n", StringComparison.Ordinal);
        var first = opening < 0 ? string.Empty : archived[..opening];

        if (first.Length == 0 || first.Contains('\n') || !first.Contains(archive.Record, StringComparison.Ordinal) || !first.EndsWith(TakesNoNewEntry, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{archive.File} does not open with one line naming {archive.Record} and saying it takes no new entry.");
        }

        var lines = live.Split('\n');
        var back = 0;

        foreach (var row in archived[(opening + 2)..].Split('\n').Where(line => line.StartsWith("| `", StringComparison.Ordinal)))
        {
            var cell = row[..(row.IndexOf("` |", StringComparison.Ordinal) + 3)];
            var at = lines.Select((line, index) => (line, index)).Where(pair => pair.line.StartsWith(cell, StringComparison.Ordinal)).Select(pair => pair.index).ToArray();

            if (at.Length != 1 || !lines[at[0]].Contains(archive.File, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"{archive.Record} holds {at.Length} row(s) starting {cell}, where one naming {archive.File} stands for its archived row.");
            }

            lines[at[0]] = row;
            back++;
        }

        var naming = lines.Count(line => line.Contains(archive.File, StringComparison.Ordinal));

        if (back == 0 || naming != 0)
        {
            throw new InvalidOperationException($"{archive.Record} holds {naming} row(s) naming {archive.File} that no archived row stands for, of {back} put back.");
        }

        return string.Join('\n', lines);
    }

    // The spec with the moved passage back in place of the words naming its decision, the passage being the one line
    // of the file it moved to opening as it says. Either found other than once is refused.
    internal static string MovedBack(Moved moved, string live, string holding)
    {
        var passages = holding.Split('\n').Where(line => line.StartsWith(moved.Opens, StringComparison.Ordinal)).ToArray();
        var names = Regex.Matches(live, Regex.Escape(moved.Names)).Count;

        if (passages.Length != 1 || names != 1)
        {
            throw new InvalidOperationException($"{moved.File} holds {passages.Length} line(s) opening \"{moved.Opens}\" and {moved.Record} names its decision {names} time(s), where each is once.");
        }

        return live.Replace(moved.Names, passages[0], StringComparison.Ordinal);
    }

    // One file as it stands, a live record without its archive among them.
    internal static string ReadAlone(string relative) =>
        File.ReadAllText(Path.Combine(Repository.Root, relative.Replace('/', Path.DirectorySeparatorChar)));

    // The record whole, from its live file and its archive: the live file without the line beneath its title naming
    // the archive, and the archive's entries without its opening line and the blank line after it, set before the
    // live file's first entry or after its last. A live file not naming its archive there, or an archive not opening
    // on one line naming its live file and saying it takes no new entry, is refused rather than read as a record.
    internal static string Joined(Archive archive, string live, string earlier) =>
        Into(archive, Unpointed([archive], live), earlier);

    // The live file without the line beneath its title, which names every archive it has.
    static string Unpointed(IReadOnlyList<Archive> archives, string live)
    {
        var title = live.IndexOf('\n');
        var named = title < 0 ? -1 : live.IndexOf('\n', title + 1);

        foreach (var archive in archives)
        {
            if (named < 0 || !live[(title + 1)..named].Contains(archive.File, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"{archive.Record} does not name {archive.File} on the line beneath its title.");
            }
        }

        return live[..(title + 1)] + live[(named + 1)..];
    }

    // The archive's entries set into the document read so far, refused where the archive does not open on one line
    // naming its live file and saying what it takes.
    static string Into(Archive archive, string record, string earlier)
    {
        var opening = earlier.IndexOf("\n\n", StringComparison.Ordinal);
        var first = opening < 0 ? string.Empty : earlier[..opening];

        if (first.Length == 0
            || first.Contains('\n')
            || !first.Contains(archive.Record, StringComparison.Ordinal)
            || !first.EndsWith(archive.TakesNew ? TakesEachSuperseded : TakesNoNewEntry, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{archive.File} does not open with one line naming {archive.Record} and saying what it takes.");
        }

        var entries = earlier[(opening + 2)..];

        if (archive.Places is { } places)
        {
            return Placed(archive, record, entries, places);
        }

        if (!archive.Before)
        {
            return record + entries;
        }

        var marker = record.IndexOf("\n## Entries\n", StringComparison.Ordinal);

        if (marker < 0)
        {
            throw new InvalidOperationException($"{archive.Record} holds no entries section to set its archive's entries in.");
        }

        var next = Regex.Match(record[marker..], "^### ", RegexOptions.Multiline);
        var at = next.Success ? marker + next.Index : record.Length;

        return record.Insert(at, entries);
    }

    // An archive moved from more than one place: its entries cut at the line opening each block, each block set before
    // the one live line starting as its place says, or after the last line where its place names none. A block not
    // found where its place says, or a live line found other than once, is refused rather than read as the document.
    static string Placed(Archive archive, string record, string entries, IReadOnlyList<Place> places)
    {
        var starts = new List<int>();

        foreach (var place in places)
        {
            var from = starts.Count == 0 ? 0 : starts[^1] + 1;
            var at = starts.Count == 0
                ? (entries.StartsWith(place.Opens, StringComparison.Ordinal) ? 0 : -1)
                : LineStarting(entries, place.Opens, from);

            if (at < 0)
            {
                throw new InvalidOperationException($"{archive.File} holds no block opening \"{place.Opens}\" where its place says.");
            }

            starts.Add(at);
        }

        var whole = record;

        for (var index = 0; index < places.Count; index++)
        {
            var block = entries[starts[index]..(index + 1 < starts.Count ? starts[index + 1] : entries.Length)];

            if (places[index].Ahead is not { } ahead)
            {
                whole += block;

                continue;
            }

            var found = Regex.Matches(whole, "^" + Regex.Escape(ahead), RegexOptions.Multiline);

            if (found.Count != 1)
            {
                throw new InvalidOperationException($"{archive.Record} holds {found.Count} lines starting \"{ahead}\", where its archive's block goes before one.");
            }

            whole = whole.Insert(found[0].Index, block);
        }

        return whole;
    }

    // The first line at or after an index starting with the text, or -1.
    static int LineStarting(string text, string opens, int from)
    {
        var at = text.IndexOf("\n" + opens, Math.Max(0, from - 1), StringComparison.Ordinal);

        return at < 0 ? -1 : at + 1;
    }

    // Every decision name, in document order, and which of them sit under
    // "Previously decided".
    internal static IReadOnlyList<string> DecisionNames(string decisions) =>
        Regex.Matches(decisions, @"^\*\*([^*]+)\*\*", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .ToArray();

    internal static IReadOnlyList<string> SupersededNames(string decisions)
    {
        var marker = decisions.IndexOf("## Previously decided", StringComparison.Ordinal);

        return marker < 0 ? [] : DecisionNames(decisions[marker..]);
    }

    // A citation is the same string in a document and in code, so one reader
    // covers both. The patterns are assembled from parts so this file never
    // contains the form it looks for, which would otherwise need an exemption
    // written down somewhere and remembered.
    //
    // The document form is parenthesised. The code form is a comment whose whole
    // content is the citation, which is what keeps prose describing the form
    // from reading as a use of it.
    //
    // Two markers, assembled the same way for the same reason. A decision
    // citation names a decision; an obligation citation names a row in
    // BUILD_PLAN's carried obligations table.
    internal const string Decision = "see";
    internal const string Obligation = "owes";

    static string InADocument(string marker) => @"\(" + marker + @": ([^)]+)\)";

    static string InCode(string marker) => @"^\s*(//\s*)?" + marker + @": (.+?)\s*(-->)?\s*$";

    internal static IReadOnlyList<CorpusFinding> Citations(string text, string file) =>
        Citations(Decision, text, file);

    // One reader for both markers rather than two readers that drift. The
    // marker is passed in, so this file still never contains either form.
    internal static IReadOnlyList<CorpusFinding> Citations(string marker, string text, string file)
    {
        var found = new List<CorpusFinding>();
        var lines = text.Split((char)10);

        // A quoted line in CHANGELOG.md is prior text, which that file's own
        // format section declares it to be. It is a record of what a document
        // said and not a statement this corpus makes, so a citation inside one
        // is a citation being reported rather than made.
        //
        // Without this, superseding a decision whose citation sits in a passage
        // the changelog has to quote makes no-superseded-citation red, and the
        // only ways out are worse than the fault: paraphrasing prior text that
        // the format requires verbatim, or editing a record that is append only.
        // The reader is what was wrong, and it was wrong in the direction this
        // harness names, reading a record of a thing as the thing.
        var record = IsChangelog(file);

        for (var index = 0; index < lines.Length; index++)
        {
            if (record && Regex.IsMatch(lines[index], @"^\s*>"))
            {
                continue;
            }

            foreach (Match match in Regex.Matches(lines[index], InADocument(marker)))
            {
                // Decoded, because a citation inside ARCHITECTURE.html is HTML.
                // The one decision whose name carries an ampersand could not be
                // cited from that document at all before this: written properly
                // as an entity it resolved to nothing, and written raw it would
                // have put invalid markup in the document to satisfy a reader.
                // Decoding is a no-op for every name that carries no entity.
                found.Add(new CorpusFinding(
                    file,
                    index + 1,
                    WebUtility.HtmlDecode(match.Groups[1].Value).Trim()));
            }

            var comment = Regex.Match(lines[index], InCode(marker));

            if (comment.Success)
            {
                found.Add(new CorpusFinding(file, index + 1, comment.Groups[2].Value.Trim()));
            }
        }

        return found;
    }

    // The changelog's live file and its archives, each of which quotes prior text.
    static bool IsChangelog(string file)
    {
        var path = file.Replace('\\', '/');

        return path.EndsWith("docs/CHANGELOG.md", StringComparison.Ordinal)
            || ArchivesOf("docs/CHANGELOG.md").Any(archive => path.EndsWith(archive.File, StringComparison.Ordinal));
    }

    internal static IReadOnlyList<string> SourceAndDocuments()
    {
        var files = new List<string>(Documents.Select(document =>
            Path.Combine(Repository.Root, document.Replace('/', Path.DirectorySeparatorChar))));

        files.AddRange(Repository.SourceFiles());
        files.AddRange(Repository.ProjectFiles());

        return files;
    }
}
