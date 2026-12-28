using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// An explanation the cards of a list share stands once, whole at the list's top, and each card keeps a few words that open
// it on a hover; a fact many cards state alike stays on each as a label; and the sentence the hard rule asks of a pick's card
// stands on every card as it did. The sweep finds a sentence said three times where it was planted.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
// see: A fact many cards state alike stays on each card as a label without its full stop
public partial class ReadSurface
{
    // A list of cards under a line of its own, each card holding one paragraph.
    static string ListOf(int cards, string says, string body = "card-b") =>
        $"<section class=\"card\"><div class=\"{body}\"><p class=\"lede\">What the list is</p><div class=\"cards\">" + string.Concat(Enumerable.Range(1, cards).Select(at => $"<article data-card=\"{at}\"><p>{says}</p></article>")) + "</div></div></section>";

    static string[] CardsOf(string page) => [.. Regex.Matches(page, "<article data-card=\"\\d+\">.*?</article>", RegexOptions.Singleline).Select(card => card.Value)];

    // An explanation as a page would say it: how it opens and, where it only opens so, words to its end, then the sentences it runs to.
    static string SaidInFull(Explained.Explanation one) =>
        (one.Opens.EndsWith('.') ? one.Opens : one.Opens.TrimEnd() + " 12 of them.") + string.Concat(Enumerable.Range(2, one.Sentences - 1).Select(next => $" Its part {next} follows."));

    // One by one: each explanation the list names, on three cards, stands whole once at the list's top, before the part holding the
    // cards, and on none of the cards, each of which keeps the few words that name it and point at it.
    [Fact]
    public void EachExplanationStandsWholeAtItsListsTopAndOnEachCardsHoverOneByOne()
    {
        Assert.True(Explained.Explanations.Count >= 60, $"{Explained.Explanations.Count} explanations");

        // What Home opens each kind of pick on whose older test result was taken off.
        Assert.Contains(Explained.Explanations, one => one.Opens == SinglePageApp.NoResultYet);

        // What each order a strategy's new settings ended says, however many of them one night removes.
        var replaced = new DateOnly(2026, 12, 28);

        Assert.Empty(RepeatedSentences.Past(Explained.Once(ListOf(4, RemoveReasons.Sentence(PlanOrderWords.Replaced(replaced), replaced)))));

        Assert.All(Explained.Explanations, one =>
        {
            var full = SaidInFull(one);
            var page = Explained.Once(ListOf(3, full));
            var top = Regex.Match(page, "<div class=\"explained\" data-explained=\"1\"><p class=\"explained-h\">" + Explained.Heading + "</p>.*?<dt>(?<keeps>[^<]*)</dt><dd id=\"(?<id>said-[0-9a-f]{10})\">(?<whole>[^<]*)</dd>.*?</dl></div></div>(?<next><div class=\"cards\">)");

            Assert.True(top.Success, one.Opens);
            Assert.Equal(full + (one.And is { } more ? " " + more : string.Empty), WebUtility.HtmlDecode(top.Groups["whole"].Value));
            Assert.Equal(1, Regex.Count(page, Regex.Escape(full)));
            Assert.DoesNotContain("{0}", top.Groups["keeps"].Value, StringComparison.Ordinal);
            Assert.Equal(
                Enumerable.Range(1, 3).Select(at => $"<article data-card=\"{at}\"><p><span class=\"tipped\" tabindex=\"0\" data-explains aria-describedby=\"{top.Groups["id"].Value}\">{top.Groups["keeps"].Value}</span></p></article>"),
                CardsOf(page));
            Assert.Empty(RepeatedSentences.Past(page));
        });
    }

