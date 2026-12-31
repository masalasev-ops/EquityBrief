namespace EquityBrief.Web.App;

// The page's scripts that draw in the browser alone and ask nothing of the surface, stated once so the app and the
// read-only copy's shell carry the same: Home's and Tonight's waiting cards and setup chips, and Tonight's plans. Each
// reads the screen as `screen`, which both shells name so.
// see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
public sealed partial class SinglePageApp
{
    public const string WaitingScript = """
        // The orders still waiting on Home and Tonight: one row of cards that snaps to a card, moved by swipe, by the arrows,
        // by a chip and by the keyboard; the counter and the chips outlined say which cards are in view.
        // From the operator's correction of 2026-11-24 the cards a setup chip has hidden stand outside the counter and the arrows.
        function woAll(track) { return [...track.querySelectorAll('.wo-card, .home-idea')]; }
        function woSeen(track) {
          const cards = woAll(track).filter((card) => !card.hidden);
          const box = track.getBoundingClientRect();
          let first = -1, last = -1;
          cards.forEach((card, at) => { const r = card.getBoundingClientRect(); if (r.left >= box.left - 4 && r.right <= box.right + 4) { if (first < 0) { first = at; } last = at; } });
          if (first < 0) { first = 0; last = 0; }
          return [first, last, cards];
        }
        function woUpdate(track) {
          const group = track.closest('.wo');
          if (!group) { return; }
          const [first, last, cards] = woSeen(track);
          const count = group.querySelector('[data-wo-count]');
          if (count) { count.textContent = (first + 1) + ' to ' + (last + 1) + ' of ' + cards.length; }
          const all = woAll(track);
          for (const chip of group.querySelectorAll('.wo-chip')) { const at = cards.indexOf(all[parseInt(chip.getAttribute('data-at'), 10)]); chip.classList.toggle('in-view', at >= 0 && at >= first && at <= last); }
          const back = group.querySelector('[data-wo-step="-1"]');
          const on = group.querySelector('[data-wo-step="1"]');
          if (back) { back.disabled = first <= 0; }
          if (on) { on.disabled = last >= cards.length - 1; }
        }
        function woTo(track, card) {
          if (card && !card.hidden) { track.scrollBy({ left: card.getBoundingClientRect().left - track.getBoundingClientRect().left, behavior: 'smooth' }); }
        }
        function woGo(track, at) {
          const cards = woAll(track).filter((card) => !card.hidden);
          woTo(track, cards[Math.max(0, Math.min(at, cards.length - 1))]);
        }
        function carousels() { for (const track of screen.querySelectorAll('[data-wo-track]')) { woUpdate(track); } }
        document.addEventListener('scroll', (event) => { if (event.target.matches && event.target.matches('[data-wo-track]')) { woUpdate(event.target); } }, true);
        addEventListener('resize', () => carousels(), { passive: true });
        // From the operator's correction of 2026-11-24 a setup's chip on Home shows that setup's header and cards alone, the
        // others hidden, and its carousel's count and arrows read again now that it is in view.
        document.addEventListener('change', (event) => {
          const chosen = event.target.matches && event.target.matches('.setup-switch-input, .setup-switch-select') ? event.target : null;
          const box = chosen ? chosen.closest('.setup-switch') : null;
          if (!box) { return; }
          for (const panel of box.querySelectorAll('.setup-switch-panel')) { panel.hidden = panel.getAttribute('data-setup') !== chosen.value; }
          for (const track of box.querySelectorAll('.setup-switch-panel:not([hidden]) [data-wo-track]')) { woUpdate(track); }
        });
        // From the operator's correction of 2026-11-24 a setup's chip over Waiting to buy narrows its ticker chips and its cards to
        // that setup, still nearest to its buy price first, and the heading's count and the counter follow; "All" shows every one.
        document.addEventListener('change', (event) => {
          const chosen = event.target.matches && event.target.matches('.wo-setup-input') ? event.target : null;
          const group = chosen ? chosen.closest('.wo') : null;
          if (!group) { return; }
          const kept = (one) => chosen.value === 'all' || one.getAttribute('data-family') === chosen.value;
          let shown = 0;
          for (const card of group.querySelectorAll('.wo-card')) { card.hidden = !kept(card); shown += card.hidden ? 0 : 1; for (const fold of card.querySelectorAll('details[open]')) { fold.open = false; } }
          for (const chip of group.querySelectorAll('.wo-chip')) { chip.hidden = !kept(chip); }
          const title = group.querySelector('[data-wo-title]');
          if (title) { title.textContent = 'Waiting to buy (' + shown + ')'; }
          const track = group.querySelector('[data-wo-track]');
          if (track) { track.scrollLeft = 0; woUpdate(track); }
        });
        // A waiting card's checks, opened over its lower half, close from the panel's own button.
        document.addEventListener('click', (event) => {
          const close = event.target.closest ? event.target.closest('.wo-close') : null;
          const fold = close ? close.closest('details') : null;
          if (fold) { fold.open = false; }
        });
        // From the operator's order of 2026-11-24 a card's "See it" brings its setup's header into view, the route unchanged.
        document.addEventListener('click', (event) => {
          const jump = event.target.closest ? event.target.closest('[data-jump]') : null;
          const to = jump ? document.getElementById(jump.getAttribute('data-jump')) : null;
          if (to) { to.scrollIntoView({ block: 'start', behavior: 'smooth' }); }
        });
        document.addEventListener('click', (event) => {
          const control = event.target.closest ? event.target.closest('[data-wo-step], .wo-chip') : null;
          const track = control && control.closest('.wo') ? control.closest('.wo').querySelector('[data-wo-track]') : null;
          if (!track) { return; }
          if (control.classList.contains('wo-chip')) { woTo(track, woAll(track)[parseInt(control.getAttribute('data-at'), 10)]); return; }
          const [first, last] = woSeen(track);
          const page = Math.max(1, last - first + 1);
          woGo(track, control.getAttribute('data-wo-step') === '1' ? first + page : first - page);
        });
        document.addEventListener('keydown', (event) => {
          const track = event.target.matches && event.target.matches('[data-wo-track]') ? event.target : null;
          if (!track || !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) { return; }
          event.preventDefault();
          const [first, , cards] = woSeen(track);
          woGo(track, event.key === 'Home' ? 0 : event.key === 'End' ? cards.length - 1 : first + (event.key === 'ArrowLeft' ? -1 : 1));
        });
        // The order changes: a tab shows its account's panel; a copy takes the open tab's rows as the lines a broker is given, the
        // index's the page reads or all three's under their names; Print prints the open tab.
        document.addEventListener('click', (event) => {
          const tab = event.target.closest ? event.target.closest('[data-oc-tab]') : null;
          const card = tab ? tab.closest('.oc-card') : null;
          if (!card) { return; }
          for (const one of card.querySelectorAll('[data-oc-tab]')) { const on = one === tab; one.classList.toggle('on', on); one.setAttribute('aria-selected', on ? 'true' : 'false'); }
          for (const panel of card.querySelectorAll('[data-oc-panel]')) { panel.hidden = panel.getAttribute('data-oc-panel') !== tab.getAttribute('data-oc-tab'); }
        });
        document.addEventListener('click', (event) => {
          const copy = event.target.closest ? event.target.closest('[data-oc-copy], [data-oc-copy-all]') : null;
          const card = copy ? copy.closest('.oc-card') : null;
          if (!card) { return; }
          const panel = card.querySelector('[data-oc-panel]:not([hidden])');
          const lines = [];
          for (const row of panel ? panel.querySelectorAll('.oc-row') : []) { if (row.getAttribute('data-broker')) { lines.push(...row.getAttribute('data-broker').split('\n')); } }
          const text = copy.hasAttribute('data-oc-copy-all') ? (panel ? panel.getAttribute('data-oc-all') : '') : lines.join('\n');
          const told = card.querySelector('[data-oc-copied]');
          const done = () => { if (told) { told.hidden = false; setTimeout(() => { told.hidden = true; }, 2000); } };
          if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(text).then(done, done); return; }
          const area = document.createElement('textarea');
          area.value = text; document.body.appendChild(area); area.select(); document.execCommand('copy'); area.remove(); done();
        });
        document.addEventListener('click', (event) => {
          if (event.target.closest && event.target.closest('[data-oc-print]')) { window.print(); }
        });
        // A code in its field, copied by a press and said so for two seconds.
        document.addEventListener('click', (event) => {
          const field = event.target.closest ? event.target.closest('[data-copy]') : null;
          if (!field) { return; }
          event.preventDefault();
          const text = field.getAttribute('data-copy');
          const done = () => { field.setAttribute('data-copied', ''); setTimeout(() => { field.removeAttribute('data-copied'); }, 2000); };
          if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(text).then(done, () => {}); return; }
          const area = document.createElement('textarea');
          area.value = text; document.body.appendChild(area); area.select(); const copied = document.execCommand('copy'); area.remove(); if (copied) { done(); }
        });
    """;

