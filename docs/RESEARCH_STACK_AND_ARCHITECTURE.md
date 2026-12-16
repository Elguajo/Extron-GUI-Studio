# Исследование стека форка и вариантов архитектуры под Extron GUI Designer

> Архив исследования веб-стека. Для приложения Windows выбран [WPF на .NET 10](EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#архитектура-первой-версии).

Дата: 2026-12-13  
База форка: `PopkaStudio 3.4.1` (`e2b1371`)  
Референс Extron-контрактов: `D:\DEV\GUI-Studio` (`AV-GUI-Studio`)

## 1. Из чего состоит текущий форк (`Extron GUI Studio`)

| Слой | Расположение | Технологии | Что важно для адаптации |
| --- | --- | --- | --- |
| **Редактор / UI** | `studio/web/` (`index.html`, `studio.css`, `js/*.js`) | Чистые **HTML + CSS + Vanilla JS (ES Modules)**, без сборщиков и фреймворков | Можно перенести UX-каркас (pan/zoom, снаппинг, сплит-панели, undo/redo, i18n EN/RU) без смены фронтенд-стека. Логика часов и ESP32 сильно пронизывает `state.js` (1740 строк), `stage.js` (1535 строк) и `panels.js` (2829 строк). |
| **Десктопная оболочка** | `studio/app/` (`main.js`, `package.json`, `build.sh`, `loading.html`) | **Electron (`^45.2.3`) на Node.js** + `@electron/packager` | Запускает локальный HTTP-сервер (`http://localhost:8466/`) и открывает его в отдельном окне; в меню `Help` уже есть `Open in the Browser`. Сейчас `main.js` написан только под macOS (`lsof`, `/opt/homebrew`, `trafficLightPosition`, `SIGTERM` группе процессов, `build.sh` в `.app`). |
| **Локальный сервер** | `studio/studio.py`, `tools/*.py`, `install.ps1`, `bin/popkastudio.cmd` | **Python 3** (`http.server`, `json`, `subprocess`, `threading`, `zlib`, `numpy`; на Windows через `uv` + `.venv`) | Совмещает хранение JSON-проектов и ревизий (HTTP 409) со сборкой/прошивкой ESP32 (`arduino-cli`, `esptool`, `Pillow`, `pyserial`). Вся часть про прошивки и платы для Extron не нужна. |
| **Движок рендера и мобильный компаньон** | `studio/engine/`, `firmware/`, `boards/`, `ios/` | **C++/Arduino → WebAssembly** (`halo_web.cpp` → `PopkaWatch.wasm`) и **Swift** (iOS) | Полностью вырезаются/исключаются; вместо WASM-симулятора часов нужен лёгкий Canvas2D/DOM-рендерер Extron-контролов. |

## 2. Контракты из референса (`D:\DEV\GUI-Studio`)

В `D:\DEV\GUI-Studio` уже отработаны модель и экспорт под **Extron GUI Designer 1.28**:

- **Профили панелей (`crates/extron/src/model.rs`):** `tlp-pro-1025m` (1280 × 800, основной фокус первой версии) и `tlp-pro-300m-portrait` (320 × 480). Ограничения: до 64 элементов на странице, до 16 страниц в проекте.
- **Типы контролов и идентичность:** `button` (3 состояния: `Normal`, `Active`/`Feedback`, `Pressed`), `slider`, `label`, `shape`. Раздельное хранение `key`, `objectId` и для адресуемых контролов (`button`, `slider`) `controlId`; счётчики ID не переиспользуют удалённые ID.
- **Упаковка EXUI/5 (`crates/extron/src/writer.rs`):** ZIP-архив `.exui` с `manifest.json` (`schema: "exui/5"`, `profile`, `screen: "screen.json"`) и `screen.json` (`schema: "exui-screen/5"`).
- **Сборка `.gdl` (`crates/extron/src/converter.rs`):** вызов внешнего CLI `dotnet <Extron.Cli.dll> convert-package <screen.exui> <screen.gdl> --registry <donors.json>` (версия экспортера `0.8.8`), проверка наличия подготовленного донора, публикация `.gdl` в новый файл только после успешной верификации экспортера.
- **UI-киты (`docs/ui-kits.md`):** формат `gui-studio-kit/1` (`.guikit`/`.json`) с цветами состояний, шрифтами и готовыми блоками контролов (`Aurora`, `Daylight`, `Graphite`).

## 3. Архитектурные варианты (Windows Desktop + Web как опция)

Так как целевые инструменты Extron (GUI Designer и Global Configurator) работают под Windows, приоритетным форматом является **Windows Desktop-приложение**, а **веб-версия** остаётся доступной через локальный HTTP-сервер с тем же фронтендом.

### Подходы на текущем стеке форка (без переезда на Rust UI)

1. **Electron (под Windows) + чистый Node.js-сервер + Vanilla JS UI** *(самый цельный для дистрибутива)*
   - Адаптируем `studio/app/main.js` под Windows (управление процессом/портом без `lsof`, нативные диалоги сохранения/открытия `.gdl`, `.exui`, `.guikit`, сборка Windows `.exe`).
   - Вместо Python-сервера переносим хранение проектов, упаковку ZIP EXUI/5, UI-киты и запуск `dotnet Extron.Cli.dll` в небольшой модуль на Node.js.
   - **Плюсы:** один рантайм в Windows-сборке (не нужно тянуть Python `.venv`), прямой IPC между окном Electron и файловой системой, запуск `node server.js` даёт веб-версию в браузере.
   - **Минусы:** требуется компактная библиотека для записи ZIP на Node.js (или встроенный модуль/скрипт) и перенос серверной логики с нуля.

2. **Electron (под Windows) + чистый Python-сервер + Vanilla JS UI** *(быстрее перенести с `studio.py`)*
   - Заменяем 5022-строчный `studio/studio.py` на тонкий Python-бэкенд (~400–600 строк на `http.server` + `zipfile` + `subprocess`, без `arduino-cli`/`esptool`), а `studio/app/main.js` адаптируем под Windows.
   - **Плюсы:** опирается на уже настроенный в репо паттерн `uv` + `.venv` (`install.ps1`, `bin/popkastudio.cmd`), самый быстрый путь для проверки Фазы 1 (`.exui` → `.gdl`).
   - **Минусы:** два рантайма в десктопном дистрибутиве (Node/Electron + Python).

В обоих случаях **Vanilla JS-редактор** работает одинаково в окне Electron и в браузере, а из `studio/web/` переносятся только доменно-независимые механики (холст pan/zoom, прямоугольный снаппинг, undo/redo, сплит-панели, i18n) в чистые модули с новым Canvas2D/DOM-рендерером Extron.

### Альтернативные стеки (если выходить за рамки Electron/JS-сервера)

3. **Tauri 2 (Windows WebView2) + `crates/extron` на Rust:** компактный `.exe` на системном WebView2 без Chromium/Python/Node; прямое переиспользование проверенного `crates/extron` из `D:\DEV\GUI-Studio` для валидации, EXUI/5 и `Extron.Cli.dll`, плюс локальный HTTP-сервер на Rust для веб-режима. Минус: требует Rust-тулчейн и замену существующей Electron-обвязки.
4. **Python + `pywebview` (WebView2):** минимальный порог входа без Electron, но слабее контроль над меню, шорткатами, окном и сборкой `.exe`.
5. **Общее WASM-ядро из `crates/extron` + Electron/локальный хост:** валидация, счётчики ID и сборка `.exui` работают одинаково в браузере и десктопе (по аналогии с `PopkaWatch.wasm`), но добавляет шаг `wasm-pack` и всё равно требует локальный процесс для запуска `dotnet Extron.Cli.dll`.

### Отброшенный вариант

- **Собственная генерация бинарного `.gdl` без `Extron.Cli.dll`:** высокий риск несовместимости с проверкой Verify в GUI Designer и лишние затраты на реверс-инжиниринг при наличии готового `Extron.Cli.dll` + `donors.json`.

## 4. Технические заметки из Context7 MCP (Windows API)

Проверено по актуальной документации (`/electron/electron` и `/websites/tauri_app`):

### Electron (`studio/app/main.js`, версия `^45.2.3`)
- **Frameless-окно под Windows:** в текущем `studio/app/main.js` используются `titleBarStyle: 'hidden'` и `trafficLightPosition` (работают только на macOS). По документации Electron на Windows и Linux при `titleBarStyle: 'hidden'` кнопки управления окном не отображаются, пока не передан параметр `titleBarOverlay: true` (или объект `{ color, symbolColor, height }`).
- **Нативные диалоги при включённом `sandbox: true` и `contextIsolation: true`:** для выбора `Extron.Cli.dll`, `donors.json`, а также открытия/сохранения `.gdl`, `.exui` и `.guikit` используется двухсторонняя схема: `ipcMain.handle` + `dialog.showOpenDialog` / `dialog.showSaveDialog` в main-процессе и `contextBridge.exposeInMainWorld` (`ipcRenderer.invoke`) в `preload.js`. В веб-режиме фронтенд сохраняет fallback на браузерный выбор/скачивание файлов.

### Tauri v2 (альтернатива на Rust)
- **Нативные диалоги:** в Tauri v2 встроенный `dialog` вынесен из ядра в отдельный плагин `tauri-plugin-dialog` (Rust: `app.dialog().file().blocking_save_file()` / `pick_file()`, JS: `@tauri-apps/plugin-dialog`).

## 5. Опыт профессионалов и индустриальные практики

Обобщение практик AV-интеграторов (Extron GUI Designer + Global Configurator) и архитектуры гибридных Windows Desktop + Web-приложений:

### Практики AV-интеграторов и боли Extron GUI Designer
- **Дисциплина Control ID и передача программисту (Handover):** профессионалы не используют случайную нумерацию, а разбивают Control ID по функциональным диапазонам (например, навигация, видео/источники, аудио/громкость, триггеры попапов) и **никогда не меняют ID при правках дизайна**, чтобы не сломать привязки в Global Configurator (GCP). Редактору полезны пресеты/offset диапазонов ID, защита от случайного сброса ID и экспорт таблицы «Object / Control ID → страница → назначение» (Where Used).
- **Попапы и группы:** модальные попапы — для критичных подтверждений и настроек; взаимоисключающие `Popup Groups` — для переключения подменю без «залипающих» состояний; единые координаты кнопки закрытия на всех попапах.
- **Темы и киты вместо чистого листа:** в продакшне почти всегда стартуют с готовой темы/ресурсного кита для единого стиля кнопок, слайдеров и адаптации под разные диагонали.
- **Типовые боли GUI Designer (возможности для нашего редактора):**
  - потеря окон/панелей на мультимониторных конфигурациях и проблемы HiDPI на Windows (в Electron это закрывается проверкой `workArea` в `savedBounds()` и векторным/Canvas-рендером);
  - проверка ошибок только после ручного Verify/Build (закрывается живой панелью `Problems`);
  - неудобное переключение состояний контролов в WinForms-таблице свойств (закрывается быстрым переключателем `Normal` / `Active` / `Pressed` прямо на холсте).

### Архитектура связки Windows Desktop (Electron) + Web
- **Абстракция слоя данных (`Host / ApiClient` Adapter) вместо жёсткого `localhost:8466`:**
  - В исходном PopkaStudio и Electron, и браузер привязаны к фиксированному порту `8466`. На Windows постоянный HTTP-сервер при неправильном бинде вызывает окно Windows Defender Firewall, конфликты портов и риски доступа с посторонних вкладок браузера (CSRF / DNS rebinding).
  - **Рекомендуемый индустриальный паттерн:** весь фронтенд работает через единый интерфейс `HostAPI` (проекты, киты, валидация, сборка `.exui`/`.gdl`, выбор файлов):
    - в **Desktop-режиме (Electron)** подключается IPC-адаптер (`preload.js` → `contextBridge` → `ipcMain.handle`), который вызывает логику Node.js, нативные диалоги Windows и `dotnet Extron.Cli.dll` **без открытия TCP-портов**;
    - в **Web-режиме** подключается HTTP-адаптер (`fetch` к локальному серверу).
- **Если всё же используется локальный HTTP-сервер внутри Electron (например, при выборе Python-бэкенда):**
  - биндить сервер **строго на `127.0.0.1`** (не `0.0.0.0` и не имя `localhost`) и на **динамический свободный порт `0`** (`server.listen(0, '127.0.0.1')`), передавая адрес окну через `preload`;
  - защищать запросы случайным per-session токеном (`X-App-Token`), сгенерированным при запуске, и строгой проверкой `Origin`/`Host`.

## 6. Открытое решение перед составлением детального плана

Перед написанием пошагового инженерного плана (с привязкой к файлам и этапам из [EXTRON_ADAPTATION_PLAN.md](EXTRON_ADAPTATION_PLAN.md)) остаётся зафиксировать выбор серверной части:
- **Node.js** (единый стек с Electron) или **Python** (ближе к текущему `studio.py`), либо переход на **Tauri 2 + Rust (`crates/extron`)**.
