using System.Globalization;
using System.Text.RegularExpressions;

using EquityBrief.Core.Candidates;
using EquityBrief.Core.Families;
using EquityBrief.Core.Loop;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;
using EquityBrief.Data;
using EquityBrief.Worker.Paper;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// What a strategy's earlier settings picked, ordered, bought and sold, on no page and whole in the store: every table of the schema
// that names a strategy is read from the first session of the settings running now or stands here with why it is read whole; each such
// table's rows by the day each was listed; and every page of the three indexes over a store whose settings were replaced with an
// order waiting, a stock held and a trade sold, word for word as over a store that never held a row of the three.
// see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
public partial class FixtureExpectations
{
    // The tables that name a strategy and are read whole, by why.
    static readonly (string Why, string[] Tables)[] ReadWholeOfASetting =
    [
        ("a night's reading of every stock and the settings the night was worked at", [
            "dip_night", "dip_result", "family_night", "forming_row", "gate_result", "heavyweight_night", "heavyweight_rule_night", "improving_night", "index_family_night",
            "index_heavyweight_rule_night", "list_rule", "quality_night", "quality_result", "rule_night", "setup_night"]),
        ("past years worked by a test, and what was made of them", [
            "book_record", "buy_range_width", "check_settled", "departed_setup", "fill_odds", "ledger_summary", "long_outlier", "long_reading", "long_search", "long_setup", "loop_alarm", "loop_finding",
            "loop_idea", "loop_link", "loop_model", "loop_pooled", "loop_proposal", "loop_reading", "loop_reference", "loop_rule", "loop_rule_unit", "loop_rule_year", "loop_test", "notebook", "plan_point",
            "release_answer_edge", "research_ask", "research_failure", "research_idea", "rule_record", "rule_version", "setup", "stop_day", "survivor", "survivor_state", "sweep_answer", "take_profit_day",
            "verdict_basis", "verdict_revision", "version_block", "version_score", "waiting_variant"]),
        ("the register, and what was put to the operator or pressed", [
            "candidate_register", "loop_applied", "loop_decision", "promotion_case", "promotion_case_words", "promotion_press", "promotion_swap", "provisional_setting"]),
        ("what a month's winners came to, kept as the month stood", ["month_winner"]),
        ("the operator's own trades", ["taken_record", "taken_trade"]),
        ("what a new test made on past prices, each row read only beside the settings it was worked at", ["test_past"]),
        ("a fill, read only with the trade it filled", ["trade_fill"]),
        ("the news study's own sample of finished trades, drawn once and read by its own report alone", ["news_study_trade"]),
    ];

    // Every strategy on every index, a price strategy's settings from 16 November and a portfolio's from 1 December.
    static readonly RunningSetting[] EverySetting =
    [
        .. from index in new[] { "GSPC", "MID", "SML" }
           from one in new[]
           {
               (Strategy: SetupFamilies.Pullback, From: new DateOnly(2026, 11, 16)), (BreakoutRule.Name, new(2026, 11, 16)), (DriftRule.Name, new(2026, 11, 16)), (DipRule.Name, new(2026, 11, 16)),
               (ImprovingRule.Name, new(2026, 12, 1)), (HeavyweightRule.Name, new(2026, 12, 1)), (QualityRule.Name, new(2026, 12, 1)),
           }
           select new RunningSetting(index, one.Strategy, one.From),
    ];

    static IReadOnlyList<(string Name, string Type, bool Needed)> ColumnsHeldBy(TemporaryStore store, string table) =>
        [.. FamilyRows(store, $"SELECT name, type, \"notnull\" + pk > 0 FROM pragma_table_info('{table}');").Select(row => row.Split('|')).Select(row => (row[0], row[1], row[2] == "1"))];

    // A row of any table: the cells given, and in every other column that has to hold one a value of its own.
    static string AnyRow(string table, IReadOnlyList<(string Name, string Type, bool Needed)> columns, int at, IReadOnlyCollection<(string Column, object Value)> cells) => RowOf(
        table,
        [
            .. cells,
            .. columns.Where(column => column.Needed && cells.All(cell => cell.Column != column.Name)).Select(column => (column.Name, column.Type switch { "INTEGER" => at, "REAL" => at + 0.5, _ => (object)$"{column.Name} {at}" })),
        ]);

    static string[] TickersOf(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();

        command.CommandText = $"SELECT ticker FROM {table};";

        var held = new List<string>();

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            held.Add(reader.GetString(0));
        }

