using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// From the operator's correction of 2026-11-24, item 1: every live rule's order and trade since the rules restart, an index at
// a time, beside what Home, Plans, each night's Plans and Paper trading draw for it; each mismatch named, and none where the
// pages and the store agree. Built first, kept as the check run after every night.
// see: The reconciliation holds every live rule's order and trade to what Home, Tonight and Paper trading draw, and fails on any mismatch
public static partial class PicksProof
{
    public const string Route = "/proof/picks";

    // The line the night's step reads: the count of mismatches over every index.
    public const string Tally = "picks-proof mismatches:";

    // The surface's verb that prints the proof and exits, and the exit code of a proof holding a mismatch.
    public const string Verb = "picks-proof";

    public const int Mismatched = 4;

    // The file under the data root the night's step keeps the proof in, which its page reads as stored.
    public const string StoredFile = "picks-proof.html";

    public sealed record PickLine(
        string Index,
        DateOnly Night,
        string Family,
        string Revision,
        string Ticker,
        string Order,
        decimal? Price,
        DateOnly? FilledOn,
        string State,
        string Home,
        string Plans,
        string Paper,
        IReadOnlyList<string> Mismatches,
        decimal? Fill = null);

    // What the pages drew on the newest night: Home, Plans, each night's Plans since the restart, and each family's Paper
    // trading waiting tab, every page of it.
    // From the operator's correction of 2026-11-25 Paper trading's "Last 5 trading days" tab too, every page of it.
    public sealed record DrawnPages(string Home, string Plans, IReadOnlyDictionary<DateOnly, string> Nights, IReadOnlyDictionary<string, string> PaperWaiting, string PaperRecent = "");

    // From the operator's correction of 2026-12-01, item 3: every order and trade each page marks with a state, held to the one
    // read of each order's state, every account's, the running revisions', each picker account's, each version's and the
    // trained partner's. A page drawing a state the read does not answer, or drawing one the read holds nothing for, is named
    // with the page, the stock, who placed it and both states. Reached today is held to not recorded yet while the night writes.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    const string StatePattern = "data-state=\"([^\"]+)\" data-key=\"([^\"]+)\"";

    public static IReadOnlyList<PicksProofLine> States(string index, IReadOnlyList<(string Page, string Html)> pages, OrderStatusBook book)
    {
        var lines = new List<PicksProofLine>();
        var seen = new HashSet<(string Page, string Key, string State)>();

        foreach (var (page, html) in pages)
        {
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(html, StatePattern))
            {
                var drawn = WebUtility.HtmlDecode(match.Groups[1].Value);
                var key = WebUtility.HtmlDecode(match.Groups[2].Value);

                if (!seen.Add((page, key, drawn)))
                {
                    continue;
                }

                var parts = key.Split('|');

                if (parts.Length != 3 || !DateOnly.TryParseExact(parts[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var listed))
                {
                    lines.Add(new PicksProofLine(index, string.Empty, $"{page} marks an element with a key the read cannot name: {key}"));

                    continue;
                }

                var said = book.Of(parts[0], parts[1], listed);

                if (said is null && book.Recorded)
                {
                    lines.Add(new PicksProofLine(index, parts[1], $"{parts[1]}, {parts[0]}, placed {listed:d MMM}: {page} draws it {OrderStatuses.Label(drawn).ToLowerInvariant()} and no account holds it"));

                    continue;
                }

                var expected = said is null || (page == ReachedPage && !book.Recorded) ? OrderStatus.NotRecorded : said.Kind;

                // A buy drawn of a trade the account has sold since is drawn as it was then.
                if (drawn != expected && !(drawn == OrderStatus.Bought && expected == OrderStatus.Sold))
                {
                    lines.Add(new PicksProofLine(index, parts[1], $"{parts[1]}, {parts[0]}, placed {listed:d MMM}: {page} draws it {OrderStatuses.Label(drawn).ToLowerInvariant()} and the account says {OrderStatuses.Label(expected).ToLowerInvariant()}"));
                }
            }
        }

        return lines;
    }

