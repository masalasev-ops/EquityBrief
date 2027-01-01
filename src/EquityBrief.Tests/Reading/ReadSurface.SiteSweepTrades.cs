using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The site sweep holding every count of an account's trades to the rows it counts, and every open trade and waiting order to its
// account's shares and money: each broken on purpose and found.
// see: Every count of an account's trades is held to the rows it counts, and every open trade and waiting order to its shares and money
public partial class ReadSurface
{
    static string[] CountsOn(string html, string address, params SiteSweep.Drawn[] drawn) =>
        [.. SiteSweep.Counted(html, address, drawn.ToDictionary(page => page.Address, StringComparer.Ordinal)).Select(finding => finding.Words)];

    // The picker's header on the S&P 400 of 2026-12-04, "10 open trades" over a list of nine, and each other way a count can stand
    // beside rows it does not count: over no list, with no mark naming what it counts, and against the page it opens.
    [Fact]
    public void TheSweepFindsACountOfAnAccountsTradesThatDiffersFromItsRows()
    {
        const string trades = SinglePageApp.PickerTradesRoute + "?universe=400";
        var rows = string.Concat(Enumerable.Range(1, 9).Select(at => $"<tr data-row-of=\"{SinglePageApp.OpenCounted}\"><td>S{at}</td></tr>"));
        var list = $"<h2 data-count-of=\"{SinglePageApp.OpenCounted}\" data-count=\"9\" data-count-shown=\"9\">9 open trades</h2><table>{rows}</table>";

        string Header(int count) => "<p>Cash $1.00 · " + SinglePageApp.CountSame(SinglePageApp.OpenCounted, count, $"{count} open trades") + "</p>";

        Assert.Equal(["\"10 open trades\" counts 10, and its list counts 9"], CountsOn(Header(10) + list, trades));
        Assert.Empty(CountsOn(Header(9) + list, trades));

        // Over no list of them, where a nought needs none.
        Assert.Equal(["\"2 open trades\" counts 2, and the page draws no list of them"], CountsOn(Header(2), trades));
        Assert.Empty(CountsOn(Header(0), trades));

        // A figure of trades with no mark, on each page that counts an account's trades and on no other; one saying it is the
        // record's own passes.
        foreach (var address in new[] { trades, SinglePageApp.PickerTabRoute, SinglePageApp.PaperAccountsRoute + "?universe=600", SinglePageApp.PaperRuleRoute + "drift" })
        {
            Assert.Equal(["\"26 open\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts"], CountsOn("<span>26 open</span>", address));
            Assert.Equal(["\"3 waiting\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts"], CountsOn("<span>3 waiting</span>", address));
            Assert.Equal(["\"4 closed trades\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts"], CountsOn("<span>4 closed trades</span>", address));
            Assert.Empty(CountsOn("<span data-record-count>26 open, 4 closed trades</span><b>49 of 50 closed trades</b>", address));

            // A trade's row drawing the day it was bought beside the word open in the next cell.
            Assert.Empty(CountsOn("<table><tr><td>$205.50</td><td>17 Nov 2026</td><td>open</td></tr></table>", address));
        }

        Assert.Empty(CountsOn("<span>26 open</span>", "#/run"));

        // A figure whose rows another page draws is held to that page, and a page the sweep never drew is found.
        var opened = new SiteSweep.Drawn(trades, "S&P 400", string.Empty, 200, list, TimeSpan.Zero, true);

        string Tile(int count) => "<a href=\"x\">" + SinglePageApp.CountAt(SinglePageApp.OpenCounted, count, trades, $"{count} open") + "</a>";

        Assert.Empty(CountsOn(Tile(9), SinglePageApp.PickerTabRoute, opened));
        Assert.Equal(["\"10 open\" counts 10, and the page it opens counts 9"], CountsOn(Tile(10), SinglePageApp.PickerTabRoute, opened));
        Assert.Equal([$"\"9 open\" counts 9, and the sweep drew no page at {trades} to hold it to"], CountsOn(Tile(9), SinglePageApp.PickerTabRoute));
    }

