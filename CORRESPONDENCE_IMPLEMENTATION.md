# Procedural correspondence implementation

Completed the offline correspondence extension using C#/.NET 10 and the existing WPF inbox, persistence and scheduler.

- `LetterTemplates/` contains 948 populated UTF-8 components: 882 fan components across seven genres and 21 styles, plus 66 editorial components. The former empty template scaffold was retired. See [the template guide](LetterTemplates/README.md) for the full genre/style table and editing contract.
- `LetterContentService` chooses one weighted style, assembles its components, substitutes known tokens once, preserves line breaks and records a complete letter snapshot. One previous main paragraph per pool provides bounded anti-repetition. Book selection and content randomness can be controlled in tests.
- Editorial mail uses professional acceptance paragraphs and matching genre sign-offs. Every paragraph includes enjoyment, acceptance and the enclosed author's copy. Missing editorial components use a complete built-in fallback. Opening still invokes central publication exactly once; fan mail is decorative.
- Fan mail uses currently displayed published books from `PublicationCatalog.Visible`, with equal book probability and configurable style weights. Replaced books stay in Achievements and existing letters remain readable.
- Persisted fan deadlines join the existing editorial/expiry scheduler. The first publication begins an 18-hour wait. Catch-up is bounded by available capacity; three retained fan letters suspend arrivals. Expiry frees capacity and starts a fresh wait, without a backlog. Editorial letters are unlimited by this cap.
- Each receipt, its counter increment, anti-repetition state and scheduling update are saved in one atomic gameplay document. Reset removes that player data without touching content resources.
- The existing artwork import/validation tasks now process letter components and configuration into `Assets/Generated/Letters/catalogue.json`. Raw templates are not duplicated inside the executable. Missing/incomplete pools produce warnings and exclusions; invalid global settings preserve the previous generated resources. Runtime performs no source scans or network operations.
- The new developer buttons are **Test: Receive fan mail**, **Test: Fan mail in 30 seconds**, and **Test: Expire read letters**. The first two respect displayed-book eligibility and capacity. All close the menu and use ordinary services.

Verification: Release builds have no warnings/errors. The complete automated suite passes **175 tests**, including WPF desktop smoke, existing gameplay/artwork/publication tests, component counts, all genres, placeholders and title safety, poetry line breaks, style weights, anti-repetition, malformed templates, offline catch-up, capacity, deadline shortening, persistence, expiry, publication separation and developer commands. Tests use temporary saves; no live player data was altered.

The standalone output is `publish/win-x64/TyperMan.exe`. After changing source templates, run **TyperMan: Import Artwork**, then rebuild/publish. **TyperMan: Import Artwork and Run** updates the development executable.

Known scope: generation uses prewritten modular text and knows no actual manuscript contents. Some repetition is intentional. New correspondence categories beyond editorial acceptance and fan mail are not enabled. Physical sleep/resume, prolonged battery measurements and clean-machine installation remain manual checks; the existing resume handler and self-contained publishing configuration are retained.

Final publish succeeded. NuGet emitted NU1900 warnings because its online vulnerability-data service was unreachable in this environment; this did not prevent producing the self-contained executable. No runtime network dependency was added.
