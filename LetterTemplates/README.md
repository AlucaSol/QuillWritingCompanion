# Offline correspondence templates

`LetterTemplates/` is the sole source of letter text. The former empty `Artwork/Letters/Templates/` scaffold is retired. No useful text was present there to migrate; existing saved letters retain their original text.

The collection contains **1,200 UTF-8 .txt files**, six alternatives (`001.txt` through `006.txt`) in each component folder:

- `EditorialAcceptance/{Subjects,Greetings,MainParagraphs,Names}/`: 24 files.
- `EditorialAcceptance/GenreSignOffs/{genre}/`: 42 files across seven genres.
- `FanMail/{genre}/{style}/{component}/`: 882 files across 21 styles and seven components.
- `Unusual/{category}/{component}/`: 252 files across six categories and seven components.

| Genre | Styles |
| --- | --- |
| Fantasy | MedievalCorrespondent, MysticalEnthusiast, WhimsicalStoryteller |
| ScienceFiction | EccentricScientist, FuturisticSlang, RoboticCorrespondent |
| Romance | HopelessRomantic, SentimentalReader, CharmingAdmirer |
| Drama | PhilosophicalReader, TheatricalEnthusiast, EmotionalCorrespondent |
| Mystery | AmateurDetective, CrypticCorrespondent, AnalyticalReader |
| Poetry | ArchaicEnglish, RhymingVerse, LiteraryProse |
| Adventure | RuggedExplorer, ExcitableAdventurer, TravellingStoryteller |

A category selects the gameplay purpose. A book's genre selects its available styles. One style supplies every part of a fan letter; styles never mix within a letter.

## Components

- **Subjects**: short inbox subject.
- **Greetings**: salutation, normally ending in a comma.
- **Openings**: establish encountering or reading the associated book.
- **MainParagraphs**: appreciation, fictional reading experience or gentle humour.
- **Closings**: encouragement or interest in future writing.
- **SignOffs**: short farewell.
- **Names**: fictional sender, without a farewell.

Editorial mail uses Subjects, Greetings, MainParagraphs, the matching GenreSignOffs folder, and Names. Each editorial main paragraph must independently say the editor enjoyed the manuscript, accepted it, and enclosed the author's copy. Opening the letter claims that copy through the existing publication operation; no additional inventory exists.

Keep parts self-contained. Do not depend on another randomly chosen paragraph, claim knowledge of actual manuscript content, or mention private user information. Blank lines separate body components. Intentional line breaks are preserved: rhyming paragraphs should be complete couplets or stanzas, never individual lines needing another random component to rhyme.

## Editing and probabilities

Add any UTF-8 `.txt` file to an existing component folder and import again. Filenames determine neither weight nor meaning. Each unique component has equal probability within its folder. Duplicate text within a folder is reported and deduplicated. Extra alternatives do not require code changes.

To add a style, create all seven component folders under `FanMail/{genre}/{NewStyle}` and add a weight to the corresponding genre in `letter-config.json`. Configuration maps styles directly to numeric weights, for example:

```json
"ScienceFiction": {
  "EccentricScientist": 1,
  "FuturisticSlang": 1,
  "RoboticCorrespondent": 1
}
```

Equal weights give equal probabilities. A weight of 2 is twice as likely as 1; zero disables a style. Negative/non-finite weights and invalid global limits fail validation. Incomplete styles are reported and excluded as whole styles. Missing editorial components select the complete built-in emergency acceptance message. A genre with no usable styles cannot generate fan mail; usable displayed books remain eligible.

`fanMailIntervalHours` (18), `maximumFanMailLetters` (3 unread fan/unusual letters combined), and `unusualProbability` (0.1) in this same configuration are the authoritative correspondence settings. Ordinary probability is `1 - unusualProbability`. The generated catalogue carries them to runtime. Runtime never scans these folders or makes network requests.

