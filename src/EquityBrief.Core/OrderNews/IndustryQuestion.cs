using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// What the model answered of one story: yes, no or cannot tell, when the event happened, its kind, whom it harms and the number of
// the sentence that states it.
public sealed record IndustryAnswer(string Answer, string When, string Kind, string Reach, int Sentence);

// The second fixed question of the read before a buy, about an industry and not about a company, in four looks. The first is put to
// each story once, whichever stocks it reached: does it report an event that has just happened and harms a whole industry, or a
// place or a supply its companies depend on? The second is put to each yes once, over its title and the sentence it rests on alone:
// what does that sentence itself state? One that states a trend, a plan, an opinion or a move in shares is no event, whatever the
// story around it told. The third is put to each event once for each company with an order, its name and its industry given, since
// what a company depends on is not in the story: does that event harm it? The fourth is put to each that does where an event holds
// the stock already: does it tell of that event again, that it has got worse, or of another? None of them names a price or an order.
// see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
public static class IndustryQuestion
{
    // How a story's looks are named in the store.
    public const string EventLook = "event";

    public const string StatesLook = "states";

    public const string CompanyLook = "company";

    public const string SinceLook = "since";

    // The most of a story the first look is sent, ending on a whole sentence: what happened stands in its opening.
    public const int StoryCharacters = 2500;

    public static IReadOnlyList<string> Kinds { get; } =
        ["war or attack", "law or rule", "tax or tariff", "disaster or weather", "disease", "outage or strike", "supply or its price", "a rival's move", "demand", "other", "none"];

    public const string OneCompany = "one company";

    public const string AnIndustry = "an industry";

    public const string PlaceOrSupply = "a place or a supply";

    public const string WholeMarket = "the whole market";

    public const string Nobody = "nobody";

    public static IReadOnlyList<string> Reaches { get; } = [OneCompany, AnIndustry, PlaceOrSupply, WholeMarket, Nobody];

    public const string SinceTheNewsWasRead = "since the news was last read";

    // When the event a story tells of happened, a warning, a threat, a proposal, a plan or a debate being of one that may.
    public static IReadOnlyList<string> Whens { get; } = [SinceTheNewsWasRead, "earlier", "it may happen", "nothing happened"];

    public static string EventInstruction { get; } =
        "You read one news story. The news is read once each trading morning, before the stock market opens, and this story came out after it was last read. " +
        "Its first two lines say when the news was last read and when the story came out. " +
        "Every sentence after them opens on its number in square brackets, and [0] is the title.\n\n" +
        "Answer one question: does this story report an event that has happened since the news was last read and that harms the business of a whole industry, or a place or a supply that the companies of an industry depend on?\n\n" +
        "Answer with a JSON object holding exactly five fields, in this order and nothing else.\n" +
        "\"sentence\" is the number of the one sentence that itself states the event, or 0 where the title alone states it or there is none.\n" +
        "\"when\" is when that event happened: " + string.Join("; ", Whens) + ". A warning, a threat, a proposal, a plan or a debate is of something that may happen.\n" +
        "\"kind\" is one of: " + string.Join("; ", Kinds) + ".\n" +
        "\"reach\" is whom the event harms: " + string.Join("; ", Reaches) + ".\n" +
        "\"answer\" is one of: yes, no, cannot tell.\n\n" +
        "Answer yes only where one sentence states something that has been done or has happened since the news was last read, such as a military strike, an attack, a law passed, a tariff put in force, a ban, a walkout, a storm, an outbreak or a supply cut off, and it harms the companies of an industry as a group. " +
        "A report that the shares of an industry fell because of such an event is a yes.\n" +
        "Answer no where the text is an opinion, a forecast, an outlook, a study, a list of stocks or advice to investors; " +
        "where it weighs what some news could mean for one stock, a few stocks or funds; " +
        "where it is a warning, a threat, a proposal, a plan, a talk or an inquiry and nothing has been done yet; " +
        "where shares or prices moved and no event is named as the cause; " +
        "where the event concerns one company or a few, such as results, a deal, a product, a fine, a lawsuit or a rating; " +
        "where it is good or ordinary news of an industry, or a trend or a shortage that has gone on for weeks; " +
        "where it harms the whole market or the whole economy and no industry more than others, such as interest rates or the news of a fall in all shares; " +
        "or where the event is older and the story only looks back on it.\n" +
        "Answer cannot tell where the text does not say enough.";

    public const string AnEvent = "an event";

    // What the sentence a yes rests on can state.
    public static IReadOnlyList<string> States { get; } =
        [AnEvent, "a plan, a threat or a proposal", "a trend or a lasting state", "a move in shares or prices alone", "an opinion, a forecast or a count"];

