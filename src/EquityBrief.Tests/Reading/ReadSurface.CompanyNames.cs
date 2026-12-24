using System.Net;
using System.Text.RegularExpressions;
using EquityBrief.Api.Reading;
using EquityBrief.Tests.Checks;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// read-surface, a company's name on every page as it was filed: one piece draws it, and no page and no line of the pages' source
// draws one any other way.
// see: A company's name and a filer's words are drawn as filed, and never in the reader's words
public partial class ReadSurface
{
    // A name each step of the pages' words would change: "Block" where Paper trading, the Loop and the Ledger read runs of trading
    // days, "MID" in the list every page passes, and a last word no page writes of its own.
    const string FiledName = "Block MID Quorvex, Inc";

    const string FiledShort = "Block MID Quorvex";

    const string OnlyInTheName = "Quorvex";

    // The classes a page gives a company's name.
    const string NameClasses = "co|home-co|held-co|m-co|pp-co|r-co|sp-co|pb-co|wo-co|" + CompanyName.InAHeading;

    static readonly Regex NameElement = new($@"class=\\?""[^""\\]*(?<![\w-])(?:{NameClasses})\\?""[^>]*>(?<holds>[^<]{{0,60}})", RegexOptions.CultureInvariant);

    static readonly Regex Escaping = new(@"\b(?:Escaped|HtmlEncode|Sent|AsWritten)\((?<of>(?:[^()]|\([^()]*\))*)\)", RegexOptions.CultureInvariant);

    static readonly Regex OfACompany = new(@"(?:\b[Cc]ompany(?:\??\.Name)?|\bDistance\??\.Name|\bcompanies)\b(?!\??\.)|\bCompanyWords\.Short\(", RegexOptions.CultureInvariant);

    static readonly Regex BoundToACompany = new(@"(?:\b[Cc]ompany|\bDistance\??\.Name)\s+is\s+\{[^{}]*\}\s+(?<bound>\w+)|\bDistance:\s*\{\s*Name:\s*\{[^{}]*\}\s+(?<bound>\w+)", RegexOptions.CultureInvariant);

    // How far past the line that binds a company's name the same words may write it.
    const int Within = 600;

    // Each place a source draws a company's name itself: an element of a name's class it fills, and a name escaped into its own
    // words, by the company's own word or by the one a line bound to it.
    static string[] NamesDrawnApart(string source)
    {
        var text = SourceStatements.WithoutComments(source);

        return
        [
            .. NameElement.Matches(text).Select(found => found.Groups["holds"].Value),
            .. Escaping.Matches(text).Where(found => OfACompany.IsMatch(found.Groups["of"].Value)).Select(found => found.Value),
            .. BoundToACompany.Matches(text).SelectMany(bound => Regex
                .Matches(text.Substring(bound.Index, Math.Min(Within, text.Length - bound.Index)), $@"\b(?:Escaped|HtmlEncode|Sent|AsWritten)\({Regex.Escape(bound.Groups["bound"].Value)}\)", RegexOptions.CultureInvariant)
                .Select(found => found.Value)),
        ];
    }

