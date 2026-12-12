using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;

namespace EquityBrief.Tests.Reading;

// read-surface: every account marks an open trade from its own buy at the prices it traded. A rule's trade filled under its
// session's open is read against its fill and never the open, through the accounts' one work over a constructed store; a
// split since its buy moves its mark onto the shares the store holds now and a dividend moves none; and a trade no fill step
// marked, as the AI stock picker's accounts place them, is read against its buy and never its buy session's close.
// see: An open trade is marked from its own buy at the prices it traded, a split alone moving the mark
public partial class ReadSurface
{
    static void MarkBar(TemporaryStore store, string ticker, string session, string open, string close, string raw) =>
        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) " +
            $"VALUES ('{ticker}', '{session}', '{open}', '{open}', '{close}', '{close}', 1000, 'test', '{session}T21:00:00Z', '{raw}');");

    static async Task<(PaperTrade Trade, PaperWorked Worked)> MarkedTradeAsync(TemporaryStore store, string ticker)
    {
        var worked = await PaperWork.WorkAsync(new PaperReads(store.DatabaseFile), "GSPC", "S&P 500", true, new DateOnly(2026, 10, 2), null);

        var trades = worked.Sources.SelectMany(account => account.Trades).Select(one => one.Trade).ToArray();

        return (trades.FirstOrDefault(trade => trade.Ticker == ticker) ?? throw new InvalidOperationException(string.Join(", ", worked.Sources.Select(account => account.Key + ": " + string.Join(" ", account.Trades.Select(one => one.Trade.Ticker + "@" + one.Trade.Bought))))), worked);
    }

    static PaperPosition MarkedPosition(PaperTrade trade, PaperWorked worked) =>
        PaperAccount.Position(trade, new DateOnly(2026, 10, 2), worked.Sessions, (ticker, session) => worked.Closes.TryGetValue((ticker, session), out var close) ? close : null, 4);

    [Fact]
    public async Task ARulesOpenTradeFilledUnderItsOpenIsMarkedFromItsFillAndASplitAloneMovesTheMark()
    {
        // Listed on 1 Oct, its plan filling on 2 Oct at 96 on a day that opened at 100 and closed at 98: it stands at 98, two
        // per cent over what it paid. Marked from the open it would stand at 98 x 96 / 100 = 94.08, a loss.
        using (var store = await PaperVariantsStore())
        {
            Kept(store, ProvisionalBreakout, "breakout", "MK", "2026-10-01", null, null, null);
            store.Execute("UPDATE trade_fill SET fill = '96', filled_on = '2026-10-02' WHERE ticker = 'MK';");
            MarkBar(store, "MK", "2026-10-01", "99", "99", "99");
            MarkBar(store, "MK", "2026-10-02", "100", "98", "98");

            var (trade, worked) = await MarkedTradeAsync(store, "MK");
            var position = MarkedPosition(trade, worked);

            Assert.Equal((96m, (decimal?)null, 96m), (trade.Buy, trade.MarkedFrom, trade.MarkedAt));
            Assert.Equal((98m, 98m), (position.Close, position.Now));
            Assert.Equal(Statistic.FromRatio((98m / 96m) - 1m), position.Fraction!.Value, 12);
        }

        // Bought on 1 Oct at 96 as it traded; a two for one split before 2 Oct leaves the store holding 1 Oct at 48 with 96 as
        // traded, and 2 Oct at 49: its mark is 48 on the shares the store holds now, so it stands at 98 on its own shares. A
        // dividend's step of under one per cent moves nothing.
        using (var store = await PaperVariantsStore())
        {
            Kept(store, ProvisionalBreakout, "breakout", "MS", "2026-09-30", null, null, null);
            Kept(store, ProvisionalBreakout, "breakout", "MD", "2026-09-30", null, null, null);
            store.Execute("UPDATE trade_fill SET fill = '96', filled_on = '2026-10-01' WHERE ticker IN ('MS', 'MD');");
            MarkBar(store, "MS", "2026-10-01", "48", "48", "96");
            MarkBar(store, "MS", "2026-10-02", "49", "49", "49");
            MarkBar(store, "MD", "2026-10-01", "95.2", "95.2", "96");
            MarkBar(store, "MD", "2026-10-02", "97", "97", "97");

            var (split, worked) = await MarkedTradeAsync(store, "MS");
            var (dividend, _) = await MarkedTradeAsync(store, "MD");

            Assert.Equal(48m, split.MarkedFrom);
            Assert.Equal((49m, 98m), (MarkedPosition(split, worked).Close, MarkedPosition(split, worked).Now));
            Assert.Null(dividend.MarkedFrom);
            Assert.Equal(97m, MarkedPosition(dividend, worked).Now);
        }
    }

    [Fact]
    public void ATradesResultPerDollarRiskedIsReadInItsOwnPlansRiskOnEveryPath()
    {
        // WST: its plan bought at 365.00 with its stop placed from that fill at 362.68 and sold at 362.71, three cents over the
        // stop, its stored result -1.00 in the risk its listing's close put up. Every path reads -2.29 / 2.32 per $1 risked:
        // the ended trade, the accounts' one work, a page list's row and the chart card's own function.
        var sold = new PaperTrade("WST", new DateOnly(2026, 11, 24), 365.00m, 362.68m, new DateOnly(2026, 12, 9), 362.71m, 0m, 1, Planned: 380m, Listed: new DateOnly(2026, 11, 21), Target: 390m, Cap: 63);
        var own = Statistic.FromRatio(-2.29m / 2.32m);

        Assert.Equal(own, PaperAccount.Ended(sold, -1.00).Risks!.Value, 12);
        Assert.Equal(own, TradeMarks.Resulted(sold, -1.00)!.Value, 12);
        Assert.Equal(own, PaperAccount.PerDollar(365.00m, 362.68m, 362.71m)!.Value, 12);

        // Open at 370 the same trade reads 5 / 2.32 so far; a holding keeps its stored figure and a stop over its buy reads none.
        Assert.Equal(Statistic.FromRatio(5m / 2.32m), PaperAccount.Position(sold with { Ended = null, Sale = null }, new DateOnly(2026, 12, 9), [new DateOnly(2026, 12, 9)], (_, _) => 370m, 2).Risks!.Value, 12);
        Assert.Equal(0.04, TradeMarks.Resulted(sold with { Stop = null }, 0.04));
        Assert.Null(PaperAccount.PerDollar(365m, 366m, 370m));
    }

    [Fact]
    public void ATradeNoFillStepMarkedIsReadAgainstItsBuyAndNeverItsBuySessionsClose()
    {
        // The AI stock picker's OKTA: bought on its session at 211.42 inside its range, that session closing at 205, 28 shares;
        // its last close 196.28. It stands at 196.28, -7.2%, and its worth is 28 x 196.28; marked from its buy session's
        // close it read 0.0% on that session and -4.3% now.
        var bought = new DateOnly(2026, 12, 10);
        var night = new DateOnly(2026, 12, 11);
        var trade = new PaperTrade("OKTA", bought, 211.42m, 190m, null, null, 0m, 1, Listed: new DateOnly(2026, 12, 9), Target: 240m, Cap: 10);

        decimal? Close(string ticker, DateOnly session) => session == bought ? 205m : session == night ? 196.28m : null;

        var position = PaperAccount.Position(trade, night, [bought, night], Close, 5);
        var walk = PaperAccount.Walk(new AccountSettings(10_000m, 1m, 1m), [trade], [bought, night], Close);
        var statement = PaperStatement.Of(walk, 10_000m, Close);
        var held = Assert.Single(statement.Trades, one => one.Open);

        Assert.Equal(196.28m, position.Now);
        Assert.Equal(Statistic.FromRatio((196.28m / 211.42m) - 1m), position.Fraction!.Value, 12);
        Assert.Equal(held.Shares * 196.28m, decimal.Round(held.Worth, 6));
    }
}
