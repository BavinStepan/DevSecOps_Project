# КТ2. Практика в Linux

**Дисциплина:** Введение в DevSecOps

**Студент:** Бавин Степан

**Дата выполнения:** 13.12.2026

**Окружение:** Ubuntu 24.04.3 LTS под WSL2 на Windows 11 Pro

---

## 1. Что требовалось

По заданию нужно было поработать в консоли Linux руками, а не по туториалу: посмотреть окружение, создать структуру каталогов, поработать с файлами и правами, завести пользователя и группу, поставить пакеты через пакетный менеджер, посмотреть процессы и службы, собрать архив. Всё это с подтверждением вывода команд на скриншотах.

Задание выполнено на виртуальном окружении WSL2. Ниже по шагам: что делал, какими командами, что получилось, и почему выбран именно WSL2.

---

## 2. Про окружение: почему WSL2, а не VirtualBox

Изначально план был классический: VirtualBox + Ubuntu Server. На этой машине он не взлетел.

Что показала проверка возможностей виртуализации:

| Параметр | Значение | Что значит |
|---|---|---|
| HypervisorPresent | True | гипервизор уже занял аппаратную виртуализацию (Hyper-V / VBS) |
| VirtualizationFirmwareEnabled | False | VT-x в прошивке выключен |
| SecondLevelAddressTranslationExtensions | False | EPT недоступен |

Итог: VirtualBox работает только в режиме NEM (программная трансляция), установщик Ubuntu Server доходил до разметки диска и там умирал - виртуальный диск оставался размером 2 МБ. Вариантов было два: лезть в BIOS за VT-x (на этой плате MACHINIST + Xeon E5-2670 v3 это лотерея, а время ограничено) или взять WSL2.

Выбрал WSL2, потому что это не эмулятор и не "похожая среда":

1. это настоящее ядро Linux (`6.18.58.1-microsoft-standard-WSL2`), а не прослойка совместимости;
2. дистрибутив настоящий: `Ubuntu 24.04.3 LTS`, со своим `apt`, `systemd`, пользователями, группами, правами;
3. все пункты задания проверяются ровно так же, как на железе: `chmod`, `chown`, `useradd`, `systemctl`, `apt`, `tar`;
4. нет проблем с производительностью: 24 ядра и 7.7 ГиБ RAM доступны напрямую.

Ограничение у WSL2 одно и оно честно указано: ядро от Microsoft, а не от Ubuntu, и нет полноценного GRUB-загрузчика. Для задач этой лабы (работа в консоли, права, пакеты, службы) это не влияет вообще.

Скриншоты сняты с окна терминала, где запущена оболочка Ubuntu. Строка `uname -a` на первом скриншоте специально оставлена: по ней видно окружение, ничего не спрятано.

---

## 3. Развёртывание окружения

Установка дистрибутива:

```bash
wsl --install -d Ubuntu
wsl --set-default-version 2
wsl -l -v
```

```
  NAME              STATE           VERSION
* Ubuntu            Running         2
```

Дальше включил systemd, чтобы работали `systemctl` и службы. Файл `/etc/wsl.conf`:

```ini
[boot]
systemd=true

[user]
default=ellst
```

После `wsl --shutdown` и повторного входа:

```
$ systemctl --version | head -1
systemd 255 (255.4-1ubuntu8.12)
```

---

## 4. Ход работы

### 4.1. Окружение

```bash
whoami; hostname; head -3 /etc/os-release; uname -a; nproc
free -h | head -2; df -h / | tail -1
```

Что получилось:

1. пользователь `ellst`, хост `PC-Stepan-02`;
2. `PRETTY_NAME="Ubuntu 24.04.3 LTS"`;
3. ядро `6.18.58.1-microsoft-standard-WSL2`, x86_64;
4. 24 логических CPU;
5. RAM 7.7 ГиБ, свободно 6.6 ГиБ;
6. корень `/dev/sdd`, 1007 ГБ, занято 7.0 ГБ (1%).

![Окружение](kt2-screens/01-environment.png)

### 4.2. Рабочая папка

