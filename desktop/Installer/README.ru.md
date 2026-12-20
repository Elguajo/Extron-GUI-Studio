# Установщик Windows x64

Установщик помещает Studio в `%LOCALAPPDATA%\Programs\Extron GUI Studio`, создаёт ярлык в меню «Пуск», предлагает ярлык на рабочем столе и регистрирует удаление в Windows. В сборку входит .NET 10 Desktop Runtime. Внешний ExporterKit устанавливается отдельно при необходимости A/B-проверки.

## Сборка

Нужны .NET 10 SDK x64, PowerShell 7 и [NSIS 3.13](https://nsis.sourceforge.io/Download). Из корня репозитория:

```powershell
.\desktop\Installer\build.cmd
```

Скрипт сначала проверяет каталог `TOOLS` рядом с репозиторием (`D:\DEV\TOOLS` на рабочей машине).

- `powershell\pwsh.exe`
- `dotnet\dotnet.exe`
- `nsis-3.13\makensis.exe`

Если нужного инструмента нет в `TOOLS`, используются `PATH` или стандартные каталоги установки Windows. Явные параметры `-Dotnet` и `-MakeNSIS` позволяют указать другие пути. Параметр `-Version` задаёт версию установщика, по умолчанию `0.3.0-preview`.

Для проверки выбранных путей и версий без сборки выполните `.\desktop\Installer\build.cmd -CheckTools`.

Результат — `build/Installer/Extron-GUI-Studio-Setup-0.3.0-preview.exe`. Для установки без окна мастера используется `/S`. Установщик для текущего пользователя регистрируется в Windows и при обновлении запускает предыдущий штатный деинсталлятор. Деинсталлятор удаляет файлы, ярлыки и запись программы, созданные установщиком. Установщик локальной тестовой сборки не подписан.

Лицензии библиотек OpenTK и GLWpfControl сохранены из исходников версий [4.9.4](https://github.com/opentk/opentk/tree/4.9.4) и [4.3.6](https://github.com/opentk/GLWpfControl/tree/4.3.6). Скрипт также включает лицензии зависимостей и среды .NET из использованных NuGet-пакетов.
