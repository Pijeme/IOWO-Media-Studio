# Sermon Mode — operator test guide

This guide describes the integrated desktop build, not a list of future phases.
Use the desktop **IOWO Media Studio** shortcut after restarting the application.

## Notes: type a sermon into slides

Open **Sermon → Notes** to type or paste notes as the preacher speaks. A blank
line (Enter twice) starts a new slide. Slides build immediately in Preview and
the notes save locally in the Sermon database. Create, rename, search, duplicate
or delete saved notes from the library. An unrenamed deck uses its detected theme
as its title.

Recognition works offline from the outline structure and pasted Markdown. A short
opening heading, `#`, or `Theme:` / `Title:` becomes the theme. `1.`, `II.`,
`Main point:` and `##` identify main points; lower-level numbering, indentation,
bullets after a main point, `a)` and `###` identify subpoints. Formatting markers
such as `#`, `**bold**`, `*italic*` and `---` dividers are stripped from display
while preserving inline bold/italic emphasis. Other lines remain body text.

```text
Theme: Living by faith

1. Trust God
  - Pray each day
  - Listen to His Word

2. Put faith into action
Take the next faithful step.
```

Click a slide thumbnail or **Show live** to publish it immediately. Previous/Next
or Page Up/Page Down advances the Notes deck. Typing in an editing field suspends
shortcuts. Merely opening Notes or typing prepares Preview. Turn on **Update the
on-air slide while typing** if live text editing is wanted.

Notes use your existing **Cameras**, **Scenes**, and **Backgrounds** panel just
like Song Lyrics (defaulting to plain black when no Camera, Scene, or Background
is active). Paste directly from Microsoft Word or ChatGPT to keep bold, italic,
underline, font styles, colors and highlights while hiding raw `#` and `**` signs
inside **Write Notes**. **Text style…** sets the font (from all installed Windows
and Office fonts), heading/main-point/subpoint/body sizes, colors, bold, italic,
alignment, backdrop dim %, text outline, text shadow, spacing and margins, and
includes **Clear pasted formatting** and **Use for new notes**.

The main Live toolbar also offers Notes navigation, Clear and Text style. Its
controls follow the published sermon while another draft is prepared. **Clear**
restores the previous picture, or clears just the assigned presentation panel.
An existing scene's PowerPoint/presentation panel can show Notes while retaining
the other layers. Facebook and Second Screen keep their selected output targets.
Bible passages and **Return to slide** also work with Notes slides.

Verify local text, styles and selection after restarting Studio, and include Notes
when checking the existing Sermon database backup. Notes need no Office PowerPoint
installation. They are presented directly by Studio.

## Bible presentation

1. Open **Sermon → Bible**. Select NIV, Cebuano (CEBOCB), or Tagalog (TCB).
2. Click **Old Testament / New Testament**, a colored book, a chapter, then a verse.
3. The verse appears immediately on the selected output. **Take Live changes visual compositions only.**
4. Use **From / To → Show range**, or search a reference such as John 3:16–18,
   Matthew 5:1, 3, 7; Psalm 23; or 1 Kings 19:5–20:2.
5. Keyword search works offline. Click a result to display it. Invalid references leave Program unchanged.
6. Page arrows advance long passages without omitting text. Verse arrows navigate actual database rows, including book boundaries. Chapter arrows browse the next/previous chapter without changing the live passage.
7. Clear removes Scripture while retaining the camera, slide or background.

While showing standalone PowerPoint, clicking a verse or Verse List entry uses
the background prepared in the main Preview and displays Scripture immediately.
No Take Live is needed. Return to slide restores the same retained slide. If
Preview is showing a slide, the retained background is used instead. Scene mode
and scenes with assigned presentation/Scripture panels retain their compositions.
Clicking Slides, a slide thumbnail, Previous/Next slide or a native PowerPoint
build clears Scripture on the selected output. Returning to Slides also cancels
any Scripture background still loading, keeping the slide from being replaced later.

Book colors identify Law, History, Poetry/Wisdom, Major/Minor Prophets, Gospels,
Pauline Letters, General Letters and Prophecy. Hover a book for its category.

## Preparation and Verse Lists

Create a Verse List, enter its name and optional sermon/preacher/date information,
and paste one reference per line. An optional label follows a vertical bar.
Repeated references are retained. Edit, duplicate, delete with confirmation,
remove entries or drag entries into order. The gear beside an entry edits its
notes, label, translation preference, preset and presentation/slide association.
Lists store canonical references, not duplicated Bible text, and survive restart.
Editing repeated passages preserves each entry's ID, notes, translation and slide
association. **Duplicates…** offers confirmed removal of exact repetitions;
differently labeled, annotated or associated entries remain intact.
A database-only backup is available in **Settings → Database & sync**.

## Scripture style and scene panels

The **Scripture settings** button opens a preview over the current visual.
Position controls synchronize with the quick controls. Save, load, update,
rename, duplicate using Save as new, delete or set default Scripture presets.
These remain separate from Song presets.

Font, color, outline, shadow, underline, padding, opacity, line/letter spacing,
reference size/color, verse numbers, labels and optional bounded text fitting are
available. Facebook and LED can have different styles while sharing progression.

