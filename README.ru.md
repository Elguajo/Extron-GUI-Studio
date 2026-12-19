<div align="center">

<h1>Extron GUI Studio</h1>

<h4>Макет панели TouchLink Pro, её логика и проверка нажатий без оборудования.</h4>

<p>
  Независимый редактор для Windows. Для дизайнеров и AV-интеграторов, которые создают интерфейсы Extron TouchLink Pro.
</p>

[![Сборка](https://img.shields.io/github/actions/workflow/status/Elguajo/Extron-GUI-Studio/community.yml?branch=main&style=flat&logo=github&label=Build&color=3B82F6)](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain)
[![Этап](https://img.shields.io/badge/stage-04%20·%20preview-3B82F6?style=flat)](ROADMAP.md)
[![Платформа](https://img.shields.io/badge/Windows%20x64-.NET%2010-0B1A33?style=flat&logo=dotnet&logoColor=white)](#установка)
[![Лицензия](https://img.shields.io/badge/license-MIT-0B1A33?style=flat)](LICENSE)
[![Обсуждения](https://img.shields.io/badge/GitHub-Discussions-0B1A33?style=flat&logo=github&logoColor=white)](https://github.com/Elguajo/Extron-GUI-Studio/discussions)

<br />

[**Сайт**](https://elguajo.github.io/Extron-GUI-Studio/)&nbsp;&bull;&nbsp;[Снимок 0.3](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/)&nbsp;&bull;&nbsp;[Дорожная карта](ROADMAP.md)&nbsp;&bull;&nbsp;[Что нового](RELEASE_NOTES.md)&nbsp;&bull;&nbsp;[Блог разработки](docs/blog/README.md)&nbsp;&bull;&nbsp;[Как помочь](CONTRIBUTING.md)

[English](README.md) · **Русский**

<br />

<img src="docs/screenshots/studio-logic.png" alt="Пример Audio в Logic: Home ведёт на Audio, Audio открывает всплывающее окно Volume, справа действие, ID и JSON выбранной кнопки" width="100%" />

</div>

<br />

## Зачем Extron GUI Studio

GUI Designer задаёт, что такое проект TouchLink Pro: контролы, Object ID и Control ID, файлы GDL, которые должны проходить Verify и Save and Build. Studio точно повторяет этот формат, а работу с макетом строит на одном холсте с двумя режимами из [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio). Цель — проект GDL, который после правки в Studio открывается, проходит Verify и собирается в [GUI Designer](https://www.extron.com/product/software/guidesigner).

**Предварительная сборка · [Этап 04](docs/DEVELOPMENT_ROADMAP.ru.md#следующие-этапы).** Примеры интерактивны. Правка свойств и создание связей ещё в планах. Ручная [приёмка экспорта Home в GUI Designer](docs/history/01-001-home-ab.md) остаётся открытой. Что дальше — в [дорожной карте](ROADMAP.md).

## Возможности

### Design: макет и свойства

Выберите контрол на холсте или в списке слоёв. Инспектор покажет положение, размер, состояния Normal, Feedback и Pressed, настройки текста и оба ID. В Design поведение кнопки только отображается. Действия правятся в Logic.

<img src="docs/screenshots/studio-design.png" alt="Home в Design с выбранной кнопкой Mute; в инспекторе положение, три состояния, текст и Control ID 8101" width="100%" />

### Logic: связи между экранами

При смене режима выделение сохраняется. Logic показывает все страницы и всплывающие окна рядом, каждая связь — стрелка. Для той же кнопки инспектор показывает событие и цель, Object ID, Control ID и Studio JSON. Снимите выделение, чтобы увидеть, какие контролы ведут на текущий экран.

<table>
  <tr>
    <td align="center"><img src="docs/releases/0.3/design.png" alt="Mute в инспекторе Design: положение, размер, состояния, текст и ID" width="276" /><br /><b>Mute в Design</b></td>
    <td align="center"><img src="docs/releases/0.3/logic.png" alt="Mute в инспекторе Logic: поведение, ID, цвета и Studio JSON" width="276" /><br /><b>Mute в Logic</b></td>
  </tr>
</table>

### Try: нажатия без панели

**Try** запускается из любого режима. Кнопки откликаются на нажатия, страницы переключаются, всплывающие окна открываются и закрываются. **Esc** возвращает в исходный режим с тем же выделением. Try не меняет документ проекта.

### Отзывчивый холст

**H** — рука для перемещения, **V** — выбор, удерживайте **Space** для временной руки. **Ctrl+,** открывает настройки: язык интерфейса (английский или русский), сетка и открытие последнего проекта. Кэширование отрисовки подняло пример Audio с 30 до примерно 60 fps при масштабе 135% ([замеры](docs/history/04-005-canvas-speed.md)).

### На формате GUI Designer

Независимая [библиотека GDL](lib/ExtronStudio.GDL/) читает и записывает файлы GUI Designer. Экспорт Home для TLP Pro 1025M проходит 71 автоматическую проверку для каждого из двух эталонных проектов, их хеши совпадают. Ядро поддерживает [отмену и повтор](docs/history/03-001-history.md), [проверку ревизий и восстановление](docs/history/03-002-local-storage.md). [MCP-сервер](desktop/Mcp/README.ru.md) открывает операции с проектом ИИ-агентам через stdio.

#### Поддерживаемые панели

Studio не заявляет совместимость, пока проверка не записана. [Матрица совместимости](COMPATIBILITY.md) ссылается на доказательство для каждой ячейки.

| Панель | Профиль | Состояние |
| :-- | :-- | :-- |
| TLP Pro 1025M · 1280 × 800 | `tlp-pro-1025m` | Эталонный профиль. Примеры Home и Audio работают в Design, Logic и Try. |
| TLP Pro 300M · 320 × 480, портрет | `tlp-pro-300m-portrait` | Только размер страницы. |
| TLP Pro 1035M | — | Аппаратный пилот на этапе 09. |

## Установка

Выпуска Studio пока нет. Запустите тестовую сборку или редактор из исходников. Оба варианта требуют Windows x64. Последняя сборка — на [странице загрузки](https://elguajo.github.io/Extron-GUI-Studio/download/).

| Вариант | Что нужно | Где взять |
| :-- | :-- | :-- |
| Тестовая сборка | .NET 10 Desktop Runtime x64 и аккаунт GitHub | Артефакт успешной [сборки на `main`](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain+is%3Asuccess), хранится семь дней. Распакуйте архив целиком и запустите `Extron.Studio.exe`. |
| Из исходников | Git и .NET 10 SDK x64 | Команды ниже. |

Тестовые сборки предназначены для проверки.

### Запуск из исходников

```powershell
# Windows x64 · Git · .NET 10 SDK x64
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

Выберите **Mute** на Home. Перейдите в **Logic** и найдите Control ID **8101**. Запустите **Try** и нажмите **Esc**. Откроется Logic с той же выбранной кнопкой.

Через **Ctrl+O** откройте [Audio.studio.json](desktop/Samples/Audio.studio.json). В Try нажмите «Аудио», затем «Громкость». Всплывающее окно закроется при отпускании кнопки «Закрыть».

Сборка одна, в ней редактор и примеры. **Экспорт** включается, когда Studio находит на компьютере ExporterKit 0.8.8; без него кнопка неактивна и подсказка называет причину. Для [сверки экспорта A/B](desktop/README.ru.md#сборка-и-проверка) нужен отдельный ExporterKit.

## Документация

| Документ | Когда открывать |
| :-- | :-- |
| [Дорожная карта](ROADMAP.md) | Вехи, текущий этап и где сейчас нужна помощь |
| [Что нового](RELEASE_NOTES.md) | Изменения редактора и как их попробовать |
| [Совместимость](COMPATIBILITY.md) | Какие панели и версии GUI Designer проверены |
| [Блог разработки](docs/blog/README.md) | Как устроены и сделаны примеры |
| [Порядок разработки и приёмка](docs/DEVELOPMENT_ROADMAP.ru.md) | Критерии этапов и приёмка |
| [Текущая задача](docs/CURRENT.md) | Следующая инженерная проверка |
| [Исследование GDL](docs/research/gdl/README.ru.md) | Как изучали формат GUI Designer, эксперимент за экспериментом |
| [Справочник Extron](docs/reference/README.ru.md) | Функции GUI Designer в сравнении со Studio и сценарии проверок |

## Как помочь

Дизайнер с ноутбуком может уже сейчас проверить масштабирование экрана, а разработчик — разобрать ту же проблему в WPF. Начните с [первого вклада](CONTRIBUTING.md#first-contributions), [выберите направление](GOVERNANCE.md#modules) или возьмите проверку с меткой [no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware).

Каждый pull request запускает проверки редактора, библиотеки GDL и JS-эталона на Windows. Как работа проходит ревью и записывается — в разделе [From proposal to pull request](CONTRIBUTING.md#from-proposal-to-pull-request).

### Сообщить об ошибке или результате проверки

Сначала поищите среди [существующих задач](https://github.com/Elguajo/Extron-GUI-Studio/issues), затем выберите [форму](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose). Результаты с реальной панели или из GUI Designer отправляйте через [форму результатов проверки](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml). Не указывайте серийные номера, имена заказчиков и файлы проектов, которыми нельзя делиться.

### Структура репозитория

| Путь | Содержимое |
| :-- | :-- |
| [`desktop/`](desktop/) | Редактор WPF для Windows: ядро документа, экспорт, окно и тесты |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Независимое чтение и запись GDL |
| [`studio/extron/`](studio/extron/) | Адаптер экспорта, пример Home и JS-эталон модели для сверки A/B |
| [`tools/gdl_lab/`](tools/gdl_lab/) | Скрипты исследования GDL |
| [`docs/`](docs/) | Дорожная карта, планы, история задач и авторство исходного проекта |

## Сообщество

Вопросы и идеи — в [GitHub Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions). Ошибки, результаты проверок и предложения — в [GitHub Issues](https://github.com/Elguajo/Extron-GUI-Studio/issues). Открытые проверки и порядок работы описаны в [Community & Open Development](COMMUNITY.md). Для всех действует [кодекс поведения](CODE_OF_CONDUCT.md).

## Лицензия

Код распространяется по [лицензии MIT](LICENSE). Основа Extron GUI Studio — [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio), созданный PopaSpinka и контрибьюторами; см. [авторов и лицензии сторонних компонентов](docs/UPSTREAM_ATTRIBUTION.md). Studio — независимый проект, не связанный с Extron и не одобренный ею.
