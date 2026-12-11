# Модель розгортання `EventOrganizer` (`v2.1.0`)

Цей документ описує фізичну топологію розміщення компонентів випуску **`EventOrganizer v2.1.0`** (коміт `a83e0ff`, архів `event-organizer-2.1.0.zip`) відповідно до інструкції запуску [`docs/release/deployment-guide.md`](../release/deployment-guide.md).

![UML-діаграма розгортання EventOrganizer v2.1.0](../images/deployment-diagram.svg)

* Вихідний код діаграми у форматі Mermaid: [`model/deployment-diagram.md`](../../model/deployment-diagram.md).

## 1. Вузли розгортання, середовища виконання та артефакти

Пакет `event-organizer-2.1.0.zip` зібрано у режимі **framework-dependent** під **.NET 9.0** без включення файлів вихідного коду `src/` та без попередньо створеного файлу бази даних (`*.db*`).

| Вузол / середовище на діаграмі | Стереотип UML | Розташування | Артефакти та призначення |
|---|---|---|---|
| **Локальний комп’ютер користувача** | `«device»` | Windows 10/11, macOS або Linux | Цільовий вузол виконання з попередньо встановленими `.NET 9.0 Runtime` та `ASP.NET Core 9.0 Runtime`. |
| **Клієнтський процес** | `«executionEnvironment»` | Каталог `app/client/` | **`EventOrganizer.Client.dll`** — консольний клієнт, який виконує демонстраційний сценарій `UC-07` зверненнями до REST API сервера. |
| **Веббраузер користувача** | `«executionEnvironment»` | Локальна ОС | Chrome, Firefox або Edge; взаємодіє з вебінтерфейсом Razor Pages за адресою `http://127.0.0.1:5080/`. |
| **Серверний процес** | `«executionEnvironment»` | Каталог `app/server/` | **`EventOrganizer.Api.dll`** (вбудований вебсервер Kestrel), **`wwwroot/`** (інтерфейс Razor Pages) та нативні бібліотеки **`runtimes/.../e_sqlite3`**. |
| **Ізольований каталог даних** | `«storage»` | Каталог `data/` (окремо від `app/`) | **`eventorganizer.db`** — файл реляційної БД SQLite із журналом транзакцій WAL (`-wal` / `-shm`), ізольований від виконуваних файлів програми. |

## 2. Конфігурація мережевих адрес і змінних середовища

Узгодження між діаграмою розгортання та інструкцією запуску забезпечується трьома змінними середовища:

| Змінна середовища | Вузол-споживач | Значення за інструкцією | Призначення |
|---|---|---|---|
| `ASPNETCORE_URLS` | `EventOrganizer.Api.dll` | `http://127.0.0.1:5080` | Задає локальний інтерфейс і порт прослуховування HTTP-сервера Kestrel (для `/`, `/api/*` та `/health`). |
| `ConnectionStrings__DefaultConnection` | `EventOrganizer.Api.dll` | `Data Source=.../data/eventorganizer.db` | Вказує шлях до файлу БД SQLite в окремому каталозі `data/` (напр. `C:\release-test\data\eventorganizer.db` або `$HOME/release-test/data/eventorganizer.db`). |
| `API_BASE_URL` | `EventOrganizer.Client.dll` | `http://127.0.0.1:5080` | Базовий URL серверного API для консольного клієнта (перевизначає типове значення `http://localhost:5076`). |

## 3. Ізоляція даних, персистентність і особливості відкату (`v2.0.0`)

1. **Відокремлення коду від даних:** каталоги `app/` (містить `server/` і `client/`) та `data/` (містить `eventorganizer.db`) розділені, щоб оновлення або заміна пакета застосунку не зачіпали збережені дані користувачів.
2. **Автоматична ініціалізація схеми:** під час першого запуску `EventOrganizer.Api.dll` автоматично створює файл `eventorganizer.db` у каталозі `data/` та застосовує всі міграції Entity Framework Core включно з `20261130152850_AddEventType`.
3. **Особливість розгортання попередньої версії `v2.0.0` (`08b03f7`):** під час перевірки відкату враховується, що `v2.0.0` не зчитує `ConnectionStrings__DefaultConnection` і відкриває файл `eventorganizer.db` безпосередньо зі свого каталогу запуску (`app-2.0.0/server/eventorganizer.db`), а її схема БД відрізняється відсутністю колонки `Events.Type` (доданої у `v2.1.0` зі значенням за замовчуванням `EqualSplit`).