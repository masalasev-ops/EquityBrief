using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the phase 24 seventh review's fourth defect: a book's card sized its holding at one per cent risked at the stop its exit
// places, where its account buys an equal share of the book. Worked by hand on the example account of $100,000: a book of 22
// buying at $91.98 takes $100,000 / 22 = $4,545.45, 49 shares costing $4,507.02; the risk sizing gave $1,000 / $9.99 = 100.
// see: A book's card states the shares its account buys, an equal share of its book whatever stop its exit places
public partial class ReadSurface
{
    [Fact]
    public void ABooksCardStatesTheSharesItsAccountBuysWhateverStopItsExitPlaces()
    {
        var example = AccountSettings.Example;

        Assert.Equal(22, PaperBooks.HoldingsOf(QualityRule.Name, 22));
        Assert.Equal(PaperBooks.BookHoldings, PaperBooks.HoldingsOf(HeavyweightRule.Name, null));
        Assert.Equal(PaperBooks.BookHoldings, PaperBooks.HoldingsOf(ImprovingRule.Name, null));
        Assert.Null(PaperBooks.HoldingsOf("drift", 22));

        var book = PositionSize.AsItsAccountBuys(example, 91.98m, 81.99m, 22, null)!;

        Assert.Equal(49L, book.Shares);
        Assert.Equal(4_507.02m, book.Value);
        Assert.True(book.WholeAtRisk);

        // The same as a plan of each strategy states on that strategy's own account.
        // see: Every page gives an order the shares its strategy's own account buys
        var accounts = new RuleAccounts(example, new Dictionary<string, decimal>(StringComparer.Ordinal) { [QualityRule.Name] = 100_000m, ["drift"] = 100_000m });

        string? WouldBuy(string family, int? stored) => accounts.SizeOf(family, null, 91.98m, 81.99m, PaperBooks.HoldingsOf(family, stored)) is { } plan ? OrderStatuses.MoneyOf(plan) : null;

        Assert.Equal("49 shares, $4,507", WouldBuy(QualityRule.Name, 22));

        // A rule's pick with no book still sizes by its risk at its stop: $1,000 over $9.99 is 100 shares.
        Assert.Equal(100L, PositionSize.AsItsAccountBuys(example, 91.98m, 81.99m, null, null)!.Shares);
        Assert.Equal("100 shares, $9,198, risking $999", WouldBuy("drift", null));
    }

    [Fact]
    public async Task AQualityCardReadsItsNightsHoldingsCountWhereItStoresNone()
    {
        using var store = PlanTradesStore();
        var night = "2026-10-05";

        store.Execute($"INSERT INTO quality_night (rule, index_code, session_date, members, scored, qualified, held, reshuffle, settings, fault) VALUES ('provisional', 'MID', '{night}', 400, 380, 30, 10, 1, '{{\"holdings\":10}}', NULL), ('{EquityBrief.Core.Candidates.FamilyRecords.LivePrefix}quality rule', 'MID', '{night}', 400, 380, 30, 22, 1, '{{\"holdings\":22}}', NULL);");
        store.Execute($"INSERT INTO decision_card (index_code, session_date, family, ticker, place, entry, stop, target, rule, settings, lines, record) VALUES ('MID', '{night}', '{QualityRule.Name}', 'DCI', 1, '91.98', '81.99', NULL, 'the live rule', '{{}}', '[]', NULL), ('MID', '{night}', 'breakout', 'BRK', 1, '50', '47', NULL, 'the live rule', '{{}}', '[]', NULL);");

        var cards = await new EquityBrief.Api.Reading.ReadApi(store.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).DecisionCardsAsync("MID", DateOnly.Parse(night, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(22, Assert.Single(cards, card => card.Ticker == "DCI").BookHoldings);
        Assert.Null(Assert.Single(cards, card => card.Ticker == "BRK").BookHoldings);
    }
}
