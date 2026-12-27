using EquityBrief.Core.Families;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.History;
using EquityBrief.Worker.Sweep;
using Xunit;

namespace EquityBrief.Tests.Checks;

// fixture-expectations: what a company was worth on a past day, over constructed stores and worked by hand: the quarters and the
// splits stored since the pull; a split its closes never stepped by left out, and a count its provider never restated for one brought
// to it; a company the provider files no count for sized off its own filings; and of two counts that disagree the one the shares its
// index's fund held bear out.
// see: A past company's size reads every split and every count filed since the pull, and its own filing's count where the provider's is missing or its fund bears out the other
public partial class FixtureExpectations
{
    static readonly DateOnly SizesThrough = new(2026, 12, 24);

    static FiledCount SizeCount(string end, string filed, decimal shares, string basis = "2026-10-02") => new(KeptDay(end), KeptDay(filed), shares, KeptDay(basis));

    static HeavyweightHistory SizesPulled(params (string Ticker, FiledCount[] Counts, FiledSplit[] Splits)[] companies) =>
        new(
            companies.ToDictionary(one => one.Ticker, _ => ((string?)null, (string?)null), StringComparer.Ordinal),
            companies.ToDictionary(one => one.Ticker, one => (IReadOnlyList<FiledCount>)one.Counts, StringComparer.Ordinal),
            companies.ToDictionary(one => one.Ticker, one => (IReadOnlyList<FiledSplit>)one.Splits, StringComparer.Ordinal),
            [],
            []);

    static void SizeSpans(TemporaryStore store, params string[] tickers) =>
        store.Execute("INSERT INTO long_span (index_code, ticker, joined, \"left\", read_from, run_id) VALUES " + string.Join(", ", tickers.Select(ticker => $"('GSPC', '{ticker}', '2008-01-02', NULL, 'fund', 'r')")) + ";");

    // A company's shares as its own filings state them on their cover page, each on the day it stated them for and the day it was filed.
    static void SizeCovers(TemporaryStore store, string table, string cik, params (string Day, string Filed, decimal Shares)[] counts) =>
        store.Execute($"INSERT INTO {table} (cik, concept, period_start, period_end, dollars, filed, form, accession, run_id) VALUES " + string.Join(", ", counts.Select(one => FormattableString.Invariant($"('{cik}', 'EntityCommonStockSharesOutstanding', '{one.Day}', '{one.Day}', '{one.Shares}', '{one.Filed}', '10-Q', '{cik}-{one.Day}', 'r')"))) + ";");

    static void SizeFilings(TemporaryStore store, params (string Ticker, string Cik, string Filed)[] filings) =>
        store.Execute("INSERT INTO long_filing (ticker, cik, accession, form, items, reported, filed, run_id) VALUES " + string.Join(", ", filings.Select(one => $"('{one.Ticker}', '{one.Cik}', '{one.Ticker}-{one.Filed}', '10-Q', NULL, NULL, '{one.Filed}', 'r')")) + ";");

    static async Task<HeavyweightHistory> SizesOf(TemporaryStore store, HeavyweightHistory pulled) => await new LongHistoryReader(store.DatabaseFile).SizesAsync(pulled, "GSPC", SizesThrough);

    static decimal[] SharesOf(HeavyweightHistory sizes, string ticker) => [.. sizes.Counts[ticker].OrderBy(one => one.Filed).Select(one => Math.Round(one.Shares, 6))];

