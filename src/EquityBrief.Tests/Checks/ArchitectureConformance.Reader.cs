using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Web.Cloudflare;

namespace EquityBrief.Tests.Checks;

// architecture-conformance, the documents' reader. Each of the two documents carries the reader written into it from its one
// source under tools/docs-reader/, its style block and its script block the source files byte for byte, together, just before
// </body>. In a browser each document opens a section at a time from its sidebar, finds a phrase from every section, opens the
// page holding each "#id" link's target and shows every section in its written order on "Whole page", raising no error; and
// with its scripts blocked it reads as it is written.
public partial class ArchitectureConformance
{
    const string ReaderOrigin = "http://docs.equitybrief.invalid";

    const string StyleMark = "<style id=\"rd-style\">";

    const string ScriptMark = "<script id=\"rd-script\">";

    static string ReaderSource(string name) => Path.Combine(Repository.Root, "tools", "docs-reader", name);

    static string ReadDocument(string name) => Path.Combine(Repository.Root, "docs", name);

    // Each way a document's reader differs from its source: a block held other than once, or the two blocks not the source
    // files byte for byte standing together just before </body>. Read as Latin-1, so each character is one byte and nothing
    // is decoded or normalised on the way.
    internal static IReadOnlyList<string> ReaderFaults(byte[] document, byte[] css, byte[] js)
    {
        var text = Encoding.Latin1.GetString(document);
        var faults = new List<string>();

        foreach (var mark in new[] { StyleMark, ScriptMark })
        {
            var held = Regex.Matches(text, Regex.Escape(mark)).Count;

            if (held != 1)
            {
                faults.Add($"{mark} is held {held} times, and once is needed");
            }
        }

        var whole = StyleMark + "\n" + Encoding.Latin1.GetString(css) + "</style>\n" + ScriptMark + "\n" + Encoding.Latin1.GetString(js) + "</script>\n</body>\n";

        if (faults.Count == 0 && !text.Contains(whole, StringComparison.Ordinal))
        {
            faults.Add("the two blocks are not the source files byte for byte, standing together just before </body>");
        }

        return faults;
    }

    [Theory]
    [InlineData("ARCHITECTURE.html")]
    [InlineData("HOW_IT_WORKS.html")]
    public void EachDocumentsReaderIsItsSourceByteForByte(string name)
    {
        var css = File.ReadAllBytes(ReaderSource("reader.css"));
        var js = File.ReadAllBytes(ReaderSource("reader.js"));

        // The floors stand below the source files' sizes, so an emptied source cannot pass against emptied blocks.
        Assert.True(css.Length >= 10_000, $"Read {css.Length} bytes of reader.css, expected at least 10,000.");
        Assert.True(js.Length >= 20_000, $"Read {js.Length} bytes of reader.js, expected at least 20,000.");
        Assert.Empty(ReaderFaults(File.ReadAllBytes(ReadDocument(name)), css, js));
    }

    // The matcher shown to find each fault it names: one byte of a block changed, the source changed and not applied, a block
    // held twice and one taken out.
    [Fact]
    public void AReaderOneByteFromItsSourceIsFound()
    {
        var css = File.ReadAllBytes(ReaderSource("reader.css"));
        var js = File.ReadAllBytes(ReaderSource("reader.js"));
        var document = File.ReadAllBytes(ReadDocument("ARCHITECTURE.html"));
        var text = Encoding.Latin1.GetString(document);
        var at = text.IndexOf(ScriptMark, StringComparison.Ordinal) + ScriptMark.Length + 40;

        Assert.Empty(ReaderFaults(document, css, js));

        var changed = (byte[])document.Clone();

        changed[at] = changed[at] == (byte)'x' ? (byte)'y' : (byte)'x';

        Assert.Single(ReaderFaults(changed, css, js));
        Assert.Single(ReaderFaults(document, [.. css, (byte)' '], js));

        var block = text[text.IndexOf(StyleMark, StringComparison.Ordinal)..text.LastIndexOf("</body>", StringComparison.Ordinal)];

        Assert.Equal(2, ReaderFaults(Encoding.Latin1.GetBytes(text.Replace(block, block + block, StringComparison.Ordinal)), css, js).Count);
        Assert.Equal(2, ReaderFaults(Encoding.Latin1.GetBytes(text.Replace(block, string.Empty, StringComparison.Ordinal)), css, js).Count);
    }

