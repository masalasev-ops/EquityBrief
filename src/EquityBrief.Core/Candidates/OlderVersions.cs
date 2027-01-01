using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.Candidates;

// One version of a strategy on an index that trades no more: its revision as the strategy's pages number it, the last session it ran,
// the registration its settings are read from, and the version that took its place with what that one changed. The newest version of a
// strategy the operator stopped was replaced by none, and the AI stock picker's fixed 5 is an account of one version with no
// registration.
public sealed record OlderVersion(string Strategy, string Index, int Number, DateOnly From, DateOnly Until, CandidateRow? Registered)
{
    public RuleRevision? Next { get; init; }

    public PlainChange? Changed { get; init; }

    // Why it was stopped, whole, which its page ends with; none for a stopped test, which was never a version of its rule.
    public PlainStory? Story { get; init; }

    // The New York day its strategy was stopped on and the first open its stop sold what it held at, for a version no other took the
    // place of.
    public DateOnly? Stopped { get; init; }

    public DateOnly? ClosedAt { get; init; }

    // The name it ran on under beside the version in its place, and the last session it did; none for one that stopped as it was replaced.
    public (string Candidate, DateOnly Until)? RanOn { get; init; }

    // The words its registrations kept its trades under.
    public string? Candidate { get; init; }

    // What makes it a test of the strategy's rule that was stopped, and no version of the rule.
    public OlderTest? Test { get; init; }

    // Whether its time limit sold at the close of its last day, as a short-term dip's did while its settings stated no order of its own.
    public bool LimitSoldAtTheClose => this is { Strategy: DipRule.Name, Registered: { } row } && PlanHook.Of(CandidateEvaluator.Read(row.Parameters)) is null;
}

// A stopped test's own part: the key its address names it by, what its rule did and what it did instead in the words the page of every
// test running told it in, why it was stopped, whether its own rule stopped it, and the version of the rule it ran beside.
// see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
public sealed record OlderTest(string Key, TestLine Line, string Why, bool ByItself, OlderVersion Rule);

// A test that waited for a place, was followed from its rule's own orders and was stopped before it ever ran: its key, where it would
// have run, what it would have done instead, the sessions it was followed over, when and why it was stopped, and what its orders came
// to beside the rule's over the same orders.
public sealed record OlderWaited(string Key, string Strategy, string Index, TestLine Line, DateOnly From, DateOnly Until, DateOnly Stopped, string Why, bool ByItself)
{
    public int Ended { get; init; }

    public int UnderFloor { get; init; }

    public int Filled { get; init; }

    public double? Result { get; init; }

    public int RuleFilled { get; init; }

    public double? RuleResult { get; init; }
}

// One trade of an older version's account: the trade as its statement states it, and why it sold in the words every page says a sale in.
public sealed record OlderTrade(StatementTrade Stated, string? Why, bool ByItsEnd)
{
    // Whether its time limit sold it at the close of its last day.
    public bool AtItsLastClose { get; init; }
}

// An older version's own account: what it was worth from the first session it ran to the day its last trade was sold, or to the night
// read while one is still open; its trades; the stocks its last waiting orders named, cancelled as it ended; how many orders found no
// price they would buy at; and what its account passed over with the reason.
public sealed record OlderAccount(
    OlderVersion Version,
    PaperStatement Statement,
    DateOnly Through,
    IReadOnlyList<OlderTrade> Trades,
    IReadOnlyList<string> Cancelled,
    int NeverFilled,
    IReadOnlyList<(string Ticker, string Why)> PassedOver)
{
    // What the same start made in the fund over the same sessions, none where the fund's closes were not read.
    public decimal? FundMade => Statement.AccountAgainst is { } apart ? Statement.Made - apart : null;

    // What a stopped test's rule made over the days both ran, and the first of them; none for a version, or where either ran on none.
    public decimal? RuleMade { get; init; }

    public DateOnly? RuleFrom { get; init; }

    // The account day by day, which a test is set beside its rule's by.
    public PaperWalk? Walk { get; init; }
}

