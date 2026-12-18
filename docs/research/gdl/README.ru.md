# Исследование GDL · 01-004

Независимая библиотека чтения и записи проектов Extron GUI Designer 1.28.0.7. Побочное исследование [этапа 01](../../DEVELOPMENT_ROADMAP.ru.md#этап-01-проверить-экспорт-редактируемого-gdl) с заделом на этап 08. Текущая задача проекта остаётся [02-004](../../CURRENT.md).

Начните с **точки продолжения** ниже, затем откройте нужную фазу [плана](IMPLEMENTATION_PLAN.ru.md). Причины решений и прошлые попытки — в [истории 01-004](../../history/01-004-independent-gdl.md).

## Документы

| Файл | Содержание | Статус |
| --- | --- | --- |
| [IMPLEMENTATION_PLAN.ru.md](IMPLEMENTATION_PLAN.ru.md) | Цель, ограничения, фазы и ворота, протокол эксперимента, критерии, риски | Готов |
| [EXPERIMENTS.ru.md](EXPERIMENTS.ru.md) | Журнал экспериментов E-NNN, аудит прототипа | Ведётся |
| [REQUIRED_FIELDS.ru.md](REQUIRED_FIELDS.ru.md) | Обязательность полей PBProject, структура графа NRBF, правила для генератора и writer, методика | Готов (E-015…E-021), фаза 3 закрыта |
| [RESOURCE_SYSTEM.ru.md](RESOURCE_SYSTEM.ru.md) | Ресурсы: что создаём, исключаем, заменяем; классы, имена, API, лицензии шрифтов | Готов (E-022…E-026), фаза 4 закрыта |
| [OBJECT_MODEL.ru.md](OBJECT_MODEL.ru.md) | Схема контролов, дублирующиеся поля, значения по умолчанию | В работе: иерархия, главные копии дублей (E-027, E-028), эталон значений по умолчанию (E-029) |
| [GDL_FORMAT.ru.md](GDL_FORMAT.ru.md) | KP-контейнер и NRBF в объёме GDL | Готов (E-003, E-013) |

Отдельные файлы создаются только когда в них есть проверенные данные.

## Принятые решения

| Дата | Вопрос | Решение |
| --- | --- | --- |
| 16.12.2026 | Хранение образцов и результатов прогонов | `.research/gdl/samples/` и `.research/gdl/runs/` в корне репозитория, `/.research/` в `.gitignore` |
| 16.12.2026 | Размещение библиотеки | `lib/ExtronStudio.GDL/`, без ссылок из `desktop/` и `studio/` до приёмки |
| 16.12.2026 | Проверка в GUI Designer | Агент через computer-use; пользователь — только если автоматизация застряла |
| 16.12.2026 | Проверка уровня F | Windows Sandbox. Компонент пока не включён — нужно действие пользователя до фазы 7 |

## Матрица приёмки

| Уровень | Статус | Доказательство |
| --- | --- | --- |
| A. Контейнер | **PASS** | C#: чтение и запись KP побайтово на всех образцах, включая собранные с TGZ4; CRC, заголовки, 8 видов повреждений — тесты (E-013) |
| B. NRBF | **PASS** | C#: граф всех образцов, побайтовый round-trip, оракул System.Formats.Nrbf согласен (E-013); создание объектов, ссылок, массивов, `List<T>` и целого проекта, оракул декодирует результат (E-014) |
| C. Минимальный GDL | **PASS** | Home из JSON без доноров и DLL Extron: открытие, страница, Save, повторное открытие (E-005, E-006); то же для генератора C# (E-014), в том числе два проекта одновременно (E-015). Обязательность полей PBProject и правила графа определены (E-016…E-021); после ворот фазы 3 свежий Home снова прошёл Open → Verify 0/0 → Save → Reopen |
| D. Home | **PASS** | 1025M 1280×800, Card, Title, Mute 8101 (3 состояния), Volume 8102 — нативные и редактируемые, параметры совпадают с `home.json`; итоговый генератор прошёл Verify 0/0 (E-009, E-012); генератор C# пишет тот же граф и прошёл Open → Verify 0/0 → Save → Reopen (E-014) |
| E. Оригинальный редактор | PASS (Home) | Open, Edit, Save, Reopen, Verify 0/0, Save and Build, Reopen (E-006); Save and Build при несогласованных `platformTypeField`/`buildTypeField` и с `skinField` (E-021). Другие проекты не проверены |
| F. Независимость | NOT TESTED | — |
| G. Совместимость | PARTIAL | Кириллица и Unicode в проекте, странице, текстах — PASS (E-010). Правка существующего проекта (Full-Test-Project, 300M) библиотекой C# — Verify 0/0, Save, Reopen (E-014). Несколько страниц и Popup в генераторе, второй профиль — не проверены |

Статус меняется только со ссылкой на эксперимент.

## Точка продолжения

**18.12.2026 · фаза 5: Page закрыт (E-030).**
- Генератор получил режим `GdlDefaults.Designer`: страница пишется со значениями новой страницы GUI Designer 1.28.0.7 (E-029). По умолчанию остаётся прототип с прежними байтами. CLI: `create-home … --designer-defaults`, `dump`. Тесты 56/56.
- Обе страницы — по эталону и прототипа — прошли Open → Verify 0/0 → Save and Build → Reopen. `layout.json` сборок совпадает, кроме имени файла, ID и даты: шесть различающихся полей, включая `mCreationFlags`, на пакет не влияют. Правила страницы — в [OBJECT_MODEL](OBJECT_MODEL.ru.md#page-e-030).
- **Следующий шаг:** Shape по эталону E-029 ([очередь](EXPERIMENTS.ru.md#очередь)).

**18.12.2026 · фаза 5: дубли и эталон значений по умолчанию.**
- Home со шрифтом Liberation Sans (OFL) из генератора прошёл Open → Verify 0/0 → Save → Reopen.
- Дублирующиеся поля ([OBJECT_MODEL](OBJECT_MODEL.ru.md#дублирующиеся-поля)): главные копии — `PBDrawObject+` для геометрии (E-027) и `PBControlBase+userIdField` для Control ID (E-028). Остальные копии GUI Designer при Save переписывает.
- E-029: новый проект 1025M с объектом каждого из 11 типов, сохранённый самим GUI Designer. Это эталон значений по умолчанию, ObjectType и правил выдачи ID.
- CLI: `classes`, `set-control`; `inspect` читает главную копию Control ID. Тесты 54/54.
- **Следующий шаг:** разбор типов по порядку плана 7.3 на основе эталона E-029, начиная с Page ([очередь](EXPERIMENTS.ru.md#очередь)).

**17.12.2026 · фаза 4 «Ресурсы» закрыта (E-022…E-026, [ворота](EXPERIMENTS.ru.md#ворота-фазы-4--2026-12-17), [RESOURCE_SYSTEM](RESOURCE_SYSTEM.ru.md)).**
- Home только со своими ресурсами проходит Open → Verify 0/0 → Save → Reopen: свой PNG-фон, `Slider Thumb`, рамка, Lato (OFL) у всех контролов и `projectFont`. Так же проходят Room-A без 69 неиспользуемых ресурсов, свой Border, шрифт без ресурса и preview.
- Решение: пишем только используемые ресурсы, шрифты — только свободные и всегда встроенные, preview не пишем.
- Что делает GUI Designer при Save: добавляет ресурсы по умолчанию (≈1,5 МБ), перекодирует PNG, рисует preview заново. Бегунок слайдера он рисует сам, наш PNG не берёт.
- В `.tgz4` встроенный Lato попадает побайтово, рядом всегда лежат `arial.ttf` и `ariblk.ttf`.
- Библиотека: `GdlResources`, `GraphBuilder.Extend`, `NrbfCompactor`. CLI: `resources`, `res-*`. Тесты 48/48.
- **Следующий шаг:** перевести генератор Home на свой шрифт проекта вместо ссылки на Arial, затем фаза 5 «Контролы».

**17.12.2026 · фаза 3 закрыта (E-018…E-021, [ворота](EXPERIMENTS.ru.md#ворота-фазы-3--2026-12-17)).** Структура графа ([REQUIRED_FIELDS](REQUIRED_FIELDS.ru.md#структура-графа)): порядок, разрывы и номер корня NRBF свободны, повтор полных метаданных допустим, общие строки и PBColor допустимы. Единственный запрет — пара «объект n и встроенный value type −n»: GUI Designer молча отвечает «Unable to open this project», журнала исключений нет. `NrbfWriter` теперь отвергает такую пару, `gdl set` выдаёт новые ID как max|id| + 1 (прежний `set` на null-поле давал пару и ложный отказ). Правка Text Color в GUI Designer заменяет общий PBColor и не меняет второй контрол. Save and Build проходит при `platformTypeField` 44 (в пакет идёт `Platform.Type` 30 из объекта), при `buildTypeField` 5 без пакета и с `skinField = "Default"` (переходит в `layout.json` как `Skin`). Тесты 43/43, вывод генератора прежний, свежий Home — уровень C. CLI: `graph-stats`, `graph`, ID в `inspect`.

**17.12.2026 · шаг 1.1b для 02-004.** Перенос контрола между страницей и popup в GUI Designer — только Cut/Paste; Control ID сохраняется, внутренний `idField` обнуляется, дубль ID при Paste (keep IDs the same) не запрещён. Итог — в [истории 02-004](../../history/02-004-identities.md), снимки — `runs/2026-12-17-1.1b-move/`.

**17.12.2026 · поля PBProject из 7.1 проверены (E-017).** Без них проект не загружается: `platformField` (null вешает процесс), `resourceSetField`, `pagesField`, `popupPagesField`. `defaultLevelField` нужен для Verify. `screenSizeField` задаёт размер страниц при сохранении — должен совпадать с разрешением. Не обязательны: `projectFont` (GUI Designer подставит Arial Black 18), `contactsField`, `popupPageGroupsField`, `checksum`, поля сборки, `platformTypeField` (на Verify не влияет). Генератор всем правилам уже соответствует.

**17.12.2026 · фаза 3 начата.** Генератор пишет новый `idField` на каждый проект, явный ID воспроизводит эталон (тесты 41/41). Два сгенерированных проекта открыты одновременно, Verify 0/0, Save/Save As, Reopen (E-015). Наблюдение E-014 опровергнуто: совпадающий ID открытию не мешает, второй проект тогда получает новый ID в памяти. Отказ был потерянным запросом — GUI Designer игнорирует аргумент, пока загружает предыдущий проект. Поля PBProject (E-016, [REQUIRED_FIELDS](REQUIRED_FIELDS.ru.md)): `popupPagesField = null` — проект не открывается (исключение в журнале GUI Designer); `defaultPageField` на несуществующую страницу — ошибка Verify; пустой или null `idField` ломает отрисовку до перезапуска; версия, даты, палитра null, Offline без страницы допустимы.

**16.12.2026 · фаза 6 выполнена для Home.** `lib/ExtronStudio.GDL` читает и пишет все образцы побайтово (E-013), генерирует Home из `home.json` тем же графом, что прототип, и GUI Designer принимает результат: Open → Verify 0/0 → Save → Reopen. Правка существующего проекта библиотекой (переименование Full-Test-Project) проходит тот же цикл (E-014). `*` после открытия — GUI Designer добавляет шрифтовые ресурсы, и для исходных проектов тоже (E-008, E-014).

Сборка и тесты: `D:\DEV\figma-extron-exporter\.tools\dotnet\dotnet.exe test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release`. CLI: `gdl.dll inspect|roundtrip|create-home [--id]|rename|project|set|graph-stats|graph|resources|res-*|classes|set-control` (подробно — [lib/ExtronStudio.GDL/README.md](../../../lib/ExtronStudio.GDL/README.md)).

Открытие: `Start-Process "GUI Designer.exe" -ArgumentList '"<путь>"'` (одноэкземплярное приложение). Пока загружается предыдущий проект, следующий запрос теряется молча: ждите заголовок окна и ещё 8 с. Заголовок (`Get-Process "GUI Designer"`.MainWindowTitle) показывает активный файл и `*` без кликов; при нескольких открытых проектах активный меняется кликом по вкладке и странице, а не по Workspace. Для меню, Verify и правок нужен полный контроль экрана. Молчаливый отказ открыть файл ищите в `C:\Users\Public\Documents\Extron\GUI Designer\Log\ExceptionLog_*.log` (KP-контейнер с текстом); диалог «Unable to open this project» без журнала — признак ошибки графа NRBF (E-018). Ввод computer-use через буфер обмена затирает скопированный в GUI Designer контрол (1.1b). После вариантов с пустым `idField` или null `platformField` перезапускайте GUI Designer (File → Exit).



## Где что лежит

| Что | Путь |
| --- | --- |
| Образцы и прогоны (вне Git) | `.research/gdl/samples/`, `.research/gdl/runs/<дата>-E-NNN/` |
| Библиотека C# | [lib/ExtronStudio.GDL](../../../lib/ExtronStudio.GDL/) — `src` (Container, Nrbf, GdlFile), `tests`, `tools` (CLI `gdl`) |
| Прототип Python | [tools/gdl_lab](../../../tools/gdl_lab/) — `gdl.py`, `synthetic.py`, `signatures.py`, `types.json` |
| Вход Home | [studio/extron/home.json](../../../studio/extron/home.json) |
| Генерация | `python tools/gdl_lab/synthetic.py studio/extron/home.json <новый-путь.gdl>` (файл назначения не должен существовать) |
| Независимый читатель | `dotnet D:\DEV\figma-extron-exporter\src\cli\bin\Release\net10.0\Extron.Cli.dll inspect|list-controls <gdl>` |
| GUI Designer | `C:\Program Files (x86)\Extron\GUI Designer\GUI Designer.exe`, 1.28.0.7 |
| Формат по данным экспортёра | `D:\DEV\figma-extron-exporter\docs\extron-format.md`, `decisions.md` (D006, D007 — адаптер через DLL Extron, от которого уходим) |
| Методики | `D:\DEV\Agents-DevKits\skills\{reverse,compatibility,library,algorithm}-engineering\SKILL.md` |
