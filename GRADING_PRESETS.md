# Grading presets

Generated from `src/Shinji.Quality/Grading/presets.json` (the values the engine uses). Starting values (2026-11-30), not yet tuned on real gameplay footage: see BENCHMARKS.md. Creative looks are optional and never applied automatically.

Order of operations: white balance → tone curve (shadow lift, highlight roll) → contrast/saturation/gamma/brightness → vibrance → split toning → LUT → vignette; the whole look is then mixed with the original by **Intensity**. Sharpening (CAS) runs after the final scale.

| Game | Look | Purpose | Contrast | Sat. | Gamma | Vibrance | Temp K | Shadow lift | Highlight roll | Vignette | Split tone (shadows / highlights RGB) | Sharpen |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Dead by Daylight | Clean Visibility | Lifts dark areas so survivors and killers stay visible, without crushing blacks. | 1.03 | 1.02 | 1.08 | 0.15 | 6500 | 0.06 | 0 | 0 | — | 0.25 |
| Dead by Daylight | Cinematic Fog | Keeps the fog soft and cool; gentle contrast so fog does not band. | 0.96 | 0.92 | 1 | 0 | 7200 | 0.03 | 0 | 0.25 | — | 0 |
| Dead by Daylight | Dark Cinematic | Moody and contrasty while keeping the highlights from clipping. | 1.08 | 0.9 | 0.95 | 0 | 6000 | 0 | 0.03 | 0.35 | — | 0 |
| Dead by Daylight | Sharp Detail | Foliage and texture detail with controlled sharpening. | 1.04 | 1 | 1 | 0 | 6500 | 0.03 | 0 | 0 | — | 0.45 |
| Dead by Daylight | Natural Competitive | Close to the game, a little more shadow detail. | 1 | 1 | 1.05 | 0 | 6500 | 0.04 | 0 | 0 | — | 0.2 |
| Fortnite | Vibrant Clean | Livelier colour through vibrance (muted colours first) so vivid scenes do not turn neon. | 1.03 | 1.04 | 1 | 0.3 | 6500 | 0 | 0 | 0 | — | 0.2 |
| Fortnite | Competitive | Clear outlines and readable HUD. | 1.06 | 1 | 1 | 0.15 | 6500 | 0.03 | 0 | 0 | — | 0.35 |
| Fortnite | Cinematic | Warmer, softer, filmic. | 1.05 | 0.95 | 1 | 0 | 5900 | 0 | 0.04 | 0.25 | — | 0 |
| Fortnite | High Detail | Clean textures, slight sharpening. | 1.03 | 1 | 1 | 0.1 | 6500 | 0 | 0 | 0 | — | 0.45 |
| Rocket League | Crisp Arena | Defined cars, ball and arena lines. | 1.05 | 1 | 1 | 0.15 | 6500 | 0 | 0 | 0 | — | 0.35 |
| Rocket League | Clean Motion | Fast motion kept clean: little sharpening and no added blur. | 1.02 | 1 | 1 | 0.1 | 6500 | 0 | 0 | 0 | — | 0.15 |
| Rocket League | Vibrant Arena | Bright team colours. | 1.04 | 1.05 | 1 | 0.35 | 6500 | 0 | 0 | 0 | — | 0 |
| Call of Duty | Clean Combat | Readable highlights and shadows in high-motion scenes, smoke kept natural. | 1.04 | 0.98 | 1 | 0 | 6500 | 0.03 | 0.03 | 0 | — | 0.3 |
| Call of Duty | Cinematic | Desaturated, warm, filmic. | 1.06 | 0.9 | 1 | 0 | 6100 | 0 | 0.04 | 0.3 | — | 0 |
| Call of Duty | Controlled Contrast | Compresses the extremes so explosions and dark corners both keep detail. | 1.03 | 1 | 1 | 0 | 6500 | 0.05 | 0.05 | 0 | — | 0 |
| Universal | Natural Clean | A light touch for any game. | 1.02 | 1 | 1 | 0.1 | 6500 | 0 | 0 | 0 | — | 0.15 |
| Universal | Soft Cinematic | Soft highlights and gentle warmth. | 0.97 | 0.95 | 1 | 0 | 6200 | 0 | 0.05 | 0.2 | — | 0 |
| Universal | High Contrast | Punchy contrast. | 1.12 | 1.03 | 1 | 0 | 6500 | 0 | 0 | 0 | — | 0 |
| Universal | Neutral Detail | Colours untouched, detail sharpened slightly. | 1 | 1 | 1 | 0 | 6500 | 0 | 0 | 0 | — | 0.3 |
| Shinji (creative) | Captain Gold | Warm golden highlights. | 1 | 1 | 1 | 0 | 5600 | 0 | 0 | 0.2 | 0/0/0 · 0.06/0.03/-0.05 | 0 |
| Shinji (creative) | Obsidian | Deep, cool, contrasty. | 1.1 | 0.85 | 0.96 | 0 | 6500 | 0 | 0 | 0.35 | 0/0/0.05 · 0/0/0 | 0 |
| Shinji (creative) | Sakanade Violet | Violet shadows, neutral highlights. | 1.04 | 0.95 | 1 | 0 | 6500 | 0 | 0 | 0 | 0.04/0/0.08 · 0/0/0 | 0 |
| Shinji (creative) | Midnight | Cool night blue. | 1.06 | 0.85 | 0.94 | 0 | 7800 | 0 | 0 | 0.3 | — | 0 |
| Shinji (creative) | Golden Dusk | Late-afternoon warmth. | 1 | 1.05 | 1 | 0 | 5200 | 0 | 0.03 | 0 | 0/0/0 · 0.05/0.02/0 | 0 |

Creative looks (Shinji) are optional and never applied automatically. All presets were verified to render with FFmpeg and change the picture (`GradePresetTests`); none has been tuned on real gameplay yet.
