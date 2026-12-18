using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// A shape a chart draws that nothing colours: no fill of its own, none on an element around it and no rule of the stylesheet
// reaching it, so the browser fills it in its own black, which neither palette draws a mark in. Read in each palette, a rule
// under one palette alone reaching only that one, and a colour named by a token the palette does not declare reaching none.
// see: Every mark of a chart is filled by a rule its palette reaches, and the sweep fails a mark the browser fills black
public static partial class Unpainted
{
    public const string Light = "light";

    public const string Dark = "dark";

    // The shapes the browser fills when nothing says otherwise; a line and text are not among them.
    static readonly HashSet<string> Filled = new(["rect", "circle", "ellipse", "path", "polygon", "polyline"], StringComparer.Ordinal);

    // What holds shapes that are not drawn where they stand.
    static readonly HashSet<string> Undrawn = new(["defs", "clippath", "mask", "pattern", "symbol", "lineargradient", "radialgradient"], StringComparer.Ordinal);

    static readonly HashSet<string> Void = new(["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"], StringComparer.Ordinal);

    static readonly Lazy<Sheet> Read = new(() => SheetOf(Stylesheet.Css));

    static readonly ConcurrentDictionary<string, string[]> Known = new(StringComparer.Ordinal);

    // Each shape no rule fills, once for each kind of shape and its chart, with the palettes it goes unfilled in.
    public static IReadOnlyList<string> Of(string html) => Of(html, Read.Value, Known);