    public static string StatesInstruction { get; } =
        "You read the title of a news story and one sentence of it.\n\n" +
        "Say what that sentence itself states, with a JSON object holding one field, \"states\", which is one of: " + string.Join("; ", States) + ".\n" +
        "Say an event only where the sentence states something that was done or that happened at one time, such as an attack, an order given, a law signed, a tariff or a sanction imposed, a ban, a walkout, a storm, an outbreak or a supply cut off.\n" +
        "Say a trend or a lasting state where it states what has gone on for weeks or is going on, such as a shortage, rising costs, a change in what people buy, a contest between companies or a tension that builds.\n" +
        "Say a move in shares or prices alone where it states that shares, an index or a price rose or fell and no event of the kinds above is named as the cause.\n" +
        "Say a plan where it states what someone wants, warns of, faces or is about to do.";

    // Asked for so that harm to them is not put down as harm to the company's industry, a place or a supply, and holds nothing.
    public const string ItsCustomers = "its customers";

    public static IReadOnlyList<string> Harms { get; } = ["its industry", "a place it depends on", "a supply it depends on", ItsCustomers, "not hurt"];

    // The most the look at a company may write of what it sells.
    public const int BusinessCharacters = 80;

    public static string CompanyInstruction { get; } =
        "You are given one event from the news, by the story's title and the sentence that says what happened, and one listed company with the heading its industry stands under.\n\n" +
        "A heading can hold several kinds of business, such as hotels beside cruise lines, so judge this company by its own business and not by the heading.\n\n" +
        "Answer one question: does the event do direct harm to the kind of business this company runs, or to a place, a supply or customers that business depends on?\n\n" +
        "Answer with a JSON object holding exactly three fields, in this order and nothing else.\n" +
        "\"business\" is what this company itself sells and where, in at most ten words.\n" +
        "\"how\" is what the event harms of it: " + string.Join("; ", Harms) + ".\n" +
        "\"answer\" is one of: yes, no, cannot tell.\n\n" +
        "Answer yes only where something has been done or has happened and its harm to that business is large, plain and takes one step to explain, such as fighting or a storm in the waters its ships sail, a ban or a tariff on what it sells, or a supply it buys cut off. " +
        "Where the title or the sentence says that shares of that same kind of business fell because of the event, the answer is yes.\n" +
        "Answer no where nothing has been done yet, as with a warning, a demand or a plan; where shares or prices moved and no event is named; " +
        "where the event harms another kind of business and not this one, or only a small part of this one; where it takes more than one step to explain; where it harms every company alike; or where this company gains from it. " +
        "Answer cannot tell where you do not know what the company does.";

    public static string SinceInstruction { get; } =
        "You are given an event that is known already, by the title of the story that told of it, the sentence that says what happened and the time it came out, and a later story, by its title, one of its sentences and its time.\n\n" +
        "Answer one question: what does the later story say beside the event that is known?\n\n" +
        "Answer with a JSON object holding one field, \"answer\", which is one of: " + string.Join(", ", IndustryRule.Told) + ".\n" +
        "Answer same where it tells of the same event again, of what people say about it, of how shares moved on it, or that it has eased or ended. " +
        "Answer worse where something new has happened that makes that event worse, such as a further attack, a wider ban or a longer closure. " +
        "Answer another where it tells of a different event.";

    public static JsonObject EventSchema() => OrderNewsQuestion.Object(
        ("sentence", new JsonObject { ["type"] = "integer", ["minimum"] = 0 }),
        ("when", OrderNewsQuestion.Listed(Whens)),
        ("kind", OrderNewsQuestion.Listed(Kinds)),
        ("reach", OrderNewsQuestion.Listed(Reaches)),
        ("answer", OrderNewsQuestion.Listed(OrderNewsQuestion.Answers)));

    public static JsonObject StatesSchema() => OrderNewsQuestion.Object(("states", OrderNewsQuestion.Listed(States)));

    public static JsonObject CompanySchema() => OrderNewsQuestion.Object(
        ("business", new JsonObject { ["type"] = "string", ["maxLength"] = BusinessCharacters }),
        ("how", OrderNewsQuestion.Listed(Harms)),
        ("answer", OrderNewsQuestion.Listed(OrderNewsQuestion.Answers)));

    public static JsonObject SinceSchema() => OrderNewsQuestion.Object(("answer", OrderNewsQuestion.Listed(IndustryRule.Told)));

    // The times and the story in numbered sentences as it was written: it is asked of an event and of no company, so no name comes
    // out of it.
    public static (IReadOnlyList<string> Written, string Text) EventText(string title, string text, DateTimeOffset read, DateTimeOffset at)
    {
        var written = OrderNewsText.Written(title, text, StoryCharacters);

        return (
            written,
            "The news was last read at " + When(read) + ".\nThis story came out at " + When(at) + ".\n\n" + string.Join('\n', written.Select((sentence, number) => FormattableString.Invariant($"[{number}] {sentence}"))));
    }

