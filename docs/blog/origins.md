# From PopkaStudio to Extron GUI Studio

[Developer blog](README.md) · December 2026 · Core

How many hardware dependencies should it take to select a button on a blank page?

In the original PopkaStudio, choosing a board was part of starting a project. The [core audit](../POPKA_CORE_AUDIT.ru.md) found that importing editor modules requested board information, loading state applied watch migrations and calculating layer bounds involved the WebAssembly engine. All three made sense for the devices PopkaStudio supported. A contributor opening our Home sample needed none of them.

## What came across

The original editor already had a useful answer to a different question. How do you move between arranging a screen, inspecting connections and trying the result without losing your place? Its Edit, Map and Try interactions gave us a starting point. We kept the full-window canvas, floating panels and layer tree. In Studio, Design and Logic share the selection. Try runs from either.

![The Restaurant sample in the WPF editor, with Mute selected](../screenshots/studio-home-design-light.png)

*Studio 0.3.6 with the Restaurant sample.*

The implementation changed. [Document](../../desktop/Core/Model/Document.cs) owns the project. [EditorSession](../../desktop/Core/Editing/EditorSession.cs) holds the current selection and preview. [CanvasRenderer](../../desktop/Canvas/Rendering/CanvasRenderer.cs) draws the screen. Opening Home requires a profile, a page and its layers. The [sample](../../studio/extron/home.json) describes all three.

## Two references for two questions

For interaction decisions, we can still run [the preserved PopkaStudio revision](https://github.com/Elguajo/Extron-GUI-Studio/tree/6b369e8cd4414bb119d4c65382b450206aab61eb). For file behavior, the test is whether GUI Designer recognizes the exported controls and preserves their identities. That distinction lets us change the inspector without changing what Mute means in a customer project.

On 18 December we [removed the ESP32 workflow](../history/03-004-home-without-boards.md). The next practical barrier was the external export kit. The [Studio build](../../README.md#run-from-source) now lets contributors run Home without that dependency. Try selecting Mute and switching modes. That small interaction crosses all three layers of the new editor.

[Upstream credits](../UPSTREAM_ATTRIBUTION.md) · [Next: the canvas](canvas.md)
