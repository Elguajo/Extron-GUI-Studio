# Исследование GDL · 01-004

Независимая библиотека чтения и записи проектов Extron GUI Designer 1.28.0.7. Побочное исследование [этапа 01](../../DEVELOPMENT_ROADMAP.ru.md#этап-01-проверить-экспорт-редактируемого-gdl) с заделом на этап 08. Текущая задача проекта остаётся [02-004](../../CURRENT.md).

Начните с **точки продолжения** ниже, затем откройте нужную фазу [плана](IMPLEMENTATION_PLAN.ru.md). Причины решений и прошлые попытки — в [истории 01-004](../../history/01-004-independent-gdl.md).

## Документы

| Файл | Содержание | Статус |
| --- | --- | --- |
| [IMPLEMENTATION_PLAN.ru.md](IMPLEMENTATION_PLAN.ru.md) | Цель, ограничения, фазы и ворота, протокол эксперимента, критерии, риски | Готов |
| [EXPERIMENTS.ru.md](EXPERIMENTS.ru.md) | Журнал экспериментов E-NNN, аудит прототипа | Ведётся |
| REQUIRED_FIELDS.ru.md | Обязательность полей PBProject и связанных объектов | После фазы 3 |
| RESOURCE_SYSTEM.ru.md | Ресурсы: обязательные, заменяемые, исключаемые | После фазы 4 |
| OBJECT_MODEL.ru.md | Схема контролов, дублирующиеся поля, значения по умолчанию | После фазы 5 |
| GDL_FORMAT.ru.md | KP-контейнер и NRBF в объёме GDL | При переносе в C# |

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
| A. Контейнер | PARTIAL | Python: чтение и запись совпадают с форматом GUI Designer (E-003). Повреждения и C# не проверены |
| B. NRBF | PARTIAL | Python: побайтовый round-trip 8 образцов (E-002), новый граф читает Extron.Cli (E-003). C# нет |
| C. Минимальный GDL | **PASS** | Home из JSON без доноров и DLL Extron: открытие, страница, Save, повторное открытие (E-005, E-006). Генератор пока прототип Python |
| D. Home | **PASS** | 1025M 1280×800, Card, Title, Mute 8101 (3 состояния), Volume 8102 — нативные и редактируемые, параметры совпадают с `home.json`; итоговый генератор прошёл Verify 0/0 (E-009, E-012) |
| E. Оригинальный редактор | PASS (Home) | Open, Edit, Save, Reopen, Verify 0/0, Save and Build, Reopen (E-006). Другие проекты не проверены |
| F. Независимость | NOT TESTED | — |
| G. Совместимость | PARTIAL | Кириллица и Unicode в проекте, странице, текстах — PASS (E-010). Остальное не проверено |

Статус меняется только со ссылкой на эксперимент.

## Точка продолжения

**16.12.2026 · уровни C, D, E на Home пройдены.** Итоговый генератор (`synthetic.py`) даёт `Home-final.gdl`, SHA-256 `EF24ABCA…`. Файл проходит Open → Verify 0/0 → Save → Reopen (E-012). `*` сразу после открытия ожидаем: GUI Designer встраивает системные шрифты Arial (E-008).

Открытие: `Start-Process "GUI Designer.exe" -ArgumentList '"<путь>"'` (одноэкземплярное приложение). Заголовок окна (`Get-Process "GUI Designer"`.MainWindowTitle) показывает активный файл и `*` без кликов. Для меню и правок нужен полный контроль экрана. Варианты для экспериментов — `tools/gdl_lab/variants.py`.

Следующий шаг — фаза 6: `lib/ExtronStudio.GDL` с Container и Nrbf на C#, round-trip 8 образцов и чтение собранных файлов. Затем перенос генератора Home и проверка в GUI Designer.

## Где что лежит

| Что | Путь |
| --- | --- |
| Образцы и прогоны (вне Git) | `.research/gdl/samples/`, `.research/gdl/runs/<дата>-E-NNN/` |
| Будущая библиотека | `lib/ExtronStudio.GDL/` |
| Прототип Python | [tools/gdl_lab](../../../tools/gdl_lab/) — `gdl.py`, `synthetic.py`, `signatures.py`, `types.json` |
| Вход Home | [studio/extron/home.json](../../../studio/extron/home.json) |
| Генерация | `python tools/gdl_lab/synthetic.py studio/extron/home.json <новый-путь.gdl>` (файл назначения не должен существовать) |
| Независимый читатель | `dotnet D:\DEV\figma-extron-exporter\src\cli\bin\Release\net10.0\Extron.Cli.dll inspect|list-controls <gdl>` |
| GUI Designer | `C:\Program Files (x86)\Extron\GUI Designer\GUI Designer.exe`, 1.28.0.7 |
| Формат по данным экспортёра | `D:\DEV\figma-extron-exporter\docs\extron-format.md`, `decisions.md` (D006, D007 — адаптер через DLL Extron, от которого уходим) |
| Методики | `D:\DEV\Agents-DevKits\skills\{reverse,compatibility,library,algorithm}-engineering\SKILL.md` |
