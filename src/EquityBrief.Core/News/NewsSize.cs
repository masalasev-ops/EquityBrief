using System.Globalization;
using System.Text.RegularExpressions;

namespace EquityBrief.Core.News;

// What the stored stories and their labels come to: how many of each, the bytes their rows hold, the first session a story is kept
// from and the newest one counted. The night states it on its own row of the run log and the Run page draws it from there.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
public sealed partial record NewsSize(DateOnly From, DateOnly Through, int Stories, long StoryBytes, int Labels, long LabelBytes)
{
    public long Bytes => StoryBytes + LabelBytes;

    // The words the night's row states it in, which Read takes back.
    public string Row =>
        FormattableString.Invariant($"{Stories} article(s) of {StoryBytes} byte(s) and {Labels} label(s) of {LabelBytes} byte(s) kept from {From:yyyy-MM-dd} through {Through:yyyy-MM-dd}");

    // The one line the Run page says, a store holding under a twentieth of a gigabyte said to hold under a tenth.
    public string Said =>
        FormattableString.Invariant($"News kept since {From:d MMM yyyy}: {Stories:N0} {(Stories == 1 ? "story" : "stories")}, {(Bytes < 50_000_000 ? "under 0.1" : decimal.Round(Bytes / 1_000_000_000m, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture))} GB.");

    public static NewsSize? Read(string detail)
    {
        if (Stated().Match(detail) is not { Success: true } stated)
        {
            return null;
        }

        static DateOnly Day(Group group) => DateOnly.ParseExact(group.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new NewsSize(
            Day(stated.Groups["from"]),
            Day(stated.Groups["through"]),
            int.Parse(stated.Groups["stories"].Value, CultureInfo.InvariantCulture),
            long.Parse(stated.Groups["story"].Value, CultureInfo.InvariantCulture),
            int.Parse(stated.Groups["labels"].Value, CultureInfo.InvariantCulture),
            long.Parse(stated.Groups["label"].Value, CultureInfo.InvariantCulture));
    }

    [GeneratedRegex(@"(?<stories>\d+) article\(s\) of (?<story>\d+) byte\(s\) and (?<labels>\d+) label\(s\) of (?<label>\d+) byte\(s\) kept from (?<from>\d{4}-\d{2}-\d{2}) through (?<through>\d{4}-\d{2}-\d{2})")]
    private static partial Regex Stated();
}
