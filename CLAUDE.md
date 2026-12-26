# CLAUDE.md

Rules for any session working in this repository. Read this file first, every session, before touching anything.

---

## What this repo is

A nightly research tool over the S&P 500. It computes support and resistance levels for every name in the index each evening, decides which names are sitting at a price their own chart has made significant, and produces a full research report on any name the operator opens. It does not trade and holds no position.

**EquityBrief.** Solution, projects, namespaces and the root config section all use that name in full, with no abbreviation anywhere in code. A shortened form in one place and the full form in another is the kind of inconsistency that survives for years and then bites during a rename.

**.NET with C#, SQLite for the store.** One solution, one store file under the configured data root, no server to install on either machine.

The design source of truth is `docs/ARCHITECTURE.html`. It is the only place the system is described as a whole. If code and architecture disagree, that is a finding, not a licence to change either one silently.

## Where the build is right now

What the build has reached is recorded below rather than stated here.

**Which checkpoint the build is on is the furthest checkpoint `docs/PROGRESS.md` records,** and the one to build next is the checkpoint after it in `docs/BUILD_PLAN.md`. That is stated as a pointer rather than as a number, because a number here is a second place the same fact lives and it goes stale the moment a checkpoint lands.

Anything a checkpoint has not built yet does not exist, however completely `docs/ARCHITECTURE.html` describes it. The architecture describes the finished system; PROGRESS says what exists.

## Read order for a fresh session

1. This file.
2. `docs/BUILD_PLAN.md`, the checkpoint you are on and its done condition.
3. `docs/SCHEMA.md`, if you will touch a store.
4. `docs/ARCHITECTURE.html`, the sections covering the components in your checkpoint.
5. `docs/DECISIONS.md`, the entries cited by the above.

Do not read the whole corpus. It is small on purpose and it is still larger than any single checkpoint needs.

**The reference material sits in `.claude/rules/`, scoped by path.** Each file below opens with a `paths` front matter block, and a path-scoped rule loads when a session reads a file matching it and not before, so a session that needs one of these before opening anything under its paths has to know it exists and open it by hand.

| Rules file | Loads for | What it covers |
|---|---|---|
| `.claude/rules/checks.md` | `tools/**`, `src/EquityBrief.Tests/**` | the checks roster, every check that runs and what each asserts, and what a roster row, a floor and a declared reach mean |
| `.claude/rules/writing-tests.md` | `src/EquityBrief.Tests/**`, `docs/PROGRESS.md` | how an assertion is written: populations, floors, surfaces, mutation classes, and the two rules specific to this tool |
| `.claude/rules/corpus-edits.md` | `docs/**`, `src/**` | how the corpus is edited: named decisions, named obligations, deferrals, calendar time, and clean edits |
| `.claude/rules/scripts.md` | `tools/**` | what the scripts do and what a green report says: the wrapper contract, `tools/ci.*`, `tools/verify-phase` and the store it drops |

## Repository layout

