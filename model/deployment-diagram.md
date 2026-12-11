# UML-діаграма розгортання `EventOrganizer v2.1.0` 

```mermaid
flowchart TB
    subgraph PC["«device» Локальний комп’ютер користувача (Windows 10/11 / macOS / Linux)"]
        direction TB

        subgraph ClientEnv["«executionEnvironment» Клієнтський процес (.NET 9.0 Runtime)"]
            ClientArtifact["«artifact» EventOrganizer.Client.dll<br/>Каталог: app/client/<br/>API_BASE_URL = [http://127.0.0.1:5080](http://127.0.0.1:5080)"]
        end

        subgraph BrowserEnv["«executionEnvironment» Веббраузер (Chrome / Firefox / Edge)"]
            BrowserClient["Вебінтерфейс Razor Pages<br/>[http://127.0.0.1:5080/](http://127.0.0.1:5080/)"]
        end

        subgraph ServerEnv["«executionEnvironment» Серверний процес (ASP.NET Core 9.0 / Kestrel)"]
            ServerArtifact["«artifact» EventOrganizer.Api.dll<br/>Каталог: app/server/ (+ runtimes/e_sqlite3)<br/>ASPNETCORE_URLS = [http://127.0.0.1:5080](http://127.0.0.1:5080)<br/>ConnectionStrings__DefaultConnection"]
            WebAssets["«artifact» wwwroot/<br/>Razor Pages UI та статичні ресурси"]
        end

        subgraph DataDir["«storage» Ізольований каталог даних data/ (окремо від app/)"]
            SqliteDb[("«artifact» «database»<br/>eventorganizer.db (SQLite + WAL)<br/>Data Source=.../data/eventorganizer.db")]
        end
    end

    ClientArtifact -- "«HTTP REST»<br/>[http://127.0.0.1:5080/api/](http://127.0.0.1:5080/api/)..." --> ServerArtifact
    BrowserClient -- "«HTTP»<br/>Razor Pages UI" --> ServerArtifact
    ServerArtifact -. "обслуговує" .-> WebAssets
    ServerArtifact -- "«EF Core 9 / SQLite»<br/>локальний файловий I/O" --> SqliteDb
```
