# Финальный проект: GameLFG

**Дисциплина:** Введение в DevSecOps
**Студент:** Бавин Степан
**Дата:** 15.12.2026
**Тема:** сервис поиска напарников для игр

---

## 1. Что требовалось

Собрать всё, что делалось на предыдущих этапах, в один работающий проект: несколько сервисов со своими API и Dockerfile, взаимодействие между ними по HTTP, одна база, схема архитектуры, README, доказательства работы запросами и видео-защита.

---

## 2. Что получилось

Система из пяти контейнеров, поднимается одной командой:

| Контейнер | Что делает | Порт на хосте |
| --- | --- | --- |
| `gamelfg-gateway` | NGINX: единая точка входа, проверка API-key, rate limit, маршрутизация | 8090 |
| `gamelfg-player` | профили игроков: ник, игра, ранг, регион | 8080 |
| `gamelfg-lobby` | лобби и заявки, кеш открытых лобби в Redis | 8082 |
| `gamelfg-match` | история завершённых матчей | 8083 |
| `gamelfg-db` | PostgreSQL 16, схемы `player`, `lobby`, `match` | 5432 |
| `gamelfg-redis` | кеш активных лобби | 6379 |

Взаимодействие: клиент -> шлюз -> сервис. Сервисы между собой тоже по HTTP: `lobby-service` спрашивает у `player-service`, существует ли игрок, а `match-service` спрашивает у `lobby-service`, существует ли лобби. Каждый сервис работает со своей схемой в общей базе и не читает чужие таблицы напрямую.

---

## 3. Как запустить

```powershell
cd C:\Users\ellst\DevSecOps_Project
docker compose up -d --build
docker compose ps
```

Все запросы идут через шлюз с ключом:

```powershell
curl.exe -s -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/players
```

Без ключа шлюз отвечает 401:

```json
{"error":"api key is missing or invalid","code":401}
```

---

## 4. API по сервисам

**player-service** (через шлюз: `/players`)

| Метод | Путь | Что делает |
| --- | --- | --- |
| GET | `/health` | проверка сервиса и базы |
| GET | `/players` | список игроков |
| GET | `/players/{id}` | один игрок |
| POST | `/players` | создать игрока |
| PUT | `/players/{id}` | изменить игрока |
| DELETE | `/players/{id}` | удалить игрока |

**lobby-service** (`/lobbies`)

| Метод | Путь | Что делает |
| --- | --- | --- |
| GET | `/health` | база, кеш, доступность player-service |
| GET | `/lobbies?game=&status=` | список, по умолчанию только открытые |
| GET | `/lobbies/{id}` | одно лобби |
| POST | `/lobbies` | создать лобби (проверяет владельца в player-service) |
| PUT | `/lobbies/{id}` | изменить лобби |
| DELETE | `/lobbies/{id}` | удалить лобби вместе с заявками |
| GET | `/lobbies/{id}/applications` | заявки лобби |
| POST | `/lobbies/{id}/applications` | подать заявку |
| POST | `/lobbies/{id}/applications/{appId}/accept` | принять заявку |
| DELETE | `/lobbies/{id}/applications/{appId}` | отозвать заявку |

**match-service** (`/matches`)

| Метод | Путь | Что делает |
| --- | --- | --- |
| GET | `/health` | база и доступность lobby-service |
| GET | `/matches?game=&playerId=` | история матчей с фильтрами |
| GET | `/matches/{id}` | один матч с участниками |
| POST | `/matches` | записать матч (проверяет лобби в lobby-service) |
| DELETE | `/matches/{id}` | удалить запись |

---

## 5. Сквозной сценарий и доказательства

Ниже реальные ответы с прогона, не пересказ.

**Шаг 1. Поднятие стека.**

```
NAME              STATUS
gamelfg-db        Up (healthy)
gamelfg-gateway   Up
gamelfg-lobby     Up (healthy)
gamelfg-match     Up (healthy)
gamelfg-player    Up (healthy)
gamelfg-redis     Up (healthy)
```

**Шаг 2. Проверка шлюза и ключа.**

```
GET  /gateway/health  -> 200 {"status":"ok","service":"gateway","upstreams":[...]}
GET  /players (без ключа) -> 401 {"error":"api key is missing or invalid","code":401}
GET  /players (с ключом)  -> 200 список игроков
```

**Шаг 3. Создание игроков через шлюз.**

```
POST /players -> 201 {"id":1,"nickname":"Stepan","game":"cs2","rank":"LE","region":"eu",...}
POST /players -> 201 {"id":2,"nickname":"shadow","game":"dota2","rank":"Legend","region":"ru",...}
POST /players -> 201 {"id":3,"nickname":"mira","game":"cs2","rank":"DMG","region":"eu",...}
POST /players -> 201 {"id":4,"nickname":"nova","game":"cs2","rank":"MGE","region":"eu",...}
```

**Шаг 4. Лобби и межсервисная проверка владельца.**

