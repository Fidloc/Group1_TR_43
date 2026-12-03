# Модель фактичної реалізації (ЛР №8 / v2.1.0-rc.1)

## 1. Усунення дублювання HTTP-логіки шаблоном GoF «Фасад»

У попередніх версіях класи сторінок веб-клієнта містили `code smell` — пряме створення `HttpClient` у понад 15 місях, дублювання формування URL/query-параметрів і ручний розбір `JsonElement` / кодів помилок API.

Під час рефакторингу у Спринті 3 застосовано структурний шаблон проєктування GoF **«Фасад»**:
* Виокремлено єдиний клієнтський інтерфейс **`IEventOrganizerApiFacade`** та його реалізацію **`EventOrganizerApiFacade(HttpClient)`** у просторі імен `EventOrganizer.Api.Pages.ApiFacade`.
* Сторінки Razor Pages більше не залежать від `HttpClient` і деталей серіалізації JSON — кожна сторінка делегує роботу з REST API одному методу фасаду.
* Передача `HttpClient` через конструктор фасаду дозволила покрити всю взаємодію з API захисними тестами (`WebApiFacadeTests`) із використанням тестового замінника `FakeHttpHandler` (у ролях **stub** + **spy**) без запуску вебсервера.
* Поверх оновленої архітектури додано користувацьку операцію **`US-04` / `UC-12` «План взаєморозрахунків»** (`GET /api/events/{eventId}/settlements` → `IEventOrganizerApiFacade.GetSettlementsAsync`), яка обчислює мінімальний набір переказів між учасниками.

---

## 2. Вибір алгоритму розподілу витрат шаблоном GoF «Стратегія» та стабілізація `FR-16`

У межах ЛР №8 для підтримки різних правил поділу витрат залежно від типу події (`EventType`) застосовано поведінковий шаблон проєктування GoF **«Стратегія»**:
* У доменну модель `Event` додано перелічення **`EventType`** зі значеннями `EqualSplit` (спільна порівну), `OrganizerCovers` (за рахунок організатора) та `OrganizerExempt` (організатор не скидається), а також збереження цього поля у таблиці `Events` (міграція `AddEventType`).
* Виокремлено контракт стратегії **`IExpenseSplitStrategy`** та резолвер **`IExpenseSplitStrategyResolver`** (`ExpenseSplitStrategyResolver`), який через словник зіставляє `EventType` з однією з трьох реалізацій (`EqualSplitStrategy`, `OrganizerCoversStrategy`, `OrganizerExemptStrategy`) без умовних розгалужень `if`/`switch` у сервісі.
* **`ExpenseService`** отримує `IExpenseSplitStrategyResolver` через DI і делегує формування часток обраній стратегії в методах `AddExpenseAsync` та `DistributeExpenseAsync`.
* У **`EventService.UpdateEventAsync`** усунено дефект `FR-16`: перед викликом `_eventRepository.UpdateEventAsync` служба отримує фактичну суму витрат `totalSpent` і відхиляє оновлення з кодом `"budget_exceeded"` (`409 Conflict`), якщо новий `BudgetLimit < totalSpent`, залишаючи запис у БД незмінним.

---

## 3. Діаграма класів фактичної реалізації (Mermaid)

