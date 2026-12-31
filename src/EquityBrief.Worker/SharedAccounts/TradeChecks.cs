using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Readings;
using EquityBrief.Core.Verdicts;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Loop;
using EquityBrief.Worker.Verdicts;

namespace EquityBrief.Worker.SharedAccounts;

// One setting of a check: what its column says, what it asks of an order, and how many parts its strategies' reshuffle is bought in.
public sealed record TradeSetting(string Words, SharedChecks Checks, int Parts = 1);

// One of the checks an index's shared account is walked under: what it is and what it does in plain words, its settings, the strategies
// whose reshuffle it buys in parts, and the first year it is judged from, the years before it choosing.
public sealed record TradeCheck(string Heading, string Does, IReadOnlyList<TradeSetting> Settings, IReadOnlyList<string> InParts, int JudgedFrom);

// A count of trades and what they made or lost together.
public sealed record TradeSum(int Trades, decimal Dollars)
{
    public static TradeSum Of(IEnumerable<decimal> made) => made.ToArray() is var each ? new TradeSum(each.Length, each.Sum()) : new TradeSum(0, 0m);
}

// One column of a check's table over one span: what its runs came to, how far their middle stands from the middle of today's rule's, and
// how many of them ended above today's rule in the same run, which is what it is judged by. Then one run, its cash handed out as the
// paper account does, which says how: its account, what it ended with against today's rule, the trades today's rule made that the check
// refused, those that lost and those that gained, or for a reshuffle in parts its losing and its winning holdings made better and made
// worse; what everything else came to; and how often luck alone would move that account by as much.
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public sealed record TradeColumn(
    string Words,
    SharedRuns Runs,
    decimal MiddleAgainst,
    int RunsAbove,
    SharedFigures Figures,
    decimal Against,
    TradeSum? LossesAvoided,
    TradeSum? GainsMissed,
    IReadOnlyList<TradeSum>? Moved,
    decimal Else)
{
    public double? Luck { get; init; }

    public int Blocks { get; init; }
}

// One span of a check's table: its sessions, today's rule first and then each setting, and the index's fund over them.
public sealed record TradeSpan(bool Judged, DateOnly From, DateOnly To, IReadOnlyList<TradeColumn> Columns, decimal FundEnd, double? FundGainAYear, VerdictFall? FundFall);

// A check worked: the setting the earlier years chose, none where today's rule did best on them or they held no trade it could move;
// its two spans; and how many of today's trades from the judged years it could not read.
public sealed record TradeTable(TradeCheck Check, int? Chosen, bool NothingToChooseOn, IReadOnlyList<TradeSpan> Spans, int Unread, int Read);

public sealed record TradeResult(string Index, string Fund, DateOnly Through, string Way, int Settings, IReadOnlyList<TradeTable> Tables, IReadOnlyList<string> Faults);

// The four checks of a trade walked over an index's shared account from its file of picks, reading nothing else. Each setting is chosen
// on the years before the ones it is judged on, by the middle of its runs against the middle of the same runs under today's rule.
// see: Four trade checks are tested on the shared accounts at three settings each at most, and none goes live without the operator's yes
// see: Each of the four trade checks is read at the price paid and lets through a trade it cannot read
// see: A test of an account is judged by the middle of at least 100 runs and never by one
public static class TradeChecks
{
    const decimal Cent = 0.01m;

    // An industry's name however its schedule spells it: the schedules write one heading with three dashes, in capitals or not, and the
    // real estate trusts with their initials after them or without, and two stocks of it are of one industry whichever theirs has.
    public static string OneName(string industry)
    {
        var letters = string.Concat(industry.Where(char.IsAsciiLetter)).ToUpperInvariant();

        return letters.EndsWith("TRUSTSREITS", StringComparison.Ordinal) ? letters[..^"REITS".Length] : letters;
    }

    static readonly string[] Reshuffled = [HeavyweightRule.Name, QualityRule.Name];