```
POST /lobbies (ownerId 999) -> 400 {"error":"owner does not exist in player-service","code":400}
POST /lobbies (ownerId 1)   -> 201 {"id":1,"ownerId":1,"game":"cs2","slotsTotal":2,"status":"open",...}
```

Этот 400 - доказательство, что `lobby-service` реально ходит в `player-service`, а не проверяет всё у себя.

**Шаг 5. Заявки и правило "одна заявка на игрока".**

```
POST /lobbies/1/applications (player 2)  -> 201
POST /lobbies/1/applications (player 3)  -> 201
POST /lobbies/1/applications (player 2)  -> 409 {"error":"player already applied to this lobby","code":409}
```

**Шаг 6. Приём заявок и автоматическая смена статуса.**

```
POST /lobbies/1/applications/1/accept -> 200 {"status":"open",...}
POST /lobbies/1/applications/2/accept -> 200 {"status":"full",...}
GET  /lobbies/1 -> {"status":"full","slotsTotal":2,...}
```

Когда все слоты заняты, лобби само переходит в `full`, и новые заявки получают 409.

**Шаг 7. Матч и история.**

```
POST /matches -> 201 {"id":1,"lobbyId":1,"score":"13:7","winnerTeam":"a","participants":[4 игрока]}
GET  /matches -> [ {...матч с участниками...} ]
GET  /matches?playerId=2 -> [ {...тот же матч...} ]
POST /matches (lobbyId 999) -> 400 {"error":"lobby does not exist in lobby-service","code":400}
```

Ещё одно доказательство межсервисного вызова: `match-service` проверяет лобби у `lobby-service`.

**Шаг 8. Данные в базе.**

```
 table_schema | table_name
--------------+-------------
 lobby        | applications
 lobby        | lobbies
 match        | matches
 match        | participants
 player       | players
```

**Шаг 9. Rate limit.**

40 запросов подряд с ключом: 19 прошли, 21 отбит кодом 429. В логах шлюза:

```
limiting requests, excess: 10.260 by zone "api", client: 172.18.0.1
```

---

## 6. База и миграции

1. Одна база `app`, три схемы: `player`, `lobby`, `match`. Таблицы создаются миграциями EF Core при старте каждого сервиса.
2. Почему миграции, а не `EnsureCreated`: `EnsureCreated` создаёт базу целиком и не умеет «добавить недостающее». С несколькими сервисами второй просто увидел бы существующую базу и не создал свои таблицы.
3. Ограничения домена проверяются базой: уникальный ник в игре (`player`), уникальный индекс `(game, nickname)`, одна заявка на игрока в лобби (`lobby`), уникальная пара матч-игрок (`match`).

---

## 7. Безопасность: что сделано и зачем

1. **Единая точка входа.** Наружу открыт только шлюз. Внутренние сервисы доступны только в сети compose, хотя порты и проброшены для отладки: в рабочем варианте их стоит закрыть.
2. **API-key на шлюзе.** Без заголовка `X-Api-Key` любой запрос к API получает 401. Проверка вынесена в `auth_request`, чтобы не ломать POST без тела.
3. **Rate limit.** 5 запросов в секунду с адреса, всплеск до 10, лишние отбиваются кодом 429.
4. **Сервисы не под root.** Во всех трёх Dockerfile стоит `USER $APP_UID` (uid 1654).
5. **Минимальные права контейнера.** `cap_drop: ALL` и `no-new-privileges: true` у сервисов.
6. **Секреты.** Пароль базы и ключ шлюза лежат в compose и конфиге для лабы; в реальном проекте это `.env` вне git или docker secrets. Это записано как долг, а не спрятано.
7. **Зависимости.** При сборке нашлась уязвимая транзитивная библиотека `System.Security.Cryptography.Pkcs` 9.0.0 (две известные уязвимости). Подняли до 11.0.1, предупреждения ушли.
8. **Healthcheck.** У базы, Redis и всех сервисов есть проверка здоровья, у сервисов она смотрит ещё и на соседей.

---

## 8. Ограничения

1. Нет аутентификации пользователей: API-key один на всех, ролей нет. Для портфолио это следующий шаг.
2. Порт базы и Redis опубликованы наружу для отладки.
3. Кеш только для списка открытых лобби; инвалидация через счётчик версий, без точечного удаления.
4. Ключ шлюза лежит в конфиге в открытом виде.
5. Миграции накатываются на старте сервиса, отдельного шага деплоя нет.

Каждый пункт - потенциальная тема для вопросов на защите, поэтому он назван честно.

---

## 9. Видео-защита

План записи, что и в каком порядке показывать: `docs/video-script.md`.

## 10. Файлы

| Что | Где |
| --- | --- |
| Compose на всё | `docker-compose.yml` |
| Шлюз | `gateway/nginx.conf` |
| Сервисы | `src/player-service`, `src/lobby-service`, `src/match-service` |
| Архитектура C4 | `docs/architecture.md`, `docs/architecture.drawio` |
| Отчёты по этапам | `docs/README.md` |
