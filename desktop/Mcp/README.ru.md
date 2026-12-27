# Jilo MCP

Дополнительный сервер для проектов Jilo (.jilo и .studio.json), не входит в поставку редактора. Сборка из корня — `dotnet build desktop/Mcp -c Release`. При запуске укажите отдельную папку проектов через --root: сервер читает и пишет только внутри неё.

Инструменты: editor_commands, editor_overview, editor_layer, editor_create, editor_edit, editor_undo, editor_redo. Сначала проверьте editor_overview и editor_commands. Перед правкой сделайте пробный вызов editor_edit с dryRun=true и проверьте ревизию.

Экспорта в форматы производителей и отправки на устройства нет.