    // The checks put to an index's account. On the S&P 500 each monthly strategy's reshuffle is a table of its own, since Sector
    // heavyweights holds no trade there before October 2018 and is chosen to 2022 and judged from 2023.
    public static IReadOnlyList<TradeCheck> Of(string index)
    {
        static TradeSetting Least(double times) => new(FormattableString.Invariant($"At least {times:0.#} times"), new SharedChecks(LeastReward: times));
        static TradeSetting Under(double moves) => new(FormattableString.Invariant($"No more than {moves:0.#} under"), new SharedChecks(MostUnder: moves));
        static TradeSetting Most(decimal share) => new(FormattableString.Invariant($"At most {share * 100:0}%"), new SharedChecks(MostInOneIndustry: share));
        static TradeSetting In(int parts) => new(FormattableString.Invariant($"In {parts} parts"), new SharedChecks(), parts);
        var heavyweights = RuleTests.BookChosenFrom(HeavyweightRule.Name, index) == RuleTests.HeavyweightsChosenFromDay ? RuleTests.HeavyweightsJudgedFrom : LongLedger.StandingFrom.Year;

        TradeCheck Parts(IReadOnlyList<string> families, int from) => new(
            "Buy the monthly reshuffle in parts" + (families.Count == 1 ? $", {StrategyNames.Of(families[0])}" : string.Empty),
            $"{string.Join(" and ", families.Select(StrategyNames.Of))} {(families.Count == 1 ? "buys" : "buy")} each month's stocks in 2 or 4 equal parts, a week apart. Each part waits in its own price range and has its own stop and take-profit.",
            [In(2), In(4)],
            families,
            from);

        return
        [
            new(
                "Skip a trade with less to gain than to lose",
                "At the price paid, the gain to the first take-profit is set against the loss to the stop. A trade that gains too little is not bought.",
                [Least(1), Least(1.5), Least(2)],
                [],
                LongLedger.StandingFrom.Year),
            new(
                "Don't buy at a bad price at the open",
                "A stock can open far under the price its order states, often on bad news. A trade opening more than this many typical daily moves under it is not bought.",
                [Under(0.5), Under(1), Under(2)],
                [],
                LongLedger.StandingFrom.Year),
            new(
                "Limit how much goes into one industry",
                "A buy that would take one industry past this share of the account is not made.",
                [Most(0.10m), Most(0.20m), Most(0.30m)],
                [],
                LongLedger.StandingFrom.Year),
            .. heavyweights == LongLedger.StandingFrom.Year
                ? [Parts(Reshuffled, LongLedger.StandingFrom.Year)]
                : new[] { Parts([QualityRule.Name], LongLedger.StandingFrom.Year), Parts([HeavyweightRule.Name], heavyweights) },
        ];
    }

    // One walk of a column: its half, its orders and what they are put to.
    sealed record Walked(SharedResults.Laid Laid, IReadOnlyList<SharedOrder> Orders, IReadOnlyList<DateOnly> Sessions, SharedChecks Checks, SharedWalk Walk);

