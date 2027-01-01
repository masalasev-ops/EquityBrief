using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Research;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Checks;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, the screens drawn to the design the operator approved: each mark over a full
// input and over the input it degrades on, asserting what it draws and the words it says in place
// of what it cannot draw; every screen laid out in cards whose keys close on what to take from a
// figure; the name page's opening; and the shell's palette and routing.
// see: Every region is a card ruled down its left by its role, stating where its figures came from and how to read them
public partial class ReadSurface
{
    // A constructed stretch of sessions around 108, each with a two-point range and a volume that
    // grows, so a chart has a span and a band drawn inside it is inside the pane.
    static ChartBar[] Sessions(int count) =>
    [
        .. Enumerable.Range(0, count).Select(at =>
        {
            var middle = 108m + decimal.Round((decimal)Math.Sin(at / 6.0) * 4m, 2);

            return new ChartBar(new DateOnly(2026, 6, 1).AddDays(at), middle - 0.5m, middle + 1m, middle - 1m, middle + 0.5m, 1000 + (at * 10));
        }),
    ];

    static double At(Match match, int group = 1) =>
        double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [Fact]
    public void TheLevelChartNamesItsBandsItsAveragesAndItsLastCloseAndSaysWhatItHasOverTooFewBars()
    {
        var bars = Sessions(60);
        var average = new ChartAverage("sma20", [.. bars.Select((bar, at) => at < 19 ? (double?)null : 107d + (at * 0.01))]);
        ChartBand[] bands = [new(104m, 105.5m, "support", true, 3), new(111m, 112m, "resistance", false, 2)];
        var marks = new MarkRenderer();

        var chart = marks.LevelChart("TEST", bars, [average], bands, new ChartFrame(Scale: 0.5));

        // Drawn at a size of its own, so the profile drawn beside it at the same scale lines up
        // price for price, and never the width of whatever holds it.
        Assert.Contains("width=\"731\" height=\"245\"", chart, StringComparison.Ordinal);
        Assert.DoesNotContain("width=\"100%\"", chart, StringComparison.Ordinal);

        // Each band's two edges drawn as lines, and nothing naming a band inside the plot, where
        // a name is written over the price it is about.
        Assert.Equal(2, Regex.Matches(chart, "class=\"m-edge-sup\"").Count);
        Assert.Equal(2, Regex.Matches(chart, "class=\"m-edge-res\"").Count);
        Assert.DoesNotContain(">support 104.00 to 105.50", chart, StringComparison.Ordinal);
        Assert.DoesNotContain(">resistance 111.00 to 112.00", chart, StringComparison.Ordinal);

        // The legend above the picture instead: the average with a swatch drawn in its own
        // stroke, and the two hues named, which is what the words inside the plot said.
        var legend = Regex.Match(chart, "<g class=\"m-legend\">.*?</g>", RegexOptions.Singleline).Value;

        Assert.Contains(">20-day average</text>", legend, StringComparison.Ordinal);
        Assert.Contains("class=\"m-legend-swatch\"", legend, StringComparison.Ordinal);
        Assert.Contains("m-legend-sup\" x=", legend, StringComparison.Ordinal);
        Assert.Contains(">nearest support</text>", legend, StringComparison.Ordinal);
        Assert.Contains(">nearest resistance</text>", legend, StringComparison.Ordinal);

        // And the nearest band's edges are drawn in that band's hue in the column, which is the
        // other half of what the words carried. The band at 111 to 112 is not the nearest.
        Assert.Contains("class=\"m-tick m-tick-sup\"", chart, StringComparison.Ordinal);
        Assert.DoesNotContain("m-tick-res", chart, StringComparison.Ordinal);

        // The last close as a rule across the pane and a tag carrying the stored close.
        var close = "$" + bars[^1].Close.ToString("#,##0.00", CultureInfo.InvariantCulture);

        Assert.Contains("class=\"m-now\"", chart, StringComparison.Ordinal);
        Assert.Contains($">{close}</text>", chart, StringComparison.Ordinal);

        // The tag sits beyond the plot rather than at a number kept here, read off the plot the
        // chart draws, so the column stays outside the picture at whatever width it is drawn.
        var plot = At(Regex.Match(chart, "<rect class=\"m-plot\"[^>]*width=\"([0-9.]+)\""));
        var tag = At(Regex.Match(chart, "<text class=\"m-nowtag-t\" x=\"([0-9.]+)\""));

        Assert.True(tag > plot, $"The close's tag sits at {tag}, inside a plot {plot} wide.");

        // Every price the right-hand column names is a stored one, the close or a band edge, to the
        // two places a picture prints a price at, and it names more than the close alone.
        var column = Regex.Match(chart, "<g class=\"price-column\".*?</g>", RegexOptions.Singleline).Value;
        var named = Regex.Matches(column, ">(\\$[0-9.]+)</text>").Select(match => match.Groups[1].Value).ToArray();

        Assert.True(named.Length >= 3, $"The column names {named.Length} price(s), expected at least 3.");
        Assert.DoesNotMatch(">[0-9.]+</text>", column);
        Assert.All(named, price => Assert.Contains(price, new[] { close, "$104.00", "$105.50", "$111.00", "$112.00" }));

        // The dates beneath it are stored sessions, the first and the last among them.
        var axis = Regex.Match(chart, "<g class=\"time-axis\">.*?</g>", RegexOptions.Singleline).Value;
        var dates = Regex.Matches(axis, @">(\d{4}-\d{2}-\d{2})</text>").Select(match => match.Groups[1].Value).ToArray();

        Assert.Equal(5, dates.Length);
        Assert.Equal(bars[0].SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dates[0]);
        Assert.Equal(bars[^1].SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dates[^1]);
        Assert.All(dates, date => Assert.Contains(bars, bar => bar.SessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) == date));

        // A session the moves table numbers is marked with its number above its candle, and a
        // date the chart does not hold is marked nowhere. Each carries what its own row says
        // and links to it, so a circle answers what it is where it is drawn.
        ChartMarker Marker(DateOnly session, int rank) =>
            new(
                session,
                $"{rank}: up 1.00% over one session, ending " + session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                $"#move-TEST-{rank}");

        var marked = marks.LevelChart(
            "TEST",
            bars,
            [],
            [],
            new ChartFrame(Markers: [Marker(bars[30].SessionDate, 1), Marker(new DateOnly(2020, 1, 1), 2), Marker(bars[10].SessionDate, 3)]));

        Assert.Matches("<a href=\"#move-TEST-1\"><g class=\"move-mark\" data-session=\"2026-07-01\"><title>1: up 1.00% over one session, ending 2026-07-01</title><circle class=\"m-mark\"[^>]*/><text class=\"m-mark-t\"[^>]*>1</text></g></a>", marked);
        Assert.Matches("<a href=\"#move-TEST-3\"><g class=\"move-mark\" data-session=\"2026-06-11\"><title>[^<]*</title><circle class=\"m-mark\"[^>]*/><text class=\"m-mark-t\"[^>]*>3</text></g></a>", marked);
        Assert.Equal(2, Regex.Matches(marked, "class=\"move-mark\"").Count);

        // Over too few bars it draws nothing and says how many it has against how many it needs.
        var one = marks.LevelChart("TEST", Sessions(1), [], []);

