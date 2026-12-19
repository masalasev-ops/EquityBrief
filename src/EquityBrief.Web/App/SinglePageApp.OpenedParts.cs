namespace EquityBrief.Web.App;

// What a reader opens is asked for as they open it: a plan chosen, a night, a family or a row unfolded, a tab pressed. Each part left
// out of the page stands empty where it belongs, and the first time it comes into view its inside is fetched and put there, once.
// see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
public sealed partial class SinglePageApp
{
    public const string PartWaits = "Opening.";

    public const string PartShut = "This part did not open. Close it and open it again, or load the page again.";

    public static string OpenedPartsScript => $$$"""
        const partsOpened = { at: null, names: new Set() };
        // Puts a part's inside where it stands, and says whether it came; one already there has come.
        function fillPart(part) {
          const from = part.getAttribute('data-sent-from');
          if (!from) { return Promise.resolve(true); }
          if (part.partAsked) { return part.partAsked; }
          part.innerHTML = '<p class="part-waits" role="status">{{{PartWaits}}}</p>';
          part.partAsked = fetch(from).then((answer) => answer.ok ? answer.text() : null).catch(() => null).then((inside) => {
            part.partAsked = null;
            if (inside === null) {
              part.innerHTML = '<p class="part-waits" role="status">{{{PartShut}}}</p>';
              return false;
            }
            part.innerHTML = inside;
            part.removeAttribute('data-sent-from');
            if (partsOpened.at !== location.hash) { partsOpened.at = location.hash; partsOpened.names = new Set(); }
            partsOpened.names.add(part.getAttribute('data-sent'));
            carryLinks();
            carousels();
            if (screen.querySelector('.screen-mast[data-quote-route]')) { quoting(); }
            openShown();
            return true;
          });
          return part.partAsked;
        }
        // Whether a part stands in view: in an open fold, a plan chosen or a tab pressed.
        function partShown(part) {
          return part.checkVisibility ? part.checkVisibility() : part.offsetParent !== null && !part.closest('details:not([open])');
        }
        function openShown() {
          for (const part of screen.querySelectorAll('[data-sent-from]')) { if (partShown(part)) { fillPart(part); } }
        }
        // The part holding a place a link of the page goes to.
        function partHolding(id) {
          return [...screen.querySelectorAll('[data-sent-holds]')].find((part) => part.hasAttribute('data-sent-from') && part.getAttribute('data-sent-holds').split(' ').includes(id)) || null;
        }
        // A press draws its page again with the parts that were open when it was made, so the card it changed is found where it stood.
        async function partsBack() {
          if (!keptPlace || partsOpened.at !== location.hash) { return; }
          await Promise.all([...screen.querySelectorAll('[data-sent-from]')].filter((part) => partsOpened.names.has(part.getAttribute('data-sent'))).map(fillPart));
        }
        document.addEventListener('toggle', openShown, true);
        document.addEventListener('change', () => setTimeout(openShown, 0));
        document.addEventListener('click', () => setTimeout(openShown, 0));
        """;
}
