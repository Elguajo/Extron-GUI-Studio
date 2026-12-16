# Extron GUI Studio adaptation plan

**Baseline** `PopaSpinka/PopkaStudio` at `e2b1371` (3.4.1). Build a Windows desktop editor for Extron TouchLink Pro using WPF and C#. Start with the TLP Pro 1025M (1280 × 800) and GUI Designer 1.28.0.7 as the engineering reference. Target the TLP Pro 1035M (1280 × 800) for the first pilot on current hardware. Reach full GUI Designer feature parity for the supported profiles, including editing existing GDLs, before implementing Global Configurator features. [Detailed implementation and parity criteria](EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md)

See the [feasibility assessment and roadmap](EXTRON_FEASIBILITY_AND_ROADMAP.ru.md) for adoption goals, confidence estimates, and the evidence needed to revise them.

## Reuse and replacement

| Area | PopkaStudio evidence | Adaptation |
| --- | --- | --- |
| Workspace | [`index.html`](../studio/web/index.html), [`studio.css`](../studio/web/studio.css), [`main.js`](../studio/web/js/main.js) and [`panels.js`](../studio/web/js/panels.js) implement the palette, layers, split panes, keyboard shortcuts, and property updates. | Reuse the workspace structure, resizeable panes, keyboard event wiring, and generic form helpers where independent. Supply an Extron control palette, page/popup tree, state strip, and property editors driven by control type. Use project-specific terminology and visuals. |
| Canvas interaction | [`stage.js`](../studio/web/js/stage.js) has pan/zoom, coordinate conversion, pointer gestures, selection, overlay, snapping, and a screen map. It reads boxes and anchors from `Engine` and modifies firmware-relative `dx`/`dy`. | Extract and adapt the browser-space transforms, pointer handling, overlays, and rectangular snap rules. Use absolute panel-pixel bounds from the document as the input to drawing, hit-testing, and the inspector. Provide rectangular resize handles and deterministic stacking. Treat the map as a later page/popup overview. |
| Undo and save | [`state.js`](../studio/web/js/state.js) groups gestures and repeated property edits into snapshot history. Its autosave uses revisions and adopts the server copy on HTTP 409. [`studio.py`](../studio/studio.py) writes JSON through a temporary file and `os.replace`. | Reuse the transaction and revision patterns with a different document schema. Keep assets outside history snapshots. Preserve unsaved edits on conflict, surface save failures, and keep save/reopen independent of the export toolchain. |
| Panel and project model | [`screen.js`](../studio/web/js/screen.js) loads ESP32 board metadata at startup. [`state.js`](../studio/web/js/state.js) ties layer kinds and links to watch capabilities, watch-face anchors, and gallery rules. | Replace with an explicit panel profile and a versioned document with a start page, ordered pages, controls, state appearance, and asset references. Add popup definitions, page references and groups in phase 3. Store Extron identity explicitly. |
| Render and simulate | [`engine.js`](../studio/web/js/engine.js) configures an ESP32 firmware build compiled by [`engine/build.sh`](../studio/engine/build.sh). It reads RGBA pixels and control bounds from WASM. [`previews.js`](../studio/web/js/previews.js) starts the same engine for thumbnails. `Stage.tryGo` replays watch taps and swipes. | Replace the renderer and `Try` runtime with a WPF view of the Extron document. Use the same scene data for Edit, state thumbnails, and simulated Preview. Simulate press, release, feedback, sliders, and explicit page/popup scenarios. Preview remains an approximation until compared with GUI Designer snapshots. |
| Hardware, packaging, and language | [`studio.py`](../studio/studio.py) combines project I/O with Arduino build, ESP32 flashing, USB/OTA and board discovery. [`studio/app/main.js`](../studio/app/main.js) is an optional Electron wrapper around that helper. [`i18n.js`](../studio/web/js/i18n.js) provides English/Russian translation. | Exclude firmware, board communication, watch apps, video streaming, upstream auto-update, and the iOS companion from the new runtime. Reuse translation mechanics with new strings. Use a WPF desktop entry point and native file dialogs. |

Retain the PopkaStudio [MIT notice](../LICENSE) for substantial reused code. Keep third-party Extron themes, fonts, and donor packages outside the shipped tree unless their redistribution is authorized. Use the existing local exporter setup for integration tests.

## Architecture choice

