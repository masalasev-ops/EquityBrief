using System.Globalization;
using System.Net;
using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Verdicts;

namespace EquityBrief.Worker.Verdicts;

// The page a sums run writes in its proof mode: each line's figures with what each was worked from, each week's value beside
// the bill read for it and the fund's, and every pick with what the account did with it, for the operator to open in a
// browser. A new file each run under the data root, none replaced and none removed; no row of the store is written.
// see: The verdict sums run weekly and after each monthly run as a job of their own, and store every figure the pages draw
// see: Sharpe is read off an account's weekly results above the week's Treasury bill
public static class VerdictProof
{
    public static string Write(string dataRoot, VerdictRun run)
    {
        var folder = Path.Combine(dataRoot, VerdictSums.ProofFolder);

        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, run.RunId + ".html");

        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));

        writer.Write(Page(run));

        return path;
    }

    public static string Page(VerdictRun run)
    {
        var page = new StringBuilder();
        var rules = run.Lines.Select(line => (line.Index, line.Family)).Distinct().ToArray();

        page.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>The verdict sums, ").Append(Html(run.RunId)).Append("</title>\n<style>\n")
            .Append(":root { color-scheme: light dark; --line: #c8c8c8; --soft: #f3f3f3; }\n")
            .Append("@media (prefers-color-scheme: dark) { :root { --line: #4a4a4a; --soft: #222; } }\n")
            .Append("body { font: 15px/1.5 system-ui, sans-serif; margin: 1.5rem; max-width: 76rem; }\n")
            .Append("table { border-collapse: collapse; margin: 0.5rem 0 1.5rem; font-variant-numeric: tabular-nums; }\n")
            .Append("th, td { border: 1px solid var(--line); padding: 0.2rem 0.5rem; text-align: right; vertical-align: top; }\n")
            .Append("th { background: var(--soft); } td.words, th.words { text-align: left; }\n")
            .Append("details { margin: 0.5rem 0 1rem; } summary { cursor: pointer; font-weight: 600; }\n")
            .Append(".scroll { overflow-x: auto; }\n</style>\n</head>\n<body>\n");

        page.Append("<h1>The verdict sums: ")
            .Append(Html(string.Join(", ", rules.Select(rule => OwnStepCandidate.NameOf(rule.Index) + "'s " + Title(rule.Family)))))
            .Append("</h1>\n<p>Worked by run ").Append(Html(run.RunId)).Append(" from the store as it stood, its newest session ")
            .Append(Day(run.Through)).Append(". This page is a proof: no row of the store was written.</p>\n");

        Bills(page, run.Bills);

        foreach (var line in run.Lines)
        {
            Line(page, line, run.Bills.All);
        }

        Revisions(page, run.Revisions);

        page.Append("</body>\n</html>\n");

        return page.ToString();
    }

    // Each live rule's revisions, newest first: the sessions each ran, what changed going into it and why, what the next
    // changed, its trades and what those closed made, and whether its change altered a trade, with how many lines read no reason.
    static void Revisions(StringBuilder page, IReadOnlyList<VerdictRevision> revisions)
    {
        page.Append("<h2>Each rule's revisions</h2>\n<p>")
            .Append(FormattableString.Invariant($"{revisions.Count} revision(s) of {revisions.Select(one => (one.Index, one.Family)).Distinct().Count()} live rule(s); "))
            .Append(FormattableString.Invariant($"{revisions.Count(one => one.Why == RevisionReasons.NoReason)} read \"{RevisionReasons.NoReason}\".</p>\n"));

        foreach (var rule in revisions.GroupBy(one => (one.Index, one.Family)))
        {
            page.Append("<h3>").Append(Html(OwnStepCandidate.NameOf(rule.Key.Index) + "'s " + Title(rule.Key.Family))).Append("</h3>\n<div class=\"scroll\"><table>\n")
                .Append("<tr><th>Revision</th><th>First session</th><th>Last session</th><th class=\"words\">What changed going into it</th><th class=\"words\">Why</th>")
                .Append("<th class=\"words\">From</th><th class=\"words\">What the next revision changed</th><th>Trades</th><th>Closed</th><th>Result per $1 risked</th>")
                .Append("<th>Against the other stocks</th><th class=\"words\">Did the change alter a trade?</th></tr>\n");

            foreach (var one in rule.OrderByDescending(one => one.Number))
            {
                page.Append("<tr><td>").Append(one.Number.ToString(CultureInfo.InvariantCulture)).Append("</td><td>").Append(Day(one.From)).Append("</td><td>")
                    .Append(Day(one.Until)).Append("</td><td class=\"words\">").Append(Html(one.Changed)).Append("</td><td class=\"words\">").Append(Html(one.Why))
                    .Append("</td><td class=\"words\">").Append(Html(one.WhyFrom ?? string.Empty)).Append("</td><td class=\"words\">").Append(Html(one.Next ?? "-"))
                    .Append("</td><td>").Append(one.Trades.ToString(CultureInfo.InvariantCulture)).Append("</td><td>").Append(one.Closed.Closed.ToString(CultureInfo.InvariantCulture))
                    .Append("</td><td>").Append(Result(one.Result)).Append("</td><td>").Append(Result(one.Edge))
                    .Append(one.Closed.Closed == 0 ? string.Empty : Html(one.Edge is null ? " " + one.Closed.None() : " " + one.Closed.Over())).Append("</td><td class=\"words\">")
                    .Append(Html(one.AlteredWords)).Append("</td></tr>\n");
            }

            page.Append("</table></div>\n");
        }
    }

    static void Bills(StringBuilder page, VerdictBills bills)
    {
        page.Append("<h2>Treasury bills</h2>\n<p>")
            .Append(bills.All.Count > 0
                ? FormattableString.Invariant($"{bills.All.Count} sessions' 3-month par yields, from {Day(bills.All[0].Session)} to {Day(bills.All[^1].Session)}, read off the Treasury's daily par yield curve in {bills.Requests} request(s), one a year. ")
                : FormattableString.Invariant($"No 3-month par yield was read, in {bills.Requests} request(s). "))
            .Append("Each week's bill is the yield on the week's last session that holds one, over 100 and over 52.")
            .Append(bills.Refused is { } refused ? " The Treasury refused " + Html(refused) + ", so a week with no bill draws no Sharpe ratio." : string.Empty)
            .Append("</p>\n");
    }

    static void Line(StringBuilder page, VerdictLine line, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var values = line.Walk?.Values ?? [];

        page.Append("<h2>").Append(Html(OwnStepCandidate.NameOf(line.Index) + "'s " + (VerdictLoop.IsChange(line.Family) ? VerdictLoop.Words(line.Family) : Title(line.Family)) + ": " + HalfWords(line.Family, line.Half, values))).Append("</h2>\n");

        if (line.State != VerdictLine.Walked)
        {
            page.Append("<p>").Append(line.State == VerdictLine.Rebuilding ? "Being rebuilt. " : "Not walked. ").Append(Html(line.Why ?? string.Empty))
                .Append(line.RecordEdge is not null ? " The record box's figure: " + Html(Record(line)) + "." : string.Empty).Append("</p>\n");
            Splits(page, line);

            return;
        }

        if (values.Count == 0)
        {
            page.Append("<p>No session was walked.</p>\n");

            return;
        }

        page.Append("<table>\n<tr><th class=\"words\"></th><th>The account</th><th>").Append(Html(line.Fund)).Append(" held over the same sessions</th></tr>\n");
        Row(page, "Started with", Money(line.Start) + " before " + Day(values[0].Session), Money(line.Start) + " before " + Day(values[0].Session));
        Row(page, "Value at the last session", Money(values[^1].Value) + " on " + Day(values[^1].Session), line.FundValues.Count > 0 ? Money(line.FundValues[^1].Value) : "none read");
        Row(page, "Weeks of results", Whole(line.Account.Weeks.Count), Whole(line.FundFigures.Weeks.Count));
        Row(page, "Sharpe ratio against Treasury bills", Ratio(line.Account.Sharpe), Ratio(line.FundFigures.Sharpe));
        Row(page, "Worst fall from a high", Fall(line.Account.Fall), Fall(line.FundFigures.Fall));
        Row(page, "Back to that high", Back(line.Account.Fall), Back(line.FundFigures.Fall));

        var picker = VerdictPicker.IsPicker(line.Family);

        if (line.Half != VerdictHalf.Live || picker)
        {
            Row(page, "Trades it took", FormattableString.Invariant($"{line.Taken}, and {line.NoCash} it had no cash for"), string.Empty);
            Row(page, "Picks skipped for another reason", Whole(line.Skipped), string.Empty);
            Row(page, "Picks that were no trade of the account", Whole(line.NoTrade), string.Empty);
            Row(
                page,
                picker ? "Its closed picks, each measured on its own" : "The record box's figure",
                Record(line),
                string.Empty);

            if (line.Beta is { } beta)
            {
                Row(page, "How jumpy its picks are (beta)", beta.Beta is { } mean ? FormattableString.Invariant($"{mean:0.00}, over {beta.Picks} closed picks") : "none", "1, the index itself");
                Row(page, "Result after beta", beta.AfterBeta is { } after ? FormattableString.Invariant($"{Signed(after)} per {(VerdictSums.IsBook(line.Family) ? "$1 bought" : "$1 risked")}, over {beta.AfterPicks} picks") : "none", string.Empty);
                Row(page, "Closed picks holding no beta reading, left out of both", Whole(beta.NoReading), string.Empty);
            }

            if (line.Sector is { } sector)
            {
                var per = VerdictSums.IsBook(line.Family) ? "$1 bought" : "$1 risked";

                if (sector.Why is { } why)
                {
                    Row(page, "Against the same sector", why, string.Empty);
                }
                else
                {
                    Row(page, "Against the same sector", sector.Edge is { } edge ? FormattableString.Invariant($"{Signed(edge)} per {per} than the index's other stocks in the same sector, over {sector.Picks} closed picks") : "none", sector.EveryEdge is { } every ? FormattableString.Invariant($"{Signed(every)} than every other stock, over the same picks") : string.Empty);
                    Row(page, "Closed picks that were the only stock of their sector that night, left out", Whole(sector.Lone), string.Empty);
                    Row(page, "Closed picks with no sector read, left out", Whole(sector.NoSector), string.Empty);
                }
            }

            if (line.Picking is { } picking)
            {
                Row(page, "Picking against trading", picking.Share is { } share ? FormattableString.Invariant($"{share * 100:0}% of its closed picks rose more than the index's middle stock over the days they were held, {picking.Beat} of {picking.Picks}") : "none", "a pick level with it does not beat it");
            }
        }

        if (line.Half == VerdictHalf.Live)
        {
            if (!picker)
            {
                Row(page, "Trades it took", FormattableString.Invariant($"{line.Taken}, and {line.NoCash} it had no cash for"), string.Empty);

                if (line.LeftOut > 0)
                {
                    Row(page, "Left out of its results", FormattableString.Invariant($"{line.LeftOut} bought again while its account already held the stock"), string.Empty);
                }
            }

            Row(page, "Its weeks before a Sharpe ratio and a worst fall are drawn", Whole(VerdictArithmetic.LiveLineWait), string.Empty);
        }

        page.Append("</table>\n");

        Splits(page, line);
        Weeks(page, line, bills);

        if (line.Rows.Count > 0)
        {
            Picks(page, line);
        }
    }

    static void Weeks(StringBuilder page, VerdictLine line, IReadOnlyList<(DateOnly Session, double ThreeMonth)> bills)
    {
        var fund = line.FundFigures.Weeks.ToDictionary(week => week.Session);

        page.Append("<details><summary>").Append(Whole(line.Account.Weeks.Count)).Append(" weeks, each at its last session's close</summary>\n<div class=\"scroll\"><table>\n")
            .Append("<tr><th>Week's last session</th><th>The account</th><th>Its result</th><th>Bill read on</th><th>3-month yield, per cent a year</th><th>The week's bill</th><th>")
            .Append(Html(line.Fund)).Append("</th><th>Its result</th></tr>\n");

        foreach (var week in line.Account.Weeks)
        {
            var read = VerdictArithmetic.BillRead(week.Session, bills);
            var held = fund.GetValueOrDefault(week.Session);

            page.Append("<tr><td>").Append(Day(week.Session)).Append("</td><td>").Append(Money(week.Value)).Append("</td><td>").Append(Share(week.Result))
                .Append("</td><td>").Append(read is { } bill ? Day(bill.Session) : "none").Append("</td><td>")
                .Append(read is { } yield ? yield.ThreeMonth.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty)
                .Append("</td><td>").Append(week.Bill is { } rate ? Share(rate) : string.Empty)
                .Append("</td><td>").Append(held is null ? string.Empty : Money(held.Value)).Append("</td><td>").Append(held is null ? string.Empty : Share(held.Result))
                .Append("</td></tr>\n");
        }

        page.Append("</table></div></details>\n");
    }

    static void Picks(StringBuilder page, VerdictLine line)
    {
        page.Append("<details><summary>").Append(Whole(line.Rows.Count)).Append(" picks, each with what the account did with it</summary>\n<div class=\"scroll\"><table>\n")
            .Append("<tr><th>#</th><th class=\"words\">Stock</th><th>Listed</th><th>Bought</th><th>Sold</th><th>")
            .Append(VerdictSums.IsBook(line.Family) ? "Result per $1 bought" : "Result per $1 risked").Append("</th><th>Benchmark</th>")
            .Append("<th>Less the benchmark</th><th>Beta</th><th>After beta</th><th class=\"words\">Sector</th><th>Others in it</th><th>Their mean</th><th>Every member's</th><th>Its move</th><th>The middle member's</th><th>Beat it</th><th>Buy</th><th>Stop</th><th>Sale</th><th>Shares</th><th class=\"words\">In the account</th><th class=\"words\">Why</th></tr>\n");

        for (var at = 0; at < line.Rows.Count; at++)
        {
            var (pick, taken) = line.Rows[at];
            var (beta, afterBeta) = at < line.RowBetas.Count ? line.RowBetas[at] : (null, null);
            var sector = at < line.RowSectors.Count ? line.RowSectors[at] : null;
            var picked = at < line.RowPicking.Count ? line.RowPicking[at] : null;

            page.Append("<tr><td>").Append(Whole(at + 1)).Append("</td><td class=\"words\">").Append(Html(pick.Ticker))
                .Append("</td><td>").Append(Day(pick.Listed)).Append("</td><td>").Append(Day(pick.Bought)).Append("</td><td>").Append(Day(pick.Sold))
                .Append("</td><td>").Append(Result(pick.Result)).Append("</td><td>").Append(Result(pick.Benchmark)).Append("</td><td>").Append(Result(pick.Edge))
                .Append("</td><td>").Append(Result(beta)).Append("</td><td>").Append(Result(afterBeta))
                .Append("</td><td class=\"words\">").Append(Html(sector?.Sector ?? string.Empty)).Append("</td><td>").Append(sector is null ? string.Empty : Whole(sector.Others))
                .Append("</td><td>").Append(Result(sector?.SectorMean)).Append("</td><td>").Append(Result(sector?.EveryMean))
                .Append("</td><td>").Append(picked is null ? string.Empty : Share(picked.Move)).Append("</td><td>").Append(picked?.Middle is { } middle ? Share(middle) : string.Empty)
                .Append("</td><td>").Append(picked?.Beat is { } beat ? (beat ? "yes" : "no") : string.Empty)
                .Append("</td><td>").Append(Price(pick.Buy)).Append("</td><td>").Append(Price(pick.Stop)).Append("</td><td>").Append(Price(pick.Sale))
                .Append("</td><td>").Append(Whole(taken?.Shares ?? 0)).Append("</td><td class=\"words\">").Append(Html(VerdictSums.TakenWords(pick, taken)))
                .Append("</td><td class=\"words\">").Append(Html(pick.NoTrade ?? taken?.Skipped ?? string.Empty)).Append("</td></tr>\n");
        }

        page.Append("</table></div></details>\n");
    }

    // A half's record a year at a time, its count of better complete years, and its split by its index against its 200-day
    // average on each pick's night, each over what the half's mean is over.
    // see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night
    static void Splits(StringBuilder page, VerdictLine line)
    {
        if (line.Years.Count == 0 && line.Sides.Count == 0)
        {
            return;
        }

        var book = VerdictSums.IsBook(line.Family);
        var (better, complete) = VerdictSplits.BetterIn(line.Years);
        var counted = book ? "Months counted" : "Picks counted";

        page.Append("<p>Better in ").Append(Whole(better)).Append(" of ").Append(Whole(complete)).Append(" complete years.</p>\n")
            .Append("<table>\n<tr><th>Year</th><th>").Append(counted).Append("</th><th>Against the other stocks</th><th class=\"words\">Better or worse</th><th class=\"words\">The whole year</th></tr>\n");

        foreach (var year in line.Years)
        {
            page.Append("<tr><td>").Append(year.Year.ToString(CultureInfo.InvariantCulture)).Append("</td><td>").Append(Whole(year.Picks)).Append("</td><td>")
                .Append(Html(Against(book, year.Edge))).Append("</td><td class=\"words\">").Append(Html(year.Call ?? "none")).Append("</td><td class=\"words\">")
                .Append(year.Complete ? "yes" : "not yet").Append("</td></tr>\n");
        }

        page.Append("</table>\n");

        if (line.Sides.Count == 0)
        {
            return;
        }

        page.Append("<table>\n<tr><th class=\"words\">").Append(Html(line.SidesSeries ?? string.Empty)).Append(" against the average of its ")
            .Append(Whole(VerdictSplits.Closes)).Append(" closes ending on the night</th><th>").Append(counted).Append("</th><th>Against the other stocks</th></tr>\n");

        foreach (var side in line.Sides)
        {
            var words = side.Side switch
            {
                VerdictSplits.Above => "Above it",
                VerdictSplits.Below => "Below it, or level with it",
                _ => "No average: no close that night, or fewer closes before it",
            };

            page.Append("<tr><td class=\"words\">").Append(Html(words)).Append("</td><td>").Append(Whole(side.Picks)).Append("</td><td>")
                .Append(Html(Against(book, side.Edge))).Append("</td></tr>\n");
        }

        page.Append("</table>\n");
    }

    static string Against(bool book, double? edge) =>
        edge is not { } value ? "none"
        : book ? FormattableString.Invariant($"{(value < 0 ? "-" : "+")}{Math.Abs(value):0.00} percentage points a month")
        : FormattableString.Invariant($"{Signed(value)} per $1 risked");

    static void Row(StringBuilder page, string name, string account, string fund) =>
        page.Append("<tr><td class=\"words\">").Append(Html(name)).Append("</td><td>").Append(Html(account)).Append("</td><td>").Append(Html(fund)).Append("</td></tr>\n");

    // The record box's figure for a half: a swing rule's per $1 risked over its picks, a book's in percentage points a month
    // over its months.
    static string Record(VerdictLine line) =>
        VerdictSums.IsBook(line.Family)
            ? line.RecordEdge is { } points
                ? FormattableString.Invariant($"{(points < 0 ? "-" : "+")}{Math.Abs(points):0.00} percentage points a month against holding the stocks it is measured against in equal amounts, over {line.Counted} months")
                : FormattableString.Invariant($"none, over {line.Counted} months")
            : line.RecordEdge is { } edge
                ? FormattableString.Invariant($"{Signed(edge)} per $1 risked against the index's other stocks bought the same way, over {line.Counted} picks")
                : FormattableString.Invariant($"none, over {line.Counted} picks");

    // A half's heading in words, with the sessions it was walked over.
    static string HalfWords(string family, string half, IReadOnlyList<(DateOnly Session, decimal Value)> values)
    {
        var span = values.Count > 0 ? " (" + Day(values[0].Session) + " to " + Day(values[^1].Session) + ")" : string.Empty;

        return half switch
        {
            VerdictHalf.Long => "the long test's years to 2018" + span,
            VerdictHalf.Recent when VerdictLoop.IsChange(family) => "the per-rule test's test years, as its four checks read them" + span,
            VerdictHalf.Recent => (VerdictSums.IsBook(family) ? "2019 to now, the book's own walk" : "2019 to now, the plan's test") + span,
            _ => "its live account since it started running" + span,
        };
    }

    static string Fall(VerdictFall? fall) =>
        fall is null ? "none" : FormattableString.Invariant($"-{fall.Fall * 100:0.0}%, from its high on {Day(fall.High)} to its low on {Day(fall.Low)}");

    static string Back(VerdictFall? fall) =>
        fall is null ? "none"
        : fall.Back is { } back ? FormattableString.Invariant($"{fall.Weeks} weeks after the low, on {Day(back)}")
        : FormattableString.Invariant($"Not back yet, {fall.Weeks} weeks after the low");

    static string Title(string family) => family.Length == 0 ? family : char.ToUpperInvariant(family[0]) + family[1..];

    static string Money(decimal value) => "$" + value.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Price(decimal? value) => value is { } price ? price.ToString("0.00##", CultureInfo.InvariantCulture) : string.Empty;

    static string Ratio(double? value) => value is { } ratio ? ratio.ToString("0.00", CultureInfo.InvariantCulture) : "none";

    static string Signed(double value) => (value < 0 ? "-$" : "$") + Math.Abs(value).ToString("0.00", CultureInfo.InvariantCulture);

    static string Result(double? value) => value is { } result ? result.ToString("0.0000", CultureInfo.InvariantCulture) : string.Empty;

    static string Share(double value) => (value * 100).ToString("0.000", CultureInfo.InvariantCulture) + "%";

    static string Whole(long value) => value.ToString("#,##0", CultureInfo.InvariantCulture);

    static string Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    static string Html(string text) => WebUtility.HtmlEncode(text);
}
