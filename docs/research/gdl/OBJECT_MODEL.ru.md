# Модель объектов GDL

Фаза 5 задачи 01-004 ([план 7.3](IMPLEMENTATION_PLAN.ru.md#73-контролы-раздел-11)): схема контролов, дублирующиеся поля, значения по умолчанию. Доказательства — опыты E-027 и далее в [журнале](EXPERIMENTS.ru.md). Пути `runs/…` даны относительно `.research/gdl/` (вне Git).

**Статус: в работе.** Готовы иерархия, правило дублирующихся полей (E-027, E-028) и эталон значений по умолчанию нового проекта 1025M (E-029). Дальше — разбор типов по порядку плана.

## Источники

| Образец | Кто сохранил | Чем полезен |
| --- | --- | --- |
| Full-Test-Project (300M) | GUI Designer 1.28.0.7 | Единственный образец со многими типами, записанный самим GUI Designer: Page, Popup, Shape, Label, Button, Level, Image, Line, DateTime, Popup Page Reference |
| Доноры 1025M и 300M portrait | Неизвестно, эталоны экспортёра | Те же типы, другая платформа |
| Room-A и копии | Экспортёр | Единственный `PBSlider` — Volume |
| Home-gate4 и прогоны фазы 4 | GUI Designer после Save | Shape, Label, Button, Slider из генератора после сохранения |
| `runs/2026-12-18-E-029/01-new-1025m-all-types.gdl` | GUI Designer, новый проект | **Эталон значений по умолчанию**: по одному объекту 11 типов на 1025M |

Команды: `gdl classes <files> [--class PBName…]` — классы, экземпляры, значения каждого поля и согласованность дублей; `gdl set-control <in> <out> <control> member=value…` — копия с изменёнными полями одного контрола.

## Иерархия

Все контролы и страницы наследуют одну цепочку. Число полей:

| Класс | Полей | Что содержит |
| --- | ---: | --- |
| `PBObject` | 2 | `typeField` (ObjectTypeEnum), `mLocked` |
| `PBDrawObject` | 5 | `indexField`, `leftField`, `topField`, `widthField`, `heightField` |
| `PBControlBase` | 14 | `nameField`, `idField` (Object ID), `userIdField` (Control ID), `commentsField`, `statesField`, `mCreationFlags`, `mTemplateApplicationIDsField`, `_isHardwareBased`, `_HwID`, `_isConfigurable`, геометрия |
| `PBControl` | 42 | Оформление: фон, рамка, изображения, текст, шрифт, цвета, `zOrderField`, `isSizeLockedField`, даты, `TLPImageID`, геометрия, `userIdField` |
| Тип контрола | 6–30 | Свои поля и ещё одна копия геометрии и `userIdField` |

Собственные поля типа (кроме копий геометрии и `userIdField`):

| Тип | ObjectType | Свои поля |
| --- | ---: | --- |
| `PBPage` | 4 | `controlsField`, `CustomImageUpload` |
| `PBPopupPage` (наследует `PBPage`) | 5 | `DefaultPopupPageSize`, `DefaultModalPopupPageSize`, `popupReferencesField`, `timeoutField`, `modalField`, `hasReferencesField`, `groupNameField`, `groupIDField` |
| `PBPopupPageReference` | 6 | `popupPageIDField` (PBPopupPageID), `modalField` |
| `PBDateTime` | 8 | шаблон, часовой пояс (Windows и Linux), летнее время, форма, стиль и радиус рамки |
| `PBShape` | 13 | — |
| `PBLabel` | 11 | `shapeTypeField`, `styleField`, `cornerRadiusField` |
| `PBImage` | 10 | `shapeTypeField`, `styleField`, `cornerRadiusField` |
| `PBLine` | 12 | `startPointField`, `startCapField`, `endPointField`, `endCapField`, `thicknessField` |
| `PBButton` | 7 | `TLPPressFeedbackStateID`, `TLPDefaultStateID`, `HidePressFeedback`, `HideVisualFeedback`, `HideTextFeedback` |
| `PBSlider` | 27 | ориентация, `minValueField`/`maxValueField`, заливка (цвет, изображение, тип), бегунок (тип, изображение `Slider Thumb`, цвет, размер), `sliderTrackWidth`, `showSliderTickMarksField`, `SliderThumbRectFactor`, TLP-ID изображений |
| `PBLevel` | 9 | ориентация, тип отображения, диапазон, заливка, индикатор, `ebusControlIDField`, прямоугольники индикатора, `VolumeLED*` |

Состояния кнопки: `PBStates.mItems` — `List<PBState>`. У `PBState` 34 своих поля: текст, шрифт, цвета, изображения. Шрифт — `PBFont`: `nameField`, `pointSizeField`, `styleField`, `fontResourceReferenceField`.

## Дублирующиеся поля

Геометрия записана 4 раза: без префикса (тип контрола), `PBControl+`, `PBControlBase+`, `PBDrawObject+`. `userIdField` и `_isConfigurable` записаны 3 раза. У `PBPopupPage` есть ещё одна копия — `PBPage+`.

**В образцах копии всегда совпадают.** Проверено на 227 страницах и контролах (Page, Popup Page, Shape, Label, Button, Level, Image, Line, DateTime) в Full-Test-Project, обоих донорах и Room-A.

| Поле | Копий | Расхождений в образцах | Главная копия | Доказательство |
| --- | ---: | ---: | --- | --- |
| `leftField`, `topField`, `widthField`, `heightField` | 4 | 0 | `PBDrawObject+…`: по ней рисует редактор и заполняет панель свойств; Save переписывает ею остальные копии | E-027 (`leftField`) |
| `userIdField` (Control ID) | 3 | 0 | `PBControlBase+userIdField`: её показывает панель свойств; Save переписывает ею остальные копии | E-028 |
| `_isConfigurable` | 3 | 0 (везде null) | — | — |

**Правила.**
- Генератор пишет все копии одинаковыми, как GUI Designer после Save.
- Читатель берёт `PBDrawObject+` для геометрии и `PBControlBase+userIdField` для Control ID: при расхождении GUI Designer видит именно их. `gdl inspect` так и делает.
- Для `topField`, `widthField` и `heightField` вывод перенесён с `leftField` по аналогии: они объявлены в тех же классах. Отдельно не проверялись.

## Значения по умолчанию (E-029)

Новый проект TLP Pro 1025M (Blank, шрифт проекта Arial), на Page1 по одному объекту каждого типа. Полный список полей — `runs/2026-12-18-E-029/01-defaults-by-class.txt`.

**Идентификаторы.**
- Object ID (`idField`) нумеруется с 0 в порядке добавления, отдельно для контролов страницы и для страниц. Page1 = 0, Popup Page1 = 1, Offline Page = 65535. Button1 = 0, Level1 = 1, … Popup Page Reference1 = 8.
- Control ID (`userIdField`) GUI Designer выдаёт только Button, Level, Slider, Image и Label: 1…5 по порядку. У Line, Shape, Date/Time и Popup Page Reference он 0. Page1 — 0, Popup Page1 — 1, Offline Page — 65535.
- `zOrderField` равен порядку добавления (0…8), у страниц −1.

| Тип | ObjectType | Размер | Главное по умолчанию |
| --- | ---: | --- | --- |
| Page | 4 | 1280×800 | фон белый (KnownColor 164), `isSizeLockedField` true, `mCreationFlags` 1666 |
| Popup Page | 5 | 200×160 | Fill Color белый, Border Type не задан (панель свойств), `modalField` false, `hasReferencesField` false, `mCreationFlags` 2690. Offline Page — модальная 1280×800, флаги 425986 |
| Popup Page Reference | 6 | 100×100 | ссылка не назначена; Verify предупреждает: popup без ссылок |
| Button | 7 | 100×70 | текст, шрифт, цвета и изображения у самого контрола null: всё лежит в двух состояниях (Off, On); `textAlignmentField` 0 |
| Date/Time | 8 | 450×60 | шаблон `dddd, MMMM d, yyyy H:mm:…`, пояс из системы (UTC+05:00), форма 1, радиус 0 |
| Level | 9 | 15×583 | вертикальный (ориентация 2), 0…100, фон — изображение «Level», заливка «Level Selected» |
| Image | 10 | 100×100 | фон — изображение «Default Image» (1920×1080 из ресурсов по умолчанию) |
| Label | 11 | 70×50 | текст «Label», форма 1, радиус 5, текст чёрный |
| Line | 12 | 200×20 | от точки 6 к точке 2, концы 1, толщина 1 |
| Shape | 13 | 832×50 | рамка «2D Rounded Rectangle», заливка прозрачная |
| Slider | 27 | 60×583 | вертикальный (2), 0…100, бегунок 60×60 тип 2 с изображением «Slider Thumb», дорожка 15, изображения «Level» и «Level Selected» |

Общее у всех контролов: `mCreationFlags` 8395, `isSizeLockedField` false, `dynamicTextField` true, `TLPImageID` −1, текст чёрный (35), фон прозрачный (27).

**Отличия генератора Home от эталона**, которые проверка GUI Designer уже допустила (E-012, E-014, ворота фаз 3 и 4):
- `mCreationFlags`: генератор пишет 2 у контролов и 2097154 у страницы, как в образцах экспортёра;
- слайдер горизонтальный, с другими размерами;
- у кнопки текст и шрифт заданы и на самом контроле.

Влияет ли `mCreationFlags` на что-нибудь — открытый вопрос.

## Page (E-030)

Страница — `PBPage`, ObjectType 4. Список контролов — `controlsField` (`List<PBControl>`). Геометрия и Control ID записаны в копиях, как у контролов.

| Поле | Новая страница GUI Designer | Обязательность | Источник |
| --- | --- | --- | --- |
| `mCreationFlags` | 1666; у страниц образцов 2097154 | любое из двух; в сборку не попадает | E-029, E-030 |
| `mTemplateApplicationIDsField` | пустой `List<ulong>` | null тоже принимается | E-030 |
| `backgroundImageField` | ссылка на изображение с пустым именем | null принимается; панель свойств тогда показывает пустое поле вместо `(none)` | E-030 |
| `borderColorField` | Transparent (27) | Color(0) принимается | E-030 |
| `buttonImageLayoutField` | 3 | 0 принимается | E-030 |
| `buttonImageKeyColorField` | null | прозрачный PBKeyColor принимается | E-030 |
| `isSizeLockedField` | true | — | E-029 |
| `zOrderField` | −1 | — | E-029 |
| `<TLPImageID>k__BackingField` | −1 | Verify или Save пишет 0 | E-030 |

**Что меняет Save.** Из полей страницы — только `TLPImageID` (−1 → 0). Значения из таблицы GUI Designer не выравнивает: оба набора сохраняются как есть.

**Сборка.** `layout.json` двух проектов с разными наборами значений совпадает, кроме имени файла, ID проекта и даты. Поля таблицы на пакет для панели не влияют.

**Правило библиотеки.** Новая страница пишется со значениями нового объекта GUI Designer (`GdlDefaults.Designer`). Чтение принимает оба набора.

## Следующие шаги

1. По порядку плана 7.3: Shape → Label → Button и состояния → Slider → Popup Page → Image. Для каждого типа сравнить эталон E-029, образцы и генератор. Записать обязательные поля, enum и что меняет Save. Один опыт на тип: генератор пишет объект по эталону, GUI Designer проходит Open → Verify → Save → Reopen.
2. `mCreationFlags` контролов: 8395 у эталона против 2 у генератора. У страницы флаги на сборку не влияют (E-030).
3. Line, Date/Time и Popup Page Reference — после базовых типов: генератор их пока не пишет.
