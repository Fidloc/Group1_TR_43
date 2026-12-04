# Опис UML-діаграми компонентів та трасування до коду (`GET /api/events/{eventId}/expenses`)

Цей документ деталізує архітектурні компоненти, межі відповідальності та контракти інтерфейсів, зображені на діаграмі `docs/images/component-diagram.svg` (вихідний опис — `model/component-diagram.md`), у межах ЛР №9.

## 1. Трасування компонентів до вихідного коду `EventOrganizer.Api`

| Компонент на діаграмі | Простір імен (`namespace`) | Файли та класи реалізації | Інтерфейси (`○` / `⊂`) |
|---|---|---|---|
| **Razor Pages Web UI** | `EventOrganizer.Api.Pages.Events`, `EventOrganizer.Api.Pages` | `Pages/Events/Details.cshtml.cs` (`DetailsModel`), `Pages/Index.cshtml.cs` (`IndexModel`) | **Потребує (`⊂`):** `IEventOrganizerApiFacade` |
| **WebApiFacade** | `EventOrganizer.Api.Pages.ApiFacade` | `Pages/ApiFacade/EventOrganizerApiFacade.cs`, `IEventOrganizerApiFacade.cs` | **Надає (`○`):** `IEventOrganizerApiFacade`<br>**Потребує (`⊂`):** HTTP endpoint `GET /api/events/{eventId}/expenses` |
| **ExpenseEndpoints** | `EventOrganizer.Api.Endpoints` | `Endpoints/ExpenseEndpoints.cs` (`MapExpenseEndpoints`) | **Надає (`○`):** `GET /api/events/{eventId}/expenses`<br>**Потребує (`⊂`):** `IExpenseService` |
| **Application Services** | `EventOrganizer.Api.Services.Implementations` | `Services/Implementations/ExpenseService.cs`, `Services/Interfaces/IExpenseService.cs` | **Надає (`○`):** `IExpenseService`<br>**Потребує (`⊂`):** `IEventRepository`, `IExpenseRepository` |
| **SQLite Data Access** | `EventOrganizer.Api.Data.Repositories`, `EventOrganizer.Api.Data` | `Data/Repositories/SqliteExpenseRepository.cs`, `SqliteEventRepository.cs`, `Data/AppDbContext.cs` | **Надає (`○`):** `IEventRepository`, `IExpenseRepository`<br>**Залежить від:** SQLite БД (`ConnectionStrings:DefaultConnection`) |

## 2. Потік виконання операції читання `GET /api/events/{eventId}/expenses`
1. **Вебклієнт → Фасад:** при відкритті сторінки події `DetailsModel.OnGetAsync(int id)` викликає `_api.LoadEventDetailsAsync(id)` через інтерфейс `IEventOrganizerApiFacade`[cite: 8, 9].
2. **Фасад → HTTP API:** `EventOrganizerApiFacade` виконує HTTP-запит `GET /api/events/{eventId}/expenses` через `HttpClient`[cite: 8]. *(Під час навантажувального тестування Apache JMeter звертається безпосередньо до цього наданого інтерфейсу без участі UI).*
3. **Маршрутизація API → Сервіс:** `ExpenseEndpoints.MapExpenseEndpoints` перевіряє коректність `eventId` (`int.TryParse(eventId, out var id) && id > 0`) і делегує запит методу `GetExpensesByEventIdAsync(id)` через `IExpenseService`[cite: 7].
4. **Сервісний шар → Репозиторії:** `ExpenseService` перевіряє наявність події через `IEventRepository` та зчитує колекцію її витрат через `IExpenseRepository`.
5. **Шар доступу до даних → SQLite:** `SqliteExpenseRepository` та `SqliteEventRepository` виконують запит через `AppDbContext` (Entity Framework Core) до підключеної бази SQLite (`eventorganizer.db` або окремої тестової БД `perf-test.db` через `ConnectionStrings:DefaultConnection`)[cite: 1, 14, 15].

## 3. Архітектурне значення виділення інтерфейсів
* **Ізоляція тестування та підміна залежностей:** завдяки інтерфейсам `IEventOrganizerApiFacade`, `IExpenseService`, `IEventRepository` та `IExpenseRepository` модульні й контрактні тести підміняють реалізації замінниками (`FakeHttpHandler`, `FakeEventRepository`, `StubExpenseRepository`) без запуску повного стеку[cite: 5].
* **Незалежне вимірювання швидкодії:** наявність чітко відділеного REST-інтерфейсу `ExpenseEndpoints` дозволяє тестувати продуктивність читання витрат у JMeter ізольовано від рендерингу Razor Pages.