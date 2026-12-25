using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Api.Reading;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Time;
using EquityBrief.Web.Marks;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What Closed trades says of the stocks each account has still to buy, and what Accounts and a stock's own page say is coming up for
// them, over the constructed store at the five moments an order placed on the evening of 4 January can stand in.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
// see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
public partial class FixtureExpectations
{
    // By hand from what the two mornings answered of each order: those the news holds back at each moment, none on an evening, whose
    // next morning is not read yet; and those still to buy, every one to the first morning, all but the three books' that morning
    // was clear for once the night of the 5th is in, and the nine waiting to 21 January once the night of the 6th is.
    static readonly (string Held, string Gone)[] StillToBuyAt =
    [
        ("", ""),
        ("PULA PULB BROB DRIC DIPB IMPA IMPC HEVC QUAA QUAB QUAC", ""),
        ("", "HEVA HEVB IMPB"),
        ("PULA BROB DRIC DIPB DIPC IMPC HEVC QUAB QUAC", "HEVA HEVB IMPB"),
        ("", "HEVA HEVB HEVC IMPA IMPB IMPC QUAA QUAB QUAC DIPA DIPC PULC"),
    ];

    static string OwnAccountOf(NewsOrder order) => StrategyNames.Owning(order.Family) + " own account. ";

    static string StillToBuySays(NewsOrder order, string? heldOn) =>
        order.Monthly
            ? OwnAccountOf(order) + (heldOn is null ? "To buy at the next trading day's open" : "Held back by the news on " + heldOn) + (order.Family == ImprovingRule.Name ? ": " : ", the monthly reshuffle's: ") + order.Ticker + "."
            : OwnAccountOf(order) + "An order placed and waiting, in no trade until it fills: " + order.Ticker + " buys if it falls to $50.00; cancelled if not filled by " + UntilOf(order.Ticker) + " 2027"
                + (heldOn is null ? "." : " (held back by the news on " + heldOn + ").");

    // A line of what is coming up for an order's last day, which is 6 January for a book's and for one waiting ten days.
    static string LastDaySays(NewsOrder order, string? heldOn, string now) =>
        heldOn == UntilOf(order.Ticker) ? $"Nothing is bought: the news holds it back on {heldOn}, its last day Its price now is ${now}"
        : !order.Monthly ? $"Last day of its order to buy at $50.00 Its price now is ${now}"
        : heldOn is null ? $"Buys at the next open if it opens at or under $101.00; its price now is ${now}"
        : $"Nothing is bought on {heldOn}; if its news is clear on 6 Jan, its last day, it buys at the open if it opens at or under $101.00, else at $101.00 that day Its price now is ${now}";

    public partial class OrderNewsPages
    {
        [Fact]
        public Task NoPageSaysAnOrderTheNewsHoldsBackBuysAtTheNextOpen() =>
            AtEachMomentOfTheBooksOrders(async (store, moment, at) =>
            {
                static string Spaced(string markup) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(markup, "<[^>]+>", " ")), "\\s+", " ").Trim();

                var (held, gone) = (StillToBuyAt[moment].Held.Split(' '), StillToBuyAt[moment].Gone.Split(' '));
                var morning = moment switch { 1 => "5 Jan", 3 => "6 Jan", _ => "no morning" };

                string? HeldOn(NewsOrder order) => held.Contains(order.Ticker) ? morning : null;

                string Now(NewsOrder order) => order.Monthly ? "100.00" : moment == 4 ? "55.00" : order.Close.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

                var (closed, accounts) = (await PagesAt(store, "paper/closed", at), await PagesAt(store, "paper/accounts", at.AddMinutes(1)));