```mermaid
classDiagram
    direction TB

    namespace RazorPagesUI {
        class ApiPageModel {
            <<abstract>>
            #CurrentUserId int
            #CurrentUserText string
            #IsLoggedIn bool
        }
        class LoginModel {
            -IEventOrganizerApiFacade _api
            +OnPostAsync() Task~IActionResult~
        }
        class RegisterModel {
            -IEventOrganizerApiFacade _api
            +OnPostAsync() Task~IActionResult~
        }
        class IndexModel {
            -IEventOrganizerApiFacade _api
            +OnGetAsync() Task~IActionResult~
            +OnPostCreateEventAsync() Task~IActionResult~
            +OnPostJoinEventAsync() Task~IActionResult~
        }
        class DetailsModel {
            -IEventOrganizerApiFacade _api
            +SettlementTransferDto[] Settlements
            +OnGetAsync(id) Task~IActionResult~
            +OnPostAddExpenseAsync(id) Task~IActionResult~
            +OnPostDistributeAsync(id, expenseId) Task~IActionResult~
        }
    }

    namespace WebApiFacade_GoF {
        class IEventOrganizerApiFacade {
            <<interface>>
            +LoginAsync(email, password) Task~ApiCallResult~
            +RegisterAsync(name, email, password) Task~ApiCallResult~
            +GetEventsAsync(userId, status, search) Task~EventDetailsDto[]~
            +CreateEventAsync(...) Task~ApiCallResult~
            +JoinEventAsync(userId, inviteCode) Task~ApiCallResult~
            +LoadEventDetailsAsync(eventId) Task~EventDetailsViewData~
            +UpdateEventAsync(eventId, request) Task~ApiCallResult~
            +ChangeEventStatusAsync(eventId, userId, action) Task~ApiCallResult~
            +AddExpenseAsync(...) Task~ApiCallResult~
            +DistributeExpenseAsync(...) Task~ApiCallResult~
            +GetSettlementsAsync(eventId) Task~SettlementTransferDto[]~
        }
        class EventOrganizerApiFacade {
            -HttpClient _httpClient
            +EventOrganizerApiFacade(httpClient)
        }
        class EventTypeDisplay {
            <<static>>
            +ToLabel(type) string
            +ToBadgeClass(type) string
        }
        class HttpClient
    }

    namespace BackendAPI_And_Domain {
        class EventType {
            <<enumeration>>
            EqualSplit
            OrganizerCovers
            OrganizerExempt
        }
        class Event {
            +int Id
            +string Title
            +decimal? BudgetLimit
            +EventType Type
            +TrySetEventType(type) string?
        }
        class EventService {
            -IEventRepository _eventRepository
            -IExpenseRepository _expenseRepository
            +UpdateEventAsync(eventId, request) Task
        }
        class DistributionEndpoints {
            +MapDistributionEndpoints(app)
        }
        class IExpenseService {
            <<interface>>
            +AddExpenseAsync(eventId, request) Task
            +DistributeExpenseAsync(eventId, expenseId, request) Task
            +GetBalancesAsync(eventId) Task
            +GetSettlementsAsync(eventId) Task
        }
        class ExpenseService {
            -IEventRepository _eventRepository
            -IExpenseRepository _expenseRepository
            -IExpenseSplitStrategyResolver _strategyResolver
            +AddExpenseAsync(eventId, request) Task
            +DistributeExpenseAsync(eventId, expenseId, request) Task
            +GetSettlementsAsync(eventId) Task
        }
        class ExpenseCalculator {
            <<static>>
            +SplitEqually(...) List~ExpenseShare~
            +GetBalances(...) BalanceDto[]
            +CalculateSettlements(balances) SettlementTransferDto[]
        }
        class SettlementTransferDto {
            +int FromParticipationId
            +int FromUserId
            +string FromUserName
            +int ToParticipationId
            +int ToUserId
            +string ToUserName
            +decimal Amount
        }
    }

    namespace ExpenseSplitStrategy_GoF {
        class IExpenseSplitStrategyResolver {
            <<interface>>
            +Resolve(eventType) IExpenseSplitStrategy
        }
        class ExpenseSplitStrategyResolver {
            -IReadOnlyDictionary~EventType, IExpenseSplitStrategy~ _strategies
            +Resolve(eventType) IExpenseSplitStrategy
        }
        class IExpenseSplitStrategy {
            <<interface>>
            +EventType SupportedType
            +CalculateShares(expenseId, amount, selectedIds, participations, firstShareId) List~ExpenseShare~
        }
        class EqualSplitStrategy {
            +EventType SupportedType
            +CalculateShares(...) List~ExpenseShare~
        }
        class OrganizerCoversStrategy {
            +EventType SupportedType
            +CalculateShares(...) List~ExpenseShare~
        }
        class OrganizerExemptStrategy {
            +EventType SupportedType
            +CalculateShares(...) List~ExpenseShare~
        }
    }

    ApiPageModel <|-- LoginModel
    ApiPageModel <|-- RegisterModel
    ApiPageModel <|-- IndexModel
    ApiPageModel <|-- DetailsModel

    LoginModel --> IEventOrganizerApiFacade : використовує
    RegisterModel --> IEventOrganizerApiFacade : використовує
    IndexModel --> IEventOrganizerApiFacade : використовує
    IndexModel ..> EventTypeDisplay : форматує тип події
    DetailsModel --> IEventOrganizerApiFacade : використовує
    DetailsModel ..> EventTypeDisplay : форматує тип події
    DetailsModel ..> SettlementTransferDto : відображає

    IEventOrganizerApiFacade <|.. EventOrganizerApiFacade : реалізує
    EventOrganizerApiFacade --> HttpClient : надсилає HTTP-запити

    Event --> EventType : має тип
    EventService --> Event : перевіряє BudgetLimit ≥ totalSpent

    DistributionEndpoints --> IExpenseService : GET /api/events/id/settlements
    IExpenseService <|.. ExpenseService : реалізує
    ExpenseService --> Event : читає EventType
    ExpenseService --> IExpenseSplitStrategyResolver : обирає стратегію
    ExpenseService --> ExpenseCalculator : викликає CalculateSettlements
    ExpenseCalculator ..> SettlementTransferDto : формує список переказів

    IExpenseSplitStrategyResolver <|.. ExpenseSplitStrategyResolver : реалізує
    ExpenseSplitStrategyResolver --> IExpenseSplitStrategy : повертає стратегію за EventType
    IExpenseSplitStrategy <|.. EqualSplitStrategy : реалізує
    IExpenseSplitStrategy <|.. OrganizerCoversStrategy : реалізує
    IExpenseSplitStrategy <|.. OrganizerExemptStrategy : реалізує
    EqualSplitStrategy --> ExpenseCalculator : делегує SplitEqually
    OrganizerExemptStrategy --> ExpenseCalculator : делегує SplitEqually
```

