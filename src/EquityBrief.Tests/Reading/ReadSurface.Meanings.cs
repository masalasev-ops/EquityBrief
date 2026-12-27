using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Tests.Reading;

// read-surface, 26.5: a word's or a heading's meaning opens where it stands, from its page's own glossary or the heading's own
// sentence, and a heading runs no longer than its limit, the detail on the line beneath it.
public partial class ReadSurface
{
    // The marks a page's glossary puts on its words, over one page worked by hand: once a card, at the first place the word stands,
    // and never in a link, a button, a heading, a drawing or what someone else wrote.
    [Fact]
    public void AWordOfAPagesGlossaryTakesItsMeaningWhereItFirstStandsInEachCard()
    {
        var glossary = Meanings.List("dg", [("A stop", "The price it sells at to limit a loss."), ("Walked", "Followed day by day."), ("The stock's plan", "What to do.")]);
        const string Composed =
            "<section><h2>Every stop</h2><p>Its stop and its stop, walked. Nonstop.</p><p><a href=\"#/x\">stop</a> <button>stop</button> <span data-as-filed>stop</span></p>"
            + "<table><tr><th>Stop</th><th class=\"r\">Stop now</th></tr><tr><td>Not walked</td></tr></table><svg><text>stop</text></svg></section>"
            + "<section><p>Stops &amp; the stock&#39;s plan</p></section>";
        const string Sent =
            "<section><h2>Every stop</h2><p>Its <span class=\"tipped\" tabindex=\"0\" aria-describedby=\"means-a-stop\">stop</span> and its stop, <span class=\"tipped\" tabindex=\"0\" aria-describedby=\"means-walked\">walked</span>. Nonstop.</p>"
            + "<p><a href=\"#/x\">stop</a> <button>stop</button> <span data-as-filed>stop</span></p>"
            + "<table><tr><th class=\"tipped\" tabindex=\"0\" aria-describedby=\"means-a-stop\"><span class=\"th-t\">Stop</span></th><th class=\"r\">Stop now</th></tr><tr><td>Not walked</td></tr></table><svg><text>stop</text></svg></section>"
            + "<section><p><span class=\"tipped\" tabindex=\"0\" aria-describedby=\"means-a-stop\">Stops</span> &amp; the <span class=\"tipped\" tabindex=\"0\" aria-describedby=\"means-the-stock-s-plan\">stock&#39;s plan</span></p></section>";

        Assert.Equal(
            "<dl class=\"dg\" data-glossary><dt>A stop</dt><dd id=\"means-a-stop\">The price it sells at to limit a loss.</dd><dt>Walked</dt><dd id=\"means-walked\">Followed day by day.</dd><dt>The stock's plan</dt><dd id=\"means-the-stock-s-plan\">What to do.</dd></dl>",
            glossary);
        Assert.Equal(Sent + glossary, Meanings.Read(Composed + glossary));
        Assert.Equal(Sent + glossary, Meanings.Read(Sent + glossary));
        // A page with no glossary takes no mark.
        Assert.Equal(Composed, Meanings.Read(Composed));
    }