In the source picker, choose **Scripture** to replace or add a dynamic panel.
The normal Preview/Scene Editor move, resize, framing, visibility, lock, order,
Undo and Save controls apply. Layout edits remain in Preview until Take Live.
In **Area**, use **Scene Scripture panels / whole screen** for automatic panel
routing, or **Whole screen** to override the scene and use an overlay.
A selected ordinary panel can also bound the overlay without replacing its visual.
When several Scripture panels have different shapes, progression uses the smallest
visible page capacity so no panel skips text. Scene-panel text renders at the output
resolution, up to 4K, with a bounded cache shared by the existing scene engine.

## PowerPoint, animation and transitions

Take Live remains for backgrounds, scene layouts and prepared media. Slide
progression preserves each output's live framing and layers; it does not publish
unrelated background edits waiting in Preview.

1. Open **Sermon → PowerPoint → Import** and select PPTX, PPT, PDF or an image.
2. Import makes a private local copy, renders pages and scans references offline.
   Progress and cancellation are shown. Existing Program output continues.
3. Click a presentation or a slide thumbnail to show it live immediately.
   Previous / Next, Page Up / Down and Presentation Remote slide navigation also
   change the selected output directly. No Take Live or advance-live option is needed.
4. For original click-triggered animations and transitions, choose
   **PowerPoint · animations** playback and click **Start PowerPoint**. The first
   ready frame appears live automatically. **Next / Previous** controls original
   PowerPoint animation builds and slide
   transitions. Slide buttons jump to a specific slide. Play/Pause controls the
   native show. Native mode uses manual slide advancement; automatic effects
   within each slide still use the presentation's animation sequence. Previous
   Build rewinds the current build, and Next holds the final slide. The Microsoft PowerPoint application must remain installed and
   available.
5. Native playback uses Windows GPU window capture. PowerPoint keeps a window
   behind Studio; do not minimize that window. Stop native freezes its last
   picture until another visual is published. Return to slide clears Scripture
   and restores the retained presentation composition after a temporary visual
   change, without restarting the native session or resetting its current build.
6. Clicking another presentation shows its slides immediately without controlling
   the previous native deck. Select the running presentation to use its Build controls.
   Recently opened presentations appear first in the library.
7. **Options > Prepare timed video** is a separate rendered-video option. Use
   Take Live above Preview to publish the prepared video. It follows recorded
   timings; slides without timings use the export default. It does not provide
   original click-by-click animation builds. Static PDF/images have no animation.

PowerPoint-rendered pages are Full HD; the existing video/TV quality pipeline and
720p Facebook virtual camera are preserved. Native live capture currently supplies
1280×720 frames. Test your actual fonts, effects and embedded-media codecs.
An original embedded-MP4 test also produced moving frames through native capture.
Other embedded-media codecs still need testing with the actual presentation.
Native PowerPoint audio follows Windows audio routing; the virtual camera carries
video only. This update does not add a virtual microphone or audio mixer.

## Detected Scriptures and OCR

The Detected Scriptures tab shows references and their source slide. Native
PowerPoint paragraphs and offline Windows OCR provide operator-only Preview
hotspots. Click a reference to display it, correct it, remove it, or add it to a
Verse List. All/current-slide generation preserves repeated sermon references.
References are validated against the installed translation. Context inferred from
other slides is marked for review. OCR can misread artwork; review before service.
Use **+ Reference** to add a manually reviewed reference and label to a slide.
Manual entries and corrections are saved separately from scanning results.
Unapproved contextual references are kept out of the remote's quick-reference list.
Rescan a selected slide or the whole presentation when needed. Scanning does not
run continuously during a service. Displayed artwork is not modified by OCR.

## Media, remotes and shortcuts

**Media** now has its own workspace between **Sermon** and **Live**, with video,
music and image thumbnails, adjustable thumbnail sizes, saved drag arrangements
and playback controls. See [Media workflow and tests](MEDIA_MODE_TEST_GUIDE.md).
A Presentation Remote has Song/Sermon controls, Bible navigation/search, Verse Lists,
page/verse/slide/build navigation, Clear, Return to slide and formatting.
Visual remotes retain their assigned output and cannot change Sermon progression.

Default Sermon keys: Up/Down = verse; Left/Right = Scripture page;
Page Up/Down = slide; F3 = search; F7 = take visual; F8 = return to slide;
Space / Backspace = next / previous native animation build; Escape = clear Scripture. Configure them in **Settings → Shortcuts → Sermon shortcuts**.
Text fields and dialogs suspend these keys. Numpad banks remain unchanged.

## Private storage and recovery

- Bible text remains in .state/bibles/bible.db, unchanged and read-only.
- Preparation data uses versioned .state/sermons/sermons.db.
- Imported files, page images and animated exports live in .state/render/sermons/.
- A database backup contains preparation records, not the rendered-media folder.
  Back up both locations when moving the full workspace.
- Reimporting a changed original makes a new content identity. Existing sources
  remain available. Removing a library entry does not delete the original file.
- Bible datasets, private slides, OCR caches and credentials are excluded from Git.

## Morning checks

- Display a single verse and a range in each translation; test next/previous and Clear.
- Create a Verse List, restart Studio and reopen it.
- Put Scripture beside a camera, then test an independent LED/Facebook layout.
- Import one of your real sermon decks. Test thumbnail navigation and reference detection.
- Start native playback; test several click animations and slide transitions before going live.
- Show LED on the TV and check both moving footage and text during a camera switch.
- Pair a Presentation Remote and verify its Sermon controls.
