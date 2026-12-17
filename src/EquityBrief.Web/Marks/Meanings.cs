using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EquityBrief.Web.App;

namespace EquityBrief.Web.Marks;

// The one piece that says what a word or a column's heading means: a dotted line beneath it, and its meaning beside it while the
// pointer is over it, while it holds the keyboard's focus, or once it is tapped. A heading carries a meaning of its own; a word
// takes the one its page's glossary gives it, so each meaning is written once and the glossary stays where it stands.
// see: A word's meaning opens where the word stands from its page's own glossary
public static partial class Meanings
{
    // The class the stylesheet and the shell's script know the piece by.
    public const string Class = "tipped";

    // What marks a page's glossary, whose words the page is read for.
    public const string Glossary = "data-glossary";

    // The element the shell draws a glossary's meaning in, one for the whole page.
    public const string Box = "meaning";

    const string Id = "means-";

    // A column heading carrying what its column holds. The words the heading shows are its name unless it is drawn short.
    public static string Heading(string heading, string says, string? classes = null, string? shown = null) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"<th class=\"{(classes is null ? string.Empty : classes + " ")}{Class}\" tabindex=\"0\" data-heading=\"{Cards.Escaped(heading)}\"><span class=\"th-t\">{Cards.Escaped(shown ?? heading)}</span><span class=\"head-tip\" role=\"tooltip\">{MarkRenderer.WithSignedFigures(says)}</span></th>");

    // A column heading drawn short, its whole wording opening its meaning with whatever more is said of the column.
    public static string Short(string shown, string whole, string? classes = null, string? says = null) =>
        Heading(whole, whole + (says is null ? "." : (char.IsLower(says[0]) ? ": " : ". ") + says), classes, shown);

    // A page's glossary, each word with its meaning, which the page's words are read from.
    public static string List(string classes, IEnumerable<(string Word, string Meaning)> pairs) =>
        $"<dl class=\"{classes}\" {Glossary}>" + string.Concat(pairs.Select(pair => Entry(pair.Word, pair.Meaning))) + "</dl>";

    // One word of a glossary with its meaning, under the place the page's words find it by.
    public static string Entry(string word, string meaning) => $"<dt>{word}</dt><dd id=\"{IdOf(word)}\">{meaning}</dd>";

    static string IdOf(string word) => Id + NotInAnId().Replace(word.ToLowerInvariant(), "-").Trim('-');

    // A word as a page may write it: its article left off, in any case, with a plural, and its apostrophe as the page's markup
    // holds it.
    static string Written(string word) =>
        Regex.Escape(Article().Replace(word, string.Empty)).Replace("'", "(?:'|’|&#39;|&#x27;|&rsquo;)", StringComparison.Ordinal);

    // The page with each word of its glossary marked where it first stands in each card, and each heading that is one of those
    // words marked as it. A link, a button, a heading, a fold's own line, a drawing and what someone else wrote are left as they
    // are, and so is a page with no glossary.
    public static string Read(string markup)
    {
        if (!markup.Contains(Glossary, StringComparison.Ordinal))
        {
            return markup;
        }

        var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var forms = new List<string>();

        foreach (Match entry in Lists().Matches(markup).SelectMany(list => Entries().Matches(list.Value)))
        {
            var word = Article().Replace(Tags().Replace(entry.Groups["word"].Value, string.Empty).Trim(), string.Empty);

            if (ids.TryAdd(Plain(word), entry.Groups["id"].Value))
            {
                forms.Add(Written(word.Replace("&#39;", "'", StringComparison.Ordinal)));
            }
        }

        if (forms.Count == 0)
        {
            return markup;
        }

        var words = new Regex(
            @"(?<![\w$&#;’'-])(?<word>" + string.Join('|', forms.OrderByDescending(form => form.Length)) + @")(?<many>s?)(?![\w’'-]|&#39;|&#x27;)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var sent = new StringBuilder(markup.Length + 4096);
        var cards = new Stack<HashSet<string>>([new HashSet<string>(StringComparer.Ordinal)]);
        var from = 0;
        string? kept = null;
        var depth = 0;

        string Marked(string text) => words.Replace(text, found =>
        {
            var id = ids[Plain(found.Groups["word"].Value)];

            return cards.Peek().Add(id)
                ? $"<span class=\"{Class}\" tabindex=\"0\" aria-describedby=\"{id}\">{found.Value}</span>"
                : found.Value;
        });

        foreach (Match tag in Tag().Matches(markup))
        {
            var name = tag.Groups["name"].Value;
            var closes = tag.Groups["closes"].Length > 0;
            var text = markup[from..tag.Index];

            sent.Append(kept is null && text.Length > 0 ? Marked(text) : text);
            from = tag.Index + tag.Length;

            if (kept is not null)
            {
                sent.Append(tag.Value);

                if (name.Equals(kept, StringComparison.OrdinalIgnoreCase) && !tag.Value.EndsWith("/>", StringComparison.Ordinal))
                {
                    depth += closes ? -1 : 1;
                    kept = depth == 0 ? null : kept;
                }

                continue;
            }

            if (name.Equals("section", StringComparison.OrdinalIgnoreCase))
            {
                if (!closes)
                {
                    cards.Push(new HashSet<string>(StringComparer.Ordinal));
                }
                else if (cards.Count > 1)
                {
                    cards.Pop();
                }
            }

            if (!closes && !tag.Value.EndsWith("/>", StringComparison.Ordinal) && !Childless().IsMatch(name) && (LeftAlone().IsMatch(name) || LeftAloneBy().IsMatch(tag.Value)))
            {
                // A word already marked is the card's first, so a page read twice is marked once.
                if (Described().Match(tag.Value) is { Success: true } marked)
                {
                    cards.Peek().Add(marked.Groups["id"].Value);
                }

                // A heading whose whole words are the glossary's takes its meaning; any other is left as it is.
                if (name.Equals("th", StringComparison.OrdinalIgnoreCase) && WholeHeading().Match(markup, from) is { Success: true } heading
                    && !ClassOf().Match(tag.Value).Groups["class"].Value.Split(' ').Contains(Class, StringComparer.Ordinal)
                    && ids.TryGetValue(Plain(Article().Replace(heading.Groups["text"].Value.Trim(), string.Empty)), out var means))
                {
                    sent.Append(AsTipped(tag.Value, means)).Append("<span class=\"th-t\">").Append(heading.Groups["text"].Value).Append("</span>");
                    from = heading.Index + heading.Groups["text"].Length;
                }
                else
                {
                    sent.Append(tag.Value);
                }

                kept = name;
                depth = 1;
                continue;
            }

            sent.Append(tag.Value);
        }

        return sent.Append(markup, from, markup.Length - from).ToString();
    }

    // What a page's script does with a meaning, the same on the page and on the read-only copy: a word or a heading, and every
    // other part of a page that says more of itself when it is pointed at, shows it beside itself while the pointer is over it or
    // the focus is on it, beneath where the window has room and above where it does not. A tap or a click holds it open until the
    // next one, and Escape shuts it.
    public const string Script = """
        const tells = '.peers-table td.peer, .universe-table td.c-nm, .tipped, .list-table .reason, .business, .news-why';
        let heldOpen = null;
        function meaningBox() {
          let box = document.getElementById('meaning');
          if (!box) {
            box = document.createElement('div');
            box.id = 'meaning';
            box.className = 'head-tip';
            box.setAttribute('role', 'tooltip');
            document.body.append(box);
          }
          return box;
        }
        function shutPop() {
          meaningBox().classList.remove('open');
          if (heldOpen) { heldOpen.classList.remove('open'); heldOpen = null; }
        }
        function showPop(cell) {
          const says = document.getElementById(cell.getAttribute('aria-describedby') || '');
          const box = says ? meaningBox() : null;
          if (box) { box.textContent = says.textContent; box.classList.add('open'); }
          const pop = box || cell.querySelector('.peer-pop, .head-tip, .why, .says');
          if (!pop) { return; }
          const at = cell.getBoundingClientRect();
          const tall = pop.offsetHeight || 150;
          pop.style.left = Math.max(8, Math.min(at.left, innerWidth - (pop.offsetWidth || 340) - 8)) + 'px';
          pop.style.top = (at.bottom + tall + 8 < innerHeight ? at.bottom + 4 : Math.max(8, at.top - tall - 4)) + 'px';
        }
        function placePop(event) {
          if (!event.target.closest || event.target.closest('#meaning')) { return; }
          const cell = event.target.closest(tells);
          if (cell === heldOpen && cell) { return; }
          if (cell) { shutPop(); showPop(cell); } else if (!heldOpen) { shutPop(); }
        }
        function holdPop(event) {
          const at = event.target.closest ? event.target : null;
          if (!at || at.closest('#meaning')) { return; }
          const cell = at.closest('.tipped');
          const again = cell === heldOpen;
          shutPop();
          if (cell && !again && !at.closest('a, button')) { heldOpen = cell; cell.classList.add('open'); showPop(cell); }
        }
        document.addEventListener('mouseover', placePop);
        document.addEventListener('focusin', placePop);
        document.addEventListener('click', holdPop);
        document.addEventListener('scroll', () => { if (!heldOpen) { shutPop(); } }, { passive: true });
        document.addEventListener('keydown', (event) => {
          const on = document.activeElement && document.activeElement.matches('.tipped') ? document.activeElement : null;
          if (event.key === 'Escape') { shutPop(); if (on) { on.blur(); } }
          if (event.key === 'Enter' && on) { holdPop({ target: on }); }
        });
        """;

    static string AsTipped(string tag, string id)
    {
        var own = ClassOf().Match(tag);
        var opened = own.Success
            ? tag[..own.Groups["class"].Index] + own.Groups["class"].Value + " " + Class + tag[(own.Groups["class"].Index + own.Groups["class"].Length)..]
            : tag[..^1] + $" class=\"{Class}\">";

        return opened[..^1] + $" tabindex=\"0\" aria-describedby=\"{id}\">";
    }

    static string Plain(string word) => word.Replace("&#39;", "'", StringComparison.Ordinal).Replace("&#x27;", "'", StringComparison.Ordinal).Replace("&rsquo;", "'", StringComparison.Ordinal).Replace('’', '\'');

    [GeneratedRegex("<(?<closes>/?)(?<name>[a-zA-Z][a-zA-Z0-9-]*)\\b[^>]*>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex("<dl\\b[^>]*\\b" + Glossary + "\\b.*?</dl>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Lists();

    [GeneratedRegex("<dt\\b[^>]*>(?<word>.*?)</dt>\\s*<dd\\b[^>]*\\bid=\"(?<id>" + Id + "[^\"]+)\"", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Entries();

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex("^(?:an?|the) ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Article();

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NotInAnId();

    [GeneratedRegex("^(?:a|button|summary|h[1-6]|th|svg|script|style|select|textarea|label|code|pre)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftAlone();

    [GeneratedRegex("\\b" + Glossary + "\\b|\\brole=\"tooltip\"|\\bclass=\"(?:[^\"]* )?(?:" + Class + "|pill|written-section)(?: [^\"]*)?\"|\\s(?:" + ReaderText.AsFiled + "|" + ReaderText.AsQuoted + ")(?=[\\s=/>])|\\bdata-written=\"model\"", RegexOptions.CultureInvariant)]
    private static partial Regex LeftAloneBy();

    [GeneratedRegex("^(?:br|hr|img|input|col|wbr|meta|link|source)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Childless();

    [GeneratedRegex("\\baria-describedby=\"(?<id>" + Id + "[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex Described();

    [GeneratedRegex("\\G(?<text>[^<]+)</th>", RegexOptions.CultureInvariant)]
    private static partial Regex WholeHeading();

    [GeneratedRegex("\\bclass=\"(?<class>[^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ClassOf();
}
