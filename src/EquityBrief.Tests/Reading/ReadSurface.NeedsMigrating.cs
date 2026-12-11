using System.Net;
using EquityBrief.Data.Migrations;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The 23.7 correction: every page over a store behind the checkout opens with "The store needs migrating." as a banner, and
// the merge step runs the migrations it carries: `tools/merge` merges, fast-forwards main and migrates, in that order, and
// its Windows wrapper hands the work to it.
// see: A merge carrying a migration applies it in the merge step, and every page over a store behind says it needs migrating
public partial class ReadSurface
{
    [Fact]
    public async Task EveryPageOverAStoreBehindSaysTheStoreNeedsMigrating()
    {
        using var store = new TemporaryStore();

        new MigrationRunner([.. SchemaMigrations.All.Where(migration => migration.Version <= 23)]).Apply(store.DatabaseFile);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        foreach (var route in new[] { "/screens/tonight", "/screens/history", "/screens/loop", "/screens/home", "/screens/marking" })
        {
            var body = WebUtility.HtmlDecode(await client.GetStringAsync(route));

            Assert.Contains("<p class=\"banner\" role=\"status\" data-schema=\"23\"", body, StringComparison.Ordinal);
            Assert.Contains("<b>" + SinglePageApp.NeedsMigrating + "</b>", body, StringComparison.Ordinal);
        }

        Assert.Equal("The store needs migrating.", SinglePageApp.NeedsMigrating);

        var merge = File.ReadAllText(Path.Combine(Repository.Root, "tools", "merge"));
        // From the 24.47 correction of 2026-11-28 the writers verb asked after the lock and before the merge.
        var steps = new[] { "night.lock", "if ! dotnet run --project src/EquityBrief.Worker -- writers $migrating; then", "gh pr merge \"$number\" --merge --delete-branch", "git checkout main", "git pull --ff-only", "-- migrate" }
            .Select(step => merge.IndexOf(step, StringComparison.Ordinal))
            .ToArray();

        Assert.All(steps, at => Assert.True(at > 0));
        Assert.Equal(steps.Order(), steps);
        Assert.Contains("run-bash.ps1') 'merge' @args", File.ReadAllText(Path.Combine(Repository.Root, "tools", "merge.ps1")), StringComparison.Ordinal);
    }

    // A scheduled worker verb runs the worker's Release build with no build of its own, so the merge step builds that same build
    // from the merged main once it has migrated, and a build that fails ends the merge step with an error naming what to run.
    // see: The merge step builds the worker in Release, so every scheduled worker verb runs the merged code
    [Fact]
    public void TheMergeStepBuildsTheWorkerInReleaseThatEveryScheduledWorkerVerbRuns()
    {
        var merge = File.ReadAllText(Path.Combine(Repository.Root, "tools", "merge"));
        var scheduled = File.ReadAllText(Path.Combine(Repository.Root, "tools", "scheduled"));
        const string Build = "if ! dotnet build src/EquityBrief.Worker -c Release";

        Assert.Contains("dotnet run --no-build --project src/EquityBrief.Worker -c Release -- \"$job\"", scheduled, StringComparison.Ordinal);
        Assert.True(merge.IndexOf(Build, StringComparison.Ordinal) > merge.IndexOf("-- migrate", StringComparison.Ordinal), "the worker's Release build follows the migrations");
        Assert.DoesNotContain("exec dotnet run", merge, StringComparison.Ordinal);
        Assert.Contains("exit 4", merge[merge.IndexOf(Build, StringComparison.Ordinal)..], StringComparison.Ordinal);
    }
}
