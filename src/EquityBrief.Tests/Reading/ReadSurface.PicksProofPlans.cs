using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The picks proof reads Plans' rows by the night each plan was placed; an order the
// night bought may stay on the waiting lists that night; a sale of a revision since replaced stands in Paper trading's last
// five trading days naming the revision it sold under; and each stock the proof finds is said in plain words.
// see: Plans' rows each carry the night their plan was placed, and the picks proof reads them by it
// see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
public partial class ReadSurface
{
    internal static string[] PicksProofScreenRows =>
    [
        CheckReach.Key("15.24 Home", "The picks proof's banner"),
        CheckReach.Key("15.10 Run", "Pages against the night's records"),
    ];

    // A stored proof of 27 Nov that found EBAY drawn waiting on Plans: Plans says in one line that a figure of its own may be
    // wrong, Home, which it did not name, says nothing, and the Run page's list holds the proof's row needing a look and EBAY's
    // line beneath it. A passing proof of 30 Nov stored after it: the line leaves, the row needs no look, and the list holds both
    // nights, newest first.
    // see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public async Task AProofThatHasNotPassedIsARowOfTheRunPagesListAndALineOnThePageItNamedAlone()
    {
        using var store = new TemporaryStore().Migrated();
        const string ebay = "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.";
        void Kept(string night, string outcome, int mismatches, string lines) =>
            store.Execute($"INSERT INTO picks_proof (session_date, worked_at, outcome, mismatches, stocks, lines, kept_at) VALUES ('{night}', '{night}T23:59:00Z', '{outcome}', {mismatches}, {(mismatches > 0 ? 1 : 0)}, '{lines}', '{night}T23:59:30Z');");

        Kept("2026-11-27", PicksProofResult.Failed, 1, PicksProofResult.LinesJson([new PicksProofLine("GSPC", "EBAY", ebay)]));

        using (var host = new Host(store.Root))
        using (var client = host.CreateClient())
        {
            var home = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home"));
            var run = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/screens/run"));

            Assert.StartsWith("<p class=\"own-figures\" role=\"note\" data-own-figures=\"proof\">", await client.GetStringAsync("/screens/tonight"), StringComparison.Ordinal);
            Assert.DoesNotContain("data-own-figures", home, StringComparison.Ordinal);
            Assert.DoesNotContain(ebay, home, StringComparison.Ordinal);
            Assert.DoesNotContain("proof-card", home, StringComparison.Ordinal);

            var row = Blocks(run, $"<details class=\"sb-row sb-warns\" id=\"status-{StatusScreen.ProofKey}\".*?</details>").Single();

            Assert.Contains($"<section class=\"card proof-card\" id=\"{MarkRenderer.ProofCardId}\"", row, StringComparison.Ordinal);
            Assert.Contains($"<li data-index=\"GSPC\" data-ticker=\"EBAY\">{ebay}</li>", row, StringComparison.Ordinal);
        }

        Kept("2026-11-30", PicksProofResult.Passed, 0, "[]");

        using (var host = new Host(store.Root))
        using (var client = host.CreateClient())
        {
            var run = await client.GetStringAsync("/screens/run");

            Assert.DoesNotContain("data-own-figures", await client.GetStringAsync("/screens/tonight"), StringComparison.Ordinal);
            Assert.Contains($"id=\"status-{StatusScreen.ProofKey}\" data-status-row=\"{StatusScreen.ProofKey}\" data-warns=\"false\"", run, StringComparison.Ordinal);
            Assert.Matches("(?s)data-proof-night=\"2026-11-30\" data-outcome=\"passed\".*data-proof-night=\"2026-11-27\" data-outcome=\"failed\"", run);
            Assert.DoesNotContain("class=\"proof-list\"", run, StringComparison.Ordinal);
        }
    }

    static DateOnly? NeverReplaced(string index, string owner, DateOnly listed) => null;

    static string WaitingCard(string family, string ticker, string listed) =>
        $"<article class=\"wo-card fam-edge\" data-family=\"{family}\" data-ticker=\"{ticker}\" data-listed=\"{listed}\" data-price=\"1\">";

