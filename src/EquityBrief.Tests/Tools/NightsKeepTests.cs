namespace EquityBrief.Tests.Tools;

// tools/nights-keep, which the seven scripts building the main checkout's commit call to move a built copy into place, asked
// again where the system refuses the move, and once their copy is built or reused and touched: three folders under the data root's folder of nights kept, this run's copy, the one night.build names and
// the most recently touched besides those, every other copy and a stale partial removed, a copy that cannot be removed
// left whole and named on stderr with the run carried on, and nothing outside the folder touched. The operator's ruling of 2026-10-25,
// item 4.
// see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
public class NightsKeepTests
{
    static readonly string[] Scripts = ["nightly", "localrun", "monthly", "offpeak", "ledger-build", "verdict-sums", "site-sweep"];

    const string Call = "keep_nights \"$copies\" \"$copy\" \"$data/night.build\"";

    // The data root's folder of nights, as the scripts name it.
    const string Nights = "nights";

    // The helper sourced and called as a script calls it, over the folders named.
    static ShellResult Keep(string bash, string copies, string copy, string build) =>
        Shell.Run(bash, ["-c", ". \"$1\" && keep_nights \"$2\" \"$3\" \"$4\"", "keep", Forward(Repository.Tool("nights-keep")), Forward(copies), Forward(copy), Forward(build)]);

    const string Place = "place_night \"$copy.partial\" \"$copy\"";

    // The move called as a script calls it, over a system refusing it the number of times given: each ask writes a line to
    // the file named and each wait one beside it, and no wait is slept.
    static ShellResult Placed(string bash, string copy, string asks, int refusals) =>
        Shell.Run(
            bash,
            [
                "-c",
                "set -e; . \"$1\"; sleep() { echo \"$1\" >> \"$asks.waits\"; }; "
                + "mv() { echo asked >> \"$asks\"; if [ \"$(wc -l < \"$asks\")\" -le \"$refusals\" ]; then echo 'Permission denied' >&2; return 1; fi; command mv \"$@\"; }; "
                + "copy=\"$2\"; asks=\"$3\"; refusals=\"$4\"; " + Place + "; echo went on",
                "place",
                Forward(Repository.Tool("nights-keep")),
                Forward(copy),
                Forward(asks),
                refusals.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ]);

    static string Forward(string path) => path.Replace('\\', '/');

    static string[] Folders(string folder) =>
        [.. Directory.GetDirectories(folder).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];

