using System.Text;

namespace EquityBrief.Web.Marks;

// One plan or trade of a stock in one account, as the stock's page draws it: the word its address names it by, the rule or the
// account that made it, its state from the one read of every order's state, the night that placed it, and whether it is live.
// The rest is what its card and its row say: the state's words, when it was placed, the label and the words of its buy, its size,
// its stop and take-profit or how it sells, how it stands, its rule's past orders, the way to the full plan; what happened to it
// and what it came to; and what the chart draws of it, the price it buys or bought at, its stop, its take-profit and its days.
public sealed record StockPlanView(string Key, string Rule, string Kind, DateOnly Listed)
{
    public string? Family { get; init; }

    public bool Live { get; init; }

    // One of the AI stock picker's accounts, whose size is its own and never the operator's.
    public bool Picker { get; init; }

    public string State { get; init; } = string.Empty;

    public string Placed { get; init; } = string.Empty;

    public string BuyLabel { get; init; } = string.Empty;

    public string BuyWords { get; init; } = string.Empty;

    public string? Money { get; init; }

    public decimal? Buy { get; init; }

    public decimal? Stop { get; init; }

    public decimal? TakeProfit { get; init; }

    public double? SoFar { get; init; }

    // The trade as its account's statement holds it, whose money and per cent of cost the card draws as every page does.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    public Core.Paper.StatementTrade? Stated { get; init; }

    public string? Odds { get; init; }

    public string? PlanHref { get; init; }

    // The address its trade is replayed day by day at, for one sold.
    public string? ReplayHref { get; init; }

    // The page of the night that picked it: its index's Plans that night, or for one of the AI stock picker's its own night there.
    public string? NightHref { get; init; }

    // What happened to it, and what it came to with its hue, as its row says them.
    public string What { get; init; } = string.Empty;

    public string Result { get; init; } = string.Empty;

    public string? Hue { get; init; }

    // The word its flag on the chart carries after its day.
    public string Flag { get; init; } = string.Empty;

    // The last day the chart draws its lines to: the day it ended, or the newest candle's where it has not.
    public DateOnly? Until { get; init; }

    // The key the picks proof and the sweep read its state by, as every page marks an order's or a trade's element.
    public string StatusKey { get; init; } = string.Empty;

    // Its state in the words the night's record stores for it, which its card draws and the sweep holds to the record.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    public string Words { get; init; } = string.Empty;

    // The lines its card adds beneath its state: a replaced revision's trade running to its own exit, a second trade bought
    // while the account held the stock, and a stop closer than the gate allows on an order placed before it.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    public IReadOnlyList<string> Notes { get; init; } = [];

    // Every other account holding the same buy, the same day, price and shares, drawn on this card rather than one of its own.
    public IReadOnlyList<SameTrade> Also { get; init; } = [];

    // What happened to a trade, in the order it happened: its buy, its sale and why, what its price did and what that came to, and
    // how long it was held; none of them on an order that has bought nothing.
    // see: One piece says when a trade was bought and sold and why on every page, and its card links to its own row
    public string? Bought { get; init; }

    public string? Sold { get; init; }

    public string? Now { get; init; }

    public string? Made { get; init; }

    public string? Held { get; init; }

    // The index its account trades, and where its own row stands: the page's words and the address opening that page at the row.
    public string Index { get; init; } = string.Empty;

    public (string Words, string Href)? Row { get; init; }
}

// Another account holding a card's buy alike: its name, its state, the key its state is read by, its own shares and money, where
// its own row stands, and the trade as its account's statement holds it.
public sealed record SameTrade(string Account, string Kind, string StatusKey, string? Money, (string Words, string Href)? Row = null, Core.Paper.StatementTrade? Stated = null);

// What a stock's page opens on: each live plan or trade of the stock in every account, the one the address names chosen or the
// first; each trade sold, newest first; every time a rule or an account picked it, newest first; and where no plan is live the
// closest it came.
public sealed record StockPlansView(string Ticker, IReadOnlyList<StockPlanView> Live, IReadOnlyList<StockPlanView> Every, string? Chosen, string? Closest)
{
    public IReadOnlyList<StockPlanView> Sold { get; init; } = [];

