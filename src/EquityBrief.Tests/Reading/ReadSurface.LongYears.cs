using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.History;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The History page: each family by year read back over a constructed store off `long_reading`, the setups settled, the
// share at target and the mean edge after costs on each index and the three pooled by the setups each settled, the last
// price's beside it, 2008 marked, each year saying what of the strategy was chosen on it, the drift's survivors line, the S&P
// 400's and 600's early years labelled lower coverage, and a store the long build has not written saying so.
// see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
public partial class ReadSurface
{
    internal static string[] LongYearsRows => [CheckReach.Key("15.25 History", "Each family by year")];

    [Fact]
    public async Task TheHistoryPageDrawsEachFamilyByYearOnEachIndexAndPooledWithTheLastPriceBesideIt()
    {
        using var store = new TemporaryStore().Migrated();

        using (var host = new Host(store.Root))
        {
            using var client = host.CreateClient();
            var empty = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=families"));

            Assert.Contains("The long ledger has not been written.", empty, StringComparison.Ordinal);
        }

        // The pullback in 2008 on the S&P 500 and 400, 30 trades at 0.10 and 10 at 0.30, pooled to 0.15 over the 40, and at the
        // last price 32 at 0.06 and 10 at 0.30, pooled to 4.92 over 42, 0.12; in 2019 on the S&P 500 alone; and the drift in 2008.
        store.Execute(@"
            INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, edge_mean, edge_after_cost_mean, crossing, edge_after_cost_without, read_through, run_id) VALUES
                ('GSPC', 'pullback', 2008, 'as ruled', 40, 30, 12, 0.12, 0.10, 1, 0.11, '2026-11-06', 'r'),
                ('GSPC', 'pullback', 2008, 'last price', 40, 32, 12, 0.08, 0.06, 1, 0.07, '2026-11-06', 'r'),
                ('MID', 'pullback', 2008, 'as ruled', 12, 10, 4, 0.32, 0.30, 0, 0.30, '2026-11-06', 'r'),
                ('MID', 'pullback', 2008, 'last price', 12, 10, 4, 0.32, 0.30, 0, 0.30, '2026-11-06', 'r'),
                ('GSPC', 'pullback', 2019, 'as ruled', 20, 20, 8, 0.05, 0.04, 0, 0.04, '2026-11-06', 'r'),
                ('GSPC', 'quality', 2019, 'as ruled', 12, 12, 0, 0.02, 0.02, 0, 0.02, '2026-11-06', 'r'),
                ('GSPC', 'drift', 2008, 'as ruled', 5, 5, 1, 0.2, 0.2, 0, 0.2, '2026-11-06', 'r');");

        using var written = new Host(store.Root);
        using var reader = written.CreateClient();
        var page = WebUtility.HtmlDecode(await reader.GetStringAsync("/screens/history?part=families"));

        Assert.Contains("data-card=\"long-years\"", page, StringComparison.Ordinal);
        Assert.Contains("read through 2026-11-06", page, StringComparison.Ordinal);

        var pullback = Regex.Match(page, "<details data-family=\"pullback\">(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;
        var crisis = Regex.Match(pullback, "<tr data-year=\"2008\" data-chosen=\"plan chosen on it\" data-crisis=\"2008\">(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value;
        var cells = Regex.Matches(crisis, "<td class=\"n\"[^>]*>(.*?)</td>", RegexOptions.Singleline).Select(match => Regex.Replace(match.Groups[1].Value, "<[^>]+>", string.Empty)).ToArray();

        Assert.Contains("<summary>Bounce in an uptrend: 60 past cases, 2008 to 2019</summary>", pullback, StringComparison.Ordinal);
        Assert.Equal(
        [
            "30", "40%", "+$0.10 last price +$0.06",
            "10", "40%", "+$0.30 last price +$0.30",
            "0", "none", "none last price none",
            "40", "40%", "+$0.15 last price +$0.12",
        ], cells);
        Assert.Equal(4, Regex.Count(pullback, $"<th class=\"r\">{Regex.Escape(SinglePageApp.LongYearsAheadARisk)}</th>"));
        Assert.Contains("<tr data-year=\"2019\" data-chosen=\"settings chosen on it\">", pullback, StringComparison.Ordinal);
        Assert.Contains($"title=\"{LongFloors.LowerLabel}\" data-note=\"lower\"", crisis, StringComparison.Ordinal);
        Assert.DoesNotContain("data-note=\"survivors\"", pullback, StringComparison.Ordinal);

        // A monthly strategy risks no dollar a trade, so its heading names none.
        var quality = Regex.Match(page, "<details data-family=\"quality\">(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(4, Regex.Count(quality, $"<th class=\"r\">{Regex.Escape(SinglePageApp.LongYearsAhead)}</th>"));

        var drift = Regex.Match(page, "<details data-family=\"drift\">(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Contains($"<p class=\"read\" data-note=\"survivors\">{LongFirstYears.SurvivorsNote}</p>", drift, StringComparison.Ordinal);
    }

    // The table counts every setup of the ledger under its pattern's first plan, so it says it is not the strategy's trades;
    // and each year says what of the strategy was chosen on it: the settings from 2019; before it a price strategy's plan on
    // every year, Quality's and Fundamentals' from 2016 and from 2017 on the S&P 600, and nothing of the heavyweights' or of a
    // rule that trades none. The years are written by hand, never read off the page's own figures.
    [Fact]
    public async Task HistorysYearsSayWhatWasChosenOnEachAndThatTheyAreNotTheStrategysOwnTrades()
    {
        using var store = new TemporaryStore().Migrated();
        string[] families = ["pullback", "breakout", "drift", "dip", "quality", "improving", "heavyweight", "fundamentals"];
        int[] years = [2008, 2015, 2016, 2017, 2018, 2019, 2022];

        store.Execute("INSERT INTO long_reading (index_code, family, year, reading, setups, settled, targets, edge_mean, edge_after_cost_mean, crossing, edge_after_cost_without, read_through, run_id) VALUES "
            + string.Join(", ", families.SelectMany(family => years.Select(year => FormattableString.Invariant($"('MID', '{family}', {year}, 'as ruled', 4, 4, 1, 0.1, 0.1, 0, 0.1, '2026-11-06', 'r')"))))
            + ";");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var page = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=families"));
        string Fold(string family) => Regex.Match(page, $"<details data-family=\"{family}\">(.*?)</details>", RegexOptions.Singleline).Groups[1].Value;
        string Says(string family) => Regex.Match(Fold(family), "<p class=\"read\" data-chosen=\"[^\"]*\">(.*?)</p>").Groups[1].Value;
        string Marks(string family) => string.Join("; ", Regex.Matches(Fold(family), "<tr data-year=\"(\\d+)\"[^>]*><td>\\d+(?: <span class=\"on\">crisis</span>)? <span class=\"on\">([^<]*)</span></td>").Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"));

        Assert.Contains("whether the strategy picked it or not. These are not the strategy's own trades. Each is bought at the next open and sold by the pattern's first plan, not at the buy price, stop and take-profit today's orders use.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("never saw", page, StringComparison.Ordinal);
        Assert.DoesNotContain("never seen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("every rule read as it stands today", page, StringComparison.Ordinal);

        const string settings = "2019 settings chosen on it; 2022 settings chosen on it";

        foreach (var priced in new[] { "pullback", "breakout", "drift", "dip" })
        {
            Assert.Equal(
                "Its settings were chosen on the years from 2019. Its take-profit was chosen on 2005 to 2018. The buy price and stop its orders use were first chosen on those years too. Its first plan sells at the pattern's own stop, target or time limit.",
                Says(priced));
            Assert.Equal($"2008 plan chosen on it; 2015 plan chosen on it; 2016 plan chosen on it; 2017 plan chosen on it; 2018 plan chosen on it; {settings}", Marks(priced));
        }

        foreach (var filed in new[] { "quality", "improving" })
        {
            Assert.Equal(
                "Its settings were chosen on the years from 2019. Its stop and take-profit were chosen on the years before 2019. Its first plan has no stop or take-profit: a stock is sold when it drops out of the list, or after a year.",
                Says(filed));
            Assert.Equal($"2008 nothing chosen on it; 2015 nothing chosen on it; 2016 plan chosen on it, S&P 500 and S&P 400; 2017 plan chosen on it; 2018 plan chosen on it; {settings}", Marks(filed));
        }

        Assert.Equal(
            "Its settings were chosen on the years from 2019. Its stop and take-profit were chosen on 2019 to 2022. Its first plan has no stop or take-profit: a stock is sold when it drops out of the list, or after a year.",
            Says("heavyweight"));
        Assert.Equal("Its settings were chosen on the years from 2019. Its first plan sells at the pattern's own stop, target or time limit.", Says("fundamentals"));

        foreach (var unread in new[] { "heavyweight", "fundamentals" })
        {
            Assert.Equal($"2008 nothing chosen on it; 2015 nothing chosen on it; 2016 nothing chosen on it; 2017 nothing chosen on it; 2018 nothing chosen on it; {settings}", Marks(unread));
        }

        // Eight strategies say much the same of themselves, so as the page is sent each one's line stands with it as a label.
        using var sending = new Host(store.Root, asSent: true);
        using var reader = sending.CreateClient();
        var sent = await reader.GetStringAsync("/screens/history?part=families");

        Assert.Empty(RepeatedSentences.Past(sent));
        Assert.Equal(8, Regex.Count(sent, "Its settings were chosen on the years from 2019 · Its "));
        Assert.Contains("Its take-profit was chosen on 2005 to 2018 · The buy price and stop its orders use were first chosen on those years too · Its first plan sells at the pattern", sent, StringComparison.Ordinal);
    }
}
