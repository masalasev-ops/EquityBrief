using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// From 24.49 where the trades tab is: the account chosen, the page of each list, and the past night opened, each a key of
// the tab's own address, the index kept as every page keeps it.
public sealed record JudgeTradesLink(string Universe, string? Account = null, int Open = 1, int Waiting = 1, int Closed = 1, int Nights = 1, DateOnly? Night = null)
{
    public const string AccountKey = "account";

    public const string OpenKey = "open";

    public const string WaitingKey = "waiting";

    public const string ClosedKey = "closed";

    public const string NightsKey = "nights";

    public const string NightKey = "night";

    public string Href()
    {
        var parts = new List<string> { Universes.Query + "=" + Universe };

        void Add(string key, string? value)
        {
            if (value is not null)
            {
                parts.Add(key + "=" + Uri.EscapeDataString(value));
            }
        }

        Add(AccountKey, Account);
        Add(OpenKey, Open > 1 ? Open.ToString(CultureInfo.InvariantCulture) : null);
        Add(WaitingKey, Waiting > 1 ? Waiting.ToString(CultureInfo.InvariantCulture) : null);
        Add(ClosedKey, Closed > 1 ? Closed.ToString(CultureInfo.InvariantCulture) : null);
        Add(NightsKey, Nights > 1 ? Nights.ToString(CultureInfo.InvariantCulture) : null);
        Add(NightKey, Night?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return SinglePageApp.PickerTradesRoute + "?" + string.Join("&amp;", parts);
    }
}

// The AI stock picker's own menu, its one home: its picks at its own address, its trades, every list paged at ten rows and its
// past nights one row a night, and what it learns. Tonight and Paper trading draw the rules alone, each with one line to the
// picker's page; the addresses its tabs on them had open its pages.
// see: The AI stock picker has a menu of its own, and Tonight and Paper trading show the rules alone
public sealed partial class SinglePageApp
{
    public const string PickerTabRoute = "#/picker";

    public const string PickerTradesRoute = "#/picker/trades";

    public const string PickerLearnsRoute = "#/picker/learns";

    public const string OldPickerTabRoute = "#/tonight/ai";

    public const string OldPickerTradesRoute = "#/paper/ai";

    public const string PickerMenu = "AI stock picker";

    public const string PickerPicksEntry = "Latest picks";

    public const string PickerTradesEntry = "Its trades";

    public const string PickerLearnsEntry = "What it learns";

    // The rows a list of the trades tab draws a page.
    public const int TradesPage = 10;

    public const string SeeItsTrades = "See its trades and every past night";

    static string IndexQuery(UniverseChoice reading) => reading == Universes.Large ? string.Empty : "?" + Universes.Query + "=" + reading.Word;

    // Tonight's one line beneath its tiles: how many the picker picked on the index tonight, and the way to them.
    public static string PickerTonightLine(int picked, UniverseChoice reading) =>
        string.Create(CultureInfo.InvariantCulture, $"<p class=\"picker-line\" data-picker-line=\"tonight\" data-picked=\"{picked}\">The AI stock picker picked {(picked == 0 ? "none" : picked.ToString(CultureInfo.InvariantCulture))} tonight. <a href=\"{PickerTabRoute}{IndexQuery(reading)}\">See its picks</a></p>");

    // Paper trading's one line: where the picker's trades are.
    public static string PickerPaperLine(UniverseChoice reading) =>
        $"<p class=\"picker-line\" data-picker-line=\"paper\">The AI stock picker's trades are on <a href=\"{PickerTradesRoute}{IndexQuery(reading)}\">its own page</a>.</p>";

    // A page's markup with a line set straight after its glance tiles, or at its head where it draws none.
    public static string AfterGlance(string html, string line)
    {
        var glance = html.IndexOf("<section class=\"tn-glance\"", StringComparison.Ordinal);
        var end = glance < 0 ? -1 : html.IndexOf("</section>", glance, StringComparison.Ordinal);

        return end < 0 ? line + html : html.Insert(end + "</section>".Length, line);
    }

    // The link from an account's region on the picks tab to its trades and past nights.
    static string TradesLink(UniverseChoice chosen, string account) =>
        $"<p class=\"judge-trades-link\" data-trades-link=\"{Escaped(account)}\"><a href=\"{new JudgeTradesLink(chosen.Word, account).Href()}\">{Escaped(SeeItsTrades)}</a></p>";

    // One account the trades tab offers: its key in the address, its words on the choice, and what it holds.
    public sealed record TradesAccount(string Key, string Words, JudgeVersionView Version, bool Record, bool Across);

    public const string PartnerKey = "partner";

    // The record's account, the running version's.
    public const string RecordKey = "record";

    // The trained partner's account as the yardstick the picker is measured against.
    // see: What it learns says the two verdicts in plain words and marks a picker rule resting on market-wide readings alone
    public const string PartnerYardstick = "plain statistics, which found nothing beyond luck in choosing stocks";

    public const string AgainstThePartnerTile = "AI against the partner";

