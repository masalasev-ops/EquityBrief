using System.Globalization;
using System.Text;
using EquityBrief.Core.History;

namespace EquityBrief.Web.App;

// One session the operator is asked to mark: an unexplained jump or an end no filing settles, its stock and session, the era
// and the data check's words where it is a jump, its evidence, the mark proposed with its words, and the mark already given,
// none where it has none.
public sealed record MarkingRow(string Kind, string Ticker, DateOnly Session, string? Era, string? Says, MarkEvidence Evidence, string Proposed, string ProposedSays, string? Marked)
{
    public const string Jump = "jump";

    public const string End = "end";

    public string Key => Ticker + "|" + Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

// One long ledger setup counted as no result, its edge past 20 risks either way.
public sealed record OutlyingRow(string Index, string Family, string Ticker, DateOnly Session, double Edge);

// From the 24.19 correction one history-ends mark the evidence leaves to the operator: a code that trades on past it inside a
// span, or with spans of one index on both sides, whose filer and prices do not agree or whose filer is not on file; the
// indices its spans are on, what each test says, its evidence, and the ruling given, none where it has none.
public sealed record MarkToRule(string Ticker, DateOnly Session, IReadOnlyList<string> Indices, string Filer, string Price, MarkEvidence Evidence, string? Ruled)
{
    public string Key => Ticker + "|" + Session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

// What the marking page draws.
public sealed record MarkingView(IReadOnlyList<MarkingRow> Jumps, IReadOnlyList<MarkingRow> Ends, IReadOnlyList<OutlyingRow> Outlying)
{
    public IReadOnlyList<MarkToRule> ToRule { get; init; } = [];
}

// From the 23.4 correction the marking page: every unexplained jump and every end no filing settles with its evidence and a
// proposed mark, which the operator confirms in one press, changes one at a time, or leaves, and the long ledger's setups
// counted as no result beside them. Nothing is marked without the operator's confirm.
// see: The marking page proposes a mark for each unexplained jump and unsettled end from its evidence, and writes none without the operator's confirm
public sealed partial class SinglePageApp
{
    public const string MarkingRoute = "#/marking";

    public const string MarkingPostRoute = "/marks/confirm";

    public const string Unmarked = "leave unmarked";

    public const string MarkingLede =
        "Each move the data check could not explain and each stock whose prices end with no filing saying why, with the days around it, its volume and any filing beside it. Each has a proposed mark: confirm them all at once, change any one, or leave it. Nothing is marked until you confirm.";

    public string MarkingRegion(MarkingView view)
    {
        var region = new StringBuilder();

        // From the second 23.10 correction of 2026-11-13 a session that is both an unexplained jump and an end no filing settles
        // holds one mark, as the marks' key is the stock and the session: it is counted once and chosen once, on its jump's row,
        // which offers both proposals, its end's row saying so, where before each row drew a select of the one name.
        var open = view.Jumps.Concat(view.Ends).Where(row => row.Marked is null).Select(row => row.Key).Distinct().Count();

        region.Append("<section class=\"marking\">");
        region.Append(Cards.Masthead("Marking", "<span class=\"m-screen\">Marking</span>", Invariant($"{open:N0} to mark")));

        var body = new StringBuilder(Marks.MarkRenderer.CardSummary(Invariant($"{view.Jumps.Count:N0} unexplained jumps and {view.Ends.Count:N0} unsettled ends, {open:N0} not yet marked; {view.Outlying.Count:N0} long setups past 20 risks are counted as no result.")));

        body.Append(Invariant($"<form class=\"marking-press\" action=\"{MarkingPostRoute}\" method=\"post\">"));
        body.Append("<p class=\"marking-said\" role=\"status\"></p>");
        body.Append("<p><button type=\"submit\" name=\"all\" value=\"1\">Confirm every mark as chosen below</button></p>");

        var endsByKey = view.Ends.GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.First());
        var jumpsByKey = view.Jumps.GroupBy(row => row.Key).ToDictionary(group => group.Key, group => group.First());

        Table(body, "Unexplained jumps", "jumps", view.Jumps, endsByKey, holdsTheChoice: true);
        Table(body, "Ends no filing settles", "ends", view.Ends, jumpsByKey, holdsTheChoice: false);
        ToRule(body, view.ToRule);
        body.Append("<p><button type=\"submit\" name=\"all\" value=\"1\">Confirm every mark as chosen above</button></p>");
        body.Append("</form>");

        body.Append(Invariant($"<p class=\"card-note\">Long setups whose edge lies past 20 risks either way, counted as no result: {view.Outlying.Count:N0}.</p>"));

