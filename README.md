# LOK2239 – Elevfraværsvarsling (student absence warnings)

A UiPath robot that runs once a month. It finds students with too much absence in Lectio,
prepares warning letters (Word), adds a note on the student's absence page in Lectio, and mails a
summary to the system owner.

**Letters are not sent automatically.** The robot creates the merged Word letters; a person sends them
with IMS.

---

## The rules

Absence is evaluated **per student per class (hold)**. A student in several classes is handled
separately in each class.

| Step | Rule | Result |
|---|---|---|
| Too little data | Fewer than 5 held modules **or** fewer than 5 absence modules (since school-year start, or since the last letter) | Student is skipped this run |
| 1st letter | Absence **> 25 %** since school-year start | Letter 1 + Lectio note 1 |
| 2nd letter | Absence **> 10 %** in the modules held since letter 1 | Letter 2 + Lectio note 2 |
| 3rd letter | Absence **> 10 %** in the modules held since letter 2 | Letter 3 + Lectio note 3 |
| After letter 3 | Absence **> 10 %** since letter 3 | Student is set to "studievejleder" state. Nothing is sent and nothing is reported (not implemented yet) |

"Since the last letter" is counted in modules: (absence modules now − absence modules at the last letter)
÷ (held modules now − held modules at the last letter).

Each student's state and history are saved in a JSON file, so the next run knows which letter the student
has received.

---

## What a run does

1. **Reads the configuration** (Orchestrator asset `LOK2239 Config`) and the three note texts.
2. **Summer break check** – between **1 June and 9 August** nothing is processed; only the summary mail is sent.
3. **Logs in to Lectio** (credential asset `LOK2239 LectioCredentials`).
4. **Downloads the report** "Fravær opgjort pr hold til bekymringsskrivelser" and adds percentage columns.
   A copy is saved as `Fuldt udtræk med procenter.xlsx` in the letters folder (see below).
5. **Evaluates every student/class** against the rules above. Classes on the class exclusion list are skipped.
6. **Creates the letters**: one Excel merge file per letter type and a merged Word document per batch of max. 100
   letters (`Brev 1_batch_01_af_01_dato_2026_12_18.docx`). Students on the student exclusion list get no letter.
7. **Adds a note in Lectio** on each new letter recipient's absence page (Full run only).
8. **Mails a summary** to the system owner, and an error mail if anything failed.

---

## Run modes (Preview and Full)

Set with the argument `in_ExecutionMode` when the job is started.

| | **Preview** | **Full** |
|---|---|---|
| Purpose | Check what *would* happen | The real run |
| Student data | Works on a copy (`<skoleår>_Preview`), recreated every Preview run | Real data |
| Word letters | Created in `Genererede breve\Preview\...` for checking | Created in `Genererede breve\Til afsendelse\...` for sending |
| Lectio notes | **Never added** (blocked twice in the code) | Added |
| Students marked as "letter sent" | Only in the copy | Yes |
| Mails | All mails go to `EmailAddressOnPreview` | Summary to `EmailAddressSME`, errors to `EmailAddressOnError` |

Recommended monthly routine:
1. Run **Preview**. Check the summary mail and the letters in `Genererede breve\Preview`.
2. Run **Full**. Small differences from the Preview are normal (new absence since then).
3. Send the letters in `Genererede breve\Til afsendelse\<dato>\kl <tid>` with IMS.

---

## Arguments (Main.xaml)

| Argument | Normal value | Meaning |
|---|---|---|
| `in_ExecutionMode` | `Preview` or `Full` | See above. Any other value stops the run. |
| `in_DebugLimitNumberOfAbsentStudents` | `0` (no limit) | Testing: stop after this many **new** violations. |
| `in_DebugReuseDownloadedReport` | `False` | Testing: do not download; use the report already in the Downloads folder (copied, not moved). Fails if the file is missing. The summary mail shows an "OBS" line. |

Both debug options also work in a Full run, and then their effects are real.

---

## Configuration (asset `LOK2239 Config`, JSON)

