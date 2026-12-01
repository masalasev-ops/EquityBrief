using System.Globalization;
using System.Net;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Loop;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: 24.37a, the books' grammar and its walk on constructed inputs. A book line is parsed into one
// canonical line and refused outside its grammar; a constructed book is ranked, held, sold on its stop and its take-profit
// and reshuffled by hand under two lines, each trade paying half the published spread and each holding a tenth of the
// account at most; a book's months reach the one tester as points and are read in one step-down with a rule idea, worked by
// hand; and the run writes a book's notebook row saying how much of the account it held in stocks, which the notebook draws
// in points a month.
// see: The books join the loop through a small closed grammar of their own, each book idea tested and corrected for luck as any idea
// see: A book idea is ranked by its readings' weighted tenths and held within the tenth cap, judged in points a month against the index's members
public partial class FixtureExpectations
{
    const string HalfBook = "book 600 · rank by beta 1 lowest, rsi 2 highest · hold 10 · stop 2 typical days · take profit half at 2 risks · reshuffle monthly";

    [Fact]
    public void ABookLineIsParsedIntoOneCanonicalLineAndRefusedOutsideItsGrammar()
    {
        var spelled = BookGrammar.Parse("book 600 · rank by rsi 2 highest, beta 1 lowest · hold 10 · stop 2 typical days · take profit half at 2 risks · reshuffle monthly").Line!;
        var again = BookGrammar.Parse("Reshuffle  Monthly; take profit half at 2.0 risks; stop 2 typical days; hold 10; rank by beta 1 lowest, rsi 2 highest; BOOK 600").Line!;

        Assert.Equal(HalfBook, spelled.Canonical);
        Assert.Equal(spelled.Canonical, again.Canonical);
        Assert.Equal((10, 21, 2.0, IdeaGrammar.Half, 2.0), (spelled.Holds, spelled.Reshuffle, spelled.StopDays!.Value, spelled.Shape, spelled.Multiple!.Value));
        Assert.Equal(
            "A book of the S&P 600's 10 best-scored members by beta lowest first weighted 1 and rsi highest first weighted 2, reshuffled monthly, each at most a tenth of the account, with a stop 2 typical days under the buy and half sold at 2 times the risk.",
            spelled.Words);
        Assert.Equal("book 500 · rank by return_quarter 3 highest · hold 20 · stop none · take profit none · reshuffle quarterly",
            BookGrammar.Parse("book 500 · rank by return_quarter 3 highest · hold 20 · stop none · take profit none · reshuffle quarterly").Line!.Canonical);

        foreach (var (line, refused) in new[]
        {
            ("book 700 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle weekly", "the book is on 500, 400 or 600"),
            ("book 600 · rank by rsi 4 highest · hold 5 · stop none · take profit none · reshuffle weekly", "a book ranks by one to 3 catalogue readings"),
            ("book 600 · rank by rsi 1 highest, beta 1 lowest, vix 1 highest, breadth 1 lowest · hold 5 · stop none · take profit none · reshuffle weekly", "a book ranks by one to 3 catalogue readings"),
            ("book 600 · rank by rsi 1 highest, rsi 2 lowest · hold 5 · stop none · take profit none · reshuffle weekly", "a book ranks by one to 3 catalogue readings"),
            ("book 600 · rank by no_such_reading 1 highest · hold 5 · stop none · take profit none · reshuffle weekly", "a book ranks by one to 3 catalogue readings"),
            ("book 600 · rank by rsi 1 highest · hold 7 · stop none · take profit none · reshuffle weekly", "a book holds 5, 10 or 20"),
            ("book 600 · rank by rsi 1 highest · hold 5 · stop 9 typical days · take profit none · reshuffle weekly", "the stop is none or one of the rules' grammar's typical days"),
            ("book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit whole at 2 risks · reshuffle weekly", "a take-profit at a multiple of the risk needs a stop to set the risk"),
            ("book 600 · rank by rsi 1 highest · hold 5 · stop 2 typical days · take profit whole at 5 risks · reshuffle weekly", "the take-profit is none, or the whole or half at 1.5, 2 or 3 risks"),
            ("book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle daily", "a book reshuffles weekly, every two weeks, monthly or quarterly"),
            ("book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none", "a book's line names its index, what it ranks by, how many it holds, its stop, its take-profit and its reshuffle"),
            ("book 600 · hold 5 · hold 10 · rank by rsi 1 highest · stop none · take profit none · reshuffle weekly", "not a part of a book's line, or a part named twice"),
        })
        {
            var read = BookGrammar.Parse(line);

            Assert.Null(read.Line);
            Assert.StartsWith(refused, read.Refused, StringComparison.Ordinal);
        }
    }

    const int BookSessions = 45;

