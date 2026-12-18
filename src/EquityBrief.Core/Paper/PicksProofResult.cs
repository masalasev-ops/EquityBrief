using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquityBrief.Core.Paper;

// One stock the picks proof found drawn otherwise on some page than the night's records hold it, in plain words naming what
// each page shows; a line naming no stock where a count disagrees.
public sealed record PicksProofLine(string Index, string Ticker, string Words);

// A night's picks proof as the read surface worked it and the worker keeps it: the night it read, when it was worked, whether
// it passed, found mismatches or did not run, the count of its mismatches and each stock's line. What its row of the Run page's
// list says while the newest night's has not passed, and the phone message, are worded here alone.
// see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
// see: A status light in the bar stands for the machine's warnings, and no reading page draws one
public sealed record PicksProofResult(DateOnly Night, DateTimeOffset WorkedAt, string Outcome, int Mismatches, IReadOnlyList<PicksProofLine> Lines)
{
    public const string Passed = "passed";

    public const string Failed = "failed";

    public const string NotRun = "not run";

    public static IReadOnlyList<string> Outcomes { get; } = [Passed, Failed, NotRun];

    // The file under the data root the read surface keeps the worked proof in, which the worker's step stores.
    public const string KeptFile = "picks-proof.json";

    // The nights the Run page lists, newest first.
    public const int RunNights = 20;

    // The stocks the phone message names before it points to the Run page.
    public const int PhoneLines = 3;

    public const string Opening = "Some pages may not match last night's run.";

    public const string Trust = "Until this is fixed, trust Paper trading's trade list.";

    public const string Closing = Trust + " See the Run page for the full list.";

    public const string PhoneTitle = "Pages and the night's records";

    // The stocks named, each counted once over the three indices.
    public int Stocks => Lines.Where(line => line.Ticker.Length > 0).Select(line => line.Ticker).Distinct(StringComparer.Ordinal).Count();

    public bool Warns => Outcome != Passed;

    // The sentence after the opening: how many stocks did not show the same on every page, or that the check did not run.
    public string Lead => Outcome == NotRun
        ? "Last night's check of the pages against the night's records did not run, so nothing says whether they match."
        : Stocks == 0
            ? "After last night's run, the pages did not count the same:"
            : string.Create(CultureInfo.InvariantCulture, $"After last night's run, {Stocks} {(Stocks == 1 ? "stock" : "stocks")} did not show the same on every page:");

    // The lines the phone message names: the stocks first, each once, then a count that disagrees.
    public IReadOnlyList<string> Shown =>
        [.. Lines.OrderBy(line => line.Ticker.Length == 0).Select(line => OrderChanges.AsDrawn(line.Words)).Distinct(StringComparer.Ordinal).Take(PhoneLines)];

    // The phone message, as plain lines.
    public string Message() =>
        string.Join("\n", new[] { Opening, Lead }.Concat(Shown.Select(line => "- " + line)).Append(Closing));

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string Json() => JsonSerializer.Serialize(this, Options);

    public static PicksProofResult? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<PicksProofResult>(json, Options) is { } read && Outcomes.Contains(read.Outcome) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The lines as the store keeps them, and read back.
    public static string LinesJson(IReadOnlyList<PicksProofLine> lines) => JsonSerializer.Serialize(lines, Options);

    public static IReadOnlyList<PicksProofLine> LinesOf(string json) => JsonSerializer.Deserialize<PicksProofLine[]>(json, Options) ?? [];
}
