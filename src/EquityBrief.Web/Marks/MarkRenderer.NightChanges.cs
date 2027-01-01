using System.Text;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Prices;

namespace EquityBrief.Web.Marks;

// One line of what changed on a night: the change, the account it happened in and the stock's company.
// A rule's sale carries its result as its account holds it, which the line draws in place of the night's own figure.
// see: A trade's cost and result are the account's own on every page, its prices drawn to the cent beside them
public sealed record NightChangeLine(NightChange Change, string Account, string? Company, decimal? Result = null)
{
    // The sale as its account's statement holds it, whose per cent of cost the line draws beside its money.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public StatementTrade? Stated { get; init; }

    // The order or trade as its own row stands now, which the line's link opens: as the night drawn left it, and for a night gone by as
    // the newest one holds it. None where no page draws a row for it any more.
    // see: A trade's link opens the page of the account that holds it, at that trade
    public OrderStatus? Stands { get; init; } = Change.State;
}

// What changed between two nights on an index: its lines in the order they are drawn, and what the closed and the open trades of
// the accounts counted made or lost on the day beside the index's own move; the money none where no account was walked. Whether
// they are the AI stock picker's accounts or the rules' and the operator's own trades, each a page of its own.
// see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
public sealed record NightChangesView(string Index, DateOnly Night, DateOnly Previous, IReadOnlyList<NightChangeLine> Lines, (decimal Closed, decimal Open)? Day, double? IndexMoved, bool Pickers = false)
{
    // What the operator's own trades made or lost on the day, drawn on a line of its own and added to no account's money; none where
    // they held none on it.
    // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
    public OwnDay? Own { get; init; }
}

// The card of what changed since the night before: a line for each thing bought, sold, placed, ended or raised, five choices
// showing one kind or all, the first ten of a kind and the rest beneath them, and the day's money with the index's beside it.
// see: What changed on a night is read from what two nights stored, and the day's result from the accounts' own walks
public sealed partial class MarkRenderer
{
    // The lines of a kind drawn before the rest are folded.
    public const int ChangesDrawn = 10;

    public const string ChangesEverything = "Everything";

    // Who placed a trade the operator recorded as bought.
    public const string YourOwnTrade = "Your own trade";

    public static string NightChangesHeading(NightChangesView view) => "What changed since " + WeekDay(view.Previous);

    static string WeekDay(DateOnly day) => day.ToString("ddd d MMM", Invariant);

