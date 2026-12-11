# UML-діаграма розгортання `EventOrganizer v2.1.0`deployment-diagramkdeployment-diagram

```mermaid
flowchart TB
    subgraph PC["«device» Локальний комп’ютер користувача (Windows 10/11 / macOS / Linux)"]
        direction TB

        subgraph ClientEnv["«executionEnvironment» Клієнтський процес (.NET 9.0 Runtime)"]
            ClientArtifact["«artifact» EventOrganizer.Client.dll\n(каталог app/client/)\nAPI_BASE_URL = [http://127.0.0.1:5080](http://127.0.0.1:5080)"]
        end

        subgraph BrowserEnv["«executionEnvironment» Веббраузер (Chrome / Firefox / Edge)"]
            BrowserClient["Вебінтерфейс користувача\n[http://127.0.0.1:5080/](http://127.0.0.1:5080/)"]
        end

        subgraph ServerEnv["«executionEnvironment» Серверний процес (ASP.NET Core 9.0 / Kestrel)"]
            ServerArtifact["«artifact» EventOrganizer.Api.dll\n(каталог app/server/ + runtimes/e_sqlite3)\nASPNETCORE_URLS = [http://127.0.0.1:5080](http://127.0.0.1:5080)\nConnectionStrings__DefaultConnection"]
            WebAssets["«artifact» wwwroot/\n(Razor Pages UI та статичні ресурси)"]
        end

        subgraph DataDir["«storage» Ізольований каталог даних (data/, окремо від app/)"]
            SqliteDb[("«artifact» «database»\neventorganizer.db\n(SQLite, журнал WAL)")]
        end
    end

    ClientArtifact -- "«HTTP REST»\n[http://127.0.0.1:5080/api/](http://127.0.0.1:5080/api/)..." --> ServerArtifact
    BrowserClient -- "«HTTP»\nHTML / форми Razor Pages" --> WebAssets
    WebAssets --- ServerArtifact
    ServerArtifact -- "«EF Core 9 / SQLite»\nData Source=.../data/eventorganizer.db" --> SqliteDb
```