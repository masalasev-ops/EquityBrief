using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;

using Xunit;

namespace EquityBrief.Tests.Checks;

// How each strategy's account sizes a trade, said on its own page in the plan it follows and in one line on the page that draws
// every account, and held to the shares the account buys: a price strategy's by what its stop would lose, a book's equal whatever
// its stop is.
// see: Each rule's paper account sizes a position by its risk and caps it at a tenth of the account, whatever a pick's card is capped at
// see: A book's card states the shares its account buys, an equal share of its book whatever stop its exit places
public partial class FixtureExpectations
{
    // The price each account is sized off, on the operator's choice that the page says it.
    const string CountedAtCost = " The account is counted as its cash plus what its open trades cost, not what they are worth today.";

    const string SizedByItsRisk = "By its risk: as many shares as would lose 1% of its account at its stop, but never more than 10% of its account in one stock." + CountedAtCost;

    static string SizedInParts(string parts) => $"Equal amounts: its account is split into {parts} of it goes into each stock, however far away its stop is. It does not size a trade by its risk.{CountedAtCost}";

    // A hundred dollars a share on an account of $100,000: with its stop at $50.00 a price strategy buys 20 shares, which would lose
    // $1,000 there, and with it at $99.00 a tenth of the account, 100 shares. A book's 45 shares, a 22nd of the account, and
    // Quality's 100, a tenth of it, stand at either stop, and no fifth of an account goes into one stock where a tenth is the most.
    [Theory]
    [InlineData(SetupFamilies.Pullback, null, 20, 100)]
    [InlineData(BreakoutRule.Name, null, 20, 100)]
    [InlineData(DriftRule.Name, null, 20, 100)]
    [InlineData(HeavyweightRule.Name, null, 45, 45)]
    [InlineData(ImprovingRule.Name, null, 45, 45)]
    [InlineData(QualityRule.Name, 10, 100, 100)]
    [InlineData(QualityRule.Name, 5, 100, 100)]
    public void AStrategyIsSaidToSizeATradeAsItsAccountBuysIt(string family, int? parts, int farStop, int nearStop)
    {
        var accounts = new RuleAccounts(AccountSettings.Example, new Dictionary<string, decimal>(StringComparer.Ordinal) { [family] = 100_000m });

        Assert.Equal((farStop, nearStop), (accounts.SizeOf(family, null, 100m, 50m, PaperBooks.HoldingsOf(family, parts))!.Shares, accounts.SizeOf(family, null, 100m, 99m, PaperBooks.HoldingsOf(family, parts))!.Shares));
        Assert.Equal(parts is { } split ? SizedInParts($"{split} equal parts, so 10%") : farStop == nearStop ? SizedInParts("22 equal parts, so about 4.5%") : SizedByItsRisk, HowItSizes.Of(family, 1m, parts));
    }

    // Every strategy together, in the pages' order, and one or one kind alone; the risk is the account's own.
    [Fact]
    public void EveryStrategysSizingIsSaidInOneLine()
    {
        const string Most = "No strategy puts more than 10% of its account in one stock. Each account is counted as its cash plus what its open trades cost, not what they are worth today.";

        Assert.Equal(
            "Bounce in an uptrend, Breakout and Strong earnings put up to 1% of their account at risk on a trade. Sector heavyweights, Quality at a fair price and Fundamentals put an equal amount in each stock and do not size by risk. " + Most,
            HowItSizes.OfAll([HeavyweightRule.Name, BreakoutRule.Name, SetupFamilies.Pullback, QualityRule.Name, DriftRule.Name, ImprovingRule.Name, BreakoutRule.Name], 1m));
        Assert.Equal("Breakout puts up to 1.37% of its account at risk on a trade. " + Most, HowItSizes.OfAll([BreakoutRule.Name], 1.37m));
        Assert.Equal("Quality at a fair price puts an equal amount in each stock and does not size by risk. " + Most, HowItSizes.OfAll([QualityRule.Name], 1m));
    }