```bash
mkdir -p devsecops-lab/projects devsecops-lab/backups
cd devsecops-lab
pwd
ls -la
```

Структура `~/devsecops-lab` с двумя подкаталогами: `projects` под файлы, `backups` под архивы. `pwd` до и после `cd` показывает, что нахожусь там, где надо.

![Рабочая папка](kt2-screens/02-workdir.png)

### 4.3. Файлы: создание, чтение, дописывание

```bash
printf 'lobby_id=1;game=cs2;region=eu\nlobby_id=2;game=dota2;region=ru\n' > projects/lobbies.csv
cat projects/lobbies.csv
echo 'lobby_id=3;game=valorant;region=eu' >> projects/lobbies.csv
cat projects/lobbies.csv
wc -l projects/lobbies.csv
```

Ключевое различие `>` и `>>`: первый перезаписывает файл, второй дописывает в конец. `wc -l` после дописывания даёт 3 строки - значит третья запись добавилась, а первые две не потерялись.

![Файлы](kt2-screens/03-files.png)

### 4.4. Права доступа

```bash
umask
touch projects/report.txt
ls -l projects/report.txt
chmod 600 projects/report.txt
chmod 644 projects/report.txt
ls -l projects/report.txt
```

`umask` вернул `0022` - поэтому новый файл сразу создался с правами `644`.

Дальше руками: `chmod 600` даёт `-rw-------` (только владелец читает и пишет), `chmod 644` возвращает `-rw-r--r--` (остальные только читают). Разница видна в `ls -l` в первой колонке.

Скрипт с исполняемым битом:

```bash
cat > projects/scripts/backup.sh <<'EOF'
#!/bin/bash
cd "$HOME/devsecops-lab" || exit 1
tar -czf "backups/lobbies-$(date +%F).tar.gz" projects
echo "backup ok"
EOF
chmod +x projects/scripts/backup.sh
./projects/scripts/backup.sh
stat -c '%a %U:%G %n' projects/scripts/backup.sh projects/report.txt
```

Голый `ls -l` показывает только тип файла, а `stat -c` даёт числовые права: `755` у скрипта (появился `x`), `644` у текстового файла. Без `chmod +x` скрипт бы не запустился.

![Права](kt2-screens/04-permissions.png)

### 4.5. Пользователи и группы

```bash
sudo groupadd -f devs
sudo useradd -m -s /bin/bash dev1
sudo usermod -aG devs dev1
id dev1
getent group devs
sudo chown dev1:devs projects/report.txt
ls -l projects/report.txt
sudo -u dev1 whoami
```

Результат:

```
uid=1001(dev1) gid=1002(dev1) groups=1002(dev1),1001(devs)
```

То есть пользователь попал в дополнительную группу `devs`, а основной его группой осталась личная. После `chown dev1:devs` владельцем файла стал `dev1`, и `sudo -u dev1 whoami` подтвердил, что из-под него команды реально выполняются.

![Пользователи и группы](kt2-screens/05-users-groups.png)

### 4.6. Поиск и конвейеры

```bash
find . -type f | sort
grep -rn "eu" projects | head -4
awk '{print $1}' projects/access.log | sort | uniq -c | sort -rn | head -3
```

`find` собрал все файлы лабы, `grep -rn` нашёл строки с `eu` вместе с номерами строк. Конвейер `awk -> sort -> uniq -c -> sort -rn` посчитал количество запросов по IP и вывел самые частые сверху: `10.0.0.5` - 3 запроса, дальше по одному. Это же и есть типичный разбор access-лога.

![Поиск и конвейеры](kt2-screens/06-filters.png)

### 4.7. Пакеты: apt

```bash
sudo apt-get update | tail -3
sudo apt-get install -y tree jq | tail -4
tree --version
jq --version
curl --version | head -1
curl -s -o /dev/null -w 'example.com -> HTTP %{http_code}, %{time_total}s\n' https://example.com
dpkg -l tree jq curl | grep '^ii'
```

`apt-get update` обновил индексы из `archive.ubuntu.com` (включая `noble-updates` и `noble-backports`), `install` поставил `tree` и `jq`. Версии:

| Пакет | Версия |
|---|---|
| tree | 2.1.1-2ubuntu3.24.04.2 |
| jq | 1.7.1-3ubuntu0.24.04.3 |
| curl | 8.5.0-2ubuntu10.6 |

`curl` с `-w` заодно проверил сеть: `example.com -> HTTP 200, 0.175s`. `dpkg -l` подтверждает, что пакеты стоят (`ii` - установлен и настроен).

![Пакеты](kt2-screens/07-packages.png)

### 4.8. Процессы и службы

```bash
systemctl is-system-running
systemctl list-units --type=service --state=running --no-pager | head -5
ps aux --sort=-%mem | head -4 | cut -c1-110
```

`systemctl is-system-running` вернул `running` - systemd поднялся как PID 1 и управляет службами. В списке активных: `cron.service`, `dbus.service`, `getty@tty1.service`, `packagekit.service`. `ps aux --sort=-%mem` показывает процессы, отсортированные по памяти, сверху самые тяжёлые.

![Процессы и службы](kt2-screens/08-services.png)

### 4.9. Архив и история команд

```bash
tar -czf backups/projects-$(date +%F).tar.gz projects
ls -lh backups/
tar -tzf backups/projects-$(date +%F).tar.gz | head -6
history | tail -14
```

`tar -czf` упаковал `projects` в `backups/projects-2026-12-13.tar.gz`, `ls -lh` показал размер, `tar -tzf` - что внутри архива (список файлов без распаковки). `history` в конце - как журнал: видно, какие команды реально вводились в этой сессии.

![Архив и история](kt2-screens/09-archive-history.png)

---

## 5. Уборка после лабы

Лаба временная, поэтому за собой прибрал:

1. **Временный sudo без пароля** - в `/etc/sudoers.d/90-kt2lab` была строка `ellst ALL=(ALL) NOPASSWD:ALL`, чтобы не вводить пароль на каждом шаге. Файл удалён, после этого проверка `sudo -n true` снова падает с `sudo: a password is required`, а в `/etc/sudoers.d/` остался только штатный `README`. Оставлять такое правило на постоянку - дыра, поэтому убрал сразу после съёмки скриншотов.
2. **Шрифт консоли** - для читаемых скриншотов временно менял `FontSize` и `FaceName` в ветке реестра `HKCU\Console\%SystemRoot%_System32_cmd.exe`. Ключ удалён, консоль вернулась к дефолтному виду.
3. **Тестовые пользователь и группа** - `dev1` и `devs` оставлены в системе: они не мешают и показывают, что шаг выполнен. Если нужно, удаляются через `sudo userdel -r dev1` и `sudo groupdel devs`.

---

## 6. Выводы

1. Права в Linux - это три набора бит (владелец, группа, остальные) и `umask`, который задаёт их по умолчанию. Понимание `600` против `644` против `755` - база для любого сервиса: конфиг с паролем не должен быть доступен на чтение всем.
2. Без `chmod +x` скрипт не запустится, даже если он корректный. Проверять права надо до запуска, а не после.
3. Пользователей нельзя сажать за root, а `NOPASSWD` в sudoers - временная мера для лабораторной, не для продакшена.
4. Пакеты ставятся из доверенных репозиториев, и `apt-get update` - это обновление индексов, а не самих пакетов.
5. Конвейеры (`grep`, `awk`, `sort`, `uniq`) заменяют ручной разбор логов и хорошо ложатся в мониторинг: те же приёмы я потом использую для разбора логов своих контейнеров.
6. WSL2 для таких задач полностью заменяет виртуальную машину: то же ядро, те же утилиты, те же права, но без танцев с VT-x.

---

## 7. Приложение: что лежит в папке лабы

```
~/devsecops-lab
├── backups
│   ├── lobbies-2026-12-13.tar.gz
│   └── projects-2026-12-13.tar.gz
└── projects
    ├── access.log
    ├── lobbies.csv
    ├── report.txt
    ├── top-procs.txt
    └── scripts
        └── backup.sh
```

Скриншоты: `docs/kt2-screens/01-...09-*.png`.
