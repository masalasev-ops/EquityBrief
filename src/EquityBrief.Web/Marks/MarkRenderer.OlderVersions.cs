using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// An older version's parts, or a stopped test's: when it ran, whether it made money beside the fund over the same days and a test's
// beside its rule, what took its place or why it stopped, what it ran by, and its trades. Every figure of money is marked with what it is, so the sweep holds its result to its trades.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed partial class MarkRenderer
{
    const string OlderFixedFive = "The AI stock picker's fixed-5 account";

    public static string OlderName(string strategy) => strategy == OlderVersions.FixedFive ? OlderFixedFive : FamilyName(strategy);

    // Its dates, the year said once where both days are of one.
    static string OlderDates(OlderVersion version, string to) =>
        version.From == version.Until ? LongDay(version.From)
        : (version.From.Year == version.Until.Year ? ShortDay(version.From) : LongDay(version.From)) + to + LongDay(version.Until);

    // A version as its choice names it.
    public static string OlderChoice(OlderVersion version) =>
        (version.Test is { } test ? test.Line.Name : version.Strategy == OlderVersions.FixedFive ? "The account" : "Revision " + version.Number.ToString(Invariant)) + ", " + OlderDates(version, " to ");

    static string TradingDays(DateOnly from, DateOnly until) => Many(PaperAccount.HeldDays(from, until) ?? 0, "trading day", "trading days");

    public static string OlderHead(OlderVersion version, string indexName)
    {
        var name = version.Test is { } test ? OlderTestNamed(test.Line, version.Strategy, indexName)
            : Escaped(OlderName(version.Strategy)).Replace("fixed-5", "<span class=\"ov-one\">fixed-5</span>", StringComparison.Ordinal)
                + $" on the {Escaped(indexName)}" + (version.Strategy == OlderVersions.FixedFive ? string.Empty : ", revision " + version.Number.ToString(Invariant));
        var ran = version.From == version.Until ? $"It ran on {LongDay(version.From)} alone" : $"It ran from {OlderDates(version, " to ")}, {TradingDays(version.From, version.Until)}";
        var on = version.RanOn is { } beside ? $" Its settings then ran on beside the new version to {LongDay(beside.Until)}, so the two could be compared. The trades it made in those days are here too." : string.Empty;

        return $"<div class=\"ov-head\"><span class=\"vstate ov-closed\">Closed experiment</span><h2 class=\"ov-name\">{name}</h2><p class=\"pk-sub\">{ran}, and buys nothing now.{on}</p></div>";
    }

    // A stopped test by its name and the strategy it was a test of.
    static string OlderTestNamed(TestLine line, string strategy, string indexName) =>
        $"{Escaped(line.Name)}, a test of {Escaped(OlderName(strategy))} on the {Escaped(indexName)}";

    // A test stopped before it ever ran, as a closed experiment is headed.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    public static string OlderNeverRan(OlderWaited waited, string indexName) =>
        $"<div class=\"ov-head\"><span class=\"vstate ov-closed\">Closed experiment</span><h2 class=\"ov-name\">{OlderTestNamed(waited.Line, waited.Strategy, indexName)}</h2>"
        + $"<p class=\"pk-sub\">It never started. It waited for a place and was followed on its rule's own orders from {LongDay(waited.From)} to {LongDay(waited.Until)}, with no account and no money.</p></div>";

    // What a test that never ran came to on its rule's own orders, beside the rule over the same ones: the average trade of each in risks,
    // which is what it was followed in, since it held no account.
    public static string OlderFollowed(OlderWaited waited)
    {
        if (waited.Result is not { } own || waited.RuleResult is not { } rule)
        {
            return "<h2 class=\"pk-verdict\" data-summary>There is nothing to compare</h2><p class=\"pk-sub\">"
                + (waited.Ended == 0 ? "None of its rule's orders ended while it was followed." : $"{Many(waited.Ended, "order", "orders")} of its rule ended while it was followed, and it bought none of them that has been sold.") + "</p>";
        }

        var apart = Math.Round(own, 2) - Math.Round(rule, 2);
        var title = Math.Abs(apart) < 0.005 ? "It did the same as its rule" : apart > 0 ? "It did better than its rule" : "It did worse than its rule";
        var kept = waited.UnderFloor == 0 ? string.Empty : $" It left out {Many(waited.UnderFloor, "stock", "stocks")} the rule bought, because each opened too far under the price it would pay.";

        return $"<h2 class=\"pk-verdict\" data-summary>{title}</h2>"
            + FormattableString.Invariant($"<p class=\"pk-sub\">For each $1 it would have risked, its {Many(waited.Filled, "trade", "trades")} came to {Core.SignedFigure.Of(own, Core.SignedFigure.Cents)} on average. The rule's {Many(waited.RuleFilled, "trade", "trades")} on the same orders came to {Core.SignedFigure.Of(rule, Core.SignedFigure.Cents)}.{kept}</p>");
    }

    // What a stopped test changed and why it stopped, and what became of what it held where it ran.
    public static string OlderChanged(TestLine line, string why, OlderVersion? version = null, DateOnly? night = null)
    {
        var html = new StringBuilder("<div class=\"plan-box\">");

        void Row(string label, string said) => html.Append($"<div class=\"k\">{Escaped(label)}</div><div class=\"v\">{Escaped(said)}</div>");

        static string Sentences(IReadOnlyList<string> said) => string.Join(". ", said.Select(one => one.TrimEnd('.'))) + ".";

        Row("What the rule did", Sentences(line.RuleSays));
        Row("What this test did instead", Sentences(line.SaysWhole));
        Row("Why it stopped", why);

        if (version?.ClosedAt is { } closed)
        {
            var are = night is { } on && on < closed ? "are" : "were";

            Row("What it held", $"Its trades {are} sold at the open on {LongDay(closed)}, and its waiting orders {are} cancelled.");
        }

        return html.Append("</div>").Append(OlderExplained(string.Join(" ", line.Rule, line.Test, why))).ToString();
    }

    public static string OlderStoppedBy(bool byItself, DateOnly? stopped) =>
        (byItself ? "It stopped by itself" : "You stopped it") + (stopped is { } day ? $" on {LongDay(day)}" : string.Empty);

    // Did it make money: its result first, how it got there, and the fund over the same days beside it, with its rule where it was a test
    // of one. One that bought nothing has no result to set beside the fund.
    public static string OlderMoney(OlderAccount account)
    {
        var (version, statement) = (account.Version, account.Statement);

        if (statement.Trades.Count == 0)
        {
            var orders = account.Cancelled.Count + account.NeverFilled;

            return "<h2 class=\"pk-verdict\" data-summary>It bought nothing</h2><p class=\"pk-sub\">"
                + $"It ran for {TradingDays(version.From, version.Until)} and {(orders == 0 ? "bought no stock" : "none of its orders was filled")}, so there is no result to set beside the fund.</p>";
        }

        var (open, sold) = (statement.OpenCount, statement.ClosedCount);
        var gained = statement.Trades.Count(trade => !trade.Open && trade.Result > 0m);
        var made = Math.Round(statement.Made, 0, MidpointRounding.AwayFromZero);
        var (ends, stands) = open > 0 ? ("It is", "so far") : ("It ended", string.Empty);
        var title = made == 0m ? open > 0 ? "It is where it started" : "It ended where it started"
            : $"{ends} <span class=\"{(made > 0m ? "gain" : "loss")}\">{(made > 0m ? "up" : "down")} {Whole(Math.Abs(made))}</span>{(stands.Length > 0 ? " " + stands : string.Empty)}";
        var fund = $"The fund, {Escaped(PaperBooks.Fund(version.Index))},";
        var beside = statement.AccountAgainst is not { } apart ? $"{fund} has no stored close for those days, so the two can't be compared."
            : Math.Round(apart, 0, MidpointRounding.AwayFromZero) == 0m ? $"{fund} made the same over the same days."
            : $"{fund} {(open > 0 ? "is" : "was")} {Whole(Math.Abs(apart))} {(apart > 0m ? "behind it" : "ahead of it")} over the same days.";
        var through = LongDay(account.Through);
        var html = new StringBuilder($"<h2 class=\"pk-verdict\" data-summary>{title}</h2><p class=\"pk-sub\">That is {OfStart(statement.Made, statement.Started)} on the {Whole(statement.Started)} it started with, after trading costs. {beside}</p>");

        html.Append("<div class=\"pk-doing\"><div><h3 class=\"pk-h\">How it got there</h3><dl class=\"pk-tally\">");
        html.Append($"<dt>Started with<small>on {LongDay(version.From)}</small></dt><dd data-older-started=\"{Cents(statement.Started)}\">{Whole(statement.Started)}</dd>");
        html.Append($"<dt>Its trades<small>{(sold == 0 ? "none sold yet" : FormattableString.Invariant($"{sold:#,0} sold, {gained:#,0} of them for a gain"))}{(open > 0 ? FormattableString.Invariant($", {open:#,0} still open") : string.Empty)}</small></dt><dd data-older-made=\"{Cents(statement.Made)}\">{SignedMoney(statement.Made)}</dd>");
        html.Append($"<dt class=\"sum\">{(open > 0 ? "Worth now" : "Ended with")}</dt><dd class=\"sum\" data-older-now=\"{Cents(statement.Now)}\">{Whole(statement.Now)}</dd></dl></div>");
        html.Append($"<div><h3 class=\"pk-h\">Beside {(version.Test is null ? "the fund" : account.RuleMade is not null && account.FundMade is null ? "its rule" : "its rule and the fund")}, over the same days</h3>");

        if (account.FundMade is not null || account.RuleMade is not null)
        {
            // A rule that began after its test is counted from its own first day, and its row says so.
            string Its(decimal made) =>
                $"<tr><td>Its rule{(account.RuleFrom > version.From ? $", from {ShortDay(account.RuleFrom.Value)}" : string.Empty)}</td><td class=\"r num\" data-older-rule=\"{Cents(statement.Started + made)}\">{Whole(statement.Started + made)}</td><td class=\"r num\">{OfStart(made, statement.Started)}</td></tr>";

            html.Append($"<div class=\"tbl-wrap\"><table class=\"list-table ov-fund\"><thead><tr><th>From {(version.From.Year == account.Through.Year ? ShortDay(version.From) : LongDay(version.From))} to {through}</th><th class=\"r\">{Whole(statement.Started)} became</th><th class=\"r\">Up or down</th></tr></thead><tbody>");
            html.Append($"<tr class=\"me\"><td>This {(version.Test is null ? "version" : "test")}</td><td class=\"r num\">{Whole(statement.Now)}</td><td class=\"r num\">{OfStart(statement.Made, statement.Started)}</td></tr>");
            html.Append(account.RuleMade is { } its ? Its(its) : string.Empty);
            html.Append(account.FundMade is { } fundMade
                ? $"<tr><td>Just holding the index, <span class=\"fund\">{Escaped(PaperBooks.Fund(version.Index))}</span></td><td class=\"r num\" data-older-fund=\"{Cents(statement.Started + fundMade)}\">{Whole(statement.Started + fundMade)}</td><td class=\"r num\">{OfStart(fundMade, statement.Started)}</td></tr>"
                : string.Empty);
            html.Append("</tbody></table></div>");
        }

        var last = version.RanOn?.Until ?? version.Until;

        html.Append("<p class=\"pk-note\">"
            + (open > 0 ? $"It stopped buying on {LongDay(last)}. It still has {Many(open, "trade", "trades")} open, so both are counted to the close of {through}."
                : account.Through > last ? $"It stopped buying on {LongDay(last)}. Its last trade was sold on {through}, so both are counted to that day."
                : $"Its last trade was sold by {through}, the last day it ran, so both are counted to that day.")
            + " Dividends are counted on both sides.</p></div></div>");

        return html.ToString();
    }

    // What took its place, and what that one changed: what the version did, what the next did instead and why, in words for a reader who
    // never saw either; and for one no other took the place of, how it was stopped.
    public static (string Title, string Body) OlderReplaced(OlderVersion version, bool runsNow, DateOnly? night)
    {
        if (version.Next is not { } next)
        {
            var sold = version.ClosedAt is { } closed ? $"its trades {(night is { } on && on < closed ? "are" : "were")} sold at the open on {LongDay(closed)} and its orders {(night is { } by && by < closed ? "are" : "were")} cancelled" : "its orders were cancelled";
            var when = version.Stopped is { } day ? $" on {LongDay(day)}" : string.Empty;

            return ("Nothing", CardSummary(version.Strategy == OlderVersions.FixedFive
                ? $"You stopped this account{when}: {sold}. The AI stock picker itself goes on, on its own page."
                : $"You stopped {OlderName(version.Strategy)} on all three indexes{when}: {sold}.")
                + (version.Story is { WhyStopped: { } why } ? $"<div class=\"plan-box\" data-why-stopped><div class=\"k\">Why it was stopped</div><div class=\"v\">{Escaped(why)}</div></div>{OlderStoryBelow()}" : string.Empty));
        }

        var title = $"Revision {next.Number.ToString(Invariant)}, from {LongDay(next.From)}";

        if (version.Changed is not { } changed)
        {
            return (title, CardSummary("What it changed is not written down yet."));
        }

        var instead = runsNow ? changed.After : PastWords.Of(changed.After);
        var words = string.Join(" ", changed.Before, instead, changed.Why);
        var html = new StringBuilder("<div class=\"plan-box\">");

        foreach (var (label, said) in new[]
        {
            ("What this version did", changed.Before),
            ($"What revision {next.Number.ToString(Invariant)} {(runsNow ? "does" : "did")} instead", instead),
            ("Why it changed", changed.Why),
        })
        {
            html.Append($"<div class=\"k\">{Escaped(label)}</div><div class=\"v\">{Escaped(said)}</div>");
        }

        return (title, html.Append("</div>").Append(version.Story is null ? string.Empty : OlderStoryBelow()).Append(OlderExplained(words)).ToString());
    }

    // What two of its words mean, beneath the first card that says either.
    static string OlderExplained(string words) =>
        string.Join(" ", new[]
        {
            words.Contains("typical daily move", StringComparison.Ordinal) ? PlainChanges.TypicalMove : null,
            words.Contains("the risk", StringComparison.Ordinal) ? PlainChanges.TheRisk : null,
        }.OfType<string>()) is { Length: > 0 } said ? $"<p class=\"pk-note\">{Escaped(said)}</p>" : string.Empty;

    public static string OlderSettings(IReadOnlyList<OlderSetting> settings) =>
        "<div class=\"plan-box\">" + string.Concat(settings.Select(one => $"<div class=\"k\">{Escaped(one.Label)}</div><div class=\"v\">{Escaped(one.Words)}</div>")) + "</div>"
        + OlderExplained(string.Join(" ", settings.Select(one => one.Words)));

    // Its trades a line each, those still open first and then the newest sale, beneath them their totals, which come to its result; and
    // what became of the orders that bought nothing.
    public static (string Title, string Body) OlderTrades(OlderVersionsView view)
    {
        if (view.Account is not { } account)
        {
            return ("None", string.Empty);
        }

        OlderTrade[] trades = [.. account.Trades.OrderByDescending(trade => trade.Stated.Open).ThenByDescending(trade => trade.Stated.Trade.Ended).ThenByDescending(trade => trade.Stated.Trade.Bought).ThenBy(trade => trade.Stated.Trade.Ticker, StringComparer.Ordinal)];
        var unbought = OlderUnbought(account);

        if (trades.Length == 0)
        {
            return ("None", CardSummary("It bought nothing.") + unbought);
        }

        var open = trades.Any(trade => trade.Stated.Open);
        var dividends = trades.Sum(trade => trade.Stated.Dividends);
        var html = new StringBuilder("<div role=\"table\" aria-label=\"Its trades\">" + SharedColumns("Why it sold", open ? "Got back or worth now" : "Got back"));

        html.Append(string.Concat(trades.Select(trade => OlderLine(view, trade))));
        html.Append($"<div class=\"pk-foot first sum\" data-older-count=\"{trades.Length}\"><span class=\"pk-fl\">Every trade, {trades.Length:#,0}</span><span class=\"pk-n\">{Whole(trades.Sum(trade => trade.Stated.Cost))}</span><span class=\"pk-n\">{Whole(trades.Sum(trade => GotBack(trade.Stated)))}</span><span class=\"pk-n\">{SignedMoney(trades.Sum(trade => trade.Stated.Result))}</span></div></div>");
        html.Append($"<p class=\"pk-note\">What each cost and got back both count the cost of trading.{(dividends > 0m ? $" {Whole(dividends)} of what they got back is dividends." : string.Empty)}</p>");

        return (Many(trades.Length, "trade", "trades"), html.Append(unbought).ToString());
    }

    static decimal GotBack(StatementTrade trade) => trade.Worth + trade.Paid + trade.Dividends;

    static string OlderLine(OlderVersionsView view, OlderTrade line)
    {
        var (trade, own) = (line.Stated, line.Stated.Trade.AsSold());
        var by = trade.Open ? view.Account!.Through : own.Ended!.Value;
        var why = trade.Open ? "Still open"
            : line.ByItsEnd ? view.Account!.Version.Test is { } test ? $"Closed because {(test.ByItself ? "the test stopped by itself" : "you stopped the test")}, sold at the open"
                : view.Account.Version.Next is not null ? "Closed because its version was replaced, sold at the open"
                : view.Account.Version.Strategy == OlderVersions.FixedFive ? "Closed because you stopped the account, sold at the open" : "Closed because you stopped the strategy, sold at the open"
            : WhySold(trade.Trade, line.Why, line.AtItsLastClose);
        var ended = trade.Open ? trade.Marked ? $"last close {DollarsOf(trade.Price)}" : "its last close not read" : $"sold {ShortDay(by)} at {DollarsOf(PartSales.RestOf(own) ?? trade.Price)}";

        string Number(string label, decimal money, string figure) => $"<span class=\"pk-n\" role=\"cell\" data-l=\"{label}\" data-older-{figure}=\"{Cents(money)}\">{Whole(money)}</span>";

        return $"<div class=\"pk-line\" role=\"row\" data-older-row=\"{(trade.Open ? "open" : "sold")}\" data-ticker=\"{Escaped(own.Ticker)}\"><span class=\"pk-stock\" role=\"cell\"><a class=\"name-link\" href=\"{Escaped(ChartOf(own.Ticker))}\">{Escaped(own.Ticker)}</a>"
            + (CompanyName.Drawn(view.Companies.GetValueOrDefault(own.Ticker)) is { Length: > 0 } company ? $"<small>{company}</small>" : string.Empty) + "</span>"
            + $"<span class=\"pk-why\" role=\"cell\"><b>{Escaped(why)}</b><small>Bought {ShortDay(own.Bought)} at {DollarsOf(own.Buy)}, {ended}{(PaperAccount.HeldDays(own.Bought, by) is { } days ? $", held {Many(days, "trading day", "trading days")}" : string.Empty)}</small></span>"
            + Number("Cost", trade.Cost, "cost") + Number(trade.Open ? "Worth now" : "Got back", GotBack(trade), "back")
            + $"<span class=\"pk-n pk-res\" role=\"cell\" data-l=\"Gain or loss\" data-older-result=\"{Cents(trade.Result)}\">{SignedMoney(trade.Result)}<small>{(trade.Cost > 0m ? OfStart(trade.Result, trade.Cost) + " of cost" : string.Empty)}</small></span>"
            + $"<p class=\"pk-more\">{SharesOf(trade)}</p></div>";
    }

    // The orders of it that bought nothing: those still waiting as it ended, those whose price never came, and those its account passed over.
    static string OlderUnbought(OlderAccount account)
    {
        var said = new List<string>();
        var ended = account.Version.Next is not null ? "it was replaced" : account.Version.Test is { ByItself: true } ? "it stopped by itself" : "you stopped it";

        if (account.Cancelled.Count > 0)
        {
            var one = account.Cancelled.Count == 1;

            said.Add($"{account.Cancelled.Count.ToString("#,0", Invariant)} of its orders {(one ? "was" : "were")} still waiting when {ended}, {Joined(account.Cancelled)}. {(one ? "It was" : "They were")} cancelled.");
        }

        if (account.NeverFilled > 0)
        {
            said.Add($"{Many(account.NeverFilled, "order", "orders")} never reached {(account.NeverFilled == 1 ? "its" : "their")} price and bought nothing.");
        }

        foreach (var passed in account.PassedOver.GroupBy(one => one.Why, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var count = passed.Count();
            var why = passed.Key switch
            {
                PaperAccount.UnderTheCash => "it had too little cash left",
                PaperAccount.HeldAlready => count == 1 ? "it had the stock already" : "it had each stock already",
                PaperAccount.NotSized => "the size came to less than one share",
                _ => passed.Key,
            };

            said.Add($"{Many(count, "order", "orders")} reached {(count == 1 ? "its" : "their")} price and bought nothing, because {why}: {Joined([.. passed.Select(one => one.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)])}.");
        }

        return string.Concat(said.Select(line => $"<p class=\"pk-note\">{Escaped(line)}</p>"));
    }
}
