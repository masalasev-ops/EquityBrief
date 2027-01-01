using System.Globalization;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.News;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Time;

namespace EquityBrief.Core.OrderNews;

// A stretch of an order's news line: the page's own words, or a story's title, whose words are its writer's, with the address it
// leads to where one is on file.
public sealed record LinePart(string Text, string? Link = null, bool Title = false)
{
    // The story whose button stands here, which a page draws and no message holds: the one that marks it as the wrong story, or the
    // one that takes that back.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public string? Story { get; init; }

    public bool Marked { get; init; }
}

// The one line every order that could buy carries of its news, in the words every place says it in: what was read from which day,
// each reason it does not buy, and what else was found that stops nothing.
// see: An order buys only on a morning its news and filings and next results were read and nothing stops it
public static class OrderNewsWords
{
    public const string NotReadWords = "News not read, so not bought";

    public const string FellWithWords = "Fell with its industry or the market, no news of its own";

    public const string PickerWords = "It does not stop the AI stock picker";

    public const string RatingCutWords = "An analyst cut its rating";

    public const string TargetCutWords = "An analyst cut its price target";

    public const string NoFilerWords = "No SEC filings on file, so its news alone was read";

    public const string NoResultsWords = "No results date on file";

    // What a story opens on that would stop a buy by what is still to come.
    public const string NotSettledWords = "News not settled yet: ";

    // What the filing of a deal says under which a stock's company is being bought out, and how long it stops a buy.
    public const string BoughtOutWords = "Its company has agreed to be bought out";

    public const string WhileItStands = "It stops buys for as long as the deal stands";

    // What an order the operator held for the day opens their reason on.
    public const string OnYourWordWords = "Held back today on your word: ";

    // What bad news of a stock's company opens on: where it holds the order, with the first day it may buy again, and otherwise.
    public const string HeldBackWords = "Held back by the news until ";

    public const string BadCompanyWords = "Bad company news: ";

    // What it opens on where the stock had held its price since it by the first morning of the order, so it never held that order.
    public const string CompanyPassedWords = "Bad company news that stops no buy: ";

    // What news that hurts a stock's whole industry opens on, what an order says once it may buy again, and what one says whose
    // industry's news could not be read, by whether that news holds it already.
    public const string BadIndustryWords = "Bad industry news: ";

    public const string SettledWords = "The news has not got worse and the stock has settled";

    // The same where newer bad news of its industry came out that the stock had settled from already, and what a story of such an
    // event says on the morning it is found.
    // see: The industry's news is read from the previous morning's check on, and an event the stock has settled from holds nothing
    public const string SettledSinceWords = "The stock has traded a full session since the newest bad news and has settled";

    public const string IndustryPassedWords = "Industry news that stops no buy: ";

    public const string PassedWords = "The stock has traded a full session since and did not fall more than a typical day's move";

    public const string IndustryNotReadWords = "Its industry's news could not be read, so its company's news alone decides";

    public const string UnreadToday = "Its industry's news could not be read today";

    public const string StillHeldUnread = UnreadToday + ", so it stays held";

    // What the line's last sentence opens on, which tells of the index's fund and stops nothing.
    public const string MarketWords = "Market, for information only: ";

    public static IReadOnlyList<LinePart> Line(OrderMorning morning) => Joined(Sentences(morning, _ => string.Empty));

    // A day's line: its morning's answer with what the day's checks found since, each story found since with when it came out
    // beside the check that first saw the price, since a day's low does not say when it was reached. A story the operator marked is
    // left out of it and told as marked: in place of the line where it held the order, and after it otherwise.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    public static IReadOnlyList<LinePart> Line(OrderDayNews news, string ticker)
    {
        if (news.Marked.Count == 0)
        {
            return Joined(Sentences(news.Whole!, story => Since(news, story)));
        }

        var left = news.WithoutTheMarked();
        var held = news.Morning is { Stops: true, State: OrderMorning.HeldState };

        if (held && MarkedLine.InPlace(news, left.Morning!, ticker) is { } told)
        {
            return Joined(told);
        }

        var line = Sentences(left.Whole!, story => Since(left, story));

        return Joined(held
            ? [.. MarkedLine.Sentences(news), Say(MarkedLine.NoLongerCounts(ticker)), Say("The order is still held back"), .. line]
            : [.. line, .. MarkedLine.Sentences(news)]);
    }

    static IReadOnlyList<LinePart> Joined(IEnumerable<IReadOnlyList<LinePart>> said) =>
        [.. said.SelectMany((sentence, at) => at == 0 ? sentence : [new LinePart(". "), .. sentence])];

