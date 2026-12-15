# Сценарий видео-защиты (КТ6)

**Длительность:** 5-7 минут
**Что нужно заранее:** Docker Desktop запущен, стек поднят, папка репозитория открыта в терминале, открыт GitHub с репозиторием.

Ниже план по шагам: что показывать на экране и что говорить. Текст можно читать своими словами, главное не терять порядок.

---

## 0. Вступление (20 секунд)

На экране: GitHub, страница репозитория.

Сказать: "Проект называется GameLFG, это сервис поиска напарников для игр. Сделан по этапам, каждый этап помечен тегом, все отчёты лежат в папке docs. Финальная часть - три сервиса, шлюз, база и кеш, всё поднимается одним docker compose up."

---

## 1. Структура проекта (40 секунд)

На экране: дерево репозитория.

Показать и назвать:

1. `src/player-service`, `src/lobby-service`, `src/match-service` - три сервиса, у каждого свой Dockerfile.
2. `gateway/nginx.conf` - шлюз.
3. `docker-compose.yml` - всё вместе.
4. `docs/` - отчёты по этапам и архитектура.

---

## 2. Запуск (40 секунд)

Команды:

```powershell
docker compose ps
docker compose up -d --build
docker compose ps
```

Сказать: "Пять контейнеров: шлюз, три сервиса, база и Redis. У сервисов и базы есть healthcheck, поэтому видно не просто 'запущен', а 'работает'."

Показать строки со `(healthy)`.

---

## 3. Шлюз: ключ и лимит (60 секунд)

Команды:

```powershell
curl.exe -s http://localhost:8090/gateway/health
curl.exe -s http://localhost:8090/players
curl.exe -s -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/players
```

Сказать: "Наружу открыт только шлюз. Без ключа он отдаёт 401, с ключом пропускает. Ключ проверяется через auth_request, чтобы не ломать POST без тела."

Показать лимит:

```powershell
1..40 | ForEach-Object { curl.exe -s -o NUL -w "%{http_code} " -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/players }
```

Сказать: "40 запросов подряд: часть проходит, остальные отбиваются кодом 429. Это rate limit, 5 запросов в секунду с адреса."

---

## 4. Сквозной сценарий (2 минуты)

Порядок ровно как в жизни: игроки, лобби, заявки, матч.

**4.1. Игроки**

```powershell
curl.exe -s -X POST http://localhost:8090/players -H "X-Api-Key: lfg-demo-key-2026" -H "Content-Type: application/json" -d '{"nickname":"Stepan","game":"cs2","rank":"LE","region":"eu"}'
curl.exe -s -X POST http://localhost:8090/players -H "X-Api-Key: lfg-demo-key-2026" -H "Content-Type: application/json" -d '{"nickname":"shadow","game":"cs2","rank":"MGE","region":"eu"}'
```

**4.2. Лобби и проверка владельца**

```powershell
curl.exe -s -X POST http://localhost:8090/lobbies -H "X-Api-Key: lfg-demo-key-2026" -H "Content-Type: application/json" -d '{"ownerId":999,"game":"cs2","slotsTotal":2}'
```

Сказать: "Владельца с таким id нет, и lobby-service сходил в player-service, получил 404 и вернул 400. Это межсервисный вызов."

Потом создать нормальное лобби с `ownerId` существующего игрока.

**4.3. Заявки и дубль**

```powershell
curl.exe -s -X POST http://localhost:8090/lobbies/1/applications -H "X-Api-Key: lfg-demo-key-2026" -H "Content-Type: application/json" -d '{"playerId":2,"message":"готов"}'
```

Повторить тот же запрос: вернётся 409, потому что одна заявка на игрока. Сказать: "Проверку делает база, уникальный индекс, а не код."

**4.4. Приём заявки и статус**

```powershell
curl.exe -s -X POST http://localhost:8090/lobbies/1/applications/1/accept -H "X-Api-Key: lfg-demo-key-2026"
curl.exe -s -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/lobbies/1
```

Сказать: "Когда слоты заняты, статус сам становится full, и новые заявки отбиваются."

**4.5. Матч и история**

```powershell
curl.exe -s -X POST http://localhost:8090/matches -H "X-Api-Key: lfg-demo-key-2026" -H "Content-Type: application/json" -d '{"lobbyId":1,"game":"cs2","score":"13:7","winnerTeam":"a","participants":[{"playerId":1,"team":"a"},{"playerId":2,"team":"b"}]}'
curl.exe -s -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/matches
```

Сказать: "match-service сначала проверяет у lobby-service, что лобби существует, потом пишет историю."

---

## 5. База и схемы (40 секунд)

```powershell
docker compose exec -T db psql -U postgres -d app -c "select table_schema, table_name from information_schema.tables where table_schema in ('player','lobby','match') order by 1,2;"
docker compose exec -T db psql -U postgres -d app -c "select id, owner_id, status from lobby.lobbies;"
```

Сказать: "Одна база, но у каждого сервиса своя схема. Чужие таблицы напрямую не читаются. Схема накатывается миграциями при старте сервиса, потому что EnsureCreated в общей базе не работает."

---

## 6. Архитектура (40 секунд)

Открыть `docs/architecture.md` или картинку контейнеров.

Сказать: "Схема C4: шлюз, три сервиса, PostgreSQL, Redis. Redis держит кеш открытых лобби, список лобби смотрят чаще всего. Источник истины - база, кеш можно потерять."

---

## 7. Безопасность (40 секунд)

Перечислить коротко, без чтения:

1. Наружу только шлюз.
2. API-key и rate limit на шлюзе.
3. Все сервисы не под root, `cap_drop: ALL`, `no-new-privileges`.
4. В сборке нашлась уязвимая зависимость Pkcs 9.0.0, подняли до 11.0.1.
5. Пароли в compose - это долг для лабы, в реальном проекте секреты.

---

## 8. Что дальше (20 секунд)

Сказать: "Ограничения знаю: нет нормальной аутентификации, порты базы и кеша торчат для отладки, ключ шлюза в конфиге. Следующие шаги - JWT и роли, секреты через vault, закрыть внутренние порты."

---

## Подсказки на случай сбоя

1. Если контейнер не поднялся: `docker compose ps`, потом `docker compose logs <имя> --tail 30`.
2. Если шлюз отдаёт 401: проверить заголовок `X-Api-Key` (ключ `lfg-demo-key-2026`).
3. Если 429: подождать пару секунд, лимит 5 в секунду.
4. Если POST без тела: через шлюз работает, но с `-d ''` надёжнее.
5. Если база «пустая»: `docker compose down -v` стирает данные, поднимать без этого флага.
