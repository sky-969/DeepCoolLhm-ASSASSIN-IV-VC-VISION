# DeepCool ASSASSIN IV VC VISION — Lightweight Windows Monitor

Лёгкая нативная утилита на C# (.NET 8) для вывода телеметрии процессора на встроенный дисплей кулера **DeepCool ASSASSIN IV VC VISION** (`VID 0x3633`, `PID 31` / `15`) под Windows 10/11 — полная замена громоздкого официального ПО **DeepCreative** (которое работает на движке Chromium, потребляет ~300 МБ ОЗУ и склонно к сбоям кэша в `%AppData%`).

## Особенности и отличия от аналогов
* **Минимальное потребление ресурсов:** работает как один тихий фоновый процесс (~25 МБ ОЗУ и ~0% нагрузки на ЦП), без окон и трея.
* **Точные аппаратные датчики:**
  * **Температура (`°C`):** точный датчик кристалла `Core (Tctl/Tdie)` через `LibreHardwareMonitorLib`.
  * **Энергопотребление (`W`):** реальное потребление пакета `CPU Package Power` в ваттах.
  * **Частота (`GHz`):** максимальная текущая частота среди всех ядер (`Max Core Clock`).
  * **Нагрузка (`%`):** читается напрямую из ядра Windows через `pdh.dll` (`\Processor Information(_Total)\% Processor Utility`), благодаря чему процент загрузки **1-в-1 совпадает с Диспетчером задач Windows 11**.
* **Восстановление после сна:** автоматически переподключается к USB HID-устройству кулера после выхода ПК из спящего режима.

---

## Требования
* Windows 10 / Windows 11 (x64)
* [.NET 8 SDK](https://microsoft.com) (для сборки из исходников)
* Права администратора (необходимы драйверу `LibreHardwareMonitorLib` для чтения MSR-регистров процессора)
* Официальная утилита **DeepCreative** должна быть закрыта или удалена, чтобы не занимать USB HID-порт кулера.

---

## Быстрая сборка и установка

1. Клонируйте репозиторий или скачайте исходники в любую папку (например, `C:\Tools\DeepCool\src`):
   ```powershell
   git clone [https://github.com](https://github.com/sky-969/DeepCoolLhm-ASSASSIN-IV-VC-VISION?tab=readme-ov-file)
   cd deepcool-assassin4-vision-windows
   ```

2. Соберите готовый исполняемый файл в папку `C:\Tools\DeepCool` (выполните в **PowerShell от имени администратора**):
   ```powershell
   dotnet publish -c Release -r win-x64 --self-contained false -o "C:\Tools\DeepCool"
   ```

3. Добавьте папку в исключения Защитника Windows (чтобы встроенный драйвер `LibreHardwareMonitor` не блокировался при сканировании):
   ```powershell
   Add-MpPreference -ExclusionPath "C:\Tools\DeepCool"
   ```

4. Создайте скрытый запускатор без окна консоли и добавьте задачу в Планировщик заданий для автоматического старта при входе в систему:
   ```powershell
   'Set WshShell = CreateObject("WScript.Shell") : WshShell.Run """C:\Tools\DeepCool\DeepCoolLhm.exe""", 0, False' | Out-File -FilePath "C:\Tools\DeepCool\start.vbs" -Encoding ASCII
   schtasks /create /tn "DeepCoolDisplay" /tr "wscript.exe C:\Tools\DeepCool\start.vbs" /sc onlogon /rl highest /f
   schtasks /run /tn "DeepCoolDisplay"
   ```

---

## Управление и удаление

* **Запустить вручную:**
  ```powershell
  schtasks /run /tn "DeepCoolDisplay"
  ```
* **Остановить:**
  ```powershell
  schtasks /end /tn "DeepCoolDisplay"
  taskkill /F /IM DeepCoolLhm.exe
  ```
* **Полное удаление с ПК:**
  ```powershell
  schtasks /end /tn "DeepCoolDisplay" 2>\$null
  schtasks /delete /tn "DeepCoolDisplay" /f
  taskkill /F /IM DeepCoolLhm.exe 2>\$null
  sc.exe stop LibreHardwareMonitorLib 2>\$null
  sc.exe delete LibreHardwareMonitorLib 2>\$null
  Remove-MpPreference -ExclusionPath "C:\Tools\DeepCool" 2>\$null
  Remove-Item -Path "C:\Tools\DeepCool" -Recurse -Force
  ```
