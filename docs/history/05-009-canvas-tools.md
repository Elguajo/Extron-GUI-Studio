# 05-009 · Инструменты холста

[Этап 05](../DEVELOPMENT_ROADMAP.ru.md#архитектура-редактора-по-этапам) · [Технический план](../EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#расширение-редактора-по-этапам). Перенести Move и Resize из окна в Canvas. Между нажатием и отпусканием меняется только предпросмотр. После переноса одна отмена восстанавливает исходную страницу, ID и геометрию.

## 2026-12-20 · Выбор на общем холсте

- [SelectionTool](../../desktop/Canvas/SelectionTool.cs) обрабатывает выбор одного слоя и страницы. Окно выполняет захват мыши, панорамирование и фокусировку. Поведение Design, Logic и Try сохранено.
- [Восемь проверок выбора](../../desktop/Tests/SelectionToolTests.cs) прошли через `--canvas`. Полный Release с A/B дал 396 PASS, по 71 проверке и совпадению хеша (`build/test-05-009-selection-full.log`).
- Продолжение в [05-010](05-010-group-selection.md): множественный выбор с основным ключом. Для ручной проверки курсора и захвата при изменении размера Mute между мониторами с разными DPI нужен второй монитор, Windows видит один.

## 2026-12-20 · Первый шаг · Move и Resize

- Сверка планов вручную. Для `tools/community.py roadmap` отсутствует qwen3:8b, порт 11435 недоступен. В планы 05–10 включены решения [обзора](05-008-architecture-review.md), без изменения статусов.
- [MoveResizeTool](../../desktop/Canvas/MoveResizeTool.cs) использует существующие SceneLayout, Snapping и DragPreview из 05-007. Окно передаёт ввод и обновляет WPF. Смена выбора или вход в Try отменяют жест, включая период до начала предпросмотра.
- [Тесты инструмента](../../desktop/Tests/MoveResizeToolTests.cs) и [проверки окна](../../desktop/Tests/SharedCanvasTests.cs). SDK из D:/DEV/TOOLS/dotnet, `dotnet run -c Release --project desktop/Tests -- --canvas`, затем с аргументами `../figma-extron-exporter/samples/donors.json build/Home-reference.json`. До изменений 374 PASS, параллельно обновлялась 05-007. Итог 384 PASS, по 71 проверке и эталонному хешу для A/B. Журналы `build/test-05-009-*.log`.
- Дальше проверить захват мыши и курсор на разных DPI до выделения следующего инструмента.
