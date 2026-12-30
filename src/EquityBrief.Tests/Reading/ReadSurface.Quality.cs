using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Quality;

namespace EquityBrief.Tests.Reading;

// read-surface, 22.9: Quality at a fair price's card on Tonight, read back off the rendered page over a constructed store:
// its tile among the setups, its card after the sector heavyweights' with its sentence, its three tiles, a row a holding with
// its score, its price against its own past, its change since bought and tonight's line, what the last reshuffle chose, the
// next in line and its rule in words; a night its part failed saying so and nothing else; and a night before its first
// saying it has read none.
// see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session
// see: A quality holding's edge is its return less an equal-weighted hold of its index's members over the same sessions, after its round trip
public partial class ReadSurface
{
    // The rows 22.9 adds that this check reaches: the card on Tonight.
    internal static string[] QualityPageRows =>
    [
        CheckReach.Key("15.7 Tonight", "Quality at a fair price's card"),
    ];

    // The family's two nights on the universes' store's S&P 400. On 2026-10-01, the month's first session, it reshuffled:
    // M1 first at 8 of 9 and cheaper than in 9 of its last 12 quarters, M2 second at 7 of 9 and at its median, both chosen,
    // M3 under the floor at 6 of 9. On 2026-10-02 both were bought at that day's open, M1 2.5% over its close and M2 at it;
    // M1 still qualifies with its growth at 1.12, M2 fell to 6 of 9 with its growth at 0.94, and M3 rose to 9 of 9 and
    // cheaper than in 3 of its quarters, qualifying unheld with its growth at 1.15.
    static void QualityNightsOn(TemporaryStore store, string? fault = null, string rule = QualityFamily.ProvisionalRule, QualitySettings? setting = null)
    {
        var settings = QualityFamily.Settings(setting ?? QualityRule.Starting, rule).Replace("'", "''", StringComparison.Ordinal);
        var named = rule.Replace("'", "''", StringComparison.Ordinal);

        store.Execute(
            "INSERT INTO quality_night (rule, index_code, session_date, members, scored, qualified, held, reshuffle, settings, fault) VALUES " +
            $"('{named}', 'MID', '2026-10-01', 3, 3, 2, 2, 1, '{settings}', NULL), " +
            $"('{named}', 'MID', '{IndexNight}', 3, 3, 2, 2, 0, '{settings}', {(fault is null ? "NULL" : $"'{fault}'")});");
        store.Execute(
            "INSERT INTO quality_result (rule, index_code, session_date, ticker, passed, place, passed_checks, applied, value_place, reason, carried) VALUES " +
            $"('{named}', 'MID', '2026-10-01', 'M1', 1, 1, 8, 9, 0.75, NULL, 1.0), " +
            $"('{named}', 'MID', '2026-10-01', 'M2', 1, 2, 7, 9, 0.5, NULL, 1.0), " +
            $"('{named}', 'MID', '2026-10-01', 'M3', 0, NULL, 6, 9, 0.25, '{QualityRule.UnderTheFloor}', 1.0), " +
            $"('{named}', 'MID', '{IndexNight}', 'M3', 1, 1, 9, 9, 0.25, NULL, 1.15), " +
            $"('{named}', 'MID', '{IndexNight}', 'M1', 1, 2, 8, 9, 0.75, NULL, 1.12), " +
            $"('{named}', 'MID', '{IndexNight}', 'M2', 0, NULL, 6, 9, 0.5, '{QualityRule.UnderTheFloor}', 0.94);");
        store.Execute(
            "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge) VALUES " +
            $"('{named}', 'MID', 'M1', '2026-10-01', '48', '{IndexNight}', '49.2', 0.025, 0.0, 3, 1.12, '{IndexNight}', NULL, NULL, 'open', NULL, NULL, NULL, NULL), " +
            $"('{named}', 'MID', 'M2', '2026-10-01', '50', '{IndexNight}', '50', 0.0, 0.0, 3, 0.94, '{IndexNight}', NULL, NULL, 'open', NULL, NULL, NULL, NULL);");
    }

