using System.Text.RegularExpressions;

namespace EquityBrief.Core.OrderNews;

// What a filing's bad news is in plain words, by the kind both looks held it for and the sentence it rests on, in place of the
// filing's own title, which names its form and its items. One of a kind that covers several things is told by the word its sentence
// uses, and where it uses none, by what the kind covers.
// see: A filing's bad news is told in plain words on every page and a news story's by its own title
public static class WhatHappened
{
    // The words for a filing, or none where nothing was held of it but how its shares fell.
    public static string? Of(StoryRead filing)
    {
        var words = filing.Sentence ?? string.Empty;

        return filing.Kind switch
        {
            OrderNewsKinds.Results => "Its results or its forecast fell short of what was expected",
            OrderNewsKinds.Forecast => "It cut or withdrew its own forecast",
            OrderNewsKinds.Shares => Convertible.IsMatch(words) ? "It is selling debt that can turn into its shares" : "It is selling new shares",
            OrderNewsKinds.Legal => Against(words),
            OrderNewsKinds.Lost => "It lost a customer, a contract, an approval or a product",
            OrderNewsKinds.Executive => Leaving(words),
            OrderNewsKinds.Accounts => Corrected.IsMatch(words) ? "It has to correct accounts it had filed" : Late.IsMatch(words + " " + filing.Title) ? "It is filing its accounts late" : "It filed its accounts late or has to correct them",
            OrderNewsKinds.Dividend => "It cut or stopped its dividend",
            OrderNewsKinds.Deal => "A deal of its failed or cost too much",
            OrderNewsKinds.Credit => "Its credit rating was cut",
            OrderNewsKinds.Other => HeldPriceRule.NamesAnInquiry(words) ? "It is under investigation" : "Something happened at the company that harms its business",
            _ => null,
        };
    }

    static string Against(string words) =>
        HeldPriceRule.NamesAnInquiry(words) ? "It is under investigation"
        : Recalled.IsMatch(words) ? "It recalled a product"
        : Fined.IsMatch(words) ? "It was fined"
        : Sued.IsMatch(words) ? "It was sued"
        : "It faces a lawsuit, an investigation, a recall, a fine or a ban";

    // Who left, by the post the sentence names nearest to the word that says they did, and how.
    static string Leaving(string words)
    {
        if (Left.Match(words) is not { Success: true } left)
        {
            return "A senior executive left";
        }

        var post = Posts.Matches(words).OrderBy(one => Math.Abs(one.Index - left.Index)).FirstOrDefault()?.Value;
        var who = post is null ? "A senior executive" : "Its " + (post.All(char.IsUpper) ? post : post.ToLowerInvariant());

        return who + (left.Value.ToLowerInvariant() switch
        {
            var word when word.StartsWith("resign", StringComparison.Ordinal) => " resigned",
            var word when word.StartsWith("retire", StringComparison.Ordinal) => " is retiring",
            var word when word.StartsWith("terminat", StringComparison.Ordinal) || word.StartsWith("remov", StringComparison.Ordinal) || word.StartsWith("dismiss", StringComparison.Ordinal) => " was removed",
            var word when word.StartsWith("die", StringComparison.Ordinal) || word.StartsWith("death", StringComparison.Ordinal) || word.StartsWith("pass", StringComparison.Ordinal) => " died",
            _ => " is leaving",
        });
    }

    static readonly Regex Left = Of(@"\b(?:resign\w*|retir\w*|terminat\w*|remov\w*|dismiss\w*|died|death|passed away|depart\w*|leav(?:e|es|ing)|left|stepp?(?:ed|ing|s)? down|separat\w*|ceas\w*)\b");

    static readonly Regex Posts = Of(
        @"\b(?:co-)?(?:chief \w+(?: and \w+)? officer|president|executive chair\w*|chair(?:man|woman|person)?|general counsel|treasurer|controller)\b|\b(?:CEO|CFO|COO|CTO|CIO)\b");

    static readonly Regex Convertible = Of(@"\b(?:convertible|exchangeable)\b");

    static readonly Regex Corrected = Of(@"\b(?:restat\w*|correct\w*|no longer be relied|non-reliance|relied upon)\b");

    static readonly Regex Late = Of(@"\b(?:late|delay\w*|unable to file|not (?:be )?(?:able|filed))\b");

    static readonly Regex Recalled = Of(@"\brecall\w*\b");

    static readonly Regex Fined = Of(@"\b(?:fined?|fines|penalt(?:y|ies))\b");

    static readonly Regex Sued = Of(@"\b(?:lawsuits?|sued?|suing|complaints?|class action|litigation|plaintiffs?|allegations?|alleg\w*)\b");

    static Regex Of(string words) => new(words, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