    public static TradeResult Worked(SharedPicks picks, SharedResult shared, IReadOnlyList<TradeCheck> checks, Action<string> progress)
    {
        var way = Enum.Parse<SharedCash>(shared.Chosen);
        var faults = new List<string>();
        var (early, late) = (new SharedResults.Laid(picks, VerdictHalf.Long).Read(), new SharedResults.Laid(picks, VerdictHalf.Recent).Read());
        string? IndustryOn(string ticker, DateOnly day) => picks.Industries?.GetValueOrDefault(ticker) is { } stood && IndustryAsItStood.On(stood, day) is { } industry ? OneName(industry) : null;

        if (picks.Industries is null)
        {
            faults.Add("the picks kept hold no stock's industry as it stood, so the limit on one industry was not walked");
        }

        // The orders and sessions of one span: the years to 2018 or those from 2019, cut where the judged years begin later.
        (SharedResults.Laid Laid, DateOnly From, DateOnly To) SpanOf(TradeCheck check, bool judged) =>
            judged ? (late, new DateOnly(check.JudgedFrom, 1, 1), DateOnly.MaxValue)
            : check.JudgedFrom > LongLedger.StandingFrom.Year ? (late, LongLedger.StandingFrom, new DateOnly(check.JudgedFrom - 1, 12, 31))
            : (early, DateOnly.MinValue, DateOnly.MaxValue);

        Walked Walk(TradeCheck check, TradeSetting setting, bool judged)
        {
            var (laid, from, to) = SpanOf(check, judged);
            SharedOrder[] orders = [.. (check.InParts.Count > 0 ? laid.InParts(setting.Parts, check.InParts) : laid.Orders).Where(order => from <= laid.Sessions[0] || (order.ChosenOn ?? order.Trade.ListedOn) >= from)];
            DateOnly[] sessions = [.. laid.Sessions.Where(session => session >= from && session <= to)];
            var asked = setting.Checks with { IndustryOn = IndustryOn };

            return new Walked(laid, orders, sessions, asked, laid.Walk(way, orders, sessions, checks: asked));
        }

        var today = new TradeSetting("Today's rule", new SharedChecks());
        var tables = new List<TradeTable>();
        var leads = new List<IReadOnlyList<(int Listed, double Lead)>>();
        var calendar = picks.Calendar.ToArray();

        IEnumerable<(int Listed, double Lead)> Leads(Walked walked, int sign) => walked.Walk.Bought
            .Where(one => walked.Laid.PickOf(one.Order).Lead is not null)
            .Select(one => (Array.BinarySearch(calendar, walked.Laid.PickOf(one.Order).Listed), sign * walked.Laid.PickOf(one.Order).Lead!.Value * one.Shares / Statistic.FromPrice(one.Worth)))
            .Where(unit => unit.Item1 >= 0);

        foreach (var check in checks)
        {
            var spans = new List<TradeSpan>();
            var walks = new Dictionary<(bool Judged, int Setting), Walked>();
            TradeSetting[] settings = [today, .. check.Settings];

            foreach (var judged in new[] { false, true })
            {
                for (var at = 0; at < settings.Length; at++)
                {
                    walks[(judged, at)] = Walk(check, settings[at], judged);
                }

                var own = walks[(judged, 0)];

                if (own.Sessions.Count == 0)
                {
                    continue;
                }

                // Today's rule walked through the check must be the account the shared account's own test ended with.
                if (check.JudgedFrom == LongLedger.StandingFrom.Year
                    && shared.Halves.FirstOrDefault(half => half.Half == (judged ? VerdictHalf.Recent : VerdictHalf.Long))?.Ways.FirstOrDefault(one => one.Way == shared.Chosen)?.Figures.End is { } known
                    && Math.Abs((own.Walk.Value ?? SharedResults.Account.Size) - known) >= Cent)
                {
                    faults.Add(FormattableString.Invariant($"{check.Heading}: today's rule ended with ${own.Walk.Value:N2} and the shared account's own test with ${known:N2}"));
                }

                var draws = settings.Select((setting, at) => walks[(judged, at)] is var walked
                    ? SharedDraws.Ends(seed => walked.Laid.Walk(SharedCash.Chance, walked.Orders, walked.Sessions, seed, walked.Checks).Value ?? SharedResults.Account.Size)
                    : []).ToArray();
                var fund = VerdictSums.FundValues(own.Sessions, [.. picks.FundCloses.Select(one => (one.Session, one.Close))], SharedResults.Account.Size);

                spans.Add(new TradeSpan(
                    judged,
                    own.Sessions[0],
                    own.Sessions[^1],
                    [.. settings.Select((setting, at) => ColumnOf(setting.Words, check.InParts.Count > 0, own, walks[(judged, at)], draws[0], draws[at]))],
                    fund.Count > 0 ? fund[^1].Value : 0m,
                    fund.Count > 0 ? SharedFigures.YearGain(own.Sessions, SharedResults.Account.Size, fund[^1].Value) : null,
                    VerdictArithmetic.WorstFall(fund)));
            }

            for (var at = 1; at < settings.Length; at++)
            {
                leads.Add([.. new[] { false, true }.SelectMany(judged => Leads(walks[(judged, at)], 1).Concat(Leads(walks[(judged, 0)], -1)))]);
            }

            var choosing = spans.FirstOrDefault(span => !span.Judged);
            var touched = walks[(false, 0)].Walk.Bought.Any() && (check.InParts.Count == 0 || walks[(false, 0)].Walk.Bought.Any(one => check.InParts.Contains(SharedPicks.Turns[one.Order.Strategy], StringComparer.Ordinal)));
            var best = choosing is null || !touched ? 0 : Enumerable.Range(0, settings.Length).MaxBy(at => (choosing.Columns[at].Runs.Middle, -at));
            var bought = walks[(true, 0)].Walk.Bought.ToArray();

            bool Reads(SharedOrder order) =>
                check.InParts.Count > 0 ? check.InParts.Contains(SharedPicks.Turns[order.Strategy], StringComparer.Ordinal)
                : check.Settings[0].Checks.LeastReward is not null ? order.Reward is not null
                : check.Settings[0].Checks.MostUnder is not null ? order.AtTheOpen
                : IndustryOn(order.Trade.Ticker, order.Trade.Bought) is not null;

            tables.Add(new TradeTable(check, best == 0 ? null : best, !touched, spans, bought.Count(one => !Reads(one.Order)), bought.Count(one => Reads(one.Order))));
            progress(FormattableString.Invariant($"{SharedAccountTest.Verb}: {picks.Index}, {check.Heading}: {check.Settings.Count} setting(s) walked"));
        }

        // How often luck alone would move the account by as much against today's rule, every setting of every check on the index counted.
        var chances = SharedLuck.Of(leads, calendar.Length - 1, picks.Strategies.Select(one => one.Cap).DefaultIfEmpty(0).Max());
        var counted = 0;

        for (var at = 0; at < tables.Count; at++)
        {
            var first = counted;

            counted += tables[at].Check.Settings.Count;
            tables[at] = tables[at] with
            {
                Spans = [.. tables[at].Spans.Select(span => span with
                {
                    Columns = [.. span.Columns.Select((column, own) => own == 0 ? column : column with { Luck = chances[first + own - 1].Chance, Blocks = chances[first + own - 1].Blocks })],
                })],
            };
        }

        return new TradeResult(picks.Index, picks.Fund, picks.Through, shared.Chosen, counted, tables, faults);
    }

