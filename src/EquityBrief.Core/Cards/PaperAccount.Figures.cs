using EquityBrief.Core.Bars;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Prices;

namespace EquityBrief.Core.Cards;

// An open trade on the night: tonight's close as the store holds it, the trade's price at its own scale, its stop tonight,
// its result so far in multiples of the risk its own plan put up, its buy less its stop, and as a fraction of its buy, the
// sessions since the night that listed it, and its standing in words.
public sealed record PaperPosition(decimal? Close, decimal? Now, decimal? Stop, double? Risks, double? Fraction, int? Held, string Standing);

// A trade that ended: the price it was sold at, its result in risks and as a fraction of its buy, how it ended in words,
// the sessions from its listing night to its end, its edge as its fill stored it, and for one sold on its trailing stop the
// stop the night before its sale fired stored for it, none where no night stored one.
public sealed record PaperEnded(decimal? Sale, double? Risks, double? Fraction, string Ending, int? Held, double? Edge, decimal? TrailStop = null)
{
    // The stop it closed under where it sold on one: its plan's, or its buy where half had sold; none for every other ending.
    public decimal? Stop { get; init; }

    // How it ended as a closed list draws it: one sold on a stop at what its close decided, with the stop's price where it is held.
    // see: A sale on a close says when it sold and names the stop it closed under
    public string Said =>
        Ending == PaperAccount.UnderTrail ? "sold " + Paper.HowItSells.SoldUnder(false, "its trailing stop", TrailStop)
        : Ending == PaperAccount.UnderStop ? "sold " + Paper.HowItSells.SoldUnder(false, "its stop", Stop)
        : Ending.StartsWith(TradeEndings.BookOpening, StringComparison.Ordinal) ? "sold " + Paper.OrderChanges.SoldOn(Ending[TradeEndings.BookOpening.Length..], Stop, book: true)
        : Ending;

    // Why it never will be compared with the index's other stocks; none where it is, or where its comparison is still to come.
    public string? Uncompared { get; init; }
}

// One reason listed stocks were not bought, with each stock and the night that listed it, newest first.
public sealed record PaperUnbought(string Why, IReadOnlyList<(string Ticker, DateOnly Listed)> Stocks);

// The listed stocks an account did not buy, a reason at a time, the most held first.
public sealed record PaperNotBought(IReadOnlyList<PaperUnbought> Reasons)
{
    public int Count => Reasons.Sum(reason => reason.Stocks.Count);
}

// From the 19.4 correction of 2026-11-07 one account's listed stocks not bought, named by the family whose account it is,
// none it holds open on the night; and from the 19.10 correction of that day the stocks it buys at the next session's open,
// apart from those it did not buy, none it holds, each with the other live accounts holding it open.
public sealed record PaperAccountUnbought(string Family, PaperNotBought NotBought)
{
    public IReadOnlyList<(string Ticker, DateOnly Listed, IReadOnlyList<string> HeldBy)> Waiting { get; init; } = [];
}

// A rule's trades against others': how many it took, those another took in the same stock off the same night, and those
// it alone took.
public sealed record PaperOverlap(int Trades, int Shared, int Only);

// A test year as the scorecard draws it: better or worse than what it was read against, and the edge each of its units
// made over that in the rule's unit, none where it holds no unit.
public sealed record PaperYear(int Year, bool Complete, string Word, double? Edge, int Units);

// Where a rule's adjusted p stands: its zone, how often a rule picking at random would do as well, and its place on the
// scale from nought at the left to one at the right.
public sealed record PaperLuck(string Zone, string Words, double Place);

// A record's progress toward the count a verdict reads: its decided trades or a book's months, the count needed, the share
// of it held, and the mean edge of its decided trades with how many held one.
public sealed record PaperProgress(int Counted, int Needed, double Share, double? MeanEdge, int Edged)
{
    // What its decided trades holding no comparison wait on and why some never will hold one, in words; none where every one
    // is compared or still to be.
    public string? NeverSaid { get; init; }
}