    // The accounts the tab offers, the record first: the record's version, each earlier version, the record's fixed 5 and the
    // earlier version that picked across the three indices.
    public static IReadOnlyList<TradesAccount> TradesAccounts(JudgeView view)
    {
        var accounts = new List<TradesAccount>();

        if (view.Record is { } record)
        {
            accounts.Add(new TradesAccount(RecordKey,string.Create(CultureInfo.InvariantCulture, $"Version {record.Number}"), record, true, false));
        }

        accounts.AddRange(view.Earlier.Select(earlier => new TradesAccount(string.Create(CultureInfo.InvariantCulture, $"version-{earlier.Number}"), string.Create(CultureInfo.InvariantCulture, $"Version {earlier.Number}"), earlier, false, false)));

        if (view.FixedFive is { } five)
        {
            accounts.Add(new TradesAccount("fixed-five", "A fixed 5, its variant", five, false, false));
        }

        if (view.Partner is { } partner)
        {
            accounts.Add(new TradesAccount(PartnerKey, Core.Judge.PartnerPicks.AccountName, partner, false, false));
        }

        if (view.Across is { } across)
        {
            accounts.Add(new TradesAccount("across", "Version 1, all 1,500 stocks", across, false, true));
        }

        return accounts;
    }

    public string JudgeTradesRegion(JudgeView view, JudgeTradesLink link, string selector = "")
    {
        var chosen = Universes.ByCode(view.Index) ?? Universes.Large;
        var accounts = TradesAccounts(view);
        var account = accounts.FirstOrDefault(one => one.Key == link.Account) ?? accounts.FirstOrDefault();
        var html = new StringBuilder();

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"judge-trades\" data-index=\"{Escaped(view.Index)}\" data-account=\"{Escaped(account?.Key ?? "none")}\">");
        html.Append(Cards.Masthead("AI stock picker's trades: " + chosen.Titled, $"<span class=\"m-screen\">AI stock picker's trades: {Escaped(chosen.Titled)}</span>", view.Shown is { } night ? "Computed for " + night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "Not run yet"));
        html.Append(selector);
        html.Append("<div class=\"ap-title\"><div><div class=\"lbl\">AI stock picker</div>");
        html.Append(CultureInfo.InvariantCulture, $"<h1>Its paper trading, {Escaped(chosen.Name)}</h1>");
        html.Append($"<p class=\"lede\">Every trade your local model's picks made in their own paper account: what is open, what is waiting, what has closed, and every past night's picks. The trained partner trades beside it with the same money, sizing and costs, its own top 5 a night by its score: if the picker cannot beat it, the AI adds nothing over plain statistics. The partner stays as the yardstick: {PartnerYardstick}. Nothing here is one of the rules' trades.</p></div>");

        if (accounts.Count > 1)
        {
            html.Append("<nav class=\"ap-ver\" aria-label=\"Which account\">");

            foreach (var one in accounts)
            {
                html.Append(CultureInfo.InvariantCulture, $"<a class=\"ap-ver-b{(one == account ? " on" : string.Empty)}\" data-account=\"{Escaped(one.Key)}\" href=\"{(link with { Account = one.Key, Open = 1, Waiting = 1, Closed = 1, Nights = 1, Night = null }).Href()}\"{(one == account ? " aria-current=\"true\"" : string.Empty)}>{Escaped(one.Words)}</a>");
            }

            html.Append("</nav>");
        }

        html.Append("</div>");

        if (account is null)
        {
            html.Append($"<p class=\"empty\" data-trades=\"none\" data-summary>The AI stock picker has made no live pick on this index yet, so it holds no trade.</p><span data-none-of=\"{OpenCounted}\"></span><span data-none-of=\"{ClosedCounted}\"></span></section>");

            return html.ToString();
        }

        var version = account.Version;

        html.Append(TradesTiles(view, account));
        html.Append(CorrectedLine(view, account));
        html.Append(AccountHeader(version));
        html.Append(TradesChart(view, account));
        html.Append(OpenTrades(version, link, chosen, view.Untold));
        html.Append(WaitingTrades(version, link));
        html.Append(ClosedTrades(version, link, view.Untold));
        html.Append(PastNights(view, account, link, chosen));
        html.Append(BeforeTheCorrection(version));
        html.Append("</section>");

