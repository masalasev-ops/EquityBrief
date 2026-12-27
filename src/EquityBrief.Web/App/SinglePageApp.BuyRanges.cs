using System.Globalization;
using System.Text;
using EquityBrief.Core.Loop;

namespace EquityBrief.Web.App;

// The buy range's newest widths test: the day it ran and its rows on the index.
public sealed record BuyRangeTableView(string Day, IReadOnlyList<RangeWidthRow> Rows)
{
    // Whether the run walked the AI stock picker's menu over the price families' setups, its width provisional.
    public bool Provisional { get; init; }

    // Whether the run walked the AI stock picker's menu over every member on every session, its width replacing the
    // provisional one.
    public bool EveryMember { get; init; }

    public string? Run { get; init; }
}

// The buy range's widths on the Improvement loop page for the index it reads: when the test last ran and the width it chose,
// every width beside the buy at the open over 2005 to 2018 and from 2019, what each missed and kept out of, each setup or plan on
// its own folded beneath as one table with a choice of which it draws, and how a card's plan reads at the chosen width. Before the test has run it says when it runs.
// The width in use is marked in every table, its stored figures over the early years standing as tiles.
// see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index
public sealed partial class SinglePageApp
{
    public const string BuyRangeLede = "Every plan buying at the next open will carry a range from its last close: a ceiling some typical daily moves above it and a floor some under it, or none. An open above the ceiling waits up to 2 days for the price to come back to it; an open under the floor buys nothing. Each width is walked over the index's past cases from 2005, chosen on 2005 to 2018 and checked from 2019. No plan uses a width before you approve one.";

    public const string BuyRangeProvisional = "Provisional: walked as the AI stock picker buys, under each plan of its menu, over every stock and session the four price families flagged, since the picker has no history of its own. It runs again over every member on every session once that table is rebuilt, and that width replaces this one from the next night.";

    // What the decisions say of the widths in use: the picker's approved on 24 Nov 2026, the rules' accounts' from 1 Dec 2026 on the
    // ruling of 30 Nov, and the price families' table read by no plan.
    // see: Every picker version buys within the approved range from the night of 2026-11-24, the picks of earlier nights bought at the open as they were
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public const string BuyRangeApproved = "You approved half a typical daily move above the close and two under it on all three indices on 24 Nov 2026, provisional until the run over every member, and every AI stock picker version buys within it; the rules' accounts buy within the same range from 1 Dec 2026 on your ruling of 30 Nov.";

    public const string BuyRangeUnread = "No plan reads this table and you have not approved it: each price strategy's plan buys at a level its long test chose. The AI stock picker buys within half a typical daily move above the close and two under it, which you approved on 24 Nov 2026, and the rules' accounts within the same range from 1 Dec 2026 on your ruling of 30 Nov.";

    public const string BuyRangeEveryMember = "Walked as the AI stock picker buys, under each plan of its menu, over every member of the index on every session the every-session table holds from 2005. Its width replaces the provisional one from the next night where it differs, and the change is listed.";

    // The close and typical daily move a card's plan is shown at.
    public const decimal ExampleClose = 100m;

    public const decimal ExampleMove = 2m;

