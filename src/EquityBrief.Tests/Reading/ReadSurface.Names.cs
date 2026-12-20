using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From 26.2 each strategy has one name on every page: the names and every word a writer stores for one worked by hand, the step
// that puts them as a page leaves, every page of a constructed night drawn with them, and the sweep's two checks shown to find
// an old name and a heading apart from its menu entry.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
public partial class ReadSurface
{
    // The operator's eight names, the older rule's, and the AI stock picker's early account's.
    static readonly (string Family, string Name)[] NamesByHand =
    [
        ("pullback", "Bounce in an uptrend"),
        ("breakout", "Breakout"),
        ("drift", "Strong earnings"),
        ("dip", "Short-term dip"),
        ("improving", "Fundamentals"),
        ("heavyweight", "Sector heavyweights"),
        ("quality", "Quality at a fair price"),
        ("partner", "Statistics only, no AI"),
        ("fundamentals", "Fundamentals, the earlier rule"),
        ("across", "The first picker, all 1,500 stocks"),
    ];

    static string NameByHand(string family) => NamesByHand.Single(one => one.Family == (family == LeaderRule.Name ? "pullback" : family)).Name;

    [Fact]
    public void EachStrategyHasTheNameGivenItAndNoTwoShareOne()
    {
        Assert.Equal(NamesByHand, StrategyNames.All);
        Assert.Equal(10, StrategyNames.All.Select(one => one.Name).Distinct(StringComparer.Ordinal).Count());

        foreach (var (family, name) in NamesByHand)
        {
            Assert.Equal(name, StrategyNames.Of(family));
            Assert.Equal(name, MarkRenderer.FamilyName(family));
            Assert.Equal(name, StrategyNames.Read(name));
        }

        // The sector leaders were a variant of the pullback's starting point, and a word of no strategy stands as it is.
        Assert.Equal("Bounce in an uptrend", StrategyNames.Of(LeaderRule.Name));
        Assert.Equal("another", StrategyNames.Of("another"));
        Assert.Equal("Breakout's", StrategyNames.Owning("breakout"));
        Assert.Equal("Sector heavyweights'", StrategyNames.Owning("heavyweight"));
    }

    // Every word a writer stores for a strategy, each with the strategy it is of: the families' labels and headings the cards and
    // the register keep, the words the order changes name an account by, and the words the improvement loop writes an idea in.
    [Fact]
    public void EveryWordAWriterStoresForAStrategyReadsAsItsOneName()
    {
        var stored = new List<(string Family, string Words, string Reads)>();

        foreach (var words in SetupFamilies.OnEveryIndex.Append(SetupFamilies.Dips).Concat(SetupFamilies.Former).Select(family => (family.Name, family.Label, family.Heading))
            .Append((SetupFamilies.SectorHeavyweights.Name, SetupFamilies.SectorHeavyweights.Label, SetupFamilies.SectorHeavyweights.Heading)))
        {
            stored.Add((words.Name, words.Label, NameByHand(words.Name)));
            stored.Add((words.Name, words.Heading, NameByHand(words.Name)));
        }

        foreach (var (family, words) in SetupNames.Short)
        {
            stored.Add((family, words, NameByHand(family)));

            foreach (var index in new[] { "S&P 500", "S&P 400", "S&P 600" })
            {
                stored.Add((family, SetupNames.WhoOf(family, index), NameByHand(family) + " on the " + index));
            }
        }

        foreach (var family in new[] { "pullback", "breakout", "drift", "dip" })
        {
            stored.Add((family, IdeaGrammar.FamilyWords(family), NameByHand(family)));
        }

        stored.Add((ImprovingRule.Name, ImprovingRule.Label, NameByHand("improving")));
        stored.Add((QualityRule.Name, QualityRule.Label, NameByHand("quality")));
        stored.Add((StrategyNames.Partner, PartnerPicks.AccountName, NameByHand("partner")));
        stored.Add((StrategyNames.Partner, OrderChanges.PartnerWhoOn("S&P 500"), NameByHand("partner") + ", kept on paper to compare, on the S&P 500"));

        // The names a page gave the picker's early account, which no writer stores.
        stored.Add((StrategyNames.FirstPicker, "Version 1, all 1,500 stocks", NameByHand("across")));
        stored.Add((StrategyNames.FirstPicker, "The earlier version, version 1, across all 1,500 stocks", NameByHand("across")));

        // Nothing is read over an empty list: the eight the order changes name, the six the setups' list keeps and the rest.
        Assert.Equal(8, SetupNames.Short.Count);
        Assert.True(stored.Count >= 50, $"{stored.Count} stored words");
        Assert.Equal(NamesByHand.Select(one => one.Family).Order(StringComparer.Ordinal), stored.Select(one => one.Family == LeaderRule.Name ? "pullback" : one.Family).Distinct().Order(StringComparer.Ordinal));

        foreach (var (family, words, reads) in stored)
        {
            Assert.True(StrategyNames.Read(words) == reads, $"{family}'s \"{words}\" reads as \"{StrategyNames.Read(words)}\" and not \"{reads}\"");
        }
    }