    static string Since(OrderDayNews news, StoryRead story) =>
        !news.FoundSince(story) ? string.Empty
        : story.At <= news.Morning!.At ? ", which the read at " + Time(news.Morning.At) + " did not find"
        : ", came out at " + Time(story.At) + (news.Seen is not { } seen || news.Morning.State == OrderMorning.HeldState ? string.Empty
            : story.At > seen.At ? ", after the buy"
            : "; " + ReachChecks.SeenBy(seen.Slot) + " first saw the price");

    static List<IReadOnlyList<LinePart>> Sentences(OrderMorning morning, Func<StoryRead, string> since)
    {
        var said = new List<IReadOnlyList<LinePart>>();

        said.Add(Say(morning.NotRead.Count == 0 ? "News read from " + Day(morning.From) : morning.Stops ? NotReadWords : "News not read"));

        if (morning.OnYourWord is { } word)
        {
            said.Add(Say(OnYourWordWords + word));
        }

        if (morning.BoughtOut is { } deal)
        {
            said.Add([new(BoughtOutWords, deal.Link), new(", " + Day(deal.On) + (deal.On.Year == morning.Day.Year ? string.Empty : deal.On.ToString(" yyyy", CultureInfo.InvariantCulture))), .. Picked(morning, deal), .. Added(since(deal))]);
            said.Add(Say(WhileItStands));
        }

        if (morning.Bad.Count > 0)
        {
            var longest = morning.Bad[0];
            var more = morning.Bad.Skip(1).Count(story => story.Fell is null);
            var added = since(longest);

            // What a check of the day finds after the open keeps no order of that day from buying, and nothing keeps the picker's.
            if (morning.Stops && added.Length == 0)
            {
                said.Add(Say(HeldBackWords + Day(OrderNewsDays.Step(morning.BadThrough!.Value, 1)) + Counted(longest)));
                said.Add(longest.Fell is null ? [.. Named(longest, opens: true)] : [Opens(longest), .. Named(longest)]);
            }
            else
            {
                said.Add([Opens(longest), .. Named(longest), .. Picked(morning, longest), .. Added(added)]);
                said.Add(Say("It stops buys to " + Day(morning.BadThrough!.Value) + Counted(longest)));
            }

            if (longest.Since is { } traded)
            {
                said.Add(Say(HowItTraded(longest, traded)));

                if (traded is { Held: true, Keeps: { } keeps })
                {
                    said.Add(Say(StopsForAll(keeps)));
                }
            }

            if (more > 0)
            {
                said.Add(Say(Count(more, "more bad story", "more bad stories")));
            }
        }
        else if (morning is { Freed.Count: 0, Past.Count: > 0 })
        {
            var newest = morning.Past[0];
            var what = newest.Fell is { } fell ? "Its shares' fall of " + Moves(fell) + " on its own news of " : "Bad company news of ";

            said.Add([
                new(what + Day(newest.On) + ", which stopped buys to " + Day(newest.Freed is { } freed ? OrderNewsDays.Step(freed, -1) : OrderNewsDays.Through(newest.CountsFrom)) + Counted(newest) + ": "),
                .. IsAFiling(newest) ? [Told(newest, opens: false)] : new LinePart[] { Titled(newest), new(", " + newest.Source), Pressed(newest) },
            ]);
        }

        if (morning.Waiting.Count > 0)
        {
            var longest = morning.Waiting[0];

            said.Add([new(NotSettledWords), .. Named(longest), .. Picked(morning, longest), .. Added(since(longest))]);
            said.Add(Say(longest.Why == OrderStoryRule.ItsFiling
                ? "It stops buys until its SEC filing is in, to " + Day(longest.Settled!.Value) + " at the latest"
                : "It stops buys until its shares have closed on " + Day(longest.Settled!.Value)));

            if (morning.Waiting.Count > 1)
            {
                said.Add(Say(Count(morning.Waiting.Count - 1, "more story not settled yet", "more stories not settled yet")));
            }
        }

        if (morning.Industry is { Holds: true, Event: { } hurts } industry)
        {
            said.Add([new(BadIndustryWords), .. Named(hurts), .. Added(since(hurts))]);

            // The AI stock picker's order is held by no news of an industry, so it is told of the story alone.
            if (morning.Stops)
            {
                said.Add(Say("It stops buys today" + ReadAgain(morning.Day, industry.ReadAgainOn)));
            }

            if (industry.NotRead is not null)
            {
                said.Add(Say(morning.Stops ? StillHeldUnread : UnreadToday));
            }
        }

        if (morning.ResultsStop)
        {
            said.Add(Say(Results(morning.Results!, morning.ResultsIn!.Value)));
        }

        if (morning.Industry is { BeforeOpen: { } moved })
        {
            said.Add(Say("Its shares were " + Stood(moved.Move) + " their last close at " + Time(moved.At) + ", before the open, which decides nothing"));
        }

        var again = Restarted(morning);

        // The bad news of its company it could buy again after, told beside whatever else still holds it, and named where it never held
        // the order, whose lines before have told of none.
        if (ItsPriceHeld(morning) is { } price && !(morning.Stops && morning.AgainFrom is not null))
        {
            said.Add([new(CompanyPassedWords), .. Named(morning.Freed.MaxBy(story => story.At)!)]);

            if (morning.Freed.Count > 1)
            {
                said.Add(Say(Count(morning.Freed.Count - 1, "more bad story", "more bad stories")));
            }

            said.Add(Say("The stock " + price));

            if (again is not null)
            {
                said.Add(Say(again));
            }
        }
        else if ((again ?? NoWorse(morning)) is { } restarts)
        {
            said.Add(Say(restarts));
        }

        var passed = again is null && morning.Industry is { Holds: false, Event: not null, Passed: { } on } && on == morning.Day;

        if (passed)
        {
            said.Add([new(IndustryPassedWords), .. Named(morning.Industry!.Event!)]);
            said.Add(Say(PassedWords));
        }

        if (again is null && morning is { Reasons.Count: 0, Past.Count: 0, Freed.Count: 0 })
        {
            said.Add(Say((passed ? "Nothing else bad found, read at " : "Nothing bad found, read at ") + Time(morning.At)));

            if (morning.FellWith is not null)
            {
                said.Add(Say(FellWithWords));
            }
        }

        // An analyst's story is told only where he cut something, and as what he cut. One that says neither is told of nowhere.
        // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
        if (morning.Opinions.FirstOrDefault(story => Cut(story) is not null) is { } analyst)
        {
            said.Add([new(Cut(analyst)! + ": "), .. Named(analyst)]);
            said.Add(Say("It stops no buy"));
        }

        if (!morning.Filer)
        {
            said.Add(Say(NoFilerWords));
        }

        if (morning.Industry is { Holds: false, NotRead: not null })
        {
            said.Add(Say(IndustryNotReadWords));
        }

        if (morning.Results is null && morning.NotRead.Count == 0)
        {
            said.Add(Say(NoResultsWords));
        }

        // A buyout stops the picker's order too: that morning, or from the next one where a check of the day was the first to find it.
        // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
        if (!morning.Stops && morning.Reasons.Count > 0 && !morning.StoppedByABuyout && !(morning.BoughtOut is { } found && since(found).Length > 0))
        {
            said.Add(Say(PickerWords));
        }

        if (morning.Market is { } market)
        {
            said.Add(Say(Moved(market)));
        }

        return said;
    }

