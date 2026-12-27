using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Paper;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// Every result of a test over past years held to the run that worked it: no page draws an old one, and on the Improvement loop's
// pages, on Accounts and on a strategy's own page none stands without naming its run. Beside them, each figure of a strategy's
// account against its index's fund held to the name of what it compares.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
// see: Each comparison with a fund is named for what it compares
public static partial class SiteSweep
{
    public const int OldResultAssertions = 4;

    public const int FundNameAssertions = 2;

    // The stored rows a page draws that are of no test over past years: the review of trades bought on paper, and the ideas typed.
    public static IReadOnlyList<string> RowsOfNoTest { get; } = [StoredFigures.Review, StoredFigures.Ideas];

    // And where a strategy's losers gather among its own trades since the rules restarted, beside the same over the past years; and what
    // each way of selling would have made of the AI stock picker's own ended trades, which are of no past year.
    static bool ItsOwnTrades(Match sign) =>
        (sign.Groups["table"].Value, sign.Groups["rest"].Value.Split('|')) is (StoredFigures.Failure, [_, _, _, "live", ..]) or (StoredFigures.StopDay, [_, _, StopVariants.Picker, ..]);

    // The cards that draw nothing but such results and carry none of the signs a result is known by, each naming its run on it
    // wherever it is not empty.
    public static IReadOnlyList<string> TestCards { get; } =
        ["loop-headline", "loop-years", "loop-ranges", "loop-pullbacks", "paper-sums-account", "paper-sums-years", "paper-sums-sources"];

    static readonly string[] TestPages = [SinglePageApp.LoopRoute, SinglePageApp.PaperAccountsRoute, SinglePageApp.PaperRuleRoute];

    static readonly (string Figure, string Name, string Brief)[] FundNames =
    [
        (SameFigures.StocksAgainst, PaperStatement.StocksAgainstWords, PaperStatement.StocksAgainstWords),
        (SameFigures.AccountAgainst, PaperStatement.AccountAgainstWords, PaperStatement.AccountAgainstShort),
    ];

    // An element that names the runs of the results it draws, from its opening to its end.
    sealed record Tested(int From, int To, PastResult Past);

    public static IReadOnlyList<string> OldResultFaults(string address, string html)
    {
        var tested = TestedIn(html);
        List<string> faults =
        [
            .. tested.Where(one => one.Past.IsOld)
                .Select(one => $"an old result{In(html, html.IndexOf('>', one.From))} is still drawn: {string.Join(" and ", one.Past.Strategies.Select(StrategyNames.Of))}, worked by {string.Join(" and ", one.Past.Runs)}")
                .Distinct(StringComparer.Ordinal),
        ];

        if (!TestPages.Any(route => address.StartsWith(route, StringComparison.Ordinal)))
        {
            return faults;
        }

        var unnamed = new List<string>();

        foreach (Match sign in TestSign().Matches(html))
        {
            // A row a page names and draws no figure of holds no result.
            if (RowsOfNoTest.Contains(sign.Groups["table"].Value)
                || ItsOwnTrades(sign)
                || (sign.Groups["figures"] is { Success: true, Value: var figures } && figures.Split(';').All(one => one.EndsWith("=" + StoredFigures.None, StringComparison.Ordinal))))
            {
                continue;
            }

            Tested[] naming = [.. tested.Where(one => one.From <= sign.Index && sign.Index < one.To)];

            if (naming.Length == 0)
            {
                unnamed.Add(In(html, sign.Index));
            }
            else if (sign.Groups["run"] is { Success: true, Value: var run } && !naming.Any(one => one.Past.Runs.Contains(run)))
            {
                faults.Add($"a figure of the run {run}{In(html, sign.Index)} stands under another run's name");
            }
        }

        faults.AddRange(unnamed.GroupBy(place => place, StringComparer.Ordinal)
            .Select(place => $"{Whole(place.Count())} of a past test's figures{place.Key} name no run, so nothing says whether they are old"));

        foreach (Match card in CardMark().Matches(html))
        {
            if (TestCards.Contains(card.Groups["card"].Value) && html[card.Index..EndOf(html, card)] is var drawn && !RanMark().IsMatch(drawn) && !NothingDrawn().IsMatch(drawn))
            {
                faults.Add($"the past test{In(html, card.Index + card.Length)} names no run, so nothing says whether it is old");
            }
        }

        return faults;
    }

    static IReadOnlyList<Tested> TestedIn(string html) =>
    [
        .. RanMark().Matches(html)
            .Select(mark => (Mark: mark, Past: PastResult.Read(mark.Groups["ran"].Value, mark.Groups["of"].Value)))
            .Where(one => one.Past is not null)
            .Select(one => new Tested(one.Mark.Index, EndOf(html, one.Mark), one.Past!)),
    ];

