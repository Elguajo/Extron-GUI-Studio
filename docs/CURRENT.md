# Этап 04 · [04-003](history/04-003-home-canvas.md) · Home на холсте WPF

[Этап 04](DEVELOPMENT_ROADMAP.ru.md#следующие-этапы) · [Визуальный эталон PopkaStudio](EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#визуальный-эталон-popkastudio) · [Режимы](DEVELOPMENT_ROADMAP.ru.md#концепция-продукта)

**Результат.** Первая сборка редактора, которую пользователь запускает сам: окно WPF открывает Home и рисует его на холсте SkiaSharp 1280 × 800 в стиле PopkaStudio. Объект выбирается щелчком, выбор сохраняется при переходе Design ↔ Logic, Try запускается из обоих режимов и возвращает в исходный.

**Проверка.** Пример: открыть `Samples/Home.json` → видны надпись, прямоугольник, Mute и Volume на своих местах; щелчок по Mute → Mute выбран; Design → Logic → Mute по-прежнему выбран. Автотест и ручной запуск `build/Studio/Extron.Studio.exe`. Полный прогон и A/B без регрессий.

**Уже проверено.** 18.12.2026 · окно редактора работает: холст Home, выбор, Design ↔ Logic с выбором, стрелки, Try из обоих режимов с возвратом; 159 PASS, A/B совпали с эталонами, ручной прогон на Home и Audio [в истории](history/04-003-home-canvas.md). Этап 03 закрыт 18.12.2026 · [03-004](history/03-004-home-without-boards.md): сценарий ESP32 удалён, эталон PopkaStudio — клон `D:\DEV\PopkaStudio` на коммите 6b369e8, 141 PASS, A/B совпали с эталонами. Приёмка [01-001](history/01-001-home-ab.md) в GUI Designer остаётся открытой, её можно провести уже сейчас через окно экспорта.

**Экспорт.** 19.12.2026 · [05-001](history/05-001-native-export-button.md): кнопка Export записывает GDL без ExporterKit и GUI Designer для одной страницы TLP Pro 1025M с любым числом и порядком shape, label, button, slider. Неподдерживаемые данные дают понятный отказ без файла, путь через ExporterKit остался в окне для сравнения. 258 PASS без комплекта, 269 PASS и прежние хеши A/B с комплектом. Пять раскладок прошли в GUI Designer Verify 0/0 и Save and Build. Следующий шаг экспорта — этап 06 по решению пользователя.

**Дальше.** Сравнить окно рядом с PopkaStudio при масштабе Windows 100% и 150% (панели, отступы, текст) и закрыть 04-003. Причина: это последний открытый пункт [визуального эталона](EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#визуальный-эталон-popkastudio) для холста. Пользователь уже может запускать `build\Studio\Extron.Studio.exe`.
