using System.Text;

namespace EquityBrief.Web.App;

// One step of the off-peak run as the queue page draws it: what it does, where it stands, and how long it took or has taken.
public sealed record OffPeakStepCell(string Words, string State, string Says);

// The off-peak run as the queue page draws it: whether one is going, what the newest came to in a sentence, its steps, the lines it
// printed with their times, and either that it can be started now or why it cannot.
public sealed record OffPeakPanel(bool Going, string Step, string Says, IReadOnlyList<OffPeakStepCell> Steps, IReadOnlyList<(string At, string Text)> Lines, bool CanStart, string Wait);

// The queue page's off-peak run: what it is doing now, step by step, the log it keeps and the press that starts one.
// see: The off-peak run is started from the queue page at any off-peak moment, and the page says its step and its log while it goes
public sealed partial class SinglePageApp
{
    // Where the page reads the run as it stands now, and where the press starts one.
    public const string OffPeakRoute = "/off-peak";

    public const string OffPeakStartRoute = "/off-peak/start";

    // How often the open page reads it, in milliseconds.
    public const int OffPeakEvery = 5000;

    // How many of the newest lines stand in view, the rest behind their count.
    public const int OffPeakLines = 10;

    public static string OffPeakRegion(OffPeakPanel panel)
    {
        var body = new StringBuilder();

        body.Append(Invariant($"<div class=\"off-peak\" data-off-peak=\"{(panel.Going ? "going" : "not")}\" data-step=\"{Escaped(panel.Step)}\">"));
        body.Append(Invariant($"<p class=\"op-now\" role=\"status\"><span class=\"status-pill {(panel.Going ? "live" : "idle")}\">{(panel.Going ? "Running" : "Not running")}</span> {Escaped(panel.Says)}</p>"));

        if (panel.CanStart)
        {
            body.Append(Invariant($"<form class=\"off-peak-control\" method=\"post\" action=\"{OffPeakStartRoute}\"><button type=\"submit\">Run it now</button></form>"));
        }

        if (panel.Wait.Length > 0)
        {
            body.Append(Invariant($"<p class=\"op-wait\">{Escaped(panel.Wait)}</p>"));
        }

        if (panel.Steps.Count > 0)
        {
            var steps = new StringBuilder("<ol class=\"op-steps\">");

            foreach (var step in panel.Steps)
            {
                steps.Append(Invariant($"<li data-state=\"{Escaped(step.State)}\"><span class=\"op-words\">{Escaped(step.Words)}</span> <span class=\"op-says\">{Escaped(step.Says)}</span></li>"));
            }

            steps.Append("</ol>");

            body.Append(panel.Going ? steps.ToString() : Invariant($"<details data-keep=\"steps\"><summary>Its steps</summary>{steps}</details>"));

            if (panel.Lines.Count == 0)
            {
                body.Append("<p class=\"degraded\" data-lines=\"0\">It has printed nothing yet. A step prints as it finishes a piece of work, so a long one can be quiet for minutes.</p>");
            }
            else
            {
                var newest = Lines(panel.Lines.Skip(Math.Max(0, panel.Lines.Count - OffPeakLines)));

                body.Append(panel.Going
                    ? Invariant($"<h3>Log</h3><p class=\"op-count\">Showing the newest {Math.Min(OffPeakLines, panel.Lines.Count)} of {panel.Lines.Count} {(panel.Lines.Count == 1 ? "line" : "lines")}</p>{newest}")
                    : string.Empty);

                if (!panel.Going || panel.Lines.Count > OffPeakLines)
                {
                    body.Append(Invariant($"<details data-keep=\"log\"><summary>{(panel.Going ? "All" : "Its log,")} {panel.Lines.Count} {(panel.Lines.Count == 1 ? "line" : "lines")}</summary>{Lines(panel.Lines)}</details>"));
                }
            }
        }

        body.Append("</div>");

        return Cards.Computed(
            "Off-peak run",
            body.ToString(),
            title: "What the off-peak run is doing",
            lede: "The work left for the cheap hours. It writes the queued reports once the news is labelled, then counts how past setups like each night's picks ended.",
            region: "off-peak");
    }

    static string Lines(IEnumerable<(string At, string Text)> lines) =>
        "<ol class=\"op-log\">" + string.Concat(lines.Select(line => Invariant($"<li><span class=\"op-at\">{Escaped(line.At)}</span> <span>{Escaped(line.Text)}</span></li>"))) + "</ol>";

    public static readonly string OffPeakScript = $$$"""
        // The off-peak run on the queue page: read every few seconds while the page is open and put in place of what stood, what a
        // reader opened staying open; the queue beneath is drawn again when the run moves to another step, starts or ends.
        let offPeakTimer = null;
        let offPeakStep = null;
        function watchOffPeak(view) {
          clearInterval(offPeakTimer);
          if (view !== 'queue') { offPeakStep = null; return; }
          const read = async () => {
            if (!location.hash.startsWith('{{{QueueRoute}}}')) { clearInterval(offPeakTimer); return; }
            try {
              const asked = await fetch('{{{OffPeakRoute}}}');
              if (!asked.ok) { return; }
              const drawn = document.createElement('div');
              drawn.innerHTML = await asked.text();
              const next = drawn.querySelector('section.card');
              const now = screen.querySelector('[data-off-peak]');
              const card = now ? now.closest('section.card') : null;
              if (!next || !card) { return; }
              for (const open of card.querySelectorAll('details[open]')) {
                const same = next.querySelector('details[data-keep="' + open.dataset.keep + '"]');
                if (same) { same.open = true; }
              }
              const stands = next.querySelector('[data-off-peak]');
              const step = stands.getAttribute('data-off-peak') + ' ' + stands.getAttribute('data-step');
              const moved = offPeakStep !== null && offPeakStep !== step;
              offPeakStep = step;
              if (next.outerHTML !== card.outerHTML) { card.replaceWith(next); }
              if (moved) { const kept = scrollY; await show(); scrollTo(0, kept); }
            } catch (error) { }
          };
          read();
          offPeakTimer = setInterval(read, {{{OffPeakEvery}}});
        }
        document.addEventListener('submit', async (event) => {
          const form = event.target;
          if (!(form instanceof HTMLFormElement) || !form.classList.contains('off-peak-control')) { return; }
          event.preventDefault();
          for (const button of form.querySelectorAll('button')) { button.disabled = true; button.textContent = 'Starting'; }
          const response = await fetch(form.getAttribute('action'), { method: 'POST', headers: { '{{{PassHeader}}}': '{{{PassHeaderValue}}}' } });
          const said = await response.text();
          const kept = scrollY;
          await redrawn(form, said);
          scrollTo(0, kept);
          const notice = document.createElement('div');
          notice.innerHTML = said;
          const region = screen.querySelector('[data-off-peak]');
          const drawn = notice.firstElementChild;
          if (drawn && region) { region.closest('section.card').before(drawn); }
        });
    """;
}