        Assert.DoesNotContain("<svg", one, StringComparison.Ordinal);
        Assert.Contains("data-sessions=\"1\"", one, StringComparison.Ordinal);
        Assert.Contains("TEST has 1 stored session, and a chart needs at least 2.", one, StringComparison.Ordinal);
    }

    [Fact]
    public void TheVolumeProfileIsDrawnAtASizeOfItsOwnWithTheChartsBandsBehindItAndSaysWhyWhenItHasNone()
    {
        var renderer = new MarkRenderer();
        var axis = renderer.AxisFor(Wide());

        var profile = renderer.VolumeProfile("TEST", Bands(), axis, [new ChartBand(20m, 22m, "support", true, 3)], 0.5);

        // A size of its own at every scale, which is what stops it being stretched across the
        // page, and the same scale the chart beside it is given.
        Assert.Contains("width=\"75\" height=\"193\"", profile, StringComparison.Ordinal);
        Assert.Contains("width=\"150\" height=\"386\"", renderer.VolumeProfile("TEST", Bands(), axis), StringComparison.Ordinal);
        Assert.DoesNotContain("100%", profile, StringComparison.Ordinal);

        // The chart's band carried across, behind the rows.
        Assert.Single(Regex.Matches(profile, "class=\"m-band-sup\""));
        Assert.True(profile.IndexOf("class=\"m-band-sup\"", StringComparison.Ordinal) < profile.IndexOf("class=\"band\"", StringComparison.Ordinal));

        // The even rule where a row would reach if the 1,000 shares were spread evenly over the
        // three bands: 333.33 of the busiest 500, across the 134 the rows are drawn in, from 8.
        var even = Regex.Match(profile, "<line class=\"m-evenrule\" x1=\"([0-9.]+)\"");

        Assert.True(even.Success);
        Assert.Equal(8 + (1000d / 3 / 500 * 134), At(even), 1);
        Assert.Contains(">even</text>", profile, StringComparison.Ordinal);

        // Twice even is past the busiest row, so no rule is drawn off the pane for it.
        Assert.DoesNotContain("m-evenrule2", profile, StringComparison.Ordinal);

        // With no bands it says why, rather than drawing an empty pane.
        var none = renderer.VolumeProfile("TEST", [], axis);

        Assert.DoesNotContain("<svg", none, StringComparison.Ordinal);
        Assert.Contains("TEST has no volume profile, which is what a name with fewer than sixty stored sessions gets.", none, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePlanColumnCentresThePriceKeepsEveryLabelOnItsOwnLineAndSaysSoWhereThereIsNothingToBuy()
    {
        var marks = new MarkRenderer();

        // Rows crowded into a few cents, which put three labels on one line before they were spread.
        PlanRow[] rows =
        [
            new(98m, 99m, PlanKind.Tranche, "buy on the price reaching the zone, stop on a daily close below 97.9", true),
            new(97.9m, 97.9m, PlanKind.Stop, "stop for the 98 zone", true),
            new(97.5m, 98.2m, PlanKind.Tranche, "buy on a failed breakdown back into the zone, stop on a daily close below 97.8", true),
            new(97.8m, 97.8m, PlanKind.Stop, "stop for the 97.5 zone", true),
            new(97.7m, 97.7m, PlanKind.Invalidation, "the whole position is wrong below this", true),
            new(104m, 105m, PlanKind.Exit, "sell 1/2 of the position", true),
            new(108m, 109m, PlanKind.Exit, "the last 1/2 is held on a stop trailed under the price, not sold at a price", true, Trails: true),
        ];

        var svg = marks.PlanColumn("TEST", 100m, rows);

        // The price now in the middle of the column: 40 above the drawing's middle half of 360.
        Assert.Equal(220, At(Regex.Match(svg, "<line class=\"m-nowline\" x1=\"0\" y1=\"([0-9.]+)\"")), 1);
        Assert.Contains(">Price now 100.00</text>", svg, StringComparison.Ordinal);

        // One label per row, zones named right of the axis and rules left of it, and no two
        // labels on one side within a line of each other.
        var labels = Regex.Matches(svg, "<text class=\"plan-label [^\"]*\" x=\"([0-9.]+)\" y=\"([0-9.]+)\"")
            .Select(match => (X: At(match), Y: At(match, 2)))
            .ToArray();

        Assert.Equal(rows.Length, labels.Length);
        Assert.Equal(2, labels.Select(label => label.X).Distinct().Count());

        foreach (var side in labels.GroupBy(label => label.X))
        {
            var lines = side.Select(label => label.Y).Order().ToArray();

            for (var at = 1; at < lines.Length; at++)
            {
                Assert.True(lines[at] - lines[at - 1] >= 13, $"Two labels at x={side.Key} sit {lines[at] - lines[at - 1]:0.#} apart.");
            }
        }

        // A label moved off its price is joined back to it.
        Assert.Contains("class=\"m-leader\"", svg, StringComparison.Ordinal);

        Assert.Contains(">Buy 98.00 to 99.00</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">Sell at 104.00 to 105.00</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">Trail from 108.00 to 109.00</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">Stop 97.90</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">Invalidation 97.70</text>", svg, StringComparison.Ordinal);

        // A plan with nothing to buy says so where its purchases would be.
        var sellsOnly = marks.PlanColumn("TEST", 100m, [new(104m, 105m, PlanKind.Exit, "sell 1/3", true)]);

        Assert.Contains("<g class=\"no-purchase\"><rect class=\"m-absent\"", sellsOnly, StringComparison.Ordinal);
        Assert.Contains(">No support band below the price.</text>", sellsOnly, StringComparison.Ordinal);
        Assert.Contains(">No purchase and no invalidation are drawn.</text>", sellsOnly, StringComparison.Ordinal);
        Assert.Contains(">1 exit zone, above the price.</text>", sellsOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("no-purchase", svg, StringComparison.Ordinal);

        // And a name with no plan says so and draws no picture.
        Assert.Contains("has no plan to draw", marks.PlanColumn("TEST", 100m, []), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMomentumPanelDrawsAStretchWithNoReadingAsADashedBoxWithItsCountAndNeverAsALine()
    {
        var values = Enumerable.Range(0, 200).Select(at => at < 60 ? (double?)null : 40 + (at % 20)).ToArray();

        var panel = new MarkRenderer().MomentumPanel("TEST", [new MomentumReading("rsi14", values, 50, 0, 100)]);

        // The usual range drawn behind the reading, which a fixed scale is what makes drawable.
        Assert.Single(Regex.Matches(panel, "class=\"m-neutral\""));

        // The sixty sessions with no reading are one dashed box saying how many.
        var gap = Assert.Single(Regex.Matches(panel, "<g class=\"not-computed\" data-sessions=\"(\\d+)\">(.*?)</g>", RegexOptions.Singleline));

        Assert.Equal("60", gap.Groups[1].Value);
        Assert.Contains("class=\"m-absent\"", gap.Groups[2].Value, StringComparison.Ordinal);
        Assert.Contains(">60 of 200 sessions: not yet computed</text>", gap.Groups[2].Value, StringComparison.Ordinal);

        // And the line begins past the box rather than running across it.
        var box = Regex.Match(gap.Groups[2].Value, "<rect class=\"m-absent\" x=\"([0-9.]+)\" y=\"[0-9.]+\" width=\"([0-9.]+)\"");
        var start = Regex.Match(panel, "<path class=\"m-mom\" d=\"M([0-9.]+) ");

        Assert.True(At(start) > At(box) + At(box, 2), $"The line starts at {At(start)}, inside the box ending at {At(box) + At(box, 2)}.");

        // The gap between the two momentum lines drawn as bars about its rule, one per reading.
        var hist = new MarkRenderer().MomentumPanel("TEST", [new MomentumReading("macd_hist", [null, 0.5, -0.25, 1.0], 0, null, null)]);

        Assert.Equal(3, Regex.Matches(hist, "class=\"m-hist\"").Count);
        Assert.DoesNotContain("<path", hist, StringComparison.Ordinal);
        Assert.Contains("data-sessions=\"1\"", hist, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMomentumPanelDrawsTheConvergenceLineItsSignalAndTheirGapOnOneAxisAndNamesRelativeStrengthsEdges()
    {
        // Forty sessions whose warm-ups end where the engine's do: relative strength from the
        // fifteenth, the line from the twenty-seventh, its signal and the gap from the thirty-fifth.
        // Every figure below is read off these values by hand.
        const int Sessions = 40;

        double?[] From(int first, Func<int, double> value) =>
            [.. Enumerable.Range(0, Sessions).Select(at => at < first ? (double?)null : value(at))];

        var panel = new MarkRenderer().MomentumPanel("TEST",
        [
            new MomentumReading("rsi14", From(14, at => 50 + (at % 10)), 50, 0, 100),
            new MomentumReading("macd", From(26, at => at / 25.0), 0, null, null),
            new MomentumReading("macd_signal", From(34, _ => 1.2), 0, null, null),
            new MomentumReading("macd_hist", From(34, _ => 0.36), 0, null, null),
        ]);

        string Pane(string name) =>
            Regex.Match(panel, $"<g class=\"pane\" data-pane=\"{name}\"(.*?)(?=<g class=\"pane\"|</svg>)", RegexOptions.Singleline).Groups[1].Value;

        string[] Readings(string pane) =>
            [.. Regex.Matches(pane, "<g class=\"reading\" data-name=\"([^\"]+)\"").Select(match => match.Groups[1].Value).Order(StringComparer.Ordinal)];

        // Two axes, not four: relative strength alone, and the three convergence readings on one.
        Assert.Equal(["strength", "convergence"], Regex.Matches(panel, "<g class=\"pane\" data-pane=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToArray());

        var strength = Pane("strength");
        var convergence = Pane("convergence");

        Assert.Equal(["rsi14"], Readings(strength));
        Assert.Equal(["macd", "macd_hist", "macd_signal"], Readings(convergence));

        // One zero rule the three are read against, the bars drawn before the two lines so the
        // lines cross over them, and the signal line apart from the line by its own dashed stroke.
        Assert.Single(Regex.Matches(convergence, "class=\"neutral-rule\""));
        Assert.True(convergence.IndexOf("class=\"m-hist\"", StringComparison.Ordinal) < convergence.IndexOf("<path class=\"m-mom\"", StringComparison.Ordinal));
        Assert.Single(Regex.Matches(Regex.Match(convergence, "data-name=\"macd\".*?</g>", RegexOptions.Singleline).Value, "<path class=\"m-mom\" "));
        Assert.Single(Regex.Matches(Regex.Match(convergence, "data-name=\"macd_signal\".*?</g>", RegexOptions.Singleline).Value, "<path class=\"m-mom-2\" "));

        // The sessions no reading of the pane holds are the dashed box: twenty-six before the
        // line begins, not the thirty-four before the signal line does.
        Assert.Equal("26", Regex.Match(convergence, "<g class=\"not-computed\" data-sessions=\"(\\d+)\"").Groups[1].Value);
        Assert.Equal("14", Regex.Match(strength, "<g class=\"not-computed\" data-sessions=\"(\\d+)\"").Groups[1].Value);

        // Each heading states where its readings stood at the last session: 50 + 39 % 10 is 59,
        // and 39 / 25 is 1.56, whose gap to a signal of 1.2 is the 0.36 the bars hold.
        Assert.Contains(">Relative strength over 14 sessions: 59 at the last session drawn</text>", strength, StringComparison.Ordinal);
        Assert.Contains(">Trend momentum, the solid line, and its signal line, dashed: the line <tspan class=\"gain\">+1.56</tspan>, its signal line <tspan class=\"gain\">+1.2</tspan> and the gap <tspan class=\"gain\">+0.36</tspan> at the last session drawn</text>", convergence, StringComparison.Ordinal);

        // Relative strength's two edges are drawn and named with its balanced rule, at the
        // heights 70, 30 and 50 take on an axis running 0 to 100: the plot's top edge plus its
        // height, less 3, less the value's share of the height less 6.
        var plot = Regex.Match(strength, "<rect class=\"m-plot\" x=\"[0-9]+\" y=\"([0-9]+)\" width=\"[0-9]+\" height=\"([0-9]+)\"/>");
        var top = double.Parse(plot.Groups[1].Value, CultureInfo.InvariantCulture);
        var tall = double.Parse(plot.Groups[2].Value, CultureInfo.InvariantCulture);
        double Height(double value) => top + tall - 3 - (value / 100 * (tall - 6));

        var edges = Regex.Matches(strength, "<line class=\"m-edge-rule\" x1=\"[0-9]+\" y1=\"([0-9.]+)\"")
            .Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();

        Assert.Equal(2, edges.Length);
        Assert.Equal(Height(70), edges[0], 1);
        Assert.Equal(Height(30), edges[1], 1);

        foreach (var named in new[] { "70, stretched upward", "30, stretched downward", "50, balanced" })
        {
            Assert.Contains($">{named}</text>", strength, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("m-edge-rule", convergence, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDistanceRowSaysNoneBelowOrNoneAboveInADashedBoxRatherThanDrawingAnEdge()
    {
        var marks = new MarkRenderer();

        var both = marks.DistanceRow(new UniverseCell("TEST", "Tech", 100m, "rising", 98m, 103m, 0.8, 2.5, 0.8));

        Assert.Contains("class=\"support-edge\"", both, StringComparison.Ordinal);
        Assert.Contains("class=\"resistance-edge\"", both, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(both, "class=\"m-dist-sup\""));
        Assert.Single(Regex.Matches(both, "class=\"m-dist-res\""));
        Assert.Contains(">S 0.8</text>", both, StringComparison.Ordinal);
        Assert.Contains(">2.5 R</text>", both, StringComparison.Ordinal);
        Assert.DoesNotContain("m-absent", both, StringComparison.Ordinal);

        // Past the scale's four typical days the block becomes an arrow, so a distant band does
        // not read as one at the edge of the picture.
        var far = marks.DistanceRow(new UniverseCell("TEST", "Tech", 100m, "rising", 90m, 103m, 6.0, 2.5, 2.5));

        Assert.Contains("class=\"m-link-sup\"", far, StringComparison.Ordinal);
        Assert.DoesNotContain("m-dist-sup", far, StringComparison.Ordinal);
        Assert.Contains(">S 6.0</text>", far, StringComparison.Ordinal);

        // No band on a side: the words in a dashed box, and nothing drawn that reads as an edge.
        var none = marks.DistanceRow(new UniverseCell("TEST", "Tech", 100m, "rising", null, null, null, null, null));

        Assert.Equal(2, Regex.Matches(none, "class=\"m-absent\"").Count);
        Assert.Contains(">none below</text>", none, StringComparison.Ordinal);
        Assert.Contains(">none above</text>", none, StringComparison.Ordinal);
        Assert.DoesNotContain("-edge\"", none, StringComparison.Ordinal);
        Assert.DoesNotContain("m-dist-", none, StringComparison.Ordinal);
    }

    // The contents at the head of a name's page, which is how a reader reaches a section
    // without scrolling for it. Read in both directions against the cards the page drew, so
    // neither a card nobody can reach nor an entry pointing at nothing can be written.
    [Fact]
    public async Task TheContentsNamesEveryCardTheNamePageDrewAndNothingElse()
    {
        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];
        var page = await client.GetStringAsync($"/screens/name/{name}");

        var contents = Regex.Match(page, "<nav class=\"contents\"[^>]*>.*?</nav>", RegexOptions.Singleline);

        Assert.True(contents.Success, "The name page draws no contents.");

        var entries = Regex.Matches(contents.Value, "<li(?: data-dated=\"\\d{4}-\\d{2}-\\d{2}\")?><a href=\"#([^\"]+)\"><span class=\"c-n\">(\\d+)</span>([^<]*)</a></li>")
            .Select(match => (Id: match.Groups[1].Value, At: int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture), Title: match.Groups[3].Value))
            .ToArray();

        // A page drawing the computed sections alone still reaches the count below, so the
        // floor is what a name with no research carries rather than what this one does.
        Assert.True(entries.Length >= 9, $"The contents names {entries.Length} card(s), expected at least 9.");
        Assert.Contains($"data-entries=\"{entries.Length}\"", contents.Value, StringComparison.Ordinal);

        // Numbered from one, contiguously, in the order the page draws.
        Assert.Equal([.. Enumerable.Range(1, entries.Length)], [.. entries.Select(entry => entry.At)]);
        Assert.All(entries, entry => Assert.NotEqual(string.Empty, entry.Title));

        // Every card the page drew is named once, and every entry reaches a card. The cards
        // are read off the markup rather than from a list kept here, so a card added without
        // an entry fails this without anything else being edited.
        // Both shapes a region is drawn in: an ordinary card, and the dashed outline a name
        // with no research is drawn in, which is a region a reader reaches like any other.
        var cards = Regex.Matches(page, "<section class=\"(?:card[^\"]*|absent)\" id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToArray();

        Assert.Equal(cards.Length, cards.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal([.. cards], [.. entries.Select(entry => entry.Id)]);

        // And the contents stands above the first card it names rather than among them.
        Assert.True(
            page.IndexOf("<nav class=\"contents\"", StringComparison.Ordinal) < page.IndexOf("<section class=\"card\" id=\"how-to-read\"", StringComparison.Ordinal),
            "The contents is drawn below the first card it names.");
    }

    // Section 4 of the architecture is the report region by region, and the name page is what it
    // specifies. Its rows are read against the contents of every fixture name's page, one name given
    // every written region and its industry a cycle: every region a page draws is a row, in the rows'
    // order, every row is a region some page draws, and the count the section states is its count of
    // rows, so a region added, dropped, renamed or moved on either side fails here.
    // see: Section 4 of the architecture defines the report region by region, and nothing outside the corpus does
    [Fact]
    public async Task SectionFourNamesEveryRegionTheNamePageDrawsInTheOrderItDrawsThem()
    {
        var document = Corpus.Read("docs/ARCHITECTURE.html");
        var rows = ReportRegions(document);

        // The reader, shown to read each row's first cell whole with its entities decoded, and to pass
        // over the heading row and every other section's tables.
        Assert.Equal(
            ["Tonight's figures", "How it got here"],
            [.. ReportRegions(
                "<h2>3. Before</h2><table><tr><td>Not this</td></tr></table>" +
                $"<h2>{ReportSection}</h2><p>up to two regions</p><table><tr><th>Region</th><th>What</th></tr>" +
                "<tr><td>Tonight&#39;s figures</td><td>x</td></tr><tr><td>How it got here</td><td>y</td></tr></table>" +
                "<h2>5. After</h2><table><tr><td>Nor this</td></tr></table>")]);

        // Eighteen since the 5.8 correction took the listing history off the page, twenty-one since the 12.2
        // correction drew the nights the live list picked a name before and named the swing readings and the gates,
        // nineteen since 18.1 folded why the name is here, its gates, its swing readings and its member readings
        // into how the rules read it, the night's figures into the levels and the nights before into the plan, and
        // drew the decision card as a region of its own, and twenty-three since 18.2 spread the numbers over the latest
        // quarter, what management said, the segments, the margins, the analysts, the dividend's safety and the
        // valuation.
        Assert.True(rows.Count >= 23, $"Section 4 names {rows.Count} region(s), expected at least 23.");

        using var store = await FixtureExpectations.WithListings();

        var night = NightIn(store);

        // The quarters fetch over every member as the night makes it after the close, which keeps the quarters, the trend,
        // the ratings and the dividend part the margins, the analysts, the dividend's safety and the valuation draw.
        await new EquityBrief.Worker.Quarters.QuarterFetcher(
            EquityBrief.Core.Providers.RecordedFundamentalsFeed.FromFolder(FixtureFolder()),
            EquityBrief.Core.Providers.RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            () => 0,
            EquityBrief.Core.Time.FixedClock.At(FixtureReplay.Night, EquityBrief.Core.Time.SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync("GSPC", "replay-quarters");

        // The fixture's researched name given every written region a page draws, each dated the night
        // the page draws, and its industry a cycle.
        string[] written =
        [
            .. SinglePageApp.AtTheTop,
            .. SinglePageApp.AfterTheQuarter,
            .. SinglePageApp.InTheSegments,
            .. SinglePageApp.AfterTheRules.Where(section => section != ClaimRules.CycleSection),
        ];

        foreach (var section in written)
        {
            store.Execute($"INSERT INTO research_section (ticker, section, version, as_of, model, status, prose, source_ids, reject_reason) VALUES ('KEYS', '{section}', 90, '{night}', 'a writer', 'accepted', 'A sentence.', '[]', NULL);");
        }

        ThemeDocument(store);
        ThemeCycle(store, 1, night, "accepted", "Orders across the industry are turning up from a low [D1].");

        // And the name's swing readings, member readings and gates for the night, and the session before, on which
        // the swing filter listed it, which its page draws as the nights the live list picked it before.
        var pageNight = DateOnly.ParseExact(night, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var earlier = EquityBrief.Core.Bars.ExchangeClosures.SessionsBetween(pageNight.AddDays(-7), pageNight)[^1].ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        store.Execute(
            "INSERT INTO swing_reading (ticker, session_date, bars, return_short, return_long, place_short, place_long, strength, recent_high, high_session, pullback_sessions, depth, dry_up, tightness, note) " +
            $"VALUES ('KEYS', '{night}', 250, 4.5, 9.0, 0.6, 0.7, 0.65, '330', '{earlier}', 1, 1.5, 0.8, 0.6, NULL);");
        store.Execute(
            "INSERT INTO member_reading (index_code, session_date, ticker, close, dollar_volume, cost, cost_double, profit) " +
            $"VALUES ('GSPC', '{night}', 'KEYS', '333.42', '445000000', 0.125, 0.25, 1);");
        GateRow(store, night, new Member("KEYS", Trigger: false));

        // And a family's card for it on the night, which its page draws third.
        store.Execute(
            "INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record) VALUES " +
            $"('GSPC', '{night}', 'pullback', 'KEYS', 1, '330', '320', '350', 'the rule', '{{}}', '[]', NULL);");
        store.Execute($"INSERT OR REPLACE INTO list_rule (session_date, rule) VALUES ('{earlier}', 'filter');");
        GateRow(store, earlier, new Member("KEYS", Passed: true, Rank: 1));

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var names = Rows(store, $"SELECT ticker FROM listing WHERE session_date = '{night}' AND ticker IN (SELECT ticker FROM bar) ORDER BY ticker;")
            .Select(row => row[0])
            .ToArray();

        Assert.True(names.Length >= 4, $"Read {names.Length} name page(s), expected at least 4.");

        var drawn = new List<string[]>();

        foreach (var ticker in names)
        {
            var page = await client.GetStringAsync($"/screens/name/{ticker}");
            var titles = ContentsTitles(page);
            var at = titles.Select(title => rows.IndexOf(title)).ToArray();

            // The researched name's written regions dated as written: what management said, and the segments, which hold
            // no filing in this store, by their newest written part, each written part under the day it was written.
            if (ticker == "KEYS")
            {
                Assert.Contains($"<div class=\"lbl\">What management said</div><div class=\"dl\"><span class=\"dl-k\">Written</span><b>{night}</b>", page, StringComparison.Ordinal);
                Assert.Contains($"<div class=\"lbl\">Segments</div><div class=\"dl\"><span class=\"dl-k\">Written</span><b>{night}</b>", page, StringComparison.Ordinal);

                foreach (var part in SinglePageApp.InTheSegments)
                {
                    Assert.Contains($"data-section=\"{part}\"><div class=\"dl\"><span class=\"dl-k\">Written</span><b>{night}</b>", page, StringComparison.Ordinal);
                }
            }

            Assert.True(
                at.All(index => index >= 0),
                $"{ticker}'s page draws a region section 4 does not name: {string.Join(", ", titles.Where(title => !rows.Contains(title)))}.");
            Assert.True(at.SequenceEqual(at.Order()), $"{ticker}'s page draws its regions out of section 4's order: {string.Join(", ", titles)}.");

            drawn.Add(titles);
        }

        // Both directions: every row is a region some page draws.
        Assert.Equal(
            [.. rows.Order(StringComparer.Ordinal)],
            [.. drawn.SelectMany(titles => titles).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);

        // And the count the section states in words is its count of rows.
        var stated = Regex.Match(ReportText(document), @"up to ([\w-]+) regions");

        Assert.True(stated.Success, "Section 4 states no count of its regions.");
        Assert.Equal(rows.Count, Array.IndexOf(CountWords, stated.Groups[1].Value));
    }

    const string ReportSection = "4. The report, section by section, and where each part comes from";

    static readonly string[] CountWords =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen",
        "nineteen", "twenty", "twenty-one", "twenty-two", "twenty-three", "twenty-four", "twenty-five", "twenty-six",
        "twenty-seven",
    ];

    // Section 4's own text, from its heading to the next.
    static string ReportText(string document)
    {
        var heading = $"<h2>{ReportSection}</h2>";
        var start = document.IndexOf(heading, StringComparison.Ordinal);

        Assert.True(start >= 0, "The architecture carries no section 4.");

        var end = document.IndexOf("<h2", start + heading.Length, StringComparison.Ordinal);

        return document[start..(end < 0 ? document.Length : end)];
    }

    // Every screen opens on one bar: the brand, the screens read most with the Loop's badge, the Research and Records menus each
    // opening its links beneath its name with the lane's switch at the foot of Research, then the index menu, the search, the
    // light standing for the machine's warnings and the palette's toggle; on a narrower screen the links and the toggle drop into
    // a panel beneath a button reading Menu alone, the index menu, the search and the light staying in the bar. No tab and no
    // lane's word on the button. The account page's old address opens paper trading. The screen's title and date line stand
    // beneath the bar.
    // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    [Fact]
    public async Task TheBarHoldsTheScreensTheIndexMenuTheSearchAndTheLight()
    {
        using var store = new TemporaryStore().Migrated();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var shell = await client.GetStringAsync("/");

        // Home, the four screens read most in the bar, the AI stock picker's own menu, then the menus with their links, in that
        // order.
        Assert.Contains(
            $"<nav class=\"m-nav\" aria-label=\"Screens\"><a href=\"#/\" data-view=\"home\">Home</a><div class=\"m-group\" data-group=\"latest\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Latest ideas</button><div class=\"m-drop\"><a href=\"{SinglePageApp.TonightRoute}\" data-view=\"tonight\">Plans</a><a href=\"{SinglePageApp.ReachedRoute}\" data-view=\"reached\">Reached today</a></div></div><a href=\"{SinglePageApp.UniverseRoute}\" data-view=\"universe\">Universe</a><div class=\"m-group\" data-group=\"paper\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Paper trading</button><div class=\"m-drop\"><a href=\"{SinglePageApp.PaperOrdersRoute}\" data-view=\"paper-orders\">Orders</a><a href=\"{SinglePageApp.PaperChangedRoute}\" data-view=\"paper-changed\">What changed since yesterday</a><a href=\"{SinglePageApp.PaperAccountsRoute}\" data-view=\"paper-accounts\">Accounts</a><a href=\"{SinglePageApp.RunningRoute}\" data-view=\"paper-running\">Everything running</a><a href=\"{SinglePageApp.PaperClosedRoute}\" data-view=\"paper-closed\">Closed trades</a><a href=\"{SinglePageApp.PaperRuleRoute}pullback\" data-view=\"paper-rule\">Rules</a><a href=\"{SinglePageApp.WorthRoute}\" data-view=\"paper-worth\">Is each strategy worth running?</a><a href=\"{SinglePageApp.PaperMineRoute}\" data-view=\"paper-mine\">Your trades</a><a href=\"{SinglePageApp.PaperSizeRoute}\" data-view=\"paper-size\">Account size and risk</a><a href=\"{SinglePageApp.OlderRoute}\" data-view=\"paper-older\">Older versions</a></div></div><div class=\"m-group\" data-group=\"picker\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">AI stock picker</button><div class=\"m-drop\"><a href=\"{SinglePageApp.PickerTabRoute}\" data-view=\"picker\">Latest picks</a><a href=\"{SinglePageApp.PickerTradesRoute}\" data-view=\"picker-trades\">Its trades</a><a href=\"{SinglePageApp.PickerChangedRoute}\" data-view=\"picker-changed\">What changed since yesterday</a><a href=\"{SinglePageApp.PickerNightsRoute}\" data-view=\"picker-nights\">Night by night</a><a href=\"{SinglePageApp.PickerLearnsRoute}\" data-view=\"picker-learns\">What it learns</a></div></div><div class=\"m-group\" data-group=\"loop\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Improvement loop</button><div class=\"m-drop\"><a href=\"{SinglePageApp.LoopRoute}\" data-view=\"loop\">This month<span class=\"m-badge\" id=\"loop-badge\" data-put=\"0\" hidden></span></a><a href=\"{SinglePageApp.LoopRoute}?strategy=pullback\" data-view=\"loop-strategy\">By strategy</a><a href=\"{SinglePageApp.LoopRoute}?part=research\" data-view=\"loop-research\">The researcher's week</a><a href=\"{SinglePageApp.LoopRoute}?part=ideas\" data-view=\"loop-ideas\">Your ideas</a><a href=\"{SinglePageApp.LoopRoute}?part=notebook\" data-view=\"loop-notebook\">Every idea tested</a><a href=\"{SinglePageApp.LoopRoute}?part=long\" data-view=\"loop-long\">The long history</a><a href=\"{SinglePageApp.CaseRoute}\" data-view=\"case\">The case for promotion</a><a href=\"{SinglePageApp.ReviewRoute}\" data-view=\"review\">{SinglePageApp.ReviewName}</a><a href=\"{SinglePageApp.LoopRoute}?part=decisions\" data-view=\"loop-decisions\">Your decisions</a><a href=\"{SinglePageApp.LoopRoute}?part=alarm\" data-view=\"loop-alarm\">The safety alarm</a></div></div>"
                + $"<div class=\"m-group\" data-group=\"research\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Research</button><div class=\"m-drop\"><a href=\"{SinglePageApp.ResearchedRoute}\" data-view=\"researched\">Researched</a><a href=\"{SinglePageApp.QueueRoute}\" data-view=\"queue\">Queue</a><a href=\"{SinglePageApp.WatchRoute}\" data-view=\"watch\">Watch list</a><div class=\"lane\" id=\"lane\"",
            shell,
            StringComparison.Ordinal);
        Assert.Contains(
            $"<div class=\"m-group\" data-group=\"records\"><button type=\"button\" class=\"m-group-btn\" aria-expanded=\"false\">Records</button><div class=\"m-drop\"><a href=\"{SinglePageApp.RunRoute}\" data-view=\"run\">Run</a><a href=\"{SinglePageApp.LedgerRoute}\" data-view=\"ledger\">Ledger</a><a href=\"{SinglePageApp.HistoryRoute}\" data-view=\"history\">History</a><a href=\"{SinglePageApp.WinnersRoute}\" data-view=\"winners\">The month's winners</a></div></div></nav>",
            shell,
            StringComparison.Ordinal);

        // Then the toggle in the panel with the links, and in the bar the index menu, the search, the light saying it is checking
        // until the surface has answered, and a button reading Menu alone; the title beneath the bar. No tab, and no lane's word
        // on the button.
        Assert.Contains("</nav><button type=\"button\" class=\"theme\" id=\"theme\">Dark palette</button></div><div class=\"m-index\" id=\"index-slot\"><span class=\"m-index-now\" id=\"index-now\" aria-hidden=\"true\">S&amp;P 500</span><select id=\"index-menu\" aria-label=\"Index\">", shell, StringComparison.Ordinal);
        Assert.Contains("</select></div><div class=\"m-search\" id=\"search\" role=\"search\"><input id=\"find\" type=\"search\" role=\"combobox\"", shell, StringComparison.Ordinal);
        Assert.Contains($"<p id=\"found-none\" role=\"status\" hidden></p></div></div><a class=\"m-light\" id=\"status-light\" href=\"{SinglePageApp.RunRoute}\" data-needs=\"\"><i class=\"m-dot\" aria-hidden=\"true\"></i><span id=\"light-words\">Checking</span></a><button type=\"button\" class=\"m-menu\" id=\"menu-button\" aria-expanded=\"false\" aria-controls=\"menu\">Menu</button></div><div class=\"m-newer\" id=\"newer\" role=\"status\" data-build=\"{SinglePageApp.Build}\" hidden>A newer version is running: <button type=\"button\" id=\"newer-reload\">reload</button></div></header>", shell, StringComparison.Ordinal);
        Assert.Contains("</header>\n<div class=\"wrap page-head\" id=\"identity\"></div>", shell.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("m-tabs", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("lane-word", shell, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(shell, "data-view=\"paper-accounts\""));
        Assert.DoesNotContain("data-view=\"account\"", shell, StringComparison.Ordinal);
        Assert.Contains($"path === '{SinglePageApp.PaperRoute}' || path === '{SinglePageApp.AccountRoute}'", shell, StringComparison.Ordinal);

        // As each screen is drawn the shell sets the index menu to the index it reads and asks for the light again, marks the
        // menu holding the screen drawn, opens a menu on its name and closes it on a press elsewhere or a screen.
        var settled = shell[shell.IndexOf("function settle(", StringComparison.Ordinal)..];

        Assert.Contains("placeIndex();", settled, StringComparison.Ordinal);
        Assert.Contains("readLight();", settled, StringComparison.Ordinal);
        Assert.Contains("group.classList.toggle('current', group.querySelector('a[aria-current=\"page\"]') !== null);", shell, StringComparison.Ordinal);
        Assert.Contains("identity.innerHTML = head ? head.innerHTML : '';", shell, StringComparison.Ordinal);
        Assert.Contains("function closeMenu() { menuButton.setAttribute('aria-expanded', 'false'); menuPanel.classList.remove('open'); closeGroups(null); }", shell, StringComparison.Ordinal);
        Assert.Contains("const named = event.target.closest('.m-group-btn');", shell, StringComparison.Ordinal);

        // One bar at every width; the links inline on a wide screen and in the panel beneath the button below that, the
        // index menu, the search and the light staying in the bar; the screen drawn a pill.
        Assert.Contains(".mast .wrap{position:relative;display:flex;flex-wrap:wrap;", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".m-panel{display:contents}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains("@media (max-width:1399px){\n .m-menu{display:inline-flex}\n .m-panel{display:none;position:absolute;", Stylesheet.Css, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\.m-(index|search|light)\{[^}]*display:none", Stylesheet.Css);
        Assert.Contains(" .m-panel.open{display:flex}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".m-nav>a[aria-current='page'],.m-group.current .m-group-btn{background:var(--hair);", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(".m-group.open .m-drop{display:flex}", Stylesheet.Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".mast .wrap{grid-template-columns", Stylesheet.Css, StringComparison.Ordinal);

        // The brand stands in the bar at every width, no rule hiding it; on a phone the bar holds two rows, the brand with the
        // light and the Menu button and then the index menu and the search, whose results stand across the whole width, and a page
        // opened partway down leaves both rows' height above the heading it opens at.
        Assert.Contains("<header class=\"mast\" id=\"mast\"><div class=\"wrap\"><a class=\"m-brand\" href=\"#/\">", shell, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\.m-brand\{[^}]*display:none", Stylesheet.Css);
        Assert.Contains(
            "@media (max-width:560px){\n html{scroll-padding-top:calc(112px + env(safe-area-inset-top,0px))}\n .mast .wrap{display:grid;grid-template-columns:auto minmax(0,1fr) auto}\n .m-brand{grid-area:1 / 1}\n .m-light{grid-area:1 / 2;justify-self:end}\n .m-menu{grid-area:1 / 3}\n .m-index{grid-area:2 / 1;margin-left:0}\n .m-search{grid-area:2 / 2 / auto / span 2;position:static;max-width:none}\n .m-found{left:var(--gutter);right:var(--gutter);top:100%;width:auto}\n}",
            Stylesheet.Css,
            StringComparison.Ordinal);
    }

    // Each index named with the size of company it holds, in each page's heading and in each choice of the bar's index menu, which
    // draws nothing on the page itself and takes from it the index it reads, where another index opens and each index's members.
    // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
    [Fact]
    public async Task EachHeadingAndEachChoiceOfTheIndexMenuNameTheIndexsSizeOfCompany()
    {
        Assert.Equal(["S&P 500 large cap", "S&P 400 mid cap", "S&P 600 small cap"], Universes.Offered.Select(choice => choice.Titled));
        Assert.Equal(
            [("500", "S&P 500", "S&P 500 · large cap"), ("400", "S&P 400", "S&P 400 · mid cap"), ("600", "S&P 600", "S&P 600 · small cap")],
            Regex.Matches(WebUtility.HtmlDecode(SinglePageApp.IndexMenu), "<option value=\"([^\"]+)\" data-name=\"([^\"]+)\" data-titled=\"([^\"]+)\">\\3</option>")
                .Select(match => (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value)));

        Assert.Equal(
            "<span class=\"page-index\" data-page-index=\"400\" data-index-route=\"#/paper\" data-members=\"500:503 400:400 600:602\" hidden></span>",
            Cards.Universe(Universes.Mid, new Dictionary<string, int> { ["GSPC"] = 503, ["MID"] = 400, ["SML"] = 602 }, SinglePageApp.PaperRoute));

        using var store = await FixtureExpectations.WithListings();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var paper = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=600"));

        Assert.Contains("data-title=\"Paper trading: S&P 600 small cap\"", paper, StringComparison.Ordinal);
        Assert.Contains("<span class=\"page-index\" data-page-index=\"600\"", paper, StringComparison.Ordinal);
    }

    // 19.2: the Loop's badge counts the proposals each index's newest run puts to the operator that hold no word yet, one a
    // family at most, worked by hand over a constructed store on both sides of one, and the shell's script shows it at one
    // or more and hides it at none, read off the script since the suite has no browser to run it in.
    [Fact]
    public async Task TheLoopsBadgeCountsTheProposalsPutWithNoWordOnBothSidesOfOne()
    {
        using var store = new TemporaryStore().Migrated();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Put() => await client.GetStringAsync(SinglePageApp.LoopPutRoute);

        // No run: none put.
        Assert.Equal("0", await Put());

        // The S&P 600's October run puts its breakout's first passing proposal of two, and its drift's, which failed, none.
        Run(store, SmallOctober, "SML", "2026-10");
        Proposed(store, SmallOctober, "SML", "breakout", "the autopsy's exit, ranked 1", true, Exit(7));
        Proposed(store, SmallOctober, "SML", "breakout", "the autopsy's exit, ranked 2", true, Exit(8));
        Proposed(store, SmallOctober, "SML", "drift", "the autopsy's exit, ranked 1", false, Exit(7));

        Assert.Equal("1", await Put());

        // The S&P 500's October run puts its pullback's as well: two.
        Run(store, LargeOctober, "GSPC", "2026-10");
        Proposed(store, LargeOctober, "GSPC", "pullback", "winners against losers, ranked 1", true, Condition("rsi", 60));

        Assert.Equal("2", await Put());

        // A word on the S&P 600's breakout leaves one, and a word on the S&P 500's pullback none; a word on the breakout's
        // second proposal, which is not the one put, would have left the count as it was.
        Decided(store, SmallOctober, "SML", "breakout", "the autopsy's exit, ranked 1", LoopDecisions.Approved);

        Assert.Equal("1", await Put());

        Decided(store, LargeOctober, "GSPC", "pullback", "winners against losers, ranked 1", LoopDecisions.Declined, "too young");

        Assert.Equal("0", await Put());

        // The business-first family's passing grid proposal, which the loop proposes for no more, is put to no one; the
        // Fundamentals family's is put as every family's is: one.
        Proposed(store, LargeOctober, "GSPC", "fundamentals", "the grid", true, LoopChange.OfSetting([0, 0, 2], "growth 0|margins either|cash 1.2", 0).Json);

        Assert.Equal("0", await Put());

        Proposed(store, LargeOctober, "GSPC", EquityBrief.Core.Families.ImprovingRule.Name, "the grid", true, new LoopChange(null, EquityBrief.Core.Families.ImprovingGrid.Settings[1].Key, null, LoopChange.NoHooks).Json);

        Assert.Equal("1", await Put());

        var shell = await client.GetStringAsync("/");

        Assert.Contains($"const answer = await fetch('{SinglePageApp.LoopPutRoute}');", shell, StringComparison.Ordinal);
        Assert.Contains("badge.textContent = put > 0 ? String(put) : '';", shell, StringComparison.Ordinal);
        Assert.Contains("badge.hidden = !(put > 0);", shell, StringComparison.Ordinal);
    }

    // The first cell of each row of section 4's table, as a reader reads it.
    internal static List<string> ReportRegions(string document)
    {
        var table = Regex.Match(ReportText(document), "<table>.*?</table>", RegexOptions.Singleline);

        Assert.True(table.Success, "Section 4 carries no table.");

        return
        [
            .. Regex.Matches(table.Value, "<tr><td>(.*?)</td>", RegexOptions.Singleline)
                .Select(match => WebUtility.HtmlDecode(Regex.Replace(match.Groups[1].Value, "<[^>]+>", string.Empty)).Trim()),
        ];
    }

    // The titles the contents at the head of a name's page names, in its order.
    static string[] ContentsTitles(string page)
    {
        var contents = Regex.Match(page, "<nav class=\"contents\"[^>]*>.*?</nav>", RegexOptions.Singleline);

        Assert.True(contents.Success, "The name page draws no contents.");

        return
        [
            .. Regex.Matches(contents.Value, "<li(?: data-dated=\"\\d{4}-\\d{2}-\\d{2}\")?><a href=\"#[^\"]+\"><span class=\"c-n\">\\d+</span>([^<]*)</a></li>")
                .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)),
        ];
    }

    [Fact]
    public async Task EveryScreenIsLaidOutInCardsAndEveryKeyClosesOnWhatToTakeFromTheFigure()
    {
        using var store = await FixtureExpectations.WithListings();

        // A Saturday, when no regular session stands and the name page draws the last stored close with no quote to ask
        // for, so the masthead reads the same whatever day the suite runs; the masthead in the session is held by the
        // quote's own tests.
        using var host = new PassHost(store.Root) { Clock = FixedClock.At(DateTimeOffset.Parse("2026-10-10T16:00:00Z", CultureInfo.InvariantCulture), SessionZones.UnitedStates) };
        using var client = host.CreateClient();

        var night = NightIn(store);
        var name = FiredNamesOn(store, night)[0];

        var tonight = await client.GetStringAsync("/screens/tonight");
        var universe = await client.GetStringAsync("/screens/universe");
        var run = await client.GetStringAsync("/screens/run");
        var page = await client.GetStringAsync($"/screens/name/{name}");

        // Each screen opens with the line the masthead carries, naming what it is and the index it reads.
        Assert.Contains("<div class=\"screen-mast\" data-title=\"Plans: S&amp;P 500 large cap\">", tonight, StringComparison.Ordinal);
        Assert.Contains("<div class=\"screen-mast\" data-title=\"Universe: S&amp;P 500 large cap\">", universe, StringComparison.Ordinal);
        Assert.Contains("<div class=\"screen-mast\" data-title=\"Run: S&amp;P 500 large cap\">", run, StringComparison.Ordinal);
        Assert.Contains($"<div class=\"screen-mast\" data-title=\"{name}\"><span class=\"m-tk\">{name}</span>", page, StringComparison.Ordinal);
        Assert.Contains("the last stored price", page, StringComparison.Ordinal);

        var screens = new[]
        {
            (tonight, new[] { "night", "watch", "list", "selected" }),
            (universe, new[] { "sectors", "index" }),
            (run, new[] { "night", "operational", "totals", "records", "shadow", "stale", "harness" }),
            (page, new[] { "how-to-read", "chart", "how-it-got-here", "levels", "plan", "rules", "sources" }),
        };

        var keys = 0;

        foreach (var (screen, regions) in screens)
        {
            foreach (var region in regions)
            {
                Assert.Matches($"<section class=\"card\"[^>]* data-card=\"{region}\">", screen);
            }

            // Every key says how to read a figure and closes on what to take from it.
            foreach (Match key in Regex.Matches(screen, "<div class=\"key\">(.*?)</div>", RegexOptions.Singleline))
            {
                keys++;
                Assert.Contains("<p class=\"take\"><b>What to take from it.</b> ", key.Groups[1].Value, StringComparison.Ordinal);
            }
        }

        Assert.True(keys >= 11, $"The four screens carry {keys} keys, expected at least 11.");

        // The name page opens with what it is for, its three refusals and its ten words.
        Assert.Contains("<section class=\"intro\" aria-label=\"About this page\"><p class=\"intro-p\">This page finds the prices ", page, StringComparison.Ordinal);
        Assert.Contains("<li>It does not predict where the price will go.</li>", page, StringComparison.Ordinal);
        Assert.Contains($"<li>It {SinglePageApp.RankRefusal}.</li>", page, StringComparison.Ordinal);

        // The refusal to rank is one sentence held once in code, and sections 15.9 and 15.14 state it in the
        // same words, so the page and the two sections cannot come to say different things. Each section is
        // read between its own heading and the next, so the sentence standing elsewhere in the document
        // does not stand for either of them.
        // see: A page ranks no company as an investment, and the one reading of a company that orders a list is the direction of its reported quarters
        var document = WebUtility.HtmlDecode(File.ReadAllText(Repository.Architecture));

        string Section(string heading, string next)
        {
            var from = document.IndexOf($"<h3>{heading}</h3>", StringComparison.Ordinal);
            var to = document.IndexOf($"<h3>{next}</h3>", StringComparison.Ordinal);

            Assert.True(from >= 0 && to > from, $"section {heading} is not found before {next}");

            return document[from..to];
        }

        Assert.Contains("its three refusals, being that it does not predict where the price will go, that it " + SinglePageApp.RankRefusal + ", and that it does not say how much to buy", Section("15.9 Name", "15.10 Run"), StringComparison.Ordinal);
        Assert.Contains("<li>A screen " + SinglePageApp.RankRefusal + " (see:", Section("15.14 What no screen does", "15.15 Queue"), StringComparison.Ordinal);
        Assert.DoesNotContain("does not rank the name against any other", document, StringComparison.Ordinal);

        // And the page states the refusal in no other words: every sentence on it saying what the page does
        // not rank is the held one. The swing readings' key, which this page does not draw, is read on the
        // pages that draw it.
        var read = WebUtility.HtmlDecode(page);

        Assert.Equal(
            Regex.Matches(read, "as an investment").Count,
            Regex.Matches(read, Regex.Escape(SinglePageApp.RankRefusal)).Count);
        Assert.Contains("<li>It does not say how much to buy: the sizing near the end only divides the amount you choose to risk.</li>", page, StringComparison.Ordinal);

        var glossary = Regex.Match(page, "<details class=\"gloss\"><summary>Glossary of terms</summary>(.*?)</details>", RegexOptions.Singleline);

        Assert.True(glossary.Success);
        Assert.Equal(10, Regex.Matches(glossary.Groups[1].Value, "<dt>").Count);

        // The refusal about sizing holds because the page states no account and no share count.
        // see: The sizing arithmetic states the risk a share carries and holds no account of the reader's
        Assert.DoesNotContain("your setting", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" shares</dd>", page, StringComparison.Ordinal);

        // Tonight's reasons in six columns in their set order, each head one word with the
        // reason's full name on it.
        var head = Regex.Match(tonight, "<table class=\"list-table\"[^>]*><thead>(.*?)</thead>", RegexOptions.Singleline).Groups[1].Value;
        var columns = Regex.Matches(head, "<th class=\"rz tipped\" tabindex=\"0\" data-heading=\"([^\"]+)\"><span class=\"th-t\">([^<]+)</span>").ToArray();

        Assert.Equal(ShortlistSeries.Reasons, columns.Select(column => column.Groups[1].Value).ToArray());
        Assert.Equal(["entry", "crossed", "breakout", "trend", "volume", "earnings"], columns.Select(column => column.Groups[2].Value).ToArray());
    }

    [Fact]
    public void TheShellRemembersThePaletteDefaultsToTheMachinesAndResolvesAnUnknownRouteToTonightWithALine()
    {
        var shell = new SinglePageApp().Shell("EquityBrief");

        // The stylesheet whole, the colour rules at its head, and both palettes designed.
        Assert.StartsWith("/* COLOUR RULES.", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(Stylesheet.Css, shell, StringComparison.Ordinal);
        Assert.Contains("@media (prefers-color-scheme: dark)", Stylesheet.Css, StringComparison.Ordinal);
        Assert.Contains(":root[data-eb-theme='dark']", Stylesheet.Css, StringComparison.Ordinal);

        // The palette is a stamp on the root element, remembered between visits, with the
        // machine's own preference as the default.
        Assert.Contains("localStorage.getItem('eb-theme')", shell, StringComparison.Ordinal);
        Assert.Contains("localStorage.setItem('eb-theme', next)", shell, StringComparison.Ordinal);
        Assert.Contains("document.documentElement.setAttribute('data-eb-theme', next)", shell, StringComparison.Ordinal);
        Assert.Contains("matchMedia('(prefers-color-scheme: dark)')", shell, StringComparison.Ordinal);

        // An unknown route draws tonight with a line naming what was asked for.
        Assert.Contains("const tonight = await fetch('/screens/tonight');", shell, StringComparison.Ordinal);
        Assert.Contains("line.textContent = 'Nothing is drawn at ' + hash + ', so these are the latest plans.';", shell, StringComparison.Ordinal);

        // Back and forward return to where the reader was, and a new place starts at its top.
        Assert.Contains("if (!fresh && scrolls[hash] != null) { scrollTo(0, scrolls[hash]); }", shell, StringComparison.Ordinal);

        // The exported report carries the same stylesheet, so it reads as the page it came from.
        Assert.Contains(Stylesheet.Css, new ReportExporter().Document("TEST", new DateOnly(2026, 9, 18), "<section class=\"name\"></section>"), StringComparison.Ordinal);
    }
}