        return [.. held.Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void EveryTableNamingAStrategyIsReadFromItsRunningSettingsOrToldWhyItIsReadWhole()
    {
        using var store = new TemporaryStore().Migrated();
        string[] naming =
        [
            .. FamilyRows(store, "SELECT held.name, own.name FROM pragma_table_list held JOIN pragma_table_info(held.name) own WHERE held.schema = 'main' AND held.type = 'table' AND held.name NOT LIKE 'sqlite_%';")
                .Select(row => row.Split('|'))
                .Where(row => row[1] is "family" or "evaluator" or "who" or "candidate" or "rule" or "owner" || Regex.IsMatch(row[0], "^(index_)?(dip|improving|quality|heavyweight|family|rule)_"))
                .Select(row => row[0]).Distinct().Order(StringComparer.Ordinal),
        ];
        string[] hidden = [.. PaperReads.OfASetting.Select(table => table.Table).Concat(PaperReads.OfItsAccount).Order(StringComparer.Ordinal)];

        Assert.True(hidden.Length > 30, $"{hidden.Length} tables hold a strategy's picks and trades and its account, expected over 30.");
        Assert.Equal(naming, hidden.Concat(ReadWholeOfASetting.SelectMany(group => group.Tables)).Order(StringComparer.Ordinal));

        using var held = RunningSettings.Use(EverySetting);
        using var reader = OpenedWithoutTheStopped(store);
        using var command = reader.CreateCommand();

        command.CommandText = $"SELECT group_concat(name, ' ') FROM (SELECT name FROM temp.sqlite_master WHERE type = 'view' AND name <> '{PaperReads.LeftOut}' ORDER BY name);";

        // The run log names no strategy and has a view for one row alone, the one saying older settings' trades were closed.
        Assert.Equal(hidden.Append("run_log").Order(StringComparer.Ordinal), Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!.Split(' '));
    }

    // Each table with a row of every strategy it can hold one of listed the day before its settings' first session and one on that day, and
    // one of no strategy listed years before. Read by a page, the first of each pair is gone and every other row stands; the store keeps them
    // all, and so does whatever reads with nothing held or with nothing to leave out.
    [Fact]
    public void ARowListedBeforeItsStrategysRunningSettingsIsReadByNoPageAndTheStoreKeepsIt()
    {
        using var store = new TemporaryStore().Migrated();
        var laid = new Dictionary<string, List<(string Tag, bool Kept)>>(StringComparer.Ordinal);
        var rows = new List<string> { "PRAGMA ignore_check_constraints = 1;", "PRAGMA foreign_keys = 0;", "BEGIN;" };
        var (at, fixedFives) = (0, 0);

        foreach (var table in PaperReads.OfASetting)
        {
            var columns = ColumnsHeldBy(store, table.Table);
            var (indexed, byFamily) = (columns.Any(column => column.Name == "index_code"), columns.Any(column => column.Name == "family"));

            laid[table.Table] = [];

            void Add(string tag, DateOnly listed, RunningSetting? of, bool kept, string? words = null)
            {
                var cells = new List<(string Column, object Value)> { ("ticker", tag), (table.Listed, Day(listed)) };

                if (indexed)
                {
                    cells.Add(("index_code", of?.Index ?? "GSPC"));
                }

                if (table.Strategy is null)
                {
                    cells.Add(byFamily ? ("family", of?.Strategy ?? "another") : ("who", of is null ? "another account" : WhoStored(of)));
                }

                if (words is not null)
                {
                    cells.Add(("words", words));
                }

                rows.Add(AnyRow(table.Table, columns, ++at, cells));
                laid[table.Table].Add((tag, kept));
            }

            foreach (var one in EverySetting.Where(one => (indexed || one.Index == "GSPC") && (table.Strategy ?? one.Strategy) == one.Strategy))
            {
                Add($"{one.Index} {one.Strategy} before", one.From.AddDays(-1), one, kept: false);
                Add($"{one.Index} {one.Strategy} first", one.From, one, kept: true);
            }

            if (table.Strategy is null)
            {
                Add("of no strategy", new(2020, 1, 2), null, kept: true);
            }

            // The AI stock picker's stopped fixed 5 stands in no strategy's rows, and its own are read by no page whatever day they are of.
            if (columns.Any(column => column.Name == "who"))
            {
                rows.Add(AnyRow(table.Table, columns, ++at, [("ticker", "of the stopped fixed 5"), (table.Listed, "2027-01-05"), ("who", OrderChanges.FixedFiveWho("p2", "S&P 500"))]));
                laid[table.Table].Add(("of the stopped fixed 5", false));
                fixedFives++;
            }

            // A night since that sold what an earlier setting bought says so in its words alone.
            if (table.Table == "order_change")
            {
                Add("sold for an earlier setting", new(2027, 1, 4), EverySetting[0], kept: false, "Bought 3 Nov under revision 6, sold at $41.00");
                Add("sold from before the register", new(2027, 1, 4), EverySetting[^1], kept: false, "Bought 3 Nov before its first registration, sold at $41.00");
                Add("sold for the running one", new(2027, 1, 4), EverySetting[0], kept: true, "Bought 3 Dec, sold at $41.00");
            }
        }

        rows.Add("COMMIT;");
        store.Execute(string.Join("\n", rows));

        Assert.Equal(29, laid.Count);
        Assert.True(fixedFives >= 3, $"{fixedFives} tables hold a row by its account's name, expected at least 3.");
        Assert.All(laid.Values, tags => Assert.True(tags.Count >= 2));

        void Holds(SqliteConnection reader, Func<(string Tag, bool Kept), bool> kept, string from = "") =>
            Assert.All(laid, table => Assert.Equal(table.Value.Where(kept).Select(row => row.Tag).Order(StringComparer.Ordinal), TickersOf(reader, from + table.Key)));

        using (RunningSettings.Use(EverySetting))
        {
            using (var reader = OpenedWithoutTheStopped(store))
            {
                Holds(reader, row => row.Kept);
                Holds(reader, _ => true, "main.");
            }

            // A comparison of a replaced setting with the running one reads with nothing to leave out.
            using (RunningSettings.Use([]))
            {
                using var whole = OpenedWithoutTheStopped(store);

                Holds(whole, _ => true);
            }
        }

        // The connection its pool hands back is laid again once the settings have been replaced since.
        using (RunningSettings.Use([.. EverySetting.Select(one => one with { From = new(2027, 1, 4) })]))
        {
            using var reader = OpenedWithoutTheStopped(store);

            Holds(reader, row => row.Tag is "of no strategy" or "sold for the running one");
        }

        // The S&P 500's own tables name no index, and settings another index's strategy replaced take no row off them.
        string[] ofItsOwn = [.. laid.Keys.Where(table => ColumnsHeldBy(store, table).All(column => column.Name != "index_code"))];

        Assert.Equal(["family_pick", "family_result", "family_trade", "heavyweight_holding", "heavyweight_rule_holding"], ofItsOwn.Order(StringComparer.Ordinal));

        using (RunningSettings.Use([new("MID", SetupFamilies.Pullback, new(2027, 1, 4)), new("SML", BreakoutRule.Name, new(2027, 1, 4))]))
        {
            using var reader = OpenedWithoutTheStopped(store);

            Assert.All(ofItsOwn, table => Assert.Equal(laid[table].Select(row => row.Tag).Order(StringComparer.Ordinal), TickersOf(reader, table)));
        }

        using (var whole = OpenedWithoutTheStopped(store))
        {
            Holds(whole, _ => true);
        }
    }

    // The sums' line on a strategy's own paper account, worked by a run an hour before its settings were registered and by one at that
    // instant, beside a half over past years, a strategy whose settings began by its code and the AI stock picker's own line. Read by a
    // page, the first is gone and every other stands; the store keeps them all.
    [Fact]
    public void TheSumsLineOnAnAccountAReplacedSettingRanIsReadByNoPageAndTheStoreKeepsIt()
    {
        using var store = new TemporaryStore().Migrated();
        var changed = new DateTimeOffset(2027, 1, 4, 16, 30, 0, TimeSpan.Zero);
        RunningSetting[] running = [new("MID", DriftRule.Name, new(2027, 1, 4), changed), new("MID", QualityRule.Name, new(2026, 12, 1))];
        var rows = new List<string> { "PRAGMA ignore_check_constraints = 1;", "PRAGMA foreign_keys = 0;" };
        var laid = new List<(string Row, bool Kept)>();
        var at = 0;

        void Add(string run, string family, string half, bool kept)
        {
            rows.AddRange(PaperReads.OfItsAccount.Select(table => AnyRow(table, ColumnsHeldBy(store, table), ++at, [("run_id", run), ("index_code", "MID"), ("family", family), ("half", half)])));
            laid.Add(($"{run}|{family}|{half}", kept));
        }

        Add("verdict-sums-20270104T153000Z", DriftRule.Name, "live", kept: false);
        Add("verdict-sums-20270104T163000Z", DriftRule.Name, "live", kept: true);
        Add("verdict-sums-20270104T153000Z", DriftRule.Name, "recent", kept: true);
        Add("verdict-sums-20261130T120000Z", QualityRule.Name, "live", kept: false);
        Add("verdict-sums-20270104T153000Z", QualityRule.Name, "live", kept: true);
        Add("verdict-sums-20261130T120000Z", "the AI stock picker", "live", kept: true);
        store.Execute(string.Join("\n", rows));

        string[] Read(SqliteConnection reader, string table)
        {
            using var command = reader.CreateCommand();

            command.CommandText = $"SELECT group_concat(line, ';') FROM (SELECT run_id || '|' || family || '|' || half AS line FROM {table} ORDER BY rowid);";

            return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!.Split(';');
        }

        using var held = RunningSettings.Use(running);
        using var page = OpenedWithoutTheStopped(store);

        Assert.All(PaperReads.OfItsAccount, table =>
        {
            Assert.Equal(laid.Where(row => row.Kept).Select(row => row.Row), Read(page, table));
            Assert.Equal(laid.Select(row => row.Row), Read(page, "main." + table));
        });
    }

    static string WhoStored(RunningSetting one) => one.Strategy switch
    {
        SetupFamilies.Pullback => "Bounce in an uptrend",
        BreakoutRule.Name => "New high",
        DriftRule.Name => "Strong earnings",
        DipRule.Name => "Short-term dip",
        ImprovingRule.Name => "Getting stronger as a business",
        HeavyweightRule.Name => "Sector heavyweights",
        _ => "Quality at a fair price",
    } + " on the " + one.Index switch { "GSPC" => "S&P 500", "MID" => "S&P 400", _ => "S&P 600" };

    // A strategy's live rule replaced at an instant by the same rule at other settings: its row retired, and the new one registered.
    static string ReplacedAt(NewsOrder order, int id, string at, string parameters) =>
        RowOf(
            "candidate_register",
            ("id", id), ("candidate", LiveRuleOf(order)), ("rule", order.Family), ("test", "constructed"), ("evaluator", EvaluatorOf(order)), ("parameters", "{}"), ("evaluator_version", "v"),
            ("event", "retired"), ("retires", LiveRuleOf(order)), ("registered_at", at))
        + "\n" + RegisteredRow(order, id).Replace("2026-11-15T20:00:00Z", at, StringComparison.Ordinal).Replace("'{}'", $"'{parameters}'", StringComparison.Ordinal);

    // PULB, which the S&P 400's Bounce waits to buy at $50.00; DRIB, which its Strong earnings bought at $49.00 and sold at $55.00; and
    // QUAB, which its Quality bought at $100.00 and holds.
    static readonly string[] OfTheReplaced = ["PULB", "DRIB", "QUAB"];

    // The store with the three settings replaced at 9 pm on the evening of the 6th, each a new revision from the 7th, and the night of the
    // 7th worked since. The operator marked QUAB as bought.
    static async Task<TemporaryStore> ReplacedOnTheSixth()
    {
        var store = await PagedOrderStore();

        NextNight(store, ("DRIB", 49m), ("DRIC", 49m));
        await NightWorked(store, OrderReadDay);
        TradedAt(store, OrderSecondDay, 55m, 100m);
        store.Execute(
            "UPDATE index_rule_trade SET ended_on = '2027-01-06', result = 2.0 WHERE ticker IN ('DRIB', 'DRIC');\n"
            + "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap) VALUES "
            + "('QUAB', '2027-01-05T15:00:00Z', 'MID', 'quality', '2027-01-04', NULL, '100', '2027-01-05', 0, 1, '94', '124', NULL, NULL);");
        await NightWorked(store, OrderSecondDay);

        return store;
    }

    static async Task ReplacedAndWorked(TemporaryStore store, bool closing = false)
    {
        var orders = NewsOrders.ToDictionary(order => order.Ticker, StringComparer.Ordinal);
        var plan = CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn));

