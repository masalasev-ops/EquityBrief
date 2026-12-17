namespace EquityBrief.Web.Marks;

// An explanation a list's cards share, said once: whole at the top of the list, and at each card the same words behind a hover on
// a few words of the card's own, so a card still says it where it is read alone and the page says it once.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static class Explained
{
    // The explanation at the top of its list.
    public static string Top(string words) => $"<p class=\"explained\" data-explained>{words}</p>";

    // A card's few words opening the same explanation beside them on a hover, a focus or a tap.
    public static string At(string shown, string words) =>
        $"<span class=\"{Meanings.Class} explained-at\" tabindex=\"0\" data-explains>{shown}<span class=\"head-tip\" role=\"tooltip\">{words}</span></span>";
}
