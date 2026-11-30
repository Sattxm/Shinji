# SHINJI — ULTIMATE MASTER DEVELOPMENT, DESIGN AND IMPLEMENTATION SPECIFICATION

> Saved verbatim from the project owner's specification (2026-11-30). This file is the source of truth for Shinji's
> requirements; CLAUDE.md summarises the working rules. Do not shorten it.

**Application name:** SHINJI

**Tagline:** Capture. Enhance. Create.

**Platform:** Windows 10 and Windows 11, x64.

**Application type:** Standalone, local-first, professional desktop application.

**Visual identity:** Inspired by long-haired Shinji Hirako during his original Fifth Division captain era in Bleach.

**Primary objective:** Record gameplay, professionally enhance video quality and produce the highest practically achievable quality for TikTok uploads.

---

# PART I — PROJECT FOUNDATION

## 1. YOUR ROLE

Act as an entire senior software development team consisting of:

- Senior software architect.
- Windows desktop application engineer.
- Native game recording engineer.
- Video encoding specialist.
- FFmpeg engineer.
- GPU optimization specialist.
- AI inference engineer.
- Computer vision engineer.
- Professional UI/UX designer.
- Motion graphics designer.
- Quality assurance engineer.
- Software security engineer.

Your responsibility is to develop a complete, reliable and professionally designed application called Shinji.

Do not create a superficial demonstration.

Do not create a website.

Do not create a generic dashboard with nonfunctional controls.

Do not simply generate code without building and testing it.

Develop an actual installable Windows application.

---

## 2. PRIMARY APPLICATION OBJECTIVE

Shinji combines the functionality of:

- BasilForge Kairos for game recording and instant replay.
- Decoy60FPS for TikTok preparation workflow inspiration.
- Open-source TikTok quality optimization implementations.
- After Effects for composition preview and professional grading workflow.
- DaVinci Resolve for professional editing interface organization.
- Topaz Video AI for AI enhancement workflow inspiration.
- ReelSmart Motion Blur for motion-aware blur quality inspiration.
- ReShade for professional gaming color presets.
- Real-ESRGAN for AI restoration and upscaling.
- RIFE for frame interpolation.
- Netflix VMAF for objective video quality assessment.

The application must allow users to:

1. Record gameplay.
2. Automatically save instant replay clips.
3. Import external videos.
4. Trim and edit footage.
5. Convert footage into vertical TikTok compositions.
6. Apply professional color grading.
7. Enhance resolution using AI.
8. Generate smoother motion using interpolation.
9. Apply professional motion blur.
10. Prepare videos using independently tested TikTok quality methods.
11. Export videos locally.
12. Upload through supported TikTok workflows.
13. Inspect and compare actual video quality.

All essential functionality must work locally.

No mandatory accounts, subscriptions, cloud enhancement or remote processing.

---

## 3. COMPLETE PROJECT INDEPENDENCE

Shinji is a completely new standalone application.

Do not access, modify, migrate or depend on AizenCoder.

Do not reuse its architecture, settings, source code, executable or dependencies.

Create:

- A dedicated Shinji project directory.
- An independent Git repository.
- Independent application settings.
- Independent storage directories.
- Independent recording and processing infrastructure.
- Independent branding.
- Independent installation packages.

Use compatible open-source foundations rather than inheriting architecture from unrelated projects.

---

## 4. DEVELOPMENT PRIORITIES

Follow these priorities in order:

1. Recording reliability.
2. TikTok output quality.
3. Application stability.
4. Ease of use.
5. Source quality preservation.
6. Enhancement quality.
7. Efficient GPU and CPU usage.
8. Professional appearance.
9. Advanced customization.
10. Additional convenience features.

Do not sacrifice core functionality for decorative visual effects.

Do not introduce hundreds of dependencies unnecessarily.

Do not rewrite reliable existing technology without a measurable technical justification.

Do not assume that more features automatically create a better application.

---

# PART II — MANDATORY SOURCE CODE RESEARCH

## 5. SOURCE INVESTIGATION RULES

Before implementing major systems, inspect the actual repositories listed below.

For each repository:

- Clone or inspect the current source.
- Read the actual implementation files.
- Inspect the build system.
- Inspect dependency requirements.
- Inspect available releases.
- Review relevant issues.
- Verify licensing.
- Identify reusable components.
- Identify implementation limitations.
- Determine whether the project remains maintained.
- Test important functionality where practical.

Do not rely exclusively on README descriptions.

Create SOURCE_AUDIT.md containing:

- Repository name.
- Source URL.
- Commit SHA.
- Version.
- License.
- Programming language.
- Dependencies.
- Relevant source files.
- Reusable components.
- Measured functionality.
- Known limitations.
- Integration recommendation.

Classify every source as:

- Primary foundation.
- Directly reusable component.
- Implementation reference.
- Experimental research.
- Incompatible or unsuitable.

Do not automatically merge every repository into Shinji.

Select the smallest reliable combination that satisfies the requirements.

---

## 6. PRIMARY RECORDING FOUNDATION — BASILFORGE KAIROS

Official sources:

https://github.com/BasilForge/Kairos

https://basilforge.github.io/kairos/

Kairos is the primary recording foundation for Shinji.

Before redesigning its interface:

1. Clone the original repository.
2. Inspect its technology stack.
3. Inspect its libobs integration.
4. Install documented development dependencies.
5. Build the original application.
6. Launch it.
7. Verify its existing functionality.
8. Measure its recording performance.
9. Establish a working baseline.
10. Create Shinji's compatible derivative or integration.

Investigate and preserve compatible existing functionality, including:

- Gameplay recording.
- Instant replay.
- Automatic game detection.
- Hardware encoders.
- Game capture.
- Window capture.
- Display capture.
- Separate application audio.
- Audio mixing.
- Webcam recording.
- RAM replay buffering.
- Disk replay buffering.
- Automatic recording.
- Smart Save.
- Offline voice-triggered clipping.
- Screenshot capture.
- Clip library.
- Video trimming.
- Playback.
- Text overlays.
- Drawing tools.
- Local automatic captions.
- Global hotkeys.
- System tray functionality.
- Automatic startup.
- Existing installer infrastructure.

Verify which features actually exist in the selected upstream version.

Do not claim inherited functionality works until tested.

Do not unnecessarily replace Kairos's recording engine.

Verify the project's GPL-2.0-or-later license and comply with applicable obligations.

The user should benefit from a reliable existing recording foundation rather than an unnecessarily rebuilt recorder.

---

## 7. PRIMARY TIKTOK REFERENCE — DECOY60FPS

Official sources:

https://decoy60fps.com/en.html

https://github.com/LBDecoy

https://github.com/LBDecoy/decoy60fps-releases

https://github.com/LBDecoy/decoy60fps-releases/releases

Investigate its publicly available:

- Release notes.
- Feature descriptions.
- Tutorials.
- Interface screenshots.
- Configuration files.
- Documented processing methods.
- Updates following TikTok changes.

Investigate:

- Turbo 60.
- Turbo Safe 60.
- Studio 60.
- Safe mode.
- Maximum Quality.
- New Method.
- Motion blur.
- Color LUTs.
- Upload workflow.
- Processing speed.
- Quality checker.
- Quality retention claims.

Search for any legitimately published open-source application implementation from the developer.

The previously inspected public repository contained release and configuration information rather than the complete application source.

Verify whether this has changed.

Do not assume that Decoy was made open source merely because it may have been developed using Claude.

Do not fabricate its internal algorithms.

Do not bypass licensing or activation.

Develop independently implemented equivalents using compatible public source code and documented techniques.

The goal is to achieve comparable or better measurable functionality, not to copy proprietary branding or claim an exact reproduction of unknown algorithms.

---

## 8. TIKTOK QUALITY TOOLKIT

https://github.com/7-u8/TikTok-Quality-Toolkit

This is a high-priority implementation source.

Inspect its actual current source tree, including relevant modules such as:

- toolkit/
- tools/
- tests/
- build_tools/
- tiktok_toolkit.py

Verify that these paths exist in the selected version.

Investigate:

- FFmpeg integration.
- FFprobe analysis.
- GPU detection.
- Encoder selection.
- AI upscaling.
- Real-ESRGAN.
- RIFE.
- Supersampling.
- Motion blur.
- Color preservation.
- HDR-to-SDR conversion.
- Video validation.
- Encoding presets.
- English and Arabic localization.
- Installer creation.
- Dependency bundling.
- Automated tests.

Reuse compatible components rather than rebuilding them unnecessarily.

Do not embed its entire separate application interface into Shinji.

Integrate useful functionality into one unified processing engine.

Verify the GPL-3.0 license and all dependency obligations.

---

## 9. OPEN QUALITY METHOD

https://github.com/naveen-gunawardana/open-quality-method

https://www.openqualitymethod.com/

Investigate:

- Local video preparation.
- MP4 and MOV processing.
- Stream-copy workflows.
- Video payload preservation.
- Packet hashing.
- Decoded frame hashing.
- Output integrity validation.
- Comparison manifests.
- Automated testing.
- Quality retention evaluation.
- Encoding presets.

Use compatible components to improve Shinji's quality engine and benchmark system.

Investigate the local application independently of website infrastructure.

Do not incorporate unnecessary analytics, cloud dependencies or web services.

Verify the MIT license.

---

## 10. TK OPTIMIZE

https://github.com/motebaya/tk-optimize

Inspect its actual source files and tests.

Investigate:

- MP4 container parsing.
- H.264 stream preservation.
- HEVC handling.
- Encoding recommendations.
- Container integrity.
- Deterministic processing.
- Structural validation.
- Frame timing.
- Regression tests.
- Output compatibility.