```
/src
  Directory.Build.props   the target framework, nullable, and warnings as errors
  EquityBrief.Core        domain, clock, config
  EquityBrief.Data        stores, migrations
  EquityBrief.Worker      the nightly run and the request drain, sole writer
  EquityBrief.Api         read surface
  EquityBrief.Web         the single page app
  EquityBrief.Tests       the suite
/docs             ARCHITECTURE.html  SCHEMA.md  BUILD_PLAN.md
                  DECISIONS.md  PROGRESS.md  CHANGELOG.md  RUNBOOK.md
                  HOW_IT_WORKS.html   the reader's guide, not a corpus document
                  archive/   the finished parts of PROGRESS.md, CHANGELOG.md, DECISIONS.md and
                             BUILD_PLAN.md, each moved whole into an archive of its own; only the
                             superseded decisions' archive takes new entries
                  archive/checks-roster-history.md   the roster rows of .claude/rules/checks.md
                             longer than 5,000 characters, each moved whole
/tools            ci.ps1  ci.sh          every CI step in order, against a dropped store
                  verify-phase  verify-phase.ps1   the phase report
                  migrate  migrate.ps1   apply migrations
                  merge  merge.ps1   merge a pull request and apply the migrations it carries
                  nightly  nightly.ps1   what the scheduler calls, not run by CI
                  ledger-build  ledger-build.ps1   build the setup ledger's history by hand
                  localrun  localrun.ps1   the local run, at its late slot, never on a Sunday, and by hand
                  monthly  monthly.ps1   the monthly run, on the first Saturday of the month
                  verdict-sums  verdict-sums.ps1   the verdict sums, after each monthly run and by hand
                  register-tasks  register-tasks.ps1   brings the scheduler to the ten tasks and reads them back
                  site-sweep  site-sweep.ps1   the sweep of every page, on Sundays and by hand
                  offpeak  offpeak.ps1   the off-peak run, five minutes after each peak window ends
                  publish-site  publish-site.ps1   the read-only copy on Cloudflare Pages
                  backup  backup.ps1   the store's copy, by the scheduler and by hand
                  remedy  remedy.ps1   run a remedy file, one worker command a line
                  remedies/      one file per remedy, committed with the change that owes it
                  scheduled  scheduled.ps1   what the scheduler calls for every job but the night
                  schedule  schedule.ps1   reads the machine's own scheduler as each job starts
                  run-bash.ps1   the one place a .ps1 hands its work to a bash script
                  nights-keep    keeps three copies under the data root's nights/
                  wrapper-probe  wrapper-probe.ps1   a script that prints on both streams and fails
                  records-rebuild  records-rebuild.ps1   rebuilds what the records archive moved
                  docs-reader/   reader.css  reader.js   the documents' reader, kept once
                  docs-reader-apply  docs-reader-apply.ps1   writes the reader into ARCHITECTURE.html
                                 and HOW_IT_WORKS.html, each whole in its own file
/fixtures         README.md      the folder's shape, not a corpus document
                  manifest.schema.json   what a fixture manifest must carry; the suite
                                 reads its required fields from here rather than restating them
                  one folder per fixture name and date: the committed inputs, and
                  expectations/ holding what the rules in ARCHITECTURE produce over them
/artifacts        gitignored. the phase report, written by verify-phase, and the suite result it reads,
                  written by tools/ci.* with a stamp naming the commit, or by verify-phase itself
/prompts          gitignored. spent build prompts, kept locally
/data             gitignored. the store lives here, and nothing that verifies reaches it
/data-ci          gitignored. the store `tools/ci.*` creates and drops, which is not the one above
CLAUDE.md         these rules, read first every session
.claude/rules     four path-scoped rules files, tracked, holding this file's own
                  reference material where it loads for the session that needs it
source-lists.json the two open-web lists a research search may return, with their review date
EquityBrief.slnx  the six projects, at the root
global.json       pins the SDK to the 10.0.3xx feature band
.github/workflows/ci.yml   the macOS job and the Linux case-sensitivity job. Windows is
                  verified on the operator's machine rather than here.
                  Actions reads workflows from this path and no other
.gitattributes    line endings, normalised to LF in the repository
.gitignore        the store, the prompts archive, the harness output, the secrets
                  files and the local harness settings, less `.claude/rules`,
                  which is tracked
```

**Each script's longer description stands in `docs/RUNBOOK.md`,** under What each script under tools/ does, and the runbook's account of the job it runs says the rest.

`EquityBrief.Tests` sits alongside the projects it tests rather than in a sibling tree. One consequence worth stating, because a check depends on it: `api-isolation` asserts that `EquityBrief.Api` has no transitive reference to `EquityBrief.Worker`, read from the compiled dependency file rather than the project file, and the test project is exempt because it references everything by design. That exemption is named here so a later session does not find it and assume the check is broken.

**`/prompts` is a local scratch archive.** Name files `YYYY-MM-DD-<checkpoint>-<short-description>.md` so the folder sorts chronologically. It is gitignored because superseded prompt text is noise in a diff. That is safe only while prompts stay scratch copies: anything inside a prompt that the corpus will later refer to, a decision, a rule, a threshold, a done condition, is written into the proper document at the time it is issued.

## Commands

