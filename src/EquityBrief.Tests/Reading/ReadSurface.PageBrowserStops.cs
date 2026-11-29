using System.Diagnostics;
using System.Net.WebSockets;
using EquityBrief.Api.Cloudflare;
using EquityBrief.Web.Cloudflare;
using Xunit;

namespace EquityBrief.Tests.Reading;

// From the 24.50 correction of 2026-11-29, on the operator's answer of that day: the browser the pages are laid out in is stopped,
// and its profile removed, when its socket reader fails, the reader's fault thrown after; and a send waiting on the reader fails
// as the reader stops rather than at the end of its wait.
public partial class ReadSurface
{
    [Fact]
    public async Task ABrowserWhoseSocketReaderFailsIsStoppedAndItsProfileRemoved()
    {
        var browser = await PageBrowser.OpenAsync(_ => Task.FromResult<(int Status, string Type, byte[] Body)?>(null));

        Assert.True(browser is not null, "no browser was found, so whether it is stopped went unread");

        using var started = Process.GetProcessById(browser.ProcessId);
        var profile = browser.Profile;
        var broken = new InvalidOperationException("the reader was made to fail");

        Assert.True(Directory.Exists(profile), "the browser's profile was not made, so its removal would read nothing");

        browser.Heard = heard =>
        {
            if (heard.TryGetProperty("id", out _))
            {
                throw broken;
            }
        };

        await Assert.ThrowsAsync<WebSocketException>(() => browser.EvaluateAsync("about:blank", SiteCopy.Windows[0], "'laid'"));

        var thrown = await Record.ExceptionAsync(async () => await browser.DisposeAsync());

        Assert.Same(broken, thrown);
        Assert.True(started.HasExited, "the browser was left running after its reader failed");
        Assert.False(Directory.Exists(profile), "the browser's profile was left behind after its reader failed");
    }
}