    // One card alone says its explanation itself, and two lists each say their own.
    [Fact]
    public void AnExplanationIsSaidAtTheTopOfTheInnermostListHoldingEveryCardThatSaysIt()
    {
        const string Says = "These advise and never remove a pick.";
        const string Other = "Market-wide moves are common on these days.";

        Assert.Equal(ListOf(1, Says), Explained.Once(ListOf(1, Says)));

        // Each list's own explanation at its own top, and one both share over the two.
        var two = Explained.Once("<section class=\"page\">" + ListOf(2, Says) + ListOf(2, Other) + "</section>");

        Assert.Equal(2, Regex.Count(two, "<p class=\"lede\">What the list is</p><div class=\"explained\" data-explained=\"1\">"));

        var both = Explained.Once("<section class=\"page\"><h1>Plans</h1>" + ListOf(1, Says) + ListOf(1, Says) + "</section>");

        Assert.Contains("<h1>Plans</h1><div class=\"explained\" data-explained=\"1\">", both, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(both, Regex.Escape(Says)));

        // Inside a closed fold and inside one tab of a stock's page it is said there, not over them.
        var fold = Explained.Once("<section class=\"page\"><details><summary>Earlier</summary><div class=\"cards\">" + string.Concat(Enumerable.Repeat($"<p>{Says}</p>", 2)) + "</div></details></section>");

        Assert.Contains("<summary>Earlier</summary><div class=\"explained\"", fold, StringComparison.Ordinal);
        Assert.Contains("<p class=\"lede\">What the list is</p><div class=\"explained\"", Explained.Once(ListOf(2, Says, "sp-panel")), StringComparison.Ordinal);

        // Two explanations of one list share its top, and one in two wordings stands under its name once.
        var mixed = Explained.Once(ListOf(2, Says + " " + Other));

        Assert.Contains("data-explained=\"2\"", mixed, StringComparison.Ordinal);
        Assert.Contains("Advice only</span> · <span class=\"tipped\"", mixed, StringComparison.Ordinal);

        var ways = Explained.Once(ListOf(2, "Ran out of time means still open after 63 days.") + ListOf(2, "It is sold by its own exits from here. It is sold by its strategy's own exits."));

        Assert.Contains("<dt>Ran out of time, 63 days</dt>", ways, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(ways, "<dt>Sold by its own exits</dt><dd[^>]*>[^<]*</dd><dd[^>]*>[^<]*</dd>"));
    }

    // A link an explanation holds stands at the top and stays on each card.
    [Fact]
    public void ALinkAnExplanationHoldsStaysOnEachCard()
    {
        const string Link = "<a href=\"#/paper/settings\">set your account's size and risk</a>";
        var page = Explained.Once(ListOf(2, $"Sized on the example account of $100,000, until you save your own: {Link}."));

        Assert.Equal(3, Regex.Count(page, Regex.Escape(Link)));
        Assert.All(CardsOf(page), card => Assert.Contains("Sized on the example account</span> · " + Link, card, StringComparison.Ordinal));
    }

    // One by one: each fact the list names, stated on three cards, stays on each where it stood, every word of it, as a label with no
    // full stop; on two it is untouched.
    [Fact]
    public void EachFactManyCardsStateStaysOnEachCardAsALabel()
    {
        Assert.True(Explained.Facts.Count >= 100, $"{Explained.Facts.Count} facts");

        Assert.All(Explained.Facts, fact =>
        {
            var says = "On AAPL " + (fact.EndsWith('.') ? fact : fact.TrimEnd() + (fact.EndsWith(' ') ? " 12" : string.Empty) + ".");
            var page = Explained.Once(ListOf(3, says));

            Assert.Equal(Enumerable.Range(1, 3).Select(at => $"<article data-card=\"{at}\"><p>{says[..^1]}</p></article>"), CardsOf(page));
            Assert.DoesNotContain("class=\"explained\"", page, StringComparison.Ordinal);
            Assert.Empty(RepeatedSentences.Past(page));
            Assert.Equal(ListOf(2, says), Explained.Once(ListOf(2, says)));
        });

        Assert.Empty(RepeatedSentences.Past(Explained.Once(ListOf(3, "Closed under its stop, and the night's run sold it."))));

        // What follows one in its line is set apart, and the line reads as a label to its end.
        Assert.All(
            CardsOf(Explained.Once(ListOf(3, "Buys at the next open, at whatever price it opens. Tonight's close was $50.00."))),
            card => Assert.Contains("<p>Buys at the next open, at whatever price it opens · Tonight's close was $50.00</p>", card, StringComparison.Ordinal));
    }

