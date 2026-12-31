using System.Net;
using System.Text.RegularExpressions;

namespace EquityBrief.Web.Marks;

// The one drawing of the button that marks a news story as the wrong one for a stock, and of the one that takes that back, wherever a
// news line stands. Each sends the stock, what tells the story from every other and which of the two it is, and nothing else. It is a
// button and no form, since a news line is a paragraph, which may hold none.
// see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
public static partial class WrongStory
{
    public const string Asks = "Wrong story";

    public const string TakesBack = "Take it back";

    public const string Class = "ws";

    public const string WaitClass = "ws-wait";

    // Where a press is sent, the stock after it, and the two answers it holds.
    public const string Route = "/news/wrong/";

    public const string Story = "story";

    public const string Wrong = "wrong";

    public const string Yes = "yes";

    public const string No = "no";

    public static string Button(string ticker, string story) => Drawn(Class, ticker, story, Yes, $"Wrong story for {ticker}", Asks);

    public static string TakeBack(string ticker, string story) => Drawn(Class + " ws-back", ticker, story, No, $"Take back the wrong story for {ticker}", TakesBack);

    // A page's text without either button, for the read-only copy and a report's file, where nothing answers a press. The space
    // before each goes with it, since the line around it closes on a full stop.
    public static string Without(string html) => Buttons().Replace(html, string.Empty);

    [GeneratedRegex(" <button type=\"button\" class=\"ws(?: ws-back)?\"[^>]*>[^<]*</button>")]
    private static partial Regex Buttons();

    static string Drawn(string css, string ticker, string story, string wrong, string label, string words) =>
        $" <button type=\"button\" class=\"{css}\" data-press=\"{Route}{Uri.EscapeDataString(ticker)}\" data-story=\"{WebUtility.HtmlEncode(story)}\" data-wrong=\"{wrong}\" aria-label=\"{WebUtility.HtmlEncode(label)}\">{words}</button>";
}
