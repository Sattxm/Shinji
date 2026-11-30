# Design system

Premium, cinematic, dark, minimal, professional. Charcoal and obsidian carry the interface; royal purple marks what is
active; captain gold is kept for the brand and rare highlights. Not a game menu, not a web dashboard of cards.

## Colour tokens (spec §20)

| Token | Hex | Role in Shinji |
|---|---|---|
| Obsidian | `#0D0C10` | Deepest layer: hero panels, overlays (`Crust`), Obsidian theme pages |
| Charcoal surface | `#16141C` | Pages (`Bg`), icon plate (`BrandPlate`) |
| Elevated surface | `#1C1924` | Cards, menus (`Surface`) |
| Deep violet | `#251B35` | Card hover in Captain Purple (`CardHover`) |
| Royal purple | `#7952B3` | Active controls, selection, primary buttons (`Accent`) |
| Soft violet | `#A78BFA` | Accent **as text** and focus ring (`AccentText`, `FocusRing`, `OnVideoAccent`); Obsidian theme accent |
| Captain gold | `#D4B477` | Brand: the mark's ring, active tray icon (`ThemeColors.Brand`); Captain Gold theme accent |
| Ivory | `#F2EFF7` | Primary text, the mark's S |
| Secondary text | `#A8A4B2` | `TextSecondary` |
| Muted text | `#777381` | `Idle`, idle tray icon |
| Subtle border | `#2B2734` | `Stroke` |
| Success | `#4ADE80` | Saved, passed checks |
| Warning | `#F59E0B` | Warnings, error tray icon |
| Error | `#EF4444` | Errors, **recording indicator** |

Contrast checks that shaped the tokens: royal purple text on charcoal is about 2.9:1 (too low for text), so accent text
uses soft violet (about 6.6:1). Ivory on royal purple buttons is about 5.4:1. Gold buttons carry obsidian text.

### Themes

Defined as seeds in `src/Shinji/Settings/ThemePalette.cs`; `ThemePalette.From` derives every `Theme.xaml` key, a few
are pinned by overrides. Switching is live (no restart).

| Theme id | Pages | Surfaces | Accent | Notes |
|---|---|---|---|---|
| `shinji` (Captain Purple, default) | `#16141C` | `#1C1924` / hover `#251B35` | `#7952B3`, text `#A78BFA` | Navigation `#110F15`, panels `#0D0C10` |
| `captain-gold` | `#16141C` | `#1C1924` / hover `#24202C` | `#D4B477` | Obsidian text on gold |
| `obsidian` | `#0D0C10` | `#16141C` / hover `#1C1924` | `#A78BFA` | Darkest, least colour |
| `custom` | from the user's one or two colours | | | Inherited Discord-style rules |

The video area (`Player`) stays neutral near-black in every theme: footage is judged on neutral ground, never on a
tinted or illustrated background.

## Typography

Inherited from Kairos and kept (all SIL OFL, shipped): **Inter** for Latin UI text, **IBM Plex Sans Arabic** for Arabic,
**Geist Mono** for times and technical values. Hierarchy: page title (`Title`), card title (`CardTitle`), control label
(`Label`), body, supporting metadata (12 px, `TextSecondary`), technical values (Geist Mono). No decorative display
type in controls. The SHINJI wordmark is drawn as geometric paths, letter-spaced (it needs no font).

## Spacing and shape

8-pixel rhythm (4 for fine adjustments), as the inherited styles use: card padding 20–24, control padding 12×7, gaps of
6/8/16. Restrained rounding: cards and the stage 20–28, buttons per the Fluent-like inherited styles; no pill shapes for
ordinary controls.

## Brand mark

An original geometric design (no franchise artwork or logo): an **S** of two opposing arcs (reversal), inside a
**broken ring** of two arcs with 180-degree rotational symmetry (circular motion), with two **frame-perforation**
notches in the gaps (video). Variants in `assets/branding`:

| File | Use |
|---|---|
| `shinji-mark.svg` | Main mark on dark: gold ring, ivory S, purple perforations |
| `shinji-mark-mono.svg` | One colour (`currentColor`) |
| `shinji-mark-gold.svg`, `shinji-mark-purple.svg` | Accent variants |
| `shinji-app-icon.svg` / `-small.svg` | Mark on an obsidian tile with a faint violet glow; small sizes use heavier strokes |
| `shinji-tray.svg` | No perforations, heavy strokes, for 16–24 px |
| `shinji-wordmark.svg` | Mark + SHINJI + "CAPTURE. ENHANCE. CREATE." |
| `shinji-wordmark-sidebar.svg` | Two flat colours for the sidebar (the app recolours ring → accent, letters → text) |

Clear space around the mark: at least the ring's stroke width × 2. Minimum size: 16 px (use the tray variant).

## Page layouts (target)

Spec §24–§33 describe nine pages (Home, Capture, Library, Editor, Enhance, TikTok Studio, Production, Quality Checker,
Settings). The current build keeps Kairos's page set (Status as Home, Capture, Clips/Library, editor, Gaming, settings
pages) and adds Shinji's theme, branding and Home wallpaper. The remaining Shinji pages are planned in
DEVELOPMENT_PROGRESS.md; their layout rules:

- **Home**: the user's wallpaper on the subject's side, the name, status and the four primary actions on the other side
  over a soft obsidian fade. Never cover the subject's face. Real data and empty states only.
- **Capture / Editor / Enhance / TikTok Studio / Quality Checker**: neutral dark canvas for any video; the theme only
  frames the workspace; the composition keeps its aspect ratio independently of the window.
- **Production**: one place for the render queue and export history, real states only (Pending, Preparing, Processing,
  Encoding, Validating, Completed, Paused, Canceled, Failed, Interrupted).

## Artwork rules

- Character artwork is **only** what the user supplies (spec §18, §19). Shinji never generates, draws or downloads it.
  Without it, Home shows its neutral background; the application is complete without any character art.
- Wallpapers are never stretched (`UniformToFill`, anchored to the subject's side), never filtered into the file
  (opacity and brightness are applied at display time), decoded once at most 2560 px wide and cached.
- Shown in Home's stage only while nothing records, never behind a capture preview.

## Motion and performance (spec §22, §34)

No continuous background animation. No live full-window blur (the wallpaper layer is `BitmapCache`d; brightness is a
static veil). Decorative motion is short, transform/opacity only, and off with reduced motion. The startup brand reveal
(spec §22) is not implemented yet; when it is, it must never delay the window or recording start.

## Accessibility

Every interactive control has an `AutomationProperties.Name`. Focus ring in soft violet. States are never colour-only:
recording also shows a filled dot/label, checks show PASS/WARN/FAIL text. Arabic is right-to-left (inherited). Strings
live in `src/Shinji/App/Lang/*.json`; missing translations fall back to English.
