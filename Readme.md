# DistributedSystem — лаборатории РиОТ

Клиент-серверная система доставки (вариант 3) с репликацией, Pub/Sub, консенсусом и Docker.

## ЛР5 — репликация и failover

Две SQL Server БД (`DeliveryDbPrimary` / `DeliveryDbReplica`), snapshot-репликация, управляемый отказ Primary.

| Действие | Запрос |
| --- | --- |
| Статус | `GET /api/replication/status` |
| Availability | `PUT /api/replication/{Primary\|Replica}/availability` |
| Sync | `POST /api/replication/synchronize` |

## ЛР6 — Pub/Sub

In-memory Publisher → BrokerA/BrokerB → Subscribers (`Logger`, `CourierService`, `NotificationService`, `TrackingService`, `AnalyticsService`).

Клиент: пункты меню **9–14**.

## ЛР7 — выбор лидера и консенсус

Кластер из 5 узлов, лидер = max available ID, heartbeat, голосование majority (3/5) по `DeliveryStatus`.

Клиент: пункты меню **15–20**.

## ЛР8 — Docker / Compose

### Компоненты в контейнерах

| Сервис | Назначение | Образ |
| --- | --- | --- |
| `sqlserver` | SQL Server 2022, БД Primary+Replica | официальный `mcr.microsoft.com/mssql/server:2022-latest` |
| `server` | ASP.NET API доставки | `Server/Server/Dockerfile` → `delivery-server:lr8` |
| `client` | консольный клиент (опционально) | `Client/Client/Dockerfile` → `delivery-client:lr8` |

Сеть: `delivery_net`. Том: `delivery_sql_data` (данные SQL сохраняются при пересоздании контейнера).

Сервер **не** ходит в БД через `localhost`: в Docker используется имя сервиса `sqlserver`.

### Запуск без Docker

```powershell
dotnet run --project Server/Server/Server.csproj
dotnet run --project Client/Client/Client.csproj -- http://localhost:5088
```

### Запуск через Docker Compose

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem
docker compose down
docker compose up --build -d
docker compose ps
docker logs delivery-server
docker logs delivery-sqlserver
```

SQL в контейнере слушает `1433` внутри сети `delivery_net`. На хост порт проброшен как **14333** (чтобы не конфликтовать с локальным SQL Server на 1433).

Клиент с хоста (рекомендуется для меню):

```powershell
dotnet run --project Client/Client/Client.csproj -- http://localhost:5088
```

Клиент в контейнере (интерактивно):

```powershell
docker compose --profile with-client run --rm client
```

Остановка / повторный запуск:

```powershell
docker stop delivery-server
# проверить, что клиент получает ошибку недоступности
docker start delivery-server
docker logs -f delivery-server
docker compose down
# данные БД сохраняются в volume; полное удаление:
docker compose down -v
```

Проверка образа и ручной запуск сервера:

```powershell
docker build -f Server/Server/Dockerfile -t delivery-server:lr8 .
docker images delivery-server:lr8
```

Нагрузочный smoke-тест (сервер должен быть запущен):

```powershell
./scripts/load-test.ps1 -BaseUrl http://localhost:5088 -Requests 30
```

### Сравнение: локально vs Docker

| | Без Docker | С Docker Compose |
| --- | --- | --- |
| Запуск | `dotnet run` + локальный SQL | `docker compose up --build` |
| Зависимости | .NET SDK, SQL Server на хосте | Docker Desktop |
| Конфиг | `appsettings.json` | env в `compose.yaml` / `appsettings.Docker.json` |
| Сеть | `localhost` | имена сервисов (`sqlserver`, `server`) |
| Данные | локальные файлы SQL | volume `delivery_sql_data` |
| Диагностика | консоль IDE | `docker logs`, `docker compose ps` |

## ЛР9 — Kubernetes (Minikube + Helm)

Продолжение ЛР8: тот же образ `delivery-server:lr8`, развёрнутый в локальном кластере Minikube. Манифесты ведутся как Helm-чарт `helm/delivery`; в `k8s/` лежат отрендеренные YAML (`deployment.yaml`, `service.yaml`, `configmap.yaml`, `all-rendered.yaml`) для просмотра и `kubectl apply -f`, если нужно без Helm.

### Что разворачивается

| Ресурс | Имя | Назначение |
| --- | --- | --- |
| Namespace | `delivery` | изоляция релиза |
| Deployment | `riot-server` | сервер ASP.NET, образ `delivery-server:lr8` |
| Service | `riot-server` | ClusterIP, порт `8080` |
| ConfigMap | `riot-config` | `APP_MODE=kubernetes`, `DELIVERY_SYNC_MODE=Lock` |
| Deployment + Service | `riot-server-sql` / `sqlserver` | SQL Server 2022 в кластере |
| Secret | `riot-server-sql` | пароль SA |
| PVC | `riot-server-sql-pvc` | том данных SQL (2Gi) |

Метки Pod и селектор Service совпадают: `app: riot-server`.

Параметр `APP_MODE` читается в коде через `AppModeSettings` / `Environment.GetEnvironmentVariable("APP_MODE")`, отдаётся наружу `GET /api/config/mode`, пишется в лог при старте.

### 0. Подготовка кластера и инструментов

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem

# контекст kubectl указывал на старый endpoint minikube — обновление
minikube update-context
minikube start
minikube status
kubectl get nodes
kubectl config current-context
# ожидаемо: minikube Ready, context = minikube
```

