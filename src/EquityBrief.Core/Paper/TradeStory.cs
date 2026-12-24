using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EquityBrief.Core.Families;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Releases;

namespace EquityBrief.Core.Paper;

// One sentence of a finished trade's account and the numbers of the facts it rests on.
public sealed record TradeStorySentence(string Text, IReadOnlyList<int> Facts);

// A finished trade's account in words: what happened, and why it went the way it did.
public sealed record TradeStoryWords(IReadOnlyList<TradeStorySentence> Happened, IReadOnlyList<TradeStorySentence> Why)
{
    public IEnumerable<TradeStorySentence> All => Happened.Concat(Why);
}

// What an answer was read into: its words, or the cause it was refused for with each thing refused, as a retry names them.
public sealed record TradeStoryRead(TradeStoryWords? Words, string? Cause, IReadOnlyList<string> Refused);

// A finished trade's account as the local run stored it: its words or why none could be written, the facts they were held to, and
// when and by which model.
public sealed record StoredTradeStory(IReadOnlyList<string> Facts, TradeStoryWords? Words, string? Cause, int Tries, string Model, DateTimeOffset WrittenAt)
{
    // The one a trade's page draws of its tellings, the newest first: the newest, but for a trade whose first stays until its
    // second has passed, which draws the newest that was written.
    public static StoredTradeStory? Drawn(IReadOnlyList<StoredTradeStory> tellings, bool keepsUntilWritten) =>
        (keepsUntilWritten ? tellings.FirstOrDefault(one => one.Words is not null) : null) ?? tellings.FirstOrDefault();
}

// One stored account and the trade it tells: which telling it is, and whether it is the one its page draws.
public sealed record StoredAccount(string Index, string Who, string Ticker, DateOnly Listed, int Telling, StoredTradeStory Story, bool IsDrawn);

// What a finished trade's account is told from beside the trade itself: its strategy by the word the store keeps, its index's
// name with the closes of the fund holding it, its sector with the closes of that sector's fund, the days the company reported
// results while it was held, and how many news stories named it, none where the store kept them for only a part of the trade.
public sealed record TradeStorySource(
    TradeReplay Replay,
    string Family,
    string IndexName,
    IReadOnlyDictionary<DateOnly, decimal> IndexFund,
    string? Sector,
    IReadOnlyDictionary<DateOnly, decimal> SectorFund,
    IReadOnlyList<ComingReport> Reports,
    int? Stories);