    // How its index's fund moved over the last trading day and over the last five, each to a tenth of a per cent, or that its prices
    // could not be read.
    // see: Each order's check before the open tells how its index's fund moved, and holds no order for it
    static string Moved(MarketMove market)
    {
        var fund = "the " + OwnStepCandidate.NameOf(market.Index) + "'s fund";

        if (market is not { OverADay: { } aDay, OverFive: { } five })
        {
            return "Market: the prices of " + fund + " could not be read, which stops no buy";
        }

        var ((did, much), (since, over)) = (Went(aDay), Went(five));
        var last = FormattableString.Invariant($"over the last {MarketMove.Days} trading days");

        return MarketWords + fund + " " + did + much + " on " + Day(market.On)
            + (did != since ? " and " + since + over : much.Length == 0 ? " or" : " and" + over)
            + " " + last;
    }

    // When an order its industry's news holds is read again: the next morning, or the day of it where that is not tomorrow, and never
    // on the last day it could buy.
    static string ReadAgain(DateOnly day, DateOnly? next) =>
        next is not { } on ? ", the last day of this order" : " and is read again " + (on == day.AddDays(1) ? "tomorrow" : "on " + Day(on));

    // How far a stock stood from its last close, to a tenth of a per cent.
    static string Stood(double move) =>
        Math.Round(move * 100, 1, MidpointRounding.AwayFromZero) switch
        {
            0 => "level with",
            var tenths => Math.Abs(tenths).ToString("0.0", CultureInfo.InvariantCulture) + (tenths > 0 ? "% over" : "% under"),
        };

