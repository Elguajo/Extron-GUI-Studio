# Studio MCP · 04-004

[Исследование и решения](../../docs/research/agents/README.ru.md) · [История](../../docs/history/04-004-agent-api.md) · 18.12.2026

`Editor.Mcp.exe` — сервер [Model Context Protocol](https://modelcontextprotocol.io/) для ИИ-агентов. Агент читает и правит проекты `.sgdl` и `.studio.json` в одной папке теми же командами ядра, что и редактор: [EditorCommands](../Core/Agent/EditorCommands.cs) и [AgentWorkspace](../Core/Agent/AgentWorkspace.cs). Транспорт — только stdio, сетевой порт не открывается. Пакет `ModelContextProtocol` 2.5.0.

## Инструменты

| Инструмент | Что делает | Подсказка для клиента |
| --- | --- | --- |
| `editor_commands` | Операции правки со схемами полей, профили панелей. | только чтение |
| `editor_overview` | Ревизия, размер панели, экраны и слои с ключами, `rect`, связи, проблемы. Object ID и Control ID слоя стоят в `integrations.extron.ids`. | только чтение |
| `editor_layer` | Все поля одного слоя. | только чтение |
| `editor_create` | Новый пустой проект, существующий файл не заменяется. | не разрушает |
| `editor_edit` | Пакет операций: всё или ничего, один шаг отмены, проверка ревизии, `dryRun`. | разрушающий |
| `editor_undo`, `editor_redo` | Отмена и повтор пакетов этого сервера. | разрушающий |

Операции, каждая вызывает тот же метод `Document`, что и редактор ([проверка](../CoreTests/OperationTests.cs)):

- **Экраны.** `addPage`, `addPopup`, `duplicateScreen`, `reorderScreen`, `deleteScreen`, `setStartPage`, `setOfflinePage`, `setScreenProperty` (имя и фон). `duplicateScreen` ставит копию следом, со связями её кнопок. `reorderScreen` меняет место среди страниц или среди popup. `deleteScreen` убирает экран, его слои и все связи с ним, в ответе `links` — сколько связей ушло. Последнюю страницу удалить нельзя.
- **Один слой.** `addControl`, `setProperty`, `setRect`, `moveLayer`, `placeLayer`, `reorderLayer`, `moveLayerToScreen`, `duplicateLayer`, `deleteLayer`.
- **Несколько слоёв одного экрана.** `setProperties`, `moveLayers`, `reorderLayers`, `stepLayers`, `stackLayers`, `lockLayers`, `hideLayers`, `alignLayers`, `alignLayersToScreen`, `matchLayers`, `scaleLayers`, `tidyLayers`, `turnLayers`, `copyLook`, `distributeLayers`, `spaceLayers`, `stepGaps`, `spaceEvenly`, `moveInLayout`, `swapInLayout`, `resizeInLayout`, `duplicateInLayout`, `deleteFromLayout`, `moveLayersToScreen`, `duplicateLayers`, `deleteLayers`. `reorderLayers` ставит слои вместе прямо над указанным слоем или под ним. `stackLayers` переносит на передний или задний план. `lockLayers` запрещает менять место и размер, `hideLayers` убирает слои с холста и из Try, в GDL они остаются видимыми. `alignLayers` выравнивает по общей рамке, а один слой — по экрану. `alignLayersToScreen` двигает слои целой группой к краю или центру экрана. `stepGaps` увеличивает или уменьшает все промежутки на одно число пикселей. `matchLayers` даёт всем ширину, высоту или обе стороны указанного слоя. `scaleLayers` растягивает слои вместе в новую общую рамку, размер шрифта остаётся. `tidyLayers` выстраивает слои в ряд, столбец или сетку. `turnLayers` поворачивает их вместе на 90° вправо или отражает (`turn`: `right`, `flipHorizontal`, `flipVertical`), надписи не переворачиваются. `copyLook` переносит оформление слоя без надписей и ID. `setProperties` задаёт одно свойство всем слоям. `distributeLayers` делает промежутки равными внутри общей рамки, нужно три слоя. `spaceLayers` задаёт промежуток числом, первый слой остаётся на месте. У `alignLayers`, `distributeLayers`, `spaceLayers`, `stepGaps` и `spaceEvenly` есть необязательное поле `keyObject`: этот слой стоит на месте, остальные выстраиваются по нему. Шесть операций работают с ровным рядом, столбцом или сеткой и сохраняют промежутки: `spaceEvenly` задаёт промежуток, `moveInLayout` переставляет, `swapInLayout` меняет два слоя местами, `resizeInLayout` меняет размер и раздвигает ряд, `duplicateInLayout` ставит копию следом, `deleteFromLayout` удаляет и смыкает ряд.
- **Связи.** `addLink`, `editLink`, `retargetLink`, `removeLink`. `retargetLink` ведёт связь на другую страницу или popup, ключ, кнопка и событие остаются.
- **Карта.** `placeScreen` ставит экран на холсте редактора, `arrangeScreens` раскладывает все экраны по связям. Место видно только в редакторе, в GDL его нет.

`"$N"` в поле означает ключ, который вернула операция N, а в списке `layers` — все её ключи. В поле `value` текст берётся как есть. Object ID и Control ID выдаёт ядро, `setProperty` их не меняет.

## Сборка и подключение

С [05-109](../../docs/history/05-109-shared-core.md) сервер общий с Jilo. Инструменты называются `editor_…` вместо `studio_…`, операция `setPanel` — `setPreset`, программа — `Editor.Mcp.exe`. Если сервер уже подключён, поправьте путь в настройках клиента и обновите копию навыка.

~~~powershell
dotnet publish desktop/Mcp -c Release -o build/StudioMcp
~~~

Claude Code из папки с проектами:

~~~powershell
claude mcp add extron-gui-studio -- "D:\DEV\Extron GUI Studio\build\StudioMcp\Editor.Mcp.exe" --root "D:\Projects\Panels"
~~~

Codex: в `~/.codex/config.toml`

~~~toml
[mcp_servers.extron-gui-studio]
command = 'D:\DEV\Extron GUI Studio\build\StudioMcp\Editor.Mcp.exe'
args = ["--root", 'D:\Projects\Panels']
~~~

Claude Desktop: в `claude_desktop_config.json` раздел `mcpServers` с теми же `command` и `args`.

Порядок работы для агента описан в [навыке](skill/SKILL.md). Чтобы агент нашёл его сам, скопируйте папку `skill` в каталог навыков клиента под именем `extron-gui-studio`, например `.claude/skills/extron-gui-studio/`.

## Совместная работа с редактором

Сервер ведёт себя как ещё одно окно того же файла (`ProjectFile`, 03-002). Каждая правка агента сразу сохраняется с проверкой ревизии. Если редактор сохранил файл после чтения агентом, правка агента не применяется, и агент перечитывает проект. Окно редактора пока не перечитывает файл само: открытый проект после правки агента откройте заново. Слежение за файлом запланировано на этап 05.

## Проверка 18.12.2026

- [Тест ядра](../CoreTests/AgentTests.cs) — 22 проверки в полном прогоне desktop/Tests (181 PASS, A/B совпали с эталонами).
- Обмен по stdio: `initialize`, `tools/list` (7 инструментов с подсказками), обзор Audio, пробный прогон и правка пакета «страница + стрелка + перемещение», конфликт по старой ревизии, отказ пакета с неизвестным слоем, отказ пути `../`, отмена одним шагом.
- Не проверено: подключение из Claude Code, Codex и Claude Desktop вручную.
