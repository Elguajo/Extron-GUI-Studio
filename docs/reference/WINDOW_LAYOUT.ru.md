# Настройка окон: Blender и Adobe

22 декабря 2026 года · [Современные редакторы](MODERN_EDITOR_PRACTICES.ru.md) · [Дизайн-система приложения](../../desktop/DESIGN.md)

Это исследование: решения по Studio здесь только предложены. Ни Blender, ни программы Adobe не запускали.

| Программа | Источник | Насколько надёжно |
| --- | --- | --- |
| Blender | [Код](https://github.com/blender/blender/tree/d812e0543394c5b4ad2141769d70d7bdfa3e1eb0) (main, `d812e054`) и [исходники руководства](https://projects.blender.org/blender/blender-manual/src/branch/main/manual/interface/window_system) | Прочитаны |
| Adobe | Выдержки поиска по официальной справке | Ниже. Код закрыт, страницы целиком не открывались, на компьютере программ Adobe нет. Названия меню проверять в программе |

## Blender: откуда берётся «как угодно»

Окно разбито на области без зазоров и наложений, и **любая область может показывать любой редактор**. Постоянных «левой панели» и «инспектора» нет: структура проекта и свойства — такие же редакторы, как 3D-вид. Из этого правила следуют все операции ниже.

| Действие | Как | В коде |
| --- | --- | --- |
| Изменить размер | Тянуть границу. Ctrl — шаги, Shift — соседние выровненные границы вместе | `screen.area_move` |
| Разделить | Тянуть из угла внутрь своей области или правый щелчок по границе | `area_split`, `area_options` |
| Объединить, переставить | Тянуть из угла в другую область: к краю — встать рядом, в центр — заменить. Есть Join и Swap в меню границы | `area_join`, `area_swap` |
| Вынести в отдельное окно | Shift+тянуть угол наружу или View → Area | `area_dupli` |
| Развернуть одну область | Ctrl+Space. Режим фокуса Ctrl+Alt+Space прячет и служебные панели | `screen_full_area` |
| Части внутри области | Toolbar T, боковая панель N, заголовок сверху или снизу, размер краем, стянуть в ноль и вернуть стрелкой | `region_toggle`, `region_flip`, `region_scale` |
| Блоки внутри боковой панели | Свернуть, переставить за ручку, закрепить | Руководство, `struct Panel` |
| Рабочие пространства | Вкладки сверху: добавить из шаблона, копировать, переименовать, переставить, удалить | `WORKSPACE_OT_*` |

### Как устроено

- **Геометрия.** Три списка: вершины, рёбра, области. Область — четыре вершины, поэтому соседи делят рёбра и щелей не бывает ([`DNA_screen_types.h`](https://github.com/blender/blender/blob/d812e0543394c5b4ad2141769d70d7bdfa3e1eb0/source/blender/makesdna/DNA_screen_types.h)).
- **Содержимое отдельно от места.** У области есть тип редактора и стопка прежних: при возврате редактор находит своё состояние.
- **Внутри области** — части с выравниванием и своим размером. Размер хранится без учёта масштаба интерфейса.
- **Защита от поломки** ([`screen_geometry.cc`](https://github.com/blender/blender/blob/d812e0543394c5b4ad2141769d70d7bdfa3e1eb0/source/blender/editors/screen/screen_geometry.cc)). Ширина не меньше 29 точек интерфейса, высота — не меньше заголовка, слишком маленькую область делить нельзя. При изменении окна раскладка масштабируется пропорционально. Верхняя и нижняя строки окна вынесены из разбиения.
- **Притяжение при стыковке.** Половина прилипает сама (Alt отключает), с Ctrl — шаги по 1/8 ([`screen_ops.cc`](https://github.com/blender/blender/blob/d812e0543394c5b4ad2141769d70d7bdfa3e1eb0/source/blender/editors/screen/screen_ops.cc)).
- **Разворот не портит раскладку.** Строится временный экран, исходный возвращается тем же сочетанием.
- **Сохранение.** Пространства лежат внутри `.blend`. Настройка **Load UI** решает, брать ли раскладку из открываемого файла. Свой старт сохраняют через File → Defaults → Save Startup File. Список «добавить пространство» собирается из стартового файла пользователя и заводских ([`workspace_edit.cc`](https://github.com/blender/blender/blob/d812e0543394c5b4ad2141769d70d7bdfa3e1eb0/source/blender/editors/screen/workspace_edit.cc)). Шаблоны приложения (2D-анимация, скульптинг, монтаж и другие) подменяют набор целиком.

## Adobe: та же свобода, другая модель

Свобода похожая, устройство другое. У Blender делят само окно на плитки. У Adobe переставляют **именованные панели**: пристыковывают, складывают во вкладки или отпускают плавать.

| Действие | Как | Где подтверждено |
| --- | --- | --- |
| Пристыковать или сгруппировать | Тянуть за вкладку. Подсвеченная зона у края ставит рядом, в середине или на вкладках — в группу | [Premiere](https://helpx.adobe.com/premiere/desktop/get-started/tour-the-workspace/dock-group-undock-panels.html), [Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/dock-undock-panels.html) |
| Плавающая панель, второй монитор | Отпустить вне зоны. В Premiere и After Effects — тянуть с Ctrl | [Premiere](https://helpx.adobe.com/premiere/desktop/get-started/tour-the-workspace/dock-group-undock-panels.html), [After Effects](https://helpx.adobe.com/after-effects/desktop/get-started/get-familiar-with-the-interface/workspaces-panels-viewers.html) |
| Стопка групп | Группы свёрнуты друг под другом. Alt+щелчок по вкладке разрешает раскрыть несколько | [After Effects](https://helpx.adobe.com/after-effects/desktop/get-started/arrange-and-manage-panels/stack-panel-groups.html) |
| Свернуть в значки | Колонка целиком. Узкая колонка теряет подписи | [Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/collapse-expand-icons.html) |
| Спрятать всё | Tab. Shift+Tab оставляет инструменты и верхнюю полосу | [Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/hide-show-panels.html) |
| Показать спрятанное на время | Подвести мышь к краю, если включено Auto-Show Hidden Panels | Там же |
| Развернуть одну панель | Клавиша `` ` `` или двойной щелчок по вкладке | [After Effects](https://helpx.adobe.com/after-effects/desktop/get-started/get-familiar-with-the-interface/workspaces-panels-viewers.html) |
| Запретить сдвиг | Window → Workspace → Lock Workspace | [Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/move-panels.html) |
| Панель действий на холсте | Contextual Task Bar: переместить, закрепить, спрятать, вернуть на место | [Illustrator](https://helpx.adobe.com/illustrator/using/contextual-task-bar.html) |

**Рабочие среды.** Готовые наборы под задачу и свои, через меню Window. Программа сама помнит последнюю расстановку, а Reset возвращает сохранённый вид (в Premiere Alt+Shift+0). Photoshop по выбору сохраняет в среде ещё клавиши и меню, After Effects — расположение по мониторам. Источники: [Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/save-custom-workspaces.html), [Premiere](https://helpx.adobe.com/premiere/desktop/get-started/tour-the-workspace/change-create-reset-workspaces.html), [Illustrator](https://helpx.adobe.com/illustrator/desktop/get-started/learn-the-basics/manage-workspaces.html), [After Effects](https://helpx.adobe.com/after-effects/desktop/get-started/get-familiar-with-the-interface/workspaces-panels-viewers.html), [восстановление в Photoshop](https://helpx.adobe.com/photoshop/desktop/get-started/learn-the-basics/restore-workspaces.html).

**Боковые панели Studio** с 23.12.2026 прикрепляются и открепляются по этой модели: [05-015](../history/05-015-panel-layout.md), а с 24.12.2026 складываются во вкладки и меняют ширину: [05-062](../history/05-062-panel-tabs.md). Разделы ниже описывают состояние до этого.

## Что есть у нас

| | PopkaStudio (`6b369e8`) | Studio сейчас |
| --- | --- | --- |
| Расположение | Холст на всё окно, карточки поверх | То же |
| Боковые панели | Закреплены | Закреплены, сворачиваются |
| Перемещение | Нет | Панель режимов и панель выравнивания ([05-014](../history/05-014-tools-panel.md)) |
| Разделитель экранов и слоёв | Двигается, положение сохраняется, двойной щелчок возвращает половину | Двигается. Положение после перезапуска не сохраняется, возврата двойным щелчком нет |
| Размер окна | Задаёт браузер | Всегда открывается 1440 × 900, не запоминается |
| Сброс раскладки | Только разделитель | Ctrl+Alt+0 |

## Что взять (предложения)

**Сейчас, без смены концепции:**

1. Сохранять положение разделителя и вернуть двойной щелчок из PopkaStudio.
2. Запоминать размер окна и развёрнутое состояние. Если прежний монитор отключён, открывать на доступном. Adobe тоже помнит последнюю расстановку сама.
3. Режим фокуса: одна клавиша прячет все панели, повторная возвращает прежнее. Есть и в Blender, и в Adobe. Клавишу выбрать отдельно: Tab у нас нужен для перехода между элементами.

**Свободная раскладка — по образцу Adobe.** Решение пользователя от 22.12.2026. Панели с именами и стыковка к краям меньше ломают холст на всё окно, чем разбиение всего окна на плитки. Макет, состояния и последствия — в [05-015](../history/05-015-panel-layout.md). Прикрепление, плавающие панели, вкладки, ширина и отдельные окна для второго монитора перенесены в WPF. Именованных раскладок и деления панелей на части нет.

Это отход от PopkaStudio ([план](../EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md), раздел о внешнем виде) и пересмотр решения от 20.12.2026 из [05-007](../history/05-007-canvas.md).

**Чтобы дверь осталась открытой:** новую панель делать отдельным видом со своей моделью, как [Core/Panels](../../desktop/Core/Panels), без расчёта на постоянное место в окне. Раскладку хранить в настройках пользователя: не в проекте и не в GDL. Здесь мы расходимся с Blender, потому что проект передают другим людям.

**Правила, если дойдёт до свободной раскладки:** минимальные размеры, общий сброс, блокировка от случайного сдвига, пересчёт при изменении окна и мониторов, одна операция для мыши и меню, разворот как временное состояние.

## Ограничения разбора

- Код Blender распространяется по GPL-2.0-or-later, Studio — по MIT. Берём поведение и идеи, код не копируем.
- Сайты `docs.blender.org`, `developer.blender.org` и `helpx.adobe.com` отклонили автоматические запросы. Правила проектирования интерфейса Blender и Adobe не читали.
- Не разбирали: дополнения Blender на Python, темы, клавиатурные схемы, миграцию раскладок старых файлов.
