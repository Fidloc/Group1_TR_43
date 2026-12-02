# Модель фактичної реалізації (ЛР №8 / v2.1.0-rc.1)

## 1. Усунення дублювання HTTP-логіки шаблоном GoF «Фасад»

У попередніх версіях класи сторінок веб-клієнта містили `code smell` — пряме створення `HttpClient` у понад 15 місцях, дублювання формування URL/query-параметрів і ручний розбір `JsonElement` / кодів помилок API.

Під час рефакторингу у Спринті 3 застосовано структурний шаблон проєктування GoF **«Фасад»**:
* Виокремлено єдиний клієнтський інтерфейс **`IEventOrganizerApiFacade`** та його реалізацію **`EventOrganizerApiFacade(HttpClient)`** у просторі імен `EventOrganizer.Api.Pages.ApiFacade`.
* Сторінки Razor Pages більше не залежать від `HttpClient` і деталей серіалізації JSON — кожна сторінка делегує роботу з REST API одному методу фасаду.
* Передача `HttpClient` через конструктор фасаду дозволила покрити всю взаємодію з API захисними тестами (`WebApiFacadeTests`) із використанням тестового замінника `FakeHttpHandler` (у ролях **stub** + **spy**) без запуску вебсервера.
* Поверх оновленої архітектури додано користувацьку операцію **`US-04` / `UC-12` «План взаєморозрахунків»** (`GET /api/events/{eventId}/settlements` → `IEventOrganizerApiFacade.GetSettlementsAsync`), яка обчислює мінімальний набір переказів між учасниками.

---

## 2. Вибір алгоритму розподілу витрат шаблоном GoF «Стратегія» та стабілізація `FR-16`

У межах ЛР №8 для підтримки різних правил поділу витрат залежно від типу події застосовано поведінковий шаблон проєктування GoF **«Стратегія»**:
* У доменну модель `Event` додано перелічення **`EventType`** зі значеннями `EqualSplit`, `OrganizerCovers` та `OrganizerExempt`, а також збереження цього поля у таблиці `Events`.
* Виокремлено контракт стратегії **`IExpenseSplitStrategy`** та резолвер **`IExpenseSplitStrategyResolver`**, який через словник зіставляє `EventType` з однією з трьох реалізацій (`EqualSplitStrategy`, `OrganizerCoversStrategy`, `OrganizerExemptStrategy`) без умовних розгалужень `if`/`switch` у сервісі.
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
    DetailsModel --> IEventOrganizerApiFacade : використовує
    DetailsModel ..> SettlementTransferDto : відображає

    IEventOrganizerApiFacade <|.. EventOrganizerApiFacade : реалізує
    EventOrganizerApiFacade --> HttpClient : надсилає HTTP-запити

    Event --> EventType : має тип
    EventService --> Event : перевіряє BudgetLimit >= totalSpent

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