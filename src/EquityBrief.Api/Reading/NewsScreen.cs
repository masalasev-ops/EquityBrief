using System.Globalization;
using System.Text.Json;
using EquityBrief.Core.News;
using EquityBrief.Core.Research;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// The projection from the stored articles, their labels and the labeller's own rows to what the pages draw: a
// name's news region, tonight's counts and the Run page's labeller line and its count toward the nights its
// limits are settled from. It reads, counts and orders, and computes nothing a label holds.
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
// see: Every report names the profile each of its jobs ran under and whether it is paid or local, read off the job's own row
public static class NewsScreen
{
    // What a labeller's run row says in its detail: the night it labelled, the profile and the model, the
    // stop and the counts, the cost and the month's against the limit it ran under, or the line it was
    // refused with. A field the row does not carry reads as absent rather than as nought.
    public sealed record RunDetail(
        string? Session,
        string? Profile,
        string? Model,
        string? Stop,
        int Reached,
        int Names,
        int Labelled,
        IReadOnlyDictionary<string, int> Unreadable,
        int RefusedByAdmissibility,
        decimal Cost,
        decimal MonthCost,
        decimal? MonthLimit,
        string? Refused,
        bool Local = false,
        int NotAnswered = 0,
        string? Why = null,
        int? NotIts = null);

