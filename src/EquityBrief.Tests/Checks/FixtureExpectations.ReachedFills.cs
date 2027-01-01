using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Paper;

namespace EquityBrief.Tests.Checks;

// fixture-expectations, the 24.53 correction: Reached today says which check first saw a price reached, not a time; what an
// order placed before the open as the order changes said paid beside the delayed price at the check; and a ranged buy read by
// its range, one that opened under its floor in a group of its own and never as reached.
// see: Reached today says which check saw a price reached and what an order placed before the open paid beside the price at the check
public partial class FixtureExpectations
{
    // Each case worked by hand from constructed quotes. A ranged buy from 98 to 100 on its first session: opened at 101 over
    // its ceiling and came down to 99.50, so it filled at its ceiling, 100; opened at 99 inside it, so it filled at that open;
    // opened at 97 under its floor, so no trade though its low of 96 is under the ceiling; opened at 101 with a low of 100.50,
    // still over its ceiling, so not reached. An order at 50: opened at 51 and came down to 49.50, filled at 50; opened at 49,
    // filled at that open. A take-profit at 80 opening at 81 sells at that open, one opening at 78.50 and rising to 81 at 80;
    // a stop at 40 opening at 39 at that open, one opening at 41 at 40.
    [Fact]
    public void AnOrderPlacedBeforeTheOpenPaysItsOpenOrItsPriceAndARangedBuyIsReadByItsRange()
    {
        Assert.Equal(100m, ReachChecks.FilledAt(ReachChecks.Buy, 100m, 98m, 101m));
        Assert.Equal(99m, ReachChecks.FilledAt(ReachChecks.Buy, 100m, 98m, 99m));
        Assert.Null(ReachChecks.FilledAt(ReachChecks.Buy, 100m, 98m, 97m));
        Assert.Equal(50m, ReachChecks.FilledAt(ReachChecks.Buy, 50m, null, 51m));
        Assert.Equal(49m, ReachChecks.FilledAt(ReachChecks.Buy, 50m, null, 49m));
        Assert.Equal(81m, ReachChecks.FilledAt(ReachChecks.TakeProfit, 80m, null, 81m));
        Assert.Equal(80m, ReachChecks.FilledAt(ReachChecks.TakeProfit, 80m, null, 78.5m));
        Assert.Equal(39m, ReachChecks.FilledAt(ReachChecks.Stop, 40m, null, 39m));
        Assert.Equal(40m, ReachChecks.FilledAt(ReachChecks.Stop, 40m, null, 41m));

        // The states a check stores: the ranged buy that opened under its floor is not reached, whatever its low.
        var day = new DateOnly(2026, 12, 2);
        var ranged = new Watched("GSPC", ReachChecks.Buy, "Quality at a fair price on the S&P 500", "RNG", day.AddDays(-1), null, 100m, 98m);

        Assert.Equal(ReachChecks.Reached, ReachChecks.StateOf(ranged, new DayQuote("RNG", InNewYork(day, 9, 45), 101m, 99.5m, 101.5m, 99.8m)));
        Assert.Equal(ReachChecks.Reached, ReachChecks.StateOf(ranged, new DayQuote("RNG", InNewYork(day, 9, 45), 99m, 98.5m, 99.5m, 99.2m)));
        Assert.Equal(ReachChecks.NotYet, ReachChecks.StateOf(ranged, new DayQuote("RNG", InNewYork(day, 9, 45), 97m, 96m, 99m, 98m)));
        Assert.Equal(ReachChecks.NotYet, ReachChecks.StateOf(ranged, new DayQuote("RNG", InNewYork(day, 9, 45), 101m, 100.5m, 102m, 101m)));

        // The message names the check that saw it and both prices.
        Assert.Equal(
            "Reached its buy price: EBY (Bounce in an uptrend on the S&P 500, picked 1 Dec), seen by the 3 pm check. Order filled at $50.00; price at the check $49.10. Delayed quote; confirmed by tonight's run.",
            ReachChecks.Message(new Watched("GSPC", ReachChecks.Buy, "Bounce in an uptrend on the S&P 500", "EBY", day.AddDays(-1), null, 50m), "S&P 500", new TimeOnly(15, 0), new DayQuote("EBY", InNewYork(day, 14, 45), 51m, 48.6m, 51.2m, 49.1m)));
        // One whose account's name holds no index has it named after it, and a strategy kept under its older name is sent by today's.
        Assert.StartsWith(
            "Reached its buy price: EBY (the trained partner, S&P 500, picked 1 Dec)",
            ReachChecks.Message(new Watched("GSPC", ReachChecks.Buy, OrderChanges.PartnerWho, "EBY", day.AddDays(-1), null, 50m), "S&P 500", new TimeOnly(15, 0), null),
            StringComparison.Ordinal);
        Assert.Equal(
            "Order changes, Wed 2 Dec\n\n== Breakout on the S&P 500 ==\n- EBY, Fundamentals on the S&P 500: buy at the open\n- AES hit a new high",
            PhoneMessages.InTodaysNames("Order changes, Wed 2 Dec\n\n== New high on the S&P 500 ==\n- EBY, Getting stronger as a business on the S&P 500: buy at the open\n- AES hit a new high"));
        Assert.Equal("the 10 am check", ReachChecks.SeenBy(new TimeOnly(10, 0)));
        Assert.Equal("the 4:30 pm check", ReachChecks.SeenBy(new TimeOnly(16, 30)));
    }

