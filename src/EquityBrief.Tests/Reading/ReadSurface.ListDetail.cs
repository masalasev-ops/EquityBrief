using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Web.Cloudflare;
using EquityBrief.Web.Marks;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the operator's order of 2026-12-02, Stage E, item 16: a plan opens on the filter that holds it, its row marked and in view
// and its header saying where it sits; every filter and every plan has an address of its own; and going back returns to the same
// filter, plan and scroll. Drawn so by the address, and moved so by one script any list with its detail beside it is drawn with.
// see: A plan opens on the filter that holds it with its row marked and its place said, and every filter and plan has an address of its own
public partial class ReadSurface
{
    // Five plans worked by hand: N1 new; W1 to W7 waiting, W2 held again under another setup; H1 held.
    static PlanEntryView[] ListedPlans() =>
    [
        new(PlanEntryView.New, "breakout", "N1"),
        .. Enumerable.Range(1, 7).Select(at => new PlanEntryView(PlanEntryView.Waiting, "pullback", "W" + at)),
        new(PlanEntryView.Held, "drift", "H1"),
        new(PlanEntryView.Held, "drift", "W2"),
    ];

    static string PlansDrawn(string? named, PlansAsked? asked = null) =>
        WebUtility.HtmlDecode(new MarkRenderer().EveryPlan(ListedPlans(), new DateOnly(2026, 12, 2), "400", named, asked: asked));

    static (string List, string Row, string Place, string Previous, string Next, int Shown) PlansRead(string page)
    {
        var article = Regex.Match(page, "<article class=\"pl-plan[^\"]* on\".*?</article>", RegexOptions.Singleline).Value;
        string Step(int step) => Regex.Match(article, $"<(?:a|span) class=\"ld-step\" data-ld-step=\"{step}\"(?: href=\"([^\"]*)\"| aria-disabled=\"true\")>").Groups[1].Value;

        return (
            Assert.Single(Regex.Matches(page, "<(?:a|button)[^>]* class=\"on\" aria-selected=\"true\" data-ld-list=\"([a-z]+)\"")).Groups[1].Value,
            Assert.Single(Regex.Matches(page, "<a class=\"pl-row on[^\"]*\" href=\"([^\"]*)\"[^>]* aria-current=\"true\"")).Groups[1].Value,
            Regex.Match(article, "<span data-ld-at>(.*?)</span>").Groups[1].Value,
            Step(-1),
            Step(1),
            Regex.Matches(page, "<a class=\"pl-row[^>]*>").Count(row => !row.Value.EndsWith(" hidden>", StringComparison.Ordinal)));
    }

    [Fact]
    public void APlansAddressSelectsTheFilterThatHoldsItMarksItsRowAndSaysItsPlace()
    {
        // The list's own address: every plan, the first chosen.
        Assert.Equal(("all", "#/plans/N1?universe=400", "All · 1 of 10", "", "#/plans/W1?universe=400&list=all", 10), PlansRead(PlansDrawn(null)));

        // A waiting order past the five the list folds: its filter, its place among the seven, the list unfolded.
        var waiting = PlansDrawn("W6");

        Assert.Equal(("waiting", "#/plans/W6?universe=400", "Waiting to buy · 6 of 7", "#/plans/W5?universe=400", "#/plans/W7?universe=400", 7), PlansRead(waiting));
        Assert.Contains("<div class=\"pl-list all\"", waiting, StringComparison.Ordinal);

        // At either end one step alone.
        Assert.Equal(("new", "#/plans/N1?universe=400", "New · 1 of 1", "", "", 1), PlansRead(PlansDrawn("N1")));

        // Every plan kept as the filter by the address, and a filter's own address opening its first.
        Assert.Equal(("all", "#/plans/W6?universe=400", "All · 7 of 10", "#/plans/W5?universe=400&list=all", "#/plans/W7?universe=400&list=all", 10), PlansRead(PlansDrawn("W6", new PlansAsked("all"))));
        Assert.Contains("<div class=\"pl-list all\"", PlansDrawn("W6", new PlansAsked("all")), StringComparison.Ordinal);
        Assert.Contains("<div class=\"pl-list\"", PlansDrawn("W5", new PlansAsked("all")), StringComparison.Ordinal);
        Assert.Equal(("held", "#/plans/H1?universe=400", "Already held · 1 of 2", "", "#/plans/W2?universe=400&of=held-drift", 2), PlansRead(PlansDrawn(null, new PlansAsked("held"))));

        // A stock the list holds twice opens its first by its ticker and its second by the entry beside it.
        Assert.Equal("Waiting to buy · 2 of 7", PlansRead(PlansDrawn("W2")).Place);
        Assert.Equal(("held", "#/plans/W2?universe=400&of=held-drift", "Already held · 2 of 2", "#/plans/H1?universe=400", "", 2), PlansRead(PlansDrawn("W2", new PlansAsked(Of: "held-drift"))));

        // An earlier night's page keeps its own address, and a filter the list does not know is every plan.
        var past = PlansDrawn("W6", new PlansAsked(Past: new DateOnly(2026, 12, 1)));

        Assert.Equal("#/night/2026-12-01?universe=400&plan=W6", PlansRead(past).Row);
        Assert.Contains("data-ld=\"#/night/2026-12-01?universe=400\"", past, StringComparison.Ordinal);
        Assert.Equal("all", PlansRead(PlansDrawn(null, new PlansAsked("nothing"))).List);

        // Each filter a link to its own address, one holding nothing no link.
        Assert.Contains("data-ld-list=\"waiting\" data-ld-words=\"Waiting to buy\" href=\"#/plans?universe=400&list=waiting\"", waiting, StringComparison.Ordinal);
        Assert.Contains("data-ld-list=\"bought\" data-ld-words=\"Bought today\" disabled", waiting, StringComparison.Ordinal);
    }