Use WPF/XAML for the Windows interface, SkiaSharp for canvas rendering, and keep the .NET 10 document library independent of the UI. Use the PopkaStudio source as a reference for interactions. Keep the JS/Python prototype as a compatibility fixture for the [C# implementation](../desktop/README.ru.md). Call Extron.Adapter directly from the x64 application and isolate the GUI Designer assemblies in its x86 host.

### Data and export contracts

- The editable document owns panel profile, geometry, z-order, state appearance, and stable element keys. Store `Object ID` and, for addressable controls, `Control ID` separately. Editing, reordering, and save/reopen preserve identity. Each duplicate gets its own identity. The initial export scope follows the existing unique-Control-ID validator. GUI Designer supports some intentional ID sharing, which needs separate contract coverage before the editor offers it. [GUI Designer functional study, sections 5–6](https://github.com/Elguajo/AV-GUI-Studio/blob/e65441093852936b5a28556d9b8e5ed36e66a344/docs/research/gui-designer-1.28.md)
- Package the document as EXUI/5 (`manifest.json`, `screen.json`, and assets when supported). Use the pinned adapter libraries and local donor registry. Return diagnostics for the affected objects and surface the converter's independent verification result. Publish output after successful verification to a new file. [Windows converter integration](https://github.com/Elguajo/AV-GUI-Studio/blob/e65441093852936b5a28556d9b8e5ed36e66a344/crates/extron/src/converter.rs#L131) · [EXUI/5 schema and native types](https://github.com/Elguajo/figma-extron-exporter/blob/a0e3d3e04001bf0e6c91ce19586406d48e21deba/docs/exui-v5.md)
- The existing Rust writer demonstrates the core shape, label, button and slider export and emits pages with empty `popups`, `groups` and `assets`. Use the full exporter contract for those later features, with fixture checks, when implementing the fork's adapter. A browser map can show navigation scenarios. The production program's actions and feedback remain configured in GCP or ControlScript. [Existing writer](https://github.com/Elguajo/AV-GUI-Studio/blob/e65441093852936b5a28556d9b8e5ed36e66a344/crates/extron/src/writer.rs#L10) · [GUI Designer and Global Configurator workflow](https://www.extron.com/product/software/guidesigner) · [Extron ControlScript programming guide](https://media.extron.com/public/download/files/progguide/ExtronControlSystemProgrammingUsingPythonB.pdf#page=16)

## Implementation sequence and acceptance

### 1. Verify native GDL export alongside core development

Use the [stage 01 checklist](DEVELOPMENT_ROADMAP.ru.md) to record acceptance. The [adapter](../studio/extron/README.ru.md) reproduced A/B. Proceed with the document and history independently of manual verification.

- Author a small local 1025M fixture with Home, a static label, a shape, a Mute button with distinct Normal/Feedback/Pressed appearances, and a volume slider. Generate its EXUI/5 package using the intended adapter, then use the installed exporter and its donor registry to produce a GDL. Compare normalized control records with the fixture for native types, coordinates, state appearances, and IDs.
- Open the result in GUI Designer and run Verify and Save and Build. Capture a snapshot for the browser renderer and record the exporter and GUI Designer versions. These checks are required for stage 05 editor export acceptance.

### 2. Deliver the editor's core workflow

- Adapt the canvas interactions and add a control palette, ordered layer list, geometry and appearance inspector, plus a state selector and live export diagnostics. Allow creating, selecting, moving, resizing, duplicating, reordering and editing the fixture's native control types. Implement open/save, undo/redo, preview, and export through the same document.
- Accept when a new project created entirely in the editor exports the same native structure as the fixture. A drag is one undo step. Zoom and snapping preserve panel coordinates. Save/reopen and cosmetic Mute edits preserve IDs in both the document and exported GDL. Duplicating Mute allocates a new identity. Native geometry and key pixels match an agreed comparison against GUI Designer's snapshot. Invalid bounds and duplicate IDs identify the affected object and block export.

### 3. Extend the authoring model to rooms with popups

- Add a second page, a reusable Volume popup with explicit references from pages, then popup groups and modal behavior covered by export fixtures. Add native `Level`, dynamic text, and PNG resources once each has a corresponding model, inspector, rendering, and EXUI/5 fixture. Preserve a native touch target when using PNG appearance for a button state.
- Accept when a two-page room layout with a shared popup verifies and builds in GUI Designer. Check popup references, z-order, clipping, and state images. Use the preview to show and hide the popup and inspect visual states.

### 4. Close and verify GUI Designer parity

- Inventory the reference version's project operations, layout tools, native controls and properties, ID rules, resources, templates, snapshots, diagnostics, and build workflow. Track applicable features and verification results per profile. Exercise both authoring from scratch and editing an existing GDL through a round trip with GUI Designer. Require every applicable check to pass before declaring full parity.
- Verify TLP Pro 1025M first, then qualify TLP Pro 1035M before the parity milestone. Add each profile with a compatible donor, a capability declaration, and independent checks. TLP Pro 535M and 835M are expansion candidates.

### 5. Add Global Configurator features after GUI Designer parity

- Test configured updates on a disposable GCP project. Bind a command and feedback to Mute, export a cosmetic revision, update the built layout, then reopen GCP and verify that both bindings survive. Verify commands, feedback, and navigation on a touchpanel and control processor. Use the local selective-update tooling for supported configured-layout revisions.
- Prototype behavior editing and simulation after the parity milestone. Track GUI Designer Verify/Build, GCP reconciliation, and panel execution as separate results.
- Plan **Merge GCP Projects** as a local Studio tool for combining two `.gcpro` projects while keeping each room on its own IPCP. Start with native GCP workflow and format verification, then deliver a read-only preview and conflict report. Enable export to a new `.gcpro` only after a native round trip is verified. Treat moving a touchpanel to another IPCP as a separate migration. [Merge scope and acceptance criteria](EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#merge-gcp-projects)

## Existing evidence and open checks

- The neighboring AV GUI Studio demo already produced an editable 1025M file that GUI Designer 1.28 opened, verified with zero errors/warnings, and saved and built. This is reference evidence for the exporter route. The same study distinguishes the editable layout from the built GDL payload used in GCP. [Local round-trip record](https://github.com/Elguajo/AV-GUI-Studio/blob/e65441093852936b5a28556d9b8e5ed36e66a344/docs/research/gui-designer-1.28.md#131-round-trip-of-a-av-gui-studio-gdl)
- For the neighboring project, an earlier GCP reconciliation attempt was blocked at Import Layout. Feedback retention and touchpanel execution for this fork require their own runs. [Local GCP experiment](https://github.com/Elguajo/AV-GUI-Studio/blob/e65441093852936b5a28556d9b8e5ed36e66a344/docs/research/gui-designer-1.28.md#135-gcp-binding-experiment--blocked)
- The adapter and the browser renderer have yet to be implemented or run in this fork. Browser vs. device fonts, state rendering, popup behavior, compatibility with the available local donor, and GCP behavior are acceptance checks.
