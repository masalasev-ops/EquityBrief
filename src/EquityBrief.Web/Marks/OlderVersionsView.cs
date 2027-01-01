using EquityBrief.Core.Candidates;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// One line of what an older version ran by: what it says and the words.
public sealed record OlderSetting(string Label, string Words);

// The older versions page: every strategy it can be asked for, whether each is stopped, the one picked with its versions on the index
// read, the newest first, and the version picked with its account and settings. As the page opens nothing is picked and it holds no
// version at all.
// see: An older version stands on one page of closed experiments that opens empty, and on no other page and in no total
public sealed record OlderVersionsView(IReadOnlyList<(string Strategy, bool Stopped)> Strategies, string? Strategy, IReadOnlyList<OlderVersion> Versions, DateOnly? Night)
{
    // The strategy's tests that ran on the index and are stopped, and those stopped before they ever ran.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    public IReadOnlyList<OlderVersion> Tests { get; init; } = [];

    public IReadOnlyList<OlderWaited> Waited { get; init; } = [];

    // The one picked of the tests that never ran.
    public OlderWaited? NeverRan { get; init; }

    public OlderAccount? Account { get; init; }

    public IReadOnlyList<OlderSetting> Settings { get; init; } = [];

    public IReadOnlyDictionary<string, string?> Companies { get; init; } = new Dictionary<string, string?>(StringComparer.Ordinal);

    // Whether the version that took the picked one's place is the one its strategy runs now.
    public bool NextRunsNow => Account?.Version.Next is { Until: null } && Strategies.Any(one => one.Strategy == Strategy && !one.Stopped);
}