    // Where no plan is live, the newest order that reached its price and was not bought, drawn in place of the line saying
    // none stands.
    // see: A plan's fill its account did not take reads on every page as reached and not bought, with why
    public string? Reached { get; init; }
}

// The stock's page's plans and trades, its history under the chart and the trail saying where the page was opened from.
// see: A stock has one page with every plan and trade of it in every account, and its own provisional plan stands only where none is live
public sealed partial class MarkRenderer
{
    public const string NoLivePlan = "No plan or trade on any account.";

    // How a card states its exits, as the account that holds it sells.
    // see: One function states how an account sells and every page states an exit by it
    public static string StockCardExits(bool atThatClose) => "Sells " + Core.Paper.HowItSells.Once(atThatClose) + " below its stop · at or above its take-profit";

    public const string OwnPlanHeading = "If you want in: a plan of its own, not a rule's";

    public const string PlanKey = "plan";

    public const string FromKey = "from";

    // How many of the times it qualified the page shows before the rest are folded.
    public const int QualifiedShown = 5;

    public string StockPlans(StockPlansView view)
    {
        var html = new StringBuilder();

        if (view.Live.Count == 0 && view.Reached is { } reached)
        {
            html.Append(Formatted($"<p class=\"card-summary\" data-summary data-live=\"0\" data-reached><b>{Escaped(reached)}</b></p>"));
        }
        else if (view.Live.Count == 0)
        {
            html.Append(Formatted($"<p class=\"card-summary\" data-summary data-live=\"0\"><b>{NoLivePlan}</b>{(view.Closest is { } closest ? " " + Escaped(closest) : string.Empty)}</p>"));
        }
        else
        {
            html.Append(Invariant, $"<div class=\"sk-plans\" data-live=\"{view.Live.Count}\">");

            foreach (var plan in view.Live)
            {
                html.Append(PlanCard(plan, plan.Key == view.Chosen, pressable: true));
            }

            html.Append("</div>");
        }

        if (view.Sold.Count > 0)
        {
            html.Append(Formatted($"<h4 class=\"sk-sold-h\">Sold</h4><div class=\"sk-plans sk-sold\" data-sold=\"{view.Sold.Count}\">"));
            html.Append(string.Concat(view.Sold.Select(plan => PlanCard(plan, on: false, pressable: false))));
            html.Append("</div>");
        }

        return html.ToString();
    }