    [Fact]
    public void ARunKeepsItsCopyTheNightsBuildAndTheNewestBesideThemAndRemovesEveryOtherCopyAndAStalePartial()
    {
        var bash = Shell.Bash();

        if (bash is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines here carry a bash.");
            return;
        }

        using var root = new TemporaryDirectory();
        var data = Path.Combine(root.Path, "data");
        var nights = Path.Combine(data, Nights);
        var beside = Path.Combine(data, "beside");
        var build = Path.Combine(data, "night.build");
        var start = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        // Six copies touched an hour apart, oldest first, a partial an earlier run left touched after them all, and a
        // folder beside the folder of nights.
        string[] commits = ["aaaaaaaaaaaa", "bbbbbbbbbbbb", "cccccccccccc", "dddddddddddd", "eeeeeeeeeeee", "ffffffffffff"];

        for (var at = 0; at < commits.Length; at++)
        {
            var folder = Path.Combine(nights, commits[at]);

            Directory.CreateDirectory(Path.Combine(folder, "src"));
            File.WriteAllText(Path.Combine(folder, "src", "built.txt"), commits[at]);
            Directory.SetLastWriteTimeUtc(folder, start.AddHours(at));
        }

        var partial = Path.Combine(nights, "gggggggggggg.partial");

        Directory.CreateDirectory(partial);
        File.WriteAllText(Path.Combine(partial, "half.txt"), "left by a run that stopped");
        Directory.SetLastWriteTimeUtc(partial, start.AddHours(10));
        Directory.CreateDirectory(beside);
        File.WriteAllText(Path.Combine(beside, "kept.txt"), "outside the folder of nights");

        // night.build names b's whole commit, as the night writes it.
        File.WriteAllText(build, "bbbbbbbbbbbb" + new string('0', 28) + "\n");

        // This run's copy is c: kept are c, b, which night.build names, and f, the newest touched besides them; a, d, e
        // and the partial are removed, and the folder beside and night.build are left alone.
        var kept = Keep(bash, nights, Path.Combine(nights, "cccccccccccc"), build);

        Assert.True(kept.ExitCode == 0, kept.Output);
        Assert.Equal(["bbbbbbbbbbbb", "cccccccccccc", "ffffffffffff"], Folders(nights));
        Assert.Equal("", kept.StandardError);
        Assert.Equal(["beside", "nights"], Folders(data));
        Assert.Equal("outside the folder of nights", File.ReadAllText(Path.Combine(beside, "kept.txt")));
        Assert.StartsWith("bbbbbbbbbbbb", File.ReadAllText(build), StringComparison.Ordinal);

        // Run again with nothing named: c, its copy, and f, the newest besides it, kept, b removed.
        File.Delete(build);

        var unnamed = Keep(bash, nights, Path.Combine(nights, "cccccccccccc"), build);

        Assert.True(unnamed.ExitCode == 0, unnamed.Output);
        Assert.Equal(["cccccccccccc", "ffffffffffff"], Folders(nights));

        // A folder that is not the data root's folder of nights is refused whole, named on stderr, and nothing in it
        // removed.
        var other = Keep(bash, data, nights, build);

        Assert.True(other.ExitCode == 0, other.Output);
        Assert.Equal(["beside", "nights"], Folders(data));
        Assert.Contains("is not the data root's folder of nights, so no copy was removed", other.StandardError, StringComparison.Ordinal);

        // On Windows a copy whose file another process holds open cannot be removed: it is named in one line on
        // stderr and the run carries on, exiting nought. The copy is left whole, the files not open at that moment among
        // them, since a run of days may still read them; and once nothing holds it the next run removes it.
        if (OperatingSystem.IsWindows())
        {
            var held = Path.Combine(nights, "hhhhhhhhhhhh");

            Directory.CreateDirectory(Path.Combine(held, "bin"));
            File.WriteAllText(Path.Combine(held, "open.txt"), "held");
            File.WriteAllText(Path.Combine(held, "bin", "read-later.txt"), "not open yet");
            Directory.SetLastWriteTimeUtc(held, start);

            using (new FileStream(Path.Combine(held, "open.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var blocked = Keep(bash, nights, Path.Combine(nights, "cccccccccccc"), build);

                Assert.True(blocked.ExitCode == 0, blocked.Output);
                Assert.Equal($"nights: could not remove {Forward(held)}", Assert.Single(blocked.StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('\r'));
                Assert.Equal("not open yet", File.ReadAllText(Path.Combine(held, "bin", "read-later.txt")));
                Assert.Equal(["cccccccccccc", "ffffffffffff", "hhhhhhhhhhhh"], Folders(nights));
            }

            var let = Keep(bash, nights, Path.Combine(nights, "cccccccccccc"), build);

            Assert.True(let.ExitCode == 0, let.Output);
            Assert.Equal("", let.StandardError);
            Assert.Equal(["cccccccccccc", "ffffffffffff"], Folders(nights));
        }
    }

    [Fact]
    public async Task ABuiltCopyTheSystemWillNotMoveIsAskedAgainASecondApartAndOneRefusedEveryTimeEndsTheRun()
    {
        var bash = Shell.Bash();

        if (bash is null)
        {
            Assert.False(OperatingSystem.IsWindows(), "Windows machines here carry a bash.");
            return;
        }

        using var root = new TemporaryDirectory();

        string Copy(string commit)
        {
            var copy = Path.Combine(root.Path, commit);

            Directory.CreateDirectory(copy + ".partial");
            File.WriteAllText(Path.Combine(copy + ".partial", "built.txt"), commit);

            return copy;
        }

        // Each case: the refusals before the move is allowed, the asks made and the waits of one second between them.
        foreach (var (commit, refusals, asks) in new[] { ("aaaaaaaaaaaa", 0, 1), ("bbbbbbbbbbbb", 2, 3), ("cccccccccccc", 119, 120) })
        {
            var copy = Copy(commit);
            var counted = Path.Combine(root.Path, commit + ".asks");
            var placed = Placed(bash, copy, counted, refusals);

            Assert.True(placed.ExitCode == 0, placed.Output);
            Assert.Equal(commit, File.ReadAllText(Path.Combine(copy, "built.txt")));
            Assert.False(Directory.Exists(copy + ".partial"));
            Assert.Equal(asks, File.ReadAllLines(counted).Length);
            Assert.Equal(Enumerable.Repeat("1", refusals), refusals == 0 ? [] : File.ReadAllLines(counted + ".waits"));
            Assert.Equal(refusals == 0 ? "" : $"nights: the copy moved into place on try {asks}", placed.StandardError.Trim());
            Assert.Equal("went on", placed.StandardOutput.Trim());
        }

        // Refused every time: 120 asks, the reason said in the system's own words, the script ended before its next line and
        // no copy under its own name for another run to start from.
        var held = Copy("dddddddddddd");
        var all = Path.Combine(root.Path, "dddddddddddd.asks");
        var refused = Placed(bash, held, all, int.MaxValue);

        Assert.Equal(1, refused.ExitCode);
        Assert.Equal(120, File.ReadAllLines(all).Length);
        Assert.Equal("nights: the copy was not moved into place in 120 tries: Permission denied", refused.StandardError.Trim());
        Assert.Equal("", refused.StandardOutput.Trim());
        Assert.False(Directory.Exists(held));

        // On Windows a file held open inside the copy refuses the move as it does on the machine, and the move is made once
        // it is let go, the waits slept.
        if (OperatingSystem.IsWindows())
        {
            var open = Copy("eeeeeeeeeeee");
            var file = new FileStream(Path.Combine(open + ".partial", "built.txt"), FileMode.Open, FileAccess.Read, FileShare.None);
            var placing = Task.Run(() => Shell.Run(bash, ["-c", "set -e; . \"$1\"; place_night \"$2.partial\" \"$2\"", "place", Forward(Repository.Tool("nights-keep")), Forward(open)]));

            await Task.Delay(TimeSpan.FromSeconds(4));
            Assert.False(placing.IsCompleted, "The move was not refused while a file in the copy was held open.");
            await file.DisposeAsync();

            var made = await placing;

            Assert.True(made.ExitCode == 0, made.Output);
            Assert.StartsWith("nights: the copy moved into place on try ", made.StandardError, StringComparison.Ordinal);
            Assert.Equal("eeeeeeeeeeee", File.ReadAllText(Path.Combine(open, "built.txt")));
        }
    }

    [Fact]
    public void EachOfTheSevenScriptsPlacesItsCopyOnceBuiltAndKeepsTheFolderOfNightsOnceItIsTouchedAndBeforeTheWorkerStarts()
    {
        foreach (var script in Scripts)
        {
            var text = File.ReadAllText(Repository.Tool(script));
            var sourced = text.IndexOf(". \"$root/tools/nights-keep\"", StringComparison.Ordinal);
            var built = text.IndexOf("dotnet build \"$copy.partial/", StringComparison.Ordinal);
            var placed = text.IndexOf(Place, StringComparison.Ordinal);
            var touched = text.IndexOf("touch \"$copy\"", StringComparison.Ordinal);
            var called = text.IndexOf(Call, StringComparison.Ordinal);
            var worker = text.IndexOf("dotnet \"$built\"", StringComparison.Ordinal);

            Assert.True(sourced > 0 && built > sourced && placed > built && touched > placed, $"{script} does not move its built copy into place through tools/nights-keep.");
            Assert.True(called > touched && worker > called, $"{script} does not keep the folder of nights between touching its copy and starting the worker.");
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, System.Text.RegularExpressions.Regex.Escape(Call)));
        }

        // The night no longer removes a copy by its age.
        Assert.DoesNotContain("-mtime", File.ReadAllText(Repository.Tool("nightly")), StringComparison.Ordinal);
    }
}