    // Every heading a page draws short, over the constructed night and the picker's pages: its meaning opens with the whole wording
    // it had, and each wording reads somewhere as the words it is known by.
    [Fact]
    public async Task AHeadingDrawnShortOpensWithItsWholeWording()
    {
        var drawn = new List<(string Shown, string Whole, string Says)>();

        foreach (var store in new[] { NamesNight(), PickerTabsStore() })
        {
            using (store)
            {
                drawn.AddRange((await SweepAsync(store)).Pages.Where(page => page.Status == 200).SelectMany(page => ShortHeadings(page.Html)));
            }
        }

        var shortened = drawn.Where(heading => heading.Says.StartsWith(heading.Whole, StringComparison.Ordinal)).Distinct().ToArray();

        // The seventeen the two constructed stores draw, Home's fund column on each index among them, each by its whole wording, a trade's cost the one opening on what it counts.
        Assert.Equal(
            [
                "Against the same plan on every stock", "Cost: its shares at the price it buys or bought at, before trading costs. A line beneath says what the buy cost to trade, which the profit or loss counts", "From 2019, against the index's stocks",
                "IJH, the S&P 400's fund, over the same days", "IJR, the S&P 600's fund, over the same days", "Its whole account, idle cash included, against the fund",
                "Long test, selling after a close", "Long test, selling during the day", "Median over the ordinary nights", "Paper record, selling after a close",
                "Paper record, selling during the day", "SPY, the S&P 500's fund, over the same days", "Sells at the close of a day that closes below",
                "Sells at the next open after a close below", "Stop: sells on a close below", "Take-profit: sells on a close at or above",
                "Takes profit after a close at or above",
            ],
            [.. shortened.Select(heading => heading.Whole).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
        Assert.All(shortened, heading => Assert.True(heading.Shown.Length <= Headings.Column, heading.Shown));
        // A heading past its limit is drawn short by this piece and by nothing else.
        Assert.All(drawn.Where(heading => heading.Whole.Length > Headings.Column), heading => Assert.StartsWith(heading.Whole, heading.Says, StringComparison.Ordinal));

        // The ones the Ledger and the open trades hold, word for word.
        Assert.Contains(shortened, heading => heading.Shown == "Take-profit" && heading.Whole.StartsWith("Take-profit", StringComparison.Ordinal));
    }

    // Each heading drawn by other words than its own, with those words, its own and what its meaning says.
    static IEnumerable<(string Shown, string Whole, string Says)> ShortHeadings(string html) =>
        Regex.Matches(html, "<th class=\"[^\"]*\\btipped\\b[^\"]*\" tabindex=\"0\" data-heading=\"(?<whole>[^\"]+)\"><span class=\"th-t\">(?<shown>[^<]+)</span><span class=\"head-tip\" role=\"tooltip\">(?<says>(?:[^<]|<span class=\"(?:gain|loss)\">[^<]*</span>)+)</span>")
            .Select(heading => (
                Shown: WebUtility.HtmlDecode(heading.Groups["shown"].Value),
                Whole: PageWords.Said(WebUtility.HtmlDecode(heading.Groups["whole"].Value)),
                Says: WebUtility.HtmlDecode(Regex.Replace(heading.Groups["says"].Value, "</?span[^>]*>", string.Empty))))
            .Where(heading => heading.Shown != heading.Whole);

    // A heading past its limit is parted where a sentence or a part of it ends, and the rest stands beneath it: nothing it said is
    // lost. One someone else wrote stands whole.
    [Theory]
    [InlineData(
        "<h3 class=\"x\">Quality at a fair price, version 2: did not pass the tester because it lost in 2 of the 4 spans of years</h3>",
        "<h3 class=\"x\">Quality at a fair price, version 2</h3><span class=\"head-more\">Did not pass the tester because it lost in 2 of the 4 spans of years</span>")]
    [InlineData(
        "<h2>Due at the run of 6 Feb 2027. Every version below was tested on its own and none has passed yet</h2>",
        "<h2>Due at the run of 6 Feb 2027</h2><span class=\"head-more\">Every version below was tested on its own and none has passed yet</span>")]
    [InlineData(
        "<h4>The close above its 50-day average, the volume under its own half-year mean and the sector rising</h4>",
        "<h4>The close above its 50-day average</h4><span class=\"head-more\">The volume under its own half-year mean and the sector rising</span>")]
    [InlineData(
        "<h4>Bounce in an uptrend in the top 3 sectors, top quarter of each, from version 5, its stop at the band <b>(retired)</b></h4>",
        "<h4>Bounce in an uptrend in the top 3 sectors, top quarter of each <b>(retired)</b></h4><span class=\"head-more\">From version 5, its stop at the band</span>")]
    [InlineData("<h2>Every order on the index</h2>", "<h2>Every order on the index</h2>")]
    [InlineData(
        "<h1 class=\"lead-line\" data-written=\"model\">The company sold its freight arm and raised its year, though its margins fell for a third quarter</h1>",
        "<h1 class=\"lead-line\" data-written=\"model\">The company sold its freight arm and raised its year, though its margins fell for a third quarter</h1>")]
    public void AHeadingPastItsLimitIsPartedAndTheRestStandsBeneathIt(string composed, string sent)
    {
        Assert.Equal(sent, Headings.Parted(composed));
        Assert.Equal(sent, Headings.Parted(sent));
        Assert.Empty(Headings.Past(sent).Pages);

        // A stock's own page opens on its company's name as a sentence reads it, so the longest one the indices hold stands inside the limit.
        var longest = EquityBrief.Api.Reading.NameScreen.Headline("Westinghouse Air Brake Technologies Corp", null, null, new EquityBrief.Core.Filter.MissedGate("trade", "reward", 0.1), null, null).Sentence;
        Assert.StartsWith("Westinghouse Air Brake Technologies is one step from qualifying tonight: ", longest, StringComparison.Ordinal);
        Assert.Empty(Headings.Past(Headings.Parted($"<h2>{longest}</h2>")).Pages);
    }

    // A long column heading and a long page heading planted in what the surface answers, each found where it was planted, at one
    // character past its limit and not at it, its meaning counted for nothing.
    [Fact]
    public async Task TheSweepFindsAColumnHeadingPastThirtyCharactersAndAPageHeadingPastEighty()
    {
        Assert.Equal((30, 80), (Headings.Column, Headings.Page));

        var column = new string('a', 15) + " " + new string('b', 14);
        var heading = new string('a', 40) + " " + new string('b', 39);

        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + $"<table><tr><th>{column}</th><th>{column}c</th></tr></table>",
            "/screens/paper/accounts?universe=400" => body + $"<h3>{heading}</h3><h3>{heading}c</h3>",
            "/screens/paper/orders?universe=600" => body + $"<table><tr><th class=\"tipped\"><span class=\"th-t\">Gain</span><span class=\"head-tip\" role=\"tooltip\">{heading}c</span></th><th data-as-filed>{column}c</th></tr></table>",
            _ => body,
        })));

        Assert.Equal(
            [
                ("Paper trading's accounts (#/paper/accounts?universe=400)", $"it draws the heading \"{heading}...\", past 80 characters"),
                ("Paper trading's orders (#/paper/orders?universe=400)", $"it heads a column \"{column}c\", past 30 characters"),
            ],
            sweep.Findings
                .Where(finding => finding.Kind == SiteSweepResult.Headings)
                .Select(finding => (finding.Page, finding.Words))
                .OrderBy(one => one.Page, StringComparer.Ordinal)
                .ToArray());
    }

    // The page and the read-only copy take one script, which opens a meaning under the pointer, at the keyboard's focus and by a
    // tap, shuts it on Escape, and draws a glossary's meaning from the glossary.
    [Fact]
    public void APageAndItsReadOnlyCopyOpenAMeaningByPointerByKeyAndByTap()
    {
        Assert.Contains(Meanings.Script, new SinglePageApp().Shell("EquityBrief"), StringComparison.Ordinal);

        Assert.Contains(Meanings.Script, SiteCopy.Shell(new DateOnly(2026, 10, 5), new Dictionary<string, string>()), StringComparison.Ordinal);
    }

    sealed record MeaningDrawn(string? Says, string? Heads, bool Inside);

    // Driven in a browser in both windows over a page whose glossary holds one word and whose table holds one heading drawn short:
    // neither says anything before it is pointed at; the pointer over the word and the focus on it draw the glossary's meaning
    // within the window, and leaving it shuts it; a tap holds it open while the pointer goes elsewhere, and the next tap or Escape
    // shuts it; and the heading opens its own whole wording by the focus and by a tap.
    [Fact]
    public async Task AMeaningOpensByPointerByKeyAndByTapInABrowser()
    {
        const string Driven = "(async () => {" + BarHand + """
              await until(() => document.querySelector('#screen .planted .tipped[aria-describedby]') !== null);
              const word = document.querySelector('#screen .planted span.tipped');
              const head = document.querySelector('#screen .planted th.tipped');
              const plain = document.querySelector('#screen .planted .plain');
              const shown = (node) => node !== null && getComputedStyle(node).display !== 'none';
              const read = () => {
                const box = document.getElementById('meaning');
                const own = head.querySelector('.head-tip');
                const at = shown(box) ? box.getBoundingClientRect() : shown(own) ? own.getBoundingClientRect() : null;
                return {
                  says: shown(box) ? box.textContent : null,
                  heads: shown(own) ? own.textContent : null,
                  inside: at === null || (at.left >= 0 && at.right <= innerWidth && at.top >= 0 && at.bottom <= innerHeight)
                };
              };
              const over = (node) => node.dispatchEvent(new MouseEvent('mouseover', { bubbles: true }));
              const tap = (node) => node.dispatchEvent(new MouseEvent('click', { bubbles: true }));
              const key = (node, name) => node.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true }));
              said.before = read();
              over(word); said.pointed = read();
              over(plain); said.left = read();
              word.focus(); said.focused = read();
              key(word, 'Escape'); said.escaped = read();
              tap(word); said.tapped = read();
              over(plain); said.held = read();
              tap(plain); said.shut = read();
              head.focus(); said.headed = read();
              key(head, 'Escape'); said.headShut = read();
              tap(head); over(plain); said.headTapped = read();
              tap(head); said.headAgain = read();
              return JSON.stringify(said);
            })()
            """;

        const string Means = "The price it sells at to limit a loss.";
        const string Wording = "Gain, per $1 risked, after costs.";

        var page = PageWords.Sent(
            "<section class=\"planted\"><p class=\"plain\">A stop stands under it.</p><table><tr>" + Meanings.Short("Gain", "Gain, per $1 risked, after costs") + "</tr></table>"
            + Meanings.List("dg", [("A stop", Means)]) + "</section>");

        using var store = SweptNight();
        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        await using var browser = await BarBrowserAsync(BarServed(client, path => path.StartsWith("/screens/queue", StringComparison.Ordinal) ? (200, "text/html; charset=utf-8", page) : null));

        foreach (var window in SiteCopy.Windows)
        {
            var said = JsonSerializer.Deserialize<Dictionary<string, MeaningDrawn>>(await browser.EvaluateAsync(BarOrigin + "/#/queue", window, Driven), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

            Assert.All(said, step => Assert.True(step.Value.Inside, $"{window}: {step.Key} stands outside the window"));
            Assert.Equal(
                new Dictionary<string, (string?, string?)>
                {
                    ["before"] = (null, null),
                    ["pointed"] = (Means, null),
                    ["left"] = (null, null),
                    ["focused"] = (Means, null),
                    ["escaped"] = (null, null),
                    ["tapped"] = (Means, null),
                    ["held"] = (Means, null),
                    ["shut"] = (null, null),
                    ["headed"] = (null, Wording),
                    ["headShut"] = (null, null),
                    ["headTapped"] = (null, Wording),
                    ["headAgain"] = (null, null),
                },
                said.ToDictionary(step => step.Key, step => (step.Value.Says, step.Value.Heads)));
        }
    }
}
