namespace EquityBrief.Core.News;

// How long the store keeps an article and its label, which the night drops past it and an earlier night's pages say is gone.
// see: A news article is stored once per member with its admissibility judged, and a label is never overwritten
// see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
public static class NewsKept
{
    // A day past the window the labeller and the pages read.
    public const int Days = NewsLabelling.WindowDays + 1;

    // The first session whose articles the store still holds once the newest night has run.
    public static DateOnly From(DateOnly newest) => newest.AddDays(-Days);

    // How much of the window before a night the store still holds, read from the first session kept; all of it where none is
    // handed in, as on the newest night.
    public static NewsHeld Of(DateOnly night, DateOnly? keptFrom) =>
        keptFrom is not { } from || from <= night.AddDays(-NewsLabelling.WindowDays) ? NewsHeld.All
        : from <= night ? NewsHeld.Part
        : NewsHeld.None;
}

public enum NewsHeld
{
    All,
    Part,
    None,
}
