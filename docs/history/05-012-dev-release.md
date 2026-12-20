# 05-012 · Первый публичный Dev v0.3.0-preview

[Этап 05](../DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги) · Выпустить проверенный Windows x64 установщик в канале Dev, сохранив открытые критерии этапа и Stable.

## 2026-12-20 · Готово к публикации · Dev

- Код сборки `6485621`, Codex, самопроверка. [CI Windows и Linux](https://github.com/Elguajo/Extron-GUI-Studio/actions/runs/50661251144) успешен. Release: 653 PASS без A/B (`build/dev-release-tests.log`), отдельный экспорт 83 PASS, оба GDL по 71 проверке и эталонным хешам (`build/dev-release-ab.log`).
- Штатный установщик NSIS 3.13 и SDK 10.0.405, проверка актуальной .NET 10.0.16 прошла. Пакет 66 388 908 байт, SHA-256 `a45d10c4a01934d4f9bda0dd257e84dac4becab1413c57194bc4b59c82e28a0b`. Компиляция и перенос прошли, очистка временного каталога столкнулась с запущенным для теста процессом; процесс закрыт. Установка `/S` вернула 0, в установленном runtimeconfig обе среды 10.0.16 (`build/dev-release-installer.log`).
- В установленном окне на отдельной копии Audio: X=112 заменён одним вводом на 9, Undo вернул 112; мышью Move до 403,400 и Resize до 402×221, Undo/Redo; Try Home → Audio → Volume → Audio, выход в Design, запуск и выход из Logic; конфликт Press/Release недоступен, два Undo возвращают исходную связь. Сохранение, перезапуск, сверка ID и связей с исходной копией успешны. Исходный sample не изменён. Физический Esc при удержании кнопки не проверен (ввод делает drag целиком), отмена жеста без шага прошла тестом WPF. Остаются смешанные DPI, чистая Windows, GUI Designer A/B и панель.
- Release Notes, README, Roadmap и Download сверены с текущей сборкой и открытыми issues; 26 страниц сайта собрались (`build/dev-release-website.log`). Модель Ollama `qwen3:8b` отсутствует, текст проверен и написан Codex. Новых именных упоминаний нет. Релиз [Dev](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.0-preview), Stable не принят.
