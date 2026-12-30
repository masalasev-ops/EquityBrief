using System.Buffers;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// An explanation the cards of a list share, said once: whole at the top of the list, and at each card a few words that open the
// same explanation beside them on a hover, a focus or a tap. It is put there as the page is sent, so a card drawn alone still says
// it in full, and one list here names every explanation with the words its cards keep. A fact of one stock that many cards state
// alike is no explanation: it stays on its card and reads as a label, with no full stop.
// see: A repeated explanation is said once and a grouped row opens to every row it holds
public static partial class Explained
{
    // What marks the few words a card keeps, which are no sentence of the page's.
    public const string AtMark = "data-explains";

    // From how many cards on an explanation is said at the top.
    public const int Cards = 2;

    const string Id = "said-";

    // The words over a list's explanations.
    public const string Heading = "What these cards share";

    // An explanation: the words a card keeps, where "{0}" is the first figure it holds; how it opens, in the page's words; and how
    // many sentences it runs to.
    // "And" is what the top says after them, where the page's own words point at their card and explain nothing alone.
    public sealed record Explanation(string Keeps, string Opens, int Sentences = 1, string? And = null);

    public static IReadOnlyList<Explanation> Explanations { get; } =
    [
        // How a plan tends to end.
        new("What at random means", "At random: each day the stock moves up or down by its usual amount", 2),
        new("Ran out of time, {0} days", "Ran out of time means still open after"),
        new("Not its own plan's odds", "These odds are for the plan named over them, not for this pick's own"),
        new("This pick has not closed yet", "This pick has not closed yet; what it comes to stands here"),
        new("No order on this pick", "Its strategy's account placed no order on this pick"),
        new("Not recorded yet", "What became of this pick is not recorded yet"),
        new("Matched on {0} readings", "Matched on "),
        new("No odds for this card", "No odds for this card: "),
        new("No better or worse than its strategy's usual", "That range holds the strategy's usual"),
        new("Told apart from its strategy's record", "That range leaves out the strategy's usual"),
        new("No score ranks it yet", "The score fitted to past cases by code has not passed its test"),
        new("Why these figures are optimistic", "Its settings were chosen on these same years"),
        new("No record yet", "No record yet: the strategy's record is drawn once"),

        // How a plan buys, is sized and sells.
        new("If it rises instead", "If it rises from here, there is no trade."),
        new("If it never gets there", "If it never gets there, nothing is bought."),
        new("No test result yet", "This kind of pick has no test result to go by yet."),
        new("Sized on the example account", "Sized on the example account of"),
        new("Started with the example's money", "Each strategy's account starts with the example's"),
        new("Held to its limit on one stock", "Fewer shares than its risk a trade allows"),
        .. StrategyNames.All.Select(one => new Explanation("Sold by these exits alone", $"This is {StrategyNames.Owning(one.Key)} own plan, and its trade is sold by these exits alone.")),
        new("The other way in", "The entry and exit plan on the stock's full page is another way in"),
        new("The other way in", "The entry and exit plan below it is another way in"),
        new("The other way in", "No entry and exit plan is worked for the "),
        new("How this plan is worked", "Worked from the stock's own support and resistance levels: it buys"),
        new("Where its holdings are", "Its account's holdings and how it is reshuffled are on"),
        new("Sold by its own exits", "It is sold by its own exits from here."),
        new("Sold by its own exits", "It is sold by its own exits; nothing buys it again"),
        new("Sold by its own exits", "It is sold by its strategy's own exits."),
        new("When it buys", "Bought at the next open, inside its price range."),
        new("When it sells", "It sells at the close of a day that closes under its stop, or at its take profit", 2),
        new("When it sells", "It sells at the next open after a close under its stop, or at or above its take profit", 2),
        new("When it sells", "No price is set in advance: it sells when "),
        new("No stored card", "Its night stored no card for it"),
        new("How to record it", "Record it here, and each night follows your trade", 2),

        // What a strategy looks for, and what its part of the page holds.
        new("What Bounce in an uptrend looks for", "A strong stock dips to a price where it has bounced before."),
        new("What Strong earnings looks for", "A stock jumps after beating earnings."),
        new("Why it can keep rising", "Stocks like this often keep rising for a few weeks."),
        new("What Breakout looks for", "A stock breaks above its recent high on heavy volume."),
        new("What Short-term dip looks for", "A rising stock falls hard for a few days; bought for the bounce."),
        new("When it buys and sells", "Bought at the next open, it is sold at the next open after "),
        new("What Sector heavyweights holds", "Holds the biggest companies beating their sector; reshuffled monthly."),
        new("What Quality at a fair price holds", "Holds companies with strong fundamentals at a fair price; reshuffled monthly."),
        new("Why most signals are never bought", "It is bought only if it pulls back to the buy price within"),
        new("Why it was chosen", "Chosen at the reshuffle: a strong business at a price below its own usual one."),
        new("What its filing must do", "Bought only if its filing lifts it to at least"),
        new("How the steps work", "Each step keeps only the stocks that passed the step above it."),
        new("What a variant is", "Each runs every night beside the revision running now", 2),
        new("Kept as a record only", "It is followed each night from what the rule stored"),
        new("What forming means", "Each passed every step of this strategy but one tonight"),
        new("Where its record is", "No record is drawn here tonight: a pick's card states"),
        new("Where its record is", "Its record over past years has no new results yet.", 2),
        new("Not tested yet", "It has not been tested yet, so its picks count toward nothing"),
        new("How this index's rules differ", "Unlike the S&P 500's rules, a stock is read only at"),

        // What could go wrong, and the checks beside it.
        new("Advice only", "These advise and never remove a pick."),
        new("Why it matters", "Market-wide moves are common on these days."),
        new("One may still come", "An ex-dividend date inside the trade is not ruled out."),
        new("How to read the bars", "Each bar is where the stock ranks among", 2),
        new("What a report can do", "Reports can move a stock past its stop in a day."),
        new("Why this figure reads high", "The buy price and stop were set partly from these same years"),

        // The AI stock picker's cards.
        new("How to read the bars", "Each bar: where the stock sits among", 2),
        new("What the prices are worked from", "The prices are worked from the last close until it is bought"),
        new("What the prices are worked from", "The prices are worked from the price it paid."),
        new("Who set them", "The AI chose how long to hold and how to sell, from a fixed menu.", 2),
        new("If it falls before half has sold", "A close under it sells everything it still holds"),
        new("Why it is skipped", "That's already below its stop, so the idea has failed."),
        new("Measured on its own", "Measured on its own below.", And: "Each pick is followed to its own exit whether or not its account bought it, and its card says what that came to."),

        // Paper trading's orders and the day's stocks.
        new("When it fills", "Each fills only if the price comes down to it, or for a ranged buy"),
        new("Cancel it at your broker", "Cancel the order at your broker.", 2),
        new("Cancel it at your broker", "Cancel the order at your broker."),
        new("Its revision was replaced", "The rule's revision that placed it was replaced on "),
        new("When this account sells", "This account sells at the next open after a close past the stop", 2),
        new("When this account sells", "This account sells at the close of the day that closes past", 2),
        new("When the account sells", "The account sells only after a close below it, at the next open"),
        new("When the account sells", "The account sells only after a close at or above it, at the next open"),

        // What a page says before its first night or its first run.
        new("How these figures are made", "These figures are worked out by a job of their own outside the night"),
        new("When it starts", "Its first picks come from "),
        new("Not read that night", "The night did not read this strategy."),

        // The Improvement loop.
        new("Same stocks, another order", "The same stocks still qualify."),
        new("How its test years were run", "No setting had enough trades and enough good years behind it"),
        new("What this counts", "This test counts trades your paper accounts would refuse"),
        new("Why it has no variants here", "Its index's rule reads other gates beside the price checks' dials"),
        new("How often it finds one", "It finds a difference that size four times in five"),
        new("Which revision was tested", "The test measured revision ", 2),
        new("No way of selling is chosen yet", "No way of selling is chosen yet: the long test has not been followed."),
        new("What this history is", "No long history: these are its own ended trades since its first night"),
        new("What this record is", "It is a record kept beside the account, not a variant"),
        new("Every year mostly survivors", "Every year mostly survivors: "),

        // The AI judge's review, each week under its own fold.
        new("When a pattern counts", "No failure pattern counts yet in the "),
        new("How the tenths are read", "Each reading is placed in tenths among the index's stocks that night", 2),
        new("What this table holds", "Each fact the picker named as deciding a pick"),
        new("No rule of its own yet", "The picker has no version running on a rule of its own"),
        new("When the judge asks", "Nothing this week: it asks only on a reading"),

        // The Run page.
        new("Its task in the scheduler", "Its task in the computer's scheduler is EquityBrief fill check, which starts"),
        new("What the press does", "Press it once you have switched the task off yourself.", 3),
        new("Where this test stands", "Monitoring, not the verdict: no case has had its whole outcome window"),
        new("Reported here and tested nowhere", "Reported and tested nowhere: no design effect yet"),
    ];

