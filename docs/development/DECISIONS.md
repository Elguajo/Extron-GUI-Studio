# Decision index

Find the current decision and its original record before changing behavior. This index points to the project decisions and their history. Consult [CURRENT](../CURRENT.md) for the current step and [Governance](../../GOVERNANCE.md#decisions) for how decisions are accepted.

| Subject | Current decision | Original record |
| --- | --- | --- |
| Jilo document | One logical project with metadata, document, library, logic, optional integrations and editor data. Keep links in one place. Explicit version 5 copies initially support the editable version 4 feature set. | [Approved structure and implementation status, 28.12.2026](../format/JILO_PROJECT.ru.md) |
| Jilo and integrations | Design the standalone Jilo format first. Jilo uses `.jilo`, Studio uses `.sgdl`, and each further integration gets its own extension. Develop shared code in Studio. The Jilo container is undecided. | [Design order, 28.12.2026](../history/05-116-sgdl-zip.md#порядок-проектирования) |
| Scope | Complete GUI Designer parity in stages 02–09 first. GCP and IPCP follow in stage 10. | [Technical plan, 17.12.2026](../EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#после-приёмки-паритета-gui-designer--функции-gcp) |
| Reference | Existing Studio behavior and design system guide editor interactions. GUI Designer establishes the native file format and result. | [Roadmap, product concept](../DEVELOPMENT_ROADMAP.ru.md#концепция-продукта), [Modern editor practices](../reference/MODERN_EDITOR_PRACTICES.ru.md#принцип) |
| Modes | One canvas, Design for layout, Logic for editing behavior, Try runs from both modes and returns to the original mode. | [Roadmap, 18.12.2026](../DEVELOPMENT_ROADMAP.ru.md#концепция-продукта) |
| Files | `.sgdl` for the Studio project, `.gdl` for GUI Designer compatibility. ZIP container approved, `project.json` structure remains a draft. Preserve JSON from older versions. | [Format decisions, 23–24.12.2026](../format/README.ru.md), [old SGDL fixtures](../history/05-085-sgdl-samples.md) |
| Deployment | Studio → GDL and ControlScript → ControlScript Deployment Utility, after Extron authorization. | [Technical plan, 17.12.2026](../EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#после-приёмки-паритета-gui-designer--функции-gcp) |
| Core operations | Shared document methods serve editor and agent, with rules and history in Core and gesture handling in Canvas. | [Architecture steps](../DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги), [05-008](../history/05-008-architecture-review.md) |
| History storage | Document versions share unchanged layers. | [05-019](../history/05-019-performance.md) |
| Appearance | Both themes follow the Studio design system, dark remains the default for existing installations. Theme is an editor setting. | [Design system](../../desktop/DESIGN.md#светлая-и-тёмная-темы), [05-049](../history/05-049-light-theme.md) |
| Hidden layers | Hiding is an editor action. The layer is visible in the resulting GDL. | [05-071, owner decision](../history/05-071-lock-hide.md) |
| Parts of a pixel | The canvas and the project keep hundredths of a pixel. The export rounds the sides to whole pixels for GDL and its window names the controls. | [05-110, owner decision 27.12.2026](../history/05-110-whole-pixels-in-gdl.md) |
| Extron IDs | The rules of Object ID and Control ID belong to Studio, a project keeps the numbers alone. An issued number never changes, an element that lacks one gets it when the project opens. A person may set a Control ID, nobody sets an Object ID, an agent sets neither. | [05-112, owner decision 27.12.2026](../history/05-112-extron-in-shared-core.md#решения-владельца-от-27122026) |
| Offline Page | The core has a common special screen, Studio gives its name and meaning. | [05-112](../history/05-112-extron-in-shared-core.md) |
| Earlier formats | Projects of versions 1 to 3 are read in the shared core, because Jilo's own earlier projects need it too. | [05-112](../history/05-112-extron-in-shared-core.md) |
| Shared core | The core common with Jilo is edited in Studio. Jilo takes it every hour after both sets of checks. Speed is measured in Studio only. | [05-111, owner decision 28.12.2026](../history/05-111-shared-transfer.md) |
| macOS | The Mac version starts with Jilo, not Studio, after parity. Avalonia is preferred, subject to a canvas prototype on a real Mac. Swift with the C# core is the fallback. WPF stays for now. | [09-003, owner decision 30.12.2026](../history/09-003-jilo-macos.md), [research and steps (RU)](../reference/JILO_MACOS.ru.md) |
| Logic actions | Back and Hide All Popups are deferred pending the owner's decision on the format. | [05-084](../history/05-084-logic-tools.md), [current step](../CURRENT.md) |
| Documentation | User manual in Markdown under `docs/manual`, published via the separate documentation site. | [Documentation decision](../reference/DOCUMENTATION.ru.md#решение) |
| Releases | Dev and Stable are the two channels. Promotion requires the regression checks and owner acceptance. | [Governance](../../GOVERNANCE.md#releases) |
