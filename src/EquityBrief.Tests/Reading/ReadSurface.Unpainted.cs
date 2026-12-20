using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// A shape of a chart no rule fills is drawn in the browser's own black in either palette. The reading follows a fill to its
// shape through the rules, the attributes and the elements around it, a token a palette does not declare filling nothing in
// that palette; the stock page's charts are filled by the stylesheet as it stands and by none where their rules reach the old
// page alone; and the sweep finds one planted where it was planted and none on the pages a night draws.
// see: Every mark of a chart is filled by a rule its palette reaches, and the sweep fails a mark the browser fills black
public partial class ReadSurface
{
    const string PlantedSheet = """
        :root{--up:#1f5b3c}
        @media (prefers-color-scheme: dark){ :root{--down:#f49089} }
        .name .gb-rev-up{fill:var(--up)}
        .dark-only{fill:var(--down)}
        .g .hollow{fill:none}
        .worries li[data-state='not read'] .worry-mark circle{fill:var(--up)}
        .lp-mark:hover{fill:var(--up)}
        """;

    [Fact]
    public void AShapeNoRuleFillsIsFoundInEachPaletteItGoesUnfilledIn()
    {
        Assert.Equal(
            ["it draws a rect of class \"gb-rev gb-rev-up\" in its growth-bars chart in the browser's own black, in both palettes"],
            Unpainted.Of("<section class=\"stock-page\"><svg class=\"growth-bars\"><rect class=\"gb-rev gb-rev-up\"/></svg></section>", PlantedSheet));
        Assert.Empty(Unpainted.Of("<section class=\"name\"><svg class=\"growth-bars\"><rect class=\"gb-rev gb-rev-up\"/></svg></section>", PlantedSheet));

        // A token the light palette does not declare fills nothing in it.
        Assert.Equal(
            ["it draws a circle of class \"dark-only\" in its dots chart in the browser's own black, in the light palette"],
            Unpainted.Of("<svg class=\"dots\"><circle class=\"dark-only\"/></svg>", PlantedSheet));

        // A fill named around the shape, on the shape itself or by a rule reaching what holds it; a value read against an attribute
        // with a space in it; a line, which the browser draws in no colour; and what is not drawn where it stands.
        Assert.Empty(Unpainted.Of("<svg><g class=\"g\"><path class=\"hollow\"/></g><g fill=\"var(--up)\"><circle/></g><rect style=\"fill:none\"/><line class=\"axis\"/><defs><path/></defs></svg>", PlantedSheet));
        Assert.Empty(Unpainted.Of("<ul class=\"worries\"><li data-state=\"not read\"><svg class=\"worry-mark\"><circle/></svg></li></ul>", PlantedSheet));
        Assert.Single(Unpainted.Of("<ul class=\"worries\"><li data-state=\"held\"><svg class=\"worry-mark\"><circle/></svg></li></ul>", PlantedSheet));

        // A pointer's hover is no fill a mark rests in.
        Assert.Single(Unpainted.Of("<svg><rect class=\"lp-mark\"/></svg>", PlantedSheet));
    }

    // Every chart the stock page draws with a rule once reaching the old page alone: the growth bars, the moves around reports, the
    // news bar, the ratings, the dividends and the calendar's dates.
    const string StockCharts = """
        <section class="chart-page stock-page"><div class="stock-tabs">
        <svg class="growth-bars"><rect class="gb-rev lg-swatch"/><rect class="gb-eps lg-swatch"/><rect class="gb-rev gb-rev-up"/><rect class="gb-rev gb-rev-down"/><rect class="gb-eps gb-eps-up"/><rect class="gb-eps gb-eps-down"/></svg>
        <svg class="reaction-range"><rect class="rr-move lg-swatch"/><rect class="rr-move rr-up"/><rect class="rr-move rr-down rr-past"/></svg>
        <svg class="news-bar"><rect class="nb-track"/><rect class="nb-positive"/><rect class="nb-negative"/></svg>
        <svg class="rating-bars"><rect class="rt-strong-buy lg-swatch"/><rect class="rt-buy"/><rect class="rt-hold"/><rect class="rt-sell"/><rect class="rt-strong-sell"/></svg>
        <svg class="dividend-bars"><rect class="db-raised lg-swatch"/><rect class="db-cut"/><rect class="db-level"/></svg>
        <svg class="calendar-timeline"><circle class="ct-dot ct-fomc"/><circle class="ct-dot ct-cpi"/><circle class="ct-dot ct-results"/></svg>
        </div></section>
        """;