    // The page names the states part reads.
    public const string ReachedPage = "Reached today";

    // A row of Plans' list: its group, its setup, its stock and the night its plan was placed.
    // see: Plans' rows each carry the night their plan was placed, and the picks proof reads them by it
    const string PlanRowPattern = "<a class=\"pl-row[^\"]*\" href=\"[^\"]*\" data-plan-id=\"[^\"]*\" data-g=\"([^\"]+)\" data-ticker=\"([^\"]+)\" data-family=\"([^\"]+)\" data-listed=\"([^\"]+)\"";

    // What Plans draws a stock as, and what Home and Paper trading do.
    public const string NewPlan = "new plan";

    public const string WaitingRow = "waiting";

    public const string BoughtRow = "bought";

    public const string ReachedRow = "reached";

    public static IReadOnlyList<PickLine> Check(
        string index,
        DateOnly night,
        DateOnly since,
        IReadOnlyList<PlannedTradeRow> planned,
        IReadOnlyList<DateOnly> sessions,
        Func<string, string, DateOnly, DateOnly?> replacedOn,
        DrawnPages drawn,
        out IReadOnlyList<string> extras) =>
        Check(index, night, since, planned, sessions, replacedOn, drawn, out extras, out _);

    // Every live rule's order and trade alive since the restart, held to the pages: an order waiting is a waiting card on Home,
    // a waiting row of Plans and a row of its family's waiting tab, one placed tonight Home's idea and a new plan on Plans; a
    // trade bought, sold or an order that left unbought in the last five trading days a row of Paper trading's tab, a sale of a
    // revision since replaced naming the revision it sold under; an order bought on the night may still be drawn waiting that
    // night; an order of a revision since replaced never waits; and nothing drawn as waiting or as tonight's idea that no live
    // order stands for. A trade its plan filled and its account's walk bought none of, as the one read of the accounts says,
    // moved nothing of the account's, so the tab lists no buy or sale of it. Each extra comes back in plain words as well.
    public static IReadOnlyList<PickLine> Check(
        string index,
        DateOnly night,
        DateOnly since,
        IReadOnlyList<PlannedTradeRow> planned,
        IReadOnlyList<DateOnly> sessions,
        Func<string, string, DateOnly, DateOnly?> replacedOn,
        DrawnPages drawn,
        out IReadOnlyList<string> extras,
        out IReadOnlyList<PicksProofLine> plainExtras,
        OrderStatusBook? accounts = null)
    {
        DateOnly[] recent = [.. sessions.Where(session => session <= night).OrderDescending().Take(LeftOrderView.Sessions)];
        var fromRecent = recent.Length > 0 ? recent.Min() : night;
        // From the operator's correction of 2026-11-25, item 9, a card of a stock met again is its standing order's and never a new
        // idea: tonight's ideas leave it out, and it is held to an order still waiting.
        // see: A stock its setup's rules met again while its order waits stands among tonight's ideas, its waiting card keeping only its mark
        var homeIdeas = Pairs(drawn.Home, "<article class=\"home-idea(?![^\"]*again-idea)[^\"]*\" data-family=\"([^\"]+)\" data-ticker=\"([^\"]+)\"");
        var homeAgain = Triples(drawn.Home, "<article class=\"home-idea[^\"]*again-idea[^\"]*\" data-family=\"([^\"]+)\" data-ticker=\"([^\"]+)\" data-again=\"true\" data-listed=\"([^\"]+)\"");
        var homeWaiting = Triples(drawn.Home, "<article class=\"wo-card[^\"]*\" data-family=\"([^\"]+)\" data-ticker=\"([^\"]+)\" data-listed=\"([^\"]+)\"");
        var planRows = PlanRows(drawn.Plans);
        var plansWaiting = planRows.Where(row => row.Group == WaitingRow).Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet();
        var plansBought = planRows.Where(row => row.Group == BoughtRow).Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet();
        var plansReached = planRows.Where(row => row.Group == ReachedRow).Select(row => (row.Family, row.Ticker, row.Listed)).ToHashSet();
        // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
        var paperRecent = Regex.Matches(drawn.PaperRecent, "<tr data-ticker=\"([^\"]+)\" data-kind=\"([^\"]+)\" data-family=\"([^\"]*)\" data-on=\"[^\"]*\"( data-under=\"([^\"]+)\")?").Select(match => (Ticker: match.Groups[1].Value, Kind: match.Groups[2].Value, Family: match.Groups[3].Value, Under: match.Groups[5].Success ? match.Groups[5].Value : null)).ToArray();
        var lines = new List<PickLine>();
        var rows = planned.Where(row => row.Live && (row.Listed >= since || row.EndedOn is null || row.EndedOn >= since) && row.Listed <= night)
            .GroupBy(row => (row.Family, row.Ticker, row.Listed)).Select(group => group.First())
            .OrderBy(row => row.Listed).ThenBy(row => row.Family, StringComparer.Ordinal).ThenBy(row => row.Place).ToArray();

        foreach (var row in rows)
        {
            var mismatches = new List<string>();
            var replaced = replacedOn(index, row.Owner, row.Listed);
            var running = replaced is null || replaced > night;
            var gone = RevisionScreen.LeftUnbought(row, night, sessions);
            // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
            var status = accounts?.OfFamily(row.Family, row.Ticker, row.Listed);
            var untaken = status is { Kind: OrderStatus.NotBought, Untaken: not null };
            var state = untaken ? NotBoughtState + (status!.ReachedOn is null ? status.Reason : status.Words)
                : row.Fill is not null
                ? row.EndedOn is { } sold && sold <= night ? "sold " + Day(sold) : "open"
                : gone is { } left ? NotBoughtState + left.Words
                : running ? "waiting" : "waiting, its revision replaced on " + Day(replaced!.Value);
            var paperRows = drawn.PaperWaiting.GetValueOrDefault(row.Family, string.Empty);
            // An order bought on the night stays on the waiting lists that night.
            var boughtTonight = !untaken && row.Fill is not null && row.FilledOn == night;
            var onHome = homeWaiting.Contains((row.Family, row.Ticker, Day(row.Listed))) ? "waiting card"
                : row.Listed == night && homeIdeas.Contains((row.Family, row.Ticker)) ? "idea" : "-";
            var onPlans = plansWaiting.Contains((row.Family, row.Ticker, Day(row.Listed))) ? WaitingRow : row.Listed == night && Placed(planRows, row.Family, row.Ticker, night) ? NewPlan : "-";
            var onPaper = paperRows.Contains(FormattableString.Invariant($"<tr data-ticker=\"{row.Ticker}\" data-placed=\"{Day(row.Listed)}\""), StringComparison.Ordinal) ? "waiting"
                : paperRecent.Any(one => one.Ticker == row.Ticker && one.Family == row.Family) ? "last 5 days" : "-";

            if (state == "waiting")
            {
                Expect(mismatches, "Home", onHome, row.Listed == night ? "idea" : "waiting card");
                Expect(mismatches, "Plans", onPlans, row.Listed == night ? NewPlan : WaitingRow);

                if (PlannedTrades.BuysAtAPrice(row))
                {
                    Expect(mismatches, "Paper trading", onPaper, "waiting");
                }
            }
            else
            {
                if (state.StartsWith("waiting, its revision replaced", StringComparison.Ordinal))
                {
                    mismatches.Add("its revision was replaced on " + Day(replaced!.Value) + " and its order still waits");
                }

                if (!boughtTonight && (onHome == "waiting card" || onPlans == WaitingRow || onPaper == "waiting"))
                {
                    mismatches.Add(FormattableString.Invariant($"drawn as waiting while the store says {state}"));
                }

                // A stock bought on the night stands under Plans' bought today and never under its orders still waiting.
                // see: A stock bought on the night is drawn as bought on every page that night and never as waiting
                if (boughtTonight && row.Listed < night)
                {
                    Expect(mismatches, "Plans", plansBought.Contains((row.Family, row.Ticker, Day(row.Listed))) ? BoughtRow : onPlans, BoughtRow);
                }

                // An order its plan filled on the night that its account did not buy stands under Plans' reached and not bought.
                // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
                if (untaken && status!.ReachedOn == night && row.Listed < night)
                {
                    Expect(mismatches, "Plans", plansReached.Contains((row.Family, row.Ticker, Day(row.Listed))) ? ReachedRow : onPlans, ReachedRow);
                }

                // see: A pick its account never bought is no open trade, and is drawn on a line of its own with no return
                var movedOn = untaken ? []
                    : row.Fill is not null
                    ? new[] { row.FilledOn, row.EndedOn }.Where(day => day is { } on && on >= fromRecent && on <= night).ToArray()
                    : gone is { } went && went.On >= fromRecent && went.On <= night ? [went.On] : [];

                if (movedOn.Length > 0 && onPaper != "last 5 days" && !paperRecent.Any(one => one.Ticker == row.Ticker && one.Family == row.Family))
                {
                    mismatches.Add("Paper trading's last 5 trading days name no move of it");
                }

                // A sale of a revision since replaced is listed and names the
                // revision it sold under.
                // see: Paper trading's last five trading days list every buy and sale, a replaced revision's labelled with its revision
                if (!running && row.EndedOn is { } ended && ended >= fromRecent && ended <= night
                    && paperRecent.Any(one => one.Ticker == row.Ticker && one.Family == row.Family && one.Kind == LeftOrderView.SoldKind)
                    && !paperRecent.Any(one => one.Ticker == row.Ticker && one.Family == row.Family && one.Kind == LeftOrderView.SoldKind && one.Under is not null))
                {
                    mismatches.Add(UnderMissing);
                }
            }

            if (row.Listed >= since && drawn.Nights.TryGetValue(row.Listed, out var thatNight) && !Placed(PlanRows(thatNight), row.Family, row.Ticker, row.Listed))
            {
                mismatches.Add("Plans of " + Day(row.Listed) + " draws it as no new plan");
            }

            lines.Add(new PickLine(index, row.Listed, row.Family, running ? "running" : "replaced " + Day(replaced!.Value), row.Ticker, row.Order.Words, PlannedTrades.Price(row), row.FilledOn, state, onHome, onPlans, onPaper, mismatches, row.Fill));
        }

        // Anything drawn as waiting, or as tonight's idea of a family whose live rule trades a plan, that no live order stands for.
        var waitingOrders = rows.Where(row => (PlannedTrades.IsWaiting(row) || row.Fill is not null && row.FilledOn == night) && !row.Order.PlacesNoPrice()).Select(row => (row.Family, row.Ticker, Day(row.Listed))).ToHashSet();
        var tonightOrders = rows.Where(row => row.Listed == night).Select(row => (row.Family, row.Ticker)).ToHashSet();
        var planFamilies = rows.Select(row => row.Family).ToHashSet(StringComparer.Ordinal);
        var extra = new List<(string Words, PicksProofLine Plain)>();
        PicksProofLine Plain(string ticker, string words) => new(index, ticker, ticker.Length == 0 ? words : ticker + ": " + words);

        // Each order of a book its account still waits to buy with, on both the mornings it stands: a waiting card on Home, or its idea
        // on the night a filing placed it; a new plan on Plans on the night that placed it, and a waiting row from the night after.
        // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
        foreach (var order in accounts?.WaitingOfBooks ?? [])
        {
            var (family, placed) = (order.Family!, Day(order.Listed));
            var own = order.Listed == night;

            waitingOrders.Add((family, order.Ticker, placed));

            if (own && family == Core.Families.ImprovingRule.Name ? !homeIdeas.Contains((family, order.Ticker)) : !homeWaiting.Contains((family, order.Ticker, placed)))
            {
                extra.Add((FormattableString.Invariant($"{family} {order.Ticker} placed {placed}: its account waits to buy it and Home draws no card of it"), Plain(order.Ticker, "Home does not show it waiting to buy; its account still waits to buy it.")));
            }

            if (own ? !Placed(planRows, family, order.Ticker, night) : !plansWaiting.Contains((family, order.Ticker, placed)))
            {
                extra.Add((FormattableString.Invariant($"{family} {order.Ticker} placed {placed}: its account waits to buy it and Plans draws no {(own ? "new plan" : "waiting row")} of it"), Plain(order.Ticker, "Plans does not show it waiting to buy; its account still waits to buy it.")));
            }
        }

        extra.AddRange(homeWaiting.Where(card => !waitingOrders.Contains(card)).Select(card => (FormattableString.Invariant($"{card.Item1} {card.Item2} placed {card.Item3}: a waiting card no live order stands for"), Plain(card.Item2, "Home shows it waiting to buy; no order of its rule still waits for it."))));
        extra.AddRange(plansWaiting.Where(card => !waitingOrders.Contains(card)).Select(card => (FormattableString.Invariant($"{card.Item1} {card.Item2} placed {card.Item3}: a waiting row on Plans no live order stands for"), Plain(card.Item2, "Plans shows it waiting to buy; no order of its rule still waits for it."))));
        extra.AddRange(homeIdeas.Where(idea => planFamilies.Contains(idea.Item1) && !tonightOrders.Contains(idea)).Select(idea => (FormattableString.Invariant($"{idea.Item1} {idea.Item2}: Home's idea tonight with no order of its live rule"), Plain(idea.Item2, "Home shows it as tonight's new idea; its rule placed no order for it."))));
        extra.AddRange(homeAgain.Where(card => !waitingOrders.Contains(card)).Select(card => (FormattableString.Invariant($"{card.Item1} {card.Item2} placed {card.Item3}: Home's card met again stands for no order still waiting"), Plain(card.Item2, "Home shows it met again while its order waits; no order of its rule still waits for it."))));

        foreach (var (family, rowsDrawn) in drawn.PaperWaiting)
        {
            foreach (Match match in Regex.Matches(rowsDrawn, "<tr data-ticker=\"([^\"]+)\" data-placed=\"([^\"]+)\""))
            {
                if (planFamilies.Contains(family) && !rows.Any(row => row.Family == family && row.Ticker == match.Groups[1].Value && Day(row.Listed) == match.Groups[2].Value && (PlannedTrades.IsWaiting(row) || row.Listed == night || row.Fill is not null && row.FilledOn == night)))
                {
                    extra.Add((FormattableString.Invariant($"{family} {match.Groups[1].Value} placed {match.Groups[2].Value}: Paper trading waits on it and no live order stands for it"), Plain(match.Groups[1].Value, "Paper trading shows it waiting to buy; no order of its rule still waits for it.")));
                }
            }
        }

        // Home's line counts each kind the tab lists, and none it does not.
        var homeLine = Regex.Match(drawn.Home, "<p class=\"recent-line\" data-bought=\"(\\d+)\" data-sold=\"(\\d+)\" data-cancelled=\"(\\d+)\" data-not-placed=\"(\\d+)\"");

        foreach (var (kind, at) in LeftOrderView.Kinds.Select((kind, at) => (kind, at)))
        {
            var said = homeLine.Success ? int.Parse(homeLine.Groups[at + 1].Value, CultureInfo.InvariantCulture) : 0;
            var listed = paperRecent.Count(one => one.Kind == kind);

            if (said != listed)
            {
                extra.Add((FormattableString.Invariant($"Home's line counts {said} {kind} in the last {LeftOrderView.Sessions} trading days, Paper trading's tab lists {listed}"), Plain(string.Empty, FormattableString.Invariant($"Home counts {said} {kind} in the last {LeftOrderView.Sessions} trading days; Paper trading lists {listed}."))));
            }
        }

        var kept = extra.DistinctBy(one => one.Words, StringComparer.Ordinal).ToArray();

        extras = [.. kept.Select(one => one.Words)];
        plainExtras = [.. kept.Select(one => one.Plain)];

        return lines;
    }

