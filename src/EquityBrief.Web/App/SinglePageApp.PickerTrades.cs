using System.Globalization;
using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// The AI stock picker's trades page, in the order its reader asks: whether the account makes money, how it got there and where its
// money is, beside the easy alternatives; its three indexes side by side; each trade it holds on the bar every page draws; what waits;
// what it has sold; and every account it is tested against as a statement. Each figure is marked with what it is, so the sweep holds
// the lines to their totals, the totals to the top of the page, and the three indexes to their own pages.
// see: The AI stock picker's trades page opens on what its account made, and every figure beneath adds up to it
public sealed partial class SinglePageApp
{
    public const string PickerTradesLede = "Every trade your local model's picks made in their own paper account: whether it is up or down, what it holds, what is waiting and what it has sold. Nothing here is one of the rules' trades.";

    // The same of an account kept to compare, whose picks may be no model's.
    public const string OtherTradesLede = "Every trade this account's picks made with its own paper money: whether it is up or down, what it holds, what is waiting and what it has sold. Nothing here is one of the rules' trades.";

    public const string NotRunningYet = "not running yet";

    public const string PicksAVerdictNeeds = "finished picks a verdict needs";

    // The word this page says of what the account has, which names no step of a setup's rule.
    static string HeldHere => MarkRenderer.SharedHeld;

    // One index's account as another index's page sets it beside its own: the picker's and Statistics only's, none where it has not begun.
    public sealed record PickerBeside(string Index, PaperStatement? Own, PaperStatement? Partner);

    // Whose trades the page draws where they are not the picker's own, with the way back.
    static string NotItsOwn(TradesAccount account, JudgeTradesLink link) =>
        account.Record ? string.Empty
            : $"<p class=\"pk-other\" role=\"status\" data-not-its-own>These are not the AI stock picker's own trades. You are looking at: <b>{Escaped(account.Words)}</b>. <a href=\"{new JudgeTradesLink(link.Universe).Href()}\">Back to the AI stock picker</a></p>";

    // Is it making money: the answer, a line on where it came from, how it got there, where the money is and the easy alternatives.
    static string MakingMoney(JudgeView view, TradesAccount account)
    {
        if (account.Version.Statement is not { } statement)
        {
            return string.Empty;
        }

        var (version, since) = (account.Version, DayOf(account.Version.First));
        var bought = statement.Trades.Count > 0;
        var beneath = bought
            ? $"That is <span data-pk-return>{MarkRenderer.OfStart(statement.Made, statement.Started)}</span> on the {MarkRenderer.Whole(statement.Started)} it started with, after trading costs. {WhereItCameFrom(statement)}"
            : $"It started on {since} with {MarkRenderer.Whole(statement.Started)}, and none of its picks has been bought yet.";
        var (gained, sold, open) = (statement.Trades.Count(trade => !trade.Open && trade.Result > 0m), statement.ClosedCount, statement.OpenCount);
        var share = statement.Now > 0m ? (int)Math.Clamp(Math.Round(statement.InOpen / statement.Now * 100m, 0, MidpointRounding.AwayFromZero), 0m, 100m) : 0;

        string Row(string words, string note, decimal money, string mark, bool signed) =>
            $"<dt>{words}<small>{note}</small></dt><dd data-pk-{mark}=\"{MarkRenderer.Cents(money)}\">{(signed ? MarkRenderer.SignedMoney(money) : MarkRenderer.Whole(money))}</dd>";

        return $"<section class=\"card\" data-region=\"picker-money\" data-of=\"{Escaped(account.Key)}\"><div class=\"card-h\"><div><div class=\"lbl\">Is it making money?</div><h2 class=\"pk-verdict\" data-summary>{WhatItMade(statement, since)}</h2><p class=\"pk-sub\">{beneath}</p></div>{(version.Values.Count > 0 ? Cards.Night(version.Values[^1].Session) : string.Empty)}</div><div class=\"card-b\">"
            + "<div class=\"pk-doing\"><div><h3 class=\"pk-h\">How it got there</h3><dl class=\"pk-tally\">"
            + Row("Started with", "on " + since, statement.Started, "started", signed: false)
            + Row("Finished trades", sold == 0 ? "none yet" : CountSame(ClosedCounted, sold, string.Create(CultureInfo.InvariantCulture, $"{sold:#,0} sold")) + string.Create(CultureInfo.InvariantCulture, $", {gained:#,0} of them for a gain"), statement.Closed, "closed", signed: true)
            + Row("Open trades", open == 0 ? "none now" : CountSame(OpenCounted, open, string.Create(CultureInfo.InvariantCulture, $"{open:#,0} still")) + $" {HeldHere}, at the last close", statement.OpenResult, "still", signed: true)
            + $"<dt class=\"sum\">Worth now</dt><dd class=\"sum\" data-pk-now=\"{MarkRenderer.Cents(statement.Now)}\">{MarkRenderer.Whole(statement.Now)}</dd></dl></div>"
            + "<div><h3 class=\"pk-h\">Where the money is now</h3>"
            + $"<div class=\"pk-bar\" role=\"img\" aria-label=\"{(share == 0 ? "All of the account is in cash" : string.Create(CultureInfo.InvariantCulture, $"{share}% of the account is in stocks, the rest is cash"))}\"><i style=\"flex:{share}\"></i><i style=\"flex:{100 - share}\"></i></div>"
            + $"<div class=\"pk-where\"><i></i><span>{(open == 0 ? "In stocks" : "In " + MarkRenderer.Many(open, "stock", "stocks"))}</span><b data-pk-stocks=\"{MarkRenderer.Cents(statement.InOpen)}\">{MarkRenderer.Whole(statement.InOpen)}</b><i class=\"c\"></i><span>Cash left over</span><b data-pk-cash=\"{MarkRenderer.Cents(statement.Cash)}\">{MarkRenderer.Whole(statement.Cash)}</b><span class=\"t\">Worth now</span><b>{MarkRenderer.Whole(statement.Now)}</b></div>"
            + "<p class=\"pk-note\">Cash left over waits for the next picks. When it runs out, a new pick is not bought, and it is listed under Picks not bought.</p></div></div>"
            + Alternatives(view, account) + "</div></section>";
    }

