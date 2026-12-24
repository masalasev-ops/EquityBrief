using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using Xunit;

namespace EquityBrief.Tests.Reading;

// 24.38a's two cards, read back over constructed stores. The stocks about to report on Plans: no card without an idea of it that
// passed, its picks of the night by name, its record a count until the 50th of its trades closed and from there beside every
// stock's, and every count, order and trade on the page as it stood without them. And the History page's reports' words: each
// year's reports, companies and middle change, and a store holding none saying how they are read.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public partial class ReadSurface
{
    internal static string[] OnTestRows =>
    [
        CheckReach.Key("15.7 Tonight", "The stocks about to report"),
        CheckReach.Key("15.25 History", "How much the reports' words changed"),
    ];

    const string OnTestLine = "event premium(400) 10 days before · buy next open · stop 2 typical days · take profit none · sell after 10 sessions · cap 5 a night by report_crowding highest";

    [Fact]
    public async Task PlansDrawsTheStocksAboutToReportApartFromEveryBuyWithItsRecordACountBelowFiftyClosed()
    {
        using var store = PlanTradesStore();
        const string Listed = "2026-09-01";

        // A hundred stocks over the twelve weekdays from 1 September. The fifty it picked, bought at the next open of 100 with
        // their stops 2 typical days of 1 under, stand at 101 from the day after and are sold there after 10 sessions, (101 - 100)
        // / 2 = 0.5 of what each risked; the other fifty stand at 100 throughout and make nothing, so every stock made 0.25.
        var days = Enumerable.Range(0, 30).Select(at => new DateOnly(2026, 9, 1).AddDays(at)).Where(day => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Take(12).Select(day => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var stocks = Enumerable.Range(0, 100).Select(at => FormattableString.Invariant($"T{at:00}")).ToArray();

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, raw_close, volume, source, observed_at) VALUES " + string.Join(", ", stocks.SelectMany((ticker, at) => days.Select((day, place) =>
        {
            var price = at < 50 && place > 1 ? 101 : 100;

            return $"('{ticker}', '{day}', '{price}', '{price}', '{price}', '{price}', '{price}', 1000, 'eod', '{day}T22:00:00Z')";
        }))) + ";");
        store.Execute("INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES " + string.Join(", ", stocks.Select(ticker => $"('{ticker}', '{Listed}', 'atr14', 1.0, 14)")) + ";");
        store.Execute("INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES " + string.Join(", ", stocks.Select(ticker => $"('MID', '{Listed}', '{ticker}', '[]', 'p')")) + ";");
        store.Execute("INSERT INTO listed_name (ticker, name, read_on, run_id) VALUES ('T00', 'First Reporter Inc', '2026-09-01', 'r');");

        async Task<(string Tonight, string Paper)> PagesAsync()
        {
            using var host = new Host(store.Root);
            using var client = host.CreateClient();

            return (await client.GetStringAsync("/screens/tonight?universe=400"), WebUtility.HtmlDecode(await client.GetStringAsync("/screens/paper?universe=400&tab=waiting")));
        }

        var without = await PagesAsync();

        Assert.DoesNotContain("data-card=\"on-test\"", without.Tonight, StringComparison.Ordinal);

        store.Execute($"INSERT INTO survivor (notebook_id, index_code, family, line, cuts, passed_on, entered_at, run_id) VALUES (1, 'MID', 'premium', '{OnTestLine}', '{{}}', '2026-08-31', '2026-08-31T23:00:00Z', 'r'), (2, 'SML', 'premium', '{OnTestLine.Replace("(400)", "(600)", StringComparison.Ordinal)}', '{{}}', '2026-08-31', '2026-08-31T23:00:00Z', 'r');");
        store.Execute("INSERT INTO survivor_state (survivor_id, at, state, candidate, why, run_id) VALUES (1, '2026-08-31T23:00:00Z', 'queued', NULL, 'w', 'r'), (2, '2026-08-31T23:00:00Z', 'queued', NULL, 'w', 'r');");
        store.Execute("INSERT INTO survivor_pick (survivor_id, session_date, ticker, last_close, typical_move, run_id) VALUES "
            + string.Join(", ", stocks.Take(49).Select(ticker => $"(1, '{Listed}', '{ticker}', '100', 1.0, 'r')"))
            + $", (1, '{IndexNight}', 'T00', '101', 1.0, 'r'), (1, '{IndexNight}', 'T01', '101', 1.0, 'r');");

        var few = await PagesAsync();
        var card = Assert.Single(Blocks(few.Tonight, "<section class=\"card tn-on-test\".*?</section>"));
        var read = WebUtility.HtmlDecode(card);

        Assert.Contains("<p class=\"lm-p\" data-summary>1 rule on test picked 2 stocks tonight, and none of them is a buy.</p>", card, StringComparison.Ordinal);
        Assert.Contains(SinglePageApp.OnTestLede, read, StringComparison.Ordinal);
        Assert.Contains("10 weekdays before the report expected next. Bought at the next open, a stop 2 typical days under the buy, no take-profit, sold after 10 trading days, at most 5 a night, highest trading around its past reports first.", read, StringComparison.Ordinal);
        Assert.Equal("only where reading recipe 12 stands", EquityBrief.Web.Marks.ReaderText.Words("only where recipe_12 stands"));
        Assert.Null(EquityBrief.Web.Marks.FieldWords.Drawn(card));
        Assert.Contains("<div class=\"on-test\" data-on-test=\"1\" data-live=\"false\">", card, StringComparison.Ordinal);
        Assert.Contains("data-on-test-picks=\"2\">Tonight, on test: <a href=\"#/chart/T00\">T00</a> <span data-as-filed>First Reporter Inc</span>, <a href=\"#/chart/T01\">T01</a>.</p>", card, StringComparison.Ordinal);

        // 31 August to 2 October is 25 weekdays, Labor Day one of them, so 24 nights.
        Assert.Contains("It passed its test on 31 Aug 2026 and has picked 51 stocks over 24 nights. 49 of the 50 closed trades its record is read at.", read, StringComparison.Ordinal);
        Assert.DoesNotContain("per $1 risked.", Regex.Match(read, "data-on-test-record>.*?</p>").Value, StringComparison.Ordinal);

        // Every other part of the page and the waiting orders are as they stood without it.
        Assert.Equal(without.Tonight, few.Tonight.Replace(card, string.Empty, StringComparison.Ordinal));
        Assert.Equal(without.Paper, few.Paper);
        Assert.Empty(Checks.PlainWords.FaultsOn(Checks.PlainWords.TonightPage, few.Tonight, Checks.PlainWords.Terms()));

        // The 50th closed, its record is read: +$0.50 beside every stock's +$0.25.
        store.Execute($"INSERT INTO survivor_pick (survivor_id, session_date, ticker, last_close, typical_move, run_id) VALUES (1, '{Listed}', 'T49', '100', 1.0, 'r');");

        Assert.Contains(
            "Its 50 closed trades made +$0.50 per $1 risked, where the same plan bought on every stock on the same nights made +$0.25.",
            WebUtility.HtmlDecode((await PagesAsync()).Tonight),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheHistoryPageDrawsHowMuchEachYearsReportsChangedTheirWords()
    {
        using var store = new TemporaryStore().Migrated();

        using (var host = new Host(store.Root))
        {
            using var client = host.CreateClient();
            var empty = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/history?part=words"));

            Assert.Contains("<code>filing-text --capture --into <folder></code> asks the SEC for each report once", empty, StringComparison.Ordinal);
        }

        // 2018: three reports of two companies, a tenth, two tenths and six tenths, the middle 20%; 2019: two of one, 0.1
        // and 0.34, the middle halfway, 22%.
        store.Execute(@"
            INSERT INTO filing_text (cik, accession, form, reported, filed, against, moved, run_id) VALUES
                ('1', 'a', '10-Q', '2018-03-31', '2018-05-01', 'x', 0.1, 'r'),
                ('1', 'b', '10-K', '2018-12-31', '2018-12-31', 'x', 0.6, 'r'),
                ('2', 'c', '10-Q', '2018-03-31', '2018-05-03', 'x', 0.2, 'r'),
                ('1', 'd', '10-Q', '2019-03-31', '2019-05-01', 'x', 0.1, 'r'),
                ('1', 'e', '10-Q', '2019-06-30', '2019-08-01', 'x', 0.34, 'r');");

        using var written = new Host(store.Root);
        using var reader = written.CreateClient();
        var page = WebUtility.HtmlDecode(await reader.GetStringAsync("/screens/history?part=words"));
        var table = Regex.Match(page, "data-table=\"filing-words\">.*?</table>", RegexOptions.Singleline).Value;

        Assert.Contains("How much the reports' words changed", page, StringComparison.Ordinal);
        Assert.Contains("<tr data-year=\"2018\"><td>2018</td><td class=\"n\">2</td><td class=\"n\">1</td><td class=\"n\">2</td><td class=\"n\">20.0%</td></tr>", table, StringComparison.Ordinal);
        Assert.Contains("<tr data-year=\"2019\"><td>2019</td><td class=\"n\">2</td><td class=\"n\">0</td><td class=\"n\">1</td><td class=\"n\">22.0%</td></tr>", table, StringComparison.Ordinal);
        Assert.Contains("<td>Every year</td><td class=\"n\">4</td><td class=\"n\">1</td><td class=\"n\" colspan=\"2\"><span class=\"on\">2018-05-01 to 2019-08-01</span>", table, StringComparison.Ordinal);
    }
}
