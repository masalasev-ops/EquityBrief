using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Prices;
using EquityBrief.Web.App;

namespace EquityBrief.Api.Reading;

// What names an index's picker accounts: each prompt version's number, the prompt of the version it runs now, and that version's
// own name with the night it began.
public sealed record PickerAccountNames(IReadOnlyDictionary<string, int> Numbers, string? Prompt, string Running)
{
    public static PickerAccountNames None { get; } = new(new Dictionary<string, int>(), null, Core.Judge.PickerNames.Running);
}

// The AI stock picker's page as the store holds it, worked when the page is read: the judge's live picks walked into its account,
// the random accounts drawn from one seed over the same nights and members, the rules' accounts on the three indices given
// an equal share, the three indices' funds held, the scoreboard, whether it beats random so far, where it looked against the
// rules' picks, the newest night's cards, and a replayed night's record apart from the live one. From 24.24 it is worked for
// one index at a time: that index's picker version and its picks, the best quarter of the marked, its variant "a fixed 5"
// in an account of its own beside it, random picks from that index's members, that index's rules and that index's fund;
// a version from before 24.24, which picked across the three indices, drawn apart under its number on each.
// see: The AI stock picker's picks set none of Tonight's buys before the monthly run of 2027-02-06, and nothing else of the picker waits for that run
// see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5
public static class JudgeScreen
{
    // The seed the random accounts are drawn from, so the page draws the same band each time it is read.
    public const int RandomSeed = 20261120;

    // A pick or run of one index: that index's own version's alone. One made across the three indices before 24.24 is no
    // index's, and is drawn once in a region of its own.
    static bool Within(string? runIndex, string index) => string.Equals(runIndex, index, StringComparison.Ordinal);

    // The page's cards with each one's state from the one read of each order's state: the running version's picks under the
    // picker's account, the trained partner's under its own, and from 24.54 each earlier version's and the fixed 5's under the
    // page's own accounts the read names by their prompt version; each card's held trade read from the account's answer,
    // bought, sold, not bought by its reason, still waiting, or not recorded yet while the night writes. A card the read holds
    // no state for, the version that picked across the three indices before 24.24 and so is no index's, keeps what its own
    // account's walk drew.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public static JudgeView Stated(JudgeView view, OrderStatusBook book, string indexName)
    {
        var running = Core.Paper.OrderChanges.Picker + " on the " + indexName;
        var partner = Core.Paper.OrderChanges.PartnerWhoOn(indexName);

        JudgeCardView Of(JudgeCardView card, string who, DateOnly? night) =>
            (card.Night ?? night) is { } on && book.Of(who, card.Ticker, on) is { } status
                ? card with { Status = status, Held = HeldOf(card, status) }
                : card;

        JudgeVersionView? Version(JudgeVersionView? version, string who) =>
            version is null ? null : version with { Picks = [.. version.Picks.Select(card => Of(card, who, null))] };

        JudgeVersionView Own(JudgeVersionView version) =>
            version.Prompt is not { } prompt
                ? version
                : Version(version, version.Variant is null ? Core.Paper.OrderChanges.EarlierWho(prompt, indexName) : Core.Paper.OrderChanges.FixedFiveWho(prompt, indexName))!;

        // The night's picks read the account they were made in, an earlier version's its own.
        var made = view.PicksFrom?.Prompt is { } from ? Core.Paper.OrderChanges.EarlierWho(from, indexName) : running;

        return view with
        {
            Picks = [.. view.Picks.Select(card => Of(card, made, view.Shown ?? view.Night))],
            PicksFrom = view.PicksFrom is { } earlier ? Own(earlier) : null,
            Record = Version(view.Record, running),
            FixedFive = view.FixedFive is { } five ? Own(five) : null,
            Earlier = [.. view.Earlier.Select(Own)],
            Partner = Version(view.Partner, partner),
            OnPaper = [.. view.OnPaper.Select(paper => paper with { Account = Version(paper.Account, Core.Paper.OrderChanges.VersionWho(paper.Made, indexName)) })],
        };
    }

    // A card's held trade as the account's state answers it.
    static JudgeHeld? HeldOf(JudgeCardView card, OrderStatus status) => status switch
    {
        { Kind: OrderStatus.NotBought } => (card.Held ?? new JudgeHeld(status.On ?? card.Night ?? status.Listed, card.LastClose, null, null, null, null, null, null, null))
            with { Skipped = status.RawReason ?? status.Reason, Shares = null },
        { Kind: OrderStatus.Bought, BoughtOn: { } bought, Paid: { } paid } => (card.Held ?? new JudgeHeld(bought, paid, status.Stop, status.TakeProfit, null, null, null, null, null))
            with { Bought = bought, Paid = paid, Skipped = null, Ended = null, Sold = null, Result = null, Shares = status.Shares },
        { Kind: OrderStatus.Sold, BoughtOn: { } bought, Paid: { } paid, On: { } sold, SoldAt: { } sale } => (card.Held ?? new JudgeHeld(bought, paid, status.Stop, status.TakeProfit, null, sold, sale, null, null))
            with { Bought = bought, Paid = paid, Skipped = null, Ended = sold, Sold = sale, Shares = status.Shares },
        _ => null,
    };