    // The words about a strategy in a sentence, and the sentences about a price that use the same words and name none.
    [Theory]
    [InlineData("Placed 30 Nov by pullback", "Placed 30 Nov by Bounce in an uptrend")]
    [InlineData("The drift rule's record", "The Strong earnings rule's record")]
    [InlineData("for the drift, breakout and pullback on each index.", "for Strong earnings, Breakout and Bounce in an uptrend on each index.")]
    [InlineData("New high on the S&P 400", "Breakout on the S&P 400")]
    [InlineData("The pullback's stop", "Bounce in an uptrend's stop")]
    [InlineData("Strong earnings's 12 newest settled setups", "Strong earnings' 12 newest settled setups")]
    [InlineData("The first picker, all 1,500 stocks's trades", "The first picker, all 1,500 stocks' trades")]
    [InlineData("holds it under Short dips in an uptrend", "holds it under Short-term dip")]
    [InlineData("no stop under the buy stored: dip CVX, pullback FLT", "no stop under the buy stored: Short-term dip CVX, Bounce in an uptrend FLT")]
    [InlineData("New high of 52.10 on 12 Nov", "New high of 52.10 on 12 Nov")]
    [InlineData("It closed at a new high on heavy volume.", "It closed at a new high on heavy volume.")]
    [InlineData("A price that pulls back to its support", "A price that pulls back to its support")]
    [InlineData("The quality of its earnings", "The quality of its earnings")]
    [InlineData("Its business is improving.", "Its business is improving.")]
    public void AStoredSentenceNamesItsStrategyByItsOneNameAndASentenceAboutAPriceStands(string stored, string reads)
    {
        Assert.Equal(reads, StrategyNames.Read(stored));
        Assert.Equal(reads, StrategyNames.Read(reads));
    }

    // What the step puts and what it passes over, over one page worked by hand.
    [Fact]
    public void APageIsSentWithItsTextAndItsHoversPutAndItsMarksItsScriptsAndWhatOthersWroteAsTheyStand()
    {
        const string Composed =
            "<section data-family=\"drift\" class=\"earnings-drift\" title=\"Earnings drift &amp; more\"><h2>Earnings drift</h2>"
            + "<a href=\"#/x?who=New high\" aria-label=\"New high\">New high</a><p>AT&amp;T &middot; kept</p>"
            + "<script>var s='Earnings drift';</script><style>.a::after{content:'Earnings drift'}</style>"
            + "<textarea>Earnings drift</textarea><input placeholder=\"Earnings drift\" value=\"Earnings drift\">"
            + "<td data-as-filed>Earnings drift <b>Pullbacks</b></td><div class=\"card written-section\"><div>Earnings drift</div><p>Pullbacks</p></div>"
            + "<p class=\"lead-line\" data-written=\"model\">Earnings drift</p><p>Pullbacks</p><!-- Earnings drift --></section>";
        const string Sent =
            "<section data-family=\"drift\" class=\"earnings-drift\" title=\"Strong earnings &amp; more\"><h2>Strong earnings</h2>"
            + "<a href=\"#/x?who=New high\" aria-label=\"Breakout\">Breakout</a><p>AT&amp;T &middot; kept</p>"
            + "<script>var s='Earnings drift';</script><style>.a::after{content:'Earnings drift'}</style>"
            + "<textarea>Earnings drift</textarea><input placeholder=\"Strong earnings\" value=\"Earnings drift\">"
            + "<td data-as-filed>Earnings drift <b>Pullbacks</b></td><div class=\"card written-section\"><div>Earnings drift</div><p>Pullbacks</p></div>"
            + "<p class=\"lead-line\" data-written=\"model\">Earnings drift</p><p>Bounce in an uptrend</p><!-- Earnings drift --></section>";

        Assert.Equal(Sent, PageWords.Sent(Composed));
        Assert.Equal(Sent, PageWords.Sent(Sent));
        Assert.Empty(PageWords.ReadOf(Sent).Apart);
        Assert.Equal(6, PageWords.ReadOf(Composed).Apart.Count);
        Assert.All(PageWords.ReadOf(Composed).Apart, one => Assert.Equal(PageWords.Of.Name, one.Of));

        // A list of data leaves as it stands, and a page of any other kind is put.
        var sent = new SentPage(PageWords.Sent);
        var page = System.Text.Encoding.UTF8.GetBytes(Composed);

        Assert.Equal(Sent, System.Text.Encoding.UTF8.GetString(sent.Of(page, "text/html; charset=utf-8")));
        Assert.Same(page, sent.Of(page, "application/json; charset=utf-8"));
        Assert.Same(page, sent.Of(page, null));
    }