    // Every message goes out through the one send, so none reaches the phone with a strategy under an older name.
    [Fact]
    public async Task EachMessageReachesThePhoneWithEveryStrategyUnderTheNameItsPageHas()
    {
        var phone = new KeptPhone();

        Assert.Equal(PhoneMessages.Sent, await PhoneMessages.SendAsync(phone, "Order changes", "- EBY, Getting stronger as a business on the S&P 500: buy at the open"));
        Assert.Equal([("Order changes", "- EBY, Fundamentals on the S&P 500: buy at the open")], phone.Sent);
    }

    // Over a constructed store, the 10 am check of the cases above and then Reached today: the ranged buys that opened over
    // and inside their range and the order at a price that opened over it reached, each with what it filled at and the price
    // at the check, seen by the 10 am check; the ranged buy that opened under its floor in its own group with no trade; the one
    // still over its ceiling not reached; the take-profit and the stop with their own two prices; and the page's two lines.
    [Fact]
    public async Task ReachedTodayDrawsEachGroupWithWhatTheOrderFilledAtAndThePriceAtTheCheck()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 12, 2);
        var book = "Quality at a fair price on the S&P 500";
        Watched[] watched =
        [
            new("GSPC", ReachChecks.Buy, book, "OVR", day.AddDays(-1), null, 100m, 98m),
            new("GSPC", ReachChecks.Buy, book, "INS", day.AddDays(-1), null, 100m, 98m),
            new("GSPC", ReachChecks.Buy, book, "UND", day.AddDays(-1), null, 100m, 98m),
            new("GSPC", ReachChecks.Buy, book, "HIG", day.AddDays(-1), null, 100m, 98m),
            new("GSPC", ReachChecks.Buy, "Bounce in an uptrend on the S&P 500", "PRC", day.AddDays(-1), null, 50m) { Planned = true },
            new("GSPC", ReachChecks.TakeProfit, "New high on the S&P 500", "TPR", day.AddDays(-6), day.AddDays(-5), 80m),
            new("GSPC", ReachChecks.Stop, "Short-term dip on the S&P 500", "STP", day.AddDays(-4), day.AddDays(-3), 40m),
        ];
        var quotes = new RecordedLows(
        [
            new DayLow("OVR", InNewYork(day, 9, 45), 99.5m) { Open = 101m, High = 101.5m, Last = 99.8m },
            new DayLow("INS", InNewYork(day, 9, 45), 98.5m) { Open = 99m, High = 99.5m, Last = 99.2m },
            new DayLow("UND", InNewYork(day, 9, 45), 96m) { Open = 97m, High = 99m, Last = 98m },
            new DayLow("HIG", InNewYork(day, 9, 45), 100.5m) { Open = 101m, High = 102m, Last = 101m },
            new DayLow("PRC", InNewYork(day, 9, 45), 49.5m) { Open = 51m, High = 51.5m, Last = 49.9m },
            new DayLow("TPR", InNewYork(day, 9, 45), 78m) { Open = 78.5m, High = 81m, Last = 80.6m },
            new DayLow("STP", InNewYork(day, 9, 45), 38.5m) { Open = 41m, High = 41.5m, Last = 39m },
        ]);
        var phone = new NtfyMessages(new HttpClient(new RecordedNtfy(HttpStatusCode.OK)) { BaseAddress = new Uri(NtfyMessages.Address) }, null);

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(10, 0), watched, true, TextWriter.Null));

        var view = await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 11, 0), SessionZones.UnitedStates)).ReachedAsync("GSPC", InNewYork(day, 11, 0), NewYork);

        Assert.Equal(["INS|99|99.2", "OVR|100|99.8", "PRC|50|49.9"], [.. view.Buys.Select(row => $"{row.Ticker}|{row.FilledAt}|{row.AtCheck}").Order(StringComparer.Ordinal)]);
        Assert.Equal(["UND|97|98"], [.. view.Outside.Select(row => $"{row.Ticker}|{row.Open}|{row.AtCheck}")]);
        Assert.Null(view.Outside[0].FilledAt);
        Assert.Equal(["TPR|80|80.6"], [.. view.TakeProfits.Select(row => $"{row.Ticker}|{row.FilledAt}|{row.AtCheck}")]);
        Assert.Equal(["STP|40|39"], [.. view.Below.Select(row => $"{row.Ticker}|{row.FilledAt}|{row.AtCheck}")]);
        Assert.Contains(view.NotYet, row => row.Ticker == "HIG");
        Assert.DoesNotContain(view.NotYet, row => row.Ticker == "UND");
        Assert.Equal(4, view.Reached);

        var page = new SinglePageApp().ReachedRegion(view, Universes.Large);

        Assert.Contains($"<p class=\"rt-sees\" data-reached-sees>{SinglePageApp.CheckSees}</p>", page, StringComparison.Ordinal);
        Assert.Contains($"<th>Take-profit</th><th>{SinglePageApp.AtCheckHeading}</th><th>{SinglePageApp.SeenByHeading}</th><th>{SinglePageApp.AtTheCloseHeading}</th>", page, StringComparison.Ordinal);
        Assert.Contains($"<th>Stop</th><th>{SinglePageApp.AtCheckHeading}</th><th>{SinglePageApp.SeenByHeading}</th><th>{SinglePageApp.AtTheCloseHeading}</th>", page, StringComparison.Ordinal);
        Assert.Contains($"<th>Fill price</th><th>{SinglePageApp.AtCheckHeading}</th>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\" data-filled=\"100.00\" data-from=\"quote\" data-fill-words>Order filled at $100.00<small>Buys $98.00 to $100.00 · day low $99.50 · from the delayed quote</small><small class=\"rt-at-phone\">Price at the check $99.80</small></td><td class=\"num\" data-at-check>$99.80</td><td>the 10 am check</td>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\" data-filled=\"50.00\" data-from=\"quote\" data-fill-words>Order filled at $50.00<small>Buy price $50.00 · day low $49.50 · from the delayed quote</small><small class=\"rt-at-phone\">Price at the check $49.90</small></td><td class=\"num\" data-at-check>$49.90</td>", page, StringComparison.Ordinal);
        Assert.Contains($"data-group=\"{ReachChecks.Outside}\"", page, StringComparison.Ordinal);
        Assert.Contains($"<b>{SinglePageApp.OutsideTitle}</b><span>{SinglePageApp.OutsideWords}, so an order placed before the open bought nothing.</span>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\" data-filled=\"none\" data-from=\"quote\">$97.00<small>Buys $98.00 to $100.00 · day low $96.00 · from the delayed quote</small><small class=\"rt-at-phone\">Price at the check $98.00</small></td>", page, StringComparison.Ordinal);
        // An exit draws its own price and what the close decided, and no price a sell order resting through the day would have
        // filled at: the accounts sell only at the next open after a close past it.
        // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
        Assert.Contains("<td class=\"num\" data-exit=\"80.00\" data-from=\"quote\">$80.00<small>Day high $81.00 · from the delayed quote</small><small class=\"rt-at-phone\">Price at the check $80.60</small></td><td class=\"num\" data-at-check>$80.60</td><td>the 10 am check</td><td data-at-close=\"none\">Not closed yet: the close decides</td>", page, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\" data-exit=\"40.00\" data-from=\"quote\">$40.00<small>Sells only after a close below it · from the delayed quote</small><small class=\"rt-at-phone\">Price at the check $39.00</small></td><td class=\"num\" data-at-check>$39.00</td><td>the 10 am check</td><td data-at-close=\"none\">Not closed yet: the close decides</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-filled=\"80.00\"", page, StringComparison.Ordinal);
        Assert.Contains($"<p class=\"rt-two\" data-reached-two>{SinglePageApp.TwoPrices(day)}</p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Reached at", page, StringComparison.Ordinal);
    }

    // CBOE on 30 Nov, worked by hand: a ranged buy from $345.00 to $357.01 whose delayed quote read its open at $350.91 and its
    // low at $349.60 at the 10 am check, its price then $350.20, so the page said it filled at $350.91. The night's bar opened
    // at $351.01 with a low of $349.50, and the night bought it at $351.01. Before the night the row reads the quote, its small
    // line saying so; once the night has written the day it reads the bar and the fill, $351.01 and a low of $349.50, its small
    // line saying so, the price at the check still the check's $350.20.
    // see: Once the night has written the day every figure Reached today draws for a row is read from the day's bar and the night's fill
    [Fact]
    public async Task OnceTheNightHasWrittenTheDayARowsFiguresAreReadFromTheDaysBarAndTheNightsFill()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 11, 30);
        const string picker = "the AI stock picker on the S&P 500";
        Watched[] watched = [new("GSPC", ReachChecks.Buy, picker, "CBOE", day.AddDays(-3), null, 357.01m, 345m)];
        var quotes = new RecordedLows([new DayLow("CBOE", InNewYork(day, 9, 45), 349.6m) { Open = 350.91m, High = 352m, Last = 350.2m }]);
        var phone = new NtfyMessages(new HttpClient(new RecordedNtfy(HttpStatusCode.OK)) { BaseAddress = new Uri(NtfyMessages.Address) }, null);

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(10, 0), watched, true, TextWriter.Null));

        async Task<ReachedRowView> Row() =>
            Assert.Single((await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 21, 0), SessionZones.UnitedStates)).ReachedAsync("GSPC", InNewYork(day, 21, 0), NewYork)).Buys);

        var before = await Row();

        Assert.Equal((350.91m, 350.91m, 349.6m, 350.2m, false), (before.FilledAt!.Value, before.Open!.Value, before.Seen!.Value, before.AtCheck!.Value, before.FromBar));

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('CBOE', '2026-11-30', '351.01', '361.42', '349.5', '358.65', 1000, 'bulk', '2026-11-30T23:10:00Z', '358.65');");
        store.Execute("INSERT INTO order_change (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at) VALUES " +
            $"('order-changes-1', '2026-11-30', 'filled', 1, 'GSPC', '{picker}', 'CBOE', 'CBOE, {picker}: bought at $351.01; set the stop at $315.70 and the take-profit at $421.63', 0, '2026-12-01T02:59:46Z');");

        var after = await Row();

        Assert.Equal((351.01m, 351.01m, 349.5m, 350.2m, true), (after.FilledAt!.Value, after.Open!.Value, after.Seen!.Value, after.AtCheck!.Value, after.FromBar));

        var page = new SinglePageApp().ReachedRegion(await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day, 21, 0), SessionZones.UnitedStates)).ReachedAsync("GSPC", InNewYork(day, 21, 0), NewYork), Universes.Large);

        Assert.Contains("<td class=\"num\" data-filled=\"351.01\" data-from=\"bar\" data-fill-words>Order filled at $351.01<small>Buys $345.00 to $357.01 · day low $349.50 · from the day's bar</small><small class=\"rt-at-phone\">Price at the check $350.20</small></td><td class=\"num\" data-at-check>$350.20</td>", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
    }

    // A past day whose stored bar a later dividend lowered by 2 per cent is read as it traded: its stored open of $344.00 traded
    // at $350.88 inside the range from $345 to $357.01, so the buy is drawn filled at that open with its day low of $349.35, and
    // never as opened under its floor.
    // see: The pages and the fill checks compare an order's level with the session's prices as they traded, as the night's walk does
    [Fact]
    public async Task APastDaysBarLoweredByALaterDividendIsReadAsItTraded()
    {
        using var store = new TemporaryStore().Migrated();
        var day = new DateOnly(2026, 11, 30);
        const string picker = "the AI stock picker on the S&P 500";
        Watched[] watched = [new("GSPC", ReachChecks.Buy, picker, "CBOE", day.AddDays(-3), null, 357.01m, 345m)];
        var quotes = new RecordedLows([new DayLow("CBOE", InNewYork(day, 9, 45), 349.6m) { Open = 350.91m, High = 352m, Last = 350.2m }]);
        var phone = new NtfyMessages(new HttpClient(new RecordedNtfy(HttpStatusCode.OK)) { BaseAddress = new Uri(NtfyMessages.Address) }, null);

        Assert.Equal(0, await new FillCheck(FixedClock.At(InNewYork(day, 10, 0), SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(day, new TimeOnly(10, 0), watched, true, TextWriter.Null));

        store.Execute("INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at, raw_close) VALUES ('CBOE', '2026-11-30', '344.00', '350.00', '342.50', '350.00', 1000, 'bulk', '2026-12-10T23:10:00Z', '357.00');");

        var view = await new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(day.AddDays(10), 21, 0), SessionZones.UnitedStates)).ReachedAsync("GSPC", InNewYork(day, 21, 0), NewYork);
        var row = Assert.Single(view.Buys);

        Assert.Empty(view.Outside);
        Assert.Equal((350.88m, 350.88m, 349.35m, true), (row.FilledAt!.Value, row.Open!.Value, row.Seen!.Value, row.FromBar));
    }

    // From the operator's order of 2026-12-04: four orders that reached $100, one the account bought, one it had no cash for, one
    // still waiting and one the night has not recorded. Only the two the account did not buy read "Would have filled at", each
    // keeping its reason, under a heading covering both; a light stands on each stock's own name at the height of its capitals.
    [Fact]
    public void ARowTheAccountDidNotBuyReadsWouldHaveFilledAtAndKeepsItsReason()
    {
        var day = new DateOnly(2026, 12, 3);

        ReachedRowView Row(string ticker, string words, decimal? price, string status) =>
            new(ReachChecks.Buy, "the AI stock picker on the S&P 500", ticker, null, day.AddDays(-1), null, 100m, 99m, new TimeOnly(10, 0), false)
            {
                FilledAt = 100m,
                FromBar = true,
                Recorded = new ReachRecord(words, price, false, null) { Status = status },
            };

        var page = WebUtility.HtmlDecode(new SinglePageApp().ReachedRegion(
            new ReachedView(
                day,
                false,
                day,
                new TimeOnly(16, 30),
                (day.AddDays(1), new TimeOnly(10, 0)),
                4,
                0,
                [
                    Row("BUYS", "Bought at $100.00", 100m, OrderStatus.Bought),
                    Row("CASH", "Not bought: no cash at the open", null, OrderStatus.NotBought),
                    Row("WAIT", ReachRecords.StillWaiting, null, OrderStatus.Waiting),
                    Row("LATE", ReachRecords.NotRecorded, null, OrderStatus.NotRecorded),
                ],
                [], [], []),
            Universes.Large));

        string Cell(string ticker) => Regex.Match(page, $"<tr data-ticker=\"{ticker}\".*?</tr>", RegexOptions.Singleline).Value;

        Assert.Contains(">Order filled at $100.00<small>", Cell("BUYS"), StringComparison.Ordinal);
        Assert.Contains(">Would have filled at $100.00<small>", Cell("CASH"), StringComparison.Ordinal);
        Assert.Contains(">Not bought: no cash at the open</td>", Cell("CASH"), StringComparison.Ordinal);
        Assert.Contains(">Would have filled at $100.00<small>", Cell("WAIT"), StringComparison.Ordinal);
        Assert.Contains(">Order filled at $100.00<small>", Cell("LATE"), StringComparison.Ordinal);
        Assert.Contains("<th>Picked</th><th>Fill price</th>", page, StringComparison.Ordinal);

        Assert.Contains("<td></td><td><b><i class=\"lamp\" style=\"--d:11px\" aria-hidden=\"true\"></i>BUYS</b>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"gh\"><i class=\"lamp\" style=\"--d:13px\" aria-hidden=\"true\"></i><div><b>Reached its buy price</b>", page, StringComparison.Ordinal);
        // Nothing of a light is drawn outside its own edge, in either palette.
        Assert.Equal(["box-shadow:inset 0 0 0 1px var(--rim)"], Regex.Matches(Stylesheet.Css, @"\.lamp[^{]*\{[^}]*?(box-shadow:[^;}]*)").Select(match => match.Groups[1].Value));
    }
}