    // Plans as its renderer draws it on 24 Nov: MRNA new tonight, EBAY waiting since 20 Nov. Each row carries the night its plan
    // was placed, and the proof over that list, Home and Paper trading finds nothing amiss; with EBAY's row placed on another
    // night, Plans is named.
    [Fact]
    public void TheProofReadsPlansAsItsRendererDrawsItByTheNightEachPlanWasPlaced()
    {
        PlannedTradeRow[] planned =
        [
            AgreeOrder("pullback", "EBAY", new(2026, 11, 20), 111.33),
            AgreeOrder("pullback", "MRNA", AgreeNight, 206.71),
        ];
        PlanEntryView[] entries =
        [
            new(PlanEntryView.New, "pullback", "MRNA") { Close = 227.38m },
            new(PlanEntryView.Waiting, "pullback", "EBAY") { Since = new DateOnly(2026, 11, 20), Listed = new DateOnly(2026, 11, 20), Close = 113.27m },
        ];
        var plans = new MarkRenderer().EveryPlan(entries, AgreeNight, Universes.Large.Word, null);
        var onTheTwentieth = new MarkRenderer().EveryPlan([new(PlanEntryView.New, "pullback", "EBAY") { Close = 115m }], new DateOnly(2026, 11, 20), Universes.Large.Word, null);
        var home = WaitingCard("pullback", "EBAY", "2026-11-20") + "<article class=\"home-idea fam-edge\" data-family=\"pullback\" data-ticker=\"MRNA\">";
        var paper = new Dictionary<string, string> { ["pullback"] = "<tr data-ticker=\"EBAY\" data-placed=\"2026-11-20\" data-take-profit=\"1\"><tr data-ticker=\"MRNA\" data-placed=\"2026-11-24\" data-take-profit=\"1\">" };
        var nights = new Dictionary<DateOnly, string> { [new DateOnly(2026, 11, 20)] = onTheTwentieth, [AgreeNight] = plans };

        Assert.Contains("data-g=\"new\" data-ticker=\"MRNA\" data-family=\"pullback\" data-listed=\"2026-11-24\"", plans, StringComparison.Ordinal);
        Assert.Contains("data-g=\"waiting\" data-ticker=\"EBAY\" data-family=\"pullback\" data-listed=\"2026-11-20\"", plans, StringComparison.Ordinal);

        var lines = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(home, plans, nights, paper), out var extras);

        Assert.All(lines, line => Assert.Empty(line.Mismatches));
        Assert.Empty(extras);
        Assert.Equal((PicksProof.WaitingRow, PicksProof.NewPlan), (lines.Single(line => line.Ticker == "EBAY").Plans, lines.Single(line => line.Ticker == "MRNA").Plans));

