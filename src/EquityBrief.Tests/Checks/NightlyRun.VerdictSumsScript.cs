using EquityBrief.Core.Configuration;

namespace EquityBrief.Tests.Checks;

// tools/verdict-sums works the verdict sums from a clean copy of main's own commit as the night is built, into the same folder
// of nights, reusing a copy a night built, building main's commit and not the branch's where the checkout is on a branch, and
// refusing a main holding a commit origin/main lacks before any worker exists; it names no secrets file, since the sums ask
// nothing a key opens. Read in its check mode over temporary repositories as the off-peak run's script is.
// see: The verdict sums run weekly and after each monthly run as a job of their own, and store every figure the pages draw
// see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main
public partial class NightlyRun
{
    [Fact]
    public void TheVerdictSumsScriptRunsFromACleanCopyOfMainWhateverTheBranchReusesANightsCopyAndRefusesAMainAheadOfTheRemote()
    {
        if (Tools() is not var (git, bash))
        {
            return;
        }

        using var checkout = new Checkout(git, bash);

        // Clean, on main, at origin/main: the run would build the checkout's own commit into the night's folder of copies,
        // with the store named from the checkout, and then wait for the six runs and work the sums.
        var clean = checkout.CheckWith("verdict-sums", null, []);

        Assert.True(clean.ExitCode == 0, clean.Output);
        Assert.Contains($"verdict-sums: would run {checkout.First}, built from {Short(checkout.First)}", clean.StandardOutput, StringComparison.Ordinal);
        AssertNames(Path.Combine(checkout.Data, NightBuild.CopiesFolder, Short(checkout.First)) + ", to build", clean.StandardOutput);
        AssertNames("verdict-sums: data root " + checkout.Data, clean.StandardOutput);
        Assert.Contains("verdict-sums: would wait for the night, the AI stock picker, the picks proof, the site sweep, a fill check and the monthly run, then read the Treasury's bills and work each rule's account", clean.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("writing the proof page", clean.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("secrets", clean.StandardOutput, StringComparison.Ordinal);

        // The proof mode says it writes the proof page and no row, and an argument the script does not take is refused.
        var proof = checkout.CheckWith("verdict-sums", null, ["--proof"]);

        Assert.True(proof.ExitCode == 0, proof.Output);
        Assert.Contains("then read the Treasury's bills and work each rule's account, writing the proof page and no row", proof.StandardOutput, StringComparison.Ordinal);

        var unknown = checkout.CheckWith("verdict-sums", null, ["--again"]);

        Assert.Equal(1, unknown.ExitCode);
        Assert.Contains("verdict-sums: '--again' is not an argument this script takes", unknown.StandardError, StringComparison.Ordinal);

        // A copy a night built of the same commit is run as it is.
        var build = Path.Combine(checkout.Data, NightBuild.CopiesFolder, Short(checkout.First), "src", "EquityBrief.Worker", "bin", "Release", Repository.Framework);

        Directory.CreateDirectory(build);
        File.WriteAllText(Path.Combine(build, NightBuild.WorkerAssembly), "a worker built already");

        var reused = checkout.CheckWith("verdict-sums", null, []);

        Assert.True(reused.ExitCode == 0, reused.Output);
        AssertNames(Path.Combine(checkout.Data, NightBuild.CopiesFolder, Short(checkout.First)) + ", built already", reused.StandardOutput);

        // On a branch holding a commit of its own: main's commit is built and the branch's is not, the line naming the branch.
        checkout.Run("checkout", "-q", "-b", "other");
        var branchCommit = checkout.Commit("branch");

        var onBranch = checkout.CheckWith("verdict-sums", null, []);

        Assert.True(onBranch.ExitCode == 0, onBranch.Output);
        Assert.Contains($"verdict-sums: would run {checkout.First}, built from {Short(checkout.First)}, main's own commit while the checkout is on 'other'", onBranch.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain(Short(branchCommit), onBranch.StandardOutput, StringComparison.Ordinal);
        Assert.Equal(string.Empty, onBranch.StandardError.Trim());

        // Main ahead of origin/main: refused before any worker exists, on stderr, naming the count, whichever branch the
        // checkout is on.
        checkout.Run("checkout", "-q", "main");
        checkout.Commit("two");

        var ahead = checkout.CheckWith("verdict-sums", null, []);

        Assert.Equal(1, ahead.ExitCode);
        Assert.Contains("verdict-sums: refused before any worker exists: main holds 1 commit(s) origin/main does not have, so no build was made from it", ahead.StandardError, StringComparison.Ordinal);
        Assert.Equal(string.Empty, ahead.StandardOutput.Trim());

        checkout.Run("checkout", "-q", "other");

        var aheadFromBranch = checkout.CheckWith("verdict-sums", null, []);

        Assert.Equal(1, aheadFromBranch.ExitCode);
        Assert.Contains("main holds 1 commit(s) origin/main does not have, so no build was made from it", aheadFromBranch.StandardError, StringComparison.Ordinal);
    }
}
