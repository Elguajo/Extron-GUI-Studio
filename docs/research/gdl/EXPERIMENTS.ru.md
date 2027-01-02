# Журнал экспериментов 01-004

Протокол записи — [раздел 9 плана](IMPLEMENTATION_PLAN.ru.md#9-протокол-эксперимента). Новые записи добавляйте в конец раздела «Эксперименты». Неудачные попытки сохраняйте полностью. Пути `samples/…` и `runs/…` указаны относительно `.research/gdl/` (вне Git).

## Образцы

Скопированы 16.12.2026 в `samples/` (только чтение), машинный манифест — `samples/samples.json` (`python tools/gdl_lab/audit.py manifest <dir> <out.json>`). Все файлы — один KP-элемент `ProjectGCP`, CRC верен, собранных (TGZ4) среди них нет.

| Файл | Байт | SHA-256 файла | SHA-256 ProjectGCP | Происхождение |
| --- | ---: | --- | --- | --- |
| Room-A.gdl | 1557496 | `9A01A4ABA2879C7E30514F232E4895E8308113290A95E94CE9B6B97B6DBEAB8E` | `3953665EC95F2AD1BB44E79C03706E2673740C04D279EB32BC59AD0BCFBE4C8F` | Экспортёр 0.8.8 (донор 1025M), %TEMP%/ExtronStudioResearch-5625b205 |
| Room-B.gdl | 1557500 | `1F7E9B6684D97083AAE84F32837BF6D83A2A2311B8D28F06CB6B42A1562F375C` | `E4124AC4B16068C37C2168E7DAEA6D6CA7835556FB3BA13154C9E227F109CBC4` | Там же |
| SharedPopup.gdl | 1559164 | `3211D486AA6794D0D56FC55FC57CC722EB1AD4792E069BDA386925480A8261D9` | `BED9840773F763F140073F202371914BB2EA1B594CD78DFFF2CA095DA1680878` | Там же |
| Full-Test-Project.gdl | 1592701 | `BA092E45129E08A1A8E2EC601F0EA95B7F07C7670AB7693FA9F3C956AF6752E1` | `03B8AF83B00EB9F45C85AD6A7CC3E6C7F52EDD5B78D11368AFD0FE4723D1E14C` | Пользовательский проект, сохранён GUI Designer 1.28.0.7 (TLP Pro 300M) |
| tlp-pro-300m-portrait-v2.gdl | 1558962 | `44758A169DD61C208F07E8FF7E075C3BAF0A0D0F5F63A5A6B3273BA969302A00` | `4DEB7AC2AF3E5BE3ACFCA1080E7ED0548CB433FF8D3C640843695A607AB46AED` | Фикстура экспортёра update-workflow-0.6.6 |
| donors/tlp-pro-1025m.gdl | 1567346 | `881362FDD60FF3208D32CD1BDFF7D7F789D9B7E3BA5764E26D3F65030BE84564` | `D8C70DBA7C1E9A70BA8857BC88822B7C3C2ED05F6BC1E1D96DE7C223D6B300AD` | Донор экспортёра, только эталон |
| donors/tlp-pro-300m-portrait.gdl | 1567331 | `10D9BAA98CA65BEBBDE0DF6F5ACA970CF2FBBBEA0003E5350A2FCA498B59D636` | `A3338CA27CAE0F7D58BDA0F4F4A3C01F402C99468B6FED37D15685BCD31AFDB1` | Донор экспортёра, только эталон |
| Home.prev-synthetic.gdl | 6090 | `A1D559CCF8D00014FA3317E896D420ED3BF197F4CDE6EBA54AAEA8538BA805C2` | `A40A88850E8443D524907ABF197158DF49BD697944DFFD8D3E1D48AF58A5E317` | Прежний синтетический Home, %TEMP%/GDL-01004-67ed2e |

Добавлен 16.12.2026 (E-013): `Home-built.gdl` — копия `runs/2026-12-16-E-006/Home-built.gdl`, собранный GUI Designer файл с двумя KP-записями (`ProjectGCP` + `home-gd-saved.tgz4`), 1666394 байта, SHA-256 `05503F46379C34FCAF1A144ECB00856EB79A1AF16CF1491C787D6B0D343E67D4`, ProjectGCP `402E0D631A530D26AC582D4B545421943847000A6E37FAACB6401B5B89E1C549`.

Дубликаты по SHA-256 (хранятся под своими именами для прослеживаемости): `A.01-003.gdl` и `Room-A.gui-designer-01-001.gdl` = Room-A; `B.01-003.gdl` = Room-B; `Logic-Base.gdl` и `Logic-Hints.gdl` = SharedPopup.

**Важно.** Копия Room-A из каталога `gui-designer-01-001` побайтово равна исходной Room-A, то есть GUI Designer её не сохранял. Room-A/B и SharedPopup созданы экспортёром из донора и **не являются файлами, сохранёнными GUI Designer**. Единственный образец, точно записанный самим GUI Designer, — Full-Test-Project.

## Аудит прототипа

| ID | Результат | Ссылка |
| --- | --- | --- |
| A1 round-trip | **Подтверждено.** Побайтово на 8 различных образцах, включая оба донора и Full-Test-Project | E-002 |
| A2 независимое чтение | **Подтверждено.** Extron.Cli `inspect` / `list-controls` читают свежий Home: 1025M, страница Home 100, четыре контрола | E-003 |
| A3 сравнение с Room-A | **Выполнено**, различия ниже | E-003 |
| A4 контейнер | **Совпадает** с Full-Test-Project и Room-A: version 20/20, flags 0, DOS-дата 0x2821 (2000-01-01 00:00), одинаковое extra-поле `NU…NUCX` + UTF-16 имя. P7 снята | E-003 |
| A5 детерминизм | **Подтверждено.** Два прогона дают один SHA-256, равный прежнему `A1D559CC…` | E-003 |
| A6 повреждения | **Проверено в C#**: сигнатура, CRC, размер, шифрование, ZIP64, усечение, мусор перед каталогом, расхождение заголовков; NRBF — усечение на каждом смещении, мусор после MessageEnd, лимиты, 4500 случайных мутаций | E-013 |
| P4 порядок записей | **Подтверждено расхождение.** У эталонов: 3 записи библиотек, затем корень PBProject (индекс 3). У синтетики корень — последняя запись (индекс 142). Значимость **опровергнута**: GUI Designer открывает такой граф | E-002, E-005 |
| P5 отрицательные ID | **Подтверждено.** В эталонах value types (Color, enum-обёртки) имеют отрицательные ID, как в синтетике. Пара «объект n и value type −n» — отказ открытия; модули ID должны быть уникальны | E-002, E-018 |
| P1 только однозаписный контейнер | **Подтверждено** в прототипе; в C# снято — собранные файлы читаются и пишутся побайтово | E-006, E-013 |
| P11 пустые ссылки на ресурсы | **Закрыта.** Пустые имена ссылок допустимы. Бегунку нужен ресурс `Slider Thumb`, но рисует его GUI Designer. Ссылка на шрифт без ресурса проходит Verify 0/0, шрифт подменяется. `projectFont` на Arial без ресурса — GUI Designer добавляет Arial при Save | E-007, E-025, ворота фазы 4 |
| P12 Offline, preview, skin | Не обязательны для открытия, сохранения, Verify и Build. `enableOfflineField = true` без страницы Offline тоже проходит | E-006, E-016 |
| P6 константный ID и даты | **Снята.** ID параметризован (новый GUID по умолчанию). GUI Designer использует ID: имя папки сборки `Temp\Project<id>`, новый ID при Save As, переназначение в памяти при совпадении с уже открытым проектом. Даты-константы, включая `DateTime.MinValue`, допустимы | E-015, E-016 |
| P2, P3, P8–P10, P13 | Открыто | — |

## Очередь

1. Фаза 5 · Page закрыт (E-030). Дальше Shape, затем остальные типы по порядку плана 7.3 на основе эталона E-029 ([OBJECT_MODEL](OBJECT_MODEL.ru.md#следующие-шаги)): Page → Shape → Label → Button и состояния → Slider → Popup Page → Image. Для каждого типа один опыт: генератор пишет тип по эталону, GUI Designer проходит Open → Verify → Save → Reopen.
2. Фаза 5 · `mCreationFlags` контролов: GUI Designer у нового контрола пишет 8395, генератор — 2. У страницы флаги на сборку не влияют (E-030); для контролов проверить в опыте своего типа.
3. После фазы 5 · `.tgz4` из Save and Build по документации Extron. Это ZIP (KP) с `layout.json`, PNG и TTF — по-видимому, то, что получает панель. Загрузка на панель без GCP пойдёт только через ControlScript и ControlScript Deployment Utility, после сертификации пользователя Extron Authorized Programmer. Свой загрузчик и разбор протокола загрузки не делаем. Сейчас в `.tgz4` лежат `arial.ttf` и `ariblk.ttf` от Microsoft: в своей сборке их заменяет свободный шрифт (Liberation Sans, OFL).
4. Уровень F · Windows Sandbox: нужен включённый компонент (действие пользователя).
5. Уровень G · несколько страниц, Popup, Image, второй профиль (300M).

## Эксперименты

### E-001 · Устойчивые копии образцов · 2026-12-16
- Вопрос: сохранятся ли эталоны при очистке %TEMP%?
- Действие: копии в `samples/` с атрибутом «только чтение», манифест `samples.json`.
- Результат: 13 файлов, 8 различных. Таблица выше.
- Вывод: Факт. Эталоны не зависят от %TEMP%. Уверенность высокая.

### E-002 · Round-trip ProjectGCP · 2026-12-16
- Вопрос: верно ли, что gdl.py читает и записывает NRBF образцов без потерь?
- Гипотеза: байтовое совпадение на всех образцах. Конкурирующая: совпадение только на исходных пяти.
- Входы: 8 различных образцов (таблица выше).
- Команда: `python tools/gdl_lab/audit.py roundtrip <файлы>` и `audit.py stats`.
- Результат: `identical=True` для всех 8. Room-A: 2 396 100 байт, 533 записи верхнего уровня, 1299 объектов. Full-Test-Project: 2 652 133 байта, 4642 / 12 690. Встречаются записи 1, 4, 5, 6, 7, 8, 9, 10, 12, 13, 15, 17; записей 2, 3, 14, 16, 21, 22 нет ни в одном образце.
- Вывод: Факт. Подмножество NRBF прототипа достаточно для всех образцов. Самопроверка: совместимость с GUI Designer из этого не следует.
- Уверенность: высокая.

### E-003 · Свежий Home: чтение и сравнение с Room-A · 2026-12-16
- Вопрос: чем синтетический граф отличается от эталона, открывающегося в GUI Designer?
- Входы: `studio/extron/home.json`, `samples/Room-A.gdl`.
- Команды: `python tools/gdl_lab/synthetic.py studio/extron/home.json runs/2026-12-16-E-003/Home.gdl`; `dotnet Extron.Cli.dll inspect|list-controls`; `python tools/gdl_lab/dump.py` и рекурсивное сравнение деревьев.
- Результат: Home 6090 байт, SHA-256 `A1D559CC…` (= прежний). Контейнер совпадает по формату с эталонами. Отличия графа:
  - **PBProject:** `skinField` null (эталон `"Afterburn"`); `previewImageStreamField` null (эталон Bitmap 16 885 байт); нет Offline Page в `popupPagesField` (у эталона 1 popup «Offline Page»); палитра пустая (эталон 141 PBPaletteEntry); `paletteField.commentsField` null (эталон `""`); даты — тики без Kind (эталон с битами Kind); свой GUID.
  - **Ресурсы:** у эталона 75 ресурсов — 33 PBBorderResource (13 стандартных «2D/3D …» и собственные), 39 PBImageResource (в том числе стандартные Button, Level, Slider Thumb, Default Image и PNG донора), 3 PBFontResource. У синтетики только собственные Border.
  - **Ссылки на ресурсы:** у эталона шрифт ссылается на `Arial Regular Bold Italic` (страница — `Open Sans Regular Bold Italic`), бегунок Volume — на `Slider Thumb`. У синтетики имена пустые.
  - **Контролы:** геометрия, ID, Control ID, тексты, состояния совпадают. Отличия в оформлении: key colors — `Transparent` (KnownColor 27) против пустого ARGB 0, `buttonImageLayout` 3 против 0, `Title.cornerRadiusField` 5 против 0, null против пустого PBKeyColor в `buttonImageKeyColorField`. Страница: шрифт Open Sans 13 против Arial 14.25, `mTemplateApplicationIDsField` List<UInt64> против null, `buttonImageField` ссылка против null.
- Вывод: Факт — структура контролов почти совпадает. Гипотеза — вероятные причины отказа GUI Designer (по убыванию): null вместо объекта у полей, которые GUI разыменовывает (skin, preview, mTemplateApplicationIDs, key colors); отсутствие Offline Page; пустые имена ресурсов шрифта и бегунка; порядок записей (P4).
- Уверенность: высокая для различий, низкая для их значимости.
- Следующий: E-004, E-005.

### E-004 · Контроль: Room-A в GUI Designer · 2026-12-16
- Вопрос: исправно ли окружение — GUI Designer, лицензия, открытие файла?
- Входы: `runs/2026-12-16-E-004/Room-A-control.gdl` (копия Room-A, SHA-256 `9A01A4AB…`).
- Действие: `Start-Process "GUI Designer.exe" -ArgumentList '"<путь>"'`. Прежний экземпляр с чужим несохранённым Project1 пользователь закрыл сам.
- Результат: проект открылся за ~20 с **без стартового диалога**. Заголовок `GUI Designer - [TLP Pro 1025M: Room-A-control.gdl*]`. В дереве Offline Page и Home, на холсте Card, Room Audio, Mute (состояния 0/1/2: Mute/Muted/Mute), Volume с бегунком. Снимок `runs/2026-12-16-E-004/room-a-opened.jpg`. Файл на диске не изменён.
- Вывод: Факт. Окружение исправно. Путь в аргументе командной строки открывает проект, стартовый диалог не мешает. Наблюдение: сразу после открытия GUI Designer помечает проект изменённым (`*`, Undo доступен) — значит, при загрузке он что-то исправляет в графе. Что именно — выяснить сохранением (E-006).
- Уверенность: высокая.

### E-005 · Синтетический Home в GUI Designer · 2026-12-16
- Вопрос: открывает ли GUI Designer 1.28.0.7 Home, созданный без доноров и DLL Extron?
- Гипотеза: откроет, если NRBF и поля корректны. Конкурирующая: отказ из-за null-полей, отсутствия Offline Page или порядка записей (E-003).
- Входы: `runs/2026-12-16-E-005/Home-synthetic.gdl`, SHA-256 `A1D559CCF8D00014FA3317E896D420ED3BF197F4CDE6EBA54AAEA8538BA805C2`, 6090 байт.
- Действие: второй `Start-Process` с этим путём. GUI Designer работает в одном экземпляре: новый процесс завершился с кодом 0 и передал файл открытому окну.
- Результат: **проект открылся без сообщений об ошибке.** Заголовок `GUI Designer - [TLP Pro 1025M: Home-synthetic.gdl*]`. В дереве проекта «Room Controls Research» только страница Home, Offline Page отсутствует. На холсте Card, «Room Audio», Mute, Volume. Свойства страницы: Arial 14.25, Background 18, 32, 54, Description `exui-key=home`. **У Volume не отрисован бегунок** — у ссылки `sliderThumbImageField` пустое имя ресурса (у эталона `Slider Thumb`). В журнале Windows Application ошибок нет. Снимок `runs/2026-12-16-E-005/home-opened.jpg`. Как и у Room-A, проект сразу помечен изменённым.
- Вывод: Факт. **Открытие (первый пункт уровня C) — PASS.** Ни null-значения у skin, preview и прочих полей, ни отсутствие Offline Page и палитры, ни порядок записей (корень последним) не мешают открытию. Редактирование, сохранение и повторное открытие ещё не проверены.
- Уверенность: высокая для открытия.
- Следующий: E-006. Окно оказалось свёрнутым до проверки выбора элементов.

### E-006 · Home: правка, Save, Reopen, Verify, Save and Build · 2026-12-16
- Вопрос: проходит ли синтетический Home полный цикл в GUI Designer 1.28.0.7?
- Входы: `runs/2026-12-16-E-005/Home-synthetic.gdl` (SHA-256 `A1D559CC…`), открыт в E-005.
- Последовательность (полный контроль экрана с разрешения пользователя):
  1. Выбор Mute на холсте → свойства Button: ID 8101, Left 112, Top 218, 172×66, Transparent Pixels Pressable, состояния [0] Normal / [1] Feedback / [2] Pressed (Mute / Muted / Mute).
  2. Правка Left 112 → 120 в Properties, кнопка сместилась (`edit-mute-left-120.jpg`).
  3. Выбор Volume → Slider: ID 8102, 330/230/440×40, LeftToRight, Fill Color 73,166,216, Thumb Ellipse 26×26 247,250,255, Track 69,88,114, Track Width 12, Border `exui-border-volume`.
  4. File → Save As → `runs/2026-12-16-E-005/Home-gd-saved.gdl` без сообщений. Ctrl+W.
  5. Повторное открытие (аргумент командной строки) → открыт без `*`.
  6. Project → Verify → **«Build Complete – 0 error(s), 0 warning(s)»** (`runs/2026-12-16-E-006/verify-0-errors.jpg`).
  7. File → Save and Build → без диалогов. Копия до сборки — `runs/2026-12-16-E-006/Home-gd-saved.before-build.gdl` (`9B5E3DC7…`), после — `Home-built.gdl` (`05503F46…`).
  8. Повторное открытие собранного файла → без `*` (`reopen-built.jpg`).
- Что GUI Designer изменил при сохранении (сравнение `dump.py`, 14 различий): `versionInfoField` 0.0.1 → 0.0.3; `revisionDateField` получил тики с Kind; новый `idField` (GUID); `zOrderField` перенумерован 0, 1, 2, 3 (у нас 0, 8, 10, 9); Left = 120 записан **во все четыре** поля `leftField`, `PBControl+`, `PBControlBase+`, `PBDrawObject+`; создан preview Bitmap 9891 байт; в ResourceSet добавлено 10 стандартных ресурсов — изображения DateTime, Button, Button Selected, Level, Level Selected, Level Multistate, Slider Thumb, Default Image и шрифты `Arial Black Regular Bold Italic`, `Arial Regular Bold Italic` (TTF из системы). ProjectGCP вырос с 37 061 до 1 675 308 байт. **Не изменились**: skin (null), палитра (пусто), Offline Page (нет), пустые имена ссылок на шрифт и бегунок.
- После Save and Build: вторая запись `home-gd-saved.tgz4` — это обычный ZIP (`PK`), внутри `layout.json`, 9 PNG, `ariblk.ttf`, `arial.ttf`. В графе `buildStatusField` 1 → 0, `buildTypeField` 5, версия 0.0.4, `buildPathField` `C:\ProgramData\Extron\Temp\Project<GUID>`, TLPImageID контролов 1, 2, 3, 7. В layout.json `EnableOfflinePage: false`, `OfflinePageID: 65535`.
- Вывод: Факт. **Уровни C и E на Home — PASS**: созданный без доноров и DLL Extron файл открывается, правится, сохраняется, открывается повторно, проходит Verify без ошибок и предупреждений и собирается. Обязательными для открытия **не являются** skin, preview, палитра, Offline Page, стандартные ресурсы, шрифтовые ресурсы, одинаковый порядок записей с BinaryFormatter. Стандартные ресурсы и шрифты GUI Designer добавляет сам — встраивать шрифты в генератор не нужно. Подтверждена P1: `gdl.payload()` отклоняет собранный файл, разбор обеих записей сделан отдельно.
- Уверенность: высокая.

### E-007 · Бегунок Volume · 2026-12-16
- Вопрос: почему не рисуется бегунок и что нужно, чтобы он появился?
- Гипотеза: нужен только `sliderThumbImageField.resourceNameField = "Slider Thumb"`, сам ресурс GUI Designer подставляет из стандартного набора. Конкурирующая: нужен ресурс изображения в ResourceSet.
- Изменяемый параметр: одна строка в `synthetic.py` — `self.resource('Image','Slider Thumb')`.
- Входы: `runs/2026-12-16-E-007/Home-thumbname.gdl`, 6098 байт, SHA-256 `1B2D5C97203511B642FA5BCB0BC5929D6AA345957EA4F81A90F4737386ABC0D1`. Ресурса изображения в файле нет.
- Результат: бегунок отрисован (`thumb-visible.jpg`).
- Вывод: Факт. Достаточно имени стандартного ресурса. Правка внесена в генератор, поэтому эталонный SHA-256 Home теперь `1B2D5C97…`, прежний `A1D559CC…` остаётся только в истории.
- Уверенность: высокая.
- Наблюдение: файл по-прежнему открывается с `*`. Гипотеза: при загрузке GUI Designer добавляет стандартные ресурсы и тем помечает проект изменённым (E-008).

### E-008 · Почему проект открывается со `*` · 2026-12-16
- Вопрос: что GUI Designer меняет сразу после загрузки синтетического Home?
- Гипотеза 1: нормализует `zOrderField`. В Full-Test-Project, сохранённом GUI Designer, zOrder = индекс в списке. У синтетики и у Room-A (экспортёр) было 0, 8, 10, 9.
- Изменяемый параметр: `variants.py … zorder` → `runs/2026-12-16-E-008/Home-zorder.gdl` (`FFCF808B…`). Контроль — `Home-base.gdl` (`1B2D5C97…`).
- Результат: оба открываются со `*`. **Гипотеза 1 опровергнута** как единственная причина, хотя после сохранения GUI Designer порядок zOrder больше не меняет (E-009). Edit → Undo показывает **две записи «Add PBFontResource»** (`undo-add-font-resource.jpg`). Так же ведёт себя вариант с именованными ссылками на шрифты (E-011).
- Вывод: Факт. `*` означает, что GUI Designer встроил в проект шрифты Arial и Arial Black из системы. Убрать его можно только встроив TTF в генератор, а это противоречит правилу «не встраивать шрифты Microsoft». **Решение: считать `*` после открытия ожидаемым поведением**; после первого сохранения файл открывается чисто (E-006, E-012).
- Уверенность: высокая.

### E-009 · Card и Title: свойства и правка · 2026-12-16
- Вопрос: доступны ли Card и Title как нативные объекты с параметрами из `home.json`?
- Входы: `Home-zorder.gdl` (E-008).
- Результат:
  - **Card** — Shape, Border Type `exui-border-card [Border]`, Fill Color 29, 45, 69 (#1D2D45), 72/64/800×320, Description `exui-key=card`.
  - **Title** — Label, Text «Room Audio», Arial Regular 24, Text Color 247, 250, 255 (#F7FAFF), Middle-Left, Fill Transparent, 112/108/390×56, ID `<None>`.
  - **Mute** — Normal 40, 66, 102 (#284266), Feedback 158, 34, 61 (#9E223D), Pressed 59, 87, 128 (#3B5780), текст 247, 250, 255, Arial 24, Middle-Center.
  - Правка: текст Title → «Room Audio Edited», Card Height 320 → 330, Save As `runs/2026-12-16-E-009/Home-edited.gdl` (`6060A20C…`). В графе Height = 330 записан во всех четырёх полях `height*`, текст — в `PBControl+textField`, zOrder сохранён 0–3.
- Вывод: Факт. Все четыре элемента нативные и редактируемые, параметры совпадают со спецификацией Home.
- Уверенность: высокая.

### E-010 · Кириллица и Unicode · 2026-12-16
- Вопрос: сохраняются ли не-ASCII строки при генерации, в GUI, при сохранении и сборке?
- Входы: `runs/2026-12-16-E-010/home-ru.json` — проект «Переговорная Ё-1», страница «Главная», Title «Звук в зале — 50 %», состояния Mute «Без звука / Звук выкл. / Без звука» (+zorder). `Home-ru.gdl` (`D194F8CB…`).
- Результат: GUI Designer показывает все строки верно, включая «Ё» и длинное тире (`ru-tree.jpg`). Verify — 0 ошибок, 0 предупреждений. Save As `Home-ru-saved.gdl`, затем Save and Build: в графе и в `layout.json` строки сохранены точно (`D9D10A45…`). После Build надпись Title временно пропала с холста, но в файле она есть, а при повторном открытии видна (`ru-reopened.jpg`). Это сбой перерисовки GUI Designer, на данные он не влияет.
- Вывод: Факт. UTF-8 в LengthPrefixedString совместим. Не-ASCII допустимы в имени проекта, имени страницы, текстах и состояниях. Не проверены не-ASCII в именах контролов.
- Уверенность: высокая.

### E-011 · Ссылки на шрифты · 2026-12-16
- Вопрос: нужно ли заполнять `fontResourceReferenceField.resourceNameField`?
- Изменяемый параметр: `variants.py … zorder,fontrefs` → имя `Arial Regular Bold Italic` (`EC8D591E…`).
- Результат: открытие так же со `*` и двумя «Add PBFontResource». После сохранения (`81126E8C…`) имена ссылок сохранены. В E-009 пустые имена GUI Designer **не заполнил**, но Verify и Build проходят и с пустыми. В Full-Test-Project (сохранён GUI Designer) все ссылки именованы (`Open Sans Regular Bold Italic`), а key colors = KnownColor Transparent (27, state 1).
- Вывод: Факт — пустые имена допустимы. Решение — генерировать имена по образцу GUI Designer: `<семейство> Regular Bold Italic`, key color Transparent.
- Уверенность: средняя: влияние пустых имён на работу панели не проверено.

### E-012 · Итоговый генератор Home · 2026-12-16
- Изменения `synthetic.py`: zOrder = индекс (E-008), ссылки на шрифт `Arial Regular Bold Italic` (E-011), key colors Transparent (E-011), бегунок `Slider Thumb` (E-007).
- Выход: `runs/2026-12-16-E-012/Home-final.gdl`, 6132 байта, SHA-256 `EF24ABCA81A9BEE07FAE8153F565AF4C014BAB34F257CEB86C85F0129779FFA0`, два прогона совпадают. Extron.Cli list-controls — код 0.
- GUI Designer: открыт (`*` из-за шрифтов, Image Key Color «Transparent (0%)»), Verify 0/0 (`verify-0-errors.jpg`), Save As `Home-final-saved.gdl` (`0CA66208…`), повторное открытие без `*` (`reopen-saved.jpg`).
- Вывод: Факт. **Уровень D — PASS** для Home на 1025M.

### E-013 · ExtronStudio.GDL: контейнер и NRBF на C# · 2026-12-16
- Вопрос: читает ли и пишет ли собственная библиотека C# все образцы побайтово, включая собранные файлы, и отвергает ли повреждённые входы без сбоев?
- Код: `lib/ExtronStudio.GDL` — `Container/KpArchive` (KP-записи, DEFLATE, CRC32, поле `NU…NUCX`, сохранение неизменённых записей как есть), `Nrbf/NrbfReader|Writer|Document` (все записи MS-NRBF, кроме MethodCall/Return; примитивные массивы хранятся сырыми байтами; лимиты глубины, числа записей, длин), `GdlFile` (корень PBProject, библиотека `GUI Designer, Version=1.28.0.7`, `DropBuild`, сохранение через временный файл с проверкой). Зависимости — только BCL; BinaryFormatter, DLL Extron и внешние процессы не используются.
- Оракул: `System.Formats.Nrbf` (Microsoft, MIT) подключается **только в тесты**, если найден `figma-extron-exporter/src/cli/bin/Release/net10.0/System.Formats.Nrbf.dll` (иначе тесты оракула не компилируются; NuGet-кэш офлайн его не содержит).
- Воспроизведение (.NET SDK 10.0.402):
  ```
  D=D:/DEV/figma-extron-exporter/.tools/dotnet/dotnet.exe
  $D test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release
  $D lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll roundtrip .research/gdl/samples/*.gdl .research/gdl/samples/donors/*.gdl
  $D lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/bin/Release/net10.0/gdl.dll inspect <file.gdl>
  ```
  Образцы ищутся в `.research/gdl/samples` или по `GDL_SAMPLES`; без них тесты образцов пишут «NOT CHECKED», с `GDL_REQUIRE_SAMPLES=1` — падают.
- Первая попытка: все тесты образцов упали с «no KP end-of-directory record». Причина — константы сигнатур записаны как `0x04034B4B` («KK»), правильно `0x0403504B` («KP» = 4B 50). Тест `CreatedContainerReadsBack…` поймал это на синтетике тоже (ожидалось `4B 50 03 04`).
- Результат: 32 из 32 тестов. Побайтовый round-trip файла и ProjectGCP — 14 файлов в `samples/` (включая собранный `Home-built.gdl` с TGZ4) и 6 файлов из `runs/E-010`, `runs/E-012` (собранный `Home-ru-saved.gdl`, синтетика `Home-final.gdl`, сохранённый GUI Designer `Home-final-saved.gdl`), `gdl roundtrip` — код 0. Оракул на каждом образце: число объектов (наше + 3 библиотеки), число экземпляров каждого типа класса (50–67 типов) и множество строк совпадают; оракул декодирует и граф, созданный нашим writer с нуля (Class/SystemClass/ClassWithId, ссылки, null-серии, массивы, Char, DateTime, кириллица). Изменённый Room-A (имя проекта «Комната А») перепаковывается и читается обратно. Из 1500 мутаций реального ProjectGCP 387 читаются как допустимый граф, остальные дают `GdlFormatException`; иных исключений нет. `inspect` показывает страницы и контролы (Full-Test-Project: Main 12, Recording Controls 11 …; Home-ru-saved: «Главная», 4 контрола).
- Вывод: Факт. **Уровень A — PASS.** Уровень B — чтение, round-trip и независимое декодирование выполнены; создание коллекций (`List<T>`) и проектов в C# ещё нет, оно придёт с переносом генератора.
- Не проверено: файл, **изменённый** библиотекой C#, в GUI Designer (сравнение только собственным reader и оракулом — по правилу задания этого недостаточно).
- Уверенность: высокая для формата; совместимость правок — не доказана.

### E-014 · Генератор Home на C# и правка существующего проекта · 2026-12-16
- Вопрос: (1) пишет ли C#-генератор тот же граф, что прототип, и принимает ли GUI Designer его файл со сжатием .NET? (2) принимает ли GUI Designer существующий проект, **изменённый** библиотекой C#?
- Код: `Generation/GdlSchema` (встроенная схема `types.json` — имена классов и членов, без данных проекта), `GraphBuilder` (объекты, `List<T>` с массивом, inline value types, обёртки enum), `HomeSpec` + `HomeGenerator` (перенос `synthetic.py` в том же порядке создания объектов). CLI: `gdl create-home <home.json> <out.gdl>`, `gdl rename <in> <out> <имя>`.
- Сравнение с прототипом: из `studio/extron/home.json` ProjectGCP C# = прототипу байт в байт — 37273 байта, `5A5F756CF5F18310F4B378D7A7DDA3DE15217B331D310F5E7CA93A633DB7F984` (как в `Home-final.gdl`, E-012). Кириллический `runs/…E-010/home-ru.json` — тоже равен текущему `synthetic.py` (`98DBF8DB…`; старый `Home-ru.gdl` из E-010 отличается, он собран до правок E-008/E-011). Файл отличается только DEFLATE: `Home-cs.gdl` 6171 байт (`AB225CDC…`) против 6132 у zlib.
- Тесты: 39/39 (добавлены 7 тестов генератора: эталонный SHA, детерминизм, ID 8101/8102 и четыре копии геометрии, кириллица, отказ для не-Home раскладок, неверного цвета, неполных состояний, неизвестных полей и типов; оракул декодирует проект).
- GUI Designer, Home (`runs/2026-12-16-E-014`): `Home-cs.gdl` открыт со `*` (шрифты Arial, как в E-008), Card, Title, Mute, Volume с бегунком отрисованы (`home-cs-open.jpg`). Verify — **0 ошибок, 0 предупреждений** (`home-cs-verify-0-errors.jpg`). Save As → `Home-cs-saved.gdl` (1135681 байт, `7B2C1462…`), повторное открытие без `*` (`home-cs-reopened.jpg`). Сохранённый GUI Designer файл библиотека читает и пишет побайтово, `inspect` — страница Home, 4 контрола.
- GUI Designer, правка: `gdl rename` копии Full-Test-Project (единственный образец, сохранённый GUI Designer; 300M, 13 страниц и 6 popup, изображения, шрифт Open Sans) → «Тест C# — переименован», `Full-Test-renamed-cs.gdl` (`4C0BA383…`). Открыт: имя, страницы, изображения и шрифты на месте; `*` из-за «Add PBFontResource» (`renamed-undo-font.jpg`). Контроль — неизменённая копия `Full-Test-control.gdl` (`BA092E45…`) открывается **так же со `*`**, значит причина не в правке. Verify — **0/0** (`renamed-verify-0-errors.jpg`). Save As → `Full-Test-renamed-saved.gdl` (`FC76B85A…`), повторное открытие без `*`, имя сохранено (`renamed-reopened.jpg`).
- Попутно: пока открыт `Full-Test-renamed-cs.gdl`, GUI Designer **молча не открывает** `Full-Test-control.gdl` (тот же `idField`); после закрытия первого открывает. Гипотеза: проекты различаются по `idField`. Следствие для генератора: константный GUID (P-гипотеза аудита) не даст открыть два сгенерированных проекта одновременно.
  **Опровергнуто в E-015:** две копии Full-Test с одним `idField` открываются одновременно, если второй запуск идёт после окончания загрузки первого. Отказ здесь — потерянный запрос одноэкземплярного GUI Designer (запуск во время загрузки), журнал исключений за 16.12 пуст.
- Исправлено попутно: `gdl inspect` искал popup в `popupsField` и контролы popup в `PBControlContainer+controlsField`; верные имена — `popupPagesField` и `PBPage+controlsField`.
- Сбой процедуры: в первом Save As тройной клик не выделил имя, файл сохранён как `Home-cs.gdlHome-cs-saved.gdl`, затем переименован в `Home-cs-saved.gdl` (SHA не менялся). Во втором Save As использован Ctrl+A.
- Вывод: Факт. Генератор C# воспроизводит проверенный граф; GUI Designer принимает файлы со сжатием .NET; правка существующего проекта библиотекой C# проходит Open → Verify 0/0 → Save → Reopen. **Уровень B — PASS.** Уровни C и D теперь подтверждены генератором C#.
- Не проверено: Save and Build для `Home-cs` (для того же графа пройден в E-006); правки, отличные от имени проекта.
- Уверенность: высокая.

### E-015 · Несколько сгенерированных проектов одновременно · 2026-12-16
- Вопрос: открываются ли одновременно два проекта генератора C# с разными `idField`, проходят ли Verify, Save, Reopen? Мешает ли совпадение `idField` (наблюдение E-014)?
- Гипотеза: разные ID — открываются оба; одинаковые — второй молча отклоняется (E-014). Конкурирующая: отказ в E-014 вызван не ID, а запуском во время загрузки первого проекта.
- Ожидаемый результат: A и B открыты вместе; C (= A) не открывается, пока открыт A.
- Код: `HomeGenerator.CreateFile(spec, Guid? projectId = null)` — без ID новый `Guid.NewGuid()`, явный ID воспроизводит граф; пустой GUID отвергается. Эталон `GeneratorTests.HomePayloadEqualsThePrototypeCheckedInGuiDesigner` вызывается с `HomeGenerator.PrototypeProjectId` (`60d08119…`) и по-прежнему даёт `5A5F756C…`. CLI: `gdl create-home <json> <out> [--id <guid>]`, новые `gdl project` (поля PBProject) и `gdl set` (одно поле копии). Тесты 41/41.
- Входные данные (`runs/2026-12-16-E-015`, из `studio/extron/home.json` `6FAE4A84…`):
  - `Home-a.gdl` — ID `7abfa14d-…`, файл `80421C73…`, ProjectGCP `1875377B…`;
  - `Home-b.gdl` — ID `ef2d6a47-…`, файл `88DE0EFA…` (до сохранения скопирован в `Home-b.as-generated.gdl`);
  - `Home-c-same-id-as-a.gdl` — `--id` от A, побайтово равен A; отличается от A только путём.
  A и B различаются только 36 символами `idField` (тест `ProjectsDifferOnlyInTheIdString`).
- Изменяемый параметр: `idField` (B против A); контроль — C с ID A.
- Последовательность: File → Close All (в GUI Designer оставались проекты прошлых прогонов, закрыты без сохранения) → открыть A, дождаться заголовка → B → C, каждый раз ждать заголовок; Verify для C, B, A; C — Save As `Home-c-saved.gdl`; B — Save (Ctrl+S) на месте; A — Save As `Home-a-saved.gdl`; Close All → открыть три сохранённых файла. Затем две проверки причины E-014: A и B с интервалом 0,8 с; две копии Full-Test-Project (`Full-Test-1/2.gdl`, `BA092E45…`, общий ID `2cb5058d-…`) с ожиданием загрузки.
- Фактический результат:
  - A и B открыты одновременно (`a-and-b-open.jpg`), **C тоже** — три проекта, у C тот же `idField`, что у открытого A (`a-b-c-open-same-id.jpg`).
  - Verify A, B, C — **0 ошибок, 0 предупреждений** (`home-a-verify-0-errors.jpg`, `home-b-verify-0-errors.jpg`).
  - После сохранения: `Home-a-saved.gdl` `F8EEA505…`, `Home-b.gdl` `DBA20C07…`, `Home-c-saved.gdl` `B0D774E3…`. Повторное открытие трёх файлов без `*` (`reopened-three-saved.jpg`).
  - Поля после сохранения (`gdl project`):

    | Файл | Действие | `versionInfoField` | `idField` | `buildPathField` |
    | --- | --- | --- | --- | --- |
    | A | Verify, Save As | 0.0.1 → 0.0.3 | `7abfa14d` → `fa5f4894` | `…\Project7abfa14d-…` |
    | B | Verify, Save | 0.0.1 → 0.0.2 | `ef2d6a47` без изменений | `…\Projectef2d6a47-…` |
    | C (= ID A) | Verify, Save As | 0.0.1 → 0.0.3 | `7abfa14d` → `eb5c727b` | `…\Projectc3e407ee-…` |

    Во всех трёх: `revisionDateField` = время сохранения (Kind Local), `creationDateField` не меняется, `buildStatusField` 1 → 0, `buildTypeField` 0 → 3, `previewImageStreamField` создан (Bitmap 10280 байт).
  - A и B с интервалом 0,8 с: открылся только A, B **молча потерян** (`race-second-request-lost.jpg`). Журнал исключений GUI Designer за это время пуст.
  - Full-Test-1 и Full-Test-2 с одинаковым ID, второй после загрузки первого: открыты оба (`full-test-1-and-2-same-id-open.jpg`). Копии после закрытия без сохранения не изменились.
- Вывод: Факт. (1) Совпадение `idField` **не мешает** открытию. Если открыт проект с тем же ID, GUI Designer молча выдаёт новому другой ID в памяти: папка сборки C — `Projectc3e407ee`, а не ID файла. Этим же объясняется `buildPathField` `ecf8fb97` при ID `60d08119` в E-012. (2) Save оставляет ID, Save As выдаёт новый. Версия: Save +1, Save As +2. (3) Наблюдение E-014 — потерянный запрос: одноэкземплярное приложение не обрабатывает аргумент, пока загружает предыдущий проект. Заголовок окна появляется раньше конца загрузки, поэтому между открытиями нужна пауза. (4) Генератор с ID-параметром прошёл Open → Verify 0/0 → Save/Save As → Reopen для двух проектов одновременно.
- Уверенность: высокая. Новый ID по умолчанию оставлен по сходству с Save As и для разных папок сборки, а не из-за открытия.
- Следующий эксперимент: E-016, поля PBProject по разделу 7.1.

### E-016 · Поля PBProject: ID, версия, дата, defaultPage, палитра, popup, Offline · 2026-12-17
- Вопрос: какие значения полей PBProject из раздела 7.1 GUI Designer принимает и что он с ними делает при Save?
- Гипотеза: строковые и служебные поля (`idField`, `versionInfoField`, даты) не проверяются. `defaultPageField` должен указывать на страницу. Пустые коллекции и палитру GUI Designer восстанавливает.
- Входные данные: `runs/2026-12-16-E-016/base-Home-a.gdl` = `Home-a.gdl` из E-015 (`80421C73…`). Каждый вариант — `gdl set base <out> <поле> <значение>`, **одно поле**:

  | Вариант | Изменение | SHA-256 файла |
  | --- | --- | --- |
  | 01-id-empty | `idField = ""` | `3974AAE6…` |
  | 02-id-text | `idField = "not-a-guid"` | `E38C5726…` |
  | 03-id-null | `idField = null` | `A0ABAF5D…` |
  | 04-version-null | `versionInfoField = null` | `9EA08C3D…` |
  | 05-version-text | `versionInfoField = "abc"` | `BD65F221…` |
  | 06-created-min | `creationDateField = DateTime.MinValue` | `FA389BF1…` |
  | 07-defaultpage-999 | `defaultPageField = 999` (страница 100 одна) | `D1E28650…` |
  | 08-palette-null | `paletteField = null` | `EE675162…` |
  | 09-popups-null | `popupPagesField = null` | `F2A3CF76…` |
  | 10-offline-true | `enableOfflineField = true`, страницы Offline нет | `B7099C96…` |

  `previewImageStreamField = null` не проверялся отдельно: в генераторе он уже null (E-005…E-015).
- Последовательность: каждый вариант открыт отдельно (аргумент командной строки, ожидание заголовка + 8 с) → снимок → Verify → закрыть без сохранения. Для 04, 05, 08, 10 — Save As `*-saved.gdl` и повторное открытие. Контроль: `base-Home-a.gdl` до и после.
- Фактический результат:

  | Вариант | Открытие | Страница | Verify | Save As → поле | Reopen |
  | --- | --- | --- | --- | --- | --- |
  | 01 `id ""` | да, `*` | **не отрисована** | 0/0 | — | — |
  | 02 `id` текст | да | да | 0/0 | — | — |
  | 03 `id null` | да | **не отрисована** (`03-id-null-blank-canvas.jpg`) | 0/0 | — | — |
  | 04 версия null | да | да | 0/0 | null (Save её не увеличивает) | без `*` |
  | 05 версия `abc` | да | да | 0/0 | `abc` | без `*` |
  | 06 `MinValue` | да | да | 0/0 | — | — |
  | 07 `defaultPage 999` | да | да, в Workspace Home не помечена как стартовая | **1 ошибка:** «No default page exists for this project. Go to Project Properties to set a default page.» (`07-verify-no-default-page.jpg`) | — | — |
  | 08 палитра null | да | да | 0/0 | null (не восстановлена) | без `*` |
  | 09 popup null | **нет, молча** (4 попытки, в том числе в пустом процессе и через File → Open, `09-not-opened.jpg`) | — | — | — | — |
  | 10 Offline true | да | да | 0/0 | `true`, страница Offline не добавлена | без `*` |

  Сохранённые файлы: `04-…-saved` `2323FDBC…`, `05-…-saved` `520B7855…`, `08-…-saved` `B86D0915…`, `10-…-saved` `5B4A49CD…`; Reopen — `reopened-four-saved.jpg`.
- Журнал исключений GUI Designer — `C:\Users\Public\Documents\Extron\GUI Designer\Log\ExceptionLog_<дата>.log`, KP-контейнер с одним текстовым файлом (копии в `gd-exception-logs/`). Для 09 каждый раз: `ArgumentNullException: Value cannot be null. Parameter name: collection` в `List.InsertRange` ← `PBProject.GetPagesAndPopups()` ← `RepairProjectManager.RepairOutsidePageBoudaryControls` ← `PBSystem.LoadProject`. Для 01 и 03 исключений нет.
- Побочные наблюдения:
  - Пустой или null `idField` **ломает отрисовку страниц во всём процессе**: после закрытия 01 контрольный base тоже открывается с пустой страницей. После File → Exit и запуска base рисуется, в том числе дважды подряд. В «отравленном» процессе Close All десяти проектов дал два `NullReferenceException` в `FormMain.set_ActiveView` (журналы 09:13).
  - Первый прогон 08 «не открылся» без исключения в журнале, повтор открыл его — снова потерянный запрос. Ожидание «заголовок + 3 с» недостаточно, «заголовок + 8 с» и пауза 3 с перед запуском работают.
  - Окно ошибок Verify (Build Manager со списком) не закрылось кликом по Close, закрылось Enter после клика по заголовку.
- Вывод: Факт.
  - `idField` — любая непустая строка; GUID не обязателен, но пустое и null недопустимы (страница не рисуется, процесс портится).
  - `versionInfoField` — любая строка или null; Save увеличивает только формат `x.y.z`, остальное оставляет.
  - `creationDateField` — любая дата.
  - `defaultPageField` обязан ссылаться на существующую страницу, иначе Verify даёт ошибку.
  - `paletteField` может быть null.
  - `popupPagesField` обязан быть списком, null делает проект неоткрываемым.
  - `enableOfflineField = true` без Offline Page допустим.
- Уверенность: высокая для открытия и Verify; для 01/03 причина пустой страницы — гипотеза (вероятно, ключ кэша отрисовки по ID проекта).
- Следующий эксперимент: оставшиеся поля 7.1 — `defaultLevelField`, платформа и размер экрана, `resourceSetField`, `projectFont`, `skinField`, `checksum`, `buildStatusField`/`buildTypeField`, null против пустых `pagesField`, `contactsField`, `popupPageGroupsField`.

### E-017 · Поля PBProject: уровень, платформа, ресурсы, шрифт, сборка, коллекции · 2026-12-17
- Вопрос: что GUI Designer делает с оставшимися полями PBProject из раздела 7.1: `defaultLevelField`, платформой и размером экрана, `resourceSetField`, `projectFont`, `checksum`, полями сборки, null против пустых коллекций?
- Гипотеза: объекты, которые нужны при загрузке (платформа, ресурсы, страницы), обязательны; служебные поля (`checksum`, статус сборки) не проверяются. Конкурирующая: GUI Designer восстанавливает отсутствующие объекты, как шрифтовые ресурсы (E-008).
- Входные данные: `runs/2026-12-17-E-017/base-Home-a.gdl` (= `Home-a.gdl` из E-015, `80421C73…`). Каждый вариант — `gdl set`, **одно поле**:

  | Вариант | Изменение | SHA-256 |
  | --- | --- | --- |
  | 11-defaultlevel-null | `defaultLevelField = null` | `2819D369…` |
  | 12-platform-null | `platformField = null` | `270F3329…` |
  | 13-platformtype-44 | `platformTypeField = 44` (тип 300M из Full-Test; объект платформы — 1025M) | `04C55B26…` |
  | 14-screen-width-320 | `screenSizeField.width = 320` | `71CE2E5D…` |
  | 15-resourceset-null | `resourceSetField = null` | `6CC58CF2…` |
  | 16-projectfont-null | `projectFont = null` | `005AD5CE…` |
  | 17-checksum-12345 | `checksum = 12345` | `1B79DEE5…` |
  | 18-buildstatus-0 | `buildStatusField = 0` (как после Verify) | `755E1976…` |
  | 19-buildtype-5 | `buildTypeField = 5` (как после Save and Build), сборки `.tgz4` нет | `FD8F3BD1…` |
  | 20-contacts-null | `contactsField = null` | `A39AF950…` |
  | 21-popupgroups-null | `popupPageGroupsField = null` | `6FF3F5A2…` |
  | 22-pages-null | `pagesField = null` | `8A153E0F…` |
  | 23-pages-size0 | `pagesField._size = 0` (список пуст, страница 100 вне размера) | `2C72E811…` |

- Последовательность, как в E-016: контроль base, затем каждый вариант отдельно → снимок → Verify → закрыть без сохранения. Save As для 13, 14, 16, 17, 20, 21 и повторное открытие. После варианта, который оставил проект наполовину загруженным, — File → Exit и новый запуск.
- Фактический результат:

  | Вариант | Открытие | Страница | Verify | Save As → поле | Reopen |
  | --- | --- | --- | --- | --- | --- |
  | 11 уровень null | да | да | **1 ошибка:** «Object reference not set to an instance of an object.», прогресс остановился (`11-verify-null-reference.jpg`) | — | — |
  | 12 платформа null | **нет.** Проект повис наполовину загруженным: в Workspace есть, без заголовка, страница пустая, Close не работает (`12-half-loaded.jpg`). Журнал: `NullReferenceException` в `FileDocument.SetCaption` ← `PBSystem.AddProject`. Понадобился File → Exit | — | — | — | — |
  | 13 тип 44 | да, заголовок «TLP Pro 1025M» (по объекту платформы) | да | 0/0 | 44 сохраняется | без `*` |
  | 14 ширина 320 | да | да, 1280 | 0/0 | 320; **ширина страницы Home в файле 1280 → 320**, контролы не тронуты | **`*`**: страница 320 px, контролы сдвинуты и сжаты внутрь (`14-saved-reopened-320.jpg`) |
  | 15 ресурсы null | **нет, молча.** Журнал: `NullReferenceException` в `PBSystem.a(PBProject, String&)` ← `LoadProject`. Процесс чистый | — | — | — | — |
  | 16 шрифт null | да | да | 0/0 | **заменён на Arial Black 18** | без `*` |
  | 17 checksum 12345 | да | да | 0/0 | 12345 сохраняется | без `*` |
  | 18 статус 0 | да | да | 0/0 | — | — |
  | 19 тип сборки 5 | да | да | 0/0 | — | — |
  | 20 контакты null | да | да | 0/0 | null сохраняется | без `*` |
  | 21 группы popup null | да | да | 0/0 | null сохраняется | без `*` |
  | 22 страницы null | **нет, молча.** Журнал: `NullReferenceException` в `RepairProjectManager.CleanModalPopupPageReference` ← `LoadProject` | — | — | — | — |
  | 23 страниц 0 | да, в Workspace проект без страниц | нет страниц | **1 ошибка:** «No default page exists…» (`23-verify-no-default-page.jpg`) | — | — |

  Сохранённые: `13-…-saved` `1C27F20B…`, `14-…-saved` `C8D99490…`, `16-…-saved` `7C261657…`, `17-…-saved` `F346A45B…`, `20-…-saved` `897D8F47…`, `21-…-saved` `452F1C4D…` (`reopened-six-saved.jpg`). Журналы исключений — `gd-exception-logs/`. Журнал 15:26:14 (`InvalidAsynchronousStateException` в `WindowResourceManager`) — выход из процесса после варианта 12.
- Сбой процедуры: в 16 диалог Save As открылся позже, чем был введён текст, и Enter ушёл в пустое поле. Имя введено повторно, дальше ожидание диалога — 4 с. В 19 клик не прошёл: курсор был сдвинут вручную, повтор удался.
- Вывод: Факт.
  - Обязательны для загрузки: `platformField`, `resourceSetField`, `pagesField` (null — отказ; платформа null к тому же портит процесс).
  - `defaultLevelField` обязателен для Verify.
  - `screenSizeField` — авторитетный размер страниц: Save записывает его в ширину и высоту страниц, при следующей загрузке GUI Designer сдвигает контролы внутрь. Значение должно совпадать с разрешением платформы.
  - `platformTypeField` не используется для заголовка и Verify; несовпадение с объектом платформы сохраняется как есть.
  - `projectFont` можно не задавать: GUI Designer подставляет Arial Black 18.
  - `checksum`, `buildStatusField`, `buildTypeField` на открытие и Verify не влияют.
  - `contactsField` и `popupPageGroupsField` могут быть null, а `popupPagesField` — нет (E-016).
  - Пустой `pagesField` открывается, но без страниц нет стартовой страницы, и Verify даёт ошибку.
- Уверенность: высокая. Для 13 и 19 не проверено влияние на Save and Build.
- Следующий эксперимент: структура графа — ID записей и разделяемые ссылки; для 13 и 19 — Save and Build.

### E-018 · Структура графа: ID записей NRBF · 2026-12-17
- Вопрос: требует ли GUI Designer определённой нумерации записей: плотной, по возрастанию, с корнем 1?
- Гипотеза: BinaryFormatter принимает любые уникальные ID. Конкурирующая: проверяется порядок или корень 1.
- Наблюдение до опыта (`gdl graph-stats`): у GUI Designer ID не возрастают по потоку (ссылки вперёд), положительные и отрицательные (value types) ID берутся из одного счётчика, корень #1 стоит сразу после библиотек. Генератор пишет корень #1 последней записью, остальные ID начиная с 6 тоже из общего счётчика.
- Входные данные: `runs/2026-12-17-E-018/base-Home-a.gdl` (`80421C73…`). Изменяемый параметр — схема положительных ID; отрицательные ID встроенных value types не меняются. Ссылки, `MetadataId` и корень в заголовке следуют за новой схемой (`gdl graph <in> <out> <вариант>`).

  | Вариант | Схема | SHA-256 |
  | --- | --- | --- |
  | 24-ids-dense | 1, 5, 6, 7… по потоку (без ID библиотек 2–4), корень #240 | `4791C65C…` |
  | 25-ids-gaps | 1000 + 37·i, корень #9732 | `F4036AB9…` |
  | 26-ids-reverse | 100000 − i, по потоку убывают, корень #99764 | `F8FEA112…` |
  | 24b-ids-mirror-one | исходные ID; строка текста Title #109 → #7 при существующем встроенном #−7 | `81F50F30…` |
  | 24c-ids-dense-no-mirror | как 24, но пропускает числа, занятые отрицательными ID; корень #408 | `00450BE9…` |
  | 24d-ids-mirror-class | исходные ID; PBColor цвета текста Title #71 → #7 при существующем #−7 | `A9F363B2…` |

- Последовательность: копия `…-saved.gdl` → Open → Verify → Ctrl+S → Close → Reopen.
- Фактический результат:

  | Вариант | Открытие | Verify | Save → Reopen |
  | --- | --- | --- | --- |
  | 24 плотная | **нет**: «Unable to open this project. Please verify that you are using the latest version of GUI Designer.» (`24-unable-to-open.jpg`), журнала исключений нет | — | — |
  | 25 с разрывами | да (`25-opened.jpg`) | 0/0 | `752939FC…`, без `*` |
  | 26 обратный порядок | да | 0/0 | `F1EA0605…`, без `*` |
  | 24b пара у строки | да | 0/0 | `3897580F…`, без `*` |
  | 24c плотная без пар | да | 0/0 | `E041CFF7…`, без `*` |
  | 24d пара у PBColor | **нет**, то же сообщение (`24d-unable-to-open.jpg`) | — | — |

  Тот же отказ повторился в E-021: `gdl set` выдал новой строке ID 419 при встроенном `ObjectTypeEnum#−419` корня (`failed-id-mirror/`).
- Вывод: Факт. Порядок, разрывы, величина ID и номер корня не важны. Отказ вызывает пара «объект n и встроенный value type −n». Для строки (24b) GUI Designer пару принял, для объекта-класса (24, 24d) и для строки в корне (E-021) — нет. Правило для writer: модули ID уникальны. BinaryFormatter так и пишет — один счётчик. `NrbfWriter` теперь отвергает такую пару, `gdl set` берёт новый ID как max|id| + 1.
- Уверенность: высокая для правила; причина допуска 24b не выяснена (не нужна — writer строже).
- Следующий эксперимент: E-019.

### E-019 · Структура графа: повтор метаданных классов · 2026-12-17
- Вопрос: обязателен ли `ClassWithId` для повторных объектов класса, или можно каждый раз писать полный `ClassWithMembersAndTypes`?
- Гипотеза: BinaryFormatter принимает оба вида. Конкурирующая: GUI Designer ожидает одно определение на класс.
- Входные данные: `base-Home-a.gdl`; `27-meta-repeat.gdl` (`E55A67C2…`): все 249 записей `ClassWithId` записаны полными определениями (23 класса определены повторно, вплоть до `ResourceTypeEnum` ×18). Изменяемый параметр — вид записи класса.
- Фактический результат: Open, Verify 0/0, Save (`0A634D66…`), Reopen без `*`. Сохранённый файл снова использует `ClassWithId` (GUI Designer пишет каждое определение один раз).
- Вывод: Факт. Повтор полного определения допустим; `ClassWithId` — форма GUI Designer, генератор пишет её и остаётся на ней.
- Уверенность: высокая.
- Следующий эксперимент: E-020.

### E-020 · Структура графа: разделяемые ссылки · 2026-12-17
- Вопрос: принимает ли GUI Designer общую строку и общий PBColor у двух контролов, и меняет ли правка одного другой после Save?
- Наблюдение до опыта: GUI Designer сам пишет общие строки (`""`, `"en-US"`, `"Arial"`), а в Full-Test-Project — 8 общих PBColor, 4 `PBResourceReferenceImage` и 4 `PBResourceReferenceBorder`. Генератор ничего не разделяет.
- Гипотеза: загрузка восстанавливает общий объект; правка через свойства заменяет объект и не трогает второй контрол. Конкурирующая: правка меняет общий PBColor на месте, и меняются оба.
- Входные данные: `base-Home-a.gdl`; изменяемый параметр — одна ссылка:

  | Вариант | Изменение | SHA-256 |
  | --- | --- | --- |
  | 28-share-string | имя шрифта состояния Normal у Mute → ссылка на строку «Arial» шрифта Title (#68), своя строка #121 удалена | `B471285C…` |
  | 29-share-color | цвет текста Normal у Mute → ссылка на PBColor #71 цвета текста Title (оба 247, 250, 255), свой #124 удалён | `80A5A6A7…` |

- Фактический результат:
  - 28: Open, Verify 0/0, Save (`A8D2C000…`), Reopen без `*`. В сохранённом файле общая строка осталась («Arial» ×2 дважды: своя пара GUI Designer и наша). Смену шрифта Title проверить не удалось: список Font в свойствах не открылся ни кликом, ни Alt+↓, ни двойным кликом, ввод текста не применяется. Строки .NET неизменяемы, поэтому распространение правки через общую строку невозможно по устройству.
  - 29: Open, Verify 0/0. Text Color у Title → 255, 0, 0: Title красный, Mute остался 247, 250, 255 и на холсте, и в Control States (`29-title-red-mute-unchanged.jpg`). Save (`40921F44…`): Title `FFFF0000`, Normal/Feedback/Pressed у Mute `FFF7FAFF`, общих объектов больше нет — GUI Designer заменил PBColor у Title новым объектом. Reopen без `*` (`reopened-six-saved.jpg`).
- Вывод: Факт. Общие строки и PBColor допустимы при загрузке, Verify и Save. Правка свойства в GUI Designer создаёт новый объект и не меняет второй контрол. Генератор по-прежнему пишет отдельные объекты: это проще для правки графа библиотекой (этап 08), где изменение общего объекта на месте изменило бы оба контрола.
- Уверенность: высокая для PBColor; для строки — по сохранению и неизменяемости, без правки в GUI Designer.
- Следующий эксперимент: E-021.

### E-021 · Save and Build: несогласованные поля сборки, `skinField` · 2026-12-17
- Вопрос: собирается ли проект с `platformTypeField = 44` при платформе 1025M (вариант 13 из E-017), с `buildTypeField = 5` без `.tgz4` (вариант 19) и с непустым `skinField`?
- Гипотеза: сборка берёт платформу из объекта, а поля сборки перезаписывает. Конкурирующая: несогласованный тип платформы ломает сборку.
- Входные данные: `13-platformtype-44.gdl` (`04C55B26…`), `19-buildtype-5.gdl` (`FD8F3BD1…`) из E-017; `30-skin-default.gdl` (`E0C113D2…`, `skinField = "Default"`, тип поля — строка); контроль `30b-appname-control.gdl` (`3557B457…`, `applicationName = "GUI Designer"`).
- Последовательность: копия `…-built.gdl` → Open → (для 30 Verify) → Save and Build (Ctrl+Shift+B) → разбор `.tgz4` → Reopen.
- Фактический результат:

  | Вариант | Сборка | После Save and Build | `layout.json` | Reopen |
  | --- | --- | --- | --- | --- |
  | 13 тип 44 | да, без сообщений | `1E407855…`, `.tgz4` 535 КБ; статус 0, тип 5; `platformTypeField` остаётся 44 | `Platform`: `PBTLP1025MPlatform`, `Type` 30, 60-1566-02, 1280×800 | без `*` |
  | 19 тип сборки 5 | да | `D6E85565…`, `.tgz4`; статус 0, тип 5 | как у Home-built | без `*` |
  | 30 skin «Default» | да; Verify 0/0 | `18D0EA13…`; `skinField` сохраняется | `"Skin": "Default"` | без `*` (`reopened-built.jpg`) |
  | 30b контроль | — (Verify 0/0, Save) | `FBF73129…` | — | без `*` |

  Первая попытка 30 и 30b дала «Unable to open» (`30-unable-to-open.jpg`): `gdl set` выдал новой строке ID 419 при встроенном #−419 — это пара из E-018, а не свойство `skinField`. После исправления `set` оба варианта открылись; неудачные файлы — `failed-id-mirror/`.
- Вывод: Факт. Сборка берёт тип платформы из объекта платформы, `platformTypeField` в пакет не попадает и сборке не мешает. `buildTypeField`/`buildStatusField` сборка перезаписывает (0 / 5). `skinField` — свободная строка, переносится в `layout.json` как `Skin`; влияние на панель не проверялось.
- Уверенность: высокая.
- Следующий эксперимент: фаза 4, инвентаризация ResourceSet (2.2a).

### Ворота фазы 3 · 2026-12-17
- [REQUIRED_FIELDS](REQUIRED_FIELDS.ru.md#структура-графа) — раздел «Структура графа» заполнен.
- Генератор соблюдает правила: тест `GeneratedGraphFollowsTheGuiDesignerGraphRules` (уникальные |id|, одно определение на класс, без общих объектов-классов); `NrbfWriter` отвергает пару n / −n (`WriterRejectsInvalidGraphs("mirrored-id")`). Вывод генератора не изменился: SHA эталона `5A5F756C…` прежний.
- `dotnet test` — 43/43 (было 41: +2). Round-trip 113 файлов из `.research/gdl` с новым writer — OK; варианты с парой n / −n отвергаются с понятной ошибкой.
- Уровень C: свежий `create-home` (`runs/2026-12-17-gate3/Home-gate3.gdl`, ProjectGCP `36D612BC…`) — Open, страница, Verify 0/0, Save (`867E38AE…`), Reopen без `*` (`Home-gate3-reopened.jpg`). **PASS сохраняется.**

### E-022 · Ресурсы: удаление неиспользуемых в копии Room-A · 2026-12-17
- Вопрос: откроет ли GUI Designer Room-A без ресурсов, на которые нет ссылок?
- Гипотеза: ресурсы без ссылок не нужны. Конкурирующая: GUI Designer требует ресурсы по умолчанию (`mIsDefault`) или конкретные имена.
- Входные данные: `base-Room-A.gdl` — копия Room-A (`9A01A4AB…`).
  - `31-rooma-prune-all.gdl` (`6DD474F8…`, 723029 байт): удалены все 69 ресурсов без ссылок, осталось 6 из 75.
  - `31b-rooma-prune-keep-defaults.gdl` (`460E2BCE…`, 1339289 байт): удалены 36, ресурсы с `mIsDefault` оставлены.
  - Правка: `gdl res-prune` (`GdlResources.RemoveUnused` + `NrbfCompactor`). Число ссылок до и после правки одинаковое (тест `RoomAWithoutUnusedResourcesIsSmallerAndConsistent`).
- Последовательность: копия `…-saved.gdl` → Open → Verify → Save → Close → Reopen.
- Фактический результат: оба варианта открываются (страница Home с Card, Title, Mute и Volume, шрифт Open Sans; `31-opened.jpg`), Verify 0/0 (`31-verify-0-0.jpg`), Save, Reopen без `*`. После Save GUI Designer вернул ресурсы по умолчанию: 8 изображений и Arial Black. В итоге 14 ресурсов, файл 1384086 байт (`F7234780…`). У 31b — 40 ресурсов, 1384940 байт.
- Вывод: Факт. Ресурсы без ссылок, в том числе по умолчанию, не нужны ни для открытия, ни для Verify и Save. Ресурсы по умолчанию GUI Designer при Save добавляет сам. Уверенность высокая.

### E-023 · Ресурсы: собственный PNG · 2026-12-17
- Вопрос: примет ли GUI Designer изображение, созданное без него?
- Гипотеза: `PBImageResource` + `Bitmap` с байтами PNG и размерами из заголовка — достаточно.
- Входные данные: `studio-bg.png` 1280×800 RGB, 107939 байт — сгенерирован скриптом, сторонних изображений нет. `base-Home-r.gdl` (`create-home`, ID `5b0f6f9e…`) → `32-home-png-bg.gdl` (`87F1E135…`): ресурс `studio-bg.png` и ссылка `PBControl+backgroundImageField` страницы Home.
- Последовательность: копия → Open → Verify → Save → Reopen.
- Фактический результат: PNG виден фоном страницы. В свойствах: Image «studio-bg.png [Image…]», Image Layout Native, Image Alignment Middle-Center (`32-opened-png-background.jpg`). Verify 0/0, Save, Reopen без `*`. После Save данные Bitmap перекодированы: 187761 байт вместо 107939. `sizeField` остался 107939.
- Вывод: Факт. Изображение, созданное без GUI Designer, принимается полностью. Байты PNG GUI Designer при Save не сохраняет — перекодирует. Уверенность высокая.

### E-024 · Ресурсы: собственный Border · 2026-12-17
- Вопрос: примет ли GUI Designer новую рамку с новым именем?
- Входные данные: `33-home-border-card.gdl` (`B115A9C3…`): `PBBorderResource` «studio-border-test» (форма 1, стиль 0, r30, t4), Card ссылается на неё.
- Последовательность: копия → Open → выбрать Card → Verify → Save → Reopen.
- Фактический результат: у Card свойство Border Type = «studio-border-test [Bord…]» (`33-card-border-type.jpg`). Verify 0/0, Save, Reopen без `*`. После Save рамка на месте.
- Вывод: Факт. Свою рамку GUI Designer принимает и показывает в свойствах. Уверенность высокая.

### E-025 · Ресурсы: свободный шрифт (OFL) · 2026-12-17
- Вопрос: примет ли GUI Designer встроенный свободный TTF? Хватит ли ссылки на шрифт без ресурса?
- Входные данные: Lato Regular, OFL-1.1, SHA-256 `d636e468…`, происхождение — в [RESOURCE_SYSTEM](RESOURCE_SYSTEM.ru.md#шрифты-и-лицензии).
  - `34-home-lato-title.gdl` (`B92822F3…`): ресурс «Lato Regular Bold Italic», шрифт Title → Lato.
  - `34b-home-lato-no-resource.gdl` (`4D63C7F1…`): шрифт Title → Lato без ресурса. Lato в системе не установлен.
- Последовательность: копия → Open → выбрать Title → Verify → Save → Reopen.
- Фактический результат: в обоих вариантах у Title Font = Lato (`34-title-font-lato.jpg`). Вариант 34 рисуется Lato (`34-title-zoom.jpg`), 34b — подставленным шрифтом (`34b-title-zoom.jpg`). Оба: Verify 0/0 (`34b-verify-0-0-lato-no-resource.jpg`), Save, Reopen без `*`. После Save у 34 ресурс Lato на месте. У 34b ссылка на отсутствующий «Lato Regular Bold Italic» остаётся, ресурс не появился.
- Вывод: Факт. Встроенный свободный TTF принимается и используется. Шрифт без ресурса GUI Designer молча подменяет, Verify об этом не сообщает — это недостаток. Уверенность высокая.

### E-026 · Ресурсы: preview bitmap · 2026-12-17
- Вопрос: может ли `previewImageStreamField` быть Bitmap, созданным без GUI Designer, или пустым Bitmap? Генерирует ли GUI Designer preview сам?
- Входные данные: `35-preview-png.gdl` (`690B3324…`, PNG 320×200, 502 байта), `35b-preview-empty.gdl` (`213EFD7B…`, Bitmap с пустым `Data`). Базовый null уже проверен (E-006, E-016).
- Последовательность: копия → Open → Verify → Save → Reopen.
- Фактический результат: оба варианта — Verify 0/0, Save, Reopen без `*`. После Save в обоих новый preview GUI Designer: 10280 байт, как и в вариантах с null. В варианте 32 со своим фоном preview — 148400 байт.
- Вывод: Факт. GUI Designer при каждом Save рисует preview заново и наш игнорирует. Studio preview не пишет (null). Уверенность высокая.

### Ворота фазы 4 · 2026-12-17
- [RESOURCE_SYSTEM](RESOURCE_SYSTEM.ru.md) готов.
- `runs/2026-12-17-gate4/Home-gate4.gdl` (`BC8EFD8E…`). Свежий Home, только свои ресурсы: фон `studio-bg.png`, `Slider Thumb` (свой PNG 40×40 RGBA), рамка `studio-card`, Lato у всех контролов, состояний и `projectFont`. Ссылок на отсутствующие ресурсы нет, round-trip OK.
- Уровень C: Open (`opened.jpg`), Verify 0/0 (`verify-0-0.jpg`), Save (`saved.jpg`), Reopen без `*` (`reopened.jpg`). **PASS.**
- После Save GUI Designer добавил 7 изображений по умолчанию, Arial и Arial Black — 9 неиспользуемых ресурсов на 1581 КБ. Наш `Slider Thumb` он оставил, свой не добавил. Preview сгенерирован, 150296 байт.
- Save and Build: GUI Designer спросил «To reduce file size, automatically remove unused Resource Library items during Save and Build?» (`build-optimization-dialog.jpg`). Выбрано Remove: удалена только наша неиспользуемая рамка `exui-border-card`, ресурсы по умолчанию остались. В `.tgz4` (942023 байта): `layout.json`, 9 PNG, `lato-regular.ttf` (побайтово исходный OFL-файл), `arial.ttf`, `ariblk.ttf`. Бегунок в пакете — `8.png` 26×26, белый круг GUI Designer (`tgz4-8-slider-thumb.png`); наш PNG `Slider Thumb` не используется ни в редакторе, ни в пакете.
- `dotnet test` — 48/48 (+5 в `ResourceTests`).

### Генератор Home: шрифт проекта · 2026-12-17
- Изменение: `HomeGenerator.CreateFile(spec, id, font: GdlFont)` встраивает свободный шрифт. Его используют все контролы, состояния и `projectFont`; ссылки на Arial нет. Без `font` вывод прежний (SHA эталона `5A5F756C…`). CLI: `create-home … --font <family> <file.ttf>`.
- Защита `GdlFont`: шрифт обязан заявлять свободную лицензию в таблице `name` (id 13/14: SIL OFL, Apache, Ubuntu Font Licence). Шрифты, где указаны Microsoft или Extron, отвергаются. Первая версия проверяла только copyright и пропустила Arial: там указан Monotype, а лицензия — «Microsoft supplied font». Файлы с Arial сразу удалены, проверка переведена на список разрешённых лицензий. Теперь Arial отвергается, Lato, Liberation Sans и Inter проходят.
- Файл: `runs/2026-12-17-font/Home-liberation.gdl` (`38F1CFE0…`), Liberation Sans 2.1.5 Regular (OFL-1.1, 410712 байт). 3 ресурса, ссылки на отсутствующие ресурсы: только `Slider Thumb`. Round-trip OK.
- Результат: Open — страница, шрифт «Liberation Sans» в свойствах (`opened.jpg`). 18.12: Verify 0/0 (`verify-0-0.jpg`), Save, Reopen без `*`. **PASS.**
- Тесты: 54/54.

### E-027 · Дублирующиеся поля: `leftField` · 2026-12-17…18
- Вопрос: какая из четырёх копий `leftField` определяет положение контрола и что GUI Designer пишет при Save?
- Входные данные: `40-mute-left-copies.gdl` (`7D9531B3…`) из `Home-liberation.gdl`. У Mute `leftField` 100, `PBControl+leftField` 200, `PBControlBase+leftField` 300, `PBDrawObject+leftField` 400 (было 112 во всех).
- Последовательность: копия → Open → выбрать Mute (через список объектов в панели свойств: Volume лежит сверху) → Verify → Save → Reopen.
- Фактический результат: Mute нарисован около x = 400 (`40-opened-mute-at-400.jpg`), в свойствах Left = 400 (`40-properties-left-400.jpg`). Verify 0/0. После Save все четыре копии равны 400. Reopen без `*`.
- Вывод: Факт. Главная копия геометрии — `PBDrawObject+…`. Остальные GUI Designer при Save перезаписывает её значением. Уверенность высокая.

### E-028 · Дублирующиеся поля: `userIdField` · 2026-12-18
- Вопрос: какую из трёх копий Control ID показывает и сохраняет GUI Designer?
- Входные данные: `41-mute-userid-copies.gdl` (`299718AB…`). У Mute `userIdField` 8201, `PBControl+userIdField` 8202, `PBControlBase+userIdField` 8203.
- Последовательность: копия → Open → выбрать Mute → Verify → Save → Reopen.
- Фактический результат: в свойствах ID = 8203 (`41-properties-id-8203.jpg`). Verify 0/0. После Save все три копии равны 8203, `idField` (Object ID) остался 103. Reopen без `*`.
- Вывод: Факт. Главная копия Control ID — `PBControlBase+userIdField`. Остальные Save перезаписывает. `gdl inspect` теперь читает эту копию. Уверенность высокая.

### E-029 · Значения по умолчанию: новый проект 1025M · 2026-12-18
- Вопрос: какие значения GUI Designer пишет у нового проекта и у объекта каждого типа?
- Последовательность: File → New (TLP Pro 1025M, Blank, шрифт проекта Arial по умолчанию) → Save As `00-new-1025m-empty.gdl` (`AC8F87ED…`) → на Page1 по одному объекту: Button, Level, Slider, Image, Label, Line, Shape, Date/Time; popup-страница через контекстное меню проекта (Add Popup Page); Popup Page Reference → Save As `01-new-1025m-all-types.gdl` (`524FAB95…`) → Verify.
- Фактический результат: оба файла читаются и пишутся побайтово (round-trip OK). Verify: 0 ошибок, 1 предупреждение — у Popup Page1 нет ссылок, ссылка не назначена (`verify-warning-popup-unreferenced.jpg`). Значения по классам — `01-defaults-by-class.txt`. Сводка — в [OBJECT_MODEL](OBJECT_MODEL.ru.md#значения-по-умолчанию-e-029).
- Сбой процедуры: инструмент на панели Controls остаётся выбранным после вставки, и следующий щелчок по холсту добавил вторую Popup Page Reference. Файл 01 был сохранён раньше, лишнюю ссылку я отменил, изменения не сохранял.
- Вывод: Факт. Эталон значений по умолчанию для 11 типов на 1025M получен из файла, записанного самим GUI Designer. Уверенность высокая.

### E-030 · Page по эталону E-029 · 2026-12-18
- Вопрос: принимает ли GUI Designer страницу генератора со значениями новой страницы 1.28.0.7 и меняет ли что-нибудь `mCreationFlags` (1666 против 2097154) в сборке?
- Сравнение страниц (`gdl dump`): страница генератора отличалась от эталона E-029 в шести полях, кроме значений макета (имя, ID, описание, фон, шрифт):

  | Поле | Эталон E-029 | Генератор (прототип) | Образцы (27 страниц) |
  | --- | --- | --- | --- |
  | `mCreationFlags` | 1666 | 2097154 | 2097154 у всех |
  | `mTemplateApplicationIDsField` | пустой `List<ulong>` | null | пустой ×25, null ×2 |
  | `backgroundImageField` | ссылка с пустым именем | null | null ×14, файл ×13 |
  | `borderColorField` | Transparent (27) | Color(0) | Color(0) ×14, 27 ×13 |
  | `buttonImageLayoutField` | 3 | 0 | 3 ×25, 0 ×2 |
  | `buttonImageKeyColorField` | null | прозрачный PBKeyColor | PBKeyColor у всех |

  Save в GUI Designer ни одно из этих полей не меняет: Home-liberation после Save сохранил все шесть значений прототипа. Изменился только `TLPImageID` страницы: −1 → 0.
- Изменение: `GdlDefaults.Designer` (CLI `create-home … --designer-defaults`) пишет эти шесть полей страницы как эталон; `GdlDefaults.Prototype` остаётся по умолчанию и сохраняет байты прототипа. Новый `gdl dump <file> <object>` — все поля объекта с вложенными для построчного сравнения.
- Входные данные (`runs/2026-12-18-E-030/`, шрифт Liberation Sans из прогона 17.12):
  - `50-page-designer.gdl` (`11655FBF…`) — страница по эталону; от эталона отличается только значениями макета;
  - `51-page-prototype.gdl` (`ED78E479…`) — та же страница со значениями прототипа, контроль для сравнения сборок.
  Round-trip OK у обоих.
- Последовательность: Open → свойства страницы → Verify → Save and Build → Reopen; то же для 51; сравнить `layout.json` из обеих сборок.
- Результат (полный контроль экрана, снимки в `runs/2026-12-18-E-030/`):

  | Шаг | 50, страница по эталону | 51, страница прототипа |
  | --- | --- | --- |
  | Open | без ошибок, исключений в журнале нет (`50-opened-page-properties.jpg`) | без ошибок |
  | Свойства страницы | Image `(none)` | Image пусто (`51-page-properties-image-empty.jpg`) |
  | Verify | 0/0 (`50-verify-0-0.jpg`) | 0/0 (`51-verify-0-0.jpg`) |
  | Save and Build | `C96A1E24…`, пакет `50-page-designer.tgz4` | `26360317…`, пакет `51-page-prototype.tgz4` |
  | Поля страницы после Save | не изменились, кроме `TLPImageID` −1 → 0 | то же: шесть значений прототипа сохранены |
  | Reopen | без `*`, файл не изменён (`50-reopened.jpg`) | без `*`, файл не изменён |

- Сборки: в обоих пакетах одинаковые 9 PNG и 3 TTF. `layout.json` отличается только `FileName`, `ID` и `RevisionDate`. Шесть полей страницы, включая `mCreationFlags`, в пакет для панели не попадают и на него не влияют.
- GUI Designer по-прежнему кладёт в пакет `arial.ttf` и `ariblk.ttf` из своих ресурсов по умолчанию, хотя контролы используют Liberation Sans. Замена этих шрифтов — задача разбора `.tgz4` (очередь, п. 3).
- Вывод: Факт. **Page — PASS.** GUI Designer принимает оба набора значений, Save их не выравнивает, сборка от них не зависит. Единственное видимое отличие — поле Image в панели свойств: `(none)` у ссылки с пустым именем и пустое у null. Для новых страниц библиотека пишет значения эталона (`GdlDefaults.Designer`): так страница не отличается от созданной в GUI Designer. Прототип остаётся по умолчанию, пока все типы не перейдут на эталон. Уверенность высокая.
- Побочная находка: в графе прототипа одна запись без ссылок — первый цвет рамки Label (`PBColor#81`), заменённый прозрачным. GUI Designer этот файл принимал (E-012). Режим Designer новых таких записей не добавляет (тест).

### E-032 · Три страницы из Studio · 2026-12-26
- Вопрос: принимает ли GUI Designer 1.28.0.7 файл генератора с несколькими страницами, в том числе с пустой?
- Входные данные: `runs/2026-12-26-E-032/Two-rooms.gdl` (`F46F4F9F…`), его записывает `desktop/Tests` с `--export` и `EXTRON_STUDIO_NATIVE_OUT`. Страницы Page 1 (кнопка, надпись), Audio (кнопка, ползунок, прямоугольник) и Empty без контролов. Control ID едины для всего проекта, страница запуска Page 1.
- Последовательность: Open → каждая страница → Verify → Save and Build → Reopen. В GUI Designer открыта копия `Two-rooms-gd.gdl`.
- 26.12.2026 проверено открытие Page 1. 02.01.2027 на новой копии `E032-review.gdl` проверены также кнопка, ползунок и прямоугольник на Audio и пустая белая Empty. Verify показал 0 ошибок и 0 предупреждений. После Save and Build в файле есть ProjectGCP и e032-review.tgz4 с верными CRC. При повторном открытии доступны все три страницы, на старте Page 1.
- Вывод. Для этого примера GUI Designer сохраняет порядок Page 1, Audio, Empty в ProjectGCP, стартовую страницу и все пары Object ID и Control ID. См. [протокол 06-011](../../history/06-011-pages-export.md).

<a id="e033"></a>
### E-033 · Смена панели и целые координаты · 27.12.2026

[Этап 09](../../EXTRON_RESEARCH_AND_IMPLEMENTATION_PLAN.ru.md#panel-conversion) · [Выводы для Studio](../../reference/STUDIO_TOOL_RESEARCH.ru.md#panel) · [Числа и SHA-256 файлов](E-033.json)

**Вопрос.** Меняются ли рамки при смене разрешения, сохраняются ли пропорции и восстанавливается ли геометрия при обратной смене? Windows, установленный GUI Designer 1.28.0.7. Без подключения к панели. Измерялись поля сохранённых файлов, масштаб отображения окна в расчёт не входит.

**Повторение.** Локальные файлы лежат в `.research/gdl/runs/` в папке `2026-12-26-E-033` (опыт закончился 27 декабря). За основу взят синтетический Home.gdl из E-003. В копии через [gdl.py](../../../tools/gdl_lab/gdl.py) изменены все одноимённые копии leftField, topField, widthField, heightField у четырёх контролов. Для воспроизведения достаточно выставить рамки из первого столбца на одной странице Home 1280 × 800. В Inside заменить только позицию слайдера на (712, 420). Номера объектов 101–104 по порядку таблицы, Control ID кнопки 8101, слайдера 8102. Копии Scale и Second до открытия побайтно совпадают.

1. Открыть рабочую копию Scale в 1025M. Выполнить два Ctrl+S без изменения модели, каждый раз сохранить снимок файла вне окна (Save1, Save2). Хеши различаются, рамки, номера и набор размеров шрифта совпадают.
2. F4 → Design → Type → TLP Pro 1022M → OK. Если окно свойств осталось открыто, убедиться в выбранном Type и закрыть через OK. Ctrl+S → 1022. Выполнить Verify (Ctrl+B), затем Save and Build → Built. Закрыть проект, открыть снова, Ctrl+S → Reopen. Сменить на 1025M, сохранить → Back, закрыть, повторно открыть и сохранить → BackReopen.
3. На Inside без промежуточного закрытия последовательно выбрать 1022M, 720M и 1022M. После каждого изменения снять копию сохранённого файла (Inside1, Inside2, Inside3). На свежей Second сразу выбрать 720M → Direct. До прямой проверки прогноз для ширины кнопки 108 против 107 через 1022M.

**Результат в пикселях.** В каждой ячейке X, Y, W, H. В последнем столбце другой старт слайдера, его координаты с Direct не сравнивать.

| Контрол | 1025M, вход | 1022M | 720M напрямую | 720M через 1022M, Inside2 |
| --- | --- | --- | --- | --- |
| Shape | 100, 80, 200, 100 | 80, 60, 160, 75 | 62, 48, 125, 60 | 62, 48, 125, 60 |
| Label | 301, 191, 201, 57 | 240, 143, 160, 42 | 188, 114, 125, 34 | 187, 114, 125, 33 |
| Button | 502, 191, 173, 67 | 401, 143, 138, 50 | 313, 114, 108, 40 | 313, 114, 107, 40 |
| Slider | 1039, 731, 241, 69 | 831, 548, 192, 51 | 649, 438, 150, 41 | 444, 252, 150, 40 |

- X подписи 301 × 0,8 = 240,8 → 240. Ширина 201 × 0,8 = 160,8 → 160. Пересчёт правого края дал бы 401 вместо наблюдаемого 400. У слайдера после первого уменьшения правый край 1023, нижний 599. В Inside1 все элементы помещались заранее, слайдер всё равно стал [569, 315, 192, 51].
- Прогноз симметричного увеличения опровергнут. Для Back ожидалось [501, 190, 172, 66], получено [401, 143, 138, 50]. У всех контролов Back и BackReopen совпадают с Reopen, Inside3 совпадает с Inside2. Уменьшение на втором шаге Inside шло от предыдущего разрешения 1024 × 600, хотя PBPage оставалась 1280 × 800.
- Все проверенные Object ID, userId и набор значений PBFont.pointSizeField прежние. Размеры бегунка в исходной копии 26 × 26, в 1022 — 51 × 51, Direct — 41 × 41, Inside2 — 40 × 40. Ширина дорожки 12. Исходный бегунок меньше высоты рамки. Универсальное правило размеров бегунка из этого случая не выводить.
- Verify для 1022M показал 0 ошибок и 0 предупреждений. После Save and Build в GDL присутствуют ProjectGCP и scale.tgz4, файл открылся. В 1022 после обычного Save размеры PBPage ещё старые, в Built и Reopen уже 1024 × 600. В Back и BackReopen страница осталась 1024 × 600 при платформе 1280 × 800. Между Verify и сборкой снимок не снимался, точный момент нормализации неизвестен.

**Граница доказательства.** Числа получены из ProjectGCP через Reader, для Built прочитана первая запись с проверкой длины и CRC. Сверены все копии полей геометрии. В 10 парах файлов проверены 40 рамок, включая контрольные сохранения и повторные открытия. Это проверка наблюдений в GUI Designer. Паритет Studio, содержимое tgz4 и работа на устройстве не проверялись.