    // Six members A to F over 45 weekdays from 3 Jan 2005, each opening and closing at 100 with a high of 101 and a low of 99,
    // so each typical move is 2 from its 14th session; rsi 10 to 60 in order, A's and B's swapped from the 6th session. D falls
    // to 95 on the 26th session and E reaches 109 on the 27th.
    static BookPanel BookConstructed()
    {
        var calendar = Weekdays(new DateOnly(2005, 1, 3), new DateOnly(2005, 12, 30)).Take(BookSessions).ToArray();

        BookMember Member(int at)
        {
            double[] Flat(double value) => [.. Enumerable.Repeat(value, BookSessions)];

            var low = Flat(99);
            var high = Flat(101);
            var rsi = Flat(10 * (at + 1));

            for (var session = 5; session < BookSessions && at < 2; session++)
            {
                rsi[session] = at == 0 ? 20 : 10;
            }

            if (at == 3)
            {
                low[25] = 95;
            }

            if (at == 4)
            {
                high[26] = 109;
            }

            var noValue = Flat(double.NaN);

            return new BookMember(((char)('A' + at)).ToString(), Flat(100), high, low, Flat(100), [.. Enumerable.Repeat(true, BookSessions)], noValue, new Dictionary<string, double[]> { ["rsi"] = rsi });
        }

        return new BookPanel(calendar, [.. Enumerable.Range(0, 6).Select(Member)]);
    }

    [Fact]
    public void AConstructedBookIsRankedHeldSoldAndReshuffledByHandUnderTwoLines()
    {
        var panel = BookConstructed();
        var day = panel.Calendar;

        // Half the published spread at 100 for a company of no stated value, its $1 to 2 billion band: 0.129% / 2.
        const double Half = 0.129 / 200;

        Assert.Equal(0.001 * 100 * Half, BookWalk.CostOf(0.001, 100, double.NaN), 15);
        Assert.Equal((0.1, 0.1, 0.05), (BookWalk.ShareOf(5), BookWalk.ShareOf(10), BookWalk.ShareOf(20)));

        // The first line: the five highest rsi weekly, no stop and no take-profit. Each is bought at the open after the first
        // session at a tenth of the account, 0.001 shares at 100, half of the account left in cash; on the 6th session's close A
        // takes B's place, so at the 7th's open B is sold and A bought at a tenth of what the account is worth then, every
        // other holding trimmed to the same share.
        var weekly = BookGrammar.Parse("book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle weekly").Line!;
        var walked = BookWalk.Walk(weekly, panel);
        var first = walked.Trades.Where(trade => trade.Session == day[1]).ToArray();

        Assert.Equal(["B", "C", "D", "E", "F"], first.Select(trade => trade.Ticker).Order(StringComparer.Ordinal));
        Assert.All(first, trade => Assert.Equal((0.001, 100.0, BookWalk.Reshuffled, Math.Round(0.001 * 100 * Half, 15)), (Math.Round(trade.Shares, 12), trade.Price, trade.Why, Math.Round(trade.Cost, 15))));

        var worth = 1 - (5 * 0.001 * 100 * Half);
        var sixth = walked.Trades.Where(trade => trade.Session == day[6]).ToDictionary(trade => trade.Ticker);

        Assert.Equal(-0.001, sixth["B"].Shares, 12);
        Assert.Equal(0.1 * worth / 100, sixth["A"].Shares, 12);
        Assert.All(["C", "D", "E", "F"], ticker => Assert.Equal((0.1 * worth / 100) - 0.001, sixth[ticker].Shares, 12));
        Assert.DoesNotContain(walked.Trades, trade => trade.Why is BookWalk.Stopped or BookWalk.TookProfit);
        Assert.InRange(walked.Invested!.Value, 0.5 * (BookSessions - 1) / BookSessions * 0.999, 0.5 * (BookSessions - 1) / BookSessions * 1.001);

        // The second line: the five lowest rsi monthly with a stop 2 typical days under the buy and the whole sold at 2 times the
        // risk. No stock is bought at the first reshuffle, no typical move standing yet; at the open after the 22nd session A to
        // E are bought at 100, each stop 96 and each take-profit 108; D's low of 95 sells it at 96 and E's high of 109 sells it
        // at 108; and at the open after the 43rd session both are bought again.
        var monthly = BookGrammar.Parse("book 600 · rank by rsi 1 lowest · hold 5 · stop 2 typical days · take profit whole at 2 risks · reshuffle monthly").Line!;
        var held = BookWalk.Walk(monthly, panel);

        Assert.Equal(day[22], held.Trades[0].Session);
        Assert.Equal(["A", "B", "C", "D", "E"], held.Trades.Where(trade => trade.Session == day[22]).Select(trade => trade.Ticker).Order(StringComparer.Ordinal));
        Assert.Equal(("D", -0.001, 96.0, BookWalk.Stopped), Shape(held.Trades.Single(trade => trade.Session == day[25])));
        Assert.Equal(("E", -0.001, 108.0, BookWalk.TookProfit), Shape(held.Trades.Single(trade => trade.Session == day[26])));
        Assert.Equal(["D", "E"], held.Trades.Where(trade => trade.Session == day[43] && trade.Shares > 0.0005).Select(trade => trade.Ticker).Order(StringComparer.Ordinal));

        static (string, double, double, string) Shape(BookTrade trade) => (trade.Ticker, Math.Round(trade.Shares, 12), trade.Price, trade.Why);
    }

