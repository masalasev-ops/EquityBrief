using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// A code the operator copies rather than reads, a build's commit, a model file's or a prompt's fingerprint: a run of twelve
// or more hexadecimal characters holding a letter. The Run page draws each in a field of its own that a press copies, and no
// page draws one anywhere else.
// see: No page draws a code of twelve or more hexadecimal characters outside a field that copies it, and the sweep fails one that does
public static partial class CopyFields
{
    public const string Class = "copy-field";

    // What stands between a page's tags, and the tags themselves, which a code in an address or an attribute is left in; and
    // the elements holding no words a reader sees as the page's own, or a field already drawn.
    [GeneratedRegex("<(?<whole>script|style|template|title|option|textarea|button)\\b.*?</\\k<whole>>|<[^>]+>|" + Code, RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Pieces();

    public const string Code = "(?<code>(?<![0-9A-Za-z])(?=[0-9a-f]*[a-f])[0-9a-f]{12,}(?![0-9A-Za-z]))";

    [GeneratedRegex("<button type=\"button\" class=\"" + Class + "\"[^>]*>[^<]*</button>", RegexOptions.CultureInvariant)]
    private static partial Regex Fields();

    // A page's html with each code in its words put in a field that copies it, the words themselves as they were.
    public static string Drawn(string html) => Pieces().Replace(html, piece =>
        piece.Groups["code"] is { Success: true, Value: var code }
            ? $"<button type=\"button\" class=\"{Class}\" data-copy=\"{code}\" title=\"Press to copy\">{code}</button>"
            : piece.Value);

    // The html without its copying fields, which the sweep reads for a code drawn outside one.
    public static string Without(string html) => Fields().Replace(html, " ");
}
