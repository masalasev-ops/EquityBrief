using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EquityBrief.Core.Indicators;
using EquityBrief.Core.Ladders;
using EquityBrief.Core.Prices;
using EquityBrief.Core.Quarters;
using EquityBrief.Core.Research;
using EquityBrief.Core.Returns;
using EquityBrief.Core.Shortlist;
using EquityBrief.Core.Spending;
using EquityBrief.Web.App;
using EquityBrief.Web.Marks;
using ConceptCheck = EquityBrief.Core.Report.ConceptCheck;
using OneValue = EquityBrief.Core.Report.OneValue;
using ProviderFigure = EquityBrief.Core.Report.ProviderFigure;

namespace EquityBrief.Api.Reading;

// One member a name's peers table draws, as the annotator stored it on the name's reading row.
public sealed record StoredPick(string Ticker, bool SameIndustry, double? Likeness, int Sessions);

// What each concept's one value is worked from on a page: the night's stored close and its session, the company's value
// at that close from the shares filed before the night, and the scorecard's multiple over the earnings filed with the SEC.
// see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
public sealed record ConceptFigures(decimal? Close, DateOnly? CloseOn, decimal? CompanyValue, double? FiledMultiple, double? NightsMultiple = null, DateOnly? SharesFiledOn = null)
{
    // The one trailing multiple: the scorecard's where it holds one, and the night's reading of the provider's quarters
    // otherwise.
    public double? Trailing => FiledMultiple ?? NightsMultiple;
}

// The projection from stored rows to what a mark takes.
//
// It sits between the read surface and the app because both of those have a
// rule about them: the read surface hands back stored values unchanged, and the
// app renders and computes nothing. Turning a row into a mark's input is
// neither, so it is named here rather than smuggled into one of them.
//
// Nothing in it derives a figure. Every value is the stored column, and the one
// thing that is worked out is which of the four momentum readings exist, which
// is a lookup in a list the indicator arithmetic already carries.
// see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
public static partial class NameScreen
{
    // The three averages drawn on a price axis. The momentum readings are not
    // among them for the reason the level builder gives: an RSI is not a price.
    static readonly string[] Averages = [IndicatorSeries.Sma20, IndicatorSeries.Sma50, IndicatorSeries.Sma200];

    // The provider's own figure of a concept the page works out, beside the worked one only where read back to its price
    // it stands too far from the stored close: what the provider states and the price it was struck at.
    // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
    static string StaleNote(ProviderFigure? provider, string drawn) =>
        provider is { Stale: true } stale && drawn.Length > 0
            ? Invariant($"; the provider states {Escaped(drawn)}, struck at a price of about {Figures.Price(stale.StruckAt)}, stale against the close and not drawn")
            : string.Empty;

    // A stored figure as a number, none where it is none or not a number.
    static decimal? Number(string? stored) =>
        stored is not null && decimal.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    // The plan column's rows, from the ladder's stored plan. Nothing here
    // derives a figure: each row is a price the ladder wrote and a sentence
    // saying what it is, and the sentences are assembled from stored values
    // rather than computed from them. Read plain, as a buy point's fold on Tonight
    // draws them, each sentence is in the reader's words.
    public static IReadOnlyList<PlanRow> PlanRows(LadderRow? ladder, bool plain = false)
    {
        if (ladder is null)
        {
            return [];
        }

        using var plan = JsonDocument.Parse(ladder.Plan);
        var root = plan.RootElement;
        var rows = new List<PlanRow>();

        foreach (var tranche in root.GetProperty("tranches").EnumerateArray())
        {
            var low = Price(tranche, "lowEdge");
            var high = Price(tranche, "highEdge");
            decimal? stop = tranche.GetProperty("stop").GetString() is { } stored
                ? decimal.Parse(stored, CultureInfo.InvariantCulture)
                : null;
            var condition = tranche.GetProperty("condition").GetString();
            var buyOn = plain ? PlainWords(condition) : Words(condition);

            rows.Add(new PlanRow(
                low,
                high,
                PlanKind.Tranche,
                stop is { } below
                    ? $"buy on {buyOn}, stop on a daily close below {Figures.Price(below)}"
                    : $"buy on {buyOn}, no stop beneath",
                Traded: true,
                BuyOn: buyOn,
                Stop: stop));

            // The stop is its own row, because it is a price a close is measured
            // against rather than a zone anything is bought in.
            if (stop is { } price)
            {
                rows.Add(new PlanRow(price, price, PlanKind.Stop, $"stop for the {Figures.Price(low)} zone", Traded: true));
            }
        }

        foreach (var exit in root.GetProperty("exits").EnumerateArray())
        {
            var traded = exit.GetProperty("traded").GetBoolean();
            var trailing = exit.GetProperty("trailing").GetBoolean();
            var fraction = exit.GetProperty("fraction").GetString();

            rows.Add(new PlanRow(
                Price(exit, "lowEdge"),
                Price(exit, "highEdge"),
                PlanKind.Exit,
                traded
                    ? plain ? PlainExitWords(fraction, trailing) : ExitWords(fraction, trailing)
                    : exit.GetProperty("reason").GetString() is { } reason
                        ? plain ? reason.Replace("the blended entry", "the average buy price", StringComparison.Ordinal) : reason
                        : "listed and not traded",
                traded,
                Trails: traded && trailing));
        }

        // The invalidation is the lowest stop rather than a rule beside it, which
        // is what section 15.5 says the figure shows: stops are horizontal rules
        // and the invalidation is the lowest one. So the stop at that price is
        // relabelled rather than a second rule being drawn on top of it, and a
        // row is added only where no stop sits there, which is a structure whose
        // lowest tranche has no band beneath it.
        if (root.GetProperty("invalidation").GetString() is { } invalidation)
        {
            var price = decimal.Parse(invalidation, CultureInfo.InvariantCulture);
            var at = rows.FindIndex(row => row.Kind == PlanKind.Stop && row.LowEdge == price);

            var detail = "the whole position is wrong below this";

            if (at >= 0)
            {
                rows[at] = rows[at] with
                {
                    Kind = PlanKind.Invalidation,
                    Detail = $"{rows[at].Detail}, and {detail}",
                };
            }
            else
            {
                rows.Add(new PlanRow(price, price, PlanKind.Invalidation, detail, Traded: true));
            }
        }

        return rows;
    }

    // The second book, as the page shows it. Every setup says it is a proposal
    // and names what will calibrate it, because a figure on a screen gets acted
    // on and one that looks measured and is not is the failure this states its
    // way out of.
    // see: The event setups' triggers are proposals until resolved setups can score them
    public static string EventBook(LadderRow? ladder)
    {
        if (ladder is null)
        {
            return string.Empty;
        }

        using var plan = JsonDocument.Parse(ladder.Plan);
        var setups = plan.RootElement.GetProperty("events").EnumerateArray().ToArray();

        var html = new System.Text.StringBuilder();

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"event-book\" data-ticker=\"{ladder.Ticker}\" data-setups=\"{setups.Length}\">");

        if (setups.Length == 0)
        {
            html.Append("<p class=\"degraded\">no report is dated on the calendar, so there are no setups</p></section>");

            return html.ToString();
        }

        html.Append(
            "<p class=\"proposal-note\" data-proposal=\"true\">Every figure in these setups is a " +
            "proposal and none has been tested. They are calibrated against resolved setups on the " +
            "run page, not tuned in advance.</p>");

        html.Append("<div class=\"tbl-wrap\">");
        html.Append("<table class=\"event-table\"><tr><th>Setup</th><th>Trigger</th><th>Entry, stop and target</th></tr>");

        foreach (var setup in setups)
        {
            var entry = setup.GetProperty("entry").GetString();
            var stop = setup.GetProperty("stop").GetString();
            var target = setup.GetProperty("target").GetString();

            html.Append(CultureInfo.InvariantCulture, $"<tr data-setup=\"{setup.GetProperty("name").GetString()}\" data-proposal=\"true\" data-entry=\"{entry}\" data-stop=\"{stop}\" data-target=\"{target}\">");
            html.Append(CultureInfo.InvariantCulture, $"<td>{setup.GetProperty("name").GetString()} on {setup.GetProperty("eventDate").GetString()}</td>");
            html.Append(CultureInfo.InvariantCulture, $"<td>{Figures.OneBandAtItsPrice(Figures.InSentence(setup.GetProperty("trigger").GetString() ?? string.Empty))}</td>");
            html.Append(CultureInfo.InvariantCulture, $"<td>enter {Drawn(entry, Figures.Price)}, stop {Drawn(stop, Figures.Price)}, target {Drawn(target, Figures.Price)}</td></tr>");
        }

        html.Append("</table></div></section>");

