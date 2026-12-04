# Профіль якості продукту `EventOrganizer` (`ISO/IEC 25010:2023`, ЛР №9)

* **Базовий об’єкт оцінювання:** `v2.1.0-rc.1` (`fc1a842`)
* **Цільовий кандидат на випуск:** `v2.1.0-rc.2`
* **Статус документа:** Фінальний звіт за результатами вимірювань та перевірок ЛР №9

## 1. Профіль якості та критерії прийнятності (табл. 9.2)

| Характеристика (`ISO/IEC 25010:2023`) | Ризик продукту | Умови перевірки | Критерій прийнятності | Спосіб перевірки | Відповідальний | Результат і посилання |
|---|---|---|---|---|---|---|
| **Супроводжуваність** (*Maintainability*) | Потенційні дефекти, порожні обробники помилок або деградація коду ускладнюють подальші зміни | Сканування `EventOrganizer.sln` профілем за замовчуванням SonarQube (`Sonar way`, `C#` + `HTML`), область `Overall Code` + `New Code` | `0` нових блокуючих/критичних дефектів; досліджене реальне зауваження оцінено й виправлено (або зафіксовано як відомий борг) | Статичний аналіз у SonarQube Community Build (`dotnet sonarscanner`) | `@voodoomeggy` | **Виконано (`Passed`)**: `45 → 6` зауважень (`-39`), `Blocker: 1 → 0`, `Reliability: 36 → 0 (A)`, `Maintainability: 6 (A)` (прийнятний борг), `New Code: 0` (коміти `ca15b90`, `6c7d454`; `docs/quality/evidence/static-results.md`) |
| **Ефективність виконання** (*Performance Efficiency*) | Затримка завантаження історії витрат події при збільшенні записів у БД | Окрема тестова БД SQLite (`perf-test.db`: 3 користувачі, 2 події, 200 витрат події `#1`), локальний сервер `http://localhost:5076`, прогрів `20` запитів, основна серія `1 × 200` | `95% Line (p95) ≤ 100 мс`, `# Samples = 200`, `Error % = 0.00%`; відтворено другим учасником | Apache JMeter (`GET /api/events/1/expenses`, `Aggregate Report`) | `@Fidloc`, `@ansstassya` | **Виконано**: прогін 1 (`@Fidloc`) — **`p95 = 3 мс`**, `# Samples = 200`, `Error % = 0.00%`; прогін 2 (`@ansstassya`) — **`p95 = 1 мс`**, `# Samples = 200`, `Error % = 0.00%` (`docs/quality/jmeter/expenses-history.jmx`, `expenses-run1.jtl`, `expenses-run2.jtl`) |
| **Надійність** (*Reliability*) | Втрата підтвердженої витрати чи пошкодження даних після аварійного зупинення сервера | Окрема тестова БД SQLite (`perf-test.db`), примусовий перезапуск процесу `EventOrganizer.Api`, транзакційний відкат та відмова `409` | Підтверджений запис (`201 Created`) зберігається після перезапуску; відхилена операція (`409`) не змінює БД | Динамічна перевірка + автотести `SQLite :memory:` | `@ansstassya` | **Виконано**: підтверджений запис (`201 Created`) зберігається після перезапуску сервера; відхилена операція (`409 budget_exceeded`) не створює часткових записів (`docs/quality/evidence/dynamic-checks.md`) |
| **Безпека** (*Security*) | Несанкціоноване редагування події не-організатором; витік стектрейсів або рядка підключення у відповіді API | Прямі HTTP-запити до запущеного сервера з роллю учасника без прав організатора та з некоректним JSON | `403 forbidden_not_organizer` без зміни БД; `400 invalid_request` без стектрейсів і секретів у відповіді та логах | Динамічні перевірки безпеки (табл. 16.2) + правила безпеки SonarQube | `@ansstassya`, `@voodoomeggy` | **Виконано**: `403 forbidden_not_organizer` без зміни БД; `400 invalid_request` без стектрейсів і секретів; у логах секрети відсутні; SonarQube `Security: 0 (A)` (`dynamic-checks.md`, `static-results.md`) |

