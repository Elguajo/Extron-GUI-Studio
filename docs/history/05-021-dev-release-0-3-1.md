# 05-021 · Dev v0.3.1-preview

[Этап 05](../DEVELOPMENT_ROADMAP.ru.md#этап-05-шаги) · Опубликовать накопленные изменения на GitHub и сайте и выпустить Windows x64 установщик в канале Dev. Критерии этапа и Stable остаются открытыми. Предыдущий выпуск: [05-012](05-012-dev-release.md).

## 2026-12-22 · Готово · Dev опубликован

- Опубликован [GitHub pre-release v0.3.1-preview](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.1-preview) с тегом на `5b8fb1f`. Код приложения тот же, что в `8edb9fd`, релизный коммит меняет документацию, сайт и версию установщика. Скачанный с GitHub установщик совпал по SHA-256.
- [Website CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/runs/51085103211) прошёл. Главная, Download, Features, Roadmap и Release Notes отвечают 200, Download ведёт на новую версию. [CI Windows и Linux](https://github.com/Elguajo/Extron-GUI-Studio/actions/runs/51085102984) релизного коммита прошёл.

## 2026-12-22 · Выпуск подготовлен

- По поручению владельца в `main` отправлены 15 коммитов после `950e061` до `8edb9fd`: [выравнивание и промежутки](05-010-group-selection.md), [панель расстановки](05-014-tools-panel.md), [связи](05-017-links.md), [диалоги](05-018-app-dialogs.md), модель [строки состояния](05-016-status-bar.md) без окна, дизайн-системы сайта и приложения.
- Проверено на `8edb9fd` (Claude Code, самопроверка): 863 PASS, 0 SKIP (core 409, window 371, export 83), оба хеша A/B совпали, библиотека GDL 61, эталон JS, инструменты Python и проверка .NET прошли (`build/release-031-*.log`). [CI Windows и Linux](https://github.com/Elguajo/Extron-GUI-Studio/actions/runs/51084278240) успешен.
- Установщик: SDK 10.0.405, NSIS 3.13, .NET 10.0.16 актуальна. 66 401 243 байта, SHA-256 `ab6aeeedea9d54c385f0862f8afec649cef41bc06fcccb1032de98e1081dd3b7`. Пакет распакован, Studio из него запустилась на собственной среде, открыла копию Audio и закрылась, файл не изменён. Установка поверх 0.3.0 не запускалась. Скрипт NSIS после 0.3.0 не менялся.
- Сайт: 27 страниц, внутренние ссылки и якоря целы, Features, Download и Release Notes просмотрены локально. Снимок панели расстановки сделан из этой сборки на копии Boardroom. Модель Ollama `qwen3:8b` отсутствует, тексты написал и сверил с коммитами Claude Code.
- Не проверено: новые функции мышью в пакете этого установщика, масштаб Windows 150 %, смешанные DPI, чистая Windows, GUI Designer A/B и физическая панель.
