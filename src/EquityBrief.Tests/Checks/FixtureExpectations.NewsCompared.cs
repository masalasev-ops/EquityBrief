using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// A strategy's account with the news check beside the same account without it: what one holds over the other, in the four things that
// make it, each worked by hand from the trades given.
// see: Each strategy runs on paper without the news check beside its account
public partial class FixtureExpectations
{
    static StatementTrade Stated(string ticker, DateOnly listed, DateOnly bought, decimal buy, long shares, decimal worth, bool open = false, DateOnly? sold = null) =>
        new(new PaperTrade(ticker, bought, buy, null, sold, sold is null ? null : worth / shares, null, 0, Listed: listed), shares, buy * shares, worth, open, true);

    static PaperStatement StatementOf(params StatementTrade[] trades)
    {
        const decimal Started = 100_000m;

        var now = Started + trades.Sum(trade => trade.Result);

        return new PaperStatement(Started, now, now - trades.Where(trade => trade.Open).Sum(trade => trade.Worth), trades);
    }

    static HeldFill HeldOnTheFifth(string ticker, string state) => new("GSPC", "the live rule", SetupFamilies.Pullback, ticker, OrderReadNight, Jan(8), state, Jan(5), Jan(5));

    static HeldFill[] ThreeHeld() =>
    [
        HeldOnTheFifth("AAA", HeldFill.Ended) with { EndedOn = Jan(6), Reason = HeldWords.ToItsEnd },
        HeldOnTheFifth("BBB", HeldFill.Bought) with { FilledOn = Jan(6), Fill = 42m },
        HeldOnTheFifth("FFF", HeldFill.Ended) with { EndedOn = Jan(6), Reason = HeldWords.ToItsEnd },
    ];

    // The account without the check bought four: AAA, which lost $300; BBB at $40.00, up $150 so far; DDD, which made $250; and 100
    // shares of EEE, up $300. The one with it never bought AAA, bought BBB a day later at $42.00 and is down $47.50 on it, bought CCC
    // with the money kept free and made $480, had none left for DDD, and holds 110 shares of EEE. FFF, held by the news too, had no
    // money in either.
    static NewsCompared FourBuysCompared(params LostPick[] lost)
    {
        var without = StatementOf(
            Stated("AAA", OrderReadNight, Jan(5), 50m, 100, 4_700m, sold: Jan(8)),
            Stated("BBB", OrderReadNight, Jan(5), 40m, 100, 4_150m, open: true),
            Stated("DDD", Jan(6), Jan(7), 100m, 50, 5_250m, sold: Jan(12)),
            Stated("EEE", Jan(6), Jan(7), 30m, 100, 3_300m, open: true));
        var with = StatementOf(
            Stated("BBB", OrderReadNight, Jan(6), 42m, 95, 3_942.50m, open: true),
            Stated("CCC", Jan(5), Jan(6), 60m, 100, 6_480m, sold: Jan(13)),
            Stated("EEE", Jan(6), Jan(7), 30m, 110, 3_630m, open: true));

        return NewsCompared.Of(Jan(5), 100_000m, with, without, ThreeHeld(), (ticker, _) => ticker == "DDD" ? PaperAccount.UnderTheCash : null, lost);
    }

    [Fact]
    public void WhatTheNewsCheckMadeOfAnAccountIsFourThingsThatAddUpToWhatItHoldsOverTheOther()
    {
        var compared = FourBuysCompared();

        Assert.Equal((100_762.50m, 100_400m, 362.50m), (compared.With, compared.Without, compared.Net));
        Assert.Equal([("AAA", 300m), ("BBB", -197.50m)], compared.Stopped.Select(one => (one.Order.Ticker, one.Made)));
        Assert.Equal([("CCC", 480m)], compared.Instead.Select(trade => (trade.Trade.Ticker, trade.Result)));
        Assert.Equal([("DDD", 250m, PaperAccount.UnderTheCash)], compared.Passed.Select(one => (one.Without.Trade.Ticker, one.Without.Result, one.Why)));
        Assert.Equal([(330m, 300m)], compared.Resized.Select(one => (one.With.Result, one.Without.Result)));
        Assert.Equal((102.50m, 480m, -250m, 30m, true), (compared.Saved, compared.MadeInstead, compared.MadeByPassing, compared.MadeBySize, compared.AddsUp));

        // A buy whose cleared morning found no money for it says so, and counts what the check cost or saved as one never bought.
        var short_of_cash = NewsCompared.Of(Jan(5), 100_000m, StatementOf(), StatementOf(Stated("BBB", OrderReadNight, Jan(5), 40m, 100, 4_150m, open: true)), ThreeHeld(), (_, _) => PaperAccount.UnderTheCash, []);

        Assert.Equal([("BBB", -150m, PaperAccount.UnderTheCash)], short_of_cash.Stopped.Select(one => (one.Order.Ticker, one.Made, one.PassedWhy)));
        Assert.True(short_of_cash.AddsUp);

        // A book's order placed again at a later reshuffle is matched to the holding that order bought.
        var again = NewsCompared.Of(
            Jan(5),
            100_000m,
            StatementOf(Stated("BBB", Feb(1), Feb(2), 44m, 95, 4_275m, open: true)),
            StatementOf(Stated("BBB", OrderReadNight, Jan(5), 40m, 100, 4_500m, open: true)),
            [HeldOnTheFifth("BBB", HeldFill.Bought) with { PlacedOn = Feb(1), PlacedClose = 43m, FilledOn = Feb(2), Fill = 44m }],
            (_, _) => null,
            []);

        Assert.Equal([("BBB", 95L, -405m)], again.Stopped.Select(one => (one.Order.Ticker, one.With!.Shares, one.Made)));
        Assert.Empty(again.Instead);
        Assert.True(again.AddsUp);
    }
}
