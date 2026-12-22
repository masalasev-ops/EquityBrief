using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Prices;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A monthly setup's holdings as what the system bought draws them: how its rule sells a holding, in words with its next
// reshuffle where one falls, and each open holding's state tonight by its own rule.
// see: A holding with no price stop draws how its rule sells it and whether it still qualifies tonight by its own rule
public sealed record PaperBookLine(string Sells, IReadOnlyDictionary<string, string> Tonight)
{
    // The day it next reshuffles on; none for a setup selling on no day of its own.
    public DateOnly? Next { get; init; }
}

// An index's paper accounts as a page reads them: each before its walk, each drawn, the closes they were marked by, the
// sessions they were walked over, each stock's company and readings on the night, the index's fund's closes, and each
// open holding's standing tonight.
public sealed record PaperAccounts(
    IReadOnlyList<PaperAccountSource> Sources,
    IReadOnlyList<PaperAccountView> Views,
    Func<string, DateOnly, decimal?> Close,
    IReadOnlyList<DateOnly>? Sessions = null,
    IReadOnlyDictionary<string, PaperStockRow>? Stocks = null,
    Func<DateOnly, decimal?>? Fund = null,
    IReadOnlyDictionary<string, string>? Standings = null,
    PaperCombinedView? Combined = null,
    TradeGroupsView? Groups = null)
{
    // Each monthly setup's line by its family.
    public IReadOnlyDictionary<string, PaperBookLine> Books { get; init; } = new Dictionary<string, PaperBookLine>(StringComparer.Ordinal);

    // Each stock's close as it traded on a session, which a trailing trade's stop is raised under; none where not read.
    public Func<string, DateOnly, decimal?>? Traded { get; init; }

    // The live rules' trades under a plan through the night, and the orders from earlier nights still waiting for their
    // price, which Home and Tonight draw as a group of their own.
    public IReadOnlyList<PlannedTradeRow> Planned { get; init; } = [];

    // Every trailing stop the nights stored on the index, which a closed trade's sale is read against.
    public IReadOnlyList<TrailStopRow> Raised { get; init; } = [];

    public IReadOnlyList<WaitingOrderView> StillWaiting { get; init; } = [];

    // The orders of earlier nights the account bought on the night, and every order's and trade's state on the index as of the
    // night, which every page draws its states from.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public IReadOnlyList<WaitingOrderView> BoughtToday { get; init; } = [];

    public OrderStatusBook? Statuses { get; init; }
}

// Paper trading's page over the accounts the core works: the keys its link carries, the variants registered after the
// newest night, the page's lists of what the rules bought, the averaged account and each account's trade log. It draws
// what the core works and works no account itself.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
public static class PaperScreen
{
    // The keys the page's link carries: the account a trade log draws and the family whose variants the chart adds.
    public const string AccountQuery = "account";

    public const string FamilyQuery = PaperLink.FamilyKey;

    // The operator's own account's key.
    public const string YouKey = PaperBooks.YouKey;

    // Each variant registered after the register was read for the night, which no night has read yet, in the families' page
    // order: numbered and named by what it changes as its card will number it once the register is read past its
    // registration, with the day it was registered and its first night. A night reads the rows registered before it starts,
    // so a variant registered on a trading day before that day's night starts is first read that evening, and one registered
    // later by the next trading day's night; with no usual start to read it is placed on the next trading day.
    // see: A variant registered after the newest night is shown on Paper trading at once with the night that first reads it
    public static IReadOnlyList<PaperComingView> Coming(
        bool large,
        string indexName,
        DateOnly night,
        IReadOnlyList<CandidateRow> register,
        IndexRuleSettings? provisional,
        TimeOnly? nightStarts,
        DateTimeOffset? asOf = null)
    {
        var read = asOf ?? RuleRegister.PastTheNight(night);
        var families = SetupFamilies.PageOrder.Where(family => family != FundamentalsRule.Name).Append(QualityRule.Name).Append(ImprovingRule.Name);
        var coming = new List<PaperComingView>();

        foreach (var family in families)
        {
            var settings = large || family == DipRule.Name ? null : provisional;
            var standing = RuleRegister.Accounts(family, large, indexName, register, night, settings, read).Variants.Select(one => one.Row.Candidate).ToHashSet(StringComparer.Ordinal);
            var (_, variants) = RuleRegister.Accounts(family, large, indexName, register, night, settings, DateTimeOffset.MaxValue);

            foreach (var (row, tab) in variants.Where(one => !standing.Contains(one.Row.Candidate) && one.Row.RegisteredAt >= read))
            {
                coming.Add(new PaperComingView(family, PaperBooks.TabShort(tab), PaperBooks.TabChanges(tab), row.Candidate, DateOnly.FromDateTime(row.RegisteredAt.UtcDateTime), PaperBooks.FirstNight(row.RegisteredAt, nightStarts)));
            }
        }

        return coming;
    }

