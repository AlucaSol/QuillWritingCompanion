# Automatic character animation

Configuration: `src/TyperMan.Core/CharacterAnimationConfig.cs`. All transition delays, playback speeds, word thresholds and random probabilities live here. Probability groups must total 100%. Sleeping preserves manifest timing. Resting defaults to 0.75 FPS (1333 ms per frame); setting its frame-duration override to null restores manifest timing. Rebuild/publish after configuration changes; artwork need not be reimported.

| State | Playback | Automatic transitions |
|---|---|---|
| Idle | 2 FPS loop | Writing input -> Typing. Every 20 seconds: 50% Idle, 30% Resting, 20% Sleeping. |
| Typing | One frame per writing input | 1.5 seconds inactive -> Idle; 120 uninterrupted seconds -> SpeedTyping. |
| SpeedTyping | One frame per writing input | 3 seconds inactive -> Typing with a fresh 1.5-second inactivity period. |
| Resting | 0.75 FPS | Writing input -> Typing. Every 20 seconds: 50% Resting, 50% Idle. |
| Sleeping | Imported playback | Natural sleep has no decision deadline; writing input -> SleepingTyping. Paused tracking prevents waking. |
| SleepingTyping | One frame per writing input | 1.5 seconds inactive -> Sleeping; 15 completed estimated words in this uninterrupted state -> Typing. |
| Celebration | 2 FPS; hold final pose | After 2 seconds restore the previous state with fresh timers/counters, or forced Sleeping when tracking is disabled. |

`CharacterAnimationStateMachine` is independent of WPF, images and saved data. It uses injectable monotonic time and randomness. `CharacterStateController` serializes events on the UI dispatcher and schedules one relevant transition deadline. No polling loop or per-state timer collection is used. The player continues reusing decoded embedded frames.

Every actual state entry clears the previous timing references and temporary drowsy word count, and resets sprite playback. Same-state random decisions only renew the decision interval. Activity received at the inactivity boundary refreshes the latest timestamp before a pending deadline is evaluated. Old callbacks check the current deadline rather than applying a captured transition.

Priority is disposal, active Celebration, disabled tracking, new goal completion, manual state entry and automatic transitions. Celebration ignores ordinary transitions and duplicate goal notifications. Manual selections during it are ignored without queuing. Pause stops keyboard tracking immediately without cutting the celebration short. Shutdown and reset still dispose timers immediately.

Developer Sleeping, Resting and Idle commands invoke the same state-entry function as gameplay, resetting timers, counters and frames even on same-state entry. Automatic transitions continue immediately. With tracking disabled, commands retain forced Sleeping. No persistent or transient override mechanism remains; animation state counters are never saved.

The existing word service supplies completed words; gameplay receives those words first so goal completion takes priority over drowsy wake-up. All writing during celebration still counts normally. Hidden Library views suspend sprite advancement and effects, but logical deadlines and gameplay continue. Returning home displays the current state without replaying an old sparkle effect.

Tests use synthetic time and controlled random values for all transition boundaries, continuous typing resets, 12-then-5 drowsy word resets, priority, disposal and restoration of every prior state. The existing WPF desktop, gameplay, persistence and artwork tests remain included.

Timing is subject to normal WPF dispatcher scheduling: a blocked UI thread can delay a deadline callback. No hard real-time timing guarantee or additional background loop is introduced. Mixed-DPI monitor behaviour, extended battery use and clean-machine deployment still need hands-on acceptance testing.

