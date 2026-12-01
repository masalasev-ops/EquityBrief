using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// Home draws every pick of the night as a card: the ideas to buy first and the picks whose setup lost over the long history
// after them as watched, each in Tonight's order. A line above the cards says what splits them, each card opens on whether it
// is an idea to buy or watched and why, the picks watched carry a heading saying why none is offered to buy, and a watched
// card's buy reads as a paper buy. The heading counts the ideas to buy, and the link to Tonight counts every pick.
// see: Home draws every pick as a card in Tonight's order, the ideas to buy first and the watched after them with each card saying why
public partial class ReadSurface
{
    internal static string[] HomeWatchingRows => [CheckReach.Key("15.24 Home", "Watching, not buying")];

    static HomeIdea Watched(string family, string ticker) =>
        new(family, ticker, null, "Why.", 100m, 90m, 120m, false, null, LongRecord: new SetupLongRecord("GSPC", family, -0.12, 2933, 2019, 2026));

    // A group's cards, read from each of its setups' openings to the next group or to the way to every plan beneath them, the
    // setups in the page's order.
    static string[] Tickers(string region, string group)
    {
        var cards = new List<string>();
        var marker = "<div class=\"home-ideas\" data-group=\"" + group + "\">";

        for (var start = region.IndexOf(marker, StringComparison.Ordinal); start >= 0; start = region.IndexOf(marker, start + 1, StringComparison.Ordinal))
        {
            var next = region.IndexOf("<div class=\"home-ideas\" data-group=", start + 1, StringComparison.Ordinal);
            var end = next >= 0 ? next : region.IndexOf("class=\"home-all\"", start, StringComparison.Ordinal);

            cards.AddRange(Regex.Matches(region[start..(end < 0 ? region.Length : end)], "<article class=\"home-idea[^\"]*\" data-family=\"[^\"]+\" data-ticker=\"([A-Z0-9]+)\"").Select(match => match.Groups[1].Value));
        }

        return [.. cards];
    }

