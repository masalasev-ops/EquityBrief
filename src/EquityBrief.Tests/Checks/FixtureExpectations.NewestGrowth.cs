using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.Families;
using EquityBrief.Core.Ledger;
using EquityBrief.Core.Time;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.Cards;
using EquityBrief.Worker.Improving;
using EquityBrief.Worker.Ledger;
using EquityBrief.Worker.Quality;

namespace EquityBrief.Tests.Checks;

// Fundamentals judges a filing by that filing's own sales growth on the night it is first read. The night's step works each
// member's readings before the refresh has stored what was filed, so until the pass after it a member that filed carries the
// growth of the quarter before.
// see: The buy range of Quality and Fundamentals and the sales growth Fundamentals reads are corrected before the reshuffle of January 2027
public partial class FixtureExpectations
{
    static readonly DateOnly GrowthNight = new(2026, 10, 26);

    // Three members scored 8 in 9 on the night. G01 and G02 filed the quarter to September on the session before it, and G03
    // nothing since the summer. Each quarter's sales stand over 100 the year before, so G01's grew 25 per cent after 10, whose own
    // had slowed from 12; G02's 8 after 10, whose own had sped up from 5; and G03's 10 after 5. The night's rows hold what the
    // night's step read of the facts it had: the quarter to June of all three.
    static readonly (string Ticker, string Cik, int[] Sales)[] GrowthMembers =
    [
        ("G01", "0000000911", [112, 110, 125]),
        ("G02", "0000000912", [105, 110, 108]),
        ("G03", "0000000913", [105, 110]),
    ];

