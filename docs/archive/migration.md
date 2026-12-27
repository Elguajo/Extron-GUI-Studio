> **Historical proposal.** Jilo now derives from the full Studio editor. See the [current build and edition guide](../../README.md). A separately published library remains a proposal.

# Parallel development plan

[Русский](migration.ru.md) · [Architecture](shared-core.md)

**Status — planning.** The [previous GitHub transfer plan](https://github.com/Jilo-App/jilo/blob/d1890e66db43454f2013d13a9c1fadcb7d655c0e/docs/migration.md) is superseded. Only verified operations move. All steps below are pending. This plan does not authorize Studio changes, creation of a core repository or package publication.

## Three workstreams

| Period | Jilo | Shared core | Extron GUI Studio |
| --- | --- | --- | --- |
| First prototype | Canvas, three objects, selection and undo | Geometry fixtures and a trial library | Continue [stage 05](https://github.com/Elguajo/Extron-GUI-Studio/blob/main/docs/DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги). No Studio change required for initial work. |
| First integration | Equal gaps, then two linked screens | One package tested in two editors | With separate approval, evaluate the package on an isolated branch. Stages 06–07 keep their component and Try goals. |
| Later | Prioritize styles, components and layout precision independently | Adopt another operation only after the first passes | Stages 08–09 cover GDL import and parity. GCP and IPCP wait for stage 10. |

Rows show possible concurrent work. Release dates are independent. While Studio is in acceptance, Jilo can continue the prototype and defer joint checks.

## Phase A. Start in Jilo

### 1. J-000 · Minimal editor

**Next task.** Record the first UI choice and verified launch command in the README. From a clean Jilo clone, create an 800 × 480 canvas without selecting a panel. Draw three rectangles, select them together, move them and undo once. Check the model and the real window. This step needs no shared package, Studio sources or Extron formats.

<a id="j-001"></a>

### 2. J-001 · Specify equal spacing

Input in selection order (X, width) is (100, 40), (0, 20), (30, 30). Span 140 minus widths totaling 90 gives gaps of 25. Expected X values in input order are 100, 0, 45. Equal center spacing would incorrectly place the middle item at 50. Preserve Y, dimensions, order and identity. Also test the vertical axis and the [fractional example](shared-core.md).

An earlier console probe on SDK 10.0.405 obtained 100, 0, 45 from [LayerGeometry.Space at d0be645](https://github.com/Elguajo/Extron-GUI-Studio/blob/d0be645217009671806da495b79c4f38eff027f1/desktop/Core/LayerGeometry.cs#L59-L75). This covers the historical calculation only. Current Studio, both UIs and the package remain unverified.

### 3. Define the library boundary

Compare reuse, adaptation and independent implementation on identical examples for precision, maintenance, licensing and cost. Cover rounding, ties, overlaps, negative coordinates, empty selection and one item. Keep document models out of this extraction. If sharing cannot justify package overhead, keep the calculation local and revisit the decision before extraction.

## Phase B. Evaluate the library

### 4. Prepare Jilo.Core

After agreeing on a home for the library, create the project, headless tests, contract documentation and changelog. Record provenance. Build and test numerical fixtures on Windows and Linux in CI. Pack a candidate and record its version, source SHA, SDK and artifact checksum.

### 5. Connect Jilo first

Use the package in a clean build without sibling sources. Apply spacing through the UI, verify coordinates, one Undo and Redo. Repeat with fractional coordinates. Failure must leave the document and history intact. Launch Jilo without GDL or an installed Studio. Record evidence and SHA.

### 6. Continue the prototype independently

Add a second screen and a button transition in Jilo. Enter Try, switch screens and exit to the original mode without changing history. Save a copy, reopen and replay. This can proceed alongside core checks. Jilo chooses its own file format separately.

## Phase C. Separate Studio owner decision

### 7. Capture the baseline

Only with separate authorization, use an agreed Studio SHA in a clean isolated clone. Record SDK, cache, Core checks, full suite with GDL A/B, installer build and operation timings on a fixed sample. Before changing anything, test EditorSession and the actual window including locks, rejection, rounding, Undo and Redo. Repeat affected checks if the SHA changes.

### 8. Test the adapter

In a dedicated branch keep the LayerGeometry.Space entry point and replace only the calculation. Consume the same package file as in step 5. Check fixtures and previous behavior. Save a project copy, reopen and verify Object ID, Control ID, links and the untouched original. Repeat step 7. Unexplained differences block adoption in Studio. Keep GDL constraints out of Jilo.

## Phase D. Release and ongoing development

### 9. Adopt each version independently

The first shared release requires both apps tested against one artifact, clean restore and separate publication approval. In the core log record version, checksum, both consumer SHAs, CI and manual results, PRs and reviewers. Distinguish tested from adopted. After publication each application updates its exact version and lock file through its own PR on its own schedule. Until adoption Studio keeps its existing implementation.

### 10. Route work by ownership

| Example | Owner | Checks |
| --- | --- | --- |
| Jilo object rotation | Jilo | Layout and Jilo persistence |
| Panel profile or GDL rule | Studio | Studio and applicable GUI Designer checks |
| Shared calculation defect | Core with linked consumer upgrades | One regression test and both integrations on the fix |
| Defect only after rounding | Studio adapter | Baseline comparison and ID checks |

Use one shared defect report and a PR per affected repository. Identify author and reviewer and label self-review. Core updates never roll into applications automatically. For urgent fixes support the last adopted compatible line. Each product ships its own installer, tags and release notes. Check side-by-side installation, upgrade and removal without affecting the other product’s files or preferences.

### 11. Roll back and choose the next operation

Reject a failing integration before merge. After merge revert the integration PR or restore the last accepted package and lock file. Rerun affected consumer checks, retain the failing example and publish any authorized fix under a new version. The other product can remain pinned unless it shows the same issue. Keep file formats unchanged in the pilot so rollback needs no reverse migration.

After J-001 acceptance compare maintenance cost and operation timing against the baseline. If sharing pays off, consider alignment and then group bounds under the same criteria. Keep the editors independent.
