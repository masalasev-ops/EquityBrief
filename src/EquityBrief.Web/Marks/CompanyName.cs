using System.Net;

namespace EquityBrief.Web.Marks;

// A company's name as every page draws one: in an element of its own marked as filed, so no word of it is read as the page's
// own and Block, Inc stays Block, Inc. Nothing else draws a company's name, which a check holds over the pages' source.
// see: A company's name and a filer's words are drawn as filed, and never in the reader's words
public static class CompanyName
{
    // The class of a name that opens a heading's own sentence, which the heading's length counts with the sentence.
    public const string InAHeading = "lead-co";

    // The name in its element, with the class and any other mark the page gives it, and nothing where none is stored.
    public static string Drawn(string? name, string? css = null, string tag = "span", string marks = "") =>
        name is { Length: > 0 }
            ? "<" + tag + (css is null ? string.Empty : " class=\"" + css + "\"") + marks + ReaderText.AsFiledMark + ">" + WebUtility.HtmlEncode(name) + "</" + tag + ">"
            : string.Empty;

    // The same after a space, for a name drawn on in a line of the page's own words.
    public static string After(string? name) => name is { Length: > 0 } ? " " + Drawn(name) : string.Empty;

    // The mark of a name cut to its line, which says it whole when it is pointed at.
    public static string Whole(string name) => " title=\"" + WebUtility.HtmlEncode(name) + "\"";
}