Helm (если не установлен в PATH — распакован в `%LOCALAPPDATA%\helm\windows-amd64`):

```powershell
$env:Path = "$env:LOCALAPPDATA\helm\windows-amd64;$env:Path"
helm version
```

### 1. Образ сервера в Docker-демоне Minikube

Minikube использует свой Docker daemon: образ с хоста сам не попадёт в Pod.

```powershell
docker build -f Server/Server/Dockerfile -t delivery-server:lr8 .
minikube image load delivery-server:lr8
minikube image ls | Select-String "delivery-server"
```

### 2. Установка через Helm

```powershell
kubectl create namespace delivery
helm install delivery ./helm/delivery -n delivery --wait --timeout 10m
helm list -n delivery
kubectl get deploy,pods,svc,cm -n delivery
```

Эквивалент без Helm (после `helm template`):

```powershell
helm template delivery ./helm/delivery --namespace delivery | Out-File k8s\all-rendered.yaml -Encoding utf8
kubectl apply -f k8s/all-rendered.yaml -n delivery
# или по частям:
# kubectl apply -f k8s/configmap.yaml -n delivery
# kubectl apply -f k8s/deployment.yaml -n delivery
# kubectl apply -f k8s/service.yaml -n delivery
```

Факт после установки: `riot-server` 1/1 Running, `riot-server-sql` 1/1 Running, Service `riot-server` ClusterIP `:8080`, ConfigMap `riot-config` с `APP_MODE=kubernetes`.

### 3. Доступ с хоста (port-forward) и проверка предметной области

Порт `8080` на хосте был занят — использован `18080`:

```powershell
kubectl port-forward svc/riot-server 18080:8080 -n delivery
```

В другом окне:

```powershell
# режим из ConfigMap
Invoke-RestMethod http://127.0.0.1:18080/api/config/mode
# → { mode = kubernetes; source = environment }

# операция доставки (вариант 3)
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:18080/api/deliveries `
  -ContentType "application/json" -Body '{"orderId":1}'
Invoke-RestMethod http://127.0.0.1:18080/api/deliveries

# клиент с хоста
dotnet run --project Client/Client/Client.csproj -- http://127.0.0.1:18080
```

Логи и события:

```powershell
kubectl logs -n delivery -l app=riot-server --tail=80
kubectl get events -n delivery --sort-by=.lastTimestamp
```

### 4. Масштабирование и восстановление Pod

```powershell
kubectl scale deployment riot-server -n delivery --replicas=3
kubectl get pods -n delivery -w
# затем:
kubectl scale deployment riot-server -n delivery --replicas=2
kubectl scale deployment riot-server -n delivery --replicas=3

