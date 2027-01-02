using System.Globalization;
using System.Text;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Paper;
using EquityBrief.Web.Marks;
using static System.FormattableString;

namespace EquityBrief.Web.App;

// One idea Home draws: its family, its stock and company, the sentence saying why in the reader's words, the three prices
// its plan set tonight, none where the plan sets none, whether its give-up price rises with the stock in place of a
// target, and what it risks against what it aims for; and from 22.18, for a plan selling on a rising give-up price with no
// target, the distance it rises behind the highest close at and its rule's winning trades; whether an exit changed on the
// Loop page moves its give-up price; for the Fundamentals family the setting its index's rule stands at; and from the 22.6
// correction of 2026-11-09 its setup's record over the long history.
public sealed record HomeIdea(string Family, string Ticker, string? Company, string Why, decimal? Buy, decimal? Stop, decimal? Target, bool Rises, decimal? RewardPerRisk, decimal? Trail = null, EquityBrief.Core.Cards.PaperWinners? Record = null, EquityBrief.Core.EntryCheck.EntryReading? EntryCheck = null, bool StopMoves = false, ImprovingSweepSetting? Setting = null, SetupLongRecord? LongRecord = null, ZoneBuy? Zone = null, AlternativePlan? Alternative = null, PlanOddsView? Odds = null)
{
    // Its shares and money on its rule's own account, as its price list draws them: those of the order that account placed, and where it
    // placed none those it would buy.
    // see: Every page gives an order the shares its strategy's own account buys
    public string? OnItsAccount { get; init; }

    // The key of the order its rule's account placed for it that night, none where the account placed none.
    // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
    public string? OrderKey { get; init; }

    // From the operator's order of 2026-11-14 the price it takes profit at and where it came from, off its card.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    public TakeProfitView? TakeProfit { get; init; }

    // When a monthly account's rule sells it beside its stop and its take-profit, as its registration states it.
    public string SellsWhen { get; init; } = SinglePageApp.ReshuffleDrops;

    // A live book's buy in its range: the open under which it buys nothing, its buy then the most it pays.
    // see: Each live book buys in a range from its night's close from its first ranged night as a new revision on the operator's ruling lifting the freeze for this change alone
    public bool Ranged { get; init; }

    public decimal? Floor { get; init; }
}

// How past ideas have done on Home: the day the first of the running rules' accounts began, none before one has, and the closed
// trades Closed trades lists since, how many made money and how many lost and their result together; whether a live rule still
// holds fewer finished trades than a verdict needs; the index's fund; and each running rule's revision as its own account stands.
// see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
public sealed record HomePast(DateOnly? Since, int Closed, int Won, int Lost, decimal Together, bool Early, string Fund, IReadOnlyList<HomeRuleRow> Rules);

// One running rule's revision and the day it began, with the one set of figures every page draws of its account.
// see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
public sealed record HomeRuleRow(string Family, string Revision, DateOnly? Since, EquityBrief.Core.Paper.PaperStatement Account)
{
    // The first session of the settings the rule runs, where they began after the night drawn.
    public DateOnly? NewFrom { get; init; }
}

