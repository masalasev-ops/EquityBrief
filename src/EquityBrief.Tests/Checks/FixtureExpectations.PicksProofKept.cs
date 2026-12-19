using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: every night's picks proof kept in the store for good, one row a night; a proof that did not pass said in
// its row of the Run page's list in plain words until a later night's proof passes, and on each page it found an order or a count
// wrong on in one line, and sent as one phone message where a topic is saved; the Run page listing the last 20 nights' proofs.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public partial class FixtureExpectations
{
    // The step that keeps each night's picks proof, its store and the Run page's list.
    internal static string[] PicksProofRows =>
    [
        .. ComponentAccess.PicksProofKeeperRows,
        .. SchemaColumns.PicksProofStoreRows,
        .. Reading.ReadSurface.PicksProofScreenRows,
    ];

    static readonly DateOnly ProofNight = new(2026, 11, 27);

    static readonly DateOnly ProofNextNight = new(2026, 11, 30);

    static void ProofListed(TemporaryStore store, DateOnly night) =>
        store.Execute($"INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('ZZZA', '{night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)}', '[]', 0, '{{}}', '[]');");

    static async Task<PicksProofResult?> KeptAsync(TemporaryStore store, DateOnly night, PicksProofResult? proof, RecordedNtfy ntfy, DateTimeOffset? provedFrom = null)
    {
        var file = Path.Combine(store.Root, PicksProofResult.KeptFile);

        if (proof is not null)
        {
            File.WriteAllText(file, proof.Json());
        }

        var phone = new NtfyMessages(new HttpClient(ntfy) { BaseAddress = new Uri(NtfyMessages.Address) }, new NtfyTopic("eb-constructed-proof"));

        return await new PicksProofKeeper(FixedClock.At(new DateTimeOffset(night.Year, night.Month, night.Day, 2, 0, 0, TimeSpan.Zero).AddDays(1), SessionZones.UnitedStates), store.DatabaseFile, store.Root, phone).KeepAsync(TextWriter.Null, provedFrom);
    }

    // A failing proof of 27 Nov, EBAY drawn waiting on Plans while the night bought it at $111.33 and a count Home said
    // otherwise, stored as its row with one phone message. The proof's row of the Run page's list needs a look and opens to the
    // night's list naming EBAY in the operator's words; Plans and Home each say in one line that a figure of their own may be
    // wrong, the S&P 400's Home says nothing, and a page the proof did not name says nothing. A passing proof of 30 Nov kept after
    // it: the row says every page matched, each line leaves and nothing more is sent. Worked by hand from the operator's answers.
    [Fact]
    public async Task AFailedPicksProofIsKeptAndSaidInItsRowAndOnThePagesItNamedUntilALaterNightPasses()
    {
        using var store = new TemporaryStore().Migrated();
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);

        ProofListed(store, ProofNight);

        var failed = new PicksProofResult(ProofNight, new DateTimeOffset(2026, 11, 28, 1, 30, 0, TimeSpan.Zero), PicksProofResult.Failed, 2,
        [
            new PicksProofLine("GSPC", "EBAY", "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33."),
            new PicksProofLine("GSPC", string.Empty, "Home counts 2 bought in the last 5 trading days; Paper trading lists 1."),
        ]);

        await KeptAsync(store, ProofNight, failed, ntfy);

        Assert.Equal(1, ntfy.Sent);
        Assert.Equal("failed|2|1", Joined(store, "SELECT outcome || '|' || mismatches || '|' || stocks FROM picks_proof WHERE session_date = '2026-11-27';"));

        using (var host = new Reading.ReadSurface.Host(store.Root))
        using (var client = host.CreateClient())
        {
            foreach (var route in new[] { "/screens/home", "/screens/tonight" })
            {
                Assert.StartsWith(
                    $"<p class=\"own-figures\" role=\"note\" data-own-figures=\"proof\">An order or trade here may be shown wrong: the check after the night of 27 Nov found one drawn otherwise than the night's records hold it. <a href=\"{MarkRenderer.StatusRowAddress(SinglePageApp.RunRoute, StatusScreen.ProofKey)}\">See which on Run</a>.</p>",
                    WebUtility.HtmlDecode(await client.GetStringAsync(route)),
                    StringComparison.Ordinal);
            }

            foreach (var route in new[] { "/screens/home?universe=400", "/screens/tonight?universe=400", "/screens/universe" })
            {
                Assert.DoesNotContain("data-own-figures", await client.GetStringAsync(route), StringComparison.Ordinal);
            }

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.DoesNotContain("data-own-figures", run, StringComparison.Ordinal);
            Assert.Contains($"<details class=\"sb-row sb-warns\" id=\"status-{StatusScreen.ProofKey}\" data-status-row=\"{StatusScreen.ProofKey}\" data-warns=\"true\" role=\"row\">", run, StringComparison.Ordinal);
            Assert.Contains("<span role=\"cell\" data-cell=\"Last\">Night of 27 Nov</span><span role=\"cell\"><b>After last night's run, 1 stock did not show the same on every page</b></span>", run, StringComparison.Ordinal);
            Assert.Contains("<p data-trust>Until this is fixed, trust Paper trading's trade list.</p>", run, StringComparison.Ordinal);
            Assert.Contains("<li data-index=\"GSPC\" data-ticker=\"\">Home counts 2 bought in the last 5 trading days; Paper trading lists 1.</li>", run, StringComparison.Ordinal);
            Assert.Contains("<tr data-proof-night=\"2026-11-27\" data-outcome=\"failed\">", run, StringComparison.Ordinal);
            Assert.Contains("<li data-index=\"GSPC\" data-ticker=\"EBAY\">EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.</li>", run, StringComparison.Ordinal);
        }

        // 30 Nov's proof passes: the lines leave, nothing is sent and the Run page lists both nights.
        ProofListed(store, ProofNextNight);
        await KeptAsync(store, ProofNextNight, new PicksProofResult(ProofNextNight, new DateTimeOffset(2026, 12, 1, 1, 30, 0, TimeSpan.Zero), PicksProofResult.Passed, 0, []), ntfy);

        Assert.Equal(1, ntfy.Sent);

        using (var host = new Reading.ReadSurface.Host(store.Root))
        using (var client = host.CreateClient())
        {
            Assert.DoesNotContain("data-own-figures", await client.GetStringAsync("/screens/home"), StringComparison.Ordinal);

            var run = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.Contains($"<details class=\"sb-row\" id=\"status-{StatusScreen.ProofKey}\" data-status-row=\"{StatusScreen.ProofKey}\" data-warns=\"false\" role=\"row\">", run, StringComparison.Ordinal);
            Assert.Contains("<span role=\"cell\" data-cell=\"Last\">Night of 30 Nov</span><span role=\"cell\">Every page matched</span>", run, StringComparison.Ordinal);
            Assert.DoesNotContain("data-trust", run, StringComparison.Ordinal);
            Assert.Contains("data-nights=\"2\"", run, StringComparison.Ordinal);
            Assert.True(run.IndexOf("data-proof-night=\"2026-11-30\" data-outcome=\"passed\"", StringComparison.Ordinal) < run.IndexOf("data-proof-night=\"2026-11-27\"", StringComparison.Ordinal), "the newest night is listed first");
        }
    }

    // A night whose proof left no result for it, the file holding the night before's: stored as not run, and its row says the check
    // did not run with no stock named.
    [Fact]
    public async Task ANightWhoseProofLeftNoResultIsKeptAsNotRunAndSaidSo()
    {
        using var store = new TemporaryStore().Migrated();
        var ntfy = new RecordedNtfy(HttpStatusCode.OK);

        ProofListed(store, ProofNextNight);

        var kept = await KeptAsync(store, ProofNextNight, new PicksProofResult(ProofNight, new DateTimeOffset(2026, 11, 28, 1, 30, 0, TimeSpan.Zero), PicksProofResult.Passed, 0, []), ntfy);

        Assert.Equal((ProofNextNight, PicksProofResult.NotRun), (kept!.Night, kept.Outcome));
        Assert.Equal(1, ntfy.Sent);

        var proofs = await new ReadApi(store.DatabaseFile, FixedClock.At(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates)).PicksProofsAsync();
        var row = StatusScreen.Rows(null, [], proofs, [], DateTimeOffset.UnixEpoch, SessionZones.ResolveSessionZone(SessionZones.UnitedStates)).Single(row => row.Key == StatusScreen.ProofKey);

        Assert.Equal((true, "Last night's check of the pages against the night's records did not run, so nothing says whether they match."), (row.Warns, row.Found));
        Assert.DoesNotContain("class=\"proof-list\"", row.Detail, StringComparison.Ordinal);
    }

    // A proof started at 1:30 am is kept only where the surface worked it since: one the same night's earlier proof left is never
    // taken for it, and one worked at that minute is.
    [Fact]
    public async Task AProofStoppedBeforeItKeptAResultNeverKeepsTheSameNightsEarlierOne()
    {
        var worked = new DateTimeOffset(2026, 11, 28, 1, 30, 0, TimeSpan.Zero);
        var passed = new PicksProofResult(ProofNight, worked, PicksProofResult.Passed, 0, []);

        foreach (var (from, outcome) in new[] { (worked.AddMinutes(1), PicksProofResult.NotRun), (worked, PicksProofResult.Passed) })
        {
            using var store = new TemporaryStore().Migrated();

            ProofListed(store, ProofNight);

            Assert.Equal(outcome, (await KeptAsync(store, ProofNight, passed, new RecordedNtfy(HttpStatusCode.OK), from))!.Outcome);
        }
    }

    // The table takes inserts alone: a kept proof is never written over or removed.
    [Fact]
    public async Task AKeptPicksProofIsNeverWrittenOverOrRemoved()
    {
        using var store = new TemporaryStore().Migrated();

        ProofListed(store, ProofNight);
        await KeptAsync(store, ProofNight, new PicksProofResult(ProofNight, new DateTimeOffset(2026, 11, 28, 1, 30, 0, TimeSpan.Zero), PicksProofResult.Passed, 0, []), new RecordedNtfy(HttpStatusCode.OK));

        Assert.Throws<SqliteException>(() => store.Execute("UPDATE picks_proof SET outcome = 'failed';"));
        Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM picks_proof;"));
        Assert.Equal("passed", Joined(store, "SELECT outcome FROM picks_proof;"));
    }

    // The phone message: the opening, the count, each stock's line and which page to trust.
    [Fact]
    public void AFailedProofsPhoneMessageNamesEachStockAndThePageToTrust()
    {
        var failed = new PicksProofResult(ProofNight, DateTimeOffset.UnixEpoch, PicksProofResult.Failed, 1, [new PicksProofLine("GSPC", "EBAY", "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.")]);

        Assert.Equal(
            "Some pages may not match last night's run.\nAfter last night's run, 1 stock did not show the same on every page:\n- EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.\nUntil this is fixed, trust Paper trading's trade list. See the Run page for the full list.",
            failed.Message());
    }

    static string Joined(TemporaryStore store, string sql)
    {
        using var connection = new SqliteConnection("Data Source=" + store.DatabaseFile);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = sql;

        return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