// From 22.18 a rule's finished trades as a breakout idea's record reads them: how many finished, the count its record
// needs, and once it holds that count the mean result in risks of those that made money, none where none did.
public sealed record PaperWinners(int Finished, int Needed, double? Average);

// The figures paper trading draws beside each account's walk, worked here as the walk is, so the read surface and the page
// work none of them out: an open trade's standing tonight, a closed trade's ending, the stocks not bought, a rule's trades
// against its variants', each test year, the chance a rule picking at random would do as well, and a record's progress.
// see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
// see: A rule's scorecard draws its test years and its record since it went live as two halves, and never adds them together
public static partial class PaperAccount
{
    public const string NearTarget = "near its target";

    public const string NearStop = "near its stop";

    public const string OnTrack = "on track";

    public const string OpenedUnderStop = "opened under its stop";

    public const string OpenedOverTarget = "opened over its target";

    public const string ReachedTarget = "reached its target";

    public const string UnderStop = "closed under its stop";

    public const string UnderTrail = "closed under its trailing stop";

    // A book's trade that ended on the stop its exit placed, as its ending is kept.
    public const string BookUnderStop = TradeEndings.BookOpening + EquityBrief.Core.Families.RuleWording.TakeProfit.UnderItsStop;

    public const string TimeLimit = "reached its time limit";

    public const string TimeExit = "sold at its time exit";

    // A trade its rule sold on a reading of its own, no price: the dip's on its stock's bounce.
    public const string OnItsSignal = "sold on its own exit signal";

    // A trade sold over its stop where nothing stored says which exit sold it.
    public const string OverItsStop = "sold on an exit of its own";

    public const string NoResult = "ended with no result read";

    public const string TargetReached = "target reached";

    public const string TimeRanOut = "time ran out";

    public const string SignalFired = "its own exit signal fired";

    // Why a trade's exit fired, read off the close it fired on as `Ending` reads a sale, for a trade the next open has yet to sell;
    // from the operator's answers of 2026-11-28, item 4, a trailing trade's close above its first stop fired on its trailing
    // stop, never on a time limit.
    // see: Every count of trades names its group and one function works the four groups
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    public static string WhyFired(decimal? close, decimal? target, decimal? stop, decimal? trail, int? held, int? cap) =>
        trail is null && target is { } goal && close >= goal ? TargetReached
            : close is { } read && stop is { } floor && read < floor ? UnderStop
            : trail is not null ? UnderTrail
            : held is { } kept && cap is { } limit && kept >= limit ? TimeRanOut
            : close is null ? UnderStop
            : SignalFired;

    // How a trade with a target and no trail ended, read off the close its exit fired on: at or over its target, under its stop, or
    // at its time limit; none where that close says none of them.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    public static string? EndedAs(decimal close, decimal? target, decimal? stop, int? held, int? cap) =>
        target is { } goal && close >= goal ? ReachedTarget
            : stop is { } floor && close < floor ? UnderStop
            : held is { } kept && cap is { } limit && kept >= limit ? TimeLimit
            : null;

    // A trade whose exit fired by the night and whose sale the next open has not made: why it sells, none for any other.
    public static string? Selling(PaperTrade trade, DateOnly night, Func<string, DateOnly, decimal?> close) =>
        trade.FiredOn is not { } fired || fired > night || (trade.Ended is { } end && end <= night)
            ? null
            : trade.FiredWhy ?? WhyFired(close(trade.Ticker, fired), trade.Target, trade.Stop, trade.Trail, ExchangeClosures.SessionsUntil(trade.ListedOn, fired), trade.Cap);

    public const string Waiting = "waits on the next session's open";

    public const string Better = "Better";

    public const string Worse = "Worse";

    public const string Even = "Even";

    public const string NoTrades = "No trades";

    public const string EasilyLuck = "Easily luck";

    public const string MaybeLuck = "Maybe luck";

    public const string Real = "Real";

    // The scale an adjusted p is placed on: from one down to the level a run is held to, from there to the bar, and from
    // the bar to a ten-thousandth, each zone read on a log scale and drawn at these shares of the whole.
    public const double EasilyShare = 0.6;

