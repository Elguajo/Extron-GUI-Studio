# Поля PBProject · обязательность и поведение GUI Designer

Фаза 3 исследования 01-004, [раздел 7.1 плана](IMPLEMENTATION_PLAN.ru.md#71-минимальный-проект-раздел-9-задания). GUI Designer 1.28.0.7, профиль TLP Pro 1025M. Доказательства — в [журнале](EXPERIMENTS.ru.md).

**Эталоны:** образцы из `samples/` — Room-A/B, доноры, Full-Test-Project и копии. Все они происходят из одного шаблона и имеют одинаковые ID и даты. **Синтетика:** генератор C# (`HomeGenerator`). **Проверка:** вариант Home с одним изменённым полем открыт в GUI Designer, затем Verify, для части вариантов Save As и Reopen (E-016). «Факт» опирается на эксперимент в GUI Designer, «Наблюдение» — на сравнение файлов до и после сохранения.

## Сводка

| Поле | Эталоны | Синтетика | Проверено | Вывод | Источник |
| --- | --- | --- | --- | --- | --- |
| `idField` | GUID `2cb5058d-…` у всех образцов | Новый GUID на проект, явный — для тестов | Разные и одинаковые GUID; `"not-a-guid"`; `""`; null | **Обязателен непустым.** GUID не обязателен. `""` и null открываются и проходят Verify 0/0, но страницы не рисуются, и сломанная отрисовка остаётся в процессе до перезапуска. Совпадение с открытым проектом допустимо: GUI Designer выдаёт новому ID в памяти. Save сохраняет ID, Save As выдаёт новый | Факт: E-015, E-016 |
| `versionInfoField` | `"0.0.1"` | `"0.0.1"` | null; `"abc"` | Не обязателен, формат свободный. Save увеличивает только `x.y.z` (+1 при Save, +2 при Save As), иначе значение остаётся как есть | Факт: E-015, E-016 |
| `creationDateField` | 2026-10-19 12:12:46, Kind Local | 2025-12-16 00:00, Kind Unspecified | `DateTime.MinValue` | Любая дата; GUI Designer её не меняет | Факт: E-016 |
| `revisionDateField` | = создание + 2,5 с | = создание | Не менялось | Save записывает текущее время (Kind Local) | Наблюдение: E-015 |
| `applicationBuildVersionInfoField` | `"1.28.0.7"` | `"1.28.0.7"` | Не менялось | — | — |
| `defaultPageField` | 100 (Full-Test 8, доноры 0) | ID страницы Home (100) | 999 при единственной странице 100 | **Обязан ссылаться на существующую страницу.** Иначе проект открывается, но Verify даёт ошибку «No default page exists for this project» | Факт: E-016 |
| `defaultLevelField` | `PBObjectReference` с «пустыми» ID | То же | — | Не проверено | — |
| `platformField`, `platformTypeField`, `screenSizeField` | По профилю | 1025M, 30, 1280×800 | — | Не проверено. `platformField.sliderBitmap` GUI Designer меняет 0 → 2 при сохранении | Наблюдение: E-014 |
| `resourceSetField` | ~1,5 МБ ресурсов | 2 бордера | — | Не проверено; GUI Designer дописывает шрифты при открытии (E-008) | Фаза 4 |
| `paletteField` | `PBPalette`, 0 элементов, `"0.0.0"` | То же | null | **Не обязателен.** null открывается, проходит Verify 0/0, сохраняется как null и открывается снова | Факт: E-016 |
| `projectFont` | Arial 12 | Arial 12 | — | Не проверено | — |
| `skinField` | null | null | В эталонах и синтетике null | Не обязателен | Факт: E-006 |
| `previewImageStreamField` | Bitmap 16885 байт | null | null во всех прогонах генератора | **Не обязателен.** GUI Designer создаёт превью при Save (Bitmap 9–10 КБ) | Факт: E-006, E-015 |
| `pagesField` | `List<PBPage>` | 1 страница | — | Не проверено (null и пустой список) | — |
| `popupPagesField` | `List<PBPopupPage>` | Пустой список | null | **Обязателен как список.** null — проект молча не открывается: `ArgumentNullException` в `PBProject.GetPagesAndPopups()` при `LoadProject` (журнал исключений) | Факт: E-016 |
| `enableOfflineField` | false | false | true без страницы Offline | Допустим. Verify 0/0, сохраняется как true; страницу Offline GUI Designer не добавляет | Факт: E-016 |
| Offline Page | Есть в Full-Test (страница «Offline Page») | Нет | — | Не обязательна | Факт: E-006, E-016 |
| `checksum` | 0 | 0 | — | 0 принимается, остаётся 0 после Save | Наблюдение: E-006, E-015 |
| `buildStatusField` / `buildTypeField` / `buildPathField` | 1 / 0 / null | 1 / 0 / null | Не менялись | Verify и Save пишут 0 / 3 / `C:\ProgramData\Extron\Temp\Project<ID в памяти>`; Save and Build — 0 / 5. Значения на входе не проверялись | Наблюдение: E-006, E-015 |
| `applicationName`, `author` | null | null | — | Save and Build пишет `"GUI Designer"` и имя пользователя Windows | Наблюдение: E-006 |
| `contactsField`, `popupPageGroupsField` | Пустые списки | Пустые списки | — | Не проверено. По аналогии с `popupPagesField` null рискован | Гипотеза |

## Правила для генератора

1. `idField` — непустая строка; генератор пишет новый GUID (`Guid.ToString("D")`), для воспроизводимости ID передаётся явно.
2. `defaultPageField` — ID одной из страниц `pagesField`.
3. Коллекции (`popupPagesField` и, до проверки, остальные `List<T>`) — пустой список, не null.
4. Версию, даты, палитру, превью, флаг Offline можно оставлять как есть: GUI Designer принимает их и обновляет сам.

## Методика

- Один вариант — одно поле: `gdl set <base> <out> <поле[.поле]> <значение|null>` (только копии).
- Открывать по одному проекту. GUI Designer — одноэкземплярное приложение: аргумент второго запуска теряется, пока загружается предыдущий проект, и это выглядит как молчаливый отказ (E-015). Ждать заголовок окна и ещё 8 с, перед запуском — пауза 3 с.
- Причину молчаливого отказа искать в `C:\Users\Public\Documents\Extron\GUI Designer\Log\ExceptionLog_*.log` — это KP-контейнер с одним текстовым файлом (читается `KpArchive` или zip после замены сигнатур `KP` → `PK`).
- После варианта, который портит процесс (пустой или null `idField`), перезапускать GUI Designer через File → Exit и проверять контрольный base.
