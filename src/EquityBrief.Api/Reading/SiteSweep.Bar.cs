using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The bar held on every page: the shell carries the index menu, the search and the light, the light says what the Run page's list
// says, each page tells the menu the index it reads, and no page but the Run page draws a warning of the machine's.
// see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public static partial class SiteSweep
{
    // The shell, asked for once, whose bar every page is drawn beneath.
    public const string ShellRoute = "/";

    public const string ShellPage = "The bar (" + ShellRoute + ")";

    // The shortest sentence of a row still looked for on the other pages: a shorter one, "Switched off.", is said of other things.
    const int LongEnough = 25;

    static readonly string RunPage = SiteCopy.Canonical(SinglePageApp.RunRoute);

    // Each part of the bar the shell does not draw: the menu with every index in it, the search, and the light opening the Run page.
    public static IEnumerable<string> BarMissing(string shell)
    {
        if (!shell.Contains("<select id=\"index-menu\"", StringComparison.Ordinal) || !Universes.Offered.All(index => shell.Contains($"<option value=\"{index.Word}\" data-name=\"", StringComparison.Ordinal)))
        {
            yield return "every page is drawn without its index menu, or with an index missing from it";
        }

        if (!shell.Contains("<input id=\"find\"", StringComparison.Ordinal))
        {
            yield return "every page is drawn without its search";
        }

        if (!shell.Contains("id=\"status-light\" href=\"" + SinglePageApp.RunRoute + "\"", StringComparison.Ordinal))
        {
            yield return "every page is drawn without the light opening the Run page's list";
        }
    }

    // The light's answer held to the list it opens: the same count of rows needing a look.
    public static string? LightFault(string run, int status, string said)
    {
        if (status != 200)
        {
            return string.Create(CultureInfo.InvariantCulture, $"the light answered {status}, so every page says it was not read");
        }

        if (BoardWarns().Match(run) is not { Success: true } board)
        {
            return "the Run page draws no list for the light to open";
        }

        var counted = LightNeeds(said);
        var listed = int.Parse(board.Groups["warns"].Value, CultureInfo.InvariantCulture);

        return counted == listed
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"the light counts {(counted is { } figure ? figure : "nothing")} needing a look, and the Run page's list holds {listed}");
    }

    static int? LightNeeds(string said)
    {
        try
        {
            return JsonDocument.Parse(said).RootElement.TryGetProperty("needs", out var needs) && needs.TryGetInt32(out var figure) ? figure : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The index a page tells the bar's menu, held to the one its address reads, and a stock's page to the index holding the stock.
    // A page that reads none tells none, and a stock no index holds is not held.
    public static string? IndexTold(Drawn page, string? stocksIndex)
    {
        string[] told = [.. ToldIndex().Matches(page.Html).Select(mark => mark.Groups["index"].Value).Where(word => word.Length > 0)];
        var said = told.Length == 0 ? "no index" : string.Join(" and ", told.Select(word => "the " + (Universes.Offered.FirstOrDefault(index => index.Word == word)?.Name ?? word)));

        if (StockOf(page.Address) is { } stock)
        {
            return Universes.ByCode(stocksIndex) is not { } own || (told is [var one] && one == own.Word)
                ? null
                : $"it tells the bar's index menu {said}, and {stock.Ticker} is in the {own.Name}";
        }

        var opened = SinglePageApp.Opened(page.Address);

        if (!SinglePageApp.ReadsIndex(opened))
        {
            return told.Length == 0 ? null : $"it tells the bar's index menu {said}, and it reads none";
        }

        var reads = Universes.Of(SinglePageApp.IndexNamed(opened));

        return told is [var drawn] && drawn == reads.Word ? null : $"it tells the bar's index menu {said}, and it reads the {reads.Name}";
    }

    // The stock whose own page an address opens, its chart's or its report's, with the earlier night a report is opened on, since a
    // stock may have left the index it was in; none for any other page.
    public static (string Ticker, DateOnly? On)? StockOf(string address)
    {
        if (ChartTicker(address) is { } charted)
        {
            return (charted, null);
        }

        var path = SiteCopy.PathOf(address);

        if (!path.StartsWith(SinglePageApp.NameRoute, StringComparison.Ordinal) || path.Length == SinglePageApp.NameRoute.Length)
        {
            return null;
        }

        var parts = path[SinglePageApp.NameRoute.Length..].Split('/');

        return (Uri.UnescapeDataString(parts[0]), parts.Length > 1 && DateOnly.TryParseExact(parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on : null);
    }

    // What the Run page's list says of each row needing a look, a sentence each; the night's own row aside, whose state each page
    // drawn off the night states for itself.
    public static IReadOnlyList<string> NeedingALook(string run) =>
    [
        .. NeedingRow().Matches(run)
            .Where(row => row.Groups["key"].Value != MarkRenderer.NightRow)
            .SelectMany(row => SentenceEnd().Split(Plain(row.Groups["found"].Value)))
            .Where(sentence => sentence.Length >= LongEnough)
            .Distinct(StringComparer.Ordinal),
    ];

    // Each warning of the machine's a page other than the Run page draws: one boxed as a warning is, or what the Run page's list
    // says of a row needing a look.
    public static IEnumerable<string> MachineWarnings(string html, IReadOnlyList<string> needing)
    {
        if (Alert().Match(html) is { Success: true } boxed)
        {
            yield return $"it draws the warning \"{Shortened(Plain(html[boxed.Index..]))}\", and a warning of the machine's stands on the Run page's list alone";
        }

        var text = Visible(html);

        foreach (var said in needing.Where(said => text.Contains(said, StringComparison.Ordinal)))
        {
            yield return $"it draws \"{Shortened(said)}\", which the Run page's list says of what needs a look";
        }
    }

    static string Shortened(string words) => words.Length <= 80 ? words : words[..80].TrimEnd() + "...";

    [GeneratedRegex("<span class=\"" + Cards.PageIndex + "\" data-page-index=\"(?<index>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ToldIndex();

    [GeneratedRegex("data-card=\"" + MarkRenderer.StatusBoardId + "\" data-rows=\"[0-9]+\" data-warns=\"(?<warns>[0-9]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex BoardWarns();

    [GeneratedRegex("<details class=\"sb-row sb-warns\"[^>]*\\bdata-status-row=\"(?<key>[^\"]*)\"[^>]*>.*?<b>(?<found>.*?)</b>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex NeedingRow();

    [GeneratedRegex("(?<=[.])\\s+(?=[A-Z0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();

    [GeneratedRegex("<[a-z]+\\b[^>]*\\brole=\"alert\"", RegexOptions.CultureInvariant)]
    private static partial Regex Alert();
}