# удаление одного Pod — Deployment создаёт замену
$pod = (kubectl get pods -n delivery -l app=riot-server -o jsonpath='{.items[0].metadata.name}')
kubectl delete pod $pod -n delivery
kubectl get pods -n delivery -l app=riot-server
```

| Эксперимент | Желаемое число Pod | Фактическое (после стабилизации) | Комментарий |
| --- | --- | --- | --- |
| Начальное развёртывание | 1 | 1 | `replicaCount: 1` в `values.yaml` |
| Масштабирование вверх | 3 | 3 | `kubectl scale --replicas=3` |
| Масштабирование вниз | 2 | 2 | `--replicas=2` |
| Повторно вверх | 3 | 3 | `--replicas=3` |
| Сразу после удаления Pod | 3 | 2 (кратко) | старый Terminating / новый Pending→Running |
| Восстановление после удаления | 3 | 3 | контроллер Deployment / ReplicaSet |

Почему создаётся новый Pod: Deployment держит желаемое `replicas`; удаление Pod — отклонение, ReplicaSet создаёт замену. Число Pod может кратковременно отличаться от желаемого (создание/терминация). Несколько Pod не дают общей in-memory памяти и не ускоряют приложение «автоматически»; данные живут в SQL (PVC), а не в контейнере.

### 5. ConfigMap → переменная окружения

```powershell
kubectl describe cm riot-config -n delivery
kubectl exec -n delivery deploy/riot-server -- printenv APP_MODE
# → kubernetes
Invoke-RestMethod http://127.0.0.1:18080/api/config/mode
```

| Проверяемый параметр | Значение |
| --- | --- |
| Имя ConfigMap | `riot-config` |
| Ключ | `APP_MODE` |
| Имя переменной окружения | `APP_MODE` |
| Значение | `kubernetes` |
| Получает ли приложение | да (`source=environment`) |
| Как подтверждено | `GET /api/config/mode`, лог старта, `printenv` |
| Сохранена ли работоспособность | да, CRUD доставок через Service |

После смены значения в ConfigMap нужен перезапуск Pod (rollout), иначе процесс продолжит старое значение env.

### 6. Намеренная ошибка образа (ErrImagePull) и исправление

```powershell
helm upgrade delivery ./helm/delivery -n delivery --set image.tag=does-not-exist
kubectl get pods -n delivery -l app=riot-server
kubectl describe pod -n delivery -l app=riot-server
# Events: ErrImagePull / ImagePullBackOff — образа delivery-server:does-not-exist нет

# возврат корректного тега + 3 реплики
helm upgrade delivery ./helm/delivery -n delivery --set image.tag=lr8 --set replicaCount=3 --wait --timeout 5m
kubectl get pods -n delivery
```

После исправления: 3/3 `riot-server` Running, API снова отвечает на `18080`, `mode=kubernetes`, создание доставки с `orderId=2` успешно.

### 7. Сравнение Docker Compose (ЛР8) и Kubernetes (ЛР9)

| Критерий | Docker / Compose | Kubernetes |
| --- | --- | --- |
| Основная цель | собрать и запустить контейнеры | желаемое состояние, масштабирование, восстановление |
| Описание конфигурации | `compose.yaml` | Helm chart / YAML (Deployment, Service, ConfigMap…) |
| Запуск | `docker compose up` | `helm install` / `kubectl apply` |
| Управление экземплярами | вручную / `scale` compose | Deployment + ReplicaSet |
| Доступ | publish ports на хост | ClusterIP + `kubectl port-forward` |
| Изменение числа экземпляров | `docker compose up --scale` | `kubectl scale` / `replicaCount` |
| Отказ контейнера/Pod | restart-политика compose | контроллер создаёт новый Pod |
| Диагностика | `docker logs`, `compose ps` | `kubectl logs/describe/get events` |
| Требования к среде | Docker Desktop | Minikube (или другой кластер) + kubectl (+ Helm) |

### 8. Полезные команды очистки

```powershell
helm uninstall delivery -n delivery
kubectl delete namespace delivery
# образ в minikube при необходимости:
# minikube image rm delivery-server:lr8
```

### 9. Команды для демонстрации заданий (проверка, что всё работает)

Перед блоком: `cd C:\Univer\Riot\Laba1\DistributedSystem`, Helm в PATH (`$env:Path = "$env:LOCALAPPDATA\helm\windows-amd64;$env:Path"`), релиз уже установлен (`helm list -n delivery`). Port-forward держать открытым в отдельном окне.

#### Окно A — доступ к API

```powershell
kubectl port-forward svc/riot-server 18080:8080 -n delivery
```

#### Окно B — все проверки подряд

```powershell
minikube update-context
minikube start

$Base = "http://127.0.0.1:18080"
$env:Path = "$env:LOCALAPPDATA\helm\windows-amd64;$env:Path"
cd C:\Univer\Riot\Laba1\DistributedSystem

