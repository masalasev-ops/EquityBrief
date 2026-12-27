using EquityBrief.Api.Reading;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EquityBrief.Tests.Harness;

// The read surface hosted for the suite, its client naming a person's browser as a press on the page does, since from the
// second 23.10 correction of 2026-11-13 the read surface refuses a write from anything else.
// see: A write reaches the store only from a person's press on a page, and the read surface refuses one from a script or a headless browser
public abstract class PageFactory : WebApplicationFactory<ReadApi>
{
    public const string PageAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36";

    // Whether a page is read as it is sent, its words put into the set every page speaks, or as it was composed. A test of what
    // a page draws and where reads it as composed, so one page's test states its own words; the sweep over a constructed night
    // and the tests of the words themselves read every page as sent.
    // see: Every strategy has one name on every page from one list, and a stored row keeps the words it holds
    protected virtual bool AsSent => false;

    // Whether the pages draw the past tests a constructed store holds, whose runs are of days before the tests were corrected. A
    // test of what the site itself leaves out reads by the site's own rule.
    // see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
    protected virtual bool OldResults => true;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        if (!AsSent)
        {
            builder.ConfigureServices(services => services.AddSingleton(new SentPage(composed => composed)));
        }

        if (OldResults)
        {
            builder.ConfigureServices(services => services.AddSingleton(new OldResultsDrawn(true)));
        }

        return base.CreateHost(builder);
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", PageAgent);
    }
}
