using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;

namespace EquityBrief.Api.Cloudflare;

// The server the read surface runs on when it writes the read-only copy: no socket and no port, each screen the copy holds
// handed to the surface's own request pipeline inside its own process and its answer read back, so the copy is drawn by
// the code that draws the live page and asks nothing of any network.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
public sealed class InProcessServer : IServer
{
    Func<string, IReadOnlyDictionary<string, string>?, Task<(int Status, string Body)>>? answer;

    public IFeatureCollection Features { get; } = new FeatureCollection();

    public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
        where TContext : notnull
    {
        answer = async (route, form) =>
        {
            var cut = route.IndexOf('?', StringComparison.Ordinal);
            var features = new FeatureCollection();
            var headers = new Microsoft.AspNetCore.Http.HeaderDictionary { ["Host"] = "copy.invalid" };
            var sent = form is null ? [] : System.Text.Encoding.UTF8.GetBytes(await new FormUrlEncodedContent(form).ReadAsStringAsync().ConfigureAwait(false));

            if (form is not null)
            {
                headers[Web.App.SinglePageApp.PassHeader] = Web.App.SinglePageApp.PassHeaderValue;
                headers["Content-Type"] = "application/x-www-form-urlencoded";
                headers.ContentLength = sent.Length;
            }

            using var body = new MemoryStream();
            var response = new HttpResponseFeature();

            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = form is null ? "GET" : "POST",
                Scheme = "http",
                Protocol = "HTTP/1.1",
                Path = cut < 0 ? route : route[..cut],
                QueryString = cut < 0 ? string.Empty : route[cut..],
                Headers = headers,
                Body = new MemoryStream(sent),
            });
            features.Set<IHttpResponseFeature>(response);
            features.Set<IHttpResponseBodyFeature>(new Microsoft.AspNetCore.Http.StreamResponseBodyFeature(body));

            var context = application.CreateContext(features);

            try
            {
                await application.ProcessRequestAsync(context).ConfigureAwait(false);
            }
            catch (Exception failed)
            {
                application.DisposeContext(context, failed);

                throw;
            }

            application.DisposeContext(context, null);

            return (response.StatusCode, System.Text.Encoding.UTF8.GetString(body.ToArray()));
        };

        return Task.CompletedTask;
    }

    // One route's answer, as the live shell would read it.
    public Task<(int Status, string Body)> AskAsync(string route) => Answer(route, null);

    // One press's answer, sent with the header every press of the page carries.
    public Task<(int Status, string Body)> PressAsync(Reading.SitePress press) => Answer(press.Route, press.Form);

    Task<(int Status, string Body)> Answer(string route, IReadOnlyDictionary<string, string>? form) =>
        answer?.Invoke(route, form) ?? throw new InvalidOperationException("The surface has not started on the in-process server.");

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
    }
}