# --- 1. Кластер, узлы, контекст ---
kubectl cluster-info
kubectl get nodes
kubectl config current-context
# ожидаемо: minikube Ready

# --- 2. Deployment / Pod / Service / ConfigMap ---
kubectl get deploy,pods,svc,cm -n delivery -o wide
kubectl get deploy riot-server -n delivery
kubectl get pods -n delivery -l app=riot-server
kubectl get svc riot-server -n delivery
kubectl describe cm riot-config -n delivery
# ожидаемо: riot-server Running, Service :8080, APP_MODE=kubernetes

# --- 3. ConfigMap → env → приложение ---
kubectl exec -n delivery deploy/riot-server -- printenv APP_MODE
Invoke-RestMethod "$Base/api/config/mode"
# ожидаемо: kubernetes / source=environment

# --- 4. Операции предметной области (система доставки) ---
Invoke-RestMethod "$Base/api/deliveries/reference-data"
# свободные заказы + courierIds

$orderId = (Invoke-RestMethod "$Base/api/deliveries/reference-data").orders[0].id
$created = Invoke-RestMethod -Method Post -Uri "$Base/api/deliveries" `
  -ContentType "application/json" -Body (@{ orderId = $orderId } | ConvertTo-Json)
$created
# создана доставка
# клиент (интерактивно, опционально):
# dotnet run --project Client/Client/Client.csproj -- $Base

# --- 5. Масштабирование вверх / вниз ---
kubectl scale deployment riot-server -n delivery --replicas=3
kubectl rollout status deployment/riot-server -n delivery
kubectl get pods -n delivery -l app=riot-server
# ожидаемо: 3 Running

kubectl scale deployment riot-server -n delivery --replicas=2
kubectl rollout status deployment/riot-server -n delivery
kubectl get pods -n delivery -l app=riot-server
# ожидаемо: 2 Running

kubectl scale deployment riot-server -n delivery --replicas=3
kubectl rollout status deployment/riot-server -n delivery
kubectl get pods -n delivery -l app=riot-server
# ожидаемо: снова 3 Running; API всё ещё отвечает:
Invoke-RestMethod "$Base/api/config/mode"
Invoke-RestMethod "$Base/api/deliveries"

# --- 6. Удаление 2 Pod → восстановление Deployment ---
kubectl get pods -n delivery -l app=riot-server -o name | Select-Object -First 2 | ForEach-Object { kubectl delete $_ -n delivery }
Start-Sleep 5
kubectl get pods -n delivery -l app=riot-server
# ожидаемо: снова 3 Pod

# --- 7. Логи и события ---
kubectl logs -n delivery -l app=riot-server --tail=40
kubectl get events -n delivery --sort-by=.lastTimestamp | Select-Object -Last 20

# --- 8. Намеренная ошибка образа и исправление ---
helm upgrade delivery ./helm/delivery -n delivery --set image.tag=does-not-exist
Start-Sleep 8
kubectl get pods -n delivery -l app=riot-server
kubectl describe pod -n delivery -l app=riot-server | Select-String -Pattern "ErrImage|ImagePull|Failed|Warning" -Context 0,2
# ожидаемо: ErrImagePull / ImagePullBackOff

helm upgrade delivery ./helm/delivery -n delivery --set image.tag=lr8 --set replicaCount=3 --wait --timeout 5m
kubectl get pods -n delivery -l app=riot-server
Invoke-RestMethod "$Base/api/config/mode"
Invoke-RestMethod "$Base/api/deliveries"
# ожидаемо: 3 Running, mode=kubernetes, список доставок ок

# --- 9. Unit-тесты (логика приложения, не только факт Pod) ---
dotnet test Server/Docker.Tests/Docker.Tests.csproj
dotnet test Server/Replica.Tests/Replica.Tests.csproj
dotnet test Client/Client.Tests/Client.Tests.csproj

# --- 10. Обновление
helm upgrade delivery ./helm/delivery -n delivery --wait --timeout 5m

# --- 10.1. Проверить
helm list -n delivery
kubectl get pods -n delivery
```

Краткий чеклист «что показать»:

| Задание | Команда / шаг | Признак успеха |
| --- | --- | --- |
| Кластер доступен | `kubectl get nodes` | `minikube Ready` |
| Deployment создан | `kubectl get deploy -n delivery` | `riot-server` |
| Service доступен | port-forward + `GET /api/config/mode` | HTTP 200, `kubernetes` |
| Предметная область | `POST/GET /api/deliveries` | доставка создана / список не пуст |
| Scale | `kubectl scale … --replicas=3\|2\|3` | число Pod = желаемому |
| Восстановление | удалить 2 Pod `riot-server` | через несколько секунд снова 3 Pod |
| ConfigMap | `printenv APP_MODE` / `/api/config/mode` | `kubernetes` |
| Диагностика ошибки | неверный `image.tag` | `ErrImagePull`, затем откат `lr8` |
| Тесты | `dotnet test …` | Passed |

### Итог выполнения ЛР9

- Кластер Minikube: node `Ready`, context `minikube`.
- Релиз Helm `delivery` в namespace `delivery` (revision ≥ 4).
- Deployment `riot-server` + Service + ConfigMap `APP_MODE=kubernetes`.
- SQL в кластере с PVC; сервер ходит на сервис `sqlserver`, не на `localhost`.
- Проверены: port-forward, операции доставки, scale 1→3→2→3, delete Pod → восстановление, ErrImagePull → откат тега `lr8`.

## ЛР10 — CI/CD (Jenkins Pipeline)

Продолжение ЛР8–ЛР9 (вариант 3 — система доставки): после каждого `git push` в ветку `main` локальный **Jenkins LTS 2.580.3** автоматически выполняет конвейер **Checkout → Restore → Build → Test → Package → Deploy** (Continuous Integration + Continuous Deployment в локальный кластер Minikube). Описание пайплайна хранится в корне репозитория в файле `Jenkinsfile`.

### Таблица результатов — Часть 1 (Требование 5)

| Проверяемый параметр | Результат |
| --- | --- |
| Название Git-репозитория | `RIOT4Course` |
| URL репозитория | `https://github.com/Fooggyyyy/RIOT4Course.git` |
| Используемая ветка | `main` (`*/main` в Jenkins) |
| Название Jenkins Job | `RIOT-CICD` (Pipeline script from SCM, Poll SCM `H/2 * * * *`) |
| Расположение Jenkinsfile | `Jenkinsfile` (корень репозитория) |
| Версия .NET SDK | `10.0.401` |
| Версия Git | `2.55.0.windows.5` |
| Версия Docker | `29.7.2` (Docker Desktop) |
| Версия kubectl | `Client Version: v1.36.1` (кластер Minikube `v1.39.0`, Kubernetes `v1.37.0`) |
| Результат первого запуска Pipeline | `Build #1 — SUCCESS` (автозапуск через Poll SCM, все 6 этапов пройдены, `delivery-server:1` развёрнут в `delivery/riot-server`) |
| Обнаруженные ошибки и способы их устранения | Порт `8080` на хосте занят системным процессом (`PID 4`), поэтому Jenkins запущен на порту `8085` (`scripts/start-jenkins.ps1`); также добавлен `disableConcurrentBuilds()` для исключения параллельных прогонов Poll SCM |

### Таблица результатов — Часть 3 (Требование 6)

| Проверяемый параметр | Результат |
| --- | --- |
| Расположение Dockerfile | `Server/Server/Dockerfile` |
| Имя Docker-образа | `delivery-server` |
| Тег Docker-образа | `%BUILD_NUMBER%` (например, `delivery-server:1`, `delivery-server:4`, `delivery-server:6`) + `lr8` |
| Номер сборки Jenkins | `#1`, `#4`, `#6` (успешные); `#2` (падение `Test`); `#5` (падение `Deploy`) |
| Результат выполнения `docker build` | Успешно (`exit code 0`), время кэшированной сборки 2–14 с |
| Наличие созданного образа | Подтверждено `docker images delivery-server` (`delivery-server:1`, `:4`, `:5`, `:6`, `:lr8`) |
| Удалось ли просмотреть информацию об образе | Да, через `docker image inspect delivery-server:6` (`sha256:64535c1e...`, теги `[delivery-server:6 delivery-server:lr8]`) |
| Создается ли образ при успешном тестировании | Да (`#1`, `#4`, `#5`, `#6`) |
| Создается ли образ при ошибке тестирования | Нет — в сборке `#2` этап `Package` пропущен (`Stage "Package" skipped due to earlier failure(s)`), образ `delivery-server:2` отсутствует |
| Обнаруженные ошибки и способы их устранения | В Minikube свой runtime (`containerd`), поэтому образ с хоста передаётся в кластер командой `minikube image load delivery-server:%BUILD_NUMBER%` на этапе `Deploy` |