    public string NightChangesCard(NightChangesView view)
    {
        var html = new StringBuilder(FormattableString.Invariant($"<section class=\"card night-changes\" data-choices id=\"changed\" data-card=\"night-changes\" data-accounts=\"{(view.Pickers ? ChangesOfThePicker : ChangesOfTheRules)}\" data-index=\"{Escaped(view.Index)}\" data-night=\"{view.Night.ToString("yyyy-MM-dd", Invariant)}\" data-previous=\"{view.Previous.ToString("yyyy-MM-dd", Invariant)}\" data-lines=\"{view.Lines.Count}\"><div class=\"card-h\"><div><div class=\"lbl\">Since the night before</div><h2>{Escaped(NightChangesHeading(view))}</h2></div><span class=\"stamp\">Night of {Escaped(WeekDay(view.Night))}</span></div>"));

        if (view.Lines.Count == 0)
        {
            html.Append($"<p class=\"nc-empty\" data-nothing-changed>Nothing changed: {(view.Pickers ? "none of the AI stock picker's accounts" : Copying ? "no rule's account" : "no rule's account and none of your own trades")} bought or sold, no order was placed or ended, and no stop was raised.");

            if (view.Day is { } quiet)
            {
                html.Append(FormattableString.Invariant($" The open trades in {(view.Pickers ? "its live account" : "the rules' accounts")} moved with the market: together <b>{SignedMoney(quiet.Open)}</b> on the day."));
            }

            return html.Append("</p>").Append(OwnDayLine(view)).Append("</section>").ToString();
        }

        html.Append("<p class=\"card-summary\">What the accounts bought and sold, the orders placed and ended, and the stops that were raised.</p>");
        html.Append(DayLine(view)).Append(OwnDayLine(view));
        html.Append("<div class=\"rule-links on-chips nc-kinds\" role=\"group\" aria-label=\"Show\">");
        html.Append(ChangeChoice(string.Empty, ChangesEverything, view.Lines.Count));

        foreach (var (kind, choice, _) in NightChanges.Kinds)
        {
            html.Append(ChangeChoice(kind, choice, view.Lines.Count(line => line.Change.Kind == kind)));
        }

        html.Append("</div>");

        foreach (var (kind, _, heading) in NightChanges.Kinds)
        {
            NightChangeLine[] lines = [.. view.Lines.Where(line => line.Change.Kind == kind)];

            html.Append(FormattableString.Invariant($"<section class=\"nc-group\" data-nc-of=\"{kind}\"><h3>{Escaped(heading)} <span class=\"nc-count\" data-count-of=\"nc-{kind}\" data-count=\"{lines.Length}\">{lines.Length:#,0}</span>{ChangeTally(kind, lines)}</h3>"));

            if (lines.Length == 0)
            {
                html.Append("<p class=\"degraded\">None.</p></section>");

                continue;
            }

            html.Append(string.Concat(lines.Take(ChangesDrawn).Select(line => ChangeLine(line, view.Night))));

            if (lines.Length > ChangesDrawn)
            {
                html.Append(FormattableString.Invariant($"<details class=\"nc-more\"><summary>and {lines.Length - ChangesDrawn:#,0} more</summary>{string.Concat(lines.Skip(ChangesDrawn).Select(line => ChangeLine(line, view.Night)))}</details>"));
            }

            html.Append("</section>");
        }

        return html.Append($"<p class=\"card-note\">{(view.Pickers ? ChangesCountedPicker : Copying ? ChangesCountedCopy : ChangesCounted)}</p></section>").ToString();
    }

    public const string ChangesOfTheRules = "rules";

    public const string ChangesOfThePicker = "picker";

    // Whose lines stand on each page's card, and whose money its one line of the day is.
    // see: What changed since yesterday stands on a page under Paper trading and one under the AI stock picker and on Home no more
    public const string ChangesCounted = "The rules' accounts and your own trades are listed. The day's money is the rules' accounts alone, and your own trades' money stands on a line of its own.";

    public const string ChangesCountedCopy = "The rules' accounts are listed, and the day's money is theirs.";

    public const string ChangesCountedPicker = "The picker's live account is listed first, then each version kept on paper beside it. The day's money is the live account's alone.";

    public const string PaperShownNotCounted = "the paper-only versions are shown below and not counted";

    // What a kind's lines come to beside their count: how many sales made money and how many lost it.
    static string ChangeTally(string kind, NightChangeLine[] lines)
    {
        if (kind != NightChanges.Sold)
        {
            return string.Empty;
        }

        var gains = lines.Count(line => TradeWords.Moved(line.Change.State, null) > 0);
        var losses = lines.Count(line => TradeWords.Moved(line.Change.State, null) < 0);

        return gains + losses == 0 ? string.Empty : FormattableString.Invariant($" <small class=\"nc-tally\">{gains:#,0} {(gains == 1 ? "gain" : "gains")}, {losses:#,0} {(losses == 1 ? "loss" : "losses")}</small>");
    }

    // The day's money: what the trades sold that day moved by, what the open ones did, the two together, and the index.
    static string DayLine(NightChangesView view)
    {
        if (view.Day is not { } day)
        {
            return string.Empty;
        }

        var index = view.IndexMoved is { } moved ? FormattableString.Invariant($"<span class=\"soft\">the index, same day <b>{ChangedPercent(moved)}</b></span>") : string.Empty;

        return FormattableString.Invariant($"<p class=\"nc-day\" data-closed=\"{day.Closed.ToString("0.00", Invariant)}\" data-open=\"{day.Open.ToString("0.00", Invariant)}\"><span>On the day:</span> <span>trades sold in {(view.Pickers ? "the picker's live account" : "the rules' accounts")}: <b>{SignedMoney(day.Closed)}</b>{SoldElsewhere(view.Lines)}</span> <span>{(view.Pickers ? "its" : "their")} open trades <b>{SignedMoney(day.Open)}</b></span> <span>together <b>{SignedMoney(day.Closed + day.Open)}</b></span> {index}{(view.Pickers ? $" <span class=\"soft\">{PaperShownNotCounted}</span>" : string.Empty)}</p>");
    }

    // What the operator's own trades made or lost on the day, from the shares they recorded, with how many trades it leaves out and why;
    // nothing where they held none that day.
    // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
    static string OwnDayLine(NightChangesView view)
    {
        if (view.Own is not { } own)
        {
            return string.Empty;
        }

        var html = new StringBuilder(FormattableString.Invariant($"<p class=\"nc-day\" data-own-day data-own-sold=\"{own.Sold.ToString("0.00", Invariant)}\" data-own-held=\"{own.Held.ToString("0.00", Invariant)}\"><span>Your own trades, on the day:</span>"));

        html.Append(own.SoldCounted > 0 ? FormattableString.Invariant($" <span>sold that day <b>{OwnGain(own.Sold)}</b></span>") : string.Empty);
        html.Append(own.HeldCounted > 0 ? FormattableString.Invariant($" <span>still held <b>{OwnGain(own.Held)}</b></span>") : string.Empty);
        html.Append(own is { SoldCounted: > 0, HeldCounted: > 0 } ? FormattableString.Invariant($" <span>together <b>{OwnGain(own.Sold + own.Held)}</b></span>") : string.Empty);
        html.Append(own.NoShares > 0 ? FormattableString.Invariant($" <span class=\"soft\">{Escaped(Many(own.NoShares, "trade has", "trades have"))} no shares recorded and {(own.NoShares == 1 ? "is" : "are")} not counted</span>") : string.Empty);
        html.Append(own.Unread > 0 ? FormattableString.Invariant($" <span class=\"soft\">the price of {Escaped(Many(own.Unread, "trade", "trades"))} could not be read</span>") : string.Empty);

        return html.Append(own.Counted > 0 ? " <span class=\"soft\">never added to the rules' money</span></p>" : "</p>").ToString();
    }

    static bool OnPaperOnly(NightChangeLine line) => line.Change.State.Who.EndsWith(OrderChanges.PaperOnly, StringComparison.Ordinal);

    // Whether a line's money is none of the day's: its account is paper only, or it is the operator's own trade.
    static bool NotCounted(NightChangeLine line) => line.Change.State.Who == YourOwnTrade || OnPaperOnly(line);

    // The sales drawn beneath that the day's figure leaves out, and whose they were; nothing where it counts every one.
    static string SoldElsewhere(IReadOnlyList<NightChangeLine> lines)
    {
        NightChangeLine[] sold = [.. lines.Where(line => line.Change.Kind == NightChanges.Sold)];
        NightChangeLine[] apart = [.. sold.Where(NotCounted)];

        if (apart.Length == 0)
        {
            return string.Empty;
        }

        var all = FormattableString.Invariant($"<span data-count-of=\"nc-{NightChanges.Sold}\" data-count=\"{sold.Length}\">{sold.Length:#,0} {(sold.Length == 1 ? "sale" : "sales")}</span> below");
        var which = apart.Length == sold.Length ? "the " + all : FormattableString.Invariant($"<span data-count-of=\"nc-{NightChanges.Sold}-apart\" data-count=\"{apart.Length}\">{apart.Length:#,0}</span> of the {all}");
        var whose = (OnPaperOnly(apart[0]), apart.Length) switch
        {
            (true, 1) => "was a paper-only account's",
            (true, _) => "were paper-only accounts",
            (_, 1) => "was your own",
            _ => "were your own",
        };

        return $" ({which} {whose}, not counted)";
    }

    static string ChangeChoice(string kind, string words, int count) =>
        FormattableString.Invariant($"<button type=\"button\" class=\"rule-link\" data-nc-choice=\"{kind}\" aria-pressed=\"{Flag(kind.Length == 0)}\">{Escaped(words)} {count:#,0}</button>");

    string ChangeLine(NightChangeLine line, DateOnly night)
    {
        var state = line.Change.State;
        var (what, beneath) = ChangeWords(line.Change, night);
        var (figure, said) = ChangeFigure(line);
        var (row, href) = state.Who == YourOwnTrade ? ("Your trades", App.SinglePageApp.PaperMineRoute) : line.Stands is { } stands ? App.SinglePageApp.TradeRow(stands) : (string.Empty, string.Empty);
        var account = state.Family is { } family ? FamilyMark(family) : Escaped(line.Account) + (OnPaperOnly(line) ? "<small data-paper-only>Paper only</small>" : string.Empty);
        var link = line.Change.Kind is NightChanges.Ended || href.Length == 0 ? string.Empty : FormattableString.Invariant($" <a href=\"{Escaped(href)}\">{Escaped(row)}</a>{(App.SinglePageApp.ReplayHref(state) is { } replay ? " \u00b7 " + App.SinglePageApp.ReplayAt(replay) : string.Empty)}");
        var company = CompanyName.Drawn(line.Company, tag: "small", marks: " data-copy-company");

        return FormattableString.Invariant($"<div class=\"nc-line\" data-change=\"{line.Change.Kind}\" data-key=\"{Escaped(OrderStatuses.Key(state.Who, state.Ticker, state.Listed))}\" data-row-of=\"nc-{line.Change.Kind}{(line.Change.Kind == NightChanges.Sold && NotCounted(line) ? $" nc-{line.Change.Kind}-apart" : string.Empty)}\"><div class=\"nc-stock\"><a href=\"#/name/{Escaped(state.Ticker)}\">{Escaped(state.Ticker)}</a>{company}</div><div class=\"nc-account\">{account}</div><div class=\"nc-what\" data-as-worded>{Escaped(what)}<small>{Escaped(beneath)}{link}</small></div><div class=\"nc-figure\">{figure}<small>{said}</small></div></div>");
    }

    // What happened and the line beneath it, the trade's own words where the trade's one record words it.
    static (string What, string Beneath) ChangeWords(NightChange change, DateOnly night)
    {
        var state = change.State;

        return change.Kind switch
        {
            NightChanges.Bought => (
                "Bought " + (state.Kind == OrderStatus.Bought ? TradeWords.Bought(state) : "on " + ShortDay(state.BoughtOn!.Value) + " at " + Dollars(state.Paid!.Value)),
                string.Join(" · ", new[] { "Picked on " + ShortDay(state.Listed), state.Stop is { } stop ? "stop " + Dollars(stop) : null, state.TakeProfit is { } target ? "take-profit " + Dollars(target) : null }.OfType<string>())),
            NightChanges.Sold => (
                "Sold " + TradeWords.Sold(state),
                string.Join(" · ", new[] { state is { BoughtOn: { } on, Paid: { } paid } ? "Bought on " + ShortDay(on) + " at " + Dollars(paid) : null, TradeWords.Held(state, night) is { } held ? "held " + held : null }.OfType<string>())),
            NightChanges.Placed => (
                state.Words.StartsWith("Waiting: ", StringComparison.Ordinal) ? "B" + state.Words["Waiting: b".Length..] : state.Words,
                string.Join(" · ", new[] { state.Shares is { } shares ? shares.ToString("#,0", Invariant) + (shares == 1 ? " share" : " shares") : null, state.Stop is { } stop ? "stop " + Dollars(stop) : null, state.TakeProfit is { } target ? "take-profit " + Dollars(target) : null }.OfType<string>())),
            NightChanges.Ended => (state.Words, "Picked on " + ShortDay(state.Listed)),
            _ => (
                "Its stop rose from " + Dollars(change.Before!.Stop!.Value) + " to " + Dollars(state.Stop!.Value),
                state is { BoughtOn: { } on, Paid: { } paid } ? "Bought on " + ShortDay(on) + " at " + Dollars(paid) : string.Empty),
        };
    }

    // The figure a line ends on and what it is, as markup: a sale's money with its per cent of cost, where its account's statement
    // holds it, and its price's move apart.
    static (string Figure, string Said) ChangeFigure(NightChangeLine line)
    {
        var change = line.Change;
        var state = change.State;

        switch (change.Kind)
        {
            case NightChanges.Bought when state is { Paid: { } paid, Shares: { } shares }:
                return (Money(paid * shares), Escaped("cost, before trading costs"));
            case NightChanges.Placed when state is { Price: { } price, Shares: { } wanted }:
                return (Money(price * wanted), Escaped("if it fills"));
            case NightChanges.Sold when TradeWords.Moved(state, null) is { } moved:
                var inPrice = Core.SignedFigure.Of(moved * 100, "0.0") + "% in price";
                var beside = Escaped(TradeWords.PerDollar(state) is { } each ? inPrice + " \u00b7 " + Core.SignedFigure.Of(each, Core.SignedFigure.Cents) + " per $1 risked" : inPrice);

                return line.Stated is { Open: false, Fraction: not null } stated ? (SignedMoney(stated.Result), OfCost(stated, OfCostKey(state), string.Empty) + " \u00b7 " + beside)
                    : (line.Result ?? NightsResult(state)) is { } made ? (SignedMoney(made), beside)
                    : (ChangedPercent(moved), beside);
            case NightChanges.Stops when change.HeldOverBuy is { } held:
                return (SignedMoney(held), Escaped(held > 0m ? "locked in above its buy" : held < 0m ? "still below its buy" : "at its buy"));
            default:
                return (string.Empty, string.Empty);
        }
    }

    static string ChangedPercent(double fraction) => SignedFigure(fraction * 100, 1, Core.SignedFigure.Of(fraction * 100, "0.0") + "%");

    static string ShortDay(DateOnly day) => day.ToString("d MMM", Invariant);
}
