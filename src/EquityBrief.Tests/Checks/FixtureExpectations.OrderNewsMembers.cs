using EquityBrief.Core.Families;
using EquityBrief.Core.OrderNews;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Worker.OrderNews;

using Xunit;

namespace EquityBrief.Tests.Checks;

// Whether each stock of the three indexes is being bought out, told from its own reports to the SEC, over the orders' constructed
// store with four stocks no order names beside it: Memford, which agreed to be bought in October; Memgate, held under no number at the
// SEC; Memhurst, whose report of a deal cannot be fetched at first; and Memlow, which left its index in November.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
public partial class FixtureExpectations
{
    static readonly (string Ticker, string Company, string? Cik, string? Left)[] OtherMembers =
    [
        ("MEMA", "Memford Inc", "0000990001", null),
        ("MEMB", "Memgate Inc", null, null),
        ("MEMC", "Memhurst Inc", "0000990003", null),
        ("MEML", "Memlow Inc", "0000990004", "2026-11-30"),
    ];

    static async Task<TemporaryStore> MembersStore()
    {
        var store = await TradedOrderStore();

        foreach (var (ticker, company, cik, left) in OtherMembers)
        {
            (string, object)[] stay = [("index_code", "MID"), ("ticker", ticker), ("joined", "2020-01-02"), ("observed_at", "2026-12-01T22:00:00Z"), ("sector", GicsSectors.Financials), ("industry", "Constructed"), ("name", company)];

            store.Execute(RowOf("membership", left is null ? stay : [.. stay, ("left", left)]));
            store.Execute(RowOf("listed_name", ("ticker", ticker), ("name", company), ("read_on", "2026-12-01"), ("run_id", "constructed")));

            if (cik is not null)
            {
                store.Execute(RowOf("pulled_company", ("ticker", ticker), ("cik", cik), ("pull", "constructed")));
            }
        }

        return store;
    }

    static FiledStub ReportFor(string ticker, string accepted, string items, string words)
    {
        var (_, _, cik, _) = OtherMembers.Single(member => member.Ticker == ticker);

        return new(
            $"{cik}-{accepted[2..4]}-{accepted[5..7]}{accepted[8..10]}00", "8-K", accepted, items,
            ("8-K", "CURRENT REPORT", ticker.ToLowerInvariant() + accepted[..10].Replace("-", string.Empty, StringComparison.Ordinal) + ".htm", "<p>" + words + "</p>"));
    }

    static Dictionary<string, FiledStub[]> MembersFilings(bool ended = false)
    {
        var filings = DealFilings();

        FiledStub agreed = ReportFor("MEMA", "2026-10-06T20:30:00.000Z", "1.01", AgreesToBeBought("Memford Inc"));

        filings["0000990001"] = ended ? [ReportFor("MEMA", "2027-01-05T22:30:00.000Z", "1.02", EndsItsDeal("Memford Inc")), agreed] : [agreed];
        filings["0000990003"] = [ReportFor("MEMC", "2026-11-05T21:30:00.000Z", "1.01", AgreesToBeBought("Memhurst Inc"))];
        filings["0000990004"] = [ReportFor("MEML", "2026-10-06T20:30:00.000Z", "1.01", AgreesToBeBought("Memlow Inc"))];

        return filings;
    }

    static string[] AskedOf(FiledArchive archive) => [.. archive.Asked.Where(asked => asked.StartsWith("submissions ", StringComparison.Ordinal))];

    static IReadOnlyList<string> MembersRows(TemporaryStore store) =>
        Query(store, $"SELECT outcome, json_extract(detail, '$.said') FROM run_log WHERE stage = '{OrderNewsReader.MembersStage}' ORDER BY started_at;");

    // The first read is the operator's to start and goes through every member; until it has, no morning reads any but the orders' own,
    // and one cut short does not count. After it each morning reads the members its orders' read did not, and asks for none twice.
    [Fact]
    public async Task EveryMembersBuyoutIsToldFromItsOwnReportsAndAMorningReadsTheMembersOnlyAfterAFirstReadOfAll()
    {
        using var store = await MembersStore();

        OrderNewsReader ReaderAt(CallClock clock, FiledArchive archive) => NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel(), archive);