### Автоматические тесты в составе Pipeline (`stage('Test')`)

Всего **5 тестовых проектов**, **48 тестов** (все 48 проходят, 0 ошибок, 0 пропущено, отчёты сохраняются в формате `.trx` через `archiveArtifacts`):

| Проект | Тестов | Вид проверок |
| --- | --- | --- |
| `Server/Replica.Tests` | 5 | Unit / интеграционные тесты маршрутизации и failover репликации |
| `Server/PubSub.Tests` | 15 | Unit / интеграционные тесты брокеров, подписок, retry-очереди и аналитики |
| `Server/Consensus.Tests` | 12 | Unit / интеграционные тесты выбора лидера, heartbeat и кворума 3/5 |
| `Server/Docker.Tests` | 8 | Unit-тесты конфигурации + нагрузочный smoke-тест (`ConcurrentOperations_CompleteWithoutUnhandledErrors`, 50 параллельных воркеров) |
| `Client/Client.Tests` | 8 | Unit / интеграционные тесты HTTP-клиента, параллельной обработки и race condition |

### История выполненных сборок и экспериментов в Jenkins (`RIOT-CICD`)

| Build | Статус | Сценарий / эксперимент | Результат этапов |
| --- | --- | --- | --- |
| `#1` | `SUCCESS` | Первичный полный прогон (автозапуск Poll SCM) | Все 6 этапов зелёные → развёрнут `delivery-server:1` |
| `#2` | `FAILURE` | **Эксперимент 1: ошибка теста** (`AppModeSettingsTests`) | `Checkout`, `Restore`, `Build` OK → `Test` FAILED → `Package` и `Deploy` пропущены, `delivery-server:2` не создан |
| `#4` | `SUCCESS` | **Обновление приложения (`v1.1-cicd`)** + восстановление теста | Все 6 этапов зелёные → `delivery-server:4`, в логе пода `Delivery Server v1.1-cicd started. Application mode: kubernetes` |
| `#5` | `FAILURE` | **Эксперимент 2: ошибка Deploy** (`DEPLOYMENT=riot-server-invalid`) | `Checkout → Package` OK → `Deploy` FAILED (`deployments.apps "riot-server-invalid" not found`) |
| `#6` | `SUCCESS` | Восстановление `DEPLOYMENT=riot-server` и деплой | Все 6 этапов зелёные → `delivery-server:6`, `Pod 1/1 Running`, проверены 6 HTTP-запросов и ≥3 операции предметной области |
| `#7` | `SUCCESS` | Финальная синхронная сборка (`disableConcurrentBuilds()`) | Все 6 этапов зелёные → актуальный образ `delivery-server:7` в `delivery/riot-server` |

### Проверка развёрнутого приложения через Service (вариант 3)

Через `kubectl port-forward svc/riot-server 18080:8080 -n delivery`:
1. `GET /api/config/mode` → `{"mode":"kubernetes","source":"environment","version":"1.1-cicd"}`
2. `GET /api/deliveries/reference-data` → `orders=100, couriers=3`
3. `POST /api/deliveries` (`orderId=1`) → создана доставка `id=1, status=0`
4. `PUT /api/deliveries/1/courier` (`courierId=1`) → `204 NoContent` (в логе пода: `LOCK → Reserve courier 1 → UNLOCK`, синхронизация реплики)
5. `PUT /api/deliveries/1/status` (`status=2`, `InTransit`) → `204 NoContent`
6. `GET /api/deliveries` → `[{"id":1,"orderId":1,"courierId":1,"status":2}]`

### Как запускать и проверять (пошагово, в т.ч. после перезагрузки ПК)

#### Шаг 1. Запуск Docker Desktop, Minikube и Jenkins

1. Запустите **Docker Desktop** и дождитесь статуса *Engine running* (`docker info` выполняется без ошибок).
2. Запустите кластер **Minikube** и проверьте поды (Окно 1):
   ```powershell
   cd C:\Univer\Riot\Laba1\DistributedSystem
   minikube start
   minikube update-context
   kubectl get nodes
   kubectl get deploy,pods,svc,cm -n delivery -o wide
   ```
   Ожидаемо: `minikube Ready`, `riot-server` и `riot-server-sql` в статусе `1/1 Running`.