    // What a model or the operator wrote is drawn as written wherever a page draws it, whatever strategy's words, date or amount it
    // uses, and the sweep finds nothing in it; the same words of the page's own are put and, left as they were, found.
    [Fact]
    public void ASentenceAModelOrTheOperatorWroteStandsAsWritten()
    {
        const string Wrote = "The partner of the company paid 5 dollars on 2026-12-03, and Pullbacks to support have held.";
        var written = $"<p>Why: {ReaderText.AsWritten(Wrote)}</p>";
        var said = PageWords.Sent($"<p>Why: {Wrote}</p>");

        Assert.Equal(written, PageWords.Sent(written));
        Assert.Empty(SiteSweep.WordsApart(written));
        // A release quoted point by point stands whole, each point inside the list marked.
        var quoted = $"<ul{ReaderText.AsFiledMark}><li>{Wrote}</li><li class=\"beneath\">{Wrote}</li></ul>";

        Assert.Equal(quoted, PageWords.Sent(quoted));
        Assert.Empty(SiteSweep.WordsApart(quoted));
        Assert.Contains("on 3 Dec 2026, and Bounce in an uptrend", said, StringComparison.Ordinal);
        Assert.Equal(
            [SiteSweepResult.Dates, SiteSweepResult.Names, SiteSweepResult.Prices],
            SiteSweep.WordsApart($"<p>Why: {Wrote}</p>").Select(one => one.Kind).Distinct().Order(StringComparer.Ordinal));
        Assert.Contains(SiteSweep.WordsApart(said), one => one.Kind == SiteSweepResult.Names && one.Words.Contains("The partner", StringComparison.Ordinal));
    }

    // The swept night with the Fundamentals family's rows beside the earlier rule's, and a ledger year of each.
    static TemporaryStore NamesNight() => SweptNight(store =>
    {
        ImprovingNightOn(store);
        LedgerYearRow(store, "fundamentals", 2026, 12, 3, 12, 2, 4, "0.3", "0.05", "-1,-0.5,0,0.2,0.4,0.6,0.8,1,1.2,1.5");
        LedgerYearRow(store, "improving", 2026, 9, 2, 9, 1, 3, "0.2", "0.04", "-1,-0.5,0,0.2,0.4,0.6,0.8,1,1.2,1.5");
    });

