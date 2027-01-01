using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using EquityBrief.Worker.Paper;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Reached today with each order's news beneath it: over the constructed store's 23 orders, the price check's own rows and the
// morning's own answers, on all three indexes, during the day and once its night has written it.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public partial class FixtureExpectations
{
    // One check of a day over everything the check itself watches, each stock at the open, low and last price its order is given,
    // quoted a quarter of an hour before.
    static async Task CheckedAt(TemporaryStore store, DateOnly day, TimeOnly slot, Func<NewsOrder, (decimal Open, decimal Low, decimal Last)> traded)
    {
        var at = InNewYork(day, slot.Hour, slot.Minute);
        var clock = FixedClock.At(at, SessionZones.UnitedStates);
        var quotes = new RecordedLows([.. EveryNewsOrder.Select(order => (order.Ticker, Of: traded(order))).Select(one => new DayLow(one.Ticker, at.AddMinutes(-15), one.Of.Low) { Open = one.Of.Open, High = Math.Max(one.Of.Open, one.Of.Last), Last = one.Of.Last })]);

        Assert.Equal(0, await new FillCheck(clock, store.DatabaseFile, quotes, new SilentPhone()).RunAsync(day, slot, await FillCheck.WatchedAsync(clock, store.DatabaseFile, store.Root, day), true, TextWriter.Null));
    }

    // The night's own list of what changed, which says a night has finished writing its accounts.
    static Task ChangesOf(TemporaryStore store, DateOnly day) => new OrderChangesRun(new CallClock(InNewYork(day, 21, 0)), store.DatabaseFile, store.Root, new SilentPhone()).RunAsync(day, word: true, TextWriter.Null);

    // One page of each index at an instant, as it is built or as it is sent.
    static async Task<IReadOnlyDictionary<int, string>> PagesAt(TemporaryStore store, string page, DateTimeOffset at, bool asSent = false)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates), asSent: asSent);
        using var client = host.CreateClient();
        var pages = new Dictionary<int, string>();

        foreach (var index in new[] { 500, 400, 600 })
        {
            pages[index] = await client.GetStringAsync(FormattableString.Invariant($"/screens/{page}?universe={index}"));
        }

        return pages;
    }

    static Task<IReadOnlyDictionary<int, string>> ReachedPages(TemporaryStore store, DateTimeOffset at, bool asSent = false) => PagesAt(store, "reached", at, asSent);

    // Each order a group of the page draws, in every account's section, with the words beneath it.
    static string[] LinesIn(string page, string group) => [.. RowsIn(page, group).Select(row => row.Ticker + ": " + NewsWordsOf(row.News)).Order(StringComparer.Ordinal)];

    // What a line says, its buttons left out, each of which marks a story of the line's own stock or takes that back.
    static string NewsWordsOf(string markup) => TextOf(Regex.Replace(markup, " <button type=\"button\" class=\"ws[^>]* data-press=\"/news/wrong/[A-Z]+\"[^>]*>(?:Wrong story|Take it back)</button>", string.Empty));

    // The button beside a news story of a stock's line, by the address the story stands at.
    internal static string ButtonFor(string ticker, string link) =>
        $" <button type=\"button\" class=\"ws\" data-press=\"/news/wrong/{ticker}\" data-story=\"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(link)))[..16]}\" data-wrong=\"yes\" aria-label=\"Wrong story for {ticker}\">Wrong story</button>";

    static IReadOnlyList<(string Ticker, string Row, string News)> RowsIn(string page, string group) =>
    [
        .. Regex.Matches(page, $"data-group=\"{group}\".*?</table>", RegexOptions.Singleline)
            .SelectMany(table => Regex.Matches(table.Value, "(<tr data-ticker=\"([A-Z]+)\"[^>]*>.*?</tr>)(<tr class=\"rt-news\" data-news-of=\"\\2\">.*?</tr>)?", RegexOptions.Singleline))
            .Select(row => (row.Groups[2].Value, row.Groups[1].Value, row.Groups[3].Value)),
    ];

    static string TextOf(string markup) => WebUtility.HtmlDecode(Regex.Replace(markup, "<[^>]+>", string.Empty));

    // A line under each order stands across every column of its table but the light's.
    static void EachLineFillsItsTable(string page)
    {
        foreach (var table in Regex.Matches(page, "<table class=\"rt\">.*?</table>", RegexOptions.Singleline).Select(match => match.Value))
        {
            var columns = Regex.Count(table, "<th[ >]");

            Assert.All(Regex.Matches(table, "<tr class=\"rt-news\"[^>]*><td></td><td colspan=\"([0-9]+)\">").Select(match => match.Groups[1].Value), across => Assert.Equal(FormattableString.Invariant($"{columns - 1}"), across));
        }
    }

    // The 10 am check of the 5th: every order's stock came down to its price but Pulbrook and Pulcova, two of the weekly orders;
    // two books' stocks opened at $95.00, under the $96.00 their orders buy down to, Impstead clear that morning and Hevbrook held.
    static (decimal Open, decimal Low, decimal Last) OnTheFifth(NewsOrder order) => order.Ticker switch
    {
        "PULB" or "PULC" => (52.00m, 51.50m, 51.60m),
        "IMPB" or "HEVC" => (95.00m, 94.00m, 94.50m),
        _ => order.Monthly || order.Family.Length == 0 ? (100.50m, 99.50m, 99.90m) : (51.00m, 49.50m, 49.80m),
    };

    static readonly (int Index, string Group, string[] Tickers)[] GroupsOfTheFifth =
    [
        (500, "buy", ["BROA", "DIPA", "DRIA", "HEVA", "PARA", "PICA"]),
        (500, "held-back", ["IMPA", "PULA", "QUAA"]),
        (500, "outside", []),
        (500, "not-yet", []),
        (400, "buy", ["DRIB", "HEVB"]),
        (400, "held-back", ["BROB", "DIPB", "QUAB"]),
        (400, "outside", ["IMPB"]),
        (400, "not-yet", ["PULB"]),
        (600, "buy", ["BROC", "DIPC"]),
        (600, "held-back", ["DRIC", "HEVC", "IMPC", "QUAC"]),
        (600, "outside", []),
        (600, "not-yet", ["PULC"]),
    ];

    [Fact]
    public async Task ReachedTodayDrawsEachOrdersNewsBeneathItAndTheBuysTheNewsHeldBackInAGroupOfTheirOwn()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var lines = WholeLines(MorningAnswers, OrderReadDay);

        // A day before any morning's read stops a buy says nothing of the news and holds none back.
        await CheckedAt(store, OrderReadDay, new TimeOnly(10, 0), OnTheFifth);

        var before = await ReachedPages(store, InNewYork(OrderReadDay, 10, 4));

        Assert.All(before.Values, page => Assert.DoesNotContain(OrderNewsLine.Class, page, StringComparison.Ordinal));
        Assert.All(before.Values, page => Assert.DoesNotContain(SinglePageApp.HeldBackTitle, page, StringComparison.Ordinal));
        Assert.Equal(["IMPA", "PULA", "QUAA"], RowsIn(before[500], "buy").Select(row => row.Ticker).Except(GroupsOfTheFifth[0].Tickers).Order(StringComparer.Ordinal));

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        var pages = await ReachedPages(store, InNewYork(OrderReadDay, 10, 5));
        var sent = await ReachedPages(store, InNewYork(OrderReadDay, 10, 6), asSent: true);

        foreach (var (index, group, tickers) in GroupsOfTheFifth)
        {
            // Every order in the group the morning's answer and the day's prices put it in, its line the one the read printed; and
            // the page as it is sent says the same words, a sentence several rows state alike set apart in its place.
            Assert.Equal(tickers.Select(ticker => ticker + ": " + lines[ticker]), LinesIn(pages[index], group));
            Assert.Equal(LinesIn(pages[index], group), LinesIn(sent[index], group).Select(line => line.Replace(" · ", ". ", StringComparison.Ordinal)));
        }

        Assert.All(pages.Values, EachLineFillsItsTable);

        // One held, whole: no price in its fill's place, its reason beneath it, and the story behind it one press away.
        var held = Assert.Single(RowsIn(pages[500], "held-back"), row => row.Ticker == "PULA");

        Assert.Contains("<td class=\"num\" data-filled=\"none\" data-from=\"quote\">Not bought today<small>Buy price $50.00 · day low $49.50 · from the delayed quote</small>", held.Row, StringComparison.Ordinal);
        Assert.Equal(
            "<tr class=\"rt-news\" data-news-of=\"PULA\"><td></td><td colspan=\"6\"><p class=\"order-news\" data-news=\"held\" data-news-day=\"2027-01-05\" data-as-worded>News read from 7 Dec. Held back by the news until 8 Jan. " +
            "<a class=\"news-title\" href=\"https://example.invalid/PULA/2026-12-22-15\" rel=\"noopener\" target=\"_blank\" data-as-filed>&quot;Pulmont cuts its forecast&quot;</a>, example.invalid, 22 Dec" + ButtonFor("PULA", "https://example.invalid/PULA/2026-12-22-15") + ". " + NoCloseBefore + ". " +
            WebUtility.HtmlEncode(MarketSaid("GSPC", OrderReadDay)) + "</p></td></tr>",
            held.News);
        Assert.Contains($"<section class=\"grp warnline\" data-group=\"held-back\"><div class=\"gh\"><i class=\"lamp amber\" style=\"--d:13px\" aria-hidden=\"true\"></i><div><b>{SinglePageApp.HeldBackTitle}</b><span>{SinglePageApp.HeldBackMeaning}</span></div><em>3 stocks</em></div>", WebUtility.HtmlDecode(pages[500]), StringComparison.Ordinal);
        Assert.Equal("clear shown", string.Join(' ', new[] { "HEVA", "PICA" }.Select(ticker => Regex.Match(RowsIn(pages[500], "buy").Single(row => row.Ticker == ticker).News, "data-news=\"([a-z-]+)\"").Groups[1].Value)));

        // The stocks that reached their price are counted with the held ones, a stock that opened under what its order buys at only
        // where the news held it.
        var read = new ReadApi(store.DatabaseFile, FixedClock.At(InNewYork(OrderReadDay, 10, 5), SessionZones.UnitedStates));

        foreach (var (code, count) in new[] { ("GSPC", 9), ("MID", 5), ("SML", 6) })
        {
            var view = await read.ReachedAsync(code, InNewYork(OrderReadDay, 10, 5), NewYork);

            Assert.Equal(count, view.Reached);
            Assert.Contains(FormattableString.Invariant($"</i>{count} stocks reached their price today."), SinglePageApp.HomeReachedLine(view, Universes.ByCode(code)!), StringComparison.Ordinal);
        }
    }

    // The same day with every stock flat, the price strategies' at $49.00 and the books' at $100.00, so each strategy's order's price
    // came, and its night: each strategy's own record bought all 21. The trained partner's stock stood at $104.00.
    [Fact]
    public async Task OnceItsNightHasWrittenTheDayABuyTheNewsHeldBackSaysItStillWaits()
    {
        using var store = await TradedOrderStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var held = MorningAnswers.Where(answer => answer.State == "held").Select(answer => answer.Ticker).ToHashSet(StringComparer.Ordinal);

        await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);
        await CheckedAt(store, OrderReadDay, new TimeOnly(10, 0), order => order.Ticker == "PARA" ? (104m, 104m, 104m) : order.Monthly || order.Family.Length == 0 ? (100m, 100m, 100m) : (49m, 49m, 49m));
        AllBoughtOnTheFifth(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);
        await ChangesOf(store, OrderReadDay);

        var pages = await ReachedPages(store, InNewYork(OrderReadDay, 21, 30));

        static string RecordedIn(string row) => TextOf(Regex.Match(row, "<td class=\"rt-rec\".*?</td>", RegexOptions.Singleline).Value);

        // An order at $50.00 risks its $3.00 on the 200 shares a tenth of $100,000 buys, or on the 204 it buys at $49.00; a book's is
        // one of 22 equal parts, 45 shares, at the $101.00 it may pay or the $100.00 it paid.
        Assert.Equal(
            EachOrder(order => held.Contains(order.Ticker)
                ? "Not bought: held back by the news, still waiting: " + (order.Monthly ? "45 shares, $4,545" : "200 shares, $10,000, risking $600")
                : order.Monthly ? "Bought at $100.00: 45 shares, $4,500" : "Bought at $49.00: 204 shares, $9,996, risking $612"),
            pages.Values.SelectMany(page => new[] { "buy", "held-back" }.SelectMany(group => RowsIn(page, group))).Where(row => row.Ticker is not ("PICA" or "PARA")).Select(row => row.Ticker + " " + RecordedIn(row.Row)).Order(StringComparer.Ordinal));
        Assert.Equal(held.Order(StringComparer.Ordinal), pages.Values.SelectMany(page => RowsIn(page, "held-back")).Select(row => row.Ticker).Order(StringComparer.Ordinal));

        foreach (var page in pages.Values)
        {
            // The checks and the account agree on every row, and no held one says what an order would have filled at.
            Assert.DoesNotContain("data-differs", page, StringComparison.Ordinal);
            Assert.All(RowsIn(page, "held-back"), row => Assert.Contains("data-filled=\"none\" data-from=\"bar\">Not bought that day<small>", row.Row, StringComparison.Ordinal));
            Assert.All(RowsIn(page, "held-back"), row => Assert.Contains("data-state=\"waiting\"", row.Row, StringComparison.Ordinal));
            EachLineFillsItsTable(page);
        }

        // Nothing the morning said of an order moves once the night is written.
        Assert.Equal(
            Traded(MorningAnswers).Select(answer => answer.Ticker + ": " + WholeLine(answer.Ticker, answer.Line)).Order(StringComparer.Ordinal),
            pages.Values.SelectMany(page => new[] { "buy", "held-back", "not-yet" }.SelectMany(group => LinesIn(page, group))).Order(StringComparer.Ordinal));
    }

    // A story's title is its writer's words on a page whose own words are put into the reader's, whether its address is on file or
    // not, and a title a feed sent part escaped is escaped once.
    [Fact]
    public void AStorysTitleIsDrawnAsItsWriterWroteItInALineWhosePagesOwnWordsAreRead()
    {
        const string Title = "\"Drift &amp; a <b>pullback</b> setup: AT&T cut to 5.10\"";

        OrderNewsSaid Said(string? link) => new(OrderReadDay, OrderMorning.HeldState, [new LinePart("A drift setup <said> "), new LinePart(Title, link, Title: true), new LinePart(", example.invalid")]);

        const string Kept = "&quot;Drift &amp; a &lt;b&gt;pullback&lt;/b&gt; setup: AT&amp;T cut to 5.10&quot;";

        var linked = OrderNewsLine.Drawn(Said("https://example.invalid/a?b=1&amp;c=2"));
        var bare = OrderNewsLine.Drawn(Said(null), "span");

        Assert.Equal("<p class=\"order-news\" data-news=\"held\" data-news-day=\"2027-01-05\" data-as-worded>A drift setup &lt;said&gt; <a class=\"news-title\" href=\"https://example.invalid/a?b=1&amp;c=2\" rel=\"noopener\" target=\"_blank\" data-as-filed>" + Kept + "</a>, example.invalid</p>", linked);
        Assert.Equal("<span class=\"order-news\" data-news=\"held\" data-news-day=\"2027-01-05\" data-as-worded>A drift setup &lt;said&gt; <span data-as-filed>" + Kept + "</span>, example.invalid</span>", bare);

        foreach (var sent in new[] { PageWords.Sent(linked), PageWords.Sent(bare) })
        {
            Assert.Contains(Kept, sent, StringComparison.Ordinal);
            Assert.DoesNotContain("A drift setup", sent, StringComparison.Ordinal);
        }
    }

    // Every phrase an order's line can say, and a reason the operator gave, read the same on a page whose words are put into the
    // reader's as on one whose words are not.
    [Fact]
    public void AnOrdersNewsLineSaysTheSameWordsOnEveryPageThatDrawsIt()
    {
        string[] phrases =
        [
            .. typeof(OrderNewsWords).GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.IsLiteral && field.FieldType == typeof(string)).Select(field => (string)field.GetRawConstantValue()!),
            OrderNewsWords.OnYourWordWords + "its book of orders held at the gate",
        ];

        Assert.InRange(phrases.Length, 11, int.MaxValue);
        Assert.Contains(phrases, phrase => ReaderText.Words(phrase) != phrase);
        Assert.All(phrases, phrase =>
        {
            var line = OrderNewsLine.Drawn(new OrderNewsSaid(OrderReadDay, OrderMorning.HeldState, [new LinePart(phrase)]));

            Assert.Equal((line, line), (ReaderText.Page(line), ReaderText.Revisions(line)));
        });
    }
}