    public const double MaybeShare = 0.3;

    const double Floor = 0.0001;

    // The one in so many a rule's result must be rarer than to count as real: the bar's reciprocal.
    public static int RealOneIn => (int)Math.Round(1 / LoopGate.Bar);

    // A trailing trade's stop as a night raised it: its first stop raised under its fill and each close from its fill's session
    // to the night by its trail, at the trade's own scale, and never lowered, as the walk trails it from the fill; its own stop for any other, and its first where the close it was
    // marked from is not read. Where the closes as traded are given, each close is read as it traded on the shares the trade is
    // marked on, so a later dividend lowers no close it was raised under, as the night's walk reads it.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    // see: A live order, stop or take-profit is compared with the session's prices as they traded, a split alone moving it
    public static decimal? RaisedStop(PaperTrade trade, DateOnly night, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?>? traded = null)
    {
        var then = trade.MarkedAt;

        // A part's sale raised the stop on the rest to the buy, and no close under it lowers it again.
        var placed = IsABooks(trade) ? trade.Stop : trade.StandsAt ?? (PartSales.Raised(trade, night) ? Math.Max(trade.Stop!.Value, trade.Buy) : trade.Stop);

        if (trade.Trail is not { } trail || placed is not { } first || then <= 0m)
        {
            return placed;
        }

        var scale = trade.Buy / then;

        return ClosesSinceListing(trade, sessions, close, traded)
            .Where(one => one.Session >= trade.Bought && one.Session <= night)
            .Aggregate(night >= trade.Bought ? Math.Max(first, trade.Buy - trail) : first, (floor, at) => Math.Max(floor, (at.Close * scale) - trail));
    }

    // A trade's stock's closes from its listing night on, as stored; or, where the closes as traded are given, as they traded on
    // the newest session's shares, the shares its mark is read on.
    static IEnumerable<(DateOnly Session, decimal Close)> ClosesSinceListing(PaperTrade trade, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, Func<string, DateOnly, decimal?>? traded)
    {
        (DateOnly Session, decimal Close, decimal? Traded)[] held = [.. sessions
            .Where(session => session >= trade.ListedOn)
            .Select(session => (Session: session, Close: close(trade.Ticker, session), Traded: traded?.Invoke(trade.Ticker, session)))
            .Where(one => one.Close is > 0m)
            .Select(one => (one.Session, one.Close!.Value, one.Traded))];

        if (traded is null)
        {
            return held.Select(one => (one.Session, one.Close));
        }

        var multipliers = AsTraded.Multipliers([.. held.Select(one => (Statistic.FromPrice(one.Close), one.Traded is { } at ? Statistic.FromPrice(at) : 0))]);

        return held.Select((one, at) => (one.Session, Statistic.ToPrice(Statistic.FromPrice(one.Close) * multipliers[at])));
    }