    // The words each fact a card states is known by, in the page's words. Such a sentence says one stock's, one strategy's or one
    // day's own figure, so it is drawn where it stood and as a label.
    public static IReadOnlyList<string> Facts { get; } =
    [
        // A plan's odds, its prices and its days.
        "Past cases like it reached the take-profit", "Past cases like it were stopped", "On average, past cases like it made", "A move of this size usually takes this stock about",
        "past cases most like this one under this strategy", "Past cases most like this one: of the", "Too few past cases like this one to count",
        "This pick's order ended without a buy", "Random picks, 100 of", "No past holdings of this strategy are stored", "Past orders this far away with this long left", "Too few past orders to say how often they filled", "no new results yet",
        "It is worth taking if it reaches its", "the whole position, bought at once", "The whole position is at risk", "trading days are left", "rading day is left",
        "Cancelled if not filled by", "The give-up price stays where it is", "The give-up price rises as the stock climbs", "it is near its highs for the past year", ", picks like this were ",

        // How it sells.
        "Otherwise sell at the close", "Sold at the next day's open", "Sell at its last close as a member", "Kept through every reshuffle", "Kept while it leads its sector",
        "Its stop is set when it is bought", "Its take profit is set with its stop", "Sells when it closes under its 200-day average", "Sells when a monthly reshuffle drops it",
        "Take-profit added at the rules restart", "uys and sells by the plan the test of its buy and sell points chose", "Sells at the take-profit during the day", "Sells at its stop during the day",

        // What its strategy's record and settings are.
        "and on average it made about", "and on average each returned", "A trade was usually over in", "more for every $1 risked, over", "less for every $1 risked, over", "The strategy's settings: ", "Its settings were fixed on", "Its settings were chosen on the years from",
        "Beside it, the same rule replayed", "Followed forward from", "started running on", "Since then it has finished", "Its trades are on Paper trading", "Its strategy's record: ", "Its rule, ", ", this account made ", ", this account lost ", "Chosen at the reshuffle as one of the largest companies leading", "'s record is above", "finished trades its record needs",

        // What its checks and its dates say.
        "The rule's checks at tonight's close", "The rule's checks on the night of", "The market check", "Price and trading high enough: ", "In a long uptrend: ", "In a strong enough uptrend: ",
        "A sharp drop: ", "Dipped to a bounce price: ", "Turned back up: ", "No report too close: ", "No Fed rate decision or inflation report", "No ex-dividend date inside the trade",
        "No ex-dividend date is declared for the days", "held no ex-dividend date for it", "has passed, and this card holds no later", "The next date isn't announced yet", "Reported on ", "Reported in its last few trading days: ", "over its last four quarters", "cover cannot be read from fewer than", "of your open trades are in",
        "Its price is cheaper than in", "Its price over earnings is not read", "Market and sector", "results release of", "comes first in its own order", " rules tonight.",

        // What a stock's new filing changed, and where that leaves it.
        "over the last four quarters turned positive", "It now brings in more cash than it reports as profit", "Return on assets rose", "Its long-term debt fell", "Current assets cover more of", "It issued no new shares beyond", "Gross margin widened", "Sales rose against its assets", "It no longer shows ",
        "Its sales are still slowing too", "but its sales are still slowing", "but its sales growth could not be read", "Too few of its checks could be read", "of the checks that apply, here ", "It falls short of the bar", "Its new filing ", "Its filing of ", "Chosen because its newest filing passes", "it holds one trade a stock", "It holds one trade a stock",

        // Where an order or a trade stands.
        "Reached its price on", "Nothing was bought, and the order waits no longer", "and that trade is still open, so paper trading", "Held since", "Buys at the next open", "Next reshuffle", "Chosen tonight; bought ", "Placed ",
        "Not bought: ", "Not bought on ", "Still waiting for its price", "placed its order on", "No price to buy at from its levels", "No buy tonight: ", "No picks: the market check", "No picks tonight", "No stock got past the first step",
        "The account had no cash left for it", "Buy orders to put in before the open", "Bought during the trading day", "The day's low came down to the buy price", "An order placed before the open would have filled",
        "Fell under its stop during the day", "and the night's run sold it", "Buy orders you may have placed earlier", "Cancel them at your broker", "its revision was replaced on ",

        // What was read of an order's news before it could buy.
        "News read from ", "Nothing bad found, read at", "Its company has agreed to be bought out, ", "Bad company news", "typical days' moves on its own news", "It stops buys ", "News not settled yet: ", "Results due ", "Results expected about", "Fell with its industry or the market", "An analyst cut its rating: ", "It stops no buy",
        "No SEC filings on file", "No results date on file", "It does not stop the AI stock picker", "Market, for information only: ", "Market: the prices of ", "News to be read at", "News not read", "Nothing is bought: the news holds it back on", "eld back by the news",
        "% up since", "% down since", "The stock is level since", "The stock has not traded since", "he stock has held its price since", "he stock had held its price by then", "How the stock has traded since", "stops buys for all of its ", "Can buy again from ", " has not got worse", "The stock has traded a full session since", "Bad industry news: ", "Industry news that stops no buy: ", "Nothing else bad found, read at", "Its industry's news could not be read",

        // What the AI stock picker's cards state of a stock.
        "Not bought in your account: ", "as your local model wrote it", "It saw: ", "No name, ticker or date", "Code worked it; no model was asked", "Statistics only, no AI scored it", "picks closed, each measured on its own", "In version 2's own account",
        "Sales grew on a year before", "Sales fell on a year before", "Its operating margin", "Its gross margin", "Its return on assets", "ts 200-day average.", "ts 50-day average.", "Ahead of its sector over", "Behind its sector over",
        "over the year to a month ago", "Analysts raised their estimates", "Analysts cut their estimates", "We tested this kind of pick on",

        // What a test of the Improvement loop came to.
        "Proposed, run on all finished data", "The chance it is luck", "Could this be luck: ", "it needed odds under", "needs about 1 in ", "It reads ", " rule at ", "Stability: better in", "largest results by size left out", "detects a difference of about", "The count: ", "had enough finished cases", "it had never seen chose",
        "Left out, as your paper accounts would refuse them", "The score weighs most", "The only difference is which ones get bought first", "fifth are skipped", "fifths are skipped", "Loosen the strategy's other steps", "Take more or fewer picks",
        "No full year kept", "No change was tested", "Chose no change on the years", "Fell short", "Made nothing over the easy alternative", "Passed the early years", "the traded plan from 2019", "The chance its result is luck", "Cleared the bar: ",
        " buy and sell points: ", " searched over the long history: ", "Bought at the next open, a stop", "typical daily moves under the close, waiting", "Waits for next week's tests", "the researcher reads",
        "no trade has ended yet", "not tested yet", "Chosen by its own years", "Chosen by its index's rules together", "Sells at its stop at the ", "Adds a stop that follows the highest price", "met the stop and the take-profit on one day", "No long test: ", "Worked out on", "None written by a night", "Worked by the monthly run", "which the statistics ranked", " each night, only where ",

        // What became of an idea or a rule of the picker's, and what a week of the AI judge's review read.
        "Not tested: ", "Already in the notebook, so not tested again", "Tested; its result was not written", "This week reads ", "None of its picks named a fact yet",
        "No reading's middle tenth among its losers", "facts are listed, those with closed picks first", "The judge's sentence, as the local model wrote it",

        // What a run's steps wrote.
        "of the graph, at a level of", "remain, the next at", "in a block that is not whole yet", "family-replay: ", "sections checked, ", "section checked, ", "session-readings-check: ", "The research model returned no answer", "research call: ",
        "One mark covers this session and its jump", "It was registered before revision", "No variant is registered on", "off the live rule's label", "' failed: ", "A section stored from this would be empty", "A member's bar that cannot be read", "A window measuring a rule that moved", "sessions the calendar reads with no row",

        // When a job of this computer's scheduler next starts.
        "Next run: None while it is off",

        // Why a strategy holds no open trade.
        "It has bought nothing since its revision began", "Every trade it bought has closed", "It trades no account on this index",
    ];