        return html.ToString();
    }

    // An account's return over its values as a tile draws it, none yet before it holds two.
    static string ShareOver(IReadOnlyList<(DateOnly Session, decimal Value)> values) =>
        values.Count > 1 && values[0].Value > 0m ? Figures.Share(ReturnFrom(values[^1].Value, values[0].Value)) : "None yet";

    // A comparison line read over the account's own sessions alone, so each tile and line is the same days.
    static IReadOnlyList<(DateOnly Session, decimal Value)> SameDays(IReadOnlyList<(DateOnly Session, decimal Value)> line, JudgeVersionView version) =>
        version.Values.Count == 0 ? [] : [.. line.Where(point => point.Session >= version.Values[0].Session)];

    // The account chosen and the account it is set against: the trained partner, or the picker's record where the partner is the
    // account chosen.
    static (JudgeVersionView? Against, string Words) Opposite(JudgeView view, TradesAccount account) =>
        account.Key == PartnerKey ? (view.Record, "AI stock picker") : (view.Partner, Core.Judge.PartnerPicks.AccountName);

    // The six tiles: the account chosen, the account it is set against, the rules', random picks', the index's, each over the
    // chosen account's own sessions, and the picker against the partner on the scoreboard's firm count of closed trades.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    static string TradesTiles(JudgeView view, TradesAccount account)
    {
        var version = account.Version;

        IReadOnlyList<(DateOnly Session, decimal Value)> Line(int at) => view.Lines.Count > at ? SameDays(view.Lines[at].Values, version) : [];

        var started = version.Values.Count > 0 ? version.Values[0].Session.ToString("d MMM", CultureInfo.InvariantCulture) : "its first night";
        var (against, againstWords) = Opposite(view, account);
        var (picker, partner) = account.Key == PartnerKey ? (view.Record, version) : (version, view.Partner);
        var verdict = picker is { } own && partner is { } theirs ? Core.Judge.PartnerPicks.AgainstThePartner(own.Score, theirs.Score) : Core.Judge.JudgeScore.NotToldApart;
        var tiles = new StringBuilder("<section class=\"ap-tiles six\" data-tiles>");

        // The account with its cash, and beside it each pick measured on its own, which every comparison reads.
        // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
        var onItsOwn = version.Score.PerDollar is { } perDollar
            ? string.Create(CultureInfo.InvariantCulture, $"; each pick on its own {(perDollar < 0 ? "-" : "+")}${Math.Abs(perDollar):0.00} per $1 risked over {version.Score.Closed} closed")
            : "; each pick on its own: none closed yet";

        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"account\"><span class=\"k\">{Escaped(Core.Judge.PickerAccounts.YourAccount)}: {Escaped(account.Key == PartnerKey ? Core.Judge.PartnerPicks.AccountName : "AI stock picker")}</span><b>{ShareOver(version.Values)}</b><span class=\"s\" data-own data-record-count>since {Escaped(started)}{(account.Key == PartnerKey ? $", {PartnerYardstick}; its top 5 a night" : ", your local model")}{Escaped(onItsOwn)}</span></div>");
        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t hl\" data-tile=\"against\"><span class=\"k\">{Escaped(againstWords)}</span><b>{(against is null ? "None yet" : ShareOver(SameDays(against.Values, version)))}</b><span class=\"s\">{(account.Key == PartnerKey ? "your local model, over the same days" : PartnerYardstick + "; its top 5 a night")}</span></div>");
        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"rules\"><span class=\"k\">The rules' trades</span><b>{ShareOver(Line(1))}</b><span class=\"s\">same days, same sizing</span></div>");
        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"random\"><span class=\"k\">Random picks</span><b>{ShareOver(Line(2))}</b><span class=\"s\">the middle of 1,000 random accounts</span></div>");
        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"index\"><span class=\"k\">Just holding the index</span><b>{ShareOver(Line(3))}</b><span class=\"s\">over the same days</span></div>");
        tiles.Append(CultureInfo.InvariantCulture, $"<div class=\"t\" data-tile=\"versus\" data-verdict=\"{Escaped(verdict)}\"><span class=\"k\">{AgainstThePartnerTile}</span><b>{Escaped(verdict)}</b><span class=\"s\">{picker?.Score.Closed ?? 0} and {partner?.Score.Closed ?? 0} of {Core.Judge.JudgeScore.Firm} closed picks each, measured on their own</span></div>");
        tiles.Append("</section>");

        return tiles.ToString();
    }

    static string TradesChart(JudgeView view, TradesAccount account)
    {
        var version = account.Version;
        var (against, againstWords) = Opposite(view, account);
        JudgeLineView[] lines =
        [
            new JudgeLineView(account.Record ? JudgeLineNames[0] : account.Words + ", its own account", version.Values),
            .. view.Lines.Skip(1).Select(line => line with { Values = SameDays(line.Values, version) }),
            new JudgeLineView(againstWords, against is null ? [] : SameDays(against.Values, version)),
        ];

        return "<section class=\"card\" data-region=\"trades-chart\"><div class=\"card-h\"><div><div class=\"lbl\">Its account over time</div><h2>The picker against the partner, the rules, random picks and the index</h2></div></div><div class=\"card-b\">"
            + JudgeChart(lines, [], "The account against the partner, the rules, random picks and the index", AccountLineWaits)
            + "<p class=\"pp-note\">Each line is the same money with the same sizing and costs, from the account's first night. Nights replayed from before the picker started are not drawn here.</p></div></section>";
    }

    // One list's page of rows, its pager and its rows, the page asked for held to the pages the list has.
    static (int Page, T[] Rows) PageOf<T>(IReadOnlyList<T> rows, int asked)
    {
        var pages = Math.Max(1, (rows.Count + TradesPage - 1) / TradesPage);
        var page = Math.Clamp(asked, 1, pages);

        return (page, [.. rows.Skip((page - 1) * TradesPage).Take(TradesPage)]);
    }

    // "1 to 10 of 23" with the carousels' two arrows, each a link to the page before or after, or a mark where there is none.
    static string Pager(string list, int page, int count, Func<int, string> href, string? of = null)
    {
        if (count == 0)
        {
            return string.Empty;
        }

        var pages = (count + TradesPage - 1) / TradesPage;
        var from = ((page - 1) * TradesPage) + 1;
        var to = Math.Min(count, page * TradesPage);

        string Arrow(int other, string words, string mark) =>
            other >= 1 && other <= pages && other != page
                ? $"<a class=\"ap-arrow\" href=\"{href(other)}\" aria-label=\"{words}\">{mark}</a>"
                : $"<span class=\"ap-arrow off\" aria-hidden=\"true\">{mark}</span>";

        return string.Create(CultureInfo.InvariantCulture, $"<div class=\"ap-pager\" data-pager=\"{list}\"><span{(of is null ? string.Empty : ShownMarks(of, count, to - from + 1))}>{from} to {to} of {count}</span>")
            + Arrow(page - 1, "Previous page", "&#8249;")
            + Arrow(page + 1, "Next page", "&#8250;")
            + "</div>";
    }

    // The account's header: its free cash, what its open trades cost and how many are open, as its walk left them.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    static string AccountHeader(JudgeVersionView version) =>
        version.Walk is { } walk
            ? string.Create(CultureInfo.InvariantCulture, $"<p class=\"ap-head\" data-account-head data-cash=\"{walk.Cash:0.00}\" data-open=\"{walk.Open}\">Cash <b>{Dollars(walk.Cash)}</b> · invested <b>{Dollars(walk.Invested)}</b> · {CountSame(OpenCounted, walk.Open, $"{walk.Open} open {(walk.Open == 1 ? "trade" : "trades")}")}</p>")
            : string.Empty;

    // The account as it was walked before the cap correction, to its last night: the settings' cap in one stock and a stock
    // held twice allowed, every trade with its shares and cost or why it bought none, folded and read by nothing else.
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    static string BeforeTheCorrection(JudgeVersionView version)
    {
        if (version.Before is not { } before || before.Trades.Count == 0)
        {
            return string.Empty;
        }

        var rows = new StringBuilder();

        foreach (var taken in before.Trades.OrderBy(one => one.Trade.Bought).ThenBy(one => one.Trade.Place))
        {
            rows.Append(CultureInfo.InvariantCulture, $"<tr data-row><td><b>{Escaped(taken.Trade.Ticker)}</b></td><td>{DayOf(taken.Trade.Bought)} at {Dollars(taken.Trade.Buy)}</td><td>{(taken.Skipped is { } why ? "none: " + Escaped(why) : taken.Shares.ToString("#,0", CultureInfo.InvariantCulture))}</td><td>{(taken.Skipped is null ? Dollars(taken.Shares * taken.Trade.Buy) : string.Empty)}</td><td>{(taken.Trade.Ended is { } ended && ended <= Core.Judge.PickerAccounts.BeforeThrough ? DayOf(ended) + " at " + Dollars(taken.Trade.Sale ?? 0m) : "open")}</td></tr>");
        }

        return string.Create(CultureInfo.InvariantCulture, $"<details class=\"card ap-before\" data-before><summary><b>{Escaped(Core.Judge.PickerAccounts.BeforeHeading)}</b> <span data-record-count>cash {Dollars(before.Cash)} · invested {Dollars(before.Invested)} · {before.Open} open · {(before.Return is { } made ? Figures.Share(made) : "none")}</span></summary>")
            + "<p class=\"pp-note\">How this account stood before every picker account was walked at a tenth of the account in one stock and holding no stock twice: the settings' own cap, a stock held twice allowed. Kept as it stood; nothing reads it but this page.</p>"
            + $"<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"><thead><tr><th>Stock</th><th>Bought</th><th>Shares</th><th>Cost</th><th>Sold</th></tr></thead><tbody>{rows}</tbody></table></div></details>";
    }

    // A trade's shares, what they cost and the money at risk at its stop, as its account bought them.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    const string MoneyHead = "<th>Shares</th><th>Cost</th><th>At risk</th>";

    static string MoneyCells(JudgeHeld held) =>
        string.Create(CultureInfo.InvariantCulture, $"<td data-shares>{(held.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) : "none")}</td><td>{(held.Cost is { } cost ? Dollars(cost) : "none")}</td><td>{(held.Risk is { } risk ? Dollars(risk) : "none")}</td>");

    // From 24.54 a pick's row carries the state it is drawn as and the one read's key for it, as a pick's card does.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static string RowOf(JudgeCardView pick, string of) => "<tr data-row data-row-of=\"" + of + "\"" + StateMarks(DrawnState(pick), pick.Status) + ">";

    // The names an account's open, waiting and closed trades and its picks not bought are counted under, on its trades page and
    // wherever a figure of them stands, so the sweep holds each to the rows its list draws.
    // see: Every count of an account's trades is held to the rows it counts, and every open trade and waiting order to its shares and money
    public const string OpenCounted = "picker-open";

    public const string WaitingCounted = "picker-waiting";

    public const string ClosedCounted = "picker-closed";

    public const string UnboughtCounted = "picker-not-bought";

    // A list's count with how many of its rows this page shows.
    static string ShownMarks(string of, int count, int shown) =>
        string.Create(CultureInfo.InvariantCulture, $" data-count-of=\"{of}\" data-count=\"{count}\" data-count-shown=\"{shown}\"");

    // A figure stated again beside its own page's list, and one whose rows another page draws, its address as an attribute holds it.
    public static string CountSame(string of, int count, string words) =>
        string.Create(CultureInfo.InvariantCulture, $"<span data-count-of=\"{of}\" data-count=\"{count}\" data-count-same>{Escaped(words)}</span>");

    public static string CountAt(string of, int count, string address, string words) =>
        string.Create(CultureInfo.InvariantCulture, $"<span data-count-of=\"{of}\" data-count=\"{count}\" data-count-at=\"{address}\">{Escaped(words)}</span>");

    static string Stock(JudgeCardView pick) =>
        $"<td><b><a href=\"{Marks.MarkRenderer.ChartRoute}{Escaped(pick.Ticker)}\">{Escaped(pick.Ticker)}</a></b>{(pick.Company is { Length: > 0 } company ? $"<small>{Escaped(company)}</small>" : string.Empty)}</td>";

    static string DayOf(DateOnly? day) => day?.ToString("d MMM", CultureInfo.InvariantCulture) ?? string.Empty;

    static string List(string list, string of, int count, string label, string heading, string? lede, string head, IReadOnlyList<string> rows, string pager, string empty) =>
        $"<section class=\"card\" data-list=\"{list}\"><div class=\"card-h\"><div><div class=\"lbl\">{Escaped(label)}</div><h2{ShownMarks(of, count, rows.Count)}>{Escaped(heading)}</h2>{(lede is null ? string.Empty : $"<p class=\"lede\">{Escaped(lede)}</p>")}</div></div><div class=\"card-b\">"
        + (rows.Count > 0
            ? $"{pager}<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"><thead><tr>{head}</tr></thead><tbody>{string.Concat(rows)}</tbody></table></div>"
            : $"<p class=\"empty\" data-none-of=\"{of}\">{Escaped(empty)}</p>")
        + "</div></section>";

    // A bought trade's buy, and beside it the mark where no night's order changes listed it before the open it was bought at.
    // see: The AI stock picker's and the trained partner's buys carry the order changes' mark as the rules' do
    public static string BoughtCell(JudgeCardView pick, JudgeHeld held, Func<string, DateOnly, DateOnly, bool>? untold) =>
        $"<td>{DayOf(held.Bought)} at {Dollars(held.Paid)}"
        + (untold is not null && pick.Night is { } listed && untold(pick.Ticker, listed, held.Bought) ? $" <span class=\"pill pb-untold\" data-untold>{Escaped(Core.Paper.OrderChanges.Untold)}</span>" : string.Empty)
        + "</td>";

    // Open now: each bought and not yet sold, with its plan's prices from the price it paid, its newest close and how long it
    // has been held of its limit.
    static string OpenTrades(JudgeVersionView version, JudgeTradesLink link, UniverseChoice chosen, Func<string, DateOnly, DateOnly, bool>? untold = null)
    {
        JudgeCardView[] open = [.. version.Picks.Where(pick => pick.Held is { Skipped: null, Ended: null }).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(open, link.Open);

        string Row(JudgeCardView pick)
        {
            var held = pick.Held!;
            var whole = string.Equals(pick.Shape, JudgeMenu.Whole, StringComparison.Ordinal);
            var target = held.Target ?? pick.Target;
            double? since = held.Now is { } now && held.Paid > 0m ? Core.Prices.Statistic.FromRatio((now / held.Paid) - 1m) : null;
            var limit = JudgeMenu.HoldOf(pick.Hold)?.Sessions;

            return RowOf(pick, OpenCounted) + Stock(pick)
                + $"<td>{DayOf(pick.Night)}</td>"
                + BoughtCell(pick, held, untold)
                + MoneyCells(held)
                + $"<td class=\"dn\">{Dollars(held.Stop ?? pick.Stop)}</td>"
                + $"<td class=\"up\">{(whole ? Dollars(target) : "half at " + Dollars(target) + ", then trails")}</td>"
                + $"<td>{(held.Now is { } close ? Dollars(close) : "none yet")}</td>"
                + $"<td class=\"{(since < 0 ? "dn" : "up")}\">{(since is { } made ? Figures.Share(made) : "none yet")}</td>"
                + string.Create(CultureInfo.InvariantCulture, $"<td>{held.Days ?? 0} of {(limit is { } sessions ? sessions.ToString(CultureInfo.InvariantCulture) : "its")} days</td>")
                + $"<td><a class=\"why\" href=\"{(link with { Night = pick.Night }).Href()}\">{Escaped(WhyTab)}</a></td>"
                + "</tr>";
        }

        return List(
            "open",
            OpenCounted,
            open.Length,
            "Open now",
            string.Create(CultureInfo.InvariantCulture, $"{open.Length} open trade{(open.Length == 1 ? string.Empty : "s")}"),
            null,
            "<th>Stock</th><th>Picked</th><th>Bought</th>" + MoneyHead + "<th>Stop</th><th>Take-profit</th><th>Last close</th><th>Since bought</th><th>Held</th><th></th>",
            [.. rows.Select(Row)],
            Pager("open", page, open.Length, to => (link with { Open = to }).Href(), OpenCounted),
            "No trade of this account is open now.");
    }

    // The session its order's last day falls on: the order's sessions counted from the open after its night.
    static DateOnly OrderEnds(DateOnly night)
    {
        var day = night;

        for (var session = 0; session < Core.Loop.BuyRanges.OrderSessions; session++)
        {
            day = Open(day);
        }

        return day;
    }

    // Where a pick not bought stands: waiting within its order, or not bought and why.
    public static string WhereItStands(JudgeCardView pick)
    {
        var ceiling = pick.Range is { } range ? Dollars(Core.Prices.Statistic.ToPrice(range.Ceiling)) : null;
        decimal? floor = pick.Range is { Floor: { } low } ? Core.Prices.Statistic.ToPrice(low) : null;

        return pick.Held switch
        {
            null when pick.Range is not null && pick.Night is { } night => pick.Opened
                ? $"<span class=\"ap-st wait\">Waiting</span> opened above; buys if it dips back to {ceiling} by {DayOf(OrderEnds(night))}"
                : $"<span class=\"ap-st wait\">Waiting</span> buys at the open if it opens in its range, or if it dips back to {ceiling} by {DayOf(OrderEnds(night))}",
            null => "<span class=\"ap-st wait\">Waiting</span> buys at the next open, not yet read by a night",
            { Skipped: Core.Cards.PaperAccount.UnderTheCash } => "<span class=\"ap-st no\">Not bought</span> " + Escaped(Core.Judge.PickerAccounts.NoCash["Not bought ".Length..]),
            { Skipped: Core.Cards.PaperAccount.HeldAlready } => "<span class=\"ap-st no\">Not bought</span> " + Escaped(Core.Judge.PickerAccounts.HeldAlreadyWords["Not bought ".Length..]),
            { Skipped: JudgeAccounts.OpenedBelow } when floor is { } under => decimal.Round(under, 2) == decimal.Round(pick.Stop, 2)
                ? $"<span class=\"ap-st no\">Not bought</span> opened below {Dollars(under)}, under its stop"
                : $"<span class=\"ap-st no\">Not bought</span> opened below {Dollars(under)}, too far below the buy",
            { Skipped: JudgeAccounts.OpenedAbove } => $"<span class=\"ap-st no\">Not bought</span> opened above {ceiling} and did not dip back to it in time",
            { Skipped: { } why } => $"<span class=\"ap-st no\">Not bought</span> {Escaped(why)}",
            _ => string.Empty,
        };
    }

    public const string NotBoughtHeading = "Picks not bought, and why";

    // The live orders alone, each waiting within its order; and beneath, closed until clicked, every pick its account bought
    // nothing of, each with why.
    // see: The picker's waiting table holds its live orders alone and its picks not bought sit closed beneath it, each with why
    static string WaitingTrades(JudgeVersionView version, JudgeTradesLink link)
    {
        JudgeCardView[] waiting = [.. version.Picks.Where(pick => pick.Held is null).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];
        JudgeCardView[] unbought = [.. version.Picks.Where(pick => pick.Held is { Skipped: not null }).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(waiting, link.Waiting);

        string Range(JudgeCardView pick) => pick.Range is { } range
            ? range.Floor is { } low
                ? $"{Dollars(Core.Prices.Statistic.ToPrice(low))} and {Dollars(Core.Prices.Statistic.ToPrice(range.Ceiling))}"
                : $"up to {Dollars(Core.Prices.Statistic.ToPrice(range.Ceiling))}"
            : "at the open";

        var notBought = unbought.Length == 0
            ? string.Empty
            : $"<details class=\"ap-notbought\" data-not-bought=\"{unbought.Length.ToString(CultureInfo.InvariantCulture)}\"><summary{ShownMarks(UnboughtCounted, unbought.Length, unbought.Length)}>{Escaped(NotBoughtHeading)} ({unbought.Length.ToString(CultureInfo.InvariantCulture)})</summary>"
                + "<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"><thead><tr><th>Stock</th><th>Picked</th><th>Buys between</th><th>Why it was not bought</th></tr></thead><tbody>"
                + string.Concat(unbought.Select(pick => RowOf(pick, UnboughtCounted) + Stock(pick) + $"<td>{DayOf(pick.Night)}</td><td>{Range(pick)}</td><td>{WhereItStands(pick)}</td></tr>"))
                + "</tbody></table></div></details>";

        const string End = "</div></section>";

        var list = List(
            "waiting",
            WaitingCounted,
            waiting.Length,
            "Waiting",
            string.Create(CultureInfo.InvariantCulture, $"{waiting.Length} waiting within their {Core.Loop.BuyRanges.OrderSessions} days"),
            null,
            "<th>Stock</th><th>Picked</th><th>Buys between</th><th>Shares and money</th><th>Where it stands</th>",
            [.. rows.Select(pick => RowOf(pick, WaitingCounted) + Stock(pick) + $"<td>{DayOf(pick.Night)}</td><td>{Range(pick)}</td><td data-waiting-money>{Escaped(WaitingMoney(pick.Status) ?? "its account sized none")}</td><td>{WhereItStands(pick)}</td></tr>")],
            Pager("waiting", page, waiting.Length, to => (link with { Waiting = to }).Href(), WaitingCounted),
            "No order of this account is waiting.");

        return list[..^End.Length] + notBought + End;
    }

    // Why a closed trade sold, as its plan's walk ended it: under its stop, at its take-profit, on its trailing give-up price or
    // at its time limit; none where the walk named none. A sale fills at the next open, so its price alone cannot say why.
    public static string WhySold(JudgeHeld held) => held.EndedBy switch
    {
        Core.Loop.PlanPoints.Stopped => "closed under its stop",
        Core.Loop.PlanPoints.Reached => "reached its take-profit",
        Core.Loop.PlanPoints.Trailed => "sold on its trailing give-up price",
        Core.Loop.PlanPoints.Timed => "reached its time limit",
        _ => "sold",
    };

    static string ClosedTrades(JudgeVersionView version, JudgeTradesLink link, Func<string, DateOnly, DateOnly, bool>? untold = null)
    {
        JudgeCardView[] closed = [.. version.Picks.Where(pick => pick.Held is { Skipped: null, Ended: not null }).OrderByDescending(pick => pick.Held!.Ended).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(closed, link.Closed);

        string Row(JudgeCardView pick)
        {
            var held = pick.Held!;
            double? result = held.Sold is { } sold && held.Paid > 0m ? Core.Prices.Statistic.FromRatio((sold / held.Paid) - 1m) : null;

            return RowOf(pick, ClosedCounted) + Stock(pick)
                + BoughtCell(pick, held, untold)
                + MoneyCells(held)
                + $"<td>{DayOf(held.Ended)}{(held.Sold is { } at ? " at " + Dollars(at) : string.Empty)}</td>"
                + $"<td>{Escaped(WhySold(held))}</td>"
                + $"<td class=\"{(result < 0 ? "dn" : "up")}\">{(result is { } made ? Figures.Share(made) : string.Empty)}</td>"
                + $"<td class=\"{(held.Dollars < 0m ? "dn" : "up")}\" data-dollars>{(held.Dollars is { } dollars ? (dollars < 0m ? "-" : "+") + Dollars(Math.Abs(dollars)) : string.Empty)}</td>"
                + $"<td class=\"{(held.Result < 0 ? "dn" : "up")}\">{(held.Result is { } per ? Dollars(per) : string.Empty)}</td>"
                + "</tr>";
        }

        return List(
            "closed",
            ClosedCounted,
            closed.Length,
            "Closed",
            string.Create(CultureInfo.InvariantCulture, $"{closed.Length} closed trade{(closed.Length == 1 ? string.Empty : "s")}"),
            closed.Length == 0 ? "Nothing has closed yet. Each closed trade lists here with how it ended." : null,
            "<th>Stock</th><th>Bought</th>" + MoneyHead + "<th>Sold</th><th>Why it sold</th><th>Result</th><th>Made</th><th>Per $1 risked</th>",
            [.. rows.Select(Row)],
            Pager("closed", page, closed.Length, to => (link with { Closed = to }).Href(), ClosedCounted),
            "Nothing has closed yet.");
    }

    // Every night the account picked on, newest first, one row a night with its picks as chips and its counts; the night the
    // address names open with its pick cards, and the rest folded, one open at a time.
    static string PastNights(JudgeView view, TradesAccount account, JudgeTradesLink link, UniverseChoice chosen)
    {
        var version = account.Version;
        var nights = version.Picks.Where(pick => pick.Night is not null).GroupBy(pick => pick.Night!.Value).OrderByDescending(group => group.Key).ToArray();
        var asked = link.Night is { } named && Array.FindIndex(nights, group => group.Key == named) is >= 0 and var at ? (at / TradesPage) + 1 : link.Nights;
        var (page, rows) = PageOf(nights, asked);
        var opened = link.Night is { } chosenNight && rows.Any(group => group.Key == chosenNight) ? chosenNight : rows.Length > 0 && link.Night is null ? rows[0].Key : (DateOnly?)null;
        var (against, againstWords) = account.Across ? (null, string.Empty) : Opposite(view, account);
        var html = new StringBuilder("<section class=\"card\" data-list=\"nights\"><div class=\"card-h\"><div><div class=\"lbl\">Past nights</div><h2>Each night, the picker's picks beside the partner's</h2><p class=\"lede\">One row a night, the stocks both chose outlined. Open a night to see each pick's reasons and plan, as Tonight shows them.</p></div></div><div class=\"card-b\">");

        if (nights.Length == 0)
        {
            html.Append("<p class=\"empty\">This account has picked on no night yet.</p></div></section>");

            return html.ToString();
        }

        html.Append(Pager("nights", page, nights.Length, to => (link with { Nights = to, Night = null }).Href(), "picker-nights"));

        foreach (var night in rows)
        {
            var picks = night.OrderBy(pick => pick.Rank).ToArray();
            var bought = picks.Count(pick => pick.Held is { Skipped: null });
            var marked = account.Key != PartnerKey && view.MarkedOn.TryGetValue((account.Across ? null : view.Index, night.Key), out var count) ? string.Create(CultureInfo.InvariantCulture, $"rated {count} worth buying · ") : string.Empty;
            var key = night.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var scope = string.Create(CultureInfo.InvariantCulture, $"{account.Key}-{key}");

            // The other account's picks of the night beside these, a stock both chose outlined on each side.
            string[] beside = against is null ? [] : [.. against.Picks.Where(pick => pick.Night == night.Key).OrderBy(pick => pick.Rank).Select(pick => pick.Ticker)];
            var both = picks.Select(pick => pick.Ticker).Intersect(beside, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

            string Chip(string ticker) => both.Contains(ticker) ? $"<i class=\"both\">{Escaped(ticker)}</i>" : $"<i>{Escaped(ticker)}</i>";

            var side = against is null
                ? string.Empty
                : string.Create(CultureInfo.InvariantCulture, $"<span class=\"chips beside\" data-beside=\"{beside.Length}\"><em>{Escaped(againstWords)}</em>{(beside.Length == 0 ? "<span class=\"none\">none that night</span>" : string.Concat(beside.Select(Chip)))}</span>");
            var common = against is null ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{both.Count} in common · ");

            html.Append(CultureInfo.InvariantCulture, $"<details class=\"ap-night\" name=\"ap-night\" data-row data-row-of=\"picker-nights\" data-night=\"{key}\"{(night.Key == opened ? " open" : string.Empty)}>");
            html.Append(CultureInfo.InvariantCulture, $"<summary><span class=\"d\">{night.Key.ToString("ddd d MMM", CultureInfo.InvariantCulture)}</span><span class=\"chips\">{string.Concat(picks.Select(pick => Chip(pick.Ticker)))}</span>{side}<span class=\"r\">{common}{marked}picked {picks.Length} · {bought} bought</span></summary>");
            html.Append("<div class=\"judge-ideas\">");

            for (var place = 0; place < picks.Length; place++)
            {
                var pick = picks[place];
                var own = pick.Index is { } index ? Universes.ByCode(index) ?? chosen : chosen;

                html.Append(account.Key == PartnerKey
                    ? PartnerCard(pick, picks.Length)
                    : PickCard(pick, version.Score, account.Record ? null : version, string.Create(CultureInfo.InvariantCulture, $"judge-{scope}-{place + 1}"), own));
            }

            html.Append("</div></details>");
        }

        html.Append("</div></section>");

        return html.ToString();
    }

    // One of the trained partner's picks of a night: its place by the partner's score, which code worked and no model wrote,
    // its plan from the night's close, and what its account did with it.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    static string PartnerCard(JudgeCardView pick, int of)
    {
        var held = pick.Held switch
        {
            { Skipped: null, Ended: null } open => $"Bought on {DayOf(open.Bought)} at {Dollars(open.Paid)}, its stop {Dollars(open.Stop ?? pick.Stop)} and its take-profit {Dollars(open.Target ?? pick.Target)} from the price paid; still open.",
            { Skipped: null } sold => $"Bought on {DayOf(sold.Bought)} at {Dollars(sold.Paid)} and sold on {DayOf(sold.Ended)}{(sold.Sold is { } at ? " at " + Dollars(at) : string.Empty)}: {Escaped(WhySold(sold))}.",
            _ => WhereItStands(pick),
        };

        // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
        var money = pick.Held is { Shares: not null } bought ? AccountMoneyWords(bought)
            : pick.Held is null && WaitingMoney(pick.Status) is { } sized ? "In your account. " + sized
            : null;

        return string.Create(CultureInfo.InvariantCulture, $"<article class=\"partner-pick\" data-ticker=\"{Escaped(pick.Ticker)}\" data-rank=\"{pick.Rank}\"{StateMarks(DrawnState(pick), pick.Status)}>")
            + string.Create(CultureInfo.InvariantCulture, $"<p class=\"lbl\">Pick {pick.Rank} of {of} on the night of {DayOf(pick.Night)} · {Escaped(Core.Judge.PartnerPicks.AccountName)}</p>")
            + $"<p class=\"pp-name\"><b><a href=\"{Marks.MarkRenderer.ChartRoute}{Escaped(pick.Ticker)}\">{Escaped(pick.Ticker)}</a></b></p>"
            + $"<p>{Escaped(pick.Reason)} Code worked it; no model was asked.</p>"
            + $"<p class=\"pp-cond\">Buys within its range at the next open, held up to 2 weeks with its stop 2 typical daily moves under the price it pays and a take-profit on the whole at 2 times the risk: from the night's close of {Dollars(pick.LastClose)}, a stop of {Dollars(pick.Stop)} and a take-profit of {Dollars(pick.Target)}.</p>"
            + $"<p class=\"pp-note\">{held}</p>"
            + (money is null ? string.Empty : $"<p class=\"judge-money\" data-partner-money>{Escaped(money)}</p>")
            + "</article>";
    }

    // The lists on the trades tab drawing more rows than a page holds, each named with its count, read off the page as drawn:
    // the rows of each list section, and the past nights' rows.
    public static IReadOnlyList<(string List, int Rows)> UnpagedLists(string page) =>
    [
        .. Regex.Matches(page, "<section class=\"card\" data-list=\"(?<list>[a-z]+)\">(?<body>.*?)</section>", RegexOptions.Singleline)
            .Select(match => (List: match.Groups["list"].Value, Rows: Regex.Count(match.Groups["body"].Value, "<(?:tr|details)[^>]* data-row[ >]")))
            .Where(list => list.Rows > TradesPage),
    ];
}
