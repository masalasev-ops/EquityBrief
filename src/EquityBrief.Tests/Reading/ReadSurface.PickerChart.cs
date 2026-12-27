using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface: every line of the AI stock picker's charts starts on one day, the first by which all of the accounts drawn were running, so
// no account is read over other days than the one beside it; and the chart says which day that is where it is not the account's own first.
// see: Every line of the AI stock picker's charts starts on the first day all of its accounts were running
public partial class ReadSurface
{
    static (string Name, string[] Points)[] ChartLines(string html) =>
        [.. Regex.Matches(html, "<polyline class=\"judge-line judge-line-[0-9]\" points=\"(?<points>[^\"]+)\"><title>(?<name>[^<]+)</title>").Select(line => (WebUtility.HtmlDecode(line.Groups["name"].Value), line.Groups["points"].Value.Split(' ')))];

    // By hand, over 2 to 5 November with the second account opened on the 4th: the first grew from 121 to 133.10 since then, 10%, and not
    // the 33.1% since its own first day; the second fell from 100 to 95; the third grew from 200 to 210. The shaded band is read from its
    // own middle of the 4th, so it runs from 5% either side of it to between nothing and 20%.
    [Fact]
    public void EveryLineOfAPickersChartIsReadFromTheOneDayAllItsAccountsHadBegun()
    {
        DateOnly[] days = [new(2026, 11, 2), new(2026, 11, 3), new(2026, 11, 4), new(2026, 11, 5)];

        (DateOnly, decimal)[] From(int first, params decimal[] values) => [.. values.Select((value, at) => (days[first + at], value))];

        JudgeLineView[] accounts = [new("The first", From(0, 100m, 110m, 121m, 133.1m)), new("The second", From(2, 100m, 95m)), new("None", []), new("The third", From(0, 200m, 210m, 200m, 210m))];
        JudgeBand[] band = [new(days[0], 72m, 80m, 88m), new(days[2], 95m, 100m, 105m), new(days[3], 100m, 110m, 120m)];

        Assert.Equal(days[2], SinglePageApp.ChartFrom(accounts));

        var chart = SinglePageApp.JudgeChart(accounts, band, "chart");

        Assert.Equal(
            ["The first: +10.0%", "The second: -5.0%", "The third: +5.0%"],
            Regex.Matches(chart, "<li class=\"judge-key-[0-9]\">(?<line>[^<]+)</li>").Select(match => match.Groups["line"].Value));
        Assert.Equal(["The first", "The second", "The third"], ChartLines(chart).Select(line => line.Name));
        Assert.All(ChartLines(chart), line => Assert.Equal(["0", "720"], line.Points.Select(point => point.Split(',')[0])));

        // The chart runs from the second's 5% fall to the band's 20%: 240 high, so nothing stands at 192, 5% at 144 and 20% at 0.
        Assert.Contains("<polygon class=\"judge-band\" points=\"0,144 720,0 720,192 0,240\"/>", chart, StringComparison.Ordinal);

        // Accounts that began together start where they began.
        Assert.Equal(days[0], SinglePageApp.ChartFrom([accounts[0], accounts[2], accounts[3]]));
        Assert.Equal("The first: +33.1%", Regex.Match(SinglePageApp.JudgeChart([accounts[0], accounts[3]], [], "chart"), "<li class=\"judge-key-0\">(?<line>[^<]+)</li>").Groups["line"].Value);
    }

    // The trained partner's account opened on its first night, 5 November, three nights after the picker's: on the picker's own trades page
    // every line starts there and the page says so; and on the partner's own page that is its own first night.
    [Fact]
    public async Task ThePickersTradesChartStartsOnTheDayTheNewestOfItsAccountsBegan()
    {
        using var store = PickerTabsStore();

        for (var night = 3; night < TabNights.Length; night++)
        {
            var on = TabNights[night].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            store.Execute($"INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES ('{on}', 'GSPC', 1, '{TabTicker(night, 1)}', 2.0, '100', 2.0, 'fit', 'partner-account', '{on}T23:20:00Z');");
        }

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<string> Chart(string query) =>
            Regex.Match(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades" + query)), "<section class=\"card\" data-region=\"trades-chart\">.*?</section>", RegexOptions.Singleline).Value;

        var picker = await Chart(string.Empty);
        var partner = await Chart("?account=partner");

        Assert.All(new[] { picker, partner }, chart =>
        {
            var lines = ChartLines(chart);

            Assert.True(lines.Length > 2, $"{lines.Length} lines");
            Assert.All(lines, line => Assert.Equal("0", line.Points[0].Split(',')[0]));
            Assert.Single(lines.Select(line => line.Points.Length).Distinct());
            Assert.Contains("data-chart-from=\"2026-11-05\"", chart, StringComparison.Ordinal);
        });

        Assert.Contains("from 5 Nov, the first night all of these accounts were running, so a figure here can differ from the account's own since its first night.", picker, StringComparison.Ordinal);
        Assert.Contains("Each line is the same money with the same sizing and costs, from the account's first night.", partner, StringComparison.Ordinal);
    }
}
