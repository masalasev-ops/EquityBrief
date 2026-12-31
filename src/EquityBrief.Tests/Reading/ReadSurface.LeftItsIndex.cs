using System.Net;
using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using Xunit;

namespace EquityBrief.Tests.Reading;

// The picker's accounts over a made-up store whose stocks leave the S&P 500 as the new year opens. On the night of 30 December the
// running version picks AAA, BBB and CCC, a paper version and Statistics only AAA and BBB, and all are bought at $100 the next day.
// AAA leaves on 5 January and has no price stored since the 4th; BBB left on 31 December for the S&P 400, whose nights store it still;
// CCC stays; and of DDD and EEE, picked on 4 January, DDD leaves the next day before it can be bought and EEE waits still.
// see: The AI stock picker's accounts and those they are compared with sell a stock that leaves its index at its last stored close
public partial class ReadSurface
{
    static readonly DateOnly LeaversNight = new(2027, 1, 5);

    static TemporaryStore LeaversStore(bool left)
    {
        var store = new TemporaryStore().Migrated();

        AccountFile.Write(store.Root, new AccountSettings(10_000m, 100m, 0.6m));

        store.Execute(
            "INSERT INTO judge_pin (id, reading_pin_id, model, file, sha256, size, modified, context, prompt_version, written_at) VALUES "
            + $"(2, 1, 'm', 'f', 's', 1, '2026-11-01T00:00:00Z', 8192, '{JudgePrompt.Version}', '2026-12-31T01:00:00Z');");

        static string Run(string id, string night, string next, int kept, string standing) =>
            $"('{id}', '{night}', 'w', 2, {night.Replace("-", string.Empty, StringComparison.Ordinal)}, 'picked', '{next}T01:00:00Z', '{next}T01:10:00Z', 4, {kept}, 2, 0, '', 'GSPC', '{standing}')";

        store.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + string.Join(", ", Run("pick-30-500", "2026-12-30", "2026-12-31", 3, "running"), Run("pick-30-500-paper-7", "2026-12-30", "2026-12-31", 2, "paper"), Run("pick-04-500", "2027-01-04", "2027-01-05", 2, "running")) + ";");

        static string Pick(string run, string night, int rank, string ticker) =>
            $"('{night}', {rank}, '{run}', 'GSPC', '{ticker}', '1 week', '{JudgeMenu.Whole}', 'A quiet climb.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1)";

