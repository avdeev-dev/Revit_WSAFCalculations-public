WFAS_Calculations 0.7.0 — WFAS Update 3 CMD first-install candidate
Revit 2024–2027

Назначение
Первоначальная установка WFAS_Calculations через штатную командную строку Windows. В комплекте нет запускаемого установочного сценария, отдельного EXE, PowerShell, Git или .NET SDK.

Размещение на сервере
Распакуйте содержимое этого комплекта целиком в:
  \\SERVER\WFAS\InitialInstall\Revit__REVIT_YEAR__\WFAS_Calculations\
Для остальных комплектов используйте каталоги соответствующих годов в той же структуре. Не объединяйте PAYLOAD разных продуктов.

Установка сотрудником
1. Закройте все процессы Revit.
2. Откройте CMD без повышения прав.
3. Откройте CMD-INSTALL-RU.txt и укажите фактический сетевой корень. Год Revit уже задан в комплекте — проверьте его по revit_version.txt и BUILD_INFO.txt.
4. Вводите команды по одной строке; после каждой команды проверяйте результат. При STOP, ERROR или ошибке копирования остановитесь.
5. Инструкция проверяет наличие существующего WFAS_Calculations, его Update2/Update21/Update3 store и глобальной установки. Она ничего не удаляет и не перезаписывает.
6. Файлы сначала копируются в staging внутри пользовательского Addins. WFAS_Calculations.addin перемещается последним.
7. Запустите Revit нужного года. Bootstrap проверит seed descriptor/archive и создаст локальное хранилище Update3.

Состав
- PAYLOAD/WFAS_Calculations.addin
- PAYLOAD/WFAS_Calculations/WFAS.Calculations.Bootstrap.dll
- PAYLOAD/WFAS_Calculations/seed.zip
- PAYLOAD/WFAS_Calculations/seed-release.txt
- SHA256SUMS.txt, BUILD_INFO.txt и инструкции.

Контроль целостности
SHA256SUMS.txt содержит хэши каждого файла комплекта, кроме самого файла контрольных сумм. Если корпоративная политика разрешает certutil.exe (штатный компонент Windows), используйте команды из CMD-INSTALL-RU.txt и сравните результаты с SHA256SUMS.txt. Если запуск certutil запрещён, не обходите это ограничение: проверку выполняет администратор на доверенном сервере.

Статус
Это Update 3 first-install candidate. EmployeeRollout=false сохраняется до завершения корпоративной и межверсионной приёмки. CI и хэши не заменяют практическую проверку Revit. Revit 2024 — первоочередная цель практической приёмки; Revit 2025–2027 требуют отдельных проверок. До получения результатов реального запуска на рабочем компьютере пакет не считается принятым.
