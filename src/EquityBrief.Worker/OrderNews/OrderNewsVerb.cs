using System.Globalization;
using EquityBrief.Core.Cards;
using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Quotes;
using EquityBrief.Core.Releases;
using EquityBrief.Core.Time;
using EquityBrief.Data;

namespace EquityBrief.Worker.OrderNews;

// How the read before a buy is started: with no option the orders it would read, printed with nothing asked; '--word' the
// morning's own read, from 8:30 am on a trading day to 9:25 am; '--now' a read by hand at any hour, of the day's orders until its
// close and the next day's after it; '--pin' a version of the question; '--paper-trades' the steps of its trial;
// '--answers-from' what the newest reading of the paper trades over a copy of the store answered, brought into this one;
// '--members' the company reports of every stock in the three indexes read for a buyout, with the word; and '--hold' a strategy's
// order kept from buying today on the operator's word.
// see: A buyout stops the AI stock picker's buys and those of every account it is compared with
// see: The operator's word holds a strategy's order from buying for one day, written beside the morning's answer and never over it
// see: The morning read runs at 8:30 am New York time as a fourth start of the price check task
// see: The news question is tried on every paper trade before it stops a buy
public static class OrderNewsVerb
{
    public const string PaperTrades = "--paper-trades";

    public const string AnswersFrom = "--answers-from";

    public const string Hold = "--hold";

    public const string Members = "--members";

    const string Word = BroughtRows.Word;

    static readonly VerbForm[] Reads = [new(Word, [], [], [Word]), new("--now", [], [], ["--now"]), new("--pin", [], [], ["--pin"])];

    static readonly VerbForm[] Trial = [new(PaperTrades, [], ["--text", "--ticker", "--marks", "--since", "--version"], [PaperTrades, Word, "--fetch", "--draw", "--tally"])];

    static readonly VerbForm[] Brings = [new(AnswersFrom, [AnswersFrom], [], [Word])];

    static readonly VerbForm[] EveryMember = [new(Members, [], [], [Members, Word])];

    static readonly VerbForm[] Holds = [new(Hold, [Hold, "--index", "--strategy", "--why"], [], [Word])];

    public static async Task<int> RunAsync(string[] args, OrderNewsReader reader, IClock clock, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        var now = clock.UtcNow;
        var today = clock.SessionDateAt(now);

        if (args.Length == 1)
        {
            await ListAsync(reader, DayOf(now, clock), output, cancellation);

            return 0;
        }

        var (form, refusal) = VerbArguments.FormOf(
            args,
            VerbArguments.Has(args, PaperTrades) ? Trial : VerbArguments.Has(args, AnswersFrom) ? Brings : VerbArguments.Has(args, Hold) ? Holds : VerbArguments.Has(args, Members) ? EveryMember : Reads);

        if (form is null)
        {
            await error.WriteLineAsync($"{OrderNewsReader.Stage}: {refusal}");

            return 1;
        }

        if (form.Flag == PaperTrades)
        {
            return await TrialAsync(args, reader, output, error, cancellation);
        }

        if (form.Flag == AnswersFrom)
        {
            return await reader.BringAsync(VerbArguments.Value(args, AnswersFrom)!, VerbArguments.Has(args, Word), output, error, cancellation) ? 0 : 1;
        }

        if (form.Flag == Hold)
        {
            var named = new NamedOrder(VerbArguments.Value(args, "--index")!, VerbArguments.Value(args, "--strategy")!, VerbArguments.Value(args, Hold)!);

            return await reader.HoldAsync(named, VerbArguments.Value(args, "--why")!, VerbArguments.Has(args, Word), output, error, cancellation) ? 0 : 1;
        }

        if (form.Flag == Members)
        {
            return await MembersAsync(reader, VerbArguments.Has(args, Word), output, cancellation);
        }

        if (form.Flag == "--pin")
        {
            await reader.PinAsync(output, cancellation);

            return 0;
        }

        if (form.Flag == "--now")
        {
            return (await reader.ReadAsync(DayOf(now, clock), OrderNewsReader.Hand, null, output, cancellation)).Stop is null ? 0 : 1;
        }

        if (ReleaseCalendar.Exchange.IsSession(today) != true)
        {
            await output.WriteLineAsync(FormattableString.Invariant($"{OrderNewsReader.Stage}: {today:yyyy-MM-dd} is no trading day, so nothing is asked"));

            return 0;
        }

        if (now < OrderNewsDays.At(today, OrderNewsDays.ReadsFrom, clock.SessionZone))
        {
            await error.WriteLineAsync($"{OrderNewsReader.Stage}: the morning's read begins at 8:30 am in New York, so nothing is asked before it; '--now' reads at any hour");

            return 1;
        }

        return await reader.MorningAsync(today, output, error, cancellation);
    }

    // The price checks' task started before the first check of a trading day, which is its morning's read: from its time, or the few
    // minutes ahead of it a scheduler may start a job. Without the word it lists the orders and asks nothing.
    public static async Task<int> BeforeTheChecksAsync(OrderNewsReader reader, IClock clock, bool word, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        var now = clock.UtcNow;
        var today = clock.SessionDateAt(now);

        if (!word)
        {
            await ListAsync(reader, today, output, cancellation);

            return 2;
        }

        if (!OrderNewsDays.MayBegin(today, now, clock.SessionZone))
        {
            await error.WriteLineAsync($"{OrderNewsReader.Stage}: the morning's read begins at 8:30 am in New York and the day's first price check at 10 am, so nothing is asked before them");

            return 1;
        }

        return await reader.MorningAsync(today, output, error, cancellation);
    }