3. Запустите локальный **Jenkins** (Окно 2 — оставить открытым на всё время защиты):
   ```powershell
   cd C:\Univer\Riot\Laba1\DistributedSystem
   ./scripts/start-jenkins.ps1
   ```
   - **Веб-интерфейс:** `http://localhost:8085`
   - **Логин:** `admin`
   - **Пароль:** `admin123`
   - **Задание (Job):** `RIOT-CICD` (`http://localhost:8085/job/RIOT-CICD/`)
   - **Хранилище Jenkins (`JENKINS_HOME`):** `C:\Users\Host\jenkins-local\home` (`jenkins.war` в `C:\Users\Host\jenkins-local\jenkins.war`)

#### Шаг 2. Проверка инструментов, локальных тестов и Docker-образов

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem

# 1. Проверка всех инструментов CI/CD
./scripts/check-cicd-tools.ps1

# 2. Локальный прогон всех 5 тестовых проектов (48 тестов)
dotnet test Server/Replica.Tests/Replica.Tests.csproj --configuration Release --verbosity minimal
dotnet test Server/PubSub.Tests/PubSub.Tests.csproj --configuration Release --verbosity minimal
dotnet test Server/Consensus.Tests/Consensus.Tests.csproj --configuration Release --verbosity minimal
dotnet test Server/Docker.Tests/Docker.Tests.csproj --configuration Release --verbosity minimal
dotnet test Client/Client.Tests/Client.Tests.csproj --configuration Release --verbosity minimal

# 3. Проверка Docker-образов, созданных Jenkins
docker images delivery-server
docker image inspect delivery-server:7 --format "Id={{.Id}} Created={{.Created}} Tags={{.RepoTags}}"
```

#### Шаг 3. Проверка Kubernetes и работы приложения через Service

Откройте **Окно 3** (проброс порта к Service — держать открытым):
```powershell
kubectl port-forward svc/riot-server 18080:8080 -n delivery
```

В **Окне 4** выполните проверки кластера, версии и ≥3 операций предметной области (вариант 3 — система доставки):
```powershell
$Base = "http://127.0.0.1:18080"

# 1. Состояние Deployment, Pod и текущий Docker-образ (должен совпадать с номером сборки Jenkins)
kubectl get deployments,pods,svc -n delivery -o wide
kubectl describe deployment riot-server -n delivery | Select-String "Image:"

# 2. Проверка режима из ConfigMap и версии v1.1-cicd
Invoke-RestMethod "$Base/api/config/mode"
# Ожидаемо: mode=kubernetes, source=environment, version=1.1-cicd

# 3. Справочные данные (свободные заказы и курьеры)
$ref = Invoke-RestMethod "$Base/api/deliveries/reference-data"
$orderId = $ref.orders[0].id
$courierId = $ref.courierIds[0]

# 4. Операция 1: создание доставки
$created = Invoke-RestMethod -Method Post -Uri "$Base/api/deliveries" `
  -Headers @{ "X-Client-Id" = "Defense-Demo" } `
  -ContentType "application/json" `
  -Body (@{ orderId = $orderId } | ConvertTo-Json)
$created

# 5. Операция 2: назначение курьера
Invoke-RestMethod -Method Put -Uri "$Base/api/deliveries/$($created.id)/courier" `
  -Headers @{ "X-Client-Id" = "Defense-Demo" } `
  -ContentType "application/json" `
  -Body (@{ courierId = $courierId } | ConvertTo-Json)

# 6. Операция 3: изменение статуса доставки (2 = InTransit)
Invoke-RestMethod -Method Put -Uri "$Base/api/deliveries/$($created.id)/status" `
  -Headers @{ "X-Client-Id" = "Defense-Demo" } `
  -ContentType "application/json" `
  -Body (@{ status = 2 } | ConvertTo-Json)

# 7. Проверка списка доставок и логов пода
Invoke-RestMethod "$Base/api/deliveries"
kubectl logs -n delivery -l app=riot-server --tail=30

# 8. Проверка через консольный клиент (интерактивное меню)
dotnet run --project Client/Client/Client.csproj -- $Base
```

