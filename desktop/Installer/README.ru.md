# Установщик Windows x64

Установщик помещает Studio в `%LOCALAPPDATA%\Programs\Extron GUI Studio`, создаёт ярлык в меню «Пуск», предлагает ярлык на рабочем столе и регистрирует удаление в Windows. В сборку входит .NET 10 Desktop Runtime. Внешний ExporterKit устанавливается отдельно при необходимости A/B-проверки.

## Сборка

Нужны .NET 10 SDK x64, PowerShell 7 и [NSIS 3.13](https://nsis.sourceforge.io/Download). Из корня репозитория:

```powershell
pwsh -File desktop/Installer/build.ps1 -MakeNSIS 'C:\Path\To\NSIS\makensis.exe'
```

Если SDK находится вне `PATH`, передайте его CLI через `-Dotnet`. Параметр `-Version` задаёт версию установщика, по умолчанию `0.3.0-preview`.

Результат — `build/Installer/Extron-GUI-Studio-Setup-0.3.0-preview.exe`. Для установки без окна мастера используется `/S`. Установщик для текущего пользователя регистрируется в Windows и при обновлении запускает предыдущий штатный деинсталлятор. Деинсталлятор удаляет файлы, ярлыки и запись программы, созданные установщиком. Установщик локальной тестовой сборки не подписан.

Лицензии библиотек OpenTK и GLWpfControl сохранены из исходников версий [4.9.4](https://github.com/opentk/opentk/tree/4.9.4) и [4.3.6](https://github.com/opentk/GLWpfControl/tree/4.3.6). Скрипт также включает лицензии зависимостей и среды .NET из использованных NuGet-пакетов.
