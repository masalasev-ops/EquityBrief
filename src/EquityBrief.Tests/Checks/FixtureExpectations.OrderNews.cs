using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Cards;
using EquityBrief.Core.Configuration;
using EquityBrief.Core.Families;
using EquityBrief.Core.Filter;
using EquityBrief.Core.Judge;
using EquityBrief.Core.Loop;
using EquityBrief.Core.News;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.Indices;
using EquityBrief.Worker.Local;
using EquityBrief.Worker.OrderNews;
using EquityBrief.Worker.Paper;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The read before a buy over a constructed store: a waiting order of each of the seven strategies on each of the three indexes,
// the AI stock picker's and its trained partner's, and a provider, an SEC archive, a results calendar and a local model that each
// answer by what they are asked. Every order's answer is worked by hand from its own stories, filings and dates, and each part of
// the read is failed in turn.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public partial class FixtureExpectations
{
    internal static readonly string[] OrderNewsClaims =
    [
        CheckReach.Key(Scope.LimitsTable, "The read before a buy"),
        CheckReach.Key(Scope.LimitsTable, "The news question's trial"),
        CheckReach.Key(Scope.FailureTable, "An order's news, filings or results date that cannot be read before a buy"),
    ];

    // The pages' rows: the orders a morning's news holds, on Reached today and on Orders, and a strategy's account beside the same
    // one with no news read.
    internal static readonly string[] OrderNewsPageClaims =
    [
        CheckReach.Key("15.28 Reached today", "Held back by the news"),
        CheckReach.Key("15.21 Paper trading", "Orders the news holds back"),
        CheckReach.Key("15.21 Paper trading", "With and without the news check"),
    ];

    // One constructed order: the index and the strategy that placed it, its stock and company, the stock's close on the night
    // before the read, the trading days a price strategy's order waits, and its company's sector.
    sealed record NewsOrder(string Index, string Family, string Ticker, string Company, decimal Close, int Window = 2, string Sector = GicsSectors.Financials)
    {
        public bool Monthly => HowItSells.IsBook(Family);

        public string Short => Company.Split(' ')[0];
    }

    // The day the orders could buy on, the night before it, and the night the price strategies' were placed.
    static readonly DateOnly OrderReadDay = new(2027, 1, 5);

    static readonly DateOnly OrderReadNight = new(2027, 1, 4);

    static readonly DateOnly OrderPickNight = new(2026, 12, 21);

    // The price strategies wait at $50.00 under closes a dollar apart, so the nearest its price first is the list turned round.
    static readonly NewsOrder[] NewsOrders =
    [
        new("GSPC", SetupFamilies.Pullback, "PULA", "Pulmont Corp", 62m, 20),
        new("MID", SetupFamilies.Pullback, "PULB", "Pulbrook Inc", 61m, 20),
        new("SML", SetupFamilies.Pullback, "PULC", "Pulcova Inc", 60m, 10),
        new("GSPC", BreakoutRule.Name, "BROA", "Brodale Corp", 59m, 20),
        new("MID", BreakoutRule.Name, "BROB", "Broxton Inc", 58m, 20),
        new("SML", BreakoutRule.Name, "BROC", "Brovane Inc", 57m, 20, GicsSectors.Energy),
        new("GSPC", DriftRule.Name, "DRIA", "Drimoor Corp", 56m, 20, GicsSectors.Utilities),
        new("MID", DriftRule.Name, "DRIB", "Dristone Inc", 55m, 20),
        new("SML", DriftRule.Name, "DRIC", "Drivelle Inc", 54m, 20),
        new("GSPC", DipRule.Name, "DIPA", "Dipford Corp", 53m, 10),
        new("MID", DipRule.Name, "DIPB", "Dipsworth Inc", 52m, 20),
        new("SML", DipRule.Name, "DIPC", "Dipmere Inc", 51m, 10, GicsSectors.Utilities),
        new("GSPC", ImprovingRule.Name, "IMPA", "Impworth Corp", 100m),
        new("MID", ImprovingRule.Name, "IMPB", "Impstead Inc", 100m),
        new("SML", ImprovingRule.Name, "IMPC", "Impfield Inc", 100m),
        new("GSPC", HeavyweightRule.Name, "HEVA", "Hevland Corp", 100m),
        new("MID", HeavyweightRule.Name, "HEVB", "Hevstone Inc", 100m),
        new("SML", HeavyweightRule.Name, "HEVC", "Hevbrook Inc", 100m),
        new("GSPC", QualityRule.Name, "QUAA", "Quadale Corp", 100m),
        new("MID", QualityRule.Name, "QUAB", "Quastone Inc", 100m),
        new("SML", QualityRule.Name, "QUAC", "Quamere Inc", 100m),
    ];

    // The picker's pick and its partner's, placed the night before the read.
    static readonly NewsOrder[] PickerNewsOrders = [new("GSPC", string.Empty, "PICA", "Picton Corp", 100m), new("GSPC", string.Empty, "PARA", "Parwood Corp", 100m)];

    static IEnumerable<NewsOrder> EveryNewsOrder => NewsOrders.Concat(PickerNewsOrders);

    // Each stock's number at the SEC, by its place in the list, one stock held under none.
    static string? SecNumberOf(NewsOrder order) => order.Ticker == "HEVB" ? null : (900001 + EveryNewsOrder.TakeWhile(one => one.Ticker != order.Ticker).Count()).ToString("0000000000", CultureInfo.InvariantCulture);

    static string RowOf(string table, params (string Column, object Value)[] cells) =>
        $"INSERT INTO {table} ({string.Join(", ", cells.Select(cell => "\"" + cell.Column + "\""))}) VALUES ("
        + string.Join(", ", cells.Select(cell => cell.Value is string text ? "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'" : Convert.ToString(cell.Value, CultureInfo.InvariantCulture))) + ");";

    static string AtTwo(decimal price) => price.ToString("0.00", CultureInfo.InvariantCulture);

    static string BarOf(string ticker, DateOnly on, decimal close) => RowOf(
        "bar",
        ("ticker", ticker), ("session_date", Day(on)), ("open", AtTwo(close)), ("high", AtTwo(close)), ("low", AtTwo(close)), ("close", AtTwo(close)),
        ("volume", 1000000), ("source", "constructed"), ("observed_at", Day(on) + "T22:00:00Z"), ("raw_close", AtTwo(close)));

    static string MoveOf(string ticker, DateOnly on) => RowOf("indicator", ("ticker", ticker), ("session_date", Day(on)), ("name", "atr14"), ("value", 2.0), ("bar_count", 21));

    static string FundBarOf(string series, DateOnly on, decimal close) => RowOf(
        "market_bar",
        ("series", series), ("session_date", Day(on)), ("open", AtTwo(close)), ("high", AtTwo(close)), ("low", AtTwo(close)), ("close", AtTwo(close)), ("run_id", "constructed"));

    // A price strategy's waiting order: $50.00, its stop at $47.00 and the trading days it waits.
    static string WaitingPlan(int window) =>
        new PlanOrder("2.22 typical days under the close, 1.5 typical days under the buy, the rule's sale", "2.22 typical days under the close", 50, window, PlanPoints.TypicalStop(1.5), 47, null, 2, null, [], 3, null, 63).Json();

    // The rule that trades a strategy live on an index, and its row in the register, written at the restart of 15 November.
    static string LiveRuleOf(NewsOrder order) =>
        (order.Index, order.Family) == ("GSPC", SetupFamilies.Pullback) ? SwingFamily.LiveCandidate("1") : $"the live {order.Index} {order.Family} rule";

    static string RegisteredRow(NewsOrder order, int at) => RowOf(
        "candidate_register",
        ("id", at + 1), ("candidate", LiveRuleOf(order)), ("rule", order.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(order)),
        ("parameters", IndexRuleOf(order) is { Evaluator: IndexHeavyweightCandidate } book ? CandidateEvaluator.Write(book.Parameters) : "{}"), ("evaluator_version", "v"), ("event", "registered"), ("registered_at", "2026-11-15T20:00:00Z"));

    static string EvaluatorOf(NewsOrder order) => (order.Index, order.Family) switch
    {
        ("GSPC", SetupFamilies.Pullback) => SwingFilterRule.EvaluatorName,
        ("GSPC", BreakoutRule.Name or DriftRule.Name or HeavyweightRule.Name) => order.Family,
        _ => order.Family + "-" + OwnStepCandidate.WordOf(order.Index),
    };

    // The live rule an S&P 400 or 600 night reads an order's strategy by, at the settings its search ended on; none where the strategy
    // has a step of its own.
    static IndexRule? IndexRuleOf(NewsOrder order) =>
        CandidateEvaluators.Find(EvaluatorOf(order)) is IndexRuleCandidate evaluator
            ? new IndexRule(LiveRuleOf(order), evaluator, IndexRules.Provisional(evaluator), new DateTimeOffset(2026, 11, 15, 20, 0, 0, TimeSpan.Zero))
            : null;

    // The row an order of a strategy's stands on, in the table its own step writes it to.
    static string PlacedRow(NewsOrder order)
    {
        var (listed, held) = (Day(OrderPickNight), Day(OrderReadNight));

        return (order.Family, order.Index) switch
        {
            (DipRule.Name, _) => RowOf(
                "dip_trade",
                ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("ticker", order.Ticker), ("session_date", listed), ("place", 1), ("entry", "50.00"), ("stop", "47.00"),
                ("time_limit", 10), ("exit_average", 5), ("risk_moves", 1.5), ("end_reason", "open"), ("plan", WaitingPlan(order.Window))),
            (ImprovingRule.Name, _) => RowOf(
                "improving_trade",
                ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("ticker", order.Ticker), ("chosen_on", held), ("filed", held), ("passed_checks", 8), ("applied", 9),
                ("before_passed", 5), ("before_applied", 9), ("buy_close", "100.00"), ("growth", 1.0), ("through", held), ("sessions", 0), ("end_reason", "open")),
            (QualityRule.Name, _) => RowOf(
                "quality_holding",
                ("rule", LiveRuleOf(order)), ("index_code", order.Index), ("ticker", order.Ticker), ("chosen_on", held), ("buy_close", "100.00"), ("growth", 1.0), ("through", held), ("end_reason", "open")),
            (HeavyweightRule.Name, "GSPC") => RowOf(
                "heavyweight_holding",
                ("ticker", order.Ticker), ("entered_on", held), ("sector", order.Sector), ("company", order.Company), ("entry_close", "100.00"), ("growth", 1.0), ("cut", "[]"), ("through", held)),
            (HeavyweightRule.Name, _) => RowOf(
                "index_heavyweight_rule_holding",
                ("candidate", LiveRuleOf(order)), ("index_code", order.Index), ("ticker", order.Ticker), ("entered_on", held), ("sector", order.Sector), ("entry_close", "100.00"), ("growth", 1.0), ("cut", "[]"), ("through", held)),
            (_, "GSPC") => RowOf(
                "family_trade",
                ("candidate", LiveRuleOf(order)), ("ticker", order.Ticker), ("session_date", listed), ("family", order.Family), ("place", 1), ("entry", "50.00"), ("stop", "47.00"),
                ("risk_moves", 1.5), ("cap", 63), ("plan", WaitingPlan(order.Window))),
            _ => RowOf(
                "index_rule_trade",
                ("candidate", LiveRuleOf(order)), ("index_code", order.Index), ("family", order.Family), ("ticker", order.Ticker), ("session_date", listed), ("place", 1),
                ("entry", "50.00"), ("stop", "47.00"), ("cap", 63), ("risk_moves", 1.5), ("plan", WaitingPlan(order.Window))),
        };
    }

    // The store as the night of 4 January left it, with the question's version written that evening unless a test wants none, and the
    // marked stories read by the model unless one wants them unread, so a morning asks whose news a story is.
    // Three stocks fell over the days their news is read from the close of 4 December: BROC 9.5% beside its sector's fund's 6.0%,
    // DIPC 8.9% beside its index's fund's 5.0% while its sector's stood still, and DRIA 9.7% while neither of its funds moved.
    static async Task<TemporaryStore> OrderNewsStore(bool pinned = true, bool marked = true)
    {
        var store = new TemporaryStore().Migrated();
        var settings = LabellerSettings(store);
        var before = new DateOnly(2026, 12, 4);
        var rows = new List<string>();

        foreach (var order in EveryNewsOrder)
        {
            rows.Add(RowOf("membership", ("index_code", order.Index), ("ticker", order.Ticker), ("joined", "2020-01-02"), ("observed_at", "2026-12-01T22:00:00Z"), ("sector", order.Sector), ("industry", "Constructed"), ("name", order.Company)));
            rows.Add(RowOf("listed_name", ("ticker", order.Ticker), ("name", order.Company), ("read_on", "2026-12-01"), ("run_id", "constructed")));
            rows.Add(BarOf(order.Ticker, OrderReadNight, order.Close));
            rows.Add(MoveOf(order.Ticker, OrderReadNight));

            if (SecNumberOf(order) is { } cik)
            {
                rows.Add(RowOf("pulled_company", ("ticker", order.Ticker), ("cik", cik), ("pull", "constructed")));
            }
        }

        rows.AddRange(NewsOrders.Select(RegisteredRow));
        rows.AddRange(NewsOrders.Select(PlacedRow));
        rows.AddRange(EveryNewsOrder.Where(order => order.Index == "GSPC").Select(order => RowOf("listing", ("ticker", order.Ticker), ("session_date", Day(OrderReadNight)), ("reasons", "[]"), ("fired_count", 0), ("plan_at_listing", "{}"), ("shadow_reasons", "[]"))));
        rows.AddRange([BarOf("BROC", before, 63m), BarOf("DIPC", before, 56m), BarOf("DRIA", before, 62m)]);

        foreach (var (series, first, last) in new[] { ("SPY", 100m, 100m), ("IJH", 100m, 100m), ("IJR", 100m, 95m), ("XLE", 100m, 94m), ("XLU", 100m, 100m), ("XLF", 100m, 100m) })
        {
            rows.AddRange([FundBarOf(series, before, first), FundBarOf(series, OrderReadNight, last)]);
        }

        // The closes the read before the open tells how each index's fund moved by: the trading day before the last, 31 December, and
        // the one five trading days before it, 24 December. The S&P 600's fund holds no close for the first of them.
        rows.AddRange(
        [
            FundBarOf("SPY", new(2026, 12, 24), 104m), FundBarOf("SPY", new(2026, 12, 31), 98m),
            FundBarOf("IJH", new(2026, 12, 24), 100m), FundBarOf("IJH", new(2026, 12, 31), 103.1m),
            FundBarOf("IJR", new(2026, 12, 24), 100m),
        ]);

        // The three days QUAB reported on, whose first 364 days on that falls clear of the newest is 8 January 2027.
        foreach (var on in new[] { "2025-10-10", "2026-01-09", "2026-10-09" })
        {
            rows.Add(RowOf("calendar", ("ticker", "QUAB"), ("event_date", on), ("kind", "earnings"), ("timing", "before"), ("detail", "constructed"), ("observed_at", on + "T22:00:00Z")));
        }

        rows.Add(RowOf("judge_pin", ("id", 1), ("reading_pin_id", 1), ("model", "m"), ("file", "f"), ("sha256", "h"), ("size", 1), ("modified", "2026-11-01T00:00:00Z"), ("context", 8192), ("prompt_version", JudgePrompt.Version), ("written_at", "2026-11-02T00:00:00Z")));
        rows.Add(RowOf("judge_run", ("run_id", "judge-pick-20270105"), ("session_date", Day(OrderReadNight)), ("fact_version", "v"), ("pin_id", 1), ("seed", 1), ("outcome", "picked"), ("started_at", "2027-01-05T07:05:00Z"), ("ended_at", "2027-01-05T07:25:00Z"), ("screened", 4), ("kept", 1), ("asks", 2), ("asks_failed", 0), ("detail", string.Empty), ("index_code", "GSPC"), ("standing", "running")));
        rows.Add(RowOf("judge_pick", ("session_date", Day(OrderReadNight)), ("rank", 1), ("run_id", "judge-pick-20270105"), ("index_code", "GSPC"), ("ticker", "PICA"), ("hold", JudgeMenu.Holds[0].Words), ("take_profit", JudgeMenu.Whole), ("reason", "r"), ("last_close", "100"), ("typical_move", 2.0), ("stop", "98"), ("target", "104")));
        rows.Add(RowOf("partner_pick", ("session_date", Day(OrderReadNight)), ("index_code", "GSPC"), ("rank", 1), ("ticker", "PARA"), ("score", 0.9), ("last_close", "100"), ("typical_move", 2.0), ("fit_run", "fit"), ("run_id", "partner"), ("written_at", "2027-01-05T07:40:00Z")));

        store.Execute(string.Join("\n", rows));

        if (marked)
        {
            NewsTestRead(store, NewsInstruction.Hash, await LocalModelFile.HashAsync(LocalModelFile.FolderOf(settings), settings.ModelFile!, CancellationToken.None), "2027-01-04T21:00:00Z");
        }

        if (pinned)
        {
            Assert.True(await NewsReader(store, new CallClock(InNewYork(OrderReadNight, 20, 0)), new StockNews(NewsStories()), new RulingModel()).PinAsync(TextWriter.Null));
        }

        return store;
    }

    // ---- what the stocks' news, filings and calendar hold --------------------------

    const string CutsItsForecast = "The company cut its full-year forecast after weak orders.";

    // A bad sentence that names its company, so its words as written and as sent differ.
    const string CutsItAgain = "Broxton cut its full-year forecast for the second time in a month.";

    // One story as the provider sends it: its title, its opening naming the company beside its American listing, and what it says.
    static NewsArticle NewsOf(NewsOrder order, DateOnly on, string title, string words, int hour = 15) => new(
        new DateTimeOffset(on.Year, on.Month, on.Day, hour, 0, 0, TimeSpan.Zero),
        title,
        $"https://example.invalid/{order.Ticker}/{Day(on)}-{hour}",
        "example.invalid",
        [order.Ticker],
        $"{order.Company} (NYSE:{order.Ticker}) was in the news. {words}");

    // Each stock's stories: an ordinary one on 28 December for every stock but HEVA, which has none, and each case's own beside it.
    static Dictionary<string, List<NewsArticle>> NewsStories()
    {
        var stories = EveryNewsOrder.ToDictionary(
            order => order.Ticker,
            order => order.Ticker == "HEVA" ? [] : new List<NewsArticle> { NewsOf(order, new(2026, 12, 28), order.Short + " opens a new office", "It opened an office and said trade was steady.") },
            StringComparer.Ordinal);

        void Tell(string ticker, DateOnly on, string says, string words, int hour = 15)
        {
            var order = EveryNewsOrder.Single(one => one.Ticker == ticker);

            stories[ticker].Add(NewsOf(order, on, order.Short + " " + says, words, hour));
        }

        // A long enough story for its copy under another title to be known by its words.
        const string Whole = CutsItsForecast + " Its customers put off their orders through the autumn and its own costs rose over the same months. It expects no better before the summer and has closed two of its nine plants, and it said it would say more with its next results in the new year.";

        Tell("PULA", new(2026, 12, 22), "cuts its forecast", CutsItsForecast);
        Tell("PULB", new(2026, 12, 18), "cuts its forecast", CutsItsForecast);
        Tell("PULC", new(2026, 12, 17), "cuts its forecast", CutsItsForecast);
        Tell("BROA", new(2026, 12, 15), "cuts its forecast", Whole);
        Tell("BROA", new(2026, 12, 29), "forecast cut hits its shares", Whole);
        Tell("BROB", new(2026, 12, 15), "cuts its forecast", CutsItsForecast);
        Tell("BROB", new(2026, 12, 29), "cuts it again", CutsItAgain);
        Tell("DRIA", new(2026, 12, 23), "changes a supplier", "The change may or may not cost it money.");
        Tell("DRIB", new(2026, 12, 23), "under a cloud", "In his piece a columnist fears the worst for its shares.");
        Tell("DRIC", new(2026, 12, 23), "in a jumbled report", "The report was jumbled from its first line.");
        Tell("DIPA", new(2026, 12, 23), "loses a fan", "An analyst cut its rating to hold from buy.");
        Tell("IMPA", new(2026, 12, 18), "cuts its forecast", CutsItsForecast);
        Tell("IMPC", new(2027, 1, 5), "cuts its forecast", CutsItsForecast, hour: 12);
        Tell("PICA", new(2026, 12, 22), "cuts its forecast", CutsItsForecast);

        // Another company's story, of an Australian group that shares the name and the ticker.
        stories["BROC"].Add(new NewsArticle(new(2026, 12, 23, 1, 0, 0, TimeSpan.Zero), "Brovane Group cuts its forecast", "https://example.invalid/BROC/group", "example.invalid", ["BROC"], "Brovane Group (ASX:BROC) was in the news. " + CutsItsForecast));

        return stories;
    }

    // The filings of two companies: a late notice with a note sale beside it, and an 8-K with its press release, the report filed
    // two months before outside the days read.
    static Dictionary<string, FiledStub[]> NewsFilings()
    {
        string Number(string ticker) => SecNumberOf(EveryNewsOrder.Single(order => order.Ticker == ticker))!;

        return new(StringComparer.Ordinal)
        {
            [Number("QUAC")] =
            [
                new("0000900021-26-000009", "8-K", "2026-12-30T21:05:00.000Z", "7.01,9.01", ("8-K", "CURRENT REPORT", "quac8k.htm", "<p>Quamere Inc furnished the press release attached.</p>"), ("EX-99.1", "PRESS RELEASE", "quacrelease.htm", "<p>Quamere Inc today gave an update.</p><p>" + CutsItsForecast + "</p>")),
                new("0000900021-26-000007", "10-Q", "2026-11-02T21:05:00.000Z", string.Empty),
            ],
            [Number("HEVC")] =
            [
                new("0000900018-26-000004", "NT 10-K", "2026-12-31T22:10:00.000Z", string.Empty, ("NT 10-K", "NOTIFICATION OF LATE FILING", "hevcnt.htm", "<p>Hevbrook Inc gives notice.</p><p>Its annual report could not be filed on time.</p>")),
                new("0000900018-26-000003", "424B2", "2026-12-30T15:00:00.000Z", string.Empty),
            ],
        };
    }

    // The results dates the calendar states: DIPB's exactly 5 trading days after the day, DIPC's 6, QUAA's on the day and not out,
    // HEVA's on the day and out, none for IMPB, none for QUAB, and every other stock's in February.
    static CalendarEvent[] NewsResultDates()
    {
        CalendarEvent On(string ticker, DateOnly day, string? actual = null) => new(ticker, day, EventTiming.Before, null, "1.10", actual);

        string[] own = ["DIPB", "DIPC", "QUAA", "HEVA", "IMPB", "QUAB"];

        return
        [
            On("DIPB", new(2027, 1, 12)),
            On("DIPC", new(2027, 1, 13)),
            On("QUAA", new(2027, 1, 5)),
            On("QUAA", new(2027, 4, 6)),
            On("HEVA", new(2027, 1, 5), "1.20"),
            On("HEVA", new(2027, 4, 6)),
            .. EveryNewsOrder.Where(order => !own.Contains(order.Ticker, StringComparer.Ordinal)).Select(order => On(order.Ticker, new(2027, 2, 2))),
        ];
    }

    // ---- the stand-ins --------------------------------------------------------------

    // A news provider of the stories handed it: each filed under UTC's day, a request answered with those of its days that are out
    // by now, and a stock or all of them refused where a test wants it so.
    sealed class StockNews(IReadOnlyDictionary<string, List<NewsArticle>> stories, IClock? clock = null) : INameNewsFeed
    {
        public List<(string Ticker, DateOnly From, DateOnly To)> Asked { get; } = [];

        public Func<string, Exception?> Fails { get; init; } = _ => null;

        public int Requests => Asked.Count;

        public Task<IReadOnlyList<NewsArticle>> ArticlesAsync(string ticker, DateOnly from, DateOnly to, CancellationToken cancellation = default)
        {
            Asked.Add((ticker, from, to));

            return Fails(ticker) is { } failure
                ? throw failure
                : Task.FromResult<IReadOnlyList<NewsArticle>>(
                [
                    .. stories.GetValueOrDefault(ticker, []).Where(story => DateOnly.FromDateTime(story.Published.UtcDateTime) >= from && DateOnly.FromDateTime(story.Published.UtcDateTime) <= to && (clock is null || story.Published <= clock.UtcNow)),
                ]);
        }
    }

    // One filing of the archive's: its number, form, accepted instant and items, and its documents by type, description, file and
    // body.
    sealed record FiledStub(string Accession, string Form, string Accepted, string Items, params (string Type, string Description, string File, string Body)[] Documents);

    // The SEC's archive of the filings handed it: a company's own list, a filing's page and its documents.
    sealed class FiledArchive(IReadOnlyDictionary<string, FiledStub[]> filings) : IReleaseArchiveFeed
    {
        public Func<Exception?> Fails { get; init; } = () => null;

        // The document the archive answers none for.
        public string? Missing { get; init; }

        // The names the SEC holds a company under, by its number: the one it goes by now and each it left with its first and last
        // instant. None where a test says none.
        public IReadOnlyDictionary<string, (string Now, (string Name, string From, string To)[] Left)> Names { get; init; } = new Dictionary<string, (string, (string, string, string)[])>();

        public List<string> Asked { get; } = [];

        public int Documents => Asked.Count;

        Task<string?> Answer(string asked, string? body)
        {
            Asked.Add(asked);

            return Fails() is { } failure ? throw failure : Task.FromResult(body);
        }

        public Task<string?> SubmissionsAsync(string cik, CancellationToken cancellation = default)
        {
            var own = filings.GetValueOrDefault(cik, []);
            var (name, left) = Names.GetValueOrDefault(cik, (string.Empty, []));

            return Answer("submissions " + cik, JsonSerializer.Serialize(new
            {
                cik,
                name,
                formerNames = left.Select(one => new { name = one.Name, from = one.From, to = one.To }),
                filings = new
                {
                    recent = new
                    {
                        accessionNumber = own.Select(filing => filing.Accession),
                        form = own.Select(filing => filing.Form),
                        filingDate = own.Select(filing => filing.Accepted[..10]),
                        acceptanceDateTime = own.Select(filing => filing.Accepted),
                        items = own.Select(filing => filing.Items),
                    },
                },
            }));
        }

        FiledStub Of(string cik, string accession) => filings[cik].Single(filing => filing.Accession == accession);

        public Task<string?> FilingPageAsync(string cik, string accession, CancellationToken cancellation = default) => Answer(
            "page " + accession,
            "<table class=\"tableFile\" summary=\"Document Format Files\"><tr><th>Seq</th></tr>"
            + string.Concat(Of(cik, accession).Documents.Select((document, at) => FormattableString.Invariant($"<tr><td>{at + 1}</td><td>{document.Description}</td><td><a href=\"/Archives/{document.File}\">{document.File}</a></td><td>{document.Type}</td><td>100</td></tr>")))
            + "</table>");

        public Task<string?> ExhibitAsync(string cik, string accession, string file, CancellationToken cancellation = default) =>
            Answer("document " + file, file == Missing ? null : "<html><head><title>hidden</title></head><body>" + Of(cik, accession).Documents.Single(document => document.File == file).Body + "</body></html>");

        public Task<string?> CurrentAsync(int start, CancellationToken cancellation = default) => throw new NotSupportedException();

        public Task<string?> DailyIndexAsync(DateOnly day, CancellationToken cancellation = default) => throw new NotSupportedException();

        public Task<string?> SubmissionsPageAsync(string name, CancellationToken cancellation = default) => throw new NotSupportedException();
    }

    // The provider's calendar of the dates handed it, each request kept.
    sealed class DatedCalendar(params CalendarEvent[] events) : IEarningsCalendarFeed
    {
        public Exception? Fails { get; init; }

        public List<(DateOnly From, DateOnly To)> Asked { get; } = [];

        public int Requests => Asked.Count;

        public Task<IReadOnlyList<CalendarEvent>> EventsAsync(DateOnly from, DateOnly to, CancellationToken cancellation = default)
        {
            Asked.Add((from, to));

            return Fails is { } failure ? throw failure : Task.FromResult<IReadOnlyList<CalendarEvent>>([.. events.Where(one => one.EventDate >= from && one.EventDate <= to)]);
        }
    }

    // A local model that answers by the words it is sent, so each answer is worked from the story itself and none from the order the
    // stories came in. It keeps each request, and moves a clock by as long as a test has an answer take.
    sealed class RulingModel(CallClock? clock = null, TimeSpan step = default) : IReadingModelFeed
    {
        static readonly (string Words, string Kind, string Answer, string? Third)[] Rules =
        [
            ("cut its full-year forecast", "forecast", OrderNewsQuestion.Yes, """{"whom":"[company]","earnings":"not said","sales":"not said","forecast":"lowered"}"""),
            ("a prudent full-year forecast", "forecast", OrderNewsQuestion.Yes, """{"whom":"[company]","earnings":"not said","sales":"not said","forecast":"lowered"}"""),
            ("could not be filed on time", "accounts", OrderNewsQuestion.Yes, """{"whom":"[company]","when":"recent","claim":"yes"}"""),
            ("ended its merger", "deal", OrderNewsQuestion.Yes, """{"whom":"[company]","when":"recent","claim":"yes"}"""),
            ("sells new shares", "shares", OrderNewsQuestion.Yes, """{"whom":"[company]","when":"recent","what":"cash"}"""),
            ("lost its largest customer", "lost", OrderNewsQuestion.Yes, """{"whom":"[company]","when":"recent","claim":"yes"}"""),
            ("a regulator is looking into it", "legal", OrderNewsQuestion.Yes, """{"whom":"[company]","when":"recent","what":"against"}"""),
            ("cut its rating", OrderNewsKinds.Analyst, OrderNewsQuestion.Yes, null),
            ("a columnist fears", OrderNewsKinds.Other, OrderNewsQuestion.Yes, null),
            ("may or may not", OrderNewsKinds.None, OrderNewsQuestion.CannotTell, null),
        ];

        public List<ReadingRequest> Asked { get; } = [];

        public int Requests => Asked.Count;

        public IEnumerable<ReadingRequest> First => Asked.Where(request => request.Instruction == OrderNewsQuestion.Instruction);

        public IEnumerable<ReadingRequest> Second => Asked.Where(request => request.Instruction == OrderNewsQuestion.SecondInstruction);

        public IEnumerable<ReadingRequest> Third => Asked.Where(request => ThirdOf(request) is not null);

        public IEnumerable<ReadingRequest> Whose => Asked.Where(request => request.Instruction == NewsInstruction.System);

        public IEnumerable<ReadingRequest> Analysts => Asked.Where(request => request.Instruction == AnalystInstruction.System);

        // Whose news it answers a story is, the company's own unless a test says otherwise.
        public Func<ReadingRequest, string> About { get; init; } = _ => WhoseNews.Its;

        public Exception? Gone { get; init; }

        // What it throws in place of an answer to the request of this number, the first being 1, or none.
        public Func<int, Exception?> Refuses { get; init; } = _ => null;

        public string Answers { get; init; } = LabellerModel;

        public int Released { get; private set; }

        public Task<bool> PrepareAsync(CancellationToken cancellation = default) => Gone is { } gone ? throw gone : Task.FromResult(true);

        public Task ReleaseAsync(bool loadedHere, CancellationToken cancellation = default)
        {
            Released++;

            return Task.CompletedTask;
        }

        public Task<ReadingReply> AskAsync(ReadingRequest request, CancellationToken cancellation = default)
        {
            Asked.Add(request);
            clock?.Advance(step);

            return Refuses(Asked.Count) is { } refusal ? throw refusal : Task.FromResult(Answered(
                request.Instruction == OrderNewsQuestion.Instruction ? Ruled(request.Text)
                : request.Instruction == OrderNewsQuestion.SecondInstruction ? "{\"answer\":\"" + (request.Text.Contains("a columnist fears", StringComparison.Ordinal) ? OrderNewsQuestion.No : OrderNewsQuestion.Yes) + "\"}"
                : request.Instruction == NewsInstruction.System ? "{\"says\":\"it made the news\",\"about\":\"" + About(request) + "\",\"kind\":\"other\",\"direction\":\"neutral\"}"
                : request.Instruction == AnalystInstruction.System ? "{\"words\":\"none\",\"what\":\"" + (request.Text.Contains("cut its rating", StringComparison.Ordinal) ? AnalystInstruction.RatingCut : AnalystInstruction.NoChange) + "\"}"
                : ThirdOf(request) ?? "ready") with
            { Model = Answers });
        }

        static string Ruled(string text) =>
            text.Contains("jumbled", StringComparison.Ordinal) ? "I would rather not say."
            : RuledBy(text) is { } ruled ? $"{{\"sentence\":{ruled.Sentence},\"kind\":\"{Rules[ruled.Rule].Kind}\",\"answer\":\"{Rules[ruled.Rule].Answer}\"}}"
            : $"{{\"sentence\":0,\"kind\":\"{OrderNewsKinds.None}\",\"answer\":\"{OrderNewsQuestion.No}\"}}";

        // The first of its rules whose words a numbered text holds, with the number of the sentence that says them.
        static (int Rule, int Sentence)? RuledBy(string text)
        {
            var sentences = text.Split('\n').Where(line => line.StartsWith('[')).ToArray();

            for (var rule = 0; rule < Rules.Length; rule++)
            {
                if (sentences.FirstOrDefault(line => line.Contains(Rules[rule].Words, StringComparison.Ordinal)) is { } said)
                {
                    return (rule, int.Parse(said[1..said.IndexOf(']', StringComparison.Ordinal)], CultureInfo.InvariantCulture));
                }
            }

            return null;
        }

        // What it answers a third look, asked in the words of the kind and the sentence its first look named, and nothing where the
        // request is no third look.
        static string? ThirdOf(ReadingRequest request)
        {
            if (RuledBy(request.Text) is not { } ruled || Rules[ruled.Rule] is not { Third: { } third } rule)
            {
                return null;
            }

            return request.Instruction == OrderNewsThird.Instruction(rule.Kind, ruled.Sentence) ? third : null;
        }
    }

    static OrderNewsReader NewsReader(TemporaryStore store, IClock clock, INameNewsFeed news, IReadingModelFeed model, IReleaseArchiveFeed? archive = null, IEarningsCalendarFeed? calendar = null, LocalModelSettings? settings = null, IPhoneMessageFeed? phone = null) =>
        new(news, archive ?? new FiledArchive(NewsFilings()), calendar ?? new DatedCalendar(NewsResultDates()), model, settings ?? LabellerSettings(store), clock, store.DatabaseFile, store.Root, (_, _) => Task.CompletedTask, phone);

    static Task<OrderNewsRun> ReadTheMorning(OrderNewsReader reader, DateOnly day, TextWriter? output = null) =>
        reader.ReadAsync(day, OrderNewsReader.Morning, InNewYork(day, 9, 25), output ?? TextWriter.Null);

    static string SaidOf(OrderRead read) => ButTheMarket(OrderNewsWords.Text(OrderNewsWords.Line(read.Morning)));

    // A line but for what it says of its index's fund, its last sentence, which the tests of that sentence hold on their own.
    static string ButTheMarket(string line) => line.IndexOf(". Market", StringComparison.Ordinal) is >= 0 and var at ? line[..at] : line;

    // What each order's line ends on, of its index's fund before a morning. Before the 5th the S&P 500's rose from $98 to $100 on the
    // last trading day and fell from $104 over the last five, the S&P 400's fell from $103.10 and stood where it had five days before,
    // and the S&P 600's has no close for the day before its last. Before the 6th none of the three has the close of 28 December, which
    // five days count from.
    static string MarketSaid(string index, DateOnly day) => (index, day == OrderReadDay) switch
    {
        ("GSPC", true) => "Market, for information only: the S&P 500's fund rose 2.0% on 4 Jan and fell 3.8% over the last 5 trading days",
        ("MID", true) => "Market, for information only: the S&P 400's fund fell 3.0% on 4 Jan and did not move over the last 5 trading days",
        _ => $"Market: the prices of the {Universes.ByCode(index)!.Name}'s fund could not be read, which stops no buy",
    };

    // An order's whole line, as every page and message draws it.
    static string WholeLine(string ticker, string line, DateOnly? day = null) => line + ". " + MarketSaid(EveryNewsOrder.Single(order => order.Ticker == ticker).Index, day ?? OrderReadDay);

    static Dictionary<string, string> WholeLines((string Ticker, string State, string Reasons, string Line)[] answers, DateOnly day) =>
        answers.ToDictionary(answer => answer.Ticker, answer => WholeLine(answer.Ticker, answer.Line, day), StringComparer.Ordinal);

    static OrderRead Of(OrderNewsRun run, string ticker) => Assert.Single(run.Orders, read => read.Order.Ticker == ticker);

    // ---- one morning, worked by hand ------------------------------------------------

    // Off the exchange's calendar, with New Year's Day a holiday and 18 January another: the tenth trading day before 21 December is
    // 7 December, and before 4 January 17 December. A story of 22 December stops buys to 7 January, one of 18 December to the 5th
    // itself, one of 17 December to the 4th and so not the 5th, one of 15 December to the 30th, one of 29 December to the 13th, one of
    // the 5th before the read to the 20th, and filings of the 30th and 31st to the 14th and 15th, whose next trading day is the 19th.
    // The store holds one close of each stock, of the 4th, so none can be told to have held its price since its news.
    const string NoCloseBefore = "How the stock has traded since is not on file";

    // The same answers in the store whose price strategies' stocks traded at one close from 21 December on: the two orders of theirs
    // held by a story from after that night have a close on each side of it, and how far each moves in a day is on file for neither.
    static (string Ticker, string State, string Reasons, string Line)[] Traded((string Ticker, string State, string Reasons, string Line)[] answers) =>
        [.. answers.Select(answer => answer.Ticker is "BROB" or "PULA" ? answer with { Line = answer.Line.Replace(NoCloseBefore, "The stock is level since", StringComparison.Ordinal) } : answer)];

    static readonly (string Ticker, string State, string Reasons, string Line)[] MorningAnswers =
    [
        ("IMPA", "held", "bad-news", "News read from 17 Dec. Held back by the news until 6 Jan. \"Impworth cuts its forecast\", example.invalid, 18 Dec. " + NoCloseBefore),
        ("QUAA", "held", "results", "News read from 17 Dec. Results due today, 5 Jan"),
        ("HEVA", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"),
        ("IMPB", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am. No results date on file"),
        ("QUAB", "held", "results", "News read from 17 Dec. Results expected about 8 Jan, in 3 trading days"),
        ("HEVB", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am. No SEC filings on file, so its news alone was read"),
        ("IMPC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 21 Jan. \"Impfield cuts its forecast\", example.invalid, 5 Jan. The stock has not traded since"),
        ("QUAC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 15 Jan. It cut or withdrew its own forecast, 30 Dec. " + NoCloseBefore),
        ("HEVC", "held", "bad-news", "News read from 17 Dec. Held back by the news until 19 Jan. It is filing its accounts late, 31 Dec. " + NoCloseBefore),
        ("DIPC", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. Fell with its industry or the market, no news of its own"),
        ("DIPB", "held", "results", "News read from 7 Dec. Results due on 12 Jan, in 5 trading days"),
        ("DIPA", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. An analyst cut its rating: \"Dipford loses a fan\", example.invalid, 23 Dec. It stops no buy"),
        ("DRIC", "held", "not-read", "News not read, so not bought"),
        ("DRIB", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am"),
        ("DRIA", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am"),
        ("BROC", "clear", "", "News read from 7 Dec. Nothing bad found, read at 8:30 am. Fell with its industry or the market, no news of its own"),
        ("BROB", "held", "bad-news", "News read from 7 Dec. Held back by the news until 14 Jan. \"Broxton cuts it again\", example.invalid, 29 Dec. " + NoCloseBefore),
        ("BROA", "clear", "", "News read from 7 Dec. Bad company news of 15 Dec, which stopped buys to 30 Dec: \"Brodale cuts its forecast\", example.invalid"),
        ("PULC", "clear", "", "News read from 7 Dec. Bad company news of 17 Dec, which stopped buys to 4 Jan: \"Pulcova cuts its forecast\", example.invalid"),
        ("PULB", "held", "bad-news", "News read from 7 Dec. Held back by the news until 6 Jan. \"Pulbrook cuts its forecast\", example.invalid, 18 Dec. " + NoCloseBefore),
        ("PULA", "held", "bad-news", "News read from 7 Dec. Held back by the news until 8 Jan. \"Pulmont cuts its forecast\", example.invalid, 22 Dec. " + NoCloseBefore),
        ("PICA", "shown", "bad-news", "News read from 17 Dec. Bad company news: \"Picton cuts its forecast\", example.invalid, 22 Dec, before it was picked. It stops buys to 7 Jan. " + NoCloseBefore + ". It does not stop the AI stock picker"),
        ("PARA", "clear", "", "News read from 17 Dec. Nothing bad found, read at 8:30 am"),
    ];

    [Fact]
    public async Task EveryOrderOfTheSevenStrategiesOnEachIndexIsReadWithTheBooksAmongThemAndEachAnswersFromItsOwnNews()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var (news, model, archive, calendar, output) = (new StockNews(NewsStories(), clock), new RulingModel(), new FiledArchive(NewsFilings()), new DatedCalendar(NewsResultDates()), new StringWriter());
        var run = await ReadTheMorning(NewsReader(store, clock, news, model, archive, calendar), OrderReadDay, output);

        Assert.Null(run.Stop);
        Assert.Equal(OrderReadNight, run.Night);

        // Each of the seven on each of the three indexes, and the picker's two after them.
        Assert.Equal(
            new[] { "GSPC", "MID", "SML" }.SelectMany(index => new[] { "breakout", "dip", "drift", "heavyweight", "improving", "pullback", "quality" }.Select(family => (index, family))),
            run.Orders.Where(read => read.Order.Family is not null).Select(read => (read.Order.Index, read.Order.Family!)).Order());
        Assert.Equal(["PICA", "PARA"], run.Orders.Where(read => read.Order.Family is null).Select(read => read.Order.Ticker));

        // Every answer in the order read, the orders at the open first, then the nearest its price.
        Assert.Equal(MorningAnswers, run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));

        // The first day read is the tenth trading day before the pick, the books' last day their second morning.
        Assert.All(run.Orders, read => Assert.Equal(read.Order.Listed == OrderPickNight ? new DateOnly(2026, 12, 7) : new DateOnly(2026, 12, 17), read.Morning.From));
        Assert.All(run.Orders.Where(read => HowItSells.IsBook(read.Order.Family)), read => Assert.Equal((OrderReadNight, new DateOnly(2027, 1, 6)), (read.Order.Listed, read.Order.LastDay)));
        Assert.Equal((new DateOnly(2027, 1, 21), new DateOnly(2027, 1, 6)), (Of(run, "PULA").Order.LastDay, Of(run, "PULC").Order.LastDay));

        // Which fund each fell with, and one neither fund explains.
        Assert.Equal((FellWith.Sector, FellWith.Index, null), (Of(run, "BROC").Morning.FellWith, Of(run, "DIPC").Morning.FellWith, Of(run, "DRIA").Morning.FellWith));

        // What was asked: each stock's news once over its own days, its filings where the SEC holds it, the calendar once from the day on.
        Assert.Equal(run.Orders.Select(read => (read.Order.Ticker, read.Morning.From, OrderReadDay)), news.Asked);
        Assert.Equal(22, archive.Asked.Count(asked => asked.StartsWith("submissions", StringComparison.Ordinal)));
        Assert.Equal(["page 0000900021-26-000009", "document quac8k.htm", "document quacrelease.htm", "page 0000900018-26-000004", "document hevcnt.htm"], archive.Asked.Where(asked => !asked.StartsWith("submissions", StringComparison.Ordinal)));
        Assert.Equal((OrderReadDay, new DateOnly(2027, 5, 5)), Assert.Single(calendar.Asked));

        // 22 ordinary stories, 13 of the cases' own and 2 filings are put to the model, one of them twice for an answer code cannot
        // read, the 13 answered yes looked at again, and the 11 of them that hold of a kind that stops a buy put to a third look:
        // not the analyst's cut, and not the columnist's fear, which its second look did not hold. Whose news a story is is asked of
        // the 9 news stories among those 11, each company's own filings being its own, and of the analyst's, and what he changed of
        // the analyst's alone.
        Assert.Equal((37, 13, 11, 73), (run.Asked, run.SecondLooks, run.ThirdLooks, model.Requests));
        Assert.Equal((13, 11, 10, 1), (model.Second.Count(), model.Third.Count(), model.Whose.Count(), model.Analysts.Count()));
        Assert.Equal(["11"], Query(store, $"SELECT json_extract(detail, '$.whoseAsked') FROM run_log WHERE run_id = '{run.RunId}';"));
        Assert.Equal(1, model.Released);

        // None of the looks' texts names a company or a ticker, where the question of whose news it is names the one it asks of; each
        // second look is shown the title and one sentence alone, and each third the whole text its first was.
        Assert.All(model.Whose.Concat(model.Analysts), request => Assert.Contains(EveryNewsOrder, order => request.Text.StartsWith($"Company: {order.Company} ({order.Ticker})\nTitle: {order.Short} ", StringComparison.Ordinal)));
        Assert.All(model.Asked.Except(model.Whose).Except(model.Analysts), request => Assert.DoesNotContain(EveryNewsOrder, order => request.Text.Contains(order.Short, StringComparison.OrdinalIgnoreCase) || request.Text.Contains(order.Ticker, StringComparison.Ordinal)));
        Assert.Contains(model.First, request => request.Text == "[0] [company] cuts its forecast\n[1] [company] ([ticker]) was in the news.\n[2] " + CutsItsForecast || request.Text.StartsWith("[0] [company] cuts its forecast\n[1] ", StringComparison.Ordinal));
        Assert.All(model.Second, request => Assert.Equal(2, request.Text.Split('\n').Length));
        Assert.All(model.Third, request => Assert.Contains(model.First, first => first.Text == request.Text));

        // Each line is printed as it is read, and the run's end says what it came to.
        var said = output.ToString();

        Assert.All(MorningAnswers, answer => Assert.Contains(answer.Line, said, StringComparison.Ordinal));
        Assert.Contains("11 could buy, 11 would be held and 1 of the AI stock picker's shown; 1 not read, 8 with bad company news, 0 with news not settled yet, 3 with results due; 40 new stories and filings, 37 put to the local model, 13 looked at twice and 11 a third time", said, StringComparison.Ordinal);
    }

    // What a morning leaves in the store: every story and filing with its words, its time and its link, whether it was asked, only
    // listed, dropped or a copy and why; every answer with the sentence it rests on; and each order's own answer, which the accounts
    // buy by.
    [Fact]
    public async Task EveryStoryAndFilingAMorningReadIsKeptWithWhatWasMadeOfItAndEveryAnswerWithTheSentenceItRestsOn()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()), OrderReadDay);

        Assert.Equal(["asked|37", "copy|1", "dropped|1", "listed|1"], Query(store, "SELECT state, COUNT(*) FROM order_story GROUP BY state ORDER BY state;"));
        Assert.Equal(["BROC|Brovane Group cuts its forecast|" + WhoseNews.OtherListing], Query(store, "SELECT ticker, title, why FROM order_story WHERE state = 'dropped';"));
        Assert.Equal(["BROA|Brodale forecast cut hits its shares|Brodale cuts its forecast"], Query(store, "SELECT c.ticker, c.title, f.title FROM order_story c JOIN order_story f ON f.ticker = c.ticker AND f.story_id = c.copy_of WHERE c.state = 'copy';"));
        Assert.Equal(["HEVC|424B2|424B2|null"], Query(store, "SELECT ticker, form, title, characters FROM order_story WHERE state = 'listed';"));
        Assert.Equal(
            ["HEVC|0000900018-26-000004|NT 10-K|null|2026-12-31T22:10:00Z", "QUAC|0000900021-26-000009|8-K|7.01,9.01|2026-12-30T21:05:00Z"],
            Query(store, "SELECT ticker, story_id, form, items, published_at FROM order_story WHERE source = 'filing' AND state = 'asked' ORDER BY ticker;"));
        Assert.Equal("example.invalid|https://example.invalid/PULA/2026-12-22-15|2026-12-22T15:00:00Z|2027-01-05T13:30:00Z", Assert.Single(Query(store, "SELECT site, link, published_at, fetched_at FROM order_story WHERE ticker = 'PULA' AND title = 'Pulmont cuts its forecast';")));

        // The words as they were sent by the provider, with the company's name in them.
        using (var connection = store.Open())
        using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT text_gzip FROM order_story WHERE ticker = 'PULA' AND title = 'Pulmont cuts its forecast';";

            Assert.Equal("Pulmont Corp (NYSE:PULA) was in the news. " + CutsItsForecast, ResultsReleases.Decompressed((byte[])select.ExecuteScalar()!));
        }

        Assert.Equal(["cannot tell|none|1", "no|none|22", "null|null|1", "yes|accounts|1", "yes|analyst|1", "yes|forecast|10", "yes|other|1"], Query(store, "SELECT answer, kind, COUNT(*) FROM order_story_answer GROUP BY answer, kind ORDER BY IFNULL(answer, 'null'), kind;"));
        Assert.Equal(["DRIC|" + OrderNewsQuestion.NotJson], Query(store, "SELECT ticker, cause FROM order_story_answer WHERE cause IS NOT NULL;"));
        Assert.Equal(["DRIB|In his piece a columnist fears the worst for its shares.|no"], Query(store, "SELECT ticker, words, second FROM order_story_answer WHERE second <> 'yes';"));
        Assert.Equal([CutsItsForecast + "|yes"], Query(store, "SELECT words, second FROM order_story_answer WHERE ticker IN ('PULA', 'QUAC') AND answer = 'yes';").Distinct());
        Assert.Contains(CutsItAgain, Query(store, "SELECT words FROM order_story_answer WHERE ticker = 'BROB' AND answer = 'yes';"));

        // The third look's answer beside the first two's, on the stories both of them held of a kind that stops a buy and no other,
        // each given under this version and none carried from an earlier one.
        Assert.Equal(
            ["accounts|{\"whom\":\"[company]\",\"when\":\"recent\",\"claim\":\"yes\"}|1", "forecast|{\"whom\":\"[company]\",\"earnings\":\"not said\",\"sales\":\"not said\",\"forecast\":\"lowered\"}|10"],
            Query(store, "SELECT kind, third, COUNT(*) FROM order_story_answer WHERE third IS NOT NULL GROUP BY kind, third ORDER BY kind;"));
        Assert.Equal(["null|null|37"], Query(store, "SELECT third_cause, carried_from, COUNT(*) FROM order_story_answer GROUP BY third_cause, carried_from;"));

        // Each order's own row says what the run says, under the morning's slot, and every one of them binds.
        Assert.Equal(["2027-01-05|08:30|1|1|23"], Query(store, "SELECT session_date, slot, binds, pin, COUNT(*) FROM order_news GROUP BY session_date, slot, binds, pin;"));
        Assert.Equal(
            run.Orders.Select(read => $"{read.Order.Index}|{read.Order.Who}|{read.Order.Ticker}|{read.Order.Family ?? "null"}|{(read.Order.Family is null ? 0 : 1)}|{read.Morning.State}|{string.Join(',', read.Morning.Reasons)}").Order(StringComparer.Ordinal),
            Query(store, "SELECT index_code, who, ticker, family, stops, state, reasons FROM order_news;").Order(StringComparer.Ordinal));
        Assert.All(
            Query(store, "SELECT ticker, detail FROM order_news;").Select(row => row.Split('|', 2)),
            row => Assert.Equal(OrderNewsWords.Text(OrderNewsWords.Line(Of(run, row[0]).Morning)), OrderNewsWords.Text(OrderNewsWords.Line(OrderMorning.FromJson(row[1])))));

        // The one 8-K of the days read, kept a second time for telling whether its company is being bought out, which it says nothing
        // of; the late notice is no such report.
        Assert.Equal(["QUAC|0000900021-26-000009|8-K|7.01,9.01|2026-12-30T21:05:00Z|2027-01-05T13:30:00Z"], Query(store, "SELECT ticker, accession, form, items, published_at, fetched_at FROM order_agreement;"));

        // Whose news each story that would stop a buy is, with the analyst's beside what he changed, each answered under this version's
        // model and none of a filing's.
        Assert.Equal(
            ["its news|null|9", "its news|rating cut|1"],
            Query(store, "SELECT about, change, COUNT(*) FROM order_story_whose WHERE cause IS NULL AND pin = 1 GROUP BY about, change ORDER BY change;"));
        Assert.Equal(["DIPA"], Query(store, "SELECT ticker FROM order_story_whose WHERE change IS NOT NULL;"));
        Assert.Empty(Query(store, "SELECT one.ticker FROM order_story_whose AS one JOIN order_story AS told ON told.ticker = one.ticker AND told.story_id = one.story_id WHERE told.source = 'filing';"));

        // The run's own row: 23 stocks fetched, 40 stories and filings, one report, 37 answers, whose news 10 of them are and 23 orders.
        // The model's file was hashed whole the evening before, in the same week, so the morning compares its size and its modified
        // time.
        Assert.Equal(["ok|134|73|51|08:30|2027-01-04|23|11|11|1|0|37|13|11|" + ReadingPins.SizeAndTime], Query(store, $"SELECT outcome, rows_written, model_calls, network_requests, json_extract(detail, '$.kind'), json_extract(detail, '$.night'), json_extract(detail, '$.orders'), json_extract(detail, '$.clear'), json_extract(detail, '$.held'), json_extract(detail, '$.shown'), json_extract(detail, '$.notSettled'), json_extract(detail, '$.asked'), json_extract(detail, '$.secondLooks'), json_extract(detail, '$.thirdLooks'), json_extract(detail, '$.fileCheck') FROM run_log WHERE run_id = '{run.RunId}';"));

        // Nothing kept is changed or taken out again.
        foreach (var (table, column) in new[] { ("order_news_pin", "model"), ("order_news_read", "ticker"), ("order_story", "title"), ("order_story_answer", "ticker"), ("order_story_whose", "ticker"), ("order_agreement", "title"), ("order_news", "state") })
        {
            Assert.Contains("takes inserts alone", Assert.Throws<SqliteException>(() => store.Execute($"UPDATE {table} SET {column} = 'x';")).Message, StringComparison.Ordinal);
            Assert.Contains("takes inserts alone", Assert.Throws<SqliteException>(() => store.Execute($"DELETE FROM {table};")).Message, StringComparison.Ordinal);
        }
    }

    // ---- nothing else moves ---------------------------------------------------------

    static readonly string[] OrderNewsTables = ["order_news_pin", "order_news_read", "order_story", "order_story_answer", "order_story_whose", "order_agreement", "stock_deal", "order_news"];

    // Every table's rows but the read's own and the log's.
    static string EverythingElse(TemporaryStore store) => EveryRowBut(store, [.. OrderNewsTables, "run_log"]);

    static string EveryRowBut(TemporaryStore store, params string[] tables) =>
        string.Join('\n', Query(store, "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name;")
            .Except(tables, StringComparer.Ordinal)
            .Select(table => table + ": " + string.Join('\n', Query(store, $"SELECT * FROM \"{table}\";"))));

    static async Task<IReadOnlyList<string>> OrderStatesOf(TemporaryStore store, DateOnly night)
    {
        var (indices, _) = await AccountOrderWork.IndicesAsync(new PaperReads(store.DatabaseFile), night, AccountSettings.Example);

        return [.. indices.SelectMany(index => OrderStatuses.Of(index, night, recorded: true)).Select(state => JsonSerializer.Serialize(state))];
    }

    // A read by hand writes its own eight tables and the log's row alone: every other table, every order's state, and every page that
    // draws an order read the same before it and after it.
    [Fact]
    public async Task AReadByHandMovesNoOrderNoPageAndNoTableButItsOwn()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        string[] pages = ["home", "tonight", "paper/orders", "paper/accounts", "paper/rule/quality", "reached", "judge", "judge-trades"];

        // The night's own lists of order changes, and one check of its session that found no price reached.
        await new OrderChangesRun(new CallClock(InNewYork(OrderReadNight, 21, 0)), store.DatabaseFile, store.Root, new SilentPhone()).RunAsync(OrderReadNight, word: true, TextWriter.Null);
        store.Execute(string.Join("\n", NewsOrders.Where(order => !order.Monthly).Select(order => RowOf(
            "reach_check",
            ("run_id", "fill-check-constructed"), ("session_date", Day(OrderReadNight)), ("slot", "10:00"), ("index_code", order.Index), ("kind", ReachChecks.Buy), ("who", SetupNames.WhoOf(order.Family, Universes.ByCode(order.Index)!.Name)), ("ticker", order.Ticker),
            ("listed", Day(OrderPickNight)), ("price", "50.00"), ("open", AtTwo(order.Close)), ("low", AtTwo(order.Close)), ("high", AtTwo(order.Close)), ("last", AtTwo(order.Close)), ("quoted_at", "2027-01-04T14:45:00Z"), ("state", ReachChecks.NotYet), ("asked", 1), ("checked_at", "2027-01-04T15:01:00Z")))));

        // The surface writes a row of its own at the instant it starts, so its second start is a second later.
        async Task<IReadOnlyList<string>> Drawn(int second)
        {
            using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(InNewYork(OrderReadDay, 8, 50).AddSeconds(second), SessionZones.UnitedStates));
            using var client = host.CreateClient();
            var drawn = new List<string>();

            foreach (var page in pages.SelectMany(page => new[] { 500, 400, 600 }.Select(index => FormattableString.Invariant($"{page}?universe={index}"))))
            {
                drawn.Add(page + "\n" + await client.GetStringAsync("/screens/" + page));
            }

            return drawn;
        }

        var (before, states, drawn) = (EverythingElse(store), await OrderStatesOf(store, OrderReadNight), await Drawn(0));

        Assert.True(states.Count >= 23, $"The store holds {states.Count} orders, fewer than the 23 read.");

        // Every page but Plans draws an order or a pick of this store, so one that could draw none is no page held.
        Assert.All(pages.Where(page => page != "tonight"), page => Assert.Contains(drawn, one => one.StartsWith(page + "?", StringComparison.Ordinal) && EveryNewsOrder.Any(order => one.Contains(order.Ticker, StringComparison.Ordinal))));

        await NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel()).ReadAsync(OrderReadDay, OrderNewsReader.Hand, null, TextWriter.Null);

        Assert.Equal(["hand|0|23"], Query(store, "SELECT slot, binds, COUNT(*) FROM order_news GROUP BY slot, binds;"));
        Assert.Equal(before, EverythingElse(store));
        Assert.Equal(states, await OrderStatesOf(store, OrderReadNight));
        Assert.Equal(drawn, await Drawn(1));
    }

    // The read's tables are named by its reader, by the migrations that made them and by the one reader of the accounts, which takes
    // from them which mornings held an order, what a day's line says of each, which stocks are being bought out and whether that has
    // changed since it last read them: no page, order or fill reads one for itself, but for a press of Wrong story, which keeps the
    // story it marks as a morning read it, Run's list of what each mark changed, and the month's winners, which tell an order the check
    // before the open held back.
    [Fact]
    public void TheReadsTablesAreNamedByItsReaderItsMigrationsAndTheOneReaderOfTheAccounts()
    {
        var named = new Regex(@"\b(?:order_(?:news|story|agreement)|industry_story|stock_deal)", RegexOptions.CultureInvariant);
        var sources = Repository.SourceFiles()
            .Select(file => Path.GetRelativePath(Repository.Root, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(file => !file.StartsWith("src/EquityBrief.Tests/", StringComparison.Ordinal))
            .ToArray();

        Assert.True(sources.Length >= 100, $"Scanned {sources.Length} shipped source files, expected at least 100.");
        Assert.Equal(
            ["src/EquityBrief.Api/Reading/ReadApi.NewsTest.cs", "src/EquityBrief.Api/Reading/ReadApi.WrongStory.cs", "src/EquityBrief.Data/Migrations/SchemaMigrations.cs", "src/EquityBrief.Data/PaperReads.Causes.cs", "src/EquityBrief.Data/PaperReads.Deals.cs", "src/EquityBrief.Data/PaperReads.Held.cs", "src/EquityBrief.Data/PaperReads.OrderNews.cs", "src/EquityBrief.Data/PaperReads.Replaced.cs", "src/EquityBrief.Data/PaperReads.Strategies.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Bring.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Deals.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Fetch.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Industry.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Model.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Pressed.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Stock.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Trial.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Whose.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.Word.cs", "src/EquityBrief.Worker/OrderNews/OrderNewsReader.cs", "src/EquityBrief.Worker/Winners/AccountWinners.cs", "src/EquityBrief.Worker/Winners/PastWinners.cs"],
            sources.Where(file => named.IsMatch(SourceStatements.WithoutComments(File.ReadAllText(Path.Combine(Repository.Root, file))))).Order(StringComparer.Ordinal));
    }
}
