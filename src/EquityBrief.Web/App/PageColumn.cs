using System.Globalization;

namespace EquityBrief.Web.App;

// From the operator's order of 2026-11-28 on Tonight's and Paper trading's alignment: every block at the top of a page sits on
// the page column, the content box of the screen the title, the notice box and the tiles sit on, and every block inside a card
// or a plan sits on that card's inner edges, each within a pixel. A running paragraph may be held to a reading width, its left
// edge still on the edge. A block laid out by a row or a grid beside others is placed by that row, so its own edges are not
// read, and a card inside one is read against its own inner edges; a drawing is read as one block, a control as none, and a
// block in a box scrolling sideways against that box scrolled to its start. A row of items with no left border and no
// background of its own adds no inset, so its first item starts on the edge, as the folder tabs' first tab does; a
// disclosure's summary row keeps its padding, which holds its marker as a list's holds its bullets.
// see: Every block sits on its page column or its card's inner edges as a browser lays the pages out at 1440 and 390
public static class PageColumn
{
    // How far a block's edge may stand from the edge it sits on, in pixels.
    public const double Pixels = 1;

    // One block as the browser placed it: its name, what it sits in, its left and right edges, the edges it sits on, whether it is
    // a running paragraph held to a reading width, and whether it sits in a box that scrolls sideways, its edges read as that box
    // scrolled to its start, where it may run wider than the box and never narrower.
    public sealed record Placed(string Block, string Within, double Left, double Right, double InnerLeft, double InnerRight, bool Reading, bool Scrolls = false);

    // A top-level box as the browser placed it: its name, how far its first line of text starts from its own left edge, and its
    // top border's width.
    public sealed record Boxed(string Box, double Inset, double TopBorder);

    // A page as the script reads it: the window's width, the page's own width, every block it read, the innermost elements
    // running past the window's right edge, each named with where it ends, its top-level boxes, and the cells of a table laid out as
    // blocks, as a phone draws one, whose words run past their own foot.
    public sealed record Laid(double Width, double ScrollWidth, IReadOnlyList<Placed> Blocks, IReadOnlyList<string>? Past = null, IReadOnlyList<Boxed>? Boxes = null, IReadOnlyList<string>? Under = null);

    // From the operator's order of 2026-11-28 on Tonight's cards: every top-level box a page draws, the first element below the
    // screen with a side border or a background of its own, a link or button laid out as a block holding two parts or more, as a
    // tile holds its label over its figure, among them and a button of one line not, starts its first line of text the same distance in from its own left edge, the
    // five tiles' 14 px inside their border, and draws the same top border, each within a pixel; each box that does not is named
    // against the page's own most common inset and border.
    // see: Every top-level box starts its text the same distance in and draws the same top border, as the five tiles do
    public static IReadOnlyList<string> BoxFaults(string page, Laid laid)
    {
        if (laid.Boxes is not { Count: > 0 } boxes)
        {
            return [$"{page}: the script read no top-level box"];
        }

        static double Most(IEnumerable<double> values) => values.GroupBy(value => Math.Round(value)).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key;

        var inset = Most(boxes.Select(box => box.Inset));
        var border = Most(boxes.Select(box => box.TopBorder));

        return [.. boxes.Where(box => Math.Abs(box.Inset - inset) > Pixels || Math.Abs(box.TopBorder - border) > Pixels)
            .Select(box => Invariant($"{page}: {box.Box} starts its text {box.Inset:0.#} px in under a {box.TopBorder:0.#} px top border, where the page's boxes start {inset:0} px in under {border:0} px"))];
    }

    // Each block of a page off the edges it sits on, naming the block, what it sits in, where it runs and where it should; a page
    // wider than its window; and each cell whose words run over what stands beneath it.
    public static IReadOnlyList<string> Faults(string page, Laid laid)
    {
        var faults = new List<string>();

        if (laid.ScrollWidth > laid.Width + Pixels)
        {
            var past = laid.Past is { Count: > 0 } named ? ", past it " + string.Join(", ", named) : "";

            faults.Add(Invariant($"{page}: the page runs {laid.ScrollWidth:0} px wide in a window of {laid.Width:0} px{past}"));
        }

        if (laid.Blocks.Count == 0)
        {
            faults.Add($"{page}: the script read no block");
        }

        foreach (var block in laid.Blocks)
        {
            var left = Math.Abs(block.Left - block.InnerLeft) > Pixels;
            var right = block.Reading ? block.Right > block.InnerRight + Pixels
                : block.Scrolls ? block.Right < block.InnerRight - Pixels
                : Math.Abs(block.Right - block.InnerRight) > Pixels;

            if (left || right)
            {
                faults.Add(Invariant($"{page}: {block.Block} in {block.Within} runs {block.Left:0.#} to {block.Right:0.#}, where its edges are {block.InnerLeft:0.#} to {block.InnerRight:0.#}"));
            }
        }

        faults.AddRange((laid.Under ?? []).Select(cell => $"{page}: {cell}, over what stands beneath it"));

        return faults;
    }

    static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // The cards whose blocks sit on their own inner edges.
    public const string Cards = ".card, .pl-plan";

