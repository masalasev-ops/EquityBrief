using System.Text;

namespace EquityBrief.Api.Reading;

// A page as it leaves the read surface: its words put into the one set every page speaks, whatever wrote them. A list of data, the
// bar's search and its light among them, leaves as it stands, and so does a page the picks proof reads its own figures off.
// see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
// see: Every date and price on a page reads in one form, put there as the page is sent
public sealed class SentPage(Func<string, string> words)
{
    const string Html = "text/html";

    public byte[] Of(byte[] page, string? contentType) =>
        contentType?.StartsWith(Html, StringComparison.OrdinalIgnoreCase) == true ? Encoding.UTF8.GetBytes(words(Encoding.UTF8.GetString(page))) : page;
}