    public static JudgeView Build(
        string within,
        IReadOnlyList<JudgeRunRow> runs,
        IReadOnlyList<JudgePickRow> picks,
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Session, double Open, double Close, double Low)>> bars,
        IReadOnlyDictionary<(string Ticker, DateOnly Night), double> typicals,
        IReadOnlyDictionary<DateOnly, IReadOnlyList<(string Index, string Ticker)>> everyMember,
        IReadOnlyList<(string Index, PaperWalk Walk)> rules,
        IReadOnlyList<(string Ticker, DateOnly Bought, double? Result)> ruleTrades,
        IReadOnlyList<Func<DateOnly, decimal?>> funds,
        AccountSettings settings,
        Func<string, DateOnly, decimal, decimal?> roundTrip,
        int draws = JudgeAccounts.RandomDraws,
        DateOnly? drawnNight = null,
        PickerVersionsRead? own = null,
        IReadOnlyList<PartnerPickRow>? partner = null,
        IReadOnlyDictionary<(string Index, DateOnly Night), IReadOnlyList<string>>? table = null,
        IReadOnlyDictionary<string, IReadOnlyList<double>>? splits = null,
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly On, decimal AShare)>>? dividends = null)
    {
        own ??= PickerVersionsRead.None;
        var everyPick = picks;
        var indexRuns = runs.Where(run => !run.Replayed && Within(run.Index, within)).ToArray();

        // From 24.14 the record counts the live picks of the newest judge version alone, from its first night; and from the
        // 24.14 correction of 2026-11-21 each version's picks are bought and walked to their exits in an account of their own,
        // numbered in the order the versions first ran, an earlier version's drawn apart under its number.
        // see: Each of the picker's picks names the three to five facts that decided it, and a pick naming none or one its sheet lacks is refused
        // see: Each picker version's picks are bought and walked in an account of its own, and the record counts the newest version's
        // From 24.33 a pick of a version standing past the index's running one, replaced or on paper, is kept out of the record
        // and read in its own version's figures.
        // see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
        var apartRuns = runs.Where(run => run.Standing is not (null or "running")).Select(run => run.RunId).ToHashSet(StringComparer.Ordinal);

        picks = [.. picks.Where(pick => !apartRuns.Contains(pick.RunId))];

        // The night an index's version that has not run picks first: the session after the newest night any version ran.
        var startsOn = runs.Where(run => !run.Replayed).Select(run => (DateOnly?)run.Session).Max() is { } newestRan ? OpenAfter(newestRan) : (DateOnly?)null;

        // From the operator's correction of 2026-11-23 the newest night the earlier version picked across the three indices, or
        // the night drawn where it picked then, which Home counts where the index's own version has not picked since.
        var acrossRan = runs.Where(run => !run.Replayed && run.Index is null && (drawnNight is null || run.Session == drawnNight)).Select(run => (DateOnly?)run.Session).Max();

        // From the operator's correction of 2026-11-23 every night a version ran, and the night the page draws.
        // see: The AI stock picker's page draws one night at a time, and its count line says what decided the number
        DateOnly[] ranNights = [.. runs.Where(run => !run.Replayed).Select(run => run.Session).Distinct().OrderDescending()];
        var shown = drawnNight is { } chosenNight && ranNights.Contains(chosenNight) ? chosenNight : ranNights.Length == 0 ? (DateOnly?)null : ranNights[0];

        // From 24.49 how many stocks each live run marked worth buying, which the trades tab's past nights say.
        var markedOn = runs
            .Where(run => !run.Replayed && run.Outcome is "picked" or "none" && (run.Index is null || Within(run.Index, within)))
            .GroupBy(run => (run.Index, run.Session))
            .ToDictionary(group => group.Key, group => group.Max(run => run.Kept));

        runs =[.. runs.Where(run => Within(run.Index, within) && run.Standing is null or "running")];

        var started = runs.Any(run => !run.Replayed);

        var ranked = picks.Where(pick => !pick.Replayed && Within(pick.RunIndex, within)).ToArray();
        var every = ranked.Where(pick => pick.InQuarter).ToArray();
        var versions = Versions(every, runs);
        var version = versions.Length == 0 ? string.Empty : versions.OrderByDescending(one => one.Last).ThenByDescending(one => one.First).First().Key;
        var live = every.Where(pick => KeyOf(pick) == version).ToArray();

        // The members its random picks and its same plan are drawn from: the index's, or every index's for a version that
        // picked across the three before 24.24.
        var across = !version.Contains(KeyMark, StringComparison.Ordinal);
        IReadOnlyDictionary<DateOnly, IReadOnlyList<string>> members = everyMember.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)[.. pair.Value.Where(member => across || member.Index == within).Select(member => member.Ticker).Distinct(StringComparer.Ordinal)]);

        // The members a closed pick is compared with: a seeded draw of the index's members the every-session table holds that
        // night, or every member the facts were written for where it holds none, as the reviewer reads them.
        // see: The reviewer covers the picker's picks among their own index's rows of the every-session table, and its random picks are drawn from that table
        IReadOnlyList<string> Compared(DateOnly night) =>
            PickerReviewed.Compared(
                across ? null : table?.GetValueOrDefault((within, night)),
                members.TryGetValue(night, out var every) ? every : [],
                within,
                night);
        var earlier = versions.Length > 1;
        var replayed = picks.Where(pick => pick.Replayed && Within(pick.RunIndex, within) && pick.InQuarter).ToArray();
        // From 24.15 Home drawn for a past night reads that night's run and picks in place of the newest.
        var newest = runs.FirstOrDefault(run => !run.Replayed && (drawnNight is null || run.Session == drawnNight));

        // From the operator's answers of 2026-11-24 a pick of a night from the range's first buys within its range, the
        // random picks of those nights as well, so the two are bought the same way; a pick its range did not buy keeps the
        // trade the open would have made, which its card reads its result from. The AI judge's review walks them the same way.
        // see: Every picker version buys within the approved range from the night of 2026-11-24, the picks of earlier nights bought at the open as they were
        var walker = new PickerWalk(bars, roundTrip, splits, dividends);

        // Each pick bought from the first open after its run stored it, as the members it is read against that night are.
        // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
        JudgeBars? BarsFrom(string ticker, DateOnly night, DateOnly? from = null) => walker.BarsFrom(ticker, night, from);

        JudgePlaced PlacedOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical, DateOnly? from = null) =>
            walker.PlacedOf(ticker, night, hold, shape, place, typical, from);

        PaperTrade? TradeOf(string ticker, DateOnly night, string hold, string shape, int place, double? typical, DateOnly? from = null) =>
            walker.TradeOf(ticker, night, hold, shape, place, typical, from);

        // The picks of an account no trade came of, each an order its account waited on.
        // see: An account buys only what it ordered, so a pick of a stock it held or waited on that night is never bought by its walk
        PaperOrder[] Unbought(IEnumerable<JudgePickRow> those) =>
            [.. those.Select(pick => PickerAccounts.Unbought(pick.Ticker, pick.Session, PlacedOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom), pick.BuysFrom)).OfType<PaperOrder>()];

        // What a pick's account did with it: as its walk took it, or for a pick its range did not buy, the side it opened on
        // with the trade the open would have made.
        JudgeHeld? HeldFor(JudgePickRow pick, PaperTrade? trade, PaperWalk walk)
        {
            if (PlacedOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom).NotBought is not { } side)
            {
                return HeldOf(trade, walk);
            }

            var open = BarsFrom(pick.Ticker, pick.Session, pick.BuysFrom) is { } held
                ? JudgeAccounts.Trade(pick.Ticker, pick.Rank, pick.Hold, pick.Shape, pick.TypicalMove, held, buy => roundTrip(pick.Ticker, pick.Session, buy))
                : null;

            return new JudgeHeld(open?.Bought ?? FirstOpen(pick.Session, pick.BuysFrom), open?.Buy ?? pick.LastClose, open?.Stop, open?.Target, open?.Trail, open?.Ended, open?.Sale, open is null ? null : JudgeAccounts.ResultOf(open), NotBoughtWords(side));
        }

        // The first open the night's running picks buy from, which its random picks buy from as well.
        DateOnly? NightFrom(DateOnly night) => live.Where(pick => pick.Session == night).Max(pick => pick.BuysFrom);

        double? Typical(string ticker, DateOnly night) => typicals.TryGetValue((ticker, night), out var move) ? move : null;

        var first = earlier
            ? versions.Single(one => one.Key == version).First
            : live.Select(pick => pick.Session).Concat(runs.Where(run => !run.Replayed).Select(run => run.Session)).DefaultIfEmpty(DateOnly.MaxValue).Min();
        var allSessions = bars.Values.SelectMany(rows => rows.Select(row => row.Session)).Distinct().Order().ToArray();
        var sessions = allSessions.Where(session => session >= first).ToArray();
        var closes = bars.ToDictionary(pair => pair.Key, pair => pair.Value.ToDictionary(row => row.Session, row => row.Close), StringComparer.Ordinal);

        decimal? Close(string ticker, DateOnly session) =>
            closes.TryGetValue(ticker, out var held) && held.TryGetValue(session, out var close) ? Statistic.ToPrice(close) : null;

        // From 24.49 a bought pick's newest close and the sessions it has been held after the session it bought on, to its
        // sale or to that close, which the trades tab draws.
        JudgeCardView WithNow(JudgeCardView card)
        {
            if (!bars.TryGetValue(card.Ticker, out var rows) || rows.Count == 0)
            {
                return card;
            }

            if (card.Held is not { Skipped: null } taken)
            {
                return card.Held is null && card.Night is { } night && rows[^1].Session > night ? card with { Opened = true } : card;
            }

            var end = taken.Ended ?? rows[^1].Session;

            return card with { Held = taken with { Now = Statistic.ToPrice(rows[^1].Close), Days = rows.Count(row => row.Session > taken.Bought && row.Session <= end) } };
        }

        // Each earlier version's account: its picks bought at the open after their night and walked under their plans from its
        // first night, the same money, sizing and costs as the record's, each card saying what its account did with it.
        JudgeVersionView Apart((string Key, DateOnly First, DateOnly Last) one, int number, bool fixedFive = false)
        {
            return AccountOf([.. (fixedFive ? ranked : every).Where(pick => KeyOf(pick) == one.Key)], one, number, fixedFive);
        }

        // One account walked over the picks given, from its first night.
        JudgeVersionView AccountOf(JudgePickRow[] picked, (string Key, DateOnly First, DateOnly Last) one, int number, bool fixedFive = false)
        {
            var its = picked.OrderBy(pick => pick.Session).ThenBy(pick => pick.Rank).ToArray();
            var itsTrades = its.Select(pick => TradeOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom)).ToArray();
            var walk = PickerAccounts.Walk(settings, [.. itsTrades.OfType<PaperTrade>()], [.. allSessions.Where(session => session >= one.First)], Close, Unbought(its));
            var cards = its.Select((pick, at) => WithNow(Card(pick, its.Count(other => other.Session == pick.Session)) with { Night = pick.Session, Held = HeldFor(pick, itsTrades[at], walk) })).ToArray();

            double? noOverSamePlan = null;
            (double? Result, double? OverSamePlan)[] results = [.. itsTrades.Select(trade => (trade is { } held ? JudgeAccounts.ResultOf(held) : null, noOverSamePlan))];

            return new JudgeVersionView(number, one.First, one.Last, cards, JudgeScore.Of(results), walk.Values)
            {
                Variant = fixedFive ? JudgeNight.FixedFive : null,
                Prompt = one.Key.Contains(KeyMark, StringComparison.Ordinal) ? one.Key[..one.Key.LastIndexOf(KeyMark, StringComparison.Ordinal)] : null,
                Walk = walk,
                Before = PickerAccounts.Before(settings, [.. itsTrades.OfType<PaperTrade>()], [.. allSessions.Where(session => session >= one.First)], Close),
                Statement = Core.Paper.PaperStatement.Of(walk, settings.Size, Close),
            };
        }

        // An index's own versions are numbered in the order each first ran, after the early account that picked across the three
        // indices wherever it ran, which is drawn by its name.
        // see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
        var before = picks.Any(pick => !pick.Replayed && pick.RunIndex is null) ? SinglePageApp.AcrossNumber : 0;
        var numbered = versions.Select((one, at) => (One: one, Number: before + at + 1)).ToArray();
        var apart = numbered.Where(pair => pair.One.Key != version).Select(pair => Apart(pair.One, pair.Number)).ToArray();
        int? recordNumber = earlier ? numbered.Single(pair => pair.One.Key == version).Number : null;

        // The earlier version's picks, made across the three indices before it picked within each: no index's, bought and
        // walked in its own account and never in an index's, each card naming the index its stock belongs to, and drawn
        // while a trade of it is not yet bought or not yet sold.
        var acrossPicks = picks.Where(pick => !pick.Replayed && pick.RunIndex is null).OrderBy(pick => pick.Session).ThenBy(pick => pick.Rank).ToArray();
        JudgeVersionView? acrossView = null;
        var acrossOpen = false;

        if (acrossPicks.Length > 0)
        {
            var acrossTrades = acrossPicks.Select(pick => TradeOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom)).ToArray();
            var acrossFirst = acrossPicks[0].Session;
            var acrossWalk = PickerAccounts.Walk(settings, [.. acrossTrades.OfType<PaperTrade>()], [.. allSessions.Where(session => session >= acrossFirst)], Close, Unbought(acrossPicks));
            var cards = acrossPicks.Select((pick, at) => WithNow(Card(pick, acrossPicks.Count(other => other.Session == pick.Session)) with { Night = pick.Session, Held = HeldFor(pick, acrossTrades[at], acrossWalk), Index = pick.Index })).ToArray();
            double? noneOver = null;
            (double? Result, double? OverSamePlan)[] acrossResults = [.. acrossTrades.Select(trade => (trade is { } held ? JudgeAccounts.ResultOf(held) : null, noneOver))];

            acrossView = new JudgeVersionView(SinglePageApp.AcrossNumber, acrossFirst, acrossPicks[^1].Session, cards, JudgeScore.Of(acrossResults), acrossWalk.Values)
            {
                Across = true,
                Statement = Core.Paper.PaperStatement.Of(acrossWalk, settings.Size, Close),
            };
            acrossOpen = cards.Any(card => card.Held is null or { Skipped: null, Ended: null });
        }

        // From 24.24 the record's version's variant "a fixed 5", every pick its second round ranked, in an account of its own.
        var fixedFive = numbered.Where(pair => pair.One.Key == version && version.Contains(KeyMark, StringComparison.Ordinal)).Select(pair => Apart(pair.One, pair.Number, fixedFive: true)).FirstOrDefault();

        var judged = live.Select(pick => (Pick: pick, Trade: TradeOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom))).ToArray();
        var judgeWalk = PickerAccounts.Walk(settings, [.. judged.Select(one => one.Trade).OfType<PaperTrade>()], sessions, Close, Unbought(live));

        // The random accounts: the nights the judge picked on, as many members a night as it picked.
        IReadOnlyList<(DateOnly, int, IReadOnlyList<string>)> nights =
        [
            .. live.GroupBy(pick => pick.Session).OrderBy(group => group.Key)
                .Select(group => (group.Key, group.Count(), members.TryGetValue(group.Key, out var offered) ? offered : (IReadOnlyList<string>)[])),
        ];
        var drawn = JudgeAccounts.Draws(nights, (ticker, night, hold, shape, place) => TradeOf(ticker, night, hold, shape, place, Typical(ticker, night), NightFrom(night)), RandomSeed, draws);
        var randomWalks = drawn.Select(draw => PickerAccounts.Walk(settings, draw, sessions, Close)).ToArray();
        var band = JudgeAccounts.Band(randomWalks);
        var randomResults = drawn.SelectMany(draw => draw).Select(JudgeAccounts.ResultOf).OfType<double>().ToArray();

        // The three indices' funds held, given an equal share.
        var held = funds.Select(fund => JudgeAccounts.IndexHeld(settings.Size, sessions, fund)).Where(line => line.Count > 0).ToArray();
        IReadOnlyList<(DateOnly, decimal)> index = held.Length == 0
            ? []
            : [.. held.SelectMany(line => line).GroupBy(point => point.Session).Where(group => group.Count() == held.Length).OrderBy(group => group.Key).Select(group => (group.Key, group.Average(point => point.Value)))];

        var rulesWalk = rules.Count > 0 && sessions.Length > 0 ? JudgeAccounts.Rules(settings.Size, rules, sessions).Walk : null;

        // The live record, each closed pick read against the same plan bought on every member that night.
        var record = judged.Select(one =>
        {
            var result = one.Trade is { } trade ? JudgeAccounts.ResultOf(trade) : null;
            var offered = Compared(one.Pick.Session);
            var over = result is null ? null : JudgeAccounts.AgainstEveryMember(result, one.Pick.Hold, one.Pick.Shape, offered.Select(member => BarsFrom(member, one.Pick.Session, one.Pick.BuysFrom) is { } memberBars ? (memberBars, Typical(member, one.Pick.Session)) : ((JudgeBars, double?)?)null).OfType<(JudgeBars, double?)>());

            return (result, over);
        }).ToArray();

        (double? Result, double? OverSamePlan)[] replayedResults =
        [
            .. replayed.Select(pick => TradeOf(pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove, pick.BuysFrom) is { } trade ? JudgeAccounts.ResultOf(trade) : null)
                .Select(result => (result, default(double?))),
        ];

        var tonight = newest is null ? [] : every.Where(pick => pick.Session == newest.Session && (newest.Index is null || pick.RunId == newest.RunId)).OrderBy(pick => pick.Rank).ToArray();

        // From 24.15 Home drawn for a past night an earlier version picked on names that version's account.
        var picksFrom = tonight.Length == 0 ? null : numbered.Where(pair => pair.One.Key == KeyOf(tonight[0]) && pair.One.Key != version).Select(pair => apart.Single(one => one.Number == pair.Number)).FirstOrDefault();

        // From 24.33 the index's own rule versions, each over the nights it ran, its case at the newest monthly run and the
        // running version's failing check, read off its closed picks.
        // see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
        // see: A running picker version trailing its index's fund and random picks is marked failing, and its index's paper versions are bounded by the survivors' rules
        var indexName = Universes.ByCode(within)?.Name ?? within;
        Func<DateOnly, decimal?> fundOf = funds.Count > 0 ? funds[0] : _ => null;

        int MadeOf(JudgeRunRow run) =>
            run.Standing is "paper" or "replaced" && int.TryParse(run.RunId[(run.RunId.LastIndexOf('-') + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var made)
                ? made
                : own.RunningOn(within, run.Session);

        var runMade = indexRuns.ToDictionary(run => run.RunId, MadeOf, StringComparer.Ordinal);
        var storedOf = own.Versions.Where(one => one.Index == within).ToDictionary(one => one.Made);

        // Each closed pick of those given in the order it closed: its result per $1 risked, random picks' under the same plan
        // that night, the fund's over its sessions in its risk, and the session it closed, walked as the AI judge's review
        // walks them.
        (double Result, double? Random, double? Fund, DateOnly Ended)[] ClosedOf(IEnumerable<JudgePickRow> those) =>
        [
            .. walker.Closed(
                    those.Where(pick => !pick.Replayed && pick.InQuarter),
                    pick => (pick.Ticker, pick.Session, pick.Hold, pick.Shape, pick.Rank, pick.TypicalMove),
                    Compared,
                    Typical,
                    fundOf,
                    pick => pick.BuysFrom)
                .Select(one => (one.Result, one.Random, one.Fund, one.Ended)),
        ];

        static double? MeanOf(IEnumerable<double?> values) => values.OfType<double>().ToArray() is { Length: > 0 } held ? held.Average() : null;

        static double? MeanOfResults(IReadOnlyList<(double Result, double? Random, double? Fund, DateOnly Ended)> closed) =>
            closed.Count > 0 ? closed.Average(one => one.Result) : null;

        var today = own.Today == DateOnly.MinValue ? shown ?? DateOnly.MinValue : own.Today;
        // A page read with no day, before any night ran, has no monthly run to judge a case at.
        var dated = today > DateOnly.MinValue.AddMonths(1);
        var monthly = dated ? PickerVersions.NewestMonthlyRun(today) : DateOnly.MinValue;
        var firstAfter = dated ? PickerVersions.FirstNightAfter(monthly) : DateOnly.MinValue;
        var newestIndexNight = indexRuns.Select(run => (DateOnly?)run.Session).Max();
        var windowOpen = dated && PickerVersions.ClickCounts(monthly, firstAfter, today, newestIndexNight is not { } ranLast || ranLast < firstAfter);
        var standingNow = own.On(within, today);
        var newestReplaced = own.Standings.Where(one => one.Index == within && one.From <= today && one.Standing == "replaced" && standingNow.GetValueOrDefault(one.Made) == "replaced")
            .OrderByDescending(one => one.Order).Select(one => (int?)one.Made).FirstOrDefault();
        var runningNow = own.RunningOn(within, today);
        var runningPicks = everyPick.Where(pick => !apartRuns.Contains(pick.RunId) && Within(pick.RunIndex, within)).ToArray();

        string? FailingOf(IEnumerable<JudgePickRow> those, int made)
        {
            var closed = ClosedOf(those);

            return PickerVersions.Failing(indexName, [.. closed.Select(one => one.Result)], MeanOf(closed.Select(one => one.Fund)), MeanOf(closed.Select(one => one.Random)), storedOf.TryGetValue(made, out var stored) && stored.Tested.Count > 0 ? stored.Tested : null);
        }

        var failingLine = FailingOf(runningPicks, runningNow);

        PickerVersionView? ViewOf(PickerVersionStored stored)
        {
            // A version made from the month's lessons is drawn whether or not it trades a rule, its lessons under What changed.
            // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
            var rule = stored.RuleLine is { } ruled ? Core.Loop.PickerRules.Parse(ruled).Rule : null;
            var line = rule is null ? string.Empty : stored.RuleLine!;

            if (rule is null && stored.Lessons is not { Count: > 0 })
            {
                return null;
            }

            var itsRuns = indexRuns.Where(run => runMade[run.RunId] == stored.Made).ToArray();
            var ids = itsRuns.Select(run => run.RunId).ToHashSet(StringComparer.Ordinal);
            var nights = itsRuns.Select(run => run.Session).ToHashSet();
            var closed = ClosedOf(everyPick.Where(pick => ids.Contains(pick.RunId)));
            var running = ClosedOf(runningPicks.Where(pick => nights.Contains(pick.Session) && runMade.GetValueOrDefault(pick.RunId, -1) != stored.Made));

            // The case reads the trades closed by the newest monthly run, over the same nights.
            var atRun = closed.Where(one => one.Ended <= monthly).ToArray();
            var runningAtRun = running.Where(one => one.Ended <= monthly).ToArray();
            var (mean, theirs, fund, random) = (MeanOfResults(atRun), MeanOfResults(runningAtRun), MeanOf(atRun.Select(one => one.Fund)), MeanOf(atRun.Select(one => one.Random)));
            var stands = PickerVersions.CaseStands(atRun.Length, mean, theirs, fund, random);
            var standing = standingNow.GetValueOrDefault(stored.Made, "paper");
            var parent = stored.ParentMade is { } from && storedOf.TryGetValue(from, out var made) ? made.RuleLine : null;
            var parentRule = parent is null ? null : Core.Loop.PickerRules.Parse(parent).Rule;
            string[] mine = rule is null ? [] : [.. rule.Parts().Skip(1)];
            string[] theirParts = parentRule is null ? [] : [.. parentRule.Parts().Skip(1)];

            return new PickerVersionView(stored.Made, standing, rule?.Words ?? (stored.MadeFrom == PickerVersions.FromHeldDropped ? PickerVersions.HeldDroppedWords : PickerVersions.LessonsWords), line, stored.ParentMade, parent, stored.MadeOn)
            {
                Lessons = stored.Lessons,
                EarlyTrades = stored.EarlyTrades,
                EarlyEdge = stored.EarlyEdge,
                LateTrades = stored.LateTrades,
                LateEdge = stored.LateEdge,
                Nights = nights.Count,
                Closed = closed.Length,
                Mean = MeanOfResults(closed),
                Running = MeanOfResults(running),
                Fund = MeanOf(closed.Select(one => one.Fund)),
                Random = MeanOf(closed.Select(one => one.Random)),
                Stands = stands,
                CaseLine = standing switch
                {
                    "running" => string.Create(CultureInfo.InvariantCulture, $"The {indexName}'s running version."),
                    "replaced" => "Replaced, and still run on paper beside the running version, its record kept.",
                    "stopped" => "Stopped, its record kept.",
                    _ => stands
                        ? windowOpen ? PickerVersions.WindowWords(firstAfter) : PickerVersions.ClosedWords(PickerVersions.NextMonthlyRun(today))
                        : PickerVersions.ShortWords(indexName, monthly, atRun.Length, mean, theirs, fund, random),
                },
                CanPromote = standing == "paper" && stands && windowOpen,
                CanStop = standing == "replaced" && newestReplaced != stored.Made,
                Pressed = own.Presses.LastOrDefault(press => press.Index == within && press.Made == stored.Made && (newestIndexNight is not { } answered || answered < press.FirstNight))?.Said,
                Failing = standing == "running" ? failingLine : null,
                Added = [.. mine.Where(part => !theirParts.Contains(part, StringComparer.Ordinal))],
                Removed = parentRule is null ? [] : [.. theirParts.Where(part => !mine.Contains(part, StringComparer.Ordinal))],
            };
        }

        PickerVersionView[] ownVersions = [.. own.Versions.Where(one => one.Index == within).Select(ViewOf).OfType<PickerVersionView>()];

        // The version the index runs now, by its own number where a paper version took its place, and the night it began; and each
        // version trading on paper beside it, whatever it was made from, in an account walked as every picker account is.
        // see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
        (string Name, DateOnly Since)? runningVersion = !started ? null
            : runningNow > 0 && RunningFrom(own, within, runningNow, today) is { } promoted
                ? (PickerNames.Short(indexName, runningNow), promoted)
                : (SinglePageApp.NumberedVersion(numbered.Where(pair => pair.One.Key == version).Select(pair => pair.Number).DefaultIfEmpty(before + 1).First()), first);

        JudgePaperVersion[] onPaper =
        [
            .. own.Versions.Where(one => one.Index == within && one.Made != runningNow && standingNow.GetValueOrDefault(one.Made, "paper") is "paper" or "replaced").OrderByDescending(one => one.Made).Select(stored =>
            {
                var ids = indexRuns.Where(run => runMade[run.RunId] == stored.Made).Select(run => run.RunId).ToHashSet(StringComparer.Ordinal);
                JudgePickRow[] its = [.. everyPick.Where(pick => !pick.Replayed && pick.InQuarter && ids.Contains(pick.RunId))];
                var nights = indexRuns.Where(run => ids.Contains(run.RunId)).Select(run => run.Session).ToArray();

                return new JudgePaperVersion(
                    stored.Made,
                    stored.RuleLine is { } ruled && Core.Loop.PickerRules.Parse(ruled).Rule is { } rule ? "picks from the stocks a rule of its own finds each night. " + rule.Words
                        : stored.MadeFrom == PickerVersions.FromHeldDropped ? PickerVersions.HeldDroppedWords
                        : stored.Lessons is { Count: > 0 } ? PickerVersions.LessonsWords
                        : PickerVersions.PastCasesWords,
                    stored.MadeOn,
                    nights.Length == 0 ? null : AccountOf(its, (string.Empty, nights.Min(), nights.Max()), stored.Made));
            }),
        ];

        // A card names the rule that qualified it where its run's version picks from a rule of its own.
        (int, string)? QualifiedOf(JudgePickRow pick) =>
            runMade.TryGetValue(pick.RunId, out var made) && storedOf.TryGetValue(made, out var stored) && stored.RuleLine is { } line && Core.Loop.PickerRules.Parse(line).Rule is { } rule
                ? (made, rule.Words)
                : null;

        var ruleCount = newest is not null && runMade.TryGetValue(newest.RunId, out var newestMade) && storedOf.TryGetValue(newestMade, out var newestStored) && newestStored.RuleLine is not null
            ? PickerVersions.RuleWords(indexName, newest.Kept, tonight.Length, shown is { } at && ranNights.Length > 0 && at < ranNights[0])
            : null;

        // From 24.24 a card of the record's its account had no cash for says it was not bought, and from the operator's answers
        // of 2026-11-24 one its range did not buy says which side of it the stock opened on.
        JudgeCardView Tonight(JudgePickRow pick)
        {
            var card = Card(pick, tonight.Length) with { QualifiedBy = QualifiedOf(pick) };

            if (KeyOf(pick) != version)
            {
                return card;
            }

            var trade = judged.FirstOrDefault(one => one.Pick == pick).Trade;

            return HeldFor(pick, trade, judgeWalk) is { Skipped: PaperAccount.UnderTheCash or JudgeAccounts.OpenedAbove or JudgeAccounts.OpenedBelow } skipped
                ? card with { Held = skipped }
                : card;
        }

        // The index's tile: its account's return since its first session, none before it has bought a trade, its trades still
        // open and closed, and its picks tonight.
        var score = JudgeScore.Of(record);

        // From 24.49 the record's own account over every night it picked, as the trades tab draws each account.
        // see: The AI stock picker's trades are drawn on Paper trading's own tab, every list paged at ten rows and one past night open at a time
        var recordCards = judged
            .Select(one => WithNow(Card(one.Pick, live.Count(other => other.Session == one.Pick.Session)) with { Night = one.Pick.Session, Held = HeldFor(one.Pick, one.Trade, judgeWalk) }))
            .OrderBy(card => card.Night)
            .ThenBy(card => card.Rank)
            .ToArray();
        var recordAccount = live.Length == 0
            ? null
            : new JudgeVersionView(recordNumber ?? before + 1, live.Min(pick => pick.Session), live.Max(pick => pick.Session), recordCards, score, judgeWalk.Values)
            {
                Walk = judgeWalk,
                Before = PickerAccounts.Before(settings, [.. judged.Select(one => one.Trade).OfType<PaperTrade>()], sessions, Close),
                Statement = Core.Paper.PaperStatement.Of(judgeWalk, settings.Size, Close),
            };

        // An earlier night's pick is the card its own account draws of it, with what the account has done with it since, as
        // Night by night draws it.
        var past = shown is { } chosenOn && ranNights.Length > 0 && chosenOn < ranNights[0];

        JudgeCardView OnItsNight(JudgePickRow pick) =>
            (KeyOf(pick) == version ? recordCards : picksFrom?.Picks)?.FirstOrDefault(card => card.Night == pick.Session && card.Rank == pick.Rank && card.Ticker == pick.Ticker) is { } its
                ? its with { QualifiedBy = QualifiedOf(pick) }
                : Tonight(pick);

        // The trained partner's account on the index: each night's top 5 by its score, bought within the picker's range and walked
        // under the 2-week plan taking profit on the whole at 2 times the risk, its stop 2 typical daily moves under the price
        // paid, with the same money, sizing and costs, from its first night alone.
        // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
        JudgeVersionView? partnerView = null;
        PartnerPickRow[] partnerPicks = [.. (partner ?? []).Where(pick => pick.Index == within).OrderBy(pick => pick.Session).ThenBy(pick => pick.Rank)];

        if (partnerPicks.Length > 0)
        {
            var placed = partnerPicks.Select(pick => BarsFrom(pick.Ticker, pick.Session, pick.BuysFrom) is { } held
                ? JudgeAccounts.Placed(pick.Ticker, pick.Rank, PartnerPicks.Hold, PartnerPicks.Shape, pick.TypicalMove, held, buy => roundTrip(pick.Ticker, pick.Session, buy), JudgeAccounts.WidthsOn(pick.Session), PartnerPicks.StopMoves)
                : new JudgePlaced(null, null)).ToArray();
            var partnerFirst = partnerPicks[0].Session;
            var partnerWalk = PickerAccounts.Walk(
                settings,
                [.. placed.Select(one => one.Trade).OfType<PaperTrade>()],
                [.. allSessions.Where(session => session >= partnerFirst)],
                Close,
                [.. partnerPicks.Select((pick, at) => PickerAccounts.Unbought(pick.Ticker, pick.Session, placed[at], pick.BuysFrom)).OfType<PaperOrder>()]);
            var partnerCards = partnerPicks.Select((pick, at) =>
            {
                var risk = pick.TypicalMove is { } move ? Statistic.ToPrice(move * PartnerPicks.StopMoves) : 0m;
                var card = new JudgeCardView(pick.Rank, partnerPicks.Count(other => other.Session == pick.Session), pick.Ticker, null, null, null, PartnerReason(pick.Rank), pick.LastClose, pick.LastClose - risk, pick.LastClose + (JudgeMenu.TargetRisks * risk), null, PartnerPicks.Hold, PartnerPicks.Shape)
                {
                    ReasonByCode = true,
                    Night = pick.Session,
                    Range = JudgeAccounts.RangeOf(pick.Session, pick.LastClose, pick.TypicalMove),
                    Held = placed[at].NotBought is { } side
                        ? new JudgeHeld(FirstOpen(pick.Session, pick.BuysFrom), pick.LastClose, null, null, null, null, null, null, NotBoughtWords(side))
                        : HeldOf(placed[at].Trade, partnerWalk),
                };

                return WithNow(card);
            }).ToArray();
            double? partnerOver = null;
            (double? Result, double? OverSamePlan)[] partnerResults = [.. placed.Select(one => (one.Trade is { } held ? JudgeAccounts.ResultOf(held) : null, partnerOver))];

            partnerView = new JudgeVersionView(0, partnerFirst, partnerPicks[^1].Session, partnerCards, JudgeScore.Of(partnerResults), partnerWalk.Values)
            {
                Variant = PartnerPicks.AccountName,
                Walk = partnerWalk,
                Before = PickerAccounts.Before(settings, [.. placed.Select(one => one.Trade).OfType<PaperTrade>()], [.. allSessions.Where(session => session >= partnerFirst)], Close),
                Statement = Core.Paper.PaperStatement.Of(partnerWalk, settings.Size, Close),
            };
        }

        var tile = new JudgeTile(
            within,
            judgeWalk.Trades.Any(one => one.Skipped is null) && judgeWalk.Values.Count > 1 && judgeWalk.Values[0].Value > 0m ? Statistic.FromRatio((judgeWalk.Values[^1].Value / judgeWalk.Values[0].Value) - 1m) : null,
            judgeWalk.Trades.Count(one => one.Skipped is null && one.Trade.Ended is null),
            judgeWalk.Trades.Count(one => one.Skipped is null && one.Trade.Ended is not null),
            tonight.Length)
        {
            Started = started,
            StartsOn = startsOn,
            // An address naming a night the picker never ran draws the newest, so its version is held to the night drawn.
            Running = runningVersion is { } going && (drawnNight is null || shown is not { } on || going.Since <= on) ? going : null,
        };

        return new JudgeView(
            newest?.Session,
            newest?.Outcome,
            newest?.Why,
            [.. tonight.Select(pick => past ? OnItsNight(pick) : Tonight(pick))],
            score,
            // Each pick measured on its own against random picks measured the same way, a pick its account had no cash for
            // among them; the account with its cash is drawn beside on the chart.
            // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
            JudgeScore.AgainstRandomPicks(PickerAccounts.PerPickMean(judgeWalk), [.. drawn.Select(draw => draw.Select(JudgeAccounts.ResultOf).OfType<double>().ToArray()).Where(results => results.Length > 0).Select(results => results.Average())]),
            randomResults.Length == 0 ? null : randomResults.Average(),
            JudgeScore.Looked([.. judged.Select((one, at) => (one.Pick.Ticker, one.Trade?.Bought ?? one.Pick.Session.AddDays(1), record[at].result))], ruleTrades),
            [
                new JudgeLineView(SinglePageApp.JudgeLineNames[0], judgeWalk.Values),
                new JudgeLineView(SinglePageApp.JudgeLineNames[1], rulesWalk?.Values ?? []),
                new JudgeLineView(SinglePageApp.JudgeLineNames[2], [.. band.Select(row => (row.Session, row.Median))]),
                new JudgeLineView(SinglePageApp.JudgeLineNames[3], index),
            ],
            band,
            replayed.Length == 0 ? null : JudgeScore.Of(replayedResults),
            replayed.Select(pick => pick.Session).Distinct().Count())
        {
            FirstNight = live.Length == 0 ? null : live.Min(pick => pick.Session),
            FirstOpen = live.Length == 0 ? null : FirstOpen(live.Min(pick => pick.Session), live.Where(pick => pick.Session == live.Min(one => one.Session)).Max(pick => pick.BuysFrom)),
            Bought = judged.Any(one => one.Trade is not null),
            CountedFrom = earlier ? first : null,
            Earlier = apart,
            RecordNumber = recordNumber,
            PicksFrom = picksFrom,
            Index = within,
            Marked = newest is { Index: not null } ran && ran.Outcome is "picked" or "none" ? ran.Kept : null,
            FixedFive = fixedFive,
            Tiles = [tile],
            Across = acrossView,
            AcrossOpen = acrossOpen,
            AcrossNight = acrossRan is { } acrossOn && (newest is null || acrossOn > newest.Session)
                ? (acrossOn, acrossPicks.Count(pick => pick.Session == acrossOn))
                : null,
            Shown = shown,
            Nights = ranNights,
            Past = past,
            AcrossTonight = acrossView is null || shown is not { } shownOn ? [] : [.. acrossView.Picks.Where(card => card.Night == shownOn)],
            AcrossStillOpen = AcrossOpenOn(acrossView, shown, ranNights.Length > 0 && shown < ranNights[0]),
            Record = recordAccount,
            Partner = partnerView,
            MarkedOn = markedOn,
            OwnVersions = ownVersions,
            OnPaper = onPaper,
            RunningVersion = runningVersion,
            NoOwnRuleLine = ownVersions.Length == 0 && own.Tried.TryGetValue(within, out var tried) && tried > 0 ? PickerVersions.NoRuleWords(indexName, tried) : null,
            FailingLine = failingLine,
            RuleCountLine = ruleCount,
        };
    }

    // From the operator's correction of 2026-11-23 the earlier version's trades still open on a night after the one it picked
    // on, counted from its newest night before it: each not skipped and not yet sold, by that night on a past night and by
    // the newest prices on the newest. None where it holds none then, or picked on no night before it.
    // see: The AI stock picker's page draws one night at a time, and its count line says what decided the number
    static (DateOnly Night, int Open)? AcrossOpenOn(JudgeVersionView? across, DateOnly? shown, bool past)
    {
        if (across is null || shown is not { } on || across.Picks.Where(card => card.Night < on).Select(card => card.Night).Max() is not { } picked)
        {
            return null;
        }

        bool OpenOn(JudgeCardView card) => card.Held switch
        {
            null => true,
            { Skipped: not null } => false,
            { Ended: { } sold } => past && sold > on,
            _ => true,
        };

        var open = across.Picks.Count(card => card.Night <= picked && OpenOn(card));

        return open == 0 ? null : (picked, open);
    }

    // Why a pick its account's walk did not take is not bought there.
    public const string NotTaken = "its account's walk did not take it";

    // A partner's pick's reason, which code writes: its place among the index's members by the partner's score.
    public static string PartnerReason(int rank) =>
        string.Create(CultureInfo.InvariantCulture, $"The trained partner scored it {rank switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => rank + "th" }} of the index's members that night, by its fit on the index's own history.");

    // Why a pick its range did not buy is not bought, by the side of the range it opened on.
    static string NotBoughtWords(string side) => side == Core.Loop.BuyRanges.Above ? JudgeAccounts.OpenedAbove : JudgeAccounts.OpenedBelow;

    // What sets an index's own version's key apart from one picked across the three indices.
    const string KeyMark = "|";

    // A version's key: its prompt version, from 24.24 with the index it picked within, a pick under no pin read as one
    // version of its own.
    static string KeyOf(JudgePickRow pick) => KeyOf(pick.Version, pick.RunIndex);

    static string KeyOf(string? version, string? index) => (version ?? string.Empty) + (index is null ? string.Empty : KeyMark + index);

    // Each judge version's first and last night, read off its live picks and the live runs under its pin, in the order the
    // versions first ran.
    static (string Key, DateOnly First, DateOnly Last)[] Versions(IReadOnlyList<JudgePickRow> every, IReadOnlyList<JudgeRunRow> runs) =>
    [
        .. every.Select(pick => (Key: KeyOf(pick), pick.Session))
            .Concat(runs.Where(run => !run.Replayed && run.Version is not null).Select(run => (Key: KeyOf(run.Version, run.Index), run.Session)))
            .GroupBy(one => one.Key, StringComparer.Ordinal)
            .Select(group => (group.Key, First: group.Min(one => one.Session), Last: group.Max(one => one.Session)))
            .OrderBy(one => one.First)
            .ThenBy(one => one.Key, StringComparer.Ordinal),
    ];

    // Each prompt version's number on an index as its picker page numbers it, and the prompt of the version it runs now: the
    // versions in the order each first ran, after the one that picked across the three indices.
    // see: Each index's card names its running version and the night it began, and the picker's early account is The first picker
    public static PickerAccountNames VersionNumbers(string within, string indexName, IReadOnlyList<JudgeRunRow> runs, IReadOnlyList<JudgePickRow> picks, PickerVersionsRead? made = null)
    {
        var apartRuns = runs.Where(run => run.Standing is not (null or "running")).Select(run => run.RunId).ToHashSet(StringComparer.Ordinal);
        JudgePickRow[] kept = [.. picks.Where(pick => !apartRuns.Contains(pick.RunId))];
        JudgeRunRow[] own = [.. runs.Where(run => Within(run.Index, within) && run.Standing is null or "running")];
        var versions = Versions([.. kept.Where(pick => !pick.Replayed && Within(pick.RunIndex, within) && pick.InQuarter)], own);
        var before = kept.Any(pick => !pick.Replayed && pick.RunIndex is null) ? SinglePageApp.AcrossNumber : 0;

        static string PromptOf(string key) => key.Contains(KeyMark, StringComparison.Ordinal) ? key[..key.LastIndexOf(KeyMark, StringComparison.Ordinal)] : key;

        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var (one, at) in versions.Select((one, at) => (one, at)))
        {
            numbers.TryAdd(PromptOf(one.Key), before + at + 1);
        }

        var newest = versions.OrderByDescending(one => one.Last).ThenByDescending(one => one.First).Select(one => ((string Key, DateOnly First)?)(one.Key, one.First)).FirstOrDefault();
        var prompt = newest is { } ran ? PromptOf(ran.Key) : null;
        var running = made is { Today: var today } && made.RunningOn(within, today) is > 0 and var promoted
            ? PickerNames.RunningAs(PickerNames.Short(indexName, promoted), RunningFrom(made, within, promoted, today))
            : PickerNames.RunningAs(prompt is { } now && numbers.TryGetValue(now, out var number) ? SinglePageApp.NumberedVersion(number) : null, newest?.First);

        return new PickerAccountNames(numbers, prompt, running);
    }

    // The night a version that took the running one's place began to run on its index.
    static DateOnly? RunningFrom(PickerVersionsRead own, string within, int made, DateOnly today) =>
        own.Standings.Where(one => one.Index == within && one.Made == made && one.Standing == "running" && one.From <= today).Select(one => (DateOnly?)one.From).Max();

    // One pick's card: its rank of its night's picks, what it saw and the plan code set from its last close.
    static JudgeCardView Card(JudgePickRow pick, int of) =>
        new JudgeCardView(pick.Rank, of, pick.Ticker, pick.Company, pick.Sector, pick.Size, pick.Reason, pick.LastClose, pick.Stop, pick.Target, pick.GiveUp, pick.Hold, pick.Shape) with
        {
            Range = JudgeAccounts.RangeOf(pick.Session, pick.LastClose, pick.TypicalMove),
            Named = pick.Named is { } named ? [.. named.Select(key => Fact(key, pick.Sheet, pick.Tenths))] : null,
            Rest = [.. JudgeFacts.In(JudgeRound.Sheet).Where(field => pick.Named?.Contains(field.Key, StringComparer.Ordinal) != true).Select(field => Fact(field.Key, pick.Sheet, pick.Tenths))],
            PastCases = pick.PastCases,
            Odds = pick.Odds,
        };

    // What an account did with a pick: bought at the open after its night at the price it paid, its stop and take-profit from
    // that price, and its sale where its walk ended; skipped where the account took it up for none; none before it is bought.
    static JudgeHeld? HeldOf(PaperTrade? trade, PaperWalk walk)
    {
        if (trade is null)
        {
            return null;
        }

        var taken = walk.Trades.FirstOrDefault(one => one.Trade.Ticker == trade.Ticker && one.Trade.Bought == trade.Bought && one.Trade.Place == trade.Place);

        // The shares its account bought, and the pick measured on its own at a tenth of the example account whatever its
        // account's cash.
        // see: Every AI stock picker account is walked at a tenth of the account in one stock and holds no stock twice, and every pick is also measured on its own
        return new JudgeHeld(trade.Bought, trade.Buy, trade.Stop, trade.Target, trade.Trail, trade.Ended, trade.Sale, JudgeAccounts.ResultOf(trade), taken is null ? NotTaken : taken.Skipped)
        {
            EndedBy = trade.EndedBy,
            GaveUpAt = trade.GaveUpAt,
            HalfSoldOn = trade.HalfSoldOn,
            HalfSale = trade.HalfSale,
            RestSale = trade.RestSale,
            StandsAt = trade.Ended is null ? PaperAccount.StopNow(trade) : null,
            Left = trade.Ended is null && taken is { Skipped: null } ? PartSales.Left(trade, taken.Shares, DateOnly.MaxValue) : null,
            Shares = taken is { Skipped: null } ? taken.Shares : null,
            RoundTrip = trade.RoundTrip,
            Dividends = trade.Dividends,
            OnItsOwn = PickerAccounts.OnItsOwn(trade),
        };
    }

    // One fact of a pick's sheet: its words and its value drawn in the page's own words from the text the judge was shown, a
    // field it held none of not on file, with its key and the tenth it stood in among its index's members that night, none
    // where it was not placed.
    static JudgeFactView Fact(string key, IReadOnlyDictionary<string, string> sheet, IReadOnlyDictionary<string, int> tenths)
    {
        var field = JudgeFacts.All.FirstOrDefault(one => one.Key == key);
        var shown = sheet.TryGetValue(key, out var text) ? text : JudgeFacts.NotOnFile;
        var value = JudgeFactView.ValueOf(key, shown);

        return new JudgeFactView(JudgeFactView.LabelOf(key, field?.Words ?? key), value, JudgeFactView.Compared(key, value))
        {
            Key = key,
            Tenth = shown != JudgeFacts.NotOnFile && tenths.TryGetValue(key, out var tenth) ? tenth : null,
        };
    }

    // From 24.13 the first session the exchange trades after a night, the open its picks buy at.
    public static DateOnly OpenAfter(DateOnly night)
    {
        var day = night.AddDays(1);

        while (!Core.Bars.ExchangeClosures.IsSession(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    // The first open a pick buys from: the first after its run stored it, and never before the first after its night.
    // see: The AI stock picker starts as the store's copy ends and is never stopped, its picks for the first open after it finishes
    public static DateOnly FirstOpen(DateOnly night, DateOnly? buysFrom) =>
        buysFrom is { } from && from > OpenAfter(night) ? from : OpenAfter(night);
}