    public const string UnderMissing = "Paper trading's last 5 trading days list its sale under no revision";

    static void Expect(List<string> mismatches, string page, string shown, string wanted)
    {
        if (shown != wanted)
        {
            mismatches.Add(FormattableString.Invariant($"{page} shows {(shown == "-" ? "nothing" : shown)}, the store says {wanted}"));
        }
    }

    static HashSet<(string Group, string Family, string Ticker, string Listed)> PlanRows(string page) =>
        [.. Regex.Matches(page, PlanRowPattern).Select(match => (match.Groups[1].Value, match.Groups[3].Value, match.Groups[2].Value, match.Groups[4].Value))];

    // Plans draws a plan placed on its night: a new plan, or a stock another setup holds that its own setup's rule ordered.
    static bool Placed(HashSet<(string Group, string Family, string Ticker, string Listed)> rows, string family, string ticker, DateOnly listed) =>
        rows.Any(row => row.Group != WaitingRow && row.Family == family && row.Ticker == ticker && row.Listed == Day(listed));

    // Each stock found drawn otherwise, in plain words: what each page that disagrees shows, then what Paper trading's trade
    // list or the night's records say; and each extra.
    public static IReadOnlyList<PicksProofLine> PlainLines(IReadOnlyList<PickLine> lines, IReadOnlyList<PicksProofLine> plainExtras) =>
        [.. lines.Where(line => line.Mismatches.Count > 0).GroupBy(line => (line.Index, line.Ticker)).Select(group => new PicksProofLine(group.Key.Index, group.Key.Ticker, group.Key.Ticker + ": " + Said(group.ToArray()))), .. plainExtras];