    [Fact]
    public async Task QualityAtAFairPricesCardReadsBackOffTonightAfterTheSectorHeavyweights()
    {
        using var store = UniversesStore();

        QualityNightsOn(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var section = Assert.Single(Blocks(page, "<section class=\"card setup-card\" id=\"setup-quality\".*?</section></div></section>"));

        // After the sector heavyweights' card and before the page's words, with the setups card counting its tile among
        // the store's five in words.
        Assert.Contains("data-card=\"heavyweights\"", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("id=\"setup-quality\"", StringComparison.Ordinal) > page.IndexOf("data-card=\"heavyweights\"", StringComparison.Ordinal));
        Assert.True(page.IndexOf("id=\"setup-quality\"", StringComparison.Ordinal) < page.IndexOf("id=\"words\"", StringComparison.Ordinal));
        Assert.Equal("The six setups", Regex.Match(page, "The [a-z0-9]+ setups").Value);
        Assert.Equal(6, SetupStates(page).Count);

        // Its tile: two holdings kept monthly, the next reshuffle on 2 November in 21 trading days, the 20 of October
        // after the 2nd and the 2nd of November.
        Assert.Contains("2 holdings. Next reshuffle in 21 trading days.", page, StringComparison.Ordinal);

        // From 24.48 its row names it, not yet tested, its panel drawing no head; then its sentence from tonight's figures.
        Assert.Contains(RowProvisional, Regex.Match(page, "<tr class=\"st-row[^\"]*\" data-setup=\"quality\".*?</tr>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
        Assert.DoesNotContain("fam-head", section, StringComparison.Ordinal);
        Assert.Contains("<p class=\"card-summary\" data-summary>It holds 2 stocks of 10, each with strong fundamentals and a price at or below its own usual. It reshuffles next in 21 trading days.</p>", section, StringComparison.Ordinal);

        // The three tiles. Since the reshuffle the holdings rose by the mean of 12% and -6%, 3.0%, and the index's three
        // stocks by the mean of 12%, -6% and 15%, 7.0%.
        var tiles = Assert.Single(Blocks(section, "<div class=\"hw-tiles quality-tiles\".*?</div></div>"));

        Assert.Contains("<span class=\"tile-label\">Holding</span><b>2 of 10</b>", tiles, StringComparison.Ordinal);
        Assert.Contains("<span class=\"tile-label\">Since the last reshuffle, 1 Oct</span><b><span class=\"gain\">+3.0%</span></b><span>the index's stocks <span class=\"gain\">+7.0%</span></span>", tiles, StringComparison.Ordinal);
        Assert.Contains("<span class=\"tile-label\">Next reshuffle</span><b>2 Nov</b><span>in 21 trading days</span>", tiles, StringComparison.Ordinal);

        // A row a holding in the order they were chosen. M1 since bought: 12% on its growth less its 2.5% gap at the open,
        // 9.5%; M2 -6% with no gap.
        var m1 = Assert.Single(Blocks(section, "<tr data-ticker=\"M1\".*?</tr>"));
        var m2 = Assert.Single(Blocks(section, "<tr data-ticker=\"M2\".*?</tr>"));

        Assert.Equal(["M1", "M2"], Regex.Matches(section, "<tr data-ticker=\"([^\"]+)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("Mid One", m1, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num quality-score\">8 of 9</td>", m1, StringComparison.Ordinal);
        Assert.Contains("<td class=\"quality-place\">cheaper than in 9 of 12 quarters</td>", m1, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num quality-since\"><span class=\"gain\">+9.5%</span> in price</td>", m1, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"quality-tonight\"><span class=\"quality-bought\">Bought at 49.20 on 2 Oct. {MarkRenderer.BookExitSaid(EquityBrief.Core.Families.QualityRule.Name)} Otherwise it is kept while it qualifies, checked at each monthly reshuffle, next on 2 Nov.</span> Still qualifies.</td>", m1, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num quality-score\">6 of 9</td>", m2, StringComparison.Ordinal);
        Assert.Contains("<td class=\"quality-place\">cheaper than in 6 of 12 quarters</td>", m2, StringComparison.Ordinal);
        Assert.Contains("<td class=\"r num quality-since\"><span class=\"loss\">-6.0%</span> in price</td>", m2, StringComparison.Ordinal);
        Assert.Contains($"<td class=\"quality-tonight\"><span class=\"quality-bought\">Bought at 50.00 on 2 Oct. {MarkRenderer.BookExitSaid(EquityBrief.Core.Families.QualityRule.Name)} Otherwise it is kept while it qualifies, checked at each monthly reshuffle, next on 2 Nov.</span> Score fell to 6 of 9; sold at the next reshuffle unless it recovers.</td>", m2, StringComparison.Ordinal);

        // What the last reshuffle chose, and M3 next in line at 9 of 9.
        Assert.Contains("The last reshuffle, on 1 Oct 2026, chose M1, M2.", section, StringComparison.Ordinal);
        Assert.Contains("<summary>Next in line (1)</summary>", section, StringComparison.Ordinal);
        Assert.Contains("M3</a> <span data-as-filed>Mid Three</span>: a score of 9 of 9, cheaper than in 3 of its own last 12 quarters.", section, StringComparison.Ordinal);

        // Its rule in words a click away, from the settings it runs on.
        Assert.Contains("<summary>The full rule, and how it will be tested</summary>", section, StringComparison.Ordinal);
        Assert.Contains(char.ToUpperInvariant(QualityRule.Starting.Words[0]) + QualityRule.Starting.Words[1..] + ".", section, StringComparison.Ordinal);
        Assert.DoesNotContain("quality-sold", section, StringComparison.Ordinal);
    }

    // From the 22.9 correction of 2026-11-01 the stock page and the chart page name Quality at a fair price where it holds a
    // stock or chose it to buy, as they name the heavyweights and the Fundamentals family: M1 and M2 bought on 2 Oct, M3
    // chosen tonight for tomorrow's open, and a stock it holds nothing of saying nothing. Found gathering the phase 18
    // sign-off, where 29 of the 30 live holdings' pages read only that the stock was not on tonight's list.
    [Fact]
    public async Task TheStockAndChartPagesNameQualityAtAFairPriceWhereItHoldsOrChoseAStock()
    {
        using var store = UniversesStore();

        QualityNightsOn(store);
        store.Execute(
            "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge) VALUES " +
            $"('{QualityFamily.ProvisionalRule}', 'MID', 'M3', '{IndexNight}', '30', NULL, NULL, NULL, NULL, 3, 1.0, '{IndexNight}', NULL, NULL, 'open', NULL, NULL, NULL, NULL);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Name(string ticker) => WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/name/{ticker}/{IndexNight}"));
        async Task<IReadOnlyList<string>> Chips(string ticker) => BriefOfPage(WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/chart/{ticker}"))).Chips;

        Assert.Contains("<p class=\"listed-under quality-held\">Held by Quality at a fair price since 2026-10-02, while it qualifies at each month's reshuffle.</p>", await Name("M1"), StringComparison.Ordinal);
        Assert.Contains("<p class=\"listed-under quality-held\">Held by Quality at a fair price since 2026-10-02, while it qualifies at each month's reshuffle.</p>", await Name("M2"), StringComparison.Ordinal);
        Assert.Contains("<p class=\"listed-under quality-held\">Quality at a fair price chose it on 2026-10-02 and buys it at the next open.</p>", await Name("M3"), StringComparison.Ordinal);
        Assert.DoesNotContain("quality-held", await Name("S1"), StringComparison.Ordinal);

        // The chart page's chip, last as its card is on Tonight.
        Assert.Equal($"quality|held|{QualityRule.Label}: in its holdings", (await Chips("M1"))[^1]);
        Assert.Equal($"quality|bought|{QualityRule.Label}: bought at the next trading day's open", (await Chips("M3"))[^1]);
    }

    // The 22.57 correction of 2026-11-11: Home's line of the monthly books' buys was held only by a test handing the line its
    // buys, and the review of phase 22's sign-off emptied the hand-off from the books to Home with nothing going red. Home is
    // read here off the read surface over the night Quality at a fair price chose M3 to buy at the next open, and names it
    // apart from the new picks.
    // see: On a night the monthly books reshuffle Home names their buys apart from the new picks and says they come from the reshuffle
    [Fact]
    public async Task HomeOverANightTheBooksBuyIsHandedTheBooksBuysAndNamesThemApartFromTheNewPicks()
    {
        using var store = UniversesStore();

        QualityNightsOn(store);
        store.Execute(
            "INSERT INTO quality_holding (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge) VALUES " +
            $"('{QualityFamily.ProvisionalRule}', 'MID', 'M3', '{IndexNight}', '30', NULL, NULL, NULL, NULL, 3, 1.0, '{IndexNight}', NULL, NULL, 'open', NULL, NULL, NULL, NULL);");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400"));
        var line = Assert.Single(Blocks(home, "<p class=\"home-more home-reshuffle\".*?</p>"));

        Assert.Contains("M3 (Quality at a fair price)", line, StringComparison.Ordinal);
        Assert.Contains("not from tonight's new picks.", line, StringComparison.Ordinal);
        Assert.DoesNotContain("M1", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task QualityAtAFairPricesCardSaysItsPartFailedAndBeforeItsFirstNightThatItHasReadNone()
    {
        using var failed = UniversesStore();

        QualityNightsOn(failed, "the store was busy");

        using var host = new Host(failed.Root);
        using var client = host.CreateClient();

        var page = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));
        var section = Assert.Single(Blocks(page, "<section class=\"card setup-card\" id=\"setup-quality\".*?</section></div></section>"));

        // Its sentence says the night was not computed, its tile says so, and nothing else is drawn.
        Assert.Contains("Its part of the night was not computed, so nothing was bought or sold tonight.", section, StringComparison.Ordinal);
        Assert.Contains("Not computed tonight.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("quality-table", section, StringComparison.Ordinal);
        Assert.DoesNotContain("quality-tiles", section, StringComparison.Ordinal);

        // A store whose step read no night yet draws the card saying its first holdings come on its first night.
        using var empty = UniversesStore();
        using var emptyHost = new Host(empty.Root);
        using var emptyClient = emptyHost.CreateClient();

        var before = WebUtility.HtmlDecode(await emptyClient.GetStringAsync($"/screens/tonight/{IndexNight}?universe=400"));

        Assert.Contains("It has read no night yet: its first holdings are chosen on the first night it runs.", before, StringComparison.Ordinal);
    }
}
