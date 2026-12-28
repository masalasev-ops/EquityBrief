using System.Net;
using System.Text.RegularExpressions;

using EquityBrief.Core.Families;

using Xunit;

namespace EquityBrief.Tests.Checks;

// An order that buys in a range, in the words of every page that draws it: on the night that places it, once it is bought, once it is over
// and while it waits a second day.
// see: Strong earnings on the S&P 400 and 600 buys every pick in full at the next open inside the range live orders use
public partial class FixtureExpectations
{
    public partial class OrderNewsPages
    {
        // A page as a reader goes through it, each run of words between two marks apart.
        static string PartsOf(string page) =>
            string.Join(
                " | ",
                Regex.Split(Regex.Replace(page, @"<(script|style)\b.*?</\1>", string.Empty, RegexOptions.Singleline), "<[^>]*>")
                    .Select(part => Regex.Replace(WebUtility.HtmlDecode(part), @"\s+", " ").Trim())
                    .Where(part => part.Length > 0));

        // Each of the pages asked says its words, and none says those it is held not to.
        static async Task Says(TemporaryStore store, DateTimeOffset at, (string Page, string Words)[] says, (string Page, string Words)[]? never = null)
        {
            var pages = (await SentAt(store, at, [.. says.Concat(never ?? []).Select(one => one.Page).Distinct(StringComparer.Ordinal)])).ToDictionary(page => page.Key, page => PartsOf(page.Value), StringComparer.Ordinal);

            Assert.All(says, one => Assert.True(pages[one.Page].Contains(one.Words, StringComparison.Ordinal), one.Page + " does not say: " + one.Words));
            Assert.All(never ?? [], one => Assert.False(pages[one.Page].Contains(one.Words, StringComparison.Ordinal), one.Page + " says: " + one.Words));
        }

        // What DRIB and DRIC trade at in a session, every other stock where its order leaves it waiting.
        static void TradedAtThe(TemporaryStore store, DateOnly day, decimal drib, decimal dric) =>
            TradedEach(store, day, ticker => ticker switch { "DRIB" => drib, "DRIC" => dric, _ => NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 55m : 100m });

        // Every row a table holds of a stock listed on the 5th under one name, written again under another: what the old version keeps where
        // its rule picks the stock the new one does on the same night.
        static void ListedByBoth(TemporaryStore store, string table, string name, string ticker)
        {
            var order = BoughtInFull.Single(one => one.Ticker == ticker);
            string[] others = [.. Query(store, $"SELECT name FROM pragma_table_info('{table}');").Where(column => column != name)];
            var columns = string.Join(", ", others);

            store.Execute(
                $"INSERT INTO {table} ({name}, {columns}) SELECT '{Core.Paper.PromotionSwaps.ReplacedName(LiveRuleOf(order), 1)}', {columns} FROM {table} "
                + $"WHERE {name} = '{FromTheFifth(order)}' AND ticker = '{ticker}' AND session_date = '{Day(OrderReadDay)}';");
        }

        static Task<Core.Paper.PaperWorked> WorkedOn(TemporaryStore store, DateOnly night) =>
            Core.Paper.PaperWork.WorkAsync(new Data.PaperReads(store.DatabaseFile), "MID", "S&P 400", false, night, Core.Cards.AccountSettings.Example);

        // What the night's order changes keep of DRIB: which list it stands in, its words and the price kept beside its reason.
        static string[] ChangesOfDrib(TemporaryStore store, DateOnly night) =>
            [.. Query(store, $"SELECT list || '|' || words || '|' || COALESCE(json_extract(row, '$.Price'), 'no price') FROM order_change WHERE session_date = '{Day(night)}' AND ticker = 'DRIB' ORDER BY list, place;")];