    [Fact]
    public void TheStockPagesChartsAreFilledInBothPalettesAndNoneWhereTheirRulesReachTheOldPageAlone()
    {
        Assert.Empty(Unpainted.Of(StockCharts));

        // Each drawn no wider than its own drawing, so its legend and axes read at the size every other chart's do.
        Assert.Contains(".stock-page .fig>svg[data-mark]{max-width:min(100%,640px)}", Stylesheet.Css, StringComparison.Ordinal);

        var old = Stylesheet.Css;

        foreach (var kind in new[] { "gb-rev-up", "gb-rev-down", "gb-eps-up", "gb-eps-down", "rr-up", "rr-down", "nb-positive", "nb-negative", "rt-strong-buy", "rt-buy", "rt-sell", "rt-strong-sell", "db-raised", "db-cut", "ct-fomc", "ct-cpi" })
        {
            Assert.Contains(",.stock-page ." + kind, old, StringComparison.Ordinal);

            old = old.Replace(",.stock-page ." + kind, string.Empty, StringComparison.Ordinal);
        }

        Assert.Equal(16, Unpainted.Of(StockCharts, old).Count);
        Assert.All(Unpainted.Of(StockCharts, old), found => Assert.EndsWith("in the browser's own black, in both palettes", found, StringComparison.Ordinal));
    }

    // The old stock page's own rules, each reaching the stock page as it is now beside it, so none is lost to the page that took its
    // place: its cards' edges by their role, its tables' figures to the right, their key and group rows, and its two columns' rules.
    static IReadOnlyList<string> ReachingTheOldPageAlone(string css) =>
    [
        .. System.Text.RegularExpressions.Regex.Matches(css, @"(?:^|\})\s*(?<selectors>[^{}@/]*)\{", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(rule => rule.Groups["selectors"].Value.Split(','))
            .SelectMany(selectors => selectors.Where(one => one.Trim().StartsWith(".name ", StringComparison.Ordinal) && !selectors.Contains(".stock-page " + one.Trim()[6..], StringComparer.Ordinal)))
            .Select(one => one.Trim()),
    ];

    [Fact]
    public void EveryRuleOfTheOldStockPageReachesTheStockPageAsItIsNow()
    {
        Assert.Empty(ReachingTheOldPageAlone(Stylesheet.Css));
        Assert.Contains(".name .card,.stock-page .card{border-top-width:1px;border-top-color:var(--hair);border-left:4px solid var(--accent)}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Equal([".name td.num", ".name th.num"], ReachingTheOldPageAlone(Stylesheet.Css.Replace(",.stock-page td.num,.stock-page th.num{", "{", StringComparison.Ordinal)));
        Assert.True(Stylesheet.Css.Split(".stock-page ").Length > 30);
    }

    [Fact]
    public async Task TheSweepFindsAChartMarkNoRuleFillsWhereAPageDrawsItAndNoneElsewhere()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + "<svg class=\"planted\"><rect class=\"planted-bar\"/></svg>",
            _ => body,
        })));

        Assert.Equal(
            [("Paper trading's orders (#/paper/orders?universe=400)", "it draws a rect of class \"planted-bar\" in its planted chart in the browser's own black, in both palettes")],
            sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Colours).Select(finding => (finding.Page, finding.Words)).ToArray());
    }
}
