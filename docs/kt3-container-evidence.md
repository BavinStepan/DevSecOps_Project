# КТ3. Контейнеризация сервиса

**Дисциплина:** Введение в DevSecOps
**Студент:** Бавин Степан
**Дата:** 13.12.2026
**Сервис:** `player-service` (GameLFG, профили игроков)
**Стек:** .NET 10 minimal API, Docker 29.9.3, образ `player-service:1.0`

---

## 1. Что требовалось

Обернуть свой сервис в Docker: написать Dockerfile, собрать образ, запустить контейнер, показать, что сервис отвечает на запросы извне контейнера, и снять доказательства.

Сделано всё: образ собирается, контейнер стартует, эндпоинты отвечают по `localhost:8080`, сервис работает от непривилегированного пользователя, HEALTHCHECK у образа в состоянии `healthy`.

---

## 2. Dockerfile и решения по нему

```dockerfile
# Сборка
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PlayerService.csproj ./
RUN dotnet restore

COPY . .
RUN dotnet publish -c Release -o /app --no-restore

# Запуск
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# curl нужен для HEALTHCHECK: в образе aspnet его нет
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Непривилегированный пользователь из образа (uid 1654), от root сервис не работает
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "PlayerService.dll"]
```

Почему так:

1. **Многоэтапная сборка.** SDK-образ весит больше гигабайта, в рантайм он не нужен. Копируем в финальный образ только результат `dotnet publish`, поэтому в образ не попадают ни компилятор, ни исходники, ни NuGet-кеш.
2. **Сначала restore, потом COPY всего.** Слой с `dotnet restore` кешируется и переиспользуется, пока не поменялся `PlayerService.csproj`. Полная пересборка занимает секунды, а не минуты.
3. **`--no-install-recommends` и чистка `/var/lib/apt/lists/*`** в одном слое `RUN`: меньше пакетов, меньше мусора в образе.
4. **`USER $APP_UID`** - сервис не работает от root. Если приложение подобьют через RCE, атакующий получит uid 1654, а не uid 0.
5. **HEALTHCHECK** - Docker сам проверяет `/health` каждые 30 секунд. Без этого `docker ps` показывает только "запущен", но не "работает".
6. **`.dockerignore`** (`bin/`, `obj/`, `.vs/`, `*.user`, `Dockerfile`, `.dockerignore`) - в контекст сборки не уезжает локальный мусор и артефакты.

---

## 3. Сборка образа

```powershell
docker build -t player-service:1.0 .
```

Хвост лога:

```
#15 [stage-1 4/4] COPY --from=build /app ./
#15 CACHED

#16 exporting to image
#16 exporting layers done
#16 exporting manifest list sha256:470f5f778d6b9534b53516d595516820f67ba4b90e41f134a93d27d998cb90e2 0.1s done
#16 naming to docker.io/library/player-service:1.0 done
#16 DONE 0.3s
```

```
IMAGE                ID             DISK USAGE   CONTENT SIZE   EXTRA
player-service:1.0   470f5f778d6b        360MB          103MB
```

360 МБ на диске и 103 МБ в сжатом виде - это рантайм ASP.NET + curl. Если бы собирали в один этап из SDK-образа, было бы около 1.1 ГБ.

---

## 4. Запуск контейнера

```powershell
docker run -d --name player-api -p 8080:8080 player-service:1.0
```

```
bb8174ac364718a56916cd8df31baff875e13ede7de51ce82189b19887cb6bde
```

```powershell
docker ps
```

```
NAMES        IMAGE                STATUS                    PORTS
player-api   player-service:1.0   Up 17 seconds (healthy)   0.0.0.0:8080->8080/tcp, [::]:8080->8080/tcp
```

`(healthy)` - это отработал HEALTHCHECK. Порт `8080` контейнера проброшен на `8080` хоста, поэтому сервис доступен снаружи.

Проверка, что внутри не root:

```powershell
docker exec player-api id
```

```
uid=1654(app) gid=1654(app) groups=1654(app)
```

---

## 5. Проверка API с хоста

| Запрос | Ожидание | Факт |
|---|---|---|
| `GET /health` | 200 + статус | `{"status":"ok","service":"player-service",...}` |
| `GET /players` (пусто) | 200 + `[]` | `[]` |
| `POST /players` | создание | `{"id":1,"nickname":"Stepan","game":"cs2","rank":"MG2","region":"eu"}` |
| `POST /players` (второй) | создание | `{"id":2,"nickname":"shadow","game":"dota2","rank":"Legend","region":"ru"}` |
| `GET /players` | 200 + список | оба игрока в массиве |
| `GET /players/2` | 200 | игрок `shadow`, `HTTP 200` |
| `GET /players/99` | 404 | `{"error":"player not found","code":404}`, `HTTP 404` |
| `POST /players` без nickname | 400 | `{"error":"nickname is required","code":400}`, `HTTP 400` |
| `DELETE /players/1` | 204 | `HTTP 204` |

