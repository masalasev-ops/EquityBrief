using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Web.Marks;

// A rule page's four cards off the newest finished sums run, each figure as its row stores it and none worked here: how the
// rule reached its running revision, each revision with when it ran and why it was made, and what the running one has bought and
// made; the rule followed as one account beside its index's fund; its record a year
// at a time and by its index against its 200-day average; and three ways its record can look like skill when it is not.
// see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
// see: Beta and the same-sector comparison stand beside the four checks and decide nothing
public sealed partial class MarkRenderer
{
    public const string NotWorkedOut = "Not worked out yet. These figures are worked out by a job of their own outside the night, and its first run fills them in.";

    public const string HistorySummary = "One line for each revision, newest first: when it ran, what changed going into it and why, and what the next one changed. Beneath them, what the revision running now has bought and made.";

    public const string HistoryFoot = "A revision that altered no trade is still a revision: its settings or its code changed, but over the nights it ran it bought exactly what the one before it would have. What an earlier revision bought and made is kept, counts in no total and is drawn on no page.";

    // A revision's closed trades against the index's other stocks: its mean over the trades compared, how many of those closed
    // they are and what the rest wait on or why they never will be; a row a run wrote before it counted them says the next run
    // counts them, and never that a trade is still to be compared.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    public static string AgainstOthers(VerdictRevisionView row, string family)
    {
        if (row.Closed == 0)
        {
            return "None closed yet";
        }

        var said = row.Edge is { } edge
            ? (IsBook(family) ? PerHolding(edge) + " than " + BookStocks(family) + " over the same days, " : Compared(edge, "per $1 risked") + " than the index's other stocks bought the same way, ")
            : null;

        return (said, row.Compared) switch
        {
            (null, { } counted) => counted.None(),
            (not null, { } counted) => said + counted.Over(),
            (null, _) => (row.Closed == 1 ? "Its one closed trade holds no comparison in this run" : FormattableString.Invariant($"None of its {row.Closed} closed trades holds a comparison in this run")) + ". The next run says why",
            _ => said + FormattableString.Invariant($"over those compared of its {row.Closed} closed {(row.Closed == 1 ? "trade" : "trades")}. The next run counts them"),
        };
    }

    static bool IsBook(string family) => EquityBrief.Core.Ledger.BookSetups.IsBook(family);

    // The stocks a book's holding is compared with over the days it was owned.
    static string BookStocks(string family) =>
        family == EquityBrief.Core.Families.HeavyweightRule.Name ? "its own sector's largest stocks" : "the index's stocks";

    static string AgainstOthersCell(VerdictRevisionView row, string family) =>
        row.Closed == 0
            ? Escaped(AgainstOthers(row, family))
            : FormattableString.Invariant($"<span data-record-count data-closed=\"{row.Closed}\" data-compared=\"{(row.Compared is { } counted ? counted.Compared.ToString(Invariant) : "none")}\" data-waiting=\"{(row.Compared is { } waiting ? waiting.Waiting.ToString(Invariant) : "none")}\">{Escaped(AgainstOthers(row, family))}</span>");

    public const string AccountTitle = "If you had followed it as an account";

    public const string SharpeSaid = "The Sharpe ratio is what the account made a year above Treasury bills, divided by how much its weekly results swung. A higher figure means more gain for the same bumpiness.";

    public const string YearsTitle = "Year by year, and in rising and falling markets";

    public const string YearsSummary = "Each year's picks against buying the index's other stocks the same way on the same days, per $1 risked, so a few great years cannot hide many poor ones.";

    static string BookYearsSummary(string family) =>
        FormattableString.Invariant($"Each year's months against {BookStocks(family)} over the same days, in percentage points a month, so a few great years cannot hide many poor ones.");

    // What a price rule's years from 2019 count, by the day the run worked them: every pick, one that came to no trade as nothing
    // made, or the closed trades of its own long test alone. The years sum to the half's count either way.
    public const string EveryPickCounted = "Each year from 2019 counts every pick the rule's record counts. A pick whose order never filled, or whose trade holds no result, made nothing and counts as $0.00.";

