# UiPath Project: fraværs_varsling

Type: Process · Target: Windows · Expressions: VisualBasic · Studio: 26.0.204

## Working here

- Always build Lectio URLs using `LOK2239.Config.Values.InstitutionId`; never hardcode an institution ID.
- Load the `uipath-rpa` skill for anything touching a workflow file. For other `uip` areas use the
  matching skill, or `uip <cmd> --help` — not this file.
- `.xaml`, `.cs` and `project.json` are strict-schema files Studio must be able to reopen. Edit them
  through the skill's conventions, leave the Studio-generated view-state blocks alone, and run
  `uip rpa validate` after every change.
- Done means `uip rpa validate` comes back clean and `uip rpa build` succeeds. A change is not
  finished until both do.
- `uip rpa run` executes on this machine and may drive the desktop UI. Confirm with the user first.
- Only `uip rpa publish` when explicitly asked — it pushes a version to a shared Orchestrator tenant.

## Layout

- `Main.xaml` — entry point
- `project.json` — manifest: dependencies, entry point, expression language, target framework.
  Ground truth; prefer it over the header above, which is a snapshot from creation time.
- `.objects/`, `.screenshots/` — Object Repository source. Commit these.
- `.settings/` — project settings. Commit these.
- `.local/` — generated. Don't edit or commit.

## When something is missing

- **`uip` not found** — ask the user to install it; it needs admin rights and installs runtimes, so
  don't run it yourself. A new shell is needed afterwards before `uip` is on PATH.
  `curl -fsSL https://download.uipath.com/uipath-cli/install.sh | bash` (macOS/Linux) or
  `irm https://download.uipath.com/uipath-cli/install.ps1 | iex` (Windows).
  Install trouble behind a corporate proxy is usually `@uipath` npm scope configuration:
  <https://docs.uipath.com/coding-agents/standalone/latest/user-guide/install-and-set-up>
- **No UiPath skills in your skill list** — run `uip skills install`, then restart the agent session.
  Skills installed mid-session are not loaded into the one already running.
- **Auth error** on anything touching Orchestrator, Studio Web, Integration Service or publishing —
  ask the user to run `uip login`. It opens a browser, so you can't complete it yourself.
  Non-interactive alternative: `uip login --client-id <id> --client-secret <secret>`.
- **No user to ask** (headless or CI) — stop and report the blocker. Don't install, publish, or guess.

<!-- PROJECT-CONTEXT:START -->
<!-- discovery-metadata: cs=4 xaml=8 deps=3 -->
# LOK2239 elev_fraværs_varsling — Project Context

> Hand-maintained summary (last updated 2026-12-11). Same text as the context section of AGENTS.md; update both after significant project changes.

## Overview

| Property | Value |
|---|---|
| Type | Process, unattended, monthly run |
| Target | Windows, net10.0, VisualBasic expressions |
| Entry point | Main\Main.xaml (no arguments) |
| Dependencies | UiPath.System.Activities, UiPath.UIAutomation.Activities, UiPath.Excel.Activities, SDBF-Outlook |

## Purpose

Finds students with too much absence (Lectio extract) and sends warning letters:
- First violation: absence > 25 % from school-year start. Repeat violations: > 10 % since the last letter.
  Both need at least 5 held and 5 absence modules.
- States: Letter1Pending → Letter1Sent → Letter2Pending → … → StudievejlederMailPending/Sent (stops there).
- Everything resets per school year (folder per school year, July 15 cutoff).

## Execution Flow (Main.xaml)

1. Read config (`Config.cs`); `ExecutionMode.Prepare(in_ExecutionMode)` — Main argument `in_ExecutionMode` is `Preview` (default: all work on a `<folder>_Preview` copy, mails to EmailAddressOnPreview, no letters) or `Full` (real data, real letters); anything else throws.
2. Log in to Lectio, download the full extract, add calculated columns (`AddFullExtractPercentages.xaml`).
3. `StudentProcessing/ProcessFullExtractStudents.xaml`: drop excluded classes (`ClassExclusions`, list
   "Fremmøde - hold der udelades.xlsx"), evaluate each student, save JSON with state + action history.
4. `ExportPendingSanctions.xaml`: one workbook per pending state.
5. `SendPendingSanctions.xaml` → `SendPendingSanctionWorkbook.xaml` per state: skip students on
   "Fremmøde - elever der udelades.xlsx", skip already printed (`PrintedLetters.log`), Word mail merge per
   IMS batch (max 100, `PendingSanctionDelivery.MergeLetters`), print to IMS (TODO), mark *Sent
   (`MarkPendingSanctionSent.xaml`).
6. Send SME mail (`SmeReport.BuildHtml()`) to EmailAddressSME, close browser, send error mail if `Errors` has entries.

## Key Scripts (namespace LOK2239, plain C#)

- `Config.cs` — config asset model; local mode when `C:\RPA\2239` exists.
- `ClassStudent.cs`, `StudentState.cs`, `StudentAction.cs`, `StudentActionText.cs`, `StudentPersistence.cs` — student model, history, Danish texts, JSON storage.
- `PendingSanctionExport.cs`, `PendingSanctionDelivery.cs` — workbook columns, merge data, Word merge, printed log, exclusion list.
- `ClassExclusions.cs`, `SmeReport.cs`, `SMEMessages.cs`, `Errors.cs`, `ExecutionMode.cs`.

## Open Items

- IMS printing not implemented (must throw on failure, must not print in Preview).
- Studievejleder mail not implemented (students stay StudievejlederMailPending).
- Robot needs Word + ACE OLEDB; letter templates must have merge fields and no stored data source.
- No run 1 June–9 August (`SchoolYear.IsSummerBreak`, only the SME mail is sent): the school-year folder switches on 15 July and Lectio may still report last year's absence.
- Lectio notes that failed before 15 July are not retried in the new school year (new folder).

## Conventions

- Workflow files PascalCase; arguments `in_`/`out_`; C# helpers called via Invoke Method or VB expressions.
- Validate each edited file, then build: `uip rpa validate --file-path <f> --project-dir "." --output json`, `uip rpa build "." --output json`.
- If validate reports a C# member as missing after a script change, run `uip rpa project close --project-dir "."` first.
- Running needs user confirmation; publish only on explicit request.
