using System.Collections.Concurrent;
using System.Globalization;
using EquityBrief.Web.Marks;

namespace EquityBrief.Api.Reading;

// From 24.56 a read that a drawing asks for more than once, or that Home, Plans and each plan's own page all ask for on the
// same night, answered once until the store's file is next written, every drawing and request sharing that answer: the site
// sweep found Home, Plans and each plan's page past 3 seconds on the operator's store, reading the same rows again a dozen
// times. An answer is kept by what was read, with what it was read for, the day the clock is in and the store's last write,
// so no page draws an answer older than the store or worked for another day; the few hundred asked for last are kept and an
// answer that failed is not.
// see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
public sealed partial class ReadApi
{
    const int AnswersKept = 400;

    // Every account on an index as of a night, worked by the core's one function over the one reader, as Home, Plans, Paper
    // trading and each plan's page each work them, once until the store is next written.
    public Task<EquityBrief.Core.Paper.PaperWorked> PaperWorkedAsync(string code, string name, bool large, DateOnly night, EquityBrief.Core.Cards.AccountSettings? settings, bool yours) =>
        KeptAsync(
            "paper-worked|" + code + "|" + night.DayNumber.ToString(CultureInfo.InvariantCulture) + "|" + settings + "|" + (yours ? "yours" : "example"),
            () => EquityBrief.Core.Paper.PaperWork.WorkAsync(Paper, code, name, large, night, settings, yours));

    // The accounts' sources on an index as of a night, once until the store is next written.
    public Task<EquityBrief.Core.Paper.PaperSources> PaperSourcesAsync(string code, string name, bool large, DateOnly night, bool yours) =>
        KeptAsync(
            "paper-sources|" + code + "|" + night.DayNumber.ToString(CultureInfo.InvariantCulture) + "|" + (yours ? "yours" : "example"),
            () => EquityBrief.Core.Paper.PaperWork.SourcesAsync(Paper, code, name, large, night, yours));

    // The AI stock picker's view of an index as one kind of page draws it, every account of it walked once until the store is next
    // written: Home, Paper trading's Accounts and each of the picker's own pages ask for it on every draw, under each filter and
    // each page of a list. Everything the build is handed that the store does not hold is in the name.
    // see: The AI stock picker's accounts are walked once for every page that draws them until the store is next written
    public Task<EquityBrief.Web.App.JudgeView> PickerViewAsync(string code, EquityBrief.Core.Cards.AccountSettings settings, bool withRules, DateOnly? drawnNight, bool tiles, bool copying, Func<Task<EquityBrief.Web.App.JudgeView>> build) =>
        KeptAsync(
            string.Create(CultureInfo.InvariantCulture, $"picker-view|{code}|{settings}|{(withRules ? "rules" : "no-rules")}|{drawnNight?.DayNumber}|{(tiles ? "tiles" : "no-tiles")}|{(copying ? "copy" : "app")}"),
            build);

    // Everything an index's pages draw of its accounts as of a night, worked once until the store is next written: one drawing
    // of Home or Plans asks for it up to three times, under its line, the fundamentals' card and its own figures. The settings
    // the accounts are walked on and those each order's state is read on are both in the name.
    // see: Paper trading's accounts and a heavyweight's standing tonight are worked by one function in the core when a page is read
    public Task<T> AccountsAsync<T>(string code, DateOnly night, EquityBrief.Core.Cards.AccountSettings? settings, EquityBrief.Core.Cards.AccountSettings states, bool copying, Func<Task<T>> build)
        where T : class =>
        KeptAsync(
            string.Create(CultureInfo.InvariantCulture, $"accounts|{code}|{night.DayNumber}|{settings}|{states}|{(copying ? "copy" : "app")}"),
            build);

    // Each reason's record over every night the store holds, as Tonight and the Run page each draw it, worked once until the
    // store is next written: it reads every listing's stored reasons.
    public Task<IReadOnlyList<ReasonRecord>> ReasonRecordsAsync() =>
        KeptAsync("reason-records", async () => RunScreen.Records(await ListingsAsync(), RunScreen.Resolved(await ForwardReturnsAsync())));

    // Every stored session written before the earnings correction, read off the same rows and kept with them.
    public Task<IReadOnlyList<DateOnly>> SessionsBeforeTheCorrectionAsync() =>
        KeptAsync("sessions-before-the-correction", async () => TonightScreen.WrittenBeforeTheCorrection(await ListingsAsync()));

    static readonly ConcurrentDictionary<(string File, string What, DateTime Written), KeptAnswer> Answers = new();

    static long asked;

    // An answer with when it was last asked for, counted in asks, so the one let go past the number kept is the one no page has
    // asked for longest: the accounts every view of a page reads stand however many stocks' pages are drawn between two of them.
    sealed class KeptAnswer(Func<Task<object>> read)
    {
        readonly Lazy<Task<object>> answer = new(read);
        long last = Interlocked.Increment(ref asked);

        public long Last => Interlocked.Read(ref last);

        public Task<object> Asked()
        {
            Interlocked.Exchange(ref last, Interlocked.Increment(ref asked));

            return answer.Value;
        }
    }

    // What is kept over this store now, by name; and every answer over it but those named let go, so the rows read for an earlier
    // night's screens are not held once they are drawn while the newest night's, which every plan's page reads, still are.
    public IReadOnlySet<string> KeptNow() => Answers.Keys.Where(key => key.File == databaseFile).Select(key => key.What).ToHashSet(StringComparer.Ordinal);

    public void LetGo(IReadOnlySet<string> but)
    {
        foreach (var kept in Answers.Keys.Where(key => key.File == databaseFile && !but.Contains(key.What)).ToArray())
        {
            Answers.TryRemove(kept, out _);
        }
    }

    async Task<T> KeptAsync<T>(string what, Func<Task<T>> read)
        where T : class
    {
        // The day the clock is in is part of what was read, since a read worked as of today answers differently tomorrow; and so
        // is what was left out of it, so an answer worked with a strategy or a setting is never given to an asker that leaves it
        // out.
        var key = (databaseFile, what + "|" + clock.SessionDateAt(clock.UtcNow).DayNumber.ToString(CultureInfo.InvariantCulture) + "|" + EquityBrief.Data.PaperReads.LeftOutNow, File.GetLastWriteTimeUtc(databaseFile));
        var kept = Answers.GetOrAdd(key, _ => new KeptAnswer(async () => await read()));
        var answer = kept.Asked();

        if (Answers.Count > AnswersKept || Answers.Keys.Any(other => other.File == databaseFile && other.Written < key.Item3))
        {
            foreach (var stale in Answers.Keys.Where(other => other.File == databaseFile && other.Written < key.Item3).ToArray())
            {
                Answers.TryRemove(stale, out _);
            }

            foreach (var oldest in Answers.Keys.Where(other => other != key).OrderBy(other => Answers.TryGetValue(other, out var one) ? one.Last : 0).Take(Math.Max(0, Answers.Count - AnswersKept)).ToArray())
            {
                Answers.TryRemove(oldest, out _);
            }
        }

        // An answer that failed is not kept, so the next read reads it again.
        _ = answer.ContinueWith(_ => Answers.TryRemove(key, out var _), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        return (T)await answer;
    }
}