    // Which way a fund went and by how much, none where that is under half a tenth of a per cent either way.
    static (string Did, string Much) Went(double move) =>
        Math.Round(move * 100, 1, MidpointRounding.AwayFromZero) switch
        {
            0 => ("did not move", string.Empty),
            var tenths => (tenths > 0 ? "rose" : "fell", " " + Math.Abs(tenths).ToString("0.0", CultureInfo.InvariantCulture) + "%"),
        };

    public static string Text(IEnumerable<LinePart> line) => string.Concat(line.Select(part => part.Text));

    // What stood against a buy on the morning it was made, for a page telling of the trade afterwards: the results due, or the story
    // whose days the stop ran on.
    public static IReadOnlyList<LinePart> ResultsDue(OrderMorning morning) => Say(Results(morning.Results!, morning.ResultsIn!.Value));

    public static IReadOnlyList<LinePart> BadNews(OrderMorning morning) =>
        morning.Bad.Count > 0 ? [Opens(morning.Bad[0]), .. Named(morning.Bad[0])] : [new(NotSettledWords), .. Named(morning.Waiting[0])];

    // What an order says from the night it is placed to its first read.
    public static string ToBeRead(DateOnly day) => "News to be read at " + ReachChecks.Words(OrderNewsDays.ReadsFrom) + " on " + Day(day);

    // Why an order does not buy that day in a few words, for a list that names many: each reason that holds, in the line's order.
    // Bad industry news is said after the others and whole, since its story is why.
    public static string Briefly(OrderMorning morning) => string.Join(". ", new[]
    {
        string.Join(" and ", morning.Reasons.Where(reason => reason != OrderMorning.BadIndustryReason).Select(reason => Shortly(morning, reason))),
        morning.Industry is { Holds: true, Event: { } hurts } industry
            ? Text([new(BadIndustryWords), .. Named(hurts), new(". It stops buys today" + ReadAgain(morning.Day, industry.ReadAgainOn))])
            : string.Empty,
    }.Where(words => words.Length > 0));

    // What an order says once it may buy again after its company's or its industry's news held it, none for any other: from which day,
    // the later of the two where both held it, and why of each.
    // see: An order company news holds buys again once its stock has held its price over a full session, each bad story passing on its own
    public static string? Restarted(OrderMorning morning)
    {
        var (company, industry) = (morning.Stops ? morning.AgainFrom : null, morning.Industry?.AgainFor(morning.Listed));

        return morning.Reasons.Count > 0 || new[] { company, industry }.Max() is not { } again
            ? null
            : string.Join(". ", new[]
            {
                "Can buy again from " + Day(again),
                company is null ? null : NoWorse(morning),
                industry is null ? null : morning.Industry!.Passed is null ? SettledWords : SettledSinceWords,
            }.OfType<string>());
    }

    // The days of the bad news of its company that no longer holds it, and how its stock has done.
    static string? NoWorse(OrderMorning morning)
    {
        if (ItsPriceHeld(morning) is not { } price)
        {
            return null;
        }

        string[] days = [.. morning.Freed.Select(story => story.On).Distinct().Order().Select(Day)];

        return "The news of " + (days.Length == 1 ? days[0] : string.Join(", ", days[..^1]) + " and " + days[^1]) + " has not got worse, and the stock " + price;
    }

    // How a stock has done whose company's bad news no longer holds an order, none where some still does, some is still to settle or
    // not all was read. A stock let go for having held its price stays so when it falls later with no worse news out, and is said to
    // have held it by then.
    static string? ItsPriceHeld(OrderMorning morning) =>
        morning is not { Freed: { Count: > 0 } freed, Bad.Count: 0, Waiting.Count: 0, NotRead.Count: 0 } ? null
        : freed.All(story => story.Freed == morning.Day || story.Since is { Held: true }) ? "has held its price since"
        : "had held its price by then";

    // How far a stock stands from its last close before the news a story tells of, to a tenth of a per cent.
    static string HowItTraded(StoryRead story, PriceSince since)
    {
        var from = story.From is null ? " since" : " since its results";

        if (since.Move is not { } move)
        {
            return since.Whole ? "How the stock has traded" + from + " is not on file" : "The stock has not traded" + from;
        }

        var tenths = Math.Round(move * 100, 1, MidpointRounding.AwayFromZero);

        return "The stock is " + (tenths == 0 ? "level" : Math.Abs(tenths).ToString("0.0", CultureInfo.InvariantCulture) + (tenths > 0 ? "% up" : "% down")) + from
            + (since.Whole ? string.Empty : ", with no full session traded yet");
    }

