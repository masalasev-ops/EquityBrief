using System.Text;

namespace EquityBrief.Web.Marks;

// One line of a stock's brief read: what it states, its words, the stored figure it reads where it reads one, and a link
// after its words where it points somewhere, with the words that end the line after the link.
// A line carrying a concept the page draws one value of names it and its value as drawn, which the check reading the page
// back compares with every other place the concept is drawn.
public sealed record BriefLine(string Key, string Words, string? Figure = null, string? Href = null, string? LinkWords = null, string? After = null, string? Concept = null, string? ConceptValue = null)
{
    // The key of the order whose shares and money the line states, which holds the line to that order's own record; none for any other.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    public string? OrderKey { get; init; }
}

// One of the brief read's three panels: what the chart says, what the business says, and the way in.
public sealed record BriefPanel(string Key, string Heading, IReadOnlyList<BriefLine> Lines);

// A setup's standing tonight on the stock's index as its chip names it: the setup, its state and its words.
public sealed record BriefChip(string Family, string Label, string State, string Words);

// The brief read the chart page opens on: its summary line, its three panels, a chip a setup, and the line of what to
// watch for where one applies, every word written by code from stored figures.
public sealed record BriefView(string Summary, IReadOnlyList<BriefPanel> Panels, IReadOnlyList<BriefChip> Chips, string? WatchFor)
{
    // Whether the panel of a way in holds the page's own provisional plan, worked from the night's levels, and no rule's.
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    public bool OwnPlan { get; init; }

    // The rule and the night whose plan or trade the panel reads, none where it holds the page's own.
    public (string Family, DateOnly Listed)? Reads { get; init; }
}

public sealed partial class MarkRenderer
{
    public const string BriefFooter = "Written by code from tonight's stored figures. No model judged it, and nothing here picks it.";

    // The brief read: its summary line, its three panels side by side and stacked at a phone's width, a chip a setup, the
    // line of what to watch for where one applies, and the footer with the stock's full page beside it.
    // see: The chart page opens on a brief read written by code from stored figures, and no rule reads it
    public string BriefRead(string ticker, BriefView view)
    {
        var html = new StringBuilder();

        html.Append(Formatted($"<div class=\"brief-read\" data-ticker=\"{Escaped(ticker)}\">"));
        html.Append(Formatted($"<p class=\"brief-summary\" data-summary>{Escaped(view.Summary)}</p><div class=\"brief-panels\">"));

        foreach (var panel in view.Panels)
        {
            html.Append(Formatted($"<section class=\"brief-panel\" data-panel=\"{Escaped(panel.Key)}\"><h3>{Escaped(panel.Heading)}</h3><ul>"));

            foreach (var line in panel.Lines)
            {
                var figure = (line.Figure is { } held ? Formatted($" data-figure=\"{Escaped(held)}\"") : string.Empty)
                    + (line.Concept is { } concept && line.ConceptValue is { } conceptValue ? Formatted($" data-concept=\"{Escaped(concept)}\" data-concept-value=\"{Escaped(conceptValue)}\"") : string.Empty)
                    + (line.OrderKey is { } order ? Formatted($" data-key=\"{Escaped(order)}\"{App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact)}") : string.Empty);
                var link = line.Href is { } href ? Formatted($" <a href=\"{Escaped(href)}\">{Escaped(line.LinkWords ?? href)}</a>{Escaped(line.After ?? string.Empty)}") : string.Empty;

                html.Append(Formatted($"<li data-line=\"{Escaped(line.Key)}\"{figure}>{Escaped(line.Words)}{link}</li>"));
            }

            html.Append("</ul></section>");
        }

        html.Append("</div><p class=\"brief-chips\">");

        // From 22.17 the read-only copy draws no setup's standing, which names the step a stock missed and its reading.
        // see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
        foreach (var chip in Copying ? Array.Empty<BriefChip>() : view.Chips)
        {
            html.Append(Formatted($"<span class=\"fam-tag brief-chip\" data-family=\"{Escaped(chip.Family)}\" data-state=\"{Escaped(chip.State)}\"><span class=\"fam-swatch\" data-family=\"{Escaped(chip.Family)}\"></span>{Escaped(chip.Label)}: {Escaped(chip.Words)}</span>"));
        }

        html.Append("</p>");
        html.Append(view.WatchFor is { } watch ? Formatted($"<p class=\"brief-watch\">{Escaped(watch)}</p>") : string.Empty);
        html.Append(Formatted($"<p class=\"brief-foot\"><span>{BriefFooter}</span> <a href=\"{ChartRoute}{Uri.EscapeDataString(ticker)}?{App.SinglePageApp.TabKey}={App.SinglePageApp.BusinessTab}\">Its report, under The business</a></p></div>"));

        return html.ToString();
    }
}