#### Шаг 4. Что показать в браузере и как запустить живую сборку

1. **GitHub** (`https://github.com/Fooggyyyy/RIOT4Course`):
   - структура репозитория (`Server/`, `Client/`, 5 тестовых проектов, `Server/Server/Dockerfile`, `helm/`, `Jenkinsfile`);
   - история коммитов (включая симуляцию ошибки теста, обновление `v1.1-cicd` и симуляцию ошибки `Deploy`).
2. **Jenkins** (`http://localhost:8085/job/RIOT-CICD/`):
   - **Configure**: `Pipeline script from SCM` → Git URL `https://github.com/Fooggyyyy/RIOT4Course.git`, ветка `*/main`, `Jenkinsfile`, **Poll SCM** `H/2 * * * *`;
   - **Stage View**:
     - `#1`, `#4`, `#6`, `#7` — зелёные сборки (все 6 этапов, в Console Output видны версии инструментов, 48 тестов, `docker build`, `docker image inspect`, `minikube image load`, `kubectl set image`, `rollout status`, артефакты `.trx`);
     - `#2` — **красный `Test`** (эксперимент с ошибкой теста): `Package` и `Deploy` пропущены (`skipped due to earlier failure(s)`), образ `delivery-server:2` не создан;
     - `#5` — **красный `Deploy`** (эксперимент с неверным именем Deployment `riot-server-invalid`): `Checkout → Package` зелёные, `Deploy` падает с `NotFound`;
   - **Живой запуск на защите:** нажать **Build Now** в `RIOT-CICD` (~2 минуты) → после завершения выполнить `kubectl describe deployment riot-server -n delivery | Select-String "Image:"` и убедиться, что тег образа обновился до нового `BUILD_NUMBER`.

#### Шаг 5. Как повторить эксперимент с обновлением кода или ошибкой (если попросит преподаватель)

- **Обновление приложения:** поменять строку `Version = "1.1-cicd"` в `Server/Server/Program.cs` (например, на `"1.2-demo"`) → `git add Server/Server/Program.cs` → `git commit -m "demo: bump version"` → `git push origin main` → дождаться автозапуска Poll SCM (до 2 мин) или нажать **Build Now** → проверить `Invoke-RestMethod http://127.0.0.1:18080/api/config/mode`.
- **Ошибка теста:** временно поменять ожидаемое значение в `Server/Docker.Tests/AppModeSettingsTests.cs` → `git commit` + `git push` → **Build Now** → показать, что `Test` красный, а `Package`/`Deploy` не запускаются → вернуть `"kubernetes"`, снова `commit` + `push` → зелёная сборка.

### Сравнение ручного и автоматизированного развёртывания

| Критерий | Ручное (ЛР8–ЛР9) | Автоматизированное CI/CD (ЛР10) |
| --- | --- | --- |
| Сборка и тесты | Разработчик запускает `dotnet` вручную | Выполняются автоматически на каждый push |
| Защита от брака | Можно забыть прогнать тесты и выкатить баг | Падение `Test` блокирует `Package` и `Deploy` |
| Тегирование образов | Ручной тег (`lr8`) | Уникальный тег `delivery-server:<BUILD_NUMBER>` |
| Выкатка в Kubernetes | Ручные `minikube image load` и `helm`/`kubectl` | Автоматически `kubectl set image` + `rollout status` |
| Аудит и воспроизводимость | Нет централизованной истории | Журналы Console Output, Stage View и `.trx` в Jenkins |

### Ограничения текущего локального CI/CD

- Используется локальный Jenkins и локальный Minikube без удалённого container registry (образы передаются через `minikube image load`).
- Нет отдельного staging-окружения и ручного approval-гейта (реализован Continuous Deployment напрямую в namespace `delivery`).
- Используется `Poll SCM` (`H/2 * * * *`) вместо GitHub Webhook, так как локальный Jenkins не имеет публичного HTTPS-адреса.

## Тесты

```powershell
dotnet test Server/Replica.Tests/Replica.Tests.csproj
dotnet test Server/PubSub.Tests/PubSub.Tests.csproj
dotnet test Server/Consensus.Tests/Consensus.Tests.csproj
dotnet test Server/Docker.Tests/Docker.Tests.csproj
dotnet test Client/Client.Tests/Client.Tests.csproj
```