    public static RunDetail Detail(LabellerRunRow run)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(run.Detail) ? "{}" : run.Detail);
            var root = document.RootElement;

            var unreadable = new Dictionary<string, int>(StringComparer.Ordinal);

            if (root.TryGetProperty("unreadable", out var causes) && causes.ValueKind == JsonValueKind.Object)
            {
                foreach (var cause in causes.EnumerateObject())
                {
                    unreadable[cause.Name] = cause.Value.ValueKind == JsonValueKind.Number ? cause.Value.GetInt32() : 0;
                }
            }

            return new RunDetail(
                Text(root, "session"),
                Text(root, "profile"),
                Text(root, "model"),
                Text(root, "stop"),
                Whole(root, "reached"),
                Whole(root, "names"),
                Whole(root, "labelled"),
                unreadable,
                Whole(root, "refusedByAdmissibility"),
                Money(root, "cost") ?? 0m,
                Money(root, "monthCost") ?? 0m,
                Money(root, "monthLimit"),
                Text(root, "refused"),
                root.TryGetProperty("local", out var local) && local.ValueKind == JsonValueKind.True,
                Whole(root, "notAnswered"),
                Text(root, "why"),
                root.TryGetProperty("notIts", out _) ? Whole(root, "notIts") : null);
        }
        catch (JsonException)
        {
            return new RunDetail(null, null, null, null, 0, 0, 0, new Dictionary<string, int>(StringComparer.Ordinal), 0, 0m, 0m, null, null);
        }
    }

    static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    static int Whole(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;

    static decimal? Money(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount)
            ? amount
            : null;

    // The labeller's run for a night, the newest whose detail names the night: a run that labelled and one
    // refused before it asked anything both carry it.
    public static LabellerRunRow? RunFor(IReadOnlyList<LabellerRunRow> runs, DateOnly night)
    {
        var day = night.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return runs.FirstOrDefault(run => string.Equals(Detail(run).Session, day, StringComparison.Ordinal));
    }

    const string Refused = "refused";

    // A name's news region for a night: each stored article of the window with the newest label written for
    // it, the counts the tabs and the bar draw, the model that wrote the newest label, and where the name
    // holds no label the one line saying why, read off the labeller's run for the night and the night's list.
    // The articles are the company's own and those whose news is still to be asked, which say so and are counted in none.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    // A story the feed carried more than once is drawn and counted once, its labelled copy kept where the labeller read one,
    // and the copies merged are counted for the page to say; one the operator marked in any of its copies is drawn as marked and
    // counts for nothing.
    // see: A story the feed carried more than once is drawn and counted once, and the page says how many copies it merged
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    // An earlier night's page is handed the first session whose articles are still shown, and says what of the thirty
    // days before that night it shows rather than that nothing was written.
    // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    public static NewsView Build(string ticker, DateOnly night, IReadOnlyList<NewsArticleRow> stored, bool listed, LabellerRunRow? run, DateOnly? shownFrom = null)
    {
        var held = NewsReach.Of(night, shownFrom);
        var articles = Once(stored);
        var rows = new List<NewsRow>(articles.Count);

        foreach (var article in articles)
        {
            var state = article.Marked is not null ? NewsRow.Marked : article.Outcome switch
            {
                NewsLabelling.Labelled => NewsRow.Labelled,
                NewsLabelling.Unreadable => NewsRow.Unreadable,
                _ => string.Equals(article.Admissibility, Admissibility.Accepted, StringComparison.Ordinal) ? NewsRow.Unlabelled : NewsRow.Refused,
            };
            var labelled = state == NewsRow.Labelled;
            var opinion = labelled && NewsInstruction.IsOpinion(article.Kind);
            var tabs = opinion ? "opinion" : labelled ? "all " + article.Direction : state == NewsRow.Marked ? "all" : "all " + NewsRow.Unlabelled;

            rows.Add(new NewsRow(
                article.ArticleId,
                article.Title,
                article.Source,
                ReadApi.DayThere(article.PublishedAt),
                article.Link,
                state,
                labelled && article.Kind is { } kind ? NewsInstruction.NameOf(kind, article.Direction) : null,
                labelled ? article.Direction : null,
                labelled ? article.Reason : null,
                state == NewsRow.Unreadable ? article.Cause : null,
                state == NewsRow.Refused ? article.Admissibility : null,
                tabs)
            {
                Key = StoryKey.Of(article.Link, article.Title, DateTimeOffset.Parse(article.PublishedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)),
            });
        }

        var counted = rows.Where(row => row.State == NewsRow.Labelled && row.Tabs != "opinion").ToArray();
        var newest = articles.FirstOrDefault(article => article.Outcome == NewsLabelling.Labelled && article.Model is not null);
        var (why, code) = rows.Count == 0
            ? held switch
            {
                NewsHeld.None => ($"Pages show the stories of the newest {NewsReach.Days} days, so none from the thirty days before this night is shown.", "no-longer-shown"),
                NewsHeld.Part => (FormattableString.Invariant($"Pages show the stories of the newest {NewsReach.Days} days, so of the thirty days before this night only those from {shownFrom:yyyy-MM-dd} on are shown, and none of them names {ticker}."), "shown-in-part"),
                _ => ($"No article naming {ticker} was stored in the thirty days before this night.", "none"),
            }
            : counted.Length > 0 || rows.Any(row => row.State == NewsRow.Labelled)
            ? (null, null)
            : Why(ticker, listed, run, rows);

        return new NewsView(
            ticker,
            night,
            rows,
            rows.Count(row => row.Tabs.Split(' ').Contains("all", StringComparer.Ordinal)),
            counted.Count(row => row.Direction == "positive"),
            counted.Count(row => row.Direction == "negative"),
            counted.Count(row => row.Direction == "neutral"),
            rows.Count(row => row.Tabs == "opinion"),
            rows.Count(row => row.Tabs.Split(' ').Contains(NewsRow.Unlabelled, StringComparer.Ordinal)),
            newest?.Model,
            newest?.Profile,
            why,
            code,
            newest is not null,
            run is null ? 0 : articles.Count(article => article.Outcome == NewsLabelling.Labelled && string.Equals(article.LabelRun, run.RunId, StringComparison.Ordinal)),
            stored.Count - articles.Count)
        {
            ShownFrom = held == NewsHeld.Part ? shownFrom : null,
            NotChecked = rows.Count(row => row.State == NewsRow.Unlabelled),
        };
    }

    // The stories once each: of a story's copies the one the operator marked, and otherwise one the labeller read.
    static IReadOnlyList<NewsArticleRow> Once(IReadOnlyList<NewsArticleRow> stored)
    {
        var marked = stored.Where(article => article.Marked is not null).Select(Same).ToHashSet(StringComparer.Ordinal);

        return NewsDuplicates.Once(stored, article => article.Title, article => article.PublishedAt, article => marked.Contains(Same(article)) ? article.Marked is not null : article.Outcome == NewsLabelling.Labelled);
    }

    static string Same(NewsArticleRow article) => NewsDuplicates.Key(article.Title, article.PublishedAt);

    // The stories that count for the stock: each once, none the operator marked and none whose news is still to be asked.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public static IReadOnlyList<NewsArticleRow> Counting(IReadOnlyList<NewsArticleRow> stored)
    {
        var marked = stored.Where(article => article.Marked is not null).Select(Same).ToHashSet(StringComparer.Ordinal);

        return [.. stored.Where(article => article.Outcome is not null && !marked.Contains(Same(article)))];
    }

    // Why a name holding articles holds no label for the night, in one line: the labeller has not run for
    // the night; it was refused before it asked, its key missing or its model not answering; the name was not
    // on the list or a report's, which is all the labeller reads; or the stop that came before this name, its
    // pin and the local model's lock among them.
    static (string? Why, string? Code) Why(string ticker, bool listed, LabellerRunRow? run, IReadOnlyList<NewsRow> rows)
    {
        if (run is null)
        {
            return ("The news labeller has not run for this night, so none of these is labelled.", "not-run");
        }

        var detail = Detail(run);

        if (string.Equals(run.Outcome, Refused, StringComparison.Ordinal))
        {
            var line = detail.Refused ?? "no reason recorded";

            return line.Contains("does not hold", StringComparison.Ordinal)
                ? ($"The news job's profile names a key the secrets file does not hold, so nothing was labelled: {line}", "key")
                : ($"The news labeller was refused before it asked anything, so nothing was labelled: {line}", "model");
        }

        if (!listed)
        {
            return ($"{ticker} was not on the list this night, and the labeller reads the names on the list and those a report is written for.", "not-listed");
        }

        return detail.Stop switch
        {
            NewsLabelling.MonthLimitReached => ("The labeller's month limit was reached before this name, so its articles wait for next month.", "month-limit"),
            NewsLabelling.ModelUnreachable => ("The model could not be reached when the labeller ran, so this name's articles are unlabelled.", "model"),
            NewsLabelling.TimeLimitPassed => ("The labeller's time limit came before this name, so its articles wait for the next night.", "time-limit"),
            NewsLabelling.PeakWindowOpened => ("A peak window of the news profile opened before this name, so its articles wait for the next night.", "peak"),
            NewsLabelling.CapPaused => ("The day or month cap paused the labeller before this name, so its articles wait.", "cap"),
            NewsLabelling.NoPin => ("No label pin is written for the local model, so nothing was labelled; one is written with label-news --pin.", "pin"),
            NewsLabelling.PinDiffers => ("The local model, its file, the instruction or its window differs from the label pin, so nothing was labelled until a pin is written for it.", "pin"),
            NewsLabelling.LockHeld => ("Another local process held the local model when the labeller ran, so this name's articles wait for the next run.", "lock"),
            NewsLabelling.NextLocalSlot => ("The local run's next slot came before this name, so its articles wait for the next run.", "slot"),
            NewsLabelling.GaveWay => ("The labeller was started by hand and stopped when the night began, so this name's articles wait for the next run.", "gave-way"),
            _ => rows.All(row => row.State is NewsRow.Refused or NewsRow.Unreadable)
                ? ("The labeller reached this name and every article was refused by admissibility or could not be read.", "reached")
                : ("The labeller reached this name and labelled none of its articles.", "reached"),
        };
    }

    // The Run page's line for a night: the run that labelled it, the run refused for it, or none.
    public static LabellerLine? Line(DateOnly night, LabellerRunRow? run)
    {
        if (run is null)
        {
            return null;
        }

        var detail = Detail(run);
        var ran = !string.Equals(run.Outcome, Refused, StringComparison.Ordinal);

        return new LabellerLine(
            night,
            ran,
            detail.Profile,
            detail.Model,
            detail.Cost,
            detail.MonthCost,
            detail.MonthLimit,
            detail.Labelled,
            detail.Unreadable,
            detail.RefusedByAdmissibility,
            detail.Reached,
            detail.Names,
            detail.Stop,
            detail.Refused,
            detail.Local,
            detail.NotAnswered,
            detail.Why,
            detail.NotIts);
    }

    // The nights the labeller ran, against the twenty its time limit, its month limit and the share of
    // answers refused for a digit are settled from, with what those read so far: the median run in minutes,
    // the month's spend as the newest run states it, and the answers refused for a digit of every answer read.
    // owes: The news labeller's time limit settled from its first twenty nights
    // owes: The news labeller's month limit settled from its first twenty nights
    // owes: The share of the labeller's answers refused for a digit read after twenty nights
    public static TriggerLine Trigger(IReadOnlyList<LabellerRunRow> runs)
    {
        // A batch over every stored story labels no night, so it counts toward none and its hours stay out of the median.
        var ran = runs
            .Where(run => !string.Equals(run.Outcome, Refused, StringComparison.Ordinal))
            .Select(run => (Run: run, Detail: Detail(run)))
            .Where(pair => pair.Detail.Session is not null && !string.Equals(pair.Detail.Session, NewsLabelling.EveryStory, StringComparison.Ordinal))
            .ToArray();
        var nights = ran.Select(pair => pair.Detail.Session!).Distinct(StringComparer.Ordinal).Count();

        if (nights == 0)
        {
            return new TriggerLine("news labeller", 0, NewsLabelling.SettlingNights, "night(s) the news labeller ran, against the twenty its time limit, its month limit and the share of answers refused for a digit are settled from: no run is recorded yet");
        }

        var minutes = ran
            .Select(pair => (Minutes(pair.Run.StartedAt, pair.Run.EndedAt)))
            .OfType<double>()
            .OrderBy(value => value)
            .ToArray();
        var median = minutes.Length == 0 ? 0 : minutes.Length % 2 == 1 ? minutes[minutes.Length / 2] : (minutes[(minutes.Length / 2) - 1] + minutes[minutes.Length / 2]) / 2;
        var answers = ran.Sum(pair => pair.Detail.Labelled + (pair.Detail.NotIts ?? 0) + pair.Detail.Unreadable.Values.Sum());
        var digits = ran.Sum(pair => pair.Detail.Unreadable.GetValueOrDefault(NewsInstruction.DigitInTheReason));
        var month = ran[0].Detail.MonthCost;

        return new TriggerLine(
            "news labeller",
            nights,
            NewsLabelling.SettlingNights,
            FormattableString.Invariant($"night(s) the news labeller ran, against the twenty its time limit, its month limit and the share of answers refused for a digit are settled from: {EquityBrief.Web.Marks.Figures.Duration(median * 60)} a run at the median, {Core.Spending.SpendVerdict.Money(month)} this month, {digits} of {answers} answer(s) refused for a digit"));
    }

    static double? Minutes(string startedAt, string endedAt) =>
        DateTimeOffset.TryParse(startedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var started)
            && DateTimeOffset.TryParse(endedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var ended)
            ? (ended - started).TotalMinutes
            : null;
}
