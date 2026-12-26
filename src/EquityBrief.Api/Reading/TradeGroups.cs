using EquityBrief.Core.Cards;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Prices;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The one place a page's count of trades comes from: over every family's live or provisional account on an index, or one
// family's, the system's trades, this version's trades, the same trades before this version and the earlier versions', and
// what waits to be bought. A trade is open only once bought, so a listing waiting on the next open is in no group and counts
// as to buy.
// see: Every count of trades names its group and one function works the four groups
public static class TradeGroups
{
    public static TradeGroupsView Of(
        IReadOnlyList<PaperAccountSource> sources,
        DateOnly night,
        Func<string, DateOnly, decimal?> close,
        IReadOnlyList<CandidateRow> register,
        string indexCode,
        string? family = null,
        IReadOnlyList<DateOnly>? sessions = null,
        IReadOnlyList<TrailStopRow>? raised = null)
    {
        var heads = sources.Where(account => account.Standing is PaperAccountView.Live or PaperAccountView.Provisional && (family is null || account.Family == family)).ToArray();

        // A night's page counts what stood on that night: a trade bought at a later session's open was still to buy, and one its
        // account bought none of is in no group.
        // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
        (PaperTrade Trade, double? Result)[] version = [.. heads.SelectMany(head => head.Trades.Where(one => head.Takes(one.Trade))).Where(one => one.Trade.Bought <= night)];
        (PaperTrade Trade, double? Result)[] earlier = [.. heads.SelectMany(head => (head.Earlier ?? []).Where(one => head.Takes(one.Trade)).Select(one => (one.Trade, one.Result))).Where(one => one.Trade.Bought <= night)];
        (PaperTrade Trade, double? Result)[] same = [.. heads.SelectMany(head => head.Same.Where(one => head.Takes(one.Trade))).Where(one => one.Trade.Bought <= night)];

        // From the 23.10 correction of 2026-11-13 an order a plan placed tonight waits for its price as tonight's pick, and one
        // placed on an earlier night still waiting is in a group of its own, a book's on the second of its two mornings among them.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        // Only the night's own picks are counted: the accounts are read as they stand today, so a past night's page also finds
        // the picks and the buys of every night after it.
        int ToBuy(IEnumerable<PaperAccountSource> accounts) =>
            accounts.Sum(head => (head.Unfilled ?? []).Count(one => one.Listed == night && (one.Why == PaperAccount.Waiting || PlanOrderWords.IsWaiting(one.Why)))
                + head.Trades.Count(one => one.Trade.ListedOn == night && one.Trade.Bought > night)
                + (head.Earlier ?? []).Count(one => one.Trade.ListedOn == night && one.Trade.Bought > night));

        // The day the earliest of the current rules started, so every trade they bought was bought since it.
        var since = heads.Where(head => head.Standing is PaperAccountView.Live).Select(head => head.Since).OfType<DateOnly>().ToArray();
        var index = Universes.Offered.FirstOrDefault(one => one.Code == indexCode)?.Name ?? indexCode;

        // Each trade's family, whose stored trailing stop its sale is read against, as its row in a list is.
        // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
        var families = new Dictionary<PaperTrade, string>(ReferenceEqualityComparer.Instance);

        foreach (var head in heads)
        {
            foreach (var trade in head.Trades.Select(one => one.Trade).Concat((head.Earlier ?? []).Select(one => one.Trade)).Concat(head.Same.Select(one => one.Trade)))
            {
                families[trade] = head.Family;
            }
        }

        decimal? Stood(PaperTrade trade) =>
            trade.Ended is { } end ? TrailStops.Before(raised, families.GetValueOrDefault(trade), trade, trade.FiredOn ?? end) : null;

        return new TradeGroupsView(
            FirstLive(register, indexCode, family),
            since.Length == 0 ? null : since.Min(),
            Count([.. version, .. earlier, .. same], night, close, sessions, Stood),
            Count(version, night, close, sessions, Stood),
            Count(earlier, night, close, sessions, Stood),
            ToBuy(heads),
            ToBuy(heads.Where(head => head.Book && head.Family != Core.Families.ImprovingRule.Name)))
        {
            SameTrades = Count(same, night, close, sessions, Stood),
            Unregistered = Count([.. heads.Where(head => head.Standing is PaperAccountView.Provisional).SelectMany(head => head.Trades.Where(one => head.Takes(one.Trade))).Where(one => one.Trade.Bought <= night)], night, close, sessions, Stood).Open,
            Night = night,

            // The very trades the counts above read, so the names and the count are one read.
            // see: Tonight names each trade selling at the next open off the account's own trades that its count of them reads
            SellingAtOpen =
            [
                .. heads.SelectMany(head => head.Trades.Select(one => one.Trade)
                        .Concat((head.Earlier ?? []).Select(one => one.Trade))
                        .Concat(head.Same.Select(one => one.Trade))
                        .Where(trade => head.Takes(trade) && trade.Bought <= night)
                        .Select(trade => (head.Family, Trade: trade, Why: PaperAccount.Selling(trade, night, close))))
                    .Where(one => one.Why is not null)
                    .Select(one => new SellingTradeView(one.Family, Core.Paper.SetupNames.WhoOf(one.Family, index), one.Trade.Ticker, one.Trade.ListedOn, one.Why!))
                    .OrderBy(one => one.Ticker, StringComparer.Ordinal)
                    .ThenBy(one => one.Who, StringComparer.Ordinal),
            ],
            StillWaiting = heads.Sum(head => (head.Unfilled ?? []).Count(one => one.Listed < night && (PlanOrderWords.IsWaiting(one.Why) || (head.Book && one.Why == PaperAccount.Waiting && Core.Loop.BookRanges.LastDay(head.Family, one.Listed) > night)))),
        };
    }