| Purpose | Windows | macOS | Shell |
|---|---|---|---|
| Build | `dotnet build EquityBrief.slnx` | same | either |
| Run the suite | `dotnet test src/EquityBrief.Tests` | same | either |
| Run one test | `dotnet test --filter FullyQualifiedName~<name>` | same | either |
| **Verify a checkpoint** | `tools/ci.ps1` | `tools/ci.sh` | PowerShell on Windows, bash on macOS |
| **Verify a phase** | `tools/verify-phase.ps1` | `tools/verify-phase` | PowerShell on Windows, bash on macOS |
| Apply migrations | `tools/migrate.ps1` | `tools/migrate` | PowerShell on Windows, bash on macOS |
| Merge a pull request | `tools/merge.ps1 <number>` | `tools/merge <number>` | PowerShell on Windows, bash on macOS |
| Run a night by hand | `tools/nightly.ps1` | `tools/nightly` | PowerShell on Windows, bash on macOS |
| Run a remedy | `tools/remedy.ps1 <file>` | `tools/remedy <file>` | PowerShell on Windows, bash on macOS |
| Run the off-peak run by hand | `tools/offpeak.ps1` | `tools/offpeak` | PowerShell on Windows, bash on macOS |
| Write a reading version | `tools/localrun.ps1 --pin` | `tools/localrun --pin` | PowerShell on Windows, bash on macOS |

**The target framework is `net10.0`, pinned in one place.** `global.json` at the root holds the SDK to the 10.0.3xx feature band and rolls forward to the latest installed, and `src/Directory.Build.props` carries the framework, nullable reference types and warnings as errors for all six projects. Before this the workflow was the only statement of the version anywhere, which left the two machines free to build against something CI never sees.

The PowerShell and shell versions are not translations of each other. `&&` is a parse error in Windows PowerShell, so the two files differ in syntax by necessity. `ci-parity` asserts they run the same steps in the same order, not that they contain the same text.

**Secrets.** `appsettings.Secrets.json` sits beside `appsettings.json` in each project that needs one. Gitignored, plaintext, never committed, and registered before environment variables so an environment variable still wins. Only the worker reads it: no script, command or log reads or prints it, and a file that will not parse stops the worker with its line and none of its text (see: The secrets file is read by the worker alone, and no script or command or error prints any of it).

## Hard rules

Named, and cited by name. A violation is a defect regardless of what else is true.

**The nightly run makes no language model call and no per-name network request.** A score fitted by code to the ledger is a rule, and scoring a member with it is arithmetic and no model call (see: A fitted statistical model is a rule). Bars arrive in one bulk request, news in one feed request, the index's, the VIX's, the eleven sector funds' and the four index and credit funds' daily closes in one request a series, read by the market switches of two registered variants and by the sector heavyweights on the operator's rulings of 2026-10-03 and 2026-10-04, and from 21.13 QQQ's, DIA's and the dollar index's daily closes in one request a series and WTI crude's in one request to Yahoo's chart, free, keyless and not the provider's, read by the market strip alone on the operator's addition of 2026-10-30 (see: The market strip draws each market's close and its change on the day from the night's store, and Yahoo's delayed quote in the session), and the S&P 400's and 600's members in one request a fund from their funds' holdings files on the operator's ruling of 2026-10-05, and the declared ex-dividend dates of the 21 sessions after the night in one request a session from the provider's dividend calendar on the operator's ruling of 2026-10-05 (see: The night asks the dividend calendar for each of the next 21 sessions, one request a session), and the Treasury's daily par yields of the session's year in one request to the Treasury and not the provider, on the operator's approval of phase 18's plan on 2026-10-09 (see: The Treasury's 10-year par yield is read once a night after the close and kept a session a row), so a night costs the same whether the universe is fifty names or the fifteen hundred of the S&P 500, 400 and 600. Any component that adds a per-name call to the nightly path is a defect, not a feature. Its carve-outs, each citing the decision it came from, stand under **The nightly run is arithmetic only** in `docs/DECISIONS.md`.

**Code owns every number.** Every figure in a report is computed from stored data or copied from a provider payload with the filing date it came from. No model is ever asked for a number, a date or an estimate. (see: Code owns every number)

**Every number in written prose must exist in the facts file.** Enforced by the claim checker, with up to three retries and then the section is omitted. A sentence stating the night's stored figures cites them as [N], a figure in a sentence citing documents alone is also one those documents state, and a written section writes only the figures its own region of the page draws, the short version and the headline writing only what the accepted claims they cite state. (see: Every number in written prose must exist in the facts file) (see: A retry names each thing the check refused, and a section refused on its third retry is left out) (see: A sentence names the night's stored figures by [N] and a document by its marker, and a figure in a sentence citing documents alone is one they state) (see: Each figure of the facts file is owned by one region of the page, and a written section writes only the figures its own region owns) (see: The short version and the headline are written last from the accepted claims alone, and code writes each where none is accepted)

