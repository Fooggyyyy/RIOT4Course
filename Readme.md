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

Продолжение ЛР8–ЛР9: после каждого push в Git Jenkins автоматически выполняет цепочку **Checkout → Restore → Build → Test → Package → Deploy**. Описание пайплайна лежит в корне репозитория: `Jenkinsfile`. Git-хостинг для дополнительной сдачи: **GitLab** (`https://gitlab.com/Fooqqyyyy/RIOT4Course`); логика та же, если remote — GitHub.

### Что сделано (порядок выполнения)

| # | Шаг | Результат / артефакт |
| --- | --- | --- |
| 1 | Импорт GitHub → GitLab | проект `Fooqqyyyy/RIOT4Course` (ветка `main`) |
| 2 | Проверка инструментов на агенте | `scripts/check-cicd-tools.ps1` (`git`, `dotnet`, `docker`, `kubectl`, `minikube`, `helm`) |
| 3 | `Jenkinsfile` в корне | stages Checkout / Restore / Build / Test / Package / Deploy |
| 4 | Опциональный Jenkins в Docker | `jenkins/docker-compose.jenkins.yml` (порт **8085**) |
| 5 | Job `RIOT-CICD` в Jenkins | Pipeline from SCM → URL GitLab + Script Path `Jenkinsfile` |
| 6 | Успешный прогон | образ `delivery-server:<BUILD_NUMBER>`, `kubectl set image` + `rollout status` |
| 7 | Демо ошибки Test | падение Unit-теста → Package/Deploy **не** запускаются |

### Pipeline (stages)

| Stage | Команды (суть) | Зачем |
| --- | --- | --- |
| Checkout | `checkout scm` | актуальный код из Git |
| Restore | `dotnet restore` по Server + тестовым csproj | зависимости NuGet |
| Build | `dotnet build … --configuration Release --no-restore` | сборка сервера |
| Test | `dotnet test` (Replica, PubSub, Consensus, Docker, Client) | CI: сломанный код не едет дальше |
| Package | `docker build -f Server/Server/Dockerfile -t delivery-server:%BUILD_NUMBER%` | артефакт CD |
| Deploy | `minikube image load` → `kubectl set image deployment/riot-server …` → `rollout status` | Continuous Deployment в Minikube |

Declarative Pipeline сам останавливается на первом красном stage: без зелёного Test нет Docker/K8s.

### 0. Инструменты (до Jenkins)

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem
./scripts/check-cicd-tools.ps1
dotnet --version
docker --version
kubectl version --client
minikube status
```

На агенте Jenkins должен быть **тот же** PATH. Если Jenkins — Windows Service, PATH сервиса ≠ PATH вашего пользователя: пропишите инструменты в системный PATH и перезапустите службу Jenkins.

### 1. GitLab (уже сделано)

- Импорт: GitLab → **New project → Import project → GitHub** → `RIOT4Course` → статус Complete.
- Проект: https://gitlab.com/Fooqqyyyy/RIOT4Course  
- Локально добавить remote и пушить CI-файлы:

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem
git remote add gitlab https://gitlab.com/Fooqqyyyy/RIOT4Course.git
# если remote уже есть — пропустите add

# Push в GitLab нужен Personal Access Token (Settings → Access Tokens):
# scopes: read_repository + write_repository (или api).
# Логин: ваш GitLab username; пароль: сам token (не пароль от сайта).
git push gitlab main
```

Если `repository not found` — неверный URL/namespace или нет прав токена. Скопируйте HTTPS clone URL из GitLab (**Code → Clone**) и обновите remote: `git remote set-url gitlab <этот-URL>`.

### 2. Запуск Jenkins

**Рекомендуется для Windows (лаба):** Jenkins LTS как приложение/служба на хосте — тогда `bat` видит локальные `dotnet`/`docker`/`kubectl`/`minikube`.

Установка: https://www.jenkins.io/download/ → Windows. После установки UI обычно http://localhost:8080.

**Альтернатива (Docker):**

```powershell
cd C:\Univer\Riot\Laba1\DistributedSystem\jenkins
docker compose -f docker-compose.jenkins.yml up -d
# UI: http://localhost:8085
docker exec jenkins-riot cat /var/jenkins_home/secrets/initialAdminPassword
```

В контейнере агент Linux → в `Jenkinsfile` сработает ветка `sh`. Для Deploy к Minikube на Windows хосте удобнее **хостовый** Jenkins.

Плагины: **Git**, **Pipeline** (и при желании GitLab).

### 3. Credentials и Job

