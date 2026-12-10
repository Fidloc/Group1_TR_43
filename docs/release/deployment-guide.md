# Інструкція з розгортання та запуску `EventOrganizer` (`v2.1.0`)

## 1. Відомості про випуск і походження пакета

| Поле | Значення |
|---|---|
| Назва продукту | `EventOrganizer` |
| Версія (Semantic Versioning) | `2.1.0` (тег кандидата `v2.1.0-rc.2`, фінальний тег `v2.1.0`) |
| Ідентифікатор перевіреного коміту | `a83e0ffcbb772163539ef44cd59fb65a8b02837e` (`a83e0ff`) |
| Назва архіву випуску | `event-organizer-2.1.0.zip` |
| Розмір архіву | `17274682` байтів (49 файлів у каталогах `server/` та `client/`) |
| Контрольна сума `SHA-256` (`v2.1.0`) | `13C10449D05224D574D8CB00ADF1D7B94B522604936E00695CC8DCE7D3FA76ED` |
| Пакет попередньої версії для перевірки відкату | `event-organizer-2.0.0.zip` (коміт `08b03f73da5e39deccf229871f9a58c603b44aea` / `08b03f7`, `17265351` байтів) |
| Контрольна сума `SHA-256` (`v2.0.0`) | `443970235EBDF44CE2CC0F78A4DC6B00639B861F830D93C741AE56B425532133` |

Архів `event-organizer-2.1.0.zip` зібрано без файлів локальної бази даних (`*.db*`) безпосередньо з перевіреного коміту `a83e0ff`.

## 2. Вимоги до операційної системи та середовища виконання

1. **Операційна система:** Windows 10/11 (x64/arm64), macOS (Apple Silicon `osx-arm64` / Intel `osx-x64`) або Linux (`linux-x64` / `linux-arm64`). У `server/runtimes/` включені нативні бінарні файли SQLite (`e_sqlite3`) для цих платформ.
2. **Середовище виконання (framework-dependent пакет):** на цільовому комп’ютері мають бути встановлені **.NET 9.0 Runtime** та **ASP.NET Core 9.0 Runtime**.
3. Перевірити наявність потрібних компонентів перед запуском:

```powershell
dotnet --list-runtimes
```

У виводі мають бути присутні рядки `Microsoft.AspNetCore.App 9.0.x` та `Microsoft.NETCore.App 9.0.x`.

## 3. Перевірка цілісності та розпакування пакета

Перед розгортанням перевірте контрольну суму `SHA-256` архіву `event-organizer-2.1.0.zip` і порівняйте її зі значенням `13C10449D05224D574D8CB00ADF1D7B94B522604936E00695CC8DCE7D3FA76ED`:

- **Windows (PowerShell):**

```powershell
Get-FileHash -Path ".\event-organizer-2.1.0.zip" -Algorithm SHA256
```

- **macOS / Linux:**

```bash
shasum -a 256 ./event-organizer-2.1.0.zip
# або на Linux:
sha256sum ./event-organizer-2.1.0.zip
```

Розпакуйте архів в окремий каталог середовища виконання, відокремлений від каталогу бази даних (наприклад, `app/` для файлів програми та `data/` для БД):

- **Windows (PowerShell):**

```powershell
New-Item -ItemType Directory -Force -Path "C:\release-test\app", "C:\release-test\data" | Out-Null
Expand-Archive -Path ".\event-organizer-2.1.0.zip" -DestinationPath "C:\release-test\app" -Force
```

- **macOS / Linux:**

```bash
mkdir -p "$HOME/release-test/app" "$HOME/release-test/data"
unzip -o ./event-organizer-2.1.0.zip -d "$HOME/release-test/app"
```

Після розпакування всередині `app/` мають з’явитися два підкаталоги: `server/` (`EventOrganizer.Api.dll`, `wwwroot/`) та `client/` (`EventOrganizer.Client.dll`).

## 4. Налаштування адреси сервера та бази даних

`EventOrganizer.Api` зчитує параметри запуску через змінні середовища:

| Змінна середовища | Застосунок | Призначення | Приклад значення |
|---|---|---|---|
| `ASPNETCORE_URLS` | Сервер (`EventOrganizer.Api.dll`) | Адреса й порт HTTP-сервера | `http://127.0.0.1:5080` |
| `ConnectionStrings__DefaultConnection` | Сервер (`EventOrganizer.Api.dll`) | Рядок підключення SQLite (перевизначає `ConnectionStrings:DefaultConnection`) | `Data Source=C:\release-test\data\eventorganizer.db` |
| `API_BASE_URL` | Клієнт (`EventOrganizer.Client.dll`) | Базова адреса сервера (за замовчуванням `http://localhost:5076`) | `http://127.0.0.1:5080` |

## 5. Запуск сервера та клієнта

### 5.1. Запуск сервера (вікно термінала №1)

**Windows (PowerShell):**

```powershell
Set-Location "C:\release-test\app\server"
$env:ASPNETCORE_URLS = "http://127.0.0.1:5080"
$env:ConnectionStrings__DefaultConnection = "Data Source=C:\release-test\data\eventorganizer.db"
dotnet EventOrganizer.Api.dll
```

**macOS / Linux (`zsh` / `bash`):**