**Every researched claim names a stored source document, and that document passed admissibility.** Having a source and having a believable source are different tests and both run. A document that fails admissibility is not stored, so a claim resting on it cannot be written. (see: A stored source is not automatically an admissible one)

**One writer per store per operation.** Declared in `SCHEMA.md`, asserted by `writer-ownership` in both directions: every declared writer exists in code, and every writer in code is declared.

**Bars are append-only and never interpolated.** Never delete or update a stored bar. A gap stops computation for that name and is reported as a gap; a corporate action arrives as a full refetch of that name's year. `bar-append-only` greps for delete and update statements against bar tables. (see: Bars are never interpolated) What is kept apart from the bars, and what alone reads it, stands under **Bars are never interpolated** in `docs/DECISIONS.md`.

**Prices are decimal in code and TEXT in storage. Statistics are double.** Never `REAL` for a price or a money value, and no implicit conversion between the two worlds. A helper that crosses the boundary does so explicitly and is named for it. This rule can be satisfied in code while still writing a `REAL` column, which is why the storage form is stated here rather than only in SCHEMA.

**Time is UTC in storage.** Session boundaries resolve through the clock abstraction using IANA identifiers only. Direct `DateTime.Now`, `DateTime.UtcNow` and `DateTimeOffset.UtcNow` outside the clock are banned and grepped. Every schedule is expressed in UTC, because the peak and off-peak windows of the research provider are fixed in UTC and a schedule written in local time moves into peak when daylight saving changes; the fill checks and the news read before the open alone, one task that asks nothing of that provider and reads at set times of the New York trading day, have their triggers set in New York time. (see: Queued work runs off-peak, and every schedule is written in UTC) (see: The morning read runs at 8:30 am New York time as a fourth start of the price check task) (see: A fill check reads at once when it starts as the newest check its start has passed, and no run waits for a later one)

**The code runs unmodified on Windows and macOS.** No drive letters, no backslash separators, no registry, no Windows timezone identifiers, no shelling out to a platform-specific binary. Paths are composed through the platform API from one configured data root. Scheduling lives outside the application. `InvariantGlobalization` stays false, because it is the setting that silently breaks IANA timezone lookup. (see: Nothing is written against one operating system)

**No absolute path is written into a store row.** The store must remain a file that can be copied to another machine. (see: The whole system is a checkout and one database file)

