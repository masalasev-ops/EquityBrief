using EquityBrief.Core.Bars;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Prices;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Each rule's running revision's and each variant's orders as its Waiting to buy and Left the waiting list tabs draw them, under the
// account's key: an order still waiting with its price, the night's close, the stop and the one take-profit its plan works from
// that price and its last session; and an order that left the list in the last five trading days, bought at its fill or cancelled
// at its last session. A stock a rule kept with no plan waits on the next open in the words its account stored. An order an earlier
// revision placed is on none of them.
// see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public static class RevisionScreen
{
    public static PaperPageView WithOrders(
        PaperPageView page,
        IReadOnlyList<PaperAccountSource> sources,
        IReadOnlyList<PlannedTradeRow> planned,
        DateOnly night,
        IReadOnlyList<DateOnly> sessions,
        Func<string, DateOnly, decimal?> close,
        Func<string, string?> company,
        OrderStatusBook? statuses = null)
    {
        var waiting = new Dictionary<string, List<WaitingRowView>>(StringComparer.Ordinal);
        var left = new Dictionary<string, List<LeftOrderView>>(StringComparer.Ordinal);
        var profitFrom = new Dictionary<string, string>(StringComparer.Ordinal);
        DateOnly[] recent = [.. sessions.Where(session => session <= night).OrderDescending().Take(LeftOrderView.Sessions)];
        var since = recent.Length > 0 ? recent.Min() : night;

        foreach (var account in sources.Where(one => one.Standing != PaperAccountView.You))
        {
            var owner = account.Listed is { } listed && !listed.StartsWith(ReadApi.PageList + " ", StringComparison.Ordinal) ? listed : account.Words;

            bool Replaced(DateOnly placed) => !(account.Since is { } start && placed >= start) && account.Revisions.Any(revision => revision.From <= placed);

            var rows = planned.Where(row => string.Equals(row.Owner, owner, StringComparison.Ordinal) && row.Listed <= night && !Replaced(row.Listed)).ToArray();
            var covered = new HashSet<(string, DateOnly)>();

            string RevisionAt(DateOnly placed) => PaperBooks.VersionAt(account.Revisions, placed);

            foreach (var row in rows)
            {
                covered.Add((row.Ticker, row.Listed));
                var last = PlannedTrades.LastDay(row.Listed, row.Order.Window);
                // The one record is the live rule's account's alone: a variant's order of the same pick has its own price, stop and
                // take-profit, so it reads as its own plan stands and takes neither the live order's fate nor its shares, but for a
                // night still being written, which is written for both.
                // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
                var status = statuses?.OfFamily(row.Family, row.Ticker, row.Listed) is { } recorded && (row.Live || recorded.Kind == OrderStatus.NotRecorded) ? recorded : null;

                if (row.Fill is not null && row.EndedOn is null && PlannedTrades.TakeProfitFromWords(row) is { } placedBy)
                {
                    profitFrom[ProfitKey(account.Key, row.Ticker, row.Listed)] = placedBy;
                }

                // An order that left the list unbought, as the account answers it: its plan placed no price, its revision was
                // replaced, its window passed, or the account bought none of it.
                if (Unbought(row, night, sessions, status) is { } gone)
                {
                    if (gone.On >= since && gone.On <= night)
                    {
                        Add(left, account.Key, new LeftOrderView(row.Ticker, gone.On, false, gone.Words, RevisionAt(row.Listed)) { Status = status });
                    }
                }
                else if (Waits(row, status))
                {
                    var exit = PlannedTrades.ExitOf(row);

                    Add(waiting, account.Key, new WaitingRowView(
                        row.Ticker,
                        company(row.Ticker),
                        row.Listed,
                        PlannedTrades.Price(row),
                        close(row.Ticker, night),
                        PlannedTrades.Price(row) is null ? null : PlannedTrades.StopOf(row),
                        exit?.First is { } first ? Statistic.ToPrice(first) : null,
                        exit?.FirstIsPart ?? false,
                        PlannedTrades.Price(row) is null ? null : last,
                        PlannedTrades.Price(row) is null ? null : ExchangeClosures.SessionsUntil(night, last),
                        PlannedTrades.Price(row) is null ? EquityBrief.Core.Cards.PaperAccount.Waiting : row.Order.PlacesNoPrice() ? PlanOrderWords.NotFilledOf(row.Order) : null,
                        RevisionAt(row.Listed)) { TakeProfitFrom = PlannedTrades.TakeProfitFromWords(row), Ranged = row.Order.Range is not null, Status = status });
                }
                else if (BoughtOf(row, status) is var (filled, fill) && filled >= since && filled <= night && PlannedTrades.BuysAtAPrice(row))
                {
                    Add(left, account.Key, new LeftOrderView(row.Ticker, filled, true, BoughtWords(row, filled, fill, soldSince: false), RevisionAt(row.Listed)) { Status = status });
                }
            }

            // A stock kept with no plan, to buy at the next open, as its account stored it. One that ended with nothing bought, the news
            // holding it back on both its mornings or its price never in its range, has left the list and waits no more.
            // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
            // One its rule placed no order for never waited.
            foreach (var (ticker, placed, why) in account.Unfilled ?? [])
            {
                if (covered.Contains((ticker, placed)) || placed > night || why == PaperBooks.NoOrderPlaced || Replaced(placed))
                {
                    continue;
                }

                var status = statuses?.OfFamily(account.Family, ticker, placed) is { } recorded && (account.Standing is PaperAccountView.Live or PaperAccountView.Provisional || recorded.Kind == OrderStatus.NotRecorded) ? recorded : null;

                if (EndedUnbought(ticker, placed, why, status) is { } gone)
                {
                    if (gone.On >= since && gone.On <= night)
                    {
                        Add(left, account.Key, new LeftOrderView(ticker, gone.On, false, gone.Words, RevisionAt(placed)) { Status = status });
                    }
                }
                else if (status is null || status.StillToBuy)
                {
                    // A monthly strategy's order names the most it pays and its last day, as its state holds them.
                    // see: A page states the settings its strategy runs with, and a check reads each beside its rule
                    var ranged = status is { Ranged: true, Price: not null } inRange ? inRange : null;
                    var lastDay = status?.LastDay ?? (HowItSells.IsBook(account.Family) ? EquityBrief.Core.Loop.BookRanges.LastDay(account.Family!, placed) : null);

                    Add(waiting, account.Key, new WaitingRowView(ticker, company(ticker), placed, ranged?.Price, close(ticker, night), null, null, false, lastDay, lastDay is { } ends ? ExchangeClosures.SessionsUntil(night, ends) : null, ranged is null ? why : null, RevisionAt(placed))
                    {
                        Status = status,
                        Ranged = ranged is not null,
                        SetAsItBuys = HowItSells.IsBook(account.Family),
                    });
                }
            }
        }

        return page with
        {
            Waiting = waiting.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<WaitingRowView>)[.. pair.Value.OrderBy(row => row.AboveBuy is null ? 1 : 0).ThenBy(row => row.AboveBuy).ThenBy(row => row.Placed).ThenBy(row => row.Ticker, StringComparer.Ordinal)], StringComparer.Ordinal),
            Left = left.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<LeftOrderView>)[.. pair.Value.OrderByDescending(row => row.On).ThenBy(row => row.Ticker, StringComparer.Ordinal)], StringComparer.Ordinal),
            ProfitFrom = profitFrom,
        };
    }

    // The key an open trade's take-profit words are kept under: its account's key, its stock and the night that listed it.
    public static string ProfitKey(string account, string ticker, DateOnly listed) => PaperPageView.ProfitKey(account, ticker, listed);

    // The running rules' orders and trades that moved in the last five trading days, newest first, which Home and Tonight draw
    // under their waiting cards: each order bought at its fill, or left unbought with why; and from the operator's correction
    // of 2026-11-24, item 5, every live rule's buy at the open and every sale, each revision's, the Fundamentals family's
    // among them, read from the same trades as Paper trading.
    // see: Home's left notes name every live rule's buy and sale and every order that left unbought, with why
    public static IReadOnlyList<LeftOrderView> LeftOf(IReadOnlyList<PlannedTradeRow> planned, DateOnly night, IReadOnlyList<DateOnly> sessions, IReadOnlyList<PaperAccountSource>? accounts = null, OrderStatusBook? statuses = null)
    {
        DateOnly[] recent = [.. sessions.Where(session => session <= night).OrderDescending().Take(LeftOrderView.Sessions)];
        var since = recent.Length > 0 ? recent.Min() : night;
        var left = new List<LeftOrderView>();
        var noted = new HashSet<(string Ticker, DateOnly Bought)>();
        var ordered = planned.Where(row => row.Live).Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet();

        foreach (var row in planned.Where(row => row.Live).GroupBy(row => (row.Family, row.Ticker, row.Listed)).Select(group => group.First()))
        {
            var status = statuses?.OfFamily(row.Family, row.Ticker, row.Listed);

            if (BoughtOf(row, status) is var (filled, fill) && PlannedTrades.BuysAtAPrice(row))
            {
                noted.Add((row.Ticker, filled));

                if (filled >= since && filled <= night)
                {
                    var soldSince = status is { Kind: OrderStatus.Sold } || (status is null && row.EndedOn is { } ended && ended <= night);

                    left.Add(new LeftOrderView(row.Ticker, filled, true, BoughtWords(row, filled, fill, row.Order.Range is not null && soldSince), string.Empty)
                    {
                        Family = row.Family,
                        Listed = row.Listed,
                        Price = fill,
                        Result = row.Order.Range is not null ? "Within its range. " + (soldSince ? "Sold since." : "Now under Open trades.") : BoughtResult(fill, PlannedTrades.Price(row), soldSince),
                        Status = status,
                    });
                }
            }
            else if (Unbought(row, night, sessions, status) is { } gone && gone.On >= since && gone.On <= night)
            {
                var unplaced = row.Order.PlacesNoPrice();

                left.Add(new LeftOrderView(row.Ticker, gone.On, false, gone.Words, string.Empty)
                {
                    Family = row.Family,
                    Listed = row.Listed,
                    Unplaced = unplaced,
                    Price = unplaced ? null : PlannedTrades.Price(row),
                    Result = Why(row.Ticker, gone.Words),
                    Status = status,
                });
            }
        }

        // The running rules' trades, those a replay reproduced from before the running revision among them, each labelled with the
        // revision it was made under, and those a rule bought before its first registration, on a night before that registration all
        // of them, the same trades the night's count of open trades reads. A replaced revision's are on its own page alone.
        // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
        // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
        foreach (var account in (accounts ?? []).Where(one => one.Standing is PaperAccountView.Live or PaperAccountView.Provisional))
        {
            var runningRevision = account.Revisions.Count > 0 ? account.Revisions[^1].Number : (int?)null;
            string? UnderOf(DateOnly listed) =>
                account.Standing is PaperAccountView.Provisional ? PaperBooks.BeforeRegistration
                : runningRevision is not { } running ? null
                : account.Revisions.LastOrDefault(revision => revision.From <= listed) is not { } at ? PaperBooks.BeforeRegistration
                : at.Number != running ? at.Name
                : null;
            var held = account.Trades.Select(one => (one.Trade, (string?)null))
                .Concat(account.Same.Select(one => (one.Trade, (string?)PaperBooks.VersionAt(account.Revisions, one.Trade.Listed ?? one.Trade.Bought))));
            var seen = new HashSet<(string, DateOnly)>();

            foreach (var (trade, version) in held)
            {
                var listed = trade.Listed ?? trade.Bought;

                if (!seen.Add((trade.Ticker, listed)))
                {
                    continue;
                }

                var under = UnderOf(listed);

                // A trade the account has not bought, or the night has not finished writing, is no buy and no sale here: the
                // account's answer from the one read of every order's state rules over the trades the store holds.
                // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
                var status = statuses?.OfFamily(account.Family, trade.Ticker, listed);

                if (status is { Kind: OrderStatus.NotRecorded or OrderStatus.Waiting } or { Unbought: true })
                {
                    continue;
                }

                if (trade.Bought >= since && trade.Bought <= night && noted.Add((trade.Ticker, trade.Bought)))
                {
                    var soldSince = trade.Ended is { } sold && sold <= night;

                    // A book's order buys at the open inside its range and at its top over it, the page's own S&P 500 book's from its
                    // first ranged night.
                    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
                    var ranged = EquityBrief.Core.Loop.BookRanges.RangedFamily(account.Family, listed) && (account.Listed is not null || listed >= EquityBrief.Core.Loop.BookRanges.PageBookFrom);

                    left.Add(new LeftOrderView(trade.Ticker, trade.Bought, true, LeftOrderView.BoughtAtOpenWords(trade.Ticker, trade.Bought, trade.Buy, soldSince, under, ranged), version ?? string.Empty)
                    {
                        Family = account.Family,
                        Listed = listed,
                        Price = trade.Buy,
                        Result = (ranged ? "Within its range. " : "At the open. ") + (soldSince ? "Sold since." : "Now under Open trades."),
                        Under = under,
                        Status = status,
                    });
                }

                if (trade.Ended is { } ended && ended >= since && ended <= night && trade.Sale is { } sale)
                {
                    left.Add(new LeftOrderView(trade.Ticker, ended, false, LeftOrderView.SoldWords(trade.Ticker, ended, sale, trade.Buy, under), version ?? string.Empty)
                    {
                        Family = account.Family,
                        Listed = listed,
                        Sold = true,
                        Price = sale,
                        Result = trade.Buy > 0m ? FormattableString.Invariant($"{(sale / trade.Buy - 1m) * 100m:+0.0;-0.0;0.0}% in price on its buy of ${trade.Buy:N2}.") : "Sold.",
                        Under = under,
                        Status = status,
                    });
                }
            }

            // An order of a stock kept with no plan that its account ended with nothing bought, which no plan's row above holds: the
            // news held it back on both its mornings, or its price never came into its range.
            foreach (var (ticker, listed, why) in (account.Unfilled ?? []).Where(one => one.Why != PaperBooks.NoOrderPlaced && !ordered.Contains((account.Family, one.Ticker, one.Listed))))
            {
                if (statuses?.OfFamily(account.Family, ticker, listed) is { Unbought: true } status
                    && EndedUnbought(ticker, listed, why, status) is { } gone && gone.On >= since && gone.On <= night)
                {
                    left.Add(new LeftOrderView(ticker, gone.On, false, gone.Words, string.Empty)
                    {
                        Family = account.Family,
                        Listed = listed,
                        Result = Why(ticker, gone.Words),
                        Status = status,
                    });
                }
            }
        }

        return [.. left.OrderByDescending(row => row.On).ThenBy(row => row.Ticker, StringComparer.Ordinal)];
    }

    // A plan's buy in the words of its kind: a buy in a range as a book's is said, any other by the price it waited for.
    // see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
    static string BoughtWords(PlannedTradeRow row, DateOnly on, decimal fill, bool soldSince) =>
        row.Order.Range is not null
            ? LeftOrderView.BoughtAtOpenWords(row.Ticker, on, fill, soldSince, ranged: true)
            : LeftOrderView.BoughtWords(row.Ticker, on, fill, PlannedTrades.Price(row));

    // An order's buy in words: under its buy price at the open, at its buy price, or at the open with none; and whether it has
    // sold since.
    static string BoughtResult(decimal fill, decimal? price, bool soldSince) =>
        (price is { } level && fill < level
            ? FormattableString.Invariant($"Opened under its buy price of ${level:N2}.")
            : price is { } at ? FormattableString.Invariant($"The price fell to its buy price of ${at:N2}.") : "At the open.")
        + (soldSince ? " Sold since." : " Now under Open trades.");

    // Why an order left unbought, its stock and the word before the colon taken off: "Not bought by its last day, 21 Dec.".
    static string Why(string ticker, string words)
    {
        var said = words.StartsWith(ticker + " ", StringComparison.Ordinal) ? words[(ticker.Length + 1)..] : words;
        var colon = said.IndexOf(": ", StringComparison.Ordinal);
        var reason = colon >= 0 && colon < 20 ? said[(colon + 2)..] : said;

        return reason.Length == 0 ? reason : char.ToUpperInvariant(reason[0]) + reason[1..];
    }

    // An order's state as the account answers it in the one read of each order's state, which every list here reads: whether it
    // still waits, not recorded yet counting as waiting; the day and the price the account bought it at; and why and when it
    // left unbought. Where the read holds no state for it, its plan's own reading stands.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    static bool Waits(PlannedTradeRow row, OrderStatus? status) =>
        status is null ? PlannedTrades.IsWaiting(row) : status.StillToBuy;

    static (DateOnly On, decimal Paid)? BoughtOf(PlannedTradeRow row, OrderStatus? status) =>
        status is null
            ? row.FilledOn is { } filled && row.Fill is { } fill ? (filled, fill) : null
            : status is { Kind: OrderStatus.Bought or OrderStatus.Sold, BoughtOn: { } on, Paid: { } paid } ? (on, paid) : null;

    static (DateOnly On, string Words)? Unbought(PlannedTradeRow row, DateOnly night, IReadOnlyList<DateOnly> sessions, OrderStatus? status) =>
        status is null ? LeftUnbought(row, night, sessions)
        : status.Unbought
            ? status.ReachedOn is { } reached ? (reached, row.Ticker + ": " + status.Words + ".")
                : LeftUnbought(row, night, sessions) is { } planned ? planned : (status.On ?? night, row.Ticker + " not bought: " + status.Reason + ".")
            : null;

    // The day an order of a stock kept with no plan ended with nothing bought, and why: as its account answers it in the one read of
    // each order's state, and as its account stored it where the read holds none; none while it can still buy.
    static (DateOnly On, string Words)? EndedUnbought(string ticker, DateOnly placed, string why, OrderStatus? status) =>
        status is not null
            ? status.Unbought ? (status.On ?? placed, ticker + " not bought: " + HeldWords.Because(status.Reason ?? "no reason recorded") + ".") : null
            : why == EquityBrief.Core.Cards.PaperAccount.Waiting || PlanOrderWords.IsWaiting(why) ? null
            : (PlanOrderWords.LastDay(placed, OrderStatuses.StoodToItsEnd(why) ? EquityBrief.Core.Loop.BuyRanges.OrderSessions : 1), ticker + " not bought: " + HeldWords.Because(OrderStatuses.ReasonOf(why)) + ".");

    // Why an order of a live rule's plan left the waiting list unbought, and on which session; none while it waits and once it
    // is bought: its plan placed no price, on its own night; its revision was replaced, on the session its fill row said so;
    // or its window passed, at its last session.
    public static (DateOnly On, string Words)? LeftUnbought(PlannedTradeRow row, DateOnly night, IReadOnlyList<DateOnly> sessions)
    {
        if (row.Fill is not null)
        {
            return null;
        }

        if (row.Order.PlacesNoPrice())
        {
            return (row.Listed, row.Ticker + " not placed: " + PlanOrderWords.NotFilledOf(row.Order));
        }

        if (row.NotFilled && PlanOrderWords.IsReplaced(row.Why))
        {
            var written = row.WhyOn is { } on && on < night ? on : night;

            return (sessions.Where(session => session <= written).DefaultIfEmpty(written).Max(), row.Ticker + " " + row.Why + ".");
        }

        if (row.NotFilled && HeldWords.Is(row.Why))
        {
            return (PlannedTrades.EndedUnfilledOn(row.Listed, row.Order, row.Why, row.WhyOn), row.Ticker + " not bought: " + row.Why + ".");
        }

        if (row.NotFilled && PlanOrderWords.IsOutsideItsRange(row.Why))
        {
            return (PlannedTrades.EndedUnfilledOn(row.Listed, row.Order, row.Why, row.WhyOn), row.Ticker + " " + row.Why + ".");
        }

        if (row.NotFilled)
        {
            var last = PlannedTrades.LastDay(row.Listed, row.Order.Window);

            return (last, LeftOrderView.CancelledWords(row.Ticker, last));
        }

        return null;
    }

    // A stock's open trades and waiting orders in every rule's and book's account on every index, as the top of its page names
    // them, read off the night's record of every plan's state and nothing worked out again: the revision or the account that
    // placed each, its price, stop and one take-profit as the record holds them, its days left and where it stands tonight. A
    // plan's row is read only for its sale notes and its time limit.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public static IReadOnlyList<NameTradeView> NameTrades(string ticker, IReadOnlyList<OrderStatus> states, IReadOnlyList<PlannedTradeRow> planned, DateOnly night, decimal? close)
    {
        var rows = new List<NameTradeView>();
        var plans = planned.Where(one => one.Ticker == ticker).GroupBy(one => (one.Family, one.Listed)).ToDictionary(group => group.Key, group => group.First());

        foreach (var state in states.Where(one => one.Ticker == ticker && one.Family is not null && (one.Kind is OrderStatus.Waiting or OrderStatus.Bought || one is { Kind: OrderStatus.NotRecorded, BoughtOn: not null })))
        {
            var row = plans.GetValueOrDefault((state.Family!, state.Listed));
            var waiting = state.Kind == OrderStatus.Waiting;
            var stop = state.Stop;
            var take = state.TakeProfit;
            var price = waiting ? state.Price : state.Paid;
            int? left = waiting
                ? state.LastDay is { } lastDay ? ExchangeClosures.SessionsUntil(night, lastDay) : null
                : state.BoughtOn is { } bought && row is not null && EquityBrief.Core.Cards.PaperAccount.HeldDays(bought, night) is { } held ? Math.Max(0, row.Cap - held) : null;
            string Away(decimal? to, string what) =>
                close is { } now && to is { } at && now > 0m ? FormattableString.Invariant($"{Math.Abs(Statistic.FromRatio((at / now) - 1m)) * 100:0.0}% {(at >= now ? "above" : "below")} the last close, {what}") : string.Empty;
            var standing = waiting
                ? price is { } buy && close is { } last && buy > 0m ? FormattableString.Invariant($"The last close stands {Math.Abs(Statistic.FromRatio((last / buy) - 1m)) * 100:0.0}% {(last >= buy ? "above" : "below")} its buy price.") : "It buys at the next open."
                : string.Join("; ", new[] { Away(stop, "its stop"), Away(take, "its take-profit") }.Where(part => part.Length > 0)) is { Length: > 0 } said ? Capitalise(said) + "." : "Held.";

            // From the operator's correction of 2026-11-24 a waiting order's sale notes, as its card on Home drew them before.
            var notes = waiting && row is not null && CardScreen.PlanOf(row.Order).Sale is { } sale
                ? string.Join(" ", MarkRenderer.PlanSaleLines(sale).Select(line => line.Note).Where(note => !string.IsNullOrWhiteSpace(note)))
                : string.Empty;

            rows.Add(new NameTradeView(state.Family!, state.Revision ?? OrderChanges.RuleOf(state.Who), waiting, state.Listed, state.BoughtOn, price, stop, take, left, close, standing)
            {
                TakeProfitNote = notes.Length > 0 ? notes : null,
                Status = state,
            });
        }

        return rows;
    }

    static string Capitalise(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    // Each running rule's plan rows by its account's key, with how its account sizes a trade at the risk the settings state, and every
    // variant's by its own key.
    public static IReadOnlyDictionary<string, PlanRowsView> Plans(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<CandidateRow> register, string index, decimal risk)
    {
        var plans = new Dictionary<string, PlanRowsView>(StringComparer.Ordinal);

        foreach (var source in sources.Where(one => one.Standing != PaperAccountView.You))
        {
            var standing = register.LastOrDefault(row => row.Event == EquityBrief.Core.Candidates.CandidateFamily.Registered && string.Equals(row.Candidate, source.Words, StringComparison.Ordinal));

            var rows = PlanRows(source.Family, index, standing, source.Revisions.LastOrDefault()?.From);

            if (source.Standing != PaperAccountView.Variant)
            {
                rows = rows with { Sizes = HowItSizes.Of(source.Family, risk, PartsOf(source.Family, standing)) };
            }

            plans[source.Key] = source.Standing == PaperAccountView.Live && standing is not null && Planned(standing) ? rows with { Profit = rows.Profit + ChosenExit } : rows;
        }

        return plans;
    }

    // What changed going into each running rule's revision, in plain words by its account's key, read off its registrations as its
    // revisions are; none for one on its first settings.
    // see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
    public static IReadOnlyDictionary<string, EquityBrief.Core.Candidates.PlainChange> Changed(IReadOnlyList<PaperAccountSource> sources, IReadOnlyList<CandidateRow> register, string index)
    {
        var changed = new Dictionary<string, EquityBrief.Core.Candidates.PlainChange>(StringComparer.Ordinal);

        foreach (var source in sources.Where(one => one.Standing == PaperAccountView.Live && one.Revisions.Count > 1))
        {
            CandidateRow[] lineage = [.. RuleRegister.Registrations(source.Family, index == EquityBrief.Core.Families.QualityRule.LargeIndex, OwnStepCandidate.NameOf(index), register).Where(row => FamilyRecords.IsLive(row.Candidate))];
            var revisions = PaperBooks.RevisionsOf(lineage);

            if (revisions.FirstOrDefault(one => one.Number == source.Revisions[^1].Number) is { } running
                && EquityBrief.Core.Candidates.PlainChanges.Of(lineage[0].Evaluator, running, revisions) is { } change)
            {
                changed[source.Key] = change;
            }
        }

        return changed;
    }

    // The parts Quality at a fair price's account is split into, the holdings its registration states; no other rule states any.
    static int? PartsOf(string family, CandidateRow? row) =>
        family == EquityBrief.Core.Families.QualityRule.Name && row is not null
            && EquityBrief.Core.Candidates.CandidateEvaluator.Read(row.Parameters).TryGetValue(EquityBrief.Core.Candidates.QualityCandidate.BookParameter, out var held)
            ? (int)held
            : null;

    // Whether a registration states a plan the test of its buy and sell points chose.
    static bool Planned(CandidateRow row)
    {
        try
        {
            return EquityBrief.Core.Loop.PlanHook.Of(EquityBrief.Core.Candidates.CandidateEvaluator.Read(row.Parameters)) is not null;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // A revision's plan in five plain rows, read from its registration: what it looks for, how it buys, when it sells at a
    // loss, when it takes profit and its time limit, the take-profit row naming the one way its trades take profit. A book's says
    // whether it sells at that close or at the next open, by the night the revision started, and that it buys in its range where the
    // revision started on or after the first ranged night.
    // see: A trade under a plan names the one exit its walk sells by on every page, read from its plan and never from a stored target
    // see: One function states how an account sells and every page states an exit by it
    public static PlanRowsView PlanRows(string family, string index, CandidateRow? row, DateOnly? from = null)
    {
        var atThatClose = HowItSells.AtThatClose(family, from);
        var sells = HowItSells.AsOpening(atThatClose);
        var parameters = row is null ? new Dictionary<string, double>() : EquityBrief.Core.Candidates.CandidateEvaluator.Read(row.Parameters);
        var chips = row is null ? [] : RuleRegister.ChipsOf(row);
        EquityBrief.Core.Loop.PlanCombination? plan;

        try
        {
            plan = EquityBrief.Core.Loop.PlanHook.Of(parameters);
        }
        catch (ArgumentException)
        {
            plan = null;
        }
        var keptUnderItsAverage = family == EquityBrief.Core.Families.HeavyweightRule.Name && parameters.TryGetValue(EquityBrief.Core.Candidates.IndexHeavyweightCandidate.LeadingExitParameter, out var leads) && leads == 0;
        var looksFor = keptUnderItsAverage ? LooksFor(family, index).Replace("held while they lead", "held until they close under their 200-day average", StringComparison.Ordinal) : LooksFor(family, index);
        string? Chip(string key) => chips.FirstOrDefault(chip => chip.Key == key)?.Words;

        // The dip's own exit as a sentence says it after "after", its chip opening on how it sold.
        var ownExit = Chip("exit") is { } sold
            ? sold.StartsWith("sold when ", StringComparison.Ordinal) ? sold["sold when ".Length..]
                : sold.StartsWith("sold on ", StringComparison.Ordinal) ? sold["sold on ".Length..]
                : sold.StartsWith("sold over ", StringComparison.Ordinal) ? "a close over " + sold["sold over ".Length..]
                : sold
            : "its own exit";

        if (HowItSells.IsBook(family))
        {
            var exit = EquityBrief.Core.Loop.BookExits.Of(family, index);
            var measured = HowItSells.MeasuredFrom(family);

            return new PlanRowsView(
                looksFor,
                from >= EquityBrief.Core.Loop.BookRanges.From ? RangedBuy : "At the open the day after it is chosen.",
                FormattableString.Invariant($"{sells} {exit.Moves:0.##} typical daily moves under {measured}."),
                exit.Half
                    ? FormattableString.Invariant($"Half {HowItSells.Once(atThatClose)} {exit.Multiple:0.##} times the risk above {measured}{(atThatClose ? HowItSells.HalfCounted : string.Empty)}. Its stop then moves up to {measured}. The other half sells at that stop, or when it leaves the holdings.")
                    : exit.Placing == EquityBrief.Core.Loop.TakeProfitPlacing.Turned
                        ? FormattableString.Invariant($"{sells} at the nearest price above {measured} where it turned down before, or {exit.Multiple:0.##} times the risk above where none stands.")
                        : exit.Placing == EquityBrief.Core.Loop.TakeProfitPlacing.Beyond
                            ? FormattableString.Invariant($"{sells} at the first price it turned down at {exit.Multiple:0.##} times the risk or more above {measured}, or {exit.Multiple:0.##} times the risk where none stands.")
                            : FormattableString.Invariant($"{sells} {exit.Multiple:0.##} times the risk above {measured}."),
                family == EquityBrief.Core.Families.ImprovingRule.Name
                    ? "Otherwise it sells " + (atThatClose ? "when" : "at the next open after") + " a filing drops it below its hold score, " + (On(EquityBrief.Core.Candidates.QualityCandidate.AverageParameter) ? (atThatClose ? "at " : "after ") + UnderItsAverage + ", " : string.Empty) + "or after " + (parameters.TryGetValue(EquityBrief.Core.Candidates.ImprovingCandidate.LimitParameter, out var most) ? FormattableString.Invariant($"{most:0} trading days") : "its time limit") + "."
                    : family == EquityBrief.Core.Families.HeavyweightRule.Name
                        ? BookSells(!Off(EquityBrief.Core.Candidates.IndexHeavyweightCandidate.LeadingExitParameter), false, On(EquityBrief.Core.Candidates.IndexHeavyweightCandidate.AverageExitParameter))
                        : BookSells(true, On(EquityBrief.Core.Candidates.QualityCandidate.SaleParameter), On(EquityBrief.Core.Candidates.QualityCandidate.AverageParameter)));

            bool On(string key) => parameters.GetValueOrDefault(key) == 1;

            bool Off(string key) => parameters.TryGetValue(key, out var stated) && stated == 0;
        }

        // A short-term dip's own time limit sells at the close of its last day, and the one its order states at the open after it, as every
        // order's does.
        var atItsLastClose = family == EquityBrief.Core.Families.DipRule.Name && plan is null;
        var cap = family == EquityBrief.Core.Families.DipRule.Name ? (int)parameters.GetValueOrDefault(EquityBrief.Core.Candidates.DipCandidate.LimitParameter) : parameters.TryGetValue(EquityBrief.Core.Candidates.IndexRuleCandidate.HoldParameter, out var hold) && hold > 0 ? (int?)hold : EquityBrief.Core.Families.SetupFamilies.Named(family)?.CapSessions;
        var limit = atItsLastClose
            ? "Otherwise it sells at the close of its last day: " + (Chip("limit") ?? "its time limit") + "."
            : FormattableString.Invariant($"Otherwise it sells after {cap} trading days.");

        if (plan is null)
        {
            return new PlanRowsView(
                looksFor,
                "At the open the day after it is picked.",
                family == EquityBrief.Core.Families.DipRule.Name
                    ? sells + " under its stop: " + (Chip("stop") ?? "its own stop") + "."
                    : sells + " under the stop its setup placed when it was picked.",
                family == EquityBrief.Core.Families.DipRule.Name
                    ? "At the next open after " + ownExit + "."
                    : sells + " at the price its setup placed to take profit at when it was picked" + (Chip("target") is { } target ? ", " + target.Replace("target ", string.Empty, StringComparison.Ordinal) : string.Empty) + ".",
                limit);
        }

        return new PlanRowsView(looksFor, Buys(plan), Loss(plan), Profit(plan, family, ownExit), limit);
    }

    // How a book's running revision buys: in the range its card and its order place, from the close it was chosen at.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public static string RangedBuy { get; } = BuysInRange("chosen", EquityBrief.Core.Loop.BookRanges.Widths);

    // How a rule buys in a range, by the widths its orders place it at.
    static string BuysInRange(string picked, EquityBrief.Core.Loop.RangeWidths widths) =>
        FormattableString.Invariant($"At the open the day after it is {picked}, where it opens no more than {widths.Ceiling:0.##} typical daily moves above that night's close. If it opens higher, an order waits at that price for {EquityBrief.Core.Loop.BuyRanges.OrderSessions} days.")
        + (widths.Floor is { } floor ? FormattableString.Invariant($" If it opens more than {floor:0.##} typical daily moves under the close, it buys nothing.") : string.Empty);

    // What a family's rule looks for, in one plain sentence naming no setting and no sale: its plan's rows say how it buys and
    // sells, and a variant's sentence what it changes.
    // The sector heavyweights measure a stock against its sector's fund on the S&P 500 alone, and against its sector's own stocks on
    // the S&P 400 and 600, where no sector fund is read.
    public static string LooksFor(string family, string index) => family switch
    {
        EquityBrief.Core.Families.SetupFamilies.Pullback => "A strong stock in an uptrend dips to a price band where it bounced before, and turns back up.",
        EquityBrief.Core.Families.BreakoutRule.Name => "A stock closes above its highest price of the past months on heavy volume, after its daily ranges narrowed.",
        EquityBrief.Core.Families.DriftRule.Name => "A company beats its earnings estimate and the stock closes up on heavy volume. It is picked within a few trading days of that day, while it holds its gain.",
        EquityBrief.Core.Families.DipRule.Name => "A stock in an uptrend falls sharply over a few days, to be sold as it bounces back.",
        EquityBrief.Core.Families.HeavyweightRule.Name when index == EquityBrief.Web.App.Universes.Large.Code => "Each month, the largest companies of each sector whose returns beat their sector's fund by the most, held while they lead.",
        EquityBrief.Core.Families.HeavyweightRule.Name => "Each month, the largest companies of each sector whose returns beat the average of their sector's stocks by the most, held while they lead.",
        EquityBrief.Core.Families.QualityRule.Name => EquityBrief.Core.Families.QualityRule.Description,
        EquityBrief.Core.Families.ImprovingRule.Name => EquityBrief.Core.Families.ImprovingRule.Description,
        _ => "The stocks its rule picks.",
    };

    static string Buys(EquityBrief.Core.Loop.PlanCombination plan)
    {
        var within = FormattableString.Invariant($"for up to {plan.Window} trading days. If it opens below that price, it buys at the open.");

        return plan.Range is { } widths ? BuysInRange("picked", widths)
            : plan.Entry == EquityBrief.Core.Loop.PlanPoints.NextOpen ? "At the open the day after it is picked."
            : plan.Entry == EquityBrief.Core.Loop.PlanPoints.FirstPullback ? FormattableString.Invariant($"At the open after its first close under the close before, within {plan.Window} trading days.")
            : plan.Entry == EquityBrief.Core.Loop.PlanPoints.Average ? "Waits at its 20-day average as it stood the night it was picked, a price that does not move, " + within
            : EquityBrief.Core.Loop.PlanPoints.DistanceOf(plan.Entry) is { } days ? FormattableString.Invariant($"Waits for the price to fall {days:0.##} typical daily moves under the close it was picked at, ") + within
            : "Waits for the price to fall into " + plan.Entry.Replace("the ", "the top of the ", StringComparison.Ordinal) + " of prices where it bounced before, " + within;
    }

    static string Loss(EquityBrief.Core.Loop.PlanCombination plan) =>
        plan.Stop == EquityBrief.Core.Loop.PlanPoints.RuleStop ? "At the next open after a close under the stop its setup placed when it was picked."
        : plan.Stop == EquityBrief.Core.Loop.PlanPoints.ZoneStop ? "At the next open after a close under the bottom of the zone it bought in."
        : "At the next open after a close " + plan.Stop.Replace("typical days under the buy", "typical daily moves under the price it paid", StringComparison.Ordinal).Replace("typical day under the buy", "typical daily move under the price it paid", StringComparison.Ordinal) + ".";

    static string Profit(EquityBrief.Core.Loop.PlanCombination plan, string family, string dipExit)
    {
        var sale = plan.Exit == EquityBrief.Core.Loop.PlanPoints.RuleSale
            ? family == EquityBrief.Core.Families.DipRule.Name ? dipExit : "a close at the price its setup placed when it was picked"
            : plan.Exit == EquityBrief.Core.Loop.PlanPoints.FirstBand ? "a close at the first price band above the price it buys at where the stock turned down before, read on the night it was picked"
            : plan.Exit == EquityBrief.Core.Loop.PlanPoints.StagedSales ? "a close at each of the levels above the price it paid, a part at each"
            : null;

        if (plan.TakeProfit is not { } multiple)
        {
            return sale is null ? "It names no price: it sells on its stop or its time limit." : "At the next open after " + sale + ".";
        }

        var taking = FormattableString.Invariant($"{multiple:0.##} times the risk above the price it paid");

        if (plan.Half)
        {
            return "Half at the next open after a close " + taking + ", its stop then moved up to the price it paid, where that comes before "
                + (sale ?? "its time limit") + "; the rest " + (sale is null ? "on its time limit" : "at the next open after " + sale) + ".";
        }

        var placed = plan.Placing switch
        {
            EquityBrief.Core.Loop.TakeProfitPlacing.Risk => "a close " + taking,
            EquityBrief.Core.Loop.TakeProfitPlacing.Beyond => FormattableString.Invariant($"a close at the first price it turned down at {multiple:0.##} times the risk or more above the price it paid, or {multiple:0.##} times the risk where none stands"),
            _ => "a close at the nearest price above the one it paid where it turned down before, or " + taking + " where none stands",
        };

        return sale is null || plan.Exit == EquityBrief.Core.Loop.PlanPoints.TimeLimit
            ? "At the next open after " + placed + "."
            : "At the next open after " + sale + ". Where that night read no such price above it, at the next open after " + placed + ".";
    }

    const string UnderItsAverage = "a close under its 200-day average";

    // Every way a monthly book sells beside its stop and its take-profit, as its registration states them.
    // see: One function states how an account sells and every page states an exit by it
    static string BookSells(bool atTheReshuffle, bool onAFiling, bool underItsAverage)
    {
        string[] ways =
        [
            .. atTheReshuffle ? ["when it no longer qualifies at the reshuffle"] : (string[])[],
            .. onAFiling ? ["when a filing drops its score"] : (string[])[],
            .. underItsAverage ? ["at " + UnderItsAverage] : (string[])[],
        ];

        return "Otherwise it sells " + (ways.Length > 1 ? string.Join(", ", ways[..^1]) + " or " + ways[^1] : string.Concat(ways)) + ".";
    }

    // The sentence beneath a running revision's take-profit row: the take-profit is the one the test of the plan's buy and sell
    // points chose on the long ledger's years.
    public static string ChosenExit { get; } = FormattableString.Invariant($" The test of its plan's buy and sell points chose this take-profit on the years {EquityBrief.Core.History.LongLedger.From.Year} to {EquityBrief.Core.History.LongLedger.Through.Year}.");

    static void Add<T>(Dictionary<string, List<T>> into, string key, T row)
    {
        if (!into.TryGetValue(key, out var list))
        {
            into[key] = list = [];
        }

        list.Add(row);
    }
}