---

## 4. Відповідність елементів моделі файлам коду

| Компонент моделі | Шлях у репозиторії (`src/EventOrganizer.Api`) | Роль у системі |
|---|---|---|
| `IEventOrganizerApiFacade` | `Pages/ApiFacade/IEventOrganizerApiFacade.cs` | Контракт фасаду (шаблон GoF `Facade`) для всіх сторінок веб-клієнта |
| `EventOrganizerApiFacade` | `Pages/ApiFacade/EventOrganizerApiFacade.cs` | Інкапсуляція `HttpClient`, маршрутів `/api/...`, query-рядків, передачі `EventType` та розбору JSON-відповідей і помилок |
| `EventTypeDisplay` | `Pages/ApiFacade/EventTypeDisplay.cs` | Допоміжний клас UI для відображення українських назв і бейджів типів подій (`EqualSplit`, `OrganizerCovers`, `OrganizerExempt`) |
| `ApiCallResult` / DTO клієнта | `Pages/ApiFacade/ApiCallResult.cs` | Моделі результатів викликів фасаду (`LoginResult`, `EventDetailsViewData`, `EventParticipantItem`) |
| `LoginModel`, `RegisterModel`, `IndexModel`, `DetailsModel` | `Pages/Account/*.cshtml.cs`, `Pages/Index.cshtml.cs`, `Pages/Events/Details.cshtml.cs` | UI-логіка Razor Pages, включно з вибором та відображенням типу події |
| `EventType`, `Event` | `Models/EventType.cs`, `Models/Event.cs` | Перелічення типів подій і доменна сутність події зі збереженням `Type` у БД (міграція `AddEventType`) |
| `EventService` | `Services/Implementations/EventService.cs` | Перевірка `BudgetLimit ≥ totalSpent` до збереження змін події (`FR-16`) |
| `IExpenseSplitStrategy`, `IExpenseSplitStrategyResolver` | `Services/Strategies/IExpenseSplitStrategy.cs`, `Services/Strategies/IExpenseSplitStrategyResolver.cs` | Контракти шаблону GoF `Strategy` та резолвера стратегій |
| `ExpenseSplitStrategyResolver` | `Services/Strategies/ExpenseSplitStrategyResolver.cs` | Вибір конкретної стратегії розподілу за `EventType` без `if`/`switch` |
| `EqualSplitStrategy`, `OrganizerCoversStrategy`, `OrganizerExemptStrategy` | `Services/Strategies/EqualSplitStrategy.cs`, `Services/Strategies/OrganizerCoversStrategy.cs`, `Services/Strategies/OrganizerExemptStrategy.cs` | Конкретні алгоритми розподілу витрат для кожного типу події |
| `DistributionEndpoints` | `Endpoints/DistributionEndpoints.cs` | Мінімальний ендпоінт `GET /api/events/{eventId:int}/settlements` |
| `ExpenseService` | `Services/Implementations/ExpenseService.cs` | Координація розподілу витрат через `IExpenseSplitStrategyResolver` та розрахунку переказів (`GetSettlementsAsync`) |
| `ExpenseCalculator` | `Services/ExpenseCalculator.cs` | Чисті функції `SplitEqually`, `GetBalances` та `CalculateSettlements` із точністю до `0,01 грн` |
| `SettlementTransferDto` | `Contracts/SettlementTransferDto.cs` | Контракт одного переказу між боржником і кредитором |