    public string BuyRangeRegion(UniverseChoice chosen, BuyRangeTableView? table)
    {
        // With the test's old results left out the card keeps the width in use.
        // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
        if (table is null || !table.Rows.Any(row => row.Index == chosen.Code))
        {
            var said = Core.Paper.OldResults.ByHandOr("The widths test has not run on this index yet. It runs by hand over the long ledger once the ledger has been rebuilt through the fixed reader.", chosen.Code);

            return Cards.Computed("Buy ranges", $"<p class=\"empty\" data-ranges=\"none\" data-summary>{Escaped(said)}</p>{(Core.Paper.OldResults.WaitsByHand(chosen.Code) ? RangeTiles([], provisional: false) : string.Empty)}", title: "How far from the last close a buy may open", lede: Escaped(BuyRangeLede), region: "loop-ranges");
        }

        var rows = table.Rows.Where(row => row.Index == chosen.Code).ToArray();
        var picked = rows.FirstOrDefault(row => row.Chosen && row.Family == BuyRanges.AllSetups);
        var html = new StringBuilder(picked?.Widths is { } widths
            ? $"<p data-summary data-ranges=\"chosen\">The test of {Escaped(DayOf(table.Day))} on the {Escaped(chosen.Name)} chose {Escaped(widths.Words)}: the most gained a pick over 2005 to 2018. {(table.EveryMember ? "It replaces the provisional width from the next night where it differs." : table.Provisional ? Escaped(BuyRangeApproved) : Escaped(BuyRangeUnread))}</p>"
            : $"<p data-summary data-ranges=\"unchosen\">The test of {Escaped(DayOf(table.Day))} on the {Escaped(chosen.Name)} chose no width: none bought the {PlanPoints.FewestFills} picks over 2005 to 2018 a choice rests on.</p>");

        // see: The picker's buy range width is chosen first over the price families' setups under its menu and then over every member on every session
        if (table.Provisional)
        {
            html.Append($"<p class=\"lm-small\" data-ranges=\"provisional\">{Escaped(BuyRangeProvisional)}</p>");
        }
        else if (table.EveryMember)
        {
            html.Append($"<p class=\"lm-small\" data-ranges=\"every-member\">{Escaped(BuyRangeEveryMember)}</p>");
        }

        html.Append(RangeTiles(rows, table.Provisional));

        foreach (var (years, words) in new[] { (BuyRanges.Early, "Chosen on 2005 to 2018"), (BuyRanges.Late, "Checked from 2019") })
        {
            html.Append(CultureInfo.InvariantCulture, $"<p class=\"lm-h\">{words}</p>");
            html.Append(RangeTable(rows.Where(row => row.Family == BuyRanges.AllSetups && row.Years == years)));
        }

        html.Append(table.Provisional || table.EveryMember ? "<details class=\"lm-fold\" data-ranges=\"setups\"><summary>Each plan of the picker's menu on its own</summary>" : "<details class=\"lm-fold\" data-ranges=\"setups\"><summary>Each setup on its own</summary>");

        html.Append(RangeChoices(rows, table.Provisional || table.EveryMember ? "Plan" : "Strategy"));
        html.Append("</details>");

        if (picked?.Widths is { } shown && BuyRanges.Of(Core.Prices.Statistic.FromPrice(ExampleClose), Core.Prices.Statistic.FromPrice(ExampleMove), shown) is { } range)
        {
            html.Append(CultureInfo.InvariantCulture, $"<p class=\"lm-h\">How a card's plan reads at this width</p><p class=\"lm-small\">With a last close of ${ExampleClose:0.00} and a typical daily move of ${ExampleMove:0.00}:</p><ul class=\"range-plan\" data-ranges=\"plan\">");

            foreach (var line in BuyRanges.PlanLines(range))
            {
                html.Append(CultureInfo.InvariantCulture, $"<li>{Escaped(line)}</li>");
            }

            html.Append("</ul>");
        }

        html.Append($"<p class=\"card-note\" data-ranges=\"terms\">{Escaped(BuyRangeTerms)}</p>");

        // The width it tests is the AI stock picker's and no strategy's, so its own day alone says whether it is old.
        return Cards.Computed("Buy ranges", html.ToString(), title: "How far from the last close a buy may open", lede: Escaped(BuyRangeLede), region: "loop-ranges",
            past: Marks.PastResult.Of(chosen.Code, Core.Paper.TakeProfitVariants.Picker, table.Run));
    }

    // Each plan's or strategy's own widths over the early years as one table with a choice of which it draws, the first one drawn
    // and the rest put in its place by the choice alone.
    static string RangeChoices(IReadOnlyList<RangeWidthRow> rows, string choice)
    {
        var plans = rows.Where(row => row.Family != BuyRanges.AllSetups).Select(row => row.Family).Distinct()
            .Select((family, at) => (Key: "range-" + at.ToString(CultureInfo.InvariantCulture), Family: family, Named: family.StartsWith(BuyRanges.PickerPlan, StringComparison.Ordinal) ? Capital(family[BuyRanges.PickerPlan.Length..]) : IdeaGrammar.FamilyWords(family)))
            .ToArray();
        var html = new StringBuilder($"<div class=\"setup-switch range-choices\" data-range-choices=\"{plans.Length.ToString(CultureInfo.InvariantCulture)}\"><p class=\"lm-p\"><label>{choice} <select class=\"setup-switch-select\">");

        foreach (var (key, _, named) in plans)
        {
            html.Append($"<option value=\"{key}\">{Escaped(named)}</option>");
        }

        html.Append("</select></label>, over 2005 to 2018</p>");

        foreach (var (key, family, _) in plans)
        {
            html.Append($"<div class=\"setup-switch-panel\" data-setup=\"{key}\" data-range-of=\"{Escaped(family)}\"{(key == plans[0].Key ? string.Empty : " hidden")}>{RangeTable(rows.Where(row => row.Family == family && row.Years == BuyRanges.Early))}</div>");
        }

        return html.Append("</div>").ToString();
    }

