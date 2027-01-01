using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// A finished trade's replay: a page of its own for each trade a rule's account or one of the AI stock picker's has bought and sold,
// opened from its row, its card and the night it sold on, and the script its slider, its arrows and its play step the days by. The
// operator's own trades are kept with a price and no account, so none of them has one.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public sealed partial class SinglePageApp
{
    public const string ReplayRoute = "#/paper/replay/";

    public const string ReplayScreen = "/screens/paper/replay";

    public const string ReplayWords = "Day by day";

    // The address a trade is replayed at on its own index; none for one not sold, for the operator's own and for the shared account's,
    // which the strategies' own trades are replayed from. It names the revision that bought the trade where one did, so two revisions'
    // trades of one stock picked on one night open two replays.
    public static string? ReplayHref(OrderStatus? state) =>
        state is { Kind: OrderStatus.Sold, BoughtOn: not null, On: not null } && state.Who != MarkRenderer.YourOwnTrade && !SharedPaper.Holds(state.Who)
            ? ReplayRoute + Uri.EscapeDataString(StateKey(state.Who, state.Ticker, state.Listed)) + "?" + Universes.Query + "=" + (Universes.ByCode(state.Index) ?? Universes.Large).Word
                + (state.Revision is { Length: > 0 } revision ? "&" + RevisionKey + "=" + Uri.EscapeDataString(revision) : string.Empty)
            : null;

    // The link a trade's row or card opens its replay by, which the read-only copy, holding no replay, does not show.
    public static string ReplayAt(string href) => $"<a class=\"rpl-link\" data-replay-link href=\"{Escaped(href)}\">{ReplayWords}</a>";

    static string ReplayLink(OrderStatus? state) => ReplayHref(state) is { } href ? " " + ReplayAt(href) : string.Empty;

    // The page: the trade replayed, or a line saying no finished trade stands at the address.
    public string ReplayRegion(MarkRenderer marks, ReplayView? view, UniverseChoice chosen, string selector = "")
    {
        if (view is null)
        {
            return "<section class=\"replay\">"
                + Cards.Masthead("Replay: " + chosen.Titled, "<span class=\"m-screen\">Replay</span>", string.Empty)
                + selector
                + Invariant($"<p class=\"degraded\" data-no-replay>No finished trade stands at this address, or the store no longer holds its prices. <a href=\"{Escaped(MarkRenderer.ClosedAt(chosen.Word))}\">{PaperClosedEntry}</a> lists every one of the {Escaped(chosen.Name)}.</p></section>");
        }

        var state = view.Replay.State;
        var picker = state.Family is null;
        var title = "Replay: " + state.Ticker;
        var (row, back) = TradeRow(state);

        return Invariant($"<section class=\"replay\" data-replay=\"{Escaped(StateKey(state.Who, state.Ticker, state.Listed))}\" data-replay-view=\"{(picker ? "picker-trades" : "paper-closed")}\">")
            + Cards.Masthead(
                title,
                $"<span class=\"m-screen\">{Escaped(title)}{(view.Company is { Length: > 0 } company ? ", " + CompanyName.Drawn(company) : string.Empty)}</span>",
                $"<span class=\"asof-words\"{ReaderText.AsWordedMark}>{(state.Family is { } family ? MarkRenderer.FamilyMark(family) : Escaped(view.Account))} · {Escaped(chosen.Name)}{(picker ? string.Empty : " · the strategy's account" + (state.Revision is { } revision ? ", " + Escaped(revision.ToLowerInvariant()) : string.Empty))}</span>")
            + selector
            + Invariant($"<p class=\"rpl-crumb\"><a href=\"{Escaped(back)}\">{Escaped(row)}</a> · <a href=\"{NameRoute}{Uri.EscapeDataString(state.Ticker)}\">{Escaped(state.Ticker)}'s page</a></p>")
            + marks.ReplayCards(view)
            + "</section>";
    }

    public const string ReplayScript = """
        // A finished trade's days: the slider, the arrows and play step one trading day at a time, and the chart's line, the day's box
        // and the table's row move together, each read off the table's own row.
        let replaying = null;
        function replayTo(page, to) {
          const rows = [...page.querySelectorAll('tr[data-rpl-day]')];
          const slide = page.querySelector('[data-rpl-slide]');
          const at = Math.max(0, Math.min(rows.length - 1, to));
          const row = rows[at];
          slide.value = String(at);
          for (const one of rows) { one.classList.toggle('cur', one === row); }
          const cursor = page.querySelector('[data-rpl-cursor]');
          cursor.setAttribute('x1', row.getAttribute('data-x'));
          cursor.setAttribute('x2', row.getAttribute('data-x'));
          const chart = page.querySelector('.rpl-chart');
          const drawing = chart.querySelector('svg');
          chart.scrollLeft = Number(row.getAttribute('data-x')) * drawing.clientWidth / drawing.viewBox.baseVal.width - chart.clientWidth / 2;
          replayLabels(chart);
          page.querySelector('[data-rpl-place]').textContent = row.getAttribute('data-rpl-day');
          const said = (name) => row.querySelector('[data-rpl-cell="' + name + '"]').textContent;
          const box = page.querySelector('[data-rpl-box]');
          const put = (name, words) => {
            const cell = box.querySelector('[data-rpl-said="' + name + '"]');
            cell.textContent = words;
            return cell;
          };
          put('head', row.getAttribute('data-rpl-day') + ' · ' + said('on'));
          put('open', said('open'));
          put('range', said('low') + ' · ' + said('high'));
          put('close', said('close'));
          const held = row.hasAttribute('data-rpl-then');
          for (const one of box.querySelectorAll('[data-rpl-held]')) { one.hidden = !held; }
          put('stop', said('stop'));
          put('take-profit', said('take-profit'));
          put('then', row.getAttribute('data-rpl-then') || '').className = row.getAttribute('data-rpl-hue') || '';
          put('events', said('events')).hidden = said('events') === '';
          return at < rows.length - 1;
        }
        // The stop's and the take-profit's names stand at the left of what the chart has in view, however far it is scrolled.
        function replayLabels(chart) {
          chart.style.setProperty('--rpl-scroll', chart.scrollLeft + 'px');
        }
        screen.addEventListener('scroll', (event) => {
          if (event.target.classList && event.target.classList.contains('rpl-chart')) { replayLabels(event.target); }
        }, true);
        // A narrow screen's chart scrolls, so it opens on the day it is stepped to.
        function replayOpen() {
          const page = screen.querySelector('[data-replay]');
          if (page) { replayTo(page, Number(page.querySelector('[data-rpl-slide]').value)); }
        }
        function replayStop(page) {
          if (replaying) { clearInterval(replaying); replaying = null; }
          const play = page ? page.querySelector('[data-rpl-play]') : null;
          if (play) { play.textContent = 'Play'; }
        }
        screen.addEventListener('input', (event) => {
          const slide = event.target.closest ? event.target.closest('[data-rpl-slide]') : null;
          if (slide) { replayStop(slide.closest('[data-replay]')); replayTo(slide.closest('[data-replay]'), Number(slide.value)); }
        });
        screen.addEventListener('click', (event) => {
          const control = event.target.closest ? event.target.closest('[data-rpl-step], [data-rpl-play]') : null;
          if (!control) { return; }
          const page = control.closest('[data-replay]');
          const slide = page.querySelector('[data-rpl-slide]');
          if (control.hasAttribute('data-rpl-step')) { replayStop(page); replayTo(page, Number(slide.value) + Number(control.getAttribute('data-rpl-step'))); return; }
          if (replaying) { replayStop(page); return; }
          replayTo(page, Number(slide.value) >= Number(slide.max) ? 0 : Number(slide.value));
          control.textContent = 'Pause';
          replaying = setInterval(() => {
            if (!document.contains(page)) { replayStop(null); return; }
            if (!replayTo(page, Number(slide.value) + 1)) { replayStop(page); }
          }, 700);
        });
    """;
}
