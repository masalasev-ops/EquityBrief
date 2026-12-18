namespace EquityBrief.Api.Passes;

// What a request came to, and the line the page states beside the control either way.
public sealed record RequestWritten(bool Written, string Line);

// What a page's ask for a delayed quote came to: whether a row was written, the instant of the ask that stands for the
// name, and the line the reply carries.
public sealed record QuoteAsk(bool Written, DateTimeOffset AskedAt, string Line);

// One row of the queue, as a screen reads it, with the one section it asked for alone where it asked for one, and what
// the pass it settled under came to with the reason that pass's own row gives, where it wrote one.
public sealed record RequestRow(
    string Ticker,
    DateTimeOffset AskedAt,
    string AskedFrom,
    string Lane,
    string State,
    DateTimeOffset? SettledAt,
    string? RunId,
    string? Reason,
    string? Section = null,
    string? PassOutcome = null,
    string? PassReason = null);

// The words a request is written in, held apart from the statements that write
// them. The read surface and the worker both spell these states, and the surface
// is the one that owns the table's insert, so the vocabulary carries no
// statement of its own: a file holding a write is read as the writer of it, and
// a second writer of this table beside the one SCHEMA declares is the thing that
// would be wrong.
// see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
public static class ResearchRequests
{
    public const string Outstanding = "outstanding";
    public const string Writing = "writing";
    public const string Written = "written";
    public const string Refused = "refused";
    public const string Withdrawn = "withdrawn";

    public const string FromList = "list";
    public const string FromName = "name";

    // A request the night wrote, which waits for the off-peak run rather than starting a drain.
    public const string FromNight = "night";

    public const string Local = "local";

    // The lane a request carries. Every request is asked under the paid lane
    // until the local one is offered, which waits on the comparison that would
    // let it be chosen.
    public const string Paid = "paid";

    public const string Instant = "yyyy-MM-ddTHH:mm:ssZ";
}
