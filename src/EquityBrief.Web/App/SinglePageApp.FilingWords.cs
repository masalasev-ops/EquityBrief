using System.Text;

namespace EquityBrief.Web.App;

// One year of the quarterly and annual reports holding a figure of how much their words moved: the 10-Qs and the 10-Ks filed in
// it, the companies that filed them and their middle change, each from nought where nothing moved to one.
public sealed record FilingWordsRow(int Year, int Quarterly, int Annual, int Companies, double Middle, string First, string Last);

// The History page's coverage of the reports' words, by the year each was filed.
// see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
public sealed partial class SinglePageApp
{
    public const string FilingWordsLede =
        "How much each company's quarterly and annual reports changed in their words since the same quarter's report a year before, read from the SEC, free. A report worded exactly as last year's reads 0%, and one sharing no word with it 100%. It is a reading on test: no rule reads it.";

    static string FilingWordsCard(IReadOnlyList<FilingWordsRow> rows)
    {
        if (rows.Count == 0)
        {
            return Cards.Computed("The reports' words", "<p class=\"empty\">Not read yet. <code>filing-text --capture --into &lt;folder&gt;</code> asks the SEC for each report once, and <code>filing-text --write &lt;folder&gt;</code> stores each one's figure.</p>", title: "How much the reports' words changed", lede: FilingWordsLede, region: "filing-words");
        }

        var body = new StringBuilder("<div class=\"tbl-wrap\"><table class=\"history-table\" data-table=\"filing-words\"><thead><tr><th>Year filed</th><th class=\"r\">Quarterly</th><th class=\"r\">Annual</th><th class=\"r\">Companies</th><th class=\"r\">Middle change</th></tr></thead><tbody>");

        foreach (var row in rows)
        {
            body.Append(Invariant($"<tr data-year=\"{row.Year}\"><td>{row.Year}</td><td class=\"n\">{row.Quarterly:N0}</td><td class=\"n\">{row.Annual:N0}</td><td class=\"n\">{row.Companies:N0}</td><td class=\"n\">{row.Middle * 100:0.0}%</td></tr>"));
        }

        body.Append(Invariant($"<tr class=\"total\"><td>Every year</td><td class=\"n\">{rows.Sum(row => row.Quarterly):N0}</td><td class=\"n\">{rows.Sum(row => row.Annual):N0}</td><td class=\"n\" colspan=\"2\"><span class=\"on\">{rows.Min(row => row.First)} to {rows.Max(row => row.Last)}</span></td></tr></tbody></table></div>"));

        return Cards.Computed("The reports' words", body.ToString(), title: "How much the reports' words changed", lede: FilingWordsLede, region: "filing-words");
    }
}