    public const string TradesCounted = "Each year counts the closed trades of the picks made in it. A pick whose order never filled made no trade and is not counted.";

    public const string YearsFoot = "The 200-day average is the average of the index's last 200 closes on the night the rule picked the stock.";

    public const string SourcesTitle = "Where its result came from";

    public const string SourcesSummary = "Three ways a record can look like skill when it is not, each saying how many of its trades it counts. They are shown beside the rule's record and are not checks it has to pass.";

    public const string SourcesFoot = "Where its picks beat the middle stock but its trades fall behind, the buying and selling lost what the choosing found; where its picks rose less than the middle stock, the choosing is what failed.";

    public const string HeldAgainstSector = "Its holdings are already compared with their own sector's largest stocks, so this is its record above.";

    const string NotWalkedHalf = "Not walked as an account";

    static readonly string[] Halves = [VerdictHalves.Long, VerdictHalves.Recent];

    // A half's years from the year its first trade was bought in, or the year given; a half that holds no trade by where it begins
    // or ends alone.
    // see: A card draws its rule's record through the one piece its rule's page reads
    public static string HalfYears(VerdictFamilyView sums, string half, int? first = null)
    {
        var from = first ?? sums.FirstYear(half);
        var through = EquityBrief.Core.History.LongLedger.Through.Year;

        return half == VerdictHalves.Long
            ? (from is null ? FormattableString.Invariant($"To {through}") : from == through ? FormattableString.Invariant($"{through}") : FormattableString.Invariant($"{from} to {through}")) + ", the long test"
            : from is null ? FormattableString.Invariant($"From {EquityBrief.Core.History.LongLedger.StandingFrom.Year}") : FormattableString.Invariant($"{from} to now");
    }

    // The heads of a table's two halves, each the years its trades stand in.
    static string HalfHeads(VerdictFamilyView sums) =>
        string.Concat(Halves.Select(half => FormattableString.Invariant($"<th data-half-years=\"{half}\">{Escaped(HalfYears(sums, half))}</th>")));

    // How many of a record's trades a figure beside it is over: all of them, some of them, or as many as it holds where the record
    // counts another way; nothing on a row that stores no count.
    static string OverTrades(int? over, int? all) => (over, all) switch
    {
        (null, _) => string.Empty,
        (1, 1) => ", over its one trade",
        ({ } counted, { } whole) when counted == whole => FormattableString.Invariant($", over all {counted:N0} of its trades"),
        ({ } counted, { } whole) when counted < whole => FormattableString.Invariant($", over {counted:N0} of its {whole:N0} trades"),
        ({ } counted, _) => FormattableString.Invariant($", over {counted:N0} {(counted == 1 ? "trade" : "trades")}"),
    };

    // The same of a book, whose record counts months and these figures its holdings.
    static string OverHoldings(int? over) =>
        over is { } counted ? FormattableString.Invariant($", over {counted:N0} {(counted == 1 ? "holding" : "holdings")}") : string.Empty;

    // Two figures of one line over the same trades, said once after them.
    static string BothOver(string over) => over.Length == 0 ? string.Empty : " Both are" + over.TrimStart(',') + ".";

    // A rule's record beside a figure of some of its trades, over all of them.
    static string RecordSaid(VerdictAccountView one) => one.RecordEdge is { } edge
        ? FormattableString.Invariant($" Its record is {Compared(edge, "per $1 risked")} than the index's other stocks bought the same way{OverTrades(one.Counted, one.Counted)}.")
        : " Its record holds no trade yet.";

    // The title of the history card, naming the revision running now.
    public static string HistoryTitle(PaperAccountView head) =>
        FormattableString.Invariant($"How {FamilyName(head.Family)} reached {(head.Revisions.FirstOrDefault(revision => revision.Running) is { } running ? "revision " + running.Number : "its starting settings")}");

