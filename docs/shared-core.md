# One repository for Jilo and Extron GUI Studio

[Русский](shared-core.ru.md) · [Migration plan](migration.md)

**Decision accepted. Migration has not started.** Both applications will build from one revision of `Jilo-App/jilo` using relative `ProjectReference` entries for shared projects. Each product keeps its own installer, settings, version and release schedule.

This supersedes the [two-repository NuGet proposal](https://github.com/Jilo-App/jilo/blob/5270f10f49f1fd363b8aae5eae05704a50db29b5/docs/shared-core.md). Sharing code internally requires neither package publication nor a sibling checkout.

## Target structure

The top level is a GitHub organization. Developers clone only `jilo`. Braces stand for separate directories. Create directories with their first real files. The tree defines responsibilities. Dependencies will determine assembly boundaries.

```text
Jilo-App/
├── .github/                    # organization profile
└── jilo/
    ├── apps/
    │   ├── Jilo/
    │   └── ExtronStudio/
    ├── shared/
    │   ├── Core/
    │   ├── Canvas/
    │   ├── Graphics/
    │   ├── Editor/
    │   ├── Components/
    │   ├── Layout/
    │   ├── Logic/
    │   ├── Try/
    │   └── Storage/
    ├── integrations/
    │   └── Extron/
    │       ├── GDL/
    │       ├── Panels/
    │       ├── GCP/
    │       └── IPCP/
    ├── installers/{Jilo,ExtronStudio}/
    ├── websites/{Jilo,ExtronStudio}/
    ├── docs/{Shared,Jilo,ExtronStudio}/
    ├── tests/{Shared,Jilo,ExtronStudio}/
    ├── tools/
    ├── .github/                # repository workflows and templates
    ├── AGENTS.md
    ├── GOVERNANCE.md
    ├── CONTRIBUTING.md
    ├── LICENSE
    └── README.md
```

Consider additional organization repositories only when needed. Move user guides to `documentation` if published independently, community samples to `examples` when independently maintained, the execution engine to `runtime` if separately distributed and add-ons to `extensions` once an SDK exists. Keep engineering documentation, decision history and tests with the code.

## Module boundaries

| Area | Responsibility |
| --- | --- |
| apps/Jilo | Device-free startup, settings and Jilo workflows |
| apps/ExtronStudio | Studio composition, product identity and Extron integration |
| shared/Core, Layout | Geometry and proven shared operations independent of WPF and vendor rules |
| shared/Canvas, Graphics, Editor | Coordinates and gestures, rendering, shared UI |
| shared/Components, Logic, Try, Storage | Common properties, transitions, transient simulation state and storage mechanisms as a second consumer emerges |
| integrations/Extron | Panel profiles, Object ID and Control ID rules, GDL compatibility. GCP and IPCP wait for stage 10 after stage 09 acceptance |

Applications compose modules. Shared projects never reference applications or integrations. Jilo must build without GDL, GUI Designer or panel profiles. Extract Studio.Core and Studio.Canvas incrementally. Studio.Export and ExtronStudio.GDL remain Extron-specific. Preserve authorship and license notices with every move.

## Parallel work

Follow [Blender’s module model](https://developer.blender.org/docs/handbook/organization/modules/) for responsibility. Record scope, review contact and a reproducible check for each module in GOVERNANCE.md. Track each shared change once with acceptance criteria for both products. Record affected modules, author, reviewer and results in the PR. Label self-review explicitly.

Use one main branch and short-lived branches. Separate Git worktrees can isolate concurrent work. Coordinate edits to the same window code. Link both products from the root README. Keep shared decisions in docs/Shared and product plans and current tasks in each product section. Update context routes and links alongside moves.

See the [migration plan](migration.md#j-001) for the first shared operation and acceptance checks.