    static string Said(IReadOnlyList<PickLine> lines)
    {
        var parts = new List<string>();
        var paperWrong = false;

        foreach (var line in lines)
        {
            foreach (var mismatch in line.Mismatches)
            {
                if (mismatch.StartsWith("Home shows", StringComparison.Ordinal))
                {
                    parts.Add("Home " + Shows(line.Home));
                }
                else if (mismatch.StartsWith("Plans shows", StringComparison.Ordinal))
                {
                    parts.Add("Plans " + Shows(line.Plans));
                }
                else if (mismatch.StartsWith("Paper trading shows", StringComparison.Ordinal))
                {
                    parts.Add("Paper trading " + Shows(line.Paper));
                    paperWrong = true;
                }
                else if (mismatch.StartsWith("drawn as waiting", StringComparison.Ordinal))
                {
                    parts.AddRange(new[] { ("Home", line.Home == "waiting card"), ("Plans", line.Plans == WaitingRow), ("Paper trading", line.Paper == "waiting") }.Where(page => page.Item2).Select(page => page.Item1 + " shows it waiting to buy"));
                    paperWrong |= line.Paper == "waiting";
                }
                else if (mismatch.StartsWith("Paper trading's last 5 trading days name no move", StringComparison.Ordinal))
                {
                    parts.Add("Paper trading's last 5 trading days do not list it");
                    paperWrong = true;
                }
                else if (mismatch == UnderMissing)
                {
                    parts.Add("Paper trading's last 5 trading days do not say which revision sold it");
                }
                else if (mismatch.StartsWith("its revision was replaced", StringComparison.Ordinal))
                {
                    parts.Add("its order still waits though the revision that placed it was replaced");
                }
                else if (mismatch.StartsWith("Plans of ", StringComparison.Ordinal))
                {
                    parts.Add("Plans of " + line.Night.ToString("d MMM", CultureInfo.InvariantCulture) + " does not show it as a new plan");
                }
                else
                {
                    parts.Add(mismatch);
                }
            }
        }

        var newest = lines.MaxBy(line => line.Night)!;

        parts.Add(newest.State.StartsWith(NotBoughtState + OrderStatuses.ReachedWords, StringComparison.Ordinal) ? "every account's record says: " + StateWords(newest)
            : (Traded(newest) && !paperWrong ? "Paper trading shows it " : "the night's records say it is ") + StateWords(newest));

        return string.Join("; ", parts.Distinct(StringComparer.Ordinal)) + ".";
    }

