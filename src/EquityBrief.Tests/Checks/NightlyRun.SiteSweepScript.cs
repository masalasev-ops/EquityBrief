using EquityBrief.Core.Configuration;

namespace EquityBrief.Tests.Checks;

// tools/site-sweep sweeps every page from a clean copy of main's own commit as the night is built, into the same folder of nights,
// with the read surface beside the worker in it: so the one command after a merge sweeps the merged pages whatever build the
// checkout holds, a copy another job built with the worker alone has the surface built into it, and a main holding a commit
// origin/main lacks is refused before any worker exists. Read in its check mode over temporary repositories as the others are.
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
// see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
public partial class NightlyRun
{
    [Fact]
    public void TheSweepOfEveryPageRunsFromACleanCopyOfMainWithItsOwnReadSurfaceAndRefusesAMainAheadOfTheRemote()
    {
        if (Tools() is not var (git, bash))
        {
            return;
        }

        using var checkout = new Checkout(git, bash);
        var copy = Path.Combine(checkout.Data, NightBuild.CopiesFolder, Short(checkout.First));

        // By hand and as Sunday's task calls it alike: main's own commit, its worker and its surface to build.
        foreach (string[] flags in new string[][] { [], ["--nights"] })
        {
            var clean = checkout.CheckWith("site-sweep", null, flags);

            Assert.True(clean.ExitCode == 0, clean.Output);
            Assert.Contains($"site-sweep: would run {checkout.First}, built from {Short(checkout.First)}", clean.StandardOutput, StringComparison.Ordinal);
            AssertNames(copy + ", to build, its read surface to build", clean.StandardOutput);
            AssertNames("site-sweep: data root " + checkout.Data, clean.StandardOutput);
            Assert.Contains("then sweep every page of the newest night and of the twenty nights before it", clean.StandardOutput, StringComparison.Ordinal);
        }

        var unknown = checkout.CheckWith("site-sweep", null, ["--main-pages"]);

        Assert.Equal(1, unknown.ExitCode);
        Assert.Contains("site-sweep: '--main-pages' is not an argument this script takes", unknown.StandardError, StringComparison.Ordinal);

        // A copy the off-peak run built of the same commit holds the worker alone: it is run as it is, its surface built into it.
        static void Built(string copy, string project, string assembly)
        {
            var build = Path.Combine(copy, "src", project, "bin", "Release", Repository.Framework);

            Directory.CreateDirectory(build);
            File.WriteAllText(Path.Combine(build, assembly), "built already");
        }

        Built(copy, "EquityBrief.Worker", NightBuild.WorkerAssembly);

        var worker = checkout.CheckWith("site-sweep", null, []);

        Assert.True(worker.ExitCode == 0, worker.Output);
        AssertNames(copy + ", built already, its read surface to build", worker.StandardOutput);

        Built(copy, "EquityBrief.Api", NightBuild.SurfaceAssembly);
        AssertNames(copy + ", built already, its read surface built already", checkout.CheckWith("site-sweep", null, []).StandardOutput);

        // The surface is built before the worker starts, and the worker runs the sweep of every page.
        var script = File.ReadAllText(Repository.Tool("site-sweep"));
        var into = script.LastIndexOf("dotnet build \"$copy/src/EquityBrief.Api\" -c Release", StringComparison.Ordinal);

        Assert.True(into > 0 && script.IndexOf("exec dotnet \"$built\" site-sweep --nights", StringComparison.Ordinal) > into);

        // On a branch holding a commit of its own main's commit is built, and a main ahead of origin/main is refused.
        checkout.Run("checkout", "-q", "-b", "other");
        checkout.Commit("branch");

        var onBranch = checkout.CheckWith("site-sweep", null, []);

        Assert.True(onBranch.ExitCode == 0, onBranch.Output);
        Assert.Contains($"built from {Short(checkout.First)}, main's own commit while the checkout is on 'other'", onBranch.StandardOutput, StringComparison.Ordinal);

        checkout.Run("checkout", "-q", "main");
        checkout.Commit("two");

        var ahead = checkout.CheckWith("site-sweep", null, []);

        Assert.Equal(1, ahead.ExitCode);
        Assert.Contains("site-sweep: refused before any worker exists: main holds 1 commit(s) origin/main does not have, so no build was made from it", ahead.StandardError, StringComparison.Ordinal);
        Assert.Equal(string.Empty, ahead.StandardOutput.Trim());
    }
}
