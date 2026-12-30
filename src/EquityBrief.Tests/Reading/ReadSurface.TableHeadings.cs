using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Shortlist;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, 5.8: each column heading of tonight's list, a peers table and a Past picks table says what its
// column holds while the pointer is over it or it has the focus, read back off each table word for word against
// sentences written here, with every window and threshold they name stated as a number.
public partial class ReadSurface
{
    // Each heading of the first row of the table named, as drawn: its name, its classes, the words it shows and
    // what it says, and how many headings the row draws in all, so a heading drawn without a sentence shows.
    static (IReadOnlyList<(string Heading, string Classes, string Shown, string Says)> Tipped, int All) TableHeadingsOf(string markup, string table)
    {
        var row = WebUtility.HtmlDecode(Regex.Match(markup, $"<table class=\"{table}\"[^>]*>(?:<thead>)?<tr>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value);

        return (
            [
                .. Regex.Matches(row, "<th class=\"([^\"]*)\" tabindex=\"0\" data-heading=\"([^\"]+)\"><span class=\"th-t\">([^<]+)</span><span class=\"head-tip\" role=\"tooltip\">((?:[^<]|<span class=\"(?:gain|loss)\">[^<]*</span>)+)</span></th>")
                    .Select(heading => (heading.Groups[2].Value, heading.Groups[1].Value, heading.Groups[3].Value, Regex.Replace(heading.Groups[4].Value, "</?span[^>]*>", string.Empty))),
            ],
            Regex.Matches(row, "<th[ >]").Count);
    }

    // What a reason's column says after when it fires, alike for every reason.
    const string AMarkMeans = " A mark on a row means it fired for the stock that evening, and holding the pointer on the mark shows the values it fired on. Where the swing filter listed the evening, the reasons are context and chose no row.";

    static string SaidOf(string heading) => SaidOfEachColumn.Single(column => column.Heading == heading).Says;

    [Fact]
    public void TonightsListSaysInEachHeadingWhatItsColumnHoldsOnAnEveningOfEitherRule()
    {
        var night = new DateOnly(2026, 9, 18);
        var marks = new MarkRenderer();

        (string Heading, string Classes, string Shown, string Says)[] fixedColumns =
        [
            ("#", "place tipped", "#", "The row's place in the order the list is drawn in, counted from one."),
            ("Name", "tipped", "Name", "The ticker opens the stock's chart page, and a press anywhere else on the row selects it and draws its plan and levels beneath the list. Beside it, report opens the stock's written report, or not written opens its page where no report is written yet, and the company is named beneath."),
            ("Close", "r tipped", "Close", "The stock's closing price on the evening."),
            ("Day", "r tipped", "Day", "How far the close moved on the day against the close before it, in per cent."),
            ("Trend", "tipped", "Trend", SaidOf("Trend") + " Beside it, where the night read one, the state the company's reported quarters gave it, with what its numbers say under the pointer."),
            ("Distance to levels", "c tipped", "Distance to levels", SaidOf("Distance")),
            ("Reward to risk", "r tipped", "Reward to risk", "How far the plan's target sits above its buy against how far its stop sits below it, so 2.00 means twice as much to gain as to lose. It is a fact about the chart and not a chance of anything. Where the plan states none, the row says why."),
        ];

        (string Heading, string Classes, string Shown, string Says)[] reasonColumns =
        [
            ("at entry zone", "rz tipped", "entry", "At entry zone fires when the close is inside one of the plan's buying zones." + AMarkMeans),
            ("crossed a level", "rz tipped", "crossed", "Crossed a level fires when the close moved through a band's edge it was on the other side of the session before." + AMarkMeans),
            ("breakout on volume", "rz tipped", "breakout", "Breakout on volume fires when the close is above a band that sat at or above the previous close, on volume above the 50-day average." + AMarkMeans),
            ("trend state changed", "rz tipped", "trend", "Trend state changed fires when the trend's word differs from the night before." + AMarkMeans),
            ("unusual volume", "rz tipped", "volume", "Unusual volume fires when the day's volume is above 2 times the 50-day average." + AMarkMeans),
            ("earnings soon", "rz tipped", "earnings", "Earnings soon fires when the next earnings report is within 20 sessions on the exchange's calendar." + AMarkMeans),
        ];

        (string Heading, string Classes, string Shown, string Says) news = ("News", "tipped", "News", MarkRenderer.NewsSays);

        (string Heading, string Classes, string Shown, string Says) gates =
            ("Gates", "tipped", "Gates", "How the swing filter passed the stock: the strategy it matched, the session its trigger arrived on, and the plan the trade gate read with its reward to risk and how far its stop sits below the entry in typical days' moves. Hold the pointer on the cell for each gate's reason.");

        // An evening the reasons listed draws no gates' column, and one the swing filter listed draws it after
        // the reward to risk; every heading either way carries its sentence, one to each column a row draws.
        foreach (var (list, expected) in new[]
        {
            (marks.TonightList(FiredNight(night, 3), SinglePageApp.TonightDrawn, []), (IReadOnlyList<(string, string, string, string)>)[.. fixedColumns, news, .. reasonColumns]),
            (marks.TonightList(FiredNight(night, 3), SinglePageApp.TonightDrawn, [], new ListRuleView(ListRules.Filter, true, 0.6, 0.45, [])), [.. fixedColumns, news, gates, .. reasonColumns]),
        })
        {
            var (tipped, all) = TableHeadingsOf(list, "list-table");

            Assert.Equal(expected, tipped);
            Assert.Equal(expected.Count, all);
            Assert.Equal(all, Regex.Matches(Regex.Match(list, "<tr data-ticker=\"N00\".*?</tr>", RegexOptions.Singleline).Value, "<td[ >]").Count);
        }

        // Every reason the list draws a column for is one the sentences name.
        Assert.Equal(ShortlistSeries.Reasons, reasonColumns.Select(column => column.Heading));
    }

    [Fact]
    public void APeersTableSaysInEachHeadingWhatItsColumnHolds()
    {
        var on = new DateOnly(2026, 9, 8);
        PeerCell[] rows =
        [
            new("ZZBB", true, 20m, null, new PeerFigures(on, 21m, 4.76, null, 45), null, Company: "Zed Bee"),
            new("ZZAA", false, 10m, "uptrend", new PeerFigures(on, 20m, 50, -30, 252), null, new PeerLikeness(true, 0.1234, 251), "Zed Ay"),
        ];

        var table = new MarkRenderer().PeersTable("ZZBB", new PeersView("sector", "Energy", rows, Others: 5));
        var (tipped, all) = TableHeadingsOf(table, "peers-table");

        Assert.Equal(
            [
                ("Name", "tipped", "Name", "The first row is this page's stock, then at most ten of its group, those sharing its industry first. Each ticker opens its own page, and holding the pointer over it draws its year of closes with its nearest support and resistance."),
                ("Moved with it", "r tipped", "Moved with it", "How closely the stock's daily moves followed this page's stock over the sessions both hold: 1 is in step every day, 0 is no relation, and a negative figure moved the other way. A pair sharing fewer than 60 sessions says how many instead."),
                ("Close", "tipped", "Close", "The stock's last stored close."),
                ("Below the year's high", "tipped", "Below the year's high", "How far the close sits below the highest price among the bars the store holds for it, in per cent, with that high and how many bars it was read over."),
                ("Return over 60 sessions", "tipped", "Return over 60 sessions", "The change in the close over the last 60 sessions, in per cent."),
                ("Trend", "tipped", "Trend", SaidOf("Trend")),
                ("Distance", "tipped", "Distance", SaidOf("Distance")),
            ],
            tipped);
        Assert.Equal(7, all);
        Assert.Equal(all, Regex.Matches(Regex.Match(table, "<tr data-ticker=\"ZZAA\".*?</tr>", RegexOptions.Singleline).Value, "<td[ >]").Count);
    }

    // Every tip a trade's result is explained in, on Accounts' open and closed trades and on a stock's Picked before with its
    // stock column and without, says the result is in multiples of the risk its own plan put up, its buy less its stop, as
    // every one of those figures is read; no tip on them says a risk from the evening's close.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    [Fact]
    public void EveryTipOfATradesResultSaysTheRiskItsOwnPlanPutUpAndNoneTheEveningsClose()
    {
        const string Own = "multiples of the risk its own plan put up, its buy less its stop";
        var listed = new DateOnly(2026, 12, 1);
        var open = new PaperBoughtView("list-pullback", "pullback", "BBB", null, listed, listed.AddDays(1), 50m, 45m, 60m, false, 20, null, new EquityBrief.Core.Cards.PaperPosition(52m, 52m, 45m, 0.4, 0.04, 5, "on track"), null, [], null);
        var closed = open with { Ended = listed.AddDays(6), Open = null, Closed = new EquityBrief.Core.Cards.PaperEnded(60m, 2.0, 0.2, EquityBrief.Core.Cards.PaperAccount.ReachedTarget, 4, null) };
        var marks = new MarkRenderer();
        (string Page, string Table, string[] Results)[] tables =
        [
            (marks.PaperBought(new PaperPageView([], [open], [], [], new EquityBrief.Core.Cards.PaperNotBought([]), [], null), new PaperLink("500")), "paper-bought", ["So far"]),
            (marks.PaperBought(new PaperPageView([], [], [closed], [], new EquityBrief.Core.Cards.PaperNotBought([]), [], null), new PaperLink("500", Closed: true)), "paper-bought", ["Result"]),
            (marks.PicksTable([], named: true), "picks-table", ["Result"]),
            (marks.PicksTable([], named: false), "picks-table", ["Result"]),
        ];

        foreach (var (page, table, results) in tables)
        {
            var (tipped, _) = TableHeadingsOf(page, table);

            Assert.All(results, heading => Assert.Contains(Own, tipped.Single(one => one.Heading == heading).Says, StringComparison.Ordinal));
            Assert.All(tipped, one => Assert.DoesNotMatch(@"close put up|evening's close to the stop|plan's close", Regex.Replace(one.Says, @"\s+", " ")));
        }
    }

    // GAPX listed at $50 with its stop at $45 and bought at $44.60, under that stop, then sold at $43: it put up no risk of its own,
    // so its row draws the -1.40 its fill stored in the $5 its listing put up, and the Result tip of the table holding it says so,
    // on Accounts' closed trades and on Picked before; a table of BBB alone, bought at $50 over its stop of $45, says nothing of it,
    // and neither does one of GAPX still open, not bought, or with no stored result to draw.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    [Fact]
    public void AResultDrawnInItsListingsRiskSaysSoInItsColumnsTip()
    {
        var listed = new DateOnly(2026, 11, 23);
        var marks = new MarkRenderer();
        PaperBoughtView Closed(string ticker, decimal buy, decimal sale, double stored) => new("list-pullback", "pullback", ticker, null, listed, listed.AddDays(1), buy, 45m, 60m, false, 20, listed.AddDays(6), null, EquityBrief.Core.Cards.PaperAccount.Ended(new EquityBrief.Core.Cards.PaperTrade(ticker, listed.AddDays(1), buy, 45m, listed.AddDays(6), sale, null, 1, Listed: listed, Target: 60m), stored), [], null);
        string ClosedTip(params PaperBoughtView[] trades) => TableHeadingsOf(marks.PaperBought(new PaperPageView([], [], trades, [], new EquityBrief.Core.Cards.PaperNotBought([]), [], null), new PaperLink("500", Closed: true)), "paper-bought").Tipped.Single(one => one.Heading == "Result").Says;
        PickCell Pick(string ticker, decimal buy, string status, decimal? sale, double? stored) => new(ticker, null, listed, "plan", buy, 45m, 60m, status, 4, stored, null, null, null, listed.AddDays(6), 43m, 40) { Sale = sale };
        string PicksTip(params PickCell[] rows) => TableHeadingsOf(marks.PicksTable(rows, named: true), "picks-table").Tipped.Single(one => one.Heading == "Result").Says;
        var gapped = Closed("GAPX", 44.60m, 43m, -1.40);
        var own = Closed("BBB", 50m, 60m, 9.9);

        Assert.Equal((-1.40, 2.0), (gapped.Closed!.Risks!.Value, own.Closed!.Risks!.Value));
        Assert.EndsWith(" " + MarkRenderer.InItsListingsRisk, ClosedTip(own, gapped), StringComparison.Ordinal);
        Assert.DoesNotContain(MarkRenderer.InItsListingsRisk, ClosedTip(own), StringComparison.Ordinal);
        Assert.Contains("data-result=\"-1.4\"", marks.PicksTable([Pick("GAPX", 44.60m, PickStatus.Stopped, 43m, -1.40)], named: true), StringComparison.Ordinal);
        Assert.EndsWith(" " + MarkRenderer.InItsListingsRisk, PicksTip(Pick("BBB", 50m, PickStatus.Target, 60m, 2), Pick("GAPX", 44.60m, PickStatus.Stopped, 43m, -1.40)), StringComparison.Ordinal);

        PickCell[][] silent =
        [
            [Pick("BBB", 50m, PickStatus.Target, 60m, 2)],
            [Pick("GAPX", 44.60m, PickStatus.Open, null, -1.40)],
            [Pick("GAPX", 44.60m, PickStatus.NotBought, 43m, -1.40) with { NotTaken = "no free cash in the account" }],
            [Pick("GAPX", 44.60m, PickStatus.Stopped, 43m, null)],
        ];

        Assert.All(silent, rows => Assert.DoesNotContain(MarkRenderer.InItsListingsRisk, PicksTip(rows), StringComparison.Ordinal));
    }

    [Fact]
    public void APastPicksTableSaysInEachHeadingWhatItsColumnHoldsWithTheStocksColumnOrWithout()
    {
        const string Bought = "The evening the rules picked the trade. It is bought after that evening at the price its order sets.";

        (string Heading, string Classes, string Shown, string Says)[] after =
        [
            ("Business that night", "tipped", "Business that night", "The state the company's reported quarters gave it on the evening it was listed, or not read that night where none was stored yet."),
            ("Setup", "tipped", "Setup", "The setup the page listed the trade under. A trade listed before the page drew setups was the pullback's."),
            ("Buy", "r tipped", "Buy", "The price it was bought at after its night: its order's price, its range's, or the open where it opened under them. A trade whose next session is not stored yet says it buys at the next open."),
            ("Stop", "r tipped", "Stop", "The price whose close below it sells the trade to cut the loss, or the first level of a stop that trails the price."),
            (MarkRenderer.TakesProfitAt, "r tipped", "Take-profit", MarkRenderer.TakesProfitAt + ". The one price whose close at or above it sells the trade, worked from the price it paid, or for Sector heavyweights from the close it was chosen at. A setup that trails its stop names none."),
            ("Trade", "tipped", "Trade", "The line runs from the stop on the left, in red, to the take-profit on the right, in orange, with the buy marked between them. The dot is where the price is now, hollow while the trade is open and filled where it finished."),
            ("Status", "tipped", "Status", "What became of the trade: open, reached target, stopped out, or ran out of time where its holding limit passed before either."),
            ("Sessions held", "r tipped", "Sessions held", "Trading sessions from the night listed to the session it finished on, or to the night drawn while it is still open."),
            ("Result", "r tipped", "Result", "What the trade came to from its buy in multiples of the risk its own plan put up, its buy less its stop. A result of +2.00 made twice that risk and one of -1.00 lost it, and a close through the stop can read below -1. Open while the trade runs."),
        ];

        var marks = new MarkRenderer();

        // The Past picks screen's table, naming the stock, and a name page's, whose night opens that night's page.
        foreach (var (named, expected) in new[]
        {
            (true, (IReadOnlyList<(string, string, string, string)>)[("Night listed", "tipped", "Night listed", Bought), ("Stock", "tipped", "Stock", "The stock, which opens its page as it stood on the night listed."), .. after]),
            (false, [("Night listed", "tipped", "Night listed", Bought.TrimEnd('.') + ", and the date opens this stock's page as it stood that night."), .. after]),
        })
        {
            var (tipped, all) = TableHeadingsOf(marks.PicksTable([], named), "picks-table");

            Assert.Equal(expected, tipped);
            Assert.Equal(expected.Count, all);

            // A result in multiples of the risk is no price, so none of these meanings is sent with a dollar sign.
            Assert.DoesNotContain("$", Web.Marks.PageWords.Sent(marks.PicksTable([], named)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TonightsListAndAPeersTableDrawEveryHeadingWithWhatItsColumnHoldsOnTheirScreens()
    {
        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var tonight = await client.GetStringAsync("/screens/tonight");
        var name = await client.GetStringAsync($"/screens/name/{FiredNamesOn(store, NightIn(store))[0]}");

        // Every heading of both tables carries a sentence, and the reasons' columns the six in their set order.
        foreach (var (screen, table, least) in new[] { (tonight, "list-table", 13), (name, "peers-table", 7) })
        {
            var (tipped, all) = TableHeadingsOf(screen, table);

            Assert.True(all >= least, $"the {table} draws {all} headings");
            Assert.Equal(all, tipped.Count);
            Assert.All(tipped, heading => Assert.True(heading.Says.Length > 20, $"the {heading.Heading} heading says \"{heading.Says}\""));
        }

        Assert.Equal(ShortlistSeries.Reasons, TableHeadingsOf(tonight, "list-table").Tipped.Where(heading => heading.Classes == "rz tipped").Select(heading => heading.Heading));
    }
}
