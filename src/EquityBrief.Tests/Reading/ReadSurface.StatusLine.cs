using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A page of the Improvement loop stands under one status line, a list of the strategies names all seven with why one
// holds nothing, and on a night the market check closed Home and Plans say what still buys and what does not. Each of the sweep's
// two checks is shown to find what is planted.
// see: A loop page stands under one status line, and a list of strategies says why one holds nothing
public partial class ReadSurface
{
    static readonly MonthlyRunState DecembersRun = new("2026-12", new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 7));

    static readonly MonthlyRunState NovembersRun = new("2026-11", new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 9));

    // A month tested again reads its newest run in the line, and each earlier test is a choice of the menu beside it.
    [Fact]
    public void AMonthTestedAgainIsSaidInTheStatusLineAndItsEarlierTestIsAChoiceOfItsMenu()
    {
        static LoopRunRow Run(string id) => new(id, "2026-12", "GSPC", new DateOnly(2026, 11, 30), "2026-12-05T10:00:00Z", 5);

        MonthTest[] tests = [new(Run("loop-month-2026-12-b"), new DateOnly(2026, 12, 14), []), new(Run("loop-month-2026-12-a"), new DateOnly(2026, 12, 7), [DriftRule.Name])];
        var frame = new LoopFrame(["2026-12", "2026-11"], [DecembersRun, NovembersRun]) { Month = "2026-12", Tests = tests };

        var newest = WebUtility.HtmlDecode(SinglePageApp.LoopTop(Universes.Large, SinglePageApp.LoopMonthTab, frame));

        Assert.Contains("December 2026's run, tested again 14 Dec 2026.", newest, StringComparison.Ordinal);
        Assert.Contains("data-earlier-run=\"loop-month-2026-12-a\"", newest, StringComparison.Ordinal);
        Assert.Contains("December 2026, the earlier test of 7 Dec 2026, measured on the old rules of Strong earnings</option>", newest, StringComparison.Ordinal);

        var earlier = WebUtility.HtmlDecode(SinglePageApp.LoopTop(Universes.Large, SinglePageApp.LoopMonthTab, frame with { EarlierRun = "loop-month-2026-12-a" }));

        Assert.Contains("December 2026's earlier test, of 7 Dec 2026, measured on the old rules of Strong earnings; every page reads the newest, of 14 Dec 2026.", earlier, StringComparison.Ordinal);
        Assert.Contains("data-run-again=\"earlier\"", earlier, StringComparison.Ordinal);
        Assert.Matches("<option[^>]*data-earlier-run=\"loop-month-2026-12-a\"[^>]* selected", earlier);
        Assert.Empty(SiteSweep.StatusApart(earlier));
    }

    [Fact]
    public void TheSweepFindsASecondStatusLineAndALineOutsideIt()
    {
        var top = SinglePageApp.LoopTop(Universes.Large, SinglePageApp.LoopMonthTab, new LoopFrame(["2026-12"], [DecembersRun]));

        Assert.Empty(SiteSweep.StatusApart(top));
        Assert.Equal(["it draws 2 status lines, where a page of the Improvement loop draws one"], SiteSweep.StatusApart(top + top).Take(1));
        Assert.Equal(["it draws the run it reads outside its status line, which holds it"], SiteSweep.StatusApart(top + "<p class=\"loop-monthly\">December 2026</p>"));
        Assert.Equal(["it draws the decision due outside its status line, which holds it"], SiteSweep.StatusApart(top + "<p class=\"loop-due\">Due</p>"));
        Assert.Equal(["it draws the menu of runs outside its status line, which holds it"], SiteSweep.StatusApart(top + "<select data-run-picker></select>"));
        Assert.Equal(["it draws when it was drawn outside its status line, which holds it"], SiteSweep.StatusApart(top + "<span data-drawn-slot></span>"));
    }

    [Fact]
    public void TheSweepFindsAListOfStrategiesLeavingOneOutOrSayingNothingOfAnEmptyOne()
    {
        string List(Func<string, string> each) =>
            "<p data-strategy-list>" + string.Concat(LoopDecisions.LoopFamilies.Select(each)) + "</p>" + MarkRenderer.StrategyListEnd;

        var whole = List(family => $"<span data-strategy=\"{family}\">{family}</span>");

        Assert.Empty(SiteSweep.StatusApart(whole));
        Assert.Equal(
            ["its list of strategies leaves out Quality at a fair price without saying why"],
            SiteSweep.StatusApart(List(family => family == QualityRule.Name ? string.Empty : $"<span data-strategy=\"{family}\">{family}</span>")));
        Assert.Equal(
            ["its list of strategies draws Breakout with nothing and no word on why"],
            SiteSweep.StatusApart(List(family => family == BreakoutRule.Name ? $"<span data-strategy=\"{family}\" data-empty=\"true\">{family}</span>" : $"<span data-strategy=\"{family}\">{family}</span>")));
        Assert.Empty(SiteSweep.StatusApart(List(family => family == BreakoutRule.Name ? $"<span data-strategy=\"{family}\" data-empty=\"true\" data-empty-why=\"it has bought nothing\">{family}</span>" : $"<span data-strategy=\"{family}\">{family}</span>")));
    }

    // Each strategy under the chart of Accounts: five that bought, Quality at a fair price whose account bought nothing and the
    // sector heavyweights with no account on the index, each of the two saying why it draws no line.
    [Fact]
    public void AccountsNamesEveryStrategyAndWhyTwoEmptyOnesDrawNoLine()
    {
        static PaperAccountView Account(string family, int taken) =>
            new("list-" + family, family, PaperAccountView.Live, "Live", "words", "within luck", null, "risks", [], new PaperWalk([(new DateOnly(2026, 12, 1), 100_000m)], [], taken, 0, 0, null, null, null, null, null, []), taken, 0, null, new DateOnly(2026, 11, 16));

        var accounts = LoopDecisions.LoopFamilies.Where(family => family != HeavyweightRule.Name).Select(family => Account(family, family == QualityRule.Name ? 0 : 1)).ToArray();
        var key = WebUtility.HtmlDecode(MarkRenderer.StrategiesOnTheChart(accounts, "S&P 500"));
        var spans = Regex.Matches(key, "<span class=\"sk-one\" data-strategy=\"(?<key>[^\"]+)\"[^>]*>(?<said>[^<]*)</span>");

        Assert.Equal(LoopDecisions.LoopFamilies, spans.Select(span => span.Groups["key"].Value));
        Assert.Equal(
            [
                "Bounce in an uptrend", "Breakout", "Strong earnings", "Fundamentals", "Short-term dip",
                "Sector heavyweights: it trades no account on the S&P 500.",
                "Quality at a fair price: it has bought nothing since its revision began, so it draws no line yet.",
            ],
            spans.Select(span => span.Groups["said"].Value));
        Assert.Empty(SiteSweep.StatusApart(key));
    }

    // Home and Plans on a night the market check closed say what still buys, and on a night it left open neither does: Home in a line of
    // its own, and Plans in its boxes, the strategies that don't check in the market check's and the waiting orders in their own.
    [Fact]
    public void HomeAndPlansSayWhatStillBuysOnANightTheMarketCheckClosedAndNotOnOneItLeftOpen()
    {
        var app = new SinglePageApp();
        var marks = new MarkRenderer();

        Assert.Contains("data-still-buys data-ideas=\"0\" data-waiting=\"0\"", app.HomeRegion(marks, Day(share: 0.40, moved: 0.3), string.Empty), StringComparison.Ordinal);
        Assert.DoesNotContain("data-still-buys", app.HomeRegion(marks, Day(), string.Empty), StringComparison.Ordinal);
        Assert.DoesNotContain("data-still-buys", app.HomeRegion(marks, Day(share: 0.40, moved: 0.3) with { Running = true }, string.Empty), StringComparison.Ordinal);

        var groups = RestartGroups();
        PlanEntryView[] orders = [new(PlanEntryView.Waiting, BreakoutRule.Name, "WAIT"), new(PlanEntryView.Waiting, DriftRule.Name, "WAIT2")];

        string Boxes(bool open, int waiting) =>
            WebUtility.HtmlDecode(marks.Glance(new OneMinuteView(TheMarketLine(groups) with { Open = open, Breadth = open ? 0.62 : 0.41 }, [], null, RestartNight, groups), 2, [.. orders.Take(waiting)], "#/paper"));

        Assert.Contains("The other three don't check this and can still buy.", Boxes(open: false, 2), StringComparison.Ordinal);
        Assert.Contains("<span class=\"g-v\">2</span><span class=\"g-s\">From earlier nights. They still fill if the price comes to them.</span>", Boxes(open: false, 2), StringComparison.Ordinal);
        Assert.Contains("<span class=\"g-v\">1</span><span class=\"g-s\">From earlier nights. It still fills if the price comes to it.</span>", Boxes(open: false, 1), StringComparison.Ordinal);
        Assert.Contains("The other three don't check this. ", Boxes(open: true, 2), StringComparison.Ordinal);
        Assert.DoesNotContain("still", Boxes(open: true, 2), StringComparison.Ordinal);
    }

    // What still buys on a night the market check closed, as Home says it, worked by hand.
    [Theory]
    [InlineData(0, 0, "Nothing still buys tonight: no strategy whose own check let it buy found a new idea, and no order from an earlier night is waiting. Not buying: a new pick of any strategy the market check closed.")]
    [InlineData(2, 1, "Still buying tonight: 2 new ideas from strategies whose own market check let them buy, and 1 order placed on earlier nights, which still fill if the price comes to its. Not buying: a new pick of any strategy the market check closed.")]
    [InlineData(1, 3, "Still buying tonight: 1 new idea from strategies whose own market check let them buy, and 3 orders placed on earlier nights, which still fill if the price comes to theirs. Not buying: a new pick of any strategy the market check closed.")]
    [InlineData(0, 2, "Still buying tonight: no new idea, and 2 orders placed on earlier nights, which still fill if the price comes to theirs. Not buying: a new pick of any strategy the market check closed.")]
    public void ANightTheMarketCheckClosedSaysWhatStillBuysAndWhatDoesNot(int ideas, int waiting, string said) =>
        Assert.Equal(said, WebUtility.HtmlDecode(Regex.Replace(SinglePageApp.StillBuysLine(ideas, waiting), "<[^>]+>", string.Empty)));
}
