using System.Net;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// A result of a test over past years, by the runs that worked it, or the day it states where it names no run, and the strategies
// of an index it is of. The element drawing it carries both names, and the sweep reads them back: a page that draws an old one
// fails it.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public sealed record PastResult(string Index, IReadOnlyList<string> Strategies, IReadOnlyList<string> Runs)
{
    public const string RanName = "data-past-run";

    public const string OfName = "data-past-of";

    // What stands for a run nothing stored names, which no day can be read off.
    public const string Undated = "undated";

    public static PastResult Of(string index, string strategy, params string?[] runs) => Of(index, [strategy], runs);

    public static PastResult Of(string index, IReadOnlyList<string> strategies, params string?[] runs) =>
        new(index, strategies, [.. runs.Select(run => run ?? Undated).Distinct(StringComparer.Ordinal)]);

    public string Attributes =>
        $" {RanName}=\"{WebUtility.HtmlEncode(string.Join(' ', Runs))}\" {OfName}=\"{WebUtility.HtmlEncode(string.Join('|', [Index, .. Strategies]))}\"";

    public bool IsOld => Runs.Any(run => Strategies.Any(strategy => OldResults.Old(run, Index, strategy)));

    // What an element drawing results says of them, read back off its two names; none where it carries none.
    public static PastResult? Read(string ran, string of) =>
        WebUtility.HtmlDecode(of).Split('|', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } names
            ? new PastResult(names[0], names[1..], WebUtility.HtmlDecode(ran).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            : null;
}
