# Sermon Notes 0.2.14 validation

- `Build.ps1 -SkipNative -Staged`: desktop compilation passes. Native camera components are unchanged.
- `SongStudioIntegration.exe --notes`: passes in real WebView2. Covers CRLF/blank-line slide splitting, offline theme/point/subpoint/body classification, empty lines, long-word wrapping and fitting, composer/tab isolation, immediate publication, actual rendered pixel changes, fonts/sizes/colors, frozen text while typing and opt-in live edits.
- Notes Previous/Next and Page Down work; editing fields suppress presentation shortcuts. The main Live toolbar controls the published Notes deck while preserving a different Preview draft.
- Independent outputs, assigned presentation panels, scene serialization, plain-text handling of pasted markup, switching to Scripture and returning to Notes, and restoring the preceding picture pass.
- Text, selected deck, styles and outline survive WebView2 reload. The composer fits 984×600, 1280×720 and 1536×864.
- `SermonLibraryTests.exe`: saved Notes text and styles survive database reopen; the existing backup includes Notes; Verse List deletion preserves Notes; invalid namespaces remain rejected.
- `SongStudioIntegration.exe --sermon-only`: existing Scripture routing, pagination, Preview/Program safety and Sermon design checks pass.
- `SongStudioIntegration.exe --live-context`: existing video continuity, ordered/native Media shortcuts, recorded exclusive sound pads, Live toolbar, background imports and saved settings pass.
- `AppUpdateTests.exe`: feed validation and update verification pass. Release package and installer checks verify payload hashes and preservation of existing user settings/Bible libraries.

The legacy BrowserTests aggregate limitations are unchanged from the 0.2.12 report.
Notes recognition is deterministic and offline; it does not infer new sermon content
or transcribe speech. Notes are Studio presentations, not generated PPTX files.
