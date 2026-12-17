# Модель объектов GDL

Фаза 5 задачи 01-004 ([план 7.3](IMPLEMENTATION_PLAN.ru.md#73-контролы-раздел-11)): схема контролов, дублирующиеся поля, значения по умолчанию. Доказательства — опыты E-027 и далее в [журнале](EXPERIMENTS.ru.md). Пути `runs/…` даны относительно `.research/gdl/` (вне Git).

**Статус: начато.** Иерархия и поля собраны по образцам без GUI Designer. Опыты, где нужен полный контроль экрана, ждут его — см. «Следующие шаги».

## Источники

| Образец | Кто сохранил | Чем полезен |
| --- | --- | --- |
| Full-Test-Project (300M) | GUI Designer 1.28.0.7 | Единственный образец со многими типами, записанный самим GUI Designer: Page, Popup, Shape, Label, Button, Level, Image, Line, DateTime, Popup Page Reference |
| Доноры 1025M и 300M portrait | Неизвестно, эталоны экспортёра | Те же типы, другая платформа |
| Room-A и копии | Экспортёр | Единственный `PBSlider` — Volume |
| Home-gate4 и прогоны фазы 4 | GUI Designer после Save | Shape, Label, Button, Slider из генератора после сохранения |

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
| `PBPopupPage` (наследует `PBPage`) | — | `DefaultPopupPageSize`, `DefaultModalPopupPageSize`, `popupReferencesField`, `timeoutField`, `modalField`, `hasReferencesField`, `groupNameField`, `groupIDField` |
| `PBShape` | 13 | — |
| `PBLabel` | 11 | `shapeTypeField`, `styleField`, `cornerRadiusField` |
| `PBImage` | — | `shapeTypeField`, `styleField`, `cornerRadiusField` |
| `PBButton` | 7 | `TLPPressFeedbackStateID`, `TLPDefaultStateID`, `HidePressFeedback`, `HideVisualFeedback`, `HideTextFeedback` |
| `PBSlider` | 27 | ориентация, `minValueField`/`maxValueField`, заливка (цвет, изображение, тип), бегунок (тип, изображение `Slider Thumb`, цвет, размер), `sliderTrackWidth`, `showSliderTickMarksField`, `SliderThumbRectFactor`, TLP-ID изображений |
| `PBLevel` | — | ориентация, тип отображения, диапазон, заливка, индикатор, `ebusControlIDField`, прямоугольники индикатора, `VolumeLED*` |
| `PBLine`, `PBDateTime`, `PBPopupPageReference` | — | 11, 17 и 8 своих полей; разбор — после базовых типов |

Состояния кнопки: `PBStates.mItems` — `List<PBState>`. У `PBState` 34 своих поля: текст, шрифт, цвета, изображения. Шрифт — `PBFont`: `nameField`, `pointSizeField`, `styleField`, `fontResourceReferenceField`.

Пустые ячейки ObjectType пока не проверены.

## Дублирующиеся поля

Геометрия записана 4 раза: без префикса (тип контрола), `PBControl+`, `PBControlBase+`, `PBDrawObject+`. `userIdField` и `_isConfigurable` записаны 3 раза. У `PBPopupPage` есть ещё одна копия — `PBPage+`.

**В образцах копии всегда совпадают.** Проверено на 227 страницах и контролах (Page, Popup Page, Shape, Label, Button, Level, Image, Line, DateTime) в Full-Test-Project, обоих донорах и Room-A.

| Поле | Копий | Расхождений в образцах | Что берёт GUI Designer |
| --- | ---: | ---: | --- |
| `leftField`, `topField`, `widthField`, `heightField` | 4 | 0 | Отрисовка по `PBDrawObject+leftField` (E-027, только Open). Панель свойств и Save — не проверены |
| `userIdField` (Control ID) | 3 | 0 | E-028 подготовлен |
| `_isConfigurable` | 3 | 0 (везде null) | — |

Правило генератора до конца опытов: писать все копии одинаковыми. Так делают GUI Designer и генератор Home.

## Следующие шаги

Нужен полный контроль экрана:

1. E-027 до конца: выбрать Mute, прочитать Left в панели свойств, Verify, Save — какие копии GUI Designer перезаписывает.
2. E-028: включить «Show Control Info», прочитать ID у Mute, Verify, Save.
3. Эталоны по умолчанию: новый проект 1025M в GUI Designer, по одному объекту каждого типа (Page, Shape, Label, Button, Slider, Level, Popup Page, Popup Page Reference, Image), Save. По этому файлу — значения по умолчанию каждого типа. В библиотеку переносим только правила и числа, не бинарные заготовки.
4. Затем по порядку плана: Page → Shape → Label → Button и состояния → Slider → Popup Page → Image. Для каждого типа — обязательные поля, значения по умолчанию, enum, что меняет Save.