    [Fact]
    public void ABooksMonthsAreReadInOneStepDownWithARuleIdeaWorkedByHand()
    {
        // Two months of 2018 at +0.25 points and each month of 2019 and 2020 at +0.5, each placed by its day from 1 Jan 2019 as
        // its session: the 24 month ends fall two to each of 12 blocks of 63, each summing +1.0.
        var origin = new DateOnly(2019, 1, 1);
        var months = new List<BookMonth> { new(new DateOnly(2018, 10, 31), 0.0025, 0), new(new DateOnly(2018, 11, 30), 0.0025, 0) };

        for (var month = 0; month < 24; month++)
        {
            var first = origin.AddMonths(month);

            months.Add(new BookMonth(first.AddMonths(1).AddDays(-1), 0.005, 0));
        }

        var book = BookWalk.FiguresOf(new BookWalked(months, 0.5, [], []), on => on.DayNumber - origin.DayNumber, 800);

        Assert.Equal((2, 0.25, 24, 0.5), (book.EarlyPicks, Math.Round(book.EarlyEdge!.Value, 12), book.LatePicks, Math.Round(book.LateEdge!.Value, 12)));
        Assert.Equal(Enumerable.Range(0, 12).Select(block => (block, 1.0)), book.Blocks.Select(block => (block.Block, Math.Round(block.Sum, 12))));

        // A rule idea of the same run whose 12 blocks each sum +1 in its own unit: read together, only the arrangement with every
        // block's sign kept reaches either one's mark, 1 of the 4,096, under the bar of 1 in 1,040, so both pass.
        var rule = new IdeaFigures(30, 0.1, 60, 0.2, [.. Enumerable.Range(0, 12).Select(block => (block, 1.0))]);
        var verdicts = IdeaTester.Verdicts([rule, book]);

        Assert.All(verdicts, verdict => Assert.Equal((1.0 / 4096, IdeaTester.Passed), (verdict.Adjusted!.Value, verdict.Verdict)));
    }

    [Fact]
    public async Task TheBookRunWritesItsNotebookRowSayingHowMuchOfTheAccountItHeldWhichTheNotebookDrawsInPoints()
    {
        using var store = new TemporaryStore().Migrated();
        var panel = BookConstructed();
        var rsi = LedgerReadings.IndexOf("rsi");

        foreach (var member in panel.Members)
        {
            for (var at = 0; at < panel.Calendar.Length; at++)
            {
                var readings = new double?[LedgerReadings.Count];

                readings[rsi] = member.Readings["rsi"][at];

                var on = panel.Calendar[at].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                store.Execute($"INSERT INTO session_reading (index_code, session_date, ticker, readings, pin, source) VALUES ('SML', '{on}', '{member.Ticker}', '{Worker.Ledger.SetupLedger.ReadingsText(readings)}', '{LedgerReadings.Version}', 'build');");
                store.Execute(string.Create(CultureInfo.InvariantCulture, $"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES ('{member.Ticker}', '{on}', '{member.Open[at]}', '{member.High[at]}', '{member.Low[at]}', '{member.Close[at]}', '{member.Close[at]}', 1000, 'constructed');"));
            }
        }

        var clock = FixedClock.At(new DateTimeOffset(2026, 12, 1, 23, 0, 0, TimeSpan.Zero), SessionZones.UnitedStates);
        var run = new BookTestRun(clock, store.DatabaseFile, TextWriter.Null);
        var line = BookGrammar.Parse("book 600 · rank by rsi 1 highest · hold 5 · stop none · take profit none · reshuffle weekly").Line!;

        await Assert.ThrowsAsync<ArgumentException>(() => run.RunAsync("MID", [line], "the operator"));

        var tested = (await run.RunAsync("SML", [line], "the operator")).Single();

        Assert.Equal(BookWalk.Walk(line, panel).Trades.Count, tested.Walked.Trades.Count);
        Assert.Equal(
            ["the operator", "SML", "book", line.Canonical, "failed"],
            Query(store, "SELECT source || '|' || index_code || '|' || family || '|' || line || '|' || verdict FROM notebook;").Single().Split('|'));
        Assert.EndsWith(string.Create(CultureInfo.InvariantCulture, $" It held {tested.Walked.Invested!.Value * 100:0}% of the account in stocks on average."), Query(store, "SELECT why FROM notebook;").Single(), StringComparison.Ordinal);
        Assert.Equal("It held 49% of the account in stocks on average.", BookTestRun.InvestedWords(0.4891));
        Assert.Equal(1L, Scalar(store, "SELECT COUNT(*) FROM run_log WHERE stage = 'book-test';"));
        Assert.Equal(BookTestRun.Family, Web.App.SinglePageApp.BookFamily);

        using var host = new Reading.ReadSurface.Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/loop?universe=600"));

        Assert.Matches("<td data-h=\"2005 to 2018\" class=\"r num\">-0\\.[0-9]{2} points a month</td>", page);
        Assert.Contains("% of the account in stocks on average.</td>", page, StringComparison.Ordinal);
    }
}