| Key | Meaning |
|---|---|
| `InstitutionId` | Lectio school number, used in all Lectio addresses |
| `EmailAddressSME` | Receives the summary mail |
| `EmailAddressOnError` | Receives the error mail |
| `EmailAddressOnPreview` | Receives all mails in Preview |
| `EmailAddressForStudentActionsDebug` | Debug mail address |
| `PersistenceFolder` | Where student data is saved (a subfolder per school year is added) |
| `LetterFolder` | Folder with letter templates, note texts, exclusion lists and generated letters |
| `Letter1Name`, `Letter2Name`, `Letter3Name` | Word letter templates in `LetterFolder` |
| `StudentNote1TextName`, `StudentNote2TextName`, `StudentNote3TextName` | Note text files in `LetterFolder`, e.g. `Elev note tekst - 1. brev.txt` |
| `StudentNoteInitials` | Teacher initials entered on the Lectio note |

The run stops at the start if a value or a note text file is missing or empty.

---

## Files and folders

**`LetterFolder`** (maintained by people):
- Letter templates (Word with merge fields, no stored data source).
- Note texts: `Elev note tekst - 1. brev.txt`, `- 2. brev.txt`, `- 3. brev.txt`.
- `Fremmøde - hold der udelades.xlsx` – classes left out in a period (class name + from/to date).
- `Fremmøde - elever der udelades.xlsx` – students who never get a letter (column `Elev navn`).
- `Genererede breve\Preview\<dato>\kl <tid>\` and `Genererede breve\Til afsendelse\<dato>\kl <tid>\` –
  the merged letters and `Fuldt udtræk med procenter.xlsx` of each run (one folder per run).

**`PersistenceFolder\<skoleår>`** (written by the robot, e.g. `2026-2027`):
- One folder per class with one JSON file per student (state and history). CPR numbers are not stored.
- `_yyyy_MM_dd\` – the downloaded report, merge data and pending lists of that day.
- `PrintedLetters.log` – letters already generated, so they are never generated twice.

---

## Exclusion lists

- **Class excluded** (in its period): the students in that class are not evaluated at all while the period lasts.
- **Student excluded**: the student gets no letter and no note, **but is counted as having received it**.
  The next violation gives the next letter. The summary mail lists all names on the list and marks
  those held back in this run.

---

## Restarting and running again

A run can be stopped at any time and started again (same day or later) without duplicates:
- Letters already generated are not generated again (`PrintedLetters.log`).
- Notes already added are not added again. Notes that were not added (stopped run, error) are added
  in the next Full run.
- A second Full run on the same day normally finds nothing new.

---

## School years and summer break

- Data is kept per school year. A new school year starts on **15 July**: every student starts again at letter 1.
- No processing from **1 June to 9 August** (also enforced in the robot), because Lectio may still show last year's
  absence after the switch.
- Notes not added before 15 July are never added.

---

## The summary mail

- Top: what was done and where the letters are (Preview/Full wording).
- **Hold der udelades** – class exclusions with their periods.
- **Elever der udelades** – the student exclusion list.
- **Afsendte breve** (Preview: *Elever der ville modtage brev*) – each student with letters, absence %, modules and period.
- **Ikke afsendte breve** – only shown when letters failed (e.g. missing template), with the reason.

---

## Important to know

- **A Full run marks students as "letter sent"** although the robot sends nothing. If the Word files
  in `Til afsendelse` are not sent with IMS, the students are still counted as warned. The files are not
  generated again.
- The robot does not check that Lectio saved the note after it clicks "Gem".
- Notes are typed with real keyboard input. The robot's Windows session must be unlocked.
- The robot machine needs Chrome, Microsoft Word and the Access database engine (ACE OLEDB) for the mail merge.

## Not implemented yet

- Printing/sending letters through IMS (done manually).
- Mail to the studievejleder after letter 3 (students stay in that state silently).

---

## For developers

Entry point `Main/Main.xaml`. Business logic is in C# under `Scripts/` (namespace `LOK2239`); workflows are under
`Main/`, `StudentProcessing/` and `Shared/`. See `AGENTS.md` for build/validate conventions.
`docs/SystemOverview.md` describes an older design and is out of date.