Сырые запросы:

```powershell
curl.exe -s http://localhost:8080/health
curl.exe -s -X POST http://localhost:8080/players -H 'Content-Type: application/json' -d '@p1.json'
curl.exe -s http://localhost:8080/players
curl.exe -s -w "`nHTTP %{http_code}`n" http://localhost:8080/players/99
curl.exe -s -o NUL -w "HTTP %{http_code}`n" -X DELETE http://localhost:8080/players/1
```

Тело для POST лежало в файле (`p1.json`, `p2.json`, `bad.json`), а не в командной строке: в PowerShell кавычки в JSON съедаются, через `-d @file` проще и воспроизводимее.

---

## 6. Логи контейнера

```powershell
docker logs player-api
```

```
warn: Microsoft.AspNetCore.Hosting.Diagnostics[15]
      Overriding HTTP_PORTS '8080' and HTTPS_PORTS ''. Binding to values defined by URLS instead 'http://+:8080'.
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://[::]:8080
info: Microsoft.Hosting.Lifetime[0]
      Application started. Press Ctrl+C to shut down.
info: Microsoft.Hosting.Lifetime[0]
      Hosting environment: Production
info: Microsoft.Hosting.Lifetime[0]
      Content root path: /app
```

Warning про `HTTP_PORTS` безобидный: базовый образ задаёт `HTTP_PORTS=8080`, а у нас ещё и `ASPNETCORE_URLS`. Значения совпадают, поэтому приложение просто слушает 8080. Если хочется убрать шум, достаточно оставить что-то одно.

Отдельно видно, что приложение стартует в окружении `Production`: значит, режим разработки и подробные стектрейсы в ответах не утекут наружу.

---

## 7. Состояние контейнера

```powershell
docker inspect player-api --format '{{.State.Status}} | health={{.State.Health.Status}} | user={{.Config.User}} | port={{range $p, $b := .NetworkSettings.Ports}}{{$p}} {{end}}'
```

```
running | health=healthy | user=1654 | port=8080/tcp
```

```powershell
docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}'
```

```
NAME         CPU %     MEM USAGE / LIMIT
player-api   0.24%     29.48MiB / 7.675GiB
```

На пустом сервисе около 30 МБ памяти и почти нулевой CPU - нормальная база для minimal API.

---

## 8. Остановка, повторный старт и честное ограничение

```powershell
docker stop player-api
docker ps -a
```

```
NAMES        STATUS
player-api   Exited (0) 1 second ago
```

Код выхода `0` - приложение завершилось штатно по SIGTERM, а не упало.

```powershell
docker start player-api
curl.exe -s http://localhost:8080/health
curl.exe -s http://localhost:8080/players
```

```
{"status":"ok","service":"player-service","time":"2026-12-13T12:50:37+00:00"}
[]
```

Сервис поднялся, но список игроков пустой: данные лежат в `ConcurrentDictionary` в памяти процесса. Контейнер перезапустили - память обнулилась. Это ожидаемо для текущего этапа: постоянное хранилище появляется на КТ4 вместе с PostgreSQL и volume. Именно поэтому здесь и не делаю вид, что "всё сохраняется": на этом шаге проверяется контейнеризация, а не хранение.

Сам контейнер после снятия доказательств удалён, чтобы не занимать порт:

```powershell
docker rm -f player-api
```

---

## 9. Что можно улучшить (и что заложено на следующие этапы)

1. **Пиннинг базовых образов по digest.** Сейчас `mcr.microsoft.com/dotnet/aspnet:10.0` - тег, он может переехать. Для воспроизводимых сборок лучше фиксировать `@sha256:...` или хотя бы конкретную версию патча.
2. **Сканирование образа.** `docker scout cves player-service:1.0` или Trivy в CI - следующий логичный шаг, на КТ3 руками не гонял.
3. **Постоянное хранилище.** PostgreSQL + volume, это КТ4.
4. **Запуск не от root** уже сделан, но стоит добавить `read_only: true` и `cap_drop: [ALL]` на уровне compose - вернусь к этому в КТ4.
5. **Секреты.** В образе сейчас нет секретов вообще, и это правильно: строка подключения к базе появится через переменные окружения и `.env`, а не внутри Dockerfile.

---

## 10. Артефакты

| Файл | Что это |
|---|---|
| `src/player-service/Dockerfile` | сборка и запуск образа |
| `src/player-service/.dockerignore` | что не едет в контекст сборки |
| `src/player-service/Program.cs` | minimal API: health, players CRUD в памяти |
| `docs/kt3-container-evidence.md` | этот отчёт |

Воспроизвести:

```powershell
cd src/player-service
docker build -t player-service:1.0 .
docker run -d --name player-api -p 8080:8080 player-service:1.0
curl.exe -s http://localhost:8080/health
```
