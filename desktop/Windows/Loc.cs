using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;

namespace Extron.Studio.Windows;

// The interface language: English by default, Russian as a translation, as PopkaStudio's i18n.js. Unlike PopkaStudio
// the switch needs no restart: XAML binds every text to Loc's indexer, which notifies when the language changes.
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();
    public static readonly string[] Languages = ["en", "ru"];

    // key → (English, Russian). {0}, {1} are filled by Format.
    private static readonly Dictionary<string, (string En, string Ru)> Texts = new(StringComparer.Ordinal)
    {
        ["DragBar"] = ("Drag to move · Double-click to reset", "Перетащите панель · Двойной щелчок вернёт её на место"),
        ["FoldBar"] = ("Collapse", "Свернуть"),
        ["ExpandBar"] = ("Expand", "Развернуть"),
        ["ResetBars"] = ("Reset panels", "Вернуть панели на место"),
        ["LayersBar"] = ("Pages and layers", "Страницы и слои"),
        ["InspectorBar"] = ("Inspector", "Инспектор"),
        ["ModesBar"] = ("File and modes", "Файл и режимы"),
        ["ZoomBarName"] = ("Zoom", "Масштаб"),
        ["FileMenu"] = ("File", "Файл"),
        ["NewProject"] = ("New project", "Новый проект"),
        ["ChoosePanel"] = ("Choose a panel to create a project", "Выберите панель для нового проекта"),
        ["Recent"] = ("Recent projects", "Недавние проекты"),
        ["NoRecent"] = ("Projects you open or create will appear here.", "Здесь появятся открытые и созданные проекты."),
        ["Samples"] = ("Examples", "Примеры"),
        ["BackProject"] = ("Back to project", "Вернуться в проект"),
        ["SaveProject"] = ("Save", "Сохранить"),
        ["SaveAs"] = ("Save as…", "Сохранить как…"),
        ["SavePrompt"] = ("Save changes to {0}?", "Сохранить изменения в {0}?"),
        ["NewPath"] = ("Choose a new file name. That file already exists.", "Файл уже существует. Выберите новое имя."),
        ["SaveConflict"] = ("The file changed outside Studio. Save your changes as a new file?", "Файл изменён вне Studio. Сохранить ваши правки в новом файле?"),
        ["DraftError"] = ("Could not save the draft. Save a copy.\n{0}", "Не удалось записать черновик. Сохраните копию.\n{0}"),
        ["RecoverFile"] = ("Recover changes to {0} from {1:g}?\nYes restores the draft. No deletes it. Cancel keeps it for later.", "Восстановить изменения в {0} от {1:g}?\n«Да» восстановит черновик. «Нет» удалит его. «Отмена» оставит его на потом."),
        ["StaleFile"] = ("The original changed. Save the recovered version as a copy.", "Оригинал изменился. Восстановленную версию можно сохранить в копию."),
        ["Open"] = ("Open…", "Открыть…"),
        ["OpenTip"] = ("Open a project (Ctrl+O)", "Открыть проект (Ctrl+O)"),
        ["DesignTip"] = ("One screen's layout (1)", "Макет одного экрана (1)"),
        ["LogicTip"] = ("All screens and the links between them (2)", "Все экраны и связи между ними (2)"),
        ["TryTip"] = ("Run the scenario without changing the project (3, Esc to leave)", "Запуск сценария без правки проекта (3, выход — Esc)"),
        ["Try"] = ("▶ Try", "▶ Try"),
        ["Stop"] = ("■ Stop", "■ Stop"),
        ["ZoomOut"] = ("Zoom out", "Уменьшить"),
        ["ZoomIn"] = ("Zoom in", "Увеличить"),
        ["Fit"] = ("Fit", "Вписать"),
        ["ToolsName"] = ("Tools", "Инструменты"),
        ["MoveTip"] = ("Move (V) · Shift+click or a frame selects several · Alt disables snapping", "Выбор (V) · Shift+щелчок или рамка выбирают несколько · Alt отключает привязку"),
        ["HandTip"] = ("Hand — drag to move the view (H, or hold Space)", "Рука — перетаскивание сдвигает вид (H или зажать Space)"),
        ["ButtonToolTip"] = ("Button (B) — click or draw on the canvas", "Кнопка (B) — щелчок или протяжка на холсте"),
        ["LabelToolTip"] = ("Label (T) — click or draw on the canvas", "Надпись (T) — щелчок или протяжка на холсте"),
        ["ShapeToolTip"] = ("Shape (R) — click or draw on the canvas", "Фигура (R) — щелчок или протяжка на холсте"),
        ["SliderToolTip"] = ("Slider (S) — click or draw on the canvas", "Ползунок (S) — щелчок или протяжка на холсте"),
        ["LinkToolTip"] = ("Link (L) — drag from a button to a page or popup", "Связь (L) — протяните от кнопки к странице или popup"),
        ["NewPage"] = ("New page", "Новая страница"),
        ["NewPopup"] = ("New popup", "Новый popup"),
        ["RenameAction"] = ("Rename", "Переименовать"),
        ["DuplicateAction"] = ("Duplicate (Ctrl+D)", "Копировать (Ctrl+D)"),
        ["DeleteAction"] = ("Delete", "Удалить"),
        ["BringForward"] = ("Bring forward", "На слой выше"),
        ["SendBackward"] = ("Send backward", "На слой ниже"),
        ["AlignLeft"] = ("Align left (Alt+A)", "По левому краю (Alt+A)"),
        ["AlignHorizontalCenter"] = ("Align horizontal centers (Alt+H)", "По центру горизонтально (Alt+H)"),
        ["AlignRight"] = ("Align right (Alt+D)", "По правому краю (Alt+D)"),
        ["AlignTop"] = ("Align top (Alt+W)", "По верхнему краю (Alt+W)"),
        ["AlignVerticalCenter"] = ("Align vertical centers (Alt+V)", "По центру вертикально (Alt+V)"),
        ["AlignBottom"] = ("Align bottom (Alt+S)", "По нижнему краю (Alt+S)"),
        ["SpaceHorizontal"] = ("Equal horizontal gaps (Ctrl+Alt+H)", "Равные промежутки по горизонтали (Ctrl+Alt+H)"),
        ["SpaceVertical"] = ("Equal vertical gaps (Ctrl+Alt+V)", "Равные промежутки по вертикали (Ctrl+Alt+V)"),
        ["MakeStartPage"] = ("Make start page", "Сделать стартовой"),
        ["EnableOffline"] = ("Enable Offline Page", "Включить Offline Page"),
        ["DisableOffline"] = ("Disable Offline Page", "Выключить Offline Page"),
        ["ShowPopup"] = ("Show popup", "Показать popup"),
        ["HidePopup"] = ("Hide popup", "Скрыть popup"),
        ["InvalidProperty"] = ("Invalid property", "Недопустимое значение"),
        ["ExportName"] = ("Export", "Экспорт"),
        ["ExportTip"] = ("Save the open project as GDL for GUI Designer", "Сохранить открытый проект как GDL для GUI Designer"),
        ["SettingsTip"] = ("Settings (Ctrl+,)", "Настройки (Ctrl+,)"),
        ["SettingsTitle"] = ("Settings", "Настройки"),
        ["GeneralTab"] = ("General", "Общие"),
        ["CanvasTab"] = ("Canvas", "Холст"),
        ["AppIconTab"] = ("App icon", "Иконка приложения"),
        ["AppIconTip"] = ("Choose how Studio appears in the title bar and taskbar.", "Выберите вид Studio в заголовке окна и на панели задач."),
        ["Close"] = ("Close (Esc)", "Закрыть (Esc)"),
        ["LanguageTip"] = ("The interface language. It changes at once; projects stay as they are.", "Язык интерфейса. Меняется сразу, проекты не затрагивает."),
        ["Add"] = ("ADD", "ДОБАВИТЬ"),
        ["Panel"] = ("PANEL", "ПАНЕЛЬ"),
        ["Screens"] = ("Screens", "Экраны"),
        ["ScreensTip"] = ("Add a page or popup", "Добавить страницу или popup"),
        ["Controls"] = ("Controls", "Контролы"),
        ["ControlsTip"] = ("Add buttons, labels, shapes and sliders", "Добавить кнопку, надпись, фигуру или ползунок"),
        ["Resources"] = ("Resources", "Ресурсы"),
        ["ResourcesTip"] = ("Project images: stage 06", "Изображения проекта: этап 06"),
        ["PanelTip"] = ("Panel {0} × {1}: start page and Offline Page", "Панель {0} × {1}: стартовая страница и Offline Page"),
        ["ScreensHead"] = ("SCREENS", "ЭКРАНЫ"),
        ["New"] = ("+ New", "+ Новый"),
        ["NewTip"] = ("Add a page or popup", "Добавить страницу или popup"),
        ["LayersHead"] = ("LAYERS · ", "СЛОИ · "),
        ["Split"] = ("Screens and layers", "Экраны и слои"),
        ["PanelHead"] = ("Panel", "Панель"),
        ["PanelButtonTip"] = ("{0} · {1} × {2}. Start page and Offline Page", "{0} · {1} × {2}. Стартовая страница и Offline Page"),
        ["PositionHead"] = ("Position", "Положение"),
        ["SpacingHead"] = ("Gaps", "Промежутки"),
        ["GapXKey"] = ("Across", "По гориз."),
        ["GapYKey"] = ("Down", "По верт."),
        ["LayoutHead"] = ("Layout", "Размеры"),
        ["AppearanceHead"] = ("Appearance", "Вид"),
        ["FillHead"] = ("Fill", "Заливка"),
        ["StrokeHead"] = ("Stroke", "Обводка"),
        ["StatesHead"] = ("States", "Состояния"),
        ["TextHead"] = ("Text", "Текст"),
        ["ColorsHead"] = ("Colors", "Цвета"),
        ["IdsHead"] = ("IDs", "Идентификаторы"),
        ["CodeHead"] = ("Studio JSON", "Studio JSON"),
        ["CopyCodeTip"] = ("Copy the record", "Скопировать запись"),
        ["Copied"] = ("Copied: {0}", "Скопировано: {0}"),
        ["CopyFailed"] = ("The clipboard is busy. Try again.", "Буфер обмена занят. Попробуйте ещё раз."),
        ["ShapeKey"] = ("Shape", "Форма"),
        ["RadiusKey"] = ("Radius", "Радиус"),
        ["WeightKey"] = ("Weight", "Стиль"),
        ["ThicknessKey"] = ("Weight", "Толщина"),
        ["FontKey"] = ("Font", "Шрифт"),
        ["SizeKey"] = ("Size", "Кегль"),
        ["AlignKey"] = ("Align", "Выравн."),
        ["OrientationKey"] = ("Direction", "Направление"),
        ["LevelKey"] = ("Level", "Уровень"),
        ["TrackKey"] = ("Track", "Дорожка"),
        ["ThumbKey"] = ("Thumb", "Бегунок"),
        ["Bold"] = ("Bold", "Жирный"),
        ["Regular"] = ("Regular", "Обычный"),
        ["StateFillTip"] = ("{0}: fill", "{0}: заливка"),
        ["StateTextTip"] = ("{0}: text color", "{0}: цвет текста"),
        ["ReadOnlyTip"] = ("Editing in the inspector: stage 05", "Правка в инспекторе: этап 05"),
        ["SelectedLayers"] = ("{0} layers selected", "Выбрано слоёв: {0}"),
        ["Kind.button"] = ("Button", "Кнопка"),
        ["Kind.label"] = ("Label", "Надпись"),
        ["Kind.shape"] = ("Shape", "Фигура"),
        ["Kind.slider"] = ("Slider", "Ползунок"),
        ["BehaviorHead"] = ("Behavior", "Поведение"),
        ["OpenedByHead"] = ("Links here", "Связи сюда"),
        ["SelectsSource"] = ("A click selects that button.", "Щелчок выбирает эту кнопку."),
        ["StartOpensFirst"] = ("The start page: the panel shows it first.", "Стартовая страница: панель показывает её первой."),
        ["NothingOpens"] = ("No links lead here yet. Links are drawn in Logic.", "Сюда пока не ведёт ни одна связь. Связи проводятся в Logic."),
        ["Screen.Page"] = ("Page", "Страница"),
        ["Screen.Popup"] = ("Popup", "Popup"),
        ["Screen.Offline"] = ("Offline Page", "Offline Page"),
        ["StartPageNote"] = ("start page", "стартовая"),
        ["BackgroundHead"] = ("Background", "Фон"),
        ["DefaultBackgroundTip"] = ("Not set: white, as a new page in GUI Designer", "Не задан: белый, как у новой страницы GUI Designer"),
        ["ProjectHead"] = ("Project", "Проект"),
        ["ModelKey"] = ("Model", "Модель"),
        ["StartKey"] = ("Start", "Старт"),
        ["PagesKey"] = ("Pages", "Страниц"),
        ["PopupsKey"] = ("Popups", "Popup"),
        ["On"] = ("On", "Вкл."),
        ["Off"] = ("Off", "Выкл."),
        ["NoActions"] = ("No actions. Links are drawn in Logic.", "Нет действий. Связи проводятся в Logic."),
        ["OpensLogic"] = ("A click opens Logic with this button.", "Щелчок открывает Logic с этой кнопкой."),
        ["Show"] = ("show {0}", "показать {0}"),
        ["Hide"] = ("hide {0}", "скрыть {0}"),
        ["TryStatus"] = ("Try · {0} · Esc to leave", "Try · {0} · Esc — выход"),
        ["Filter"] = ("Studio project (*.json)|*.json", "Проект Studio (*.json)|*.json"),
        ["Language"] = ("Language", "Язык"),
        ["DottedGrid"] = ("Dotted grid", "Точечная сетка"),
        ["DottedGridTip"] = ("Dots on the field around the screens", "Точки на поле вокруг экранов"),
        ["HoverOutline"] = ("Outline on hover", "Рамка при наведении"),
        ["HoverOutlineTip"] = ("A thin frame round the layer under the mouse", "Тонкая рамка вокруг слоя под мышью"),
        ["ReopenLast"] = ("Open the last project", "Открывать последний проект"),
        ["ReopenLastTip"] = ("At startup, skip the start screen", "При запуске пропускать стартовый экран"),
        // The export window
        ["ExportTitle"] = ("Extron GUI Studio   /   Export", "Extron GUI Studio   /   Экспорт"),
        ["ExportHead"] = ("Export the project", "Экспорт проекта"),
        ["ExportLead"] = ("Studio writes the GDL itself, without GUI Designer or ExporterKit. It exports the project open in the editor.", "Studio записывает GDL само, без GUI Designer и ExporterKit. Экспортируется проект, открытый в редакторе."),
        ["SourceLabel"] = ("Studio project (.json) or EXUI/5 package", "Документ Studio (.json) или пакет EXUI/5"),
        ["Browse"] = ("Browse…", "Обзор…"),
        ["RegistryLabel"] = ("Donor registry for GDL (donors.json)", "Реестр доноров для GDL (donors.json)"),
        ["SaveExui"] = ("Save EXUI…", "Сохранить EXUI…"),
        ["ExportGdl"] = ("Export GDL…", "Экспорт GDL…"),
        ["RegistryFilter"] = ("Donor registry|donors.json|JSON|*.json", "Реестр доноров|donors.json|JSON|*.json"),
        ["PickSource"] = ("Choose an existing Studio or EXUI file.", "Выберите существующий файл Studio или EXUI."),
        ["PickRegistry"] = ("Choose a local donors.json registry.", "Выберите локальный реестр donors.json."),
        ["NewName"] = ("Choose a new file name", "Выберите новое имя файла"),
        ["Exporting"] = ("Exporting and checking…", "Выполняется экспорт и проверка…"),
        ["ExportFailed"] = ("Export failed. {0}", "Ошибка экспорта. {0}"),
        ["ExuiSaved"] = ("The EXUI/5 package is checked and saved.\n{0}", "Пакет EXUI/5 проверен и сохранён.\n{0}"),
        ["GdlSaved"] = ("{0} · Checks passed: {1}\n{2}\nOpen a copy in GUI Designer for Verify and Save and Build.", "{0} · Пройдено проверок: {1}\n{2}\nОткройте копию в GUI Designer для Verify и Save and Build."),
        ["WaitExport"] = ("Wait for the export to finish before closing the window.", "Дождитесь завершения экспорта перед закрытием окна."),
        ["KitHead"] = ("Comparison through ExporterKit", "Сравнение через ExporterKit"),
        ["KitNote"] = ("The previous export path, kept for comparison and regression checks until stage 09. It exports the chosen file, not the open project.", "Прежний путь экспорта, сохранён для сравнения и проверки регрессий до этапа 09. Экспортирует выбранный файл, а не открытый проект."),
        ["KitMissingNote"] = ("Unavailable: ExporterKit 0.8.8 is not found. The export above does not need it.", "Недоступно: ExporterKit 0.8.8 не найден. Экспорту выше он не нужен."),
        ["KitGdl"] = ("GDL via ExporterKit…", "GDL через ExporterKit…"),
        ["NativeNoDocument"] = ("No project is open.", "Проект не открыт."),
        ["NativeReady"] = ("Page {0} · controls: {1} · TLP Pro 1025M. Give a new file name to export.", "Страница {0} · контролов: {1} · TLP Pro 1025M. Для экспорта укажите новое имя файла."),
        ["NativeRefused"] = ("Export stopped, nothing was written. {0}", "Экспорт остановлен, ничего не записано. {0}"),
        ["NativeSaved"] = ("GDL written and read back: {0} controls.\n{1}\nProject {2}. Open it in GUI Designer for Verify and Save and Build.", "GDL записан и прочитан обратно, контролов: {0}.\n{1}\nПроект {2}. Откройте его в GUI Designer для Verify и Save and Build."),
        ["Refuse.Interactive"] = ("The project is in the Studio/2 format: screens, popups and links. Independent export writes one Studio/1 page without links for now, otherwise the links would be lost. Support comes in stage 06.", "Проект в формате Studio/2: экраны, popup и связи. Независимый экспорт пока записывает одну страницу Studio/1 без связей, иначе связи потерялись бы. Поддержка — этап 06."),
        ["Refuse.Profile"] = ("Only TLP Pro 1025M is supported for now; this project is for {0}.", "Пока поддерживается только TLP Pro 1025M, а проект сделан для {0}."),
        ["Refuse.Empty"] = ("The page has no controls. Add at least one.", "На странице нет ни одного контрола. Добавьте хотя бы один."),
        ["Refuse.Kind"] = ("{0}: the control type {1} cannot be exported yet. Supported: rectangle, label, button and slider.", "{0}: тип контрола {1} пока не экспортируется. Поддерживаются прямоугольник, надпись, кнопка и ползунок."),
        ["Refuse.Lost"] = ("{0}: {1} would not reach the GDL, so the export stopped instead of dropping it.", "{0}: {1} не попадёт в GDL, поэтому экспорт остановлен, а не выполнен с потерей."),
        ["Refuse.Fixed"] = ("{0}: {1} is {2}, but the export can write only {3} for now.", "{0}: {1} — {2}, а экспорт пока умеет записать только {3}."),
        ["Refuse.Bold"] = ("{0}: bold text cannot be written to the GDL yet. It is not dropped silently, so the export stops.", "{0}: жирный шрифт пока не переносится в GDL. Молча терять его нельзя, поэтому экспорт остановлен."),
        ["Refuse.ObjectIdTwice"] = ("{0}: Object ID {1} is used by another object.", "{0}: Object ID {1} уже занят другим объектом."),
        ["Refuse.ControlIdTwice"] = ("{0}: Control ID {1} is used by another control.", "{0}: Control ID {1} уже занят другим контролом."),
        ["Refuse.NoControlId"] = ("{0}: a button or slider needs a Control ID, otherwise the processor cannot address it.", "{0}: кнопке и ползунку нужен Control ID, иначе процессор не сможет к ним обратиться."),
        ["Refuse.BadId"] = ("{0}: {1} must be a positive whole number.", "{0}: {1} должен быть целым положительным числом."),
        ["Refuse.BadRect"] = ("{0}: position and size must be four whole numbers.", "{0}: положение и размер должны быть четырьмя целыми числами."),
        ["Refuse.Outside"] = ("{0}: [{1}] goes beyond the 1280 × 800 page.", "{0}: [{1}] выходит за пределы страницы 1280 × 800."),
        ["Refuse.Invalid"] = ("The page data does not fit GDL: {0}", "Данные страницы не подходят для GDL: {0}"),
        ["Refuse.NotGdl"] = ("Choose a file name ending in .gdl.", "Выберите имя файла с расширением .gdl."),
        ["Refuse.Exists"] = ("The file already exists and is left unchanged. Choose a new name.\n{0}", "Файл уже существует и не изменён. Выберите новое имя.\n{0}"),
        ["Prop.textAlign"] = ("text alignment", "выравнивание текста"),
        ["Prop.font.family"] = ("font", "шрифт"),
        ["Prop.native.shape"] = ("shape", "форма"),
        ["Prop.native.strokeColor"] = ("outline colour", "цвет обводки"),
        ["Prop.native.thickness"] = ("outline width", "толщина обводки"),
        ["Prop.orientation"] = ("orientation", "ориентация"),
        ["Prop.native.thumbType"] = ("thumb shape", "форма бегунка"),
    };

    private string language = "en";

    public string Language
    {
        get => language;
        set
        {
            string next = Languages.Contains(value) ? value : "en";
            if (next == language) return;
            language = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        }
    }

    public string this[string key] => Texts.TryGetValue(key, out var text) ? (language == "ru" ? text.Ru : text.En) : key;

    public static string T(string key) => Instance[key];
    public static string Format(string key, params object[] args) => string.Format(Instance[key], args);
    public static IEnumerable<string> Keys => Texts.Keys;
    public static bool Complete(string key) => Texts.TryGetValue(key, out var t) && t.En.Length > 0 && t.Ru.Length > 0;

    public event PropertyChangedEventHandler? PropertyChanged;
}

// {local:T Open}: the text of the key in the current language, updated when it changes.
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