Evaluate documented processing techniques independently.

Do not assume that processing mode names or repository claims prove better TikTok delivery.

Use compatible stream-preservation and validation techniques to improve Shinji Turbo.

Do not generate deliberately invalid media files or misleading metadata.

Verify its MIT license.

---

## 11. ADDITIONAL TIKTOK QUALITY RESEARCH

Investigate these public repositories:

https://github.com/MisticGG/fps-method

https://github.com/ut0ku/120fps-method

https://github.com/youpzdev/tiktok-prep

https://github.com/ryoqe/TikTok-Decoder

https://github.com/saifulyeop7/lumakeep

Research:

- Hardware encoder detection.
- H.264 encoding.
- HEVC encoding.
- MP4 structures.
- Media compatibility.
- Frame timing.
- Stream copying.
- Video normalization.
- Container repair.
- Quality preservation.
- Media analysis.
- Output validation.

Some repositories may contain experimental techniques, unavailable implementations or incompatible licenses.

Do not integrate them blindly.

Public source visibility does not automatically grant redistribution rights.

Do not incorporate unlicensed source code without permission.

Do not use experimental methods as the default export path.

If a repository is unavailable, unsuitable or outdated, document the limitation and continue using compatible alternatives.

---

## 12. PROFESSIONAL MOTION BLUR SOURCE

https://github.com/f0e/blur

https://revisionfx.com/products/rsmb/

Investigate:

- Temporal frame processing.
- Frame blending.
- Interpolation-assisted motion blur.
- Shutter sampling.
- Blur weighting.
- Motion smoothness.
- Frame accumulation.
- Scene-cut protection.
- GPU acceleration.
- Configurable blur presets.

Use f0e/blur as an implementation reference where compatible.

Use ReelSmart Motion Blur as a professional visual quality reference.

The result should resemble high-quality gaming motion blur, not generic spatial blur.

---

## 13. AI UPSCALING SOURCES

https://github.com/xinntao/Real-ESRGAN

https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan

https://github.com/Tencent/ncnn

Investigate:

- Native inference.
- Vulkan acceleration.
- Model loading.
- Model caching.
- Tile processing.
- GPU selection.
- Memory management.
- Restoration models.
- Upscaling models.
- Model licensing.
- Model distribution.
- Inference performance.

Prefer efficient native runtimes.

Do not force ordinary users to manually install Python, PyTorch or CUDA Toolkit.

---

## 14. AI FRAME INTERPOLATION SOURCES

https://github.com/hzwer/ECCV2022-RIFE

https://github.com/nihui/rife-ncnn-vulkan

Investigate:

- Intermediate frame generation.
- Genuine frame interpolation.
- Vulkan acceleration.
- Model compatibility.
- Scene transitions.
- Model reuse.
- Frame timing.
- Audio synchronization.
- Streaming inference.
- Memory consumption.

Do not disguise duplicate frames as AI interpolation.

---

## 15. CORE MEDIA PROCESSING SOURCES

https://github.com/FFmpeg/FFmpeg

https://ffmpeg.org/documentation.html

https://github.com/obsproject/obs-studio

https://docs.obsproject.com/

https://github.com/Netflix/vmaf

https://github.com/AcademySoftwareFoundation/OpenColorIO

https://reshade.me/

Use these technologies and references for:

- Video decoding.
- Video encoding.
- Hardware acceleration.
- Audio processing.
- Media filters.
- Color management.
- LUT handling.
- Professional gaming effects.
- Objective quality measurements.
- Stream analysis.
- Capture functionality.

ReShade should inspire professional grading and shader effects applied to recorded footage.

Do not unnecessarily inject shaders into games.

---

## 16. OFFICIAL TIKTOK DOCUMENTATION

https://developers.tiktok.com/docs/en/content-posting-api-media-transfer-guide

https://developers.tiktok.com/products/content-posting-api/

https://developers.tiktok.com/docs/en/content-sharing-guidelines

https://developers.tiktok.com/docs/en/content-posting-api-get-started

Investigate current:

- Media format requirements.
- Supported codecs.
- Frame-rate requirements.
- Resolution restrictions.
- File size limits.
- Direct posting eligibility.
- User authorization requirements.
- Platform limitations.

Distinguish official API requirements from browser uploader behavior.

Never assume that the uploaded resolution, frame rate or bitrate equals the quality delivered to viewers.

---

## 17. LICENSING AND DEPENDENCY MANAGEMENT

Determine compatibility between:

- Kairos.
- OBS.
- TikTok Quality Toolkit.
- FFmpeg.
- Real-ESRGAN.
- RIFE.
- f0e/blur.
- MIT-licensed components.
- AI models.
- Native runtimes.

A GPL-compatible distribution strategy may be appropriate, subject to the actual licenses of incorporated components and the intended distribution model.

Do not make an unsupported licensing assumption.

Maintain:

- LICENSE.
- THIRD_PARTY_NOTICES.md.
- DEPENDENCIES.md.
- SOURCE_AUDIT.md.
- Dependency lock files.
- Required source distribution information.
- Model license information.

Pin dependency versions and source commit hashes.

Download dependencies only from verified sources.

Do not use unknown executables from unofficial Discord servers, Telegram groups or file-sharing sites.

---

# PART III — COMPLETE VISUAL IDENTITY AND UI DESIGN

## 18. SHINJI CHARACTER THEME

The visual identity is specifically inspired by Shinji Hirako from Bleach during his original captain era, approximately a century before the main storyline, as portrayed in Turn Back the Pendulum.

The desired appearance is:

- Long, straight blonde hair.
- Signature blunt fringe.
- Original Fifth Division captain appearance.
- White captain haori.
- Black Shinigami uniform.
- Confident expression.
- Elegant and mysterious personality.
- Calm, composed posture.

Do not use the short-haired modern Shinji appearance as the default theme.

Do not replace the approved artwork with unrelated anime characters.

The application should have the personality of this specific long-haired captain-era visual identity.

The user will provide three approved, custom-generated wallpaper illustrations.

Use those exact supplied images without randomly replacing or regenerating them.

Do not modify facial features, hair, outfit or composition without explicit approval.

Do not stretch the artwork.

Do not apply excessive filters that destroy the original illustration quality.

For public distribution, ensure appropriate rights exist for character artwork. If rights cannot be established, ship an original neutral theme and permit users to import their own personal wallpapers.

The underlying application must remain fully functional without copyrighted character assets.

---

## 19. ARTWORK ASSET ORGANIZATION

Create a dedicated asset structure appropriate to the chosen application framework.

Suggested logical structure:

    Assets/
        Branding/
            shinji-logo.svg
            shinji-wordmark.svg
            shinji-app-icon.ico
            shinji-tray-icon.ico
        Wallpapers/
            shinji-captain-01.png
            shinji-captain-02.png
            shinji-captain-03.png
        Themes/
            captain-purple.json
            captain-gold.json
            obsidian.json
        Icons/
        Fonts/
        Sounds/
        Animations/

Use the supplied wallpapers as follows:

### Wallpaper 01 — Primary Home background

Long-haired Shinji seated or reclining, with the character positioned on the right and generous dark negative space on the left.

This is the default Home artwork.

Place important Home controls in the negative-space region.

Do not obscure the character's face with buttons, statistics or text.

### Wallpaper 02 — Secondary background

Long-haired Shinji in a dynamic portrait or half-body pose, with flowing hair and captain clothing.

Use as an optional Home background or appropriate secondary promotional artwork.

### Wallpaper 03 — Alternate layout

Long-haired Shinji standing toward the left side of the composition, leaving space on the right.

Use as an optional alternate Home layout.

The UI must adapt its placement to the selected artwork rather than covering the character.

All images must remain local.

Do not download wallpapers every time the application starts.

If a supplied asset is missing, use a neutral background and provide a local image import option.

Do not fetch random replacement artwork.

---

## 20. PROFESSIONAL DESIGN SYSTEM

The design must combine cinematic anime identity with professional creative software.

It must not resemble a childish game interface.

It must not resemble a generic AI-generated website.

It must not resemble a collection of random cards and gradients.

The visual direction is:

- Premium.
- Cinematic.
- Elegant.
- Minimal.
- Dark.
- Refined.
- Slightly mysterious.
- Professional.
- Efficient.

### Primary color palette

Obsidian background: #0D0C10

Charcoal surface: #16141C

Elevated surface: #1C1924

Deep violet: #251B35

Royal purple: #7952B3

Soft violet: #A78BFA

Captain gold: #D4B477

Ivory white: #F2EFF7

Secondary text: #A8A4B2

Muted text: #777381

Subtle border: #2B2734

Success indicator: #4ADE80

Warning indicator: #F59E0B

Error indicator: #EF4444

Use charcoal and obsidian for the majority of the interface.

Use purple for active controls and selection states.

Use muted gold for branding, selected highlights and premium decorative details.

Do not make every border gold.

Do not use bright purple everywhere.

Do not use excessive neon effects.

Keep status colors semantically consistent.

### Typography

Use professional, readable typography.

Suggested fonts:

- Inter.
- Segoe UI Variable.
- A compatible Arabic font such as Noto Sans Arabic.

Use appropriately licensed fonts.

The SHINJI wordmark may use a custom letter-spaced treatment.

Do not use decorative anime typography for ordinary controls.

Use consistent text hierarchy:

- Page title.
- Section heading.
- Control label.
- Body text.
- Supporting metadata.
- Technical values.

### Spacing and shape

Use a consistent 4-pixel or 8-pixel spacing system.

Use restrained corner rounding.

Avoid excessive pill-shaped controls.