    // The same over a stylesheet of the caller's, as the suite plants one.
    public static IReadOnlyList<string> Of(string html, string css) => Of(html, SheetOf(css), new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal));

    static List<string> Of(string html, Sheet sheet, ConcurrentDictionary<string, string[]> known)
    {
        var found = new List<string>();
        var said = new HashSet<string>(StringComparer.Ordinal);
        var stack = new List<Element> { new("html", [], []), new("body", [], []), new("main", ["wrap"], new(StringComparer.Ordinal) { ["id"] = "screen" }) };
        var start = stack.Count;

        foreach (Match tag in Tag().Matches(Stripped().Replace(html, string.Empty)))
        {
            var name = tag.Groups["name"].Value.ToLowerInvariant();

            if (tag.Groups["close"].Success)
            {
                var at = stack.FindLastIndex(element => element.Tag == name);

                if (at >= start)
                {
                    stack.RemoveRange(at, stack.Count - at);
                }

                continue;
            }

            var element = ElementOf(name, tag.Groups["attrs"].Value);
            var inSvg = stack.Any(one => one.Tag == "svg");

            if (inSvg && Filled.Contains(name) && !stack.Any(one => Undrawn.Contains(one.Tag)))
            {
                var key = string.Join('/', stack.Skip(start).Append(element).Select(one => one.Key(sheet.Attributes)));
                var missing = known.GetOrAdd(key, _ => [.. new[] { Light, Dark }.Where(palette => !Painted(sheet, palette, element, stack))]);

                if (missing.Length > 0)
                {
                    var chart = stack.LastOrDefault(one => one.Tag == "svg") is { } svg ? string.Join(' ', svg.Classes) : string.Empty;
                    var line = $"it draws a {name}{(element.Classes.Length > 0 ? $" of class \"{string.Join(' ', element.Classes)}\"" : " of no class")} in {(chart.Length > 0 ? $"its {chart} chart" : "a chart")} in the browser's own black, in {(missing.Length == 2 ? "both palettes" : $"the {missing[0]} palette")}";

                    if (said.Add(line))
                    {
                        found.Add(line);
                    }
                }
            }

            if (!tag.Groups["self"].Success && !Void.Contains(name))
            {
                stack.Add(element);
            }
        }

        return found;
    }

    // Filled by its own attribute or style, or by a rule the palette reaches; and failing those, by what it stands in.
    static bool Painted(Sheet sheet, string palette, Element element, List<Element> above)
    {
        if (Fills(sheet, palette, element, above) is { } own)
        {
            return own;
        }

        for (var at = above.Count - 1; at >= 0; at--)
        {
            if (Fills(sheet, palette, above[at], above.GetRange(0, at)) is { } held)
            {
                return held;
            }
        }

        return false;
    }

    // Whether the element names a fill, and whether that fill is a colour the palette has; null where it names none.
    static bool? Fills(Sheet sheet, string palette, Element element, List<Element> above)
    {
        if (element.Attributes.TryGetValue("style", out var style) && FillDeclared().Match(style) is { Success: true } inline)
        {
            return Resolves(sheet, palette, inline.Groups["value"].Value);
        }

        if (element.Attributes.TryGetValue("fill", out var fill))
        {
            return Resolves(sheet, palette, fill);
        }

        Rule? winner = null;

        foreach (var rule in sheet.Candidates(element))
        {
            if ((rule.Palette is null || rule.Palette == palette) && Matches(rule.Selector, rule.Selector.Length - 1, element, above, above.Count))
            {
                if (winner is null || rule.Specificity > winner.Specificity || (rule.Specificity == winner.Specificity && rule.Order > winner.Order))
                {
                    winner = rule;
                }
            }
        }

        return winner is null ? null : Resolves(sheet, palette, winner.Value);
    }

    static bool Resolves(Sheet sheet, string palette, string value)
    {
        var tokens = TokenUsed().Matches(value).Select(one => one.Groups["token"].Value).ToArray();

        return value.Trim().Length > 0 && tokens.All(token => (palette == Light ? sheet.LightTokens : sheet.DarkTokens).Contains(token));
    }

    // A selector read right to left: its last part the element, each part before it an element around it, a child's parent being
    // the one directly around it.
    static bool Matches(Part[] selector, int index, Element element, List<Element> above, int depth)
    {
        if (!selector[index].Matches(element))
        {
            return false;
        }

        if (index == 0)
        {
            return true;
        }

        if (selector[index].Child)
        {
            return depth > 0 && Matches(selector, index - 1, above[depth - 1], above, depth - 1);
        }

        for (var at = depth - 1; at >= 0; at--)
        {
            if (Matches(selector, index - 1, above[at], above, at))
            {
                return true;
            }
        }

        return false;
    }

    static Element ElementOf(string tag, string attrs)
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match attribute in Attribute().Matches(attrs))
        {
            attributes[attribute.Groups["name"].Value.ToLowerInvariant()] = WebUtility.HtmlDecode(attribute.Groups["dq"].Success ? attribute.Groups["dq"].Value : attribute.Groups["sq"].Success ? attribute.Groups["sq"].Value : attribute.Groups["bare"].Value);
        }

        var classes = attributes.TryGetValue("class", out var held) ? held.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [];

        return new Element(tag, classes, attributes);
    }

    static Sheet SheetOf(string css)
    {
        var text = Comment().Replace(css, string.Empty);
        var rules = new List<Rule>();
        var light = new HashSet<string>(StringComparer.Ordinal);
        var dark = new HashSet<string>(StringComparer.Ordinal);
        var attributes = new HashSet<string>(StringComparer.Ordinal) { "class" };
        var order = 0;

        void Block(string body, string? palette)
        {
            var at = 0;

            while (at < body.Length)
            {
                var open = body.IndexOf('{', at);

                if (open < 0)
                {
                    return;
                }

                var head = body[at..open].Trim();
                var close = Closing(body, open);
                var inner = body[(open + 1)..close];

                at = close + 1;

                if (head.StartsWith('@'))
                {
                    if (head.StartsWith("@media", StringComparison.Ordinal))
                    {
                        Block(inner, head.Contains("prefers-color-scheme: dark", StringComparison.Ordinal) || head.Contains("prefers-color-scheme:dark", StringComparison.Ordinal) ? Dark : head.Contains("prefers-color-scheme", StringComparison.Ordinal) ? Light : palette);
                    }

                    continue;
                }

                foreach (Match token in TokenDeclared().Matches(inner))
                {
                    if (head.StartsWith(":root", StringComparison.Ordinal))
                    {
                        var darkOnly = palette == Dark || head.Contains("='dark'", StringComparison.Ordinal);

                        if (!darkOnly)
                        {
                            light.Add(token.Groups["token"].Value);
                        }

                        dark.Add(token.Groups["token"].Value);
                    }
                }

                if (FillDeclared().Matches(inner) is { Count: > 0 } fills)
                {
                    var value = fills[^1].Groups["value"].Value;

                    foreach (var one in head.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (PartsOf(one) is { } parts)
                        {
                            rules.Add(new Rule(parts, value, palette, Specificity(parts), order++));

                            foreach (var part in parts)
                            {
                                attributes.UnionWith(part.Attributes.Select(attribute => attribute.Name));
                            }
                        }
                    }
                }
            }
        }

        Block(text, null);

        return new Sheet(rules, light, dark, attributes);
    }

    static int Closing(string body, int open)
    {
        var depth = 0;

        for (var at = open; at < body.Length; at++)
        {
            if (body[at] == '{')
            {
                depth++;
            }
            else if (body[at] == '}' && --depth == 0)
            {
                return at;
            }
        }

        return body.Length - 1;
    }

    // A selector's parts, or none where it holds what this reading does not follow, such as a pointer's hover, which no mark rests in.
    static Part[]? PartsOf(string selector)
    {
        var parts = new List<Part>();
        var child = false;

        foreach (var piece in Pieces(selector))
        {
            if (piece == ">")
            {
                child = true;

                continue;
            }

            if (Compound().Match(piece) is not { Success: true } compound)
            {
                return null;
            }

            parts.Add(new Part(
                compound.Groups["tag"].Success && compound.Groups["tag"].Value != "*" ? compound.Groups["tag"].Value.ToLowerInvariant() : null,
                [.. compound.Groups["class"].Captures.Select(one => one.Value)],
                [.. compound.Groups["attr"].Captures.Select(one => AttributeRead().Match(one.Value)).Select(one => new AttributeTest(one.Groups["name"].Value.ToLowerInvariant(), one.Groups["op"].Success ? one.Groups["op"].Value : null, one.Groups["value"].Success ? one.Groups["value"].Value.Trim('\'', '"') : null))],
                child));
            child = false;
        }

        return parts.Count > 0 && !child ? [.. parts] : null;
    }

    // A selector cut at each space and each child's sign outside its brackets, since a value an attribute is read against may hold a
    // space.
    static List<string> Pieces(string selector)
    {
        var pieces = new List<string>();
        var piece = new StringBuilder();
        var depth = 0;

        void Cut()
        {
            if (piece.Length > 0)
            {
                pieces.Add(piece.ToString());
                piece.Clear();
            }
        }

        foreach (var one in selector)
        {
            if (one is '[' or '(')
            {
                depth++;
            }
            else if (one is ']' or ')')
            {
                depth--;
            }

            if (depth == 0 && char.IsWhiteSpace(one))
            {
                Cut();
            }
            else if (depth == 0 && one == '>')
            {
                Cut();
                pieces.Add(">");
            }
            else
            {
                piece.Append(one);
            }
        }

        Cut();

        return pieces;
    }

    static int Specificity(Part[] parts) =>
        parts.Sum(part => ((part.Classes.Length + part.Attributes.Length) * 10) + (part.Tag is null ? 0 : 1));

    sealed record Element(string Tag, string[] Classes, Dictionary<string, string> Attributes)
    {
        public string Key(HashSet<string> read)
        {
            var key = new StringBuilder(Tag);

            foreach (var name in read.Order(StringComparer.Ordinal))
            {
                if (Attributes.TryGetValue(name, out var value))
                {
                    key.Append('[').Append(name).Append('=').Append(value).Append(']');
                }
            }

            foreach (var name in new[] { "fill", "style" })
            {
                if (Attributes.TryGetValue(name, out var value))
                {
                    key.Append('{').Append(name).Append('=').Append(value).Append('}');
                }
            }

            return key.ToString();
        }
    }

    sealed record AttributeTest(string Name, string? Op, string? Value)
    {
        public bool Holds(Element element) =>
            element.Attributes.TryGetValue(Name, out var held) && (Op, Value) switch
            {
                (null, _) => true,
                ("=", { } value) => held == value,
                ("~=", { } value) => held.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(value, StringComparer.Ordinal),
                ("^=", { } value) => held.StartsWith(value, StringComparison.Ordinal),
                ("$=", { } value) => held.EndsWith(value, StringComparison.Ordinal),
                ("*=", { } value) => held.Contains(value, StringComparison.Ordinal),
                _ => false,
            };
    }

    sealed record Part(string? Tag, string[] Classes, AttributeTest[] Attributes, bool Child)
    {
        public bool Matches(Element element) =>
            (Tag is null || Tag == element.Tag)
            && Classes.All(one => element.Classes.Contains(one, StringComparer.Ordinal))
            && Attributes.All(test => test.Holds(element));
    }

    sealed record Rule(Part[] Selector, string Value, string? Palette, int Specificity, int Order);

    sealed class Sheet
    {
        readonly Dictionary<string, List<Rule>> byClass = new(StringComparer.Ordinal);
        readonly Dictionary<string, List<Rule>> byTag = new(StringComparer.Ordinal);
        readonly List<Rule> rest = [];

        public Sheet(List<Rule> rules, HashSet<string> light, HashSet<string> dark, HashSet<string> attributes)
        {
            LightTokens = light;
            DarkTokens = dark;
            Attributes = attributes;

            foreach (var rule in rules)
            {
                var last = rule.Selector[^1];
                var list = last.Classes.Length > 0
                    ? Into(byClass, last.Classes[0])
                    : last.Tag is { } tag ? Into(byTag, tag) : rest;

                list.Add(rule);
            }
        }

        public HashSet<string> LightTokens { get; }

        public HashSet<string> DarkTokens { get; }

        public HashSet<string> Attributes { get; }

        public IEnumerable<Rule> Candidates(Element element) =>
            element.Classes.SelectMany(one => byClass.GetValueOrDefault(one) ?? [])
                .Concat(byTag.GetValueOrDefault(element.Tag) ?? [])
                .Concat(rest)
                .Distinct();

        static List<Rule> Into(Dictionary<string, List<Rule>> index, string key)
        {
            if (!index.TryGetValue(key, out var list))
            {
                list = [];
                index[key] = list;
            }

            return list;
        }
    }

    [GeneratedRegex(@"<!--.*?-->|<script\b.*?</script>|<style\b.*?</style>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Stripped();

    [GeneratedRegex(@"<(?<close>/)?(?<name>[a-zA-Z][\w:-]*)(?<attrs>(?:\s+[^\s=/>]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+))?)*)\s*(?<self>/)?>", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex(@"(?<name>[^\s=/>]+)(?:\s*=\s*(?:""(?<dq>[^""]*)""|'(?<sq>[^']*)'|(?<bare>[^\s>]+)))?", RegexOptions.CultureInvariant)]
    private static partial Regex Attribute();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?:^|[;{\s])fill\s*:\s*(?<value>[^;}]+)", RegexOptions.CultureInvariant)]
    private static partial Regex FillDeclared();

    [GeneratedRegex(@"(?<token>--[\w-]+)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex TokenDeclared();

    [GeneratedRegex(@"var\(\s*(?<token>--[\w-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex TokenUsed();

    [GeneratedRegex(@"^(?<tag>[a-zA-Z][\w-]*|\*)?(?:\.(?<class>[\w-]+)|(?<attr>\[[^\]]+\]))*$", RegexOptions.CultureInvariant)]
    private static partial Regex Compound();

    [GeneratedRegex(@"^\[\s*(?<name>[\w-]+)\s*(?:(?<op>[~^$*]?=)\s*(?<value>[^\]]+?))?\s*\]$", RegexOptions.CultureInvariant)]
    private static partial Regex AttributeRead();
}