    // The day a read by hand is for: today until its close, and the next trading day from then on.
    public static DateOnly DayOf(DateTimeOffset at, IClock clock)
    {
        var today = clock.SessionDateAt(at);

        return RegularSession.On(today, clock.SessionZone) is { } session && at < session.Close ? today : ReleaseCalendar.Exchange.SessionAfter(today)!.Value;
    }

    static async Task ListAsync(OrderNewsReader reader, DateOnly day, TextWriter output, CancellationToken cancellation)
    {
        var (orders, night) = await reader.OrdersAsync(day, cancellation);

        await output.WriteLineAsync(FormattableString.Invariant($"{OrderNewsReader.Stage}: {orders.Count} order(s) of {orders.Select(order => order.Ticker).Distinct(StringComparer.Ordinal).Count()} stock(s) could buy on {day:yyyy-MM-dd}, as the night of {night:yyyy-MM-dd} left them; nothing is asked"));

        foreach (var order in orders)
        {
            var price = order.Price is { } at ? (order.Ranged ? "at $" + at.ToString("0.00", CultureInfo.InvariantCulture) + " or less" : "at $" + at.ToString("0.00", CultureInfo.InvariantCulture)) : "at the next open";

            await output.WriteLineAsync(FormattableString.Invariant($"  {order.Ticker,-6} {OrderChanges.AsDrawn(order.Who)}, picked {order.Listed:d MMM}, buys {price} to {order.LastDay:d MMM}; news from {OrderNewsDays.From(order.Listed):d MMM}") + (order.Stops ? string.Empty : "; held by a buyout alone"));
        }
    }

    // The members whose company reports are read for a buyout: how many there are and which have no number at the SEC, asking
    // nothing, and with the word each of them read, however long the reports of the years before take.
    static async Task<int> MembersAsync(OrderNewsReader reader, bool word, TextWriter output, CancellationToken cancellation)
    {
        if (word)
        {
            return (await reader.MembersAsync(null, output, cancellation: cancellation)).Stop is null ? 0 : 1;
        }

        var (members, before) = await reader.MembersToReadAsync(cancellation);
        string[] none = [.. members.Where(member => member.Cik is null).Select(member => member.Ticker)];

        await output.WriteLineAsync(
            FormattableString.Invariant($"{OrderNewsReader.MembersStage}: {members.Count - none.Length} of the {members.Count} stocks in the three indexes have a number at the SEC to read their company reports by")
            + (none.Length == 0 ? string.Empty : ", all but " + string.Join(", ", none))
            + (before ? "; each trading morning reads what is new after its orders' own read" : "; none has been read through yet, so no morning reads them until this is run with '--word'")
            + "; nothing is asked");

        return 0;
    }

    // One step of the trial a run: what stands and is still to ask with no step named.
    static async Task<int> TrialAsync(string[] args, OrderNewsReader reader, TextWriter output, TextWriter error, CancellationToken cancellation)
    {
        var (fetch, draw, tally, word, text) = (VerbArguments.Has(args, "--fetch"), VerbArguments.Has(args, "--draw"), VerbArguments.Has(args, "--tally"), VerbArguments.Has(args, Word), VerbArguments.Value(args, "--text"));

        if (new[] { fetch, draw, tally, text is not null }.Count(named => named) > 1 || (word && (draw || tally || text is not null)) || (text is null) != (VerbArguments.Value(args, "--ticker") is null))
        {
            await error.WriteLineAsync($"{OrderNewsReader.Stage}: the trial takes one step a run: '--fetch {Word}', '--draw', '--text <number> --ticker <stock>', '{Word}' to read, or '--tally --marks <file>'");

            return 1;
        }

        if (draw)
        {
            return await reader.TrialDrawAsync(output, cancellation) ? 0 : 1;
        }

        if (text is not null)
        {
            return await reader.TrialTextAsync(VerbArguments.Value(args, "--ticker")!, text, output, cancellation) ? 0 : 1;
        }

        if (tally)
        {
            return await TallyAsync(args, reader, output, error, cancellation);
        }

        if (!word)
        {
            await reader.TrialPlanAsync(output, cancellation);

            return 0;
        }

        return await (fetch ? reader.TrialFetchAsync(output, cancellation) : reader.TrialReadAsync(output, cancellation)) ? 0 : 1;
    }

    static async Task<int> TallyAsync(string[] args, OrderNewsReader reader, TextWriter output, TextWriter error, CancellationToken cancellation)
    {
        DateOnly? since = null;
        long? version = null;

        if (VerbArguments.Value(args, "--since") is { } from)
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                await error.WriteLineAsync($"{OrderNewsReader.Stage}: '--since {from}' is not a date in yyyy-MM-dd");

                return 1;
            }

            since = day;
        }

        if (VerbArguments.Value(args, "--version") is { } named)
        {
            if (!long.TryParse(named, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                await error.WriteLineAsync($"{OrderNewsReader.Stage}: '--version {named}' is not a version's number");

                return 1;
            }

            version = number;
        }

        try
        {
            var marks = VerbArguments.Value(args, "--marks") is { } file ? TrialMark.Read(await File.ReadAllLinesAsync(file, cancellation)) : [];

            return await reader.TrialTallyAsync(marks, since, version, output, cancellation) ? 0 : 1;
        }
        catch (Exception unread) when (unread is FormatException or IOException)
        {
            await error.WriteLineAsync($"{OrderNewsReader.Stage}: the marks could not be read: {unread.Message}");

            return 1;
        }
    }
}
