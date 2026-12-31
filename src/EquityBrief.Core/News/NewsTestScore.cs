namespace EquityBrief.Core.News;

// A story marked by hand before any answer was seen: whose news it is, every kind and direction that would be right of it, whether it
// is real bad news for the company, the words a read before a buy called bad, and what a page drew of it before.
// see: A change of the news question or its model goes live only after the marked stories are read again
public sealed record TestedStory(
    string Ticker,
    string Company,
    string Title,
    string Text,
    string Drawn,
    string Its,
    IReadOnlyList<string> Kinds,
    IReadOnlyList<string> Directions,
    bool BadNews,
    string? BadWords,
    string? BeforeKind,
    string? BeforeDirection)
{
    // How a story came into the test: at random from every stored story, at random from the analysts' alone, because a read before a buy
    // called it bad news, and because the operator marked it as the wrong one for its stock.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public const string AtRandom = "random";
    public const string OfAnAnalyst = "analyst";
    public const string Held = "held";
    public const string Marked = "marked";

    // What the hand says of whose news it is, the last where either answer is right.
    public const string Yes = "yes";
    public const string No = "no";
    public const string Either = "either";
}

// What the question and the code came to of one: whether it is the company's news, its label where it holds one, and whether the
// model's answer could be read.
public sealed record TestedReading(bool Own, string? Kind, string? Direction, bool Read = true);

// One story the reading got wrong, and in what.
public sealed record WrongReading(string Ticker, string Title, string Drawn, string What, string? Kind, string? Direction);

// The marked stories' readings held against their marks. The lines are counted over the stories drawn at random and the ones the
// operator marked, since the others were chosen for what they say; the real bad news over all of them.
// see: A change of the news question or its model goes live only after the marked stories are read again
public static class NewsTestScore
{
    public const string WrongCompany = "about another company";
    public const string WrongLabel = "says what its story does not";
    public const string LeftOut = "the company's own and left out";
    public const string BadNewsMissed = "real bad news missed";

    const string Negative = "negative";

    public static (NewsTestResult Result, IReadOnlyList<WrongReading> Wrong) Of(IReadOnlyList<(TestedStory Story, TestedReading Reading)> read, DateTimeOffset at)
    {
        var lines = read.Where(one => one.Story.Drawn is TestedStory.AtRandom or TestedStory.Marked).ToArray();
        var before = lines.Where(one => one.Story.BeforeKind is not null).Select(one => Judged(one.Story, one.Story.BeforeKind, one.Story.BeforeDirection)).ToArray();
        var shown = lines.Where(one => one.Reading is { Own: true, Read: true }).ToArray();
        var now = shown.Select(one => Judged(one.Story, one.Reading.Kind, one.Reading.Direction)).ToArray();
        var leftOut = lines.Where(one => one is { Story: { Its: TestedStory.Yes, BeforeKind: not null }, Reading: { Own: false } }).ToArray();
        var bad = read.Where(one => one.Story.BadNews).ToArray();
        var missed = bad.Where(one => !CaughtNow(one.Story, one.Reading)).ToArray();

        var wrong = shown.Zip(now, (one, judged) => (one.Story, one.Reading, What: judged))
            .Where(one => one.What is not null)
            .Concat(leftOut.Select(one => (one.Story, one.Reading, What: (string?)LeftOut)))
            .Concat(missed.Select(one => (one.Story, one.Reading, What: (string?)BadNewsMissed)))
            .Select(one => new WrongReading(one.Story.Ticker, one.Story.Title, one.Story.Drawn, one.What!, one.Reading.Kind, one.Reading.Direction))
            .ToArray();

        return (new NewsTestResult(
            at,
            lines.Count(one => one.Story.Drawn == TestedStory.AtRandom),
            lines.Count(one => one.Story.Drawn == TestedStory.Marked),
            before.Length,
            now.Length,
            before.Count(judged => judged == WrongCompany),
            now.Count(judged => judged == WrongCompany),
            before.Count(judged => judged == WrongLabel),
            now.Count(judged => judged == WrongLabel),
            leftOut.Length,
            bad.Length,
            bad.Count(one => !CaughtBefore(one.Story)),
            missed.Length,
            missed.Count(one => CaughtBefore(one.Story)),
            read.Count(one => !one.Reading.Read)), wrong);
    }

    // What is wrong with one line, none where it is right: another company's story whatever it says, and one of the company's own whose
    // kind or direction is none of those the hand found right.
    static string? Judged(TestedStory story, string? kind, string? direction) =>
        story.Its == TestedStory.No ? WrongCompany
        : kind is null || direction is null || !story.Kinds.Contains(KindOf(kind), StringComparer.Ordinal) || !story.Directions.Contains(direction, StringComparer.Ordinal) ? WrongLabel
        : null;

    // A rating and a price target are one kind in the marks, and which of the two was changed is the label's own.
    static string KindOf(string kind) => NewsInstruction.KeyOf(kind) is NewsInstruction.Rating or NewsInstruction.Target ? NewsInstruction.Analyst : NewsInstruction.KeyOf(kind);

    static bool CaughtBefore(TestedStory story) => story.BeforeDirection == Negative;

    // Real bad news is told of where its line is drawn and calls it bad. A story read before a buy holds the buy where it is the
    // company's, and one whose answer could not be read holds it as well.
    static bool CaughtNow(TestedStory story, TestedReading reading) =>
        story.Drawn == TestedStory.Held ? reading.Own || !reading.Read : reading is { Own: true, Read: true, Direction: Negative };
}
