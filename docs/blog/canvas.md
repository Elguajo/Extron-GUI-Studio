# Building a GPU-Accelerated Canvas

[Developer blog](README.md) · December 2026 · Canvas & Rendering

The Audio sample contains only a few controls. Panning it still took **33.4 ms per frame** on a 60 Hz display. Skia accounted for about 7 ms. Even if we could make drawing instantaneous, where was the rest of the frame going?

## Remove one effect

We held the scene and camera motion steady and changed what WPF had to composite. The test machine used a Radeon 780M and 135% Windows scaling.

| Experiment | Observed frame rate |
| --- | ---: |
| Original scene | 30 fps |
| Panel shadows off | 48–55 fps |
| Shadows and canvas off | About 58 fps |
| Cached panels and canvas, shadows visible | About 60 fps |

The floating panels barely changed, yet WPF kept recalculating their blurred shadows as the canvas moved behind them. Caching the panel itself left the effect outside the cache. [Card.cs](../../desktop/Windows/Card.cs) now draws the background, border and shadow into a bitmap when the size changes. Text stays separate.

The dotted grid cost roughly 6 of Skia’s 7 ms. A shader experiment made the CPU path slower, at 19 ms per frame. Reusing a grid image brought the complete Skia draw down to 1.6 ms in the recorded 1440p run. The [renderer](../../desktop/Canvas/Rendering/CanvasRenderer.cs) also replays recorded screen content and refreshes it when preview state changes.

## What the GPU bought us

By then the CPU path was already reaching the display limit. With [GPU rendering](../../desktop/Windows/SkiaSurface.cs), UI-thread drawing time fell from about 2.0 ms to 0.3 ms in a separate comparison. Both paths delivered 60 fps. That leaves more of the frame available for interaction.

## Repeat the comparison

Open [Audio](../../editions/ExtronStudio/samples/Audio.json) in [the editor](../../README.md#run-from-source). Pan in Logic for four seconds. Close the window. In a fresh PowerShell session, force CPU rendering and repeat at the same zoom and window size.

```powershell
$env:JILO_CANVAS = 'cpu'
dotnet run --project desktop/Windows -c Release -- (Resolve-Path editions/ExtronStudio/samples/Audio.json).Path
```

The default path may fall back to CPU. Include the GPU, driver, scaling, refresh rate and any visible differences in your report. A forced CPU run alone cannot establish how fallback behaves on a remote desktop.

[Measurements and rejected approaches](../history/04-005-canvas-speed.md) · [Next: editor modes](modes.md)
