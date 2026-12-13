# Editorial processing and Letters

Normal manuscript completion now follows `WorkInProgress → AwaitingEditor → Accepted → Published`. Completion uses the existing progression service, credits the same words and goals, hides the unfinished stack, and permits another manuscript. Accepted manuscripts remain hidden until their acceptance letters are opened. All submissions are accepted in this phase; rejection and general random correspondence are not implemented.

`EditorialConfig` centralizes the 60-hour response period, 12-hour read-letter retention and 30-second developer shortcut. Each submission stores completion, submission and response timestamps as DateTimeOffset values. Legacy waiting manuscripts derive missing deadlines from their saved submission or completion date. If neither timestamp exists, migration uses the current time once.

`EditorialService` compares persisted deadlines with an injectable clock. One `EditorialScheduler` WPF dispatcher timer schedules the next response or expiry, with a 24-hour maximum sleep before rechecking. There is no timer per book or letter. Startup, Windows resume and Letters entry also check deadlines. The scheduler stops when there is nothing scheduled and is disposed on reset/shutdown. Real sleep/resume hardware behavior still merits a manual check.

Each due manuscript receives one acceptance letter. Its stable receipt identity is retained after expiry, preventing duplicates and preserving the lifetime letters statistic. Unread letters never expire. First opening stamps the read time and expiry; subsequent openings preserve both. Expired read letters disappear without deleting their manuscripts or decrementing lifetime statistics.

`EditorialService.Open` calls the existing central `PublicationService`, then commits the read receipt and publication in the same atomic gameplay document. Publication assigns the next sequence and imported book artwork once. Existing bookshelf placement and permanent newest-first Achievements history remain authoritative. No alternate shelf-placement logic was added.

The Letters cog command closes the dropdown and toggles Letters/home. Its back arrow returns home; the existing separate cog remains available. Clicking the fixed mailbox reveals the right-hand scrollable subjects list. Opening a subject displays a scrollable reading panel over the mailbox. Unread subjects sort newest-first, followed by read subjects oldest-read-first. Read subjects are gray; selection survives reordering, and expiry closes a selected letter. Tracking and progression continue while this scene is visible, while hidden home sprite playback remains suspended.

Mailbox assets and UTF-8 template locations are documented in [Artwork/Letters/README.md](Artwork/Letters/README.md). No final mailbox PNGs are present, so cached WPF fallback drawings are used. Imported resources are embedded; runtime does not require the repository, source images, templates or importer.

## Developer workflow

1. Create a manuscript.
2. Choose **Test: Complete manuscript and send to editor**. It completes through the existing bulk operation, saves the ordinary deadline and triggers at most one celebration.
3. Choose **Test: Editor response in 30 seconds**. It shortens only the latest waiting submission's deadline, never extends a shorter wait, and preserves genuine completion/submission dates.
4. Wait 30 seconds, then open **Letters** and click the mailbox.
5. Open the acceptance letter to publish the book. Verify its Library slot and permanent Achievements entry.

Both new controls are grouped with the temporary developer buttons, close the menu and disable when there is no eligible manuscript. **Complete book** still bypasses the editor for direct bookshelf testing.

Wipe all saved data disposes the editorial scheduler and removes the persistent inbox, deadline, receipt and publication data with the rest of the dedicated player-data directory. Existing shutdown guards prevent deleted saves from being recreated. Source and embedded artwork remain intact.

## Verification

Release build: zero warnings or errors. Full suite including WPF desktop smoke: **165 passed, 0 failed**. Tests use isolated temporary saves and injectable time; they cover multiple submissions, exact deadlines, legacy migration, offline restart, receipt deduplication, unread retention, read expiry, inbox ordering, accelerated deadlines, content snapshots, publication/read atomicity, publication idempotence, scene navigation, live Achievements updates, reset, mailbox importing and real dispatcher scheduling. Existing gameplay, character, artwork, library and publication tests remain included.

The desktop run rendered the reading scene to `.tools/previews/letters.png`. It also exposed and fixed a stray `>` in existing Achievements XAML that prevented the widget loading; the current Achievements layout was retained. Manual clean-machine deployment, physical sleep/resume and mixed-monitor DPI checks remain outside this automated run.
