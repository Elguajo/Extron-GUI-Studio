# Экспорт из WPF · 02-003

[Этап 02](../docs/DEVELOPMENT_ROADMAP.ru.md#этап-02-аудит-ядра-и-модель-документа) · 15.12.2026

Окно экспорта [Extron.Studio.exe](../build/Studio/Extron.Studio.exe) доступно после публикации. Запускайте из каталога сборки с установленным Windows Desktop Runtime 10 x64. Это отдельное окно для проверки экспорта. Холст и редактор свойств пока не подключены.

1. Выберите пример Home, одностраничный JSON Studio или пакет EXUI/5.
2. Для JSON можно сохранить EXUI без донора. Для GDL укажите подготовленный реестр donors.json. Окно ищет его в соседнем figma-extron-exporter/samples или использует EXTRON_STUDIO_DONORS.
3. Выберите новое имя. При успешной конвертации рядом с GDL появится отчёт .gdl.report.json. Существующие файлы не заменяются.

## Проверка поведения 02-005

16.12.2026 · [Этап 02](../docs/DEVELOPMENT_ROADMAP.ru.md#этап-02-аудит-ядра-и-модель-документа). В [тесте C#](Tests/BehaviorTests.cs) используется [Audio.studio.json](Samples/Audio.studio.json). Это пример навигации в ядре. В окне экспорта проекты extron-studio/2 отклоняются до записи, чтобы избежать потери страниц и поведения.

Команды раздела «Сборка и проверка» дали 29 успешных проверок, включая 16 новых. Проверены переход Home → Audio по press, показ Volume и закрытие по release, порядок действий, изоляция сеансов, переименование, перемещение, повторное открытие, дубли ключей, удаление целей, исправление связей и отказ от неполного экспорта. Одностраничные A/B снова прошли по 71 проверке и совпали с эталонами по SHA-256. Сборка Release опубликована локально. Взаимодействие мышью, реальный GCP и GUI Designer в этом прогоне не проверялись.

## История правок 03-001

17.12.2026 · [Этап 03, пункт 1](../docs/DEVELOPMENT_ROADMAP.ru.md#этап-03-адаптация-ядра-popkastudio). [EditHistory](Core/EditHistory.cs) отменяет и повторяет правки `StudioDocument` по образцу PopkaStudio: шаг — весь документ до правки, правки с одним ключом в пределах 1,5 с и перетаскивание между `BeginGesture` и `EndGesture` дают один шаг, хранится 200 шагов. Отклонённая правка и правка без изменений шага не добавляют. `DeleteLayer` удаляет слой вместе с его стрелками. Новая страница и копия слоя не получают ключ, на который ссылается связь с потерянным концом. [Тест](Tests/HistoryTests.cs) проверяет удаление и отмену Volume и Mute, перетаскивание, ввод текста, стрелки, Try и предел истории.

Команды раздела «Сборка и проверка» дали 117 успешных проверок, из них 28 новых. Оба GDL совпали с эталонами SHA-256.

## Модель документа 02-006

17.12.2026 · [Этап 02](../docs/DEVELOPMENT_ROADMAP.ru.md#этап-02-аудит-ядра-и-модель-документа). Документ extron-studio/2 хранит поля `profile`, `name`, `startPage`, `offline`, `pages`, `popups`, `resources`, `links` в этом порядке. Размер панели задаёт профиль: 1025M 1280 × 800, 300M Portrait 320 × 480. Offline Page — отдельный экран «Offline Page» с флагом `enabled`. Кнопка имеет состояния normal, feedback и pressed. Состояние может ссылаться на ресурс `{key, file, resourceName}` полем `image` и на будущий стиль полем `style`. Правила лежат в [StudioRules](Core/StudioRules.cs), документ с нарушением не создаётся ни при чтении, ни при правке. [Тест](Tests/DocumentModelTests.cs) проверяет пустой 1025M, новую страницу, смену стартовой, Offline Page и Home с ресурсом после повторного чтения.

Команды раздела «Сборка и проверка» дали 89 успешных проверок, из них 24 новых. Оба GDL совпали с эталонами SHA-256. Экспорт extron-studio/2 по-прежнему закрыт.

## Устройство одностраничного экспорта

[StudioDocument](Core/StudioDocument.cs) принимает исходный Home и оболочку extron-studio/1 с полем document. Данные хранятся в JSON, полную проверку контролов выполняет адаптер при экспорте. Для JSON поддержана одна страница без внешних ресурсов, shape, label, button и slider. [StudioExporter](Export/StudioExporter.cs) принимает документ в памяти либо готовый EXUI. [WPF](Windows/ExportWindow.xaml.cs) запускает конвертацию вне потока интерфейса.

Библиотека Extron.Adapter из комплекта 0.8.8 вызывается напрямую. WPF и формирование EXUI работают в x64. Для GDL адаптер запускает отдельный Windows PowerShell 5.1 x86 с ExtronAdapterHost.ps1. Установленная сборка GUI Designer.exe 1.28.0.7 имеет флаг Requires32Bit. Хост загружает её для записи. Figma, Node.js, Python и Extron.Cli.exe для работы окна не требуются. Комплект для сборки берётся локально. Библиотеки GUI Designer и доноры в сборку не копируются.

## Сборка и проверка

В PowerShell из корня с .NET 10 SDK x64. На рабочей машине SDK доступен в соседнем проекте. Для другого расположения библиотек задайте переменную ExporterKit с каталогом Extron.Adapter.dll и подкаталогами host, licenses и compatibility.

~~~powershell
$dotnet = '..\figma-extron-exporter\.tools\dotnet\dotnet.exe'
& $dotnet publish desktop/Windows -c Release -o build/Studio
node studio/extron/prepare.mjs studio/extron/home.json | Set-Content build/Home-reference.json -Encoding utf8
& $dotnet run -c Release --project desktop/Tests -- ../figma-extron-exporter/samples/donors.json build/Home-reference.json
~~~

Node нужен только для сравнения с JS-эталоном. Без аргументов тесты пропускают сравнение и генерацию GDL.

**Результаты 15.12.2026.** 13 проверок прошли. Подтверждены x64 процесса тестов и AMD64 опубликованного EXE, загрузка XAML, повторное чтение Home, равенство manifest и screen с JS, отказ для неизвестной версии, дубликата ID и занятых путей. Home A из документа и B через EXUI прошли по 71 проверке, оба SHA-256 совпали с [эталонами](../studio/extron/README.ru.md). Диалоги вручную не проверялись. Приёмка в GUI Designer остаётся в [01-001](../docs/history/01-001-home-ab.md).