    // Why a story stops buys for all of its days though its stock has held its price.
    static string StopsForAll(string keeps) => keeps switch
    {
        HeldPriceRule.Forecast => "A cut or withdrawn forecast",
        HeldPriceRule.Accounts => "News of accounts filed late or to be corrected",
        HeldPriceRule.Investigation => "News of an investigation",
        HeldPriceRule.LargeFall => FormattableString.Invariant($"A fall of {FirstClose.Large:0} typical days' moves or more"),
        _ => throw new ArgumentException($"No news stops buys for all of its days for '{keeps}'.", nameof(keeps)),
    } + FormattableString.Invariant($" stops buys for all of its {OrderNewsDays.Stops} trading days, whatever the price does");

    static string Shortly(OrderMorning morning, string reason) => reason switch
    {
        OrderMorning.YourWordReason => "held on your word: " + morning.OnYourWord,
        OrderMorning.NotReadReason => "news not read",
        OrderMorning.BoughtOutReason => "its company is being bought out",
        OrderMorning.BadNewsReason => (morning.Bad[0].Fell is null ? "bad company news" : "a large fall on its own news") + ", which stops buys to " + Day(morning.BadThrough!.Value),
        OrderMorning.NotSettledReason => "news not settled yet",
        OrderMorning.ResultsReason => morning.Results!.Estimated ? "results expected about " + Day(morning.Results.On)
            : morning.ResultsIn == 0 ? "results due today"
            : "results due on " + Day(morning.Results.On),
        _ => throw new ArgumentException($"A morning holds no order for '{reason}'.", nameof(morning)),
    };

    static string Results(NextResults next, int days) =>
        (next.Estimated ? "Results expected about " + Day(next.On) : days == 0 ? "Results due today, " + Day(next.On) : "Results due on " + Day(next.On))
        + (days == 0 ? string.Empty : ", in " + Count(days, "trading day", "trading days"));

    // What a bad story opens on: how far its company's shares fell on it, or that it is bad news.
    static LinePart Opens(StoryRead story) => new(story.Fell is { } fell ? "Its shares fell " + Moves(fell) + " on its own news: " : BadCompanyWords);

    // What happened and when: a news story by its own title with its source, and a filing in plain words, each leading to it.
    // see: A filing's bad news is told in plain words on every page and a news story's by its own title
    static IEnumerable<LinePart> Named(StoryRead story, bool opens = false) =>
        IsAFiling(story) ? [Told(story, opens), new(", " + Day(story.On))] : [Titled(story), new(", " + story.Source + ", " + Day(story.On)), Pressed(story)];

    // Where a news story's button stands, which a page draws and no message holds. A filing has none: it is the company's own.
    static LinePart Pressed(StoryRead story) => new(string.Empty) { Story = story.Key };

    // What an analyst's story opens on, none where he cut neither a rating nor a price target.
    public static string? Cut(StoryRead story) => story.Change switch
    {
        AnalystInstruction.RatingCut => RatingCutWords,
        AnalystInstruction.TargetCut => TargetCutWords,
        _ => null,
    };

    static bool IsAFiling(StoryRead story) => story.Source == OrderFilings.Source;

    // A filing's news in plain words, in small letters where they stand inside a sentence, and one held for its shares' fall alone by
    // what it is about.
    static LinePart Told(StoryRead filing, bool opens)
    {
        var words = WhatHappened.Of(filing) ?? "An SEC filing" + (filing.Title.IndexOf(": ", StringComparison.Ordinal) is > 0 and var at ? " about " + filing.Title[(at + 2)..] : string.Empty);

        return new(opens ? words : char.ToLowerInvariant(words[0]) + words[1..], filing.Link);
    }

    static IEnumerable<LinePart> Picked(OrderMorning morning, StoryRead story) => Added(story.On <= morning.Listed ? ", before it was picked" : string.Empty);

    static IEnumerable<LinePart> Added(string words) => words.Length == 0 ? [] : [new LinePart(words)];

    static string Moves(double fell) => fell.ToString("0.0", CultureInfo.InvariantCulture) + " typical days' moves";

    // The results a story's days count from, where they are not its own.
    static string Counted(StoryRead story) => story.From is { } results ? ", counted from its results of " + Day(results) : string.Empty;

    static LinePart Titled(StoryRead story) => new("\"" + story.Title + "\"", story.Link, Title: true);

    static IReadOnlyList<LinePart> Say(string words) => [new(words)];

    static string Count(int count, string one, string many) => count.ToString("#,0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);

    static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    static string Time(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, SessionZones.ResolveSessionZone(SessionZones.UnitedStates));

        return ReachChecks.Words(new TimeOnly(local.Hour, local.Minute));
    }
}
