using System.Globalization;
using System.Text.Json;

namespace EquityBrief.Core.Loop;

// A change the monthly run's tester passed on an index: its run, its setup and its proposal, the change in words, the
// complete years it was better in of those counted, its adjusted p against the bar, and the hooks a registration states.
// A variant came from it where its registered parameters hold every one of those hooks at the value the change states.
// see: A variant that came from a change the monthly run passed is named as such, with the run's result where no per-rule test reads it
public sealed record LoopPass(
    string Index,
    string Family,
    string Run,
    string Proposal,
    string? Words,
    int Better,
    int Counted,
    double? Adjusted,
    IReadOnlyDictionary<string, double> Hooks)
{
    // The day the run was tested on, read off its run id's stamp; none where the id carries none.
    public DateOnly? Tested =>
        Run.LastIndexOf('-') is var at and > 0 && Run[(at + 1)..] is { Length: >= 8 } stamp
            && DateOnly.TryParseExact(stamp[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;

    // The hooks of a stored change, its numbers alone; none where the change states no hook.
    public static IReadOnlyDictionary<string, double> HooksOf(string? change)
    {
        if (string.IsNullOrWhiteSpace(change))
        {
            return new Dictionary<string, double>();
        }

        using var document = JsonDocument.Parse(change);

        return document.RootElement.TryGetProperty("hooks", out var hooks) && hooks.ValueKind == JsonValueKind.Object
            ? hooks.EnumerateObject().Where(one => one.Value.ValueKind == JsonValueKind.Number).ToDictionary(one => one.Name, one => one.Value.GetDouble(), StringComparer.Ordinal)
            : new Dictionary<string, double>();
    }

    // The pass a variant's registered parameters came from on its setup: the first whose every hook they hold at its value,
    // none where none does or the pass states no hook.
    public static LoopPass? Of(string family, string parameters, IReadOnlyList<LoopPass> passes)
    {
        if (passes.Count == 0)
        {
            return null;
        }

        using var document = JsonDocument.Parse(parameters);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // The pass stating the most hooks first, so a change holding another's hooks and more is matched as itself.
        return passes.OrderByDescending(pass => pass.Hooks.Count).FirstOrDefault(pass => pass.Family == family && pass.Hooks.Count > 0 && pass.Hooks.All(hook =>
            root.TryGetProperty(hook.Key, out var held) && held.ValueKind == JsonValueKind.Number && held.GetDouble().Equals(hook.Value)));
    }

    // The run's result in a sentence: the run it passed, the years better and the odds luck alone would do as well.
    public string Said()
    {
        var on = Tested is { } day ? " of " + day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : string.Empty;
        var odds = Adjusted is { } p && p > 0 ? string.Create(CultureInfo.InvariantCulture, $", with odds of about 1 in {Math.Round(1 / p):#,0} that luck alone would do as well") : string.Empty;

        return string.Create(CultureInfo.InvariantCulture, $"Passed the monthly run{on}: better than the rule it was tested against in {Better} of {Counted} complete years{odds}.");
    }
}