    // Over the constructed night, two open trades and one waiting order of the S&P 400's breakout: a card's count raised by one, an
    // open trade's shares taken out and another page's raised by one, a waiting order's shares and money taken out, and a figure of
    // trades planted with no mark, each found on the page it stands on and nothing else found. A page slow as first drawn is
    // drawn a second time, as every page is on a busy machine, and the plants and the findings are the same.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheSweepFindsATradeWithNoSharesAnotherAccountsSharesAndAWaitingOrderWithNoMoney(bool everyPageTwice)
    {
        using var store = SweptNight();
        var planted = new HashSet<(string Route, string What)>();
        var drawings = new Dictionary<string, int>(StringComparer.Ordinal);

        string Plant(string route, string body)
        {
            drawings[route] = drawings.GetValueOrDefault(route) + 1;

            string Broken(string on, string pattern, string with, string what)
            {
                var changed = Regex.Replace(on, pattern, with, RegexOptions.Singleline);

                if (changed != on)
                {
                    planted.Add((route, what));
                }

                return changed;
            }

            return route switch
            {
                "/screens/paper/accounts?universe=400" => Broken(
                    Broken(body, "(<tr class=\"st-trade\"[^>]*data-ticker=\"M1\".*?)<td class=\"r num\" data-shares=\"\\d+\"[^>]*>\\d+</td>", "$1<td class=\"r\">-</td>", "shares out"),
                    "(<tr class=\"st-group\" data-on-group=\"breakout\">.*?)<span data-count-of=\"statement-open-list-breakout\" data-count=\"2\" data-count-same>2 open",
                    "$1<span data-count-of=\"statement-open-list-breakout\" data-count=\"3\" data-count-same>3 open",
                    "count raised") + "<p>19 open trades</p>",
                "/screens/paper/rule/breakout?universe=400" => Broken(body, "(data-ticker=\"M1\".*?)<td class=\"r num\" data-shares=\"\\d+\"[^>]*>\\d+</td>", "$1<td class=\"r num\" data-shares=\"999\">999</td>", "shares raised"),
                "/screens/home?universe=400" => Broken(body, "<p class=\"bt-money\" data-row=\"money\"[^>]*>[^<]*</p>", "<p class=\"bt-money\" data-row=\"money\"></p>", "money out"),
                _ => body,
            };
        }

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, Plant(route, body))), drawnAgainPast: everyPageTwice ? TimeSpan.Zero : null);

        Assert.Equal(["count raised", "money out", "shares out", "shares raised"], planted.Select(plant => plant.What).Order(StringComparer.Ordinal));

        if (everyPageTwice)
        {
            // Every plan's address on an index asks for one drawing, so a drawing is asked for twice an address. The shell and the
            // light are no page, and each is asked for once; and so is a page a link to one trade opens, which is read for that trade
            // and timed by no one.
            static bool OfOneTrade(string route) => Regex.IsMatch(route, "[?&](?:plan|tab)=");

            Assert.DoesNotContain(drawings, page => page.Value % 2 != 0 && !OfOneTrade(page.Key) && page.Key is not (SinglePageApp.LightRoute or EquityBrief.Api.Reading.SiteSweep.ShellRoute));
            Assert.Equal([1, 1], new[] { EquityBrief.Api.Reading.SiteSweep.ShellRoute, SinglePageApp.LightRoute }.Select(once => drawings[once]));
            Assert.DoesNotContain(planted, plant => drawings[plant.Route] != 2);
        }

        // M1 as its account bought it: a tenth of its worth at the 50.00 its plan was set at, the account a little under its
        // $100,000 once M3's buy paid its costs, so 199 shares.
        var book = await new ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("MID", DateOnly.Parse(StatesDay, System.Globalization.CultureInfo.InvariantCulture), EquityBrief.Core.Cards.AccountSettings.Example);
        var listed = DateOnly.Parse(IndexNight, System.Globalization.CultureInfo.InvariantCulture);
        var own = book.OfFamily("breakout", "M1", listed)!.Shares;

        Assert.Equal(199, own);

        string[] expected =
        [
            "count: Paper trading's accounts (#/paper/accounts?universe=400): \"19 open trades\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts",
            "count: Paper trading's accounts (#/paper/accounts?universe=400): \"3 open\" counts 3, and its list counts 2",
            "money: Home (#/?universe=400): the waiting order M2 of 2026-09-30, New high on the S&P 400 is drawn with no shares",
            "money: Paper trading's accounts (#/paper/accounts?universe=400): the open trade M1 of 2026-10-02, New high on the S&P 400 is drawn with no shares",
            $"money: Paper trading, a rule (#/paper/rule/breakout?universe=400): the open trade M1 of 2026-10-02, New high on the S&P 400 is drawn with 999 shares, and its account holds {own}",
        ];

        Assert.Equal(string.Join("\n", expected), string.Join("\n", sweep.Findings.Where(finding => !OfItsTime(finding)).Select(finding => $"{finding.Kind}: {finding.Page}: {finding.Words}").Order(StringComparer.Ordinal)));

        // Shares with no money beside them, over the one read's own states.
        var key = OrderStatuses.Key(SetupNames.WhoOf("breakout", "S&P 400"), "M1", listed);

        string[] Over(string tag, string marks, string body) => [.. SiteSweep.Unsized($"<{tag} data-state=\"bought\" data-key=\"{key}\"{marks}>{body}</{tag}>", book)];

        Assert.Equal(["the open trade M1 of 2026-10-02, New high on the S&P 400 is drawn with no money beside its shares"], Over("p", string.Empty, $"{own} shares at 48.00"));
        Assert.Empty(Over("p", string.Empty, $"{own} shares, $9,600"));

        // A one-line link to the plan, whose page states them, and a past day's event are no open trade drawn.
        Assert.Empty(Over("a", string.Empty, "M1"));
        Assert.Empty(Over("p", " data-event", "M1 bought"));
    }

    // The closed picks the picker's own rules state in a sentence and draw no rows of: the running version's failing line above the
    // versions and on its own row, from its 30th closed pick, and the case of a version short of the trades a case needs. Each is
    // marked as the record's own and found by nothing, and the same page with the marks taken out is found once for each.
    [Fact]
    public void TheClosedPicksTheFailingLineAndAVersionsCaseStateAreMarkedAsTheRecordsOwn()
    {
        var night = new DateOnly(2026, 12, 15);
        JudgeRunRow[] runs = [new("judge-n-gspc", night, "picked", string.Empty, 503, 12, false) { Index = "GSPC", Standing = "running" }];
        var own = new PickerVersionsRead([], [], new Dictionary<string, int>(StringComparer.Ordinal), night);
        var failing = EquityBrief.Core.Judge.PickerVersions.Failing("S&P 500", [.. Enumerable.Repeat(0.1, 31)], 0.2, 0.15)!;
        var running = new PickerVersionView(1, "running", "Its words", string.Empty, null, null, new DateOnly(2026, 12, 5)) { Failing = failing, CaseLine = "The S&P 500's running version." };
        var paper = new PickerVersionView(2, "paper", "Its words", string.Empty, null, null, new DateOnly(2026, 12, 5))
        {
            CaseLine = EquityBrief.Core.Judge.PickerVersions.ShortWords("S&P 500", new DateOnly(2026, 12, 5), 7, null, null, null, null),
        };
        var view = JudgeScreen.Build(
            "GSPC", runs, [], new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(), new Dictionary<(string, DateOnly), double>(),
            new Dictionary<DateOnly, IReadOnlyList<(string, string)>>(), [], [], [], EquityBrief.Core.Cards.AccountSettings.Example, (_, _, _) => null, draws: 0, own: own)
            with { FailingLine = failing, OwnVersions = [running, paper] };
        var drawn = SinglePageApp.OwnRules(view, Universes.Large);

        Assert.Equal("Trailing the S&P 500 fund and random picks over its last 31 closed picks.", failing);
        Assert.Contains("Its running version is failing. ", drawn, StringComparison.Ordinal);

        static string Unheld(string words) => $"\"{words}\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts";

        foreach (var address in new[] { SinglePageApp.PickerTabRoute, SinglePageApp.PickerTabRoute + "?universe=400", SinglePageApp.PickerTabRoute + "?universe=600" })
        {
            Assert.Empty(CountsOn(drawn, address));
            Assert.Equal(
                [Unheld("31 closed"), Unheld("7 closed trades"), Unheld("31 closed")],
                CountsOn(drawn.Replace(" data-record-count", string.Empty, StringComparison.Ordinal), address));
        }
    }

    // A paper version's line on the picker's page of each index, whose trades the page draws no rows of: its open and closed counts
    // are marked as the account's own record and found by nothing, and the same words with no mark are found as the sweep of the
    // night of 2026-12-04 found them.
    [Fact]
    public void APaperVersionsCountsOnThePickersPageAreMarkedAsItsAccountsOwnRecord()
    {
        var version = new JudgeVersionView(2, new DateOnly(2026, 11, 24), new DateOnly(2026, 12, 4), [], new EquityBrief.Core.Judge.JudgeScoreboard(0, 0, null, null, 300), []);
        var words = SinglePageApp.PaperAccountWords(version);
        var unmarked = Regex.Replace(words, "<span data-record-count>(.*?)</span>", "<span>$1</span>");

        Assert.Equal("Its own account: 0.0% since Tue 24 Nov, <span>0 open, 0 closed</span>.", unmarked);
        Assert.StartsWith("Its own account: 0.0% since Tue 24 Nov, ", SinglePageApp.OwnAccountWords(version, SinglePageApp.PickerTradesRoute), StringComparison.Ordinal);

        foreach (var address in new[] { SinglePageApp.PickerTabRoute, SinglePageApp.PickerTabRoute + "?universe=400", SinglePageApp.PickerTabRoute + "?universe=600" })
        {
            Assert.Empty(CountsOn(words, address));
            Assert.Equal(
                ["\"0 open\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts", "\"0 closed\" is a count the sweep cannot hold to rows: it carries no mark naming what it counts"],
                CountsOn(unmarked, address));
        }
    }
}