    static string DrawnText(string html) => WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, "<(script|style)\\b.*?</\\1>", string.Empty, RegexOptions.Singleline), "<[^>]*>", " "));

    // Every page of the constructed night names each strategy it draws by one of the nine and holds no other name for one, the
    // Ledger and Run holding the two Fundamentals rows apart, and each page the menu opens is headed with its entry's words.
    // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
    [Fact]
    public async Task EveryPageNamesEachStrategyByItsOneNameAndEachPageTheMenuOpensIsHeadedWithItsWords()
    {
        using var store = NamesNight();

        var sweep = await SweepAsync(store);
        var pages = sweep.Pages.Where(page => page.Status == 200).ToArray();
        var apart = pages.SelectMany(page => SiteSweep.WordsApart(page.Html).Select(one => page.Address + ": " + one.Kind + ": " + one.Words)).ToArray();

        Assert.True(pages.Length > 200, $"{pages.Length} pages");
        Assert.True(apart.Length == 0, apart.Length + " old names, stored dates and bare prices:\n" + string.Join("\n", apart.Take(60)));
        Assert.DoesNotContain(sweep.Findings, finding => finding.Kind is SiteSweepResult.Names or SiteSweepResult.Dates or SiteSweepResult.Prices);

        // The pages hold the forms the two checks are over, a time of day in New York and a loss among them.
        var drawn = string.Join("\n", pages.Select(page => DrawnText(page.Html)));

        var (dates, times, prices, losses) = (Regex.Count(drawn, @"\b\d{1,2} [A-Z][a-z]{2} 20\d\d\b"), Regex.Count(drawn, @"\b\d{1,2}:\d\d [ap]m ET\b"), Regex.Count(drawn, @"\$\d[\d,]*\.\d\d\b"), Regex.Count(drawn, @"-\$\d"));

        Assert.True(dates > 1000 && times > 10 && prices > 500 && losses > 10, $"{dates} dates, {times} times, {prices} prices and {losses} losses");

        // A page holding a strategy's rows says its name.
        var held = 0;

        foreach (var page in pages)
        {
            var text = DrawnText(page.Html);

            foreach (var family in Regex.Matches(page.Html, "data-family=\"(?<family>[a-z]+)\"").Select(match => match.Groups["family"].Value).Distinct().Where(family => NamesByHand.Any(one => one.Family == family)))
            {
                held++;
                Assert.True(text.Contains(NameByHand(family), StringComparison.Ordinal), $"{page.Address} holds {family}'s rows and says \"{NameByHand(family)}\" nowhere");
            }
        }

        Assert.True(held > 100, $"{held} strategies held");

        // Run on the S&P 400 and the Ledger hold today's Fundamentals strategy and the earlier rule, each by its own name.
        var run = pages.Single(page => page.Address == SinglePageApp.RunRoute + "?universe=400").Html;

        Assert.Matches("<tr data-family=\"fundamentals\"[^>]*><td class=\"setup\">Fundamentals, the earlier rule</td>", run);
        Assert.Matches("<tr data-family=\"improving\" data-state=\"provisional\"[^>]*data-trades=\"2\" data-open=\"1\" data-finished=\"0\"><td class=\"setup\">Fundamentals</td>", run);

        var ledger = DrawnText(pages.First(page => page.Address.StartsWith(SiteCopy.Canonical(SinglePageApp.LedgerRoute), StringComparison.Ordinal)).Html);

        Assert.Contains("Fundamentals, the earlier rule", ledger, StringComparison.Ordinal);
        Assert.Matches("Fundamentals(?!, the earlier rule)", ledger);

        // The menu's every entry was opened, the two parts of This month among them, and each is headed with its words.
        var menu = SiteSweep.MenuEntries(await ShellOf(store));

        Assert.True(menu.Count >= 25, $"{menu.Count} entries");
        Assert.Contains(menu, entry => entry.Words == SinglePageApp.DecisionsEntry);
        Assert.Contains(menu, entry => entry.Words == SinglePageApp.AlarmEntry);

        foreach (var (address, words) in menu)
        {
            var opened = Assert.Single(sweep.Pages, page => page.Address == address);

            Assert.True(opened.Status == 200 && SiteSweep.HeadingApart(opened, menu) is null, $"{words} at {address}: {opened.Status}, {SiteSweep.HeadingApart(opened, menu)}");
        }
    }

    // Every page that draws the picker's early account, on the night it picked and on a later one, with a paper version that is
    // version 1 beside it: the account reads its one name, and version 1 is the paper version's alone.
    // see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
    [Fact]
    public async Task ThePickersEarlyAccountReadsItsOneNameOnEveryPageThatDrawsItAndNoOtherAccountIsVersionOne()
    {
        const string Name = "The first picker, all 1,500 stocks";

        using var store = AcrossStore(ownNights: true);

        store.Execute("INSERT INTO picker_version (index_code, made, rule_line, cuts, parent_id, made_from, notebook_id, made_on, run_id, written_at) VALUES ('GSPC', 1, NULL, NULL, NULL, 'past cases', NULL, '2026-11-20', 'r', '2026-11-20T13:00:00Z');");
        store.Execute("INSERT INTO picker_version_event (index_code, made, standing, from_session, why, written_at) VALUES ('GSPC', 1, 'paper', '2026-11-20', 'made', '2026-11-20T13:00:00Z');");

        using var host = new Host(store.Root);
        using var client = host.CreateClient();
        var numbered = 0;

        foreach (var universe in Universes.Offered)
        {
            foreach (var (page, least) in new[]
            {
                ("/screens/judge", 4), ("/screens/judge/2026-11-20", 6), ("/screens/judge-trades", 2), ("/screens/judge-trades?account=across", 3),
                ("/screens/judge-nights", 1), ("/screens/judge-nights?account=across", 1),
            })
            {
                var html = await client.GetStringAsync(page + (page.Contains('?') ? "&" : "?") + "universe=" + universe.Word);
                var said = DrawnText(html) + " " + string.Join(" | ", Regex.Matches(html, "(?:title|aria-label)=\"([^\"]*)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)));

                Assert.True(Regex.Matches(said, Regex.Escape(Name)).Count >= least, $"{page} on {universe.Name} says it {Regex.Matches(said, Regex.Escape(Name)).Count} times");
                Assert.DoesNotContain("earlier version, version", said, StringComparison.Ordinal);

                foreach (Match one in Regex.Matches(said, "\\b[Vv]ersion 1\\b(?<after>.{0,30})"))
                {
                    numbered++;
                    Assert.StartsWith(", kept on paper to compare", one.Groups["after"].Value, StringComparison.Ordinal);
                }
            }
        }

        // The paper version is on the S&P 500's page, so version 1 was there to be told apart.
        Assert.True(numbered >= 1, "no page drew the paper version");
    }

    static async Task<string> ShellOf(TemporaryStore store)
    {
        using var host = new Host(store.Root, asSent: true);
        using var client = host.CreateClient();

        return await client.GetStringAsync("/");
    }

    // A stored name drawn as stored, a page called Tonight, the model without AI called the partner and a heading apart from its
    // menu entry, each planted in what the surface answers and each found where it was planted and nowhere else; a report's own
    // sentence naming a company's partner is none of them.
    [Fact]
    public async Task TheSweepFindsAnOldNameAPageCalledTonightAndAHeadingApartFromItsMenuEntry()
    {
        using var store = SweptNight();

        var sweep = await SweepAsync(store, (route, status, body) => Task.FromResult((status, route switch
        {
            "/screens/paper/orders?universe=400" => body + "<p>Placed by New high</p>",
            "/screens/paper/accounts?universe=400" => body + "<a href=\"#/plans\">Tonight</a>",
            "/screens/paper/orders?universe=600" => body + "<p>What the partner bought</p>",
            "/screens/paper/accounts?universe=600" => body + "<section class=\"written-section\"><p>The deal ended because the partner failed to raise the money, and on Tonight its host said so.</p></section>",
            "/screens/judge-trades?universe=400" => body + "<p>Version 1, all 1,500 stocks</p>",
            "/screens/judge-trades?universe=600" => body + "<p>Bought by version 1 of the AI stock picker (paper only)</p><p>Revision 2's fixed-5 variant</p>",
            "/screens/paper/closed?universe=600" => body + "<p>Sold by AI picker version 1 at its stop</p>",
            "/screens/queue" => body.Replace(SinglePageApp.QueueEntry, "Report list", StringComparison.Ordinal),
            _ => body,
        })));

        var names = sweep.Findings.Where(finding => finding.Kind == SiteSweepResult.Names).ToArray();

        Assert.Equal(8, names.Length);
        Assert.Contains(names, finding => finding.Page.Contains("(#/paper/closed?universe=600)", StringComparison.Ordinal) && finding.Words.Contains("AI picker version 1", StringComparison.Ordinal));
        Assert.Contains(names, finding => finding.Page.Contains("(#/picker/trades?universe=600)", StringComparison.Ordinal) && finding.Words == "it draws \"Bought by version 1 of the AI stock picker (paper only)\", which every other page says as \"Bought by version 1, kept on paper to compare\"");
        Assert.Contains(names, finding => finding.Page.Contains("(#/picker/trades?universe=600)", StringComparison.Ordinal) && finding.Words.Contains("Revision 2's fixed-5", StringComparison.Ordinal) && finding.Words.EndsWith("each of the AI stock picker's accounts has one name, its versions never revisions", StringComparison.Ordinal));
        Assert.Contains(names, finding => finding.Page.Contains("(#/picker/trades?universe=400)", StringComparison.Ordinal) && finding.Words == "it draws \"Version 1, all 1,500 stocks\", which every other page says as \"The first picker, all 1,500 stocks\"");
        Assert.Contains(names, finding => finding.Page == "Paper trading's orders (#/paper/orders?universe=400)" && finding.Words == "it draws \"Placed by New high\", which every other page says as \"Placed by Breakout\"");
        Assert.Contains(names, finding => finding.Page == "Paper trading's accounts (#/paper/accounts?universe=400)" && finding.Words == "a link or a heading calls a page Tonight, and no page is called so");
        Assert.Contains(names, finding => finding.Page == "Paper trading's orders (#/paper/orders?universe=600)" && finding.Words.Contains("the partner", StringComparison.Ordinal) && finding.Words.Contains("Statistics only, no AI", StringComparison.Ordinal));
        Assert.Contains(names, finding => finding.Page.Contains("(#/queue)", StringComparison.Ordinal) && finding.Words.StartsWith("the menu opens it as \"Queue\", and it is headed \"", StringComparison.Ordinal));
    }

    // Run draws what a sweep found, and a name it quotes stands as the page drew it, where the same name in a finding of another
    // kind is put into the page's words.
    [Fact]
    public void RunDrawsAnOldNameAFindingQuotesAsThePageDrewIt()
    {
        SiteSweepFinding Of(string kind) => new("Paper trading's orders (#/paper/orders)", "S&P 400", string.Empty, kind, "it draws \"Placed by Short dips in an uptrend\"");

        var card = WebUtility.HtmlDecode(PageWords.Sent(MarkRenderer.SweepCard([new SiteSweepResult(new DateOnly(2026, 11, 27), new DateTimeOffset(2026, 11, 28, 5, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1204, 31877, [Of(SiteSweepResult.Names), Of(SiteSweepResult.States)])])));

        Assert.Contains("<li data-kind=\"name\" data-index=\"S&P 400\" data-as-quoted>Paper trading's orders, S&P 400: it draws \"Placed by Short dips in an uptrend\"", card, StringComparison.Ordinal);
        Assert.Contains("<li data-kind=\"state\" data-index=\"S&P 400\">Paper trading's orders, S&P 400: it draws \"Placed by Short-term dip\"", card, StringComparison.Ordinal);
    }

    // The read-only copy's leak check knows a needle both as it is registered and as a page sends it, and takes a strategy's one
    // name for no leak.
    // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
    [Fact]
    public void TheCopysLeakCheckFindsANeedleAsAPageSendsIt()
    {
        MethodNeedle[] needles = [new("a rule's name", "the S&P 400 drift rule at 5 days"), new("a setup's name", "Earnings drift")];

        Assert.Empty(SiteCopy.Leaks("a.html", "<p>Strong earnings, 5 trades</p>", needles));
        Assert.Single(SiteCopy.Leaks("a.html", "<p>the S&amp;P 400 drift rule at 5 days</p>", needles));
        Assert.Single(SiteCopy.Leaks("a.html", PageWords.Sent("<p>the S&amp;P 400 drift rule at 5 days</p>"), needles));
        Assert.Single(SiteCopy.Leaks("a.html", "<p>Earnings drift</p>", needles));
    }
}
