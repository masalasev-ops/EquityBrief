namespace EquityBrief.Data.Migrations;

// Every migration, in the order they apply.
//
// The applied version is SQLite's own user_version pragma rather than a table.
// 0.2 creates run_log and no other table, and a version a table holds is a
// table SCHEMA.md would have to declare, grain, columns and owner, to record
// something the file format already records.
public static class SchemaMigrations
{
    // The column types are the ones SCHEMA.md declares. STRICT is what makes a
    // declared type mean something: without it a type is an affinity and an
    // INTEGER column takes any text at all.
    //
    // It is not the whole of the money rule and is not asked to be. SQLite
    // converts a REAL to TEXT because that conversion is lossless, so a double
    // written to spend is stored as its rendering rather than refused. The
    // money rule therefore rests on price-storage-form reading this text and on
    // prices being decimal in code, and MigrationRunnerTests pins the coercion
    // so a later session does not assume the store catches it.
    const string CreateRunLog = @"
        CREATE TABLE run_log (
            run_id            TEXT    NOT NULL,
            stage             TEXT    NOT NULL,
            started_at        TEXT    NOT NULL,
            ended_at          TEXT,
            outcome           TEXT,
            rows_written      INTEGER,
            model_calls       INTEGER,
            network_requests  INTEGER,
            spend             TEXT,
            detail            TEXT,
            PRIMARY KEY (run_id, stage)
        ) STRICT;
    ";

    // `left` is quoted in every statement that names it, here and in the loader.
    // It is a keyword in SQLite's grammar, as in LEFT JOIN, and an unquoted use
    // beside a table alias parses as the start of a join rather than as a
    // column. SCHEMA declares the column and the name is not changed to suit the
    // grammar; it is quoted instead.
    const string CreateMembership = @"
        CREATE TABLE membership (
            index_code   TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            joined       TEXT NOT NULL,
            ""left""     TEXT,
            observed_at  TEXT NOT NULL,
            PRIMARY KEY (index_code, ticker, joined)
        ) STRICT;
    ";

    // The four price columns are TEXT and decimal in code
    // (see: Bars are never interpolated). STRICT does not enforce that, since
    // SQLite renders a double as text and stores it, so the storage half rests
    // on price-storage-form reading this declaration and the code half on the
    // runtime guard the store carries.
    //
    // volume is INTEGER because it is a count rather than a price, and
    // session_date is a date rather than an instant, which is why both it and
    // observed_at exist: the date carries the as-of meaning and the instant
    // carries distinctness.
    const string CreateBar = @"
        CREATE TABLE bar (
            ticker        TEXT    NOT NULL,
            session_date  TEXT    NOT NULL,
            open          TEXT    NOT NULL,
            high          TEXT    NOT NULL,
            low           TEXT    NOT NULL,
            close         TEXT    NOT NULL,
            volume        INTEGER NOT NULL,
            source        TEXT    NOT NULL,
            observed_at   TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The provider's unadjusted close, kept beside the adjusted set.
    //
    // Added rather than folded into migration 3, because a store already at
    // version 3 does not re-run it and would carry the table without the column.
    // Added rather than recreated, because bar-append-only forbids a migration
    // dropping a bar table, and that rule is worth more than a tidy column
    // order: SQLite appends, so SCHEMA declares this one last.
    //
    // Nullable because SQLite cannot add a NOT NULL column, and a default would
    // be a value nobody wrote. Every bar written from here carries it, and the
    // check asserts that over the store rather than trusting the type.
    const string AddRawClose = @"
        ALTER TABLE bar ADD COLUMN raw_close TEXT;
    ";

    // The largest moves of the stored year, one row per ticker and the session a
    // move ended on.
    //
    // `change_pct` is REAL because a percentage of a price is a statistic and
    // not a price, which is the same division `volume_profile` draws in one row.
    // `sessions` is how many sessions the move spans, 1 for a single day, and it
    // is what makes the catalogue row true: a table keyed on one session with no
    // span could carry only the single-day half of what the annotator selects.
    //
    // `rank` is the position within the name's own set by absolute size. The
    // cause of each move is not here: it is a researched claim and lives in
    // `research_section` with its source.
    const string CreateMove = @"
        CREATE TABLE move (
            ticker       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            sessions     INTEGER NOT NULL,
            change_pct   REAL NOT NULL,
            rank         INTEGER NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The forward returns, one row per listing per horizon.
    //
    // `outcome` is `win`, `loss`, `unresolved`, `never entered` or null while
    // immature. `unresolved` and `never entered` are values rather than nulls, so
    // each is counted in its own column and never in a rate, and an immature row
    // reads as not yet matured rather than as a blank or a zero.
    //
    // `return_pct` and `base_rate` are REAL because both are statistics rather
    // than prices. `base_rate` is null for the `setup` horizon, whose `return_pct`
    // runs from the close the setup was entered at.
    //
    // No deleter, and a decided row is never written again: this is the
    // operator's own record and it is kept forever.
    const string CreateForwardReturn = @"
        CREATE TABLE forward_return (
            ticker       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            horizon      TEXT NOT NULL,
            outcome      TEXT,
            resolved_on  TEXT,
            return_pct   REAL,
            base_rate    REAL,
            PRIMARY KEY (ticker, session_date, horizon)
        ) STRICT;
    ";

    // The news pulse, one row per ticker per date.
    //
    // It exists so the staleness judge can work without spending anything, and
    // it is the one table whose retention has been owned since 1.4 by the
    // component that writes it.
    const string CreateNewsPulse = @"
        CREATE TABLE news_pulse (
            ticker       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            article_count INTEGER NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The listings, one row per ticker per night, for every index member and not
    // only the listed ones.
    //
    // The every-name grain is the whole point of the table. A shadow candidate
    // has to be evaluated on the nights it would have fired, and most of those
    // are nights no live reason surfaced that name, so writing rows only for
    // listed names would make section 13's shadow mechanism impossible without
    // anything announcing it.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    //
    // `plan_at_listing` is the column the improvement loop rests on. Bars can be
    // replayed and the plan cannot, because by the time a verdict is possible
    // the rules may have changed and recomputing would score old listings under
    // new ones.
    //
    // No deleter. This is the operator's own record and no provider can sell it
    // back, so it is kept forever.
    // see: Your own listing history is kept forever
    const string CreateListing = @"
        CREATE TABLE listing (
            ticker          TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            reasons         TEXT NOT NULL,
            fired_count     INTEGER NOT NULL,
            plan_at_listing TEXT NOT NULL,
            shadow_reasons  TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The facts file, one row per ticker per night, written by two components on
    // disjoint columns of the same row.
    //
    // `payload` and `payload_hash` are the assembler's; `material_changes` is
    // the change detector's. The sets are disjoint and the grain is the same,
    // which is what permits a table with an inserter and a different updater
    // under a rule that forbids two owners for one operation.
    //
    // Every column is TEXT. The payload is JSON holding every number the
    // computed sections may use with the source of each, and a number inside it
    // is in the storage form the store uses everywhere else, so a price is text
    // there too.
    const string CreateFacts = @"
        CREATE TABLE facts (
            ticker           TEXT NOT NULL,
            session_date     TEXT NOT NULL,
            payload          TEXT NOT NULL,
            payload_hash     TEXT NOT NULL,
            material_changes TEXT,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The sector, on the membership row, added at 5.1 because that is where the
    // universe screen filters on it.
    //
    // Nullable for the reason raw_close is, and for a second reason of its own:
    // the value comes from the snapshot object of the constituents response,
    // which carries current members alone, so a name that has left the index has
    // no sector to read and null is what is true. Null is drawn as not on file
    // and excluded by name from every bucket rather than falling into one.
    const string AddMembershipSector = @"
        ALTER TABLE membership ADD COLUMN sector TEXT;
    ";

    // The industry, on the membership row, added at 6.9 because that is where a theme
    // is read: a theme is the industry the index names for a member, and every member
    // the index puts in one industry reads the one record its pass wrote. Nullable for
    // the sector's reason, since it comes from the same snapshot object.
    // see: A theme is the industry the index names for a member, and one theme pass serves every member it names
    const string AddMembershipIndustry = @"
        ALTER TABLE membership ADD COLUMN industry TEXT;
    ";

    // How many nights after the one that marked it a suspect name has been asked for
    // again, added at the 6.0 ruling because a count is what bounds them: the check reads
    // it to decide whether tonight asks again. A count rather than a history, since when
    // each attempt was made is the run log's.
    //
    // Not null with a default, unlike the columns above, because here the default is a
    // value that holds rather than one nobody wrote: every row that exists when the column
    // is added has been counted by nothing, and the rule counts from the night it lands, so
    // a name already suspect is asked for again on the limit's nights from then, and weekly
    // after them from the 7.0 ruling, which counts on past the limit in the same column.
    // see: A suspect name is asked for again on the five nights after it is marked and weekly after that, and its own page, its row on tonight's list and the run page say so until a refetch succeeds
    const string AddSeriesStateRetries = @"
        ALTER TABLE series_state ADD COLUMN retries INTEGER NOT NULL DEFAULT 0;
    ";

    // Whether a name's stored series can be trusted, at the grain the statement
    // is about, which is the name. Contradiction C: the failure table said a
    // name whose corporate action check failed is marked suspect and nothing
    // held that, so a failed check passed silently.
    //
    // Not a column on `bar`, whose grain is a session, and not on `membership`,
    // which records whether a name is in the index and not whether its bars are
    // believable.
    const string CreateSeriesState = @"
        CREATE TABLE series_state (
            ticker     TEXT NOT NULL,
            state      TEXT NOT NULL,
            reason     TEXT,
            checked_at TEXT NOT NULL,
            PRIMARY KEY (ticker)
        ) STRICT;
    ";

    // Indicators, one row per ticker, session and indicator name.
    //
    // `value` is REAL and not TEXT, which is the one place in this store where a
    // number computed from prices is not money. SCHEMA says so and the reason is
    // that an average of a price is a statistic about prices rather than a price:
    // nothing quotes it as money, no arithmetic on it settles a trade, and
    // price-storage-form's money column list does not name it.
    //
    // `value` is nullable because an indicator whose window is longer than the
    // history behind a session has no value, and `bar_count` is what makes that
    // null legible. A row is written either way, so an absence is a stored fact
    // rather than a missing row a reader has to interpret.
    const string CreateIndicator = @"
        CREATE TABLE indicator (
            ticker       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            name         TEXT NOT NULL,
            value        REAL,
            bar_count    INTEGER NOT NULL,
            PRIMARY KEY (ticker, session_date, name)
        ) STRICT;
    ";

    // Swings, one row per ticker, session and direction.
    //
    // Every column is NOT NULL, which is the difference from `indicator` next
    // door and is worth stating rather than leaving to be noticed. An indicator
    // is written for every session whether or not its window is full, so an
    // absence is a stored fact. A swing is written only where there is one, so
    // there is no absent case to record: a session that is not a peak has no row
    // rather than a row with no price.
    //
    // `direction` carries the two values SCHEMA's column note names and no
    // constraint enforces that, because the enforcement is the one declared
    // writer: SwingFinder writes the two constants SwingSeries states and
    // nothing else inserts here. A CHECK would be a second statement of a fact
    // SCHEMA already carries, in a place SCHEMA does not describe.
    //
    // `price` is TEXT because a swing is a price. That is the money rule rather
    // than a preference, and it is the column that makes this table differ in
    // storage type from the indicator table computed off the same bars.
    const string CreateSwing = @"
        CREATE TABLE swing (
            ticker       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            direction    TEXT NOT NULL,
            price        TEXT NOT NULL,
            confirmed_on TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date, direction)
        ) STRICT;
    ";

    // The volume profile, one row per ticker, as-of date and price band.
    //
    // `band_low` and `band_high` are TEXT because they are prices, and
    // `share_of_period` is REAL because it is a fraction of a count rather than
    // a price. Both storage forms sit in one row here, which is the clearest
    // statement in this store of what the money rule actually divides: the edges
    // are money and the share is not.
    //
    // `share_count` is INTEGER and the arithmetic that fills it is a division, so
    // the builder apportions rather than rounds. The primary key is the as-of
    // date and the low edge, so a night recomputing its own date replaces its
    // rows and a later night adds a set of its own.
    const string CreateVolumeProfile = @"
        CREATE TABLE volume_profile (
            ticker          TEXT NOT NULL,
            as_of           TEXT NOT NULL,
            band_low        TEXT NOT NULL,
            band_high       TEXT NOT NULL,
            share_count     INTEGER NOT NULL,
            share_of_period REAL NOT NULL,
            PRIMARY KEY (ticker, as_of, band_low)
        ) STRICT;
    ";

    // The level bands, one row per ticker, as-of date and band.
    //
    // Every price column is TEXT and every flag is INTEGER, which is what STRICT
    // gives instead of a boolean: SQLite has none, and SCHEMA declares the two
    // flags as integers carrying 1 rather than as a type the store does not
    // have.
    //
    // `members` is TEXT holding JSON, and it is a column rather than a table for
    // one reason: a member has no identity of its own and nothing ever queries
    // for one. It is read as a whole with the band it belongs to, by the level
    // table and by the report, and a members table would be a join on every read
    // for a list nothing indexes.
    //
    // `has_non_average_anchor` is stored rather than derived because the ladder
    // builder reads it on every band, and a short average follows the price, so
    // a band anchored only on one sits at the price about half the time.
    // The calendar, one row per ticker, event date and kind.
    //
    // It holds what the provider files and nothing else. A dated item a research
    // pass found is a claim resting on a source document, so it lives in
    // `research_section` and reaches the report's Dates section from there:
    // writing one here would put a claim where the claim checker cannot reach it
    // and would give a nightly store a second inserter.
    //
    // `timing` is what the provider carries and `status` was not. 4.0 gave this
    // table a `status` column for whether the print was confirmed, and the
    // payload has no such field. What it does carry is whether the report falls
    // before the session or after it, which decides which bar prices the print.
    // Found at 4.3 by capturing the endpoint before writing the parser.
    const string CreateCalendar = @"
        CREATE TABLE calendar (
            ticker       TEXT NOT NULL,
            event_date   TEXT NOT NULL,
            kind         TEXT NOT NULL,
            timing       TEXT NOT NULL,
            detail       TEXT NOT NULL,
            observed_at  TEXT NOT NULL,
            PRIMARY KEY (ticker, event_date, kind)
        ) STRICT;
    ";

    // The ladder, one row per ticker per as-of date, for every index member and
    // not only the names carrying a plan.
    //
    // A name in a downtrend, a name whose only support band is anchored on a
    // moving average, and a name whose trend could not be classified all get a
    // row whose `plan` states why it is empty. An absent row says nothing, and
    // the trend-changed condition compares tonight's label against last night's,
    // so a name with no row on the night its band went ineligible has no
    // yesterday for the transition that changes the whole plan.
    //
    // `trend_state` carries four values and not three. `not_classified` is a
    // name with fewer than 200 bars or fewer than two swings of the kind the
    // rule reads, and it is stored rather than defaulted to `range` for the
    // reason `indicator.bar_count` exists: the label decides whether a plan
    // exists at all.
    //
    // `plan` is TEXT holding JSON, and it is a column rather than a set of
    // tables for the reason `level.members` is one: a tranche has no identity of
    // its own and nothing queries for one. What queries this table asks for a
    // name's plan on a date, which is the row.
    const string CreateLadder = @"
        CREATE TABLE ladder (
            ticker       TEXT NOT NULL,
            as_of        TEXT NOT NULL,
            trend_state  TEXT NOT NULL,
            plan         TEXT NOT NULL,
            PRIMARY KEY (ticker, as_of)
        ) STRICT;
    ";

    const string CreateLevel = @"
        CREATE TABLE level (
            ticker                  TEXT NOT NULL,
            as_of                   TEXT NOT NULL,
            low_edge                TEXT NOT NULL,
            high_edge               TEXT NOT NULL,
            role                    TEXT NOT NULL,
            immediate               INTEGER NOT NULL,
            strength                INTEGER NOT NULL,
            has_non_average_anchor  INTEGER NOT NULL,
            members                 TEXT NOT NULL,
            PRIMARY KEY (ticker, as_of, low_edge)
        ) STRICT;
    ";

    // One row per ticker per filing date, and every column TEXT because every one
    // of them is a date, an instant, a document or a name. The figures live inside
    // `payload` as JSON, in the storage form money takes, which is what keeps a
    // revenue out of a REAL column: a table with a column per figure would have
    // thirty of them and each would be a place to write a double.
    //
    // Kept forever and never updated, which is the ownership SCHEMA declares. A
    // provider that restates a quarter files it again under a new filing date, so
    // a restatement is a new row and what was known at the time stays readable.
    const string CreateFundamentals = @"
        CREATE TABLE fundamentals (
            ticker       TEXT NOT NULL,
            filing_date  TEXT NOT NULL,
            fetched_at   TEXT NOT NULL,
            payload      TEXT NOT NULL,
            source       TEXT NOT NULL,
            PRIMARY KEY (ticker, filing_date)
        ) STRICT;
    ";

    // One row per fetched document, and the one table here whose rows are kept
    // for two opposite reasons. An admitted document is kept because a claim
    // whose source is missing is not rendered, so the body a sentence rests on
    // has to still be there. A refused one is kept because a refusal that left
    // no row would be invisible, and the only surface that can show what was
    // refused is one reading these rows.
    //
    // `published_on` and `body` both admit null and neither is an absence of
    // data. A document refused for carrying no publish date is a row with none,
    // and a document refused for anything is a row with no body: that is what
    // the refusal being kept means. An admitted row carries both, which is a
    // property of the test rather than of the column and is asserted as one.
    //
    // `admissibility` holds either the acceptance or the category that refused
    // it, so one column answers both questions and a reader never has to pair a
    // verdict with a reason. Kept forever and never updated: a second fetch of
    // the same url conflicts on the id and leaves the first row standing, which
    // is what makes the verdict a record of what was decided at the time.
    const string CreateSourceDocument = @"
        CREATE TABLE source_document (
            id             TEXT NOT NULL,
            url            TEXT NOT NULL,
            title          TEXT NOT NULL,
            published_on   TEXT,
            fetched_at     TEXT NOT NULL,
            body           TEXT,
            admissibility  TEXT NOT NULL,
            PRIMARY KEY (id)
        ) STRICT;
    ";

    // The research store and the theme store, one row per section per version.
    //
    // Created together because they are one shape with a different subject, and
    // the checker that moves a section between statuses reads and writes both.
    // Every version is kept and nothing deletes one: a section rewritten next
    // month is a new version beside this one, which is what lets a reader see
    // what the report said at the time.
    //
    // The status is guarded in the table rather than only in the checker. A
    // status nobody declared is a section no surface knows how to draw, and a
    // check constraint is what makes that a refusal at the write rather than a
    // row the page silently skips. `prose` and `source_ids` are not null and may
    // be empty, because a section with no admissible source to be written from is
    // still a row, the one that records it was left out and why.
    const string CreateResearchSections = @"
        CREATE TABLE research_section (
            ticker         TEXT NOT NULL,
            section        TEXT NOT NULL,
            version        INTEGER NOT NULL,
            as_of          TEXT NOT NULL,
            model          TEXT NOT NULL,
            status         TEXT NOT NULL CHECK (status IN ('pending', 'accepted', 'rejected', 'fallback')),
            prose          TEXT NOT NULL,
            source_ids     TEXT NOT NULL,
            reject_reason  TEXT,
            PRIMARY KEY (ticker, section, version)
        ) STRICT;

        CREATE TABLE theme_section (
            theme          TEXT NOT NULL,
            section        TEXT NOT NULL,
            version        INTEGER NOT NULL,
            as_of          TEXT NOT NULL,
            model          TEXT NOT NULL,
            status         TEXT NOT NULL CHECK (status IN ('pending', 'accepted', 'rejected', 'fallback')),
            prose          TEXT NOT NULL,
            source_ids     TEXT NOT NULL,
            reject_reason  TEXT,
            industries     TEXT NOT NULL,
            PRIMARY KEY (theme, section, version)
        ) STRICT;
    ";

    // The candidate register, and the two triggers that make append-only a
    // property of the store rather than of the components that reach it.
    //
    // A registered candidate names an evaluator the code carries and the
    // parameters it is evaluated with, so the row says what will run rather than
    // describing it in prose a later session has to re-implement. It carries that
    // evaluator's version too, which is a hash of the evaluator's own source, so
    // a row names the exact code it was registered under and a changed evaluator
    // cannot be read as the one the register named.
    //
    // The triggers are the point of the table. Pre-registration only works if a
    // registered candidate cannot be changed once results are in, and a rule held
    // only by the components that write is a rule that lasts until something
    // writes another way. `RAISE(ABORT)` refuses the write and rolls back the
    // statement, so the register still reads as it did.
    //
    // `event` is constrained rather than left open, because a row that is neither
    // a registration nor a retirement is a row the divisor cannot count and the
    // shadow column cannot evaluate, and a check constraint is what makes that a
    // refusal at the write rather than a row every reader skips differently.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    const string CreateCandidateRegister = @"
        CREATE TABLE candidate_register (
            id                 INTEGER NOT NULL,
            candidate          TEXT NOT NULL,
            rule               TEXT NOT NULL,
            test               TEXT NOT NULL,
            evaluator          TEXT NOT NULL,
            parameters         TEXT NOT NULL,
            evaluator_version  TEXT NOT NULL,
            event              TEXT NOT NULL CHECK (event IN ('registered', 'retired')),
            retires            TEXT,
            registered_at      TEXT NOT NULL,
            evidence           TEXT,
            PRIMARY KEY (id)
        ) STRICT;

        CREATE TRIGGER candidate_register_is_append_only_on_change
        BEFORE UPDATE ON candidate_register
        BEGIN
            SELECT RAISE(ABORT, 'candidate_register is append only: a correction is a new row naming what it retires.');
        END;

        CREATE TRIGGER candidate_register_is_append_only_on_removal
        BEFORE DELETE ON candidate_register
        BEGIN
            SELECT RAISE(ABORT, 'candidate_register is append only: a retirement is a new row naming what it retires.');
        END;
    ";

    // A replace removes the row it conflicts with without firing a delete trigger, so an insert naming
    // an id the register holds is refused whatever its conflict clause.
    // see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look
    const string RefuseARegisterReplace = @"
        CREATE TRIGGER candidate_register_is_append_only_on_replace
        BEFORE INSERT ON candidate_register
        WHEN EXISTS (SELECT 1 FROM candidate_register WHERE id = NEW.id)
        BEGIN
            SELECT RAISE(ABORT, 'candidate_register is append only: a row it holds is never written over, and a correction is a new row naming what it retires.');
        END;
    ";

    // The rule versions and the scores written under them.
    //
    // A version's window is opened by an insert and closed by writing its
    // `closed_at` and `replaced_by`, and from migration 28 its `evidence`, and
    // nothing else on the row ever changes:
    // the scores written under it are of the rule as it stood when it opened, and
    // a row edited afterwards would make them scores of something else. The
    // instant is in the key, so a version closed and opened again is two windows
    // and not one.
    //
    // `sample` is what keeps a backfill from becoming evidence. A version added
    // later may be scored over the nights before it, because seeing what it would
    // have done is the point of scoring counterfactually. What it may not do is
    // count, so a score for a session on or before the New York date its window
    // opened on is `in_sample` and reaches no record and no verdict.
    // see: A registration restarts only the registered rule's own record
    const string CreateRuleVersions = @"
        CREATE TABLE rule_version (
            rule             TEXT NOT NULL,
            version          TEXT NOT NULL,
            parameters       TEXT NOT NULL,
            parameters_hash  TEXT NOT NULL,
            code_version     TEXT NOT NULL,
            opened_at        TEXT NOT NULL,
            closed_at        TEXT,
            replaced_by      TEXT,
            PRIMARY KEY (rule, version, opened_at)
        ) STRICT;

        CREATE TABLE version_score (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            rule          TEXT NOT NULL,
            version       TEXT NOT NULL,
            opened_at     TEXT NOT NULL,
            plan          TEXT NOT NULL,
            sample        TEXT NOT NULL CHECK (sample IN ('scored', 'in_sample')),
            PRIMARY KEY (ticker, session_date, rule, version, opened_at)
        ) STRICT;
    ";

    public static IReadOnlyList<Migration> All { get; } =
    [
        new Migration(1, "create run_log", CreateRunLog),
        new Migration(2, "create membership", CreateMembership),
        new Migration(3, "create bar", CreateBar),
        new Migration(4, "add bar.raw_close", AddRawClose),
        new Migration(5, "create series_state", CreateSeriesState),
        new Migration(6, "membership.joined admits an unknown", JoinedMayBeUnknown),
        new Migration(7, "create indicator", CreateIndicator),
        new Migration(8, "create swing", CreateSwing),
        new Migration(9, "create volume_profile", CreateVolumeProfile),
        new Migration(10, "create level", CreateLevel),
        new Migration(11, "create ladder", CreateLadder),
        new Migration(12, "create calendar", CreateCalendar),
        new Migration(13, "add membership.sector", AddMembershipSector),
        new Migration(14, "create move", CreateMove),
        new Migration(15, "create facts", CreateFacts),
        new Migration(16, "create listing", CreateListing),
        new Migration(17, "create forward_return", CreateForwardReturn),
        new Migration(18, "create news_pulse", CreateNewsPulse),
        new Migration(19, "create fundamentals", CreateFundamentals),
        new Migration(20, "create source_document", CreateSourceDocument),
        new Migration(21, "create research_section and theme_section", CreateResearchSections),
        new Migration(22, "add membership.industry", AddMembershipIndustry),
        new Migration(23, "add series_state.retries", AddSeriesStateRetries),
        new Migration(24, "add forward_return.break_even", AddForwardReturnBreakEven),
        new Migration(25, "create candidate_register", CreateCandidateRegister),
        new Migration(26, "create rule_version and version_score", CreateRuleVersions),
        new Migration(27, "candidate_register refuses a replace", RefuseARegisterReplace),
        new Migration(28, "add rule_version.evidence", AddRuleVersionEvidence),
        new Migration(29, "add membership.name", AddMembershipName),
        new Migration(30, "create research_request", CreateResearchRequest),
        new Migration(31, "add listing.band_strength", AddListingBandStrength),
        new Migration(32, "add forward_return's calibrated bar and what the trade came to", AddCalibratedBar),
        new Migration(33, "create version_block", CreateVersionBlock),
        new Migration(34, "research_request.asked_from admits the night", RequestAskedByTheNight),
        new Migration(35, "add move's group median", AddMoveGroupMedian),
        new Migration(36, "create peer_reading", CreatePeerReading),
        new Migration(37, "create earnings_reaction", CreateEarningsReaction),
        new Migration(38, "create swing_reading and market_reading", CreateSwingReadings),
        new Migration(39, "create gate_result and filter_version", CreateGateResults),
        new Migration(40, "create shape_proposal", CreateShapeProposal),
        new Migration(41, "add gate_result.shadow", AddGateResultShadow),
        new Migration(42, "create list_rule", CreateListRule),
        new Migration(43, "create watch_list", CreateWatchList),
        new Migration(44, "add research_request.refresh", AddResearchRequestRefresh),
        new Migration(45, "create fundamentals_snapshot", CreateFundamentalsSnapshot),
        new Migration(46, "create pulled_bar and pulled_earnings", CreatePulledHistory),
        new Migration(47, "add gate_result's plan clear of the noise", AddClearPlan),
        new Migration(48, "create reported_quarter, quarter_ask and fundamental_reading", CreateReportedQuarters),
        new Migration(49, "add peer_reading.peers", AddPeerPicks),
        new Migration(50, "add research_section.parts", AddRiskParts),
        new Migration(51, "create pulled_surprise", CreatePulledSurprise),
        new Migration(52, "create news_article and news_label", CreateNewsArticlesAndLabels),
        new Migration(53, "create family_night and family_pick", CreateFamilyPick),
        new Migration(54, "create family_result", CreateFamilyResult),
        new Migration(55, "create pulled_market_bar", CreatePulledMarketBar),
        new Migration(56, "add family_result.shadow and create family_trade", AddFamilyShadowAndTrades),
        new Migration(57, "create market_bar", CreateMarketBar),
        new Migration(58, "create pulled_company, pulled_shares, pulled_split and pulled_revenue", CreatePulledCompanies),
        new Migration(59, "add reported_quarter.shares, create company, heavyweight_night and heavyweight_holding", CreateHeavyweights),
        new Migration(60, "add heavyweight_night.beta, create heavyweight_rule_night, heavyweight_rule_holding and estimate_reading", CreateRuleBooks),
        new Migration(61, "create pulled_member", CreatePulledMembers),
        new Migration(62, "create pulled_income", CreatePulledIncome),
        new Migration(63, "create pulled_snapshot and pulled_holding", CreatePulledHoldings),
        new Migration(64, "create index_family_night, index_family_result, index_family_pick, index_family_trade and index_heavyweight_holding, and add family_pick.held_index", CreateIndexFamilies),
        new Migration(65, "create sweep_answer", CreateSweepAnswer),
        new Migration(66, "create member_reading and switch_reading, and add company's rating counts, reported_quarter's interest expense and family_trade.cost", CreateMemberReadings),
        new Migration(67, "create index_rule_trade", CreateIndexRuleTrades),
        new Migration(68, "create index_heavyweight_rule_night and index_heavyweight_rule_holding", CreateIndexHeavyweightRules),
        new Migration(69, "create decision_card and rule_record", CreateDecisionCards),
        new Migration(70, "add decision_card's sector, trail, cap, round trip and book holdings, and create taken_trade", CreateTakenTrades),
        new Migration(71, "add taken_trade's end and decision_card's hits, and create taken_record and dividend_reading", CreateTakenRecords),
        new Migration(72, "add index_heavyweight_holding.lead", AddIndexHoldingLead),
        new Migration(73, "add index_heavyweight_rule_holding.lead", AddIndexRuleHoldingLead),
        new Migration(74, "add pulled_holding's shares and value", AddPulledHoldingValue),
        new Migration(75, "create rule_night, rule_pick and forming_row", CreateRuleCards),
        new Migration(76, "create kept_bar", CreateKeptBar),
        new Migration(77, "create setup and setup_night", CreateLedger),
        new Migration(78, "create filed_fact, filed_fact_pull, filing_day and ledger_summary, and add setup's business readings", CreateFiledFacts),
        new Migration(79, "create loop_run, loop_proposal and loop_test", CreateLoopTests),
        new Migration(80, "add family_trade.exit, index_rule_trade.exit and loop_proposal.finding, and create loop_finding", CreateLoopFindings),
        new Migration(81, "create loop_reading", CreateLoopReadings),
        new Migration(82, "create loop_model, and add decision_card's score_rank and similar", CreateLoopModels),
        new Migration(83, "add loop_proposal.change, index_family_trade's exit and risk_moves and decision_card.approved, and create loop_reference, loop_decision, loop_applied, provisional_setting and loop_alarm", CreateLoopApprovals),
        new Migration(84, "create chart_average", CreateChartAverages),
        new Migration(85, "create quote_request and live_quote", CreateLiveQuotes),
        new Migration(86, "add reported_quarter's gross profit and cash flow lines and company's mean rating and target, and create estimate_trend, dividend_event and treasury_yield", CreateReportParts),
        new Migration(87, "create earnings_move and long_view", CreatePageHistory),
        new Migration(88, "add setup.value_place", AddValuePlace),
        new Migration(89, "add family_result.exit and family_result.risk_moves", AddFamilyResultExit),
        new Migration(90, "add family_pick.exit", AddFamilyPickExit),
        new Migration(91, "rebuild loop_model with its kind", LoopModelKinds),
        new Migration(92, "create ledger_reading", CreateLedgerReadings),
        new Migration(93, "create loop_rule and loop_rule_year", CreateLoopRules),
        new Migration(94, "create trade_fill, and add setup's fill and past", CreateTradeFills),
        new Migration(95, "add setup's published factor readings, and create loop_link", AddFactorReadings),
        new Migration(96, "create insider_trade and insider_read, and add setup's insider readings", AddInsiderTrades),
        new Migration(97, "create sec_ticker, and add company.cik_source", AddSecTickers),
        new Migration(98, "create reading_pin", CreateReadingPins),
        new Migration(99, "create release_document and release_day", CreateReleases),
        new Migration(100, "create release_filer, release_reading and release_probe", CreateReleaseReadings),
        new Migration(101, "create loop_idea", CreateLoopIdeas),
        new Migration(102, "add index_family_result.gates and the sweep answers' figures", AddIndexResultGates),
        new Migration(103, "add the sweep answers' ruled setting", AddSweepAnswerRuled),
        new Migration(104, "rebuild release_document and release_reading with the exhibit in their keys, mark each document whether it is its filing's release, add each reading's cut, request and carry, and create release_check", AddNamedReleases),
        new Migration(105, "create dip_night, dip_result, dip_pick and dip_trade", CreateDips),
        new Migration(106, "add setup's release readings, and create release_answer_edge", AddReleaseReadings),
        new Migration(107, "create analyst_request, analyst_view and analyst_rating", CreateAnalysts),
        new Migration(108, "add setup's short-term dip readings", AddDipReadings),
        new Migration(109, "create fundamental_score, and add setup's fundamentals scorecard readings", AddScorecard),
        new Migration(110, "create quality_night, quality_result and quality_holding", CreateQuality),
        new Migration(111, "rebuild pulled_bar and pulled_earnings with the pull in their keys", PullInThePulledKeys),
        new Migration(112, "create improving_night, improving_result and improving_trade", CreateImproving),
        new Migration(113, "add research_request's section", AddResearchRequestSection),
        new Migration(114, "create label_pin", CreateLabelPin),
        new Migration(115, "add the setup's five readings the operator chose and the business state off the filings", AddTheReadingsTheOperatorChose),
        new Migration(116, "create short_interest and estimate_trend_night", CreateShortInterestAndNightTrends),
        new Migration(117, "add dip_trade.exit, and rebuild quality_holding and improving_trade with the sale under the 200-day average", AddTheChangesTheNightsRead),
        new Migration(118, "add treasury_yield.three_month", AddTreasuryThreeMonth),
        new Migration(119, "add trade_fill's sold_on and sale", AddTradeFillSale),
        new Migration(120, "create ticker_join", CreateTickerJoin),
        new Migration(121, "create chart_check and split_event", CreateChartCheck),
        new Migration(122, "create session_mark", CreateSessionMark),
        new Migration(123, "create dividend_wait", CreateDividendWait),
        new Migration(124, "create late_bar_ask", CreateLateBarAsk),
        new Migration(125, "create entry_reading", CreateEntryReading),
        new Migration(126, "add entry_reading's one-off reading", AddEntryOneOff),
        new Migration(127, "create split_name", CreateSplitName),
        new Migration(128, "add entry_reading's wait plan", AddEntryWaitPlan),
        new Migration(129, "create data_check, and rebuild session_mark with the session a history ends on", CreateDataCheck),
        new Migration(130, "add loop_rule's cap, span, newest session and judged year, and create loop_rule_unit and loop_pooled", CreatePooledVerdict),
        new Migration(131, "create long_snapshot, long_holding and long_span", CreateLongMembership),
        new Migration(132, "create long_bar, long_market_bar, long_print, long_split, long_dividend and long_filing", CreateLongPrices),
        new Migration(133, "create long_fact", CreateLongFacts),
        new Migration(134, "create long_setup, long_reading and departed_setup", CreateLongLedger),
        new Migration(135, "add loop_rule's and loop_pooled's history", AddLoopHistory),
        new Migration(136, "create long_search and plan_point", CreateLongSearch),
        new Migration(137, "add the fund line to long_search and plan_point", AddFundLine),
        new Migration(138, "add the fund line to loop_rule", AddRuleFundLine),
        new Migration(139, "add long_reading's outlying, and create long_outlier", CreateLongOutlier),
        new Migration(140, "add the traded plan's picks from 2019 to plan_point", AddTradedLaterPicks),
        new Migration(141, "add the recommended plan priced on each price pick to decision_card", AddCardAlternative),
        new Migration(142, "add the plan a trade is bought and sold by to the rules' trade tables and the pick's card", AddTradePlan),
        new Migration(143, "create setup_session on setup's session_date and ticker", CreateSetupSession),
        new Migration(144, "add the live plan's move by its sale and its share up from 2019 to plan_point", AddLiveLaterMove),
        new Migration(145, "add a plan trade's benchmark and its members to rule_pick", AddRulePickBenchmark),
        new Migration(146, "add the entry check's readings to setup and long_setup", AddEntryReadings),
        new Migration(147, "add the stop and the take-profit to the books' holdings and the Fundamentals family's trades, and the held-again mark to decision_card", AddBookExits),
        new Migration(148, "add the night a holding's first half sold and the night its exit was added at the rules restart to the books' holdings and the Fundamentals family's trades", AddHalfSold),
        new Migration(149, "create book_record", CreateBookRecord),
        new Migration(150, "rebuild quality_holding and improving_trade so their end reasons admit a close under its stop and a take-profit", AdmitTheBookExits),
        new Migration(151, "add the night a live rule's holding took its exit at the rules restart to index_heavyweight_rule_holding", AddRuleExitAdded),
        new Migration(152, "create listed_name", CreateListedName),
        new Migration(153, "create judge_fact and judge_naming", CreateJudgeFacts),
        new Migration(154, "create judge_pin, judge_run, judge_ask and judge_pick", CreateJudgePicks),
        new Migration(155, "create fallback_fact", CreateFallbackFacts),
        new Migration(156, "add judge_pick.fields", AddJudgeFields),
        new Migration(157, "create session_reading and session_reading_year", CreateSessionReadings),
        new Migration(158, "create promotion_case and promotion_case_words", CreatePromotionCases),
        new Migration(159, "create promotion_press and promotion_swap", CreatePromotionSwaps),
        new Migration(160, "rebuild judge_fact, judge_run and judge_pick for the picker within each index", PickWithinEachIndex),
        new Migration(161, "create notebook", CreateNotebook),
        new Migration(162, "rebuild notebook as a strict table", NotebookStrict),
        new Migration(163, "create survivor, survivor_state and survivor_pick", CreateSurvivors),
        new Migration(164, "create research_ask, research_failure and research_idea", CreateResearch),
        new Migration(165, "create buy_range_width", CreateBuyRangeWidths),
        new Migration(166, "create idea_box, idea_box_answer and idea_box_confirm", CreateIdeaBox),
        new Migration(167, "create mark_ruling", CreateMarkRuling),
        new Migration(168, "create long_held_none", CreateLongHeldNone),
        new Migration(169, "remove the five long_held_none rows marked past the store's newest stored session", RemoveHeldNonePastTheStore),
        new Migration(170, "add setup.other_pass and long_setup.other_pass", AddOtherPass),
        new Migration(171, "remove the long_held_none rows of LPI, PVAC, WTW_old and SIX", RemoveHeldNoneLinkedByHand),
        new Migration(172, "write the operator's rulings of 2026-11-23 on eight marks", RuleEightMarks),
        new Migration(173, "create waiting_variant and waiting_variant_trade", CreateWaitingVariants),
        new Migration(174, "create recipe, recipe_run, recipe_reading and data_request", CreateRecipes),
        new Migration(175, "create partner_run and partner_cell", CreatePartner),
        new Migration(176, "create review", CreateReview),
        new Migration(177, "create long_fill_bar, long_fill_hole and source_ask", CreateSecondSourceFill),
        new Migration(178, "create order_change, fill_check and fill_odds", CreateOrderChanges),
        new Migration(179, "create unreliable_mark, price_check and check_settled", CreateCheckSettling),
        new Migration(180, "create trail_stop", CreateTrailStop),
        new Migration(181, "create picker_rule_ask and picker_rule", CreatePickerRules),
        new Migration(182, "create picker_version, picker_version_event and picker_version_press", CreatePickerVersions),
        new Migration(183, "rebuild picker_version so a version made from the past cases is admitted, and create picker_past_case", PickerPastCases),
        new Migration(184, "add partner_run's horizon and shuffled check and picker_rule.findings, and create partner_pick", PartnerAccount),
        new Migration(185, "create plan_odds, and add picker_past_case's ends", CreatePlanOdds),
        new Migration(186, "add plan_odds' last closes at the time limit", AddPlanOddsEnds),
        new Migration(187, "add picker_past_case's last closes at the time limit", AddPickerCaseEnds),
        new Migration(188, "rebuild plan_odds and review with a pass in their keys, every row copied as the first", PassedAgain),
        new Migration(189, "create reach_check, each check's read of an order's or a trade's price in the session", CreateReachCheck),
        new Migration(190, "create picks_proof, each night's check of the pages against the night's records", CreatePicksProof),
        new Migration(191, "create judge_review and judge_review_ask, and add picker_rule.review_ask_id", CreateJudgeReview),
        new Migration(192, "create picker_lesson, and add picker_version.lesson_id", CreatePickerLesson),
        new Migration(193, "add order_change.row, each line's figures as its table draws them", AddOrderChangeRow),
        new Migration(194, "create picker_draw, the AI stock picker's random draw of each index-night with its seed", CreatePickerDraw),
        new Migration(195, "create site_sweep, each night's sweep of every screen against the sweep's rules", CreateSiteSweep),
        new Migration(196, "create survivor_book_night, each night a passed book idea ran on paper", CreateSurvivorBookNight),
        new Migration(197, "create filing_text, how much each quarterly and annual report's words moved in a year", CreateFilingText),
        new Migration(198, "create setup_settled, each family's closed setups on an index the newest first, which the Ledger page alone reads", CreateSetupSettled),
        new Migration(199, "create indicator_by_name and member_reading_by_session, which the pages alone read", CreatePageReadIndexes),
        new Migration(200, "create indicator_valued, news_article_by_session, source_document_by_fetched, long_filing_by_filed and ladder_by_state, which the pages alone read", CreateFirstDrawingIndexes),
        new Migration(201, "drop the index indicator_valued, which the night's indicator step wrote again on every row it rewrites; no table and no row moves", DropIndicatorValued),
        new Migration(202, "create treasury_bill, verdict_account, verdict_trade and verdict_week, the verdict sums' bills and each rule's account", CreateVerdictSums),
        new Migration(203, "create verdict_year and verdict_market, each rule's record a year at a time and split by its index against its 200-day average", CreateVerdictSplits),
        new Migration(204, "add each pick's beta and result after beta to verdict_trade, and each half's to verdict_account; no row moves", AddVerdictBeta),
        new Migration(205, "add each pick's sector and its sector's mean to verdict_trade, and each half's same-sector line to verdict_account; no row moves", AddVerdictSector),
        new Migration(206, "add each pick's move against the index's middle member to verdict_trade, and each half's share that beat it to verdict_account; no row moves", AddVerdictPicking),
        new Migration(207, "create verdict_revision, each live rule's revisions with what changed going into each and why, its trades and whether the change altered one", CreateVerdictRevision),
        new Migration(208, "rebuild verdict_trade so a live account's picks stand beside each half's, the AI stock picker's accounts' among them; every row copied across", VerdictTradeTakesLivePicks),
        new Migration(209, "create plan_state, every plan's and trade's state as the night's order changes worked it, one row a plan, read by every page", CreatePlanState),
        new Migration(210, "add what each site sweep reached to site_sweep, the main pages or every page; no row moves and each kept before reads every page", AddSweepReach),
        new Migration(211, "add to each stored test of a change how many trades the rule's walk and the change's left out because the paper accounts would refuse them; no row moves and each kept before says neither", AddLeftOutCounts),
        new Migration(212, "create take_profit_day, take_profit_variant, take_profit_trade and take_profit_decision: selling at the take-profit during the day on the long test and on paper, and the operator's word on it", CreateTakeProfitDay),
        new Migration(213, "rebuild picker_version so a version made from the running version with its account's stocks struck out is admitted; every row copied across", PickerHeldDropped),
        new Migration(214, "rebuild trade_fill so a short-term dip's trade stands in it with its comparison; every row copied across", TradeFillTakesDips),
        new Migration(215, "add to each stored revision how many of its closed trades are compared and how many never will be with each reason; no row moves and each kept before says neither", AddRevisionCompared),
        new Migration(216, "rebuild order_change so a trade that rose past its take-profit during the day stands in its list; every row copied across", OrderChangeTakesRoseOver),
        new Migration(217, "create stop_day, stop_variant and stop_trade: each way a stop and a trailing price sell tested beside today's, on the long test and on paper", CreateStops),
        new Migration(218, "create trade_story: the local model's account in words of each finished trade, or why none could be written", CreateTradeStories),
        new Migration(219, "create verdict_basis: what each line of a sums run was worked from, so the next run keeps each line whose inputs stand", CreateVerdictBases),
        new Migration(220, "rebuild trade_story so a trade's account written again from corrected facts stands beside its first; every row copied across", TradeStoryTakesASecond),
        new Migration(221, "create order_news_pin, order_news_read, order_story, order_story_answer and order_news: every story and filing read before a buy, the model's answer to each, and each order's answer each morning", CreateOrderNews),
        new Migration(222, "create account_fill: what an account did with each order the news held on the morning its strategy bought it", CreateAccountFill),
        new Migration(223, "add to each version of the news question what its first two looks were sent, and to each story's answer its third look and the version its first two were carried from; no row moves and each kept before says neither", AddThirdLooks),
        new Migration(224, "add to account_fill where a holding's take-profit came from, and for a pick a stopped buy locked out the night that buy was listed and what its plan sold of it in parts; no row moves and each kept before says none of them", AddAccountFillSources),
        new Migration(225, "create range_fill: what an account of Quality or Fundamentals did with each order its rule's own record bought at an open outside the range the order states", CreateRangeFill),
        new Migration(226, "create order_agreement: each report of a stock's company read before a buy for whether it has agreed to be bought out", CreateOrderAgreement),
        new Migration(227, "rebuild quality_holding and improving_trade so a holding closed because its version was replaced is admitted, with the session it was sold on; every row copied across and each kept before says none", BooksTakeReplaced),
        new Migration(228, "create industry_story and industry_story_answer: every story since the last close read for the industries of the stocks an order could buy, and what the model answered of each", CreateIndustryNews),
        new Migration(229, "add to verdict_account the session each half's first trade was bought on and how the trades its record counts were held; no row moves", AddVerdictHeld),
        new Migration(230, "add to range_fill and account_fill the close that decided a sale the next open makes, the one that decided its half's and what that half sold at, and to range_fill what such a trade made beside the index's other stocks; no row moves", AddNextOpenSales),
        new Migration(231, "create stock_deal: the day each stock's company was first read as being bought out and the day it no longer was", CreateStockDeal),
        new Migration(232, "create waiting_variant_stop: each test that waited for a place in its family and was stopped before it had one", CreateWaitingVariantStop),
        new Migration(233, "add to picker_rule the cut points and the closed trades' results its test read, which a version started from it later runs on", AddPickerRuleTested),
        new Migration(234, "keep every stored story and its label for good: the store refuses to delete one, and an index by night finds the days still read; no row moves", KeepStories),
        new Migration(235, "create news_press: each press of Wrong story and each one taken back, with the story as it stood", CreateNewsPress),
        new Migration(236, "create news_test_story and news_test_run: the stories marked by hand, and each reading of them by the news question and its model", CreateNewsTest),
        new Migration(237, "create order_story_whose: whose news a story read before a buy is, as the model answered it, and what an analyst changed", CreateOrderStoryWhose),
        new Migration(238, "create month_winner: the ten stocks that rose most in each month in each index, and the one reason for each", CreateMonthWinner),
        new Migration(239, "add to taken_trade how many shares the operator bought, none for a trade recorded without them; no row moves", AddTakenShares),
        new Migration(240, "create test_past: what a new test's account became on past prices over its runs, beside its rule's and the fund's", CreateTestPast),
        new Migration(241, "create news_study_trade, news_study_stock, news_study_call, news_study_story and news_study_answer: the finished trades and the big winners the news is studied on, each request spent, each story handed over and each answer", CreateNewsStudy),
        new Migration(242, "create news_study_ticker, news_study_market, news_study_trade_story, news_study_trade_figure and news_study_trade_answer: the trades of the study read with the market's news beside the company's, each with its figures and its index's fund, and the tickers its stocks traded under before; no row of the first reading moves", CreateNewsStudyBeside),
    ];

    // The trades of the news study read again with what the first reading left out: the market's main news a month at a time, shared by
    // every trade; each story handed over, the company's, its industry's and the market's; the figures code works of each trade with what
    // its index's fund made over the same days; the model's answers; and the tickers a stock was looked up to have traded under before.
    // The first reading's rows stay as they are. All five take inserts alone, and none of a trade of the later half is taken before the
    // suggestions are written.
    // see: Each trade of the news study is set beside its index's fund and read with the market's main news of the thirty days before it
    // see: A company that changed its ticker is read under its earlier one as well in the news study
    const string CreateNewsStudyBeside = @"
        CREATE TABLE news_study_ticker (
            ticker      TEXT NOT NULL,
            earlier     TEXT,
            since       TEXT,
            until       TEXT,
            name        TEXT,
            read_from   TEXT NOT NULL,
            looked_at   TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            CHECK ((earlier IS NULL) = (until IS NULL)),
            CHECK (earlier IS NOT NULL OR (since IS NULL AND name IS NULL))
        ) STRICT;

        CREATE UNIQUE INDEX news_study_ticker_once ON news_study_ticker (ticker, COALESCE(earlier, ''));

        CREATE TABLE news_study_market (
            month         TEXT NOT NULL,
            story_key     TEXT NOT NULL,
            title         TEXT NOT NULL,
            link          TEXT,
            source        TEXT NOT NULL,
            published_at  TEXT NOT NULL,
            text          TEXT NOT NULL,
            read_at       TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (month, story_key)
        ) STRICT;

        CREATE TABLE news_study_trade_story (
            number        INTEGER NOT NULL,
            place         INTEGER NOT NULL,
            of_whom       TEXT    NOT NULL CHECK (of_whom IN ('company', 'industry', 'market')),
            story_key     TEXT    NOT NULL,
            title         TEXT    NOT NULL,
            link          TEXT,
            source        TEXT    NOT NULL,
            published_at  TEXT    NOT NULL,
            before_at     TEXT    NOT NULL,
            text          TEXT    NOT NULL,
            held          INTEGER NOT NULL CHECK (held IN (0, 1)),
            read_at       TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (number, place),
            CHECK (published_at < before_at)
        ) STRICT;

        CREATE TABLE news_study_trade_figure (
            number        INTEGER NOT NULL PRIMARY KEY,
            fund          TEXT    NOT NULL,
            fund_made     REAL,
            story         INTEGER,
            story_days    INTEGER,
            since_story   REAL,
            stock_before  REAL,
            fund_before   REAL,
            worked_at     TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            CHECK ((story IS NULL) = (story_days IS NULL)),
            CHECK (story IS NOT NULL OR since_story IS NULL)
        ) STRICT;

        CREATE TABLE news_study_trade_answer (
            id             INTEGER NOT NULL PRIMARY KEY,
            asked          TEXT    NOT NULL CHECK (asked IN ('news', 'suggest', 'suggestions')),
            number         INTEGER,
            outcome        TEXT    NOT NULL CHECK (outcome IN ('answered', 'no news', 'unreadable')),
            stories        INTEGER NOT NULL,
            industry       INTEGER NOT NULL,
            market         INTEGER NOT NULL,
            found          INTEGER NOT NULL,
            answer         TEXT,
            cause          TEXT,
            prompt_sha256  TEXT    NOT NULL,
            model          TEXT    NOT NULL,
            model_sha256   TEXT    NOT NULL,
            seconds        REAL    NOT NULL,
            read_at        TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            CHECK ((asked = 'suggest') = (number IS NULL)),
            CHECK ((outcome = 'answered') = (answer IS NOT NULL)),
            CHECK (outcome <> 'unreadable' OR cause IS NOT NULL)
        ) STRICT;

        CREATE UNIQUE INDEX news_study_trade_answer_once ON news_study_trade_answer (asked, COALESCE(number, 0));

        CREATE TRIGGER news_study_trade_story_waits_for_the_suggestions BEFORE INSERT ON news_study_trade_story
        WHEN NEW.number IN (SELECT number FROM news_study_trade WHERE half = 'later') AND NOT EXISTS (SELECT 1 FROM news_study_trade_answer WHERE asked = 'suggest')
        BEGIN SELECT RAISE(ABORT, 'no trade of the later half is read before the suggestions are written.'); END;
        CREATE TRIGGER news_study_trade_figure_waits_for_the_suggestions BEFORE INSERT ON news_study_trade_figure
        WHEN NEW.number IN (SELECT number FROM news_study_trade WHERE half = 'later') AND NOT EXISTS (SELECT 1 FROM news_study_trade_answer WHERE asked = 'suggest')
        BEGIN SELECT RAISE(ABORT, 'no trade of the later half is read before the suggestions are written.'); END;
        CREATE TRIGGER news_study_trade_answer_waits_for_the_suggestions BEFORE INSERT ON news_study_trade_answer
        WHEN NEW.number IN (SELECT number FROM news_study_trade WHERE half = 'later') AND NOT EXISTS (SELECT 1 FROM news_study_trade_answer WHERE asked = 'suggest')
        BEGIN SELECT RAISE(ABORT, 'no trade of the later half is read before the suggestions are written.'); END;

        CREATE TRIGGER news_study_ticker_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_ticker
        BEGIN SELECT RAISE(ABORT, 'news_study_ticker takes inserts alone.'); END;
        CREATE TRIGGER news_study_ticker_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_ticker
        BEGIN SELECT RAISE(ABORT, 'news_study_ticker takes inserts alone.'); END;
        CREATE TRIGGER news_study_market_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_market
        BEGIN SELECT RAISE(ABORT, 'news_study_market takes inserts alone.'); END;
        CREATE TRIGGER news_study_market_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_market
        BEGIN SELECT RAISE(ABORT, 'news_study_market takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_story_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_trade_story
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_story takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_story_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_trade_story
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_story takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_figure_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_trade_figure
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_figure takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_figure_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_trade_figure
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_figure takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_answer_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_trade_answer
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_answer takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_answer_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_trade_answer
        BEGIN SELECT RAISE(ABORT, 'news_study_trade_answer takes inserts alone.'); END;
    ";

    // A new test's result on past prices before it may start, a row for each span of years: the settings of the test and of the rule it is
    // worked beside, how many runs both were walked over, the middle, the lowest and the highest each account ended with and the trades it
    // bought, how many runs the test ended ahead in, and what the fund became. It takes inserts alone.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    const string CreateTestPast = @"
        CREATE TABLE test_past (
            evaluator      TEXT    NOT NULL,
            index_code     TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            settings       TEXT    NOT NULL,
            rule_settings  TEXT    NOT NULL,
            half           TEXT    NOT NULL CHECK (half IN ('long', 'recent')),
            worked_at      TEXT    NOT NULL,
            from_session   TEXT    NOT NULL,
            to_session     TEXT    NOT NULL,
            runs           INTEGER NOT NULL CHECK (runs >= 100),
            rule_middle    TEXT    NOT NULL,
            rule_low       TEXT    NOT NULL,
            rule_high      TEXT    NOT NULL,
            rule_trades    INTEGER NOT NULL,
            test_middle    TEXT    NOT NULL,
            test_low       TEXT    NOT NULL,
            test_high      TEXT    NOT NULL,
            test_trades    INTEGER NOT NULL,
            ahead          INTEGER NOT NULL CHECK (ahead BETWEEN 0 AND runs),
            fund_end       TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            PRIMARY KEY (evaluator, index_code, family, settings, rule_settings, half, worked_at)
        ) STRICT, WITHOUT ROWID;

        CREATE TRIGGER test_past_takes_inserts_alone_on_change BEFORE UPDATE ON test_past
        BEGIN SELECT RAISE(ABORT, 'test_past takes inserts alone.'); END;
        CREATE TRIGGER test_past_takes_inserts_alone_on_removal BEFORE DELETE ON test_past
        BEGIN SELECT RAISE(ABORT, 'test_past takes inserts alone.'); END;
    ";

    // The study of what the news before a buy said of trades that made money and of trades that lost it, and of what the news of the
    // biggest winners said beside other stocks of their months: the trades and the stocks drawn, each stock with its prices, each request
    // to the news provider written down before it is asked, each story handed to the local model and each of its answers, its suggestions
    // among them. All five take inserts alone, so what was suggested and when cannot move once the later trades are read.
    // see: The news study reads 300 of our own finished trades before the big winners, all within the same 5,000 calls
    const string CreateNewsStudy = @"
        CREATE TABLE news_study_trade (
            number          INTEGER NOT NULL PRIMARY KEY,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            ticker          TEXT    NOT NULL,
            company         TEXT    NOT NULL,
            industry        TEXT,
            industry_read_by TEXT,
            listed          TEXT    NOT NULL,
            bought          TEXT    NOT NULL,
            buy             TEXT    NOT NULL,
            ended           TEXT    NOT NULL,
            sale            TEXT    NOT NULL,
            half            TEXT    NOT NULL CHECK (half IN ('earlier', 'later')),
            shown_first     INTEGER NOT NULL CHECK (shown_first IN (0, 1)),
            knowledge_ends  TEXT    NOT NULL,
            drawn_at        TEXT    NOT NULL,
            run_id          TEXT    NOT NULL,
            CHECK (shown_first = 0 OR half = 'earlier'),
            CHECK (bought > knowledge_ends),
            UNIQUE (index_code, family, ticker, listed)
        ) STRICT;

        CREATE TABLE news_study_stock (
            number        INTEGER NOT NULL PRIMARY KEY,
            index_code    TEXT    NOT NULL,
            month         TEXT    NOT NULL,
            ticker        TEXT    NOT NULL UNIQUE,
            company       TEXT    NOT NULL,
            industry      TEXT,
            winner        INTEGER NOT NULL CHECK (winner IN (0, 1)),
            rose          REAL    NOT NULL,
            from_close    TEXT    NOT NULL,
            to_session    TEXT    NOT NULL,
            members       INTEGER NOT NULL,
            sessions      TEXT    NOT NULL,
            drawn_at      TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            CHECK (winner = 0 OR rose > 0)
        ) STRICT;

        CREATE TABLE news_study_call (
            id         INTEGER NOT NULL PRIMARY KEY,
            study      TEXT    NOT NULL CHECK (study IN ('trades', 'winners')),
            ticker     TEXT    NOT NULL,
            from_date  TEXT    NOT NULL,
            to_date    TEXT    NOT NULL,
            calls      INTEGER NOT NULL CHECK (calls > 0),
            asked_at   TEXT    NOT NULL,
            run_id     TEXT    NOT NULL
        ) STRICT;

        CREATE TABLE news_study_story (
            study         TEXT    NOT NULL CHECK (study IN ('trades', 'winners')),
            number        INTEGER NOT NULL,
            place         INTEGER NOT NULL,
            of_industry   INTEGER NOT NULL CHECK (of_industry IN (0, 1)),
            story_key     TEXT    NOT NULL,
            title         TEXT    NOT NULL,
            link          TEXT,
            source        TEXT    NOT NULL,
            published_at  TEXT    NOT NULL,
            before_at     TEXT    NOT NULL,
            text          TEXT    NOT NULL,
            held          INTEGER NOT NULL CHECK (held IN (0, 1)),
            read_at       TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (study, number, place),
            CHECK (published_at < before_at)
        ) STRICT;

        CREATE TABLE news_study_answer (
            id             INTEGER NOT NULL PRIMARY KEY,
            study          TEXT    NOT NULL CHECK (study IN ('trades', 'winners')),
            asked          TEXT    NOT NULL CHECK (asked IN ('news', 'suggest', 'suggestions')),
            number         INTEGER,
            outcome        TEXT    NOT NULL CHECK (outcome IN ('answered', 'no news', 'unreadable')),
            stories        INTEGER NOT NULL,
            industry       INTEGER NOT NULL,
            found          INTEGER NOT NULL,
            answer         TEXT,
            cause          TEXT,
            prompt_sha256  TEXT    NOT NULL,
            model          TEXT    NOT NULL,
            model_sha256   TEXT    NOT NULL,
            seconds        REAL    NOT NULL,
            read_at        TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            CHECK ((asked = 'suggest') = (number IS NULL)),
            CHECK ((outcome = 'answered') = (answer IS NOT NULL)),
            CHECK (outcome <> 'unreadable' OR cause IS NOT NULL)
        ) STRICT;

        CREATE UNIQUE INDEX news_study_answer_once ON news_study_answer (study, asked, COALESCE(number, 0));

        CREATE TRIGGER news_study_answer_waits_for_the_suggestions BEFORE INSERT ON news_study_answer
        WHEN NEW.study = 'trades' AND NEW.number IN (SELECT number FROM news_study_trade WHERE half = 'later')
            AND NOT EXISTS (SELECT 1 FROM news_study_answer WHERE study = 'trades' AND asked = 'suggest')
        BEGIN SELECT RAISE(ABORT, 'no trade of the later half is read before the suggestions are written.'); END;
        CREATE TRIGGER news_study_story_waits_for_the_suggestions BEFORE INSERT ON news_study_story
        WHEN NEW.study = 'trades' AND NEW.number IN (SELECT number FROM news_study_trade WHERE half = 'later')
            AND NOT EXISTS (SELECT 1 FROM news_study_answer WHERE study = 'trades' AND asked = 'suggest')
        BEGIN SELECT RAISE(ABORT, 'no trade of the later half is read before the suggestions are written.'); END;

        CREATE TRIGGER news_study_trade_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_trade
        BEGIN SELECT RAISE(ABORT, 'news_study_trade takes inserts alone.'); END;
        CREATE TRIGGER news_study_trade_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_trade
        BEGIN SELECT RAISE(ABORT, 'news_study_trade takes inserts alone.'); END;
        CREATE TRIGGER news_study_stock_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_stock
        BEGIN SELECT RAISE(ABORT, 'news_study_stock takes inserts alone.'); END;
        CREATE TRIGGER news_study_stock_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_stock
        BEGIN SELECT RAISE(ABORT, 'news_study_stock takes inserts alone.'); END;
        CREATE TRIGGER news_study_call_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_call
        BEGIN SELECT RAISE(ABORT, 'news_study_call takes inserts alone.'); END;
        CREATE TRIGGER news_study_call_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_call
        BEGIN SELECT RAISE(ABORT, 'news_study_call takes inserts alone.'); END;
        CREATE TRIGGER news_study_story_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_story
        BEGIN SELECT RAISE(ABORT, 'news_study_story takes inserts alone.'); END;
        CREATE TRIGGER news_study_story_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_story
        BEGIN SELECT RAISE(ABORT, 'news_study_story takes inserts alone.'); END;
        CREATE TRIGGER news_study_answer_takes_inserts_alone_on_change BEFORE UPDATE ON news_study_answer
        BEGIN SELECT RAISE(ABORT, 'news_study_answer takes inserts alone.'); END;
        CREATE TRIGGER news_study_answer_takes_inserts_alone_on_removal BEFORE DELETE ON news_study_answer
        BEGIN SELECT RAISE(ABORT, 'news_study_answer takes inserts alone.'); END;
    ";

    // The shares of a trade the operator recorded, parts of a share among them, none where they typed none, as on every trade recorded
    // before the form asked.
    // see: The operator's own trades are counted in money from the shares they record, and one with no shares recorded stands in no total
    const string AddTakenShares = "ALTER TABLE taken_trade ADD COLUMN shares TEXT;";

    // The ten stocks that rose most in a month in an index, each with the one reason the strategies answer it by and what the strategy
    // that got furthest did. A month worked again is a later run's rows beside the first's, and the newest run's are the ones read. It
    // takes inserts alone.
    // see: A month's winner that was missed has one reason of six and the months run from January 2019
    const string CreateMonthWinner = @"
        CREATE TABLE month_winner (
            run_id            TEXT    NOT NULL,
            index_code        TEXT    NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            month             TEXT    NOT NULL,
            place             INTEGER NOT NULL CHECK (place BETWEEN 1 AND 10),
            ticker            TEXT    NOT NULL,
            from_session      TEXT    NOT NULL,
            from_close        TEXT    NOT NULL,
            to_session        TEXT    NOT NULL,
            to_close          TEXT    NOT NULL,
            rose              REAL    NOT NULL CHECK (rose > 0),
            reason            TEXT    NOT NULL CHECK (reason IN ('caught', 'not-picked', 'held-back', 'not-reached', 'no-cash', 'too-late', 'too-early')),
            family            TEXT,
            picked_on         TEXT,
            price             TEXT,
            up_to             INTEGER NOT NULL CHECK (up_to IN (0, 1)),
            floor             TEXT,
            nearest           TEXT,
            nearest_on        TEXT,
            opened_under      INTEGER NOT NULL CHECK (opened_under IN (0, 1)),
            stopped_on        TEXT,
            held_why          TEXT,
            cash_left         TEXT,
            bought_on         TEXT,
            paid              TEXT,
            part_on           TEXT,
            part_at           TEXT,
            sold_on           TEXT,
            sold_at           TEXT,
            made              TEXT,
            trades            INTEGER NOT NULL,
            picker_bought_on  TEXT,
            started           TEXT,
            read_from         TEXT    NOT NULL CHECK (read_from IN ('past', 'paper')),
            worked_at         TEXT    NOT NULL,
            PRIMARY KEY (run_id, index_code, month, place),
            UNIQUE (run_id, index_code, month, ticker),
            CHECK ((reason = 'not-picked') = (family IS NULL)),
            CHECK ((family IS NULL) = (picked_on IS NULL)),
            CHECK ((reason IN ('caught', 'too-late', 'too-early')) = (bought_on IS NOT NULL)),
            CHECK ((bought_on IS NULL) = (paid IS NULL)),
            CHECK ((bought_on IS NULL) = (made IS NULL)),
            CHECK ((reason IN ('held-back', 'no-cash')) = (stopped_on IS NOT NULL)),
            CHECK ((nearest IS NULL) = (nearest_on IS NULL)),
            CHECK ((part_on IS NULL) = (part_at IS NULL)),
            CHECK ((sold_on IS NULL) = (sold_at IS NULL))
        ) STRICT;

        CREATE INDEX month_winner_by_month ON month_winner (index_code, month, worked_at);

        CREATE TRIGGER month_winner_takes_inserts_alone_on_change BEFORE UPDATE ON month_winner
        BEGIN SELECT RAISE(ABORT, 'month_winner takes inserts alone.'); END;
        CREATE TRIGGER month_winner_takes_inserts_alone_on_removal BEFORE DELETE ON month_winner
        BEGIN SELECT RAISE(ABORT, 'month_winner takes inserts alone.'); END;
    ";

    // Whose news a story read before a buy is, by the one question the labels ask, and for an analyst's story whether a rating or a
    // price target was changed. An answer stands for its story while the question and the model stand. It takes inserts alone.
    // see: Every news line is about the right company and says what its story says, whether or not it stops a buy
    const string CreateOrderStoryWhose = @"
        CREATE TABLE order_story_whose (
            ticker           TEXT    NOT NULL,
            story_id         TEXT    NOT NULL,
            question_sha256  TEXT    NOT NULL,
            pin              INTEGER NOT NULL,
            run_id           TEXT    NOT NULL,
            about            TEXT,
            says             TEXT,
            kind             TEXT,
            direction        TEXT,
            change           TEXT,
            cause            TEXT,
            seconds          REAL    NOT NULL,
            asked_at         TEXT    NOT NULL,
            PRIMARY KEY (ticker, story_id, question_sha256, pin, run_id),
            CHECK (about IS NOT NULL OR cause IS NOT NULL),
            CHECK (change IS NULL OR about IS NOT NULL)
        ) STRICT;

        CREATE TRIGGER order_story_whose_takes_inserts_alone_on_change BEFORE UPDATE ON order_story_whose
        BEGIN SELECT RAISE(ABORT, 'order_story_whose takes inserts alone.'); END;
        CREATE TRIGGER order_story_whose_takes_inserts_alone_on_removal BEFORE DELETE ON order_story_whose
        BEGIN SELECT RAISE(ABORT, 'order_story_whose takes inserts alone.'); END;
    ";

    // The stories marked by hand before any answer was seen: whose news each is, every label that would be right, whether it is real bad
    // news, and what was drawn of it before. And each reading of them: under which question and model, how many lines were wrong before
    // and are wrong now, and which. Both take inserts alone, and the stories are kept whole as they were marked.
    // see: A change of the news question or its model goes live only after the marked stories are read again
    const string CreateNewsTest = @"
        CREATE TABLE news_test_story (
            story             INTEGER NOT NULL PRIMARY KEY,
            ticker            TEXT    NOT NULL,
            company           TEXT    NOT NULL,
            story_key         TEXT    NOT NULL,
            title             TEXT    NOT NULL,
            link              TEXT,
            source            TEXT    NOT NULL,
            published_at      TEXT    NOT NULL,
            text              TEXT    NOT NULL,
            drawn             TEXT    NOT NULL CHECK (drawn IN ('random', 'analyst', 'held')),
            its               TEXT    NOT NULL CHECK (its IN ('yes', 'no', 'either')),
            kinds             TEXT    NOT NULL,
            directions        TEXT    NOT NULL,
            bad_news          INTEGER NOT NULL CHECK (bad_news IN (0, 1)),
            bad_words         TEXT,
            before_kind       TEXT,
            before_direction  TEXT,
            loaded_at         TEXT    NOT NULL,
            run_id            TEXT    NOT NULL,
            CHECK ((before_kind IS NULL) = (before_direction IS NULL)),
            UNIQUE (drawn, ticker, story_key)
        ) STRICT;

        CREATE TABLE news_test_run (
            id                 INTEGER NOT NULL PRIMARY KEY,
            run_id             TEXT    NOT NULL,
            question_version   INTEGER NOT NULL,
            question_sha256    TEXT    NOT NULL,
            model              TEXT    NOT NULL,
            model_sha256       TEXT    NOT NULL,
            drawn_at_random    INTEGER NOT NULL,
            marked_wrong       INTEGER NOT NULL,
            shown_before       INTEGER NOT NULL,
            shown_now          INTEGER NOT NULL,
            company_before     INTEGER NOT NULL,
            company_now        INTEGER NOT NULL,
            label_before       INTEGER NOT NULL,
            label_now          INTEGER NOT NULL,
            left_out           INTEGER NOT NULL,
            bad_news           INTEGER NOT NULL,
            bad_missed_before  INTEGER NOT NULL,
            bad_missed_now     INTEGER NOT NULL,
            newly_missed       INTEGER NOT NULL,
            not_answered       INTEGER NOT NULL,
            wrong              TEXT    NOT NULL,
            seconds            REAL    NOT NULL,
            read_at            TEXT    NOT NULL
        ) STRICT;

        CREATE TRIGGER news_test_story_takes_inserts_alone_on_change BEFORE UPDATE ON news_test_story
        BEGIN SELECT RAISE(ABORT, 'news_test_story takes inserts alone.'); END;
        CREATE TRIGGER news_test_story_takes_inserts_alone_on_removal BEFORE DELETE ON news_test_story
        BEGIN SELECT RAISE(ABORT, 'news_test_story takes inserts alone.'); END;
        CREATE TRIGGER news_test_run_takes_inserts_alone_on_change BEFORE UPDATE ON news_test_run
        BEGIN SELECT RAISE(ABORT, 'news_test_run takes inserts alone.'); END;
        CREATE TRIGGER news_test_run_takes_inserts_alone_on_removal BEFORE DELETE ON news_test_run
        BEGIN SELECT RAISE(ABORT, 'news_test_run takes inserts alone.'); END;
    ";

    // Each press of Wrong story for a stock, and each one taken back: the newest for a stock and a story says whether the story counts for
    // it. The story stands whole beside it, since it joins the marked stories. It takes inserts alone.
    // see: The operator's press of Wrong story stops that story counting for that stock and adds it to the test of the news question
    const string CreateNewsPress = @"
        CREATE TABLE news_press (
            id            INTEGER NOT NULL PRIMARY KEY,
            ticker        TEXT    NOT NULL,
            company       TEXT    NOT NULL,
            story_key     TEXT    NOT NULL,
            wrong         INTEGER NOT NULL CHECK (wrong IN (0, 1)),
            title         TEXT    NOT NULL,
            link          TEXT,
            source        TEXT    NOT NULL,
            published_at  TEXT    NOT NULL,
            text          TEXT    NOT NULL,
            kind          TEXT,
            direction     TEXT,
            pressed_at    TEXT    NOT NULL,
            CHECK ((kind IS NULL) = (direction IS NULL))
        ) STRICT;

        CREATE INDEX news_press_by_story ON news_press (ticker, story_key, id);

        CREATE TRIGGER news_press_takes_inserts_alone_on_change BEFORE UPDATE ON news_press
        BEGIN SELECT RAISE(ABORT, 'news_press takes inserts alone.'); END;
        CREATE TRIGGER news_press_takes_inserts_alone_on_removal BEFORE DELETE ON news_press
        BEGIN SELECT RAISE(ABORT, 'news_press takes inserts alone.'); END;
    ";

    // Every stored story and its label are kept for good. The store itself refuses to delete a story, and a label but an answer that
    // could not be read, which the labeller forgets so the story is asked again. The index finds the newest night and the days still
    // read without reading the older stories. Nothing stored is changed.
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    const string KeepStories = @"
        CREATE INDEX news_article_by_night ON news_article (session_date, ticker, article_id);

        CREATE TRIGGER news_article_is_kept BEFORE DELETE ON news_article
        BEGIN SELECT RAISE(ABORT, 'a stored story is kept for good.'); END;

        CREATE TRIGGER news_label_is_kept BEFORE DELETE ON news_label WHEN OLD.outcome <> 'unreadable'
        BEGIN SELECT RAISE(ABORT, 'a story''s label is kept for good.'); END;
    ";

    // What a rule of the AI stock picker's was tested by, kept with the rule so a version can be started from it on a later day: the cut
    // points its test read off the early years and each closed trade's result in the order it closed. A row written before holds neither.
    // see: No test starts by itself, and each new one waits for the operator's yes with its result on past prices
    const string AddPickerRuleTested = @"
        ALTER TABLE picker_rule ADD COLUMN cuts TEXT;
        ALTER TABLE picker_rule ADD COLUMN tested TEXT;
    ";

    // A test that waited for a place in its family and was stopped before it had one: which it was, when it was stopped, whether its
    // own rule stopped it, and why in the words its page says. Its row and its orders stay as they were walked. It takes inserts alone.
    // see: A test the operator stops leaves every page but the older versions, its trades sold at the next open and every row of it kept
    const string CreateWaitingVariantStop = @"
        CREATE TABLE waiting_variant_stop (
            waiting_id  INTEGER NOT NULL PRIMARY KEY,
            stopped_at  TEXT    NOT NULL,
            by_itself   INTEGER NOT NULL CHECK (by_itself IN (0, 1)),
            why         TEXT    NOT NULL,
            run_id      TEXT    NOT NULL
        ) STRICT;

        CREATE TRIGGER waiting_variant_stop_takes_inserts_alone_on_change BEFORE UPDATE ON waiting_variant_stop
        BEGIN SELECT RAISE(ABORT, 'waiting_variant_stop takes inserts alone.'); END;
        CREATE TRIGGER waiting_variant_stop_takes_inserts_alone_on_removal BEFORE DELETE ON waiting_variant_stop
        BEGIN SELECT RAISE(ABORT, 'waiting_variant_stop takes inserts alone.'); END;
    ";

    // The day from which a stock's company was read as being bought out, with the filing and the sentence that said so, and the day
    // from which it was read as being so no longer. A row is written only where a read before a buy finds something else than the
    // newest row holds, so what stands on a day is the newest row from it or before. It takes inserts alone.
    // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
    const string CreateStockDeal = @"
        CREATE TABLE stock_deal (
            ticker        TEXT    NOT NULL,
            from_day      TEXT    NOT NULL,
            stands        INTEGER NOT NULL CHECK (stands IN (0, 1)),
            accession     TEXT,
            published_at  TEXT,
            title         TEXT,
            link          TEXT,
            sentence      TEXT,
            read_at       TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (ticker, from_day, run_id),
            CHECK ((stands = 1) = (accession IS NOT NULL))
        ) STRICT;

        CREATE TRIGGER stock_deal_takes_inserts_alone_on_change BEFORE UPDATE ON stock_deal
        BEGIN SELECT RAISE(ABORT, 'stock_deal takes inserts alone.'); END;
        CREATE TRIGGER stock_deal_takes_inserts_alone_on_removal BEFORE DELETE ON stock_deal
        BEGIN SELECT RAISE(ABORT, 'stock_deal takes inserts alone.'); END;
    ";

    // The close that decided a sale, the close that decided its half's, and the price that half sold at, of a trade its strategy sells
    // at the next open; and what such a trade made beside the index's other stocks bought and sold at the same opens. Null on every row
    // written before and on every trade sold at the close that decided it.
    // see: Fundamentals sells at the next open after the close that decides it
    const string AddNextOpenSales = @"
        ALTER TABLE range_fill ADD COLUMN fired_on TEXT;
        ALTER TABLE range_fill ADD COLUMN half_fired_on TEXT;
        ALTER TABLE range_fill ADD COLUMN half_sale TEXT;
        ALTER TABLE range_fill ADD COLUMN edge REAL;
        ALTER TABLE account_fill ADD COLUMN fired_on TEXT;
        ALTER TABLE account_fill ADD COLUMN half_fired_on TEXT;
        ALTER TABLE account_fill ADD COLUMN half_sale TEXT;";

    // The session the first trade of each half was bought on; how many trades the figures beside it are over; the median of the
    // sessions they were held and the sessions by which three in four had ended; the median of the lowest close each was held
    // through; and the share that sold at their take-profit. Null on every row written before.
    // see: A card draws its rule's record through the one piece its rule's page reads
    const string AddVerdictHeld = @"
        ALTER TABLE verdict_account ADD COLUMN first_bought TEXT;
        ALTER TABLE verdict_account ADD COLUMN held_trades INTEGER CHECK (held_trades >= 0);
        ALTER TABLE verdict_account ADD COLUMN median_sessions INTEGER CHECK (median_sessions >= 1);
        ALTER TABLE verdict_account ADD COLUMN ended_within INTEGER CHECK (ended_within >= 1);
        ALTER TABLE verdict_account ADD COLUMN worst_close REAL;
        ALTER TABLE verdict_account ADD COLUMN reached_target REAL;";

    // A holding or an order of a book of Quality or Fundamentals whose settings were replaced, closed at the next open on the
    // operator's order: the two tables' end reasons admit it only once rebuilt, since SQLite cannot change a check in place, every row
    // and every column copied across before the old table goes. The session it was sold on stands apart from the session it ended on,
    // which every other end sells on, and is null for each of those.
    // see: Every older setting's open trades are closed at the next open and marked as closed because their version was replaced
    const string BooksTakeReplaced = @"
        CREATE TABLE quality_holding_rebuilt (
            rule              TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            chosen_on         TEXT NOT NULL,
            buy_close         TEXT NOT NULL,
            bought_on         TEXT,
            fill              TEXT,
            gap               REAL,
            bench_gap         REAL,
            members           INTEGER,
            growth            REAL NOT NULL,
            through           TEXT NOT NULL,
            ended_on          TEXT,
            sale              TEXT,
            end_reason        TEXT NOT NULL CHECK (end_reason IN ('open', 'no longer qualifies', 'left the index', 'under its 200-day average', 'a close under its stop', 'took profit', 'closed because its version was replaced')),
            result            REAL,
            benchmark         REAL,
            cost              REAL,
            edge              REAL,
            stop              TEXT,
            take_profit       TEXT,
            take_profit_from  TEXT,
            half_sold_on      TEXT,
            exit_added_on     TEXT,
            sold_on           TEXT,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO quality_holding_rebuilt (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on)
        SELECT rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on FROM quality_holding ORDER BY rowid;

        DROP TABLE quality_holding;

        ALTER TABLE quality_holding_rebuilt RENAME TO quality_holding;

        CREATE TABLE improving_trade_rebuilt (
            rule              TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            chosen_on         TEXT NOT NULL,
            filed             TEXT NOT NULL,
            released          TEXT,
            passed_checks     INTEGER NOT NULL,
            applied           INTEGER NOT NULL,
            before_passed     INTEGER NOT NULL,
            before_applied    INTEGER NOT NULL,
            buy_close         TEXT NOT NULL,
            bought_on         TEXT,
            fill              TEXT,
            gap               REAL,
            bench_gap         REAL,
            members           INTEGER,
            growth            REAL NOT NULL,
            through           TEXT NOT NULL,
            sessions          INTEGER NOT NULL,
            ended_on          TEXT,
            sale              TEXT,
            end_reason        TEXT NOT NULL CHECK (end_reason IN ('open', 'score fell', 'time limit', 'left the index', 'under its 200-day average', 'a close under its stop', 'took profit', 'closed because its version was replaced')),
            result            REAL,
            benchmark         REAL,
            cost              REAL,
            edge              REAL,
            stop              TEXT,
            take_profit       TEXT,
            take_profit_from  TEXT,
            half_sold_on      TEXT,
            exit_added_on     TEXT,
            sold_on           TEXT,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO improving_trade_rebuilt (rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on)
        SELECT rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on FROM improving_trade ORDER BY rowid;

        DROP TABLE improving_trade;

        ALTER TABLE improving_trade_rebuilt RENAME TO improving_trade;
    ";

    // Each 8-K of a stock's company read before a buy for whether it has agreed to be bought out: of the last three years where it
    // reports an agreement, one ended or a change of control, and of the days its news is read whatever it reports. It stands apart
    // from the stories and filings the news question is put to, which read none of these for it, and takes inserts alone.
    // see: A company that has agreed to be bought out is bought by no order while the deal stands
    const string CreateOrderAgreement = @"
        CREATE TABLE order_agreement (
            ticker        TEXT    NOT NULL,
            accession     TEXT    NOT NULL,
            form          TEXT    NOT NULL,
            items         TEXT,
            published_at  TEXT    NOT NULL,
            title         TEXT    NOT NULL,
            link          TEXT    NOT NULL,
            text_gzip     BLOB    NOT NULL,
            text_sha256   TEXT    NOT NULL,
            characters    INTEGER NOT NULL,
            fetched_at    TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (ticker, accession)
        ) STRICT;

        CREATE TRIGGER order_agreement_takes_inserts_alone_on_change BEFORE UPDATE ON order_agreement
        BEGIN SELECT RAISE(ABORT, 'order_agreement takes inserts alone.'); END;
        CREATE TRIGGER order_agreement_takes_inserts_alone_on_removal BEFORE DELETE ON order_agreement
        BEGIN SELECT RAISE(ABORT, 'order_agreement takes inserts alone.'); END;
    ";

    // What a rule's account of Quality at a fair price or Fundamentals did with an order the rule's own record bought at an open
    // outside the price range the order states, a row each time it moved on: waiting on its second morning, bought in the range,
    // sold since, or ended with nothing bought and why. The stop and the take-profit are the ones its own price placed. It takes
    // inserts alone, and an order's newest row is what its account holds.
    // see: Quality at a fair price and Fundamentals buy only in the range their pages state
    const string CreateRangeFill = @"
        CREATE TABLE range_fill (
            run_id           TEXT    NOT NULL,
            night            TEXT    NOT NULL,
            index_code       TEXT    NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            owner            TEXT    NOT NULL,
            family           TEXT    NOT NULL CHECK (family IN ('quality', 'improving')),
            ticker           TEXT    NOT NULL,
            session_date     TEXT    NOT NULL,
            state            TEXT    NOT NULL CHECK (state IN ('waiting', 'bought', 'sold', 'ended')),
            filled_on        TEXT,
            fill             TEXT,
            stop             TEXT,
            take_profit      TEXT,
            take_profit_from TEXT,
            takes_half       INTEGER NOT NULL CHECK (takes_half IN (0, 1)),
            half_sold_on     TEXT,
            ended_on         TEXT,
            sale             TEXT,
            result           REAL,
            reason           TEXT,
            written_at       TEXT    NOT NULL,
            PRIMARY KEY (index_code, owner, ticker, session_date, night, run_id),
            CHECK ((filled_on IS NULL) = (fill IS NULL)),
            CHECK ((state IN ('bought', 'sold')) = (fill IS NOT NULL)),
            CHECK ((state IN ('sold', 'ended')) = (ended_on IS NOT NULL)),
            CHECK (state <> 'ended' OR reason IS NOT NULL)
        ) STRICT;

        CREATE TRIGGER range_fill_takes_inserts_alone_on_change BEFORE UPDATE ON range_fill
        BEGIN SELECT RAISE(ABORT, 'range_fill takes inserts alone.'); END;
        CREATE TRIGGER range_fill_takes_inserts_alone_on_removal BEFORE DELETE ON range_fill
        BEGIN SELECT RAISE(ABORT, 'range_fill takes inserts alone.'); END;
    ";

    // Where the take-profit an account's own buy placed came from, in the form the books' tables keep it, and, on a row that is no
    // order of the account's, the night of the stopped buy that locked its stock out with the parts its plan sold of it. Such a row is
    // a pick its strategy met while the trade the account missed was still open, worked from stored prices as if it had been placed.
    // see: A stock the news stopped is not picked again by that strategy until the missed trade would have ended
    const string AddAccountFillSources = @"
        ALTER TABLE account_fill ADD COLUMN take_profit_from TEXT;
        ALTER TABLE account_fill ADD COLUMN lost_to TEXT;
        ALTER TABLE account_fill ADD COLUMN parts TEXT;
    ";

    // The third look at a story both looks before it held: what the model answered, the cause where code could not read it, and the
    // version the first two answers were given under where a row carries them from one that sent the same two looks. A version's
    // hash of those two alone stands beside its hash of the whole question; one written before is its own.
    // see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
    const string AddThirdLooks = @"
        ALTER TABLE order_news_pin ADD COLUMN base_sha256 TEXT;
        ALTER TABLE order_story_answer ADD COLUMN third TEXT CHECK (third IS NULL OR second = 'yes');
        ALTER TABLE order_story_answer ADD COLUMN third_cause TEXT;
        ALTER TABLE order_story_answer ADD COLUMN carried_from INTEGER;
    ";

    // What an account did where the news kept it from a buy its strategy's own record made, a row each time it moved on: waiting
    // still, bought on a later morning, sold since, or ended with nothing bought and why. A book's row carries the reshuffle its
    // order was placed again on with that night's close, and the stop and the take-profit its own buy placed. It takes inserts
    // alone, and an order's newest row is what its account holds.
    // see: Each strategy runs on paper without the news check beside its account
    const string CreateAccountFill = @"
        CREATE TABLE account_fill (
            run_id        TEXT    NOT NULL,
            night         TEXT    NOT NULL,
            index_code    TEXT    NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            owner         TEXT    NOT NULL,
            family        TEXT    NOT NULL,
            ticker        TEXT    NOT NULL,
            session_date  TEXT    NOT NULL,
            state         TEXT    NOT NULL CHECK (state IN ('waiting', 'bought', 'sold', 'ended')),
            first_held    TEXT    NOT NULL,
            last_held     TEXT    NOT NULL,
            placed_on     TEXT,
            placed_close  TEXT,
            filled_on     TEXT,
            fill          TEXT,
            stop          TEXT,
            take_profit   TEXT,
            takes_half    INTEGER NOT NULL CHECK (takes_half IN (0, 1)),
            half_sold_on  TEXT,
            ended_on      TEXT,
            sale          TEXT,
            result        REAL,
            reason        TEXT,
            written_at    TEXT    NOT NULL,
            PRIMARY KEY (index_code, owner, ticker, session_date, night, run_id),
            CHECK ((placed_on IS NULL) = (placed_close IS NULL)),
            CHECK ((filled_on IS NULL) = (fill IS NULL)),
            CHECK ((state IN ('bought', 'sold')) = (fill IS NOT NULL)),
            CHECK ((state IN ('sold', 'ended')) = (ended_on IS NOT NULL)),
            CHECK (state <> 'ended' OR reason IS NOT NULL)
        ) STRICT;

        CREATE TRIGGER account_fill_takes_inserts_alone_on_change BEFORE UPDATE ON account_fill
        BEGIN SELECT RAISE(ABORT, 'account_fill takes inserts alone.'); END;
        CREATE TRIGGER account_fill_takes_inserts_alone_on_removal BEFORE DELETE ON account_fill
        BEGIN SELECT RAISE(ABORT, 'account_fill takes inserts alone.'); END;
    ";

    // The read before a buy, in five tables that take inserts alone: the versions its one question is asked under, a row a version
    // written by hand; each fetch of a stock's news and filings with the days it covered and why either could not be read; every
    // story and filing fetched, whole, with whether it was put to the model, only listed, dropped and why, or a copy of another;
    // the model's two answers to each, a row a run that asked, the cause where code could not read one; and each order's answer
    // each time it was read, with every reason it does not buy and everything its line says.
    // see: Every story and filing read before a buy is kept for good
    // see: A pinned local model answers one fixed question about each story before a buy, and code decides the order
    // see: An order buys only on a morning its news and filings and next results were read and nothing stops it
    const string CreateOrderNews = @"
        CREATE TABLE order_news_pin (
            id                INTEGER PRIMARY KEY,
            model             TEXT    NOT NULL,
            model_file        TEXT    NOT NULL,
            sha256            TEXT    NOT NULL,
            size              INTEGER NOT NULL,
            modified          TEXT    NOT NULL,
            runtime_name      TEXT    NOT NULL,
            runtime_version   TEXT    NOT NULL,
            question_version  INTEGER NOT NULL,
            question_sha256   TEXT    NOT NULL,
            temperature       REAL    NOT NULL,
            seed              INTEGER NOT NULL,
            answer_tokens     INTEGER NOT NULL,
            context           INTEGER NOT NULL,
            written_at        TEXT    NOT NULL,
            run_id            TEXT    NOT NULL
        ) STRICT;

        CREATE TABLE order_news_read (
            run_id         TEXT    NOT NULL,
            ticker         TEXT    NOT NULL,
            from_day       TEXT    NOT NULL,
            through        TEXT    NOT NULL,
            stories        INTEGER NOT NULL,
            news_cause     TEXT,
            cik            TEXT,
            filings        INTEGER NOT NULL,
            filings_cause  TEXT,
            read_at        TEXT    NOT NULL,
            PRIMARY KEY (run_id, ticker, from_day)
        ) STRICT;

        CREATE TABLE order_story (
            ticker        TEXT    NOT NULL,
            story_id      TEXT    NOT NULL,
            source        TEXT    NOT NULL CHECK (source IN ('news', 'filing')),
            published_at  TEXT    NOT NULL,
            title         TEXT    NOT NULL,
            link          TEXT,
            site          TEXT    NOT NULL,
            form          TEXT,
            items         TEXT,
            state         TEXT    NOT NULL CHECK (state IN ('asked', 'listed', 'dropped', 'copy')),
            why           TEXT,
            copy_of       TEXT,
            text_gzip     BLOB,
            text_sha256   TEXT,
            characters    INTEGER,
            fetched_at    TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (ticker, story_id),
            CHECK ((source = 'filing') = (form IS NOT NULL)),
            CHECK ((state = 'dropped') = (why IS NOT NULL)),
            CHECK ((state = 'copy') = (copy_of IS NOT NULL)),
            CHECK ((state = 'listed') = (text_gzip IS NULL)),
            CHECK ((text_gzip IS NULL) = (text_sha256 IS NULL)),
            CHECK ((text_gzip IS NULL) = (characters IS NULL))
        ) STRICT;

        CREATE TABLE order_story_answer (
            ticker         TEXT    NOT NULL,
            story_id       TEXT    NOT NULL,
            pin            INTEGER NOT NULL,
            run_id         TEXT    NOT NULL,
            answer         TEXT    CHECK (answer IN ('yes', 'no', 'cannot tell')),
            kind           TEXT,
            sentence       INTEGER,
            words          TEXT,
            cause          TEXT,
            second         TEXT    CHECK (second IN ('yes', 'no', 'cannot tell')),
            second_cause   TEXT,
            sentences      INTEGER NOT NULL,
            whole          INTEGER NOT NULL CHECK (whole IN (0, 1)),
            prompt_tokens  INTEGER,
            seconds        REAL    NOT NULL,
            asked_at       TEXT    NOT NULL,
            PRIMARY KEY (ticker, story_id, pin, run_id),
            CHECK (answer IS NOT NULL OR cause IS NOT NULL),
            CHECK (second IS NULL OR answer = 'yes')
        ) STRICT;

        CREATE TABLE order_news (
            session_date  TEXT    NOT NULL,
            slot          TEXT    NOT NULL CHECK (slot IN ('08:30', '10:00', '15:00', '16:30', 'hand', 'trade')),
            index_code    TEXT    NOT NULL,
            who           TEXT    NOT NULL,
            ticker        TEXT    NOT NULL,
            listed        TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            family        TEXT,
            last_day      TEXT    NOT NULL,
            price         TEXT,
            stops         INTEGER NOT NULL CHECK (stops IN (0, 1)),
            binds         INTEGER NOT NULL CHECK (binds IN (0, 1)),
            state         TEXT    NOT NULL CHECK (state IN ('clear', 'held', 'shown')),
            reasons       TEXT    NOT NULL,
            detail        TEXT    NOT NULL,
            pin           INTEGER,
            read_at       TEXT    NOT NULL,
            PRIMARY KEY (session_date, slot, index_code, who, ticker, listed, run_id),
            CHECK ((state = 'clear') = (reasons = '')),
            CHECK (state <> 'held' OR stops = 1),
            CHECK (binds = 0 OR slot IN ('08:30', '10:00', '15:00', '16:30'))
        ) STRICT;

        CREATE TRIGGER order_news_pin_takes_inserts_alone_on_change BEFORE UPDATE ON order_news_pin
        BEGIN SELECT RAISE(ABORT, 'order_news_pin takes inserts alone.'); END;
        CREATE TRIGGER order_news_pin_takes_inserts_alone_on_removal BEFORE DELETE ON order_news_pin
        BEGIN SELECT RAISE(ABORT, 'order_news_pin takes inserts alone.'); END;
        CREATE TRIGGER order_news_read_takes_inserts_alone_on_change BEFORE UPDATE ON order_news_read
        BEGIN SELECT RAISE(ABORT, 'order_news_read takes inserts alone.'); END;
        CREATE TRIGGER order_news_read_takes_inserts_alone_on_removal BEFORE DELETE ON order_news_read
        BEGIN SELECT RAISE(ABORT, 'order_news_read takes inserts alone.'); END;
        CREATE TRIGGER order_story_takes_inserts_alone_on_change BEFORE UPDATE ON order_story
        BEGIN SELECT RAISE(ABORT, 'order_story takes inserts alone.'); END;
        CREATE TRIGGER order_story_takes_inserts_alone_on_removal BEFORE DELETE ON order_story
        BEGIN SELECT RAISE(ABORT, 'order_story takes inserts alone.'); END;
        CREATE TRIGGER order_story_answer_takes_inserts_alone_on_change BEFORE UPDATE ON order_story_answer
        BEGIN SELECT RAISE(ABORT, 'order_story_answer takes inserts alone.'); END;
        CREATE TRIGGER order_story_answer_takes_inserts_alone_on_removal BEFORE DELETE ON order_story_answer
        BEGIN SELECT RAISE(ABORT, 'order_story_answer takes inserts alone.'); END;
        CREATE TRIGGER order_news_takes_inserts_alone_on_change BEFORE UPDATE ON order_news
        BEGIN SELECT RAISE(ABORT, 'order_news takes inserts alone.'); END;
        CREATE TRIGGER order_news_takes_inserts_alone_on_removal BEFORE DELETE ON order_news
        BEGIN SELECT RAISE(ABORT, 'order_news takes inserts alone.'); END;
    ";

    // Which telling of its trade an account is, in the table's key: a trade told from facts that named the day of its buy as its
    // largest day is told once more, and the first stands as it was written. Every row the table held is its trade's first.
    // see: An account whose facts named the day of the buy as the largest day is written once more and stands beside the first
    const string TradeStoryTakesASecond = @"
        CREATE TABLE trade_story_rebuilt (
            index_code  TEXT    NOT NULL,
            who         TEXT    NOT NULL,
            ticker      TEXT    NOT NULL,
            listed      TEXT    NOT NULL,
            telling     INTEGER NOT NULL CHECK (telling IN (1, 2)),
            bought_on   TEXT    NOT NULL,
            sold_on     TEXT    NOT NULL,
            facts       TEXT    NOT NULL,
            outcome     TEXT    NOT NULL CHECK (outcome IN ('written', 'not-written')),
            cause       TEXT,
            words       TEXT,
            answer      TEXT,
            tries       INTEGER NOT NULL,
            pin         INTEGER NOT NULL,
            version     TEXT    NOT NULL,
            model       TEXT    NOT NULL,
            seconds     REAL,
            written_at  TEXT    NOT NULL,
            run_id      TEXT    NOT NULL,
            PRIMARY KEY (index_code, who, ticker, listed, telling),
            CHECK ((outcome = 'written') = (words IS NOT NULL)),
            CHECK ((outcome = 'written') = (cause IS NULL))
        ) STRICT;

        INSERT INTO trade_story_rebuilt (index_code, who, ticker, listed, telling, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id)
        SELECT index_code, who, ticker, listed, 1, bought_on, sold_on, facts, outcome, cause, words, answer, tries, pin, version, model, seconds, written_at, run_id
        FROM trade_story ORDER BY rowid;

        DROP TABLE trade_story;
        ALTER TABLE trade_story_rebuilt RENAME TO trade_story;

        CREATE TRIGGER trade_story_takes_inserts_alone_on_change BEFORE UPDATE ON trade_story
        BEGIN SELECT RAISE(ABORT, 'trade_story takes inserts alone.'); END;
        CREATE TRIGGER trade_story_takes_inserts_alone_on_removal BEFORE DELETE ON trade_story
        BEGIN SELECT RAISE(ABORT, 'trade_story takes inserts alone.'); END;
    ";

    // What each line of a sums run was worked from, through the last session it was worked over, and the run that worked its
    // figures. One row a run and line, inserted by the verdict sums alone in its run's one transaction and never changed.
    // see: The verdict sums store beside each figure what it was worked from, and a later run reuses each one whose inputs stand
    const string CreateVerdictBases = @"
        CREATE TABLE verdict_basis (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            half        TEXT NOT NULL,
            through     TEXT,
            basis       TEXT NOT NULL,
            worked_run  TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, half)
        ) STRICT;

        CREATE TRIGGER verdict_basis_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_basis
        BEGIN SELECT RAISE(ABORT, 'verdict_basis takes inserts alone.'); END;
        CREATE TRIGGER verdict_basis_takes_inserts_alone_on_removal BEFORE DELETE ON verdict_basis
        BEGIN SELECT RAISE(ABORT, 'verdict_basis takes inserts alone.'); END;
    ";

    // A finished trade's account in words: the numbered facts code handed the local model, the words every sentence of which was
    // held to them, or the cause its last try was refused for. One row a trade, inserted once by the story writer alone and never
    // changed, so a trade told once is never asked again.
    // see: A finished trade's account is written by the local model from figures code supplies
    const string CreateTradeStories = @"
        CREATE TABLE trade_story (
            index_code  TEXT    NOT NULL,
            who         TEXT    NOT NULL,
            ticker      TEXT    NOT NULL,
            listed      TEXT    NOT NULL,
            bought_on   TEXT    NOT NULL,
            sold_on     TEXT    NOT NULL,
            facts       TEXT    NOT NULL,
            outcome     TEXT    NOT NULL CHECK (outcome IN ('written', 'not-written')),
            cause       TEXT,
            words       TEXT,
            answer      TEXT,
            tries       INTEGER NOT NULL,
            pin         INTEGER NOT NULL,
            version     TEXT    NOT NULL,
            model       TEXT    NOT NULL,
            seconds     REAL,
            written_at  TEXT    NOT NULL,
            run_id      TEXT    NOT NULL,
            PRIMARY KEY (index_code, who, ticker, listed),
            CHECK ((outcome = 'written') = (words IS NOT NULL)),
            CHECK ((outcome = 'written') = (cause IS NULL))
        ) STRICT;

        CREATE TRIGGER trade_story_takes_inserts_alone_on_change BEFORE UPDATE ON trade_story
        BEGIN SELECT RAISE(ABORT, 'trade_story takes inserts alone.'); END;
        CREATE TRIGGER trade_story_takes_inserts_alone_on_removal BEFORE DELETE ON trade_story
        BEGIN SELECT RAISE(ABORT, 'trade_story takes inserts alone.'); END;
    ";

    // Each way a stop and a trailing price sell, beside today's: each half of each live rule's long test and the AI stock picker's
    // own ended trades at every setting, as the sums run walked them; the two versions of each account, each entered once; and each
    // version's trades and its account's, each stored once ended. No row of any is updated or deleted, the triggers refusing both.
    // see: Stops and a trailing stop selling during the day are tested on the long history and on paper, and no account sells by them before the run of 6 Feb 2027
    const string CreateStops = @"
        CREATE TABLE stop_day (
            run_id         TEXT NOT NULL,
            index_code     TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family         TEXT NOT NULL,
            half           TEXT NOT NULL CHECK (half IN ('long', 'recent')),
            setting        INTEGER NOT NULL CHECK (setting >= 0),
            trail          TEXT NOT NULL,
            begins         TEXT NOT NULL CHECK (begins IN ('the buy', 'one risk up')),
            sells          TEXT NOT NULL CHECK (sells IN ('today', 'next open', 'day')),
            takes          TEXT NOT NULL CHECK (takes IN ('close', 'day')),
            counted        INTEGER NOT NULL CHECK (counted >= 0),
            edge           REAL,
            in_the_day     INTEGER NOT NULL CHECK (in_the_day >= 0),
            held_both      INTEGER NOT NULL CHECK (held_both >= 0),
            read_as_calm   INTEGER NOT NULL CHECK (read_as_calm >= 0),
            left_out       INTEGER CHECK (left_out >= 0),
            unread         INTEGER NOT NULL CHECK (unread >= 0),
            calm_sessions  INTEGER NOT NULL CHECK (calm_sessions >= 0),
            no_beta        INTEGER NOT NULL CHECK (no_beta >= 0),
            PRIMARY KEY (run_id, index_code, family, half, setting)
        ) STRICT;

        CREATE TRIGGER stop_day_takes_inserts_alone_on_change BEFORE UPDATE ON stop_day
        BEGIN SELECT RAISE(ABORT, 'stop_day takes inserts alone.'); END;

        CREATE TRIGGER stop_day_takes_inserts_alone_on_delete BEFORE DELETE ON stop_day
        BEGIN SELECT RAISE(ABORT, 'stop_day takes inserts alone.'); END;

        CREATE TABLE stop_variant (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            account      TEXT NOT NULL,
            kind         TEXT NOT NULL CHECK (kind IN ('stop', 'chosen')),
            trail        TEXT NOT NULL,
            begins       TEXT NOT NULL CHECK (begins IN ('the buy', 'one risk up')),
            sells        TEXT NOT NULL CHECK (sells IN ('today', 'next open', 'day')),
            takes        TEXT NOT NULL CHECK (takes IN ('close', 'day')),
            starts       TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            UNIQUE (index_code, account, kind)
        ) STRICT;

        CREATE TRIGGER stop_variant_takes_inserts_alone_on_change BEFORE UPDATE ON stop_variant
        BEGIN SELECT RAISE(ABORT, 'stop_variant takes inserts alone.'); END;

        CREATE TRIGGER stop_variant_takes_inserts_alone_on_delete BEFORE DELETE ON stop_variant
        BEGIN SELECT RAISE(ABORT, 'stop_variant takes inserts alone.'); END;

        CREATE TABLE stop_trade (
            variant_id   INTEGER NOT NULL REFERENCES stop_variant (id),
            ticker       TEXT NOT NULL,
            listed       TEXT NOT NULL,
            side         TEXT NOT NULL CHECK (side IN ('version', 'account')),
            bought       TEXT NOT NULL,
            buy          TEXT NOT NULL,
            ended_on     TEXT NOT NULL,
            sold_on      TEXT NOT NULL,
            sale         TEXT NOT NULL,
            result       REAL NOT NULL,
            ended_by     TEXT NOT NULL,
            in_the_day   INTEGER NOT NULL CHECK (in_the_day IN (0, 1)),
            held_both    INTEGER NOT NULL CHECK (held_both IN (0, 1)),
            run_id       TEXT NOT NULL,
            PRIMARY KEY (variant_id, ticker, listed, side)
        ) STRICT;

        CREATE TRIGGER stop_trade_takes_inserts_alone_on_change BEFORE UPDATE ON stop_trade
        BEGIN SELECT RAISE(ABORT, 'stop_trade takes inserts alone.'); END;

        CREATE TRIGGER stop_trade_takes_inserts_alone_on_delete BEFORE DELETE ON stop_trade
        BEGIN SELECT RAISE(ABORT, 'stop_trade takes inserts alone.'); END;";

    // Selling at the take-profit during the day, beside selling after a close: each half of each live rule's long test at each
    // take-profit level, as the sums run walked it; the paper variants, one an account, each entered once; each variant's trades
    // and its live account's, each stored once ended; and the operator's word at the monthly run that decides it. No row of any is
    // updated or deleted, the triggers refusing both.
    // see: A take-profit during the day fills at its price or at an open past it, and a day holding both the stop and the take-profit counts as the stop
    // see: Each live account has a paper variant selling at the take-profit during the day, kept apart from the register and entered once
    const string CreateTakeProfitDay = @"
        CREATE TABLE take_profit_day (
            run_id       TEXT NOT NULL,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT NOT NULL,
            half         TEXT NOT NULL CHECK (half IN ('long', 'recent')),
            level        INTEGER NOT NULL CHECK (level >= 0),
            multiple     REAL,
            counted      INTEGER NOT NULL CHECK (counted >= 0),
            close_edge   REAL,
            day_edge     REAL,
            in_the_day   INTEGER NOT NULL CHECK (in_the_day >= 0),
            held_both    INTEGER NOT NULL CHECK (held_both >= 0),
            left_out     INTEGER CHECK (left_out >= 0),
            unread       INTEGER NOT NULL CHECK (unread >= 0),
            PRIMARY KEY (run_id, index_code, family, half, level)
        ) STRICT;

        CREATE TRIGGER take_profit_day_takes_inserts_alone_on_change BEFORE UPDATE ON take_profit_day
        BEGIN SELECT RAISE(ABORT, 'take_profit_day takes inserts alone.'); END;

        CREATE TRIGGER take_profit_day_takes_inserts_alone_on_delete BEFORE DELETE ON take_profit_day
        BEGIN SELECT RAISE(ABORT, 'take_profit_day takes inserts alone.'); END;

        CREATE TABLE take_profit_variant (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            account      TEXT NOT NULL,
            starts       TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            UNIQUE (index_code, account)
        ) STRICT;

        CREATE TRIGGER take_profit_variant_takes_inserts_alone_on_change BEFORE UPDATE ON take_profit_variant
        BEGIN SELECT RAISE(ABORT, 'take_profit_variant takes inserts alone.'); END;

        CREATE TRIGGER take_profit_variant_takes_inserts_alone_on_delete BEFORE DELETE ON take_profit_variant
        BEGIN SELECT RAISE(ABORT, 'take_profit_variant takes inserts alone.'); END;

        CREATE TABLE take_profit_trade (
            variant_id   INTEGER NOT NULL REFERENCES take_profit_variant (id),
            ticker       TEXT NOT NULL,
            listed       TEXT NOT NULL,
            side         TEXT NOT NULL CHECK (side IN ('day', 'close')),
            bought       TEXT NOT NULL,
            buy          TEXT NOT NULL,
            ended_on     TEXT NOT NULL,
            sold_on      TEXT NOT NULL,
            sale         TEXT NOT NULL,
            result       REAL NOT NULL,
            ended_by     TEXT NOT NULL,
            in_the_day   INTEGER NOT NULL CHECK (in_the_day IN (0, 1)),
            held_both    INTEGER NOT NULL CHECK (held_both IN (0, 1)),
            run_id       TEXT NOT NULL,
            PRIMARY KEY (variant_id, ticker, listed, side)
        ) STRICT;

        CREATE TRIGGER take_profit_trade_takes_inserts_alone_on_change BEFORE UPDATE ON take_profit_trade
        BEGIN SELECT RAISE(ABORT, 'take_profit_trade takes inserts alone.'); END;

        CREATE TRIGGER take_profit_trade_takes_inserts_alone_on_delete BEFORE DELETE ON take_profit_trade
        BEGIN SELECT RAISE(ABORT, 'take_profit_trade takes inserts alone.'); END;

        CREATE TABLE take_profit_decision (
            id           INTEGER PRIMARY KEY,
            press        TEXT NOT NULL CHECK (press IN ('day', 'close')),
            pressed_at   TEXT NOT NULL
        ) STRICT;

        CREATE TRIGGER take_profit_decision_takes_inserts_alone_on_change BEFORE UPDATE ON take_profit_decision
        BEGIN SELECT RAISE(ABORT, 'take_profit_decision takes inserts alone.'); END;

        CREATE TRIGGER take_profit_decision_takes_inserts_alone_on_delete BEFORE DELETE ON take_profit_decision
        BEGIN SELECT RAISE(ABORT, 'take_profit_decision takes inserts alone.'); END;";

    // How many trades each side of a stored test left out, on the proposals' tests, the registered rules' tests and the long
    // history's searches, and on the tests across the indices each index's own, as its rules' tests stored them. A row kept
    // before the columns holds none, which says its walks read no such gate. The tables' triggers stand and no row moves.
    // see: The tester leaves out every trade the paper accounts would refuse, in the rule and the change alike
    const string AddLeftOutCounts = @"
        ALTER TABLE loop_proposal ADD COLUMN rule_left_out INTEGER;
        ALTER TABLE loop_proposal ADD COLUMN change_left_out INTEGER;
        ALTER TABLE loop_rule ADD COLUMN rule_left_out INTEGER;
        ALTER TABLE loop_rule ADD COLUMN change_left_out INTEGER;
        ALTER TABLE long_search ADD COLUMN rule_left_out INTEGER;
        ALTER TABLE long_search ADD COLUMN change_left_out INTEGER;
        ALTER TABLE loop_pooled ADD COLUMN left_out TEXT;";

    // What a kept site sweep reached: the main pages the work after the night sweeps, or every page. A row kept before the column
    // reads every page, which is what each sweep before it drew of its newest night. The table's triggers stand and no row moves.
    // see: The sweep after each night draws the main pages alone and the sweep of every page on Sunday, each kept and shown as its own
    const string AddSweepReach = @"
        ALTER TABLE site_sweep ADD COLUMN reach TEXT NOT NULL DEFAULT 'every page' CHECK (reach IN ('main pages', 'every page'));";

    // Every plan's and trade's state on each index as the night's order changes worked it, sized on the account settings it was
    // worked on: one row a plan in the order the one function answered them, each with its state, its levels, its account, its
    // revision and the words every page draws. A run after the picks writes the night again under a run of its own; a reader
    // reads the newest run of the newest night at or before its day. Inserts alone.
    // see: Every plan's state is stored by the night, and every page reads it from that record alone
    const string CreatePlanState = @"
        CREATE TABLE plan_state (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            account_size  TEXT NOT NULL,
            risk_percent  TEXT NOT NULL,
            position_cap  TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            place         INTEGER NOT NULL,
            who           TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            listed        TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('waiting', 'bought', 'not-bought', 'sold', 'expired', 'cancelled')),
            family        TEXT,
            price         TEXT,
            ranged        INTEGER NOT NULL CHECK (ranged IN (0, 1)),
            last_day      TEXT,
            on_day        TEXT,
            bought_on     TEXT,
            paid          TEXT,
            shares        INTEGER,
            sold_at       TEXT,
            reason        TEXT,
            raw_reason    TEXT,
            untaken       TEXT,
            bought_again  INTEGER NOT NULL CHECK (bought_again IN (0, 1)),
            revision      TEXT,
            replaced      INTEGER NOT NULL CHECK (replaced IN (0, 1)),
            close_stop    TEXT,
            stop          TEXT,
            take_profit   TEXT,
            money         TEXT,
            words         TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, account_size, risk_percent, position_cap, index_code, place)
        ) STRICT;

        CREATE INDEX plan_state_by_session ON plan_state (session_date, index_code, run_id);

        CREATE TRIGGER plan_state_takes_inserts_alone_on_change BEFORE UPDATE ON plan_state
        BEGIN SELECT RAISE(ABORT, 'plan_state takes inserts alone.'); END;
        CREATE TRIGGER plan_state_takes_inserts_alone_on_removal BEFORE DELETE ON plan_state
        BEGIN SELECT RAISE(ABORT, 'plan_state takes inserts alone.'); END;";

    // A live account's picks stand beside each half's: the AI stock picker's accounts walk their picks as their page walks
    // them, so verdict_trade takes the live line's rows as well. SQLite changes a check only by a rebuild, so the table is
    // made again with every row copied across before the old one is dropped, and its two triggers made again on it.
    // see: The AI stock picker's accounts are summed as their page walks them, each pick against the same plan on every member and its sector
    const string VerdictTradeTakesLivePicks = @"
        CREATE TABLE verdict_trade_rebuilt (
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family        TEXT NOT NULL,
            half          TEXT NOT NULL CHECK (half IN ('long', 'recent', 'live')),
            ordinal       INTEGER NOT NULL CHECK (ordinal >= 0),
            ticker        TEXT NOT NULL,
            listed        TEXT NOT NULL,
            bought        TEXT,
            sold          TEXT,
            result        REAL,
            benchmark     REAL,
            edge          REAL,
            buy           TEXT,
            stop          TEXT,
            sale          TEXT,
            share_count   INTEGER NOT NULL CHECK (share_count >= 0),
            taken         TEXT NOT NULL CHECK (taken IN ('taken', 'no cash', 'skipped', 'no trade')),
            why           TEXT,
            beta          REAL,
            after_beta    REAL,
            sector        TEXT,
            sector_others INTEGER CHECK (sector_others >= 0),
            sector_mean   REAL,
            every_mean    REAL,
            move          REAL,
            middle_move   REAL,
            beat          INTEGER CHECK (beat IN (0, 1)),
            PRIMARY KEY (run_id, index_code, family, half, ordinal)
        ) STRICT;

        INSERT INTO verdict_trade_rebuilt (
            run_id, index_code, family, half, ordinal, ticker, listed, bought, sold, result, benchmark, edge, buy, stop, sale,
            share_count, taken, why, beta, after_beta, sector, sector_others, sector_mean, every_mean, move, middle_move, beat)
        SELECT
            run_id, index_code, family, half, ordinal, ticker, listed, bought, sold, result, benchmark, edge, buy, stop, sale,
            share_count, taken, why, beta, after_beta, sector, sector_others, sector_mean, every_mean, move, middle_move, beat
        FROM verdict_trade;

        DROP TABLE verdict_trade;

        ALTER TABLE verdict_trade_rebuilt RENAME TO verdict_trade;

        CREATE TRIGGER verdict_trade_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_trade
        BEGIN SELECT RAISE(ABORT, 'verdict_trade takes inserts alone.'); END;

        CREATE TRIGGER verdict_trade_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_trade
        BEGIN SELECT RAISE(ABORT, 'verdict_trade takes inserts alone.'); END;";

    // Each live rule's revisions on its index under the sums run that wrote them: the sessions each ran, what changed going into
    // it and why with where the reason came from, what the next changed, its trades and their result, and whether the change
    // altered a trade, read by walking the revision before over its nights. No row is updated or deleted, the triggers refusing
    // both.
    // see: A revision changed no trade where the revision before it lists the same trades over its sessions
    // see: A revision's reason is a committed line citing the decision, entry or approval it came from
    const string CreateVerdictRevision = @"
        CREATE TABLE verdict_revision (
            run_id         TEXT NOT NULL,
            index_code     TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family         TEXT NOT NULL,
            number         INTEGER NOT NULL CHECK (number > 0),
            first_session  TEXT NOT NULL,
            last_session   TEXT,
            changed        TEXT NOT NULL,
            why            TEXT NOT NULL,
            why_from       TEXT,
            next_changed   TEXT,
            trades         INTEGER NOT NULL CHECK (trades >= 0),
            closed         INTEGER NOT NULL CHECK (closed >= 0),
            result         REAL,
            edge           REAL,
            altered        TEXT NOT NULL CHECK (altered IN ('first', 'code', 'same', 'differs', 'not walked')),
            walked         INTEGER CHECK (walked >= 0),
            differing      INTEGER CHECK (differing >= 0),
            altered_words  TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, number)
        ) STRICT;

        CREATE TRIGGER verdict_revision_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_revision
        BEGIN SELECT RAISE(ABORT, 'verdict_revision takes inserts alone.'); END;

        CREATE TRIGGER verdict_revision_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_revision
        BEGIN SELECT RAISE(ABORT, 'verdict_revision takes inserts alone.'); END;";

    // Each pick's move from its night's close to the close of the session it ended, the middle of every other member's over
    // the same closes and whether it rose more, and each half's count read, count that beat it and share, null on every row
    // written before.
    // see: Picking against trading counts the picks that rose more than the index's middle stock over the days held
    const string AddVerdictPicking = @"
        ALTER TABLE verdict_trade ADD COLUMN move REAL;
        ALTER TABLE verdict_trade ADD COLUMN middle_move REAL;
        ALTER TABLE verdict_trade ADD COLUMN beat INTEGER CHECK (beat IN (0, 1));
        ALTER TABLE verdict_account ADD COLUMN picking_picks INTEGER CHECK (picking_picks >= 0);
        ALTER TABLE verdict_account ADD COLUMN picking_beat INTEGER CHECK (picking_beat >= 0);
        ALTER TABLE verdict_account ADD COLUMN picking_share REAL;";

    // Each pick's sector on its night, how many other members of it held a result, their mean and every member's under the
    // same plan, and each half's same-sector line with its lone picks and those with no sector counted, or why it has none,
    // null on every row written before.
    // see: The same-sector comparison buys the same plan on the index's other stocks of the pick's sector that night
    const string AddVerdictSector = @"
        ALTER TABLE verdict_trade ADD COLUMN sector TEXT;
        ALTER TABLE verdict_trade ADD COLUMN sector_others INTEGER CHECK (sector_others >= 0);
        ALTER TABLE verdict_trade ADD COLUMN sector_mean REAL;
        ALTER TABLE verdict_trade ADD COLUMN every_mean REAL;
        ALTER TABLE verdict_account ADD COLUMN sector_picks INTEGER CHECK (sector_picks >= 0);
        ALTER TABLE verdict_account ADD COLUMN sector_lone INTEGER CHECK (sector_lone >= 0);
        ALTER TABLE verdict_account ADD COLUMN no_sector INTEGER CHECK (no_sector >= 0);
        ALTER TABLE verdict_account ADD COLUMN sector_edge REAL;
        ALTER TABLE verdict_account ADD COLUMN every_edge REAL;
        ALTER TABLE verdict_account ADD COLUMN sector_why TEXT;";

    // Each pick's beta on its night and its result after beta, and each half's means over its closed picks with how many hold a
    // reading and how many hold none, null on every row written before.
    // see: A pick's beta is its ledger reading on its night, and its result after beta takes its fund's move times that beta
    const string AddVerdictBeta = @"
        ALTER TABLE verdict_trade ADD COLUMN beta REAL;
        ALTER TABLE verdict_trade ADD COLUMN after_beta REAL;
        ALTER TABLE verdict_account ADD COLUMN beta REAL;
        ALTER TABLE verdict_account ADD COLUMN beta_picks INTEGER CHECK (beta_picks >= 0);
        ALTER TABLE verdict_account ADD COLUMN no_beta INTEGER CHECK (no_beta >= 0);
        ALTER TABLE verdict_account ADD COLUMN after_beta REAL;
        ALTER TABLE verdict_account ADD COLUMN after_beta_picks INTEGER CHECK (after_beta_picks >= 0);";

    // Each half's record a year at a time and split by its index against its 200-day average on each pick's night, every row
    // standing under the sums run that wrote it. No row is updated or deleted, each table's triggers refusing both.
    // see: Each rule's record is drawn a year at a time and split by its index against its 200-day average on the night
    const string CreateVerdictSplits = @"
        CREATE TABLE verdict_year (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family      TEXT NOT NULL,
            half        TEXT NOT NULL CHECK (half IN ('long', 'recent')),
            year        INTEGER NOT NULL,
            picks       INTEGER NOT NULL CHECK (picks > 0),
            edge        REAL,
            call        TEXT CHECK (call IN ('better', 'worse', 'even')),
            complete    INTEGER NOT NULL CHECK (complete IN (0, 1)),
            PRIMARY KEY (run_id, index_code, family, half, year)
        ) STRICT;

        CREATE TRIGGER verdict_year_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_year
        BEGIN SELECT RAISE(ABORT, 'verdict_year takes inserts alone.'); END;

        CREATE TRIGGER verdict_year_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_year
        BEGIN SELECT RAISE(ABORT, 'verdict_year takes inserts alone.'); END;

        CREATE TABLE verdict_market (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family      TEXT NOT NULL,
            half        TEXT NOT NULL CHECK (half IN ('long', 'recent')),
            side        TEXT NOT NULL CHECK (side IN ('above', 'below', 'no average')),
            series      TEXT NOT NULL,
            picks       INTEGER NOT NULL CHECK (picks >= 0),
            edge        REAL,
            PRIMARY KEY (run_id, index_code, family, half, side)
        ) STRICT;

        CREATE TRIGGER verdict_market_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_market
        BEGIN SELECT RAISE(ABORT, 'verdict_market takes inserts alone.'); END;

        CREATE TRIGGER verdict_market_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_market
        BEGIN SELECT RAISE(ABORT, 'verdict_market takes inserts alone.'); END;";

    // The verdict sums: each session's 3-month Treasury bill, and each run's figures, picks and weeks for each rule's half or live
    // account, every row standing under the run that wrote it. No row is updated or deleted, each table's triggers refusing both.
    // see: The verdict sums run after each monthly run alone as a job of their own, and store every figure the pages draw
    // see: Treasury bills are the three-month par yield the Treasury publishes, read a year a request into a table of their own
    const string CreateVerdictSums = @"
        CREATE TABLE treasury_bill (
            session_date  TEXT NOT NULL,
            three_month   REAL NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (session_date)
        ) STRICT;

        CREATE TRIGGER treasury_bill_takes_inserts_alone_on_change BEFORE UPDATE ON treasury_bill
        BEGIN SELECT RAISE(ABORT, 'treasury_bill takes inserts alone.'); END;

        CREATE TRIGGER treasury_bill_takes_inserts_alone_on_delete BEFORE DELETE ON treasury_bill
        BEGIN SELECT RAISE(ABORT, 'treasury_bill takes inserts alone.'); END;

        CREATE TABLE verdict_account (
            run_id           TEXT NOT NULL,
            index_code       TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family           TEXT NOT NULL,
            half             TEXT NOT NULL CHECK (half IN ('long', 'recent', 'live')),
            state            TEXT NOT NULL CHECK (state IN ('walked', 'rebuilding', 'not walked')),
            why              TEXT,
            first_session    TEXT,
            last_session     TEXT,
            picks            INTEGER NOT NULL CHECK (picks >= 0),
            counted          INTEGER NOT NULL CHECK (counted >= 0),
            record_edge      REAL,
            taken            INTEGER NOT NULL CHECK (taken >= 0),
            no_cash          INTEGER NOT NULL CHECK (no_cash >= 0),
            skipped          INTEGER NOT NULL CHECK (skipped >= 0),
            no_trade         INTEGER NOT NULL CHECK (no_trade >= 0),
            weeks            INTEGER NOT NULL CHECK (weeks >= 0),
            start_value      TEXT NOT NULL,
            end_value        TEXT,
            sharpe           REAL,
            fall             REAL,
            fall_high        TEXT,
            fall_low         TEXT,
            fall_back        TEXT,
            fall_weeks       INTEGER,
            fund             TEXT NOT NULL,
            fund_end_value   TEXT,
            fund_sharpe      REAL,
            fund_fall        REAL,
            fund_fall_high   TEXT,
            fund_fall_low    TEXT,
            fund_fall_back   TEXT,
            fund_fall_weeks  INTEGER,
            worked_at        TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, half)
        ) STRICT;

        CREATE TRIGGER verdict_account_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_account
        BEGIN SELECT RAISE(ABORT, 'verdict_account takes inserts alone.'); END;

        CREATE TRIGGER verdict_account_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_account
        BEGIN SELECT RAISE(ABORT, 'verdict_account takes inserts alone.'); END;

        CREATE TABLE verdict_trade (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family      TEXT NOT NULL,
            half        TEXT NOT NULL CHECK (half IN ('long', 'recent')),
            ordinal     INTEGER NOT NULL CHECK (ordinal >= 0),
            ticker      TEXT NOT NULL,
            listed      TEXT NOT NULL,
            bought      TEXT,
            sold        TEXT,
            result      REAL,
            benchmark   REAL,
            edge        REAL,
            buy         TEXT,
            stop        TEXT,
            sale        TEXT,
            share_count INTEGER NOT NULL CHECK (share_count >= 0),
            taken       TEXT NOT NULL CHECK (taken IN ('taken', 'no cash', 'skipped', 'no trade')),
            why         TEXT,
            PRIMARY KEY (run_id, index_code, family, half, ordinal)
        ) STRICT;

        CREATE TRIGGER verdict_trade_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_trade
        BEGIN SELECT RAISE(ABORT, 'verdict_trade takes inserts alone.'); END;

        CREATE TRIGGER verdict_trade_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_trade
        BEGIN SELECT RAISE(ABORT, 'verdict_trade takes inserts alone.'); END;

        CREATE TABLE verdict_week (
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family        TEXT NOT NULL,
            half          TEXT NOT NULL CHECK (half IN ('long', 'recent', 'live')),
            line          TEXT NOT NULL CHECK (line IN ('account', 'fund')),
            session_date  TEXT NOT NULL,
            value         TEXT NOT NULL,
            result        REAL NOT NULL,
            bill          REAL,
            PRIMARY KEY (run_id, index_code, family, half, line, session_date)
        ) STRICT;

        CREATE TRIGGER verdict_week_takes_inserts_alone_on_change BEFORE UPDATE ON verdict_week
        BEGIN SELECT RAISE(ABORT, 'verdict_week takes inserts alone.'); END;

        CREATE TRIGGER verdict_week_takes_inserts_alone_on_delete BEFORE DELETE ON verdict_week
        BEGIN SELECT RAISE(ABORT, 'verdict_week takes inserts alone.'); END;";

    // The index of the nights holding a 200-day average names the value in its condition, and the night's indicator step writes
    // every stock's whole stored series again each night, so every row it rewrote took the index's entry out and put it back,
    // a stock's rows spread over the whole index, and the step took more than twelve times as long. Dropping an index removes
    // its entries alone; the table and every row of it stay as they are.
    // see: A page's index names no column the night writes again on rows it already holds
    const string DropIndicatorValued = @"
        DROP INDEX IF EXISTS indicator_valued;
    ";

    // The pages' reads of the nights holding an average, of each member's stories' nights, of the sources refused over a
    // window, of a code's filings around a mark and of every stock's labels night to night, which read every indicator row of
    // the average, every story's text, every source's body and every label's plan to reach a column stored after it, and
    // every filing of the code, on the first drawing after the night. Each last term is always true and is written so a statement
    // reads the index only by carrying it, and no rule's or night's read of any of these tables changes the order it comes in.
    // see: The pages' slowest reads after the night come off five more indexes that no rule or night reads
    const string CreateFirstDrawingIndexes = @"
        CREATE INDEX indicator_valued ON indicator (name, session_date) WHERE value IS NOT NULL AND name <> '';
        CREATE INDEX news_article_by_session ON news_article (ticker, session_date, article_id) WHERE article_id <> '';
        CREATE INDEX source_document_by_fetched ON source_document (fetched_at, admissibility) WHERE id <> '';
        CREATE INDEX long_filing_by_filed ON long_filing (ticker, filed, form, items) WHERE filed <> '';
        CREATE INDEX ladder_by_state ON ladder (ticker, as_of, trend_state) WHERE as_of <> '';
    ";

    // The pages' reads of one indicator on a night, and of the members' readings on a night or of one stock, which read the
    // whole of each table where its key starts with a column they do not name: about 2 GB a page on the operator's store, and
    // 467 GB over the night's sweep of 4 December. Each last term is always true and is written so a statement reads the index
    // only by carrying it, and no rule's or night's read of either table changes the order it comes in.
    // see: A page's read of a table walks a key, and the accounts' answer is kept until a run that can change an account writes
    const string CreatePageReadIndexes = @"
        CREATE INDEX indicator_by_name ON indicator (name, session_date) WHERE session_date <> '';
        CREATE INDEX member_reading_by_session ON member_reading (session_date, ticker) WHERE ticker <> '';
    ";

    // The Ledger page's newest closed setups of one family on an index. The index on setup by its index code alone walks back
    // through every other family's, which took a family held for months 7.8 seconds on the operator's disk. Its last term is always
    // true and is written so a statement reads this index only by carrying it, and no rule's or night's read of the table changes
    // the order it comes in.
    const string CreateSetupSettled = @"
        CREATE INDEX setup_settled ON setup (index_code, family, session_date DESC, ticker) WHERE settled = 1 AND index_code <> '';
    ";

    // Each quarterly and annual report filed from 2018 whose words are kept, as one figure: one minus the cosine similarity of its
    // word counts to the same quarter's report a year before, with the report it was read against. Written whole by its one
    // writer's run, the run before's rows removed in the same transaction.
    // see: A quarterly or annual report's text is one figure, one minus the cosine similarity of its word counts to the same quarter's report a year before
    const string CreateFilingText = @"
        CREATE TABLE filing_text (
            cik        TEXT NOT NULL,
            accession  TEXT NOT NULL,
            form       TEXT NOT NULL CHECK (form IN ('10-Q', '10-K')),
            reported   TEXT NOT NULL,
            filed      TEXT NOT NULL,
            against    TEXT NOT NULL,
            moved      REAL NOT NULL CHECK (moved >= 0 AND moved <= 1),
            run_id     TEXT NOT NULL,
            PRIMARY KEY (cik, accession)
        ) STRICT;";

    // A passed book idea's nights on an account of its own, 1 at its first: its worth, the index's members' held equally, its
    // share in stocks, whether it reshuffles at the next open, and the members leading at the close as a list of tickers. Kept
    // for good: its triggers refuse an update and a delete.
    // see: A passed book idea registers by itself as a version on its index's Quality step where it has room, and runs in a table of its own while it queues
    const string CreateSurvivorBookNight = @"
        CREATE TABLE survivor_book_night (
            survivor_id   INTEGER NOT NULL,
            session_date  TEXT NOT NULL,
            worth         REAL NOT NULL,
            benchmark     REAL NOT NULL,
            invested      REAL NOT NULL,
            reshuffled    INTEGER NOT NULL CHECK (reshuffled IN (0, 1)),
            leaders       TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (survivor_id, session_date)
        ) STRICT;

        CREATE TRIGGER survivor_book_night_takes_inserts_alone_on_change BEFORE UPDATE ON survivor_book_night
        BEGIN SELECT RAISE(ABORT, 'survivor_book_night takes inserts alone.'); END;

        CREATE TRIGGER survivor_book_night_takes_inserts_alone_on_removal BEFORE DELETE ON survivor_book_night
        BEGIN SELECT RAISE(ABORT, 'survivor_book_night takes inserts alone.'); END;";

    // Each night's site sweep as the worker keeps it once the read surface has worked it: the night, when it was worked, whether
    // it was clean, found something or did not run, the screens it drew, the assertions it made, its count of findings and each
    // finding in plain words. Kept for good: its triggers refuse an update and a delete.
    // see: After each night and the picker a sweep draws every screen and holds what each draws to the sweep's rules
    const string CreateSiteSweep = @"
        CREATE TABLE site_sweep (
            session_date  TEXT NOT NULL,
            worked_at     TEXT NOT NULL,
            outcome       TEXT NOT NULL CHECK (outcome IN ('clean', 'found', 'not run')),
            screens       INTEGER NOT NULL CHECK (screens >= 0),
            assertions    INTEGER NOT NULL CHECK (assertions >= 0),
            found         INTEGER NOT NULL CHECK (found >= 0),
            findings      TEXT NOT NULL,
            kept_at       TEXT NOT NULL,
            PRIMARY KEY (session_date, worked_at)
        ) STRICT;

        CREATE TRIGGER site_sweep_takes_inserts_alone_on_change BEFORE UPDATE ON site_sweep
        BEGIN SELECT RAISE(ABORT, 'site_sweep takes inserts alone.'); END;

        CREATE TRIGGER site_sweep_takes_inserts_alone_on_delete BEFORE DELETE ON site_sweep
        BEGIN SELECT RAISE(ABORT, 'site_sweep takes inserts alone.'); END;";

    // The AI stock picker's random draw of an index-night: the seed its order was hashed from, the members drawn and how many
    // the every-session table held that night. Inserted once a night by the reviewer desk and never updated or deleted.
    // see: The picker's random draw of a night is stored with its seed and every comparison of that night reads it
    const string CreatePickerDraw = @"
        CREATE TABLE picker_draw (
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            session_date  TEXT NOT NULL,
            seed          TEXT NOT NULL,
            members       TEXT NOT NULL,
            drawn_from    INTEGER NOT NULL CHECK (drawn_from >= 0),
            written_at    TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date)
        ) STRICT;

        CREATE TRIGGER picker_draw_takes_inserts_alone_on_change BEFORE UPDATE ON picker_draw
        BEGIN SELECT RAISE(ABORT, 'picker_draw takes inserts alone.'); END;
        CREATE TRIGGER picker_draw_takes_inserts_alone_on_removal BEFORE DELETE ON picker_draw
        BEGIN SELECT RAISE(ABORT, 'picker_draw takes inserts alone.'); END;";

    // Each order change line's figures as its table draws them beside its words, none for a line written before.
    // see: The order changes are drawn a tab an account with each order in a broker's words, and copied as a list for a broker
    const string AddOrderChangeRow = "ALTER TABLE order_change ADD COLUMN row TEXT;";

    // The AI stock picker's lessons, an index a month: the closed picks read, the model's lessons or the cause they were refused,
    // the prompt and the pin; each version made from lessons names its row. Inserted by the picker lesson desk alone and never
    // updated or deleted.
    // see: The picker learns from its closed picks once a month for each index, and its lessons make a version that runs on paper
    const string CreatePickerLesson = @"
        CREATE TABLE picker_lesson (
            id          INTEGER PRIMARY KEY,
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            month       TEXT NOT NULL,
            closed      INTEGER NOT NULL CHECK (closed >= 0),
            outcome     TEXT NOT NULL CHECK (outcome IN ('written', 'refused', 'too few closed picks')),
            cause       TEXT,
            lessons     TEXT,
            prompt      TEXT,
            prompt_key  TEXT,
            pin         INTEGER,
            answer      TEXT,
            seconds     REAL,
            written_at  TEXT NOT NULL,
            UNIQUE (index_code, month)
        ) STRICT;

        ALTER TABLE picker_version ADD COLUMN lesson_id INTEGER;

        CREATE TRIGGER picker_lesson_takes_inserts_alone_on_change BEFORE UPDATE ON picker_lesson
        BEGIN SELECT RAISE(ABORT, 'picker_lesson takes inserts alone.'); END;
        CREATE TRIGGER picker_lesson_takes_inserts_alone_on_removal BEFORE DELETE ON picker_lesson
        BEGIN SELECT RAISE(ABORT, 'picker_lesson takes inserts alone.'); END;";

    // The AI judge's weekly review of the AI stock picker, an index a row a week: the figures code worked over the index's
    // closed picks, the leanings it found and those that count, the running version's failing line, and the judge's sentence
    // or the cause it was refused; and each ask the review makes of the next Sunday run's picker, which a rule answering it
    // names. Inserted by the judge review desk alone and never updated or deleted.
    // see: The AI judge reviews the picker's closed picks in each index each Sunday, and a failure pattern counts only at 4 weeks and 30 closed picks
    const string CreateJudgeReview = @"
        CREATE TABLE judge_review (
            id          INTEGER PRIMARY KEY,
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            week        TEXT NOT NULL,
            closed      INTEGER NOT NULL CHECK (closed >= 0),
            figures     TEXT NOT NULL,
            leanings    TEXT NOT NULL,
            counted     TEXT NOT NULL,
            failing     TEXT,
            outcome     TEXT NOT NULL CHECK (outcome IN ('written', 'refused', 'not asked')),
            cause       TEXT,
            sentence    TEXT,
            prompt      TEXT,
            prompt_key  TEXT,
            pin         INTEGER,
            answer      TEXT,
            seconds     REAL,
            written_at  TEXT NOT NULL,
            UNIQUE (index_code, week)
        ) STRICT;

        CREATE TABLE judge_review_ask (
            id          INTEGER PRIMARY KEY,
            review_id   INTEGER NOT NULL REFERENCES judge_review (id),
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            place       INTEGER NOT NULL CHECK (place >= 1),
            kind        TEXT NOT NULL CHECK (kind IN ('a replacement rule', 'a new rule', 'a change to a rule')),
            made        INTEGER,
            reading     TEXT,
            words       TEXT NOT NULL,
            reason      TEXT NOT NULL CHECK (reason IN ('failing live', 'The AI judge''s review')),
            written_at  TEXT NOT NULL
        ) STRICT;

        ALTER TABLE picker_rule ADD COLUMN review_ask_id INTEGER;

        CREATE TRIGGER judge_review_takes_inserts_alone_on_change BEFORE UPDATE ON judge_review
        BEGIN SELECT RAISE(ABORT, 'judge_review takes inserts alone.'); END;
        CREATE TRIGGER judge_review_takes_inserts_alone_on_removal BEFORE DELETE ON judge_review
        BEGIN SELECT RAISE(ABORT, 'judge_review takes inserts alone.'); END;
        CREATE TRIGGER judge_review_ask_takes_inserts_alone_on_change BEFORE UPDATE ON judge_review_ask
        BEGIN SELECT RAISE(ABORT, 'judge_review_ask takes inserts alone.'); END;
        CREATE TRIGGER judge_review_ask_takes_inserts_alone_on_removal BEFORE DELETE ON judge_review_ask
        BEGIN SELECT RAISE(ABORT, 'judge_review_ask takes inserts alone.'); END;";

    // Each night's picks proof as the worker keeps it once the read surface has worked it: the night, when it was worked,
    // whether it passed, found mismatches or did not run, its count, the stocks it named and each stock's line in plain words.
    // Kept for good: its triggers refuse an update and a delete.
    // see: Every night's picks proof is kept in the store for good, and while the newest has not passed Home and the Run page draw a banner
    const string CreatePicksProof = @"
        CREATE TABLE picks_proof (
            session_date  TEXT NOT NULL,
            worked_at     TEXT NOT NULL,
            outcome       TEXT NOT NULL CHECK (outcome IN ('passed', 'failed', 'not run')),
            mismatches    INTEGER NOT NULL CHECK (mismatches >= 0),
            stocks        INTEGER NOT NULL CHECK (stocks >= 0),
            lines         TEXT NOT NULL,
            kept_at       TEXT NOT NULL,
            PRIMARY KEY (session_date, worked_at)
        ) STRICT;

        CREATE TRIGGER picks_proof_takes_inserts_alone_on_change BEFORE UPDATE ON picks_proof
        BEGIN SELECT RAISE(ABORT, 'picks_proof takes inserts alone.'); END;

        CREATE TRIGGER picks_proof_takes_inserts_alone_on_delete BEFORE DELETE ON picks_proof
        BEGIN SELECT RAISE(ABORT, 'picks_proof takes inserts alone.'); END;";

    // What each of the session's checks read: every order waiting at a price and every open trade's stop and take-profit, the
    // stock's day so far as the live quote stated it with the quote's own time, and the state code read off it. Inserted by
    // the fill check alone and never updated or deleted.
    // see: The fill check reads every waiting order and open trade three times a trading day on its own run, a page of symbols a request under the day's cap
    const string CreateReachCheck = @"
        CREATE TABLE reach_check (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            slot          TEXT NOT NULL CHECK (slot IN ('10:00', '15:00', '16:30')),
            index_code    TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('buy', 'take-profit', 'stop')),
            who           TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            listed        TEXT NOT NULL,
            held_since    TEXT,
            price         TEXT NOT NULL,
            floor_price   TEXT,
            open          TEXT,
            low           TEXT,
            high          TEXT,
            last          TEXT,
            quoted_at     TEXT,
            state         TEXT NOT NULL CHECK (state IN ('reached', 'below', 'not-yet', 'no-quote')),
            asked         INTEGER NOT NULL CHECK (asked IN (0, 1)),
            checked_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, kind, who, ticker, listed)
        ) STRICT;

        CREATE INDEX reach_check_by_session ON reach_check (session_date, index_code);

        CREATE TRIGGER reach_check_takes_inserts_alone_on_change BEFORE UPDATE ON reach_check
        BEGIN SELECT RAISE(ABORT, 'reach_check takes inserts alone.'); END;

        CREATE TRIGGER reach_check_takes_inserts_alone_on_delete BEFORE DELETE ON reach_check
        BEGIN SELECT RAISE(ABORT, 'reach_check takes inserts alone.'); END;";

    // Each card's odds and each review written a second time for a night whose stored readings were shorter than the list,
    // beside the first and never in its place: both tables rebuilt so a pass joins their keys, every row copied across as
    // the first pass, and their triggers set again so each takes inserts alone.
    // see: A night's stored readings shorter than the list are read as its first readings, and its cards and reviews are worked a second time beside the first
    const string PassedAgain = @"
        CREATE TABLE plan_odds_rebuilt (
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            pass          INTEGER NOT NULL DEFAULT 1 CHECK (pass IN (1, 2)),
            typical_move  REAL NOT NULL,
            stop_moves    REAL NOT NULL,
            take_moves    REAL,
            sessions      INTEGER NOT NULL,
            cases         INTEGER NOT NULL,
            took          INTEGER NOT NULL,
            timed         INTEGER NOT NULL,
            stopped       INTEGER NOT NULL,
            mean          REAL,
            run_id        TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            end_median    REAL,
            end_low       REAL,
            end_high      REAL,
            PRIMARY KEY (session_date, index_code, family, ticker, pass)
        ) STRICT;

        INSERT INTO plan_odds_rebuilt (session_date, index_code, family, ticker, pass, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, run_id, written_at, end_median, end_low, end_high)
            SELECT session_date, index_code, family, ticker, 1, typical_move, stop_moves, take_moves, sessions, cases, took, timed, stopped, mean, run_id, written_at, end_median, end_low, end_high FROM plan_odds;

        DROP TABLE plan_odds;
        ALTER TABLE plan_odds_rebuilt RENAME TO plan_odds;

        CREATE TRIGGER plan_odds_takes_inserts_alone_on_change BEFORE UPDATE ON plan_odds
        BEGIN SELECT RAISE(ABORT, 'plan_odds takes inserts alone.'); END;
        CREATE TRIGGER plan_odds_takes_inserts_alone_on_removal BEFORE DELETE ON plan_odds
        BEGIN SELECT RAISE(ABORT, 'plan_odds takes inserts alone.'); END;

        CREATE TABLE review_rebuilt (
            night       TEXT NOT NULL,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            kind        TEXT NOT NULL CHECK (kind IN ('pick', 'random')),
            ticker      TEXT NOT NULL,
            pass        INTEGER NOT NULL DEFAULT 1 CHECK (pass IN (1, 2)),
            cases       INTEGER,
            reached     INTEGER,
            mean        REAL,
            matched_on  TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (night, index_code, family, kind, ticker, pass)
        ) STRICT;

        INSERT INTO review_rebuilt (night, index_code, family, kind, ticker, pass, cases, reached, mean, matched_on, run_id)
            SELECT night, index_code, family, kind, ticker, 1, cases, reached, mean, matched_on, run_id FROM review;

        DROP TABLE review;
        ALTER TABLE review_rebuilt RENAME TO review;

        CREATE TRIGGER review_takes_inserts_alone_on_change BEFORE UPDATE ON review
        BEGIN SELECT RAISE(ABORT, 'review takes inserts alone.'); END;
        CREATE TRIGGER review_takes_inserts_alone_on_removal BEFORE DELETE ON review
        BEGIN SELECT RAISE(ABORT, 'review takes inserts alone.'); END;
    ";

    // Where each picker line's past cases ended at its plan's time limit with no stop and no take-profit, in typical daily
    // moves from the buy: the median last close and the 25th and 75th percentiles, null on a line worked before.
    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
    const string AddPickerCaseEnds = @"
        ALTER TABLE picker_past_case ADD COLUMN end_median REAL;
        ALTER TABLE picker_past_case ADD COLUMN end_low REAL;
        ALTER TABLE picker_past_case ADD COLUMN end_high REAL;
    ";

    // Where each card's past cases ended at its time limit with no stop and no take-profit, in typical daily moves from the buy:
    // the median last close and the 25th and 75th percentiles, null on a row written before.
    // see: A plan card states the probable price at its time limit under its take-profit, by the past cases like it or at random
    const string AddPlanOddsEnds = @"
        ALTER TABLE plan_odds ADD COLUMN end_median REAL;
        ALTER TABLE plan_odds ADD COLUMN end_low REAL;
        ALTER TABLE plan_odds ADD COLUMN end_high REAL;
    ";

    // How each card's plan tends to end: the plan in the stock's typical daily moves as the card placed it, and the past setups
    // like the pick walked under it, how many ended at the take-profit or the plan's own exit, out of time and at the stop, and
    // their mean result per $1 risked after costs, taking inserts alone. Each of the picker's past-case lines gains how its
    // cases ended under its plan, null on a line worked before.
    // see: Every plan card says how 10 trades with its plan tend to end, by the past setups like it and by prices moving at random
    const string CreatePlanOdds = @"
        CREATE TABLE plan_odds (
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            typical_move  REAL NOT NULL,
            stop_moves    REAL NOT NULL,
            take_moves    REAL,
            sessions      INTEGER NOT NULL,
            cases         INTEGER NOT NULL,
            took          INTEGER NOT NULL,
            timed         INTEGER NOT NULL,
            stopped       INTEGER NOT NULL,
            mean          REAL,
            run_id        TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            PRIMARY KEY (session_date, index_code, family, ticker)
        ) STRICT;

        CREATE TRIGGER plan_odds_takes_inserts_alone_on_change BEFORE UPDATE ON plan_odds
        BEGIN SELECT RAISE(ABORT, 'plan_odds takes inserts alone.'); END;
        CREATE TRIGGER plan_odds_takes_inserts_alone_on_removal BEFORE DELETE ON plan_odds
        BEGIN SELECT RAISE(ABORT, 'plan_odds takes inserts alone.'); END;

        ALTER TABLE picker_past_case ADD COLUMN took INTEGER;
        ALTER TABLE picker_past_case ADD COLUMN timed INTEGER;
        ALTER TABLE picker_past_case ADD COLUMN stopped INTEGER;
    ";

    // The trained partner's fit: the sessions its return is read over, null on a fit read over the month after; its best-scored
    // fifth of the check years less the other four; and the shuffled scorings it was judged against with how many of them did
    // as well. Each of the picker's own rules gains the partner findings its line reads. And each night's picks of the partner's
    // account on an index, the fit that scored them, taking inserts alone.
    // see: The trained partner learns the 2 weeks after each session and is judged against a thousand shuffled scorings of the years it never saw
    // see: The trained partner trades its top 5 a night in an account of its own and places no rules' trade
    const string PartnerAccount = @"
        ALTER TABLE partner_run ADD COLUMN horizon INTEGER;
        ALTER TABLE partner_run ADD COLUMN top_less_rest REAL;
        ALTER TABLE partner_run ADD COLUMN shuffles INTEGER;
        ALTER TABLE partner_run ADD COLUMN beaten INTEGER;
        ALTER TABLE picker_rule ADD COLUMN findings TEXT;

        CREATE TABLE partner_pick (
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            rank          INTEGER NOT NULL,
            ticker        TEXT NOT NULL,
            score         REAL NOT NULL,
            last_close    TEXT NOT NULL,
            typical_move  REAL,
            fit_run       TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            PRIMARY KEY (session_date, index_code, rank)
        ) STRICT;

        CREATE TRIGGER partner_pick_takes_inserts_alone_on_change BEFORE UPDATE ON partner_pick
        BEGIN SELECT RAISE(ABORT, 'partner_pick takes inserts alone.'); END;
        CREATE TRIGGER partner_pick_takes_inserts_alone_on_removal BEFORE DELETE ON partner_pick
        BEGIN SELECT RAISE(ABORT, 'partner_pick takes inserts alone.'); END;
    ";

    // A picker version made from the past cases, the line added to its round-two sheet, admitted among what a
    // version is made from: the versions rebuilt, their triggers dropped with them, their rows copied across first in the order
    // written and the triggers made again on the new table. And each past-case line the picker's process worked for a stock on
    // a night under a plan, the cases matched, those reaching the take-profit and their mean, the readings matched on, taking
    // inserts alone.
    // see: The picker's round-two sheet carries one past-case line a stock, worked by code under its version's own plan
    const string PickerPastCases = @"
        CREATE TABLE picker_version_rebuilt (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            made         INTEGER NOT NULL,
            rule_line    TEXT,
            cuts         TEXT,
            tested       TEXT,
            parent_id    INTEGER,
            made_from    TEXT NOT NULL CHECK (made_from IN ('rule', 'lessons', 'past cases')),
            notebook_id  INTEGER,
            made_on      TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            written_at   TEXT NOT NULL,
            UNIQUE (index_code, made)
        ) STRICT;

        INSERT INTO picker_version_rebuilt (id, index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at)
        SELECT id, index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at
        FROM picker_version ORDER BY id;

        DROP TABLE picker_version;
        ALTER TABLE picker_version_rebuilt RENAME TO picker_version;

        CREATE TRIGGER picker_version_takes_inserts_alone_on_change BEFORE UPDATE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;
        CREATE TRIGGER picker_version_takes_inserts_alone_on_removal BEFORE DELETE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;

        CREATE TABLE picker_past_case (
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            plan          TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            cases         INTEGER,
            reached       INTEGER,
            mean          REAL,
            matched_on    TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (session_date, index_code, plan, ticker)
        ) STRICT;

        CREATE TRIGGER picker_past_case_takes_inserts_alone_on_change BEFORE UPDATE ON picker_past_case
        BEGIN SELECT RAISE(ABORT, 'picker_past_case takes inserts alone.'); END;
        CREATE TRIGGER picker_past_case_takes_inserts_alone_on_removal BEFORE DELETE ON picker_past_case
        BEGIN SELECT RAISE(ABORT, 'picker_past_case takes inserts alone.'); END;
    ";

    // The AI stock picker's versions for each index: each version made, with the rule it runs on and the cut points its test
    // read; each change of where a version stands; and each press on a version's case, with the monthly run it was judged at,
    // the first night after it, whether the case stood and whether the press counted. Each takes inserts alone.
    // see: A new picker version's case is judged at each monthly run, and the operator's click before the next night switches the index's version from that night
    const string CreatePickerVersions = @"
        CREATE TABLE picker_version (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            made         INTEGER NOT NULL,
            rule_line    TEXT,
            cuts         TEXT,
            tested       TEXT,
            parent_id    INTEGER,
            made_from    TEXT NOT NULL CHECK (made_from IN ('rule', 'lessons')),
            notebook_id  INTEGER,
            made_on      TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            written_at   TEXT NOT NULL,
            UNIQUE (index_code, made)
        ) STRICT;

        CREATE TABLE picker_version_event (
            id            INTEGER PRIMARY KEY,
            index_code    TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            made          INTEGER NOT NULL,
            standing      TEXT NOT NULL CHECK (standing IN ('running', 'replaced', 'paper', 'stopped')),
            from_session  TEXT NOT NULL,
            why           TEXT NOT NULL,
            written_at    TEXT NOT NULL
        ) STRICT;

        CREATE INDEX picker_version_event_by_version ON picker_version_event (index_code, made, id);

        CREATE TABLE picker_version_press (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            made         INTEGER NOT NULL,
            kind         TEXT NOT NULL CHECK (kind IN ('promote', 'stop')),
            monthly_run  TEXT NOT NULL,
            first_night  TEXT NOT NULL,
            stands       INTEGER NOT NULL CHECK (stands IN (0, 1)),
            counted      INTEGER NOT NULL CHECK (counted IN (0, 1)),
            said         TEXT NOT NULL,
            pressed_at   TEXT NOT NULL
        ) STRICT;

        CREATE TRIGGER picker_version_takes_inserts_alone_on_change BEFORE UPDATE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;
        CREATE TRIGGER picker_version_takes_inserts_alone_on_removal BEFORE DELETE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;
        CREATE TRIGGER picker_version_event_takes_inserts_alone_on_change BEFORE UPDATE ON picker_version_event
        BEGIN SELECT RAISE(ABORT, 'picker_version_event takes inserts alone.'); END;
        CREATE TRIGGER picker_version_event_takes_inserts_alone_on_removal BEFORE DELETE ON picker_version_event
        BEGIN SELECT RAISE(ABORT, 'picker_version_event takes inserts alone.'); END;
        CREATE TRIGGER picker_version_press_takes_inserts_alone_on_change BEFORE UPDATE ON picker_version_press
        BEGIN SELECT RAISE(ABORT, 'picker_version_press takes inserts alone.'); END;
        CREATE TRIGGER picker_version_press_takes_inserts_alone_on_removal BEFORE DELETE ON picker_version_press
        BEGIN SELECT RAISE(ABORT, 'picker_version_press takes inserts alone.'); END;
    ";

    // The AI stock picker's own rules, each index's asks of the Sunday run and each rule it gave, refused, held or tested with
    // the notebook's row of its test. Each takes inserts alone.
    // see: The AI stock picker writes up to 3 rules an index each Sunday, each tested by the one tester on its own index and told only passed or failed from 2019
    const string CreatePickerRules = @"
        CREATE TABLE picker_rule_ask (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            round       INTEGER NOT NULL,
            ask         INTEGER NOT NULL,
            prompt_key  TEXT NOT NULL,
            pin         INTEGER NOT NULL,
            version     TEXT NOT NULL,
            prompt      TEXT NOT NULL,
            outcome     TEXT NOT NULL CHECK (outcome IN ('answered', 'refused')),
            cause       TEXT,
            answer      TEXT,
            seconds     REAL,
            asked_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, round, ask)
        ) STRICT;

        CREATE TABLE picker_rule (
            id           INTEGER PRIMARY KEY,
            run_id       TEXT NOT NULL,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            ask          INTEGER NOT NULL,
            line         TEXT NOT NULL,
            words        TEXT NOT NULL,
            reason       TEXT NOT NULL,
            wants        TEXT,
            outcome      TEXT NOT NULL CHECK (outcome IN ('tested', 'refused', 'held')),
            why          TEXT,
            notebook_id  INTEGER,
            written_at   TEXT NOT NULL
        ) STRICT;

        CREATE INDEX picker_rule_by_index ON picker_rule (index_code, outcome, id);

        CREATE TRIGGER picker_rule_ask_takes_inserts_alone_on_change BEFORE UPDATE ON picker_rule_ask
        BEGIN SELECT RAISE(ABORT, 'picker_rule_ask takes inserts alone.'); END;
        CREATE TRIGGER picker_rule_ask_takes_inserts_alone_on_removal BEFORE DELETE ON picker_rule_ask
        BEGIN SELECT RAISE(ABORT, 'picker_rule_ask takes inserts alone.'); END;
        CREATE TRIGGER picker_rule_takes_inserts_alone_on_change BEFORE UPDATE ON picker_rule
        BEGIN SELECT RAISE(ABORT, 'picker_rule takes inserts alone.'); END;
        CREATE TRIGGER picker_rule_takes_inserts_alone_on_removal BEFORE DELETE ON picker_rule
        BEGIN SELECT RAISE(ABORT, 'picker_rule takes inserts alone.'); END;
    ";

    // Each open trailing trade's stop as each night raised it, written by the night's order changes, inserts alone.
    // see: A trailing trade's stop is stored as each night raises it, and a sale above its first stop is sold on its trailing stop
    const string CreateTrailStop = @"
        CREATE TABLE trail_stop (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            listed_on     TEXT NOT NULL,
            first_stop    TEXT NOT NULL,
            stop          TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, ticker, listed_on)
        ) STRICT;

        CREATE INDEX trail_stop_by_trade ON trail_stop (index_code, family, ticker, listed_on, session_date);

        CREATE TRIGGER trail_stop_takes_inserts_alone_on_change BEFORE UPDATE ON trail_stop
        BEGIN SELECT RAISE(ABORT, 'trail_stop takes inserts alone.'); END;
        CREATE TRIGGER trail_stop_takes_inserts_alone_on_removal BEFORE DELETE ON trail_stop
        BEGIN SELECT RAISE(ABORT, 'trail_stop takes inserts alone.'); END;
    ";

    // The check's settling: each stock-session or stretch marked unreliable or excluded, with the reading named, and a later
    // row lifting one; and each close held against a second source, with what it was held for. Each takes inserts alone.
    // see: A difference of 1% or more the check finds is settled by a second source's closes where one agrees with a side, and otherwise its stock-session is marked unreliable and skipped by every reader of the table
    const string CreateCheckSettling = @"
        CREATE TABLE unreliable_mark (
            run_id         TEXT NOT NULL,
            ticker         TEXT NOT NULL,
            first_session  TEXT NOT NULL,
            last_session   TEXT NOT NULL,
            reading        TEXT NOT NULL,
            kind           TEXT NOT NULL CHECK (kind IN ('unreliable', 'excluded', 'lifted')),
            why            TEXT NOT NULL,
            marked_at      TEXT NOT NULL,
            PRIMARY KEY (run_id, ticker, first_session, reading, kind)
        ) STRICT;

        CREATE TABLE price_check (
            run_id         TEXT NOT NULL,
            purpose        TEXT NOT NULL CHECK (purpose IN ('settle', 'wild', 'stretch', 'sample', 'proof')),
            index_code     TEXT NOT NULL,
            ticker         TEXT NOT NULL,
            session_date   TEXT NOT NULL,
            stored_close   TEXT NOT NULL,
            source         TEXT NOT NULL CHECK (source IN ('yahoo', 'stooq', 'tiingo')),
            source_close   TEXT,
            scaled_close   TEXT,
            agrees         INTEGER CHECK (agrees IS NULL OR agrees IN (0, 1)),
            PRIMARY KEY (run_id, purpose, index_code, ticker, session_date, source)
        ) STRICT;

        CREATE TABLE check_settled (
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            kind          TEXT NOT NULL,
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            reading       TEXT NOT NULL,
            table_value   REAL,
            other_value   REAL,
            grouped       TEXT NOT NULL,
            outcome       TEXT NOT NULL,
            source        TEXT,
            PRIMARY KEY (run_id, index_code, kind, family, ticker, session_date, reading)
        ) STRICT;

        CREATE TRIGGER check_settled_takes_inserts_alone_on_change BEFORE UPDATE ON check_settled
        BEGIN SELECT RAISE(ABORT, 'check_settled takes inserts alone.'); END;
        CREATE TRIGGER check_settled_takes_inserts_alone_on_removal BEFORE DELETE ON check_settled
        BEGIN SELECT RAISE(ABORT, 'check_settled takes inserts alone.'); END;
        CREATE TRIGGER unreliable_mark_takes_inserts_alone_on_change BEFORE UPDATE ON unreliable_mark
        BEGIN SELECT RAISE(ABORT, 'unreliable_mark takes inserts alone: a mark is lifted by a later row.'); END;
        CREATE TRIGGER unreliable_mark_takes_inserts_alone_on_removal BEFORE DELETE ON unreliable_mark
        BEGIN SELECT RAISE(ABORT, 'unreliable_mark takes inserts alone: a mark is lifted by a later row.'); END;
        CREATE TRIGGER price_check_takes_inserts_alone_on_change BEFORE UPDATE ON price_check
        BEGIN SELECT RAISE(ABORT, 'price_check takes inserts alone.'); END;
        CREATE TRIGGER price_check_takes_inserts_alone_on_removal BEFORE DELETE ON price_check
        BEGIN SELECT RAISE(ABORT, 'price_check takes inserts alone.'); END;
    ";

    // The night's order changes line by line, each waiting order the 4:30 pm check read with the day's low its live quote
    // stated, and each rule's fill odds by band and days left as a run over the ledger's past orders tallied them. Each takes
    // inserts alone; a reader reads the newest run.
    // see: Each night ends with the order changes for every live rule, book and the AI stock picker, on Paper trading and in one phone message
    const string CreateOrderChanges = @"
        CREATE TABLE order_change (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            list          TEXT NOT NULL CHECK (list IN ('new', 'filled', 'sold', 'ended', 'could-fill', 'differs')),
            place         INTEGER NOT NULL,
            index_code    TEXT NOT NULL,
            who           TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            words         TEXT NOT NULL,
            checked       INTEGER NOT NULL CHECK (checked IN (0, 1)),
            written_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, list, place)
        ) STRICT;

        CREATE INDEX order_change_by_session ON order_change (session_date, written_at);

        CREATE TABLE fill_check (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            who           TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            listed        TEXT NOT NULL,
            price         TEXT NOT NULL,
            low           TEXT,
            quoted_at     TEXT,
            PRIMARY KEY (run_id, index_code, who, ticker, listed)
        ) STRICT;

        CREATE TABLE fill_odds (
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            band          INTEGER NOT NULL,
            days_left     INTEGER NOT NULL,
            orders        INTEGER NOT NULL,
            filled        INTEGER NOT NULL,
            PRIMARY KEY (run_id, index_code, family, band, days_left)
        ) STRICT;

        CREATE TRIGGER order_change_takes_inserts_alone_on_change BEFORE UPDATE ON order_change
        BEGIN SELECT RAISE(ABORT, 'order_change takes inserts alone.'); END;
        CREATE TRIGGER order_change_takes_inserts_alone_on_removal BEFORE DELETE ON order_change
        BEGIN SELECT RAISE(ABORT, 'order_change takes inserts alone.'); END;
        CREATE TRIGGER fill_check_takes_inserts_alone_on_change BEFORE UPDATE ON fill_check
        BEGIN SELECT RAISE(ABORT, 'fill_check takes inserts alone.'); END;
        CREATE TRIGGER fill_check_takes_inserts_alone_on_removal BEFORE DELETE ON fill_check
        BEGIN SELECT RAISE(ABORT, 'fill_check takes inserts alone.'); END;
        CREATE TRIGGER fill_odds_takes_inserts_alone_on_change BEFORE UPDATE ON fill_odds
        BEGIN SELECT RAISE(ABORT, 'fill_odds takes inserts alone.'); END;
        CREATE TRIGGER fill_odds_takes_inserts_alone_on_removal BEFORE DELETE ON fill_odds
        BEGIN SELECT RAISE(ABORT, 'fill_odds takes inserts alone.'); END;
    ";

    // The second sources' fill: each session kept from a second source with the source and the ratio it was scaled by, each
    // hole asked with what filled it or why none did, and each request to a source, Tiingo's counted against its limits.
    // Each takes inserts alone, so a hole kept stands as kept and a later fill is a newer row beside it.
    // see: A hole inside a code's own prices is filled from a second source's traded prices where they hold one ratio to the store's on each side, never interpolated
    const string CreateSecondSourceFill = @"
        CREATE TABLE long_fill_bar (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            open          TEXT NOT NULL,
            high          TEXT NOT NULL,
            low           TEXT NOT NULL,
            close         TEXT NOT NULL,
            raw_close     TEXT NOT NULL,
            volume        INTEGER NOT NULL,
            source        TEXT NOT NULL CHECK (source IN ('yahoo', 'stooq', 'tiingo')),
            ratio         TEXT NOT NULL,
            volume_proportion  TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('hole', 'correction')),
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date, run_id)
        ) STRICT;

        CREATE TABLE long_fill_hole (
            run_id         TEXT NOT NULL,
            ticker         TEXT NOT NULL,
            first_session  TEXT NOT NULL,
            last_session   TEXT NOT NULL,
            sessions       INTEGER NOT NULL,
            source         TEXT CHECK (source IS NULL OR source IN ('yahoo', 'stooq', 'tiingo')),
            why            TEXT NOT NULL,
            PRIMARY KEY (run_id, ticker, first_session)
        ) STRICT;

        CREATE TABLE source_ask (
            run_id        TEXT NOT NULL,
            asked_at      TEXT NOT NULL,
            source        TEXT NOT NULL CHECK (source IN ('yahoo', 'stooq', 'tiingo')),
            kind          TEXT NOT NULL CHECK (kind IN ('prices', 'meta')),
            ticker        TEXT NOT NULL,
            symbol        TEXT NOT NULL,
            from_session  TEXT,
            to_session    TEXT,
            sessions      INTEGER NOT NULL,
            outcome       TEXT NOT NULL,
            PRIMARY KEY (run_id, asked_at, source, kind, ticker)
        ) STRICT;

        CREATE TRIGGER long_fill_bar_takes_inserts_alone_on_change BEFORE UPDATE ON long_fill_bar
        BEGIN SELECT RAISE(ABORT, 'long_fill_bar takes inserts alone.'); END;
        CREATE TRIGGER long_fill_bar_takes_inserts_alone_on_removal BEFORE DELETE ON long_fill_bar
        BEGIN SELECT RAISE(ABORT, 'long_fill_bar takes inserts alone.'); END;
        CREATE TRIGGER long_fill_hole_takes_inserts_alone_on_change BEFORE UPDATE ON long_fill_hole
        BEGIN SELECT RAISE(ABORT, 'long_fill_hole takes inserts alone.'); END;
        CREATE TRIGGER long_fill_hole_takes_inserts_alone_on_removal BEFORE DELETE ON long_fill_hole
        BEGIN SELECT RAISE(ABORT, 'long_fill_hole takes inserts alone.'); END;
        CREATE TRIGGER source_ask_takes_inserts_alone_on_change BEFORE UPDATE ON source_ask
        BEGIN SELECT RAISE(ABORT, 'source_ask takes inserts alone.'); END;
        CREATE TRIGGER source_ask_takes_inserts_alone_on_removal BEFORE DELETE ON source_ask
        BEGIN SELECT RAISE(ABORT, 'source_ask takes inserts alone.'); END;
    ";

    // The operator's rulings of 2026-11-23, item 10, on eight of the marks the marking page left to them, given by their word
    // rather than its confirm and written as the confirm writes a ruling, each with what its filer and its price said on the
    // page that day; a mark the page has ruled already keeps its first ruling, and a store holding none of a stock's long prices,
    // a new one among them, takes no ruling of it.
    // see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
    const string RuleEightMarks = @"
        WITH ruled (ticker, session_date, ruling, filer, price, ruled_at) AS (VALUES
            ('BLD', '2015-07-02', 'read through', 'not on file', 'too few sessions', '2026-11-24T03:40:00Z'),
            ('DTV_old', '2009-11-19', 'read through', 'not on file', 'carries on', '2026-11-24T03:40:00Z'),
            ('RDC', '2012-05-03', 'read through', 'files on both sides', 'jumps', '2026-11-24T03:40:00Z'),
            ('WRK', '2018-11-02', 'read through', 'not on file', 'carries on', '2026-11-24T03:40:00Z'),
            ('CCE_old', '2010-10-04', 'kept', 'not on file', 'carries on', '2026-11-24T03:40:00Z'),
            ('CHMT_old', '2009-04-15', 'kept', 'files on both sides', 'gaps', '2026-11-24T03:40:00Z'),
            ('PKY', '2016-10-11', 'kept', 'not on file', 'carries on', '2026-11-24T03:40:00Z'),
            ('TW2', '2009-12-31', 'kept', 'files on both sides', 'jumps', '2026-11-24T03:40:00Z'))
        INSERT OR IGNORE INTO mark_ruling (ticker, session_date, ruling, filer, price, ruled_at)
        SELECT ticker, session_date, ruling, filer, price, ruled_at FROM ruled
        WHERE EXISTS (SELECT 1 FROM long_bar WHERE long_bar.ticker = ruled.ticker);
    ";

    // The held-none rows of the four codes the operator's answers of 2026-11-23, item 1, opened again: LPI, PVAC and WTW_old,
    // whose member sessions read their later codes' prices by hand from then, and SIX, whose old company's delisted spelling
    // is asked of the provider once; the removal trigger set aside for this one statement alone and put back as it stood.
    // see: A code's member sessions still without a price after the provider was asked again are marked held none and never asked again
    const string RemoveHeldNoneLinkedByHand = @"
        DROP TRIGGER long_held_none_takes_inserts_alone_on_removal;
        DELETE FROM long_held_none
        WHERE run_id = 'long-held-none-20261123T213949Z'
          AND ((ticker = 'LPI' AND first_session = '2023-03-13')
            OR (ticker = 'PVAC' AND first_session = '2021-12-20')
            OR (ticker = 'WTW_old' AND first_session = '2019-04-22')
            OR (ticker = 'SIX' AND first_session = '2019-09-30'));
        CREATE TRIGGER long_held_none_takes_inserts_alone_on_removal BEFORE DELETE ON long_held_none
        BEGIN SELECT RAISE(ABORT, 'long_held_none takes inserts alone.'); END;
    ";

    // Whether the live rule's other gates pass a pullback setup of the S&P 400 or 600 on its session, its market check and
    // every part but its own listing, as the night read them: null on every other family and index, and on a row written
    // before it.
    // see: Each S&P 400 and 600 pullback setup stores whether its live rule's other gates pass it, as the night read them
    const string AddOtherPass = @"
        ALTER TABLE setup ADD COLUMN other_pass INTEGER CHECK (other_pass IN (0, 1));
        ALTER TABLE long_setup ADD COLUMN other_pass INTEGER CHECK (other_pass IN (0, 1));
    ";

    // The five rows the first marking wrote for 2026-11-23, a session the answers asked that day carried for other codes and the
    // store's own bars did not yet hold, removed on the operator's word of 2026-11-23 with the removal trigger set aside for this
    // one statement alone and put back as it stood.
    // see: A code's member sessions still without a price after the provider was asked again are marked held none and never asked again
    const string RemoveHeldNonePastTheStore = @"
        DROP TRIGGER long_held_none_takes_inserts_alone_on_removal;
        DELETE FROM long_held_none
        WHERE ticker IN ('HOS', 'LUMN', 'PRG', 'WEN', 'WWW')
          AND first_session = '2026-11-23' AND last_session = '2026-11-23' AND sessions = 1
          AND run_id = 'long-held-none-20261123T213949Z';
        CREATE TRIGGER long_held_none_takes_inserts_alone_on_removal BEFORE DELETE ON long_held_none
        BEGIN SELECT RAISE(ABORT, 'long_held_none takes inserts alone.'); END;
    ";

    // The member sessions of a code the long price pull asked the provider for again and still holds no price of, a run of
    // them a row, written once after the write that read the answer. It takes inserts alone, so a code is never asked for
    // them again.
    // see: A code's member sessions still without a price after the provider was asked again are marked held none and never asked again
    const string CreateLongHeldNone = @"
        CREATE TABLE long_held_none (
            ticker         TEXT NOT NULL,
            first_session  TEXT NOT NULL,
            last_session   TEXT NOT NULL,
            sessions       INTEGER NOT NULL,
            asked_at       TEXT NOT NULL,
            run_id         TEXT NOT NULL,
            PRIMARY KEY (ticker, first_session)
        ) STRICT;

        CREATE TRIGGER long_held_none_takes_inserts_alone_on_change BEFORE UPDATE ON long_held_none
        BEGIN SELECT RAISE(ABORT, 'long_held_none takes inserts alone: a code is never asked for these sessions again.'); END;
        CREATE TRIGGER long_held_none_takes_inserts_alone_on_removal BEFORE DELETE ON long_held_none
        BEGIN SELECT RAISE(ABORT, 'long_held_none takes inserts alone.'); END;
    ";

    // The operator's ruling on a history-ends mark the evidence leaves to them, written by the read surface's confirm on the
    // marking page: read through as misdated, or kept as a code another company took. It takes inserts alone, so a mark is
    // ruled once and stands as ruled.
    // see: A history-ends mark ends only the member span it falls in, and a mark inside a span the stock trades on past is settled by its filer and its prices
    const string CreateMarkRuling = @"
        CREATE TABLE mark_ruling (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ruling        TEXT NOT NULL CHECK (ruling IN ('read through', 'kept')),
            filer         TEXT NOT NULL,
            price         TEXT NOT NULL,
            ruled_at      TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        CREATE TRIGGER mark_ruling_takes_inserts_alone_on_change BEFORE UPDATE ON mark_ruling
        BEGIN SELECT RAISE(ABORT, 'mark_ruling takes inserts alone: a mark is ruled once.'); END;
        CREATE TRIGGER mark_ruling_takes_inserts_alone_on_removal BEFORE DELETE ON mark_ruling
        BEGIN SELECT RAISE(ABORT, 'mark_ruling takes inserts alone.'); END;
    ";

    // The idea box: each idea the operator typed, written by the read surface's press; each answer the local model gave it,
    // written by the idea box's worker; and each line the operator confirmed, written by the read surface's confirm. Every
    // table takes inserts alone, so what was typed, what was understood and what was confirmed stand as they were.
    // see: An idea typed in the box is read into one grammar line by the local model and joins the week's tests only on the operator's confirm
    const string CreateIdeaBox = @"
        CREATE TABLE idea_box (
            id          INTEGER PRIMARY KEY,
            words       TEXT NOT NULL,
            pressed_at  TEXT NOT NULL
        ) STRICT;

        CREATE TABLE idea_box_answer (
            press_id    INTEGER NOT NULL,
            attempt     INTEGER NOT NULL,
            outcome     TEXT NOT NULL CHECK (outcome IN ('understood', 'none', 'refused')),
            cause       TEXT,
            line        TEXT,
            reason      TEXT,
            prompt_key  TEXT NOT NULL,
            pin         INTEGER,
            version     TEXT NOT NULL,
            answer      TEXT,
            seconds     REAL,
            asked_at    TEXT NOT NULL,
            PRIMARY KEY (press_id, attempt)
        ) STRICT;

        CREATE TABLE idea_box_confirm (
            press_id      INTEGER NOT NULL PRIMARY KEY,
            line          TEXT NOT NULL,
            confirmed_at  TEXT NOT NULL
        ) STRICT;

        CREATE TRIGGER idea_box_takes_inserts_alone_on_change BEFORE UPDATE ON idea_box
        BEGIN SELECT RAISE(ABORT, 'idea_box takes inserts alone.'); END;
        CREATE TRIGGER idea_box_takes_inserts_alone_on_removal BEFORE DELETE ON idea_box
        BEGIN SELECT RAISE(ABORT, 'idea_box takes inserts alone.'); END;
        CREATE TRIGGER idea_box_answer_takes_inserts_alone_on_change BEFORE UPDATE ON idea_box_answer
        BEGIN SELECT RAISE(ABORT, 'idea_box_answer takes inserts alone: a later answer is an attempt of its own.'); END;
        CREATE TRIGGER idea_box_answer_takes_inserts_alone_on_removal BEFORE DELETE ON idea_box_answer
        BEGIN SELECT RAISE(ABORT, 'idea_box_answer takes inserts alone.'); END;
        CREATE TRIGGER idea_box_confirm_takes_inserts_alone_on_change BEFORE UPDATE ON idea_box_confirm
        BEGIN SELECT RAISE(ABORT, 'idea_box_confirm takes inserts alone.'); END;
        CREATE TRIGGER idea_box_confirm_takes_inserts_alone_on_removal BEFORE DELETE ON idea_box_confirm
        BEGIN SELECT RAISE(ABORT, 'idea_box_confirm takes inserts alone.'); END;
    ";

    // The buy range's widths test: each run's figures for each index, each setup the range is walked on and the index's setups
    // together, and each width with the buy at the open beside them, over the early years and from 2019, and the width each
    // index's early years chose. It takes inserts alone, so a run stands as it was walked.
    // see: Every buy at the next open carries a range from its last close, its widths chosen by test on the early years for each index
    const string CreateBuyRangeWidths = @"
        CREATE TABLE buy_range_width (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family      TEXT NOT NULL,
            width       TEXT NOT NULL,
            ceiling     REAL,
            floor       REAL,
            years       TEXT NOT NULL CHECK (years IN ('early', 'late')),
            offered     INTEGER NOT NULL,
            bought      INTEGER NOT NULL,
            above       INTEGER NOT NULL,
            below       INTEGER NOT NULL,
            edge        REAL,
            missed      REAL,
            saved       REAL,
            chosen      INTEGER NOT NULL CHECK (chosen IN (0, 1)),
            written_at  TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, width, years)
        ) STRICT;

        CREATE TRIGGER buy_range_width_takes_inserts_alone_on_change BEFORE UPDATE ON buy_range_width
        BEGIN SELECT RAISE(ABORT, 'buy_range_width takes inserts alone: a later run is a run of its own.'); END;
        CREATE TRIGGER buy_range_width_takes_inserts_alone_on_removal BEFORE DELETE ON buy_range_width
        BEGIN SELECT RAISE(ABORT, 'buy_range_width takes inserts alone.'); END;
    ";

    // The researcher's week: each setup's asks of the local model on each round, up to three, with its prompt, its outcome
    // and its answer as sent; each setup's failure list over the early years and the nights since the restart, a row a reading and end of its
    // tenths; and each idea it answered, its line, its sentence and what became of it, tested with the notebook's row, held
    // already or waiting for next week. Every table takes inserts alone, so an idea's week stands as it was found.
    // see: The researcher reads each rule's failure list over the early years and the nights since the restart, and the later years as one word
    const string CreateResearch = @"
        CREATE TABLE research_ask (
            run_id       TEXT NOT NULL,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT NOT NULL,
            round        INTEGER NOT NULL CHECK (round IN (1, 2)),
            ask          INTEGER NOT NULL CHECK (ask BETWEEN 1 AND 3),
            prompt_key   TEXT NOT NULL,
            pin          INTEGER NOT NULL,
            version      TEXT NOT NULL,
            prompt       TEXT NOT NULL,
            outcome      TEXT NOT NULL CHECK (outcome IN ('answered', 'refused')),
            cause        TEXT,
            answer       TEXT,
            seconds      REAL,
            asked_at     TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, round, ask)
        ) STRICT;

        CREATE TABLE research_failure (
            run_id         TEXT NOT NULL,
            index_code     TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family         TEXT NOT NULL,
            population     TEXT NOT NULL CHECK (population IN ('early', 'live')),
            reading        TEXT NOT NULL,
            highest        INTEGER NOT NULL CHECK (highest IN (0, 1)),
            picks          INTEGER NOT NULL,
            losers         INTEGER NOT NULL,
            in_band        INTEGER NOT NULL,
            losers_in_band INTEGER NOT NULL,
            PRIMARY KEY (run_id, index_code, family, population, reading, highest)
        ) STRICT;

        CREATE TABLE research_idea (
            run_id       TEXT NOT NULL,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT NOT NULL,
            rank         INTEGER NOT NULL,
            line         TEXT NOT NULL,
            reason       TEXT NOT NULL,
            outcome      TEXT NOT NULL CHECK (outcome IN ('tested', 'held', 'waiting')),
            notebook_id  INTEGER,
            written_at   TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, rank)
        ) STRICT;

        CREATE TRIGGER research_ask_takes_inserts_alone_on_change BEFORE UPDATE ON research_ask
        BEGIN SELECT RAISE(ABORT, 'research_ask takes inserts alone.'); END;
        CREATE TRIGGER research_ask_takes_inserts_alone_on_removal BEFORE DELETE ON research_ask
        BEGIN SELECT RAISE(ABORT, 'research_ask takes inserts alone.'); END;
        CREATE TRIGGER research_failure_takes_inserts_alone_on_change BEFORE UPDATE ON research_failure
        BEGIN SELECT RAISE(ABORT, 'research_failure takes inserts alone.'); END;
        CREATE TRIGGER research_failure_takes_inserts_alone_on_removal BEFORE DELETE ON research_failure
        BEGIN SELECT RAISE(ABORT, 'research_failure takes inserts alone.'); END;
        CREATE TRIGGER research_idea_takes_inserts_alone_on_change BEFORE UPDATE ON research_idea
        BEGIN SELECT RAISE(ABORT, 'research_idea takes inserts alone: a later week is a row of its own.'); END;
        CREATE TRIGGER research_idea_takes_inserts_alone_on_removal BEFORE DELETE ON research_idea
        BEGIN SELECT RAISE(ABORT, 'research_idea takes inserts alone.'); END;
    ";

    // The notebook rebuilt as a strict table, so a value of the wrong type is refused: its triggers dropped with it, its rows
    // copied across first in the order written, and the triggers made again on the new table.
    // see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
    const string NotebookStrict = @"
        CREATE TABLE notebook_rebuilt (
            id           INTEGER PRIMARY KEY,
            entered_at   TEXT NOT NULL,
            source       TEXT NOT NULL CHECK (source IN ('the researcher', 'the monthly run', 'a search over the long history', 'a plan test', 'the operator', 'the idea box', 'the picker')),
            source_key   TEXT UNIQUE,
            index_code   TEXT CHECK (index_code IS NULL OR index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT,
            words        TEXT NOT NULL,
            line         TEXT,
            built_on     TEXT,
            early_picks  INTEGER,
            early_edge   REAL,
            late_picks   INTEGER,
            late_edge    REAL,
            blocks       INTEGER,
            adjusted     REAL,
            bar          REAL,
            verdict      TEXT NOT NULL CHECK (verdict IN ('passed', 'near miss', 'failed', 'waiting')),
            why          TEXT NOT NULL,
            tested_on    TEXT,
            run_id       TEXT NOT NULL
        ) STRICT;

        INSERT INTO notebook_rebuilt (id, entered_at, source, source_key, index_code, family, words, line, built_on, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id)
        SELECT id, entered_at, source, source_key, index_code, family, words, line, built_on, early_picks, early_edge, late_picks, late_edge, blocks, adjusted, bar, verdict, why, tested_on, run_id
        FROM notebook ORDER BY id;

        DROP TABLE notebook;
        ALTER TABLE notebook_rebuilt RENAME TO notebook;

        CREATE INDEX notebook_line ON notebook (line);

        CREATE TRIGGER notebook_takes_inserts_alone_on_change
        BEFORE UPDATE ON notebook
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: an idea tested again is a row of its own.');
        END;

        CREATE TRIGGER notebook_takes_inserts_alone_on_removal
        BEFORE DELETE ON notebook
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: nothing is deleted from it.');
        END;

        CREATE TRIGGER notebook_takes_inserts_alone_on_replace
        BEFORE INSERT ON notebook
        WHEN EXISTS (SELECT 1 FROM notebook WHERE id = NEW.id OR (NEW.source_key IS NOT NULL AND source_key = NEW.source_key))
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: a row it holds is never written over.');
        END;
    ";

    // The background variants a full family has no room for: each with the live rule it moves from, the moves and the session
    // it is walked from; and each of the live rule's orders since, walked again under the variant's floor once it has ended.
    // Both take inserts alone, so a waiting variant's record stands as it was walked when a slot frees and it registers.
    // see: A background variant a full family has no room for is walked each night from its live rule's own orders and registers in the first slot that frees
    const string CreateWaitingVariants = @"
        CREATE TABLE waiting_variant (
            id           INTEGER PRIMARY KEY,
            candidate    TEXT NOT NULL UNIQUE,
            live         TEXT NOT NULL,
            evaluator    TEXT NOT NULL,
            moves        TEXT NOT NULL,
            walked_from  TEXT NOT NULL,
            entered_at   TEXT NOT NULL,
            evidence     TEXT NOT NULL,
            run_id       TEXT NOT NULL
        ) STRICT;

        CREATE TABLE waiting_variant_trade (
            waiting_id    INTEGER NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            ended_on      TEXT NOT NULL,
            filled_on     TEXT,
            fill          TEXT,
            result        REAL,
            live_result   REAL,
            under_floor   INTEGER NOT NULL CHECK (under_floor IN (0, 1)),
            run_id        TEXT NOT NULL,
            PRIMARY KEY (waiting_id, session_date, ticker)
        ) STRICT;

        CREATE TRIGGER waiting_variant_takes_inserts_alone_on_change BEFORE UPDATE ON waiting_variant
        BEGIN SELECT RAISE(ABORT, 'waiting_variant takes inserts alone.'); END;
        CREATE TRIGGER waiting_variant_takes_inserts_alone_on_removal BEFORE DELETE ON waiting_variant
        BEGIN SELECT RAISE(ABORT, 'waiting_variant takes inserts alone.'); END;
        CREATE TRIGGER waiting_variant_trade_takes_inserts_alone_on_change BEFORE UPDATE ON waiting_variant_trade
        BEGIN SELECT RAISE(ABORT, 'waiting_variant_trade takes inserts alone: a trade is written once it has ended.'); END;
        CREATE TRIGGER waiting_variant_trade_takes_inserts_alone_on_removal BEFORE DELETE ON waiting_variant_trade
        BEGIN SELECT RAISE(ABORT, 'waiting_variant_trade takes inserts alone.'); END;
    ";

    // The reviewer: what history expected of each pick a family listed on a night and of each member its random draw took
    // under the same family's plan, written once and taking inserts alone.
    // see: The reviewer matches each pick among the past cases like it that closed before its night, and a seeded draw of the night's members the same way
    const string CreateReview = @"
        CREATE TABLE review (
            night       TEXT NOT NULL,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            kind        TEXT NOT NULL CHECK (kind IN ('pick', 'random')),
            ticker      TEXT NOT NULL,
            cases       INTEGER,
            reached     INTEGER,
            mean        REAL,
            matched_on  TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (night, index_code, family, kind, ticker)
        ) STRICT;

        CREATE TRIGGER review_takes_inserts_alone_on_change BEFORE UPDATE ON review
        BEGIN SELECT RAISE(ABORT, 'review takes inserts alone.'); END;
        CREATE TRIGGER review_takes_inserts_alone_on_removal BEFORE DELETE ON review
        BEGIN SELECT RAISE(ABORT, 'review takes inserts alone.'); END;
    ";

    // The trained partner: each run of it on an index, its rows, its check and its trees whole; and each cell of the tables
    // read off it, which readings mattered most and each reading's and the best two's fifths with their cases. Each takes
    // inserts alone.
    // see: The trained partner learns each index's members over 2005 to 2014 and is checked on 2015 to 2018, and its tables name no stock and read nothing from 2019
    const string CreatePartner = @"
        CREATE TABLE partner_run (
            run_id        TEXT PRIMARY KEY,
            index_code    TEXT NOT NULL,
            trained_rows  INTEGER NOT NULL,
            checked_rows  INTEGER NOT NULL,
            spread        REAL,
            model_hash    TEXT,
            model         TEXT,
            ran_at        TEXT NOT NULL
        ) STRICT;

        CREATE TABLE partner_cell (
            id            INTEGER PRIMARY KEY,
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('importance', 'table', 'grid')),
            reading       TEXT NOT NULL,
            fifth         INTEGER,
            second        TEXT,
            second_fifth  INTEGER,
            cases         INTEGER,
            figure        REAL
        ) STRICT;

        CREATE TRIGGER partner_run_takes_inserts_alone_on_change BEFORE UPDATE ON partner_run
        BEGIN SELECT RAISE(ABORT, 'partner_run takes inserts alone.'); END;
        CREATE TRIGGER partner_run_takes_inserts_alone_on_removal BEFORE DELETE ON partner_run
        BEGIN SELECT RAISE(ABORT, 'partner_run takes inserts alone.'); END;
        CREATE TRIGGER partner_cell_takes_inserts_alone_on_change BEFORE UPDATE ON partner_cell
        BEGIN SELECT RAISE(ABORT, 'partner_cell takes inserts alone.'); END;
        CREATE TRIGGER partner_cell_takes_inserts_alone_on_removal BEFORE DELETE ON partner_cell
        BEGIN SELECT RAISE(ABORT, 'partner_cell takes inserts alone.'); END;
    ";

    // The reading recipes: each recipe entered, its canonical line once; each run of one on an index, with what it wrote;
    // each member's figure of it on each session, written once a run has worked it; and each piece of data a recipe asked
    // for that the store lacks, listed once for the operator. Each takes inserts alone.
    // see: A reading recipe is a closed set of operations over stored fields and is kept apart from the pinned catalogue
    const string CreateRecipes = @"
        CREATE TABLE recipe (
            id          INTEGER PRIMARY KEY,
            line        TEXT NOT NULL UNIQUE,
            words       TEXT NOT NULL,
            source      TEXT NOT NULL,
            entered_at  TEXT NOT NULL,
            run_id      TEXT NOT NULL
        ) STRICT;

        CREATE TABLE recipe_run (
            recipe_id      INTEGER NOT NULL,
            index_code     TEXT NOT NULL,
            figures        INTEGER NOT NULL,
            members        INTEGER NOT NULL,
            first_session  TEXT,
            last_session   TEXT,
            checked        INTEGER NOT NULL,
            ran_at         TEXT NOT NULL,
            run_id         TEXT NOT NULL,
            PRIMARY KEY (recipe_id, index_code)
        ) STRICT;

        CREATE TABLE recipe_reading (
            recipe_id     INTEGER NOT NULL,
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            value         REAL NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (recipe_id, index_code, session_date, ticker)
        ) STRICT, WITHOUT ROWID;

        CREATE TABLE data_request (
            id          INTEGER PRIMARY KEY,
            need        TEXT NOT NULL UNIQUE,
            line        TEXT NOT NULL,
            words       TEXT NOT NULL,
            source      TEXT NOT NULL,
            entered_at  TEXT NOT NULL,
            run_id      TEXT NOT NULL
        ) STRICT;

        CREATE TRIGGER recipe_takes_inserts_alone_on_change BEFORE UPDATE ON recipe
        BEGIN SELECT RAISE(ABORT, 'recipe takes inserts alone.'); END;
        CREATE TRIGGER recipe_takes_inserts_alone_on_removal BEFORE DELETE ON recipe
        BEGIN SELECT RAISE(ABORT, 'recipe takes inserts alone.'); END;
        CREATE TRIGGER recipe_run_takes_inserts_alone_on_change BEFORE UPDATE ON recipe_run
        BEGIN SELECT RAISE(ABORT, 'recipe_run takes inserts alone.'); END;
        CREATE TRIGGER recipe_run_takes_inserts_alone_on_removal BEFORE DELETE ON recipe_run
        BEGIN SELECT RAISE(ABORT, 'recipe_run takes inserts alone.'); END;
        CREATE TRIGGER recipe_reading_takes_inserts_alone_on_change BEFORE UPDATE ON recipe_reading
        BEGIN SELECT RAISE(ABORT, 'recipe_reading takes inserts alone: a figure is written once its run has worked it.'); END;
        CREATE TRIGGER recipe_reading_takes_inserts_alone_on_removal BEFORE DELETE ON recipe_reading
        BEGIN SELECT RAISE(ABORT, 'recipe_reading takes inserts alone.'); END;
        CREATE TRIGGER data_request_takes_inserts_alone_on_change BEFORE UPDATE ON data_request
        BEGIN SELECT RAISE(ABORT, 'data_request takes inserts alone.'); END;
        CREATE TRIGGER data_request_takes_inserts_alone_on_removal BEFORE DELETE ON data_request
        BEGIN SELECT RAISE(ABORT, 'data_request takes inserts alone.'); END;
    ";

    // The survivors: each idea the one tester passed, with the line and the early years' cut points it is walked by; each
    // state it reaches in order, queued, registered as its setup's variant under a name or retired, with why; and each pick
    // it was walked to on a night it queued, its plan worked from the night's close and typical move. Every table takes
    // inserts alone, so a survivor's record before its registration stands as it was walked.
    // see: A survivor that has to queue is walked each night as a record drawn among no buys and carries it when a slot opens
    const string CreateSurvivors = @"
        CREATE TABLE survivor (
            id           INTEGER PRIMARY KEY,
            notebook_id  INTEGER NOT NULL UNIQUE,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT NOT NULL,
            line         TEXT NOT NULL,
            cuts         TEXT NOT NULL,
            passed_on    TEXT NOT NULL,
            entered_at   TEXT NOT NULL,
            run_id       TEXT NOT NULL
        ) STRICT;

        CREATE TABLE survivor_state (
            survivor_id  INTEGER NOT NULL,
            at           TEXT NOT NULL,
            state        TEXT NOT NULL CHECK (state IN ('queued', 'registered', 'retired')),
            candidate    TEXT,
            why          TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            PRIMARY KEY (survivor_id, at, state)
        ) STRICT;

        CREATE TABLE survivor_pick (
            survivor_id  INTEGER NOT NULL,
            session_date TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            last_close   TEXT NOT NULL,
            typical_move REAL NOT NULL,
            run_id       TEXT NOT NULL,
            PRIMARY KEY (survivor_id, session_date, ticker)
        ) STRICT;

        CREATE TRIGGER survivor_takes_inserts_alone_on_change BEFORE UPDATE ON survivor
        BEGIN SELECT RAISE(ABORT, 'survivor takes inserts alone.'); END;
        CREATE TRIGGER survivor_takes_inserts_alone_on_removal BEFORE DELETE ON survivor
        BEGIN SELECT RAISE(ABORT, 'survivor takes inserts alone.'); END;
        CREATE TRIGGER survivor_state_takes_inserts_alone_on_change BEFORE UPDATE ON survivor_state
        BEGIN SELECT RAISE(ABORT, 'survivor_state takes inserts alone: a new state is a row of its own.'); END;
        CREATE TRIGGER survivor_state_takes_inserts_alone_on_removal BEFORE DELETE ON survivor_state
        BEGIN SELECT RAISE(ABORT, 'survivor_state takes inserts alone.'); END;
        CREATE TRIGGER survivor_pick_takes_inserts_alone_on_change BEFORE UPDATE ON survivor_pick
        BEGIN SELECT RAISE(ABORT, 'survivor_pick takes inserts alone.'); END;
        CREATE TRIGGER survivor_pick_takes_inserts_alone_on_removal BEFORE DELETE ON survivor_pick
        BEGIN SELECT RAISE(ABORT, 'survivor_pick takes inserts alone.'); END;
    ";

    // The notebook: every idea ever tested, from any source, a row an idea, in plain words and as its grammar line where the
    // grammar can write it, with what it was built on, its figures on the early and the later years, its verdict and why.
    // Its triggers refuse an update and a delete, so what an idea came to stays as it was found; an idea tested again is a
    // row of its own. A row filled from a store's own run carries that row's key, so a fill run twice writes nothing twice.
    // see: Every idea from any source is tested by the one tester and kept in a notebook nothing is deleted from
    const string CreateNotebook = @"
        CREATE TABLE notebook (
            id           INTEGER PRIMARY KEY,
            entered_at   TEXT NOT NULL,
            source       TEXT NOT NULL CHECK (source IN ('the researcher', 'the monthly run', 'a search over the long history', 'a plan test', 'the operator', 'the idea box', 'the picker')),
            source_key   TEXT UNIQUE,
            index_code   TEXT CHECK (index_code IS NULL OR index_code IN ('GSPC', 'MID', 'SML')),
            family       TEXT,
            words        TEXT NOT NULL,
            line         TEXT,
            built_on     TEXT,
            early_picks  INTEGER,
            early_edge   REAL,
            late_picks   INTEGER,
            late_edge    REAL,
            blocks       INTEGER,
            adjusted     REAL,
            bar          REAL,
            verdict      TEXT NOT NULL CHECK (verdict IN ('passed', 'near miss', 'failed', 'waiting')),
            why          TEXT NOT NULL,
            tested_on    TEXT,
            run_id       TEXT NOT NULL
        );

        CREATE INDEX notebook_line ON notebook (line);

        CREATE TRIGGER notebook_takes_inserts_alone_on_change
        BEFORE UPDATE ON notebook
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: an idea tested again is a row of its own.');
        END;

        CREATE TRIGGER notebook_takes_inserts_alone_on_removal
        BEFORE DELETE ON notebook
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: nothing is deleted from it.');
        END;

        CREATE TRIGGER notebook_takes_inserts_alone_on_replace
        BEFORE INSERT ON notebook
        WHEN EXISTS (SELECT 1 FROM notebook WHERE id = NEW.id OR (NEW.source_key IS NOT NULL AND source_key = NEW.source_key))
        BEGIN
            SELECT RAISE(ABORT, 'notebook takes inserts alone: a row it holds is never written over.');
        END;
    ";

    // From 24.24 the picker within each index. Its facts gain their field list's version in their key, so a night written
    // under a new list keeps the earlier list's rows for the picks made under it; its runs gain the index each ran for and
    // where its version stood there, both empty on a run across the three indices before 24.24, and a night a version past
    // its index's running one could not be held to is written "not run"; and its picks are keyed by their run, holding every
    // member its second round ranked, each marked where it is in the best quarter its version takes, "a fixed 5" taking
    // them all. Each table is rebuilt with its rows copied across first, the picks before 24.24 each in its version's take.
    // see: The AI stock picker picks within each index, the best quarter of the stocks it marks and at most 5
    const string PickWithinEachIndex = @"
        CREATE TABLE judge_fact_rebuilt (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            version       TEXT NOT NULL,
            fields        TEXT NOT NULL,
            row_text      TEXT NOT NULL,
            sheet_text    TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, ticker, version)
        ) STRICT;

        INSERT INTO judge_fact_rebuilt (index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id)
        SELECT index_code, session_date, ticker, version, fields, row_text, sheet_text, written_at, run_id FROM judge_fact;

        DROP TABLE judge_fact;

        ALTER TABLE judge_fact_rebuilt RENAME TO judge_fact;

        CREATE TABLE judge_run_rebuilt (
            run_id          TEXT NOT NULL PRIMARY KEY,
            session_date    TEXT NOT NULL,
            fact_version    TEXT NOT NULL,
            pin_id          INTEGER,
            seed            INTEGER NOT NULL,
            outcome         TEXT NOT NULL CHECK (outcome IN ('picked', 'none', 'missed', 'refused', 'failed', 'not run')),
            started_at      TEXT NOT NULL,
            ended_at        TEXT NOT NULL,
            screened        INTEGER NOT NULL,
            kept            INTEGER NOT NULL,
            asks            INTEGER NOT NULL,
            asks_failed     INTEGER NOT NULL,
            detail          TEXT NOT NULL,
            index_code      TEXT,
            standing        TEXT CHECK (standing IN ('running', 'replaced', 'paper'))
        ) STRICT;

        INSERT INTO judge_run_rebuilt (run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail)
        SELECT run_id, session_date, fact_version, pin_id, seed, outcome, started_at, ended_at, screened, kept, asks, asks_failed, detail FROM judge_run;

        DROP TABLE judge_run;

        ALTER TABLE judge_run_rebuilt RENAME TO judge_run;

        CREATE INDEX judge_run_session ON judge_run (session_date);

        CREATE TABLE judge_pick_rebuilt (
            session_date      TEXT NOT NULL,
            rank              INTEGER NOT NULL,
            run_id            TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            hold              TEXT NOT NULL,
            take_profit       TEXT NOT NULL,
            reason            TEXT NOT NULL,
            last_close        TEXT NOT NULL,
            typical_move      REAL NOT NULL,
            stop              TEXT NOT NULL,
            target            TEXT NOT NULL,
            give_up_distance  TEXT,
            fields            TEXT,
            in_quarter        INTEGER NOT NULL DEFAULT 1 CHECK (in_quarter IN (0, 1)),
            PRIMARY KEY (run_id, rank)
        ) STRICT;

        INSERT INTO judge_pick_rebuilt (session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields)
        SELECT session_date, rank, run_id, index_code, ticker, hold, take_profit, reason, last_close, typical_move, stop, target, give_up_distance, fields FROM judge_pick;

        DROP TABLE judge_pick;

        ALTER TABLE judge_pick_rebuilt RENAME TO judge_pick;
    ";

    // The operator's presses on the case for promotion, Promote, Keep or Undo, each a row the read surface inserts and never
    // edits; and the night's answer to each, the swap it wrote at its start or why it wrote none, with the records each account
    // carries across it.
    // see: A promotion swaps a running revision and its variant at the start of the next night that runs, each carrying its own record
    const string CreatePromotionSwaps = @"
        CREATE TABLE promotion_press (
            id          INTEGER PRIMARY KEY,
            index_code  TEXT    NOT NULL,
            family      TEXT    NOT NULL,
            variant     TEXT    NOT NULL,
            press       TEXT    NOT NULL CHECK (press IN ('promote', 'keep', 'undo')),
            undoes      INTEGER,
            month       TEXT,
            pressed_at  TEXT    NOT NULL
        ) STRICT;

        CREATE TABLE promotion_swap (
            press_id      INTEGER PRIMARY KEY,
            index_code    TEXT    NOT NULL,
            family        TEXT    NOT NULL,
            applied       INTEGER NOT NULL,
            words         TEXT    NOT NULL,
            revision      INTEGER,
            promoted      TEXT,
            running       TEXT,
            replaced      TEXT,
            carries       TEXT,
            night         TEXT    NOT NULL,
            swapped_at    TEXT    NOT NULL,
            run_id        TEXT    NOT NULL
        ) STRICT;
    ";

    // Each case standing at a monthly run, a variant meeting the rule against its running revision on an index, stored with
    // its figures by the monthly run whether or not the page is read; and the local model's case for and case against over a
    // case's figures, asked once for each figures a later run stores changed, a reply refused kept with its cause and the
    // earlier words kept as the case's history.
    // see: The monthly run stores each case standing from Paper trading's accounts in Core, and the local run writes its words
    const string CreatePromotionCases = @"
        CREATE TABLE promotion_case (
            month        TEXT NOT NULL,
            index_code   TEXT NOT NULL,
            family       TEXT NOT NULL,
            variant      TEXT NOT NULL,
            night        TEXT NOT NULL,
            figures      TEXT NOT NULL,
            figures_key  TEXT NOT NULL,
            stored_at    TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            PRIMARY KEY (month, index_code, family, variant)
        ) STRICT;

        CREATE TABLE promotion_case_words (
            index_code     TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            variant        TEXT    NOT NULL,
            figures_key    TEXT    NOT NULL,
            pin            INTEGER NOT NULL,
            version        TEXT    NOT NULL,
            outcome        TEXT    NOT NULL,
            cause          TEXT,
            for_words      TEXT,
            against_words  TEXT,
            answer         TEXT,
            model          TEXT    NOT NULL,
            seconds        REAL,
            asked_at       TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, variant, figures_key)
        ) STRICT;
    ";

    // Every member's readings on every session from 2005, a row a member an index a session with the members as they stood,
    // in `ledger_reading`'s form: worked by the build where no night stored the session, and the night's own rows copied where
    // one did; and each index's years counted, which the History page draws. Written by the setup ledger alone.
    // see: The readings for every stock on every session are built once before the reviewer, the picker's comparison reading the same plan on every stock until then
    const string CreateSessionReadings = @"
        CREATE TABLE session_reading (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            readings      TEXT NOT NULL,
            pin           TEXT NOT NULL,
            source        TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        CREATE TABLE session_reading_year (
            index_code     TEXT    NOT NULL,
            year           INTEGER NOT NULL,
            rows           INTEGER NOT NULL,
            sessions       INTEGER NOT NULL,
            night_sessions INTEGER NOT NULL,
            first_session  TEXT    NOT NULL,
            last_session   TEXT    NOT NULL,
            counted_at     TEXT    NOT NULL,
            PRIMARY KEY (index_code, year)
        ) STRICT;
    ";

    // From 24.14 the keys of the three to five facts of its sheet each of the judge's picks named as deciding it, in the order
    // named; null on a pick made before the judge named its facts.
    // see: Each of the picker's picks names the three to five facts that decided it, and a pick naming none or one its sheet lacks is refused
    const string AddJudgeFields = @"
        ALTER TABLE judge_pick ADD COLUMN fields TEXT;
    ";

    // From 24.12 the two lines a filer's operating income falls back to where it files none, income before taxes and costs and
    // expenses, as first filed, kept apart from filed_fact and its pinned concepts so that no rule, ledger reading or gate
    // reads them: only the cards' business word, the entry check's cover line and the report's margins do.
    // see: Where operating income is not filed a reading takes income before taxes plus interest expense, else revenue less costs and expenses
    const string CreateFallbackFacts = @"
        CREATE TABLE fallback_fact (
            cik           TEXT NOT NULL,
            concept       TEXT NOT NULL,
            period_start  TEXT NOT NULL,
            period_end    TEXT NOT NULL,
            dollars       TEXT NOT NULL,
            filed         TEXT NOT NULL,
            form          TEXT NOT NULL,
            accession     TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (cik, concept, period_start, period_end)
        ) STRICT;
    ";

    // From 24.4 the AI stock picker's nightly picks: its pin, the model, its file and window from the reading pin it was written
    // under with the judge's prompt version, append-only; one run row a night it ran for, its outcome among them a night
    // missed; every question it asked and what came back, append-only; and its picks, up to 5 a night ranked, each with the
    // hold and take-profit it chose, its reason and the prices code worked from the last close. All four written by the
    // judge's picker alone, and no rule reads any.
    // see: The AI stock picker picks straight after the night under the local model's lock, its picks stored before the next open or shown as missed
    const string CreateJudgePicks = @"
        CREATE TABLE judge_pin (
            id              INTEGER PRIMARY KEY,
            reading_pin_id  INTEGER NOT NULL,
            model           TEXT NOT NULL,
            file            TEXT NOT NULL,
            sha256          TEXT NOT NULL,
            size            INTEGER NOT NULL,
            modified        TEXT NOT NULL,
            context         INTEGER NOT NULL,
            prompt_version  TEXT NOT NULL,
            written_at      TEXT NOT NULL
        ) STRICT;

        CREATE TABLE judge_run (
            run_id          TEXT NOT NULL PRIMARY KEY,
            session_date    TEXT NOT NULL,
            fact_version    TEXT NOT NULL,
            pin_id          INTEGER,
            seed            INTEGER NOT NULL,
            outcome         TEXT NOT NULL CHECK (outcome IN ('picked', 'none', 'missed', 'refused', 'failed')),
            started_at      TEXT NOT NULL,
            ended_at        TEXT NOT NULL,
            screened        INTEGER NOT NULL,
            kept            INTEGER NOT NULL,
            asks            INTEGER NOT NULL,
            asks_failed     INTEGER NOT NULL,
            detail          TEXT NOT NULL
        ) STRICT;

        CREATE INDEX judge_run_session ON judge_run (session_date);

        CREATE TABLE judge_ask (
            run_id      TEXT NOT NULL,
            round       TEXT NOT NULL CHECK (round IN ('screen', 'pick')),
            batch       INTEGER NOT NULL,
            attempt     INTEGER NOT NULL,
            outcome     TEXT NOT NULL CHECK (outcome IN ('answered', 'unreadable', 'refused')),
            cause       TEXT,
            answer      TEXT,
            model       TEXT,
            asked_at    TEXT NOT NULL,
            PRIMARY KEY (run_id, round, batch, attempt)
        ) STRICT;

        CREATE TABLE judge_pick (
            session_date      TEXT NOT NULL,
            rank              INTEGER NOT NULL,
            run_id            TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            hold              TEXT NOT NULL,
            take_profit       TEXT NOT NULL,
            reason            TEXT NOT NULL,
            last_close        TEXT NOT NULL,
            typical_move      REAL NOT NULL,
            stop              TEXT NOT NULL,
            target            TEXT NOT NULL,
            give_up_distance  TEXT,
            PRIMARY KEY (session_date, rank)
        ) STRICT;
    ";

    // From 24.3 the AI stock picker's facts of each night, a member's short row and full sheet as the judge is shown them under the
    // field list's version, written by the judge's fact writer alone, a night written again replacing its own rows; and the
    // naming test's answers, one row a member and round asked, append-only, written by the naming test alone. No rule reads
    // either.
    // see: The AI stock picker sees the fields the operator approved and nothing that names a company, a date or a price
    const string CreateJudgeFacts = @"
        CREATE TABLE judge_fact (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            version       TEXT NOT NULL,
            fields        TEXT NOT NULL,
            row_text      TEXT NOT NULL,
            sheet_text    TEXT NOT NULL,
            written_at    TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        CREATE TABLE judge_naming (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            version       TEXT NOT NULL,
            round         TEXT NOT NULL CHECK (round IN ('row', 'sheet')),
            index_code    TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            seed          INTEGER NOT NULL,
            outcome       TEXT NOT NULL CHECK (outcome IN ('answered', 'refused')),
            answer        TEXT,
            named         INTEGER NOT NULL CHECK (named IN (0, 1)),
            model         TEXT,
            asked_at      TEXT NOT NULL,
            PRIMARY KEY (run_id, round, index_code, ticker)
        ) STRICT;
    ";

    // On the operator's answer of 2026-11-17, item 6, each member's company name as the provider's symbol list spells it in
    // full, the newest read standing, written by the names refresh alone once a week in the off-peak run.
    // see: A member's company is named as the provider's symbol list spells it, read once a week outside the night
    const string CreateListedName = @"
        CREATE TABLE listed_name (
            ticker   TEXT NOT NULL PRIMARY KEY,
            name     TEXT NOT NULL,
            read_on  TEXT NOT NULL,
            run_id   TEXT NOT NULL
        );
    ";

    // On the operator's answer of 2026-11-17 the live S&P 400 and 600 heavyweights rules' own holdings bought before the rules
    // restart take their book's exit from their own buy, as the page's book took it at clause 5 of 2026-11-14, and carry the
    // night it was added; each row kept and the new column null for one placed with its exit.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    const string AddRuleExitAdded = @"
        ALTER TABLE index_heavyweight_rule_holding ADD COLUMN exit_added_on TEXT;
    ";

    // From the 23.10 correction of 2026-11-16: the Quality and Fundamentals books' holdings sold at a close under their stop or at
    // their take-profit, on the operator's order of 2026-11-14, which the two tables' end reasons admit only once rebuilt, since
    // SQLite cannot change a check in place, every row and every column copied across before the old table goes.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    const string AdmitTheBookExits = @"
        CREATE TABLE quality_holding_rebuilt (
            rule              TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            chosen_on         TEXT NOT NULL,
            buy_close         TEXT NOT NULL,
            bought_on         TEXT,
            fill              TEXT,
            gap               REAL,
            bench_gap         REAL,
            members           INTEGER,
            growth            REAL NOT NULL,
            through           TEXT NOT NULL,
            ended_on          TEXT,
            sale              TEXT,
            end_reason        TEXT NOT NULL CHECK (end_reason IN ('open', 'no longer qualifies', 'left the index', 'under its 200-day average', 'a close under its stop', 'took profit')),
            result            REAL,
            benchmark         REAL,
            cost              REAL,
            edge              REAL,
            stop              TEXT,
            take_profit       TEXT,
            take_profit_from  TEXT,
            half_sold_on      TEXT,
            exit_added_on     TEXT,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO quality_holding_rebuilt (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on)
        SELECT rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on FROM quality_holding;

        DROP TABLE quality_holding;

        ALTER TABLE quality_holding_rebuilt RENAME TO quality_holding;

        CREATE TABLE improving_trade_rebuilt (
            rule              TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            ticker            TEXT NOT NULL,
            chosen_on         TEXT NOT NULL,
            filed             TEXT NOT NULL,
            released          TEXT,
            passed_checks     INTEGER NOT NULL,
            applied           INTEGER NOT NULL,
            before_passed     INTEGER NOT NULL,
            before_applied    INTEGER NOT NULL,
            buy_close         TEXT NOT NULL,
            bought_on         TEXT,
            fill              TEXT,
            gap               REAL,
            bench_gap         REAL,
            members           INTEGER,
            growth            REAL NOT NULL,
            through           TEXT NOT NULL,
            sessions          INTEGER NOT NULL,
            ended_on          TEXT,
            sale              TEXT,
            end_reason        TEXT NOT NULL CHECK (end_reason IN ('open', 'score fell', 'time limit', 'left the index', 'under its 200-day average', 'a close under its stop', 'took profit')),
            result            REAL,
            benchmark         REAL,
            cost              REAL,
            edge              REAL,
            stop              TEXT,
            take_profit       TEXT,
            take_profit_from  TEXT,
            half_sold_on      TEXT,
            exit_added_on     TEXT,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO improving_trade_rebuilt (rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on)
        SELECT rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge, stop, take_profit, take_profit_from, half_sold_on, exit_added_on FROM improving_trade;

        DROP TABLE improving_trade;

        ALTER TABLE improving_trade_rebuilt RENAME TO improving_trade;
    ";

    // On the operator's ruling of 2026-11-15 on the shapes a live book's record box in points a month: its months at the exit it
    // trades from the year after its exit was chosen through the newest session the run read, written by the books' test.
    // see: A book's record box reads its months at the exit it trades in points a month from the year after its exit was chosen
    const string CreateBookRecord = @"
        CREATE TABLE book_record (
            run_id TEXT NOT NULL,
            index_code TEXT NOT NULL,
            family TEXT NOT NULL,
            rule TEXT NOT NULL,
            exit_words TEXT NOT NULL,
            from_year INTEGER NOT NULL,
            through TEXT NOT NULL,
            months INTEGER NOT NULL,
            points REAL,
            PRIMARY KEY (run_id, index_code, family, rule)
        );
    ";

    // On the operator's ruling of 2026-11-14 on the books a holding selling half at its take-profit carries the night its first half
    // sold there, and on their clause 5 a live holding bought before the rules restart the night its stop and take-profit were
    // added; each row kept and the new columns null for one selling no half or none yet, and for one placed with its exit.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    const string AddHalfSold = @"
        ALTER TABLE heavyweight_holding ADD COLUMN half_sold_on TEXT;
        ALTER TABLE heavyweight_rule_holding ADD COLUMN half_sold_on TEXT;
        ALTER TABLE quality_holding ADD COLUMN half_sold_on TEXT;
        ALTER TABLE improving_trade ADD COLUMN half_sold_on TEXT;
        ALTER TABLE heavyweight_holding ADD COLUMN exit_added_on TEXT;
        ALTER TABLE index_heavyweight_holding ADD COLUMN exit_added_on TEXT;
        ALTER TABLE quality_holding ADD COLUMN exit_added_on TEXT;
        ALTER TABLE improving_trade ADD COLUMN exit_added_on TEXT;
    ";

    // From the operator's order of 2026-11-14 a book's holding and a Fundamentals trade carry the stop placed under their buy,
    // the price they take profit at and where it came from; each row kept and the new columns null for one bought before.
    // see: Each rule takes profit in the shape its test chose on the early years, never at the nearest price it turned down at
    const string AddBookExits = @"
        ALTER TABLE heavyweight_holding ADD COLUMN stop TEXT;
        ALTER TABLE heavyweight_holding ADD COLUMN take_profit TEXT;
        ALTER TABLE heavyweight_holding ADD COLUMN take_profit_from TEXT;
        ALTER TABLE heavyweight_rule_holding ADD COLUMN stop TEXT;
        ALTER TABLE heavyweight_rule_holding ADD COLUMN take_profit TEXT;
        ALTER TABLE heavyweight_rule_holding ADD COLUMN take_profit_from TEXT;
        ALTER TABLE index_heavyweight_holding ADD COLUMN stop TEXT;
        ALTER TABLE index_heavyweight_holding ADD COLUMN take_profit TEXT;
        ALTER TABLE index_heavyweight_holding ADD COLUMN take_profit_from TEXT;
        ALTER TABLE index_heavyweight_rule_holding ADD COLUMN stop TEXT;
        ALTER TABLE index_heavyweight_rule_holding ADD COLUMN take_profit TEXT;
        ALTER TABLE index_heavyweight_rule_holding ADD COLUMN take_profit_from TEXT;
        ALTER TABLE quality_holding ADD COLUMN stop TEXT;
        ALTER TABLE quality_holding ADD COLUMN take_profit TEXT;
        ALTER TABLE quality_holding ADD COLUMN take_profit_from TEXT;
        ALTER TABLE improving_trade ADD COLUMN stop TEXT;
        ALTER TABLE improving_trade ADD COLUMN take_profit TEXT;
        ALTER TABLE improving_trade ADD COLUMN take_profit_from TEXT;
        ALTER TABLE decision_card ADD COLUMN take_profit_from TEXT;
        ALTER TABLE decision_card ADD COLUMN held_again TEXT;
    ";

    // From 23.10's second part the entry check's readings, a column a reading after every column before them on both ledgers,
    // each row kept and the new columns null until a build or a night writes them.
    // see: The entry check's readings join the ledger's catalogue at the second restart, read as of each setup's session
    const string AddEntryReadings = @"
        ALTER TABLE setup ADD COLUMN stretch_days REAL;
        ALTER TABLE setup ADD COLUMN stretch_share REAL;
        ALTER TABLE setup ADD COLUMN gain_twenty REAL;
        ALTER TABLE setup ADD COLUMN largest_gain REAL;
        ALTER TABLE setup ADD COLUMN night_volume_ratio REAL;
        ALTER TABLE setup ADD COLUMN gap_days REAL;
        ALTER TABLE setup ADD COLUMN highest_since_years REAL;
        ALTER TABLE setup ADD COLUMN older_days REAL;
        ALTER TABLE setup ADD COLUMN one_off_share REAL;
        ALTER TABLE long_setup ADD COLUMN stretch_days REAL;
        ALTER TABLE long_setup ADD COLUMN stretch_share REAL;
        ALTER TABLE long_setup ADD COLUMN gain_twenty REAL;
        ALTER TABLE long_setup ADD COLUMN largest_gain REAL;
        ALTER TABLE long_setup ADD COLUMN night_volume_ratio REAL;
        ALTER TABLE long_setup ADD COLUMN gap_days REAL;
        ALTER TABLE long_setup ADD COLUMN highest_since_years REAL;
        ALTER TABLE long_setup ADD COLUMN older_days REAL;
        ALTER TABLE long_setup ADD COLUMN one_off_share REAL;
    ";

    // From 23.10's second part a swing filter rule's trade kept under a plan is benchmarked on every member that night under the
    // same plan once its window and its cap have passed, as a family rule's is.
    const string AddRulePickBenchmark = @"
        ALTER TABLE rule_pick ADD COLUMN benchmark REAL;
        ALTER TABLE rule_pick ADD COLUMN members INTEGER;
    ";

    // From the 23.10 correction of 2026-11-13 the live plan's fills from 2019: their mean move from the fill to the sale, as a
    // fraction of the fill, and the share of them up at their sale, which a card whose plan sells on its time limit alone draws.
    const string AddLiveLaterMove = @"
        ALTER TABLE plan_point ADD COLUMN live_later_move REAL;
        ALTER TABLE plan_point ADD COLUMN live_later_up REAL;
        ALTER TABLE plan_point ADD COLUMN live_later_fills INTEGER;
    ";

    // The night's setups found by their session and ticker, which the filings refresh's second read of the night's rows updates
    // and lists them by, where with no such index each update read the whole table.
    const string CreateSetupSession = @"
        CREATE INDEX setup_session ON setup (session_date, ticker);
    ";

    // From 23.10 the order a rule stating a plan placed on its trade at its night's close, which the trade is walked under, and
    // the live rule's order on its pick's card, which draws the zone it buys at.
    const string AddTradePlan = @"
        ALTER TABLE family_trade ADD COLUMN plan TEXT;
        ALTER TABLE index_rule_trade ADD COLUMN plan TEXT;
        ALTER TABLE dip_trade ADD COLUMN plan TEXT;
        ALTER TABLE rule_pick ADD COLUMN plan TEXT;
        ALTER TABLE decision_card ADD COLUMN plan TEXT;
    ";

    // From the 22.16 correction of 2026-11-10 each price family's pick priced at the plan its index's test of the buy and sell
    // points recommends, which Home draws on a watched pick's card.
    const string AddCardAlternative = @"
        ALTER TABLE decision_card ADD COLUMN alternative TEXT;
    ";

    // From the 22.6 correction of 2026-11-09 the traded plan's picks offered from 2019, the count its record on a pick's card
    // is over.
    const string AddTradedLaterPicks = @"
        ALTER TABLE plan_point ADD COLUMN traded_later_picks INTEGER;
    ";

    // From the 23.6 correction each family year's settled setups past 20 risks either way, counted as no result, and each
    // such setup listed beside the unexplained jumps, written whole for an index with its years.
    const string CreateLongOutlier = @"
        ALTER TABLE long_reading ADD COLUMN outlying INTEGER NOT NULL DEFAULT 0;

        CREATE TABLE long_outlier (
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            edge          REAL NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (index_code, family, ticker, session_date)
        ) STRICT;
    ";

    // From the 23.7 correction a long per-rule row's second line beside its verdict against the benchmark: its trades against
    // its index's own fund held over the same sessions, a trade on average, with how many.
    const string AddRuleFundLine = @"
        ALTER TABLE loop_rule ADD COLUMN fund_units INTEGER;
        ALTER TABLE loop_rule ADD COLUMN fund_edge REAL;
    ";

    // From the 23.8 correction each result read against the ruled benchmark keeps its index's own fund held over the same
    // sessions beside it: a search's chosen settings and its rule today a trade, and a recommendation's and the traded
    // plan's a pick offered over each span.
    const string AddFundLine = @"
        ALTER TABLE long_search ADD COLUMN fund_units INTEGER;
        ALTER TABLE long_search ADD COLUMN fund_edge REAL;
        ALTER TABLE long_search ADD COLUMN current_fund_edge REAL;
        ALTER TABLE plan_point ADD COLUMN fund_edge_per_pick REAL;
        ALTER TABLE plan_point ADD COLUMN traded_fund_edge_per_pick REAL;
        ALTER TABLE plan_point ADD COLUMN later_fund_edge_per_pick REAL;
        ALTER TABLE plan_point ADD COLUMN traded_later_fund_edge_per_pick REAL;
    ";

    // From 23.8 each family's search over the long history on an index as a procedure, its test years in the run's row, and
    // each price family's recommended buy and sell points on an index beside the traded plan's; read by the Loop page alone.
    const string CreateLongSearch = @"
        CREATE TABLE long_search (
            run_id TEXT NOT NULL,
            index_code TEXT NOT NULL,
            family TEXT NOT NULL,
            through TEXT NOT NULL,
            first_test_year INTEGER NOT NULL,
            words TEXT,
            current_words TEXT NOT NULL,
            units INTEGER NOT NULL,
            blocks INTEGER NOT NULL,
            adjusted REAL,
            gate INTEGER NOT NULL,
            stable INTEGER NOT NULL,
            counted INTEGER NOT NULL,
            better INTEGER NOT NULL,
            trimmed REAL,
            counts INTEGER NOT NULL,
            stable_folds INTEGER NOT NULL,
            searches INTEGER NOT NULL,
            passed INTEGER NOT NULL,
            years TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family)
        );
        CREATE TABLE plan_point (
            run_id TEXT NOT NULL,
            index_code TEXT NOT NULL,
            family TEXT NOT NULL,
            through TEXT NOT NULL,
            setups INTEGER NOT NULL,
            combination TEXT,
            picks INTEGER,
            fills INTEGER,
            fill_rate REAL,
            hit_rate REAL,
            break_even REAL,
            result_per_pick REAL,
            edge_per_pick REAL,
            edge_per_fill REAL,
            days_held REAL,
            worst_drawdown REAL,
            traded_fills INTEGER,
            traded_edge_per_pick REAL,
            later_fills INTEGER,
            later_edge_per_pick REAL,
            traded_later_edge_per_pick REAL,
            PRIMARY KEY (run_id, index_code, family)
        );
    ";

    // From 23.7 which history a per-rule run or a pooled run read: the standing one, which every row before it read, or the
    // long one the monthly run's last step reads.
    const string AddLoopHistory = @"
        ALTER TABLE loop_rule ADD COLUMN history TEXT NOT NULL DEFAULT 'standing';
        ALTER TABLE loop_pooled ADD COLUMN history TEXT NOT NULL DEFAULT 'standing';
    ";

    // From 23.6 the long ledger, each setup of 2005 to 2018 under both readings with each family's year under each beside it,
    // apart from the standing ledger so no card, hook or night reads them; and the standing ledger's
    // setups whose stock's prices stopped while they were open, at the last price, in a table of their own so no row of
    // `setup` moves.
    const string CreateLongLedger = @"
        CREATE TABLE long_setup (
            index_code               TEXT    NOT NULL,
            family                   TEXT    NOT NULL,
            ticker                   TEXT    NOT NULL,
            session_date             TEXT    NOT NULL,
            rule                     TEXT    NOT NULL,
            live_pass                INTEGER NOT NULL,
            picked                   INTEGER,
            entry                    TEXT    NOT NULL,
            stop                     TEXT    NOT NULL,
            target                   TEXT,
            trail                    TEXT,
            cap                      INTEGER NOT NULL,
            risk_moves               REAL,
            close_over_twenty        REAL,
            close_over_fifty         REAL,
            close_over_long          REAL,
            fifty_over_long          REAL,
            move_share               REAL,
            rsi                      REAL,
            rsi_up                   REAL,
            volume_ratio             REAL,
            return_quarter           REAL,
            return_half_year         REAL,
            return_twelve_less_one   REAL,
            strength                 REAL,
            strength_twelve_less_one REAL,
            high_ratio               REAL,
            since_high               REAL,
            depth                    REAL,
            dry_up                   REAL,
            gap_down                 REAL,
            rsi_low                  REAL,
            tightness                REAL,
            liquidity                REAL,
            earnings_sessions        REAL,
            surprise_sessions        REAL,
            surprise_percent         REAL,
            reward_to_risk           REAL,
            freshness                REAL,
            band_strength            REAL,
            volume_multiple          REAL,
            range_ratio              REAL,
            reaction_moves           REAL,
            breadth                  REAL,
            highs_less_lows          REAL,
            index_over_long          REAL,
            vix                      REAL,
            vix_change               REAL,
            mid_over_large           REAL,
            small_over_large         REAL,
            credit_over_fifty        REAL,
            profit                   REAL,
            coverage                 REAL,
            result                   REAL,
            benchmark                REAL,
            cost                     REAL,
            edge                     REAL,
            edge_after_cost          REAL,
            sessions                 INTEGER,
            end                      TEXT    NOT NULL,
            ended_on                 TEXT,
            settled                  INTEGER NOT NULL,
            source                   TEXT    NOT NULL,
            pin                      TEXT    NOT NULL,
            revenue_growth           REAL,
            growth_change            REAL,
            gross_margin_change      REAL,
            operating_margin_change  REAL,
            cash_over_income         REAL,
            value_place              REAL,
            fill                     TEXT,
            past                     TEXT,
            return_week              REAL,
            return_month             REAL,
            largest_return           REAL,
            volatility_month         REAL,
            residual_volatility      REAL,
            beta                     REAL,
            skewness                 REAL,
            close_place              REAL,
            up_volume_share          REAL,
            price_volume_correlation REAL,
            illiquidity              REAL,
            overnight_less_intraday  REAL,
            sector_month             REAL,
            sector_quarter           REAL,
            low_ratio                REAL,
            streak                   REAL,
            volume_slope             REAL,
            alpha_one                REAL,
            alpha_two                REAL,
            alpha_three              REAL,
            alpha_four               REAL,
            alpha_six                REAL,
            insider_net_buy          REAL,
            insider_buyers           REAL,
            insider_officer_buy      REAL,
            insider_unplanned_sale   REAL,
            release_results          REAL,
            release_outlook          REAL,
            release_tone             REAL,
            release_demand           REAL,
            rsi_two                  REAL,
            drop_fall                REAL,
            drop_largest             REAL,
            drop_volume              REAL,
            drop_against_sector      REAL,
            large_breadth            REAL,
            fund_over_long           REAL,
            vix_over_median          REAL,
            fundamentals_score       REAL,
            gross_profitability      REAL,
            return_on_assets         REAL,
            return_on_assets_change  REAL,
            leverage_fall            REAL,
            current_ratio_change     REAL,
            share_fall               REAL,
            turnover_change          REAL,
            gross_margin_year_change REAL,
            relative_strength_high   REAL,
            insider_cluster_buyers   REAL,
            rating_actions_net       REAL,
            estimate_revision_month  REAL,
            short_interest_share     REAL,
            business_state_filed     REAL,
            last_result              REAL,
            last_benchmark           REAL,
            last_edge                REAL,
            last_edge_after_cost     REAL,
            last_sessions            INTEGER,
            last_end                 TEXT    NOT NULL,
            last_ended_on            TEXT,
            last_settled             INTEGER NOT NULL,
            run_id                   TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, ticker, session_date)
        ) STRICT;

        ALTER TABLE long_setup ADD COLUMN company_value REAL;

        CREATE TABLE long_reading (
            index_code              TEXT    NOT NULL,
            family                  TEXT    NOT NULL,
            year                    INTEGER NOT NULL,
            reading                 TEXT    NOT NULL,
            setups                  INTEGER NOT NULL,
            settled                 INTEGER NOT NULL,
            targets                 INTEGER NOT NULL,
            edge_mean               REAL,
            edge_after_cost_mean    REAL,
            crossing                INTEGER NOT NULL,
            edge_after_cost_without REAL,
            read_through            TEXT    NOT NULL,
            run_id                  TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, year, reading)
        ) STRICT;

        CREATE TABLE departed_setup (
            index_code    TEXT    NOT NULL,
            family        TEXT    NOT NULL,
            ticker        TEXT    NOT NULL,
            session_date  TEXT    NOT NULL,
            source        TEXT    NOT NULL,
            bought_at     TEXT    NOT NULL,
            last_session  TEXT    NOT NULL,
            last_close    TEXT    NOT NULL,
            last_result   REAL,
            benchmark     REAL,
            last_edge     REAL,
            run_id        TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, ticker, session_date)
        ) STRICT;
    ";

    // From 23.5 the SEC's facts of each filer the long history matched for the periods ending before the standing table's
    // first, as first filed, apart from the standing facts so no night and no family reads them.
    const string CreateLongFacts = @"
        CREATE TABLE long_fact (
            cik           TEXT NOT NULL,
            concept       TEXT NOT NULL,
            period_start  TEXT NOT NULL,
            period_end    TEXT NOT NULL,
            dollars       TEXT NOT NULL,
            filed         TEXT NOT NULL,
            form          TEXT NOT NULL,
            accession     TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (cik, concept, period_start, period_end)
        ) STRICT;
    ";

    // From 23.4 every code the long history's membership matched and every code the pull holds, their daily prices from
    // 2004-01-02, their splits and dividends, the earnings calendar's prints before the pull's first month, the market series
    // and each code's filer's filings, apart from the bars and from the pull's tables.
    const string CreateLongPrices = @"
        CREATE TABLE long_bar (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            open          TEXT NOT NULL,
            high          TEXT NOT NULL,
            low           TEXT NOT NULL,
            close         TEXT NOT NULL,
            raw_close     TEXT,
            volume        INTEGER NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT, WITHOUT ROWID;

        CREATE TABLE long_market_bar (
            series        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            open          TEXT NOT NULL,
            high          TEXT NOT NULL,
            low           TEXT NOT NULL,
            close         TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (series, session_date)
        ) STRICT;

        CREATE TABLE long_print (
            ticker            TEXT NOT NULL,
            event_date        TEXT NOT NULL,
            timing            TEXT NOT NULL,
            eps_actual        TEXT,
            eps_estimate      TEXT,
            surprise_percent  REAL,
            read_from         TEXT NOT NULL,
            run_id            TEXT NOT NULL,
            PRIMARY KEY (ticker, event_date, read_from)
        ) STRICT;

        CREATE TABLE long_split (
            ticker      TEXT NOT NULL,
            ex_date     TEXT NOT NULL,
            new_shares  TEXT NOT NULL,
            old_shares  TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;

        CREATE TABLE long_dividend (
            ticker      TEXT NOT NULL,
            ex_date     TEXT NOT NULL,
            amount      TEXT NOT NULL,
            raw_amount  TEXT,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;

        CREATE TABLE long_filing (
            ticker      TEXT NOT NULL,
            cik         TEXT NOT NULL,
            accession   TEXT NOT NULL,
            form        TEXT NOT NULL,
            items       TEXT,
            reported    TEXT,
            filed       TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (ticker, accession)
        ) STRICT;
    ";

    // From 23.3 the three funds' complete schedules from 2004-12-31 to 2018-09-30 off the trust's older filings, each holding
    // with the code it was matched to and the key it was matched by or why it was left out, and each code's spans of
    // membership, apart from the members pull's own tables.
    const string CreateLongMembership = @"
        CREATE TABLE long_snapshot (
            index_code  TEXT NOT NULL,
            period      TEXT NOT NULL,
            accession   TEXT NOT NULL,
            form        TEXT NOT NULL,
            holdings    INTEGER NOT NULL,
            value_usd   TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (index_code, period)
        ) STRICT;

        CREATE TABLE long_holding (
            index_code  TEXT NOT NULL,
            period      TEXT NOT NULL,
            holding     INTEGER NOT NULL,
            name        TEXT NOT NULL,
            industry    TEXT,
            shares      TEXT,
            value_usd   TEXT,
            ticker      TEXT,
            matched_by  TEXT,
            stood_between TEXT,
            checked     TEXT,
            left_as     TEXT,
            left_read   TEXT,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (index_code, period, holding)
        ) STRICT;

        CREATE TABLE long_span (
            index_code  TEXT NOT NULL,
            ticker      TEXT NOT NULL,
            joined      TEXT NOT NULL,
            left        TEXT,
            read_from   TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (index_code, ticker, joined)
        ) STRICT;
    ";

    // From 23.2 what the per-rule test keeps of each rule for the pooled step, each unit of its evidence by its session, and
    // the pooled step's verdicts across the three indices.
    const string CreatePooledVerdict = @"
        ALTER TABLE loop_rule ADD COLUMN cap INTEGER;
        ALTER TABLE loop_rule ADD COLUMN span INTEGER;
        ALTER TABLE loop_rule ADD COLUMN through TEXT;
        ALTER TABLE loop_rule ADD COLUMN judged_from INTEGER;

        CREATE TABLE loop_rule_unit (
            run_id        TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            rule          TEXT NOT NULL,
            unit          INTEGER NOT NULL,
            session_date  TEXT NOT NULL,
            place         INTEGER NOT NULL,
            figure        REAL,
            compared      REAL,
            PRIMARY KEY (run_id, index_code, family, rule, unit)
        ) STRICT;

        CREATE TABLE loop_pooled (
            run_id       TEXT NOT NULL,
            month        TEXT NOT NULL,
            family       TEXT NOT NULL,
            kind         TEXT NOT NULL,
            indices      TEXT NOT NULL,
            rules        TEXT NOT NULL,
            unit         TEXT NOT NULL,
            units        INTEGER NOT NULL,
            blocks       INTEGER NOT NULL,
            adjusted     REAL,
            gate         INTEGER NOT NULL,
            stable       INTEGER NOT NULL,
            counted      INTEGER NOT NULL,
            better       INTEGER NOT NULL,
            trimmed      REAL,
            counts       INTEGER NOT NULL,
            passed       INTEGER NOT NULL,
            judged_from  INTEGER,
            carried_by   TEXT,
            PRIMARY KEY (run_id, family, kind)
        ) STRICT;
    ";

    // From 23.1 what the data check finds of each stock's pulled sessions, and the marks gaining the session a company's history
    // ends on, which SQLite can add to the kinds a table was created with only by building it again.
    const string CreateDataCheck = @"
        CREATE TABLE data_check (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            class         TEXT NOT NULL,
            kind          TEXT NOT NULL,
            era           TEXT NOT NULL,
            says          TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date, class, kind)
        ) STRICT;

        CREATE TABLE session_mark_rebuilt (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('starts here', 'bad print', 'checked and kept', 'history ends')),
            says          TEXT NOT NULL,
            ruled         TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        INSERT INTO session_mark_rebuilt (ticker, session_date, kind, says, ruled, run_id)
        SELECT ticker, session_date, kind, says, ruled, run_id FROM session_mark;

        DROP TABLE session_mark;

        ALTER TABLE session_mark_rebuilt RENAME TO session_mark;
    ";

    // From 22.43 the provisional plan the entry check draws from the ladder's own bands and stop.
    const string AddEntryWaitPlan = @"
        ALTER TABLE entry_reading ADD COLUMN wait_low TEXT;
        ALTER TABLE entry_reading ADD COLUMN wait_high TEXT;
        ALTER TABLE entry_reading ADD COLUMN wait_stop TEXT;
        ALTER TABLE entry_reading ADD COLUMN wait_exit TEXT;
        ALTER TABLE entry_reading ADD COLUMN wait_reward REAL;
        ALTER TABLE entry_reading ADD COLUMN zone_days REAL;
        ALTER TABLE entry_reading ADD COLUMN wait_why TEXT;
    ";

    // From 22.41 the entry check's readings of a member on a night, which no rule reads.
    const string CreateEntryReading = @"
        CREATE TABLE entry_reading (
            ticker           TEXT NOT NULL,
            session_date     TEXT NOT NULL,
            close            TEXT NOT NULL,
            typical_day      REAL,
            stretch_percent  REAL,
            stretch_days     REAL,
            stretch_share    REAL,
            gain_twenty      REAL,
            rsi              REAL,
            largest_gain     INTEGER,
            volume_ratio     REAL,
            gap_high         TEXT,
            gap_low          TEXT,
            highest_since    TEXT,
            history_start    TEXT,
            older_low        TEXT,
            older_high       TEXT,
            older_on         TEXT,
            older_days       REAL,
            run_id           TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // From 22.42 each name a page splits at its capitals, once, with the night it first appeared.
    const string CreateSplitName = @"
        CREATE TABLE split_name (
            name         TEXT NOT NULL PRIMARY KEY,
            spaced       TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            source       TEXT NOT NULL,
            first_night  TEXT NOT NULL,
            baseline     INTEGER NOT NULL,
            read_at      TEXT NOT NULL,
            run_id       TEXT NOT NULL
        ) STRICT;
        CREATE INDEX split_name_by_night ON split_name (first_night);
    ";

    // From 22.42 what the entry check reads of a member's newest results release.
    const string AddEntryOneOff = @"
        ALTER TABLE entry_reading ADD COLUMN release_on TEXT;
        ALTER TABLE entry_reading ADD COLUMN one_off_sentence TEXT;
        ALTER TABLE entry_reading ADD COLUMN one_off_amount TEXT;
        ALTER TABLE entry_reading ADD COLUMN one_off_tied INTEGER;
        ALTER TABLE entry_reading ADD COLUMN one_off_direction INTEGER;
        ALTER TABLE entry_reading ADD COLUMN beat TEXT;
    ";

    // From 22.40 each ask for a member the night's day file carried nothing for, at the end of thefetch and in the off-peak
    // run, and the rules a bar that arrived in the off-peak run would have passed.
    const string CreateLateBarAsk = @"
        CREATE TABLE late_bar_ask (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            stage         TEXT NOT NULL CHECK (stage IN ('fetch', 'off-peak')),
            asked_at      TEXT,
            outcome       TEXT NOT NULL CHECK (outcome IN ('arrived', 'still missing', 'refused', 'failed', 'past the limit')),
            detail        TEXT NOT NULL,
            qualified     TEXT,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date, stage)
        ) STRICT;
    ";

    // From 22.40 a dividend the provider's answer did not carry, one row while it waits for an answer that does.
    const string CreateDividendWait = @"
        CREATE TABLE dividend_wait (
            ticker    TEXT NOT NULL,
            ex_date   TEXT NOT NULL,
            amount    TEXT NOT NULL,
            asked_on  TEXT NOT NULL,
            retries   INTEGER NOT NULL,
            run_id    TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;
    ";

    // From 22.38 the operator's word on a session of the pulled history, after the check against its filings.
    const string CreateSessionMark = @"
        CREATE TABLE session_mark (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            kind          TEXT NOT NULL CHECK (kind IN ('starts here', 'bad print', 'checked and kept')),
            says          TEXT NOT NULL,
            ruled         TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // From 22.36 what the chart check finds of each member a night, and from 22.37 each split the night's day files carry.
    const string CreateChartCheck = @"
        CREATE TABLE chart_check (
            night         TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            flag          TEXT NOT NULL CHECK (flag IN ('a', 'b', 'c', 'e', 'note')),
            kind          TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            says          TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (night, ticker, flag, kind, session_date)
        ) STRICT;

        CREATE TABLE split_event (
            ticker      TEXT NOT NULL,
            ex_date     TEXT NOT NULL,
            new_shares  TEXT NOT NULL,
            old_shares  TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;
    ";

    // From 22.33 a stock whose ticker changed and whose history the provider keeps under the old ticker, joined once on the
    // operator's word.
    const string CreateTickerJoin = @"
        CREATE TABLE ticker_join (
            ticker   TEXT NOT NULL PRIMARY KEY,
            earlier  TEXT NOT NULL,
            joined   TEXT NOT NULL,
            run_id   TEXT NOT NULL
        ) STRICT;
    ";

    // From 21.14 the session a swing trade was sold on and the price it was sold at, at the trade's own scale: the open of
    // the session after a close that signalled its stop, its target or its trail, and its own close for the cap or a time
    // exit; null on every row the fill step has not priced again since, and while the trade is open or its sale waits.
    // see: A swing trade sold on a close's signal is sold at the next session's open by the fill step, and no rule's version moves because of it
    const string AddTradeFillSale = @"
        ALTER TABLE trade_fill ADD COLUMN sold_on TEXT;
        ALTER TABLE trade_fill ADD COLUMN sale TEXT;
    ";

    // From 21.13 the 3-month par yield beside the 10-year, read from the same answer for the market strip, null on every
    // session stored before it and where the Treasury left the cell empty.
    const string AddTreasuryThreeMonth = @"
        ALTER TABLE treasury_yield ADD COLUMN three_month REAL;
    ";

    // From 21.16: the exit of the menu an approval set in a dip rule's sell dial's place, which its trade is walked under,
    // null under the rule's own sell dial; and a book's holding sold at a close under its 200-day average, which the two
    // book tables' end reasons admit only once rebuilt, since SQLite cannot change a check in place, every row copied
    // across before the old table goes.
    // see: Every change the engines propose is one its family's night reads, so each is put to the operator
    const string AddTheChangesTheNightsRead = @"
        ALTER TABLE dip_trade ADD COLUMN exit INTEGER;

        CREATE TABLE quality_holding_rebuilt (
            rule          TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            chosen_on     TEXT NOT NULL,
            buy_close     TEXT NOT NULL,
            bought_on     TEXT,
            fill          TEXT,
            gap           REAL,
            bench_gap     REAL,
            members       INTEGER,
            growth        REAL NOT NULL,
            through       TEXT NOT NULL,
            ended_on      TEXT,
            sale          TEXT,
            end_reason    TEXT NOT NULL CHECK (end_reason IN ('open', 'no longer qualifies', 'left the index', 'under its 200-day average')),
            result        REAL,
            benchmark     REAL,
            cost          REAL,
            edge          REAL,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO quality_holding_rebuilt (rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge)
        SELECT rule, index_code, ticker, chosen_on, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, ended_on, sale, end_reason, result, benchmark, cost, edge FROM quality_holding;

        DROP TABLE quality_holding;

        ALTER TABLE quality_holding_rebuilt RENAME TO quality_holding;

        CREATE TABLE improving_trade_rebuilt (
            rule            TEXT NOT NULL,
            index_code      TEXT NOT NULL,
            ticker          TEXT NOT NULL,
            chosen_on       TEXT NOT NULL,
            filed           TEXT NOT NULL,
            released        TEXT,
            passed_checks   INTEGER NOT NULL,
            applied         INTEGER NOT NULL,
            before_passed   INTEGER NOT NULL,
            before_applied  INTEGER NOT NULL,
            buy_close       TEXT NOT NULL,
            bought_on       TEXT,
            fill            TEXT,
            gap             REAL,
            bench_gap       REAL,
            members         INTEGER,
            growth          REAL NOT NULL,
            through         TEXT NOT NULL,
            sessions        INTEGER NOT NULL,
            ended_on        TEXT,
            sale            TEXT,
            end_reason      TEXT NOT NULL CHECK (end_reason IN ('open', 'score fell', 'time limit', 'left the index', 'under its 200-day average')),
            result          REAL,
            benchmark       REAL,
            cost            REAL,
            edge            REAL,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;

        INSERT INTO improving_trade_rebuilt (rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge)
        SELECT rule, index_code, ticker, chosen_on, filed, released, passed_checks, applied, before_passed, before_applied, buy_close, bought_on, fill, gap, bench_gap, members, growth, through, sessions, ended_on, sale, end_reason, result, benchmark, cost, edge FROM improving_trade;

        DROP TABLE improving_trade;

        ALTER TABLE improving_trade_rebuilt RENAME TO improving_trade;
    ";

    // From 21.6: FINRA's consolidated short interest, a stock's settlement a row with the day FINRA published it, read
    // once a publication outside the night and its history once by hand; and the night's ask of each member's estimate
    // trend for its current fiscal year, a session a row. Each row is kept as first read. Earnings a share are text,
    // which is the storage form money takes.
    // see: A new reading joins the ledger with its history where its source keeps one, and from the night it is first stored where it keeps none
    const string CreateShortInterestAndNightTrends = @"
        CREATE TABLE short_interest (
            ticker           TEXT    NOT NULL,
            settlement_date  TEXT    NOT NULL,
            published_on     TEXT    NOT NULL,
            shares_short     INTEGER NOT NULL,
            average_volume   INTEGER,
            days_to_cover    REAL,
            revision         TEXT,
            observed_at      TEXT    NOT NULL,
            run_id           TEXT    NOT NULL,
            PRIMARY KEY (ticker, settlement_date)
        ) STRICT;

        CREATE TABLE estimate_trend_night (
            ticker                 TEXT    NOT NULL,
            session_date           TEXT    NOT NULL,
            period_end             TEXT    NOT NULL,
            eps_now                TEXT,
            eps_seven_days_ago     TEXT,
            eps_thirty_days_ago    TEXT,
            eps_sixty_days_ago     TEXT,
            eps_ninety_days_ago    TEXT,
            up_last_seven_days     INTEGER,
            up_last_thirty_days    INTEGER,
            down_last_seven_days   INTEGER,
            down_last_thirty_days  INTEGER,
            run_id                 TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // From 21.4: the setup ledger's five readings the operator chose at 21.2 and the business's state off the SEC's facts
    // as first filed, which the swing filter's version leaving off a deteriorating business reads, a column a reading after
    // every column before them, each row kept and the new columns null until a build or a night writes them.
    const string AddTheReadingsTheOperatorChose = @"
        ALTER TABLE setup ADD COLUMN relative_strength_high REAL;
        ALTER TABLE setup ADD COLUMN insider_cluster_buyers REAL;
        ALTER TABLE setup ADD COLUMN rating_actions_net REAL;
        ALTER TABLE setup ADD COLUMN estimate_revision_month REAL;
        ALTER TABLE setup ADD COLUMN short_interest_share REAL;
        ALTER TABLE setup ADD COLUMN business_state_filed REAL;
    ";

    // The versions the news labeller labels under on the local model, a row a version written by hand, each pinning
    // the model, its file, the runtime that answered as a record, the instruction's version, the settings and the window
    // it is loaded at, as a reading version pins a release's readings.
    // see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
    const string CreateLabelPin = @"
        CREATE TABLE label_pin (
            id                   INTEGER PRIMARY KEY,
            model                TEXT    NOT NULL,
            model_file           TEXT    NOT NULL,
            sha256               TEXT    NOT NULL,
            size                 INTEGER NOT NULL,
            modified             TEXT    NOT NULL,
            runtime_name         TEXT    NOT NULL,
            runtime_version      TEXT    NOT NULL,
            instruction_version  INTEGER NOT NULL,
            temperature          REAL    NOT NULL,
            seed                 INTEGER NOT NULL,
            answer_tokens        INTEGER NOT NULL,
            context              INTEGER NOT NULL,
            written_at           TEXT    NOT NULL,
            run_id               TEXT    NOT NULL
        ) STRICT;
    ";

    // The one section a press asked to have written again alone on the local model, null on every request that asked for
    // a report, which every request before the column did. A section asked for alone asks for no rewrite and is the local
    // lane's.
    // see: A section the checker left out is written again alone on the local model at a press, and the day's one regenerate does not hold it
    const string AddResearchRequestSection = @"
        ALTER TABLE research_request ADD COLUMN section TEXT CHECK (section IS NULL OR (length(section) > 0 AND refresh = 0 AND lane = 'local'));
    ";

    // The Fundamentals family's own three tables, a night's row an index, every member's answer with the figures that
    // decided it and the growth carried to it, and its trades, each keyed by the rule that keeps it, its starting rule until
    // a freeze registers one, so a freeze needs none. The answers are read a member at a time by its newest answer before a
    // night, which the second index serves.
    // see: The Fundamentals family buys a company whose newly read filing lifts its scorecard to eight in nine, and flags one whose release reads better
    const string CreateImproving = @"
        CREATE TABLE improving_night (
            rule          TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            members       INTEGER NOT NULL,
            scored        INTEGER NOT NULL,
            first_read    INTEGER NOT NULL,
            improved      INTEGER NOT NULL,
            bought        INTEGER NOT NULL,
            flagged       INTEGER NOT NULL,
            held          INTEGER NOT NULL,
            settings      TEXT NOT NULL,
            fault         TEXT,
            PRIMARY KEY (rule, index_code, session_date)
        ) STRICT;

        CREATE TABLE improving_result (
            rule            TEXT NOT NULL,
            index_code      TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            ticker          TEXT NOT NULL,
            passed_checks   INTEGER NOT NULL,
            applied         INTEGER NOT NULL,
            filed           TEXT,
            first_read      INTEGER NOT NULL CHECK (first_read IN (0, 1)),
            before_passed   INTEGER,
            before_applied  INTEGER,
            before_checks   TEXT,
            growth          REAL,
            growth_change   REAL,
            released        TEXT,
            outlook         TEXT,
            flagged         INTEGER NOT NULL CHECK (flagged IN (0, 1)),
            status          TEXT CHECK (status IN ('bought', 'improved', 'flagged', 'held')),
            reason          TEXT,
            carried         REAL NOT NULL,
            PRIMARY KEY (rule, index_code, session_date, ticker)
        ) STRICT;

        CREATE INDEX improving_result_by_ticker ON improving_result (rule, index_code, ticker, session_date);

        CREATE TABLE improving_trade (
            rule            TEXT NOT NULL,
            index_code      TEXT NOT NULL,
            ticker          TEXT NOT NULL,
            chosen_on       TEXT NOT NULL,
            filed           TEXT NOT NULL,
            released        TEXT,
            passed_checks   INTEGER NOT NULL,
            applied         INTEGER NOT NULL,
            before_passed   INTEGER NOT NULL,
            before_applied  INTEGER NOT NULL,
            buy_close       TEXT NOT NULL,
            bought_on       TEXT,
            fill            TEXT,
            gap             REAL,
            bench_gap       REAL,
            members         INTEGER,
            growth          REAL NOT NULL,
            through         TEXT NOT NULL,
            sessions        INTEGER NOT NULL,
            ended_on        TEXT,
            sale            TEXT,
            end_reason      TEXT NOT NULL CHECK (end_reason IN ('open', 'score fell', 'time limit', 'left the index')),
            result          REAL,
            benchmark       REAL,
            cost            REAL,
            edge            REAL,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;
    ";

    // From the 22.11 ruling a pull keeps its whole span beside an earlier pull's rows, so a pull reaching further back
    // stores every session it is sent and the older pull is compared with it before it is removed. A rebuild rather than
    // an alter, because SQLite changes no primary key in place; every row is copied across first.
    // see: A pull keeps its whole span beside an earlier pull's rows, and every reader reads the newest pull holding what it reads
    const string PullInThePulledKeys = @"
        CREATE TABLE pulled_bar_rebuilt (
            ticker       TEXT    NOT NULL,
            session_date TEXT    NOT NULL,
            open         TEXT    NOT NULL,
            high         TEXT    NOT NULL,
            low          TEXT    NOT NULL,
            close        TEXT    NOT NULL,
            raw_close    TEXT    NOT NULL,
            volume       INTEGER NOT NULL,
            pull         TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date, pull)
        ) STRICT;

        INSERT INTO pulled_bar_rebuilt (ticker, session_date, open, high, low, close, raw_close, volume, pull)
        SELECT ticker, session_date, open, high, low, close, raw_close, volume, pull FROM pulled_bar;

        DROP TABLE pulled_bar;

        ALTER TABLE pulled_bar_rebuilt RENAME TO pulled_bar;

        CREATE TABLE pulled_earnings_rebuilt (
            ticker     TEXT NOT NULL,
            event_date TEXT NOT NULL,
            timing     TEXT NOT NULL,
            pull       TEXT NOT NULL,
            PRIMARY KEY (ticker, event_date, pull)
        ) STRICT;

        INSERT INTO pulled_earnings_rebuilt (ticker, event_date, timing, pull)
        SELECT ticker, event_date, timing, pull FROM pulled_earnings;

        DROP TABLE pulled_earnings;

        ALTER TABLE pulled_earnings_rebuilt RENAME TO pulled_earnings;
    ";

    // From 22.9: Quality at a fair price's own three tables, a night's row an index, every member's answer with the figures
    // that decided it and the growth carried to it, and its holdings, each keyed by the rule that keeps it, its starting
    // rule until a freeze registers one, so a freeze needs none. The answers are read a member at a time by its newest
    // answer before a night, which the second index serves.
    // see: Quality at a fair price holds the companies the scorecard rates strongest that are not dear against their own history, reshuffled on each month's first session
    const string CreateQuality = @"
        CREATE TABLE quality_night (
            rule          TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            members       INTEGER NOT NULL,
            scored        INTEGER NOT NULL,
            qualified     INTEGER NOT NULL,
            held          INTEGER NOT NULL,
            reshuffle     INTEGER NOT NULL CHECK (reshuffle IN (0, 1)),
            settings      TEXT NOT NULL,
            fault         TEXT,
            PRIMARY KEY (rule, index_code, session_date)
        ) STRICT;

        CREATE TABLE quality_result (
            rule           TEXT NOT NULL,
            index_code     TEXT NOT NULL,
            session_date   TEXT NOT NULL,
            ticker         TEXT NOT NULL,
            passed         INTEGER NOT NULL,
            place          INTEGER,
            passed_checks  INTEGER NOT NULL,
            applied        INTEGER NOT NULL,
            value_place    REAL,
            reason         TEXT,
            carried        REAL NOT NULL,
            PRIMARY KEY (rule, index_code, session_date, ticker)
        ) STRICT;

        CREATE INDEX quality_result_by_ticker ON quality_result (rule, index_code, ticker, session_date);

        CREATE TABLE quality_holding (
            rule          TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            chosen_on     TEXT NOT NULL,
            buy_close     TEXT NOT NULL,
            bought_on     TEXT,
            fill          TEXT,
            gap           REAL,
            bench_gap     REAL,
            members       INTEGER,
            growth        REAL NOT NULL,
            through       TEXT NOT NULL,
            ended_on      TEXT,
            sale          TEXT,
            end_reason    TEXT NOT NULL CHECK (end_reason IN ('open', 'no longer qualifies', 'left the index')),
            result        REAL,
            benchmark     REAL,
            cost          REAL,
            edge          REAL,
            PRIMARY KEY (rule, index_code, ticker, chosen_on)
        ) STRICT;
    ";

    // From 22.8: every member's fundamentals scorecard on each night, its nine checks with their figures as a list, its
    // word, gross profit over total assets with its place on its index and its price over earnings beside its industry's
    // median; and the scorecard's readings on the setups' table, a column a reading after every column before them, each
    // row kept and the new columns null until a build or a night writes them. Nothing is copied and nothing is dropped.
    // see: The fundamentals scorecard scores every member on nine checks of its filings as first filed, and only the quality family's rule reads it
    const string AddScorecard = @"
        CREATE TABLE fundamental_score (
            index_code           TEXT NOT NULL,
            session_date         TEXT NOT NULL,
            ticker               TEXT NOT NULL,
            quarter              TEXT,
            year_before          TEXT,
            awaited              TEXT,
            financial            INTEGER NOT NULL,
            passed               INTEGER NOT NULL,
            applied              INTEGER NOT NULL,
            word                 TEXT,
            checks               TEXT NOT NULL,
            gross_profitability  REAL,
            gross_rank           INTEGER,
            gross_ranked         INTEGER,
            multiple             REAL,
            industry             TEXT,
            industry_multiple    REAL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        ALTER TABLE setup ADD COLUMN fundamentals_score REAL;
        ALTER TABLE setup ADD COLUMN gross_profitability REAL;
        ALTER TABLE setup ADD COLUMN return_on_assets REAL;
        ALTER TABLE setup ADD COLUMN return_on_assets_change REAL;
        ALTER TABLE setup ADD COLUMN leverage_fall REAL;
        ALTER TABLE setup ADD COLUMN current_ratio_change REAL;
        ALTER TABLE setup ADD COLUMN share_fall REAL;
        ALTER TABLE setup ADD COLUMN turnover_change REAL;
        ALTER TABLE setup ADD COLUMN gross_margin_year_change REAL;
    ";

    // From 22.2: the setup ledger's readings the short-term dip's grid reads that the catalogue did not hold, a column a
    // reading after every column before them, each row kept and the new columns null until a build or a night writes them.
    // Nothing is copied and nothing is dropped.
    // see: The short-term dip's setups clear its drop a grid step past the widest its sweep reads with no trend condition, and the ledger's history budget is raised to hold them
    const string AddDipReadings = @"
        ALTER TABLE setup ADD COLUMN rsi_two REAL;
        ALTER TABLE setup ADD COLUMN drop_fall REAL;
        ALTER TABLE setup ADD COLUMN drop_largest REAL;
        ALTER TABLE setup ADD COLUMN drop_volume REAL;
        ALTER TABLE setup ADD COLUMN drop_against_sector REAL;
        ALTER TABLE setup ADD COLUMN large_breadth REAL;
        ALTER TABLE setup ADD COLUMN fund_over_long REAL;
        ALTER TABLE setup ADD COLUMN vix_over_median REAL;
        ALTER TABLE setup ADD COLUMN company_value REAL;
    ";

    // From 20.13: a chart page's ask for its stock's analysts, a row an ask, Yahoo's when the page opens and TipRanks' on
    // its press; Yahoo's answer, the targets with how many analysts set them, its recommendation, the counts of each
    // month and every firm's action as lists; and TipRanks' answer, the counts over each span and each analyst's
    // rating as lists. Prices are text, which is the storage form money takes, inside the lists as in the columns.
    // see: The chart page graphs the report's earnings and revenue beneath its chart with the analysts' figures Yahoo answers when it opens, and no rule reads them from it
    // see: TipRanks' analyst ratings are asked only on a press and never past the month's limit, a stock again only 15 days after its last answer
    const string CreateAnalysts = @"
        CREATE TABLE analyst_request (
            ticker    TEXT NOT NULL,
            asked_at  TEXT NOT NULL,
            source    TEXT NOT NULL CHECK (source IN ('yahoo', 'tipranks')),
            PRIMARY KEY (ticker, asked_at, source)
        ) STRICT;

        CREATE TABLE analyst_view (
            ticker          TEXT    NOT NULL,
            asked_at        TEXT    NOT NULL,
            answered_at     TEXT    NOT NULL,
            currency        TEXT,
            target_low      TEXT,
            target_mean     TEXT,
            target_median   TEXT,
            target_high     TEXT,
            analysts        INTEGER,
            recommendation  TEXT,
            months          TEXT    NOT NULL,
            actions         TEXT    NOT NULL,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;

        CREATE TABLE analyst_rating (
            ticker       TEXT    NOT NULL,
            asked_at     TEXT    NOT NULL,
            answered_at  TEXT    NOT NULL,
            as_of        TEXT,
            total        INTEGER,
            counts       TEXT    NOT NULL,
            ratings      TEXT    NOT NULL,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;
    ";

    // From 20.8: the setup ledger's four release readings, a column a reading after every column before them, each row
    // kept and the new columns null until a build or a night writes them; and what each answer of each question came to
    // on every family's settled setups, worked by the monthly run's readings step a row a run, index, family, question,
    // answer and side of the model's cutoff. Nothing is copied and nothing is dropped.
    // see: The release readings join the ledger's catalogue once their history read is complete, and their use is judged on the years after the model's cutoff
    const string AddReleaseReadings = @"
        ALTER TABLE setup ADD COLUMN release_results REAL;
        ALTER TABLE setup ADD COLUMN release_outlook REAL;
        ALTER TABLE setup ADD COLUMN release_tone REAL;
        ALTER TABLE setup ADD COLUMN release_demand REAL;

        CREATE TABLE release_answer_edge (
            run_id       TEXT    NOT NULL,
            month        TEXT    NOT NULL,
            index_code   TEXT    NOT NULL,
            family       TEXT    NOT NULL,
            question     TEXT    NOT NULL,
            answer       TEXT    NOT NULL,
            side         TEXT    NOT NULL CHECK (side IN ('before', 'after')),
            cutoff       TEXT    NOT NULL,
            setups       INTEGER NOT NULL,
            winners      INTEGER NOT NULL,
            mean_result  REAL,
            mean_edge    REAL,
            PRIMARY KEY (run_id, index_code, family, question, answer, side)
        ) STRICT;
    ";

    // The short-term dip's own rows, apart from every other family's so its step writes nothing another family's reads:
    // what each night read on each index, every member's answer with the gates that decided it, the family's list with
    // why a stock it passed was held back, and each trade its list kept, keyed by the rule that kept it, `provisional`
    // until a freeze registers one, with its fill at the next open, where it ended and why, and its result and cost in
    // the risk its listing close set. Created empty, nothing copied and nothing dropped.
    // see: The dip lists last among the swing families on every index and gives way to every other family's list and open trades
    const string CreateDips = @"
        CREATE TABLE dip_night (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            members       INTEGER NOT NULL,
            market        TEXT NOT NULL,
            market_open   INTEGER NOT NULL,
            settings      TEXT NOT NULL,
            passed        INTEGER NOT NULL,
            listed        INTEGER NOT NULL,
            fault         TEXT,
            PRIMARY KEY (index_code, session_date)
        ) STRICT;

        CREATE TABLE dip_result (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            passed        INTEGER NOT NULL,
            place         INTEGER,
            entry         TEXT,
            stop          TEXT,
            time_limit    INTEGER,
            rsi           REAL,
            reason        TEXT,
            gates         TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        CREATE TABLE dip_pick (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            state         TEXT NOT NULL CHECK (state IN ('listed', 'under another', 'open trade', 'past five')),
            place         INTEGER,
            listed_under  TEXT,
            held_index    TEXT,
            held_family   TEXT,
            held_night    TEXT,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        CREATE TABLE dip_trade (
            rule          TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            place         INTEGER NOT NULL,
            entry         TEXT NOT NULL,
            stop          TEXT NOT NULL,
            time_limit    INTEGER NOT NULL,
            exit_average  INTEGER NOT NULL,
            risk_moves    REAL NOT NULL,
            bought_on     TEXT,
            fill          TEXT,
            past          TEXT CHECK (past IN ('stop')),
            ended_on      TEXT,
            sale          TEXT,
            end_reason    TEXT NOT NULL CHECK (end_reason IN ('open', 'exit', 'stop', 'limit')),
            sessions      INTEGER,
            result        REAL,
            cost          REAL,
            PRIMARY KEY (rule, index_code, ticker, session_date)
        ) STRICT;
    ";

    // From the 20.3 correction of 2026-10-22: a filing's results release is the exhibit its index page names as the
    // release, so the one stored before stands beside it marked no release, and a reading is of one exhibit, so the
    // exhibit joins both keys, which SQLite cannot change in place: every row of each is copied across before its old
    // table goes, a document as its filing's release and a reading as of the one exhibit its filing then held, and the
    // index a reader takes a filer's releases by is made again. Each reading keeps, from the correction, the characters
    // kept where its release was cut to the window, the hash of the request it sent and the version it was carried from
    // where it was not asked; and each stored filing's check of its page is kept.
    // see: A results release is the exhibit its filing's index page names as the release, and the lowest exhibit only where none is named so
    const string AddNamedReleases = @"
        CREATE TABLE release_document_rebuilt (
            accession    TEXT    NOT NULL,
            cik          TEXT    NOT NULL,
            form         TEXT    NOT NULL,
            filed        TEXT    NOT NULL,
            accepted_at  TEXT    NOT NULL,
            exhibit      TEXT    NOT NULL,
            url          TEXT    NOT NULL,
            text_gzip    BLOB    NOT NULL,
            text_sha256  TEXT    NOT NULL,
            text_length  INTEGER NOT NULL,
            run_id       TEXT    NOT NULL,
            release      INTEGER NOT NULL DEFAULT 1,
            PRIMARY KEY (accession, exhibit)
        ) STRICT;

        INSERT INTO release_document_rebuilt (accession, cik, form, filed, accepted_at, exhibit, url, text_gzip, text_sha256, text_length, run_id, release)
        SELECT accession, cik, form, filed, accepted_at, exhibit, url, text_gzip, text_sha256, text_length, run_id, 1 FROM release_document;

        DROP TABLE release_document;

        ALTER TABLE release_document_rebuilt RENAME TO release_document;

        CREATE INDEX release_document_by_cik ON release_document (cik, accepted_at);

        CREATE TABLE release_check (
            accession   TEXT    PRIMARY KEY,
            exhibit     TEXT,
            named       INTEGER NOT NULL,
            replaced    INTEGER NOT NULL,
            checked_at  TEXT    NOT NULL,
            run_id      TEXT    NOT NULL
        ) STRICT;

        CREATE TABLE release_reading_rebuilt (
            accession       TEXT    NOT NULL,
            exhibit         TEXT    NOT NULL,
            pin             INTEGER NOT NULL,
            outcome         TEXT    NOT NULL,
            cause           TEXT,
            results         TEXT,
            outlook         TEXT,
            tone            TEXT,
            demand          TEXT,
            seconds         REAL,
            prompt_tokens   INTEGER,
            cut_at          INTEGER,
            request_sha256  TEXT,
            carried_from    INTEGER,
            read_at         TEXT    NOT NULL,
            run_id          TEXT    NOT NULL,
            PRIMARY KEY (accession, exhibit, pin)
        ) STRICT;

        INSERT INTO release_reading_rebuilt (accession, exhibit, pin, outcome, cause, results, outlook, tone, demand, seconds, prompt_tokens, cut_at, request_sha256, carried_from, read_at, run_id)
        SELECT r.accession, (SELECT d.exhibit FROM release_document d WHERE d.accession = r.accession), r.pin, r.outcome, r.cause, r.results, r.outlook, r.tone, r.demand, r.seconds, r.prompt_tokens, NULL, NULL, NULL, r.read_at, r.run_id
        FROM release_reading r;

        DROP TABLE release_reading;

        ALTER TABLE release_reading_rebuilt RENAME TO release_reading;
    ";

    // From the operator's ruling of the evening of 2026-10-20: a recorded answer whose setting is one the operator ruled
    // from among those the run read, in place of the one the run states, carries the day of that ruling, and whether the
    // run's second stage kept the entry the setting is bought on. An answer recorded before the change, or of the setting
    // the run states, holds none.
    // see: The S&P 400's and 600's families freeze at the settings their own sweeps would run, the S&P 400 drift at the setting the operator ruled and business first on the pullback's base
    const string AddSweepAnswerRuled = @"
        ALTER TABLE sweep_answer ADD COLUMN ruled_on TEXT;
        ALTER TABLE sweep_answer ADD COLUMN entry_kept INTEGER;
    ";

    // From 20.11: every part of an S&P 400 or 600 rule a member is answered on, the market check its own, each with its
    // answer, in the form the S&P 500's family rows keep their gates. A row stored before the change holds none. And each
    // recorded sweep answer's figures as its run states them: the setting the family would run, its trades, its edge after
    // costs, its edge each year, its edge without its five largest results, how many settings the run read, how many met
    // the floors and what luck alone would pass, and the tester's verdict on the family's search where a tester run was
    // named with it. An answer recorded before the change, or from a run stating none of them, holds none.
    // see: The S&P 400's and 600's nights store every part's answer for every member, the market check its own
    // see: A frozen card on the S&P 400 or 600 states its sweep's figures and that no setting beat luck or the tester's bar
    const string AddIndexResultGates = @"
        ALTER TABLE index_family_result ADD COLUMN gates TEXT;
        ALTER TABLE sweep_answer ADD COLUMN setting TEXT;
        ALTER TABLE sweep_answer ADD COLUMN trades INTEGER;
        ALTER TABLE sweep_answer ADD COLUMN edge REAL;
        ALTER TABLE sweep_answer ADD COLUMN year_edges TEXT;
        ALTER TABLE sweep_answer ADD COLUMN without_largest REAL;
        ALTER TABLE sweep_answer ADD COLUMN settings_read INTEGER;
        ALTER TABLE sweep_answer ADD COLUMN meeting INTEGER;
        ALTER TABLE sweep_answer ADD COLUMN luck REAL;
        ALTER TABLE sweep_answer ADD COLUMN tester_run TEXT;
        ALTER TABLE sweep_answer ADD COLUMN adjusted REAL;
        ALTER TABLE sweep_answer ADD COLUMN tester_passed INTEGER;
    ";

    // From 20.9: each answer the idea generator stored, a row a prompt and reading version, with the prompt as it was put,
    // what the answer came to, its cause where refused and its text. Created empty, nothing copied and nothing dropped.
    // see: The idea generator proposes conditions in the winners' grammar by closed labels code turns into levels, judged as a procedure inside each fold
    const string CreateLoopIdeas = @"
        CREATE TABLE loop_idea (
            prompt_key     TEXT    NOT NULL,
            pin            INTEGER NOT NULL,
            version        TEXT    NOT NULL,
            index_code     TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            year           INTEGER NOT NULL,
            prompt         TEXT    NOT NULL,
            outcome        TEXT    NOT NULL CHECK (outcome IN ('answered', 'refused')),
            cause          TEXT,
            answer         TEXT,
            seconds        REAL,
            prompt_tokens  INTEGER,
            asked_at       TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            PRIMARY KEY (prompt_key, pin)
        ) STRICT;
    ";

    // From 20.3: each filer's names and tickers as the SEC's submissions state them, which the anonymiser reads; each
    // release's reading under a reading version, its four words or the cause it was refused for; and the probes' answers
    // over their samples. Each created empty, nothing copied and nothing dropped.
    // see: A release is read with every name and date in it replaced by a neutral word wherever it stands, and product names kept
    const string CreateReleaseReadings = @"
        CREATE TABLE release_filer (
            cik      TEXT NOT NULL PRIMARY KEY,
            names    TEXT NOT NULL,
            tickers  TEXT NOT NULL,
            read_at  TEXT NOT NULL,
            run_id   TEXT NOT NULL
        ) STRICT;

        CREATE TABLE release_reading (
            accession      TEXT    NOT NULL,
            pin            INTEGER NOT NULL,
            outcome        TEXT    NOT NULL,
            cause          TEXT,
            results        TEXT,
            outlook        TEXT,
            tone           TEXT,
            demand         TEXT,
            seconds        REAL,
            prompt_tokens  INTEGER,
            read_at        TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            PRIMARY KEY (accession, pin)
        ) STRICT;

        CREATE TABLE release_probe (
            kind       TEXT    NOT NULL,
            accession  TEXT    NOT NULL,
            pin        INTEGER NOT NULL,
            outcome    TEXT    NOT NULL,
            cause      TEXT,
            answer     TEXT,
            against    TEXT,
            matched    INTEGER,
            seconds    REAL,
            read_at    TEXT    NOT NULL,
            run_id     TEXT    NOT NULL,
            PRIMARY KEY (kind, accession, pin)
        ) STRICT;
    ";

    // From 20.2: each member's results release a row a filing, its text compressed beside the hash and length a reading
    // checks it by, and each day of the archive's index and each day's current filings the local run's slots read. Both
    // created empty, nothing copied and nothing dropped.
    // see: A member's results release is the EX-99 exhibit of its 8-K carrying item 2.02, stored compressed with the instant the SEC accepted it
    const string CreateReleases = @"
        CREATE TABLE release_document (
            accession    TEXT    PRIMARY KEY,
            cik          TEXT    NOT NULL,
            form         TEXT    NOT NULL,
            filed        TEXT    NOT NULL,
            accepted_at  TEXT    NOT NULL,
            exhibit      TEXT    NOT NULL,
            url          TEXT    NOT NULL,
            text_gzip    BLOB    NOT NULL,
            text_sha256  TEXT    NOT NULL,
            text_length  INTEGER NOT NULL,
            run_id       TEXT    NOT NULL
        ) STRICT;

        CREATE INDEX release_document_by_cik ON release_document (cik, accepted_at);

        CREATE TABLE release_day (
            day            TEXT    NOT NULL,
            source         TEXT    NOT NULL,
            posted         INTEGER NOT NULL,
            requests       INTEGER NOT NULL,
            announcements  INTEGER NOT NULL,
            results        INTEGER NOT NULL,
            stored         INTEGER NOT NULL,
            read_at        TEXT    NOT NULL,
            run_id         TEXT    NOT NULL,
            PRIMARY KEY (day, source)
        ) STRICT;
    ";

    // From 20.1: the reading versions the local run reads under, a row a version written by hand, each pinning the
    // model, its file by its path under LM Studio's models folder and the file's hash, size and modified instant, the
    // runtime as an answer stated it, the instruction's version and the settings, with the instant its history read
    // completed, none until it has. Created empty, nothing copied and nothing dropped.
    // see: The local run is a process of its own at two slots outside the night and refuses any model file or prompt but its pin, whatever runtime answers
    const string CreateReadingPins = @"
        CREATE TABLE reading_pin (
            id                    INTEGER PRIMARY KEY,
            model                 TEXT    NOT NULL,
            model_file            TEXT    NOT NULL,
            sha256                TEXT    NOT NULL,
            size                  INTEGER NOT NULL,
            modified              TEXT    NOT NULL,
            runtime_name          TEXT    NOT NULL,
            runtime_version       TEXT    NOT NULL,
            prompt_version        TEXT    NOT NULL,
            temperature           REAL    NOT NULL,
            seed                  INTEGER NOT NULL,
            answer_tokens         INTEGER NOT NULL,
            context               INTEGER NOT NULL,
            cutoff                TEXT    NOT NULL,
            written_at            TEXT    NOT NULL,
            history_completed_at  TEXT,
            run_id                TEXT    NOT NULL
        ) STRICT;
    ";

    // From the 17.3 correction of 2026-10-16: the SEC's own ticker file a read at a time, a row a ticker it lists, which
    // the quarters fetch reads for a member's filer; and the column saying where a company row's CIK came from, the
    // provider's answer or the SEC's file, null on a row written before it. Created and added empty, nothing copied and
    // nothing dropped.
    // see: A member's filer is the one the SEC's own ticker file names for it, and the provider's only where the file names none
    const string AddSecTickers = @"
        CREATE TABLE sec_ticker (
            ticker   TEXT NOT NULL,
            cik      TEXT NOT NULL,
            title    TEXT NOT NULL,
            run_id   TEXT NOT NULL,
            read_at  TEXT NOT NULL,
            PRIMARY KEY (ticker, run_id)
        ) STRICT;

        ALTER TABLE company ADD COLUMN cik_source TEXT CHECK (cik_source IS NULL OR cik_source IN ('provider', 'sec'));
    ";

    // The insiders' trades from 19.13: a row a transaction of a Form 4 or 4/A's table of shares, under its filing's
    // accession and its place in the table, append-only; a row a span its readers read whole, a quarter of the SEC's data
    // sets or a day of the archive's index; and the setup ledger's four insider readings, a column a reading after every
    // column before them, null on a row written before them until the history is built again. Created and added empty,
    // nothing copied and nothing dropped.
    // see: Insiders' trades are read from their Form 4 filings, and only open-market purchases and sales are counted
    const string AddInsiderTrades = @"
        CREATE TABLE insider_trade (
            cik             TEXT    NOT NULL,
            ticker          TEXT,
            accession       TEXT    NOT NULL,
            filed           TEXT    NOT NULL,
            form            TEXT    NOT NULL,
            amends          TEXT,
            original_filed  TEXT,
            owners          TEXT    NOT NULL,
            owner_ciks      TEXT    NOT NULL,
            director        INTEGER NOT NULL,
            officer         INTEGER NOT NULL,
            title           TEXT,
            ten_percent     INTEGER NOT NULL,
            sequence        INTEGER NOT NULL,
            security        TEXT    NOT NULL,
            traded          TEXT    NOT NULL,
            code            TEXT    NOT NULL,
            shares          TEXT    NOT NULL,
            price           TEXT,
            acquired        INTEGER NOT NULL,
            held_after      TEXT,
            planned         INTEGER,
            direct          INTEGER NOT NULL,
            nature          TEXT,
            source          TEXT    NOT NULL,
            run_id          TEXT    NOT NULL,
            PRIMARY KEY (accession, sequence)
        ) STRICT;

        CREATE INDEX insider_trade_by_filer ON insider_trade (cik, filed);

        CREATE TABLE insider_read (
            first_day  TEXT    NOT NULL,
            last_day   TEXT    NOT NULL,
            source     TEXT    NOT NULL,
            run_id     TEXT    NOT NULL,
            read_at    TEXT    NOT NULL,
            filings    INTEGER NOT NULL,
            stored     INTEGER NOT NULL,
            PRIMARY KEY (first_day, source)
        ) STRICT;

        ALTER TABLE setup ADD COLUMN insider_net_buy REAL;
        ALTER TABLE setup ADD COLUMN insider_buyers REAL;
        ALTER TABLE setup ADD COLUMN insider_officer_buy REAL;
        ALTER TABLE setup ADD COLUMN insider_unplanned_sale REAL;
    ";

    // The setup ledger's published price and volume factors from 19.12, a column a reading after every column before
    // them, each a statistic as every reading is and null on a row written before them until the history is built
    // again; every row is kept in place. And the table of which readings go with winners, a row a run, index, family and
    // reading, which the walk-forward tester's monthly step writes. Added and created empty, nothing dropped.
    // see: The published price and volume factors are ledger readings for the engines to search, and no factor chooses a stock
    // see: Which readings go with winners is worked by the monthly run and stored, and the words move no rule
    const string AddFactorReadings = @"
        ALTER TABLE setup ADD COLUMN return_week REAL;
        ALTER TABLE setup ADD COLUMN return_month REAL;
        ALTER TABLE setup ADD COLUMN largest_return REAL;
        ALTER TABLE setup ADD COLUMN volatility_month REAL;
        ALTER TABLE setup ADD COLUMN residual_volatility REAL;
        ALTER TABLE setup ADD COLUMN beta REAL;
        ALTER TABLE setup ADD COLUMN skewness REAL;
        ALTER TABLE setup ADD COLUMN close_place REAL;
        ALTER TABLE setup ADD COLUMN up_volume_share REAL;
        ALTER TABLE setup ADD COLUMN price_volume_correlation REAL;
        ALTER TABLE setup ADD COLUMN illiquidity REAL;
        ALTER TABLE setup ADD COLUMN overnight_less_intraday REAL;
        ALTER TABLE setup ADD COLUMN sector_month REAL;
        ALTER TABLE setup ADD COLUMN sector_quarter REAL;
        ALTER TABLE setup ADD COLUMN low_ratio REAL;
        ALTER TABLE setup ADD COLUMN streak REAL;
        ALTER TABLE setup ADD COLUMN volume_slope REAL;
        ALTER TABLE setup ADD COLUMN alpha_one REAL;
        ALTER TABLE setup ADD COLUMN alpha_two REAL;
        ALTER TABLE setup ADD COLUMN alpha_three REAL;
        ALTER TABLE setup ADD COLUMN alpha_four REAL;
        ALTER TABLE setup ADD COLUMN alpha_six REAL;

        CREATE TABLE loop_link (
            run_id       TEXT    NOT NULL,
            month        TEXT    NOT NULL,
            index_code   TEXT    NOT NULL,
            family       TEXT    NOT NULL,
            reading      TEXT    NOT NULL,
            setups       INTEGER NOT NULL,
            years        INTEGER NOT NULL,
            correlation  REAL,
            same_way     REAL,
            shuffled     REAL,
            words        TEXT    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, reading)
        ) STRICT;
    ";

    // Every stored trade's fill at the next session's open, a row a trade the fill step has priced, keyed by the table
    // the trade is stored in and that table's own key: the session it was bought on, the open as a price at the trade's
    // own scale, where that open stood against the plan, and its result, benchmark and edge at the open in the risk the
    // close set; or, for a trade whose stock holds no next session or no open on it, why it holds none. A trade still
    // waiting on its next session has no row. And the ledger's setups gain their fill and where it stood, their result,
    // benchmark and edge read at the open from 19.10. Created and added empty, nothing copied and nothing dropped.
    // see: A trade's entry is priced at the next session's open by a fill step of its own, and no rule's version moves because of it
    const string CreateTradeFills = @"
        CREATE TABLE trade_fill (
            source        TEXT NOT NULL CHECK (source IN ('family_trade', 'index_family_trade', 'index_rule_trade', 'rule_pick', 'heavyweight_holding', 'heavyweight_rule_holding', 'index_heavyweight_holding', 'index_heavyweight_rule_holding', 'forward_return')),
            index_code    TEXT NOT NULL,
            owner         TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            filled_on     TEXT,
            fill          TEXT,
            past          TEXT CHECK (past IN ('stop', 'target')),
            result        REAL,
            benchmark     REAL,
            members       INTEGER,
            edge          REAL,
            reason        TEXT,
            filled_at     TEXT NOT NULL,
            PRIMARY KEY (source, index_code, owner, ticker, session_date)
        ) STRICT;

        ALTER TABLE setup ADD COLUMN fill TEXT;
        ALTER TABLE setup ADD COLUMN past TEXT;
    ";

    // The monthly per-rule test's results, written once by the walk-forward tester: a row a run, index, family and rule,
    // each variant read against its live or provisional rule and each live or provisional rule against its own
    // benchmark, a rule the history cannot walk stored with why and no figure; and a row a test year beside it with each
    // side's units and total. Both created empty, nothing copied and nothing dropped.
    // see: Every registered rule is tested each month on the test years, each variant against its live rule and each live rule against its benchmark
    const string CreateLoopRules = @"
        CREATE TABLE loop_rule (
            run_id         TEXT    NOT NULL,
            month          TEXT    NOT NULL,
            index_code     TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            rule           TEXT    NOT NULL,
            standing       TEXT    NOT NULL CHECK (standing IN ('live', 'provisional', 'variant')),
            words          TEXT    NOT NULL,
            against        TEXT    NOT NULL,
            unit           TEXT    NOT NULL,
            units          INTEGER,
            blocks         INTEGER,
            adjusted       REAL,
            gate           INTEGER,
            stable         INTEGER,
            counted        INTEGER,
            better         INTEGER,
            trimmed        REAL,
            counts         INTEGER,
            passed         INTEGER NOT NULL,
            why            TEXT,
            PRIMARY KEY (run_id, index_code, family, rule)
        ) STRICT;

        CREATE TABLE loop_rule_year (
            run_id          TEXT    NOT NULL,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            rule            TEXT    NOT NULL,
            year            INTEGER NOT NULL,
            complete        INTEGER NOT NULL,
            units           INTEGER NOT NULL,
            total           REAL    NOT NULL,
            compared_units  INTEGER NOT NULL,
            compared_total  REAL    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, rule, year)
        ) STRICT;
    ";

    // Every member's ledger readings on a night, a row a member an index a night, written by the setup ledger's night
    // step, which the chart of what is behind a stock reads for its percentiles among the members and its push. The
    // readings are the catalogue's in its order as a list, none where the night read none, statistics and never money,
    // with the catalogue's version they were read under. Kept for good, as a past night's page reads its own night's.
    // see: A pick's card and a stock's page draw what is behind it by heading, its percentiles always and its push where the score passed
    const string CreateLedgerReadings = @"
        CREATE TABLE ledger_reading (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            readings      TEXT NOT NULL,
            pin           TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;
    ";

    // The learned score's models by their kind: the ridge score's, every row stored before 17.15, and from 17.15 its
    // challenger's trees, fitted on the same rows of the same fold and stored beside it. A rebuild rather than an alter,
    // because the kind joins the primary key, which SQLite cannot change in place; every row is copied across as the
    // ridge score's before the old table goes.
    // see: The learned score's challenger is a tree ensemble fitted by FastTree and scored by code from its stored trees, put only where it passes and earns more than the ridge score
    const string LoopModelKinds = @"
        CREATE TABLE loop_model_rebuilt (
            run_id          TEXT    NOT NULL,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            kind            TEXT    NOT NULL,
            year            INTEGER NOT NULL,
            learned_from    TEXT    NOT NULL,
            learned_before  TEXT    NOT NULL,
            setups          INTEGER NOT NULL,
            readings        TEXT    NOT NULL,
            parameters      TEXT    NOT NULL,
            hash            TEXT    NOT NULL,
            pin             TEXT    NOT NULL,
            words           TEXT    NOT NULL,
            PRIMARY KEY (run_id, family, kind, year)
        ) STRICT;

        INSERT INTO loop_model_rebuilt (run_id, index_code, family, kind, year, learned_from, learned_before, setups, readings, parameters, hash, pin, words)
        SELECT run_id, index_code, family, 'ridge', year, learned_from, learned_before, setups, readings, parameters, hash, pin, words FROM loop_model;

        DROP TABLE loop_model;

        ALTER TABLE loop_model_rebuilt RENAME TO loop_model;
    ";

    // The exit of the menu an S&P 500 pullback pick is walked under where an approval stored one for the swing filter's
    // page, its trade scored under a horizon of its own so the swing filter's rows keep their plan's own outcome for every
    // candidate that reads them. A pick listed before the change, or under the plan's own exit, holds none.
    // see: The S&P 500's pullback is proposed for and changed through the Loop, the shape clock's moves among its sources
    const string AddFamilyPickExit = @"
        ALTER TABLE family_pick ADD COLUMN exit INTEGER;
    ";

    // The exit of the menu an S&P 500 breakout's or drift's pick is walked under where an approval stored one, and its
    // stop's distance in the night's typical moves, which a trail of the menu is counted in. A row stored before the
    // change, or under the family's own exit, holds neither.
    // see: An approved change registers the family's live rule again at the change on every index, and the rule it replaces runs beside it for 63 sessions or in the background where the family holds nine
    const string AddFamilyResultExit = @"
        ALTER TABLE family_result ADD COLUMN exit INTEGER;
        ALTER TABLE family_result ADD COLUMN risk_moves REAL;
    ";

    // The setup ledger's valuation reading: a stock's earnings over its value placed among the same figure at the ends of
    // its own twelve quarters, a share, none where a part of it is missing. The rows standing keep none until the
    // history is built again.
    // see: The valuation reading reads the prices before the store's year at the store's scale from the history pulled for those years
    const string AddValuePlace = @"
        ALTER TABLE setup ADD COLUMN value_place REAL;
    ";

    // What the name page reads of the years before the store's own, from the chart averages step: each name's typical
    // earnings move over every print the store holds, with how many it read and left out and the pull it read, and its
    // month-end closes over the pulled history and the stored year at the bar store's scale, with the pull and the ratio
    // that brought them to it, or why none was read.
    // see: A stock's typical earnings move is the median size of its reaction over every print the store holds, read through the history pulled before its year
    // see: The long view draws the month-end closes over the pulled history at the bar store's scale with the plan's levels on the same prices
    const string CreatePageHistory = @"
        CREATE TABLE earnings_move (
            ticker       TEXT NOT NULL,
            night        TEXT NOT NULL,
            prints       INTEGER NOT NULL,
            unread       INTEGER NOT NULL,
            first_print  TEXT,
            median_move  REAL,
            pull         TEXT,
            reason       TEXT,
            PRIMARY KEY (ticker)
        ) STRICT;

        CREATE TABLE long_view (
            ticker  TEXT NOT NULL,
            night   TEXT NOT NULL,
            closes  TEXT NOT NULL,
            pull    TEXT,
            ratio   TEXT,
            reason  TEXT,
            PRIMARY KEY (ticker)
        ) STRICT;
    ";

    // What the name page's quarter, analysts and dividend regions read beside the quarters: each quarter's gross profit,
    // capital spending, free cash flow and dividends paid with a mark saying the fetch read them, the analysts' mean
    // rating and target on the company row, the earnings trend's four forward periods a fetch, each dividend the night's
    // bulk answer or the dividends history named for a member, and the Treasury's 10-year par yield a session.
    // see: The quarters fetch keeps the gross profit and cash flow lines, the estimate trend and the analysts' mean and target its answer carries
    // see: Each dividend a member paid is kept from the night's bulk answer and from one history run, and read as the provider restated it on the day it was read
    // see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row
    const string CreateReportParts = @"
        ALTER TABLE reported_quarter ADD COLUMN gross_profit TEXT;
        ALTER TABLE reported_quarter ADD COLUMN capital_spending TEXT;
        ALTER TABLE reported_quarter ADD COLUMN free_cash_flow TEXT;
        ALTER TABLE reported_quarter ADD COLUMN dividends_paid TEXT;
        ALTER TABLE reported_quarter ADD COLUMN lines_read INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE company ADD COLUMN rating_mean REAL;
        ALTER TABLE company ADD COLUMN target_price TEXT;

        CREATE TABLE estimate_trend (
            ticker             TEXT NOT NULL,
            fetched_at         TEXT NOT NULL,
            period             TEXT NOT NULL CHECK (period IN ('0q', '+1q', '0y', '+1y')),
            period_end         TEXT NOT NULL,
            eps_average        TEXT,
            eps_low            TEXT,
            eps_high           TEXT,
            eps_year_ago       TEXT,
            eps_analysts       INTEGER,
            revenue_average    TEXT,
            revenue_low        TEXT,
            revenue_high       TEXT,
            revenue_year_ago   TEXT,
            revenue_analysts   INTEGER,
            eps_now              TEXT,
            eps_seven_days_ago   TEXT,
            eps_thirty_days_ago  TEXT,
            eps_sixty_days_ago   TEXT,
            eps_ninety_days_ago  TEXT,
            up_last_seven_days   INTEGER,
            up_last_thirty_days  INTEGER,
            down_last_seven_days INTEGER,
            down_last_thirty_days INTEGER,
            PRIMARY KEY (ticker, fetched_at, period)
        ) STRICT;

        CREATE TABLE dividend_event (
            ticker       TEXT NOT NULL,
            ex_date      TEXT NOT NULL,
            amount       TEXT NOT NULL,
            unadjusted   TEXT,
            declared_on  TEXT,
            record_on    TEXT,
            paid_on      TEXT,
            period       TEXT,
            currency     TEXT,
            source       TEXT NOT NULL CHECK (source IN ('night', 'history')),
            run_id       TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;

        CREATE TABLE treasury_yield (
            session_date  TEXT NOT NULL,
            ten_year      REAL NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (session_date)
        ) STRICT;
    ";

    // A name page's ask for the delayed quote in the regular session, a row a press, and the quote the worker's quote job
    // asked for it: the price and its own time, the previous close and the change on it, and each band's distance at the
    // price in typical days' moves, read off the stored night it names.
    // see: The name page draws a delayed quote in the regular session, asked by a worker job at most every five minutes under a day's cap
    const string CreateLiveQuotes = @"
        CREATE TABLE quote_request (
            ticker    TEXT NOT NULL,
            asked_at  TEXT NOT NULL,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;

        CREATE TABLE live_quote (
            ticker          TEXT NOT NULL,
            asked_at        TEXT NOT NULL,
            answered_at     TEXT NOT NULL,
            quoted_at       TEXT NOT NULL,
            price           TEXT NOT NULL,
            previous_close  TEXT,
            change          TEXT,
            change_pct      REAL,
            night           TEXT,
            distances       TEXT NOT NULL,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;
    ";

    // The chart's averages over the sessions the indicator rows leave empty, read through the sessions before the store's
    // year from the pulled history: a row an average a name, its sessions and values as a list, the pull they came from,
    // or why none was read.
    // see: The chart's averages are read over the sessions before the store's year from the pulled history at the store's scale, by a step whose figures only the name and chart pages draw
    const string CreateChartAverages = @"
        CREATE TABLE chart_average (
            ticker    TEXT NOT NULL,
            name      TEXT NOT NULL CHECK (name IN ('sma20', 'sma50', 'sma200')),
            night     TEXT NOT NULL,
            sessions  TEXT NOT NULL,
            pull      TEXT,
            reason    TEXT,
            PRIMARY KEY (ticker, name)
        ) STRICT;
    ";

    // What an approval reads and writes, and the alarm: the change each proposal makes in the form an approval applies;
    // the rule today's trades over a run's test years, the alarm's reference; the operator's decisions, each once a
    // proposal of a run; what the apply step did with each; the S&P 400's and 600's provisional settings an approval
    // stands from, a row a change and never edited; each live rule's periods, each written once every trade that ended in
    // it holds its edge and read against the reference of the tester run it names; the exit an index page's trade is
    // walked under with its stop's distance in typical moves; and the change a card's rule stands at where an approval
    // set one.
    // see: An approved change is applied by the night's own build on the index it was approved on alone
    // see: The live alarm flags a rule whose edge stood under its reference's fifth percentile two periods running
    const string CreateLoopApprovals = @"
        ALTER TABLE loop_proposal ADD COLUMN change TEXT;
        ALTER TABLE index_family_trade ADD COLUMN exit INTEGER;
        ALTER TABLE index_family_trade ADD COLUMN risk_moves REAL;
        ALTER TABLE decision_card ADD COLUMN approved TEXT;

        CREATE TABLE loop_reference (
            run_id      TEXT    NOT NULL,
            index_code  TEXT    NOT NULL,
            family      TEXT    NOT NULL,
            place       INTEGER NOT NULL,
            entered     TEXT    NOT NULL,
            edge        REAL    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, place)
        ) STRICT;

        CREATE TABLE loop_decision (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            proposal    TEXT NOT NULL,
            decision    TEXT NOT NULL CHECK (decision IN ('approved', 'declined')),
            reason      TEXT,
            decided_at  TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, proposal)
        ) STRICT;

        CREATE TABLE loop_applied (
            run_id      TEXT NOT NULL,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            proposal    TEXT NOT NULL,
            applied_at  TEXT NOT NULL,
            outcome     TEXT NOT NULL CHECK (outcome IN ('applied', 'refused')),
            words       TEXT NOT NULL,
            PRIMARY KEY (run_id, index_code, family, proposal)
        ) STRICT;

        CREATE TABLE provisional_setting (
            id          INTEGER PRIMARY KEY,
            index_code  TEXT NOT NULL,
            family      TEXT NOT NULL,
            change      TEXT NOT NULL,
            words       TEXT NOT NULL,
            set_at      TEXT NOT NULL,
            run_id      TEXT NOT NULL,
            proposal    TEXT NOT NULL
        ) STRICT;

        CREATE TABLE loop_alarm (
            index_code  TEXT    NOT NULL,
            family      TEXT    NOT NULL,
            period      TEXT    NOT NULL,
            trades      INTEGER NOT NULL,
            edge        REAL,
            edge_floor  REAL,
            counted     INTEGER NOT NULL,
            under       INTEGER NOT NULL,
            streak      INTEGER NOT NULL,
            flagged     INTEGER NOT NULL,
            reference   TEXT    NOT NULL,
            run_id      TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, period)
        ) STRICT;
    ";

    // Each learned score a tester run fits, a family and a fold's year a row, its parameters whole with their hash, the
    // window it learned on and the pin of the code that fitted it; and a card's rank under its index's score and its part
    // of setups like the pick.
    // see: A fitted statistical model is a rule
    // see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index
    const string CreateLoopModels = @"
        CREATE TABLE loop_model (
            run_id          TEXT    NOT NULL,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            year            INTEGER NOT NULL,
            learned_from    TEXT    NOT NULL,
            learned_before  TEXT    NOT NULL,
            setups          INTEGER NOT NULL,
            readings        TEXT    NOT NULL,
            parameters      TEXT    NOT NULL,
            hash            TEXT    NOT NULL,
            pin             TEXT    NOT NULL,
            words           TEXT    NOT NULL,
            PRIMARY KEY (run_id, family, year)
        ) STRICT;

        ALTER TABLE decision_card ADD COLUMN score_rank INTEGER;
        ALTER TABLE decision_card ADD COLUMN similar TEXT;
    ";

    // Each reading's spread over a family's finished listings in a tester run: the units holding it, the winners and the
    // losers among them, each side's median and the mean edge of each tenth in the reading's order.
    // see: Winners against losers proposes a condition only where it beats a within-night shuffle of its own search
    const string CreateLoopReadings = @"
        CREATE TABLE loop_reading (
            run_id          TEXT    NOT NULL,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            reading         TEXT    NOT NULL,
            units           INTEGER NOT NULL,
            winners         INTEGER NOT NULL,
            losers          INTEGER NOT NULL,
            winners_median  REAL,
            losers_median   REAL,
            deciles         TEXT    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, reading)
        ) STRICT;
    ";

    // The exit a family rule's trade was kept under, none for the rule's own; the autopsy's finding a proposal states;
    // and the autopsy's figures of a family's finished trades, one row a run, family and figure.
    // see: The engines' hooks are eight forms a registration states and all default off, and every source a rule pins moves only in a checkpoint that registers every rule reading it again
    // see: The trade autopsy proposes exits of a fixed menu that only a checkpoint widens, each tested as the procedure that chose it
    const string CreateLoopFindings = @"
        ALTER TABLE family_trade ADD COLUMN exit INTEGER;
        ALTER TABLE index_rule_trade ADD COLUMN exit INTEGER;
        ALTER TABLE loop_proposal ADD COLUMN finding TEXT;

        CREATE TABLE loop_finding (
            run_id      TEXT    NOT NULL,
            index_code  TEXT    NOT NULL,
            family      TEXT    NOT NULL,
            figure      TEXT    NOT NULL,
            value       REAL,
            trades      INTEGER NOT NULL,
            words       TEXT    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, figure)
        ) STRICT;
    ";

    // The walk-forward tester's record: one row a run on an index, one a proposal it tested with its verdict, and one a
    // proposal's test year with the setting its fold chose and each side's units and total edge after costs.
    // see: A proposal passes the tester on a block sign-flip test of its total edge after costs against the current rule, corrected within a run and held to a fixed bar across runs
    const string CreateLoopTests = @"
        CREATE TABLE loop_run (
            run_id      TEXT    NOT NULL PRIMARY KEY,
            month       TEXT    NOT NULL,
            index_code  TEXT    NOT NULL,
            through     TEXT    NOT NULL,
            started_at  TEXT    NOT NULL,
            ended_at    TEXT    NOT NULL,
            folds       INTEGER NOT NULL
        ) STRICT;

        CREATE TABLE loop_proposal (
            run_id         TEXT    NOT NULL,
            index_code     TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            proposal       TEXT    NOT NULL,
            words          TEXT,
            current_words  TEXT    NOT NULL,
            unit           TEXT    NOT NULL,
            units          INTEGER NOT NULL,
            blocks         INTEGER NOT NULL,
            adjusted       REAL,
            gate           INTEGER NOT NULL,
            stable         INTEGER NOT NULL,
            counted        INTEGER NOT NULL,
            better         INTEGER NOT NULL,
            trimmed        REAL,
            counts         INTEGER NOT NULL,
            detectable     REAL,
            stable_folds   INTEGER NOT NULL,
            passed         INTEGER NOT NULL,
            PRIMARY KEY (run_id, index_code, family, proposal)
        ) STRICT;

        CREATE TABLE loop_test (
            run_id          TEXT    NOT NULL,
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            proposal        TEXT    NOT NULL,
            year            INTEGER NOT NULL,
            complete        INTEGER NOT NULL,
            chosen          TEXT,
            current_units   INTEGER NOT NULL,
            proposed_units  INTEGER NOT NULL,
            current_total   REAL    NOT NULL,
            proposed_total  REAL    NOT NULL,
            PRIMARY KEY (run_id, index_code, family, proposal, year)
        ) STRICT;
    ";

    // The SEC's facts as first filed, one row a filer, concept and period, which the night's filings refresh and the
    // whole refresh write and the ledger reads; one row a filer each time its facts were asked for; one row a day of
    // the archive's daily index the refresh has read; and the five business readings a setup reads from the facts.
    // see: The SEC's facts are stored as first filed in a table the night reads, and a setup's business readings read those filed before its session
    // see: The night refreshes the facts and the insiders' trades of the members that filed since its last read of the archive's daily index, after the close under its own limit
    const string CreateFiledFacts = @"
        CREATE TABLE filed_fact (
            cik           TEXT NOT NULL,
            concept       TEXT NOT NULL,
            period_start  TEXT NOT NULL,
            period_end    TEXT NOT NULL,
            dollars       TEXT NOT NULL,
            filed         TEXT NOT NULL,
            form          TEXT NOT NULL,
            accession     TEXT NOT NULL,
            run_id        TEXT NOT NULL,
            PRIMARY KEY (cik, concept, period_start, period_end)
        ) STRICT;

        CREATE TABLE filed_fact_pull (
            cik        TEXT    NOT NULL,
            pulled_at  TEXT    NOT NULL,
            run_id     TEXT    NOT NULL,
            accession  TEXT,
            stored     INTEGER NOT NULL,
            PRIMARY KEY (cik, pulled_at)
        ) STRICT;

        CREATE TABLE filing_day (
            day        TEXT    NOT NULL PRIMARY KEY,
            run_id     TEXT    NOT NULL,
            read_at    TEXT    NOT NULL,
            posted     INTEGER NOT NULL,
            filings    INTEGER NOT NULL,
            members    INTEGER NOT NULL,
            refreshed  INTEGER NOT NULL
        ) STRICT;

        ALTER TABLE setup ADD COLUMN revenue_growth REAL;
        ALTER TABLE setup ADD COLUMN growth_change REAL;
        ALTER TABLE setup ADD COLUMN gross_margin_change REAL;
        ALTER TABLE setup ADD COLUMN operating_margin_change REAL;
        ALTER TABLE setup ADD COLUMN cash_over_income REAL;

        CREATE TABLE ledger_summary (
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            year            INTEGER NOT NULL,
            setups          INTEGER NOT NULL,
            live_passes     INTEGER NOT NULL,
            night_rows      INTEGER NOT NULL,
            picked          INTEGER NOT NULL,
            settled         INTEGER NOT NULL,
            result_mean     REAL,
            edge_mean       REAL,
            result_deciles  TEXT,
            edge_deciles    TEXT,
            refreshed_at    TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, year)
        ) STRICT;
    ";

    // The setup ledger: one row a member-session a family's loose gates pass on an index, with the live rule's own
    // pass beside it, its plan as prices, its readings as they stood, and what its path came to under the plan's exit
    // against the same plan on every member that night; and one row a family, index and session with the members
    // the gates were read over. A reading the inputs do not reach is null and never nought.
    // see: A setup is every member-session a family's loose gates pass, and its readings are defined once and read as they stood
    // see: The bars the fetcher drops are kept in a table of their own that no night reads, and a setup is stored as its anchor
    const string CreateLedger = @"
        CREATE TABLE setup (
            index_code               TEXT    NOT NULL,
            family                   TEXT    NOT NULL,
            ticker                   TEXT    NOT NULL,
            session_date             TEXT    NOT NULL,
            rule                     TEXT    NOT NULL,
            live_pass                INTEGER NOT NULL,
            picked                   INTEGER,
            entry                    TEXT    NOT NULL,
            stop                     TEXT    NOT NULL,
            target                   TEXT,
            trail                    TEXT,
            cap                      INTEGER NOT NULL,
            risk_moves               REAL,
            close_over_twenty        REAL,
            close_over_fifty        REAL,
            close_over_long       REAL,
            fifty_over_long       REAL,
            move_share               REAL,
            rsi                      REAL,
            rsi_up                   REAL,
            volume_ratio             REAL,
            return_quarter               REAL,
            return_half_year              REAL,
            return_twelve_less_one   REAL,
            strength                 REAL,
            strength_twelve_less_one REAL,
            high_ratio               REAL,
            since_high               REAL,
            depth                    REAL,
            dry_up                   REAL,
            gap_down                 REAL,
            rsi_low                  REAL,
            tightness                REAL,
            liquidity                REAL,
            earnings_sessions        REAL,
            surprise_sessions        REAL,
            surprise_percent         REAL,
            reward_to_risk           REAL,
            freshness                REAL,
            band_strength            REAL,
            volume_multiple          REAL,
            range_ratio              REAL,
            reaction_moves           REAL,
            breadth                  REAL,
            highs_less_lows          REAL,
            index_over_long       REAL,
            vix                      REAL,
            vix_change               REAL,
            mid_over_large           REAL,
            small_over_large         REAL,
            credit_over_fifty       REAL,
            profit                   REAL,
            coverage                 REAL,
            result                   REAL,
            benchmark                REAL,
            cost                     REAL,
            edge                     REAL,
            edge_after_cost          REAL,
            sessions                 INTEGER,
            end                      TEXT    NOT NULL,
            ended_on                 TEXT,
            settled                  INTEGER NOT NULL,
            source                   TEXT    NOT NULL,
            pin                      TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, ticker, session_date)
        ) STRICT;

        CREATE INDEX setup_open ON setup (index_code, settled, session_date);

        CREATE TABLE setup_night (
            index_code      TEXT    NOT NULL,
            family          TEXT    NOT NULL,
            session_date    TEXT    NOT NULL,
            members         INTEGER NOT NULL,
            setups          INTEGER NOT NULL,
            live_passes     INTEGER NOT NULL,
            source          TEXT    NOT NULL,
            PRIMARY KEY (index_code, family, session_date)
        ) STRICT;
    ";

    // The bars the fetcher drops as they fall out of the year it keeps, copied here in the transaction that drops them
    // and never read by a night: a setup's path, replayed from them under any exit from the anchor the setup stores.
    // see: The bars the fetcher drops are kept in a table of their own that no night reads, and a setup is stored as its anchor
    const string CreateKeptBar = @"
        CREATE TABLE kept_bar (
            ticker        TEXT    NOT NULL,
            session_date  TEXT    NOT NULL,
            open          TEXT    NOT NULL,
            high          TEXT    NOT NULL,
            low           TEXT    NOT NULL,
            close         TEXT    NOT NULL,
            volume        INTEGER NOT NULL,
            source        TEXT    NOT NULL,
            observed_at   TEXT    NOT NULL,
            raw_close     TEXT,
            kept_on       TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // The cards' rule rows: one row a standing rule, index and night, live or variant, with whether the night
    // evaluated it, how many it listed with zeros, how many members passed each of its gates and every gate before,
    // its empty stretch and the mark the stretch is read against, written by the night or replayed from the pulled
    // history; one row a pick of a rule whose list no other table keeps, the swing filter's variants, with its plan,
    // the figures that listed it and its end as the walk ends it; and one row a member forming a breakout under a
    // breakout rule on a night, at most the stated rows a rule with the whole count on each.
    // see: A variant's picks are shown on its card when chosen and its results on paper trading beside its verdict, never on Tonight
    // see: The forming list advises and never lists a stock
    // see: A card's stretch line counts its mark over past empty nights and draws none under thirty completed stretches
    const string CreateRuleCards = @"
        CREATE TABLE rule_night (
            index_code      TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            family          TEXT NOT NULL,
            rule            TEXT NOT NULL,
            evaluated       INTEGER NOT NULL,
            listed          INTEGER NOT NULL,
            gates           TEXT,
            stretch         INTEGER,
            mark            INTEGER,
            flagged         INTEGER NOT NULL,
            completed       INTEGER,
            sessions        INTEGER,
            source          TEXT NOT NULL,
            PRIMARY KEY (index_code, session_date, family, rule)
        ) STRICT;

        CREATE TABLE rule_pick (
            index_code      TEXT NOT NULL,
            rule            TEXT NOT NULL,
            ticker          TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            family          TEXT NOT NULL,
            place           INTEGER NOT NULL,
            entry           TEXT NOT NULL,
            stop            TEXT,
            target          TEXT,
            reward_to_risk  REAL,
            cap             INTEGER NOT NULL,
            why             TEXT NOT NULL,
            ended_on        TEXT,
            result          REAL,
            PRIMARY KEY (index_code, rule, ticker, session_date)
        ) STRICT;

        CREATE TABLE forming_row (
            index_code      TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            rule            TEXT NOT NULL,
            place           INTEGER NOT NULL,
            ticker          TEXT NOT NULL,
            close           TEXT NOT NULL,
            high            TEXT NOT NULL,
            moves_under     REAL NOT NULL,
            volume_needed   REAL NOT NULL,
            volume          REAL NOT NULL,
            range_ratio     REAL NOT NULL,
            missing         TEXT NOT NULL,
            next_earnings   TEXT,
            forming         INTEGER NOT NULL,
            PRIMARY KEY (index_code, session_date, rule, place)
        ) STRICT;
    ";

    // Each holding of a fund's filing, the shares the fund held and their value in dollars as the filing states them,
    // which give the price the fund valued a share at on the quarter's end; null where the filing states neither, as the
    // schedules before the first N-PORT state none, and on rows a pull wrote before the columns were, filled by the next
    // holdings pull reading the quarter.
    // see: Membership as it stood is rebuilt from the funds' quarterly holdings filed with the SEC, matched by ISIN and then by name
    const string AddPulledHoldingValue = @"
        ALTER TABLE pulled_holding ADD COLUMN shares TEXT;
        ALTER TABLE pulled_holding ADD COLUMN value_usd TEXT;
    ";

    // Each holding of a registered S&P 400 or 600 heavyweights rule's book, its lead over its sector's members' mean at the
    // rebalance that bought it, none for a design (b) rule, which reads no lead over a sector.
    // see: An S&P 400 or 600 heavyweights holding keeps the lead it was bought on
    const string AddIndexRuleHoldingLead = @"
        ALTER TABLE index_heavyweight_rule_holding ADD COLUMN lead REAL;
    ";

    // Each holding of an S&P 400's or 600's book, its lead over its sector's members' mean at the rebalance that bought it,
    // none on a holding bought before the book stored one.
    // see: An S&P 400 or 600 heavyweights holding keeps the lead it was bought on
    const string AddIndexHoldingLead = @"
        ALTER TABLE index_heavyweight_holding ADD COLUMN lead REAL;
    ";

    // Where the night's follower found each taken trade ended, the session, the close it was sold at as the stock traded
    // that day, why and its result from the fill, in multiples of its risk or in per cent for a holding with no stop; the
    // operator's own record, one row an index and family, written by the follower over every trade the operator took, with
    // the rule's own picks listed on the same nights beside it, each followed from the plan's buy; and
    // the dividend part of each answer the quarters fetch stores, the forward rate, the last declared ex-date and each
    // year's count, which a pick's card estimates the next ex-date from where the calendar declares none.
    // see: The operator's own record states its average result once twenty of its trades in a family and index have ended
    // see: A pick's next ex-dividend date is the calendar's where it declares one, and otherwise estimated from the dividend the quarters fetch kept or else from the newest fundamentals fetch and the steps its dividends leave in the bars
    const string CreateTakenRecords = @"
        ALTER TABLE taken_trade ADD COLUMN ended_on TEXT;
        ALTER TABLE taken_trade ADD COLUMN end_price TEXT;
        ALTER TABLE taken_trade ADD COLUMN end_reason TEXT;
        ALTER TABLE taken_trade ADD COLUMN result REAL;
        ALTER TABLE decision_card ADD COLUMN hits TEXT;

        CREATE TABLE taken_record (
            index_code  TEXT    NOT NULL,
            family      TEXT    NOT NULL,
            unit        TEXT    NOT NULL,
            won         INTEGER NOT NULL,
            lost        INTEGER NOT NULL,
            ended       INTEGER NOT NULL,
            open_trades INTEGER NOT NULL,
            average     REAL,
            same_nights INTEGER NOT NULL,
            rule_listed INTEGER NOT NULL,
            rule_won    INTEGER NOT NULL,
            rule_lost   INTEGER NOT NULL,
            rule_ended  INTEGER NOT NULL,
            rule_average REAL,
            night       TEXT    NOT NULL,
            PRIMARY KEY (index_code, family)
        ) STRICT;

        CREATE TABLE dividend_reading (
            ticker        TEXT NOT NULL,
            fetched_at    TEXT NOT NULL,
            forward_rate  TEXT,
            last_ex_date  TEXT,
            by_year       TEXT NOT NULL,
            PRIMARY KEY (ticker, fetched_at)
        ) STRICT;
    ";

    // What a pick's card sizes its plan and words its management from, stored by the night beside the lines: the
    // stock's sector, the trail and the cap the rule manages the trade by, the round trip a share at the published
    // table bought and sold at the buy, and, for a book holding with no stop, the most holdings its book can hold. And the operator's own
    // trades, one row a trade taken from a card, written by the read surface's presses alone: what was taken, from which
    // card, at what fill and whether that fill is still the plan's buy awaiting the next session's open, the plan it is
    // managed by, and an exit the operator records. No row holds the account's size, its risk or its cap.
    // see: A taken trade's fill is the next session's open once its bar is stored, and the plan's buy marked provisional until then
    // see: The account settings live in a file of their own under the data root and in nothing the store or the logs hold
    const string CreateTakenTrades = @"
        ALTER TABLE decision_card ADD COLUMN sector TEXT;
        ALTER TABLE decision_card ADD COLUMN trail TEXT;
        ALTER TABLE decision_card ADD COLUMN cap INTEGER;
        ALTER TABLE decision_card ADD COLUMN round_trip TEXT;
        ALTER TABLE decision_card ADD COLUMN book_holdings INTEGER;

        CREATE TABLE taken_trade (
            ticker            TEXT NOT NULL,
            taken_at          TEXT NOT NULL,
            index_code        TEXT NOT NULL,
            family            TEXT NOT NULL,
            night             TEXT NOT NULL,
            sector            TEXT,
            fill              TEXT NOT NULL,
            fill_date         TEXT NOT NULL,
            provisional       INTEGER NOT NULL,
            entered           INTEGER NOT NULL,
            stop              TEXT,
            target            TEXT,
            trail             TEXT,
            cap               INTEGER,
            exit_price        TEXT,
            exit_date         TEXT,
            followed_through  TEXT,
            PRIMARY KEY (ticker, taken_at)
        ) STRICT;
    ";

    // A pick's card on a night: one row an index, night, family and stock the family listed, with the plan's prices, the rule
    // the card names in words, the card's values it was read with, its lines and the rule's record as the card read it; and
    // a rule's record, one row an index and family, replayed at the rule's one setting over the pulled history after each
    // trade's cost, with how many trades had ended by each session held.
    // see: A pick's card advises on the trade and removes no pick, and code computes every figure on it
    // see: A rule's record is replayed at its one setting by the sweep's own code over the pulled history, after costs on every index
    const string CreateDecisionCards = @"
        CREATE TABLE decision_card (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            place         INTEGER NOT NULL,
            entry         TEXT,
            stop          TEXT,
            target        TEXT,
            rule          TEXT NOT NULL,
            settings      TEXT NOT NULL,
            lines         TEXT NOT NULL,
            record        TEXT,
            PRIMARY KEY (index_code, session_date, family, ticker)
        ) STRICT;

        CREATE TABLE rule_record (
            index_code       TEXT NOT NULL,
            family           TEXT NOT NULL,
            rule             TEXT NOT NULL,
            settings         TEXT NOT NULL,
            recorded_at      TEXT NOT NULL,
            first_session    TEXT NOT NULL,
            last_session     TEXT NOT NULL,
            membership       TEXT NOT NULL,
            unit             TEXT NOT NULL,
            trades           INTEGER NOT NULL,
            won              REAL,
            average          REAL,
            median_sessions  INTEGER,
            ended_by         TEXT NOT NULL,
            worst_close      REAL,
            PRIMARY KEY (index_code, family)
        ) STRICT;
    ";

    // Each registered sector heavyweights rule of the S&P 400 and 600 keeping a book of its own: one row a rule and each
    // night it rebalanced on, with what it bought and sold there; and one row a holding, carried every night as the
    // index's own book carries its holdings, and once sold, its sale, why, its result, its size cut's return and its round
    // trip at the published table.
    // see: A rule of the S&P 400's or 600's sector heavyweights keeps a book of its own in either design, read by the index families' step
    const string CreateIndexHeavyweightRules = @"
        CREATE TABLE index_heavyweight_rule_night (
            candidate     TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            bought        INTEGER NOT NULL,
            sold          INTEGER NOT NULL,
            PRIMARY KEY (candidate, session_date)
        ) STRICT;

        CREATE TABLE index_heavyweight_rule_holding (
            candidate    TEXT NOT NULL,
            index_code   TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            entered_on   TEXT NOT NULL,
            sector       TEXT NOT NULL,
            entry_close  TEXT NOT NULL,
            growth       REAL NOT NULL,
            cut          TEXT NOT NULL,
            through      TEXT NOT NULL,
            ended_on     TEXT,
            exit_close   TEXT,
            reason       TEXT,
            result       REAL,
            cut_return   REAL,
            cost         REAL,
            PRIMARY KEY (candidate, ticker, entered_on)
        ) STRICT;
    ";

    // Each registered rule of the S&P 400's and 600's swing families keeping its own list: one row a trade, its plan as
    // the night placed it with the stop's distance in typical moves and the reward to risk its benchmark reads, and once
    // it ends its result, its round trip at the published table beside it and never in it, and the benchmark of the
    // same plan on every member of the index that night with how many it averaged.
    // see: A rule of the S&P 400's or 600's swing families is registered as the family on its index and evaluated by their step alone
    const string CreateIndexRuleTrades = @"
        CREATE TABLE index_rule_trade (
            candidate       TEXT NOT NULL,
            index_code      TEXT NOT NULL,
            family          TEXT NOT NULL,
            ticker          TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            place           INTEGER NOT NULL,
            entry           TEXT NOT NULL,
            stop            TEXT NOT NULL,
            target          TEXT,
            trail           TEXT,
            cap             INTEGER NOT NULL,
            risk_moves      REAL,
            reward_to_risk  REAL,
            ended_on        TEXT,
            result          REAL,
            cost            REAL,
            benchmark       REAL,
            members         INTEGER,
            PRIMARY KEY (candidate, ticker, session_date)
        ) STRICT;
    ";

    // Every reading of every member of the three indices as it stood each night, the market switches an S&P 400's or
    // 600's rule may read, the analysts' five rating counts each storing fetch files, each quarter's interest expense as
    // filed with whether the fetch that stored it read one, and the round trip each S&P 500 family trade paid, its
    // result left as it was.
    // see: A 400 or 600 trade pays the published effective spread for its size and price, and its pass tests read the edge after it
    const string CreateMemberReadings = @"
        CREATE TABLE member_reading (
            index_code     TEXT NOT NULL,
            session_date   TEXT NOT NULL,
            ticker         TEXT NOT NULL,
            close          TEXT,
            dollar_volume  TEXT,
            company_value  TEXT,
            cost           REAL,
            cost_double    REAL,
            profit         INTEGER,
            coverage       INTEGER,
            state          TEXT,
            year_high      TEXT,
            nearness       REAL,
            since_high     INTEGER,
            volume_ratio   REAL,
            industry          TEXT,
            industry_month    REAL,
            industry_quarter  REAL,
            peer_surprise     REAL,
            PRIMARY KEY (index_code, session_date, ticker)
        ) STRICT;

        CREATE TABLE switch_reading (
            session_date     TEXT NOT NULL,
            ijh_half_year    REAL,
            ijh_year         REAL,
            ijr_half_year    REAL,
            ijr_year         REAL,
            hyg_average      REAL,
            hyg_change       REAL,
            PRIMARY KEY (session_date)
        ) STRICT;

        ALTER TABLE company ADD COLUMN strong_buy INTEGER;
        ALTER TABLE company ADD COLUMN buy INTEGER;
        ALTER TABLE company ADD COLUMN hold INTEGER;
        ALTER TABLE company ADD COLUMN sell INTEGER;
        ALTER TABLE company ADD COLUMN strong_sell INTEGER;
        ALTER TABLE reported_quarter ADD COLUMN interest_expense TEXT;
        ALTER TABLE reported_quarter ADD COLUMN interest_read INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE family_trade ADD COLUMN cost REAL;
    ";

    // The answer each sweep run states, recorded by the command run after it: the run, the index and the family as the
    // cards name it, the design where a family sweeps more than one, and whether a setting it read met the floors, read by
    // the cards to say a sweep found none.
    // see: No family on any index is set aside or hidden by a test result without the operator's word
    const string CreateSweepAnswer = @"
        CREATE TABLE sweep_answer (
            run           TEXT NOT NULL,
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            design        TEXT,
            answer        TEXT NOT NULL,
            recorded_at   TEXT NOT NULL,
            PRIMARY KEY (run)
        ) STRICT;
    ";

    // The S&P 400's and 600's provisional rules as the night reads them with the sweep's own code over its year of
    // bars, each index's rows apart from the S&P 500's: what each night read for an index, every member's answer under
    // each family, the page's list for the index, each listed trade with its result before and after its cost, and the
    // sector heavyweights' book within the index; and on the S&P 500's list, the index whose trade holds a stock back
    // where it is an S&P 400's or 600's.
    // see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own
    const string CreateIndexFamilies = @"
        ALTER TABLE family_pick ADD COLUMN held_index TEXT;

        CREATE TABLE index_family_night (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            members       INTEGER NOT NULL,
            breadth       REAL,
            market_open   INTEGER NOT NULL,
            settings      TEXT NOT NULL,
            rebalanced    INTEGER NOT NULL,
            fault         TEXT,
            PRIMARY KEY (index_code, session_date)
        ) STRICT;

        CREATE TABLE index_family_result (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            family        TEXT NOT NULL,
            passed        INTEGER NOT NULL,
            place         INTEGER,
            entry         TEXT,
            stop          TEXT,
            target        TEXT,
            trail         TEXT,
            cap           INTEGER,
            order_by      REAL,
            reason        TEXT,
            PRIMARY KEY (index_code, session_date, ticker, family)
        ) STRICT;

        CREATE TABLE index_family_pick (
            index_code    TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            family        TEXT NOT NULL,
            state         TEXT NOT NULL,
            place         INTEGER,
            also          TEXT NOT NULL,
            held_index    TEXT,
            held_family   TEXT,
            held_night    TEXT,
            PRIMARY KEY (index_code, session_date, ticker, family)
        ) STRICT;

        CREATE TABLE index_family_trade (
            index_code    TEXT NOT NULL,
            family        TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            place         INTEGER NOT NULL,
            entry         TEXT NOT NULL,
            stop          TEXT NOT NULL,
            target        TEXT,
            trail         TEXT,
            cap           INTEGER NOT NULL,
            ended_on      TEXT,
            result        REAL,
            cost          REAL,
            benchmark     REAL,
            members       INTEGER,
            PRIMARY KEY (index_code, family, ticker, session_date)
        ) STRICT;

        CREATE TABLE index_heavyweight_holding (
            index_code    TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            entered_on    TEXT NOT NULL,
            sector        TEXT NOT NULL,
            entry_close   TEXT NOT NULL,
            growth        REAL NOT NULL,
            cut           TEXT NOT NULL,
            through       TEXT NOT NULL,
            ended_on      TEXT,
            exit_close    TEXT,
            reason        TEXT,
            result        REAL,
            cut_return    REAL,
            cost          REAL,
            PRIMARY KEY (index_code, ticker, entered_on)
        ) STRICT;
    ";

    // The S&P 400's and 600's funds' quarter-end holdings as the SEC holds their filings, one row a snapshot and one a
    // holding of common stock, each matched to the provider's code by ISIN, by name or by neither, marked by the pull that
    // wrote it, removed whole by that pull and read by no night: membership as it stood, a name held from the first
    // snapshot holding it to the last.
    // see: Membership as it stood is rebuilt from the funds' quarterly holdings filed with the SEC, matched by ISIN and then by name
    const string CreatePulledHoldings = @"
        CREATE TABLE pulled_snapshot (
            index_code  TEXT NOT NULL,
            period      TEXT NOT NULL,
            accession   TEXT NOT NULL,
            filed       TEXT NOT NULL,
            holdings    INTEGER NOT NULL,
            equity      INTEGER NOT NULL,
            pull        TEXT NOT NULL,
            PRIMARY KEY (index_code, period)
        ) STRICT;

        CREATE TABLE pulled_holding (
            index_code  TEXT NOT NULL,
            period      TEXT NOT NULL,
            holding     TEXT NOT NULL,
            name        TEXT NOT NULL,
            cusip       TEXT,
            isin        TEXT,
            ticker      TEXT,
            matched_by  TEXT,
            pull        TEXT NOT NULL,
            PRIMARY KEY (index_code, period, holding)
        ) STRICT;
    ";

    // Each pulled company's quarterly income as its filer filed it, one row a quarter, marked by the companies pull that
    // wrote it, removed whole by that pull and read by no night: the net income the S&P 400's and 600's profit gate sums
    // and the operating income and interest expense their coverage reads, each as it stood on the day it was filed.
    // see: The 400 and 600 rules start provisional with liquidity floors and a profit gate before any testing
    const string CreatePulledIncome = @"
        CREATE TABLE pulled_income (
            ticker            TEXT NOT NULL,
            period_end        TEXT NOT NULL,
            filing_date       TEXT NOT NULL,
            net_income        TEXT,
            operating_income  TEXT,
            interest_expense  TEXT,
            pull              TEXT NOT NULL,
            PRIMARY KEY (ticker, period_end)
        ) STRICT;
    ";

    // Today's members of the S&P 400 and the S&P 600 as the indices' fundamentals answers list them, one row a member,
    // marked by the pull that wrote it, removed whole by that pull and read by no night: the names the wider universe's
    // first test pulls the history of, which hold survivors alone since the answers carry no span of membership.
    // see: A wider universe is tested first on today's members, and widened only where a family's edge improves even so and holds on membership as it stood
    const string CreatePulledMembers = @"
        CREATE TABLE pulled_member (
            index_code  TEXT NOT NULL,
            ticker      TEXT NOT NULL,
            exchange    TEXT NOT NULL,
            name        TEXT,
            sector      TEXT,
            industry    TEXT,
            pull        TEXT NOT NULL,
            PRIMARY KEY (index_code, ticker)
        ) STRICT;
    ";

    // Each registered sector heavyweights rule's own book, read and held as the page's book is, the rule it belongs to
    // first in each key: every sector's largest companies at each of the rule's rebalances, and each holding the rule
    // kept, with its growth and its size cut's carried each night and, once it ends, its result and the cut's return.
    // Every book reads each ranked company's beta where the night could read one, a statistic. And each member's
    // analysts' estimate for its current fiscal year as the night asked for it, a member a rule reading them passed on
    // everything else, one row a member a night, its estimates money per share as text.
    // see: Each registered sector heavyweights rule keeps a book of its own beside the page's, its holdings scored in percent against their size cut
    // see: The night asks for the estimates of each member a rule reading them passes on everything else, once a member a night
    const string CreateRuleBooks = @"
        ALTER TABLE heavyweight_night ADD COLUMN beta REAL;

        CREATE TABLE heavyweight_rule_night (
            candidate      TEXT    NOT NULL,
            session_date   TEXT    NOT NULL,
            sector         TEXT    NOT NULL,
            place          INTEGER NOT NULL,
            ticker         TEXT    NOT NULL,
            company        TEXT    NOT NULL,
            company_value  TEXT    NOT NULL,
            look_back      REAL,
            sector_return  REAL,
            lead           REAL,
            trend          INTEGER NOT NULL,
            leader         INTEGER NOT NULL,
            beta           REAL,
            PRIMARY KEY (candidate, session_date, sector, place)
        ) STRICT;

        CREATE TABLE heavyweight_rule_holding (
            candidate    TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            entered_on   TEXT NOT NULL,
            sector       TEXT NOT NULL,
            company      TEXT NOT NULL,
            entry_close  TEXT NOT NULL,
            growth       REAL NOT NULL,
            cut          TEXT NOT NULL,
            through      TEXT NOT NULL,
            ended_on     TEXT,
            exit_close   TEXT,
            reason       TEXT,
            result       REAL,
            cut_return   REAL,
            PRIMARY KEY (candidate, ticker, entered_on)
        ) STRICT;

        CREATE TABLE estimate_reading (
            ticker             TEXT NOT NULL,
            session_date       TEXT NOT NULL,
            year_end           TEXT,
            current_estimate   TEXT,
            days_ago_estimate  TEXT,
            not_read           TEXT,
            run_id             TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // One member's answer under one setup family on one night, for every family but the pullback, whose
    // answers are the swing filter's own rows. `gates` is the family's gates in order with their reasons
    // and values, the form `gate_result` keeps its own in. The trade's prices are `TEXT`; `order_by`, the
    // figure the family's order reads, is a statistic and `REAL`. `place` is the row's place among the
    // names the family passed, in its own order. A row that passed is one of the family's trades and is
    // kept; one that did not is dropped once its session is older than the bars the store keeps.
    // see: Every computed table's writer is its own deleter
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    const string CreateFamilyResult = @"
        CREATE TABLE family_result (
            session_date TEXT    NOT NULL,
            ticker       TEXT    NOT NULL,
            family       TEXT    NOT NULL,
            passed       INTEGER NOT NULL,
            missed       INTEGER NOT NULL,
            place        INTEGER,
            entry        TEXT,
            stop         TEXT,
            target       TEXT,
            order_by     REAL,
            exclusions   TEXT    NOT NULL,
            gates        TEXT    NOT NULL,
            PRIMARY KEY (session_date, ticker, family)
        ) STRICT;
    ";

    // The page's list on a night, drawn from the setup families. `family_night` holds one row a session the
    // families drew, with the families on the page that night in the page's order, so a session they drew
    // and listed nothing on is told from one drawn before them. `family_pick` holds one row a stock under
    // each family that passed it, listed with its place down the page and the other families it qualified
    // under, or held back with why, a trade still open naming the family and the night that listed it.
    // see: Tonight's page is drawn from setup families, each a rule of its own listing at most five a night
    // see: A stock holds one trade across every swing family, and one qualifying under two is listed once under the first in the page's order
    const string CreateFamilyPick = @"
        CREATE TABLE family_night (
            session_date TEXT NOT NULL PRIMARY KEY,
            families     TEXT NOT NULL
        ) STRICT;

        CREATE TABLE family_pick (
            session_date TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            family       TEXT NOT NULL,
            state        TEXT NOT NULL CHECK (state IN ('listed', 'under another', 'open trade', 'past five')),
            place        INTEGER,
            also         TEXT NOT NULL,
            held_family  TEXT,
            held_night   TEXT,
            PRIMARY KEY (session_date, ticker, family)
        ) STRICT;
    ";

    // One completed block of one version's record, frozen when the block completed.
    //
    // The record is read at 8 blocks, 504 sessions, and again at 16, 1,008, while the scores
    // and the labels a block is computed from are kept one year. A record recomputed when it
    // is read could hold 3 whole blocks at most against a floor of 8, so a verdict would be
    // withheld for as long as the window stayed open. This table is what the retention does
    // not reach, and it has no deleter for that reason rather than by omission.
    //
    // The two excesses and the two counts are what a difference, a setup count and an excess
    // in points are read from; the two pairs of sums are what a design effect and a smallest
    // excess are read from. `origin` is the session block 0 is counted from, written with the
    // first block and never recomputed, because retention moving the earliest scored session
    // forward would re-cut the blocks under a record already being read.
    //
    // `opened_at` is in the key because a version closed and opened again under one name is
    // two windows, and scores belong to a window rather than to a name.
    // see: A version's record is read from the blocks frozen as each completed
    // see: A version's record belongs to the window its scores were written under and never to the version's name
    const string CreateVersionBlock = @"
        CREATE TABLE version_block (
            rule                 TEXT NOT NULL,
            version              TEXT NOT NULL,
            opened_at            TEXT NOT NULL,
            block                INTEGER NOT NULL,
            origin               TEXT NOT NULL,
            version_excess       REAL NOT NULL,
            version_setups       INTEGER NOT NULL,
            live_excess          REAL NOT NULL,
            live_setups          INTEGER NOT NULL,
            version_null_sum     REAL NOT NULL,
            version_null_spread  REAL NOT NULL,
            live_null_sum        REAL NOT NULL,
            live_null_spread     REAL NOT NULL,
            frozen_at            TEXT NOT NULL,
            PRIMARY KEY (rule, version, opened_at, block)
        ) STRICT;
    ";

    // The bar a setup with no edge would have cleared, at the round trip the calibration carries
    // and at the sensitivity shown beside it, what the plan put at risk from the close it was
    // entered at, and whether the session it resolved on was one the name reported on.
    //
    // On the row rather than computed when a record is read, because the bar is simulated under the
    // name's trailing volatility and the calendar dates a print for a year, and both are dropped
    // behind a record that is read over four years of nights.
    //
    // Nullable, and a row decided before this carries none: a setup whose bar nothing computed is
    // one no record counts, rather than one counted against the bar its plan stated.
    // see: A setup's null win probability is calibrated from its own plan, and its planned break-even is shown beside it
    // see: The calibrated null carries a round trip of ten basis points, and thirty is shown as a sensitivity
    const string AddCalibratedBar = @"
        ALTER TABLE forward_return ADD COLUMN null_win REAL;
        ALTER TABLE forward_return ADD COLUMN null_win_at_sensitivity REAL;
        ALTER TABLE forward_return ADD COLUMN planned_risk REAL;
        ALTER TABLE forward_return ADD COLUMN on_earnings INTEGER;
    ";

    // The highest strength of the name's bands on the listing's night, which the order tonight's
    // list is compared against reads. On the listing row because the listing is kept and the
    // bands are dropped a year back, and a comparison needing two years of nights would lose its
    // benchmark to the retention rule before it could be read.
    //
    // Nullable, and every row written before it reads as a row that recorded none, which is what
    // it is: the comparison counts the nights that recorded it and no other.
    // see: A listing records the band strength the old order read, and the three orders are compared over the nights that recorded it
    const string AddListingBandStrength = @"
        ALTER TABLE listing ADD COLUMN band_strength INTEGER;
    ";

    // The evidence a window was closed on, written by the close that ends or replaces it.
    // see: A rule version change closes the window with the evidence that produced it and opens its replacement in the same write
    const string AddRuleVersionEvidence = @"
        ALTER TABLE rule_version ADD COLUMN evidence TEXT;
    ";

    // A report somebody asked for, which the worker drains. The read surface writes the ask
    // and the worker writes what came of it, which is one table with two writers and never
    // two writers for one operation.
    //
    // At most one outstanding request per name, which is what a second press is refused
    // against. SQLite states that as a partial index rather than a table constraint, because
    // the uniqueness holds for one value of `state` and not across the column.
    // see: A press writes a request and starts the worker's drain as a process of its own, and a pass waits for the off-peak hours unless the operator writes it now
    const string CreateResearchRequest = @"
        CREATE TABLE research_request (
            ticker       TEXT NOT NULL,
            asked_at     TEXT NOT NULL,
            asked_from   TEXT NOT NULL CHECK (asked_from IN ('list', 'name')),
            lane         TEXT NOT NULL CHECK (lane IN ('local', 'paid')),
            state        TEXT NOT NULL CHECK (state IN ('outstanding', 'writing', 'written', 'refused', 'withdrawn')),
            settled_at   TEXT,
            run_id       TEXT,
            reason       TEXT,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;

        CREATE UNIQUE INDEX research_request_one_outstanding_per_name
        ON research_request (ticker) WHERE state = 'outstanding';
    ";

    // Each move's group, and the group's median move over the same sessions, on the move row
    // the annotator already owns, so a move and the median it is read against are one row and
    // cannot drift apart. The kind and the name say which group, industry or sector, the
    // members how many others it holds and the counted how many held both closes; the median
    // is null where none did.
    // see: A large move is shown beside its group's median move over the same sessions
    const string AddMoveGroupMedian = @"
        ALTER TABLE move ADD COLUMN group_kind TEXT;
        ALTER TABLE move ADD COLUMN group_name TEXT;
        ALTER TABLE move ADD COLUMN group_members INTEGER;
        ALTER TABLE move ADD COLUMN group_counted INTEGER;
        ALTER TABLE move ADD COLUMN group_median REAL;
    ";

    // Each name's two readings for the peers table, one row per name the store holds bars for,
    // written again every night by the move annotator and deleted by it where the name holds no
    // bars or its series has a gap. The year's high is a price and is text; the distance below it
    // and the return are statistics; the bars are how many the readings were taken over, which
    // is what a return the name holds too few bars for says instead. The group is the one the
    // name's moves are read against, so the peers table lists members the medians were taken
    // over.
    // see: Peers are shown by price alone, ten at most with the name's industry first and then the members whose daily moves followed it most closely
    const string CreatePeerReading = @"
        CREATE TABLE peer_reading (
            ticker         TEXT NOT NULL PRIMARY KEY,
            session_date   TEXT NOT NULL,
            group_kind     TEXT NOT NULL,
            group_name     TEXT,
            year_high      TEXT NOT NULL,
            below_high_pct REAL NOT NULL,
            return_pct     REAL,
            bars           INTEGER NOT NULL
        ) STRICT;
    ";

    // Each print's earnings reaction, one row per name and print over the calendar's year behind,
    // written again every night by the move annotator from the calendar and the stored bars and
    // deleted by it where a print falls out of either. The estimate and the actual are kept as the
    // provider sent them, as text, and are null where it filed none; the surprise is the provider's
    // and is null beside no estimate; the move is the reaction session's, from the close before it.
    // see: Each print's reaction is read from the nightly calendar and the stored bars, and the earnings drift is the one rule that reads it
    const string CreateEarningsReaction = @"
        CREATE TABLE earnings_reaction (
            ticker           TEXT NOT NULL,
            report_date      TEXT NOT NULL,
            timing           TEXT NOT NULL CHECK (timing IN ('before', 'after', 'unstated')),
            reaction_session TEXT NOT NULL,
            estimate         TEXT,
            actual           TEXT,
            surprise_pct     REAL,
            move_pct         REAL NOT NULL,
            PRIMARY KEY (ticker, report_date)
        ) STRICT;
    ";

    // The night's own request, marked as asked by the night beside the two screens a press
    // comes from. A rebuild rather than an alter, because SQLite cannot change a check a table
    // was created with: every row is copied across whole, and the index refusing a second
    // outstanding request for a name is built again over them.
    // see: The six reports a night are taken in turn across the three indices, one at a time in the page's order
    const string RequestAskedByTheNight = @"
        CREATE TABLE research_request_rebuilt (
            ticker       TEXT NOT NULL,
            asked_at     TEXT NOT NULL,
            asked_from   TEXT NOT NULL CHECK (asked_from IN ('list', 'name', 'night')),
            lane         TEXT NOT NULL CHECK (lane IN ('local', 'paid')),
            state        TEXT NOT NULL CHECK (state IN ('outstanding', 'writing', 'written', 'refused', 'withdrawn')),
            settled_at   TEXT,
            run_id       TEXT,
            reason       TEXT,
            PRIMARY KEY (ticker, asked_at)
        ) STRICT;

        INSERT INTO research_request_rebuilt (ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason)
        SELECT ticker, asked_at, asked_from, lane, state, settled_at, run_id, reason FROM research_request;

        DROP TABLE research_request;

        ALTER TABLE research_request_rebuilt RENAME TO research_request;

        CREATE UNIQUE INDEX research_request_one_outstanding_per_name
        ON research_request (ticker) WHERE state = 'outstanding';
    ";

    // The company's name, on the membership row, from the span the index feed lists. Nullable
    // for a span stating none, and coalesced by the loader as the sector is.
    // see: The membership row carries the company's name the index feed states
    const string AddMembershipName = @"
        ALTER TABLE membership ADD COLUMN name TEXT;
    ";

    // The bar each plan set for itself, beside the setup it belongs to.
    //
    // An alter rather than a rebuild, because the column is nullable and carries
    // no key: every stored row reads as a row whose break-even has not been
    // computed yet, which it has not, and the filler writes it on every setup it
    // scores from then on.
    //
    // `REAL` rather than `TEXT`, because a break-even is a share of a plan's range
    // and not a price. The prices it is computed from are decimal in code and TEXT
    // in storage, and the crossing between them happens once, in a helper named
    // for it.
    // see: A condition is judged against the break-even its own plan demands
    const string AddForwardReturnBreakEven = @"
        ALTER TABLE forward_return ADD COLUMN break_even REAL;
    ";

    // The provider carries no join date for 145 of the 822 spans it returns,
    // and two of those are current members. Dropping them takes two real names
    // out of the index and out of everything computed from it; writing a date
    // nobody has is the guess this corpus refuses. So the column admits null.
    //
    // A rebuild rather than an alter, because the unknown cannot sit in a
    // primary key: SQLite treats NULLs as distinct, so a second night would
    // insert a second row for the same name rather than conflicting with the
    // first. The uniqueness moves to an expression index that folds the unknown
    // to a value, which is the one place a sentinel belongs: inside the index
    // that enforces uniqueness, and never in the column a query reads.
    const string JoinedMayBeUnknown = @"
        CREATE TABLE membership_rebuilt (
            index_code   TEXT NOT NULL,
            ticker       TEXT NOT NULL,
            joined       TEXT,
            ""left""     TEXT,
            observed_at  TEXT NOT NULL
        ) STRICT;

        INSERT INTO membership_rebuilt (index_code, ticker, joined, ""left"", observed_at)
        SELECT index_code, ticker, joined, ""left"", observed_at FROM membership;

        DROP TABLE membership;

        ALTER TABLE membership_rebuilt RENAME TO membership;

        CREATE UNIQUE INDEX membership_span
            ON membership (index_code, ticker, IFNULL(joined, ''));
    ";

    // The readings the swing filter's gates are measured against, one row per member per night,
    // and the night's breadth, one row per night. Every figure but the recent high is a statistic
    // and is `REAL`; the high is a price and is `TEXT`.
    // see: Every computed table's writer is its own deleter
    const string CreateSwingReadings = @"
        CREATE TABLE swing_reading (
            ticker             TEXT    NOT NULL,
            session_date       TEXT    NOT NULL,
            bars               INTEGER NOT NULL,
            return_short          REAL,
            return_long         REAL,
            place_short           REAL,
            place_long          REAL,
            strength           REAL,
            recent_high            TEXT,
            high_session       TEXT,
            pullback_sessions  INTEGER,
            depth              REAL,
            dry_up             REAL,
            tightness          REAL,
            note               TEXT,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        CREATE TABLE market_reading (
            session_date         TEXT    NOT NULL PRIMARY KEY,
            members              INTEGER NOT NULL,
            counted              INTEGER NOT NULL,
            above                INTEGER NOT NULL,
            breadth              REAL,
            counted_context           INTEGER NOT NULL,
            above_context             INTEGER NOT NULL,
            breadth_context           REAL,
            volume_counted       INTEGER NOT NULL,
            median_volume_ratio  REAL
        ) STRICT;
    ";

    // Every member's swing filter result for every night, kept whole, because the near misses a gate
    // is judged by are read over the years the edge clock needs and nothing can compute them again
    // once the readings behind them have been dropped. The prices of the swing trade's own plan are
    // `TEXT`; every ratio and distance is a statistic and `REAL`. `gates` is the five gates' answers
    // with their reasons and values, and the notes on what the night could not count.
    //
    // And the filter's versions: each a set of the settings the gates read, opened by the operator's
    // ruled settings or by an approved move of a shape proposal and closed by the next. None is open until the first,
    // and the filter reads section 17's proposed values until then.
    // see: Every computed table's writer is its own deleter
    // see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record
    const string CreateGateResults = @"
        CREATE TABLE gate_result (
            ticker                 TEXT    NOT NULL,
            session_date           TEXT    NOT NULL,
            version                TEXT    NOT NULL,
            code                   TEXT    NOT NULL,
            market                 INTEGER NOT NULL,
            trend                  INTEGER NOT NULL,
            setup                  INTEGER NOT NULL,
            family                 TEXT,
            trigger_pass           INTEGER NOT NULL,
            trigger_event          INTEGER,
            trade                  INTEGER NOT NULL,
            ladder_reward_to_risk  REAL,
            ladder_stop_moves      REAL,
            swing_entry            TEXT,
            swing_stop             TEXT,
            swing_target           TEXT,
            swing_reward_to_risk   REAL,
            swing_stop_moves       REAL,
            exclusions             TEXT    NOT NULL,
            passed                 INTEGER NOT NULL,
            rank                   INTEGER,
            strength               REAL,
            band_strength          INTEGER,
            gates                  TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        CREATE TABLE filter_version (
            version    TEXT NOT NULL PRIMARY KEY,
            settings   TEXT NOT NULL,
            opened_at  TEXT NOT NULL,
            closed_at  TEXT,
            evidence   TEXT NOT NULL
        ) STRICT;
    ";

    // A shape proposal the proposer wrote at a trigger, and the decision on it. The proposer inserts and
    // never decides; the operator's command writes the decision and nothing about the proposal itself.
    // Kept whole, since a rejected proposal is as much the record as an accepted one.
    // see: The shape clock proposes moves tested like any proposal, and an approved move opens the next filter version restarting the live filter's record
    const string CreateShapeProposal = @"
        CREATE TABLE shape_proposal (
            id               INTEGER PRIMARY KEY,
            proposed_at      TEXT    NOT NULL,
            session_date     TEXT    NOT NULL,
            version          TEXT    NOT NULL,
            ordinary         INTEGER NOT NULL,
            current_settings TEXT    NOT NULL,
            settings         TEXT    NOT NULL,
            levers           TEXT    NOT NULL,
            list_now         REAL,
            list_proposed    REAL,
            findings         TEXT    NOT NULL,
            decision         TEXT CHECK (decision IS NULL OR decision IN ('accepted', 'rejected')),
            decided_at       TEXT,
            reason           TEXT,
            opened           TEXT
        ) STRICT;
    ";

    // Each standing swing family candidate evaluated over the member's gate inputs in the filter's own
    // stage, and the ones the night could not evaluate with why: the shadow split by stage, the listings
    // stage keeping its own evaluators on its own rows.
    // see: A variant of the swing filter is registered as a whole rule and runs on unchanged when the live settings move
    const string AddGateResultShadow = @"
        ALTER TABLE gate_result ADD COLUMN shadow TEXT;
    ";

    // The rule each evening's list was drawn by, written by the night that drew it, so an evening before the
    // switch reads as listed by the reasons and one from it by the swing filter, whatever code reads it later.
    // see: Tonight's list is the swing filter's with improving businesses drawn first, and an evening is listed and ordered by the rule that listed it
    const string CreateListRule = @"
        CREATE TABLE list_rule (
            session_date TEXT NOT NULL PRIMARY KEY,
            rule         TEXT NOT NULL CHECK (rule IN ('reasons', 'filter'))
        ) STRICT;
    ";

    const string CreateWatchList = @"
        CREATE TABLE watch_list (
            ticker   TEXT NOT NULL PRIMARY KEY,
            added_at TEXT NOT NULL
        ) STRICT;
    ";

    // Whether a press asked for every section to be written again rather than only what is not
    // written or has gone stale, carried on the request so the drain that answers it later runs
    // the pass the press meant. A request written before the column is one that asked for no
    // rewrite, which is what every press before it could ask.
    // see: Nothing expires on a timer
    const string AddResearchRequestRefresh = @"
        ALTER TABLE research_request ADD COLUMN refresh INTEGER NOT NULL DEFAULT 0 CHECK (refresh IN (0, 1));
    ";

    // The parts of a fetch that are as of the fetch rather than as of a filing, one row per fetch.
    // A filing's row is never updated, so a fetch finding no new filing had nowhere to put a price
    // that has moved since; this is where it goes, and the newest copy is read in place of the
    // newest filing row's.
    // see: A regenerated report is written whole by the paid model from the company's figures as they stand on the day it runs, and not on a day a pass wrote the name's own sections
    const string CreateFundamentalsSnapshot = @"
        CREATE TABLE fundamentals_snapshot (
            ticker     TEXT NOT NULL,
            fetched_at TEXT NOT NULL,
            payload    TEXT NOT NULL,
            PRIMARY KEY (ticker, fetched_at)
        ) STRICT;
    ";

    // The history pulled on the operator's command for the sessions before the store's rolling year,
    // held apart from the bar and calendar tables every night reads. Every row carries the run id of
    // the pull that wrote it, which is what removes a pull whole.
    // see: The history pulled before the store's year sits apart from its bars under the pull that wrote it, read for the name and chart pages' figures alone and removed whole by that pull
    const string CreatePulledHistory = @"
        CREATE TABLE pulled_bar (
            ticker       TEXT    NOT NULL,
            session_date TEXT    NOT NULL,
            open         TEXT    NOT NULL,
            high         TEXT    NOT NULL,
            low          TEXT    NOT NULL,
            close        TEXT    NOT NULL,
            raw_close    TEXT    NOT NULL,
            volume       INTEGER NOT NULL,
            pull         TEXT    NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        CREATE TABLE pulled_earnings (
            ticker     TEXT NOT NULL,
            event_date TEXT NOT NULL,
            timing     TEXT NOT NULL,
            pull       TEXT NOT NULL,
            PRIMARY KEY (ticker, event_date)
        ) STRICT;
    ";

    // Section 10's plan for the swing trade beside the plan at the nearest bands, both entered at the
    // night's close: the stop at the setup band's low edge, or the next support band's below it where
    // that is less than a typical move below the entry, and the target at the lowest low edge of a band
    // two typical moves or more above it. A row written before the column carries the nearest bands'
    // plan alone, which is the plan every candidate standing then read.
    // see: A swing filter row carries both swing plans, each scored from the night's close, and a candidate's setups are scored on the plan its own trade gate reads
    const string AddClearPlan = @"
        ALTER TABLE gate_result ADD COLUMN clear_stop TEXT;
        ALTER TABLE gate_result ADD COLUMN clear_target TEXT;
        ALTER TABLE gate_result ADD COLUMN clear_reward_to_risk REAL;
        ALTER TABLE gate_result ADD COLUMN clear_stop_moves REAL;
    ";

    // The members of a name's group its peers table draws, in the order it draws them, each with whether
    // it shares the name's industry and how closely its daily moves followed the name's, as JSON. A row
    // written before the column holds none, and the page says the night has not chosen them yet rather
    // than drawing the whole group.
    // see: Peers are shown by price alone, ten at most with the name's industry first and then the members whose daily moves followed it most closely
    const string AddPeerPicks = @"
        ALTER TABLE peer_reading ADD COLUMN peers TEXT;
    ";

    // The fields a section's prose was composed from, which the risks are answered as and checked by: a
    // fact that is not listed, a level the facts file does not hold, a kind outside the seven and two risks
    // resting on one fact or one kind are read off them. Null for every other section and on a row written
    // before this migration.
    // see: Each risk is returned as fields and confirmed by a listed fact or an event of one kind, and no two risks share either
    const string AddRiskParts = @"
        ALTER TABLE research_section ADD COLUMN parts TEXT;
    ";

    // The surprises pulled beside the pulled prints, on the operator's ruling of 2026-09-30: for each print the
    // earnings calendar answers over the span, the report date and its timing, the earnings figures as filed,
    // kept as text since nothing computes with them, and the provider's surprise in per cent, a statistic, each
    // row carrying the pull that wrote it and removed whole with it. Read by no night, as the two tables beside
    // it are; the sweep's fifth condition reads it by hand.
    // see: The surprises pulled before the store's year sit beside the pulled prints and are read by no night
    const string CreatePulledSurprise = @"
        CREATE TABLE pulled_surprise (
            ticker            TEXT NOT NULL,
            event_date        TEXT NOT NULL,
            timing            TEXT NOT NULL,
            eps_actual        TEXT,
            eps_estimate      TEXT,
            surprise_percent  REAL,
            pull              TEXT NOT NULL,
            PRIMARY KEY (ticker, event_date)
        ) STRICT;
    ";

    // The index's and the VIX's daily series a market pull stored, one row a series and session, the
    // prices as the provider sent them, kept as text, and the pull that wrote the row, read by no night.
    // see: The index's and the VIX's daily series are pulled beside the pulled bars, marked by their pull and read by no night
    const string CreatePulledMarketBar = @"
        CREATE TABLE pulled_market_bar (
            series       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            open         TEXT NOT NULL,
            high         TEXT NOT NULL,
            low          TEXT NOT NULL,
            close        TEXT NOT NULL,
            pull         TEXT NOT NULL,
            PRIMARY KEY (series, session_date)
        ) STRICT;
    ";

    // The index's and the VIX's daily series as the night fetches them, one row a series and session, the prices
    // as the provider sent them, kept as text, and the night that first stored the row. Insert only: a session a
    // night already holds keeps that night's row, and the table is kept whole.
    // see: The night asks for the market series' daily closes once a series, and keeps them apart from the members' bars
    const string CreateMarketBar = @"
        CREATE TABLE market_bar (
            series       TEXT NOT NULL,
            session_date TEXT NOT NULL,
            open         TEXT NOT NULL,
            high         TEXT NOT NULL,
            low          TEXT NOT NULL,
            close        TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            PRIMARY KEY (series, session_date)
        ) STRICT;
    ";

    // Each company of the history the pulls stored, read by no night: its filer, its GICS classification and the day it
    // was delisted, one row a ticker; its quarterly share counts with the day each balance sheet was filed and the
    // session whose split basis the provider restated them to; its splits; and each figure its filer stated under a
    // revenue concept, one row a filing and period, with the day it was filed. Counts, ratios and dollars are text,
    // the form an exact figure takes. Every row carries the pull that wrote it, which removes the pull whole.
    // see: The pulls behind the heavyweights and the context checks store into tables of their own, and no night reads them but the share check's splits
    const string CreatePulledCompanies = @"
        CREATE TABLE pulled_company (
            ticker          TEXT NOT NULL,
            cik             TEXT,
            sector          TEXT,
            industry_group  TEXT,
            industry        TEXT,
            sub_industry    TEXT,
            delisted_on     TEXT,
            pull            TEXT NOT NULL,
            PRIMARY KEY (ticker)
        ) STRICT;

        CREATE TABLE pulled_shares (
            ticker         TEXT NOT NULL,
            period_end     TEXT NOT NULL,
            filing_date    TEXT NOT NULL,
            shares         TEXT NOT NULL,
            basis_session  TEXT NOT NULL,
            pull           TEXT NOT NULL,
            PRIMARY KEY (ticker, period_end)
        ) STRICT;

        CREATE TABLE pulled_split (
            ticker      TEXT NOT NULL,
            ex_date     TEXT NOT NULL,
            new_shares  TEXT NOT NULL,
            old_shares  TEXT NOT NULL,
            pull        TEXT NOT NULL,
            PRIMARY KEY (ticker, ex_date)
        ) STRICT;

        CREATE TABLE pulled_revenue (
            cik           TEXT NOT NULL,
            concept       TEXT NOT NULL,
            period_start  TEXT NOT NULL,
            period_end    TEXT NOT NULL,
            accession     TEXT NOT NULL,
            dollars       TEXT NOT NULL,
            filed         TEXT NOT NULL,
            form          TEXT NOT NULL,
            pull          TEXT NOT NULL,
            PRIMARY KEY (cik, concept, period_start, period_end, accession)
        ) STRICT;
    ";

    // The sector heavyweights' data and book. Each storing quarters fetch keeps the shares its balance sheet files
    // beside the quarter, on the fetch's split basis, and the company it answered for: its filer and its GICS
    // classification, one row a fetch. The book keeps, for each rebalance session, every sector's largest companies
    // with their values, returns, leads, trend and whether each was bought; and each holding, its sector and company,
    // its entry and exit, why it ended, and its growth and its size cut's carried each night from that night's closes,
    // which a corporate action's refetch of the year leaves standing. Values and closes are text, growths and returns
    // statistics.
    // see: The sector heavyweights hold the largest companies leading their sectors, rotated on the first session of each month whose stored year and the pulled history before it hold the closes their readings need
    // see: A heavyweight's result is the product of its daily close ratios since its buy, carried each night
    const string CreateHeavyweights = @"
        ALTER TABLE reported_quarter ADD COLUMN shares TEXT;

        CREATE TABLE company (
            ticker          TEXT NOT NULL,
            fetched_at      TEXT NOT NULL,
            cik             TEXT,
            sector          TEXT,
            industry_group  TEXT,
            industry        TEXT,
            sub_industry    TEXT,
            PRIMARY KEY (ticker, fetched_at)
        ) STRICT;

        CREATE TABLE heavyweight_night (
            session_date   TEXT    NOT NULL,
            sector         TEXT    NOT NULL,
            place          INTEGER NOT NULL,
            ticker         TEXT    NOT NULL,
            company        TEXT    NOT NULL,
            company_value  TEXT    NOT NULL,
            look_back      REAL,
            sector_return  REAL,
            lead           REAL,
            trend          INTEGER NOT NULL,
            leader         INTEGER NOT NULL,
            PRIMARY KEY (session_date, sector, place)
        ) STRICT;

        CREATE TABLE heavyweight_holding (
            ticker       TEXT NOT NULL,
            entered_on   TEXT NOT NULL,
            sector       TEXT NOT NULL,
            company      TEXT NOT NULL,
            entry_close  TEXT NOT NULL,
            growth       REAL NOT NULL,
            cut          TEXT NOT NULL,
            through      TEXT NOT NULL,
            ended_on     TEXT,
            exit_close   TEXT,
            reason       TEXT,
            result       REAL,
            cut_return   REAL,
            PRIMARY KEY (ticker, entered_on)
        ) STRICT;
    ";

    // Each registered family rule's verdict on a member, stored on that member's row of its family beside the
    // live rule's answer; and each trade a registered family rule keeps on its own list, stored the night it
    // is made with the plan it was bought on, and once it ends with its result and the benchmark of the same
    // plan entered on every member that night, each written once.
    // see: A registered family rule is evaluated every night at its own settings and keeps its own list, its trades stored with their benchmark when they end
    const string AddFamilyShadowAndTrades = @"
        ALTER TABLE family_result ADD COLUMN shadow TEXT;

        CREATE TABLE family_trade (
            candidate      TEXT    NOT NULL,
            ticker         TEXT    NOT NULL,
            session_date   TEXT    NOT NULL,
            family         TEXT    NOT NULL,
            place          INTEGER NOT NULL,
            entry          TEXT    NOT NULL,
            stop           TEXT    NOT NULL,
            target         TEXT,
            risk_moves     REAL,
            reward_to_risk REAL,
            cap            INTEGER NOT NULL,
            ended_on       TEXT,
            result         REAL,
            benchmark      REAL,
            members        INTEGER,
            PRIMARY KEY (candidate, ticker, session_date)
        ) STRICT;
    ";

    // The articles the night's one news query brings back, one row per member per article with its text cut
    // and its admissibility judged as it is stored; and the labels a paid model gave
    // them, one row per article per profile per instruction version, never overwritten, an answer that could
    // not be read kept as unreadable with its cause so it is not paid for again.
    // see: The news labeller is a process of its own the off-peak run starts, and labels on the local model under a pin of its own
    // see: A news story and its label are kept for good, and everything that reads news reads the newest 31 days of them
    const string CreateNewsArticlesAndLabels = @"
        CREATE TABLE news_article (
            ticker          TEXT NOT NULL,
            article_id      TEXT NOT NULL,
            link            TEXT NOT NULL,
            title           TEXT NOT NULL,
            source          TEXT NOT NULL,
            published_at    TEXT NOT NULL,
            text            TEXT NOT NULL,
            length          INTEGER NOT NULL,
            admissibility   TEXT NOT NULL,
            session_date    TEXT NOT NULL,
            PRIMARY KEY (ticker, article_id)
        ) STRICT;

        CREATE TABLE news_label (
            ticker               TEXT NOT NULL,
            article_id           TEXT NOT NULL,
            profile              TEXT NOT NULL,
            instruction_version  INTEGER NOT NULL,
            model                TEXT NOT NULL,
            outcome              TEXT NOT NULL,
            cause                TEXT,
            kind                 TEXT,
            direction            TEXT,
            reason               TEXT,
            labelled_at          TEXT NOT NULL,
            run_id               TEXT NOT NULL,
            PRIMARY KEY (ticker, article_id, profile, instruction_version)
        ) STRICT;
    ";

    // A member's reported quarters, one row per fetch per quarter, the asks that fetched them, and the
    // readings every night works out from them.
    //
    // A quarter is keyed on its fetch and not on itself, because the provider restates per-share
    // figures and adjusts its closes as of the day it is asked, so the quarters a reading reads are one
    // fetch's and never two. The figures a fetch works out from the whole answer are kept beside the
    // ones it copies, since they read quarters and closes older than the twelve a fetch keeps. Money
    // and the ratios struck from it are text, which is the storage form money takes. Every table is
    // kept for good: Past picks and a candidate read a night's readings by the night.
    // see: Reported quarters are stored per fetch, so every quarter a reading reads shares one fetch's per-share basis
    // see: A member's reported quarters are fetched on the night after it reports, and asked for again on the five nights after and weekly after that until the quarter is posted
    const string CreateReportedQuarters = @"
        CREATE TABLE reported_quarter (
            ticker               TEXT NOT NULL,
            fetched_at           TEXT NOT NULL,
            session_date         TEXT NOT NULL,
            period_end           TEXT NOT NULL,
            filing_date          TEXT,
            report_date          TEXT,
            revenue              TEXT,
            operating_income     TEXT,
            net_income           TEXT,
            operating_cash_flow  TEXT,
            eps_actual           TEXT,
            eps_estimate         TEXT,
            eps_trailing         TEXT,
            sales_growth         TEXT,
            sales_growth_before  TEXT,
            operating_margin     TEXT,
            margin_year_earlier  TEXT,
            close_after          TEXT,
            close_after_session  TEXT,
            basis_session        TEXT,
            basis_close          TEXT,
            PRIMARY KEY (ticker, fetched_at, period_end)
        ) STRICT;

        CREATE TABLE quarter_ask (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            asked_at      TEXT NOT NULL,
            reason        TEXT NOT NULL CHECK (reason IN ('fill', 'joined', 'report', 'waiting')),
            awaited       TEXT,
            outcome       TEXT NOT NULL CHECK (outcome IN ('stored', 'not yet posted', 'nothing returned', 'refused')),
            quarters      INTEGER NOT NULL,
            weighted      INTEGER NOT NULL,
            nights        INTEGER NOT NULL,
            next_ask      TEXT,
            detail        TEXT,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;

        CREATE TABLE fundamental_reading (
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            state         TEXT NOT NULL CHECK (state IN ('improving', 'steady', 'deteriorating', 'not enough quarters', 'no fundamentals yet')),
            read_from     TEXT,
            fetched_at    TEXT,
            awaited       TEXT,
            readings      TEXT NOT NULL,
            PRIMARY KEY (ticker, session_date)
        ) STRICT;
    ";

    // A picker version made from the running version with its account's stocks struck out admitted among what a version is
    // made from: the versions rebuilt, their triggers dropped with them, their rows copied across first in the order written,
    // the month's lessons each carries among them, and the triggers made again on the new table.
    // see: The picker's paper version striking out its account's stocks reuses the running version's answers and asks again only the groups they passed through
    const string PickerHeldDropped = @"
        CREATE TABLE picker_version_rebuilt (
            id           INTEGER PRIMARY KEY,
            index_code   TEXT NOT NULL CHECK (index_code IN ('GSPC', 'MID', 'SML')),
            made         INTEGER NOT NULL,
            rule_line    TEXT,
            cuts         TEXT,
            tested       TEXT,
            parent_id    INTEGER,
            made_from    TEXT NOT NULL CHECK (made_from IN ('rule', 'lessons', 'past cases', 'held dropped')),
            notebook_id  INTEGER,
            made_on      TEXT NOT NULL,
            run_id       TEXT NOT NULL,
            written_at   TEXT NOT NULL,
            lesson_id    INTEGER,
            UNIQUE (index_code, made)
        ) STRICT;

        INSERT INTO picker_version_rebuilt (id, index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at, lesson_id)
        SELECT id, index_code, made, rule_line, cuts, tested, parent_id, made_from, notebook_id, made_on, run_id, written_at, lesson_id
        FROM picker_version ORDER BY id;

        DROP TABLE picker_version;
        ALTER TABLE picker_version_rebuilt RENAME TO picker_version;

        CREATE TRIGGER picker_version_takes_inserts_alone_on_change BEFORE UPDATE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;
        CREATE TRIGGER picker_version_takes_inserts_alone_on_removal BEFORE DELETE ON picker_version
        BEGIN SELECT RAISE(ABORT, 'picker_version takes inserts alone.'); END;
    ";

    // A short-term dip's trade admitted among the fills, its comparison worked by the fill step as every other rule's is: the
    // table rebuilt with the dip's own among the tables a trade is stored in, its rows copied across first in the order written.
    // see: A short-term dip's trade is compared by the fill step and no rule, pick or trade moves because of it
    const string TradeFillTakesDips = @"
        CREATE TABLE trade_fill_rebuilt (
            source        TEXT NOT NULL CHECK (source IN ('family_trade', 'index_family_trade', 'index_rule_trade', 'rule_pick', 'heavyweight_holding', 'heavyweight_rule_holding', 'index_heavyweight_holding', 'index_heavyweight_rule_holding', 'forward_return', 'dip_trade')),
            index_code    TEXT NOT NULL,
            owner         TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            filled_on     TEXT,
            fill          TEXT,
            past          TEXT CHECK (past IN ('stop', 'target')),
            result        REAL,
            benchmark     REAL,
            members       INTEGER,
            edge          REAL,
            reason        TEXT,
            filled_at     TEXT NOT NULL,
            sold_on       TEXT,
            sale          TEXT,
            PRIMARY KEY (source, index_code, owner, ticker, session_date)
        ) STRICT;

        INSERT INTO trade_fill_rebuilt (source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at, sold_on, sale)
        SELECT source, index_code, owner, ticker, session_date, filled_on, fill, past, result, benchmark, members, edge, reason, filled_at, sold_on, sale
        FROM trade_fill ORDER BY rowid;

        DROP TABLE trade_fill;
        ALTER TABLE trade_fill_rebuilt RENAME TO trade_fill;
    ";

    // How many of a revision's closed trades its mean comparison covers, and how many never will be compared, each reason with
    // its count as JSON; null on every row written before, whose page says the next sums run works it. The table's triggers
    // stand and no row moves.
    // see: A closed trade holds its comparison or the reason it never will and no page says yet of one that never will
    const string AddRevisionCompared = @"
        ALTER TABLE verdict_revision ADD COLUMN compared INTEGER CHECK (compared >= 0);
        ALTER TABLE verdict_revision ADD COLUMN never_compared TEXT;
    ";

    // The trades that rose past their take-profit during the day admitted among a night's order changes: the table rebuilt with
    // their list among the lists a line stands in, its rows copied across first in the order written, its index and triggers
    // made again as they stood.
    // see: Every list a night's order changes name is one the store takes, and a night whose order changes fail says so on Home and the Run page
    const string OrderChangeTakesRoseOver = @"
        CREATE TABLE order_change_rebuilt (
            run_id        TEXT NOT NULL,
            session_date  TEXT NOT NULL,
            list          TEXT NOT NULL CHECK (list IN ('new', 'filled', 'sold', 'rose-over', 'ended', 'could-fill', 'differs')),
            place         INTEGER NOT NULL,
            index_code    TEXT NOT NULL,
            who           TEXT NOT NULL,
            ticker        TEXT NOT NULL,
            words         TEXT NOT NULL,
            checked       INTEGER NOT NULL CHECK (checked IN (0, 1)),
            written_at    TEXT NOT NULL,
            row           TEXT,
            PRIMARY KEY (run_id, list, place)
        ) STRICT;

        INSERT INTO order_change_rebuilt (run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row)
        SELECT run_id, session_date, list, place, index_code, who, ticker, words, checked, written_at, row
        FROM order_change ORDER BY rowid;

        DROP TABLE order_change;
        ALTER TABLE order_change_rebuilt RENAME TO order_change;

        CREATE INDEX order_change_by_session ON order_change (session_date, written_at);

        CREATE TRIGGER order_change_takes_inserts_alone_on_change BEFORE UPDATE ON order_change
        BEGIN SELECT RAISE(ABORT, 'order_change takes inserts alone.'); END;
        CREATE TRIGGER order_change_takes_inserts_alone_on_removal BEFORE DELETE ON order_change
        BEGIN SELECT RAISE(ABORT, 'order_change takes inserts alone.'); END;
    ";

    // The stories since the last close that one of the orders' stocks or one of the largest companies of their industries is tagged
    // with, each kept once whichever stocks it reached, and what the local model answered of each: whether it tells of an event that
    // hurts an industry, what the sentence it rests on states by itself, whether that event hurts one company, and what it tells
    // beside an event that holds a stock already.
    // see: News that hurts a stock's whole industry stops its buys until the news is no worse and the stock has settled
    const string CreateIndustryNews = @"
        CREATE TABLE industry_story (
            story_id      TEXT    NOT NULL PRIMARY KEY,
            published_at  TEXT    NOT NULL,
            title         TEXT    NOT NULL,
            link          TEXT,
            site          TEXT    NOT NULL,
            tickers       TEXT    NOT NULL,
            state         TEXT    NOT NULL CHECK (state IN ('asked', 'dropped', 'copy')),
            why           TEXT,
            copy_of       TEXT,
            text_gzip     BLOB    NOT NULL,
            text_sha256   TEXT    NOT NULL,
            characters    INTEGER NOT NULL,
            fetched_at    TEXT    NOT NULL,
            run_id        TEXT    NOT NULL,
            CHECK ((state = 'dropped') = (why IS NOT NULL)),
            CHECK ((state = 'copy') = (copy_of IS NOT NULL))
        ) STRICT;

        CREATE INDEX industry_story_by_instant ON industry_story (published_at);

        CREATE TABLE industry_story_answer (
            story_id         TEXT    NOT NULL,
            look             TEXT    NOT NULL CHECK (look IN ('event', 'states', 'company', 'since')),
            about            TEXT    NOT NULL,
            question_sha256  TEXT    NOT NULL,
            pin              INTEGER NOT NULL,
            run_id           TEXT    NOT NULL,
            answer           TEXT,
            detail           TEXT,
            sentence         INTEGER,
            words            TEXT,
            cause            TEXT,
            prompt_tokens    INTEGER,
            seconds          REAL    NOT NULL,
            asked_at         TEXT    NOT NULL,
            PRIMARY KEY (story_id, look, about, question_sha256, pin, run_id),
            CHECK ((answer IS NULL) = (cause IS NOT NULL)),
            CHECK ((look IN ('event', 'states')) = (about = ''))
        ) STRICT;

        CREATE TRIGGER industry_story_takes_inserts_alone_on_change BEFORE UPDATE ON industry_story
        BEGIN SELECT RAISE(ABORT, 'industry_story takes inserts alone.'); END;
        CREATE TRIGGER industry_story_takes_inserts_alone_on_removal BEFORE DELETE ON industry_story
        BEGIN SELECT RAISE(ABORT, 'industry_story takes inserts alone.'); END;
        CREATE TRIGGER industry_story_answer_takes_inserts_alone_on_change BEFORE UPDATE ON industry_story_answer
        BEGIN SELECT RAISE(ABORT, 'industry_story_answer takes inserts alone.'); END;
        CREATE TRIGGER industry_story_answer_takes_inserts_alone_on_removal BEFORE DELETE ON industry_story_answer
        BEGIN SELECT RAISE(ABORT, 'industry_story_answer takes inserts alone.'); END;
    ";

    public static int LatestVersion => All.Max(migration => migration.Version);
}