        async Task<(int Code, string Said, string Refused)> Says(DateTimeOffset at, FiledArchive archive, params string[] args)
        {
            var (clock, output, error) = (new CallClock(at), new StringWriter(), new StringWriter());
            var code = await OrderNewsVerb.RunAsync(["order-news", .. args], ReaderAt(clock, archive), clock, output, error);

            return (code, output.ToString(), error.ToString());
        }

        FiledArchive Whole(bool ended = false, string? missing = null) => new(MembersFilings(ended)) { Names = DealNames(), Missing = missing };

        const string Unfetched = "memc20261105.htm";

        // What it would read, with nothing asked: every stock in an index on the day, less the two under no number at the SEC.
        var untouched = Whole();
        var listed = await Says(InNewYork(OrderReadDay, 8, 0), untouched, "--members");

        Assert.Equal((0, string.Empty), (listed.Code, listed.Refused));
        Assert.Equal(
            "member-deals: 24 of the 26 stocks in the three indexes have a number at the SEC to read their company reports by, all but HEVB, MEMB; none has been read through yet, so no morning reads them until this is run with '--word'; nothing is asked",
            listed.Said.Trim());
        Assert.Empty(untouched.Asked);

        // A morning before the first read reads the orders' stocks alone.
        var orders = Whole(missing: Unfetched);
        var morning = await Says(InNewYork(OrderReadDay, 8, 30), orders, "--word");

        Assert.Equal((0, string.Empty), (morning.Code, morning.Refused));
        Assert.Equal(22, AskedOf(orders).Length);
        Assert.Empty(MembersRows(store));
        Assert.Equal(["DIPA", "DRIA", "HEVA", "IMPB", "PARA", "QUAB"], Query(store, "SELECT ticker FROM stock_deal ORDER BY ticker;"));

        // One given three minutes, of an SEC that takes a minute an answer, reads three and stops; one the SEC answers nothing for says
        // so; and neither counts as a read of them all.
        var slow = new CallClock(InNewYork(OrderReadDay, 16, 30));
        var cut = await ReaderAt(slow, new FiledArchive(MembersFilings()) { Names = DealNames(), Fails = () => { slow.Advance(TimeSpan.FromMinutes(1)); return null; } })
            .MembersAsync(slow.UtcNow.AddMinutes(3), TextWriter.Null);

        Assert.Equal((24, 3, OrderNewsReader.MembersLate, 0), (cut.Members, cut.Read, cut.Stop, cut.Changed));

        var silent = await ReaderAt(new CallClock(InNewYork(OrderReadDay, 16, 40)), new FiledArchive(MembersFilings()) { Fails = () => new HttpRequestException("no answer") }).MembersAsync(null, TextWriter.Null);

        Assert.Equal((0, 24, OrderNewsReader.NoReportAtAll, 0), (silent.Read, silent.NotRead.Count, silent.Stop, silent.Changed));
        Assert.Contains("none has been read through yet", (await Says(InNewYork(OrderReadDay, 16, 50), Whole(), "--members")).Said, StringComparison.Ordinal);
        Assert.Equal(6, Query(store, "SELECT ticker FROM stock_deal;").Count);

        // The first read of all, at five in the evening: Memford stands from the next morning, the six told already are written no second
        // time, Memhurst is counted as not read and stands as nothing, and Memlow, in no index, is not asked for.
        var evening = Whole(missing: Unfetched);
        var first = await Says(InNewYork(OrderReadDay, 17, 0), evening, "--members", "--word");

        Assert.Equal((0, string.Empty), (first.Code, first.Refused));
        Assert.Contains("  MEMA   is being bought out: 8-K", first.Said, StringComparison.Ordinal);
        Assert.Equal(24, AskedOf(evening).Length);
        Assert.DoesNotContain(evening.Asked, asked => asked.Contains("0000990004", StringComparison.Ordinal));
        Assert.Equal(
            [
                "stopped|3 of 24 companies' reports read, 0 being bought out and 0 changed since the last read; 2 with no number at the SEC; 0 new reports kept; stopped: not reached by 9:50 am",
                "stopped|0 of 24 companies' reports read, 0 being bought out and 0 changed since the last read; 24 could not be read; 2 with no number at the SEC; 0 new reports kept; stopped: the SEC answered for none of them",
                "ok|23 of 24 companies' reports read, 7 being bought out and 1 changed since the last read; 1 could not be read; 2 with no number at the SEC; 1 new report kept",
            ],
            MembersRows(store));
        Assert.Equal(["2027-01-06|1"], Query(store, "SELECT from_day, stands FROM stock_deal WHERE ticker = 'MEMA';"));

