> **Historical proposal.** Jilo now derives from the full Studio editor. See the [current build and edition guide](../../README.md). A separately published library remains a proposal.

# Two products and a shared core

[Русский](shared-core.ru.md) · [Parallel development plan](migration.md)

**Decision.** Jilo and Extron GUI Studio remain independent projects. Distribute shared code as a versioned library. This is the Jilo plan. The core has not shipped and Studio has not adopted it.

This supersedes the [monorepo plan](https://github.com/Jilo-App/jilo/blob/d1890e66db43454f2013d13a9c1fadcb7d655c0e/docs/shared-core.md). Keep repository ownership, histories, URLs, product names, installers and sites intact. Retain [Blender-style module ownership](https://developer.blender.org/docs/handbook/organization/modules/).

## Ownership and dependencies

| Repository | Responsibility |
| --- | --- |
| [Jilo-App/jilo](https://github.com/Jilo-App/jilo) | General design editor. Owns UI, document, prototyping, persistence, examples, site and releases. Start a project without a panel. |
| [Elguajo/Extron-GUI-Studio](https://github.com/Elguajo/Extron-GUI-Studio) | Independent editor for AV engineers. Owns panel profiles, Extron controls, Object ID, Control ID, SGDL, GDL, Verify and Save and Build, roadmap and history. |
| Jilo-App/jilo-core (proposed) | Jilo.Core library, operation contracts, tests, input/output examples, compatibility log and package versions. Creation and publication are separate decisions. |

Each application depends on the core only for operations it adopts. The library has no dependency on either app, WPF, graphics APIs, GDL, hardware or window events. The Jilo-App/.github profile is outside the build. Each product owns its backlog, acceptance and release dates.

## What belongs in the core

1. Start with pure geometry on .NET 10. Accept ordered rectangles and an axis. Return coordinates in input order or an error without partial changes. Each app owns its document.
2. Consider alignment and group bounds next. Extract only when semantics agree, both editors have fixtures and a single implementation has a demonstrable benefit.
3. Selection, locking, gestures, snapping, command eligibility, history, serialization and IDs stay in each app. Studio retains EditorSession and EditHistory. A command creates at most one undo step.
4. The names Design, Logic and Try alone do not justify sharing implementations. A standalone runtime, SDK and common document format are outside the pilot.

## Keeping vendor constraints out of Jilo

Control case: three layers of width 10 span 0 to 41. The gaps share 11 units. Jilo must keep the middle X at 15.5. The Studio adapter reproduces rounding captured from its baseline. Never round the Jilo document for GDL. If the shared formula changes Studio behavior, keep that operation local until resolved.

Jilo can explore rotation, vector paths and responsive layout independently. Adoption in Studio requires a separate assessment of GDL representation, loss diagnostics and acceptance criteria. Cross-product document compatibility is not promised.

## Local development and library delivery

- Each normal clean build restores an exact NuGet version and locks dependencies. Choose a feed usable by contributors and CI without the author’s personal credentials before switching existing builds.
- During joint debugging allow an explicit local project path, disabled by default. Enable exactly one ProjectReference or PackageReference. Keep absolute paths out of Git. Reject overrides in release CI.
- Build one uniquely versioned prerelease package for trial integration. Restore that file from a local feed in both checks with clean caches. Verify its checksum. If rebuilt for release, retest the final artifact.
- Version the core independently. Fixes preserve the contract, additions preserve existing clients and incompatible changes require a distinct breaking release, migration notes and checks in both consumers. Never replace published package bytes.

Preserve attribution, licenses and source commit references during extraction. Keep assets with unresolved permissions out of the library pending review.
