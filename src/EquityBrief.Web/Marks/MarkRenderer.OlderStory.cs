using System.Text;
using EquityBrief.Core.Candidates;
using EquityBrief.Core.Paper;

namespace EquityBrief.Web.Marks;

// The full story of why an older version was stopped, the last part of its page: what was wrong with it, how it was doing, what the test
// showed, who decided it and when, and what took its place. Four of the five are what is written down of the version, and how it was
// doing is worked from the account the page draws above.
// see: An older version's page ends with the full story of why it was stopped in five parts, each taken from the record and from no new run
public sealed partial class MarkRenderer
{
    public const string OlderStoryTitle = "The full story: why it was stopped";

    // Where the short reason's press goes down to.
    public const string OlderStoryAt = "older-story";

    // Each part by the mark it carries and its heading, in the order they stand.
    public static IReadOnlyList<(string Part, string Heading)> OlderStoryParts { get; } =
    [
        ("wrong", "What was wrong with it"),
        ("doing", "How it was doing when it stopped"),
        ("test", "What the test showed"),
        ("decided", "Who decided, and when"),
        ("place", "What took its place, and what that was meant to do better"),
    ];

    // The story under its five headings, linking the page the version in its place stands on where there is one.
    public static string OlderStory(OlderAccount account, PlainStory story, string? nextAddress)
    {
        var version = account.Version;
        var next = version.Next is { } one ? "Revision " + one.Number.ToString(Invariant) : null;

        string Said(string part) => part switch
        {
            "wrong" => OlderSaid(story.Wrong),
            "doing" => OlderSaid(OlderDoing(account)),
            "test" => OlderTested(story.Test, next),
            "decided" => OlderSaid(story.Decided),
            _ => OlderPlace(version, story, next, nextAddress),
        };

        return string.Concat(OlderStoryParts.Select(part => $"<section class=\"ov-part\" data-story-part=\"{part.Part}\"><h3 class=\"pk-h\">{Escaped(part.Heading)}</h3>{Said(part.Part)}</section>"));
    }

    // The press beneath the short reason that goes down to the whole of it.
    public static string OlderStoryBelow() =>
        $"<p class=\"ov-down\"><button type=\"button\" data-scroll=\"{OlderStoryAt}\">Read the full story of why it was stopped</button></p>";

    static string OlderSaid(string words) => $"<p>{Escaped(words)}</p>";

    // What it had made or lost, how many of its sold trades made money, and how far it stood from its fund, with the number of trades
    // where they are too few to judge it by.
    static string OlderDoing(OlderAccount account)
    {
        var (version, statement) = (account.Version, account.Statement);

        if (statement.Trades.Count == 0)
        {
            return $"It bought nothing in the {TradingDays(version.From, version.Until)} it ran. There is no gain or loss to tell, and nothing to set beside the fund.";
        }

        var (sold, open) = (statement.ClosedCount, statement.OpenCount);
        var gained = statement.Trades.Count(trade => !trade.Open && trade.Result > 0m);
        var made = Math.Round(statement.Made, 0, MidpointRounding.AwayFromZero);
        var fund = PaperBooks.Fund(version.Index);
        decimal? apart = statement.AccountAgainst is { } against ? Math.Round(against, 0, MidpointRounding.AwayFromZero) : null;
        var few = PlainStories.EnoughTrades.ToString(Invariant);

        var lines = new List<string>
        {
            made == 0m
                ? $"It stood where it had started, at {Whole(statement.Started)}."
                : $"It was {(made > 0m ? "up" : "down")} {Whole(Math.Abs(made))} on the {Whole(statement.Started)} it started with, after trading costs.",
            (sold, gained) switch
            {
                (0, _) => "None of its trades had been sold.",
                (1, 0) => "Its one sold trade lost money.",
                (1, _) => "Its one sold trade made money.",
                (_, 0) => $"None of its {sold.ToString("#,0", Invariant)} sold trades made money.",
                _ => $"{gained.ToString("#,0", Invariant)} of its {sold.ToString("#,0", Invariant)} sold trades made money.",
            },
            apart switch
            {
                null => $"The fund, {fund}, has no stored close for those days, so the two can't be compared.",
                0m => $"It did the same as its fund, {fund}, over the same days.",
                > 0m => $"It was ahead of its fund: {fund} came to {Whole(apart.Value)} less over the same days.",
                _ => $"It was behind its fund: {fund} came to {Whole(-apart.Value)} more over the same days.",
            },
        };

        if (sold < PlainStories.EnoughTrades)
        {
            lines.Add(sold switch
            {
                0 => $"So there is nothing to judge it by yet. A result needs {few} sold trades before it says much.",
                1 => $"One sold trade is too few to judge it by. A result needs {few} before it says much.",
                _ => $"{sold.ToString(Invariant)} sold trades are too few to judge it by. A result needs {few} before it says much.",
            });
        }

        if (open > 0)
        {
            lines.Add($"It still holds {Many(open, "trade", "trades")}, so these figures run to the close of {LongDay(account.Through)}.");
        }

        return string.Join(" ", lines);
    }

    // The test behind the change: how it was made, its figures with this version and the one in its place side by side, what they say of
    // the two, and what was counted with how many ways were tried.
    static string OlderTested(StoryTest test, string? next)
    {
        var html = new StringBuilder(OlderSaid(test.Made));

        foreach (var table in test.Tables)
        {
            var fund = table.Rows.Any(row => row.Fund is not null);

            html.Append($"<div class=\"tbl-wrap\"><table class=\"list-table ov-fund ov-test\"><thead><tr><th>{Escaped(table.Beside)}</th><th class=\"r\">This version</th>");
            html.Append(next is null ? string.Empty : $"<th class=\"r\">{next}</th>");
            html.Append(fund ? "<th class=\"r\">The fund</th>" : string.Empty);
            html.Append("</tr></thead><tbody>");

            foreach (var row in table.Rows)
            {
                html.Append($"<tr><td>{Escaped(row.Years)}</td><td class=\"r num\">{PlainStories.Cell(table.Measure, row.Old)}</td>");
                html.Append(next is null ? string.Empty : $"<td class=\"r num\">{PlainStories.Cell(table.Measure, row.New)}</td>");
                html.Append(fund ? $"<td class=\"r num\">{PlainStories.Cell(table.Measure, row.Fund)}</td>" : string.Empty);
                html.Append("</tr>");
            }

            html.Append("</tbody></table></div>");
        }

        var after = new List<string>();

        if (next is not null && PlainStories.Found(test, next) is { } found)
        {
            after.Add(found);
        }

        after.AddRange(test.Said);

        return html.Append(after.Count == 0 ? string.Empty : OlderSaid(string.Join(" ", after))).ToString();
    }

    static string OlderPlace(OlderVersion version, PlainStory story, string? next, string? address)
    {
        if (next is null)
        {
            return OlderSaid("Nothing took its place." + (version.Strategy == OlderVersions.FixedFive ? " The AI stock picker itself goes on, on its own page." : string.Empty));
        }

        var named = address is null ? next : $"<a href=\"{Escaped(address)}\">{next}</a>";

        return $"<p>{named} took its place on {LongDay(version.Next!.From)}. {Escaped(story.Meant)}</p>";
    }
}