        store.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + string.Join(
                ", ",
                Pick("pick-30-500", "2026-12-30", 1, "AAA"), Pick("pick-30-500", "2026-12-30", 2, "BBB"), Pick("pick-30-500", "2026-12-30", 3, "CCC"),
                Pick("pick-30-500-paper-7", "2026-12-30", 1, "AAA"), Pick("pick-30-500-paper-7", "2026-12-30", 2, "BBB"),
                Pick("pick-04-500", "2027-01-04", 1, "DDD"), Pick("pick-04-500", "2027-01-04", 2, "EEE")) + ";");
        store.Execute(
            "INSERT INTO partner_pick (session_date, index_code, rank, ticker, score, last_close, typical_move, fit_run, run_id, written_at) VALUES "
            + "('2026-12-30', 'GSPC', 1, 'AAA', 2.0, '100', 2.0, 'fit', 'partner-account', '2026-12-30T23:20:00Z'), "
            + "('2026-12-30', 'GSPC', 2, 'BBB', 1.0, '100', 2.0, 'fit', 'partner-account', '2026-12-30T23:20:00Z'), "
            + "('2027-01-04', 'GSPC', 1, 'DDD', 1.0, '100', 2.0, 'fit', 'partner-account', '2027-01-04T23:20:00Z');");

        var closes = new Dictionary<string, string[]>
        {
            ["AAA"] = ["100", "101", "103"],
            ["BBB"] = ["100", "100", "99", "101"],
            ["CCC"] = ["100", "100", "100", "100"],
            ["DDD"] = ["100", "100", "100"],
            ["EEE"] = ["100", "100", "100"],
        };
        string[] sessions = ["2026-12-30", "2026-12-31", "2027-01-04", "2027-01-05"];

        store.Execute(
            "INSERT INTO bar (ticker, session_date, open, high, low, close, volume, source, observed_at) VALUES "
            + string.Join(", ", closes.SelectMany(stock => stock.Value.Select((close, at) => $"('{stock.Key}', '{sessions[at]}', '100', '103', '99', '{close}', 1000, 'eod', '{sessions[at]}T22:00:00Z')"))) + ";");
        store.Execute(
            "INSERT INTO indicator (ticker, session_date, name, value, bar_count) VALUES "
            + string.Join(", ", closes.Keys.SelectMany(ticker => new[] { "2026-12-30", "2027-01-04" }.Select(night => $"('{ticker}', '{night}', 'atr14', 2.0, 14)"))) + ";");
        store.Execute(
            "INSERT INTO judge_fact (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id) VALUES "
            + string.Join(", ", closes.Keys.SelectMany(ticker => new[] { "2026-12-30", "2027-01-04" }.Select(night => $"('GSPC', '{night}', '{ticker}', 'w', '{{\"rsi\":\"50 of 100\",\"depth\":\"2%\",\"strength\":\"+1%\",\"tenths\":{{\"rsi\":5}}}}', 'r', 's', '{night}T23:00:00Z', 'f')"))) + ";");
        store.Execute("INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) VALUES ('CCC', '2027-01-05', '[]', 0, '{}', '[]');");

        // CCC left once before and came back, so the span still open says it is a member.
        static string Span(string index, string ticker, string joined, string? gone) =>
            $"('{index}', '{ticker}', '{joined}', {(gone is null ? "NULL" : $"'{gone}'")}, '2027-01-05T23:00:00Z')";

        store.Execute(
            "INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES "
            + string.Join(
                ", ",
                Span("GSPC", "AAA", "2020-01-02", left ? "2027-01-05" : null), Span("GSPC", "BBB", "2020-01-02", left ? "2026-12-31" : null), Span("MID", "BBB", "2026-12-31", null),
                Span("GSPC", "CCC", "2015-01-02", "2019-01-02"), Span("GSPC", "CCC", "2020-01-02", null), Span("GSPC", "DDD", "2020-01-02", left ? "2027-01-05" : null), Span("GSPC", "EEE", "2020-01-02", null)) + ";");

        return store;
    }

    [Fact]
    public async Task AStockThatLeavesItsIndexIsSoldInEveryAccountOfThePickersAndNoShareCountMoves()
    {
        using var stayed = LeaversStore(left: false);
        using var gone = LeaversStore(left: true);

        Assert.Equal(
            [("AAA", new DateOnly(2027, 1, 5)), ("BBB", new DateOnly(2026, 12, 31)), ("DDD", new DateOnly(2027, 1, 5))],
            (await new PaperReads(gone.DatabaseFile).LeftAsync("GSPC")).OrderBy(one => one.Key, StringComparer.Ordinal).Select(one => (one.Key, one.Value)));
        Assert.Empty(await new PaperReads(gone.DatabaseFile).LeftAsync("MID"));

        var (was, now) = (await PickedBy(stayed, LeaversNight), await PickedBy(gone, LeaversNight));

        // Three accounts hold AAA and BBB, one of them CCC, and two wait for DDD and one for EEE, each at the shares it buys with its own
        // cash.
        Assert.Equal(3, was.Select(line => line.Split(" | ")[0]).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal((3, 3, 1, 2, 1), (Of(was, "AAA"), Of(was, "BBB"), Of(was, "CCC"), Of(was, "DDD"), Of(was, "EEE")));
        Assert.All(was.Where(line => line.Split(" | ")[1] is not ("DDD" or "EEE")), line => Assert.Contains("| bought 31 Dec at 100.00, open, ", line, StringComparison.Ordinal));

        // AAA is sold on the day it left at $103, the last close stored for it; BBB, which had left before the first night, on that
        // night at its close; the order for DDD ends; and CCC is held still. Nothing else of any line moves.
        Assert.Equal(
            was.Select(line => line.Split(" | ") is var parts && parts[1] switch
            {
                "AAA" => line.Replace(", open, ", ", sold 5 Jan at 103.00, ", StringComparison.Ordinal),
                "BBB" => line.Replace(", open, ", ", sold 4 Jan at 99.00, ", StringComparison.Ordinal),
                "DDD" => $"{parts[0]} | DDD | {LeftItsIndex.Why} 5 Jan",
                _ => line,
            } is var expected ? expected : line),
            now,
            StringComparer.Ordinal);

        static int Of(string[] lines, string ticker) => lines.Count(line => line.Contains($"| {ticker} |", StringComparison.Ordinal));

        // The one read of the accounts says the same of each, and every account drawn agrees with it.
        var book = await new EquityBrief.Api.Reading.ReadApi(gone.DatabaseFile, EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions()).OrderStatusesAsync("GSPC", LeaversNight, AccountFile.Read(gone.Root)!);

        Assert.Equal(Enumerable.Repeat(OrderStatus.Sold, 6), book.States.Where(state => state.Ticker is "AAA" or "BBB").Select(state => state.Kind));
        Assert.All(book.States.Where(state => state.Ticker is "AAA" or "BBB"), state => Assert.Contains("left the index", state.Reason, StringComparison.Ordinal));
        Assert.Equal(Enumerable.Repeat((OrderStatus.NotBought, PickerNotBought.LeftOrder), 2), book.States.Where(state => state.Ticker == "DDD").Select(state => (state.Kind, state.Reason!)));
        Assert.Equal(OrderStatus.Bought, book.States.Single(state => state.Ticker == "CCC").Kind);

        using var host = new Host(gone.Root);
        using var client = host.CreateClient();

        var picks = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=500"));
        var trades = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge-trades?universe=500"));
        var partner = WebUtility.HtmlDecode(await client.GetStringAsync($"/screens/judge-trades?universe=500&{EquityBrief.Web.App.JudgeTradesLink.AccountKey}={EquityBrief.Web.App.SinglePageApp.PartnerKey}"));

        Assert.Matches("DDD<span>1, not bought: left the index</span>", picks);
        Assert.Matches("EEE<span>2</span>", picks);
        Assert.Contains("data-left-skip>Not bought: it left the index before its account could buy it.</p>", picks, StringComparison.Ordinal);

        // The picker's trades page holds CCC alone as open and AAA and BBB as sold for the reason, and so does Statistics only's.
        static string[] Lines(string page, string kind) =>
            [.. Blocks(page, $"data-pk-line=\"{kind}\"[^>]*data-key=\"[^\"]*\"").Select(line => System.Text.RegularExpressions.Regex.Match(line, "\\b(AAA|BBB|CCC|DDD|EEE)\\b").Value).Order(StringComparer.Ordinal)];

        Assert.Equal(["AAA", "BBB"], Lines(trades, "sold"));
        Assert.Equal(["CCC"], Lines(trades, "open"));
        Assert.Equal(["AAA", "BBB"], Lines(partner, "sold"));
        Assert.Empty(Lines(partner, "open"));
        // Each says so of its two sales and of the order that ended.
        foreach (var page in new[] { trades, partner })
        {
            Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(page, ">As it left the index<"));
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(page, "DDD</a>(?:(?!</tr>).)*Not bought</span> it left the index<"));
            Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(page, "[Ll]eft the index"));
        }

        Assert.Empty(PicksProof.States("GSPC", [("The picker's picks", picks), ("The picker's trades", trades), ("Statistics only's trades", partner)], book));

        // The figures come of the same sales. AAA made $30 and BBB lost $10 on ten shares each, so the $10,000 is $10,020, with CCC's
        // $1,000 of it in stock, and Statistics only's $10,020 is all cash.
        Assert.Contains("data-pk-now=\"10020.00\"", trades, StringComparison.Ordinal);
        Assert.Contains("data-pk-stocks=\"1000.00\"", trades, StringComparison.Ordinal);
        Assert.Contains("data-pk-now=\"10020.00\"", partner, StringComparison.Ordinal);
        Assert.Contains("data-pk-stocks=\"0.00\"", partner, StringComparison.Ordinal);
        Assert.Contains("<b>2</b> of 300 picks closed", picks, StringComparison.Ordinal);

        // The index's tile counts them on its own page and on another index's.
        Assert.Equal((1, 2), Tile(picks));
        Assert.Equal((1, 2), Tile(WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge?universe=400"))));

        static (int Open, int Closed) Tile(string page)
        {
            var tile = System.Text.RegularExpressions.Regex.Match(page, "<a href=\"#/picker[^\"]*\" data-index=\"GSPC\".*?</a>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;

            int Count(string of) => int.Parse(System.Text.RegularExpressions.Regex.Match(tile, $"data-count-of=\"{of}\" data-count=\"(\\d+)\"").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

            return (Count("picker-open"), Count("picker-closed"));
        }
    }

    // The night of 4 January opened from the night after it: BBB has been sold that day, and AAA, which leaves the day after, is held.
    [Fact]
    public async Task APastNightsTileCountsWhatHadBeenSoldAsItsStockLeftByThatNightAlone()
    {
        using var gone = LeaversStore(left: true);

        gone.Execute(
            "INSERT INTO judge_run (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail, index_code, standing) VALUES "
            + "('pick-05-500', '2027-01-05', 'w', 2, 20270105, 'picked', '2027-01-06T01:00:00Z', '2027-01-06T01:10:00Z', 4, 1, 2, 0, '', 'GSPC', 'running');");
        gone.Execute(
            "INSERT INTO judge_pick (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields, in_quarter) VALUES "
            + $"('2027-01-05', 1, 'pick-05-500', 'GSPC', 'EEE', '1 week', '{JudgeMenu.Whole}', 'A quiet climb.', '100', 2.0, '98', '104', NULL, 'rsi,depth,strength', 1);");

        using var host = new Host(gone.Root);
        using var client = host.CreateClient();

        var past = WebUtility.HtmlDecode(await client.GetStringAsync("/screens/judge/2027-01-04?universe=500"));

        Assert.Contains("data-count-of=\"picker-open\" data-count=\"2\"", past, StringComparison.Ordinal);
        Assert.Contains("data-count-of=\"picker-closed\" data-count=\"1\"", past, StringComparison.Ordinal);
    }

    // What a pick's own card is handed before the one read of the accounts states it. SLD was bought at the open of 31 December and its
    // stock leaves on 5 January, when it is sold; WTG opened over its range on the 31st and its stock leaves on the 4th, before it could
    // be bought.
    [Fact]
    public void APicksOwnCardSaysWhyItWasNotBoughtOrWasSoldWhereItsStockLeft()
    {
        var night = new DateOnly(2026, 12, 30);
        DateOnly[] traded = [night, new(2026, 12, 31), new(2027, 1, 4), new(2027, 1, 5)];

        static JudgePickRow Pick(DateOnly night, int rank, string ticker) =>
            new(night, rank, "GSPC", ticker, "1 week", JudgeMenu.Whole, "its reason", 100m, 2.0, 98m, 104m, null, null, null, null, false) { RunIndex = "GSPC", RunId = "judge-n" };

        IReadOnlyList<(DateOnly, double, double, double)> Bars(params double[] prices) => [.. prices.Select((price, at) => (traded[at], price, price, price))];

        var bars = new Dictionary<string, IReadOnlyList<(DateOnly, double, double, double)>>(StringComparer.Ordinal) { ["SLD"] = Bars(100, 100, 101, 102), ["WTG"] = Bars(100, 103, 102, 103) };
        var view = JudgeScreen.Build(
            "GSPC",
            [new JudgeRunRow("judge-n", night, "picked", string.Empty, 503, 2, false) { Index = "GSPC" }],
            [Pick(night, 1, "SLD"), Pick(night, 2, "WTG")],
            bars, new Dictionary<(string, DateOnly), double>(), new Dictionary<DateOnly, IReadOnlyList<(string, string)>>(), [], [], [], AccountSettings.Example, (_, _, _) => null, draws: 0,
            left: new Dictionary<string, DateOnly> { ["SLD"] = traded[3], ["WTG"] = traded[2] });
        var held = view.Record!.Picks.ToDictionary(pick => pick.Ticker, pick => pick.Held!);

        Assert.Equal((traded[3], 102m, LeftItsIndex.Why, (string?)null), (held["SLD"].Ended!.Value, held["SLD"].Sold!.Value, held["SLD"].EndedBy!, held["SLD"].Skipped));
        Assert.Equal(PickerNotBought.LeftWhy, held["WTG"].Skipped);

        // The night's own card says so of the one it did not buy.
        Assert.Equal(PickerNotBought.LeftWhy, view.Picks.Single(pick => pick.Ticker == "WTG").Held?.Skipped);
    }

    // The week's review reads the picks sold as their stocks left as closed, each at what it made of the $2 it risked: AAA $3 and BBB
    // $1 lost.
    [Fact]
    public async Task TheReviewReadsAPickSoldAsItsStockLeftAsClosed()
    {
        using var stayed = LeaversStore(left: false);
        using var gone = LeaversStore(left: true);

        async Task<(string, double)[]> ClosedIn(TemporaryStore store)
        {
            // Working the figures asks no model, so the desk is handed none.
            var desk = new EquityBrief.Worker.Judge.JudgeReviewDesk(
                null!, new EquityBrief.Core.Providers.LocalModelSettings("local", "http://127.0.0.1:1234/v1/", "the model", 60, 8192, 60), EquityBrief.Core.Time.SystemClock.ForUnitedStatesSessions(), store.DatabaseFile, store.Root);

            return [.. (await desk.WorkAsync("GSPC", "2027-01-09")).ClosedPicks.Select(one => (one.Pick.Ticker, Math.Round(one.Result, 2))).OrderBy(one => one.Ticker, StringComparer.Ordinal)];
        }

        Assert.Empty(await ClosedIn(stayed));
        Assert.Equal([("AAA", 1.5), ("BBB", -0.5)], await ClosedIn(gone));
    }
}
