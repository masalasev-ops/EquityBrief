using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EquityBrief.Core.Paper;

// One thing the site sweep found on one page, in plain words: the page as its address names it, the index, the filter or
// tab it was drawn under, the kind of assertion that failed and what disagreed.
public sealed record SiteSweepFinding(string Page, string Index, string Filter, string Kind, string Words);

// The findings of one kind: its heading and what it means in plain words, and its count on each index, a page reading no
// index counted under none.
public sealed record SiteSweepGroup(string Kind, string Heading, string Means, IReadOnlyList<SiteSweepFinding> Findings)
{
    public const string NoIndex = "no index";

    public IReadOnlyList<(string Index, int Count)> PerIndex() =>
        [.. Findings.GroupBy(finding => finding.Index.Length == 0 ? NoIndex : finding.Index, StringComparer.Ordinal).Select(index => (index.Key, index.Count()))];

    public string Counted() => string.Join(", ", PerIndex().Select(index => string.Create(CultureInfo.InvariantCulture, $"{index.Count:N0} on {index.Index}")));
}

// A site sweep as the read surface worked it and the worker keeps it: the night it read, when it was worked, whether it was
// clean, found something or did not run, the screens it drew and the assertions it made, each finding, and whether it reached
// the main pages or every page. What its row of the Run page's list says while its findings stand, and the phone message, are
// worded here alone.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
// see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
public sealed record SiteSweepResult(DateOnly Night, DateTimeOffset WorkedAt, string Outcome, int Screens, int Assertions, IReadOnlyList<SiteSweepFinding> Findings)
{
    // What a sweep reaches, as the store keeps it: the main pages, drawn after each night, or every page, drawn on Sunday and by
    // hand. A result naming none reached every page.
    public const string EveryPage = "every page";

    public const string MainPages = "main pages";

    public static IReadOnlyList<string> Reaches { get; } = [MainPages, EveryPage];

    public string Reach { get; init; } = EveryPage;

    // The commit the read surface that swept was built from, where its build names one, which the step that keeps the sweep
    // names on its run log row after these words.
    public string? Build { get; init; }

    public const string BuiltFrom = "built from ";

    // The flag the work after the night starts the sweep with, drawing the main pages alone.
    public const string MainPagesFlag = "--main-pages";

    public static string ReachOf(IReadOnlyCollection<string> arguments) => arguments.Contains(MainPagesFlag) ? MainPages : EveryPage;

    public const string Clean = "clean";

    public const string Found = "found";

    public const string NotRun = "not run";

    public static IReadOnlyList<string> Outcomes { get; } = [Clean, Found, NotRun];

    // The flag the job of its own on Sunday starts the sweep with, drawing each of the twenty nights before the newest as well.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public const string NightsFlag = "--nights";

    // The kinds of assertion, each named on its finding.
    public const string Counts = "count";

    public const string States = "state";

    public const string Money = "money";

    public const string Tokens = "token";

    // A figure drawn with a wrong sign, a nought with a loss's or any figure with two, which is no name from the code.
    public const string Signs = "sign";

    public const string Links = "link";

    // The bar without its index menu, its search or its light, the light counting otherwise than the Run page's list, or a page
    // telling the menu another index than it reads; and a warning of the machine's drawn on a page other than the Run page.
    // see: The index menu and the search stand in the bar on every page, a stock's page showing its own index
    // see: A status light in the bar stands for the machine's warnings, and no reading page draws one
    public const string Bar = "bar";

    public const string Warned = "warning";

    // A strategy or a page named otherwise than every other page names it, and a page headed otherwise than the menu entry that
    // opens it.
    // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
    public const string Names = "name";

    // A word the build uses of itself, which every page draws in the reader's words.
    // see: The build's own words are put into the reader's words from one list as a page is sent
    public const string Words = "word";

    // A date as the store holds it, a time in UTC or on a 24-hour clock; and a price with no dollar sign or a figure with its unit
    // written out.
    // see: Every date and price on a page reads in one form, put there as the page is sent
    public const string Dates = "date";

    public const string Prices = "price";

    // A chance of luck drawn as a figure of probability.
    // see: Every chance is drawn as about 1 in N beside the odds it needs
    public const string Chances = "chance";

    // A table's column heading or a page's heading past its limit.
    // see: The sweep holds every page to readable wording, each check with a stated limit
    public const string Headings = "heading";