        // EBAY's row drawn as placed on 19 Nov: Plans shows nothing of the order placed on 20 Nov, and a row no order stands for.
        var moved = plans.Replace("data-ticker=\"EBAY\" data-family=\"pullback\" data-listed=\"2026-11-20\"", "data-ticker=\"EBAY\" data-family=\"pullback\" data-listed=\"2026-11-19\"", StringComparison.Ordinal);
        var off = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(home, moved, nights, paper), out var offExtras);

        Assert.Equal(["Plans shows nothing, the store says waiting"], off.Single(line => line.Ticker == "EBAY").Mismatches);
        Assert.Equal(["pullback EBAY placed 2026-11-19: a waiting row on Plans no live order stands for"], offExtras);

        // 20 Nov's Plans drawing no new plan of EBAY is named on its line.
        var unplaced = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(home, plans, new Dictionary<DateOnly, string> { [new DateOnly(2026, 11, 20)] = string.Empty, [AgreeNight] = plans }, paper), out _);

        Assert.Equal(["Plans of 2026-11-20 draws it as no new plan"], unplaced.Single(line => line.Ticker == "EBAY").Mismatches);
    }

    // EBAY's order of 20 Nov bought on the night of 24 Nov at $111.33, which the operator's order keeps on the
    // waiting lists that night: drawn waiting on Home, Plans and Paper trading's waiting tab and bought in its last five trading
    // days, nothing amiss and nothing drawn that no order stands for. On 25 Nov the same drawing is named.
    [Fact]
    public void AnOrderTheNightBoughtMayStayOnTheWaitingListsThatNight()
    {
        PlannedTradeRow[] planned = [AgreeOrder("pullback", "EBAY", new(2026, 11, 20), 111.33, AgreeNight, 111.33m)];
        var home = WaitingCard("pullback", "EBAY", "2026-11-20");
        var plans = PlanRowMark("waiting", "pullback", "EBAY", "2026-11-20");
        var bought = PlanRowMark("bought", "pullback", "EBAY", "2026-11-20");
        var paper = new Dictionary<string, string> { ["pullback"] = "<tr data-ticker=\"EBAY\" data-placed=\"2026-11-20\" data-take-profit=\"1\">" };
        const string recent = "<tr data-ticker=\"EBAY\" data-kind=\"bought\" data-family=\"pullback\" data-on=\"2026-11-24\">";
        var nights = new Dictionary<DateOnly, string> { [new DateOnly(2026, 11, 20)] = PlanRowMark("new", "pullback", "EBAY", "2026-11-20") };
        var homeLine = "<p class=\"recent-line\" data-bought=\"1\" data-sold=\"0\" data-cancelled=\"0\" data-not-placed=\"0\">";

        // On the night it was bought it stands under Plans' bought today, and drawn under its orders still waiting it is a
        // mismatch.
        var lines = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(home + homeLine, bought, nights, paper, recent), out var extras);

        Assert.Empty(Assert.Single(lines).Mismatches);
        Assert.Empty(extras);

        var waiting = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(home + homeLine, plans, nights, paper, recent), out _);

        Assert.Equal(["Plans shows waiting, the store says bought"], Assert.Single(waiting).Mismatches);

        // The night after, the same drawing is a mismatch, said in plain words.
        DateOnly[] sessions = [.. AgreeSessions, new DateOnly(2026, 11, 25)];
        var after = PicksProof.Check("GSPC", new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 16), planned, sessions, NeverReplaced, new PicksProof.DrawnPages(home + homeLine, plans, nights, paper, recent), out var afterExtras, out var plainExtras);

        Assert.Equal(["drawn as waiting while the store says open"], Assert.Single(after).Mismatches);
        Assert.Equal(
            "EBAY: Home shows it waiting to buy; Plans shows it waiting to buy; Paper trading shows it waiting to buy; the night's records say it is bought at $111.33.",
            Assert.Single(PicksProof.PlainLines(after, []), line => line.Ticker == "EBAY").Words);
        Assert.Equal(3, afterExtras.Count);
        Assert.Equal(["EBAY: Home shows it waiting to buy; no order of its rule still waits for it.", "EBAY: Plans shows it waiting to buy; no order of its rule still waits for it.", "EBAY: Paper trading shows it waiting to buy; no order of its rule still waits for it."], plainExtras.Select(line => line.Words));
    }

    // The operator's example, worked by hand: EBAY bought on 23 Nov at $111.33 and drawn waiting on Plans alone; Paper trading
    // lists the buy. Said "EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33."
    [Fact]
    public void EachStockTheProofFindsIsSaidInPlainWordsNamingWhatEachPageShows()
    {
        PlannedTradeRow[] planned = [AgreeOrder("pullback", "EBAY", new(2026, 11, 20), 111.33, new(2026, 11, 23), 111.33m)];
        var plans = PlanRowMark("waiting", "pullback", "EBAY", "2026-11-20");
        const string recent = "<tr data-ticker=\"EBAY\" data-kind=\"bought\" data-family=\"pullback\" data-on=\"2026-11-23\">";
        var nights = new Dictionary<DateOnly, string> { [new DateOnly(2026, 11, 20)] = PlanRowMark("new", "pullback", "EBAY", "2026-11-20") };
        var homeLine = "<p class=\"recent-line\" data-bought=\"1\" data-sold=\"0\" data-cancelled=\"0\" data-not-placed=\"0\">";

        var lines = PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, NeverReplaced, new PicksProof.DrawnPages(homeLine, plans, nights, new Dictionary<string, string>(), recent), out var extras, out var plain);
        var result = PicksProof.Result(AgreeNight, DateTimeOffset.UnixEpoch, [("GSPC", lines, extras, plain)]);

        Assert.Equal((PicksProofResult.Failed, 2, 1), (result.Outcome, result.Mismatches, result.Stocks));
        Assert.Equal("EBAY: Plans shows it waiting to buy; Paper trading shows it bought at $111.33.", result.Lines[0].Words);
        Assert.Equal(["pullback EBAY placed 2026-11-20: a waiting row on Plans no live order stands for"], extras);
    }

    // The live drift rule's revision 1 ran from 2 Oct to 9 Nov and revision 2 from 10 Nov. CINF, listed by revision 1 on 27 Oct
    // and kept among the same trades a replay reproduced, sold on 23 Nov at $190.00 on its buy of $181.41: Paper trading's last
    // five trading days list the sale as "Sold under revision 1", worked by hand to +4.7%. The proof holds the label.
    [Fact]
    public void ASaleOfARevisionSinceReplacedIsListedNamingTheRevisionItSoldUnder()
    {
        var cinf = new PaperTrade("CINF", new DateOnly(2026, 10, 28), 181.41m, 170m, new DateOnly(2026, 11, 23), 190m, null, 1, Listed: new DateOnly(2026, 10, 27));
        var drift = new PaperAccountSource("list-drift", "drift", PaperAccountView.Live, "Live", "the live drift rule", null, false, [], new DateOnly(2026, 11, 10))
        {
            Same = [(cinf, 0.5)],
            Revisions = [new RevisionView(1, new DateOnly(2026, 10, 2), new DateOnly(2026, 11, 9), null), new RevisionView(2, new DateOnly(2026, 11, 10), null, "Changed")],
        };

        var left = RevisionScreen.LeftOf([], AgreeNight, AgreeSessions, [drift]);
        var sold = Assert.Single(left);

        Assert.Equal(("Revision 1", "Sold under revision 1", 190m), (sold.Under, sold.KindWords, sold.Price!.Value));
        Assert.Equal("CINF sold under revision 1 on 23 Nov at $190.00, +4.7% in price on its buy of $181.41.", sold.Words);

        // The proof: CINF's order of a revision replaced on 10 Nov, sold on 23 Nov, listed with its revision; and listed without.
        PlannedTradeRow[] planned = [AgreeOrder("drift", "CINF", new(2026, 10, 27), null, new(2026, 10, 28), 181.41m, endedOn: new(2026, 11, 23))];
        static DateOnly? Replaced(string index, string owner, DateOnly listed) => listed < new DateOnly(2026, 11, 10) ? new DateOnly(2026, 11, 10) : null;
        const string labelled = "<tr data-ticker=\"CINF\" data-kind=\"sold\" data-family=\"drift\" data-on=\"2026-11-23\" data-under=\"Revision 1\">";
        const string bare = "<tr data-ticker=\"CINF\" data-kind=\"sold\" data-family=\"drift\" data-on=\"2026-11-23\">";
        var homeLine = "<p class=\"recent-line\" data-bought=\"0\" data-sold=\"1\" data-cancelled=\"0\" data-not-placed=\"0\">";
        IReadOnlyList<string> Found(string recent) => Assert.Single(PicksProof.Check("GSPC", AgreeNight, new DateOnly(2026, 11, 16), planned, AgreeSessions, Replaced, new PicksProof.DrawnPages(homeLine, string.Empty, new Dictionary<DateOnly, string>(), new Dictionary<string, string>(), recent), out _)).Mismatches;

        Assert.Empty(Found(labelled));
        Assert.Equal([PicksProof.UnderMissing], Found(bare));
        Assert.Equal(["Paper trading's last 5 trading days name no move of it"], Found(string.Empty));
    }
}
