using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The 22.16 correction of 2026-11-09's next: the Fundamentals family's card on Home draws the mockup's parts in its order, its
// buy price, how it sells and that it aims at no fixed target, its setup's record in short, the line of its filings' rule at its
// index's setting and the link to how it sells; and its setup's header the record whole, in a book's months.
// see: Home draws every pick as a card in Tonight's order, the ideas to buy first and the watched after them with each card saying why
public partial class ReadSurface
{
    [Fact]
    public async Task HomesFundamentalsCardDrawsTheMockupsPartsInItsOrderWithItsRecordBox()
    {
        using var store = UniversesStore();

        ImprovingNightOn(store);

        // Its 24 months to 2018 made 0.12 of the buys more than the index's stocks, 0.50 points a month, and its 94 since 0.1974,
        // 0.21 points a month.
        SeedLongTest(store, LongRunOnMid, "MID", ImprovingRule.Name, [(2017, 24, 0.12), (2019, 47, 0.0987), (2026, 47, 0.0987)]);

        using var host = new PassHost(store.Root);
        using var client = host.CreateClient();
        var page = await client.GetStringAsync("/screens/home?universe=400");
        var card = Read(Regex.Match(page, "<article class=\"home-idea fam-edge\" data-family=\"improving\" data-ticker=\"M1\"[^>]*>.*?</article>", RegexOptions.Singleline).Value);

        // Its rule at the starting setting, 7 in every 9 and 126 trading days. From the operator's order of 2026-11-24 the record box
        // stands once in its setup's header, the card saying it in short and pointing up to it.
        string[] parts =
        [
            "Buy at the next open, at whatever price it opens; last close",
            "Sell when",
            "its filings weaken",
            "On the rule's account90 shares, $4,500, before trading costs",
            "Its setup's record: 0.21 points a month more from 2019, 94 months. See it",
            "No price is set in advance: it sells when a new filing drops its score below 7 in every 9 of the checks that apply, or after 126 trading days.",
            "How it sells",
        ];
        int[] at = [.. parts.Select(part => card.IndexOf(part, StringComparison.Ordinal))];

        Assert.All(parts.Zip(at), one => Assert.True(one.Second >= 0, one.First));
        Assert.Equal(at.Order(), at);

        // Its own order's shares, a 22nd of its account's $100,000 at the $50.00 close; and beside it the breakout's pick, whose account
        // placed no order for it, says what that account would buy: a tenth of what it is worth once an earlier buy paid its cost.
        // see: Every page gives an order the shares its strategy's own account buys
        Assert.Equal(
            [
                ("breakout", "<b>199 shares, $9,950, risking $597, before trading costs</b><span class=\"aim-from\">if it is bought</span>"),
                ("improving", "<b data-fact=\"money\">90 shares, $4,500, before trading costs</b>"),
            ],
            Regex.Matches(page, "<article class=\"home-idea[^>]*data-family=\"([a-z]+)\" data-ticker=\"M1\"[^>]*>.*?<div data-rule-account><span>On the rule's account</span>(.*?)</div>", RegexOptions.Singleline).Select(one => (one.Groups[1].Value, one.Groups[2].Value)).ToArray());

        var header = Read(Regex.Match(page, "<div class=\"idea-setup-h fam-edge\" data-family=\"improving\">.*?class=\"rec-sub\">[^<]*</span></div>", RegexOptions.Singleline).Value);

        Assert.Contains("Its record on the S&P 400, against buying the index's stocks over the same days", header, StringComparison.Ordinal);
        Assert.Contains("2017 to 2018, the long test24 months, each making 0.50 points more than the index's stocks over the same days, after costs. That comes to about 6.0 points a year.", header, StringComparison.Ordinal);
        Assert.Contains("2019 to 202694 months, each making 0.21 points more than the index's stocks over the same days, after costs. That comes to about 2.5 points a year.", header, StringComparison.Ordinal);
        Assert.Contains("We tested this kind of pick on S&P 400 stocks from 2019 to 2026, and it did better than holding the index's stocks over the same days.", header, StringComparison.Ordinal);
    }
}