        // DRIB closed at $55.00 and buys from $51.00 to $56.00, and DRIC at $49.00 and buys from $45.00 to $50.00. One way DRIB opens at
        // $55.50 and is bought, and DRIC opens at $44.00, under its range, and is over that evening. The other way DRIB opens at $57.00,
        // over its range, waits its second day at $56.00 and is over when it opens at $58.00, and DRIC is bought at $49.50.
        [Fact]
        public async Task AnOrderInItsRangeReadsSoOnEveryPageFromTheNightThatPlacesItUntilItIsBoughtOrOver()
        {
            const string Drift4 = "paper/rule/drift?universe=400", Drift6 = "paper/rule/drift?universe=600";

            using var store = await InFullFromTheFifth();

            await Says(store, InNewYork(OrderReadDay, 17, 30), [(Drift4, "No variant is registered for this rule.")]);
            await InFullListed(store);
            await Says(
                store, InNewYork(OrderReadDay, 21, 30),
                [
                    ("paper/orders?universe=400", "| Buy at the open if at or under | $56.00 | above it, a limit at $56.00 for 2 days; under $51.00, no trade | 178 | at the top | $9,968 |"),
                    ("paper/closed?universe=400", "DRIB | buys at up to $56.00; cancelled if not"),
                    (Drift4, "| Placed | Buys at up to | Shares |"),
                    (Drift4, "| 178 | $55.00 | 1.8% below | $53.00 | none: sells on its time limit | 7 Jan | 2 trading days left |"),
                    (Drift4, "At the open the day after it is picked, where it opens no more than 0.5 typical daily moves above that night's close. If it opens higher, an order waits at that price for 2 days. If it opens more than 2 typical daily moves under the close, it buys nothing."),
                    (Drift4, "Revision 1 goes on trading on paper beside it, and counts in no total."),
                    (OldOnThe400, "| Revision 1 was replaced on 5 Jan 2027. It goes on trading on paper with its own money, so the two can be compared, and it counts in no total. | What it looks for |"),
                    (OldOnThe400, "| 11 trading days left | Had not begun |"),
                    (OldOnThe400, "| How it buys | Waits for the price to fall 2.22 typical daily moves under the close it was picked at, for up to 20 trading days."),
                    ("chart/DRIB?universe=400", "Picked tonight by Strong earnings. Buys at the next open if it opens at or under $56.00. If it opens higher, an order waits at $56.00 for 2 days. If it opens under $51.00, there is no trade. Tonight's close was $55.00."),
                    ("chart/DRIB?universe=400", "Picked by Strong earnings on 5 Jan 2027 and bought at up to $56.00, at the next open, or within 2 days; none under $51.00."),
                    ("chart/DRIB?universe=400", "| The plan, as traded | Buy at up to | $56.00 | at the next open, or within 2 days; none under $51.00 |"),
                    ("run?universe=400", "| Strong earnings | running since | 5 Jan | 0 | 1 | no trades yet |"),
                    ("home?universe=400", "| Latest ideas: 1 stock to buy at Wednesday's open |"),
                    ("home?universe=400", "| Buy at up to | $56.00 |"),
                    ("home?universe=600", "| Latest ideas: 1 stock to buy at Wednesday's open |"),
                    ("tonight?universe=400", "| Strong earnings | Buys at up to $56.00 | last close $55.00 |"),
                    ("tonight?universe=400", "is at or below its buy price of $56.00. | Stop |"),
                    ("tonight?universe=600", "| 1 new pick to buy at tomorrow's open, all from Strong earnings. |"),
                    ("tonight?universe=600", "| DRIC | buys at up to $50.00, at the next open or within 2 days |"),
                ],
                [
                    (Drift4, "| When it sells at a loss | Revision 2: |"),
                    (Drift4, "| When it takes profit | Revision 2: |"),
                    ("chart/DRIB?universe=400", "Why most signals are never bought"),
                    ("run?universe=400", "| not tested yet | V1 ·"),
                ]);

            Assert.Equal(
                [
                    "ended|DRIB, Strong earnings on the S&P 400: cancelled: its revision was replaced on 5 Jan|50",
                    "new|DRIB, Strong earnings on the S&P 400: buy at the next open at or under $56.00, else at $56.00 within 2 days; no trade if it opens under $51.00; 178 shares at $56.00, about $9,968, capped at 10% of the account; risking $534; the count is worked again from the price paid|56",
                ],
                ChangesOfDrib(store, OrderReadDay));

            // The old version is named by its revision everywhere its account is, and where both pick a stock on one night its page says
            // what the new one pays at most.
            var old = (await WorkedOn(store, OrderReadDay)).Views.Single(view => view.Standing == Core.Paper.PaperAccountView.Beside);

            Assert.All([old.Name, old.Version, old.Short], name => Assert.Equal("Revision 1, replaced on 5 Jan 2027", name));

            using (var both = store.Copy())
            {
                ListedByBoth(both, "index_rule_trade", "candidate", "DRIB");
                await Says(both, InNewYork(OrderReadDay, 21, 40), [(OldOnThe400, "| Buys it at up to $56.00 |")]);

                // A pick whose card is not written yet is counted among those bought at the open all the same.
                both.Execute($"DELETE FROM decision_card WHERE ticker = 'DRIB' AND session_date = '{Day(OrderReadDay)}';");
                await Says(both, InNewYork(OrderReadDay, 21, 50), [("tonight?universe=400", "| 1 new pick to buy at tomorrow's open, all from Strong earnings. |")]);
            }

            using var other = store.Copy();

            TradedAtThe(store, OrderSecondDay, 55.5m, 44m);
            await NightWorked(store, OrderSecondDay);

            // Bought in its range it missed no price it waited for, and a trade the old version made too is shared with no variant.
            var worked = await WorkedOn(store, OrderSecondDay);

            Assert.Equal([("DRIB", (decimal?)null)], Core.Paper.WhyTradesLost.Running("MID", worked, Core.Cards.AccountSettings.Example).Where(trade => trade.Family == DriftRule.Name).Select(trade => (trade.Stated.Trade.Ticker, trade.OrderAt)));

            using (var both = store.Copy())
            {
                ListedByBoth(both, "index_rule_trade", "candidate", "DRIB");
                ListedByBoth(both, "trade_fill", "owner", "DRIB");

                var head = (await WorkedOn(both, OrderSecondDay)).Views.Single(view => view is { Family: DriftRule.Name, Head: true });

                Assert.Equal(worked.Views.Single(view => view is { Family: DriftRule.Name, Head: true }).Overlap, head.Overlap);
            }

            await Says(
                store, InNewYork(OrderSecondDay, 21, 30),
                [
                    ("paper/closed?universe=600", "| 1 pick, not bought: opened below its range: | DRIC |"),
                    (Drift6, "| DRIC | 5 Jan | Not bought: opened below its range |"),
                    (Drift6, "| DRIC | Cancelled | $50.00 | Opened below its range. | Strong earnings | Revision 2, running since 5 Jan 2027 |"),
                    (Drift6, "DRIC not bought: opened below its range."),
                    (Drift4, "DRIB bought 6 Jan at $55.50, within its range. Now under Open trades."),
                    (Drift4, "| DRIB | Bought | $55.50 | Within its range. Now under Open trades. |"),
                ]);

            TradedAtThe(other, OrderSecondDay, 57m, 49.5m);
            await NightWorked(other, OrderSecondDay);
            await Says(
                other, InNewYork(OrderSecondDay, 21, 30),
                [
                    ("chart/DRIB?universe=400", "an order waiting: Strong earnings buys it at up to $56.00 by 7 Jan |"),
                    ("home?universe=400", "Each buys only at its buy price or under"),
                    ("home?universe=400", "before trading costs. | Up to $56.00 | 1.8% to fall |"),
                    ("home?universe=400", "Buys at $56.00 or under on 7 Jan, its last day, and nothing is bought if it does not trade there."),
                    ("home?universe=400", "| 1.8% to fall | Buy at up to | $56.00 |"),
                    ("tonight?universe=400", "| Last close | $57.00 | Buy at up to | $56.00 | on 7 Jan, its last day |"),
                    ("tonight?universe=400", "Buys at $56.00 or under on 7 Jan, its last day, and nothing is bought if it does not trade there. Needs to fall 1.8% from its last close of $57.00 to reach its buy price of $56.00. | Stop |"),
                ]);

            TradedAtThe(other, OrderThirdDay, 58m, 49.5m);
            await NightWorked(other, OrderThirdDay);
            await Says(other, InNewYork(OrderThirdDay, 21, 30), [("paper/closed?universe=400", "| 1 pick, not bought: opened above its range: | DRIB |")]);
            Assert.Equal(["ended|DRIB, Strong earnings on the S&P 400: not bought: opened above its range|56"], ChangesOfDrib(other, OrderThirdDay));
        }
    }
}
