# 05-093 · Контекст задачи для агента

[Этап 05](../DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги) · Из корня найти реализацию и тест для пяти операций, сохранив правила и результаты прошлых проверок. Корневой AGENTS.md и редактор остаются без изменений.

## 2026-12-26 · Готово · Навигация

- База `3a25acb`. Три исполнителя Codex GPT-6.2 Sol Medium подготовили карточку и историю, [маршруты](../development/PROJECT_STRUCTURE.md) и [решения](../development/DECISIONS.md), [команду](../../tools/context.py) и её тесты. Интеграция и самопроверка — основной агент Codex.
- `python -m unittest discover -s tools -p test_context.py` — 8 PASS, `python tools/context.py check` — 6 файлов. Обе команды добавлены в CI. Сборка docs-site, 24 страницы и 2129 ссылок без ошибок внутри сайта. Маршруты проверены в Chrome при ширине 360 px.
- Общий прогон Python — 29 тестов, один пропущен. Два сбоя отдельно воспроизведены на архиве `3a25acb` — лимит источников в test_fixed_sources и обратное преобразование Restaurant в test_round_trip. Эти модули не менялись.

### Объём чтения

Из корня запустить `uv run --with tiktoken==0.14.0 tools/measure_context.py 3a25acb`. [Замер](../../tools/measure_context.py) считает токены o200k_base для корневых и применимых локальных инструкций, карточки, прежней карты или вывода одной команды feature и 12 строк с объявления того же метода. Это объём выбранных текстов без системных сообщений, ответов модели и повторных обращений. Серверный расход сессии не измерялся.

| Маршрут | До | После | Экономия |
| --- | ---: | ---: | ---: |
| spacing | 13 344 | 4 467 | 66,5 % |
| resize | 13 286 | 4 351 | 67,3 % |
| undo | 13 251 | 4 333 | 67,3 % |
| try | 13 231 | 4 295 | 67,5 % |
| sgdl | 13 254 | 4 406 | 66,8 % |

С прежней карточкой экономия от выборки маршрута составляла 1,6–2,3 %. Карточка сократилась с 9 161 до 525 токенов. Корневые инструкции остались прежними, 3 354 токена.

## Открытые проверки на 26.12.2026

- [05-019 · Скорость](05-019-performance.md) — повтор GPU-замера и мышь на больших проектах. [05-003 · Move/Resize](05-003-move-resize.md) и [05-005 · Try](05-005-editor-responsiveness.md) — ручные сценарии.
- [05-077 · Приёмка 0.4.0](05-077-dev-release-0-4-0.md) — [Главная](05-074-home-page.md), [окно клавиш](05-073-shortcuts-window.md), [буфер](05-075-clipboard-keys.md), [группы](05-076-groups.md), [Alt+перетаскивание](05-070-copy-repeat.md) и [слои](05-069-layer-list-drag.md), [замок и скрытие](05-071-lock-hide.md).
- [05-064 · Приёмка 0.3.8](05-064-dev-release-0-3-8.md) — размер группы, [выбор по типу](05-063-select-by-kind.md), [вкладки боковых панелей](05-062-panel-tabs.md). [05-068 · Выбор похожих](05-068-control-panel-fields.md), [05-066 · Рамки и наведение](05-066-selection-frame.md).
- [05-059 · 0.3.7](05-059-dev-release-0-3-7.md), [05-055 · 0.3.6](05-055-dev-release-0-3-6.md), [05-047 · 0.3.5](05-047-dev-release-0-3-5.md), [05-038 · 0.3.4](05-038-dev-release-0-3-4.md) — открытые проверки панелей и инструментов в связанных историях. [05-050 · Сон](05-050-canvas-after-sleep.md), [05-032 · DPI](05-032-per-monitor-dpi.md) — нужен настоящий сон, второй монитор с другим масштабом. [04-003 · Окно](04-003-home-canvas.md) — 100 % и 150 % Windows.
- [05-084 · Logic](05-084-logic-tools.md), [05-082 · Связи через страницы](05-082-link-across-pages.md), [05-079 · Состояние кнопки и ID](05-079-feedback-and-id.md), [05-078 · Единый вид](05-078-one-look.md) — приёмка мышью и клавишами.
- [05-091 · Подготовка к росту](05-091-field-editor.md) — приёмка полей, панелей, сборки и замеров. [05-087 · Первые задачи](05-087-dev-script.md) — выбор владельцем из [шести задач](../development/FIRST_TASKS.md).
- [06-011 · Экспорт страниц](06-011-pages-export.md) — Verify, Save and Build и Reopen в GUI Designer. [01-001 · Home A/B](01-001-home-ab.md) — приёмка в GUI Designer.
- [06-007 · SGDL](06-007-sgdl-files.md), [06-008 · Core ZIP](06-008-sgdl-core.md), [05-085 · Совместимость](05-085-sgdl-samples.md), [06-002 · Формат](06-002-open-format.md) — контейнер ZIP утверждён, структура project.json и подключение к редактору ещё впереди.
- [05-010 · Ключевой объект](05-010-group-selection.md) — жест отложен владельцем. [05-046 · Состав инструментов](05-046-fill-panels.md) — предложение ждёт решения. [05-015 · Раскладка](05-015-panel-layout.md) — отдельные окна и полная раскладка ещё открыты.

Остальные записи из прежней карточки — [05-004](05-004-panel-actions.md), [05-006](05-006-project-files.md), [05-007](05-007-canvas.md), [05-008](05-008-architecture-review.md), [05-009](05-009-canvas-tools.md), [05-011](05-011-editor-verification.md), [05-012](05-012-dev-release.md), [05-014](05-014-tools-panel.md), [05-016](05-016-status-bar.md), [05-017](05-017-links.md), [05-018](05-018-app-dialogs.md), [05-021](05-021-dev-release-0-3-1.md), [05-023](05-023-move-release.md), [05-025](05-025-tool-preview.md), [05-026](05-026-input-routing.md), [05-027](05-027-tool-choice.md), [05-028](05-028-descriptions.md), [05-029](05-029-space-release.md), [05-030](05-030-create-tool-finish.md), [05-031](05-031-tools-review.md), [05-033](05-033-dev-release-0-3-2.md), [05-034](05-034-menu-bar.md), [05-035](05-035-dev-release-0-3-3.md), [05-037](05-037-control-panel.md), [05-039](05-039-less-repetition.md), [05-041](05-041-arrange-dock.md), [05-042](05-042-control-panel-between.md), [05-043](05-043-project-name-row.md), [05-044](05-044-right-panel-head.md), [05-045](05-045-selection-name.md), [05-048](05-048-fold-buttons.md), [05-049](05-049-light-theme.md), [05-051](05-051-close-control-panel.md), [05-052](05-052-canvas-focus-line.md), [05-053](05-053-panel-seam.md), [05-054](05-054-project-tabs.md), [05-057](05-057-align-tools.md), [05-058](05-058-toolbar-tools.md), [05-060](05-060-selection-points.md), [05-061](05-061-group-resize.md), [05-067](05-067-custom-keys.md), [05-086](05-086-control-panel-element.md), [05-088](05-088-bench-and-values.md), [05-089](05-089-inspector-element.md).