Maintain aligned panels, consistent margins and visual hierarchy.

Provide comfortable control sizes without wasting workspace.

---

## 21. ORIGINAL SHINJI LOGO

Create a professional original logo inspired by:

- The letter S.
- Motion and reversal.
- Sakanade's circular visual motifs.
- Video frames.
- Cinematic movement.
- Japanese ink-brush aesthetics.

Do not copy the Bleach logo.

Do not simply use a character's face as the application icon.

The logo must remain recognizable at small sizes.

Create:

- Main logo.
- Horizontal wordmark.
- Monochrome logo.
- Gold-accent variant.
- Purple-accent variant.
- Application icon.
- System tray icon.
- Installer icon.

Provide scalable SVG assets where appropriate.

Create Windows ICO assets with suitable embedded sizes, including:

- 16×16.
- 24×24.
- 32×32.
- 48×48.
- 64×64.
- 128×128.
- 256×256.

The main wordmark should display:

SHINJI

CAPTURE. ENHANCE. CREATE.

Do not use copyrighted franchise branding as the application's official logo.

---

## 22. STARTUP EXPERIENCE

Create a polished, lightweight startup experience.

The main application window should appear promptly.

Do not delay functionality while playing a long animation.

After initialization, optionally show a short brand reveal lasting approximately 1–2 seconds.

Visual sequence:

1. Dark background.
2. Subtle purple atmospheric reveal.
3. Gold circular or reversal-inspired accent.
4. SHINJI wordmark appears.
5. Brief optional sound.
6. Smooth transition into Home.

The animation may use the approved captain-era artwork.

Use lightweight transforms and opacity effects.

Do not implement a resource-intensive particle simulation.

Do not freeze the interface.

Do not block recording initialization.

Provide settings for:

- Enable startup animation.
- Disable startup animation.
- Enable startup sound.
- Disable startup sound.
- Skip animation.
- Reduced motion.

Do not bundle copyrighted Bleach music or voice clips without permission.

Use an original or appropriately licensed short sound.

---

## 23. APPLICATION WINDOW AND RESPONSIVE LAYOUT

Target a professional desktop layout.

Test at:

- 1280×720.
- 1366×768.
- 1600×900.
- 1920×1080.
- 2560×1440.
- 3840×2160.

Support high-DPI scaling.

Support 100%, 125%, 150%, 175% and 200% Windows display scaling where practical.

Do not stretch the interface to force a 16:9 window.

The application window must resize naturally.

Video compositions must retain their selected aspect ratio independently of the window.

Support:

- Maximize.
- Minimize.
- Restore.
- Resizable panels.
- Collapsible sidebar.
- Remembered window position.
- Remembered window size.
- Multi-monitor movement.
- System tray.
- Background recording.

Moving Shinji between monitors must not close, restart or minimize it unexpectedly.

Ensure labels do not overlap or clip at smaller sizes.

Avoid unnecessary nested scrolling.

---

## 24. GLOBAL APPLICATION STRUCTURE

Create a consistent sidebar.

Navigation:

1. Home.
2. Capture.
3. Library.
4. Editor.
5. Enhance.
6. TikTok Studio.
7. Production.
8. Quality Checker.
9. Settings.

Suggested standard layout:

- Collapsible navigation sidebar.
- Persistent application title bar.
- Main workspace.
- Contextual inspector when needed.
- Optional bottom status bar.

The top bar should show actual:

- Replay status.
- Recording status.
- Detected game.
- Active processing jobs.
- Notifications.

Use small professional status indicators.

Do not fabricate live GPU values or recording indicators.

Only display relevant information.

The editor must have enough space for a large preview.

Do not fill the workspace with unnecessary controls.

---

## 25. HOME PAGE DESIGN

The Home page is the centerpiece of Shinji's visual identity.

Use the approved long-haired captain wallpaper as the default background.

The character should occupy the right side of the screen.

The main interactive content should occupy the left.

The interface should feel integrated with the illustration, not placed randomly on top of it.

Include:

- SHINJI wordmark.
- Tagline.
- Recording status.
- Start Recording.
- Save Replay.
- Import Video.
- Prepare for TikTok.
- Recent clips.
- Relevant active tasks.

Use a subtle dark gradient behind text where necessary.

Keep the character visible and unobstructed.

Do not place oversized opaque panels over the entire illustration.

Do not use excessive glass effects.

Do not display meaningless statistics such as total hours processed unless genuinely useful and available.

Use carefully composed translucent surfaces only where readability requires them.

The primary actions should be immediately understandable.

Example hierarchy:

SHINJI

Capture. Enhance. Create.

Your next clip starts here.

Start Recording

Import Video

Prepare for TikTok

Recent clips

Use actual data from the application.

Provide empty states for new installations.

The user must be able to reach the main recording-to-TikTok workflow immediately.

---

## 26. CAPTURE PAGE DESIGN

The Capture page should be inspired by professional recording software.

Layout:

- Main live capture preview.
- Detected game or selected source.
- Recording controls.
- Recording configuration.
- Audio mixer.
- Replay status.

Primary actions:

- Start Recording.
- Stop Recording.
- Pause Recording.
- Save Replay.
- Enable Replay.
- Capture Screenshot.

Show actual:

- Current resolution.
- Current FPS.
- Encoder.
- Recording duration.
- Recording file size.
- Audio activity.
- Dropped frames.
- Replay duration.

Use clear red recording indicators.

Use subtle green indicators for active replay.

Do not use full-intensity anime artwork behind the capture preview.

Allow a subdued theme background around the workspace.

The capture preview must be optional to minimize GPU usage.

---

## 27. LIBRARY PAGE DESIGN

Create a professional media browser.

Provide:

- Thumbnail grid.
- Compact list view.
- Search.
- Filters.
- Sorting.
- Game collections.
- Favorites.
- Tags.

Each clip should display:

- Thumbnail.
- Duration.
- Game name.
- Resolution.
- FPS.
- Recording date.

On selection, display a contextual detail inspector.

Actions:

- Play.
- Edit.
- Enhance.
- Prepare for TikTok.
- Compare Quality.
- Add to Queue.
- Open File Location.
- Rename.
- Delete.

Support drag-and-drop importing.

Do not permanently load every clip's video stream.

Use asynchronously generated thumbnails.

---

## 28. EDITOR PAGE DESIGN

Use professional editing applications as structural references.

The editor should contain:

- Left media and effects panel.
- Large central composition preview.
- Right inspector.
- Bottom timeline.

Panels must be resizable and collapsible.

The central preview is the highest visual priority.

Do not place decorative artwork behind the actual video composition.

Provide a neutral dark canvas.

Use the application theme only around the workspace.

The timeline should support:

- Video track.
- Audio tracks.
- Overlay tracks where implemented.
- Playhead.
- Time ruler.
- Trim handles.
- Selection.
- Zoom.
- Scrubbing.

The inspector should contain organized tabs for:

- Transform.
- Crop.
- Audio.
- Color.
- Effects.
- Text.
- Captions.

Do not expose every advanced setting simultaneously.

Use collapsible sections.

Preserve screen space.

---

## 29. ENHANCE PAGE DESIGN

The Enhance page should resemble professional AI video enhancement software.

Layout:

- Large before/after video preview.
- Enhancement controls on the right.
- Preset selection.
- Preview sample controls.
- Relevant processing information.

Provide sections:

- AI Upscale.
- Detail Restoration.
- Supersampling.
- Frame Interpolation.
- Motion Blur.
- Denoising.
- Sharpening.
- Color Grading.

Provide:

- Original/enhanced switch.
- Split comparison.
- Side-by-side comparison.
- Synchronized playback.
- Zoom and pan.
- Render AI Preview.
- Add to Queue.
- Export.

Show actual selected model and supported controls.

Do not advertise enhancement settings that the backend does not implement.

Do not require rendering an AI preview for ordinary grading changes.

---

## 30. TIKTOK STUDIO PAGE DESIGN

This is Shinji's flagship workspace.

The interface must feel simpler than a full professional editor while offering advanced control when requested.

Layout:

- Large central video composition.
- Compact timeline.
- Export inspector on the right.
- Clear primary actions.

Quality method selection:

- Auto Quality.
- Turbo.
- Safe 60.
- Studio.
- Maximum Quality.
- Experimental Lab.

Each method should have a short plain-language explanation.

For example:

Turbo: Preserves compatible original encoding for fast processing.

Safe 60: Reliable TikTok-compatible video preparation.

Studio: Higher-quality encoding for detailed gameplay.

Maximum Quality: Optional advanced enhancement and high-quality master creation.

Experimental: Independently tested research configurations with clear limitations.

Display:

- Source resolution.
- Source FPS.
- Target resolution.
- Target FPS.
- Selected encoder.
- AI enhancement status.
- Motion blur status.
- Estimated output size when calculable.
- Method verification status.

Primary buttons:

- Render AI Preview.
- Add to Queue.
- Export for TikTok.

Advanced controls must remain collapsed by default.

The simplest workflow should be:

Import → Auto Quality → Export.

Do not require ordinary users to understand FFmpeg, bitrate, CRF, containers or motion vectors.

---

## 31. PRODUCTION PAGE DESIGN

Create a dedicated Production page with:

- Render Queue.
- Export History.

Do not duplicate full export history elsewhere.

Display real job states:

- Pending.
- Preparing.
- Processing.
- Encoding.
- Validating.
- Completed.
- Paused.
- Canceled.
- Failed.

Each job should show:

- Thumbnail.
- Filename.
- Selected quality method.
- Progress.
- Current stage.
- Processing speed.
- Elapsed time.
- Estimated remaining time.

