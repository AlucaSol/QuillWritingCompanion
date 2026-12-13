# User friendly Quill page found here:
[https://aluca.neocities.org/proj/quill.html](Quill Homepage)

# Technical documentation — Phase 3A

Phase 3A adds offline artwork import and embedded sprite playback without changing the manuscript gameplay below. Start with [Artwork/README.md](Artwork/README.md) for the VS Code tasks and configuration reference, and [SPRITE_SPEC.md](SPRITE_SPEC.md) for the external artwork-generation contract. Add PNG sheets only under Artwork/Character; then run **TyperMan: Import Artwork** and rebuild. The supplied Typing sheet is imported as two poses that alternate on recognised writing inputs. All supplied states use their embedded imported artwork; optional missing states retain fallbacks. See [ANIMATION_STATE_MACHINE.md](ANIMATION_STATE_MACHINE.md) for automatic behaviour and configuration.

A small Windows 11 writing companion built with C#, .NET 10 and WPF. Write alongside a mushroom, finish writing goals, and gradually complete manuscripts.

## Run

Double-click **`publish\win-x64\Quill-Writing-Companion-Vxxx.exe`**. No developer tools or separately installed .NET runtime are required. Tracking remains subject to the first-launch privacy notice; it is never enabled without consent.

On the first Phase 2 launch, choose a suggested book title or enter your own, select one of seven genres, and click **Begin writing**. **Not now** leaves the app in unassigned-writing mode. The cog provides **New book** whenever no manuscript is active.

Drag the scene to move it. Always on top and Pin are independent. Pin makes the visual scene click-through while leaving the cog and its menu interactive. Every menu selection dismisses the menu. Unpin to use bookshelf tooltips and the back arrow. The Library menu option works in either pin state.

Pause tracking to stop keyboard monitoring and show a sleeping mushroom. Resume continues existing progress. The former tracking-status label has been removed; privacy controls remain in the menu.

## Writing loop

Ordinary goals require **5,000 estimated words**. The bar shows the current goal, not the whole book. Completing a goal immediately credits its words to the manuscript, resets the goal counter, and triggers a short sparkle effect. Words entered during that effect count normally.

| Genre | Manuscript target |
| --- | ---: |
| Fantasy | 95,000 |
| Science fiction | 70,000 |
| Romance | 60,000 |
| Drama | 70,000 |
| Mystery | 75,000 |
| Poetry | 50,000 |
| Adventure | 80,000 |

Targets and goal sizes are copied into each new manuscript. Later balancing changes therefore affect new books only. A non-divisible target receives a smaller final goal.

A completed book is saved as **AwaitingEditor**, removed from the shelf, and retained in history. An editorial acceptance arrives after 60 hours; opening it publishes the book. Continued writing contributes to unassigned and lifetime totals, with no goal bar or celebrations. These words never transfer to the next book.

The next cog click after completing a manuscript opens **A new book**. Cancelling consumes this automatic prompt, so subsequent cog clicks open normal settings. New book remains available. Restarting with an active book restores it without a creation dialog; restarting after completion waits for a cog click.

The library shows real manuscripts only. Its top-shelf tooltip includes completed-goal words plus the unfinished goal. Neat paper stacks and published-book visuals remain available for future states; no sample books are generated.

## Development

Requires Windows and the .NET 10 SDK:

```powershell
dotnet build TyperMan.sln -c Release
dotnet run --project src/TyperMan -c Release
dotnet run --project tests/TyperMan.Tests -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1 -DesktopSmoke
powershell -NoProfile -ExecutionPolicy Bypass -File .\publish.ps1
```

The scripts prefer this workspace's local SDK at `.tools/dotnet/dotnet.exe` when available. For direct commands, use that executable if the system PATH contains only a runtime. No third-party NuGet packages are required. Tests use a dependency-free executable with named assertions and a nonzero failure exit code, rather than `dotnet test`.

Desktop smoke tests open temporary WPF windows, briefly register/unregister keyboard input, and test reset only in a temporary directory. Previews render the application's own visuals into `.tools/previews`; they do not capture the desktop.

Publishing produces one self-contained Windows x64 GUI executable with embedded assets and native libraries, no console, no trimming, and no external debug symbols. Microsoft runtime packs may be downloaded during publishing. Native libraries may extract to .NET's normal per-user cache. No installer or signing configuration is included.

## Configuration and architecture

- **GameplayConfig.cs** centralizes the 5,000-word goal, 70,000-word fallback manuscript target, genre targets, 2,000 ms celebration limit, 1,600 ms particle lifetime, and seven particles.
- **ManuscriptProgressionService** owns creation, completed-goal credit, completion, and unassigned writing. It has no visual or animation dependency.
- **GameplayState** holds statistics and all manuscripts in a single versioned document. The active slot is an identifier; effective progress, current target, and gameplay mode are derived.
- **WordCountingService / KeyboardActivityService** retain the anonymous-input architecture. Raw Input classifies transient virtual keys and sends only abstract categories onward. Own-process foreground input is excluded; dialog boundaries also clear pending counting state.
- **CharacterAnimationStateMachine** owns all seven states, with central settings in CharacterAnimationConfig.cs. CharacterStateController serializes events through the WPF dispatcher and schedules one transition deadline using a monotonic clock. HomeView owns sprite and particle playback; hidden scenes suspend rendering without stopping logical progression. Library goals do not queue later effects.
- **NewManuscriptViewModel / BookTitleGenerator** handle editable suggestions, genre selection and offline word-list/template title generation.
- **MainViewModel** connects services, commands and batched saving. The library observes state but does not modify progression.
- **WindowManagementService** retains separate visual and cog native windows, monitor-aware positioning, native click-through, nonactivating behavior, and synchronized topmost state.

The existing vector character remains the fallback until external artwork is imported. Place replacement sheets in `Artwork/Character/{State}/sheet.png` and use the artwork tasks; do not copy individual frames into runtime folders. The manifest-driven player supports Loop, PingPong, Once and HoldLastFrame, smooth scaling, frozen cached images and suspension while Library is visible. No new typing-speed or inactivity rules were added.

## Saves and migration

Data lives in **`%LOCALAPPDATA%\TyperMan\`**:

- `settings.json`: window, pin, topmost, and tracking consent/preferences.
- `gameplay.json`: schema version 2, all manuscripts, active identifier, lifetime statistics, current/lifetime unassigned words, first-launch state, and pending creation prompt.

Manuscripts and their associated statistics are atomically replaced together in `gameplay.json`. Ordinary changes are batched at up to 15-second intervals. Creation, goals, completion and prompt changes save promptly. Normal exit flushes dirty state. A forced termination can lose unsaved ordinary words.

On upgrade, the old `progress.json` supplies lifetime words and completed-session totals. Unfinished legacy session words become current unassigned words; legacy lifetime words are also classified as lifetime unassigned writing. Demonstration manuscripts are filtered out. Compatible settings survive, and the old 3,000-word default cannot override new book settings. Legacy files are left on disk for recovery but are no longer authoritative once `gameplay.json` exists. No old words are silently assigned to a new book.

Missing or malformed JSON falls back to safe defaults. Existing manuscript targets are preserved. Read/write failures are reported in the settings menu. Files are local, with no cloud save or telemetry.

## Developer reset

The temporary personality controls above **Wipe all saved data** are **Test: Receive unusual letter**, **Test: Quill's thoughts**, and **Test: Welcome back**. They use the normal receipt/speech services and close the menu. The unusual-letter button respects unread capacity and requires a visible published book. Speech tests return to home and respect the shared cooldown. The previous animation, near-goal, editorial and Complete book buttons remain removed from the menu.

These controls are grouped as `PersonalityTests` in SettingsWindow and in MainViewModel's developer-testing region for removal before release.

**Wipe all saved data** is the last menu button. Its confirmation offers **Cancel** and **Wipe data and exit**.

Reset blocks new counting/saving, stops tracking and visual timers, cancels the save timer, and deletes only the dedicated TyperMan data directory. Saves run synchronously on the UI dispatcher, so there is no concurrent writer to wait for. Shutdown skips persistence after reset. Path checks refuse unrelated directory names, out-of-root entries and filesystem links. Deletion failures are reported honestly; the app then exits without saving, and some files may remain.

This intentionally destructive developer feature removes settings, history, consent, statistics, and temporary/backup files in that directory. The executable and unrelated files are untouched. A successful reset returns the next launch to privacy consent and manuscript creation.

## Privacy and known limits

Tracking is system-wide and cannot reliably distinguish passwords, everyday computer use and manuscript writing. Pause whenever needed. The app retains no typed text, key history, per-keystroke timestamps, clipboard contents, documents, titles of other windows, screenshots or telemetry.

A Space after one or more qualifying inputs counts one word. Backspace reduces only the anonymous pending count. Releases and common Ctrl/Alt/Windows shortcuts are ignored; Shift writing is allowed. Paste, dictation, complex composition, autocomplete, edits to earlier words and Enter-only boundaries are not accurately represented. Holding a key can increase the pending input count, but repeated spaces cannot create extra words. Unfinished words are cleared on pause and dialog transitions.

There is no input polling or permanent rendering loop. Automatic sprites advance at their configured frame deadlines; the three typing states advance only on writing inputs. Pausing stops tracking immediately and forces Sleeping after any active two-second celebration finishes. Manuscript progress never depends on animation completion.

## Verification still needed

The automated Windows suite checks native styles, focus on show, clamping, pinned-dialog interactivity, menu dismissal commands, progression, persistence, reset isolation and timed effect cleanup. Before distribution, perform hands-on checks of:

- Click and wheel pass-through to another application, outside-click menu dismissal, mixed-DPI monitor movement and monitor unplugging.
- Real writing in Word, Scrivener and browser editors, including pausing mid-word and typing during celebrations.
- Full published-app first launch, creation/cancellation, reset confirmation and relaunch using a disposable test profile.
- Clean Windows 11 deployment without .NET installed, prolonged battery/CPU behavior and all display scaling levels.

See [IMPLEMENTATION.md](IMPLEMENTATION.md) for the current build and test report.


## Library artwork and placement

The supplied transparent bookshelf now displays the active paper manuscript beside the lamp and published books in 12 fixed circular slots (bottom row first). AwaitingEditor manuscripts stay hidden. Older publications remain saved when a newer book replaces their visible slot. See [Artwork/Library/README.md](Artwork/Library/README.md) for coordinates, optional replacement assets and the isolated **TyperMan: Preview Library** task. The preview never touches real game data.

## Complete book developer shortcut

Published tooltips show title, genre and total words. Dates and older replaced books remain saved. The previous **Complete book** testing button is no longer in the menu. See [PUBLICATION_IMPLEMENTATION.md](PUBLICATION_IMPLEMENTATION.md) for the original implementation history.

## Achievements

The Achievements cog command toggles the book scene; its back arrow returns home. It shows the saved start date, lifetime words and all published titles newest-first, including books replaced on the bookshelf. Scroll the pages to read longer content. Older saves without a recorded start date initialize it once on the first launch of this version. See [ACHIEVEMENTS_IMPLEMENTATION.md](ACHIEVEMENTS_IMPLEMENTATION.md).

## Editorial processing and Letters

Completed manuscripts wait 60 real-world hours for an editor, including while TyperMan is closed. An acceptance letter then arrives; opening it publishes the book. Open **Letters** from the cog, click the mailbox, and select a subject. Read letters remain for 12 hours after first opening; unread letters stay indefinitely. Achievements retains lifetime letters and the complete publication history.

See [EDITORIAL_IMPLEMENTATION.md](EDITORIAL_IMPLEMENTATION.md) for the original workflow and test report, and [Artwork/Letters/README.md](Artwork/Letters/README.md) for mailbox artwork. The old editorial testing buttons are no longer exposed in the menu.

## Procedural correspondence

Editorial letters use personalised modular text and genre-specific sign-offs. Published books currently displayed on the bookshelf can receive correspondence every 18 hours: 90% ordinary fan mail and 10% unusual letters. Up to three unread fan/unusual letters count towards capacity, including at most one unread unusual letter. Reading immediately frees a slot and starts a fresh wait if the inbox was full; it never restarts an existing wait. Editorial letters are exempt. Read letters remain available for 12 hours, and the closed mailbox still opens their inbox.

All letter text is composed locally from 1,200 editable components, including 252 unusual components across six consistent voices. Completed letters are saved unchanged. See [LetterTemplates/README.md](LetterTemplates/README.md) for editing/import instructions.

## Quill's personality

Click Quill to see a short thought matching his current animation, without changing animation or gameplay. Dragging and click-through suppress click dialogue. Responses have a five-second cooldown, remain visible for four seconds and fade over 300 ms.

After at least one day away, Quill can greet you once on the home scene. The highest applicable absence threshold is used; first launches and legacy saves without a previous timestamp show no greeting. Welcome messages wait for modal dialogs and other scenes, and work while pinned. Last-seen UTC updates with normal saves and exit.

The 72 editable responses live in `Dialogue/` and are included by the existing artwork import tasks. Both letter and dialogue catalogues are embedded in the standalone executable; normal launches never run an importer or scan source folders. See [Dialogue/README.md](Dialogue/README.md) and [PERSONALITY_IMPLEMENTATION.md](PERSONALITY_IMPLEMENTATION.md).