    // The three indexes' seven strategies of the constructed store, each page's plan saying how its own account sizes a trade; the
    // page of every account saying it of them all; and no page saying that each of them risks 1%.
    [Fact]
    public async Task EachStrategysPageSaysHowItsOwnAccountSizesATrade()
    {
        using var store = await ThreeOrdersOfOneStrategy();

        await ChangesOf(store, OrderReadNight);

        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(OrderReadNight, 21, 30), SessionZones.UnitedStates));
        using var client = host.CreateClient();

        async Task<string> PageAsync(string route) => WebUtility.HtmlDecode(await client.GetStringAsync("/screens/" + route));

        var said = new List<string>();

        foreach (var universe in new[] { "500", "400", "600" })
        {
            foreach (var family in EveryStrategy)
            {
                var page = await PageAsync($"paper/rule/{family}?universe={universe}");

                said.Add($"{universe} {family}: " + string.Join(" and ", Regex.Matches(page, "<div class=\"k\">How it sizes a trade</div><div class=\"v\">(?<said>[^<]+)</div>").Select(row => row.Groups["said"].Value)));
                Assert.DoesNotContain("risked a trade. Change the account", page, StringComparison.Ordinal);
            }
        }

        Assert.Equal(
            string.Join("\n", new[] { "500", "400", "600" }.SelectMany(universe => EveryStrategy.Select(family => $"{universe} {family}: " + (HowItSells.IsBook(family) ? SizedInParts("22 equal parts, so about 4.5%") : SizedByItsRisk)))),
            string.Join("\n", said));

        var accounts = await PageAsync("paper/accounts?universe=400");

        Assert.Contains(
            "<span>Account <b>$100,000</b></span><span>Each rule trades its own copy of this account.</span><span data-sizes>Bounce in an uptrend, Breakout, Strong earnings and Short-term dip put up to 1% of their account at risk on a trade. "
                + "Sector heavyweights, Quality at a fair price and Fundamentals put an equal amount in each stock and do not size by risk. No strategy puts more than 10% of its account in one stock. Each account is counted as its cash plus what its open trades cost, not what they are worth today.</span><span>Your own trades can take up to 20% in one stock, your own limit.</span>",
            accounts,
            StringComparison.Ordinal);
        Assert.Contains("Each rule trades its own copy of a $100,000 account. Each row is what it started with", accounts, StringComparison.Ordinal);
        Assert.Contains("sized off its own account's value at its buy, by its risk or in equal amounts as its rule's page says, and never more than a tenth of that account in one stock;", accounts, StringComparison.Ordinal);

        // The account's own form says what reads each of its settings, on Accounts and on its page alike.
        const string Read = "Every rule's account starts with this size. The rules that size a trade by its risk read the risk here too, and your own trades are sized from all three.";

        Assert.Contains(Read, accounts, StringComparison.Ordinal);
        Assert.Contains(Read, await PageAsync("account"), StringComparison.Ordinal);
        Assert.Contains("Every figure is read from the paper accounts. Each order has the shares its own account buys, at most 10% of that account in one stock.", await PageAsync("paper/orders?universe=400"), StringComparison.Ordinal);
    }

    // The parts of Quality's account are the holdings its own registration states, so a rule of 20 says 20 before it has bought
    // anything; the risk is the one the account is worked at; and a variant's plan says nothing of a size, which is its rule's.
    [Fact]
    public void AStrategysPartsAndRiskAreItsOwnRegistrationsAndItsAccounts()
    {
        PaperAccountSource Source(string family, string words, string standing = PaperAccountView.Live) => new(words, family, standing, words, words, null, HowItSells.IsBook(family), [], null);

        CandidateRow Row(long id, string words, string evaluator, string parameters) => new(id, words, evaluator, "registered", null, new DateTimeOffset(2026, 12, 10, 15, 17, 6, TimeSpan.Zero), parameters);

        var plans = RevisionScreen.Plans(
            [Source(QualityRule.Name, "the live quality rule"), Source(QualityRule.Name, "a quality variant", PaperAccountView.Variant), Source(HeavyweightRule.Name, "the live heavyweights rule"), Source(BreakoutRule.Name, "the live breakout rule")],
            [
                Row(1, "the live quality rule", "quality-400", "{\"book\": 20, \"floor\": 7, \"sale\": 0, \"trend\": 0, \"valuation\": 1}"),
                Row(2, "a quality variant", "quality-400", "{\"book\": 10, \"floor\": 7, \"sale\": 0, \"trend\": 0, \"valuation\": 1}"),
                Row(3, "the live heavyweights rule", "heavyweight-400", "{}"),
            ],
            "MID",
            2m);

        Assert.Equal(
            [SizedInParts("20 equal parts, so 5%"), null, SizedInParts("22 equal parts, so about 4.5%"), SizedByItsRisk.Replace("1%", "2%", StringComparison.Ordinal)],
            new[] { "the live quality rule", "a quality variant", "the live heavyweights rule", "the live breakout rule" }.Select(key => plans[key].Sizes));
    }
}
