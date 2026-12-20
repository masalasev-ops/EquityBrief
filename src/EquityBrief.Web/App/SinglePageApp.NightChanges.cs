namespace EquityBrief.Web.App;

// The choices over a card's groups: one shows its own group and the first every group, over the lines the page was drawn with, the
// same in the app and in the read-only copy. Home's card of what changed on a night and Accounts' of where the open trades stand
// each carry them.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
// see: The open trades are drawn between their stops and take-profits, and one with no stored odds counts at its price now
public sealed partial class SinglePageApp
{
    public const string GroupChoicesScript = """
        screen.addEventListener('click', (event) => {
          const choice = event.target.closest ? event.target.closest('[data-nc-choice]') : null;
          const card = choice ? choice.closest('[data-choices]') : null;
          if (!card) { return; }
          const kind = choice.getAttribute('data-nc-choice');
          for (const one of card.querySelectorAll('[data-nc-choice]')) { one.setAttribute('aria-pressed', one === choice ? 'true' : 'false'); }
          for (const group of card.querySelectorAll('[data-nc-of]')) { group.hidden = kind !== '' && group.getAttribute('data-nc-of') !== kind; }
          if (kind !== '') { for (const fold of card.querySelectorAll('details[data-opens]')) { fold.open = true; } }
        });
        screen.addEventListener('click', (event) => {
          const cell = event.target.closest ? event.target.closest('[data-coming-day]') : null;
          const card = cell ? cell.closest('[data-choices]') : null;
          const day = card ? card.querySelector('[data-day="' + cell.getAttribute('data-coming-day') + '"]') : null;
          if (!day) { return; }
          const every = card.querySelector('[data-nc-choice=""]');
          if (every && every.getAttribute('aria-pressed') !== 'true') { every.click(); }
          const fold = day.closest('details');
          if (fold) { fold.open = true; }
          day.scrollIntoView({ block: 'start', behavior: 'smooth' });
        });
    """;
}