    // FRESH had 100 shares when the pull asked, on 2 October 2026. A night asked for the quarter after it, 110, and a later night again,
    // 224 after its two for one of 16 November, which is 112 of the shares that traded before it. Its June quarter is the pull's, whatever
    // a night was told of it since. A split table also gives it three for one on 1 June 2012, a day its prices never stepped.
    //
    // LATE split two for one in August 2019 and the provider restates only the quarter after it, 50 and then 101: the 50 is 100 of the
    // shares it states the other in. DONE had the same split and both its quarters restated, which stand.
    [Fact]
    public async Task APastCompanysSizeReadsEveryQuarterAndEverySplitStoredSinceThePull()
    {
        using var store = new TemporaryStore().Migrated();
        var split = new FiledSplit(KeptDay("2019-08-30"), 2m, 1m);

        SizeSpans(store, "FRESH", "LATE", "DONE");
        store.Execute("INSERT INTO company (ticker, fetched_at, cik, sector) VALUES ('FRESH', '2026-11-05T23:00:00Z', '0000000123', 'Health Care');");
        store.Execute(@"INSERT INTO reported_quarter (ticker, fetched_at, session_date, period_end, filing_date, shares, basis_session) VALUES
            ('FRESH', '2026-10-20T23:00:00Z', '2026-10-20', '2026-06-30', '2026-08-05', '140', '2026-10-20'),
            ('FRESH', '2026-11-05T23:00:00Z', '2026-11-05', '2026-09-30', '2026-11-04', '110', '2026-11-05'),
            ('FRESH', '2026-12-01T23:00:00Z', '2026-12-01', '2026-09-30', '2026-11-04', '224', '2026-12-01');");
        store.Execute("INSERT INTO split_event (ticker, ex_date, new_shares, old_shares, run_id) VALUES ('FRESH', '2026-11-16', '2', '1', 'r');");
        store.Execute("INSERT INTO long_split (ticker, ex_date, new_shares, old_shares, run_id) VALUES ('FRESH', '2012-06-01', '3', '1', 'r');");
        store.Execute(@"INSERT INTO long_bar (ticker, session_date, open, high, low, close, raw_close, volume, run_id) VALUES
            ('FRESH', '2012-05-31', '30', '30', '30', '30', '60', 1000, 'r'),
            ('FRESH', '2012-06-01', '30.5', '30.5', '30.5', '30.5', '61', 1000, 'r'),
            ('FRESH', '2026-11-13', '100', '100', '100', '100', '200', 1000, 'r'),
            ('FRESH', '2026-11-16', '101', '101', '101', '101', '101', 1000, 'r');");

        var sizes = await SizesOf(store, SizesPulled(
            ("FRESH", [SizeCount("2026-06-30", "2026-08-05", 100m)], []),
            ("LATE", [SizeCount("2019-03-31", "2019-05-01", 50m), SizeCount("2019-09-30", "2019-11-01", 101m)], [split]),
            ("DONE", [SizeCount("2019-03-31", "2019-05-01", 100m), SizeCount("2019-09-30", "2019-11-01", 101m)], [split])));

        decimal? Worth(string ticker, string day, decimal close, decimal traded) => CompanyValue.On(new SessionClose(KeptDay(day), close, traded), sizes.Counts[ticker], sizes.Splits[ticker]);

        Assert.Equal(("0000000123", "Health Care"), sizes.Companies["FRESH"]);
        Assert.Equal([100m, 224m], SharesOf(sizes, "FRESH"));
        Assert.Equal([new FiledSplit(KeptDay("2026-11-16"), 2m, 1m)], sizes.Splits["FRESH"]);

        // 100 shares at $190, 112 at $200 the week before the split, and 224 at $101 after it.
        Assert.Equal(19_000m, Worth("FRESH", "2026-10-15", 95m, 190m));
        Assert.Equal(22_400m, Worth("FRESH", "2026-11-10", 100m, 200m));
        Assert.Equal(22_624m, Worth("FRESH", "2026-12-10", 101m, 101m));

        Assert.Equal([100m, 101m], SharesOf(sizes, "LATE"));
        Assert.Equal([100m, 101m], SharesOf(sizes, "DONE"));

        // LATE's 50 shares at $80 on a day before the split.
        Assert.Equal(4_000m, Worth("LATE", "2019-06-03", 40m, 80m));
    }

    // GONE_old was taken over and its filings stand under its own code: 30, 31 and 32 shares, and 31,000 on one page, a slip of scale.
    // TOOK is a code another company took in 2012: the first one's 40 to its last filing and the second's 90 after it, and nothing the
    // second filed before. FOUR split four for one, so its 10 before and its 40 after are one company. LPI trades as VTLE since, whose
    // filings are its own. CLASS's cover counts one of its two classes, half the provider's, so the quarter the provider lacks is read at
    // twice its cover, and one the provider filed within a quarter of is not read at all.
    [Fact]
    public async Task ACompanyTheProviderFilesNoCountForIsSizedOffItsOwnFilings()
    {
        using var store = new TemporaryStore().Migrated();

        SizeSpans(store, "GONE_old", "TOOK", "FOUR", "LPI", "CLASS");
        SizeFilings(store, ("GONE", "555", "2010-08-05"), ("TOOK", "777", "2008-05-01"), ("TOOK", "777", "2012-05-01"), ("FOUR", "666", "2014-05-05"), ("VTLE", "444", "2013-05-05"), ("CLASS", "999", "2012-05-05"));
        store.Execute("INSERT INTO company (ticker, fetched_at, cik, sector) VALUES ('TOOK', '2026-12-01T23:00:00Z', '888', 'Energy');");
        store.Execute("INSERT INTO long_split (ticker, ex_date, new_shares, old_shares, run_id) VALUES ('FOUR', '2014-06-09', '4', '1', 'r');");
        SizeCovers(store, "long_fact", "555", ("2010-07-30", "2010-08-05", 30m), ("2010-10-29", "2010-11-04", 31m), ("2011-01-31", "2011-02-20", 31_000m), ("2011-04-29", "2011-05-05", 32m));
        SizeCovers(store, "long_fact", "777", ("2012-04-27", "2012-05-01", 40m), ("2012-07-27", "2012-08-01", 41m));
        SizeCovers(store, "long_fact", "888", ("2011-04-29", "2011-05-01", 80m), ("2015-04-29", "2015-05-01", 90m));
        SizeCovers(store, "long_fact", "666", ("2014-04-30", "2014-05-05", 10m), ("2014-07-31", "2014-08-05", 40m), ("2014-10-31", "2014-11-05", 40m));
        SizeCovers(store, "long_fact", "444", ("2013-04-30", "2013-05-05", 12m));
        SizeCovers(store, "long_fact", "999", ("2012-04-30", "2012-05-05", 100m), ("2012-07-31", "2012-08-05", 101m), ("2012-10-31", "2012-11-05", 102m));
        SizeCovers(store, "filed_fact", "999", ("2013-01-31", "2013-02-20", 103m));

        var sizes = await SizesOf(store, SizesPulled(("CLASS", [SizeCount("2012-03-31", "2012-05-05", 200m), SizeCount("2012-06-30", "2012-08-05", 202m)], [])));

        Assert.Equal([30m, 31m, 32m], SharesOf(sizes, "GONE_old"));
        Assert.Equal([40m, 90m], SharesOf(sizes, "TOOK"));
        Assert.Equal([10m, 40m, 40m], SharesOf(sizes, "FOUR"));
        Assert.Equal([12m], SharesOf(sizes, "LPI"));
        Assert.Equal([200m, 202m, 206m], SharesOf(sizes, "CLASS"));
    }

    // Twenty ordinary companies of 100 shares, of which the index's fund holds five. OVER is one of them that the provider gives 700: the
    // fund's five fit its cover's 100, so the 100 is read, and the provider's 693 of the years before its first cover count stands at a
    // seventh, 99. PART's cover counts a class of 10 of its 100 shares, and the fund's five fit the 100. With nineteen companies that
    // agree the fund is no measure, and the provider's 700 stands.
    [Theory]
    [InlineData(20, new[] { "99", "100" })]
    [InlineData(19, new[] { "693", "700" })]
    public async Task OfTwoCountsThatDisagreeTheOneItsFundsHoldingBearsOutIsRead(int agreeing, string[] over)
    {
        using var store = new TemporaryStore().Migrated();
        string[] ordinary = [.. Enumerable.Range(0, agreeing).Select(at => FormattableString.Invariant($"OK{at:00}"))];
        string[] companies = [.. ordinary, "OVER", "PART"];

        SizeSpans(store, companies);
        SizeFilings(store, [.. companies.Select((ticker, at) => (ticker, FormattableString.Invariant($"{1000 + at}"), "2012-02-15"))]);

        for (var at = 0; at < companies.Length; at++)
        {
            SizeCovers(store, "long_fact", FormattableString.Invariant($"{1000 + at}"), ("2012-01-31", "2012-02-15", companies[at] == "PART" ? 10m : 100m));
        }

        store.Execute("INSERT INTO long_holding (index_code, period, holding, name, shares, ticker, run_id) VALUES " + string.Join(", ", companies.Where(ticker => ticker != "OVER").Select((ticker, at) => FormattableString.Invariant($"('GSPC', '2012-03-31', {at}, '{ticker}', '5', '{ticker}', 'r')"))) + ";");
        store.Execute("INSERT INTO pulled_holding (index_code, period, holding, name, ticker, shares, pull) VALUES ('GSPC', '2012-03-31', 'over', 'OVER', 'OVER', '5', 'p');");

        var sizes = await SizesOf(store, SizesPulled(
        [
            .. ordinary.Append("PART").Select(ticker => (ticker, new[] { SizeCount("2011-12-31", "2012-02-15", 100m) }, Array.Empty<FiledSplit>())),
            ("OVER", [SizeCount("2009-12-31", "2010-02-15", 693m), SizeCount("2011-12-31", "2012-02-15", 700m)], []),
        ]));

        Assert.Equal(over.Select(SumsMoney), SharesOf(sizes, "OVER"));
        Assert.Equal([100m], SharesOf(sizes, "PART"));
        Assert.All(ordinary, ticker => Assert.Equal([100m], SharesOf(sizes, ticker)));
    }
}