    static string Shows(string shown) => shown switch
    {
        "waiting card" or WaitingRow => "shows it waiting to buy",
        "idea" => "shows it as tonight's new idea",
        NewPlan => "shows it as a new plan",
        ReachedRow => "shows it reached and not bought",
        "last 5 days" => "lists it in its last 5 trading days",
        _ => "does not show it",
    };

    // Whether a line says the screen at an address draws a stock or a count wrong. Each part of a line opens with the page it
    // speaks of, and the last of several says what Paper trading's trades or the night's records hold, so it blames no page.
    public static bool Blames(PicksProofLine line, string screen)
    {
        if (NamedAs(screen) is not { } named)
        {
            return false;
        }

        var words = line.Ticker.Length > 0 && line.Words.IndexOf(": ", StringComparison.Ordinal) is var at and >= 0 ? line.Words[(at + 2)..] : line.Words;
        var parts = words.Split("; ");

        return parts.Take(Math.Max(1, parts.Length - 1)).Any(part =>
            part.StartsWith(named + " ", StringComparison.Ordinal) && !(named == "Plans" && part.StartsWith("Plans of ", StringComparison.Ordinal))
            || part.StartsWith(named + "'s ", StringComparison.Ordinal));
    }

    // How a line names a screen the proof reads, none for one it does not.
    static string? NamedAs(string screen) => screen switch
    {
        "/screens/home" => "Home",
        "/screens/tonight" => "Plans",
        "/screens/reached" => ReachedPage,
        "/screens/judge" => "The AI stock picker",
        _ when screen.StartsWith("/screens/paper/rule/", StringComparison.Ordinal) => "Paper trading",
        _ when screen.StartsWith("/screens/tonight/", StringComparison.Ordinal)
            && DateOnly.TryParseExact(screen["/screens/tonight/".Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) => "Plans of " + on.ToString("d MMM", CultureInfo.InvariantCulture),
        _ => null,
    };

    static bool Traded(PickLine line) => line.State == "open" || line.State.StartsWith("sold ", StringComparison.Ordinal);

    static string StateWords(PickLine line) =>
        line.State == "open" ? (line.Fill is { } fill ? FormattableString.Invariant($"bought at ${fill:N2}") : "bought")
        : line.State.StartsWith("sold ", StringComparison.Ordinal) ? "sold on " + DateOnly.ParseExact(line.State[5..], "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("d MMM", CultureInfo.InvariantCulture)
        : line.State == "waiting" ? "waiting to buy"
        : line.State.StartsWith(NotBoughtState + OrderStatuses.ReachedWords, StringComparison.Ordinal) ? line.State[NotBoughtState.Length..]
        : line.State.StartsWith(NotBoughtState, StringComparison.Ordinal) ? "not bought"
        : "waiting to buy, an order of a replaced revision";

    const string NotBoughtState = "not bought: ";

    // The proof as the worker keeps it: its night, when it was worked, passed or failed, its count and each stock's line.
    public static PicksProofResult Result(DateOnly night, DateTimeOffset worked, IReadOnlyList<(string Index, IReadOnlyList<PickLine> Lines, IReadOnlyList<string> Extras, IReadOnlyList<PicksProofLine> Plain)> indexes)
    {
        var total = indexes.Sum(one => one.Lines.Sum(line => line.Mismatches.Count) + one.Extras.Count);

        return new PicksProofResult(night, worked, total == 0 ? PicksProofResult.Passed : PicksProofResult.Failed, total, [.. indexes.SelectMany(one => PlainLines(one.Lines, one.Plain))]);
    }

    static HashSet<(string, string)> Pairs(string page, string pattern) =>
        [.. Regex.Matches(page, pattern).Select(match => (match.Groups[1].Value, match.Groups[2].Value))];

    static HashSet<(string, string, string)> Triples(string page, string pattern) =>
        [.. Regex.Matches(page, pattern).Select(match => (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value))];

    static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The proof as a page: each index's table of orders and trades, its mismatches first, then what was drawn with no order;
    // as text, a line a mismatch and the tally the night's step reads.
    public static string Page(IReadOnlyList<(string Index, IReadOnlyList<PickLine> Lines, IReadOnlyList<string> Extras)> indexes, bool text, DateTimeOffset? worked = null)
    {
        var total = indexes.Sum(one => one.Lines.Sum(line => line.Mismatches.Count) + one.Extras.Count);

        if (text)
        {
            var plain = new StringBuilder();

            foreach (var (index, lines, extras) in indexes)
            {
                plain.Append(CultureInfo.InvariantCulture, $"{index}: {lines.Count} orders and trades, {lines.Sum(line => line.Mismatches.Count) + extras.Count} mismatches\n");

                foreach (var line in lines.Where(one => one.Mismatches.Count > 0))
                {
                    foreach (var mismatch in line.Mismatches)
                    {
                        plain.Append(CultureInfo.InvariantCulture, $"  {line.Family} {line.Ticker} placed {Day(line.Night)}: {mismatch}\n");
                    }
                }

                foreach (var extra in extras)
                {
                    plain.Append(CultureInfo.InvariantCulture, $"  {extra}\n");
                }
            }

            return plain.Append(CultureInfo.InvariantCulture, $"{Tally} {total}\n").ToString();
        }

        var page = new StringBuilder(FormattableString.Invariant($"<!doctype html><html><head><meta charset=\"utf-8\"><title>Picks proof</title></head><body><h1>Picks proof</h1><p data-mismatches=\"{total}\">{Tally} {total}</p>{(worked is { } at ? FormattableString.Invariant($"<p data-worked=\"{at:yyyy-MM-ddTHH:mm:ssZ}\">Worked by the step after the night at {at:yyyy-MM-dd HH:mm} UTC and kept; add ?fresh=1 to work it again now.</p>") : string.Empty)}"));

        foreach (var (index, lines, extras) in indexes)
        {
            page.Append(CultureInfo.InvariantCulture, $"<h2 data-index=\"{WebUtility.HtmlEncode(index)}\" data-mismatches=\"{lines.Sum(line => line.Mismatches.Count) + extras.Count}\">{WebUtility.HtmlEncode(index)}</h2>");
            page.Append("<table><thead><tr><th>Night</th><th>Rule</th><th>Revision</th><th>Stock</th><th>Order</th><th>Buy price</th><th>Filled</th><th>Now</th><th>Home</th><th>Plans</th><th>Paper trading</th><th>Mismatch</th></tr></thead><tbody>");

            foreach (var line in lines.OrderBy(one => one.Mismatches.Count == 0).ThenBy(one => one.Night))
            {
                page.Append(CultureInfo.InvariantCulture, $"<tr data-mismatch=\"{(line.Mismatches.Count > 0 ? "true" : "false")}\" data-ticker=\"{WebUtility.HtmlEncode(line.Ticker)}\"><td>{Day(line.Night)}</td><td>{WebUtility.HtmlEncode(line.Family)}</td><td>{WebUtility.HtmlEncode(line.Revision)}</td><td>{WebUtility.HtmlEncode(line.Ticker)}</td><td>{WebUtility.HtmlEncode(line.Order)}</td><td>{(line.Price is { } price ? price.ToString("0.00", CultureInfo.InvariantCulture) : "-")}</td><td>{(line.FilledOn is { } filled ? Day(filled) : "-")}</td><td>{WebUtility.HtmlEncode(line.State)}</td><td>{WebUtility.HtmlEncode(line.Home)}</td><td>{WebUtility.HtmlEncode(line.Plans)}</td><td>{WebUtility.HtmlEncode(line.Paper)}</td><td>{WebUtility.HtmlEncode(string.Join("; ", line.Mismatches))}</td></tr>");
            }

            page.Append("</tbody></table><ul>");

            foreach (var extra in extras)
            {
                page.Append(CultureInfo.InvariantCulture, $"<li data-extra>{WebUtility.HtmlEncode(extra)}</li>");
            }

            page.Append("</ul>");
        }

        return page.Append("</body></html>").ToString();
    }
}