    // One plan or trade's card: its state, its rule, the line naming the revision that placed it and where it stands, what it
    // buys or bought at, its size, its exits and how it stands, and the lines its state adds; a live one shows on the chart when
    // pressed.
    // see: A stock's page names on each card the revision that placed it and its state, a replaced revision's trade running to its own exit
    static string PlanCard(StockPlanView plan, bool on, bool pressable)
    {
        var html = new StringBuilder();
        var marks = Formatted($" data-state=\"{Escaped(plan.Kind)}\" data-key=\"{Escaped(plan.StatusKey)}\"");
        var family = plan.Family is { } named ? Formatted($" fam-edge\" data-family=\"{Escaped(named)}") : string.Empty;

        html.Append(pressable
            ? Formatted($"<article class=\"sk-plan{(on ? " on" : string.Empty)}{family}\" data-plan-set=\"{Escaped(plan.Key)}\" role=\"button\" tabindex=\"0\" aria-pressed=\"{(on ? "true" : "false")}\"{marks}>")
            : Formatted($"<article class=\"sk-plan{family}\"{marks}>"));
        html.Append(Formatted($"<p class=\"sk-state\" data-kind=\"{Escaped(plan.Kind)}\">{Escaped(plan.State)}</p><h3>{Escaped(plan.Rule)}</h3><p class=\"sk-placed\" data-placed>{Escaped(plan.Placed)}</p>"));

        // A trade's buy or its sale is the sentence the night's record stores for it, drawn as the row's label and its words, so
        // the record's sentence stands on the card once; any other state's sentence stands above the rows.
        // see: Every plan's state is stored by the night, and every page reads it from that record alone
        var (wordsIn, sold) = (WordsIn(plan), plan.Kind == Core.Paper.OrderStatus.Sold);

        html.Append(wordsIn is null && plan.Words.Length > 0 ? Formatted($"<p class=\"sk-words\" data-words>{Escaped(plan.Words)}</p>") : string.Empty);
        html.Append("<dl>");
        html.Append(plan.Bought is { } bought
            ? TradeRow(BoughtRow, bought, wordsIn)
            : Formatted($"<dt>{Escaped(plan.BuyLabel)}</dt><dd>{Escaped(plan.BuyWords)}</dd>"));
        html.Append(plan.Sold is { } sale ? TradeRow(SoldRow, sale, wordsIn) : string.Empty);
        html.Append(plan.Now is { } now ? Formatted($"<dt>Price now</dt><dd data-now>{Escaped(now)}</dd>") : string.Empty);
        html.Append(plan.Stated is { Open: true } open && !sold ? Formatted($"<dt>So far</dt><dd class=\"{(open.Result < 0m ? "loss" : "gain")}\" data-so-far>{SignedMoney(open.Result)}{OfCost(open, plan.StatusKey, "sk-made")}</dd>") : string.Empty);
        // Its shares and money are its own account's, a rule's paper account or the picker's, and never the operator's; a sale's
        // say what it made, its price's move and its result per $1 risked beneath.
        // see: Every page draws one trade alike in its state and stop and take-profit and shares and cost, and the sweep reads each as drawn
        html.Append(sold
            ? Formatted($"<dt>{(plan.Picker ? ResultOnItsAccount : ResultOnTheRules)}</dt><dd class=\"{plan.Hue ?? string.Empty}\" data-result>{(plan.Money is { } made ? Formatted($"<span{App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact)}>{Escaped(App.SinglePageApp.MoneySaid(made, plan.Kind, plan.Stated))}</span>") : string.Empty)}{(plan.Stated is { Open: false } ended ? OfCost(ended, plan.StatusKey, "sk-made") : string.Empty)}{(plan.Made is { } moved ? Formatted($"<span class=\"sk-made\">{Escaped(moved)}</span>") : string.Empty)}</dd>")
            : plan.Money is { } money ? Formatted($"<dt>{(plan.Picker ? App.SinglePageApp.OwnAccountLabel : App.SinglePageApp.RuleAccountLabel)}</dt><dd{App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact)}>{Escaped(App.SinglePageApp.MoneySaid(money, plan.Kind))}</dd>") : string.Empty);

        var taken = Core.Paper.OrderStatuses.HalfTaken(plan.Words);
        var setAsItBuys = plan.Kind == Core.Paper.OrderStatus.Waiting && Core.Paper.HowItSells.IsBook(plan.Family);

        html.Append(plan.Held is { } held ? Formatted($"<dt>Held</dt><dd data-held>{Escaped(held)}</dd>") : string.Empty);
        html.Append(Formatted($"<dt>{(sold ? ExitsItHad : StockCardExits(Core.Paper.HowItSells.AtThatClose(plan.Family, plan.Listed)))}</dt><dd{(plan.StatusKey.Length > 0 ? App.SinglePageApp.ExitMarks(plan.StatusKey, plan.Stop, plan.TakeProfit) : string.Empty)}><span class=\"loss\"{App.SinglePageApp.FactMark(App.SinglePageApp.StopFact)}>{(plan.Stop is { } stop ? "$" + Price(stop) : setAsItBuys ? Core.Paper.HowItSells.SetOnceBought : "no price stop")}</span> · <span class=\"gain\"{(plan.TakeProfit is null && taken is not null ? string.Empty : App.SinglePageApp.FactMark(App.SinglePageApp.TakeProfitFact))}>{(plan.TakeProfit is { } take ? "$" + Price(take) : Escaped(taken ?? (setAsItBuys ? Core.Paper.HowItSells.SetOnceBought : "sells by its rule")))}</span></dd>"));
        html.Append("</dl>");
        html.Append(plan.Row is { } row ? Formatted($"<p class=\"sk-row\"><span data-on-index>{Escaped(plan.Index)}</span> · {RowLink(row)}{(plan.ReplayHref is { } replay ? " · " + App.SinglePageApp.ReplayAt(replay) : string.Empty)}</p>") : string.Empty);
        html.Append(string.Concat(plan.Also.Select(other => Formatted($"<p class=\"sk-note sk-also\" data-state=\"{Escaped(other.Kind)}\" data-key=\"{Escaped(other.StatusKey)}\">{Escaped(other.Account)}: <span{(other.Money is null ? string.Empty : App.SinglePageApp.FactMark(App.SinglePageApp.MoneyFact))}>{Escaped(other.Money is { } theirs ? App.SinglePageApp.MoneySaid(theirs, other.Kind, other.Stated) : "its own account")}</span>{(other.Row is { } its ? " · " + RowLink(its) : string.Empty)}</p>"))));
        html.Append(string.Concat(plan.Notes.Select(note => Formatted($"<p class=\"sk-note\" data-note{ReaderText.AsWordedMark}>{Escaped(note)}</p>"))));
        html.Append(plan.Odds is { } odds ? Formatted($"<p class=\"sk-odds\">{Escaped(odds)}</p>") : string.Empty);
        html.Append(pressable
            ? Formatted($"<p class=\"sk-shown\"><span data-shown-words>{(on ? "Shown on the chart" : "Press to show it on the chart")}</span>{(plan.PlanHref is { } full ? Formatted($" · <a href=\"{Escaped(full)}\">The full plan</a>") : string.Empty)}</p>")
            : string.Empty);

        return html.Append("</article>").ToString();
    }

    public const string BoughtRow = "Bought";

    public const string SoldRow = "Sold";

    public const string ResultOnTheRules = "Result on the rule's account";

    public const string ResultOnItsAccount = "Result on its account";

    public const string ExitsItHad = "Its stop · take-profit were";

    // The row of a card whose label and words are its record's own sentence; none where no row says it.
    static string? WordsIn(StockPlanView plan) =>
        plan.Sold is { } sold ? (plan.Words == SoldRow + " " + sold ? SoldRow : null)
        : plan.Bought is { } bought && plan.Words == BoughtRow + " " + bought ? BoughtRow
        : null;

    static string TradeRow(string label, string words, string? wordsIn) =>
        Formatted($"<dt>{label}</dt><dd{(label == wordsIn ? " data-words" : string.Empty)}>{Escaped(words)}</dd>");

    static string RowLink((string Words, string Href) row) => Formatted($"<a href=\"{Escaped(row.Href)}\" data-its-row>{Escaped(row.Words)}</a>");

    // The page's own provisional plan, drawn where no rule and no account holds a live one and never beside one.
    public string OwnPlan(BriefPanel panel) =>
        "<p class=\"card-summary\" data-summary>No rule and no account holds a plan for it, so this is the page's own, worked from tonight's stored levels, and no account trades it.</p><ul class=\"own-plan\" data-panel=\"way-in\">"
            + string.Concat(panel.Lines.Select(line => Formatted($"<li data-line=\"{Escaped(line.Key)}\"{(line.Figure is { } held ? Formatted($" data-figure=\"{Escaped(held)}\"") : string.Empty)}{(line.Concept is { } concept && line.ConceptValue is { } value ? Formatted($" data-concept=\"{Escaped(concept)}\" data-concept-value=\"{Escaped(value)}\"") : string.Empty)}>{Escaped(line.Words)}{(line.Href is { } href ? Formatted($" <a href=\"{Escaped(href)}\">{Escaped(line.LinkWords ?? href)}</a>{Escaped(line.After ?? string.Empty)}") : string.Empty)}</li>")))
            + "</ul>";

    // Every time a rule or an account picked the stock: the night, who, what happened and what it came to, the newest five shown.
    public string EveryTimeItQualified(StockPlansView view)
    {
        if (view.Every.Count == 0)
        {
            return "<p class=\"card-summary\" data-summary data-qualified=\"0\">No rule at the settings running now, and no account, has picked it.</p>";
        }

        // A rule's or an account's picks of the stock stand together under its name with their count, the newest first.
        // see: A repeated explanation is said once and a grouped row opens to every row it holds
        static string Rows(IEnumerable<StockPlanView> plans) =>
            RepeatedRows.Grouped(
                plans.Select(plan => (plan.Rule, Formatted($"<tr data-plan-of=\"{Escaped(plan.Key)}\"><td>{NightCell(plan)}</td><td>{Escaped(plan.Rule)}</td><td>{Escaped(plan.What)}</td><td class=\"r{(plan.Hue is { } hue ? " " + hue : string.Empty)}\">{QualifiedResult(plan)}</td></tr>"))),
                4,
                (rule, count) => Escaped(rule) + Formatted($" <span class=\"group-count\">{count} picks</span>"));

        const string Head = "<div class=\"tbl-wrap\"><table class=\"list-table qualified\"><thead><tr><th>Picked</th><th>By</th><th>What happened</th><th class=\"r\">Result</th></tr></thead>";
        var said = view.Every.Count == 1 ? "Once" : Formatted($"{view.Every.Count} times");
        var earlier = view.Every.Skip(QualifiedShown).ToArray();

        return Formatted($"<p class=\"card-summary\" data-summary data-qualified=\"{view.Every.Count}\">{said} since {view.Every[^1].Listed.ToString("d MMM", Invariant)}.</p>")
            + Head + Rows(view.Every.Take(QualifiedShown)) + "</table></div>"
            + (earlier.Length == 0 ? string.Empty : Formatted($"<details class=\"qualified-more\"><summary>{earlier.Length} earlier</summary>{Head}{Rows(earlier)}</table></div></details>"));
    }

    // A trade's money and per cent of cost as its account's statement holds them, keyed as its card draws them, with a sale's
    // result per $1 risked beside it; the plan's own words where no statement holds the trade.
    // see: A per cent beside a trade's money is that money over its cost with trading costs, and one trade draws one money on every page
    static string QualifiedResult(StockPlanView plan) =>
        plan.Stated is { Fraction: not null } stated
            ? MoneyOfCost(stated, plan.StatusKey.Length > 0 ? plan.StatusKey : null) + (plan.Kind == Core.Paper.OrderStatus.Sold && plan.Result.EndsWith(" per $1 risked", StringComparison.Ordinal) ? " \u00b7 " + Escaped(plan.Result) : string.Empty)
            : Escaped(plan.Result);

    static string NightCell(StockPlanView plan) =>
        plan.NightHref is { } night
            ? Formatted($"<a href=\"{Escaped(night)}\" data-its-night=\"{DayOf(plan.Listed)}\">{plan.Listed.ToString("d MMM", Invariant)}</a>")
            : plan.Listed.ToString("d MMM", Invariant);

    // Where the page was opened from, each step a link, the stock itself the last; and beside it the stocks before and after it in
    // the list it was opened from, which the page's script fills in from that list as it stood.
    public static string StockTrail(string ticker, string? from)
    {
        var steps = App.StockTrails.Of(from);

        return steps.Count == 0
            ? string.Empty
            : Formatted($"<nav class=\"sk-trail\" aria-label=\"Where this page was opened from\"><span class=\"sk-steps\">{string.Join(" › ", steps.Select(step => Formatted($"<a href=\"{Escaped(step.Href)}\">{Escaped(step.Words)}</a>")))} › <b>{Escaped(ticker)}</b></span><span class=\"ld-pos\" data-trail-list=\"{Escaped(from!)}\" hidden></span></nav>");
    }
}
