# ExtronStudio.GDL

Независимая библиотека чтения и записи проектов Extron GUI Designer 1.28.0.7 (`.gdl`) на C#/.NET 10. Исследование 01-004, [документация](../../docs/research/gdl/README.ru.md).

Не использует GUI Designer, DLL Extron, BinaryFormatter, доноры и внешние процессы. Зависимости — только базовая библиотека .NET. Модуль экспорта редактора использует её в [NativeHomeExport](../../integrations/extron/Export/NativeHomeExport.cs) ([04-015](../../docs/history/04-015-native-home.md)), кнопка Export редактора работает через неё с [05-001](../../docs/history/05-001-native-export-button.md).

## Состояние

| Часть | Готово | Проверка |
| --- | --- | --- |
| `Container` — KP, DEFLATE, CRC-32, запись TGZ4 | Да | Побайтовый round-trip всех образцов, тесты повреждений |
| `Nrbf` — модель записей, reader, writer | Да | Побайтовый round-trip, оракул `System.Formats.Nrbf`, мутации; writer отвергает пару ID n / −n, которую GUI Designer не открывает (E-018) |
| `GdlFile` — открыть, изменить граф, сохранить | Да, на уровне графа | Переименованная копия Full-Test-Project: GUI Designer — Verify 0/0, Save, Reopen (E-014) |
| `Generation` — схема типов, `GraphBuilder`, `HomeGenerator` | Страницы 1025M: shape, label, button, slider в любом числе и порядке (05-001), несколько страниц и страница запуска (06-011) | Для Home тот же ProjectGCP, что у прототипа (E-014). Пять раскладок 05-001 — GUI Designer: Open, свойства, Verify 0/0, Save and Build, Reopen. Файл с тремя страницами открыт, Verify и сборка не проверены (E-032) |
| `Generation/GdlResources`, `GraphBuilder.Extend`, `Nrbf/NrbfCompactor` | Ресурсы проекта: список со ссылками; свой PNG, свободный TTF, Border; удаление ресурсов без ссылок | GUI Designer — Open, Verify 0/0, Save, Reopen для Home только со своими ресурсами и Room-A без неиспользуемых (E-022…E-026, [RESOURCE_SYSTEM](../../docs/research/gdl/RESOURCE_SYSTEM.ru.md)) |
| Модель проекта (страницы, контролы, ресурсы) как типы C# | Нет | — |
| Другие контролы, popup, профиль 300M | Нет | — |

Формат описан в [GDL_FORMAT.ru.md](../../docs/research/gdl/GDL_FORMAT.ru.md), доказательства — E-013, E-014 в [журнале](../../docs/research/gdl/EXPERIMENTS.ru.md).

Схема `Schema/gui-designer-1.28.0.7.types.json` — копия `tools/gdl_lab/types.json`: имена классов, членов и их типы, без данных проекта. Генератор даёт каждому проекту новый `idField` (GUID), как GUI Designer при Save As. Для воспроизводимого результата передайте ID явно: эталонный файл прототипа — `HomeGenerator.PrototypeProjectId` (E-015).

## Сборка и тесты

```powershell
$dotnet = "D:\DEV\figma-extron-exporter\.tools\dotnet\dotnet.exe"
& $dotnet test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release
```

Тесты образцов берут файлы из `.research/gdl/samples` (вне Git) или из `GDL_SAMPLES`. Без образцов они печатают «NOT CHECKED», а при `GDL_REQUIRE_SAMPLES=1` падают. Тесты оракула компилируются, только если найдена `System.Formats.Nrbf.dll` (путь в свойстве `NrbfOracle` проекта тестов); в саму библиотеку оракул не входит.

## CLI

```powershell
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll inspect <file.gdl>
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll roundtrip <file.gdl>...
```

```powershell
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll create-home studio/extron/home.json <out.gdl> [--id <guid>] [--font <family> <file.ttf>] [--designer-defaults]
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll rename <in.gdl> <out.gdl> "<новое имя>"
```

```powershell
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll project <file.gdl>...
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll set <in.gdl> <out.gdl> <поле[.поле]> <значение|null>
```

`inspect` показывает записи контейнера с SHA-256, библиотеки, статистику записей NRBF, страницы, popup и их контролы. `roundtrip` читает и записывает в памяти и возвращает 1, если хоть один файл отличается. `create-home` и `rename` не перезаписывают существующий файл; `rename` удаляет устаревшую сборку `.tgz4`. `create-home` печатает `idField`; без `--id` он новый при каждом запуске. `--font` встраивает свободный шрифт проекта (OFL и подобные; шрифты Microsoft и Extron отклоняются). `--designer-defaults` пишет значения нового объекта GUI Designer 1.28.0.7 (E-029; пока только страница, E-030). Исследовательские команды фазы 5: `classes` — классы и значения полей, `dump` — все поля одного объекта с вложенными, `set-control` — копия с изменёнными примитивными полями контрола. Полный список — `gdl` без аргументов.

```powershell
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll graph-stats <file.gdl>...
& $dotnet lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll graph <in.gdl> <out.gdl> <вариант>
```

`project`, `set`, `graph-stats` и `graph` — инструменты фазы 3. `project` печатает все поля PBProject со значениями. `set` меняет одно примитивное или строковое поле по пути от корня (`buildStatusField.value__`) или обнуляет поле-ссылку (`null`); общую строку менять отказывается; новой строке выдаёт ID max|id| + 1. Результат — копия без сборки `.tgz4`. `graph-stats` показывает нумерацию записей, определения классов и общие ссылки. `graph` делает копию с одним структурным изменением: `ids-dense`, `ids-dense-no-mirror`, `ids-gaps`, `ids-reverse`, `ids-mirror-one`, `ids-mirror-class`, `meta-repeat`, `share-string`, `share-color` (E-018…E-020). `inspect` печатает у страниц и контролов Object ID и Control ID.

`resources [--all]` — инвентаризация ресурсов: виды, размеры, ссылки, неиспользуемые данные; `resources <file> --extract <dir>` выгружает данные для локального анализа. Команды фазы 4 делают копию с одной правкой ресурсов: `res-prune` (удалить ресурсы без ссылок), `res-add-image`, `res-add-font` (только свободные шрифты), `res-use-font` (контрол или `@project`), `res-add-border`, `res-preview`.

## Примеры

```csharp
var spec = HomeSpec.Load("studio/extron/home.json");
var bytes = HomeGenerator.CreateFile(spec);                                     // новый idField
var reference = HomeGenerator.CreateFile(spec, HomeGenerator.PrototypeProjectId); // граф эталона E-012
```

```csharp
var gdl = GdlFile.Open("copy.gdl");
var name = (NrbfString)gdl.Project.Resolve(gdl.Project.Root["nameField"]);
name.Value = "Комната А";
gdl.DropBuild();                 // сборка .tgz4 больше не соответствует проекту
gdl.Save("copy-renamed.gdl");    // временный файл, проверка, затем перенос; существующий файл не перезаписывается
```