        if (view.Outlying.Count > 0)
        {
            body.Append("<div class=\"tbl-wrap\"><table class=\"loop-table\" data-table=\"outlying\"><thead><tr><th>Index</th><th>Setup</th><th>Stock</th><th>Day</th><th class=\"r\">Edge</th></tr></thead>");

            // The long setups stand by their index and strategy, each group with how many it holds.
            // see: A repeated explanation is said once and a grouped row opens to every row it holds
            body.Append(Marks.RepeatedRows.Grouped(
                view.Outlying.Select(row => (row.Index + ", " + row.Family, FormattableString.Invariant($"<tr><td>{Escaped(row.Index)}</td><td>{Escaped(row.Family)}</td><td>{Escaped(row.Ticker)}</td><td class=\"n\">{row.Session:yyyy-MM-dd}</td><td class=\"n\">{row.Edge:+0.0;-0.0;0.0}</td></tr>"))),
                5,
                (both, count) => Escaped(both) + Invariant($" <span class=\"group-count\">{count:N0} past {(count == 1 ? "case" : "cases")}</span>")));
            body.Append("</table></div>");
        }

        region.Append(Cards.Computed("Marking", body.ToString(), title: "Marks owed", lede: MarkingLede, region: "marking"));
        region.Append("</section>");

        return region.ToString();
    }

    // One table of sessions to mark. A session listed in both tables, its partner the other table's row, draws its one select
    // where it holds the choice, offering both proposals, and a line naming the other row where it does not.
    static void Table(StringBuilder body, string title, string list, IReadOnlyList<MarkingRow> rows, IReadOnlyDictionary<string, MarkingRow> partners, bool holdsTheChoice)
    {
        body.Append(Invariant($"<h3>{Escaped(title)}: {rows.Count:N0}</h3>"));
        var columns = Invariant($"<table class=\"loop-table\" data-table=\"{list}\"><thead><tr><th>#</th><th>Stock</th><th>Day</th><th>The days around it</th><th>Filings beside it</th><th>Mark</th></tr></thead>");
        var number = 0;
        var grouped = new List<(string Key, string Row, string Holds)>();
        var all = body;

        foreach (var row in rows)
        {
            number++;
            body = new StringBuilder();

            var around = string.Join(" ", row.Evidence.Around.Select(one => DayAround(one.Close, one.Volume, one.Session == row.Session)));
            var median = row.Evidence.MedianVolume is { } held ? "median " + Volume((long)Math.Round(held)) : "no median";
            var filings = row.Evidence.Filings.Count == 0
                ? "none"
                : string.Join("; ", row.Evidence.Filings.Select(filing => Invariant($"{Escaped(filing.Form)}{(filing.Items is { } items ? " " + Escaped(items) : string.Empty)} {filing.Filed:yyyy-MM-dd}")));

            body.Append(FormattableString.Invariant($"<tr data-mark=\"{Escaped(row.Key)}\"><td class=\"n\">{number}</td><td>{Escaped(row.Ticker)}</td><td class=\"n\">{row.Session:yyyy-MM-dd}</td><td class=\"muted\">{around}<br>{median}{(row.Says is { } says ? "<br>" + Escaped(DataCheck.Said(says)) : string.Empty)}</td><td>{filings}</td><td>"));

            var partner = partners.GetValueOrDefault(row.Key);

            if (row.Marked is { } marked)
            {
                body.Append(Invariant($"marked: {Escaped(marked)}"));
            }
            else if (partner is not null && !holdsTheChoice)
            {
                body.Append(Invariant($"<span data-one-mark=\"{Escaped(row.Key)}\">One mark covers this session and its jump in the table above: choose it there.</span>"));
                body.Append(Invariant($"<br><span class=\"muted\">{Escaped(row.ProposedSays)}</span>"));
            }
            else
            {
                body.Append(FormattableString.Invariant($"<select name=\"m|{Escaped(row.Key)}\" aria-label=\"Mark for {Escaped(row.Ticker)} {row.Session:yyyy-MM-dd}\">"));

                var other = partner?.Proposed is { } proposed && proposed != row.Proposed ? proposed : null;

                foreach (var kind in new[] { row.Proposed }.Concat(other is null ? [] : [other]).Concat(MarkProposals.Kinds.Where(kind => kind != row.Proposed && kind != other)).Append(Unmarked))
                {
                    var label = kind == row.Proposed ? kind + (other is null ? " (proposed)" : " (proposed for its jump)")
                        : kind == other ? kind + " (proposed for its end)"
                        : kind;

                    body.Append(Invariant($"<option value=\"{Escaped(kind == Unmarked ? string.Empty : kind)}\"{(kind == row.Proposed ? " selected" : string.Empty)}>{Escaped(label)}</option>"));
                }

                body.Append("</select>");
                body.Append(Invariant($"<br><span class=\"muted\">{Escaped(row.ProposedSays)}</span>"));

                if (partner is not null)
                {
                    body.Append(Invariant($"<br><span class=\"muted\" data-one-mark=\"{Escaped(row.Key)}\">One mark covers this jump and its end in the table below, which proposes: {Escaped(partner.ProposedSays)}</span>"));
                }

                body.Append(Invariant($"<br><button type=\"submit\" name=\"only\" value=\"{Escaped(row.Key)}\">Confirm this one</button>"));
            }

            body.Append("</td></tr>");
            grouped.Add((row.Marked is { } done ? "Marked: " + done : "Proposed: " + row.Proposed, body.ToString(), row.Marked is not null || (partner is not null && !holdsTheChoice)
                ? string.Empty
                : $"<input type=\"hidden\" disabled name=\"m|{Escaped(row.Key)}\" value=\"{Escaped(row.Proposed == Unmarked ? string.Empty : row.Proposed)}\">"));
        }

        // The sessions stand by their mark, or by the mark proposed for them, each group with how many it holds and every
        // session inside it under its number.
        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        all.Append(Pages(list, columns, grouped));
    }