**The operator's store is never deleted.** No code, script, migration, test or session deletes, moves, truncates or replaces the store file under the configured data root, and no migration drops a table without copying its rows across in the same migration. The one store a script drops is the one `tools/ci.*` created under `/data-ci`. `store-never-deleted` holds every site in the shipped source, in `tools/` and in the suite that removes or replaces a file to a stated list, none of them naming the store, and every dropped table to a stated rebuild. A repair that seems to need a fresh store needs the operator's word first, and a copy of the store made before anything is touched. (see: The operator's store is never deleted, and every site that removes a file is stated where a check holds it)

**A listings row is written for every name in the index every night,** whether or not a reason fired. A shadow candidate has to be evaluated on the nights it would have fired, and most of those are nights no live reason surfaced that name. The index is the S&P 500, whose rules alone read the listings; an S&P 400 or 600 member holding a bar on the night gets an answer under each of its index's families instead, passed or not, for the same reason. (see: Candidate conditions are registered before they are scored, and a candidate's picks are shown on the Run page while its outcomes wait for a look) (see: The 400's and 600's provisional picks are computed on the night by the sweep's own code into tables of their own)

**The candidate register is append-only.** No update and no delete. A retirement is a new dated row naming what it retires. A register that can be edited after results are in is not a pre-registration.

**Nothing expires on a timer.** Research is rewritten when a filing appears, an earnings date passes, a name's news volume jumps above its own baseline, or the operator asks. (see: Nothing expires on a timer)

**The spend cap is a hard stop, denominated in money.** At the cap, research pauses and the page says so. (see: The spend cap is a stop, not an allowance)

**An unresolved setup is never a win,** and an unexamined claim is never a pass. The same rule, one about trading outcomes and one about verification. (see: An unresolved setup is never a win)

**A rule's measured record is shown under the rule's own heading and never as the stock's own.** Beside its reason, or on a pick's card naming the rule and its index and saying it is the rule's record over every stock it bought and not this stock's chance. Below the minimum, only the resolved count against the minimum is shown. Beneath it on a pick's card, the setups like the pick under the same rule on the same index are drawn under the rule's heading as those setups' record, saying they are not this stock's chance. (see: A rule's record is drawn under the rule's own heading, beside its reason or on a pick's card and never as the stock's own) (see: A pick's card draws the setups like it under its rule beneath the rule's record, and the score's rank only once the score passed on its index)

## Conventions

**A commit subject is `Phase {phase} / {checkpoint} - {what changed}`.** The checkpoint is never omitted, including on a commit that builds nothing: a ruling, a document pass, a correction and a sign-off addendum all belong to a checkpoint. Where work is done ahead of the checkpoint that owes it, the subject names that checkpoint rather than the one being worked on now.

**A commit belongs to the checkpoint that authorises the work, never to the phase whose subject matter the edited text happens to describe.** A wording repair to the screens section during phase 1 is phase 1 work. The clause above is about an obligation: a checkpoint owes something and the work discharging it arrives early. It is not about what the text is about, and reading it that way puts a later phase's number on a commit that phase did not authorise and does not advance. That is worse than an untidy log, because a checkpoint from an unbuilt phase reaching `PROGRESS.md` makes the reconciliation refuse every claim still owed at it: out of scope means a point that has not been reached, and `HasLanded` reads this record to decide.

**The pass that plans a phase belongs to the phase it plans, at that phase's opening checkpoint.** `Phase 2 / 2.0` for the pass that writes phase 2's section, not `Phase 1 / 1.8`. A PROGRESS entry for such a pass is headed with that checkpoint and the word planning, as `### 2.0 planning - ...`, and opens with **"Not a checkpoint entry"**, because it lands that checkpoint and never its phase: planning a phase builds none of it. An entry opening that way under any other heading, a ruling among them, lands nothing. Code such a pass or a ruling carries into shipped source meets the done conditions a checkpoint's code meets, and a correction to it is labelled for the checkpoint the pass belongs to (see: Code a pass that lands no checkpoint carries into shipped source meets the done conditions a checkpoint's code meets).

**A ruling lands nothing, and its commit and its entry say so.** Its commit subject keeps the checkpoint slot for the checkpoint alone, as `Phase 7 / 7.2 - ruling: ...`, and its PROGRESS entry is headed with that checkpoint and the word ruling, as `### 7.2 ruling - ...`, and opens with **"Not a checkpoint entry"**, as a planning pass's does. An entry opening any other way is read as building its checkpoint, so a ruling filed under a checkpoint that has not landed would land it and make every claim owed there due.

**Anything issued in conversation that will later be cited must land in the repo when it is issued,** not afterwards. A citation to something that lives only in a chat transcript is a hole in the record.

**One track at a time.** Work runs one track at a time, in the order the newest queue ruling in `PROGRESS.md` sets, and the next track starts only after the current one has merged with the operator's go. Every report to the operator opens with that queue: done, in progress, next. The list itself lives in the ruling entry and not here, because a second copy of it goes stale the moment a track merges.

**Prose.** Standard keyboard punctuation, no em dashes. State the mechanism rather than asserting a virtue: write "every number in the prose exists in the facts file", not "the reports are truthful". One word is banned outright across the corpus and in chat, and a grep enforces it, exempting only this sentence, which has to contain the string in order to name it: the banned string is `honest` and every form of it. The operator does not want it, and a claim of candour is exactly the kind of virtue-assertion this rule already rejects.

**No stage, checkpoint or phase number stands in code.** A comment, a name, a test's label and a verdict's text say what the code does now, in the present; the number of the stage that wrote it says nothing of that and goes stale. Two things stand, as data: the keys the harness reads to tell which checkpoint owes a claim, and a sentence of a document that a test quotes word for word. `banned-prose` counts the comments that name one and lets none be added.

## Definition of done for a checkpoint

All nine, or it is not done:

1. The checkpoint's stated deliverable exists and runs.
2. `tools/ci.*` is green, with the test count recorded in PROGRESS.
3. Every new store write is declared in SCHEMA and passes `writer-ownership`.
4. Any new numeric constant stated in a doc is pinned, and every decision name cited in new code or docs resolves.
5. The suite passes on both platforms: on macOS by the hosted runner, and on Windows by `tools/ci.ps1` on the operator's machine, which the PROGRESS entry records in the words `tools/ci.ps1` green, because no hosted runner checks Windows (see: Windows is verified on the operator's machine, and the hosted runners are macOS and Linux). The workflow carried a hosted Windows leg until the 7.2 ruling removed it, which is why this reads as one hosted runner and one machine rather than a matrix of two.
6. A PROGRESS entry naming what was built, what was measured, and any carried obligation.
7. The checkpoint's expectations are added to the fixture, so `tools/verify-phase` covers it from now on, and at least one of them is derived independently rather than frozen from a run. A checkpoint that adds behaviour and no expectation has widened the unexamined set; one that adds only frozen expectations has added regression detection and called it verification. Where the fixture does not exist yet, expectations are carried to the checkpoint that first can, and the carried obligation is recorded in `BUILD_PLAN.md` when it is created rather than remembered.
8. The PROGRESS entry of condition 6 is written **before** the run that verifies the checkpoint, not after it, and states before that run the figures conditions 2 and 5 record: the test count read off the suite's own list of its tests, and the claim and PASS counts read off the phase report over the tree with the entry's heading in place, since the heading is what lands the checkpoint and brings its claims into scope. The verifying pass then runs over that exact tree, and the phase report is green only where the newest entry stating a run over the tree carrying it states the figures the report measured, so no commit after the run fills a figure in and the tree merged is the tree verified; a Verified line states no duration of its own run (see: An entry states the figures its verifying run measures before that run, and the phase report holds them to the run). The record is what the reconciliation reads: `HasLanded` decides out of scope by asking `PROGRESS.md` which checkpoints have landed, so a suite run against a tree whose entry is missing is a run against a corpus where this checkpoint has not landed, and every claim the entry is about to make due is still out of scope and cannot fail. That run is green on a question it never asked. Written the other way round it is the same run in the same order, and the only difference is whether the last thing changed is the one thing nothing after it re-reads.
9. At least one assertion the checkpoint added is mutated and shown to go red, with the mutation and its result recorded in the PROGRESS entry. The mutation is chosen before the run by a stated rule, not after by which assertion looks weakest, and it is made on the branch in this checkout and reverted before anything else is committed. A checkpoint recording no mutation has not shown that anything it wrote can fail.

