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

## Тесты

```powershell
dotnet test Server/Replica.Tests/Replica.Tests.csproj
dotnet test Server/PubSub.Tests/PubSub.Tests.csproj
dotnet test Server/Consensus.Tests/Consensus.Tests.csproj
dotnet test Server/Docker.Tests/Docker.Tests.csproj
dotnet test Client/Client.Tests/Client.Tests.csproj
```