    // Each h2 the document's main holds, in its written order, as its reader reads the text.
    static string[] WrittenHeadings(string document)
    {
        var main = document[document.IndexOf("<main", StringComparison.Ordinal)..document.IndexOf("</main>", StringComparison.Ordinal)];

        return [.. Regex.Matches(main, @"<h2[^>]*>(.*?)</h2>", RegexOptions.Singleline)
            .Select(heading => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(heading.Groups[1].Value, "<[^>]+>", string.Empty)), @"\s+", " ").Trim())];
    }

    // The document served as the browser reads it, with one line written after <head>: a probe collecting every error raised,
    // or a policy blocking every script. Neither is written to the file.
    static Func<string, Task<(int Status, string Type, byte[] Body)?>> Serving(string name, string added)
    {
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(ReadDocument(name)));
        var head = text.IndexOf("<head>", StringComparison.Ordinal) + "<head>".Length;
        var body = Encoding.Latin1.GetBytes(text[..head] + added + text[head..]);

        return url => Task.FromResult<(int Status, string Type, byte[] Body)?>(
            url == ReaderOrigin + "/" + name ? (200, "text/html; charset=utf-8", body) : null);
    }

    const string ErrorProbe = "<script>window.rdErrors=[];addEventListener('error',function(e){rdErrors.push(String(e.message))});(function(){var c=console.error;console.error=function(){rdErrors.push(Array.prototype.join.call(arguments,' '));return c.apply(console,arguments)}})();</script>";

    const string ScriptsBlocked = "<meta http-equiv=\"Content-Security-Policy\" content=\"script-src 'none'\">";

    [Theory]
    [InlineData("ARCHITECTURE.html")]
    [InlineData("HOW_IT_WORKS.html")]
    public async Task EachDocumentReadsASectionAtATimeFindsEverySectionAndOpensEveryLinksTarget(string name)
    {
        var document = await File.ReadAllTextAsync(ReadDocument(name));
        var written = WrittenHeadings(document);
        var sections = written.Count(heading => !string.Equals(heading, "Contents", StringComparison.OrdinalIgnoreCase));
        var links = Regex.Matches(document, "href=\"#[^\"!][^\"]*\"").Count;

        // The populations, read from the file rather than from the reader: the guide's 13 sections and the architecture's
        // 23 beside its contents, and each one's "#id" links.
        Assert.True(sections >= 13, $"Read {sections} sections in {name}, expected at least 13.");
        Assert.True(links >= 50, $"Read {links} \"#id\" links in {name}, expected at least 50.");

        await using var browser = await PageBrowser.OpenAsync(Serving(name, ErrorProbe));

        Assert.True(browser is not null, $"no browser was found, so {name} went unread");

        // Each part read on a page of its own, so no one script runs past the browser's patience over the architecture.
        var read = new Dictionary<string, JsonElement>();

        foreach (var (part, steps) in ReaderParts)
        {
            var drive = ("(async () => {\n" + ReaderPrelude + steps + "\n})()")
                .Replace("__WRITTEN__", JsonSerializer.Serialize(written), StringComparison.Ordinal)
                .Replace("__ROW_SECTION__", JsonSerializer.Serialize(name == "ARCHITECTURE.html" ? "Component catalogue" : ""), StringComparison.Ordinal);
            string answered;

            try
            {
                answered = await browser.EvaluateAsync(ReaderOrigin + "/" + name, SiteCopy.Windows[0], drive);
            }
            catch (TimeoutException)
            {
                Assert.Fail($"reading {name}, its {part} ran past the browser's patience");
                throw;
            }

            using var parsed = JsonDocument.Parse(answered);

            read[part] = parsed.RootElement.Clone();

            Assert.Empty(read[part].GetProperty("faults").EnumerateArray().Select(fault => part + ": " + fault.GetString()));
            Assert.Empty(read[part].GetProperty("errors").EnumerateArray().Select(error => part + ": " + error.GetString()));
        }

        Assert.Equal(sections, read["sidebar"].GetProperty("sections").GetInt32());
        Assert.Equal(sections, read["search"].GetProperty("searched").GetInt32());
        Assert.Equal((links, links), (read["links"].GetProperty("links").GetInt32(), read["links"].GetProperty("landed").GetInt32()));
        Assert.True(name != "ARCHITECTURE.html" || read["sidebar"].GetProperty("parts").GetInt32() > 0, "the architecture's longest sections were not split into parts");
    }

    const string ReaderPrelude = """
          const written = __WRITTEN__;
          const rest = (ms) => new Promise((done) => setTimeout(done, ms));
          const txt = (node) => (node.textContent || '').replace(/\s+/g, ' ').trim();
          const shown = (node) => node.getClientRects().length > 0;
          const current = () => document.querySelector('.rd-page.cur');
          const go = async (hash) => {
            if (location.hash === hash) { return; }
            const moved = new Promise((done) => addEventListener('hashchange', done, { once: true }));
            location.hash = hash;
            await moved;
          };
          const faults = [];
          const started = performance.now();
          if (!document.documentElement.classList.contains('rd')) {
            return JSON.stringify({ faults: ['the reader did not start'], errors: window.rdErrors || [] });
          }
        """;

    // The four parts of a document's reading: every sidebar link opening its page alone; a phrase from each section found and
    // opened with its words marked, and a table row's snippet showing its cells separated, the architecture's from its
    // component catalogue; every "#id" link opening the page holding its target, by a press and by its address; and
    // "Whole page" showing every page, its h2s in their written order.
    static readonly (string Part, string Steps)[] ReaderParts =
    [
        ("sidebar", """
              let parts = 0;
              for (const link of [...document.querySelectorAll('.rd-side .rd-nav a')]) {
                const hash = link.getAttribute('href');
                await go(hash);
                const page = current();
                if (!page || page.dataset.key !== hash.slice(3) || !shown(page)) { faults.push('the sidebar\'s ' + hash + ' did not open its page'); }
                else if ([...document.querySelectorAll('.rd-page')].filter(shown).length !== 1) { faults.push(hash + ' was not shown alone'); }
                if (link.closest('.rd-nav ul')) { parts++; }
              }
              return JSON.stringify({ faults, errors: window.rdErrors, sections: document.querySelectorAll('.rd-side .rd-nav > li').length, parts, ms: performance.now() - started });
            """),
        ("search", """
              const input = document.querySelector('.rd-search input');
              const tops = [...document.querySelectorAll('.rd-page')].filter((page) => page.querySelector(':scope > h2.rd-title'));
              for (const top of tops) {
                const key = top.dataset.key;
                const own = (page) => page !== null && (page === top || page.dataset.key.startsWith(key + '.'));
                const held = [...document.querySelectorAll('.rd-page')].filter(own)
                  .flatMap((page) => [...page.querySelectorAll('p')])
                  .find((p) => !p.closest('table,figure,.fig,.rd-x,.rd-meta,.rd-crumbs,.rd-pn,.rd-grid,.rd-sublist') && txt(p).length >= 60);
                const phrase = held ? txt(held).split(' ').slice(0, 8).join(' ') : txt(top.querySelector(':scope > h2'));
                input.value = phrase;
                input.dispatchEvent(new Event('input', { bubbles: true }));
                await rest(300);
                const named = [...document.querySelectorAll('.rd-results a')].find((result) => (result.querySelector('small')?.textContent || '').startsWith(key + '  '));
                if (named) { named.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true })); }
                if (!named || !own(current()) || !current().querySelector('mark.rd-m')) { faults.push('a search for "' + phrase + '" did not open section ' + key + ' with the words marked'); }
              }
              const rowSection = __ROW_SECTION__;
              const rowTop = rowSection ? tops.find((top) => txt(top.querySelector(':scope > h2')).includes(rowSection)) : null;
              const rowPages = rowTop ? [...document.querySelectorAll('.rd-page')].filter((page) => page === rowTop || page.dataset.key.startsWith(rowTop.dataset.key + '.')) : [document];
              const row = rowPages.flatMap((page) => [...page.querySelectorAll('tr')])
                .find((tr) => [...tr.cells].filter((cell) => cell.tagName === 'TD' && txt(cell).length > 0).length >= 2 && txt(tr.cells[0]).length >= 3);
              let separated = '';
              if (!row) { faults.push('no table row with two filled cells was found' + (rowSection ? ' in ' + rowSection : '')); }
              else {
                const cells = [...row.cells].map(txt).filter((cell) => cell.length > 0);
                separated = cells[0] + ' · ' + cells[1];
                input.value = cells[0];
                input.dispatchEvent(new Event('input', { bubbles: true }));
                await rest(300);
                const snippets = [...document.querySelectorAll('.rd-results a span')].map((span) => span.textContent);
                if (!snippets.some((snippet) => snippet.includes(separated))) { faults.push('a search for "' + cells[0] + '" showed no snippet holding its row\'s cells separated, "' + separated + '"'); }
              }
              return JSON.stringify({ faults, errors: window.rdErrors, searched: tops.length, separated, ms: performance.now() - started });
            """),
        ("links", """
              const anchors = [...document.querySelectorAll('a[href^="#"]')].filter((a) => {
                const href = a.getAttribute('href');
                return href !== '#' && !href.startsWith('#!/') && !a.closest('.rd-rail,.rd-x-det,.rd-results');
              });
              let landed = 0;
              for (const a of anchors) {
                const id = decodeURIComponent(a.getAttribute('href').slice(1));
                const target = document.getElementById(id);
                a.click();
                const page = current();
                if (target && page && page.contains(target) && page.classList.contains('cur') && getComputedStyle(page).display !== 'none') { landed++; }
                else { faults.push('#' + id + ' did not open the page holding it'); }
              }
              for (const a of anchors.slice(0, 3)) {
                const target = document.getElementById(decodeURIComponent(a.getAttribute('href').slice(1)));
                await go('#!/');
                await go(a.getAttribute('href'));
                if (!current().contains(target)) { faults.push('opened by its address, ' + a.getAttribute('href') + ' did not open the page holding it'); }
              }
              return JSON.stringify({ faults, errors: window.rdErrors, links: anchors.length, landed, ms: performance.now() - started });
            """),
        ("whole page", """
              document.getElementById('rdAll').click();
              await rest(50);
              const hidden = [...document.querySelectorAll('.rd-page')].filter((page) => !shown(page)).length;
              if (hidden > 0) { faults.push('"Whole page" left ' + hidden + ' pages unshown'); }
              const heads = [...document.querySelectorAll('h2')].filter(shown).map(txt);
              if (JSON.stringify(heads) !== JSON.stringify(written)) { faults.push('"Whole page" showed ' + JSON.stringify(heads) + ' and the document is written ' + JSON.stringify(written)); }
              return JSON.stringify({ faults, errors: window.rdErrors, ms: performance.now() - started });
            """),
    ];

    [Theory]
    [InlineData("ARCHITECTURE.html")]
    [InlineData("HOW_IT_WORKS.html")]
    public async Task EachDocumentWithItsScriptsBlockedReadsAsItIsWritten(string name)
    {
        var written = WrittenHeadings(await File.ReadAllTextAsync(ReadDocument(name)));

        await using var browser = await PageBrowser.OpenAsync(Serving(name, ScriptsBlocked));

        Assert.True(browser is not null, $"no browser was found, so {name} went unread");

        const string Read = """
            (() => {
              const txt = (node) => (node.textContent || '').replace(/\s+/g, ' ').trim();
              const shown = (node) => node.getClientRects().length > 0;
              const main = document.querySelector('main');
              return JSON.stringify({
                reader: document.documentElement.classList.contains('rd') || document.querySelector('.rd-bar') !== null,
                main: main !== null && shown(main),
                heads: [...document.querySelectorAll('main h2')].filter(shown).map(txt),
              });
            })()
            """;

        using var read = JsonDocument.Parse(await browser.EvaluateAsync(ReaderOrigin + "/" + name, SiteCopy.Windows[0], Read));
        var root = read.RootElement;

        Assert.False(root.GetProperty("reader").GetBoolean(), $"the reader ran in {name} with its scripts blocked");
        Assert.True(root.GetProperty("main").GetBoolean(), $"{name}'s main was not shown with its scripts blocked");
        Assert.Equal(written, root.GetProperty("heads").EnumerateArray().Select(head => head.GetString()).ToArray());
    }
}