    static TradeColumn ColumnOf(string words, bool inParts, Walked own, Walked walked, IReadOnlyList<decimal> ownDraws, IReadOnlyList<decimal> draws)
    {
        var figures = SharedFigures.Of(walked.Walk, SharedResults.Account.Size, walked.Laid.Close);
        var against = figures.End - (own.Walk.Value ?? SharedResults.Account.Size);
        var runs = SharedRuns.Of(draws);
        var (apart, above) = (runs.Middle - SharedRuns.Of(ownDraws).Middle, draws.Zip(ownDraws).Count(one => one.First > one.Second));

        if (ReferenceEquals(own, walked))
        {
            return new TradeColumn(words, runs, apart, above, figures, 0m, null, null, null, 0m);
        }

        var made = SharedFigures.MadeBy(own.Walk, own.Laid.Close);

        if (inParts)
        {
            // Each holding both accounts bought, its parts together, by what today's rule made of it.
            static (int, string, DateOnly) KeyOf(SharedOrder order) => (order.Strategy, order.Trade.Ticker, order.ChosenOn!.Value);

            var before = made.Where(one => one.Taken.Order.ChosenOn is not null).ToDictionary(one => KeyOf(one.Taken.Order), one => one.Made);
            var after = SharedFigures.MadeBy(walked.Walk, walked.Laid.Close).Where(one => one.Taken.Order.ChosenOn is not null).GroupBy(one => KeyOf(one.Taken.Order)).ToDictionary(one => one.Key, one => one.Sum(part => part.Made));
            var both = before.Where(one => after.ContainsKey(one.Key)).Select(one => (Made: one.Value, Moved: after[one.Key] - one.Value)).ToArray();
            TradeSum[] moved =
            [
                TradeSum.Of(both.Where(one => one.Made < 0m && one.Moved > 0m).Select(one => one.Moved)),
                TradeSum.Of(both.Where(one => one.Made < 0m && one.Moved < 0m).Select(one => one.Moved)),
                TradeSum.Of(both.Where(one => one.Made >= 0m && one.Moved > 0m).Select(one => one.Moved)),
                TradeSum.Of(both.Where(one => one.Made >= 0m && one.Moved < 0m).Select(one => one.Moved)),
            ];

            return new TradeColumn(words, runs, apart, above, figures, against, null, null, moved, against - moved.Sum(one => one.Dollars));
        }

        var refused = new HashSet<SharedOrder>(walked.Walk.Orders.Where(one => SharedChecks.Refused(one.Skipped)).Select(one => one.Order), ReferenceEqualityComparer.Instance);
        var stopped = made.Where(one => refused.Contains(one.Taken.Order)).Select(one => one.Made).ToArray();
        var (avoided, missed) = (TradeSum.Of(stopped.Where(one => one < 0m)), TradeSum.Of(stopped.Where(one => one >= 0m)));

        return new TradeColumn(words, runs, apart, above, figures, against, avoided, missed, null, against + avoided.Dollars + missed.Dollars);
    }
}
