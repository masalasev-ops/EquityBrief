using System.Globalization;
using System.Text.RegularExpressions;
using EquityBrief.Api.Passes;
using EquityBrief.Core.Research;

namespace EquityBrief.Api.Reading;

// What a settled request came to, in the words the queue draws it in. A request whose pass found nothing due, or could
// not tell whether anything was, is not rewritten, with the reason the pass's own row gives; refused is kept for a pass
// that was stopped. The stored state and reason stay as the drain wrote them, and the page puts them in these words.
// see: A request whose pass found nothing due reads as not rewritten with its reason, and refused is kept for a pass that was stopped
public static partial class RequestWords
{
    public const string NotRewritten = "not rewritten";

    // The research pass's own reasons for writing nothing, as its rows state them.
    public const string RanToday = "a research pass for this name already ran today, and opening it again writes nothing until a later day or a rewrite";

    public const string RegeneratedToday = "a report for this name was already written today, and a report is regenerated once a day";

    public const string NotOwnSection = "the section asked for alone is not one of the name's own sections, so nothing was written";

    // What a request came to and why, as the queue draws it.
    public static (string State, string? Reason) Came(RequestRow row) =>
        IsNotRewritten(row) ? (NotRewritten, Why(row.PassReason)) : (row.State, row.Reason);

    // Whether a settled request's pass found nothing due or could not tell, and so wrote nothing without being stopped.
    public static bool IsNotRewritten(RequestRow row) =>
        row.State == ResearchRequests.Refused && row.PassOutcome is ReadApi.PassNotWarranted or ReadApi.PassCouldNotTell;

    // A pass's reason for writing nothing in the queue's words: a report that still stood as its stored figures judged it
    // is named by its date, the same day's pass by what ran, and a line the look wrote as it stands.
    public static string Why(string? reason) => reason switch
    {
        null or "" => "nothing was due",
        RanToday => "a pass for it already ran today",
        RegeneratedToday => "a report for it was already written today, and one is regenerated once a day",
        NotOwnSection => "the section asked for is not one of its own",
        _ when Stood().Match(reason) is { Success: true } stood =>
            $"nothing new since its report of {DateOnly.ParseExact(stood.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("d MMM", CultureInfo.InvariantCulture)} (no filing, earnings or news jump)",
        _ => reason,
    };

    [GeneratedRegex(@"^the research stands as written, the oldest section as of (\d{4}-\d{2}-\d{2})$")]
    private static partial Regex Stood();
}