    static readonly SearchValues<string> AnyOpening = SearchValues.Create([.. Explanations.Select(one => one.Opens).Distinct(StringComparer.Ordinal)], StringComparison.Ordinal);

    static readonly SearchValues<string> AnyFact = SearchValues.Create([.. Facts], StringComparison.Ordinal);

    // One element of a page: where it opens and ends, the element it stands in, and whether a list may say its explanations in it.
    sealed record Element(string Name, int Start, int Ends, int Within, bool Holds);

    sealed record Said(Explanation By, string Words, int Start, int End, bool Followed);

    // A page with each explanation its cards repeat said once at the top of the list that holds every card saying it, and each
    // fact they state alike drawn as a label.
    public static string Once(string markup)
    {
        var sentences = PageSentences.Of(markup).ToArray();
        var edits = new List<(int Start, int End, string Put)>();
        var shared = ReadIn(markup, sentences).GroupBy(one => one.Words, StringComparer.Ordinal).Where(alike => alike.Count() >= Cards).ToArray();

        if (shared.Length > 0)
        {
            var elements = Elements(markup);
            var tops = new Dictionary<int, (int At, List<(string Keeps, string Id, string Whole)> Said)>();

            foreach (var alike in shared)
            {
                var first = alike.First();
                var id = Id + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(alike.Key)))[..10];
                var keeps = WebUtility.HtmlEncode(Keeps(first.By, first.Words));
                var (list, at) = TopOf(elements, first.Start, alike.Last().End);

                if (!tops.TryGetValue(list, out var top))
                {
                    top = (at, []);
                }

                top.Said.Add((keeps, id, markup[first.Start..first.End] + (first.By.And is { } more ? " " + WebUtility.HtmlEncode(more) : string.Empty)));
                tops[list] = (Math.Min(top.At, at), top.Said);

                // A link the explanation holds stays on the card beside the words it keeps.
                foreach (var one in alike)
                {
                    edits.Add((one.Start, one.End, $"<span class=\"{Meanings.Class}\" tabindex=\"0\" {AtMark} aria-describedby=\"{id}\">{keeps}</span>" + string.Concat(Links().Matches(markup[one.Start..one.End]).Select(link => " · " + link.Value)) + (one.Followed ? " ·" : string.Empty)));
                }
            }