    // A page of the Improvement loop under more than one status line, and a list of strategies leaving one out without saying why.
    // see: A loop page stands under one status line, and a list of strategies says why one holds nothing
    public const string Status = "status";

    // A table drawing rows that read the same, past its limit, where a group with its count would hold them once.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    public const string Repeats = "repeat";

    // A trade's money, cost, buy, sale or per cent drawn otherwise on one page than on another, or a per cent beside its money
    // other than that money over its cost.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public const string TradeMoney = "trade money";

    // A mark of a chart no rule fills in a palette, which the browser fills in its own black.
    // see: Every mark of a chart is filled by a rule its palette reaches, and the sweep fails a mark the browser fills black
    public const string Colours = "colour";

    // A sentence a page says past its limit, where its list says it once with the same words behind a hover at each card.
    // see: A repeated explanation is said once and a grouped row opens to every row it holds
    public const string Said = "said";

    // A page past its size or its count of words as it opens, the parts a reader opens left out.
    // see: A fold past a page's limit is drawn when it is opened, and the sweep opens it
    public const string Weight = "weight";

    public const string Slow = "time";

    // A page answering with a drawing made before the last job finished, and how long Run and each Home took to draw in the
    // background after the night and a page took first drawn where it answered within the limit with nothing else running, which
    // is information and never a fault.
    // see: The sweep holds Run and the three Homes to 3 seconds by the page opened, and fails a page drawn before the last job ended
    // see: A page is held to 3 seconds as timed with nothing else running, its time first drawn after the night kept beside it
    public const string Stale = "stale";

    public const string Drawn = "drawn";

    // The counts and links of a sweep of the main pages that lead to a page it does not draw: neither held nor found.
    public const string NotChecked = "not checked";

    // A page whose first drawing after the night took past the bound for later, kept to make faster and never a fault.
    // see: A main screen is held to 3 seconds as drawn again with nothing else running, and a page first drawn past 10 seconds is kept for later
    public const string Later = "later";

    public static IReadOnlyList<string> Kinds { get; } = [Counts, States, Money, Signs, Tokens, Links, Bar, Warned, Names, Words, Dates, Prices, Chances, Headings, Status, Repeats, TradeMoney, Colours, Said, Weight, Stale, Slow, Drawn, Later, NotChecked];

    static bool Informs(SiteSweepFinding finding) => finding.Kind is Drawn or Later or NotChecked;

    // Every finding but the background drawing times and what was not checked, which are information.
    public IReadOnlyList<SiteSweepFinding> Raised => [.. Findings.Where(finding => !Informs(finding))];

    // Clean where every finding is information.
    public static string OutcomeOf(IReadOnlyList<SiteSweepFinding> findings) => findings.All(Informs) ? Clean : Found;

    // What a sweep of the main pages did not check: the counts and the links leading to pages it does not draw.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public static SiteSweepFinding Unchecked(int counts, int links)
    {
        static string Of(int count, string one) => string.Create(CultureInfo.InvariantCulture, $"{count:N0} {one}{(count == 1 ? string.Empty : "s")}");

        return new("the main pages", string.Empty, string.Empty, NotChecked, counts + links == 1
            ? $"{Of(counts, "count")} and {Of(links, "link")} on them leads to a page this sweep does not draw, so it was not checked tonight."
            : $"{Of(counts, "count")} and {Of(links, "link")} on them lead to pages this sweep does not draw, so they were not checked tonight.");
    }

    // That line as the Run page draws it beside the sweep, or none where every count and link led to a page it drew.
    public string? NotCheckedTonight => Findings.FirstOrDefault(finding => finding.Kind == NotChecked)?.Words;

    // The file under the data root the read surface keeps the worked sweep in, which the worker's step stores.
    public const string KeptFile = "site-sweep.json";

    // The sweeps of each reach the Run page lists, newest first.
    public const int RunNights = 20;

    // The findings the phone message names before it points to the Run page.
    public const int PhoneLines = 3;

    // The day the sweep ran in New York, as its words and the Run page name it.
    public DateOnly RanOn => Time.SessionZones.NewYorkDay(WorkedAt);

    public string Ran => RanOn.ToString("dddd d MMM", CultureInfo.InvariantCulture);

    bool OfMainPages => Reach == MainPages;

    string AfterItsNight => "after the night of " + Night.ToString("d MMM", CultureInfo.InvariantCulture);

