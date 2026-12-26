using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Core.Providers;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.OrderNews;

// One filing of any form a filer's submissions list: its accession, its form, the day filed, the instant the SEC accepted it and
// the items it carries.
public sealed record ListedFiling(string Cik, string Accession, string Form, DateOnly Filed, DateTimeOffset Accepted, IReadOnlyList<string> Items);

// The names the SEC holds a filer under: the one it goes by now, and each it left with the days it held.
public sealed record FilerNames(string Now, IReadOnlyList<(string Name, DateOnly From, DateOnly To)> Left)
{
    // What a report of a day calls its filer: the name it has since left where it went by another then, and otherwise the one it goes
    // by now and the one the store holds of it. The names of today are left out of a report older than they are, since a company that
    // took the name of one it bought tells there of that other.
    public IReadOnlyList<string> On(DateOnly day, string? stored) =>
        [
            .. (Left.Where(one => one.From <= day && day <= one.To).Select(one => one.Name).FirstOrDefault() is { } then ? [then] : new[] { Now, stored })
                .OfType<string>()
                .Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
}

// Every filing a stock's company made over the days its news is read, off the SEC's own list of them: each 8-K read with the press
// release filed on it, each notice of a late filing read, and every other form listed by its name and its day, since a quarterly
// report's results come from the 8-K that announced them and a bank files routine notes by the dozen.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class OrderFilings
{
    // What a filing's source reads as beside its title.
    public const string Source = "SEC filing";

    // The forms whose words are read: an 8-K, first filed or amended, and a notice that a report will be late.
    static readonly string[] Reads = ["8-K", "NT "];

    public static bool IsRead(string form) => Reads.Any(start => form.StartsWith(start, StringComparison.Ordinal));

    // Every filing the recent part of a filer's submissions lists, the newest first as the SEC lists them, with the names the SEC
    // holds the filer under. The recent part holds a year of filings or a thousand, whichever is more, which covers the days read
    // of any filer.
    public static (string Cik, IReadOnlyList<ListedFiling> Filings, FilerNames Names) Listed(string submissions)
    {
        using var document = JsonDocument.Parse(submissions);

        var cik = SecEdgarArchive.CikOf(submissions);

        if (!document.RootElement.TryGetProperty("filings", out var filings) || !filings.TryGetProperty("recent", out var recent))
        {
            throw new FormatException($"The submissions of {cik} carry no recent filings, so none can be read.");
        }

        var listed = new List<ListedFiling>();
        var count = recent.TryGetProperty("form", out var forms) && forms.ValueKind == JsonValueKind.Array ? forms.GetArrayLength() : 0;

        for (var at = 0; at < count; at++)
        {
            if (Text(recent, "accessionNumber", at) is not { Length: > 0 } accession
                || Text(recent, "form", at) is not { Length: > 0 } form
                || !DateOnly.TryParseExact(Text(recent, "filingDate", at), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var filed)
                || !DateTimeOffset.TryParseExact(Text(recent, "acceptanceDateTime", at), "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var accepted))
            {
                throw new FormatException($"A filing in the submissions of {cik} names no accession, form, day filed or accepted instant it can be read by.");
            }

            listed.Add(new ListedFiling(cik, accession, form, filed, accepted, (Text(recent, "items", at) ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)));
        }

        return (cik, listed, NamesOf(document.RootElement));
    }

    // A name the SEC gives no days for is passed over, since nothing says when the filer went by it.
    static FilerNames NamesOf(JsonElement filer)
    {
        var left = new List<(string, DateOnly, DateOnly)>();

        if (filer.TryGetProperty("formerNames", out var former) && former.ValueKind == JsonValueKind.Array)
        {
            foreach (var one in former.EnumerateArray())
            {
                if (Field(one, "name") is { Length: > 0 } name && Day(one, "from") is { } from && Day(one, "to") is { } to)
                {
                    left.Add((name, from, to));
                }
            }
        }

        return new FilerNames(Field(filer, "name") ?? string.Empty, left);

        static string? Field(JsonElement of, string field) => of.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        static DateOnly? Day(JsonElement of, string field) =>
            Field(of, field) is { Length: >= 10 } at && DateOnly.TryParseExact(at[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }

    // Whether a filing announces the company's results.
    public static bool AnnouncesResults(ListedFiling filing) => IsRead(filing.Form) && filing.Items.Contains(SecEdgarArchive.ResultsItem, StringComparer.Ordinal);

    // Whether a filing is one a company makes as it sells its own shares: a prospectus, the registration one is sold under, the
    // offer's own terms, or an 8-K reporting the agreement it is sold by, shares sold privately or another event.
    public static bool SellsShares(string form, IReadOnlyList<string> items) =>
        IsProspectus(form) || (form.StartsWith("8-K", StringComparison.Ordinal) && items.Any(item => SaleItems.Contains(item, StringComparer.Ordinal)));

    public static bool IsProspectus(string form) => Prospectuses.Any(start => form.StartsWith(start, StringComparison.Ordinal));

    static readonly string[] Prospectuses = ["424B", "S-1", "S-3", "FWP"];

    static readonly string[] SaleItems = ["1.01", "3.02", "8.01"];

    // The documents of a filing that are read, in the order filed: the filing's own body, and on an 8-K the press release beside it.
    public static IReadOnlyList<FiledDocument> Read(ListedFiling filing, IReadOnlyList<FiledDocument> documents)
    {
        var body = documents.Where(document => string.Equals(document.Type, filing.Form, StringComparison.OrdinalIgnoreCase)).OrderBy(document => document.Sequence).FirstOrDefault()
            ?? documents.OrderBy(document => document.Sequence).FirstOrDefault();
        var release = filing.Form.StartsWith("8-K", StringComparison.Ordinal) ? SecEdgarArchive.NamedRelease(documents) : null;

        return [.. new[] { body, release }.OfType<FiledDocument>().DistinctBy(document => document.FileName)];
    }

    // A document's words a line a paragraph or a row, with what a reader never sees taken out: its markup's own head, its styles
    // and the hidden block an inline filing opens with.
    public static string TextOf(string body)
    {
        var shown = Hidden.Replace(SecEdgarArchive.Unwrapped(body), " ");

        return string.Join('\n', Breaks.Split(shown).Select(SecEdgarArchive.Plain).Where(line => line.Length > 0));
    }

    // A filing's title in plain words: its form and what each of its items is about, a late notice what it says will be late.
    public static string TitleOf(ListedFiling filing)
    {
        if (!filing.Form.StartsWith("8-K", StringComparison.Ordinal))
        {
            return filing.Form.StartsWith("NT ", StringComparison.Ordinal) ? filing.Form + ": notice that its " + filing.Form["NT ".Length..] + " will be filed late" : filing.Form;
        }

        string[] about = [.. filing.Items.Where(item => item != ExhibitsItem).Select(item => Items.GetValueOrDefault(item, "item " + item)).Distinct(StringComparer.Ordinal)];

        return filing.Form + (about.Length == 0 ? string.Empty : ": " + string.Join(", ", about));
    }

    // The page a reader is led to: the filing's own index at the archive.
    public static string LinkOf(ListedFiling filing) => SecEdgarArchive.Address(SecEdgarArchive.Request(ArchiveDocument.FilingIndex, filing.Cik, filing.Accession, filing.Accession + "-index.htm"));

    // Where the exhibits are attached, which says nothing of what happened.
    const string ExhibitsItem = "9.01";

    // What each item of an 8-K reports, in plain words, from the form's own headings.
    static readonly Dictionary<string, string> Items = new(StringComparer.Ordinal)
    {
        ["1.01"] = "an agreement signed",
        ["1.02"] = "an agreement ended",
        ["1.03"] = "bankruptcy or receivership",
        ["1.04"] = "a mine shut or cited for safety",
        ["1.05"] = "a cyberattack",
        ["2.01"] = "assets or a business bought or sold",
        ["2.02"] = "results",
        ["2.03"] = "new debt",
        ["2.04"] = "debt due earlier than planned",
        ["2.05"] = "costs of closing or cutting back",
        ["2.06"] = "assets written down",
        ["3.01"] = "a notice about its listing",
        ["3.02"] = "shares sold privately",
        ["3.03"] = "a change to its holders' rights",
        ["4.01"] = "a change of auditor",
        ["4.02"] = "accounts it filed can no longer be relied on",
        ["5.01"] = "a change of control",
        ["5.02"] = "directors or officers leaving or joining, or their pay",
        ["5.03"] = "a change to its bylaws or its financial year",
        ["5.04"] = "a pause in trading under its employee plans",
        ["5.05"] = "a change to its code of ethics",
        ["5.06"] = "a change of its shell status",
        ["5.07"] = "votes at its shareholders' meeting",
        ["5.08"] = "directors put forward by its shareholders",
        ["7.01"] = "a public disclosure",
        ["8.01"] = "other events",
    };

    static readonly Regex Hidden = new(@"<(ix:header|head|style|script)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    static readonly Regex Breaks = new(@"</?(?:p|div|tr|li|ul|ol|table|h[1-6]|br|hr)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string? Text(JsonElement block, string field, int at) =>
        block.TryGetProperty(field, out var array) && array.ValueKind == JsonValueKind.Array && at < array.GetArrayLength() && array[at].ValueKind == JsonValueKind.String
            ? array[at].GetString()
            : null;
}