            edits.InsertRange(0, tops.Values.OrderBy(top => top.At).Select(top => (top.At, top.At, Drawn(top.Said))));
        }

        edits.AddRange(Labels(markup, sentences));

        if (edits.Count == 0)
        {
            return markup;
        }

        var sent = new StringBuilder(markup.Length + 1024);
        var from = 0;

        // An explanation's own place holds the facts' within it, so a cut that begins inside one already made is passed over.
        foreach (var (start, end, put) in edits.OrderBy(edit => edit.Start))
        {
            if (start < from)
            {
                continue;
            }

            sent.Append(markup, from, start - from).Append(put);
            from = end;
        }

        return sent.Append(markup, from, markup.Length - from).ToString();
    }

    // Each fact's full stop left off where the page states its kind past the limit, and each one's after it in its line, so the
    // line reads as a label to its end; what follows one in the line is set apart, unless it is drawn on a line of its own.
    static IEnumerable<(int Start, int End, string Put)> Labels(string markup, IReadOnlyList<PageSentences.Read> sentences)
    {
        var from = sentences
            .Where(sentence => !OnEachCard(sentence) && sentence.Text.AsSpan().ContainsAny(AnyFact))
            .GroupBy(sentence => Facts.First(fact => sentence.Text.Contains(fact, StringComparison.Ordinal)), StringComparer.Ordinal)
            .Where(alike => alike.Count() >= RepeatedSentences.Times)
            .SelectMany(alike => alike)
            .GroupBy(sentence => sentence.Block)
            .ToDictionary(line => line.Key, line => line.Min(sentence => sentence.Place));

        return sentences
            .Where(sentence => from.TryGetValue(sentence.Block, out var place) && sentence.Place >= place && !OnEachCard(sentence))
            .Select(sentence => (sentence.End - 1, sentence.End, sentence.Followed && !markup.AsSpan(sentence.End).StartsWith(MarkRenderer.HitWhy, StringComparison.Ordinal) ? " ·" : string.Empty));
    }

    static bool OnEachCard(PageSentences.Read sentence) => RepeatedSentences.SaidOnEach(sentence.Text);

    // Each element of a page in the order it opens, with how far it reaches.
    static List<Element> Elements(string markup)
    {
        var elements = new List<Element>();
        var open = new Stack<int>();
        string? script = null;

        foreach (Match tag in Tag().Matches(markup))
        {
            var name = tag.Groups["name"].Value.ToLowerInvariant();
            var closes = tag.Groups["closes"].Length > 0;

            if (script is not null)
            {
                script = closes && name == script ? null : script;
            }
            else if (!closes && name is "script" or "style")
            {
                script = name;
            }
            else if (!closes && !tag.ValueSpan.EndsWith("/>", StringComparison.Ordinal) && !Childless().IsMatch(name))
            {
                var within = open.Count == 0 ? -1 : open.Peek();

                elements.Add(new Element(name, tag.Index, markup.Length, within, Holds(elements, within, name, tag.Value)));
                open.Push(elements.Count - 1);
            }
            else if (closes && open.Any(at => elements[at].Name == name))
            {
                while (open.Pop() is var at)
                {
                    elements[at] = elements[at] with { Ends = tag.Index + tag.Length };

                    if (elements[at].Name == name)
                    {
                        break;
                    }
                }
            }
        }

        return elements;
    }

    // Whether a list may say its explanations in an element: a card's body, a fold, or a part of the page standing in no card.
    static bool Holds(List<Element> elements, int within, string name, string tag)
    {
        if (name == "details" || Body().IsMatch(tag))
        {
            return true;
        }

        return name == "section" && !Card().IsMatch(tag) && (within < 0 || (elements[within].Holds && elements[within].Name == "section"));
    }

    // The list holding every card from the first to the last, the innermost that may say them, and where in it they are said:
    // before the part of it that holds the first card.
    static (int List, int At) TopOf(List<Element> elements, int from, int to)
    {
        var list = elements.FindLastIndex(element => element.Holds && element.Start <= from && element.Ends >= to);
        var part = elements.Find(element => element.Within == list && element.Start <= from && element.Ends > from);

        return (list, part?.Start ?? from);
    }

    // Each explanation the page says, in the page's order.
    static List<Said> ReadIn(string markup, IReadOnlyList<PageSentences.Read> sentences)
    {
        var found = new List<Said>();

        for (var at = 0; at < sentences.Count; at++)
        {
            var sentence = sentences[at];

            if (!sentence.Text.AsSpan().ContainsAny(AnyOpening))
            {
                continue;
            }

            // The first that opens here and whose sentences its own line holds.
            var by = Explanations.FirstOrDefault(one => Opens(markup, sentence, one.Opens) >= 0 && at + one.Sentences <= sentences.Count && sentences[at + one.Sentences - 1].Block == sentence.Block);

            if (by is null)
            {
                continue;
            }

            var opens = Opens(markup, sentence, by.Opens);
            var start = sentence.At[opens];
            var end = sentences[at + by.Sentences - 1].End;

            if (!Whole(markup[start..end]))
            {
                continue;
            }

            found.Add(new Said(by, string.Join(' ', Enumerable.Range(at, by.Sentences).Select(next => next == at ? sentence.Text[opens..] : sentences[next].Text)), start, end, sentences[at + by.Sentences - 1].Followed));
            at += by.Sentences - 1;
        }

        return found;
    }

    // Where in a sentence an explanation opens: at its start, or after the few words of a label its line opens with, whose own
    // element ends there. Less than nothing where it does not.
    static int Opens(string markup, PageSentences.Read sentence, string opens)
    {
        var at = sentence.Text.IndexOf(opens, StringComparison.Ordinal);

        return at <= 0 ? at : Tag().IsMatch(markup.AsSpan(sentence.At[at - 1], sentence.At[at] - sentence.At[at - 1])) ? at : -1;
    }

    // Whether a cut of a page opens each element it closes and closes each it opens, so it can be moved whole.
    static bool Whole(string cut)
    {
        var deep = 0;

        foreach (Match tag in Tag().Matches(cut))
        {
            deep += tag.ValueSpan.StartsWith("</", StringComparison.Ordinal) ? -1 : tag.ValueSpan.EndsWith("/>", StringComparison.Ordinal) ? 0 : 1;

            if (deep < 0)
            {
                return false;
            }
        }

        return deep == 0;
    }

    static string Keeps(Explanation by, string words) =>
        by.Keeps.Contains("{0}", StringComparison.Ordinal) ? by.Keeps.Replace("{0}", Figure().Match(words).Value, StringComparison.Ordinal) : by.Keeps;

    static string Drawn(List<(string Keeps, string Id, string Whole)> shared) =>
        shared.Count == 0
            ? string.Empty
            : $"<div class=\"explained\" data-explained=\"{shared.Count.ToString(CultureInfo.InvariantCulture)}\"><p class=\"explained-h\">{Heading}</p><div class=\"explained-b\" tabindex=\"0\" role=\"group\" aria-label=\"{Heading}\"><dl>"
                + string.Concat(shared.GroupBy(one => one.Keeps, StringComparer.Ordinal).Select(alike => $"<div><dt>{alike.Key}</dt>{string.Concat(alike.Select(one => $"<dd id=\"{one.Id}\">{one.Whole}</dd>"))}</div>"))
                + "</dl></div></div>";

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex("^(?:br|hr|img|input|col|wbr|meta|link|source)$", RegexOptions.CultureInvariant)]
    private static partial Regex Childless();

    [GeneratedRegex("^<div\\b[^>]*\\bclass=\"(?:[^\" ]+ )*(?:card-b|fold-b|sp-panel|tn)(?=[ \"])", RegexOptions.CultureInvariant)]
    private static partial Regex Body();

    [GeneratedRegex("^<section\\b[^>]*\\bclass=\"(?:[^\" ]+ )*card(?=[ \"])", RegexOptions.CultureInvariant)]
    private static partial Regex Card();

    [GeneratedRegex("<a\\b[^>]*>.*?</a>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Links();

    [GeneratedRegex("\\d[\\d,]*", RegexOptions.CultureInvariant)]
    private static partial Regex Figure();
}
