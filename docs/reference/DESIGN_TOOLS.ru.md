# Инструменты Design: что взять из Figma, Illustrator и Framer

19 декабря 2026 года · [История 05-002](../history/05-002-design-tools.md) · Модуль [UI & UX](../../GOVERNANCE.md#modules) · [Этап 05](../DEVELOPMENT_ROADMAP.ru.md#следующие-этапы) · [Принцип](MODERN_EDITOR_PRACTICES.ru.md#принцип) · [Инструменты компоновки GUI Designer](GUI_DESIGNER_GAPS.ru.md#инструменты-компоновки)

Документ разбирает механику трёх редакторов по задачам автора панели. Он служит основой для критериев этапа 05 и частично этапов 06 и 09. Пока пункт не перенесён в критерии этапа с проверкой «вход → результат», он остаётся предложением.

## Границы

- **Нижняя граница — набор GUI Designer.** Выделение рамкой, выравнивание по выделению, странице и сетке, одинаковый размер, равные интервалы, порядок наложения, сетка и шаг сдвига от 1 до 250 px ([перечень](GUI_DESIGNER_GAPS.ru.md#инструменты-компоновки)). Эти функции нужны для паритета. Figma, Illustrator и Framer подсказывают, как сделать их удобнее.
- **Формат задаёт GDL.** Геометрия хранится целыми пикселями панели (`rect` в документе Studio тоже целый). Порядок наложения записывается в `zOrderField`, блокировка — в `mLocked` и `isSizeLockedField` ([модель объектов](../research/gdl/OBJECT_MODEL.ru.md)). Значит, порядок и блокировка проходят через экспорт и импорт без потерь, а их смысл в GUI Designer нужно сверить.
- **Не берём векторное рисование.** Pen, булевы операции, Shape Builder, градиентные сетки и эффекты Illustrator в GDL не попадают: Shape имеет заливку и рамку. Сложная графика остаётся ресурсом Image, его готовят в другом редакторе (этапы 06 и 08).
- **Не берём адаптивную вёрстку сайта.** Брейкпоинты Framer решают задачу ширины окна браузера. У панели размер экрана фиксирован профилем. Близкая задача у нас — перенос макета на другой профиль (этап 09).

## Что уже есть

| Механика | PopkaStudio, [6b369e8](https://github.com/Elguajo/Extron-GUI-Studio/tree/6b369e8cd4414bb119d4c65382b450206aab61eb/studio/web/js) | Extron GUI Studio сейчас |
| --- | --- | --- |
| Выбор | Один объект щелчком (`state.sel`) | Один объект щелчком, выбор переживает Design ↔ Logic |
| Перемещение | Перетаскивание, привязка в 6 px к центральным линиям экрана с направляющими, Alt — без привязки (`stage.js`, `SNAP`) | Нет. Ручки выбора рисуются (5 px), но не работают |
| Размер | Угловая ручка (`handleAt`, курсор `nwse-resize`) | Нет |
| Клавиатура | Стрелки 1 px, Shift — 10 px, Ctrl+D — копия, Delete, Ctrl+Z / Ctrl+Y со склейкой жеста (`main.js`) | V — Move, H — Hand, Space держит Hand, 1–3 — режимы, Esc |
| Вид | Масштаб ±25 %, вписать, Space и средняя кнопка двигают вид в Map | Hand, масштаб справа внизу |
| Добавление | Плитки «Добавить»: щелчок или перетаскивание на экран | Button, Label, Shape, Slider в нижнем баре, неактивны до этапа 05 |

## Сравнение по задачам

Источник по каждому редактору указан ссылкой. Пометка «по памяти» означает, что справка этого не описывает и поведение нужно проверить в приложении перед проектированием.

### Первая волна — минимум для этапа 05

Без этих пунктов Home не собрать с нуля на холсте. Решение пользователя от 19.12.2026: первая волна целиком внесена в [критерии этапа 05](../DEVELOPMENT_ROADMAP.ru.md#следующие-этапы). Вторая волна и пункты «Позже» остаются предложениями.

| Задача | Figma | Illustrator | Framer | Предложение для Studio | Проверка «вход → результат» |
| --- | --- | --- | --- | --- | --- |
| **Перемещение с привязкой** | Привязка к краям и центрам соседей, красные линии | [Smart Guides](https://helpx.adobe.com/illustrator/desktop/measure-and-align/grids-and-guides/work-with-smart-guides.html): края и центры соседних объектов | Аналогично, по памяти | Расширить привязку PopkaStudio: к краям и центрам экрана и соседних контролов. Порог 6 px экрана, как в `stage.js`. Alt отключает привязку | Тянуть Mute к Label → появляется линия, левый край Mute равен левому краю Label. То же с Alt → линии нет, x свободный. Жест — один шаг undo |
| **Целые пиксели панели** | [Snap to pixel grid](https://help.figma.com/hc/en-us/articles/360041065034-Adjust-your-zoom-and-view-options), фреймы привязаны всегда | [Pixel Perfect, Align to Pixel Grid](https://helpx.adobe.com/illustrator/desktop/get-started/learn-the-basics/pixel-preview-mode-for-web-graphics.html) | — | Формат: координаты и размеры всегда целые пиксели панели при любом масштабе. Отключить нельзя | При 50, 100 и 200 % сдвинуть и растянуть Mute мышью → в `rect` только целые числа, GDL проходит Verify 0/0 |
| **Изменение размера** | 8 ручек, Shift — пропорции, Alt — от центра (по памяти) | То же (по памяти) | То же (по памяти) | 8 ручек вместо одной угловой PopkaStudio. Shift и Alt как в образцах. Привязка краёв работает и при растягивании | Растянуть Volume за правую ручку к краю Mute → правые края совпали, высота не изменилась |
| **Множественный выбор** | [Shift-щелчок, рамка](https://help.figma.com/hc/en-us/articles/360040449873) | Shift-щелчок, рамка | То же | Shift-щелчок, рамка, Ctrl+A. Рамка выбирает целиком охваченные объекты. Правило GUI Designer «справа налево — затронутые» ([перечень](GUI_DESIGNER_GAPS.ru.md#инструменты-компоновки)) решить отдельно: в Figma его нет | Рамкой охватить Mute и Volume → выбраны оба, общая рамка выделения. Стрелка → оба сдвинуты, один шаг undo |
| **Выравнивание по ключевому объекту** | [Выравнивание](https://help.figma.com/hc/en-us/articles/360039956914-Adjust-alignment-rotation-position-and-dimensions) по выделению, один объект — по родительскому фрейму | [Align To Key Object](https://helpx.adobe.com/illustrator/using/moving-aligning-distributing-objects.html): щелчок по объекту в выделении делает его ключом, он остаётся на месте | — | Выравнивание по выделению, а при одном объекте — по экрану, как в Figma. Ключевой объект из Illustrator: повторный щелчок по уже выбранному отмечает его, остальные выравниваются к нему | Выбрать Mute, Volume и Label, щёлкнуть Mute ещё раз, «по левому краю» → у всех x равен x Mute, сам Mute на месте |
| **Равные интервалы с точным значением** | Distribute, поля «space between» | [Distribute Spacing](https://helpx.adobe.com/illustrator/desktop/manage-objects/arrange-objects/distribute-objects-by-specific-distances.html) с числом, ключевой объект неподвижен | Gap у Stack | Равные интервалы по выделению и с заданным числом. Ключевой объект не двигается | Пять кнопок источников, интервал 16 → все промежутки 16 px, ключевая кнопка на месте |
| **Порядок наложения** | Вперёд и назад, перетаскивание в слоях | Arrange | Слои | Команды «на передний план», «назад» и перетаскивание в панели слоёв. Формат: порядок пишется в `zOrderField` | Поднять Label над Shape → Label рисуется сверху, в GDL порядок тот же, после повторного открытия он сохранился |
| **Копия с повтором сдвига** | Alt-перетаскивание, Ctrl+D повторяет последний сдвиг (по памяти) | Transform Again, Ctrl+D (по памяти) | — | Ctrl+D и Alt-перетаскивание. Повтор сдвига удобен для рядов кнопок источников. Копия получает новые ID поиском вверх, как в ядре 02 | Alt-перетащить Mute на 100 px вправо, Ctrl+D → третья кнопка ещё на 100 px правее. Control ID у копий новые и уникальные |
| **Блокировка** | Lock в слоях | Lock | Lock | Блокировка объекта в слоях и с клавиатуры. Формат: `mLocked`, сверить смысл с GUI Designer до экспорта | Заблокировать Shape → щелчок по нему не выбирает его, рамка выделения его пропускает. После экспорта GUI Designer показывает Shape заблокированным |

### Вторая волна — удобство после минимума

| Задача | Образец | Предложение для Studio | Проверка «вход → результат» |
| --- | --- | --- | --- |
| **Измерение расстояний** | Figma: выбрать объект, держать Alt, навести на второй, [красные линии с числами](https://help.figma.com/hc/en-us/articles/360039956974-Measure-distances-between-layers) | Alt над соседом показывает расстояния в пикселях панели. Без режима и без инструмента | Выбрать Mute, Alt над Volume → видно расстояние по x и y, оно равно разнице `rect` |
| **Подсказка равных интервалов при перетаскивании** | Illustrator: [Spacing Guides](https://helpx.adobe.com/illustrator/desktop/measure-and-align/grids-and-guides/smart-guides-options.html) | При перетаскивании показать метку, когда интервал до соседа равен соседнему интервалу | Три кнопки с шагом 20, тянуть четвёртую → на шаге 20 метки и привязка |
| **Tidy up и ручки интервалов**. Сделано: [05-106](../history/05-106-smart-selection.md) | Figma: [Smart selection](https://help.figma.com/hc/en-us/articles/360040450233-Arrange-layers-with-Smart-selection) — у равномерного ряда ручки между объектами, Tidy up выстраивает ряд или сетку | Для ряда кнопок источников. Протянуть ручку интервала → меняются все интервалы. Порядок в ряду меняется перетаскиванием | Четыре кнопки с шагом 20, потянуть ручку до 24 → все шаги 24, один шаг undo |
| **Шаг сдвига** | Figma: [малый и большой сдвиг](https://help.figma.com/hc/en-us/articles/4404575206295-Set-small-and-big-nudge-values) 1 и 10 | Оставить 1 и 10 из PopkaStudio. Большой шаг настраивается от 1 до 250, как в GUI Designer | Большой шаг 8, Shift+→ → Mute сдвинут на 8 px |
| **Сетка и направляющие** | Figma: сетки фрейма. Illustrator: направляющие с линеек. Framer: [сетка на брейкпоинт](https://www.framer.com/help/articles/layout-grids/) | Сетка колонок профиля и направляющие из линеек. Хранятся в документе Studio, в GDL не попадают | Сетка 12 колонок на 1280 px → кнопка прилипает к колонке. GDL после экспорта такой же, как без сетки |
| **Пакетное переименование и Control ID** | Figma: [Rename layers](https://help.figma.com/hc/en-us/articles/360039958934-Rename-Layers), Ctrl+R, нумерация и шаблоны | Одно окно для имён и Control ID: шаблон «Src $n», начальный ID и шаг. Конфликты видны до применения. Заменяет Auto-Assign и Offset GUI Designer | Выбрать пять кнопок, «Src $n», ID от 201 шагом 1 → Src 1…Src 5, ID 201…205. При занятом 203 окно показывает конфликт и не применяет правку |

Общая правка со значением «разные», выбор похожих и палитра команд уже описаны в [современных практиках](MODERN_EDITOR_PRACTICES.ru.md#что-взять-из-современной-практики) и здесь не повторяются.

### Позже — этапы 06 и 09

| Задача | Образец | Предложение для Studio | Этап |
| --- | --- | --- | --- |
| **Состояния кнопки как варианты** | Figma: [варианты](https://help.figma.com/hc/en-us/articles/360056440594-Create-and-use-variants). Framer: [hover и press](https://www.framer.com/learn/component-variants/) как варианты с переходом | Normal, Pressed и Feedback показывать рядом, как набор вариантов. Правка одного состояния не трогает другие. Формат: состояния кнопки GDL | 06 |
| **Компоненты и переменные экземпляра** | Figma: компоненты. Framer: [переменные](https://www.framer.com/academy/lessons/stack-variables) вместо лишних вариантов | Уже предложено в [практиках](MODERN_EDITOR_PRACTICES.ru.md#что-взять-из-современной-практики). Из Framer взять правило: у экземпляра меняются только объявленные поля, например текст и Control ID | 06 |
| **Ряд с автоматическим интервалом** | Figma: [auto layout](https://help.figma.com/hc/en-us/articles/360040451373-Guide-to-auto-layout). Framer: [Stack](https://www.framer.com/academy/lessons/framer-fundamentals-stacks-and-relative-positioning) | Ряд кнопок как конструкция Studio. При экспорте раскрывается в абсолютные `rect`. Риск: GDL после импорта на этапе 08 уже не знает о ряде. Решать после Tidy up | 06, 08 |
| **Привязки к краям при смене профиля** | Figma: [constraints](https://help.figma.com/hc/en-us/articles/360039956914-Adjust-alignment-rotation-position-and-dimensions) | Нужны, если один проект переносится на панель другого размера | 09 |
| **Прототип и переходы** | Figma: прототип. Framer: [триггеры](https://www.framer.com/help/articles/using-triggers/) | Уже есть как Logic и Try по механике Map PopkaStudio. Анимаций перехода у панели нет, Smart Animate не берём | — |

## Порядок работ, предложение

1. **Перемещение и размер с целыми пикселями и undo одним жестом.** На этом стоят все остальные пункты. Риск — точность координат при 150 % масштаба Windows и при масштабе холста не 100 %.
2. **Привязка к краям и центрам с направляющими.** Продолжение механики PopkaStudio.
3. **Множественный выбор и рамка.** Без них нет выравнивания и общей правки.
4. **Выравнивание с ключевым объектом, равные интервалы, порядок, копия с повтором, блокировка.**
5. Вторая волна по выбору пользователя.

Плитки инструментов в нижнем баре (Button, Label, Shape, Slider) включаются вместе с шагом 1, поведение описано в [04-006](../history/04-006-bottom-toolbar.md#как-это-ложится-на-studio).

## Что добавить в Toolbar, предложение

24 декабря 2026 года · [История 05-046](../history/05-046-fill-panels.md). По решению владельца в списке Toolbar стоят только инструменты, без команд меню File, Edit, View, Window и Help. Пункт 2 сделан на Control Panel в [05-057](../history/05-057-align-tools.md), пункты 1, 4 и 5 — на Toolbar в [05-058](../history/05-058-toolbar-tools.md). Пункты 3 и 6 не сделаны.

GUI Designer сверен по встроенной справке 1.28 (Layout Menu, Edit Menu, View Menu, Easy Assist Toolbar), Figma — по страницам из [источников](#источники). В самих программах поведение не проверялось.

| Порядок | Инструмент | GUI Designer | Figma | Studio сейчас | Объём |
| --- | --- | --- | --- | --- | --- |
| 1 | **Размер**: одинаковая ширина, высота, размер | Make Same Width, Height, Size по первому выбранному | В прочитанных страницах нет | Группа «Размер» на Toolbar и в меню | Сделано, [05-058](../history/05-058-toolbar-tools.md) |
| 2 | **Выравнивание по экрану**, шесть команд | Page Left, Right, Top, Bottom и центры, выделение двигается как целое | Shift+щелчок по кнопке выравнивания двигает группу целиком | Шесть кнопок на Control Panel и меню «Слой», группа двигается целиком ([05-057](../history/05-057-align-tools.md)) | Сделано, в списке Toolbar нет |
| 3 | **Блокировка** | Lock: свойства объекта или всей страницы нельзя менять | Ctrl+Shift+L: слой не двигается на холсте, свойства менять можно | Замок и глаз в списке слоёв, Ctrl+2 и Ctrl+3, как в Illustrator ([05-075](../history/05-075-clipboard-keys.md)) | Сделано, [05-071](../history/05-071-lock-hide.md). В GDL блокировка не пишется: сначала сверить `mLocked`, см. вопросы ниже |
| 4 | **Копировать и вставить оформление** | Copy и Paste Properties с выбором свойств | Страница справки не найдена | Ctrl+Shift+C и V, без выбора свойств. Control ID не переносится: в GUI Designer его можно скопировать вместе с оформлением | Сделано, [05-058](../history/05-058-toolbar-tools.md) |
| 5 | **Навести порядок** (Tidy up) | Нет | Выстраивает ряд, столбец или сетку с одинаковыми промежутками | Ряд, столбец или сетка по выбору пользователя | Сделано, [05-058](../history/05-058-toolbar-tools.md) |
| 6 | **Размер по тексту** | Size to Text | В прочитанных страницах нет | Нет | Средний: ширина текста в Studio должна совпасть с GUI Designer. Size to Image — после ресурсов этапа 06 |

Проверка для пункта 1: выбрать Mute, затем Volume, «Одинаковый размер» → Volume 172 × 66, Mute не изменился, одна отмена.

**Не для Toolbar.**

- Увеличить, уменьшить и убрать промежуток (GUI Designer). По решению владельца 24.12.2026 они стоят на Control Panel рядом с точным числом.
- Показ Control ID, знак перекрытия, оттенки серого, скрытие popup (GUI Designer). Это переключатели вида, их место в меню View или в строке состояния.
- Новые контролы: Image, Line, Level, Date/Time. Их место в нижнем баре рядом с Button и Label, этап 06.
- Frame, Section, Slice, Pen, Pencil и комментарии (Figma). Для макета панели не нужны, см. [границы](#границы).

## Открытые вопросы

- Жест ключевого объекта при выравнивании. Отложено пользователем 20.12.2026. В таблице выше его назначает повторный щелчок, как в Illustrator, но с [05-010](../history/05-010-group-selection.md) такой щелчок оставляет выбранным один слой, как в Figma. Предложение: сохранить поведение Figma и назначать ключевой объект другим жестом. До решения повторный щелчок не менять.
- Правило рамки GUI Designer «справа налево — затронутые». В Figma его нет. Взять как дополнительный жест или отказаться?
- Смысл `mLocked` и `isSizeLockedField` в GUI Designer: блокирует ли он перемещение, размер или и то, и другое. Сверить опытом до экспорта блокировки.
- Поведение «по памяти» из таблиц проверить в Figma и Illustrator перед проектированием.

## Источники

- Figma: [выравнивание и размеры](https://help.figma.com/hc/en-us/articles/360039956914-Adjust-alignment-rotation-position-and-dimensions), [Smart selection](https://help.figma.com/hc/en-us/articles/360040450233-Arrange-layers-with-Smart-selection), [выбор слоёв](https://help.figma.com/hc/en-us/articles/360040449873), [измерение расстояний](https://help.figma.com/hc/en-us/articles/360039956974-Measure-distances-between-layers), [шаг сдвига](https://help.figma.com/hc/en-us/articles/4404575206295-Set-small-and-big-nudge-values), [вид и пиксельная сетка](https://help.figma.com/hc/en-us/articles/360041065034-Adjust-your-zoom-and-view-options), [переименование слоёв](https://help.figma.com/hc/en-us/articles/360039958934-Rename-Layers), [auto layout](https://help.figma.com/hc/en-us/articles/360040451373-Guide-to-auto-layout), [варианты](https://help.figma.com/hc/en-us/articles/360056440594-Create-and-use-variants).
- Illustrator: [перемещение, выравнивание и распределение](https://helpx.adobe.com/illustrator/using/moving-aligning-distributing-objects.html), [распределение на заданное расстояние](https://helpx.adobe.com/illustrator/desktop/manage-objects/arrange-objects/distribute-objects-by-specific-distances.html), [Smart Guides](https://helpx.adobe.com/illustrator/desktop/measure-and-align/grids-and-guides/work-with-smart-guides.html), [параметры Smart Guides](https://helpx.adobe.com/illustrator/desktop/measure-and-align/grids-and-guides/smart-guides-options.html), [пиксельная сетка](https://helpx.adobe.com/illustrator/desktop/get-started/learn-the-basics/pixel-preview-mode-for-web-graphics.html).
- Framer: [Frames и Stacks](https://www.framer.com/academy/lessons/framer-fundamentals-stacks-and-relative-positioning), [переменные Stack](https://www.framer.com/academy/lessons/stack-variables), [сетки](https://www.framer.com/help/articles/layout-grids/), [варианты компонентов](https://www.framer.com/learn/component-variants/), [триггеры](https://www.framer.com/help/articles/using-triggers/).
- PopkaStudio: [stage.js](https://github.com/Elguajo/Extron-GUI-Studio/blob/6b369e8cd4414bb119d4c65382b450206aab61eb/studio/web/js/stage.js) — `SNAP`, `handleAt`, `down`. [main.js](https://github.com/Elguajo/Extron-GUI-Studio/blob/6b369e8cd4414bb119d4c65382b450206aab61eb/studio/web/js/main.js) — клавиатура.

Справку Framer частично составляют уроки Academy разного возраста. Интерфейс мог измениться, сверять с текущей версией.
