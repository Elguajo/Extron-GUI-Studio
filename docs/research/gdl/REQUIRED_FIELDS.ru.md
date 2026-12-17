# Поля PBProject · обязательность и поведение GUI Designer

Фаза 3 исследования 01-004, [раздел 7.1 плана](IMPLEMENTATION_PLAN.ru.md#71-минимальный-проект-раздел-9-задания). GUI Designer 1.28.0.7, профиль TLP Pro 1025M. Доказательства — в [журнале](EXPERIMENTS.ru.md) (E-015…E-017).

**Эталоны:** образцы из `samples/` — Room-A/B, доноры, Full-Test-Project и копии. Все они происходят из одного шаблона и имеют одинаковые ID и даты. **Синтетика:** генератор C# (`HomeGenerator`). **Проверка:** вариант Home с одним изменённым полем открыт в GUI Designer, затем Verify, для части вариантов Save As и Reopen (E-016, E-017). «Факт» опирается на эксперимент в GUI Designer, «Наблюдение» — на сравнение файлов до и после сохранения.

## Сводка

| Поле | Эталоны | Синтетика | Проверено | Вывод | Источник |
| --- | --- | --- | --- | --- | --- |
| `idField` | GUID `2cb5058d-…` у всех образцов | Новый GUID на проект, явный — для тестов | Разные и одинаковые GUID; `"not-a-guid"`; `""`; null | **Обязателен непустым.** GUID не обязателен. `""` и null открываются и проходят Verify 0/0, но страницы не рисуются, и сломанная отрисовка остаётся в процессе до перезапуска. Совпадение с открытым проектом допустимо: GUI Designer выдаёт новому ID в памяти. Save сохраняет ID, Save As выдаёт новый | Факт: E-015, E-016 |
| `versionInfoField` | `"0.0.1"` | `"0.0.1"` | null; `"abc"` | Не обязателен, формат свободный. Save увеличивает только `x.y.z` (+1 при Save, +2 при Save As), иначе значение остаётся как есть | Факт: E-015, E-016 |
| `creationDateField` | 2026-10-19 12:12:46, Kind Local | 2025-12-16 00:00, Kind Unspecified | `DateTime.MinValue` | Любая дата; GUI Designer её не меняет | Факт: E-016 |
| `revisionDateField` | = создание + 2,5 с | = создание | Не менялось | Save записывает текущее время (Kind Local) | Наблюдение: E-015 |
| `applicationBuildVersionInfoField` | `"1.28.0.7"` | `"1.28.0.7"` | Не менялось | — | — |
| `defaultPageField` | 100 (Full-Test 8, доноры 0) | ID страницы Home (100) | 999 при единственной странице 100 | **Обязан ссылаться на существующую страницу.** Иначе проект открывается, но Verify даёт ошибку «No default page exists for this project» | Факт: E-016 |
| `defaultLevelField` | `PBObjectReference` с «пустыми» ID (`UInt64.MaxValue`), тип 9 | То же | null | **Обязателен для Verify.** null открывается, но Verify падает: «Object reference not set to an instance of an object» | Факт: E-017 |
| `platformField` | `PBTLP1025MPlatform` / 300M по профилю | 1025M | null | **Обязателен.** null — проект виснет наполовину загруженным (`NullReferenceException` в `FileDocument.SetCaption`), нужен перезапуск GUI Designer. Модель в заголовке («TLP Pro 1025M») берётся отсюда. `sliderBitmap` при сохранении 0 → 2 | Факт: E-017; наблюдение: E-014 |
| `platformTypeField` | 30 (1025M), 44 (300M) | 30 | 44 при платформе 1025M | Не влияет на открытие, заголовок и Verify; несовпадение сохраняется как есть. Влияние на Build не проверено | Факт: E-017 |
| `screenSizeField` | Разрешение профиля (1280×800, 320×480) | 1280×800 | ширина 320 | **Задаёт размер страниц.** Первое открытие и Verify проходят, но Save записывает 320 в ширину страниц, а при следующем открытии GUI Designer сжимает и сдвигает контролы внутрь (`*`). Должен совпадать с разрешением платформы | Факт: E-017 |
| `resourceSetField` | ~1,5 МБ ресурсов | 2 бордера | null | **Обязателен.** null — проект молча не открывается (`NullReferenceException` в `PBSystem` при `LoadProject`). Состав ресурсов — фаза 4; шрифты GUI Designer дописывает сам (E-008) | Факт: E-017 |
| `paletteField` | `PBPalette`, 0 элементов, `"0.0.0"` | То же | null | **Не обязателен.** null открывается, проходит Verify 0/0, сохраняется как null и открывается снова | Факт: E-016 |
| `projectFont` | Arial 12 | Arial 12 | null | Не обязателен: null открывается, Verify 0/0, при Save GUI Designer подставляет Arial Black 18 | Факт: E-017 |
| `skinField` | null | null | В эталонах и синтетике null | Не обязателен | Факт: E-006 |
| `previewImageStreamField` | Bitmap 16885 байт | null | null во всех прогонах генератора | **Не обязателен.** GUI Designer создаёт превью при Save (Bitmap 9–10 КБ) | Факт: E-006, E-015 |
| `pagesField` | `List<PBPage>` | 1 страница | null; пустой список | **Обязателен как список.** null — молчаливый отказ (`NullReferenceException` в `RepairProjectManager.CleanModalPopupPageReference`). Пустой список открывается, но без страниц Verify даёт ошибку «No default page exists» | Факт: E-017 |
| `popupPagesField` | `List<PBPopupPage>` | Пустой список | null | **Обязателен как список.** null — проект молча не открывается: `ArgumentNullException` в `PBProject.GetPagesAndPopups()` при `LoadProject` (журнал исключений) | Факт: E-016 |
| `enableOfflineField` | false | false | true без страницы Offline | Допустим. Verify 0/0, сохраняется как true; страницу Offline GUI Designer не добавляет | Факт: E-016 |
| Offline Page | Есть в Full-Test (страница «Offline Page») | Нет | — | Не обязательна | Факт: E-006, E-016 |
| `checksum` | 0 | 0 | 12345 | Не проверяется: 12345 открывается, Verify 0/0, сохраняется как есть | Факт: E-017 |
| `buildStatusField` / `buildTypeField` / `buildPathField` | 1 / 0 / null | 1 / 0 / null | статус 0; тип 5 без сборки | На открытие и Verify не влияют. Verify и Save пишут 0 / 3 / `C:\ProgramData\Extron\Temp\Project<ID в памяти>`; Save and Build — 0 / 5. Влияние на Save and Build не проверено | Факт: E-017; наблюдение: E-006, E-015 |
| `applicationName`, `author` | null | null | — | Save and Build пишет `"GUI Designer"` и имя пользователя Windows | Наблюдение: E-006 |
| `contactsField`, `popupPageGroupsField` | Пустые списки | Пустые списки | null | Не обязательны: null открывается, Verify 0/0, сохраняется как null и открывается снова. В отличие от `popupPagesField` | Факт: E-017 |

## Правила для генератора

1. `idField` — непустая строка; генератор пишет новый GUID (`Guid.ToString("D")`), для воспроизводимости ID передаётся явно.
2. `defaultPageField` — ID одной из страниц `pagesField`; страниц не меньше одной.
3. `pagesField`, `popupPagesField`, `resourceSetField`, `platformField`, `defaultLevelField` — всегда объекты, не null. Остальные коллекции генератор тоже пишет пустыми списками, хотя `contactsField` и `popupPageGroupsField` допускают null.
4. `screenSizeField` равен разрешению платформы и размеру страниц: GUI Designer берёт из него размер страниц при сохранении.
5. `platformTypeField` согласован с объектом платформы (30 для 1025M). GUI Designer его не проверяет, но Build не проверен.
6. Версию, даты, палитру, превью, флаг Offline, `projectFont`, `checksum`, поля сборки можно оставлять как есть: GUI Designer принимает их и при необходимости обновляет сам.

## Методика

- Один вариант — одно поле: `gdl set <base> <out> <поле[.поле]> <значение|null>` (только копии).
- Открывать по одному проекту. GUI Designer — одноэкземплярное приложение: аргумент второго запуска теряется, пока загружается предыдущий проект, и это выглядит как молчаливый отказ (E-015). Ждать заголовок окна и ещё 8 с, перед запуском — пауза 3 с.
- Причину молчаливого отказа искать в `C:\Users\Public\Documents\Extron\GUI Designer\Log\ExceptionLog_*.log` — это KP-контейнер с одним текстовым файлом (читается `KpArchive` или zip после замены сигнатур `KP` → `PK`).
- После варианта, который портит процесс (пустой или null `idField`, null `platformField`), перезапускать GUI Designer через File → Exit и проверять контрольный base.
- В Save As ждать открытия диалога около 4 с и проверять имя файла перед Enter: при поздно открывшемся диалоге Enter уходит в пустое поле (E-017).