        return html.ToString();
    }

    // Section 15.9's fact strip, which is the region that states a name's summary
    // figures in one line.
    //
    // Seven parts, which are the seven the row enumerates, and every one is on its
    // own attribute so a strip that drew six of them fails rather than passing on
    // the row. Two of the seven are the reason the row is owed at 6.1 and not
    // earlier: market capitalisation and the multiples come from the fundamentals,
    // and no computed table holds either.
    //
    // Every figure is stored. The multiples were copied from the provider with the
    // earnings basis they were struck on, the market value likewise, the close and
    // the year's high and low are bars, and the averages, the momentum readings and
    // the typical daily move are the indicator engine's own rows.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    // see: The fact strip states the year's high and low with the sessions they were made on
    public static string FactStrip(
        string ticker,
        decimal? close,
        DateOnly? nextEvent,
        YearExtremes? year,
        IReadOnlyList<FilingRow> filings,
        IReadOnlyList<IndicatorRow> indicators,
        double? filedMultiple = null,
        double? nightsMultiple = null,
        ConceptFigures? figures = null,
        bool earlierNight = false,
        (DateOnly From, DateOnly Estimated)? nextEstimated = null,
        // Whether the year is read over the trading days the store still keeps before an earlier night, which are named instead.
        // see: An earlier night's page draws each price as it traded that night and says what the store no longer keeps
        bool yearInPart = false)
    {
        var latest = indicators
            .GroupBy(row => row.Name, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(row => row.SessionDate).Last().Value,
                StringComparer.Ordinal);

        var newest = filings.Count > 0 ? JsonDocument.Parse(filings[0].Payload) : null;

        var html = new System.Text.StringBuilder();

        // The strip as a grid a reader scans, each figure to the places it is read at, above the
        // sentence that states every value as the store holds it.
        // see: Every region is a card ruled down its left by its role, stating where its figures came from and how to read them
        void Fact(string label, string value, string? note = null) =>
            html.Append(CultureInfo.InvariantCulture, $"<div><dt>{label}</dt><dd>{value}{(note is null ? string.Empty : $" <small>{note}</small>")}</dd></div>");

        var multiples = newest is not null
            && newest.RootElement.TryGetProperty("valuation", out var stated)
            && stated.ValueKind == JsonValueKind.Object
                ? stated
                : default;

        // The stock's one earnings multiple, as every other part of the page states it: the scorecard's where it holds one,
        // the night's reading of the provider's quarters otherwise, and the provider's own trailing figure, struck at its
        // own price, only where neither is read; the forward multiple worked at the close over the analysts' estimate for
        // next year where the page is handed the close, and the provider's own otherwise, named as its own.
        // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
        var nextYear = newest is not null && newest.RootElement.TryGetProperty("epsBases", out var epsBases) && epsBases.ValueKind == JsonValueKind.Object ? Number(Text(epsBases, "nextYear")) : null;
        var forwardWorked = figures is null ? null : OneValue.Multiple(figures.Close, nextYear);
        var forwardPe = Text(multiples, "forwardPe");
        var (trailing, trailingValue, basis) = filedMultiple is { } filed
            ? (filed.ToString("0.0", CultureInfo.InvariantCulture), filed.ToString("R", CultureInfo.InvariantCulture), "filed")
            : nightsMultiple is { } read
                ? (read.ToString("0.0", CultureInfo.InvariantCulture), read.ToString("R", CultureInfo.InvariantCulture), "night")
                : (Tenths(Text(multiples, "trailingPe")), Text(multiples, "trailingPe") ?? "none", "provider");

        html.Append("<dl class=\"facts\">");
        Fact("Close", close is { } shownClose ? Read(shownClose) : NotOnFile);

        if (figures?.CompanyValue is { } companyValue)
        {
            html.Append(Invariant($"<div><dt>Market value</dt><dd data-concept=\"{ConceptCheck.MarketValue}\" data-concept-value=\"{Escaped(Figures.Money(companyValue))}\">{Escaped(Figures.Money(companyValue))} <small>{(figures?.SharesFiledOn is { } filedThen ? Invariant($"the shares filed on {filedThen:yyyy-MM-dd} times the close") : "the shares filed before the night times the close")}</small></dd></div>"));
        }
        else
        {
            Fact("Market value", Scaled(newest is null ? null : Text(newest.RootElement, "marketCapitalisation")), newest is null ? null : "the provider's");
        }

        var (highOf, lowOf) = yearInPart && year is { } part
            ? ("High of its last " + MarkRenderer.TradingDays(part.Sessions), "Low of its last " + MarkRenderer.TradingDays(part.Sessions))
            : ("Year's high", "Year's low");

        html.Append(year is { } high
            ? Invariant($"<div><dt>{highOf}</dt><dd data-concept=\"{ConceptCheck.YearsHigh}\" data-concept-value=\"{Read(high.High)}\">{Read(high.High)} <small>on {Day(high.HighOn)}</small></dd></div>")
            : Invariant($"<div><dt>Year's high</dt><dd>{NotOnFile}</dd></div>"));
        Fact(lowOf, year is { } bottom ? Read(bottom.Low) : NotOnFile, year is { } madeLow ? $"on {Day(madeLow.LowOn)}" : null);
        // An estimate of the next report where no event is dated, said as an estimate.
        // see: A member with no dated event shows its next report as an estimate where one exists
        Fact(
            "Next dated event",
            nextEvent is { } coming ? Day(coming) : nextEstimated is { } estimate ? "not on file; the next report estimated about " + Day(estimate.Estimated) : NoNextReport,
            nextEvent is not null && earlierNight ? CalendarToday : nextEvent is null && nextEstimated is { } from ? "from its report of " + Day(from.From) + " a year on" : null);

        var forwardNote = forwardWorked is { } worked
            ? Invariant($"forward {worked.ToString("0.0", CultureInfo.InvariantCulture)} at the close over the analysts' estimate for next year")
            : forwardPe is { } forward ? (basis == "provider" ? $"forward {Tenths(forward)}" : $"the provider's forward {Tenths(forward)}") : null;

        if (basis == "provider")
        {
            Fact("Price to earnings, the provider's", trailing, forwardNote);
        }
        else
        {
            Fact($"Price to earnings, {(basis == "filed" ? MarkRenderer.FiledMultiple : MarkRenderer.ProvidedMultiple)}", trailing, forwardNote);
        }
        Fact("20-day average", Hundredths(latest, IndicatorSeries.Sma20));
        Fact("50-day average", Hundredths(latest, IndicatorSeries.Sma50));
        Fact("200-day average", Hundredths(latest, IndicatorSeries.Sma200));
        Fact("Relative strength", latest.TryGetValue(IndicatorSeries.Rsi14, out var strength) && strength is { } rsi ? rsi.ToString("0.0", CultureInfo.InvariantCulture) : NotOnFile);
        Fact("Trend momentum", latest.TryGetValue(IndicatorSeries.MacdHist, out var momentum) && momentum is { } gap ? MarkRenderer.SignedFigure(gap, 2, (Math.Round(gap, 2) == 0 ? 0 : gap).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)) : NotOnFile);
        Fact("Typical daily move", Hundredths(latest, IndicatorSeries.Atr14));
        html.Append("</dl>");

        html.Append(CultureInfo.InvariantCulture, $"<p class=\"fact-strip\" data-ticker=\"{ticker}\"");

        // close
        html.Append(close is { } last
            ? FormattableString.Invariant($" data-close=\"{last}\"")
            : " data-close=\"none\"");

        // market capitalisation, and the multiples, which are the two parts no
        // computed table holds
        var capitalisation = newest is null ? null : Text(newest.RootElement, "marketCapitalisation");

        html.Append(CultureInfo.InvariantCulture, $" data-market-capitalisation=\"{capitalisation ?? "none"}\"");

        var valuation = newest is not null
            && newest.RootElement.TryGetProperty("valuation", out var ratios)
            && ratios.ValueKind == JsonValueKind.Object
                ? ratios
                : default;

        html.Append(CultureInfo.InvariantCulture, $" data-trailing-multiple=\"{trailingValue}\" data-multiple-basis=\"{basis}\"");
        html.Append(CultureInfo.InvariantCulture, $" data-forward-multiple=\"{Text(valuation, "forwardPe") ?? "none"}\"");

        // the year's high and low, each with the session it was made on, over the sessions the store holds
        html.Append(year is { } span
            ? FormattableString.Invariant($" data-year-high=\"{span.High}\" data-year-high-on=\"{Day(span.HighOn)}\" data-year-low=\"{span.Low}\" data-year-low-on=\"{Day(span.LowOn)}\" data-year-sessions=\"{span.Sessions}\"")
            : " data-year-high=\"none\" data-year-low=\"none\"");

        // next dated event, of any kind
        html.Append(nextEvent is { } dated
            ? $" data-next-event=\"{Day(dated)}\""
            : " data-next-event=\"none\"");

        // the averages, then momentum and the typical daily move, which the row
        // states as one part and which are drawn as the readings they are
        foreach (var name in Averages)
        {
            html.Append(CultureInfo.InvariantCulture, $" data-{name}=\"{Reading(latest, name)}\"");
        }

        foreach (var name in IndicatorSeries.Momentum)
        {
            html.Append(CultureInfo.InvariantCulture, $" data-{name}=\"{Reading(latest, name)}\"");
        }

        html.Append(CultureInfo.InvariantCulture, $" data-{IndicatorSeries.Atr14}=\"{Reading(latest, IndicatorSeries.Atr14)}\">");

        // The sentence a person reads, which states the same figures in the same
        // order the row lists them, at the places the grid reads them at. A strip
        // whose attributes and words disagree is two statements, so both come from
        // the values above.
        html.Append(CultureInfo.InvariantCulture, $"close {(close is { } closed ? Read(closed) : NotOnFile)}, market capitalisation {(figures?.CompanyValue is { } worth ? Figures.Money(worth) : Scaled(capitalisation))}, ");
        html.Append(year is { } drawn
            ? FormattableString.Invariant($"{(yearInPart ? "the high" : "the year's high")} {Read(drawn.High)} on {Day(drawn.HighOn)} and low {Read(drawn.Low)} on {Day(drawn.LowOn)} over {drawn.Sessions} {(drawn.Sessions == 1 ? "session" : "sessions")}, ")
            : "the year's high and low not on file, ");
        html.Append(CultureInfo.InvariantCulture, $"next dated event: {(nextEvent is { } on ? Day(on) : "not on file")}, ");
        html.Append((filedMultiple ?? nightsMultiple) is { } theMultiple
            ? $"{MarkRenderer.EarningsMultiple(theMultiple, filed: basis == "filed")}, " + (forwardWorked is { } forwardAtTheClose ? Invariant($"the forward multiple {forwardAtTheClose.ToString("0.0", CultureInfo.InvariantCulture)} at the close over the analysts' estimate for next year") : $"the provider's forward multiple {Tenths(Text(valuation, "forwardPe"))}")
            : $"the provider's trailing multiple {trailing}, its forward multiple {Tenths(Text(valuation, "forwardPe"))}");
        html.Append("</p>");

        newest?.Dispose();

        return html.ToString();
    }

    // One indicator reading as the store holds it, or the absence said in a word.
    // A reading the engine could not compute over the stored year is not a zero.
    static string Reading(IReadOnlyDictionary<string, double?> latest, string name) =>
        latest.TryGetValue(name, out var value) && value is { } reading
            ? reading.ToString("0.######", CultureInfo.InvariantCulture)
            : "none";

    const string NotOnFile = "not on file";

    // What a page says of a member the calendar dates no next report for and no report a year back can estimate one from.
    // see: A member with no dated event and no estimate says it holds neither
    public const string NoNextReport = "No next report date or estimate on file yet.";

    // A figure as the fact grid reads it: a price to two places, a money figure in its scale, a
    // multiple to one place. Each is the stored value rounded to be read, and the strip's own
    // attributes carry it whole.
    // see: A figure is drawn at the places it is read at, and its element carries the stored value whole
    static string Read(decimal price) => Figures.Price(price);

    static string Hundredths(IReadOnlyDictionary<string, double?> latest, string name) =>
        latest.TryGetValue(name, out var value) && value is { } reading
            ? reading.ToString("#,##0.00", CultureInfo.InvariantCulture)
            : NotOnFile;

    static string Tenths(string? stored) => Drawn(stored, Figures.Multiple);

    static string Scaled(string? stored) => Drawn(stored, value => Figures.Money(value));

    // A stored figure as it is read, the stored text where it is not a number, and the absence
    // said in words.
    static string Drawn(string? stored, Func<decimal, string> read) =>
        stored is null
            ? NotOnFile
            : decimal.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? read(value)
                : stored;

    static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // How many reported quarters the numbers section draws, which is section 4's
    // own figure. The store holds twelve and this is what is shown, and the two
    // being different numbers is the point of the ruling that set them
    // (see: Twelve filings are stored and five are shown).
    public const int QuartersShown = 5;

    // Section 4's numbers, as the page shows them.
    //
    // Every value is a stored one, drawn at the places it is read at with the
    // stored value on its cell. Nothing here works a figure out: the margin was
    // computed by the fetcher from the two figures in its own filing, and the
    // valuation was copied from the provider with the earnings basis beside it.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    // see: A figure is drawn at the places it is read at, and its element carries the stored value whole
    //
    // Each figure carries the filing date it came from, which is what the whole
    // table is keyed on (see: Fundamentals are stored with the filing date they
    // came from).
    //
    // Every absence is stated rather than left blank, because a blank cell reads as
    // a zero, and each says which of the three reasons it was: a part the company
    // financials endpoint files for nobody, a part the archive answered about and
    // did not serve, and a part the archive was not read for at all. The three are
    // different mornings and the source column beside the payload carries which.
    //
    // The guided quarter is management's own passage rather than a figure, and the
    // consensus estimate is drawn beside it and named for what it is: what analysts
    // expect rather than what management said.
    // see: Guidance is stored as management's own prose, and the facts file carries each figure the passage states as the claim checker reads it
    public static string Numbers(IReadOnlyList<FilingRow> filings, ConceptFigures? figures = null, EquityBrief.Core.Report.ReleaseOpening? newestRelease = null, (DateOnly From, DateOnly Estimated)? nextEstimated = null, IReadOnlyList<QuarterDatesRow>? storedQuarters = null, IReadOnlyList<DateOnly>? calendarReports = null, bool earlierNight = false, IReadOnlyDictionary<DateOnly, DateOnly>? secFiled = null, DateOnly? fetchedOn = null)
    {
        var html = new System.Text.StringBuilder();

        if (filings.Count == 0)
        {
            // Not an error and not a blank. A name nobody has opened holds no
            // filing, and the computed sections render from the nightly store
            // whatever this one says.
            return "<section class=\"numbers\" data-filings-held=\"0\">"
                + "<p class=\"degraded\" data-absent=\"fundamentals\">No filing is stored for this name "
                + "yet, so the numbers section is empty. The computed sections above are tonight's.</p>"
                + "</section>";
        }

        using var newest = JsonDocument.Parse(filings[0].Payload);

        var currency = Text(newest.RootElement, "currency") ?? string.Empty;
        var shown = Math.Min(QuartersShown, filings.Count);

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"numbers\" data-ticker=\"{filings[0].Ticker}\"");
        html.Append(CultureInfo.InvariantCulture, $" data-filings-held=\"{filings.Count}\" data-quarters-shown=\"{shown}\"");
        html.Append(CultureInfo.InvariantCulture, $" data-currency=\"{currency}\">");

        // The count the reading was made over, stated on the surface rather than
        // inferred from the number of rows drawn, for the reason an indicator row
        // carries its bar count.
        if (filings.Count < QuartersShown)
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<p class=\"degraded\" data-short-window=\"{filings.Count}\">This name holds " +
                $"{filings.Count} {(filings.Count == 1 ? "filing" : "filings")}, fewer than the {QuartersShown} quarters this section states.</p>");
        }

        DateOnly[] reportedDays = [.. (storedQuarters ?? []).Select(quarter => quarter.ReportDate).OfType<DateOnly>()];
        var reportedDay = ReportedDayOf(newest.RootElement, figures?.CloseOn, storedQuarters, calendarReports);

        // Which words a day the calendar dates is said in: a page for an earlier night reads the calendar as it stands today.
        // see: A page for an earlier night draws the next report and the calendar as the calendar holds them today, and says so
        var calendarSays = earlierNight ? CalendarToday : "as the calendar dates it";
        var fromTheCalendar = reportedDay.NextOn is { } onTheCalendar && (calendarReports ?? []).Contains(onTheCalendar);

        html.Append(Snapshot(newest.RootElement, currency, figures, nextEstimated, reportedDays, reportedDay, calendarSays, earlierNight && fromTheCalendar, StatedOf(filings)));

        html.Append(MarkRenderer.FetchedBefore(fetchedOn, reportedDay.On));
        html.Append(Invariant($"<div class=\"sub\">The last {shown} quarters</div><div class=\"tbl-wrap\">"));
        html.Append("<table class=\"numbers-quarters\"" + EquityBrief.Web.Marks.RepeatedRows.Records(EquityBrief.Web.Marks.RepeatedRows.FiledQuarters) + "><tr><th>Quarter</th><th>Revenue</th>");
        html.Append("<th>Gross margin</th><th>Net margin</th><th>Net income</th><th>Filed</th></tr>");

        foreach (var filing in filings.Take(shown))
        {
            using var payload = JsonDocument.Parse(filing.Payload);

            var quarter = payload.RootElement.TryGetProperty("quarter", out var stated) ? stated : default;
            var period = Text(payload.RootElement, "periodEnd") ?? string.Empty;

            html.Append(CultureInfo.InvariantCulture, $"<tr data-period-end=\"{period}\" data-filed=\"{Day(filing.FilingDate)}\">");
            html.Append(CultureInfo.InvariantCulture, $"<td>{period}</td>");
            html.Append(Cell(quarter, "revenue", value => Figures.Money(value, currency)));
            html.Append(Cell(quarter, "grossMargin", Figures.Percent));
            html.Append(Cell(quarter, "netMargin", Figures.Percent));
            html.Append(Cell(quarter, "netIncome", value => Figures.Money(value, currency)));
            html.Append(CultureInfo.InvariantCulture, $"<td data-filed=\"{Day(filing.FilingDate)}\">{FiledCell(period, secFiled)}</td></tr>");
        }

        html.Append("</table></div>");

        // The newest results release's opening line, where the release is newer than the one the guidance was read from, so
        // the box management speaks in opens on the newest quarter's words.
        // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
        if (newestRelease is { } release
            && (filings[0].OtherFiler is not null || !newest.RootElement.TryGetProperty("guidance", out var guided) || guided.ValueKind != JsonValueKind.Object
                || !DateOnly.TryParseExact(Text(guided, "filedOn"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var guidedOn)
                || release.AcceptedOn > guidedOn))
        {
            html.Append(Invariant($"<blockquote class=\"guidance release-opening\" data-exhibit=\"{Escaped(release.Exhibit)}\" data-accepted=\"{release.AcceptedOn:yyyy-MM-dd}\"><p class=\"guidance-heading\">The newest results release, accepted {release.AcceptedOn:yyyy-MM-dd}, opens</p><p{ReaderText.AsFiledMark}>{Escaped(release.Line)}</p><p class=\"guidance-source\">From {Escaped(release.Exhibit)}, the exhibit to that day's results announcement. Management's own words, not a figure this report computed.</p></blockquote>"));
        }

        // see: A stored fundamentals row read under a filer other than the company's own is not on file until its figures are fetched again
        html.Append(filings[0].OtherFiler is { } otherFiler
            ? Invariant($"<p class=\"degraded\" data-absent=\"guidance\" data-other-filer=\"true\">What management said is left out: {Escaped(otherFiler)}.</p>")
            : EquityBrief.Core.Report.OldFilings.GuidanceFiled(newest.RootElement) is { } guidanceOn && EquityBrief.Core.Report.OldFilings.TooOld(guidanceOn, filings[0].FilingDate)
            ? Invariant($"<p class=\"degraded\" data-absent=\"guidance\" data-old-filed=\"{guidanceOn:yyyy-MM-dd}\">What management said is left out: {EquityBrief.Core.Report.OldFilings.Why("the release stored with this filing was filed on", guidanceOn, FiledShown(filings, secFiled))}.</p>")
            : Guidance(newest.RootElement, Attribution(filings[0].Source)));

        // Every other figure the filing carries, closed beneath the snapshot, which states the
        // ones a reader wants first.
        html.Append("<details class=\"numbers-detail\"><summary>Every figure from the filing</summary>");

        if (reportedDay is { Quarter: { } quarterReported, On: { } reportedOn })
        {
            // A quarter reported is said as reported, and the next as the calendar dates it, or as not announced with the day it
            // is estimated at from the company's own report a year before.
            // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
            // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
            html.Append(Invariant($"<p class=\"estimate\" data-estimated-quarter=\"{quarterReported:yyyy-MM-dd}\" data-reported=\"{reportedOn:yyyy-MM-dd}\">The quarter to {StatedOf(filings).Of(quarterReported):yyyy-MM-dd} was reported on {reportedOn:yyyy-MM-dd}, and the next report is {(reportedDay.NextOn is { } dated ? Invariant($"on {dated:yyyy-MM-dd}, {calendarSays}.") : Invariant($"not announced{EstimatedWords(nextEstimated)}.{(nextEstimated is null ? " " + NotEstimated(reportedOn, reportedDays, figures?.CloseOn) + "." : string.Empty)}"))}</p>"));
        }
        else if (reportedDay.NextOn is { } nextOn
            && newest.RootElement.TryGetProperty("estimated", out var estimated)
            && estimated.ValueKind == JsonValueKind.Object)
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<p class=\"estimate\" data-estimated-quarter=\"{Text(estimated, "periodEnd")}\"" +
                $" data-eps-estimate=\"{Text(estimated, "epsEstimate")}\">The next quarter ends " +
                $"{Text(estimated, "periodEnd")} and is expected on {nextOn:yyyy-MM-dd}, {(earlierNight && fromTheCalendar ? CalendarToday + ", " : string.Empty)}" +
                $"with a consensus estimate of {Drawn(Text(estimated, "epsEstimate"), Figures.PerShare)} per share.</p>");
        }
        else
        {
            html.Append(
                "<p class=\"degraded\" data-absent=\"estimate\">No estimate is filed for this name's " +
                "next quarter, so no expected figure is shown.</p>");
        }

        html.Append("<div class=\"sub\">Balance sheet</div>").Append(Sheet(newest.RootElement, filings[0].FilingDate, currency));
        html.Append("<div class=\"sub\">Valuation</div>").Append(Valuation(newest.RootElement, figures));

        var dividend = Dividend(filings[0].Ticker, newest.RootElement, Attribution(filings[0].Source), figures);

        if (dividend.Length > 0)
        {
            html.Append("<div class=\"sub\">Dividend</div>").Append(dividend);
        }

        html.Append(FoldHide).Append("</details></section>");

        return html.ToString();
    }

    // The filing's segment table as filed, from the newest filing, which the segments region folds beneath the table the
    // stated rule made of it; none where no filing is stored.
    // see: The segment table is the segments whose revenue sums to the company's total within rounding, and the raw table where none do
    public static string? RawSegments(IReadOnlyList<FilingRow> filings)
    {
        if (filings.Count == 0)
        {
            return null;
        }

        using var newest = JsonDocument.Parse(filings[0].Payload);

        return filings[0].OtherFiler is not null || newest.RootElement.TryGetProperty("segments", out var table) && EquityBrief.Core.Report.OldFilings.TableTooOld(table, filings[0].FilingDate)
            ? null
            : Segments(newest.RootElement, Attribution(filings[0].Source), Text(newest.RootElement, "currency") ?? string.Empty);
    }

    // What the regions between the card and the earnings reactions draw, each worked by the core's function for it from
    // what the read API handed: the latest quarter, the growth and the margins of the newest fetch's quarters, the segment
    // table the stated rule makes of the newest filing's, the analysts' figures, the dividend's safety at the price drawn,
    // and the valuation from the night's reading of the quarters and of the stock's industry's members.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    public static ReportView Report(
        string ticker,
        ReportInputs inputs,
        IReadOnlyList<FilingRow> filings,
        FundamentalReadingRow? reading,
        decimal? price,
        decimal? forwardRate,
        IReadOnlyList<BarRow> bars,
        DateOnly night,
        IReadOnlyDictionary<DateOnly, DateOnly>? secFiled = null)
    {
        string currency = "USD";
        EquityBrief.Core.Report.SegmentReading? segments = null;
        IReadOnlyList<EquityBrief.Core.Report.BusinessLine> lines = [];

        if (filings.Count > 0)
        {
            using var newest = JsonDocument.Parse(filings[0].Payload);

            currency = Text(newest.RootElement, "currency") is { Length: > 0 } itsCurrency ? itsCurrency : currency;

            // see: A stored fundamentals row read under a filer other than the company's own is not on file until its figures are fetched again
            if (filings[0].OtherFiler is { } otherFiler)
            {
                segments = new EquityBrief.Core.Report.SegmentReading(newest.RootElement.TryGetProperty("segments", out var others) && others.ValueKind == JsonValueKind.Object ? Text(others, "report") ?? string.Empty : string.Empty, null, 0, null, null, [], otherFiler) { LeftOut = true };
            }
            else if (newest.RootElement.TryGetProperty("segments", out var old) && EquityBrief.Core.Report.OldFilings.TableEnded(old) is { } oldEnded && EquityBrief.Core.Report.OldFilings.TooOld(oldEnded, filings[0].FilingDate))
            {
                segments = new EquityBrief.Core.Report.SegmentReading(Text(old, "report") ?? string.Empty, oldEnded, 0, null, null, [], EquityBrief.Core.Report.OldFilings.Why("the table stored with this filing ends on", oldEnded, FiledShown(filings, secFiled))) { LeftOut = true };
            }
            else if (newest.RootElement.TryGetProperty("segments", out var table) && table.ValueKind == JsonValueKind.Object)
            {
                var breakdown = EquityBrief.Core.Report.SegmentTable.FromStored(table);
                var shortest = EquityBrief.Core.Report.SegmentTable.ShortestMonths(breakdown.Periods.Select(period => period.Months));
                var ended = breakdown.Periods.Where(period => period.Months == shortest).Select(period => (DateOnly?)period.Ended).Max();
                var reported = ended is { } end
                    ? inputs.Quarters
                        .Where(quarter => Math.Abs(quarter.PeriodEnd.DayNumber - end.DayNumber) <= EquityBrief.Core.Quarters.QuarterFetch.NearDays)
                        .Select(quarter => quarter.Revenue)
                        .FirstOrDefault()
                    : null;

                segments = EquityBrief.Core.Report.SegmentTable.Read(breakdown, reported);

                // The segments and revenue lines the industry check reads off the filing's table.
                // see: A stock's industry group is checked against the company's own segments and revenue lines and not its description
                lines = EquityBrief.Core.Report.IndustryCheck.Lines(segments);
            }
        }

        var readings = reading is null ? null : Readings.FromJson(reading.Readings);
        var peers = inputs.Industry is { } industry ? EquityBrief.Core.Report.PeerValuation.Of(industry, ticker, inputs.Peers) : null;

        // The arrays below are drawn and matched to nothing, so each carries its quarter as the filing states it; the latest
        // quarter keeps the provider's beside the date it draws.
        // see: A page draws a quarter's end as the company's filing states it, and matches quarters on the provider's label
        var stated = StatedOf(filings);

        return new ReportView(
            EquityBrief.Core.Report.QuarterLines.Latest(inputs.Quarters, inputs.Estimates, inputs.Sector, inputs.Sourced) is { } latest
                ? latest with
                {
                    DrawnQuarter = stated.Of(latest.Quarter),
                    DrawnYearEarlier = stated.Of(latest.YearEarlier),
                    FiledOn = inputs.Sourced is { } sourced && sourced.FiledOn.TryGetValue(latest.Quarter, out var filedOn) ? filedOn : null,
                }
                : null,
            [.. EquityBrief.Core.Report.QuarterLines.Growth(inputs.Quarters).Select(quarter => quarter with { Quarter = stated.Of(quarter.Quarter) })],
            inputs.FetchedOn,
            currency,
            [.. EquityBrief.Core.Report.QuarterLines.Margins(inputs.Quarters).Select(quarter => quarter with { Quarter = stated.Of(quarter.Quarter) })],
            segments,
            AnalystsAsFiled(EquityBrief.Core.Report.AnalystView.WithNightRevision(EquityBrief.Core.Report.AnalystView.Of(inputs.TrendFetchedOn, inputs.Trend, inputs.Ratings, night, price), inputs.YearRevision), stated),
            EquityBrief.Core.Report.DividendSafety.Of(
                forwardRate,
                price,
                inputs.Fetched.MaxBy(quarter => quarter.PeriodEnd)?.EpsTrailing,
                [.. inputs.Fetched.Select(quarter => new EquityBrief.Core.Report.CashQuarter(quarter.PeriodEnd, quarter.FreeCashFlow, quarter.DividendsPaid))],
                inputs.Dividends,
                inputs.TenYears,
                [.. bars.Select(bar => (bar.SessionDate, bar.Close))],
                night),
            new ValuationView(
                readings?.Valuation.Multiple is { } multiple ? EquityBrief.Core.Prices.Statistic.FromRatio(multiple) : null,
                readings?.Valuation.Low is { } low ? EquityBrief.Core.Prices.Statistic.FromRatio(low) : null,
                readings?.Valuation.High is { } high ? EquityBrief.Core.Prices.Statistic.FromRatio(high) : null,
                readings?.Valuation.Position,
                readings?.Valuation.Absent ?? (readings is null ? "no reading of its quarters was stored on the night" : null),
                [.. EquityBrief.Core.Report.QuarterLines.Multiples(inputs.Quarters).Select(quarter => quarter with { Quarter = stated.Of(quarter.Quarter) })],
                peers),
            EquityBrief.Core.Insiders.InsiderView.Of(inputs.Insiders ?? [], inputs.InsiderSpans ?? EquityBrief.Core.Insiders.InsiderCoverage.None, night),
            inputs.Release is { } release && inputs.ReleaseModel is { } model
                ? new ReleaseReadingView(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(release.Accepted, EquityBrief.Core.Time.SessionZones.ResolveSessionZone(EquityBrief.Core.Time.SessionZones.UnitedStates)).DateTime), release.Answer, release.Pin, model)
                : null,
            EquityBrief.Core.Report.DividendSafety.PaysNone(forwardRate, inputs.Dividends, night),
            EquityBrief.Core.Report.DividendSafety.LastWholeYear(inputs.Dividends, night),
            [.. EquityBrief.Core.Report.QuarterLines.Income(inputs.Quarters).Select(quarter => quarter with { Quarter = stated.Of(quarter.Quarter) })])
        {
            BusinessLines = lines,
            Industry = inputs.Industry,
            Stated = stated,
        };
    }

    // The figures a reader wants first, a figure to a row in two columns: the newest quarter's
    // results with their change on a year earlier and the estimate they were measured against,
    // the next report, the margins, what the market pays, the dividend and the balance sheet's
    // cash and debt. Every value is the newest filing's as stored, the change on a year earlier
    // being the fetcher's, and each row's element carries the stored value whole. The analysts'
    // target price is not among them, for the reason the facts file does not carry it: set
    // beside the company's own figures, an analyst's estimate reads as one of them.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    // see: A figure is drawn at the places it is read at, and its element carries the stored value whole
    // see: The name page draws the analysts' figures each labelled as theirs and dated by its fetch, and no written sentence states one
    // The day a next report not on file is estimated at, from the company's own report of the same quarter a year before,
    // in the words that follow "not announced", none where no such report is stored.
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    static string EstimatedWords((DateOnly From, DateOnly Estimated)? estimate) =>
        estimate is { } next ? Invariant($"; estimated about {next.Estimated:yyyy-MM-dd} from its report of {next.From:yyyy-MM-dd} a year on") : string.Empty;

    public const string NoYearEarlier = "No report a year earlier is stored to estimate it from";

    // What a page for an earlier night says of a day the calendar dates, the calendar keeping no history of what it held.
    // see: A page for an earlier night draws the next report and the calendar as the calendar holds them today, and says so
    public const string CalendarToday = MarkRenderer.CalendarToday;

    // Why a next report not on file is not estimated: no report a year before is stored, and where every report the page
    // knows a day for falls in the year before the night, the first of them is the company's first as its own.
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    public static string NotEstimated(DateOnly reportedOn, IReadOnlyList<DateOnly>? reportedDays, DateOnly? night)
    {
        DateOnly[] known = [.. reportedDays ?? [], reportedOn];
        var since = (night ?? reportedOn).AddDays(-EquityBrief.Core.Cards.CardLines.ReportYear);

        return known.All(day => day > since)
            ? Invariant($"{NoYearEarlier}: it started reporting as its own company on {known.Min():yyyy-MM-dd}")
            : NoYearEarlier;
    }

    // Where the company's reports stand on the page's night, the newest filing's expected quarter and day read after the
    // stored quarters and the calendar.
    // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
    static EquityBrief.Core.Cards.ReportedDay ReportedDayOf(JsonElement payload, DateOnly? night, IReadOnlyList<QuarterDatesRow>? storedQuarters, IReadOnlyList<DateOnly>? calendarReports)
    {
        var expected = payload.TryGetProperty("estimated", out var part) && part.ValueKind == JsonValueKind.Object ? part : default;

        return EquityBrief.Core.Cards.ReportedDay.Of(
            Text(expected, "periodEnd"),
            Text(expected, "reportDate"),
            night,
            (storedQuarters ?? []).Select(quarter => (quarter.PeriodEnd, quarter.ReportDate)),
            calendarReports ?? []);
    }

    // The first day a name's next dated event may fall on: after the page's night and after its last stored session, a stock
    // holding no bar on the night still asked for what comes after that night.
    // see: A name's next dated event is the first after the night, and the earnings soon reason alone counts the night's own
    public static DateOnly NextEventFrom(DateOnly? lastSession, DateOnly? night) =>
        lastSession is null && night is null
            ? DateOnly.MinValue
            : new[] { lastSession, night }.Max()!.Value.AddDays(1);

    // The day the page knows the company last reported on by a night: the newest of its stored quarters' report days and the
    // calendar's, as Tonight's cards read it, and the filing's reading of them where it names a day past both. An estimate
    // of its next report must fall clear of it.
    // see: A page names a company's newest report from the night its quarter is stored, which the night's readings ran before
    public static DateOnly? ReportedOnOf(IReadOnlyList<FilingRow> filings, DateOnly night, IReadOnlyList<QuarterDatesRow>? storedQuarters, IReadOnlyList<DateOnly>? calendarReports)
    {
        DateOnly? known = (storedQuarters ?? []).Select(quarter => quarter.ReportDate).OfType<DateOnly>()
            .Concat(calendarReports ?? [])
            .Where(day => day <= night)
            .Select(day => (DateOnly?)day)
            .Max();

        if (filings.Count == 0)
        {
            return known;
        }

        using var newest = JsonDocument.Parse(filings[0].Payload);

        return new[] { known, ReportedDayOf(newest.RootElement, night, storedQuarters, calendarReports).On }.Max();
    }

    // The analysts' rows and the figures checked with each quarter's end as the filing states it, the rows keeping the label.
    // see: The analysts' table and the figures checked draw a quarter's end as the filing states it
    public static EquityBrief.Core.Report.AnalystReading? AnalystsAsFiled(EquityBrief.Core.Report.AnalystReading? analysts, EquityBrief.Core.Report.StatedQuarters stated) =>
        analysts is { } read ? read with { Consensus = [.. read.Consensus.Select(row => row with { DrawnEnd = stated.Of(row.PeriodEnd) })] } : null;

    public static IReadOnlyList<EquityBrief.Core.Report.FigureConflict> ConflictsAsFiled(IReadOnlyList<EquityBrief.Core.Report.FigureConflict> conflicts, EquityBrief.Core.Report.StatedQuarters stated) =>
        [.. conflicts.Select(conflict => conflict with { PeriodEnd = stated.Of(conflict.PeriodEnd) })];

    // The quarter ends the name's stored filings state.
    // see: A page draws a quarter's end as the company's filing states it, and matches quarters on the provider's label
    public static EquityBrief.Core.Report.StatedQuarters StatedOf(IReadOnlyList<FilingRow> filings) => new(filings.SelectMany(filing =>
    {
        using var payload = JsonDocument.Parse(filing.Payload);

        return DateOnly.TryParseExact(Text(payload.RootElement, "periodEnd"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) ? new[] { end } : [];
    }));

    // A night's readings with the quarter ends they say as the filings state them, for the words alone.
    public static Readings DrawnDates(Readings readings, EquityBrief.Core.Report.StatedQuarters stated) => readings with
    {
        ReadFrom = stated.Of(readings.ReadFrom),
        Trajectory = readings.Trajectory with { Quarters = [.. readings.Trajectory.Quarters.Select(quarter => quarter with { Quarter = stated.Of(quarter.Quarter) })] },
    };

    static string Snapshot(JsonElement payload, string currency, ConceptFigures? figures, (DateOnly From, DateOnly Estimated)? nextEstimated, IReadOnlyList<DateOnly> reportedDays, EquityBrief.Core.Cards.ReportedDay reportedDay, string calendarSays, bool todaysCalendar, EquityBrief.Core.Report.StatedQuarters statedEnds)
    {
        JsonElement Part(string name) =>
            payload.TryGetProperty(name, out var part) && part.ValueKind == JsonValueKind.Object ? part : default;

        var quarter = Part("quarter");
        var growth = Part("growth");
        var earnings = Part("earnings");
        var bases = Part("epsBases");
        var valuation = Part("valuation");
        var sheet = Part("balanceSheet");
        var dividend = Part("dividend");
        var estimated = Part("estimated");
        var ended = Text(payload, "periodEnd");

        string Money(decimal value) => Figures.Money(value, currency);

        // A change on a year earlier, from 19.2 written green or red by its sign.
        // see: A figure that rose or fell is drawn green or red with its sign on every page
        string? OnAYearEarlier(string name) =>
            Text(growth, name) is not { } change ? null
            : decimal.TryParse(change, NumberStyles.Float, CultureInfo.InvariantCulture, out var fraction)
                ? Invariant($"<span class=\"{(Signed(fraction).StartsWith('+') ? "gain" : Signed(fraction).StartsWith('-') ? "loss" : "flat")}\">{Escaped(Signed(fraction))}</span> on a year earlier")
                : Escaped(change) + " on a year earlier";

        var html = new System.Text.StringBuilder();

        void Row(string label, string key, string? stored, Func<decimal, string> read, string? beneath = null, string? beneathDrawn = null)
        {
            html.Append(Invariant($"<div><dt>{Escaped(label)}</dt>"));
            html.Append(stored is null
                ? Invariant($"<dd class=\"degraded\" data-{key}=\"absent\">not filed</dd></div>")
                : Invariant($"<dd data-{key}=\"{stored}\"><b>{Drawn(stored, read)}</b>")
                    + (beneathDrawn is not null ? "<small>" + beneathDrawn + "</small>" : beneath is null ? string.Empty : "<small>" + Escaped(beneath) + "</small>")
                    + "</dd></div>");
        }

        html.Append(Invariant($"<dl class=\"snapshot\" data-snapshot-of=\"{ended ?? "absent"}\">"));

        Row(ended is null ? "Revenue, newest quarter" : "Revenue, quarter to " + ended, "revenue", Text(quarter, "revenue"), Money, beneathDrawn: OnAYearEarlier("revenue"));
        Row("Net income, that quarter", "netIncome", Text(quarter, "netIncome"), Money, beneathDrawn: OnAYearEarlier("netIncome"));
        Row(
            "Earnings per share, that quarter",
            "epsActual",
            Text(earnings, "epsActual"),
            Figures.PerShare,
            Text(earnings, "epsEstimate") is { } expected ? "against an estimate of " + Drawn(expected, Figures.PerShare) : null);
        // A quarter reported is no longer the next: the row says it was reported, and the one after it as the calendar dates
        // it or as not announced. A report the filing does not date reads the calendar's day, or the day it is estimated at.
        // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
        if (reportedDay is { Quarter: { } quarterReported, On: { } reportedOn })
        {
            var said = Invariant($"<small>the quarter to {statedEnds.Of(quarterReported):yyyy-MM-dd} was reported on {reportedOn:yyyy-MM-dd}</small>");

            html.Append(reportedDay.NextOn is { } dated
                ? Invariant($"<div><dt>Next report</dt><dd data-reportDate=\"{dated:yyyy-MM-dd}\"><b>{dated:yyyy-MM-dd}</b><small>{calendarSays}</small>{said}</dd></div>")
                : Invariant($"<div><dt>Next report</dt><dd data-reportDate=\"reported\"{(nextEstimated is { } next ? Invariant($" data-estimated=\"{next.Estimated:yyyy-MM-dd}\"") : " data-estimated=\"none\"")}><b>{(nextEstimated is null ? NoNextReport : "not announced")}</b>{(nextEstimated is { } shown ? Invariant($"<small class=\"estimated\">estimated about {shown.Estimated:yyyy-MM-dd}, from its report of {shown.From:yyyy-MM-dd} a year on</small>") : Invariant($"<small class=\"estimated-none\">{NotEstimated(reportedOn, reportedDays, figures?.CloseOn)}</small>"))}{said}</dd></div>"));
        }
        else if (reportedDay.NextOn is null && nextEstimated is { } unfiled)
        {
            html.Append(Invariant($"<div><dt>Next report</dt><dd data-reportDate=\"unfiled\" data-estimated=\"{unfiled.Estimated:yyyy-MM-dd}\"><b>not announced</b><small class=\"estimated\">estimated about {unfiled.Estimated:yyyy-MM-dd}, from its report of {unfiled.From:yyyy-MM-dd} a year on</small></dd></div>"));
        }
        else
        {
            var day = reportedDay.NextOn is { } nextOn ? Invariant($"{nextOn:yyyy-MM-dd}") : null;

            if (day is null)
            {
                html.Append(Invariant($"<div><dt>Next report</dt><dd class=\"degraded\" data-reportDate=\"absent\">{NoNextReport}</dd></div>"));
            }
            else
            Row(
                "Next report",
                "reportDate",
                day,
                _ => day!,
                Text(estimated, "epsEstimate") is { } consensus
                    ? "consensus " + Drawn(consensus, Figures.PerShare) + " a share" + (Text(estimated, "periodEnd") is { } next ? ", for the quarter to " + next : string.Empty) + (todaysCalendar ? ", " + CalendarToday : string.Empty)
                    : todaysCalendar ? CalendarToday : null);
        }
        Row("Gross margin, that quarter", "grossMargin", Text(quarter, "grossMargin"), Figures.Percent);
        Row("Net margin, that quarter", "netMargin", Text(quarter, "netMargin"), Figures.Percent);

        // Each concept's one value worked at the stored close, where the page is handed the close, with the provider's own
        // figure of it beside it only where read back to its price it stands too far from the close; the provider's figure
        // as it states it otherwise.
        // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
        void Concept(string label, string key, string concept, string drawn, string beneath, ProviderFigure? provider, string providerDrawn) =>
            html.Append(Invariant($"<div><dt>{Escaped(label)}</dt><dd data-{key}=\"worked\" data-concept=\"{concept}\" data-concept-value=\"{Escaped(drawn)}\"><b>{Escaped(drawn)}</b><small>{Escaped(beneath)}{StaleNote(provider, providerDrawn)}</small></dd></div>"));

        var close = figures?.Close;
        var atTheClose = figures?.CloseOn is { } closedOn ? Invariant($"the close of {closedOn:yyyy-MM-dd}") : "the stored close";
        var shares = figures?.CompanyValue is { } worth && close is { } price && price > 0 ? worth / price : default(decimal?);

        if (figures?.CompanyValue is { } companyValue)
        {
            var stated = Number(Text(payload, "marketCapitalisation"));

            Concept("Market value", "marketCapitalisation", ConceptCheck.MarketValue, Figures.Money(companyValue), (figures.SharesFiledOn is { } sharesOn ? Invariant($"the shares filed on {sharesOn:yyyy-MM-dd} times ") : "the shares filed before the night times ") + atTheClose, OneValue.StruckValue(stated, shares, close), stated is { } value ? Figures.Money(value) : string.Empty);
        }
        else
        {
            Row("Market value", "marketCapitalisation", Text(payload, "marketCapitalisation"), Money, "as the provider states it");
        }

        // A company paying none files a rate of zero, which is said as none rather than drawn as a
        // dividend of nothing.
        if (Text(dividend, "forwardAnnualRate") is { } rate && decimal.Parse(rate, NumberStyles.Float, CultureInfo.InvariantCulture) == 0)
        {
            html.Append(Invariant($"<div><dt>Dividend, a share a year</dt><dd data-forwardAnnualRate=\"{rate}\"><b>none paid</b></dd></div>"));
        }
        else if (Number(Text(dividend, "forwardAnnualRate")) is { } annual && OneValue.Yield(annual, close) is { } worked)
        {
            var stated = Number(Text(dividend, "forwardYield"));

            html.Append(Invariant($"<div><dt>Dividend, a share a year</dt><dd data-forwardAnnualRate=\"{annual}\"><b>{Escaped(Figures.PerShare(annual))}</b><small data-concept=\"{ConceptCheck.YieldAtTheClose}\" data-concept-value=\"{ConceptCheck.Yield(worked)}\">a yield of {ConceptCheck.Yield(worked)} at {Escaped(atTheClose)}{StaleNote(OneValue.StruckYield(stated, annual, close), stated is { } yield ? Figures.Percent(yield) : string.Empty)}</small></dd></div>"));
        }
        else
        {
            Row(
                "Dividend, a share a year",
                "forwardAnnualRate",
                Text(dividend, "forwardAnnualRate"),
                Figures.PerShare,
                Text(dividend, "forwardYield") is { } yield ? "a yield of " + Drawn(yield, Figures.Percent) + ", as the provider states it" : null);
        }

        var trailingEarnings = Number(Text(bases, "trailing"));
        var nextYearEarnings = Number(Text(bases, "nextYear"));
        var trailingMultiple = figures?.Trailing ?? OneValue.Multiple(close, trailingEarnings);

        if (figures is not null && trailingMultiple is { } trailingWorked)
        {
            Concept(
                "Price to earnings, trailing",
                "trailingPe",
                ConceptCheck.TrailingMultiple,
                trailingWorked.ToString("0.0", CultureInfo.InvariantCulture),
                figures.FiledMultiple is not null
                    ? atTheClose + " over the net income a share filed with the SEC, as reported under GAAP"
                    : figures.NightsMultiple is not null
                        ? atTheClose + " over the provider's four newest quarters' earnings a share, adjusted"
                        : atTheClose + " over the trailing earnings of " + Drawn(Text(bases, "trailing"), Figures.PerShare) + " a share the provider files, adjusted",
                OneValue.StruckMultiple(Number(Text(valuation, "trailingPe")), trailingEarnings, close),
                Drawn(Text(valuation, "trailingPe"), Figures.Multiple));
        }
        else
        {
            Row(
                "Price to earnings, trailing",
                "trailingPe",
                Text(valuation, "trailingPe"),
                Figures.Multiple,
                Text(bases, "trailing") is { } trailing ? "trailing earnings of " + Drawn(trailing, Figures.PerShare) + " a share" : null);
        }

        if (figures is not null && OneValue.Multiple(close, nextYearEarnings) is { } forwardWorked)
        {
            Concept(
                "Price to earnings, forward",
                "forwardPe",
                ConceptCheck.ForwardMultiple,
                forwardWorked.ToString("0.0", CultureInfo.InvariantCulture),
                atTheClose + " over the analysts' estimate for next year, " + Drawn(Text(bases, "nextYear"), Figures.PerShare) + " a share",
                OneValue.StruckMultiple(Number(Text(valuation, "forwardPe")), nextYearEarnings, close),
                Drawn(Text(valuation, "forwardPe"), Figures.Multiple));
        }
        else
        {
            Row(
                "Price to earnings, forward",
                "forwardPe",
                Text(valuation, "forwardPe"),
                Figures.Multiple,
                Text(bases, "nextYear") is { } nextYear ? "next year's estimate " + Drawn(nextYear, Figures.PerShare) + " a share" : null);
        }

        Row("Cash", "cash", Text(sheet, "cash"), Money);
        Row("Net debt", "netDebt", Text(sheet, "netDebt"), Money);

        html.Append("</dl>");

        return html.ToString();
    }

    // The control at the foot of a long fold, which closes it and returns the reader to its
    // heading, since the heading that would close it is out of sight by the time it is read.
    const string FoldHide = "<button type=\"button\" class=\"fold-hide\">Hide</button>";

    // A change as a signed percentage: 0.261794 is +26.2%, and a fall keeps its own sign.
    // see: A figure that rose or fell is drawn green or red with its sign on every page
    static string Signed(decimal fraction) => (fraction > 0 && Figures.Percent(fraction) != Figures.Percent(0m) ? "+" : string.Empty) + Figures.Percent(fraction);

    // Which provider each part of the row came from, read off the stored source
    // column. A screen that guessed would be a screen deciding what an absence
    // meant, and the three reasons a part can be absent are exactly what this
    // column exists to tell apart.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    static IReadOnlyDictionary<string, string> Attribution(string source)
    {
        try
        {
            using var document = JsonDocument.Parse(source);

            return document.RootElement.EnumerateObject()
                .ToDictionary(part => part.Name, part => part.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            // A row written before the column held an object. Nothing is drawn from
            // it rather than the section refusing, because the figures beside it are
            // still the store's.
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    // The dividend the provider files, from the newest filing alone: the forward annual rate, the
    // forward yield as the provider states it, the payout ratio, the ex-dividend date and the pay
    // date, with the provider it came from, and nothing at all for a company paying none. A row
    // fetched before the part existed says the part is absent and why, as any other part does,
    // because that absence is the store's and a payer drawn as paying none would be wrong.
    // see: The numbers section draws the dividend the provider files from the newest filing alone, and nothing for a company paying none
    static string Dividend(string ticker, JsonElement payload, IReadOnlyDictionary<string, string> source, ConceptFigures? figures = null)
    {
        if (!payload.TryGetProperty("dividend", out var dividend) || dividend.ValueKind != JsonValueKind.Object)
        {
            return Unavailable("dividend", source, "the dividend");
        }

        var from = source.TryGetValue("dividend", out var provider) && provider.Length > 0 ? provider : "no source recorded";

        // A company paying none files a rate of zero and no dates, which draws nothing rather than a
        // row of zeros read as a dividend of nothing.
        var rate = Text(dividend, "forwardAnnualRate");

        if ((rate is null || decimal.Parse(rate, NumberStyles.Float, CultureInfo.InvariantCulture) == 0)
            && Text(dividend, "exDividendDate") is null
            && Text(dividend, "payDate") is null)
        {
            return string.Empty;
        }

        var html = new System.Text.StringBuilder();

        html.Append(Invariant($"<div class=\"numbers-dividend\" data-dividend=\"paid\" data-source=\"{Escaped(from)}\">"));

        // The yield worked at the stored close where the page is handed it, the provider's own beside it read back to its
        // price only where it stands too far from the close.
        // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
        var annual = Number(rate);
        var worked = figures is null ? null : EquityBrief.Core.Report.OneValue.Yield(annual, figures.Close);

        if (worked is { } yieldAtTheClose)
        {
            var stated = Number(Text(dividend, "forwardYield"));

            html.Append(Invariant($"<div class=\"tbl-wrap\"><table class=\"numbers-dividend-table\"><tr><th>Forward annual rate</th>{Meanings.Short("Yield at the close", "Yield at the close" + (figures?.CloseOn is { } on ? Invariant($" of {on:yyyy-MM-dd}") : string.Empty))}<th>Payout ratio</th><th>Ex-dividend date</th><th>Pay date</th></tr><tr>"));
            html.Append(Cell(dividend, "forwardAnnualRate", Figures.PerShare));
            html.Append(Invariant($"<td class=\"num\" data-concept=\"{ConceptCheck.YieldAtTheClose}\" data-concept-value=\"{ConceptCheck.Yield(yieldAtTheClose)}\">{ConceptCheck.Yield(yieldAtTheClose)}{(OneValue.StruckYield(stated, annual, figures!.Close) is { Stale: true } stale ? Invariant($"<small>the provider states {Escaped(Figures.Percent(stale.Value))}, struck at a price of about {Figures.Price(stale.StruckAt)}, stale against the close</small>") : string.Empty)}</td>"));
        }
        else
        {
            html.Append("<div class=\"tbl-wrap\"><table class=\"numbers-dividend-table\"><tr><th>Forward annual rate</th><th>Forward yield, as the provider states it</th><th>Payout ratio</th><th>Ex-dividend date</th><th>Pay date</th></tr><tr>");
            html.Append(Cell(dividend, "forwardAnnualRate", Figures.PerShare));
            html.Append(Cell(dividend, "forwardYield", Figures.Percent));
        }

        html.Append(Cell(dividend, "payoutRatio", Figures.Percent));

        foreach (var date in new[] { "exDividendDate", "payDate" })
        {
            html.Append(Text(dividend, date) is { } day
                ? Invariant($"<td data-{date}=\"{day}\">{day}</td>")
                : Invariant($"<td class=\"degraded\" data-{date}=\"absent\">not filed</td>"));
        }

        html.Append("</tr></table></div>");
        // The provider stays on the element and out of the words: a reader is told when the figures
        // were fetched, and whose feed they came from is the store's record rather than the report's.
        // The dividend is as of the newest fetch, whose copy is read over the newest filing's own.
        html.Append("<p class=\"dividend-source\">As of the newest fetch of the company's figures.</p></div>");

        return html.ToString();
    }

    // Management's own forecast, as filed, with the exhibit and the date it came
    // from. Never a figure: the release states it in a sentence and a range pulled
    // out of prose by pattern is neither computed from stored data nor copied from a
    // payload with its filing date.
    // see: Guidance is stored as management's own prose, and the facts file carries each figure the passage states as the claim checker reads it
    static string Guidance(JsonElement payload, IReadOnlyDictionary<string, string> source)
    {
        if (!payload.TryGetProperty("guidance", out var guidance) || guidance.ValueKind != JsonValueKind.Object)
        {
            return Unavailable("guidance", source, "the guided quarter");
        }

        var document = Text(guidance, "document") ?? string.Empty;
        var filedOn = Text(guidance, "filedOn") ?? string.Empty;

        if (!guidance.TryGetProperty("located", out var located) || !located.GetBoolean())
        {
            // Not the same statement as a company that guided nothing, and the
            // exhibit named beside it is the evidence for which of the two it was.
            // A heading locates the passage for five of twelve filers measured.
            return "<p class=\"degraded\" data-absent=\"guidance\" data-guidance=\"not located\""
                + FormattableString.Invariant($" data-exhibit=\"{document}\" data-filed=\"{filedOn}\">")
                + "The earnings release filed on " + filedOn + " is stored and no heading in it locates a "
                + "guidance passage, which is not the same as this company stating none. The exhibit is "
                + document + ".</p>";
        }

        var heading = Text(guidance, "heading") ?? string.Empty;
        var passage = Text(guidance, "passage") ?? string.Empty;

        return "<details class=\"guidance-fold\"><summary>What management said with its results, in its own words</summary>"
            + "<blockquote class=\"guidance\" data-guidance=\"located\""
            + FormattableString.Invariant($" data-exhibit=\"{document}\" data-filed=\"{filedOn}\"")
            + FormattableString.Invariant($" data-heading=\"{heading}\">")
            + "<p class=\"guidance-heading\">" + ReaderText.AsWritten(Escaped(heading)) + ", as management filed it on " + filedOn + "</p>"
            + Passage(passage)
            + "<p class=\"guidance-source\">From " + document + ", the exhibit to that day's results "
            + "announcement. Management's own words, not a figure this report computed.</p></blockquote>"
            + FoldHide + "</details>";
    }

    // Management's passage as a list where the release marks its points with bullets, a point to
    // an item and a point it marks as beneath another set in, and as one paragraph where it marks
    // none. The items are the passage cut at its own marks and never edited, and what stands before
    // the first mark opens the list as a paragraph of its own.
    static string Passage(string passage)
    {
        var points = BulletMarks.Matches(passage);

        if (points.Count == 0)
        {
            return "<p class=\"guidance-passage\"" + ReaderText.AsFiledMark + ">" + Escaped(passage) + "</p>";
        }

        var html = new System.Text.StringBuilder();
        var before = passage[..points[0].Index].Trim();

        if (before.Length > 0)
        {
            html.Append("<p class=\"guidance-passage\"" + ReaderText.AsFiledMark + ">").Append(Escaped(before)).Append("</p>");
        }

        html.Append("<ul class=\"guidance-passage\"" + ReaderText.AsFiledMark + ">");

        foreach (Match point in points)
        {
            html.Append(point.Groups["mark"].Value == "◦" ? "<li class=\"beneath\">" : "<li>")
                .Append(Escaped(point.Groups["point"].Value.Trim()))
                .Append("</li>");
        }

        return html.Append("</ul>").ToString();
    }

    // A bullet a release marks a point with, and a hollow one it marks a point beneath another with.
    static readonly Regex BulletMarks = new("(?<mark>[•◦])(?<point>[^•◦]+)", RegexOptions.CultureInvariant);

    // The segment table, as the archive rendered it, for the newest period the
    // table states.
    //
    // Every group the table carries, in the order it carries them, because two
    // groups of one captured table share a member and two labels repeat: a screen
    // that keyed on the label would draw one of them and drop the other.
    static string Segments(JsonElement payload, IReadOnlyDictionary<string, string> source, string currency)
    {
        if (!payload.TryGetProperty("segments", out var segments) || segments.ValueKind != JsonValueKind.Object)
        {
            return Unavailable("segments", source, "the segment table");
        }

        var report = Text(segments, "report") ?? string.Empty;
        var periods = segments.GetProperty("periods").EnumerateArray().ToArray();

        // The shortest period over months the table states, which is the quarter. A table
        // carrying three months and nine months under the same end date would
        // otherwise show three quarters of a year as one, and a balance date, at no months,
        // would stand for the quarter and every income line read as not filed.
        var shortest = EquityBrief.Core.Report.SegmentTable.ShortestMonths(periods.Select(period => period.GetProperty("months").GetInt32()));

        var ended = periods
            .Where(period => period.GetProperty("months").GetInt32() == shortest)
            .Select(period => period.GetProperty("ended").GetString() ?? string.Empty)
            .DefaultIfEmpty(string.Empty)
            .Max(StringComparer.Ordinal)!;

        var html = new System.Text.StringBuilder();

        html.Append("<div class=\"tbl-wrap\">");
        html.Append("<table class=\"numbers-segments\"" + EquityBrief.Web.Marks.RepeatedRows.Records(EquityBrief.Web.Marks.RepeatedRows.FilingSegments))
            .Append(FormattableString.Invariant($" data-report=\"{report}\" data-months=\"{shortest}\""))
            .Append(FormattableString.Invariant($" data-period-end=\"{ended}\">"));

        html.Append("<tr><th>Line</th><th>Figure</th></tr>");

        var rows = 0;

        // A group's label once, as a row heading the lines beneath it, rather than on every line.
        // Grouped by the table's own groups rather than by label, since two of them can share one.
        // A line the table files with a colon and no figure heads the lines after it in the filing,
        // so it is drawn as the heading it is rather than as a figure not filed.
        foreach (var (label, figures) in Grouped(segments))
        {
            var quarter = figures
                .Where(figure => figure.GetProperty("months").GetInt32() == shortest
                    && (figure.GetProperty("ended").GetString() ?? string.Empty) == ended)
                .ToArray();

            if (quarter.Length == 0)
            {
                continue;
            }

            html.Append(FormattableString.Invariant($"<tr class=\"segment-group\" data-segment=\"{label}\"><th colspan=\"2\"{ReaderText.AsFiledMark}>{FieldWords.Spaced(FieldWords.FilerLabel(label))}</th></tr>"));

            foreach (var figure in quarter)
            {
                var value = figure.GetProperty("value");
                var line = FieldWords.FilerLabel(figure.GetProperty("lineItem").GetString() ?? string.Empty);

                if (value.ValueKind != JsonValueKind.String && line.EndsWith(':'))
                {
                    html.Append(FormattableString.Invariant($"<tr class=\"segment-heading\" data-segment=\"{label}\"><td colspan=\"2\">{line}</td></tr>"));
                }
                else
                {
                    html.Append(FormattableString.Invariant($"<tr data-segment=\"{label}\">"))
                        .Append("<td>").Append(line).Append("</td>")
                        .Append(value.ValueKind == JsonValueKind.String
                            ? "<td class=\"num\" data-segment-figure=\"" + value.GetString() + "\">" + SegmentFigure(value.GetString()!, figure, currency) + "</td>"
                            : "<td class=\"degraded\" data-segment-figure=\"absent\">not filed</td>")
                        .Append("</tr>");
                }

                rows++;
            }
        }

        // A table filed at an instant rather than over months is said as at its day.
        var period = shortest == 0
            ? FormattableString.Invariant($"As at {ended}")
            : FormattableString.Invariant($"The {shortest} {(shortest == 1 ? "month" : "months")} to {ended}");

        html.Append("</table></div>");
        html.Append("<p class=\"segments-source\">")
            .Append(FormattableString.Invariant($"{period}, from {report} of that filing, {rows} {(rows == 1 ? "line" : "lines")}."))
            .Append("</p>");

        return html.ToString();
    }

    // The consolidated rows first, labelled for what they are, then every group in
    // the order the table states them.
    static IEnumerable<(string Label, IReadOnlyList<JsonElement> Figures)> Grouped(JsonElement segments)
    {
        yield return ("The company", [.. segments.GetProperty("consolidated").EnumerateArray()]);

        foreach (var group in segments.GetProperty("groups").EnumerateArray())
        {
            yield return (
                group.GetProperty("label").GetString() ?? string.Empty,
                [.. group.GetProperty("figures").EnumerateArray()]);
        }
    }

    // A figure in the table's currency in its scale, a unit of "$" or the currency's code being that money, and one that is
    // not carrying the unit it is in, as filed, which is how a count of two segments stops reading as two million of them.
    // The XBRL's own names for a plain count, "Integer" and a name written with an underscore, are no word to read, so the
    // count stands alone.
    static string SegmentFigure(string stored, JsonElement figure, string currency) =>
        figure.GetProperty("unit").ValueKind != JsonValueKind.String || figure.GetProperty("unit").GetString() is "$" || figure.GetProperty("unit").GetString() == currency
            ? Drawn(stored, value => Figures.Money(value, currency))
            : figure.GetProperty("unit").GetString() is { } unit && !unit.Contains('_') && !string.Equals(unit, "Integer", StringComparison.Ordinal)
                ? stored + " " + unit
                : stored;

    // A part the archive supplies and this row does not carry, with the reason read
    // off the source column rather than assumed. A read that did not happen and a
    // provider that served nothing are different mornings, and neither is a blank.
    static string Unavailable(string part, IReadOnlyDictionary<string, string> source, string what)
    {
        var reason = source.TryGetValue(part, out var stated) ? stated : string.Empty;

        return "<p class=\"degraded\" data-absent=\"" + part + "\""
            + FormattableString.Invariant($" data-reason=\"{reason}\">")
            + Capitalised(what) + " is absent rather than empty, and the row says why: "
            + (reason.Length > 0 ? reason : "no source is recorded for this part") + ".</p>";
    }

    static string Capitalised(string what) =>
        what.Length == 0 ? what : char.ToUpperInvariant(what[0]) + what[1..];

    // The archive's own text, drawn as text. A release exhibit is a filer's prose
    // and this report quotes it, so the markup it might carry is shown rather than
    // rendered.
    static string Escaped(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    // The balance sheet, from the newest filing and labelled with its date. The
    // figures on this block are as of a filing rather than as of the fetch, which is
    // why the date is drawn beside them.
    // A quarter's Filed cell: the day the SEC's filings state, and where they state none, words saying so.
    // see: A quarter's filing date is read from the SEC's own filings, and where they hold none the page says so
    public static string FiledCell(string period, IReadOnlyDictionary<DateOnly, DateOnly>? secFiled) =>
        DateOnly.TryParseExact(period, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) && EquityBrief.Core.Report.SecFiled.Of(end, secFiled) is { } filed
            ? Day(filed)
            : "<span class=\"degraded\">" + EquityBrief.Core.Report.SecFiled.NotOnFile + "</span>";

    // The day the SEC's filings state for the newest filing's quarter, none where they state none.
    public static DateOnly? FiledShown(IReadOnlyList<FilingRow> filings, IReadOnlyDictionary<DateOnly, DateOnly>? secFiled)
    {
        if (filings.Count == 0)
        {
            return null;
        }

        using var newest = JsonDocument.Parse(filings[0].Payload);

        return DateOnly.TryParseExact(Text(newest.RootElement, "periodEnd"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
            ? EquityBrief.Core.Report.SecFiled.Of(end, secFiled)
            : null;
    }

    static string Sheet(JsonElement payload, DateOnly filed, string currency)
    {
        if (!payload.TryGetProperty("balanceSheet", out var sheet) || sheet.ValueKind != JsonValueKind.Object)
        {
            return "<p class=\"degraded\" data-absent=\"balanceSheet\">No balance sheet is stored for " +
                "this filing.</p>";
        }

        var html = new System.Text.StringBuilder();

        html.Append("<div class=\"tbl-wrap\">");
        html.Append(CultureInfo.InvariantCulture, $"<table class=\"numbers-balance-sheet\" data-filed=\"{Day(filed)}\">");
        html.Append("<tr><th>Total assets</th><th>Total liabilities</th><th>Equity</th><th>Cash</th><th>Net debt</th></tr><tr>");
        foreach (var name in new[] { "totalAssets", "totalLiabilities", "equity", "cash", "netDebt" })
        {
            html.Append(Cell(sheet, name, value => Figures.Money(value, currency)));
        }
        html.Append("</tr></table></div>");

        return html.ToString();
    }

    // The valuation on each earnings basis, with the basis beside the ratio. Both
    // are stored values, and the basis is drawn because a multiple without the
    // earnings figure it was struck on is a number nobody can check.
    static string Valuation(JsonElement payload, ConceptFigures? figures = null)
    {
        if (!payload.TryGetProperty("valuation", out var valuation) || valuation.ValueKind != JsonValueKind.Object)
        {
            return "<p class=\"degraded\" data-absent=\"valuation\">No valuation is stored for this " +
                "name's newest filing.</p>";
        }

        var bases = payload.TryGetProperty("epsBases", out var held) && held.ValueKind == JsonValueKind.Object
            ? held
            : default;

        var html = new System.Text.StringBuilder();

        html.Append("<div class=\"tbl-wrap\">");
        html.Append("<table class=\"numbers-valuation\"><tr><th>Basis</th><th>Earnings per share</th><th>Price to earnings</th></tr>");

        if (figures is null)
        {
            html.Append(CultureInfo.InvariantCulture, $"<tr data-basis=\"trailing\"><td>trailing</td>{Cell(bases, "trailing", Figures.PerShare)}{Cell(valuation, "trailingPe", Figures.Multiple)}</tr>");
            html.Append(CultureInfo.InvariantCulture, $"<tr data-basis=\"forward\"><td>next year</td>{Cell(bases, "nextYear", Figures.PerShare)}{Cell(valuation, "forwardPe", Figures.Multiple)}</tr>");
            html.Append("</table></div>");

            return html.ToString();
        }

        // Each multiple worked at the stored close on the earnings it names, the provider's own beside it read back to its
        // price, and a key saying which earnings each divides by.
        // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
        var close = figures.Close;
        var trailing = Number(Text(bases, "trailing"));
        var nextYear = Number(Text(bases, "nextYear"));

        string Worked(string concept, double? multiple, ProviderFigure? provider, string providerDrawn) =>
            multiple is { } value
                ? Invariant($"<td class=\"num\" data-concept=\"{concept}\" data-concept-value=\"{value.ToString("0.0", CultureInfo.InvariantCulture)}\">{value.ToString("0.0", CultureInfo.InvariantCulture)}{(provider is { Stale: true } ? Invariant($"<small>{StaleNote(provider, providerDrawn).TrimStart(';', ' ')}</small>") : string.Empty)}</td>")
                : "<td class=\"degraded\">not worked: no earnings stored</td>";

        if (figures.FiledMultiple is { } filed)
        {
            html.Append(Invariant($"<tr data-basis=\"filed\"><td>trailing, as filed with the SEC under GAAP</td><td class=\"degraded\">the net income and shares filed</td>{Worked(ConceptCheck.TrailingMultiple, filed, null, string.Empty)}</tr>"));
            html.Append(Invariant($"<tr data-basis=\"trailing\"><td>trailing, as the provider files it, adjusted</td>{Cell(bases, "trailing", Figures.PerShare)}<td class=\"num\">{Escaped(Drawn(Text(valuation, "trailingPe"), Figures.Multiple))}{(OneValue.StruckMultiple(Number(Text(valuation, "trailingPe")), trailing, close) is { Stale: true } stale ? Invariant($"<small>struck at a price of about {Figures.Price(stale.StruckAt)}, stale against the close</small>") : string.Empty)}</td></tr>"));
        }
        else
        {
            html.Append(Invariant($"<tr data-basis=\"trailing\"><td>trailing, the provider's earnings, adjusted</td>{Cell(bases, "trailing", Figures.PerShare)}{Worked(ConceptCheck.TrailingMultiple, figures.NightsMultiple ?? OneValue.Multiple(close, trailing), OneValue.StruckMultiple(Number(Text(valuation, "trailingPe")), trailing, close), Drawn(Text(valuation, "trailingPe"), Figures.Multiple))}</tr>"));
        }

        html.Append(Invariant($"<tr data-basis=\"forward\"><td>next year, the analysts' estimate</td>{Cell(bases, "nextYear", Figures.PerShare)}{Worked(ConceptCheck.ForwardMultiple, OneValue.Multiple(close, nextYear), OneValue.StruckMultiple(Number(Text(valuation, "forwardPe")), nextYear, close), Drawn(Text(valuation, "forwardPe"), Figures.Multiple))}</tr>"));
        html.Append("</table></div>");
        html.Append(Invariant($"<p class=\"valuation-key\">{Escaped(ValuationKey(figures))}</p>"));

        return html.ToString();
    }

    // The one line saying which earnings each multiple divides by.
    public static string ValuationKey(ConceptFigures figures) =>
        (figures.CloseOn is { } on ? Invariant($"Each multiple is the close of {on:yyyy-MM-dd} over the earnings it names: ") : "Each multiple is the stored close over the earnings it names: ")
        + (figures.FiledMultiple is not null ? "the trailing one over the net income a share filed with the SEC, under GAAP; " : "the trailing one over the provider's trailing earnings, adjusted; ")
        + "the forward one over the analysts' estimate for next year, adjusted as analysts state it; and the provider's own multiples over its own earnings at a price of its own, drawn only where they agree with the close.";

    // One figure, drawn at the places it is read at, with the stored text on the
    // cell as well so a test reads back what was written rather than what was
    // rendered. A figure the filing does not carry says so in words rather than as
    // an empty cell.
    static string Cell(JsonElement holder, string name, Func<decimal, string> read)
    {
        var value = Text(holder, name);

        return value is null
            ? $"<td class=\"degraded\" data-{name}=\"absent\">not filed</td>"
            : $"<td class=\"num\" data-{name}=\"{value}\">{Drawn(value, read)}</td>";
    }

    // A date as the store holds it. Formatted here rather than in an
    // interpolation hole, because a hole carrying a date format is a form
    // `clock-usage` reads off the literal and the pinned forms it accepts do not
    // include a StringBuilder handed a provider. The date reaches the hole as text
    // that was already formatted invariantly, which is the same guarantee by a
    // route the reader can see.
    static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string? Text(JsonElement holder, string name) =>
        holder.ValueKind == JsonValueKind.Object
        && holder.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // The sizing arithmetic and the earnings rule, as the plan section states
    // them. Every figure is read off the ladder row, which derived them from its
    // own prices, so nothing here computes and nothing can drift.
    // see: A screen reads and renders, and each figure it works out at a price or from stored figures has one function in the core
    public static string Arithmetic(LadderRow? ladder)
    {
        if (ladder is null)
        {
            return string.Empty;
        }

        using var plan = JsonDocument.Parse(ladder.Plan);
        var figures = plan.RootElement.GetProperty("arithmetic");
        var prints = plan.RootElement.GetProperty("earningsRule").EnumerateArray().ToArray();

        var html = new System.Text.StringBuilder();

        html.Append(CultureInfo.InvariantCulture, $"<section class=\"plan-arithmetic\" data-ticker=\"{ladder.Ticker}\">");

        if (figures.GetProperty("absent").GetString() is { } absent)
        {
            html.Append(CultureInfo.InvariantCulture, $"<p class=\"degraded\" data-absent=\"true\">{absent}</p>");
        }
        else
        {
            html.Append("<div class=\"tbl-wrap\">");
            html.Append("<table class=\"arithmetic-table\">");
            html.Append("<tr><th>From</th><th class=\"num\">Entry</th><th class=\"num\">Risk</th><th class=\"num\">Reward</th><th class=\"num\">Reward to risk</th></tr>");

            html.Append(CultureInfo.InvariantCulture,
                $"<tr data-from=\"first\"><td>the first tranche</td>{Figure(figures, "firstEntry", Figures.Price)}" +
                $"{Figure(figures, "firstRisk", Figures.Price)}{Figure(figures, "firstReward", Figures.Price)}" +
                $"{Figure(figures, "firstRewardToRisk", Figures.Ratio)}</tr>");

            if (figures.GetProperty("blendedEntry").GetString() is not null)
            {
                html.Append(CultureInfo.InvariantCulture,
                    $"<tr data-from=\"blended\"><td>the blended first two</td>{Figure(figures, "blendedEntry", Figures.Price)}" +
                    $"{Figure(figures, "blendedRisk", Figures.Price)}{Figure(figures, "blendedReward", Figures.Price)}" +
                    $"{Figure(figures, "blendedRewardToRisk", Figures.Ratio)}</tr>");
            }

            html.Append("</table></div>");

            // The break-even, which is what the plan demands of itself rather
            // than a benchmark borrowed from elsewhere.
            var breakEven = figures.GetProperty("breakEven").GetString();

            html.Append(CultureInfo.InvariantCulture, $"<p class=\"break-even\" data-break-even=\"{breakEven}\">");
            html.Append(breakEven is null
                ? "This plan states no break-even, because its first tranche has no reward to set against its risk.</p>"
                : $"This plan is worth taking if its first tranche reaches the target before the stop more than {Drawn(breakEven, Figures.Percent)} of the time.</p>");

            // The worked sizing example, from a risk budget the reader chooses.
            // The plan places a position and never sizes one, so the budget is a
            // sentence rather than a figure this system holds.
            // see: The plan places a position and never sizes one
            html.Append(CultureInfo.InvariantCulture,
                $"<p class=\"sizing\" data-risk=\"{figures.GetProperty("firstRisk").GetString()}\">" +
                $"Sizing is yours: a risk budget divided by {Drawn(figures.GetProperty("firstRisk").GetString(), Figures.Price)} " +
                $"is the number of shares the first tranche takes. This tool places the position and " +
                $"never sizes it.</p>");
        }

        if (prints.Length > 0)
        {
            html.Append("<div class=\"sub\">Earnings moves against the first tranche's stop</div><div class=\"tbl-wrap\">");
            html.Append("<table class=\"earnings-rule\"><tr><th>Print</th><th>Session</th><th class=\"num\">One-day move, in price</th><th class=\"num\">Against the stop</th></tr>");

            foreach (var print in prints)
            {
                var share = print.GetProperty("shareOfStop").GetString();

                html.Append(CultureInfo.InvariantCulture,
                    $"<tr data-print=\"{print.GetProperty("eventDate").GetString()}\">" +
                    $"<td class=\"nw\">{print.GetProperty("eventDate").GetString()}</td>" +
                    $"<td class=\"nw\">{print.GetProperty("session").GetString()}</td>" +
                    $"{Figure(print, "move", Figures.Price)}");
                html.Append(share is null
                    ? "<td>no stop to measure against</td></tr>"
                    : $"<td class=\"num\" data-share-of-stop=\"{share}\">{Drawn(share, Figures.Percent)} of the stop distance</td></tr>");
            }

            html.Append("</table></div>");
        }

        html.Append("</section>");

        return html.ToString();
    }

    static decimal Price(JsonElement row, string name) =>
        decimal.Parse(row.GetProperty(name).GetString()!, CultureInfo.InvariantCulture);

    // One of the plan's figures in its cell, drawn at the places it is read at with the stored
    // value on the cell, and a figure the plan does not state said in a word.
    static string Figure(JsonElement holder, string name, Func<decimal, string> read) =>
        holder.GetProperty(name).GetString() is { } stored
            ? $"<td class=\"num\" data-{Attribute(name)}=\"{stored}\">{Drawn(stored, read)}</td>"
            : $"<td data-{Attribute(name)}=\"none\">none</td>";

    // A stored field's name as an attribute's, so firstRewardToRisk is read back off
    // data-first-reward-to-risk.
    static string Attribute(string name) =>
        string.Concat(name.Select(letter => char.IsUpper(letter) ? "-" + char.ToLowerInvariant(letter) : letter.ToString()));

    // The condition in words. The enum's names are what the store holds and are
    // not what a reader reads, and this is the one place the two are paired.
    //
    // It ended in a catch-all arm until 5.4, so a sixth condition, a typo or an
    // unset value rendered as the sentence for reaching the zone with nothing
    // failing, and no test in the suite asserted any plan sentence at all. The
    // phase 4 sign-off found it and 5.4 owes it.
    //
    // Every condition the enum carries has its own arm and anything else throws.
    // A sentence a reader acts on that was produced by a value nobody wrote is
    // exactly the failure a catch-all makes invisible: it looks like a plan and
    // it is a default.
    // see: Every figure carries a plain-language key
    static string Words(string? condition) => condition switch
    {
        nameof(TrancheCondition.AvailableNow) => "this price now",
        nameof(TrancheCondition.FailedBreakdown) => "a failed breakdown back into the zone",
        nameof(TrancheCondition.FirstCloseBackAbove) => "the first close back above the zone after a dip",
        nameof(TrancheCondition.SecondDayAfterAShock) => "the second day after a shock, once the first day's low has held",
        nameof(TrancheCondition.ReachesTheZone) => "the price reaching the zone",
        _ => throw new InvalidOperationException(
            $"The stored plan carries the condition '{condition ?? "null"}', which this mapping has no words for. " +
            "A sentence a reader acts on that was produced by a value nobody wrote is what a catch-all arm " +
            "makes invisible, so the page fails rather than rendering a default."),
    };

    // What a traded exit does with the position. Each traded exit's fraction is an equal share
    // of the whole position and the shares sum to all of it, so every exit below the top sells
    // its share at its band, and the top sells none at a price: the last share, the whole
    // position where it is the only exit traded, is held on a stop trailed under the price.
    // see: Each traded exit sells an equal fraction of what is held, and the top of the ladder trails
    static string ExitWords(string? fraction, bool trailing) =>
        !trailing ? $"sell {fraction} of the position"
        : fraction == "1/1" ? "the whole position is held on a stop trailed under the price, not sold at a price"
        : $"the last {fraction} is held on a stop trailed under the price, not sold at a price";

    // The same two in the reader's words, as a buy point's fold on Tonight draws the plan, every condition the enum
    // carries its own arm as above.
    // see: A redesigned page speaks in the reader's words: every card opens on a sentence from its numbers, and no internal term reaches the screen outside the glossary
    static string PlainWords(string? condition) =>
        condition == nameof(TrancheCondition.SecondDayAfterAShock) ? "the second day after a shock, once the price has stayed above the first day's low" : Words(condition);

    static string PlainExitWords(string? fraction, bool trailing) =>
        !trailing ? ExitWords(fraction, trailing)
        : fraction == "1/1" ? "the whole position is kept on a rising stop under the price, not sold at a price"
        : $"the last {fraction} is kept on a rising stop under the price, not sold at a price";

    public static string Region(
        SinglePageApp page,
        MarkRenderer marks,
        string ticker,
        IReadOnlyList<BarRow> bars,
        IReadOnlyList<IndicatorRow> indicators,
        IReadOnlyList<LevelRow> levels,
        IReadOnlyList<ProfileRow> profile,
        LadderRow? ladder,
        CalendarRow? nextEvent,
        IReadOnlyList<MoveRow> moves,
        IReadOnlyList<FilingRow>? fundamentals = null,
        YearExtremes? year = null,
        ListingRow? listing = null,
        string? previousOnTheList = null,
        string? nextOnTheList = null,
        IReadOnlyList<SectionStateRow>? sections = null,
        StalenessVerdict? staleness = null,
        IReadOnlyList<WrittenSectionRow>? written = null,
        string? pass = null,
        SpendVerdict? spend = null,
        IReadOnlyList<CitedDocumentRow>? cited = null,
        IReadOnlyList<CalendarRow>? events = null,
        IReadOnlyList<(string RunId, decimal Spend)>? priced = null,
        DateOnly? today = null,
        SuspectSeriesRow? suspect = null,
        NoYearRow? noYear = null,
        UniverseRow? member = null,
        DateOnly? night = null,
        IReadOnlyList<UniverseRow>? universe = null,
        IReadOnlyList<PeerReadingRow>? peerReadings = null,
        IReadOnlyList<ReactionRow>? reactions = null,
        DateOnly? notAMemberOn = null,
        SwingReadingRow? swing = null,
        GateResultRow? gates = null,
        bool? watched = null,
        IReadOnlyList<PickCell>? earlier = null,
        FundamentalReadingRow? reading = null,
        IReadOnlyList<QuarterDatesRow>? readQuarters = null,
        IReadOnlyList<CloseRow>? peerCloses = null,
        EquityBrief.Core.Filter.MissedGate? missed = null,
        // The plan the filter version the name's gate row was stored under reads, by its word, which names the
        // plan the night's live rule read where the row itself stores no input.
        string? versionPlan = null,
        // What was written about the company in the thirty days before the night, with its labels.
        NewsView? news = null,
        // The name's rows on the page's list for the night, on a night the setup families drew it.
        IReadOnlyList<FamilyPickRow>? familyPicks = null,
        // What the page says where the sector heavyweights hold the name as of the night, or chose it and have still to buy it.
        string? heavyweight = null,
        // The name's member readings for the page's night, under the index that held it, and its company's rating counts
        // as its newest fetch on or before the night filed them.
        MemberReadingRow? memberReading = null,
        RatingsRow? ratings = null,
        // The name's cards on the night, the family that listed it first in the page's order.
        IReadOnlyList<DecisionCardRow>? decisionCards = null,
        // The account and the taken trades its card draws, none for an export or an earlier night.
        CardContext? cardContext = null,
        // The chart's averages over the sessions the indicator rows leave empty, read through the pulled history.
        IReadOnlyList<ChartAverageRow>? warmed = null,
        // The delayed quote stored for the session the page is drawn in and the session itself, the newest fetch's quarters
        // and the forward rate the tiles read, the index that holds the name, and whether the page asks for its quote.
        LiveQuoteView? quote = null,
        QuoteSession? quoteSession = null,
        IReadOnlyList<EquityBrief.Core.Tiles.TileQuarter>? tileQuarters = null,
        decimal? forwardRate = null,
        string? indexCode = null,
        bool asksForQuotes = false,
        // What the latest quarter, the margins, the analysts, the dividend and the valuation read, as the read API handed it.
        ReportInputs? reportInputs = null,
        // What the typical earnings move, the long view, the chart's marks and the moves' causes read, as the read API
        // handed it.
        HistoryInputs? historyInputs = null,
        // The SEC's facts as first filed for the name's filer, which the sources check the latest quarter's lines against.
        IReadOnlyList<EquityBrief.Core.Ledger.FiledFactRow>? filedFacts = null,
        // The chart of what is behind the stock, worked out from the readings the night stored, from 19.2.
        BehindItView? behind = null,
        // The scorecard the night stored for the stock and its own readings the ledger stored, which its fundamentals
        // card is written from, from 22.8.
        FundamentalScoreRow? score = null,
        IReadOnlyList<double?>? scoreReadings = null,
        // What the page says where the Fundamentals family bought the name on the night, keeps a trade in it or flagged it,
        // from 22.13.
        string? improving = null,
        // What the page says where Quality at a fair price holds the name or chose it to buy, from the 22.9 correction.
        string? quality = null,
        // The models the run log names on a priced call, which tell a paid model from a local one where no profile names it.
        IReadOnlySet<string>? paidModels = null,
        // Every report day the calendar holds for the name, which the reported day and the next report read after its stored
        // quarters.
        IReadOnlyList<DateOnly>? calendarReports = null,
        // The quarters of the newest fetch on or before the night, which name its reports where the night fetched them after
        // its readings ran; a page handed none reads the reading's own fetch.
        // see: A page names a company's newest report from the night its quarter is stored, which the night's readings ran before
        IReadOnlyList<QuarterDatesRow>? reportedQuarters = null,
        // The model profiles the settings name and the profile each section is written under.
        IReadOnlyList<JobProfile>? profiles = null,
        IReadOnlyDictionary<string, string>? sectionProfiles = null,
        // Every research pass's cost as the run page counts it, with the seven nights its table reads.
        (IReadOnlyList<PassCost> Passes, DateOnly From, DateOnly Through)? passCosts = null,
        // What a page waiting on its newest quarter reads its expected day from: the calendar's report date, the quarters
        // fetch's asks and the first day the archive's facts carried each period's end.
        (DateOnly Released, (DateOnly? ReportDate, IReadOnlyList<EquityBrief.Core.Report.QuarterAskRow> Asks, IReadOnlyList<EquityBrief.Core.Report.FirstFiled> Filed) Read)? quarterWaitInputs = null,
        // The name's two newest swing lows confirmed by the night, which the trend rule compares.
        IReadOnlyList<EquityBrief.Core.Report.SwingLow>? swingLows = null,
        // The newest results release's opening line, which the box management speaks in opens on.
        EquityBrief.Core.Report.ReleaseOpening? newestRelease = null,
        // The history pulled before the store's year, read where the stored year holds no band on a side.
        PulledSeries? pulled = null,
        // The newest pass that wrote one section asked for alone, as its run log row's detail holds it.
        string? aloneDetail = null,
        // The cards the night of the trade a family holds the name on stored, where the page's night lists it under none.
        IReadOnlyList<DecisionCardRow>? heldCards = null,
        // From the 22.1 correction of 2026-11-11 the short-term dip's open trade the name is held on, on any index, which is
        // the held trade where it is the newest open.
        PickCell? heldDip = null,
        // The open trade of the S&P 400's or 600's own pullback, breakout or drift the name is held on, the held trade where it
        // is the newest open.
        PickCell? heldIndex = null,
        // Every account's trades of the name as the page's night stands, which the held trade's box draws its exits and the
        // other trades its account holds from.
        IReadOnlyList<EquityBrief.Core.Paper.OrderStatus>? heldStates = null,
        // The take-profits and stops the newest checked day's checks saw for the name's open trades, until the night records it.
        IReadOnlyList<EquityBrief.Web.App.ReachedRowView>? heldReached = null,
        // The newest stored session each of its accounts' open trades' highs reached the take-profit on while the account held on.
        IReadOnlyDictionary<(string Ticker, DateOnly Bought, decimal Target), DateOnly>? heldOn = null,
        // The newest results release's whole text, which a quarter it reports before its filing is stored reads its
        // segments from.
        string? newestReleaseText = null,
        // Whether the segment commentary was written from the release's own segment table, and none where none is written.
        bool? commentaryFromRelease = null,
        // The dividends the provider's answer does not yet carry.
        IReadOnlyList<DividendWait>? dividendWaits = null,
        // The night's bar where it arrived after the night's day file.
        LateBarRow? lateBar = null,
        // The first day the SEC's filings state each of the stock's periods.
        IReadOnlyDictionary<DateOnly, DateOnly>? secFiled = null,
        // The day the provider's snapshot was fetched and the day the shares were filed.
        DateOnly? fetchedOn = null,
        DateOnly? sharesFiledOn = null,
        // The entry check's reading of the stock on the night.
        EquityBrief.Core.EntryCheck.EntryReading? entryCheck = null,
        // From the operator's order of 2026-11-14 an order from an earlier night still waiting to buy the stock, which the
        // page's opening line names.
        WaitingOrderView? waitingOrder = null,
        // The stock's one page's tabs, which the report's sections are drawn under where they are handed.
        IDictionary<string, System.Text.StringBuilder>? tabs = null,
        // Whether a strategy of the stock's index runs settings that began after the night the page is of, whose older ones' lists,
        // gates and plans no page draws.
        // see: A replaced setting's trades stand on no page and in no total, and every row of them stays stored
        bool newer = false)
    {
        var accepted = written ?? [];
        var leftOut = LeftOut(sections ?? []);

        // The move this name usually makes in a session, off the newest reading the indicator
        // rows hold, which is what every distance on these pages is counted in.
        var typicalMove = indicators
            .Where(row => string.Equals(row.Name, IndicatorSeries.Atr14, StringComparison.Ordinal))
            .OrderBy(row => row.SessionDate)
            .LastOrDefault()?.Value;
        var (cells, causes) = Causes(moves, accepted);

        // Each move's group, for a name the index did not hold on the night the groups were read,
        // names that night as why no group is read for it.
        if (notAMemberOn is { } readOn)
        {
            cells = [.. cells.Select(cell => cell.Group is { } group ? cell with { Group = group with { NotAMemberOn = readOn } } : cell)];
        }

        // Each move's cause as the core takes it, where the page was handed what a cause is read from.
        if (historyInputs is { } causeInputs)
        {
            cells = TakenCauses(cells, bars, reactions ?? [], causeInputs);
        }
        var newest = Pass(pass);
        var notWritten = NotWritten(pass, accepted, leftOut);
        var reportQuarters = reportedQuarters ?? readQuarters;
        var says = reading is null ? null : WhatTheNumbersSay(reading, readQuarters ?? [], StatedOf(fundamentals ?? []), reportQuarters, secFiled);

        // The latest quarter's lines checked against the filing's facts as first filed.
        // see: A figure the filing and the provider's fetch state differently beyond rounding is listed under the sources with the filing first, and the page draws the filing's
        var checkedFigures = EquityBrief.Core.Report.FiguresChecked.Of(filedFacts ?? [], reportInputs?.Fetched.MaxBy(quarter => quarter.PeriodEnd));

        var drawn = bars
            .Select(bar => new ChartBar(bar.SessionDate, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume))
            .ToArray();

        // The averages, aligned to the bars session by session rather than by
        // position. The two queries are ordered the same way and over the same
        // window, so the sequences agree today; aligning on the date is what
        // keeps them agreeing when one of them does not, and a line drawn one
        // slot out would look entirely plausible.
        var bySession = indicators
            .GroupBy(row => row.Name)
            .ToDictionary(
                group => group.Key,
                group => group.ToDictionary(row => row.SessionDate, row => row.Value));

        // A session the indicator rows leave empty draws the value the night read through the sessions before the
        // store's year, where it read one; the rows themselves, and what the bands read, are left as stored.
        // see: The chart's averages are read over the sessions before the store's year from the pulled history at the store's scale, by a step whose figures only the name and chart pages draw
        var before = (warmed ?? []).ToDictionary(
            average => average.Name,
            average => average.Values.ToDictionary(value => value.Session, value => value.Value),
            StringComparer.Ordinal);

        double? Drawn(string name, DateOnly session) =>
            bySession[name].GetValueOrDefault(session) ?? (before.TryGetValue(name, out var filled) && filled.TryGetValue(session, out var value) ? value : null);

        var lines = Averages
            .Where(bySession.ContainsKey)
            .Select(name => new ChartAverage(
                name,
                [.. drawn.Select(bar => Drawn(name, bar.SessionDate))]))
            .ToArray();

        var filings = fundamentals ?? [];

        var readings = IndicatorSeries.Momentum
            .Select(name =>
            {
                var bounds = IndicatorSeries.BoundsOf(name);

                return new MomentumReading(
                    name,
                    [.. indicators.Where(row => row.Name == name).OrderBy(row => row.SessionDate).Select(row => row.Value)],
                    IndicatorSeries.NeutralOf(name),
                    bounds?.Floor,
                    bounds?.Ceiling);
            })
            .ToArray();

        // An average that has no value on any stored session anchors no band, and
        // section 18 says the absence is stated with the bar count rather than
        // left out of the table.
        var absent = Averages
            .Where(name => bySession.TryGetValue(name, out var values) && values.Values.All(value => value is null))
            .Select(name => new AbsentAverage(
                name,
                indicators.Where(row => row.Name == name).Select(row => row.BarCount).DefaultIfEmpty(0).Max()))
            .ToArray();

        // The price the masthead draws, the stored quote where the page is tonight's and drawn inside the session or after
        // a close the bars do not hold yet, and the last close otherwise, which the tiles are worked at.
        var live = SinglePageApp.QuoteDrawn(quote, quoteSession, night, bars.Count > 0 ? bars[^1].SessionDate : null);
        DateOnly? ReportedOn(DateOnly at) => ReportedOnOf(filings, at, reportQuarters, calendarReports);
        DateOnly[] reportedDays = [.. (reportQuarters ?? []).Select(quarter => quarter.ReportDate).OfType<DateOnly>()];

        // see: A plan's arithmetic is flagged beside it as information and changes nothing the plan does
        var cards = WithPlanFlags(
            WithEstimatedReport(
                (decisionCards ?? [])
                    .OrderBy(card => EquityBrief.Core.Families.SetupFamilies.OrderOf(card.Family))
                    .Select(card => CardScreen.View(card, cardContext))
                    .FirstOrDefault(),
                reportedDays,
                ReportedOn),
            FlagBands(levels));

        cards = cards is { } listed ? OnceOpened(listed, bars) : null;

        // The trade a family holds the name on where the night lists it under none: the newest still open of the nights the
        // live list picked it before, with the card that night stored for its family, drawn as the pick's card is.
        // see: A stock held on a family's open trade is drawn with that trade first, its short card and its own exits on the plan and the chart
        var heldTrade = HeldOf(cards, heldDip is null && heldIndex is null ? earlier : [.. earlier ?? [], .. heldDip is { } dip ? [dip] : Array.Empty<PickCell>(), .. heldIndex is { } own ? [own] : Array.Empty<PickCell>()], heldCards, reportedDays, ReportedOn, cardContext?.LongRecords, heldStates, heldReached, heldOn, cardContext?.Register, night ?? (bars.Count > 0 ? bars[^1].SessionDate : null));

        // The next report estimated from the company's own report of the same quarter a year before, which the page draws
        // beside a next report not on file.
        // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
        var estimatedAt = night ?? (bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue);
        var nextEstimated = EquityBrief.Core.Cards.CardLines.EstimatedReport(reportedDays, estimatedAt, ReportedOn(estimatedAt));
        decimal? shownPrice = live?.Price ?? (bars.Count > 0 ? bars[^1].Close : null);
        var quarters = tileQuarters ?? [];
        var tilesNight = night ?? (bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue);
        var tiles = new TilesView(
            EquityBrief.Core.Tiles.NameTiles.Earnings(quarters) is { } earningsTile ? earningsTile with { Quarter = StatedOf(filings).Of(earningsTile.Quarter) } : null,
            EquityBrief.Core.Tiles.NameTiles.Growth(reportInputs?.Trend ?? [], reportInputs?.TrendFetchedOn, quarters) is { } growthTile ? growthTile with { Through = StatedOf(filings).Of(growthTile.Through) } : null,
            shownPrice is { } yieldAt ? EquityBrief.Core.Report.DividendSafety.TileYield(forwardRate, reportInputs?.Dividends ?? [], yieldAt, reportInputs?.TenYears ?? [], tilesNight) : null,
            shownPrice is { } highAt && year is { } extremes && EquityBrief.Core.Tiles.NameTiles.High(highAt, extremes.High, extremes.HighOn, extremes.Low, extremes.LowOn) is { } highTile
                ? highTile with { Kept = historyInputs?.KeptOn is null ? null : extremes.Sessions }
                : null,
            shownPrice,
            live is not null,
            EquityBrief.Core.Report.DividendSafety.PaysNone(forwardRate, reportInputs?.Dividends ?? [], tilesNight),
            ReportedOn(tilesNight));
        var reportView = reportInputs is { } inputs
            ? Report(ticker, inputs, filings, reading, shownPrice, forwardRate, bars, night ?? (bars.Count > 0 ? bars[^1].SessionDate : DateOnly.MinValue), secFiled) with { NewestReport = ReportedOn(tilesNight) }
            : null;

        // A quarter its results release reports before its filing is stored reads its segments from the release's own
        // tables, drawn labelled as the release's until the filing is stored.
        // see: A newer quarter's segments are read from its results release's own tables until its filing is stored, labelled so
        if (reportView?.Quarter is { Reported: { } reportedOn } reported
            && (filings.Count == 0 || reportedOn > filings.Max(filing => filing.FilingDate))
            && newestReleaseText is { } releaseText)
        {
            var revenueLine = reported.Lines.FirstOrDefault(line => string.Equals(line.Line, EquityBrief.Core.Report.QuarterLines.Revenue, StringComparison.Ordinal));

            var released = EquityBrief.Core.Report.ReleaseSegments.Read(releaseText, reported.Quarter, revenueLine?.Reported, revenueLine?.YearEarlier);

            reportView = reportView with
            {
                ReleaseSegments = released,
                CommentaryFromFiling = commentaryFromRelease == false,
                BusinessLines = released is { Clean: true, Rows.Count: > 0 } ? EquityBrief.Core.Report.IndustryCheck.Lines(released) : reportView.BusinessLines,
            };
        }

        // A page whose newest results release reports a quarter after the one it draws, neither the provider's quarters nor
        // a stored filing carrying it yet, names the quarter it awaits and the first day it is expected to read it.
        // see: A page drawing an older quarter than its newest results release reports names the quarter it awaits and the first day it is expected to read it
        EquityBrief.Core.Report.QuarterWait? quarterWait = null;

        if (reportView?.Quarter is { } drawnQuarter
            && !(drawnQuarter.Reported is { } drawnReported && (filings.Count == 0 || drawnReported > filings.Max(filing => filing.FilingDate)))
            && quarterWaitInputs is { } waiting
            && (night ?? (bars.Count > 0 ? bars[^1].SessionDate : (DateOnly?)null)) is { } waitNight)
        {
            var following = drawnQuarter.Quarter.AddMonths(3);

            if (waiting.Released > new DateOnly(following.Year, following.Month, DateTime.DaysInMonth(following.Year, following.Month)))
            {
                quarterWait = EquityBrief.Core.Report.QuarterWaits.Of(waiting.Released, drawnQuarter.Quarter, waitNight, waiting.Read.ReportDate, waiting.Read.Asks, waiting.Read.Filed);
            }
        }

        says = WithFiledMultiple(says, score?.Multiple);

        // What each concept's one value is worked from: the night's close and the company's value at it from the member
        // readings, the bars' newest close where the night stored none, and the scorecard's multiple.
        // see: Each concept a page draws holds one value worked at the stored close beside the provider's own marked stale where struck far from it, and a check flags any concept drawn twice
        var concepts = new ConceptFigures(
            memberReading?.Close ?? (bars.Count > 0 ? bars[^1].Close : null),
            memberReading?.SessionDate ?? (bars.Count > 0 ? bars[^1].SessionDate : null),
            memberReading?.CompanyValue,
            score?.Multiple,
            reportView?.Valuation?.Multiple,
            sharesFiledOn);

        // What the night's list says of the stock, and a stock every gate passed that no strategy of it lists is said to be left out
        // of it, for the reason that list gives.
        var onTheList = TonightScreen.ListedUnder(indexCode ?? Universes.Large.Code, ticker, familyPicks ?? [], [.. (decisionCards ?? []).Select(card => (card.Family, HeldAgainView.Of(card.HeldAgain) is { Ordered: true }))]);
        var passedAll = Passed(listing, gates) is { } every && onTheList is { Family: null, HeldBack.Count: > 0 }
            ? every with { LeftOut = onTheList.HeldBack[0] }
            : Passed(listing, gates);

        return page.NameRegion(
            marks,
            ticker,
            drawn,
            lines,
            [.. levels.Select(level => new ChartBand(level.LowEdge, level.HighEdge, level.Role, level.Immediate, level.Strength))],
            [.. profile.Select(band => new ProfileBand(band.BandLow, band.BandHigh, band.Shares, band.ShareOfPeriod))],
            readings,
            [.. levels.Select(level => new SummaryBand(
                level.LowEdge,
                level.HighEdge,
                level.Role,
                level.Immediate,
                level.Strength,
                level.HasNonAverageAnchor,
                Members(level.Members),
                AwayFromThePrice(bars, level, typicalMove, live)))],
            absent,
            ladder?.TrendState,
            ladder?.AsOf,
            FactStrip(
                ticker,
                bars.Count > 0 ? bars[^1].Close : null,
                nextEvent?.EventDate,
                year,
                filings,
                indicators,
                score?.Multiple,
                reportView?.Valuation?.Multiple,
                concepts,
                night is not null,
                nextEstimated,
                historyInputs?.KeptOn is not null),
            PlanRows(ladder),
            bars.Count > 0 ? bars[^1].Close : 0m,
            EventBook(ladder),
            Arithmetic(ladder),
            says is null ? Numbers(filings, concepts, newestRelease, nextEstimated, reportQuarters, calendarReports, night is not null, secFiled, fetchedOn) : marks.NumbersSay(says, Numbers(filings, concepts, newestRelease, nextEstimated, reportQuarters, calendarReports, night is not null, secFiled, fetchedOn)),
            cells,
            listing?.ListedBy == ListRules.Filter ? [] : FiredReasons(listing),
            previousOnTheList,
            nextOnTheList,
            leftOut,
            staleness is null ? null : ResearchState(staleness),
            causes,
            notWritten,
            spend is null ? null : Paused(spend),
            Written(accepted),
            [.. (cited ?? []).Select(document => new SourceCell(document.Id, document.Title, document.Url, document.PublishedOn, document.Text))],
            PassLine(newest, spend, today),
            Controls(staleness, newest, notWritten, spend, priced, today),
            spend is null || priced is null ? null : passCosts is { } read ? Cost(read.Passes, spend, read.From, read.Through) : Cost(priced, spend),
            Suspect(suspect),
            listing is null ? [] : TonightScreen.WrittenBeforeTheCorrection([listing]),
            noYear is null ? null : new NoYear(noYear.Nights, noYear.Last, noYear.Next),
            new NameMast(member?.Name, member?.Sector, member?.Industry, DayChange(ticker, bars), Universes.ByCode(indexCode)?.Name),
            filings.Count > 0 ? filings.Max(filing => filing.FilingDate) : null,
            night,
            Peers(ticker, universe, peerReadings, night, peerCloses, moves.Select(move => move.GroupMembers).FirstOrDefault(count => count is not null)),
            reactions is null ? null : Reactions(reactions),
            swing is null ? null : Swing(swing),
            gates is null ? null : Gates(gates, versionPlan) with { Rule = listing is { } held && held.SessionDate == gates.SessionDate ? held.ListedBy : ListRules.Reasons },
            passedAll,
            watched,
            earlier,
            gates is not null && missed is not null ? (gates.SessionDate, missed) : null,
            says,
            news,
            onTheList,
            heavyweight,
            memberReading is null ? null : Member(memberReading, ratings) with { SharesFiledOn = sharesFiledOn },
            cards,
            warmed is { Count: > 0 } ? new AveragesFrom(warmed[0].Pull, warmed[0].Reason) : null,
            quote: live,
            quoteSession: quoteSession,
            // A written headline the stored directions contradict gives way to the one code writes.
            // see: A written sentence the stored latest quarter contradicts is withheld where it is drawn, and two sources disagreeing on a beat or a miss are named in one sentence in its place
            headline: (WrittenHeadline(accepted) is { } writtenHeadline && EquityBrief.Core.Research.Directions.Clashes(writtenHeadline.Sentence, EquityBrief.Core.Research.Directions.For(reportView?.Quarter, writtenHeadline.WrittenOn)).Count == 0 ? writtenHeadline : null)
                ?? Headline(member?.Name ?? ticker, cards, passedAll, missed, reading?.State, ladder?.TrendState, waitingOrder, heldTrade, newer),
            tiles: tiles,
            asksForQuotes: asksForQuotes,
            report: reportView,
            rawSegments: RawSegments(filings),
            history: historyInputs is { } inputsOfHistory
                ? History(inputsOfHistory, bars, levels, typicalMove, ladder, reactions ?? [], reportInputs?.Dividends ?? [], year, live)
                : null,
            calendar: bars.Count > 0
                ? Calendar(night ?? bars[^1].SessionDate, events ?? [], forwardRate, reportInputs?.Dividends ?? [], historyInputs?.RawCloses ?? [], filings, nextEstimated, HoldOf(cards, heldTrade)) with { EarlierNight = night is not null }
                : null,
            figuresChecked: ConflictsAsFiled(checkedFigures.Conflicts, StatedOf(filings)),
            filedFactsHeld: checkedFigures.Compared > 0,
            behind: behind,
            standing: Standing(staleness, newest, spend, priced, today, OwnWritten(accepted), IndustryWritten(accepted), passCosts),
            fundamentals: FundamentalsScreen.Of(score, Universes.ByCode(indexCode ?? string.Empty)?.Name, scoreReadings, reportView?.Analysts, reportView?.Insiders, StatedOf(filings)),
            filedMultiple: score?.Multiple,
            improving: improving,
            quality: quality,
            paidModels: paidModels,
            profiles: profiles,
            sectionProfiles: sectionProfiles,
            quarterWait: quarterWait,
            trendWhy: EquityBrief.Core.Report.TrendWords.Why(
                ladder?.TrendState,
                bars.Count > 0 ? bars[^1].Close : null,
                Newest(indicators, IndicatorSeries.Sma50),
                Newest(indicators, IndicatorSeries.Sma200),
                swingLows ?? []),
            olderBands: OlderBandsOf(bars, levels, pulled, typicalMove, (cards ?? heldTrade?.Card) is { } shownPick ? (shownPick.Stop, shownPick.Target) : null),
            aloneLine: Alone(aloneDetail),
            held: heldTrade,
            dividendWaits: dividendWaits,
            lateBar: lateBar,
            filedShown: FiledShown(filings, secFiled),
            entryCheck: entryCheck,
            tabs: tabs,
            newer: newer);
    }

    // The trade a family holds the name on: the newest of the earlier picks still open, with its card from the night it was
    // picked, its fill and its estimated report as a pick's card reads them; none where the night lists the name itself,
    // where no earlier pick is open, or where its night stored no card for its family.
    public static HeldTradeView? HeldOf(DecisionCardView? tonight, IReadOnlyList<PickCell>? earlier, IReadOnlyList<DecisionCardRow>? heldCards, IReadOnlyList<DateOnly> reported, Func<DateOnly, DateOnly?>? reportedOn = null, SetupRecords? records = null, IReadOnlyList<EquityBrief.Core.Paper.OrderStatus>? states = null, IReadOnlyList<EquityBrief.Web.App.ReachedRowView>? reached = null, IReadOnlyDictionary<(string Ticker, DateOnly Bought, decimal Target), DateOnly>? heldOn = null, IReadOnlyList<EquityBrief.Core.Paper.CandidateRow>? register = null, DateOnly? drawnOn = null)
    {
        if (HeldTrade(tonight, earlier, heldCards, reported, reportedOn, records, register, drawnOn) is not { } found)
        {
            return null;
        }

        // The exits its account sells it by are the account's own, read from that account's trade wherever it holds one, and
        // every other trade the same account holds in the stock is drawn beside it. A trade sold after the page's night is read as
        // that night left it.
        // see: The held trade's box draws the exits its account sells by and every trade that account holds in the stock
        var (held, row) = found;
        var open = held.Pick;
        EquityBrief.Core.Paper.OrderStatus[] onTheNight = [.. (states ?? []).Select(state => state.HeldThatDay ?? state).Where(Holds)];

        if (onTheNight.FirstOrDefault(state => string.Equals(state.Family, open.Family, StringComparison.Ordinal) && string.Equals(state.Ticker, open.Ticker, StringComparison.Ordinal) && state.Listed == open.Night) is not { } own)
        {
            return held;
        }

        EquityBrief.Core.Paper.OrderStatus[] also =
        [
            .. onTheNight
                .Where(state => string.Equals(state.Who, own.Who, StringComparison.Ordinal) && string.Equals(state.Ticker, own.Ticker, StringComparison.Ordinal) && state.Listed != own.Listed)
                .DistinctBy(state => state.Listed)
                .OrderByDescending(state => state.Listed),
        ];

        var accountExits = own.Stop is not null || own.TakeProfit is not null;

        return held with
        {
            Card = accountExits ? CardScreen.AsHeld(held.Card, row, own) : held.Card,
            AccountExits = accountExits,
            SoldSoFar = EquityBrief.Core.Paper.OrderStatuses.SoldSoFar(own.Words),
            NoPriceLeft = own.TakeProfit is null ? EquityBrief.Core.Paper.OrderStatuses.HalfTaken(own.Words) : null,
            ExitsKey = EquityBrief.Core.Paper.OrderStatuses.Key(own.Who, own.Ticker, own.Listed),
            AlsoHeld = also,
            Today = [.. (reached ?? []).Where(row => string.Equals(row.Who, own.Who, StringComparison.Ordinal) && string.Equals(row.Ticker, own.Ticker, StringComparison.Ordinal))],

            // see: Selling at the take-profit during the day is decided at the monthly run the operator set, and the pages bring it to the operator
            Broker = own.BoughtOn is { } bought && own.TakeProfit is { } target && heldOn is not null && heldOn.TryGetValue((own.Ticker, bought, target), out var reachedOn)
                ? EquityBrief.Core.Paper.TakeProfitDue.BrokerWords(target, reachedOn)
                : null,
        };
    }

    // A trade its account bought and holds as the page's night stands, the night still writing included.
    static bool Holds(EquityBrief.Core.Paper.OrderStatus state) =>
        state.BoughtOn is not null && state.Kind is EquityBrief.Core.Paper.OrderStatus.Bought or EquityBrief.Core.Paper.OrderStatus.NotRecorded;

    static (HeldTradeView Trade, DecisionCardRow Row)? HeldTrade(DecisionCardView? tonight, IReadOnlyList<PickCell>? earlier, IReadOnlyList<DecisionCardRow>? heldCards, IReadOnlyList<DateOnly> reported, Func<DateOnly, DateOnly?>? reportedOn, SetupRecords? records, IReadOnlyList<EquityBrief.Core.Paper.CandidateRow>? register, DateOnly? drawnOn)
    {
        if (tonight is not null
            || (earlier ?? []).Where(pick => pick.Status == PickStatus.Open && pick.RepeatOf is null).OrderByDescending(pick => pick.Night).FirstOrDefault() is not { } open
            || (heldCards ?? []).FirstOrDefault(card => card.Night == open.Night && string.Equals(card.Family, open.Family, StringComparison.Ordinal)) is not { } row)
        {
            return null;
        }

        var card = WithEstimatedReport(CardScreen.View(row, CardContext.None with { LongRecords = records ?? SetupRecords.None, Register = register }), reported, reportedOn)! with { DrawnOn = drawnOn };

        // From the 23.10 correction of 2026-11-13 a trade a live rule's plan bought at its price holds the stop that plan placed
        // from its fill and the plan's target, not the card's from the listing close.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        return (new HeldTradeView(open.UnderPlan ? card with { Stop = open.StandsAt ?? open.Stop ?? card.Stop, Target = open.Target ?? (open.Parts.Count > 0 ? null : card.Target) } : card, open), row);
    }

    // What the newest pass writing one section asked for alone came to, in one line: written again, not written with why,
    // or the local model not reached with why; none where no section was asked for alone.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    public static AloneLine? Alone(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        using var document = JsonDocument.Parse(detail);
        var root = document.RootElement;

        if (Text(root, "alone") is not { } section
            || Text(root, "outcome") is not { } outcome
            || !DateOnly.TryParseExact(Text(root, "asOf"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asOf))
        {
            return null;
        }

        var why = root.TryGetProperty("notWritten", out var lines) && lines.ValueKind == JsonValueKind.Array
            ? lines.EnumerateArray().Where(line => Text(line, "section") == section).Select(line => Text(line, "reason")).FirstOrDefault()
            : null;
        var wrote = root.TryGetProperty("written", out var drafts) && drafts.ValueKind == JsonValueKind.Array
            && drafts.EnumerateArray().Any(draft => Text(draft, "section") == section);
        var asked = Invariant($"{section} was asked for again alone on the local model on {asOf:yyyy-MM-dd}");

        return new AloneLine(
            section,
            outcome,
            asOf,
            outcome == ReadApi.PassWritten && wrote ? Invariant($"{section} was written again alone on the local model on {asOf:yyyy-MM-dd}.")
            : outcome == ReadApi.PassUnavailable ? asked + ", and the local model was not reached: " + (Text(root, "reason") ?? why ?? "its run says why") + "."
            : why is not null ? asked + ", and it was not written: " + why + "."
            : asked + (Text(root, "reason") is { } reason ? ": " + reason + "." : "."));
    }

    // The bands the pulled history turned at, at the store's scale: the store's first close over the pull's close on that
    // session, for a side the stored year's bands leave empty, and for a side a pick's or a held trade's target or stop lies
    // beyond every stored band on, read out as far as it.
    // see: Older bands are read out as far as a pick's stop and target, marked older and read by nothing else
    static IReadOnlyList<EquityBrief.Core.Report.OlderBand> OlderBandsOf(IReadOnlyList<BarRow> bars, IReadOnlyList<LevelRow> levels, PulledSeries? pulled, double? typicalMove, (decimal? Stop, decimal? Target)? pick = null)
    {
        if (bars.Count == 0 || pulled is not { PulledClose: { } pulledClose, Sessions.Count: > 0 } || pulledClose <= 0 || typicalMove is not { } move)
        {
            return [];
        }

        var close = bars[^1].Close;
        var resistances = levels.Where(level => level.Role == EquityBrief.Core.Levels.LevelSeries.Resistance && level.LowEdge > close).ToArray();
        var supports = levels.Where(level => level.Role == EquityBrief.Core.Levels.LevelSeries.Support && level.HighEdge < close).ToArray();
        var above = resistances.Length == 0 || (pick?.Target is { } target && resistances.All(level => level.HighEdge < target));
        var below = supports.Length == 0 || (pick?.Stop is { } stop && supports.All(level => level.LowEdge > stop));

        return above || below
            ? EquityBrief.Core.Report.OlderBands.Of(
                [.. pulled.Sessions.Select(session => (session.Session, session.High, session.Low))],
                bars[0].Close / pulledClose,
                close,
                Statistic.ToPrice(move),
                above,
                below,
                pick?.Target,
                pick?.Stop,
                resistances.Length == 0 ? null : resistances.Max(level => level.HighEdge),
                supports.Length == 0 ? null : supports.Min(level => level.LowEdge))
            : [];
    }

    // A card whose night found no report on file reads one estimated from the company's own report a year before, with
    // whether it falls inside the hold, in place of the line saying none is on file; one that reported lately reads a note
    // saying when, before any estimate.
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    // see: A page draws one next report date, the calendar's where it stands and otherwise one estimate stated with its source
    public static DecisionCardView? WithEstimatedReport(DecisionCardView? card, IReadOnlyList<DateOnly> reported, Func<DateOnly, DateOnly?>? reportedOn = null)
    {
        if (card is not { } drawn
            || drawn.Lines.FirstOrDefault(line => line.Name == EquityBrief.Core.Cards.CardLines.EarningsName && line.Words.StartsWith("No report date is on file for it, ", StringComparison.Ordinal)) is not { } none)
        {
            return card;
        }

        var stated = reportedOn?.Invoke(drawn.Night);
        var newest = reported.Where(day => day <= drawn.Night).Select(day => (DateOnly?)day).Append(stated <= drawn.Night ? stated : null).Max();
        var estimated = EquityBrief.Core.Cards.CardLines.EstimatedReport(reported, drawn.Night, stated);
        var replacing = EquityBrief.Core.Cards.CardLines.ReportedRecently(newest, drawn.Night, drawn.Cap, estimated)
            ?? (estimated is { } estimate
                ? EquityBrief.Core.Cards.CardLines.EstimatedEarnings(estimate, drawn.Night, drawn.Cap)
                : null);

        return replacing is { } said
            ? drawn with { Lines = [.. drawn.Lines.Select(line => line == none ? new CardLineView(line.Number, line.Name, said.Mark, said.Words) : line)] }
            : card;
    }

    // The card once the open after its night has printed, its fill and the reward against the risk at it said only where it
    // places an order that buys at that open whatever it opens. The night stores that open before its lists, so a page read
    // while it runs still draws the night before's card, and whether an order waiting for a price or buying in a range was
    // bought is its account's to say.
    // see: A next report not on file is estimated from the first report a year back falling clear of the newest report known, and a pick's card restates its fill once the open prints
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    public static DecisionCardView OnceOpened(DecisionCardView card, IReadOnlyList<BarRow> bars) =>
        card.Zone is not null || card.HeldAgain is { Ordered: false } || EquityBrief.Core.Loop.BookRanges.RangedFamily(card.Family, card.Night)
            ? card
            : card with { Fill = EquityBrief.Core.Cards.CardLines.Filled(card.Night, card.Entry, card.Stop, card.Target, bars.Select(bar => (bar.SessionDate, bar.Open))) };

    // An indicator's newest value the rows hold.
    static double? Newest(IReadOnlyList<IndicatorRow> indicators, string name) =>
        indicators.Where(row => string.Equals(row.Name, name, StringComparison.Ordinal) && row.Value is not null).OrderBy(row => row.SessionDate).LastOrDefault()?.Value;

    // The numbers with their last sentence, their valuation's, stating the scorecard's multiple where it holds one, as the
    // rest of the page does.
    public static NumbersSayView? WithFiledMultiple(NumbersSayView? says, double? filed) =>
        filed is { } multiple && says is { Sentences.Count: > 1 } said && said.State != EquityBrief.Core.Quarters.FundamentalState.NoFundamentalsYet
            ? said with { Sentences = [.. said.Sentences.Take(said.Sentences.Count - 1), $"At tonight's close it trades at {MarkRenderer.EarningsMultiple(multiple, filed: true)}."] }
            : says;

    // The day a written report's own newest section was written, and the day its industry's cycle was, which is its
    // theme's and written by a theme pass on a day of its own.
    public static DateOnly? OwnWritten(IReadOnlyList<WrittenSectionRow> accepted) =>
        accepted.Where(section => !string.Equals(section.Section, ClaimRules.CycleSection, StringComparison.Ordinal)).Select(section => (DateOnly?)section.AsOf).Max();

    public static DateOnly? IndustryWritten(IReadOnlyList<WrittenSectionRow> accepted) =>
        accepted.Where(section => string.Equals(section.Section, ClaimRules.CycleSection, StringComparison.Ordinal)).Select(section => (DateOnly?)section.AsOf).Max();

    // The ninety days after the night the page draws: the company's next results, its next ex-dividend date, declared or
    // estimated from the newest ex-date the store holds, a kept dividend's or the provider's, at the payments a year its
    // bars' steps show, and the Fed's and the CPI's dates.
    // see: The calendar draws a name's next ninety days of results, ex-dividend dates and the Fed's and the CPI's dates beside the dated items the research read
    public static CalendarView Calendar(
        DateOnly night,
        IReadOnlyList<CalendarRow> events,
        decimal? forwardRate,
        IReadOnlyList<EquityBrief.Core.Report.KeptDividend> dividends,
        IReadOnlyList<RawCloseRow> rawCloses,
        IReadOnlyList<FilingRow> filings,
        (DateOnly From, DateOnly Estimated)? nextEstimated = null,
        (DateOnly? Through, bool IfBought, bool Open) hold = default)
    {
        DateOnly? provided = null;

        if (filings.Count > 0)
        {
            using var newest = JsonDocument.Parse(filings[0].Payload);

            if (newest.RootElement.TryGetProperty("dividend", out var dividend) && Text(dividend, "exDividendDate") is { } day
                && DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exDate))
            {
                provided = exDate;
            }
        }

        DateOnly[] exDates = [.. dividends.Select(dividend => dividend.ExDate).Append(provided ?? DateOnly.MinValue).Where(date => date != DateOnly.MinValue && date <= night)];

        var kept = forwardRate is > 0m && exDates.Length > 0
            ? new EquityBrief.Core.Cards.DividendKept(forwardRate, exDates.Max(), [])
            {
                PaymentsAYear = EquityBrief.Core.Cards.CardHitsReading.PaymentsAYear([.. rawCloses.Select(row => (row.Session, row.Close, row.RawClose))]),
            }
            : null;

        var (items, past) = EquityBrief.Core.Cards.PageCalendar.Of(night, [.. events.Select(row => (row.EventDate, row.Kind, row.Timing))], kept, estimatedReport: nextEstimated);

        return new CalendarView(night, night.AddDays(EquityBrief.Core.Cards.PageCalendar.Days), items, past) { HoldThrough = hold.Through, HoldIfBought = hold.IfBought, HoldOpen = hold.Open, Estimate = nextEstimated };
    }

    // What a page places a stock's next report against: the last day of the trade it draws, counted from its buy; for an order that
    // still waits for its price, the day a hold bought on the next trading day would end; for a trade nothing sets a last day for,
    // that; and nothing for a card with no order to buy it.
    // see: The calendar and the plan's block around the next report list it declared or estimated and place it against the hold
    public static (DateOnly? Through, bool IfBought, bool Open) HoldOf(DecisionCardView? card, HeldTradeView? held) =>
        card is null
            ? held is not { } trade ? default
                : (trade.LastDay ?? trade.Card.LastExit) is { } last ? (last, false, false) : (null, false, true)
        : card.Unplaced || card.Zone is { NoBuy: true } ? default
        : card.LastExit is { } ends ? (ends, false, false)
        : card.Zone is not null ? (card.Ahead?.Through, true, false)
        : (null, false, card.Trade is not null);

    // The headline a pass wrote last and the checker accepted, its claim marks taken off, or none where none stands.
    // see: The headline carries no figure and is written last from the accepted claims, and code writes it where none is accepted
    public static HeadlineView? WrittenHeadline(IReadOnlyList<WrittenSectionRow> accepted) =>
        accepted.FirstOrDefault(section => string.Equals(section.Section, ClaimRules.HeadlineSection, StringComparison.Ordinal)) is { Prose.Length: > 0 } written
            ? new HeadlineView(ClaimRules.Unmarked(written.Prose), Written: true, written.AsOf)
            : null;

    // The sentence under the masthead where no written one is accepted: whether a rule picked the name tonight and which,
    // or how close it came, its business as its reported quarters read it and its trend, with no figure in it. On a night before a
    // strategy's running settings began it names no list, since an older setting's may hold it.
    // see: The headline carries no figure and is written last from the accepted claims, and code writes it where none is accepted
    public static HeadlineView Headline(string company, DecisionCardView? card, FilterWhy? passed, EquityBrief.Core.Filter.MissedGate? missed, string? state, string? trend, WaitingOrderView? waiting = null, HeldTradeView? held = null, bool newer = false)
    {
        // From the operator's order of 2026-11-14 a stock an order waits to buy, or a trade holds, opens on that, in their words;
        // a held stock its setup's rules met again tonight saying it is not bought again.
        // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
        var named = CompanyWords.Short(company);

        if (card is null && waiting is { Price: { } price } order)
        {
            var setup = EquityBrief.Core.Paper.StrategyNames.Of(order.Family);
            var gap = order.LastClose is { } last ? " " + PlanOrderWords.ToFall(price, last) : string.Empty;

            return new HeadlineView(FormattableString.Invariant($"{named} has an order waiting: {setup} buys it {(order.Ranged ? "at up to" : "if it falls to")} ${price:#,##0.00} by {order.LastDay:d MMM}.{gap}"), Written: false) { Company = named };
        }

        if (held is { } trade)
        {
            var setup = EquityBrief.Core.Paper.StrategyNames.Of(trade.Card.Family);
            // A buy made states the price it paid, its plan's price, its range's or the open where it opened under them, and one
            // not yet made says it buys at the next open at whatever price it opens, a monthly strategy's only inside its range.
            // see: No line states or implies the price a stock will open at, and a buy at the open buys at whatever price it opens
            // see: A page states the settings its strategy runs with, and a check reads each beside its rule
            // see: A live rule's trade under a plan is drawn on every page as its plan made it, and its waiting orders are cards of their own nearest their buy price first
            var line = trade.Pick is { FilledOn: { } filled, Buy: { } paid }
                ? FormattableString.Invariant($"{named} is held: bought by {setup} on {filled:d MMM} at ${paid:#,##0.00}.")
                : FormattableString.Invariant($"{named} is held: picked by {setup} on {trade.Pick.Night:d MMM}, it buys ")
                    + EquityBrief.Core.Loop.BookRanges.HowItBuys(trade.Card.Family, trade.Pick.Night)
                    + (EquityBrief.Core.Loop.BookRanges.RangedFamily(trade.Card.Family, trade.Pick.Night) ? "." : ", at whatever price it opens.");

            return new HeadlineView(line, Written: false) { Company = named };
        }

        // A stock its rules met again tonight opens on the trade its account holds or the order still waiting, neither of which tonight
        // placed.
        // see: A stock a setup's rules met again while a trade holds it is drawn as a full card of its own, bought again by nothing and counted in nothing
        if (card is { HeldAgain.Ordered: false } again)
        {
            var behind = EquityBrief.Core.Paper.StrategyNames.Of(again.PlanFamily);
            var line = again.Trade is { BoughtOn: { } since, Paid: { } cost }
                ? FormattableString.Invariant($"{named} is held: bought by {behind} on {since:d MMM} at ${cost:#,##0.00}. ")
                : again is { Waits: { } standing, Zone: { NoBuy: false } zone }
                ? FormattableString.Invariant($"{named} has an order waiting: {behind} buys it {(zone.Ranged ? "at up to" : "if it falls to")} ${zone.Price:#,##0.00}{(standing.LastDay is { } ends ? FormattableString.Invariant($" by {ends:d MMM}") : string.Empty)}. ")
                : null;

            if (line is not null)
            {
                return new HeadlineView(line + $"It met the {EquityBrief.Core.Paper.StrategyNames.Of(again.Family)} rules again tonight, {(again.Trade is null ? "and no second order was placed." : "and is not bought again while that trade is open.")}", Written: false) { Company = named };
            }
        }

        var business = state switch
        {
            EquityBrief.Core.Quarters.FundamentalState.Improving => "an improving business",
            EquityBrief.Core.Quarters.FundamentalState.Steady => "a steady business",
            EquityBrief.Core.Quarters.FundamentalState.Deteriorating => "a deteriorating business",
            _ => "a business its quarters do not yet read",
        };
        var chart = trend switch
        {
            TrendState.Uptrend => "in an uptrend",
            TrendState.Downtrend => "in a downtrend",
            TrendState.Range => "in a range",
            _ => "in a trend not yet classified",
        };

        var said = card is { Unplaced: true } heldBack
            ? $"{named} met the {EquityBrief.Core.Paper.StrategyNames.Of(heldBack.Family)} rules again tonight and no order was placed for it: {business}, {chart}."
            : card is { } picked
            ? $"{named} is a pick of {FamilyPhrase(picked.Family)} on the {Universes.ByCode(picked.Index)?.Name ?? picked.Index} tonight: {business}, {chart}."
            : passed is not null
                ? $"{named} passed the swing filter tonight: {business}, {chart}."
                : missed is not null
                    ? $"{named} is one step from qualifying tonight: {business}, {chart}."
                    : $"{named}{(newer ? string.Empty : " is on no list tonight")}: {business}, {chart}.";

        return new HeadlineView(said, Written: false) { Company = named };
    }

    static string FamilyPhrase(string family) => family switch
    {
        "pullback" => "the pullback",
        "breakout" => "the breakout",
        "drift" => "the earnings drift",
        "heavyweight" => "the sector heavyweights",
        _ => "the " + family.Replace('-', ' '),
    };

    // A name's member readings as the page draws them, each as the member reader stored it, its index named as every
    // page names it, with its company's rating counts as the newest fetch filed them, and from 23.10's second part the
    // quarters its cover reads where they are older than its profit check's.
    public static MemberReadingsView Member(MemberReadingRow row, RatingsRow? ratings = null) =>
        new(EquityBrief.Web.App.Universes.ByCode(row.IndexCode)?.Name ?? row.IndexCode, row.SessionDate, row.Close, row.DollarVolume,
            row.CompanyValue, row.Cost, row.CostDouble, row.Profit, row.Coverage, row.State, row.YearHigh, row.Nearness,
            row.SinceHigh, row.VolumeRatio, row.Industry, row.IndustryMonth, row.IndustryQuarter, row.PeerSurprise,
            ratings is null ? null : new RatingsView(ratings.Fetched, ratings.StrongBuy, ratings.Buy, ratings.Hold, ratings.Sell, ratings.StrongSell, ratings.Total, ratings.BeforeCounts),
            CoverTo: row.Cover?.To,
            CoverFilingNotIn: row.Cover?.FilingNotIn ?? false);

    // "What the numbers say" for a night's readings: the heading carrying the state, the quarter read from,
    // one sentence per reading, and the quarters any reading read with the dates each was filed and
    // reported on, newest first.
    // see: Four readings of a member's reported quarters are worked out every night by rules the measured split settled, and its state is read from sales and operating margin alone
    public static NumbersSayView WhatTheNumbersSay(FundamentalReadingRow reading, IReadOnlyList<QuarterDatesRow> quarters, EquityBrief.Core.Report.StatedQuarters? stated = null, IReadOnlyList<QuarterDatesRow>? newestQuarters = null, IReadOnlyDictionary<DateOnly, DateOnly>? secFiled = null)
    {
        stated ??= new EquityBrief.Core.Report.StatedQuarters([]);

        var readings = Readings.FromJson(reading.Readings);

        var read = readings.Trajectory.Quarters.Select(quarter => quarter.Quarter)
            .Concat(readings.Record.Quarters)
            .Concat(readings.Quality.Quarters)
            .Concat(readings.Valuation.Quarters)
            .ToHashSet();

        // The awaited quarter's line moves on once the quarter is reported: its filing not stored yet, or the quarter fetched
        // whole after these readings ran, which the next night's read.
        // see: A quarter reported before its filing is stored is labelled as the release's, its reported day and next report read from its stored row and then the calendar and its release quoted where it says what it reported
        // see: A page names a company's newest report from the night its quarter is stored, which the night's readings ran before
        var reported = readings.Awaited is { } awaited && readings.ReadFrom is { } readFrom
            && (newestQuarters ?? quarters).FirstOrDefault(quarter => quarter.PeriodEnd == awaited) is { ReportDate: { } reportedOn } quarterReported
                ? quarterReported.FilingDate is null
                    ? EquityBrief.Core.Quarters.NumbersSay.Reported(stated.Of(awaited), reportedOn, stated.Of(readFrom))
                    : EquityBrief.Core.Quarters.NumbersSay.ReportedAfter(stated.Of(awaited), reportedOn, stated.Of(readFrom))
                : null;

        return new NumbersSayView(
            readings.State,
            EquityBrief.Core.Quarters.NumbersSay.Heading(readings.State),
            stated.Of(readings.ReadFrom),
            [.. EquityBrief.Core.Quarters.NumbersSay.Sentences(DrawnDates(readings, stated)).Select(sentence => reported is not null && EquityBrief.Core.Quarters.NumbersSay.IsAwaited(sentence) ? reported : sentence)],
            [
                .. quarters
                    .Where(quarter => read.Contains(quarter.PeriodEnd))
                    .OrderByDescending(quarter => quarter.PeriodEnd)
                    .Select(quarter => new QuarterFiled(stated.Of(quarter.PeriodEnd), EquityBrief.Core.Report.SecFiled.Of(quarter.PeriodEnd, secFiled), quarter.ReportDate)),
            ]);
    }

    // Why the swing filter listed the name on an evening it listed it: each gate with why it passed, and
    // the reasons that fired on it as context. An evening the reasons listed, or one the filter did not pass
    // the name on, has none.
    // see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it
    public static FilterWhy? Passed(ListingRow? listing, GateResultRow? gates)
    {
        if (listing is null || listing.ListedBy != ListRules.Filter || gates is not { Passed: true } || gates.SessionDate != listing.SessionDate)
        {
            return null;
        }

        return new FilterWhy(
            listing.SessionDate,
            TonightScreen.FilterRowOf(gates).Gates,
            [.. FiredReasons(listing).Select(reason => reason.Name)]);
    }

    // A name's swing filter result as the page draws it, each gate's reason and the notes read off the
    // row's own stored answers, and the plan the night's live rule read: the trade gate's stored input,
    // or on a row storing none the plan its night's version reads, which is what the paper accounts trade it on.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    public static GatesView Gates(GateResultRow row, string? versionPlan = null)
    {
        using var document = JsonDocument.Parse(row.Gates);
        var root = document.RootElement;

        var input = root.GetProperty("gates").EnumerateArray()
            .Where(gate => gate.GetProperty("gate").GetString() == EquityBrief.Core.Filter.SwingGates.Trade)
            .Select(gate => gate.GetProperty("values").TryGetProperty(EquityBrief.Core.Filter.SwingGates.TradeInputValue, out var held) ? held.GetString() : null)
            .FirstOrDefault();

        return new GatesView(
            row.SessionDate,
            row.Version,
            [
                .. root.GetProperty("gates").EnumerateArray().Select(gate => new GateLine(
                    gate.GetProperty("gate").GetString()!,
                    gate.GetProperty("passed").GetBoolean(),
                    gate.GetProperty("reason").GetString()!)),
            ],
            row.Family,
            row.TriggerEvent,
            row.LadderRewardToRisk,
            row.LadderStopMoves,
            row.SwingEntry,
            row.SwingStop,
            row.SwingTarget,
            row.SwingRewardToRisk,
            row.SwingStopMoves,
            row.Exclusions,
            [.. root.GetProperty("notes").EnumerateArray().Select(note => note.GetString()!)],
            row.Passed,
            row.Rank,
            ClearStop: row.ClearStop,
            ClearTarget: row.ClearTarget,
            ClearRewardToRisk: row.ClearRewardToRisk,
            ClearStopMoves: row.ClearStopMoves,
            Input: input,
            LivePlan: input ?? versionPlan ?? EquityBrief.Core.Filter.FilterSettings.Word(EquityBrief.Core.Filter.FilterSettings.Proposed.Trade));
    }

    // A name's swing readings as the page draws them, each as the swing reader stored it.
    public static SwingReadingsView Swing(SwingReadingRow row) =>
        new(row.SessionDate, row.Bars, row.ReturnShort, row.ReturnLong, row.PlaceShort, row.PlaceLong, row.RecentHigh,
            row.HighSession, row.PullbackSessions, row.Depth, row.DryUp, row.Tightness, row.Note);

    // The night a name's moves' groups were read on, where the index did not hold the name on it,
    // or none. The annotator reads every move's group off the membership on the night it runs and
    // the move table holds the newest night's rows alone, so whether the name was a member is asked
    // of that night's index and never of the night a page is drawn for.
    // see: A large move is shown beside its group's median move over the same sessions
    public static DateOnly? NotAMemberOn(string ticker, DateOnly? readOn, IReadOnlyList<UniverseRow> membersThen) =>
        readOn is { } night && !membersThen.Any(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)) ? night : null;

    // A name's earnings reaction record as the page draws it, each print as the annotator stored it.
    // see: Each print's reaction is read from the nightly calendar and the stored bars, and the earnings drift is the one rule that reads it
    public static IReadOnlyList<ReactionCell> Reactions(IReadOnlyList<ReactionRow> rows) =>
        [.. rows.Select(row => new ReactionCell(row.ReportDate, row.Timing, row.Session, row.Estimate, row.Actual, row.SurprisePct, row.MovePct))];

    // The members of a name's group its peers table draws, in the order the annotator stored them, and
    // none where it stored no row for the name or chose none on it.
    // see: Peers are shown by price alone, ten at most with the name's industry first and then the members whose daily moves followed it most closely
    public static IReadOnlyList<StoredPick> PickedPeers(string ticker, IReadOnlyList<PeerReadingRow>? readings)
    {
        var own = readings?.FirstOrDefault(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal));

        if (own?.Peers is not { } stored)
        {
            return [];
        }

        using var picks = System.Text.Json.JsonDocument.Parse(stored);

        return
        [
            .. picks.RootElement.EnumerateArray().Select(pick => new StoredPick(
                pick.GetProperty("ticker").GetString()!,
                pick.GetProperty("sameIndustry").GetBoolean(),
                pick.GetProperty("likeness").ValueKind == System.Text.Json.JsonValueKind.Number ? pick.GetProperty("likeness").GetDouble() : null,
                pick.GetProperty("sessions").GetInt32())),
        ];
    }

    // A name's peers table: the group the annotator took its readings against, read off the
    // name's own reading row rather than worked out again here, the name itself, and the members
    // of it the annotator chose, in the order it stored them. Each is the universe's row on the
    // page's night, with its close and trend state as the universe holds them, its readings as the
    // annotator stored them, the cell the universe table draws its distance row mark from, and its
    // stored closes, which the picture beside its ticker draws. The readings are one row per name
    // and the newest night's alone, so a page for an earlier night says so rather than drawing
    // tonight's beside that night's figures.
    // see: Peers are shown by price alone, ten at most with the name's industry first and then the members whose daily moves followed it most closely
    public static PeersView? Peers(string ticker, IReadOnlyList<UniverseRow>? universe, IReadOnlyList<PeerReadingRow>? readings, DateOnly? night, IReadOnlyList<CloseRow>? closes = null, int? groupMembers = null)
    {
        if (universe is null || readings is null)
        {
            return null;
        }

        if (night is not null)
        {
            return new PeersView(null, null, [], Kept: false);
        }

        // A name the index does not hold on the night, which is a name that left it and keeps its
        // stored history, has no group, and the region says so rather than reading the membership
        // row it no longer has as a group of one.
        if (!universe.Any(row => string.Equals(row.Ticker, ticker, StringComparison.Ordinal)))
        {
            return new PeersView(null, null, [], Member: false);
        }

        var byTicker = readings.ToDictionary(row => row.Ticker, StringComparer.Ordinal);

        if (!byTicker.TryGetValue(ticker, out var own))
        {
            return new PeersView(null, null, []);
        }

        var cells = UniverseScreen.Rows(universe).ToDictionary(cell => cell.Ticker, StringComparer.Ordinal);
        var members = universe.GroupBy(row => row.Ticker, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var years = UniverseScreen.Years(closes ?? []);

        // How many other members the group holds, as the annotator counted them when it read the name's group, of which the
        // table draws the ones it chose. A name whose moves hold no count, one holding too few bars for a move, is counted
        // again over the universe's rows, whose sectors and industries are the GICS ones its group was read by.
        // see: Every member is named and grouped by the GICS industry and sector its company fetch files
        string? GroupOf(UniverseRow row) =>
            string.Equals(own.GroupKind, EquityBrief.Core.Moves.Group.Industry, StringComparison.Ordinal) ? row.Industry : row.Sector;

        var others = own.GroupName is null
            ? 0
            : groupMembers ?? members.Values.Count(row => !string.Equals(row.Ticker, ticker, StringComparison.Ordinal) && string.Equals(GroupOf(row), own.GroupName, StringComparison.Ordinal));

        PeerCell Row(string drawn, bool isOwn, PeerLikeness? likeness)
        {
            var row = members.GetValueOrDefault(drawn);

            return new PeerCell(
                drawn,
                isOwn,
                row?.Close,
                row?.TrendState,
                byTicker.TryGetValue(drawn, out var reading)
                    ? new PeerFigures(reading.SessionDate, reading.YearHigh, reading.BelowHighPct, reading.ReturnPct, reading.Bars)
                    : null,
                cells.TryGetValue(drawn, out var cell) ? cell : null,
                likeness,
                row?.Name,
                isOwn ? null : years.GetValueOrDefault(drawn));
        }

        // A row written before the annotator chose the members draws the name alone and says so.
        if (own.Peers is null)
        {
            return new PeersView(own.GroupKind, own.GroupName, [Row(ticker, true, null)], Others: others, Chosen: false);
        }

        PeerCell[] rows =
        [
            Row(ticker, true, null),
            .. PickedPeers(ticker, readings).Select(pick => Row(pick.Ticker, false, new PeerLikeness(pick.SameIndustry, pick.Likeness, pick.Sessions))),
        ];

        return new PeersView(own.GroupKind, own.GroupName, rows, Others: others);
    }

    // The change on the day the masthead states, off the two newest stored closes, by the
    // rule tonight's list takes a row's change by.
    internal static double? DayChange(string ticker, IReadOnlyList<BarRow> bars) =>
        bars.Count < 2
            ? null
            : TonightScreen.DayChange(
                bars[^1].SessionDate,
                [new CloseRow(ticker, bars[^1].SessionDate, bars[^1].Close), new CloseRow(ticker, bars[^2].SessionDate, bars[^2].Close)]);

    // A suspect row as the page states it, and nothing for a name whose series is trusted.
    // The instant and the reason are the row's, and a row carrying no reason says so.
    public static SuspectPrices? Suspect(SuspectSeriesRow? row) =>
        row is null ? null : new SuspectPrices(row.CheckedAt, row.Reason ?? NoReason, row.Copied);

    public const string NoReason = "no reason was recorded";

    // The reasons the local lane records a section is not written for, which are what the
    // option to have the paid model write it is offered on. The worker's own constants
    // cannot be referenced from here, so the words are stated and `read-surface` asserts
    // each agrees with the worker's.
    public const string LocalUnavailable = "the local model is unavailable";
    public const string CannotHold = "the machine cannot hold it";

    // The line the spend cap refuses a call with, which is how a not-written reason from
    // a paused pass is told from any other.
    public const string PausedLine = "research is paused:";

    // The newest pass for a name as the page reads it off the run log's detail: the stage
    // that wrote it, the session it ran on, what it came to, its reason, and how many of the
    // name's own sections it wrote, its industry's cycle being its theme pass's and none of them.
    public sealed record PassRecord(string Stage, DateOnly? AsOf, string Outcome, string? Reason, IReadOnlyList<(string Section, string Reason)> NotWritten, int Written = 0);

    public static PassRecord? Pass(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        using var document = JsonDocument.Parse(detail);
        var root = document.RootElement;

        // A research pass's detail carries its outcome and the session it ran on; a prose
        // pass's carries neither, and is read as the local lane writing on its own.
        var research = root.TryGetProperty("outcome", out var outcome) && outcome.ValueKind == JsonValueKind.String;

        return new PassRecord(
            research ? ReadApi.ResearchStage : ReadApi.ProseStage,
            root.TryGetProperty("asOf", out var asOf) && asOf.ValueKind == JsonValueKind.String
                ? DateOnly.ParseExact(asOf.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                : null,
            research ? outcome.GetString()! : string.Empty,
            root.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.String ? reason.GetString() : null,
            root.TryGetProperty("notWritten", out var lines) && lines.ValueKind == JsonValueKind.Array
                ? [.. lines.EnumerateArray().Select(line => (line.GetProperty("section").GetString()!, line.GetProperty("reason").GetString()!))]
                : [],
            root.TryGetProperty("written", out var wrote) && wrote.ValueKind == JsonValueKind.Array ? wrote.GetArrayLength() : 0);
    }

    // The stages a pass writes, in the words a reader reads them in. The worker's own
    // constants cannot be referenced from here, so they are stated and `read-surface`
    // asserts the two agree, as the prose and research stages already are.
    public static readonly IReadOnlyDictionary<string, string> PassSteps =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["fundamentals"] = "reading the company's filings",
            ["facts"] = "assembling the night's facts file",
            ["changes"] = "reading what changed",
            ["staleness"] = "deciding which sections need writing",
            ["theme research"] = "writing the industry's cycle",
            [ReadApi.ProseStage] = "writing the sections the local model drafts",
            [ReadApi.PaidCallStage] = "asking the research model",
            ["claims"] = "checking every figure against the facts file",
        };

    // Where a pass the page started stands, read off its own rows.
    //
    // A pass writes a row per component as it works and its own row last, so a run with no
    // rows yet is one that has started and a run carrying its own row is one that has ended.
    // The step is the newest row that has not ended, or the newest row there is, in the
    // words above rather than in the stage's own name, and a stage this does not name is
    // stated as itself rather than dropped.
    // see: A pass the page starts is watched until it ends and the page redraws as each section lands
    public static PassProgress Progress(IReadOnlyList<PassStageRow> rows, IReadOnlyList<SectionStateRow> sections)
    {
        var written = sections.Count(section => string.Equals(section.Status, Staleness.Accepted, StringComparison.Ordinal));

        if (rows.Count == 0)
        {
            return new PassProgress("starting", "the pass has started and has written nothing yet", written);
        }

        if (rows.Any(row => string.Equals(row.Stage, ReadApi.ResearchStage, StringComparison.Ordinal)))
        {
            return new PassProgress("ended", "the pass has ended", written);
        }

        var on = rows.LastOrDefault(row => !row.Ended) ?? rows[^1];
        var named = PassSteps.FirstOrDefault(step => on.Stage.StartsWith(step.Key, StringComparison.Ordinal));

        // A paid call names the section it asked for after its own stage, which the page
        // states rather than dropping: `research call: The two cases` reads as asking the
        // research model for the two cases.
        var asked = named.Key is not null && on.Stage.Length > named.Key.Length
            ? named.Value + " for " + on.Stage[(named.Key.Length + 2)..]
            : named.Value;

        return new PassProgress("running", asked ?? on.Stage, written);
    }

    // What the newest research pass came to, in one line, where it says something the
    // research state does not. A pass that wrote what it could says when it ran; one the
    // research model did not answer says the pass did not start and the stored research is
    // shown as written; one the cap stopped short of a reached cap says so with the cap's
    // own line, which is the refusal the page's verdict cannot see because it judges with
    // no call in hand. A pause the page's own verdict states is not stated twice.
    // owes: A pass the spend cap refuses short of a reached cap stated on the name page
    public static ResearchPassLine? PassLine(PassRecord? pass, SpendVerdict? spend, DateOnly? today)
    {
        if (pass is not { Stage: ReadApi.ResearchStage, AsOf: { } ran })
        {
            return null;
        }

        var day = Day(ran);

        string? line = pass.Outcome switch
        {
            ReadApi.PassWritten => ran == today
                ? $"a research pass ran for this name on {day}, and opening it again today writes nothing"
                : $"the newest research pass for this name ran on {day}",
            ReadApi.PassUnavailable => $"the research model did not answer when a pass was asked for on {day}, so the pass did not start and the stored research is shown as written, with the sections not written offered to be written later. What the model's address said: {pass.Reason}",
            ReadApi.PassPaused when spend is { Paused: true } => null,
            ReadApi.PassPaused => $"the pass on {day} was stopped by the spend cap before a cap was reached, which the cap does where a call could take spend past it: {pass.NotWritten.Select(line => line.Reason).FirstOrDefault(reason => reason.StartsWith(PausedLine, StringComparison.Ordinal)) ?? pass.Reason}",
            // What the pass did rather than that it did not run, which it said until 8.0
            // while a pass that refreshed the industry's cycle had made a paid call inside it.
            // see: A pass for a name with no facts file refreshes its industry's theme and says so
            ReadApi.PassNoFactsFile => $"the pass asked for on {day}: {pass.Reason}",
            _ => null,
        };

        return line is null ? null : new ResearchPassLine(pass.Outcome, ran, line);
    }

    // The controls a page offers, each asking for what a press would do: write the
    // research where none stands, rewrite what went stale, rewrite every section where
    // research stands, and have the paid model write the local lane's sections where the
    // local model could not. None while the cap has
    // paused research, since a press would be refused, and none that write or rewrite on
    // the day a pass ran, since a second plain pass that day writes nothing. None at all
    // where the page holds no cost to state beside them.
    // see: A name opened again on the day its research pass ran starts no second pass unless the page asks for one
    public static IReadOnlyList<ResearchControl> Controls(
        StalenessVerdict? staleness,
        PassRecord? pass,
        IReadOnlyList<LeftOutSection> notWritten,
        SpendVerdict? spend,
        IReadOnlyList<(string RunId, decimal Spend)>? priced,
        DateOnly? today)
    {
        if (spend is null || priced is null || spend.Paused)
        {
            return [];
        }

        var ranToday = pass is { Stage: ReadApi.ResearchStage, Outcome: ReadApi.PassWritten } && pass.AsOf == today;
        var controls = new List<ResearchControl>();

        if (!ranToday && staleness?.State == Core.Research.ResearchState.Missing)
        {
            controls.Add(new ResearchControl("write", "Write the researched sections", Refresh: false, PaidForLocal: false));
        }

        if (!ranToday && staleness?.State == Core.Research.ResearchState.Stale)
        {
            controls.Add(new ResearchControl(RewriteKind, "Rewrite the stale sections", Refresh: false, PaidForLocal: false));
        }

        // The operator's own ask, which the rule that nothing expires on a timer names beside the
        // three triggers: once a name's research stands and no pass has written its own sections
        // today, every section can be written again, whether or not a trigger has fired. A pass
        // that ran today and wrote none of them, as a night's pass refreshing only its industry
        // does, leaves the day's one regenerate unspent.
        // see: Nothing expires on a timer
        // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
        if (!WroteToday(pass, today) && staleness?.State is Core.Research.ResearchState.Stands or Core.Research.ResearchState.Stale)
        {
            controls.Add(new ResearchControl(RefreshKind, "Regenerate Report", Refresh: true, PaidForLocal: false));
        }

        if (notWritten.Any(line => line.Reason.StartsWith(LocalUnavailable, StringComparison.Ordinal) || line.Reason.StartsWith(CannotHold, StringComparison.Ordinal)))
        {
            controls.Add(new ResearchControl("paid-for-local", "Have the paid model write them", Refresh: false, PaidForLocal: true));
        }

        return controls;
    }

    // The two controls that write a written report again: its stale sections, and every section.
    public const string RewriteKind = "rewrite";
    public const string RefreshKind = "refresh";

    // A written report's standing as the chart page's report line and the name page under its masthead draw it: the
    // verdict's own state, what made a stale one so, the day its own newest section was written, and of the controls the
    // research region offers the two that write a written report again, beside what research has cost; the day its
    // industry section was written where that is later, its theme's pass writing it on a day of its own; what a pass that
    // ran today came to where it wrote none of the report's own sections; and why Regenerate is not offered where it
    // would be on another day. None where no report is written, and none for a page about an earlier night, which judges
    // nothing.
    // see: Every link that opens a stock opens its chart page first, and the chart page links to its report with the controls that write it again
    // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
    public static ReportStandingView? Standing(
        StalenessVerdict? staleness,
        PassRecord? pass,
        SpendVerdict? spend,
        IReadOnlyList<(string RunId, decimal Spend)>? priced,
        DateOnly? today,
        DateOnly? written,
        DateOnly? industry = null,
        (IReadOnlyList<PassCost> Passes, DateOnly From, DateOnly Through)? passCosts = null) =>
        staleness is { State: Core.Research.ResearchState.Stands or Core.Research.ResearchState.Stale } judged
            ? new ReportStandingView(
                ResearchState(judged).State,
                written,
                [.. judged.Fired.Select(fired => fired.Line)],
                [.. Controls(judged, pass, [], spend, priced, today).Where(control => control.Kind is RewriteKind or RefreshKind)],
                spend is null || priced is null ? null : passCosts is { } read ? Cost(read.Passes, spend, read.From, read.Through) : Cost(priced, spend))
            {
                Industry = industry is { } cycle && (written is not { } own || cycle > own) ? cycle : null,
                Today = pass is { Stage: ReadApi.ResearchStage, Outcome: ReadApi.PassWritten, Written: 0, AsOf: { } ran } && ran == today
                    ? CheckedToday(ran)
                    : null,
                Withheld = spend is null || priced is null ? null
                    : spend.Paused ? RegeneratePaused
                    : WroteToday(pass, today) ? RegenerateTomorrow
                    : null,
            }
            : null;

    // Whether the newest pass for the name ran to the end today and wrote some of its own sections, which spends the
    // day's one regenerate.
    static bool WroteToday(PassRecord? pass, DateOnly? today) =>
        pass is { Stage: ReadApi.ResearchStage, Outcome: ReadApi.PassWritten, Written: > 0 } && pass.AsOf == today;

    // What a pass that ran today and wrote none of the report's own sections came to, and why Regenerate is not offered.
    public static string CheckedToday(DateOnly day) => $"A pass checked it today, {Day(day)}, and wrote none of its own sections.";

    public const string RegenerateTomorrow = "Regenerate is offered again tomorrow: a pass wrote this report's own sections today, and a report is regenerated once a day.";

    public const string RegeneratePaused = "Regenerate waits while the spend cap has paused research.";

    // What research has cost, from the priced calls the run log carries: the passes they
    // were made in, what they came to, and the most one pass came to, beside the line the
    // spend cap states for where research stands now.
    public static ResearchCost Cost(IReadOnlyList<(string RunId, decimal Spend)> priced, SpendVerdict spend)
    {
        var passes = priced
            .GroupBy(call => call.RunId, StringComparer.Ordinal)
            .Select(pass => pass.Sum(call => call.Spend))
            .ToArray();

        return new ResearchCost(passes.Length, passes.Sum(), passes.DefaultIfEmpty(0m).Max(), spend.Line);
    }

    // What research has cost read over the research passes alone, each as the run page's table counts it: how many there
    // are and what they came to, the pass that cost the most with its stock, day and profile, and the passes of the seven
    // nights the run page's table reads, with the least and the most one cost.
    // see: The report page states its research passes' cost over the seven nights the run page counts and the most any pass cost, each with its scope
    public static ResearchCost Cost(IReadOnlyList<PassCost> passes, SpendVerdict spend, DateOnly from, DateOnly through)
    {
        var most = passes.OrderByDescending(pass => pass.Cost).ThenBy(pass => pass.Day).FirstOrDefault();
        var week = passes.Where(pass => pass.Day >= from && pass.Day <= through).ToArray();
        var full = week.Where(pass => pass.Full).ToArray();
        var part = week.Where(pass => !pass.Full).ToArray();

        return new ResearchCost(
            passes.Count,
            passes.Sum(pass => pass.Cost),
            most?.Cost ?? 0m,
            spend.Line,
            most,
            new RecentCosts(
                from,
                through,
                week.Length,
                week.Length > 0 ? week.Min(pass => pass.Cost) : 0m,
                week.Length > 0 ? week.Max(pass => pass.Cost) : 0m,
                [.. week.SelectMany(pass => pass.Profiles).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)])
            {
                FullPasses = full.Length,
                FullLeast = full.Length > 0 ? full.Min(pass => pass.Cost) : 0m,
                FullMost = full.Length > 0 ? full.Max(pass => pass.Cost) : 0m,
                PartPasses = part.Length,
                PartLeast = part.Length > 0 ? part.Min(pass => pass.Cost) : 0m,
                PartMost = part.Length > 0 ? part.Max(pass => pass.Cost) : 0m,
            });
    }

    // The written sections a page draws in their own places. The cause of each large move
    // is drawn in the moves table, in the row of each move it names, so it is not drawn
    // again as a section.
    public static IReadOnlyList<WrittenCell> Written(IReadOnlyList<WrittenSectionRow> accepted) =>
    [
        .. accepted
            .Where(section => !string.Equals(section.Section, ClaimRules.CauseSection, StringComparison.Ordinal))
            .Select(section => new WrittenCell(section.Section, section.Prose, section.AsOf, section.Model, SourceIds(section.SourceIds), ClaimRules.IsWrittenLast(section.Section) ? AcceptedClaims.Read(section.Parts) : null)),
    ];

    // Every id the written sections cite, once each, which is what the dates-and-sources
    // region reads the documents by.
    public static IReadOnlyList<string> Cited(IReadOnlyList<WrittenSectionRow> accepted) =>
        [.. accepted.SelectMany(section => SourceIds(section.SourceIds)).Distinct(StringComparer.Ordinal)];

    static IReadOnlyList<string> SourceIds(string stored)
    {
        using var ids = JsonDocument.Parse(stored);

        return [.. ids.RootElement.EnumerateArray().Select(id => id.GetString()!)];
    }

    // The pause as the page draws it, where the spend cap has stopped research, and
    // nothing where it has not. Judged by the screen's caller with the rule the cap
    // refuses a call by, and handed here as a verdict so this states and computes nothing.
    public static ResearchPausedLine? Paused(SpendVerdict verdict) =>
        verdict.Paused ? new ResearchPausedLine(verdict.Cap!, verdict.ResumesAt!.Value, verdict.Line) : null;

    // Where research stands against the caps at an instant, from the rows a month
    // holds: the rule itself, with no call in hand, so a page states a pause from the
    // moment a cap is reached.
    public static SpendVerdict Spend(IReadOnlyList<SpentRow> rows, SpendCaps caps, DateTimeOffset now) =>
        SpendRule.Judge(new SpendLedger(rows), caps, now);

    // The moves table's rows with the cause of each, where a cause section has been
    // accepted for the name.
    //
    // A sentence belongs to the move whose session it names, read by the claim
    // checker's own reader, so the page and the checker agree about which move a
    // sentence is about: the checker accepted the section on exactly that reading,
    // holding every document the sentence cites inside that move. A move no sentence
    // names carries no cause, and the table says so in its row. Nothing is worked
    // out beyond that: the text is the stored prose, cut at its own sentences.
    // see: A cause of a move rests only on a document published inside that move
    // The group a move was read against, as the table draws it, or none on a row written
    // before the annotator wrote one.
    // see: A large move is shown beside its group's median move over the same sessions
    static MoveGroup? GroupOf(MoveRow move) =>
        move.GroupKind is { } kind
            ? new MoveGroup(kind, move.GroupName, move.GroupMembers ?? 0, move.GroupCounted ?? 0, move.GroupMedian)
            : null;

    public static (IReadOnlyList<MoveCell> Cells, CauseSource? Source) Causes(
        IReadOnlyList<MoveRow> moves,
        IReadOnlyList<WrittenSectionRow> written)
    {
        var cause = written.FirstOrDefault(section => string.Equals(section.Section, ClaimRules.CauseSection, StringComparison.Ordinal));

        if (cause is null)
        {
            return ([.. moves.Select(move => new MoveCell(move.SessionDate, move.Sessions, move.ChangePct, move.Rank, Group: GroupOf(move)))], null);
        }

        var sentences = ClaimRules.Sentences(cause.Prose)
            .Select(sentence => (sentence.Text, Dates: ClaimRules.Figures(sentence.Text).Where(figure => figure.Kind == FigureKind.Date).ToArray()))
            .ToArray();

        static bool Names(ProseFigure[] dates, DateOnly session) =>
            dates.Any(date => date.Date is { } full ? full == session : date.Month == session.Month && date.Day == session.Day);

        return (
            [
                .. moves.Select(move =>
                {
                    var naming = sentences.Where(sentence => Names(sentence.Dates, move.SessionDate)).Select(sentence => sentence.Text).ToArray();

                    return new MoveCell(move.SessionDate, move.Sessions, move.ChangePct, move.Rank, naming.Length == 0 ? null : string.Join(" ", naming), GroupOf(move));
                }),
            ],
            new CauseSource(cause.AsOf, cause.Model));
    }

    // The sections the newest pass for the name did not write, with the reason the pass
    // recorded, less any section a reader is shown some other way: one with a written
    // version is drawn as written, and one whose newest version was left out already
    // carries the line the checker stored. The skips a pass records are not read at all,
    // since each is a section with a row of its own. The pass is a prose pass the local
    // lane ran on its own or, from 6.8, a research pass, whose lines carry the local
    // lane's and the paid lane's together.
    public static IReadOnlyList<LeftOutSection> NotWritten(
        string? newestPass,
        IReadOnlyList<WrittenSectionRow> written,
        IReadOnlyList<LeftOutSection> leftOut)
    {
        if (string.IsNullOrWhiteSpace(newestPass))
        {
            return [];
        }

        using var pass = JsonDocument.Parse(newestPass);

        if (!pass.RootElement.TryGetProperty("notWritten", out var lines) || lines.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        // A section drawn is not also named as not written, except a theme's cycle drawn from
        // before the pass: that pass could not refresh it, so the page draws what is stored
        // under its own date and the one line saying why it is not newer.
        var passOn = pass.RootElement.TryGetProperty("asOf", out var on) && on.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(on.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day
                : (DateOnly?)null;

        var shown = written
            .Where(section => !(string.Equals(section.Section, ClaimRules.CycleSection, StringComparison.Ordinal) && passOn is { } asOf && section.AsOf < asOf))
            .Select(section => section.Section)
            .Concat(leftOut.Select(section => section.Section))
            .ToHashSet(StringComparer.Ordinal);

        return
        [
            .. lines.EnumerateArray()
                .Select(line => (Section: line.GetProperty("section").GetString()!, Reason: line.GetProperty("reason").GetString()!))
                .Where(line => !shown.Contains(line.Section))
                .Select(line => new LeftOutSection(string.Empty, line.Section, Refused(line.Reason))),
        ];
    }

    // The words a fallback after the last retry carries before the refusal itself. The
    // worker's own constant cannot be referenced from here, so the words are stated and
    // `read-surface` asserts the two agree.
    public const string RejectedOnEveryRetry = "rejected on every retry";

    // What a fallback carries after those words where the last retry repeated what the draft
    // before it was refused for, stated here for the same reason and asserted against the worker's.
    public const string LastRetryRepeated = "the last retry repeating what the draft before it was refused for";

    // The two a fallback carried while a section had one retry, which rows written then still hold.
    public const string RejectedTwice = "rejected twice";
    public const string RepeatedOnRetry = "the retry repeating what the first draft was refused for";

    // Each form a fallback's reason opens with, a repeat before the plain form of its words, so the
    // longer is matched where both are there.
    static readonly string[] RefusedMarks =
    [
        RejectedOnEveryRetry + ", " + LastRetryRepeated + ": ",
        RejectedOnEveryRetry + ": ",
        RejectedTwice + ", " + RepeatedOnRetry + ": ",
        RejectedTwice + ": ",
    ];

    // The four rules whose finding records the draft's own sentence as the offending text.
    // Every other rule records something the checker extracted, a figure, a date, a window
    // or a citation marker, which is the most useful thing on the line.
    static readonly HashSet<string> TheDraftsOwnSentence =
        new(StringComparer.Ordinal) { ClaimRules.Uncited, ClaimRules.CauseNamingNoMove, ClaimRules.ClaimOfCandour, ClaimRules.EmDashed };

    // What refused a section, as the name page states it: every rule the checker named,
    // and the offending text beside each except where that text is the draft's own
    // sentence. A reason carries one part per refused sentence, a rule and the text after
    // it, so a rule that refused six sentences arrives six times; the repeats are
    // collected under the rule rather than drawn again. A reason with no second refusal in
    // it is drawn whole, which leaves every shorter reason as it was written.
    //
    // The row keeps the whole reason and the run page draws it whole, so nothing is lost:
    // this is what the page a name is read on shows, and not what is kept.
    // see: A refused draft's own words are kept on the row and drawn on the evidence page, and never on the name page
    //
    // A retry that repeated what the draft before it was refused for carries that between the
    // words and the rules. Each form is matched whole, since the words alone can stand in a
    // refused sentence and a match there would draw that sentence.
    // see: A retry names each thing the check refused, and a section refused on its third retry is left out
    public static string Refused(string reason)
    {
        var mark = RefusedMarks.FirstOrDefault(one => reason.Contains(one, StringComparison.Ordinal));
        var at = mark is null ? -1 : reason.LastIndexOf(mark, StringComparison.Ordinal);

        if (mark is null || at < 0)
        {
            return reason;
        }

        var start = at + mark.Length;
        var order = new List<string>();
        var texts = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var part in reason[start..].Split("; "))
        {
            var cut = part.IndexOf(": ", StringComparison.Ordinal);
            var rule = cut < 0 ? part : part[..cut];

            if (!texts.TryGetValue(rule, out var collected))
            {
                order.Add(rule);
                texts[rule] = collected = [];
            }

            if (cut >= 0 && !TheDraftsOwnSentence.Contains(rule) && !collected.Contains(part[(cut + 2)..], StringComparer.Ordinal))
            {
                collected.Add(part[(cut + 2)..]);
            }
        }

        return reason[..start] + string.Join(
            "; ",
            order.Select(rule => texts[rule].Count == 0 ? rule : rule + ": " + string.Join(", ", texts[rule])));
    }

    // How far a band sits from tonight's close, counted in the moves the name usually makes
    // in a session. The nearer edge is what is measured, because a band is a range and the
    // distance to it is the distance to the edge the price would reach first, and a close
    // inside the band is no distance at all rather than the gap to one of its sides.
    // see: Distances are stated as typical days' moves
    // Each band's distance from the price the masthead draws: where it draws a quote, the distance the quote job stored for
    // the band at the quote's price, and otherwise the distance from the last close.
    // see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
    static double? AwayFromThePrice(IReadOnlyList<BarRow> bars, LevelRow level, double? typicalMove, LiveQuoteView? live) =>
        live?.Distances.FirstOrDefault(band => band.Low == level.LowEdge && band.High == level.HighEdge) is { } quoted
            ? quoted.Days
            : AwayFromTheClose(bars, level, typicalMove);

    static double? AwayFromTheClose(IReadOnlyList<BarRow> bars, LevelRow level, double? typicalMove)
    {
        if (bars.Count == 0)
        {
            return null;
        }

        var close = bars[^1].Close;

        if (close >= level.LowEdge && close <= level.HighEdge)
        {
            return 0;
        }

        var nearer = close < level.LowEdge ? level.LowEdge : level.HighEdge;

        return Distances.InTypicalDays(close, nearer, typicalMove);
    }

    // The verdict as the page draws it, in the words the judge writes. Nothing is
    // computed here: the state is the verdict's and the line is the verdict's.
    public static ResearchStateLine ResearchState(StalenessVerdict verdict) =>
        new(verdict.State.ToString().ToLowerInvariant(), verdict.Line);

    // The status a checker leaves a section in when it is left out. The worker's
    // own constant cannot be referenced from here, since the read surface holds no
    // reference to the worker, so the word is stated and `read-surface` asserts
    // the two agree.
    public const string Fallback = "fallback";

    // The sections whose newest version the checker left out, each with the reason it
    // stored, stated as the page states one.
    public static IReadOnlyList<LeftOutSection> LeftOut(IReadOnlyList<SectionStateRow> sections) =>
    [
        .. sections
            .Where(section => string.Equals(section.Status, Fallback, StringComparison.Ordinal))
            .OrderBy(section => section.Section, StringComparer.Ordinal)
            .Select(section => new LeftOutSection(string.Empty, section.Section, Refused(section.Reason ?? string.Empty))),
    ];

    // Why a stock holds no plan where the night stored no ladder for it, the plan being worked for the S&P 500 alone.
    public const string PlanForTheLargeIndexAlone = "no plan is stored for the night, the plan being read for the S&P 500's members alone";

    // The plan region alone, which is what tonight's list showed for the selected
    // name on a night before the families drew it: the plan column and the two tables it is
    // read beside. Section 15.7 says the common case of checking a plan needs no
    // navigation. Where no ladder is stored and a reason is given, the column
    // says why and the plan's two tables are left out.
    public static string PlanRegion(
        SinglePageApp page,
        MarkRenderer marks,
        string ticker,
        LadderRow? ladder,
        decimal close,
        IReadOnlyList<LevelRow> levels,
        double? typicalMove = null,
        bool closeStored = true,
        string? noPlan = null,
        string? inPlace = null)
    {
        var rows = PlanRows(ladder);

        // Each band's distance from the night's close is the name page's, counted in the
        // name's typical daily move of that night, so the two tables state one distance:
        // none inside the band, and otherwise the nearer edge's distance.
        double? Away(LevelRow level) =>
            !closeStored ? null
            : close >= level.LowEdge && close <= level.HighEdge ? 0
            : Distances.InTypicalDays(close, close < level.LowEdge ? level.LowEdge : level.HighEdge, typicalMove);

        // The level summary beside the plan column, which is the other half of
        // what section 15.7 states this region holds and which stood undrawn
        // under the row's own PASS until 5.8. It is the name screen's own table,
        // the same mark over the same stored bands, because the common case is
        // checking a plan and a plan read without the levels it rests on is a
        // list of prices.
        //
        // No absent-average row here. That is the name screen's statement about
        // a name whose long average has no value over its stored year, and it
        // needs the indicator series this region does not read; the name page is
        // where it belongs and where it is drawn.
        return $"<section class=\"selected-name\" data-ticker=\"{ticker}\" data-plan-rows=\"{rows.Count}\" data-bands=\"{levels.Count}\">"
            + "<div class=\"selwrap\"><div class=\"fig\">"
            + (ladder is null && inPlace is not null
                ? Invariant($"<p class=\"mark-note no-ladder\" data-ticker=\"{Escaped(ticker)}\" data-rows=\"0\">{Escaped(inPlace)}</p>")
                : marks.PlanColumn(ticker, close, rows, ladder is null ? noPlan : null))
            + "</div><div class=\"tbl-wrap\">"
            + (ladder is null && (noPlan is not null || inPlace is not null) ? string.Empty : marks.PlanTables(ticker, rows))
            + marks.LevelSummary(
                ticker,
                [.. levels.Select(level => new SummaryBand(
                    level.LowEdge,
                    level.HighEdge,
                    level.Role,
                    level.Immediate,
                    level.Strength,
                    level.HasNonAverageAnchor,
                    Members(level.Members),
                    Away(level)))],
                [],
                closeStored ? close : null)
            + "</div></div></section>";
    }

    // A buy point's entry and exit plan as its fold on Tonight draws it beneath its setup's own plan: the plan column and
    // its two tables as the stock's full page draws them, from the plan the night shown stored and against that night's
    // close, in the reader's words; a stock whose stored plan places nothing says why, and one the night stored no plan
    // for, or no close, says so.
    // Beneath a pick's card the plan is drawn open under a heading saying it is a way in not traded, its stops named as its
    // own against the stop the pick's trade sells below, or alone where no order was placed on the pick.
    // see: A pick's page heads its rule's plan as traded and draws every other way in open beneath it, headed as not traded
    public static string EntryAndExitPlan(MarkRenderer marks, string ticker, LadderRow? ladder, decimal? close, string? setup = null, decimal? traded = null, IReadOnlyList<EquityBrief.Core.Cards.FlagBand>? bands = null, bool trades = true)
    {
        var rows = PlanRows(ladder, plain: true);
        var body = Invariant($"<section class=\"card-levels\" data-ticker=\"{Escaped(ticker)}\" data-plan-rows=\"{rows.Count}\"><h5>Entry and exit plan</h5>");

        if (rows.Count > 0 && close is { } price)
        {
            return (setup is null ? body : Invariant($"<section class=\"card-levels\" data-ticker=\"{Escaped(ticker)}\" data-plan-rows=\"{rows.Count}\" data-traded=\"false\"><h5>{Escaped(EquityBrief.Core.Cards.PlanWords.AnotherWay)}</h5>"))
                + "<div class=\"plan-grid\"><div class=\"fig\">" + marks.PlanColumn(ticker, price, rows, plain: true) + "</div><div>"
                + marks.PlanTables(ticker, rows, plain: true) + "</div></div>"
                + (ladder?.ShortNote is { } tooShort ? Invariant($"<p class=\"card-note\" data-short-history=\"true\">{Escaped(tooShort)}</p>") : string.Empty)
                + "<p class=\"card-note\">Worked from the stock's own support and resistance levels: it buys in the green zones below the price and sells in the orange zones above it, and the heavy line is where the whole idea is wrong.</p>"
                + MarkRenderer.FlagsOf(MarkRenderer.StagedFlags(rows, bands ?? []))
                + (setup is null ? string.Empty : Invariant($"<p class=\"another-stops\">{Escaped(EquityBrief.Core.Cards.PlanWords.OwnStops([.. rows.Where(row => row.Stop is not null).Select(row => row.Stop!.Value)], traded, trades ? setup : null))}</p>"))
                + "</section>";
        }

        var why = ladder is null ? "no plan is stored for it on the night"
            : rows.Count > 0 ? "no close is stored for it on the night"
            : PlainReason(PlanReason(ladder, 0));

        return body + Invariant($"<p class=\"degraded\" data-plan=\"none\">No entry and exit plan is drawn for {Escaped(ticker)}: {Escaped(why)}.</p>") + "</section>";
    }

    // The reason a stored plan places nothing, in the reader's words: the ladder's rule and the night's builder write it
    // with the build's own terms for a zone it buys in and a trading day.
    public static string PlainReason(string? reason) =>
        reason is null
            ? "its plan places nothing"
            : reason
                .Replace("no tranche is placed", "no zone to buy in is placed", StringComparison.Ordinal)
                .Replace("this session", "this trading day", StringComparison.Ordinal)
                .Replace("last session", "last trading day", StringComparison.Ordinal);

    // The reasons that fired for this name tonight, read back from the stored
    // listing. A name with no listing row, or one that fired nothing, has none,
    // and the region says the name is not on tonight's list rather than being
    // absent.
    static IReadOnlyList<FiredReason> FiredReasons(ListingRow? listing)
    {
        if (listing is null || listing.FiredCount == 0)
        {
            return [];
        }

        using var document = JsonDocument.Parse(listing.Reasons);

        return
        [
            .. document.RootElement.EnumerateArray()
                .Where(reason => reason.GetProperty("fired").GetBoolean())
                .Select(reason => new FiredReason(
                    reason.GetProperty("name").GetString()!,
                    reason.GetProperty("values").EnumerateObject()
                        .ToDictionary(value => value.Name, value => value.Value.GetString()!, StringComparer.Ordinal))),
        ];
    }

    // The night's bands as the plan flags read them, each with its members' kinds and its turns.
    // see: A plan's arithmetic is flagged beside it as information and changes nothing the plan does
    public static IReadOnlyList<EquityBrief.Core.Cards.FlagBand> FlagBands(IReadOnlyList<LevelRow> levels) =>
        [.. levels.Select(level => EquityBrief.Core.Cards.FlagBand.Of(level.LowEdge, level.HighEdge, [.. Members(level.Members).Select(member => (member.Kind, member.Date))]))];

    // A pick's card with the flags of the one plan it draws: the price that plan buys at, its stop, its target as the first exit,
    // whether its next report falls inside the hold off its earnings line, and the stock's median report-day move off its hits. The
    // gate's floor and the stop's distance are read off its trade step's stored words where the plan is the rule's own; a plan
    // buying at a price of its own states its own distance and passed no gate. A flag is of a buy not made yet, so a card drawing a
    // trade already held, an order of an earlier night or no order at all takes none.
    // see: A card labels the rule's checks and the plan it trades apart, each with its own figures and its own reward against risk
    public static DecisionCardView? WithPlanFlags(DecisionCardView? card, IReadOnlyList<EquityBrief.Core.Cards.FlagBand> bands)
    {
        if (card is not { Buys: { } entry, Stop: { } stop, Trade: null, Waits: null } drawn)
        {
            return card;
        }

        var steps = drawn.Zone is not null ? string.Empty : string.Join(" ", drawn.Lines.Where(line => line.Name == EquityBrief.Core.Cards.CardLines.TrendName).Select(line => line.Words));
        decimal? gate = Regex.Match(steps, @"reward (?:to|against the) risk [0-9.]+ at or above ([0-9.]+)") is { Success: true } passed
            ? decimal.Parse(passed.Groups[1].Value, CultureInfo.InvariantCulture)
            : null;
        var near = Regex.Match(steps, @"the stop ([0-9.]+) typical (?:moves|days' moves) below the entry") is { Success: true } placed
            ? double.Parse(placed.Groups[1].Value, CultureInfo.InvariantCulture)
            : drawn.StopInTypicalDays;
        var inside = drawn.Lines.Any(line => line.Name == EquityBrief.Core.Cards.CardLines.EarningsName && line.Words.Contains("inside", StringComparison.Ordinal) && !line.Words.Contains("after this trade's hold", StringComparison.Ordinal));

        return drawn with { PlanFlags = EquityBrief.Core.Cards.PlanFlags.Of(entry, stop, drawn.Target, bands, "its target", gate, near, inside, drawn.Hits?.MedianTypical) };
    }

    // The members column, as the mark needs it. SCHEMA stores each member's
    // kind, price and date as JSON with the price in the storage form, so this
    // reads back what was written and derives nothing.
    static IReadOnlyList<SummaryMember> Members(string stored)
    {
        using var document = JsonDocument.Parse(stored);

        return
        [
            .. document.RootElement.EnumerateArray().Select(member => new SummaryMember(
                member.GetProperty("kind").GetString()!,
                decimal.Parse(member.GetProperty("price").GetString()!, CultureInfo.InvariantCulture),
                DateOnly.ParseExact(member.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture))),
        ];
    }
}
