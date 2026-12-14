# КТ4. Docker Compose и PostgreSQL

**Дисциплина:** Введение в DevSecOps
**Студент:** Бавин Степан
**Дата:** 14.12.2026
**Сервис:** `player-service` (GameLFG, профили игроков)
**Стек:** .NET 10 minimal API, EF Core 10 + Npgsql, PostgreSQL 16, Docker Compose

---

## 1. Что требовалось

Поднять сервис вместе с базой через Docker Compose: сервис и PostgreSQL в одном файле, связь по сети compose, данные в томе, полный CRUD через EF Core, проверка, что данные выживают перезапуск. SQLite и файлы вместо базы нельзя.

Сделано всё. Дополнительно: healthcheck у базы и у сервиса, `depends_on` с условием `service_healthy`, настройки безопасности контейнера.

---

## 2. docker-compose.yml

```yaml
name: gamelfg

services:
  db:
    image: postgres:16
    container_name: gamelfg-db
    environment:
      POSTGRES_DB: app
      POSTGRES_USER: postgres
      # Пароль только для локальной лабы. В реальном проекте - через .env (не в git) или docker secret
      POSTGRES_PASSWORD: "1234"
    volumes:
      - db_data:/var/lib/postgresql/data
    ports:
      # Наружу отдаём только для отладки, сервису он не нужен
      - "5432:5432"
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U postgres -d app"]
      interval: 5s
      timeout: 3s
      retries: 10
      start_period: 10s
    networks:
      - backend
    restart: unless-stopped

  player-service:
    build:
      context: ./src/player-service
      dockerfile: Dockerfile
    image: player-service:1.0
    container_name: gamelfg-player
    environment:
      ASPNETCORE_URLS: http://+:8080
      ASPNETCORE_ENVIRONMENT: Production
      ConnectionStrings__Default: "Host=db;Port=5432;Database=app;Username=postgres;Password=1234"
    ports:
      - "8080:8080"
    depends_on:
      db:
        condition: service_healthy
    healthcheck:
      test: ["CMD-SHELL", "curl -fsS http://localhost:8080/health || exit 1"]
      interval: 10s
      timeout: 3s
      retries: 5
      start_period: 15s
    security_opt:
      - no-new-privileges:true
    cap_drop:
      - ALL
    networks:
      - backend
    restart: unless-stopped

volumes:
  db_data:

networks:
  backend:
    driver: bridge
```

Почему именно так:

1. **`Host=db` в строке подключения.** В сети compose имя сервиса работает как DNS-имя. Писать `localhost` нельзя: внутри контейнера это он сам, а не база.
2. **`ConnectionStrings__Default`.** ASP.NET автоматически читает переменные окружения с двойным подчёркиванием и превращает их в `ConnectionStrings:Default`. Пароль не лежит в коде и не попадает в образ.
3. **`depends_on` с `condition: service_healthy`.** Docker ждёт не "контейнер запущен", а "база реально отвечает на `pg_isready`". Иначе сервис стартует раньше базы и падает на первом запросе.
4. **Том `db_data`.** Данные PostgreSQL лежат в `/var/lib/postgresql/data`, а том живёт отдельно от контейнера. Удалили контейнер - данные на месте.
5. **Два healthcheck.** У базы свой, у сервиса свой. `docker compose ps` показывает состояние, а не просто "up".
6. **`no-new-privileges` и `cap_drop: ALL` у сервиса.** Приложение не может повысить привилегии и не имеет лишних capabilities. Ему нужен только сетевой порт выше 1024.
7. **Пароль `1234` прямо в файле.** Это осознанно для локальной лабы: если бы я спрятал его в `.env`, файл `.env` всё равно не должен ехать в git, и преподавателю было бы сложнее запустить. В реальном проекте здесь будет `.env` из хранилища секретов.

---

## 3. Код: база вместо памяти

На КТ3 данные лежали в `ConcurrentDictionary` и пропадали при перезапуске. Теперь всё идёт через EF Core.