    // An open trade on the night, marked from its own buy, so a split moves nothing:
    // its stop tonight the plan's, a trailing plan's raised to the highest close since its listing night less the distance
    // it trails and never lowered; its result so far per $1 its own plan risked and as a fraction of its buy; the
    // trading days it has been held, its buy's own session the first, as the walk counts its time limit from its fill, so an
    // order that waited counts none of the days it waited; and its standing. A holding's is the words handed in. A trade whose fill opened past
    // its stop or its target says so; one whose close tonight stands under its stop, the buy's own session's close among them,
    // closed under it and sells at the next open, as the walk sells it once that open is stored; otherwise it is near its
    // target or near its stop within one typical move of either at the trade's own scale, the nearer where both are and the
    // stop on a tie, and on track where neither is; and not read tonight where its close or its typical move is not.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public static PaperPosition Position(PaperTrade trade, DateOnly night, IReadOnlyList<DateOnly> sessions, Func<string, DateOnly, decimal?> close, double? typicalMove, string? holding = null, Func<string, DateOnly, decimal?>? traded = null, long? shares = null)
    {
        var held = HeldDays(trade.Bought, night);
        var book = trade.Stop is null;
        var shut = close(trade.Ticker, night);
        var then = trade.MarkedAt;

        if (shut is not { } now || then <= 0m)
        {
            return new PaperPosition(shut, null, trade.Stop, null, null, held, book ? holding ?? HeavyweightStandings.NotRead : HeavyweightStandings.NotRead);
        }

        var scale = trade.Buy / then;
        var price = now * scale;
        var stop = RaisedStop(trade, night, sessions, close, traded);
        // A trade that sold part of itself counts that part at the price it sold at, by the whole shares it sold where the
        // account's shares are known.
        // see: A part of a trade sold while the rest is held is cash in its account from its sale, and the rest alone is what the account holds
        var blended = shares is { } whole ? PartSales.Blended(trade, night, price, whole) : PartSales.Blended(trade, night, price);
        var risks = PerDollar(trade.Buy, trade.FirstStop ?? trade.Stop, blended);
        var standing = book
            ? holding ?? HeavyweightStandings.NotRead
            : trade.Past == FillPast.Stop ? OpenedUnderStop
            : trade.Past == FillPast.Target ? OpenedOverTarget
            : stop is { } under && price < under ? ClosedUnder(trade.Trail is not null && trade.Stop is { } own && price >= own ? UnderTrail : UnderStop, night)
            : Standing(price, stop, trade.Target, typicalMove is { } move ? move * Statistic.FromRatio(scale) : null);

        return new PaperPosition(now, price, stop, risks, Statistic.FromRatio((blended == price ? now / then : blended / trade.Buy) - 1m), held, standing);
    }

    // A trade's result per $1 risked at a price, the one figure every page draws for it open or sold: its move from its buy over
    // the risk its own plan put up, its buy less its stop; none for a holding or a stop at or over its buy.
    // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
    public static double? PerDollar(decimal? buy, decimal? stop, decimal? at) =>
        buy is { } paid && stop is { } level && at is { } price && paid > level ? Statistic.FromRatio((price - paid) / (paid - level)) : null;

    // The trading days a trade bought on a session has been held by the night, that session the first, as the walk counts
    // its time limit from its fill; none where the calendar does not reach the span or the night comes before the buy.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    public static int? HeldDays(DateOnly bought, DateOnly night) =>
        night < bought ? null : ExchangeClosures.SessionsUntil(bought, night) is { } after ? after + 1 : null;

    // An open trade whose close on the night stands under its stop: the stop it closed under, the night, and that it sells at
    // the next open.
    public const string SellsAtTheNextOpen = "sells at the next open";

    public static string ClosedUnder(string under, DateOnly night) =>
        FormattableString.Invariant($"{under} on {night:d MMM}; {SellsAtTheNextOpen}");

    public static bool IsClosedUnder(string? standing) =>
        standing is not null && standing.EndsWith(SellsAtTheNextOpen, StringComparison.Ordinal) && (standing.StartsWith(UnderStop, StringComparison.Ordinal) || standing.StartsWith(UnderTrail, StringComparison.Ordinal));

    // Near its stop or its target within one typical move, the nearer where both are and the stop on a tie; on track where
    // neither is; not read where no typical move is.
    static string Standing(decimal price, decimal? stop, decimal? target, double? move)
    {
        if (move is not > 0)
        {
            return HeavyweightStandings.NotRead;
        }

        var toStop = Distances.InTypicalDays(price, stop, move);
        var toTarget = Distances.InTypicalDays(price, target, move);

        return toStop is <= 1 && (toTarget is not <= 1 || toStop <= toTarget) ? NearStop
            : toTarget is <= 1 ? NearTarget
            : OnTrack;
    }