    // What a browser reads off a page once its screen is drawn, as a JSON object of Laid's fields: the screen's children against
    // its content box, and each shown card's against its own, each through the wrappers that add no edge of their own.
    public const string Script = """
        (async () => {
          const until = Date.now() + 20000;
          const screen = document.getElementById('screen');
          while (Date.now() < until && !(screen && screen.children.length > 0)) { await new Promise((done) => setTimeout(done, 100)); }
          if (location.hash.includes('/plan/')) { while (Date.now() < until && !document.querySelector('.pl-plan.on')) { await new Promise((done) => setTimeout(done, 100)); } }
          if (document.fonts && document.fonts.ready) { await document.fonts.ready; }
          await new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done)));
          await new Promise((done) => setTimeout(done, 300));
          const cards = '.card, .pl-plan';
          const flows = ['block', 'flex', 'grid', 'table', 'list-item', 'flow-root'];
          const px = (value) => parseFloat(value) || 0;
          const name = (one) => one.tagName.toLowerCase() + (one.id ? '#' + one.id : '') + [...one.classList].sort().map((each) => '.' + each).join('') + (one.dataset && one.dataset.card ? '[' + one.dataset.card + ']' : '');
          const inner = (one) => { const box = one.getBoundingClientRect(); const style = getComputedStyle(one); return [box.left + px(style.borderLeftWidth) + px(style.paddingLeft), box.right - px(style.borderRightWidth) - px(style.paddingRight)]; };
          const shown = (one) => { const style = getComputedStyle(one); const box = one.getBoundingClientRect(); return style.display !== 'none' && style.visibility !== 'hidden' && style.position !== 'absolute' && style.position !== 'fixed' && box.width > 0 && box.height > 0; };
          const blocks = [];
          const walk = (container, within, scrolls) => {
            const style = getComputedStyle(container);
            if (container instanceof SVGElement || (container !== screen && !container.matches(cards) && style.display !== 'block')) { return; }
            const scroller = ['auto', 'scroll'].includes(style.overflowX);
            const scrolled = scroller ? container.scrollLeft : 0;
            const [left, right] = inner(container);
            for (const one of container.children) {
              if ((one instanceof SVGElement && one.tagName.toLowerCase() !== 'svg') || one.matches('a, button, input, select, textarea, label') || !shown(one) || !flows.includes(getComputedStyle(one).display)) { continue; }
              const box = one.getBoundingClientRect();
              const own = getComputedStyle(one);
              const offset = own.position === 'sticky' ? 0 : scrolled;
              const bare = !one.matches(cards) && one.tagName !== 'SUMMARY' && own.display === 'flex' && px(own.borderLeftWidth) === 0 && (own.backgroundColor === 'rgba(0, 0, 0, 0)' || own.backgroundColor === 'transparent') && own.backgroundImage === 'none';
              blocks.push({ Block: name(one), Within: within, Left: (bare ? box.left + px(own.paddingLeft) : box.left) + offset, Right: box.right + offset, InnerLeft: left, InnerRight: right, Reading: one.tagName === 'P' && getComputedStyle(one).maxWidth !== 'none', Scrolls: scroller || scrolls });
              if (!one.matches(cards)) { walk(one, within, scroller || scrolls); }
            }
          };
          walk(screen, 'the page column', false);
          for (const card of screen.querySelectorAll(cards)) { const style = getComputedStyle(card); if (style.display !== 'none' && style.visibility !== 'hidden' && card.getBoundingClientRect().width > 0) { walk(card, name(card), false); } }
          const beyond = (one) => { const box = one.getBoundingClientRect(); return box.width > 0 && box.right > innerWidth + 1; };
          const past = [...document.body.querySelectorAll('*')].filter((one) => beyond(one) && ![...one.children].some(beyond)).slice(0, 4).map((one) => name(one) + ' to ' + Math.round(one.getBoundingClientRect().right));
          const boxed = (one) => { const style = getComputedStyle(one); return px(style.borderLeftWidth) > 0 || !['rgba(0, 0, 0, 0)', 'transparent'].includes(style.backgroundColor) || style.backgroundImage !== 'none'; };
          const firstText = (box) => {
            const texts = document.createTreeWalker(box, NodeFilter.SHOW_TEXT, { acceptNode: (text) => /\S/.test(text.textContent) && !text.parentElement.closest('svg') ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT });
            for (let text = texts.nextNode(); text; text = texts.nextNode()) {
              const at = text.textContent.search(/\S/);
              const range = document.createRange();
              range.setStart(text, at);
              range.setEnd(text, at + 1);
              const rect = range.getClientRects()[0];
              if (rect && rect.width > 0) { return rect.left; }
            }
            return null;
          };
          const boxes = [];
          const tops = (container) => {
            for (const one of container.children) {
              const style = getComputedStyle(one);
              const control = one.matches('a, button') && !(flows.includes(style.display) && boxed(one) && [...one.children].filter(shown).length >= 2);
              if (one instanceof SVGElement || control || one.matches('input, select, textarea, label, script, style, .status-pill') || style.display === 'none' || style.visibility === 'hidden' || style.position === 'absolute' || style.position === 'fixed') { continue; }
              if (!boxed(one) || !shown(one)) { tops(one); continue; }
              const left = firstText(one);
              if (left !== null) { boxes.push({ Box: name(one), Inset: left - one.getBoundingClientRect().left, TopBorder: px(getComputedStyle(one).borderTopWidth) }); }
            }
          };
          tops(screen);
          const under = [...screen.querySelectorAll('td')].filter((one) => shown(one) && getComputedStyle(one).display === 'block' && one.scrollHeight > one.clientHeight + 1).slice(0, 4).map((one) => name(one.closest('table')) + ' draws ' + one.scrollHeight + ' px of words in a cell of ' + one.clientHeight + ' px');
          return JSON.stringify({ Width: innerWidth, ScrollWidth: document.documentElement.scrollWidth, Blocks: blocks, Past: past, Boxes: boxes, Under: under });
        })()
        """;
}
