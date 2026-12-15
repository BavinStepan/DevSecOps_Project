# GameLFG - сервис поиска напарников для игр

Учебный проект по дисциплине "Введение в DevSecOps" (IThub).

## Где смотреть отчёты по этапам

Каждая контрольная точка закрыта отдельным отчётом с командами и реальным выводом. Полный список с хешами коммитов: [docs/README.md](docs/README.md).

1. КТ1 Git: [docs/git-conflict.md](docs/git-conflict.md)
2. КТ2 Linux: [docs/linux-report.md](docs/linux-report.md)
3. КТ3 Контейнер: [docs/kt3-container-evidence.md](docs/kt3-container-evidence.md)
4. КТ4 Compose: [docs/kt4-compose-evidence.md](docs/kt4-compose-evidence.md)
5. КТ5 Архитектура: [docs/architecture.md](docs/architecture.md)
6. КТ6 Финал: [docs/final-report.md](docs/final-report.md)

## О проекте

Игроки часто ищут напарников вручную: в чатах, на форумах, в случайных Discord-каналах.
Из-за этого сложно понять, кто с кем уже договорился, кто подходит по рангу и сколько
мест осталось в команде.

GameLFG - это сервис, в котором игрок создаёт лобби под конкретную игру и режим,
а другие игроки подают заявки на вступление. Когда команда собрана, матч проводится
и его результат сохраняется в истории.

## Как это работает

1. Игрок регистрируется - создаётся профиль с ником, игрой, рангом и регионом.
2. Он создаёт лобби: игра, режим, сколько игроков нужно, статус "открыто".
3. Другой игрок видит список открытых лобби и подаёт заявку.
4. Когда все места заняты, лобби переходит в статус "собрано".
5. По итогу матча сохраняется запись в истории: участники, результат, время.

## Сервисы

| Сервис | Ответственность |
| --- | --- |
| **player-service** | профили игроков: ник, игра, ранг, регион |
| **lobby-service** | лобби и заявки на вступление, статусы лобби |
| **match-service** | фиксация и история завершённых матчей |

Сервисы общаются между собой по HTTP и работают с одной базой PostgreSQL,
каждый в своей схеме.

## Технологии

1. .NET / ASP.NET Core (minimal API) - все сервисы
2. PostgreSQL 16 - единая база как отдельный сервис Docker Compose
3. Redis - кеш списка активных лобби
4. Docker + Docker Compose - сборка и запуск всей системы
5. GitHub - репозиторий, ветки, история изменений

## Структура репозитория

```text
DevSecOps_Project/
  README.md            - описание проекта, инструкция запуска, ссылки на отчёты
  docker-compose.yml   - сервис и PostgreSQL для локального запуска
  project-notes.md     - заметки: идея, сценарий, сущности, границы
  api-plan.md          - план API всех трёх сервисов
  docs/                - отчёты по контрольным точкам, см. docs/README.md
  gateway/nginx.conf   - шлюз: ключ, лимиты, маршрутизация
  src/player-service/  - сервис профилей: код, Dockerfile, миграции
  src/lobby-service/   - лобби и заявки, кеш в Redis
  src/match-service/   - история матчей
  .gitignore           - исключения для .NET и локальных настроек
```

## Быстрый старт

```powershell
cd DevSecOps_Project
docker compose up -d --build
docker compose ps
```

Все API доступны через шлюз на порту 8090, нужен заголовок с ключом:

```powershell
curl.exe -s -H "X-Api-Key: lfg-demo-key-2026" http://localhost:8090/players
```

Без ключа шлюз отвечает 401, при превышении лимита - 429. Подробности и доказательства: [docs/final-report.md](docs/final-report.md), сценарий видео: [docs/video-script.md](docs/video-script.md).

## Возможности

1. профили игроков с рангом и регионом;
2. создание лобби под игру и режим;
3. заявки на вступление и управление ими;
4. автоматический перевод лобби в статус "собрано" при заполнении слотов;
5. история завершённых матчей.

## История разработки

Работа ведётся по минимальному GitHub-workflow: `main` -> ветка -> коммиты -> merge.

| Ветка | Назначение |
| --- | --- |
| `feature/readme` | раздел с возможностями проекта в README |
| `feature/api-plan` | маршруты Gateway и коды ошибок в плане API |
| `feature/status-banner` | формулировка статуса проекта |
| `fix/conflict-demo` | демонстрационная правка той же строки README |

1. Граф веток: https://github.com/BavinStepan/DevSecOps_Project/network
2. Конфликт и его исправление: [docs/git-conflict.md](docs/git-conflict.md)
3. План работ по контрольным точкам: [docs/roadmap.md](docs/roadmap.md)

## Проверка по этапам

Репозиторий растёт от контрольной точки к контрольной точке, поэтому каждый этап помечен тегом.
Так можно открыть состояние проекта ровно на момент сдачи работы, а не только финальное.

| Этап | Тег | Что смотреть |
| --- | --- | --- |
| КТ1 Git workflow | `kt1` | документация, история веток, `docs/git-conflict.md` |
| КТ2 Linux | `kt2` | `docs/linux-report.md` (работа отдельная, сдаётся отчётом) |
| КТ3 Контейнер | `kt3` | `docs/kt3-container-evidence.md`, `src/player-service/Dockerfile` |
| КТ4 Compose | `kt4` | `docs/kt4-compose-evidence.md`, `docker-compose.yml` |
| КТ5 Архитектура | `kt5` | `docs/architecture.md`, `docs/architecture.drawio`, PNG |
| КТ6 Финальный проект | `kt6` | `docs/final-report.md`, `docs/video-script.md`, три сервиса и шлюз |

Список тегов: https://github.com/BavinStepan/DevSecOps_Project/tags

Хеши коммитов по этапам и что в них смотреть: [docs/stages.md](docs/stages.md)

## Статус проекта

Все контрольные точки закрыты: КТ1 - КТ6. Проект собран: три сервиса, шлюз, PostgreSQL, Redis, отчёты и сценарий видео.
