# WFAS_Calculations — единая схема распространения Update 3.0

WFAS_Calculations остаётся независимым продуктом со своими исходниками, Bootstrap, Loader, настройками, AddInId и версиями.

- Одна каноническая ветка main; Alpha/Stable branches и каналы отменены.
- Один поток публикации из принятого main. Версии Calculations, Tools и PBCord независимы.
- ToolsRegistry использует статусы Stable, Experimental, Service и Retired. Stable — статус функции, не канал.
- Update 3.0 — channel-free контракт; GitHub Releases и согласованная сетевая папка — источники одного package contract.
- Переход с Update 2.x выполняется чистой установкой при закрытом Revit. Старое хранилище не мигрируется.
- Первоначальная установка сотрудником — через CMD с заданным администратором сетевым путём. Не требовать BAT/EXE/PowerShell, Git, SDK или Developer Center.
- Проверять продукт, версию, Revit year, allowlist, SHA256, совместимость и точные артефакты.
- Hot Update Simple только при совместимом payload и безопасном idle; иначе next-start.
- Текущий кандидат 0.6.8 проходит Update 2 build CI 4/4. Update 3 first-install CMD pipeline для Calculations отсутствует и является блокером.
- Никакая публикация/массовая установка не разрешена до практической приёмки и решения владельца.
