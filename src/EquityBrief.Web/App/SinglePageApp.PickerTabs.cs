using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Judge;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// From 24.49 where the trades tab is: the account chosen, the page of each list, and the past night opened, each a key of
// the tab's own address, the index kept as every page keeps it, and whether the past nights' own page is the one asked for.
public sealed record JudgeTradesLink(string Universe, string? Account = null, int Open = 1, int Waiting = 1, int Closed = 1, int Nights = 1, DateOnly? Night = null, bool ByNight = false)
{
    public const string AccountKey = "account";

    public const string OpenKey = "open";

    public const string WaitingKey = "waiting";

    public const string ClosedKey = "closed";

    public const string NightsKey = "nights";

    public const string NightKey = "night";

    // The trade the address names by its key, whose account and whose page of its list are drawn.
    public string? Trade { get; init; }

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

        return (ByNight ? SinglePageApp.PickerNightsRoute : SinglePageApp.PickerTradesRoute) + "?" + string.Join("&amp;", parts);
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

    public const string PickerNightsRoute = "#/picker/nights";

    public const string PickerNightsEntry = "Night by night";

    public const string OldPickerTabRoute = "#/tonight/ai";

    public const string OldPickerTradesRoute = "#/paper/ai";

    public const string PickerMenu = "AI stock picker";

    public const string PickerPicksEntry = "Latest picks";

    public const string PickerTradesEntry = "Its trades";

    public const string PickerLearnsEntry = "What it learns";

    // The rows a list of the trades tab draws a page.
    public const int TradesPage = 10;

    public const string SeeItsTrades = "See its trades and every past night";

    static string IndexQuery(UniverseChoice reading) => "?" + Universes.Query + "=" + reading.Word;

    // Tonight's one line beneath its tiles: how many the picker picked on the index tonight, and the way to them; where its
    // newest run is of an earlier night, that it has not picked tonight's yet.
    // see: The AI stock picker's tonight line is drawn only once it has picked the page's night, and says it has not picked yet before
    public static string PickerTonightLine(int? picked, UniverseChoice reading) =>
        picked is not { } count
            ? $"<p class=\"picker-line\" data-picker-line=\"waiting\">{PickerNotYet} <a href=\"{PickerTabRoute}{IndexQuery(reading)}\">See its picks</a></p>"
            : string.Create(CultureInfo.InvariantCulture, $"<p class=\"picker-line\" data-picker-line=\"tonight\" data-picked=\"{count}\">The AI stock picker picked {(count == 0 ? "none" : count.ToString(CultureInfo.InvariantCulture))} tonight. <a href=\"{PickerTabRoute}{IndexQuery(reading)}\">See its picks</a></p>");