    // A figure set against a fund that does not stand under the name of what it compares: the label its cell carries for a narrow
    // screen and its table's heading, or its tile's words. And a heading, a label or a tile that sets one against a fund and says
    // neither of the two.
    public static IReadOnlyList<string> FundNameFaults(string html)
    {
        var faults = new List<string>();
        var marks = AgainstMark().Matches(html);

        foreach (Match mark in marks)
        {
            var (_, name, brief) = FundNames.First(one => one.Figure == mark.Groups["figure"].Value);
            var whose = mark.Groups["strategy"].Value is SameFigures.Together ? "the strategies together" : StrategyNames.Of(mark.Groups["strategy"].Value);

            if (!UnderItsName(html, mark.Index, name, brief))
            {
                faults.Add($"{whose}: {Plain(html[mark.Index..EndOf(html, mark)])} against the fund stands without its name, \"{name}\"");
            }
        }

        if (marks.Count > 0)
        {
            string[] said =
            [
                .. HeadingMark().Matches(html).Select(head => Plain(html[head.Index..EndOf(html, head)])),
                .. LabelMark().Matches(html).Select(label => WebUtility.HtmlDecode(label.Groups["label"].Value)),
                .. TileMark().Matches(html).Select(tile => Plain(html[tile.Index..EndOf(html, tile)])),
            ];

            faults.AddRange(said.Distinct(StringComparer.Ordinal)
                .Where(words => AgainstAFund().IsMatch(words) && !FundNames.Any(one => words.Contains(one.Name, StringComparison.Ordinal) || words.Contains(one.Brief, StringComparison.Ordinal)))
                .Select(words => $"\"{words}\" does not say whether it is the stocks or the whole account it sets against the fund"));
        }

        return faults;
    }

    static bool UnderItsName(string html, int at, string name, string brief)
    {
        if (html.LastIndexOf("<td", at, StringComparison.Ordinal) is var cell and >= 0 && cell > html.LastIndexOf("</td>", at, StringComparison.Ordinal))
        {
            var table = html.LastIndexOf("<table", at, StringComparison.Ordinal);
            var heads = table < 0 ? -1 : html.IndexOf("</thead>", table, StringComparison.Ordinal);

            return (Attribute(html[cell..html.IndexOf('>', cell)], "data-h") ?? name) == name
                && heads >= 0 && heads < at && Plain(html[table..heads]).Contains(brief, StringComparison.Ordinal);
        }

        return html.LastIndexOf("<div data-tile=", at, StringComparison.Ordinal) is var tile and >= 0
            && Opening().Match(html, tile) is { Success: true } opened
            && EndOf(html, opened) is var end && end > at
            && Plain(html[tile..end]).Contains(name, StringComparison.Ordinal);
    }

    // Where an element ends, its own closing tag counted in.
    static int EndOf(string html, Match opening)
    {
        var (tag, from) = (opening.Groups["tag"].Value, opening.Index + opening.Length);

        return Math.Min(html.Length, from + FiguresProof.Inside(html, tag, from).Length + $"</{tag}>".Length);
    }

    // The card a place of the page stands in, by its title.
    static string In(string html, int at)
    {
        var card = html.LastIndexOf(" data-card=\"", Math.Max(0, at - 1), StringComparison.Ordinal);
        var title = card < 0 ? -1 : html.IndexOf("<h2>", card, StringComparison.Ordinal);
        var end = title < 0 ? -1 : html.IndexOf("</h2>", title, StringComparison.Ordinal);

        return end < 0 ? string.Empty : $" in \"{Plain(html[title..end])}\"";
    }

    [GeneratedRegex("<(?<tag>[a-z][a-z0-9]*)\\b[^<>]*\\s" + PastResult.RanName + "=\"(?<ran>[^\"]*)\"\\s" + PastResult.OfName + "=\"(?<of>[^\"]*)\"[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex RanMark();

    // What only a past test's result is drawn with: a stored row of one, with the run its name holds where it holds one, a chance
    // of luck, and the word a test gave its strategy.
    [GeneratedRegex("\\sdata-stored=\"(?<table>[^\"|]*)(?:\\|(?<run>[^\"|]*\\d{8}T\\d{6}[^\"|]*))?(?<rest>[^\"]*)\" data-figures=\"(?<figures>[^\"]*)\"|\\sdata-chance=\"(?!none\")|class=\"st-verdict\" data-verdict=\"(?!" + RuleVerdict.NotTested + "\")", RegexOptions.CultureInvariant)]
    private static partial Regex TestSign();

    [GeneratedRegex("<(?<tag>section)\\b[^<>]*\\sdata-card=\"(?<card>[^\"]*)\"[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex CardMark();

    [GeneratedRegex("<p class=\"(?:empty|degraded)", RegexOptions.CultureInvariant)]
    private static partial Regex NothingDrawn();

    [GeneratedRegex("\\G\\s*<(?<tag>[a-z][a-z0-9]*)\\b[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Opening();

    [GeneratedRegex("<(?<tag>span)\\s" + SameFigures.Mark + "=\"[^\" ]+ (?<strategy>[^\" ]+) (?<figure>" + SameFigures.StocksAgainst + "|" + SameFigures.AccountAgainst + ")\">", RegexOptions.CultureInvariant)]
    private static partial Regex AgainstMark();

    [GeneratedRegex("<(?<tag>th)\\b[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingMark();

    [GeneratedRegex("\\sdata-h=\"(?<label>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex LabelMark();

    [GeneratedRegex("<(?<tag>div)\\s[^<>]*\\bdata-tile=\"[^\"]*\"[^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex TileMark();

    [GeneratedRegex("\\bagainst (?:(?:the|its|their)(?: index's)? fund|SPY|IJH|IJR)\\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AgainstAFund();
}