    // The most sessions of a table the page draws at a time.
    public const int MarksAPage = 25;

    // A table's sessions a page at a time, the first drawn and each other sent when it is turned to, under its groups, each with how
    // many it holds in all. The mark proposed for a session on a page not turned to is held beside it, so one press confirms every
    // session of the table as chosen, or as proposed where it was not looked at.
    // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
    static string Pages(string list, string columns, IReadOnlyList<(string Key, string Row, string Holds)> rows)
    {
        var counts = rows.GroupBy(row => row.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var pages = rows.GroupBy(row => row.Key, StringComparer.Ordinal).SelectMany(group => group).Chunk(MarksAPage).ToArray();
        var html = new StringBuilder();

        for (var at = 0; at < pages.Length; at++)
        {
            var name = Invariant($"{list}-{at + 1}");

            html.Append(Invariant($"<div class=\"tbl-wrap\" data-mk-page=\"{list}\"{(at == 0 ? string.Empty : " hidden" + Marks.OpenedParts.On(name))}>")).Append(columns);
            html.Append(Marks.RepeatedRows.Grouped(pages[at].Select(row => (row.Key, row.Row)), 6, (mark, count) => Escaped(mark) + Invariant($" <span class=\"group-count\">{counts[mark]:N0} sessions{(count < counts[mark] ? Invariant($", {count:N0} on this page") : string.Empty)}</span>")));
            html.Append("</table></div>");
            html.Append(at == 0 ? string.Empty : $"<span hidden data-mk-held=\"{name}\">{string.Concat(pages[at].Select(row => row.Holds))}</span>");
        }

        return pages.Length < 2
            ? html.ToString()
            : Invariant($"<nav class=\"mk-pager\" data-mk-pager=\"{list}\" data-mk-rows=\"{rows.Count}\" aria-label=\"Pages of sessions\"><button type=\"button\" data-mk-step=\"-1\" disabled>\u2039 Previous</button><span data-mk-at>1 to {MarksAPage} of {rows.Count:N0}</span><button type=\"button\" data-mk-step=\"1\">Next \u203a</button></nav>") + html;
    }

    // Turning a table's page, the choices made on every page turned to kept, and the page stood on kept through a press.
    static string MarkingPagesScript => $$"""
        const marksAt = { };
        function markPage(list, at) {
          const pager = screen.querySelector('[data-mk-pager="' + list + '"]');
          const pages = [...screen.querySelectorAll('[data-mk-page="' + list + '"]')];
          if (!pager || pages.length === 0) { return; }
          const on = Math.max(0, Math.min(at, pages.length - 1));
          const rows = Number(pager.getAttribute('data-mk-rows'));
          marksAt[list] = on;
          pages.forEach((page, place) => { page.hidden = place !== on; });
          pager.querySelector('[data-mk-at]').textContent = ((on * {{MarksAPage}}) + 1) + ' to ' + Math.min(rows, (on + 1) * {{MarksAPage}}) + ' of ' + rows;
          pager.querySelector('[data-mk-step="-1"]').disabled = on === 0;
          pager.querySelector('[data-mk-step="1"]').disabled = on === pages.length - 1;
        }
        function markPages() { for (const pager of screen.querySelectorAll('[data-mk-pager]')) { const list = pager.getAttribute('data-mk-pager'); if (marksAt[list]) { markPage(list, marksAt[list]); } } }
        document.addEventListener('click', (event) => {
          const step = event.target.closest ? event.target.closest('[data-mk-step]') : null;
          if (!step) { return; }
          const list = step.closest('[data-mk-pager]').getAttribute('data-mk-pager');
          markPage(list, (marksAt[list] || 0) + Number(step.getAttribute('data-mk-step')));
        });
        // The sessions of a page not turned to are confirmed as proposed, and those of one turned to as chosen there.
        function holdMarks(form) {
          for (const held of form.querySelectorAll('[data-mk-held]')) {
            const page = form.querySelector('[data-sent="' + held.getAttribute('data-mk-held') + '"]');
            for (const mark of held.querySelectorAll('input')) { mark.disabled = !page.hasAttribute('data-sent-from'); }
          }
        }
        """;

    // From the 24.19 correction the history-ends marks the evidence leaves to the operator: a code still trading after its mark,
    // what its filer's reports and its prices say, the days around it and the filings beside it, and a choice of reading through
    // it as misdated or keeping it as a code another company took; none chosen until the operator chooses.
    // see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
    static void ToRule(StringBuilder body, IReadOnlyList<MarkToRule> rows)
    {
        body.Append(Invariant($"<h3>History ends the evidence leaves to you: {rows.Count:N0}</h3>"));
        body.Append("<p class=\"card-note\">Each stock still trades after the day its history was marked to end. Read through: one company carries on, and its history reads past the mark. Kept: another company took the code, and the later spans read only the prices after it.</p>");

        if (rows.Count == 0)
        {
            return;
        }

        body.Append("<div class=\"tbl-wrap\"><table class=\"loop-table\" data-table=\"to-rule\"><thead><tr><th>#</th><th>Stock</th><th>Day</th><th>Its filer and its price</th><th>The days around it</th><th>Filings beside it</th><th>Ruling</th></tr></thead><tbody>");

        var number = 0;

        foreach (var row in rows)
        {
            number++;

            var around = string.Join(" ", row.Evidence.Around.Select(one => DayAround(one.Close, one.Volume, one.Session == row.Session)));
            var filings = row.Evidence.Filings.Count == 0
                ? "none"
                : string.Join("; ", row.Evidence.Filings.Select(filing => Invariant($"{Escaped(filing.Form)}{(filing.Items is { } items ? " " + Escaped(items) : string.Empty)} {filing.Filed:yyyy-MM-dd}")));

            body.Append(FormattableString.Invariant($"<tr data-rule=\"{Escaped(row.Key)}\"><td class=\"n\">{number}</td><td>{Escaped(row.Ticker)}<br><span class=\"muted\">{Escaped(string.Join(", ", row.Indices.Select(index => LongIndices.FirstOrDefault(one => one.Index == index).Name ?? index)))}</span></td><td class=\"n\">{row.Session:yyyy-MM-dd}</td>"));
            body.Append(Invariant($"<td>Its filer {Escaped(row.Filer)}; its price {Escaped(row.Price)}</td><td class=\"muted\">{around}</td><td>{filings}</td><td>"));

            if (row.Ruled is { } ruled)
            {
                body.Append(Invariant($"ruled: {Escaped(ruled)}"));
            }
            else
            {
                body.Append(FormattableString.Invariant($"<select name=\"r|{Escaped(row.Key)}\" aria-label=\"Ruling for {Escaped(row.Ticker)} {row.Session:yyyy-MM-dd}\">"));
                body.Append("<option value=\"\" selected>not ruled yet</option>");
                body.Append(Invariant($"<option value=\"{LongMarks.ReadThrough}\">{LongMarks.ReadThrough}</option><option value=\"{LongMarks.Kept}\">{LongMarks.Kept}</option></select>"));
                body.Append(Invariant($"<br><button type=\"submit\" name=\"only\" value=\"{Escaped(row.Key)}\">Confirm this one</button>"));
            }

            body.Append("</td></tr>");
        }

        body.Append("</tbody></table></div>");
    }

    // A day's close and its volume beneath a jump or an end, the day itself in bold.
    static string DayAround(double close, long volume, bool itself)
    {
        var said = Invariant($"${DataCheck.Money(EquityBrief.Core.Prices.Statistic.ToPrice(close))} ({Volume(volume)})");

        return itself ? $"<b>{said}</b>" : said;
    }

    static string Volume(long shares) =>
        shares >= 1_000_000 ? Invariant($"{shares / 1_000_000.0:0.0}M") : shares >= 1_000 ? Invariant($"{shares / 1_000.0:0}K") : Invariant($"{shares}");
}
