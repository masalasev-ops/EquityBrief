using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.App;

// A setup on test as Plans draws it: its words and line, the night it passed, the nights it has been walked, the stocks it picked
// on the page's night with each one's company, its picks and those closed with their mean per $1 risked after its own stop, and
// from the least its record is read at the same plan bought on every stock of the index on the same nights.
public sealed record OnTestView(
    long Survivor,
    string Words,
    string Line,
    DateOnly Passed,
    int Nights,
    IReadOnlyList<(string Ticker, string? Company)> Picks,
    int Picked,
    int Closed,
    double? PerDollar,
    double? EveryStock);

// The earnings premium on Plans: each idea of it that passed the tester, running on test by itself, drawn apart from the setups
// and from every plan, saying nothing in it is a buy; its record is a count until 50 of its trades have closed.
// see: The earnings announcement premium buys at most 5 new stocks a night on an index, ordered by how its past reports crowded its trading
public sealed partial class SinglePageApp
{
    // The closed trades its record is read at, as a variant's case needs.
    public const int OnTestClosed = PromotionRule.Trades;

    public const string OnTestLede = "Each stock here stands a few days before the results it is expected to report next. The rule passed its test on past years and is followed on paper to see whether it holds up. Nothing here is a buy, and no count of ideas, orders or trades on any page holds these stocks.";

    public static string OnTestRegion(UniverseChoice chosen, IReadOnlyList<OnTestView> tests)
    {
        if (tests.Count == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder();

        foreach (var test in tests)
        {
            html.Append(CultureInfo.InvariantCulture, $"<div class=\"on-test\" data-on-test=\"{test.Survivor}\" data-live=\"false\"><p class=\"lm-p\">{Escaped(Marks.ReaderText.Words(test.Words))}</p>");
            html.Append(test.Picks.Count == 0
                ? "<p class=\"empty\" data-on-test-picks=\"0\">It picked no stock tonight.</p>"
                : $"<p class=\"lm-p\" data-on-test-picks=\"{Number(test.Picks.Count)}\">Tonight, on test: {string.Join(", ", test.Picks.Select(pick => $"<a href=\"#/chart/{Uri.EscapeDataString(pick.Ticker)}\">{Escaped(pick.Ticker)}</a>{(pick.Company is { } company ? " " + Escaped(company) : string.Empty)}"))}.</p>");
            html.Append($"<p class=\"lm-small\" data-on-test-record>{Escaped(OnTestRecord(test))}</p></div>");
        }

        return $"<section class=\"card tn-on-test\" id=\"on-test\" data-card=\"on-test\"><div class=\"card-h\"><h2>On test: stocks about to report</h2></div><div class=\"card-b\"><p class=\"lm-p\" data-summary>{Escaped(OnTestSummary(tests))}</p><p class=\"lm-small\">{Escaped(OnTestLede)}</p>{html}</div></section>";
    }

    // The card's one sentence from its numbers: the rules on test and the different stocks they picked tonight.
    public static string OnTestSummary(IReadOnlyList<OnTestView> tests)
    {
        var picked = tests.SelectMany(test => test.Picks).Select(pick => pick.Ticker).Distinct(StringComparer.Ordinal).Count();

        return string.Create(CultureInfo.InvariantCulture, $"{tests.Count} {(tests.Count == 1 ? "rule" : "rules")} on test picked {picked} {(picked == 1 ? "stock" : "stocks")} tonight, and none of them is a buy.");
    }

    // Its record: how many of its picks have closed of those its record is read at, and from there what they made beside the
    // same plan bought on every stock.
    public static string OnTestRecord(OnTestView test)
    {
        var since = string.Create(CultureInfo.InvariantCulture, $"It passed its test on {test.Passed:d MMM yyyy} and has picked {test.Picked} {(test.Picked == 1 ? "stock" : "stocks")} over {test.Nights} {(test.Nights == 1 ? "night" : "nights")}.");

        return test.Closed < OnTestClosed || test.PerDollar is not { } made
            ? string.Create(CultureInfo.InvariantCulture, $"{since} {test.Closed} of the {OnTestClosed} closed trades its record is read at.")
            : string.Create(CultureInfo.InvariantCulture, $"{since} Its {test.Closed} closed trades made {Made(made)} per $1 risked{(test.EveryStock is { } every ? ", where the same plan bought on every stock on the same nights made " + Made(every) : string.Empty)}.");
    }
}
