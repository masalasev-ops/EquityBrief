using EquityBrief.Api.Reading;
using EquityBrief.Tests.Checks;

namespace EquityBrief.Tests.Reading;

// read-surface: what the Run page and Tonight work over every night the store holds, worked once until the store is written and
// equal to the same arithmetic over the rows read again, before a write and after it.
public partial class ReadSurface
{
    [Fact]
    public async Task EveryNightsReasonRecordsAreWorkedOnceUntilTheStoreIsWrittenAndThenAgain()
    {
        using var store = await FixtureExpectations.WithListings();
        var read = Api(store);

        async Task<(IReadOnlyList<DateOnly> Sessions, object[] Answers)> Held()
        {
            var records = await read.ReasonRecordsAsync();
            var sessions = await read.SessionsBeforeTheCorrectionAsync();

            Assert.Equal(RunScreen.Records(await read.ListingsAsync(), RunScreen.Resolved(await read.ForwardReturnsAsync())), records);
            Assert.Equal(TonightScreen.WrittenBeforeTheCorrection(await read.ListingsAsync()), sessions);

            object[] answers = [records, sessions, await read.WaitingVariantsAsync(), await read.NearMissRowsAsync("1")];

            Assert.All(new object[] { await read.ReasonRecordsAsync(), await read.SessionsBeforeTheCorrectionAsync(), await read.WaitingVariantsAsync(), await read.NearMissRowsAsync("1") }.Zip(answers), pair => Assert.Same(pair.Second, pair.First));

            return (sessions, answers);
        }

        var before = await Held();

        store.Execute(
            "INSERT INTO listing (ticker, session_date, reasons, fired_count, plan_at_listing, shadow_reasons) "
            + $"SELECT ticker, '2026-09-03', '{ReasonsBeforeTheCorrection}', 1, plan_at_listing, shadow_reasons FROM listing WHERE session_date = '{NightIn(store)}';");

        var after = await Held();

        Assert.Empty(before.Sessions);
        Assert.Equal([new DateOnly(2026, 9, 3)], after.Sessions);
        Assert.All(after.Answers.Zip(before.Answers), pair => Assert.NotSame(pair.Second, pair.First));
    }
}