*(Пороги `p95 ≤ 100 мс` і набір характеристик зафіксовано до початку вимірювань; фактичні значення `3 мс` і `1 мс` із великим запасом вкладаються у встановлений поріг.)*

## 2. Середовище та параметри нефункціональної перевірки (п. 9.5.3)
* **Досліджувана операція:** `GET /api/events/1/expenses` (`http://localhost:5076`)
* **Перевірений коміт у `main`:** `<вставити короткий хеш із git rev-parse --short origin/main>`
* **Склад тестової БД (`perf-test.db`):** 3 користувачі, 2 події, 200 витрат у події `Id = 1` (та 50 у події `Id = 2`).
* **Прогін 1 (`@Fidloc`, `docs/quality/evidence/expenses-run1.jtl`):** `<ОС, CPU/RAM із dynamic-checks.md або звіту Івана>`, `.NET 9.0`, `Apache JMeter 5.6.3` — `# Samples = 200`, `95% Line (p95) = 3 мс`, `Error % = 0.00%` *(за потреби дописати `Average / Min / Max / Throughput`)*.
* **Прогін 2 (`@ansstassya`, `docs/quality/evidence/expenses-run2.jtl`):** `<ОС, CPU/RAM із dynamic-checks.md>`, `.NET 9.0`, `Apache JMeter 5.6.3` — `# Samples = 200`, `95% Line (p95) = 1 мс`, `Error % = 0.00%` *(за потреби дописати `Average / Min / Max / Throughput`)*.

## 3. Підготовка кандидата на випуск `v2.1.0-rc.2` (п. 9.5.5)
* **Перевірений стан:** гілка `main` після злиття всіх кодових та тестових PR ЛР №9 (`fix/lab9-sonarqube-and-test-db`, `perf/lab9-jmeter-primary`, `test/lab9-jmeter-repeat-and-security`) та документації (`docs/lab9-quality-profile-components-rc2`).
* **Результати обов’язкових перевірок:**
  * Складання й автотести (`dotnet test --nologo -v minimal`): **`194 / 194 Passed, 0 Failed`**
  * Статичний аналіз SonarQube (`docs/quality/evidence/static-results.md`): **`Quality Gate = Passed`**, `0` Blocker/Critical, `0` Reliability, `0` Security (`6` неблокувальних `Maintainability` зауважень)
  * Нефункціональна перевірка JMeter (`expenses-run1.jtl` та `expenses-run2.jtl`): **`p95 = 3 мс` (прогін 1) та `p95 = 1 мс` (прогін 2) ≤ `100 мс`**, `# Samples = 200`, `Error % = 0.00%`
  * Динамічні перевірки надійності та безпеки (`docs/quality/evidence/dynamic-checks.md`): усі сценарії підтверджено без регресій і витоків даних
  * Архітектурна модель (`docs/images/component-diagram.svg`, `docs/models/components.md`): побудовано UML-діаграму компонентів для `GET /api/events/{eventId}/expenses` з наданими (`○`) та потрібними (`⊂`) інтерфейсами
* **Відомі невирішені (неблокувальні) проблеми:**
  * `6` неблокувальних зауважень категорії `Maintainability` у SonarQube (`Overall Code`, `0` у `New Code`), зафіксовані як прийнятний технічний борг у `static-results.md`;
  * відкладена оптимізація послідовних запитів часток витрат (`N+1`) у методі клієнтського фасаду `EventOrganizerApiFacade.LoadEventDetailsAsync` (не впливає на досліджуваний REST-інтерфейс `GET /api/events/{eventId}/expenses`, де `p95 ≤ 3 мс`).
* **Висновок про готовність кандидата:** усі обов’язкові критерії якості виконано, блокувальних дефектів немає; фінальний перевірений коміт `main` готовий до фіксації анотованою позначкою **`v2.1.0-rc.2`**.