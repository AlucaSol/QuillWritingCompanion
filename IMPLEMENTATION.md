# Achievements scene

See [ACHIEVEMENTS_IMPLEMENTATION.md](ACHIEVEMENTS_IMPLEMENTATION.md) for navigation, embedded book art, safe page coordinates, first-open date migration and 150 passing tests. Earlier reports below are historical.

# Published artwork and Complete book testing

See [PUBLICATION_IMPLEMENTATION.md](PUBLICATION_IMPLEMENTATION.md) for five imported book illustrations, persisted random appearances, bulk completion, the shared publication operation and 145 passing tests. Older descriptions below are historical.

# Library artwork and circular bookshelf placement

See [LIBRARY_IMPLEMENTATION.md](LIBRARY_IMPLEMENTATION.md) for the supplied shelf import, central coordinates, persistent sequence migration, isolated preview and 134-test verification report. Older library descriptions below are historical.

# Natural developer state-entry controls

Removed the manual animation override mechanism. Sleeping, Resting and renamed Idle buttons now invoke the normal central state-entry function, resetting timers/counters/frames on every click, including same-state entry. Automatic typing, drowsy wake-up and random transitions continue. Celebration ignores test commands without queuing; paused tracking remains forced Sleeping. Menu dismissal, near-goal testing, reset, gameplay and artwork remain unchanged.

Verification: Release build has zero warnings/errors; 119 tests passed including desktop menus, natural sleeping and 15-word wake-up, inactivity reset, same-state timer renewal, random decisions, sustained typing and celebration/pause priority. Standalone executable updated in publish/win-x64. Earlier reports below describe historical behaviour.

# Sprite alignment update

See [SPRITE_ALIGNMENT_REPORT.md](SPRITE_ALIGNMENT_REPORT.md) for corrected 2x2 configurations, common canvas enforcement, rebuilt resources and the 116-test verification report. This update supersedes older geometry and resource counts below.

# Automatic animation state machine - current implementation

Implemented the seven-state event-driven engine in CharacterAnimationStateMachine.cs with one WPF transition timer, monotonic elapsed time, injected test clock/randomness, and central CharacterAnimationConfig.cs defaults. See ANIMATION_STATE_MACHINE.md for transition details and priorities.

All three typing animations advance only on writing pulses. Idle and Celebration use 2 FPS; Sleeping and Resting retain imported settings. State entries reset temporary counters, deadlines and frame positions. Same-state random decisions preserve playback. Celebration runs for its configured two seconds without ordinary interruptions or duplicate extension, then restores the previous state with fresh timing (or forced Sleeping after pause).

Gameplay still receives every completed word, including during drowsy typing and celebrations. Developer overrides, Library suspension, pin/click-through, save data and existing resource/import workflows remain intact. No source sprites, processed PNGs or generated manifest were changed. Normal startup only loads preprocessed embedded resources.

Validation: Release build succeeded with **0 warnings and 0 errors**. **112 tests passed, 0 failed**, including deterministic transition tests and Windows desktop smoke tests. The self-contained single-file executable was republished to `publish/win-x64/TyperMan.exe`.

No known test failures remain. WPF dispatcher deadlines can be delayed if the UI thread is blocked; mixed-DPI hardware, prolonged battery use and clean-machine deployment remain manual acceptance checks. Tests use temporary gameplay data, not the user's save directory.

## Historical implementation reports

The reports below describe earlier revisions. Their older animation priorities and cursor-preservation behaviour are superseded by the state-machine implementation above.

# Phase 3A implementation report

## Near-goal developer control

Added Test: Near goal completion to the existing developer group. The target is calculated from CurrentGoalTarget minus 10. The progression service shares normal pending-word/lifetime accounting, batches the change into one update, and guards against crossing a goal boundary or reducing progress. The view model flushes the existing save system immediately after an increase. Command eligibility follows the active manuscript, including creation and completion transitions. No schema, artwork, tracking or animation behavior was changed.

Validation: **87 tests passed**, including desktop menu eligibility/dismissal, immediate persistence, repeat-click no-ops, smaller final goals, goals of ten words or fewer, and completion/celebration after the final ten normal writing inputs. Release build has 0 warnings/errors. Updated standalone executable published to publish/win-x64/TyperMan.exe.