    // An instant as the looks are told it, in New York's time.
    static string When(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates)).ToString("h:mm tt 'on' dddd d MMMM yyyy", CultureInfo.InvariantCulture);

    public static string StatesText(string title, string sentence) => Event(title, sentence);

    public static string CompanyText(string title, string sentence, string company, string industry) =>
        Event(title, sentence) + "\n\nCompany: " + company + "\nIndustry: " + industry;

    public static string SinceText(string title, string sentence, DateTimeOffset at, string laterTitle, string laterSentence, DateTimeOffset laterAt) =>
        "The event known already, told at " + When(at) + ":\n" + Event(title, sentence) + "\n\nThe later story, told at " + When(laterAt) + ":\n" + Event(laterTitle, laterSentence);

    static string Event(string title, string sentence) =>
        "Title: " + title + (sentence.Length == 0 || string.Equals(sentence, title, StringComparison.Ordinal) ? string.Empty : "\nSentence: " + sentence);

    // The hash of everything that decides what a look is sent and how its answer is read, which every answer is kept under, so an
    // answer to another wording is never taken for one to this. The first look is told when the news was last read, so an answer of
    // what had happened since one morning is none to what has since the next.
    public static string HashOf(string look, DateTimeOffset read) => look switch
    {
        EventLook => Hash(EventInstruction, EventSchema(), FormattableString.Invariant($"{OrderNewsText.Version} {StoryCharacters} {OrderNewsText.SentenceCharacters} {read.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}")),
        StatesLook => StatesHash,
        CompanyLook => CompanyHash,
        SinceLook => SinceHash,
        _ => throw new ArgumentException($"No look at a story is named '{look}'.", nameof(look)),
    };

    static readonly string StatesHash = Hash(StatesInstruction, StatesSchema(), string.Empty);

    static readonly string CompanyHash = Hash(CompanyInstruction, CompanySchema(), "holds nothing: " + ItsCustomers);

    static readonly string SinceHash = Hash(SinceInstruction, SinceSchema(), string.Empty);

    static string Hash(string instruction, JsonObject schema, string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', instruction, schema.ToJsonString(), text))));

    // The first look's answer read by code over a text of so many sentences, or why it could not be. A yes to an event that is older
    // or has not happened, that names no kind or a sentence the text does not hold, or whose reach is no industry's, is no yes.
    public static (IndustryAnswer? Answer, string? Cause) ReadEvent(string? content, string? finish, int sentences)
    {
        if (OrderNewsQuestion.Parsed(content, finish) is not ({ } read, null))
        {
            return (null, OrderNewsQuestion.Parsed(content, finish).Cause);
        }

        var (answer, when, kind, reach, sentence) =
            (OrderNewsQuestion.Word(read, "answer"), OrderNewsQuestion.Word(read, "when"), OrderNewsQuestion.Word(read, "kind"), OrderNewsQuestion.Word(read, "reach"), OrderNewsQuestion.Whole(read, "sentence"));

        if (answer is null || !OrderNewsQuestion.Answers.Contains(answer, StringComparer.Ordinal)
            || when is null || !Whens.Contains(when, StringComparer.Ordinal)
            || kind is null || !Kinds.Contains(kind, StringComparer.Ordinal)
            || reach is null || !Reaches.Contains(reach, StringComparer.Ordinal)
            || sentence is not { } at)
        {
            return (null, OrderNewsQuestion.OutsideTheList);
        }

        var stands = answer != OrderNewsQuestion.Yes || (when == SinceTheNewsWasRead && reach is AnIndustry or PlaceOrSupply && kind != OrderNewsKinds.None && at >= 0 && at < sentences);

        return (new IndustryAnswer(stands ? answer : OrderNewsQuestion.CannotTell, when, kind, reach, at), null);
    }

    // What the sentence a yes rests on states, or why it could not be read.
    public static (string? Answer, string? Cause) ReadStates(string? content, string? finish) => OneOf(content, finish, "states", States);

    // The look at a company's answer and what of it the event harms, or why it could not be read. A yes that says it is not hurt, or
    // that its customers alone are, is no yes.
    public static (string? Answer, string? How, string? Cause) ReadCompany(string? content, string? finish)
    {
        if (OrderNewsQuestion.Parsed(content, finish) is not ({ } read, null))
        {
            return (null, null, OrderNewsQuestion.Parsed(content, finish).Cause);
        }

        var (answer, how) = (OrderNewsQuestion.Word(read, "answer"), OrderNewsQuestion.Word(read, "how"));

        return answer is null || !OrderNewsQuestion.Answers.Contains(answer, StringComparer.Ordinal) || how is null || !Harms.Contains(how, StringComparer.Ordinal)
            ? (null, null, OrderNewsQuestion.OutsideTheList)
            : (answer == OrderNewsQuestion.Yes && (how == ItsCustomers || how == Harms[^1]) ? OrderNewsQuestion.CannotTell : answer, how, null);
    }

    public static (string? Answer, string? Cause) ReadSince(string? content, string? finish) => OneOf(content, finish, "answer", IndustryRule.Told);

    // An answer of one field, one of a list.
    static (string? Answer, string? Cause) OneOf(string? content, string? finish, string field, IReadOnlyList<string> list)
    {
        if (OrderNewsQuestion.Parsed(content, finish) is not ({ } read, null))
        {
            return (null, OrderNewsQuestion.Parsed(content, finish).Cause);
        }

        return OrderNewsQuestion.Word(read, field) is { } answer && list.Contains(answer, StringComparer.Ordinal) ? (answer, null) : (null, OrderNewsQuestion.OutsideTheList);
    }
}