    // The page's one answer: up or down since the account began, by its rounded dollars, where it began, or nothing bought.
    public static string WhatItMade(PaperStatement statement, string since)
    {
        var made = Math.Round(statement.Made, 0, MidpointRounding.AwayFromZero);

        return statement.Trades.Count == 0 ? "It has bought nothing yet"
            : made == 0m ? $"It is where it started on {since}"
            : $"It is <span class=\"{(made > 0m ? "gain" : "loss")}\">{(made > 0m ? "up" : "down")} {MarkRenderer.Whole(Math.Abs(made))}</span> since {since}";
    }

    // Where what it made came from, in a sentence: its finished trades ahead or behind, its open ones ahead or behind, or none yet.
    public static string WhereItCameFrom(PaperStatement statement)
    {
        static int Side(decimal money) => Math.Sign(Math.Round(money, 0, MidpointRounding.AwayFromZero));

        var (sold, open) = (statement.ClosedCount, statement.OpenCount);
        var finished = sold == 0 ? "It has sold nothing yet"
            : (sold == 1 ? "The trade it has sold " : "The trades it has sold ") + Side(statement.Closed) switch { 1 => "made money", -1 => "lost money", _ => "came out level" };
        var still = open == 0 ? "it holds nothing now"
            : (sold == 0 ? (open == 1 ? "the trade it holds " : "the trades it holds ") : open == 1 ? "the one it still holds " : "the ones it still holds ")
                + (open == 1 ? "is " : "are ") + Side(statement.OpenResult) switch { 1 => "ahead", -1 => "behind", _ => "level" };

        return $"{finished}; {still}.";
    }

    // What an account made from the close of a day on, none where it was not running by then.
    public static double? MadeSince(IReadOnlyList<(DateOnly Session, decimal Value)> values, DateOnly from) =>
        values.Count == 0 || values[0].Session > from ? null : ReturnFrom(values[^1].Value, values.Last(point => point.Session <= from).Value);

    // What the index's fund made for each dollar over an account's own days, off the line the page draws of it; none where it holds none.
    public static decimal? FundSince(JudgeView view, IReadOnlyList<(DateOnly Session, decimal Value)> account) =>
        account.Count > 0 && view.Lines.Count > 3 && view.Lines[3].Values is { Count: > 0 } fund && fund[0].Session <= account[0].Session && fund.Last(point => point.Session <= account[0].Session).Value is var from and > 0m
            ? (fund[^1].Value / from) - 1m
            : null;