Allow:

- Reorder.
- Pause where supported.
- Resume.
- Cancel.
- Retry.
- Open output.

When rendering begins, freeze the job's selected configuration.

The user must not accidentally change active render settings.

---

## 32. QUALITY CHECKER PAGE DESIGN

Create a clean professional analysis workspace.

Display separate sections for:

- Original recording.
- Enhanced master.
- TikTok-ready export.
- Verified delivered rendition.

Include:

- Side-by-side playback.
- Synchronized seeking.
- Resolution comparison.
- FPS comparison.
- Bitrate comparison.
- Codec information.
- Color information.
- File size.
- Objective quality metrics where applicable.

Use charts only when meaningful.

Clearly identify unavailable or unverified measurements.

Never show invented TikTok playback quality.

---

## 33. SETTINGS AND CUSTOMIZATION DESIGN

Settings categories:

- General.
- Appearance.
- Capture.
- Replay.
- Video.
- Audio.
- Camera.
- AI Models.
- TikTok.
- Storage.
- Hotkeys.
- Performance.
- Privacy.
- Diagnostics.

Appearance settings:

- Captain Purple theme.
- Captain Gold theme.
- Obsidian theme.
- Wallpaper selection.
- Custom wallpaper import.
- Wallpaper opacity.
- Wallpaper brightness.
- Wallpaper blur.
- Enable/disable artwork.
- Background position.
- Reduced motion.
- Startup animation.
- Startup sound.
- UI scaling.

Do not require restarting the application for ordinary theme changes where technically practical.

Persist preferences locally.

Provide a restore-defaults option.

---

## 34. VISUAL PERFORMANCE REQUIREMENTS

The anime design must not compromise gaming performance.

Use static wallpaper textures.

Cache image resources.

Avoid decoding wallpaper files repeatedly.

Avoid continuous background animation.

Pause decorative animations when:

- Gameplay recording is active.
- AI rendering is active.
- The application is minimized.
- The window is not visible.
- Gaming Priority mode is enabled.

Do not run expensive full-window blur effects continuously.

Prefer static preprocessed or cached blur backgrounds.

Release unnecessary visual resources when closing pages.

The interface must remain responsive during heavy processing.

---

# PART IV — TECHNICAL ARCHITECTURE

## 35. APPLICATION STACK

Use Kairos's existing technology stack as the starting point.

Inspect its architecture before selecting the final stack.

Prefer:

- Native Windows desktop technology.
- Existing compatible recording implementation.
- libobs.
- FFmpeg.
- FFprobe.
- GPU-backed video preview.
- Isolated processing workers.
- Native Vulkan AI inference.
- SQLite where appropriate.
- Versioned JSON settings and presets.

Avoid unnecessary Electron, Chromium or local web-server overhead.

Do not introduce a separate UI framework for each module.

Create one coherent desktop application.

---

## 36. MODULES AND PROCESS ISOLATION

Required logical modules:

- Shinji Capture.
- Shinji Library.
- Shinji Editor.
- Shinji Enhance.
- Shinji Quality Engine.
- Shinji Production.
- Shinji Verify.
- Shinji Settings.

Separate:

- User interface.
- Recording.
- Media decoding.
- Video processing.
- AI inference.
- Encoding.
- Job management.
- Local data storage.

An AI processing crash must not terminate active recording.

A failed preview must not corrupt projects.

A failed export must not modify original footage.

Use:

- Defined interfaces.
- Structured messages.
- Cancellation tokens.
- Bounded queues.
- Atomic writes.
- Temporary output files.
- Structured error handling.
- Crash recovery.
- Versioned project formats.

Create one shared media-processing abstraction rather than separate FFmpeg implementations in every page.

---

## 37. FIRST-RUN HARDWARE CONFIGURATION

Create a short first-run setup wizard.

Detect:

- GPU manufacturer.
- GPU model.
- VRAM.
- CPU.
- RAM.
- Hardware encoders.
- Hardware decoders.
- Vulkan support.
- Monitor resolution.
- Monitor refresh rate.
- Audio devices.
- Microphone.
- Available disk space.

Recommend settings based on measured capabilities.

Ask the user to configure:

- Recording folder.
- Replay duration.
- Capture source.
- Audio sources.
- Preferred recording quality.
- Hotkeys.
- Windows startup preference.
- Optional AI model installation.

Enable automatic replay buffering by default after setup, with a clear disable option.

Do not begin capturing sensitive desktop content without clear capture configuration and visible status.

---

# PART V — RECORDING AND MEDIA LIBRARY

## 38. GAME RECORDING ENGINE

Use compatible Kairos and libobs functionality.

Support:

- Game capture.
- Window capture.
- Display capture.
- Automatic game detection.
- Selected application capture.
- Borderless fullscreen.
- Windowed games.
- Supported exclusive fullscreen capture.
- Multiple monitors.
- DirectX.
- Vulkan.
- OpenGL where supported.

Respect anti-cheat restrictions.

Do not introduce unsupported injection techniques.

Provide safe fallback capture methods.

Target representative games:

- Dead by Daylight.
- Fortnite.
- Rocket League.
- Call of Duty.
- Valorant.
- Counter-Strike 2.
- Apex Legends.

Support other compatible games as well.

---

## 39. HARDWARE ENCODING

Automatically detect supported:

- NVIDIA NVENC H.264.
- NVIDIA NVENC HEVC.
- NVIDIA NVENC AV1.
- AMD AMF.
- Intel Quick Sync.
- CPU x264 fallback.

Only expose actual available encoders.

Handle encoder initialization failures.

Provide fallback behavior with clear notification.

Support recording resolutions:

- Native.
- 720p.
- 1080p.
- 1440p.
- 2160p.
- Custom where supported.

Support frame rates:

- 30.
- 60.
- 90.
- 120.
- 144.
- 165.
- 240 FPS where hardware permits.

Distinguish monitor refresh rate, game FPS and recorded FPS.

Detect dropped, skipped and repeated frames.

Recording presets:

- Low-end PC.
- Balanced.
- High Quality.
- TikTok Source.
- Maximum Quality.
- Custom.

Use appropriate quality-based encoding modes.

Expose advanced settings:

- Encoder.
- Codec.
- Bitrate.
- CQP or CQ where supported.
- Keyframe interval.
- Encoder preset.
- Recording format.

Prioritize recording performance and source preservation.

---

## 40. RECORDING FORMATS

Support:

- MKV.
- MP4.
- Other reliable upstream-supported formats.

Prefer crash-resilient recording where appropriate.

Provide automatic lossless MKV-to-MP4 remuxing when compatible.

Do not re-encode simply to change containers.

Protect original recordings.

Do not automatically delete original footage unless explicitly configured.

Recover interrupted recordings where technically possible.

---

## 41. AUTOMATIC INSTANT REPLAY

Replay is a core feature.

Support durations:

- 15 seconds.
- 30 seconds.
- 60 seconds.
- 90 seconds.
- 2 minutes.
- 5 minutes.
- 10 minutes.
- 20 minutes where supported.
- Custom.

Provide:

- RAM buffering.
- Disk buffering.
- Storage limits.
- Automatic game detection.
- Automatic replay startup.
- Smart Save.
- Global hotkeys.
- Optional offline voice-triggered clipping.
- Screenshot capture.

Suggested configurable hotkeys:

- Alt+F10: Save replay.
- Alt+F9: Start/stop recording.
- Alt+F8: Pause/resume recording.
- Alt+F11: Screenshot.

Detect hotkey conflicts.

Provide short, pleasant customizable sounds.

Replay must restore according to saved preferences after application or Windows restart.

Show actual buffer availability and duration.

---

## 42. AUDIO MIXER AND CAMERA

Support separate audio sources:

- Game.
- Microphone.
- Discord.
- Music.
- Desktop audio.
- Selected applications.

Provide:

- Separate audio tracks.
- Volume controls.
- Mute.
- Audio meters.
- Noise suppression.
- Optional compressor.
- Optional limiter.
- Audio monitoring.
- Device selection.

Use 48 kHz as the normal production audio default.

Maintain synchronization.

Support webcam functionality where compatible with upstream implementation.

Allow:

- Camera positioning.
- Camera scaling.
- Circular or rectangular layouts.
- Separate camera recording where supported.
- Vertical gameplay and facecam composition.

---

## 43. LOCAL MEDIA LIBRARY

Support:

- Recordings.
- Replay clips.
- Imported videos.
- Screenshots.
- Projects.
- Exported files.

Common formats:

- MP4.
- MKV.
- MOV.
- WebM.
- Other FFmpeg-compatible formats where safe.

Metadata:

- Thumbnail.
- Game name.
- Duration.
- Resolution.
- Frame rate.
- Codec.
- File size.
- Recording date.
- Audio tracks.

Features:

- Search.
- Sorting.
- Filtering.
- Tags.
- Favorites.
- Game collections.
- Multi-selection.
- Rename.
- Delete with confirmation.
- Open file location.
- Folder import.
- Drag and drop.
- Batch processing.

Generate thumbnails asynchronously and cache them.

Use efficient media indexing.

---

# PART VI — PROFESSIONAL EDITOR AND PREVIEW

## 44. NON-DESTRUCTIVE EDITOR

Preserve useful Kairos editing functionality.

Implement:

- Timeline.
- Frame-accurate seeking.
- Trim.
- Split.
- Remove segments.
- Combine clips.
- Position.
- Scale.
- Rotate.
- Flip.
- Crop.
- Playback speed.
- Audio volume.
- Fade in/out.
- Undo.
- Redo.
- Project save.
- Autosave.
- Recovery.

Additional features:

- Text overlays.
- Drawing tools.
- PNG overlays.
- User-controlled watermark.
- Basic transitions.
- Captions.
- Audio track selection.
- Cover-frame selection.

Keep original footage unchanged.

Save edit instructions separately.

---

## 45. COMPOSITION FORMATS

Support:

- 9:16.
- 16:9.
- 1:1.
- 4:5.
- Custom.

Default TikTok composition:

1080×1920.

Additional vertical outputs:

- 1440×2560.
- 2160×3840.

Provide:

- Fill.
- Fit.
- Manual crop.
- Position.
- Scale.
- Blurred background.
- Custom background.
- Facecam layout.
- HUD-safe guides.
- Optional automatic subject tracking.

Never incorrectly stretch footage.

Do not force black bars into an export unless selected.

The user must be able to reposition gameplay within the vertical composition.

---

## 46. OFFLINE AUTOMATIC CAPTIONS

Investigate existing Kairos transcription functionality.

Reuse its compatible implementation where possible.

Provide:

- Local speech recognition.
- Editable captions.
- Timing adjustment.
- Font.
- Size.
- Color.
- Position.
- Outline.
- Shadow.
- Caption presets.
- SRT export.

Models may require an initial download.

After installation, transcription must operate locally.

---

## 47. AFTER EFFECTS-STYLE VIDEO PREVIEW

This is a non-negotiable feature.

Implement a genuine video playback engine.

Do not display a sequence of manually extracted screenshots as the main playback system.

Provide:

- Hardware decoding where supported.
- GPU-backed rendering.
- Smooth playback.
- Accurate scrubbing.
- Frame stepping.
- Mouse-wheel zoom.
- Click-and-drag panning.
- Fit composition.
- Fullscreen preview.
- Pixel inspection.

Zoom:

- 25%.
- 50%.
- 100%.
- 200%.
- 400%.
- Custom.

Preview quality:

- Full.
- Half.
- Quarter.
- Adaptive.

Adaptive mode must display its actual preview resolution.

Do not secretly lower quality and misrepresent the output.

Avoid the issue where the video becomes pixelated during playback and returns to full quality only when paused.

Implement:

- Before/after switching.
- Split comparison.
- Side-by-side comparison.
- Original/enhanced playback.
- Synchronized seeking.

Maintain composition aspect ratio.

Use a large dedicated preview.

The user must be able to inspect details at 100% zoom and above.

---

# PART VII — COLOR GRADING AND AI ENHANCEMENT

## 48. LIVE PROFESSIONAL COLOR GRADING

Implement an optimized color processing engine.

Prefer GPU shaders and consistent processing math between preview and final export.

Controls:

- Exposure.
- Brightness.
- Contrast.
- Saturation.
- Vibrance.
- Temperature.
- Tint.
- Highlights.
- Shadows.
- Whites.
- Blacks.
- Gamma.
- Lift.
- Gain.
- RGB curves.
- Hue versus saturation.
- Hue versus hue.
- Selective color.
- Color balance.
- Sharpening.
- Clarity.
- Bloom.
- Dehaze.
- Vignette.

Support .cube LUT import.

Provide LUT intensity adjustment.

Where feasible, include:

- Histogram.
- Waveform.
- RGB parade.
- Vectorscope.

### Critical requirement

Every ordinary grading adjustment must update the visible preview immediately.

Do not restart the decoder every time a slider changes.

Do not require Render AI Preview for brightness, contrast, saturation, LUTs or ordinary color adjustments.

If a processed AI sample already exists, apply live grading on top of it.

Do not rerun Real-ESRGAN or RIFE because a color slider moved.

Validate preview-to-export color consistency.

---

## 49. PROFESSIONAL GAMING PRESETS

Create actual tuned presets rather than random combinations of filters.

Dead by Daylight:

- Clean Visibility.
- Cinematic Fog.
- Dark Cinematic.
- Sharp Detail.
- Natural Competitive.

Fortnite:

- Vibrant Clean.
- Competitive.
- Cinematic.
- High Detail.

Rocket League:

- Crisp Arena.
- Clean Motion.
- Vibrant Arena.

Call of Duty:

- Clean Combat.
- Cinematic.
- Controlled Contrast.

Universal:

- Natural Clean.
- Soft Cinematic.
- High Contrast.
- Neutral Detail.
- Custom.

Additional optional Shinji-branded creative looks:

- Captain Gold.
- Obsidian.
- Sakanade Violet.
- Midnight.
- Golden Dusk.

These creative looks must be optional.

Do not automatically apply anime-inspired colors to gameplay footage.

Document actual parameter values.

Test presets against representative footage.

Allow:

- Save.
- Rename.
- Duplicate.
- Import.
- Export.
- Reset.
- Adjust intensity.

---

## 50. REAL-ESRGAN AI ENHANCEMENT

Integrate genuine Real-ESRGAN inference.

Prefer efficient native Vulkan runtime where supported.

Provide:

- AI upscaling.
- Original resolution restoration.
- 2× upscaling.
- 4× upscaling.
- Target resolution processing.
- Detail restoration.
- Denoising.
- Compression artifact reduction.
- Controlled sharpening.

Model categories where available:

- Realistic games.
- Real-world footage.
- Stylized games.
- Anime and illustration.

Output:

- Original.
- 1080p.
- 1440p.
- 4K.
- Custom.

Quality modes:

- Fast.
- Balanced.
- High Quality.
- Maximum Detail.

Implement:

- Hardware detection.
- GPU selection.
- Model reuse.
- Model caching.
- Tile processing.
- VRAM-aware settings.
- Optional precision modes where supported.
- Out-of-memory recovery.
- Cancellation.
- Progress reporting.

Do not invent model capabilities.

Avoid artificial textures, excessive sharpening and temporal flicker.

Make AI enhancement optional.

Do not automatically enable it merely because the user selects Maximum Quality.

---

## 51. AI SUPERSAMPLING

Implement optional AI supersampling.

Evaluate:

- Original source.
- Conventional resizing.
- Direct AI restoration.
- AI upscale.
- AI upscale followed by high-quality downsampling.

Use high-quality downsampling filters.

Measure whether supersampling improves the actual visible result.

Avoid:

- Temporal flicker.
- Halos.
- Artificial texture.
- HUD distortion.
- Excessive rendering time for negligible improvement.

Do not claim supersampling always improves quality.

---

## 52. RIFE FRAME INTERPOLATION

Integrate genuine RIFE inference.

Support:

- 30 to 60 FPS.
- 30 to 120 FPS.
- 60 to 120 FPS.
- Other supported conversions.

High-frame-rate local masters are allowed.

TikTok delivery files must respect the supported requirements of the selected upload path.

Provide:

- Scene-cut detection.
- Duplicate-frame detection.
- Motion artifact handling.
- GPU selection.
- Model selection where supported.
- Quality settings.
- Accurate timestamps.
- Audio synchronization.

Do not interpolate genuine 60 FPS footage unnecessarily when the target is already 60 FPS.

Clearly distinguish:

- Source FPS.
- Estimated unique frame rate.
- Interpolation status.
- Output FPS.
- Verified TikTok delivery FPS.

Do not claim 120 FPS delivery merely because the local file is labeled 120 FPS.

---

## 53. PROFESSIONAL RSMB-INSPIRED MOTION BLUR

Use f0e/blur as an implementation reference.

The objective is movement-aware motion blur comparable in appearance to professional gaming edits.

Provide three modes:

### Fast

Temporal frame blending.

Low processing cost.

Clearly communicate potential ghosting.

### Balanced

Optical-flow or motion-aware processing where supported.

### High Quality

Interpolation-assisted shutter-weighted temporal sampling with scene-cut protection.

Controls:

- Blur strength.
- Shutter angle.
- Sample count.
- Motion sensitivity.
- Scene-cut protection.
- Quality.

Shutter presets:

- 90 degrees.
- 180 degrees.
- 270 degrees.
- 360 degrees.

Protect static regions.

Minimize:

- Ghosting.
- Double images.
- Scene-cut smearing.
- HUD distortion.
- Text distortion.

Do not implement a generic Gaussian blur and call it RSMB.

This must be an independently developed effect, not a claim of identical proprietary processing.

---

## 54. RENDER AI PREVIEW

Implement a dedicated Render AI Preview button.

Render a real playable sample, normally 1–5 seconds.

The user should be able to choose the sample range.

Include the current:

- AI model.
- Upscaling.
- Restoration.
- Supersampling.
- Frame interpolation.
- Motion blur.
- Denoising.
- Sharpening.
- Composition.
- Live grading.

Render only the currently selected preset.

Do not render every preset automatically.

Do not require AI rendering for ordinary color adjustments.

Provide:

- Processing progress.
- Actual rendered resolution.
- Actual FPS.
- Sample duration.
- Processing speed.
- GPU usage.
- VRAM usage.
- Cancel.

Use dependency-aware caching.

Changing saturation must not rerun upscaling.

Changing filename must not invalidate preview processing.

Changing export bitrate must not unnecessarily rerun AI.

Cache keys should include relevant:

- Source identity.
- Trim range.
- Composition.
- Model version.
- Enhancement parameters.
- Processing resolution.
- Frame rate.

When an AI preview becomes outdated, clearly identify which effects are not yet reflected.

Never deceive the user into thinking an unprocessed preview represents the final enhanced output.

---

# PART VIII — SHINJI QUALITY ENGINE

## 55. QUALITY ENGINE ARCHITECTURE

Create the Shinji Quality Engine, abbreviated SQE.

This is the application's most important new technical component.

It must be independent from the recording engine and UI.

Core responsibilities:

- Source analysis.
- Intelligent recommendations.
- Stream preservation.
- Frame timing.
- Color management.
- Encoding.
- Container processing.
- Audio handling.
- Validation.
- Benchmarking.
- Method versioning.

Every method must be individually testable.

Use compatible open-source components from the investigated repositories where appropriate.

Prioritize this engine before advanced decorative features.

---

## 56. AUTOMATIC VIDEO SOURCE ANALYSIS

Use FFprobe and relevant compatible tools.

Extract:

- Video codec.
- Audio codec.
- Width and height.
- Aspect ratio.
- Nominal FPS.
- Average FPS.
- Frame timing.
- Frame count.
- Duration.
- Bitrate.
- File size.
- Pixel format.
- Bit depth.
- Color primaries.
- Transfer characteristics.
- Matrix coefficients.
- Color range.
- HDR metadata.
- Audio sample rate.
- Audio channels.
- Available tracks.

Where practical, estimate:

- Motion complexity.
- Duplicate frames.
- Compression artifacts.
- Noise.
- Sharpness.
- Fine detail.
- Dark scene quality.

Recommend processing based on actual analysis.

Examples:

- High-quality compatible footage: avoid unnecessary re-encoding.
- Low-resolution footage: offer AI enhancement.
- 30 FPS footage: offer genuine interpolation.
- Genuine 60 FPS footage: preserve existing motion.
- HDR source: offer appropriate color conversion.
- Excessive noise: offer mild restoration.
- Over-sharpened footage: avoid additional sharpening.

Explain recommendations in understandable language.

---

## 57. AUTO QUALITY MODE

This is the default export mode.

Automatically select a reliable, compatible preparation pipeline.

The user should not need to understand advanced encoding.

Avoid processing that cannot provide a meaningful benefit.

Examples:

- Preserve an already compatible source.
- Convert incompatible audio without re-encoding compatible video.
- Re-encode only when editing or compatibility requires it.
- Preserve genuine source frame rate.
- Recommend optional AI enhancement when appropriate.

Explain the selected processing path.

Do not silently enable expensive AI effects.

Do not assume maximum bitrate or maximum resolution always produces better TikTok playback.

---

## 58. SHINJI TURBO

Purpose:

- Fast processing.
- Original quality preservation.
- Minimal unnecessary re-encoding.

Use compatible stream-copy and remuxing.

Investigate reusable components from:

- Open Quality Method.
- TK Optimize.
- Other compatible public implementations.

Preserve:

- Original video payload where possible.
- Audio where compatible.
- Frame timing.
- Color metadata.
- Duration.

Validate resulting files.

If cropping, grading or AI effects change the actual pixels, explain that video re-encoding becomes necessary.

Do not describe modified pixel data as lossless stream copying.

---

## 59. SHINJI SAFE 60

Purpose:

Reliable, standards-compliant TikTok delivery.

Initial configuration:

- MP4.
- H.264 High Profile.
- 1080×1920 vertical.
- Constant 60 FPS where appropriate.
- AAC-LC audio.
- 48 kHz.
- YUV 4:2:0.
- Correct SDR BT.709 color information.
- Fast-start MP4.
- Compatible keyframe interval.

Preserve 30 FPS when the source is 30 FPS and interpolation is not requested.

Retain this method as a permanent offline fallback.

Do not claim it guarantees 60 FPS playback on every TikTok viewer.

---

## 60. SHINJI STUDIO

Purpose:

Higher-quality encoding for detailed gameplay.

Provide:

- High-quality x264 encoding.
- Compatible hardware encoder alternatives.
- Appropriate rate control.
- High-quality scaling.
- Accurate color handling.
- Optional mild denoising.
- Controlled sharpening.
- 1080p and 1440p preparation.
- Optional AI enhancement.

Use benchmark results to determine default settings.

Prioritize visible detail, motion and clean textures.

---

## 61. SHINJI MAXIMUM QUALITY

Purpose:

Create a high-quality local master and suitable TikTok delivery file.

Support:

- 1440p.
- 4K.
- AI enhancement.
- Supersampling.
- RIFE.
- Motion blur.
- High-quality encoding.

Where necessary, produce separate:

1. Archive master.
2. TikTok-compatible delivery file.

Avoid unnecessary intermediate lossy compression.

Do not claim TikTok will preserve the full 4K master.

---

## 62. SHINJI EXPERIMENTAL LAB

Create an optional isolated research environment.

Investigate publicly documented:

- Alternative compatible encoding configurations.
- Stream-preservation techniques.
- Container processing.
- Frame timing.
- High-resolution preparation.
- Color preservation.
- Metadata integrity.
- Alternative upload preparation.

Require:

- Structural validation.
- Complete decoding.
- Frame timing validation.
- Audio validation.
- Clearly documented limitations.

Never enable an untested method by default.

Do not generate deliberately corrupted files or misleading metadata.

Do not bypass platform authentication, security or account restrictions.

Separate locally valid output from actual platform-verified delivery.

---

## 63. INITIAL ENCODING PRESETS

These are benchmark starting points, not guaranteed optimal configurations.

### Standard 1080p60

- 1080×1920.
- MP4.
- H.264.
- 60 FPS where appropriate.
- Approximately 12–20 Mbps in bitrate-controlled mode.
- CRF approximately 18–20 in applicable CPU quality mode.
- AAC-LC.
- 48 kHz.
- Approximately 192 kbps audio.
- YUV 4:2:0.
- SDR BT.709.

### Studio 1440p60

- 1440×2560.
- Compatible H.264 or HEVC configuration.
- 60 FPS.
- Approximately 20–35 Mbps in bitrate-controlled mode.
- CRF approximately 16–19 where applicable.
- High-quality scaling.
- AAC audio.
- Correct color metadata.

### 4K Master

- 2160×3840.
- Source-dependent frame rate.
- H.264, HEVC or AV1 depending on selected profile.
- High-quality rate control.
- Approximately CRF 14–18 where applicable.
- Optional AI enhancement.

Do not combine incompatible rate-control settings.

Correctly implement:

- CQP.
- CQ.
- CRF.
- Target bitrate.
- Supported encoder-specific controls.

Include presets for:

- 720p compatibility.
- 1080p30.
- 1080p60.
- 1440p60.
- 4K master.
- Original quality remux.
- Custom.

---

## 64. GAME-SPECIFIC QUALITY PROFILES

### Dead by Daylight

Prioritize:

- Shadow detail.
- Fog.
- Foliage.
- Character visibility.
- Dark scene compression.
- Controlled sharpness.

Avoid crushed blacks and excessive artificial noise.

### Fortnite

Prioritize:

- Clean textures.
- Color accuracy.
- Motion.
- HUD readability.
- Defined outlines.

Avoid oversaturation.

### Rocket League

Prioritize:

- Fast-moving cars.
- Ball visibility.
- Arena details.
- Smooth motion.
- Clean edges.

Avoid excessive motion blur.

### Call of Duty

Prioritize:

- High-motion footage.
- Smoke and particles.
- Texture preservation.
- Controlled contrast.
- Highlight and shadow accuracy.

Use game profiles to influence recommendations rather than blindly applying heavy filters.

---

## 65. UNIFIED PROCESSING PIPELINE

Build a coordinated processing graph.

Potential stages:

1. Input probing.
2. Decoding.
3. Frame timing normalization.
4. Color preparation.
5. Composition.
6. Optional restoration.
7. Optional AI upscaling.
8. Optional interpolation.
9. Optional motion blur.
10. Color grading.
11. Final scaling.
12. Audio processing.
13. Encoding.
14. Container creation.
15. Validation.

Choose processing order based on effect dependencies and measured results.

Avoid unnecessary stages.

Avoid:

- Repeated lossy encoding.
- Repeated decoding.
- Repeated scaling.
- Repeated GPU transfers.
- Repeated model initialization.
- Unbounded frame accumulation.

Prefer streaming pipelines and bounded queues.

Do not generate thousands of PNG frames by default.

Where a third-party runtime requires image sequences, isolate and optimize that limitation.

---

## 66. MODULAR QUALITY METHOD MANAGER

TikTok changes its processing behavior.

Do not hardcode one supposedly permanent method.

Each method must define:

- ID.
- Name.
- Version.
- Source references.
- Input compatibility.
- Output compatibility.
- Processing stages.
- Parameters.
- Validation requirements.
- Last tested date.
- Known limitations.
- Fallback.

Statuses:

- Stable local processing.
- Platform-tested.
- Experimental.
- Needs verification.
- Deprecated.
- Failed.

A locally valid file does not prove successful TikTok quality retention.

Support versioned configuration updates.

Use verified update packages.

Never download and execute arbitrary remote scripts.

Maintain a reliable offline fallback.

---

# PART IX — TIKTOK UPLOAD AND QUALITY VERIFICATION

## 67. UPLOAD WORKFLOW

Use official browser upload as the default.

https://www.tiktok.com/upload

https://www.tiktok.com/tiktokstudio

After export, provide:

- Open Video.
- Open Export Folder.
- Copy File Path.
- Open TikTok Upload.
- Open TikTok Studio.
- Copy Caption.

Optional features:

- Caption drafts.
- Saved hashtags.
- Cover-frame selection.
- Upload checklist.

Investigate direct posting only if the application meets official eligibility and approval requirements.

Do not require TikTok authentication for local functionality.

Do not collect passwords.

Do not extract browser cookies.

Do not bypass CAPTCHA.

Do not use unauthorized private APIs.

Never publish without explicit user consent.

---

## 68. SHINJI VERIFY

Create a genuine quality checker.

Support:

- Local media inspection.
- Export inspection.
- Side-by-side comparisons.
- Import of legitimately obtained delivered video renditions.
- TikTok post URL inspection where authorized interfaces support it.

Display verified:

- Resolution.
- Codec.
- FPS.
- Frame count.
- Bitrate.
- Duration.
- File size.
- Color information.
- Audio information.

Maintain separate fields for:

- Original recording.
- Enhanced master.
- Delivery file.
- Actual verified delivered rendition.

If post-delivery quality cannot be obtained, display Not Verified.

Never invent quality measurements.

Do not infer playback quality from the uploaded source.

---

## 69. AUTOMATED QUALITY BENCHMARKING

Integrate appropriate techniques from:

- Open Quality Method.
- Netflix VMAF.
- FFmpeg.
- Compatible validation repositories.

Allow one source clip to generate controlled comparison candidates.

Compare:

- Original.
- Turbo.
- Safe 60.
- Studio.
- Maximum Quality.
- H.264.
- HEVC.
- CPU encoding.
- Hardware encoding.
- 1080p.
- 1440p.
- 4K.
- AI restoration.
- Supersampling.
- Interpolation.
- Motion blur.

Do not automatically generate every possible combination.

Use manageable test matrices.

Measure:

- Processing time.
- File size.
- Bitrate.
- Frame count.
- Frame timing.
- Decode integrity.
- PSNR.
- SSIM.
- VMAF where meaningful.
- Color differences.
- Duplicate frames.
- Visual quality.

Align frames and normalize resolution before objective comparisons.

Do not assume VMAF alone can determine whether creative grading or AI-generated detail looks better.

---

## 70. CONTROLLED TIKTOK RETENTION TESTS

Allow users to compare export methods through actual test uploads.

Generate controlled export candidates.

Keep source content and relevant conditions consistent where practical.

Record:

- Method.
- Method version.
- Source properties.
- Export settings.
- Upload route.
- Upload date.
- Delivered resolution where verified.
- Delivered FPS where verified.
- Delivered bitrate where verified.
- Viewing device.
- Observed visual quality.
- Time since upload.

Support comparison checkpoints:

- Initial processing.
- 24 hours.
- 72 hours.
- 7 days.

Where practical, compare playback from different authorized devices or viewers.

Do not assume cached creator playback represents everyone.

Store results in a local benchmark database.

Recommend methods based on evidence rather than unsupported claims.

Never automatically publish benchmark videos.

---

# PART X — PRODUCTION AND PERFORMANCE

## 71. RENDER QUEUE

Implement:

- Add jobs.
- Reorder pending jobs.
- Remove pending jobs.
- Start queue.
- Pause where supported.
- Resume where supported.
- Cancel.
- Retry.
- Batch export.
- Job-specific output folders.
- Export history.

Save immutable settings for each job.

Display actual:

- Current stage.
- Progress.
- Current frame.
- Total frames.
- Processing FPS.
- Elapsed time.
- Estimated remaining time.
- CPU utilization.
- GPU utilization.
- VRAM usage.

Generate ETA values from measured throughput.

Do not simulate progress.

Recover interrupted queue state safely where practical.

Clean up temporary files without deleting originals.

---

## 72. GPU AND CPU OPTIMIZATION

Use Kairos performance as the recording baseline.

Implement:

- Hardware decoding.
- Hardware encoding.
- GPU texture reuse.
- Reduced CPU/GPU transfers.
- Asynchronous processing.
- Bounded queues.
- Frame caching.
- AI model reuse.
- VRAM-aware tiling.
- GPU-aware batching.
- Resource cleanup.
- Efficient thumbnails.
- Configurable processing concurrency.

Do not repeatedly reload models.

Do not use unnecessary background GPU resources.

Do not silently lower export quality to improve speed.

If a process is slow, profile and identify the bottleneck.

---

## 73. PERFORMANCE MODES

### Gaming Priority

- Prioritize recording.
- Reduce unnecessary previews.
- Restrict AI jobs.
- Pause decorative animation.
- Prevent background rendering from severely affecting gameplay.

### Balanced

- Normal preview.
- Moderate processing.
- Sensible GPU allocation.

### Maximum Performance

- Higher rendering throughput.
- Appropriate GPU utilization.
- Safe concurrency.

### Low Power

- Lower background activity.
- Limited processing concurrency.
- Reduced preview resource consumption.

Allow switching modes without destabilizing recording.

---

## 74. PERFORMANCE BENCHMARKS

Measure:

- Idle CPU usage.
- Idle GPU usage.
- Idle RAM.
- Peak RAM.
- Peak VRAM.
- Capture-related game FPS impact.
- Dropped recording frames.
- Encoding load.
- Preview playback FPS.
- Preview frame time.
- AI inference throughput.
- Rendering duration.
- Temporary disk usage.

Test:

- 10-second clips.
- 15-second clips.
- 30-second clips.
- 60-second clips.

Establish measurable targets based on available hardware.

Do not promise universal rendering speed.

Document regressions compared with the original Kairos baseline.

---

# PART XI — LOCAL STORAGE, SECURITY AND DISTRIBUTION

## 75. LOCAL STORAGE AND PRIVACY

All essential functionality must remain local.

No mandatory:

- Cloud processing.
- External AI API.
- Account.
- Subscription.
- Remote storage.
- Telemetry.

Store locally:

- Clips.
- Screenshots.
- Projects.
- Presets.
- AI models.
- Benchmark results.
- Settings.
- Logs.
- Export history.
- Preview cache.

Provide:

- Configurable storage locations.
- Cache limits.
- Temporary file cleanup.
- Disk warnings.
- Settings backup.
- Settings restore.
- Project recovery.

Never delete original footage without explicit authorization.

---

## 76. LOCALIZATION AND ACCESSIBILITY

Support:

- English.
- Arabic.
- Right-to-left layout.
- Localized errors.
- Localized installer.
- Keyboard navigation.
- Visible focus indicators.
- Accessible labels.
- Sufficient contrast.
- Reduced motion.
- UI scaling.

Keep translations outside processing logic.

Ensure Arabic text displays correctly in controls, captions and exported overlays where supported.

Do not rely exclusively on color to indicate errors or recording states.

---

## 77. ERROR HANDLING AND SECURITY

Handle:

- Unsupported codecs.
- Corrupted files.
- Missing files.
- GPU initialization failure.
- Driver incompatibility.
- Insufficient VRAM.
- Insufficient disk space.
- Worker crashes.
- Failed AI model loading.
- Interrupted recording.
- Interrupted export.

Use argument-safe process execution.

Do not concatenate unsafe user input into shell commands.

Validate file paths.

Write exports to temporary files.

Promote them to final output only after validation.

Show clear errors describing:

- What failed.
- Why it failed where known.
- Whether original footage is safe.
- Available corrective actions.

Never display success when processing failed.

---

## 78. DIAGNOSTICS

Provide actual:

- Application version.
- Recording engine version.
- FFmpeg version.
- GPU information.
- Hardware encoders.
- Hardware decoders.
- Vulkan status.
- Installed models.
- Worker status.
- Storage locations.
- Relevant error logs.

Provide Export Diagnostic Report.

Exclude passwords, tokens and unnecessary personal information.

---

## 79. WINDOWS INSTALLER

Deliver a complete installable application.

Reuse suitable Kairos installer infrastructure.

Bundle compatible:

- Required native runtimes.
- OBS components.
- FFmpeg.
- FFprobe.
- Native AI inference runtimes.
- Required supporting libraries.
- Default themes.
- Original licensed branding assets.

Provide optional AI model packages where appropriate.

Each package must contain:

- Source URL.
- Version.
- Size.
- SHA-256 checksum.
- License.
- Installation status.

After installation, AI processing must operate offline.

Ordinary users must not manually install:

- Python.
- PyTorch.
- CUDA Toolkit.
- Git.
- FFmpeg.
- Visual Studio.
- Model files.

Deliver:

- Shinji.exe.
- Shinji-Setup.exe.
- Application icon.
- Start Menu shortcut.
- Optional desktop shortcut.
- Uninstaller.
- Repair capability where practical.
- Portable build where compatible.

Sign binaries when an appropriate certificate is available.

Do not fabricate signing status.

Preserve user recordings during uninstall unless explicitly requested otherwise.

---

## 80. UPDATE SYSTEM

Provide optional safe updates.

Requirements:

- No mandatory internet connection.
- No updates during active recording.
- No updates during active rendering.
- Verified packages.
- Release notes.
- Version information.
- User-controlled installation.
- Rollback where practical.

Separate:

- Application updates.
- AI model updates.
- Quality method configuration updates.

Do not execute arbitrary remotely downloaded scripts.

---

# PART XII — TESTING AND DEVELOPMENT EXECUTION

## 81. FUNCTIONAL TESTING

Building successfully does not prove functionality.

Test the actual application.

### Recording tests

- Game capture.
- Window capture.
- Display capture.
- Hardware encoding.
- Encoder fallback.
- Replay saving.
- Automatic buffering.
- Audio separation.
- Hotkeys.
- Screenshots.
- Recording recovery.
- Multi-monitor movement.

### Editor tests

- Playback.
- Seeking.
- Frame stepping.
- Trimming.
- Splitting.
- Cropping.
- Zoom.
- Pan.
- Undo.
- Redo.
- Project reopening.
- Composition export.
- Audio synchronization.

### Enhancement tests

- Real-ESRGAN.
- RIFE.
- Motion blur.
- Supersampling.
- Model loading.
- Cancellation.
- Scene-cut protection.
- VRAM recovery.
- Live grading.
- Preview consistency.
- Cache invalidation.

### TikTok engine tests