    // An earlier night's one line: how many the picker picked on the index that night, and the way to them; none where it did not
    // pick that night.
    // see: An earlier night's Plans says how many the AI stock picker picked that night and never that it has yet to pick
    public static string PickerNightLine(int? picked, DateOnly night, UniverseChoice reading) =>
        picked is not { } count
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $"<p class=\"picker-line\" data-picker-line=\"night\" data-picked=\"{count}\">The AI stock picker picked {(count == 0 ? "none" : count.ToString(CultureInfo.InvariantCulture))} on the night of {night:d MMM}. <a href=\"{JudgeNightRoute}{night:yyyy-MM-dd}{IndexQuery(reading)}\">See its picks</a></p>");

    public const string PickerNotYet = "The AI stock picker has not picked tonight's stocks yet: it starts once the store's copy ends.";

    // Tonight's line in its place the morning the picker failed for the newest night: that the night has no picks, with the way
    // to the failure's row on the Run page.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    public static string PickerNotRunLine(string row, UniverseChoice reading) =>
        $"<p class=\"picker-line\" data-picker-line=\"not-run\">The AI stock picker has no picks for this night, since its run did not finish. <a href=\"{Escaped(row)}\">See why on Run</a> <a href=\"{PickerTabRoute}{IndexQuery(reading)}\">See its picks</a></p>";

    // The one line Plans and the picker's pages draw once the newest night's picks are stored: the open they are for.
    public static string PickerOpenLine(DateOnly night, DateOnly open) =>
        string.Create(CultureInfo.InvariantCulture, $"<p class=\"picker-line\" data-picker-open=\"{open:yyyy-MM-dd}\">{Escaped(PickerMorning.ForTheOpen(night, open))}</p>");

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

    public const string AgainstThePartnerTile = "AI against statistics only";

    // The accounts the tab offers, the record first: the record's version, each earlier version, the record's fixed 5 and the
    // earlier version that picked across the three indices.
    public static IReadOnlyList<TradesAccount> TradesAccounts(JudgeView view)
    {
        var accounts = new List<TradesAccount>();

        if (view.Record is { } record)
        {
            accounts.Add(new TradesAccount(RecordKey, RunningName(view), record, true, false));
        }

        accounts.AddRange(view.Earlier.Select(earlier => new TradesAccount(string.Create(CultureInfo.InvariantCulture, $"version-{earlier.Number}"), ReplacedName(view, earlier.Number), earlier, false, false)));

        if (view.FixedFive is { } five)
        {
            accounts.Add(new TradesAccount(FixedFiveKey, Core.Judge.PickerNames.FixedFive(five.Number), five, false, false));
        }

        if (view.Partner is { } partner)
        {
            accounts.Add(new TradesAccount(PartnerKey, Core.Judge.PickerNames.Partner, partner, false, false));
        }

        if (view.Across is { } across)
        {
            accounts.Add(new TradesAccount("across", AcrossName, across, false, true));
        }

        return accounts;
    }

    // The accounts of the index's versions on paper only, offered beside the others where an address opens one.
    static IEnumerable<TradesAccount> OnPaperAccounts(JudgeView view, string indexName) =>
        view.OnPaper.Where(paper => paper.Account is not null).Select(paper => new TradesAccount(
            string.Create(CultureInfo.InvariantCulture, $"paper-{paper.Made}"), PaperVersionName(paper.Made, indexName), paper.Account!, false, false));

    static bool Holds(TradesAccount account, string? trade) => account.Version.Picks.Any(pick => IsTrade(pick.Status, trade));

    // The family the verdict sums walk an account under: the record's version's, the trained partner's and the fixed 5's by
    // their own keys, an earlier version's by its prompt; none for one they do not walk.
    public static string? SumsFamily(TradesAccount account) =>
        account.Across ? null
        : account.Record ? Core.Paper.PickerWalked.Running
        : account.Key == PartnerKey ? Core.Paper.PickerWalked.PartnerKey
        : account.Key == FixedFiveKey ? Core.Paper.PickerWalked.FixedFive
        : account.Version.Prompt is { } prompt ? Core.Paper.PickerWalked.EarlierKey(prompt)
        : null;

    public const string FixedFiveKey = "fixed-five";

    public string JudgeTradesRegion(JudgeView view, JudgeTradesLink link, string selector = "", Marks.VerdictSumsView? sums = null)
    {
        var chosen = Universes.ByCode(view.Index) ?? Universes.Large;
        // An address naming a trade opens the account that holds it, a version on paper only among them.
        // see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
        IReadOnlyList<TradesAccount> accounts = [.. TradesAccounts(view), .. OnPaperAccounts(view, chosen.Name).Where(one => one.Key == link.Account || Holds(one, link.Trade)).Take(1)];
        // An address naming a night and no account opens the first account whose list holds that night.
        // see: A link to a night opens that night, and one of the picker's opens on the account whose list holds it
        var account = accounts.FirstOrDefault(one => one.Key == link.Account)
            ?? accounts.FirstOrDefault(one => Holds(one, link.Trade))
            ?? (link is { ByNight: true, Night: { } asked } ? accounts.FirstOrDefault(one => one.Version.Picks.Any(pick => pick.Night == asked)) : null)
            ?? accounts.FirstOrDefault();
        var html = new StringBuilder();

        link = link with { Account = link.Trade is null ? link.Account : account?.Key };

        var titled = PickerMenu + " · " + (link.ByNight ? PickerNightsEntry : PickerTradesEntry) + ": ";

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"judge-trades\" data-index=\"{Escaped(view.Index)}\" data-account=\"{Escaped(account?.Key ?? "none")}\"{(link.ByNight ? " data-page=\"nights\"" : string.Empty)}>");
        html.Append(Cards.Masthead(titled + chosen.Titled, $"<span class=\"m-screen\">{Escaped(titled + chosen.Titled)}</span>", view.Shown is { } night ? "Computed for " + night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "Not run yet"));
        html.Append(selector);
        html.Append("<div class=\"ap-title\"><div><div class=\"lbl\">AI stock picker</div>");
        html.Append(CultureInfo.InvariantCulture, $"<h1>{(link.ByNight ? PickerNightsEntry : PickerTradesEntry)}, {Escaped(chosen.Name)}</h1>");
        html.Append(link.ByNight
            ? $"<p class=\"lede\">Each night the account picked, newest first and ten nights a page: the stocks it picked, those of Statistics only, no AI beside them, and why it picked each. Its trades and what they made are on <a href=\"{(link with { ByNight = false, Night = null, Nights = 1 }).Href()}\">its trades page</a>.</p></div>"
            : $"<p class=\"lede\">Every trade your local model's picks made in their own paper account: what is open, what is waiting and what has closed. Statistics only, no AI trades beside it with the same money, sizing and costs, its own top 5 a night by its score: if the picker cannot beat it, the AI adds nothing over plain statistics. It stays as the yardstick: {PartnerYardstick}. Nothing here is one of the rules' trades.</p></div>");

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

        if (link.ByNight)
        {
            html.Append(PastNights(view, account, link, chosen));
            html.Append("</section>");

            return html.ToString();
        }

        html.Append(PickerStatement(view, accounts, account, link));
        html.Append(MarkRenderer.PickerSumsCard(sums, SumsFamily(account), account.Words, account.Version.First));
        html.Append(VersusLine(view, account));
        html.Append(CorrectedLine(view, account));
        html.Append(TradesChart(view, account));
        html.Append(OpenTrades(version, link, chosen, view.Untold));
        html.Append(WaitingTrades(version, link));
        html.Append(ClosedTrades(version, link, view.Untold));
        html.Append(NightsLink(account, link));
        html.Append(BeforeTheCorrection(version));
        html.Append("</section>");

        return html.ToString();
    }

    // The picker's accounts as one statement, as the rules' are on Accounts: a row an account, each adding up, its return beside
    // random picks' over its own days, each row opening that account's trades beneath.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    static string PickerStatement(JudgeView view, IReadOnlyList<TradesAccount> accounts, TradesAccount chosen, JudgeTradesLink link)
    {
        TradesAccount[] rows = [.. accounts.Where(one => one.Version.Statement is not null)];

        if (rows.Length == 0)
        {
            return string.Empty;
        }

        var html = new StringBuilder("<section class=\"card\" data-region=\"picker-statement\"><div class=\"card-h\"><div><div class=\"lbl\">Its accounts</div><h2>Every account, as a statement</h2></div></div><div class=\"card-b\">");

        html.Append("<div class=\"tbl-wrap\"><table class=\"list-table statement\"" + Marks.RepeatedRows.Records(Marks.RepeatedRows.Statement) + " data-statement-summary><thead><tr><th>Account</th><th class=\"r\">Started with</th><th class=\"r\">Closed result</th><th class=\"r\">Open result</th><th class=\"r\">Account now</th><th class=\"r\">Cash</th><th class=\"r\">In open trades</th><th class=\"r\">Return</th><th class=\"r\">Random picks, same days</th></tr></thead><tbody>");

        foreach (var one in rows)
        {
            var statement = one.Version.Statement!;
            var random = view.Lines.Count > 2 ? SameDays(view.Lines[2].Values, one.Version) : [];
            var against = random.Count > 1 && random[0].Value > 0m ? MarkRenderer.PaperPercent(ReturnFrom(random[^1].Value, random[0].Value)) : null;
            var named = one.Words;
            var note = string.Create(CultureInfo.InvariantCulture, $"<span data-record-count>{statement.OpenCount} open, {statement.ClosedCount} closed</span>");
            var first = $"<td><a class=\"st-rule\" href=\"{(link with { Account = one.Key, Open = 1, Waiting = 1, Closed = 1, Nights = 1, Night = null }).Href()}\"{(one == chosen ? " aria-current=\"true\"" : string.Empty)}>{Escaped(named)}</a><span class=\"row-note\">{note}</span>";

            html.Append(MarkRenderer.StatementTr(named, statement, first, against, null, $" data-account=\"{Escaped(one.Key)}\""));
        }

        html.Append("</tbody></table></div>");
        html.Append("<p class=\"statement-check\">Checks itself: every row's started with, plus its closed result, plus its open result, is its account now, and its cash plus its open trades is its account now. A row that does not add up is marked red and the night's check of every page fails. Each account's open and closed trades are listed beneath when its row is chosen.</p></div></section>");

        return html.ToString();
    }

    // A trade of the account's statement, found by its stock and the session it bought on.
    static Core.Paper.StatementTrade? StatedOf(JudgeVersionView version, JudgeCardView pick) =>
        version.Statement?.Trades.FirstOrDefault(trade => trade.Trade.Ticker == pick.Ticker && pick.Held is { } held && trade.Trade.Bought == held.Bought);

    // Each picker account's trade its statement holds, a version on paper only's among them, by the order it stands for, as the
    // picker's trades draw it, so every other page draws the same money for it; none for an order no account's statement holds.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public static Func<Core.Paper.OrderStatus, Core.Paper.StatementTrade?> PickerStatedTrades(JudgeView view)
    {
        var byKey = new Dictionary<string, Core.Paper.StatementTrade>(StringComparer.Ordinal);

        foreach (var account in TradesAccounts(view).Concat(OnPaperAccounts(view, (Universes.ByCode(view.Index) ?? Universes.Large).Name)))
        {
            foreach (var pick in account.Version.Picks)
            {
                if (pick.Status is { } status && StatedOf(account.Version, pick) is { } stated)
                {
                    byKey.TryAdd(Core.Paper.OrderStatuses.Key(status.Who, status.Ticker, status.Listed), stated);
                }
            }
        }

        return state => byKey.GetValueOrDefault(Core.Paper.OrderStatuses.Key(state.Who, state.Ticker, state.Listed));
    }

    // The facts the picker named as deciding a pick, each with its value in the class its sign gives, in full; its reason where
    // it named none.
    static string NamedCell(JudgeCardView pick)
    {
        static string Value(string value) =>
            value.Length > 1 && value[0] is '+' or '-' && char.IsDigit(value[1])
                ? $"<span class=\"{(value[0] == '+' ? "gain" : "loss")}\">{Escaped(value)}</span>"
                : Escaped(value);

        return "<td class=\"ap-named\">" + (pick.Named is { Count: > 0 } named
            ? string.Join("; ", named.Select(fact => Escaped(JudgeFactView.LabelOf(fact.Key, fact.Words)) + " " + Value(fact.Value)))
            : pick.ReasonByCode ? Escaped(pick.Reason)
            : ReaderText.AsWritten(Escaped(pick.Reason))) + "</td>";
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

    // Beneath the statement, which states each account's figures once: the picker against the partner on the
    // scoreboard's firm count of closed picks, and the account chosen's picks each measured on their own.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
    static string VersusLine(JudgeView view, TradesAccount account)
    {
        var version = account.Version;
        var (picker, partner) = account.Key == PartnerKey ? (view.Record, version) : (version, view.Partner);
        var verdict = picker is { } own && partner is { } theirs ? Core.Judge.PartnerPicks.AgainstThePartner(own.Score, theirs.Score) : Core.Judge.JudgeScore.NotToldApart;
        var onItsOwn = version.Score.PerDollar is { } perDollar
            ? string.Create(CultureInfo.InvariantCulture, $"{Core.SignedFigure.Of(perDollar, Core.SignedFigure.Cents)} per $1 risked over {version.Score.Closed} closed")
            : "none closed yet";

        return string.Create(CultureInfo.InvariantCulture, $"<p class=\"statement-check\" data-versus data-verdict=\"{Escaped(verdict)}\" data-record-count>{AgainstThePartnerTile}, each pick measured on its own: <b>{Escaped(verdict)}</b>, {picker?.Score.Closed ?? 0} and {partner?.Score.Closed ?? 0} of {Core.Judge.JudgeScore.Firm} closed picks each. {Escaped(account.Words)}, its picks on their own: {Escaped(onItsOwn)}.</p>");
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

        // An account that began after this one starts the chart, and then a line's figure is not the account's own since its first night.
        // see: Every line of the AI stock picker's charts starts on the first day all of its accounts were running
        var from = ChartFrom(lines);
        var since = version.Values.Count == 0 || version.Values[0].Session >= from
            ? "from the account's first night"
            : string.Create(CultureInfo.InvariantCulture, $"from {from:d MMM}, the first night all of these accounts were running, so a figure here can differ from the account's own since its first night");

        return "<section class=\"card\" data-region=\"trades-chart\"><div class=\"card-h\"><div><div class=\"lbl\">Its account over time</div><h2>The picker against statistics only, the rules, random picks and the index</h2></div></div><div class=\"card-b\">"
            + JudgeChart(lines, [], "The account against statistics only, the rules, random picks and the index", AccountLineWaits)
            + $"<p class=\"pp-note\" data-chart-from=\"{from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\">Each line is the same money with the same sizing and costs, {since}. Nights replayed from before the picker started are not drawn here.</p></div></section>";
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
            + $"<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"{Marks.RepeatedRows.Records(Marks.RepeatedRows.BeforeTheCap)}><thead><tr><th>Stock</th><th>Bought</th><th>Shares</th><th>Cost</th><th>Sold</th></tr></thead><tbody>{rows}</tbody></table></div></details>";
    }

    // A trade's shares, what they cost and the money at risk at its stop, as its account bought them.
    // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
    static string MoneyHead { get; } = "<th>Shares</th>" + MarkRenderer.CostHead() + "<th>At risk if sold at its stop</th>";

    // Its cost at the price it paid, as its card states it, with what the buy cost to trade beneath where the statement holds it.
    static string MoneyCells(JudgeHeld held, Core.Paper.StatementTrade? stated = null) =>
        string.Create(CultureInfo.InvariantCulture, $"<td data-shares{FactMark(SharesFact)}>{(held.Shares is { } shares ? shares.ToString("#,0", CultureInfo.InvariantCulture) + (held.Left is { } left && left < shares ? string.Create(CultureInfo.InvariantCulture, $"<span class=\"row-note\" data-part-sold>{shares - left:#,0} sold, {left:#,0} left</span>") : string.Empty) : "none")}</td>")
        + (stated is not null ? MarkRenderer.CostCell(stated) : $"<td{FactMark(CostFact)}>{(held.Cost is { } cost ? Dollars(cost) : "none")}</td>")
        + $"<td>{(held.Risk is { } risk ? Dollars(risk) : "none")}</td>";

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
        $"<td><b><a href=\"{Marks.MarkRenderer.ChartRoute}{Escaped(pick.Ticker)}\">{Escaped(pick.Ticker)}</a></b>{Marks.CompanyName.Drawn(pick.Company, tag: "small")}</td>";

    static string DayOf(DateOnly? day) => day?.ToString("d MMM", CultureInfo.InvariantCulture) ?? string.Empty;

    static string List(string list, string of, int count, string label, string heading, string? lede, string head, IReadOnlyList<string> rows, string pager, string empty, string foot = "") =>
        $"<section class=\"card\" data-list=\"{list}\"><div class=\"card-h\"><div><div class=\"lbl\">{Escaped(label)}</div><h2{ShownMarks(of, count, rows.Count)}>{Escaped(heading)}</h2>{(lede is null ? string.Empty : $"<p class=\"lede\">{Escaped(lede)}</p>")}</div></div><div class=\"card-b\">"
        + (rows.Count > 0
            ? $"{pager}<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"{Marks.RepeatedRows.Records(Marks.RepeatedRows.PickerTrades)}><thead><tr>{head}</tr></thead><tbody>{string.Concat(rows)}{foot}</tbody></table></div>"
            : $"<p class=\"empty\" data-none-of=\"{of}\">{Escaped(empty)}</p>")
        + "</div></section>";

    // The statement's money of a trade on its row: what it is worth now or sold for, and its profit or loss in dollars and per
    // cent of its cost with trading costs, none where the statement holds no trade of it.
    static string StatedCells(Core.Paper.StatementTrade? trade, string worth, Core.Paper.OrderStatus? status) =>
        trade is null
            ? "<td class=\"r\">-</td><td class=\"r\">-</td>"
            : MarkRenderer.StatementMoney(trade.Worth, worth)
                + string.Create(CultureInfo.InvariantCulture, $"<td class=\"r num\" data-result=\"{trade.Result:0.00}\">{MarkRenderer.SignedMoney(trade.Result)}{MarkRenderer.OfCost(trade, MarkRenderer.OfCostKey(status))}</td>");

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
        var (page, rows) = PageOf(open, PageHolding(open, pick => pick.Status, link.Trade, TradesPage) ?? link.Open);

        string Row(JudgeCardView pick)
        {
            var held = pick.Held!;
            var whole = string.Equals(pick.Shape, JudgeMenu.Whole, StringComparison.Ordinal);
            var target = held.Target ?? pick.Target;
            var limit = JudgeMenu.HoldOf(pick.Hold)?.Sessions;
            var stated = StatedOf(version, pick);

            return RowOf(pick, OpenCounted) + Stock(pick)
                + $"<td>{DayOf(pick.Night)}</td>"
                + BoughtCell(pick, held, untold)
                + MoneyCells(held, stated)
                // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
                + $"<td class=\"dn\" data-stands-at{FactMark(StopFact)}>{Dollars(held.StandsAt ?? held.Stop ?? pick.Stop)}{(whole ? string.Empty : "<span class=\"row-note\">trails its highest close</span>")}</td>"
                + $"<td class=\"up\"{(!whole && held.HalfSoldOn is not null ? string.Empty : FactMark(TakeProfitFact))}>{(whole ? Dollars(target) : held is { HalfSoldOn: { } sold, HalfSale: { } at } ? $"half sold on {DayOf(sold)} at {Dollars(at)}" : "half at " + Dollars(target))}</td>"
                + $"<td>{(held.Now is { } close ? Dollars(close) : "none yet")}</td>"
                + StatedCells(stated, "value", pick.Status)
                + string.Create(CultureInfo.InvariantCulture, $"<td>{held.Days ?? 0} of {(limit is { } sessions ? sessions.ToString(CultureInfo.InvariantCulture) : "its")} days</td>")
                + NamedCell(pick)
                + $"<td><a class=\"why\" href=\"{(link with { Night = pick.Night, ByNight = true }).Href()}\">{Escaped(WhyTab)}</a></td>"
                + "</tr>";
        }

        // Every open trade of the account's statement together, its open result and what its open trades are worth.
        var foot = version.Statement is { } statement
            ? string.Create(CultureInfo.InvariantCulture, $"<tr class=\"st-sub st-total\" data-total><td colspan=\"4\">Every open trade, {statement.OpenCount}</td>")
                + MarkRenderer.CostCell([.. statement.Trades.Where(trade => trade.Open)])
                + "<td colspan=\"4\"></td>" + MarkRenderer.StatementMoney(statement.InOpen, "in-open") + MarkRenderer.StatementResult(statement.OpenResult, "open-result") + "<td colspan=\"3\"></td></tr>"
            : string.Empty;

        return List(
            "open",
            OpenCounted,
            open.Length,
            "Open now",
            string.Create(CultureInfo.InvariantCulture, $"{open.Length} open trade{(open.Length == 1 ? string.Empty : "s")}"),
            null,
            "<th>Stock</th><th>Picked</th><th>Bought</th>" + MoneyHead + "<th>Stop</th><th>Take-profit</th><th>Last close</th><th class=\"r\">Value now</th><th class=\"r\">Profit or loss</th><th>Held</th><th>The facts it named</th><th></th>",
            [.. rows.Select(Row)],
            Pager("open", page, open.Length, to => (link with { Open = to }).Href(), OpenCounted),
            "No trade of this account is open now.",
            foot);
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
    public static string WaitingTrades(JudgeVersionView version, JudgeTradesLink link)
    {
        JudgeCardView[] waiting = [.. version.Picks.Where(pick => pick.Held is null).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];
        JudgeCardView[] unbought = [.. version.Picks.Where(pick => pick.Held is { Skipped: not null }).OrderByDescending(pick => pick.Night).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(waiting, PageHolding(waiting, pick => pick.Status, link.Trade, TradesPage) ?? link.Waiting);

        string Range(JudgeCardView pick) => pick.Range is { } range
            ? range.Floor is { } low
                ? $"{Dollars(Core.Prices.Statistic.ToPrice(low))} and {Dollars(Core.Prices.Statistic.ToPrice(range.Ceiling))}"
                : $"up to {Dollars(Core.Prices.Statistic.ToPrice(range.Ceiling))}"
            : "at the open";

        var notBought = unbought.Length == 0
            ? string.Empty
            : $"<details class=\"ap-notbought\" data-not-bought=\"{unbought.Length.ToString(CultureInfo.InvariantCulture)}\"><summary{ShownMarks(UnboughtCounted, unbought.Length, unbought.Length)}>{Escaped(NotBoughtHeading)} ({unbought.Length.ToString(CultureInfo.InvariantCulture)})</summary>"
                + "<div class=\"tbl-wrap\"><table class=\"list-table ap-tbl\"><thead><tr><th>Stock</th><th>Picked</th><th>Buys between</th><th>Why it was not bought</th></tr></thead>"
                + Marks.RepeatedRows.Grouped(
                    unbought.GroupBy(WhereItStands, StringComparer.Ordinal).SelectMany(why => why).Select(pick => (WhereItStands(pick), RowOf(pick, UnboughtCounted) + Stock(pick) + $"<td>{DayOf(pick.Night)}</td><td>{Range(pick)}</td><td>{WhereItStands(pick)}</td></tr>")),
                    4,
                    (why, count) => $"{why} <span class=\"group-count\">{count.ToString(CultureInfo.InvariantCulture)} picks</span>")
                + "</table></div></details>";

        const string End = "</div></section>";

        var list = List(
            "waiting",
            WaitingCounted,
            waiting.Length,
            "Waiting",
            string.Create(CultureInfo.InvariantCulture, $"{waiting.Length} waiting within their {Core.Loop.BuyRanges.OrderSessions} days"),
            null,
            "<th>Stock</th><th>Picked</th><th>Buys between</th><th>Shares and money</th><th>Where it stands</th>",
            [.. rows.Select(pick => RowOf(pick, WaitingCounted) + Stock(pick) + $"<td>{DayOf(pick.Night)}</td><td>{Range(pick)}</td><td data-waiting-money{FactMark(MoneyFact)}>{Escaped(WaitingMoney(pick.Status) ?? "its account sized none")}</td><td>{WhereItStands(pick)}</td></tr>")],
            FreeCash(version, waiting) + Pager("waiting", page, waiting.Length, to => (link with { Waiting = to }).Href(), WaitingCounted),
            "No order of this account is waiting.");

        return list[..^End.Length] + notBought + End;
    }

    // The account's free cash beside what every order it has waiting would cost, as a strategy's own page says it; nothing where a
    // pick's order is not read.
    static string FreeCash(JudgeVersionView version, IReadOnlyList<JudgeCardView> waiting)
    {
        Core.Paper.OrderStatus[] orders = [.. waiting.Select(pick => pick.Status).OfType<Core.Paper.OrderStatus>()];

        if (version.Walk is not { } walk || orders.Length == 0 || orders.Length < waiting.Count)
        {
            return string.Empty;
        }

        var said = MarkRenderer.WaitingCashSaid(
            Core.Paper.WaitingCash.Of(RecordKey, orders.Max(order => order.Listed), walk.Cash, orders),
            words => CountSame(WaitingCounted, orders.Length, words),
            (_, drawn) => drawn);

        return $"<div class=\"wait-cash\"><p>This account {said}</p><p>{MarkRenderer.NoCashLeft}</p></div>";
    }

    // Why a closed trade sold, as its plan's walk ended it: under its stop, at its take-profit, on its trailing stop or
    // at its time limit; none where the walk named none. A sale fills at the next open, so its price alone cannot say why. A
    // trade that sold half at its take-profit names that half, its session and its price, before the rest.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public static string WhySold(JudgeHeld held)
    {
        // see: A sale on a close says when it sold and names the stop it closed under
        var why = held.EndedBy switch
        {
            Core.Loop.PlanPoints.Stopped when held.GaveUpAt is null => "sold " + Core.Paper.HowItSells.SoldUnder(false, "its stop", held.HalfSoldOn is not null && held.Stop is { } first ? Math.Max(first, held.Paid) : held.Stop),
            Core.Loop.PlanPoints.Reached => "reached its take-profit",
            Core.Loop.PlanPoints.Trailed or Core.Loop.PlanPoints.Stopped => "sold " + Core.Paper.HowItSells.SoldUnder(false, "its trailing stop", held.GaveUpAt),
            Core.Loop.PlanPoints.Timed => "reached its time limit",
            _ => "sold",
        };

        return held.HalfSoldOn is { } on && held.HalfSale is { } half
            ? $"sold half at its take-profit for {Dollars(half)} on {DayOf(on)}, and the rest {why}" + (held.RestSale is { } rest ? $" for {Dollars(rest)}" : string.Empty)
            : why;
    }

    static string ClosedTrades(JudgeVersionView version, JudgeTradesLink link, Func<string, DateOnly, DateOnly, bool>? untold = null)
    {
        JudgeCardView[] closed = [.. version.Picks.Where(pick => pick.Held is { Skipped: null, Ended: not null }).OrderByDescending(pick => pick.Held!.Ended).ThenBy(pick => pick.Rank)];
        var (page, rows) = PageOf(closed, PageHolding(closed, pick => pick.Status, link.Trade, TradesPage) ?? link.Closed);

        string Row(JudgeCardView pick)
        {
            var held = pick.Held!;
            var stated = StatedOf(version, pick);

            return RowOf(pick, ClosedCounted) + Stock(pick)
                + BoughtCell(pick, held, untold)
                + MoneyCells(held, stated)
                + $"<td>{DayOf(held.Ended)}{(held.Sold is { } at ? " at " + Dollars(at) : string.Empty)}</td>"
                + WhyCell(pick.Status, WhySold(held))
                + (stated is not null
                    ? StatedCells(stated, "proceeds", pick.Status)
                    : $"<td class=\"r\">-</td><td class=\"{(held.Dollars < 0m ? "dn" : "up")}\" data-dollars>{(held.Dollars is { } dollars ? Core.SignedFigure.Of(dollars, Core.SignedFigure.Money) : string.Empty)}</td>")
                + $"<td class=\"{(held.Result < 0 ? "dn" : "up")}\">{(held.Result is { } per ? SignedDollars(per) : string.Empty)}</td>"
                + NamedCell(pick)
                + "</tr>";
        }

        // Every closed trade of the account's statement together, which is its closed result.
        var foot = version.Statement is { } statement
            ? string.Create(CultureInfo.InvariantCulture, $"<tr class=\"st-sub st-total\" data-total><td colspan=\"3\">Every closed trade, {statement.ClosedCount}</td>")
                + MarkRenderer.CostCell([.. statement.Trades.Where(trade => !trade.Open)])
                + "<td colspan=\"3\"></td>" + MarkRenderer.StatementMoney(statement.Trades.Where(trade => !trade.Open).Sum(trade => trade.Worth), "proceeds") + MarkRenderer.StatementResult(statement.Closed, "closed-result") + "<td colspan=\"2\"></td></tr>"
            : string.Empty;

        return List(
            "closed",
            ClosedCounted,
            closed.Length,
            "Closed",
            string.Create(CultureInfo.InvariantCulture, $"{closed.Length} closed trade{(closed.Length == 1 ? string.Empty : "s")}"),
            closed.Length == 0 ? "Nothing has closed yet. Each closed trade lists here with how it ended." : null,
            "<th>Stock</th><th>Bought</th>" + MoneyHead + "<th>Sold</th><th>Why it sold</th><th class=\"r\">Proceeds</th><th class=\"r\">Profit or loss</th><th>Per $1 risked</th><th>The facts it named</th>",
            [.. rows.Select(Row)],
            Pager("closed", page, closed.Length, to => (link with { Closed = to }).Href(), ClosedCounted),
            "Nothing has closed yet.",
            foot);
    }

    // The trades page's way to the account's nights, which are a page of their own.
    static string NightsLink(TradesAccount account, JudgeTradesLink link) =>
        $"<p class=\"judge-trades-link\" data-nights-link=\"{Escaped(account.Key)}\"><a href=\"{(link with { Account = account.Key, ByNight = true, Nights = 1, Night = null }).Href()}\">{PickerNightsEntry}: each night's picks beside those of Statistics only, no AI, ten nights a page</a></p>";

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
        var html = new StringBuilder("<section class=\"card\" data-list=\"nights\"><div class=\"card-h\"><div><div class=\"lbl\">Past nights</div><h2>Each night, the picker's picks beside those of Statistics only, no AI</h2><p class=\"lede\">One row a night, the stocks both chose outlined. Open a night to see each pick's reasons and plan, as Latest picks shows them.</p></div></div><div class=\"card-b\">");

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
            html.Append($"<div class=\"judge-ideas\"{(night.Key == opened ? string.Empty : OpenedParts.On("night-" + key))}>");

            for (var place = 0; place < picks.Length; place++)
            {
                var pick = picks[place];
                var own = pick.Index is { } index ? Universes.ByCode(index) ?? chosen : chosen;

                html.Append(account.Key == PartnerKey
                    ? PartnerCard(pick, picks.Length, version)
                    : PickCard(pick, version.Score, account.Record ? null : version, string.Create(CultureInfo.InvariantCulture, $"judge-{scope}-{place + 1}"), own, version));
            }

            html.Append("</div></details>");
        }

        html.Append("</div></section>");

        return html.ToString();
    }

    // One of the trained partner's picks of a night: its place by the partner's score, which code worked and no model wrote,
    // its plan from the night's close, and what its account did with it.
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    static string PartnerCard(JudgeCardView pick, int of, JudgeVersionView? statedIn = null)
    {
        var held = pick.Held switch
        {
            { Skipped: null, Ended: null } open => $"Bought on {DayOf(open.Bought)} at {Dollars(open.Paid)}, its stop {Dollars(open.StandsAt ?? open.Stop ?? pick.Stop)} and its take-profit {Dollars(open.Target ?? pick.Target)} from the price paid; still open.",
            { Skipped: null } sold => $"Bought on {DayOf(sold.Bought)} at {Dollars(sold.Paid)} and sold on {DayOf(sold.Ended)}{(sold.Sold is { } at ? " at " + Dollars(at) : string.Empty)}: {Escaped(WhySold(sold))}.",
            _ => WhereItStands(pick),
        };

        // see: Every order and trade states its shares and money, and each account's header states its cash and what it holds
        var money = pick.Held is { Shares: not null } bought ? AccountMoney(bought, statedIn is null ? null : StatedOf(statedIn, pick), pick.Status)
            : pick.Held is null && WaitingMoney(pick.Status) is { } sized ? Escaped(OnItsAccount + ". " + sized)
            : null;

        return string.Create(CultureInfo.InvariantCulture, $"<article class=\"partner-pick\" data-ticker=\"{Escaped(pick.Ticker)}\" data-rank=\"{pick.Rank}\"{StateMarks(DrawnState(pick), pick.Status)}>")
            + string.Create(CultureInfo.InvariantCulture, $"<p class=\"lbl\">Pick {pick.Rank} of {of} on the night of {DayOf(pick.Night)} · {Escaped(Core.Judge.PartnerPicks.AccountName)}</p>")
            + $"<p class=\"pp-name\"><b><a href=\"{Marks.MarkRenderer.ChartRoute}{Escaped(pick.Ticker)}\">{Escaped(pick.Ticker)}</a></b></p>"
            + $"<p>{Escaped(pick.Reason)} Code worked it; no model was asked.</p>"
            + $"<p class=\"pp-cond\">Buys within its range at the next open, held up to 2 weeks with its stop 2 typical daily moves under the price it pays and a take-profit on the whole at 2 times the risk: from the night's close of {Dollars(pick.LastClose)}, a stop of {Dollars(pick.Stop)} and a take-profit of {Dollars(pick.Target)}.</p>"
            + $"<p class=\"pp-note\">{held}</p>"
            + (money is null ? string.Empty : $"<p class=\"judge-money\" data-partner-money{FactMark(MoneyFact)}>{money}</p>")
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
