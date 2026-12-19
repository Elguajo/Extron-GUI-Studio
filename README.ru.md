# Extron GUI Studio

[Сайт проекта](https://elguajo.github.io/Extron-GUI-Studio/) · [Визуальная страница 0.3](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/)

[English](README.md) · [Дорожная карта](ROADMAP.md) · [Что нового](RELEASE_NOTES.md) · [Блог разработки](docs/blog/README.md) · [Сообщество](COMMUNITY.md) · [Как помочь](CONTRIBUTING.md) · [Задачи](https://github.com/Elguajo/Extron-GUI-Studio/issues)

Независимый редактор интерфейсов Extron TouchLink Pro для дизайнеров и AV-интеграторов. В **Design** можно изучить макет, в **Logic** — связи кнопок, в **Try** — проверить переходы без оборудования.

![Экран Home в Design со слоями и свойствами выбранной кнопки Mute](docs/screenshots/studio-design.png)

**Предварительная сборка · [Этап 04](docs/DEVELOPMENT_ROADMAP.ru.md#следующие-этапы)**. Правка свойств и создание связей ещё в планах. Экспорт Home для TLP Pro 1025M прошёл автоматическую сверку. Ручная [приёмка в GUI Designer](docs/history/01-001-home-ab.md) остаётся открытой. Пилот на 1035M запланирован.

## Запуск редактора

Сайт описывает разрабатываемый снимок 0.3. Обновлённый исходный код редактора и сборка Community ожидают публикации. Проверяйте [доступность загрузок](https://elguajo.github.io/Extron-GUI-Studio/download/) перед запуском команд.

После успешного запуска [Community в GitHub Actions](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml) на ветке `main` тестовая сборка доступна семь дней. Войдите в GitHub, скачайте архив из раздела Artifacts, распакуйте его целиком и запустите `Extron.Studio.exe`. Требуется .NET 10 Desktop Runtime x64.

Для сборки из исходников на Windows x64 нужны Git и .NET 10 SDK x64. В PowerShell выполните следующие команды.

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Community
```

Выберите Mute на Home. Перейдите в Logic и найдите Control ID 8101. Запустите Try и нажмите Esc. Откроется Logic с той же выбранной кнопкой.

Через Ctrl+O откройте [Audio.studio.json](desktop/Samples/Audio.studio.json). В Try нажмите «Аудио», затем «Громкость». Всплывающее окно закроется при отпускании кнопки «Закрыть».

В Community экспорт отключён. Для [полной сборки и сверки A/B](desktop/README.ru.md#сборка-и-проверка) нужен отдельный ExporterKit.

[Текущая задача](docs/CURRENT.md) · [Порядок разработки и приёмка](docs/DEVELOPMENT_ROADMAP.ru.md) · [Справочник Extron](docs/reference/README.ru.md) · [Направления работы](GOVERNANCE.md#modules)

## Структура репозитория

| Путь | Содержимое |
| --- | --- |
| [`desktop/`](desktop/) | Редактор WPF для Windows: ядро документа, экспорт, окно и тесты. |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Независимое чтение и запись GDL. |
| [`studio/extron/`](studio/extron/) | Адаптер экспорта, пример Home и JS-эталон модели для сверки A/B. |
| [`tools/gdl_lab/`](tools/gdl_lab/) | Скрипты исследования GDL. |
| [`docs/`](docs/) | Дорожная карта, планы, история задач и авторство исходного проекта. |

Как сообщить об ошибке или описать проверки для pull request, указано в [руководстве для контрибьюторов](CONTRIBUTING.md).

## Лицензия и авторство

Код распространяется по [лицензии MIT](LICENSE). Основа Extron GUI Studio — [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio), созданный PopaSpinka и контрибьюторами. [Авторы и лицензии сторонних компонентов](docs/UPSTREAM_ATTRIBUTION.md)