// The numbered facts code hands the local model for a finished trade's account, and nothing the model writes. Every price, date
// and move the account may state stands in one of them. None states shares or money in an account, so the words are true whatever
// account size the page draws.
// see: A finished trade's account is written by the local model from figures code supplies
public static class TradeStoryFacts
{
    public static IReadOnlyList<string> Of(TradeStorySource source)
    {
        var (state, days) = (source.Replay.State, source.Replay.Days);
        var (bought, sold, paid, at) = (state.BoughtOn!.Value, state.On!.Value, state.Paid!.Value, source.Replay.RestAt);
        ReplayDay[] held = [.. days.Where(day => day.Part == ReplayDay.Held)];
        var facts = new List<string>
        {
            (source.Family == StrategyNames.Partner ? ByStatistics : $"{Named(source.Family)} is {Kind(source.Family)}. It") + $" picked {state.Ticker} on the night of {Day(state.Listed)}",
            $"It bought {state.Ticker} on {Day(bought)} at {Dollars(paid)}{(held[0].Events.Any(one => one.StartsWith("Bought at the open", StringComparison.Ordinal)) ? ", at the open" : ", the price its order named")}",
        };

        if (held[0].Stop is { } stop)
        {
            facts.Add($"Its stop was set at {Dollars(stop)}, {Apart(stop, paid)} what it paid"
                + (state.TakeProfit is { } target ? $", and its take-profit at {Dollars(target)}, {Apart(target, paid)} what it paid" : string.Empty));
        }
        else if (state.TakeProfit is { } alone)
        {
            facts.Add($"Its take-profit was set at {Dollars(alone)}, {Apart(alone, paid)} what it paid, and it had no stop");
        }

        if (held[^1].Stop is { } last && held[0].Stop is { } first && last > first)
        {
            facts.Add($"Its stop had been raised to {Dollars(last)} by {Day(sold)}, {Apart(last, paid)} what it paid");
        }

        // A day counts once its close was one the trade was held through: the day it sold is a close only where it sold at it.
        var soldAtItsClose = held[^1].Events.Any(one => one.StartsWith("Sold ", StringComparison.Ordinal) && one.Contains("at the close", StringComparison.Ordinal));
        ReplayDay[] closes = [.. held.Where(day => day.Prices.Day != sold || soldAtItsClose)];

        if (closes.Length > 1)
        {
            var (high, low) = (closes.MaxBy(day => day.Prices.Close)!, closes.MinBy(day => day.Prices.Close)!);

            facts.Add($"Its highest close was {Dollars(high.Prices.Close)} on {Day(high.Prices.Day)}, {Apart(high.Prices.Close, paid)} what it paid, and its lowest {Dollars(low.Prices.Close)} on {Day(low.Prices.Day)}, {Apart(low.Prices.Close, paid)} what it paid");

            // The day it was bought moved from the close before the buy, a move the trade did not hold through.
            // see: A trade's largest day leaves out the day it was bought and a fund beside it says it starts one close earlier
            if (Furthest(days, closes[1..], state.SoldAt < paid) is { } move)
            {
                facts.Add($"Its largest {(move.Share < 0 ? "fall" : "rise")} in one day was on {Day(move.On)}, when it {Moved(move.Share)} to close at {Dollars(move.Close)}"
                    + Beside(source, move.On));
            }
        }

        if (source.Replay is { Decided: { } decided, DecidedAt: { } close })
        {
            var on = held.First(day => day.Prices.Day == decided);
            var under = on.Stop is { } standing && close < standing;

            facts.Add($"On {Day(decided)} it closed at {Dollars(close)}, {(under ? "below its " + TradeReplays.StopName(state, on.Stop!.Value) : "at or above its take-profit")} of {Dollars((under ? on.Stop : on.TakeProfit)!.Value)}, {MadeItSell}");
        }
        else if (source.Replay.Parts.Count > 0 && TradeReplays.RestReason(state) is { } rest)
        {
            facts.Add(MadeTheRestSell + rest);
        }
        else if (state.SoldOn is { } why)
        {
            facts.Add($"It sold {why}, {MadeItSell}");
        }

        foreach (var part in source.Replay.Parts)
        {
            facts.Add($"It sold {part.Share} of {state.Ticker} on {Day(part.On)} at {Dollars(part.Price)}, {Apart(part.Price, paid)} what it paid, {TradeReplays.PartSoldAt(state)}");
        }

        facts.Add($"It sold {(source.Replay.Parts.Count > 0 ? "the rest of " : string.Empty)}{state.Ticker} on {Day(sold)} at {Dollars(at)}{(soldAtItsClose ? ", at the close" : held[^1].Events.Any(one => one.StartsWith("Sold ", StringComparison.Ordinal) && one.Contains("at the open", StringComparison.Ordinal)) ? ", at the open" : string.Empty)}, {Apart(at, paid)} what it paid, after {TradeWords.Held(state, sold)}");

        if (Over(source.IndexFund, days, bought, sold) is { } index)
        {
            facts.Add($"A fund holding the {source.IndexName} {Moved(index)} in the same days{FromTheCloseBefore}");
        }

        if (source.Sector is { } sector && Over(source.SectorFund, days, bought, sold) is { } sectorMoved)
        {
            facts.Add($"A fund holding the {sector} sector {Moved(sectorMoved)} in the same days{FromTheCloseBefore}");
        }

        facts.Add(source.Reports.Count == 0
            ? $"{state.Ticker} reported no results while it was held"
            : $"{state.Ticker} reported results on {string.Join(" and ", source.Reports.Select(one => Day(one.On) + (one.Timing == "before" ? ", before the open" : one.Timing == "after" ? ", after the close" : string.Empty)))}, while it was held");

        if (source.Stories is { } stories)
        {
            facts.Add(stories == 0
                ? $"No news story naming {state.Ticker} was stored while it was held"
                : $"{stories.ToString("#,0", CultureInfo.InvariantCulture)} news {(stories == 1 ? "story" : "stories")} naming {state.Ticker} {(stories == 1 ? "was" : "were")} stored while it was held");
        }

        return facts;
    }

    // Whether the facts an account was written from name the day of the buy as the trade's largest day, a move that starts at the
    // close before the buy.
    // see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first
    public static bool NameTheBuyDay(IReadOnlyList<string> facts, DateOnly bought) =>
        facts.Any(fact => fact.StartsWith($"Its largest rise in one day was on {Day(bought)},", StringComparison.Ordinal) || fact.StartsWith($"Its largest fall in one day was on {Day(bought)},", StringComparison.Ordinal));

    // The two accounts written once more on the operator's word, each by its trade: one named another stock, and one gave another
    // reason for its sale than its page. No rule finds them, so no other stored account is written again or leaves its page.
    // see: An account naming another stock or giving another reason than its page is refused
    static readonly (string Index, string Who, string Ticker, DateOnly Listed)[] AskedAgain =
    [
        ("MID", "Short-term dip on the S&P 400", "NTNX", new DateOnly(2026, 11, 2)),
        ("GSPC", "Getting stronger as a business on the S&P 500", "AES", new DateOnly(2026, 11, 4)),
    ];

    // Whether a trade's first account is one of the two, which stays on its page until its second has passed.
    public static bool IsAskedAgain(string index, string who, string ticker, DateOnly listed) => AskedAgain.Contains((index, who, ticker, listed));

    // What a fact ends on where it says why a trade sold, which is the one cause an account may give.
    public const string MadeItSell = "which is what made it sell";

    // What a fact opens on where it says why the rest of a trade sold in parts did.
    public const string MadeTheRestSell = "What made the rest of it sell was ";

    // Where a fund's move beside a trade's is counted from, one close before the day the trade was bought.
    const string FromTheCloseBefore = ", counted from the close before it was bought";

    // A strategy as a sentence opens with it, and the picker by what it is.
    static string Named(string family) => family.Length == 0 ? "The AI stock picker" : StrategyNames.Of(family);

    // Its own name ends on "no AI", which beside "picked" reads as nothing having picked the stock.
    const string ByStatistics = "A strategy choosing by statistics alone";

    // What each strategy is, in plain words holding no figure.
    static string Kind(string family) => family switch
    {
        SetupFamilies.Pullback => "a strategy that buys a stock in an uptrend that has dipped back to a price it bounced from before",
        BreakoutRule.Name => "a strategy that buys a stock closing at a new high on heavy trading after a quiet stretch",
        DriftRule.Name => "a strategy that buys a stock that jumped after its results beat what was expected",
        DipRule.Name => "a strategy that buys a short, sharp drop in a stock that is in an uptrend",
        ImprovingRule.Name => "a strategy that buys a company whose results are getting stronger",
        HeavyweightRule.Name => "a strategy that holds the largest companies of the sectors that are leading the index",
        QualityRule.Name => "a strategy that holds profitable companies trading at a fair price",
        _ => "an AI model that chooses among the night's stocks",
    };

    // The day a held trade moved furthest from one close to the next, down for a trade that lost and up for one that did not.
    static (DateOnly On, double Share, decimal Close)? Furthest(IReadOnlyList<ReplayDay> days, ReplayDay[] closes, bool lost)
    {
        (DateOnly On, double Share, decimal Close)? furthest = null;

        for (var at = 1; at < days.Count; at++)
        {
            if (!closes.Contains(days[at]) || days[at - 1].Prices.Close <= 0m)
            {
                continue;
            }

            var share = Statistic.FromRatio((days[at].Prices.Close / days[at - 1].Prices.Close) - 1m);

            if ((lost ? share < 0 : share > 0) && (furthest is not { } far || Math.Abs(share) > Math.Abs(far.Share)))
            {
                furthest = (days[at].Prices.Day, share, days[at].Prices.Close);
            }
        }

        return furthest;
    }

    static string Beside(TradeStorySource source, DateOnly on)
    {
        var index = OnDay(source.IndexFund, on) is { } one ? $"a fund holding the {source.IndexName} {Moved(one)}" : null;
        var sector = source.Sector is { } named && OnDay(source.SectorFund, on) is { } other ? $"one holding the {named} sector {Moved(other)}" : null;
        string[] both = [.. new[] { index, sector }.OfType<string>()];

        return both.Length == 0 ? string.Empty : ". That day " + string.Join(" and ", both);
    }

    static double? OnDay(IReadOnlyDictionary<DateOnly, decimal> closes, DateOnly on) =>
        closes.TryGetValue(on, out var close) && closes.Keys.Where(day => day < on).DefaultIfEmpty().Max() is var before && before != default && closes[before] > 0m
            ? Statistic.FromRatio((close / closes[before]) - 1m)
            : null;

    // What a fund moved by from the close before a trade was bought to the close of the day it sold, or to the close before a sale
    // at the open.
    public static double? Over(IReadOnlyDictionary<DateOnly, decimal> closes, IReadOnlyList<ReplayDay> days, DateOnly bought, DateOnly sold)
    {
        var atOpen = days.First(day => day.Prices.Day == sold).Events.Any(one => one.StartsWith("Sold ", StringComparison.Ordinal) && one.Contains("at the open", StringComparison.Ordinal));
        DateOnly[] before = [.. closes.Keys.Where(day => day < bought)];
        DateOnly[] through = [.. closes.Keys.Where(day => atOpen ? day < sold : day <= sold)];

        return before.Length == 0 || through.Length == 0 || closes[before.Max()] <= 0m || through.Max() < before.Max() ? null
            : Statistic.FromRatio((closes[through.Max()] / closes[before.Max()]) - 1m);
    }

    static string Moved(double share) => Percent(share) == "0.0%" ? "barely moved" : share < 0 ? $"fell {Percent(share)}" : $"rose {Percent(share)}";

    static string Apart(decimal price, decimal paid) =>
        Statistic.FromRatio((price / paid) - 1m) is var share && Percent(share) == "0.0%" ? "almost exactly" : Percent(share) + (share < 0 ? " below" : " above");

    static string Percent(double share) => (Math.Abs(share) * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    static string Dollars(decimal price) => "$" + price.ToString("#,##0.00", CultureInfo.InvariantCulture);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);
}

// The local model's ask for a finished trade's account, closed: the instruction it is given, the prompt a trade's facts make, the
// schema its answer is held to, and the reader of its answer, which holds every sentence to the facts it names. Its version is its
// own and stands on each row, so no change here moves the readings' pin.
// see: A finished trade's account is written by the local model from figures code supplies
// see: Every number in written prose must exist in the facts file
public static partial class TradeStoryPrompt
{
    // How many times a trade is asked again after an answer refused, each naming what the last was refused for.
    // see: A retry names each thing the check refused, and a section refused on its third retry is left out
    public const int Retries = 3;