    // A row's state said alike on many rows reads as a label: the notebook's lines on What the AI stock picker learns and on the
    // researcher's week, which the Sunday sweep of 20 Dec found said four and five times, and the scheduler's line of each task that
    // is off on Run.
    [Fact]
    public void ARowsStateSaidAlikeOnManyRowsReadsAsALabel()
    {
        foreach (var says in new[] { "Not tested: the notebook holds this line already.", "Already in the notebook, so not tested again.", "Not tested: past the cap of 3 rules an index a run.", "Next run: None while it is off." })
        {
            var page = Explained.Once(ListOf(5, says));

            Assert.Empty(RepeatedSentences.Past(page));
            Assert.Equal(5, Regex.Count(page, Regex.Escape(says[..^1]) + "</p>"));
        }
    }

    // Three waiting cards that name no ex-dividend date ahead: on a later night's page none was held or the one held has passed, and
    // on the night's own none is declared or kept. Each says so of its own stock as a label, and their list says once, at its
    // top, that one may still come.
    [Theory]
    [InlineData("none", "The night of 4 Nov held no ex-dividend date for it, declared or estimated")]
    [InlineData("passed", "Its ex-dividend date of 10 Nov has passed, and this card holds no later one")]
    [InlineData("unread", "No ex-dividend date is declared for the days the calendar is asked for, and none of the company's is stored to estimate one from")]
    public void CardsThatNameNoExDividendDateAheadSayOnceThatOneMayStillCome(string holds, string fact)
    {
        const string Says = "An ex-dividend date inside the trade is not ruled out.";

        var waits = DcxWaits();
        var none = waits with { Hits = waits.Hits! with { DividendDate = null, DividendUnread = holds == "unread" } };
        var card = holds switch
        {
            "none" => none.DrawnAt(new DateOnly(2026, 11, 11), 101m),
            "passed" => waits.DrawnAt(new DateOnly(2026, 11, 11), 101m),
            _ => none,
        };

        var page = WebUtility.HtmlDecode(PageWords.Sent(ListOf(3, new MarkRenderer().DecisionCard(card))));

        Assert.Equal(1, Regex.Count(page, Regex.Escape(Says)));
        Assert.Equal(3, Regex.Count(page, Regex.Escape(fact) + "<span class=\"hit-why\"><span class=\"tipped\" tabindex=\"0\" data-explains aria-describedby=\"said-[0-9a-f]{10}\">One may still come</span></span>"));
        Assert.DoesNotContain(RepeatedSentences.Past(page), said => said.ToString().Contains("ex-dividend", StringComparison.Ordinal));
    }

    // The sentence the hard rule asks of a pick's card, in each wording the pages draw, stands whole on every card, beside a fact and
    // an explanation each of them repeats, and is no finding however many cards a page holds.
    [Fact]
    public void EveryCardStillSaysItsRecordIsTheRulesAndNotTheStocksChance()
    {
        string[] wordings = [MarkRenderer.NotTheStocksChance, MarkRenderer.RecordIsTheRules, MarkRenderer.RecordNote, FillOdds.Caveat, CardSimilar.Heading("S&P 500")];

        Assert.All(wordings, wording =>
        {
            var says = $"Past cases like it reached the take-profit 63% of the time. {WebUtility.HtmlEncode(wording)} These advise and never remove a pick.";
            var page = PageWords.Sent(ListOf(9, says));
            var cards = CardsOf(page);

            Assert.Equal(9, cards.Length);
            Assert.All(cards, card => Assert.Equal(1, Regex.Count(WebUtility.HtmlDecode(card), Regex.Escape(RepeatedSentences.OnEachCard))));
            Assert.All(cards, card => Assert.Contains("data-explains", card, StringComparison.Ordinal));
            Assert.Empty(RepeatedSentences.Past(page));
        });
    }