    // Each revision newest first, what changed going into it and why as the sums stored them, matched by its number, and what the next
    // one changed; then what the revision running now has bought and made, once a night has run it. What an earlier one bought or made
    // stands nowhere on it.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    public static string HistoryCard(PaperPageView page, PaperAccountView head)
    {
        var stored = page.Sums?.Of(head.Family)?.Revisions ?? [];
        var html = new StringBuilder(CardSummary(HistorySummary));
        RevisionView[] revisions = [.. head.Revisions.Where(revision => revision.Running), .. head.Revisions.Where(revision => !revision.Running).Reverse()];
        var notYet = Escaped(page.Sums is null ? "Not worked out yet" : "Not in the newest run");

        if (page.Sums is null)
        {
            html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-sums=\"none\">{Escaped(NotWorkedOut)}</p>"));
        }

        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl sums-history\" data-history data-family=\"{Escaped(head.Family)}\" data-sums-run=\"{Escaped(page.Sums?.RunId ?? "none")}\" data-revisions=\"{revisions.Length}\"><thead><tr><th>Revision</th><th>Ran</th><th>What changed going into it</th><th>Why</th><th>What the next revision changed</th></tr></thead><tbody>"));

        foreach (var revision in revisions)
        {
            var next = head.Revisions.FirstOrDefault(one => one.Number == revision.Number + 1);
            var row = stored.FirstOrDefault(one => one.Number == revision.Number);

            // One that started after the newest run of the sums reads its change off its settings and its reason off the committed list.
            // see: A revision's reason is a committed line citing the decision, entry or approval it came from
            var (changed, why, source) = row is not null ? (row.Changed, row.Why, row.WhyFrom)
                : page.Sums is not null && revision.Reason is { } reason ? (revision.Changed ?? RevisionView.FirstSettings, reason.Why, reason.Source)
                : ((string?)null, (string?)null, (string?)null);

            html.Append(FormattableString.Invariant($"<tr data-revision=\"{revision.Number}\" data-running=\"{(revision.Running ? "yes" : "no")}\" data-why=\"{Escaped(why ?? "none")}\">"));
            html.Append(FormattableString.Invariant($"<td>{Escaped(revision.Name)}</td>"));
            html.Append(FormattableString.Invariant($"<td>{Escaped(revision.Until is { } until ? RevisionView.Ran(revision.From, until) : "Since " + RevisionView.Day(revision.From))}</td>"));
            html.Append(FormattableString.Invariant($"<td>{(changed is null ? notYet : Escaped(changed))}</td>"));
            html.Append(FormattableString.Invariant($"<td>{(why is null ? notYet : Escaped(why) + (source is null ? string.Empty : "<br><span class=\"why-from\">From: " + Escaped(source) + "</span>"))}</td>"));
            html.Append(FormattableString.Invariant($"<td>{Escaped(!revision.Running && next?.Changed is { } after ? Capitalised(after) + "." : "-")}</td></tr>"));
        }

        html.Append("</tbody></table></div>");
        html.Append(head.NewFrom is { } newer ? FormattableString.Invariant($"<p class=\"sh-line\" data-new-from=\"{DayOf(newer)}\">{Escaped(FamilyName(head.Family))} runs new settings from {RevisionView.Day(newer)}. What they buy and make stands here once a night has run them.</p>")
            : revisions.FirstOrDefault(revision => revision.Running) is { } now ? RunningSoFar(page, head, now, stored.FirstOrDefault(one => one.Number == now.Number), notYet)
            : string.Empty);

        return html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">{Escaped(HistoryFoot)}</p>")).ToString();
    }

    // What the revision running now has bought and made, how that stands against the index's other stocks, and whether the change that
    // made it altered a trade, the last two as the sums stored them: of its own paper trades, so no past test's. Its trades count
    // without those bought of a stock it held, which are counted beside them; and where one has closed since that run, the day it
    // ran and how many had closed by then stand beneath.
    // see: Every count and average of a rule's results leaves out a trade its account bought while it held the stock
    static string RunningSoFar(PaperPageView page, PaperAccountView head, RevisionView running, VerdictRevisionView? row, string notYet)
    {
        PaperBoughtView[] bought = [.. page.Open.Concat(page.Closed).Where(trade => trade.Account == head.Key)];
        PaperBoughtView[] trades = [.. Counted(bought)];
        double[] ended = [.. ResultsOf(trades)];
        var again = bought.Length - trades.Length;
        var html = new StringBuilder(FormattableString.Invariant($"<h3 class=\"st-h\">What {Escaped(running.Name.ToLowerInvariant())} has done since {running.From:d MMM}</h3>"));

        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl\" data-running-revision=\"{running.Number}\"><thead><tr><th class=\"r\">Trades</th><th class=\"r\">Result</th><th>Against the other stocks</th><th>Did the change alter a trade?</th></tr></thead><tbody><tr>"));
        html.Append(FormattableString.Invariant($"<td class=\"r num\">{trades.Length}{(again > 0 ? FormattableString.Invariant($"<span class=\"row-note\">and {again} more of a stock it held</span>") : string.Empty)}</td>"));
        html.Append(FormattableString.Invariant($"<td class=\"r num\">{(ended.Length > 0 ? Escaped(PerRisk(ended.Average())) + " risked" : "none closed")}</td>"));
        html.Append(FormattableString.Invariant($"<td data-edge=\"{(row?.Edge is { } edge ? edge.ToString("R", Invariant) : "none")}\">{(row is null ? notYet : AgainstOthersCell(row, head.Family))}</td>"));
        html.Append(FormattableString.Invariant($"<td data-altered=\"{Escaped(row?.Altered ?? "none")}\">{(row is null ? notYet : Escaped(row.AlteredWords))}</td></tr></tbody></table></div>"));
        html.Append(row is not null && row.Closed != ended.Length && page.Sums is { } sums
            ? FormattableString.Invariant($"<p class=\"plan-foot\" data-closed-then=\"{row.Closed}\">The last two columns were worked out on {RevisionView.Day(sums.WorkedOn)}, when {(row.Closed == 0 ? "none" : row.Closed)} of its trades had closed.</p>")
            : string.Empty);

        return html.ToString();
    }

    // The rule followed as one account over each half, beside its index's fund, and its live line since it started running, which
    // stands where neither half does.
    public static string AccountCard(PaperPageView page, PaperAccountView head)
    {
        var html = new StringBuilder();

        if (page.Sums?.Of(head.Family) is not { } sums)
        {
            return CardSummary(AccountSummary(head.Family, null)) + NotYet();
        }

        var fund = sums.Accounts.FirstOrDefault()?.Fund ?? page.Fund?.Fund;

        html.Append(CardSummary(AccountSummary(head.Family, fund)));
        html.Append(sums.HoldsPastYears ? AccountHalves(head, sums) : NotYet());
        html.Append(FormattableString.Invariant($"<p class=\"sh-line\">{Escaped(SharpeSaid)}</p>"));

        if (sums.Half(VerdictHalves.Live) is { First: { } first } live)
        {
            var wait = VerdictArithmetic.LiveLineWait;

            html.Append(live.Weeks < wait
                ? FormattableString.Invariant($"<p class=\"sh-line\" data-live-weeks=\"{live.Weeks}\" data-live-to-go=\"{wait - live.Weeks}\">Since it started running on {RevisionView.Day(first)}: {live.Weeks} weeks of results. A Sharpe ratio and a worst fall need {wait} weeks, so they show here in {wait - live.Weeks} more weeks.</p>")
                : FormattableString.Invariant($"<p class=\"sh-line\" data-live-weeks=\"{live.Weeks}\" data-live-to-go=\"0\">Since it started running on {RevisionView.Day(first)}, over {live.Weeks} weeks: Sharpe ratio {Ratio(live.Sharpe)} ({live.Fund}: {Ratio(live.FundSharpe)}); worst fall {(live.Fall is { } fall ? Fallen(fall) : "none")} ({live.Fund}: {(live.FundFall is { } fundFall ? Fallen(fundFall) : "none")}).</p>"));
        }

        return html.Append(Stamp(page.Sums!)).ToString();
    }

    static string AccountHalves(PaperAccountView head, VerdictFamilyView sums)
    {
        var html = new StringBuilder("<p class=\"sh-line\" data-dividends>Both count dividends: the past prices of the stocks and of the fund already have every dividend in them.</p>");

        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl sums-halves\" data-account-card data-family=\"{Escaped(head.Family)}\"><thead><tr><th></th>{HalfHeads(sums)}</tr></thead><tbody>"));

        string Cells(Func<VerdictAccountView, string> cell) =>
            string.Concat(Halves.Select(half => sums.Half(half) is { } account
                ? FormattableString.Invariant($"<td data-h=\"{Escaped(HalfYears(sums, half))}\" data-half=\"{half}\" data-state=\"{Escaped(account.State)}\">{(account.State == VerdictHalves.Rebuilding ? BeingRebuilt : account.State != VerdictHalves.Walked ? NotWalkedHalf : Escaped(cell(account)))}</td>")
                : FormattableString.Invariant($"<td data-h=\"{Escaped(HalfYears(sums, half))}\" data-half=\"{half}\" data-state=\"none\">Not worked out yet</td>")));

        html.Append("<tr data-row=\"sharpe\"><td>Sharpe ratio against Treasury bills</td>").Append(Cells(one => FormattableString.Invariant($"{Ratio(one.Sharpe)} ({one.Fund}: {Ratio(one.FundSharpe)})"))).Append("</tr>");
        html.Append("<tr data-row=\"fall\"><td>Worst fall from a high</td>").Append(Cells(one => one.Fall is { } fall
            ? FormattableString.Invariant($"{Fallen(fall)}, from its high on {RevisionView.Day(one.FallHigh!.Value)} to its low on {RevisionView.Day(one.FallLow!.Value)} ({one.Fund}: {(one.FundFall is { } fundFall ? Fallen(fundFall) : "none")})")
            : "It never fell below a high")).Append("</tr>");
        html.Append("<tr data-row=\"back\"><td>Back to that high</td>").Append(Cells(one => one.Fall is null ? "-"
            : one.FallBack is not null ? FormattableString.Invariant($"{WeeksSaid(one.FallWeeks ?? 0)} after the low ({one.Fund}: {(one.FundFallWeeks is { } weeks ? WeeksSaid(weeks) : "none")})")
            : FormattableString.Invariant($"Not back yet, {WeeksSaid(one.FallWeeks ?? 0)} after the low"))).Append("</tr>");
        html.Append("<tr data-row=\"taken\"><td>Trades it took</td>").Append(Cells(one => FormattableString.Invariant($"{one.Taken}, and {one.NoCash} it had no cash for"))).Append("</tr>");

        return html.Append("</tbody></table></div>").ToString();
    }

    // The record a year at a time over each half, and its picks split by its index against its 200-day average.
    public static string YearsCard(PaperPageView page, PaperAccountView head)
    {
        if (page.Sums?.Of(head.Family) is not { HoldsPastYears: true } sums)
        {
            return CardSummary(IsBook(head.Family) ? BookYearsSummary(head.Family) : YearsSummary) + NotYet();
        }

        var book = IsBook(head.Family);
        var per = book ? "percentage points a month" : "per $1 risked";
        var html = new StringBuilder(CardSummary(book ? BookYearsSummary(head.Family) : YearsSummary));

        foreach (var half in Halves)
        {
            // Its years are of the nights its picks were made, so its heading is of the first of those.
            int? first = sums.Years.Where(year => year.Half == half && year.Picks > 0).Select(year => (int?)year.Year).Min();

            html.Append(FormattableString.Invariant($"<h4 class=\"sh-lbl\" data-half-years=\"{half}\">{Escaped(HalfYears(sums, half, first))}</h4>"));

            if (sums.Half(half) is not { } account)
            {
                html.Append("<p class=\"degraded\">Not worked out yet.</p>");

                continue;
            }

            if (account.State == VerdictHalves.Rebuilding)
            {
                html.Append(FormattableString.Invariant($"<p class=\"degraded\" data-half=\"{half}\" data-state=\"rebuilding\">{BeingRebuilt}</p>"));

                continue;
            }

            var recent = !book && half == VerdictHalves.Recent;
            var picks = recent && !page.Sums!.CountsTrades;
            VerdictYearView[] years = [.. sums.Years.Where(year => year.Half == half)];
            VerdictMarketView[] sides = [.. sums.Markets.Where(side => side.Half == half)];

            html.Append(YearBars(
                FormattableString.Invariant($" data-years data-family=\"{Escaped(head.Family)}\" data-half=\"{half}\""),
                book ? "Months" : picks ? "Picks" : "Trades closed",
                Meanings.Short("Against the others", "Against the other stocks, " + per, "r"),
                [.. years.Select(year => new YearBar(year.Year, year.Complete, year.Picks.ToString(Invariant), year.Edge, year.Edge is { } edge ? book ? SignedTwo(edge) : SignedCents(edge) : "none"))]));

            var complete = years.Where(year => year.Complete).ToArray();

            html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-better=\"{complete.Count(year => year.Call == "better")}\" data-complete=\"{complete.Length}\">Better in {complete.Count(year => year.Call == "better")} of {complete.Length} complete years.</p>"));

            if (recent)
            {
                html.Append(FormattableString.Invariant($"<p class=\"sh-line\" data-picks-counted>{Escaped(picks ? EveryPickCounted : TradesCounted)}</p>"));
            }

            if (sides.Length > 0)
            {
                var index = IndexOfSeries(sides[0].Series);

                html.Append(FormattableString.Invariant($"<p class=\"sh-line\">Split by {Escaped(index)} against its 200-day average on the night of the pick:</p><div class=\"tbl-wrap\"><table class=\"list-table sums-tbl\" data-sides data-half=\"{half}\"><tbody>"));

                foreach (var side in sides)
                {
                    var said = side.Side switch
                    {
                        "above" => Capitalised(index) + " above its 200-day average",
                        "below" => "Below it",
                        _ => "No 200-day average that night",
                    };

                    html.Append(FormattableString.Invariant($"<tr data-side=\"{Escaped(side.Side)}\"><td>{Escaped(said)}</td><td class=\"r num\">{side.Picks} {(book ? "months" : picks ? "picks" : "trades")}</td><td>{(side.Edge is { } edge ? Escaped(Compared(edge, per, book)) : "none")}</td></tr>"));
                }

                html.Append("</tbody></table></div>");
            }
        }

        return html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">{Escaped(YearsFoot)}</p>")).Append(Stamp(page.Sums!)).ToString();
    }

    // Beta and the result after it, the same-sector line and picking against trading, each half a column.
    public static string SourcesCard(PaperPageView page, PaperAccountView head)
    {
        if (page.Sums?.Of(head.Family) is not { HoldsPastYears: true } sums)
        {
            return CardSummary(SourcesSummary) + NotYet();
        }

        var book = IsBook(head.Family) ? head.Family : null;
        var html = new StringBuilder(CardSummary(SourcesSummary));
        var index = IndexOfFund(sums.Accounts.FirstOrDefault()?.Fund ?? "SPY");

        html.Append(FormattableString.Invariant($"<div class=\"tbl-wrap\"><table class=\"list-table sums-tbl sums-halves\" data-sources><thead><tr><th></th>{HalfHeads(sums)}</tr></thead><tbody>"));

        string Cells(Func<VerdictAccountView, string> cell) =>
            string.Concat(Halves.Select(half => sums.Half(half) is { } account
                ? FormattableString.Invariant($"<td data-h=\"{Escaped(HalfYears(sums, half))}\" data-half=\"{half}\">{(account.State == VerdictHalves.Rebuilding ? BeingRebuilt : account.State != VerdictHalves.Walked ? NotWalkedHalf : Escaped(cell(account)))}</td>")
                : FormattableString.Invariant($"<td data-h=\"{Escaped(HalfYears(sums, half))}\" data-half=\"{half}\">Not worked out yet</td>")));

        html.Append("<tr><td>" + Escaped(BetaRow) + "</td>").Append(Cells(one => BetaSaid(one, index))).Append("</tr>");
        html.Append("<tr><td>" + Escaped(AfterBetaRow) + "</td>").Append(Cells(one => AfterBetaSaid(one, book))).Append("</tr>");
        html.Append("<tr><td>" + Escaped(SectorRow) + "</td>").Append(Cells(one => SectorSaid(one, book))).Append("</tr>");
        html.Append("<tr><td>" + Escaped(PickingRow) + "</td>").Append(Cells(one => PickingSaid(one, index, book))).Append("</tr>");
        html.Append("</tbody></table></div>");
        html.Append(FormattableString.Invariant($"<p class=\"plan-foot\">{Escaped(SourcesFoot)}</p>"));

        foreach (var half in Halves)
        {
            if (sums.Half(half) is { State: VerdictHalves.Walked } account)
            {
                html.Append(CountedApart(account, HalfYears(sums, half) + ": "));
            }
        }

        return html.Append(Stamp(page.Sums!)).ToString();
    }

    // The four ways a record can look like skill when it is not, each in words off its stored row, as a rule's page and the
    // picker's accounts draw them.
    public const string BetaRow = "How jumpy its picks are (beta)";

    public const string AfterBetaRow = "After allowing for that";

    public const string SectorRow = "Against the same sector";

    public const string PickingRow = "Picking against trading";

    static string BetaSaid(VerdictAccountView one, string index) => one.Beta is { } beta
        ? FormattableString.Invariant($"{beta:0.00}: its picks moved {beta:0.00} times as much as {index} on average. The index itself is 1.")
        : "No pick holds a beta reading";

    static string AfterBetaSaid(VerdictAccountView one, string? book = null) => (one.AfterBeta, book) switch
    {
        (null, _) => "None read",
        ({ } after, null) => FormattableString.Invariant($"{Compared(after, "per $1 risked")} than {one.Fund} made over the same days at that jumpiness{OverTrades(one.AfterBetaPicks, one.Counted)}.") + RecordSaid(one),
        ({ } after, { } family) => FormattableString.Invariant($"{PerHolding(after)} than {one.Fund} made over the same days at that jumpiness{OverHoldings(one.AfterBetaPicks)}. {MonthsSaid(one, family)}"),
    };

    static string SectorSaid(VerdictAccountView one, string? book = null) => (one.SectorWhy, one.SectorEdge, book) switch
    {
        ({ }, _, _) => HeldAgainstSector,
        (_, null, _) => "None read",
        (_, { } sector, null) => FormattableString.Invariant($"{Compared(sector, "per $1 risked")} than the index's other stocks in the same sector, bought and sold the same way on the same days, against {(one.EveryEdge is { } every ? Compared(every, string.Empty) : "none")} than every other stock.") + BothOver(OverTrades(one.SectorPicks, one.Counted)),
        (_, { } sector, { } family) => FormattableString.Invariant($"{PerHolding(sector)} than the index's other stocks in the same sector over the same days, against {(one.EveryEdge is { } every ? PerHolding(every) : "none")} than {BookStocks(family)}.") + BothOver(OverHoldings(one.SectorPicks)),
    };

    static string PickingSaid(VerdictAccountView one, string index, string? book = null) => one.PickingShare is { } share
        ? FormattableString.Invariant($"{share * 100:0}% of its picks rose more than {index}'s middle stock over the days they were owned")
            + (book is { } family
                ? OverHoldings(one.PickingPicks) + ". " + MonthsSaid(one, family)
                : OverTrades(one.PickingPicks, one.Counted) + "." + RecordSaid(one))
        : "None read";

    // A book's record beside a figure worked a holding at a time: its own months, in points a month.
    static string MonthsSaid(VerdictAccountView one, string family) => one.RecordEdge is { } edge
        ? FormattableString.Invariant($"Its record is {Compared(edge, string.Empty, true)} than {BookStocks(family)}, over {one.Counted:N0} {(one.Counted == 1 ? "month" : "months")}.")
        : "Its record holds no month yet.";

    // The picks left out of the beta lines and the same-sector line, each counted, a line each where any is.
    static string CountedApart(VerdictAccountView account, string opening)
    {
        var html = new StringBuilder();

        if (account.NoBeta is > 0 and var noBeta)
        {
            html.Append(FormattableString.Invariant($"<p class=\"sh-line\">{Escaped(opening)}{noBeta} {(noBeta == 1 ? "pick holds" : "picks hold")} no beta reading and {(noBeta == 1 ? "is" : "are")} left out of the beta lines.</p>"));
        }

        if (account.SectorLone is > 0 and var lone)
        {
            html.Append(FormattableString.Invariant($"<p class=\"sh-line\">{Escaped(opening)}{(lone == 1 ? "1 pick was the only stock of its sector that night and is" : lone + " picks were the only stock of their sector that night and are")} left out of the same-sector line.</p>"));
        }

        return html.ToString();
    }

    static string AccountSummary(string family, string? fund) =>
        "Every trade the rule would have bought, walked as one account: "
        + (IsBook(family)
            ? "an equal amount in each stock, whatever its stop, and no buy without the cash for it."
            : "1% of the account risked a trade, at most 10% of it in one stock, and no buy without the cash for it.")
        + (fund is null ? string.Empty : FormattableString.Invariant($" Beside it, {fund}, {IndexOfFund(fund)}'s fund, bought and kept over the same weeks."));

    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    static string NotYet() => FormattableString.Invariant($"<p class=\"degraded\" data-sums=\"none\">{Escaped(OldResults.Or(NotWorkedOut))}</p>");

    static string Stamp(VerdictSumsView sums) =>
        FormattableString.Invariant($"<p class=\"plan-foot\" data-sums-run=\"{Escaped(sums.RunId)}\">Worked out on {RevisionView.Day(sums.WorkedOn)} from the store as it stood that day.</p>");

    static string WeeksSaid(int weeks) => FormattableString.Invariant($"{weeks} {(weeks == 1 ? "week" : "weeks")}");

    // A book's figure over its holdings, stored as a share of each one's buy, in percentage points a holding.
    // A figure that rounds to nought at the places drawn is no more and no less, and never "less" by a sign it does not show.
    // see: A difference that rounds to nought is drawn with no sign and called neither less nor worse
    static string PerHolding(double share) => Unsigned(share * 100, 2) == 0
        ? Level
        : FormattableString.Invariant($"{Math.Abs(share) * 100:0.00} percentage points a holding {(share > 0 ? "more" : "less")}");

    // A figure against another in words: how far above or below it, and per what; a book's over its months, stored in
    // percentage points a month.
    public static string Compared(double figure, string per, bool book = false) => Unsigned(figure, 2) == 0
        ? $"{Level} {per}".TrimEnd()
        : book
            ? FormattableString.Invariant($"{Math.Abs(figure):0.00} percentage points a month {(figure > 0 ? "more" : "less")}")
            : FormattableString.Invariant($"${Math.Abs(figure):0.00} {(figure > 0 ? "more" : "less")} {per}").TrimEnd();

    const string Level = "no more and no less";

    // A year's word as drawn: a worse year whose edge rounds to nought at the places it is drawn to reads even, since the
    // difference shown beside it is none.
    public static string YearWord(string word, double? edge) =>
        string.Equals(word, PaperAccount.Worse, StringComparison.OrdinalIgnoreCase) && edge is { } held && Unsigned(held, 2) == 0
            ? (char.IsUpper(word[0]) ? PaperAccount.Even : PaperAccount.Even.ToLowerInvariant())
            : word;

    public static string Ratio(double? ratio) => ratio is { } value ? value.ToString("0.00", Invariant) : "none";

    static string Fallen(double fall) => FormattableString.Invariant($"-{fall * 100:0.0}%");

    static string IndexOfFund(string fund) => fund switch
    {
        "IJH" => "the S&P 400",
        "IJR" => "the S&P 600",
        _ => "the S&P 500",
    };

    static string IndexOfSeries(string series) => series switch
    {
        "IJH" => "IJH, the S&P 400's fund,",
        "IJR" => "IJR, the S&P 600's fund,",
        _ => "the S&P 500",
    };
}
