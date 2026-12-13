# План API

Единый документ по всем трём сервисам. Формат ответов - JSON, коды - стандартные HTTP.

## Общие правила

1. Базовый путь у каждого сервиса свой: `/players`, `/lobbies`, `/matches`.
2. Внутренние вызовы между сервисами идут по имени сервиса в сети Docker Compose
  (например, `http://player-service:8081`), а не по `localhost`.
1. Настройки подключения и порты берутся из переменных окружения, не из кода.
2. Ошибки возвращаются в одном формате: `{ "error": "текст", "code": 404 }`.

## player-service

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | `/health` | проверка живости сервиса |
| GET | `/players` | список игроков |
| GET | `/players/{id}` | профиль игрока |
| POST | `/players` | создать профиль |
| PUT | `/players/{id}` | обновить профиль |
| DELETE | `/players/{id}` | удалить профиль |

Пример создания:

```json
{
  "nickname": "night_owl",
  "game": "Dota 2",
  "rank": "Legend",
  "region": "EU"
}
```

## lobby-service

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | `/health` | проверка живости сервиса |
| GET | `/lobbies` | список лобби, фильтр `?status=open` |
| GET | `/lobbies/{id}` | одно лобби с заявками |
| POST | `/lobbies` | создать лобби |
| PUT | `/lobbies/{id}` | изменить лобби |
| DELETE | `/lobbies/{id}` | удалить лобби |
| POST | `/lobbies/{id}/applications` | подать заявку |
| PATCH | `/lobbies/{id}/applications/{appId}` | принять или отклонить заявку |

Пример создания лобби:

```json
{
  "game": "Dota 2",
  "mode": "ranked",
  "slots": 5,
  "ownerId": 1
}
```

Правило: при принятии заявки счётчик собранных игроков растёт;
когда он равен `slots`, статус лобби становится `full`.

## match-service

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | `/health` | проверка живости сервиса |
| GET | `/matches` | история матчей |
| GET | `/matches/{id}` | один матч |
| POST | `/matches` | зафиксировать матч |
| DELETE | `/matches/{id}` | удалить запись |

Пример фиксации матча:

```json
{
  "lobbyId": 1,
  "playerIds": [1, 2],
  "result": "win",
  "durationMinutes": 42
}
```

## Взаимодействие сервисов

```text
Client -> API Gateway -> lobby-service  -> player-service (проверка игрока)
                      -> match-service  -> lobby-service (проверка лобби)
                      -> player-service
                                      -> PostgreSQL
                                      -> Redis (кеш списка открытых лобби)
```

1. `lobby-service` при создании заявки проверяет через `player-service`, что игрок существует.
2. `match-service` при фиксации матча уточняет у `lobby-service` состав лобби.
3. `Redis` кеширует `GET /lobbies?status=open` на короткое время: чтений на порядок
  больше, чем изменений.

## Переменные окружения (предварительно)

| Переменная | Где используется |
| --- | --- |
| `ConnectionStrings__Default` | все сервисы, подключение к PostgreSQL |
| `REDIS__Connection` | lobby-service |
| `PLAYER_SERVICE_URL` | lobby-service, match-service |
| `LOBBY_SERVICE_URL` | match-service |
| `ASPNETCORE_URLS` | все сервисы, порт прослушивания |

## API Gateway

Единая точка входа для клиента. Проксирует запросы к сервисам по префиксу пути
и проверяет API-ключ клиента (заголовок `X-Api-Key`).

| Префикс Gateway | Куда проксируется |
| --- | --- |
| `/api/players/**` | `player-service` |
| `/api/lobbies/**` | `lobby-service` |
| `/api/matches/**` | `match-service` |

Зачем нужен Gateway:

1. клиент знает один адрес, а не три;
2. проверка ключа и ограничение частоты запросов делаются в одном месте;
3. внутренние адреса сервисов не выходят наружу.

## Валидация и коды ошибок

| Ситуация | Код | Ответ |
| --- | --- | --- |
| нет обязательного поля | 400 | `{ "error": "game is required", "code": 400 }` |
| игрок не найден | 404 | `{ "error": "player not found", "code": 404 }` |
| в лобби нет свободных мест | 409 | `{ "error": "lobby is full", "code": 409 }` |
| повторная заявка того же игрока | 409 | `{ "error": "application already exists", "code": 409 }` |
| нет или неверный API-ключ | 401 | `{ "error": "unauthorized", "code": 401 }` |
