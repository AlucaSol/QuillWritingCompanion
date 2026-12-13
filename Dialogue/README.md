# Quill's dialogue

These are development text resources. Normal gameplay reads only the embedded generated catalogue, never this directory.

- `Thoughts/{Idle,Typing,SpeedTyping,Sleeping,SleepingTyping,Resting,Celebration}/`
- `WelcomeBack/{OneDay,ThreeDays,OneWeek,OneMonth,SixMonths}/`

Each folder starts with six UTF-8 files, `001.txt` through `006.txt`, containing one short response each: 72 responses total. Add more `.txt` files to an existing collection without changing C#. Keep responses brief enough for the small speech bubble, preferably under 90 characters. Import rejects empty/invalid UTF-8 files and text longer than 240 characters. Duplicate responses are reported and deduplicated; missing collections are reported and safely unavailable.

Keep welcome messages warm and free of guilt. Dialogue is plain text, with no placeholders or network generation. A thought selects the current existing character state; it never changes that state or gameplay. Immediate repetition within a collection is avoided where possible.

Use **Terminal → Run Task → TyperMan: Import Artwork** after editing. **TyperMan: Validate Artwork** checks dialogue without replacing generated resources. The same C# utility processes artwork, letters and dialogue transactionally. Terminal equivalent:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\artwork.ps1 -Mode Import
```

Rebuild/run with **TyperMan: Import Artwork and Run**, or publish with `powershell -NoProfile -ExecutionPolicy Bypass -File .\publish.ps1`. The final executable embeds `Assets/Generated/Dialogue/catalogue.json`; no text directory or installed runtime is needed.

Timing defaults live in `SpeechConfig`: five-second response cooldown, four seconds visible, 300 ms fade and 1.5-second welcome delay. Welcome thresholds are 1, 3, 7, 30 and 180 elapsed UTC days; only the highest applies. First/legacy launches without a last-seen timestamp have no greeting. Last seen updates through ordinary saves and normal exit, without additional periodic disk writes.

Thoughts require a completed click on Quill, rather than furniture or surrounding controls. Dragging and click-through suppress click responses. Welcome messages may appear while pinned, but only on the home scene after modal dialogs close. Leaving home dismisses a visible bubble. No messages overlap or queue.

Temporary cog controls: **Test: Quill's thoughts** and **Test: Welcome back** return to home and use the normal shared service and cooldown. The welcome test randomly selects an absence category without changing the saved timestamp or correspondence deadlines. These controls and **Test: Receive unusual letter** are grouped in `SettingsWindow.xaml` as `PersonalityTests` for removal before release.
