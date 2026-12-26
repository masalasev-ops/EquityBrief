using System.Globalization;
using EquityBrief.Core.Families;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;
using EquityBrief.Data;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// A night a rule met a stock it already held or waited on, as its card said so: the family, the night and the rule's index.
public sealed record MetAgainNight(string Family, DateOnly Night, string Index);

// The nearest a stock came to a setup on a night: the setup, the night, how many of its checks it missed, and the first missed.
public sealed record NearestNight(string Family, DateOnly Night, int Missed, string Step, string? Reason);

// A stock's plans and trades in every account, read off the one read of every order's state and nothing worked out again: a card
// for each still live, a row for every time one was placed, a met-again night where no order was placed for it, and where none
// is live the closest the stock came.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public static class StockPlans
{
    public static StockPlansView Of(
        string ticker,
        OrderStatusBook book,
        decimal? close,
        IReadOnlyList<MetAgainNight> metAgain,
        NearestNight? nearest,
        string? chosen,
        Func<OrderStatus, string?> odds,
        string universeWord,
        Func<string, string?>? named = null,
        Func<OrderStatus, string>? wordOf = null,
        Func<OrderStatus, int?>? limitOf = null,
        Func<OrderStatus, StatementTrade?>? statedOf = null)
    {
        var states = OnAStocksPage(book).States.Where(state => state.Ticker == ticker).OrderByDescending(state => state.Listed).ThenBy(state => state.Who, StringComparer.Ordinal)
            .Select(state => state.Kind == OrderStatus.Sold ? state with { Money = SoldMoney(state, statedOf?.Invoke(state)?.Result) } : state).ToArray();
        var plans = states.Select(state => Plan(state, states, close, metAgain, odds, wordOf?.Invoke(state) ?? universeWord, named, book.Day, limitOf?.Invoke(state), state.Kind is OrderStatus.Bought or OrderStatus.Sold ? statedOf?.Invoke(state) : null)).ToList();

        // A night a rule met the stock again that no state stands for, its order of an earlier night or its trade still standing,
        // each read off that rule on its own index and named as its other rows are.
        foreach (var again in metAgain.Where(again => !states.Any(state => state.Index == again.Index && state.Family == again.Family && state.Listed == again.Night)))
        {
            var standing = states.FirstOrDefault(state => state.Index == again.Index && state.Family == again.Family && state.Listed < again.Night && !state.Unbought);
            var rule = SetupNames.ShortOf(again.Family) + OnIndex(again.Index, states);

            plans.Add(new StockPlanView(OrderStatuses.PlanWord(rule, again.Night) + "-again", rule, OrderStatus.NotBought, again.Night)
            {
                Family = again.Family,
                What = MetAgainWords(standing, again.Night),
                Result = standing is { Kind: OrderStatus.Sold } or null ? "no trade" : "open",
                Flag = "met again",
                NightHref = EquityBrief.Web.App.SinglePageApp.PlansOfNight(again.Index, again.Night),
            });
        }

        StockPlanView[] every = [.. plans.OrderByDescending(plan => plan.Listed).ThenBy(plan => plan.Family is null ? 1 : 0).ThenBy(plan => plan.Rule, StringComparer.Ordinal)];
        StockPlanView[] live = [.. Together(every.Where(plan => plan.Live).OrderBy(plan => plan.Picker).ThenByDescending(plan => plan.Listed), states)];

        return new StockPlansView(
            ticker,
            live,
            every,
            live.FirstOrDefault(plan => plan.Key == chosen)?.Key ?? live.FirstOrDefault()?.Key,
            live.Length == 0 && ReachedOf(states, nearest, named) is null ? Closest(nearest) : null)
        {
            Reached = live.Length == 0 ? ReachedOf(states, nearest, named) : null,
            Sold = [.. Together(every.Where(plan => plan.Kind == OrderStatus.Sold).OrderByDescending(plan => plan.Until).ThenBy(plan => plan.Picker), states)],
        };
    }

    // The cards with each buy several accounts hold alike, the same day, price and shares, drawn once: the first account's card
    // under a heading naming every account, each other account's state, shares and money in a line of its own beneath it.
    // see: The same buy held by several accounts is one card naming each, and every picker account is named by its version
    static IEnumerable<StockPlanView> Together(IEnumerable<StockPlanView> cards, IReadOnlyList<OrderStatus> states)
    {
        var byKey = states.GroupBy(state => OrderStatuses.Key(state.Who, state.Ticker, state.Listed), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var drawn = cards.ToArray();
        var folded = new HashSet<string>(StringComparer.Ordinal);

        (DateOnly, decimal, long)? Bought(StockPlanView card) =>
            byKey.TryGetValue(card.StatusKey, out var state) && state is { BoughtOn: { } on, Paid: { } paid, Shares: { } shares } ? (on, paid, shares) : null;

        foreach (var card in drawn)
        {
            if (folded.Contains(card.StatusKey))
            {
                continue;
            }

            StockPlanView[] same = Bought(card) is { } held
                ? [.. drawn.Where(other => other.StatusKey != card.StatusKey && !folded.Contains(other.StatusKey) && Bought(other) == held)]
                : [];

            if (same.Length == 0)
            {
                yield return card;

                continue;
            }

            folded.UnionWith(same.Select(other => other.StatusKey));

            yield return card with
            {
                Rule = SameTradeHeading([card.Rule, .. same.Select(other => other.Rule)]),
                Also = [.. same.Select(other => new SameTrade(other.Rule, other.Kind, other.StatusKey, other.Money, other.Row, other.Stated))],
            };
        }
    }

    // The name a page gives one of the AI stock picker's accounts on an index, from the one list: "The AI stock picker, version 2,
    // running since 23 Nov" for the running version, and for each kept beside it what it tests; none for a rule's or any other
    // account, which keeps its own name.
    // see: Each of the picker's accounts says what it is there for, the running version since when and each other what it tests on paper
    public static string? AccountName(string who, string indexName, PickerAccountNames names)
    {
        int? Numbered(string prompt) => names.Numbers.TryGetValue(prompt, out var number) ? number : null;
        string? Between(string start, string end) =>
            who.StartsWith(start, StringComparison.Ordinal) && who.EndsWith(end, StringComparison.Ordinal) && who.Length > start.Length + end.Length ? who[start.Length..^end.Length] : null;

        var on = OrderChanges.Picker + " on the " + indexName;

        return who == on ? names.Running
            : Between(on + ", a fixed 5 under prompt ", OrderChanges.PaperOnly) is { } five ? PickerNames.FixedFive(Numbered(five))
            : Between(on + ", its version under prompt ", OrderChanges.PaperOnly) is { } earlier ? PickerNames.Replaced(Numbered(earlier), names.Prompt is { } now ? Numbered(now) : null)
            : who == OrderChanges.PartnerWhoOn(indexName) ? PickerNames.Partner
            : null;
    }

    // Whether an order or trade is a version of the picker's kept on paper beside the running one, which a stock's page draws none
    // of: its trades page and its page of what changed do.
    // see: A stock's page draws the rules' trades and the AI stock picker's running version alone
    public static bool KeptBeside(OrderStatus state) => state.Family is null && ComingUp.OnPaperOnly(state.Who);

    public static OrderStatusBook OnAStocksPage(OrderStatusBook book) => new(book.Day, book.Recorded, [.. book.States.Where(state => !KeptBeside(state))]);

    // One card's heading for a buy several accounts hold alike: "Bounce in an uptrend, and The AI stock picker, version 2, running
    // since 23 Nov: the same trade", and on a page of two indexes the index every account is on once, after them all.
    public static string SameTradeHeading(IReadOnlyList<string> accounts)
    {
        var indexes = accounts.Select(account => IndexNamed.Match(account).Value).Distinct(StringComparer.Ordinal).ToArray();
        var index = indexes.Length == 1 ? indexes[0] : string.Empty;
        string[] names = [.. accounts.Select(account => account[..^index.Length])];

        return (names.Length == 1 ? names[0] : string.Join(", ", names.Take(names.Length - 1)) + ", and " + names[^1]) + index + ": the same trade";
    }

    static readonly System.Text.RegularExpressions.Regex IndexNamed = new(@"(?: on the S&P \d{3})?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // The account a card or a line names: the picker's by its version, any other by its rule, and its
    // index last on a page of more than one.
    static string AccountOn(OrderStatus state, IReadOnlyList<OrderStatus> states, Func<string, string?>? named) =>
        AccountNamed(state, named) + OnIndex(state.Index, states);

    public static string AccountNamed(OrderStatus state, Func<string, string?>? named) =>
        named?.Invoke(state.Who) ?? PickerNames.Drawn(OrderChanges.RuleOf(state.Who));

    // The line a card names the revision or the account that placed it by and where it stands: "Bought 27 Nov by Pullback
    // revision 7 · still held", "Bought 25 Sep by Pullback revision 3 · sold 2 Dec", "Waiting since 3 Dec · placed by
    // Pullback revision 7". What it paid and what it sold at stand each beside its own day beneath.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    public static string PlacedWords(OrderStatus state, bool picker, DateOnly? metAgain)
    {
        var by = picker ? "in its own account" : RevisionOf(state) is { } revision ? "by " + revision : "by its rule";
        var said = state.Kind switch
        {
            OrderStatus.Bought => $"Bought {Day(state.BoughtOn!.Value)} {by} · still held",
            OrderStatus.Sold => $"Bought {Day(state.BoughtOn!.Value)} {by} · sold {Day(state.On!.Value)}",
            OrderStatus.Waiting => $"Waiting since {Day(state.Listed)} · placed {by}",
            OrderStatus.NotRecorded when state.BoughtOn is { } bought => $"Bought {Day(bought)} {by} · the night of {Day(state.On!.Value)} has not finished writing it",
            OrderStatus.NotRecorded => $"Placed {Day(state.Listed)} {by} · the night of {Day(state.On!.Value)} has not finished writing it",
            _ => $"Placed {Day(state.Listed)} {by}",
        };

        return said + (metAgain is { } met ? $" · met the rules again {Day(met)}, no second order" : string.Empty);
    }

    // The revision a card names, with its rule as Accounts names it: "Pullback revision 7".
    static string? RevisionOf(OrderStatus state) =>
        state.Revision is { } revision
            ? (state.Family is { Length: > 0 } family ? MarkRenderer.FamilyName(family) + " " : string.Empty) + revision.ToLowerInvariant()
            : null;

    // The lines a card adds beneath its state.
    public static IReadOnlyList<string> NotesOf(OrderStatus state)
    {
        var notes = new List<string>();

        if (state is { Replaced: true } && RevisionOf(state) is { } named && state.Kind is OrderStatus.Bought or OrderStatus.Sold or OrderStatus.NotRecorded)
        {
            notes.Add(state.Kind == OrderStatus.Sold
                ? $"Bought by {named}, which a later revision has replaced; it ran to its own exit and counts in {named}'s record."
                : $"Bought by {named}, which a later revision has replaced; it runs to its own exit and counts in {named}'s record.");
        }

        if (state.AgainNote is { } again)
        {
            notes.Add(again + ".");
        }

        if (state.CloseStop is { } gap)
        {
            notes.Add($"Its stop is only ${Dollars(gap)} under its buy; orders placed from {Day(OrderGates.TooCloseFrom)} refuse a stop this close.");
        }

        return notes;
    }

    // An order that reached its price and was not bought, on or after the closest night, names itself in that night's place and
    // in place of the line saying no plan or trade stands:
    // "Bounce in an uptrend's order of 24 Nov: Reached its price on 10 Dec, not bought: no free cash in the account."
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    static string? ReachedOf(IReadOnlyList<OrderStatus> states, NearestNight? nearest, Func<string, string?>? named) =>
        states.Where(state => state is { Kind: OrderStatus.NotBought, ReachedOn: { } on } && (nearest is null || on >= nearest.Night)).MaxBy(state => state.ReachedOn) is { } reached
            ? AccountOn(reached, states, named) + "'s order of " + Day(reached.Listed) + ": " + reached.Words + "."
            : null;

    // A page holding the plans of more than one index names each account's index, a rule's or the AI stock picker's, so two
    // indexes' accounts of one setup read apart.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    static string OnIndex(string index, IReadOnlyList<OrderStatus> states) =>
        states.Select(one => one.Index).Append(index).Distinct(StringComparer.Ordinal).Skip(1).Any() ? " on the " + (EquityBrief.Web.App.Universes.ByCode(index)?.Name ?? index) : string.Empty;

    // "Closest it came: one check short of Bounce in an uptrend on 14 Nov, its dip too shallow."
    public static string Closest(NearestNight? nearest)
    {
        if (nearest is not { } near)
        {
            return "No night of the last 60 stored how close it came to a setup.";
        }

        var strategy = StrategyNames.Of(near.Family);
        var short_ = near.Missed == 1 ? "one check short" : near.Missed.ToString(CultureInfo.InvariantCulture) + " checks short";
        var why = ReaderWords.MissedBy(near.Family, near.Step, near.Reason) ?? (near.Reason is { Length: > 0 } ? near.Reason : near.Step);

        return $"Closest it came in the last 60 nights: {short_} of {strategy} on {Day(near.Night)}. {char.ToUpperInvariant(why[0])}{why[1..].TrimEnd('.')}.";
    }

    // What stood on the night a rule met the stock again: its order where no trade had bought by that night, else the trade held.
    static string MetAgainWords(OrderStatus? standing, DateOnly night) => standing switch
    {
        { Kind: OrderStatus.Waiting or OrderStatus.NotRecorded, BoughtOn: null } => $"Met the rules again; its order of {Day(standing.Listed)} still waiting",
        { Kind: OrderStatus.Bought or OrderStatus.NotRecorded or OrderStatus.Sold, BoughtOn: { } bought } when bought > night => $"Met the rules again; its order of {Day(standing.Listed)} still waiting",
        { Kind: OrderStatus.Bought or OrderStatus.NotRecorded or OrderStatus.Sold } => $"Met the rules again while its trade of {Day(standing.BoughtOn ?? standing.Listed)} was held",
        _ => "Met the rules again; no second order was placed",
    };

    static StockPlanView Plan(OrderStatus state, IReadOnlyList<OrderStatus> states, decimal? close, IReadOnlyList<MetAgainNight> metAgain, Func<OrderStatus, string?> odds, string universeWord, Func<string, string?>? named, DateOnly night, int? limit, StatementTrade? stated)
    {
        var own = named?.Invoke(state.Who);
        var picker = state.Family is null;
        var live = state.Kind is OrderStatus.Waiting or OrderStatus.Bought or OrderStatus.NotRecorded;
        var again = metAgain.Where(met => met.Index == state.Index && met.Family == state.Family && met.Night > state.Listed).Select(met => (DateOnly?)met.Night).DefaultIfEmpty().Max();
        var soFar = state.Kind == OrderStatus.Bought ? TradeWords.Moved(state, close) : null;
        var (what, result, hue) = Happened(state, states, soFar, stated);

        return new StockPlanView(OrderStatuses.PlanWord(state.Who, state.Listed), AccountOn(state, states, named), state.Kind, state.Listed)
        {
            Family = state.Family,
            Live = live,
            Picker = picker,
            State = state.Kind switch
            {
                OrderStatus.Waiting => "Waiting to buy",
                OrderStatus.Bought => "Still held",
                _ => OrderStatuses.Label(state.Kind),
            },
            Placed = PlacedWords(state, picker, live ? again : null),
            Notes = NotesOf(state),
            BuyLabel = state.Kind switch
            {
                OrderStatus.Bought or OrderStatus.Sold => "Bought at",
                OrderStatus.Waiting when state.Ranged => "Buys up to",
                OrderStatus.Waiting when state.Price is not null => "Buy limit",
                _ => "Buys",
            },
            BuyWords = state.Kind switch
            {
                OrderStatus.Bought or OrderStatus.Sold => "$" + Dollars(state.Paid!.Value),
                OrderStatus.Waiting when state.Price is { } price => "$" + Dollars(price) + (state.LastDay is { } last ? " until " + Day(last) : string.Empty),
                OrderStatus.Waiting => "at the next open",
                _ => "not recorded yet",
            },
            Money = state.Kind is OrderStatus.NotRecorded ? null : state.Money,
            Buy = state.Paid ?? state.Price,
            Stop = state.Stop,
            TakeProfit = state.TakeProfit,
            SoFar = soFar,
            Stated = stated,
            Odds = state.Kind == OrderStatus.Waiting ? odds(state) : null,
            PlanHref = state is { Kind: OrderStatus.Waiting, Family: not null } ? MarkRenderer.PlanHref(state.Ticker, universeWord) : null,
            What = state.AgainNote is { } twice ? what + ". " + twice : what,
            Result = result,
            Hue = hue,
            Flag = FlagOf(state, picker, own),
            Until = state.EndedOn,
            StatusKey = OrderStatuses.Key(state.Who, state.Ticker, state.Listed),
            Words = state.Words,
            // see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
            Bought = TradeWords.Bought(state),
            Sold = TradeWords.Sold(state),
            Now = NowWords(state, close, soFar, stated),
            Made = MadeWords(state),
            Held = TradeWords.Held(state, night, limit),
            Index = EquityBrief.Web.App.Universes.ByCode(state.Index)?.Name ?? state.Index,
            Row = EquityBrief.Web.App.SinglePageApp.TradeRow(state),
            ReplayHref = EquityBrief.Web.App.SinglePageApp.ReplayHref(state),
            NightHref = EquityBrief.Web.App.SinglePageApp.PickedNight(state),
        };
    }

    // A sold trade's shares and what it made, the sum its account holds where one is given and the night's own figure otherwise,
    // in whole dollars as Closed trades and the picker's trades draw it.
    // see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
    public static string? SoldMoney(OrderStatus state, decimal? result)
    {
        if (state.Money is not { } money || money.LastIndexOf(", ", StringComparison.Ordinal) is not (>= 0 and var at))
        {
            return state.Money;
        }

        return (result ?? (decimal.TryParse(money[(at + 2)..].Replace("$", string.Empty, StringComparison.Ordinal), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var said) ? said : null)) is { } made
            ? money[..(at + 2)] + EquityBrief.Core.SignedFigure.Of(Math.Round(made, 0, MidpointRounding.AwayFromZero), EquityBrief.Core.SignedFigure.Whole)
            : money;
    }

    // The trading days an open trade may be held: its plan's own for a rule's, and the hold the AI stock picker chose for one of
    // the picker's, read off the picks its own account trades; none for a book's, which holds until its own rule sells it.
    public static int? LimitOf(OrderStatus state, IReadOnlyList<PlannedTradeRow> planned, IReadOnlyList<JudgePickRow> picks) =>
        state.Kind != OrderStatus.Bought || HowItSells.IsBook(state.Family) ? null
        : state.Family is { } family ? planned.FirstOrDefault(row => row.Index == state.Index && row.Family == family && row.Ticker == state.Ticker && row.Listed == state.Listed)?.Cap
        : state.Who.StartsWith(OrderChanges.PartnerWho, StringComparison.Ordinal) ? JudgeMenu.HoldOf(PartnerPicks.Hold)?.Sessions
        : picks.Where(pick => pick.Ticker == state.Ticker && pick.Session == state.Listed && TradedBy(state, pick)).Select(pick => JudgeMenu.HoldOf(pick.Hold)?.Sessions).Distinct().ToArray() is [{ } one] ? one
        : null;

    // Whether a pick is one the picker's account a trade stands in trades, as its orders are read: a paper version's own runs
    // for its number, and the running version's runs for the picker's account and, by their prompt, for an earlier version's and
    // the fixed 5's. Two versions pick one stock on one night at holds of their own.
    static bool TradedBy(OrderStatus state, JudgePickRow pick)
    {
        var name = Core.Candidates.OwnStepCandidate.NameOf(state.Index);

        return !pick.Replayed && pick.RunIndex == state.Index
            && (PaperReads.PaperNumber(pick.RunId) is { } number ? state.Who == OrderChanges.VersionWho(number, name)
                : pick.Standing is null or "running" && (state.Who == OrderChanges.Picker + " on the " + name
                    || pick.Version is { } prompt && (state.Who == OrderChanges.EarlierWho(prompt, name) || state.Who == OrderChanges.FixedFiveWho(prompt, name))));
    }

    // How an open trade stands at the last close: the price and its move since the buy, and where no account's statement holds the
    // trade what that comes to before any trading cost, each part it has sold counted at its own price; the statement's money is
    // drawn beside it on a line of its own.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string? NowWords(OrderStatus state, decimal? close, double? soFar, StatementTrade? stated) =>
        state.Kind != OrderStatus.Bought || close is not { } now ? null
        : "$" + Dollars(now)
            + (soFar is { } moved ? " · " + Signed(moved) + " in price since it was bought" : string.Empty)
            + (stated is null && TradeWords.SoFar(state, close) is { } made ? " · " + Core.SignedFigure.Of(made, Core.SignedFigure.Whole) + " " + EquityBrief.Web.App.SinglePageApp.BeforeCosts : string.Empty);

    // What a sale's price came to beside its money: its move from the buy, and its result for each dollar its plan risked.
    static string? MadeWords(OrderStatus state) =>
        state.Kind != OrderStatus.Sold || TradeWords.Moved(state, null) is not { } moved ? null
        : Signed(moved) + " in price"
            + (TradeWords.PerDollar(state) is { } each ? " · " + Core.SignedFigure.Of(each, Core.SignedFigure.Cents) + " per $1 risked" : string.Empty);

    // A flag's words name the account that holds the plan and what became of it: "New high, bought", "The AI
    // stock picker, version 2, running since 23 Nov, bought".
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    static string FlagOf(OrderStatus state, bool picker, string? named = null)
    {
        var account = named ?? (picker ? EquityBrief.Web.App.SinglePageApp.OrderTabFor(state.Who).Name : SetupNames.ShortOf(state.Family!));
        var became = state.Kind switch
        {
            OrderStatus.Waiting or OrderStatus.NotRecorded => "waiting",
            OrderStatus.Bought or OrderStatus.Sold => "bought",
            _ => MetAgain(state) ? "met again" : "no trade",
        };

        return account + ", " + became;
    }

    // Whether a rule met the stock again and placed nothing: its account held it, or its own earlier trade or order still stood.
    static bool MetAgain(OrderStatus state) => state.RawReason is Core.Cards.PaperAccount.HeldAlready or PaperBooks.NoOrderPlaced;

    // What became of one plan in words, what it came to, and that figure's hue.
    static (string What, string Result, string? Hue) Happened(OrderStatus state, IReadOnlyList<OrderStatus> states, double? soFar, StatementTrade? stated)
    {
        switch (state.Kind)
        {
            case OrderStatus.Waiting:
                return ("Waiting to buy" + (state.Price is { } price ? " at $" + Dollars(price) : " at the next open"), "open", null);

            case OrderStatus.NotRecorded:
                return (state.BoughtOn is { } held ? $"Bought {Day(held)} at ${Dollars(state.Paid!.Value)}" : "Not recorded yet", "open", null);

            case OrderStatus.Bought:
                return stated?.Fraction is { } share
                    ? ($"Bought {Day(state.BoughtOn!.Value)} at ${Dollars(state.Paid!.Value)}", Signed(share) + " " + MarkRenderer.OfCostSaid(stated), stated.Result >= 0m ? "gain" : "loss")
                    : ($"Bought {Day(state.BoughtOn!.Value)} at ${Dollars(state.Paid!.Value)}", soFar is { } far ? Signed(far) + " in price, so far" : "open", soFar is { } at ? at >= 0 ? "gain" : "loss" : null);

            case OrderStatus.Sold:
                var made = TradeWords.Moved(state, null) ?? 0;
                // see: A trade's result per $1 risked is read in its own plan's risk, the same figure on every page
                var risked = TradeWords.PerDollar(state);

                return (
                    $"Bought {Day(state.BoughtOn!.Value)} at ${Dollars(state.Paid!.Value)}, sold {Day(state.On!.Value)} at ${Dollars(state.SoldAt!.Value)}{(state.SoldOn is { } why ? " " + why : string.Empty)}",
                    risked is { } each ? Core.SignedFigure.Of(each, Core.SignedFigure.Cents) + " per $1 risked" : stated?.Fraction is { } ofCost ? Signed(ofCost) + " " + MarkRenderer.OfCostSaid(stated) : Signed(made) + " in price",
                    // Coloured by the money it made after its trading costs where its account's is kept, and by its price's move otherwise.
                    (state.Money is { Length: > 0 } money ? !money.Contains(", -$", StringComparison.Ordinal) : made >= 0) ? "gain" : "loss");

            case OrderStatus.Expired or OrderStatus.Cancelled:
                return (state.Words, "no trade", null);

            default:
                if (MetAgain(state))
                {
                    var standing = states.FirstOrDefault(other => other != state && other.Who == state.Who && other.Listed < state.Listed && !other.Unbought);

                    return (MetAgainWords(standing, state.Listed), standing is null or { Kind: OrderStatus.Sold } ? "no trade" : "open", null);
                }

                if (state.ReachedOn is not null)
                {
                    return (state.Words, "no trade", null);
                }

                var reason = state.Reason ?? "no reason recorded";

                return (state.RawReason == OrderGates.TooClose ? "Not placed: " + reason.Replace(", so it was not placed", string.Empty, StringComparison.Ordinal) : $"Not bought{(state.On is { } on ? " by " + Day(on) : string.Empty)}: {reason}", "no trade", null);
        }
    }

    static string Signed(double share) => Core.SignedFigure.Of(share * 100, "0.0") + "%";

    static string Dollars(decimal price) => price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}