Unusual categories are `TimeTraveller`, `WoodlandLibrarian`, `AspiringMushroomAuthor`, `MysteriousLiterarySociety`, `AccidentalReader`, and `SnailCorrespondent`. Each uses all seven components above. One category is chosen first and supplies the entire letter; unrelated voices never mix. Add complete category folders to extend the pool. Unusual letters are decorative and use an eligible visible book for personalisation.

## Placeholders

Supported tokens: `{BookTitle}`, `{Genre}`, `{WordCount}`, `{TotalBooksPublished}`, `{TotalWordsWritten}`, `{DaysSinceFirstLaunch}`, `{SenderName}`, `{Date}`.

Values come from the associated book and current saved gameplay state. Genre names are readable, counts have thousands separators, and dates use dd/MM/yyyy. Names are chosen before substitution. Titles are inserted as plain text in a single pass; braces or markup inside a user's title are not evaluated. Unsupported template tokens are reported during import. Prefer literal names in Names files.

One previous main paragraph per template pool is saved to avoid immediately repeating it when alternatives exist. There is no lifetime uniqueness requirement. Final subject, body, sender, book title, genre and style are saved once per letter; later template edits do not rewrite old mail.

## Import and publish

Use **Terminal → Run Task → TyperMan: Import Artwork** in VS Code. Letter processing is part of this existing task. **TyperMan: Validate Artwork** checks templates and weights as well as images. Read warnings in the terminal or `.artwork-cache/import-report.json` / `validation-report.json`.

The importer produces `src/TyperMan/Assets/Generated/Letters/catalogue.json`. Only this processed catalogue is embedded, not duplicate raw text files. Invalid global configuration fails the transaction and preserves the previous generated resources. Missing or malformed individual pools produce warnings and safe exclusions/fallbacks. Unchanged catalogues are skipped.

Direct terminal import from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\artwork.ps1 -Mode Import
```

Then use **TyperMan: Import Artwork and Run** for development, or rebuild the standalone executable:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\publish.ps1
```

Run `publish/win-x64/TyperMan.exe`. It contains the catalogue and artwork and needs neither the source folders nor a separate .NET installation.

## Arrivals and capacity

The first publication starts an 18-hour wait. Persisted deadlines share the existing editorial/expiry scheduler, including startup and resume checks. Each arrival chooses equally among the published books occupying the current authoritative bookshelf slots, then chooses a weighted style of that book's genre. Older replaced books remain in Achievements but do not receive new fan mail.

Offline catch-up generates only enough letters to fill available capacity, in at most three iterations with the default configuration. Only unread fan/unusual mail counts towards capacity. Full capacity clears the deadline and discards missed opportunities. Reading a letter in a full inbox immediately frees a slot and starts a fresh 18-hour wait. Reading more letters or expiring them does not restart an existing wait. Legacy saves without a fan deadline use the earliest currently eligible displayed book's publication timestamp for initial catch-up.

Each eligible arrival has a 10% chance of unusual correspondence instead of ordinary fan mail. Only one unread unusual letter may exist. If one already exists, arrivals are ordinary; read unusual letters do not block new ones. Consequently, catch-up can deliver at most one unusual letter. The mailbox opens for any unread letter, including editorial mail, and closes when only read letters remain. The closed mailbox still opens the retained inbox.

Editorial letters do not count towards the limit. Fan mail is decorative and never publishes books or credits words. All genuinely received letters increment the same lifetime counter once. Read letters expire 12 hours after first opening; unread letters do not expire. Wipe resets correspondence and scheduling with player data, preserving templates, configuration, catalogue and images.

## Developer controls

**Test: Receive unusual letter** bypasses the probability and deadline, using normal generation and receipt. It disables without an eligible published book, when three unread fan/unusual letters exist, or when an unread unusual letter exists. It saves, updates the lifetime counter, resets the next eligible wait, and closes the cog menu. The previous fan/editorial/completion shortcuts remain absent from the menu.

The adjacent **Test: Quill's thoughts** and **Test: Welcome back** controls use the shared speech service. See [Dialogue/README.md](../Dialogue/README.md).