    static TemporaryStore NewestGrowthStore(string index)
    {
        var store = new TemporaryStore().Migrated();
        var night = GrowthNight.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var spans = new[] { ("01-01", "03-31", "05-01"), ("04-01", "06-30", "08-05"), ("07-01", "09-30", "10-23") };

        foreach (var (ticker, cik, sales) in GrowthMembers)
        {
            var facts = new List<FiledFactRow>();

            store.Execute($"INSERT INTO membership (index_code, ticker, joined, \"left\", observed_at) VALUES ('{index}', '{ticker}', '2024-01-02', NULL, '2024-01-02T00:00:00Z');");
            store.Execute($"INSERT INTO company (ticker, fetched_at, cik) VALUES ('{ticker}', '2026-08-01T23:40:00.000Z', '{cik}');");
            store.Execute($"INSERT INTO member_reading (index_code, session_date, ticker, company_value) VALUES ('{index}', '{night}', '{ticker}', '30000000000');");
            QualityBar(store, ticker, night, 100m, 100m);

            foreach (var ((from, to, filed), at) in spans.Take(sales.Length).Select((span, at) => (span, at)))
            {
                foreach (var (year, sold) in new[] { (2025, 100), (2026, sales[at]) })
                {
                    foreach (var (concept, value) in new[] { ("Revenues", sold), ("NetIncomeLoss", 1) })
                    {
                        store.Execute(FormattableString.Invariant($"INSERT INTO filed_fact (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES ('{cik}', '{concept}', '{year}-{from}', '{year}-{to}', '{value}', '{year}-{filed}', '10-Q', 'f{ticker}{year}{at}', 'test');"));
                        facts.Add(new FiledFactRow(concept, Day($"{year}-{from}"), Day($"{year}-{to}"), value, Day($"{year}-{filed}"), "10-Q", $"f{ticker}{year}{at}"));
                    }
                }
            }

            var stepRead = FiledFacts.Read([.. facts.Where(fact => fact.Filed < new DateOnly(2026, 10, 23))], GrowthNight);

            store.Execute(FormattableString.Invariant($"INSERT INTO fundamental_score (index_code, session_date, ticker, quarter, financial, passed, applied, checks) VALUES ('{index}', '{night}', '{ticker}', '2026-{(sales.Length == 3 ? "09-30" : "06-30")}', 0, 8, 9, '[]');"));
            store.Execute($"INSERT INTO ledger_reading (index_code, session_date, ticker, readings, pin) VALUES ('{index}', '{night}', '{ticker}', '{JsonSerializer.Serialize(GrowthRow(stepRead))}', '{LedgerReadings.Version}');");
        }

        return store;

        static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // A row of the catalogue with a figure of its own at every place, so a pass that moves another reading is seen, and the
    // valuation Quality asks of a stock at a place it buys.
    static double?[] GrowthRow(BusinessReading read)
    {
        var row = Enumerable.Range(0, LedgerReadings.Count).Select(at => (double?)GrowthFiller(at)).ToArray();

        row[LedgerReadings.IndexOf("revenue_growth")] = read.RevenueGrowth;
        row[LedgerReadings.IndexOf("growth_change")] = read.GrowthChange;

        return row;
    }

    static double GrowthFiller(int at) => at == LedgerReadings.IndexOf("value_place") ? 0.9 : at + 0.5;

    static IReadOnlyList<string> GrowthAnswers(TemporaryStore store, string index) =>
        FamilyRows(store, $"SELECT ticker, ROUND(growth, 6), ROUND(growth_change, 6), first_read, status, reason FROM improving_result WHERE index_code = '{index}' ORDER BY ticker;");

    [Theory]
    [InlineData("GSPC")]
    [InlineData("SML")]
    public async Task AFilingIsJudgedOnItsOwnSalesGrowthOnTheNightItIsFirstRead(string index)
    {
        using var asTheStepLeftIt = NewestGrowthStore(index);

        await new ImprovingFamily(QualityClock("2026-10-26"), asTheStepLeftIt.DatabaseFile).RunAsync("improving-before");

        // Off the rows as the night's step left them the quarter before is what is judged, each answer the wrong way round.
        Assert.Equal(
            [$"G01|0.1|-0.02|1|{ImprovingRule.Improved}|{ImprovingRule.NotFaster}", $"G02|0.1|0.05|1|{ImprovingRule.Bought}|null", "G03|0.1|0.05|0|null|null"],
            GrowthAnswers(asTheStepLeftIt, index));

        using var store = NewestGrowthStore(index);

        // Two members' growth moved, and the third's, who filed nothing, stands.
        Assert.Equal((3, 2), await new SetupLedger(QualityClock("2026-10-26"), store.DatabaseFile).FiledReadingsAgainAsync(GrowthNight));

        await new ImprovingFamily(QualityClock("2026-10-26"), store.DatabaseFile).RunAsync("improving");

        Assert.Equal(
            [$"G01|0.25|0.15|1|{ImprovingRule.Bought}|null", $"G02|0.08|-0.02|1|{ImprovingRule.Improved}|{ImprovingRule.NotFaster}", "G03|0.1|0.05|0|null|null"],
            GrowthAnswers(store, index));
        Assert.Equal(["G01"], FamilyRows(store, $"SELECT ticker FROM improving_trade WHERE index_code = '{index}';"));

        // The night run again lays its rows off every filing the store holds by then, so the pass has no growth left to move, and the
        // rule answers and buys as it did.
        var answered = GrowthAnswers(store, index);
        var bought = FamilyRows(store, "SELECT rule, index_code, ticker, chosen_on, buy_close, bought_on, ended_on FROM improving_trade;");

        LaidAgain(store);
        Assert.Equal((3, 0), await new SetupLedger(QualityClock("2026-10-26"), store.DatabaseFile).FiledReadingsAgainAsync(GrowthNight));
        await new ImprovingFamily(QualityClock("2026-10-26"), store.DatabaseFile).RunAsync("improving-again");

        Assert.Equal(answered, GrowthAnswers(store, index));
        Assert.Equal(bought, FamilyRows(store, "SELECT rule, index_code, ticker, chosen_on, buy_close, bought_on, ended_on FROM improving_trade;"));
    }

    // Each member's row as the night's step lays it on a run again, read of every filing the store then holds.
    static void LaidAgain(TemporaryStore store)
    {
        foreach (var (ticker, cik, _) in GrowthMembers)
        {
            var filed = FamilyRows(store, $"SELECT concept, period_start, period_end, dollars, filed, form, accession FROM filed_fact WHERE cik = '{cik}';")
                .Select(row => row.Split('|'))
                .Select(row => new FiledFactRow(row[0], DateOnly.Parse(row[1], CultureInfo.InvariantCulture), DateOnly.Parse(row[2], CultureInfo.InvariantCulture), decimal.Parse(row[3], CultureInfo.InvariantCulture), DateOnly.Parse(row[4], CultureInfo.InvariantCulture), row[5], row[6]));

            store.Execute($"UPDATE ledger_reading SET readings = '{JsonSerializer.Serialize(GrowthRow(FiledFacts.Read([.. filed], GrowthNight)))}' WHERE ticker = '{ticker}';");
        }
    }

    // The pass moves the four insider readings and the two of sales growth and no other reading of the row, and the copy every
    // other reader of a session takes holds what the night's row holds. A second pass over the same filings moves nothing.
    [Fact]
    public async Task OnlyTheGrowthAndTheInsidersOfANightsRowsAreReadAgainAndASecondPassMovesNothing()
    {
        using var store = NewestGrowthStore("SML");
        var ledger = new SetupLedger(QualityClock("2026-10-26"), store.DatabaseFile);
        var moving = new[] { "revenue_growth", "growth_change", "insider_net_buy", "insider_buyers", "insider_officer_buy", "insider_unplanned_sale" }.Select(LedgerReadings.IndexOf).ToHashSet();

        await ledger.FiledReadingsAgainAsync(GrowthNight);

        var rows = Query(store, "SELECT readings FROM ledger_reading ORDER BY ticker;");

        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.All(
            JsonSerializer.Deserialize<double?[]>(row)!.Select((value, at) => (value, at)).Where(one => !moving.Contains(one.at)),
            one => Assert.Equal(GrowthFiller(one.at), one.value)));
        Assert.Equal(rows, Query(store, "SELECT readings FROM session_reading ORDER BY ticker;"));

        Assert.Equal((3, 0), await ledger.FiledReadingsAgainAsync(GrowthNight));
        Assert.Equal(rows, Query(store, "SELECT readings FROM ledger_reading ORDER BY ticker;"));
    }

