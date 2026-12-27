# Migration to Jilo-App/jilo

[Русский](migration.ru.md) · [Target structure](shared-core.md)

**Only the plan is published.** Active Studio development continues in its existing repository. Transfer, URL changes, site deployment and releases require a separate owner decision. Record commit, implementer, reviewer, results and open questions in the relevant task history for each step. Stop at the first failed check.

## Prepare without disturbing the active checkout

### 1. Choose a baseline

After active edits land, agree on a migration window. Review [stage 05](https://github.com/Elguajo/Extron-GUI-Studio/blob/main/docs/DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги), the current task and outstanding manual checks. Migration does not close the stage. Record both URLs, numeric repository IDs, main SHAs, worktrees, active branches and CI. Exclude unfinished work. Repeat affected checks if the SHA changes.

### 2. Establish the reference results

In a clean Studio clone, record the SDK and cache state. Run Core checks, the full suite including GDL A/B and the installer build using current instructions. Test startup, group selection, resize, undo and Try. Save a copy, reopen it and check IDs and links. Record startup and canvas timings on a fixed sample. Retain results for comparison.

### 3. Prepare recovery

Mirror both Git repositories and test restoration in separate directories. Separately inventory branches, tags, releases with assets and checksums, issues, PRs, discussions, assignments, permissions, rules, environments, integrations and secret names. Never export secret values. A Git mirror cannot restore GitHub metadata. Check admin rights and organization policies.

### 4. Rehearse the change

In an isolated Studio clone, rehearse integrating Jilo materials while retaining their source commit in history. Resolve README, docs and license conflicts manually. Preserve Studio guides, examples, history, PopkaStudio credit and links. Test navigation and a build from a path containing spaces without a sibling checkout. Keep the rehearsal local.

### 5. Prepare the website and automation

Agree on the site address before transfer. GitHub does not redirect Pages. Map existing pages at https://elguajo.github.io/Extron-GUI-Studio/ to their new locations, including manuals and downloads. Check the Astro base path, docs-site, pages.yml, About links, issue templates, CI badges and update URLs. Build locally, check links and images and review a narrow screen. Defer transfer until the site transition is agreed.

## Transfer during the agreed window

### 6. Free the destination name

After owner approval, pause merges, pushes, publication and bot writes in both projects. Recheck SHAs and backups. Rename the current Jilo-App/jilo to an available temporary name such as Jilo-App/jilo-bootstrap. Repoint its clones and automation before reusing the URL. Verify identity and name availability. If GitHub blocks reuse, stop before transferring Studio. Delete nothing.

### 7. Transfer the existing Studio repository

Use Transfer ownership for Elguajo/Extron-GUI-Studio with Jilo-App as owner and jilo as the target name. If necessary, transfer under the original name first and rename afterward. Keep Studio history as the base. Verify the Studio numeric ID at the destination, SHA, tags, releases, issues, assignments, PRs, forks and access. Leave the original Elguajo address vacant to preserve redirects.

### 8. Verify access and resume work

Update Studio clone origins and preserve upstream. Use a vacant directory for a fresh checkout. D:\DEV\Jilo already holds brand assets and the old clone. Preserve both. Check clean cloning, branch rules, Actions access, Pages environment and a test branch. Apply prepared URL changes via a separate PR. Verify CI, approved site deployment and the previous release download. Resume work after comparison with steps 2–3.

### 9. Integrate the Jilo materials

Repeat the rehearsed history merge on a branch. Merge both histories into main without squashing or rewriting commits. Confirm both baseline SHAs are ancestors of main. Check README, both logo themes, instructions and licenses. Archive the temporary repository only after verification and owner approval. Keep the Jilo-App/.github profile separate.

## Development after transfer

### 10. Establish two build targets

Initially retain Studio paths. Add a minimal apps/Jilo shell with a custom canvas, three objects and its own history. Provide independent launch commands. Verify both programs can run side by side with separate settings, autosaves and recent files. Keep SGDL unchanged.

<a id="j-001"></a>

### 11. J-001 · Equal gaps

A previous console probe at [d0be645](https://github.com/Elguajo/Extron-GUI-Studio/blob/d0be645217009671806da495b79c4f38eff027f1/desktop/Core/LayerGeometry.cs#L59-L75) using SDK 10.0.405 covered only LayerGeometry.Space. Input (X, width) pairs in selection order are (100, 40), (0, 20), (30, 30). Expected X values are 100, 0, 45 with two gaps of 25. Equal center spacing would incorrectly put the middle item at 50.

Before extraction add EditorSession coverage including rounding, overlaps, locked layers and rejection. Move only the calculation to shared/Core without WPF and reference it from both builds via ProjectReference. Keep the Studio entry point, host validation and history. Check the gesture in both windows, one Undo, Redo, order, dimensions and Y. Repeat Studio copy, reopen, ID, link and GDL checks. Restore the previous operation on regression before moving on.

### 12. Expand shared code one workflow at a time

Try alignment next, then selection and movement. Repeat step 11 with a distinct example each time. Separate directory moves from behavior changes. Update build paths, PROJECT_STRUCTURE.md, AGENTS.md and test maps alongside code. The first Jilo prototype must link two screens with a button, preview the interaction in Try and reopen a saved copy with its link intact. Studio stages 06–09 retain priority before GCP at stage 10.

### 13. Verify independent releases

Run headless core checks and both Windows builds in CI for shared or infrastructure changes. Verify separate installation, upgrade and removal for each product without disturbing the other. Check an upgrade from the previous Studio with its original installer identity. Separate tags, artifacts and version selection by product. Ensure the latest Jilo release is never offered as a Studio update. Keep historical tags. Dry-run Dev and Stable builds before publishing.

## Recovery

Before transfer keep Studio at its original location. Restore the Jilo name only after checking availability and clone destinations. After transfer pause writes, retain both repositories and verify IDs. Repair URLs and access in place. Transferring back requires an owner decision and name availability checks. Revert individual PRs for code regressions. Never force-rewrite history. Resume after repeating the failed check.

GitHub · [Transfer](https://docs.github.com/en/repositories/creating-and-managing-repositories/transferring-a-repository) · [Rename](https://docs.github.com/en/repositories/creating-and-managing-repositories/renaming-a-repository)
