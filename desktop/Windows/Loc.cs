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
        ["MoveTip"] = ("Move — select controls (V)", "Выбор — щелчок выбирает контрол (V)"),
        ["HandTip"] = ("Hand — drag to move the view (H, or hold Space)", "Рука — перетаскивание сдвигает вид (H или зажать Space)"),
        ["ButtonToolTip"] = ("Button (B): stage 05", "Кнопка (B): этап 05"),
        ["LabelToolTip"] = ("Label (T): stage 05", "Надпись (T): этап 05"),
        ["ShapeToolTip"] = ("Shape (R): stage 05", "Фигура (R): этап 05"),
        ["SliderToolTip"] = ("Slider: stage 05", "Ползунок: этап 05"),
        ["LinkToolTip"] = ("Link (L) — from a button to a page or popup: next in stage 04", "Связь (L) — от кнопки к странице или popup: следующий шаг этапа 04"),
        ["ExportName"] = ("Export", "Экспорт"),
#if COMMUNITY
        ["ExportTip"] = ("Export requires a build with ExporterKit", "Для экспорта нужна сборка с ExporterKit"),
#else
        ["ExportTip"] = ("Save the project as EXUI/5 or GDL", "Сохранить проект как EXUI/5 или GDL"),
#endif
        ["SettingsTip"] = ("Settings (Ctrl+,)", "Настройки (Ctrl+,)"),
        ["SettingsTitle"] = ("Settings", "Настройки"),
        ["GeneralTab"] = ("General", "Общие"),
        ["CanvasTab"] = ("Canvas", "Холст"),
        ["Close"] = ("Close (Esc)", "Закрыть (Esc)"),
        ["LanguageTip"] = ("The interface language. It changes at once; projects stay as they are.", "Язык интерфейса. Меняется сразу, проекты не затрагивает."),
        ["Add"] = ("ADD", "ДОБАВИТЬ"),
        ["Panel"] = ("PANEL", "ПАНЕЛЬ"),
        ["Screens"] = ("Screens", "Экраны"),
        ["ScreensTip"] = ("Pages and popups: stage 05", "Страницы и popup: этап 05"),
        ["Controls"] = ("Controls", "Контролы"),
        ["ControlsTip"] = ("Buttons, labels, shapes and sliders: stage 05", "Кнопки, надписи, фигуры и ползунки: этап 05"),
        ["Resources"] = ("Resources", "Ресурсы"),
        ["ResourcesTip"] = ("Project images: stage 06", "Изображения проекта: этап 06"),
        ["PanelTip"] = ("Panel {0} × {1}: profile, start page, Offline Page — stage 05", "Панель {0} × {1}: профиль, стартовая страница, Offline Page — этап 05"),
        ["ScreensHead"] = ("SCREENS", "ЭКРАНЫ"),
        ["New"] = ("+ New", "+ Новый"),
        ["NewTip"] = ("A new page: stage 05", "Новая страница: этап 05"),
        ["LayersHead"] = ("LAYERS · ", "СЛОИ · "),
        ["Split"] = ("Screens and layers", "Экраны и слои"),
        ["PanelHead"] = ("Panel", "Панель"),
        ["PanelButtonTip"] = ("{0} · {1} × {2}. Choosing the panel: stage 05; the processor: stage 10", "{0} · {1} × {2}. Выбор панели: этап 05, процессор: этап 10"),
        ["PositionHead"] = ("Position", "Положение"),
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
        ["ReopenLastTip"] = ("At start, instead of the Home sample", "При запуске вместо примера Home"),
        // The export window
        ["ExportTitle"] = ("Extron GUI Studio   /   Export", "Extron GUI Studio   /   Экспорт"),
        ["ExportHead"] = ("Export the project", "Экспорт проекта"),
        ["ExportLead"] = ("EXUI/5 can be saved without GUI Designer. GDL needs a prepared donor.", "EXUI/5 можно сохранить без GUI Designer. Для GDL нужен подготовленный донор."),
        ["SourceLabel"] = ("Studio project (.json) or EXUI/5 package", "Документ Studio (.json) или пакет EXUI/5"),
        ["Browse"] = ("Browse…", "Обзор…"),
        ["RegistryLabel"] = ("Donor registry for GDL (donors.json)", "Реестр доноров для GDL (donors.json)"),
        ["SaveExui"] = ("Save EXUI…", "Сохранить EXUI…"),
        ["ExportGdl"] = ("Export GDL…", "Экспорт GDL…"),
        ["ExportReady"] = ("The Home sample for TLP Pro 1025M is chosen. Give a new file name to export.", "Выбран пример Home для TLP Pro 1025M. Для экспорта укажите новое имя файла."),
        ["RegistryFilter"] = ("Donor registry|donors.json|JSON|*.json", "Реестр доноров|donors.json|JSON|*.json"),
        ["PickSource"] = ("Choose an existing Studio or EXUI file.", "Выберите существующий файл Studio или EXUI."),
        ["PickRegistry"] = ("Choose a local donors.json registry.", "Выберите локальный реестр donors.json."),
        ["NewName"] = ("Choose a new file name", "Выберите новое имя файла"),
        ["Exporting"] = ("Exporting and checking…", "Выполняется экспорт и проверка…"),
        ["ExportFailed"] = ("Export failed. {0}", "Ошибка экспорта. {0}"),
        ["ExuiSaved"] = ("The EXUI/5 package is checked and saved.\n{0}", "Пакет EXUI/5 проверен и сохранён.\n{0}"),
        ["GdlSaved"] = ("{0} · Checks passed: {1}\n{2}\nOpen a copy in GUI Designer for Verify and Save and Build.", "{0} · Пройдено проверок: {1}\n{2}\nОткройте копию в GUI Designer для Verify и Save and Build."),
        ["WaitExport"] = ("Wait for the export to finish before closing the window.", "Дождитесь завершения экспорта перед закрытием окна."),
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
