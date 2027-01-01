namespace EquityBrief.Web.Marks;

// A sentence a page says again and again. An explanation is said once at the top of its list, its card holding the same words
// behind a hover, so a sentence drawn past the limit on one page is a finding. A label, a column's heading, a menu's choice and the
// words someone else wrote are no sentence of the page's; the sentence the hard rule asks of each pick's card stands once on each.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static class RepeatedSentences
{
    // The fewest characters a sentence runs to for its repeats to count.
    public const int Length = 25;

    // How many times one sentence may stand on a page before it is a finding: fewer than this.
    public const int Times = 3;

    // How the sentence the hard rule asks each pick's card to say ends, in each of its wordings, the rule's record and the setups
    // like the pick alike; it stands once on each card, however many cards a page holds.
    public const string OnEachCard = "not this stock's chance.";

    // And as each strategy's record says it at the head of its picks, over them all and on no card.
    public const string OverEachRecord = "not any one stock's chance.";

    // And the line each change on the Improvement loop opens on, whether anything is needed from the operator and when, which each
    // card says of its own change.
    // see: Each change on the Improvement loop says first whether anything is needed from the operator, and draws its newest run first
    static readonly string[] OnEachChange = [.. EquityBrief.Core.Loop.ChangeNeeds.Openings];

    // And what each card the old results leave empty says of when its new ones come, whole on each of them, as the share of the time a
    // plan has to be right is on each plan's card.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public static bool SaidOnEach(string sentence) =>
        OldResults.SaysWhenNewCome(sentence) || sentence.StartsWith(EquityBrief.Core.Cards.PlanWords.WorthTaking, StringComparison.Ordinal) ||
        OnEachChange.Any(opening => sentence.StartsWith(opening, StringComparison.Ordinal)) ||
        sentence.EndsWith(OnEachCard, StringComparison.Ordinal) || sentence.EndsWith(OverEachRecord, StringComparison.Ordinal);

    // Each sentence a page draws past the limit, with how many times.
    public static IEnumerable<(string Sentence, int Times)> Past(string markup) =>
        PageSentences.Of(markup)
            .Select(sentence => sentence.Text)
            .Where(sentence => sentence.Length >= Length && !SaidOnEach(sentence))
            .GroupBy(sentence => sentence, StringComparer.Ordinal)
            .Where(said => said.Count() >= Times)
            .Select(said => (said.Key, said.Count()));
}
