# Correspondence and personality

The existing editorial scheduler now limits only unread fan/unusual correspondence. Reading a letter frees capacity immediately. A previously full inbox starts a fresh 18-hour wait, while subsequent reads preserve the running deadline. Read letters retain their original 12-hour expiry; unread letters never expire. Editorial mail remains exempt. The mailbox uses unread status for its artwork and retained content for its inbox, so a closed mailbox can still contain readable grey subjects.

`Unusual` is a decorative letter type using the same modular composer, receipt counter, persistence transaction and expiry logic. `LetterTemplates/letter-config.json` sets its 10% probability. One unread unusual letter is allowed within the combined three-letter limit; offline catch-up therefore cannot produce multiple unusual letters. The six new categories contain 252 meaningful UTF-8 component files. Selection stays within one category and uses a published book from the visible shelf. Contents persist as immutable received snapshots.

`SpeechBubbleService` owns dialogue selection, non-repetition, eligibility, cooldown and welcome decisions, with an injectable clock. `SpeechBubblePresenter` owns the single WPF overlay's fade and one deferred welcome timer; no speech timer runs with no pending welcome or visible bubble. `HomeView` anchors the overlay above Quill inside the unchanged scene bounds. Thoughts use completed character clicks and a drag threshold; alpha/character-region checks exclude furniture and transparent padding. Pin blocks click thoughts; the existing independent cog window remains interactive.

`GameplayState.LastSeenUtc` is additive and optional for old saves. MainViewModel captures the previous timestamp before initialising it, updates it during existing saves and normal exit, and never adds periodic writes just for this field. A first/legacy launch cannot falsely infer an absence. Welcome messages wait 1.5 seconds after home is available, choose only the highest applicable threshold and appear once per launch. Dialogs and other scenes defer them. Both speech features leave animation, typing and progression untouched.

The 72 dialogue files compile into `Assets/Generated/Dialogue/catalogue.json` through the existing C# importer. Validation reports missing collections and rejects invalid/empty/oversized text. Incremental imports skip unchanged catalogues; failed imports preserve generated output. Normal gameplay loads the embedded catalogue once and requires no source text directory, network, Python or installed runtime.

Only the three requested temporary personality controls were added to the cog. Their XAML is grouped under `PersonalityTests`; command wiring remains in the developer-testing region. No earlier testing/completion controls were restored.

## Verification

- Full regression suite including WPF desktop smoke: **192 passed, 0 failed**.
- Clock-driven checks cover capacity release, unchanged running deadlines, unusual probability boundaries, one unusual per catch-up, receipt persistence, read expiry, all absence thresholds, first/legacy launch, cooldown, ignored clicks, non-repetition, deferral and reset.
- Desktop checks cover the closed mailbox with grey retained mail, unusual receipt command/save, bubble bounds and layout stability, pin suppression, four-second display/fade, modal/scene deferral and welcome while pinned. Existing keyboard, publication, sprite, navigation and click-through checks also pass.
- The importer validates all artwork, letter templates and dialogue. Its existing missing `Artwork/Library/Manuscript.png` warning retains the prior fallback; no character artwork was changed.
- Debug build succeeds. NuGet's vulnerability lookup reports NU1900 because its online feed is unavailable; this does not prevent compilation or the tests.
- Self-contained single-file Release publish succeeds: `publish/win-x64/TyperMan.exe`, with both generated text catalogues embedded alongside the existing artwork.

Tests use isolated temporary saves; the player's real save directory is untouched. Native pointer feel and multi-monitor placement remain sensible manual checks on the intended desktop. The automated tests exercise the click/drag classifier and WPF character hit regions, rather than driving the user's mouse.