    [Fact]
    public void ThreeOfASentenceAreAFindingAndTwoOrAShortOneOrALabelAreNone()
    {
        const string Says = "This one explains itself.";

        Assert.Equal(RepeatedSentences.Length, Says.Length);
        Assert.Equal([(Says, 3)], RepeatedSentences.Past(ListOf(3, Says)));
        Assert.Equal([(Says, 3)], RepeatedSentences.Past(ListOf(3, "Was it? " + Says + " Then more")));
        Assert.Equal([(Says, 3)], RepeatedSentences.Past(ListOf(3, "This <b>one</b>\n  explains&#32;itself.")));
        Assert.Empty(RepeatedSentences.Past(ListOf(2, Says)));
        Assert.Empty(RepeatedSentences.Past(ListOf(3, Says.Replace("itself", "itsel", StringComparison.Ordinal))));

        // No full stop, the point of a figure, a company's, a person's and an initial's end no sentence.
        Assert.All(
            ["This one explains itself, at length", "The close it was bought at: $50.25", "Palantir Technologies Inc.", "VP, General Counsel and Sec.", "Camposano Robert Anthony Jr.", "Silver Lake Group, L.L.C."],
            words => Assert.Empty(RepeatedSentences.Past(ListOf(3, words))));
        Assert.Equal([("Palantir Technologies Inc. fell.", 3)], RepeatedSentences.Past(ListOf(3, "Palantir Technologies Inc. fell.")));

        // A column's heading, a fold's summary, a button, a menu's choice, words someone else wrote and a hover's are none.
        Assert.All(
            new[] { "th", "summary", "button", "label", "option", "desc" }.Select(name => $"<{name}>{Says}</{name}>").Concat([$"<span data-as-filed>{Says}</span>", $"<span data-explains>{Says}</span>", $"<span role=\"tooltip\">{Says}</span>", $"<div class=\"written-section\"><p>{Says}</p></div>"]),
            words => Assert.Empty(RepeatedSentences.Past(ListOf(3, words))));
    }

    [Fact]
    public async Task TheSweepFindsASentenceSaidThreeTimesWhereItWasPlantedAndEveryHoverOfANightsPagesIsSaidAtItsTop()
    {
        const string Says = "A planted sentence explains the same thing on each card.";
        var pages = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) =>
        {
            pages[route] = body;

            return Task.FromResult((status, route switch
            {
                "/screens/paper/orders?universe=400" => body + ListOf(3, Says),
                "/screens/paper/accounts?universe=600" => body + ListOf(2, Says),
                _ => body,
            }));
        });

        Assert.Equal(
            [("Paper trading's orders (#/paper/orders?universe=400)", $"it says \"{Says}\" 3 times, where its list says it once with the same words behind a hover at each card")],
            sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Said).Select(finding => (finding.Page, finding.Words)).ToArray());

        // Each page's hovers point at an explanation its top says, and each a top says is pointed at from two cards or more.
        var held = pages.Where(page => page.Value.Contains("data-explained=", StringComparison.Ordinal)).ToArray();

        Assert.True(held.Length >= 5, $"{held.Length} pages say an explanation at a top");
        Assert.All(held, page =>
        {
            var said = Regex.Matches(page.Value, "<dd id=\"(said-[0-9a-f]{10})\">").Select(one => one.Groups[1].Value).ToArray();
            var pointed = Regex.Matches(page.Value, "data-explains aria-describedby=\"(said-[0-9a-f]{10})\"").Select(one => one.Groups[1].Value).GroupBy(id => id).ToDictionary(id => id.Key, id => id.Count());

            Assert.Equal(said.Order(), pointed.Keys.Order());
            Assert.All(pointed.Values, count => Assert.True(count >= Explained.Cards));
        });
    }
}