    // What each column of the tables says.
    public const string BuyRangeTerms = "Gain per pick is per $1 risked against the same plan bought on every stock. Winners missed is what the skipped buys that would have won were worth, per pick. Losses kept out is what the skipped buys that would have lost would have cost. A width is worth it where it keeps out more losses than winners it misses.";

    // The width in use on the index and its stored figures over the early years beside the buy at the open's.
    static string RangeTiles(IReadOnlyList<RangeWidthRow> rows, bool provisional)
    {
        var early = rows.Where(row => row.Family == BuyRanges.AllSetups && row.Years == BuyRanges.Early).ToArray();
        var html = new StringBuilder("<div class=\"cu-tiles\" data-ranges=\"tiles\">");

        void Tile(string key, string figure, string label) =>
            html.Append($"<div class=\"cu-tile\" data-tile=\"{key}\"><b class=\"cu-figure\">{Escaped(figure)}</b><span class=\"cu-label\">{Escaped(label)}</span></div>");

        Tile("width", InUse.Key, "the width in use: typical daily moves above the close, and under it");

        if (early.FirstOrDefault(row => row.Widths == InUse) is { } used)
        {
            Tile("gain", Risks(used.Tally.EdgePerPick), "gain per pick at that width, 2005 to 2018");
            Tile("bought", used.Tally.Bought.ToString("N0", CultureInfo.InvariantCulture), string.Create(CultureInfo.InvariantCulture, $"bought, of {used.Tally.Offered:N0} offered"));
        }

        if (early.FirstOrDefault(row => row.Widths is null) is { } open)
        {
            Tile("open", Risks(open.Tally.EdgePerPick), "gain per pick bought at the open with no range");
        }

        if (provisional)
        {
            Tile("provisional", "Provisional", "until the run over every member; that width then replaces it");
        }

        return html.Append("</div>").ToString();
    }

    // The width every AI stock picker version and every live holding account buys within.
    static RangeWidths InUse => Core.Judge.JudgeAccounts.Widths;

    static string RangeTable(IEnumerable<RangeWidthRow> rows)
    {
        var html = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"lm-table range-table\"><thead><tr><th>Width</th><th class=\"r\">Bought</th><th class=\"r\">Opened above</th><th class=\"r\">Opened below</th><th class=\"r\">Gain per pick</th><th class=\"r\">Winners missed</th><th class=\"r\">Losses kept out</th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            var name = row.Widths is { } widths ? widths.Key : "At the open, no range";
            var tally = row.Tally;

            html.Append(CultureInfo.InvariantCulture, $"<tr data-width=\"{Escaped(row.Width)}\"{(row.Chosen ? " data-chosen" : string.Empty)}{(row.Widths == InUse ? " data-in-use" : string.Empty)}><td data-h=\"Width\">{Escaped(name)}{(row.Chosen ? " <b>chosen</b>" : string.Empty)}{(row.Widths == InUse ? " <b>in use</b>" : string.Empty)}</td>");
            html.Append(CultureInfo.InvariantCulture, $"<td data-h=\"Bought\" class=\"r num\">{tally.Bought:N0} of {tally.Offered:N0}</td><td data-h=\"Opened above\" class=\"r num\">{tally.Above:N0}</td><td data-h=\"Opened below\" class=\"r num\">{tally.Below:N0}</td>");
            html.Append(CultureInfo.InvariantCulture, $"<td data-h=\"Gain per pick\" class=\"r num\">{Risks(tally.EdgePerPick)}</td><td data-h=\"Winners missed\" class=\"r num\">{Risks(tally.MissedPerPick)}</td><td data-h=\"Losses kept out\" class=\"r num\">{Risks(tally.SavedPerPick)}</td></tr>");
        }

        return html.Append("</tbody></table></div>").ToString();
    }

    static string Risks(double? value) =>
        value is { } held ? Marks.Figures.PerRisked(held) : "none";
}
