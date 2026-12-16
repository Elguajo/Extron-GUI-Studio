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
| D. Home | PARTIAL | 1025M 1280×800, Mute 8101 с 3 состояниями и Volume 8102 — нативные, ID и геометрия верны, бегунок исправлен (E-006, E-007). Card и Title не выбирались, оформление расходится с Room-A |
| E. Оригинальный редактор | PASS (Home) | Open, Edit, Save, Reopen, Verify 0/0, Save and Build, Reopen (E-006). Другие проекты не проверены |
| F. Независимость | NOT TESTED | — |
| G. Совместимость | NOT TESTED | — |

Статус меняется только со ссылкой на эксперимент.

## Точка продолжения

**16.12.2026 · главный результат первого этапа получен.** Home, созданный с нуля без доноров и DLL Extron, прошёл в GUI Designer 1.28.0.7 цикл Open → Edit → Save → Reopen → Verify (0 ошибок, 0 предупреждений) → Save and Build → Reopen (E-006). Бегунок Volume исправлен (E-007).

Открытие: `Start-Process "GUI Designer.exe" -ArgumentList '"<путь>"'` — приложение одноэкземплярное, стартовый диалог не появляется. Кликать в фоне нельзя, пока GUI Designer — активное окно; для правок нужен полный контроль экрана.

Следующий шаг — довести уровень D (E-008…E-011: `*` при открытии, Card/Title, кириллица, ссылки шрифтов), затем фаза 3 (минимальные поля) и начало фазы 6 (C#: Container и Nrbf уже подтверждены round-trip).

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