    // The day each family first went live on an index, as a setup's tile draws it.
    public static IReadOnlyDictionary<string, DateOnly?> FirstLiveByFamily(IReadOnlyList<CandidateRow> register, string indexCode) =>
        StoppedStrategies.Running([Core.Families.SetupFamilies.Pullback, Core.Families.BreakoutRule.Name, Core.Families.DriftRule.Name, Core.Families.ImprovingRule.Name, Core.Families.DipRule.Name, Core.Families.HeavyweightRule.Name, Core.Families.QualityRule.Name])
            .ToDictionary(family => family, family => FirstLive(register, indexCode, family), StringComparer.Ordinal);

    // The trades an earlier version of a family's live rule still holds of one stock, which its chart and name pages name.
    public static IReadOnlyList<EarlierHoldingView> EarlierHoldings(IReadOnlyList<PaperAccountSource> sources, string ticker, DateOnly night) =>
    [
        .. sources
            .Where(account => account.Standing is PaperAccountView.Live or PaperAccountView.Provisional)
            .SelectMany(account => (account.Earlier ?? [])
                .Where(one => one.Trade.Ticker == ticker && account.Takes(one.Trade) && (one.Trade.Ended is null || one.Trade.Ended > night))
                .Select(one => new EarlierHoldingView(account.Family, one.Version, one.Trade.Bought, one.Version == PaperBooks.BeforeRegistration))),
    ];

    public static TradeCountView Count(IReadOnlyList<(PaperTrade Trade, double? Result)> trades, DateOnly night, Func<string, DateOnly, decimal?> close, IReadOnlyList<DateOnly>? sessions = null, Func<PaperTrade, decimal?>? raised = null)
    {
        var closed = trades.Where(one => one.Trade.Ended is { } end && end <= night).ToArray();
        var endings = closed.Select(one => PaperAccount.Ended(one.Trade, one.Result, sessions, close, raised?.Invoke(one.Trade)).Ending).ToArray();
        var returns = trades.Select(one => ReturnOf(one.Trade, night, close)).OfType<double>().ToArray();

        // A trade's ending is the words its row on Paper trading draws, read off the exit that sold it: the open after a close
        // at its target can sell it under the target, and a trailing stop has risen past the stop it was bought with.
        return new TradeCountView(
            trades.Count,
            trades.Count - closed.Length,
            closed.Length,
            closed.Count(one => one.Result > 0 || (one.Result is null && one.Trade.Sale > one.Trade.Buy)),
            TradeEndings.Count(endings, TradeEndings.TookProfit),
            TradeEndings.Count(endings, TradeEndings.Stopped),
            returns.Length == 0 ? null : returns.Average(),
            trades.Count(one => PaperAccount.Selling(one.Trade, night, close) is not null));
    }

    // A trade's return on its buy: its sale once it ended, and tonight's close while it is open.
    static double? ReturnOf(PaperTrade trade, DateOnly night, Func<string, DateOnly, decimal?> close) =>
        trade.Ended is { } end && end <= night
            ? trade.Sale is { } sale && trade.Buy > 0m ? Statistic.FromRatio((sale / trade.Buy) - 1m) : null
            : close(trade.Ticker, night) is { } now && trade.Buy > 0m ? Statistic.FromRatio((now / trade.Buy) - 1m) : null;

    // The day a family's live rule first went live on an index, or the earliest of its families where none is named: the
    // first registration of a rule holding the live name, under any version. The S&P 500's pullback is the swing filter's.
    public static DateOnly? FirstLive(IReadOnlyList<CandidateRow> register, string indexCode, string? family = null) =>
        register
            .Where(row => row.Event == CandidateFamily.Registered && FamilyRecords.IsLive(row.Candidate))
            .Where(row => Belongs(row.Evaluator, indexCode, family))
            .Select(row => (DateOnly?)DateOnly.FromDateTime(row.RegisteredAt.UtcDateTime))
            .Min();

    static bool Belongs(string evaluator, string indexCode, string? family) =>
        CandidateEvaluators.Find(evaluator) switch
        {
            IndexRuleCandidate rule => rule.Index == indexCode && (family is null || rule.SetupFamily == family),
            OwnStepCandidate step => step.Index == indexCode && (family is null || step.SetupFamily == family),
            null => false,
            _ => indexCode == "GSPC" && (family is null || CandidateFamily.SetupFamilyOf(evaluator) == family),
        };
}
