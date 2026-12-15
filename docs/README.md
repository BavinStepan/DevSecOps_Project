# Документы по контрольным точкам

Здесь собрано, где что лежит. Проверять этап можно не по диффам в коммитах, а по готовым отчётам: каждый лежит отдельным файлом в этой папке.

| КТ | Отчёт | Что внутри отчёта | Тег | Коммит |
| --- | --- | --- | --- | --- |
| КТ1 | [git-conflict.md](git-conflict.md) | как создавался и разбирался merge-конфликт, история веток | `kt1` | `2a48cdb` |
| КТ2 | [linux-report.md](linux-report.md) | вся лаба по Linux: окружение, файлы, права, пользователи, пакеты, службы, архивы | `kt2` | `31ac6f1` |
| КТ3 | [kt3-container-evidence.md](kt3-container-evidence.md) | Dockerfile и разбор решений, сборка, запуск, non-root, CRUD, логи | `kt3` | `31c3309` |
| КТ4 | [kt4-compose-evidence.md](kt4-compose-evidence.md) | compose-файл, EF Core и PostgreSQL, CRUD, проверка сохранности данных | `kt4` | `7dc4bdf` |
| КТ5 | [architecture.md](architecture.md) | схемы C4: контекст, контейнеры, компоненты, описание решений | `kt5` | `186ed3c` |
| КТ6 | [final-report.md](final-report.md) | три сервиса, шлюз, сквозной сценарий, безопасность; сценарий видео в [video-script.md](video-script.md) | `kt6` | `866e55f` |

Скриншоты к КТ2 лежат в папке [kt2-screens](kt2-screens).

## Как проверять быстро

1. Открыть эту таблицу и нажать на отчёт нужного этапа. В отчёте есть команды и реальный вывод, не пересказ.
2. Если нужно состояние проекта на момент сдачи - открыть тег (`kt2`, `kt3` и так далее) или коммит из таблицы.
3. Полная таблица этапов с датами - [stages.md](stages.md). План работ - [roadmap.md](roadmap.md).

## Что где искать по темам

1. Git и ветки: [git-conflict.md](git-conflict.md), раздел "История разработки" в корневом README.
2. Linux: [linux-report.md](linux-report.md), скриншоты в [kt2-screens](kt2-screens).
3. Контейнеры: `src/player-service/Dockerfile` и [kt3-container-evidence.md](kt3-container-evidence.md).
4. Compose и база: `docker-compose.yml`, код в `src/player-service` (папки `Data`, `Models`, `Endpoints`), отчёт [kt4-compose-evidence.md](kt4-compose-evidence.md).
5. Архитектура: [architecture.md](architecture.md) и диаграммы рядом.