    // Every account over the same days: from the chosen account's first night, and for the picker's own from the night Statistics only
    // began as well, one not running by then saying so.
    static string Alternatives(JudgeView view, TradesAccount account)
    {
        const string Opening = "<div class=\"pk-against\"><h3 class=\"pk-h\">Is it better than the easy alternatives?</h3>";

        if (account.Across)
        {
            return Opening + "<p class=\"pk-note\">It picked from all 1,500 stocks at once, so no one index's accounts are set beside it.</p></div>";
        }

        var (version, partner) = (account.Version, view.Partner);
        var ofIndex = Universes.ByCode(view.Index) is { } universe ? PaperBooks.Fund(universe.Code) : string.Empty;

        IReadOnlyList<(DateOnly, decimal)> Line(int at) => view.Lines.Count > at ? view.Lines[at].Values : [];

        var rows = new List<(string Name, string? Note, IReadOnlyList<(DateOnly Session, decimal Value)> Values, bool Me)>();

        if (!account.Record && account.Key != PartnerKey)
        {
            rows.Add((Escaped(account.Words), null, version.Values, true));
        }

        if (view.Record is { } record)
        {
            rows.Add((Escaped(PickerNames.Running), null, record.Values, account.Record));
        }

        if (partner is not null)
        {
            rows.Add((Escaped(PartnerPicks.AccountName), $"its own top {PartnerPicks.Count.ToString(CultureInfo.InvariantCulture)} a night by its score. If the picker cannot beat it, the AI adds nothing over {PartnerYardstick}", partner.Values, account.Key == PartnerKey));
        }

        rows.Add(("Random picks", string.Create(CultureInfo.InvariantCulture, $"the middle of {JudgeAccounts.RandomDraws:#,0} random accounts"), Line(2), false));
        rows.Add(($"Just holding the index{(ofIndex.Length == 0 ? string.Empty : $", <span class=\"fund\">{Escaped(ofIndex)}</span>")}", null, Line(3), false));

        var started = version.Values.Count > 0 ? version.Values[0].Session : version.First;
        var days = new List<DateOnly> { started };
        var later = string.Empty;

        if (account.Record && partner is { Values: [var began, ..] } && began.Session > started)
        {
            days.Add(began.Session);
            later = $"<p class=\"pk-note\" data-partner-from>Statistics only began on {DayOf(began.Session)}, so the last column counts every account from that day.</p>";
        }

        string Share(IReadOnlyList<(DateOnly, decimal)> values, DateOnly from) =>
            $"<td class=\"r num\">{(MadeSince(values, from) is { } share ? MarkRenderer.PaperPercent(share) : NotRunningYet)}</td>";

        var table = "<div class=\"tbl-wrap\"><table class=\"list-table\" data-alternatives><thead><tr><th>Same money, sizing and costs</th>"
            + string.Concat(days.Select(day => $"<th class=\"r\">Since {DayOf(day)}</th>")) + "</tr></thead><tbody>"
            + string.Concat(rows.Select(row => $"<tr{(row.Me ? " class=\"me\"" : string.Empty)}><td>{row.Name}{(row.Note is null ? string.Empty : $"<span class=\"row-note\">{Escaped(row.Note)}</span>")}</td>{string.Concat(days.Select(day => Share(row.Values, day)))}</tr>"))
            + "</tbody></table></div>" + later;

        return Opening + table + $"<p class=\"pk-note\" data-record-count>{WhichIsBetter(view, account)}</p></div>";
    }

    // Whether the picks finished so far can say which is better: each pick is measured on its own, so the count is of picks and not of
    // the trades its cash let it make, and says so where the two differ.
    static string WhichIsBetter(JudgeView view, TradesAccount account)
    {
        var own = account.Version.Score;
        var other = account.Key == PartnerKey ? view.Record?.Score : view.Partner?.Score;
        var fewest = own.Closed >= JudgeScore.Firm && other is { } theirs && theirs.Closed < JudgeScore.Firm ? theirs.Closed : own.Closed;

        if (fewest < JudgeScore.Firm)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Too early to say which is better: {fewest:#,0} of the {JudgeScore.Firm} {PicksAVerdictNeeds}.")
                + (fewest == own.Closed && account.Version.Statement?.ClosedCount == fewest ? string.Empty : " A pick counts here once its plan has run its course, even where the account had no cash to buy it.");
        }

        var (picker, partner) = account.Key == PartnerKey ? (view.Record?.Score, own) : (own, view.Partner?.Score);

        return picker is { } mine && partner is { } beside
            ? string.Create(CultureInfo.InvariantCulture, $"{AgainstThePartnerTile}, over {fewest:#,0} finished picks or more each: {Escaped(PartnerPicks.AgainstThePartner(mine, beside))}.")
            : string.Create(CultureInfo.InvariantCulture, $"{fewest:#,0} finished picks, and no other account to set them beside.");
    }

    static string StackCell(string label, string body, string marks = "", string classes = " class=\"r num\"") => $"<td data-l=\"{label}\"{classes}{marks}><span class=\"cell\">{body}</span></td>";

    static string StackMoney(string label, decimal money, string mark, bool signed = false, bool strong = false)
    {
        var drawn = signed ? MarkRenderer.SignedMoney(money) : MarkRenderer.Whole(money);

        return StackCell(label, strong ? $"<b>{drawn}</b>" : drawn, $" data-{mark}=\"{MarkRenderer.Cents(money)}\"");
    }

