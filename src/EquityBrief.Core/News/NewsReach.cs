namespace EquityBrief.Core.News;

// How far back from the newest night whose news was counted a stored story is read. Every story and its label are kept for good,
// and everything that reads news reads these days of them alone, so an earlier night's pages draw part of its thirty days or none.
// see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
// see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
public static class NewsReach
{
    // A day past the window the labeller and the pages read.
    public const int Days = NewsLabelling.WindowDays + 1;

    // The first session whose stories are read once the newest night has run.
    public static DateOnly From(DateOnly newest) => newest.AddDays(-Days);

    // How much of the window before a night is read, from the first session read; all of it where none is handed in, as on the
    // newest night.
    public static NewsHeld Of(DateOnly night, DateOnly? readFrom) =>
        readFrom is not { } from || from <= night.AddDays(-NewsLabelling.WindowDays) ? NewsHeld.All
        : from <= night ? NewsHeld.Part
        : NewsHeld.None;
}

public enum NewsHeld
{
    All,
    Part,
    None,
}