## Temporary developer animation controls

Added Test: Sleeping, Test: Resting and Test: Normal behaviour above the reset button. The existing controller now keeps its automatic state independent of a memory-only visual override. Timers, writing notifications and goal completion continue updating the automatic state underneath; they cannot replace a selected test state. Removing the override restores the current automatic state, including Sleeping when tracking is paused.

The commands use the existing close-on-selection menu wrapper and existing resource/playback service. Developer code is grouped for easy removal. No gameplay models, tracking registration, persistence schema, source artwork or generated artwork were changed.

Validation: Release build completed with 0 warnings/errors; all **82 tests passed**, including pinned-menu dismissal/resource selection, override survival through automatic timers, continued manuscript completion and restart clearing. Updated publish/win-x64/TyperMan.exe was produced. An older test assumption that SleepingTyping must use a fallback was corrected to account for its now-imported artwork.

## Supplied Typing artwork update

Configured the supplied Typing/sheet.png as 2×2, selecting cells 1 and 2; import and validation passed with genuine alpha and no Typing warnings. Rebuilt and republished the embedded resources. Typing advances once per anonymous WritingInput notification, without a frame timer, and preserves its cursor across inactivity transitions. Pause, Library hiding, celebrations and gameplay counting remain independent.

Verification: Release build has 0 warnings/errors; **77 tests passed**, including actual embedded PNG resolution, frozen caching, frame alternation, no timed advancement, hidden/paused behavior and all existing suites. Inspected the actual home rendering using the imported scene. Saves were not reset.

Python investigation: the inspected workspace task chain contains no Python invocation or dependency. It is an explicit PowerShell process calling the C# .NET 10 importer with WPF imaging. The supplied terminal error identifies an unrecognised PowerShell command named Run; it does not identify a Python call. The Python installer popup could not be attributed to the importer from available evidence. Windows exposes a python.exe execution alias, but the pipeline does not call it. No Python installation is required or performed. Tasks now pin the Windows PowerShell executable, and the wrapper checks the .NET 10 SDK and prints the chosen utility path. The local .NET SDK and WindowsDesktop runtime are present.

Only Typing artwork has been supplied. Idle and Sleeping still show their prior fallbacks. Use Terminal → Run Task rather than entering task names as shell commands. Import Artwork and Run updates the development build; publish.ps1 updates publish/win-x64/TyperMan.exe.

The original Phase 3A notes below are historical.

Added the development-only WPF artwork importer, seven source configurations, staged incremental imports, validation reports/contact sheets, a preview window, and VS Code artwork/build/debug tasks. The runtime now consumes an embedded manifest with lazy frozen-frame caching and duration-driven playback. Static images have no animation timer; hidden home scenes stop advancement. Existing gameplay and player-save/reset logic are unchanged.

New projects: TyperMan.Animation (shared manifest and playback) and TyperMan.ArtworkImporter (development-only imaging/preview). Runtime integration is confined to AnimationResourceService, HomeView and resource configuration. The pre-existing fallback artwork is retained, with no new character illustrations.

The source/configuration/processing-version fingerprint and output hashes support incremental skips. Import failures preserve the working generated assets. Validation does not modify generated resources. Outputs and development metadata remain separate from player saves.

Core, gameplay, importer and playback tests: **59 passed**. Full Windows desktop smoke run: **75 passed, 0 failed**. Release build: **0 warnings, 0 errors**. Tests use synthetic images and cover proportional grids, alpha, crops, offsets, explicit ordering, timing, incremental replacement, validation-only mode, failed-import preservation, loop modes, static timers and reset isolation. The embedded manifest and fallback resources load in the desktop suite.

No finished source artwork was supplied, so visual quality, real sprite alignment and artistic loop transitions remain to be checked after artwork is added. Multi-sheet input and furniture/library import are future extensions; this phase supports one sheet per character state. Exact duplicates are reported; approximate duplicates require visual review.

No imported PNGs are embedded in this delivery because the source folders are empty. End-to-end playback of imported PNGs in the published app, manual preview-window interaction, mixed-DPI visual quality, and VS Code debugger interaction still require acceptance checks with supplied artwork. Import/validation commands currently report the seven missing optional sources honestly and retain fallback rendering. Source processing itself is tested using temporary synthetic sheets.

