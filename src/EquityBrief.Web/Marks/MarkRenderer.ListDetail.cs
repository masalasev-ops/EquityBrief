namespace EquityBrief.Web.Marks;

// Where one item of a list stands in the list shown: the list's words, its place, how many the list holds, and the addresses of
// the items before and after it, none at either end.
public sealed record ListPlace(string Words, int At, int Of, string? Previous, string? Next);

// The one piece every page of a list with its detail beside it is drawn with, from 24.58: a filter chosen and a detail opened
// each have an address, the filter holding the item opened is the one selected, its row is marked and in view, and its header
// says where it sits with the items before and after it. The page is drawn so by its address, and one script moves the same
// marks where a row, a filter or a step is pressed, and where the browser goes back or forward.
// see: A plan opens on the filter that holds it with its row marked and its place said, and every filter and plan has an address of its own
public sealed partial class MarkRenderer
{
    // The address key naming the list shown, and the word of the list holding every item.
    public const string ListKey = "list";

    public const string EveryList = "all";

    // The address key naming which of a stock's entries is opened, where the list holds it more than once.
    public const string EntryKey = "of";

    // The item's place in a detail's header.
    public static string PlaceNav(ListPlace place) =>
        Formatted($"<nav class=\"ld-pos\" data-ld-pos aria-label=\"Where it sits in the list\">{PlaceStep(place.Previous, -1, "‹ Previous")}<span data-ld-at>{Escaped(PlaceWords(place.Words, place.At, place.Of))}</span>{PlaceStep(place.Next, 1, "Next ›")}</nav>");

    public static string PlaceWords(string words, int at, int of) => Formatted($"{words} · {at} of {of}");

    static string PlaceStep(string? href, int step, string words) =>
        href is null
            ? Formatted($"<span class=\"ld-step\" data-ld-step=\"{step}\" aria-disabled=\"true\">{words}</span>")
            : Formatted($"<a class=\"ld-step\" data-ld-step=\"{step}\" href=\"{Escaped(href)}\">{words}</a>");

    // An address with a key added to its query.
    public static string WithQuery(string href, string key, string value) =>
        href + (href.Contains('?', StringComparison.Ordinal) ? "&" : "?") + key + "=" + Uri.EscapeDataString(value);
}