        store.Execute(string.Join("\n", ReplacedAt(orders["PULB"], 960, "2027-01-07T02:00:00Z", plan), ReplacedAt(orders["DRIB"], 962, "2027-01-07T02:00:00Z", plan), ReplacedAt(orders["QUAB"], 964, "2027-01-07T02:00:00Z", """{"floor": 6}""")));
        TradedAt(store, OrderThirdDay, 55m, 100m);

        if (closing)
        {
            await ClosedOn(store, OrderThirdDay);
        }

        await NightWorked(store, OrderThirdDay);
    }

    // The pages of the three indexes and of the three stocks, as each is sent at an instant.
    static async Task<IReadOnlyDictionary<string, string>> EveryPageAt(TemporaryStore store, DateTimeOffset at)
    {
        using var host = new Reading.ReadSurface.Host(store.Root, FixedClock.At(at, SessionZones.UnitedStates), asSent: true);
        using var client = host.CreateClient();
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] asked =
        [
            .. from index in new[] { "500", "400", "600" }
               from page in new[] { "home", "tonight", "reached", "paper/orders", "paper/accounts", "paper/shared", "paper/closed", "paper/mine", "paper/changed", "paper/worth" }
                   .Concat(NewsOrders.Select(order => "paper/rule/" + order.Family).Distinct())
               select $"{page}?universe={index}",
            .. OfTheReplaced.SelectMany(ticker => new[] { $"chart/{ticker}?universe=400", $"name/{ticker}?universe=400" }),
        ];

        foreach (var page in asked)
        {
            pages[page] = await client.GetStringAsync("/screens/" + page);
        }

        return pages;
    }

    // The accounts a stock's page draws, in its order, one alone standing without a row of tabs.
    static string[] TabKeysOf(string page) =>
        [.. Regex.Matches(page, "data-acct=\"([^\"]+)\"").Select(tab => tab.Groups[1].Value)];

    // Every page but the shared account's own and a stock's page that draws it, and Accounts without its card.
    static IReadOnlyDictionary<string, string> ButTheSharedAccount(IReadOnlyDictionary<string, string> pages) =>
        pages.Where(page => !page.Key.StartsWith("paper/shared", StringComparison.Ordinal) && !TabKeysOf(page.Value).Any(tab => tab.StartsWith("the-shared-account", StringComparison.Ordinal)))
            .ToDictionary(page => page.Key, page => Regex.Replace(page.Value, "<section class=\"card\" data-card=\"shared-account\">.*?</section>", string.Empty, RegexOptions.Singleline), StringComparer.Ordinal);

    // The words about the first place two pages differ.
    internal static string FirstApart(string one, string other)
    {
        var at = Enumerable.Range(0, Math.Min(one.Length, other.Length)).FirstOrDefault(place => one[place] != other[place], Math.Min(one.Length, other.Length));

        string Around(string page) => page.Substring(Math.Max(0, at - 160), Math.Min(400, page.Length - Math.Max(0, at - 160))).ReplaceLineEndings(" ");

        return $"\n{Around(one)}\nagainst\n{Around(other)}";
    }

    public partial class OrderNewsPages
    {
        [Fact]
        public async Task AReplacedSettingsOrderAndHoldingAndSaleAreOnNoPageAndEveryRowOfThemStaysStored()
        {
            using var store = await ReplacedOnTheSixth();
            var before = await EveryPageAt(store, InNewYork(OrderSecondDay, 20, 55));

            // While the three settings run, the pages draw each of them where it belongs.
            foreach (var (ticker, page) in new[] { ("PULB", "home"), ("PULB", "tonight"), ("PULB", "paper/rule/pullback"), ("DRIB", "paper/closed"), ("DRIB", "paper/rule/drift"), ("QUAB", "tonight"), ("QUAB", "paper/accounts"), ("QUAB", "paper/mine") })
            {
                Assert.Contains(ticker, before[page + "?universe=400"], StringComparison.Ordinal);
            }

            await ReplacedAndWorked(store);

            // The same store as if none of the three had ever been picked, ordered, bought or sold, but for the one line of the night that
            // cancels the order its setting left waiting.
            const string Cancelled = ": cancelled: its revision was replaced on 7 Jan";
            using var never = store.Copy();
            var names = string.Join(", ", OfTheReplaced.Select(ticker => $"'{ticker}'"));
            string[] tables = [.. PaperReads.OfASetting.Select(table => table.Table)];
            string Stored() => string.Join(' ', tables.Select(table => table + ":" + Scalar(store, $"SELECT COUNT(*) FROM {table} WHERE ticker IN ({names});")));
            var stored = Stored();

            never.Execute(string.Join("\n",
            [
                .. FamilyRows(never, "SELECT name FROM sqlite_master WHERE type = 'trigger';").Select(trigger => $"DROP TRIGGER {trigger};"),
                .. tables.Select(table => $"DELETE FROM {table} WHERE ticker IN ({names}){(table == "order_change" ? $" AND words NOT LIKE '%{Cancelled}'" : string.Empty)};"),
            ]));

            var evening = InNewYork(OrderThirdDay, 21, 30);
            var (drawn, neverDrawn) = (await EveryPageAt(store, evening), await EveryPageAt(never, evening));
            var (hidden, without) = (ButTheSharedAccount(drawn), ButTheSharedAccount(neverDrawn));

            // The shared account's one lot of cash bought QUAB, so its own page keeps it, on the index it was bought on, and QUAB's page
            // draws that account and no strategy's.
            // see: The shared account opens on paper on the S&P 400 and 600 and not on the S&P 500
            // see: A stock's page gives each account that holds it or waits for it or has sold it a tab of its own
            Assert.Contains("QUAB", drawn["paper/shared?universe=400"], StringComparison.Ordinal);
            Assert.StartsWith("the-shared-account", Assert.Single(TabKeysOf(drawn["chart/QUAB?universe=400"])), StringComparison.Ordinal);
            Assert.Empty(TabKeysOf(neverDrawn["chart/QUAB?universe=400"]));
            Assert.Equal(["chart/QUAB?universe=400"], drawn.Keys.Except(hidden.Keys).Where(page => !page.StartsWith("paper/shared", StringComparison.Ordinal)));
            Assert.Equal(neverDrawn["paper/shared?universe=600"], drawn["paper/shared?universe=600"]);
            Assert.Equal(neverDrawn["paper/shared?universe=500"], drawn["paper/shared?universe=500"]);

            Assert.True(hidden.Count > 50, $"{hidden.Count} pages read, expected over 50.");
            Assert.All(hidden, page => Assert.True(page.Value == without[page.Key], $"{page.Key} reads otherwise: {FirstApart(page.Value, without[page.Key])}"));

            // No page names one of them but its own and the operator's own trade, and Orders that night the one order to cancel. Quality's
            // stocks next in line are the night's own reading by the settings running now, whatever an earlier setting held.
            static KeyValuePair<string, string>[] Other(IReadOnlyDictionary<string, string> pages, string but = "paper/mine") =>
            [
                .. pages.Where(page => !page.Key.StartsWith("chart/", StringComparison.Ordinal) && !page.Key.StartsWith("name/", StringComparison.Ordinal) && !page.Key.StartsWith("paper/mine", StringComparison.Ordinal) && !page.Key.StartsWith(but, StringComparison.Ordinal))
                    .Select(page => KeyValuePair.Create(page.Key, Regex.Replace(page.Value, "<details class=\"fold quality-next\".*?</details>", string.Empty, RegexOptions.Singleline))),
            ];

            Assert.All(Other(hidden, "paper/orders"), page => Assert.DoesNotMatch("\\b(PULB|DRIB|QUAB)\\b", page.Value));
            Assert.All(Other(hidden), page => Assert.DoesNotMatch("\\b(DRIB|QUAB)\\b", page.Value));
            Assert.Contains("PULB", hidden["paper/orders?universe=400"], StringComparison.Ordinal);
            Assert.Contains("QUAB", hidden["paper/mine?universe=400"], StringComparison.Ordinal);

            // Every row of them is where it was, and the check of the pages against each other finds nothing.
            Assert.Equal(stored, Stored());
            Assert.True(Regex.Count(stored, ":[1-9]") >= 8, stored);
            await TheProofsAgree(store, evening.AddMinutes(1));

            // The night's one line made one of a trade bought before, the night still reads as written and names nothing; with no line at
            // all it reads as not written.
            async Task<string> Orders(int minute) => (await PagesAt(never, "paper/orders", evening.AddMinutes(minute), asSent: true))[400];

            never.Execute($"UPDATE order_change SET words = replace(words, '{Cancelled}', ': sold under revision 1 at $55.00') WHERE ticker = 'PULB';");

            var everyLineHidden = await Orders(1);

            Assert.Contains("data-changes=\"0\"", everyLineHidden, StringComparison.Ordinal);
            Assert.DoesNotContain("PULB", everyLineHidden, StringComparison.Ordinal);

            never.Execute($"DELETE FROM order_change WHERE session_date = '{Day(OrderThirdDay)}';");
            Assert.Contains("data-changes=\"none\"", await Orders(2), StringComparison.Ordinal);

            // The night after names none of the three anywhere but on the shared account's page.
            TradedAt(store, OrderFourthDay, 55m, 100m);
            await NightWorked(store, OrderFourthDay);
            Assert.All(Other(ButTheSharedAccount(await EveryPageAt(store, InNewYork(OrderFourthDay, 21, 30)))), page => Assert.DoesNotMatch("\\b(PULB|DRIB|QUAB)\\b", page.Value));
        }
    }

    // CART, which the S&P 400's Bounce bought from the last night before the settings it runs now, reaches its take-profit of $42 at
    // 10 am: no message says so, and the row is stored. At 3 pm an order of the settings now reaches its price of $38 in the same
    // stock, and its message goes as it would had no check seen the stock before. A trade of the settings now tells its own, and so
    // does the earlier one once the operator has marked it as bought.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public async Task ACheckOfTheDayTellsNothingOfAReplacedSettingsTradeButOneTheOperatorMarkedAsBought()
    {
        var order = NewsOrders.First(one => one.Ticker == "PULB");
        var who = SetupNames.WhoOf(order.Family, OwnStepCandidate.NameOf(order.Index));
        var (before, since) = (new DateOnly(2026, 11, 13), new DateOnly(2026, 11, 16));

        TemporaryStore Registered()
        {
            var store = new TemporaryStore().Migrated();

            store.Execute(RegisteredRow(order, 960));

            return store;
        }

        Watched Held(DateOnly listed) => new(order.Index, ReachChecks.TakeProfit, who, "CART", listed, listed.AddDays(3), 42m);
        Watched Waiting(DateOnly listed) => new(order.Index, ReachChecks.Buy, who, "CART", listed, null, 38m);

        static async Task<string[]> Told(TemporaryStore store, TimeOnly slot, params Watched[] watched)
        {
            var (phone, at) = (new KeptPhone(), InNewYork(OrderReadDay, slot.Hour, slot.Minute));
            var quotes = new RecordedLows([new DayLow("CART", at, 37.50m) { Open = 40m, High = 43m, Last = 42.20m }]);

            Assert.Equal(0, await new FillCheck(FixedClock.At(at, SessionZones.UnitedStates), store.DatabaseFile, quotes, phone).RunAsync(OrderReadDay, slot, watched, true, TextWriter.Null));

            return [.. phone.Sent.Where(one => one.Title == FillCheck.ReachedTitle).Select(one => one.Text)];
        }

        using (var store = Registered())
        {
            Assert.Empty(await Told(store, new(10, 0), Held(before)));
            Assert.StartsWith("Reached its buy price: CART (", Assert.Single(await Told(store, new(15, 0), Held(before), Waiting(since))), StringComparison.Ordinal);
            Assert.Equal(3, Scalar(store, "SELECT COUNT(*) FROM reach_check WHERE ticker = 'CART' AND state = 'reached';"));
        }

        using (var store = Registered())
        {
            Assert.StartsWith("Reached its take-profit: CART (", Assert.Single(await Told(store, new(10, 0), Held(since))), StringComparison.Ordinal);
        }

        using (var store = Registered())
        {
            store.Execute(
                "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap) VALUES "
                + $"('CART', '2026-11-16T15:00:00Z', '{order.Index}', '{order.Family}', '{Day(before)}', NULL, '38', '{Day(since)}', 0, 1, '35', '42', NULL, NULL);");
            Assert.StartsWith("Reached its take-profit: CART (", Assert.Single(await Told(store, new(10, 0), Held(before))), StringComparison.Ordinal);
        }
    }

    // The night after the S&P 400's Strong earnings was replaced sells DRIB, which its older settings bought, and DRIC, which the S&P
    // 600's bought and holds under the settings it still runs. Its phone message tells the second and nothing of the first, until the
    // operator has marked DRIB as bought; its rows hold both each time.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public async Task TheNightsPhoneMessageLeavesOutAReplacedSettingsSaleThatItsRowsHold()
    {
        using var store = await PagedOrderStore();

        // Both bought at $49.00 on the 5th with their stop at $46.00, closed under it at $45.00 on the 6th and sold at the open of the 7th.
        void Traded(DateOnly on, decimal each) => TradedEach(store, on, ticker => ticker is "DRIB" or "DRIC" ? each : NewsOrders.FirstOrDefault(order => order.Ticker == ticker) is { Monthly: false } ? 52m : 100m);

        NextNight(store, ("DRIB", 49m), ("DRIC", 49m));
        await NightWorked(store, OrderReadDay);
        Traded(OrderSecondDay, 45m);
        store.Execute("UPDATE index_rule_trade SET ended_on = '2027-01-06', result = -3.0 WHERE ticker IN ('DRIB', 'DRIC');");
        await NightWorked(store, OrderSecondDay);
        store.Execute(ReplacedAt(NewsOrders.First(order => order.Ticker == "DRIB"), 962, "2027-01-07T02:00:00Z", CandidateEvaluator.Write(PlanHook.ParametersOf(AtTheRulesOwn))));
        Traded(OrderThirdDay, 44m);
        await NightWorked(store, OrderThirdDay);

        async Task<string[]> Told(int minute)
        {
            var phone = new KeptPhone();

            await new OrderChangesRun(new CallClock(InNewYork(OrderThirdDay, 21, minute)), store.DatabaseFile, store.Root, phone).RunAsync(OrderThirdDay, word: true, TextWriter.Null);

            string[] rows = [.. FamilyRows(store, "SELECT ticker, list, words LIKE '%under revision 1 at%' FROM order_change WHERE run_id = (SELECT MAX(run_id) FROM order_change) AND ticker IN ('DRIB', 'DRIC') ORDER BY ticker;")];

            Assert.True(rows.SequenceEqual(["DRIB|sold|1", "DRIC|sold|0"]), string.Join(", ", rows));

            return [.. Regex.Matches(Assert.Single(phone.Sent).Text, "\\bDRI[BC]\\b").Select(named => named.Value).Order(StringComparer.Ordinal)];
        }

        Assert.Equal(["DRIC"], await Told(10));

        store.Execute(
            "INSERT INTO taken_trade (ticker, taken_at, index_code, family, night, sector, fill, fill_date, provisional, entered, stop, target, trail, cap) VALUES "
            + $"('DRIB', '2027-01-05T15:00:00Z', 'MID', 'drift', '{Day(OrderPickNight)}', NULL, '49', '2027-01-05', 0, 1, '46', '60', NULL, NULL);");
        Assert.Equal(["DRIB", "DRIC"], await Told(20));
    }

    // A night whose every line is of a replaced setting: a page still reads it as written, and a line written since of such a setting
    // still ends what a page kept, though the page draws neither.
    // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
    [Fact]
    public async Task ANightWhoseEveryLineIsOfAReplacedSettingStillReadsAsWritten()
    {
        using var store = new TemporaryStore().Migrated();
        var clock = FixedClock.At(InNewYork(OrderThirdDay, 21, 30), SessionZones.UnitedStates);
        var pulled = NewsOrders.First(one => one.Ticker == "PULB");
        var who = SetupNames.WhoOf(pulled.Family, OwnStepCandidate.NameOf(pulled.Index));

        string LineOf(DateOnly night, string words) => RowOf(
            "order_change",
            ("run_id", "order-changes-" + Day(night)), ("session_date", Day(night)), ("list", OrderChanges.Sold), ("place", 1), ("index_code", pulled.Index), ("who", who), ("ticker", "PULB"),
            ("words", $"PULB, {who}: {words}"), ("checked", 1), ("written_at", Day(night) + "T22:00:00Z"));

        store.Execute(string.Join("\n", RegisteredRow(pulled, 960), LineOf(OrderReadNight, "sold at $55.00"), LineOf(OrderReadDay, "sold under revision 1 at $55.00")));

        var api = new Api.Reading.ReadApi(store.DatabaseFile, clock);

        using (api.LeavingOut())
        {
            var reads = new PaperReads(store.DatabaseFile);

            Assert.Equal(Day(OrderReadNight), LinesRead());
            Assert.Equal((OrderReadNight, OrderReadDay), await reads.WrittenNightsAsync());

            var written = await api.AccountsWrittenAsync();

            store.Execute(LineOf(OrderSecondDay, "sold under revision 1 at $56.00"));
            Assert.Equal(Day(OrderReadNight), LinesRead());
            Assert.Equal((OrderReadNight, OrderSecondDay), await reads.WrittenNightsAsync());
            Assert.NotEqual(written, await api.AccountsWrittenAsync());

            // The night of the 5th is one whose order changes were written and checked, with none to tell.
            var night = await api.OrderChangesAsync(OrderReadDay);

            Assert.Equal((0, true), (night!.Changes.Count, night.Checked));
        }

        // The nights whose lines a page reads.
        string LinesRead()
        {
            using var page = OpenedWithoutTheStopped(store);
            using var command = page.CreateCommand();

            command.CommandText = "SELECT group_concat(session_date, ',') FROM (SELECT session_date FROM order_change ORDER BY session_date);";

            return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!;
        }
    }
}