    // The page a finding of the sweep itself names, that it stopped short of every page, which no page drew wrong.
    // see: The sweep stops between two pages where a night is due or running, and the twenty nights' sweep is a job of its own on Sunday
    public const string Itself = "the sweep";

    // The sweep's name, as its phone message and its sentences open.
    public string Named => OfMainPages ? "The sweep of the main pages" : "The sweep of every page";

    public bool Warns => Outcome != Clean;

    // Whether the sweep drew every page it reaches: one that did not run or stopped short says nothing of the pages it left.
    public bool Finished => Outcome != NotRun && !StoppedShort;

    IReadOnlyList<SiteSweepFinding> Faults => [.. Raised.Where(finding => finding.Kind != Slow && finding.Page != Itself)];

    bool StoppedShort => Findings.Any(finding => finding.Page == Itself);

    // The opening: that pages drew something wrong, where one did; that not every page was checked, where the sweep stopped
    // short; that every page held; that pages were slow, where that is all it found; or that the sweep did not run. A page past
    // its time to answer is
    // slow and never wrong. The sweep of the main pages names its night and the sweep of every page the day it ran, since the
    // pages may say it on another day than the morning after.
    public string Opening => OfMainPages
        ? Outcome == NotRun ? $"The main pages were not checked {AfterItsNight}."
            : Faults.Count > 0 ? $"Some main pages drew something wrong {AfterItsNight}."
            : StoppedShort ? $"Not every main page was checked {AfterItsNight}."
            : Outcome == Clean ? $"Every main page held {AfterItsNight}."
            : $"Some main pages were slow {AfterItsNight}."
        : Outcome == NotRun ? $"The check of every page did not run on {Ran}."
            : Faults.Count > 0 ? $"Some pages drew something wrong when every page was checked on {Ran}."
            : StoppedShort ? $"The check of every page stopped before its end on {Ran}."
            : Outcome == Clean ? $"Every page held when every page was checked on {Ran}."
            : $"Some pages were slow when every page was checked on {Ran}.";

    // The sweeps whose findings still stand, of those given newest first by when they ran: of each reach every one that warns
    // back to the last that finished, so a sweep that did not run or stopped short never clears an earlier one's findings. A
    // sweep of every page that finished draws the main pages too, so it stands in place of any sweep of the main pages before
    // it; a sweep of the main pages never clears what a sweep of every page found.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    public static IReadOnlyList<SiteSweepResult> Standing(IReadOnlyList<SiteSweepResult> sweeps)
    {
        var every = sweeps.Where(sweep => !sweep.OfMainPages && sweep.Finished).Select(sweep => (DateTimeOffset?)sweep.WorkedAt).Max();

        return [.. Reaches.SelectMany(reach => StandingOf(sweeps, reach).Where(sweep => !sweep.OfMainPages || every is not { } at || sweep.WorkedAt > at))];
    }

    // One reach's sweeps whose findings stand, newest first: the newest where it warns, and each before it that found something
    // back to the last that finished.
    public static IReadOnlyList<SiteSweepResult> StandingOf(IReadOnlyList<SiteSweepResult> sweeps, string reach)
    {
        SiteSweepResult[] own = [.. sweeps.Where(sweep => sweep.Reach == reach).OrderByDescending(sweep => sweep.WorkedAt)];
        var finished = Array.FindIndex(own, sweep => sweep.Finished);

        return [.. own.Take(finished < 0 ? own.Length : finished + 1).Where((sweep, place) => place == 0 ? sweep.Warns : sweep.Raised.Any(finding => finding.Page != Itself))];
    }

    // The sentence after the opening: how many faults on how many pages and how many slow pages, or that the sweep did not run.
    public string Lead
    {
        get
        {
            if (Outcome == NotRun)
            {
                return Named + " did not run, so nothing says whether each drew its counts, states and links right.";
            }

            static string Of(int count, string one) => string.Create(CultureInfo.InvariantCulture, $"{count:N0} {one}{(count == 1 ? string.Empty : "s")}");

            var (wrong, slow) = (PagesOf(Faults), PagesOf([.. Findings.Where(finding => finding.Kind == Slow)]));
            var found = new[] { wrong > 0 ? Of(Faults.Count, "thing") + " wrong on " + Of(wrong, "page") : null, slow > 0 ? Of(slow, "slow page") : null }.OfType<string>().ToArray();

            if (found.Length == 0 && !StoppedShort)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{Named} drew {Of(Screens, "page")} and found nothing wrong on {(Screens == 1 ? "it" : "them")}.");
            }

            if (found.Length == 0)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{Named} stopped short after drawing {Of(Screens, "page")} and found nothing wrong on {(Screens == 1 ? "it" : "them")}:");
            }

