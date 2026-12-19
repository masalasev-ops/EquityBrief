namespace EquityBrief.Web.App;

// The choices over Home's card of what changed on a night: one kind shows its own lines, and Everything every kind's, over the
// lines the page was drawn with, the same in the app and in the read-only copy.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
public sealed partial class SinglePageApp
{
    public const string NightChangesScript = """
        screen.addEventListener('click', (event) => {
          const choice = event.target.closest ? event.target.closest('[data-nc-choice]') : null;
          const card = choice ? choice.closest('.night-changes') : null;
          if (!card) { return; }
          const kind = choice.getAttribute('data-nc-choice');
          for (const one of card.querySelectorAll('[data-nc-choice]')) { one.setAttribute('aria-pressed', one === choice ? 'true' : 'false'); }
          for (const group of card.querySelectorAll('[data-nc-of]')) { group.hidden = kind !== '' && group.getAttribute('data-nc-of') !== kind; }
        });
    """;
}