    // A stock's one page: where it was opened from put into its address, the list it was opened from kept for its steps, a card's
    // press drawing its plan on the chart, and a flag's drawing that plan faintly.
    // see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
    public const string StockScript = """
        // A link to a stock, pressed on any page, carries where it was pressed: the page's own address, with the filter its list
        // stands on; and the list's stocks, as they stood, are kept for the page's steps.
        function fromHere() {
          const hash = location.hash || '#/';
          const box = ldBox();
          return box && !/[?&]list=/.test(hash) ? hash + (hash.includes('?') ? '&' : '?') + 'list=' + box.getAttribute('data-ld-shown') : hash;
        }
        function stocksListed(link) {
          const box = link.closest('[data-ld]');
          if (box) { return [...new Set(ldRows(box, box.getAttribute('data-ld-shown')).map((row) => row.getAttribute('data-ticker')))]; }
          const list = link.closest('table, ul, ol');
          const links = list ? [...list.querySelectorAll('a[href^="#/chart/"]')].filter((one) => one.offsetParent !== null) : [];
          return [...new Set(links.map((one) => decodeURIComponent(one.getAttribute('href').slice('#/chart/'.length).split('?')[0])))];
        }
        document.addEventListener('click', (event) => {
          const link = event.target.closest ? event.target.closest('a[href^="#/chart/"]') : null;
          if (!link || event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey) { return; }
          const href = link.getAttribute('href');
          if (/[?&]from=/.test(href) || link.closest('.intervals')) { return; }
          const from = fromHere();
          try { sessionStorage.setItem('trail:' + from, JSON.stringify(stocksListed(link))); } catch (error) { }
          event.preventDefault();
          fresh = true;
          location.hash = href + (href.includes('?') ? '&' : '?') + 'from=' + encodeURIComponent(from);
        });
        // The stocks before and after this one in the list it was opened from, where that list is kept and holds it.
        function trailing() {
          const place = screen.querySelector('[data-trail-list]');
          const page = screen.querySelector('.chart-page');
          if (!place || !page) { return; }
          const from = place.getAttribute('data-trail-list');
          let stocks = [];
          try { stocks = JSON.parse(sessionStorage.getItem('trail:' + from) || '[]'); } catch (error) { }
          const at = stocks.indexOf(page.getAttribute('data-ticker'));
          if (at < 0 || stocks.length < 2) { return; }
          const step = (to, words) => to
            ? '<a class="ld-step" href="#/chart/' + encodeURIComponent(to) + '?from=' + encodeURIComponent(from) + '">' + words + '</a>'
            : '<span class="ld-step" aria-disabled="true">' + words + '</span>';
          place.innerHTML = step(stocks[at - 1], '‹ Previous') + '<span data-trail-at>' + (at + 1) + ' of ' + stocks.length + '</span>' + step(stocks[at + 1], 'Next ›');
          place.hidden = false;
        }
        // A press on an account's tab draws that account's cards and marks its trade on the chart, with no page drawn again.
        function showStockAccount(tab) {
          const key = tab.getAttribute('data-acct-tab');
          for (const one of screen.querySelectorAll('[data-acct-tab]')) { one.setAttribute('aria-pressed', one === tab ? 'true' : 'false'); }
          for (const panel of screen.querySelectorAll('[data-acct]')) { panel.hidden = panel.getAttribute('data-acct') !== key; }
          for (const mark of screen.querySelectorAll('[data-flag-acct]')) { mark.classList.toggle('off', mark.getAttribute('data-flag-acct') !== key); }
          const card = screen.querySelector('[data-acct="' + CSS.escape(key) + '"] [data-plan-card]');
          if (!card) { return; }
          const sold = card.hasAttribute('data-plan-set') ? null : card.getAttribute('data-plan-card');
          for (const one of screen.querySelectorAll('[data-flag]')) { one.setAttribute('aria-pressed', one.getAttribute('data-flag') === sold ? 'true' : 'false'); }
          for (const lines of screen.querySelectorAll('[data-flag-lines]')) { lines.classList.toggle('on', lines.getAttribute('data-flag-lines') === sold); }
          showStockPlan(card);
        }
        function showStockPlan(card) {
          const key = card.getAttribute('data-plan-card');
          for (const one of screen.querySelectorAll('[data-plan-set]')) {
            const on = one === card;
            one.classList.toggle('on', on);
            one.setAttribute('aria-pressed', on ? 'true' : 'false');
            one.querySelector('[data-shown-words]').textContent = on ? 'Shown on the chart' : 'Press to show it on the chart';
          }
          for (const lines of screen.querySelectorAll('[data-plan-lines]')) { lines.classList.toggle('on', lines.getAttribute('data-plan-lines') === key); }
          const named = (href) => {
            const cut = href.indexOf('?');
            const query = new URLSearchParams(cut < 0 ? '' : href.slice(cut + 1));
            query.set('plan', key);
            return (cut < 0 ? href : href.slice(0, cut)) + '?' + query.toString();
          };
          history.replaceState(null, '', named(location.hash));
          for (const interval of screen.querySelectorAll('.intervals a')) { interval.setAttribute('href', named(interval.getAttribute('href'))); }
          for (const part of screen.querySelectorAll('.stock-page [data-sent-from]')) { part.setAttribute('data-sent-from', named(part.getAttribute('data-sent-from'))); }
        }
        function flagStock(flag) {
          const key = flag.getAttribute('data-flag');
          const on = flag.getAttribute('aria-pressed') !== 'true';
          for (const one of screen.querySelectorAll('[data-flag]')) { if (one.getAttribute('data-flag') === key) { one.setAttribute('aria-pressed', on ? 'true' : 'false'); } }
          for (const lines of screen.querySelectorAll('[data-flag-lines]')) { if (lines.getAttribute('data-flag-lines') === key) { lines.classList.toggle('on', on); } }
        }
        function pressedStock(event) {
          if (!event.target.closest || event.target.closest('a')) { return false; }
          const card = event.target.closest('[data-plan-set]');
          const flag = event.target.closest('[data-flag]');
          const tab = event.target.closest('[data-acct-tab]');
          if (tab) { showStockAccount(tab); } else if (card) { showStockPlan(card); } else if (flag) { flagStock(flag); }
          return Boolean(card || flag || (tab && event.type === 'click'));
        }
        screen.addEventListener('click', pressedStock);
        screen.addEventListener('keydown', (event) => { if ((event.key === 'Enter' || event.key === ' ') && pressedStock(event)) { event.preventDefault(); } });
    """;