    public const int AnswerTokens = 900;

    public const int MostHappened = 6;

    public const int MostWhy = 3;

    public const int LongestSentence = 320;

    public const string NoAccount = "no account of what happened and why";
    public const string TooLong = "more sentences than asked, or one too long";
    public const string NoFact = "a sentence naming no fact, or a fact not listed";
    public const string FigureNotHeld = "a figure the facts it names do not hold";
    public const string TheWrongWay = "a move said the wrong way";
    public const string GivesACause = "a cause no fact states";
    public const string AnotherStock = "another stock's name";
    public const string Unfit = "words the pages do not use";
    public const string StoredWording = "a date or a word as the store keeps it";

    // The causes read off the answer, each asked again with what it was refused for.
    public static IReadOnlyList<string> AnswerCauses { get; } =
    [
        ReleaseAnswers.Empty, ReleaseAnswers.CutOff, ReleaseAnswers.NotOneObject, NoAccount, TooLong, NoFact, FigureNotHeld, TheWrongWay, GivesACause, AnotherStock, AnotherReason, Unfit, StoredWording,
    ];

    public static IReadOnlyList<string> Causes { get; } = [.. AnswerCauses, ReleaseAnswers.RuntimeRefused, ReleaseAnswers.NotAnsweredInTime];

    public const string Instruction =
        "You tell an operator what happened in one finished stock trade, in plain words a newcomer understands. You are given "
        + "numbered facts and nothing else is known. Write \"happened\": four or five short sentences telling the trade in the "
        + "order it happened: what picked the stock and what kind of stock it buys, what it was bought at, the day it moved "
        + "furthest or how high or low it closed, any part it sold first, and what it was sold at with how far that was from "
        + "what it paid, copied from the sale's fact and never worked out by you. Call a highest or lowest close a close. Then "
        + "write \"why\": two short sentences, the first saying what made it sell and "
        + "the second how the index and its sector did in the same days. Every sentence names, in \"facts\", the numbers of the "
        + "facts it rests on, and no fact's number ever stands in the sentence itself. Copy every price, date and percentage "
        + "exactly as a fact you name writes it, and write no other number, in digits or in words. Say rose only where the fact "
        + "says rose or above, and fell only where it says fell or below. The facts give no cause for any move of a price, so "
        + "never say why a price moved: no because, no due to, no news behind it. Name no other company. Give no advice and no "
        + "opinion of the strategy. Reply with one JSON object and nothing else, shaped as {\"happened\": [{\"text\": \"a "
        + "sentence\", \"facts\": [1, 2]}], \"why\": [{\"text\": \"a sentence\", \"facts\": [6]}]}.";