    // Paper trading's page: the trades the live and provisional rules bought,
    // open and closed and newest first, each open one's figures tonight with the variants of its family holding it
    // too and each closed one's ending; the trades of earlier versions, folded; the stocks they did not buy; the trades only
    // the chosen family's variants took; and the index's fund over the days the tiles count, from the earliest start among
    // them. A holding's standing tonight is handed in, worked by the heavyweights rule's own functions.
    public static PaperPageView Page(
        IReadOnlyList<PaperAccountSource> sources,
        IReadOnlyList<PaperAccountView> views,
        DateOnly night,
        IReadOnlyList<DateOnly> sessions,
        Func<string, DateOnly, decimal?> close,
        IReadOnlyDictionary<string, PaperStockRow> stocks,
        Func<string, string?> standing,
        string variants,
        string fundName,
        Func<DateOnly, decimal?> fund,
        PaperCombinedView? combined = null,
        IReadOnlyDictionary<string, PaperBookLine>? books = null,
        IReadOnlyList<TrailStopRow>? raised = null,
        AccountSettings? settings = null,
        Func<string, DateOnly, decimal?>? tradedClose = null)
    {
        var heads = views.Where(view => view.Head).ToArray();
        var source = sources.ToDictionary(account => account.Key, StringComparer.Ordinal);

        double? Move(string ticker) => stocks.TryGetValue(ticker, out var held) ? held.TypicalMove : null;

        string? Company(string ticker) => stocks.TryGetValue(ticker, out var held) ? held.Company : null;

        // A holding's state tonight by its own setup's rule: the heavyweights' standing handed in, and Quality at a fair
        // price's and the Fundamentals family's off their book's line.
        // see: A holding with no price stop draws how its rule sells it and whether it still qualifies tonight by its own rule
        string? Tonight(string family, string ticker) =>
            books?.GetValueOrDefault(family)?.Tonight.GetValueOrDefault(ticker) ?? (family == HeavyweightRule.Name ? standing(ticker) : null);

        PaperPosition? Opened(PaperTrade trade, string family = HeavyweightRule.Name, long? shares = null) =>
            trade.Ended is null || trade.Ended > night ? PaperAccount.Position(trade, night, sessions, close, Move(trade.Ticker), trade.Stop is null ? Tonight(family, trade.Ticker) : null, tradedClose, shares) : null;

        // From the operator's answers of 2026-11-28, item 4, a trailing trade's sale read against the stop the night before it
        // fired stored for it.
        PaperEnded? Shut(PaperTrade trade, double? result, string family) =>
            trade.Ended is { } end && end <= night
                ? PaperAccount.Ended(trade, result, sessions, close, TrailStops.Before(raised, family, trade, trade.FiredOn ?? end))
                : null;

        IReadOnlyList<(string Name, IReadOnlyList<PaperTrade> Trades)> VariantsOf(string family) =>
        [
            .. views
                .Where(view => view.Family == family && view.Standing == PaperAccountView.Variant)
                .Select(view => (view.Short ?? view.Name, (IReadOnlyList<PaperTrade>)[.. source[view.Key].Trades.Select(one => one.Trade).Where(source[view.Key].Takes)])),
        ];

        // Each trade drawn as its account sells it, a book holding with the stop its own exit placed; where it stands is its own
        // rule's words tonight, as a holding's are, until it closes under that stop.
        // see: Every page draws the stop an account sells a trade by, a book holding's the one its own exit placed
        PaperBoughtView Drawn(PaperAccountView head, PaperTrade held, double? result, string? version, long? shares = null) =>
            DrawnSold(head, held.AsSold(), result, version, shares, held.Stop is null);

        PaperPosition? Standing(PaperPosition? open, bool book, string family, string ticker) =>
            book && open is { } position && !PaperAccount.IsClosedUnder(position.Standing) && Tonight(family, ticker) is { } words
                ? position with { Standing = words }
                : open;

        // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
        bool Held(PaperTrade trade) => trade.Ended is null || trade.Ended > night;

        PaperBoughtView DrawnSold(PaperAccountView head, PaperTrade trade, double? result, string? version, long? shares, bool book) =>
            new(
                head.Key,
                head.Family,
                trade.Ticker,
                Company(trade.Ticker),
                trade.ListedOn,
                trade.Bought,
                trade.Buy,
                Held(trade) ? PaperAccount.StopNow(trade) : trade.Stop,
                trade.Target,
                trade.Trail is not null,
                trade.Cap,
                trade.Ended,
                Standing(Opened(trade, head.Family, shares), book, head.Family, trade.Ticker),
                Shut(trade, result, head.Family),
                version is null && Held(trade) ? PaperAccount.HeldBy(trade.Ticker, night, VariantsOf(head.Family)) : [],
                trade.Past,
                version,
                PaperAccount.Selling(trade, night, close))
            {
                Sells = trade.Stop is null ? books?.GetValueOrDefault(head.Family)?.Sells : null,
                Shares = shares,
                HalfSold = Held(trade) ? OrderStatuses.HalfSoldNote(trade, shares) ?? (shares is { } whole ? OrderStatuses.PartsSoldNote(trade, whole) : null) : null,
                SoldPart = Held(trade) ? PartSales.Of(trade).Where(part => part.On <= night).Select(part => part.Sold).DefaultIfEmpty(0m).Max() : 0m,
            };

        var bought = heads
            .SelectMany(head => (head.Walk?.Trades ?? [])
                .Where(one => one.Skipped is null)
                .Select(one => Drawn(head, one.Trade, source[head.Key].Trades.FirstOrDefault(own => own.Trade == one.Trade).Result, null, one.Shares) with { LeftOut = one.LeftOut }))
            .OrderByDescending(trade => trade.Bought)
            .ThenBy(trade => SetupFamilies.OrderOf(trade.Family))
            .ThenBy(trade => trade.Ticker, StringComparer.Ordinal)
            .ToArray();
        PaperBoughtView[] earlier =
        [
            .. heads
                .SelectMany(head => (source[head.Key].Earlier ?? []).Where(one => source[head.Key].Takes(one.Trade)).Select(one => Drawn(head, one.Trade, one.Result, one.Version)))
                .OrderByDescending(trade => trade.Bought)
                .ThenBy(trade => trade.Ticker, StringComparer.Ordinal),
        ];
        // Each account's same trades before its version, drawn apart under the account and in none of its figures.
        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        PaperSameView[] same =
        [
            .. heads
                .Where(head => source[head.Key].SameSince is not null && source[head.Key].Same.Any(one => source[head.Key].Takes(one.Trade)))
                .Select(head => new PaperSameView(
                    head.Family,
                    source[head.Key].SameSince!.Value,
                    [.. source[head.Key].Same.Where(one => source[head.Key].Takes(one.Trade)).Select(one => Drawn(head, one.Trade, one.Result, null)).OrderByDescending(trade => trade.Bought).ThenBy(trade => trade.Ticker, StringComparer.Ordinal)],
                    source[head.Key].CarriedBySwap)),
        ];
        var chosen = views.FirstOrDefault(view => view.Head && view.Family == variants);
        var headTrades = chosen is null ? [] : source[chosen.Key].Trades.Select(one => one.Trade).Concat((source[chosen.Key].Earlier ?? []).Select(one => one.Trade)).Concat(source[chosen.Key].Same.Select(one => one.Trade)).ToArray();
        PaperOnlyView[] only =
        [
            .. views
                .Where(view => view.Family == variants && view.Standing == PaperAccountView.Variant)
                .SelectMany(view => source[view.Key].Trades
                    .Where(one => source[view.Key].Takes(one.Trade) && !headTrades.Any(trade => trade.Ticker == one.Trade.Ticker && trade.ListedOn == one.Trade.ListedOn))
                    .Select(one => (Trade: one.Trade.AsSold(), one.Result, Book: one.Trade.Stop is null))
                    .Select(one => new PaperOnlyView(one.Trade.Ticker, Company(one.Trade.Ticker), [view.Short ?? view.Name], one.Trade.ListedOn, one.Trade.Bought, one.Trade.Buy, one.Trade.Stop is null, Standing(Opened(one.Trade), one.Book, view.Family, one.Trade.Ticker), Shut(one.Trade, one.Result, view.Family))))
                .OrderByDescending(trade => trade.Bought)
                .ThenBy(trade => trade.Ticker, StringComparer.Ordinal),
        ];
        var from = views.Where(view => view.Head && view.Since is not null).Select(view => view.Since).Min();
        var counted = from is { } start ? PaperAccount.FundOver([.. sessions.Where(session => session >= start && session <= night)], fund) : null;

        // Every rule's and every variant's own trades as its tabs draw them, those its walk bought, and each running rule's
        // earlier revisions' trades, each named by the revision that listed it.
        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        var traded = views
            .Where(view => view.Standing != PaperAccountView.You)
            .ToDictionary(
                view => view.Key,
                view => (IReadOnlyList<PaperBoughtView>)
                [
                    .. (view.Walk is { } walk
                            ? walk.Trades.Where(one => one.Skipped is null).Select(one => (one.Trade, Result: source[view.Key].Trades.FirstOrDefault(own => own.Trade == one.Trade).Result, Shares: (long?)one.Shares, one.LeftOut))
                            : source[view.Key].Trades.Where(one => source[view.Key].Takes(one.Trade)).Select(one => (one.Trade, one.Result, Shares: (long?)null, LeftOut: false)))
                        .Select(one => Drawn(view, one.Trade, one.Result, null, one.Shares) with { LeftOut = one.LeftOut }),
                ],
                StringComparer.Ordinal);

        // Your own trades' rows, each with the shares your account's walk bought.
        var you = views.FirstOrDefault(view => view.Standing == PaperAccountView.You);
        PaperBoughtView[] yours = you is null
            ? []
            :
            [
                .. source[you.Key].Trades.Select(one => Drawn(you, one.Trade, one.Result, null, you.Walk?.Trades.Where(taken => taken.Trade == one.Trade && taken.Skipped is null).Select(taken => (long?)taken.Shares).FirstOrDefault())),
            ];
        // Each running rule's earlier revisions' accounts, each walked once, which their trades and the statement are read from.
        var earlierWalks = views.Where(view => view.Head).ToDictionary(view => view.Key, view => PaperBooks.EarlierWalks(source[view.Key], settings, sessions, night, close), StringComparer.Ordinal);

        // Each earlier revision's trades as its own account took them, those it never bought apart.
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        var earlierListed = heads.ToDictionary(
            head => head.Key,
            head =>
            {
                var own = PaperBooks.TakenOf(earlierWalks[head.Key]);

                PaperBoughtView Taken(PaperTrade trade, double? result, string version) =>
                    own.GetValueOrDefault((trade.Ticker, trade.ListedOn)) is { } taken
                        ? Drawn(head, trade, result, version, taken.Skipped is null ? taken.Shares : null) with { NotBought = taken.Skipped, LeftOut = taken.LeftOut }
                        : Drawn(head, trade, result, version) with { NotBought = source[head.Key].NotTaken.GetValueOrDefault((trade.Ticker, trade.ListedOn)) };

                return (IReadOnlyList<PaperBoughtView>)
                [
                    .. (source[head.Key].Earlier ?? []).Select(one => Taken(one.Trade, one.Result, one.Version)),
                    .. source[head.Key].Same.Select(one => Taken(one.Trade, one.Result, PaperBooks.VersionAt(source[head.Key].Revisions, one.Trade.ListedOn))),
                ];
            },
            StringComparer.Ordinal);
        var earlierTraded = earlierListed.ToDictionary(one => one.Key, one => (IReadOnlyList<PaperBoughtView>)[.. one.Value.Where(trade => trade.NotBought is null)], StringComparer.Ordinal);
        var notTaken = heads.ToDictionary(
            head => head.Key,
            head => (IReadOnlyList<PaperBoughtView>)
            [
                .. (head.Walk?.Trades ?? []).Where(one => one.Skipped is not null).Select(one => Drawn(head, one.Trade, null, null) with { NotBought = one.Skipped }),
                .. earlierListed[head.Key].Where(trade => trade.NotBought is not null),
            ],
            StringComparer.Ordinal);

        return new PaperPageView(
            views,
            [.. bought.Where(trade => trade.Open is not null)],
            [.. bought.Where(trade => trade.Closed is not null)],
            earlier,
            PaperAccount.NotBought([.. heads.Select(head => (head.Walk, source[head.Key].Unfilled ?? []))]),
            only,
            new PaperFundView(fundName, counted?.Return, from, counted?.From),
            combined)
        {
            Same = same,
            Yours = yours,
            Traded = traded,
            EarlierTraded = earlierTraded,
            Statement = Statement(views, earlierWalks, settings, close),
            NotTaken = notTaken,
            Skipped =
            [
                .. heads.SelectMany(head => (head.Walk?.Trades ?? [])
                    .Where(one => one.Skipped is not null && one.Trade.Bought <= night)
                    .Select(one => (one.Skipped!, one.Trade.Ended is null || one.Trade.Ended > night))),
            ],
            FundCloses =[.. sessions.Where(session => session <= night).Select(session => (Session: session, Close: fund(session))).Where(one => one.Close is not null).Select(one => (one.Session, one.Close!.Value))],
            Unbought =
            [
                .. heads.OrderBy(head => SetupFamilies.OrderOf(head.Family)).Select(head => PaperAccount.UnboughtBy(
                    head.Family,
                    head.Walk,
                    source[head.Key].Unfilled ?? [],
                    night,
                    heads
                        .Where(other => other.Key != head.Key)
                        .SelectMany(other => PaperAccount.HeldOpen(other.Walk, night).Select(ticker => (Ticker: ticker, other.Family)))
                        .GroupBy(one => one.Ticker, StringComparer.Ordinal)
                        .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)[.. group.Select(one => one.Family).Distinct(StringComparer.Ordinal)], StringComparer.Ordinal))),
            ],
        };
    }

    // The closed trades Closed trades lists for an index, the running revisions' accounts and the replaced revisions' together,
    // read off the same statement: how many, how many made money, how many lost and their result together.
    // see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
    public static (int Closed, int Won, int Lost, decimal Together) ClosedTrades(PaperAccounts paper, AccountSettings settings, DateOnly night)
    {
        EquityBrief.Core.Paper.StatementTrade[] closed = [.. ClosedStatementTrades(paper, settings, night).Select(one => one.Trade)];

        return (closed.Length, closed.Count(trade => trade.Result > 0m), closed.Count(trade => trade.Result < 0m), closed.Sum(trade => trade.Result));
    }

    // Each running revision's closed and open trades as its own row of the statement counts them on Accounts, by its account's key:
    // a stock bought again while the account held it is one more trade, closed or open, as every row of the statement holds it.
    // see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
    public static IReadOnlyDictionary<string, (int Closed, int Open)> RevisionCounts(PaperAccounts paper, AccountSettings settings) =>
        Statement(paper.Views, new Dictionary<string, IReadOnlyList<(string Version, PaperWalk Walk)>>(StringComparer.Ordinal), settings, paper.Close)
            .Where(row => !row.Earlier)
            .ToDictionary(row => row.Key, row => (row.Statement.ClosedCount, row.Statement.OpenCount), StringComparer.Ordinal);

    // Each closed trade of the statement Closed trades lists, under the rule whose account holds it.
    public static IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)> ClosedStatementTrades(PaperAccounts paper, AccountSettings settings, DateOnly night) =>
        StatementTrades(paper, settings, night, false);

    // Each open trade of every row of the statement, an earlier revision's account's among them, under the rule whose account
    // holds it: the money Accounts draws for it.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public static IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)> OpenStatementTrades(PaperAccounts paper, AccountSettings settings, DateOnly night) =>
        StatementTrades(paper, settings, night, true);

    static IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)> StatementTrades(PaperAccounts paper, AccountSettings settings, DateOnly night, bool open)
    {
        var source = paper.Sources.ToDictionary(account => account.Key, StringComparer.Ordinal);
        var earlier = paper.Views
            .Where(view => view.Head && source.ContainsKey(view.Key))
            .ToDictionary(view => view.Key, view => PaperBooks.EarlierWalks(source[view.Key], settings, paper.Sessions ?? [], night, paper.Close), StringComparer.Ordinal);

        return [.. Statement(paper.Views, earlier, settings, paper.Close).SelectMany(row => row.Statement.Trades.Where(trade => trade.Open == open).Select(trade => (row.Family, trade)))];
    }

    // The picker's trade its statement holds for one of its orders: the same stock bought on the same day.
    public static EquityBrief.Core.Paper.StatementTrade? PickerTrade(EquityBrief.Core.Paper.PaperStatement? statement, EquityBrief.Core.Paper.OrderStatus state) =>
        statement?.Trades.FirstOrDefault(trade => trade.Trade.Ticker == state.Ticker && trade.Trade.Bought == state.BoughtOn && trade.Open == (state.Kind != EquityBrief.Core.Paper.OrderStatus.Sold));

    // The trade the account holds for a rule's sold or held trade, its result and its cost at the price paid the ones every page
    // draws for it; none for a trade no rule's statement holds, as the AI stock picker's.
    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    public static EquityBrief.Core.Paper.StatementTrade? HeldTrade(IReadOnlyList<(string Family, EquityBrief.Core.Paper.StatementTrade Trade)> closed, EquityBrief.Core.Paper.OrderStatus state)
    {
        var matched = closed
            .Where(one => one.Family == state.Family && one.Trade.Trade.Ticker == state.Ticker && one.Trade.Trade.ListedOn == state.Listed)
            .Select(one => one.Trade)
            .ToArray();

        return matched.FirstOrDefault(one => one.Shares == state.Shares) ?? matched.FirstOrDefault();
    }

    // Each order bought on the night drawn and sold since with the trade its account's statement holds, open on that night or
    // sold on it. The statement is read off the accounts worked on the settings the orders' states are, since a page may work its
    // own on none.
    // see: A sold trade its account charged no trading cost says its money is before trading costs as its per cent does
    public static PaperAccounts WithStated(PaperAccounts paper, PaperAccounts stated, AccountSettings settings, DateOnly night)
    {
        (string Family, EquityBrief.Core.Paper.StatementTrade Trade)[] held = [.. ClosedStatementTrades(stated, settings, night), .. OpenStatementTrades(stated, settings, night)];
        WaitingOrderView[] bought = [.. paper.BoughtToday.Select(order => order.Status is { Kind: EquityBrief.Core.Paper.OrderStatus.Sold } sold ? order with { Stated = HeldTrade(held, sold) } : order)];

        return paper with { BoughtToday = bought, Groups = paper.Groups is { } groups ? groups with { BoughtTodayOrders = bought } : null };
    }

    // Every running rule's account as a statement in the menu's order of rules, and beneath it its earlier revisions' accounts
    // together where any bought a trade; none before the account settings are set.
    // see: Each rule's account is drawn as a statement whose rows add up, and a row that does not is marked and fails the sweep
    public static IReadOnlyList<PaperStatementRow> Statement(
        IReadOnlyList<PaperAccountView> views,
        IReadOnlyDictionary<string, IReadOnlyList<(string Version, PaperWalk Walk)>> earlier,
        AccountSettings? settings,
        Func<string, DateOnly, decimal?> close)
    {
        if (settings is not { } held)
        {
            return [];
        }

        var rows = new List<PaperStatementRow>();

        // A running rule whose account has walked no session yet still stands, at what it started with.
        foreach (var head in views.Where(view => view.Head).OrderBy(view => SetupFamilies.OrderOf(view.Family)))
        {
            rows.Add(new PaperStatementRow(head.Family, head.Key, head.Revision?.Name.ToLowerInvariant() ?? "its starting settings", false, head.Walk is { } walk ? PaperStatement.Of(walk, held.Size, close) : new PaperStatement(held.Size, held.Size, held.Size, [])));

            PaperStatement[] before =
            [
                .. (earlier.GetValueOrDefault(head.Key) ?? [])
                    .OrderBy(one => one.Version == PaperBooks.BeforeRegistration ? 0 : 1)
                    .ThenBy(one => one.Version.Length)
                    .ThenBy(one => one.Version, StringComparer.Ordinal)
                    .Select(one => PaperStatement.Of(one.Walk, held.Size, close, one.Version))
                    .Where(one => one.Trades.Count > 0),
            ];

            if (before.Length > 0)
            {
                rows.Add(new PaperStatementRow(head.Family, head.Key, EarlierCovers([.. before.Select(one => one.Trades[0].Version!)]), true, PaperStatement.Together(before)));
            }
        }

        return rows;
    }

    // The earlier revisions a statement row covers: "revision 6, its own account", "revisions 5 and 6, each its own account".
    public static string EarlierCovers(IReadOnlyList<string> versions)
    {
        string[] named = [.. versions.Select(version => version == PaperBooks.BeforeRegistration ? version : version.ToLowerInvariant())];
        string[] numbers = [.. named.Where(one => one.StartsWith("revision ", StringComparison.Ordinal)).Select(one => one["revision ".Length..])];
        var before = named.Any(one => one == PaperBooks.BeforeRegistration);
        var listed = numbers.Length switch
        {
            0 => string.Empty,
            1 => "revision " + numbers[0],
            _ => "revisions " + string.Join(", ", numbers[..^1]) + " and " + numbers[^1],
        };
        var all = before ? (listed.Length == 0 ? "bought " + PaperBooks.BeforeRegistration : "bought " + PaperBooks.BeforeRegistration + " and under " + listed) : listed;

        return all + (named.Length == 1 ? ", its own account" : ", each its own account");
    }

    // The live setups' accounts, averaged, on an index: each family's live or provisional account walked, given an equal
    // share of one account of the settings' size, over the sessions from the day every one of them counts, the latest of
    // their starts; none before the settings are set or where no such account is walked. Each trade as its own setup's
    // account bought it, with its return on its position, its sale over its buy, or tonight's close over its buy session's
    // while it is open.
    // see: The averaged account gives each live rule's own account an equal share, from the day every one of them counts
    public static PaperCombinedView? Averaged(
        IReadOnlyList<PaperAccountView> views,
        AccountSettings? settings,
        IReadOnlyList<DateOnly> sessions,
        DateOnly night,
        Func<string, DateOnly, decimal?> close,
        Func<DateOnly, decimal?> fund)
    {
        var heads = views.Where(view => view.Head && view.Since is not null && view.Walk is not null).OrderBy(view => SetupFamilies.OrderOf(view.Family)).ToArray();

        if (settings is not { } held || heads.Length == 0)
        {
            return null;
        }

        var since = heads.Max(view => view.Since!.Value);
        var walked = PaperAccount.Averaged(held.Size, [.. heads.Select(view => (view.Family, view.Walk!))], [.. sessions.Where(session => session >= since && session <= night)], fund);
        var (open, closed) = PaperAccount.Held(walked.Walk, night);

        double? ReturnOf(PaperTrade trade) =>
            trade.Ended is { } ended && ended <= night
                ? trade.Sale is { } sale && trade.Buy > 0m ? Statistic.FromRatio((sale / trade.Buy) - 1m) : null
                : close(trade.Ticker, night) is { } now && trade.MarkedAt is var then && then > 0m ? Statistic.FromRatio((now / then) - 1m) : null;

        return new PaperCombinedView(
            walked.Walk,
            since,
            open,
            closed,
            walked.Accounts,
            [
                .. walked.Trades.Select(one => new PaperCombinedTradeView(
                    one.Family,
                    one.Taken.Trade.Ticker,
                    one.Taken.Trade.Bought,
                    one.Taken.Trade.Buy,
                    one.Taken.Shares,
                    one.Taken.Skipped,
                    one.Taken.Trade.Ended,
                    one.Taken.Skipped is null ? ReturnOf(one.Taken.Trade) : null,
                    one.Taken.Trade.Ended is null || one.Taken.Trade.Ended > night,
                    one.Taken.Trade.Stop is null ? one.Taken.Trade.BookHoldings : null)),
            ])
        {
            Size = held.Size,
        };
    }

}
