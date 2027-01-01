using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The older versions page over Strong earnings on the S&P 400 and 600, each index's version replaced on the evening of 5 January and
// left running beside the new one until the next morning: as it opens it names no version, a version picked draws its own trades and
// what they came to beside the fund, the index it shows is the one the bar's menu does, and the sweep finds a figure of it that does
// not add up and an older version drawn or named on any other page.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public partial class FixtureExpectations
{
    public partial class OrderNewsPages
    {
        // Each page's markup as the read surface sent it, by its address in the app.
        static async Task<IReadOnlyDictionary<string, string>> MarkupAt(TemporaryStore store, DateTimeOffset at, params string[] addresses)
        {
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates), asSent: true);
            using var client = host.CreateClient();
            var pages = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var address in addresses)
            {
                pages[address] = await client.GetStringAsync("/screens/" + address);
            }

            return pages;
        }

        // The night after each version left running beside the new one was stopped: the S&P 600's had bought DRIC at $49.00 on the 5th and
        // sold it at the $44.00 the 6th opened at, and the S&P 400's never bought the DRIB it waited for.
        static async Task<TemporaryStore> StoppedAfterRunningOn()
        {
            var store = await InFullFromTheFifth();

            foreach (var order in BoughtInFull)
            {
                LeftBeside(store, LiveRuleOf(order), 1, Day(OrderPickNight), new DateTimeOffset(2027, 1, 5, 22, 0, 5, TimeSpan.Zero));
            }

            await InFullListed(store);

            foreach (var (order, second) in BoughtInFull.Select((order, second) => (order, second)))
            {
                var (code, said) = await RegisterVerbAt(store, InNewYork(OrderSecondDay, 8, 0).AddSeconds(second), "--retire", RanOnAs(order), "--evidence", "the operator's word");

                Assert.True(code == 0, said);
            }

            TradedEach(store, OrderSecondDay, ticker => ticker switch { "DRIB" => 55.5m, "DRIC" => 44m, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });
            await ClosedThenWorked(store, OrderSecondDay);

            return store;
        }

        const string OlderOpened = "paper/older?universe=600";

        const string OlderPickedStrategy = "paper/older?universe=600&of=drift";

        const string OlderPickedVersion = "paper/older?universe=600&of=drift&version=1";

        const string OlderBoughtNothing = "paper/older?universe=400&of=drift&version=1";

        internal static string PickedIn(string page, string choice) =>
            WebUtility.HtmlDecode(Regex.Match(page, $"<select data-goto data-older-pick=\"{choice}\".*?<option value=\"([^\"]*)\" selected>", RegexOptions.Singleline).Groups[1].Value);

        [Fact]
        public async Task TheOlderVersionsPageNamesNoneUntilOneIsPickedAndThenDrawsItsOwnTradesAndTheirResult()
        {
            using var store = await StoppedAfterRunningOn();
            var pages = await MarkupAt(store, InNewYork(OrderSecondDay, 21, 30), OlderOpened, OlderPickedStrategy, OlderPickedVersion, OlderBoughtNothing, "paper/older?universe=600&of=drift&version=9", "paper/older?universe=600&of=nothing");

            // The two versions are made up for this store, so why each was stopped is written down nowhere, and that is all the check finds:
            // of the one that bought nothing too, which has no result to add up.
            Assert.All(pages, page => Assert.Equal(page.Key is OlderPickedVersion or OlderBoughtNothing ? StoryLacking : [], SiteSweep.OlderAdds(page.Value)));

            // As it opens: every strategy to pick from, the stopped ones apart, and not one version, result or trade.
            foreach (var nothing in new[] { pages[OlderOpened], pages["paper/older?universe=600&of=nothing"] })
            {
                Assert.Contains("data-older=\"none\"", nothing, StringComparison.Ordinal);
                Assert.Contains("Nothing is shown until you pick a strategy, and then a version or a test.", nothing, StringComparison.Ordinal);
                Assert.Contains("<select disabled aria-label=\"Version\"><option>Choose a strategy first</option></select>", nothing, StringComparison.Ordinal);
                Assert.DoesNotMatch("Revision [0-9]|Closed experiment</span>|data-older-(?:now|row)|DRI[BC]", nothing);
                Assert.Matches("<optgroup label=\"Running today\">(?:(?!</optgroup>).)*Strong earnings</option>.*</optgroup><optgroup label=\"Stopped\">(?:(?!</optgroup>).)*The AI stock picker's fixed-5 account</option></optgroup>", WebUtility.HtmlDecode(nothing));
            }

            // A strategy picked names its versions, the running one never among them, and draws none; a number it has none of draws none.
            foreach (var picked in new[] { pages[OlderPickedStrategy], pages["paper/older?universe=600&of=drift&version=9"] })
            {
                Assert.Equal(["Revision 1"], Regex.Matches(picked, ">(Revision [0-9]+), ").Select(one => one.Groups[1].Value));
                Assert.DoesNotMatch("Closed experiment</span>|data-older-(?:now|row)|DRI[BC]", picked);
            }

            // The S&P 600's: 204 DRIC at $49.00, $9,996, a tenth of its $100,000, sold $5.00 a share lower, $1,020, and the published
            // 0.129% of its price a company of no stated size costs to trade, 6.3 cents a share, $12.92.
            var drawn = pages[OlderPickedVersion];
            var said = TextOf(drawn);

            decimal Figure(string name)
            {
                var stated = Regex.Match(drawn, $"data-older-{name}=\"(-?[0-9.]+)\"");

                Assert.True(stated.Success, $"it says nothing of what it {name}: {said}");

                return decimal.Parse(stated.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }

            Assert.Equal((100_000m, 98_967m, -1_033m), (Figure("started"), decimal.Round(Figure("now")), decimal.Round(Figure("made"))));
            Assert.Contains("Closed experiment", said, StringComparison.Ordinal);
            Assert.Contains("It ended down $1,033", said, StringComparison.Ordinal);
            Assert.Contains("204", said, StringComparison.Ordinal);
            Assert.Contains("Closed because its version was replaced, sold at the open", said, StringComparison.Ordinal);
            Assert.Contains("Revision 2, from 5 Jan 2027", said, StringComparison.Ordinal);
            Assert.Contains("Its settings then ran on beside the new version to 5 Jan 2027, so the two could be compared.", said, StringComparison.Ordinal);
            Assert.Equal(["DRIC"], Regex.Matches(drawn, "data-older-row=\"[a-z]+\" data-ticker=\"([A-Z]+)\"").Select(row => row.Groups[1].Value));
            Assert.DoesNotContain("DRIB", said, StringComparison.Ordinal);

            // Its one order stands stored under both of its names, cancelled under the first and bought under the second, and is read once.
            Assert.DoesNotContain("still waiting", said, StringComparison.Ordinal);
            Assert.DoesNotContain("bought nothing", said, StringComparison.Ordinal);

            // The S&P 400's bought nothing, so it has no result, and the order it left waiting was cancelled.
            var none = TextOf(pages[OlderBoughtNothing]);

            Assert.Contains("It bought nothing", none, StringComparison.Ordinal);
            Assert.Contains("1 of its orders was still waiting when it was replaced, DRIB. It was cancelled.", none, StringComparison.Ordinal);
            Assert.DoesNotContain("data-older-row", pages[OlderBoughtNothing], StringComparison.Ordinal);
        }

        // On each index, with no strategy picked and with one: the page's own choice and the bar's menu name one index, and another
        // picked in either opens one page, which shows it in both with the strategy kept and no version.
        [Fact]
        public async Task TheOlderVersionsPageAndTheMenuAboveItAlwaysShowOneIndex()
        {
            using var store = await StoppedAfterRunningOn();
            var pages = await MarkupAt(
                store, InNewYork(OrderSecondDay, 21, 30),
                [.. Universes.Offered.SelectMany(index => new[] { string.Empty, "&of=drift", "&of=drift&version=1" }.Select(picked => $"paper/older?universe={index.Word}{picked}"))]);

            foreach (var (address, page) in pages)
            {
                var asked = Universes.Offered.Single(index => address.Contains("universe=" + index.Word, StringComparison.Ordinal));
                var bar = Regex.Match(page, "<span class=\"page-index\" data-page-index=\"([0-9]*)\" data-index-route=\"([^\"]*)\"");
                var kept = address.Contains("of=drift", StringComparison.Ordinal) ? DriftRule.Name : null;

                Assert.Equal(asked.Word, bar.Groups[1].Value);
                Assert.Equal(SinglePageApp.OlderAddress(asked, kept), PickedIn(page, "index"));

                var offered = Regex.Matches(Regex.Match(page, "<select data-goto data-older-pick=\"index\".*?</select>", RegexOptions.Singleline).Value, "<option value=\"([^\"]*)\"").Select(option => SiteCopy.Canonical(WebUtility.HtmlDecode(option.Groups[1].Value)));

                Assert.Equal(Universes.Offered.Select(index => SiteCopy.Canonical(SiteSweep.OnIndex(WebUtility.HtmlDecode(bar.Groups[2].Value), index))), offered);
                Assert.All(offered, option => Assert.DoesNotContain("version=", option, StringComparison.Ordinal));
            }
        }

        // Every other page of the two indexes on that night draws nothing of either version and names neither, and each of these planted
        // on one is found: a trade of the version replaced, of a strategy stopped and of the fixed 5, a row of a revision that runs no
        // more, a link to one, and the words a page would name one by. A log of the night may name what it ran.
        [Fact]
        public async Task TheSweepFindsAnOlderVersionDrawnOrNamedOnAnyOtherPage()
        {
            using var store = await StoppedAfterRunningOn();
            var at = InNewYork(OrderSecondDay, 21, 30);
            var rule = SiteSweep.OlderRule.Of(await new Data.PaperReads(store.DatabaseFile).RegisteredCandidatesAsync(), at);
            var pages = await MarkupAt(store, at, [.. OfTheTwoIndexes, "chart/DRIC?universe=600"]);

            Assert.Empty(rule.Stopped);
            Assert.Equal(new DateOnly(2027, 1, 5), rule.Running.Single(one => one.Index == "SML" && one.Strategy == DriftRule.Name).From);
            Assert.All(pages, page => Assert.Equal([], SiteSweep.OlderElsewhere("#/" + page.Key, page.Value, rule)));

            const string accounts = "#/paper/accounts?universe=600";
            var who = SetupNames.WhoOf(DriftRule.Name, OwnStepCandidate.NameOf("SML"));
            var dip = SetupNames.WhoOf(DipRule.Name, OwnStepCandidate.NameOf("SML"));
            var held = rule with { Stopped = [DipRule.Name] };

            // The strategy runs in this store, so the page to plant on is read as one that names it nowhere.
            var clean = pages["paper/accounts?universe=600"].Replace("Short-term dip", "Another strategy", StringComparison.Ordinal);

            IReadOnlyList<string> With(string planted, string address = accounts) => SiteSweep.OlderElsewhere(address, clean + planted, held);

            foreach (var (planted, found) in new[]
            {
                ($"<tr data-key=\"{WebUtility.HtmlEncode(who)}|DRIC|2026-12-21\"></tr>", $"it draws DRIC of 2026-12-21, a trade of an older version of {who}"),
                ($"<tr data-key=\"{WebUtility.HtmlEncode(dip)}|DRIC|2027-01-05\"></tr>", "it draws DRIC of 2027-01-05, a trade of Short-term dip, which is stopped"),
                ($"<tr data-key=\"the picker{OrderChanges.FixedFiveUnder}|DRIC|2027-01-05\"></tr>", "it draws DRIC of 2027-01-05, a trade of the AI stock picker's fixed 5, which is stopped"),
                ("<tr class=\"x\" data-revision=\"1\" data-running=\"no\"></tr>", "it draws a row of revision 1, which runs no more"),
                ("<a href=\"#/paper/older?universe=600&amp;of=drift&amp;version=1\">older</a>", "it links an older version, #/paper/older?universe=600&of=drift&version=1"),
                ("<p>Short-term dip is here.</p>", "it names Short-term dip, which is stopped"),
                ("<p>Closed experiment</p>", "it draws a closed experiment"),
            })
            {
                Assert.Equal([found], With(planted));
            }

            Assert.StartsWith("it names the AI stock picker's fixed 5, which is stopped: ", Assert.Single(With("<p>Its fixed-5 account sold.</p>")), StringComparison.Ordinal);

            // A trade of the version that runs is no finding, nor is the page's own link to the page with no version, nor a stage's name in
            // the log of the night.
            Assert.Empty(With($"<tr data-key=\"{WebUtility.HtmlEncode(who)}|DRIC|2027-01-05\"></tr><tr data-revision=\"2\" data-running=\"yes\"></tr><a href=\"#/paper/older?universe=600&amp;of=drift\">older</a>"));
            Assert.Empty(With("<p>Short-term dip is here.</p>", "#/run?universe=600"));

            // Run lists what the last check found with a link to each page it was found on, an older version's among them, and a link to
            // one anywhere else on Run is found.
            const string older = "<a href=\"#/paper/older?universe=600&amp;of=drift&amp;version=1\">Open the page</a>";
            var listed = MarkRenderer.SweepCard(
                [new SiteSweepResult(new DateOnly(2027, 1, 1), new DateTimeOffset(2027, 1, 2, 5, 0, 0, TimeSpan.Zero), SiteSweepResult.Found, 1_204, 31_877, [new("Older versions (#/paper/older?universe=600&of=drift&version=1)", "S&P 600", string.Empty, SiteSweepResult.Money, "it draws two sums")])]);

            Assert.Contains(older, listed, StringComparison.Ordinal);
            Assert.Empty(With(listed, "#/run?universe=600"));
            Assert.Equal(["it links an older version, #/paper/older?universe=600&of=drift&version=1"], With(listed + older, "#/run?universe=600"));
        }

        // Each figure of a version's page moved where it is drawn, its menu's index moved, and a version drawn or named before one is
        // picked: the sweep finds each and nothing else.
        [Fact]
        public async Task TheSweepHoldsAnOlderVersionsResultToItsTradesAndThePageAsItOpensToNone()
        {
            using var store = await StoppedAfterRunningOn();
            var pages = await MarkupAt(store, InNewYork(OrderSecondDay, 21, 30), OlderOpened, OlderPickedVersion);
            var (opened, version) = (pages[OlderOpened], pages[OlderPickedVersion]);

            string Raised(string figure) => Regex.Replace(
                version, $"data-older-{figure}=\"(-?[0-9.]+)\"",
                found => $"data-older-{figure}=\"{(decimal.Parse(found.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 5m).ToString(System.Globalization.CultureInfo.InvariantCulture)}\"");

            foreach (var (page, starts) in new[]
            {
                (version.Replace("data-page-index=\"600\"", "data-page-index=\"400\"", StringComparison.Ordinal), new[] { "its own choice shows the S&P 600, and the menu above it the S&P 400" }),
                (Raised("now"), ["what it started with and what its trades made come to $"]),
                (Raised("made"), ["what it started with and what its trades made come to $", "its trades made -$"]),
                (Raised("result"), ["its trades made -$", "DRIC cost $"]),
                (Raised("back"), ["DRIC cost $"]),
                (Raised("cost"), ["DRIC cost $"]),
                (Raised("count"), ["it counts 6 trades and draws 1"]),
                (Regex.Replace(version, " data-older-now=\"[^\"]*\"", string.Empty), ["it draws 1 trades of a version it gives no result of"]),
                (opened.Replace("</section>", "<p>Revision 4</p></section>", StringComparison.Ordinal), ["it names a version before a strategy is picked"]),
                (opened.Replace("</section>", "<span>Closed experiment</span></section>", StringComparison.Ordinal), ["it draws a version before one is picked"]),
            })
            {
                var found = SiteSweep.OlderAdds(page).Except(StoryLacking, StringComparer.Ordinal).ToArray();

                Assert.True(page != version && page != opened, "nothing was planted for " + starts[0]);
                Assert.Equal(starts.Length, found.Length);
                Assert.All(starts.Zip(found), pair => Assert.StartsWith(pair.First, pair.Second, StringComparison.Ordinal));
            }

            // The sweep of every page opens each version by its choice, and the nightly one of the main pages opens none.
            Assert.Contains(SiteCopy.Canonical(SinglePageApp.OlderAddress(Universes.Of("600"), DriftRule.Name, 1)), SiteSweep.OlderPicks((await MarkupAt(store, InNewYork(OrderSecondDay, 21, 40), OlderPickedStrategy))[OlderPickedStrategy]));
            Assert.Empty(SiteSweep.OlderPicks("<option value=\"#/paper/older?universe=600\">"));
        }
    }
}
