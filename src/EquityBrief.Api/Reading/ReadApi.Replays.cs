using EquityBrief.Core.Paper;

namespace EquityBrief.Api.Reading;

// A finished trade as its replay draws it, read by the one read of the accounts that the local run's writer reads it by.
// see: A finished trade is replayed day by day from the stored prices and the stops its nights stored
public sealed partial class ReadApi
{
    public Task<TradeReplay?> ReplayAsync(OrderStatus state) => Paper.ReplayAsync(state);

    public Task<StoredTradeStory?> StoryAsync(OrderStatus state) => Paper.StoryAsync(state);

    // What the fund holding a trade's index made over the days the trade was held; none where its closes do not reach them.
    public async Task<double?> IndexOverAsync(TradeReplay replay) =>
        TradeStoryFacts.Over(await Paper.IndexFundAsync(replay.State), replay.Days, replay.State.BoughtOn!.Value, replay.State.On!.Value);
}
