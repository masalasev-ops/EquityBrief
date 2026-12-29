using System.Net;
using EquityBrief.Core.OrderNews;

namespace EquityBrief.Web.Marks;

// The one drawing of an order's news line, wherever a page carries it: the page's own words, each story's title in its writer's and
// what a filing says in the page's, both leading to the document where its address is on file. The line stands as it is worded, so a page that puts its words into the
// reader's says it as every other page does.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: A company's name and a filer's words are drawn as filed, and never in the reader's words
public static class OrderNewsLine
{
    public const string Class = "order-news";

    public static string Drawn(OrderNewsSaid said, string tag = "p") =>
        FormattableString.Invariant($"<{tag} class=\"{Class}\" data-news=\"{said.State}\" data-news-day=\"{said.Day:yyyy-MM-dd}\"{ReaderText.AsWordedMark}>{Words(said.Line)}</{tag}>");

    public static string Words(IEnumerable<LinePart> line) => string.Concat(line.Select(Part));

    static string Part(LinePart part) =>
        part.Link is { } link ? $"<a class=\"news-title\" href=\"{AsSent(link)}\" rel=\"noopener\" target=\"_blank\"{(part.Title ? ReaderText.AsFiledMark : string.Empty)}>{AsSent(part.Text)}</a>"
        : part.Title ? ReaderText.AsWritten(AsSent(part.Text))
        : WebUtility.HtmlEncode(part.Text);

    // A feed's text may carry some characters already written as entities, so it is read back before it is escaped once.
    static string AsSent(string text) => WebUtility.HtmlEncode(WebUtility.HtmlDecode(text));
}
