using System.Globalization;
using System.Text;
using EquityBrief.Core.Families;
using EquityBrief.Core.History;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Loop;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// One family's year on one index under one reading, as the long build wrote it.
public sealed record LongYearRow(string Index, string Family, int Year, string Reading, int Settled, int Targets, double? EdgeAfterCost, int Crossing, double? EdgeAfterCostWithout)
{
    // From the 23.6 correction the year's settled setups past 20 risks either way, counted as no result.
    public int Outlying { get; init; }
}

// What the History page draws of the long ledger: the session the long history was read through and each family's years.
public sealed record LongYearsView(string? ReadThrough, IReadOnlyList<LongYearRow> Rows);

// The History page's families by year from 2005: on each index and the three pooled, every setup of the ledger settled,
// whether the live rule passed it or not, the share reaching its target and the mean edge after costs as ruled, the same at
// the last price beside it, 2008 marked, each year saying what of the strategy was chosen on it, the drift's years labelled
// mostly survivors and the S&P 400's and 600's years to 2008 labelled lower coverage. The ledger walks each setup by its
// pattern's own first plan, so nothing here reads the buy price, stop or take-profit the live orders carry.
// see: The long ledger is read over the long spans and the long prices with the store's own closes after them, each setup under the rule as ruled and with a stock whose prices stop ended at its last price
public sealed partial class SinglePageApp
{
    public const string LongYearsLede =
        "Every stock that came near a strategy's pattern, by year from 2005, whether the strategy picked it or not. These are not the strategy's own trades. Each is bought at the next open and sold by the pattern's first plan, not at the buy price, stop and take-profit today's orders use. The last column says how much more or less they made, after costs, than the same plan on every stock they are set against. Where a stock's prices stop while it is held, the first figure leaves it out and the figure beside it counts it at its last price.";

    // The heading of what the cases made over the stocks they are set against, a price strategy's for each dollar it put at risk.
    public const string LongYearsAhead = "Against every stock";

    public const string LongYearsAheadARisk = "Against every stock, per $1";

    // How a price pattern's first plan sells, and how a monthly or a filing-led strategy's does.
    public const string LongYearsPattern = "Its first plan sells at the pattern's own stop, target or time limit.";

    public const string LongYearsHeld = "Its first plan has no stop or take-profit: a stock is sold when it drops out of the list, or after a year.";

    public const string LongYearsOrders = "The buy price and stop its orders use were first chosen on those years too.";

    // What of a strategy was chosen on one of its years.
    public const string SettingsYear = "settings chosen on it";

    public const string PlanYear = "plan chosen on it";

    public const string UnusedYear = "nothing chosen on it";

    public const string Pooled = "pooled";

    static readonly (string Index, string Name)[] LongYearIndices = [("GSPC", "S&P 500"), ("MID", "S&P 400"), ("SML", "S&P 600"), (Pooled, "All three")];

    // Every family folded under a line linking each to a page of its own, or the family named alone and open.
    string LongYearsCard(LongYearsView view, string? named = null)
    {
        if (view.Rows.Count == 0)
        {
            return OldResults.WaitsByHand()
                ? NoneByHand("Long ledger", "Each family by year", "long-years")
                : Cards.Computed("Long ledger", "<p class=\"empty\">The long ledger has not been written. <code>ledger-build --long</code> writes it on each index.</p>", title: "Each family by year", lede: LongYearsLede, region: "long-years");
        }

        var body = new StringBuilder();
        var families = view.Rows.Select(row => row.Family).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var alone = named is not null && families.Contains(named, StringComparer.Ordinal);

        body.Append(alone
            ? $"<p class=\"cu-back\"><a href=\"{HistoryAddress(HistoryFamiliesPart)}\" data-back>Every family</a></p>"
            : "<p class=\"read\" data-families>Each on its own: " + string.Join(" · ", families.Select(family => $"<a href=\"{HistoryAddress(HistoryFamiliesPart, "&amp;family=" + Uri.EscapeDataString(family))}\" data-family-page=\"{Escaped(family)}\">{Escaped(MarkRenderer.FamilyName(family))}</a>")) + "</p>");

        foreach (var family in alone ? [named!] : families)
        {
            var rows = view.Rows.Where(row => row.Family == family).ToArray();
            var years = rows.Select(row => row.Year).Distinct().Order().ToArray();
            var book = family is HeavyweightRule.Name or QualityRule.Name or ImprovingRule.Name;

            var outlying = rows.Where(row => row.Reading == LongLedger.AsRuled).Sum(row => row.Outlying);

            body.Append(Invariant($"<details data-family=\"{Escaped(family)}\"{(alone ? " open" : string.Empty)}><summary>{Escaped(MarkRenderer.FamilyName(family))}: {rows.Where(row => row.Reading == LongLedger.AsRuled).Sum(row => row.Settled):N0} past cases, {years[0]} to {years[^1]}{(outlying > 0 ? Invariant($", {outlying:N0} past {LongLedger.OutlyingRisks} risks counted as no result") : string.Empty)}</summary>"));
            body.Append($"<p class=\"read\" data-chosen=\"{Escaped(family)}\">{Escaped(LongYearsChosen(family))}</p>");

            if (family == DriftRule.Name)
            {
                body.Append($"<p class=\"read\" data-note=\"survivors\">{Escaped(LongFirstYears.SurvivorsNote)}</p>");
            }

            body.Append($"<div class=\"tbl-wrap\"><table class=\"history-table\"{RepeatedRows.Records(RepeatedRows.Years)} data-table=\"long-years\"><thead><tr><th>Year</th>");
            body.Append(string.Concat(LongYearIndices.Select(index => $"<th class=\"r\" colspan=\"3\">{Escaped(index.Name)}</th>")));
            body.Append("</tr><tr><th></th>");
            body.Append(string.Concat(LongYearIndices.Select(_ => "<th class=\"r\">Cases</th><th class=\"r\">At target</th><th class=\"r\">" + (book ? LongYearsAhead : LongYearsAheadARisk) + "</th>")));
            body.Append("</tr></thead><tbody>");

            foreach (var year in years)
            {
                var chosen = LongYearChosen(family, year);
                var marks = year == LongLedger.Crisis ? " data-crisis=\"2008\"" : string.Empty;

                body.Append(Invariant($"<tr data-year=\"{year}\" data-chosen=\"{Escaped(chosen)}\"{marks}><td>{year}{(year == LongLedger.Crisis ? " <span class=\"on\">crisis</span>" : string.Empty)} <span class=\"on\">{Escaped(chosen)}</span></td>"));

                foreach (var (index, _) in LongYearIndices)
                {
                    var asRuled = Year(rows, index, year, LongLedger.AsRuled);
                    var lastPrice = Year(rows, index, year, LongLedger.LastPrice);
                    var lower = index is "MID" or "SML" && year <= LongFloors.LowerThrough ? Invariant($" title=\"{Escaped(LongFloors.LowerLabel)}\" data-note=\"lower\"") : string.Empty;

                    body.Append(Invariant($"<td class=\"n\" data-index=\"{index}\"{lower}>{asRuled.Settled:N0}</td>"));
                    body.Append(Invariant($"<td class=\"n\">{(asRuled.Settled > 0 ? (100.0 * asRuled.Targets / asRuled.Settled).ToString("0", CultureInfo.InvariantCulture) + "%" : "none")}</td>"));
                    body.Append(Invariant($"<td class=\"n\" data-edge=\"{Shown(asRuled.Edge, book)}\">{Shown(asRuled.Edge, book)} <span class=\"on\">last price {Shown(lastPrice.Edge, book)}</span></td>"));
                }

                body.Append("</tr>");
            }

