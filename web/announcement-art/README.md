# Countdown artwork

Five artistic countdown themes are bundled alongside the earlier Service image:

| Style | Digit atlas | Matching background | Transition |
| --- | --- | --- | --- |
| Classic Flip | `flip-digits-clean.png` | `flip-background.png` | Mechanical flip |
| Royal Gold | `gold-digits.png` | `gold-background.png` | Soft pulse |
| Neon Sapphire | `sapphire-digits-clean.png` | `sapphire-background.png` | Slide |
| Rose Marble | `rose-digits.png` | `rose-background.png` | Bloom |
| Living Emerald | `emerald-digits.png` | `emerald-background.png` | Gentle rise |

All were generated using the built-in imagegen tool. The complete ten generation
prompts are in `generation-prompts.json`; the two final transparency edits are
recorded in `transparency-edit-prompts.json`. The initial Flip/Sapphire atlases
are retained as iteration sources; runtime uses the `-clean.png` versions.

Each transparent atlas contains exactly ten digits in a five-column, two-row
grid: top row 0–4, bottom row 5–9. The renderer selects a digit from its atlas cell,
adds the separator, and animates changes without baking a particular time into
an image. Numbers-only mode omits both the background image and panel fill.
Assets are local and all styles work offline.

`service-countdown.png` is a bundled, text-free countdown background generated
with the built-in imagegen tool. The app renders the changing timer and optional
label separately. No external service is required at runtime.

Generation prompt:

> Use case: stylized-concept. Create a polished landscape 16:9 countdown background
> image for a church livestream announcement in IOWO Media Studio. Abstract elegant
> midnight navy and deep teal backdrop, delicate warm gold light arcs and subtle
> luminous particles concentrated at the outer corners, restrained broadcast design,
> calm welcoming atmosphere. Large clean dark negative space across the central 65
> percent for a large live white countdown timer and a short service-starting label
> above it. Make the composition work even when cropped to a wide timer card. No
> text, no numbers, no logos, no watermark, no people. The center must remain dark
> and visually quiet for exceptional readability. Generate a high quality usable
> finished artwork.