                foreach (var (index, universe) in new[] { ("GSPC", 500), ("MID", 400), ("SML", 600) })
                {
                    NewsOrder[] waiting = [.. NewsOrders.Where(order => order.Index == index && !gone.Contains(order.Ticker))];

                    // The constructed evening of the 6th runs no strategy's own step, which ends the three orders whose ten days are over.
                    Assert.Equal(
                        waiting.Select(order => StillToBuySays(order, HeldOn(order))).Order(StringComparer.Ordinal),
                        Regex.Matches(closed[universe], "<p class=\"paper-(?:tobuy|waiting)\".*?</p>", RegexOptions.Singleline).Select(line => TextOf(line.Value))
                            .Where(line => moment != 4 || !new[] { "DIPA", "DIPC", "PULC" }.Any(line.Contains)).Order(StringComparer.Ordinal));

                    // The 6th is within the ten trading days of the night of the 4th and the 5th, and the 21st of the 6th's alone.
                    Assert.Equal(
                        waiting.Where(order => UntilOf(order.Ticker) == (moment == 4 ? "21 Jan" : "6 Jan")).Select(order => $"{order.Ticker} {order.Company} {StrategyNames.Of(order.Family)} {LastDaySays(order, HeldOn(order), Now(order))}").Order(StringComparer.Ordinal),
                        Regex.Matches(accounts[universe], "<div class=\"cg-line\" data-nc-of=\"last-day\".*?</div></div>", RegexOptions.Singleline).Select(line => Spaced(line.Value)).Where(line => !line.StartsWith("P", StringComparison.Ordinal) || line.StartsWith("PUL", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
                }
            });

        [Fact]
        public async Task ABooksOrderWaitsOnItsStrategysPageUntilItBuysOrEndsAndOneTheNewsEndedStandsAmongThoseThatLeft()
        {
            var drawnBefore = string.Empty;

            await AtEachMomentOfTheBooksOrders(async (store, moment, at) =>
            {
                using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates));
                using var client = host.CreateClient();
                var expected = new List<string>();
                var drawn = new List<string>();

                static string In(string page, string list) => Regex.Match(page, $"data-list=\"{list}\".*?(?=data-list=\"|data-card=\"|$)", RegexOptions.Singleline).Value;

                foreach (var order in NewsOrders.Where(order => order.Monthly))
                {
                    var stands = BooksOrdersStand.Single(one => one.Tickers.Split(' ').Contains(order.Ticker)).Stands[moment];
                    var page = await client.GetStringAsync($"/screens/paper/rule/{order.Family}?universe={order.Index switch { "GSPC" => "500", "MID" => "400", _ => "600" }}");
                    var left = Regex.Match(In(page, "left"), $"<li [^>]*data-ticker=\"{order.Ticker}\".*?</li>", RegexOptions.Singleline).Value;
                    var recent = Regex.Match(In(page, "recent"), $"<tr data-ticker=\"{order.Ticker}\" data-kind=\"cancelled\".*?</tr>", RegexOptions.Singleline).Value;

                    expected.Add(stands switch
                    {
                        "bought" => $"{order.Ticker}: open 1, waiting 0. | ",
                        "never bought" => $"{order.Ticker}: open 0, waiting 0. {order.Ticker} not bought: held back by the news on both its mornings. | 6 Jan, {order.Ticker}, Cancelled, the next open, Held back by the news on both its mornings.",
                        _ => $"{order.Ticker}: open 0, waiting 1. | ",
                    });
                    drawn.Add(FormattableString.Invariant($"{order.Ticker}: open {Regex.Count(In(page, "open"), $"<tr data-ticker=\"{order.Ticker}\"")}, waiting {Regex.Count(In(page, "waiting"), $"<tr data-ticker=\"{order.Ticker}\"[^>]* data-state=\"waiting\"")}. {TextOf(left)} | ").Replace(".  |", ". |", StringComparison.Ordinal)
                        + string.Join(", ", Regex.Matches(recent, "<td.*?</td>", RegexOptions.Singleline).Take(5).Select(cell => TextOf(cell.Value))));

                    if (order.Ticker == "QUAB")
                    {
                        // The night's check of what each page draws names the order still drawn as waiting once its account has ended it.
                        IReadOnlyList<PicksProofLine> Named(string page, OrderStatusBook book) => PicksProof.States("MID", [("Quality's page", page)], book);

                        if (moment == 4)
                        {
                            var book = await AccountStates(store, "MID", OrderSecondDay);

                            Assert.Empty(Named(page, book));
                            Assert.EndsWith("Quality's page draws it waiting and the account says not bought", Assert.Single(Named(In(drawnBefore, "waiting"), book)).Words, StringComparison.Ordinal);
                        }

                        drawnBefore = page;
                    }
                }

                Assert.Equal(string.Join('\n', expected), string.Join('\n', drawn));

                // By hand: three books' stocks were bought on the first morning and two on the second, and four on neither; and the S&P 600's
                // dip was held back on the 6th, the last of its ten days.
                Assert.Equal(
                    moment switch { 0 or 1 => ["none", "none", "none"], 2 or 3 => ["1 bought", "2 bought", "none"], _ => new[] { "3 bought", "2 bought, 1 cancelled", "4 cancelled" } },
                    await Task.WhenAll(new[] { 500, 400, 600 }.Select(async universe =>
                        Regex.Match(await client.GetStringAsync(FormattableString.Invariant($"/screens/home?universe={universe}")), "<p class=\"recent-line\"[^>]*>In the last 5 trading days: (.*?)\\. <a") is { Success: true } line ? line.Groups[1].Value : "none")));
            });
        }
    }

    // The same lines drawn alone: an account with one stock buying and one held back names each apart, one whose every stock is held
    // says nothing buys, and the sentence that closes them says what is still to buy without saying when.
    [Fact]
    public void TheStocksAnAccountHasStillToBuyStandApartFromThoseTheNewsHoldsBack()
    {
        static PaperPageView Page(params string[] held) => new([], [], [], [], new PaperNotBought([]), [], null)
        {
            Unbought =
            [
                new PaperAccountUnbought(HeavyweightRule.Name, new PaperNotBought([])) { Waiting = [("HHH", OrderReadNight, [DriftRule.Name])] },
                new PaperAccountUnbought(ImprovingRule.Name, new PaperNotBought([])) { Waiting = [("III", OrderReadNight, []), ("JJJ", OrderReadNight, [])] },
            ],
            OrderNews = (family, ticker, listed) => listed == OrderReadNight ? new OrderNewsSaid(OrderReadDay, held.Contains(family + " " + ticker) ? OrderMorning.HeldState : OrderMorning.ClearState, []) : null,
        };

        static string[] Drawn(PaperPageView page) =>
            [.. Regex.Matches(new MarkRenderer().PaperBought(page, new PaperLink("500", null, false, null, null, null)), "<p class=\"paper-(?:tobuy|unbought)\"([^>]*)>(.*?)</p>", RegexOptions.Singleline).Select(line => line.Groups[1].Value.Trim() + ": " + TextOf(line.Groups[2].Value))];

        Assert.Equal(
            [
                "data-tobuy=\"1\" data-family=\"heavyweight\": Sector heavyweights' own account. To buy at the next trading day's open, the monthly reshuffle's: HHH (Strong earnings' own account already holds it).",
                "data-tobuy=\"2\" data-family=\"improving\": Fundamentals' own account. To buy at the next trading day's open: III, JJJ.",
                "data-unbought=\"0\": Every stock these rules listed was bought or is to buy at the next open.",
            ],
            Drawn(Page()));
        Assert.Equal(
            [
                "data-tobuy=\"0\" data-held-back=\"1\" data-family=\"heavyweight\": Sector heavyweights' own account. Held back by the news on 5 Jan, the monthly reshuffle's: HHH (Strong earnings' own account already holds it).",
                "data-tobuy=\"1\" data-held-back=\"1\" data-family=\"improving\": Fundamentals' own account. To buy at the next trading day's open: JJJ. Held back by the news on 5 Jan: III.",
                "data-unbought=\"0\": Every stock these rules listed was bought or is still to buy.",
            ],
            Drawn(Page("heavyweight HHH", "improving III")));
    }
}