**Condition 9 is the cheapest verification in the project and three phases of evidence say so.** Every checkpoint that mutated its own work found its own holes, and the two that recorded no mutation are where a later session found them instead: 3.5 carries two of the three group one findings in the phase 3 sign-off and one of the two group two findings, and 3.5 is one of the two checkpoints with no mutation evidence in its entry. It raises the cost of every checkpoint, and it is the only form of verification here that has found a defect in the checkpoint performing it. It binds from 4.1.

Done conditions are written against **what the file will say after the edit**, not as statements of intent. A done condition narrower than its clause is the most common defect in this class of corpus.

**A checkpoint that amends its own done condition says so in its PROGRESS entry, in those words.** Amending one is legitimate and sometimes right. What is not legitimate is the amendment and the escape it authorises landing in the same commit with nothing outside that session's own prose marking it.

## Stopping rules

**Interrupt a phase only if a finding blocks a checkpoint from being built, or would put a silently wrong result into shipped code.** Everything else becomes a carried obligation and waits for sign-off. A reply that holds this rule is short, carries no fenced block, and ends by saying go build.

**A finding reopens a phase only if it fails a done condition or breaks a check.**

**Three passes each finding less is the signal to stop,** not to run a fourth. A report that repeats a previous report's defect has nothing new in it.

**Fresh session rule, narrowed on purpose:** a session that has committed **code** to this repository must not sign that code off. A session whose only commits are documents may. The protection being bought is that a session does not review its own code, and the wider wording costs a session per phase for nothing.