    // A trade that ended: its sale and its result in risks, a holding's in its fraction alone; how it ended, a holding's
    // the reason its book sold it, a page list's trade the words its stored outcome reads as, handed in, and otherwise why
    // the walk that ended it sold it there, its own exit replayed over its closes to the session it ended; where its closes
    // do not reach that session, read off where it was sold as the walks sell, at or over its target reached it, under its
    // stop under its stop, a trailing plan's under its trailing stop; the sessions from its listing night to its end; its edge;
    // and from the operator's answers of 2026-11-28, item 4, a trailing trade sold above its first stop, or whose stop the night
    // stored before its sale fired stood above its first, sold on its trailing stop and never its time limit, with that stop.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    public static PaperEnded Ended(PaperTrade trade, double? result, IReadOnlyList<DateOnly>? sessions = null, Func<string, DateOnly, decimal?>? close = null, decimal? raised = null)
    {
        var held = trade.Ended is { } end ? ExchangeClosures.SessionsUntil(trade.ListedOn, end) : null;
        var book = trade.Stop is null;
        double? fraction = trade.Sale is { } sale && trade.Buy > 0m ? Statistic.FromRatio((sale / trade.Buy) - 1m) : book ? result : null;
        var ending = Ending(trade, trade.FiredOn is { } fired ? ExchangeClosures.SessionsUntil(trade.ListedOn, fired) : held, Replayed(trade, sessions, close), raised);

        // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
        return new PaperEnded(trade.Sale, book ? null : PerDollar(trade.Buy, trade.FirstStop ?? trade.Stop, trade.Sale) ?? result, fraction, ending, held, trade.Edge, ending == UnderTrail ? raised : null)
        {
            Uncompared = trade.Edge is null ? trade.Uncompared : null,
            Stop = ending is UnderStop or BookUnderStop ? StopAtSale(trade) : null,
        };
    }

    // Whether a trade is a book's, whether it is read as its book keeps it or drawn with the stop its book sells it at.
    static bool IsABooks(PaperTrade trade) => trade.Stop is null || trade.BookHoldings is not null;

    // The stop a trade stood at when it sold: its plan's, raised to its buy once half had sold, or a book's as its holding keeps it.
    public static decimal? StopAtSale(PaperTrade trade) =>
        IsABooks(trade) ? trade.ExitStop ?? trade.Stop
        : PartSales.Of(trade).Any(part => part.Raises) ? Math.Max(trade.Stop!.Value, trade.Buy)
        : trade.Stop;

    // The stop an open trade stands at tonight: its trailing price where that has risen over the stop it was placed with, its buy
    // once a part's sale raised it there, or its plan's.
    // see: A pick selling half and trailing gives up on its trailing price from its buy, and every page draws the stop it stands at
    public static decimal? StopNow(PaperTrade trade) => trade.StandsAt ?? StopAtSale(trade);

    // The money an open trade's account loses if the shares it still holds sell at the stop it stands at; none where that stop is
    // at its buy or over it, where no such sale loses, and for a trade with no stop.
    public static decimal? AtRisk(PaperTrade trade, long shares) =>
        trade.Stop is not null && StopNow(trade) is { } stop && stop < trade.Buy ? PartSales.Left(trade, shares, DateOnly.MaxValue) * (trade.Buy - stop) : null;

    // Whether a trailing trade sold on its trailing stop: above its first stop, or under a stop a night stored above its first.
    public static bool SoldOnItsTrail(PaperTrade trade, decimal? raised) =>
        trade.Trail is not null && trade.Stop is { } first && trade.Sale is { } sale && (sale > first || raised > first);

    static string Ending(PaperTrade trade, int? held, string? replayed, decimal? raised) =>
        IsABooks(trade) ? trade.Outcome is { } reason ? TradeEndings.BookOpening + reason : "sold"
            : trade.Outcome is { } said ? said
            : trade.Sale is not { } sale ? NoResult
            : SoldOnItsTrail(trade, raised) && replayed is null or TimeLimit ? UnderTrail
            : replayed is { } walked ? walked
            : trade.Trail is null && trade.Target is { } target && sale >= target ? ReachedTarget
            : trade.Stop is { } stop && sale < stop ? UnderStop
            : trade.Trail is not null ? UnderTrail
            : held is { } kept && trade.Cap is { } cap && kept >= cap ? TimeLimit
            : trade.Stop is { } own && sale > own ? OverItsStop
            : UnderStop;