    public const string OpenNowScript = """
        // Accounts' open trades: a chip shows one rule's rows or every rule's, and the line counts what stands shown, with no page
        // drawn again.
        function openNow(event) {
          const chip = event.target.closest ? event.target.closest('[data-on-rule]') : null;
          const box = chip ? chip.closest('[data-open-now]') : null;
          if (!box) { return; }
          const rule = chip.getAttribute('data-on-rule');
          for (const one of box.querySelectorAll('[data-on-rule]')) { one.setAttribute('aria-pressed', one === chip ? 'true' : 'false'); }
          for (const part of box.querySelectorAll('[data-on-group]')) { part.hidden = rule !== '' && part.getAttribute('data-on-group') !== rule; }
          const rows = [...box.querySelectorAll('tr.st-trade')];
          box.querySelector('[data-on-line]').textContent = 'Showing ' + rows.filter((row) => !row.hidden).length + ' of ' + rows.length + (rows.length === 1 ? ' open trade' : ' open trades');
        }
        screen.addEventListener('click', openNow);
    """;

    public const string PlansScript = """
        // A list with its detail beside it, on every page that draws one: a filter, a row and a step each take their own address
        // without drawing the page again; the filter holding the detail is the one selected, its row marked and in view and its
        // place said; going back or forward among those addresses moves the same marks, the list where it was scrolled to; full
        // screen on a phone with the list to go back to. What stands at an address the page was drawn at is what the script shows.
        const ldScrolled = { };
        function ldBox() { return screen.querySelector('[data-ld]'); }
        function ldRows(box, list) { return [...box.querySelectorAll('[data-ld-row]')].filter((row) => list === 'all' || row.getAttribute('data-g') === list); }
        function ldAddress(box, row, list) {
          const href = row.getAttribute('href');
          return list === 'all' ? href + (href.includes('?') ? '&' : '?') + 'list=all' : href;
        }
        function ldStep(box, row, list, step, words) {
          return row
            ? '<a class="ld-step" data-ld-step="' + step + '" href="' + ldAddress(box, row, list).replaceAll('&', '&amp;').replaceAll('"', '&quot;') + '">' + words + '</a>'
            : '<span class="ld-step" data-ld-step="' + step + '" aria-disabled="true">' + words + '</span>';
        }
        function ldShow(list, id, opened) {
          const box = ldBox();
          if (!box) { return; }
          const rows = ldRows(box, list);
          const row = box.querySelector('[data-ld-row="' + CSS.escape(id) + '"]');
          const long = box.querySelector('[data-ld-rows]');
          let words = '';
          box.setAttribute('data-ld-shown', list);
          for (const tab of box.querySelectorAll('[data-ld-list]')) {
            const on = tab.getAttribute('data-ld-list') === list;
            tab.classList.toggle('on', on);
            if (on) { tab.setAttribute('aria-selected', 'true'); words = tab.getAttribute('data-ld-words'); } else { tab.removeAttribute('aria-selected'); }
          }
          for (const part of long.querySelectorAll('[data-g]')) { part.hidden = list !== 'all' && part.getAttribute('data-g') !== list; }
          if (list === 'waiting' || (row && row.classList.contains('pl-extra'))) { long.classList.add('all'); }
          for (const one of box.querySelectorAll('[data-ld-row]')) { const on = one === row; one.classList.toggle('on', on); if (on) { one.setAttribute('aria-current', 'true'); } else { one.removeAttribute('aria-current'); } }
          for (const detail of box.querySelectorAll('.pl-plan')) { const on = detail.id === id; detail.hidden = !on; detail.classList.toggle('on', on); }
          const detail = document.getElementById(id);
          if (detail && detail.hasAttribute('data-sent-from')) { fillPart(detail).then((opened) => { if (opened && detail.classList.contains('on')) { ldShow(list, id, opened && box.classList.contains('sheet')); } }); }
          const place = detail ? detail.querySelector('[data-ld-pos]') : null;
          const at = rows.indexOf(row);
          if (place && at >= 0) { place.innerHTML = ldStep(box, rows[at - 1], list, -1, '‹ Previous') + '<span data-ld-at>' + words + ' · ' + (at + 1) + ' of ' + rows.length + '</span>' + ldStep(box, rows[at + 1], list, 1, 'Next ›'); }
          box.setAttribute('data-chosen', row ? row.getAttribute('data-ticker') : 'none');
          box.classList.toggle('sheet', opened);
          ldSettle();
        }
        // The list scrolled to where this address left it, and its marked row in view.
        function ldSettle() {
          const box = ldBox();
          const list = box ? box.querySelector('[data-ld-rows]') : null;
          const row = list ? list.querySelector('[data-ld-row].on') : null;
          if (!row || list.scrollHeight <= list.clientHeight + 1) { return; }
          if (ldScrolled[location.hash] != null) { list.scrollTop = ldScrolled[location.hash]; }
          const top = row.getBoundingClientRect().top - list.getBoundingClientRect().top;
          if (top < 0 || top + row.offsetHeight > list.clientHeight) { list.scrollTop += top - ((list.clientHeight - row.offsetHeight) / 2); }
        }
        // An address as the list reads it: the list's own, the stock and which of its entries, and the filter; none for one of
        // another page or one naming anything else.
        function ldParts(hash) {
          const cut = hash.indexOf('?');
          const path = cut < 0 ? hash : hash.slice(0, cut);
          const query = new URLSearchParams(cut < 0 ? '' : hash.slice(cut + 1));
          const take = (key) => { const value = query.get(key); query.delete(key); return value; };
          const [list, of, plan] = [take('list'), take('of'), take('plan')];
          if (query.get('universe') === '500') { query.delete('universe'); }
          const named = path.startsWith('#/plans/') ? decodeURIComponent(path.slice('#/plans/'.length)) : plan;
          query.sort();
          return { base: (path.startsWith('#/plans/') ? '#/plans' : path) + (query.toString() ? '?' + query.toString() : ''), named: named, of: of, list: list };
        }
        function ldTo(hash) {
          const box = ldBox();
          if (!box) { return false; }
          const asked = ldParts(hash);
          if (asked.base !== ldParts(box.getAttribute('data-ld')).base) { return false; }
          const held = [...box.querySelectorAll('[data-ld-row]')];
          const row = asked.named === null
            ? (asked.list === null ? null : ldRows(box, asked.list)[0])
            : held.filter((one) => one.getAttribute('data-ticker') === asked.named && (asked.of === null || one.getAttribute('data-g') + '-' + one.getAttribute('data-family') === asked.of))[0];
          if (!row) { return false; }
          ldShow(asked.list || row.getAttribute('data-g'), row.getAttribute('data-ld-row'), asked.named !== null);
          return true;
        }
        document.addEventListener('scroll', (event) => { if (event.target.matches && event.target.matches('[data-ld-rows]')) { ldScrolled[location.hash] = event.target.scrollTop; } }, true);
        screen.addEventListener('click', (event) => {
          if (event.ctrlKey || event.metaKey || event.shiftKey) { return; }
          const box = ldBox();
          const row = event.target.closest('[data-ld-row]');
          const step = event.target.closest('a[data-ld-step]');
          if (box && (row || step)) {
            event.preventDefault();
            const list = box.getAttribute('data-ld-shown');
            const to = row ? ldAddress(box, row, list) : step.getAttribute('href');
            history.pushState(null, '', to);
            ldTo(to);
            return;
          }
          if (event.target.closest('[data-ld-back]') && box) {
            const list = box.getAttribute('data-ld-shown');
            const base = box.getAttribute('data-ld');
            const open = box.querySelector('[data-ld-row].on');
            history.pushState(null, '', list === 'all' ? base : base + (base.includes('?') ? '&' : '?') + 'list=' + list);
            if (open) { ldShow(list, open.getAttribute('data-ld-row'), false); } else { box.classList.remove('sheet'); }
            box.scrollIntoView({ block: 'start' });
            return;
          }
          const filter = event.target.closest('[data-ld-list]');
          if (filter && box) {
            event.preventDefault();
            const list = filter.getAttribute('data-ld-list');
            const base = box.getAttribute('data-ld');
            const first = ldRows(box, list)[0];
            if (first) {
              history.pushState(null, '', list === 'all' ? base : base + (base.includes('?') ? '&' : '?') + 'list=' + list);
              ldShow(list, first.getAttribute('data-ld-row'), false);
            }
            if (filter.classList.contains('g-tile')) { box.scrollIntoView({ block: 'start' }); }
            return;
          }
          const goTo = event.target.closest('[data-scroll]');
          if (goTo) { const target = document.getElementById(goTo.getAttribute('data-scroll')); if (target) { target.scrollIntoView({ block: 'start' }); } return; }
          const more = event.target.closest('.pl-more');
          if (more) { more.closest('.pl-list').classList.add('all'); more.hidden = true; return; }
          const tab = event.target.closest('.pp-tabs button[data-p]');
          if (tab) {
            const article = tab.closest('.pl-plan');
            for (const button of article.querySelectorAll('.pp-tabs button')) { button.classList.toggle('on', button === tab); }
            for (const panel of article.querySelectorAll('.pp-panel')) { panel.classList.toggle('on', panel.getAttribute('data-p') === tab.getAttribute('data-p')); }
            return;
          }
          const toggle = event.target.closest('[data-setup-toggle]');
          if (toggle) {
            const family = toggle.getAttribute('data-setup-toggle');
            const table = toggle.closest('.st-tbl');
            const opening = toggle.getAttribute('aria-expanded') !== 'true';
            for (const button of table.querySelectorAll('[data-setup-toggle]')) { const on = opening && button === toggle; button.setAttribute('aria-expanded', on ? 'true' : 'false'); button.textContent = on ? 'Close' : 'Open'; button.closest('tr').classList.toggle('on', on); }
            for (const panel of table.querySelectorAll('tr.st-open')) { panel.hidden = !(opening && panel.getAttribute('data-for') === family); }
          }
        });
    """;
}