        // The next morning reads the orders' stocks and then every other member, each asked for once. Memford's deal ended the evening
        // before, after that first read, so from this morning it stands no longer; and Memhurst's report is fetched and its deal stands.
        AllBoughtOnTheFifth(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        var next = Whole(ended: true);
        var second = await Says(InNewYork(OrderSecondDay, 8, 30), next, "--word");
        var asked = AskedOf(next);

        Assert.Equal((0, string.Empty), (second.Code, second.Refused));
        Assert.Equal((24, 24), (asked.Length, asked.Distinct(StringComparer.Ordinal).Count()));
        Assert.Contains("  MEMA   is no longer being bought out", second.Said, StringComparison.Ordinal);
        Assert.Contains("  MEMC   is being bought out", second.Said, StringComparison.Ordinal);
        Assert.Equal(4, MembersRows(store).Count);
        Assert.Matches("^ok\\|(\\d+) of \\1 companies' reports read, \\d being bought out and 2 changed since the last read; 2 with no number at the SEC; 2 new reports kept$", MembersRows(store)[^1]);

        var deals = await new PaperReads(store.DatabaseFile).StockDealsAsync();

        Assert.Equal((false, true), (StockDeals.StandsOn(StockDeals.Of(deals, "MEMA"), OrderSecondDay), StockDeals.StandsOn(StockDeals.Of(deals, "MEMC"), OrderSecondDay)));
        Assert.False(StockDeals.StandsOn(StockDeals.Of(deals, "MEMC"), OrderReadDay));

        // One begun at 9:50 am reads no member, and the list now says each morning does.
        await Says(InNewYork(OrderSecondDay, 9, 50), Whole(ended: true), "--word");

        Assert.Equal(4, MembersRows(store).Count);
        Assert.Contains("; each trading morning reads what is new after its orders' own read; nothing is asked", (await Says(InNewYork(OrderSecondDay, 10, 30), Whole(), "--members")).Said, StringComparison.Ordinal);

        // Memhurst reports its deal ended and, the day after, a second agreement that cannot be fetched. What it did read is no word that
        // no deal stands, so the deal stands as it was kept; the evening the second report is read, a loan, the deal has ended.
        async Task<bool> MemhurstStandsAfter(int minute, string? missing)
        {
            var filings = MembersFilings(ended: true);

            filings["0000990003"] =
            [
                ReportFor("MEMC", "2027-01-06T21:20:00.000Z", "1.01", "On January 6, 2027, Memhurst Inc entered into a loan agreement with its bank."),
                ReportFor("MEMC", "2027-01-05T21:30:00.000Z", "1.02", EndsItsDeal("Memhurst Inc")),
                .. filings["0000990003"],
            ];

            var read = await ReaderAt(new CallClock(InNewYork(OrderSecondDay, 17, minute)), new FiledArchive(filings) { Names = DealNames(), Missing = missing }).MembersAsync(null, TextWriter.Null);

            Assert.Equal(missing is null ? [] : ["MEMC"], read.NotRead);
            Assert.Equal(missing is null ? 1 : 0, read.Changed);

            return StockDeals.StandsOn(StockDeals.Of(await new PaperReads(store.DatabaseFile).StockDealsAsync(), "MEMC"), OrderThirdDay);
        }

        Assert.True(await MemhurstStandsAfter(0, "memc20270106.htm"));
        Assert.False(await MemhurstStandsAfter(20, null));

        // One whose read breaks off is named with why, and every other is read.
        var (asks, told) = (0, new StringWriter());
        var broken = await ReaderAt(new CallClock(InNewYork(OrderSecondDay, 17, 40)), new FiledArchive(MembersFilings(ended: true)) { Names = DealNames(), Fails = () => ++asks == 1 ? new InvalidOperationException("its page broke") : null }).MembersAsync(null, told);

        Assert.Equal((broken.Members - 1, null), (broken.Read, broken.Stop));
        Assert.Contains($"  {Assert.Single(broken.NotRead),-6} could not be read: its page broke", told.ToString(), StringComparison.Ordinal);
    }
}
