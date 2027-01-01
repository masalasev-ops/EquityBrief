using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Web.Marks;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What a page says of a strategy whose settings changed after the night it draws: one sentence at its top naming the strategies and
// the day their new settings run from, the same in a few words where the strategy's own trades would stand, nothing of what the older
// settings picked and bought, and never that nothing was picked. A page stands so in the hours between a change and the first night
// that runs it, and a past night's page for as long as it can be opened.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public partial class FixtureExpectations
{
    // Six strategies of the S&P 400 whose settings began on two days, Quality's alone on the S&P 500, and none on the S&P 600.
    static readonly RunningSetting[] BegunOnTwoDays =
    [
        new("MID", SetupFamilies.Pullback, new(2026, 11, 16)),
        new("MID", BreakoutRule.Name, new(2026, 11, 16)),
        new("MID", DriftRule.Name, new(2026, 11, 16)),
        new("MID", HeavyweightRule.Name, new(2026, 12, 1)),
        new("MID", QualityRule.Name, new(2026, 12, 1)),
        new("MID", ImprovingRule.Name, new(2026, 12, 1)),
        new("GSPC", QualityRule.Name, new(2026, 12, 1)),
    ];

    [Fact]
    public void TheSettingsThatBeganAfterANightAreSaidInOneSentenceByTheDayTheyRunFrom()
    {
        using var held = RunningSettings.Use(BegunOnTwoDays);

        // The Friday before all six began, the Monday three of them did, the night before the last three, and the first night all six ran.
        Assert.Equal(
            "New settings run from 16 Nov for Bounce in an uptrend, Breakout and Strong earnings, and from 1 Dec for Sector heavyweights, Quality at a fair price and Fundamentals. What their older settings picked and bought is not shown.",
            RunningSettings.NotShown("MID", new(2026, 11, 13)));
        Assert.All(
            new DateOnly[] { new(2026, 11, 16), new(2026, 11, 30) },
            night => Assert.Equal(
                "New settings run from 1 Dec for Sector heavyweights, Quality at a fair price and Fundamentals. What their older settings picked and bought is not shown.",
                RunningSettings.NotShown("MID", night)));
        Assert.Null(RunningSettings.NotShown("MID", new(2026, 12, 1)));

        // One strategy alone, and an index whose strategies began on no later day.
        Assert.Equal(
            "New settings run from 1 Dec for Quality at a fair price. What its older settings picked and bought is not shown.",
            RunningSettings.NotShown("GSPC", new(2026, 11, 30)));
        Assert.Null(RunningSettings.NotShown("SML", new(2026, 11, 13)));

        // What stands in one strategy's own row, and the day it is worked from.
        Assert.Equal("New settings from 16 Nov", RunningSettings.NewWords(new(2026, 11, 16)));
        Assert.Equal(new DateOnly(2026, 11, 16), RunningSettings.NewSince("MID", BreakoutRule.Name, new(2026, 11, 13)));
        Assert.Null(RunningSettings.NewSince("MID", BreakoutRule.Name, new(2026, 11, 16)));

        // The line a page draws, marked with the night it is of; no line where every strategy ran that night what it runs now.
        Assert.Equal(
            "<p class=\"home-past-night\" data-new-settings=\"2026-11-30\">New settings run from 1 Dec for Quality at a fair price. What its older settings picked and bought is not shown.</p>",
            MarkRenderer.NewSettingsLine("GSPC", new(2026, 11, 30)));
        Assert.Empty(MarkRenderer.NewSettingsLine("GSPC", new(2026, 12, 1)));

        // Held by nobody, every row is read and nothing is said.
        using var none = RunningSettings.Use([]);

        Assert.Null(RunningSettings.NotShown("MID", new(2026, 11, 13)));
    }

    // Each strategy's settings as of an instant, off a register that holds the S&P 500's Quality and the S&P 400's Bounce and Strong
    // earnings from 15 November: a change in a book's code counts from the first session a night can run it, and a change of settings
    // from the instant it is registered, its first session the same day where that night has not begun and the next where it has.
    [Fact]
    public void ASettingIsReadFromTheFirstNightThatRunsIt()
    {
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        var first = new DateTimeOffset(2026, 11, 15, 20, 0, 0, TimeSpan.Zero);
        var (atNoon, atNight) = (new DateTimeOffset(2027, 1, 6, 17, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 7, 2, 0, 0, TimeSpan.Zero));

        CandidateRow Registered(long id, string ticker, DateTimeOffset at, string parameters = "{}") =>
            new(id, LiveRuleOf(orders[ticker]), EvaluatorOf(orders[ticker]), "registered", null, at, parameters);
        CandidateRow Retired(long id, string ticker, DateTimeOffset at) =>
            new(id, LiveRuleOf(orders[ticker]), EvaluatorOf(orders[ticker]), "retired", LiveRuleOf(orders[ticker]), at);

        var plan = CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn));
        CandidateRow[] register =
        [
            Registered(1, "QUAA", first), Registered(2, "PULB", first), Registered(3, "DRIB", first),
            Retired(4, "DRIB", atNoon), Registered(5, "DRIB", atNoon, plan),
            Retired(6, "PULB", atNight), Registered(7, "PULB", atNight, plan),
        ];

        RunningSetting One(string index, string strategy, DateTimeOffset at) =>
            Assert.Single(RunningSettings.Of(register, at), one => (one.Index, one.Strategy) == (index, strategy));

        // The books' range from their night's close is code of 1 December: the afternoon of 30 November runs the settings of the 16th.
        Assert.Equal(new RunningSetting("GSPC", QualityRule.Name, new(2026, 11, 16), first), One("GSPC", QualityRule.Name, new(2026, 11, 30, 21, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new RunningSetting("GSPC", QualityRule.Name, new(2026, 12, 1)), One("GSPC", QualityRule.Name, new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero)));

        // A day the calendar of closures does not reach is drawn all the same, by the settings that stood last.
        Assert.Equal(new RunningSetting("GSPC", QualityRule.Name, new(2026, 12, 1)), One("GSPC", QualityRule.Name, new(2090, 1, 2, 3, 0, 0, TimeSpan.Zero)));

        // Strong earnings changed at noon on the 6th, which that night runs; Bounce at 9 pm, which the night of the 7th is the first to.
        Assert.Equal(new RunningSetting("MID", DriftRule.Name, new(2026, 11, 16), first), One("MID", DriftRule.Name, atNoon.AddMinutes(-1)));
        Assert.Equal(new RunningSetting("MID", DriftRule.Name, new(2027, 1, 6), atNoon), One("MID", DriftRule.Name, atNoon.AddMinutes(1)));
        Assert.Equal(new RunningSetting("MID", SetupFamilies.Pullback, new(2026, 11, 16), first), One("MID", SetupFamilies.Pullback, atNight.AddMinutes(-1)));
        Assert.Equal(new RunningSetting("MID", SetupFamilies.Pullback, new(2027, 1, 7), atNight), One("MID", SetupFamilies.Pullback, atNight.AddMinutes(1)));

        // Two stores' settings are told apart by the instant they were registered, so an answer kept for one is no answer for the other.
        static string KeyOf(params RunningSetting[] running)
        {
            using var held = RunningSettings.Use(running);

            return RunningSettings.Key;
        }

        Assert.NotEqual(KeyOf(new RunningSetting("MID", DriftRule.Name, new(2027, 1, 6), atNoon)), KeyOf(new RunningSetting("MID", DriftRule.Name, new(2027, 1, 6), atNoon.AddHours(1))));
    }

    // The settings read off one store's register, whose answer is kept between its readers: each is told what stands at its own instant,
    // whatever was answered before it.
    [Fact]
    public void WhatIsKeptOfTheRunningSettingsIsNoAnswerForAnotherNightOrAnotherRegister()
    {
        using var store = new TemporaryStore().Migrated();
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        DateTimeOffset beforeTheFirst = InUtc("2026-11-30T21:30:00Z"), onTheFirst = InUtc("2026-12-01T15:00:00Z"), before = InUtc("2027-01-06T16:00:00Z"), after = InUtc("2027-01-06T18:00:00Z");

        store.Execute(string.Join("\n", RegisteredRow(orders["QUAA"], 1), RegisteredRow(orders["DRIB"], 2)));

        string Running(DateTimeOffset at)
        {
            using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");

            connection.Open();

            return string.Join(", ", PaperReads.RunningOn(connection, store.DatabaseFile, at).Select(one => $"{one.Index} {one.Strategy} {Day(one.From)}"));
        }

        // A change in a book's code is first run by the night of the 1st, with no row registered between the two.
        Assert.Equal("GSPC quality 2026-11-16, MID drift 2026-11-16", Running(beforeTheFirst));
        Assert.Equal("GSPC quality 2026-12-01, MID drift 2026-11-16", Running(onTheFirst));

        // A strategy stopped is on no list, and the one kept while it was stopped is not the one drawn once it is not.
        using (StoppedStrategies.Use([new StoppedStrategy(DriftRule.Name, beforeTheFirst)]))
        {
            Assert.Equal("GSPC quality 2026-12-01", Running(onTheFirst));
        }

        Assert.Equal("GSPC quality 2026-12-01, MID drift 2026-11-16", Running(onTheFirst));

        // Settings registered at noon on the 6th, read an hour after it and then an hour before.
        Assert.Equal("GSPC quality 2026-12-01, MID drift 2026-11-16", Running(after));
        store.Execute(ReplacedAt(orders["DRIB"], 4, "2027-01-06T17:00:00Z", CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn))));
        Assert.Equal("GSPC quality 2026-12-01, MID drift 2027-01-06", Running(after));
        Assert.Equal("GSPC quality 2026-12-01, MID drift 2026-11-16", Running(before));
        Assert.Equal("GSPC quality 2026-12-01, MID drift 2027-01-06", Running(after));
    }

    // The settings of ReplacedAndWorked laid at 9 pm on the evening of the 6th, the night of the 7th not worked yet.
    static void ReplacedAtNine(TemporaryStore store)
    {
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        var plan = CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn));

        store.Execute(string.Join("\n", ReplacedAt(orders["PULB"], 960, "2027-01-07T02:00:00Z", plan), ReplacedAt(orders["DRIB"], 962, "2027-01-07T02:00:00Z", plan), ReplacedAt(orders["QUAB"], 964, "2027-01-07T02:00:00Z", """{"floor": 6}""")));
    }

    public partial class OrderNewsPages
    {
        const string NewOnTheSeventh = "New settings run from 7 Jan for Bounce in an uptrend, Strong earnings and Quality at a fair price. What their older settings picked and bought is not shown.";

        static async Task<IReadOnlyDictionary<string, string>> SentAt(TemporaryStore store, DateTimeOffset at, params string[] addresses)
        {
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates), asSent: true);
            using var client = host.CreateClient();
            var pages = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var address in addresses)
            {
                pages[address] = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + address));
            }

            return pages;
        }

        // Each page says the sentence once and says no other sentence of its settings three times over, and none names one of the three
        // stocks of the older settings but the stock's own page.
        static void EachSaysTheNewSettingsOnce(IReadOnlyDictionary<string, string> pages) =>
            Assert.All(pages, page =>
            {
                Assert.True(Regex.Count(page.Value, Regex.Escape(NewOnTheSeventh)) == 1, $"{page.Key} says the new settings {Regex.Count(page.Value, Regex.Escape(NewOnTheSeventh))} times");
                Assert.DoesNotContain(RepeatedSentences.Past(page.Value), said => said.Sentence.Contains("settings", StringComparison.OrdinalIgnoreCase));

                if (!page.Key.StartsWith("chart/", StringComparison.Ordinal) && !page.Key.StartsWith("name/", StringComparison.Ordinal))
                {
                    Assert.DoesNotMatch("\\b(PULB|DRIB|QUAB)\\b", page.Value);
                }
            });

        [Fact]
        public async Task APageOfANightBeforeItsRunningSettingsSaysSoOnceAndNeverThatNothingWasPicked()
        {
            using var store = await ReplacedOnTheSixth();

            ReplacedAtNine(store);

            // Noon of the 7th: the newest night is the 6th, which the older settings of three of the S&P 400's strategies worked.
            string[] paper = ["paper/orders", "paper/accounts", "paper/closed", "paper/changed", "paper/rule/pullback", "paper/rule/quality", "paper/rule/breakout"];
            string[] OfTheNight(DateOnly night) => ["home", "tonight", $"run/{Day(night)}", .. paper];
            var noon = InNewYork(OrderThirdDay, 12, 0);
            var hours = await SentAt(store, noon, [.. OfTheNight(OrderSecondDay).Select(page => page + "?universe=400"), "chart/PULB?universe=400", "name/QUAB?universe=400"]);

            EachSaysTheNewSettingsOnce(hours);

            // The operator's own trades are theirs whatever bought them, a check of the 7th is of the day the new settings begin, and the
            // other two indexes' strategies changed nothing.
            var others = await SentAt(store, noon.AddMinutes(1), ["paper/mine?universe=400", "reached?universe=400", .. OfTheNight(OrderSecondDay).SelectMany(page => new[] { page + "?universe=500", page + "?universe=600" })]);

            Assert.All(others, page => Assert.False(page.Value.Contains("New settings", StringComparison.OrdinalIgnoreCase), page.Key + " speaks of new settings"));
            Assert.Contains("QUAB", others["paper/mine?universe=400"], StringComparison.Ordinal);

            // Home counts the settings running now and says so, and each of the three rows of past ideas gives the day.
            var home = hours["home?universe=400"];

            Assert.Contains("none from the settings running now", home, StringComparison.Ordinal);
            Assert.Equal(["pullback", "drift", "quality"], Regex.Matches(home, "<tr data-family=\"([a-z]+)\"[^>]*>(?:(?!</tr>).)*data-new-from=\"2027-01-07\"><span data-same=\"MID \\1 trades\">No trades yet</span>\\. New settings from 7 Jan</td></tr>", RegexOptions.Singleline).Select(row => row.Groups[1].Value));

            // Plans the same, each of the three setups' rows and panels giving the day.
            var plans = hours["tonight?universe=400"];

            Assert.Contains("No new picks to buy at tomorrow's open from the settings running now.", plans, StringComparison.Ordinal);
            Assert.Contains("Bought by the settings running now; older settings' trades are not counted.", plans, StringComparison.Ordinal);
            Assert.Equal(
                ["Bounce in an uptrend", "Strong earnings", "Quality at a fair price"],
                Regex.Matches(plans, "data-new-from=\"2027-01-07\">([^<]+) runs new settings from 7 Jan 2027, and what its older ones read, picked and held on this night is not shown\\.").Select(panel => panel.Groups[1].Value));

            // Run lists two of the three, each giving the day, with nothing listed and nothing counted, and no order of an older setting
            // among those the index's strategies placed or sold.
            var run = hours["run/2027-01-06?universe=400"];

            Assert.Equal(
                ["Bounce in an uptrend | New settings from 7 Jan | 0 | not shown | no trades yet", "Strong earnings | New settings from 7 Jan | 0 | not shown | no trades yet"],
                StrategyRowsOf(run).Values.Where(row => row.Contains("New settings", StringComparison.Ordinal)));
            Assert.Contains("the S&P 400's strategies placed 0 orders tonight and sold 0 trades", NightLinesOf(run));

            // Accounts: the account of a strategy whose new settings no night has run has bought nothing, and what the older ones hold is
            // not called none.
            var accounts = hours["paper/accounts?universe=400"];

            Assert.All(new[] { "pullback", "drift", "quality" }, family =>
            {
                Assert.Matches($"<tr data-statement=\"[^\"]+\" data-adds=\"yes\" data-family=\"{family}\"(?:(?!</tr>).)*, new settings from 7 Jan · <span data-same=\"MID {family} trades\">no trades yet</span>", accounts.ReplaceLineEndings(" "));
                Assert.Contains($"{StrategyNames.Of(family)} runs new settings from 7 Jan, and what its older ones hold is not shown.", accounts, StringComparison.Ordinal);
                Assert.Contains($"{StrategyNames.Of(family)}: its new settings run from 7 Jan, so it draws no line yet.", accounts, StringComparison.Ordinal);
            });
            Assert.Contains("Breakout: it has bought nothing since its revision began, so it draws no line yet.", accounts, StringComparison.Ordinal);

            // The strategy's own page, and one whose settings stand.
            var bounce = hours["paper/rule/pullback?universe=400"];

            Assert.Contains("Its new settings run from 7 Jan 2027", bounce, StringComparison.Ordinal);
            Assert.Contains("counting from <span class=\"day\">7 Jan 2027</span>", bounce, StringComparison.Ordinal);
            Assert.Contains("Bounce in an uptrend runs new settings from 7 Jan 2027. What they buy and make stands here once a night has run them.", bounce, StringComparison.Ordinal);
            Assert.DoesNotContain("data-new-from", hours["paper/rule/breakout?universe=400"], StringComparison.Ordinal);

            // A stock's page says what no rule did at the settings running now, and never that no rule did.
            Assert.Contains("No strategy at the settings running now has picked it, and neither has the AI stock picker.", hours["chart/PULB?universe=400"], StringComparison.Ordinal);

            // The check of the pages against each other and the count of the newest night both find nothing.
            await TheProofsAgree(store, noon.AddMinutes(2));

            // The night of the 7th worked, the newest night's pages say nothing of it, and the night of the 6th's say it still.
            TradedAt(store, OrderThirdDay, 55m, 100m);
            await NightWorked(store, OrderThirdDay);

            var evening = InNewYork(OrderThirdDay, 21, 30);
            var now = await SentAt(store, evening, [.. OfTheNight(OrderThirdDay).Select(page => page + "?universe=400"), "chart/PULB?universe=400"]);

            Assert.All(now, page => Assert.False(page.Value.Contains("New settings", StringComparison.OrdinalIgnoreCase), page.Key + " speaks of new settings"));

            var past = await SentAt(store, evening.AddMinutes(1), "home/2027-01-06?universe=400", "tonight/2027-01-06?universe=400", "run/2027-01-06?universe=400", "reached?day=2027-01-06&universe=400", "paper/changed?night=2027-01-06&universe=400", "name/PULB/2027-01-06?universe=400");

            EachSaysTheNewSettingsOnce(past);
            Assert.Contains("none from the settings running now", past["home/2027-01-06?universe=400"], StringComparison.Ordinal);
            Assert.Contains("No new picks to buy at tomorrow's open from the settings running now.", past["tonight/2027-01-06?universe=400"], StringComparison.Ordinal);
        }
    }
}