    // One account's row: its first cell, its figures in the order it is read, and what the table sets beside them.
    static string AccountRow(string named, string first, PaperStatement statement, string rest, string marks, bool chosen)
    {
        var adds = statement.AddsUp;
        string[] classes = [.. new[] { chosen ? "sel" : null, adds ? null : "adds-no" }.OfType<string>()];

        return $"<tr data-statement=\"{Escaped(named)}\" data-adds=\"{(adds ? "yes" : "no")}\"{marks}{(classes.Length == 0 ? string.Empty : $" class=\"{string.Join(' ', classes)}\"")}>"
            + StackCell("Account", first + (adds ? string.Empty : $"<span class=\"adds-miss\">{Escaped(MarkRenderer.MissWords(statement))}</span>"), classes: string.Empty)
            + rest + "</tr>";
    }

    // The account on each index beside the others, and the three together, each row that index's own page's figures.
    static string SideBySide(JudgeView view, TradesAccount account)
    {
        if (!account.Record && account.Key != PartnerKey)
        {
            return string.Empty;
        }

        (UniverseChoice Universe, PaperStatement Statement)[] rows =
        [
            .. Universes.Offered.Select(universe => (universe, view.Beside.FirstOrDefault(one => one.Index == universe.Code)))
                .Select(pair => (pair.universe, account.Record ? pair.Item2?.Own : pair.Item2?.Partner))
                .Where(pair => pair.Item2 is not null)
                .Select(pair => (pair.universe, pair.Item2!)),
        ];

        if (rows.Length < 2)
        {
            return string.Empty;
        }

        static string Figures(PaperStatement statement) =>
            StackMoney("Started with", statement.Started, "started") + StackMoney("Finished trades", statement.Closed, "closed-result", signed: true) + StackMoney("Open trades", statement.OpenResult, "open-result", signed: true)
            + StackMoney("Worth now", statement.Now, "now", strong: true)
            + StackCell("Up or down", $"{MarkRenderer.SignedMoney(statement.Made)} <span class=\"row-note\">{MarkRenderer.OfStart(statement.Made, statement.Started)}</span>", $" data-made=\"{MarkRenderer.Cents(statement.Made)}\"")
            + StackMoney("Cash left over", statement.Cash, "cash");

        var together = PaperStatement.Together(rows.Select(row => row.Statement));
        var (many, total) = rows.Length == 3 ? ("three", "All three together") : ("two", "Both together");

        return $"<section class=\"card\" data-region=\"picker-indexes\"><div class=\"card-h\"><div><div class=\"lbl\">All three indexes</div><h2>Its {many} accounts side by side</h2></div></div><div class=\"card-b\"><div class=\"tbl-wrap\"><table class=\"list-table statement stack\"{RepeatedRows.Records(RepeatedRows.Statement)}><thead><tr><th>Account</th><th class=\"r\">Started with</th><th class=\"r\">Finished trades</th><th class=\"r\">Open trades</th><th class=\"r\">Worth now</th><th class=\"r\">Up or down</th><th class=\"r\">Cash left over</th></tr></thead><tbody>"
            + string.Concat(rows.Select(row => AccountRow(
                row.Universe.Name,
                $"<a class=\"st-rule\" href=\"{new JudgeTradesLink(row.Universe.Word, account.Record ? null : account.Key).Href()}\"{(row.Universe.Code == view.Index ? " aria-current=\"true\"" : string.Empty)}>{Escaped(row.Universe.Name)}</a>",
                row.Statement,
                Figures(row.Statement),
                $" data-pk-index=\"{Escaped(row.Universe.Code)}\"",
                row.Universe.Code == view.Index)))
            + $"<tr class=\"st-sub st-total\" data-pk-index=\"all\">{StackCell("Account", total, classes: string.Empty)}{Figures(together)}</tr></tbody></table></div></div></section>";
    }

    // The trade a pick's line draws: its account's statement's, and where a view carries no statement the same worked off what its
    // account did with the pick.
    static StatementTrade DrawnOf(JudgeVersionView version, JudgeCardView pick)
    {
        if (StatedOf(version, pick) is { } stated)
        {
            return stated;
        }

        var held = pick.Held!;
        var trade = new PaperTrade(pick.Ticker, held.Bought, held.Paid, held.Stop, held.Ended, held.Sold, held.RoundTrip, pick.Rank)
        {
            HalfSoldOn = held.HalfSoldOn,
            HalfSale = held.HalfSale,
            RestSale = held.RestSale,
            Dividends = held.Dividends,
        };

        return PaperStatement.Stated(new PaperTaken(trade, held.Shares ?? 0, null), held.Ended ?? DateOnly.MaxValue, _ => true, (_, _) => held.Now);
    }

    static string LineStock(JudgeCardView pick) =>
        $"<span class=\"pk-stock\" role=\"cell\"><a class=\"name-link\" href=\"{Escaped(MarkRenderer.ChartAt(pick.Ticker, pick.Status))}\">{Escaped(pick.Ticker)}</a>{CompanyName.Drawn(pick.Company, tag: "small")}</span>";

    static string LineColumns(string between, string third) =>
        $"<div class=\"pk-cols\" role=\"row\"><span role=\"columnheader\">Stock</span><span role=\"columnheader\">{between}</span><span role=\"columnheader\">Cost</span><span role=\"columnheader\">{third}</span><span role=\"columnheader\">Gain or loss</span></div>";

    // Its cost at the price it paid, what it is worth or came to, and what it made in dollars and per cent of its cost.
    static string LineMoney(StatementTrade trade, string third, decimal money, OrderStatus? status) =>
        $"<span class=\"pk-n\" role=\"cell\" data-l=\"Cost\" data-pk-cost=\"{MarkRenderer.Cents(trade.AtItsPrice)}\"{FactMark(CostFact)}>{MarkRenderer.Whole(trade.AtItsPrice)}</span>"
        + $"<span class=\"pk-n\" role=\"cell\" data-l=\"{third}\" data-pk-worth=\"{MarkRenderer.Cents(money)}\">{MarkRenderer.Whole(money)}</span>"
        + $"<span class=\"pk-n pk-res\" role=\"cell\" data-l=\"Gain or loss\" data-pk-result=\"{MarkRenderer.Cents(trade.Result)}\">{MarkRenderer.SignedMoney(trade.Result)}<small>{MarkRenderer.OfCostShort(trade, MarkRenderer.OfCostKey(status))}</small></span>";

    static string LineOf(JudgeCardView pick, string of, string line) =>
        $"<div class=\"pk-line\" role=\"row\" data-row data-row-of=\"{of}\" data-pk-line=\"{line}\"{StateMarks(DrawnState(pick), pick.Status)}>";

    // The shares a trade bought, as its record counts them.
    static string LineShares(StatementTrade trade) => $"<b{FactMark(SharesFact)}>{string.Create(CultureInfo.InvariantCulture, $"{trade.Shares:#,0}")} {(trade.Shares == 1 ? "share" : "shares")}</b>";

    static string ToTrade(decimal money) => money <= 0m ? string.Empty : (money < 0.5m ? "under $1" : MarkRenderer.Whole(money)) + " to trade";

    // The facts the picker named as deciding a pick, each with its value in the class its sign gives; its reason where it named none.
    static string PickedFor(JudgeCardView pick, string opening)
    {
        static string Value(string value) =>
            value.Length > 1 && value[0] is '+' or '-' && char.IsDigit(value[1])
                ? $"<span class=\"{(value[0] == '+' ? "gain" : "loss")}\">{Escaped(value)}</span>"
                : Escaped(value);

        return pick.Named is { Count: > 0 } named
            ? $"{opening} for: {string.Join("; ", named.Select(fact => Escaped(JudgeFactView.LabelOf(fact.Key, fact.Words)) + " " + Value(fact.Value)))}"
            : $"{opening}: {(pick.ReasonByCode ? Escaped(pick.Reason) : ReaderText.AsWritten(Escaped(pick.Reason)))}";
    }

    static string LineNote(params string?[] said) => $"<p class=\"pk-more\">{string.Join(" \u00b7 ", said.Where(one => one is { Length: > 0 }))}</p>";

    // A bought trade's mark where no night's order changes listed it before the open it was bought at.
    // see: The AI stock picker's and the trained partner's buys carry the order changes' mark as the rules' do
    static string UntoldMark(JudgeCardView pick, JudgeHeld held, Func<string, DateOnly, DateOnly, bool>? untold) =>
        untold is not null && pick.Night is { } listed && untold(pick.Ticker, listed, held.Bought) ? $" <span class=\"pill pb-untold\" data-untold>{Escaped(OrderChanges.Untold)}</span>" : string.Empty;

    // A list's card: its heading with its count, its lines or tables, and what stands beneath them.
    static string ListCard(string list, string of, int count, int shown, string label, string heading, string body, string empty, string after = "") =>
        $"<section class=\"card\" data-list=\"{list}\"><div class=\"card-h\"><div><div class=\"lbl\">{Escaped(label)}</div><h2{ShownMarks(of, count, shown)}>{Escaped(heading)}</h2></div></div><div class=\"card-b\">"
        + (count > 0 ? body : $"<p class=\"empty\" data-none-of=\"{of}\">{Escaped(empty)}</p>") + after + "</div></section>";

    // What a list's cost, worth and gain leave to say, so a reader adding them up comes to the same figure.
    static string HowItAdds(IReadOnlyCollection<StatementTrade> trades, string third)
    {
        var (toTrade, paid) = (trades.Sum(trade => trade.ToTrade), trades.Where(trade => trade.Open).Sum(trade => trade.Paid + trade.Dividends));

        return toTrade <= 0m && paid <= 0m ? string.Empty
            : $"<p class=\"pk-note\">Gain or loss is {third} less Cost"
                + (toTrade > 0m ? $", with the {(toTrade < 0.5m ? "under $1" : MarkRenderer.Whole(toTrade))} it cost to buy them taken off" : string.Empty)
                + (paid > 0m ? $", and the {MarkRenderer.Whole(paid)} that parts already sold and dividends have paid into its cash added" : string.Empty) + ".</p>";
    }

    // The close an open trade is worth; or, where the account's last session has none of its stock, since when no price came and what
    // the trade counts at instead.
    static string PricedAt(StatementTrade trade, JudgeHeld held) =>
        trade.Marked && held.Now is { } close ? "last close " + MarkRenderer.DollarsOf(close)
        : held.NowOn is { } last ? $"no new price since {DayOf(last)}, so it counts at what it cost"
        : "its last close not read";

    // Open now: each bought and not yet sold, on the bar from its stop to its take-profit, with its money, how long it has been held,
    // what is at risk and why it was picked; every one on the page, and beneath them the cash, so the page adds up to what it is worth.
    // see: One bar draws a trade between its stop and its take-profit on every page that shows one
    static string OpenTrades(JudgeVersionView version, JudgeTradesLink link, Func<string, DateOnly, DateOnly, bool>? untold = null)
    {
        JudgeCardView[] open = [.. version.Picks.Where(pick => pick.Held is { Skipped: null, Ended: null }).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];

        string Line(JudgeCardView pick)
        {
            var held = pick.Held!;
            var trade = DrawnOf(version, pick);
            var whole = string.Equals(pick.Shape, JudgeMenu.Whole, StringComparison.Ordinal);
            // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
            var stop = held.StandsAt ?? held.Stop ?? pick.Stop;
            decimal? take = !whole && held.HalfSoldOn is not null ? null : held.Target ?? pick.Target;
            var day = version.Values.Count > 0 ? PaperAccount.HeldDays(held.Bought, version.Values[^1].Session) : held.Days;
            var limit = JudgeMenu.HoldOf(pick.Hold)?.Sessions;

            return LineOf(pick, OpenCounted, "open") + LineStock(pick)
                + MarkRenderer.Track(trade, stop, take, "stop", whole ? "take-profit" : "take-profit half at", " role=\"cell\"")
                + LineMoney(trade, "Worth now", trade.Worth, pick.Status)
                + LineNote(
                    $"{LineShares(trade)} bought at {MarkRenderer.DollarsOf(held.Paid)}{UntoldMark(pick, held, untold)}, {PricedAt(trade, held)}",
                    held is { HalfSoldOn: { } sold, HalfSale: { } at } ? $"<span data-part-sold>half sold {DayOf(sold)} at {MarkRenderer.DollarsOf(at)}{(held.Left is { } left ? string.Create(CultureInfo.InvariantCulture, $", {left:#,0} left") : string.Empty)}</span>" : null,
                    trade.Marked && day is { } on ? string.Create(CultureInfo.InvariantCulture, $"day {on}{(limit is { } most ? $" of {most}" : string.Empty)}") : null,
                    whole ? "stop fixed" : "stop trails its highest close",
                    held.Risk is { } risk ? "at risk if sold at its stop " + MarkRenderer.Whole(risk)
                        : stop > held.Paid ? "nothing at risk now: its stop has risen above the price it paid"
                        : stop == held.Paid ? "nothing at risk now: its stop stands at the price it paid" : null,
                    trade.Dividends > 0m ? "dividends " + MarkRenderer.Whole(trade.Dividends) : null,
                    ToTrade(trade.ToTrade))
                + $"<p class=\"pk-more\">{PickedFor(pick, "Picked " + DayOf(pick.Night))} <a class=\"why\" href=\"{(link with { Night = pick.Night, ByNight = true }).Href()}\">{Escaped(WhyTab)}</a></p></div>";
        }

        StatementTrade[] trades = version.Statement is { } stated ? [.. stated.Trades.Where(trade => trade.Open)] : [.. open.Select(pick => DrawnOf(version, pick))];
        var foot = $"<div class=\"pk-foot first\" data-total><span class=\"pk-fl\">Every open trade, {open.Length.ToString(CultureInfo.InvariantCulture)}</span><span class=\"pk-n\" data-cost=\"{MarkRenderer.Cents(trades.Sum(trade => trade.AtItsPrice))}\">{MarkRenderer.Whole(trades.Sum(trade => trade.AtItsPrice))}</span><span class=\"pk-n\" data-in-open=\"{MarkRenderer.Cents(trades.Sum(trade => trade.Worth))}\">{MarkRenderer.Whole(trades.Sum(trade => trade.Worth))}</span><span class=\"pk-n\" data-open-result=\"{MarkRenderer.Cents(trades.Sum(trade => trade.Result))}\">{MarkRenderer.SignedMoney(trades.Sum(trade => trade.Result))}</span></div>"
            + (version.Statement is { } whole ? $"<div class=\"pk-foot plain\"><span class=\"pk-fl\">Cash left over</span><span class=\"pk-n\"></span><span class=\"pk-n\">{MarkRenderer.Whole(whole.Cash)}</span><span class=\"pk-n\"></span></div><div class=\"pk-foot sum\"><span class=\"pk-fl\">Worth now</span><span class=\"pk-n\"></span><span class=\"pk-n\">{MarkRenderer.Whole(whole.Now)}</span><span class=\"pk-n\"></span></div>" : string.Empty);

        return ListCard(
            "open",
            OpenCounted,
            open.Length,
            open.Length,
            "Open now",
            open.Length == 0 ? "It holds nothing now" : string.Create(CultureInfo.InvariantCulture, $"{open.Length} trade{(open.Length == 1 ? string.Empty : "s")} it still holds"),
            "<p class=\"ot-legend\"><span><i class=\"ot-now\"></i>the last close</span><span><i class=\"ot-buy\"></i>the price it paid</span><span>The nearer the dot is to the left, the nearer the trade is to selling for its stop.</span></p>"
                + "<div role=\"table\" aria-label=\"Open trades\">" + LineColumns("Between its stop and its take-profit", "Worth now") + string.Concat(open.Select(Line)) + foot + "</div>" + HowItAdds(trades, "Worth now"),
            "No trade of this account is open now.");
    }

    // Why a finished trade sold, in its record's own words with the close before the sale: "Closed under its stop of $60.11, sold at the
    // next open"; a record keeping no reason in the words its walk ended in.
    // see: A sale on a close says when it sold and names the stop it closed under
    public static string WhyFinished(JudgeCardView pick)
    {
        const string Under = "at the next open after closing under ";
        const string Sold = "sold ";

        var why = TradeWords.Why(pick.Status) ?? WhySold(pick.Held!);

        why = why.StartsWith(Sold + Under, StringComparison.OrdinalIgnoreCase) ? why[Sold.Length..] : why;

        return why.StartsWith(Under, StringComparison.OrdinalIgnoreCase)
            ? "Closed under " + why[Under.Length..] + ", sold at the next open"
            : char.ToUpperInvariant(why[0]) + why[1..];
    }

    // Finished: each trade it has sold, why it sold, its money, and beneath them the total that stands at the top of the page; with the
    // account as it stood before the cap correction, folded, and the way to its nights.
    static string FinishedTrades(TradesAccount account, JudgeTradesLink link, Func<string, DateOnly, DateOnly, bool>? untold = null)
    {
        var version = account.Version;
        JudgeCardView[] closed = [.. version.Picks.Where(pick => pick.Held is { Skipped: null, Ended: not null }).OrderByDescending(pick => pick.Held!.Ended).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(closed, PageHolding(closed, pick => pick.Status, link.Trade, TradesPage) ?? link.Closed);

        string Line(JudgeCardView pick)
        {
            var held = pick.Held!;
            var trade = DrawnOf(version, pick);
            var days = PaperAccount.HeldDays(held.Bought, held.Ended!.Value);

            return LineOf(pick, ClosedCounted, "sold") + LineStock(pick)
                + $"<span class=\"pk-why\" role=\"cell\"><b data-why-sold{ReaderText.AsWordedMark}>{Escaped(WhyFinished(pick))}</b><small>Bought {DayOf(held.Bought)} at {MarkRenderer.DollarsOf(held.Paid)}{UntoldMark(pick, held, untold)}, sold {DayOf(held.Ended)} at {MarkRenderer.DollarsOf(PartSales.RestOf(trade.Trade) ?? trade.Price)}{(days is { } count ? $", {HeldHere} " + MarkRenderer.Many(count, "trading day", "trading days") : string.Empty)}{ReplayLink(pick.Status)}</small></span>"
                + LineMoney(trade, "Got back", trade.Worth + trade.Dividends, pick.Status)
                + LineNote(
                    LineShares(trade) + (trade.Dividends > 0m ? $", with {MarkRenderer.Whole(trade.Dividends)} in dividends" : string.Empty),
                    held.Risk is { } risk ? "at risk if sold at its stop " + MarkRenderer.Whole(risk) : null,
                    held.Result is { } per ? $"<span class=\"{(per < 0 ? "loss" : "gain")}\">{SignedDollars(per)}</span> for each $1 risked" : null,
                    ToTrade(trade.ToTrade))
                + $"<p class=\"pk-more\">{PickedFor(pick, "Picked")}</p></div>";
        }

        StatementTrade[] trades = version.Statement is { } stated ? [.. stated.Trades.Where(trade => !trade.Open)] : [.. closed.Select(pick => DrawnOf(version, pick))];
        var (gained, lost) = (trades.Count(trade => trade.Result > 0m), trades.Count(trade => trade.Result < 0m));
        var level = trades.Length - gained - lost;
        var foot = $"<div class=\"pk-foot first sum\" data-total><span class=\"pk-fl\">Every finished trade, {closed.Length.ToString("#,0", CultureInfo.InvariantCulture)}</span><span class=\"pk-n\" data-cost=\"{MarkRenderer.Cents(trades.Sum(trade => trade.AtItsPrice))}\">{MarkRenderer.Whole(trades.Sum(trade => trade.AtItsPrice))}</span><span class=\"pk-n\" data-proceeds=\"{MarkRenderer.Cents(trades.Sum(trade => trade.Worth + trade.Dividends))}\">{MarkRenderer.Whole(trades.Sum(trade => trade.Worth + trade.Dividends))}</span><span class=\"pk-n\" data-closed-result=\"{MarkRenderer.Cents(trades.Sum(trade => trade.Result))}\">{MarkRenderer.SignedMoney(trades.Sum(trade => trade.Result))}</span></div>";

        return ListCard(
            "closed",
            ClosedCounted,
            closed.Length,
            rows.Length,
            "Finished",
            closed.Length == 0 ? "It has sold nothing yet" : string.Create(CultureInfo.InvariantCulture, $"{closed.Length:#,0} trade{(closed.Length == 1 ? string.Empty : "s")} it has sold"),
            $"<p class=\"card-summary\" data-summary>{string.Create(CultureInfo.InvariantCulture, $"{gained:#,0} made money and {lost:#,0} lost money{(level > 0 ? $", and {level:#,0} came out level" : string.Empty)}. Newest first.")}</p>"
                + (closed.Length > TradesPage ? Pager("closed", page, closed.Length, to => (link with { Closed = to }).Href(), ClosedCounted) : string.Empty)
                + "<div role=\"table\" aria-label=\"Finished trades\">" + LineColumns("Why it sold", "Got back") + string.Concat(rows.Select(Line)) + foot + "</div>"
                + "<p class=\"pk-note\">This is the Finished trades line at the top of the page.</p>" + HowItAdds(trades, "Got back"),
            "Nothing has been sold yet. Each finished trade lists here with why it sold.",
            BeforeTheCorrection(version) + NightsLink(account, link));
    }

    // The picker's accounts as one statement: a row an account, each adding up, its return beside random picks' over its own days, each
    // name opening that account's own trades on this page.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    static string PickerStatement(JudgeView view, IReadOnlyList<TradesAccount> accounts, TradesAccount chosen, JudgeTradesLink link)
    {
        TradesAccount[] rows = [.. accounts.Where(one => one.Version.Statement is not null)];

        if (rows.Length == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder("<section class=\"card\" data-region=\"picker-statement\"><div class=\"card-h\"><div><div class=\"lbl\">Its accounts</div><h2>Every account, as a statement</h2></div></div><div class=\"card-b\"><p class=\"card-summary\" data-summary>The picker and the accounts it is tested against. Choose a name to see that account's own trades on this page.</p>");

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table statement stack\"" + RepeatedRows.Records(RepeatedRows.Statement) + " data-statement-summary><thead><tr><th>Account</th><th class=\"r\">Started with</th><th class=\"r\">Finished trades</th><th class=\"r\">Open trades</th><th class=\"r\">Worth now</th><th class=\"r\">Cash left over</th><th class=\"r\">In stocks</th><th class=\"r\">Up or down</th><th class=\"r\">Random picks, same days</th></tr></thead><tbody>");

        foreach (var one in rows)
        {
            var statement = one.Version.Statement!;
            var random = view.Lines.Count > 2 ? SameDays(view.Lines[2].Values, one.Version) : [];
            var against = random.Count > 1 && random[0].Value > 0m ? MarkRenderer.PaperPercent(ReturnFrom(random[^1].Value, random[0].Value)) : "-";
            var note = string.Create(CultureInfo.InvariantCulture, $"<span data-record-count>{statement.OpenCount} open, {statement.ClosedCount} closed</span>");

            html.Append(AccountRow(
                one.Words,
                $"<a class=\"st-rule\" href=\"{new JudgeTradesLink(link.Universe, one.Record ? null : one.Key).Href()}\"{(one == chosen ? " aria-current=\"true\"" : string.Empty)}>{Escaped(one.Words)}</a><span class=\"row-note\">{note}</span>",
                statement,
                StackMoney("Started with", statement.Started, "started") + StackMoney("Finished trades", statement.Closed, "closed-result", signed: true) + StackMoney("Open trades", statement.OpenResult, "open-result", signed: true)
                    + StackMoney("Worth now", statement.Now, "now") + StackMoney("Cash left over", statement.Cash, "cash") + StackMoney("In stocks", statement.InOpen, "in-open")
                    + StackCell("Up or down", statement.Return is { } made ? MarkRenderer.PaperPercent(made) : "-") + StackCell("Random picks, same days", against),
                $" data-account=\"{Escaped(one.Key)}\"",
                one == chosen));
        }

        html.Append("</tbody></table></div>");
        html.Append("<p class=\"pp-note\">Checks itself: every row's started with, plus its finished trades, plus its open trades, is what it is worth now, and its cash plus its stocks is the same figure. A row that does not add up is marked red and the night's check of every page fails.</p>");
        html.Append(VersusLine(view, chosen));
        html.Append("</div></section>");

        return html.ToString();
    }
}