Модель (`Models/Player.cs`):

```csharp
public class Player
{
    public int Id { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string Game { get; set; } = string.Empty;
    public string Rank { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
```

Контекст (`Data/AppDbContext.cs`):

```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var player = modelBuilder.Entity<Player>();

        player.ToTable("players");
        player.HasKey(p => p.Id);
        player.Property(p => p.Nickname).HasColumnName("nickname").HasMaxLength(32).IsRequired();
        player.Property(p => p.Game).HasColumnName("game").HasMaxLength(32).IsRequired();
        player.HasIndex(p => new { p.Game, p.Nickname }).IsUnique();
    }
}
```

Уникальный индекс `(game, nickname)` - это правило домена: один и тот же ник не может дважды числиться в одной игре. Проверка живёт в базе, а не в коде, поэтому её не обойти двумя одновременными запросами.

Ожидание базы на старте (`Data/DbInitializer.cs`): 15 попыток с паузой 2 секунды. Даже если healthcheck пропустит момент готовности, сервис не упадёт, а дождётся.

Запуск и health (`Program.cs`):

```csharp
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=app;Username=postgres;Password=1234";

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

var app = builder.Build();
await DbInitializer.EnsureDatabaseAsync(app.Services, app.Logger);

app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    var dbOk = await db.Database.CanConnectAsync(ct);
    return Results.Json(new { status = dbOk ? "ok" : "degraded", database = dbOk ? "up" : "down" },
        statusCode: dbOk ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});
```

Healthcheck теперь проверяет не только "процесс жив", но и доступность базы. Если база упала, `/health` отдаёт 503, и Docker помечает контейнер как нездоровый, а не делает вид, что всё хорошо.

Полный CRUD: `GET /players`, `GET /players/{id}`, `POST /players`, `PUT /players/{id}`, `DELETE /players/{id}`. Коды ответов: 200, 201, 204, 400 (валидация), 404 (нет игрока), 409 (дубль ника в игре).

Схема создаётся на старте через `EnsureCreatedAsync`. Для учебного проекта этого достаточно. В реальном - EF-миграции и отдельный шаг деплоя, чтобы схема менялась контролируемо.

---

## 4. Запуск

```powershell
docker compose config
docker compose down -v
docker compose up -d --build
docker compose ps
```

```
NAME             IMAGE                SERVICE          STATUS                    PORTS
gamelfg-db       postgres:16          db                Up 32 seconds (healthy)   0.0.0.0:5432->5432/tcp
gamelfg-player   player-service:1.0   player-service    Up 26 seconds (healthy)   0.0.0.0:8080->8080/tcp
```

Оба контейнера `healthy`. Порядок запуска правильный: сначала база, потом сервис.

Схема создалась сама, это видно в логах сервиса:

```
gamelfg-player  | info: Microsoft.EntityFrameworkCore.Database.Command[20101]
gamelfg-player  |       Executed DbCommand (13ms)
gamelfg-player  |       CREATE TABLE players (
gamelfg-player  |           id integer GENERATED BY DEFAULT AS IDENTITY,
gamelfg-player  |           nickname character varying(32) NOT NULL,
```

То есть запросы идут настоящим SQL в PostgreSQL, а не в память.

---

## 5. Проверка CRUD

| Запрос | Ожидание | Результат |
| --- | --- | --- |
| `GET /health` | 200, база доступна | `{"status":"ok","database":"up"}`, HTTP 200 |
| `GET /players` (пусто) | 200, пустой массив | `[]` |
| `POST /players` (3 штуки) | 201, запись в базе | `id` 1, 2, 3 с `createdAt` |
| `POST /players` дубль | 409 | `{"error":"player with this nickname already exists in this game","code":409}` |
| `POST /players` без ника | 400 | `{"error":"nickname is required","code":400}` |
| `GET /players` | 200, список | три игрока |
| `PUT /players/1` | 200, ранг обновлён | `"rank":"LE"` вместо `MG2` |
| `GET /players/1` | 200 | обновлённые данные |
| `DELETE /players/3` | 204 | `HTTP 204` |
| `GET /players/3` | 404 | `{"error":"player not found","id":3,"code":404}` |