    // Why the walk that ended a swing trade sold it where it did: the exit it is walked under, its rule's own or the
    // menu's its table names, replayed over its stock's closes from its listing night to the session whose close fired it, the
    // one before the open it sold at, at the trade's own scale as its position is marked; none where a close or a session is
    // missing, or where the replay does not end on that session, so the closes the store holds now do not reproduce its end.
    // see: Every take-profit and stop sells at the next open after a close past it, and every page says so
    static string? Replayed(PaperTrade trade, IReadOnlyList<DateOnly>? sessions, Func<string, DateOnly, decimal?>? close)
    {
        var then = trade.MarkedAt;

        if (sessions is null || close is null || trade.Stop is not { } stop || trade.Ended is not { } end || trade.Cap is not { } cap || then <= 0m)
        {
            return null;
        }

        var last = trade.FiredOn is { } fired && fired < end ? fired : end;
        var after = sessions.Where(session => session > trade.ListedOn && session <= last).ToArray();

        if (after.Length == 0 || after.Length != ExchangeClosures.SessionsUntil(trade.ListedOn, last))
        {
            return null;
        }

        var scale = trade.Buy / then;
        var entry = trade.Planned ?? trade.Buy;
        var closes = new double[after.Length + 1];

        closes[0] = Statistic.FromPrice(entry);

        for (var at = 0; at < after.Length; at++)
        {
            if (close(trade.Ticker, after[at]) is not { } stored)
            {
                return null;
            }

            closes[at + 1] = Statistic.FromPrice(stored * scale);
        }

        var anchor = new SetupAnchor(
            trade.ListedOn,
            closes[0],
            Statistic.FromPrice(stop),
            trade.Target is { } target ? Statistic.FromPrice(target) : null,
            trade.Trail is { } trail ? Statistic.FromPrice(trail) : null,
            cap,
            trade.RiskMoves);
        // From 21.18 a trade the target standing as a sell order sold was sold at the target or at a session's open above
        // it, which its sale says; any other end of it is the plan's own, which its closes replay.
        var choice = ExitMenu.Of(trade.Exit ?? 0);

        if (choice is { Kind: ExitKind.Standing })
        {
            if (trade.Target is { } aimed && trade.Sale is { } sold && sold >= aimed)
            {
                return ReachedTarget;
            }

            choice = null;
        }

        var outcome = ExitMenu.Replay(closes, 0, anchor, trade.RiskMoves is > 0 ? anchor.Risk / trade.RiskMoves.Value : 0, choice);

        return outcome.Sessions != after.Length ? null : outcome.End switch
        {
            SetupEnds.Target => ReachedTarget,
            SetupEnds.Stop => UnderStop,
            SetupEnds.Trail => UnderTrail,
            SetupEnds.Time => TimeExit,
            SetupEnds.Cap => TimeLimit,
            _ => null,
        };
    }