    [Fact]
    public void HomeDrawsEveryPickAsACardTheIdeasToBuyFirstAndTheWatchedAfterThemEachSayingWhy()
    {
        var filings = new HomeIdea(ImprovingRule.Name, "CMI", null, "Bought.", 400m, null, null, false, null, LongRecord: SetupLongRecord.Filings("GSPC", ImprovingRule.Name));
        var made = new HomeIdea(DipRule.Name, "NUE", null, "Dipped.", 150m, 140m, 160m, false, null, LongRecord: new SetupLongRecord("GSPC", DipRule.Name, 0.06, 512, 2019, 2026));
        var watching = new[] { Watched(SetupFamilies.Pullback, "BMY"), Watched(SetupFamilies.Pullback, "CTSH"), Watched(DriftRule.Name, "ABNB") };
        var region = WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [filings, made], IdeasCount = 2, Watching = watching }, string.Empty));
        var text = Read(region);

        // Every pick a card: the two to buy, then the three watched, each group in Tonight's order; no pick is left to Tonight.
        Assert.Equal(["CMI", "NUE"], Tickers(region, "buy"));
        Assert.Equal(["BMY", "CTSH", "ABNB"], Tickers(region, "watch"));
        Assert.Equal(5, Regex.Matches(region, "<article class=\"home-idea").Count);
        Assert.Equal(3, Regex.Matches(region, "<article class=\"home-idea fam-edge watched\"").Count);
        Assert.DoesNotContain("more on Tonight", text, StringComparison.Ordinal);

        // The heading counts the ideas to buy; the line above the cards says what splits them; the link counts all five.
        Assert.Matches("Latest ideas: 2 stocks to buy at [A-Z][a-z]+day's open", text);
        Assert.Contains("We test every kind of pick against simply buying other S&P 500 stocks on the same days. Kinds that beat it, or are too new to test, are ideas to buy. Kinds that lost to it are shown below as watched, followed on paper only.", text, StringComparison.Ordinal);
        Assert.Contains("See all 5 of the latest ideas with their full plans", text, StringComparison.Ordinal);

        // The picks watched under a heading saying why, between the last idea to buy and the first watched card.
        Assert.Contains(
            "Watching, not buying: 3 picks tonight. The rules picked these, but these kinds of pick have done worse than simply buying other S&P 500 stocks since 2019.",
            text,
            StringComparison.Ordinal);
        Assert.True(region.IndexOf("data-ticker=\"NUE\"", StringComparison.Ordinal) < region.IndexOf("class=\"home-watch\"", StringComparison.Ordinal));
        Assert.True(region.IndexOf("class=\"home-watch\"", StringComparison.Ordinal) < region.IndexOf("data-ticker=\"BMY\"", StringComparison.Ordinal));

        // Each setup's header says once which its picks are and why, from its setup's record: the two setups to buy and the two
        // watched, the pullback's two watched picks under one header.
        Assert.Contains("An idea to buy. Too few past picks of this kind to measure yet.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("nothing counts against it", text, StringComparison.Ordinal);
        Assert.Contains("An idea to buy. We tested this kind of pick on S&P 500 stocks from 2019 to 2026, and it did better than buying other S&P 500 stocks on the same days with the same sell rules.", text, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(region, "<p class=\"home-verdict\" data-verdict=\"buy\">").Count);
        Assert.Equal(2, Regex.Matches(region, "<p class=\"home-verdict\" data-verdict=\"watch\">").Count);

        // A watched card's buy is a paper buy; an idea's is a buy.
        Assert.Equal(3, Regex.Matches(region, "<span>Paper buy at the next open, at whatever price it opens; last close</span>").Count);
        Assert.Equal(2, Regex.Matches(region, "<span>Buy at the next open, at whatever price it opens; last close</span>").Count);

        // A watched card opens on the words alone, then says why its rule picked it and why it is not bought, with the test's
        // years and the cents it did worse by for each dollar at risk; an idea's card does neither, and no card says when it
        // would become an idea to buy.
        Assert.Equal(2, Regex.Matches(region, Regex.Escape("<p class=\"home-why\" data-shared><b>Why the rule picked it:</b> Why.</p><p class=\"home-verdict\" data-verdict=\"watch\"><b>Watching, not buying.</b></p><p class=\"home-why-not\"><b>Why we're not buying it:</b> We tested this kind of pick on S&P 500 stocks from 2019 to 2026. It did worse than simply buying other S&P 500 stocks on the same days with the same sell rules: about 12 cents worse for every $1 put at risk. So we follow it on paper instead of suggesting it.</p>")).Count);
        Assert.Contains("<p class=\"home-why\" data-shared>Dipped.</p>", region, StringComparison.Ordinal);
        Assert.Contains("<p class=\"home-why\" data-shared>Bought.</p>", region, StringComparison.Ordinal);
        Assert.DoesNotContain("It becomes an idea to buy", text, StringComparison.Ordinal);

        // How far short, in cents below a dollar: under a cent, one, several, and a dollar or more.
        Assert.Equal(
            ["less than 1 cent worse", "about 1 cent worse", "about 1 cent worse", "about 19 cents worse", "about $1.50 worse"],
            new[] { -0.004, -0.006, -0.012, -0.192, -1.5 }.Select(SinglePageApp.Worse));

        // Nine picks, two of them from a setup that lost: all seven others are ideas to buy and both watched, none left out,
        // each group in the order given.
        var nine = new[] { "A1", "A2", "W1", "A3", "A4", "A5", "W2", "A6", "A7" }
            .Select(ticker => ticker[0] == 'W' ? Watched(SetupFamilies.Pullback, ticker) : made with { Ticker = ticker })
            .ToArray();
        var (buy, watch) = SinglePageApp.Split(nine);

        Assert.Equal(["A1", "A2", "A3", "A4", "A5", "A6", "A7"], buy.Select(pick => pick.Ticker));
        Assert.Equal(["W1", "W2"], watch.Select(pick => pick.Ticker));
    }

    [Fact]
    public void HomeSaysWhyForOnePickWatchedForAPickOfTooFewOrUnreadAndForANightEveryPickIsWatched()
    {
        var short12 = new HomeIdea(BreakoutRule.Name, "SHRT", null, "Broke out.", 50m, 45m, null, true, null, LongRecord: new SetupLongRecord("GSPC", BreakoutRule.Name, 0.3, 12, 2019, 2026));
        var unread = new HomeIdea(DriftRule.Name, "UNRD", null, "Beat.", 60m, 55m, 70m, false, null);
        var one = Read(WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [short12, unread], IdeasCount = 2, Watching = [Watched(DriftRule.Name, "ABNB")] }, string.Empty)));

        Assert.Contains(
            "Watching, not buying: 1 pick tonight. The rules picked it, but this kind of pick has done worse than simply buying other S&P 500 stocks since 2019.",
            one,
            StringComparison.Ordinal);
        // From the operator's order of 2026-11-14, item 5: a pick of too few and an unread one each say it in their words.
        Assert.Equal(2, Regex.Matches(one, Regex.Escape("An idea to buy. Too few past picks of this kind to measure yet.")).Count);
        Assert.DoesNotContain("nothing counts against it", one, StringComparison.Ordinal);

        // None watched: no heading and no watched group, and the line above the cards points to none below.
        var none = new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [unread], IdeasCount = 1 }, string.Empty);

        Assert.DoesNotContain("home-watch", none, StringComparison.Ordinal);
        Assert.DoesNotContain("data-group=\"watch\"", none, StringComparison.Ordinal);
        Assert.Contains("Kinds that lost to it are watched and followed on paper only.", Read(none), StringComparison.Ordinal);

        // Every pick watched: no idea to buy, said so, and every watched pick still a card.
        var all = WebUtility.HtmlDecode(new SinglePageApp().HomeRegion(new MarkRenderer(), Day() with { Ideas = [], IdeasCount = 0, Watching = [Watched(SetupFamilies.Pullback, "BMY"), Watched(DriftRule.Name, "ABNB")] }, string.Empty));

        Assert.Contains("No new ideas from the latest night. Every pick tonight is watched, not offered as an idea to buy: each card below says why.", Read(all), StringComparison.Ordinal);
        Assert.Equal(["BMY", "ABNB"], Tickers(all, "watch"));
        Assert.DoesNotContain("data-group=\"buy\"", all, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HomeOnTheSAndP400DrawsTheBreakoutsPickAsWatchedOnceItsSetupLostAndTheFundamentalsPickAsAnIdea()
    {
        using var store = UniversesStore();

        ImprovingNightOn(store);
        SeedPlanPoints(store);

        using var host = new PassHost(store.Root);
        using var client = host.CreateClient();

        // The S&P 400's breakout made money: M1's breakout pick and its Fundamentals buy are both ideas to buy, nothing watched.
        var made = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400"));

        Assert.Equal(2, Regex.Matches(made, "<article class=\"home-idea fam-edge\" data-family").Count);
        Assert.DoesNotContain("home-watch", made, StringComparison.Ordinal);

        // A newer run finds it lost: its pick is a watched card saying why, the heading counts the Fundamentals card alone and
        // the link both.
        store.Execute("INSERT INTO plan_point (run_id, index_code, family, through, setups, picks, traded_later_edge_per_pick, traded_later_picks) VALUES ('newer', 'MID', 'breakout', '2026-11-06', 10, 5, -0.2, 600);");

        var lost = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/home?universe=400"));
        var text = Read(lost);

        Assert.Equal(["improving"], Regex.Matches(lost, "<article class=\"home-idea fam-edge\" data-family=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
        Assert.Equal(["breakout"], Regex.Matches(lost, "<article class=\"home-idea fam-edge watched\" data-family=\"([a-z]+)\"").Select(match => match.Groups[1].Value));
        Assert.Contains("Latest ideas: 1 stock to buy", text, StringComparison.Ordinal);
        Assert.Contains("Watching, not buying: 1 pick tonight. The rules picked it, but this kind of pick has done worse than simply buying other S&P 400 stocks since 2019.", text, StringComparison.Ordinal);
        Assert.Contains("<p class=\"home-verdict\" data-verdict=\"watch\"><b>Watching, not buying.</b></p><p class=\"home-why-not\">", lost, StringComparison.Ordinal);
        Assert.Contains("<p class=\"home-why\" data-shared><b>Why the rule picked it:</b> ", lost, StringComparison.Ordinal);
        Assert.Contains("Why we're not buying it: We tested this kind of pick on S&P 400 stocks from 2019 to 2026. It did worse than simply buying other S&P 400 stocks on the same days with the same sell rules: about 20 cents worse for every $1 put at risk. So we follow it on paper instead of suggesting it.", text, StringComparison.Ordinal);
        Assert.Contains("See all 2 of the latest ideas with their full plans", text, StringComparison.Ordinal);
    }
}
