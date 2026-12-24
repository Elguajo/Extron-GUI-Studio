<div align="center">

<img src="docs/screenshots/studio-logo.png" alt="" width="80" />

<h1>Extron GUI Studio</h1>

<h4>Соберите панель TouchLink Pro, свяжите экраны и нажмите кнопки. Без оборудования.</h4>

<p>Независимый редактор для Windows. Для дизайнеров и AV-интеграторов, которые создают интерфейсы Extron TouchLink Pro.</p>

[![Build](https://img.shields.io/github/actions/workflow/status/Elguajo/Extron-GUI-Studio/community.yml?branch=main&style=flat&logo=github&label=Build&color=3B82F6)](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain)
[![Stage](https://img.shields.io/badge/stage-05%20·%20preview-3B82F6?style=flat)](ROADMAP.md)
[![Platform](https://img.shields.io/badge/Windows%20x64-.NET%2010-0B1A33?style=flat&logo=dotnet&logoColor=white)](#установка)
[![License](https://img.shields.io/badge/license-MIT-0B1A33?style=flat)](LICENSE)

[**Сайт**](https://elguajo.github.io/Extron-GUI-Studio/)&nbsp;&bull;&nbsp;[Установка](#установка)&nbsp;&bull;&nbsp;[Дорожная карта](ROADMAP.md)&nbsp;&bull;&nbsp;[Блог разработки](docs/blog/README.md)&nbsp;&bull;&nbsp;[Обсуждения](https://github.com/Elguajo/Extron-GUI-Studio/discussions)&nbsp;&bull;&nbsp;[Как помочь](CONTRIBUTING.md)

[English](README.md) · **Русский**

<br />

<img src="docs/screenshots/studio-editor-light.png" alt="Экран Hall audio из примера Restaurant в Design: на холсте источники звука, громкость и зоны, слева экраны и слои, справа положение и состояния выбранной кнопки Mute" width="100%" />

</div>

<br />

Extron GUI Designer задаёт формат проекта TouchLink Pro: контролы, Object ID и Control ID, файлы GDL, которые должны проходить Verify и Save and Build. Studio сохраняет этот формат, а работу с макетом строит иначе. Холст один, режимов два: **Design** для макета и **Logic** для поведения. Из обоих запускается **Try**.

> [!NOTE]
> **Предварительная версия.** Уже сейчас можно собрать, связать, проверить и сохранить многостраничный проект. Экспорт в GDL работает для одностраничных макетов TLP Pro 1025M на основе примера Home. Что дальше, показывает [дорожная карта](ROADMAP.md).

## Проекты

У каждого проекта своя вкладка со своей историей отмены и видом холста. Плюс открывает новый холст. Выберите справа тачпанель или нарисуйте холст любого размера, а панель выберите позже.

<div align="center">
<img src="docs/screenshots/studio-new-canvas-light.png" alt="Три проекта во вкладках: на пустом поле рисуется холст 480 × 300 пикселей, справа список тачпанелей" width="80%" />
</div>

## Design

Рисуйте кнопки, надписи, фигуры и ползунки. В инспекторе меняйте положение, текст, цвета и состояния Normal, Feedback и Pressed. Выделите несколько слоёв рамкой или с **Shift**, чтобы вместе перемещать их, копировать и менять порядок.

Края и центры притягиваются к экрану и соседним контролам, у равных промежутков виден размер. Удерживайте **Alt**, чтобы двигать свободно.

Control Panel под меню показывает цвета, надпись и кегль выбранного. Состояния кнопки стоят в инспекторе справа. Если ничего не выбрано, на ней стоят типы контролов экрана: щелчок выбирает все контролы типа. Если выбран один, первая кнопка выбирает на экране все контролы с тем же видом. Если выбрано несколько контролов, одно значение получают все, а на панели стоят инструменты выравнивания из GUI Designer: по выбранному, по экрану и промежутки — равные, больше, меньше или без них. Чтобы изменить размер всех сразу, тяните угол или сторону общей рамки. Кнопка **☰** настраивает состав и порядок, соседняя закрывает панель.

<div align="center">
<img src="docs/screenshots/studio-group-light.png" alt="На панели Restaurant выбраны четыре источника звука, на углах общей рамки точки: на Control Panel кнопки выравнивания и промежутков, в инспекторе промежуток 12 пикселей" width="80%" />
</div>

Панель инструментов слева делает выбранные контролы одного размера, выстраивает их в ряд, столбец или сетку, переносит оформление одного контрола на другие и меняет порядок слоёв. Кнопка **…** под инструментами выбирает, какие из них стоят на панели. Такая же **…** в инспекторе настраивает его разделы. Панель инструментов и боковые панели прикрепляются к любому краю или плавают: тяните их за точки вверху. Если отпустить одну боковую панель на другой, они встанут в одно место во вкладках. Ширину боковой панели меняет её внутренний край.

Все команды собраны в одном меню за иконкой Studio. **Ctrl+K** находит команду по названию, **Ctrl+\\** оставляет только холст. Окно бывает тёмным и светлым: **Настройки → Общие → Тема**.

<div align="center">
<img src="docs/screenshots/studio-toolbar-list-light.png" alt="Список инструментов рядом с панелью: выбраны Size, Tidy up, Layer order, Copy appearance и Paste appearance" width="80%" />
</div>

<div align="center">
<img src="docs/screenshots/studio-snapping-light.png" alt="Кнопка Stage mics встаёт в ряд с соседними: направляющие отмечают общие края и два равных промежутка по 12 пикселей" width="80%" />
</div>

## Logic

Все страницы и всплывающие окна видны рядом, каждая связь показана стрелкой. Нажмите **L** и протяните линию от кнопки к экрану. Инструмент остаётся включённым для следующей связи. Конец стрелки можно перетащить на другой экран. Строка поведения в инспекторе меняет событие и удаляет связь. Там же Object ID, Control ID и Studio JSON.

<img src="docs/screenshots/studio-restaurant-logic-light.png" alt="Logic с экранами Home, Hall audio, Terrace audio и Video wall: стрелки показывают, какая кнопка какой экран открывает, в инспекторе действие Press → Hall audio" width="100%" />

## Try

Нажимайте кнопки, как на панели. Страницы переключаются, всплывающие окна открываются и закрываются, ползунки двигаются. **Esc** возвращает в исходный режим, проект остаётся прежним.

<div align="center">
<img src="docs/screenshots/studio-try.gif" alt="Работа Try: Audio открывает свою страницу, уровень Program растёт, Home возвращает назад, End meeting открывает окно подтверждения, Cancel закрывает его" width="80%" />
<br />
<sub>Записано в Studio. Круг отмечает касание.</sub>
</div>

## Файлы, экспорт и агенты

- **Работа не теряется.** Отмена и повтор действуют для каждой правки. Через две секунды после изменения Studio пишет черновик, после сбоя предлагает его восстановить и [не затирает файл, изменённый другой программой](docs/history/05-006-project-files.md).
- **Свой файл проекта.** Studio сохраняет проекты в `.sgdl`: экраны, связи и номера Extron в одном файле. Прежние `.studio.json` открываются. Следующее устройство файла описано в [черновике](docs/format/SGDL_SPEC.ru.md).
- **Экспорт без GUI Designer.** Откройте Home, измените его, и Studio запишет GDL с фигурами, надписями, кнопками и ползунками. Новые и многостраничные проекты пока не экспортируются. Пять проверочных макетов прошли Verify без ошибок и предупреждений, затем Save and Build в [GUI Designer 1.28.0.7](docs/history/05-001-native-export-button.md). Если что-то пока нельзя перенести, Studio объясняет причину и не создаёт файл.
- **Доступно ИИ-агентам.** Через [MCP-сервер](desktop/Mcp/README.ru.md) агенты читают и правят проекты по stdio теми же операциями ядра, что и редактор.

### Поддерживаемые панели

| Панель | Правка и Try | Экспорт в GDL |
| :-- | :-- | :-- |
| **TLP Pro 1025M** · 1280 × 800 | Да, эталонная панель | Одностраничные макеты на основе Home |
| **TLP Pro 300M** · 320 × 480, портрет | Новый проект получает верный размер, холст ещё не проверен | Пока нет |
| **TLP Pro 1035M** | Запланирован аппаратный пилот | Пока нет |
| **Холст своего размера** | Да | После выбора тачпанели, с теми же ограничениями |

На физической панели файлы ещё не проверялись. Доказательства каждой проверки собраны в [матрице совместимости](COMPATIBILITY.md).

## Установка

Studio работает в Windows x64. Стабильного выпуска пока нет.

| Вариант | Что нужно | Как |
| :-- | :-- | :-- |
| **Dev v0.3.8-preview** | Windows x64 | Скачайте [установщик](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.8-preview). В него входит .NET Desktop Runtime. |
| **Тестовая сборка** | [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) и аккаунт GitHub | Откройте последнюю успешную [сборку `main`](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain+is%3Asuccess), скачайте артефакт (хранится семь дней), распакуйте и запустите `Extron.Studio.exe`. |
| **Из исходников** | Git и [.NET 10 SDK x64](https://dotnet.microsoft.com/download/dotnet/10.0) | Выполните команды ниже. |
| **Свой установщик** | .NET 10 SDK, PowerShell 7 и NSIS 3.13 | По [инструкции установщика](desktop/Installer/README.ru.md). |

### Запуск из исходников

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

### Первые две минуты

1. Нажмите **Ctrl+O** и откройте [`desktop/Samples/Restaurant.studio.json`](desktop/Samples/Restaurant.studio.json). Это проект с большинства картинок: пять страниц, всплывающее окно и 20 связей.
2. Выберите слева **Hall audio**, перетащите кнопку источника в **Design** и посмотрите на направляющие.
3. Перейдите в **Logic** и проследите стрелки от Home.
4. Выберите **Home**, запустите **Try**, нажмите **Video wall**, затем **Choose input**.

<div align="center">
<img src="docs/screenshots/studio-restaurant-screens.png" alt="Четыре экрана примера Restaurant: Home с тремя разделами, видеостена из двух половин, всплывающее окно Choose input и шесть сцен" width="80%" />
</div>

Ресторан вымышленный. Для начала есть проект поменьше — [Boardroom](desktop/Samples/Boardroom.studio.json).

<details>
<summary><b>Горячие клавиши</b></summary>
<br />

| Клавиши | Действие |
| :-- | :-- |
| **1** · **2** · **3** | Design · Logic · Try |
| **V** · **H** · удерживать **Space** | Выбор · рука · временная рука |
| **F** | Нарисовать холст или добавить страницу |
| **B** · **T** · **R** · **S** | Нарисовать кнопку · надпись · фигуру · ползунок |
| **L** | Провести связь в Logic |
| **Alt+A** · **H** · **D** | Выровнять по левому краю · центру · правому краю |
| **Alt+W** · **V** · **S** | Выровнять по верху · середине · низу |
| **Ctrl+Alt+H** · **Ctrl+Alt+V** | Равные промежутки по горизонтали · вертикали |
| **Ctrl+]** · **Ctrl+[** | На шаг вперёд · назад, с **Shift** на передний · задний план |
| **Стрелки** · **Shift+стрелки** | Сдвиг на 1 px · 10 px |
| **Ctrl+A** · **Ctrl+D** · **Delete** | Выделить весь экран · дублировать · удалить |
| **Ctrl+Z** · **Ctrl+Y** | Отменить · повторить |
| **Ctrl+N** · **Ctrl+O** · **Ctrl+S** | Новый холст · открыть · сохранить |
| **Ctrl+Tab** · **Ctrl+Shift+Tab** · **Ctrl+W** | Следующая · предыдущая · закрыть вкладку |
| **Ctrl+K** · **F10** | Найти команду · открыть меню |
| **Ctrl+=** · **Ctrl+-** · **Ctrl+0** · **Ctrl+1** | Увеличить · уменьшить · показать всё · 100 % |
| **Ctrl+\\** · **Ctrl+'** | Только холст · точечная сетка |
| **Ctrl+Alt+0** | Вернуть панели на место |
| **Ctrl+Alt+E** | Экспорт в GDL |
| **Ctrl+,** | Настройки, в том числе тема и русский или английский интерфейс |

</details>

## Документация

| Документ | Что в нём |
| :-- | :-- |
| [Дорожная карта](ROADMAP.md) | Вехи и где сейчас нужна помощь |
| [Что нового](RELEASE_NOTES.md) | Изменения редактора |
| [Совместимость](COMPATIBILITY.md) | Проверенные панели и версии GUI Designer |
| [Блог разработки](docs/blog/README.md) | Как задуман и устроен редактор |
| [Исследование GDL](docs/research/gdl/README.ru.md) | Как изучали формат GUI Designer, эксперимент за экспериментом |
| [Порядок разработки](docs/DEVELOPMENT_ROADMAP.ru.md) | Этапы и критерии приёмки |
| [Текущая задача](docs/CURRENT.md) | Над чем работа идёт сейчас |

## Как помочь

Помочь можно без панели и без кода: проверьте окно при масштабе Windows 100 % и 150 % или откройте экспортированный файл в GUI Designer. Разработчики могут [выбрать модуль](GOVERNANCE.md#modules).

- [Сделайте первый вклад](CONTRIBUTING.md#first-contributions) или возьмите проверку с меткой [no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware).
- [Сообщите об ошибке](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose) или [пришлите результат проверки](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml). Не указывайте серийные номера, имена заказчиков и файлы, которыми нельзя делиться.
- Вопросы и идеи приносите в [Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions). Для всех действует [кодекс поведения](CODE_OF_CONDUCT.md).

<details>
<summary><b>Структура репозитория</b></summary>
<br />

| Путь | Содержимое |
| :-- | :-- |
| [`desktop/`](desktop/) | Редактор WPF: ядро документа, холст, экспорт, окно, MCP-сервер, установщик и тесты |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Независимое чтение и запись GDL |
| [`studio/extron/`](studio/extron/) | Пример Home, адаптер экспорта и JS-эталон модели |
| [`tools/gdl_lab/`](tools/gdl_lab/) | Скрипты исследования GDL |
| [`docs/`](docs/) | Планы, исследования, история задач и авторство |

Проверки перед pull request описаны в [Build and test](CONTRIBUTING.md#build-and-test).

</details>

## Лицензия и авторы

[MIT](LICENSE). Концепция и механика редактора пришли из [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio), созданного PopaSpinka и контрибьюторами; см. [авторов и лицензии сторонних компонентов](docs/UPSTREAM_ATTRIBUTION.md).

Extron GUI Studio — независимый проект, не связанный с Extron и не одобренный ею.
