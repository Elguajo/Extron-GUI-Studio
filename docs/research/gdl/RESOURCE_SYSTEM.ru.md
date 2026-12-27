# Система ресурсов GDL

Фаза 4 задачи 01-004 ([план 7.2](IMPLEMENTATION_PLAN.ru.md#72-ресурсы-раздел-10)). Документ отвечает на вопрос: какие ресурсы проекта Studio создаёт сам, какие исключает, а какие заменяет. Доказательства — опыты E-022…E-026 в [журнале](EXPERIMENTS.ru.md). Пути `runs/…` даны относительно `.research/gdl/` (вне Git).

**Статус: готов, ворота фазы 4 пройдены.** Home только со своими ресурсами проходит Open → Verify 0/0 → Save → Reopen без `*`. Варианты E-022…E-026 проходят тот же цикл.

## Итог

| Что | Решение Studio | Основание |
| --- | --- | --- |
| Ресурсы, на которые нет ссылок | **Исключаем.** В проект пишем только то, на что ссылается хотя бы один объект | В Room-A 69 из 75 ресурсов не используются, это 1022 КБ из 2262 КБ данных. Без них Room-A проходит Verify 0/0, Save и Reopen (E-022) |
| Изображения | **Создаём сами** из PNG пользователя: `PBImageResource` + `System.Drawing.Bitmap` с байтами PNG | Свой PNG 1280×800 — фон страницы, Verify 0/0, Save, Reopen. При Save GUI Designer перекодирует PNG (E-023) |
| Рамки (Border) | **Создаём сами** — `PBBorderResource` + `PBBorderInfo`, по одной на нужную форму | Своя рамка r30 t4 видна у Card в Border Type, Verify 0/0, Save, Reopen (E-024) |
| Шрифты | **Встраиваем только свободные** (OFL и подобные) с указанием происхождения. Шрифты Extron и Microsoft не встраиваем | Lato (OFL) рисуется, проходит Verify, Save и Reopen и попадает в `.tgz4` побайтово (E-025, ворота). У GUI Designer в образцах встроен Arial из `C:\WINDOWS\Fonts` — Studio так не делает |
| Шрифт проекта (`projectFont`) | **Заменяем** на свободный шрифт проекта | Иначе остаётся ссылка на «Arial Regular Bold Italic», которого в проекте нет |
| Бегунок слайдера | **Пишем ресурс** с именем `Slider Thumb`, содержимое не важно | Без ресурса с этим именем бегунок не рисуется (E-007). Сам бегунок GUI Designer рисует белым кругом: в `.tgz4` попадает `8.png` 26×26 его отрисовки, наш PNG не используется (ворота). Свой ресурс он сохраняет и свой по умолчанию тогда не добавляет |
| Preview (`previewImageStreamField`) | **Не пишем** (null) | Не обязателен для Open, Save, Verify и Build (E-006, E-016). При каждом Save GUI Designer рисует его заново: свой и пустой Bitmap заменены (E-026) |
| Ресурсы по умолчанию GUI Designer | **Не пишем.** Их добавляет сам GUI Designer при Save | После Save каждый проверенный проект получил изображения по умолчанию и Arial/Arial Black, около 1,5 МБ, даже Home-gate4, где все ссылки закрыты своими ресурсами |

## Инвентаризация (2.2a)

Команда: `gdl resources <file.gdl>... [--all]`. Ссылка совпадает с ресурсом по паре «имя и тип». Типы: 2 — изображение, 6 — рамка, 7 — шрифт.

| Образцы | Ресурсов | Border (исп.) | Font (исп.) | Image (исп.) | Неиспользуемых, КБ |
| --- | ---: | --- | --- | --- | ---: |
| Room-A, Room-B, SharedPopup и их копии | 75 | 33 (3) | 3 (2) | 39 (1) | 69 · 1022 |
| Full-Test-Project (сохранён GUI Designer) | 73 | — | — | — | 33 · 708 |
| Доноры 1025M и 300M portrait | 73 | — | — | — | 55 · 868 |
| tlp-pro-300m-portrait-v2 | 75 | — | — | — | 68 · — |
| Home.prev-synthetic | 2 | 2 | 0 | 0 | 0 |
| Home-built, Home-gate3 (после Save в GUI Designer) | 12 | 2 | 2 (1) | 8 (1) | ≈ 1500 |

Во всех образцах из экспортёра есть ссылка на отсутствующий ресурс «Arial Black Regular Bold Italic» (тип 7). GUI Designer её принимает.

## Классы и поля

Все ресурсы наследуют `PBResource`: `nameField`, `typeField` (ResourceTypeEnum), `languageField` (`en-US`), `filenameField`, `sizeField`, `authorField` (ResourceAuthorEnum: 0 — GUI Designer, 1 — пользователь), `indexField`, `mIsDefault`, `dataField`.

| Класс | Тип | `dataField` | Собственные поля |
| --- | ---: | --- | --- |
| `PBImageResource` | 2 | `System.Drawing.Bitmap` с одним членом `Data` — byte[] с файлом PNG без изменений | `widthField`, `heightField`, `horizontalResolutionField`, `verticalResolutionField` (96), `bitDepthField` (32 с альфой, 24 без), `frameCountField` (1) |
| `PBFontResource` | 7 | byte[] — файл TrueType целиком (`00010000…`) | `familyNameField`, `styleNameField` (List&lt;string&gt;), `windowsFamilyNameField`, `windowsStyleNameField`, `embeddedFileNameField` (null) |
| `PBBorderResource` | 6 | `PBBorderInfo`: форма, стиль, радиус, толщина, глубина, свет | — ; `sizeField` всегда 474 |
| `PBResourceReferenceImage/Font/Border` | — | — | `resourceNameField`, `resourceTypeField`; ссылка без имени допустима |

**Правила имён.**
- Шрифт называется `<семейство> Regular Bold Italic`: один ресурс покрывает все начертания, `styleNameField` = [«Regular Bold Italic»], `windowsStyleNameField` = «Regular». Ссылки шрифтов используют то же имя (E-011).
- Изображение и рамка называются свободно. Имя `Slider Thumb` зарезервировано для бегунка слайдера.
- Имя уникально в пределах типа.

**Где ссылки.**
- Изображения: `PBState.buttonImageField`, `PBControl+backgroundImageField` (страница, Image), `PBLevel.gaugeFillImageField`, `PBSlider.sliderThumbImageField`.
- Шрифты: `PBFont.fontResourceReferenceField` у каждого контрола, у каждого состояния кнопки и у `projectFont`.
- Рамки: `PBControl+borderField`.

## API библиотеки

`ExtronStudio.Gdl.Generation.GdlResources`:

- `List(doc)` — ресурсы с числом ссылок.
- `AddImage(doc, name, png, fileName)` — размеры и глубина берутся из заголовка PNG. Принимает 8-битный RGB или RGBA.
- `AddFont(doc, family, ttf, fileName)` — только TrueType. Лицензию проверяет вызывающий код: библиотека встраивает тот файл, который ей дали.
- `AddBorder(doc, name, cornerRadius, thickness)`.
- `RemoveUnused(doc, filter)` — удаляет ресурсы без ссылок. Затем `NrbfCompactor` убирает недостижимые записи и восстанавливает определения классов.

`GraphBuilder.Extend(doc)` добавляет объекты в существующий документ. ID продолжаются после наибольшего |id| — это правило E-018. Уже определённые классы пишутся через ClassWithId.

Генератор Home встраивает свободный шрифт проекта: `HomeGenerator.CreateFile(spec, id, font: GdlFont.Load(family, path))`. `GdlFont` проверяет TrueType и лицензию в таблице `name`: принимает SIL OFL, Apache и Ubuntu Font Licence, отвергает шрифты, где указаны Microsoft или Extron. Arial отвергается: его лицензия — «Microsoft supplied font».

Команды CLI для опытов: `res-prune`, `res-add-image`, `res-add-font`, `res-use-font`, `res-add-border`, `res-preview`. Справка — `gdl` без аргументов.

## Шрифты и лицензии

- Встраиваем только шрифты под OFL-1.1 или совместимой лицензией. Происхождение указываем вместе с файлом.
- Опыты E-025 и ворота используют Lato Regular (Łukasz Dziedzic, OFL-1.1). Файл побайтово равен google/fonts@7085eb8 `ofl/lato/Lato-Regular.ttf`, SHA-256 `d636e468…f185b251`, взят из локального набора craft-fonts; та же копия лежит в `D:\DEV\GUI-Studio\vendor\craft-fonts`. В Git файл не попадает: он лежит только в `.research/gdl/runs`.
- Для замены Arial по метрикам подходит Liberation Sans 2.1.5 (Red Hat, OFL-1.1, данные Arimo). Он нужен для `.tgz4`: Save and Build кладёт туда `arial.ttf` и `ariblk.ttf`.
- Ссылки на системный шрифт недостаточно (E-025, 34b). Если Lato не установлен в системе, GUI Designer показывает в свойствах «Lato», а рисует другим шрифтом. Verify проходит 0/0, ресурс при Save не появляется. Поэтому Studio всегда встраивает шрифт.
- В `.tgz4` каждый встроенный шрифт кладётся отдельным файлом (`lato-regular.ttf`), а `layout.json` перечисляет их в `NonDefaultFontResources`. `arial.ttf` и `ariblk.ttf` попадают в пакет всегда: это ресурсы по умолчанию GUI Designer.

## Недостатки GUI Designer (кандидаты в таблицу MODERN_EDITOR_PRACTICES)

| Поведение | Доказательство | Решение Studio |
| --- | --- | --- |
| При Save в проект добавляются ресурсы по умолчанию, около 1,5 МБ, даже если они не используются | Home-built, Home-gate3 (инвентаризация) | Писать только используемые ресурсы, показывать размер проекта |
| Очистка неиспользуемых ресурсов спрятана в вопрос при Save and Build и не трогает ресурсы по умолчанию; обычный Save их добавляет снова. В шаблонах экспортёра лежат 69 неиспользуемых из 75 | Room-A (инвентаризация), E-022, ворота (`build-optimization-dialog.jpg`) | Писать только используемые ресурсы, показывать размер проекта и что его занимает |
| В проект встраивается системный Arial — шрифт Microsoft — и попадает в `.tgz4` | Room-A (`C:\WINDOWS\Fonts\arial.ttf`), `.tgz4` из E-006 | Только свободные шрифты с указанием происхождения; Liberation Sans вместо Arial |
| Ссылка на отсутствующий шрифт не считается ошибкой: Verify 0/0, шрифт молча подменяется при отрисовке | E-025 (34b), «Arial Black Regular Bold Italic» во всех шаблонах | Проверка ссылок ресурсов в Studio до экспорта |
| Свой PNG при Save перекодируется и становится больше (108 → 188 КБ) | E-023 | Хранить исходный PNG пользователя без изменений |

## Открытые вопросы

1. Как панель рисует бегунок слайдера и можно ли его заменить своим изображением — вместе с изучением `.tgz4` по документации Extron (очередь EXPERIMENTS, после фазы 5).
2. Нужен ли панели `arial.ttf` в `.tgz4`, если ни один объект не использует Arial. Ответ — по документации Extron, не разбором загрузки.
