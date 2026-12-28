using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Core.Bars;
using EquityBrief.Core.Components;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker;
using EquityBrief.Worker.Bars;
using EquityBrief.Worker.Membership;
using EquityBrief.Worker.Quarters;
using Microsoft.Data.Sqlite;

namespace EquityBrief.Tests.Checks;

// nightly-cost. The nightly path makes zero model calls and zero per-name
// network requests, asserted over the shipped source and over a recorded run.
//
// The two halves do different work and neither is enough alone. The source scan
// reports coverage: it says how much was read and that nothing in it reaches a
// model or opens a socket. The recorded run carries the claim: it counts what a
// night actually did, and it counts it twice over two different universe sizes,
// because the property is not "one request" but "a count that does not grow
// with the universe". A night measured once over one population has been
// measured against a number, not against the rule.
// see: The nightly run is arithmetic only
public partial class NightlyCost
{
    internal static CheckReach Reach => new(
        "nightly-cost",
        ["fixtures/membership-2026-09-05"],
        [
            CheckReach.Key(Scope.LimitsTable, "Model calls in the nightly run"),
            CheckReach.Key(Scope.LimitsTable, "Per-name network calls in the nightly run"),
            CheckReach.Key(Scope.LimitsTable, "Bar history kept"),
            CheckReach.Key(Scope.LimitsTable, "Backfill"),
            CheckReach.Key(Scope.LimitsTable, "Weighted-call budget"),
            CheckReach.Key(Scope.LimitsTable, "Rule versions scored at once"),

            // 12.2's correction of 2026-09-27: the quarters fetch, the fourth carve-out, its schedule,
            // its fill, what an ask costs, and the two ways it stops short.
            CheckReach.Key(Scope.LimitsTable, "Quarters step"),
            CheckReach.Key(Scope.LimitsTable, "Quarters fill"),
            CheckReach.Key(Scope.LimitsTable, "Weighted calls a quarters ask"),
            CheckReach.Key(Scope.FailureTable, "The quarters step reaches its limit or the day's allowance"),
            CheckReach.Key(Scope.FailureTable, "The provider refuses a quarters ask"),
            // 17.3, the filings refresh, the seventh carve-out: its limit and the two ways the archive stops it short.
            .. FiledFactsClaims,
        ])
    {
        Held = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CheckReach.Key(Scope.LimitsTable, "Rule versions scored at once")] = nameof(ARecordedNightAtOneRuleVersionAndAtTheFullestRegisterMakesTheSameRequestsAndNoModelCall),
        },
    };

    const string Fixture = "membership-2026-09-05";
    const string Index = "GSPC";

    static readonly DateTimeOffset Night = new(2026, 9, 8, 21, 10, 0, TimeSpan.Zero);
    static readonly DateTimeOffset Backfilled = new(2026, 9, 5, 21, 10, 0, TimeSpan.Zero);

    static string FixtureFolder() => Path.Combine(Repository.Root, "fixtures", Fixture);

    // The types an outward request goes out on, and the names a model is
    // reached through. Two lists rather than one, because the exemption below
    // applies to the first and never to the second.
    static readonly string[] Outward =
    [
        "System.Net.Http",
        "HttpClient",
        "WebClient",
        "HttpRequestMessage",
        "Socket(",
    ];

    // The last is the wire path every OpenAI-compatible model runtime serves, and it
    // was added at 6.6 with the first model client. The other four were written
    // before any client existed and are names a client might have had; the one the
    // tree actually holds is named for its feed and carries none of them, so a scan
    // over the four would have passed over the one model client it exists to find.
    // A path a client cannot avoid sending is the shape rather than a guess at a
    // name, which is the repair 6.2 made to the provider reader for the same reason.
    const string ModelsProvider = "deepseek";

    static readonly string[] Model =
    [
        ModelsProvider,
        "ChatCompletion",
        "CompletionRequest",
        "IModelClient",
        "chat/completions",

        // The header Claude's own messages interface cannot be asked without, added at 12.6 with
        // the first feed over that interface, for the reason the wire path above stands for the
        // other format: a request that cannot avoid sending it is the shape, not a guess at a name.
        "anthropic-version",
    ];

    // The shipped files permitted to hold an outward-request type, each by its
    // repository-relative path.
    //
    // Empty until the first live feed lands, and it grows one file at a time.
    // The other shape available was to delete the patterns when a client first
    // arrived, which leaves a check reporting the absence of a scan as the
    // absence of a client: the under-reporting failure `coverage-reported`
    // exists to catch, arriving inside the check that carries the nightly path's
    // own claim.
    //
    // The list is empty today and the two proofs below are constructed for that
    // reason. An assertion over an empty list is one that has never run, and the
    // day it stops being empty is the day it stops being tested for the first
    // time. Both directions are proved now, while the exemption carries nothing.
    // see: The outward-request scan names the files that may hold a client rather than dropping the patterns
    internal static readonly string[] MayHoldAClient =
    [
        "src/EquityBrief.Core/Providers/AnthropicMessagesFeed.cs",
        "src/EquityBrief.Core/Providers/BlackRockFundHoldingsFeed.cs",
        "src/EquityBrief.Core/Providers/CloudflarePagesFeed.cs",
        "src/EquityBrief.Core/Providers/DeepSeekSearchFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdBeforeOpenFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdCorporateActionFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdDayLowFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdDividendCalendarFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdEarningsCalendarFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdEstimateTrendsFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdFundamentalsFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdHistoricalBarFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdIndexComponentsFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdIndexMembershipFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdLongHistoryFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdMarketSeriesFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdNameNewsFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdNewsFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdQuoteFeed.cs",
        "src/EquityBrief.Core/Providers/EodhdSymbolListFeed.cs",
        "src/EquityBrief.Core/Providers/FinraShortInterestFeed.cs",
        "src/EquityBrief.Core/Providers/LmStudioReadingFeed.cs",
        "src/EquityBrief.Core/Providers/SecondSourcePriceFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarFilerFactsFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarFilerFilingsFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarFilingTextFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarFilingsArchiveFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarFundSnapshotFeed.cs",
        "src/EquityBrief.Core/Providers/SecEdgarTrustScheduleFeed.cs",
        "src/EquityBrief.Core/Providers/OpenAiCompatibleModelFeed.cs",
        "src/EquityBrief.Core/Providers/OpenAiCompatibleResearchFeed.cs",
        "src/EquityBrief.Core/Providers/OpenFigiMappingFeed.cs",
        "src/EquityBrief.Core/Providers/PhoneMessageFeed.cs",
        "src/EquityBrief.Core/Providers/TavilySearchFeed.cs",
        "src/EquityBrief.Core/Providers/TipRanksRatingsFeed.cs",
        "src/EquityBrief.Core/Providers/TreasuryParYieldFeed.cs",
        "src/EquityBrief.Core/Providers/YahooAnalystFeed.cs",
        "src/EquityBrief.Core/Providers/YahooMarketSeriesFeed.cs",
        "src/EquityBrief.Core/Providers/YahooNasdaqBarFeed.cs",
        "src/EquityBrief.Core/Providers/YahooSparkFeed.cs",
    ];

    // From 21.19 the shipped files that name DeepSeek for its search tool and reach no model: its feed first, then the
    // measurement's run, which constructs it by hand and no night does.
    internal static readonly string[] MayNameTheSearchTool =
    [
        "src/EquityBrief.Core/Providers/DeepSeekSearchFeed.cs",
        "src/EquityBrief.Worker/Research/SearchMeasurementRun.cs",
    ];

    // The shipped files permitted to reach a model, each by its path, which is the
    // carve by name the decision states rather than the patterns dropped.
    //
    // The first half of that carve, and it lands at 6.6 because 6.6 is where the
    // first model client lands. What the carve names is the file a model may be
    // reached from, and it says nothing about the night: no nightly step holds a
    // model feed, which component-access asserts over each stage's declared feeds,
    // and the second half below says which lanes the night may reach and that no
    // step of it calls a model. A file here that reaches a model and is not a model
    // feed fails, for the reason a client belongs in a feed.
    //
    // Two from 6.7, which adds the research model's live feed, the second file that
    // sends the wire path. Its recorded double reaches no model and carries no pattern,
    // reading the live feed's parser by the feed's own name. And no shipped file names
    // the paid provider: the provider is named in configuration alone, and the first
    // pattern is what holds that, because a file naming it is a file this scan reports.
    // It was three for one commit, while the feed was named for the provider and the
    // double carried the name by calling it. The third from 12.6, the feed over Claude's own
    // messages interface, named for its format as the other is. The fourth from 20.1, the local
    // run's readings over LM Studio's native chat answer, which no night constructs.
    // see: The outward-request scan names the files that may hold a client rather than dropping the patterns
    // see: A paid job names its model profile in one word the operator switches, and a profile is priced at its configured rates at its call's own timestamp
    // see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
    internal static readonly string[] MayHoldAModel =
    [
        "src/EquityBrief.Core/Providers/AnthropicMessagesFeed.cs",
        "src/EquityBrief.Core/Providers/LmStudioReadingFeed.cs",
        "src/EquityBrief.Core/Providers/OpenAiCompatibleModelFeed.cs",
        "src/EquityBrief.Core/Providers/OpenAiCompatibleResearchFeed.cs",
    ];

    // What makes a shipped file a provider implementation, which is what the list
    // above has to hold exactly.
    //
    // Read as a shape rather than as a prefix. It was a prefix until 6.2: the seven
    // files were all named for one provider, so the reverse direction asserted that
    // the list equalled the files matching `/Providers/Eodhd`, and the first
    // provider with another name would have failed a check that had nothing wrong
    // with it. A feed file that is neither an interface nor a recorded double is an
    // implementation whatever the provider is called.
    internal static bool IsAProviderImplementation(string file)
    {
        var name = file[(file.LastIndexOf('/') + 1)..];

        return file.Contains("/Providers/", StringComparison.Ordinal)
            && name.EndsWith("Feed.cs", StringComparison.Ordinal)
            && !name.StartsWith("Recorded", StringComparison.Ordinal)
            && !(name.Length > 1 && name[0] == 'I' && char.IsAsciiLetterUpper(name[1]));
    }

    // Which of the scanned files carries something it is not permitted to.
    //
    // Written over its inputs rather than over the checkout, so the exemption
    // can be exercised on constructed sources. A scan that can only run against
    // the tree is one whose carve-out cannot be tested until the carve-out is
    // already load-bearing, which is the wrong order for a guard.
    internal static IReadOnlyList<string> Offences(
        IReadOnlyDictionary<string, string> sources,
        IReadOnlyCollection<string> mayHoldAClient,
        IReadOnlyCollection<string>? mayHoldAModel = null,
        IReadOnlyCollection<string>? mayNameTheSearchTool = null)
    {
        var offences = new List<string>();

        foreach (var (name, source) in sources)
        {
            // Comments stripped first, because this file names every pattern it
            // looks for and a sentence naming one is not a use of it.
            var text = SourceStatements.WithoutComments(source);
            var permitted = mayHoldAClient.Contains(name, StringComparer.Ordinal);

            if (!permitted)
            {
                offences.AddRange(Outward
                    .Where(pattern => text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    .Select(pattern => $"{name} carries {pattern}"));
            }

            // The model half takes no exemption from the client list. A feed holds a
            // client by definition, so an exemption covering both would let the first
            // live feed authorise the one figure the limits table puts at zero. It is
            // carved by its own list instead, naming the model feeds alone.
            if (!(mayHoldAModel ?? []).Contains(name, StringComparer.Ordinal))
            {
                var namesTheSearchTool = (mayNameTheSearchTool ?? []).Contains(name, StringComparer.Ordinal);

                offences.AddRange(Model
                    .Where(pattern => !(namesTheSearchTool && pattern == ModelsProvider))
                    .Where(pattern => text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    .Select(pattern => $"{name} carries {pattern}"));
            }
        }

        return offences;
    }

    // The feed interfaces, read out of the source rather than listed here, so a
    // feed added later is one this check already knows about and a feed renamed
    // does not leave a literal behind describing the old name.
    internal static IReadOnlyList<string> FeedInterfaces(IReadOnlyDictionary<string, string> sources) =>
    [
        .. sources.Values
            .SelectMany(source => Regex.Matches(source, @"public interface (I\w*Feed)\b")
                .Select(match => match.Groups[1].Value))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal),
    ];

    // A file earns its exemption by implementing a feed, and the list is read
    // against that rather than taken. Anything else on it is a file somebody
    // wanted to stop failing, which is the way a carve-out turns into a hole.
    internal static IReadOnlyList<string> NotFeeds(
        IReadOnlyDictionary<string, string> sources,
        IReadOnlyCollection<string> mayHoldAClient)
    {
        var feeds = FeedInterfaces(sources);
        var wrong = new List<string>();

        foreach (var name in mayHoldAClient)
        {
            if (!sources.TryGetValue(name, out var source))
            {
                wrong.Add($"{name} is permitted to hold a client and no such shipped file was scanned.");

                continue;
            }

            var implements = feeds.Any(feed =>
                Regex.IsMatch(source, @"\b(class|record|struct)\s+\w+[^{;]*:\s*[^{;]*\b" + Regex.Escape(feed) + @"\b"));

            if (!implements)
            {
                wrong.Add(
                    $"{name} is permitted to hold a client and implements none of " +
                    $"{string.Join(", ", feeds)}. A client belongs in a feed.");
            }
        }

        return wrong;
    }

    // The shipped source, keyed by repository-relative path. The suite is
    // excluded because it is not shipped and references everything by design.
    //
    // The path and not the file name. Two projects carry a `Program.cs`, so a
    // list keyed on the name would exempt both by naming one, and the first
    // version of this keyed on the name and threw on the collision rather than
    // exempting the wrong file, which was luck rather than design.
    static IReadOnlyDictionary<string, string> ShippedSource() =>
        Repository.SourceFiles()
            .Where(file => !file.Contains(
                Path.DirectorySeparatorChar + "EquityBrief.Tests" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
            .ToDictionary(
                file => Path.GetRelativePath(Repository.Root, file).Replace(Path.DirectorySeparatorChar, '/'),
                File.ReadAllText,
                StringComparer.Ordinal);

    [Fact]
    public void NothingOnTheNightlyPathReachesAModelOrOpensARequest()
    {
        // The coverage half. Its scope is a fact about the corpus rather than
        // about the property, so the file count carries a floor only far enough
        // below to catch a scan that read nothing.
        var sources = ShippedSource();

        Assert.True(sources.Count >= 10, $"Scanned {sources.Count} shipped source files, expected at least 10.");

        // The exempt count is stated rather than left to be inferred from an
        // empty result. A carve-out that grew without anyone noticing reads
        // exactly like a scan that found nothing.
        // Fifteen from 14.8, the wider indices' components feed, which the history pull asks by hand and no night does,
        // sixteen from 15.1, the S&P 400's and 600's funds' holdings files, one request a fund a night, and eighteen
        // from 15.3, the funds' quarter-end filings at the archive and the provider's symbol lists, which the history
        // pull asks by hand and no night does, nineteen from 16.3, the dividend calendar, one request a session for
        // the 21 sessions after the night, twenty from 17.1, OpenFIGI's mapping of a holding's identifier to the
        // tickers it traded under, which the holdings pull asks by hand and no night does, twenty-one from 18.1, the
        // delayed quote, one request a listing on a name page's ask in the session, which no night asks, and twenty-two
        // from 18.2, the Treasury's par yield table, one free request a night to the Treasury and none to the provider,
        // and twenty-three from the 2.1 correction that skips a refused member, Yahoo's chart and Nasdaq's quote, asked by the fetch
        // for a member whose row the provider's day file refused, and twenty-four from 20.1, the local run's readings, which
        // its own process asks of LM Studio and no night does, and twenty-six from 20.13, Yahoo's quote summary of a stock's
        // analysts and TipRanks' ratings, which a chart page's ask and press start and no night does, and twenty-seven from
        // the 18.4 correction of 2026-10-28, Cloudflare Pages' direct upload of the read-only copy, which the publish verb
        // asks by hand or on the scheduler's run after the off-peak run and no night does, and twenty-nine from 21.6, the
        // provider's trends, which the night asks a page of symbols a request, and FINRA's short interest, which the
        // off-peak run's step asks and no night does, and thirty-one from 21.13, Yahoo's chart of WTI crude, one request a
        // night in the fetch step, and Yahoo's spark of the market strip, which Tonight opened in the session asks and no
        // night does, and thirty-two from 21.19, DeepSeek's search tool, which the measurement asks by hand and no night
        // does, and thirty-three from 23.1, a filer's filing index and documents at the archive, which the data check's
        // read of a history's end asks by hand and no night does, and thirty-five from 23.3, the trust's older filings at the
        // archive and the provider's day files, symbol lists and prices for the long history, which the long members' commands
        // ask by hand and no night does, and thirty-six from 23.5, a filer's facts at the archive, which the long facts' capture
        // asks by hand and no night does, and thirty-seven from the 24.19 closing plan, Yahoo's chart, Stooq's daily file and
        // Tiingo's prices, which the second sources' fill asks by hand and no night does, and thirty-nine from 24.47, the
        // provider's live quote of many listings, which the 4:30 pm check asks on its own run, and ntfy, which the order
        // changes and that check send to, neither on the night's path, and forty from 24.38, a filer's report at the archive,
        // which the filing text pull's capture asks by hand and no night does, and forty-one with the provider's quote of a
        // stock before the open, which the read before a buy asks of the few its industry's news holds and no night does.
        Assert.True(
            MayHoldAClient.Length <= 41,
            $"{MayHoldAClient.Length} shipped files may hold a client, and there are forty-one feed " +
            "implementations. A forty-second is a file that is not one, or a feed nobody declared.");

        // The model list, stated the same way: four files, the local lane's client, the local
        // run's reading feed and the paid model's live feed in each of its two formats.
        Assert.Equal(4, MayHoldAModel.Length);

        // And the list holds exactly the provider implementations, in both
        // directions, so a file added to it that is not one fails rather than
        // passing quietly. It was six against five before 4.3 added the calendar,
        // seven against six before 6.1 added the fundamentals endpoint, which is
        // the first that no night calls, and eight before 6.2 added the filings
        // archive, which is the first from another provider, nine at 6.6, the
        // local model, which is the first that reaches a model, ten at 6.7, the
        // research model, which is the first that is paid, and eleven at 6.8, one name's
        // own news, which is the night's news endpoint asked for one name and is the
        // reason it holds a client of its own rather than a ticker on the night's, and
        // twelve at 12.6, Claude's own messages interface, the second format a paid
        // model answers in.
        var live = Repository.SourceFiles()
            .Select(file => file[Repository.Root.Length..].Replace(Path.DirectorySeparatorChar, '/').TrimStart('/'))
            .Where(IsAProviderImplementation)
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(live, MayHoldAClient.OrderBy(file => file, StringComparer.Ordinal));

        // From 21.19 two files name DeepSeek for its search tool, which is no model: the feed, which implements the search
        // interface and no model feed, and the measurement's run, which holds no client of its own. The provider's name is
        // the one model pattern they are let pass; every other model pattern is read in both, and every outward type in
        // the run, which the client list does not carry.
        Assert.Equal(2, MayNameTheSearchTool.Length);
        Assert.Contains(": ISearchFeed", SourceStatements.WithoutComments(sources[MayNameTheSearchTool[0]]), StringComparison.Ordinal);
        Assert.DoesNotContain("ModelFeed", SourceStatements.WithoutComments(sources[MayNameTheSearchTool[0]]), StringComparison.Ordinal);
        Assert.DoesNotContain(MayNameTheSearchTool[1], MayHoldAClient);

        Assert.Empty(Offences(sources, MayHoldAClient, MayHoldAModel, MayNameTheSearchTool));

        // And the model list holds model feeds and nothing else.
        Assert.Empty(NotModelFeeds(sources, MayHoldAModel));
    }

    // A file earns the model carve by implementing a model feed, read against the
    // interfaces the source declares rather than taken on its name.
    internal static IReadOnlyList<string> NotModelFeeds(
        IReadOnlyDictionary<string, string> sources,
        IReadOnlyCollection<string> mayHoldAModel)
    {
        var feeds = FeedInterfaces(sources).Where(feed => feed.EndsWith("ModelFeed", StringComparison.Ordinal)).ToArray();
        var wrong = new List<string>();

        foreach (var name in mayHoldAModel)
        {
            if (!sources.TryGetValue(name, out var source))
            {
                wrong.Add($"{name} is permitted to reach a model and no such shipped file was scanned.");

                continue;
            }

            if (!feeds.Any(feed => Regex.IsMatch(source, @"\b(class|record|struct)\s+\w+[^{;]*:\s*[^{;]*\b" + Regex.Escape(feed) + @"\b")))
            {
                wrong.Add($"{name} is permitted to reach a model and implements no model feed. A model belongs in one.");
            }
        }

        return wrong;
    }

    [Fact]
    public void TheModelCarveCoversTheModelFeedItNamesAndNothingElse()
    {
        // Both directions over constructed sources. The wire path in a file on the
        // model list passes, the same path anywhere else fails, the client list does
        // not carve a model, and a file on the model list that is not a model feed is
        // reported.
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/EquityBrief.Core/Providers/ILocalModelFeed.cs"] = "public interface ILocalModelFeed { int Requests { get; } }",
            ["src/EquityBrief.Core/Providers/OpenAiCompatibleModelFeed.cs"] =
                "public sealed class OpenAiCompatibleModelFeed(HttpClient client) : ILocalModelFeed { const string P = \"chat/completions\"; }",
            ["src/EquityBrief.Worker/Bars/BarFetcher.cs"] = "public sealed class BarFetcher { const string P = \"chat/completions\"; }",
        };

        string[] client = ["src/EquityBrief.Core/Providers/OpenAiCompatibleModelFeed.cs"];
        string[] model = ["src/EquityBrief.Core/Providers/OpenAiCompatibleModelFeed.cs"];

        var offences = Offences(sources, client, model);

        Assert.Equal("src/EquityBrief.Worker/Bars/BarFetcher.cs carries chat/completions", Assert.Single(offences));

        Assert.Equal(2, Offences(sources, client).Count);

        Assert.Empty(NotModelFeeds(sources, model));
        Assert.Single(NotModelFeeds(sources, ["src/EquityBrief.Worker/Bars/BarFetcher.cs"]));
    }

    [Fact]
    public void AProviderImplementationIsAFeedFileThatIsNeitherAnInterfaceNorADouble()
    {
        // The permanent proof for the reader the reverse direction uses, in both
        // directions and over names rather than over the tree. It replaced a prefix
        // at 6.2, and a prefix over one provider's name is a reader that would have
        // failed on the first provider called something else with nothing wrong in
        // the check.
        Assert.All(
            new[]
            {
                "src/EquityBrief.Core/Providers/EodhdNewsFeed.cs",
                "src/EquityBrief.Core/Providers/SecEdgarFilingsArchiveFeed.cs",
            },
            file => Assert.True(IsAProviderImplementation(file), file));

        Assert.All(
            new[]
            {
                // An interface, which declares a feed and holds nothing.
                "src/EquityBrief.Core/Providers/IFundamentalsFeed.cs",
                // A recorded double, which answers from a capture.
                "src/EquityBrief.Core/Providers/RecordedFilingsArchiveFeed.cs",
                // A file in the folder that is not a feed at all.
                "src/EquityBrief.Core/Providers/ProviderCredentials.cs",
                // A feed-shaped name outside the folder, so the folder is doing
                // work and the suffix is not carrying the whole test.
                "src/EquityBrief.Worker/Bars/BackfillFeed.cs",
            },
            file => Assert.False(IsAProviderImplementation(file), file));

        // And a name beginning with a capital I that is not an interface is an
        // implementation, which is the case the interface test could swallow:
        // `IndexMembership` starts with the same letter.
        Assert.True(IsAProviderImplementation("src/EquityBrief.Core/Providers/IndexArchiveFeed.cs"));
    }

    [Fact]
    public void TheExemptionCoversTheFileItNamesAndNothingElse()
    {
        // Both directions, on constructed sources, because the real list is
        // empty and an empty list proves neither.
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs"] =
                "public sealed class EodhdBulkPriceFeed(HttpClient http) : IBulkPriceFeed { }",
            ["src/EquityBrief.Worker/Bars/Backfill.cs"] =
                "public sealed class Backfill { readonly HttpClient http = new(); }",
        };

        // Named, and the offence goes away. Not named, and it does not.
        Assert.Empty(Offences(sources, [.. sources.Keys]));

        var unnamed = Offences(sources, ["src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs"]);

        Assert.Contains(unnamed, offence => offence.Contains("Backfill.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(unnamed, offence => offence.Contains("EodhdBulkPriceFeed.cs", StringComparison.Ordinal));

        // And with nothing named, the check is the one that stood before the
        // carve-out. This is the assertion that fails if the exemption is ever
        // widened into a scan that stopped looking.
        Assert.Equal(2, Offences(sources, []).Count(offence => offence.Contains("HttpClient", StringComparison.Ordinal)));
    }

    [Fact]
    public void AModelCallIsNeverExemptHoweverTheFileIsNamed()
    {
        // The half that must not follow the other. The limits table puts model
        // calls at zero with no carve-out anywhere, so a file on the client list
        // reaching a model is still an offence.
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs"] =
                "public sealed class EodhdBulkPriceFeed(HttpClient http) : IBulkPriceFeed { const string M = \"deepseek\"; }",
        };

        var offences = Offences(sources, [.. sources.Keys]);

        Assert.Single(offences);
        Assert.Contains("deepseek", offences[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AFileMayHoldAClientOnlyByBeingAFeed()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/EquityBrief.Core/Providers/IBulkPriceFeed.cs"] =
                "public interface IBulkPriceFeed { int Requests { get; } }",
            ["src/EquityBrief.Core/Providers/INewsFeed.cs"] =
                "public interface INewsFeed { int Requests { get; } }",
            ["src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs"] =
                "public sealed class EodhdBulkPriceFeed(HttpClient http) : IBulkPriceFeed { }",
            ["src/EquityBrief.Worker/Bars/Backfill.cs"] =
                "public sealed class Backfill { }",
        };

        // The interfaces are read rather than listed, so this is what the check
        // knows about feeds and not a second statement of it.
        Assert.Equal(["IBulkPriceFeed", "INewsFeed"], FeedInterfaces(sources));

        Assert.Empty(NotFeeds(sources, ["src/EquityBrief.Core/Providers/EodhdBulkPriceFeed.cs"]));

        var wrong = NotFeeds(sources, ["src/EquityBrief.Worker/Bars/Backfill.cs"]);

        Assert.Single(wrong);
        Assert.Contains("A client belongs in a feed", wrong[0], StringComparison.Ordinal);

        // A name on the list that no scan reached is the quieter failure of the
        // two: it reads as an exemption that is simply not being used.
        var missing = NotFeeds(sources, ["src/EquityBrief.Core/Providers/Absent.cs"]);

        Assert.Single(missing);
        Assert.Contains("no such shipped file was scanned", missing[0], StringComparison.Ordinal);
    }

    [Fact]
    public void EveryFilePermittedToHoldAClientIsAFeedInTheShippedSource()
    {
        var sources = ShippedSource();

        Assert.True(
            FeedInterfaces(sources).Count >= 4,
            $"Read {FeedInterfaces(sources).Count} feed interfaces from the shipped source, expected at least 4.");

        Assert.Empty(NotFeeds(sources, MayHoldAClient));
    }

    // ---- the carve's second half, which is about the night ----
    //
    // The first half names the files a model may be reached from and says nothing about the
    // night. This half says the two things the decision says of the night: which lanes it may
    // reach, and that no step of it calls a model.
    // see: The night calls no model in any step, and a process it starts calls one on its own run

    // What the night may reach: the feeds the night's own record resolves. A model, paid or
    // local, a search, a company's financials and the filings archive are an open's, and a
    // night reaching one is a night whose cost is no longer the arithmetic's.
    internal static readonly Feed[] TheNightMayReach =
    [
        Feed.IndexMembership,
        Feed.BulkPrice,
        Feed.HistoricalPrice,
        Feed.SplitsAndDividends,
        Feed.EarningsCalendar,
        Feed.DividendCalendar,
        Feed.News,
    ];

    // A company's financials, reached by the night through the quarter fetcher and the estimates
    // fetcher and no other component: the fourth carve-out, carved by name, whose asks follow the
    // reporting calendar and stop at the step's own limit and the day's allowance, and the sixth,
    // whose asks follow the members a rule reading the estimates passes and stop at the allowance.
    // see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted
    // see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night
    internal static readonly (string Component, Feed Feed)[] CarvedByName =
    [
        (nameof(QuarterFetcher), Feed.CompanyFinancials),
        (nameof(EquityBrief.Worker.Filter.EstimatesFetcher), Feed.CompanyFinancials),
        // The seventh, the filings refresh after the close, which reads the archive's daily index and asks the facts
        // of the members that filed, free and from the SEC rather than the provider, bounded by its own limit.
        // see: The night refreshes the facts and the insiders' trades of the members that filed since its last read of the archive's daily index, after the close under its own limit
        (nameof(EquityBrief.Worker.Ledger.FilingsRefresher), Feed.FilingsArchive),
        // The eighth, the second sources the fetch asks for each member whose row the provider's day file refused,
        // once every file is read and at most twenty a night, free and neither the provider's.
        // see: A member's day bar the provider sends impossible is skipped and asked of Yahoo with Nasdaq's check once every file is read
        (nameof(BarFetcher), Feed.SubstituteBar),
        // The tenth, every member's estimate trend in the swing filter's step, a page of symbols a request at one
        // weighted call a symbol, the one carve whose weight grows with the index, as the operator allowed.
        // see: The night asks every member's estimate trend once a night in requests of a page of symbols
        (nameof(EquityBrief.Worker.Filter.TrendsFetcher), Feed.EstimateTrends),
        // From 21.13 WTI crude's daily closes for the market strip, one request a night to Yahoo's chart beside the provider's
        // market series, free and keyless, which the provider files no price of and no rule reads.
        // see: The market strip draws each market's close and its change on the day from the night's store, and Yahoo's delayed quote in the session
        (nameof(MarketSeriesFetcher), Feed.OilChart),
    ];

    static string NightSource() =>
        File.ReadAllText(Path.Combine(Repository.Root, "src", "EquityBrief.Worker", "Nightly.cs"));

    // The lanes the night's composition may not call, read off the components its own file
    // constructs and what each of them declares, so a component added to the night that
    // reaches a paid lane is found by its declaration rather than by a name kept here.
    // Comments are stripped first, because a sentence naming a component is not a use of it.
    internal static IReadOnlyList<string> LanesTheNightMayNotCall(
        string nightSource,
        IReadOnlyList<DeclaredComponent> components)
    {
        var constructed = Regex.Matches(SourceStatements.WithoutComments(nightSource), @"\bnew\s+([A-Z]\w*)\s*\(")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        return
        [
            .. components
                .Where(component => constructed.Contains(component.Name))
                .SelectMany(component => component.Access.Feeds
                    .Where(feed => !TheNightMayReach.Contains(feed) && !CarvedByName.Contains((component.Name, feed)))
                    .Select(feed => $"the night constructs {component.Name}, which reaches {feed}")),
        ];
    }

    // One run log row as the carve reads it.
    internal sealed record CostRow(string RunId, string Stage, int ModelCalls, string Spend, string Detail);

    // What a store's rows carry that the night may not: any spend, whose only source is a paid
    // call, and any model call, on whatever stage it is written, since no step calls one.
    internal static IReadOnlyList<string> CallsTheNightMayNotMake(IReadOnlyList<CostRow> rows)
    {
        var offences = new List<string>();

        foreach (var row in rows)
        {
            if (row.Spend != "0")
            {
                offences.Add($"{row.RunId} {row.Stage} spent {row.Spend}");
            }

            if (row.ModelCalls > 0)
            {
                offences.Add($"{row.RunId} {row.Stage} made {row.ModelCalls} model call(s)");
            }
        }

        return offences;
    }

    [Fact]
    public async Task AWholeRecordedNightCallsNoModelAndSpendsNothing()
    {
        // Over a whole recorded night rather than one stage of one, because the claim is
        // about the night and a stage run alone cannot say which steps a night runs.
        using var store = new TemporaryStore();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            FixtureFolder(),
            Index,
            FixedClock.At(Night, SessionZones.UnitedStates),
            new StringWriter(),
            new StringWriter(),
            "run-carve");

        Assert.Equal(0, code);

        var rows = CostRows(store.DatabaseFile);
        var night = rows.Where(row => row.RunId == "run-carve").ToArray();

        // The population, stated: every stage of the arithmetic writes a row under the
        // night's run, the facts step two.
        Assert.True(night.Length >= 17, $"The night wrote {night.Length} row(s), expected at least 17.");

        // No step called a model and nothing was spent, read off every row the store holds,
        // and no queue ran.
        Assert.Equal(0, night.Sum(row => row.ModelCalls));
        Assert.Empty(CallsTheNightMayNotMake(rows));
        Assert.DoesNotContain(night, row => row.Stage == EquityBrief.Api.Reading.RunScreen.QueueStage);

        // Which lane: the night's composition reaches nothing an open reaches.
        var components = ShippedComponents.All();

        Assert.True(components.Count >= 20, $"Read {components.Count} declared components, expected at least 20.");
        Assert.Empty(LanesTheNightMayNotCall(NightSource(), components));
    }

    [Fact]
    public void AModelCallOrASpendOnAnyRowIsReportedAndAQueueRowLicensesNone()
    {
        // The permanent proof, over constructed rows, since a recorded night holds neither and
        // its rows would prove only the empty case.
        const string NightRun = "night-x";

        CostRow[] clean =
        [
            new(NightRun, "fetch", 0, "0", ""),
            new(NightRun, "facts", 0, "0", ""),
            new(NightRun, "report", 0, "0", ""),
        ];

        Assert.Empty(CallsTheNightMayNotMake(clean));

        // A model call on an arithmetic stage.
        Assert.Contains("night-x facts made 1 model call(s)", CallsTheNightMayNotMake([.. clean, new(NightRun, "facts", 1, "0", "")]));

        // A model call on the stage the retired queue wrote, and on a pass it would have named:
        // neither is carved any more.
        const string Named = """{"completed":[{"ticker":"MSFT","runId":"a-pass"}]}""";

        Assert.Equal(
            2,
            CallsTheNightMayNotMake([.. clean, new(NightRun, EquityBrief.Api.Reading.RunScreen.QueueStage, 1, "0", Named), new("a-pass", "prose", 1, "0", "")]).Count);

        // Any spend at all, on any row.
        Assert.Single(CallsTheNightMayNotMake([.. clean, new("a-pass", "research call: The two cases", 0, "0.0021", "")]));
    }

    [Fact]
    public void ANightConstructingAComponentThatReachesAnOpensLaneIsReportedByWhatItDeclares()
    {
        var components = ShippedComponents.All();

        // The spend cap, which holds the research model.
        Assert.Contains(
            LanesTheNightMayNotCall("steps = [ new(\"x\", () => new SpendCap(feed, caps, clock, db).AskAsync(request)) ];", components),
            offence => offence.Contains("SpendCap", StringComparison.Ordinal) && offence.Contains(nameof(Feed.ResearchModel), StringComparison.Ordinal));

        // The research runner, which fetches a name's filings, and the fundamentals fetcher.
        Assert.Contains(
            LanesTheNightMayNotCall("new ResearchRunner(judge, writer, cap, checker, themes, archive, news, lane, clock, db)", components),
            offence => offence.Contains(nameof(Feed.FilingsArchive), StringComparison.Ordinal));
        Assert.Contains(
            LanesTheNightMayNotCall("new FundamentalsFetcher(feed, clock, db, archive)", components),
            offence => offence.Contains(nameof(Feed.CompanyFinancials), StringComparison.Ordinal));

        // The theme runner, which searches.
        Assert.Contains(
            LanesTheNightMayNotCall("new ThemeResearchRunner(cap, checker, search, list, pricing, clock, db)", components),
            offence => offence.Contains(nameof(Feed.SearchTool), StringComparison.Ordinal));

        // The prose writer, which reaches the local model, which the night no longer may.
        Assert.Contains(
            LanesTheNightMayNotCall("new ProseWriter(model, settings, lane, clock, db)", components),
            offence => offence.Contains(nameof(Feed.LocalModel), StringComparison.Ordinal));

        // From 20.2 the ninth carve-out, the local run and its release fetch, carved by no name since no night constructs
        // either: a night that did is found by the local model and the filings archive each declares.
        // see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
        Assert.Contains(
            LanesTheNightMayNotCall("new LocalRun(feed, settings, clock, db, root, pause, fetch)", components),
            offence => offence.Contains(nameof(Feed.LocalModel), StringComparison.Ordinal));
        Assert.Contains(
            LanesTheNightMayNotCall("new ReleaseFetch(archive, clock, db, root)", components),
            offence => offence.Contains("ReleaseFetch", StringComparison.Ordinal) && offence.Contains(nameof(Feed.FilingsArchive), StringComparison.Ordinal));

        // And a comment naming one is not a construction of it.
        Assert.Empty(LanesTheNightMayNotCall("// new SpendCap(feed, caps, clock, db) is not built here", components));
    }

    [Fact]
    public async Task ANightsRequestCountDoesNotGrowWithTheUniverse()
    {
        // The half that carries the claim, and it is measured over two
        // populations rather than one. A single run proves a number; two runs
        // over different member counts prove the number is not a function of
        // the population, which is what the limit actually says.
        var (three, threeCount) = await NightAsync(members: null);
        var (two, twoCount) = await NightAsync(members: "AAPL");

        Assert.Equal(4, threeCount);
        Assert.Equal(3, twoCount);

        // The universe halved and the request count did not move.
        Assert.Equal(three.Requests, two.Requests);
        Assert.Equal(1, three.Requests);
        Assert.Equal(0, three.ModelCalls);
        Assert.Equal(0, two.ModelCalls);
    }

    [Fact]
    public async Task ARecordedNightAtOneRuleVersionAndAtTheFullestRegisterMakesTheSameRequestsAndNoModelCall()
    {
        // The rule versions step's half of the property. A version adds
        // arithmetic, the level and ladder stages replayed from stored bars, so a
        // night's cost grows with versions times names and never with a request.
        // Measured over two whole recorded nights, one with a single version open
        // and one with every rule at its cap, rather than stated.
        var one = await NightWithVersionsAsync(fullest: false);
        var full = await NightWithVersionsAsync(fullest: true);

        Assert.Equal(0, one.Code);
        Assert.Equal(0, full.Code);

        // The windows each night had open, and the versions among them the scorer
        // replays: one beside its live window, and the fullest register's thirteen
        // beside five, one of them the merge distance's, as the step's row says.
        var replayed = Core.Rules.RuleVersions.MostAtOnce - Core.Rules.LadderRules.All.Count;

        Assert.Equal((2, 1), (one.Open, one.Replayed));
        Assert.Equal((Core.Rules.RuleVersions.MostAtOnce, replayed), (full.Open, full.Replayed));
        Assert.Contains("1 replayed with 0 of the merge distance", one.Detail, StringComparison.Ordinal);
        Assert.Contains(
            FormattableString.Invariant($"{replayed} replayed with 1 of the merge distance"),
            full.Detail,
            StringComparison.Ordinal);

        // The arithmetic grew with the versions: the step wrote a score per
        // version per name the night listed, over the same names both nights.
        Assert.Equal((FixtureExpectation.CurrentMembers.Length, FixtureExpectation.CurrentMembers.Length), (one.Listed, full.Listed));
        Assert.Equal(one.Replayed * one.Listed, one.Scores);
        Assert.Equal(full.Replayed * full.Listed, full.Scores);

        // And the requests did not, counted off the feeds rather than off what each
        // step says of itself: every request is put on a step, the same count on
        // every step both nights, none on the version step, and one bulk file on
        // the fetch, since no session is missing between the backfill's last, a
        // Friday, and the night, the Tuesday after Labor Day.
        Assert.Equal(one.FeedRequests, one.ByStep.Values.Sum());
        Assert.Equal(full.FeedRequests, full.ByStep.Values.Sum());
        Assert.Equal(Steps(one.ByStep), Steps(full.ByStep));
        Assert.Equal((0, 0), (one.ByStep.GetValueOrDefault(Worker.Rules.RuleVersionScorer.Stage), full.ByStep.GetValueOrDefault(Worker.Rules.RuleVersionScorer.Stage)));
        Assert.Equal(1, one.ByStep[BarFetcher.Stage]);
        Assert.Equal((0L, 0L), (one.ModelCalls, full.ModelCalls));
    }

    // A whole recorded night over a store whose windows were opened through the
    // scorer an hour before it, as the verb opens them, over feeds that put each
    // request on the step it was made on.
    static async Task<(int Code, int Open, int Replayed, long Listed, long Scores, IReadOnlyDictionary<string, int> ByStep, int FeedRequests, string Detail, long ModelCalls)> NightWithVersionsAsync(bool fullest)
    {
        using var store = new TemporaryStore().Migrated();

        var scorer = new Worker.Rules.RuleVersionScorer(FixedClock.At(Night.AddHours(-1), SessionZones.UnitedStates), store.DatabaseFile);
        var rules = fullest ? Core.Rules.LadderRules.All : [Core.Rules.LadderRules.NearExitSkip];

        foreach (var rule in rules)
        {
            Assert.Null(await scorer.OpenLiveAsync(rule, $"open-{rule}-live"));

            var versions = fullest ? Core.Rules.RuleVersions.MostFor(rule) - 1 : 1;

            for (var at = 1; at <= versions; at++)
            {
                var parameters = Worker.Rules.RuleVersionScorer.LiveParameters(rule)
                    .ToDictionary(pair => pair.Key, pair => pair.Key is "nearExitInTypicalDays" or "typicalMoveMultiple" or Core.Ladders.TrendSeries.NightsTheNewLabelHolds ? pair.Value + at : 1 - pair.Value, StringComparer.Ordinal);

                Assert.Null(await scorer.OpenAsync(rule, FormattableString.Invariant($"v{at}"), parameters, FormattableString.Invariant($"open-{rule}-{at}")));
            }
        }

        const string RunId = "run-versions";

        var attributed = new StepAttributedFeeds(NightFeeds.FromFixture(FixtureFolder()), store.DatabaseFile, RunId);

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            attributed.Feeds,
            Index,
            FixedClock.At(Night, SessionZones.UnitedStates),
            new StringWriter(),
            new StringWriter(),
            RunId);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        long Scalar(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        string Detail()
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT detail FROM run_log WHERE run_id = '{RunId}' AND stage = '{Worker.Rules.RuleVersionScorer.Stage}';";
            return (string)command.ExecuteScalar()!;
        }

        var open = Core.Rules.RuleVersions.OpenAt(await scorer.VersionsAsync(), Night);

        return (
            code,
            open.Count,
            open.Count(row => row.Version != Core.Rules.RuleVersions.Live),
            Scalar("SELECT COUNT(*) FROM listing;"),
            Scalar("SELECT COUNT(*) FROM version_score;"),
            attributed.ByStep(),
            attributed.Inner.Requests,
            Detail(),
            Scalar($"SELECT IFNULL(SUM(model_calls), 0) FROM run_log WHERE run_id = '{RunId}';"));
    }

    // The reader the night's figure rests on, over rows written here: a request is put on
    // the step whose row the run writes next, and one made before any row after it on none.
    [Fact]
    public async Task AFeedRequestIsCountedOnTheStepWhoseRunLogRowFollowsIt()
    {
        using var store = new TemporaryStore().Migrated();

        var attributed = new StepAttributedFeeds(NightFeeds.FromFixture(FixtureFolder()), store.DatabaseFile, "r");

        void Row(string stage) =>
            store.Execute(
                "INSERT INTO run_log (run_id, stage, started_at, ended_at, outcome, rows_written, model_calls, network_requests, spend, detail) " +
                $"VALUES ('r', '{stage}', '2026-09-08T21:10:00Z', '2026-09-08T21:10:00Z', 'ok', 0, 0, 0, '0', '');");

        Row(BarFetcher.Stage);
        Row("news-pulse");

        await attributed.Feeds.Historical.BarsAsync("AAPL", new DateOnly(2025, 9, 4), new DateOnly(2026, 9, 4));

        Row(Worker.Rules.RuleVersionScorer.Stage);

        await attributed.Feeds.Historical.BarsAsync("AAPL", new DateOnly(2025, 9, 4), new DateOnly(2026, 9, 4));

        Row("close");

        Assert.Equal($"close=1; {Worker.Rules.RuleVersionScorer.Stage}=1", Steps(attributed.ByStep()));
        Assert.Equal(2, attributed.Inner.Requests);
    }

    static string Steps(IReadOnlyDictionary<string, int> byStep) =>
        string.Join("; ", byStep.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => FormattableString.Invariant($"{pair.Key}={pair.Value}")));

    // The feeds a night runs on, each wrapped so the requests a call makes are put on the
    // step it was made on. A step writes its run log row after its requests, so a call is
    // read against how many rows the run holds when it starts: with k rows written, the
    // requests belong to the step whose row is the next one, row k plus one. A call that
    // throws is counted as one that answers, since a refused request was still made.
    sealed class StepAttributedFeeds
    {
        readonly string databaseFile;
        readonly string runId;
        readonly List<(long Written, int Made)> calls = [];

        internal StepAttributedFeeds(NightFeeds inner, string databaseFile, string runId)
        {
            this.databaseFile = databaseFile;
            this.runId = runId;
            Inner = inner;
            Feeds = new NightFeeds(
                new Membership(inner.Membership, this),
                new Historical(inner.Historical, this),
                new Bulk(inner.Bulk, this),
                new Corporate(inner.Corporate, this),
                new Calendar(inner.Calendar, this),
                new News(inner.News, this),
                new Companies(inner.Fundamentals, this),
                new Market(inner.Market, this));
        }

        internal NightFeeds Inner { get; }

        internal NightFeeds Feeds { get; }

        // The requests on each step, read off the run's rows in the order they were written.
        internal IReadOnlyDictionary<string, int> ByStep()
        {
            var stages = new List<string>();

            using (var connection = new SqliteConnection($"Data Source={databaseFile}"))
            {
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT stage FROM run_log WHERE run_id = $run ORDER BY rowid;";
                command.Parameters.AddWithValue("$run", runId);

                using var reader = command.ExecuteReader();

                while (reader.Read())
                {
                    stages.Add(reader.GetString(0));
                }
            }

            return calls
                .Where(call => call.Made > 0)
                .GroupBy(call => call.Written < stages.Count ? stages[(int)call.Written] : "no row after it", StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Sum(call => call.Made), StringComparer.Ordinal);
        }

        async Task<T> Counted<T>(Func<int> requests, Func<Task<T>> call)
        {
            long written;

            using (var connection = new SqliteConnection($"Data Source={databaseFile}"))
            {
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT COUNT(*) FROM run_log WHERE run_id = $run;";
                command.Parameters.AddWithValue("$run", runId);
                written = (long)command.ExecuteScalar()!;
            }

            var before = requests();

            try
            {
                return await call();
            }
            finally
            {
                calls.Add((written, requests() - before));
            }
        }

        sealed class Membership(IIndexMembershipFeed inner, StepAttributedFeeds counted) : IIndexMembershipFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<IndexConstituent>> ConstituentsAsync(string indexCode, CancellationToken cancellationToken = default) =>
                counted.Counted(() => inner.Requests, () => inner.ConstituentsAsync(indexCode, cancellationToken));
        }

        sealed class Historical(IHistoricalBarFeed inner, StepAttributedFeeds counted) : IHistoricalBarFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<ProviderBar>> BarsAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
                counted.Counted(() => inner.Requests, () => inner.BarsAsync(ticker, from, to, cancellationToken));
        }

        sealed class Bulk(IBulkPriceFeed inner, StepAttributedFeeds counted) : IBulkPriceFeed
        {
            public int Requests => inner.Requests;

            public IReadOnlyList<string> NotSessions => inner.NotSessions;

            public IReadOnlyList<UnreadableRow> Unreadable => inner.Unreadable;

            public Task<IReadOnlyList<BulkBar>> RowsAsync(string exchange, DateOnly session, CancellationToken cancellation = default) =>
                counted.Counted(() => inner.Requests, () => inner.RowsAsync(exchange, session, cancellation));
        }

        sealed class Corporate(ICorporateActionFeed inner, StepAttributedFeeds counted) : ICorporateActionFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<CorporateAction>> ActionsAsync(string exchange, DateOnly session, CancellationToken cancellation = default) =>
                counted.Counted(() => inner.Requests, () => inner.ActionsAsync(exchange, session, cancellation));
        }

        sealed class Calendar(IEarningsCalendarFeed inner, StepAttributedFeeds counted) : IEarningsCalendarFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<CalendarEvent>> EventsAsync(DateOnly from, DateOnly to, CancellationToken cancellation = default) =>
                counted.Counted(() => inner.Requests, () => inner.EventsAsync(from, to, cancellation));
        }

        sealed class News(INewsFeed inner, StepAttributedFeeds counted) : INewsFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<NewsArticle>> ArticlesAsync(DateOnly from, DateOnly to, CancellationToken cancellation = default) =>
                counted.Counted(() => inner.Requests, () => inner.ArticlesAsync(from, to, cancellation));
        }

        sealed class Companies(IFundamentalsFeed inner, StepAttributedFeeds counted) : IFundamentalsFeed
        {
            public int Requests => inner.Requests;

            public Task<CompanyFundamentals> FundamentalsAsync(string ticker, CancellationToken cancellation = default) =>
                counted.Counted(() => inner.Requests, () => inner.FundamentalsAsync(ticker, cancellation));
        }

        sealed class Market(IMarketSeriesFeed inner, StepAttributedFeeds counted) : IMarketSeriesFeed
        {
            public int Requests => inner.Requests;

            public Task<IReadOnlyList<ProviderBar>> SeriesAsync(string series, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
                counted.Counted(() => inner.Requests, () => inner.SeriesAsync(series, from, to, cancellationToken));
        }
    }

    [Fact]
    public async Task TheRunLogRecordsTheNightsCostRatherThanTheTestAssertingIt()
    {
        // A green report is a statement about the build and never about the
        // running system. The cost of a night is a property of the run, so it
        // is read back off the store the night wrote, which is the same row the
        // operator reads on the run page.
        using var store = await StoredAsync(null);

        await new BarFetcher(
            RecordedBulkPriceFeed.FromFolder(FixtureFolder()),
            FixedClock.At(Night, SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-night");

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT stage, model_calls, network_requests FROM run_log WHERE run_id = 'run-night';";

        var stages = new List<(string Stage, long Model, long Network)>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            stages.Add((reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2)));
        }

        var fetch = Assert.Single(stages, row => row.Stage == BarFetcher.Stage);

        Assert.Equal(0, fetch.Model);
        Assert.Equal(1, fetch.Network);

        // Every steady-state stage, not only the one this test ran. The
        // backfill is carved out of the per-name rule by the limits row and is
        // not a steady-state stage, so it is named here rather than skipped.
        Assert.All(stages, row => Assert.Equal(0, row.Model));
        Assert.DoesNotContain(stages, row => row.Stage == Backfill.Stage);
    }

    [Fact]
    public async Task TheBackfillIsCarvedOutAndSaysSoInItsOwnRow()
    {
        // Contradiction B's resolution, asserted rather than trusted. The
        // backfill does make one request per name, which the steady-state limit
        // would forbid, and the limits row carves it out. A check that read the
        // limit without the carve-out would fail on a rule nobody meant.
        using var store = await StoredAsync(null);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT network_requests FROM run_log WHERE stage = $stage;";
        command.Parameters.AddWithValue("$stage", Backfill.Stage);

        Assert.Equal(4L, (long)command.ExecuteScalar()!);

        var limits = Corpus.Read("docs/ARCHITECTURE.html");

        // The per-name carve-outs. The estimates are the newest and are counted over constructed
        // nights in the freeze's own expectations. The quarters fetch is the fourth and is counted night by night
        // over constructed nights below. The night's own request is the third and is asserted
        // under `nightly-run`, which reads its own row's calls and requests. The refetch is the
        // second and was found at 1.6: it makes one request per name whose adjusted
        // prices an action moved, and from the 6.0 ruling a suspect name's
        // retries on the nights after, so it is bounded by the actions of the day
        // and of the retry nights before it rather than by the universe. It is
        // carved rather than the rule loosened, because a night that refetched
        // every name would satisfy a loosened rule.
        Assert.Contains("the backfill, the corporate action refetch, the quarters fetch in the swing filter's step, the night's own requests and the estimates of each member a rule reading them passes on everything else carved out of it", limits, StringComparison.Ordinal);
        Assert.Contains($"bounded by the actions of the day and of the {CorporateActionChecker.RetryNights} nights before it, and by one request every {CorporateActionChecker.WeeklyRetryDays} days for each name whose retries are spent, rather than by the universe", limits, StringComparison.Ordinal);
        Assert.Contains($"A name it stored nothing for is asked for again on each of the {Backfill.RetryNights} nights after the first and then every {Backfill.WeeklyRetryDays} days until one stores its year or the name leaves the index", limits, StringComparison.Ordinal);
    }

    static System.Text.Json.JsonElement Expected(string stage) =>
        System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureFolder(), "expectations", stage + ".json"))).RootElement;

    [Fact]
    public async Task ASuspectNameCostsOneRequestOnEachNightOfItsRetriesAndOneAWeekOnceTheyAreSpent()
    {
        // The ruling 6.0 owed and 6.11 found unwritten. From the phase 5 sign-off a name
        // whose refetch failed was asked for again on every night after, so a failure that
        // lasted made one per-name request on the nightly path on each night it lasted,
        // and section 17's bound by the day's actions had stopped being true. Measured here
        // night by night over a name whose refetch fails every time it is asked, against a
        // sequence derived from the decision rather than frozen from a run: one request on
        // the action's night and on each retry night, none once the retries are spent, and
        // one again when another action lands.
        // see: A suspect name is asked for again on the five nights after it is marked and weekly after that, and its own page, its row on tonight's list and the run page say so until a refetch succeeds
        var expected = Expected("suspect-retries");
        var name = expected.GetProperty("failingName").GetString()!;
        var nights = expected.GetProperty("nights").EnumerateArray().ToArray();

        Assert.Equal(CorporateActionChecker.RetryNights, expected.GetProperty("retryNights").GetInt32());
        Assert.Equal(CorporateActionChecker.WeeklyRetryDays, expected.GetProperty("weeklyRetryDays").GetInt32());

        var first = DateOnly.ParseExact(expected.GetProperty("firstActionSession").GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var sessions = CorporateActions.SessionsFrom(first, nights.Length);

        // The sessions the expectation writes out so its weeks can be read are the exchange's,
        // read off the closure table here, so a week the table moves moves the test with it.
        Assert.Equal(
            nights.Select(plan => plan.GetProperty("session").GetString()!),
            sessions.Select(session => session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        using var store = await StoredAsync(null);

        var spentOn = new List<int>();

        for (var night = 0; night < nights.Length; night++)
        {
            var plan = nights[night];
            var runId = $"night-{night}";

            // An action on the name on the nights the plan lands one, and none on the rest.
            var actions = new CorporateActions.ActionOnSessions(name, plan.GetProperty("actionLands").GetBoolean() ? [sessions[night]] : []);
            var history = new RecordedHistoricalBarFeed(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

            var outcome = await new CorporateActionChecker(actions, history, FixedClock.At(CorporateActions.NightOn(sessions[night]), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, runId);

            // The per-name figure the carve-out is about, on the outcome and on the row the
            // run page reads, where the action feed's own request is the rest.
            Assert.True(
                plan.GetProperty("requests").GetInt32() == outcome.RefetchRequests,
                $"Night {night}, " + sessions[night].ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) +
                $", asked for {name} {outcome.RefetchRequests} time(s), expected {plan.GetProperty("requests").GetInt32()}.");

            using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
            connection.Open();

            using var row = connection.CreateCommand();
            row.CommandText = "SELECT network_requests FROM run_log WHERE run_id = $r AND stage = $s;";
            row.Parameters.AddWithValue("$r", runId);
            row.Parameters.AddWithValue("$s", CorporateActionChecker.Stage);

            Assert.Equal((long)(actions.Requests + outcome.RefetchRequests), (long)row.ExecuteScalar()!);

            using var state = connection.CreateCommand();
            state.CommandText = "SELECT state, retries FROM series_state WHERE ticker = $t;";
            state.Parameters.AddWithValue("$t", name);

            using var reader = state.ExecuteReader();

            Assert.True(reader.Read());
            Assert.Equal(CorporateActionChecker.Suspect, reader.GetString(0));
            Assert.Equal(plan.GetProperty("retries").GetInt32(), reader.GetInt32(1));

            Assert.Equal(plan.GetProperty("spent").GetBoolean(), (outcome.Spent ?? []).Any(spent => spent.Ticker == name));

            if (plan.GetProperty("spent").GetBoolean())
            {
                spentOn.Add(night);
            }
        }

        // The bound itself. Over one action's first nights, from its night through its last
        // nightly retry, one request each and no more.
        var firstNights = nights.Take(CorporateActionChecker.RetryNights + 1).Sum(plan => plan.GetProperty("requests").GetInt32());

        Assert.Equal(expected.GetProperty("requestsOverTheFirstNights").GetInt32(), firstNights);
        Assert.Equal(CorporateActionChecker.RetryNights + 1, firstNights);
        Assert.NotEmpty(spentOn);

        // And after them, until the next action lands, each request falls on the first session
        // on or after the one before it and the week, worked out here from the closure table
        // rather than read off the expectation, so the two statements of the rule are held to
        // each other.
        var next = Array.FindIndex(nights, 1, plan => plan.GetProperty("actionLands").GetBoolean());
        var asked = Enumerable.Range(0, next)
            .Where(night => nights[night].GetProperty("requests").GetInt32() > 0)
            .Select(night => sessions[night])
            .ToArray();

        Assert.True(asked.Length >= CorporateActionChecker.RetryNights + 3, $"The nights reach {asked.Length - CorporateActionChecker.RetryNights - 1} weekly retries, fewer than two.");

        for (var at = CorporateActionChecker.RetryNights + 1; at < asked.Length; at++)
        {
            var due = asked[at - 1].AddDays(CorporateActionChecker.WeeklyRetryDays);

            while (!ExchangeClosures.IsSession(due))
            {
                due = due.AddDays(1);
            }

            Assert.Equal(due, asked[at]);
        }

        // And the two places the figure is stated for a reader, held to the constant so
        // neither moves alone.
        var carve = ArchitectureTables
            .In(File.ReadAllText(Repository.Architecture))
            .Single(table => table.Heading == Scope.LimitsTable)
            .Body.Single(cells => cells.Count > 2 && cells[0] == "Per-name network calls in the nightly run");

        Assert.Contains($"asked for again on each of the {CorporateActionChecker.RetryNights} nights after the one that marked it and then every {CorporateActionChecker.WeeklyRetryDays} days", carve[2], StringComparison.Ordinal);
        Assert.Contains($"one action costs {CorporateActionChecker.RetryNights + 1} requests over the {CorporateActionChecker.RetryNights + 1} nights from the one it lands on and 1 every {CorporateActionChecker.WeeklyRetryDays} days after that", carve[2], StringComparison.Ordinal);

        var runbook = Corpus.Read("docs/RUNBOOK.md");

        Assert.Contains($"asks for the name's year again on each of the next {CorporateActionChecker.RetryNights} nights", runbook, StringComparison.Ordinal);
        Assert.Contains($"the refetch has failed on {CorporateActionChecker.RetryNights + 1} nights running", runbook, StringComparison.Ordinal);
        Assert.Contains($"asks for it again {CorporateActionChecker.WeeklyRetryDays} days after the session it was last asked for", runbook, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANameTheBackfillStoresNothingForCostsOneRequestOnEachNightOfItsRetriesAndOneAWeekAfter()
    {
        // The backfill's carve-out for a name the provider serves nothing: one request on the
        // night it is first asked for and on each of the nights after it the schedule allows,
        // then one on the first night whose session is the week after the session it was last
        // asked for, counted night by night over a constructed member.
        // see: A name the backfill stored nothing for is asked for again on the five nights after and weekly after that, and its page and the run page say so until one stores its year
        using var store = await StoredAsync(null);

        store.Execute("INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('GSPC', 'ZZZZ', '2020-01-02', NULL, '2026-09-01T23:30:00Z');");

        var history = new NoYearHistoricalFeed(RecordedHistoricalBarFeed.FromFolder(FixtureFolder()), "ZZZZ");
        var requests = new List<int>();

        for (var night = 1; night <= 15; night++)
        {
            var outcome = await new Backfill(history, FixedClock.At(Backfilled.AddDays(night), SessionZones.UnitedStates), store.DatabaseFile)
                .RunAsync(Index, $"night-{night:D2}");

            requests.Add(outcome.Requests);
        }

        Assert.Equal(
            [.. Enumerable.Repeat(1, Backfill.RetryNights + 1), .. Enumerable.Repeat(0, Backfill.WeeklyRetryDays - 1), 1, 0, 0],
            requests);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var logged = connection.CreateCommand();
        logged.CommandText = "SELECT SUM(network_requests) FROM run_log WHERE stage = $s AND run_id LIKE 'night-%';";
        logged.Parameters.AddWithValue("$s", Backfill.Stage);

        Assert.Equal((long)requests.Sum(), (long)logged.ExecuteScalar()!);

        Assert.Contains(
            $"the backfill asks again on each of the next {Backfill.RetryNights} nights and then on the first night {Backfill.WeeklyRetryDays} or more days after the session it was last asked for",
            Corpus.Read("docs/RUNBOOK.md"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetentionDropsWhatFellOutOfTheWindowAndNothingInside()
    {
        // The Bar history kept note, both clauses. It stood in BarFetcherTests,
        // where it ran, passed and backed no verdict, because a check's tests
        // are the ones its carrier declares. Moved rather than copied.
        //
        // The boundary is the session the file is for, less a year, so a replay
        // drops what that night would have dropped rather than what tonight
        // would. 2026-09-08 less a year is 2025-09-08, and the stored year
        // starts on 2025-09-05, so three sessions fall out per name.
        using var store = await StoredAsync(null);

        var outcome = await new BarFetcher(
            RecordedBulkPriceFeed.FromFolder(FixtureFolder()),
            FixedClock.At(Night, SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-retention");

        Assert.Equal(new DateOnly(2025, 9, 8), outcome.Oldest);

        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var oldest = connection.CreateCommand();
        oldest.CommandText = "SELECT MIN(session_date) FROM bar;";

        var kept = (string)oldest.ExecuteScalar()!;

        Assert.True(
            string.CompareOrdinal(kept, "2025-09-08") >= 0,
            $"The oldest stored session is {kept}, which is inside the window the drop should have cleared.");

        using var below = connection.CreateCommand();
        below.CommandText = "SELECT COUNT(*) FROM bar WHERE session_date < '2025-09-08';";

        Assert.Equal(0L, (long)below.ExecuteScalar()!);

        // And none inside it went. The row states two things and this is the
        // second: everything below the boundary is gone and nothing above it is.
        using var inside = connection.CreateCommand();
        inside.CommandText = "SELECT COUNT(*) FROM bar WHERE session_date >= '2025-09-08' AND ticker = 'AAPL';";

        Assert.True(
            (long)inside.ExecuteScalar()! > 200,
            "AAPL holds fewer than 200 sessions inside the window, so the drop took more than it should have.");

        // And the drop is measured rather than reported: it is the difference
        // in the table's own row count across the transaction.
        Assert.True(outcome.RowsDropped > 0, "Nothing was dropped, so the retention path never ran.");
    }

    // ---- the weighted-call budget, every clause of its note ----
    //
    // Asserted here and not in the feed tests, because a check's tests are the
    // ones its carrier declares.

    [Fact]
    public void EveryWeightAndTheAllowanceAreTheOnesTheRunbookStates()
    {
        // Read back rather than repeated, because a number stated in a document
        // and again in code is two places holding one fact.
        var runbook = Corpus.Read("docs/RUNBOOK.md");

        var stated = new Dictionary<string, string>
        {
            [nameof(ProviderWeights.DailyAllowance)] = $"{ProviderWeights.DailyAllowance.ToString("N0", CultureInfo.InvariantCulture)} weighted calls",
            [nameof(ProviderWeights.BulkEndOfDay)] = $"entire exchange costs {ProviderWeights.BulkEndOfDay}",
            [nameof(ProviderWeights.HistoricalPerTicker)] = $"single-ticker historical request costs {ProviderWeights.HistoricalPerTicker}",
            [nameof(ProviderWeights.Fundamentals)] = $"Fundamentals cost {ProviderWeights.Fundamentals} per ticker",
            [nameof(ProviderWeights.News)] = $"News costs {ProviderWeights.News}",
            [nameof(ProviderWeights.EarningsCalendar)] = $"The earnings calendar costs {ProviderWeights.EarningsCalendar} for a whole window",
            [nameof(ProviderWeights.DividendCalendar)] = $"The dividend calendar costs {ProviderWeights.DividendCalendar} a session",
            [nameof(ProviderWeights.Quote)] = $"A delayed quote costs {ProviderWeights.Quote} a listing",
            [nameof(ProviderWeights.EstimateTrends)] = $"The calendar trends endpoint costs {ProviderWeights.EstimateTrends} a symbol",
        };

        // Every figure the class holds, so a weight added to it is one read here.
        Assert.Equal(
            typeof(ProviderWeights).GetFields().Select(field => field.Name).Order(StringComparer.Ordinal),
            stated.Keys.Order(StringComparer.Ordinal));

        Assert.All(stated.Values, sentence => Assert.Contains(sentence, runbook, StringComparison.Ordinal));
        Assert.Contains($"cost {ProviderWeights.Fundamentals}.", runbook, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANightsWeightedTotalIsCountedInTheUnitsTheProviderBillsIn()
    {
        var feeds = NightFeeds.FromFixture(FixtureFolder());

        Assert.Equal(0, feeds.WeightedCalls);

        var calendar = FixtureExpectation.Of("calendar");
        var window = calendar.GetProperty("window");

        await feeds.Membership.ConstituentsAsync(Index);
        await feeds.Bulk.RowsAsync("US", new DateOnly(2026, 9, 8));
        await feeds.Corporate.ActionsAsync("US", new DateOnly(2026, 9, 8));
        await feeds.Calendar.EventsAsync(
            DateOnly.ParseExact(window.GetProperty("from").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly.ParseExact(window.GetProperty("to").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture));
        await feeds.Historical.BarsAsync("AAPL", new DateOnly(2025, 9, 4), new DateOnly(2026, 9, 4));
        await feeds.News.ArticlesAsync(new DateOnly(2026, 8, 25), new DateOnly(2026, 9, 8));
        await feeds.Fundamentals.FundamentalsAsync("AAPL");

        // The fixture holds no market series, so the index's is refused as a series the provider does not serve
        // is, and the request is made all the same.
        await Assert.ThrowsAsync<ProviderRefusal>(() => feeds.Market.SeriesAsync(MarketSeriesFetcher.Series[0], new DateOnly(2025, 8, 4), new DateOnly(2026, 9, 8)));

        // Every role the record composes has been asked, read off the record, so a
        // role added to it is one this total has to ask.
        var asked = typeof(NightFeeds).GetConstructors().Single().GetParameters().ToDictionary(
            role => role.Name!,
            role =>
            {
                var feed = typeof(NightFeeds).GetProperty(role.Name!)!.GetValue(feeds)!;

                return (int)feed.GetType().GetProperty(nameof(NightFeeds.Requests))!.GetValue(feed)!;
            });

        Assert.Empty(asked.Where(role => role.Value == 0).Select(role => role.Key));
        Assert.Equal(feeds.Requests, asked.Values.Sum());

        // One membership, one bulk and two action requests, one calendar window, one
        // ticker's history, one news request, one member's reported quarters and one
        // market series, which the historical endpoint answers at a ticker's weight.
        Assert.Equal(9, feeds.Requests);
        Assert.Equal(
            ProviderWeights.Fundamentals
            + ProviderWeights.BulkEndOfDay
            + (2 * ProviderWeights.BulkEndOfDay)
            + ProviderWeights.EarningsCalendar
            + ProviderWeights.HistoricalPerTicker
            + ProviderWeights.News
            + ProviderWeights.Fundamentals
            + ProviderWeights.HistoricalPerTicker,
            feeds.WeightedCalls);
        Assert.Equal(328, feeds.WeightedCalls);

        Assert.Equal(
            calendar.GetProperty("cost").GetProperty("weightedCalls").GetInt32(),
            feeds.Calendar.Requests * ProviderWeights.EarningsCalendar);

        var reason = ArchitectureTables
            .In(File.ReadAllText(Repository.Architecture))
            .Single(table => table.Heading == Scope.LimitsTable)
            .Body.Single(cells => cells.Count > 2 && cells[0] == "Weighted-call budget")[2];

        var example = Regex.Match(reason, @"says (\d+) where the provider says (\d+)\b");

        Assert.True(example.Success, $"The Weighted-call budget row gives no request count against a weighted count in digits: '{reason}'.");
        Assert.Equal(
            (feeds.Requests, feeds.WeightedCalls),
            (int.Parse(example.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(example.Groups[2].Value, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public async Task ANightAlreadyAtItsAllowanceStopsBeforeItsNextStepAndSaysWhy()
    {
        // The third clause, over a recorded run rather than a source scan. The
        // night arrives already at the allowance, which is what a second run on
        // a day the budget was spent looks like, and the stop is before the
        // first step rather than after some of them.
        using var store = new TemporaryStore().Migrated();

        var spent = new SpentBulkFeed(ProviderWeights.DailyAllowance / ProviderWeights.BulkEndOfDay);
        var feeds = NightFeeds.FromFixture(FixtureFolder()) with { Bulk = spent };

        Assert.Equal(ProviderWeights.DailyAllowance, feeds.WeightedCalls);

        var output = new StringWriter();
        var error = new StringWriter();

        var code = await Nightly.RunAsync(
            new StoreLocation(Path.GetDirectoryName(store.DatabaseFile)!),
            feeds,
            Index,
            FixedClock.At(Night, SessionZones.UnitedStates),
            output,
            error,
            "run-spent");

        Assert.Equal(1, code);

        // It says which step it stopped before, and what it had spent against
        // what it was allowed. A night that stopped without saying why is a
        // morning spent guessing whether the provider or the budget did it.
        var said = error.ToString();

        // Named against the night's first step, which is what makes the stop
        // precede every step rather than some of them. A run that stopped part
        // way through would name a later step and would have left run log rows
        // behind it, and the assertion below is the other half of that.
        Assert.Contains("stopped before step 'migrate'", said, StringComparison.Ordinal);
        Assert.Contains($"{ProviderWeights.DailyAllowance} weighted call(s)", said, StringComparison.Ordinal);
        Assert.Contains("Last night's bars are kept", said, StringComparison.Ordinal);

        // And it made no call. The feed was never asked, and no stage ran: the
        // one run log row is the stop itself, recorded against the step it
        // stopped before, which is the surface the operator reads it on. Until
        // the phase 5 sign-off this asserted the run log was empty, which was
        // the absence of the record rather than the presence of the stop.
        Assert.False(spent.Asked);
        Assert.Equal(["migrate"], Stages(store, "run-spent"));
        Assert.Equal(1, OutcomeCount(store, "run-spent", "stopped"));
    }

    static int OutcomeCount(TemporaryStore store, string runId, string outcome)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM run_log WHERE run_id = $run AND outcome = $outcome;";
        command.Parameters.AddWithValue("$run", runId);
        command.Parameters.AddWithValue("$outcome", outcome);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    static IReadOnlyList<string> Stages(TemporaryStore store, string runId)
    {
        using var connection = new SqliteConnection($"Data Source={store.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT stage FROM run_log WHERE run_id = $run;";
        command.Parameters.AddWithValue("$run", runId);

        var stages = new List<string>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            stages.Add(reader.GetString(0));
        }

        return stages;
    }

    sealed record NightCost(int Requests, int ModelCalls);

    // A feed that has already spent the day's allowance and has not been asked
    // for anything. It reports the requests a night earlier in the day made,
    // which is what the counter carries when a second night runs.
    sealed class SpentBulkFeed(int requests) : IBulkPriceFeed
    {
        internal bool Asked { get; private set; }

        public int Requests => requests;

        public IReadOnlyList<string> NotSessions => [];

        public Task<IReadOnlyList<BulkBar>> RowsAsync(
            string exchange,
            DateOnly session,
            CancellationToken cancellation = default)
        {
            Asked = true;

            throw new InvalidOperationException(
                "the night asked a feed for rows after it had reached the allowance, which is the " +
                "call the stop exists to prevent.");
        }
    }

    // A store holding the fixture's year. `members` names one ticker to leave
    // as the only member besides the departed, so the second run has a smaller
    // universe than the first.
    static async Task<TemporaryStore> StoredAsync(string? drop)
    {
        var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(Backfilled, SessionZones.UnitedStates);

        await new MembershipLoader(
            RecordedIndexMembershipFeed.FromFile(Path.Combine(FixtureFolder(), "index-constituents.json")),
            clock,
            store.DatabaseFile).LoadAsync(Index, "run-0");

        await new Backfill(
            RecordedHistoricalBarFeed.FromFolder(FixtureFolder()),
            clock,
            store.DatabaseFile).RunAsync(Index, "run-1");

        if (drop is not null)
        {
            // Marked as left rather than deleted, because membership has no
            // declared deleter and a name that leaves keeps its row.
            store.Execute($"UPDATE membership SET left = '2026-09-07' WHERE ticker = '{drop}';");
        }

        return store;
    }

    // The model calls are read off the rows the run wrote rather than written here. Until
    // 6.10 this returned a literal zero beside the request count, so the two assertions
    // that the night called no model compared that zero with itself and could not fail,
    // which the carve's second half found when it went to read the figure.
    static async Task<(NightCost Cost, int Members)> NightAsync(string? members)
    {
        using var store = await StoredAsync(members);

        var feed = RecordedBulkPriceFeed.FromFolder(FixtureFolder());
        var outcome = await new BarFetcher(
            feed,
            FixedClock.At(Night, SessionZones.UnitedStates),
            store.DatabaseFile).RunAsync(Index, "run-night");

        var calls = CostRows(store.DatabaseFile).Where(row => row.RunId == "run-night").Sum(row => row.ModelCalls);

        return (new NightCost(feed.Requests, calls), outcome.MembersStored);
    }

    // Every run log row as the carve reads it.
    internal static IReadOnlyList<CostRow> CostRows(string databaseFile)
    {
        using var connection = new SqliteConnection($"Data Source={databaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT run_id, stage, model_calls, spend, IFNULL(detail, '') FROM run_log ORDER BY rowid;";

        var rows = new List<CostRow>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new CostRow(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4)));
        }

        return rows;
    }
}