Тело запросов лежало в файлах (`p1.json`, `p2.json`, `p3.json`, `p1upd.json`, `bad.json`), потому что в PowerShell кавычки в JSON съедаются оболочкой.

---

## 6. Данные действительно в PostgreSQL

Заглядываю в базу напрямую, не через API:

```powershell
docker compose exec -T db psql -U postgres -d app -c '\dt'
```

```
 Schema |  Name   | Type  |  Owner
--------+---------+-------+----------
 public | players | table | postgres
```

```powershell
docker compose exec -T db psql -U postgres -d app -c 'select id, nickname, game, rank, region from players order by id;'
```

```
 id | nickname | game  |  rank  | region
----+----------+-------+--------+--------
  1 | Stepan   | cs2   | LE     | eu
  2 | shadow   | dota2 | Legend | ru
(2 rows)
```

Здесь видно и результат `PUT`: у первого игрока ранг `LE`, а не `MG2`. То есть обновление дошло до базы, а не осталось в памяти процесса.

---

## 7. Данные переживают перезапуск

```powershell
docker compose down
docker compose ps -a
docker volume ls
```

```
DRIVER    VOLUME NAME
local     gamelfg_db_data
```

`down` удалил контейнеры и сеть, но том остался. Поднимаю заново:

```powershell
docker compose up -d
curl.exe -s http://localhost:8080/health
curl.exe -s http://localhost:8080/players
```

```
{"status":"ok","service":"player-service","database":"up","time":"2026-12-14T12:37:34Z"}
[{"id":1,"nickname":"Stepan","game":"cs2","rank":"LE","region":"eu",...},
 {"id":2,"nickname":"shadow","game":"dota2","rank":"Legend","region":"ru",...}]
```

Контейнеры новые, а данные те же. Это и есть работа тома.

---

## 8. Обратный опыт: `down -v` стирает данные

```powershell
docker compose down -v
docker compose up -d
curl.exe -s http://localhost:8080/players
```

```
[]
```

Флаг `-v` удаляет том вместе с контейнерами, база создаётся с нуля. Полезно знать разницу: `down` - остановка с сохранением данных, `down -v` - полная очистка. Второе удобно для повторяемой проверки, но в рабочем окружении это выстрел в ногу.

---

## 9. Что можно улучшить

1. **Пароль в файле.** Для лабы нормально, для работы - `.env`, Docker secrets или хранилище вроде Vault.
2. **Миграции вместо `EnsureCreated`.** Сейчас схема создаётся один раз и не отслеживает изменения. EF-миграции дают версионирование схемы и откат.
3. **Порт базы наружу.** `5432:5432` нужен только для отладки. В норме база доступна только внутри сети compose.
4. **Пиннинг образов по digest.** `postgres:16` - плавающий тег. Для воспроизводимости лучше фиксировать `@sha256:...`.
5. **Секреты в переменных окружения видны в `docker inspect`.** Это следующий шаг к нормальному хранению секретов.
6. **Бэкапы тома.** Сейчас `pg_dump` вручную. По-хорошему это регулярная задача по расписанию.

---

## 10. Итог

1. Сервис и база поднимаются одной командой `docker compose up -d`, оба проходят healthcheck.
2. CRUD работает полностью, включая валидацию, 404 и конфликт уникальности на уровне базы.
3. Данные лежат в PostgreSQL и переживают перезапуск контейнеров, что и было главной задачей этапа.
4. Что осталось как долг (пароль, миграции, порт базы) - выписано честно, а не спрятано.

## 11. Как воспроизвести

```powershell
cd C:\Users\ellst\DevSecOps_Project
docker compose up -d --build
docker compose ps
curl.exe -s http://localhost:8080/health
docker compose exec -T db psql -U postgres -d app -c 'select * from players;'
docker compose down
```