    // The account's own pin: the first twelve hex characters of the SHA-256 of the instruction's bytes.
    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Instruction)))[..12];

    public static JsonObject Schema()
    {
        static JsonObject Sentences() => new()
        {
            ["type"] = "array",
            ["items"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["text"] = new JsonObject { ["type"] = "string" },
                    ["facts"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } },
                },
                ["required"] = new JsonArray("text", "facts"),
                ["additionalProperties"] = false,
            },
        };

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["happened"] = Sentences(), ["why"] = Sentences() },
            ["required"] = new JsonArray("happened", "why"),
            ["additionalProperties"] = false,
        };
    }

    // The prompt a trade's facts make, and after an answer refused what each thing refused was.
    public static string For(IReadOnlyList<string> facts, IReadOnlyList<string>? refused = null)
    {
        var text = new StringBuilder("The facts:\n");

        for (var at = 0; at < facts.Count; at++)
        {
            text.Append(CultureInfo.InvariantCulture, $"{at + 1}. {facts[at]}\n");
        }

        if (refused is { Count: > 0 })
        {
            text.Append("\nYour last answer was refused. Write the whole answer again without these faults:\n");

            foreach (var one in refused)
            {
                text.Append("- ").Append(one).Append('\n');
            }
        }

        return text.ToString();
    }

    // An answer read into its words, or the cause it cannot be with each thing refused: every sentence names a fact listed, states
    // no figure its facts do not hold, says no move the other way and no cause, names no other stock, gives no other reason for the
    // sale, and writes no date or word as the store keeps it.
    public static TradeStoryRead Read(string? content, string? finishReason, IReadOnlyList<string> facts, string ticker, IReadOnlyCollection<string> companies)
    {
        static TradeStoryRead No(string cause, string said) => new(null, cause, [said]);

        if (string.Equals(finishReason, ReleaseAnswers.BudgetReached, StringComparison.Ordinal))
        {
            return No(ReleaseAnswers.CutOff, "The answer ran past its length before it ended. Write fewer and shorter sentences.");
        }

        var text = (content ?? string.Empty).Trim();

        if (text.Length == 0)
        {
            return No(ReleaseAnswers.Empty, "The answer was empty.");
        }

        TradeStoryWords? words;

        try
        {
            using var document = JsonDocument.Parse(text);

            words = document.RootElement.ValueKind == JsonValueKind.Object
                && Sentences(document.RootElement, "happened") is { } happened
                && Sentences(document.RootElement, "why") is { } why
                ? new TradeStoryWords(happened, why)
                : null;
        }
        catch (JsonException)
        {
            return No(ReleaseAnswers.NotOneObject, "The answer was not one JSON object of the shape asked.");
        }

        if (words is null || words.Happened.Count == 0 || words.Why.Count == 0 || words.All.Any(one => one.Text.Length == 0))
        {
            return No(NoAccount, "The answer holds no sentence under \"happened\" or none under \"why\".");
        }

        if (words.Happened.Count > MostHappened || words.Why.Count > MostWhy || words.All.Any(one => one.Text.Length > LongestSentence))
        {
            return No(TooLong, "Write at most five sentences under \"happened\" and two under \"why\", each a short one.");
        }

        (string Cause, string Said)[] refused = [.. words.All.SelectMany(one => Refusals(one, facts, ticker, companies))];

        return refused.Length == 0 ? new(words, null, []) : new(null, refused[0].Cause, [.. refused.Select(one => one.Said)]);
    }

    static IReadOnlyList<TradeStorySentence>? Sentences(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var held) || held.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var sentences = new List<TradeStorySentence>();

        foreach (var one in held.EnumerateArray())
        {
            if (one.ValueKind != JsonValueKind.Object
                || !one.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String
                || !one.TryGetProperty("facts", out var cited) || cited.ValueKind != JsonValueKind.Array
                || cited.EnumerateArray().Any(number => number.ValueKind != JsonValueKind.Number || !number.TryGetInt32(out _)))
            {
                return null;
            }

            int[] facts = [.. cited.EnumerateArray().Select(number => number.GetInt32()).Distinct().Order()];

            sentences.Add(new TradeStorySentence(Uncited(text.GetString()!.Trim(), facts), facts));
        }

        return sentences;
    }

    // A sentence without the numbers of the facts it names written again at its end, "at the open 2." or "its stop [4, 6].", or
    // straight after a figure, "rose 1.7% 6 and", which are its citation and no figure; a number that is none of them stays and is
    // refused.
    static string Uncited(string text, int[] facts)
    {
        bool Cited(Match match) => match.Groups["number"].Captures.All(one => int.TryParse(one.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && facts.Contains(number));

        var within = CitationWithin().Replace(text, match => Cited(match) ? string.Empty : match.Value);

        return Citation().Match(within) is { Success: true } last && Cited(last) ? within[..last.Index].TrimEnd('.') + "." : within;
    }

    // Everything one sentence is refused for, each with the words a retry names it by.
    static IEnumerable<(string Cause, string Said)> Refusals(TradeStorySentence sentence, IReadOnlyList<string> facts, string ticker, IReadOnlyCollection<string> companies)
    {
        if (sentence.Facts.Count == 0 || sentence.Facts.Any(number => number < 1 || number > facts.Count))
        {
            yield return (NoFact, $"\"{sentence.Text}\" names no fact, or one past the {facts.Count} listed.");

            yield break;
        }

        string[] cited = [.. sentence.Facts.Select(number => facts[number - 1])];
        var held = cited.SelectMany(Figures).ToArray();

        foreach (var figure in Figures(sentence.Text))
        {
            TradeStoryFigure[] same = [.. held.Where(one => one.Kind == figure.Kind && one.Value == figure.Value)];

            if (same.Length == 0)
            {
                yield return (FigureNotHeld, $"\"{sentence.Text}\" states {figure.Text}, which the facts it names do not hold.");
            }
            else if (figure.Up is { } up && same.All(one => one.Up is { } way && way != up))
            {
                yield return (TheWrongWay, $"\"{sentence.Text}\" says {figure.Text} the wrong way: the fact it names says the opposite.");
            }
        }

        // Why it sold is the one cause a fact states.
        if (CauseWord().Match(sentence.Text) is { Success: true } cause && !(Sale().IsMatch(sentence.Text[..cause.Index]) && cited.Any(fact => fact.Contains(TradeStoryFacts.MadeItSell, StringComparison.Ordinal))))
        {
            yield return (GivesACause, $"\"{sentence.Text}\" gives a cause with \"{cause.Value}\", and no fact states one.");
        }

        if (companies.FirstOrDefault(name => Loop.CasePrompt.Refusal(sentence.Text, NoTickers, [name]) == Loop.CasePrompt.HoldsName && !cited.Any(fact => fact.Contains(Loop.CasePrompt.Shorn(name), StringComparison.Ordinal))) is { } company)
        {
            yield return (AnotherStock, $"\"{sentence.Text}\" names {company}, which no fact does.");
        }

        if (Research.ClaimRules.UnfitWords(sentence.Text))
        {
            yield return (Unfit, $"\"{sentence.Text}\" carries an em dash or calls something candid. Write it plainly.");
        }

        // The page draws an account as it was checked and puts none of its words into the reader's, so a date, a time or a word the
        // page would have put is sent back here, read by the one reader the pages and the sweep read them by.
        // see: The build's own words are put into the reader's words from one list as a page is sent
        if (StoredWords.StoredForm(sentence.Text) is { Success: true } stored)
        {
            yield return (StoredWording, $"\"{sentence.Text}\" writes \"{stored.Value}\" as the store keeps it. Write a date as the facts write it, such as 16 Sep.");
        }

        if (StoredWords.Left(sentence.Text) is { } word)
        {
            yield return (StoredWording, $"\"{sentence.Text}\" says \"{word}\", a word the pages do not use. Use the facts' own words.");
        }

        foreach (var other in AnotherStockOrReason(sentence, facts, ticker))
        {
            yield return other;
        }
    }

    static readonly IReadOnlySet<string> NoTickers = new HashSet<string>(StringComparer.Ordinal);

    // A figure a sentence states: a date by its day and month, a price, a percentage or a count, with the way it is said to have
    // moved where a word beside it says so.
    public sealed record TradeStoryFigure(string Text, string Kind, decimal Value, bool? Up);

    // Every figure of a sentence or a fact, in the order they stand.
    public static IReadOnlyList<TradeStoryFigure> Figures(string text)
    {
        var plain = IndexName().Replace(text, match => new string(' ', match.Length));
        var found = new List<(int At, int End, string Text, string Kind, decimal Value)>();

        string Take(Regex pattern, Func<Match, (string Kind, decimal Value)> read) =>
            pattern.Replace(plain, match =>
            {
                var (kind, value) = read(match);

                found.Add((match.Index, match.Index + match.Length, match.Value, kind, value));

                return new string(' ', match.Length);
            });

        plain = Take(DayFirst(), match => ("date", DateOf(match.Groups["month"].Value, match.Groups["day"].Value)));
        plain = Take(MonthFirst(), match => ("date", DateOf(match.Groups["month"].Value, match.Groups["day"].Value)));
        plain = Take(Price(), match => ("price", NumberOf(match.Groups["figure"].Value)));
        plain = Take(Percentage(), match => ("percentage", NumberOf(match.Groups["figure"].Value)));
        plain = Take(Digits(), match => ("count", NumberOf(match.Value)));
        plain = Take(InWords(), match => ("count", Array.IndexOf(CountWords, match.Value.ToLowerInvariant()) + 2));
        found.Sort((one, other) => one.At.CompareTo(other.At));

        return [.. found.Select((figure, at) => new TradeStoryFigure(
            figure.Text,
            figure.Kind,
            figure.Value,
            figure.Kind == "percentage"
                ? Way(plain[(at == 0 ? 0 : found[at - 1].End)..figure.At], last: true) ?? Way(plain[figure.End..(at == found.Count - 1 ? plain.Length : found[at + 1].At)], last: false)
                : null))];
    }

    // Whether the words beside a figure say it rose or fell, the nearest of them; none where none does.
    static bool? Way(string words, bool last)
    {
        Match[] said = [.. Moving().Matches(words).Cast<Match>()];

        return said.Length == 0 ? null : (last ? said[^1] : said[0]).Groups["up"].Success;
    }

    static decimal NumberOf(string digits) => decimal.Parse(digits.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    static decimal DateOf(string month, string day) => ((Array.IndexOf(Months, month[..3].ToLowerInvariant()) + 1) * 100) + int.Parse(day, CultureInfo.InvariantCulture);

    static readonly string[] Months = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    // The counts a sentence may write in words, from two, each held to the facts as its digits are.
    static readonly string[] CountWords =
        ["two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty"];

    const string MonthName = "(?<month>jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)";

    const RegexOptions Plain = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    [GeneratedRegex(@"S&P \d{3}", Plain)]
    private static partial Regex IndexName();

    [GeneratedRegex(@"\b(?<day>\d{1,2})(?:st|nd|rd|th)?(?: of)? " + MonthName + @"\b(?:,? \d{4})?", Plain)]
    private static partial Regex DayFirst();

    [GeneratedRegex(@"\b" + MonthName + @" (?<day>\d{1,2})(?:st|nd|rd|th)?\b(?:,? \d{4})?", Plain)]
    private static partial Regex MonthFirst();

    [GeneratedRegex(@"\$\s?(?<figure>\d[\d,]*(?:\.\d+)?)", Plain)]
    private static partial Regex Price();

    [GeneratedRegex(@"(?<figure>\d[\d,]*(?:\.\d+)?)\s?(?:%|per ?cent\b)", Plain)]
    private static partial Regex Percentage();

    [GeneratedRegex(@"\d[\d,]*(?:\.\d+)?", Plain)]
    private static partial Regex Digits();

    [GeneratedRegex(@"\b(?:two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)\b", Plain)]
    private static partial Regex InWords();

    [GeneratedRegex(@"\b(?:(?<up>rose|risen|rising|rises?|gained|gains?|climbed|advanced|higher|above)|(?<down>fell|fallen|falling|falls?|lost|loss|dropped|drops?|declined?|slipped|lower|below))\b", Plain)]
    private static partial Regex Moving();

    [GeneratedRegex(@"\b(?:because|due to|driven by|caused by|thanks to|amid|owing to|as a result of|in response to|on (?:the )?news|on (?:fears|worries|concerns|hopes)|as investors|after investors|sentiment)\b", Plain)]
    private static partial Regex CauseWord();

    [GeneratedRegex(@"\b(?:sold|sale|sell|sells)\b", Plain)]
    private static partial Regex Sale();

    [GeneratedRegex(@"\s*[\[(]?(?<![\d$.,%])\b(?<number>\d{1,2})(?:(?:,\s*|\s+)(?<number>\d{1,2}))*[\])]?\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Citation();

    [GeneratedRegex(@"(?<=\$\d[\d,]*\.\d{2}|%|\b\d{1,2} (?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec))\s+[\[(]?(?<number>\d{1,2})(?:,\s*(?<number>\d{1,2}))*[\])]?(?=[,.;]?(?:\s|$))(?!\s+(?:trading|days?|news|stor))", RegexOptions.CultureInvariant)]
    private static partial Regex CitationWithin();

    [GeneratedRegex(@"\b[A-Z]{2,5}(?:\.[A-Z])?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Capitals();
}