1. Jenkins → **Manage Jenkins → Credentials** → Secret text / Username+Password / SSH — токен GitLab.  
2. **New Item** → имя `RIOT-CICD` → тип **Pipeline**.  
3. **Pipeline** → Definition: **Pipeline script from SCM**.  
4. SCM: Git  
   - Repository URL: `https://gitlab.com/Fooqqyyyy/RIOT4Course.git`  
   - Credentials: сохранённые  
   - Branch Specifier: `*/main`  
   - Script Path: `Jenkinsfile`  
5. **Save** → **Build Now**.

Webhook (по желанию): GitLab → **Settings → Webhooks** → URL Jenkins (`…/project/RIOT-CICD` или URL из плагина) → Push events. Иначе — **Build Now** / Poll SCM.

### 4. Проверка успешного Pipeline

В Jenkins открыть сборку → **Pipeline** / **Console Output**:

- все 6 stages зелёные;
- в Package: `docker images` показывает `delivery-server:<N>`;
- в Deploy: `rollout status` successfully rolled out;
- с хоста:

```powershell
kubectl get pods -n delivery
kubectl describe deployment riot-server -n delivery | Select-String Image
kubectl port-forward svc/riot-server 18080:8080 -n delivery
Invoke-RestMethod http://127.0.0.1:18080/api/config/mode
Invoke-RestMethod http://127.0.0.1:18080/api/deliveries
```

### 5. Демо: ошибка Test блокирует Package/Deploy

Временно сломать тест (или Assert), commit+push, Build Now:

- Checkout / Restore / Build — OK;
- Test — **Failed**;
- Package и Deploy — **не запускались**.

Вернуть тест, снова Build — полный зелёный прогон.

Демо ошибки Deploy (по желанию): в job временно указать неверное имя Deployment в параметрах/`Jenkinsfile` → Deploy красный, предыдущие stages зелёные.

### Сценарий защиты (что показывать)

Говорить коротко, показывать экраны по порядку:

1. **Идея CI/CD** — push в Git → Jenkins сам собирает/тестирует/пакует/деплоит; не руками после каждого коммита.  
2. **GitLab** — репозиторий с `Jenkinsfile`, `helm/`, `k8s/`, история коммитов.  
3. **Jenkinsfile** — открыть файл, пройти stages Checkout…Deploy; подчеркнуть: следующий stage только после успеха.  
4. **Инструменты** — `./scripts/check-cicd-tools.ps1` или `dotnet`/`docker`/`kubectl` в Console Output агента.  
5. **Job RIOT-CICD** — настройки SCM → GitLab URL + `Jenkinsfile`.  
6. **Зелёная сборка** — Timeline/stages; лог `dotnet test`, `docker build`, `kubectl set image`, `rollout status`.  
7. **Кластер** — `kubectl get pods -n delivery`; image = `delivery-server:<BUILD_NUMBER>`; port-forward + `GET /api/config/mode` / доставки.  
8. **Красный Test** — показать failed build без Package/Deploy (качество ворот CI).  
9. **Отличие от ЛР8/ЛР9** — Compose/kubectl вручную vs тот же Deploy из Pipeline автоматически.

Чеклист на защите:

| Показать | Команда / где смотреть |
| --- | --- |
| Репо в GitLab | браузер `…/Fooqqyyyy/RIOT4Course` |
| Jenkinsfile | Code → `Jenkinsfile` или IDE |
| Job | Jenkins → `RIOT-CICD` → Configure / Build |
| Успешный pipeline | последняя зелёная сборка, 6 stages |
| Образ | `docker images delivery-server` |
| Деплой | `kubectl get pods,deploy -n delivery` |
| Приложение | port-forward + REST / клиент |
| Fail Test | красная сборка, Package skipped |
| Откат фикса | снова зелёная сборка |

### Полезные команды очистки / перезапуска

```powershell
# Jenkins в Docker
cd jenkins
docker compose -f docker-compose.jenkins.yml down

# только перезапуск job — в UI: Build Now
# откат образа в кластере на lr8:
$env:Path = "$env:LOCALAPPDATA\helm\windows-amd64;$env:Path"
helm upgrade delivery ./helm/delivery -n delivery --set image.tag=lr8 --set replicaCount=3
```

### Итог выполнения ЛР10

- `Jenkinsfile` с обязательной цепочкой CI → Docker → Kubernetes.  
- Документированы GitLab-импорт, настройка Job, проверка и сценарий защиты.  
- Unit-тесты — ворота перед Package/Deploy.  
- Deploy обновляет `riot-server` тегом сборки Jenkins и ждёт `rollout status`.

## Тесты

```powershell
dotnet test Server/Replica.Tests/Replica.Tests.csproj
dotnet test Server/PubSub.Tests/PubSub.Tests.csproj
dotnet test Server/Consensus.Tests/Consensus.Tests.csproj
dotnet test Server/Docker.Tests/Docker.Tests.csproj
dotnet test Client/Client.Tests/Client.Tests.csproj
```