See Artwork/README.md for workflow, configuration, playback semantics and recovery details. The prior gameplay report below remains historical context.

---

# Phase 2 implementation report (historical)

## Delivered

Extended the existing Phase 1 project with automatic menu dismissal; a confirmed, isolated developer reset path; sleeping/typing placeholders; editable genre-specific offline title suggestions; one active manuscript; 5,000-word goals; brief native WPF sparkles; AwaitingEditor history; unassigned writing; deferred next-book prompting; real library contents; and schema-2 gameplay persistence.

The current seven genre targets are 95,000 / 70,000 / 60,000 / 70,000 / 75,000 / 50,000 / 80,000 words for Fantasy, Science fiction, Romance, Drama, Mystery, Poetry and Adventure respectively. Ordinary goals are 5,000 words; fallback manuscript target is 70,000. Celebration state lasts at most 2,000 ms, with seven sparkles lasting 1,600 ms.

## Design and migration

Progression is independent of character presentation. Goal credit, manuscript completion and aggregate updates happen in one logical transition before any visual celebration. A single atomic gameplay document prevents split-file inconsistencies between manuscripts and statistics. Milestones save promptly; normal writing remains batched.

Legacy lifetime totals and completed sessions survive. Legacy unfinished words become unassigned; demo items do not enter the new library. The old 3,000-word setting is superseded for new manuscripts, while each new manuscript stores its own target and goal size. Old progress/library files are retained as nonauthoritative migration inputs for recovery. They are removed by factory reset.

Own-process foreground input is ignored by native input handling. The view model also blocks input and clears unfinished words around interactive dialogs. Reset disables saving before deletion, cancels pending saves and skips shutdown writes; deletion is limited to the dedicated TyperMan directory and refuses filesystem links.

Main additions: GameplayConfig, GameplayState, ManuscriptProgressionService, BookTitleGenerator, CharacterStateController, NewManuscriptViewModel, NewManuscriptWindow and ResetWindow. Models, persistence, keyboard handling, MainViewModel, App startup, settings, home, character selection, library and tests were extended. Existing native window management and publishing configuration remain in place. The old WritingProgress DTO and session test coverage remain for Phase 1 compatibility; the running app uses manuscript progression.

## Verification completed

- Release solution build: **0 warnings, 0 errors**.
- Core/model/persistence tests: **46 passed**.
- Full Windows desktop smoke run: **62 passed, 0 failed**, including those 46 tests.
- Coverage includes all genre targets, creation validation, manual title preservation, exact goal boundaries, no double credit, smaller final goals, Fantasy/Science fiction/Poetry completion, persistent editor history, unassigned totals, restart restoration, migration, dialog input suppression, reset isolation and disabled shutdown saves.
- Windows checks cover transparency, nonactivating show, native pin styles, independent topmost, clamping/cog alignment, scene switching, popup bounds, keyboard registration, menu dismissal, a pinned new-book dialog, actual library data, pause precedence and timed celebration cleanup. Library activity does not queue an old celebration.
- Both updated scene previews were rendered and inspected. Sleeping is visually distinct, the obsolete tracking label is gone, and the library shows only the active real manuscript.

## Remaining verification and limits

Physical cross-process click/wheel delivery, mixed-DPI multi-monitor movement, hot unplug, real input in third-party editors, full published-app reset/relaunch, clean-machine deployment, and long-running performance measurements have not been tested in this phase. The first-phase published mouse tests do not substitute for new Phase 2 end-to-end acceptance tests.

Factory reset was exercised only on isolated temporary test data; the user's real saves were not wiped. Interactive dialogs were instantiated and checked programmatically, rather than every control being exercised through a full physical-mouse flow.

The word estimator retains its documented approximation limits. Character artwork is a replaceable placeholder. Editor/publisher processing, achievements, letters, royalties and other later-phase systems remain unimplemented. Atomic file replacement protects committed snapshots; abrupt termination can still lose the latest uncommitted batch, and a failed disk write cannot guarantee durability.

## Output

Updated standalone executable: **`publish/win-x64/TyperMan.exe`**.

Build and test from `TyperMan.sln`; publish with `publish.ps1`. See the README for commands and the Windows acceptance checklist.

