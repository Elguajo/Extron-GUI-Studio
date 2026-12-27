# Developing Jilo and Extron GUI Studio together

Proposal for the first shared operation. [Русская версия](shared-core.ru.md)

## Ownership

| Area | Where changes land |
| --- | --- |
| Jilo | This repository owns the device-independent editor, its UI, settings, examples and releases. |
| Shared operations | Start in a proposed src/Jilo.Core module here, targeting .NET 10 without WPF. Move one proven operation at a time. |
| Extron GUI Studio | Its existing repository owns panel constraints, Extron IDs, GDL, installation and compatibility checks. |

Keep the current Studio implementation authoritative until the first migration passes. A permanent fork would require fixing each operation twice. A third repository would add release coordination before we have two working consumers. Revisit that choice when more consumers or separate maintainers need it.

## Pilot J-001 · Equal horizontal gaps

At [Studio d0be645](https://github.com/Elguajo/Extron-GUI-Studio/blob/d0be645217009671806da495b79c4f38eff027f1/desktop/Core/LayerGeometry.cs#L59-L75), a temporary .NET 10 console project referenced Studio.Core and called LayerGeometry.Space with LayerAxis.Horizontal. SDK 10.0.405 returned the expected X values below. This checks the existing calculation only.

| Input order | X | Width | Expected X |
| --- | ---: | ---: | ---: |
| Right | 100 | 40 | 100 |
| Left | 0 | 20 | 0 |
| Middle | 30 | 30 | 45 |

The span is 140 pixels. Subtract 90 pixels of widths and split 50 between two gaps. Preserve input order, Y, dimensions and identity. A naive equal-center algorithm would place the middle at X = 50.

1. Add a regression test in Studio through EditorSession. Record behavior for ties, rounding, overlaps, locked layers and rejected edits before extracting code.
2. Move only the geometry calculation and its focused tests to Jilo.Core. Preserve source attribution, license notices and provenance. Keep selection rules, ID mapping, validation and history in the host. Studio keeps its LayerGeometry.Space entry point.
3. Build a candidate NuGet package and test that exact artifact in a clean checkout of each consumer. Exercise Jilo through a minimal editor and Studio through its current UI. One Undo must restore the selection geometry. Redo must reapply it. Confirm Studio IDs and links survive save-copy-reopen and run its existing Core and GDL checks.
4. Ship only after both checks pass. If the pilot fails, keep the current Studio path and fix the candidate. Avoid a permanent second implementation.

## Parallel work and releases

Track each shared change once here with a linked Studio integration task. Each product owns its own feature backlog and release dates. Studio continues [stage 05](https://github.com/Elguajo/Extron-GUI-Studio/blob/main/docs/DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги) and stages 06–09 before GCP at stage 10. Jilo can work on its device-free shell and first prototype independently.

Test candidate packages from a local feed first. Before adoption, choose a distribution channel usable from a clean clone and pin an exact package version in Studio. Never depend on a sibling checkout or a moving main branch. Upgrade by a reviewed change recording package version, source commit and both test results. Revert the integration change to roll back. Keep product versions independent.

Consider alignment next, then common behavior only when both products need it. Leave file formats, namespaces, installer identities and the existing Studio document model unchanged in the pilot. No package, editor or cross-product CI exists here yet.