    // The listed stocks the accounts given did not buy: those each walk skipped, each for the reason the walk gave, and
    // those no fill bought, waiting on their next session's open or holding none for the reason stored; a reason at a time,
    // the most held first and then by its words, each reason's stocks newest listing first.
    public static PaperNotBought NotBought(IReadOnlyList<(PaperWalk? Walk, IReadOnlyList<(string Ticker, DateOnly Listed, string Why)> Unfilled)> accounts) =>
        new(
        [
            .. accounts
                .SelectMany(account => (account.Walk?.Trades ?? [])
                    .Where(one => one.Skipped is not null)
                    .Select(one => (one.Trade.Ticker, Listed: one.Trade.ListedOn, Why: one.Skipped!))
                    .Concat(account.Unfilled))
                .GroupBy(one => one.Why, StringComparer.Ordinal)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new PaperUnbought(group.Key, [.. group.OrderByDescending(one => one.Listed).ThenBy(one => one.Ticker, StringComparer.Ordinal).Select(one => (one.Ticker, one.Listed))])),
        ]);

    // From the 19.4 correction of 2026-11-07 one account's stocks not bought, named by its family: those its walk skipped
    // and those no fill bought, as the line reads them, less every stock the account holds open on the night, which it bought
    // and still holds whatever a later listing of it did.
    // see: Each table and line of what the system bought names the account it walks, and draws no stock that account holds as not bought
    // From the 19.10 correction of 2026-11-07 a listing waiting on its next session's open is to buy and not a stock not
    // bought: it stands apart, none the account holds, each named with the other live accounts holding it open.
    // see: A listing waiting on its next session's open is drawn as to buy in its own account and never as not bought, nor where that account holds it
    public static PaperAccountUnbought UnboughtBy(string family, PaperWalk? walk, IReadOnlyList<(string Ticker, DateOnly Listed, string Why)> unfilled, DateOnly night, IReadOnlyDictionary<string, IReadOnlyList<string>>? heldElsewhere = null)
    {
        var held = HeldOpen(walk, night);
        var listed = NotBought([(walk, [.. unfilled.Where(one => one.Why != Waiting)])]);

        return new PaperAccountUnbought(
            family,
            new PaperNotBought(
            [
                .. listed.Reasons
                    .Select(reason => reason with { Stocks = [.. reason.Stocks.Where(stock => !held.Contains(stock.Ticker))] })
                    .Where(reason => reason.Stocks.Count > 0)
                    .OrderByDescending(reason => reason.Stocks.Count)
                    .ThenBy(reason => reason.Why, StringComparer.Ordinal),
            ]))
        {
            Waiting =
            [
                .. unfilled
                    .Where(one => one.Why == Waiting && !held.Contains(one.Ticker))
                    .OrderByDescending(one => one.Listed)
                    .ThenBy(one => one.Ticker, StringComparer.Ordinal)
                    .Select(one => (one.Ticker, one.Listed, heldElsewhere?.GetValueOrDefault(one.Ticker) ?? (IReadOnlyList<string>)[])),
            ],
        };
    }

    // The stocks an account's walk holds open on the night.
    public static IReadOnlySet<string> HeldOpen(PaperWalk? walk, DateOnly night) =>
        (walk?.Trades ?? [])
            .Where(one => one.Skipped is null && one.Trade.Bought <= night && (one.Trade.Ended is null || one.Trade.Ended > night))
            .Select(one => one.Trade.Ticker)
            .ToHashSet(StringComparer.Ordinal);

    // A rule's trades against others': those another took in the same stock off the same night are shared, and the rest
    // are its alone.
    public static PaperOverlap Overlap(IReadOnlyList<PaperTrade> own, IReadOnlyList<PaperTrade> others)
    {
        var theirs = others.Select(trade => (trade.Ticker, trade.ListedOn)).ToHashSet();
        var shared = own.Count(trade => theirs.Contains((trade.Ticker, trade.ListedOn)));

        return new PaperOverlap(own.Count, shared, own.Count - shared);
    }

    // The accounts holding the stock open on the night, of those named, in their order.
    public static IReadOnlyList<string> HeldBy(string ticker, DateOnly night, IReadOnlyList<(string Name, IReadOnlyList<PaperTrade> Trades)> accounts) =>
    [
        .. accounts
            .Where(account => account.Trades.Any(trade => trade.Ticker == ticker && trade.Bought <= night && (trade.Ended is null || trade.Ended > night)))
            .Select(account => account.Name),
    ];

    // A test year: better where its total stood above what it was read against's, worse where under, even where level and
    // no trades where it holds none; its edge the difference over its own units.
    public static PaperYear Year(int year, bool complete, int units, double total, double compared) =>
        new(
            year,
            complete,
            units == 0 ? NoTrades : total > compared ? Better : total < compared ? Worse : Even,
            units > 0 ? (total - compared) / units : null,
            units);

    // An adjusted p as the scorecard reads it: easily luck at the level a run is held to or over, maybe luck between the bar
    // and that level, real at or under the bar; in words about so many times in a hundred, and under one in a hundred about
    // one in so many; and its place on the scale, each zone read on a log scale over its own span.
    public static PaperLuck Luck(double adjusted)
    {
        var p = Math.Max(adjusted, double.Epsilon);
        var zone = p >= LoopGate.Level ? EasilyLuck : p > LoopGate.Bar ? MaybeLuck : Real;
        var hundred = (int)Math.Round(p * 100, MidpointRounding.AwayFromZero);
        var words = p >= 0.01
            ? FormattableString.Invariant($"about {hundred} {(hundred == 1 ? "time" : "times")} in 100")
            : FormattableString.Invariant($"about 1 in {Math.Round(1 / p, MidpointRounding.AwayFromZero):#,0}");

        static double Along(double p, double from, double to) =>
            Math.Clamp((Math.Log10(from) - Math.Log10(p)) / (Math.Log10(from) - Math.Log10(to)), 0, 1);

        var place = zone == EasilyLuck ? EasilyShare * Along(p, 1, LoopGate.Level)
            : zone == MaybeLuck ? EasilyShare + (MaybeShare * Along(p, LoopGate.Level, LoopGate.Bar))
            : EasilyShare + MaybeShare + ((1 - EasilyShare - MaybeShare) * Along(Math.Max(p, Floor), LoopGate.Bar, Floor));

        return new PaperLuck(zone, words, place);
    }

    // A record's progress: a swing rule's decided trades against the count the test judges a family on, a book's months
    // since its start against its count of months; the share of the count held, never past the whole; and the mean edge of
    // its decided trades holding one.
    public static PaperProgress Progress(bool book, IReadOnlyList<PaperTrade> trades, DateOnly? since, DateOnly night)
    {
        var counted = book ? since is { } from ? RuleVerdict.MonthsBetween(from, night) : 0 : trades.Count(trade => trade.Ended is not null);
        var needed = book ? LoopScreens.BookMonths : LoopScreens.SwingTrades;
        double[] edges = [.. trades.Where(trade => trade.Ended is not null && trade.Edge is not null).Select(trade => trade.Edge!.Value)];

        var compared = EquityBrief.Core.Paper.ComparedCount.Of([.. trades.Where(trade => trade.Ended is not null).Select(trade => (trade.Edge, trade.Uncompared))]);

        return new PaperProgress(counted, needed, Math.Min(1.0, counted * 1.0 / needed), edges.Length > 0 ? edges.Average() : null, edges.Length)
        {
            NeverSaid = compared.Never.Count == 0 ? null : string.Join(", ", compared.Rest()),
        };
    }

    // From 22.18 a rule's winning trades as its record reads them: its finished trades, counted as its progress counts them,
    // against the count a verdict needs, and the mean result of those that made money only once it holds that count.
    // see: A plan selling on a rising give-up price draws that price and the price at which it can no longer lose, and no card says it has no fixed target
    public static PaperWinners Winners(IReadOnlyList<(PaperTrade Trade, double? Result)> trades)
    {
        var finished = trades.Where(one => one.Trade.Ended is not null).ToArray();
        double[] won = [.. finished.Where(one => one.Result is > 0).Select(one => one.Result!.Value)];

        return new PaperWinners(finished.Length, LoopScreens.SwingTrades, finished.Length >= LoopScreens.SwingTrades && won.Length > 0 ? won.Average() : null);
    }

    // An account's trades its walk bought: those open on the night, and those ended that its results count.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    public static (int Open, int Closed) Held(PaperWalk walk, DateOnly night) =>
        (walk.Trades.Count(one => one.Skipped is null && (one.Trade.Ended is null || one.Trade.Ended > night)),
         walk.Trades.Count(one => one.Skipped is null && !one.LeftOut && one.Trade.Ended is { } end && end <= night));

    // The trades a rule's results count: every one it lists but those its account's walk bought while it held the stock. The
    // count toward a verdict, the mean results and the progress bars all read this list.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    public static IReadOnlyList<(PaperTrade Trade, double? Result)> InResults(IReadOnlyList<(PaperTrade Trade, double? Result)> trades, PaperWalk? walk)
    {
        HashSet<PaperTrade> left = [.. (walk?.Trades ?? []).Where(one => one.LeftOut).Select(one => one.Trade)];

        return left.Count == 0 ? trades : [.. trades.Where(one => !left.Contains(one.Trade))];
    }
}