            body.Append("</tbody></table></div></details>");
        }

        body.Append(Invariant($"<p class=\"read\" data-note=\"lower\">The S&amp;P 400's and 600's years to {LongFloors.LowerThrough}: {Escaped(LongFloors.LowerLabel)}.</p>"));

        return Cards.Computed(
            "Long ledger",
            body.ToString(),
            title: "Each family by year",
            lede: LongYearsLede,
            stamp: view.ReadThrough is { } through ? $"<span class=\"run\">read through {Escaped(through)}</span>" : null,
            region: "long-years");
    }

    // Which years chose what of a strategy and how its first plan sells, the settings and the take-profit said as its own page
    // says them; a rule that trades no plan of its own naming its settings alone.
    public static string LongYearsChosen(string family) =>
        PlanPoints.Families.Contains(family, StringComparer.Ordinal) ? $"{MarkRenderer.SettingsChosenOn} {MarkRenderer.ExitChosenOn(family)} {LongYearsOrders} {LongYearsPattern}"
        : BookSetups.IsBook(family) ? $"{MarkRenderer.SettingsChosenOn} {MarkRenderer.ExitChosenOn(family)} {LongYearsHeld}"
        : $"{MarkRenderer.SettingsChosenOn} {LongYearsPattern}";

    // What was chosen on one year: the settings on every year from 2019; on a year before it a price strategy's plan, whose
    // test read every year from 2005; Quality's and Fundamentals' plan from their test's first year on each index, naming the
    // indexes where it had not started on all three; and nothing on any other.
    public static string LongYearChosen(string family, int year)
    {
        if (LongLedger.ChosenOn(year))
        {
            return SettingsYear;
        }

        if (PlanPoints.Families.Contains(family, StringComparer.Ordinal))
        {
            return PlanYear;
        }

        var read = family is QualityRule.Name or ImprovingRule.Name
            ? LongYearIndices.Where(index => index.Index != Pooled && LongTest.FirstTestYear(family, index.Index) <= year).Select(index => index.Name).ToArray()
            : [];

        return read.Length == 0 ? UnusedYear
            : read.Length == LongYearIndices.Length - 1 ? PlanYear
            : $"{PlanYear}, {string.Join(" and ", read)}";
    }

    // One index's year, or the three pooled: the trades settled, those at target and the mean edge after costs weighted by
    // the trades each index settled.
    static (int Settled, int Targets, double? Edge) Year(IReadOnlyList<LongYearRow> rows, string index, int year, string reading)
    {
        var held = rows.Where(row => row.Year == year && row.Reading == reading && (index == Pooled || row.Index == index)).ToArray();
        var weighed = held.Where(row => row.EdgeAfterCost is not null && row.Settled > 0).ToArray();
        var settled = weighed.Sum(row => row.Settled);

        return (held.Sum(row => row.Settled), held.Sum(row => row.Targets), settled == 0 ? null : weighed.Sum(row => row.Settled * row.EdgeAfterCost!.Value) / settled);
    }

    // A price strategy's edge as dollars for each dollar risked and a monthly or filing-led one's in per cent of its buy.
    static string Shown(double? edge, bool book) =>
        edge is not { } held ? "none"
        : book ? (held * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%"
        : EquityBrief.Core.SignedFigure.Of(held, EquityBrief.Core.SignedFigure.Cents);
}