// Home as code draws it from the newest night: the index, the night drawn and whether a later night is still running; the
// share of the index's stocks above their 200-day average with the floor the rules buy at, none where each strategy that
// checks the market has a level of its own; the index's move on the day and the other two's; the VIX's move on the day and whether it stands above its
// median of the year before; tonight's ideas, the session they are bought at and why there are none; and past ideas.
public sealed record HomeView(
    UniverseChoice Reading,
    DateOnly Night,
    bool Running,
    double? Share,
    double? Floor,
    double? Moved,
    IReadOnlyList<(string Name, double? Moved)> Others,
    double? VixMoved,
    bool? VixAbove,
    IReadOnlyList<HomeIdea> Ideas,
    int IdeasCount,
    string OpensOn,
    string? NoIdeas,
    HomePast? Past)
{
    // Each strategy that checks the market, whether its own check let it buy and the level it needs: the list Plans' market box
    // counts, so the two pages can't say two things.
    // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
    public IReadOnlyList<StrategyCheck> Checks { get; init; } = [];

    // Of the strategies that check the market how many can buy, where each has a level of its own; none where they share one.
    public int? Rules => Floor is null && Checks.Count > 0 ? Checks.Count : null;

    public int? RulesOpen => Rules is null ? null : Checks.Count(check => check.CanBuy);

    public bool NoneCanBuy => Checks.Count > 0 && Checks.All(check => !check.CanBuy);

    // A night the index's stocks were read on before any strategy ran: no market check closed anything, and the share of stocks
    // above their 200-day average is drawn with no level beside it, as Plans draws it that night.
    public bool BeforeStrategies { get; init; }

    // The buys whose setup lost over the long history, in Tonight's order, drawn as watched cards after the ideas to buy.
    public IReadOnlyList<HomeIdea> Watching { get; init; } = [];

    // The monthly books' holdings bought at tonight's reshuffle, each with its book's family, in Tonight's order.
    public IReadOnlyList<(string Family, string Ticker)> Reshuffled { get; init; } = [];

    // From the 23.10 correction of 2026-11-13 the orders a plan placed on an earlier night still waiting for their price, which
    // the heading does not count and a line beneath it names.
    public IReadOnlyList<WaitingOrderView> StillWaiting { get; init; } = [];

    // The monthly books' orders placed at tonight's reshuffle, each a card among the waiting orders; the line on the reshuffle names
    // their stocks beneath.
    public IReadOnlyList<WaitingOrderView> MonthlyOrders { get; init; } = [];

    // Each strategy's free cash beside what every order it has waiting would cost, those placed on the night among them; none on the
    // read-only copy.
    public IReadOnlyList<WaitingCash> WaitingCash { get; init; } = [];

    // What was read of the news of the order a family's account placed in a stock on the night drawn, for the next morning it could
    // buy on; none where it placed none or no morning has read it.
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    public Func<string, string, EquityBrief.Core.OrderNews.OrderNewsSaid?> NewsOf { get; init; } = static (_, _) => null;

    // From the operator's correction of 2026-12-01 the orders of earlier nights the account bought on the night drawn, the
    // latest trading day, in a group of their own above the waiting orders.
    // see: A stock bought on the latest trading day leaves the waiting list on every page and stands in a group of its own above it
    public IReadOnlyList<WaitingOrderView> BoughtToday { get; init; } = [];

    // The orders that left the waiting list in the last five trading days, and each family's revisions, which every pick's
    // tag names the one that placed it from.
    public IReadOnlyList<LeftOrderView> LeftOrders { get; init; } = [];

    // From 24.6 the AI stock picker's line: what it picked tonight and its live record per $1 risked beside random picks'.
    public JudgeView? Judge { get; init; }

    public IReadOnlyDictionary<string, IReadOnlyList<RevisionView>> Revisions { get; init; } = new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal);

    // From the operator's order of 2026-11-14 the cards of the stocks a setup's rules met again while a trade holds them.
    public IReadOnlyList<DecisionCardView> HeldAgain { get; init; } = [];

    // From the operator's correction of 2026-11-23 each such stock's company, which a held stock's one-line row names.
    public IReadOnlyDictionary<string, string> HeldCompanies { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // From 24.15 the newest night where Home is drawn for an earlier one, none for tonight's; every night the listings hold,
    // which the picks' night picker offers; and on a past night each card's line on what has happened since, by its family
    // and stock.
    public DateOnly? Newest { get; init; }

    public IReadOnlyList<DateOnly> Held { get; init; } = [];

    public IReadOnlyDictionary<string, string> Since { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // What the session's checks saw reach its price today, which one line under the night's summary counts.
    // see: Reached today keeps a day's rows until the next trading day's first check, with what the night recorded for each and a picker for any earlier day
    public ReachedView? Reached { get; init; }

    // The New York day Home is drawn on, which the line naming a decision due reads; none draws no such line.
    // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
    public DateOnly? Today { get; init; }

    // Whether the operator has given their word on selling at the take-profit during the day, which takes Home's line away.
    public bool TakeProfitDecided { get; init; }
}

// The record of the public copy's uploads as its row of the Run page's list reads it, none where no run has written one, and the
// zone its instants are said in.
// see: The read-only copy states no multiple of the risk and retries an upload only the network failed, and Home says when it was last uploaded
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public sealed record SiteUploadView(EquityBrief.Core.Cloudflare.SiteUpload? Record, TimeZoneInfo Zone)
{
    // The state of a newest attempt that failed, whatever an earlier upload sent.
    public const string FailedState = "failed";

    // "The public copy was last uploaded at 12:58 am ET on 12 Nov 2026, with the night of 11 Nov 2026." and, where it holds an
    // earlier night than the store's newest or the newest attempt failed, a sentence saying so.
    public string Line(DateOnly night)
    {
        static string Day(DateOnly day) => DateWords.Of(day);

        var said = Record?.Uploaded is { } uploaded
            ? "The public copy was last uploaded at " + DateWords.At(uploaded) + (Record.Night is { } held ? ", with the night of " + Day(held) : string.Empty) + "."
            : "No upload of the public copy is recorded yet.";

        if (Record?.Uploaded is not null && Record.Night is { } carried && carried < night)
        {
            said += " It is behind the newest night, " + Day(night) + ".";
        }

        if (Record is { Failed: { } why } attempt)
        {
            said += " The newest attempt, at " + DateWords.At(attempt.Attempted) + ", failed: " + why.TrimEnd('.', ' ') + ".";
        }

        return said;
    }

    public string State(DateOnly night) =>
        Record is { Failed: not null } ? FailedState
        : Record?.Uploaded is null ? "none"
        : Record.Night is { } carried && carried < night ? "behind"
        : "uploaded";
}

// Home, from 22.16: the landing page for a reader new to investing, the day, tonight's ideas, how past ideas have done and
// how the rules work, then the way to Tonight and the page's disclaimer. Every sentence is written here from templates over
// the newest night's figures; no model writes any of it, and Tonight is drawn as it was, one click away.
// see: Home is the landing page for a reader new to investing, drawn by code from the newest night's figures in plain words
public sealed partial class SinglePageApp
{
    // A day the index fell by at least this much, in percent, is a shaky one.
    public const double ShakyFall = 1.0;

    // A rule needs about this many finished trades for a fair verdict.
    public const int FairVerdictTrades = 300;

    public const string NoFigure = "No figure stored for today";

    public const string IdeasNote = "These are ideas found by fixed rules from prices and company filings, not advice. A rule's record is shown on its own page and is never a promise about any one stock.";

    public const string RisesLine = "The give-up price rises as the stock climbs, so a winner can keep running.";

    // Why there is no idea to buy on a night every pick is watched.
    public const string WatchedOnly = "Every pick tonight is watched, not offered as an idea to buy: each card below says why.";

    // What the Fundamentals family's card says in a give-up price's place: it sets none and sells on its filings; and a
    // monthly book's, which sells at a reshuffle.
    public const string FilingsWeaken = "its filings weaken";

    public static string ReshuffleDrops { get; } = new Core.Paper.BookSales().When;

    // The line under a card's sell price, from its family's own exit rule: the Fundamentals family's filings and time limit,
    // from the 22.17 correction of 2026-11-09 with its figures on the read-only copy as on the app, a give-up price rising or
    // staying where it is; none where a plan holds no give-up price or an exit changed on the Loop page moves it.
    // see: The read-only copy draws each pick's record and the picks watched as the app does, and its check still refuses the method
    public static string? SellLine(HomeIdea idea, bool copying)
    {
        // On the operator's ruling of 2026-11-15 on the review of PR 699 a book's buy with its stop and take-profit placed sells
        // on them as well as by its own rule.
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        var opens = idea.Stop is null ? "No price is set in advance: it sells when " : "It also sells when ";

        if (idea.Family == ImprovingRule.Name)
        {
            var setting = idea.Setting ?? ImprovingGrid.Starting;

            return Invariant($"{opens}a new filing drops its score below {MarkRenderer.InEveryNine(setting.HoldInNine)},{(setting.SoldUnderAverage ? " on a close under its 200-day average," : string.Empty)} or after {setting.Sessions} trading days.");
        }

        if (Planless(idea.Family))
        {
            return opens + idea.SellsWhen + ".";
        }

        return idea.Rises || idea.Trail is not null ? RisesLine
            : idea.Stop is null || idea.StopMoves ? null
            : idea.TakeProfit is { MovesTheStop: true } ? MarkRenderer.MovesWithTheHalf
            : MarkRenderer.StaysWords;
    }

    // The lines of Home's idea cards that open mid-sentence, on a small letter or on punctuation, as a reader would read them. A
    // ticker or a company's name is no line, since a company may spell itself with a small letter.
    // see: A plan with a rising give-up price on Home draws no fixed target and one line, and no line on Home's cards starts mid-sentence
    public static IReadOnlyList<string> HomeLinesStartingMidSentence(string page) =>
        [.. System.Text.RegularExpressions.Regex.Matches(page, "<article class=\"home-idea.*?</article>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .SelectMany(card => System.Text.RegularExpressions.Regex.Matches(card.Value, "<(p|div)(?: class=\"([^\"]*)\")?[^>]*>((?:(?!</?(?:p|div)\\b).)*)</\\1>", System.Text.RegularExpressions.RegexOptions.Singleline))
            .Where(line => line.Groups[2].Value is not ("home-ticker" or "home-co"))
            .Select(line => System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(line.Groups[3].Value, "<[^>]+>", string.Empty)).Trim())
            .Where(line => line.Length > 0 && (char.IsLower(line[0]) || char.IsPunctuation(line[0]) && line[0] is not ('(' or '"' or '\'')))];

    // On the operator's ruling of 2026-11-15 on the review of PR 699 each book's pick a page draws with no price it takes profit
    // at: a card of Home's with no profit row, and from 24.46 a book's plan on Tonight whose price line marks no take-profit.
    // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
    public static IReadOnlyList<string> BookPicksWithNoProfitRow(string page) =>
    [
        .. System.Text.RegularExpressions.Regex.Matches(page, "<article class=\"home-idea[^\"]*\" data-family=\"(improving|quality|heavyweight)\" data-ticker=\"([^\"]+)\"[^>]*>.*?</article>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Where(card => !card.Value.Contains("<span>" + TakeProfitView.Label + "</span>", StringComparison.Ordinal) && !card.Value.Contains("<span>" + TakeProfitView.HalfLabel + "</span>", StringComparison.Ordinal))
            .Select(card => "Home " + card.Groups[1].Value + " " + card.Groups[2].Value),
        .. System.Text.RegularExpressions.Regex.Matches(page, "<article class=\"pl-plan[^\"]*\" id=\"[^\"]+\" data-plan=\"([^\"]+)\" data-g=\"new\" data-family=\"(improving|quality|heavyweight)\".*?</article>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Where(plan => !System.Text.RegularExpressions.Regex.IsMatch(plan.Value, "data-tp=\"[0-9]"))
            .Select(plan => "Tonight " + plan.Groups[2].Value + " " + plan.Groups[1].Value),
    ];

    public const string FootLine = "Want every number, every rule and every change to one being tested?";

    // From 22.17 the foot's line on the read-only copy, which draws no version.
    public const string CopyFootLine = "Want every pick with its plan, and how each rule has done?";

    public const string Disclaimer = "Nothing on this site is financial advice. EquityBrief is a personal experiment: it tests fixed rules on paper, with no real money, and a rule's past results, on paper or over history, are no promise about what comes next. Make your own decisions, or ask a licensed adviser, before you invest.";

    // Tickers in their order, the stocks of one strategy together with its name after them: "CVS and ODFL (Fundamentals), NUE
    // (Short-term dip)".
    static string Grouped(IEnumerable<(string Family, string Ticker)> named)
    {
        static string Listed(IReadOnlyList<string> names) =>
            names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

        var groups = new List<(string Tag, List<string> Tickers)>();

        foreach (var (family, ticker) in named)
        {
            if (groups.Count > 0 && groups[^1].Tag == MarkRenderer.FamilyName(family))
            {
                groups[^1].Tickers.Add(ticker);
            }
            else
            {
                groups.Add((MarkRenderer.FamilyName(family), [ticker]));
            }
        }

        return string.Join(", ", groups.Select(group => Listed(group.Tickers) + " (" + group.Tag + ")"));
    }

    // Every one of tonight's picks, split into the ideas to buy and the picks whose setup's record over the long history lost,
    // each group in the order given; none is left out.
    // see: Home draws every pick as a card in Tonight's order, the ideas to buy first and the watched after them with each card saying why
    public static (HomeIdea[] Buy, HomeIdea[] Watch) Split(IReadOnlyList<HomeIdea> picks) =>
        ([.. picks.Where(pick => pick.LongRecord is not { Lost: true })], [.. picks.Where(pick => pick.LongRecord is { Lost: true })]);

    // The line above every card: how each kind of pick is tested, and which kinds are ideas to buy and which are watched; where the
    // older results were taken off, that every pick is an idea to buy until new ones come.
    // see: Home says in plain words why a pick is an idea to buy or watched and how it was tested, too few past picks said in the operator's words
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    public static string SplitLine(UniverseChoice reading, bool watching) =>
        Invariant($"We test every kind of pick against simply buying other {reading.Name} stocks on the same days. ")
        + (!watching && OldResults.Waits()
            ? OldResults.Or(string.Empty) + " Until then every pick is an idea to buy."
            : Invariant($"Kinds that beat it, or are too new to test, are ideas to buy. Kinds that lost to it are {(watching ? "shown below as watched, followed" : "watched and followed")} on paper only."));

    // The same over the cards of the orders waiting on a night that lists no new pick, whose past cases were taken off; nothing where
    // they were not.
    static string PastCasesLine(HomeView view) =>
        view.IdeasCount + view.Watching.Count == 0 && view.StillWaiting.Count + view.BoughtToday.Count > 0 && OldResults.WaitsByHand(view.Reading.Code)
            ? Invariant($"<p class=\"home-split\" data-none-yet>{Escaped(OldResults.ByHandOfPastCases)}</p>")
            : string.Empty;

    // The heading of the picks watched, above their cards: how many, and that the rules picked them but their kind of pick
    // lost the test; none on a night no pick is watched.
    // see: Home says in plain words why a pick is an idea to buy or watched and how it was tested, too few past picks said in the operator's words
    public static string? WatchingLine(IReadOnlyList<HomeIdea> watching, UniverseChoice reading)
    {
        if (watching.Count == 0)
        {
            return null;
        }

        var kinds = watching.Select(idea => idea.Family).Distinct(StringComparer.Ordinal).Count();
        var since = watching[0].LongRecord?.From ?? EquityBrief.Core.History.LongLedger.StandingFrom.Year;
        var why = Invariant($"The rules picked {(watching.Count == 1 ? "it" : "these")}, but {(kinds == 1 ? "this kind of pick has" : "these kinds of pick have")} done worse than simply buying other {reading.Name} stocks since {since}.");

        return Invariant($"<p class=\"home-watch\" data-watching=\"{watching.Count}\"><b>Watching, not buying: {watching.Count} {(watching.Count == 1 ? "pick" : "picks")} tonight.</b> {Escaped(why)}</p>");
    }

    // The labels of a watched card's two sentences: what qualified it, and why it is not bought.
    public const string PickedLabel = "Why the rule picked it:";

    public const string NotBuyingLabel = "Why we're not buying it:";

    // Why a watched pick is not bought: the years its kind of pick was tested over, that it did worse than buying the index's
    // other stocks on the same days with the same sell rules and by how much for each dollar put at risk.
    // see: Home says in plain words why a pick is an idea to buy or watched and how it was tested, too few past picks said in the operator's words
    public static string NotBuyingLine(HomeIdea idea, UniverseChoice reading) =>
        idea.LongRecord is { Lost: true, Lead: { } lead } record
            ? Invariant($"We tested this kind of pick on {reading.Name} stocks from {record.From} to {record.Through}. It did worse than {(record.Book ? string.Empty : "simply ")}{BuyingInstead(record, reading)}: {(record.Book ? Core.Paper.LeadWords.Said(true, lead) : Worse(lead) + " for every $1 put at risk")}. So we follow it on paper instead of suggesting it.")
            : Invariant($"This kind of pick did worse than simply buying other {reading.Name} stocks on the same days with the same sell rules, so we follow it on paper instead of suggesting it.");

    // What a kind of pick's test compares it with, as its record's own words name the stocks; a setup reading prices with the
    // index's other stocks, in the operator's words.
    static string BuyingInstead(SetupLongRecord record, UniverseChoice reading) => record.Book
        ? Invariant($"holding {Core.Paper.LeadWords.Stocks(record.Family)} over the same days")
        : Invariant($"buying other {reading.Name} stocks on the same days with the same sell rules");

    // How far a kind of pick fell short for each dollar put at risk, in cents below a dollar.
    public static string Worse(double edge) => Cents(edge, "worse");

    // The line opening a pick's card, saying whether it is an idea to buy or watched, and for an idea why, from its setup's
    // record since 2019: one that lost is watched, its reasons in the lines beneath; one that made more than the stocks its test
    // compares it with, came out level with them, holds too few picks or is unread is an idea to buy.
    // see: Home says in plain words why a pick is an idea to buy or watched and how it was tested, too few past picks said in the operator's words
    // From the operator's order of 2026-11-14, item 5, in their words, for a kind of pick whose record cannot be measured yet.
    public const string TooFewToMeasure = "Too few past picks of this kind to measure yet.";

    // And for one whose older result was taken off.
    public const string NoResultYet = "This kind of pick has no test result to go by yet.";

    public static string VerdictLine(HomeIdea idea, UniverseChoice reading)
    {
        var record = idea.LongRecord;
        var (verdict, head, why) = record switch
        {
            { Lost: true } => ("watch", "Watching, not buying.", (string?)null),
            { Made: true } => ("buy", "An idea to buy.", Invariant($"We tested this kind of pick on {reading.Name} stocks from {record.From} to {record.Through}, and it did better than {BuyingInstead(record, reading)}.")),
            { Same: true } => ("buy", "An idea to buy.", Invariant($"We tested this kind of pick on {reading.Name} stocks from {record.From} to {record.Through}, and it did no better and no worse than {BuyingInstead(record, reading)}.")),
            { Few: true } => ("buy", "An idea to buy.", TooFewToMeasure),
            _ => ("buy", "An idea to buy.", record?.Why is not null || OldResults.Waits() ? NoResultYet : TooFewToMeasure),
        };

        return Invariant($"<p class=\"home-verdict\" data-verdict=\"{verdict}\"><b>{Escaped(head)}</b>{(why is null ? string.Empty : " " + Escaped(why))}</p>");
    }

    // The monthly books' buys at tonight's reshuffle, named apart from the new picks: "The monthly books reshuffled tonight
    // and also buy 3: XOM and CVX (Leader of its sector), AAPL (Strong business at a fair price). These come from the
    // reshuffle, not from tonight's new picks.", with how many of them the next morning's news holds back; none on a night no book
    // buys.
    // see: On a night the monthly books reshuffle Home names their buys apart from the new picks and says they come from the reshuffle
    public static string? ReshuffleLine(IReadOnlyList<(string Family, string Ticker)> reshuffled, string? heldBack = null) =>
        reshuffled.Count == 0
            ? null
            : Invariant($"The monthly books reshuffled tonight and also buy {reshuffled.Count}: {Grouped(reshuffled)}. {(reshuffled.Count == 1 ? "It comes" : "These come")} from the reshuffle, not from tonight's new picks.{(heldBack is null ? string.Empty : " " + heldBack)}");

    // A family whose buys sell on no price set in advance: the Fundamentals family's on its filings and a monthly book's at a
    // reshuffle, which draw How it sells in a plan's place.
    public static bool Planless(string family) => family is ImprovingRule.Name or HeavyweightRule.Name or QualityRule.Name;

    // The market's own word on the night, by the rule Plans' box and the Run page name it by.
    // see: Home and Plans and the Run page name a night's market by one rule, and never as healthy while a strategy's own check is closed
    static string MarketWordOf(HomeView view) => MarketCheckSaid.StateOf(view.Share, view.Checks);

    // Which headline the day reads: weak where no strategy that checks the market can buy, shaky where any can after a fall of a
    // percent or more, and otherwise the market's word; early on a night no strategy had run on.
    public static string HomeMarket(HomeView view) =>
        view.BeforeStrategies ? "early"
        : MarketWordOf(view) is var word && word is MarketLabel.Healthy or MarketLabel.Mixed && view.Moved is { } moved && moved <= -ShakyFall ? "shaky"
        : MarketWordOf(view);

    // The headline code chooses: a night still running says so, and otherwise the market's word and what it lets the strategies do. A
    // strategy that does not check the market can buy in a weak one, so all are closed only where every one of them checks it.
    public static string HomeHeadline(HomeView view) =>
        view.Running
            ? "Tonight's run hasn't finished yet. Showing " + view.Night.ToString("dddd", CultureInfo.InvariantCulture) + "'s results."
            : HomeMarket(view) switch
            {
                MarketLabel.Weak when view.Checks.Count < EquityBrief.Core.Paper.SharedPaper.Turns.Count => "A weak market: the market check stops some of our rules.",
                MarketLabel.Weak => "A weak market: the market check closed our rules tonight.",
                "shaky" => "A shaky day, but still a market our rules will buy in.",
                MarketLabel.Mixed when view.Checks.All(check => check.CanBuy) => "A mixed market: our rules can still buy.",
                MarketLabel.Mixed => "A mixed market: some of our rules can buy.",
                "early" => "An early night: our strategies had not started yet.",
                MarketCheckSaid.Unread => "The market could not be read tonight.",
                _ => "A healthy market: our rules can buy.",
            };

    // On a night the market check closed, what still buys and what does not: a new idea of a strategy whose own check let it buy,
    // as the short-term dip's does, and an order placed on an earlier night, which fills if the price comes to it, less those the
    // next morning's news holds back; and no new pick of a strategy the check closed. Home and Plans draw the same line.
    // see: A loop page stands under one status line, and a list of strategies says why one holds nothing
    public static string StillBuysLine(int ideas, int waiting, IReadOnlyCollection<EquityBrief.Core.OrderNews.OrderNewsSaid?>? news = null)
    {
        var heldBack = EquityBrief.Core.OrderNews.HeldWords.OfThem(news ?? [], ideas + waiting);
        var still = (ideas, waiting) switch
        {
            (0, 0) => "Nothing still buys tonight: no strategy whose own check let it buy found a new idea, and no order from an earlier night is waiting.",
            _ => "Still buying tonight: "
                + (ideas == 0 ? "no new idea" : Invariant($"{ideas} new {(ideas == 1 ? "idea" : "ideas")} from strategies whose own market check let them buy"))
                + ", and "
                + (waiting == 0 ? "no order from an earlier night" : Invariant($"{waiting} {(waiting == 1 ? "order" : "orders")} placed on earlier nights, which still fill if the price comes to {(waiting == 1 ? "its" : "theirs")}"))
                + ".",
        };

        return Invariant($"<p class=\"still-buys\" data-still-buys data-ideas=\"{ideas}\" data-waiting=\"{waiting}\">{Escaped(still)}{(heldBack is null ? string.Empty : " " + Escaped(heldBack))} Not buying: a new pick of any strategy the market check closed.</p>");
    }

    // How many of the strategies that check the market can buy, where each has a level of its own.
    static string OpenLine(int open, int rules) => Invariant($"Each rule here that checks the market has a level of its own; tonight {open} of {rules} can buy.");

    // The share in whole per cent, and to a tenth where the whole one would stand at a level the share is under: the level a strategy
    // needs, or the one a market is called healthy from.
    static string ShareSaid(HomeView view, double share) =>
        FloorShare.Whole(share, view.Checks.Select(check => check.Needs).Append(view.Floor).Append(MarketLabel.HealthyFrom).OfType<double>());

    // The day in two sentences: how the index moved and whether investors got more nervous, then how many stocks are above
    // their average price of the last 200 days against the share the rules need.
    public static string HomeSummary(HomeView view)
    {
        var said = new StringBuilder();

        said.Append(view.Moved is { } moved
            ? Math.Round(moved, 1) switch
            {
                > 0 => Invariant($"The {view.Reading.Name} rose {moved:0.0}% today"),
                < 0 => Invariant($"The {view.Reading.Name} fell {-moved:0.0}% today"),
                _ => Invariant($"The {view.Reading.Name} was flat today"),
            }
            : Invariant($"No close of the {view.Reading.Name} is stored for today"));
        said.Append(view.Moved is null ? string.Empty
            : view.VixMoved is > 0 ? ", and investors got more nervous"
            : view.VixMoved is < 0 ? ", and investors were calmer"
            : string.Empty);
        said.Append(". ");

        if (view.Share is not { } share)
        {
            return said.Append("The share of stocks above their average price of the last 200 days is not stored for today.").ToString();
        }

        said.Append(Invariant($"{ShareSaid(view, share)} of stocks are above their average price of the last 200 days."));

        return (view.Floor is { } floor ? said.Append(' ').Append(MarketCheckWords.BuyOnlyAt(Percent(floor)))
            : view.Rules is { } rules && view.RulesOpen is { } open ? said.Append(' ').Append(OpenLine(open, rules))
            : said).ToString();
    }

    static string Percent(double share) => Invariant($"{Math.Round(share * 100):0}%");

    static string Moved(string name, double moved) =>
        Invariant($"{name} {(Math.Round(moved, 1) >= 0 ? "up" : "down")} {Math.Abs(moved):0.0}%");

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    // A link to Tonight on the index read, at a family's card where one is named and at a stock's row, opened, where one is.
    static string TonightHref(UniverseChoice reading, string? setup = null, string? name = null) => TonightHref(reading.Word, setup, name);

    public static string TonightHref(string word, string? setup, string? name)
    {
        var query = new List<string> { Universes.Query + "=" + word };

        if (setup is not null)
        {
            query.Add(HomeSetupKey + "=" + setup);
        }

        if (name is not null)
        {
            query.Add(NameKey + "=" + Uri.EscapeDataString(name));
        }

        return TonightRoute + "?" + string.Join("&amp;", query);
    }

    // The key a link to Tonight names a stock's row under, which Tonight opens and scrolls to once drawn.
    public const string NameKey = "name";

    // The key a link to Tonight names a family's card under, which Tonight scrolls to once drawn.
    public const string HomeSetupKey = "setup";

    public string HomeRegion(MarkRenderer marks, HomeView view, string selector)
    {
        using var tags = RevisionTags.Use(view.Reading.Word, marks.Copying ? new Dictionary<string, IReadOnlyList<RevisionView>>(StringComparer.Ordinal) : view.Revisions);
        var region = new StringBuilder();
        var heading = "Home: " + view.Reading.Titled;
        var stamp = Cards.Night(view.Night);

        region.Append(Invariant($"<section class=\"home\" data-universe=\"{view.Reading.Word}\" data-night=\"{Cards.Day(view.Night)}\" data-running=\"{(view.Running ? "true" : "false")}\">"));
        region.Append(Cards.Masthead(heading, $"<span class=\"m-screen\">{Escaped(heading)}</span>", Invariant($"Night of {Cards.Day(view.Night)}, computed after the close")));

        region.Append(selector);

        // The day.
        region.Append(Invariant($"<section class=\"card home-day\" data-headline=\"{(view.Running ? "running" : HomeMarket(view))}\"><div class=\"card-h\"><div><div class=\"lbl\">{Escaped(view.Night.ToString("dddd d MMM", CultureInfo.InvariantCulture))} · after the market closed</div><h2>{Escaped(HomeHeadline(view))}</h2></div><div>{stamp}</div></div><div class=\"card-b\">"));
        region.Append(Invariant($"<p class=\"card-summary\">{Escaped(HomeSummary(view))}</p>"));

        if (!view.Running && view.NoneCanBuy && !view.BeforeStrategies)
        {
            region.Append(StillBuysLine(view.IdeasCount, view.StillWaiting.Count, [.. IdeasNews(view), .. view.StillWaiting.Select(order => order.News)]));
        }
        region.Append(HomeReachedLine(view.Reached, view.Reading));
        region.Append(HomeDueLine(view.Today, view.TakeProfitDecided));

        if (view.Share is { } share && view.Floor is { } floor)
        {
            var filled = Math.Clamp(share, 0, 1) * 100;
            var marked = Math.Clamp(floor, 0, 1) * 100;

            region.Append(Invariant($"<div class=\"market-bar\"><svg viewBox=\"0 0 100 6\" preserveAspectRatio=\"none\" role=\"img\" aria-label=\"{ShareSaid(view, share)} above their 200-day average; {MarketCheckWords.Short(Percent(floor))}\"><rect class=\"bar-track\" x=\"0\" y=\"1\" width=\"100\" height=\"4\" rx=\"2\"/><rect class=\"bar-fill{(share >= floor ? " open" : " closed")}\" x=\"0\" y=\"1\" width=\"{filled.ToString("0.##", CultureInfo.InvariantCulture)}\" height=\"4\" rx=\"2\"/><rect class=\"bar-floor\" x=\"{marked.ToString("0.##", CultureInfo.InvariantCulture)}\" y=\"0\" width=\"0.6\" height=\"6\"/></svg><p class=\"bar-labels\"><span>0%</span><span>needs {Percent(floor)}</span><span>100%</span></p></div>"));
        }
        else if (view.Share is { } own && view.Rules is not null)
        {
            var filled = Math.Clamp(own, 0, 1) * 100;

            region.Append(Invariant($"<div class=\"market-bar\"><svg viewBox=\"0 0 100 6\" preserveAspectRatio=\"none\" role=\"img\" aria-label=\"{ShareSaid(view, own)} above their 200-day average\"><rect class=\"bar-track\" x=\"0\" y=\"1\" width=\"100\" height=\"4\" rx=\"2\"/><rect class=\"bar-fill{(view.RulesOpen > 0 ? " open" : " closed")}\" x=\"0\" y=\"1\" width=\"{filled.ToString("0.##", CultureInfo.InvariantCulture)}\" height=\"4\" rx=\"2\"/></svg><p class=\"bar-labels\"><span>0%</span><span>100%</span></p></div>"));
        }

        region.Append("<div class=\"home-signals\">");

        // The tile's word is the market's own, the one Plans' box and the Run page say of the night.
        var market = MarketWordOf(view);
        var tone = market switch { MarketLabel.Healthy => "good", MarketLabel.Weak => "bad", _ => "care" };

        region.Append(view.Share is { } trend && view.Checks.Count > 0
            ? Signal("trend", "Long-term trend", tone, char.ToUpperInvariant(market[0]) + market[1..], Invariant($"{ShareSaid(view, trend)} of these companies trade above their 200-day average. {(view.Floor is { } needs ? MarketCheckWords.Need(Percent(needs)) : OpenLine(view.RulesOpen ?? 0, view.Rules ?? 0))}"))
            : view.BeforeStrategies && view.Share is { } early
            ? Signal("trend", "Long-term trend", "care", Percent(early), "The share of these companies that trade above their 200-day average. The strategies that check it started later.")
            : Signal("trend", "Long-term trend", "care", "No figure", NoFigure));
        region.Append(view.VixAbove is { } above
            ? Signal("vix", "Nervousness (the VIX)", above ? "care" : "good", above ? "Higher than usual" : "Calmer than usual", above ? "The market's fear gauge is above its typical level for the past year. Expect bigger swings." : "The market's fear gauge is below its typical level for the past year.")
            : Signal("vix", "Nervousness (the VIX)", "care", "No figure", NoFigure));
        var others = view.Others.Where(other => other.Moved is not null).Select(other => Moved(other.Name, other.Moved!.Value)).ToArray();
        region.Append(view.Moved is { } today
            ? Signal("today", "Today", Math.Round(today, 1) >= 0 ? "good" : "bad", Moved(view.Reading.Name, today), others.Length > 0 ? string.Join(" and ", others) + "." : NoFigure, plainWord: true)
            : Signal("today", "Today", "care", "No figure", NoFigure));
        region.Append("</div></div></section>");

        // Tonight's ideas, those bought at the next session's open and those bought only on a dip counted apart.
        var title = IdeasTitle(view);
        var onDip = OnDipOf(view);

        // From 24.15 the same night picker Tonight uses, and on a past night a banner saying whose picks these are.
        // see: Home shows a past night's picks as they were listed with what has happened since, and tonight's as before
        var picker = marks.Copying ? string.Empty : Cards.NightPicker(view.Night, view.Held, HomeNightRoute, HomeRoute);

        region.Append(Invariant($"<section class=\"card\" id=\"ideas\" data-ideas=\"{view.IdeasCount}\" data-at-open=\"{view.IdeasCount - onDip}\" data-on-dip=\"{onDip}\"><div class=\"card-h\"><div><div class=\"lbl\">{(view.Newest is null ? LatestMenu : EarlierIdeas)}</div><h2>{Escaped(title)}</h2></div><div>{stamp}{picker}</div></div><div class=\"card-b\">"));

        if (view.Newest is not null)
        {
            region.Append(Invariant($"<p class=\"home-past-night\" data-past-night=\"{Cards.Day(view.Night)}\">{Escaped(PastNightWords(view.Night))} <a href=\"{HomeRoute}\">Back to tonight</a></p>"));
        }

        // On a night some strategies ran older settings, which ones and from when they run today's, in the place of why it holds no idea.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        var changed = MarkRenderer.NewSettingsLine(view.Reading.Code, view.Night);

        region.Append(changed);

        // Every pick is a card, the ideas to buy first and the picks watched after them, each in Tonight's order; the heading
        // counts the ideas to buy, and the line above the cards says what splits them.
        // see: Home draws every pick as a card in Tonight's order, the ideas to buy first and the watched after them with each card saying why
        if (view.IdeasCount == 0)
        {
            region.Append(changed.Length > 0 && view.Watching.Count == 0 ? string.Empty : Invariant($"<p class=\"card-summary\" data-ideas=\"none\">{Escaped(NoIdeasWords(view))}</p>"));
        }
        else
        {
            // From the 23.10 correction of 2026-11-13, in the operator's words, since a plan may sell in parts or on its time limit.
            region.Append("<p class=\"card-summary\">Each idea comes with what to pay, where to give up if it goes wrong, and how it sells.</p>");
        }

        if (view.IdeasCount + view.Watching.Count > 0)
        {
            region.Append(Invariant($"<p class=\"home-split\">{Escaped(SplitLine(view.Reading, view.Watching.Count > 0))}</p>"));
        }

        // From the operator's orders of 2026-11-24, each setup present tonight under one header saying once what its cards share,
        // its ideas a carousel beneath it; from their correction of that evening one setup at a time, chosen from a row of chips.
        // see: Home draws each setup's ideas under one header saying once what they share, its cards a carousel beneath it
        // see: Home's ideas show one setup at a time, chosen from a row of chips each with its setup's colour and count
        region.Append(SetupSwitcher(view, marks.Copying));

        // From the operator's order of 2026-11-24, item 10, the way to every idea's full plan under the rules' ideas, never read
        // as the AI stock picker's picks.
        if (view.IdeasCount + view.Watching.Count > 0)
        {
            region.Append(Invariant($"<p class=\"home-all\" style=\"margin:12px 0 0\"><a href=\"{TonightHref(view.Reading)}\">{Escaped(AllIdeasLink(view.IdeasCount + view.Watching.Count, view.Newest is not null))}</a></p>"));
        }

        // The orders earlier nights placed still waiting for their price, under tonight's ideas: cards nearest their buy price
        // first, in no count of tonight's buys.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        // From the operator's correction of 2026-11-23 a stock met again while its order waits is drawn once, on that order's card
        // with the mark; one held on a bought trade is a row of its own beneath.
        // see: On Home a stock its setup's rules met again is drawn once, on its waiting order's card or as a bought trade's one-line row
        // From their correction of 2026-11-24 the setups named as Home names them, on the chips and on each card's tag.
        // see: Home's waiting orders are chosen by setup from a row of chips, each card one height with its checks folded
        var (waitingAgain, heldAgain) = MetAgainOf(view);

        region.Append(PastCasesLine(view));
        region.Append(MarkRenderer.BoughtGroup(view.BoughtToday, view.Reading.Name, view.Night, plain: marks.Copying));
        region.Append(MarkRenderer.WaitingCarousel([.. view.StillWaiting, .. view.MonthlyOrders], view.Reading.Name, view.Night, null, marks.Copying ? null : waitingAgain, plain: marks.Copying, freeCash: MarkRenderer.WaitingCashLines(view.WaitingCash, view.Reading.Code, past: view.Newest is not null)));

        // From the operator's correction of 2026-11-25 the last five trading days' moves in one line, their list on Paper trading.
        // see: Home counts the last five trading days' buys and sales and orders left unbought in one line, and Paper trading lists them in a tab
        region.Append(MarkRenderer.RecentLine(view.LeftOrders, (new PaperLink(view.Reading.Word) { Tab = MarkRenderer.RecentTab }).Href));

        // From 24.6 the AI stock picker's one line, its own account and never one of the rules' buys; from 24.15 on a past night that
        // night's picks, and none where the judge did not run that night.
        // On the newest night before the picker has picked it, that it has not picked yet.
        // see: The AI stock picker's tonight line is drawn only once it has picked the page's night, and says it has not picked yet before
        if (view.Judge is { Night: { } picked } && view.Newest is null && view.Night is { } tonight && picked < tonight && view.Judge.AcrossNight?.Night != tonight)
        {
            region.Append($"<p class=\"judge-home\" data-home=\"judge\" data-picked=\"not-yet\"><b>AI stock picker</b> {PickerNotYet} <a href=\"{PickerTabRoute}\">See the AI stock picker</a></p>");
        }
        else if (view.Judge is { } judge && (view.Newest is null || judge.Night == view.Night || judge.AcrossNight?.Night == view.Night))
        {
            region.Append(JudgeHomeLine(judge, view.Newest is not null, view.Reading));
        }

        if (!marks.Copying)
        {
            region.Append(HeldAgainRows(heldAgain, view.Reading, view.HeldCompanies));
        }

        region.Append(ReshuffleLine(view.Reshuffled, EquityBrief.Core.OrderNews.HeldWords.OfThem(view.MonthlyOrders.Select(order => order.News), view.Reshuffled.Count)) is { } reshuffle ? Invariant($"<p class=\"home-more home-reshuffle\" data-reshuffled=\"{view.Reshuffled.Count}\">{Escaped(reshuffle)}</p>") : string.Empty);

        region.Append(Invariant($"<p class=\"home-note\">{Escaped(IdeasNote)}</p>"));
        region.Append("</div></section>");

        // How past ideas have done.
        region.Append("<section class=\"card\" id=\"past\"><div class=\"card-h\"><div><div class=\"lbl\">How it's doing</div><h2>How past ideas have done</h2></div></div><div class=\"card-b home-results\">");

        if (view.Past is { } past)
        {
            // Each running rule's revision on a row of its own and no average, as the operator ordered.
            // see: Home's past ideas card draws a row for each running rule's revision with its index's fund over its own days and no average
            region.Append(RulesTable(past, view.Reading.Word));
            region.Append(SameFigures.Apart);
            region.Append(past.Early ? Invariant($"<p class=\"home-early\">{Escaped(EarlyLine)}</p>") : string.Empty);
            // Nothing to count on a night before any strategy ran the settings it runs now.
            region.Append(past.Rules.Count > 0 && past.Rules.All(rule => rule.NewFrom is not null)
                ? string.Empty
                : Invariant($"<p class=\"home-system\" data-system-closed=\"{past.Closed}\" data-made-money=\"{past.Won}\" data-lost=\"{past.Lost}\" data-together=\"{past.Together.ToString("0.00", CultureInfo.InvariantCulture)}\">{SystemLine(past, view.Reading.Code)} <a href=\"{PaperClosedRoute}?{Universes.Query}={view.Reading.Word}\">{PaperClosedEntry}</a> lists each.</p>"));
        }
        else
        {
            region.Append("<div><p class=\"card-summary\" data-past=\"none\">No idea has been bought on paper on this index yet.</p></div>");
        }

        region.Append("</div></section>");

        // How it works.
        region.Append("<section class=\"card\" id=\"how\"><div class=\"card-h\"><div><div class=\"lbl\">How it works</div><h2>The ideas the rules look for, in one picture each</h2></div></div><div class=\"card-b home-learn\">");
        region.Append(Invariant($"<a href=\"{TonightHref(view.Reading, SetupFamilies.Pullback)}\"><svg viewBox=\"0 0 200 56\" aria-hidden=\"true\"><polyline class=\"ln pullback\" points=\"0,50 30,38 60,24 85,14 105,30 120,36 135,28 165,16 200,6\"></polyline><line class=\"lvl\" x1=\"0\" y1=\"36\" x2=\"200\" y2=\"36\"></line></svg><b>Bounce in an uptrend</b><span>A rising stock dips to a price where buyers stepped in before.</span></a>"));
        region.Append(Invariant($"<a href=\"{TonightHref(view.Reading, BreakoutRule.Name)}\"><svg viewBox=\"0 0 200 56\" aria-hidden=\"true\"><polyline class=\"ln breakout\" points=\"0,34 25,28 50,35 75,29 100,33 125,28 150,31 170,16 200,6\"></polyline><line class=\"lvl\" x1=\"0\" y1=\"26\" x2=\"200\" y2=\"26\"></line></svg><b>New high</b><span>A stock breaks above months of ceiling on heavy buying.</span></a>"));
        region.Append(Invariant($"<a href=\"{TonightHref(view.Reading, DriftRule.Name)}\"><svg viewBox=\"0 0 200 56\" aria-hidden=\"true\"><polyline class=\"ln drift\" points=\"0,46 40,44 80,47 95,22 120,20 150,15 175,11 200,8\"></polyline><line class=\"lvl\" x1=\"88\" y1=\"2\" x2=\"88\" y2=\"54\"></line></svg><b>Strong earnings</b><span>A company beats expectations and the price keeps drifting up.</span></a>"));
        region.Append(Invariant($"<a href=\"{TonightHref(view.Reading, ImprovingRule.Name)}\"><svg viewBox=\"0 0 200 56\" aria-hidden=\"true\"><rect class=\"bar\" x=\"10\" y=\"34\" width=\"26\" height=\"20\" opacity=\".45\"></rect><rect class=\"bar\" x=\"52\" y=\"26\" width=\"26\" height=\"28\" opacity=\".6\"></rect><rect class=\"bar\" x=\"94\" y=\"18\" width=\"26\" height=\"36\" opacity=\".8\"></rect><rect class=\"bar\" x=\"136\" y=\"8\" width=\"26\" height=\"46\"></rect></svg><b>Getting stronger as a business</b><span>Its official filings show sales, profits and finances improving.</span></a>"));
        region.Append("</div></section>");

        // The way to Plans, and the disclaimer beneath everything.
        region.Append(Invariant($"<div class=\"home-foot\"><span>{Escaped(marks.Copying ? CopyFootLine : FootLine)}</span><a class=\"go\" href=\"{TonightHref(view.Reading)}\">Open the full Plans page</a></div>"));
        region.Append(Invariant($"<p class=\"home-disclaimer\">{Escaped(Disclaimer)}</p>"));
        region.Append("</section>");

        // see: A rule's revision is a run of its registrations stating the same settings, and every trade belongs to the revision that listed it
        var drawn = ReaderText.Revisions(region.ToString());

        return view.Newest is null ? drawn : PlansOfTheNight(drawn, view.Night, every: true);
    }

    // An earlier night's Home and Plans open that night's own Plans wherever they name a plan or a setup, and Home wherever it
    // names Plans at all: the newest night may hold no plan for the stock, and its page would then open another stock's. The way
    // back to the newest night on Plans itself is left as it is.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    public static string PlansOfTheNight(string drawn, DateOnly night, bool every = false)
    {
        var page = "href=\"" + NightRoute + Cards.Day(night) + "?";
        var plans = System.Text.RegularExpressions.Regex.Replace(drawn, "href=\"" + MarkRenderer.PlanRoute + "([^\"?]+)\\?([^\"]*)\"", page + "$2&amp;plan=$1\"");

        return System.Text.RegularExpressions.Regex.Replace(plans, "href=\"" + TonightRoute + "\\?([^\"]*" + (every ? string.Empty : HomeSetupKey + "=") + ")", page + "$1");
    }

    // On the operator's answers of 2026-11-16, item 1a: tonight's ideas counted apart, those bought at the next session's open,
    // named from the calendar, and those bought only on a dip; as it read before where tonight holds none.
    // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
    public static string IdeasTitle(HomeView view)
    {
        var onDip = OnDipOf(view);
        var whose = view.Newest is null ? "Latest ideas" : "Ideas of the night of " + view.Night.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        // A night some strategies ran older settings counts none of theirs, so it says whose ideas it holds none of.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        if (view.IdeasCount == 0 && RunningSettings.NewSince(view.Reading.Code, view.Night).Count > 0)
        {
            return whose + ": none from the settings running now";
        }

        // Those the next morning's news holds back are counted among them and said apart, since that morning buys none of them.
        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        var heldBack = IdeasNews(view).Count(news => news is { Held: true });
        var held = heldBack == 0
            ? string.Empty
            : (heldBack < view.IdeasCount ? Invariant($", {heldBack} of them ") : heldBack == 1 ? ", " : ", all ") + ByTheNews;

        return MarkRenderer.ToBuyCounted(view.IdeasCount - onDip, onDip, view.Night) is { } counted
            ? whose + ": " + counted + held
            : Invariant($"{whose}: {view.IdeasCount} {(view.IdeasCount == 1 ? "stock" : "stocks")} to buy {(view.Newest is null ? view.OpensOn : MarkRenderer.NextSessionOwned(view.Night).Replace("'s", string.Empty, StringComparison.Ordinal))} morning");
    }

    // An earlier night's ideas, as the small words above their heading name them.
    public const string EarlierIdeas = "An earlier night's ideas";

    // Why the night drawn holds no idea to buy: the newest night's as the latest, an earlier one's under its own date.
    static string NoIdeasWords(HomeView view)
    {
        var why = view.Watching.Count > 0 ? WatchedOnly : view.NoIdeas ?? "Nothing qualified on the latest night.";

        return view.Newest is null
            ? "No new ideas from the latest night. " + why
            : "No new ideas on the night of " + view.Night.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + ". " + why.Replace("tonight", "that night", StringComparison.Ordinal).Replace("the latest night", "that night", StringComparison.Ordinal);
    }

    // From the operator's correction of 2026-11-23 the cards of the stocks met again tonight split in two: those whose earlier
    // order still waits, which their order's card in the carousel carries, and the rest, each a row of its own.
    // see: On Home a stock its setup's rules met again is drawn once, on its waiting order's card or as a bought trade's one-line row
    public static (IReadOnlyList<DecisionCardView> Waiting, IReadOnlyList<DecisionCardView> Held) MetAgainOf(HomeView view)
    {
        DecisionCardView[] waiting = [.. view.HeldAgain.Where(card => card.HeldAgain is { Ordered: false } && view.StillWaiting.Any(order => MarkRenderer.AgainOf(order, [card]) is not null))];
        DecisionCardView[] held = [.. view.HeldAgain.Where(card => card.HeldAgain is { Ordered: false } && !waiting.Contains(card))];

        return (waiting, held);
    }

    // From the operator's ruling of 2026-12-05 each stock another setup holds whose own setup's rule ordered it tonight, one of
    // tonight's ideas of its own setup.
    // see: A rule's own account buys a stock another rule's account holds, and Home and Plans draw it as an idea also held by that rule
    public static IReadOnlyList<DecisionCardView> AlsoHeldOf(HomeView view) =>
        [.. view.HeldAgain.Where(card => card.HeldAgain is { Ordered: true })];

    // Tonight's ideas bought only on a dip: the new picks waiting for a price, and the stocks another setup holds whose own
    // setup's rule ordered them at a price. One bought at the next open inside a range waits for no dip.
    public static int OnDipOf(HomeView view) =>
        view.Ideas.Count(idea => idea.Zone is { Ranged: false }) + AlsoHeldOf(view).Count(card => card.HeldAgain!.OrderedOnADip);

    // What was read of the news of each idea to buy the heading counts, tonight's own and those another setup holds too.
    public static IReadOnlyList<EquityBrief.Core.OrderNews.OrderNewsSaid?> IdeasNews(HomeView view) =>
        [.. view.Ideas.Select(idea => view.NewsOf(idea.Family, idea.Ticker)), .. AlsoHeldOf(view).Select(card => view.NewsOf(card.Family, card.Ticker))];

    // The marks at the right of an idea's header: that another setup holds its stock too, and that the news holds its order back.
    static string IdeaMarks(string? also, EquityBrief.Core.OrderNews.OrderNewsSaid? news)
    {
        var marks = (also is null ? string.Empty : Invariant($"<b class=\"wo-again wo-also\">{Escaped(also)}</b>")) + (news is { Held: true } ? MarkRenderer.HeldBackMark() : string.Empty);

        return also is not null && news is { Held: true } ? "<div class=\"home-marks\">" + marks + "</div>" : marks;
    }

    // Tonight's ideas the night's list held back for another setup's trade, its own setup's rule ordering each all the same.
    public static string AlsoIdea(DecisionCardView card, string? company, string universeWord = "500", EquityBrief.Core.OrderNews.OrderNewsSaid? news = null)
    {
        var held = card.HeldAgain!;
        var also = held.AlsoWords;

        return Invariant($"<article class=\"home-idea fam-edge also-held\" data-family=\"{Escaped(card.Family)}\" data-ticker=\"{Escaped(card.Ticker)}\" data-also-held=\"{Escaped(also is null ? string.Empty : held.Family)}\">")
            + Invariant($"<div class=\"home-idea-h\"><div><div class=\"home-ticker\">{Escaped(card.Ticker)}</div>{CompanyName.Drawn(company, "home-co", "div")}</div>{IdeaMarks(also, news)}</div>")
            + Invariant($"<p class=\"again-line\">{Escaped(held.Line(card.Ticker, card.Family))}</p>")
            + (news is null ? string.Empty : OrderNewsLine.Drawn(news))
            + MarkRenderer.AgainFold(card, MarkRenderer.QualifiedHeading)
            + Invariant($"<a class=\"home-plan\" href=\"{Escaped(MarkRenderer.PlanHref(card.Ticker, universeWord))}\">See the plan</a></article>");
    }

    // The rows of the stocks met again while a trade holds them: the stock and its company, the setup and the day it bought
    // it, "Already held, not bought again" and the way to its trade on Paper trading; the heading counts them, and nothing is
    // drawn where none is held.
    public static string HeldAgainRows(IReadOnlyList<DecisionCardView> cards, UniverseChoice reading, IReadOnlyDictionary<string, string> companies)
    {
        if (cards.Count == 0)
        {
            return string.Empty;
        }

        var heading = cards.All(card => card.HeldAgain is { Bought: true }) ? HeldAgainView.Group : HeldAgainView.NoteGroup;
        var paper = PaperAccountsRoute + "?" + Universes.Query + "=" + reading.Word;
        var body = new StringBuilder(Invariant($"<div class=\"held-again held-rows\" data-held-again=\"{cards.Count}\"><h5>{Escaped(heading)} ({cards.Count})</h5><ul class=\"held-list\">"));

        foreach (var card in cards)
        {
            var held = card.HeldAgain!;
            var setup = SetupFamilies.Named(held.Family)?.Label ?? held.Family;
            var when = held.Bought
                ? (held.BoughtOn ?? held.Night) is { } bought ? "bought " + bought.ToString("d MMM", CultureInfo.InvariantCulture) : "bought on an earlier night"
                : held.Ended is not null ? (held.Night is { } listed ? "listed " + listed.ToString("d MMM", CultureInfo.InvariantCulture) : "listed on an earlier night") + ", its order ended"
                : held.Night is { } placed ? "order placed " + placed.ToString("d MMM", CultureInfo.InvariantCulture) : "order placed on an earlier night";

            body.Append(Invariant($"<li class=\"held-row\" data-ticker=\"{Escaped(card.Ticker)}\" data-family=\"{Escaped(card.Family)}\" data-held-by=\"{Escaped(held.Family)}\" data-bought=\"{(held.Bought ? "true" : "false")}\"><a class=\"home-ticker name-link\" href=\"#/chart/{Uri.EscapeDataString(card.Ticker)}\">{Escaped(card.Ticker)}</a>"));
            body.Append(CompanyName.Drawn(companies.GetValueOrDefault(card.Ticker), "held-co"));
            // An order that ended left no plan on Plans and no trade on Paper trading, so its row offers neither.
            var ways = held.OnPlans ? Invariant($"<a class=\"home-plan held-plan\" href=\"{Escaped(MarkRenderer.PlanHref(card.Ticker, reading.Word))}\">See the plan</a><a class=\"held-go\" href=\"{paper}\">See its trade on Paper trading</a>") : string.Empty;

            body.Append(Invariant($"<span class=\"held-by\">{Escaped(setup)}, {Escaped(when)}</span><b class=\"held-label\">{Escaped(held.Labelled)}</b>{ways}</li>"));
        }

        return body.Append("</ul></div>").ToString();
    }

    // One of the day's three tiles: a dot and a word, so colour is never the only sign, and the line saying what it means.
    static string Signal(string key, string label, string tone, string word, string meaning, bool plainWord = false) =>
        Invariant($"<div class=\"home-signal\" data-signal=\"{key}\" data-tone=\"{tone}\"><span class=\"st-label\"><span class=\"home-dot {tone}\" aria-hidden=\"true\"></span>{Escaped(label)}</span><span class=\"home-word{(plainWord ? string.Empty : " " + tone)}\">{Escaped(word)}</span><span class=\"home-meaning\">{Escaped(meaning)}</span></div>");

    // "Showing the picks of the night of 20 Nov 2026, not the latest."
    public static string PastNightWords(DateOnly night) =>
        "Showing the picks of the night of " + night.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + ", not the latest.";

    // "See all 5 of the latest ideas with their full plans", or an earlier night's, or one idea's.
    public static string AllIdeasLink(int every, bool past = false) =>
        every == 1 ? "See it with its full plan" : Invariant($"See all {every} of {(past ? "that night's" : "the latest")} ideas with their full plans");

    // The heading of a setup's record on Home, in the operator's words.
    public static string HeaderRecordHeading(UniverseChoice reading, string family) =>
        Invariant($"Its record on the {reading.Name}, against buying {Core.Paper.LeadWords.Stocks(family)} {(Core.Ledger.BookSetups.IsBook(family) ? "over the same days" : "the same way")}");

    // Tonight's setups one at a time: a row of chips, each with its setup's colour, its name as Home words it and its count, the
    // ideas to buy's setups first and the watched after them in the page's order, and at its right how many ideas in how many
    // setups; beneath it each setup's header and cards, the first chosen and the rest hidden until their chip is. A watched
    // setup says above its header what watching means.
    // see: Home's ideas show one setup at a time, chosen from a row of chips each with its setup's colour and count
    public static string SetupSwitcher(HomeView view, bool copying)
    {
        // From the operator's correction of 2026-11-25, items 5 and 6, each stock its setup's rules met again tonight while its
        // order waits stands among tonight's ideas under its setup, counted apart from the new ones.
        // see: A stock its setup's rules met again while its order waits stands among tonight's ideas, its waiting card keeping only its mark
        (DecisionCardView Card, WaitingOrderView Order)[] again = copying ? [] : AgainIdeasOf(view);
        var also = AlsoHeldOf(view);
        var groups = view.Ideas.Select(idea => idea.Family).Concat(also.Select(card => card.Family)).Concat(again.Select(one => one.Card.Family)).Distinct(StringComparer.Ordinal)
            .Select(family => (Family: family, Watched: false, Ideas: view.Ideas.Where(idea => idea.Family == family).ToArray(), Again: again.Where(one => one.Card.Family == family).ToArray(), Also: also.Where(card => card.Family == family).ToArray()))
            .Concat(view.Watching.GroupBy(idea => idea.Family, StringComparer.Ordinal).Select(group => (Family: group.Key, Watched: true, Ideas: group.ToArray(), Again: Array.Empty<(DecisionCardView Card, WaitingOrderView Order)>(), Also: Array.Empty<DecisionCardView>())))
            .ToArray();

        if (groups.Length == 0)
        {
            return string.Empty;
        }

        var watchingLine = WatchingLine(view.Watching, view.Reading);
        var html = new StringBuilder(Invariant($"<div class=\"setup-switch\" data-setups=\"{groups.Length}\"><div class=\"setup-switch-bar\" role=\"radiogroup\" aria-label=\"Choose a setup\">"));

        for (var at = 0; at < groups.Length; at++)
        {
            var (family, watched, ideas, metAgain, alsoHeld) = groups[at];
            var key = Escaped(family + (watched ? "-watched" : string.Empty));
            var fam = Escaped(family);

            html.Append(Invariant($"<input type=\"radio\" class=\"setup-switch-input\" name=\"home-setup\" id=\"setup-switch-{key}\" value=\"{key}\"{(at == 0 ? " checked" : string.Empty)}>"));
            html.Append(Invariant($"<label class=\"setup-switch-chip\" for=\"setup-switch-{key}\" data-family=\"{fam}\" data-setup=\"{key}\"><span class=\"fam-swatch\" data-family=\"{fam}\"></span>{Escaped(MarkRenderer.FamilyName(family))}{(watched ? " (watched)" : string.Empty)}<span class=\"setup-switch-count\">{Escaped(ChipCount(ideas.Length + alsoHeld.Length, metAgain.Length))}</span></label>"));
        }

        html.Append(Invariant($"<span class=\"setup-switch-hint\">{Escaped(SwitcherHint(view.Ideas.Count + also.Count, groups.Count(group => !group.Watched), view.Watching.Count, groups.Count(group => group.Watched), again.Length, view.Newest is not null))}</span></div>"));

        for (var at = 0; at < groups.Length; at++)
        {
            var (family, watched, ideas, metAgain, alsoHeld) = groups[at];

            html.Append(Invariant($"<div class=\"setup-switch-panel\" data-setup=\"{Escaped(family + (watched ? "-watched" : string.Empty))}\"{(at == 0 ? string.Empty : " hidden")}>"));
            html.Append(watched && watchingLine is not null ? watchingLine : string.Empty);
            html.Append(Invariant($"<div class=\"home-ideas\" data-group=\"{(watched ? "watch" : "buy")}\">"));
            html.Append(SetupGroups(ideas, copying, view.Reading, watched, view.Night, watched ? null : view.Since, metAgain, family, view.HeldCompanies, alsoHeld, view.NewsOf));
            html.Append("</div></div>");
        }

        return html.Append("</div>").ToString();
    }

    // Each card of tonight's whose stock its setup's rules met again while its earlier order still waits, with that order.
    public static (DecisionCardView Card, WaitingOrderView Order)[] AgainIdeasOf(HomeView view) =>
    [
        .. MetAgainOf(view).Waiting
            .Select(card => (Card: card, Order: view.StillWaiting.FirstOrDefault(order => MarkRenderer.AgainOf(order, [card]) is not null)))
            .Where(one => one.Order is not null)
            .Select(one => (one.Card, one.Order!)),
    ];

    // A setup chip's count: its new ideas, and from the operator's correction of 2026-11-25, item 6, "4 new · 1 again" where
    // any stock met its rules again.
    public static string ChipCount(int fresh, int again) =>
        again == 0 ? fresh.ToString(CultureInfo.InvariantCulture) : Invariant($"{fresh} new · {again} again");

    // "4 latest ideas in 3 setups", an earlier night's named no latest, with the stocks met again and the picks watched after
    // them where any are.
    public static string SwitcherHint(int ideas, int setups, int watched, int watchedSetups, int again = 0, bool past = false) =>
        (ideas > 0 ? Invariant($"{ideas} {(past ? string.Empty : "latest ")}{(ideas == 1 ? "idea" : "ideas")} in {setups} {(setups == 1 ? "setup" : "setups")}") : string.Empty)
        + (again > 0 ? Invariant($"{(ideas > 0 ? ", " : string.Empty)}{again} met the rules again") : string.Empty)
        + (watched > 0 ? Invariant($"{(ideas > 0 || again > 0 ? ", " : string.Empty)}{watched} {(watched == 1 ? "pick" : "picks")} watched in {watchedSetups} {(watchedSetups == 1 ? "setup" : "setups")}") : string.Empty);

    // Each setup's picks under one header, in the order the page gives them: its tag and colour, its revision and how many it
    // picked tonight, the sentence its cards share, its verdict, for a watched setup why it is not bought, and its record; then
    // its cards, a carousel where it holds more than one, four across on a wide screen and one at a time on a phone.
    // see: Home draws each setup's ideas under one header saying once what they share, its cards a carousel beneath it
    public static string SetupGroups(IReadOnlyList<HomeIdea> ideas, bool copying, UniverseChoice reading, bool watched, DateOnly? night, IReadOnlyDictionary<string, string>? since, IReadOnlyList<(DecisionCardView Card, WaitingOrderView Order)>? again = null, string? againFamily = null, IReadOnlyDictionary<string, string>? companies = null, IReadOnlyList<DecisionCardView>? alsoHeld = null, Func<string, string, EquityBrief.Core.OrderNews.OrderNewsSaid?>? newsOf = null)
    {
        var html = new StringBuilder();
        var families = ideas.Select(idea => idea.Family).Concat((again is { Count: > 0 } || alsoHeld is { Count: > 0 }) && againFamily is { } only ? [only] : []).Distinct(StringComparer.Ordinal);

        foreach (var key in families)
        {
            HomeIdea[] cards = [.. ideas.Where(idea => idea.Family == key)];
            (DecisionCardView Card, WaitingOrderView Order)[] metAgain = [.. (again ?? []).Where(one => one.Card.Family == key)];
            DecisionCardView[] also = [.. (alsoHeld ?? []).Where(card => card.Family == key)];
            var first = cards.FirstOrDefault();
            var family = Escaped(key);
            var header = "idea-setup-" + key + (watched ? "-watched" : string.Empty);
            var shared = first is not null && cards.Select(idea => idea.Why).Distinct(StringComparer.Ordinal).Count() == 1 ? first.Why : null;
            var fresh = cards.Length + also.Length;
            var total = fresh + metAgain.Length;
            var rolling = total > 1;
            var counted = (fresh > 0 || metAgain.Length == 0 ? Invariant($"{fresh} {(watched ? fresh == 1 ? "pick" : "picks" : fresh == 1 ? "idea" : "ideas")} tonight") : string.Empty)
                + (metAgain.Length > 0 ? Invariant($"{(fresh > 0 ? ", " : string.Empty)}{metAgain.Length} met the rules again") : string.Empty);

            html.Append(Invariant($"<div class=\"idea-setup wo\" id=\"{Escaped(header)}\" data-family=\"{family}\" data-setup-ideas=\"{fresh}\" data-setup-again=\"{metAgain.Length}\" data-carousel=\"{(rolling ? "true" : "false")}\">"));
            html.Append(Invariant($"<div class=\"idea-setup-h fam-edge\" data-family=\"{family}\"><div class=\"idea-setup-t\">{MarkRenderer.FamilyMark(key)}{RevisionTags.For(key, night ?? DateOnly.MaxValue)}<span class=\"idea-setup-n\">{Escaped(counted)}</span></div>"));
            html.Append(shared is null ? string.Empty : Invariant($"<p class=\"home-why\" data-shared>{(watched ? Invariant($"<b>{PickedLabel}</b> ") : string.Empty)}{Escaped(shared)}</p>"));

            if (first is not null)
            {
                html.Append(VerdictLine(first, reading));

                // A watched setup says once why its picks are not bought.
                // see: Home says in plain words why a pick is an idea to buy or watched and how it was tested, too few past picks said in the operator's words
                html.Append(watched ? Invariant($"<p class=\"home-why-not\"><b>{Escaped(NotBuyingLabel)}</b> {Escaped(NotBuyingLine(first, reading))}</p>") : string.Empty);
                html.Append(first.LongRecord is { } record && record.State != "unread"
                    ? MarkRenderer.PeriodsBox(record, HeaderRecordHeading(reading, key), MarkRenderer.HeaderRecordNote)
                    : string.Empty);
            }

            html.Append("</div>");

            if (rolling)
            {
                html.Append(Invariant($"<div class=\"wo-head idea-setup-nav\"><span></span><div class=\"wo-nav\"><span class=\"wo-count\" aria-live=\"polite\" data-wo-count>1 to {Math.Min(MarkRenderer.WaitingInView, total)} of {total}</span><button type=\"button\" class=\"wo-arrow\" data-wo-step=\"-1\" aria-label=\"Show the ideas before these\" disabled>&#8249;</button><button type=\"button\" class=\"wo-arrow\" data-wo-step=\"1\" aria-label=\"Show the ideas after these\">&#8250;</button></div></div>"));
            }

            html.Append(rolling
                ? Invariant($"<div class=\"wo-track\" tabindex=\"0\" role=\"group\" aria-label=\"{Escaped(MarkRenderer.FamilyName(key))}: tonight's {(watched ? "picks watched" : "ideas")}\" data-wo-track>")
                : "<div class=\"wo-grid\">");

            foreach (var idea in cards)
            {
                html.Append(Idea(idea, copying, reading, watched, header, shared is not null, night, since?.GetValueOrDefault(idea.Family + "|" + idea.Ticker), newsOf?.Invoke(idea.Family, idea.Ticker)));
            }

            foreach (var card in also)
            {
                html.Append(AlsoIdea(card, companies?.GetValueOrDefault(card.Ticker), reading.Word, newsOf?.Invoke(card.Family, card.Ticker)));
            }

            foreach (var (card, order) in metAgain)
            {
                html.Append(AgainIdea(card, order, companies?.GetValueOrDefault(card.Ticker) ?? order.Company, reading.Word));
            }

            html.Append("</div></div>");
        }

        return html.ToString();
    }

    // From the operator's correction of 2026-11-25, item 5: a stock its setup's rules picked again tonight while its earlier order
    // still waits, as a card of tonight's ideas marked "Met the rules again": the standing order and tonight's would-be price in
    // one line, tonight's checks folded, and See the plan opening its plan on Tonight, the one its order's night stored.
    // see: A stock its setup's rules met again while its order waits stands among tonight's ideas, its waiting card keeping only its mark
    // see: See the plan opens the stock's plan on Tonight at its own address
    public static string AgainIdea(DecisionCardView card, WaitingOrderView order, string? company, string universeWord = "500") =>
        Invariant($"<article class=\"home-idea fam-edge again-idea\" data-family=\"{Escaped(card.Family)}\" data-ticker=\"{Escaped(card.Ticker)}\" data-again=\"true\" data-listed=\"{order.Listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\">")
        + Invariant($"<div class=\"home-idea-h\"><div><div class=\"home-ticker\">{Escaped(card.Ticker)}</div>{CompanyName.Drawn(company, "home-co", "div")}</div><b class=\"wo-again\">{Escaped(HeldAgainView.AgainMark)}</b></div>")
        + Invariant($"<p class=\"again-line\">{Escaped(MarkRenderer.AgainLine(order, card))}</p>")
        + MarkRenderer.AgainFold(card)
        + Invariant($"<a class=\"home-plan\" href=\"{Escaped(MarkRenderer.PlanHref(card.Ticker, universeWord))}\">See the plan</a></article>");

    // A pick's card under its setup's header: what is its own, an idea to buy or a pick watched whose buy price reads as bought
    // on paper, its setup's record in one line with the way up to the header; from 24.15 on a past night with its line on what
    // has happened since; and what was read of its order's news for the next morning, right above its prices.
    static string Idea(HomeIdea idea, bool copying, UniverseChoice reading, bool watched, string header, bool sharedWhy, DateOnly? night = null, string? since = null, EquityBrief.Core.OrderNews.OrderNewsSaid? news = null)
    {
        var card = new StringBuilder();
        var family = Escaped(idea.Family);
        var buying = watched ? "Paper buy" : "Buy";

        card.Append(Invariant($"<article class=\"home-idea fam-edge{(watched ? " watched" : string.Empty)}\" data-family=\"{family}\" data-ticker=\"{Escaped(idea.Ticker)}\"{(idea.OrderKey is { } order ? Invariant($" data-key=\"{Escaped(order)}\"") : string.Empty)}>"));
        card.Append(Invariant($"<div class=\"home-idea-h\"><div><div class=\"home-ticker\">{Escaped(idea.Ticker)}</div>{CompanyName.Drawn(idea.Company, "home-co", "div")}</div>{IdeaMarks(null, news)}</div>"));
        card.Append(since is { } happened ? Invariant($"<p class=\"home-since\" data-since><b>Since then:</b> {Escaped(happened)}</p>") : string.Empty);

        // A card's sentence where its setup's cards do not all share one.
        card.Append(sharedWhy
            ? string.Empty
            : watched
                ? Invariant($"<p class=\"home-why\"><b>{PickedLabel}</b> {Escaped(idea.Why)}</p>")
                : Invariant($"<p class=\"home-why\">{Escaped(idea.Why)}</p>"));

        // A watched card's plan that its kind's test recommends, priced on its own levels and not traded.
        // see: A watched pick on Home draws the plan the long test recommends for its kind of pick, priced on its own levels and not traded
        card.Append(watched && idea.Alternative is { } alternative ? AlternativeBlock(alternative, reading) : string.Empty);

        // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
        var read = news is null ? string.Empty : OrderNewsLine.Drawn(news);

        // From the 22.16 correction of 2026-11-09 a plan that buys at a zone: the price it waits for, the close that sells it,
        // its target or its time limit, and beneath them how long the buy waits from tonight's close.
        // see: A plan that buys at a zone draws the price it waits for and how long it waits beside tonight's close on every card
        // From the 23.10 correction of 2026-11-10 a plan whose stock's levels set no buy price tonight draws no prices, only why.
        if (idea.Zone is { NoBuy: true })
        {
            card.Append(Invariant($"<p class=\"home-cond\" data-no-buy=\"true\">{Escaped(MarkRenderer.NoBuyTonight)}</p>"));
        }
        else if (idea.Zone is { } zone)
        {
            // On the operator's answers of 2026-11-16, item 1b: a new pick that waits for a price says in a box that it is bought
            // only if the price falls to it by its last day.
            // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
            card.Append(!watched && night is { } placed ? Invariant($"<p class=\"wo-box\" data-zone-box>{Escaped(MarkRenderer.ZoneBox(zone, placed, news))}</p>") : string.Empty);
            card.Append(read);
            card.Append(zone.Sale is { } parted ? MarkRenderer.SalePartsMark(parted) : string.Empty);
            card.Append("<div class=\"home-prices\">");
            card.Append(Invariant($"<div><span>{buying} {(zone.Ranged ? "at up to" : "if it dips to about")}</span><b>{Dollars(zone.Price)}</b></div>"));
            card.Append(Invariant($"<div><span>Sell if it closes below</span><b class=\"stop\"{FactMark(StopFact)}>{(idea.Stop is { } below ? Dollars(below) : NoFigure)}</b>{(idea.Stop is { } under ? PlanOddsMark.Distance(zone.Price, under, idea.Odds) : string.Empty)}</div>"));

            // From the 23.10 correction of 2026-11-13 the sale the plan was registered with, worked from the price it waits for.
            // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
            if (zone.Sale is { } sale)
            {
                var probable = PlanOddsMark.ProbableRow(zone.Price, idea.Odds);

                var lines = MarkRenderer.PlanSaleLines(sale);

                // The line its take-profit stands on, or the rising price it sells under where it takes none.
                var taking = lines.FirstOrDefault(line => line is { Key: "target", Price: not null }) ?? lines.FirstOrDefault(line => line.Key == "trail");

                foreach (var line in lines)
                {
                    // The probable price stands right under the take-profit, or where the plan takes none before its time limit.
                    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
                    if (line.Key == "limit" && probable.Length > 0)
                    {
                        (card, probable) = (card.Append(probable), string.Empty);
                    }

                    // see: A plan card draws its distances and random bar from the night's own rows before its past setups are worked
                    card.Append(Invariant($"<div data-sale=\"{line.Key}\"><span>{Escaped(line.Label)}</span><b class=\"aim\"{(line == taking ? FactMark(TakeProfitFact) : string.Empty)}>{Escaped(line.Value)}</b>{(line.Price is { } selling ? PlanOddsMark.Distance(zone.Price, selling, idea.Odds) : string.Empty)}{(line.Note is { } note ? Invariant($"<span class=\"sale-note\">{Escaped(note)}</span>") : string.Empty)}</div>"));

                    if (line.Key == "target" && probable.Length > 0)
                    {
                        (card, probable) = (card.Append(probable), string.Empty);
                    }
                }

                card.Append(probable);
            }
            else
            {
                card.Append(idea.Target is { } aimed
                    ? Invariant($"<div><span>{TakeProfitView.Label}</span><b class=\"aim\"{FactMark(TakeProfitFact)}>{Dollars(aimed)}</b>{PlanOddsMark.Distance(zone.Price, aimed, idea.Odds)}</div>") + PlanOddsMark.ProbableRow(zone.Price, idea.Odds)
                    : PlanOddsMark.ProbableRow(zone.Price, idea.Odds) + Invariant($"<div><span>Otherwise sell after</span><b class=\"aim\">{(zone.Sessions is { } sessions ? Invariant($"{sessions} trading days") : NoFigure)}</b></div>"));
            }

            card.Append("</div>");
            card.Append(zone.Sale is { HoldsToItsLimit: true } ? Invariant($"<p class=\"home-cond\" data-time-record>{Escaped(MarkRenderer.TimeLimitRecordWords(idea.LongRecord))}</p>") : string.Empty);

            // From the operator's order of 2026-11-24, item 7, the close and the wait said once, in the box above, on a new idea's
            // card; a watched card, which draws no box, keeps the line.
            card.Append(watched || night is null ? Invariant($"<p class=\"home-cond\">{Escaped(MarkRenderer.ZoneWaitLine(zone))}</p>") : string.Empty);
        }
        else
        {
            card.Append(read);
            card.Append(PricesOf(idea, buying, night, news));
        }

        // How the plan tends to end, under its prices.
        // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
        card.Append(idea.Odds is { } odds && idea.Zone is not { NoBuy: true } ? PlanOddsMark.Block(odds)
            : idea.Odds is null && EquityBrief.Core.Loop.PlanOdds.SellsWithNoTimeLimit(idea.Family) ? PlanOddsMark.None(EquityBrief.Core.Loop.PlanOdds.NoTimeLimit(idea.SellsWhen))
            : string.Empty);
        card.Append(MarkRenderer.HomeEntryCheckLine(idea.EntryCheck, idea.Ticker));
        card.Append(MarkRenderer.SetupRecordShort(idea.LongRecord, header));

        return Rest(idea, card, copying, reading);
    }

    // An idea's three prices bought at the next open, its buy named as a paper buy on a watched pick's card. A book's order the news
    // holds back on the first of its two mornings says when it may still buy.
    static string PricesOf(HomeIdea idea, string buying, DateOnly? night, EquityBrief.Core.OrderNews.OrderNewsSaid? news)
    {
        var card = new StringBuilder();

        string Within(decimal top) => night is { } placed
            ? BookOrderWords.Buys(top, idea.Floor, PlanOrderWords.LastDay(placed, EquityBrief.Core.Loop.BuyRanges.OrderSessions), onItsNight: true, heldFirst: false, news)
            : EquityBrief.Core.Loop.BookRanges.CardWords(top, idea.Floor);

        card.Append("<div class=\"home-prices\">");
        // From the 24.0 correction of 2026-11-20 the buy at the open with the last close beside it, never a price it opens at.
        // see: No line states or implies the price a stock will open at, and a buy at the open buys at whatever price it opens
        card.Append(idea is { Ranged: true, Buy: { } ceiling }
            ? Invariant($"<div><span>{buying} at up to</span><b>{Dollars(ceiling)}</b><span class=\"aim-from\">{Escaped(Within(ceiling))}</span></div>")
            : Invariant($"<div><span>{buying} at the next open, at whatever price it opens; last close</span><b>{(idea.Buy is { } buy ? Dollars(buy) : NoFigure)}</b></div>"));
        // On the operator's ruling of 2026-11-15 on the review of PR 699 a book's buy draws the stop its card placed, and how it
        // sells only on a night before its card held one.
        // see: A book's pick draws the stop and the take-profit its exit places, worked from the close it was chosen at
        card.Append(Planless(idea.Family) && idea.Stop is { } placed
            ? Invariant($"<div><span>{TakeProfitView.AddedStopLabel}</span><b class=\"stop\"{FactMark(StopFact)}>{Dollars(placed)}</b>{(idea.Buy is { } chosenAt ? PlanOddsMark.Distance(chosenAt, placed, idea.Odds) : string.Empty)}{(idea.TakeProfit?.AddedStopLine is { } under ? Invariant($"<span class=\"aim-from\">{Escaped(under)}</span>") : string.Empty)}</div>")
            : idea.Family == ImprovingRule.Name
            ? Invariant($"<div><span>Sell when</span><b class=\"stop\">{FilingsWeaken}</b></div>")
            : Planless(idea.Family)
            ? Invariant($"<div><span>Sell when</span><b class=\"stop\">{idea.SellsWhen}</b></div>")
            : Invariant($"<div><span>Sell if it falls to</span><b class=\"stop\"{FactMark(StopFact)}>{(idea.Stop is { } stop ? Dollars(stop) : NoFigure)}</b>{(idea.Buy is { } from && idea.Stop is { } gives ? PlanOddsMark.Distance(from, gives, idea.Odds) : string.Empty)}</div>"));

        // From the operator's order of 2026-11-14 the price it takes profit at, and the line saying where it came from.
        // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
        card.Append(idea.TakeProfit is { } taking
            ? Invariant($"<div><span>{taking.LabelText}</span><b class=\"aim\"{FactMark(TakeProfitFact)}>{Dollars(taking.Price)}</b>{(idea.Buy is { } paid ? PlanOddsMark.Distance(paid, taking.Price, idea.Odds) : string.Empty)}{(taking.Line is { } said ? Invariant($"<span class=\"aim-from\">{Escaped(said)}</span>") : string.Empty)}</div>")
                + (taking is { Half: true, OtherHalf: { } other } ? Invariant($"<div><span>{TakeProfitView.OtherHalfLabel}</span><b class=\"aim\">{Escaped(other)}</b>{(taking.OtherHalfLine is { } moves ? Invariant($"<span class=\"aim-from\">{Escaped(moves)}</span>") : string.Empty)}</div>") : string.Empty)
            : idea.Rises
                ? Invariant($"<div><span>{MarkRenderer.TrailLabel}</span><b class=\"aim\"{FactMark(TakeProfitFact)}>{MarkRenderer.TrailValue}</b></div>")
                : idea.Target is { } target ? Invariant($"<div><span>{TakeProfitView.Label}</span><b class=\"aim\"{FactMark(TakeProfitFact)}>{Dollars(target)}</b>{(idea.Buy is { } bought ? PlanOddsMark.Distance(bought, target, idea.Odds) : string.Empty)}</div>") : string.Empty);

        // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
        card.Append(idea.Buy is { } probableFrom ? PlanOddsMark.ProbableRow(probableFrom, idea.Odds) : string.Empty);

        // Its order's own shares and money, marked as that order's, or what its rule's account would buy where it placed none.
        // see: Every page gives an order the shares its strategy's own account buys
        card.Append(idea.OnItsAccount is { } sized
            ? Invariant($"<div data-rule-account><span>{RuleAccountLabel}</span><b{(idea.OrderKey is null ? string.Empty : FactMark(MoneyFact))}>{Escaped(MoneySaid(sized, null))}</b>{(idea.OrderKey is null ? Invariant($"<span class=\"aim-from\">{IfBought}</span>") : string.Empty)}</div>")
            : string.Empty);
        card.Append("</div>");

        return card.ToString();
    }

    // An idea's lines beneath its record: how it sells, the close past which it cannot lose and its rule's winners or what it
    // risks for what it aims at, and its link to Tonight.
    static string Rest(HomeIdea idea, StringBuilder card, bool copying, UniverseChoice reading)
    {
        // see: A plan with a rising give-up price on Home draws no fixed target and one line, and no line on Home's cards starts mid-sentence
        card.Append(SellLine(idea, copying) is { } line ? Invariant($"<div class=\"home-odds\" data-sell-line>{Escaped(line)}</div>") : string.Empty);

        if (idea.Trail is { } trail && idea.Buy is { } entered && idea.Stop is not null)
        {
            card.Append(Invariant($"<div class=\"home-odds home-noloss\" data-no-loss=\"{EquityBrief.Core.Families.TrailingExit.NoLossAt(entered, trail).ToString(CultureInfo.InvariantCulture)}\">{Escaped(MarkRenderer.NoLossLine(entered, trail))}</div>"));
            card.Append(idea.Record is { } record ? Invariant($"<div class=\"home-odds home-winners\" data-finished=\"{record.Finished}\">{Escaped(MarkRenderer.WinnersLine(idea.Family, record))}</div>") : string.Empty);
        }
        // From the 23.10 correction of 2026-11-13 a plan buying at a price aims at the sale it was registered with, its staged
        // levels' mean for staged sales, and names no aim on its time limit alone.
        // see: A pick's card draws the sale its traded plan was registered with, worked from the price the plan buys at
        else if (!idea.Rises && idea.Buy is { } bought && idea.Stop is { } give && (idea.Zone?.Sale is { } sale ? sale.Aim : idea.Target) is { } aim && bought > give && aim > bought)
        {
            var said = Invariant($"Risks $1 to make about ${(idea.RewardPerRisk ?? (aim - bought) / (bought - give)):0.00}");

            card.Append(Invariant($"<div class=\"home-rr\" role=\"img\" aria-label=\"{said}\"><div class=\"risk\" style=\"flex:{(bought - give).ToString("0.####", CultureInfo.InvariantCulture)}\"></div><div class=\"reward\" style=\"flex:{(aim - bought).ToString("0.####", CultureInfo.InvariantCulture)}\"></div></div>"));
            card.Append(Invariant($"<div class=\"home-odds\">{said}</div>"));
        }

        // One no plan sells opens its row on its own card; from the operator's order of 2026-11-26 a plan's idea opens its plan on
        // Tonight at its own address, the chart linked from the plan's header.
        // see: See the plan opens Tonight at the stock's row with its plan in view, and a buy no plan sells opens its row on its own card
        // see: See the plan opens the stock's plan on Tonight at its own address
        card.Append(Planless(idea.Family)
            ? Invariant($"<a class=\"home-how\" href=\"{TonightHref(reading, idea.Family, idea.Ticker)}\">How it sells</a>")
            : Invariant($"<a class=\"home-plan\" href=\"{Escaped(MarkRenderer.PlanHref(idea.Ticker, reading.Word))}\">See the plan</a>"));
        card.Append("</article>");

        return card.ToString();
    }

    // A stock's chart page, where a pick's plan is drawn.
    public static string ChartHref(string ticker) => MarkRenderer.ChartRoute + Uri.EscapeDataString(ticker);

    // The line beneath the rules' table while a rule holds fewer finished trades than a verdict needs.
    public static readonly string EarlyLine = Invariant($"Still early: each rule needs about {FairVerdictTrades} finished trades for a fair verdict. Each rule's page compares it with the same plan bought on every stock that night.");

    // The closed trades Closed trades lists for the index and the day they count from, in the operator's words; the link to the page
    // follows.
    // see: The accounts together count from the first day any of them began, for the strategies and the fund alike
    public static string SystemLine(HomePast past, string index) =>
        Invariant($"Every strategy{(past.Since is { } since ? " since " + SameFigures.SinceDay(index, SameFigures.Together, since) : string.Empty)}: {SameFigures.Of(index, SameFigures.Together, SameFigures.Closed, Invariant($"{past.Closed:#,0} closed"))}, {past.Won:#,0} made money, {past.Lost:#,0} lost, {EquityBrief.Core.SignedFigure.Of(Math.Round(past.Together, 0, MidpointRounding.AwayFromZero), EquityBrief.Core.SignedFigure.Whole)} together.");

    // Each running rule's revision a row, as Accounts draws its account; the fund's column names the index's own fund and the
    // index it is the fund of, SPY on the S&P 500, IJH on the 400 and IJR on the 600, as the operator answered, its
    // heading drawn to the column's limit with its whole wording on its meaning; and its two comparisons with that fund.
    // see: Home's fund column names the fund and the index it is the fund of
    // see: Every page gives each strategy the same trades and money and return and comparisons with its fund, and a nightly check names any difference
    public static string RulesTable(HomePast past, string universeWord)
    {
        var html = new StringBuilder();
        var index = SameFigures.IndexOf(universeWord);
        var named = Invariant($"{past.Fund}, the S&P {universeWord}'s fund");
        var fund = named + ", over the same days";

        html.Append(Invariant($"<div class=\"home-rules-wrap\"><table class=\"list-table home-rules\" data-rules=\"{past.Rules.Count}\"><thead><tr><th>Rule and revision</th><th>Running since</th><th class=\"r\">Trades closed / open</th><th class=\"r\">Result so far</th>{Meanings.Short(named, fund, "r")}{SameFigures.Heads}</tr></thead><tbody>"));

        foreach (var rule in past.Rules)
        {
            var (family, account) = (rule.Family, rule.Account);

            html.Append(Invariant($"<tr data-family=\"{Escaped(family)}\" data-running-since=\"{(rule.Since is { } began ? Cards.Day(began) : "none")}\" data-closed=\"{account.ClosedCount}\" data-open=\"{account.OpenCount}\" data-return=\"{(account.Return is { } made ? made.ToString("R", CultureInfo.InvariantCulture) : "none")}\" data-fund-return=\"{(account.Fund is { } moved ? moved.ToString("R", CultureInfo.InvariantCulture) : "none")}\">"));
            html.Append(Invariant($"<td><a href=\"{Escaped(new PaperLink(universeWord, Rule: family).Href)}\">{Escaped(MarkRenderer.FamilyName(family))}</a><span class=\"row-note\">{Escaped(rule.Revision)}</span></td>"));

            if (account.Trades.Count == 0)
            {
                html.Append(rule.NewFrom is { } from
                    ? Invariant($"<td colspan=\"6\" data-no-trades data-new-from=\"{Cards.Day(from)}\">{SameFigures.Of(index, family, SameFigures.Trades, "No trades yet")}. {Escaped(RunningSettings.NewWords(from))}</td></tr>")
                    : Invariant($"<td colspan=\"6\" data-no-trades{SameFigures.Marked(index, family, SameFigures.Trades)}>No trades yet</td></tr>"));
                continue;
            }

            html.Append(Invariant($"<td data-h=\"Running since\">{(rule.Since is { } since ? SameFigures.SinceDay(index, family, since) : "-")}</td>"));
            html.Append(Invariant($"<td class=\"r num\" data-h=\"Trades closed / open\">{SameFigures.Of(index, family, SameFigures.Closed, Invariant($"{account.ClosedCount:#,0}"))} / {SameFigures.Of(index, family, SameFigures.Open, Invariant($"{account.OpenCount:#,0}"))}</td>"));
            html.Append(Invariant($"<td class=\"r num\" data-h=\"Result so far\">{SameFigures.ReturnOf(index, family, account)}<span class=\"row-note\">{SameFigures.MadeOf(index, family, account)}</span></td>"));
            html.Append(Invariant($"<td class=\"r num\" data-h=\"{Escaped(fund)}\">{SameFigures.FundOf(index, family, account)}</td>"));
            html.Append(Invariant($"<td class=\"r num\" data-h=\"{PaperStatement.StocksAgainstWords}\">{SameFigures.Stocks(index, family, account)}</td>"));
            html.Append(Invariant($"<td class=\"r num\" data-h=\"{PaperStatement.AccountAgainstWords}\">{SameFigures.Account(index, family, account)}</td></tr>"));
        }

        html.Append("</tbody></table></div>");

        return html.ToString();
    }
}
