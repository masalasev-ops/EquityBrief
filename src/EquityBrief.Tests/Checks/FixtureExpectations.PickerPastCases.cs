using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Judge;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: each index's picker version made from the past cases,
// once, from its running version; the night's slots carrying the line for it alone; and the card's one section of setups most
// like the pick drawing the stored line, the readings it was matched on under a fold and the pick's own result once it closed.
public partial class FixtureExpectations
{
    // Over a constructed store: the S&P 500 runs its version 1, made from a rule, and the S&P 400 and 600 the first picker. The
    // desk states the three it would make and makes none without the word; with it the S&P 500's is version 2 with version 1's
    // rule and version 1 as its parent, and the others' version 1 with no rule; made again, it makes none.
    [Fact]
    public async Task EachIndexsPickerVersionMadeFromThePastCasesIsMadeOnceFromItsRunningVersion()
    {
        using var store = new TemporaryStore().Migrated();

        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, 'the rule', '{}', NULL, 'rule', 7, '2026-11-22', 'r', '2026-11-22T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'running', '2026-11-24', 'switched on press 1', '2026-11-23T13:00:00Z');");

        var clock = FixedClock.At(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var desk = new JudgeVersionDesk(clock, store.DatabaseFile);
        var said = new StringWriter();

        Assert.Empty(await desk.MakePastCasesAsync(false, said));
        Assert.Contains("the GSPC index's running version 1 with the past-case line, to make on paper from 2026-11-30", said.ToString(), StringComparison.Ordinal);
        Assert.Contains("the SML index's running version 0 with the past-case line, to make", said.ToString(), StringComparison.Ordinal);
        Assert.Equal(["1"], Query(store, "SELECT COUNT(*) FROM picker_version;"));

        Assert.Equal([("GSPC", 2), ("MID", 1), ("SML", 1)], await desk.MakePastCasesAsync(true, TextWriter.Null));
        Assert.Equal(
            ["GSPC|2|the rule|1|past cases|2026-11-30", "MID|1||none|past cases|2026-11-30", "SML|1||none|past cases|2026-11-30"],
            Query(store, "SELECT index_code || '|' || made || '|' || COALESCE(rule_line, '') || '|' || COALESCE(parent_id, 'none') || '|' || made_from || '|' || made_on FROM picker_version WHERE made_from = 'past cases' ORDER BY index_code;"));

        var again = new StringWriter();

        Assert.Empty(await desk.MakePastCasesAsync(true, again));
        Assert.Contains("the SML index holds its version made from the past cases already", again.ToString(), StringComparison.Ordinal);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('SML', 9, NULL, NULL, NULL, 'no such kind', NULL, '2026-11-30', 'r', 'x');"));

        // A past-case line takes inserts alone.
        store.Execute("INSERT INTO picker_past_case (session_date, index_code, plan, ticker, cases, reached, mean, matched_on, run_id) VALUES ('2026-11-30', 'SML', 'a plan', 'T', 48, 24, 0.5, 'rsi', 'r');");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE picker_past_case SET mean = 0;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("DELETE FROM picker_past_case;"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => store.Execute("UPDATE picker_version SET made = 7;"));
    }

    // The card's part, worked by hand: 48 cases, 24 reaching the take-profit and $0.50 made on average under the picker's plan
    // once their trading costs were taken off; the pick closed at $1.25 per $1 risked on its prices alone; matched on two
    // readings, named under the fold.
    [Fact]
    public void TheCardsSectionDrawsTheReviewersStoredLineTheReadingsUnderAFoldAndThePicksOwnResultOnceItClosed()
    {
        var plan = PickerCases.PlanWords(PickerCases.Hold, PickerCases.Shape);
        var closed = MarkRenderer.ReviewedPart(new PickReviewView(48, 24, 0.5, ["rsi", "return_quarter"], plan, 1.25, new DateOnly(2026, 12, 14)) { Stands = PickStands.Closed }, "S&P 600");

        Assert.Contains("<p class=\"card-review\" data-cases=\"48\" data-real=\"1.25\">", closed, StringComparison.Ordinal);
        Assert.Contains("of the 48 most like it under a 2-week plan taking profit at 2 times the risk, 24 (50%) reached the take-profit before the stop; on average $0.50 made or lost per $1 risked after trading costs.", closed, StringComparison.Ordinal);
        Assert.Contains("This pick closed on 14 Dec 2026: it came to $1.25 per $1 risked before trading costs, against the $0.50 the past cases like it made on average after them.", closed, StringComparison.Ordinal);
        Assert.Contains("<details class=\"fold card-push\"><summary>The readings the past cases were matched on</summary>", closed, StringComparison.Ordinal);
        Assert.Contains("Matched on 2 readings", closed, StringComparison.Ordinal);
        Assert.Contains("not this stock's chance", closed, StringComparison.Ordinal);

        // A rule's pick with too few past cases, held: its line says too few and no readings stand under a fold.
        var open = MarkRenderer.ReviewedPart(new PickReviewView(null, null, null, [], null, null, null) { Stands = PickStands.Open }, "S&P 500");

        Assert.Contains("<p class=\"card-review\" data-cases=\"none\" data-real=\"none\">", open, StringComparison.Ordinal);
        Assert.Contains(Core.Loop.Reviewer.TooFew, open, StringComparison.Ordinal);
        Assert.Contains("This pick has not closed yet; what it comes to stands here beside the past cases once it closes.", open, StringComparison.Ordinal);
        Assert.DoesNotContain("<details", open, StringComparison.Ordinal);
    }

    // What a card says of the pick itself, in each way it can stand: one its order never bought and one no order was placed on say
    // so with no result, one closed with too few past cases names its own result alone and one with no figure its day alone, and a
    // card handed no answer says it is not recorded rather than that the pick is open.
    // see: A card's past cases say what they were run under and how they are counted, and the pick beside them is its own account's order
    [Fact]
    public void ACardSaysWhereItsPickStandsAndDrawsAResultOnlyWhereItsOwnOrderClosed()
    {
        static string Said(PickReviewView view) =>
            System.Text.RegularExpressions.Regex.Match(System.Net.WebUtility.HtmlDecode(MarkRenderer.ReviewedPart(view, "S&P 500")), "<p class=\"card-review-real\" data-stands=\"([a-z]+)\">(.*?)</p>") is { Success: true } line
                ? line.Groups[1].Value + "|" + line.Groups[2].Value
                : "none";

        var cased = new PickReviewView(48, 24, 0.5, ["rsi"], null, null, null);
        var few = cased with { Cases = null, Reached = null, Mean = null };
        var day = new DateOnly(2026, 12, 8);

        Assert.Equal("notrecorded|What became of this pick is not recorded yet.", Said(cased));
        Assert.Equal("open|This pick has not closed yet; what it comes to stands here beside the past cases once it closes.", Said(cased with { Stands = PickStands.Open }));
        Assert.Equal("unbought|This pick's order ended without a buy on 8 Dec 2026, so it has no result of its own.", Said(cased with { Stands = PickStands.Unbought, ClosedOn = day }));
        Assert.Equal("notordered|Its setup's account placed no order on this pick, so it has no result of its own.", Said(cased with { Stands = PickStands.NotOrdered }));
        Assert.Equal("closed|This pick closed on 8 Dec 2026: it came to -$1.69 per $1 risked before trading costs, against the $0.50 the past cases like it made on average after them.", Said(cased with { Stands = PickStands.Closed, Real = -1.69, ClosedOn = day }));
        Assert.Equal("closed|This pick closed on 8 Dec 2026: it came to -$1.69 per $1 risked before trading costs.", Said(few with { Stands = PickStands.Closed, Real = -1.69, ClosedOn = day }));
        Assert.Equal("closed|This pick closed on 8 Dec 2026.", Said(cased with { Stands = PickStands.Closed, ClosedOn = day }));

        // A result handed with a pick that has not closed is drawn on no card.
        Assert.DoesNotContain("1.69", Said(cased with { Stands = PickStands.Open, Real = -1.69, ClosedOn = day }), StringComparison.Ordinal);
    }

    // Where a pick stands, from its account's order, for every kind an order can be: bought at $20.00 with its stop at $18.00 and
    // sold at $23.00, it came to $1.50 per $1 risked; waiting and bought are open; not bought, expired and cancelled ended without a
    // buy; and an account holding no order for it placed none.
    [Fact]
    public void APickStandsAsItsOwnAccountsOrderDoesWhateverKindTheOrderIs()
    {
        var reviewed = new PickReviewView(48, 24, 0.5, ["rsi"], null, null, null);
        var ended = new DateOnly(2026, 12, 8);

        (PickStands, double?, DateOnly?) Stands(string kind)
        {
            var view = reviewed.AsOrdered(new Core.Paper.OrderStatus("GSPC", "the pullback on the S&P 500", "MET", new DateOnly(2026, 11, 20), kind)
            {
                BoughtOn = new DateOnly(2026, 11, 23),
                Paid = 20m,
                Stop = 18m,
                SoldAt = kind == Core.Paper.OrderStatus.Sold ? 23m : null,
                On = ended,
            });

            return (view.Stands, view.Real, view.ClosedOn);
        }

        var expected = new Dictionary<string, (PickStands, double?, DateOnly?)>(StringComparer.Ordinal)
        {
            [Core.Paper.OrderStatus.Waiting] = (PickStands.Open, null, null),
            [Core.Paper.OrderStatus.Bought] = (PickStands.Open, null, null),
            [Core.Paper.OrderStatus.NotBought] = (PickStands.Unbought, null, ended),
            [Core.Paper.OrderStatus.Sold] = (PickStands.Closed, 1.5, ended),
            [Core.Paper.OrderStatus.Expired] = (PickStands.Unbought, null, ended),
            [Core.Paper.OrderStatus.Cancelled] = (PickStands.Unbought, null, ended),
            [Core.Paper.OrderStatus.NotRecorded] = (PickStands.NotRecorded, null, null),
        };

        Assert.Equal(7, Core.Paper.OrderStatus.Kinds.Count);
        Assert.Equal(Core.Paper.OrderStatus.Kinds.Select(kind => (kind, expected[kind])), Core.Paper.OrderStatus.Kinds.Select(kind => (kind, Stands(kind))));
        Assert.Equal(PickStands.NotOrdered, reviewed.AsOrdered(null).Stands);

        // What the reviewer stored for the pick is left as it was.
        Assert.Equal((48, 24, 0.5), (reviewed.AsOrdered(null).Cases, reviewed.AsOrdered(null).Reached, reviewed.AsOrdered(null).Mean));
    }

    // An order of 27 Oct could wait to 24 Nov, and its rule was replaced on 16 Nov: it ended on 16 Nov, and 24 Nov is a day it never
    // reached. One that ran out its days ended on its last, and one whose reason names no day on the day recorded for it.
    [Fact]
    public void AnOrderItsRulesReplacementCancelledEndedOnThatDayAndNotOnItsLastDay()
    {
        var reviewed = new PickReviewView(48, 24, 0.5, ["rsi"], null, null, null);
        var last = new DateOnly(2026, 11, 24);

        Core.Paper.OrderStatus Order(string kind, string? reason) =>
            new("GSPC", "the pullback on the S&P 500", "MET", new DateOnly(2026, 10, 27), kind) { On = last, LastDay = last, Reason = reason };

        var cancelled = Order(Core.Paper.OrderStatus.Cancelled, "cancelled: its revision was replaced on 16 Nov");

        Assert.Equal(new DateOnly(2026, 11, 16), cancelled.EndedOn);
        Assert.Equal((PickStands.Unbought, (DateOnly?)new DateOnly(2026, 11, 16)), (reviewed.AsOrdered(cancelled).Stands, reviewed.AsOrdered(cancelled).ClosedOn));

        // An order of late December replaced in January ended in the new year.
        Assert.Equal(
            new DateOnly(2027, 1, 4),
            (Order(Core.Paper.OrderStatus.Cancelled, "cancelled: its revision was replaced on 4 Jan") with { Listed = new DateOnly(2026, 12, 22) }).EndedOn);

        Assert.Equal(last, Order(Core.Paper.OrderStatus.Expired, "its price did not come by its last day").EndedOn);
        Assert.Equal(last, Order(Core.Paper.OrderStatus.Cancelled, null).EndedOn);
        Assert.Equal([null, null], new[] { Core.Paper.OrderStatus.Waiting, Core.Paper.OrderStatus.Bought }.Select(kind => Order(kind, null).EndedOn));
    }
}