## Merge

**CI green before merge, and `tools/ci.ps1` green on the operator's machine over the tree being merged, with `tools/verify-phase.ps1` green over it as well where the pull request changes code. Those are the only conditions.** On the operator's ruling of 2026-12-01 the hosted run is not waited on for now: a pull request merges only with `tools/ci.ps1` and `tools/verify-phase.ps1` fully green over the exact tree being merged, every test and every claim passing and none unexamined, both results stated in the report before the merge (see: The hosted run is not waited on for now, and every merge holds both local gates fully green over the tree merged). On their ruling of 2026-12-07 a pull request that moves a rule's pin also merges only once its replay reports every live rule's trades and every book's holdings the same, with the remedy registering the moved rules again following in the same sitting before a night (see: A pull request that moves a rule's pin is never merged before its replay passes). A pull request of documents alone runs `tools/ci.ps1` alone, since that script carries every check that reads them. One that changes shipped source, the suite, a fixture or a setting runs both, because a change there can move a claim's verdict, and the phase report is the one run that gives every claim in scope a verdict from what the checks did and is green only with none unexamined, where a green suite says only that nothing it ran failed (see: A pull request of documents alone runs the checkpoint script alone, and one changing code runs the phase report as well). Sign-off is a separate activity with its own record, owed on the phase as a whole before the next phase's plan, and it does not gate the merge. The operator may rule that order reversed for one phase, and the ruling says what it defers and why: the sign-off stays owed, its entry names it as outstanding, and no checkpoint of the later phase discharges it (see: The report generation the operator asked for is built as phase 9, and phase 8's sign-off is owed after it rather than before it). The order is the only thing such a ruling moves, and a session that has committed code still may not sign that code off. A phase held open waiting on something that is not code keeps a branch open for the whole of it, and the checkout still returns to `main` before every night.

**The condition binds from 0.4, which is where `tools/ci.*` first exists.** Before then the workflow fails on a missing script, which is phase 0 behaving as `BUILD_PLAN.md` describes it rather than a fault, and it does not block a merge. From 0.4 onward a red run blocks, with no exception and no override. This is written down because the rule above it was stated against a CI that exists, and the checkpoints that build the verification machinery come before it.

**A checkpoint lands as its own commit** and satisfies all nine done conditions on its own, and a session that has committed code still may not sign it off.

**Every change reaches `main` through a branch and a pull request, and none is committed to `main` directly.** That includes a document pass, a correction, a ruling and a sign-off. The branch is checked out in this repository's own tree, the one the operator follows the work in, and no worktree or second copy of the project is made beside it or anywhere else. This tree is also the production checkout the scheduled night runs from, and the night builds only a clean copy of the checkout's own commit and refuses to start from a checkout off `main` (see: Each night is built from a clean copy of the main checkout's own commit and never from its working tree, and refuses only a checkout off main or ahead of the remote's main), so before each night the branch's work is committed and pushed and the checkout is back on `main`. The read surface the operator uses runs from this checkout's Release build of `main`, and every build a branch's gates and tests make is Debug, so building a branch never rewrites the files it runs from. After the merge the branch is deleted, locally and on the remote, and the checkout is fast-forwarded to `main`. A merge is made with `tools/merge`, which does those three and then applies the migrations the merged `main` carries in the same step, and every page over a store behind the checkout says the store needs migrating until they run (see: A merge carrying a migration applies it in the merge step, and every page over a store behind says it needs migrating). Nothing is merged to `main`, and the checkout is not fast-forwarded, while a night is running, or while the off-peak run's labeller or its drain, the local run, the setup ledger's history build, the monthly run or the store's copy is writing from a copy of the checkout's commit; that it has finished is read off the machine's processes and the night's own rows on the run log before the merge.

**Nothing is started by hand while the night, the AI stock picker, its picks proof, the site sweep or a fill check runs.** A worker verb started by hand waits by itself, and a long one gives way at its safe points. A build, a test, a gate, a mutation run and a reading of the store are started by a session and held by nothing, so a session reads what is running off the files under the data root's `running/` first, starts none of them while one of the five goes, and works on the files alone until it has finished (see: Nothing started by hand runs while the night or the picker or the proof or the sweep or a fill check runs).

## Document lifecycle

Five specs and three records. A ninth document requires retiring one or writing down why not.

| Document | Kind | Rule |
|---|---|---|
| `CLAUDE.md` | spec | clean edits, prior text to CHANGELOG |
| `ARCHITECTURE.html` | spec | clean edits, citation at the point of change |
| `SCHEMA.md` | spec | clean edits. **The only place data ownership is declared** |
| `BUILD_PLAN.md` | spec | checkpoints and their done conditions, its finished phases in its archive |
| `RUNBOOK.md` | spec | clean edits |
| `DECISIONS.md` | record | grouped by topic, superseded entries move to "Previously decided", in its archive, keeping their reasoning |
| `PROGRESS.md` | record | append only across it and its archives, corrections are new dated entries |
| `CHANGELOG.md` | record | prior text of every clean spec edit, append only across it and its archives |

A corpus of the same shape grew past twenty documents on a previous project and the documentation tax stopped scaling with the size of the work. Eight is the cap, and the ninth costs a retirement.

**An archive is the earlier part of its own document, not a ninth document.** `docs/archive/PROGRESS-phases-0-to-18.md` holds the entries of `PROGRESS.md` before phase 19's planning entry and `docs/archive/PROGRESS-phases-19-to-22.md` those from it to phase 23's; `docs/archive/CHANGELOG-to-2026-10-11.md` the entries of `CHANGELOG.md` dated before 2026-10-12 and `docs/archive/CHANGELOG-2026-10-12-to-2026-11-05.md` those from then to 2026-11-05; `docs/archive/DECISIONS-previously-decided.md` the Previously decided section of `DECISIONS.md`; and `docs/archive/BUILD_PLAN-phases-0-to-22.md` the sections of `BUILD_PLAN.md`'s phases 0 to 16 and 18 to 21. Each holds only text moved whole from its document, unchanged and in order, and opens with one line naming its live file, and each live file names its archives on the line beneath its title, so an archive adds nothing a session keeps in step and costs a session nothing until it reads an old phase. No archive takes a new entry but the superseded decisions', which takes each decision superseded from then on at its section's top, whole with the line saying what superseded it. A record is append only across its live file and its archives together: an entry may move whole and unchanged to its record's archive, and no entry is edited or removed from the whole, because a record that can be edited after the fact is not a record. Every check that reads one of the four documents reads the live file and all its archives as one, and `tools/records-rebuild` proves a move byte for byte (see: A document's finished part moves whole to an archive read with its live file as one, and only the superseded decisions' archive takes new entries).

**The checks roster's long rows have an archive of their own, read with it as one.** `docs/archive/checks-roster-history.md` holds each roster row of `.claude/rules/checks.md` longer than 5,000 characters, moved whole and unchanged in the roster's order, and takes no new entry; in each one's place the roster carries a short row under the same check's name, stating nothing the whole row does not and naming the archive. Every check that reads the roster's text reads each whole row in its short row's place, the roster's count of checks is read from the live table alone, and `tools/records-rebuild` proves the move byte for byte.

**A screens document is not one of the eight.** Section 15 of `ARCHITECTURE.html` specifies what the operator sees. A mockup file and a built page are two answers to one question, and the day the two disagree nothing says which is the specification.

**`fixtures/README.md` is not one of the eight.** It describes a folder's shape, as `.gitignore` describes exclusions, and it carries no rule and no decision.

**`docs/HOW_IT_WORKS.html` is not one of the eight.** It is the operator's guide for a reader new to the tool, explaining the design in plain terms with figures and the published work it rests on, and it carries no rule, no decision and no value of its own. Every rule and value it mentions is stated in `ARCHITECTURE.html`, and where the two differ `ARCHITECTURE.html` is what the system does.

**`.claude/rules/` is not a ninth document.** It holds no decision, no design fact and no rule this corpus does not already state. It is the same rules, placed where they load for the session that needs them: a path-scoped file costs nothing to a session working elsewhere, which is what lets the reference material keep every word of its reasoning. The eight stand unchanged, and the four rules files are read by the corpus checks exactly as this file is, which is what stops them becoming a place a rule can hide. A rule appearing in both this file and a rules file is the defect the placement exists to avoid, because two copies of one rule drift and nothing says which is current, so a rule lives in exactly one of them.