    // The whole night over the fixture, its own refresh among its steps. One member filed since the ledger's step read its facts: the night
    // reads its growth again off what the refresh stored, and a pass after the night has none left to move.
    [Fact]
    public async Task AWholeNightReadsEveryMembersSalesGrowthOffTheFilingsItsOwnRefreshStored()
    {
        var (store, code, output, error) = await FixtureReplay.NightAsync();

        using (store)
        {
            Assert.True(code == 0, error);

            var said = Assert.Single(output.Split('\n'), line => line.StartsWith("  filings: ", StringComparison.Ordinal));

            Assert.Equal("sales growth read from a newer filing for 1 member(s)", said.Split("; ").Single(part => part.StartsWith("sales growth", StringComparison.Ordinal)));

            var after = new SetupLedger(FixedClock.At(new DateTimeOffset(2026, 9, 8, 23, 30, 0, TimeSpan.Zero), SessionZones.UnitedStates), store.DatabaseFile);

            Assert.Equal(0, (await after.FiledReadingsAgainAsync(new DateOnly(2026, 9, 8))).Growth);
        }
    }

    // One night's later steps worked over the rows as the night's step left them and over the rows read again: Quality's three
    // holdings, its answers and its cards are the same, and nothing but Fundamentals' own rows and the readings moves.
    [Fact]
    public async Task ANightWorkedOverTheOlderGrowthAndTheNewestMovesFundamentalsPicksAloneAndNoOtherRules()
    {
        using var older = NewestGrowthStore("SML");
        using var newest = NewestGrowthStore("SML");

        await new SetupLedger(QualityClock("2026-10-26"), newest.DatabaseFile).FiledReadingsAgainAsync(GrowthNight);

        foreach (var store in new[] { older, newest })
        {
            await new QualityFamily(QualityClock("2026-10-26"), store.DatabaseFile).RunAsync("quality");
            await new ImprovingFamily(QualityClock("2026-10-26"), store.DatabaseFile).RunAsync("improving");
            await new DecisionCards(QualityClock("2026-10-26"), store.DatabaseFile).BooksAsync("cards");
        }

        Assert.Equal(["G01", "G02", "G03"], Query(newest, "SELECT ticker FROM quality_holding ORDER BY ticker;"));
        Assert.Equal(["G02"], Query(older, "SELECT ticker FROM improving_trade;"));
        Assert.Equal(["G01"], Query(newest, "SELECT ticker FROM improving_trade;"));

        var moved = Query(newest, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;")
            .Where(table => !FamilyRows(older, $"SELECT * FROM {table};").SequenceEqual(FamilyRows(newest, $"SELECT * FROM {table};")))
            .ToArray();

        Assert.Equal(["decision_card", "improving_result", "improving_trade", "ledger_reading", "session_reading", "session_reading_year"], moved);
        Assert.Equal(["improving|G01"], Query(newest, "SELECT family || '|' || ticker FROM decision_card WHERE family <> 'quality';"));
        Assert.Equal(
            FamilyRows(older, "SELECT * FROM decision_card WHERE family = 'quality' ORDER BY ticker;"),
            FamilyRows(newest, "SELECT * FROM decision_card WHERE family = 'quality' ORDER BY ticker;"));
        Assert.Equal(3, Query(newest, "SELECT ticker FROM decision_card WHERE family = 'quality';").Count);
    }
}