// The versions a strategy traded by before the one it runs, and those of a strategy the operator stopped, read off the register and the
// stored trades. Nothing here is asked for but by the one page that draws a version once it is picked.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static class OlderVersions
{
    // The AI stock picker's fixed 5 as this page names it among the strategies.
    public const string FixedFive = "fixed-five";

    // The day the operator stopped it.
    public static DateOnly FixedFiveStoppedOn { get; } = new(2026, 12, 29);

    static readonly string[] EveryStrategy = [.. SetupFamilies.PageOrder.Where(strategy => strategy != FundamentalsRule.Name), QualityRule.Name, ImprovingRule.Name];

    // Every strategy with a version to draw, the running ones in the pages' order and then those stopped, the fixed 5 last.
    public static IReadOnlyList<(string Strategy, bool Stopped)> Strategies(IReadOnlyList<CandidateRow> register, DateTimeOffset at)
    {
        var stopped = Stops(register, at).Select(one => one.Name).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. EveryStrategy.Where(strategy => !stopped.Contains(strategy)).OrderBy(SetupFamilies.OrderOf).Select(strategy => (strategy, false)),
            .. EveryStrategy.Where(stopped.Contains).OrderBy(SetupFamilies.OrderOf).Select(strategy => (strategy, true)),
            (FixedFive, true),
        ];
    }

    static IReadOnlyList<StoppedStrategy> Stops(IReadOnlyList<CandidateRow> register, DateTimeOffset at) => StoppedStrategies.In(register.Select(Row), at);

    static RegisterRow Row(CandidateRow row) =>
        new(row.Id, row.Candidate, string.Empty, string.Empty, row.Evaluator, row.Parameters, row.EvaluatorVersion, row.Event, row.Retires, row.RegisteredAt, row.Evidence);

    // A strategy's older versions on an index as of an instant, the newest first: every revision before the one running, and every one
    // of a strategy stopped.
    // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
    public static IReadOnlyList<OlderVersion> Of(IReadOnlyList<CandidateRow> register, string index, string strategy, DateTimeOffset at)
    {
        var name = OwnStepCandidate.NameOf(index);
        CandidateRow[] lineage =
        [
            .. RuleRegister.Registrations(strategy, index == QualityRule.LargeIndex, name, register).Where(row => FamilyRecords.IsLive(row.Candidate) && row.RegisteredAt <= at),
        ];
        var revisions = PaperBooks.RevisionsOf(lineage);
        var stop = Stops(register, at).FirstOrDefault(one => one.Name == strategy);
        var running = stop is null ? RunningSettings.Of(register, at).FirstOrDefault(one => one.Index == index && one.Strategy == strategy)?.From : null;

        if (stop is null && running is null)
        {
            return [];
        }

        DateOnly? stoppedAfter = stop is { } last ? ImprovingRule.SessionBefore(FamilyRecords.FirstSession(last.At)) : null;
        var versions = new List<OlderVersion>();

        foreach (var revision in revisions.Where(one => running is not { } from || one.From < from))
        {
            var next = revisions.FirstOrDefault(one => one.Number == revision.Number + 1);

            if ((revision.Until ?? stoppedAfter) is not { } until || until < revision.From)
            {
                continue;
            }

            versions.Add(new OlderVersion(strategy, index, revision.Number, revision.From, until, lineage.First(row => row.Id == revision.FirstId))
            {
                Next = next,
                Changed = next is null ? null : PlainChanges.Of(lineage[0].Evaluator, next, revisions),
                Story = next is null ? PlainStories.StopOf(lineage[0].Evaluator) : PlainStories.Of(lineage[0].Evaluator, next, revisions),
                Stopped = next is null && stop is { } day ? SessionZones.NewYorkDay(day.At) : null,
                ClosedAt = next is null && stop is { } closing ? ReplacedTrades.NextOpen(closing.At) : null,
                RanOn = RanOnBeside(register, revision, until, at),
                Candidate = revision.Candidate,
            });
        }

        versions.Reverse();

        return versions;
    }

    // A strategy's tests that ran on an index and are stopped as of an instant, the newest stop first: each told beside its rule as the
    // two stood just before it stopped, from the first session its last settings ran.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    public static IReadOnlyList<OlderVersion> TestsOf(IReadOnlyList<CandidateRow> register, string index, string strategy, DateTimeOffset at)
    {
        var (large, name) = (index == QualityRule.LargeIndex, OwnStepCandidate.NameOf(index));
        var its = RuleRegister.Registrations(strategy, large, name, register).Select(row => row.Candidate).ToHashSet(StringComparer.Ordinal);
        var tests = new List<OlderVersion>();

        foreach (var stopped in StoppedTests.In(register, at).Where(test => its.Contains(test.Candidate)).Reverse())
        {
            CandidateRow[] then = [.. register.Where(row => row.RegisteredAt < stopped.At)];
            CandidateRow[] registrations = [.. RuleRegister.Registrations(strategy, large, name, then)];
            var (live, standing) = RuleRegister.LiveAndVariants(RuleRegister.Standing(strategy, large, name, then, DateOnly.FromDateTime(stopped.At.UtcDateTime), stopped.At));

            if (live is null || Array.FindIndex(standing, row => row.Candidate == stopped.Candidate) is not (>= 0 and var place))
            {
                continue;
            }

            var row = standing[place];
            var line = PaperBooks.LinesOf(strategy, live, standing, registrations)[place] ?? TestWords.SameAsItsRule;
            var until = ImprovingRule.SessionBefore(FamilyRecords.FirstSession(stopped.At));
            var rule = PaperBooks.RevisionsOf([.. registrations.Where(one => FamilyRecords.IsLive(one.Candidate) && one.RegisteredAt <= live.RegisteredAt)]).Last();
            var from = EverythingRunning.SinceOf(registrations, row);

            tests.Add(new OlderVersion(strategy, index, 0, from, until < from ? from : until, row)
            {
                Stopped = SessionZones.NewYorkDay(stopped.At),
                ClosedAt = StoppedTests.ClosesOn(stopped),
                Candidate = stopped.Candidate,
                Test = new OlderTest(RuleRegister.Slug(stopped.Candidate), line, stopped.Why, stopped.ByItself, new OlderVersion(strategy, index, rule.Number, rule.From, until < rule.From ? rule.From : until, live) { Candidate = rule.Candidate }),
            });
        }

        return tests;
    }

    // A test stopped as it waited for a place, told beside the rule it waited on as that stood just before; none where no rule it could
    // be told beside stood then.
    public static OlderWaited? WaitedOf(IReadOnlyList<CandidateRow> register, long number, string candidate, string rule, IReadOnlyDictionary<string, double> moves, DateOnly from, DateTimeOffset stoppedAt, string why, bool byItself)
    {
        CandidateRow[] then = [.. register.Where(row => row.RegisteredAt < stoppedAt)];
        var until = ImprovingRule.SessionBefore(FamilyRecords.FirstSession(stoppedAt));

        return EverythingRunning.Waiting([(candidate, rule, moves, from)], then, stoppedAt) is [var waited]
            ? new OlderWaited(WaitedKey(number), waited.Strategy, waited.Index, waited.Line, from, until < from ? from : until, SessionZones.NewYorkDay(stoppedAt), why, byItself)
            : null;
    }

    // The key an address names a test that never ran by.
    public static string WaitedKey(long number) => FormattableString.Invariant($"waiting-{number}");

    // Whether a replaced version listed trades of its own beside the one in its place, until it was stopped too.
    static (string, DateOnly)? RanOnBeside(IReadOnlyList<CandidateRow> register, RuleRevision revision, DateOnly until, DateTimeOffset at)
    {
        var name = PromotionSwaps.ReplacedName(revision.Candidate, revision.Number);

        return register.LastOrDefault(row => row.RegisteredAt <= at && row.Candidate == name) is { } last
            && last.Event == CandidateFamily.Retired
            && ImprovingRule.SessionBefore(FamilyRecords.FirstSession(last.RegisteredAt)) is var stopped
            && stopped > until
                ? (name, stopped)
                : null;
    }

    // The register as it stood while these versions ran: a strategy's stop, the end of a version that ran on beside another and a test's
    // own stop taken out of it, so the accounts each kept are found again.
    static IReadOnlyList<CandidateRow> AsTheyRan(IReadOnlyList<CandidateRow> register, OlderVersion version) =>
    [
        .. register.Where(row => !StoppedStrategies.IsStop(Row(row))
            && !(row.Event == CandidateFamily.Retired && (row.Candidate == version.RanOn?.Candidate || version.Test is not null && row.Candidate == version.Candidate))),
    ];

    // A version's own account: its trades as the store holds them, costed and marked as every account's are, walked from its first
    // session with what each account starts with, beside the fund over the same sessions.
    // see: Every open trade states the shares and money of the account that bought it, an earlier revision's walked as its own
    public static Task<OlderAccount> AccountAsync(IPaperReads reads, OlderVersion version, AccountSettings settings, DateOnly night) =>
        version.Test is { } test ? TestAccountAsync(reads, version, test, settings, night) : AccountAsync(reads, version, settings, night, night);

    // A stopped test's account with what its rule made over the days both ran, the rule's walked by the version it ran beside and
    // counted to the day the test's is.
    static async Task<OlderAccount> TestAccountAsync(IPaperReads reads, OlderVersion version, OlderTest test, AccountSettings settings, DateOnly night)
    {
        var own = await AccountAsync(reads, version, settings, night, night);
        var rule = await AccountAsync(reads, test.Rule, settings, night, own.Through, whole: true);

        if (own.Walk is not { Values.Count: > 0 } walked || rule.Walk is not { Values.Count: > 0 } beside || EverythingRunning.Against(walked, beside, settings.Size) is not { } apart)
        {
            return own;
        }

        var from = walked.Values[0].Session > beside.Values[0].Session ? walked.Values[0].Session : beside.Values[0].Session;

        return own with { RuleMade = EverythingRunning.MadeFrom(walked, from, settings.Size) - apart, RuleFrom = from };
    }

    static async Task<OlderAccount> AccountAsync(IPaperReads reads, OlderVersion version, AccountSettings settings, DateOnly night, DateOnly to, bool whole = false)
    {
        if (version.Strategy == FixedFive)
        {
            throw new ArgumentException("the fixed 5 is read by its own function", nameof(version));
        }

        var (index, large) = (version.Index, version.Index == QualityRule.LargeIndex);
        IReadOnlyList<PaperRow> rows = [.. (await reads.PaperRowsAsync(index, night)).Select(row => row.AsOf(night))];
        var planned = await reads.PlannedTradesAsync(index, night);
        var cells = large ? PlannedTrades.Cells(PickCells.Of(await reads.PicksAsync(night), night), planned, night) : [];
        var register = AsTheyRan(await reads.RegisteredCandidatesAsync(), version);
        var its = Its(version, planned, rows);
        var own = PaperBooks.Accounts(large, OwnStepCandidate.NameOf(index), night, register, null, rows, cells, [])
            .Where(account => account.Family == version.Strategy)
            .Select(account => version.Test is not null ? account.Listed == version.Candidate ? PartOf(account, planned, rows, version.Candidate, its) : null
                : account.Standing == PaperAccountView.Live ? PartOf(account, planned, rows, version.Candidate, its)
                : version.RanOn is { } on && account.Listed == on.Candidate ? PartOf(account, planned, rows, on.Candidate, its)
                : null)
            .OfType<PaperAccountSource>()
            .ToArray();
        var read = await TradedSales.OfAsync(reads, PlannedTrades.Accounts(own, planned));
        (string Ticker, DateOnly Session)[] bought = [.. read.SelectMany(account => account.Trades.Select(one => (one.Trade.Ticker, one.Trade.Bought))).Distinct()];
        string[] tickers = [.. bought.Select(one => one.Ticker).Distinct(StringComparer.Ordinal)];
        var closes = await reads.ClosesAsync(tickers, version.From);
        var traded = await reads.TradedClosesAsync(tickers, version.From);
        var dividends = await reads.DividendsAsync(tickers, version.From);
        var sessions = await reads.SessionsFromAsync(version.From);

        decimal? Close(string ticker, DateOnly session) => closes.TryGetValue((ticker, session), out var close) ? close : null;

        read = PaperBooks.Costed(read, rows, await reads.MemberCostsAsync(index, bought), closes);
        read = TradeMarks.Of(read, sessions, Close, (ticker, session) => traded.TryGetValue((ticker, session), out var close) ? close : null, ticker => dividends.GetValueOrDefault(ticker) ?? []);

        var walked = Walked(
            version,
            [.. read.SelectMany(account => account.Trades.Select(one => one.Trade)).OrderBy(trade => trade.Bought).ThenBy(trade => trade.Place)],
            [.. read.SelectMany(account => account.Unbought)],
            settings,
            sessions,
            to,
            Close,
            await reads.FundClosesAsync(PaperBooks.Fund(index), version.From),
            whole);
        var raised = await reads.TrailStopsBeforeAsync(index, version.From, night);
        var (cancelled, never) = Unbought(version, planned, rows, its);

        return walked with
        {
            Trades = [.. walked.Statement.Trades.Select(trade => Ended(version, trade, TrailStops.Before(raised, version.Strategy, trade.Trade, trade.Trade.FiredOn ?? trade.Trade.Ended ?? night)))],
            Cancelled = cancelled,
            NeverFilled = never,
        };
    }

    // Whether a version placed an order kept under a name. One left running beside the version in its place took its orders with it
    // under the name it ran on by, so each of those is read there and never under its first name as well.
    static Func<string?, string, DateOnly, bool> Its(OlderVersion version, IReadOnlyList<PlannedTradeRow> planned, IReadOnlyList<PaperRow> rows)
    {
        if (version.RanOn is not { } on)
        {
            return (owner, _, listed) => owner == version.Candidate && listed >= version.From && listed <= version.Until;
        }

        var taken = planned.Where(row => row.Owner == on.Candidate).Select(row => (row.Ticker, row.Listed))
            .Concat(rows.Where(row => row.Account == on.Candidate).Select(row => (row.Ticker, Listed: row.Bought)))
            .ToHashSet();

        return (owner, ticker, listed) =>
            (owner == on.Candidate && listed >= version.From && listed <= on.Until)
            || (owner == version.Candidate && listed >= version.From && listed <= version.Until && !taken.Contains((ticker, listed)));
    }

    // An account's trades and orders a version placed alone, under the words that version kept them by.
    static PaperAccountSource PartOf(PaperAccountSource account, IReadOnlyList<PlannedTradeRow> planned, IReadOnlyList<PaperRow> rows, string? candidate, Func<string?, string, DateOnly, bool> its) =>
        account with
        {
            Listed = account.Listed is null ? null : candidate,
            Trades =
            [
                .. account.Trades.Concat(account.Same).Concat((account.Earlier ?? []).Select(one => (one.Trade, one.Result)))
                    .Where(one => its(candidate, one.Trade.Ticker, one.Trade.ListedOn))
                    .Select(one => ClosedWithIt(one, rows, candidate)),
            ],
            Same = [],
            Earlier = [],
            Unfilled = [.. planned.Where(row => row.Fill is null && row.Owner == candidate && its(row.Owner, row.Ticker, row.Listed)).Select(row => (row.Ticker, row.Listed, row.Why ?? PaperAccount.Waiting))],
        };

    // A trade the S&P 500's list measures for as long as its plan runs, whatever became of the version that placed it. Where the rule's
    // own row of it was closed with that version, it was sold there, unless it had ended before.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    static (PaperTrade Trade, double? Result) ClosedWithIt((PaperTrade Trade, double? Result) one, IReadOnlyList<PaperRow> rows, string? candidate) =>
        rows.FirstOrDefault(row => row.Account == candidate && row.Ticker == one.Trade.Ticker && row.Bought == one.Trade.ListedOn && ReplacedTrades.Is(row.Ending)) is { Ended: { } closed, Fill: { } fill } own
            && !(one.Trade.Ended < closed)
            ? (one.Trade with { Ended = closed, Sale = PaperAccount.SaleOf(fill, own.Stop, closed, own.Result, own.Book, own.Entry), Outcome = ReplacedTrades.Closed }, own.Result)
            : one;

    // The trades walked from the version's first session to the last sale its account made, or to the night while it still holds one, so
    // the account and the fund beside it are counted over the same sessions; or, walked whole, to the day given whatever it holds then.
    public static OlderAccount Walked(
        OlderVersion version,
        IReadOnlyList<PaperTrade> trades,
        IReadOnlyList<PaperOrder> unbought,
        AccountSettings settings,
        IReadOnlyList<DateOnly> sessions,
        DateOnly night,
        Func<string, DateOnly, decimal?> close,
        IReadOnlyDictionary<DateOnly, decimal> fund,
        bool whole = false)
    {
        PaperWalk To(DateOnly through) =>
            PaperAccount.Walk(
                settings with { PositionCap = PaperAccount.AccountCap },
                trades,
                [.. sessions.Where(session => session >= version.From && session <= through)],
                close,
                session => fund.TryGetValue(session, out var at) ? at : null,
                OrderChanges.OneHoldingFrom,
                unbought,
                leaveOutHeldTwice: true);

        var through = whole ? night : Through(version, To(night).Trades.Where(one => one.Shares > 0).Select(one => one.Trade), night);
        var walk = To(through);

        return new OlderAccount(
            version,
            PaperStatement.Of(walk, settings.Size, close),
            through,
            [],
            [],
            0,
            [.. walk.Trades.Where(one => one.Skipped is not null).Select(one => (one.Trade.Ticker, one.Skipped!))]) { Walk = walk };
    }

    // The day a version's account is counted to: its last sale, no earlier than the last session it ran, and the night read while it
    // still holds a trade.
    static DateOnly Through(OlderVersion version, IEnumerable<PaperTrade> bought, DateOnly night)
    {
        PaperTrade[] all = [.. bought];

        return all.Any(trade => trade.Ended is not { } ended || ended > night)
            ? night
            : all.Select(trade => trade.Ended!.Value).Append(version.RanOn?.Until ?? version.Until).Max() is var last && last > night ? night : last;
    }

    // Why a trade sold: at the first open after its strategy was stopped or its version replaced, or by its own exit in the words its
    // page said it in.
    // see: A version replaced on the operator's approval runs no more, its trades closed at the next open and its orders cancelled
    static OlderTrade Ended(OlderVersion version, StatementTrade trade, decimal? raised)
    {
        if (trade.Open)
        {
            return new OlderTrade(trade, null, false);
        }

        var ended = trade.Trade.Ended!.Value;

        return version.ClosedAt is { } closed && ended >= closed || ReplacedTrades.Is(trade.Trade.Outcome)
            ? new OlderTrade(trade, null, true)
            : new OlderTrade(trade, OrderChanges.SoldWhy(trade.Trade, trade.Trade.BookHoldings is not null, raised), false)
            {
                AtItsLastClose = version.LimitSoldAtTheClose && trade.Trade.Outcome == PaperAccount.TimeLimit,
            };
    }

    // The orders a version placed that nothing bought: those still waiting as it ended, by their stocks, and how many ended before.
    // see: An order its revision placed and never filled is cancelled when the revision is replaced, and every page says so
    static (IReadOnlyList<string> Cancelled, int Never) Unbought(OlderVersion version, IReadOnlyList<PlannedTradeRow> planned, IReadOnlyList<PaperRow> rows, Func<string?, string, DateOnly, bool> its)
    {
        // One that buys at the next open counts no session of its window and waits for that one.
        bool AtTheStop(PlannedTradeRow row) => version.ClosedAt is { } closed && PlannedTrades.LastDay(row.Listed, Math.Max(1, row.Order.Window)) >= closed;

        (string Ticker, DateOnly Listed, bool Cancelled)[] orders =
        [
            .. planned.Where(row => row.Fill is null && its(row.Owner, row.Ticker, row.Listed) && !row.Order.PlacesNoPrice())
                .Select(row => (row.Ticker, row.Listed, AtTheStop(row))),
            .. rows.Where(row => row.Fill is null && its(row.Account, row.Ticker, row.Bought)).Select(row => (row.Ticker, row.Bought, PlanOrderWords.IsReplaced(row.Unfilled))),
        ];
        var each = orders.GroupBy(order => (order.Ticker, order.Listed)).Select(group => (group.Key.Ticker, Cancelled: group.Any(order => order.Cancelled))).ToArray();

        return ([.. each.Where(order => order.Cancelled).Select(order => order.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)], each.Count(order => !order.Cancelled));
    }

    // The AI stock picker's fixed 5 on an index, the account of the version of the picker that ran as it was stopped: none where that
    // version picked nothing before it closed.
    // see: The AI stock picker's fixed-5 account is stopped, its trades sold at the next open and its orders cancelled
    public static async Task<OlderAccount?> FixedFiveAsync(IPaperReads reads, string index, AccountSettings settings, DateOnly night)
    {
        var walks = new List<PickerWalked>();

        if (await AccountOrderWork.StoppedFixedFiveAsync(reads, index, OwnStepCandidate.NameOf(index), night, settings, DateOnly.MinValue, walks) is not { } account
            || walks is not [var walked])
        {
            return null;
        }

        var from = walked.Picks.Min(pick => pick.Night);
        var version = new OlderVersion(FixedFive, index, 1, from, ImprovingRule.SessionBefore(StoppedFixedFive.ClosesOn), null) { Stopped = FixedFiveStoppedOn, ClosedAt = StoppedFixedFive.ClosesOn, Story = PlainStories.StopOf(FixedFive) };
        string[] tickers = [.. walked.Walk.Trades.Select(one => one.Trade.Ticker).Distinct(StringComparer.Ordinal)];
        var closes = await reads.ClosesAsync(tickers, from);
        var fund = await reads.FundClosesAsync(PaperBooks.Fund(index), from);
        var through = Through(version, walked.Walk.Trades.Where(one => one.Shares > 0).Select(one => one.Trade), night);
        DateOnly[] sessions = [.. (await reads.SessionsFromAsync(from)).Where(session => session <= through)];
        var statement = PaperStatement.Of(walked.Walk, settings.Size, (ticker, session) => closes.TryGetValue((ticker, session), out var close) ? close : null) with
        {
            Fund = PaperAccount.FundOver(sessions, session => fund.TryGetValue(session, out var at) ? at : null).Return,
        };

        return new OlderAccount(
            version,
            statement,
            through,
            [.. statement.Trades.Select(trade => Ended(version, trade, null))],
            [.. account.Orders.Where(order => order.NotBought == PickerNotBought.Stopped).Select(order => order.Ticker).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
            account.Orders.Count(order => order.NotBought is { } why && why != PickerNotBought.Stopped),
            [.. walked.Walk.Trades.Where(one => one.Skipped is not null).Select(one => (one.Trade.Ticker, one.Skipped!))]);
    }
}