            return string.Create(CultureInfo.InvariantCulture, $"{Named} found {string.Join(" and ", found)} of the {Screens:N0} it drew:");
        }
    }

    // The pages named, each counted once.
    static int PagesOf(IReadOnlyList<SiteSweepFinding> findings) => findings.Select(finding => finding.Page).Distinct(StringComparer.Ordinal).Count();

    // The sweep's row on the Run page.
    public string Result => Outcome switch
    {
        Clean => OfMainPages ? "Every main page held" : "Every page held",
        NotRun => "The sweep did not run",
        _ => Faults.Count > 0 ? "Pages drew something wrong" : StoppedShort ? "Stopped short" : "Slow pages",
    };

    // The lines the phone message names, each finding as one line naming the page, the index, the filter and what disagreed, the
    // faults before the slow pages.
    public IReadOnlyList<string> Shown => [.. Raised.OrderBy(finding => finding.Kind == Slow).Select(Line).Distinct(StringComparer.Ordinal).Take(PhoneLines)];

    // The kind a finding of the sweep stopping short is grouped under.
    public const string Stopped = "stopped";

    // Each kind's heading and the sentence saying what it means, as the Run page draws its group.
    public static IReadOnlyList<(string Kind, string Heading, string Means)> GroupWords { get; } =
    [
        (Counts, "A count that does not match its rows", "A page says a number, and the rows drawn beneath it come to a different number."),
        (States, "An order or trade shown in another state", "A page shows an order or a trade waiting, bought or sold where the accounts hold it otherwise."),
        (Money, "A sum that does not add up", "A statement's rows or totals do not add up to the cent."),
        (Signs, "A figure with a wrong sign", "A page draws a nought with a minus or a plus before it, or any figure with two signs."),
        (Tokens, "A name from the code shown in place of words", "A page shows a name the code or the store uses where a reader should see plain words."),
        (Links, "A link that leads nowhere", "A link on a page opens no answer."),
        (Bar, "A page whose bar is wrong", "The bar at the top of every page is missing its index menu, its search or its light, the light counts otherwise than the list below, or the menu shows another index than the page reads."),
        (Warned, "A warning on a page for reading", "A page draws a warning of the machine's, which belongs on the list on this page, where the light at the top of every page leads."),
        (Names, "A name another page does not use", "A page calls a strategy or a page by another name than every other page does, or is headed otherwise than the menu entry that opens it."),
        (Words, "A word a reader is not expected to know", "A page draws a word the system uses of its own parts, where every page draws the plain words for it."),
        (Dates, "A date or time in the store's form", "A page draws a date with its month as a number, or a time that is not New York's, where every page draws 11 Dec 2026 and 4:30 pm ET."),
        (Prices, "A price with no dollar sign", "A page draws a price with no dollar sign, or a figure with its unit written out, where every page draws $48.25 and 1%."),
        (Chances, "A chance drawn as a decimal", "A page draws a chance of luck as a decimal, where every page says it as about 1 in so many beside the odds it needs."),
        (Headings, "A heading that runs long", "A table's column heading or a page's heading says more than a heading should, whose detail belongs in its meaning or on the line beneath it."),
        (Status, "A page with more than one status line, or a strategy left out", "A page of the Improvement loop says what it reads in more than one line above its cards, or a list of the strategies leaves one out without saying why it holds nothing."),
        (Repeats, "A table repeating one row", "A table draws five rows or more that read the same once their figures, dates and stocks are set aside, where a group with its count would hold them once and open to every row."),
        (TradeMoney, "A trade's money drawn two ways", "A page draws a trade's profit or loss, its cost, its buy, its sale or its per cent otherwise than another page draws the same trade, or a per cent beside its money that is not that money over its cost."),
        (Colours, "A chart mark drawn in black", "A chart draws a bar, a dot or a line that no colour of the page reaches in the light or the dark palette, so the browser draws it in its own black."),
        (Said, "A sentence said again and again", "A page says one sentence three times or more, where its list says it once at the top with the same words behind a hover at each card."),
        (Weight, "A page too big as it opens", "A page is past 600 KB or 20,000 words as it opens, the parts you open left out, so it is slow to load and long to read."),
        (Stale, "A page drawn before the last job finished", "A page answered with a drawing made before the last job that wrote the store finished, so it may show figures that have changed since."),
        (Stopped, "The sweep stopped short", "The sweep stopped before drawing every page, so the pages after it were not checked."),
        (Slow, "A page slower than 3 seconds", "A page took more than 3 seconds to draw; it drew nothing wrong."),
        (Drawn, "How long pages took to draw after the night", "Run and each Home are drawn in the background once a job finishes, and the page opened answers from that drawing at once; a page past 3 seconds as first drawn after the night is timed again once nothing else runs, and held to 3 seconds by that time. This is information, not a fault."),
        (Later, "Pages slow to draw the first time, to make faster later", "A page took more than 10 seconds the first time it was drawn after the night, with the disk cold. It is held to 3 seconds by its time drawn again with nothing else running, so this fails nothing; it is listed to be made faster later."),
    ];

    // The findings grouped by kind in the order of the words above; what was not checked is one line of its own beside them.
    public IReadOnlyList<SiteSweepGroup> Grouped() =>
    [
        .. GroupWords
            .Select(words => new SiteSweepGroup(words.Kind, words.Heading, words.Means, [.. Findings.Where(finding => (finding.Page == Itself ? Stopped : finding.Kind) == words.Kind)]))
            .Where(group => group.Findings.Count > 0),
    ];

    // A finding as one line in page words: the page's name without its address, the index, the view it was drawn under in the
    // page's own words, and what disagreed. The address stays on the finding, and the Run page draws it as the line's link.
    // see: The Run page names each page and view the sweep found in plain words, and the sweep fails a page drawing an address or a key with its value
    public static string Line(SiteSweepFinding finding) =>
        NameOf(finding.Page)
        + (finding.Index.Length > 0 ? ", " + finding.Index : string.Empty)
        + (ViewOf(finding.Filter) is { Length: > 0 } view ? ", " + view : string.Empty)
        + ": " + OrderChanges.AsDrawn(finding.Words);

    // Whether a finding quotes words no page should draw, which the page drawing the finding puts into no words of its own.
    public static bool Quotes(SiteSweepFinding finding) => finding.Kind is Names or Words or Dates or Prices or Chances or Signs or Tokens;

    // The page a finding names, without the address after it.
    public static string NameOf(string page) => AddressOf(page) is { } address ? page[..^(address.Length + 3)] : page;

    // The address a finding's page carries after its name, to open it from the Run page.
    public static string? AddressOf(string page)
    {
        var cut = page.LastIndexOf(" (", StringComparison.Ordinal);

        if (cut < 0 || !page.EndsWith(')'))
        {
            return null;
        }

        var address = page[(cut + 2)..^1];

        return address.StartsWith("#/", StringComparison.Ordinal) || address.StartsWith('/') ? address : null;
    }

    // The tab, account, page or other view a page was drawn under, each part of its address said as the page says it.
    public static string ViewOf(string filter) =>
        filter.Length == 0
            ? string.Empty
            : string.Join(", ", filter.Split(", ").Select(pair => pair.Split('=', 2) is [var key, var value] ? ViewPart(key, value) : Spoken(pair)));

    static string ViewPart(string key, string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on)
            ? "the night of " + on.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
            : key switch
            {
                "page" => "page " + value,
                "tab" => "the " + Spoken(value) + " tab",
                "account" => "the " + Spoken(value) + " account",
                _ => Spoken(key) + " " + Spoken(value),
            };

    static string Spoken(string word) => word.Replace('-', ' ').Replace('_', ' ');

    // The phone message, as plain lines.
    public string Message() =>
        string.Join("\n", new[] { Opening, Lead }.Concat(Shown.Select(line => "- " + line)).Append("See the Run page for the full list."));

    static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string Json() => JsonSerializer.Serialize(this, Options);

    public static SiteSweepResult? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<SiteSweepResult>(json, Options) is { } read && Outcomes.Contains(read.Outcome) && Reaches.Contains(read.Reach) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The findings as the store keeps them, and read back.
    public static string FindingsJson(IReadOnlyList<SiteSweepFinding> findings) => JsonSerializer.Serialize(findings, Options);

    public static IReadOnlyList<SiteSweepFinding> FindingsOf(string json) => JsonSerializer.Deserialize<SiteSweepFinding[]>(json, Options) ?? [];
}
