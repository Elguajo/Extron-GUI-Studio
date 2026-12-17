# 01-004 · Независимая запись GDL

[Этап 01](../DEVELOPMENT_ROADMAP.ru.md#этап-01-проверить-экспорт-редактируемого-gdl) · Побочное исследование. Home из JSON без GDL и Extron DLL на входе → открытие, правка, повторное открытие, Verify и Save and Build в GUI Designer 1.28.0.7. Штатный экспорт и задачу 02-004 не менять.

## 2026-12-17 · В работе · Шрифт проекта в генераторе, фаза 5 начата

- Генератор Home: параметр `font` (`GdlFont`) и CLI `create-home --font`. Шрифт встраивается, его используют все контролы, состояния и `projectFont`. Без параметра вывод прежний, SHA эталона сохранён.
- Защита лицензии: первая версия смотрела только copyright и пропустила Arial (там указан Monotype). Созданные с ним файлы удалены. Теперь шрифт должен заявить свободную лицензию в `name` id 13/14 — Arial отвергается («Microsoft supplied font»), Lato, Liberation Sans и Inter проходят. Тесты 54/54.
- `runs/2026-12-17-font/Home-liberation.gdl` открывается, шрифт страницы — Liberation Sans. Verify и Save не выполнены: запрос полного контроля остался без ответа.
- Фаза 5: [OBJECT_MODEL](../research/gdl/OBJECT_MODEL.ru.md) — иерархия, собственные поля 9 типов, дубли геометрии и `userIdField` совпадают во всех 227 объектах образцов. E-027 (разные копии `leftField`): редактор рисует по `PBDrawObject+leftField`. E-028 подготовлен. CLI: `classes`, `set-control`.
- Дальше: с полным контролем экрана — Verify и Save для Home-liberation, E-027 и E-028 до конца, эталоны по умолчанию из нового проекта GUI Designer.

## 2026-12-17 · В работе · Фаза 4 закрыта: ресурсы

- Инвентаризация (`gdl resources`). В шаблонах экспортёра 69 из 75 ресурсов не используются (1022 КБ). В Room-A встроен системный Arial (`C:\WINDOWS\Fonts\arial.ttf`). Итог — [RESOURCE_SYSTEM](../research/gdl/RESOURCE_SYSTEM.ru.md).
- Библиотека: `GdlResources` (List, AddImage, AddFont, AddBorder, RemoveUnused), `GraphBuilder.Extend` для правки существующего документа, `NrbfCompactor`. В схему добавлены `PBImageResource`, `PBFontResource`, `Bitmap`. CLI: `res-prune`, `res-add-image`, `res-add-font`, `res-use-font` (в том числе `@project`), `res-add-border`, `res-preview`. Тесты 48/48.
- E-022…E-026 и ворота: все 9 файлов прошли Open → Verify 0/0 → Save → Reopen без `*`. `Home-gate4.gdl` содержит только свои ресурсы — уровень C PASS.
- Что делает GUI Designer при Save:
  - добавляет ресурсы по умолчанию (≈1,5 МБ);
  - перекодирует PNG;
  - заново рисует preview;
  - ссылку на шрифт без ресурса оставляет, Verify молчит, при отрисовке шрифт подменяется.
- Save and Build спрашивает про удаление неиспользуемых ресурсов. Remove удаляет только наши ресурсы, ресурсы по умолчанию остаются. В `.tgz4` Lato лежит побайтово, рядом Arial и Arial Black. Бегунок — отрисовка GUI Designer, наш PNG не используется.
- Неудачи процедуры: первый запрос полного контроля остался без ответа, со второго (после разрешения пользователя) всё прошло. Ошибочный вывод «неиспользуемые ресурсы GUI Designer не удаляет никогда» исправлен: удаление есть, но только при Save and Build и без ресурсов по умолчанию.
- Дальше: генератор Home на свой шрифт проекта, затем фаза 5.

## 2026-12-17 · В работе · Фаза 3 закрыта: структура графа и Save and Build

- Шаг 1.1b для 02-004: в GUI Designer перенос между страницей и popup — только Cut/Paste. Control ID сохраняется, `PBControlBase+idField` обнуляется, дубль ID при Paste (keep IDs the same) не запрещён. Итог — в [истории 02-004](02-004-identities.md), отправлен сессии A. В `inspect` добавлены Object ID и Control ID.
- E-018…E-021 ([журнал](../research/gdl/EXPERIMENTS.ru.md), [REQUIRED_FIELDS](../research/gdl/REQUIRED_FIELDS.ru.md#структура-графа)). Порядок, разрывы и номер корня свободны, полные метаданные вместо `ClassWithId` и общие строки/PBColor допустимы; правка цвета в GUI Designer общий объект заменяет. Запрещена пара «объект n и value type −n» — «Unable to open» без журнала. `NrbfWriter` её отвергает, `gdl set` выдаёт max|id| + 1. Save and Build проходит для вариантов 13, 19 и `skinField = "Default"`.
- Неудачные попытки: плотная нумерация (24) отказала, причина найдена делением (24b–24d). Первые 30/30b не открылись из-за той же пары от `gdl set` — исправлено, файлы в `failed-id-mirror/`. Скрипт снимка экрана через PowerShell блокирует антивирус — снимки берутся инструментом computer-use. Список Font в свойствах не открывается автоматизацией. Ввод через буфер обмена затирает скопированный контрол.
- Проверено: `dotnet test` 43/43, round-trip 113 файлов `.research/gdl`, SHA эталона генератора прежний, свежий Home — Open, Verify 0/0, Save, Reopen. Новые CLI `graph-stats`, `graph`.
- Дальше: фаза 4 — инвентаризация ResourceSet всех образцов через `inspect` без GUI Designer.

## 2026-12-17 · В работе · Фаза 3: остальные поля PBProject

- E-017, 13 вариантов по одному полю ([REQUIRED_FIELDS](../research/gdl/REQUIRED_FIELDS.ru.md)). Без них проект не загружается: `platformField` (при null процесс виснет, нужен File → Exit), `resourceSetField`, `pagesField`. `defaultLevelField` null ломает Verify. Пустой `pagesField` даёт ошибку Verify «No default page».
- `screenSizeField` задаёт размер страниц: Save записал ширину 320 в страницу, при следующем открытии GUI Designer сжал контролы. `projectFont` null заменяется на Arial Black 18. `platformTypeField`, `checksum`, поля сборки, null `contactsField` и `popupPageGroupsField` на открытие и Verify не влияют.
- Генератор правилам уже соответствует, код не менялся. Сбой процедуры: поздно открывшийся Save As проглотил имя файла; теперь перед Enter ждём 4 с и проверяем поле.
- Дальше: структура графа (ID записей NRBF, повтор метаданных, разделяемые ссылки), Save and Build для 13 и 19, затем уровень F.

## 2026-12-17 · В работе · Фаза 3: idField и поля PBProject

- `HomeGenerator.CreateFile(spec, projectId)`: по умолчанию новый GUID, явный ID воспроизводит эталон (`PrototypeProjectId`, тест SHA сохранён). CLI: `create-home --id`, новые `project` и `set` для опытов с одним полем. Тесты 41/41.
- E-015: два сгенерированных проекта открыты одновременно, Verify 0/0, Save и Save As, Reopen. Наблюдение E-014 опровергнуто. Одинаковый ID открытию не мешает: GUI Designer выдаёт второму проекту новый ID в памяти. Отказ был потерянным запросом при запуске во время загрузки. Save сохраняет ID, Save As выдаёт новый.
- E-016 ([REQUIRED_FIELDS](../research/gdl/REQUIRED_FIELDS.ru.md)): `popupPagesField = null` — проект не открывается; `defaultPageField` на несуществующую страницу — ошибка Verify; `idField` `""` или null ломает отрисовку до перезапуска; версия, даты, палитра null и Offline без страницы допустимы. Причины отказов — в `C:\Users\Public\Documents\Extron\GUI Designer\Log` (KP-контейнер).
- Неудачные попытки: открытие десяти вариантов подряд дало ложные отказы (гонка) и испорченную отрисовку от варианта 01. Повторено по одному проекту с перезапуском GUI Designer. Первое закрытие окна ошибок Verify кликом не сработало, сработал Enter.
- Дальше: оставшиеся поля 7.1 (`defaultLevelField`, платформа, ресурсы, `projectFont`, коллекции null/пусто), затем уровень F после включения Windows Sandbox пользователем.

## 2026-12-16 · В работе · Генератор Home на C#

- Генератор Home перенесён в `lib/ExtronStudio.GDL/src/ExtronStudio.GDL/Generation`: встроенная схема типов, `GraphBuilder` с `List<T>`, `HomeGenerator`. CLI: `create-home`, `rename`. ProjectGCP совпадает с прототипом байт в байт (`5A5F756C…`, и для кириллицы). Тесты 39/39 ([журнал](../research/gdl/EXPERIMENTS.ru.md) E-014).
- GUI Designer: `Home-cs.gdl` со сжатием .NET — Open, Verify 0/0, Save, Reopen. Копия Full-Test-Project, переименованная библиотекой, — тот же цикл. `*` после открытия у неё такой же, как у неизменённой копии, его ставит сам GUI Designer. **Уровень B — PASS**, C и D подтверждены генератором C#.
- Находка: GUI Designer молча не открывает второй проект с тем же `idField`. Генератор пишет константный GUID — первый кандидат фазы 3.
- Неудачная попытка: в Save As тройной клик не выделил имя, файл сохранился как `Home-cs.gdlHome-cs-saved.gdl` (переименован). Дальше — Ctrl+A. Исправлен `inspect`: popup и их контролы не выводились из-за неверных имён полей.
- Дальше: фаза 3 с `idField`, затем уровень F после включения Windows Sandbox пользователем.

## 2026-12-16 · В работе · Контейнер и NRBF на C#

- Создана `lib/ExtronStudio.GDL`: контейнер KP, модель, reader и writer NRBF, `GdlFile`, xunit-тесты и CLI `gdl inspect|roundtrip`. Зависимости — только BCL. Ссылок из `desktop/` и `studio/` нет.
- Все 14 образцов и 6 файлов прогонов, включая собранные с TGZ4, проходят побайтовый round-trip. Оракул `System.Formats.Nrbf` подключён только в тесты (взят из сборки экспортёра, в NuGet-кэше его нет) и совпадает по объектам, типам и строкам. 32/32 теста (E-013). **Уровень A — PASS**, B — PARTIAL: нет создания коллекций и проектов в C#.
- Неудачная попытка: константы сигнатур были записаны как «KK» (`0x04034B4B`) вместо «KP» (`0x0403504B`). Ошибку поймали тесты.
- В образцы добавлен собранный `Home-built.gdl` (`05503F46…`). Описан формат: [GDL_FORMAT.ru.md](../research/gdl/GDL_FORMAT.ru.md).
- Дальше: перенос генератора Home в C# и проверка в GUI Designer; отдельно — открыть в GUI Designer файл, изменённый библиотекой C#.

## 2026-12-16 · В работе · Уровень D пройден

- Card, Title, Mute, Volume нативные и редактируемые, их параметры совпадают с `home.json`. Правки Card и Title сохраняются (E-009). Кириллица в имени проекта, странице, текстах и состояниях проходит Verify и Build (E-010).
- `*` после открытия вызван тем, что GUI Designer встраивает системные шрифты Arial («Add PBFontResource»). Гипотеза про zOrder как причину опровергнута (E-008). Встраивать шрифты Microsoft не будем, поэтому `*` после открытия считаем нормой.
- В генератор внесены правила, как в проектах GUI Designer: zOrder = индекс, ссылки на шрифт `Arial Regular Bold Italic`, key color Transparent (E-011). Итоговый Home `EF24ABCA…` прошёл Verify 0/0, Save и Reopen (E-012). Добавлен `tools/gdl_lab/variants.py`.
- Дальше: фаза 6 — Container и Nrbf на C# в `lib/ExtronStudio.GDL`.

## 2026-12-16 · В работе · Синтетический Home прошёл GUI Designer

- Образцы перенесены в `.research/gdl/samples` с SHA-256. Round-trip прототипа подтверждён на 8 образцах. Контейнер совпадает с форматом GUI Designer ([журнал](../research/gdl/EXPERIMENTS.ru.md) E-001…E-004). Room-A/B и SharedPopup созданы экспортёром, а не GUI Designer.
- Home из JSON без доноров и DLL Extron открылся, был изменён (Mute Left 120), сохранён, открыт заново, прошёл Verify (0/0), Save and Build и повторное открытие (E-005, E-006). Skin, preview, палитра, Offline Page и стандартные ресурсы не обязательны, ресурсы и шрифты GUI Designer добавляет сам. Порядок записей (корень последним) не мешает.
- Бегунок Volume появился после записи имени `Slider Thumb` в генераторе (E-007). Эталонный SHA-256 Home теперь `1B2D5C97…`. Добавлены `tools/gdl_lab/audit.py` и `dump.py`.
- Дальше: уровень D (E-008…E-011), затем фаза 3 и начало библиотеки C#.

## 2026-12-16 · В работе · План разработки

- Составлен [план](../research/gdl/IMPLEMENTATION_PLAN.ru.md): фазы 0–8 с воротами, протокол эксперимента, критерии A–G, риски, условия остановки. Состояние и точка продолжения — в [README исследования](../research/gdl/README.ru.md).
- Аудит прототипа по чтению кода дал 13 гипотез (P1–P13): корень PBProject пишется последним, константный ID проекта, только однозаписный контейнер и др. Пока не проверены.
- Решения пользователя: образцы и прогоны — в `.research/gdl/` (добавлен в `.gitignore`), библиотека — `lib/ExtronStudio.GDL/`, GUI Designer проверяет агент через computer-use, уровень F — в Windows Sandbox. Sandbox пока не включён, включить до фазы 7 (нужны права администратора).
- Дальше: перенести эталоны из %TEMP% в `.research/gdl/samples/` с SHA-256, затем открыть свежий Home рядом с Room-A в GUI Designer.

## 2026-12-16 · Передача исследования

- [Прототип](../../tools/gdl_lab/) выделяет схему типов из образца отдельно от генерации. В предыдущем опыте на пяти файлах совпал ProjectGCP после чтения и записи. CLI прочитал синтетический Home, но обнаружились расхождения заливок и ресурсов.
- После исправления заливок повторить сравнение. Временный Home.gdl из %TEMP%/GDL-01004-67ed2e имел SHA-256 A1D559CCF8D00014FA3317E896D420ED3BF197F4CDE6EBA54AAEA8538BA805C2. Проверка GUI остановлена на стартовом диалоге до открытия файла.
- Дальше сгенерировать свежий Home и проверить открытие в GUI Designer рядом с контрольной копией Room-A. Зафиксировать первое расхождение. Редактирование и сборка не проверены.
