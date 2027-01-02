# CAMP — памятка для разработчиков и Codex

Этот файл действует на весь репозиторий. Прочитай его перед правками. Здесь хранится карта проекта и порядок совместной работы. Актуальные изменения смотри в Git, открытых задачах и pull requests (PR). Локальные правки другого разработчика не видны до публикации ветки.

## Как работать вдвоём

1. Перед изменениями проверь рабочую папку, текущую ветку и свежий main. Команды для PowerShell из корня репозитория

   ~~~powershell
   git status --short --branch
   git remote -v
   git fetch origin
   git log -8 --oneline origin/main
   git branch -r
   gh pr list --state open
   gh issue list --state open
   ~~~

   Если GitHub CLI недоступен, проверь [открытые PR](https://github.com/Communitybanned/Camp/pulls) и [задачи](https://github.com/Communitybanned/Camp/issues) в браузере. Если сеть недоступна, укажи, что видел только локальную историю.

2. Для каждой задачи выберите одного ответственного. В задаче или черновике PR укажите цель, затрагиваемые файлы и методы. Для параллельной работы на одном ПК используйте отдельные рабочие каталоги Git. Не переключайте ветку в каталоге, где работает второй Codex.
3. Для новой задачи из чистого каталога создай свою ветку от свежего main. Пример имени — `codex/alex-server-log`. Если уже работаешь в ветке задачи, продолжай в ней. Не сбрасывай, не прячь и не перезаписывай чужие изменения.
4. Как только есть первый рабочий коммит, опубликуй ветку и открой черновик PR, если автор задачи разрешил публикацию. Два локальных чата Codex не обмениваются контекстом. Если оба меняете один метод, согласуйте порядок до правок. При пересечении в `build.cmd` сохраните файлы обеих веток.
5. Перед передачей снова выполни `git fetch origin`. Посмотри, что добавил напарник и что меняешь ты

   ~~~powershell
   git log --oneline HEAD..origin/main
   git diff --stat HEAD...origin/main
   git diff --stat origin/main...HEAD
   git status --short
   git diff
   git diff --cached --check
   ~~~

   Первые два сравнения показывают новые коммиты и изменения main с точки расхождения. Третье показывает коммиты рабочей ветки. Незакоммиченные правки проверяй отдельно через `git diff` и `git diff --cached`. Для конкретного файла используй, например, `git log -5 --oneline -- Host.cs` и `git show <хеш> -- Host.cs`.
6. Добавляй в коммит только файлы задачи. Если main ушёл вперёд, согласуй пересечения и проверь объединённый код в своей ветке. Не применяй force push к общей ветке. Не выпускай новую версию из каждой параллельной задачи. Версию, тег и автообновление готовит один назначенный участник после объединения изменений.

### Шаблон передачи задачи в PR

~~~text
Задача и ссылка на Issue
Ветка и последний проверенный коммит
Что изменилось для пользователя
Файлы и методы, которые менялись
Есть ли пересечения с другими PR, изменения форматов или миграции
Какие проверки прошли и как повторить
Что осталось непроверенным и кто продолжает
~~~

При передаче незавершённой задачи укажи ссылку на ветку или PR. Обновляй эту карту при переносе модулей, изменении сборки или правил хранения данных. Не веди здесь общий журнал каждого коммита — он быстро устаревает и создаёт конфликты.

## Архитектура и данные

Windows x64, C# WinForms, .NET Framework. Основной класс `partial class Camp` распределён по файлам в корне. Встроенный компилятор Framework вызывается из `build.cmd`, список исходников и ресурсов задан явно. Новый файл C# добавь в эту команду. Ориентируйся на синтаксис существующего кода. Базовый язык интерфейса — русский. Для новых подписей добавляй строки в Languages.txt в порядке ru|en|es|pt|de|zh. Сохраняй подстановки и проверяй размеры кнопок.

- Вход — `Camp.cs`, метод `Main`. Рабочий каталог устанавливается рядом с EXE. Конструктор вызывает `ReadVisuals` и `SetupUi`. При показе окна запускаются уведомления, Discord и проверка обновлений.
- **Сборка лобби и сборка сервера могут отличаться.** Клиент берётся из `packs.Text` и `Client` в `Camp.cs`. Для вкладки сервера используй `HostPack` и `HostRoot` из `ServerChoice.cs`. Для уже запущенного процесса проверь `managedRoot` в `Host.cs`.
- Клиент — `Packs/<имя>/client/`, моды — `mods/`, одиночные миры — `saves/`, требования — `config/camp-runtime.txt`. Снимки настроек и модов — `Packs/<имя>/snapshots/`. Снимок сборки не заменяет копию мира.
- Серверный путь определяет `ServerRoot(name)`. Возможны `Packs/<имя>/server/`, `Server/Riftborn/` и `Server/`. Выбор мира определяется через `server.properties` и `Worlds.cs`. Копии лежат в `CampBackups/` соответствующего сервера.
- `.camp/` хранит локальное состояние, временные файлы и результаты сборки. Его содержимое на другом ПК может отсутствовать. Не делай локальные утилиты из этой папки зависимостью проекта.

## Карта исходников

| Задача | Куда смотреть |
|---|---|
| Языки интерфейса | Languages.cs — Tr, SelectLanguage, Literal для пользовательских имён. Словарь Languages.txt встроен в EXE, выбор хранится в .camp/language.txt. Это не перевод модов. |
| Навигация и обновление экрана | Dashboard.cs — SetupUi, Navigate, SwitchPage, RefreshHome. Lobby.cs — шапка, обложки, гардероб |
| Темы, окна и анимация | Theme.cs — UpdatePoster, RefreshPosters. DialogTheme.cs — Popup. Visuals.cs — Appearance, Transition, Notices. Experience.cs — масштаб и обучение. Studio.cs — фон и кэш |
| Библиотека и профили | Library.cs — карточки. Profiles.cs — Platform.Read, Runtimes, NewProfile. Bundles.cs — импорт папки, обложки и выбор раздачи. ManifestImport.cs — манифесты и загрузки |
| Снимки, копирование и удаление | Workbench.cs — ToolsFor, Snapshot, RestoreSnapshot. PackBin.cs — CheckIdle, ArchivePack и корзина |
| Запуск клиента | Launch.cs — LaunchGameAt, RunClient. Repair.cs — PrepareGame. LoaderRuntime.cs — Java и загрузчики. Tuning.cs — производительность, графика и трей. Профили Platform.External экспортируются через Inspector.cs в Prism |
| Моды и диагностика | Camp.cs — LoadMods. ModReview.cs — метаданные JAR. Analysis.cs — ScanPack, Analyze. ControlCenter.cs — Preflight. Inspector.cs — Workshop, CrashHint, сравнение и экспорт |
| Каталог и обновления модов | Market.cs — MarketSearch, BatchInstall. Catalog.cs — Browse, ResolveMod. Collection.cs — PlanMods, InstallPlan, ToggleFiles |
| Создание сервера | ServerChoice.cs — выбор сборки. ServerModes.cs — свой сервер или подключение. ServerGuide.cs — мастер. ServerSetup.cs — SetupServer, WithFlight |
| Процесс и администрирование | Camp.cs — BeginHost. Host.cs — OpenConsole, Pump, SendLine, FinishedHost. Admin.cs — параметры и разбор журнала. ControlCenter.cs — панель. ServerTools.cs — измерения и расписание |
| Миры | Worlds.cs — WorldGuard, SetWorld, резервные копии. LocalWorlds.cs — одиночные миры и импорт ZIP. Sessions.cs — проверка версии мира и статистика |
| Обмен сборками | Bundles.cs — FriendPage. Sync.cs — Publish, Receive, Swap и перечень parts. Delta.cs — передача изменений. Countdown.cs — оценка времени |
| Настройки и активность | Adventure.cs — Settings, Diagnose, адрес сервера. Activity.cs — TrackPlay и ActivityCenter. Discord.cs — StartPresence и DiscordSettings |
| Скины и персонаж | Avatar.cs — отрисовка. Skins.cs — выбор и обмен. SkinBridge.cs и SkinLink/ — интеграция с модом |
| RIFTBORN и перевод | Installer.cs, RiftPatch.cs, Riftborn.files, Riftborn.ru — установка и исправления. Localize.cs и Russian/ — локализация |
| Обновление самого Camp | Updates.cs — AssemblyVersion, Latest, PrepareVerified, ReplaceAndStart. build.cmd — ресурсы EXE. release.ps1 — упаковка |

Для быстрого поиска в отслеживаемых исходниках используй `git grep -n "HostRoot" -- "*.cs"`. Файлы в Tests/ относятся к проверкам, даже если их имя совпадает с исходником в корне.

## Сборка и проверки

Из корня в Windows PowerShell

~~~powershell
.\build.cmd release
if ($LASTEXITCODE) { throw 'Ошибка сборки Camp' }
.\Tests\Release.ps1
~~~

- Команда с параметром `release` собирает `.camp/release/Camp.exe`. Без параметра она пишет `Camp.exe` в корень и может заменить рабочий лаунчер.
- `Tests/Release.ps1` повторно собирает пакет, проверяет версию, содержимое архива и SHA-256, запускает `Tests/Profiles.cs`, `Tests/Worlds.cs`, затем `--test`, `--ui-test`, `--sync-test` в отдельном каталоге. Скрипт ничего не публикует.
- Для интерфейса проверь изменённые окна вручную. Для сервера используй тестовые миры и разные профили лобби и сервера. Отдельно укажи, проверены ли реальный вход второго игрока, Discord или сетевое обновление.
- Для выпуска согласуй `AssemblyVersion("X.Y.Z.0")` в `Updates.cs`, первые строки `README.md` и `Прочти.txt`, тег `vX.Y.Z`. В GitHub Release идут `.camp/release/CampFriends.zip` и `.camp/release/CampUpdate.json`. Внутри ZIP должны быть только `Camp.exe` и `Прочти.txt`.

## Что беречь

Не коммить игровые папки, миры, логи, коды раздачи, адреса игроков, токены, ключи и локальные настройки. Проверяй состав коммита и архива отдельно от .gitignore. Не запускай тесты на живом мире. Перед операциями с мирами сохраняй проверки блокировок и путей. Изменения форматов обмена и обновления проверяй на совместимость с предыдущей версией.
