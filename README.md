# LEDOVCOMP PC Doctor v2.0

> **Портативная Windows-утилита (.exe)** для выездной диагностики, лечения и оптимизации ПК в стиле Windows 11 Fluent Design с «ручным мостом» к **Google Gemini**.

## 1. Что нового в v2.0
* **Современный интерфейс (Windows 11 Fluent Design)**: тёмный заголовок окна (DWM), боковая навигация с индикатором этапов, круговой индикатор **Health Score (0–100)**, структурированные таблицы диагностики вместо сплошного текста, цветные бейджи риска (`LOW`/`MEDIUM`/`HIGH`), тонкие скроллбары и всплывающие Toast-уведомления вместо `MessageBox`.
* **Исправлены критические баги v1.0**: зарегистрирована кодировка `CP866` (`CodePagesEncodingProvider`), устранён deadlock в `RunProcessAsync`, добавлена защита от Command Injection через `ArgumentList` + regex-валидацию, починены скроллбары и разблокировка кнопки выполнения, добавлен `Dispose()` для хендлов процессов и сканирование 32-битной автозагрузки (`WOW6432Node`).
* **Реальное сравнение «Было / Стало» и PDF**: после выполнения плана программа делает контрольный пост-замер свободного места, Temp, автозагрузки, RAM и Health Score, а также умеет экспортировать HTML-отчёт в **PDF** через встроенный Microsoft Edge.
* **Новые инструменты мастера**:
  * **Профили промптов** (*Общий*, *Игровой ПК*, *Офис / 1С и Бухгалтерия* с защитой 1С, КриптоПро и HASP).
  * **Быстрые утилиты (Offline-режим)** — 8 типовых операций в 1 клик без ИИ.
  * **Карантин и откат** — восстановление файлов из карантина в 1 клик и быстрый доступ к бэкапам.
  * **Диагностика ноутбуков и BSOD** — процент износа аккумулятора, дампы `C:\Windows\Minidump`, топ процессов по CPU.

## 2. Сборка компактного портативного `.exe`

В `LedovCompDoctor.App.csproj` уже включены сжатие (`EnableCompressionInSingleFile=true`), обрезка лишних локализаций (`ru;en`) и отключение отладочных символов в Release (~55–65 МБ вместо ~160 МБ):

```powershell
dotnet publish src/LedovCompDoctor.App/LedovCompDoctor.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Если на целевых ПК установлен **.NET 8 Desktop Runtime**, можно собрать микро-версию (~1–2 МБ):
```powershell
dotnet publish src/LedovCompDoctor.App/LedovCompDoctor.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish-lite
```

## 3. Белый список действий (16 операций)
1. `quarantine_file` — перемещение файла в `%SystemDrive%\LedovComp_Quarantine\` (с блокировкой System32/SysWOW64).
2. `remove_startup_entry` — бэкап `.reg` и удаление из x64/x86 веток Run/RunOnce и папок Startup/CommonStartup.
3. `disable_scheduled_task` — отключение задачи планировщика.
4. `disable_service` — остановка (`ServiceController`) и перевод сторонней службы в `Disabled` с защитой системных служб.
5. `clean_hosts_file` — бэкап и сброс `hosts`.
6. `run_adwcleaner_clean` — лечение через `tools\adwcleaner.exe` (при наличии).
7. `run_defender_quick_scan` — экспресс-сканирование Microsoft Defender.
8. `optimize_disk` — TRIM для SSD или дефрагментация для HDD.
9. `clean_temp_files` — очистка `%TEMP%`, `Windows\Temp`, Корзины и `SoftwareDistribution\Download`.
10. `clear_browser_cache` — очистка кэша Chrome/Edge/Yandex без удаления паролей и куки.
11. `reset_network_stack` — сброс DNS, Winsock и TCP/IP.
12. `repair_system_files` — `DISM /RestoreHealth` + `sfc /scannow`.
13. `set_power_plan` — «Высокая производительность» / «Сбалансированная».
14. `update_drivers_wu` — поиск, загрузка и установка драйверов через Windows Update.
15. `winget_install_or_upgrade` — тихое обновление/установка ПО по проверенному Package ID.
16. `restart_print_spooler` — очистка очереди печати и перезапуск Spooler.