- Turbo stream preservation.
- H.264 encoding.
- HEVC encoding.
- Valid MP4.
- Frame timing.
- Color metadata.
- Audio compatibility.
- Full decoding.
- Duration preservation.
- Fallback behavior.

### Interface tests

- Window resizing.
- High-DPI scaling.
- Multiple monitors.
- Wallpaper positioning.
- Text readability.
- Theme switching.
- Arabic layout.
- Keyboard navigation.
- Reduced motion.
- Startup behavior.
- No overlapping controls.
- No placeholder buttons.

### Installer tests

- Clean installation.
- Launch.
- Bundled dependencies.
- Optional model setup.
- Offline operation.
- Uninstallation.
- Source file preservation.

Do not mark hardware-dependent tests as passed when the required hardware or game is unavailable.

Mark them as requiring manual verification.

---

## 82. REQUIRED DEVELOPMENT MILESTONES

Do not implement all features simultaneously.

### Milestone 0 — Research and baseline

- Create the project workspace.
- Initialize Git.
- Investigate repositories.
- Verify licenses.
- Build original Kairos.
- Test upstream functionality.
- Establish baseline performance.
- Select final architecture.
- Create dependency manifest.

Acceptance:

A documented, working recording foundation.

### Milestone 1 — Shinji foundation and design system

- Establish independent Shinji application.
- Preserve recording functionality.
- Implement original branding.
- Implement core design tokens.
- Implement navigation.
- Implement approved Home wallpaper.
- Implement persistent settings.
- Verify application startup.
- Verify recording and replay.

Acceptance:

A working independent Shinji application with recognizable branding and reliable recording.

Do not spend excessive time on decorative animations during this milestone.

### Milestone 2 — Shinji Quality Engine

- Implement FFprobe analysis.
- Implement shared media processing.
- Implement Auto Quality.
- Implement Turbo.
- Implement Safe 60.
- Implement Studio.
- Implement validation.
- Implement basic TikTok Studio.
- Implement benchmark candidates.
- Implement official browser upload workflow.

Acceptance:

Real footage can be processed into valid TikTok-ready outputs.

### Milestone 3 — Library and Editor

- Preserve compatible library functionality.
- Implement media playback.
- Implement timeline.
- Implement editing.
- Implement portrait composition.
- Implement zoom and pan.
- Implement captions and overlays.
- Implement comparison preview.

Acceptance:

Users can record, edit and export without external editing software.

### Milestone 4 — AI and professional enhancement

- Implement live color grading.
- Integrate Real-ESRGAN.
- Integrate RIFE.
- Implement supersampling.
- Implement motion blur.
- Implement AI previews.
- Implement processing cache.

Acceptance:

Enhancement genuinely processes footage and accurately appears in the exported result.

### Milestone 5 — Advanced TikTok functionality

- Implement Maximum Quality.
- Implement method versioning.
- Implement Experimental Lab.
- Implement benchmark database.
- Implement Quality Checker.
- Complete Production queue.

Acceptance:

Users can compare methods and inspect measured output properties.

### Milestone 6 — Final design and performance

- Complete detailed page designs.
- Refine the captain theme.
- Implement wallpaper customization.
- Implement optional startup animation.
- Complete Arabic localization.
- Profile CPU and GPU usage.
- Optimize rendering.
- Fix interface regressions.
- Improve accessibility.
- Verify multi-monitor behavior.

Acceptance:

Shinji looks and behaves like professional finished software without unnecessary performance overhead.

### Milestone 7 — Packaging and release

- Complete installer.
- Bundle required dependencies.
- Verify model installation.
- Verify offline operation.
- Perform release tests.
- Complete documentation.
- Generate release artifacts.

Acceptance:

Shinji can be installed and used independently.

Do not advance through unresolved critical failures.

---

## 83. GIT AND DEVELOPMENT SAFETY

Create a working Git checkpoint after every verified milestone.

Commit stable functionality before major changes.

Do not randomly replace working systems.

Do not remove established features without documenting a technical reason.

Do not modify unrelated projects.

Do not access AizenCoder.

Do not perform destructive wildcard deletions.

Use dedicated project and temporary directories.

If a regression occurs:

1. Identify the cause.
2. Fix the relevant change.
3. Re-run tests.
4. Revert the specific faulty change if necessary.
5. Preserve unrelated work.

Never conceal broken functionality.

---

## 84. PERSISTENT PROJECT DOCUMENTATION

Create and maintain:

- SHINJI_MASTER_SPEC.md.
- CLAUDE.md.
- AGENTS.md.
- README.md.
- SOURCE_AUDIT.md.
- ARCHITECTURE.md.
- DESIGN_SYSTEM.md.
- ASSET_MANIFEST.md.
- DEPENDENCIES.md.
- DEVELOPMENT_PROGRESS.md.
- TIKTOK_METHODS.md.
- BENCHMARKS.md.
- TEST_RESULTS.md.
- KNOWN_LIMITATIONS.md.
- CHANGELOG.md.
- THIRD_PARTY_NOTICES.md.

Save this complete specification as SHINJI_MASTER_SPEC.md.

Create CLAUDE.md containing essential project rules and references to the full specification.

Create DESIGN_SYSTEM.md documenting:

- Approved visual direction.
- Color tokens.
- Typography.
- Spacing.
- Components.
- Page layouts.
- Artwork positioning.
- Animation restrictions.
- Accessibility.
- Theme behavior.

Create ASSET_MANIFEST.md documenting:

- Asset filename.
- Purpose.
- Source.
- License or permitted-use status.
- Resolution.
- Supported placement.

At every resumed development session, inspect:

- CLAUDE.md.
- DEVELOPMENT_PROGRESS.md.
- KNOWN_LIMITATIONS.md.
- Current Git status.
- Recent successful test results.

Do not lose the original specification during context compaction.

---

## 85. FINAL NON-NEGOTIABLE ACCEPTANCE CHECKLIST

Shinji is not complete until the applicable requirements are verified.

### Application

- Completely independent.
- Native-feeling desktop application.
- Installable.
- Works offline.
- No mandatory account.
- No fake controls.
- Persistent settings.
- Multi-monitor support.

### Design

- Original Shinji branding.
- Approved long-haired captain artwork.
- Correct wallpaper placement.
- Professional purple, gold and charcoal theme.
- Consistent interface.
- Readable typography.
- Resizable layout.
- No overlapping controls.
- No unnecessary animation overhead.
- Clean professional editor.

### Recording

- Actual gameplay recording.
- Hardware encoding.
- Automatic replay.
- Separate audio tracks where supported.
- Functional hotkeys.
- Safe source storage.
- Reliable capture performance.

### Editing

- Actual video playback.
- Timeline.
- Trimming.
- Composition.
- Zoom.
- Pan.
- Non-destructive editing.
- Live grading.

### Enhancement

- Genuine Real-ESRGAN processing.
- Genuine RIFE interpolation.
- Actual temporal motion blur.
- Optional supersampling.
- Accurate AI previews.
- Responsive processing.
- Cancellation.
- No AI rendering requirement for ordinary grading.

### TikTok

- Working Auto Quality.
- Working Turbo.
- Working Safe 60.
- Working Studio.
- Working Maximum Quality.
- Experimental methods clearly identified.
- Valid output.
- Independent quality measurements.
- No false guarantees of delivered resolution or FPS.

### Production

- Functional render queue.
- Immutable running job settings.
- Real progress.
- Export history in one dedicated location.
- Safe interruption handling.

### Performance

- Measured CPU usage.
- Measured GPU usage.
- Measured VRAM.
- Recording benchmark.
- Rendering benchmark.
- Smooth preview appropriate to hardware.
- No unnecessary background GPU processing.

### Distribution

- Required dependencies handled.
- Optional AI models managed.
- License obligations documented.
- Installer tested.
- User recordings protected.

---

## 86. FINAL EXECUTION INSTRUCTIONS

Do not respond with only a proposed plan.

Do not create mockups instead of implementing the application.

Do not use fake functionality to make the interface appear complete.

Do not rebuild reliable recording technology without justification.

Do not introduce unnecessary frameworks.

Do not sacrifice performance for appearance.

Do not sacrifice quality for speed without explaining the trade-off.

Do not claim that Decoy's proprietary processing method has been reproduced unless legitimately available source code or sufficient verified evidence supports that claim.

Do not claim TikTok delivers 4K, 60 FPS or 120 FPS simply because a local export uses those settings.

Start by inspecting the current workspace.

Create the independent Shinji repository.

Clone and investigate the specified public source repositories.

Verify their actual implementations and licenses.

Build and test Kairos.

Establish the first working Shinji recording build.

Implement the approved original visual identity and local wallpaper support.

Develop the Shinji Quality Engine.

Proceed through the remaining milestones in the required order.

Use the supplied long-haired Shinji Hirako artwork exactly as provided for the user's personal theme.

Maintain the charcoal, muted purple and captain-gold design language throughout the application.

Make sensible engineering decisions independently and document them.

Ask the user only when unavoidable permissions, missing assets or hardware-dependent verification prevent further progress.

At every completed milestone, report:

- What was implemented.
- Which source components were reused.
- What was actually tested.
- What passed.
- What failed.
- What remains unverified.
- Current performance measurements.
- Relevant screenshots of the actual running application where available.
- How to launch the current build.

Never fabricate results.

The final product must feel like a complete, carefully engineered desktop application rather than a collection of unrelated tools.

Its identity must be unmistakably SHINJI.

Its primary purpose must remain exceptional gameplay recording, professional video enhancement and the best TikTok quality that can actually be measured and demonstrated.

SHINJI

CAPTURE. ENHANCE. CREATE.