    // The pages' own source holds no such place but two: a change's words under a variant, which borrow the class, and the empty
    // row a waiting card keeps where its stock's company is not stored.
    [Fact]
    public void NoLineOfThePagesSourceDrawsACompanysNameButTheOnePiece()
    {
        var sources = Repository.SourceFiles()
            .Where(file => new[] { "EquityBrief.Web", "EquityBrief.Api" }.Any(project => file.Contains(Path.DirectorySeparatorChar + project + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file)))
            .ToArray();

        Assert.True(sources.Length > 250, $"only {sources.Length} sources were read");
        Assert.True(sources.Sum(source => Regex.Count(source.Text, @"\bCompanyName\.(?:Drawn|After)\(")) >= 35, "the one piece is used at fewer places than the pages draw a name");

        Assert.Equal(
            ["MarkRenderer.Paper.cs: {Escaped(variant.Changes ?? variant.Words)}", "MarkRenderer.WaitingCarousel.cs: &#160;"],
            sources.SelectMany(source => NamesDrawnApart(source.Text).Select(place => source.Name + ": " + place)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheReaderOfNamesFindsEachWayALineDrawsOneItself()
    {
        Assert.Equal(["{Escaped(row.Company)}", "Escaped(row.Company)"], NamesDrawnApart("html.Append($\"<td><span class=\\\"co\\\">{Escaped(row.Company)}</span></td>\");"));
        Assert.Equal(["Escaped(company)"], NamesDrawnApart("var line = \"About \" + Escaped(company);"));
        Assert.Equal(["Escaped(CompanyWords.Short(stock.Name))"], NamesDrawnApart("var line = Escaped(CompanyWords.Short(stock.Name));"));
        Assert.Equal(["Escaped(named)"], NamesDrawnApart("var line = entry.Company is { Length: > 0 } named ? \" \" + Escaped(named) : string.Empty;"));
        Assert.Equal(["Escaped(whose)"], NamesDrawnApart("if (cell is { Distance: { Name: { Length: > 0 } whose } }) { html.Append(Escaped(whose)); }"));
        Assert.Equal(["Sent(company.Name)"], NamesDrawnApart("var line = Sent(company.Name);"));

        Assert.Empty(NamesDrawnApart("html.Append(CompanyName.Drawn(row.Company, \"co\")); // <span class=\"co\">{Escaped(row.Company)}</span>"));
        Assert.Empty(NamesDrawnApart("var rest = Escaped(said.Sentence[company.Length..]) + Escaped(company.NamedAs) + Escaped(row.CompanyValue);"));
    }

    // Each place a page draws the name, in its text or in what an element says when it is pointed at, with whether it stands as
    // filed: every word of it as it was stored and, in a page's text, inside an element marked so.
    static IEnumerable<(string Drawn, bool Filed)> PlacesNamed(string html)
    {
        foreach (var piece in Regex.Matches(html, "(?<tag><[^>]*>)(?<text>[^<]*)").Cast<Match>())
        {
            foreach (var (part, filed) in new[] { (piece.Groups["tag"].Value, true), (piece.Groups["text"].Value, Regex.IsMatch(piece.Groups["tag"].Value, "\\sdata-as-filed(?=[\\s=/>])")) })
            {
                var whole = Regex.Count(part, Regex.Escape(FiledShort));

                for (var place = 0; place < Regex.Count(part, OnlyInTheName); place++)
                {
                    yield return (part.Trim(), filed && whole > place);
                }
            }
        }
    }

    // Every company of the constructed night is given the one name, and every page of the site is read: the name stands on it as
    // filed wherever it stands at all, though the pages' own words would have changed two words of it.
    [Fact]
    public async Task EveryPageDrawsACompanysNameAsItWasFiled()
    {
        Assert.Equal("Run of 63 trading days MID Quorvex, Inc", ReaderText.Words(FiledName));
        Assert.Equal("Block S&P 400 Quorvex, Inc", PageWords.Said(FiledName));

        using var store = NamesNight();

        store.Execute($"INSERT OR REPLACE INTO listed_name (ticker, name, read_on, run_id) SELECT DISTINCT ticker, '{FiledName}', '{StatesDay}', 'r' FROM membership;");

        var sweep = await SweepAsync(store);
        var pages = sweep.Pages.Where(page => page.Status == 200).Select(page => (page.Address, Places: PlacesNamed(page.Html).ToArray())).Where(page => page.Places.Length > 0).ToArray();
        var apart = pages.SelectMany(page => page.Places.Where(place => !place.Filed).Select(place => page.Address + ": " + place.Drawn)).ToArray();

        Assert.True(apart.Length == 0, apart.Length + " places draw a company's name in the page's own words:\n" + string.Join("\n", apart.Take(40)));
        Assert.True(pages.Length > 60 && pages.Sum(page => page.Places.Length) > 200, $"{pages.Sum(page => page.Places.Length)} places on {pages.Length} pages");
    }

    // Worked by hand: a stock's page opens on its company's short name as filed, which stays in the heading when the sentence is
    // parted and whose letters count with it, 80 of them standing and 81 found.
    [Fact]
    public void AStockPagesHeadlineDrawsItsCompanyAsFiledAndCountsItInTheHeadingsLength()
    {
        var headline = NameScreen.Headline(FiledName, null, null, new EquityBrief.Core.Filter.MissedGate("trade", "reward", 0.1), null, null);

        Assert.Equal(
            "<section class=\"lead\" data-ticker=\"XYZ\"><h1 class=\"lead-line\" data-written=\"code\"><span class=\"lead-co\" data-as-filed>Block MID Quorvex</span> is one step from qualifying tonight</h1>"
                + "<span class=\"head-more\">A business its quarters do not yet read, in a trend not yet classified.</span></section>",
            Headings.Parted(new MarkRenderer().Lead("XYZ", headline, null)));

        static string Named(int letters) => $"<h2><span class=\"lead-co\" data-as-filed>{new string('N', 40)}</span> {new string('a', letters - 41)}</h2>";

        Assert.Empty(Headings.Past(Named(80)).Pages);
        Assert.Single(Headings.Past(Named(81)).Pages);
        Assert.Equal(Named(81), Headings.Parted(Named(81)));
    }

    // Worked by hand: an order's own line names its stock by the ticker, and the list that draws it gives the company its element
    // beside it.
    [Fact]
    public void AWaitingOrdersLineNamesItsStockAndItsListDrawsTheCompanyAsFiled()
    {
        var order = new WaitingOrderView("pullback", "XYZ", new DateOnly(2026, 10, 20), 48m, new DateOnly(2026, 11, 17), FiledName, 50m);

        Assert.StartsWith("XYZ: buys if it falls to $48.00.", order.Row("Bounce"), StringComparison.Ordinal);
        Assert.DoesNotContain(OnlyInTheName, order.Row("Bounce"), StringComparison.Ordinal);
        Assert.Contains("XYZ</a>, <span data-as-filed>Block MID Quorvex</span>: buys if it falls to $48.00.", WebUtility.HtmlDecode(MarkRenderer.StillWaitingOrders([order], "500")), StringComparison.Ordinal);
    }
}
