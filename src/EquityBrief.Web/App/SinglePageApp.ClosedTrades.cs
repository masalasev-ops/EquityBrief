using System.Text;
using EquityBrief.Web.Marks;

namespace EquityBrief.Web.App;

// Paper trading's Closed trades: the page's three lists, each in a card of its own, and the script its tabs and its arrows turn a
// list by, over the rows the page was sent with, the same in the app and in the read-only copy.
// see: Closed trades is a page of its own whose tabs and pages turn with no server and whose sums are the statement's own rows
public sealed partial class SinglePageApp
{
    public const string PaperClosedRoute = "#/paper/closed";

    public const string PaperClosedEntry = "Closed trades";

    public const string ClosedPartName = "closed";

    static string ClosedPart(MarkRenderer marks, DateOnly? night, PaperPageView page, PaperLink link, bool walked)
    {
        var region = new StringBuilder();

        region.Append(Cards.Computed(
            "Paper trading",
            MarkRenderer.CardSummary("Every trade the rules' accounts have bought and sold, newest sale first. Pick a strategy to see its trades alone.") + MarkRenderer.StatementClosed(page, link, marks.Copying),
            title: "Closed trades, every rule",
            stamp: Cards.Night(night),
            region: "closed-every"));

        if (walked)
        {
            region.Append(Cards.Computed(
                "Paper trading",
                MarkRenderer.CardSummary(MarkRenderer.PaperCombinedSaid(page.Combined, walked)) + marks.PaperCombined(page, link),
                title: "Every running revision's trades together",
                stamp: Cards.Night(night),
                region: "closed-together"));

            region.Append(Cards.Computed(
                "Paper trading",
                MarkRenderer.CardSummary("Each rule's own trades as its account bought them, and beneath them its trades still open and the stocks it did not buy.") + marks.PaperBought(page, link),
                title: "Every rule's own trades",
                stamp: Cards.Night(night),
                region: "closed-own"));
        }

        return region.ToString();
    }

    public const string ClosedTradesScript = """
        // A list of closed trades: a tab shows one strategy's rows or every strategy's, its arrows turn ten at a time, and the line
        // adding the tab up stands with it, over the rows the page was drawn with and no page asked for again.
        function closedTrades(event) {
          const control = event.target.closest ? event.target.closest('[data-ct-tab], [data-ct-step]') : null;
          const list = control ? control.closest('[data-ct-list]') : null;
          if (!list) { return; }
          const tabs = [...list.querySelectorAll('[data-ct-tab]')];
          const tab = control.hasAttribute('data-ct-tab') ? control : tabs.filter((one) => one.getAttribute('aria-pressed') === 'true')[0];
          const named = tab.getAttribute('data-ct-tab');
          const size = Number(list.getAttribute('data-ct-size'));
          const rows = [...list.querySelectorAll('tr[data-ct-of]')];
          const held = rows.filter((row) => named === '' || row.getAttribute('data-ct-of') === named);
          const step = control === tab ? 0 : Number(control.getAttribute('data-ct-step')) * size;
          const first = control === tab ? 0 : Math.max(0, Math.min(Number(list.getAttribute('data-ct-first')) + step, Math.max(0, held.length - 1)));
          const last = Math.min(held.length, first + size);
          list.setAttribute('data-ct-first', String(first));
          for (const one of tabs) { one.setAttribute('aria-pressed', one === tab ? 'true' : 'false'); }
          for (const line of list.querySelectorAll('[data-ct-sum]')) { line.hidden = line.getAttribute('data-ct-sum') !== named; }
          const total = list.querySelector('[data-ct-total]');
          if (total) { total.hidden = named !== ''; }
          for (const row of rows) { row.hidden = true; }
          for (const row of held.slice(first, last)) { row.hidden = false; }
          list.querySelector('[data-ct-pager]').hidden = held.length === 0;
          list.querySelector('[data-ct-table]').hidden = held.length === 0;
          list.querySelector('[data-ct-place]').textContent = (held.length === 0 ? 0 : first + 1).toLocaleString('en-US') + ' to ' + last.toLocaleString('en-US') + ' of ' + held.length.toLocaleString('en-US');
          list.querySelector('[data-ct-step="-1"]').disabled = first === 0;
          list.querySelector('[data-ct-step="1"]').disabled = last >= held.length;
        }
        screen.addEventListener('click', closedTrades);
    """;
}