```bash
cd "$HOME/release-test/app/server"
export ASPNETCORE_URLS="http://127.0.0.1:5080"
export ConnectionStrings__DefaultConnection="Data Source=$HOME/release-test/data/eventorganizer.db"
dotnet EventOrganizer.Api.dll
```

Сервер автоматично створить файл БД у каталозі `data/` та застосує міграції EF Core. Переконайтеся, що вебінтерфейс доступний за адресою `http://127.0.0.1:5080/`, а точка перевірки працездатності `http://127.0.0.1:5080/health` повертає відповідь `HTTP 200`.

### 5.2. Початкове заповнення користувачів (для консольного клієнта)

Консольний клієнт `EventOrganizer.Client.dll` використовує користувачів із `Id = 1`, `2`, `3`. У новому (порожньому) файлі БД зареєструйте 3 користувачів перед запуском клієнта (у другому вікні термінала або через вебінтерфейс):

**Windows (PowerShell):**

```powershell
$base = "http://127.0.0.1:5080"
Invoke-RestMethod -Method Post -Uri "$base/api/users/register" -ContentType "application/json" -Body '{"name":"User1","email":"u1@test.local","password":"Password123!"}'
Invoke-RestMethod -Method Post -Uri "$base/api/users/register" -ContentType "application/json" -Body '{"name":"User2","email":"u2@test.local","password":"Password123!"}'
Invoke-RestMethod -Method Post -Uri "$base/api/users/register" -ContentType "application/json" -Body '{"name":"User3","email":"u3@test.local","password":"Password123!"}'
```

**macOS / Linux (`zsh` / `bash`):**

```bash
BASE="http://127.0.0.1:5080"
curl -s -X POST "$BASE/api/users/register" -H "Content-Type: application/json" -d '{"name":"User1","email":"u1@test.local","password":"Password123!"}'
curl -s -X POST "$BASE/api/users/register" -H "Content-Type: application/json" -d '{"name":"User2","email":"u2@test.local","password":"Password123!"}'
curl -s -X POST "$BASE/api/users/register" -H "Content-Type: application/json" -d '{"name":"User3","email":"u3@test.local","password":"Password123!"}'
```

### 5.3. Запуск консольного клієнта та перевірка збереження даних (вікно термінала №2)

**Windows (PowerShell):**

```powershell
Set-Location "C:\release-test\app\client"
$env:API_BASE_URL = "http://127.0.0.1:5080"
dotnet EventOrganizer.Client.dll
```

**macOS / Linux (`zsh` / `bash`):**

```bash
cd "$HOME/release-test/app/client"
export API_BASE_URL="http://127.0.0.1:5080"
dotnet EventOrganizer.Client.dll
```

Після проходження основного сценарію через клієнт або вебінтерфейс зупиніть сервер (`Ctrl+C`), повторно запустіть його з тим самим рядком підключення `ConnectionStrings__DefaultConnection` і переконайтеся, що створені записи збереглися.

## 6. Підготовка до перевірки відкату на версію `v2.0.0`

1. Закрийте клієнт і коректно зупиніть сервер `v2.1.0` (`Ctrl+C`), щоб файл SQLite закрив усі з’єднання та злив журнал WAL (`-wal`/`-shm`) в основний файл `.db`.
2. Створіть окрему резервну копію тестової БД до початку відкату (наприклад, `eventorganizer.backup-before-rollback.db`).
3. Розпакуйте `event-organizer-2.0.0.zip` (`SHA-256`: `443970235EBDF44CE2CC0F78A4DC6B00639B861F830D93C741AE56B425532133`) в окремий каталог, наприклад `app-2.0.0/`.
4. **Важлива особливість `v2.0.0`:** версія `v2.0.0` (`08b03f7`) не підтримує `ConnectionStrings__DefaultConnection` і відкриває файл `eventorganizer.db` безпосередньо у каталозі сервера (`app-2.0.0/server/eventorganizer.db`). Для перевірки сумісності скопіюйте тестову БД саме туди під назвою `eventorganizer.db`, запустіть `dotnet EventOrganizer.Api.dll` та `dotnet EventOrganizer.Client.dll` із `app-2.0.0/`, перевірте читання даних і виконання операцій, а результат (успіх або несумісність схеми через міграцію `20261130152850_AddEventType`) зафіксуйте у звіті випуску.

## 7. Діаграма розгортання

Схема розміщення клієнта (`EventOrganizer.Client.dll` / браузер), сервера (`EventOrganizer.Api.dll`), файлу бази даних SQLite (`eventorganizer.db`) та каналу зв’язку HTTP (`http://127.0.0.1:5080`) оформлюється у діаграмі розгортання проєкту (оновлюється в рамках ЛР №10).

## 8. Відомі обмеження продукту

- Консольний клієнт `EventOrganizer.Client` жорстко використовує `OrganizerId = 1`, `GuestId = 2`, `LateGuestId = 3` (`EventActions.cs`), тому на порожній БД вимагає попередньої реєстрації трьох користувачів.
- Без явно заданої змінної `API_BASE_URL` клієнт звертається до `http://localhost:5076`.
- Копіювати файл бази даних SQLite можна лише після повної зупинки процесу `EventOrganizer.Api.dll`.
- У версії `v2.1.0` додано колонку `Events.Type` (міграція `20261130152850_AddEventType`), що потрібно враховувати під час перевірки зворотної сумісності при відкаті до `v2.0.0`.
