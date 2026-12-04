# UML-діаграма компонентів — операція читання `GET /api/events/{eventId}/expenses` (ЛР №9)

Діаграма моделює структурну декомпозицію досліджуваної частини системи `EventOrganizer` (`v2.1.0-rc.2`), що виконує отримання списку витрат події (`GET /api/events/{eventId}/expenses`), із відображенням компонентів, наданих (`○`) та потрібних (`⊂`) інтерфейсів і залежності від сховища даних SQLite.

**Пов'язані артефакти:** п. 9.3.7 методичних вказівок, `docs/models/components.md`, `docs/quality/profile.md`

![UML Component Diagram](../docs/images/component-diagram.svg)

## Склад компонентів та інтерфейсів

| Компонент (`«component»`) | Надані інтерфейси (`○`) | Потрібні інтерфейси (`⊂`) / Залежності | Призначення у сценарії читання витрат |
|---|---|---|---|
| **Razor Pages Web UI** (`DetailsModel`, `IndexModel`) | — | `IEventOrganizerApiFacade` | Вебклієнт формує сторінку деталей події (`OnGetAsync`) і запитує дані події та її витрат через фасад. |
| **WebApiFacade** (`EventOrganizerApiFacade`) | `IEventOrganizerApiFacade` | `HTTP REST API` (`GET /api/events/{eventId}/expenses`) | Інкапсулює HTTP-виклики через `HttpClient` та десеріалізацію JSON-відповіді у масив `Expense[]`. |
| **ExpenseEndpoints** (`MapExpenseEndpoints`) | `HTTP REST API` (`GET /api/events/{eventId}/expenses`) | `IExpenseService` | Точка входу ASP.NET Core Minimal API; валідує `eventId`, викликає сервіс і повертає `200 OK` або код помилки (`400`/`404`). |
| **Application Services** (`ExpenseService`) | `IExpenseService` | `IEventRepository`, `IExpenseRepository` | Реалізує бізнес-логіку перевірки існування події та вибірки впорядкованого списку витрат події. |
| **SQLite Data Access** (`SqliteExpenseRepository`, `SqliteEventRepository`, `AppDbContext`) | `IEventRepository`, `IExpenseRepository` | `SQLite Database` (`«use» EF Core / SQLite`) | Забезпечує доступ до реляційної БД (`eventorganizer.db` у робочому режимі або `perf-test.db` під час замірів JMeter). |