    // A list of 40 waiting orders taller than its box, in a browser: the plan opened far down it has its row in view, as COP's had not;
    // a step keeps the next in view; and back returns to the row with the list where it was scrolled to.
    [Fact]
    public async Task AnOpenedPlansRowIsScrolledIntoViewAndBackReturnsToWhereTheListStood()
    {
        PlanEntryView[] plans = [.. Enumerable.Range(1, 40).Select(at => new PlanEntryView(PlanEntryView.Waiting, "pullback", "W" + at))];
        var shell = new SinglePageApp().Shell("EquityBrief");

        Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            var asked = new Uri(url);
            var named = Regex.Match(asked.Query, "plan=([A-Z0-9]+)").Groups[1].Value;

            return Task.FromResult<(int Status, string Type, byte[] Body)?>(
                !url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal) ? null
                : asked.AbsolutePath == "/" ? (200, "text/html; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(shell))
                : asked.AbsolutePath == "/screens/tonight" ? (200, "text/html; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(new MarkRenderer().EveryPlan(plans, new DateOnly(2026, 12, 2), "500", named.Length == 0 ? null : named)))
                : null);
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the list went unscrolled");

        const string Drive = """
            (async () => {
              const until = async (ready) => { for (let tries = 0; tries < 300; tries++) { if (ready()) { return; } await new Promise((done) => setTimeout(done, 50)); } throw new Error('the list was not drawn'); };
              const rest = () => new Promise((done) => setTimeout(done, 150));
              await until(() => document.querySelector('[data-ld-row].on'));
              await rest();
              const list = document.querySelector('[data-ld-rows]');
              const read = () => {
                const box = list.getBoundingClientRect();
                const row = document.querySelector('[data-ld-row].on');
                const at = row.getBoundingClientRect();
                return { ticker: row.getAttribute('data-ticker'), seen: at.top >= box.top - 1 && at.bottom <= box.bottom + 1, top: Math.round(list.scrollTop) };
              };
              const opened = read();
              list.scrollTop = list.scrollTop + 20;
              await rest();
              const left = read();
              document.querySelectorAll('[data-ld-row]')[33].click();
              await rest();
              list.scrollTop = list.scrollHeight;
              await rest();
              const other = read();
              history.back();
              await rest();
              return JSON.stringify({ opened: opened, left: left, other: other, back: read(), tall: list.scrollHeight > list.clientHeight });
            })()
            """;

        using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/#/plans/W30", SiteCopy.Windows[0], Drive));
        JsonElement Step(string name) => driven.RootElement.GetProperty(name);

        Assert.True(driven.RootElement.GetProperty("tall").GetBoolean(), "the list stands whole, so nothing is scrolled");
        Assert.Equal(("W30", true), (Step("opened").GetProperty("ticker").GetString(), Step("opened").GetProperty("seen").GetBoolean()));
        Assert.True(Step("opened").GetProperty("top").GetInt32() > 0);
        Assert.Equal("W34", Step("other").GetProperty("ticker").GetString());
        Assert.NotEqual(Step("left").GetProperty("top").GetInt32(), Step("other").GetProperty("top").GetInt32());
        Assert.Equal(("W30", Step("left").GetProperty("top").GetInt32()), (Step("back").GetProperty("ticker").GetString(), Step("back").GetProperty("top").GetInt32()));
    }

    // In a browser over the constructed night, as the operator opened COP's on 2 Dec 2026: from Home's "See the plan" the waiting
    // order opens on Waiting to buy with its row marked and in view and its place said; a step moves the list and the address with
    // it; back returns to it and then to Home; a filter takes its own address; and the marks a press moves are the ones the same
    // address is drawn with.
    [Fact]
    public async Task APlanOpenedFromHomeOpensOnItsFilterAndBackReturnsToHome()
    {
        using var store = PlanTradesStore();

        MetAgainCard(store);

        using var host = new Host(store.Root);
        using var client = host.CreateClient();

        async Task<(int Status, string Type, byte[] Body)?> Answer(string url)
        {
            if (!url.StartsWith(PlansOrigin + "/", StringComparison.Ordinal))
            {
                return null;
            }

            using var response = await client.GetAsync(new Uri(url).PathAndQuery);

            return ((int)response.StatusCode, response.Content.Headers.ContentType?.ToString() ?? "text/html; charset=utf-8", await response.Content.ReadAsByteArrayAsync());
        }

        await using var browser = await PageBrowser.OpenAsync(Answer);

        Assert.True(browser is not null, "no browser was found, so the plans' list went undriven");

        const string Drive = """
            (async () => {
              const until = async (what, ready) => { for (let tries = 0; tries < 300; tries++) { if (ready()) { return; } await new Promise((done) => setTimeout(done, 50)); } throw new Error('waited for ' + what); };
              const read = () => {
                const box = document.querySelector('[data-ld]');
                const row = box.querySelector('[data-ld-row].on');
                const list = box.querySelector('[data-ld-rows]').getBoundingClientRect();
                const at = row.getBoundingClientRect();
                const open = box.querySelector('.pl-plan.on');
                return { hash: location.hash, list: box.querySelector('[data-ld-list].on').getAttribute('data-ld-list'), ticker: row.getAttribute('data-ticker'), open: open.getAttribute('data-plan'),
                  place: open.querySelector('[data-ld-at]').textContent, seen: at.height > 0 && at.top >= list.top - 1 && at.bottom <= list.bottom + 1, rows: [...box.querySelectorAll('[data-ld-row]')].filter((one) => !one.hidden).length,
                  marked: box.querySelectorAll('[data-ld-row].on').length };
              };
              const steps = [];
              const opens = (hash) => until(hash, () => location.hash === hash && document.querySelector('[data-ld] .pl-plan.on') && document.querySelector('[data-ld-row].on'));
              await until('a waiting card', () => document.querySelector('.wo-card a[href^="#/plans/"]'));
              const link = document.querySelector('.wo-card a[href^="#/plans/"]');
              const address = link.getAttribute('href');
              const home = location.hash;
              link.click();
              await opens(address);
              await until('the list', () => !!document.querySelector('[data-ld-at]'));
              steps.push(read());
              document.querySelector('[data-ld-list="all"]').click();
              const every = location.hash;
              steps.push(read());
              document.querySelector('.pl-plan.on a[data-ld-step="1"]').click();
              steps.push(read());
              history.back();
              await until('the list again', () => location.hash === every && read().place.endsWith('1 of ' + read().rows));
              steps.push(read());
              history.back();
              await opens(address);
              steps.push(read());
              history.back();
              await until('Home', () => location.hash === home && document.querySelector('.wo-card'));
              steps.push({ hash: location.hash });
              return JSON.stringify({ address: address, home: home, steps: steps });
            })()
            """;

        foreach (var window in SiteCopy.Windows)
        {
            using var driven = JsonDocument.Parse(await browser.EvaluateAsync(PlansOrigin + "/" + SinglePageApp.HomeRoute + "?universe=400", window, Drive));
            var address = driven.RootElement.GetProperty("address").GetString()!;
            var ticker = address["#/plans/".Length..].Split('?')[0];
            var steps = driven.RootElement.GetProperty("steps").EnumerateArray().ToArray();

            string Of(int step, string name) => steps[step].GetProperty(name).ToString();

            // Opened from Home: on the order's own filter, its row the one marked.
            Assert.Equal((address, "waiting", ticker, ticker, "1"), (Of(0, "hash"), Of(0, "list"), Of(0, "ticker"), Of(0, "open"), Of(0, "marked")));
            Assert.Equal($"Waiting to buy · 1 of {Of(0, "rows")}", Of(0, "place"));

            // Every plan, its first chosen; then the one after it, its address keeping the filter.
            Assert.Equal(("#/plans?universe=400", "all"), (Of(1, "hash"), Of(1, "list")));
            Assert.StartsWith("All · 1 of ", Of(1, "place"), StringComparison.Ordinal);
            Assert.StartsWith("All · 2 of ", Of(2, "place"), StringComparison.Ordinal);
            Assert.Equal(("#/plans/" + Of(2, "ticker") + "?universe=400&list=all", Of(2, "ticker"), "all"), (Of(2, "hash"), Of(2, "open"), Of(2, "list")));

            // Back once, and again to the order as Home opened it, and again to Home.
            Assert.Equal((Of(1, "place"), Of(1, "ticker")), (Of(3, "place"), Of(3, "ticker")));
            Assert.Equal((Of(0, "place"), Of(0, "list"), Of(0, "ticker")), (Of(4, "place"), Of(4, "list"), Of(4, "ticker")));
            Assert.Equal(driven.RootElement.GetProperty("home").GetString(), Of(5, "hash"));

            // Beside the list at a desktop's width the marked row stands in view; on a phone the plan is full screen over it.
            if (!window.Mobile)
            {
                Assert.All(steps.Take(5), step => Assert.True(step.GetProperty("seen").GetBoolean(), step.ToString()));
            }
        }
    }
}
